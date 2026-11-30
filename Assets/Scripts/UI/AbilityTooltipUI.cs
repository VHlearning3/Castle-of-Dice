using System;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using TMPro;
using CastleOfTheD20.Core;
using CastleOfTheD20.Data;
using CastleOfTheD20.Combat;

namespace CastleOfTheD20.UI
{
    /// <summary>
    /// The ability card shown when the pointer rests on an ability slot, laid out like Baldur's Gate 3's tooltips
    /// (Vili, 2026-11-30): a 480 px dark card with a thin gold border; the icon and the name (one line, never
    /// wrapped) with "Action · Class" under it; the big effect line ("2d6 + 3 Damage"); the description; then the
    /// Range / Target / Roll / Cooldown rows. Every row is sized by the layout, so the card grows with its text and
    /// nothing spills out. The card sits above the hovered slot and is kept inside the canvas.
    /// </summary>
    public class AbilityTooltipUI : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
    {
        #region Serialized Fields

        [Header("Slot Identity")]
        [Tooltip("Ability slot index (0 to 4) this tooltip listener is attached to.")]
        [SerializeField] private int slotIndex = 0;

        #endregion

        #region Layout

        /// <summary>Card width in canvas units (the 1920x1080 reference canvas).</summary>
        public const float CardWidth = 480f;
        public const float TitleFontSize = 28f;
        public const float TitleMinFontSize = 20f;
        public const float SubtitleFontSize = 16f;
        public const float EffectFontSize = 21f;
        public const float BodyFontSize = 17f;
        public const float RowFontSize = 16f;
        public const float IconSize = 64f;
        private const float EdgeMargin = 12f;
        private const float GapAboveSlot = 14f;

        private static readonly Color CardBorder = new Color(0.62f, 0.48f, 0.26f, 1f);
        private static readonly Color CardFill = new Color(0.075f, 0.062f, 0.050f, 0.97f);
        private static readonly Color DividerColour = new Color(0.62f, 0.48f, 0.26f, 0.55f);
        private static readonly Color MutedText = new Color(0.70f, 0.66f, 0.58f, 1f);

        #endregion

        #region Static Tooltip Overlay Components

        private static GameObject tooltipOverlayInstance;
        private static RectTransform tooltipRect;
        private static Image tooltipIconImage;
        private static TMP_Text titleText;
        private static TMP_Text subtitleText;
        private static TMP_Text effectText;
        private static TMP_Text descriptionText;
        private static TMP_Text propertiesText;

        private static Sprite slotFrameSprite;
        private static Sprite defaultIconSprite;
        private static readonly Vector3[] Corners = new Vector3[4];

        #endregion

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            tooltipOverlayInstance = null;
            tooltipRect = null;
        }

        /// <summary>
        /// Explicitly inject theme sprites from CombatUIController for runtime and WebGL compatibility.
        /// The card draws its own background, so only the icon frame and the fallback icon are used.
        /// </summary>
        public static void SetThemeSprites(Sprite panelDark, Sprite slotFrame, Sprite dividerGold, Sprite defaultIcon)
        {
            if (slotFrame != null) slotFrameSprite = slotFrame;
            if (defaultIcon != null) defaultIconSprite = defaultIcon;
        }

        public int SlotIndex
        {
            get => slotIndex;
            set => slotIndex = value;
        }

        public void OnPointerEnter(PointerEventData eventData)
        {
            ShowTooltipForSlot(slotIndex, transform as RectTransform);
        }

        public void OnPointerExit(PointerEventData eventData)
        {
            HideTooltip();
        }

        /// <summary>Tests: the card and its texts.</summary>
        public static RectTransform CardRect => tooltipRect;
        public static TMP_Text Title => titleText;
        public static TMP_Text[] Texts => new[] { titleText, subtitleText, effectText, descriptionText, propertiesText };
        public static bool IsShown => tooltipOverlayInstance != null && tooltipOverlayInstance.activeSelf;

        /// <summary>Older callers: a world position (the slot's centre).</summary>
        public static void ShowTooltipForSlot(int slot, Vector3 worldPos)
        {
            if (!Fill(slot)) return;
            Place(worldPos, 0f);
        }

        /// <summary>Fills the card for ability <paramref name="slot"/> and shows it above <paramref name="anchor"/>.</summary>
        public static void ShowTooltipForSlot(int slot, RectTransform anchor)
        {
            if (anchor == null || !Fill(slot)) return;
            anchor.GetWorldCorners(Corners);
            Vector3 topCentre = (Corners[1] + Corners[2]) * 0.5f;
            Place(topCentre, GapAboveSlot);
        }

        /// <summary>The card for any hero's ability (the character sheet's icons), above <paramref name="anchor"/>.</summary>
        public static void ShowTooltipFor(AbilitySO ability, PlayerUnit hero, RectTransform anchor)
        {
            if (anchor == null || !Fill(ability, hero)) return;
            anchor.GetWorldCorners(Corners);
            Place((Corners[1] + Corners[2]) * 0.5f, GapAboveSlot);
        }

        private static bool Fill(int slot)
        {
            PlayerUnit player = Party.Acting;
            if (player == null || player.ActiveAbilities == null || slot < 0 || slot >= player.ActiveAbilities.Count) return false;
            return Fill(player.ActiveAbilities[slot], player);
        }

        private static bool Fill(AbilitySO ability, PlayerUnit player)
        {
            if (ability == null || player == null) return false;

            EnsureTooltipOverlayExists();
            if (tooltipOverlayInstance == null) return false;

            string className = player.CharacterClass != null ? player.CharacterClass.ClassName : "Combat";
            bool bonus = ActionEconomy.IsBonusAction(ability);
            string cost = ActionEconomy.CostLabel(ActionEconomy.GetCost(ability));
            string costColour = bonus ? "#F2A93B" : "#6FCF6F";

            titleText.text = ability.AbilityName;
            subtitleText.text = $"<color={costColour}>{cost}</color>   <color=#7A705F>•</color>   {className} Ability";

            Sprite icon = ability.AbilityIcon != null ? ability.AbilityIcon : defaultIconSprite;
            tooltipIconImage.sprite = icon;
            tooltipIconImage.enabled = icon != null;

            effectText.text = GetPotencyLabel(ability, player.PrimaryAttributeBonus, player.WeaponDamageBonus, player.MaxHP);

            descriptionText.text = string.IsNullOrEmpty(ability.Description)
                ? "A specialized combat maneuver honed in the dungeons of the Castle."
                : ability.Description;

            propertiesText.text = BuildPropertyRows(ability, HeroAttributes.GetAttackBonus(player), HeroAttributes.GetSaveDC(player));

            tooltipOverlayInstance.SetActive(true);
            tooltipOverlayInstance.transform.SetAsLastSibling();
            LayoutRebuilder.ForceRebuildLayoutImmediate(tooltipRect);
            return true;
        }

        /// <summary>Range / Target / Roll / Cooldown, one per line, the label in gold.</summary>
        public static string BuildPropertyRows(AbilitySO ability, int attackBonus, int saveDC)
        {
            if (ability == null) return string.Empty;
            const string L = "<color=#C9A86A>";
            string rows = $"{L}Range</color>   {GetRangeLabel(ability)}\n"
                        + $"{L}Target</color>   {GetTargetLabel(ability)}\n"
                        + $"{L}Roll</color>   {GetCheckLabel(ability, attackBonus, saveDC)}";
            int cooldown = AbilityCooldowns.GetCooldownTurns(ability);
            if (cooldown > 0) rows += $"\n{L}Cooldown</color>   {TurnsText(cooldown)}";
            return rows;
        }

        /// <summary>Puts the card's bottom edge <paramref name="gap"/> above <paramref name="worldPoint"/>, inside the canvas.</summary>
        private static void Place(Vector3 worldPoint, float gap)
        {
            RectTransform canvasRect = tooltipRect.parent as RectTransform;
            if (canvasRect == null) return;
            Vector2 local = canvasRect.InverseTransformPoint(worldPoint);
            Rect bounds = canvasRect.rect;
            float width = tooltipRect.rect.width;
            float height = tooltipRect.rect.height;
            float halfW = width * 0.5f;

            float x = Mathf.Clamp(local.x, bounds.xMin + halfW + EdgeMargin, bounds.xMax - halfW - EdgeMargin);
            float y = local.y + gap;
            if (y + height > bounds.yMax - EdgeMargin) y = bounds.yMax - EdgeMargin - height;
            y = Mathf.Max(bounds.yMin + EdgeMargin, y);
            tooltipRect.localPosition = new Vector3(x, y, 0f);
        }

        /// <summary>
        /// Conceals the ability tooltip overlay.
        /// </summary>
        public static void HideTooltip()
        {
            if (tooltipOverlayInstance != null)
            {
                tooltipOverlayInstance.SetActive(false);
            }
        }

        #region Card Text

        /// <summary>What the ability aims at, e.g. "Area of Effect (3x3)" (the area is 2 x radius + 1 tiles wide).</summary>
        public static string GetTargetLabel(AbilitySO ability)
        {
            if (ability == null) return string.Empty;
            string id = ability.BaseAbilityID.ToLowerInvariant();
            if (id.Contains("war_cry")) return "All Adjacent Enemies";
            if (id.Contains("blink") || id.Contains("shadow_step") || id.Contains("shadowstep")) return "Empty Tile";

            switch (ability.TargetType)
            {
                case AbilityTargetType.Self:
                    return "Self Buff";
                case AbilityTargetType.SingleTarget:
                    return "Single Target";
                case AbilityTargetType.Area3x3:
                    int width = Mathf.Max(1, ability.AreaOfEffectRadius) * 2 + 1;
                    return $"Area of Effect ({width}x{width})";
                default:
                    return ability.TargetType.ToString();
            }
        }

        /// <summary>How far the ability reaches; War Cry and self buffs act where the hero stands.</summary>
        public static string GetRangeLabel(AbilitySO ability)
        {
            if (ability == null) return string.Empty;
            if (ability.TargetType == AbilityTargetType.Self) return "Self";
            if (ability.BaseAbilityID.ToLowerInvariant().Contains("war_cry")) return "Around You";
            return $"{ability.Range} Tile{(ability.Range == 1 ? "" : "s")}";
        }

        /// <summary>
        /// The card's Hit Check, Potency and Cooldown lines, matching what AbilityExecutor actually does.
        /// </summary>
        public static string BuildStatsText(AbilitySO ability, int attributeBonus, int weaponBonus, int maxHP,
            int attackBonus = int.MinValue, int saveDC = 0)
        {
            if (ability == null) return string.Empty;

            string cooldownStr = string.Empty;
            int cooldownTurns = AbilityCooldowns.GetCooldownTurns(ability);
            if (cooldownTurns > 0)
            {
                cooldownStr = $"\n<color=#8FB8DE>Cooldown:</color> {cooldownTurns} turn{(cooldownTurns == 1 ? "" : "s")}";
            }

            // What it costs this turn: the action or the bonus action (D&D action economy, Vili 2026-10-06)
            string costStr = $"\n<color=#7FD4FF>Cost:</color> {ActionEconomy.CostLabel(ActionEconomy.GetCost(ability))}";

            int toHit = attackBonus == int.MinValue ? attributeBonus : attackBonus;
            return $"<color=#E67E22>Hit Check:</color> {GetCheckLabel(ability, toHit, saveDC)}\n" +
                   $"<color=#E74C3C>Potency:</color> {GetPotencyLabel(ability, attributeBonus, weaponBonus, maxHP)}{costStr}{cooldownStr}";
        }

        private static string GetCheckLabel(AbilitySO ability, int attributeBonus, int saveDC)
        {
            string id = ability.BaseAbilityID.ToLowerInvariant();
            string roll = $"d20 {(attributeBonus < 0 ? "-" : "+")} {Mathf.Abs(attributeBonus)}";

            // Saving-throw abilities: the enemies roll against the hero's DC
            if (saveDC > 0 && CombatRules.TryGetSave(ability, out HeroAttribute save, out bool halfOnSave))
            {
                string target = ability.TargetType == AbilityTargetType.SingleTarget ? "Target" : "Each enemy";
                return $"{target} makes a {HeroAttributes.GetShortName(save)} save vs. DC {saveDC}{(halfOnSave ? " (half on a save)" : "")}";
            }

            // War Cry rolls against every adjacent enemy even though its data needs no single check
            if (id.Contains("war_cry")) return $"{roll} vs. each enemy's AC";
            if (!ability.RequiresCheck) return "None (always works)";
            return ability.TargetType == AbilityTargetType.Area3x3
                ? $"{roll} vs. each enemy's AC"
                : $"{roll} vs. target's AC";
        }

        private static string GetPotencyLabel(AbilitySO ability, int attributeBonus, int weaponBonus, int maxHP)
        {
            string id = ability.BaseAbilityID.ToLowerInvariant();

            // Abilities that deal no damage come first: their Rank 2 copies carry +3 Base Value too,
            // which would otherwise read as "3 Damage"
            if (id.Contains("iron_will"))
            {
                int heal = Mathf.Max(1, Mathf.RoundToInt(maxHP * 0.30f)) + Mathf.Max(0, ability.BaseValue);
                return $"Heals {heal} HP and removes Poison, Frostbite and Blind";
            }
            if (id.Contains("shield_block"))
            {
                int armor = ability.IsRank2 ? StatusEffectController.ShieldWallRank2ArmorBonus : StatusEffectController.ShieldWallArmorBonus;
                string counter = weaponBonus > 0 ? $"1d6 + {weaponBonus}" : "1d6";
                return $"+{armor} AC until your next turn; {counter} counterattack when an adjacent enemy misses";
            }
            if (id.Contains("mana_shield"))
            {
                int charges = ability.IsRank2 ? 2 : 1;
                return $"Absorbs the next {(charges == 1 ? "hit" : charges + " hits")} for up to {TurnsText(ability.EffectDurationTurns)}";
            }
            if (id.Contains("smoke_bomb"))
            {
                return $"Blind for {TurnsText(ability.EffectDurationTurns)} (Disadvantage on attacks)";
            }
            if (id.Contains("shadow_step") || id.Contains("shadowstep"))
            {
                return "Teleport without provoking attacks; Advantage on your next attack";
            }
            if (id.Contains("misty_step"))
            {
                return "Teleport without provoking attacks";
            }
            if (ability.HealsTarget)
            {
                string heal = $"Heals {ability.GetDamageFormula(attributeBonus)} HP";
                return ability.AppliedEffect != StatusEffectType.None ? $"{heal}; {ability.AppliedEffect} for {TurnsText(ability.EffectDurationTurns)}" : heal;
            }
            if (ability.TargetType == AbilityTargetType.Self && ability.DamageDiceCount <= 0 && ability.BaseValue > 0 && !id.Contains("iron_will"))
            {
                string heal = $"Heals {ability.BaseValue} HP";
                return ability.AppliedEffect != StatusEffectType.None ? $"{heal}; {ability.AppliedEffect} for {TurnsText(ability.EffectDurationTurns)}" : heal;
            }
            if (id.Contains("blink"))
            {
                return ability.IsRank2
                    ? "Teleport without provoking attacks; Advantage on your next attack"
                    : "Teleport without provoking attacks";
            }
            if (id.Contains("lockpick"))
            {
                return "Opens locked doors and chests while exploring";
            }

            if (ability.DealsDamage)
            {
                // The blacksmith's upgrade counts for single-target strikes and Retaliation, not for area attacks
                bool usesWeapon = ability.TargetType == AbilityTargetType.SingleTarget || id.Contains("retaliation");
                int bonus = usesWeapon ? Mathf.Max(0, weaponBonus) : 0;
                string bonusStr = bonus > 0 ? $" (incl. +{bonus} Blacksmith)" : "";
                string formula = ability.GetDamageFormula(attributeBonus, bonus);
                if (id.Contains("retaliation")) return $"{formula} Damage to each melee attacker{bonusStr}";
                if (id.Contains("backstab")) return $"{formula} Damage{bonusStr}, +2d6 vs. Blind or after Shadow Step";
                return $"{formula} Damage{bonusStr}";
            }

            return ability.AppliedEffect != StatusEffectType.None
                ? $"{ability.AppliedEffect} for {TurnsText(ability.EffectDurationTurns)}"
                : "No damage";
        }

        private static string TurnsText(int turns)
        {
            turns = Mathf.Max(1, turns);
            return turns == 1 ? "1 turn" : $"{turns} turns";
        }

        #endregion

        private static void LoadThemeSprites()
        {
            if (slotFrameSprite == null)
                slotFrameSprite = UITheme.GetSprite("Assets/UI/Sprites/UI_Fantasy_Slot_Frame.png");
            if (defaultIconSprite == null)
                defaultIconSprite = UITheme.GetSprite("Assets/UI/Sprites/UI_Icon_Sword.png");
        }

        private static Canvas FindCanvas()
        {
            var combatUI = UnityEngine.Object.FindAnyObjectByType<CombatUIController>();
            if (combatUI != null)
            {
                Canvas c = combatUI.GetComponentInParent<Canvas>();
                if (c != null) return c.rootCanvas;
            }
            var hud = UnityEngine.Object.FindAnyObjectByType<PlayerHUD>();
            if (hud != null)
            {
                Canvas c = hud.GetComponentInParent<Canvas>();
                if (c != null) return c.rootCanvas;
            }
            Canvas[] canvases = UnityEngine.Object.FindObjectsByType<Canvas>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            foreach (var c in canvases)
            {
                if (c.isRootCanvas && c.renderMode == RenderMode.ScreenSpaceOverlay) return c;
            }
            return canvases.Length > 0 ? canvases[0] : null;
        }

        private static TMP_Text NewText(string name, Transform parent, float size, Color colour, FontStyles style = FontStyles.Normal)
        {
            GameObject go = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI));
            go.transform.SetParent(parent, false);
            TMP_Text text = go.GetComponent<TMP_Text>();
            text.fontSize = size;
            text.fontStyle = style;
            text.color = colour;
            text.alignment = TextAlignmentOptions.TopLeft;
            text.enableAutoSizing = false;
            text.textWrappingMode = TextWrappingModes.Normal;
            text.overflowMode = TextOverflowModes.Overflow;
            text.raycastTarget = false;
            text.richText = true;
            return text;
        }

        private static void Divider(Transform parent)
        {
            GameObject go = new GameObject("Tooltip_Divider", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(LayoutElement));
            go.transform.SetParent(parent, false);
            LayoutElement le = go.GetComponent<LayoutElement>();
            le.minHeight = le.preferredHeight = 1.5f;
            Image img = go.GetComponent<Image>();
            img.color = DividerColour;
            img.raycastTarget = false;
        }

        private static void EnsureTooltipOverlayExists()
        {
            if (tooltipOverlayInstance != null) return;

            LoadThemeSprites();
            Canvas canvas = FindCanvas();
            if (canvas == null) return;

            // 1. The card: a gold border image with the dark fill inset 2 px behind the content
            GameObject overlay = new GameObject("AbilityTooltipOverlay", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            overlay.transform.SetParent(canvas.transform, false);
            tooltipRect = overlay.GetComponent<RectTransform>();
            tooltipRect.anchorMin = tooltipRect.anchorMax = new Vector2(0.5f, 0.5f);
            tooltipRect.pivot = new Vector2(0.5f, 0f);
            tooltipRect.sizeDelta = new Vector2(CardWidth, 200f);
            // Above every window (the character sheet's canvas sorts at 92)
            Canvas own = overlay.AddComponent<Canvas>();
            own.overrideSorting = true;
            own.sortingOrder = 250;

            Image border = overlay.GetComponent<Image>();
            border.sprite = HudShapes.RoundedSquare;
            border.type = Image.Type.Sliced;
            border.color = CardBorder;
            border.raycastTarget = false;

            GameObject fillGo = new GameObject("Card_Fill", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(LayoutElement));
            fillGo.transform.SetParent(overlay.transform, false);
            fillGo.GetComponent<LayoutElement>().ignoreLayout = true;
            RectTransform fillRect = (RectTransform)fillGo.transform;
            fillRect.anchorMin = Vector2.zero;
            fillRect.anchorMax = Vector2.one;
            fillRect.offsetMin = new Vector2(2f, 2f);
            fillRect.offsetMax = new Vector2(-2f, -2f);
            Image fill = fillGo.GetComponent<Image>();
            fill.sprite = HudShapes.RoundedSquare;
            fill.type = Image.Type.Sliced;
            fill.color = CardFill;
            fill.raycastTarget = false;

            VerticalLayoutGroup mainLayout = overlay.AddComponent<VerticalLayoutGroup>();
            mainLayout.padding = new RectOffset(22, 22, 18, 18);
            mainLayout.spacing = 10f;
            mainLayout.childControlWidth = true;
            mainLayout.childControlHeight = true;
            mainLayout.childForceExpandWidth = true;
            mainLayout.childForceExpandHeight = false;

            ContentSizeFitter csf = overlay.AddComponent<ContentSizeFitter>();
            csf.horizontalFit = ContentSizeFitter.FitMode.Unconstrained;
            csf.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            // 2. Header: framed icon + name / cost column
            GameObject headerRow = new GameObject("Tooltip_Header_Row", typeof(RectTransform), typeof(HorizontalLayoutGroup));
            headerRow.transform.SetParent(overlay.transform, false);
            HorizontalLayoutGroup headerLayout = headerRow.GetComponent<HorizontalLayoutGroup>();
            headerLayout.spacing = 14f;
            headerLayout.childAlignment = TextAnchor.MiddleLeft;
            headerLayout.childControlWidth = true;
            headerLayout.childControlHeight = true;
            headerLayout.childForceExpandWidth = false;
            headerLayout.childForceExpandHeight = false;

            GameObject iconSlot = new GameObject("Ability_Icon_Slot", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(LayoutElement));
            iconSlot.transform.SetParent(headerRow.transform, false);
            LayoutElement slotLE = iconSlot.GetComponent<LayoutElement>();
            slotLE.minWidth = slotLE.preferredWidth = IconSize;
            slotLE.minHeight = slotLE.preferredHeight = IconSize;
            slotLE.flexibleWidth = 0f;
            Image slotImg = iconSlot.GetComponent<Image>();
            if (slotFrameSprite != null)
            {
                slotImg.sprite = slotFrameSprite;
                slotImg.type = Image.Type.Sliced;
                slotImg.color = Color.white;
            }
            else
            {
                slotImg.color = CardBorder;
            }
            slotImg.raycastTarget = false;

            GameObject iconChild = new GameObject("Ability_Icon", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            iconChild.transform.SetParent(iconSlot.transform, false);
            RectTransform iconRect = iconChild.GetComponent<RectTransform>();
            iconRect.anchorMin = Vector2.zero;
            iconRect.anchorMax = Vector2.one;
            iconRect.offsetMin = new Vector2(6f, 6f);
            iconRect.offsetMax = new Vector2(-6f, -6f);
            tooltipIconImage = iconChild.GetComponent<Image>();
            tooltipIconImage.preserveAspect = true;
            tooltipIconImage.raycastTarget = false;

            GameObject titleCol = new GameObject("Title_Column", typeof(RectTransform), typeof(VerticalLayoutGroup), typeof(LayoutElement));
            titleCol.transform.SetParent(headerRow.transform, false);
            LayoutElement colLE = titleCol.GetComponent<LayoutElement>();
            colLE.flexibleWidth = 1f;
            colLE.minWidth = colLE.preferredWidth = CardWidth - 44f - IconSize - 14f;
            VerticalLayoutGroup colLayout = titleCol.GetComponent<VerticalLayoutGroup>();
            colLayout.spacing = 2f;
            colLayout.childAlignment = TextAnchor.MiddleLeft;
            colLayout.childControlWidth = true;
            colLayout.childControlHeight = true;
            colLayout.childForceExpandWidth = true;
            colLayout.childForceExpandHeight = false;

            // The name never wraps: a long one shrinks (down to 20) and only then ends in "..."
            titleText = NewText("Tooltip_Title", titleCol.transform, TitleFontSize, new Color(0.98f, 0.93f, 0.80f, 1f), FontStyles.Bold);
            titleText.textWrappingMode = TextWrappingModes.NoWrap;
            titleText.enableAutoSizing = true;
            titleText.fontSizeMax = TitleFontSize;
            titleText.fontSizeMin = TitleMinFontSize;
            titleText.overflowMode = TextOverflowModes.Ellipsis;
            titleText.characterSpacing = 1f;

            subtitleText = NewText("Tooltip_Subtitle", titleCol.transform, SubtitleFontSize, MutedText);
            subtitleText.textWrappingMode = TextWrappingModes.NoWrap;

            Divider(overlay.transform);

            // 3. What it does, big; then the description
            effectText = NewText("Tooltip_Effect", overlay.transform, EffectFontSize, UITheme.GoldAccent, FontStyles.Bold);
            descriptionText = NewText("Tooltip_Desc", overlay.transform, BodyFontSize, UITheme.ParchmentText);
            descriptionText.lineSpacing = 4f;

            Divider(overlay.transform);

            // 4. Range / Target / Roll / Cooldown
            propertiesText = NewText("Tooltip_Properties", overlay.transform, RowFontSize, new Color(0.86f, 0.83f, 0.76f, 1f));
            propertiesText.lineSpacing = 6f;

            tooltipOverlayInstance = overlay;
            tooltipOverlayInstance.SetActive(false);
        }
    }
}
