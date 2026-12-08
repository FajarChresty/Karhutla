using UnityEngine;

namespace Karhutla
{
    // [NOTE - Fase Kebakaran] Event protes warga di Balai Desa setelah isu korupsi mencuat.
    /// <summary>
    /// Titik interaktif Aksi Protes Warga di Balai Desa (GDD Bab 4.3, 7.6).
    /// Tersedia setelah insiden korupsi mencuat (Hari >= 30 atau sudah ada bukti penyelidikan).
    /// Memakai 1 sesi waktu, meningkatkan hubungan dengan warga, dan menjadi bagian progres melawan pejabat korup.
    /// </summary>
    public class ProtestEventSpot : InteractableBase
    {
        [Header("Aturan Aksi Protes")]
        public int unlockDay = 30;
        public float relationshipBoost = 5f;
        public float fatigueCost = 10f;

        private int lastProtestDay = -1;

        private bool IsUnlocked()
        {
            var tm = TimeManager.Instance;
            var inv = InvestigationSystem.Instance;
            if (inv != null && (inv.ClueCount > 0 || inv.CorruptionExposed)) return true;
            return tm != null && tm.Day >= unlockDay;
        }

        public override bool CanInteract()
        {
            var tm = TimeManager.Instance;
            if (tm != null && tm.FinalDayEnded) return false;
            return true;
        }

        public override string GetPrompt()
        {
            var inv = InvestigationSystem.Instance;
            if (inv != null && inv.CorruptionExposed)
                return "Podium Balai Desa (Skandal Korupsi Sudah Dibongkar)";

            if (inv != null && inv.CanConfront)
                return "Pimpin Konfrontasi Korupsi di Balai Desa!";

            if (!IsUnlocked())
                return "Balai Desa: Aksi Protes (terbuka setelah isu korupsi mencuat / Hari " + unlockDay + ")";

            var tm = TimeManager.Instance;
            if (tm != null && lastProtestDay == tm.Day)
                return "Aksi Protes Warga (sudah dilakukan hari ini)";

            return "Ikut Aksi Protes Warga di Balai Desa (1 sesi)";
        }

        public override void Interact()
        {
            var inv = InvestigationSystem.Instance;
            if (inv != null && inv.CanConfront)
            {
                ModalManager.Show(
                    "KONFRONTASI PUBLIK DI BALAI DESA",
                    "Warga desa dan Mas Hendra sudah berkumpul di Balai Desa dengan " + inv.ClueCount + " bukti dokumen ilegal.\n\n"
                    + "Apakah kamu siap memimpin konfrontasi terbuka terhadap Pak Kades Surya dan Mandor Tejo sekarang?",
                    "Mulai Konfrontasi Sekarang", "Nanti Saja",
                    choice =>
                    {
                        if (choice == 0) inv.StartConfrontationSequence("Konfrontasi di Balai Desa");
                    });
                return;
            }

            if (inv != null && inv.CorruptionExposed)
            {
                Notifier.Show("Skandal korupsi sudah terbongkar! Pejabat: "
                    + InvestigationSystem.GetStatusLabel(inv.OfficialStatus)
                    + " | Mandor: " + InvestigationSystem.GetStatusLabel(inv.ForemanStatus));
                return;
            }

            if (!IsUnlocked())
            {
                Notifier.Show("Belum ada momentum aksi protes. Kumpulkan bukti korupsi atau tunggu isu mencuat (Hari " + unlockDay + ").");
                return;
            }

            var tm = TimeManager.Instance;
            if (tm != null && lastProtestDay == tm.Day)
            {
                Notifier.Show("Aksi protes hari ini sudah dilaksanakan. Lanjutkan besok atau kumpulkan bukti tambahan.");
                return;
            }

            var activities = TimeActivityManager.Instance;
            if (activities == null || tm == null) return;

            TimeCost cost = tm.CostFromSections(1);
            activities.Request(
                "Aksi Protes Warga di Balai Desa",
                cost,
                afterSpend: () => ApplyProtestEffects(tm));
        }

        private void ApplyProtestEffects(TimeManager tm)
        {
            lastProtestDay = tm.Day;
            if (SurvivalSystem.Instance != null)
                SurvivalSystem.Instance.AddFatigue(fatigueCost);

            if (InvestigationSystem.Instance != null)
                InvestigationSystem.Instance.RecordProtest();

            if (RelationshipSystem.Instance != null)
            {
                foreach (string id in RelationshipSystem.Instance.RegisteredIds)
                {
                    // Mandor Tejo tidak senang dengan aksi protes
                    float delta = id.Contains("Mandor") ? -4f : relationshipBoost;
                    RelationshipSystem.Instance.Modify(id, delta, "aksi protes warga");
                }
            }

            AudioManager.Instance?.PlayUiClick();
            DayReportSystem.LogActivity("Mengikuti Aksi Protes Warga di Balai Desa");
            Notifier.Show("Aksi protes berjalan tertib! Dukungan warga menguat untuk menuntut keadilan.");

            var inv = InvestigationSystem.Instance;
            if (inv != null && inv.CanConfront)
            {
                ModalManager.Show(
                    "MOMENTUM KONFRONTASI TERCAPAI!",
                    "Aksi protes warga memuncak dan kamu sudah memegang " + inv.ClueCount + " bukti dokumen korupsi.\n"
                    + "Lanjutkan konfrontasi terbuka sekarang atau bicaralah dengan Mas Hendra / Pak Kades!",
                    "Konfrontasi Sekarang", "Lanjut Nanti",
                    choice =>
                    {
                        if (choice == 0) inv.StartConfrontationSequence("Konfrontasi di Balai Desa");
                    });
            }
        }
    }
}
