using System;
using UnityEngine;

namespace Karhutla
{
    /// <summary>
    /// Tahapan Tutorial / Onboarding Hari 1.
    /// </summary>
    public enum OnboardingStep
    {
        PrepareIngredients = 0,
        OpenWarung = 1,
        ServeCustomers = 2,
        Sleep = 3,
        Completed = 4
    }

    /// <summary>
    /// Mengelola alur Tutorial / Onboarding Hari 1 (menyiapkan bahan, membuka warung,
    /// melayani pelanggan, dan tidur) menggunakan panel UI yang sudah ada (ModalManager & Notifier).
    /// </summary>
    public class Day1OnboardingManager : MonoBehaviour
    {
        public static Day1OnboardingManager Instance { get; private set; }

        [Header("Pengaturan Onboarding")]
        [Tooltip("Tampilkan modal sambutan Hari 1 secara otomatis saat permainan baru dimulai.")]
        public bool showWelcomeModal = true;

        public OnboardingStep CurrentStep { get; private set; } = OnboardingStep.PrepareIngredients;
        public bool IntroShown { get; private set; }
        public bool IsActive => CurrentStep != OnboardingStep.Completed;
        public bool IsCompleted => CurrentStep == OnboardingStep.Completed;

        public event Action<OnboardingStep> OnStepChanged;

        private bool completionModalShown;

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

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void EnsureInGameplayScene()
        {
            if (TimeManager.Instance == null) return;
            if (Instance == null)
            {
                var go = new GameObject("Day1OnboardingManager");
                go.AddComponent<Day1OnboardingManager>();
            }
            if (QuestTrackerUI.Instance == null)
            {
                var uiGo = new GameObject("QuestTrackerUI");
                uiGo.AddComponent<QuestTrackerUI>();
            }
        }

        private void Update()
        {
            if (IsCompleted) return;

            var time = TimeManager.Instance;
            if (time == null) return;

            // Jika sudah melewati Hari 1 sebelum intro sempat muncul (mis. load/skip), langsung selesaikan.
            if (time.Day > 1 && !IntroShown && CurrentStep == OnboardingStep.PrepareIngredients)
            {
                CurrentStep = OnboardingStep.Completed;
                IntroShown = true;
                completionModalShown = true;
                return;
            }

            TryShowIntroModal();
            EvaluateProgress();
        }

        private void TryShowIntroModal()
        {
            if (!showWelcomeModal || IntroShown) return;
            if (GameMenuUI.Instance != null && GameMenuUI.Instance.IsMenuOpen) return;
            if (GameState.InputLocked) return;
            if (TimeManager.Instance == null || TimeManager.Instance.Day != 1) return;
            if (!MenuScreenRegistry.IsFree(null)) return;

            IntroShown = true;
            ModalManager.Show(
                "PANDUAN HARI 1: MEMULAI WARUNG",
                "Selamat datang di Desa Gambut! Mari jalankan alur dasar warung pada Hari 1:\n\n" +
                "1. <b>Siapkan Bahan & Masak</b>: Pergi ke Kompor di Dapur, tekan <b>[E]</b> untuk memasak.\n" +
                "2. <b>Buka Warung</b>: Pergi ke Papan Warung, tekan <b>[E]</b> untuk membuka warung.\n" +
                "3. <b>Layani Pelanggan</b>: Tekan <b>[E]</b> di meja untuk catat pesanan & antar makanan.\n" +
                "4. <b>Tidur</b>: Pulang ke Bale-bale dan tekan <b>[E]</b> untuk tidur menuju Hari 2.\n\n" +
                "Pantau langkah ini & 3 Objektif Utama di <b>Pelacak Objektif</b> (kiri atas, tombol <b>[J]</b>).",
                "Mulai Hari 1",
                "Lewati Tutorial",
                choice =>
                {
                    if (choice == 1)
                    {
                        SkipTutorial();
                    }
                    else
                    {
                        Notifier.Show("Tutorial Hari 1 aktif: Siapkan bahan & masak di Dapur [E].");
                    }
                },
                priority: 1);
        }

        /// <summary>
        /// Evaluasi progres langkah onboarding berdasarkan state sistem gameplay yang berjalan.
        /// </summary>
        public void EvaluateProgress()
        {
            if (IsCompleted) return;

            var time = TimeManager.Instance;
            if (time != null && time.Day > 1)
            {
                CompleteOnboarding(showModal: true);
                return;
            }

            var warung = WarungSystem.Instance;
            var report = DayReportSystem.Instance != null ? DayReportSystem.Instance.Current : null;

            bool hasCooked = report != null && report.Cooked.Count > 0;
            bool warungOpen = warung != null && warung.IsOpen;
            bool warungSessionStarted = warungOpen || (report != null && report.WarungSessions > 0);
            bool customerServed = (warung != null && warung.TodayServed >= 1)
                || (warung != null && !warung.IsOpen && report != null && report.WarungSessions > 0);

            switch (CurrentStep)
            {
                case OnboardingStep.PrepareIngredients:
                    if (warungOpen)
                    {
                        AdvanceTo(customerServed ? OnboardingStep.Sleep : OnboardingStep.ServeCustomers);
                    }
                    else if (hasCooked)
                    {
                        AdvanceTo(OnboardingStep.OpenWarung);
                    }
                    break;

                case OnboardingStep.OpenWarung:
                    if (warung != null && warung.TodayServed >= 1)
                    {
                        AdvanceTo(OnboardingStep.Sleep);
                    }
                    else if (warungSessionStarted)
                    {
                        AdvanceTo(OnboardingStep.ServeCustomers);
                    }
                    break;

                case OnboardingStep.ServeCustomers:
                    if (customerServed)
                    {
                        AdvanceTo(OnboardingStep.Sleep);
                    }
                    break;

                case OnboardingStep.Sleep:
                    if (time != null && time.Day > 1)
                    {
                        CompleteOnboarding(showModal: true);
                    }
                    break;
            }
        }

        private void AdvanceTo(OnboardingStep nextStep)
        {
            if (CurrentStep == nextStep || IsCompleted) return;
            CurrentStep = nextStep;
            OnStepChanged?.Invoke(CurrentStep);

            switch (nextStep)
            {
                case OnboardingStep.OpenWarung:
                    Notifier.Show("Langkah 1 selesai! Berikutnya: Buka warung di Papan Warung [E].");
                    break;
                case OnboardingStep.ServeCustomers:
                    Notifier.Show("Warung sudah buka! Catat pesanan di meja [E], lalu antar makanan ke pelanggan.");
                    break;
                case OnboardingStep.Sleep:
                    Notifier.Show("Pelanggan terlayani! Terakhir: Pergi ke Bale-bale [E] untuk tidur ke Hari 2.");
                    break;
            }
        }

        private void CompleteOnboarding(bool showModal)
        {
            if (IsCompleted) return;
            CurrentStep = OnboardingStep.Completed;
            IntroShown = true;
            OnStepChanged?.Invoke(CurrentStep);

            if (showModal && !completionModalShown)
            {
                completionModalShown = true;
                ModalManager.Show(
                    "TUTORIAL HARI 1 SELESAI!",
                    "Bagus! Kamu sudah menguasai alur dasar mengelola warung.\n\n" +
                    "Mulai sekarang, pantau terus <b>3 Objektif Utama</b> di Pelacak Objektif (kiri atas / tombol <b>[J]</b>):\n" +
                    "1. <b>Bertahan Hidup & Ekonomi Warung</b>: Jaga kesehatan & modal agar tidak bangkrut.\n" +
                    "2. <b>Mengungkap Korupsi</b>: Kumpulkan bukti di desa bersama Mas Hendra.\n" +
                    "3. <b>Mengendalikan Karhutla</b>: Bangun sekat bakar & bantu padamkan api saat musim kemarau memuncak.",
                    "Lanjutkan",
                    null,
                    null,
                    priority: 2);
            }
        }

        public void SkipTutorial()
        {
            if (IsCompleted) return;
            CurrentStep = OnboardingStep.Completed;
            IntroShown = true;
            completionModalShown = true;
            OnStepChanged?.Invoke(CurrentStep);
            Notifier.Show("Tutorial Hari 1 dilewati. Pantau 3 Objektif Utama di Pelacak Objektif [J].");
        }

        public void RestoreState(int step, bool introShown)
        {
            int clamped = Mathf.Clamp(step, 0, (int)OnboardingStep.Completed);
            CurrentStep = (OnboardingStep)clamped;
            IntroShown = introShown || CurrentStep == OnboardingStep.Completed;
            completionModalShown = CurrentStep == OnboardingStep.Completed;
            OnStepChanged?.Invoke(CurrentStep);
        }

        public string GetCurrentStepTitle()
        {
            switch (CurrentStep)
            {
                case OnboardingStep.PrepareIngredients: return "1. Siapkan bahan & masak di Dapur";
                case OnboardingStep.OpenWarung: return "2. Buka warung di Papan Warung";
                case OnboardingStep.ServeCustomers: return "3. Layani minimal 1 pelanggan";
                case OnboardingStep.Sleep: return "4. Tidur di Bale-bale (akhiri Hari 1)";
                default: return "Tutorial Hari 1 selesai";
            }
        }

        public string GetCurrentStepHint()
        {
            switch (CurrentStep)
            {
                case OnboardingStep.PrepareIngredients:
                    return "Dekati Kompor di dapur, tekan [E] untuk memasak (atau [Q] ganti menu).";
                case OnboardingStep.OpenWarung:
                    return "Dekati Papan Warung di depan toko, lalu tekan [E] untuk membuka warung.";
                case OnboardingStep.ServeCustomers:
                    return "Tunggu pelanggan duduk, tekan [E] di meja untuk catat pesanan, ambil makanan, lalu tekan [E] di meja untuk antar.";
                case OnboardingStep.Sleep:
                    return "Dekati Bale-bale (tempat tidur), tekan [E], lalu konfirmasi [E] untuk tidur ke Hari 2.";
                default:
                    return "Ikuti 3 Objektif Utama di bawah.";
            }
        }
    }
}
