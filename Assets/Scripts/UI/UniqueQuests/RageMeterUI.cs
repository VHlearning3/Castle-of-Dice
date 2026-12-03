using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using TMPro;
using CastleOfTheD20.Audio;
using CastleOfTheD20.Core;
using CastleOfTheD20.World;

namespace CastleOfTheD20.UI
{
    /// <summary>
    /// The barbarian's rage meter (2026-12-03): a vertical bar and a HEAVE button. Holding the button (or Space)
    /// builds rage, faster and faster; once full the bar wobbles near the top. Letting go inside the green band
    /// means advantage on the heave (<see cref="RageMeterMath"/>). ESC steps back. Builds its own overlay canvas
    /// on first use, like TomeShelfMinigameUI.
    /// </summary>
    public class RageMeterUI : MonoBehaviour
    {
        public static RageMeterUI Instance { get; private set; }

        /// <summary>Whether the panel is on screen.</summary>
        public static bool IsOpen => Instance != null && Instance.modalRoot != null && Instance.modalRoot.activeSelf;

        private const float BarWidth = 110f;
        private const float BarHeight = 520f;

        private static readonly Color BarBack = new Color(0.10f, 0.07f, 0.06f, 0.95f);
        private static readonly Color BandColor = new Color(0.30f, 0.78f, 0.32f, 0.55f);
        private static readonly Color RageLow = new Color(0.75f, 0.32f, 0.12f, 1f);
        private static readonly Color RageHigh = new Color(0.95f, 0.12f, 0.08f, 1f);
        private static readonly Color RageInBand = new Color(0.98f, 0.72f, 0.18f, 1f);

        private GameObject modalRoot;
        private TMP_Text titleText;
        private TMP_Text checkText;
        private RectTransform fillRect;
        private Image fillImage;
        private RectTransform bandRect;
        private Image buttonImage;

        private Action<bool, bool> onFinished;
        private int boulder = 1;
        private bool holding;
        private float heldSeconds;
        private float value;
        private bool isBuilt;
        private int openedFrame;

        /// <summary>The bar now (0..1, tests).</summary>
        public float Value => value;

        /// <summary>Whether HEAVE is held (tests).</summary>
        public bool IsHolding => holding;

        /// <summary>
        /// Opens the meter for boulder <paramref name="boulderIndex"/> (1..3). <paramref name="finished"/> gets
        /// (heaved, inBand): heaved is false when the hero steps back with ESC.
        /// </summary>
        public static void Open(int boulderIndex, string heroName, int fury, Action<bool, bool> finished)
        {
            EnsureInstance().Begin(boulderIndex, heroName, fury, finished);
        }

        /// <summary>Starts building rage (button down, Space down, tests).</summary>
        public void BeginHold()
        {
            if (!IsOpen || holding) return;
            holding = true;
            heldSeconds = 0f;
            value = 0f;
            Play(SFXClipType.ButtonClick);
        }

        /// <summary>Lets go: heaves with whatever rage the bar shows (button up, Space up, tests).</summary>
        public void Release()
        {
            if (!IsOpen || !holding) return;
            holding = false;
            Finish(true, RageMeterMath.InBand(value, boulder));
        }

        /// <summary>Steps back without heaving.</summary>
        public void Close()
        {
            holding = false;
            Finish(false, false);
        }

        /// <summary>Advances the bar by <paramref name="deltaSeconds"/> of holding (tests and Update).</summary>
        public void Tick(float deltaSeconds)
        {
            if (!holding) return;
            heldSeconds += deltaSeconds;
            value = RageMeterMath.Value(heldSeconds);
            ApplyBar();
        }

        private static RageMeterUI EnsureInstance()
        {
            if (Instance == null)
            {
                GameObject root = new GameObject("RageMeterUI");
                Instance = root.AddComponent<RageMeterUI>();
            }
            Instance.BuildUI();
            return Instance;
        }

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
            if (Instance != this) return;
            if (IsOpen)
            {
                GameInput.SetExplorationInputEnabled(true);
                ClassQuestMinigames.Closed();
            }
            Instance = null;
        }

        private void Begin(int boulderIndex, string heroName, int fury, Action<bool, bool> finished)
        {
            if (IsOpen) return;
            boulder = Mathf.Clamp(boulderIndex, 1, RageMeterMath.BoulderCount);
            onFinished = finished;
            holding = false;
            heldSeconds = 0f;
            value = 0f;
            openedFrame = Time.frameCount;

            string who = string.IsNullOrEmpty(heroName) ? "The barbarian" : heroName;
            titleText.text = "Heave the Boulder (" + boulder + "/" + RageMeterMath.BoulderCount + ")";
            checkText.text = who + "   |   Athletics DC " + RageMeterMath.DC(boulder)
                + (fury > 0 ? "   |   <color=#FF7A50>Fury " + ClassQuestRoll.Signed(fury) + "</color>" : string.Empty);

            float min = RageMeterMath.BandMin(boulder);
            bandRect.anchoredPosition = new Vector2(0f, min * BarHeight);
            bandRect.sizeDelta = new Vector2(BarWidth + 16f, RageMeterMath.BandSize(boulder) * BarHeight);
            ApplyBar();

            modalRoot.SetActive(true);
            GameInput.SetExplorationInputEnabled(false);
            ClassQuestMinigames.Opened();
        }

        private void Update()
        {
            if (!IsOpen) return;
            bool fresh = Time.frameCount == openedFrame;

            if (!fresh && !holding && GameInput.GetKeyDown(KeyCode.Space)) BeginHold();
            if (holding)
            {
                Tick(Time.unscaledDeltaTime);
                if (GameInput.GetKeyUp(KeyCode.Space)) Release();
                return;
            }
            if (!fresh && GameInput.GetKeyDown(KeyCode.Escape)) Close();
        }

        private void ApplyBar()
        {
            if (fillRect == null) return;
            fillRect.sizeDelta = new Vector2(BarWidth, value * BarHeight);
            bool inBand = RageMeterMath.InBand(value, boulder);
            fillImage.color = inBand ? RageInBand : Color.Lerp(RageLow, RageHigh, value);
            if (buttonImage != null) buttonImage.color = holding ? new Color(0.62f, 0.16f, 0.10f, 1f) : new Color(0.45f, 0.12f, 0.08f, 1f);
        }

        private void Finish(bool heaved, bool inBand)
        {
            if (!IsOpen) return;
            Action<bool, bool> callback = onFinished;
            onFinished = null;
            modalRoot.SetActive(false);
            GameInput.SetExplorationInputEnabled(true);
            ClassQuestMinigames.Closed();
            if (heaved) Play(inBand ? SFXClipType.CriticalSuccess : SFXClipType.SwordHit);
            callback?.Invoke(heaved, inBand);
        }

        private static void Play(SFXClipType clip)
        {
            SFXManager.Instance?.PlaySFX(clip, Vector3.zero);
        }

        /// <summary>The HEAVE button: press and hold, let go to heave.</summary>
        private sealed class HoldButton : MonoBehaviour, IPointerDownHandler, IPointerUpHandler
        {
            public RageMeterUI owner;

            public void OnPointerDown(PointerEventData eventData)
            {
                if (owner != null) owner.BeginHold();
            }

            public void OnPointerUp(PointerEventData eventData)
            {
                if (owner != null) owner.Release();
            }
        }

        #region UI Construction

        private void BuildUI()
        {
            if (isBuilt) return;
            isBuilt = true;

            Canvas canvas = gameObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 92;
            CanvasScaler scaler = gameObject.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;
            gameObject.AddComponent<GraphicRaycaster>();

            // Full-screen dimmer; its "Modal" name keeps the world click raycaster from reaching through
            modalRoot = new GameObject("RageMeterModal", typeof(RectTransform));
            modalRoot.transform.SetParent(transform, false);
            RectTransform dimRect = (RectTransform)modalRoot.transform;
            dimRect.anchorMin = Vector2.zero;
            dimRect.anchorMax = Vector2.one;
            dimRect.offsetMin = Vector2.zero;
            dimRect.offsetMax = Vector2.zero;
            modalRoot.AddComponent<Image>().color = new Color(0f, 0f, 0f, 0.6f);

            RectTransform panel = Rect("RageMeterModal_Panel", modalRoot.transform, new Vector2(820f, 820f), Vector2.zero);
            Image panelImage = panel.gameObject.AddComponent<Image>();
            Sprite panelSprite = UITheme.GetSprite("Assets/UI/Sprites/UI_Fantasy_Panel_Dark.png");
            if (panelSprite != null)
            {
                panelImage.sprite = panelSprite;
                panelImage.type = Image.Type.Sliced;
                panelImage.color = Color.white;
            }
            else
            {
                panelImage.color = UITheme.PanelSlate;
            }

            titleText = Text("Title", panel, "Heave the Boulder", 38f, UITheme.GoldAccent, new Vector2(0f, 355f), new Vector2(740f, 50f));
            titleText.fontStyle = FontStyles.Bold;
            checkText = Text("Check", panel, string.Empty, 22f, UITheme.ParchmentText, new Vector2(0f, 308f), new Vector2(740f, 34f));
            checkText.richText = true;

            // The rage bar: dark frame, green band, red fill growing from the bottom
            RectTransform frame = Rect("Bar", panel, new Vector2(BarWidth + 16f, BarHeight + 16f), new Vector2(-170f, -20f));
            frame.gameObject.AddComponent<Image>().color = new Color(0.35f, 0.25f, 0.14f, 1f);
            RectTransform back = Rect("Back", frame, new Vector2(BarWidth, BarHeight), Vector2.zero);
            back.gameObject.AddComponent<Image>().color = BarBack;

            bandRect = Rect("Band", back, new Vector2(BarWidth + 16f, 0.3f * BarHeight), Vector2.zero);
            bandRect.anchorMin = bandRect.anchorMax = new Vector2(0.5f, 0f);
            bandRect.pivot = new Vector2(0.5f, 0f);
            Image band = bandRect.gameObject.AddComponent<Image>();
            band.color = BandColor;
            band.raycastTarget = false;

            fillRect = Rect("Fill", back, new Vector2(BarWidth, 0f), Vector2.zero);
            fillRect.anchorMin = fillRect.anchorMax = new Vector2(0.5f, 0f);
            fillRect.pivot = new Vector2(0.5f, 0f);
            fillImage = fillRect.gameObject.AddComponent<Image>();
            fillImage.color = RageLow;
            fillImage.raycastTarget = false;
            Text("RageLabel", panel, "RAGE", 22f, UITheme.SoftText, new Vector2(-170f, -310f), new Vector2(200f, 30f));

            // The HEAVE button
            RectTransform button = Rect("HeaveButton", panel, new Vector2(300f, 150f), new Vector2(150f, -20f));
            buttonImage = button.gameObject.AddComponent<Image>();
            buttonImage.color = new Color(0.45f, 0.12f, 0.08f, 1f);
            button.gameObject.AddComponent<HoldButton>().owner = this;
            TMP_Text heave = Text("Label", button, "HEAVE!", 46f, UITheme.CreamText, Vector2.zero, new Vector2(280f, 130f));
            heave.fontStyle = FontStyles.Bold;

            Text("Hint", panel, "Hold HEAVE (or Space) to build rage.\nLet go while the bar is in the green band.", 21f, UITheme.ParchmentText, new Vector2(150f, -170f), new Vector2(420f, 90f)).enableWordWrapping = true;
            Text("Esc", panel, "ESC: step back", 17f, UITheme.SoftText, new Vector2(0f, -370f), new Vector2(600f, 28f));

            modalRoot.SetActive(false);
        }

        private static RectTransform Rect(string name, Transform parent, Vector2 size, Vector2 position)
        {
            GameObject obj = new GameObject(name, typeof(RectTransform));
            obj.transform.SetParent(parent, false);
            RectTransform rect = (RectTransform)obj.transform;
            rect.sizeDelta = size;
            rect.anchoredPosition = position;
            return rect;
        }

        private static TMP_Text Text(string name, Transform parent, string text, float size, Color color, Vector2 position, Vector2 box)
        {
            RectTransform rect = Rect(name, parent, box, position);
            TextMeshProUGUI tmp = rect.gameObject.AddComponent<TextMeshProUGUI>();
            tmp.text = text;
            tmp.fontSize = size;
            tmp.color = color;
            tmp.alignment = TextAlignmentOptions.Center;
            tmp.raycastTarget = false;
            return tmp;
        }

        #endregion
    }
}
