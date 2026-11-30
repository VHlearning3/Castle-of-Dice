using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using TMPro;
using CastleOfTheD20.Core;
using CastleOfTheD20.Combat;
using CastleOfTheD20.Data;

namespace CastleOfTheD20.UI
{
    /// <summary>
    /// User Interface Controller for tactical turn-based combat.
    /// Manages the 4-slot ability action bar, End Turn button, turn phase banners,
    /// and a scrolling combat activity log.
    /// </summary>
    public class CombatUIController : MonoBehaviour
    {
        #region Serialized Fields

        [Header("Root & Containers")]
        [Tooltip("Root GameObject containing the combat action bar and turn controls (e.g. CombatActionBar).")]
        [SerializeField] private GameObject combatActionBar;

        [Header("Ability Action Bar (4 Slots)")]
        [Tooltip("Button components corresponding to the 4 class abilities.")]
        [SerializeField] private List<Button> abilityButtons = new List<Button>(4);

        [Tooltip("Icon images for the 4 ability buttons.")]
        [SerializeField] private List<Image> abilityIcons = new List<Image>(4);

        [Tooltip("Labels displaying ability names on the 4 buttons.")]
        [SerializeField] private List<TMP_Text> abilityNames = new List<TMP_Text>(4);

        [Tooltip("Labels displaying ability range on the 4 buttons.")]
        [SerializeField] private List<TMP_Text> abilityRanges = new List<TMP_Text>(4);

        [Header("Turn Controls & Banner")]
        [Tooltip("Button to manually conclude the hero's turn.")]
        [SerializeField] private Button endTurnButton;

        [Tooltip("Button the hero presses before clicking a tile to move. Built at runtime if left empty.")]
        [SerializeField] private Button moveButton;

        [Tooltip("Banner text indicating turn phase (PLAYER TURN / ENEMY TURN / VICTORY / DEFEAT).")]
        [SerializeField] private TMP_Text turnBannerText;

        [Tooltip("Round counter display text (e.g. 'Round 1').")]
        [SerializeField] private TMP_Text roundCounterText;

        [Header("Combat Log")]
        [Tooltip("Text component displaying scrolling combat activity messages.")]
        [SerializeField] private TMP_Text combatLogText;

        [Tooltip("Maximum lines displayed in the combat log before pruning.")]
        [SerializeField] private int maxLogLines = 20;

        [Header("Fantasy Theme Sprites & Slots")]
        [SerializeField] private Sprite panelDarkSprite;
        [SerializeField] private Sprite slotFrameSprite;
        [SerializeField] private Sprite dividerGoldSprite;
        [SerializeField] private Sprite buttonNormalSprite;
        [SerializeField] private Sprite buttonHoverSprite;
        [SerializeField] private Sprite buttonPressedSprite;
        [SerializeField] private Sprite hourglassIconSprite;
        [SerializeField] private Sprite defaultAbilityIconSprite;

        public GameObject CombatActionBar => combatActionBar;
        public Button EndTurnButton => endTurnButton;
        public Button MoveButton => moveButton;

        /// <summary>True after the hero pressed Move; only then does clicking a tile move them.</summary>
        public bool IsMoveModeActive => moveModeActive;
        public IReadOnlyList<Button> AbilityButtons => abilityButtons;
        public IReadOnlyList<Image> AbilityIcons => abilityIcons;
        public IReadOnlyList<TMP_Text> AbilityNames => abilityNames;
        public IReadOnlyList<TMP_Text> AbilityRanges => abilityRanges;

        #endregion

        #region Singleton & Access

        private static CombatUIController instance;

        /// <summary>
        /// Singleton instance accessor. Lazily discovers the component in the active scene
        /// (including inactive objects) or under any Canvas hierarchy.
        /// </summary>
        public static CombatUIController Instance
        {
            get
            {
                if (instance == null)
                {
                    instance = FindAnyObjectByType<CombatUIController>(FindObjectsInactive.Include);
                    if (instance == null)
                    {
                        Canvas[] canvases = FindObjectsByType<Canvas>(FindObjectsInactive.Include, FindObjectsSortMode.None);
                        foreach (var canvas in canvases)
                        {
                            foreach (Transform child in canvas.GetComponentsInChildren<Transform>(true))
                            {
                                if (child.name.IndexOf("CombatActionBar", StringComparison.OrdinalIgnoreCase) >= 0 ||
                                    child.name.IndexOf("CombatPanel", StringComparison.OrdinalIgnoreCase) >= 0)
                                {
                                    instance = child.GetComponent<CombatUIController>() ?? child.gameObject.AddComponent<CombatUIController>();
                                    break;
                                }
                            }
                            if (instance != null) break;
                        }
                    }
                }
                if (instance != null && !instance.gameObject.activeSelf)
                {
                    instance.gameObject.SetActive(true);
                }

                return instance;
            }
            private set => instance = value;
        }

        /// <summary>
        /// Guarantees that CombatUIController, its host GameObject, and the action bar container
        /// are active, subscribed to events, and ready for combat interactions.
        /// </summary>
        public void EnsureActiveAndReady(bool showCombatBar = true)
        {
            if (!gameObject.activeSelf)
            {
                gameObject.SetActive(true);
            }

            if (combatActionBar != null && !combatActionBar.activeSelf)
            {
                combatActionBar.SetActive(true);
            }

            if (canvasGroup == null)
            {
                canvasGroup = GetComponent<CanvasGroup>();
                if (canvasGroup == null)
                {
                    canvasGroup = gameObject.AddComponent<CanvasGroup>();
                }
            }

            EnsureStyledHierarchy();
            LocatePlayer();

            if (showCombatBar)
            {
                SetCombatBarVisible(true);
                RefreshAbilityBar();
            }
        }

        #endregion

        #region Private State

        private CanvasGroup canvasGroup;
        private PlayerUnit activePlayer;

        /// <summary>The hero the combat bar acts for (party: the hero whose turn it is).</summary>
        public PlayerUnit ActivePlayer => activePlayer;
        private readonly List<string> logHistory = new List<string>();
        private int selectedAbilitySlot = -1;
        private bool moveModeActive;

        #endregion

        #region Theme Sprites & Auto-Discovery

        public void LoadThemeSpritesIfMissing()
        {
            if (panelDarkSprite == null)
                panelDarkSprite = UITheme.GetSprite("Assets/UI/Sprites/UI_Fantasy_Panel_Dark.png");
            if (slotFrameSprite == null)
                slotFrameSprite = UITheme.GetSprite("Assets/UI/Sprites/UI_Fantasy_Slot_Frame.png");
            if (dividerGoldSprite == null)
                dividerGoldSprite = UITheme.GetSprite("Assets/UI/Sprites/UI_Fantasy_Divider_Gold.png");
            if (buttonNormalSprite == null)
                buttonNormalSprite = UITheme.GetSprite("Assets/UI/Sprites/UI_Fantasy_Button_Normal.png");
            if (buttonHoverSprite == null)
                buttonHoverSprite = UITheme.GetSprite("Assets/UI/Sprites/UI_Fantasy_Button_Hover.png");
            if (buttonPressedSprite == null)
                buttonPressedSprite = UITheme.GetSprite("Assets/UI/Sprites/UI_Fantasy_Button_Pressed.png");
            if (hourglassIconSprite == null)
                hourglassIconSprite = UITheme.GetSprite("Assets/UI/Sprites/UI_Icon_Hourglass.png");
            if (defaultAbilityIconSprite == null)
                defaultAbilityIconSprite = UITheme.GetSprite("Assets/UI/Sprites/UI_Icon_Sword.png");
        }

        public void AutoLocateComponents()
        {
            if (combatActionBar == null)
            {
                Transform barTransform = transform.Find("CombatActionBar")
                    ?? transform.Find("ActionBar")
                    ?? transform.Find("CombatPanel");

                if (barTransform != null)
                {
                    combatActionBar = barTransform.gameObject;
                }
                else if (abilityButtons.Count > 0 && abilityButtons[0] != null)
                {
                    combatActionBar = abilityButtons[0].transform.parent?.gameObject;
                }
                else
                {
                    combatActionBar = gameObject;
                }
            }

            Transform root = combatActionBar != null ? combatActionBar.transform : transform;

            // Locate End Turn button
            if (endTurnButton == null)
            {
                Button[] buttons = root.GetComponentsInChildren<Button>(true);
                foreach (var b in buttons)
                {
                    string lower = b.gameObject.name.ToLowerInvariant();
                    if (lower.Contains("end") || lower.Contains("turn"))
                    {
                        endTurnButton = b;
                        break;
                    }
                }
            }

            // Locate Ability buttons
            Transform container = root.Find("AblilitiesContainer")
                ?? root.Find("AbilitiesContainer")
                ?? root.Find("AbilityContainer");

            if (container != null)
            {
                Button[] btns = container.GetComponentsInChildren<Button>(true);
                if (abilityButtons.Count < 4)
                {
                    abilityButtons.Clear();
                    for (int i = 0; i < Mathf.Min(4, btns.Length); i++)
                    {
                        abilityButtons.Add(btns[i]);
                    }
                }
            }

            while (abilityIcons.Count < abilityButtons.Count) abilityIcons.Add(null);
            while (abilityNames.Count < abilityButtons.Count) abilityNames.Add(null);
            while (abilityRanges.Count < abilityButtons.Count) abilityRanges.Add(null);

            for (int i = 0; i < abilityButtons.Count; i++)
            {
                if (abilityButtons[i] == null) continue;
                Transform btnTr = abilityButtons[i].transform;

                if (abilityIcons[i] == null)
                {
                    Transform iconTr = btnTr.Find("Ability_Slot_Frame/Ability_Icon")
                        ?? btnTr.Find("Slot_Frame/Ability_Icon")
                        ?? btnTr.Find("Ability_Icon")
                        ?? btnTr.Find("Icon");

                    if (iconTr != null)
                    {
                        abilityIcons[i] = iconTr.GetComponent<Image>();
                    }
                }

                if (abilityNames[i] == null)
                {
                    Transform nameTr = btnTr.Find("Ability_Text_Area/Ability_Name_Text")
                        ?? btnTr.Find("Ability_Name_Text")
                        ?? btnTr.Find("Name")
                        ?? btnTr.Find("Text (TMP)");

                    if (nameTr != null)
                    {
                        abilityNames[i] = nameTr.GetComponent<TMP_Text>();
                    }
                }

                if (abilityRanges[i] == null)
                {
                    Transform rangeTr = btnTr.Find("Ability_Text_Area/Ability_Range_Text")
                        ?? btnTr.Find("Ability_Range_Text")
                        ?? btnTr.Find("Range")
                        ?? btnTr.Find("RangeText");

                    if (rangeTr != null)
                    {
                        abilityRanges[i] = rangeTr.GetComponent<TMP_Text>();
                    }
                }
            }
        }

        /// <summary>
        /// Restructures and styles the Combat HUD:
        /// 1. Centered bottom combat tray.
        /// 2. 9-sliced fantasy End Turn button with hourglass icon and gold typography (replaces neon yellow).
        /// 3. 4 tabletop ability cards with 9-sliced buttons, framed ability icon slots, bold titles, and range labels.
        /// </summary>
        private const string ClickShieldName = "ActionBar_ClickShield";

        /// <summary>
        /// Invisible raycast target covering the whole action bar strip (including the gaps between buttons
        /// and the margin down to the screen edge), so a click that misses a button never moves the hero.
        /// </summary>
        private void EnsureClickShield()
        {
            if (combatActionBar == null) return;

            Transform existing = combatActionBar.transform.Find(ClickShieldName);
            GameObject shield = existing != null
                ? existing.gameObject
                : new GameObject(ClickShieldName, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            shield.transform.SetParent(combatActionBar.transform, false);
            shield.transform.SetAsFirstSibling(); // behind the buttons so they still receive clicks

            RectTransform rt = shield.GetComponent<RectTransform>();
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.offsetMin = new Vector2(TrayStartX, -6f); // starts behind the hero portrait, down near the screen edge
            rt.offsetMax = new Vector2(8f, 6f);

            // Visible action tray: the same riveted dark slate + gold frame plate as the HUD cards.
            // It is the first sibling of the bar, so every ability / End Turn button renders on top of it.
            Image img = shield.GetComponent<Image>();
            if (panelDarkSprite != null)
            {
                img.sprite = panelDarkSprite;
                img.type = Image.Type.Sliced;
                img.color = new Color(1f, 1f, 1f, 0.93f);
            }
            else
            {
                img.sprite = null;
                img.color = UITheme.PanelSlate;
            }
            img.raycastTarget = true; // this is what swallows clicks that miss a button

            // Gold filigree along the top edge, above the buttons (tray top sits 45px over the bar)
            Image trim = EnsureTrayDecoration(shield.transform, "Tray_TopTrim", dividerGoldSprite, UITheme.GoldAccent);
            if (trim != null)
            {
                RectTransform trimRect = trim.rectTransform;
                trimRect.anchorMin = new Vector2(0f, 1f);
                trimRect.anchorMax = new Vector2(1f, 1f);
                trimRect.pivot = new Vector2(0.5f, 0.5f);
                trimRect.offsetMin = new Vector2(60f, -9f);
                trimRect.offsetMax = new Vector2(-60f, 9f);
            }

            // Soft inner shade so the buttons read as sitting in a recessed tray
            Image shade = EnsureTrayDecoration(shield.transform, "Tray_InnerShade", null, new Color(0f, 0f, 0f, 0.28f));
            if (shade != null)
            {
                RectTransform shadeRect = shade.rectTransform;
                shadeRect.anchorMin = Vector2.zero;
                shadeRect.anchorMax = Vector2.one;
                shadeRect.pivot = new Vector2(0.5f, 0.5f);
                shadeRect.offsetMin = new Vector2(60f, 10f); // the hero portrait covers the left end
                shadeRect.offsetMax = new Vector2(-12f, -10f);
                shade.transform.SetAsFirstSibling();
            }

            // Gold rivet caps at both ends of the tray
            PlaceTrayCap(shield.transform, "Tray_Cap_Left", new Vector2(0f, 0.5f), new Vector2(34f, 8f));
            PlaceTrayCap(shield.transform, "Tray_Cap_Right", new Vector2(1f, 0.5f), new Vector2(-34f, 8f));
        }

        private Image EnsureTrayDecoration(Transform tray, string name, Sprite sprite, Color color)
        {
            Transform existing = tray.Find(name);
            GameObject go = existing != null
                ? existing.gameObject
                : new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            go.transform.SetParent(tray, false);

            Image image = go.GetComponent<Image>();
            image.sprite = sprite;
            image.type = sprite != null ? Image.Type.Sliced : Image.Type.Simple;
            image.color = color;
            image.raycastTarget = false; // the tray itself handles click blocking
            return image;
        }

        private void PlaceTrayCap(Transform tray, string name, Vector2 anchor, Vector2 offset)
        {
            Sprite capSprite = UITheme.Active != null && UITheme.Active.pillBadge != null ? UITheme.Active.pillBadge : slotFrameSprite;
            Image cap = EnsureTrayDecoration(tray, name, capSprite, UITheme.GoldAccent);
            RectTransform capRect = cap.rectTransform;
            capRect.anchorMin = anchor;
            capRect.anchorMax = anchor;
            capRect.pivot = new Vector2(0.5f, 0.5f);
            capRect.anchoredPosition = offset;
            // The pill sprite is horizontal; rotate it to stand as a vertical gold end cap
            capRect.sizeDelta = new Vector2(46f, 16f);
            capRect.localEulerAngles = new Vector3(0f, 0f, 90f);
        }

        // ---- A+C combat bar (Vili, 2026-10-17): hero portrait, square ability slots, potion, round END button,
        // the action economy row above it and the actions pocket on its right ----
        private const string MoveButtonName = "Move_Button";
        public const float BarWidth = 840f;
        public const float BarHeight = 96f;
        private const float TrayStartX = 104f;      // the tray starts behind the hero portrait
        public const float SlotSize = 76f;
        public const float SlotGap = 14f;
        private const float SlotsStartX = 160f;
        public const int MaxAbilitySlots = 5;
        private const float SlotsWidth = MaxAbilitySlots * SlotSize + (MaxAbilitySlots - 1) * SlotGap;
        private const float PotionSlotX = SlotsStartX + SlotsWidth + 26f;
        private const float EndButtonX = PotionSlotX + SlotSize + 20f;
        public const float EndButtonSize = 104f;
        private const float EconomyRowY = BarHeight * 0.5f + 24f;
        // Move bar (Vili, 2026-11-30: clearer and bigger): 320 x 42, "MOVE", a tile-ticked gold bar and "left/max"
        public const float MoveSegmentX = 392f;
        public const float MoveSegmentWidth = 320f;
        public const float MoveSegmentHeight = 42f;
        private const float MoveLabelWidth = 96f;
        private const float MoveCountWidth = 58f;
        public const string PotionSlotName = "Potion_Slot";
        public const string LockedSlotName = "Ability_Slot_Locked";
        private const string NewFifthAbilityFlag = "HudSeenFifthAbility";

        public static readonly Color SlotBackColor = new Color(0.10f, 0.09f, 0.12f, 0.96f);
        public static readonly Color DimIconColor = new Color(0.42f, 0.42f, 0.46f, 0.6f);
        public static readonly Color ActionGreen = new Color(0.45f, 0.82f, 0.45f, 1f);
        public static readonly Color BonusOrange = new Color(0.95f, 0.60f, 0.20f, 1f);
        public static readonly Color ReactionViolet = new Color(0.62f, 0.48f, 0.95f, 1f);
        public static readonly Color SpentGrey = new Color(0.36f, 0.37f, 0.41f, 1f);

        private Button potionSlot;
        private TMP_Text potionCount;
        private Image potionIcon;
        private GameObject lockedSlot;
        private TMP_Text lockedLabel;
        private TMP_Text endLabel;
        private Image endHourglass;
        private RectTransform moveFill;
        private TMP_Text moveCount;
        private TMP_Text moveLabel;
        private Image moveBack;
        private RectTransform moveTrack;
        private readonly List<Image> moveTicks = new List<Image>();
        private int moveTicksShown = -1;
        private int moveCountShownLeft = -1, moveCountShownRange = -1;
        private readonly Image[] economyIcons = new Image[3];
        private readonly TMP_Text[] economyLabels = new TMP_Text[3];
        private GameObject newBadge;

        /// <summary>The potion slot next to END (drinks with [H] too).</summary>
        public Button PotionSlot => potionSlot;

        /// <summary>The greyed "LV 4" slot shown until the fifth ability is learned.</summary>
        public GameObject LockedSlot => lockedSlot;

        /// <summary>The END / WAIT label under the hourglass.</summary>
        public TMP_Text EndLabel => endLabel;

        /// <summary>
        /// The Move part of the action economy row: "Move", a bar of the tiles left and the number. Pressing it
        /// turns move mode on (tiles in reach light up), so a stray click on the grid never wastes the move.
        /// </summary>
        private void EnsureMoveButton()
        {
            if (combatActionBar == null) return;

            if (moveButton == null)
            {
                Transform existing = combatActionBar.transform.Find(MoveButtonName);
                GameObject go = existing != null
                    ? existing.gameObject
                    : new GameObject(MoveButtonName, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(Button));
                moveButton = go.GetComponent<Button>();
                if (moveButton == null) moveButton = go.AddComponent<Button>();
            }

            moveButton.transform.SetParent(combatActionBar.transform, false);
            RectTransform rect = moveButton.GetComponent<RectTransform>();
            SetLeftMiddle(rect, new Vector2(MoveSegmentX, EconomyRowY), new Vector2(MoveSegmentWidth, MoveSegmentHeight));

            moveBack = moveButton.GetComponent<Image>();
            if (moveBack != null)
            {
                moveBack.sprite = HudShapes.RoundedSquare;
                moveBack.type = Image.Type.Sliced;
                moveBack.pixelsPerUnitMultiplier = 2f;
                moveBack.color = new Color(0f, 0f, 0f, 0.45f);
                moveBack.raycastTarget = true;
                moveButton.targetGraphic = moveBack;
            }
            moveButton.transition = Selectable.Transition.ColorTint;
            moveButton.spriteState = default;

            // Older builds put one centred label on the button; reuse it as the "Move" word
            moveLabel = moveButton.GetComponentInChildren<TMP_Text>(true);
            if (moveLabel == null || moveLabel.name == "Move_Count")
            {
                moveLabel = NewText("Move_Text", moveButton.transform);
            }
            moveLabel.name = "Move_Text";
            RectTransform labelRect = moveLabel.rectTransform;
            labelRect.anchorMin = new Vector2(0f, 0f);
            labelRect.anchorMax = new Vector2(0f, 1f);
            labelRect.pivot = new Vector2(0f, 0.5f);
            labelRect.anchoredPosition = new Vector2(12f, 0f);
            labelRect.sizeDelta = new Vector2(MoveLabelWidth - 12f, 0f);
            labelRect.localScale = Vector3.one;
            moveLabel.text = "Move";
            StyleRowLabel(moveLabel);
            moveLabel.fontSize = 20f;
            moveLabel.characterSpacing = 1f;
            moveLabel.fontStyle = FontStyles.Bold | FontStyles.UpperCase;

            // A thin gold frame around the dark backing, so the bar reads as one control
            Image frame = EnsureImage(moveButton.transform, "Move_Frame", HudShapes.RoundedFrame, new Color(0.78f, 0.62f, 0.32f, 0.9f));
            frame.type = Image.Type.Sliced;
            frame.pixelsPerUnitMultiplier = 2f;
            RectTransform frameRect = frame.rectTransform;
            frameRect.anchorMin = Vector2.zero;
            frameRect.anchorMax = Vector2.one;
            frameRect.offsetMin = Vector2.zero;
            frameRect.offsetMax = Vector2.zero;
            frame.transform.SetAsFirstSibling();

            Image track = EnsureImage(moveButton.transform, "Move_Track", HudShapes.RoundedSquare, new Color(0.05f, 0.05f, 0.07f, 0.9f));
            track.type = Image.Type.Sliced;
            track.pixelsPerUnitMultiplier = 3f;
            RectTransform trackRect = track.rectTransform;
            trackRect.anchorMin = new Vector2(0f, 0.5f);
            trackRect.anchorMax = new Vector2(1f, 0.5f);
            trackRect.pivot = new Vector2(0f, 0.5f);
            trackRect.offsetMin = new Vector2(MoveLabelWidth + 4f, -9f);
            trackRect.offsetMax = new Vector2(-MoveCountWidth - 6f, 9f);
            moveTrack = trackRect;

            Image fill = EnsureImage(track.transform, "Move_Fill", HudShapes.RoundedSquare, UITheme.GoldAccent);
            fill.type = Image.Type.Sliced;
            fill.pixelsPerUnitMultiplier = 3f;
            moveFill = fill.rectTransform;
            moveFill.anchorMin = Vector2.zero;
            moveFill.anchorMax = Vector2.one;
            moveFill.pivot = new Vector2(0f, 0.5f);
            moveFill.offsetMin = new Vector2(1f, 1f);
            moveFill.offsetMax = new Vector2(-1f, -1f);

            Transform countTr = moveButton.transform.Find("Move_Count");
            moveCount = countTr != null ? countTr.GetComponent<TMP_Text>() : NewText("Move_Count", moveButton.transform);
            RectTransform countRect = moveCount.rectTransform;
            countRect.anchorMin = new Vector2(1f, 0f);
            countRect.anchorMax = new Vector2(1f, 1f);
            countRect.pivot = new Vector2(1f, 0.5f);
            countRect.anchoredPosition = new Vector2(-10f, 0f);
            countRect.sizeDelta = new Vector2(MoveCountWidth, 0f);
            StyleRowLabel(moveCount);
            moveCount.fontSize = 21f;
            moveCount.alignment = TextAlignmentOptions.MidlineRight;
            moveTicksShown = -1;
            moveCountShownLeft = moveCountShownRange = -1;
        }

        /// <summary>"● Action  ▲ Bonus  [Move ▬▬ 4]  ◆ Reaction" above the slots: lit while still free this turn.</summary>
        private void EnsureEconomyRow()
        {
            if (combatActionBar == null) return;
            Sprite[] marks = { HudShapes.Disc, HudShapes.Triangle, HudShapes.Diamond };
            string[] names = { "Action", "Bonus", "Reaction" };
            float[] xs = { SlotsStartX + 8f, SlotsStartX + 118f, MoveSegmentX + MoveSegmentWidth + 16f };
            for (int i = 0; i < 3; i++)
            {
                string objectName = "Economy_" + names[i];
                Transform existing = combatActionBar.transform.Find(objectName);
                GameObject seg = existing != null ? existing.gameObject : new GameObject(objectName, typeof(RectTransform));
                seg.transform.SetParent(combatActionBar.transform, false);
                SetLeftMiddle((RectTransform)seg.transform, new Vector2(xs[i], EconomyRowY), new Vector2(104f, 30f));

                Image mark = EnsureImage(seg.transform, "Mark", marks[i], Color.white);
                RectTransform markRect = mark.rectTransform;
                SetLeftMiddle(markRect, Vector2.zero, new Vector2(20f, 20f));
                economyIcons[i] = mark;

                Transform labelTr = seg.transform.Find("Label");
                TMP_Text label = labelTr != null ? labelTr.GetComponent<TMP_Text>() : NewText("Label", seg.transform);
                SetLeftMiddle(label.rectTransform, new Vector2(26f, 0f), new Vector2(84f, 30f));
                label.text = names[i];
                StyleRowLabel(label);
                economyLabels[i] = label;
            }
        }

        private static void StyleRowLabel(TMP_Text label)
        {
            label.fontSize = 17f;
            label.fontStyle = FontStyles.Bold;
            label.color = UITheme.CreamText;
            label.alignment = TextAlignmentOptions.MidlineLeft;
            label.enableAutoSizing = false;
            label.textWrappingMode = TextWrappingModes.NoWrap;
            label.margin = Vector4.zero;
            label.raycastTarget = false;
            label.outlineWidth = 0.2f;
            label.outlineColor = new Color32(0, 0, 0, 255);
        }

        private static TMP_Text NewText(string name, Transform parent)
        {
            GameObject obj = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(TextMeshProUGUI));
            obj.transform.SetParent(parent, false);
            return obj.GetComponent<TMP_Text>();
        }

        private static Image EnsureImage(Transform parent, string name, Sprite sprite, Color color)
        {
            Transform existing = parent.Find(name);
            GameObject go = existing != null
                ? existing.gameObject
                : new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            go.transform.SetParent(parent, false);
            Image image = go.GetComponent<Image>();
            image.sprite = sprite;
            image.color = color;
            image.raycastTarget = false;
            return image;
        }

        private static void SetLeftMiddle(RectTransform rect, Vector2 position, Vector2 size)
        {
            rect.anchorMin = new Vector2(0f, 0.5f);
            rect.anchorMax = new Vector2(0f, 0.5f);
            rect.pivot = new Vector2(0f, 0.5f);
            rect.anchoredPosition = position;
            rect.sizeDelta = size;
            rect.localScale = Vector3.one;
            rect.localEulerAngles = Vector3.zero;
        }

        private static void Stretch(RectTransform rect, float inset)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.offsetMin = new Vector2(inset, inset);
            rect.offsetMax = new Vector2(-inset, -inset);
            rect.localScale = Vector3.one;
        }

        /// <summary>One square ability slot: dark back, the art frame, the icon, the number key and a gold
        /// frame while it is picked. The old name / range labels stay (hidden) for the tooltip and tests.</summary>
        private void StyleAbilitySlot(int i)
        {
            Button btn = abilityButtons[i];
            Transform btnTr = btn.transform;

            // Legacy ghost text children (1ButtonText, Text...) from the scene's first bar
            for (int c = btnTr.childCount - 1; c >= 0; c--)
            {
                Transform child = btnTr.GetChild(c);
                string childName = child.name;
                if (childName == "Ability_Slot_Frame" || childName == "Ability_Text_Area" || childName == "Slot_Number"
                    || childName == "Slot_Select" || childName == CooldownBadgeName || childName == "Slot_New") continue;
                if (childName.Contains("ButtonText") || childName.Contains("Text (") || childName == "Text"
                    || child.GetComponent<TMP_Text>() != null || child.GetComponent<UnityEngine.UI.Text>() != null)
                {
                    if (Application.isPlaying) Destroy(child.gameObject);
                    else DestroyImmediate(child.gameObject);
                }
            }

            RectTransform bRect = btn.GetComponent<RectTransform>();
            bRect.sizeDelta = new Vector2(SlotSize, SlotSize);
            bRect.localScale = Vector3.one;

            Image btnImg = btn.GetComponent<Image>();
            if (btnImg != null)
            {
                btnImg.sprite = HudShapes.RoundedSquare;
                btnImg.type = Image.Type.Sliced;
                btnImg.color = SlotBackColor;
                btn.targetGraphic = btnImg;
            }
            btn.transition = Selectable.Transition.ColorTint;
            ColorBlock colors = ColorBlock.defaultColorBlock;
            colors.highlightedColor = new Color(1.25f, 1.2f, 1.05f, 1f);
            colors.disabledColor = new Color(0.75f, 0.75f, 0.75f, 1f);
            btn.colors = colors;

            Transform frameTr = btnTr.Find("Ability_Slot_Frame");
            GameObject frameObj = frameTr != null ? frameTr.gameObject : new GameObject("Ability_Slot_Frame", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            frameObj.transform.SetParent(btnTr, false);
            Stretch((RectTransform)frameObj.transform, 0f);
            Image frameImg = frameObj.GetComponent<Image>();
            frameImg.sprite = slotFrameSprite;
            frameImg.type = slotFrameSprite != null ? Image.Type.Sliced : Image.Type.Simple;
            frameImg.color = slotFrameSprite != null ? Color.white : new Color(0f, 0f, 0f, 0f);
            frameImg.raycastTarget = false;

            Transform iconTr = frameObj.transform.Find("Ability_Icon");
            GameObject iconObj = iconTr != null ? iconTr.gameObject : new GameObject("Ability_Icon", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            iconObj.transform.SetParent(frameObj.transform, false);
            Stretch((RectTransform)iconObj.transform, 7f);
            Image iconImg = iconObj.GetComponent<Image>();
            iconImg.preserveAspect = true;
            iconImg.raycastTarget = false;
            if (abilityIcons.Count > i) abilityIcons[i] = iconImg; else abilityIcons.Add(iconImg);

            // Hidden name / range labels
            Transform textAreaTr = btnTr.Find("Ability_Text_Area");
            GameObject textAreaObj = textAreaTr != null ? textAreaTr.gameObject : new GameObject("Ability_Text_Area", typeof(RectTransform));
            textAreaObj.transform.SetParent(btnTr, false);
            TMP_Text nameTxt = FindOrNewChildText(textAreaObj.transform, "Ability_Name_Text");
            TMP_Text rangeTxt = FindOrNewChildText(textAreaObj.transform, "Ability_Range_Text");
            nameTxt.raycastTarget = false;
            rangeTxt.raycastTarget = false;
            if (abilityNames.Count > i) abilityNames[i] = nameTxt; else abilityNames.Add(nameTxt);
            if (abilityRanges.Count > i) abilityRanges[i] = rangeTxt; else abilityRanges.Add(rangeTxt);
            textAreaObj.SetActive(false);

            // Number key, top-left
            Transform numTr = btnTr.Find("Slot_Number");
            TMP_Text num = numTr != null ? numTr.GetComponent<TMP_Text>() : NewText("Slot_Number", btnTr);
            RectTransform numRect = num.rectTransform;
            numRect.anchorMin = numRect.anchorMax = new Vector2(0f, 1f);
            numRect.pivot = new Vector2(0f, 1f);
            numRect.anchoredPosition = new Vector2(5f, -2f);
            numRect.sizeDelta = new Vector2(20f, 20f);
            num.text = (i + 1).ToString();
            num.fontSize = 15f;
            num.fontStyle = FontStyles.Bold;
            num.color = UITheme.CreamText;
            num.alignment = TextAlignmentOptions.TopLeft;
            num.raycastTarget = false;
            num.outlineWidth = 0.25f;
            num.outlineColor = new Color32(0, 0, 0, 255);

            // Gold frame while picked
            Image select = EnsureImage(btnTr, "Slot_Select", HudShapes.RoundedFrame, UITheme.GoldAccent);
            select.type = Image.Type.Sliced;
            Stretch(select.rectTransform, -4f);
            select.gameObject.SetActive(selectedAbilitySlot == i);
        }

        private static TMP_Text FindOrNewChildText(Transform parent, string name)
        {
            Transform tr = parent.Find(name);
            return tr != null ? tr.GetComponent<TMP_Text>() : NewText(name, parent);
        }

        /// <summary>The greyed "LV 4" slot after the four abilities, until the hero learns the fifth.</summary>
        private void EnsureLockedSlot(Transform container)
        {
            if (container == null) return;
            Transform existing = container.Find(LockedSlotName);
            lockedSlot = existing != null ? existing.gameObject : new GameObject(LockedSlotName, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            lockedSlot.transform.SetParent(container, false);
            lockedSlot.transform.SetAsLastSibling();
            RectTransform rect = (RectTransform)lockedSlot.transform;
            rect.sizeDelta = new Vector2(SlotSize, SlotSize);
            rect.localScale = Vector3.one;
            Image back = lockedSlot.GetComponent<Image>();
            back.sprite = HudShapes.RoundedSquare;
            back.type = Image.Type.Sliced;
            back.color = new Color(0.06f, 0.06f, 0.08f, 0.75f);
            back.raycastTarget = true;

            Image rim = EnsureImage(lockedSlot.transform, "Locked_Rim", HudShapes.RoundedFrame, new Color(0.55f, 0.50f, 0.42f, 0.7f));
            rim.type = Image.Type.Sliced;
            Stretch(rim.rectTransform, 0f);
            Image padlock = EnsureImage(lockedSlot.transform, "Locked_Padlock", HudShapes.Padlock, new Color(0.62f, 0.60f, 0.56f, 0.85f));
            RectTransform padRect = padlock.rectTransform;
            padRect.anchorMin = padRect.anchorMax = new Vector2(0.5f, 0.5f);
            padRect.pivot = new Vector2(0.5f, 0.5f);
            padRect.anchoredPosition = new Vector2(0f, 9f);
            padRect.sizeDelta = new Vector2(30f, 30f);

            Transform labelTr = lockedSlot.transform.Find("Locked_Label");
            lockedLabel = labelTr != null ? labelTr.GetComponent<TMP_Text>() : NewText("Locked_Label", lockedSlot.transform);
            RectTransform labelRect = lockedLabel.rectTransform;
            labelRect.anchorMin = new Vector2(0f, 0f);
            labelRect.anchorMax = new Vector2(1f, 0f);
            labelRect.pivot = new Vector2(0.5f, 0f);
            labelRect.anchoredPosition = new Vector2(0f, 6f);
            labelRect.sizeDelta = new Vector2(0f, 20f);
            lockedLabel.text = "LV " + PlayerUnit.FifthAbilityLevel;
            lockedLabel.fontSize = 15f;
            lockedLabel.fontStyle = FontStyles.Bold;
            lockedLabel.color = new Color(0.72f, 0.70f, 0.64f, 1f);
            lockedLabel.alignment = TextAlignmentOptions.Bottom;
            lockedLabel.raycastTarget = false;

            LockedSlotHint hint = lockedSlot.GetComponent<LockedSlotHint>();

            if (hint == null) hint = lockedSlot.AddComponent<LockedSlotHint>();
            hint.Owner = this;
        }

        /// <summary>What the locked slot's tooltip says: the ability it will hold.</summary>
        public string LockedSlotText()
        {
            AbilitySO next = activePlayer != null && activePlayer.CharacterClass != null ? activePlayer.CharacterClass.Level4Ability : null;
            return next != null
                ? $"<b>{next.AbilityName}</b>: learned at level {PlayerUnit.FifthAbilityLevel}."
                : $"A fifth ability is learned at level {PlayerUnit.FifthAbilityLevel}.";
        }

        /// <summary>The flask slot between the abilities and END: drinks a potion like [H].</summary>
        private void EnsurePotionSlot()
        {
            if (combatActionBar == null) return;
            Transform existing = combatActionBar.transform.Find(PotionSlotName);
            GameObject go = existing != null
                ? existing.gameObject
                : new GameObject(PotionSlotName, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(Button));
            go.transform.SetParent(combatActionBar.transform, false);
            SetLeftMiddle((RectTransform)go.transform, new Vector2(PotionSlotX, 0f), new Vector2(SlotSize, SlotSize));

            Image back = go.GetComponent<Image>();
            back.sprite = HudShapes.RoundedSquare;
            back.type = Image.Type.Sliced;
            back.color = SlotBackColor;
            back.raycastTarget = true;
            potionSlot = go.GetComponent<Button>();
            potionSlot.targetGraphic = back;
            potionSlot.transition = Selectable.Transition.ColorTint;
            potionSlot.onClick.RemoveAllListeners();
            potionSlot.onClick.AddListener(OnPotionSlotClicked);

            Image frame = EnsureImage(go.transform, "Potion_Frame", slotFrameSprite, slotFrameSprite != null ? Color.white : Color.clear);
            frame.type = slotFrameSprite != null ? Image.Type.Sliced : Image.Type.Simple;
            Stretch(frame.rectTransform, 0f);
            potionIcon = EnsureImage(go.transform, "Potion_Icon", UITheme.GetSprite("Assets/ICONSART/HealthPotionIcon.png"), Color.white);
            potionIcon.preserveAspect = true;
            Stretch(potionIcon.rectTransform, 9f);

            TMP_Text key = FindOrNewChildText(go.transform, "Potion_Key");
            RectTransform keyRect = key.rectTransform;
            keyRect.anchorMin = keyRect.anchorMax = new Vector2(0f, 1f);
            keyRect.pivot = new Vector2(0f, 1f);
            keyRect.anchoredPosition = new Vector2(5f, -2f);
            keyRect.sizeDelta = new Vector2(20f, 20f);
            key.text = "H";
            key.fontSize = 15f;
            key.fontStyle = FontStyles.Bold;
            key.color = UITheme.CreamText;
            key.alignment = TextAlignmentOptions.TopLeft;
            key.raycastTarget = false;
            key.outlineWidth = 0.25f;
            key.outlineColor = new Color32(0, 0, 0, 255);

            potionCount = FindOrNewChildText(go.transform, "Potion_Count");
            RectTransform countRect = potionCount.rectTransform;
            countRect.anchorMin = countRect.anchorMax = new Vector2(1f, 0f);
            countRect.pivot = new Vector2(1f, 0f);
            countRect.anchoredPosition = new Vector2(-5f, 3f);
            countRect.sizeDelta = new Vector2(30f, 20f);
            potionCount.fontSize = 16f;
            potionCount.fontStyle = FontStyles.Bold;
            potionCount.color = UITheme.CreamText;
            potionCount.alignment = TextAlignmentOptions.BottomRight;
            potionCount.raycastTarget = false;
            potionCount.outlineWidth = 0.25f;
            potionCount.outlineColor = new Color32(0, 0, 0, 255);

            // A thin gold line between the abilities and the potion
            Image divider = EnsureImage(combatActionBar.transform, "Bar_Divider", null, new Color(0.85f, 0.68f, 0.32f, 0.55f));
            SetLeftMiddle(divider.rectTransform, new Vector2(PotionSlotX - 14f, 0f), new Vector2(2f, SlotSize - 10f));
        }

        private void OnPotionSlotClicked()
        {
            LocatePlayer();
            PotionQuickBar.TryDrinkQuick(activePlayer);
            selectedAbilitySlot = -1;
            RefreshAbilityBar();
            UpdateMovementHighlights();
        }

        /// <summary>Small potions and greater potions together (the [H] slot drinks both).</summary>
        public static int CountHealingPotions()
        {
            Economy.InventoryManager inventory = Economy.InventoryManager.Instance;
            if (inventory == null) return 0;
            int count = 0;
            ItemSO small = inventory.FindItemByID(Economy.ShopManager.SMALL_POTION_ID);
            if (small != null) count += inventory.GetItemCount(small);
            ItemSO greater = inventory.FindItemByID(Economy.ShopManager.GREATER_POTION_ID);
            if (greater != null) count += inventory.GetItemCount(greater);
            return count;
        }

        /// <summary>The round END button: hourglass over "END", or "WAIT" while the enemies act.</summary>
        private void StyleEndTurnButton()
        {
            if (endTurnButton == null) return;
            endTurnButton.transform.SetParent(combatActionBar.transform, false);
            RectTransform endRect = endTurnButton.GetComponent<RectTransform>();
            SetLeftMiddle(endRect, new Vector2(EndButtonX, 0f), new Vector2(EndButtonSize, EndButtonSize));

            Image endImg = endTurnButton.GetComponent<Image>();
            if (endImg != null)
            {
                endImg.sprite = HudShapes.Disc;
                endImg.type = Image.Type.Simple;
                endImg.color = new Color(0.13f, 0.11f, 0.09f, 0.98f);
                endTurnButton.targetGraphic = endImg;
            }
            endTurnButton.transition = Selectable.Transition.ColorTint;
            ColorBlock colors = ColorBlock.defaultColorBlock;
            colors.highlightedColor = new Color(1.6f, 1.4f, 1.1f, 1f);
            endTurnButton.colors = colors;

            Image rim = EnsureImage(endTurnButton.transform, "End_Rim", HudShapes.Ring, UITheme.GoldAccent);
            Stretch(rim.rectTransform, 0f);
            rim.transform.SetAsFirstSibling();

            Transform hIconTr = endTurnButton.transform.Find("Hourglass_Icon");
            GameObject hIconObj = hIconTr != null ? hIconTr.gameObject : new GameObject("Hourglass_Icon", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            hIconObj.transform.SetParent(endTurnButton.transform, false);
            RectTransform hiRect = (RectTransform)hIconObj.transform;
            hiRect.anchorMin = hiRect.anchorMax = new Vector2(0.5f, 0.5f);
            hiRect.pivot = new Vector2(0.5f, 0.5f);
            hiRect.anchoredPosition = new Vector2(0f, 12f);
            hiRect.sizeDelta = new Vector2(38f, 38f);
            hiRect.localScale = Vector3.one;
            endHourglass = hIconObj.GetComponent<Image>();
            endHourglass.sprite = hourglassIconSprite;
            endHourglass.preserveAspect = true;
            endHourglass.raycastTarget = false;

            endLabel = endTurnButton.GetComponentInChildren<TMP_Text>(true);
            if (endLabel == null) endLabel = NewText("End_Text", endTurnButton.transform);
            RectTransform etRect = endLabel.rectTransform;
            etRect.anchorMin = etRect.anchorMax = new Vector2(0.5f, 0.5f);
            etRect.pivot = new Vector2(0.5f, 0.5f);
            etRect.anchoredPosition = new Vector2(0f, -24f);
            etRect.sizeDelta = new Vector2(EndButtonSize - 16f, 24f);
            etRect.localScale = Vector3.one;
            endLabel.text = "END";
            endLabel.fontSize = 17f;
            endLabel.enableAutoSizing = false;
            endLabel.fontStyle = FontStyles.Bold;
            endLabel.characterSpacing = 2f;
            endLabel.color = UITheme.GoldAccent;
            endLabel.alignment = TextAlignmentOptions.Center;
            endLabel.raycastTarget = false;
        }

        public void EnsureStyledHierarchy()
        {
            LoadThemeSpritesIfMissing();
            AutoLocateComponents();

            if (combatActionBar == null) combatActionBar = gameObject;

            // 1. Root Combat Action Bar: bottom centre
            RectTransform barRect = combatActionBar.GetComponent<RectTransform>();
            if (barRect != null)
            {
                barRect.anchorMin = new Vector2(0.5f, 0f);
                barRect.anchorMax = new Vector2(0.5f, 0f);
                barRect.pivot = new Vector2(0.5f, 0f);
                barRect.anchoredPosition = new Vector2(0f, 24f);
                barRect.sizeDelta = new Vector2(BarWidth, BarHeight);
                barRect.localScale = Vector3.one;
            }

            EnsureClickShield();

            // 2. Round END button, the Move part of the economy row and the potion slot
            StyleEndTurnButton();
            EnsureMoveButton();
            EnsureEconomyRow();
            EnsurePotionSlot();

            // 3. Abilities: square slots in a row after the hero portrait
            Transform containerTr = combatActionBar.transform.Find("AblilitiesContainer")
                ?? combatActionBar.transform.Find("AbilitiesContainer")
                ?? combatActionBar.transform.Find("AbilityContainer");

            if (containerTr != null)
            {
                RectTransform contRect = containerTr.GetComponent<RectTransform>();
                SetLeftMiddle(contRect, new Vector2(SlotsStartX, 0f), new Vector2(SlotsWidth, SlotSize));

                HorizontalLayoutGroup hlg = containerTr.GetComponent<HorizontalLayoutGroup>();
                if (hlg == null) hlg = containerTr.gameObject.AddComponent<HorizontalLayoutGroup>();
                hlg.spacing = SlotGap;
                hlg.padding = new RectOffset(0, 0, 0, 0);
                hlg.childAlignment = TextAnchor.MiddleLeft;
                hlg.childControlWidth = false;
                hlg.childControlHeight = false;
                hlg.childForceExpandWidth = false;
                hlg.childForceExpandHeight = false;
            }

            for (int i = 0; i < abilityButtons.Count; i++)
            {
                if (abilityButtons[i] == null) continue;
                StyleAbilitySlot(i);
            }
            EnsureLockedSlot(containerTr);

            // 4. Hero portrait with the HP ring and AC badge, left end of the bar
            HeroOrbUI.Ensure(combatActionBar.transform);

            // 5. Basic actions and combat items in the pocket right of the bar
            EnsureActionRow();

            AbilityTooltipUI.SetThemeSprites(panelDarkSprite, slotFrameSprite, dividerGoldSprite, defaultAbilityIconSprite);

            // 6. The full log (L) is a side panel on the canvas; it reads LogHistory itself and filters it
            Canvas canvas = GetComponentInParent<Canvas>(true);
            RectTransform canvasRect = canvas != null ? canvas.rootCanvas.transform as RectTransform : null;
            CombatLogPanel.Ensure(canvasRect, panelDarkSprite, dividerGoldSprite);

            EnsureEndTurnGlow();
        }

        #endregion

        #region Unity Lifecycle

        private void Awake()
        {
            if (instance != null && instance != this)
            {
                Destroy(gameObject);
                return;
            }
            instance = this;

            LoadThemeSpritesIfMissing();
            AutoLocateComponents();
            EnsureStyledHierarchy();
            AbilityTooltipUI.SetThemeSprites(panelDarkSprite, slotFrameSprite, dividerGoldSprite, defaultAbilityIconSprite);

            // Locate or initialize CanvasGroup for flicker-free show/hide without disabling GameObject
            if (canvasGroup == null)
            {
                canvasGroup = GetComponent<CanvasGroup>();
                if (canvasGroup == null)
                {
                    canvasGroup = gameObject.AddComponent<CanvasGroup>();
                }
            }

            // Hide action bar by default until combat is active
            SetCombatBarVisible(false);

            if (endTurnButton != null)
            {
                endTurnButton.onClick.RemoveAllListeners();
                endTurnButton.onClick.AddListener(OnEndTurnClicked);
            }

            if (moveButton != null)
            {
                moveButton.onClick.RemoveAllListeners();
                moveButton.onClick.AddListener(ToggleMoveMode);
            }

            // Hook up ability slot clicks
            for (int i = 0; i < abilityButtons.Count; i++)
            {
                int slotIndex = i;
                if (abilityButtons[i] != null)
                {
                    abilityButtons[i].onClick.RemoveAllListeners();
                    abilityButtons[i].onClick.AddListener(() => OnAbilitySlotClicked(slotIndex));
                }
            }

            // Sanitize combat text components
            if (turnBannerText != null)
            {
                turnBannerText.margin = Vector4.zero;
                turnBannerText.enableAutoSizing = true;
                turnBannerText.fontSizeMin = 16f;
                turnBannerText.fontSizeMax = 36f;
                turnBannerText.textWrappingMode = TextWrappingModes.Normal;
                turnBannerText.raycastTarget = false;
            }

            if (roundCounterText != null)
            {
                roundCounterText.margin = Vector4.zero;
                roundCounterText.enableAutoSizing = true;
                roundCounterText.fontSizeMin = 12f;
                roundCounterText.fontSizeMax = 24f;
                roundCounterText.raycastTarget = false;
            }

            if (endLabel != null)
            {
                endLabel.margin = Vector4.zero;
                endLabel.raycastTarget = false;
            }

            // combatLogText is styled by CombatLogPanel (fixed size, newest line at the bottom)
        }

        private void OnDestroy()
        {
            if (instance == this)
            {
                instance = null;
            }

            if (endTurnButton != null)
            {
                endTurnButton.onClick.RemoveListener(OnEndTurnClicked);
            }

            if (moveButton != null)
            {
                moveButton.onClick.RemoveListener(ToggleMoveMode);
            }
        }

        private void OnEnable()
        {
            GameManager.OnPlayModeChanged += HandlePlayModeChanged;
            TurnManager.OnTurnStateChanged += HandleTurnStateChanged;
            TurnManager.OnUnitTurnStarted += HandleUnitTurnStarted;
            TurnManager.OnCombatEnded += HandleCombatEnded;
            TurnManager.OnCombatVictoryScrapAwarded += HandleCombatVictoryScrapAwarded;
            CombatUnit.OnAnyUnitDamaged += HandleUnitDamaged;
            CombatUnit.OnAnyUnitDied += HandleUnitDied;
            GridTile.OnTileClicked += HandleTileMouseDown;
        }

        private void OnDisable()
        {
            GameManager.OnPlayModeChanged -= HandlePlayModeChanged;
            TurnManager.OnTurnStateChanged -= HandleTurnStateChanged;
            TurnManager.OnUnitTurnStarted -= HandleUnitTurnStarted;
            TurnManager.OnCombatEnded -= HandleCombatEnded;
            TurnManager.OnCombatVictoryScrapAwarded -= HandleCombatVictoryScrapAwarded;
            CombatUnit.OnAnyUnitDamaged -= HandleUnitDamaged;
            CombatUnit.OnAnyUnitDied -= HandleUnitDied;
            GridTile.OnTileClicked -= HandleTileMouseDown;
        }

        private void Start()
        {
            LocatePlayer();
            RefreshAbilityBar();

            // Ensure action bar reflects initial game mode
            if (GameManager.Instance != null && GameManager.Instance.CurrentMode != GamePlayMode.Combat)
            {
                SetCombatBarVisible(false);
            }
        }

        private GridTile lastHoveredTile;
        private Camera combatCamera;

        // Zero-GC per-frame hover raycast buffers (see HandleCombatTileRaycast / IsPointerOverUI)
        private readonly RaycastHit[] tileRaycastHits = new RaycastHit[32];
        private UnityEngine.EventSystems.PointerEventData cachedPointerData;
        private UnityEngine.EventSystems.EventSystem cachedPointerEventSystem;
        private readonly List<UnityEngine.EventSystems.RaycastResult> uiRaycastList = new List<UnityEngine.EventSystems.RaycastResult>();
        private int lastClickFrame = -1;
        private GridTile lastClickTile = null;

        private void Update()
        {
            UpdateEndTurnPulse();

            if (GameManager.Instance == null || GameManager.Instance.CurrentMode != GamePlayMode.Combat)
            {
                ClearHoveredTile();
                EnemyFocus.TileHovered = null;
                UpdateHitChancePreview(null);
                return;
            }

            if (TurnManager.Instance == null || TurnManager.Instance.CurrentState != TurnState.PlayerTurn)
            {
                ClearHoveredTile();
                EnemyFocus.TileHovered = null;
                UpdateHitChancePreview(null);
                return;
            }

            HandleAbilityHotkeys();
            HandleCombatTileRaycast();
        }

        private static readonly KeyCode[] SlotKeys = { KeyCode.Alpha1, KeyCode.Alpha2, KeyCode.Alpha3, KeyCode.Alpha4, KeyCode.Alpha5 };

        /// <summary>Number keys 1-5 pick the ability in that slot, like clicking it.</summary>
        private void HandleAbilityHotkeys()
        {
            if (PauseMenuUI.IsPaused) return;
            for (int i = 0; i < SlotKeys.Length && i < abilityButtons.Count; i++)
            {
                if (!GameInput.GetKeyDown(SlotKeys[i])) continue;
                Button button = abilityButtons[i];
                if (button != null && button.gameObject.activeInHierarchy && button.interactable) OnAbilitySlotClicked(i);
                return;
            }
        }

        #region Hit Chance Preview (Vili, 2026-10-06)

        private TMP_Text hitChanceText;
        private EnemyUnit hitChanceTarget;
        private int hitChanceSlot = -2;
        private int hitChanceSignature;
        private RectTransform targetCard;
        private TMP_Text targetName;
        private TMP_Text targetVitals;
        private RectTransform targetHpFill;
        private int targetHpShown = -1;

        public const string TargetCardName = "Target_Card";
        private const float TargetCardWidth = 340f;

        /// <summary>The ability line of the target card: the roll needed and the chance, or the enemy's save.</summary>
        public TMP_Text HitChanceText => hitChanceText;

        /// <summary>The card next to the enemy under the mouse (null until first shown).</summary>
        public RectTransform TargetCard => targetCard;

        /// <summary>
        /// While the hero aims at an enemy, a card beside it shows its name, HP and AC and what the picked
        /// ability (or the main attack) needs on the d20 and the chance, or the enemy's saving throw against it.
        /// </summary>
        private void UpdateHitChancePreview(EnemyUnit enemy)
        {
            if (enemy == null || activePlayer == null || !enemy.IsAlive)
            {
                if (targetCard != null && targetCard.gameObject.activeSelf) targetCard.gameObject.SetActive(false);
                hitChanceTarget = null;
                return;
            }

            EnsureHitChanceLabel();
            if (targetCard == null) return;

            int slot = selectedAbilitySlot >= 0 ? selectedAbilitySlot : 0;
            AbilitySO ability = activePlayer.GetAbility(slot);
            bool aimed = ability != null && ability.TargetType != AbilityTargetType.Self && !ability.TargetsEmptyTile && !ability.TargetsAllies;

            // Rebuild the text only when what it depends on changes (no per-frame strings)
            string allyWarning = aimed ? AreaAllyWarning(activePlayer, ability, enemy.GridPosition) : null;
            int signature = enemy.ArmorClass * 397 ^ HeroAttributes.GetAttackBonus(activePlayer) * 31
                ^ (int)CombatRules.AttackAdvantage(activePlayer, enemy) * 7 ^ activePlayer.GridPosition.GetHashCode()
                ^ (allyWarning != null ? allyWarning.GetHashCode() : 0);
            if (enemy != hitChanceTarget || slot != hitChanceSlot || signature != hitChanceSignature || enemy.CurrentHP != targetHpShown)
            {
                hitChanceTarget = enemy;
                hitChanceSlot = slot;
                hitChanceSignature = signature;
                targetHpShown = enemy.CurrentHP;
                targetName.text = enemy.UnitName;
                targetVitals.text = $"HP {enemy.CurrentHP} / {enemy.MaxHP}  ·  AC {enemy.ArmorClass}";
                targetHpFill.anchorMax = new Vector2(enemy.MaxHP > 0 ? Mathf.Clamp01((float)enemy.CurrentHP / enemy.MaxHP) : 0f, 1f);
                hitChanceText.text = aimed ? BuildHitChanceText(activePlayer, ability, enemy, GridManager.Instance) + allyWarning : string.Empty;
                hitChanceText.gameObject.SetActive(aimed);
                targetCard.sizeDelta = new Vector2(TargetCardWidth, aimed ? 158f : 92f);
            }
            if (!targetCard.gameObject.activeSelf) targetCard.gameObject.SetActive(true);

            Camera cam = combatCamera != null ? combatCamera : Camera.main;
            RectTransform canvasRect = targetCard.parent as RectTransform;
            if (cam == null || canvasRect == null) return;
            Canvas canvas = canvasRect.GetComponentInParent<Canvas>();
            Camera uiCam = canvas != null && canvas.renderMode != RenderMode.ScreenSpaceOverlay ? canvas.worldCamera : null;

            // Up and to the left of the enemy's head, kept on screen and clear of the bottom bar
            Vector3 head = cam.WorldToScreenPoint(enemy.transform.position + Vector3.up * 2.2f);
            if (head.z < 0f) return;
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(canvasRect, head, uiCam, out Vector2 local)) return;
            Rect area = canvasRect.rect;
            Vector2 size = targetCard.sizeDelta;
            float x = local.x - 40f;
            if (x - size.x < area.xMin + 300f) x = local.x + 40f + size.x; // flip to the right of the enemy near the turn list
            float y = Mathf.Clamp(local.y, area.yMin + 230f, area.yMax - size.y - 90f);
            x = Mathf.Clamp(x, area.xMin + size.x + 8f, area.xMax - 8f);
            targetCard.anchoredPosition = new Vector2(x, y);
        }

        /// <summary>
        /// Party (2026-11-29): an area spell aimed at <paramref name="center"/> also hits the heroes standing in it.
        /// Returns a warning line naming them, or null when no ally stands there (or the ability has no area).
        /// </summary>
        public static string AreaAllyWarning(PlayerUnit caster, AbilitySO ability, Vector2Int center)
        {
            if (caster == null || ability == null || ability.AreaOfEffectRadius <= 0) return null;
            if (!CombatRules.TryGetSave(ability, out _, out _)) return null;
            List<PlayerUnit> allies = AbilityExecutor.CollectAlliesInArea3x3(caster, center, GridManager.Instance);
            if (allies.Count == 0) return null;
            var names = new System.Text.StringBuilder();
            for (int i = 0; i < allies.Count; i++)
            {
                if (i > 0) names.Append(i == allies.Count - 1 ? " and " : ", ");
                names.Append(allies[i].UnitName);
            }
            return $"\n<color=#FFB347>Careful: also hits {names}!</color>";
        }

        private void EnsureHitChanceLabel()
        {
            if (targetCard != null) return;
            Canvas canvas = GetComponentInParent<Canvas>(true);
            Transform root = canvas != null ? canvas.rootCanvas.transform : transform;

            GameObject card = new GameObject(TargetCardName, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            card.transform.SetParent(root, false);
            targetCard = (RectTransform)card.transform;
            targetCard.anchorMin = targetCard.anchorMax = new Vector2(0.5f, 0.5f);
            targetCard.pivot = new Vector2(1f, 0f);
            targetCard.sizeDelta = new Vector2(TargetCardWidth, 150f);
            Image back = card.GetComponent<Image>();
            if (panelDarkSprite != null)
            {
                back.sprite = panelDarkSprite;
                back.type = Image.Type.Sliced;
                back.color = Color.white;
            }
            else
            {
                back.color = UITheme.PanelSlate;
            }
            back.raycastTarget = false;

            targetName = NewText("Target_Name", card.transform);
            TopStrip(targetName.rectTransform, 14f, 30f);
            targetName.fontSize = 23f;
            targetName.enableAutoSizing = true;
            targetName.fontSizeMin = 16f;
            targetName.fontSizeMax = 23f;
            targetName.fontStyle = FontStyles.Bold | FontStyles.SmallCaps;
            targetName.color = UITheme.GoldAccent;
            targetName.alignment = TextAlignmentOptions.MidlineLeft;
            targetName.textWrappingMode = TextWrappingModes.NoWrap;
            targetName.overflowMode = TextOverflowModes.Ellipsis;
            targetName.raycastTarget = false;

            Image track = EnsureImage(card.transform, "Target_HP_Track", HudShapes.RoundedSquare, new Color(0.05f, 0.04f, 0.05f, 0.95f));
            track.type = Image.Type.Sliced;
            TopStrip(track.rectTransform, 48f, 9f);
            Image fill = EnsureImage(track.transform, "Target_HP_Fill", HudShapes.RoundedSquare, new Color(0.80f, 0.16f, 0.14f, 1f));
            fill.type = Image.Type.Sliced;
            targetHpFill = fill.rectTransform;
            targetHpFill.anchorMin = Vector2.zero;
            targetHpFill.anchorMax = Vector2.one;
            targetHpFill.pivot = new Vector2(0f, 0.5f);
            targetHpFill.offsetMin = Vector2.zero;
            targetHpFill.offsetMax = Vector2.zero;

            targetVitals = NewText("Target_Vitals", card.transform);
            TopStrip(targetVitals.rectTransform, 62f, 24f);
            targetVitals.fontSize = 18f;
            targetVitals.color = UITheme.CreamText;
            targetVitals.alignment = TextAlignmentOptions.MidlineLeft;
            targetVitals.raycastTarget = false;

            hitChanceText = NewText("HitChance_Label", card.transform);
            TopStrip(hitChanceText.rectTransform, 92f, 50f);
            hitChanceText.fontSize = 17f;
            hitChanceText.alignment = TextAlignmentOptions.TopLeft;
            hitChanceText.color = UITheme.CreamText;
            hitChanceText.richText = true;
            hitChanceText.raycastTarget = false;
            hitChanceText.textWrappingMode = TextWrappingModes.Normal;
            card.SetActive(false);
        }

        private static void TopStrip(RectTransform rect, float top, float height)
        {
            rect.anchorMin = new Vector2(0f, 1f);
            rect.anchorMax = new Vector2(1f, 1f);
            rect.pivot = new Vector2(0.5f, 1f);
            rect.offsetMin = new Vector2(18f, -top - height);
            rect.offsetMax = new Vector2(-18f, -top);
            rect.localScale = Vector3.one;
        }

        /// <summary>
        /// "Sword Slash: need 11+ vs AC 14 / 50% to hit", or for a saving-throw ability "Fireball: Skeleton DEX
        /// save +2 vs DC 13 / 55% to fail".
        /// </summary>
        public static string BuildHitChanceText(PlayerUnit hero, AbilitySO ability, EnemyUnit enemy, GridManager grid)
        {
            if (hero == null || ability == null || enemy == null) return string.Empty;

            if (CombatRules.TryGetSave(ability, out HeroAttribute attribute, out bool halfOnSave))
            {
                int dc = HeroAttributes.GetSaveDC(hero);
                int bonus = enemy.GetSaveBonus(attribute);
                int failPercent = 100 - CombatRules.SuccessPercent(bonus, dc, AdvantageType.None);
                string half = halfOnSave ? ", half on a save" : string.Empty;
                return $"<color=#F6D578>{ability.AbilityName}</color>: {HeroAttributes.GetShortName(attribute)} save {(bonus < 0 ? "-" : "+")}{Mathf.Abs(bonus)} vs DC {dc}\n" +
                       $"<b><size=24>{failPercent}%</size></b> to fail{half}";
            }

            if (!ability.RequiresCheck) return $"<color=#F6D578>{ability.AbilityName}</color>: always works";

            int attack = HeroAttributes.GetAttackBonus(hero);
            int cover = grid != null ? grid.GetCoverArmorBonus(hero.GridPosition, enemy.GridPosition) : 0;
            int ac = enemy.ArmorClass + cover;
            AdvantageType advantage = CombatRules.AttackAdvantage(hero, enemy);
            int need = CombatRules.NeededRoll(attack, ac);
            int percent = CombatRules.SuccessPercent(attack, ac, advantage);
            string coverText = cover > 0 ? $" (+{cover} cover)" : string.Empty;
            string advText = advantage == AdvantageType.Advantage ? ", Advantage" : advantage == AdvantageType.Disadvantage ? ", Disadvantage" : string.Empty;
            return $"<color=#F6D578>{ability.AbilityName}</color>: need {need}+ vs AC {ac}{coverText}\n" +
                   $"<b><size=24>{percent}%</size></b> to hit{advText}";
        }

        #endregion

        private bool IsEnemyOnTile(GridTile tile)
        {
            return GetEnemyOnTile(tile) != null;
        }

        private EnemyUnit GetEnemyOnTile(GridTile tile)
        {
            if (tile == null) return null;
            if (tile.IsOccupied && tile.OccupyingUnit is EnemyUnit occupant && occupant != null) return occupant;

            if (TurnManager.Instance != null)
            {
                foreach (var unit in TurnManager.Instance.ActiveUnits)
                {
                    if (unit != null && unit.IsAlive && unit is EnemyUnit enemy && unit.GridPosition == tile.GridPosition)
                    {
                        unit.EnsureTilePosition(); // unit re-registers its own tile
                        return enemy;
                    }
                }
            }
            return null;
        }

        private void ClearHoveredTile()
        {
            if (lastHoveredTile != null)
            {
                lastHoveredTile.TriggerUnhover();
                lastHoveredTile = null;
            }
        }

        private void HandleCombatTileRaycast()
        {
            // Do not raycast through interactive UI elements (buttons, dialogs, action bar)
            if (IsPointerOverUI())
            {
                ClearHoveredTile();
                EnemyFocus.TileHovered = null;
                return;
            }

            if (combatCamera == null)
            {
                combatCamera = Camera.main ?? FindAnyObjectByType<Camera>();
                if (combatCamera == null) return;
            }

            Ray ray = combatCamera.ScreenPointToRay(GameInput.GetMousePosition());
            GridTile targetTile = null;

            // Non-allocating multi-hit raycast (ignores trigger colliders such as Cellar_Encounter_Trigger)
            RaycastHit[] hits = tileRaycastHits;
            int hitCount = Physics.RaycastNonAlloc(ray, hits, 250f, ~0, QueryTriggerInteraction.Ignore);
            if (hitCount > 0)
            {
                // Insertion sort by distance (tiny N, no comparer allocation) so the nearest hit wins
                for (int i = 1; i < hitCount; i++)
                {
                    RaycastHit key = hits[i];
                    int j = i - 1;
                    while (j >= 0 && hits[j].distance > key.distance)
                    {
                        hits[j + 1] = hits[j];
                        j--;
                    }
                    hits[j + 1] = key;
                }

                // Priority 0: an explosive barrel resolves to the tile it stands on
                for (int i = 0; i < hitCount; i++)
                {
                    ExplosiveBarrel hitBarrel = hits[i].collider.GetComponentInParent<ExplosiveBarrel>();
                    if (hitBarrel != null && hitBarrel.Tile != null)
                    {
                        targetTile = hitBarrel.Tile;
                        break;
                    }
                }

                // Priority 1: Direct GridTile hit
                for (int i = 0; i < hitCount && targetTile == null; i++)
                {
                    GridTile directTile = hits[i].collider.GetComponentInParent<GridTile>();
                    if (directTile != null)
                    {
                        targetTile = directTile;
                        break;
                    }
                }

                // Priority 2: Direct CombatUnit hit -> resolve unit's tile
                if (targetTile == null)
                {
                    for (int i = 0; i < hitCount; i++)
                    {
                        CombatUnit hitUnit = hits[i].collider.GetComponentInParent<CombatUnit>();
                        if (hitUnit != null)
                        {
                            hitUnit.EnsureTilePosition();
                            targetTile = hitUnit.CurrentTile ?? (GridManager.Instance != null ? GridManager.Instance.GetTileAt(hitUnit.GridPosition) : null);
                            if (targetTile != null)
                            {
                                break;
                            }
                        }
                    }
                }

                // Priority 3: Hit floor or ground surface -> project point onto grid coordinates
                if (targetTile == null && GridManager.Instance != null)
                {
                    for (int i = 0; i < hitCount; i++)
                    {
                        RaycastHit h = hits[i];
                        if (h.collider != null && !h.collider.isTrigger)
                        {
                            Vector3 origin = GridManager.Instance.OriginWorldPosition;
                            if (Mathf.Abs(h.point.y - origin.y) < 3.0f)
                            {
                                Vector2Int gridPos = GridManager.Instance.GetGridPosition(h.point);
                                GridTile floorTile = GridManager.Instance.GetTileAt(gridPos);
                                if (floorTile != null)
                                {
                                    targetTile = floorTile;
                                    break;
                                }
                            }
                        }
                    }
                }
            }

            // Update hover state
            if (targetTile != lastHoveredTile)
            {
                if (lastHoveredTile != null)
                {
                    lastHoveredTile.TriggerUnhover();
                }

                if (targetTile != null)
                {
                    if (IsEnemyOnTile(targetTile))
                    {
                        targetTile.ApplyHighlight(TileHighlightType.EnemyTarget);
                    }
                    else
                    {
                        targetTile.TriggerHover();
                    }
                }

                lastHoveredTile = targetTile;
                EnemyFocus.TileHovered = GetEnemyOnTile(targetTile);
            }

            UpdateHitChancePreview(EnemyFocus.TileHovered as EnemyUnit);

            // Detect left click on tile
            if (targetTile != null && GameInput.GetLeftMouseButtonDown())
            {
                HandleTileClicked(targetTile);
            }
        }

        private bool IsPointerOverUI()
        {
            // No IsPointerOverGameObject() shortcut: with InputSystemUIInputModule it can lag a frame
            // behind the click, which let clicks on the action bar tray fall through to the tiles.
            if (UnityEngine.EventSystems.EventSystem.current == null) return false;

            UnityEngine.EventSystems.EventSystem eventSystem = UnityEngine.EventSystems.EventSystem.current;
            if (cachedPointerData == null || cachedPointerEventSystem != eventSystem)
            {
                cachedPointerData = new UnityEngine.EventSystems.PointerEventData(eventSystem);
                cachedPointerEventSystem = eventSystem;
            }
            UnityEngine.EventSystems.PointerEventData pointerData = cachedPointerData;
            pointerData.Reset();
            pointerData.position = GameInput.GetMousePosition();

            uiRaycastList.Clear();
            UnityEngine.EventSystems.EventSystem.current.RaycastAll(pointerData, uiRaycastList);

            for (int i = 0; i < uiRaycastList.Count; i++)
            {
                GameObject obj = uiRaycastList[i].gameObject;
                if (obj == null) continue;

                // Anything on the action bar strip (buttons, gaps, click shield) blocks tile clicks
                if (combatActionBar != null && obj.transform.IsChildOf(combatActionBar.transform))
                {
                    return true;
                }

                if (obj.GetComponentInParent<Selectable>() != null ||
                    obj.GetComponentInParent<EnemyCardPointer>() != null ||
                    obj.GetComponentInParent<Button>() != null ||
                    obj.GetComponentInParent<TMP_InputField>() != null)
                {
                    return true;
                }

                string n = obj.name; // case-insensitive search without allocating a lowered copy
                if (n.IndexOf("dialogue", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    n.IndexOf("shop", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    n.IndexOf("modal", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    n.IndexOf("popup", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    n.IndexOf("button", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    return true;
                }
            }

            return false;
        }

        #endregion

        #region Player & Ability Bar Setup

        private void LocatePlayer()
        {
            // Party (2026-11-29): in a fight the bar belongs to the hero whose turn it is
            PlayerUnit acting = Party.Acting;
            if (acting != null && acting != activePlayer && TurnManager.Instance != null && TurnManager.Instance.IsCombatActive)
            {
                activePlayer = acting;
            }

            if (activePlayer == null)
            {
                activePlayer = Party.Leader;
            }

            if (activePlayer != null)
            {
                if (activePlayer.ActiveAbilities == null || activePlayer.ActiveAbilities.Count == 0)
                {
                    activePlayer.InitializeUnit();
                }
                activePlayer.EnsureTilePosition();
            }
        }

        /// <summary>
        /// Populates the 4 action buttons with abilities from the hero's CharacterClassSO loadout.
        /// </summary>
        public void RefreshAbilityBar()
        {
            LocatePlayer();

            if (activePlayer == null) return;

            IReadOnlyList<AbilitySO> abilities = activePlayer.ActiveAbilities;
            EnsureAbilityButtonCount(abilities.Count);

            for (int i = 0; i < abilityButtons.Count; i++)
            {
                if (i < abilities.Count && abilities[i] != null)
                {
                    AbilitySO ability = abilities[i];

                    // Rogue ability rework: Lockpick is an exploration passive, excluded from combat action bar
                    if (ability.AbilityID.IndexOf("lockpick", StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        abilityButtons[i].gameObject.SetActive(false);
                        continue;
                    }

                    abilityButtons[i].gameObject.SetActive(true);

                    if (abilityNames.Count > i && abilityNames[i] != null)
                    {
                        abilityNames[i].text = ability.AbilityName;
                    }

                    if (abilityRanges.Count > i && abilityRanges[i] != null)
                    {
                        string range = ability.TargetType == AbilityTargetType.Self ? "Self" : $"Rng: {ability.Range}";
                        // Bonus actions are marked on their card (D&D action economy, Vili 2026-10-06)
                        abilityRanges[i].text = ActionEconomy.IsBonusAction(ability) ? range + "  <color=#7FD4FF>Bonus</color>" : range;
                    }

                    if (abilityIcons.Count > i && abilityIcons[i] != null)
                    {
                        if (ability.AbilityIcon != null)
                        {
                            abilityIcons[i].sprite = ability.AbilityIcon;
                            abilityIcons[i].enabled = true;
                        }
                        else if (defaultAbilityIconSprite != null)
                        {
                            abilityIcons[i].sprite = defaultAbilityIconSprite;
                            abilityIcons[i].enabled = true;
                        }
                    }

                    // Enable/disable based on whether action has already been used, or the ability is cooling down
                    int cooldown = activePlayer.GetCooldownRemaining(i);
                    SetCooldownBadge(i, cooldown);
                    bool usable = !activePlayer.IsAbilityCostSpent(i) && cooldown <= 0 && TurnManager.Instance?.CurrentState == TurnState.PlayerTurn;
                    abilityButtons[i].interactable = usable;
                    if (abilityIcons.Count > i && abilityIcons[i] != null) abilityIcons[i].color = usable ? Color.white : DimIconColor;

                    // Gold frame on the picked slot
                    Transform select = abilityButtons[i].transform.Find("Slot_Select");
                    if (select != null && select.gameObject.activeSelf != (selectedAbilitySlot == i)) select.gameObject.SetActive(selectedAbilitySlot == i);

                    // "NEW" on the fifth slot until the hero first uses it (level 4, Vili 2026-10-17)
                    if (i == MaxAbilitySlots - 1) SetNewBadge(abilityButtons[i].transform, !StoryFlags.Has(NewFifthAbilityFlag));

                    // Attach tooltip listener for rich ability card on hover
                    AbilityTooltipUI tooltip = abilityButtons[i].GetComponent<AbilityTooltipUI>();
                    if (tooltip == null) tooltip = abilityButtons[i].gameObject.AddComponent<AbilityTooltipUI>();
                    tooltip.SlotIndex = i;
                }
                else
                {
                    abilityButtons[i].gameObject.SetActive(false);
                }
            }

            bool heroTurn = TurnManager.Instance != null && TurnManager.Instance.CurrentState == TurnState.PlayerTurn;
            if (endTurnButton != null)
            {
                endTurnButton.interactable = heroTurn;
                if (endLabel != null) endLabel.text = heroTurn ? "END" : "WAIT";
                if (endHourglass != null) endHourglass.color = heroTurn ? Color.white : DimIconColor;
            }

            // Locked "LV 4" slot until the hero has a fifth ability
            if (lockedSlot != null)
            {
                bool showLocked = abilities.Count < MaxAbilitySlots && activePlayer.CharacterClass != null && activePlayer.CharacterClass.Level4Ability != null;
                if (lockedSlot.activeSelf != showLocked) lockedSlot.SetActive(showLocked);
                if (showLocked) lockedSlot.transform.SetAsLastSibling();
            }

            RefreshPotionSlot(heroTurn);
            RefreshEconomyRow(heroTurn);
            RefreshMoveButton();
            RefreshRingButton();
            RefreshActionRow();
        }

        #region Queen's Ring (critical review C3)

        private const string RingButtonName = "QueensRing_Button";
        private const string SignetRingItemId = "item_signet_ring";
        private const string SignetRingQuestId = "quest_lost_signet_ring";
        private Button ringButton;

        /// <summary>
        /// The hero can show Queen Isolde's ring to the King: they carry it, or Othelia lent it back after
        /// her quest.
        /// </summary>
        public static bool HeroHasQueensRing()
        {
            Economy.InventoryManager inventory = Economy.InventoryManager.Instance;
            if (inventory != null)
            {
                Data.ItemSO ring = inventory.FindItemByID(SignetRingItemId);
                if (ring != null && inventory.HasItem(ring, 1)) return true;
            }
            Economy.QuestManager quests = Economy.QuestManager.Instance;
            return quests != null && quests.IsQuestCompleted(SignetRingQuestId);
        }

        private Bosses.GargoyleKingBoss FindRingTarget()
        {
            if (TurnManager.Instance == null || !TurnManager.Instance.IsCombatActive) return null;
            IReadOnlyList<CombatUnit> units = TurnManager.Instance.ActiveUnits;
            for (int i = 0; i < units.Count; i++)
            {
                if (units[i] is Bosses.GargoyleKingBoss king && king.CanBeShownTheRing) return king;
            }
            return null;
        }

        /// <summary>Shows the "Show the Queen's Ring" button while it can be used (Stone Form, hero's turn).</summary>
        private void RefreshRingButton()
        {
            bool available = activePlayer != null && !activePlayer.HasActedThisTurn
                && TurnManager.Instance != null && TurnManager.Instance.CurrentState == TurnState.PlayerTurn
                && FindRingTarget() != null && HeroHasQueensRing();

            if (!available)
            {
                if (ringButton != null) ringButton.gameObject.SetActive(false);
                return;
            }

            if (ringButton == null && combatActionBar != null)
            {
                GameObject go = new GameObject(RingButtonName, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(Button));
                go.transform.SetParent(combatActionBar.transform, false);
                SetLeftMiddle((RectTransform)go.transform, new Vector2(SlotsStartX + 90f, EconomyRowY + 46f), new Vector2(260f, 44f));
                Image back = go.GetComponent<Image>();
                back.sprite = HudShapes.RoundedSquare;
                back.type = Image.Type.Sliced;
                back.color = new Color(0.40f, 0.28f, 0.08f, 0.95f);
                ringButton = go.GetComponent<Button>();
                ringButton.targetGraphic = back;
                ringButton.onClick.AddListener(OnRingClicked);
                TMP_Text label = NewText("Label", go.transform);
                Stretch(label.rectTransform, 4f);
                label.text = "Show the Queen's Ring";
                StyleRowLabel(label);
                label.alignment = TextAlignmentOptions.Center;
                label.color = UITheme.GoldAccent;
            }
            if (ringButton != null)
            {
                ringButton.gameObject.SetActive(true);
                ringButton.interactable = true;
            }
        }

        private void OnRingClicked()
        {
            LocatePlayer();
            Bosses.GargoyleKingBoss king = FindRingTarget();
            if (activePlayer == null || king == null || activePlayer.HasActedThisTurn) return;

            if (king.BreakStoneArmorWithRing(2))
            {
                activePlayer.HasActedThisTurn = true;
                LogCombatMessage($"{activePlayer.UnitName} raises Queen Isolde's ring. The Gargoyle King's stone armour cracks for 2 turns!");
            }
            selectedAbilitySlot = -1;
            RefreshAbilityBar();
            UpdateMovementHighlights();
        }

        #endregion

        #region Action Row: Dash, Dodge, Disengage, scrolls and poison (Vili, 2026-10-06)

        private const float PocketX = BarWidth + 18f;
        private const float PocketCell = 52f;
        private const float PocketGap = 6f;
        private const int PocketColumns = 3;
        public const string PocketName = "Actions_Pocket";

        /// <summary>The basic actions and combat items in the pocket right of the action bar.</summary>
        public enum RowAction { Dash, Dodge, Disengage, Warding, Embers, Poison, ClassFeature, Help }

        private static readonly RowAction[] RowOrder =
        {
            RowAction.Dash, RowAction.Dodge, RowAction.Disengage, RowAction.Warding, RowAction.Embers, RowAction.Poison,
            RowAction.ClassFeature, RowAction.Help
        };

        private readonly Button[] rowButtons = new Button[8];
        private readonly TMP_Text[] rowLabels = new TMP_Text[8];
        private readonly Image[] rowIcons = new Image[8];
        private readonly Image[] rowMarks = new Image[8];
        private TMP_Text economyText;
        private RectTransform pocket;
        private GameObject hintCard;

        /// <summary>The row button for <paramref name="action"/> (null until the bar is built).</summary>
        public Button GetRowButton(RowAction action) => rowButtons[(int)action];

        /// <summary>The old one-line "Action ● Bonus ● Move ● Reaction" text (kept hidden; the row of marks shows it).</summary>
        public TMP_Text EconomyText => economyText;

        /// <summary>The "ACTIONS" pocket right of the bar (null until built).</summary>
        public RectTransform ActionsPocket => pocket;

        private void EnsureActionRow()
        {
            if (combatActionBar == null) return;

            Transform pocketTr = combatActionBar.transform.Find(PocketName);
            GameObject pocketObj = pocketTr != null ? pocketTr.gameObject : new GameObject(PocketName, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            pocketObj.transform.SetParent(combatActionBar.transform, false);
            pocket = (RectTransform)pocketObj.transform;
            pocket.anchorMin = pocket.anchorMax = new Vector2(0f, 0.5f);
            pocket.pivot = new Vector2(0f, 0f);
            pocket.anchoredPosition = new Vector2(PocketX, -BarHeight * 0.5f - 6f);
            pocket.localScale = Vector3.one;
            Image pocketBack = pocketObj.GetComponent<Image>();
            if (panelDarkSprite != null)
            {
                pocketBack.sprite = panelDarkSprite;
                pocketBack.type = Image.Type.Sliced;
                pocketBack.color = new Color(1f, 1f, 1f, 0.93f);
            }
            else
            {
                pocketBack.color = UITheme.PanelSlate;
            }
            pocketBack.raycastTarget = true; // clicks between the buttons never reach the grid

            Image tab = EnsureImage(pocket, "Pocket_Tab", HudShapes.RoundedSquare, new Color(0.10f, 0.09f, 0.12f, 0.96f));
            tab.type = Image.Type.Sliced;
            RectTransform tabRect = tab.rectTransform;
            tabRect.anchorMin = tabRect.anchorMax = new Vector2(0.5f, 1f);
            tabRect.pivot = new Vector2(0.5f, 0.5f);
            tabRect.anchoredPosition = new Vector2(0f, 2f);
            tabRect.sizeDelta = new Vector2(96f, 20f);
            TMP_Text tabText = FindOrNewChildText(tab.transform, "Label");
            Stretch(tabText.rectTransform, 0f);
            tabText.text = "ACTIONS";
            tabText.fontSize = 12f;
            tabText.fontStyle = FontStyles.Bold;
            tabText.characterSpacing = 2f;
            tabText.color = UITheme.GoldAccent;
            tabText.alignment = TextAlignmentOptions.Center;
            tabText.raycastTarget = false;

            for (int i = 0; i < RowOrder.Length; i++)
            {
                if (rowButtons[i] != null) continue;
                RowAction action = RowOrder[i];
                string objectName = "ActionRow_" + action;
                Transform existing = pocket.Find(objectName) ?? combatActionBar.transform.Find(objectName);
                if (existing != null && existing.Find("Pocket_Icon") == null)
                {
                    // A button from the old text row: rebuild it as a pocket square
                    if (Application.isPlaying) Destroy(existing.gameObject); else DestroyImmediate(existing.gameObject);
                    existing = null;
                }
                GameObject go = existing != null
                    ? existing.gameObject
                    : new GameObject(objectName, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(Button));
                go.transform.SetParent(pocket, false);
                RectTransform rect = (RectTransform)go.transform;
                rect.anchorMin = rect.anchorMax = new Vector2(0f, 0f);
                rect.pivot = new Vector2(0f, 0f);
                rect.sizeDelta = new Vector2(PocketCell, PocketCell);

                Image back = go.GetComponent<Image>();
                back.sprite = HudShapes.RoundedSquare;
                back.type = Image.Type.Sliced;
                back.color = SlotBackColor;
                back.raycastTarget = true;
                Button button = go.GetComponent<Button>();
                button.targetGraphic = back;
                button.transition = Selectable.Transition.ColorTint;
                button.onClick.RemoveAllListeners();
                button.onClick.AddListener(() => OnRowActionClicked(action));

                Image frame = EnsureImage(go.transform, "Pocket_Frame", slotFrameSprite, slotFrameSprite != null ? Color.white : Color.clear);
                frame.type = slotFrameSprite != null ? Image.Type.Sliced : Image.Type.Simple;
                Stretch(frame.rectTransform, 0f);
                Image icon = EnsureImage(go.transform, "Pocket_Icon", RowActionIcon(action), Color.white);
                icon.preserveAspect = true;
                Stretch(icon.rectTransform, 6f);
                Image mark = EnsureImage(go.transform, "Pocket_Mark", HudShapes.Disc, ActionGreen);
                RectTransform markRect = mark.rectTransform;
                markRect.anchorMin = markRect.anchorMax = new Vector2(0f, 1f);
                markRect.pivot = new Vector2(0.5f, 0.5f);
                markRect.anchoredPosition = new Vector2(4f, -4f);
                markRect.sizeDelta = new Vector2(13f, 13f);

                TMP_Text count = FindOrNewChildText(go.transform, "Pocket_Count");
                RectTransform countRect = count.rectTransform;
                countRect.anchorMin = countRect.anchorMax = new Vector2(1f, 0f);
                countRect.pivot = new Vector2(1f, 0f);
                countRect.anchoredPosition = new Vector2(-3f, 1f);
                countRect.sizeDelta = new Vector2(26f, 18f);
                count.fontSize = 14f;
                count.fontStyle = FontStyles.Bold;
                count.color = UITheme.CreamText;
                count.alignment = TextAlignmentOptions.BottomRight;
                count.raycastTarget = false;
                count.outlineWidth = 0.25f;
                count.outlineColor = new Color32(0, 0, 0, 255);

                // Hovering a pocket button shows its card above the pocket
                RowActionHint hint = go.GetComponent<RowActionHint>();
                if (hint == null) hint = go.AddComponent<RowActionHint>();
                hint.Owner = this;
                hint.Action = action;

                rowButtons[i] = button;
                rowLabels[i] = count;
                rowIcons[i] = icon;
                rowMarks[i] = mark;
                go.SetActive(false);
            }

            EnsureHintCard();

            if (economyText == null)
            {
                Transform existing = combatActionBar.transform.Find("Action_Economy");
                GameObject textObj = existing != null
                    ? existing.gameObject
                    : new GameObject("Action_Economy", typeof(RectTransform), typeof(TextMeshProUGUI));
                textObj.transform.SetParent(combatActionBar.transform, false);
                economyText = textObj.GetComponent<TMP_Text>();
                economyText.raycastTarget = false;
                textObj.SetActive(false);
            }
        }

        /// <summary>The icon of a pocket button: the item's own icon for scrolls and poison.</summary>
        private Sprite RowActionIcon(RowAction action)
        {
            switch (action)
            {
                case RowAction.Warding: return ItemIcon(CombatScrolls.WardingScrollId);
                case RowAction.Embers: return ItemIcon(CombatScrolls.EmbersScrollId);
                case RowAction.Poison: return ItemIcon(Economy.ShopManager.POISON_VIAL_ID);
                case RowAction.ClassFeature:
                    return activePlayer != null && activePlayer.IsArcaneRecoveryReady ? HudIcon("ArcaneRecovery") : HudIcon("ActionSurge");
                default: return HudIcon(action.ToString());
            }
        }

        private static Sprite ItemIcon(string itemId)
        {
            Economy.InventoryManager inventory = Economy.InventoryManager.Instance;
            ItemSO item = inventory != null ? inventory.FindItemByID(itemId) : null;
            return item != null ? item.ItemIcon : null;
        }

        /// <summary>A HUD icon from Resources/HudIcons (made with Tools/Icons/gen_hud.js).</summary>
        public static Sprite HudIcon(string name) => Resources.Load<Sprite>("HudIcons/" + name);

        private void EnsureHintCard()
        {
            Transform existing = combatActionBar.transform.Find("Action_Row_Hint");
            if (existing != null && existing.GetComponent<Image>() == null)
            {
                if (Application.isPlaying) Destroy(existing.gameObject); else DestroyImmediate(existing.gameObject);
                existing = null;
            }
            hintCard = existing != null ? existing.gameObject : new GameObject("Action_Row_Hint", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            hintCard.transform.SetParent(combatActionBar.transform, false);
            RectTransform rect = (RectTransform)hintCard.transform;
            rect.anchorMin = rect.anchorMax = new Vector2(0f, 0.5f);
            rect.pivot = new Vector2(1f, 0f);
            rect.anchoredPosition = new Vector2(PocketX + 8f + PocketColumns * (PocketCell + PocketGap) + 2f, BarHeight * 0.5f + 82f);
            rect.sizeDelta = new Vector2(400f, 150f);
            Image back = hintCard.GetComponent<Image>();
            if (panelDarkSprite != null)
            {
                back.sprite = panelDarkSprite;
                back.type = Image.Type.Sliced;
                back.color = Color.white;
            }
            else
            {
                back.color = UITheme.PanelSlate;
            }
            back.raycastTarget = false;

            rowHintText = FindOrNewChildText(hintCard.transform, "Hint_Text");
            Stretch(rowHintText.rectTransform, 18f);
            rowHintText.fontSize = 18f;
            rowHintText.alignment = TextAlignmentOptions.TopLeft;
            rowHintText.color = UITheme.CreamText;
            rowHintText.richText = true;
            rowHintText.raycastTarget = false;
            rowHintText.textWrappingMode = TextWrappingModes.Normal;
            rowHintText.text = string.Empty;
            hintCard.SetActive(false);
        }

        private TMP_Text rowHintText;

        /// <summary>The text of the card above the pocket that explains the hovered button.</summary>
        public TMP_Text RowHintText => rowHintText;

        /// <summary>Shows (or with null, hides) the card explaining a pocket button.</summary>
        public void ShowRowHint(RowAction? action)
        {
            if (rowHintText == null) return;
            if (!action.HasValue)
            {
                rowHintText.text = string.Empty;
                if (hintCard != null && hintCard.activeSelf) hintCard.SetActive(false);
                return;
            }

            string description = action == RowAction.ClassFeature && activePlayer != null
                ? (activePlayer.IsArcaneRecoveryReady
                    ? $"<b>{ClassFeatures.RecoveryName(activePlayer)}</b>: the ability with the longest cooldown is ready again (once per fight)."
                    : $"<b>{ClassFeatures.ActionSurgeName(activePlayer)}</b>: take one more action this turn, once per fight.")
                : RowActionDescription(action.Value);
            rowHintText.text = HintCardText(description, RowCostLabel(action.Value));
            if (hintCard != null && !hintCard.activeSelf) hintCard.SetActive(true);
        }

        /// <summary>Shows the locked slot's card ("Retaliation: learned at level 4") or hides it.</summary>
        public void ShowLockedHint(bool show)
        {
            if (rowHintText == null) return;
            if (!show)
            {
                ShowRowHint(null);
                return;
            }
            rowHintText.text = HintCardText(LockedSlotText(), "<color=#B8B2A4>Locked</color>");
            if (hintCard != null && !hintCard.activeSelf) hintCard.SetActive(true);
        }

        /// <summary>The ability or action name in gold on top, the cost under it, then what it does.</summary>
        public static string HintCardText(string description, string cost)
        {
            string title = description, body = string.Empty;
            int split = description.IndexOf("</b>", StringComparison.Ordinal);
            if (description.StartsWith("<b>", StringComparison.Ordinal) && split > 0)
            {
                title = description.Substring(3, split - 3);
                body = description.Substring(split + 4).TrimStart(':', ' ');
                if (body.Length > 0) body = char.ToUpperInvariant(body[0]) + body.Substring(1);
            }
            return $"<size=22><color=#F6D578>{title}</color></size>\n{cost}\n<color=#E8E1CF>{body}</color>";
        }

        private bool IsBonusRowAction(RowAction action)
        {
            bool cunning = activePlayer != null && activePlayer.GetMobilityActionCost() == ActionCost.BonusAction;
            return action == RowAction.Poison
                || ((action == RowAction.Dash || action == RowAction.Disengage) && cunning)
                || (action == RowAction.ClassFeature && activePlayer != null && activePlayer.IsArcaneRecoveryReady);
        }

        private string RowCostLabel(RowAction action)
        {
            string cost = IsBonusRowAction(action) ? "<color=#F39A33>Bonus action</color>" : "<color=#8FD18F>Action</color>";
            if (action == RowAction.ClassFeature) cost += " · once per fight";
            else if ((action == RowAction.Dash || action == RowAction.Disengage) && IsBonusRowAction(action)) cost += " · " + ClassFeatures.CunningActionName(activePlayer);
            return cost;
        }

        /// <summary>What each row button does, in one line.</summary>
        public static string RowActionDescription(RowAction action)
        {
            switch (action)
            {
                case RowAction.Dash: return "<b>Dash</b>: this turn's move reaches twice as far (or move again after moving).";
                case RowAction.Dodge: return "<b>Dodge</b>: attacks against you have Disadvantage until your next turn.";
                case RowAction.Disengage: return "<b>Disengage</b>: walk away from enemies this turn without giving free attacks.";
                case RowAction.Warding: return "<b>Scroll of Warding</b>: a mana shield stops the next two blows.";
                case RowAction.Embers: return "<b>Scroll of Embers</b>: 2d4 fire to every enemy (DEX save DC 13 for half).";
                case RowAction.ClassFeature: return "<b>Action Surge</b> (Sir Roland, Bram, Grisa): take one more action this turn, once per fight. "
                    + "<b>Arcane Recovery</b> (Elisa, Maren, Fennick, Wren, Vesper): an ability on cooldown is ready again, once per fight.";
                case RowAction.Help: return "<b>Help</b>: get a downed ally next to you back on their feet with 1 HP.";
                default: return "<b>Poison Vial</b>: coat your blade; your next hit deals extra poison damage.";
            }
        }

        private void RefreshActionRow()
        {
            EnsureActionRow();

            TurnManager tm = TurnManager.Instance;
            bool combat = activePlayer != null && tm != null && tm.IsCombatActive;
            bool heroTurn = combat && tm.CurrentState == TurnState.PlayerTurn;

            int shown = 0;
            for (int i = 0; i < RowOrder.Length; i++)
            {
                Button button = rowButtons[i];
                if (button == null) continue;

                RowAction action = RowOrder[i];
                bool show = combat && IsRowActionShown(action);
                if (button.gameObject.activeSelf != show) button.gameObject.SetActive(show);
                if (!show) continue;

                int col = shown % PocketColumns, row = shown / PocketColumns;
                ((RectTransform)button.transform).anchoredPosition = new Vector2(8f + col * (PocketCell + PocketGap), 8f + row * (PocketCell + PocketGap));
                shown++;

                bool usable = heroTurn && CanDoRowAction(action);
                button.interactable = usable;
                if (rowIcons[i] != null)
                {
                    if (action == RowAction.ClassFeature || rowIcons[i].sprite == null) rowIcons[i].sprite = RowActionIcon(action);
                    rowIcons[i].color = usable ? Color.white : DimIconColor;
                }
                if (rowMarks[i] != null)
                {
                    bool bonus = IsBonusRowAction(action);
                    rowMarks[i].sprite = bonus ? HudShapes.Triangle : HudShapes.Disc;
                    rowMarks[i].color = usable ? (bonus ? BonusOrange : ActionGreen) : SpentGrey;
                }
                if (rowLabels[i] != null) rowLabels[i].text = RowCountText(action);
            }

            if (pocket != null)
            {
                bool showPocket = shown > 0;
                if (pocket.gameObject.activeSelf != showPocket) pocket.gameObject.SetActive(showPocket);
                int cols = Mathf.Min(PocketColumns, Mathf.Max(1, shown));
                int rows = Mathf.Max(1, (shown + PocketColumns - 1) / PocketColumns);
                pocket.sizeDelta = new Vector2(16f + cols * PocketCell + (cols - 1) * PocketGap, 16f + rows * PocketCell + (rows - 1) * PocketGap);
            }

            if (economyText != null && heroTurn) economyText.text = BuildEconomyText(activePlayer);
            if (!heroTurn) ShowRowHint(null);
        }

        /// <summary>How many of a combat item are left ("" for the basic actions).</summary>
        private static string RowCountText(RowAction action)
        {
            switch (action)
            {
                case RowAction.Warding: return CombatScrolls.Count(CombatScrolls.WardingScrollId).ToString();
                case RowAction.Embers: return CombatScrolls.Count(CombatScrolls.EmbersScrollId).ToString();
                case RowAction.Poison: return PoisonVialCount().ToString();
                default: return string.Empty;
            }
        }

        /// <summary>"● Action  ● Bonus  ● Move  ● Reaction": lit while still available this turn.</summary>
        public static string BuildEconomyText(PlayerUnit hero)
        {
            if (hero == null) return string.Empty;
            return Pip("Action", !hero.HasActedThisTurn, "#8FD18F") + "    "
                 + Pip("Bonus action", !hero.HasUsedBonusActionThisTurn, "#7FD4FF") + "    "
                 + Pip("Move", !hero.HasMovedThisTurn && hero.MovementRange > 0, "#F6D578") + "    "
                 + Pip("Reaction", !hero.HasUsedReactionThisRound && hero.ReactionWeapon != null, "#E8A07A");
        }

        private static string Pip(string label, bool available, string color)
        {
            return available
                ? $"<color={color}>• {label}</color>"
                : $"<color=#5E6470>· {label}</color>";
        }

        private bool IsRowActionShown(RowAction action)
        {
            switch (action)
            {
                case RowAction.Warding: return CombatScrolls.Count(CombatScrolls.WardingScrollId) > 0;
                case RowAction.Embers: return CombatScrolls.Count(CombatScrolls.EmbersScrollId) > 0;
                case RowAction.Poison: return PoisonVialCount() > 0;
                case RowAction.ClassFeature: return activePlayer != null && (activePlayer.IsActionSurgeReady || activePlayer.IsArcaneRecoveryReady);
                case RowAction.Help: return AnyHeroDowned();
                default: return true;
            }
        }

        private bool CanDoRowAction(RowAction action)
        {
            if (activePlayer == null || activePlayer.IsWalking) return false;
            switch (action)
            {
                case RowAction.Dash: return activePlayer.CanDash;
                case RowAction.Dodge: return activePlayer.CanDodge;
                case RowAction.Disengage: return activePlayer.CanDisengage;
                case RowAction.Warding: return CombatScrolls.CanRead(activePlayer, CombatScrolls.WardingScrollId);
                case RowAction.Embers: return CombatScrolls.CanRead(activePlayer, CombatScrolls.EmbersScrollId);
                case RowAction.Poison: return !activePlayer.HasUsedBonusActionThisTurn && activePlayer.PoisonCoatingBonus <= 0 && PoisonVialCount() > 0;
                case RowAction.ClassFeature: return activePlayer.CanActionSurge || activePlayer.CanArcaneRecovery;
                case RowAction.Help: return activePlayer.CanHelp;
                default: return false;
            }
        }

        /// <summary>Whether a hero lies downed in the running fight (the Help button shows then).</summary>
        private static bool AnyHeroDowned()
        {
            TurnManager tm = TurnManager.Instance;
            if (tm == null || !tm.IsCombatActive) return false;
            IReadOnlyList<CombatUnit> units = tm.ActiveUnits;
            for (int i = 0; i < units.Count; i++)
            {
                if (units[i] is PlayerUnit hero && hero != null && hero.IsDowned) return true;
            }
            return false;
        }

        private static int PoisonVialCount()
        {
            Economy.InventoryManager inventory = Economy.InventoryManager.Instance;
            if (inventory == null) return 0;
            ItemSO vial = inventory.FindItemByID(Economy.ShopManager.POISON_VIAL_ID);
            return vial != null ? inventory.GetItemCount(vial) : 0;
        }

        /// <summary>Takes a basic action or uses a combat item from the action row.</summary>
        public void OnRowActionClicked(RowAction action)
        {
            LocatePlayer();
            TurnManager tm = TurnManager.Instance;
            if (activePlayer == null || activePlayer.IsWalking || tm == null || tm.CurrentState != TurnState.PlayerTurn) return;
            if (RerollableRoll.IsAwaitingDecision || !CanDoRowAction(action)) return;

            bool done = false;
            switch (action)
            {
                case RowAction.Dash:
                    done = activePlayer.Dash();
                    if (done) LogCombatMessage($"{activePlayer.UnitName} dashes: {activePlayer.MovementRange} tiles of movement this turn.");
                    break;
                case RowAction.Dodge:
                    done = activePlayer.Dodge();
                    if (done) LogCombatMessage($"{activePlayer.UnitName} takes the Dodge action: attacks against them have Disadvantage until their next turn.");
                    break;
                case RowAction.Disengage:
                    done = activePlayer.Disengage();
                    if (done) LogCombatMessage($"{activePlayer.UnitName} disengages: moving away provokes no free attacks this turn.");
                    break;
                case RowAction.Warding:
                    done = CombatScrolls.ReadWarding(activePlayer);
                    break;
                case RowAction.Embers:
                    done = CombatScrolls.ReadEmbers(activePlayer, tm.ActiveUnits);
                    break;
                case RowAction.ClassFeature:
                    done = activePlayer.CanActionSurge ? activePlayer.ActionSurge() : activePlayer.ArcaneRecovery() != null;
                    break;
                case RowAction.Help:
                    PlayerUnit helped = activePlayer.HelpUp();
                    done = helped != null;
                    if (done) LogCombatMessage($"{activePlayer.UnitName} helps {helped.UnitName} back to their feet.");
                    break;
                case RowAction.Poison:
                    if (Economy.InventoryManager.Instance != null && Economy.InventoryManager.Instance.TryCoatWithPoisonVial(activePlayer))
                    {
                        activePlayer.HasUsedBonusActionThisTurn = true;
                        LogCombatMessage($"{activePlayer.UnitName} coats their blade with poison: the next hit deals +{activePlayer.PoisonCoatingBonus} damage.");
                        done = true;
                    }
                    break;
            }

            if (!done) return;
            selectedAbilitySlot = -1;
            RefreshAbilityBar();
            UpdateMovementHighlights();
        }

        #endregion

        /// <summary>
        /// The level-4 fifth ability (critical review B8) needs a fifth card: clone the last card, wire it to
        /// its slot and narrow every card so the row still fits the action bar.
        /// </summary>
        private void EnsureAbilityButtonCount(int count)
        {
            if (abilityButtons.Count == 0) return;

            Button template = abilityButtons[abilityButtons.Count - 1];
            if (template == null) return;

            bool cloned = false;
            while (abilityButtons.Count < count)
            {
                int slotIndex = abilityButtons.Count;
                Button clone = Instantiate(template, template.transform.parent, false);
                clone.name = $"Ability_Button_{slotIndex + 1}";
                clone.onClick.RemoveAllListeners();
                clone.onClick.AddListener(() => OnAbilitySlotClicked(slotIndex));

                Transform badge = clone.transform.Find(CooldownBadgeName);
                if (badge != null) badge.gameObject.SetActive(false);

                abilityButtons.Add(clone);
                abilityIcons.Add(null);
                abilityNames.Add(null);
                abilityRanges.Add(null);
                cloned = true;
            }

            // Re-find the icon / name / range texts of the new slot and give it its number
            if (cloned)
            {
                AutoLocateComponents();
                for (int i = 0; i < abilityButtons.Count; i++)
                {
                    if (abilityButtons[i] != null) StyleAbilitySlot(i);
                }
                if (lockedSlot != null) lockedSlot.transform.SetAsLastSibling();
            }

            // Every slot is the same square, four or five of them
            for (int i = 0; i < abilityButtons.Count; i++)
            {
                if (abilityButtons[i] == null) continue;
                RectTransform rect = abilityButtons[i].GetComponent<RectTransform>();
                if (rect != null) rect.sizeDelta = new Vector2(SlotSize, SlotSize);
            }
        }

        private const string CooldownBadgeName = "Cooldown_Badge";
        private static readonly string[] CooldownStrings = { "0", "1", "2", "3", "4", "5", "6", "7", "8", "9" };

        /// <summary>
        /// Shows the turns left on an ability's cooldown as a big number over its icon (critical review B1).
        /// </summary>
        private void SetCooldownBadge(int slot, int turns)
        {
            if (slot < 0 || slot >= abilityButtons.Count || abilityButtons[slot] == null) return;

            Transform host = abilityIcons.Count > slot && abilityIcons[slot] != null ? abilityIcons[slot].transform : abilityButtons[slot].transform;
            Transform badge = host.Find(CooldownBadgeName);

            if (turns <= 0)
            {
                if (badge != null) badge.gameObject.SetActive(false);
                return;
            }

            if (badge == null)
            {
                GameObject badgeObj = new GameObject(CooldownBadgeName, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
                badgeObj.transform.SetParent(host, false);
                RectTransform rect = (RectTransform)badgeObj.transform;
                rect.anchorMin = Vector2.zero;
                rect.anchorMax = Vector2.one;
                rect.offsetMin = Vector2.zero;
                rect.offsetMax = Vector2.zero;
                Image shade = badgeObj.GetComponent<Image>();
                shade.color = new Color(0.05f, 0.05f, 0.08f, 0.7f);
                shade.raycastTarget = false;

                GameObject textObj = new GameObject("Cooldown_Turns", typeof(RectTransform), typeof(CanvasRenderer), typeof(TextMeshProUGUI));
                textObj.transform.SetParent(badgeObj.transform, false);
                RectTransform textRect = (RectTransform)textObj.transform;
                textRect.anchorMin = Vector2.zero;
                textRect.anchorMax = Vector2.one;
                textRect.offsetMin = Vector2.zero;
                textRect.offsetMax = Vector2.zero;
                TextMeshProUGUI label = textObj.GetComponent<TextMeshProUGUI>();
                label.alignment = TextAlignmentOptions.Center;
                label.fontStyle = FontStyles.Bold;
                label.enableAutoSizing = true;
                label.fontSizeMin = 14f;
                label.fontSizeMax = 40f;
                label.color = UITheme.CoinGold;
                label.outlineWidth = 0.2f;
                label.outlineColor = new Color32(0, 0, 0, 255);
                label.raycastTarget = false;
                badge = badgeObj.transform;
            }

            badge.gameObject.SetActive(true);
            badge.SetAsLastSibling();
            TMP_Text turnsText = badge.GetComponentInChildren<TMP_Text>(true);
            if (turnsText != null)
            {
                turnsText.text = turns < CooldownStrings.Length ? CooldownStrings[turns] : turns.ToString();
            }
        }

        private bool CanMoveNow()
        {
            return activePlayer != null
                && !activePlayer.HasMovedThisTurn
                && activePlayer.MovementRange > 0
                && TurnManager.Instance != null
                && TurnManager.Instance.CurrentState == TurnState.PlayerTurn;
        }

        private void RefreshMoveButton()
        {
            if (moveButton == null) return;

            bool canMove = CanMoveNow();
            if (!canMove) moveModeActive = false;
            moveButton.interactable = canMove;

            int range = activePlayer != null ? activePlayer.MovementRange : 0;
            int left = activePlayer != null && !activePlayer.HasMovedThisTurn ? range : 0;
            if (moveLabel != null)
            {
                moveLabel.text = moveModeActive ? "Cancel" : "Move";
                moveLabel.color = canMove || moveModeActive ? UITheme.CreamText : SpentGrey;
            }
            if (moveCount != null && (left != moveCountShownLeft || range != moveCountShownRange))
            {
                moveCountShownLeft = left;
                moveCountShownRange = range;
                moveCount.text = left + "<color=#9A8F78>/" + range + "</color>";
            }
            LayoutMoveTicks(range);
            if (moveFill != null)
            {
                float ratio = range > 0 ? Mathf.Clamp01((float)left / range) : 0f;
                moveFill.anchorMax = new Vector2(ratio, 1f);
                moveFill.gameObject.SetActive(ratio > 0f);
                Image fillImage = moveFill.GetComponent<Image>();
                if (fillImage != null) fillImage.color = canMove || moveModeActive ? UITheme.GoldAccent : SpentGrey;
            }

            // Lit while move mode is on, so the hero can see the next tile click moves them
            if (moveBack != null)
            {
                moveBack.color = moveModeActive ? new Color(0.55f, 0.42f, 0.12f, 0.85f) : new Color(0f, 0f, 0f, 0.45f);
            }
        }

        /// <summary>One dark notch between every two tiles of reach, so "4 tiles" reads as four cells.</summary>
        private void LayoutMoveTicks(int range)
        {
            if (moveTrack == null || range == moveTicksShown) return;
            moveTicksShown = range;
            int needed = Mathf.Clamp(range - 1, 0, 12);
            for (int i = 0; i < Mathf.Max(needed, moveTicks.Count); i++)
            {
                if (i >= moveTicks.Count)
                {
                    Image tick = EnsureImage(moveTrack, "Move_Tick_" + i, null, new Color(0.05f, 0.04f, 0.03f, 0.95f));
                    tick.raycastTarget = false;
                    moveTicks.Add(tick);
                }
                Image t = moveTicks[i];
                bool on = i < needed;
                t.gameObject.SetActive(on);
                if (!on) continue;
                RectTransform r = t.rectTransform;
                float at = (i + 1f) / range;
                r.anchorMin = new Vector2(at, 0f);
                r.anchorMax = new Vector2(at, 1f);
                r.pivot = new Vector2(0.5f, 0.5f);
                r.anchoredPosition = Vector2.zero;
                r.sizeDelta = new Vector2(3f, 0f);
                t.transform.SetAsLastSibling();
            }
        }

        private void RefreshEconomyRow(bool heroTurn)
        {
            if (activePlayer == null) return;
            bool[] free =
            {
                heroTurn && !activePlayer.HasActedThisTurn,
                heroTurn && !activePlayer.HasUsedBonusActionThisTurn,
                !activePlayer.HasUsedReactionThisRound && activePlayer.ReactionWeapon != null
            };
            Color[] lit = { ActionGreen, BonusOrange, ReactionViolet };
            for (int i = 0; i < 3; i++)
            {
                if (economyIcons[i] != null) economyIcons[i].color = free[i] ? lit[i] : SpentGrey;
                if (economyLabels[i] != null) economyLabels[i].color = free[i] ? UITheme.CreamText : SpentGrey;
            }
        }

        private void RefreshPotionSlot(bool heroTurn)
        {
            if (potionSlot == null) return;
            int count = CountHealingPotions();
            if (potionCount != null) potionCount.text = count < CooldownStrings.Length ? CooldownStrings[count] : count.ToString();
            bool usable = count > 0 && heroTurn && activePlayer != null && !activePlayer.HasUsedBonusActionThisTurn;
            potionSlot.interactable = usable;
            if (potionIcon != null) potionIcon.color = usable ? Color.white : DimIconColor;
        }

        private void SetNewBadge(Transform slot, bool show)
        {
            Transform badge = slot.Find("Slot_New");
            if (!show)
            {
                if (badge != null && badge.gameObject.activeSelf) badge.gameObject.SetActive(false);
                return;
            }
            if (badge == null)
            {
                Image back = EnsureImage(slot, "Slot_New", HudShapes.RoundedSquare, UITheme.GoldAccent);
                back.type = Image.Type.Sliced;
                RectTransform rect = back.rectTransform;
                rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 1f);
                rect.pivot = new Vector2(0.5f, 0.5f);
                rect.anchoredPosition = new Vector2(0f, 2f);
                rect.sizeDelta = new Vector2(46f, 18f);
                TMP_Text label = NewText("Label", back.transform);
                Stretch(label.rectTransform, 0f);
                label.text = "NEW";
                label.fontSize = 12f;
                label.fontStyle = FontStyles.Bold;
                label.color = new Color(0.16f, 0.10f, 0.03f, 1f);
                label.alignment = TextAlignmentOptions.Center;
                label.raycastTarget = false;
                badge = back.transform;
            }
            if (!badge.gameObject.activeSelf) badge.gameObject.SetActive(true);
            badge.SetAsLastSibling();
        }

        #endregion

        #region UI Event Callbacks

        /// <summary>
        /// Move button: turns move mode on (tiles in reach light up and a click moves the hero there)
        /// or off again. Picking an ability, moving, or ending the turn also turns it off.
        /// </summary>
        public void ToggleMoveMode()
        {
            LocatePlayer();
            if (!moveModeActive && !CanMoveNow()) return;

            moveModeActive = !moveModeActive;
            if (moveModeActive)
            {
                selectedAbilitySlot = -1;
                LogCombatMessage("Move: click a highlighted tile.");
            }

            RefreshAbilityBar();
            UpdateMovementHighlights();
        }

        /// <summary>
        /// The hero used their action without the ability bar (drinking a potion): drop any half-picked
        /// ability and grey out the ability cards. Movement is left as it was.
        /// </summary>
        public void OnHeroActionSpentOutsideBar()
        {
            selectedAbilitySlot = -1;
            RefreshAbilityBar();
            UpdateMovementHighlights();
        }

        private void OnAbilitySlotClicked(int slotIndex)
        {
            LocatePlayer();
            if (activePlayer == null || activePlayer.IsAbilityCostSpent(slotIndex) || activePlayer.IsWalking) return;

            int cooldown = activePlayer.GetCooldownRemaining(slotIndex);
            if (cooldown > 0)
            {
                AbilitySO cooling = activePlayer.GetAbility(slotIndex);
                LogCombatMessage($"{(cooling != null ? cooling.AbilityName : "That ability")} is recharging ({cooldown} turn{(cooldown > 1 ? "s" : "")}).");
                return;
            }

            activePlayer.EnsureTilePosition();
            moveModeActive = false;
            if (slotIndex == MaxAbilitySlots - 1 && !StoryFlags.Has(NewFifthAbilityFlag)) StoryFlags.Set(NewFifthAbilityFlag);

            // Clicking the same slot toggles it off
            if (selectedAbilitySlot == slotIndex)
            {
                selectedAbilitySlot = -1;
                UpdateMovementHighlights();
                RefreshAbilityBar();
                return;
            }

            AbilitySO ability = activePlayer.GetAbility(slotIndex);
            if (ability == null) return;

            // If it's a Self ability, execute immediately in-place without needing tile click
            if (ability.TargetType == AbilityTargetType.Self)
            {
                activePlayer.UseAbility(slotIndex, activePlayer.GridPosition, AbilityExecutor.Instance);
                selectedAbilitySlot = -1;
                RefreshAbilityBar();
                UpdateMovementHighlights();
                return;
            }

            selectedAbilitySlot = slotIndex;
            LogCombatMessage($"Selected: {ability.AbilityName}. Target an enemy or grid cell.");

            // Highlight targetable area
            HighlightAbilityTargets(ability);
        }

        private void HighlightAbilityTargets(AbilitySO ability)
        {
            GridManager grid = GridManager.Instance;
            if (grid == null || activePlayer == null) return;

            activePlayer.EnsureTilePosition();
            grid.ClearAllHighlights();

            // Teleports: show only the empty tiles the hero can land on
            if (ability.TargetsEmptyTile)
            {
                List<GridTile> landingTiles = grid.GetTilesInRadius(activePlayer.GridPosition, ability.Range);
                for (int i = landingTiles.Count - 1; i >= 0; i--)
                {
                    GridTile t = landingTiles[i];
                    if (!t.IsWalkable || t.IsOccupied || t == activePlayer.CurrentTile) landingTiles.RemoveAt(i);
                }
                grid.HighlightTiles(landingTiles, TileHighlightType.Reachable);
                return;
            }

            // Heals and buffs: show the friendly heroes (and the caster) in range
            if (ability.TargetsAllies)
            {
                List<GridTile> inRange = grid.GetTilesInRadius(activePlayer.GridPosition, ability.Range);
                grid.HighlightTiles(inRange, TileHighlightType.TargetArea);
                foreach (GridTile t in inRange)
                {
                    if (AbilityExecutor.FindAllyUnit(activePlayer, t.GridPosition, grid) != null) t.ApplyHighlight(TileHighlightType.Reachable);
                }
                activePlayer.CurrentTile?.ApplyHighlight(TileHighlightType.Reachable);
                return;
            }

            // 1. Direct attack range
            List<GridTile> targetableTiles = grid.GetTilesInRadius(activePlayer.GridPosition, ability.Range);
            grid.HighlightTiles(targetableTiles, TileHighlightType.TargetArea);

            // Highlight enemies directly in attack range in Red
            foreach (var tile in targetableTiles)
            {
                if (IsEnemyOnTile(tile))
                {
                    tile.ApplyHighlight(TileHighlightType.EnemyTarget);
                }
            }

            // 2. If movement is available, also highlight enemies reachable with move + ability
            if (!activePlayer.HasMovedThisTurn && activePlayer.MovementRange > 0)
            {
                int maxReach = activePlayer.MovementRange + ability.Range;
                List<GridTile> reachTiles = grid.GetTilesInRadius(activePlayer.GridPosition, maxReach);
                foreach (var tile in reachTiles)
                {
                    if (IsEnemyOnTile(tile) && !targetableTiles.Contains(tile))
                    {
                        tile.ApplyHighlight(TileHighlightType.EnemyTarget);
                    }
                }
            }
        }

        /// <summary>
        /// GridTile.OnMouseDown fires from physics raycasts, which UI does not block, so a click on the
        /// action bar tray used to land on the tile underneath it. Drop those clicks here.
        /// </summary>
        private void HandleTileMouseDown(GridTile tile)
        {
            if (IsPointerOverUI()) return;
            HandleTileClicked(tile);
        }

        private void HandleTileClicked(GridTile tile)
        {
            if (tile == null) return;

            // Clicking an enemy lights up its stat card; clicking anywhere else clears that
            EnemyFocus.Selected = GetEnemyOnTile(tile);

            if (TurnManager.Instance == null || TurnManager.Instance.CurrentState != TurnState.PlayerTurn) return;
            if (Time.frameCount == lastClickFrame && lastClickTile == tile) return;
            lastClickFrame = Time.frameCount;
            lastClickTile = tile;

            LocatePlayer();
            if (activePlayer == null) return;

            // Ignore clicks until the hero has finished walking to their tile
            if (activePlayer.IsWalking) return;
            activePlayer.EnsureTilePosition();

            // Find if there is an occupying unit, with fallback across active combatants
            CombatUnit occupyingUnit = tile.OccupyingUnit;
            if (occupyingUnit == null && TurnManager.Instance != null)
            {
                foreach (var unit in TurnManager.Instance.ActiveUnits)
                {
                    if (unit != null && unit.IsAlive && unit is EnemyUnit && unit.GridPosition == tile.GridPosition)
                    {
                        occupyingUnit = unit;
                        unit.EnsureTilePosition(); // unit re-registers its own tile
                        break;
                    }
                }
            }
            bool isEnemy = occupyingUnit != null && occupyingUnit is EnemyUnit;

            // An explosive barrel: hit it with the selected ability, or the main attack (B6)
            int barrelSlot = selectedAbilitySlot >= 0 ? selectedAbilitySlot : 0;
            if (tile.Barrel != null && !activePlayer.IsAbilityCostSpent(barrelSlot))
            {
                int slot = barrelSlot;
                if (activePlayer.AttackBarrel(slot, tile.Barrel))
                {
                    LogCombatMessage($"{activePlayer.UnitName} sets off the explosive barrel!");
                    selectedAbilitySlot = -1;
                    RefreshAbilityBar();
                    UpdateMovementHighlights();
                }
                else
                {
                    LogCombatMessage("The barrel is out of reach of that ability.");
                }
                return;
            }

            // 1. If an ability is actively selected, execute it or move into range to execute
            if (selectedAbilitySlot >= 0)
            {
                ExecuteAbilityOrMoveIntoRange(selectedAbilitySlot, tile);
                return;
            }

            // 2. If no ability is selected, but the player clicked directly on an enemy:
            // Automatically attack with Primary Ability (Slot 0, e.g. Sword Slash / basic attack)
            if (isEnemy)
            {
                if (!activePlayer.HasActedThisTurn && activePlayer.CanUseAbility(0))
                {
                    ExecuteAbilityOrMoveIntoRange(0, tile);
                }
                else if (activePlayer.HasActedThisTurn)
                {
                    LogCombatMessage($"{activePlayer.UnitName} has already used their action this turn.");
                }
                return;
            }

            // 3. Empty tile: the hero only moves while move mode is on (Move button), never by a stray click
            if (!moveModeActive) return;

            if (!activePlayer.HasMovedThisTurn && tile.IsWalkable && !tile.IsOccupied && GridManager.Instance != null)
            {
                var reachable = GridManager.Instance.GetReachableTiles(activePlayer.GridPosition, activePlayer.MovementRange);
                if (reachable.Contains(tile))
                {
                    activePlayer.WalkToTile(tile);
                    activePlayer.HasMovedThisTurn = true;
                    moveModeActive = false;
                    RefreshAbilityBar();
                    UpdateMovementHighlights();
                    LogCombatMessage($"{activePlayer.UnitName} moved to tile ({tile.GridPosition.x}, {tile.GridPosition.y}).");
                }
                else
                {
                    LogCombatMessage("Destination is out of movement range.");
                }
            }
        }

        private void ExecuteAbilityOrMoveIntoRange(int slotIndex, GridTile targetTile)
        {
            if (activePlayer == null || targetTile == null) return;

            if (activePlayer.IsAbilityCostSpent(slotIndex))
            {
                LogCombatMessage(activePlayer.GetAbilityCost(slotIndex) == ActionCost.BonusAction
                    ? $"{activePlayer.UnitName} has already used their bonus action this turn."
                    : $"{activePlayer.UnitName} has already used their action this turn.");
                return;
            }

            AbilitySO ability = activePlayer.GetAbility(slotIndex);
            if (ability == null) return;

            if (activePlayer.GetCooldownRemaining(slotIndex) > 0)
            {
                LogCombatMessage($"{ability.AbilityName} is recharging.");
                return;
            }

            GridManager grid = GridManager.Instance;
            if (grid == null) return;

            activePlayer.EnsureTilePosition();
            Vector2Int casterPos = activePlayer.GridPosition;
            Vector2Int targetPos = targetTile.GridPosition;

            // Self-targeted abilities execute immediately in place without moving
            if (ability.TargetType == AbilityTargetType.Self)
            {
                bool selfSuccess = activePlayer.UseAbility(slotIndex, casterPos, AbilityExecutor.Instance);
                if (selfSuccess)
                {
                    selectedAbilitySlot = -1;
                    RefreshAbilityBar();
                    UpdateMovementHighlights();
                }
                return;
            }

            // Check if there is an occupying unit on this tile (fallback across active units)
            CombatUnit targetOccupant = targetTile.OccupyingUnit;
            if (targetOccupant == null && TurnManager.Instance != null)
            {
                foreach (var unit in TurnManager.Instance.ActiveUnits)
                {
                    if (unit != null && unit.IsAlive && unit.GridPosition == targetPos)
                    {
                        targetOccupant = unit;
                        unit.EnsureTilePosition(); // unit re-registers its own tile
                        break;
                    }
                }
            }

            bool isOccupiedUnit = targetOccupant != null;

            // Blink / Shadow Step land on an empty tile within range; they never walk into range first
            if (ability.TargetsEmptyTile)
            {
                if (isOccupiedUnit || !targetTile.IsWalkable || targetTile.IsOccupied)
                {
                    LogCombatMessage($"{ability.AbilityName} needs an empty tile to land on.");
                    return;
                }

                int teleportDist = grid.GetDistance(casterPos, targetPos);
                if (teleportDist > ability.Range)
                {
                    LogCombatMessage($"Too far for {ability.AbilityName}! (Distance: {teleportDist}, Range: {ability.Range})");
                    return;
                }

                if (activePlayer.UseAbility(slotIndex, targetPos, AbilityExecutor.Instance))
                {
                    LogCombatMessage($"{activePlayer.UnitName} used {ability.AbilityName}!");
                    selectedAbilitySlot = -1;
                    RefreshAbilityBar();
                    UpdateMovementHighlights();
                }
                return;
            }

            // Heals and buffs land only on a friendly hero (or the caster) already in range
            if (ability.TargetsAllies)
            {
                if (AbilityExecutor.FindAllyUnit(activePlayer, targetPos, grid) == null)
                {
                    LogCombatMessage($"{ability.AbilityName} needs a friendly hero as its target.");
                    return;
                }
                if (grid.GetDistance(casterPos, targetPos) > ability.Range)
                {
                    LogCombatMessage($"Too far for {ability.AbilityName}! (Range: {ability.Range})");
                    return;
                }
                if (activePlayer.UseAbility(slotIndex, targetPos, AbilityExecutor.Instance))
                {
                    selectedAbilitySlot = -1;
                    RefreshAbilityBar();
                    UpdateMovementHighlights();
                }
                return;
            }

            // A SingleTarget ability clicked on an empty tile does nothing: moving is the Move button's job
            if (ability.TargetType == AbilityTargetType.SingleTarget && !isOccupiedUnit)
            {
                LogCombatMessage($"{ability.AbilityName} requires a target enemy unit.");
                return;
            }

            int currentDist = grid.GetDistance(casterPos, targetPos);

            // Case A: Target is ALREADY within ability range! Attack immediately without moving!
            if (currentDist <= ability.Range)
            {
                bool success = activePlayer.UseAbility(slotIndex, targetPos, AbilityExecutor.Instance);
                if (success)
                {
                    selectedAbilitySlot = -1;
                    RefreshAbilityBar();
                    UpdateMovementHighlights();
                }
                return;
            }

            // Case B: Target is OUTSIDE ability range. Automatically move into range if movement is available!
            if (!activePlayer.HasMovedThisTurn && activePlayer.MovementRange > 0)
            {
                GridTile bestTile = grid.FindBestReachableTileToTarget(casterPos, activePlayer.MovementRange, targetPos, ability.Range);
                if (bestTile != null && bestTile != activePlayer.CurrentTile)
                {
                    PlayerUnit walker = activePlayer;
                    walker.WalkToTile(bestTile);
                    walker.HasMovedThisTurn = true;
                    LogCombatMessage($"{walker.UnitName} moved to ({bestTile.GridPosition.x}, {bestTile.GridPosition.y}) to use {ability.AbilityName}.");
                    selectedAbilitySlot = -1;
                    RefreshAbilityBar();
                    UpdateMovementHighlights();

                    // Use the ability from the new position once the hero gets there
                    walker.WhenWalkFinished(() =>
                    {
                        if (walker == null || !walker.IsAlive) return;
                        if (TurnManager.Instance != null && TurnManager.Instance.CurrentState != TurnState.PlayerTurn) return;

                        walker.UseAbility(slotIndex, targetPos, AbilityExecutor.Instance);
                        RefreshAbilityBar();
                        UpdateMovementHighlights();
                    });
                    return;
                }
                else
                {
                    // Out of reach even after a full move: don't spend the move without attacking.
                    // Walking closer is done with the Move button.
                    LogCombatMessage($"Target is out of reach! (Distance: {currentDist}, Movement: {activePlayer.MovementRange}, Range: {ability.Range})");
                }
            }
            else
            {
                LogCombatMessage($"Target is out of range! (Distance: {currentDist}, Range: {ability.Range})");
            }
        }

        private void UpdateMovementHighlights()
        {
            if (activePlayer == null || GridManager.Instance == null) return;

            GridManager.Instance.ClearAllHighlights();

            // No ability selected and it's the player's turn:
            if (selectedAbilitySlot < 0 && TurnManager.Instance?.CurrentState == TurnState.PlayerTurn)
            {
                // Blue move tiles only while move mode is on
                if (moveModeActive && !activePlayer.HasMovedThisTurn)
                {
                    var reachable = GridManager.Instance.GetReachableTiles(activePlayer.GridPosition, activePlayer.MovementRange);
                    GridManager.Instance.HighlightTiles(reachable, TileHighlightType.Reachable);
                }

                // Highlight any enemies currently within direct primary attack range with EnemyTarget (Red)
                AbilitySO primaryAbility = activePlayer.GetAbility(0);
                int attackRange = primaryAbility != null ? primaryAbility.Range : 1;
                List<GridTile> inRangeTiles = GridManager.Instance.GetTilesInRadius(activePlayer.GridPosition, attackRange);
                foreach (var tile in inRangeTiles)
                {
                    if (IsEnemyOnTile(tile))
                    {
                        tile.ApplyHighlight(TileHighlightType.EnemyTarget);
                    }
                }
            }
        }

        private const string EndTurnGlowName = "EndTurn_Glow";
        private Image endTurnGlow;
        private bool endTurnPulsing;

        /// <summary>
        /// True on the hero's turn once both the move and the action are spent (or the hero cannot move at
        /// all): End Turn is the only thing left to press, so it pulses.
        /// </summary>
        public bool ShouldHighlightEndTurn()
        {
            if (activePlayer == null || !activePlayer.IsAlive || activePlayer.IsWalking) return false;
            if (GameManager.Instance == null || GameManager.Instance.CurrentMode != GamePlayMode.Combat) return false;
            if (TurnManager.Instance == null || TurnManager.Instance.CurrentState != TurnState.PlayerTurn) return false;
            if (TurnManager.Instance.CurrentActiveUnit != null && TurnManager.Instance.CurrentActiveUnit != activePlayer) return false;

            bool moveSpent = activePlayer.HasMovedThisTurn || activePlayer.MovementRange <= 0;
            return moveSpent && activePlayer.HasActedThisTurn;
        }

        /// <summary>Gold glow behind the End Turn button (a sibling drawn just before it).</summary>
        private void EnsureEndTurnGlow()
        {
            if (endTurnButton == null || combatActionBar == null) return;

            Transform bar = endTurnButton.transform.parent;
            Transform existing = bar.Find(EndTurnGlowName);
            GameObject glowObj = existing != null
                ? existing.gameObject
                : new GameObject(EndTurnGlowName, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            glowObj.transform.SetParent(bar, false);
            // Drawn just before the button, also when this runs again with the glow already in place
            glowObj.transform.SetSiblingIndex(endTurnButton.transform.GetSiblingIndex());
            endTurnButton.transform.SetSiblingIndex(glowObj.transform.GetSiblingIndex() + 1);

            RectTransform endRect = (RectTransform)endTurnButton.transform;
            RectTransform glowRect = (RectTransform)glowObj.transform;
            glowRect.anchorMin = endRect.anchorMin;
            glowRect.anchorMax = endRect.anchorMax;
            glowRect.pivot = new Vector2(0.5f, 0.5f);
            glowRect.sizeDelta = endRect.sizeDelta + new Vector2(24f, 24f);
            glowRect.anchoredPosition = endRect.anchoredPosition + new Vector2((0.5f - endRect.pivot.x) * endRect.sizeDelta.x, (0.5f - endRect.pivot.y) * endRect.sizeDelta.y);
            glowRect.localScale = Vector3.one;

            endTurnGlow = glowObj.GetComponent<Image>();
            endTurnGlow.sprite = HudShapes.Disc; // the END button is round
            endTurnGlow.type = Image.Type.Simple;
            endTurnGlow.raycastTarget = false;
            endTurnGlow.color = new Color(1f, 0.80f, 0.30f, 0f);
            endTurnPulsing = false;
        }

        private void UpdateEndTurnPulse()
        {
            if (endTurnButton == null) return;

            bool pulse = ShouldHighlightEndTurn();
            if (!pulse && !endTurnPulsing) return;

            Transform endTr = endTurnButton.transform;
            if (!pulse)
            {
                endTurnPulsing = false;
                endTr.localScale = Vector3.one;
                if (endTurnGlow != null) endTurnGlow.color = new Color(1f, 0.80f, 0.30f, 0f);
                return;
            }

            endTurnPulsing = true;
            float wave = (Mathf.Sin(Time.unscaledTime * 5f) + 1f) * 0.5f;
            float scale = 1f + 0.06f * wave;
            endTr.localScale = new Vector3(scale, scale, 1f);
            if (endTurnGlow != null)
            {
                endTurnGlow.color = new Color(1f, 0.82f, 0.32f, 0.45f + 0.55f * wave);
                endTurnGlow.rectTransform.localScale = new Vector3(scale, scale, 1f);
            }
        }

        private void OnEndTurnClicked()
        {
            selectedAbilitySlot = -1;
            moveModeActive = false;
            GridManager.Instance?.ClearAllHighlights();
            TurnManager.Instance?.EndPlayerTurn();
        }

        #endregion

        #region Turn & State Listeners

        private void HandlePlayModeChanged(GamePlayMode mode)
        {
            if (mode == GamePlayMode.Combat)
            {
                // The bar stays up the whole fight; on enemy turns it is greyed out and END reads WAIT (A+C HUD)
                SetCombatBarVisible(TurnManager.Instance != null && TurnManager.Instance.IsCombatActive);
            }
            else
            {
                SetCombatBarVisible(false);
            }
        }

        private void HandleTurnStateChanged(TurnState newState)
        {
            bool showBar = newState != TurnState.Victory && newState != TurnState.Defeat
                && TurnManager.Instance != null && TurnManager.Instance.IsCombatActive;
            SetCombatBarVisible(showBar);

            if (turnBannerText != null)
            {
                turnBannerText.text = newState switch
                {
                    TurnState.PlayerTurn => "PLAYER TURN",
                    TurnState.EnemyTurn => "ENEMY TURN",
                    TurnState.ResolveAbilities => "RESOLVING ACTIONS...",
                    TurnState.Victory => "VICTORY!",
                    TurnState.Defeat => "DEFEAT",
                    _ => ""
                };
            }

            if (endTurnButton != null)
            {
                endTurnButton.interactable = (newState == TurnState.PlayerTurn);
            }

            RefreshAbilityBar();
            if (newState == TurnState.PlayerTurn)
            {
                LocatePlayer();
                UpdateMovementHighlights();
            }
        }

        private void HandleUnitTurnStarted(CombatUnit unit)
        {
            if (roundCounterText != null && TurnManager.Instance != null)
            {
                roundCounterText.text = $"Round {TurnManager.Instance.TurnCounter}";
            }

            if (unit != null)
            {
                LogCombatMessage($"<color=#F6D578><b>{unit.UnitName}'s turn</b></color>");
            }

            bool isPlayer = unit is PlayerUnit;
            if (unit is PlayerUnit turnHero)
            {
                activePlayer = turnHero; // party: the bar is this hero's now
                selectedAbilitySlot = -1;
            }
            moveModeActive = false; // every turn starts with move mode off
            SetCombatBarVisible(TurnManager.Instance != null && TurnManager.Instance.IsCombatActive);
            RefreshAbilityBar();
            if (isPlayer)
            {
                LocatePlayer();
                UpdateMovementHighlights();
            }
        }

        private void HandleUnitDamaged(CombatUnit unit, int damage, bool isCritical)
        {
            string critLabel = isCritical ? " <color=#FFB347>[CRITICAL HIT!]</color>" : "";
            LogCombatMessage($"{unit.UnitName} took <color=#FF7B6B>{damage} damage</color>{critLabel}. (HP: {unit.CurrentHP}/{unit.MaxHP})");
        }

        private void HandleUnitDied(CombatUnit unit)
        {
            if (unit == null || TurnManager.Instance == null || !TurnManager.Instance.IsCombatActive) return;
            LogCombatMessage($"<color=#FF7B6B><b>{unit.UnitName} falls!</b></color>");
        }

        private void HandleCombatEnded(bool isVictory)
        {
            activePlayer = null; // back to the leader once the fight is over
            SetCombatBarVisible(false);
            EnemyFocus.Clear();
            string outcome = isVictory ? "VICTORY! All foes vanquished." : "DEFEAT! Party defeated.";
            LogCombatMessage(outcome);
            RefreshAbilityBar();
        }

        private void HandleCombatVictoryScrapAwarded(int scrapAmount)
        {
            LogCombatMessage($"<color=#E0A938>[LOOT] Gained +{scrapAmount} Scrap Metal from defeated enemies!</color>");
        }

        /// <summary>
        /// Controls visibility of the combat action bar and associated turn controls.
        /// Utilizes CanvasGroup to fade in/out cleanly without deactivating the host script GameObject.
        /// </summary>
        public void SetCombatBarVisible(bool visible)
        {
            if (visible)
            {
                if (!gameObject.activeSelf)
                {
                    gameObject.SetActive(true);
                }

                if (combatActionBar != null && !combatActionBar.activeSelf)
                {
                    combatActionBar.SetActive(true);
                }

                if (canvasGroup != null)
                {
                    canvasGroup.alpha = 1f;
                    canvasGroup.interactable = true;
                    canvasGroup.blocksRaycasts = true;
                }

                transform.SetAsLastSibling();
                if (combatActionBar != null && combatActionBar != gameObject)
                {
                    combatActionBar.transform.SetAsLastSibling();
                }
            }
            else
            {
                if (canvasGroup == null)
                {
                    canvasGroup = GetComponent<CanvasGroup>();
                    if (canvasGroup == null)
                    {
                        canvasGroup = gameObject.AddComponent<CanvasGroup>();
                    }
                }

                if (canvasGroup != null)
                {
                    canvasGroup.alpha = 0f;
                    canvasGroup.interactable = false;
                    canvasGroup.blocksRaycasts = false;
                }

                if (combatActionBar != null && combatActionBar != gameObject)
                {
                    combatActionBar.SetActive(false);
                }

                selectedAbilitySlot = -1;
                moveModeActive = false;
                GridManager.Instance?.ClearAllHighlights();
            }
        }

        #endregion

        #region Combat Activity Logging

        /// <summary>
        /// Appends a new line of text to the combat log display.
        /// </summary>
        public void LogCombatMessage(string message)
        {
            if (string.IsNullOrWhiteSpace(message)) return;

            logHistory.Add(message);
            int cap = Mathf.Max(maxLogLines, MinLogLines);
            while (logHistory.Count > cap)
            {
                logHistory.RemoveAt(0);
            }

            if (combatLogText != null)
            {
                combatLogText.text = string.Join("\n", logHistory);
            }
        }

        /// <summary>Lines kept even when an older scene serialized a smaller maxLogLines.</summary>
        public const int MinLogLines = 40;

        /// <summary>The lines currently in the combat log, oldest first.</summary>
        public IReadOnlyList<string> LogHistory => logHistory;

        /// <summary>
        /// One attack roll for the combat log, e.g. "Scholar Elira rolls 14 +3 = 17 vs Skeleton Archer (AC 13): Hit".
        /// <paramref name="target"/> may be empty when the roll is not aimed at a named unit.
        /// </summary>
        public static string FormatAttackRoll(string attacker, string target, DiceResult roll)
        {
            string against = string.IsNullOrEmpty(target) ? $"AC {roll.targetDC}" : $"{target} (AC {roll.targetDC})";
            string outcome = roll.isCriticalSuccess ? "<color=#7CFC9A><b>Natural 20, critical hit!</b></color>"
                : roll.isCriticalFail ? "<color=#FF7B6B><b>Natural 1, miss!</b></color>"
                : roll.isSuccess ? "<color=#7CFC9A>Hit</color>"
                : "<color=#C0C6CF>Miss</color>";
            string sign = roll.bonus >= 0 ? "+" : "-";
            return $"{attacker} rolls {roll.rawRoll} {sign}{Mathf.Abs(roll.bonus)} = {roll.finalTotal} vs {against}: {outcome}";
        }

        /// <summary>Writes an attack roll to the combat log when the combat UI exists.</summary>
        public static void LogAttackRoll(string attacker, string target, DiceResult roll)
        {
            CombatUIController ui = instance != null ? instance : FindAnyObjectByType<CombatUIController>(FindObjectsInactive.Include);
            if (ui != null) ui.LogCombatMessage(FormatAttackRoll(attacker, target, roll));
        }

        /// <summary>
        /// Clears all entries from the combat log.
        /// </summary>
        public void ClearLog()
        {
            logHistory.Clear();
            if (combatLogText != null)
            {
                combatLogText.text = "";
            }
        }

        #endregion
    }
}
