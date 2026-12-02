using System.Text;
using UnityEngine;

namespace Karhutla
{
    /// <summary>
    /// Menu variasi aktivitas sosial bersama NPC (GDD Bab 4.1 & 6.3).
    /// Menggantikan aksi generik "Habiskan waktu bersama" dengan pilihan aktivitas spesifik:
    /// Makan Bersama, Olahraga/Berenang, Ronda Malam, Bermain Bersama, dan Jalan Santai.
    /// Masing-masing memakai 1 sesi waktu dan memberi efek berbeda pada Fatigue, Hunger, Thirst, dan RelationshipSystem.
    /// </summary>
    public class SocialActivityManager : MonoBehaviour, IMenuScreen
    {
        public static SocialActivityManager Instance { get; private set; }

        private struct ActivityOption
        {
            public string title;
            public string description;
            public int costMoney;
            public float hungerDelta;   // negatif = mengurangi lapar
            public float thirstDelta;   // negatif = mengurangi haus
            public float fatigueDelta;  // negatif = mengurangi lelah
            public float extraRelation; // tambahan di atas OnDedicatedTime
            public bool nightOrDangerOnly;
        }

        private static readonly ActivityOption[] Options =
        {
            new ActivityOption
            {
                title = "Jalan Santai & Ngobrol",
                description = "Menghabiskan waktu santai keliling desa (+Relasi standar, +8 Lelah)",
                costMoney = 0, hungerDelta = 0f, thirstDelta = 0f, fatigueDelta = 8f, extraRelation = 0f, nightOrDangerOnly = false
            },
            new ActivityOption
            {
                title = "Makan Bersama",
                description = "Makan bersama di warung/kedai (Rp 10.000, -35 Lapar, -10 Lelah, +Relasi ekstra)",
                costMoney = 10000, hungerDelta = -35f, thirstDelta = -10f, fatigueDelta = -10f, extraRelation = 4f, nightOrDangerOnly = false
            },
            new ActivityOption
            {
                title = "Olahraga / Berenang Bersama",
                description = "Aktivitas fisik menyegarkan (-25 Lelah, +12 Lapar, +15 Haus, +Relasi baik)",
                costMoney = 0, hungerDelta = 12f, thirstDelta = 15f, fatigueDelta = -25f, extraRelation = 3f, nightOrDangerOnly = false
            },
            new ActivityOption
            {
                title = "Bermain Bersama",
                description = "Main gim / permainan tradisional (-20 Lelah, +5 Lapar, +Relasi baik)",
                costMoney = 0, hungerDelta = 5f, thirstDelta = 0f, fatigueDelta = -20f, extraRelation = 3f, nightOrDangerOnly = false
            },
            new ActivityOption
            {
                title = "Ronda Malam Bersama",
                description = "Menjaga keamanan desa saat malam/waspada (+15 Lelah, +Relasi tinggi)",
                costMoney = 0, hungerDelta = 5f, thirstDelta = 5f, fatigueDelta = 15f, extraRelation = 6f, nightOrDangerOnly = true
            }
        };

        public bool IsOpen { get; private set; }
        public string Title => targetNpc != null ? ("Aktivitas Sosial: " + targetNpc.npcName) : "Aktivitas Sosial";
        public string Body => bodyText;
        public string Footer => "[1-5 / Atas-Bawah] Pilih    [E / Enter] Mulai Aktivitas (1 Sesi)    [Esc / Q] Batal";

        private NpcController targetNpc;
        private int selectedIndex;
        private string bodyText = "";

        private void Awake() { Instance = this; }

        private void OnDestroy()
        {
            if (IsOpen) Close();
            if (Instance == this) Instance = null;
        }

        public void Open(NpcController npc)
        {
            if (npc == null || !MenuScreenRegistry.IsFree(this)) return;
            targetNpc = npc;
            selectedIndex = 0;
            IsOpen = true;
            MenuScreenRegistry.Active = this;
            GameState.SetInputLocked(true);
            RefreshBody();
        }

        public void Close()
        {
            IsOpen = false;
            targetNpc = null;
            MenuScreenRegistry.Release(this);
            GameState.SetInputLocked(false);
        }

        private void Update()
        {
            if (!IsOpen) return;

            if (GameInput.CancelPressed)
            {
                AudioManager.Instance?.PlayUiClick();
                Close();
                return;
            }

            if (GameInput.MenuUpPressed)
            {
                selectedIndex = (selectedIndex - 1 + Options.Length) % Options.Length;
                AudioManager.Instance?.PlayUiClick();
                RefreshBody();
                return;
            }

            if (GameInput.MenuDownPressed)
            {
                selectedIndex = (selectedIndex + 1) % Options.Length;
                AudioManager.Instance?.PlayUiClick();
                RefreshBody();
                return;
            }

            for (int i = 1; i <= Options.Length; i++)
            {
                if (GameInput.NumberPressed(i))
                {
                    selectedIndex = i - 1;
                    AudioManager.Instance?.PlayUiClick();
                    TryExecuteSelected();
                    return;
                }
            }

            if (GameInput.ConfirmPressed || GameInput.EnterPressed)
            {
                AudioManager.Instance?.PlayUiClick();
                TryExecuteSelected();
            }
        }

        private bool IsOptionAvailable(ActivityOption opt, out string reason)
        {
            if (opt.nightOrDangerOnly)
            {
                var tm = TimeManager.Instance;
                var dis = DisasterSystem.Instance;
                bool isNight = tm != null && tm.Period == TimeOfDay.Malam;
                bool isDanger = dis != null && dis.CurrentDanger >= DangerLevel.Waspada;
                if (!isNight && !isDanger)
                {
                    reason = "Hanya tersedia saat Malam atau status Waspada/Bencana";
                    return false;
                }
            }

            if (opt.costMoney > 0 && Inventory.Instance != null && Inventory.Instance.Money < opt.costMoney)
            {
                reason = "Uang kurang (" + TextFormat.Rupiah(opt.costMoney) + ")";
                return false;
            }

            reason = null;
            return true;
        }

        private void TryExecuteSelected()
        {
            var opt = Options[selectedIndex];
            if (!IsOptionAvailable(opt, out string reason))
            {
                Notifier.Show(reason);
                return;
            }

            var npc = targetNpc;
            Close();
            if (npc == null) return;

            var tm = TimeManager.Instance;
            var activities = TimeActivityManager.Instance;
            if (tm == null || activities == null) return;

            TimeCost cost = tm.CostFromSections(tm.costs.dedicatedTimeSections);
            activities.Request(
                opt.title + " bersama " + npc.npcName,
                cost,
                afterSpend: () =>
                {
                    if (opt.costMoney > 0 && Inventory.Instance != null)
                        Inventory.Instance.TrySpend(opt.costMoney);

                    ApplySurvivalEffects(opt);

                    var rel = RelationshipSystem.Instance;
                    if (rel != null)
                    {
                        float delta = rel.OnDedicatedTime(npc.NpcId);
                        if (opt.extraRelation > 0f)
                            delta += rel.Modify(npc.NpcId, opt.extraRelation, opt.title);
                        npc.NotifyRelationshipChange(delta);
                    }

                    DayReportSystem.LogActivity(opt.title + " bersama " + npc.npcName);
                    Notifier.Show("Kamu selesai " + opt.title + " bersama " + npc.npcName + ".");
                    npc.TriggerBondingAfterActivity();
                });
        }

        private static void ApplySurvivalEffects(ActivityOption opt)
        {
            var surv = SurvivalSystem.Instance;
            if (surv == null) return;

            if (opt.hungerDelta > 0f)
                surv.RestoreState(surv.Hunger + opt.hungerDelta, surv.Thirst, surv.Fatigue, surv.SmokeExposure, surv.Health, surv.MaskMinutesLeft);
            else if (opt.hungerDelta < 0f)
                surv.RestoreState(surv.Hunger + opt.hungerDelta, surv.Thirst, surv.Fatigue, surv.SmokeExposure, surv.Health, surv.MaskMinutesLeft);

            if (opt.thirstDelta > 0f)
                surv.RestoreState(surv.Hunger, surv.Thirst + opt.thirstDelta, surv.Fatigue, surv.SmokeExposure, surv.Health, surv.MaskMinutesLeft);
            else if (opt.thirstDelta < 0f)
                surv.RestoreThirst(-opt.thirstDelta);

            if (opt.fatigueDelta > 0f)
                surv.AddFatigue(opt.fatigueDelta);
            else if (opt.fatigueDelta < 0f)
                surv.RestoreState(surv.Hunger, surv.Thirst, surv.Fatigue + opt.fatigueDelta, surv.SmokeExposure, surv.Health, surv.MaskMinutesLeft);
        }

        private void RefreshBody()
        {
            var sb = new StringBuilder();
            sb.Append("Pilih aktivitas yang ingin dilakukan bersama ").Append(targetNpc != null ? targetNpc.npcName : "warga").Append(":\n\n");

            for (int i = 0; i < Options.Length; i++)
            {
                var opt = Options[i];
                bool avail = IsOptionAvailable(opt, out string reason);
                string prefix = i == selectedIndex ? "<b><color=#FFD166>> " : "  ";
                string suffix = i == selectedIndex ? "</color></b>" : "";
                string lockNote = avail ? "" : "  <color=#FF7777>[" + reason + "]</color>";

                sb.Append(prefix).Append("[").Append(i + 1).Append("] ").Append(opt.title).Append(suffix).Append(lockNote).Append("\n");
                sb.Append("      <size=20><color=#CCCCCC>").Append(opt.description).Append("</color></size>\n\n");
            }
            bodyText = sb.ToString();
        }
    }
}
