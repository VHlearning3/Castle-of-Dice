using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using TMPro;
using CastleOfTheD20.Combat;
using CastleOfTheD20.Core;

namespace CastleOfTheD20.UI
{
    /// <summary>
    /// The A+C HUD layer (Vili, 2026-10-17; mockups konseptit/hud/HUD_AC_*). In a fight the screen shows only
    /// whose turn it is, the hero's own HP ring, the abilities and the target:
    /// 1. Turn_Order (top centre since 2026-11-30): "ROUND n" and a card per living fighter in turn order with portrait and HP bar;
    ///    the one acting is framed gold (hero) or red (enemy).
    /// 2. Turn_Banner (top centre): "YOUR TURN" in gold or "SHADOW WITCH'S TURN" in red, under the boss bar
    ///    when a boss is in the fight (Boss_Bar: name, HP, the King's Stone Form mark at half HP).
    /// 3. Fading_Log (above the action bar): the last three log lines, fading out; the full log is [L].
    /// 4. Menu_Bar (bottom left, always): BAG (I), HERO (C), QUESTS (J), MAP (M), LOG (L).
    /// While a fight runs the hero card, zone banner, quest card, flask slots and enemy card strip step aside
    /// (hidden with a CanvasGroup so they keep updating). While exploring the hero card is the short version.
    /// </summary>
    public class CombatHud : MonoBehaviour
    {
        public const string RailName = "Turn_Order";
        public const string BannerName = "Turn_Banner";
        public const string BossBarName = "Boss_Bar";
        public const string FadingLogName = "Fading_Log";
        public const string MenuBarName = "Menu_Bar";
        public const string HintLineName = "Exploring_Hint";

        public const int MaxRailRows = 6;
        // Turn order across the top centre, BG3 style (Vili, 2026-11-30): "ROUND n", then one card per fighter
        private const float RailWidth = 256f;
        private const float RailRowHeight = 66f;
        public const float RailCardWidth = 116f;
        public const float RailCardHeight = 102f;
        private const float RailCardGap = 6f;
        private const float RailRoundWidth = 84f;
        public const float RailHeight = RailCardHeight + 14f;
        private const float LogLineSeconds = 6f;
        private const float LogFadeSeconds = 1.2f;
        public const float ExploringHeroCardHeight = 136f;

        public static readonly Color HeroGold = new Color(0.96f, 0.80f, 0.40f, 1f);
        public static readonly Color EnemyRed = new Color(0.88f, 0.26f, 0.22f, 1f);

        public static CombatHud Instance { get; private set; }

        private sealed class RailRow
        {
            public GameObject Root;
            public Image Frame;
            public Image Highlight;
            public Image Portrait;
            public Image PortraitRing;
            public TMP_Text Initial;
            public TMP_Text Name;
            public TMP_Text Effects;
            public RectTransform HpFill;
            public Image HpFillImage;
            public CombatUnit Unit;
            public int ShownHp = -1;
            public long EffectSignature = -1;
        }

        private RectTransform canvas;
        private Transform hud;
        private Sprite panelSprite;
        private Sprite frameSprite;

        private RectTransform rail;
        private TMP_Text roundText;
        private readonly List<RailRow> rows = new List<RailRow>(MaxRailRows);
        private readonly List<CombatUnit> railUnits = new List<CombatUnit>(MaxRailRows);
        private CombatUnit shownActive;
        private int shownRound = -1;
        private int shownUnitCount = -1;

        private RectTransform banner;
        private Image bannerBack;
        private Image bannerRim;
        private TMP_Text bannerText;

        private RectTransform bossBar;
        private TMP_Text bossName;
        private TMP_Text bossPhase;
        private RectTransform bossFill;
        private RectTransform bossMark;
        private EnemyUnit shownBoss;
        private int shownBossHp = -1;
        private bool shownStoneForm;

        private RectTransform fadingLog;
        private readonly TMP_Text[] logLines = new TMP_Text[3];
        private readonly float[] logShownAt = new float[3];
        private string lastLogLine;
        private int lastLogCount = -1;

        private RectTransform menuBar;
        private GameObject hintLine;

        private bool? shownCombatMode;
        private bool heroPresent;
        private float nextModeCheck;
        private float nextHeroLookup;
        private readonly System.Text.StringBuilder sb = new System.Text.StringBuilder(64);

        /// <summary>The turn order list (null until built).</summary>
        public RectTransform Rail => rail;

        /// <summary>The menu buttons, bottom left.</summary>
        public RectTransform MenuBar => menuBar;

        /// <summary>"YOUR TURN" / "SKELETON GUARD'S TURN".</summary>
        public TMP_Text BannerText => bannerText;

        /// <summary>Number of fighters listed on the turn order.</summary>
        public int RailCount => railUnits.Count;

        /// <summary>Builds the layer on the canvas that holds <paramref name="playerHud"/> (once).</summary>
        public static CombatHud Ensure(Transform playerHud, Sprite panel, Sprite slotFrame)
        {
            if (playerHud == null) return null;
            CombatHud layer = playerHud.GetComponent<CombatHud>();
            if (layer == null) layer = playerHud.gameObject.AddComponent<CombatHud>();
            layer.Build(playerHud, panel, slotFrame);
            return layer;
        }

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(this);
                return;
            }
            Instance = this;
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        private void Build(Transform playerHud, Sprite panel, Sprite slotFrame)
        {
            hud = playerHud;
            canvas = playerHud.parent as RectTransform;
            if (canvas == null) return;
            panelSprite = panel;
            frameSprite = slotFrame;

            if (rail == null) BuildRail();
            if (banner == null) BuildBanner();
            if (bossBar == null) BuildBossBar();
            if (fadingLog == null) BuildFadingLog();
            if (menuBar == null) BuildMenuBar();
            if (hintLine == null) BuildHintLine();
            shownCombatMode = null;
        }

        #region Building

        private RectTransform Panel(string name, Transform parent, Vector2 anchor, Vector2 pivot, Vector2 position, Vector2 size)
        {
            Transform existing = parent.Find(name);
            GameObject go = existing != null ? existing.gameObject : new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            go.transform.SetParent(parent, false);
            RectTransform rect = (RectTransform)go.transform;
            rect.anchorMin = rect.anchorMax = anchor;
            rect.pivot = pivot;
            rect.anchoredPosition = position;
            rect.sizeDelta = size;
            rect.localScale = Vector3.one;
            Image image = go.GetComponent<Image>();
            if (panelSprite != null)
            {
                image.sprite = panelSprite;
                image.type = Image.Type.Sliced;
                image.color = new Color(1f, 1f, 1f, 0.94f);
            }
            else
            {
                image.color = UITheme.PanelSlate;
            }
            image.raycastTarget = false;
            return rect;
        }

        private static Image Img(string name, Transform parent, Sprite sprite, Color color)
        {
            Transform existing = parent.Find(name);
            GameObject go = existing != null ? existing.gameObject : new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            go.transform.SetParent(parent, false);
            Image image = go.GetComponent<Image>();
            image.sprite = sprite;
            image.color = color;
            image.raycastTarget = false;
            if (sprite != null && sprite.border != Vector4.zero) image.type = Image.Type.Sliced;
            return image;
        }

        private static TMP_Text Txt(string name, Transform parent, float size, Color color, TextAlignmentOptions align)
        {
            Transform existing = parent.Find(name);
            GameObject go = existing != null ? existing.gameObject : new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(TextMeshProUGUI));
            go.transform.SetParent(parent, false);
            TMP_Text text = go.GetComponent<TMP_Text>();
            text.fontSize = size;
            text.color = color;
            text.alignment = align;
            text.raycastTarget = false;
            text.richText = true;
            text.textWrappingMode = TextWrappingModes.NoWrap;
            text.overflowMode = TextOverflowModes.Ellipsis;
            text.margin = Vector4.zero;
            return text;
        }

        private static void Place(RectTransform rect, Vector2 anchor, Vector2 pivot, Vector2 position, Vector2 size)
        {
            rect.anchorMin = rect.anchorMax = anchor;
            rect.pivot = pivot;
            rect.anchoredPosition = position;
            rect.sizeDelta = size;
            rect.localScale = Vector3.one;
        }

        private static void Fill(RectTransform rect, float inset = 0f)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.offsetMin = new Vector2(inset, inset);
            rect.offsetMax = new Vector2(-inset, -inset);
            rect.localScale = Vector3.one;
        }

        private void BuildRail()
        {
            rail = Panel(RailName, canvas, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -14f), new Vector2(400f, RailHeight));
            roundText = Txt("Round_Text", rail, 17f, UITheme.ParchmentText, TextAlignmentOptions.Center);
            roundText.characterSpacing = 3f;
            roundText.fontStyle = FontStyles.Bold;
            roundText.textWrappingMode = TextWrappingModes.Normal;
            roundText.overflowMode = TextOverflowModes.Overflow;
            Place(roundText.rectTransform, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(8f, 0f), new Vector2(RailRoundWidth - 8f, 60f));
            rail.gameObject.SetActive(false);
        }

        private RailRow BuildRailRow(int index)
        {
            RectTransform root = new GameObject("Rail_Row_" + index, typeof(RectTransform)).GetComponent<RectTransform>();
            root.SetParent(rail, false);
            Place(root, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(RailRoundWidth + index * (RailCardWidth + RailCardGap), -7f), new Vector2(RailCardWidth, RailCardHeight));

            RailRow row = new RailRow { Root = root.gameObject };
            row.Highlight = Img("Row_Highlight", root, HudShapes.RoundedSquare, new Color(0.20f, 0.16f, 0.10f, 0.9f));
            Fill(row.Highlight.rectTransform);
            row.Frame = Img("Row_Frame", root, HudShapes.RoundedFrame, HeroGold);
            Fill(row.Frame.rectTransform);

            Image portraitBack = Img("Portrait_Back", root, HudShapes.Disc, new Color(0.12f, 0.10f, 0.10f, 1f));
            Place(portraitBack.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -6f), new Vector2(52f, 52f));
            Image mask = Img("Portrait_Mask", portraitBack.transform, HudShapes.Disc, Color.white);
            Fill(mask.rectTransform, 3f);
            Mask m = mask.gameObject.AddComponent<Mask>();
            m.showMaskGraphic = false;
            row.Portrait = Img("Portrait", mask.transform, null, Color.white);
            row.Portrait.preserveAspect = true;
            Fill(row.Portrait.rectTransform, -4f);
            row.Initial = Txt("Initial", portraitBack.transform, 24f, UITheme.CreamText, TextAlignmentOptions.Center);
            row.Initial.fontStyle = FontStyles.Bold;
            Fill(row.Initial.rectTransform);
            row.PortraitRing = Img("Portrait_Ring", portraitBack.transform, HudShapes.ThinRing, HeroGold);
            Fill(row.PortraitRing.rectTransform);

            row.Name = Txt("Name", root, 18f, UITheme.CreamText, TextAlignmentOptions.MidlineLeft);
            row.Name.fontStyle = FontStyles.Bold;
            row.Name.enableAutoSizing = true;
            row.Name.fontSizeMin = 11f;
            row.Name.fontSizeMax = 15f;
            row.Name.alignment = TextAlignmentOptions.Center;
            Place(row.Name.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -60f), new Vector2(RailCardWidth - 8f, 20f));

            Image track = Img("HP_Track", root, HudShapes.RoundedSquare, new Color(0.04f, 0.03f, 0.04f, 0.95f));
            Place(track.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -82f), new Vector2(RailCardWidth - 18f, 7f));
            row.HpFillImage = Img("HP_Fill", track.transform, HudShapes.RoundedSquare, HeroOrbUI.HealthyGreen);
            row.HpFill = row.HpFillImage.rectTransform;
            Fill(row.HpFill);
            row.HpFill.pivot = new Vector2(0f, 0.5f);

            row.Effects = Txt("Effects", root, 11f, UITheme.SoftText, TextAlignmentOptions.Center);
            Place(row.Effects.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -88f), new Vector2(RailCardWidth - 6f, 14f));
            return row;
        }

        private void BuildBanner()
        {
            banner = Panel(BannerName, canvas, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -16f), new Vector2(320f, 52f));
            bannerBack = banner.GetComponent<Image>();
            bannerRim = Img("Banner_Rim", banner, HudShapes.RoundedFrame, HeroGold);
            Fill(bannerRim.rectTransform, -2f);
            bannerText = Txt("Banner_Text", banner, 26f, HeroGold, TextAlignmentOptions.Center);
            bannerText.characterSpacing = 6f;
            bannerText.fontStyle = FontStyles.Bold;
            Fill(bannerText.rectTransform, 6f);
            banner.gameObject.SetActive(false);
        }

        private void BuildBossBar()
        {
            bossBar = Panel(BossBarName, canvas, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -14f), new Vector2(640f, 66f));
            bossName = Txt("Boss_Name", bossBar, 22f, new Color(1f, 0.62f, 0.50f, 1f), TextAlignmentOptions.MidlineLeft);
            bossName.fontStyle = FontStyles.Bold | FontStyles.SmallCaps;
            Place(bossName.rectTransform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(20f, -6f), new Vector2(360f, 28f));
            bossPhase = Txt("Boss_Phase", bossBar, 15f, UITheme.SoftText, TextAlignmentOptions.MidlineRight);
            Place(bossPhase.rectTransform, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-20f, -8f), new Vector2(260f, 24f));
            Image track = Img("Boss_HP_Track", bossBar, HudShapes.RoundedSquare, new Color(0.04f, 0.03f, 0.04f, 0.95f));
            Place(track.rectTransform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 12f), new Vector2(600f, 14f));
            Image fill = Img("Boss_HP_Fill", track.transform, HudShapes.RoundedSquare, EnemyRed);
            bossFill = fill.rectTransform;
            Fill(bossFill, 1f);
            bossFill.pivot = new Vector2(0f, 0.5f);
            Image mark = Img("Boss_Phase_Mark", track.transform, null, HeroGold);
            bossMark = mark.rectTransform;
            Place(bossMark, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(3f, 22f));
            bossBar.gameObject.SetActive(false);
        }

        private void BuildFadingLog()
        {
            Transform existing = canvas.Find(FadingLogName);
            GameObject go = existing != null ? existing.gameObject : new GameObject(FadingLogName, typeof(RectTransform));
            go.transform.SetParent(canvas, false);
            fadingLog = (RectTransform)go.transform;
            Place(fadingLog, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 196f), new Vector2(980f, 84f));
            for (int i = 0; i < logLines.Length; i++)
            {
                TMP_Text line = Txt("Line_" + i, fadingLog, 19f, UITheme.CreamText, TextAlignmentOptions.Center);
                line.outlineWidth = 0.25f;
                line.outlineColor = new Color32(0, 0, 0, 255);
                Place(line.rectTransform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, i * 27f), new Vector2(980f, 26f));
                line.text = string.Empty;
                logLines[i] = line;
            }
            fadingLog.gameObject.SetActive(false);
        }

        private struct MenuEntry
        {
            public string Name, Label, Key, Icon;
            public UnityEngine.Events.UnityAction Action;
        }

        private void BuildMenuBar()
        {
            Transform existing = canvas.Find(MenuBarName);
            GameObject go = existing != null ? existing.gameObject : new GameObject(MenuBarName, typeof(RectTransform));
            go.transform.SetParent(canvas, false);
            menuBar = (RectTransform)go.transform;
            Place(menuBar, Vector2.zero, Vector2.zero, new Vector2(18f, 16f), new Vector2(6 * 84f + 5 * 8f, 76f));

            MenuEntry[] entries =
            {
                new MenuEntry { Name = "Menu_Bag", Label = "BAG", Key = "I", Icon = "Menu_Bag", Action = InventoryUI.Toggle },
                new MenuEntry { Name = "Menu_Hero", Label = "HERO", Key = "C", Icon = "Menu_Hero", Action = CharacterSheetUI.Toggle },
                new MenuEntry { Name = "Menu_Quests", Label = "QUESTS", Key = "J", Icon = "Menu_Quests", Action = ToggleJournal },
                new MenuEntry { Name = "Menu_Map", Label = "MAP", Key = "M", Icon = "Menu_Map", Action = ToggleMap },
                new MenuEntry { Name = "Menu_Log", Label = "LOG", Key = "L", Icon = "Menu_Log", Action = CombatLogPanel.Toggle },
                // BG3 rests (2026-11-30): short rest, long rest at camp, Scroll of Revivify
                new MenuEntry { Name = "Menu_Rest", Label = "REST", Key = "R", Icon = "Menu_Rest", Action = World.RestMenu.Toggle },
            };
            for (int i = 0; i < entries.Length; i++)
            {
                MenuEntry entry = entries[i];
                Transform found = menuBar.Find(entry.Name);
                GameObject buttonObj = found != null ? found.gameObject : new GameObject(entry.Name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(Button));
                buttonObj.transform.SetParent(menuBar, false);
                Place((RectTransform)buttonObj.transform, Vector2.zero, Vector2.zero, new Vector2(i * 92f, 0f), new Vector2(84f, 72f));
                Image back = buttonObj.GetComponent<Image>();
                back.sprite = HudShapes.RoundedSquare;
                back.type = Image.Type.Sliced;
                back.color = CombatUIController.SlotBackColor;
                back.raycastTarget = true;
                Button button = buttonObj.GetComponent<Button>();
                button.targetGraphic = back;
                button.onClick.RemoveAllListeners();
                button.onClick.AddListener(entry.Action);

                Image frame = Img("Frame", buttonObj.transform, frameSprite, frameSprite != null ? Color.white : Color.clear);
                Fill(frame.rectTransform);
                Image icon = Img("Icon", buttonObj.transform, CombatUIController.HudIcon(entry.Icon), Color.white);
                icon.preserveAspect = true;
                Place(icon.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -7f), new Vector2(40f, 40f));
                icon.enabled = icon.sprite != null;
                TMP_Text label = Txt("Label", buttonObj.transform, 14f, UITheme.GoldAccent, TextAlignmentOptions.Center);
                label.fontStyle = FontStyles.Bold;
                label.characterSpacing = 1f;
                label.text = entry.Label;
                Place(label.rectTransform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 4f), new Vector2(80f, 20f));

                Image keyBack = Img("Key", buttonObj.transform, HudShapes.Disc, new Color(0.08f, 0.07f, 0.09f, 1f));
                Place(keyBack.rectTransform, new Vector2(1f, 1f), new Vector2(0.5f, 0.5f), new Vector2(-6f, -4f), new Vector2(22f, 22f));
                Image keyRing = Img("Ring", keyBack.transform, HudShapes.ThinRing, UITheme.CreamText);
                Fill(keyRing.rectTransform);
                TMP_Text key = Txt("Letter", keyBack.transform, 13f, UITheme.CreamText, TextAlignmentOptions.Center);
                key.fontStyle = FontStyles.Bold;
                key.text = entry.Key;
                Fill(key.rectTransform);
            }
            menuBar.gameObject.SetActive(false);
        }

        private void BuildHintLine()
        {
            RectTransform rect = Panel(HintLineName, canvas, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 18f), new Vector2(640f, 34f));
            Image back = rect.GetComponent<Image>();
            back.color = new Color(1f, 1f, 1f, 0.8f);
            TMP_Text text = Txt("Text", rect, 16f, UITheme.CreamText, TextAlignmentOptions.Center);
            text.text = "Click to walk · click a person or item to use it · Q / E rotate · V sneak";
            Fill(text.rectTransform, 4f);
            hintLine = rect.gameObject;
            hintLine.SetActive(false);
        }

        private static void ToggleJournal()
        {
            QuestJournalUI journal = QuestJournalUI.Instance;
            if (journal == null) return;
            if (journal.IsOpen) journal.Close();
            else journal.Open();
        }

        private static void ToggleMap()
        {
            DungeonMapUIController.Instance?.ToggleMap();
        }

        #endregion

        #region Per-frame update

        private void Update()
        {
            if (canvas == null) return;

            // The hero is looked up twice a second at most (FindAnyObjectByType is not free)
            if (Time.unscaledTime >= nextHeroLookup)
            {
                nextHeroLookup = Time.unscaledTime + 0.5f;
                heroPresent = (PlayerHUD.Instance != null && PlayerHUD.Instance.TrackedPlayer != null) || PlayerHUD.FindHero() != null;
            }
            bool menuOpen = MainMenuController.Instance != null && MainMenuController.Instance.IsMenuOpen;
            TurnManager tm = TurnManager.Instance;
            GameManager gm = GameManager.Instance;
            bool combat = heroPresent && !menuOpen && tm != null && tm.IsCombatActive && gm != null && gm.CurrentMode == GamePlayMode.Combat;

            SetActive(menuBar.gameObject, heroPresent && !menuOpen);
            SetActive(hintLine, heroPresent && !menuOpen && !combat && gm != null && gm.CurrentMode == GamePlayMode.Exploration);

            // Re-assert once a second too: pieces of the old HUD can be rebuilt after a scene load
            if (shownCombatMode != combat || Time.unscaledTime >= nextModeCheck)
            {
                nextModeCheck = Time.unscaledTime + 1f;
                ApplyMode(combat);
            }

            if (combat)
            {
                UpdateRail(tm);
                UpdateBossAndBanner(tm);
            }
            else
            {
                SetActive(rail.gameObject, false);
                SetActive(banner.gameObject, false);
                SetActive(bossBar.gameObject, false);
            }
            UpdateFadingLog(combat);
        }

        private static void SetActive(GameObject go, bool active)
        {
            if (go != null && go.activeSelf != active) go.SetActive(active);
        }

        /// <summary>Hides a piece of the old HUD without disabling it (it keeps its own Update).</summary>
        public static void SetShown(Transform target, bool shown)
        {
            if (target == null) return;
            CanvasGroup group = target.GetComponent<CanvasGroup>();
            if (group == null) group = target.gameObject.AddComponent<CanvasGroup>();
            group.alpha = shown ? 1f : 0f;
            group.blocksRaycasts = shown;
            group.interactable = shown;
        }

        private void ApplyMode(bool combat)
        {
            bool changed = shownCombatMode != combat;
            shownCombatMode = combat;
            Transform heroCard = hud.Find("Hero_Status_Card");
            SetShown(heroCard, !combat);
            SetShown(hud.Find("Zone_Indicator_Banner"), !combat);
            SetShown(hud.Find("Quest_Tracker_Card"), !combat);
            SetShown(hud.Find(HeroStatusBadges.RootName), !combat);
            // The menu bar replaces the old top buttons and the flask slots (the potion is on the card / bar)
            SetShown(hud.Find("Button_Map_Toggle"), false);
            SetShown(hud.Find(InventoryUI.BagButtonName), false);
            // The flask slots fade themselves in and out, so they are shrunk away instead (they still count)
            Transform flasks = PotionQuickBar.Instance != null ? PotionQuickBar.Instance.transform : canvas.Find(PotionQuickBar.BarObjectName);
            if (flasks != null) flasks.localScale = Vector3.zero;

            CombatStatsHUD stats = hud.GetComponent<CombatStatsHUD>();
            if (stats != null)
            {
                stats.EnemyStripEnabled = false; // the target card and the turn order show the enemies now
                if (stats.HeroPanel != null) SetShown(stats.HeroPanel, false); // the hero sheet (C) has these numbers
            }

            // Exploring: the short hero card (name, HP, XP, potion, gold, scrap) with the badges under it
            if (heroCard != null)
            {
                RectTransform cardRect = (RectTransform)heroCard;
                cardRect.sizeDelta = new Vector2(cardRect.sizeDelta.x, ExploringHeroCardHeight);
                Transform badges = hud.Find(HeroStatusBadges.RootName);
                if (badges != null) ((RectTransform)badges).anchoredPosition = new Vector2(24f, -18f - ExploringHeroCardHeight - 8f);
            }

            if (!combat && changed)
            {
                shownActive = null;
                shownRound = -1;
                shownUnitCount = -1;
            }
        }

        private void UpdateRail(TurnManager tm)
        {
            SetActive(rail.gameObject, true);

            // Which fighters are listed: the living ones, in turn order
            IReadOnlyList<CombatUnit> units = tm.ActiveUnits;
            int living = 0;
            for (int i = 0; i < units.Count; i++) if (units[i] != null && units[i].IsAlive) living++;

            if (tm.CurrentActiveUnit != shownActive || tm.TurnCounter != shownRound || living != shownUnitCount)
            {
                shownActive = tm.CurrentActiveUnit;
                shownRound = tm.TurnCounter;
                shownUnitCount = living;
                railUnits.Clear();
                for (int i = 0; i < units.Count && railUnits.Count < MaxRailRows; i++)
                {
                    if (units[i] != null && units[i].IsAlive) railUnits.Add(units[i]);
                }
                roundText.text = "ROUND\n<size=32>" + Mathf.Max(1, tm.TurnCounter) + "</size>";

                while (rows.Count < railUnits.Count) rows.Add(BuildRailRow(rows.Count));
                for (int i = 0; i < rows.Count; i++)
                {
                    bool used = i < railUnits.Count;
                    SetActive(rows[i].Root, used);
                    if (used) WriteRow(rows[i], railUnits[i], railUnits[i] == tm.CurrentActiveUnit);
                }
                rail.sizeDelta = new Vector2(RailRoundWidth + railUnits.Count * (RailCardWidth + RailCardGap) + 4f, RailHeight);
            }

            // HP and effects change on their own
            for (int i = 0; i < railUnits.Count && i < rows.Count; i++)
            {
                RailRow row = rows[i];
                CombatUnit unit = row.Unit;
                if (unit == null) continue;
                if (unit.CurrentHP != row.ShownHp)
                {
                    row.ShownHp = unit.CurrentHP;
                    float ratio = unit.MaxHP > 0 ? Mathf.Clamp01((float)unit.CurrentHP / unit.MaxHP) : 0f;
                    row.HpFill.anchorMax = new Vector2(ratio, 1f);
                    if (unit is PlayerUnit) row.HpFillImage.color = ratio > 0.5f ? HeroOrbUI.HealthyGreen : HeroOrbUI.WoundedRed;
                }
                long signature = CombatStatsHUD.ComputeEffectSignature(unit.StatusEffects);
                if (signature != row.EffectSignature)
                {
                    row.EffectSignature = signature;
                    sb.Length = 0;
                    if (unit.StatusEffects != null) CombatStatsHUD.AppendEffects(sb, unit.StatusEffects);
                    row.Effects.text = sb.ToString();
                }
            }
        }

        private void WriteRow(RailRow row, CombatUnit unit, bool active)
        {
            row.Unit = unit;
            row.ShownHp = -1;
            row.EffectSignature = -1;
            bool isHero = unit is PlayerUnit;
            Color side = isHero ? HeroGold : EnemyRed;

            row.Name.text = isHero ? ShortHeroName(unit.UnitName) : unit.UnitName;
            row.Name.color = active ? UITheme.CreamText : new Color(0.80f, 0.78f, 0.74f, 1f);
            row.Frame.color = side;
            row.Frame.enabled = active;
            row.Highlight.color = active
                ? (isHero ? new Color(0.24f, 0.19f, 0.09f, 0.92f) : new Color(0.30f, 0.09f, 0.08f, 0.92f))
                : new Color(0f, 0f, 0f, 0f);
            row.PortraitRing.color = side;
            row.HpFillImage.color = isHero ? HeroOrbUI.HealthyGreen : EnemyRed;

            Sprite face = PortraitFor(unit);
            row.Portrait.sprite = face;
            row.Portrait.enabled = face != null;
            row.Initial.text = face == null && !string.IsNullOrEmpty(unit.UnitName) ? unit.UnitName.Substring(0, 1) : string.Empty;
        }

        /// <summary>"Sir Roland the Brave" fits the list as "Sir Roland".</summary>
        public static string ShortHeroName(string name)
        {
            if (string.IsNullOrEmpty(name)) return name;
            int the = name.IndexOf(" the ", System.StringComparison.Ordinal);
            if (the > 0) return name.Substring(0, the);
            string[] words = name.Split(' ');
            return words.Length > 2 ? words[0] + " " + words[1] : name;
        }

        /// <summary>The face shown for a fighter: the hero select portrait or a speaker portrait, else null.</summary>
        public static Sprite PortraitFor(CombatUnit unit)
        {
            if (unit == null) return null;
            if (unit is PlayerUnit hero)
            {
                CharacterClassType type = hero.CharacterClass != null ? hero.CharacterClass.ClassType : CharacterClassType.Warrior;
                return HeroOrbUI.PortraitFor(type);
            }
            return Dialogue.DialoguePortraits.For(unit.UnitName);
        }

        /// <summary>True for the four bosses (they get the bar over the turn banner).</summary>
        public static bool IsBoss(CombatUnit unit)
        {
            return unit is Bosses.CursedCommanderBoss || unit is Bosses.ShadowMageMalakorBoss
                || unit is Bosses.GargoyleKingBoss || unit is Bosses.MirrorTwinBoss;
        }

        private void UpdateBossAndBanner(TurnManager tm)
        {
            EnemyUnit boss = null;
            IReadOnlyList<CombatUnit> units = tm.ActiveUnits;
            for (int i = 0; i < units.Count; i++)
            {
                if (units[i] is EnemyUnit enemy && enemy.IsAlive && IsBoss(enemy))
                {
                    boss = enemy;
                    break;
                }
            }

            SetActive(bossBar.gameObject, boss != null);
            if (boss != null)
            {
                Bosses.GargoyleKingBoss king = boss as Bosses.GargoyleKingBoss;
                bool stoneForm = king != null && king.IsStoneFormActive;
                if (boss != shownBoss || boss.CurrentHP != shownBossHp || stoneForm != shownStoneForm)
                {
                    shownBoss = boss;
                    shownBossHp = boss.CurrentHP;
                    shownStoneForm = stoneForm;
                    bossName.text = boss.UnitName;
                    float ratio = boss.MaxHP > 0 ? Mathf.Clamp01((float)boss.CurrentHP / boss.MaxHP) : 0f;
                    bossFill.anchorMax = new Vector2(ratio, 1f);
                    bossMark.gameObject.SetActive(king != null);
                    bossPhase.text = king == null
                        ? $"HP {boss.CurrentHP} / {boss.MaxHP}  ·  AC {boss.ArmorClass}"
                        : stoneForm ? $"Phase 2 · Stone Form  ·  AC {boss.ArmorClass}" : $"Phase 1 · Stone Form at half HP";
                }
            }

            CombatUnit active = tm.CurrentActiveUnit;
            bool heroTurn = active is PlayerUnit;
            SetActive(banner.gameObject, active != null);
            if (active == null) return;
            // Boss bar on top, then the turn order, then the banner (2026-11-30)
            float railTop = boss != null ? -88f : -14f;
            if (rail.anchoredPosition.y != railTop) rail.anchoredPosition = new Vector2(0f, railTop);
            banner.anchoredPosition = new Vector2(0f, railTop - RailHeight - 8f);
            // Party (2026-11-29): with several heroes the banner names whose turn it is
            int heroesFighting = 0;
            IReadOnlyList<CombatUnit> fighters = tm.ActiveUnits;
            for (int i = 0; i < fighters.Count; i++) if (fighters[i] is PlayerUnit) heroesFighting++;
            string text = heroTurn
                ? (heroesFighting > 1 ? ("YOUR TURN · " + CharacterSheetUI.ShortName(active.UnitName)).ToUpperInvariant() : "YOUR TURN")
                : (active.UnitName + "'s turn").ToUpperInvariant();
            if (bannerText.text != text)
            {
                bannerText.text = text;
                Color side = heroTurn ? HeroGold : new Color(1f, 0.55f, 0.48f, 1f);
                bannerText.color = side;
                bannerRim.color = heroTurn ? HeroGold : EnemyRed;
                bannerBack.color = heroTurn ? new Color(1f, 1f, 1f, 0.94f) : new Color(1f, 0.75f, 0.72f, 0.94f);
                banner.sizeDelta = new Vector2(Mathf.Clamp(text.Length * 22f + 70f, 300f, 760f), 52f);
            }
        }

        private void UpdateFadingLog(bool combat)
        {
            CombatUIController ui = CombatUIController.Instance;
            IReadOnlyList<string> history = ui != null ? ui.LogHistory : null;
            float now = Time.unscaledTime;

            if (history != null && history.Count > 0)
            {
                string last = history[history.Count - 1];
                if (!ReferenceEquals(last, lastLogLine) || history.Count != lastLogCount)
                {
                    // Push the newest lines in from the bottom
                    int added = lastLogLine == null ? 1 : CountNew(history, lastLogLine);
                    lastLogLine = last;
                    lastLogCount = history.Count;
                    if (combat)
                    {
                        for (int a = 0; a < Mathf.Min(added, logLines.Length); a++)
                        {
                            for (int i = logLines.Length - 1; i > 0; i--)
                            {
                                logLines[i].text = logLines[i - 1].text;
                                logShownAt[i] = logShownAt[i - 1];
                            }
                        }
                        int start = history.Count - Mathf.Min(added, logLines.Length);
                        for (int i = 0; i < Mathf.Min(added, logLines.Length); i++)
                        {
                            int slot = Mathf.Min(added, logLines.Length) - 1 - i;
                            logLines[slot].text = history[start + i];
                            logShownAt[slot] = now;
                        }
                    }
                }
            }

            bool any = false;
            for (int i = 0; i < logLines.Length; i++)
            {
                float age = now - logShownAt[i];
                float alpha = string.IsNullOrEmpty(logLines[i].text) ? 0f : Mathf.Clamp01(1f - (age - LogLineSeconds) / LogFadeSeconds);
                if (!combat) alpha = Mathf.Min(alpha, Mathf.Clamp01(1f - (age - 2f) / LogFadeSeconds));
                if (alpha <= 0f && !string.IsNullOrEmpty(logLines[i].text)) logLines[i].text = string.Empty;
                // Older lines are a little dimmer
                Color c = logLines[i].color;
                float target = alpha * (i == 0 ? 1f : 0.75f);
                if (!Mathf.Approximately(c.a, target))
                {
                    c.a = target;
                    logLines[i].color = c;
                }
                any |= alpha > 0f;
            }
            SetActive(fadingLog.gameObject, any);
        }

        private static int CountNew(IReadOnlyList<string> history, string previousLast)
        {
            for (int i = history.Count - 1; i >= 0; i--)
            {
                if (ReferenceEquals(history[i], previousLast)) return history.Count - 1 - i;
            }
            return history.Count;
        }

        #endregion
    }
}
