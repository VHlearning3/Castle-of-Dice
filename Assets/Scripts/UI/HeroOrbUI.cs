using UnityEngine;
using UnityEngine.UI;
using TMPro;
using CastleOfTheD20.Combat;
using CastleOfTheD20.Core;

namespace CastleOfTheD20.UI
{
    /// <summary>
    /// The hero's round portrait at the left end of the combat bar (A+C HUD, Vili 2026-10-17): an HP ring that is
    /// green above half and red below, "24 / 30" under it and the Armor Class on a gold badge. Values are
    /// compared as integers every frame and the texts rebuilt only when one changes.
    /// </summary>
    public class HeroOrbUI : MonoBehaviour
    {
        public const string OrbName = "Hero_Orb";
        public const float OrbSize = 136f;

        public static readonly Color HealthyGreen = new Color(0.38f, 0.80f, 0.36f, 1f);
        public static readonly Color WoundedRed = new Color(0.88f, 0.22f, 0.18f, 1f);

        private Image ring;
        private Image portrait;
        private TMP_Text hpText;
        private TMP_Text acText;
        private PlayerUnit hero;
        private int shownHp = -1, shownMax = -1, shownAc = -1;
        private CharacterClassType shownClass = (CharacterClassType)(-1);
        private float nextLookup;

        /// <summary>"24 / 30" under the portrait.</summary>
        public TMP_Text HpText => hpText;

        /// <summary>The Armor Class on the badge.</summary>
        public TMP_Text AcText => acText;

        /// <summary>The HP ring (fill amount = HP / max HP).</summary>
        public Image Ring => ring;

        /// <summary>Finds or builds the portrait under <paramref name="bar"/>.</summary>
        public static HeroOrbUI Ensure(Transform bar)
        {
            if (bar == null) return null;
            Transform existing = bar.Find(OrbName);
            GameObject go = existing != null ? existing.gameObject : new GameObject(OrbName, typeof(RectTransform));
            go.transform.SetParent(bar, false);
            RectTransform rect = (RectTransform)go.transform;
            rect.anchorMin = rect.anchorMax = new Vector2(0f, 0.5f);
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = new Vector2(76f, 10f);
            rect.sizeDelta = new Vector2(OrbSize, OrbSize);
            rect.localScale = Vector3.one;
            // Over the tray (the click shield is the bar's first child)
            go.transform.SetSiblingIndex(Mathf.Min(1, bar.childCount - 1));

            HeroOrbUI orb = go.GetComponent<HeroOrbUI>();

            if (orb == null) orb = go.AddComponent<HeroOrbUI>();
            orb.Build();
            return orb;
        }

        private void Build()
        {
            if (ring != null) return;

            Image back = Shape("Orb_Back", transform, HudShapes.Disc, new Color(0.10f, 0.08f, 0.08f, 1f), 0f);
            back.raycastTarget = true; // clicks on the portrait never reach the grid

            Image maskImage = Shape("Orb_Mask", transform, HudShapes.Disc, Color.white, 12f);
            Mask mask = maskImage.GetComponent<Mask>();
            if (mask == null) mask = maskImage.gameObject.AddComponent<Mask>();
            mask.showMaskGraphic = false;
            portrait = Shape("Orb_Portrait", maskImage.transform, null, Color.white, -6f);
            portrait.preserveAspect = true;

            Shape("Orb_Ring_Track", transform, HudShapes.Ring, new Color(0.05f, 0.04f, 0.04f, 0.95f), 0f);
            ring = Shape("Orb_Ring", transform, HudShapes.Ring, HealthyGreen, 0f);
            ring.type = Image.Type.Filled;
            ring.fillMethod = Image.FillMethod.Radial360;
            ring.fillOrigin = (int)Image.Origin360.Top;
            ring.fillClockwise = false;

            // AC badge, top right
            Image badge = Shape("Orb_AC_Badge", transform, HudShapes.Disc, new Color(0.86f, 0.66f, 0.26f, 1f), 0f);
            RectTransform badgeRect = badge.rectTransform;
            badgeRect.anchorMin = badgeRect.anchorMax = new Vector2(1f, 1f);
            badgeRect.pivot = new Vector2(0.5f, 0.5f);
            badgeRect.anchoredPosition = new Vector2(-14f, -14f);
            badgeRect.sizeDelta = new Vector2(44f, 44f);
            Shape("Orb_AC_Rim", badge.transform, HudShapes.ThinRing, new Color(0.30f, 0.18f, 0.06f, 1f), 0f);
            acText = Label("Orb_AC_Text", badge.transform, 19f, new Color(0.18f, 0.10f, 0.03f, 1f));

            // HP numbers, under the ring
            Image pill = Shape("Orb_HP_Pill", transform, HudShapes.RoundedSquare, new Color(0.09f, 0.08f, 0.10f, 0.97f), 0f);
            pill.type = Image.Type.Sliced;
            RectTransform pillRect = pill.rectTransform;
            pillRect.anchorMin = pillRect.anchorMax = new Vector2(0.5f, 0f);
            pillRect.pivot = new Vector2(0.5f, 0.5f);
            pillRect.anchoredPosition = new Vector2(0f, 2f);
            pillRect.sizeDelta = new Vector2(96f, 28f);
            hpText = Label("Orb_HP_Text", pill.transform, 18f, UITheme.CreamText);
        }

        private static Image Shape(string name, Transform parent, Sprite sprite, Color color, float inset)
        {
            Transform existing = parent.Find(name);
            GameObject go = existing != null ? existing.gameObject : new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            go.transform.SetParent(parent, false);
            RectTransform rect = (RectTransform)go.transform;
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.offsetMin = new Vector2(inset, inset);
            rect.offsetMax = new Vector2(-inset, -inset);
            rect.localScale = Vector3.one;
            Image image = go.GetComponent<Image>();
            image.sprite = sprite;
            image.color = color;
            image.raycastTarget = false;
            return image;
        }

        private static TMP_Text Label(string name, Transform parent, float size, Color color)
        {
            Transform existing = parent.Find(name);
            GameObject go = existing != null ? existing.gameObject : new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(TextMeshProUGUI));
            go.transform.SetParent(parent, false);
            RectTransform rect = (RectTransform)go.transform;
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
            TMP_Text text = go.GetComponent<TMP_Text>();
            text.fontSize = size;
            text.fontStyle = FontStyles.Bold;
            text.color = color;
            text.alignment = TextAlignmentOptions.Center;
            text.raycastTarget = false;
            text.textWrappingMode = TextWrappingModes.NoWrap;
            return text;
        }

        /// <summary>The portrait shown for a class (the hero select pictures).</summary>
        public static Sprite PortraitFor(CharacterClassType classType)
        {
            return Resources.Load<Sprite>("HeroPortraits/" + classType);
        }

        private void Update()
        {
            if (hero == null && Time.unscaledTime >= nextLookup)
            {
                nextLookup = Time.unscaledTime + 0.5f;
                hero = PlayerHUD.Instance != null && PlayerHUD.Instance.TrackedPlayer != null ? PlayerHUD.Instance.TrackedPlayer : PlayerHUD.FindHero();
            }
            if (hero == null) return;

            // Party (2026-11-29): in a fight the orb shows the hero whose turn it is
            TurnManager tm = TurnManager.Instance;
            PlayerUnit shown = tm != null && tm.IsCombatActive && tm.CurrentActiveUnit is PlayerUnit turnHero && turnHero != null ? turnHero : hero;
            Refresh(shown);
        }

        /// <summary>Shows <paramref name="player"/>'s HP, AC and portrait (only what changed).</summary>
        public void Refresh(PlayerUnit player)
        {
            if (player == null || ring == null) return;
            int hp = player.CurrentHP, max = player.MaxHP, ac = player.ArmorClass;
            CharacterClassType classType = player.CharacterClass != null ? player.CharacterClass.ClassType : CharacterClassType.Warrior;

            if (hp != shownHp || max != shownMax)
            {
                shownHp = hp;
                shownMax = max;
                float ratio = max > 0 ? Mathf.Clamp01((float)hp / max) : 0f;
                ring.fillAmount = ratio;
                ring.color = ratio > 0.5f ? HealthyGreen : WoundedRed;
                hpText.text = $"{hp} / {max}";
            }
            if (ac != shownAc)
            {
                shownAc = ac;
                acText.text = ac.ToString();
            }
            if (classType != shownClass)
            {
                shownClass = classType;
                portrait.sprite = PortraitFor(classType);
                portrait.enabled = portrait.sprite != null;
            }
        }
    }
}
