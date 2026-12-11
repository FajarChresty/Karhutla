using System.Collections.Generic;
using UnityEngine;

namespace Karhutla
{
    [System.Serializable]
    public class PhaseDialogueSet
    {
        public StoryPhase phase;
        [TextArea(2, 4)] public string[] lines;
    }

    /// <summary>
    /// NPC dummy: berjalan acak di sekitar titik awalnya, berhenti dan menghadap pemain saat diajak bicara.
    /// Dialog berbeda tergantung kondisi: ada kebakaran (Waspada ke atas), malam hari, atau normal.
    ///
    /// Tahap 2: terhubung ke RelationshipSystem (hubungan sosial) dan BarterTrader (barter saat bencana).
    ///
    /// ASUMSI PROTOTYPE: isi dialog dan hadiah masker hanyalah contoh, bukan naskah final.
    /// </summary>
    [RequireComponent(typeof(Rigidbody))]
    public class NpcController : InteractableBase
    {
        public string npcName = "Warga";
        [Tooltip("ID unik untuk sistem hubungan sosial. Kosong = memakai npcName.")]
        public string npcId = "";

        [Header("Dialog")]
        [TextArea(2, 4)] public string[] normalLines;
        [TextArea(2, 4)] public string[] nightLines;
        [TextArea(2, 4)] public string[] dangerLines;
        [Tooltip("Dipakai bila hubungan sudah setingkat Teman atau lebih (dan tidak sedang bahaya/malam). Kosong = tidak dipakai.")]
        [TextArea(2, 4)] public string[] friendlyLines;

        [Header("Dialog menurut hubungan sosial (kosong = memakai dialog biasa)")]
        [Tooltip("Dipakai bila hubungan Dingin (dan tidak sedang bahaya/malam).")]
        [TextArea(2, 4)] public string[] coldLines;
        [Tooltip("Dipakai bila hubungan Dekat (dan tidak sedang bahaya/malam). Kosong = memakai friendlyLines.")]
        [TextArea(2, 4)] public string[] closeLines;
        [Tooltip("Dipakai saat pemain mengajak bicara terlalu sering dalam sehari. Kosong = kalimat bawaan.")]
        [TextArea(2, 4)] public string[] annoyedLines;
        [Tooltip("Cerita khusus setelah 'Habiskan waktu bersama' pada hubungan Teman.")]
        [TextArea(2, 4)] public string[] bondingLines;
        [Tooltip("Cerita khusus setelah 'Habiskan waktu bersama' pada hubungan Dekat. Kosong = memakai bondingLines.")]
        [TextArea(2, 4)] public string[] closeBondingLines;

        [Header("Dialog Dinamis per Fase Cerita (GDD Bab 8.2 & 8.3)")]
        public List<PhaseDialogueSet> phaseDialogues = new List<PhaseDialogueSet>();
        [Tooltip("Dialog saat NPC berstatus ButuhBantuan dan belum ditolong.")]
        [TextArea(2, 4)] public string[] needHelpLines;

        [Header("Info tambahan (hubungan Teman ke atas, data nyata dari game)")]
        [Tooltip("Menambahkan info kondisi api (jarak, arah, saran) ke dialog.")]
        public bool sharesFireInfo = false;
        [Tooltip("Menambahkan info persediaan barter warga ini ke dialog.")]
        public bool sharesStockInfo = false;

        [Header("Hubungan sosial")]
        [Tooltip("Watak warga ini: nilai awal dan laju hubungan. Tiap warga berbeda.")]
        public SocialProfile social = new SocialProfile();

        [Header("Selera hadiah dari pemain (id item dari ItemDatabase)")]
        [Tooltip("Barang kesukaan: hubungan naik lebih banyak.")]
        public string[] likedItemIds;
        [Tooltip("Barang yang tidak disukai: hubungan turun.")]
        public string[] dislikedItemIds;

        [Header("Hadiah (opsional)")]
        [Tooltip("Item yang diberikan sekali setelah dialog saat ada bahaya kebakaran (butuh hubungan minimal Kenalan). Kosongkan jika tidak ada.")]
        public string giftItemId = "";
        [Tooltip("Hadiah berkala setelah ngobrol bila hubungan Teman. Kosong = tidak ada.")]
        public string friendGiftItemId = "";
        [Tooltip("Hadiah berkala setelah ngobrol bila hubungan Dekat. Kosong = memakai friendGiftItemId.")]
        public string closeGiftItemId = "";

        [Header("Bantuan (hubungan Dekat)")]
        [Tooltip("Barang yang ditawarkan warga sebagai bantuan setelah ngobrol bila hubungan Dekat. Kosong = tidak ada.")]
        public string helpItemId = "";
        public int helpItemCount = 1;

        // [NOTE - Fase Kebakaran] Status & perubahan populasi NPC selama kebakaran (Aktif, ButuhBantuan, Mengungsi, Meninggal).
        [Header("Status Populasi Bencana (GDD Bab 8.2)")]
        public NpcPopulationState populationState = NpcPopulationState.Aktif;
        [Tooltip("Jika true, warga dapat mengungsi ke luar desa saat bahaya tinggi dan hubungan rendah.")]
        public bool canEvacuateOnHighDanger = true;
        [Tooltip("Jika true, warga rentan terhadap kabut asap/bencana dan bisa membutuhkan bantuan atau meninggal.")]
        public bool vulnerableToDisaster = false;
        [Tooltip("ID item yang dibutuhkan untuk menolong warga saat berstatus ButuhBantuan.")]
        public string assistanceItemId = "masker";

        public static readonly List<NpcController> AllNpcs = new List<NpcController>();
        public NpcPopulationState PopulationState => populationState;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticNpcs() { AllNpcs.Clear(); }

        [Header("Gerakan")]
        public float wanderRadius = 5f;
        public float moveSpeed = 1.6f;
        public float minIdle = 1.5f;
        public float maxIdle = 4f;

        private Vector3 home;
        private Vector3 target;
        private float idleTimer;
        private bool talking;
        private bool giftGiven;
        private bool giftPending;
        private bool lastTalkAnnoyed;
        private BarterTrader barter;
        private WorldLabel worldLabel;

        public string NpcId { get { return string.IsNullOrEmpty(npcId) ? npcName : npcId; } }
        public Vector3 HomePosition { get { return home; } set { home = value; } }
        public string CurrentLocationName { get; private set; } = "";
        public string CurrentActivity { get; private set; } = "";

        /// <summary>
        /// Mengatur tujuan jadwal NPC (dipanggil NpcSchedule).
        /// immediate = true jika waktu melompat (teleport instan).
        /// </summary>
        public void SetScheduleTarget(Vector3 dest, float radius, string locName, string activity, bool immediate = false)
        {
            home = dest;
            wanderRadius = Mathf.Max(0.5f, radius);
            CurrentLocationName = locName;
            CurrentActivity = activity;

            if (immediate)
            {
                transform.position = new Vector3(dest.x, transform.position.y, dest.z);
                target = transform.position;
            }
            else
            {
                target = new Vector3(dest.x, transform.position.y, dest.z);
            }
        }

        private void Awake()
        {
            var body = GetComponent<Rigidbody>();
            body.isKinematic = true;
            if (!AllNpcs.Contains(this)) AllNpcs.Add(this);
        }

        private void Start()
        {
            home = transform.position;
            target = transform.position;
            idleTimer = Random.Range(minIdle, maxIdle);
            WorldLabel.Create(transform, new Vector3(0f, 1.7f, 0f), npcName, new Color(1f, 0.95f, 0.6f), 0.8f);

            barter = GetComponent<BarterTrader>();
            if (RelationshipSystem.Instance != null)
            {
                RelationshipSystem.Instance.Register(NpcId, npcName, social);
                var savedStatus = RelationshipSystem.Instance.GetNpcStatus(NpcId);
                if (savedStatus != NpcPopulationState.Aktif) SetPopulationState(savedStatus, "");
            }

            if (DisasterSystem.Instance != null) DisasterSystem.Instance.OnDangerChanged += HandleDangerChanged;
            if (TimeManager.Instance != null) TimeManager.Instance.OnDayChanged += HandleDayChangedForPopulation;
            if (DisasterTimeline.Instance != null) DisasterTimeline.Instance.OnPhaseChanged += HandleStoryPhaseChanged;

            NpcPhaseStoryProfile.ApplyDefaultsIfMissing(this, GetComponent<NpcSchedule>());
        }

        private void OnDestroy()
        {
            AllNpcs.Remove(this);
            if (DisasterSystem.Instance != null) DisasterSystem.Instance.OnDangerChanged -= HandleDangerChanged;
            if (TimeManager.Instance != null) TimeManager.Instance.OnDayChanged -= HandleDayChangedForPopulation;
            if (DisasterTimeline.Instance != null) DisasterTimeline.Instance.OnPhaseChanged -= HandleStoryPhaseChanged;
        }

        private void Update()
        {
            if (talking)
            {
                FacePlayer();
                return;
            }

            Vector3 toTarget = target - transform.position;
            toTarget.y = 0f;

            if (toTarget.magnitude > 0.1f)
            {
                Vector3 dir = toTarget.normalized;
                float step = moveSpeed * Time.deltaTime;
                // Cegah NPC menembus dinding rumah/bangunan saat berjalan menuju target jadwal
                if (!Physics.SphereCast(transform.position, 0.4f, dir, out RaycastHit hit, step + 0.35f, ~0, QueryTriggerInteraction.Ignore)
                    || hit.collider.CompareTag("Player"))
                {
                    transform.position += dir * step;
                }
                else
                {
                    target = transform.position;
                }
                transform.forward = Vector3.Slerp(transform.forward, dir, 8f * Time.deltaTime);
                return;
            }

            idleTimer -= Time.deltaTime;
            if (idleTimer <= 0f)
            {
                PickNewTarget();
                idleTimer = Random.Range(minIdle, maxIdle);
            }
        }

        private void PickNewTarget()
        {
            for (int attempt = 0; attempt < 8; attempt++)
            {
                Vector2 offset = Random.insideUnitCircle * wanderRadius;
                Vector3 candidate = new Vector3(home.x + offset.x, transform.position.y, home.z + offset.y);
                Vector3 dir = candidate - transform.position;
                if (dir.sqrMagnitude < 0.04f) continue;

                // Jangan memilih titik di dalam bangunan atau berjalan menembus dinding
                bool blocked = Physics.CheckSphere(new Vector3(candidate.x, 1.2f, candidate.z), 0.55f, ~0, QueryTriggerInteraction.Ignore)
                    || Physics.SphereCast(transform.position, 0.4f, dir.normalized, out _, dir.magnitude + 0.4f, ~0, QueryTriggerInteraction.Ignore);
                if (!blocked)
                {
                    target = candidate;
                    return;
                }
            }
        }

        private void FacePlayer()
        {
            var player = PlayerController.Instance;
            if (player == null) return;
            Vector3 dir = player.transform.position - transform.position;
            dir.y = 0f;
            if (dir.sqrMagnitude > 0.01f)
            {
                transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(dir), 8f * Time.deltaTime);
            }
        }

        public override string GetPrompt()
        {
            if (populationState == NpcPopulationState.ButuhBantuan)
            {
                var def = ItemDatabase.Get(assistanceItemId);
                string itemName = def != null ? def.DisplayName : assistanceItemId;
                return "Tolong " + npcName + " [BUTUH BANTUAN: " + itemName + "]";
            }
            string rel = RelationshipSystem.Instance != null ? RelationshipSystem.Instance.Describe(NpcId) : "";
            string act = !string.IsNullOrEmpty(CurrentActivity) ? "  [" + CurrentActivity + "]" : "";
            return "Bicara dengan " + npcName + (rel.Length > 0 ? "  (" + rel + ")" : "") + act;
        }

        public override bool CanInteract() { return !talking && populationState != NpcPopulationState.Mengungsi && populationState != NpcPopulationState.Meninggal; }

        // [E] Percakapan biasa (atau menolong warga jika ButuhBantuan). GDD 4.1: tidak memakai sesi waktu (biaya diatur di TimeManager.costs).
        public override void Interact()
        {
            if (!CanInteract() || DialogueManager.Instance == null) return;

            if (populationState == NpcPopulationState.ButuhBantuan)
            {
                var inv = Inventory.Instance;
                var def = ItemDatabase.Get(assistanceItemId);
                string itemName = def != null ? def.DisplayName : assistanceItemId;
                if (inv != null && inv.CountFresh(assistanceItemId) > 0)
                {
                    inv.Remove(assistanceItemId, 1);
                    SetPopulationState(NpcPopulationState.Aktif, "ditolong pemain");
                    if (RelationshipSystem.Instance != null)
                        ApplyRelationship(RelationshipSystem.Instance.Modify(NpcId, 15f, "menolong saat bencana"));
                    DayReportSystem.LogActivity("Menolong " + npcName + " dengan " + itemName);
                    Notifier.Show("Kamu memberikan " + itemName + " kepada " + npcName + ". Kondisinya kini membaik!");
                    return;
                }
                Notifier.Show(npcName + " membutuhkan " + itemName + " untuk bertahan dari asap/bencana!");
            }

            var time = TimeManager.Instance;
            var activities = TimeActivityManager.Instance;
            TimeCost cost = time != null ? time.CostFromSections(time.costs.conversationSections) : TimeCost.Free;

            if (activities == null || cost.IsFree)
            {
                StartConversation();
                return;
            }

            activities.Request("Bicara dengan " + npcName, cost, afterSpend: StartConversation);
        }

        // [Q] Menghabiskan waktu khusus bersama karakter. GDD 4.1: memakai satu sesi (lewat TimeActivityManager).
        // Hanya warga yang hubungannya cukup (bukan Dingin) mau diajak. Pada Teman/Dekat ada cerita khusus setelahnya.
        public override string GetSecondaryPrompt()
        {
            if (talking) return null;
            var rel = RelationshipSystem.Instance;
            if (rel != null && !rel.WillingToSpendTime(NpcId)) return npcName + " belum mau menghabiskan waktu denganmu (hubungan Dingin)";
            string note = rel != null && rel.AlreadySpentTimeToday(NpcId) ? "  - hari ini tidak menambah hubungan lagi" : "";
            return "Aktivitas bersama " + npcName + " (1 sesi)" + note;
        }

        // [R] Barter (hanya jika warga ini punya BarterTrader). Ketersediaan (masa bencana) dicek BarterManager.
        public override string GetTertiaryPrompt()
        {
            if (talking || barter == null) return null;
            string reason;
            bool ok = BarterManager.Instance != null && BarterManager.Instance.CanBarterWith(barter, out reason);
            if (ok) return "Barter dengan " + npcName + " (tanpa uang" + SessionNote(tm => tm.costs.barterSections) + ")";
            var rel = RelationshipSystem.Instance;
            bool refused = rel != null && !rel.CanBarter(NpcId, out reason);
            return refused ? npcName + " menolak barter denganmu (hubungan buruk)" : "Barter dengan " + npcName + " (hanya saat bencana)";
        }

        // Barter memakai jatah waktu (TimeManager.costs.barterSections, default 1 sesi). Syarat dicek DULU supaya waktu tidak
        // terpakai untuk barter yang ternyata ditolak. Satu kunjungan = satu layar barter (boleh beberapa transaksi).
        public override void InteractTertiary()
        {
            if (talking || barter == null || BarterManager.Instance == null) return;

            string reason;
            if (!BarterManager.Instance.CanBarterWith(barter, out reason)) { Notifier.Show(reason); return; }
            if (barter.offers == null || barter.offers.Count == 0) { Notifier.Show(npcName + " tidak punya barang untuk ditukar."); return; }

            var time = TimeManager.Instance;
            var activities = TimeActivityManager.Instance;
            TimeCost cost = time != null ? time.CostFromSections(time.costs.barterSections) : TimeCost.Free;

            if (activities == null || cost.IsFree)
            {
                BarterManager.Instance.Open(barter);
                return;
            }
            activities.Request("Barter dengan " + npcName, cost, afterSpend: () => { if (BarterManager.Instance != null) BarterManager.Instance.Open(barter); });
        }

        private static string SessionNote(System.Func<TimeManager, float> sections)
        {
            var time = TimeManager.Instance;
            if (time == null) return "";
            float s = sections(time);
            return s > 0f ? ", " + s.ToString("0.##") + " sesi" : "";
        }

        // [H] Memberi hadiah. Layar pilihan barang dibuka GiftManager; reaksi warga memengaruhi hubungan.
        public override string GetQuaternaryPrompt()
        {
            if (talking || GiftManager.Instance == null) return null;
            var rel = RelationshipSystem.Instance;
            string note = rel != null && !rel.CanAcceptPositiveGift(NpcId) ? "  - hari ini sudah menerima hadiah" : "";
            return "Beri hadiah ke " + npcName + SessionNote(tm => tm.costs.giftSections) + note;
        }

        public override void InteractQuaternary()
        {
            if (talking || GiftManager.Instance == null) return;
            GiftManager.Instance.Open(this);
        }

        /// <summary>Bagaimana warga ini bereaksi terhadap sebuah barang (basi lebih dulu, lalu selera warga).</summary>
        public GiftReaction ReactionTo(string itemId, bool expired)
        {
            if (expired) return GiftReaction.Basi;
            if (dislikedItemIds != null && System.Array.IndexOf(dislikedItemIds, itemId) >= 0) return GiftReaction.TidakSuka;
            if (likedItemIds != null && System.Array.IndexOf(likedItemIds, itemId) >= 0) return GiftReaction.Suka;
            return GiftReaction.Biasa;
        }

        /// <summary>Jawaban singkat warga setelah menerima hadiah (tampil sebagai notifikasi).</summary>
        public void ShowGiftReply(GiftReaction reaction, string itemName)
        {
            string line;
            switch (reaction)
            {
                case GiftReaction.Suka: line = "Wah, " + itemName + "! Ini yang aku suka. Terima kasih banyak!"; break;
                case GiftReaction.Biasa: line = "Terima kasih sudah memberiku " + itemName + "."; break;
                case GiftReaction.TidakSuka: line = itemName + "? Hmm... aku tidak terlalu suka ini."; break;
                default: line = "Ini sudah basi! Kenapa kamu memberiku " + itemName + " seperti ini?"; break;
            }
            Notifier.Show(npcName + ": \"" + line + "\"");
        }

        public override void InteractSecondary()
        {
            var time = TimeManager.Instance;
            var activities = TimeActivityManager.Instance;
            if (talking || time == null || activities == null) return;

            var rel = RelationshipSystem.Instance;
            if (rel != null && !rel.WillingToSpendTime(NpcId))
            {
                Notifier.Show(npcName + " belum mau menghabiskan waktu denganmu. Ajak ngobrol dulu agar hubungan membaik.");
                return;
            }

            if (SocialActivityManager.Instance != null)
            {
                SocialActivityManager.Instance.Open(this);
                return;
            }

            TimeCost cost = time.CostFromSections(time.costs.dedicatedTimeSections);
            activities.Request(
                "Habiskan waktu bersama " + npcName,
                cost,
                afterSpend: () =>
                {
                    Notifier.Show("Kamu menghabiskan waktu bersama " + npcName + ".");
                    ApplyRelationship(rel != null ? rel.OnDedicatedTime(NpcId) : 0f);
                    StartBondingDialogue();
                });
        }

        /// <summary>Mengubah status populasi NPC saat bencana (GDD Bab 8.2).</summary>
        public void SetPopulationState(NpcPopulationState newState, string reason = "")
        {
            if (populationState == newState) return;
            populationState = newState;

            if (RelationshipSystem.Instance != null)
                RelationshipSystem.Instance.SetNpcStatus(NpcId, newState);

            if (newState == NpcPopulationState.Mengungsi || newState == NpcPopulationState.Meninggal)
            {
                string msg = newState == NpcPopulationState.Mengungsi
                    ? npcName + " telah mengungsi keluar desa karena bencana."
                    : npcName + " dilaporkan meninggal dunia akibat bencana.";
                if (!string.IsNullOrEmpty(reason)) msg += " (" + reason + ")";
                Notifier.Show(msg);
                DayReportSystem.LogActivity(msg);
                gameObject.SetActive(false);
            }
            else
            {
                gameObject.SetActive(true);
                if (newState == NpcPopulationState.ButuhBantuan)
                {
                    var def = ItemDatabase.Get(assistanceItemId);
                    string itemName = def != null ? def.DisplayName : assistanceItemId;
                    Notifier.Show(npcName + " membutuhkan bantuan segera (" + itemName + ")!");
                }
            }

            var sched = GetComponent<NpcSchedule>();
            if (sched != null) sched.ApplySchedule(immediate: true);
        }

        private void HandleStoryPhaseChanged(StoryPhase newPhase)
        {
            if (newPhase >= StoryPhase.PuncakDarurat && DisasterSystem.Instance != null)
            {
                HandleDangerChanged(DisasterSystem.Instance.CurrentDanger);
            }
        }

        private void HandleDangerChanged(DangerLevel level)
        {
            if (populationState == NpcPopulationState.Mengungsi || populationState == NpcPopulationState.Meninggal) return;
            var rel = RelationshipSystem.Instance;
            float val = rel != null ? rel.GetValue(NpcId) : 25f;

            if (level >= DangerLevel.Bahaya && populationState == NpcPopulationState.Aktif && vulnerableToDisaster && val < 35f)
            {
                SetPopulationState(NpcPopulationState.ButuhBantuan, "dampak kabut asap");
            }
            else if (level >= DangerLevel.Kritis && populationState == NpcPopulationState.Aktif && canEvacuateOnHighDanger && val < 20f)
            {
                SetPopulationState(NpcPopulationState.Mengungsi, "situasi kritis");
            }
        }

        private void HandleDayChangedForPopulation(int day)
        {
            if (populationState != NpcPopulationState.ButuhBantuan) return;
            var dis = DisasterSystem.Instance;
            if (dis == null || dis.CurrentDanger < DangerLevel.Bahaya) return;

            if (dis.CurrentDanger >= DangerLevel.Kritis)
            {
                if (canEvacuateOnHighDanger)
                    SetPopulationState(NpcPopulationState.Mengungsi, "tidak tertolong saat kritis");
                else if (vulnerableToDisaster)
                    SetPopulationState(NpcPopulationState.Meninggal, "tidak tertolong saat kritis");
            }
        }

        public void NotifyRelationshipChange(float change) => ApplyRelationship(change);
        public void TriggerBondingAfterActivity() => StartBondingDialogue();

        // Cerita khusus setelah waktu bersama: hanya untuk hubungan Teman ke atas.
        private void StartBondingDialogue()
        {
            var rel = RelationshipSystem.Instance;
            if (talking || rel == null || DialogueManager.Instance == null) return;

            var tier = rel.GetTier(NpcId);
            if (tier < RelationshipTier.Teman) return;

            string[] lines = (tier >= RelationshipTier.Dekat && closeBondingLines != null && closeBondingLines.Length > 0) ? closeBondingLines : bondingLines;
            if (lines == null || lines.Length == 0) return;

            lastTalkAnnoyed = false;
            giftPending = false;
            talking = true;
            DialogueManager.Instance.Begin(SpeakerLabel(tier), lines, OnDialogueEnd);
        }

        private string SpeakerLabel(RelationshipTier tier)
        {
            return npcName + "  (" + tier + ")";
        }

        private void StartConversation()
        {
            if (talking || DialogueManager.Instance == null) return;

            var rel = RelationshipSystem.Instance;
            RelationshipTier tier = rel != null ? rel.GetTier(NpcId) : RelationshipTier.Kenalan;
            bool annoyed = rel != null && rel.IsAnnoyed(NpcId);

            string[] baseLines = ChooseLines(tier, annoyed);
            if (baseLines == null || baseLines.Length == 0) return;

            var lines = new List<string>(baseLines);
            if (!annoyed) AppendExtraInfo(lines, tier);

            if (rel != null) ApplyRelationship(rel.OnTalked(NpcId));

            talking = true;
            giftPending = false;
            lastTalkAnnoyed = annoyed;

            // Hadiah saat bahaya: hanya untuk warga yang sudah mengenalmu (bukan Dingin).
            var disaster = DisasterSystem.Instance;
            bool danger = disaster != null && disaster.CurrentDanger >= DangerLevel.Waspada;
            bool acquainted = rel == null || tier >= RelationshipTier.Kenalan;
            if (danger && acquainted && !annoyed && !giftGiven && !string.IsNullOrEmpty(giftItemId)) giftPending = true;

            DialogueManager.Instance.Begin(SpeakerLabel(tier), lines.ToArray(), OnDialogueEnd);
        }

        public void SetPhaseDialogue(StoryPhase phase, params string[] lines)
        {
            if (lines == null || lines.Length == 0) return;
            for (int i = 0; i < phaseDialogues.Count; i++)
            {
                if (phaseDialogues[i] != null && phaseDialogues[i].phase == phase)
                {
                    phaseDialogues[i].lines = lines;
                    return;
                }
            }
            phaseDialogues.Add(new PhaseDialogueSet { phase = phase, lines = lines });
        }

        /// <summary>Mengembalikan baris dialog yang aktif saat ini (untuk percakapan maupun pengujian).</summary>
        public string[] PreviewDialogueLines()
        {
            var rel = RelationshipSystem.Instance;
            RelationshipTier tier = rel != null ? rel.GetTier(NpcId) : RelationshipTier.Kenalan;
            bool annoyed = rel != null && rel.IsAnnoyed(NpcId);
            return ChooseLines(tier, annoyed);
        }

        // Prioritas dialog: status korupsi pejabat > butuh bantuan > bahaya/fase bencana > kesal > malam > fase cerita > tingkat hubungan > biasa.
        private string[] ChooseLines(RelationshipTier tier, bool annoyed)
        {
            var invSys = InvestigationSystem.Instance;
            if (invSys != null && NpcId == "Pak Kades")
            {
                if (invSys.CorruptionExposed)
                {
                    return new[]
                    {
                        "Saya sudah dinonaktifkan dari jabatan Kepala Desa sambil menunggu pemeriksaan kejaksaan...",
                        "Maafkan saya dan seluruh warga desa. Seharusnya saya tidak pernah menandatangani konsesi itu."
                    };
                }
                if (invSys.OfficialStatus == OfficialInvestigationStatus.TertekanProtes)
                {
                    return new[]
                    {
                        "Suasana di Balai Desa sangat tegang karena protes warga... Tolong jangan memperkeruh keadaan sebelum ada klarifikasi resmi."
                    };
                }
            }

            if (populationState == NpcPopulationState.ButuhBantuan)
            {
                if (needHelpLines != null && needHelpLines.Length > 0) return needHelpLines;
                var def = ItemDatabase.Get(assistanceItemId);
                string itemName = def != null ? def.DisplayName : assistanceItemId;
                return new[] { "Tolong... aku sesak napas dan butuh " + itemName + " secepatnya!" };
            }

            var timeline = DisasterTimeline.Instance;
            var disaster = DisasterSystem.Instance;
            if (disaster != null && disaster.CurrentDanger >= DangerLevel.Waspada)
            {
                if (timeline != null && timeline.CurrentPhase >= StoryPhase.KebakaranMulai)
                {
                    string[] firePhaseLines = FindPhaseDialogueLines(timeline.CurrentPhase, true);
                    if (firePhaseLines != null && firePhaseLines.Length > 0) return firePhaseLines;
                }
                if (dangerLines != null && dangerLines.Length > 0) return dangerLines;
            }

            if (annoyed)
                return (annoyedLines != null && annoyedLines.Length > 0)
                    ? annoyedLines
                    : new[] { "Kita kan baru saja ngobrol tadi...", "Beri aku waktu sebentar, ya. Nanti kita bicara lagi." };

            var time = TimeManager.Instance;
            if (time != null && time.Period == TimeOfDay.Malam && nightLines != null && nightLines.Length > 0)
                return nightLines;

            if (timeline != null && timeline.CurrentPhase != StoryPhase.Pengenalan)
            {
                string[] phaseLines = FindPhaseDialogueLines(timeline.CurrentPhase, false);
                if (phaseLines != null && phaseLines.Length > 0) return phaseLines;
            }

            if (tier == RelationshipTier.Dingin && coldLines != null && coldLines.Length > 0) return coldLines;
            if (tier == RelationshipTier.Dekat && closeLines != null && closeLines.Length > 0) return closeLines;
            if (tier >= RelationshipTier.Teman && friendlyLines != null && friendlyLines.Length > 0) return friendlyLines;

            return normalLines;
        }

        private string[] FindPhaseDialogueLines(StoryPhase phase, bool disasterStageOnly)
        {
            string[] exact = FindExactPhaseDialogue(phase);
            if (exact != null && exact.Length > 0) return exact;

            if (phase == StoryPhase.PuncakDarurat)
                return FindExactPhaseDialogue(StoryPhase.FokusSurvival) ?? FindExactPhaseDialogue(StoryPhase.KebakaranMulai);
            if (phase == StoryPhase.FokusSurvival)
                return FindExactPhaseDialogue(StoryPhase.KebakaranMulai);
            if (disasterStageOnly) return null;

            if (phase == StoryPhase.Ketegangan)
                return FindExactPhaseDialogue(StoryPhase.InsidenKorupsi);
            if (phase == StoryPhase.TandaAwal)
                return FindExactPhaseDialogue(StoryPhase.Pengenalan);

            return null;
        }

        private string[] FindExactPhaseDialogue(StoryPhase phase)
        {
            for (int i = 0; i < phaseDialogues.Count; i++)
            {
                if (phaseDialogues[i] != null && phaseDialogues[i].phase == phase && phaseDialogues[i].lines != null && phaseDialogues[i].lines.Length > 0)
                    return phaseDialogues[i].lines;
            }
            return null;
        }

        // Info tambahan untuk Teman ke atas. Isinya diambil dari kondisi game yang sebenarnya, bukan teks tetap.
        private void AppendExtraInfo(List<string> lines, RelationshipTier tier)
        {
            if (tier < RelationshipTier.Teman) return;

            if (sharesFireInfo)
            {
                var d = DisasterSystem.Instance;
                if (d == null || !d.FireStarted)
                {
                    if (tier >= RelationshipTier.Dekat) lines.Add("Belum ada api di dekat desa. Tapi saya terus memantau, kamu orang pertama yang saya kabari.");
                }
                else if (tier == RelationshipTier.Teman)
                {
                    lines.Add("Info dariku: api sekitar " + Mathf.RoundToInt(d.DistanceToFront) + " m dari tempatmu. Tingkat bahaya: " + d.CurrentDanger + ".");
                }
                else
                {
                    lines.Add("Info lengkap: api ada di arah " + d.DirectionToFire + ", sekitar " + Mathf.RoundToInt(d.DistanceToFront)
                              + " m dari tempatmu. Radius api kini kira-kira " + Mathf.RoundToInt(d.FireRadius) + " m. Tingkat bahaya: " + d.CurrentDanger + ".");
                    lines.Add(FireAdvice(d.CurrentDanger));
                }
            }

            if (sharesStockInfo && barter != null && barter.offers != null)
            {
                var sb = new System.Text.StringBuilder();
                foreach (var o in barter.offers)
                {
                    if (o == null || !barter.IsUnlocked(o)) continue;
                    var def = ItemDatabase.Get(o.itemId);
                    if (def == null) continue;
                    if (sb.Length > 0) sb.Append(", ");
                    sb.Append(def.DisplayName + " " + o.stock);
                }
                if (sb.Length > 0) lines.Add("Kalau mau tukar barang, persediaanku sekarang: " + sb + ".");
            }
        }

        private static string FireAdvice(DangerLevel level)
        {
            switch (level)
            {
                case DangerLevel.Aman: return "Untuk sekarang aman, tapi siapkan masker dan air.";
                case DangerLevel.Waspada: return "Siapkan masker dan jangan terlalu lelah.";
                case DangerLevel.Bahaya: return "Pakai masker terus dan menjauhlah dari arah api.";
                default: return "Ini kritis! Segera menjauh ke tempat asapnya paling tipis.";
            }
        }

        private void ApplyRelationship(float change)
        {
            var rel = RelationshipSystem.Instance;
            if (rel == null || Mathf.Abs(change) < 0.05f) return;
            Notifier.Show("Hubungan dengan " + npcName + " " + (change > 0f ? "+" : "") + change.ToString("0.#") + "  (" + rel.Describe(NpcId) + ")");
        }

        private void OnDialogueEnd()
        {
            talking = false;
            CheckInvestigationInteractions();
            GiveDangerGift();

            if (lastTalkAnnoyed) return;
            GiveRelationshipGift();
            OfferHelp();
        }

        private void CheckInvestigationInteractions()
        {
            var invSys = InvestigationSystem.Instance;
            if (invSys == null) return;

            // 1. Mas Hendra: Jurnalis pembagi kwitansi suap & partner konfrontasi/ekspos korupsi
            if (NpcId == "Mas Hendra")
            {
                if (!invSys.HasClue(InvestigationSystem.ClueKwitansi))
                {
                    invSys.CollectClue(InvestigationSystem.ClueKwitansi);
                    Notifier.Show("Mas Hendra: \"Ini salinan buku kas aliran suap perizinan yang berhasil kutelusuri. Simpan ini untuk bukti!\"");
                }
                else if (invSys.CanConfront)
                {
                    ModalManager.Show(
                        "KONFRONTASI KORUPSI BERSAMA MAS HENDRA",
                        "Mas Hendra: \"Bukti dokumen ilegal kita sudah kuat (" + invSys.ClueCount + " bukti) dan warga sudah bergerak lewat aksi protes! "
                        + "Apakah kamu siap memimpin konfrontasi untuk menuntut pencopotan oknum pejabat & mandor sekarang?\"",
                        "Mulai Konfrontasi", "Tunda Dulu",
                        choice => {
                            if (choice == 0) invSys.StartConfrontationSequence("Konfrontasi Bersama Mas Hendra");
                        });
                }
                else if (invSys.CanExpose)
                {
                    Notifier.Show("Mas Hendra: \"Bukti kita sudah cukup (" + invSys.ClueCount + "/" + invSys.TotalClues + ")! Ikuti Aksi Protes Warga di Podium Balai Desa dulu agar konfrontasi kita didukung massa!\"");
                }
            }
            // 2. Pak Kades Surya: Pejabat yang dikonfrontasi warga
            else if (NpcId == "Pak Kades")
            {
                if (invSys.CanConfront)
                {
                    ModalManager.Show(
                        "KONFRONTASI PAK KADES SURYA",
                        "Warga sudah menuntut pertanggungjawaban di Balai Desa dan kamu mengantongi " + invSys.ClueCount + " bukti izin konsesi ilegal.\n\n"
                        + "Hadapkan bukti ini langsung di depan Pak Kades Surya dan Mas Hendra?",
                        "Konfrontasi Sekarang", "Mundur Dulu",
                        choice => {
                            if (choice == 0) invSys.StartConfrontationSequence("Konfrontasi Pak Kades Surya");
                        });
                }
            }
            // 3. Pak Tejo (Mandor Perkebunan): Catatan lapangan perintah sulutan api
            else if (NpcId == "Pak Tejo")
            {
                if (!invSys.HasClue(InvestigationSystem.ClueMandor))
                {
                    invSys.CollectClue(InvestigationSystem.ClueMandor);
                    Notifier.Show("Kamu melihat buku catatan kerja mandor yang terjatuh dari saku Pak Tejo, berisi instruksi pembakaran!");
                }
                else if (invSys.ForemanStatus == ForemanInvestigationStatus.DiawasiWarga)
                {
                    Notifier.Show("Pak Tejo tampak gelisah karena gerak-geriknya kini diawasi warga dan relawan desa.");
                }
            }
        }

        private void GiveDangerGift()
        {
            if (!giftPending || giftGiven || Inventory.Instance == null) return;
            giftPending = false;
            var def = ItemDatabase.Get(giftItemId);
            if (def == null) return;

            if (Inventory.Instance.Add(giftItemId, 1))
            {
                giftGiven = true;
                Notifier.Show(npcName + " memberimu " + def.DisplayName + ".");
            }
            else
            {
                // Bawaan terlalu berat: hadiah tidak hilang, bisa diterima pada percakapan berikutnya.
                Notifier.Show("Bawaanmu terlalu berat untuk menerima " + def.DisplayName + " dari " + npcName + ".");
            }
        }

        // Hadiah berkala (Teman ke atas). Jeda antar hadiah diatur RelationshipSystem.giftCooldownDays.
        private void GiveRelationshipGift()
        {
            var rel = RelationshipSystem.Instance;
            if (rel == null || Inventory.Instance == null || !rel.CanReceiveGift(NpcId)) return;

            string itemId = (rel.GetTier(NpcId) >= RelationshipTier.Dekat && !string.IsNullOrEmpty(closeGiftItemId)) ? closeGiftItemId : friendGiftItemId;
            var def = ItemDatabase.Get(itemId);
            if (def == null) return;

            if (Inventory.Instance.Add(itemId, 1))
            {
                rel.MarkGift(NpcId);
                Notifier.Show(npcName + " memberimu " + def.DisplayName + " sebagai tanda pertemanan.");
            }
            else
            {
                Notifier.Show("Bawaanmu terlalu berat untuk menerima hadiah " + def.DisplayName + " dari " + npcName + ".");
            }
        }

        // Tawaran bantuan (hanya hubungan Dekat). Pemain boleh menolak; tawaran muncul lagi pada percakapan berikutnya.
        private void OfferHelp()
        {
            var rel = RelationshipSystem.Instance;
            if (rel == null || Inventory.Instance == null || string.IsNullOrEmpty(helpItemId) || !rel.CanOfferHelp(NpcId)) return;

            var def = ItemDatabase.Get(helpItemId);
            if (def == null) return;
            int count = Mathf.Max(1, helpItemCount);

            ModalManager.Show(
                "Bantuan dari " + npcName,
                npcName + " menawarkan bantuan karena kalian sudah dekat:\n\n<b>" + def.DisplayName + " x" + count + "</b>  (" + (def.Weight * count).ToString("0.##") + " kg)\n\n<size=22>Gratis, tanpa barter.</size>",
                "Terima bantuan", "Tidak perlu",
                choice =>
                {
                    if (choice != 0) return;
                    if (Inventory.Instance != null && Inventory.Instance.Add(helpItemId, count))
                    {
                        rel.MarkHelp(NpcId);
                        Notifier.Show(npcName + " membantumu dengan " + def.DisplayName + " x" + count + ".");
                    }
                    else
                    {
                        Notifier.Show("Bawaanmu terlalu berat untuk menerima bantuan itu. Kurangi bawaan lalu bicara lagi.");
                    }
                },
                1);
        }
    }
}
