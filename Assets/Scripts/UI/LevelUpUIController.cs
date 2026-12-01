using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using TMPro;
using CastleOfTheD20.Core;
using CastleOfTheD20.Combat;
using CastleOfTheD20.Data;
using CastleOfTheD20.Audio;
using CastleOfTheD20.World;

namespace CastleOfTheD20.UI
{
    /// <summary>
    /// Modal UI controller for milestone-based level advancement (Levels 2 & 3).
    /// Disables player exploration movement, presents exactly 3 upgrade choices,
    /// allows selecting which ability to upgrade to Rank 2, updates player stats,
    /// plays SFX and floating text, saves game state, and restores inputs upon completion.
    /// </summary>
    public class LevelUpUIController : MonoBehaviour
    {
        #region Singleton

        public static LevelUpUIController Instance { get; private set; }

        #endregion

        #region Serialized Fields

        [Header("UI Root Modal")]
        [SerializeField] private GameObject levelUpModalPanel;

        /// <summary>Whether the level-up screen is open.</summary>
        public bool IsModalOpen => levelUpModalPanel != null && levelUpModalPanel.activeInHierarchy;

        [Header("Headers")]
        [SerializeField] private TMP_Text titleText;
        [SerializeField] private TMP_Text milestoneSubtitleText;

        [Header("Main Choice Cards")]
        [SerializeField] private Button resilienceCardButton;
        [SerializeField] private Button attributeCardButton;
        [SerializeField] private Button abilityCardButton;

        [Header("Card Labels")]
        [SerializeField] private TMP_Text resilienceTitleText;
        [SerializeField] private TMP_Text resilienceDescText;
        [SerializeField] private TMP_Text attributeTitleText;
        [SerializeField] private TMP_Text attributeDescText;
        [SerializeField] private TMP_Text abilityTitleText;
        [SerializeField] private TMP_Text abilityDescText;

        [Header("Ability Upgrade Submenu")]
        [SerializeField] private GameObject abilitySubmenuPanel;
        [SerializeField] private Button[] abilitySlotButtons = new Button[4];
        [SerializeField] private TMP_Text[] abilitySlotTexts = new TMP_Text[4];
        [SerializeField] private Button cancelSubmenuButton;

        [Header("Sprites")]
        [SerializeField] private Sprite panelDarkSprite;
        [SerializeField] private Sprite slotFrameSprite;
        [SerializeField] private Sprite buttonNormalSprite;

        #endregion

        #region Private State

        private int pendingMilestoneLevel = 2;
        private PlayerUnit cachedPlayerUnit;

        // Levels reached while the window was already open (two milestones from one battle, or the companions'
        // levels from the same XP, playtest 2026-12-01): each gets its own choice, for its own hero
        private readonly Queue<(int level, PlayerUnit hero)> queuedLevels = new Queue<(int level, PlayerUnit hero)>();

        /// <summary>Level-ups waiting for their own window.</summary>
        public int QueuedLevelUps => queuedLevels.Count;

        /// <summary>The hero the open window (or the last one) chooses for.</summary>
        public PlayerUnit PendingHero => cachedPlayerUnit;

        /// <summary>Whether a window for <paramref name="hero"/> waits in the queue.</summary>
        public bool IsQueuedFor(PlayerUnit hero)
        {
            foreach ((int level, PlayerUnit queued) entry in queuedLevels)
            {
                if (entry.queued == hero) return true;
            }
            return false;
        }

        /// <summary>
        /// Opens the window for the next pick <paramref name="hero"/> still has to make (the LEVEL UP mark on the
        /// party frame). Returns false when no pick waits or another window is open.
        /// </summary>
        public bool OpenPendingFor(PlayerUnit hero)
        {
            if (hero == null || IsModalOpen) return false;
            PlayerDataSO data = hero.OwnProgression;
            if (data == null || data.PendingLevelUps <= 0) return false;
            ShowLevelUpModal(data.NextPendingLevel, hero);
            return true;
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

            LoadThemeSpritesIfMissing();
            EnsureUIHierarchy();

            if (levelUpModalPanel != null)
            {
                levelUpModalPanel.SetActive(false);
            }
            if (abilitySubmenuPanel != null)
            {
                abilitySubmenuPanel.SetActive(false);
            }
        }

        private void Start()
        {
            if (levelUpModalPanel != null)
            {
                levelUpModalPanel.SetActive(false);
            }
            if (abilitySubmenuPanel != null)
            {
                abilitySubmenuPanel.SetActive(false);
            }

            WireListeners();
        }

        #endregion

        #region Setup & Sprites

        private void LoadThemeSpritesIfMissing()
        {
            if (panelDarkSprite == null)
                panelDarkSprite = UITheme.GetSprite("Assets/UI/Sprites/UI_Fantasy_Panel_Dark.png");
            if (slotFrameSprite == null)
                slotFrameSprite = UITheme.GetSprite("Assets/UI/Sprites/UI_Fantasy_Slot_Frame.png");
            if (buttonNormalSprite == null)
                buttonNormalSprite = UITheme.GetSprite("Assets/UI/Sprites/UI_Fantasy_Slot_Frame.png");
        }

        private void WireListeners()
        {
            if (resilienceCardButton != null)
            {
                resilienceCardButton.onClick.RemoveListener(OnResilienceChosen);
                resilienceCardButton.onClick.AddListener(OnResilienceChosen);
            }

            if (attributeCardButton != null)
            {
                attributeCardButton.onClick.RemoveListener(OnAttributeChosen);
                attributeCardButton.onClick.AddListener(OnAttributeChosen);
            }

            if (abilityCardButton != null)
            {
                abilityCardButton.onClick.RemoveListener(OnAbilityUpgradeClicked);
                abilityCardButton.onClick.AddListener(OnAbilityUpgradeClicked);
            }

            if (cancelSubmenuButton != null)
            {
                cancelSubmenuButton.onClick.RemoveListener(OnCancelSubmenuClicked);
                cancelSubmenuButton.onClick.AddListener(OnCancelSubmenuClicked);
            }

            int slotCount = abilitySlotButtons != null ? abilitySlotButtons.Length : 0;
            for (int i = 0; i < slotCount; i++)
            {
                int slotIndex = i;
                if (abilitySlotButtons[i] != null)
                {
                    abilitySlotButtons[i].onClick.RemoveAllListeners();
                    abilitySlotButtons[i].onClick.AddListener(() => OnAbilitySlotSelected(slotIndex));
                }
            }
        }

        #endregion

        #region Public Modal API

        /// <summary>Name of each milestone level shown on the level-up screen.</summary>
        public static string GetMilestoneName(int level)
        {
            switch (level)
            {
                case 2: return "Blooded Adventurer";
                case 3: return "Castle Veteran";
                case 4: return "Champion of Oakhaven";
                default: return level >= PlayerUnit.MaxLevel ? "Curse Breaker (Max Level)" : "Adventurer";
            }
        }

        /// <summary>
        /// Displays the Milestone Level-Up Modal for target level (2 or 3).
        /// Suspends exploration input while open.
        /// </summary>
        public void ShowLevelUpModal(int newLevel, PlayerUnit player = null)
        {
            if (IsModalOpen)
            {
                queuedLevels.Enqueue((newLevel, player != null ? player : Party.Leader));
                return;
            }

            pendingMilestoneLevel = Mathf.Clamp(newLevel, 2, PlayerUnit.MaxLevel);
            cachedPlayerUnit = player != null ? player : Party.Leader;

            EnsureUIHierarchy();

            // The controller object can sit inactive in a scene (Zone 1 did): Awake and Start never ran, so the
            // cards had no listeners and ignored clicks. Claim the instance and wire the cards here as well.
            if (Instance == null) Instance = this;
            WireListeners();

            // Suspend exploration input
            GameInput.SetExplorationInputEnabled(false);

            if (levelUpModalPanel != null)
            {
                levelUpModalPanel.SetActive(true);
            }

            if (abilitySubmenuPanel != null)
            {
                abilitySubmenuPanel.SetActive(false);
            }

            LayoutChoiceCards();

            string milestoneName = GetMilestoneName(pendingMilestoneLevel);

            // Level 4 also teaches the class's fifth ability
            if (pendingMilestoneLevel >= PlayerUnit.FifthAbilityLevel && cachedPlayerUnit != null
                && cachedPlayerUnit.CharacterClass != null && cachedPlayerUnit.CharacterClass.Level4Ability != null
                && pendingMilestoneLevel == PlayerUnit.FifthAbilityLevel)
            {
                milestoneName += $"\nNew ability: {cachedPlayerUnit.CharacterClass.Level4Ability.AbilityName}";
            }

            // The class feature this level brings (Vili, 2026-10-12)
            if (cachedPlayerUnit != null && cachedPlayerUnit.CharacterClass != null)
            {
                string feature = ClassFeatures.FeatureAt(cachedPlayerUnit.CharacterClass.ClassType, pendingMilestoneLevel);
                if (!string.IsNullOrEmpty(feature)) milestoneName += $"\nNew feature: {feature}";
            }

            // Every level adds hit points by itself; level 5 also raises the proficiency bonus (Vili, 2026-10-06)
            if (cachedPlayerUnit != null && cachedPlayerUnit.CharacterClass != null)
            {
                milestoneName += $"\n+{PlayerUnit.HitPointsPerLevel(cachedPlayerUnit.CharacterClass.ClassType)} Max HP";
                if (HeroAttributes.ProficiencyBonus(pendingMilestoneLevel) > HeroAttributes.ProficiencyBonus(pendingMilestoneLevel - 1))
                {
                    milestoneName += $", proficiency bonus +{HeroAttributes.ProficiencyBonus(pendingMilestoneLevel)}";
                }
            }

            if (titleText != null)
            {
                // Whose choice this is: every hero of the party levels up (playtest 2026-12-01)
                string who = cachedPlayerUnit != null && !string.IsNullOrEmpty(cachedPlayerUnit.UnitName) && PartyHasCompanions()
                    ? cachedPlayerUnit.UnitName.ToUpperInvariant() + " - " : string.Empty;
                titleText.text = $"LEVEL UP! - {who}LEVEL {pendingMilestoneLevel}";
            }

            if (milestoneSubtitleText != null)
            {
                RectTransform subRect = milestoneSubtitleText.rectTransform;
                subRect.sizeDelta = new Vector2(subRect.sizeDelta.x, 74f);
                milestoneSubtitleText.text = $"{milestoneName}\nChoose one permanent hero upgrade:";
            }

            Debug.Log($"[LevelUpUIController] Level-up modal displayed for Level {pendingMilestoneLevel} ({milestoneName}).");
        }

        private static bool PartyHasCompanions()
        {
            return Party.Members.Count > 1;
        }

        /// <summary>
        /// The pick's level for the hero. The level (and its hit points) arrived with the XP, so it only ever rises
        /// here: a second window for a lower level must not take the hero's later level back.
        /// </summary>
        private void RaiseLevelForPick()
        {
            if (cachedPlayerUnit != null && cachedPlayerUnit.Level < pendingMilestoneLevel)
            {
                cachedPlayerUnit.Level = pendingMilestoneLevel;
            }
        }

        /// <summary>
        /// Closes the Level-Up modal and re-enables exploration input.
        /// </summary>
        public void CloseLevelUpModal()
        {
            if (levelUpModalPanel != null)
            {
                levelUpModalPanel.SetActive(false);
            }

            if (abilitySubmenuPanel != null)
            {
                abilitySubmenuPanel.SetActive(false);
            }

            // Restore exploration input
            GameInput.SetExplorationInputEnabled(true);
        }

        /// <summary>
        /// Closes the modal and forgets queued level-ups without applying them (a New Adventure starts over).
        /// </summary>
        public void DiscardPendingLevelUps()
        {
            queuedLevels.Clear();
            cachedPlayerUnit = null;
            CloseLevelUpModal();
        }

        #endregion

        #region Option Handlers

        /// <summary>Max HP the level 2, 3 and 5 hit-point pick gives (Vili, 2026-10-12).</summary>
        public const int ResilienceHitPoints = 8;

        /// <summary>
        /// Level 4 is the feat level: +1 primary attribute or Tough. Levels 2, 3 and 5 offer Rank 2 for one ability
        /// or +8 Max HP (Vili, 2026-10-12).
        /// </summary>
        public static bool IsFeatLevel(int level) => level == PlayerUnit.FifthAbilityLevel;

        /// <summary>The level whose choice the window shows.</summary>
        public int PendingLevel => pendingMilestoneLevel;

        /// <summary>
        /// Shows the two picks of this level side by side and hides the third card. Works on the window built in
        /// code and on the one saved in the village scene.
        /// </summary>
        private void LayoutChoiceCards()
        {
            bool feat = IsFeatLevel(pendingMilestoneLevel);

            Button left = feat ? attributeCardButton : resilienceCardButton;
            Button right = feat ? resilienceCardButton : abilityCardButton;
            Button hidden = feat ? abilityCardButton : attributeCardButton;

            PlaceCard(left, -150f);
            PlaceCard(right, 150f);
            if (hidden != null) hidden.gameObject.SetActive(false);

            if (feat)
            {
                bool canRaise = cachedPlayerUnit == null || cachedPlayerUnit.CanRaisePrimaryAttribute;
                SetCard(attributeTitleText, attributeDescText, "ATTRIBUTE +1",
                    canRaise
                        ? $"+1 Primary Attribute\n\nYour class's main attribute rises by 1 (+1 to attacks, damage, checks and save DCs). Only at this level, up to +{PlayerUnit.MaxPrimaryAttribute}."
                        : $"+1 Primary Attribute\n\n<color=#a1a1aa>Already at +{PlayerUnit.MaxPrimaryAttribute}.</color>");
                if (attributeCardButton != null) attributeCardButton.interactable = canRaise;

                bool canTough = cachedPlayerUnit == null || !cachedPlayerUnit.HasTough;
                SetCard(resilienceTitleText, resilienceDescText, "TOUGH",
                    $"+{PlayerUnit.ToughHitPointsPerLevel} Max HP per level\n\n+{PlayerUnit.ToughHitPointsPerLevel * pendingMilestoneLevel} Max HP now, and +{PlayerUnit.ToughHitPointsPerLevel} more with every level to come.");
                if (resilienceCardButton != null) resilienceCardButton.interactable = canTough;
            }
            else
            {
                SetCard(resilienceTitleText, resilienceDescText, "HERO'S RESILIENCE",
                    $"+{ResilienceHitPoints} Max HP\n\nPermanently increases maximum Hit Points and fully restores all health immediately.");
                if (resilienceCardButton != null) resilienceCardButton.interactable = true;

                bool anyLeft = HasAbilityToUpgrade();
                SetCard(abilityTitleText, abilityDescText, "ABILITY EMPOWERMENT",
                    anyLeft
                        ? "Rank 2 Upgrade\n\nChoose one of your abilities to elevate to Rank 2 (each card shows what it gains)."
                        : "Rank 2 Upgrade\n\n<color=#a1a1aa>Every ability is already Rank 2.</color>");
                if (abilityCardButton != null) abilityCardButton.interactable = anyLeft;
            }
        }

        private static void PlaceCard(Button card, float x)
        {
            if (card == null) return;
            card.gameObject.SetActive(true);
            RectTransform rt = card.GetComponent<RectTransform>();
            rt.anchoredPosition = new Vector2(x, rt.anchoredPosition.y);
        }

        private static void SetCard(TMP_Text title, TMP_Text desc, string titleText, string descText)
        {
            if (title != null) title.text = titleText;
            if (desc != null) desc.text = descText;
        }

        private bool HasAbilityToUpgrade()
        {
            if (cachedPlayerUnit == null) return true;
            IReadOnlyList<AbilitySO> abilities = cachedPlayerUnit.ActiveAbilities;
            for (int i = 0; i < abilities.Count; i++)
            {
                if (abilities[i] != null && !abilities[i].IsRank2) return true;
            }
            return false;
        }

        private void OnResilienceChosen()
        {
            if (IsFeatLevel(pendingMilestoneLevel))
            {
                OnToughChosen();
                return;
            }

            Debug.Log($"[LevelUpUIController] Player selected: Hero's Resilience (+{ResilienceHitPoints} Max HP & Full Heal).");

            if (cachedPlayerUnit != null)
            {
                RaiseLevelForPick();
                cachedPlayerUnit.ApplyHeroResilience(ResilienceHitPoints);
            }

            // PlayerUnit pushes the new bonus into the session progression store itself

            FinalizeLevelUpChoice($"HERO'S RESILIENCE! +{ResilienceHitPoints} MAX HP");
        }

        private void OnToughChosen()
        {
            Debug.Log("[LevelUpUIController] Player selected: Tough (+2 Max HP per level).");

            if (cachedPlayerUnit != null)
            {
                RaiseLevelForPick();
                if (!cachedPlayerUnit.TakeToughFeat()) return;
            }

            FinalizeLevelUpChoice($"TOUGH! +{PlayerUnit.ToughHitPointsPerLevel} MAX HP PER LEVEL");
        }

        private void OnAttributeChosen()
        {
            Debug.Log("[LevelUpUIController] Player selected: Attribute Bonus Growth (+1 Primary Attribute).");

            if (cachedPlayerUnit != null)
            {
                RaiseLevelForPick();
                if (!cachedPlayerUnit.RaisePrimaryAttribute()) return;
            }

            FinalizeLevelUpChoice("ATTRIBUTE BONUS +1! (D20 & DAMAGE)");
        }

        /// <summary>
        /// Makes the Rank 2 list hold one button per ability (five once the level 4 ability is learned), in a
        /// row that fits the window. The village scene's saved window has four; the fifth is copied from them.
        /// </summary>
        private void EnsureAbilitySlots(int count)
        {
            if (abilitySubmenuPanel == null) return;
            count = Mathf.Max(4, count);

            if (abilitySlotButtons == null || abilitySlotButtons.Length < count)
            {
                Button[] buttons = new Button[count];
                TMP_Text[] texts = new TMP_Text[count];
                for (int i = 0; i < count; i++)
                {
                    buttons[i] = abilitySlotButtons != null && i < abilitySlotButtons.Length ? abilitySlotButtons[i] : null;
                    texts[i] = abilitySlotTexts != null && i < abilitySlotTexts.Length ? abilitySlotTexts[i] : null;
                }
                abilitySlotButtons = buttons;
                abilitySlotTexts = texts;
            }

            for (int i = 0; i < abilitySlotButtons.Length; i++)
            {
                if (abilitySlotButtons[i] != null || i == 0 || abilitySlotButtons[i - 1] == null) continue;
                Button copy = Instantiate(abilitySlotButtons[i - 1], abilitySlotButtons[i - 1].transform.parent);
                copy.name = $"AbilitySlot_{i}";
                abilitySlotButtons[i] = copy;
                abilitySlotTexts[i] = copy.GetComponentInChildren<TMP_Text>(true);
            }

            // One row: four slots keep their 175 px width, five shrink to fit the 920 px window
            int shown = Mathf.Min(count, abilitySlotButtons.Length);
            float width = shown > 4 ? 160f : 175f;
            float step = width + 12f;
            float start = -(shown - 1) * step * 0.5f;
            for (int i = 0; i < abilitySlotButtons.Length; i++)
            {
                if (abilitySlotButtons[i] == null) continue;
                RectTransform rt = abilitySlotButtons[i].GetComponent<RectTransform>();
                rt.anchoredPosition = new Vector2(start + i * step, rt.anchoredPosition.y);
                rt.sizeDelta = new Vector2(width, rt.sizeDelta.y);
            }

            WireListeners();
        }

        private void OnAbilityUpgradeClicked()
        {
            if (abilitySubmenuPanel == null) return;

            abilitySubmenuPanel.SetActive(true);

            // Fully opaque, so the cards behind do not show through the Rank 2 list
            Image submenuBg = abilitySubmenuPanel.GetComponent<Image>();
            if (submenuBg != null) submenuBg.color = new Color(0.06f, 0.08f, 0.12f, 1f);

            IReadOnlyList<AbilitySO> abilities = cachedPlayerUnit != null ? cachedPlayerUnit.ActiveAbilities : null;
            EnsureAbilitySlots(abilities != null ? abilities.Count : 4);

            for (int i = 0; i < abilitySlotButtons.Length; i++)
            {
                if (abilitySlotButtons != null && i < abilitySlotButtons.Length && abilitySlotButtons[i] != null)
                {
                    if (abilities != null && i < abilities.Count && abilities[i] != null)
                    {
                        AbilitySO ab = abilities[i];
                        bool isAlreadyRank2 = ab.IsRank2;

                        abilitySlotButtons[i].gameObject.SetActive(true);
                        abilitySlotButtons[i].interactable = !isAlreadyRank2;

                        if (abilitySlotTexts != null && i < abilitySlotTexts.Length && abilitySlotTexts[i] != null)
                        {
                            abilitySlotTexts[i].text = isAlreadyRank2
                                ? $"{ab.AbilityName}\n<color=#a1a1aa>(Already Rank 2)</color>"
                                : $"<b>{ab.AbilityName}</b>\n<color=#4ade80><b>Rank 2: {ab.GetRank2Summary()}</b></color>";
                        }
                    }
                    else
                    {
                        abilitySlotButtons[i].gameObject.SetActive(false);
                    }
                }
            }
        }

        private void OnCancelSubmenuClicked()
        {
            if (abilitySubmenuPanel != null)
            {
                abilitySubmenuPanel.SetActive(false);
            }
        }

        private void OnAbilitySlotSelected(int slotIndex)
        {
            if (cachedPlayerUnit == null) return;

            string upgradedName = "Ability";
            if (slotIndex >= 0 && slotIndex < cachedPlayerUnit.ActiveAbilities.Count && cachedPlayerUnit.ActiveAbilities[slotIndex] != null)
            {
                upgradedName = cachedPlayerUnit.ActiveAbilities[slotIndex].AbilityName;
            }

            RaiseLevelForPick();
            bool success = cachedPlayerUnit.UpgradeAbilityToRank2(slotIndex);

            if (success)
            {
                FinalizeLevelUpChoice($"{upgradedName} -> RANK 2!");
            }
        }

        private void FinalizeLevelUpChoice(string floatingFeedback)
        {
            Vector3 playerPos = cachedPlayerUnit != null ? cachedPlayerUnit.transform.position : Vector3.zero;

            // 1. Play Level-Up SFX
            if (SFXManager.Instance != null)
            {
                SFXManager.Instance.PlaySFX(SFXClipType.LevelUp, playerPos);
            }

            // 2. Show 3D Floating text banner
            if (FloatingCombatText.Instance != null)
            {
                FloatingCombatText.Instance.ShowText(playerPos, "LEVEL UP!\n" + floatingFeedback, UITheme.CoinGold);
            }

            // 3. This level's pick is made: one less waiting for this hero (the party frame's LEVEL UP mark)
            PlayerDataSO heroData = cachedPlayerUnit != null ? cachedPlayerUnit.OwnProgression : PlayerDataSO.Session;
            if (heroData != null && heroData.PendingLevelUps > 0) heroData.PendingLevelUps--;

            // Save Game State. The save's hero is always the leader: a companion's pick is already in its own store,
            // and saving with the companion would write the companion into the leader's session.
            PlayerUnit leader = cachedPlayerUnit != null && cachedPlayerUnit.IsCompanion ? Party.Leader : cachedPlayerUnit;
            SaveSystem.SaveGame(PlayerDataSO.Session, leader);

            // 4. Refresh HUD
            if (PlayerHUD.Instance != null)
            {
                PlayerHUD.Instance.UpdateHeroDisplay();
            }

            // 5. Close Modal & re-enable movement
            CloseLevelUpModal();

            // 6. A second level reached at the same time gets its own choice (the companions' levels follow the
            // leader's, one hero at a time)
            while (queuedLevels.Count > 0)
            {
                (int level, PlayerUnit hero) next = queuedLevels.Dequeue();
                if (next.hero == null) continue; // a hero who is no longer in the scene picks later from the mark
                ShowLevelUpModal(next.level, next.hero);
                break;
            }
        }

        #endregion

        #region Dynamic UI Hierarchy Builder (1920x1080 Scaler)

        public void EnsureUIHierarchy()
        {
            if (levelUpModalPanel != null && resilienceCardButton != null) return;

            Canvas canvas = GetComponentInParent<Canvas>() ?? FindAnyObjectByType<Canvas>();
            if (canvas == null) return;

            LoadThemeSpritesIfMissing();

            // Root Overlay Panel
            Transform existingPanel = canvas.transform.Find("LevelUp_Modal_Panel");
            GameObject panelObj = existingPanel != null ? existingPanel.gameObject : new GameObject("LevelUp_Modal_Panel", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            panelObj.transform.SetParent(canvas.transform, false);
            panelObj.SetActive(false);
            levelUpModalPanel = panelObj;

            RectTransform panelRect = panelObj.GetComponent<RectTransform>();
            panelRect.anchorMin = Vector2.zero;
            panelRect.anchorMax = Vector2.one;
            panelRect.sizeDelta = Vector2.zero;
            panelRect.anchoredPosition = Vector2.zero;

            Image backdropImg = panelObj.GetComponent<Image>();
            backdropImg.color = new Color(0.04f, 0.05f, 0.08f, 0.92f); // Deep fantasy slate

            // Central Card Container Box
            Transform centerBoxTr = panelObj.transform.Find("Center_Dialog_Card");
            GameObject centerBoxObj = centerBoxTr != null ? centerBoxTr.gameObject : new GameObject("Center_Dialog_Card", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            centerBoxObj.transform.SetParent(panelObj.transform, false);

            RectTransform centerRect = centerBoxObj.GetComponent<RectTransform>();
            centerRect.anchorMin = new Vector2(0.5f, 0.5f);
            centerRect.anchorMax = new Vector2(0.5f, 0.5f);
            centerRect.pivot = new Vector2(0.5f, 0.5f);
            centerRect.anchoredPosition = Vector2.zero;
            centerRect.sizeDelta = new Vector2(920f, 540f);

            Image centerBg = centerBoxObj.GetComponent<Image>();
            if (panelDarkSprite != null)
            {
                centerBg.sprite = panelDarkSprite;
                centerBg.type = Image.Type.Sliced;
                centerBg.color = Color.white;
            }
            else
            {
                centerBg.color = new Color(0.10f, 0.12f, 0.18f, 0.98f);
            }

            // Title
            Transform titleTr = centerBoxObj.transform.Find("Header_Title");
            GameObject titleObj = titleTr != null ? titleTr.gameObject : new GameObject("Header_Title", typeof(RectTransform), typeof(CanvasRenderer), typeof(TextMeshProUGUI));
            titleObj.transform.SetParent(centerBoxObj.transform, false);
            RectTransform trTitle = titleObj.GetComponent<RectTransform>();
            trTitle.anchorMin = new Vector2(0.5f, 1f);
            trTitle.anchorMax = new Vector2(0.5f, 1f);
            trTitle.pivot = new Vector2(0.5f, 1f);
            trTitle.anchoredPosition = new Vector2(0f, -24f);
            trTitle.sizeDelta = new Vector2(800f, 44f);
            titleText = titleObj.GetComponent<TMP_Text>();
            titleText.text = "LEVEL UP! - LEVEL 2";
            titleText.fontSize = 28f;
            titleText.fontStyle = FontStyles.Bold;
            titleText.alignment = TextAlignmentOptions.Center;
            titleText.color = new Color(1f, 0.85f, 0.35f, 1f);

            // Subtitle
            Transform subTr = centerBoxObj.transform.Find("Header_Subtitle");
            GameObject subObj = subTr != null ? subTr.gameObject : new GameObject("Header_Subtitle", typeof(RectTransform), typeof(CanvasRenderer), typeof(TextMeshProUGUI));
            subObj.transform.SetParent(centerBoxObj.transform, false);
            RectTransform trSub = subObj.GetComponent<RectTransform>();
            trSub.anchorMin = new Vector2(0.5f, 1f);
            trSub.anchorMax = new Vector2(0.5f, 1f);
            trSub.pivot = new Vector2(0.5f, 1f);
            trSub.anchoredPosition = new Vector2(0f, -70f);
            trSub.sizeDelta = new Vector2(800f, 48f);
            milestoneSubtitleText = subObj.GetComponent<TMP_Text>();
            milestoneSubtitleText.text = "Milestone: Castle Veteran\nChoose one permanent hero upgrade:";
            milestoneSubtitleText.fontSize = 15f;
            milestoneSubtitleText.alignment = TextAlignmentOptions.Center;
            milestoneSubtitleText.color = UITheme.SoftText;

            // 3 Choice Cards Layout
            // Card 1: Hero's Resilience
            resilienceCardButton = CreateChoiceCard(
                centerBoxObj.transform,
                "Card_Resilience",
                new Vector2(-280f, -40f),
                "HERO'S RESILIENCE",
                "+5 Max HP\n\nPermanently increases maximum Hit Points and fully restores all health immediately.",
                out resilienceTitleText,
                out resilienceDescText
            );

            // Card 2: Attribute Bonus Growth
            attributeCardButton = CreateChoiceCard(
                centerBoxObj.transform,
                "Card_Attribute",
                new Vector2(0f, -40f),
                "ATTRIBUTE BONUS",
                "+1 Primary Attribute\n\nIncreases primary attribute bonus by 1 (+1 to all d20 checks and damage rolls).",
                out attributeTitleText,
                out attributeDescText
            );

            // Card 3: Ability Empowerment
            abilityCardButton = CreateChoiceCard(
                centerBoxObj.transform,
                "Card_Ability",
                new Vector2(280f, -40f),
                "ABILITY EMPOWERMENT",
                "Rank 2 Upgrade\n\nChoose one of your 4 starting abilities to elevate to Rank 2 (each card shows what it gains).",
                out abilityTitleText,
                out abilityDescText
            );

            // Submenu for choosing an ability
            CreateAbilitySubmenu(centerBoxObj.transform);

            WireListeners();
        }

        private Button CreateChoiceCard(
            Transform parent,
            string name,
            Vector2 anchoredPos,
            string title,
            string desc,
            out TMP_Text outTitle,
            out TMP_Text outDesc)
        {
            Transform existing = parent.Find(name);
            GameObject cardObj = existing != null ? existing.gameObject : new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(Button));
            cardObj.transform.SetParent(parent, false);

            RectTransform rt = cardObj.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.5f, 0.5f);
            rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = anchoredPos;
            rt.sizeDelta = new Vector2(250f, 320f);

            Image img = cardObj.GetComponent<Image>();
            if (slotFrameSprite != null)
            {
                img.sprite = slotFrameSprite;
                img.type = Image.Type.Sliced;
                img.color = new Color(0.20f, 0.24f, 0.32f, 1f);
            }
            else
            {
                img.color = new Color(0.18f, 0.22f, 0.30f, 0.95f);
            }
            img.raycastTarget = true;

            Button btn = cardObj.GetComponent<Button>();
            btn.targetGraphic = img;
            ColorBlock cb = btn.colors;
            cb.normalColor = Color.white;
            cb.highlightedColor = new Color(1.2f, 1.2f, 1.2f, 1f);
            cb.pressedColor = new Color(0.8f, 0.8f, 0.8f, 1f);
            btn.colors = cb;

            // Card Title
            Transform titleTr = cardObj.transform.Find("Title");
            GameObject titleObj = titleTr != null ? titleTr.gameObject : new GameObject("Title", typeof(RectTransform), typeof(CanvasRenderer), typeof(TextMeshProUGUI));
            titleObj.transform.SetParent(cardObj.transform, false);
            RectTransform rtt = titleObj.GetComponent<RectTransform>();
            rtt.anchorMin = new Vector2(0f, 1f);
            rtt.anchorMax = new Vector2(1f, 1f);
            rtt.pivot = new Vector2(0.5f, 1f);
            rtt.anchoredPosition = new Vector2(0f, -18f);
            rtt.sizeDelta = new Vector2(-20f, 50f);
            outTitle = titleObj.GetComponent<TMP_Text>();
            outTitle.text = title;
            outTitle.fontSize = 16f;
            outTitle.fontStyle = FontStyles.Bold;
            outTitle.alignment = TextAlignmentOptions.Center;
            outTitle.color = new Color(1f, 0.88f, 0.4f, 1f);
            outTitle.raycastTarget = false;

            // Card Desc
            Transform descTr = cardObj.transform.Find("Desc");
            GameObject descObj = descTr != null ? descTr.gameObject : new GameObject("Desc", typeof(RectTransform), typeof(CanvasRenderer), typeof(TextMeshProUGUI));
            descObj.transform.SetParent(cardObj.transform, false);
            RectTransform rtd = descObj.GetComponent<RectTransform>();
            rtd.anchorMin = new Vector2(0f, 0f);
            rtd.anchorMax = new Vector2(1f, 1f);
            rtd.pivot = new Vector2(0.5f, 0.5f);
            rtd.anchoredPosition = new Vector2(0f, -30f);
            rtd.sizeDelta = new Vector2(-24f, -110f);
            outDesc = descObj.GetComponent<TMP_Text>();
            outDesc.text = desc;
            outDesc.fontSize = 13f;
            outDesc.alignment = TextAlignmentOptions.Center;
            outDesc.color = new Color(0.9f, 0.92f, 0.95f, 1f);
            outDesc.raycastTarget = false;

            // Bottom Select Tag
            Transform tagTr = cardObj.transform.Find("SelectTag");
            GameObject tagObj = tagTr != null ? tagTr.gameObject : new GameObject("SelectTag", typeof(RectTransform), typeof(CanvasRenderer), typeof(TextMeshProUGUI));
            tagObj.transform.SetParent(cardObj.transform, false);
            RectTransform rtag = tagObj.GetComponent<RectTransform>();
            rtag.anchorMin = new Vector2(0f, 0f);
            rtag.anchorMax = new Vector2(1f, 0f);
            rtag.pivot = new Vector2(0.5f, 0f);
            rtag.anchoredPosition = new Vector2(0f, 12f);
            rtag.sizeDelta = new Vector2(-20f, 30f);
            TMP_Text tagText = tagObj.GetComponent<TMP_Text>();
            tagText.text = "[ SELECT ]";
            tagText.fontSize = 14f;
            tagText.fontStyle = FontStyles.Bold;
            tagText.alignment = TextAlignmentOptions.Center;
            tagText.color = new Color(0.4f, 0.85f, 1f, 1f);
            tagText.raycastTarget = false;

            return btn;
        }

        private void CreateAbilitySubmenu(Transform parent)
        {
            Transform subTr = parent.Find("Ability_Submenu_Panel");
            GameObject subObj = subTr != null ? subTr.gameObject : new GameObject("Ability_Submenu_Panel", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            subObj.transform.SetParent(parent, false);
            abilitySubmenuPanel = subObj;

            RectTransform rt = subObj.GetComponent<RectTransform>();
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.sizeDelta = Vector2.zero;
            rt.anchoredPosition = Vector2.zero;

            Image bg = subObj.GetComponent<Image>();
            bg.color = new Color(0.06f, 0.08f, 0.12f, 0.98f);
            bg.raycastTarget = true;

            // Header
            Transform hdrTr = subObj.transform.Find("Submenu_Header");
            GameObject hdrObj = hdrTr != null ? hdrTr.gameObject : new GameObject("Submenu_Header", typeof(RectTransform), typeof(CanvasRenderer), typeof(TextMeshProUGUI));
            hdrObj.transform.SetParent(subObj.transform, false);
            RectTransform rh = hdrObj.GetComponent<RectTransform>();
            rh.anchorMin = new Vector2(0.5f, 1f);
            rh.anchorMax = new Vector2(0.5f, 1f);
            rh.pivot = new Vector2(0.5f, 1f);
            rh.anchoredPosition = new Vector2(0f, -30f);
            rh.sizeDelta = new Vector2(700f, 40f);
            TMP_Text hText = hdrObj.GetComponent<TMP_Text>();
            hText.text = "SELECT ABILITY TO UPGRADE (RANK 2)";
            hText.fontSize = 20f;
            hText.fontStyle = FontStyles.Bold;
            hText.alignment = TextAlignmentOptions.Center;
            hText.color = new Color(1f, 0.85f, 0.4f, 1f);
            hText.raycastTarget = false;

            // 4 Ability Buttons (grid / row)
            for (int i = 0; i < 4; i++)
            {
                float posX = -285f + (i * 190f);
                Transform slotTr = subObj.transform.Find($"AbilitySlot_{i}");
                GameObject slotObj = slotTr != null ? slotTr.gameObject : new GameObject($"AbilitySlot_{i}", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(Button));
                slotObj.transform.SetParent(subObj.transform, false);

                RectTransform srt = slotObj.GetComponent<RectTransform>();
                srt.anchorMin = new Vector2(0.5f, 0.5f);
                srt.anchorMax = new Vector2(0.5f, 0.5f);
                srt.pivot = new Vector2(0.5f, 0.5f);
                srt.anchoredPosition = new Vector2(posX, 10f);
                srt.sizeDelta = new Vector2(175f, 220f);

                Image sImg = slotObj.GetComponent<Image>();
                if (slotFrameSprite != null)
                {
                    sImg.sprite = slotFrameSprite;
                    sImg.type = Image.Type.Sliced;
                }
                sImg.color = new Color(0.22f, 0.26f, 0.36f, 1f);
                sImg.raycastTarget = true;

                Button sBtn = slotObj.GetComponent<Button>();
                sBtn.targetGraphic = sImg;
                abilitySlotButtons[i] = sBtn;

                // Slot text
                Transform tTr = slotObj.transform.Find("Text");
                GameObject tObj = tTr != null ? tTr.gameObject : new GameObject("Text", typeof(RectTransform), typeof(CanvasRenderer), typeof(TextMeshProUGUI));
                tObj.transform.SetParent(slotObj.transform, false);
                RectTransform trt = tObj.GetComponent<RectTransform>();
                trt.anchorMin = Vector2.zero;
                trt.anchorMax = Vector2.one;
                trt.sizeDelta = new Vector2(-16f, -16f);
                trt.anchoredPosition = Vector2.zero;

                TMP_Text sText = tObj.GetComponent<TMP_Text>();
                sText.fontSize = 13f;
                sText.alignment = TextAlignmentOptions.Center;
                sText.color = Color.white;
                sText.raycastTarget = false;
                abilitySlotTexts[i] = sText;
            }

            // Cancel Button
            Transform canTr = subObj.transform.Find("Cancel_Button");
            GameObject canObj = canTr != null ? canTr.gameObject : new GameObject("Cancel_Button", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(Button));
            canObj.transform.SetParent(subObj.transform, false);

            RectTransform crt = canObj.GetComponent<RectTransform>();
            crt.anchorMin = new Vector2(0.5f, 0f);
            crt.anchorMax = new Vector2(0.5f, 0f);
            crt.pivot = new Vector2(0.5f, 0f);
            crt.anchoredPosition = new Vector2(0f, 30f);
            crt.sizeDelta = new Vector2(180f, 44f);

            Image cImg = canObj.GetComponent<Image>();
            cImg.color = new Color(0.4f, 0.15f, 0.15f, 1f);
            cImg.raycastTarget = true;

            cancelSubmenuButton = canObj.GetComponent<Button>();
            cancelSubmenuButton.targetGraphic = cImg;

            Transform cTextTr = canObj.transform.Find("Text");
            GameObject cTextObj = cTextTr != null ? cTextTr.gameObject : new GameObject("Text", typeof(RectTransform), typeof(CanvasRenderer), typeof(TextMeshProUGUI));
            cTextObj.transform.SetParent(canObj.transform, false);
            RectTransform ctr = cTextObj.GetComponent<RectTransform>();
            ctr.anchorMin = Vector2.zero;
            ctr.anchorMax = Vector2.one;
            ctr.sizeDelta = Vector2.zero;
            ctr.anchoredPosition = Vector2.zero;
            TMP_Text cText = cTextObj.GetComponent<TMP_Text>();
            cText.text = "Back";
            cText.fontSize = 15f;
            cText.fontStyle = FontStyles.Bold;
            cText.alignment = TextAlignmentOptions.Center;
            cText.color = Color.white;
            cText.raycastTarget = false;
        }

        #endregion
    }
}
