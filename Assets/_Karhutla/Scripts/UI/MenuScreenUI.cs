using UnityEngine;
using UnityEngine.UI;

namespace Karhutla
{
    /// <summary>
    /// Satu panel di tengah layar yang menampilkan layar menu aktif (gudang/kulkas, pasar, barter, laporan, pilihan).
    /// Hanya MEMBACA MenuScreenRegistry.Active; logika ada di masing-masing manager.
    /// </summary>
    public class MenuScreenUI : MonoBehaviour
    {
        private RectTransform panelRect;
        private GameObject panelObject;
        private Text titleText;
        private Text bodyText;
        private Text footerText;
        private float refreshTimer;
        private bool wasModalMode;

        private void Start()
        {
            panelRect = UIFactory.CreatePanel(UIFactory.Canvas.transform, "Panel Layar Menu", new Color(0.04f, 0.05f, 0.09f, 0.94f));
            UIFactory.Place(panelRect, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, -20f), new Vector2(920f, 660f));
            panelObject = panelRect.gameObject;

            titleText = UIFactory.CreateText(panelRect, "Judul", 34, TextAnchor.UpperCenter, new Color(1f, 0.9f, 0.4f));
            titleText.fontStyle = FontStyle.Bold;
            UIFactory.Stretch(titleText.rectTransform, 30f, 0f, 30f, 22f);

            bodyText = UIFactory.CreateText(panelRect, "Isi", 24, TextAnchor.UpperLeft, Color.white);
            UIFactory.Stretch(bodyText.rectTransform, 45f, 80f, 45f, 85f);

            footerText = UIFactory.CreateText(panelRect, "Petunjuk", 22, TextAnchor.LowerCenter, new Color(0.7f, 1f, 0.7f));
            UIFactory.Stretch(footerText.rectTransform, 30f, 22f, 30f, 0f);

            panelObject.SetActive(false);
        }

        private void Update()
        {
            if (panelObject == null) return;

            var screen = MenuScreenRegistry.Active;
            bool show = screen != null && screen.IsOpen;
            if (panelObject.activeSelf != show)
            {
                panelObject.SetActive(show);
                if (show) panelRect.SetAsLastSibling();
            }
            if (!show) return;

            bool isModal = screen is ModalManager;
            if (isModal != wasModalMode)
            {
                wasModalMode = isModal;
                if (isModal)
                {
                    UIFactory.Place(panelRect, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, -15f), new Vector2(820f, 520f));
                    titleText.fontSize = 28;
                    bodyText.fontSize = 21;
                }
                else
                {
                    UIFactory.Place(panelRect, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, -20f), new Vector2(920f, 660f));
                    titleText.fontSize = 34;
                    bodyText.fontSize = 24;
                }
            }

            refreshTimer -= Time.unscaledDeltaTime;
            if (refreshTimer > 0f) return;
            refreshTimer = 0.05f;

            titleText.text = screen.Title;
            bodyText.text = screen.Body;
            footerText.text = screen.Footer;
        }
    }
}
