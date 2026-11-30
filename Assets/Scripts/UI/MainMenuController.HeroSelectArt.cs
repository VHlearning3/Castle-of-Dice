using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using TMPro;
using CastleOfTheD20.Core;
using CastleOfTheD20.Data;

namespace CastleOfTheD20.UI
{
    /// <summary>
    /// Choose Your Hero painted from the concept art (Vili, 2026-11-30, Konseptit/"Uusi character selection ruutu.jpg"),
    /// built the same way as the title screen: the picture fills the screen and everything that changes is drawn on
    /// it at runtime in the picture's own pixels (2752x1536, top-left origin), so it follows any window size.
    ///
    /// Only the frame of a card comes from the art (Resources/UI/HeroSelect_Card.png). Number, portrait, name, role,
    /// line and the PICK plate are filled in per hero, so a hero's picture is changed by replacing
    /// <c>Assets/Resources/HeroPortraits/&lt;ClassType&gt;.png</c> (any size, the middle is cropped to the window).
    /// The background has room for ten cards (two rows of five); the eleventh hero needs a new background.
    /// </summary>
    public partial class MainMenuController
    {
        public const string HeroSelectArtResource = "UI/HeroSelect_Background";
        public const string HeroSelectCardResource = "UI/HeroSelect_Card";
        public const string HeroSelectPickResource = "UI/HeroSelect_Pick";
        public const string HeroSelectLeaderResource = "UI/HeroSelect_Leader";
        public const string HeroSelectCompanionResource = "UI/HeroSelect_Companion";
        public const string HeroSelectDifficultyResource = "UI/HeroSelect_DifficultySelected";

        /// <summary>The concept picture's size; every position below is measured on it.</summary>
        public static readonly Vector2 HeroSelectArtSize = new Vector2(2752f, 1536f);
        public const int HeroSelectArtSlots = 10;

        // Card slots of the picture
        private static readonly float[] ArtCardX = { 560f, 891f, 1224f, 1556f, 1888f };
        private static readonly float[] ArtCardY = { 177f, 707f };
        private static readonly float[] ArtCardH = { 494f, 505f };
        private const float ArtCardW = 306f;
        // Inside a card, on the 306x494 card picture
        private static readonly Rect CardNumberRect = Rect.MinMaxRect(9f, 9f, 53f, 53f);
        private static readonly Rect CardPortraitRect = Rect.MinMaxRect(76f, 4f, 228f, 163f);
        private static readonly Rect CardPlateRect = Rect.MinMaxRect(30f, 390f, 278f, 466f);
        private const float CardTextLeft = 16f, CardTextRight = 290f, CardNameTop = 174f;
        // Difficulty plates (centres), Back / Begin plates
        private static readonly float[] ArtDifficultyX = { 1224f, 1458f, 1691f };
        private static readonly Rect BackArea = Rect.MinMaxRect(950f, 1425f, 1315f, 1515f);
        private static readonly Rect BeginArea = Rect.MinMaxRect(1440f, 1422f, 1810f, 1515f);

        private static readonly Color ArtCream = new Color(0.96f, 0.88f, 0.68f, 1f);
        private static readonly Color ArtGold = new Color(0.93f, 0.72f, 0.36f, 1f);
        private static readonly Color ArtLeaderGlow = new Color(1f, 0.78f, 0.25f, 0.95f);
        private static readonly Color ArtCompanionGlow = new Color(0.45f, 0.72f, 1f, 0.9f);

        /// <summary>Line on each card (role, description) for every hero.</summary>
        private static readonly Dictionary<CharacterClassType, string[]> ArtCardTexts = new Dictionary<CharacterClassType, string[]>
        {
            { CharacterClassType.Warrior, new[] { "WARRIOR", "High HP & AC. Frontline swordmaster." } },
            { CharacterClassType.Mage, new[] { "MAGE", "Devastating fireball area damage (3x3). Teleportation." } },
            { CharacterClassType.Rogue, new[] { "ROGUE", "Critical puncture damage, Smoke Bomb and lockpicking." } },
        };

        private RectTransform heroSelectArtSpace;
        private readonly List<GameObject> artCardGlows = new List<GameObject>(12);
        private readonly Button[] artDifficultyButtons = new Button[3];
        private TextMeshProUGUI artDifficultyDescription;
        private Sprite artPickSprite, artLeaderSprite, artCompanionSprite;
        private static readonly Dictionary<string, Sprite> s_croppedPortraits = new Dictionary<string, Sprite>();

        /// <summary>Whether Choose Your Hero uses the painted concept art (false = the old text layout).</summary>
        public bool HeroSelectUsesArt => heroSelectArtSpace != null;

        /// <summary>The picture-space root of the painted Choose Your Hero (cards, difficulty, Back, Begin).</summary>
        public RectTransform HeroSelectArtSpace => heroSelectArtSpace;

        /// <summary>
        /// Builds the painted Choose Your Hero into <paramref name="panel"/> (once) with a card for every hero in
        /// <see cref="pickerHeroes"/>. False when the art is missing or there are more heroes than painted slots.
        /// </summary>
        private bool TryBuildArtPicker(Transform panel)
        {
            if (heroSelectArtSpace != null && heroSelectArtSpace.IsChildOf(panel))
            {
                HideOldLayout(panel);
                pickerCards.Clear();
                for (int i = 0; i < pickerHeroes.Count; i++) pickerCards.Add(heroSelectArtSpace.Find(CardName(pickerHeroes[i].ClassType)));
                RefreshArtDifficulty();
                return true;
            }
            if (pickerHeroes.Count == 0 || pickerHeroes.Count > HeroSelectArtSlots) return false;
            Sprite art = Resources.Load<Sprite>(HeroSelectArtResource);
            Sprite cardSprite = Resources.Load<Sprite>(HeroSelectCardResource);
            artPickSprite = Resources.Load<Sprite>(HeroSelectPickResource);
            artLeaderSprite = Resources.Load<Sprite>(HeroSelectLeaderResource);
            artCompanionSprite = Resources.Load<Sprite>(HeroSelectCompanionResource);
            if (art == null || cardSprite == null || artPickSprite == null) return false;

            HideOldLayout(panel);
            Image panelBg = panel.GetComponent<Image>();
            if (panelBg != null) panelBg.color = Color.black;

            GameObject artObj = new GameObject("HeroSelect_Art", typeof(RectTransform), typeof(Image), typeof(AspectRatioFitter), typeof(ArtSpaceScaler));
            artObj.transform.SetParent(panel, false);
            Stretch((RectTransform)artObj.transform);
            Image artImg = artObj.GetComponent<Image>();
            artImg.sprite = art;
            artImg.raycastTarget = true;
            AspectRatioFitter fitter = artObj.GetComponent<AspectRatioFitter>();
            fitter.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent;
            fitter.aspectRatio = HeroSelectArtSize.x / HeroSelectArtSize.y;

            GameObject spaceObj = new GameObject("Art_Space", typeof(RectTransform));
            spaceObj.transform.SetParent(artObj.transform, false);
            heroSelectArtSpace = (RectTransform)spaceObj.transform;
            heroSelectArtSpace.anchorMin = heroSelectArtSpace.anchorMax = new Vector2(0.5f, 0.5f);
            heroSelectArtSpace.pivot = new Vector2(0.5f, 0.5f);
            heroSelectArtSpace.anchoredPosition = Vector2.zero;
            artObj.GetComponent<ArtSpaceScaler>().Configure(heroSelectArtSpace, HeroSelectArtSize);

            // Party status replaces the painted subtitle ("Pick the hero who leads, then two companions.")
            partyStatusText = ArtText(heroSelectArtSpace, "Party_Status", Rect.MinMaxRect(700f, 116f, 2052f, 168f), 34f, ArtCream, FontStyles.Normal);

            pickerCards.Clear();
            artCardGlows.Clear();
            for (int i = 0; i < pickerHeroes.Count; i++)
            {
                CharacterClassSO cls = pickerHeroes[i];
                Rect slot = ArtCardSlot(i);
                GameObject glow = new GameObject(CardName(cls.ClassType) + "_Glow", typeof(RectTransform), typeof(Image));
                glow.transform.SetParent(heroSelectArtSpace, false);
                PlaceArt((RectTransform)glow.transform, new Rect(slot.x - 22f, slot.y - 22f, slot.width + 44f, slot.height + 44f));
                Image glowImg = glow.GetComponent<Image>();
                glowImg.sprite = GlowSprite();
                glowImg.type = Image.Type.Sliced;
                glowImg.raycastTarget = false;
                glow.SetActive(false);
                artCardGlows.Add(glow);

                CharacterClassSO captured = cls;
                Transform card = BuildArtCard(heroSelectArtSpace, cls, i, slot, cardSprite, () => PickHero(captured));
                pickerCards.Add(card);
            }

            BuildArtDifficulty(heroSelectArtSpace);
            ArtButtonPx(heroSelectArtSpace, "Back_Btn", "Back", BackArea).onClick.AddListener(CloseClassSelection);
            beginAdventureButton = ArtButtonPx(heroSelectArtSpace, "Begin_Btn", "Begin Adventure", BeginArea);
            beginAdventureButton.onClick.AddListener(BeginPickedAdventure);
            return true;
        }

        /// <summary>The old layout stays in the panel (hidden) so nothing that looks it up breaks.</summary>
        private static void HideOldLayout(Transform panel)
        {
            for (int i = 0; i < panel.childCount; i++)
            {
                Transform child = panel.GetChild(i);
                child.gameObject.SetActive(child.name == "HeroSelect_Art");
            }
        }

        /// <summary>Rect (picture pixels, top-left origin) of card slot <paramref name="index"/>.</summary>
        public static Rect ArtCardSlot(int index)
        {
            int row = Mathf.Clamp(index / 5, 0, ArtCardY.Length - 1);
            return new Rect(ArtCardX[index % 5], ArtCardY[row], ArtCardW, ArtCardH[row]);
        }

        private Transform BuildArtCard(Transform parent, CharacterClassSO cls, int index, Rect slot, Sprite cardSprite, UnityEngine.Events.UnityAction onPick)
        {
            GameObject card = new GameObject(CardName(cls.ClassType), typeof(RectTransform), typeof(Image), typeof(Button));
            card.transform.SetParent(parent, false);
            PlaceArt((RectTransform)card.transform, slot);
            Image img = card.GetComponent<Image>();
            img.sprite = cardSprite;
            Button btn = card.GetComponent<Button>();
            btn.targetGraphic = img;
            ColorBlock cb = btn.colors;
            cb.normalColor = new Color(0.9f, 0.9f, 0.9f, 1f);
            cb.highlightedColor = Color.white;
            cb.selectedColor = new Color(0.9f, 0.9f, 0.9f, 1f);
            cb.pressedColor = new Color(0.75f, 0.75f, 0.75f, 1f);
            btn.colors = cb;
            NoNavigation(btn);
            btn.onClick.AddListener(onPick);

            // Children use the 306x494 card picture's pixels, stretched with the card (row two is a little taller)
            float sy = slot.height / 494f;
            Rect Scaled(Rect r) => Rect.MinMaxRect(r.xMin, r.yMin * sy, r.xMax, r.yMax * sy);

            TextMeshProUGUI number = ArtText(card.transform, "Number", Scaled(CardNumberRect), 34f, new Color(0.98f, 0.9f, 0.66f), FontStyles.Bold);
            number.text = (index + 1).ToString();

            GameObject portrait = new GameObject("Hero_Portrait", typeof(RectTransform), typeof(Image));
            portrait.transform.SetParent(card.transform, false);
            Rect pr = Scaled(CardPortraitRect);
            PlaceArt((RectTransform)portrait.transform, pr);
            Image pImg = portrait.GetComponent<Image>();
            pImg.sprite = CroppedPortrait(cls.ClassType.ToString(), pr.width / pr.height);
            pImg.color = pImg.sprite != null ? Color.white : new Color(0f, 0f, 0f, 0f);
            pImg.raycastTarget = true;   // a click on the portrait picks the hero, like the card

            string role = cls.ClassType.ToString().ToUpperInvariant();
            string line = cls.BackgroundLore;
            if (ArtCardTexts.TryGetValue(cls.ClassType, out string[] t) || CardTexts.TryGetValue(cls.ClassType, out t)) { role = t[0]; line = t[1]; }

            // Name (one or two lines), role under it, the line lower down like on the painted cards
            TextMeshProUGUI name = ArtText(card.transform, "HeroName", Rect.MinMaxRect(CardTextLeft, 0f, CardTextRight, 10f), 24f, Color.white, FontStyles.Bold);
            name.characterSpacing = -3f;
            name.text = cls.CharacterName;
            name.textWrappingMode = TextWrappingModes.Normal;
            name.lineSpacing = -12f;
            float nameH = Mathf.Max(34f, name.GetPreferredValues(cls.CharacterName, CardTextRight - CardTextLeft, 0f).y);
            float top = CardNameTop * sy;
            PlaceArt((RectTransform)name.transform, Rect.MinMaxRect(CardTextLeft, top, CardTextRight, top + nameH));
            AddShadow(name);

            float roleTop = top + nameH + 4f;
            TextMeshProUGUI roleText = ArtText(card.transform, "Role", Rect.MinMaxRect(CardTextLeft, roleTop, CardTextRight, roleTop + 32f), 24f, ArtGold, FontStyles.Bold);
            roleText.text = "[" + role + "]";
            AddShadow(roleText);

            float descTop = Mathf.Max(roleTop + 70f, 286f * sy);
            TextMeshProUGUI desc = ArtText(card.transform, "Desc", Rect.MinMaxRect(CardTextLeft + 4f, descTop, CardTextRight - 4f, CardPlateRect.yMin * sy - 6f), 20f, new Color(0.93f, 0.9f, 0.84f), FontStyles.Normal);
            desc.text = line;
            desc.textWrappingMode = TextWrappingModes.Normal;
            desc.alignment = TextAlignmentOptions.Top;
            AddShadow(desc);

            GameObject plate = new GameObject("SelectBtn", typeof(RectTransform), typeof(Image), typeof(Button));
            plate.transform.SetParent(card.transform, false);
            PlaceArt((RectTransform)plate.transform, Scaled(CardPlateRect));
            Image plateImg = plate.GetComponent<Image>();
            plateImg.sprite = artPickSprite;
            Button plateBtn = plate.GetComponent<Button>();
            plateBtn.targetGraphic = plateImg;
            plateBtn.colors = cb;
            NoNavigation(plateBtn);
            plateBtn.onClick.AddListener(onPick);
            TextMeshProUGUI label = ArtText(plate.transform, "Label", Rect.MinMaxRect(20f, 8f, 228f, 68f), 32f, new Color(0.95f, 0.86f, 0.62f), FontStyles.Bold);
            label.text = "PICK";
            label.characterSpacing = 4f;
            AddShadow(label);
            return card.transform;
        }

        private void BuildArtDifficulty(Transform parent)
        {
            Sprite selected = Resources.Load<Sprite>(HeroSelectDifficultyResource);
            for (int i = 0; i < 3; i++)
            {
                DifficultyLevel level = (DifficultyLevel)i;
                float cx = ArtDifficultyX[i];
                Button btn = ArtButtonPx(parent, "Difficulty_" + DifficultySettings.GetLabel(level), DifficultySettings.GetLabel(level),
                    Rect.MinMaxRect(cx - 112f, 1224f, cx + 112f, 1288f));
                btn.onClick.AddListener(() => SelectDifficulty(level));

                // The glowing orange plate of the art, shown on the chosen difficulty
                GameObject sel = new GameObject("Selected", typeof(RectTransform), typeof(Image));
                sel.transform.SetParent(btn.transform, false);
                sel.transform.SetAsFirstSibling();
                PlaceArt((RectTransform)sel.transform, new Rect(-17f, -26f, 258f, 114f));
                Image selImg = sel.GetComponent<Image>();
                selImg.sprite = selected;
                selImg.raycastTarget = false;
                if (selected == null) selImg.color = new Color(0.85f, 0.45f, 0.15f, 0.5f);

                TextMeshProUGUI label = btn.transform.Find("Label").GetComponent<TextMeshProUGUI>();
                PlaceArt((RectTransform)label.transform, new Rect(0f, 4f, 224f, 56f));
                label.fontSize = 32f;
                label.fontStyle = FontStyles.Bold;
                label.alignment = TextAlignmentOptions.Center;
                label.characterSpacing = 3f;
                label.text = DifficultySettings.GetLabel(level).ToUpperInvariant();
                label.alpha = 1f;
                AddShadow(label);
                artDifficultyButtons[i] = btn;
            }
            artDifficultyDescription = ArtText(parent, "Difficulty_Description", Rect.MinMaxRect(980f, 1302f, 1780f, 1352f), 27f, ArtCream, FontStyles.Normal);
            RefreshArtDifficulty();
        }

        private void RefreshArtDifficulty()
        {
            for (int i = 0; i < artDifficultyButtons.Length; i++)
            {
                Button btn = artDifficultyButtons[i];
                if (btn == null) continue;
                bool on = (int)selectedDifficulty == i;
                Transform sel = btn.transform.Find("Selected");
                if (sel != null) sel.gameObject.SetActive(on);
                TextMeshProUGUI label = btn.transform.Find("Label")?.GetComponent<TextMeshProUGUI>();
                if (label != null) label.color = on ? new Color(1f, 0.93f, 0.75f) : new Color(0.86f, 0.8f, 0.7f);
            }
            if (artDifficultyDescription != null)
                artDifficultyDescription.text = $"{DifficultySettings.GetLabel(selectedDifficulty)}: {DifficultySettings.GetDescription(selectedDifficulty)}";
        }

        /// <summary>Plate colour, label and glow of every card after a pick.</summary>
        private void RefreshArtCards()
        {
            for (int i = 0; i < pickerCards.Count && i < pickerHeroes.Count; i++)
            {
                Transform card = pickerCards[i];
                if (card == null) continue;
                int pick = partyPicks.IndexOf(pickerHeroes[i]);
                Transform plate = card.Find("SelectBtn");
                if (plate != null)
                {
                    Image img = plate.GetComponent<Image>();
                    img.sprite = pick == 0 && artLeaderSprite != null ? artLeaderSprite : pick > 0 && artCompanionSprite != null ? artCompanionSprite : artPickSprite;
                    TextMeshProUGUI label = plate.Find("Label")?.GetComponent<TextMeshProUGUI>();
                    if (label != null)
                    {
                        label.text = pick == 0 ? "LEADER" : pick > 0 ? "COMPANION" : "PICK";
                        label.fontSize = pick > 0 ? 26f : 32f;
                        label.color = pick >= 0 ? new Color(1f, 0.97f, 0.88f) : new Color(0.95f, 0.86f, 0.62f);
                    }
                }
                if (i < artCardGlows.Count && artCardGlows[i] != null)
                {
                    artCardGlows[i].SetActive(pick >= 0);
                    artCardGlows[i].GetComponent<Image>().color = pick == 0 ? ArtLeaderGlow : ArtCompanionGlow;
                }
            }
        }

        /// <summary>
        /// The hero's portrait (Resources/HeroPortraits/&lt;hero&gt;) cropped from the middle to <paramref name="aspect"/>,
        /// with a thin edge trimmed so a frame painted into the picture does not double the card's own frame.
        /// </summary>
        public static Sprite CroppedPortrait(string hero, float aspect)
        {
            string key = hero + "@" + aspect.ToString("0.000");
            if (s_croppedPortraits.TryGetValue(key, out Sprite cached) && cached != null) return cached;
            Sprite src = Resources.Load<Sprite>(HeroPortraitFolder + hero);
            if (src == null) return null;
            Rect r = src.textureRect;
            float trim = Mathf.Round(Mathf.Min(r.width, r.height) * 0.03f);
            r = Rect.MinMaxRect(r.xMin + trim, r.yMin + trim, r.xMax - trim, r.yMax - trim);
            if (r.width / r.height > aspect)
            {
                float w = r.height * aspect;
                r = new Rect(r.x + (r.width - w) * 0.5f, r.y, w, r.height);
            }
            else
            {
                float h = r.width / aspect;
                r = new Rect(r.x, r.y + (r.height - h) * 0.6f, r.width, h);   // keep a little more of the top (faces)
            }
            Sprite s = Sprite.Create(src.texture, r, new Vector2(0.5f, 0.5f), src.pixelsPerUnit);
            s.name = hero + "_Card";
            s_croppedPortraits[key] = s;
            return s;
        }

        /// <summary>Like <see cref="ArtButton"/>, placed in picture pixels inside the art space.</summary>
        private static Button ArtButtonPx(Transform parent, string name, string label, Rect px)
        {
            Button btn = ArtButton(parent, name, label, new Rect(0f, 0f, 1f, 1f));
            PlaceArt((RectTransform)btn.transform, px);
            return btn;
        }

        /// <summary>Places a child at a picture-pixel rect (top-left origin) of its parent.</summary>
        private static void PlaceArt(RectTransform rt, Rect px)
        {
            rt.anchorMin = rt.anchorMax = new Vector2(0f, 1f);
            rt.pivot = new Vector2(0f, 1f);
            rt.anchoredPosition = new Vector2(px.x, -px.y);
            rt.sizeDelta = new Vector2(px.width, px.height);
        }

        private static TextMeshProUGUI ArtText(Transform parent, string name, Rect px, float size, Color color, FontStyles style)
        {
            GameObject obj = new GameObject(name, typeof(RectTransform));
            obj.transform.SetParent(parent, false);
            PlaceArt((RectTransform)obj.transform, px);
            TextMeshProUGUI tmp = obj.AddComponent<TextMeshProUGUI>();
            tmp.fontSize = size;
            tmp.fontStyle = style;
            tmp.color = color;
            tmp.alignment = TextAlignmentOptions.Center;
            tmp.textWrappingMode = TextWrappingModes.NoWrap;
            tmp.overflowMode = TextOverflowModes.Overflow;
            tmp.raycastTarget = false;
            return tmp;
        }

        private static Material s_shadowedFont;

        /// <summary>A soft dark underlay so the text reads on the painted leather like in the concept (one shared material).</summary>
        private static void AddShadow(TextMeshProUGUI tmp)
        {
            if (tmp.font == null) return;
            if (s_shadowedFont == null || s_shadowedFont.mainTexture != tmp.font.material.mainTexture)
            {
                s_shadowedFont = new Material(tmp.font.material) { name = "HeroSelect_TextShadow" };
                s_shadowedFont.EnableKeyword("UNDERLAY_ON");
                s_shadowedFont.SetColor("_UnderlayColor", new Color(0f, 0f, 0f, 0.8f));
                s_shadowedFont.SetFloat("_UnderlayOffsetX", 0.6f);
                s_shadowedFont.SetFloat("_UnderlayOffsetY", -0.6f);
                s_shadowedFont.SetFloat("_UnderlaySoftness", 0.4f);
                s_shadowedFont.SetFloat("_UnderlayDilate", 0.15f);
            }
            tmp.fontSharedMaterial = s_shadowedFont;
        }

        private static void NoNavigation(Selectable s)
        {
            Navigation nav = s.navigation;
            nav.mode = Navigation.Mode.None;
            s.navigation = nav;
        }
    }
}
