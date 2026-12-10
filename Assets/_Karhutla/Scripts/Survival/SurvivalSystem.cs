using System;
using UnityEngine;

namespace Karhutla
{
    /// <summary>
    /// Sistem survival: Hunger, Thirst, Fatigue, Smoke Exposure (+ Health sebagai dampaknya).
    ///
    /// ASUMSI PROTOTYPE: semua meter berskala 0-100 dan "makin tinggi makin buruk".
    /// Angka laju dan ambang batas di bawah hanya nilai dummy untuk demonstrasi.
    /// Dihitung per menit SIMULASI (berlangganan TimeManager.OnMinutePassed). Karena waktu berbasis sesi,
    /// menit simulasi hanya berjalan saat pemain memakai jatah waktu atau tidur; berjalan kaki dan percakapan
    /// biasa tidak menambah lapar/haus/lelah (kecuali berlari: Fatigue naik per detik nyata).
    /// NILAI SEMENTARA: satu sesi = TimeManager.simulatedMinutesPerSection menit simulasi (default 480).
    /// </summary>
    public class SurvivalSystem : MonoBehaviour
    {
        public static SurvivalSystem Instance { get; private set; }

        [Header("Laju per jam game (Dikalibrasi agar berimbang & tidak terlalu drastis)")]
        [Tooltip("Laju rasa lapar per jam game. 2.5 = 20 poin per 1 sesi 8 jam.")]
        public float hungerPerHour = 2.5f;
        [Tooltip("Laju rasa haus per jam game. 3.75 = 30 poin per 1 sesi 8 jam.")]
        public float thirstPerHour = 3.75f;
        [Tooltip("Laju kelelahan per jam game. 2.0 = 16 poin per 1 sesi 8 jam.")]
        public float fatiguePerHour = 2.0f;
        public float nightFatigueMultiplier = 1.5f;
        [Tooltip("Tambahan Fatigue per detik nyata saat berlari.")]
        public float sprintFatiguePerSecond = 0.35f;

        [Header("Asap")]
        [Tooltip("Seberapa cepat Smoke Exposure mengejar nilai udara sekitar (per menit game).")]
        public float smokeFollowRate = 0.045f;
        [Tooltip("Seberapa cepat Smoke Exposure naik/turun per detik nyata saat berjalan di area asap.")]
        public float realTimeSmokeFollowRate = 0.7f;
        [Tooltip("Masker mengalikan paparan asap dengan nilai ini (0.25 = menyaring 75%).")]
        public float maskFilterFactor = 0.25f;

        [Header("Kesehatan")]
        public float smokeDamageThreshold = 60f;
        public float smokeDamageMax = 0.18f;
        [Tooltip("Damage kesehatan per detik nyata saat paparan asap melewati ambang bahaya.")]
        public float realTimeSmokeDamagePerSecond = 1.8f;

        [Header("Kondisi Fatal / Game Over (GDD Bab 7.7)")]
        [Tooltip("Jika true, kehabisan Health saat kebakaran aktif langsung memicu Game Over.")]
        public bool fatalDuringDisaster = true;
        [Tooltip("Batas maksimal pingsan di fase damai sebelum memicu Game Over.")]
        public int maxCollapsesBeforeGameOver = 2;

        public float Hunger { get; private set; }
        public float Thirst { get; private set; }
        public float Fatigue { get; private set; }
        public float SmokeExposure { get; private set; }
        public float Health { get; private set; }
        public int MaskMinutesLeft { get; private set; }
        public int CollapseCount { get; private set; }
        public bool IsMasked => MaskMinutesLeft > 0;
        public bool IsSleeping { get; set; }

        public bool CanSprint => Fatigue < 90f;

        /// <summary>Pengali kecepatan jalan akibat kondisi tubuh.</summary>
        public float SpeedMultiplier
        {
            get
            {
                float m = 1f;
                if (Fatigue > 80f) m *= 0.75f;
                if (SmokeExposure > 70f) m *= 0.8f;
                return m;
            }
        }

        public event Action OnCollapsed;

        private Vector3 respawnPosition;
        private bool lowHealthWarned;

        private void Awake()
        {
            Instance = this;
            Hunger = 10f;
            Thirst = 10f;
            Fatigue = 5f;
            SmokeExposure = 0f;
            Health = 100f;
        }

        private void Start()
        {
            if (PlayerController.Instance != null) respawnPosition = PlayerController.Instance.transform.position;
            if (TimeManager.Instance != null) TimeManager.Instance.OnMinutePassed += Tick;
        }

        private void OnDestroy()
        {
            if (TimeManager.Instance != null) TimeManager.Instance.OnMinutePassed -= Tick;
            if (Instance == this) Instance = null;
        }

        private void Update()
        {
            if (GameState.InputLocked) return;

            // Berlari membuat cepat lelah (dihitung per detik nyata).
            var player = PlayerController.Instance;
            if (player != null && player.IsSprinting)
            {
                Fatigue = Mathf.Clamp(Fatigue + sprintFatiguePerSecond * Time.deltaTime, 0f, 100f);
            }

            // Paparan asap juga berjalan real-time saat pemain berada di area kebakaran/asap
            var disaster = DisasterSystem.Instance;
            if (disaster != null && disaster.FireStarted && player != null)
            {
                float ambientSmoke = disaster.GetSmokeIntensityAt(player.transform.position);
                float target = ambientSmoke * 100f * (IsMasked ? maskFilterFactor : 1f);
                float rate = target > SmokeExposure ? realTimeSmokeFollowRate : realTimeSmokeFollowRate * 0.5f;
                SmokeExposure = Mathf.Clamp(SmokeExposure + (target - SmokeExposure) * Mathf.Clamp01(rate * Time.deltaTime), 0f, 100f);

                if (SmokeExposure >= smokeDamageThreshold && realTimeSmokeDamagePerSecond > 0f)
                {
                    float dmg = (SmokeExposure - smokeDamageThreshold) / (100f - smokeDamageThreshold) * realTimeSmokeDamagePerSecond * Time.deltaTime;
                    Health = Mathf.Clamp(Health - dmg, 0f, 100f);
                    CheckHealthState();
                }
            }
        }

        private void CheckHealthState()
        {
            if (Health > 0f && Health <= 25f && !lowHealthWarned)
            {
                lowHealthWarned = true;
                Notifier.Show("PERINGATAN KRITIS: Kesehatanmu sangat rendah (" + Mathf.RoundToInt(Health) + "%)! Segera makan, minum, pakai masker, atau istirahat!");
            }
            else if (Health > 40f)
            {
                lowHealthWarned = false;
            }

            if (Health <= 0f) Collapse();
        }

        /// <summary>Dipanggil tiap 1 menit waktu game.</summary>
        private void Tick()
        {
            // Saat Plot Point Skip otomatis (lompatan beberapa minggu cerita), kebutuhan survival tidak dikuras agar pemain tidak pingsan/mati di luar layar
            if (PlotPointSkipManager.Instance != null && PlotPointSkipManager.Instance.IsPlotSkipping) return;

            var time = TimeManager.Instance;

            // 1) Lapar, haus, lelah
            float k = IsSleeping ? 0.5f : 1f;
            Hunger = Mathf.Clamp(Hunger + hungerPerHour / 60f * k, 0f, 100f);
            Thirst = Mathf.Clamp(Thirst + thirstPerHour / 60f * k, 0f, 100f);

            if (IsSleeping)
            {
                Fatigue = Mathf.Clamp(Fatigue - 0.4f, 0f, 100f);
            }
            else
            {
                float mult = (time != null && time.Period == TimeOfDay.Malam) ? nightFatigueMultiplier : 1f;
                Fatigue = Mathf.Clamp(Fatigue + fatiguePerHour / 60f * mult, 0f, 100f);
            }

            // 2) Paparan asap: mengejar kadar asap di posisi pemain (dikurangi masker).
            float ambientSmoke = 0f;
            var disaster = DisasterSystem.Instance;
            var player = PlayerController.Instance;
            if (disaster != null && player != null) ambientSmoke = disaster.GetSmokeIntensityAt(player.transform.position);

            float target = ambientSmoke * 100f * (IsMasked ? maskFilterFactor : 1f);
            SmokeExposure = Mathf.Clamp(SmokeExposure + (target - SmokeExposure) * smokeFollowRate, 0f, 100f);

            if (MaskMinutesLeft > 0) MaskMinutesLeft--;

            // 3) Dampak ke kesehatan
            float damage = 0f;
            if (Hunger >= 100f) damage += 0.15f;
            if (Thirst >= 100f) damage += 0.25f;
            if (Fatigue >= 100f) damage += 0.10f;
            if (SmokeExposure >= smokeDamageThreshold)
            {
                damage += (SmokeExposure - smokeDamageThreshold) / (100f - smokeDamageThreshold) * smokeDamageMax;
            }

            if (damage > 0f)
            {
                Health -= damage;
            }
            else if (Hunger < 60f && Thirst < 60f && Fatigue < 80f && SmokeExposure < 30f)
            {
                Health += 0.1f;
            }
            Health = Mathf.Clamp(Health, 0f, 100f);

            if (Health > 0f && Health <= 25f && !lowHealthWarned)
            {
                lowHealthWarned = true;
                Notifier.Show("PERINGATAN KRITIS: Kesehatanmu sangat rendah (" + Mathf.RoundToInt(Health) + "%)! Segera makan, minum, pakai masker, atau istirahat!");
            }
            else if (Health > 40f)
            {
                lowHealthWarned = false;
            }

            if (Health <= 0f) Collapse();
        }

        /// <summary>Pulihkan kondisi tubuh dari data simpan.</summary>
        public void RestoreState(float hunger, float thirst, float fatigue, float smoke, float health, int maskMinutes)
        {
            Hunger = Mathf.Clamp(hunger, 0f, 100f);
            Thirst = Mathf.Clamp(thirst, 0f, 100f);
            Fatigue = Mathf.Clamp(fatigue, 0f, 100f);
            SmokeExposure = Mathf.Clamp(smoke, 0f, 100f);
            Health = Mathf.Clamp(health, 1f, 100f);
            MaskMinutesLeft = Mathf.Max(0, maskMinutes);
            IsSleeping = false;
        }

        public void ApplyItem(ItemDefinition item)
        {
            Hunger = Mathf.Clamp(Hunger - item.HungerRestore, 0f, 100f);
            Thirst = Mathf.Clamp(Thirst - item.ThirstRestore, 0f, 100f);
            Fatigue = Mathf.Clamp(Fatigue - item.FatigueRestore, 0f, 100f);
            if (item.MaskMinutes > 0) MaskMinutesLeft = item.MaskMinutes;
            if (item.HealthRestore > 0f) Health = Mathf.Clamp(Health + item.HealthRestore, 0f, 100f);
            if (item.SmokeRelief > 0f) SmokeExposure = Mathf.Clamp(SmokeExposure - item.SmokeRelief, 0f, 100f);
        }

        /// <summary>Damage instan ke kesehatan (mis. dari tanah gambut ambles atau air tercemar).</summary>
        public void TakeDamage(float amount, string cause = "")
        {
            if (amount <= 0f) return;
            AudioManager.Instance?.PlayPlayerDamage();
            Health = Mathf.Clamp(Health - amount, 0f, 100f);
            if (Health <= 0f) Collapse();
        }

        public void AddFatigue(float amount)
        {
            if (amount <= 0f) return;
            Fatigue = Mathf.Clamp(Fatigue + amount, 0f, 100f);
        }

        public void RestoreThirst(float amount)
        {
            if (amount <= 0f) return;
            Thirst = Mathf.Clamp(Thirst - amount, 0f, 100f);
        }

        /// <summary>Menangani kondisi Health <= 0: pingsan atau Game Over Survival Failure (GDD Bab 7.7).</summary>
        private void Collapse()
        {
            CollapseCount++;
            bool isDisaster = DisasterSystem.Instance != null && DisasterSystem.Instance.FireStarted;
            bool isFatal = (fatalDuringDisaster && isDisaster) || CollapseCount >= Mathf.Max(1, maxCollapsesBeforeGameOver);

            if (isFatal && EndingManager.Instance != null)
            {
                Health = 0f;
                OnCollapsed?.Invoke();
                EndingManager.Instance.TriggerEndingScreen("Kondisi fisik gagal bertahan (Survival Failure)");
                return;
            }

            int remaining = Mathf.Max(0, maxCollapsesBeforeGameOver - CollapseCount);
            Notifier.Show("Kamu pingsan! Warga membawamu ke dekat warung. (Batas pingsan tersisa: " + remaining + ")");
            Health = 50f;
            SmokeExposure = 20f;
            Hunger = Mathf.Min(Hunger, 60f);
            Thirst = Mathf.Min(Thirst, 60f);
            Fatigue = Mathf.Min(Fatigue, 60f);
            lowHealthWarned = false;

            if (PlayerController.Instance != null) PlayerController.Instance.TeleportTo(respawnPosition);
            OnCollapsed?.Invoke();
        }
    }
}
