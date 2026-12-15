using UnityEngine;

namespace Karhutla
{
    /// <summary>
    /// Penyimpanan & penerapan pengaturan permainan (audio, kamera, tampilan/kontrol).
    /// Disimpan otomatis lewat PlayerPrefs agar bertahan antar sesi Play.
    /// </summary>
    public static class GameSettings
    {
        private const string KeyMaster = "Karhutla.Set.MasterVol";
        private const string KeyBgm = "Karhutla.Set.BgmVol";
        private const string KeySfx = "Karhutla.Set.SfxVol";
        private const string KeySens = "Karhutla.Set.CamSens";
        private const string KeyInvertY = "Karhutla.Set.InvertY";
        private const string KeyMouseLook = "Karhutla.Set.MouseLook";
        private const string KeyQuality = "Karhutla.Set.Quality";

        private static bool loaded;

        public static float MasterVolume { get; private set; } = 1f;
        public static float BgmVolume { get; private set; } = 0.7f;
        public static float SfxVolume { get; private set; } = 0.85f;
        public static float CameraSensitivity { get; private set; } = 0.12f;
        public static bool InvertY { get; private set; } = false;
        public static bool MouseLook { get; private set; } = false;
        public static int QualityLevel { get; private set; } = 1;

        public static void EnsureLoaded()
        {
            if (loaded) return;
            loaded = true;
            MasterVolume = Mathf.Clamp01(PlayerPrefs.GetFloat(KeyMaster, 1f));
            BgmVolume = Mathf.Clamp01(PlayerPrefs.GetFloat(KeyBgm, 0.7f));
            SfxVolume = Mathf.Clamp01(PlayerPrefs.GetFloat(KeySfx, 0.85f));
            CameraSensitivity = Mathf.Clamp(PlayerPrefs.GetFloat(KeySens, 0.12f), 0.04f, 0.50f);
            InvertY = PlayerPrefs.GetInt(KeyInvertY, 0) == 1;
            MouseLook = PlayerPrefs.GetInt(KeyMouseLook, 0) == 1;
            int maxQ = Mathf.Max(0, QualitySettings.names.Length - 1);
            QualityLevel = Mathf.Clamp(PlayerPrefs.GetInt(KeyQuality, Mathf.Min(1, maxQ)), 0, maxQ);
            Apply();
        }

        public static void SetMasterVolume(float v) { EnsureLoaded(); MasterVolume = Mathf.Clamp01(v); PlayerPrefs.SetFloat(KeyMaster, MasterVolume); Apply(); }
        public static void SetBgmVolume(float v) { EnsureLoaded(); BgmVolume = Mathf.Clamp01(v); PlayerPrefs.SetFloat(KeyBgm, BgmVolume); Apply(); }
        public static void SetSfxVolume(float v) { EnsureLoaded(); SfxVolume = Mathf.Clamp01(v); PlayerPrefs.SetFloat(KeySfx, SfxVolume); Apply(); }
        public static void SetCameraSensitivity(float v) { EnsureLoaded(); CameraSensitivity = Mathf.Clamp(v, 0.04f, 0.50f); PlayerPrefs.SetFloat(KeySens, CameraSensitivity); Apply(); }
        public static void SetInvertY(bool v) { EnsureLoaded(); InvertY = v; PlayerPrefs.SetInt(KeyInvertY, v ? 1 : 0); Apply(); }
        public static void SetMouseLook(bool v) { EnsureLoaded(); MouseLook = v; PlayerPrefs.SetInt(KeyMouseLook, v ? 1 : 0); Apply(); }
        public static void SetQualityLevel(int q)
        {
            EnsureLoaded();
            int maxQ = Mathf.Max(0, QualitySettings.names.Length - 1);
            QualityLevel = Mathf.Clamp(q, 0, maxQ);
            PlayerPrefs.SetInt(KeyQuality, QualityLevel);
            Apply();
        }

        public static void ToggleFullscreen()
        {
            Screen.fullScreen = !Screen.fullScreen;
        }

        public static void Apply()
        {
            AudioListener.volume = MasterVolume;
            if (AudioManager.Instance != null) AudioManager.Instance.RefreshVolumes();

            var cam = CameraFollow.Instance;
            if (cam != null)
            {
                cam.lookSensitivity = CameraSensitivity;
                cam.dragSensitivity = CameraSensitivity * 2f;
                cam.invertY = InvertY;
                cam.mouseLook = !cam.lockToFixedAngle && MouseLook;
            }

            if (QualitySettings.names.Length > 0 && QualitySettings.GetQualityLevel() != QualityLevel)
            {
                QualitySettings.SetQualityLevel(QualityLevel, false);
            }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            loaded = false;
        }
    }
}
