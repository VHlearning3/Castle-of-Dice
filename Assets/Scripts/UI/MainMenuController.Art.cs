using UnityEngine;
using UnityEngine.UI;
using TMPro;
using CastleOfTheD20.Audio;
using CastleOfTheD20.Core;

namespace CastleOfTheD20.UI
{
    /// <summary>
    /// The title screen painted from the concept art (Vili, 2026-11-30, Konseptit/"Uusi Main Menu Cast of Dice.jpg"):
    /// the picture fills the screen (cropped, never stretched) and invisible buttons sit on the painted plates,
    /// glowing under the mouse. New Adventure, Continue and Rules keep their old names and actions; Options opens
    /// the music / sound volume window and Quit closes the game (a browser tab cannot be closed from the game, so on
    /// WebGL and in the Editor it tells the player to close the tab).
    /// </summary>
    public partial class MainMenuController
    {
        /// <summary>The concept art, 2048x1140 (multiple of 4 so WebGL can compress it).</summary>
        public const string MenuArtResource = "UI/MainMenu_Background";
        public const float MenuArtAspect = 2048f / 1140f;

        public const string QuitNoteText = "To leave Castle of Dice, close this browser tab.\nYour adventure is kept in the last save.";

        // The painted plates in the art, measured on the picture shown 2000 px wide (1115 px high), top-left origin
        public static readonly Rect NewAdventureArea = ArtRect(708f, 497f, 1282f, 618f);
        public static readonly Rect ContinueArea = ArtRect(722f, 637f, 1272f, 748f);
        public static readonly Rect RulesArea = ArtRect(742f, 778f, 1254f, 905f);
        public static readonly Rect OptionsArea = ArtRect(772f, 932f, 988f, 1004f);
        public static readonly Rect QuitArea = ArtRect(1008f, 932f, 1224f, 1004f);

        /// <summary>Whether Quit really closes the application here (not in a browser or the Editor).</summary>
        public static bool QuitClosesApplication
        {
            get
            {
#if UNITY_EDITOR || UNITY_WEBGL
                return false;
#else
                return true;
#endif
            }
        }

        private GameObject optionsPanel;
        private GameObject quitNotePanel;
        private Slider optionsMusicSlider;
        private Slider optionsSfxSlider;
        private TextMeshProUGUI optionsMusicValue;
        private TextMeshProUGUI optionsSfxValue;
        private static Sprite s_glowSprite;

        /// <summary>The Options volume window of the title screen (null until the menu is built).</summary>
        public GameObject OptionsPanel => optionsPanel;
        /// <summary>The "close the tab" note Quit shows in a browser (null until the menu is built).</summary>
        public GameObject QuitNotePanel => quitNotePanel;

        /// <summary>Builds (or re-wires) the menu now; Awake does this in play, tests call it in Edit Mode.</summary>
        public void EnsureMenuBuilt()
        {
            EnsureUIHierarchy();
        }

        /// <summary>Normalised (0..1, bottom-left origin) rectangle of a plate measured on the 2000x1115 picture.</summary>
        private static Rect ArtRect(float left, float top, float right, float bottom)
        {
            const float w = 2000f, h = 1115f;
            return Rect.MinMaxRect(left / w, 1f - bottom / h, right / w, 1f - top / h);
        }

        /// <summary>Builds the art title screen into <paramref name="panel"/>; false when the picture is missing.</summary>
        private bool TryBuildArtMenu(GameObject panel)
        {
            Sprite art = Resources.Load<Sprite>(MenuArtResource);
            if (art == null) return false;

            // Black behind the picture for very tall or wide windows
            Image bg = panel.GetComponent<Image>();
            if (bg != null) bg.color = Color.black;

            GameObject artObj = new GameObject("Menu_Art", typeof(RectTransform), typeof(Image), typeof(AspectRatioFitter));
            artObj.transform.SetParent(panel.transform, false);
            Stretch((RectTransform)artObj.transform);
            Image artImg = artObj.GetComponent<Image>();
            artImg.sprite = art;
            artImg.raycastTarget = false;
            AspectRatioFitter fitter = artObj.GetComponent<AspectRatioFitter>();
            fitter.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent;
            fitter.aspectRatio = MenuArtAspect;

            // The buttons live on the picture so they follow its crop and scale
            GameObject btnContainer = new GameObject("Menu_Buttons", typeof(RectTransform));
            btnContainer.transform.SetParent(artObj.transform, false);
            Stretch((RectTransform)btnContainer.transform);

            ArtButton(btnContainer.transform, "NewGame_Btn", "New Adventure", NewAdventureArea).onClick.AddListener(OpenClassSelection);
            ArtButton(btnContainer.transform, "Continue_Btn", "Continue", ContinueArea).onClick.AddListener(ContinueGame);
            ArtButton(btnContainer.transform, "Rules_Btn", "Rules & D20 Guide", RulesArea).onClick.AddListener(OpenRules);
            ArtButton(btnContainer.transform, "Options_Btn", "Options", OptionsArea).onClick.AddListener(OpenOptions);
            ArtButton(btnContainer.transform, "Quit_Btn", "Quit", QuitArea).onClick.AddListener(QuitGame);

            // Music attribution, small in the bottom-left corner
            GameObject creditObj = new GameObject("MusicCredit_Btn", typeof(RectTransform));
            creditObj.transform.SetParent(panel.transform, false);
            RectTransform creditRect = (RectTransform)creditObj.transform;
            creditRect.anchorMin = Vector2.zero;
            creditRect.anchorMax = Vector2.zero;
            creditRect.pivot = Vector2.zero;
            creditRect.anchoredPosition = new Vector2(18f, 10f);
            creditRect.sizeDelta = new Vector2(320f, 26f);
            TextMeshProUGUI creditTMP = creditObj.AddComponent<TextMeshProUGUI>();
            creditTMP.text = "<size=13><color=#C8BFA8>Music: <u><color=#E8D9A8>Scottish Harp (Pixabay)</color></u></color></size>";
            creditTMP.alignment = TextAlignmentOptions.BottomLeft;
            creditTMP.raycastTarget = true;
            creditObj.AddComponent<Button>().onClick.AddListener(OpenScottishHarpCredit);

            BuildClassSelectionModal(panel.transform);
            BuildRulesModal(panel.transform);
            BuildOptionsModal(panel.transform);
            BuildQuitNote(panel.transform);
            return true;
        }

        /// <summary>
        /// An invisible button over a painted plate: a soft gold glow under the mouse, brighter when pressed,
        /// and the plate darkens when the button is disabled (Continue without a save).
        /// </summary>
        private static Button ArtButton(Transform parent, string name, string label, Rect area)
        {
            GameObject obj = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button));
            obj.transform.SetParent(parent, false);
            RectTransform rect = (RectTransform)obj.transform;
            rect.anchorMin = area.min;
            rect.anchorMax = area.max;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;

            Image img = obj.GetComponent<Image>();
            img.sprite = GlowSprite();
            img.type = Image.Type.Sliced;
            img.color = Color.white;
            img.raycastTarget = true;

            Button btn = obj.GetComponent<Button>();
            btn.targetGraphic = img;
            btn.transition = Selectable.Transition.ColorTint;
            ColorBlock cb = btn.colors;
            cb.normalColor = new Color(1f, 1f, 1f, 0f);
            cb.selectedColor = new Color(1f, 1f, 1f, 0f);
            cb.highlightedColor = new Color(1f, 0.84f, 0.42f, 0.2f);
            cb.pressedColor = new Color(1f, 0.74f, 0.3f, 0.36f);
            cb.disabledColor = new Color(0.02f, 0.02f, 0.05f, 0.6f);
            cb.colorMultiplier = 1f;
            cb.fadeDuration = 0.08f;
            btn.colors = cb;
            Navigation nav = btn.navigation;
            nav.mode = Navigation.Mode.None;
            btn.navigation = nav;

            // The label is painted on the art; this text only names the button for tests and screen readers
            GameObject labelObj = new GameObject("Label", typeof(RectTransform));
            labelObj.transform.SetParent(obj.transform, false);
            Stretch((RectTransform)labelObj.transform);
            TextMeshProUGUI tmp = labelObj.AddComponent<TextMeshProUGUI>();
            tmp.text = label;
            tmp.alpha = 0f;
            tmp.raycastTarget = false;
            return btn;
        }

        /// <summary>A white rounded rectangle with feathered edges, 9-sliced so it fits any plate.</summary>
        private static Sprite GlowSprite()
        {
            if (s_glowSprite != null) return s_glowSprite;
            const int size = 64;
            const float radius = 24f;
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { name = "MainMenu_Glow", wrapMode = TextureWrapMode.Clamp };
            Color32[] px = new Color32[size * size];
            float c = (size - 1) * 0.5f;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    // Distance outside a rounded box, faded over the radius
                    float dx = Mathf.Max(Mathf.Abs(x - c) - (c - radius), 0f);
                    float dy = Mathf.Max(Mathf.Abs(y - c) - (c - radius), 0f);
                    float d = Mathf.Sqrt(dx * dx + dy * dy) / radius;
                    float a = Mathf.Clamp01(1f - d);
                    px[y * size + x] = new Color32(255, 255, 255, (byte)(a * a * 255f));
                }
            }
            tex.SetPixels32(px);
            tex.Apply(false, true);
            s_glowSprite = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect,
                new Vector4(radius + 2f, radius + 2f, radius + 2f, radius + 2f));
            return s_glowSprite;
        }

        private static void Stretch(RectTransform rect)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
        }

        #region Options

        public void OpenOptions()
        {
            if (SFXManager.Instance != null) SFXManager.Instance.PlaySFX(SFXClipType.ButtonClick);
            if (optionsPanel == null) return;

            float music = PlayerPrefs.GetFloat(PauseMenuUI.MusicVolumeKey, MusicManager.Instance != null ? MusicManager.Instance.MusicVolume : 0.7f);
            float sfx = PlayerPrefs.GetFloat(PauseMenuUI.SfxVolumeKey, SFXManager.Instance != null ? SFXManager.Instance.SFXVolume : 1f);
            optionsMusicSlider.SetValueWithoutNotify(music);
            optionsSfxSlider.SetValueWithoutNotify(sfx);
            optionsMusicValue.text = PauseMenuUI.VolumeLabel(music);
            optionsSfxValue.text = PauseMenuUI.VolumeLabel(sfx);

            optionsPanel.SetActive(true);
            optionsPanel.transform.SetAsLastSibling();
        }

        public void CloseOptions()
        {
            if (SFXManager.Instance != null) SFXManager.Instance.PlaySFX(SFXClipType.ButtonClick);
            if (optionsPanel != null) optionsPanel.SetActive(false);
        }

        private void BuildOptionsModal(Transform parent)
        {
            optionsPanel = Modal(parent, "OptionsModal", new Vector2(540f, 380f), out Transform box);
            PauseMenuUI.Text(box, "Title", "OPTIONS", new Vector2(0f, 140f), 38f, UITheme.GoldAccent);
            PauseMenuUI.Divider(box, "Title_Divider", new Vector2(0f, 108f), 380f);
            PauseMenuUI.Text(box, "Audio_Header", "AUDIO", new Vector2(0f, 76f), 16f, UITheme.GoldAccent).characterSpacing = 8f;
            optionsMusicSlider = PauseMenuUI.Slider(box, "Music", new Vector2(0f, 28f), PauseMenuUI.SetMusicVolume, out optionsMusicValue);
            optionsSfxSlider = PauseMenuUI.Slider(box, "Sound Effects", new Vector2(0f, -40f), PauseMenuUI.SetSfxVolume, out optionsSfxValue);
            PauseMenuUI.MenuButton(box, "CloseOptions_Btn", "Close", new Vector2(0f, -132f), UITheme.CreamText).onClick.AddListener(CloseOptions);
            optionsPanel.SetActive(false);
        }

        #endregion

        #region Quit

        /// <summary>Quit: closes the game, or in a browser / the Editor shows how to leave.</summary>
        public void QuitGame()
        {
            if (SFXManager.Instance != null) SFXManager.Instance.PlaySFX(SFXClipType.ButtonClick);
            if (QuitClosesApplication)
            {
                Application.Quit();
                return;
            }
            if (quitNotePanel != null)
            {
                quitNotePanel.SetActive(true);
                quitNotePanel.transform.SetAsLastSibling();
            }
        }

        public void CloseQuitNote()
        {
            if (SFXManager.Instance != null) SFXManager.Instance.PlaySFX(SFXClipType.ButtonClick);
            if (quitNotePanel != null) quitNotePanel.SetActive(false);
        }

        private void BuildQuitNote(Transform parent)
        {
            quitNotePanel = Modal(parent, "QuitNoteModal", new Vector2(560f, 260f), out Transform box);
            PauseMenuUI.Text(box, "Title", "FAREWELL, ADVENTURER", new Vector2(0f, 82f), 28f, UITheme.GoldAccent);
            PauseMenuUI.Divider(box, "Title_Divider", new Vector2(0f, 54f), 380f);
            TextMeshProUGUI note = PauseMenuUI.Text(box, "Note", QuitNoteText, new Vector2(0f, 2f), 19f, UITheme.CreamText);
            note.fontStyle = FontStyles.Normal;
            ((RectTransform)note.transform).sizeDelta = new Vector2(480f, 70f);
            PauseMenuUI.MenuButton(box, "CloseQuit_Btn", "Back", new Vector2(0f, -82f), UITheme.CreamText).onClick.AddListener(CloseQuitNote);
            quitNotePanel.SetActive(false);
        }

        #endregion

        /// <summary>A dimmed full-screen layer with a gold-framed box in the middle (same look as the pause menu).</summary>
        private static GameObject Modal(Transform parent, string name, Vector2 boxSize, out Transform box)
        {
            GameObject modal = new GameObject(name, typeof(RectTransform), typeof(Image));
            modal.transform.SetParent(parent, false);
            Stretch((RectTransform)modal.transform);
            Image dim = modal.GetComponent<Image>();
            dim.color = new Color(0.02f, 0.03f, 0.06f, 0.72f);
            dim.raycastTarget = true;

            GameObject boxObj = new GameObject(name + "_Box", typeof(RectTransform), typeof(Image));
            boxObj.transform.SetParent(modal.transform, false);
            ((RectTransform)boxObj.transform).sizeDelta = boxSize;
            PauseMenuUI.Framed(boxObj.GetComponent<Image>(), PauseMenuUI.PanelSprite, UITheme.PanelSlate);
            box = boxObj.transform;
            return modal;
        }
    }
}
