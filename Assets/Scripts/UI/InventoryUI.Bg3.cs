using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using TMPro;
using CastleOfTheD20.Audio;
using CastleOfTheD20.Combat;
using CastleOfTheD20.Core;
using CastleOfTheD20.Data;
using CastleOfTheD20.Economy;
using CastleOfTheD20.World;

namespace CastleOfTheD20.UI
{
    /// <summary>
    /// The bag while exploring, Baldur's Gate 3 style (Vili, 2026-11-30). One window, 1280 x 800:
    /// - top: INVENTORY, a tab per party member (portrait + name), close;
    /// - left: that hero's equipment around their portrait: Weapon and Armor (class gear with Baldur's upgrades),
    ///   Ring and Special (from the bag), and their AC / damage / move;
    /// - right: the shared bag as an icon grid (count in the corner, a gold dot on what someone wears);
    /// - bottom right: the picked item (or slot) with what it does and its button: Equip on &lt;hero&gt;,
    ///   Take off, Drink.
    /// The fight version (side panel with Combat Items first) is unchanged.
    /// </summary>
    public partial class InventoryUI
    {
        public const float BagWidth = 1280f;
        public const float BagHeight = 800f;
        public const int GridColumns = 8;
        public const float CellSize = 84f;
        public const float CellGap = 10f;
        private const float EquipSlotSize = 92f;

        private static readonly Color CardFill = new Color(0.075f, 0.062f, 0.050f, 0.98f);
        private static readonly Color CardBorder = new Color(0.62f, 0.48f, 0.26f, 1f);
        private static readonly Color CellFill = new Color(0.05f, 0.04f, 0.035f, 0.95f);
        private static readonly Color CellPicked = new Color(0.98f, 0.80f, 0.30f, 1f);
        private static readonly Color Muted = new Color(0.70f, 0.66f, 0.58f, 1f);
        private static readonly Color TabIdle = new Color(0.12f, 0.10f, 0.08f, 1f);
        private static readonly Color TabOn = new Color(0.40f, 0.30f, 0.12f, 1f);

        private RectTransform bagPanel;
        private RectTransform tabRow;
        private RectTransform gridContent;
        private TMP_Text heroLine;
        private TMP_Text statLine;
        private TMP_Text purseText;
        private TMP_Text emptyBagText;
        private Image heroPortrait;
        private readonly Dictionary<EquipSlot, Image> slotIcons = new Dictionary<EquipSlot, Image>();
        private readonly Dictionary<EquipSlot, Image> slotFrames = new Dictionary<EquipSlot, Image>();
        private readonly Dictionary<EquipSlot, TMP_Text> slotNames = new Dictionary<EquipSlot, TMP_Text>();
        private readonly List<GameObject> tabs = new List<GameObject>();
        private readonly List<GameObject> cells = new List<GameObject>();

        // Detail card
        private Image detailIcon;
        private TMP_Text detailName;
        private TMP_Text detailType;
        private TMP_Text detailEffect;
        private TMP_Text detailDesc;
        private Button detailButton;
        private TMP_Text detailButtonLabel;
        private GameObject detailRoot;

        private CharacterClassType? shownHeroType;
        private string pickedItemId;
        private EquipSlot? pickedSlot;
        private System.Action detailAction;

        /// <summary>Tests and screenshots: the hero whose equipment is on show.</summary>
        public PlayerUnit ShownHero => HeroForTab(shownHeroType);

        /// <summary>Tests: number of item cells in the grid.</summary>
        public int CellCount => cells.Count;

        /// <summary>Tests: what the detail button says now (empty when hidden).</summary>
        public string DetailButtonText => detailButton != null && detailButton.gameObject.activeSelf ? detailButtonLabel.text : string.Empty;

        /// <summary>Shows <paramref name="classType"/>'s equipment.</summary>
        public void ShowHero(CharacterClassType classType)
        {
            shownHeroType = classType;
            pickedSlot = null;
            pickedItemId = null;
            Refresh();
        }

        /// <summary>Picks an item of the bag (as a click on its cell does).</summary>
        public void PickItem(string itemId)
        {
            pickedItemId = itemId;
            pickedSlot = null;
            Refresh();
        }

        /// <summary>Presses the detail card's button.</summary>
        public void PressDetailButton()
        {
            detailAction?.Invoke();
        }

        private static PlayerUnit HeroForTab(CharacterClassType? type)
        {
            if (type.HasValue)
            {
                PlayerUnit hero = PartyFrameUI.HeroFor(type.Value);
                if (hero != null) return hero;
            }
            return Party.Leader;
        }

        private static string ShortName(PlayerUnit hero)
        {
            return hero != null ? CharacterSheetUI.ShortName(hero.UnitName) : "Hero";
        }

        #region Build

        private void BuildBg3Modal()
        {
            // Full-screen dimmer; its "Modal" name keeps the world click raycaster from reaching through
            modalRoot = new GameObject("InventoryModal", typeof(RectTransform));
            modalRoot.transform.SetParent(transform, false);
            RectTransform dimRect = (RectTransform)modalRoot.transform;
            dimRect.anchorMin = Vector2.zero;
            dimRect.anchorMax = Vector2.one;
            dimRect.offsetMin = Vector2.zero;
            dimRect.offsetMax = Vector2.zero;
            modalRoot.AddComponent<Image>().color = new Color(0f, 0f, 0f, 0.6f);

            bagPanel = Card("InventoryModal_Panel", modalRoot.transform, new Vector2(BagWidth, BagHeight));

            TMP_Text title = Label("Title", bagPanel, "INVENTORY", 34f, UITheme.GoldAccent, FontStyles.Bold);
            title.characterSpacing = 4f;
            Place(title.rectTransform, 32f, 22f, 300f, 46f);

            tabRow = Rect("Party_Tabs", bagPanel, Vector2.zero, Vector2.zero);
            Place(tabRow, 300f, 24f, 760f, 44f);

            RectTransform close = Rect("Close", bagPanel, Vector2.zero, Vector2.zero);
            Place(close, BagWidth - 68f, 20f, 44f, 44f);
            Image closeImage = close.gameObject.AddComponent<Image>();
            closeImage.sprite = HudShapes.RoundedSquare;
            closeImage.type = Image.Type.Sliced;
            closeImage.pixelsPerUnitMultiplier = 2f;
            closeImage.color = new Color(0.42f, 0.14f, 0.11f, 1f);
            Button closeButton = close.gameObject.AddComponent<Button>();
            closeButton.targetGraphic = closeImage;
            closeButton.onClick.AddListener(Close);
            TMP_Text x = Label("X", close, "X", 24f, UITheme.CreamText, FontStyles.Bold);
            Stretch(x.rectTransform);
            x.alignment = TextAlignmentOptions.Center;

            Divider(bagPanel, 84f);

            BuildEquipmentColumn();
            BuildGrid();
            BuildDetailCard();

            TMP_Text hint = Label("Hint", bagPanel, "[I] or [Esc]: close   ·   click an item, then Equip", 15f, Muted, FontStyles.Normal);
            hint.alignment = TextAlignmentOptions.Right;
            Place(hint.rectTransform, BagWidth - 640f, BagHeight - 38f, 608f, 24f);
        }

        private void BuildEquipmentColumn()
        {
            TMP_Text head = Label("Equipment_Title", bagPanel, "EQUIPMENT", 16f, Muted, FontStyles.Bold);
            head.characterSpacing = 3f;
            Place(head.rectTransform, 32f, 100f, 300f, 24f);

            heroLine = Label("Hero_Name", bagPanel, string.Empty, 24f, new Color(0.98f, 0.93f, 0.80f, 1f), FontStyles.Bold);
            heroLine.textWrappingMode = TextWrappingModes.NoWrap;
            heroLine.overflowMode = TextOverflowModes.Ellipsis;
            Place(heroLine.rectTransform, 32f, 128f, 420f, 34f);

            // Portrait in the middle, slots on its sides
            RectTransform portraitFrame = Rect("Hero_Portrait", bagPanel, Vector2.zero, Vector2.zero);
            Place(portraitFrame, 152f, 196f, 180f, 248f);
            Image frame = portraitFrame.gameObject.AddComponent<Image>();
            frame.sprite = HudShapes.RoundedSquare;
            frame.type = Image.Type.Sliced;
            frame.pixelsPerUnitMultiplier = 1.5f;
            frame.color = CardBorder;
            RectTransform picBack = Rect("Back", portraitFrame, Vector2.zero, Vector2.zero);
            Stretch(picBack, 3f);
            Image back = picBack.gameObject.AddComponent<Image>();
            back.sprite = HudShapes.RoundedSquare;
            back.type = Image.Type.Sliced;
            back.pixelsPerUnitMultiplier = 1.5f;
            back.color = new Color(0.10f, 0.08f, 0.06f, 1f);
            RectTransform pic = Rect("Picture", portraitFrame, Vector2.zero, Vector2.zero);
            Stretch(pic, 8f);
            heroPortrait = pic.gameObject.AddComponent<Image>();
            heroPortrait.preserveAspect = true;
            heroPortrait.raycastTarget = false;

            BuildEquipSlot(EquipSlot.Weapon, 40f, 196f);
            BuildEquipSlot(EquipSlot.Armor, 40f, 352f);
            BuildEquipSlot(EquipSlot.Ring, 352f, 196f);
            BuildEquipSlot(EquipSlot.Special, 352f, 352f);

            statLine = Label("Hero_Stats", bagPanel, string.Empty, 18f, UITheme.CreamText, FontStyles.Normal);
            statLine.alignment = TextAlignmentOptions.Center;
            Place(statLine.rectTransform, 32f, 500f, 420f, 28f);

            purseText = Label("Purse", bagPanel, string.Empty, 20f, UITheme.CreamText, FontStyles.Bold);
            purseText.alignment = TextAlignmentOptions.Left;
            Place(purseText.rectTransform, 32f, BagHeight - 42f, 520f, 30f);
        }

        private void BuildEquipSlot(EquipSlot slot, float x, float y)
        {
            RectTransform root = Rect("Equip_" + slot, bagPanel, Vector2.zero, Vector2.zero);
            Place(root, x, y, EquipSlotSize, EquipSlotSize);
            Image frame = root.gameObject.AddComponent<Image>();
            frame.sprite = HudShapes.RoundedSquare;
            frame.type = Image.Type.Sliced;
            frame.pixelsPerUnitMultiplier = 1.5f;
            frame.color = CardBorder;
            slotFrames[slot] = frame;
            Button button = root.gameObject.AddComponent<Button>();
            button.targetGraphic = frame;
            EquipSlot captured = slot;
            button.onClick.AddListener(() =>
            {
                pickedSlot = captured;
                pickedItemId = null;
                SFXManager.Instance?.PlaySFX(SFXClipType.ButtonClick, Vector3.zero);
                Refresh();
            });

            RectTransform backRect = Rect("Back", root, Vector2.zero, Vector2.zero);
            Stretch(backRect, 3f);
            Image back = backRect.gameObject.AddComponent<Image>();
            back.sprite = HudShapes.RoundedSquare;
            back.type = Image.Type.Sliced;
            back.pixelsPerUnitMultiplier = 1.5f;
            back.color = CellFill;
            back.raycastTarget = false;

            RectTransform iconRect = Rect("Icon", root, Vector2.zero, Vector2.zero);
            Stretch(iconRect, 10f);
            Image icon = iconRect.gameObject.AddComponent<Image>();
            icon.preserveAspect = true;
            icon.raycastTarget = false;
            slotIcons[slot] = icon;

            TMP_Text kind = Label("Slot_Label", root, slot.ToString().ToUpperInvariant(), 13f, Muted, FontStyles.Bold);
            kind.characterSpacing = 2f;
            kind.alignment = TextAlignmentOptions.Center;
            RectTransform kindRect = kind.rectTransform;
            kindRect.anchorMin = new Vector2(0f, 1f);
            kindRect.anchorMax = new Vector2(1f, 1f);
            kindRect.pivot = new Vector2(0.5f, 0f);
            kindRect.anchoredPosition = new Vector2(0f, 4f);
            kindRect.sizeDelta = new Vector2(40f, 18f);

            TMP_Text itemName = Label("Item_Name", root, string.Empty, 13f, UITheme.CreamText, FontStyles.Normal);
            itemName.alignment = TextAlignmentOptions.Top;
            itemName.textWrappingMode = TextWrappingModes.Normal;
            RectTransform nameRect = itemName.rectTransform;
            nameRect.anchorMin = new Vector2(0f, 0f);
            nameRect.anchorMax = new Vector2(1f, 0f);
            nameRect.pivot = new Vector2(0.5f, 1f);
            nameRect.anchoredPosition = new Vector2(0f, -4f);
            nameRect.sizeDelta = new Vector2(40f, 34f);
            slotNames[slot] = itemName;
        }

        private void BuildGrid()
        {
            float left = 488f;
            TMP_Text head = Label("Bag_Title", bagPanel, "BAG  ·  shared by the party", 16f, Muted, FontStyles.Bold);
            head.characterSpacing = 3f;
            Place(head.rectTransform, left, 100f, 600f, 24f);

            float gridWidth = GridColumns * CellSize + (GridColumns - 1) * CellGap;
            RectTransform viewport = Rect("Bag_Grid", bagPanel, Vector2.zero, Vector2.zero);
            Place(viewport, left, 132f, gridWidth + 8f, 3 * CellSize + 2 * CellGap + 8f);
            viewport.gameObject.AddComponent<RectMask2D>();
            viewport.gameObject.AddComponent<Image>().color = new Color(0f, 0f, 0f, 0.001f);

            gridContent = Rect("Content", viewport, Vector2.zero, Vector2.zero);
            gridContent.anchorMin = new Vector2(0f, 1f);
            gridContent.anchorMax = new Vector2(1f, 1f);
            gridContent.pivot = new Vector2(0.5f, 1f);
            GridLayoutGroup grid = gridContent.gameObject.AddComponent<GridLayoutGroup>();
            grid.cellSize = new Vector2(CellSize, CellSize);
            grid.spacing = new Vector2(CellGap, CellGap);
            grid.padding = new RectOffset(4, 4, 4, 4);
            grid.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
            grid.constraintCount = GridColumns;
            gridContent.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            ScrollRect scroll = viewport.gameObject.AddComponent<ScrollRect>();
            scroll.content = gridContent;
            scroll.horizontal = false;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            scroll.scrollSensitivity = 30f;

            emptyBagText = Label("Empty", viewport, "Your bag is empty. Baldur and Pip sell potions, scrolls and runes.", 18f, Muted, FontStyles.Normal);
            emptyBagText.alignment = TextAlignmentOptions.Center;
            Stretch(emptyBagText.rectTransform);
        }

        private void BuildDetailCard()
        {
            float left = 488f;
            RectTransform card = Card("Detail_Card", bagPanel, Vector2.zero);
            Place(card, left, 450f, 760f, 290f);
            detailRoot = card.gameObject;

            RectTransform iconFrame = Rect("Icon_Frame", card, Vector2.zero, Vector2.zero);
            Place(iconFrame, 20f, 20f, 76f, 76f, card);
            Image iconBack = iconFrame.gameObject.AddComponent<Image>();
            iconBack.sprite = HudShapes.RoundedSquare;
            iconBack.type = Image.Type.Sliced;
            iconBack.pixelsPerUnitMultiplier = 1.5f;
            iconBack.color = CellFill;
            RectTransform iconRect = Rect("Icon", iconFrame, Vector2.zero, Vector2.zero);
            Stretch(iconRect, 6f);
            detailIcon = iconRect.gameObject.AddComponent<Image>();
            detailIcon.preserveAspect = true;
            detailIcon.raycastTarget = false;

            detailName = Label("Name", card, string.Empty, 28f, new Color(0.98f, 0.93f, 0.80f, 1f), FontStyles.Bold);
            detailName.textWrappingMode = TextWrappingModes.NoWrap;
            detailName.enableAutoSizing = true;
            detailName.fontSizeMax = 28f;
            detailName.fontSizeMin = 20f;
            detailName.overflowMode = TextOverflowModes.Ellipsis;
            Place(detailName.rectTransform, 112f, 20f, 620f, 38f, card);

            detailType = Label("Type", card, string.Empty, 16f, Muted, FontStyles.Normal);
            Place(detailType.rectTransform, 112f, 60f, 620f, 24f, card);

            detailEffect = Label("Effect", card, string.Empty, 20f, UITheme.GoldAccent, FontStyles.Bold);
            detailEffect.textWrappingMode = TextWrappingModes.Normal;
            Place(detailEffect.rectTransform, 20f, 110f, 720f, 30f, card);

            detailDesc = Label("Description", card, string.Empty, 17f, UITheme.ParchmentText, FontStyles.Normal);
            detailDesc.textWrappingMode = TextWrappingModes.Normal;
            detailDesc.alignment = TextAlignmentOptions.TopLeft;
            Place(detailDesc.rectTransform, 20f, 146f, 720f, 80f, card);

            RectTransform buttonRect = Rect("Action", card, Vector2.zero, Vector2.zero);
            Place(buttonRect, 760f - 20f - 240f, 290f - 20f - 46f, 240f, 46f, card);
            Image buttonImage = buttonRect.gameObject.AddComponent<Image>();
            buttonImage.sprite = HudShapes.RoundedSquare;
            buttonImage.type = Image.Type.Sliced;
            buttonImage.pixelsPerUnitMultiplier = 2f;
            buttonImage.color = new Color(0.20f, 0.42f, 0.22f, 1f);
            detailButton = buttonRect.gameObject.AddComponent<Button>();
            detailButton.targetGraphic = buttonImage;
            detailButton.onClick.AddListener(PressDetailButton);
            detailButtonLabel = Label("Label", buttonRect, string.Empty, 19f, UITheme.CreamText, FontStyles.Bold);
            detailButtonLabel.alignment = TextAlignmentOptions.Center;
            Stretch(detailButtonLabel.rectTransform);
        }

        #endregion

        #region Refresh

        private void Refresh()
        {
            if (bagPanel == null) return;
            InventoryManager inventory = InventoryManager.Instance;
            PlayerUnit hero = HeroForTab(shownHeroType);
            if (hero != null && hero.CharacterClass != null) shownHeroType = hero.CharacterClass.ClassType;

            RefreshTabs(hero);
            RefreshEquipment(hero, inventory);
            RefreshGrid(inventory);
            RefreshDetail(hero, inventory);

            purseText.text = $"<color=#FFD34D>{(inventory != null ? inventory.CurrentGold : 0)}</color> gold      "
                           + $"<color=#C9CED6>{(inventory != null ? inventory.ScrapMetalCount : 0)}</color> scrap";
        }

        private void RefreshTabs(PlayerUnit shown)
        {
            for (int i = 0; i < tabs.Count; i++) if (tabs[i] != null) Destroy(tabs[i]);
            tabs.Clear();
            float x = 0f;
            for (int i = 0; i < Party.MaxSize; i++)
            {
                CharacterClassType type = PartySwitch.SlotClass(i);
                PlayerUnit member = PartyFrameUI.HeroFor(type);
                if (member == null) continue;
                bool dup = false;
                for (int k = 0; k < i; k++) dup |= PartySwitch.SlotClass(k) == type;
                if (dup) continue;

                RectTransform tab = Rect("Tab_" + type, tabRow, Vector2.zero, Vector2.zero);
                tab.anchorMin = tab.anchorMax = new Vector2(0f, 0.5f);
                tab.pivot = new Vector2(0f, 0.5f);
                tab.anchoredPosition = new Vector2(x, 0f);
                tab.sizeDelta = new Vector2(176f, 44f);
                x += 186f;
                Image back = tab.gameObject.AddComponent<Image>();
                back.sprite = HudShapes.RoundedSquare;
                back.type = Image.Type.Sliced;
                back.pixelsPerUnitMultiplier = 2f;
                back.color = member == shown ? TabOn : TabIdle;
                Button button = tab.gameObject.AddComponent<Button>();
                button.targetGraphic = back;
                CharacterClassType captured = type;
                button.onClick.AddListener(() => { SFXManager.Instance?.PlaySFX(SFXClipType.ButtonClick, Vector3.zero); ShowHero(captured); });

                RectTransform pic = Rect("Portrait", tab, Vector2.zero, Vector2.zero);
                pic.anchorMin = pic.anchorMax = new Vector2(0f, 0.5f);
                pic.pivot = new Vector2(0f, 0.5f);
                pic.anchoredPosition = new Vector2(4f, 0f);
                pic.sizeDelta = new Vector2(36f, 36f);
                Image picImage = pic.gameObject.AddComponent<Image>();
                picImage.sprite = HeroOrbUI.PortraitFor(type);
                picImage.preserveAspect = true;
                picImage.raycastTarget = false;

                TMP_Text name = Label("Name", tab, ShortName(member), 18f, member == shown ? UITheme.GoldAccent : UITheme.CreamText, FontStyles.Bold);
                name.alignment = TextAlignmentOptions.MidlineLeft;
                name.textWrappingMode = TextWrappingModes.NoWrap;
                name.overflowMode = TextOverflowModes.Ellipsis;
                RectTransform nameRect = name.rectTransform;
                nameRect.anchorMin = Vector2.zero;
                nameRect.anchorMax = Vector2.one;
                nameRect.offsetMin = new Vector2(48f, 0f);
                nameRect.offsetMax = new Vector2(-8f, 0f);
                tabs.Add(tab.gameObject);
            }
        }

        private void RefreshEquipment(PlayerUnit hero, InventoryManager inventory)
        {
            CharacterClassType type = hero != null && hero.CharacterClass != null ? hero.CharacterClass.ClassType : CharacterClassType.Warrior;
            heroLine.text = hero != null ? $"{hero.UnitName}  <size=16><color=#A69C86>{type} · Level {hero.Level}</color></size>" : "No hero";
            heroPortrait.sprite = HeroOrbUI.PortraitFor(type);
            heroPortrait.enabled = heroPortrait.sprite != null;

            int weapon = hero != null ? hero.WeaponDamageBonus : 0;
            int armor = hero != null ? hero.ArmorClassBonus : 0;
            SetSlot(EquipSlot.Weapon, UITheme.GetSprite("Assets/UI/Sprites/UI_Icon_Sword.png"), Equipment.WeaponName(type) + (weapon > 0 ? $" +{weapon}" : ""));
            SetSlot(EquipSlot.Armor, UITheme.GetSprite("Assets/UI/Sprites/UI_Icon_Shield.png"), Equipment.ArmorName(type) + (armor > 0 ? $" +{armor}" : ""));
            foreach (EquipSlot slot in new[] { EquipSlot.Ring, EquipSlot.Special })
            {
                string id = Equipment.ItemIn(type, slot);
                ItemSO item = id != null && inventory != null ? inventory.FindItemByID(id) : null;
                SetSlot(slot, item != null ? item.ItemIcon : null, item != null ? item.ItemName : "Empty");
            }
            foreach (KeyValuePair<EquipSlot, Image> pair in slotFrames)
            {
                pair.Value.color = pickedSlot.HasValue && pickedSlot.Value == pair.Key ? CellPicked : CardBorder;
            }

            statLine.text = hero != null
                ? $"<color=#C9A86A>AC</color> {hero.ArmorClass}     <color=#C9A86A>Damage</color> +{weapon}     <color=#C9A86A>Move</color> {hero.MovementRange}     <color=#C9A86A>HP</color> {hero.CurrentHP}/{hero.MaxHP}"
                : string.Empty;
        }

        private void SetSlot(EquipSlot slot, Sprite icon, string name)
        {
            slotIcons[slot].sprite = icon;
            slotIcons[slot].enabled = icon != null;
            slotNames[slot].text = name;
            slotNames[slot].color = name == "Empty" ? Muted : UITheme.CreamText;
        }

        private void RefreshGrid(InventoryManager inventory)
        {
            for (int i = 0; i < cells.Count; i++) if (cells[i] != null) Destroy(cells[i]);
            cells.Clear();
            List<Entry> entries = CollectEntries(inventory);
            emptyBagText.gameObject.SetActive(entries.Count == 0);
            for (int i = 0; i < entries.Count; i++) cells.Add(BuildCell(entries[i]));
        }

        private GameObject BuildCell(Entry entry)
        {
            string id = string.IsNullOrEmpty(entry.ItemID) ? ShopManager.REROLL_RUNE_ID : entry.ItemID;
            RectTransform cell = Rect("Cell_" + id, gridContent, Vector2.zero, Vector2.zero);
            Image frame = cell.gameObject.AddComponent<Image>();
            frame.sprite = HudShapes.RoundedSquare;
            frame.type = Image.Type.Sliced;
            frame.pixelsPerUnitMultiplier = 1.5f;
            frame.color = pickedItemId == id ? CellPicked : new Color(0.40f, 0.32f, 0.20f, 1f);
            Button button = cell.gameObject.AddComponent<Button>();
            button.targetGraphic = frame;
            button.onClick.AddListener(() =>
            {
                SFXManager.Instance?.PlaySFX(SFXClipType.ButtonClick, Vector3.zero);
                PickItem(id);
            });

            RectTransform backRect = Rect("Back", cell, Vector2.zero, Vector2.zero);
            Stretch(backRect, 2.5f);
            Image back = backRect.gameObject.AddComponent<Image>();
            back.sprite = HudShapes.RoundedSquare;
            back.type = Image.Type.Sliced;
            back.pixelsPerUnitMultiplier = 1.5f;
            back.color = CellFill;
            back.raycastTarget = false;

            if (entry.Icon != null)
            {
                RectTransform iconRect = Rect("Icon", cell, Vector2.zero, Vector2.zero);
                Stretch(iconRect, 7f);
                Image icon = iconRect.gameObject.AddComponent<Image>();
                icon.sprite = entry.Icon;
                icon.preserveAspect = true;
                icon.raycastTarget = false;
            }
            else
            {
                TMP_Text letter = Label("Letter", cell, entry.Name.Length > 0 ? entry.Name.Substring(0, 1) : "?", 34f, UITheme.GoldAccent, FontStyles.Bold);
                letter.alignment = TextAlignmentOptions.Center;
                Stretch(letter.rectTransform);
            }

            if (entry.Count > 1)
            {
                TMP_Text count = Label("Count", cell, entry.Count.ToString(), 17f, UITheme.CreamText, FontStyles.Bold);
                count.alignment = TextAlignmentOptions.BottomRight;
                // The outline makes a material instance: only on a text that is awake (an open bag)
                if (count.isActiveAndEnabled)
                {
                    count.outlineWidth = 0.25f;
                    count.outlineColor = new Color32(0, 0, 0, 255);
                }
                Stretch(count.rectTransform, 6f);
            }

            // A gold dot and the wearer's initial on what someone wears
            if (Equipment.TryGetWearer(id, out CharacterClassType wearer))
            {
                RectTransform dot = Rect("Worn", cell, Vector2.zero, Vector2.zero);
                dot.anchorMin = dot.anchorMax = new Vector2(0f, 1f);
                dot.pivot = new Vector2(0f, 1f);
                dot.anchoredPosition = new Vector2(4f, -4f);
                dot.sizeDelta = new Vector2(24f, 24f);
                Image dotImage = dot.gameObject.AddComponent<Image>();
                dotImage.sprite = HudShapes.Disc;
                dotImage.color = CellPicked;
                dotImage.raycastTarget = false;
                PlayerUnit wearerHero = PartyFrameUI.HeroFor(wearer);
                string initial = wearerHero != null ? ShortName(wearerHero).Substring(0, 1) : wearer.ToString().Substring(0, 1);
                TMP_Text letter = Label("Initial", dot, initial, 14f, new Color(0.12f, 0.09f, 0.05f, 1f), FontStyles.Bold);
                letter.alignment = TextAlignmentOptions.Center;
                Stretch(letter.rectTransform);
            }
            return cell.gameObject;
        }

        private void RefreshDetail(PlayerUnit hero, InventoryManager inventory)
        {
            detailAction = null;
            detailButton.gameObject.SetActive(false);
            string heroName = ShortName(hero);
            CharacterClassType type = hero != null && hero.CharacterClass != null ? hero.CharacterClass.ClassType : CharacterClassType.Warrior;

            // A slot of the equipment
            if (pickedSlot.HasValue)
            {
                EquipSlot slot = pickedSlot.Value;
                if (slot == EquipSlot.Weapon || slot == EquipSlot.Armor)
                {
                    bool isWeapon = slot == EquipSlot.Weapon;
                    int bonus = hero == null ? 0 : isWeapon ? hero.WeaponDamageBonus : hero.ArmorClassBonus;
                    ShowDetail(UITheme.GetSprite(isWeapon ? "Assets/UI/Sprites/UI_Icon_Sword.png" : "Assets/UI/Sprites/UI_Icon_Shield.png"),
                        isWeapon ? Equipment.WeaponName(type) : Equipment.ArmorName(type),
                        $"{slot}  ·  {heroName}'s own gear",
                        isWeapon ? (bonus > 0 ? $"+{bonus} damage on weapon attacks" : "No upgrades yet") : (bonus > 0 ? $"+{bonus} AC" : "No upgrades yet"),
                        isWeapon ? "Baldur the blacksmith sharpens it: Sharpened Blade, +1 damage each, up to +3."
                                 : "Baldur reinforces it with runes: Runic Armor, +1 AC each, up to +3.");
                    return;
                }
                string id = Equipment.ItemIn(type, slot);
                if (id == null)
                {
                    ShowDetail(null, $"{slot} slot", $"{heroName}  ·  empty",
                        slot == EquipSlot.Ring ? "Wear a ring here." : "Wear one magic item here.",
                        slot == EquipSlot.Ring ? "Pick a ring in the bag and press Equip." : "Pick the Oathkeeper Shield, the Shadow Cloak or the Boots of Striding in the bag and press Equip. It works for the hero who wears it.");
                    return;
                }
                pickedItemId = id;
            }

            if (string.IsNullOrEmpty(pickedItemId))
            {
                ShowDetail(null, "Pick an item", "Click an item in the bag or a slot of the equipment", string.Empty,
                    "Rings and magic items go in a hero's Ring and Special slots and work for that hero. Potions can be drunk here.");
                return;
            }

            ItemSO item = inventory != null ? inventory.FindItemByID(pickedItemId) : null;
            int count = 0;
            if (pickedItemId == ShopManager.REROLL_RUNE_ID) count = inventory != null ? inventory.RerollScrollCount : 0;
            else if (item != null && inventory != null) count = inventory.GetItemCount(item);
            if (item == null || count <= 0)
            {
                pickedItemId = null;
                RefreshDetail(hero, inventory);
                return;
            }

            string typeLine = TypeLine(item, count);
            string effect = EffectLine(item);
            ShowDetail(item.ItemIcon, item.ItemName, typeLine, effect, item.Description);

            string itemId = item.ItemID;
            if (Equipment.IsEquippable(itemId))
            {
                bool wornByShown = hero != null && Equipment.IsWornBy(itemId, hero);
                if (wornByShown)
                {
                    SetButton("Take off", new Color(0.36f, 0.26f, 0.14f, 1f), () =>
                    {
                        Equipment.Unequip(itemId);
                        LockpickMinigameUI.ShowToast($"{heroName} takes off the {item.ItemName}.");
                        Refresh();
                    });
                }
                else if (hero != null)
                {
                    SetButton("Equip on " + heroName, new Color(0.20f, 0.42f, 0.22f, 1f), () =>
                    {
                        Equipment.Equip(itemId, type);
                        LockpickMinigameUI.ShowToast($"{heroName} wears the {item.ItemName}.");
                        Refresh();
                    });
                }
            }
            else if ((itemId == ShopManager.SMALL_POTION_ID || itemId == ShopManager.GREATER_POTION_ID) && hero != null)
            {
                bool hurt = hero.CurrentHP < hero.MaxHP;
                SetButton(hurt ? "Drink (" + heroName + ")" : heroName + " is unhurt", hurt ? new Color(0.20f, 0.42f, 0.22f, 1f) : new Color(0.22f, 0.22f, 0.24f, 1f), () =>
                {
                    if (hero.CurrentHP >= hero.MaxHP) return;
                    PotionQuickBar.TryDrink(item, hero);
                    Refresh();
                });
                detailButton.interactable = hurt;
            }
        }

        private static string TypeLine(ItemSO item, int count)
        {
            string kind;
            if (Equipment.TryGetSlot(item.ItemID, out EquipSlot slot)) kind = slot == EquipSlot.Ring ? "Ring" : "Special item";
            else if (item.ItemID == ShopManager.REROLL_RUNE_ID) kind = "Rune";
            else if (IsCombatItem(item.ItemID)) kind = "Combat item";
            else if (item.ItemType == ItemType.QuestItem) kind = "Quest item";
            else kind = item.ItemType.ToString();

            string line = count > 1 ? $"{kind}  ·  x{count}" : kind;
            if (Equipment.TryGetWearer(item.ItemID, out CharacterClassType wearer))
            {
                PlayerUnit wearerHero = PartyFrameUI.HeroFor(wearer);
                line += $"  ·  <color=#F2D37A>worn by {(wearerHero != null ? ShortName(wearerHero) : wearer.ToString())}</color>";
            }
            else if (Equipment.IsEquippable(item.ItemID))
            {
                line += "  ·  in the bag";
            }
            if (IsCombatItem(item.ItemID)) line += "  ·  " + CombatCostLabel(item.ItemID);
            return line;
        }

        private static string EffectLine(ItemSO item)
        {
            if (MagicItems.IsMagicItem(item.ItemID)) return MagicItems.EffectText(item.ItemID);
            if (item.ItemID == Equipment.SignetRingId) return "Queen Isolde's ring: the castle's old masters know it";
            if (item.ItemID == ShopManager.SMALL_POTION_ID || item.ItemID == ShopManager.GREATER_POTION_ID) return item.StatBonusValue > 0 ? $"Heals {item.StatBonusValue} HP" : "Heals HP";
            if (item.ItemID == ShopManager.REROLL_RUNE_ID) return "Reroll a failed d20";
            return string.Empty;
        }

        private void ShowDetail(Sprite icon, string name, string type, string effect, string description)
        {
            detailIcon.sprite = icon;
            detailIcon.enabled = icon != null;
            detailName.text = name;
            detailType.text = type;
            detailEffect.text = effect;
            detailEffect.gameObject.SetActive(!string.IsNullOrEmpty(effect));
            detailDesc.text = description ?? string.Empty;
            RectTransform descRect = detailDesc.rectTransform;
            descRect.anchoredPosition = new Vector2(descRect.anchoredPosition.x, string.IsNullOrEmpty(effect) ? -110f : -146f);
        }

        private void SetButton(string label, Color colour, System.Action action)
        {
            detailButton.gameObject.SetActive(true);
            detailButton.interactable = true;
            detailButtonLabel.text = label;
            ((Image)detailButton.targetGraphic).color = colour;
            detailAction = () =>
            {
                SFXManager.Instance?.PlaySFX(SFXClipType.ButtonClick, Vector3.zero);
                action();
            };
        }

        #endregion

        #region Layout helpers

        private static RectTransform Card(string name, Transform parent, Vector2 size)
        {
            RectTransform card = Rect(name, parent, size, Vector2.zero);
            Image border = card.gameObject.AddComponent<Image>();
            border.sprite = HudShapes.RoundedSquare;
            border.type = Image.Type.Sliced;
            border.color = CardBorder;
            RectTransform fill = Rect("Fill", card, Vector2.zero, Vector2.zero);
            Stretch(fill, 2f);
            Image fillImage = fill.gameObject.AddComponent<Image>();
            fillImage.sprite = HudShapes.RoundedSquare;
            fillImage.type = Image.Type.Sliced;
            fillImage.color = CardFill;
            fillImage.raycastTarget = false;
            return card;
        }

        private void Divider(RectTransform parent, float y)
        {
            RectTransform line = Rect("Divider", parent, Vector2.zero, Vector2.zero);
            Place(line, 24f, y, BagWidth - 48f, 1.5f);
            Image image = line.gameObject.AddComponent<Image>();
            image.color = new Color(0.62f, 0.48f, 0.26f, 0.5f);
            image.raycastTarget = false;
        }

        /// <summary>Top-left placement inside <paramref name="parent"/> (default: the bag window).</summary>
        private void Place(RectTransform rect, float x, float y, float width, float height, RectTransform parent = null)
        {
            rect.anchorMin = rect.anchorMax = new Vector2(0f, 1f);
            rect.pivot = new Vector2(0f, 1f);
            rect.anchoredPosition = new Vector2(x, -y);
            rect.sizeDelta = new Vector2(width, height);
        }

        private static void Stretch(RectTransform rect, float inset = 0f)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.offsetMin = new Vector2(inset, inset);
            rect.offsetMax = new Vector2(-inset, -inset);
        }

        private static TMP_Text Label(string name, Transform parent, string text, float size, Color colour, FontStyles style)
        {
            TMP_Text label = Text(name, parent, text, size, colour, Vector2.zero, Vector2.zero);
            label.fontStyle = style;
            label.alignment = TextAlignmentOptions.TopLeft;
            label.textWrappingMode = TextWrappingModes.NoWrap;
            return label;
        }

        #endregion
    }
}
