using System.Text;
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
    /// The D&D character sheet (C), Vili 2026-10-06: the six attributes with their scores, modifiers and saving
    /// throws, every skill (trained ones marked), attack bonus and save DC, the abilities with what they cost,
    /// worn magic items and features (Death's Door, Inspiration, the rogue's Expertise and Cunning Action).
    /// Built in code like the bag; it can be opened while exploring and in a fight.
    /// </summary>
    public partial class CharacterSheetUI : MonoBehaviour
    {
        public static CharacterSheetUI Instance { get; private set; }

        /// <summary>Key that opens and closes the sheet.</summary>
        public const KeyCode SheetKey = KeyCode.C;

        private const float PanelWidth = CombatLogPanel.PanelWidth;

        private GameObject modalRoot;
        private TMP_Text titleText;
        private TMP_Text subtitleText;
        private TMP_Text bodyText;
        private Image dimmer;
        private readonly Image[] tabBacks = new Image[3];
        // Party (2026-11-29): one button per party member above the page tabs
        private readonly Image[] heroBacks = new Image[3];
        private readonly GameObject[] heroButtons = new GameObject[3];
        private readonly Image[] heroPictures = new Image[3];
        private readonly TMP_Text[] heroLabels = new TMP_Text[3];
        private readonly CharacterClassType[] heroSlotClasses = new CharacterClassType[3];
        private Tab tab = Tab.Stats;
        private PlayerUnit shownHero;

        /// <summary>The three pages of the sheet (A+C HUD, Vili 2026-10-13).</summary>
        public enum Tab { Stats, SkillsAndLevel, Features }

        /// <summary>The page on show.</summary>
        public Tab CurrentTab => tab;

        /// <summary>The text of the page on show.</summary>
        /// <summary>The page's words: on the Stats page the pills and attribute tiles first, then the text.</summary>
        public string BodyText => (bodyText != null && tab == Tab.Stats ? StatsBlockText() + "\n" : string.Empty)
            + (bodyText != null ? bodyText.text : string.Empty);
        private bool isBuilt;
        private int openedFrame;
        private int closedFrame = -1;
        private bool disabledExplorationInput;

        /// <summary>Whether the sheet is on screen.</summary>
        public static bool IsOpen => Instance != null && Instance.modalRoot != null && Instance.modalRoot.activeSelf;

        /// <summary>True on the frame the sheet closed with Esc (so Esc does not also open the pause menu).</summary>
        public static bool UsesEscape => IsOpen || (Instance != null && Instance.closedFrame == Time.frameCount);

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void CreateOnStart()
        {
            EnsureInstance();
        }

        /// <summary>The sheet's host object (created on demand, kept across scenes).</summary>
        public static CharacterSheetUI EnsureInstance()
        {
            if (Instance == null)
            {
                GameObject root = new GameObject("CharacterSheetUI");
                if (Application.isPlaying) DontDestroyOnLoad(root);
                Instance = root.AddComponent<CharacterSheetUI>();
            }
            Instance.BuildUI();
            return Instance;
        }

        /// <summary>Opens or closes the sheet.</summary>
        public static void Toggle()
        {
            CharacterSheetUI ui = EnsureInstance();
            if (IsOpen) ui.Close();
            else ui.Open();
        }

        public bool Open()
        {
            BuildUI();
            if (IsOpen) return true;
            PlayerUnit hero = Party.Acting; // in a fight, the hero whose turn it is
            if (hero == null || !CanOpenNow()) return false;

            Refresh(hero);
            GameManager gm = GameManager.Instance;
            disabledExplorationInput = gm == null || gm.CurrentMode == GamePlayMode.Exploration;
            // A side panel on the right: in a fight the grid, the turn order and the bar stay usable
            dimmer.color = new Color(0f, 0f, 0f, disabledExplorationInput ? 0.35f : 0f);
            dimmer.raycastTarget = disabledExplorationInput;
            modalRoot.SetActive(true);
            openedFrame = Time.frameCount;
            if (disabledExplorationInput) GameInput.SetExplorationInputEnabled(false);
            SFXManager.Instance?.PlaySFX(SFXClipType.ButtonClick, Vector3.zero);
            return true;
        }

        public void Close()
        {
            if (!IsOpen) return;
            closedFrame = Time.frameCount;
            modalRoot.SetActive(false);
            if (disabledExplorationInput) GameInput.SetExplorationInputEnabled(true);
            disabledExplorationInput = false;
        }

        private static bool CanOpenNow()
        {
            if (Dialogue.DialogueController.Instance != null && Dialogue.DialogueController.Instance.IsInDialogue) return false;
            if (StoryPanelUI.IsOpen || LockpickMinigameUI.IsOpen || TomeShelfMinigameUI.IsOpen || World.ClassQuestMinigames.AnyOpen || InventoryUI.IsOpen) return false;
            if (ShopUIController.Instance != null && ShopUIController.Instance.IsShopOpen) return false;
            if (DungeonMapUIController.Instance != null && DungeonMapUIController.Instance.IsMapOpen) return false;
            if (LevelUpUIController.Instance != null && LevelUpUIController.Instance.IsModalOpen) return false;
            if (MainMenuController.Instance != null && MainMenuController.Instance.IsMenuOpen) return false;
            return true;
        }

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
        }

        private void OnDestroy()
        {
            if (Instance != this) return;
            if (IsOpen && disabledExplorationInput) GameInput.SetExplorationInputEnabled(true);
            Instance = null;
        }

        private void Update()
        {
            if (IsOpen)
            {
                if (Time.frameCount == openedFrame) return;
                if (GameInput.GetKeyDown(SheetKey) || GameInput.GetKeyDown(KeyCode.Escape)) Close();
                return;
            }

            if (GameInput.GetKeyDown(SheetKey)) Open();
        }

        #region Content

        /// <summary>"XP 120 / 400 for level 3", or the total at the top level (Vili, 2026-10-12).</summary>
        public static string ExperienceLine(int level)
        {
            return ExperienceLine(level, PlayerDataSO.Session);
        }

        /// <summary>The XP line of <paramref name="hero"/>, read from that hero's own progression store.</summary>
        public static string ExperienceLine(PlayerUnit hero)
        {
            return ExperienceLine(hero != null ? hero.Level : 1, hero != null ? hero.OwnProgression : PlayerDataSO.Session);
        }

        private static string ExperienceLine(int level, PlayerDataSO data)
        {
            int xp = data != null ? data.Experience : 0;
            if (level >= PlayerUnit.MaxLevel) return $"XP {xp} (max level)";
            return $"XP {xp} / {ExperienceTable.XpForLevel(level + 1)} for level {level + 1}";
        }

        /// <summary>Fills the sheet from <paramref name="hero"/>.</summary>
        public void Refresh(PlayerUnit hero)
        {
            BuildUI();
            RebindHeroButtons();
            if (hero == null) return;

            CharacterClassType classType = hero.CharacterClass != null ? hero.CharacterClass.ClassType : CharacterClassType.Warrior;
            shownHero = hero;
            titleText.text = hero.UnitName;
            subtitleText.text = $"{classType}  •  Level {hero.Level}  •  Proficiency +{HeroAttributes.GetProficiencyBonus(hero)}";
            switch (tab)
            {
                case Tab.SkillsAndLevel:
                    bodyText.text = BuildLevelText(hero) + "\n" + BuildSkillsText(hero);
                    break;
                case Tab.Features:
                    bodyText.text = BuildFeaturesText(hero);
                    break;
                default:
                    // The pills, attribute tiles and ability icons above carry the numbers (2026-11-30)
                    bodyText.text = BuildAbilitiesText(hero);
                    break;
            }
            RefreshStatsBlock(hero);
            for (int i = 0; i < tabBacks.Length; i++)
            {
                if (tabBacks[i] != null) tabBacks[i].color = (int)tab == i ? new Color(0.55f, 0.42f, 0.14f, 1f) : new Color(0.10f, 0.09f, 0.12f, 0.95f);
            }
            for (int i = 0; i < heroButtons.Length; i++)
            {
                if (heroButtons[i] == null) continue;
                PlayerUnit member = PartyFrameUI.HeroFor(heroSlotClasses[i]);
                heroButtons[i].SetActive(member != null);
                if (heroBacks[i] != null) heroBacks[i].color = member == hero ? new Color(0.55f, 0.42f, 0.14f, 1f) : new Color(0.10f, 0.09f, 0.12f, 0.95f);
            }
        }

        /// <summary>Shows the sheet of the party member of <paramref name="classType"/>.</summary>
        public void ShowHero(CharacterClassType classType)
        {
            PlayerUnit member = PartyFrameUI.HeroFor(classType);
            if (member != null) Refresh(member);
        }

        /// <summary>The hero whose sheet is on show.</summary>
        public PlayerUnit ShownHero => shownHero;

        /// <summary>Tests: the hero class the party button <paramref name="index"/> shows.</summary>
        public CharacterClassType HeroButtonClass(int index) => heroSlotClasses[index];

        /// <summary>Tests: the name on the party button <paramref name="index"/>.</summary>
        public string HeroButtonLabel(int index) => heroLabels[index] != null ? heroLabels[index].text : string.Empty;

        /// <summary>
        /// Points the party buttons at the party that travels now (2026-11-30: the sheet is built when the game
        /// starts, before a picked party or Bram's crew is read, so the buttons used to stay Roland, Elisa, Sylvaine).
        /// </summary>
        private void RebindHeroButtons()
        {
            for (int i = 0; i < heroButtons.Length; i++)
            {
                if (heroButtons[i] == null) continue;
                CharacterClassType memberType = World.PartySwitch.SlotClass(i);
                if (heroSlotClasses[i] == memberType && heroLabels[i] != null && heroLabels[i].text.Length > 0) continue;
                heroSlotClasses[i] = memberType;
                heroButtons[i].name = "Hero_" + memberType;
                if (heroPictures[i] != null) heroPictures[i].sprite = HeroOrbUI.PortraitFor(memberType);
                CharacterClassSO memberClass = Data.HeroRosterSO.Find(memberType);
                if (heroLabels[i] != null) heroLabels[i].text = memberClass != null ? ShortName(memberClass.CharacterName) : memberType.ToString();
            }
        }

        /// <summary>HP, AC, speed, initiative, attack bonus and save DC in one line.</summary>
        public static string BuildStatsLine(PlayerUnit hero)
        {
            int dex = HeroAttributes.GetModifier(hero, HeroAttribute.Dexterity);
            return $"<color=#D1AD59>HP</color> {hero.CurrentHP}/{hero.MaxHP}     " +
                   $"<color=#D1AD59>AC</color> {hero.ArmorClass}     " +
                   $"<color=#D1AD59>Speed</color> {hero.MovementRange} tiles     " +
                   $"<color=#D1AD59>Initiative</color> {Signed(dex)}     " +
                   $"<color=#D1AD59>Attack</color> {Signed(HeroAttributes.GetAttackBonus(hero))}     " +
                   $"<color=#D1AD59>Save DC</color> {HeroAttributes.GetSaveDC(hero)}";
        }

        /// <summary>"STR 16 (+3)   Save +5 ●" for each attribute (● = proficient save).</summary>
        public static string BuildAttributesText(PlayerUnit hero)
        {
            StringBuilder sb = new StringBuilder(512);
            sb.Append("<color=#F6D578><b>ATTRIBUTES</b></color>\n<size=15><color=#8A93A3>score (modifier) · saving throw</color></size>\n\n");
            CharacterClassType classType = hero.CharacterClass != null ? hero.CharacterClass.ClassType : CharacterClassType.Warrior;
            HeroAttribute primary = HeroAttributes.GetPrimaryAttribute(classType);
            for (int i = 0; i < 6; i++)
            {
                HeroAttribute attribute = (HeroAttribute)i;
                int mod = HeroAttributes.GetModifier(hero, attribute);
                bool saveProf = HeroAttributes.IsSaveProficient(classType, attribute);
                string name = HeroAttributes.GetShortName(attribute);
                sb.Append(attribute == primary ? "<color=#F6D578>" : "<color=#FFF5D9>").Append("<b>").Append(name).Append("</b></color>  ")
                  .Append(HeroAttributes.GetScore(mod)).Append(" (").Append(Signed(mod)).Append(")")
                  .Append("     <color=#A4B7D1>Save ").Append(Signed(HeroAttributes.GetSaveBonus(hero, attribute))).Append("</color>")
                  .Append(saveProf ? " <color=#8FD18F>•</color>" : " <color=#4B5160>·</color>")
                  .Append('\n');
            }
            sb.Append("\n<size=15><color=#8A93A3>• proficient save   gold: your class's main attribute</color></size>");
            return sb.ToString();
        }

        /// <summary>Every skill with its bonus; trained skills are marked, Expertise twice.</summary>
        public static string BuildSkillsText(PlayerUnit hero)
        {
            StringBuilder sb = new StringBuilder(1024);
            sb.Append("<color=#F6D578><b>SKILLS</b></color>\n<size=15><color=#8A93A3>• trained (+proficiency)   •• expertise (x2)</color></size>\n\n");
            CharacterClassType classType = hero.CharacterClass != null ? hero.CharacterClass.ClassType : CharacterClassType.Warrior;
            for (int i = 0; i < HeroAttributes.SkillCount; i++)
            {
                HeroSkill skill = (HeroSkill)i;
                bool trained = HeroAttributes.IsProficient(classType, skill);
                bool expert = HeroAttributes.HasExpertise(classType, skill);
                string marker = expert ? "<color=#F6D578>••</color>" : trained ? "<color=#8FD18F>•</color>" : "<color=#4B5160>·</color>";
                sb.Append(marker).Append(' ')
                  .Append(trained ? "<color=#FFF5D9>" : "<color=#B8BCC6>").Append(HeroAttributes.GetSkillName(skill)).Append("</color>")
                  .Append(" <size=14><color=#8A93A3>(").Append(HeroAttributes.GetShortName(HeroAttributes.GetSkillAttribute(skill))).Append(")</color></size>  ")
                  .Append("<b>").Append(Signed(HeroAttributes.GetSkillBonus(hero, skill))).Append("</b>\n");
            }
            return sb.ToString();
        }

        /// <summary>Abilities with their cost, worn items and features (all three tabs' worth, kept for the tests).</summary>
        public static string BuildActionsText(PlayerUnit hero)
        {
            return BuildAbilitiesText(hero) + "\n" + BuildFeaturesText(hero);
        }

        /// <summary>What the hero can do on a turn: each ability with its cost, then the basic actions.</summary>
        public static string BuildAbilitiesText(PlayerUnit hero)
        {
            StringBuilder sb = new StringBuilder(1024);
            sb.Append("<color=#F6D578><b>ACTIONS</b></color>\n<size=15><color=#8A93A3>each turn: a move, an action, a bonus action; a reaction each round</color></size>\n\n");
            for (int i = 0; i < hero.ActiveAbilities.Count; i++)
            {
                AbilitySO ability = hero.ActiveAbilities[i];
                if (ability == null) continue;
                ActionCost cost = ActionEconomy.GetCost(ability);
                int cooldown = AbilityCooldowns.GetCooldownTurns(ability);
                sb.Append("<b>").Append(ability.AbilityName).Append("</b>  <color=")
                  .Append(cost == ActionCost.BonusAction ? "#F39A33" : "#8FD18F").Append('>').Append(ActionEconomy.CostLabel(cost)).Append("</color>");
                if (CombatRules.TryGetSave(ability, out HeroAttribute save, out _))
                {
                    sb.Append("  <size=15><color=#A4B7D1>").Append(HeroAttributes.GetShortName(save)).Append(" save</color></size>");
                }
                if (cooldown > 0) sb.Append("  <size=15><color=#8A93A3>cooldown ").Append(cooldown).Append("</color></size>");
                sb.Append('\n');
            }
            AbilitySO fifth = hero.CharacterClass != null ? hero.CharacterClass.Level4Ability : null;
            if (fifth != null && hero.ActiveAbilities.Count < 5)
            {
                sb.Append("<color=#6B7280>").Append(fifth.AbilityName).Append("  locked until level ").Append(PlayerUnit.FifthAbilityLevel).Append("</color>\n");
            }
            ActionCost mobility = hero.HasCunningAction ? ActionCost.BonusAction : ActionCost.Action;
            sb.Append("Dash, Disengage  <color=").Append(mobility == ActionCost.BonusAction ? "#F39A33" : "#8FD18F").Append('>')
              .Append(ActionEconomy.CostLabel(mobility)).Append("</color>\n");
            sb.Append("Dodge  <color=#8FD18F>Action</color>\n");
            sb.Append("Potion, Poison Blade  <color=#F39A33>Bonus action</color>\n");
            sb.Append(hero.ReactionWeapon != null
                ? "Opportunity attack  <color=#A88CF0>Reaction</color>\n"
                : "<color=#8A93A3>No opportunity attacks (no melee weapon)</color>\n");
            return sb.ToString();
        }

        /// <summary>Worn magic items and the hero's features (Death's Door, Inspiration, class features).</summary>
        public static string BuildFeaturesText(PlayerUnit hero)
        {
            StringBuilder sb = new StringBuilder(1024);
            sb.Append("<color=#F6D578><b>FEATURES</b></color>\n");
            sb.Append("Death's Door  <size=15><color=#A4B7D1>once per fight: DC 10 save to stay up at 0 HP</color></size>\n");
            sb.Append("Inspiration  ").Append(HeroicInspiration.Has ? "<color=#F6D578>ready (free reroll)</color>" : "<color=#8A93A3>none (earned by heroic deeds)</color>").Append('\n');
            if (hero.CharacterClass != null && hero.CharacterClass.ClassType == CharacterClassType.Rogue)
            {
                sb.Append("Expertise  <size=15><color=#A4B7D1>double proficiency in Stealth and Sleight of Hand</color></size>\n");
            }
            ClassFeatures.AppendFeatures(hero, sb, "<color=#FFF5D9>", "<color=#A4B7D1>");
            sb.Append("Sneak (V)  <size=15><color=#A4B7D1>Stealth check before a fight; success surprises the enemies</color></size>\n");

            sb.Append("\n<color=#F6D578><b>WORN ITEMS</b></color>\n");
            bool any = false;
            for (int i = 0; i < MagicItems.AllIds.Length; i++)
            {
                string id = MagicItems.AllIds[i];
                if (!MagicItems.Owns(id)) continue;
                any = true;
                ItemSO item = InventoryManager.Instance != null ? InventoryManager.Instance.FindItemByID(id) : null;
                string name = item != null ? item.ItemName : id;
                bool worn = MagicItems.IsWorn(id);
                sb.Append(worn ? "<color=#FFF5D9>" : "<color=#6B7280>").Append(name).Append("</color>")
                  .Append("  <size=15><color=#A4B7D1>").Append(worn ? MagicItems.EffectText(id) : "taken off").Append("</color></size>\n");
            }
            if (!any) sb.Append("<color=#8A93A3>none yet</color>\n");
            return sb.ToString();
        }

        /// <summary>"Level 3", the XP bar as text and what the next level brings.</summary>
        public static string BuildLevelText(PlayerUnit hero)
        {
            StringBuilder sb = new StringBuilder(256);
            sb.Append("<color=#F6D578><b>LEVEL ").Append(hero.Level).Append("</b></color>   <color=#C9CED6>").Append(ExperienceLine(hero)).Append("</color>\n");
            if (hero.Level < PlayerUnit.MaxLevel)
            {
                int xp = PlayerDataSO.Session != null ? PlayerDataSO.Session.Experience : 0;
                int from = ExperienceTable.XpForLevel(hero.Level), to = ExperienceTable.XpForLevel(hero.Level + 1);
                int filled = to > from ? Mathf.Clamp(Mathf.RoundToInt(20f * (xp - from) / (to - from)), 0, 20) : 20;
                sb.Append("<color=#F6D578>").Append('|', filled).Append("</color><color=#3A3F4B>").Append('|', 20 - filled).Append("</color>\n");
                if (hero.Level + 1 == PlayerUnit.FifthAbilityLevel && hero.CharacterClass != null && hero.CharacterClass.Level4Ability != null)
                {
                    sb.Append("<size=15><color=#A4B7D1>Level ").Append(PlayerUnit.FifthAbilityLevel).Append(" brings a fifth ability: ")
                      .Append(hero.CharacterClass.Level4Ability.AbilityName).Append("</color></size>\n");
                }
            }
            return sb.ToString();
        }

        private static string Signed(int value) => value < 0 ? value.ToString() : "+" + value;

        #endregion

        #region UI Construction

        private void BuildUI()
        {
            if (isBuilt) return;
            isBuilt = true;

            Canvas canvas = gameObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 92;
            CanvasScaler scaler = gameObject.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;
            gameObject.AddComponent<GraphicRaycaster>();

            // Full-screen dimmer; its "Modal" name keeps the world click raycaster from reaching through
            modalRoot = new GameObject("CharacterSheetModal", typeof(RectTransform));
            modalRoot.transform.SetParent(transform, false);
            RectTransform dimRect = (RectTransform)modalRoot.transform;
            dimRect.anchorMin = Vector2.zero;
            dimRect.anchorMax = Vector2.one;
            dimRect.offsetMin = Vector2.zero;
            dimRect.offsetMax = Vector2.zero;
            dimmer = modalRoot.AddComponent<Image>();
            dimmer.color = new Color(0f, 0f, 0f, 0.35f);

            RectTransform panel = Rect("CharacterSheetModal_Panel", modalRoot.transform, new Vector2(PanelWidth, 800f), Vector2.zero);
            CombatLogPanel.DockRight(panel); // the shared side panel spot (A+C HUD)
            Image panelImage = panel.gameObject.AddComponent<Image>();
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

            titleText = Text("Title", panel, "Hero", 28f, UITheme.GoldAccent, Vector2.zero, new Vector2(PanelWidth - 90f, 36f));
            titleText.fontStyle = FontStyles.Bold;
            TopLeft(titleText.rectTransform, new Vector2(24f, -16f));
            titleText.alignment = TextAlignmentOptions.MidlineLeft;
            // Long names ("Captain Bram "Powderbeard" Vance") shrink to one line instead of running into the subtitle
            titleText.textWrappingMode = TextWrappingModes.NoWrap;
            titleText.enableAutoSizing = true;
            titleText.fontSizeMin = 16f;
            titleText.fontSizeMax = 28f;
            titleText.overflowMode = TextOverflowModes.Ellipsis;
            subtitleText = Text("Subtitle", panel, string.Empty, 16f, UITheme.CreamText, Vector2.zero, new Vector2(PanelWidth - 48f, 24f));
            TopLeft(subtitleText.rectTransform, new Vector2(24f, -54f));
            subtitleText.alignment = TextAlignmentOptions.MidlineLeft;
            subtitleText.textWrappingMode = TextWrappingModes.NoWrap;
            subtitleText.overflowMode = TextOverflowModes.Ellipsis;

            // One button per party member in portrait order; RebindHeroButtons fills in who they are
            for (int i = 0; i < heroButtons.Length; i++)
            {
                int slot = i;
                RectTransform heroRect = Rect("Hero_" + slot, panel, new Vector2(132f, 34f), Vector2.zero);
                TopLeft(heroRect, new Vector2(24f + i * 140f, -86f));
                Image back = heroRect.gameObject.AddComponent<Image>();
                back.sprite = HudShapes.RoundedSquare;
                back.type = Image.Type.Sliced;
                heroBacks[i] = back;
                Button button = heroRect.gameObject.AddComponent<Button>();
                button.targetGraphic = back;
                button.onClick.AddListener(() => ShowHero(heroSlotClasses[slot]));
                RectTransform pic = Rect("Portrait", heroRect, new Vector2(30f, 30f), Vector2.zero);
                pic.anchorMin = pic.anchorMax = new Vector2(0f, 0.5f);
                pic.pivot = new Vector2(0f, 0.5f);
                pic.anchoredPosition = new Vector2(3f, 0f);
                Image picImage = pic.gameObject.AddComponent<Image>();
                picImage.preserveAspect = true;
                picImage.raycastTarget = false;
                heroPictures[i] = picImage;
                TMP_Text label = Text("Label", heroRect, string.Empty, 15f, UITheme.CreamText, Vector2.zero, new Vector2(96f, 34f));
                label.rectTransform.anchoredPosition = new Vector2(16f, 0f);
                label.fontStyle = FontStyles.Bold;
                label.textWrappingMode = TextWrappingModes.NoWrap;
                label.enableAutoSizing = true;
                label.fontSizeMin = 11f;
                label.fontSizeMax = 15f;
                heroLabels[i] = label;
                heroButtons[i] = heroRect.gameObject;
            }
            RebindHeroButtons();

            string[] tabNames = { "Stats", "Skills & Level", "Features" };
            float[] tabWidths = { 110f, 170f, 130f };
            float tabX = 24f;
            for (int i = 0; i < tabNames.Length; i++)
            {
                Tab target = (Tab)i;
                RectTransform tabRect = Rect("Tab_" + target, panel, new Vector2(tabWidths[i], 32f), Vector2.zero);
                TopLeft(tabRect, new Vector2(tabX, -128f));
                tabX += tabWidths[i] + 8f;
                Image back = tabRect.gameObject.AddComponent<Image>();
                back.sprite = HudShapes.RoundedSquare;
                back.type = Image.Type.Sliced;
                tabBacks[i] = back;
                Button button = tabRect.gameObject.AddComponent<Button>();
                button.targetGraphic = back;
                button.onClick.AddListener(() => ShowTab(target));
                TMP_Text label = Text("Label", tabRect, tabNames[i], 16f, UITheme.CreamText, Vector2.zero, new Vector2(tabWidths[i], 32f));
                label.fontStyle = FontStyles.Bold;
            }

            // The page, clipped to the panel
            RectTransform view = Rect("Page", panel, Vector2.zero, Vector2.zero);
            view.anchorMin = Vector2.zero;
            view.anchorMax = Vector2.one;
            view.offsetMin = new Vector2(24f, 40f);
            view.offsetMax = new Vector2(-20f, -174f);
            view.gameObject.AddComponent<RectMask2D>();
            bodyText = Text("Body", view, string.Empty, 17f, UITheme.CreamText, Vector2.zero, Vector2.zero);
            RectTransform bodyRect = bodyText.rectTransform;
            bodyRect.anchorMin = Vector2.zero;
            bodyRect.anchorMax = Vector2.one;
            bodyRect.offsetMin = Vector2.zero;
            bodyRect.offsetMax = Vector2.zero;
            bodyText.alignment = TextAlignmentOptions.TopLeft;
            bodyText.textWrappingMode = TextWrappingModes.Normal;
            bodyText.lineSpacing = 2f;
            BuildStatsBlock(panel, view);

            // Close button, top-right
            RectTransform close = Rect("Close", panel, new Vector2(40f, 40f), Vector2.zero);
            close.anchorMin = close.anchorMax = new Vector2(1f, 1f);
            close.pivot = new Vector2(1f, 1f);
            close.anchoredPosition = new Vector2(-16f, -16f);
            Image closeImage = close.gameObject.AddComponent<Image>();
            closeImage.color = new Color(0.35f, 0.12f, 0.10f, 1f);
            Button closeButton = close.gameObject.AddComponent<Button>();
            closeButton.targetGraphic = closeImage;
            closeButton.onClick.AddListener(Close);
            Text("X", close, "X", 22f, UITheme.CreamText, Vector2.zero, new Vector2(40f, 40f)).fontStyle = FontStyles.Bold;

            TMP_Text hint = Text("Hint", panel, "[C] or [Esc]: close", 15f, UITheme.ParchmentText, Vector2.zero, new Vector2(300f, 24f));
            RectTransform hintRect = hint.rectTransform;
            hintRect.anchorMin = hintRect.anchorMax = new Vector2(0.5f, 0f);
            hintRect.pivot = new Vector2(0.5f, 0f);
            hintRect.anchoredPosition = new Vector2(0f, 10f);

            modalRoot.SetActive(false);
        }

        /// <summary>Shows a page of the sheet.</summary>
        public void ShowTab(Tab newTab)
        {
            tab = newTab;
            PlayerUnit hero = shownHero != null ? shownHero : Party.Leader;
            if (hero != null) Refresh(hero);
        }

        /// <summary>"Sir Roland the Brave" -> "Roland", "Scholar Elisa Star-Eye" -> "Elisa", "Sylvaine the Veiled" -> "Sylvaine",
        /// "Captain Bram "Powderbeard" Vance" -> "Bram", "Sister Maren" -> "Maren".</summary>
        public static string ShortName(string fullName)
        {
            if (string.IsNullOrEmpty(fullName)) return string.Empty;
            string[] words = fullName.Split(' ');
            int start = 0;
            if (words.Length > 1 && (words[0] == "Sir" || words[0] == "Scholar" || words[0] == "Sister" || words[0] == "Lady" || words[0] == "Captain" || words[0] == "Brother")) start = 1;
            return words[start];
        }

        private static void TopLeft(RectTransform rect, Vector2 position)
        {
            rect.anchorMin = rect.anchorMax = new Vector2(0f, 1f);
            rect.pivot = new Vector2(0f, 1f);
            rect.anchoredPosition = position;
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
