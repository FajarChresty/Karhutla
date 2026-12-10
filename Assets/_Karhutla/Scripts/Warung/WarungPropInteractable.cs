using UnityEngine;

namespace Karhutla
{
    public enum WarungPropKind
    {
        KipasAngin,
        Dispenser,
        MejaTV,
        SpeakerFoto,
        Toilet
    }

    /// <summary>
    /// Komponen interaktif untuk properti denah Warung & Rumah Pemain
    /// (Kipas Angin, Dispenser, Meja TV, Meja Kecil Speaker/Foto, Toilet).
    /// </summary>
    public class WarungPropInteractable : InteractableBase
    {
        public WarungPropKind kind = WarungPropKind.KipasAngin;
        [Tooltip("Transform baling-baling untuk Kipas Angin.")]
        public Transform fanBlades;
        [Tooltip("Renderer layar TV untuk Meja TV.")]
        public Renderer tvScreenRenderer;

        private bool isOn = false;

        private void Update()
        {
            if (kind == WarungPropKind.KipasAngin && isOn && fanBlades != null)
            {
                fanBlades.Rotate(0f, 0f, 540f * Time.deltaTime, Space.Self);
            }
        }

        public override string GetPrompt()
        {
            switch (kind)
            {
                case WarungPropKind.KipasAngin:
                    return isOn ? "Matikan Kipas Angin" : "Nyalakan Kipas Angin";
                case WarungPropKind.Dispenser:
                    return "Minum Air dari Dispenser";
                case WarungPropKind.MejaTV:
                    return isOn ? "Matikan TV" : "Nyalakan TV (Berita Desa)";
                case WarungPropKind.SpeakerFoto:
                    return isOn ? "Matikan Speaker & Lihat Foto" : "Putar Musik di Speaker & Lihat Foto";
                case WarungPropKind.Toilet:
                    return "Gunakan Toilet & Cuci Muka";
                default:
                    return promptText;
            }
        }

        public override void Interact()
        {
            switch (kind)
            {
                case WarungPropKind.KipasAngin:
                    isOn = !isOn;
                    Notifier.Show(isOn ? "Kipas angin dinyalakan. Ruangan terasa lebih sejuk." : "Kipas angin dimatikan.");
                    break;

                case WarungPropKind.Dispenser:
                    if (SurvivalSystem.Instance != null)
                    {
                        SurvivalSystem.Instance.RestoreThirst(25f);
                        Notifier.Show("Minum air segar dari dispenser. Rasa haus berkurang (-25 Haus).");
                    }
                    else
                    {
                        Notifier.Show("Air dispenser terasa segar.");
                    }
                    break;

                case WarungPropKind.MejaTV:
                    isOn = !isOn;
                    if (tvScreenRenderer != null)
                    {
                        tvScreenRenderer.material.color = isOn ? new Color(0.25f, 0.55f, 0.85f) : new Color(0.08f, 0.08f, 0.1f);
                    }
                    if (isOn)
                    {
                        string status = DisasterSystem.Instance != null && DisasterSystem.Instance.FireStarted
                            ? "Siaran Berita TV: Status siaga kabut asap karhutla di wilayah gambut."
                            : "Siaran Berita TV: Prakiraan cuaca musim kemarau panjang melanda wilayah desa.";
                        Notifier.Show(status);
                    }
                    else
                    {
                        Notifier.Show("TV dimatikan.");
                    }
                    break;

                case WarungPropKind.SpeakerFoto:
                    isOn = !isOn;
                    Notifier.Show(isOn
                        ? "Musik pelan diputar dari speaker. Foto kenangan keluarga di atas meja kecil tampak hangat."
                        : "Speaker dimatikan.");
                    break;

                case WarungPropKind.Toilet:
                    if (SurvivalSystem.Instance != null)
                    {
                        SurvivalSystem.Instance.ApplyItem(new ItemDefinition("toilet_wash", "Cuci Muka", "", 0, Color.white, fatigue: 8f, smokeRelief: 6f));
                    }
                    Notifier.Show("Mencuci muka di toilet. Badan terasa lebih segar.");
                    break;
            }
        }
    }
}
