using System.Collections.Generic;
using UnityEngine;

namespace Karhutla
{
    /// <summary>
    /// Pengelola Audio terpusat:
    /// - BGM crossfade otomatis antara suasana damai (siang/malam) dan darurat bencana.
    /// - Ambien asap/angin yang menyesuaikan intensitas bencana.
    /// - SFX Pool untuk efek suara UI, warung, dapur, dialog, waktu, dan bahaya.
    ///
    /// Semua AudioClip disiapkan sebagai slot di Inspector; jika belum diisi (null),
    /// pemanggilan tetap aman tanpa error atau warning.
    /// </summary>
    public class AudioManager : MonoBehaviour
    {
        public static AudioManager Instance { get; private set; }

        [Header("Musik Latar (BGM)")]
        public AudioClip bgmPeacefulDay;
        public AudioClip bgmPeacefulNight;
        public AudioClip bgmDisasterAlert;
        public AudioClip bgmDisasterEmergency;
        public float bgmCrossfadeSeconds = 2f;

        [Header("Suara Ambien")]
        public AudioClip ambientVillageWind;
        public AudioClip ambientFireAndSmoke;

        [Header("Efek Suara (SFX)")]
        public AudioClip sfxUiClick;
        public AudioClip sfxDialogueBlip;
        public AudioClip sfxWarungOpen;
        public AudioClip sfxWarungClose;
        public AudioClip sfxCookStart;
        public AudioClip sfxCookDone;
        public AudioClip sfxServeSuccess;
        public AudioClip sfxCashRegister;
        public AudioClip sfxFireAlert;
        public AudioClip sfxTimeAdvance;
        public AudioClip sfxPlayerDamage;

        [Header("Konfigurasi Pool")]
        public int sfxPoolSize = 8;

        private AudioSource bgmA;
        private AudioSource bgmB;
        private bool bgmAIsPrimary = true;
        private float crossfadeTimer = 1f;
        private AudioClip currentBgmClip;

        private AudioSource ambientWindSource;
        private AudioSource ambientFireSource;
        private readonly List<AudioSource> sfxPool = new List<AudioSource>();
        private int sfxNextIndex;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
            SetupSources();
        }

        private void Start()
        {
            GameSettings.EnsureLoaded();
            RefreshVolumes();

            if (DisasterSystem.Instance != null)
                DisasterSystem.Instance.OnDangerChanged += HandleDangerChanged;
            if (TimeManager.Instance != null)
            {
                TimeManager.Instance.OnPeriodChanged += HandlePeriodChanged;
                TimeManager.Instance.OnDayChanged += HandleDayChanged;
            }

            UpdateContextualAudio();
        }

        private void OnDestroy()
        {
            if (DisasterSystem.Instance != null)
                DisasterSystem.Instance.OnDangerChanged -= HandleDangerChanged;
            if (TimeManager.Instance != null)
            {
                TimeManager.Instance.OnPeriodChanged -= HandlePeriodChanged;
                TimeManager.Instance.OnDayChanged -= HandleDayChanged;
            }
            if (Instance == this) Instance = null;
        }

        private void SetupSources()
        {
            bgmA = CreateSource("BGM_A", true);
            bgmB = CreateSource("BGM_B", true);
            ambientWindSource = CreateSource("Ambient_Wind", true);
            ambientFireSource = CreateSource("Ambient_Fire", true);

            for (int i = 0; i < Mathf.Max(2, sfxPoolSize); i++)
            {
                sfxPool.Add(CreateSource("SFX_" + i, false));
            }
        }

        private AudioSource CreateSource(string childName, bool loop)
        {
            var go = new GameObject(childName);
            go.transform.SetParent(transform, false);
            var src = go.AddComponent<AudioSource>();
            src.playOnAwake = false;
            src.loop = loop;
            src.spatialBlend = 0f; // 2D
            return src;
        }

        private void Update()
        {
            UpdateBgmCrossfade();
            UpdateAmbientVolumes();
        }

        public void RefreshVolumes()
        {
            UpdateBgmCrossfade();
            UpdateAmbientVolumes();
        }

        private void HandleDangerChanged(DangerLevel level)
        {
            if (level >= DangerLevel.Bahaya) PlayFireAlert();
            UpdateContextualAudio();
        }

        private void HandlePeriodChanged(TimeOfDay period)
        {
            UpdateContextualAudio();
        }

        private void HandleDayChanged(int day)
        {
            UpdateContextualAudio();
        }

        /// <summary>Memilih BGM dan ambien yang sesuai dengan waktu dan tingkat bencana.</summary>
        public void UpdateContextualAudio()
        {
            var dis = DisasterSystem.Instance;
            var tm = TimeManager.Instance;

            AudioClip desiredBgm = bgmPeacefulDay;
            if (dis != null && dis.FireStarted)
            {
                desiredBgm = dis.CurrentDanger >= DangerLevel.Bahaya
                    ? (bgmDisasterEmergency != null ? bgmDisasterEmergency : bgmDisasterAlert)
                    : (bgmDisasterAlert != null ? bgmDisasterAlert : bgmDisasterEmergency);
            }
            else if (tm != null && tm.Period == TimeOfDay.Malam && bgmPeacefulNight != null)
            {
                desiredBgm = bgmPeacefulNight;
            }

            if (desiredBgm != null && desiredBgm != currentBgmClip)
            {
                CrossfadeBgm(desiredBgm);
            }

            if (ambientVillageWind != null && !ambientWindSource.isPlaying)
            {
                ambientWindSource.clip = ambientVillageWind;
                ambientWindSource.Play();
            }

            if (ambientFireAndSmoke != null && dis != null && dis.FireStarted && !ambientFireSource.isPlaying)
            {
                ambientFireSource.clip = ambientFireAndSmoke;
                ambientFireSource.Play();
            }
        }

        public void CrossfadeBgm(AudioClip nextClip)
        {
            if (nextClip == null || nextClip == currentBgmClip) return;
            currentBgmClip = nextClip;

            bgmAIsPrimary = !bgmAIsPrimary;
            AudioSource incoming = bgmAIsPrimary ? bgmA : bgmB;
            incoming.clip = nextClip;
            incoming.volume = 0f;
            incoming.Play();
            crossfadeTimer = 0f;
        }

        private void UpdateBgmCrossfade()
        {
            float targetVol = GameSettings.BgmVolume;
            float dur = Mathf.Max(0.1f, bgmCrossfadeSeconds);
            if (crossfadeTimer < 1f)
            {
                crossfadeTimer = Mathf.Min(1f, crossfadeTimer + Time.unscaledDeltaTime / dur);
            }

            AudioSource primary = bgmAIsPrimary ? bgmA : bgmB;
            AudioSource secondary = bgmAIsPrimary ? bgmB : bgmA;

            if (primary != null) primary.volume = targetVol * crossfadeTimer;
            if (secondary != null)
            {
                secondary.volume = targetVol * (1f - crossfadeTimer);
                if (crossfadeTimer >= 1f && secondary.isPlaying) secondary.Stop();
            }
        }

        private void UpdateAmbientVolumes()
        {
            float baseAmb = GameSettings.BgmVolume * 0.5f;
            var dis = DisasterSystem.Instance;
            float fireIntensity = 0f;
            if (dis != null && dis.FireStarted)
            {
                fireIntensity = Mathf.Clamp01(0.25f + dis.SmokeAtPlayer * 0.75f);
            }

            if (ambientWindSource != null)
                ambientWindSource.volume = baseAmb * (1f - fireIntensity * 0.6f);
            if (ambientFireSource != null)
                ambientFireSource.volume = baseAmb * fireIntensity;
        }

        // ================= Pemutar SFX =================

        public void PlaySfx(AudioClip clip, float volumeScale = 1f, float pitchJitter = 0f)
        {
            if (clip == null || sfxPool.Count == 0) return;
            var src = sfxPool[sfxNextIndex];
            sfxNextIndex = (sfxNextIndex + 1) % sfxPool.Count;

            src.pitch = pitchJitter > 0f ? Random.Range(1f - pitchJitter, 1f + pitchJitter) : 1f;
            src.volume = GameSettings.SfxVolume * Mathf.Clamp01(volumeScale);
            src.PlayOneShot(clip);
        }

        public void PlayUiClick() => PlaySfx(sfxUiClick, 0.85f);
        public void PlayDialogueBlip() => PlaySfx(sfxDialogueBlip, 0.5f, 0.08f);
        public void PlayWarungOpen() => PlaySfx(sfxWarungOpen);
        public void PlayWarungClose() => PlaySfx(sfxWarungClose);
        public void PlayCookStart() => PlaySfx(sfxCookStart);
        public void PlayCookDone() => PlaySfx(sfxCookDone);
        public void PlayServeSuccess() => PlaySfx(sfxServeSuccess);
        public void PlayCashRegister() => PlaySfx(sfxCashRegister);
        public void PlayFireAlert() => PlaySfx(sfxFireAlert);
        public void PlayTimeAdvance() => PlaySfx(sfxTimeAdvance);
        public void PlayPlayerDamage() => PlaySfx(sfxPlayerDamage);
    }
}
