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
            rt.offsetMin = new Vector2(-90f, -24f); // past the bar edges and down to the bottom of the screen
            rt.offsetMax = new Vector2(90f, 45f);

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
                shadeRect.offsetMin = new Vector2(70f, 14f);
                shadeRect.offsetMax = new Vector2(-80f, -34f); // ability row ends 10px short of the bar edge; keep equal margins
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

        private const string MoveButtonName = "Move_Button";
        private const float MoveButtonX = 175f;       // End Turn is 165px wide at x = 0
        private const float MoveButtonWidth = 145f;
        private const float AbilityRowStartX = 330f;  // Move button ends at 320

        /// <summary>
        /// Builds (or re-styles) the Move button between End Turn and the ability cards.
        /// Tiles only move the hero after this button is pressed, so a stray click can't waste the move.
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
            rect.anchorMin = new Vector2(0f, 0.5f);
            rect.anchorMax = new Vector2(0f, 0.5f);
            rect.pivot = new Vector2(0f, 0.5f);
            rect.anchoredPosition = new Vector2(MoveButtonX, 0f);
            rect.sizeDelta = new Vector2(MoveButtonWidth, 66f);
            rect.localScale = Vector3.one;

            Image img = moveButton.GetComponent<Image>();
            if (img != null)
            {
                if (buttonNormalSprite != null)
                {
                    img.sprite = buttonNormalSprite;
                    img.type = Image.Type.Sliced;
                    img.color = Color.white;
                }
                else
                {
                    img.color = UITheme.PanelSlate;
                }
                img.raycastTarget = true;
                moveButton.targetGraphic = img;
            }

            if (buttonHoverSprite != null && buttonPressedSprite != null)
            {
                moveButton.transition = Selectable.Transition.SpriteSwap;
                moveButton.spriteState = new SpriteState
                {
                    highlightedSprite = buttonHoverSprite,
                    pressedSprite = buttonPressedSprite,
                    selectedSprite = buttonHoverSprite,
                    disabledSprite = buttonNormalSprite
                };
            }

            TMP_Text label = moveButton.GetComponentInChildren<TMP_Text>(true);
            if (label == null)
            {
                GameObject textObj = new GameObject("Move_Text", typeof(RectTransform), typeof(TextMeshProUGUI));
                textObj.transform.SetParent(moveButton.transform, false);
                label = textObj.GetComponent<TMP_Text>();
            }
            RectTransform labelRect = label.rectTransform;
            labelRect.anchorMin = Vector2.zero;
            labelRect.anchorMax = Vector2.one;
            labelRect.pivot = new Vector2(0.5f, 0.5f);
            labelRect.offsetMin = new Vector2(8f, 0f);
            labelRect.offsetMax = new Vector2(-8f, 0f);
            labelRect.localScale = Vector3.one;

            label.text = "Move";
            label.fontSize = 15.5f;
            label.fontStyle = FontStyles.Bold;
            label.color = UITheme.GoldAccent;
            label.alignment = TextAlignmentOptions.Center;
            label.enableAutoSizing = false;
            label.margin = Vector4.zero;
            label.raycastTarget = false;
        }

        public void EnsureStyledHierarchy()
        {
            LoadThemeSpritesIfMissing();
            AutoLocateComponents();

            if (combatActionBar == null) combatActionBar = gameObject;

            // 1. Root Combat Action Bar
            RectTransform barRect = combatActionBar.GetComponent<RectTransform>();
            if (barRect != null)
            {
                barRect.anchorMin = new Vector2(0.5f, 0f);
                barRect.anchorMax = new Vector2(0.5f, 0f);
                barRect.pivot = new Vector2(0.5f, 0f);
                barRect.anchoredPosition = new Vector2(0f, 20f);
                barRect.sizeDelta = new Vector2(1210f, 76f); // End Turn + Move + 4 ability cards
                barRect.localScale = Vector3.one;
            }

            EnsureClickShield();

            // 2. Style End Turn Button
            if (endTurnButton != null)
            {
                endTurnButton.transform.SetParent(combatActionBar.transform, false);
                RectTransform endRect = endTurnButton.GetComponent<RectTransform>();
                endRect.anchorMin = new Vector2(0f, 0.5f);
                endRect.anchorMax = new Vector2(0f, 0.5f);
                endRect.pivot = new Vector2(0f, 0.5f);
                endRect.anchoredPosition = new Vector2(0f, 0f);
                endRect.sizeDelta = new Vector2(165f, 66f);
                endRect.localScale = Vector3.one; // Explicitly remove the 2x2x2 distortion!

                Image endImg = endTurnButton.GetComponent<Image>();
                if (endImg != null && buttonNormalSprite != null)
                {
                    endImg.sprite = buttonNormalSprite;
                    endImg.type = Image.Type.Sliced;
                    endImg.color = Color.white; // Explicitly remove lime-yellow color!
                }

                if (buttonHoverSprite != null && buttonPressedSprite != null)
                {
                    endTurnButton.transition = Selectable.Transition.SpriteSwap;
                    SpriteState ss = new SpriteState
                    {
                        highlightedSprite = buttonHoverSprite,
                        pressedSprite = buttonPressedSprite,
                        selectedSprite = buttonHoverSprite,
                        disabledSprite = buttonNormalSprite
                    };
                    endTurnButton.spriteState = ss;
                }

                // Add Hourglass Icon
                Transform hIconTr = endTurnButton.transform.Find("Hourglass_Icon");
                GameObject hIconObj = hIconTr != null ? hIconTr.gameObject : null;
                if (hIconObj == null)
                {
                    hIconObj = new GameObject("Hourglass_Icon", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
                    hIconObj.transform.SetParent(endTurnButton.transform, false);
                }
                RectTransform hiRect = hIconObj.GetComponent<RectTransform>();
                hiRect.anchorMin = new Vector2(0f, 0.5f);
                hiRect.anchorMax = new Vector2(0f, 0.5f);
                hiRect.pivot = new Vector2(0f, 0.5f);
                hiRect.anchoredPosition = new Vector2(14f, 0f);
                hiRect.sizeDelta = new Vector2(28f, 28f);
                hiRect.localScale = Vector3.one;

                Image hiImg = hIconObj.GetComponent<Image>();
                if (hiImg != null && hourglassIconSprite != null)
                {
                    hiImg.sprite = hourglassIconSprite;
                    hiImg.preserveAspect = true;
                    hiImg.color = Color.white;
                    hiImg.raycastTarget = false;
                }

                // Style End Turn text
                TMP_Text endText = endTurnButton.GetComponentInChildren<TMP_Text>(true);
                if (endText != null)
                {
                    RectTransform etRect = endText.GetComponent<RectTransform>();
                    etRect.anchorMin = Vector2.zero;
                    etRect.anchorMax = Vector2.one;
                    etRect.pivot = new Vector2(0.5f, 0.5f);
                    etRect.offsetMin = new Vector2(44f, 0f);
                    etRect.offsetMax = new Vector2(-8f, 0f);
                    etRect.localScale = Vector3.one;

                    endText.text = "End Turn";
                    endText.fontSize = 15.5f;
                    endText.fontStyle = FontStyles.Bold;
                    endText.color = UITheme.GoldAccent; // #F6D578
                    endText.alignment = TextAlignmentOptions.Center;
                    endText.enableAutoSizing = false;
                    endText.raycastTarget = false;
                }
            }

            // 3. Move button, right of End Turn
            EnsureMoveButton();

            // 4. Style Abilities Container
            Transform containerTr = combatActionBar.transform.Find("AblilitiesContainer")
                ?? combatActionBar.transform.Find("AbilitiesContainer")
                ?? combatActionBar.transform.Find("AbilityContainer");

            if (containerTr != null)
            {
                RectTransform contRect = containerTr.GetComponent<RectTransform>();
                contRect.anchorMin = new Vector2(0f, 0.5f);
                contRect.anchorMax = new Vector2(1f, 0.5f);
                contRect.pivot = new Vector2(0f, 0.5f);
                contRect.anchoredPosition = new Vector2(AbilityRowStartX, 0f);
                contRect.sizeDelta = new Vector2(-AbilityRowStartX, 76f);
                contRect.localScale = Vector3.one;

                HorizontalLayoutGroup hlg = containerTr.GetComponent<HorizontalLayoutGroup>();
                if (hlg == null) hlg = containerTr.gameObject.AddComponent<HorizontalLayoutGroup>();
                hlg.spacing = 10f;
                hlg.childAlignment = TextAnchor.MiddleLeft;
                hlg.childControlWidth = false;
                hlg.childControlHeight = false;
                hlg.childForceExpandWidth = false;
                hlg.childForceExpandHeight = false;
            }

            // 5. Style each of the 4 Ability Buttons
            for (int i = 0; i < abilityButtons.Count; i++)
            {
                if (abilityButtons[i] == null) continue;
                Button btn = abilityButtons[i];
                Transform btnTr = btn.transform;

                RectTransform bRect = btn.GetComponent<RectTransform>();
                bRect.sizeDelta = new Vector2(210f, 66f);
                bRect.localScale = Vector3.one;

                // Button Sprite
                Image btnImg = btn.GetComponent<Image>();
                if (btnImg != null && buttonNormalSprite != null)
                {
                    btnImg.sprite = buttonNormalSprite;
                    btnImg.type = Image.Type.Sliced;
                    btnImg.color = Color.white;
                }

                if (buttonHoverSprite != null && buttonPressedSprite != null)
                {
                    btn.transition = Selectable.Transition.SpriteSwap;
                    SpriteState ss = new SpriteState
                    {
                        highlightedSprite = buttonHoverSprite,
                        pressedSprite = buttonPressedSprite,
                        selectedSprite = buttonHoverSprite,
                        disabledSprite = buttonNormalSprite
                    };
                    btn.spriteState = ss;
                }

                // Framed Ability Icon Slot
                Transform frameTr = btnTr.Find("Ability_Slot_Frame");
                GameObject frameObj = frameTr != null ? frameTr.gameObject : null;
                if (frameObj == null)
                {
                    frameObj = new GameObject("Ability_Slot_Frame", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
                    frameObj.transform.SetParent(btnTr, false);
                }
                RectTransform fRect = frameObj.GetComponent<RectTransform>();
                fRect.anchorMin = new Vector2(0f, 0.5f);
                fRect.anchorMax = new Vector2(0f, 0.5f);
                fRect.pivot = new Vector2(0f, 0.5f);
                fRect.anchoredPosition = new Vector2(8f, 0f);
                fRect.sizeDelta = new Vector2(48f, 48f);
                fRect.localScale = Vector3.one;

                Image frameImg = frameObj.GetComponent<Image>();
                if (frameImg != null && slotFrameSprite != null)
                {
                    frameImg.sprite = slotFrameSprite;
                    frameImg.type = Image.Type.Sliced;
                    frameImg.color = Color.white;
                    frameImg.raycastTarget = false;
                }

                // Child Icon Image inside Frame
                Transform iconTr = frameObj.transform.Find("Ability_Icon");
                GameObject iconObj = iconTr != null ? iconTr.gameObject : null;
                if (iconObj == null)
                {
                    iconObj = new GameObject("Ability_Icon", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
                    iconObj.transform.SetParent(frameObj.transform, false);
                }
                RectTransform iRect = iconObj.GetComponent<RectTransform>();
                iRect.anchorMin = Vector2.zero;
                iRect.anchorMax = Vector2.one;
                iRect.pivot = new Vector2(0.5f, 0.5f);
                iRect.anchoredPosition = Vector2.zero;
                iRect.sizeDelta = new Vector2(-10f, -10f);
                iRect.localScale = Vector3.one;

                Image iconImg = iconObj.GetComponent<Image>();
                if (iconImg != null)
                {
                    iconImg.preserveAspect = true;
                    iconImg.color = Color.white;
                    iconImg.raycastTarget = false;
                    if (abilityIcons.Count > i)
                    {
                        abilityIcons[i] = iconImg;
                    }
                    else
                    {
                        abilityIcons.Add(iconImg);
                    }
                }

                // Text Container Area (Right side)
                Transform textAreaTr = btnTr.Find("Ability_Text_Area");
                GameObject textAreaObj = textAreaTr != null ? textAreaTr.gameObject : null;
                if (textAreaObj == null)
                {
                    textAreaObj = new GameObject("Ability_Text_Area", typeof(RectTransform));
                    textAreaObj.transform.SetParent(btnTr, false);
                }
                RectTransform taRect = textAreaObj.GetComponent<RectTransform>();
                taRect.anchorMin = new Vector2(0f, 0f);
                taRect.anchorMax = new Vector2(1f, 1f);
                taRect.pivot = new Vector2(0f, 0.5f);
                taRect.offsetMin = new Vector2(62f, 4f);
                taRect.offsetMax = new Vector2(-6f, -4f);
                taRect.localScale = Vector3.one;

                // Move original text child if it was directly under button
                Transform oldText = btnTr.Find("Text (TMP)");
                if (oldText != null && oldText.parent != textAreaObj.transform)
                {
                    oldText.SetParent(textAreaObj.transform, false);
                    oldText.name = "Ability_Name_Text";
                }

                // Ability Name Text
                Transform nameTr = textAreaObj.transform.Find("Ability_Name_Text");
                GameObject nameObj = nameTr != null ? nameTr.gameObject : null;
                if (nameObj == null)
                {
                    nameObj = new GameObject("Ability_Name_Text", typeof(RectTransform), typeof(TextMeshProUGUI));
                    nameObj.transform.SetParent(textAreaObj.transform, false);
                }
                RectTransform nameRect = nameObj.GetComponent<RectTransform>();
                nameRect.anchorMin = new Vector2(0f, 0.5f);
                nameRect.anchorMax = new Vector2(1f, 1f);
                nameRect.pivot = new Vector2(0f, 0.5f);
                nameRect.offsetMin = Vector2.zero;
                nameRect.offsetMax = Vector2.zero;
                nameRect.localScale = Vector3.one;

                TMP_Text nameTxt = nameObj.GetComponent<TMP_Text>();
                if (nameTxt != null)
                {
                    nameTxt.fontSize = 14f;
                    nameTxt.fontStyle = FontStyles.Bold;
                    nameTxt.color = UITheme.GoldAccent; // #F6D578
                    nameTxt.alignment = TextAlignmentOptions.MidlineLeft;
                    nameTxt.enableAutoSizing = false;
                    nameTxt.raycastTarget = false;
                    if (abilityNames.Count > i)
                    {
                        abilityNames[i] = nameTxt;
                    }
                    else
                    {
                        abilityNames.Add(nameTxt);
                    }
                }

                // Ability Range / Type Text
                Transform rangeTr = textAreaObj.transform.Find("Ability_Range_Text");
                GameObject rangeObj = rangeTr != null ? rangeTr.gameObject : null;
                if (rangeObj == null)
                {
                    rangeObj = new GameObject("Ability_Range_Text", typeof(RectTransform), typeof(TextMeshProUGUI));
                    rangeObj.transform.SetParent(textAreaObj.transform, false);
                }
                RectTransform rangeRect = rangeObj.GetComponent<RectTransform>();
                rangeRect.anchorMin = new Vector2(0f, 0f);
                rangeRect.anchorMax = new Vector2(1f, 0.5f);
                rangeRect.pivot = new Vector2(0f, 0.5f);
                rangeRect.offsetMin = Vector2.zero;
                rangeRect.offsetMax = Vector2.zero;
                rangeRect.localScale = Vector3.one;

                TMP_Text rangeTxt = rangeObj.GetComponent<TMP_Text>();
                if (rangeTxt != null)
                {
                    rangeTxt.fontSize = 11.5f;
                    rangeTxt.color = new Color(0.65f, 0.72f, 0.82f, 1f); // #A4B7D1
                    rangeTxt.alignment = TextAlignmentOptions.MidlineLeft;
                    rangeTxt.enableAutoSizing = false;
                    rangeTxt.raycastTarget = false;
                    if (abilityRanges.Count > i)
                    {
                        abilityRanges[i] = rangeTxt;
                    }
                    else
                    {
                        abilityRanges.Add(rangeTxt);
                    }
                }

                // Destroy legacy ghost text children (1ButtonText, 2ButtonText, Text, etc.)
                for (int c = btnTr.childCount - 1; c >= 0; c--)
                {
                    Transform child = btnTr.GetChild(c);
                    string childName = child.name;
                    if (childName != "Ability_Slot_Frame" && childName != "Ability_Text_Area" && childName != "Hourglass_Icon")
                    {
                        if (childName.Contains("ButtonText") || childName.Contains("Text (") || childName == "Text" || child.GetComponent<TMP_Text>() != null || child.GetComponent<UnityEngine.UI.Text>() != null)
                        {
                            if (Application.isPlaying)
                                Destroy(child.gameObject);
                            else
                                DestroyImmediate(child.gameObject);
                        }
                    }
                }
            }

            AbilityTooltipUI.SetThemeSprites(panelDarkSprite, slotFrameSprite, dividerGoldSprite, defaultAbilityIconSprite);

            // 6. Combat log history on the right edge, parented to the canvas so it stays up on enemy turns
            Canvas canvas = GetComponentInParent<Canvas>(true);
            RectTransform canvasRect = canvas != null ? canvas.rootCanvas.transform as RectTransform : null;
            CombatLogPanel logPanel = CombatLogPanel.Ensure(canvasRect, panelDarkSprite, dividerGoldSprite);
            if (logPanel != null && logPanel.LogText != null)
            {
                combatLogText = logPanel.LogText;
                combatLogText.text = string.Join("\n", logHistory);
            }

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

            if (endTurnButton != null)
            {
                TMP_Text endText = endTurnButton.GetComponentInChildren<TMP_Text>(true);
                if (endText != null)
                {
                    endText.margin = Vector4.zero;
                    endText.enableAutoSizing = true;
                    endText.fontSizeMin = 12f;
                    endText.fontSizeMax = 24f;
                    endText.raycastTarget = false;
                }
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

            HandleCombatTileRaycast();
        }

        #region Hit Chance Preview (Vili, 2026-10-06)

        private TMP_Text hitChanceText;
        private EnemyUnit hitChanceTarget;
        private int hitChanceSlot = -2;
        private int hitChanceSignature;

        /// <summary>The label over the hovered enemy that tells the roll needed and the chance.</summary>
        public TMP_Text HitChanceText => hitChanceText;

        /// <summary>
        /// While the hero aims at an enemy, a label over it shows what the selected ability (or the main attack)
        /// needs on the d20 and the chance, or the enemy's saving throw against it.
        /// </summary>
        private void UpdateHitChancePreview(EnemyUnit enemy)
        {
            if (enemy == null || activePlayer == null || !enemy.IsAlive)
            {
                if (hitChanceText != null && hitChanceText.gameObject.activeSelf) hitChanceText.gameObject.SetActive(false);
                hitChanceTarget = null;
                return;
            }

            int slot = selectedAbilitySlot >= 0 ? selectedAbilitySlot : 0;
            AbilitySO ability = activePlayer.GetAbility(slot);
            if (ability == null || ability.TargetType == AbilityTargetType.Self || ability.TargetsEmptyTile)
            {
                UpdateHitChancePreview(null);
                return;
            }

            EnsureHitChanceLabel();
            if (hitChanceText == null) return;

            // Rebuild the text only when what it depends on changes (no per-frame strings)
            int signature = enemy.ArmorClass * 397 ^ HeroAttributes.GetAttackBonus(activePlayer) * 31
                ^ (int)CombatRules.AttackAdvantage(activePlayer, enemy) * 7 ^ activePlayer.GridPosition.GetHashCode();
            if (enemy != hitChanceTarget || slot != hitChanceSlot || signature != hitChanceSignature)
            {
                hitChanceTarget = enemy;
                hitChanceSlot = slot;
                hitChanceSignature = signature;
                hitChanceText.text = BuildHitChanceText(activePlayer, ability, enemy, GridManager.Instance);
            }
            if (!hitChanceText.gameObject.activeSelf) hitChanceText.gameObject.SetActive(true);

            Camera cam = combatCamera != null ? combatCamera : Camera.main;
            RectTransform canvasRect = hitChanceText.rectTransform.parent as RectTransform;
            if (cam == null || canvasRect == null) return;
            Canvas canvas = canvasRect.GetComponentInParent<Canvas>();
            Camera uiCam = canvas != null && canvas.renderMode != RenderMode.ScreenSpaceOverlay ? canvas.worldCamera : null;

            // Over the enemy's head, or under its feet when the head is up among the HUD cards
            Vector3 head = cam.WorldToScreenPoint(enemy.transform.position + Vector3.up * 2.7f);
            if (head.z < 0f) return;
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(canvasRect, head, uiCam, out Vector2 local)) return;
            float topLimit = canvasRect.rect.height * 0.5f - 300f;
            RectTransform labelRect = hitChanceText.rectTransform;
            if (local.y + labelRect.sizeDelta.y > topLimit)
            {
                Vector3 feet = cam.WorldToScreenPoint(enemy.transform.position - Vector3.up * 0.2f);
                if (RectTransformUtility.ScreenPointToLocalPointInRectangle(canvasRect, feet, uiCam, out Vector2 below))
                {
                    labelRect.pivot = new Vector2(0.5f, 1f);
                    hitChanceText.alignment = TextAlignmentOptions.Top;
                    labelRect.anchoredPosition = below;
                    return;
                }
            }
            labelRect.pivot = new Vector2(0.5f, 0f);
            hitChanceText.alignment = TextAlignmentOptions.Bottom;
            labelRect.anchoredPosition = local;
        }

        private void EnsureHitChanceLabel()
        {
            if (hitChanceText != null) return;
            Canvas canvas = GetComponentInParent<Canvas>(true);
            Transform root = canvas != null ? canvas.rootCanvas.transform : transform;

            GameObject obj = new GameObject("HitChance_Label", typeof(RectTransform), typeof(TextMeshProUGUI));
            obj.transform.SetParent(root, false);
            RectTransform rect = (RectTransform)obj.transform;
            rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);
            rect.pivot = new Vector2(0.5f, 0f);
            rect.sizeDelta = new Vector2(520f, 60f);

            hitChanceText = obj.GetComponent<TMP_Text>();
            hitChanceText.fontSize = 19f;
            hitChanceText.alignment = TextAlignmentOptions.Bottom;
            hitChanceText.color = UITheme.CreamText;
            hitChanceText.richText = true;
            hitChanceText.raycastTarget = false;
            hitChanceText.outlineWidth = 0.25f;
            hitChanceText.outlineColor = new Color32(0, 0, 0, 255);
            obj.SetActive(false);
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
            if (activePlayer == null)
            {
                activePlayer = FindAnyObjectByType<PlayerUnit>();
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
                    abilityButtons[i].interactable = !activePlayer.IsAbilityCostSpent(i) && cooldown <= 0 && TurnManager.Instance?.CurrentState == TurnState.PlayerTurn;

                    // Highlight selected ability button state
                    Image btnImg = abilityButtons[i].GetComponent<Image>();
                    if (btnImg != null && buttonNormalSprite != null)
                    {
                        btnImg.sprite = (selectedAbilitySlot == i && buttonHoverSprite != null) ? buttonHoverSprite : buttonNormalSprite;
                    }

                    // Attach tooltip listener for rich ability card on hover
                    var tooltip = abilityButtons[i].GetComponent<AbilityTooltipUI>() ?? abilityButtons[i].gameObject.AddComponent<AbilityTooltipUI>();
                    tooltip.SlotIndex = i;
                }
                else
                {
                    abilityButtons[i].gameObject.SetActive(false);
                }
            }

            if (endTurnButton != null)
            {
                bool isPlayerTurn = TurnManager.Instance != null && TurnManager.Instance.CurrentState == TurnState.PlayerTurn;
                endTurnButton.interactable = isPlayerTurn;
            }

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

            if (ringButton == null && moveButton != null && combatActionBar != null)
            {
                ringButton = Instantiate(moveButton, combatActionBar.transform, false);
                ringButton.name = RingButtonName;
                ringButton.onClick.RemoveAllListeners();
                ringButton.onClick.AddListener(OnRingClicked);
                RectTransform rect = ringButton.GetComponent<RectTransform>();
                rect.anchoredPosition = new Vector2(MoveButtonX, 84f);
                rect.sizeDelta = new Vector2(MoveButtonWidth + 70f, 56f);
                TMP_Text label = ringButton.GetComponentInChildren<TMP_Text>(true);
                if (label != null) label.text = "Show the Queen's Ring";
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

        private const float ActionRowY = 84f;
        private const float ActionRowStartX = 420f;   // right of the Queen's Ring button (ends at 390)
        private const float ActionButtonWidth = 128f;
        private const float ActionButtonHeight = 48f;
        private const float ActionButtonGap = 8f;
        private const float EconomyLineY = 57f;      // inside the tray, above the ability cards

        /// <summary>The basic actions and combat items on the row above the action bar.</summary>
        public enum RowAction { Dash, Dodge, Disengage, Warding, Embers, Poison, ClassFeature }

        private static readonly RowAction[] RowOrder =
        {
            RowAction.Dash, RowAction.Dodge, RowAction.Disengage, RowAction.Warding, RowAction.Embers, RowAction.Poison,
            RowAction.ClassFeature
        };

        private readonly Button[] rowButtons = new Button[7];
        private readonly TMP_Text[] rowLabels = new TMP_Text[7];
        private TMP_Text economyText;

        /// <summary>The row button for <paramref name="action"/> (null until the bar is built).</summary>
        public Button GetRowButton(RowAction action) => rowButtons[(int)action];

        /// <summary>The "Action ● Bonus ● Move ● Reaction" line.</summary>
        public TMP_Text EconomyText => economyText;

        private void EnsureActionRow()
        {
            if (moveButton == null || combatActionBar == null) return;

            for (int i = 0; i < RowOrder.Length; i++)
            {
                if (rowButtons[i] != null) continue;
                RowAction action = RowOrder[i];
                string objectName = "ActionRow_" + action;
                Transform existing = combatActionBar.transform.Find(objectName);
                Button button = existing != null ? existing.GetComponent<Button>() : Instantiate(moveButton, combatActionBar.transform, false);
                if (button == null) continue;

                button.name = objectName;
                button.onClick.RemoveAllListeners();
                button.onClick.AddListener(() => OnRowActionClicked(action));

                RectTransform rect = button.GetComponent<RectTransform>();
                rect.anchorMin = new Vector2(0f, 0.5f);
                rect.anchorMax = new Vector2(0f, 0.5f);
                rect.pivot = new Vector2(0f, 0.5f);
                rect.sizeDelta = new Vector2(ActionButtonWidth, ActionButtonHeight);

                TMP_Text label = button.GetComponentInChildren<TMP_Text>(true);
                if (label != null)
                {
                    label.fontSize = 14f;
                    label.richText = true;
                    label.lineSpacing = -8f;
                }

                // Hovering a row button explains it on the hint line above the row
                RowActionHint hint = button.GetComponent<RowActionHint>() ?? button.gameObject.AddComponent<RowActionHint>();
                hint.Owner = this;
                hint.Action = action;

                rowButtons[i] = button;
                rowLabels[i] = label;
                button.gameObject.SetActive(false);
            }

            if (rowHintText == null)
            {
                Transform existing = combatActionBar.transform.Find("Action_Row_Hint");
                GameObject hintObj = existing != null
                    ? existing.gameObject
                    : new GameObject("Action_Row_Hint", typeof(RectTransform), typeof(TextMeshProUGUI));
                hintObj.transform.SetParent(combatActionBar.transform, false);
                RectTransform hintRect = (RectTransform)hintObj.transform;
                hintRect.anchorMin = new Vector2(0f, 0.5f);
                hintRect.anchorMax = new Vector2(0f, 0.5f);
                hintRect.pivot = new Vector2(0f, 0.5f);
                hintRect.anchoredPosition = new Vector2(ActionRowStartX, ActionRowY + ActionButtonHeight * 0.5f + 16f);
                hintRect.sizeDelta = new Vector2(820f, 26f);
                rowHintText = hintObj.GetComponent<TMP_Text>();
                rowHintText.fontSize = 15f;
                rowHintText.alignment = TextAlignmentOptions.MidlineLeft;
                rowHintText.color = UITheme.CreamText;
                rowHintText.richText = true;
                rowHintText.raycastTarget = false;
                rowHintText.outlineWidth = 0.25f;
                rowHintText.outlineColor = new Color32(0, 0, 0, 255);
                rowHintText.textWrappingMode = TextWrappingModes.NoWrap;
                rowHintText.text = string.Empty;
            }

            if (economyText == null)
            {
                Transform existing = combatActionBar.transform.Find("Action_Economy");
                GameObject textObj = existing != null
                    ? existing.gameObject
                    : new GameObject("Action_Economy", typeof(RectTransform), typeof(TextMeshProUGUI));
                textObj.transform.SetParent(combatActionBar.transform, false);
                RectTransform rect = (RectTransform)textObj.transform;
                rect.anchorMin = new Vector2(0f, 0.5f);
                rect.anchorMax = new Vector2(0f, 0.5f);
                rect.pivot = new Vector2(0f, 0.5f);
                rect.anchoredPosition = new Vector2(14f, EconomyLineY);
                rect.sizeDelta = new Vector2(620f, 24f);
                economyText = textObj.GetComponent<TMP_Text>();
                economyText.fontSize = 14f;
                economyText.fontStyle = FontStyles.Bold;
                economyText.alignment = TextAlignmentOptions.MidlineLeft;
                economyText.richText = true;
                economyText.raycastTarget = false;
                economyText.textWrappingMode = TextWrappingModes.NoWrap;
            }
        }

        private TMP_Text rowHintText;

        /// <summary>The line above the action row that explains the hovered button.</summary>
        public TMP_Text RowHintText => rowHintText;

        /// <summary>Shows (or with null, clears) the explanation of a row button.</summary>
        public void ShowRowHint(RowAction? action)
        {
            if (rowHintText == null) return;
            if (action == RowAction.ClassFeature && activePlayer != null)
            {
                rowHintText.text = activePlayer.IsArcaneRecoveryReady
                    ? "<b>Arcane Recovery</b>: the ability with the longest cooldown is ready again (bonus action, once per fight)."
                    : "<b>Action Surge</b>: take one more action this turn, once per fight.";
                return;
            }
            rowHintText.text = action.HasValue ? RowActionDescription(action.Value) : string.Empty;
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
                case RowAction.ClassFeature: return "<b>Action Surge</b> (Sir Roland): take one more action this turn, once per fight. "
                    + "<b>Arcane Recovery</b> (Elisa): an ability on cooldown is ready again, once per fight.";
                default: return "<b>Poison Vial</b>: coat your blade; your next hit deals extra poison damage.";
            }
        }

        private void RefreshActionRow()
        {
            EnsureActionRow();

            TurnManager tm = TurnManager.Instance;
            bool heroTurn = activePlayer != null && tm != null && tm.IsCombatActive && tm.CurrentState == TurnState.PlayerTurn;

            float x = ActionRowStartX;
            for (int i = 0; i < RowOrder.Length; i++)
            {
                Button button = rowButtons[i];
                if (button == null) continue;

                RowAction action = RowOrder[i];
                bool show = heroTurn && IsRowActionShown(action);
                if (button.gameObject.activeSelf != show) button.gameObject.SetActive(show);
                if (!show) continue;

                ((RectTransform)button.transform).anchoredPosition = new Vector2(x, ActionRowY);
                x += ActionButtonWidth + ActionButtonGap;
                button.interactable = CanDoRowAction(action);
                if (rowLabels[i] != null) rowLabels[i].text = RowActionLabel(action);
            }

            if (economyText != null)
            {
                economyText.gameObject.SetActive(heroTurn);
                if (heroTurn) economyText.text = BuildEconomyText(activePlayer);
            }
            if (!heroTurn) ShowRowHint(null);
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
                default: return false;
            }
        }

        private string RowActionLabel(RowAction action)
        {
            bool cunning = activePlayer != null && activePlayer.GetMobilityActionCost() == ActionCost.BonusAction;
            const string ActionTag = "\n<size=11><color=#8FD18F>Action</color></size>";
            const string BonusTag = "\n<size=11><color=#7FD4FF>Bonus action</color></size>";
            switch (action)
            {
                case RowAction.Dash: return "Dash" + (cunning ? BonusTag : ActionTag);
                case RowAction.Dodge: return "Dodge" + ActionTag;
                case RowAction.Disengage: return "Disengage" + (cunning ? BonusTag : ActionTag);
                case RowAction.Warding: return "Warding (" + CombatScrolls.Count(CombatScrolls.WardingScrollId) + ")" + ActionTag;
                case RowAction.Embers: return "Embers (" + CombatScrolls.Count(CombatScrolls.EmbersScrollId) + ")" + ActionTag;
                case RowAction.ClassFeature:
                    return activePlayer != null && activePlayer.IsArcaneRecoveryReady
                        ? "Arcane Recovery" + BonusTag
                        : "Action Surge\n<size=11><color=#F6D578>Once per fight</color></size>";
                default: return "Poison (" + PoisonVialCount() + ")" + BonusTag;
            }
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

            // Re-find the icon / name / range texts of the new card
            if (cloned) AutoLocateComponents();

            float width = count > 4 ? 170f : 210f;
            for (int i = 0; i < abilityButtons.Count; i++)
            {
                if (abilityButtons[i] == null) continue;
                RectTransform rect = abilityButtons[i].GetComponent<RectTransform>();
                if (rect != null) rect.sizeDelta = new Vector2(width, rect.sizeDelta.y);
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

            TMP_Text label = moveButton.GetComponentInChildren<TMP_Text>(true);
            if (label != null)
            {
                if (moveModeActive) label.text = "Cancel Move";
                else if (activePlayer != null && activePlayer.HasMovedThisTurn) label.text = "Moved";
                else label.text = activePlayer != null ? $"Move ({activePlayer.MovementRange})" : "Move";
            }

            // Pressed-in look while move mode is on, same as a selected ability card
            Image img = moveButton.GetComponent<Image>();
            if (img != null && buttonNormalSprite != null)
            {
                img.sprite = (moveModeActive && buttonHoverSprite != null) ? buttonHoverSprite : buttonNormalSprite;
            }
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
            if (buttonHoverSprite != null)
            {
                endTurnGlow.sprite = buttonHoverSprite;
                endTurnGlow.type = Image.Type.Sliced;
            }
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
                bool isPlayerTurn = TurnManager.Instance != null && TurnManager.Instance.IsCombatActive && TurnManager.Instance.CurrentState == TurnState.PlayerTurn;
                SetCombatBarVisible(isPlayerTurn);
            }
            else
            {
                SetCombatBarVisible(false);
            }
        }

        private void HandleTurnStateChanged(TurnState newState)
        {
            bool showBar = (newState == TurnState.PlayerTurn) && (TurnManager.Instance != null && TurnManager.Instance.IsCombatActive);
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
            moveModeActive = false; // every turn starts with move mode off
            SetCombatBarVisible(isPlayer);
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
