using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using TMPro;
using CastleOfTheD20.Audio;
using CastleOfTheD20.Combat;
using CastleOfTheD20.Core;
using CastleOfTheD20.Data;
using CastleOfTheD20.Economy;

namespace CastleOfTheD20.UI
{
    /// <summary>
    /// The hero's bag (Vili, 2026-10-06): everything carried, with how many and what it does. Opens with [I] or the
    /// BAG button on the HUD (left of the MAP button), outside battle. Shows gold, scrap and the permanent weapon
    /// and armour upgrades on top, then one row per item: potions, scrolls, poison, the Rune of Fate and quest
    /// items. [I], [Esc] or the close button shuts it. Builds its own overlay canvas on first use.
    /// </summary>
    public partial class InventoryUI : MonoBehaviour
    {
        public static InventoryUI Instance { get; private set; }

        /// <summary>Whether the bag is on screen (the big window, or the side panel in a fight).</summary>
        public static bool IsOpen => Instance != null && ((Instance.modalRoot != null && Instance.modalRoot.activeSelf)
            || (Instance.combatRoot != null && Instance.combatRoot.activeSelf));

        /// <summary>Whether the fight version of the bag (the side panel with Combat Items first) is on screen.</summary>
        public static bool IsCombatBagOpen => Instance != null && Instance.combatRoot != null && Instance.combatRoot.activeSelf;

        /// <summary>Name of the HUD's bag button.</summary>
        public const string BagButtonName = "Button_Bag_Toggle";

        /// <summary>Shown when the bag is asked for in a conversation or another window.</summary>
        public const string NotNowMessage = "Close the other window to open your bag.";


        private static readonly Color RowColor = new Color(0.10f, 0.11f, 0.15f, 0.92f);
        private static readonly Color IconBackColor = new Color(0.20f, 0.17f, 0.12f, 1f);

        private GameObject modalRoot;
        private GameObject combatRoot;
        private RectTransform combatList;
        private TMP_Text combatGoldText;
        private readonly List<GameObject> combatRows = new List<GameObject>();
        private bool isBuilt;
        private int openedFrame;
        private int closedFrame = -1;

        /// <summary>Whether Esc belongs to the bag this frame (open, or just closed by this very key press).</summary>
        public static bool UsesEscape => IsOpen || (Instance != null && Instance.closedFrame == Time.frameCount);

        /// <summary>One line of the bag: what, how many, what it does.</summary>
        public struct Entry
        {
            public string Name;
            public int Count;
            public string Description;
            public Sprite Icon;
            public ItemType Type;

            /// <summary>The item's ID (magic items get a Wear / Take off button).</summary>
            public string ItemID;
        }

        #region Public API

        /// <summary>Opens or closes the bag (the [I] key and the HUD button).</summary>
        public static void Toggle()
        {
            InventoryUI ui = EnsureInstance();
            if (IsOpen) ui.Close();
            else ui.Open();
        }

        /// <summary>Creates the bag (closed) so the [I] key works; safe to call every scene.</summary>
        public static InventoryUI EnsureInstance()
        {
            if (Instance == null)
            {
                GameObject root = new GameObject("InventoryUI");
                Instance = root.AddComponent<InventoryUI>();
            }
            Instance.BuildUI();
            return Instance;
        }

        /// <summary>Opens the bag when nothing else is going on (exploration, no conversation or other window).</summary>
        public bool Open()
        {
            BuildUI();
            if (IsOpen) return true;
            if (!CanOpenNow())
            {
                LockpickMinigameUI.ShowToast(NotNowMessage);
                return false;
            }

            openedFrame = Time.frameCount;
            SFXManager.Instance?.PlaySFX(SFXClipType.ButtonClick, Vector3.zero);
            if (InFight())
            {
                // In a fight the bag is a side panel and the fight goes on behind it (Vili, 2026-10-13)
                // Shown before it is filled: a TextMeshPro outline set on a text that has not woken up yet throws
                // (the stack counts, playtest 2026-12-01)
                combatRoot.SetActive(true);
                combatRoot.transform.SetAsLastSibling();
                RefreshCombat();
                return true;
            }

            modalRoot.SetActive(true);
            Refresh();
            GameInput.SetExplorationInputEnabled(false);
            return true;
        }

        public void Close()
        {
            if (!IsOpen) return;
            closedFrame = Time.frameCount;
            if (combatRoot != null && combatRoot.activeSelf)
            {
                combatRoot.SetActive(false);
                return;
            }
            modalRoot.SetActive(false);
            GameInput.SetExplorationInputEnabled(true);
        }

        /// <summary>
        /// What the hero carries, in bag order: potions and other consumables, the Rune of Fate, upgrades, then
        /// quest items. Scrap is left out (it is shown on top).
        /// </summary>
        public static List<Entry> CollectEntries(InventoryManager inventory)
        {
            List<Entry> entries = new List<Entry>();
            if (inventory == null) return entries;

            foreach (KeyValuePair<ItemSO, int> pair in inventory.Items)
            {
                ItemSO item = pair.Key;
                if (item == null || pair.Value <= 0 || item.ItemType == ItemType.ScrapMetal) continue;
                if (item.ItemID == ShopManager.REROLL_RUNE_ID) continue; // counted below
                entries.Add(new Entry { Name = item.ItemName, Count = pair.Value, Description = item.Description, Icon = item.ItemIcon, Type = item.ItemType, ItemID = item.ItemID });
            }

            if (inventory.RerollScrollCount > 0)
            {
                ItemSO rune = inventory.FindItemByID(ShopManager.REROLL_RUNE_ID);
                entries.Add(new Entry
                {
                    Name = rune != null ? rune.ItemName : "Rune of Fate",
                    Count = inventory.RerollScrollCount,
                    Description = rune != null ? rune.Description : "When one of your d20 rolls fails, break the rune to roll again.",
                    Icon = rune != null ? rune.ItemIcon : null,
                    Type = ItemType.Consumable
                });
            }

            entries.Sort((a, b) =>
            {
                int order = Order(a.Type).CompareTo(Order(b.Type));
                return order != 0 ? order : string.CompareOrdinal(a.Name, b.Name);
            });
            return entries;
        }

        #endregion

        #region Unity Lifecycle

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
        }

        private void OnEnable()
        {
            InventoryManager.OnInventoryChanged += HandleInventoryChanged;
        }

        private void OnDisable()
        {
            InventoryManager.OnInventoryChanged -= HandleInventoryChanged;
        }

        private void OnDestroy()
        {
            if (Instance != this) return;
            if (modalRoot != null && modalRoot.activeSelf) GameInput.SetExplorationInputEnabled(true);
            Instance = null;
        }

        private void Update()
        {
            if (IsOpen)
            {
                if (Time.frameCount == openedFrame) return;
                if (GameInput.GetKeyDown(KeyCode.I) || GameInput.GetKeyDown(KeyCode.Escape)) Close();
                return;
            }

            if (GameInput.GetKeyDown(KeyCode.I)) Open();
        }

        #endregion

        #region Helpers

        private static bool CanOpenNow()
        {
            // Exploring or in a fight (Vili, 2026-10-13), never while talking or shopping
            GameManager gm = GameManager.Instance;
            if (gm != null && gm.CurrentMode != GamePlayMode.Exploration && gm.CurrentMode != GamePlayMode.Combat) return false;
            if (Dialogue.DialogueController.Instance != null && Dialogue.DialogueController.Instance.IsInDialogue) return false;
            if (StoryPanelUI.IsOpen || LockpickMinigameUI.IsOpen || TomeShelfMinigameUI.IsOpen || World.ClassQuestMinigames.AnyOpen) return false;
            if (ShopUIController.Instance != null && ShopUIController.Instance.IsShopOpen) return false;
            if (DungeonMapUIController.Instance != null && DungeonMapUIController.Instance.IsMapOpen) return false;
            if (LevelUpUIController.Instance != null && LevelUpUIController.Instance.IsModalOpen) return false;
            return true;
        }

        private static int Order(ItemType type)
        {
            switch (type)
            {
                case ItemType.Wondrous: return -1; // worn magic items first
                case ItemType.Consumable: return 0;
                case ItemType.WeaponUpgrade: return 1;
                case ItemType.ArmorUpgrade: return 2;
                case ItemType.QuestItem: return 3;
                default: return 4;
            }
        }

        private void HandleInventoryChanged()
        {
            if (IsCombatBagOpen) RefreshCombat();
            else if (IsOpen) Refresh();
        }

        private static bool InFight()
        {
            GameManager gm = GameManager.Instance;
            return gm != null && gm.CurrentMode == GamePlayMode.Combat && TurnManager.Instance != null && TurnManager.Instance.IsCombatActive;
        }

        /// <summary>Label of a magic item's toggle: what pressing it does.</summary>
        public static string WearButtonLabel(string itemId) => MagicItems.IsWorn(itemId) ? "Take off" : "Wear";

        #endregion

        #region Combat bag (A+C HUD, Vili 2026-10-13)

        /// <summary>Items that can be used in a fight, in this order.</summary>
        public static readonly string[] CombatItemIds =
        {
            ShopManager.SMALL_POTION_ID, ShopManager.GREATER_POTION_ID, ShopManager.POISON_VIAL_ID,
            CombatScrolls.WardingScrollId, CombatScrolls.EmbersScrollId, ShopManager.REROLL_RUNE_ID
        };

        /// <summary>Whether an item belongs in the Combat Items section.</summary>
        public static bool IsCombatItem(string itemId)
        {
            return System.Array.IndexOf(CombatItemIds, itemId) >= 0;
        }

        /// <summary>What using the item costs: "Bonus action", "Action" or "On a failed roll".</summary>
        public static string CombatCostLabel(string itemId)
        {
            if (itemId == ShopManager.REROLL_RUNE_ID) return "<color=#A88CF0>On a failed roll</color>";
            if (itemId == CombatScrolls.WardingScrollId || itemId == CombatScrolls.EmbersScrollId) return "<color=#8FD18F>Action</color>";
            return "<color=#F39A33>Bonus action</color>";
        }

        private void RefreshCombat()
        {
            InventoryManager inventory = InventoryManager.Instance;
            combatGoldText.text = $"<color=#FFD34D>Gold</color> {(inventory != null ? inventory.CurrentGold : 0)}    <color=#C9CED6>Scrap</color> {(inventory != null ? inventory.ScrapMetalCount : 0)}";

            for (int i = 0; i < combatRows.Count; i++)
            {
                if (combatRows[i] != null) Destroy(combatRows[i]);
            }
            combatRows.Clear();

            List<Entry> entries = CollectEntries(inventory);
            combatRows.Add(SectionHeader("COMBAT ITEMS"));
            int combatCount = 0;
            for (int k = 0; k < CombatItemIds.Length; k++)
            {
                for (int i = 0; i < entries.Count; i++)
                {
                    bool isRune = entries[i].Name == "Rune of Fate" || entries[i].ItemID == ShopManager.REROLL_RUNE_ID;
                    string id = isRune ? ShopManager.REROLL_RUNE_ID : entries[i].ItemID;
                    if (id != CombatItemIds[k]) continue;
                    combatRows.Add(BuildCombatRow(entries[i], id));
                    combatCount++;
                }
            }
            if (combatCount == 0) combatRows.Add(SectionNote("No potions, scrolls or poison. Baldur and Pip sell them."));

            combatRows.Add(SectionHeader("OTHER"));
            int otherCount = 0;
            for (int i = 0; i < entries.Count; i++)
            {
                bool isRune = entries[i].Name == "Rune of Fate";
                if (isRune || IsCombatItem(entries[i].ItemID)) continue;
                combatRows.Add(BuildCombatRow(entries[i], null));
                otherCount++;
            }
            if (otherCount == 0) combatRows.Add(SectionNote("Nothing else."));
        }

        private GameObject SectionHeader(string title)
        {
            TMP_Text text = Text("Section_" + title, combatList, title, 16f, UITheme.GoldAccent, Vector2.zero, new Vector2(400f, 30f));
            text.alignment = TextAlignmentOptions.BottomLeft;
            text.fontStyle = FontStyles.Bold;
            text.characterSpacing = 2f;
            LayoutElement layout = text.gameObject.AddComponent<LayoutElement>();
            layout.preferredHeight = 30f;
            return text.gameObject;
        }

        private GameObject SectionNote(string note)
        {
            TMP_Text text = Text("Note", combatList, note, 15f, UITheme.SoftText, Vector2.zero, new Vector2(400f, 26f));
            text.alignment = TextAlignmentOptions.MidlineLeft;
            text.textWrappingMode = TextWrappingModes.Normal;
            LayoutElement layout = text.gameObject.AddComponent<LayoutElement>();
            layout.preferredHeight = 26f;
            return text.gameObject;
        }

        private GameObject BuildCombatRow(Entry entry, string combatId)
        {
            const float rowHeight = 64f;
            RectTransform row = Rect("Row_" + entry.Name, combatList, new Vector2(400f, rowHeight), Vector2.zero);
            row.gameObject.AddComponent<Image>().color = RowColor;
            LayoutElement layout = row.gameObject.AddComponent<LayoutElement>();
            layout.preferredHeight = rowHeight;
            layout.minHeight = rowHeight;

            RectTransform iconRect = Rect("Icon", row, new Vector2(48f, 48f), Vector2.zero);
            iconRect.anchorMin = iconRect.anchorMax = new Vector2(0f, 0.5f);
            iconRect.pivot = new Vector2(0f, 0.5f);
            iconRect.anchoredPosition = new Vector2(8f, 0f);
            Image icon = iconRect.gameObject.AddComponent<Image>();
            icon.sprite = entry.Icon;
            icon.preserveAspect = true;
            icon.color = entry.Icon != null ? Color.white : IconBackColor;

            bool usable = combatId != null && CanUseInFight(combatId);
            float textWidth = combatId != null && combatId != ShopManager.REROLL_RUNE_ID ? 230f : 320f;
            TMP_Text name = Text("Name", row, entry.Count > 1 ? $"{entry.Name}  <color=#FFD34D>x{entry.Count}</color>" : entry.Name,
                17f, UITheme.CreamText, Vector2.zero, new Vector2(textWidth, 26f));
            name.alignment = TextAlignmentOptions.MidlineLeft;
            name.fontStyle = FontStyles.Bold;
            name.textWrappingMode = TextWrappingModes.NoWrap;
            name.overflowMode = TextOverflowModes.Ellipsis;
            RectTransform nameRect = name.rectTransform;
            nameRect.anchorMin = nameRect.anchorMax = new Vector2(0f, 1f);
            nameRect.pivot = new Vector2(0f, 1f);
            nameRect.anchoredPosition = new Vector2(66f, -6f);

            string second = combatId != null ? CombatCostLabel(combatId) : (entry.Description ?? string.Empty);
            TMP_Text desc = Text("Description", row, second, 14f, UITheme.SoftText, Vector2.zero, new Vector2(textWidth, 26f));
            desc.alignment = TextAlignmentOptions.TopLeft;
            desc.textWrappingMode = TextWrappingModes.NoWrap;
            desc.overflowMode = TextOverflowModes.Ellipsis;
            RectTransform descRect = desc.rectTransform;
            descRect.anchorMin = descRect.anchorMax = new Vector2(0f, 1f);
            descRect.pivot = new Vector2(0f, 1f);
            descRect.anchoredPosition = new Vector2(66f, -34f);

            if (combatId != null && combatId != ShopManager.REROLL_RUNE_ID)
            {
                RectTransform buttonRect = Rect("Use", row, new Vector2(80f, 38f), Vector2.zero);
                buttonRect.anchorMin = buttonRect.anchorMax = new Vector2(1f, 0.5f);
                buttonRect.pivot = new Vector2(1f, 0.5f);
                buttonRect.anchoredPosition = new Vector2(-10f, 0f);
                Image image = buttonRect.gameObject.AddComponent<Image>();
                image.sprite = HudShapes.RoundedSquare;
                image.type = Image.Type.Sliced;
                image.color = usable ? new Color(0.18f, 0.40f, 0.22f, 1f) : new Color(0.20f, 0.20f, 0.22f, 1f);
                Button button = buttonRect.gameObject.AddComponent<Button>();
                button.targetGraphic = image;
                button.interactable = usable;
                TMP_Text label = Text("Label", buttonRect, "Use", 17f, usable ? UITheme.CreamText : UITheme.SoftText, Vector2.zero, new Vector2(80f, 38f));
                label.fontStyle = FontStyles.Bold;
                string id = combatId;
                button.onClick.AddListener(() => UseInFight(id));
            }
            return row.gameObject;
        }

        /// <summary>Whether the hero can use a combat item right now (their turn, the cost still free).</summary>
        public static bool CanUseInFight(string itemId)
        {
            PlayerUnit hero = Party.Acting; // party: the hero whose turn it is
            TurnManager tm = TurnManager.Instance;
            if (hero == null || tm == null || !tm.IsCombatActive || tm.CurrentState != TurnState.PlayerTurn || hero.IsWalking) return false;
            if (itemId == ShopManager.REROLL_RUNE_ID) return false;
            if (itemId == CombatScrolls.WardingScrollId || itemId == CombatScrolls.EmbersScrollId) return CombatScrolls.CanRead(hero, itemId);
            if (itemId == ShopManager.POISON_VIAL_ID) return !hero.HasUsedBonusActionThisTurn && hero.PoisonCoatingBonus <= 0;
            return !hero.HasUsedBonusActionThisTurn && hero.CurrentHP < hero.MaxHP;
        }

        private void UseInFight(string itemId)
        {
            CombatUIController ui = CombatUIController.Instance;
            PlayerUnit hero = Party.Acting; // party: the hero whose turn it is
            if (itemId == CombatScrolls.WardingScrollId) ui?.OnRowActionClicked(CombatUIController.RowAction.Warding);
            else if (itemId == CombatScrolls.EmbersScrollId) ui?.OnRowActionClicked(CombatUIController.RowAction.Embers);
            else if (itemId == ShopManager.POISON_VIAL_ID) ui?.OnRowActionClicked(CombatUIController.RowAction.Poison);
            else
            {
                InventoryManager inventory = InventoryManager.Instance;
                ItemSO potion = inventory != null ? inventory.FindItemByID(itemId) : null;
                if (potion != null) PotionQuickBar.TryDrink(potion, hero);
                ui?.OnHeroActionSpentOutsideBar();
            }
            SFXManager.Instance?.PlaySFX(SFXClipType.ButtonClick, Vector3.zero);
            if (IsCombatBagOpen) RefreshCombat();
        }

        private void BuildCombatPanel()
        {
            // No dimmer: the fight stays visible and clickable around the side panel
            combatRoot = new GameObject("InventoryCombat_Panel", typeof(RectTransform));
            combatRoot.transform.SetParent(transform, false);
            RectTransform panel = (RectTransform)combatRoot.transform;
            CombatLogPanel.DockRight(panel);
            Image panelImage = combatRoot.AddComponent<Image>();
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

            TMP_Text title = Text("Title", panel, "BAG", 24f, UITheme.GoldAccent, Vector2.zero, new Vector2(200f, 34f));
            title.fontStyle = FontStyles.Bold;
            title.characterSpacing = 2f;
            title.alignment = TextAlignmentOptions.MidlineLeft;
            RectTransform titleRect = title.rectTransform;
            titleRect.anchorMin = titleRect.anchorMax = new Vector2(0f, 1f);
            titleRect.pivot = new Vector2(0f, 1f);
            titleRect.anchoredPosition = new Vector2(24f, -14f);
            TMP_Text hint = Text("Hint", panel, "[I] close", 15f, UITheme.SoftText, Vector2.zero, new Vector2(120f, 30f));
            hint.alignment = TextAlignmentOptions.MidlineRight;
            RectTransform hintRect = hint.rectTransform;
            hintRect.anchorMin = hintRect.anchorMax = new Vector2(1f, 1f);
            hintRect.pivot = new Vector2(1f, 1f);
            hintRect.anchoredPosition = new Vector2(-22f, -16f);

            RectTransform viewport = Rect("List", panel, Vector2.zero, Vector2.zero);
            viewport.anchorMin = Vector2.zero;
            viewport.anchorMax = Vector2.one;
            viewport.offsetMin = new Vector2(18f, 48f);
            viewport.offsetMax = new Vector2(-18f, -56f);
            viewport.gameObject.AddComponent<RectMask2D>();
            viewport.gameObject.AddComponent<Image>().color = new Color(0f, 0f, 0f, 0.001f);

            combatList = Rect("Content", viewport, Vector2.zero, Vector2.zero);
            combatList.anchorMin = new Vector2(0f, 1f);
            combatList.anchorMax = new Vector2(1f, 1f);
            combatList.pivot = new Vector2(0.5f, 1f);
            VerticalLayoutGroup layout = combatList.gameObject.AddComponent<VerticalLayoutGroup>();
            layout.spacing = 6f;
            layout.childControlHeight = true;
            layout.childControlWidth = true;
            layout.childForceExpandHeight = false;
            layout.childForceExpandWidth = true;
            combatList.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            ScrollRect scroll = viewport.gameObject.AddComponent<ScrollRect>();
            scroll.content = combatList;
            scroll.horizontal = false;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            scroll.scrollSensitivity = 30f;

            combatGoldText = Text("Purse", panel, string.Empty, 17f, UITheme.CreamText, Vector2.zero, new Vector2(400f, 30f));
            combatGoldText.alignment = TextAlignmentOptions.MidlineLeft;
            RectTransform goldRect = combatGoldText.rectTransform;
            goldRect.anchorMin = goldRect.anchorMax = new Vector2(0f, 0f);
            goldRect.pivot = new Vector2(0f, 0f);
            goldRect.anchoredPosition = new Vector2(24f, 12f);

            combatRoot.SetActive(false);
        }

        #endregion

        #region UI Construction

        private void BuildUI()
        {
            if (isBuilt) return;
            isBuilt = true;

            Canvas canvas = gameObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 91;
            CanvasScaler scaler = gameObject.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;
            gameObject.AddComponent<GraphicRaycaster>();

            BuildBg3Modal();
            modalRoot.SetActive(false);
            BuildCombatPanel();
        }

        /// <summary>
        /// Puts the BAG (I) button on the HUD, left of the MAP (M) button and styled like it. Safe to call again.
        /// </summary>
        public static Button EnsureBagButton(Transform hud)
        {
            if (hud == null) return null;
            if (Application.isPlaying) EnsureInstance(); // the HUD builder tool calls this at edit time too

            Transform existing = hud.Find(BagButtonName);
            Button button;
            Transform map = hud.Find("Button_Map_Toggle");
            RectTransform mapRect = map != null ? map.GetComponent<RectTransform>() : null;

            if (existing != null)
            {
                button = existing.GetComponent<Button>();
            }
            else if (map != null)
            {
                GameObject clone = Instantiate(map.gameObject, hud, false);
                clone.name = BagButtonName;
                button = clone.GetComponent<Button>();
                if (button != null) button.onClick = new Button.ButtonClickedEvent(); // drop the map's own listener
                TMP_Text label = clone.GetComponentInChildren<TMP_Text>(true);
                if (label != null) label.text = "BAG (I)";
            }
            else
            {
                RectTransform rect = Rect(BagButtonName, hud, new Vector2(110f, 32f), Vector2.zero);
                Image image = rect.gameObject.AddComponent<Image>();
                image.color = new Color(0.30f, 0.24f, 0.16f, 0.95f);
                button = rect.gameObject.AddComponent<Button>();
                button.targetGraphic = image;
                TMP_Text label = Text("Label", rect, "BAG (I)", 11.5f, Color.white, Vector2.zero, new Vector2(110f, 32f));
                label.fontStyle = FontStyles.Bold;
            }

            RectTransform bagRect = button != null ? button.GetComponent<RectTransform>() : null;
            if (bagRect != null)
            {
                float mapWidth = mapRect != null ? mapRect.sizeDelta.x : 110f;
                float mapRight = mapRect != null ? mapRect.anchoredPosition.x : PlayerHUD.MapButtonRightEdge;
                float mapY = mapRect != null ? mapRect.anchoredPosition.y : -18f;
                bagRect.anchorMin = bagRect.anchorMax = new Vector2(1f, 1f);
                bagRect.pivot = new Vector2(1f, 1f);
                bagRect.sizeDelta = new Vector2(mapWidth, mapRect != null ? mapRect.sizeDelta.y : 32f);
                bagRect.anchoredPosition = new Vector2(mapRight - mapWidth - 10f, mapY);
            }

            if (button != null)
            {
                button.onClick.RemoveListener(Toggle);
                button.onClick.AddListener(Toggle);
            }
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
            tmp.richText = true;
            return tmp;
        }

        #endregion
    }
}
