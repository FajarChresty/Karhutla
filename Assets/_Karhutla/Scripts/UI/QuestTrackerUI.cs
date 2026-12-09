using System.Text;
using UnityEngine;
using UnityEngine.UI;

namespace Karhutla
{
    /// <summary>
    /// UI Pelacak Objektif (Quest Tracker) di kiri atas (di bawah Panel Waktu).
    /// Memantau 3 objektif utama beserta petunjuk langkah selanjutnya, serta menampilkan
    /// progres Tutorial / Onboarding Hari 1 saat masih aktif.
    /// Tekan [J] atau klik tombol header untuk memperkecil/membuka panel.
    /// </summary>
    public class QuestTrackerUI : MonoBehaviour
    {
        public static QuestTrackerUI Instance { get; private set; }

        private const float PanelWidth = 430f;
        private const float MaxPanelHeight = 480f;

        private RectTransform panelRect;
        private Text contentText;
        private Text toggleButtonLabel;
        private bool isCollapsed;
        private float refreshTimer;

        public bool IsCollapsed => isCollapsed;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        private void Start()
        {
            Build();
            Refresh();
            UpdateOverlayVisibility();
        }

        private void Build()
        {
            Transform root = UIFactory.Canvas.transform;

            panelRect = UIFactory.CreatePanel(root, "Panel Pelacak Objektif", new Color(0.05f, 0.08f, 0.12f, 0.78f));
            UIFactory.Place(panelRect, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(25f, -200f), new Vector2(PanelWidth, 160f));
            // Pastikan berada di belakang layar modal/menu/dialog agar tidak pernah menimpa UI lain.
            panelRect.SetAsFirstSibling();

            var toggleBtn = UIFactory.CreateButton(panelRect, "Tombol Perkecil Objektif", "[J] Perkecil", new Color(0.18f, 0.25f, 0.35f, 0.9f), 12, ToggleCollapsed);
            UIFactory.Place(toggleBtn.GetComponent<RectTransform>(), new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-10f, -8f), new Vector2(102f, 24f));
            toggleButtonLabel = toggleBtn.GetComponentInChildren<Text>();

            contentText = UIFactory.CreateText(panelRect, "Teks Pelacak Objektif", 13, TextAnchor.UpperLeft, Color.white);
            UIFactory.Stretch(contentText.rectTransform, 14f, 10f, 14f, 10f);
        }

        public void ToggleCollapsed()
        {
            isCollapsed = !isCollapsed;
            if (toggleButtonLabel != null)
            {
                toggleButtonLabel.text = isCollapsed ? "[J] Buka" : "[J] Perkecil";
            }
            Refresh();
        }

        private bool UpdateOverlayVisibility()
        {
            bool hideForOverlay = (GameMenuUI.Instance != null && GameMenuUI.Instance.IsMenuOpen)
                || (EndingManager.Instance != null && EndingManager.Instance.IsEndingActive)
                || (MenuScreenRegistry.Active != null && MenuScreenRegistry.Active.IsOpen)
                || (TimeActivityManager.Instance != null && TimeActivityManager.Instance.IsPending)
                || (DialogueManager.Instance != null && DialogueManager.Instance.IsActive);

            if (panelRect != null && panelRect.gameObject.activeSelf == hideForOverlay)
            {
                panelRect.gameObject.SetActive(!hideForOverlay);
            }
            return hideForOverlay;
        }

        private void Update()
        {
            if (panelRect == null) return;
            if (UpdateOverlayVisibility()) return;

            if (!GameState.InputLocked && GameInput.ObjectiveTrackerTogglePressed)
            {
                ToggleCollapsed();
                return;
            }

            refreshTimer -= Time.unscaledDeltaTime;
            if (refreshTimer > 0f) return;
            refreshTimer = 0.2f;
            Refresh();
        }

        private void Refresh()
        {
            if (contentText == null || panelRect == null) return;

            contentText.text = BuildTrackerText(isCollapsed);
            contentText.rectTransform.offsetMax = new Vector2(isCollapsed ? -122f : -14f, -10f);

            float targetHeight = isCollapsed
                ? Mathf.Clamp(Mathf.Ceil(contentText.preferredHeight) + 18f, 44f, 84f)
                : Mathf.Clamp(Mathf.Ceil(contentText.preferredHeight) + 20f, 96f, MaxPanelHeight);

            if (Mathf.Abs(panelRect.sizeDelta.y - targetHeight) > 1f)
            {
                panelRect.sizeDelta = new Vector2(PanelWidth, targetHeight);
            }
        }

        /// <summary>
        /// Menyusun teks Pelacak Objektif (Onboarding Hari 1 + 3 Objektif Utama & petunjuk langkah selanjutnya).
        /// </summary>
        public static string BuildTrackerText(bool collapsed)
        {
            var sb = new StringBuilder();
            var onboarding = Day1OnboardingManager.Instance;

            if (collapsed)
            {
                sb.Append("<b>PELACAK OBJEKTIF</b>");
                if (onboarding != null && onboarding.IsActive)
                {
                    sb.Append("  <color=#FFE066>(").Append(onboarding.GetCurrentStepTitle()).Append(")</color>");
                }
                else
                {
                    int clueCount = InvestigationSystem.Instance != null ? InvestigationSystem.Instance.ClueCount : 0;
                    int totalClues = InvestigationSystem.Instance != null ? InvestigationSystem.Instance.TotalClues : 4;
                    int firebreaks = FirefightingMission.Instance != null ? FirefightingMission.Instance.CompletedFirebreaks : 0;
                    sb.Append("  <color=#A8D8FF>(Bukti ").Append(clueCount).Append('/').Append(totalClues)
                      .Append(" | Sekat ").Append(firebreaks).Append('/').Append(FirefightingMission.RequiredFirebreaks).Append(")</color>");
                }
                return sb.ToString();
            }

            sb.Append("<b>PELACAK OBJEKTIF</b>\n");

            if (onboarding != null && onboarding.IsActive)
            {
                AppendOnboardingSection(sb, onboarding);
                sb.Append("\n");
            }

            AppendMainObjectivesSection(sb);
            return sb.ToString();
        }

        private static void AppendOnboardingSection(StringBuilder sb, Day1OnboardingManager onboarding)
        {
            sb.Append("<color=#FFE066><b>PANDUAN HARI 1 (ONBOARDING)</b></color>\n");
            int current = (int)onboarding.CurrentStep;

            AppendStepLine(sb, current, 0, "1. Siapkan bahan & masak di Dapur");
            AppendStepLine(sb, current, 1, "2. Buka warung di Papan Warung");
            AppendStepLine(sb, current, 2, "3. Layani pelanggan di meja");
            AppendStepLine(sb, current, 3, "4. Tidur di Bale-bale (ke Hari 2)");

            sb.Append("<color=#99FFAA>-> ").Append(onboarding.GetCurrentStepHint()).Append("</color>\n");
        }

        private static void AppendStepLine(StringBuilder sb, int currentStep, int stepIndex, string label)
        {
            if (currentStep > stepIndex)
            {
                sb.Append("<color=#7CFC8A>[v] ").Append(label).Append("</color>\n");
            }
            else if (currentStep == stepIndex)
            {
                sb.Append("<color=#FFF08A><b>[>] ").Append(label).Append("</b></color>\n");
            }
            else
            {
                sb.Append("<color=#9AA5B1>[ ] ").Append(label).Append("</color>\n");
            }
        }

        private static void AppendMainObjectivesSection(StringBuilder sb)
        {
            sb.Append("<color=#88CCFF><b>3 OBJEKTIF UTAMA</b></color>\n");

            // 1. Bertahan Hidup & Ekonomi Warung
            var time = TimeManager.Instance;
            var surv = SurvivalSystem.Instance;
            var inv = Inventory.Instance;
            var bank = BankruptcySystem.Instance;
            var warung = WarungSystem.Instance;
            var onboarding = Day1OnboardingManager.Instance;

            int daysPlayed = time != null ? time.DaysPlayed : 1;
            int targetDays = time != null ? time.targetDaysPlayed : TimeManager.TargetActiveDays;
            int health = surv != null ? Mathf.RoundToInt(surv.Health) : 100;
            int money = inv != null ? inv.Money : 0;
            bool inCrisis = bank != null && bank.IsInFinancialCrisis;
            bool obj1Done = time != null && (daysPlayed >= targetDays || time.FinalDayEnded);

            string obj1Tag = obj1Done
                ? "<color=#7CFC8A>[TERCAPAI]</color>"
                : (inCrisis ? "<color=#FF7777>[KRISIS MODAL]</color>" : "<color=#FFE088>[" + daysPlayed + "/" + targetDays + " hari]</color>");

            sb.Append("<b>1. Bertahan Hidup & Warung</b> ").Append(obj1Tag).Append("\n");
            sb.Append("   <color=#CCD6E0>Modal: ").Append(TextFormat.Rupiah(money)).Append(" | Kesehatan: ").Append(health).Append("%</color>\n");
            sb.Append("   <color=#99FFAA>-> ").Append(GetSurvivalNextHint(surv, bank, warung, time, onboarding)).Append("</color>\n");

            // 2. Mengungkap Korupsi
            var invSys = InvestigationSystem.Instance;
            int clues = invSys != null ? invSys.ClueCount : 0;
            int totalClues = invSys != null ? invSys.TotalClues : InvestigationSystem.AllClues.Length;
            bool exposed = invSys != null && invSys.CorruptionExposed;

            string obj2Tag = exposed
                ? "<color=#7CFC8A>[TERUNGKAP]</color>"
                : "<color=#FFE088>[" + clues + "/" + totalClues + " bukti]</color>";

            sb.Append("<b>2. Mengungkap Korupsi</b> ").Append(obj2Tag).Append("\n");
            sb.Append("   <color=#99FFAA>-> ").Append(GetCorruptionNextHint(invSys)).Append("</color>\n");

            // 3. Mengendalikan Karhutla
            var fireSys = FirefightingMission.Instance;
            var disSys = DisasterSystem.Instance;
            int firebreaks = fireSys != null ? fireSys.CompletedFirebreaks : 0;
            int trees = fireSys != null ? fireSys.ExtinguishedTreesCount : 0;
            bool contained = fireSys != null && fireSys.IsFireContained;

            string obj3Tag = contained
                ? "<color=#7CFC8A>[TERKENDALI]</color>"
                : "<color=#FFE088>[Sekat " + firebreaks + "/" + FirefightingMission.RequiredFirebreaks + " | Padam " + trees + "]</color>";

            sb.Append("<b>3. Mengendalikan Karhutla</b> ").Append(obj3Tag).Append("\n");
            sb.Append("   <color=#99FFAA>-> ").Append(GetKarhutlaNextHint(fireSys, disSys)).Append("</color>");
        }

        private static string GetSurvivalNextHint(
            SurvivalSystem surv,
            BankruptcySystem bank,
            WarungSystem warung,
            TimeManager time,
            Day1OnboardingManager onboarding)
        {
            if (time != null && (time.DaysPlayed >= time.targetDaysPlayed || time.FinalDayEnded))
                return "Target bertahan hidup tercapai!";
            if (bank != null && bank.IsInFinancialCrisis)
                return "Modal kritis! Buka warung atau barter di pasar hari ini.";
            if (surv != null && (surv.Health < 45f || surv.Hunger > 75f || surv.Thirst > 75f || surv.Fatigue > 80f || (surv.SmokeExposure > 60f && !surv.IsMasked)))
                return "Kondisi tubuh menurun! Makan/minum dari inventaris [1-9] atau pakai masker.";
            if (onboarding != null && onboarding.IsActive)
                return "Ikuti Panduan Hari 1 di atas untuk memulai warung.";
            if (warung != null && warung.IsSurvivalBaseMode)
                return "Mode Posko Survival aktif. Kelola stok & jaga warga bertahan.";
            if (warung != null && warung.IsOpen)
                return "Layani pesanan pelanggan di meja [E] sebelum sesi berakhir.";
            if (warung != null && warung.CanOpenNow)
                return "Masak hidangan di Dapur [E], lalu buka warung di Papan Warung [E].";
            return "Jaga kesehatan, stok bahan, dan akhiri hari dengan tidur di Bale-bale [E].";
        }

        private static string GetCorruptionNextHint(InvestigationSystem invSys)
        {
            if (invSys == null) return "Kumpulkan bukti izin lahan ilegal di desa.";
            if (invSys.CorruptionExposed)
            {
                return "Skandal terbongkar! Pejabat: " + InvestigationSystem.GetStatusLabel(invSys.OfficialStatus)
                     + " | Mandor: " + InvestigationSystem.GetStatusLabel(invSys.ForemanStatus) + ".";
            }
            if (invSys.CanConfront)
                return "Momentum protes & bukti siap! Temui Mas Hendra / Pak Kades / Podium Balai Desa untuk konfrontasi.";
            if (invSys.CanExpose)
                return "Bukti cukup! Ikuti Aksi Protes Warga di Podium Balai Desa lalu temui Mas Hendra.";

            foreach (var clue in InvestigationSystem.AllClues)
            {
                if (!invSys.HasClue(clue.id))
                {
                    return "Cari bukti berikutnya di " + clue.locationName + ".";
                }
            }
            return "Lanjutkan penyelidikan bersama Mas Hendra.";
        }

        private static string GetKarhutlaNextHint(FirefightingMission fireSys, DisasterSystem disSys)
        {
            if (fireSys != null && fireSys.IsFireContained)
                return "Api terkendali! Pertahankan kondisi desa hingga akhir.";

            int firebreaks = fireSys != null ? fireSys.CompletedFirebreaks : 0;
            bool fireStarted = disSys != null && disSys.FireStarted;

            if (!fireStarted)
                return "Api belum menyebar. Siapkan sekat bakar di perbatasan utara (" + firebreaks + "/" + FirefightingMission.RequiredFirebreaks + ").";
            if (firebreaks < FirefightingMission.RequiredFirebreaks)
                return "Bangun sekat bakar di utara (" + firebreaks + "/" + FirefightingMission.RequiredFirebreaks + ") & siram pohon terbakar.";
            return "Padamkan titik api pohon terbakar di hutan menggunakan air.";
        }
    }
}
