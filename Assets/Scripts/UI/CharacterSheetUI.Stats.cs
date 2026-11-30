using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using TMPro;
using CastleOfTheD20.Combat;
using CastleOfTheD20.Core;
using CastleOfTheD20.Data;

namespace CastleOfTheD20.UI
{
    /// <summary>
    /// The Stats page's picture part, BG3 style (Vili, 2026-11-30): HP / AC / Speed / Initiative / Attack / Save DC
    /// as pills, the six attributes as tiles (score big, modifier under it, a gold edge on the class's proficient
    /// saves) and the abilities as icons that show the same card as the combat bar. The actions list stays text
    /// under it.
    /// </summary>
    public partial class CharacterSheetUI
    {
        public const float StatsBlockHeight = 272f;
        private const float InnerWidth = PanelWidth - 48f;

        private static readonly Color TileFill = new Color(0.07f, 0.06f, 0.05f, 0.96f);
        private static readonly Color TileEdge = new Color(0.40f, 0.32f, 0.20f, 1f);
        private static readonly Color TileGold = new Color(0.98f, 0.80f, 0.30f, 1f);

        private RectTransform statsBlock;
        private RectTransform pageView;
        private readonly TMP_Text[] pillTexts = new TMP_Text[6];
        private readonly TMP_Text[] tileScores = new TMP_Text[6];
        private readonly TMP_Text[] tileMods = new TMP_Text[6];
        private readonly Image[] tileEdges = new Image[6];
        private readonly List<GameObject> abilityIcons = new List<GameObject>();
        private RectTransform abilityRow;

        /// <summary>Tests: the Stats page's picture block.</summary>
        public RectTransform StatsBlock => statsBlock;

        private void BuildStatsBlock(RectTransform panel, RectTransform view)
        {
            pageView = view;
            statsBlock = Rect("Stats_Block", panel, new Vector2(InnerWidth, StatsBlockHeight), Vector2.zero);
            TopLeft(statsBlock, new Vector2(24f, -176f));

            // 1. Pills: two rows of three
            float pillW = (InnerWidth - 16f) / 3f;
            for (int i = 0; i < 6; i++)
            {
                RectTransform pill = Rect("Pill_" + i, statsBlock, new Vector2(pillW, 32f), Vector2.zero);
                TopLeft(pill, new Vector2((i % 3) * (pillW + 8f), -(i / 3) * 40f));
                Image back = pill.gameObject.AddComponent<Image>();
                back.sprite = HudShapes.RoundedSquare;
                back.type = Image.Type.Sliced;
                back.pixelsPerUnitMultiplier = 3f;
                back.color = new Color(0.12f, 0.10f, 0.08f, 1f);
                back.raycastTarget = false;
                TMP_Text text = Text("Text", pill, string.Empty, 17f, UITheme.CreamText, Vector2.zero, new Vector2(pillW, 32f));
                text.alignment = TextAlignmentOptions.Center;
                pillTexts[i] = text;
            }

            // 2. Attribute tiles
            float tileW = (InnerWidth - 5f * 8f) / 6f;
            for (int i = 0; i < 6; i++)
            {
                RectTransform tile = Rect("Attr_" + (HeroAttribute)i, statsBlock, new Vector2(tileW, 96f), Vector2.zero);
                TopLeft(tile, new Vector2(i * (tileW + 8f), -88f));
                Image edge = tile.gameObject.AddComponent<Image>();
                edge.sprite = HudShapes.RoundedSquare;
                edge.type = Image.Type.Sliced;
                edge.pixelsPerUnitMultiplier = 2f;
                edge.raycastTarget = false;
                tileEdges[i] = edge;
                RectTransform fill = Rect("Fill", tile, Vector2.zero, Vector2.zero);
                fill.anchorMin = Vector2.zero;
                fill.anchorMax = Vector2.one;
                fill.offsetMin = new Vector2(2f, 2f);
                fill.offsetMax = new Vector2(-2f, -2f);
                Image fillImage = fill.gameObject.AddComponent<Image>();
                fillImage.sprite = HudShapes.RoundedSquare;
                fillImage.type = Image.Type.Sliced;
                fillImage.pixelsPerUnitMultiplier = 2f;
                fillImage.color = TileFill;
                fillImage.raycastTarget = false;

                TMP_Text abbr = Text("Abbr", tile, HeroAttributes.GetShortName((HeroAttribute)i), 13f, new Color(0.70f, 0.66f, 0.58f, 1f), new Vector2(0f, 33f), new Vector2(tileW, 18f));
                abbr.fontStyle = FontStyles.Bold;
                abbr.characterSpacing = 2f;
                tileScores[i] = Text("Score", tile, string.Empty, 28f, UITheme.CreamText, new Vector2(0f, 8f), new Vector2(tileW, 34f));
                tileScores[i].fontStyle = FontStyles.Bold;
                tileMods[i] = Text("Mod", tile, string.Empty, 15f, UITheme.GoldAccent, new Vector2(0f, -27f), new Vector2(tileW, 36f));
                tileMods[i].lineSpacing = -10f;
            }

            // 3. Abilities as icons
            TMP_Text head = Text("Abilities_Title", statsBlock, "ABILITIES", 13f, new Color(0.70f, 0.66f, 0.58f, 1f), Vector2.zero, new Vector2(200f, 18f));
            head.fontStyle = FontStyles.Bold;
            head.characterSpacing = 3f;
            head.alignment = TextAlignmentOptions.Left;
            TopLeft(head.rectTransform, new Vector2(0f, -194f));
            abilityRow = Rect("Ability_Icons", statsBlock, new Vector2(InnerWidth, 54f), Vector2.zero);
            TopLeft(abilityRow, new Vector2(0f, -214f));
        }

        /// <summary>Tests: what the pills and tiles say, one per line.</summary>
        private string StatsBlockText()
        {
            var sb = new System.Text.StringBuilder(256);
            for (int i = 0; i < pillTexts.Length; i++) if (pillTexts[i] != null) sb.Append(pillTexts[i].text).Append('\n');
            for (int i = 0; i < tileScores.Length; i++)
            {
                if (tileScores[i] == null) continue;
                sb.Append(HeroAttributes.GetShortName((HeroAttribute)i)).Append(' ').Append(tileScores[i].text).Append(' ').Append(tileMods[i].text).Append('\n');
            }
            return sb.ToString();
        }

        private void RefreshStatsBlock(PlayerUnit hero)
        {
            bool stats = tab == Tab.Stats;
            statsBlock.gameObject.SetActive(stats);
            pageView.offsetMax = new Vector2(-20f, stats ? -176f - StatsBlockHeight - 8f : -174f);
            if (!stats || hero == null) return;

            const string L = "<color=#C9A86A>";
            int dex = HeroAttributes.GetModifier(hero, HeroAttribute.Dexterity);
            pillTexts[0].text = $"{L}HP</color>  <b>{hero.CurrentHP}/{hero.MaxHP}</b>";
            pillTexts[1].text = $"{L}AC</color>  <b>{hero.ArmorClass}</b>";
            pillTexts[2].text = $"{L}Speed</color>  <b>{hero.MovementRange}</b>";
            pillTexts[3].text = $"{L}Initiative</color>  <b>{Signed(dex)}</b>";
            pillTexts[4].text = $"{L}Attack</color>  <b>{Signed(HeroAttributes.GetAttackBonus(hero))}</b>";
            pillTexts[5].text = $"{L}Save DC</color>  <b>{HeroAttributes.GetSaveDC(hero)}</b>";

            CharacterClassType classType = hero.CharacterClass != null ? hero.CharacterClass.ClassType : CharacterClassType.Warrior;
            HeroAttribute primary = HeroAttributes.GetPrimaryAttribute(classType);
            for (int i = 0; i < 6; i++)
            {
                HeroAttribute attribute = (HeroAttribute)i;
                int mod = HeroAttributes.GetModifier(hero, attribute);
                bool prof = HeroAttributes.IsSaveProficient(classType, attribute);
                tileScores[i].text = HeroAttributes.GetScore(mod).ToString();
                tileScores[i].color = attribute == primary ? UITheme.GoldAccent : UITheme.CreamText;
                tileMods[i].text = $"{Signed(mod)}\n<size=11><color=#A4B7D1>save {Signed(HeroAttributes.GetSaveBonus(hero, attribute))}</color></size>";
                tileEdges[i].color = prof ? TileGold : TileEdge;
            }

            for (int i = 0; i < abilityIcons.Count; i++) if (abilityIcons[i] != null) Destroy(abilityIcons[i]);
            abilityIcons.Clear();
            int count = hero.ActiveAbilities.Count;
            for (int i = 0; i < count; i++)
            {
                AbilitySO ability = hero.ActiveAbilities[i];
                if (ability == null) continue;
                abilityIcons.Add(AbilityIcon(ability, hero, i, false));
            }
            AbilitySO fifth = hero.CharacterClass != null ? hero.CharacterClass.Level4Ability : null;
            if (fifth != null && count < 5) abilityIcons.Add(AbilityIcon(fifth, hero, count, true));
        }

        private GameObject AbilityIcon(AbilitySO ability, PlayerUnit hero, int index, bool locked)
        {
            RectTransform cell = Rect("Ability_" + index, abilityRow, new Vector2(52f, 52f), Vector2.zero);
            TopLeft(cell, new Vector2(index * 60f, 0f));
            Image edge = cell.gameObject.AddComponent<Image>();
            edge.sprite = HudShapes.RoundedSquare;
            edge.type = Image.Type.Sliced;
            edge.pixelsPerUnitMultiplier = 2f;
            edge.color = locked ? new Color(0.25f, 0.25f, 0.27f, 1f) : TileEdge;
            RectTransform pic = Rect("Icon", cell, Vector2.zero, Vector2.zero);
            pic.anchorMin = Vector2.zero;
            pic.anchorMax = Vector2.one;
            pic.offsetMin = new Vector2(4f, 4f);
            pic.offsetMax = new Vector2(-4f, -4f);
            Image icon = pic.gameObject.AddComponent<Image>();
            icon.sprite = ability.AbilityIcon;
            icon.preserveAspect = true;
            icon.raycastTarget = false;
            icon.color = locked ? new Color(0.45f, 0.45f, 0.48f, 0.7f) : Color.white;
            if (locked)
            {
                TMP_Text lv = Text("Locked", cell, "LV " + PlayerUnit.FifthAbilityLevel, 13f, UITheme.CreamText, Vector2.zero, new Vector2(52f, 52f));
                lv.fontStyle = FontStyles.Bold;
                lv.alignment = TextAlignmentOptions.Bottom;
            }
            SheetAbilityHover hover = cell.gameObject.AddComponent<SheetAbilityHover>();
            hover.Ability = ability;
            hover.Hero = hero;
            return cell.gameObject;
        }
    }

    /// <summary>Shows the ability card over a character-sheet icon.</summary>
    public class SheetAbilityHover : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
    {
        public AbilitySO Ability;
        public PlayerUnit Hero;

        public void OnPointerEnter(PointerEventData eventData)
        {
            AbilityTooltipUI.ShowTooltipFor(Ability, Hero, transform as RectTransform);
        }

        public void OnPointerExit(PointerEventData eventData)
        {
            AbilityTooltipUI.HideTooltip();
        }

        private void OnDisable()
        {
            AbilityTooltipUI.HideTooltip();
        }
    }
}
