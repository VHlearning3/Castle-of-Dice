using UnityEngine;
using UnityEngine.UI;
using TMPro;
using CastleOfTheD20.Audio;
using CastleOfTheD20.Combat;
using CastleOfTheD20.Core;
using CastleOfTheD20.World;

namespace CastleOfTheD20.UI
{
    /// <summary>
    /// The pirate's gun-laying panel (2026-12-03): a side panel (the gun and its arc stay in view) with a yaw
    /// slider ("bearing", landmarks ticked above it), an elevation slider ("quadrant") and FIRE. The sliders turn
    /// the gun live and redraw its trajectory arc (<see cref="PowderbeardCannon"/>). FIRE hides the panel for the
    /// roll and the flight; a hit closes it, a miss brings it back. Arrow keys nudge, ESC steps away.
    /// </summary>
    public class CannonAimUI : MonoBehaviour
    {
        public static CannonAimUI Instance { get; private set; }

        /// <summary>Whether the panel is up (also while a shot is in flight).</summary>
        public static bool IsOpen => Instance != null && Instance.isOpen;

        private const float SliderWidth = 440f;

        private GameObject modalRoot;
        private Slider yawSlider;
        private Slider elevationSlider;
        private TMP_Text yawText;
        private TMP_Text elevationText;
        private readonly TMP_Text[] ticks = new TMP_Text[3];

        private PowderbeardCannon cannon;
        private PlayerUnit pirate;
        private bool isOpen;
        private bool isBuilt;
        private bool shooting;
        private bool settingUp;
        private int openedFrame;

        /// <summary>Opens the panel on <paramref name="gun"/> for <paramref name="hero"/>.</summary>
        public static void Open(PowderbeardCannon gun, PlayerUnit hero)
        {
            if (gun == null) return;
            EnsureInstance().Begin(gun, hero);
        }

        /// <summary>Sets the sliders (tests and keys); the gun follows.</summary>
        public void SetAim(float yaw, float elevation)
        {
            if (!isOpen) return;
            yawSlider.value = yaw;
            elevationSlider.value = elevation;
            OnSliders(0f);
        }

        /// <summary>Fires the gun as laid.</summary>
        public void Fire()
        {
            if (!isOpen || shooting || cannon == null || cannon.IsFiring) return;
            shooting = true;
            modalRoot.SetActive(false); // the dice window and the flight are in the world view
            cannon.Fire(pirate, OnShot);
        }

        /// <summary>Steps away from the gun.</summary>
        public void Close()
        {
            if (shooting) return;
            Finish();
        }

        private static CannonAimUI EnsureInstance()
        {
            if (Instance == null)
            {
                GameObject root = new GameObject("CannonAimUI");
                Instance = root.AddComponent<CannonAimUI>();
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
            if (isOpen)
            {
                GameInput.SetExplorationInputEnabled(true);
                ClassQuestMinigames.Closed();
            }
            Instance = null;
        }

        private void Begin(PowderbeardCannon gun, PlayerUnit hero)
        {
            if (isOpen) return;
            cannon = gun;
            pirate = hero;
            shooting = false;
            isOpen = true;
            openedFrame = Time.frameCount;

            settingUp = true;
            float range = Mathf.Round(gun.YawRange);
            yawSlider.minValue = -range;
            yawSlider.maxValue = range;
            elevationSlider.minValue = 0f;
            elevationSlider.maxValue = PowderbeardCannon.MaxElevation;
            yawSlider.value = Mathf.Round(gun.Yaw);
            elevationSlider.value = Mathf.Round(gun.Elevation);
            settingUp = false;

            PlaceTick(0, "Leaning post", gun.LeaningPost, range);
            PlaceTick(1, "Crow's nest", gun.CrowsNest, range);
            PlaceTick(2, "Rock", gun.Rock, range);

            modalRoot.SetActive(true);
            GameInput.SetExplorationInputEnabled(false);
            ClassQuestMinigames.Opened();
            gun.ShowArc(true);
            OnSliders(0f);
        }

        private void PlaceTick(int i, string label, Transform mark, float range)
        {
            if (mark == null)
            {
                ticks[i].gameObject.SetActive(false);
                return;
            }
            float bearing = cannon.BearingOf(mark);
            bool inRange = Mathf.Abs(bearing) <= range;
            ticks[i].gameObject.SetActive(inRange);
            if (!inRange) return;
            float x = (bearing + range) / (2f * range) * SliderWidth - SliderWidth * 0.5f;
            ((RectTransform)ticks[i].transform).anchoredPosition = new Vector2(x, (i % 2) * 22f);
            ticks[i].text = "| " + label;
        }

        private void OnShot(PowderbeardCannon.ShotResult result, string call)
        {
            shooting = false;
            if (!isOpen) return;
            if (result == PowderbeardCannon.ShotResult.Hit)
            {
                Finish();
                return;
            }
            modalRoot.SetActive(true);
            GameInput.SetExplorationInputEnabled(false);
            cannon.ShowArc(true);
        }

        private void Update()
        {
            if (!isOpen || shooting) return;
            if (Time.frameCount == openedFrame) return;
            if (GameInput.GetKeyDown(KeyCode.Escape))
            {
                Finish();
                return;
            }
            if (GameInput.GetKeyDown(KeyCode.LeftArrow)) yawSlider.value -= 1f;
            if (GameInput.GetKeyDown(KeyCode.RightArrow)) yawSlider.value += 1f;
            if (GameInput.GetKeyDown(KeyCode.UpArrow)) elevationSlider.value += 1f;
            if (GameInput.GetKeyDown(KeyCode.DownArrow)) elevationSlider.value -= 1f;
            if (GameInput.GetKeyDown(KeyCode.Space) || GameInput.GetKeyDown(KeyCode.Return)) Fire();
        }

        private void OnSliders(float _)
        {
            if (settingUp || cannon == null) return;
            cannon.SetAim(yawSlider.value, elevationSlider.value);
            int yaw = Mathf.RoundToInt(yawSlider.value);
            string side = yaw > 0 ? " starboard" : (yaw < 0 ? " larboard" : string.Empty);
            string on = string.Empty;
            if (cannon.LeaningPost != null && Mathf.Abs(cannon.BearingOf(cannon.LeaningPost) - yawSlider.value) < 0.75f) on = "  <color=#F6D578>(on the leaning post)</color>";
            yawText.text = $"Bearing: {Mathf.Abs(yaw)} {(Mathf.Abs(yaw) == 1 ? "degree" : "degrees")}{side}{on}";
            elevationText.text = $"Quadrant: {Mathf.RoundToInt(elevationSlider.value)} degrees";
        }

        private void Finish()
        {
            if (!isOpen) return;
            isOpen = false;
            shooting = false;
            modalRoot.SetActive(false);
            if (cannon != null) cannon.ShowArc(false);
            GameInput.SetExplorationInputEnabled(true);
            ClassQuestMinigames.Closed();
            cannon = null;
            pirate = null;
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

            // Nearly clear full-screen blocker (the gun stays in view); its "Modal" name stops world clicks
            modalRoot = new GameObject("CannonAimModal", typeof(RectTransform));
            modalRoot.transform.SetParent(transform, false);
            RectTransform dimRect = (RectTransform)modalRoot.transform;
            dimRect.anchorMin = Vector2.zero;
            dimRect.anchorMax = Vector2.one;
            dimRect.offsetMin = Vector2.zero;
            dimRect.offsetMax = Vector2.zero;
            modalRoot.AddComponent<Image>().color = new Color(0f, 0f, 0f, 0.08f);

            RectTransform panel = Rect("CannonAimModal_Panel", modalRoot.transform, new Vector2(560f, 640f), new Vector2(-330f, 0f));
            panel.anchorMin = new Vector2(1f, 0.5f);
            panel.anchorMax = new Vector2(1f, 0.5f);
            panel.anchoredPosition = new Vector2(-330f, 0f);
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

            TMP_Text title = Text("Title", panel, "Powderbeard's Long Nine", 32f, UITheme.GoldAccent, new Vector2(0f, 270f), new Vector2(500f, 44f));
            title.fontStyle = FontStyles.Bold;
            TMP_Text help = Text("Help", panel, "Lay the gun as the chart says, then fire.", 19f, UITheme.ParchmentText, new Vector2(0f, 228f), new Vector2(500f, 30f));
            help.fontStyle = FontStyles.Italic;

            RectTransform tickRow = Rect("Landmarks", panel, new Vector2(SliderWidth, 44f), new Vector2(0f, 160f));
            for (int i = 0; i < ticks.Length; i++)
            {
                ticks[i] = Text("Tick" + i, tickRow, string.Empty, 16f, UITheme.SoftText, Vector2.zero, new Vector2(140f, 22f));
                ticks[i].alignment = TextAlignmentOptions.Left;
                ((RectTransform)ticks[i].transform).pivot = new Vector2(0.03f, 0.5f);
            }

            yawSlider = MakeSlider("Yaw", panel, new Vector2(0f, 115f));
            yawSlider.onValueChanged.AddListener(OnSliders);
            yawText = Text("YawValue", panel, string.Empty, 22f, UITheme.CreamText, new Vector2(0f, 70f), new Vector2(500f, 32f));

            elevationSlider = MakeSlider("Elevation", panel, new Vector2(0f, -5f));
            elevationSlider.onValueChanged.AddListener(OnSliders);
            elevationText = Text("ElevationValue", panel, string.Empty, 22f, UITheme.CreamText, new Vector2(0f, -50f), new Vector2(500f, 32f));

            Button fireButton = MakeButton("Fire", panel, new Vector2(0f, -140f), new Vector2(300f, 76f), "FIRE!", 34f, new Color(0.62f, 0.16f, 0.10f, 1f));
            fireButton.onClick.AddListener(Fire);
            Button leave = MakeButton("StepAway", panel, new Vector2(0f, -225f), new Vector2(220f, 50f), "Step away", 22f, new Color(0.30f, 0.22f, 0.13f, 1f));
            leave.onClick.AddListener(Close);

            Text("Hint", panel, "Arrows: lay the gun   Space: fire   ESC: step away", 16f, UITheme.ParchmentText, new Vector2(0f, -285f), new Vector2(520f, 26f));

            modalRoot.SetActive(false);
        }

        private static Slider MakeSlider(string name, Transform parent, Vector2 position)
        {
            RectTransform root = Rect(name + "Slider", parent, new Vector2(SliderWidth, 26f), position);
            Image bg = root.gameObject.AddComponent<Image>();
            bg.color = new Color(0.12f, 0.09f, 0.07f, 1f);

            RectTransform fillArea = Rect("Fill Area", root, Vector2.zero, Vector2.zero);
            fillArea.anchorMin = Vector2.zero;
            fillArea.anchorMax = Vector2.one;
            fillArea.offsetMin = new Vector2(5f, 5f);
            fillArea.offsetMax = new Vector2(-5f, -5f);
            RectTransform fill = Rect("Fill", fillArea, Vector2.zero, Vector2.zero);
            fill.anchorMin = Vector2.zero;
            fill.anchorMax = Vector2.one;
            fill.sizeDelta = Vector2.zero;
            Image fillImage = fill.gameObject.AddComponent<Image>();
            fillImage.color = new Color(0.55f, 0.40f, 0.20f, 1f);
            fillImage.raycastTarget = false;

            RectTransform handleArea = Rect("Handle Slide Area", root, Vector2.zero, Vector2.zero);
            handleArea.anchorMin = Vector2.zero;
            handleArea.anchorMax = Vector2.one;
            handleArea.offsetMin = new Vector2(10f, 0f);
            handleArea.offsetMax = new Vector2(-10f, 0f);
            RectTransform handle = Rect("Handle", handleArea, new Vector2(22f, 14f), Vector2.zero);
            handle.anchorMin = new Vector2(0f, 0f);
            handle.anchorMax = new Vector2(0f, 1f);
            Image handleImage = handle.gameObject.AddComponent<Image>();
            handleImage.color = UITheme.GoldAccent;

            Slider slider = root.gameObject.AddComponent<Slider>();
            slider.fillRect = fill;
            slider.handleRect = handle;
            slider.targetGraphic = handleImage;
            slider.wholeNumbers = true;
            Navigation nav = slider.navigation;
            nav.mode = Navigation.Mode.None;
            slider.navigation = nav;
            return slider;
        }

        private static Button MakeButton(string name, Transform parent, Vector2 position, Vector2 size, string label, float fontSize, Color color)
        {
            RectTransform rect = Rect(name, parent, size, position);
            Image image = rect.gameObject.AddComponent<Image>();
            image.color = color;
            Button button = rect.gameObject.AddComponent<Button>();
            button.targetGraphic = image;
            Navigation nav = button.navigation;
            nav.mode = Navigation.Mode.None;
            button.navigation = nav;
            TMP_Text text = Text("Label", rect, label, fontSize, UITheme.CreamText, Vector2.zero, size - new Vector2(12f, 6f));
            text.fontStyle = FontStyles.Bold;
            return button;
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
