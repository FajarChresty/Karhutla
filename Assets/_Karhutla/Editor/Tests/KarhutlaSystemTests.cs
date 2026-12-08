using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;

namespace Karhutla.Tests
{
    public class KarhutlaSystemTests
    {
        private readonly List<GameObject> createdObjects = new List<GameObject>();
        private string previousSaveJson;
        private bool hadPreviousSave;

        private T CreateComponent<T>(string name = null) where T : Component
        {
            var go = new GameObject(name ?? typeof(T).Name);
            createdObjects.Add(go);
            var comp = go.AddComponent<T>();
            // Di EditMode, Unity tidak memanggil Awake() otomatis saat AddComponent.
            typeof(T).GetMethod("Awake", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public)
                ?.Invoke(comp, null);
            return comp;
        }

        [SetUp]
        public void SetUp()
        {
            hadPreviousSave = PlayerPrefs.HasKey("Karhutla.GameSave.v1");
            previousSaveJson = hadPreviousSave ? PlayerPrefs.GetString("Karhutla.GameSave.v1") : null;
            GameState.SetInputLocked(false);
        }

        [TearDown]
        public void TearDown()
        {
            for (int i = createdObjects.Count - 1; i >= 0; i--)
            {
                if (createdObjects[i] != null)
                {
                    foreach (var mb in createdObjects[i].GetComponents<MonoBehaviour>())
                    {
                        if (mb == null) continue;
                        mb.GetType().GetMethod("OnDestroy", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public)
                            ?.Invoke(mb, null);
                    }
                    Object.DestroyImmediate(createdObjects[i]);
                }
            }
            createdObjects.Clear();

            if (hadPreviousSave)
            {
                PlayerPrefs.SetString("Karhutla.GameSave.v1", previousSaveJson);
            }
            else
            {
                PlayerPrefs.DeleteKey("Karhutla.GameSave.v1");
            }
            PlayerPrefs.Save();
            GameState.SetInputLocked(false);
        }

        [Test]
        public void SaveAndLoad_PreservesCinematicFlags_Day40AndDay75()
        {
            var time = CreateComponent<TimeManager>();
            var inv = CreateComponent<Inventory>();
            var story = CreateComponent<ScriptedStorylineEventManager>();
            var saveSystem = CreateComponent<GameSaveSystem>();

            time.RestoreState(42, TimeOfDay.Pagi, 4, 0, 42 * 1440, 42, 0, false);
            inv.SetMoney(50000);
            story.RestoreState(true, false);

            Assert.IsTrue(saveSystem.Save(true), "Save harus berhasil.");

            // Simulasikan state baru sebelum Load (mis. sesi baru / nilai default)
            story.RestoreState(false, false);
            time.RestoreState(1, TimeOfDay.Pagi, 4, 0, 0, 1, 0, false);

            Assert.IsTrue(saveSystem.Load(true), "Load harus berhasil.");
            Assert.IsTrue(story.Day40Played, "day40Played harus dipulihkan menjadi true.");
            Assert.IsFalse(story.Day75Played, "day75Played harus dipulihkan menjadi false.");
            Assert.AreEqual(42, time.Day);

            // Uji saat kedua sinematik sudah diputar (hari >= 75)
            time.RestoreState(80, TimeOfDay.Siang, 2, 0, 80 * 1440, 80, 0, false);
            story.RestoreState(true, true);
            Assert.IsTrue(saveSystem.Save(true), "Save hari 80 harus berhasil.");

            story.RestoreState(false, false);
            Assert.IsTrue(saveSystem.Load(true), "Load hari 80 harus berhasil.");
            Assert.IsTrue(story.Day40Played, "day40Played harus tetap true setelah Load.");
            Assert.IsTrue(story.Day75Played, "day75Played harus dipulihkan menjadi true setelah Load.");
        }

        [Test]
        public void SecondHalfTransition_SynchronizesBankruptcyAndWarung_AtFireStartDay()
        {
            var time = CreateComponent<TimeManager>();
            var inv = CreateComponent<Inventory>();
            var disaster = CreateComponent<DisasterSystem>();
            var warung = CreateComponent<WarungSystem>();
            var bankruptcy = CreateComponent<BankruptcySystem>();

            inv.SetMoney(0);
            inv.Container.Clear(); // Hapus bekal awal (Air) agar stok makanan/minuman benar-benar 0

            // 1. Paruh pertama (sebelum FireStartDay, api belum mulai)
            int earlyDay = disaster.FireStartDay - 10;
            time.RestoreState(earlyDay, TimeOfDay.Pagi, 4, 0, earlyDay * 1440, earlyDay, 0, false);

            Assert.IsFalse(DisasterSystem.IsSecondHalf(earlyDay));
            Assert.IsFalse(warung.IsSurvivalBaseMode, "Warung tidak boleh dalam mode survival di paruh pertama.");
            bankruptcy.EvaluateFinancialHealth(earlyDay);
            Assert.IsTrue(bankruptcy.IsInFinancialCrisis, "Kebangkrutan harus aktif dievaluasi di paruh pertama.");
            Assert.AreEqual(1, bankruptcy.ConsecutiveCriticalDays);

            // 2. Titik transisi tepat di FireStartDay (meski DisasterSystem.Update belum sempat menyalakan FireStarted)
            int transitionDay = disaster.FireStartDay;
            time.RestoreState(transitionDay, TimeOfDay.Pagi, 4, 0, transitionDay * 1440, transitionDay, 0, false);

            Assert.IsTrue(DisasterSystem.IsSecondHalf(transitionDay));
            Assert.IsTrue(warung.IsSurvivalBaseMode, "Warung harus menutup operasional tepat saat day >= FireStartDay.");
            Assert.IsFalse(warung.CanOpenNow, "Warung tidak boleh bisa dibuka di paruh kedua.");

            bankruptcy.EvaluateFinancialHealth(transitionDay);
            Assert.IsFalse(bankruptcy.IsInFinancialCrisis, "Penalti kebangkrutan harus berhenti saat warung ditutup di paruh kedua.");
            Assert.AreEqual(0, bankruptcy.ConsecutiveCriticalDays);
        }

        [Test]
        public void SecondHalfTransition_SynchronizesBankruptcyAndWarung_WhenFireStartedEarly()
        {
            var time = CreateComponent<TimeManager>();
            var inv = CreateComponent<Inventory>();
            var disaster = CreateComponent<DisasterSystem>();
            var warung = CreateComponent<WarungSystem>();
            var bankruptcy = CreateComponent<BankruptcySystem>();

            inv.SetMoney(0);
            inv.Container.Clear(); // Hapus bekal awal (Air) agar stok makanan/minuman benar-benar 0
            int earlyDay = 20;
            time.RestoreState(earlyDay, TimeOfDay.Pagi, 4, 0, earlyDay * 1440, earlyDay, 0, false);

            // Simulasikan api sudah aktif lebih awal (mis. via debug)
            disaster.RestoreState(true, true, earlyDay * 1440, 0f);

            Assert.IsTrue(DisasterSystem.IsSecondHalf(earlyDay));
            Assert.IsTrue(warung.IsSurvivalBaseMode, "Warung harus nonaktif saat api sudah aktif.");
            bankruptcy.EvaluateFinancialHealth(earlyDay);
            Assert.IsFalse(bankruptcy.IsInFinancialCrisis, "Pemain tidak boleh terkena penalti bangkrut saat warung sudah ditutup.");
            Assert.AreEqual(0, bankruptcy.ConsecutiveCriticalDays);
        }

        [Test]
        public void GameInput_PauseAndCancel_RespectInputLockedState()
        {
            GameState.SetInputLocked(true);
            Assert.IsFalse(GameInput.PausePressed, "PausePressed tidak boleh aktif saat InputLocked == true.");

            GameState.SetInputLocked(false);
            // Tidak ada tombol Esc yang ditekan di EditMode, pastikan properti aman diakses tanpa exception
            Assert.IsFalse(GameInput.PausePressed);
            Assert.IsFalse(GameInput.CancelPressed);
            Assert.IsFalse(GameInput.EscapePressed);
        }

        [Test]
        public void Timeline_SynchronizedWithSupervisor120Days()
        {
            var time = CreateComponent<TimeManager>();
            var timeline = CreateComponent<DisasterTimeline>();
            var disaster = CreateComponent<DisasterSystem>();

            Assert.AreEqual(120, time.totalDays, "Total hari kalender harus 120 hari (4 bulan) sesuai arahan supervisor.");
            Assert.AreEqual(4, TimeManager.TotalMonths, "Total bulan harus 4 bulan.");
            Assert.AreEqual(60, time.targetDaysPlayed, "Target hari gameplay aktif harus 60 hari.");
            Assert.AreEqual(20, timeline.earlySignsDay, "Tanda awal harus di Hari 20.");
            Assert.AreEqual(40, timeline.corruptionIncidentDay, "Insiden korupsi harus di Hari 40.");
            Assert.AreEqual(75, timeline.fireStartDay, "Kebakaran mulai harus di Hari 75.");
            Assert.AreEqual(75, disaster.FireStartDay);
            Assert.IsFalse(DisasterSystem.IsSecondHalf(74));
            Assert.IsTrue(DisasterSystem.IsSecondHalf(75));
        }

        [Test]
        public void CentralizedDebugFlag_DisablesAllDebugShortcuts()
        {
            try
            {
                GameState.SetDebugShortcutsOverride(false);
                Assert.IsFalse(GameState.DebugShortcutsEnabled);
                Assert.IsFalse(GameInput.DebugFirePressed);
                Assert.IsFalse(GameInput.DebugTimeUnitPressed);
                Assert.IsFalse(GameInput.DebugNextSectionPressed);
                Assert.IsFalse(GameInput.DebugNextDayPressed);
                Assert.IsFalse(GameInput.DebugPlotSkipPressed);
                Assert.IsFalse(GameInput.DebugEventDay40Pressed);
                Assert.IsFalse(GameInput.DebugEventDay75Pressed);
                Assert.IsFalse(GameInput.DebugRelationUpPressed);
                Assert.IsFalse(GameInput.DebugRelationDownPressed);
                Assert.IsFalse(GameInput.DebugRelationResetPressed);

                GameState.SetDebugShortcutsOverride(true);
                Assert.IsTrue(GameState.DebugShortcutsEnabled);
            }
            finally
            {
                GameState.SetDebugShortcutsOverride(null);
            }
        }

        [Test]
        public void Day1Onboarding_AdvancesThroughAllFourStepsAndCompletesOnDay2()
        {
            var time = CreateComponent<TimeManager>();
            var report = CreateComponent<DayReportSystem>();
            var warung = CreateComponent<WarungSystem>();
            var onboarding = CreateComponent<Day1OnboardingManager>();
            onboarding.showWelcomeModal = false;

            time.RestoreState(1, TimeOfDay.Pagi, 4, 0, 0, 1, 0, false);
            Assert.AreEqual(OnboardingStep.PrepareIngredients, onboarding.CurrentStep);

            // Step 1 -> 2: Memasak di dapur
            DayReportSystem.LogCooked(ItemDatabase.Nasi, 2);
            onboarding.EvaluateProgress();
            Assert.AreEqual(OnboardingStep.OpenWarung, onboarding.CurrentStep);

            // Step 2 -> 3: Membuka warung
            DayReportSystem.LogSession();
            onboarding.EvaluateProgress();
            Assert.AreEqual(OnboardingStep.ServeCustomers, onboarding.CurrentStep);

            // Step 3 -> 4: Selesai melayani pelanggan / sesi warung selesai
            // (WarungSystem.IsOpen == false dan WarungSessions > 0 menandakan sesi selesai)
            onboarding.EvaluateProgress();
            Assert.AreEqual(OnboardingStep.Sleep, onboarding.CurrentStep);

            // Step 4 -> Completed: Tidur menuju Hari 2
            time.RestoreState(2, TimeOfDay.Pagi, 4, 0, 1440, 2, 0, false);
            onboarding.EvaluateProgress();
            Assert.AreEqual(OnboardingStep.Completed, onboarding.CurrentStep);
            Assert.IsTrue(onboarding.IsCompleted);
        }

        [Test]
        public void QuestTracker_Shows3MainObjectivesAndDynamicNextStepHints()
        {
            var time = CreateComponent<TimeManager>();
            var inv = CreateComponent<Inventory>();
            var investigation = CreateComponent<InvestigationSystem>();
            var fire = CreateComponent<FirefightingMission>();
            var onboarding = CreateComponent<Day1OnboardingManager>();
            onboarding.showWelcomeModal = false;

            time.RestoreState(1, TimeOfDay.Pagi, 4, 0, 0, 1, 0, false);

            string initialText = QuestTrackerUI.BuildTrackerText(false);
            StringAssert.Contains("PANDUAN HARI 1", initialText);
            StringAssert.Contains("1. Bertahan Hidup & Warung", initialText);
            StringAssert.Contains("2. Mengungkap Korupsi", initialText);
            StringAssert.Contains("3. Mengendalikan Karhutla", initialText);
            StringAssert.Contains("Arsip Balai Desa", initialText);
            StringAssert.Contains("sekat bakar", initialText);

            // Simulasikan progres: kumpulkan 3 bukti korupsi & 3 sekat bakar, dan selesaikan onboarding
            investigation.CollectClue(InvestigationSystem.ClueKonsesi);
            investigation.CollectClue(InvestigationSystem.ClueKwitansi);
            investigation.CollectClue(InvestigationSystem.CluePetaBakar);
            fire.CompleteFirebreakZone("Sektor Barat");
            fire.CompleteFirebreakZone("Sektor Tengah");
            fire.CompleteFirebreakZone("Sektor Timur");
            onboarding.SkipTutorial();

            string updatedText = QuestTrackerUI.BuildTrackerText(false);
            Assert.IsFalse(updatedText.Contains("PANDUAN HARI 1"), "Panduan Hari 1 harus hilang setelah selesai/dilewati.");
            StringAssert.Contains("3/4 bukti", updatedText);
            StringAssert.Contains("Mas Hendra", updatedText);
            StringAssert.Contains("[TERKENDALI]", updatedText);
        }

        [Test]
        public void SaveAndLoad_PreservesDay1OnboardingState()
        {
            var time = CreateComponent<TimeManager>();
            var inv = CreateComponent<Inventory>();
            var onboarding = CreateComponent<Day1OnboardingManager>();
            var saveSystem = CreateComponent<GameSaveSystem>();

            time.RestoreState(1, TimeOfDay.Pagi, 4, 0, 0, 1, 0, false);
            onboarding.RestoreState((int)OnboardingStep.ServeCustomers, true);

            Assert.IsTrue(saveSystem.Save(true));

            onboarding.RestoreState((int)OnboardingStep.PrepareIngredients, false);
            Assert.IsTrue(saveSystem.Load(true));
            Assert.AreEqual(OnboardingStep.ServeCustomers, onboarding.CurrentStep);
            Assert.IsTrue(onboarding.IntroShown);
        }

        [Test]
        public void CommunityEvent_BranchesDialogueAndOptions_ByPlayerRelationshipTier()
        {
            string prevRel = PlayerPrefs.HasKey("Karhutla.Relationships.v1") ? PlayerPrefs.GetString("Karhutla.Relationships.v1") : null;
            string prevComm = PlayerPrefs.HasKey("Karhutla.CommunityEvents.v1") ? PlayerPrefs.GetString("Karhutla.CommunityEvents.v1") : null;
            try
            {
                var rel = CreateComponent<RelationshipSystem>();
                rel.saveToPlayerPrefs = false;
                rel.loadSavedOnStart = false;
                rel.Register("Pak Joko", "Pak Joko", new SocialProfile { startingValue = -20f });
                rel.Register("Pak Tejo", "Pak Tejo", new SocialProfile { startingValue = 0f });

                var comm = CreateComponent<CommunityEventManager>();
                var ev = comm.authoredEvents.Find(e => e.id == "evt_joko_tejo_kanal");
                Assert.IsNotNull(ev, "Event evt_joko_tejo_kanal harus ada.");

                // 1. Hubungan Dingin dengan Pak Joko -> dialog cabang rendah & opsi kompromi (butuh Teman) terkunci
                string[] lowLines = comm.GetBranchedDialogueLines(ev);
                Assert.IsTrue(lowLines.Length > ev.dialogueLines.Length, "Dialog harus bercabang saat hubungan Dingin.");
                StringAssert.Contains("jarang bertegur sapa", string.Join("\n", lowLines));

                Assert.IsFalse(comm.IsOptionUnlocked(ev.options[1], out string lockReason));
                StringAssert.Contains("Teman", lockReason);

                // 2. Naikkan hubungan Pak Joko ke Teman -> dialog cabang tinggi & opsi kompromi terbuka
                rel.Modify("Pak Joko", 50f, "test"); // -20 + 50 = 30 (>= 25 Teman)
                string[] highLines = comm.GetBranchedDialogueLines(ev);
                StringAssert.Contains("sudah akrab", string.Join("\n", highLines));

                Assert.IsTrue(comm.IsOptionUnlocked(ev.options[1], out _));
                comm.ResolveEvent(ev, 1);
                Assert.IsTrue(ev.isResolved);
                Assert.AreEqual(1, ev.chosenOptionIndex);
            }
            finally
            {
                if (prevRel != null) PlayerPrefs.SetString("Karhutla.Relationships.v1", prevRel);
                else PlayerPrefs.DeleteKey("Karhutla.Relationships.v1");
                if (prevComm != null) PlayerPrefs.SetString("Karhutla.CommunityEvents.v1", prevComm);
                else PlayerPrefs.DeleteKey("Karhutla.CommunityEvents.v1");
                PlayerPrefs.Save();
            }
        }

        [Test]
        public void Investigation_ProgressesFromCluesToProtestConfrontationAndStatusChange()
        {
            var invSys = CreateComponent<InvestigationSystem>();
            Assert.AreEqual(OfficialInvestigationStatus.AktifMenjabat, invSys.OfficialStatus);
            Assert.AreEqual(ForemanInvestigationStatus.AktifBertugas, invSys.ForemanStatus);

            // Kumpulkan 3 bukti
            invSys.CollectClue(InvestigationSystem.ClueKonsesi);
            invSys.CollectClue(InvestigationSystem.ClueKwitansi);
            invSys.CollectClue(InvestigationSystem.CluePetaBakar);

            Assert.IsTrue(invSys.CanExpose);
            Assert.IsFalse(invSys.CanConfront, "Konfrontasi belum siap sebelum ada aksi protes warga.");
            Assert.IsFalse(invSys.ExposeCorruption(), "ExposeCorruption harus menunggu aksi protes warga.");
            Assert.AreEqual(OfficialInvestigationStatus.TertekanProtes, invSys.OfficialStatus);
            Assert.AreEqual(ForemanInvestigationStatus.DiawasiWarga, invSys.ForemanStatus);

            // Lakukan aksi protes warga
            invSys.RecordProtest();
            Assert.AreEqual(1, invSys.ProtestCount);
            Assert.IsTrue(invSys.CanConfront, "Konfrontasi harus terbuka setelah bukti cukup & protes dilakukan.");

            // Jalankan konfrontasi -> membongkar korupsi dan mengubah status pejabat & mandor sebelum ending
            invSys.StartConfrontationSequence("Konfrontasi Uji");
            Assert.IsTrue(invSys.CorruptionExposed);
            Assert.AreEqual(OfficialInvestigationStatus.DiprosesHukum, invSys.OfficialStatus);
            Assert.AreEqual(ForemanInvestigationStatus.Ditahan, invSys.ForemanStatus);
        }

        [Test]
        public void SaveAndLoad_PreservesInvestigationProtestAndStatus()
        {
            var time = CreateComponent<TimeManager>();
            var inv = CreateComponent<Inventory>();
            var invSys = CreateComponent<InvestigationSystem>();
            var saveSystem = CreateComponent<GameSaveSystem>();

            time.RestoreState(45, TimeOfDay.Siang, 3, 0, 45 * 1440, 45, 0, false);
            invSys.CollectClue(InvestigationSystem.ClueKonsesi);
            invSys.CollectClue(InvestigationSystem.ClueKwitansi);
            invSys.CollectClue(InvestigationSystem.CluePetaBakar);
            invSys.RecordProtest();
            invSys.ExposeCorruption();

            Assert.IsTrue(saveSystem.Save(true));

            invSys.RestoreState(new List<string>(), false, 0, 0, 0);
            Assert.IsFalse(invSys.CorruptionExposed);
            Assert.AreEqual(0, invSys.ProtestCount);

            Assert.IsTrue(saveSystem.Load(true));
            Assert.IsTrue(invSys.CorruptionExposed);
            Assert.AreEqual(1, invSys.ProtestCount);
            Assert.AreEqual(3, invSys.ClueCount);
            Assert.AreEqual(OfficialInvestigationStatus.DiprosesHukum, invSys.OfficialStatus);
            Assert.AreEqual(ForemanInvestigationStatus.Ditahan, invSys.ForemanStatus);
        }
    }
}
