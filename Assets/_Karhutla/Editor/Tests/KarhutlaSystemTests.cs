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
    }
}
