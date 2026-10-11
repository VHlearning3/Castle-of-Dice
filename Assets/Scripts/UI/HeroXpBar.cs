using UnityEngine;
using UnityEngine.UI;
using TMPro;
using CastleOfTheD20.Core;
using CastleOfTheD20.Combat;
using CastleOfTheD20.Data;

namespace CastleOfTheD20.UI
{
    /// <summary>
    /// The thin experience bar under the HP bar in the Hero_Status_Card (Vili, 2026-10-12): it fills towards the
    /// next level and reads "XP 120 / 400". Built in code by <see cref="PlayerHUD"/>; the text is rebuilt only
    /// when the XP or the level changes.
    /// </summary>
    public class HeroXpBar : MonoBehaviour
    {
        public const string BarName = "XP_Bar";

        /// <summary>Top of the bar inside the hero card (the HP bar ends just above it).</summary>
        public const float Top = -77f;

        /// <summary>Bar height.</summary>
        public const float Height = 13f;

        [SerializeField] private RectTransform fillRect;
        [SerializeField] private TMP_Text label;

        private int shownXp = -1;
        private int shownLevel = -1;

        /// <summary>The bar's text as shown (tests and screenshots).</summary>
        public string LabelText => label != null ? label.text : string.Empty;

        /// <summary>How full the bar is towards the next level (0..1).</summary>
        public float Fill => fillRect != null ? fillRect.anchorMax.x : 0f;

        /// <summary>Finds or builds the bar under <paramref name="heroCard"/>.</summary>
        public static HeroXpBar Ensure(RectTransform heroCard, Sprite trackSprite)
        {
            if (heroCard == null) return null;

            Transform existing = heroCard.Find(BarName);
            GameObject barObj = existing != null ? existing.gameObject
                : new GameObject(BarName, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            barObj.transform.SetParent(heroCard, false);

            RectTransform rect = (RectTransform)barObj.transform;
            rect.anchorMin = new Vector2(0f, 1f);
            rect.anchorMax = new Vector2(0f, 1f);
            rect.pivot = new Vector2(0f, 1f);
            rect.anchoredPosition = new Vector2(92f, Top);
            rect.sizeDelta = new Vector2(350f, Height);

            Image track = barObj.GetComponent<Image>();
            if (trackSprite != null)
            {
                track.sprite = trackSprite;
                track.type = Image.Type.Sliced;
                track.color = new Color(0.75f, 0.78f, 0.86f, 1f);
            }
            else
            {
                track.color = new Color(0.06f, 0.07f, 0.10f, 0.95f);
            }
            track.raycastTarget = false;

            HeroXpBar bar = barObj.GetComponent<HeroXpBar>();
            if (bar == null) bar = barObj.AddComponent<HeroXpBar>();
            bar.Build(rect);
            return bar;
        }

        private void Build(RectTransform rect)
        {
            Transform fillTr = rect.Find("XP_Fill");
            GameObject fillObj = fillTr != null ? fillTr.gameObject
                : new GameObject("XP_Fill", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            fillObj.transform.SetParent(rect, false);
            fillRect = (RectTransform)fillObj.transform;
            fillRect.anchorMin = Vector2.zero;
            fillRect.anchorMax = new Vector2(0f, 1f);
            fillRect.pivot = new Vector2(0f, 0.5f);
            fillRect.offsetMin = new Vector2(2f, 2f);
            fillRect.offsetMax = new Vector2(-2f, -2f);
            Image fill = fillObj.GetComponent<Image>();
            fill.color = new Color(0.36f, 0.66f, 0.98f, 1f); // arcane blue, apart from the ruby HP bar
            fill.raycastTarget = false;

            Transform textTr = rect.Find("XP_Text");
            GameObject textObj = textTr != null ? textTr.gameObject
                : new GameObject("XP_Text", typeof(RectTransform), typeof(CanvasRenderer), typeof(TextMeshProUGUI));
            textObj.transform.SetParent(rect, false);
            RectTransform textRect = (RectTransform)textObj.transform;
            textRect.anchorMin = Vector2.zero;
            textRect.anchorMax = Vector2.one;
            textRect.offsetMin = Vector2.zero;
            textRect.offsetMax = Vector2.zero;
            label = textObj.GetComponent<TMP_Text>();
            label.fontSize = 10.5f;
            label.fontStyle = FontStyles.Bold;
            label.alignment = TextAlignmentOptions.Center;
            label.color = Color.white;
            label.raycastTarget = false;
            label.textWrappingMode = TextWrappingModes.NoWrap;
            label.overflowMode = TextOverflowModes.Overflow;

            shownXp = -1;
            Refresh();
        }

        private void Update()
        {
            Refresh();
        }

        /// <summary>Redraws the bar when the hero's XP or level changed.</summary>
        public void Refresh()
        {
            PlayerDataSO data = PlayerDataSO.Session;
            if (data == null) return;

            int xp = data.Experience;
            int level = data.CurrentLevel;
            if (xp == shownXp && level == shownLevel) return;
            shownXp = xp;
            shownLevel = level;

            float fill;
            if (level >= PlayerUnit.MaxLevel)
            {
                fill = 1f;
                if (label != null) label.text = $"XP {xp}  (max level)";
            }
            else
            {
                int from = ExperienceTable.XpForLevel(level);
                int to = ExperienceTable.XpForLevel(level + 1);
                fill = to > from ? Mathf.Clamp01((xp - from) / (float)(to - from)) : 0f;
                if (label != null) label.text = $"XP {xp} / {to}";
            }

            if (fillRect != null) fillRect.anchorMax = new Vector2(fill, 1f);
        }
    }
}
