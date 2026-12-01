using System.Collections.Generic;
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
    /// Quest journal opened with [J]: every accepted quest with who gave it, where to go, the objective counter
    /// and the reward, followed by the quests already handed in. [J] or [Esc] closes it.
    /// </summary>
    public class QuestJournalUI : MonoBehaviour
    {
        #region Singleton

        public static QuestJournalUI Instance { get; private set; }

        #endregion

        #region Private State

        private GameObject journalPanel;
        private TMP_Text bodyText;
        private readonly StringBuilder builder = new StringBuilder(1024);

        // Two parts, BG3 style (Vili, 2026-11-30): the quest list on top, the picked quest under it
        private RectTransform questList;
        private TMP_Text emptyText;
        private readonly List<GameObject> listRows = new List<GameObject>();
        private string pickedQuestId;
        private const float ListTop = 84f;
        private const float ListHeight = 250f;
        private const float RowHeight = 34f;

        /// <summary>Tests: the quest whose page is on show.</summary>
        public string PickedQuestId => pickedQuestId;

        /// <summary>Shows <paramref name="questId"/>'s page.</summary>
        public void PickQuest(string questId)
        {
            pickedQuestId = questId;
            Refresh();
        }

        #endregion

        #region Public Properties

        /// <summary>Whether the journal is on screen.</summary>
        public bool IsOpen => journalPanel != null && journalPanel.activeSelf;

        /// <summary>Text currently shown in the journal body.</summary>
        public string BodyText => bodyText != null ? bodyText.text : "";

        private bool disabledExplorationInput;

        private static bool InFight()
        {
            GameManager game = GameManager.Instance;
            return game != null && game.CurrentMode == GamePlayMode.Combat;
        }

        #endregion

        #region Bootstrap

        /// <summary>
        /// Creates the persistent quest UI (journal + notification banner) once per game session.
        /// </summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void CreateQuestUI()
        {
            if (FindAnyObjectByType<QuestJournalUI>() != null) return;

            GameObject root = new GameObject("Quest_UI");
            DontDestroyOnLoad(root);
            root.AddComponent<QuestJournalUI>();
            if (FindAnyObjectByType<QuestNotificationUI>() == null) root.AddComponent<QuestNotificationUI>();
        }

        #endregion

        #region Unity Lifecycle

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(this);
                return;
            }
            Instance = this;
            EnsurePanel();
            journalPanel.SetActive(false);
        }

        private void OnEnable()
        {
            QuestManager.OnQuestStateUpdated += HandleQuestStateUpdated;
            QuestManager.OnQuestProgressUpdated += HandleQuestProgressUpdated;
        }

        private void OnDisable()
        {
            QuestManager.OnQuestStateUpdated -= HandleQuestStateUpdated;
            QuestManager.OnQuestProgressUpdated -= HandleQuestProgressUpdated;
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        private void Update()
        {
            // The expedition map [M] takes over the screen; it restores movement itself when closed
            if (IsOpen && DungeonMapUIController.Instance != null && DungeonMapUIController.Instance.IsMapOpen)
            {
                journalPanel.SetActive(false);
                return;
            }

            if (GameInput.IsJournalHotkeyPressed())
            {
                if (IsOpen) Close();
                else if (CanOpenNow()) Open();
            }
            else if (IsOpen && GameInput.GetKeyDown(KeyCode.Escape))
            {
                Close();
            }
        }

        #endregion

        #region Public API

        /// <summary>
        /// Shows the journal and pauses exploration movement.
        /// </summary>
        public void Open()
        {
            EnsurePanel();
            Refresh();
            // A side panel on the right (A+C HUD): in a fight the grid and the turn order stay usable behind it
            bool inFight = InFight();
            Image dim = journalPanel.GetComponent<Image>();
            dim.color = new Color(0f, 0f, 0f, inFight ? 0f : 0.35f);
            dim.raycastTarget = !inFight;
            journalPanel.SetActive(true);
            disabledExplorationInput = !inFight;
            if (disabledExplorationInput) GameInput.SetExplorationInputEnabled(false);
            SFXManager.Instance?.PlaySFX(SFXClipType.ButtonClick);
        }

        /// <summary>
        /// Hides the journal and restores exploration movement.
        /// </summary>
        public void Close()
        {
            if (!IsOpen) return;
            journalPanel.SetActive(false);
            if (disabledExplorationInput || !InFight()) GameInput.SetExplorationInputEnabled(true);
            disabledExplorationInput = false;
            SFXManager.Instance?.PlaySFX(SFXClipType.ButtonClick);
        }

        /// <summary>
        /// Rebuilds the journal text from QuestManager.
        /// </summary>
        public void Refresh()
        {
            EnsurePanel();
            QuestManager quests = FindAnyObjectByType<QuestManager>();
            RefreshList(quests);
            QuestSO picked = FindTracked(quests, pickedQuestId);
            if (picked == null)
            {
                bodyText.text = BuildJournalText(quests, builder); // "No quests yet" and its hint
                return;
            }
            builder.Clear();
            AppendQuest(builder, quests, picked, quests.GetQuestState(picked.QuestID) == QuestState.Completed);
            bodyText.text = builder.ToString();
        }

        private static QuestSO FindTracked(QuestManager quests, string questId)
        {
            if (quests == null || string.IsNullOrEmpty(questId)) return null;
            List<QuestSO> tracked = quests.GetTrackedQuests();
            for (int i = 0; tracked != null && i < tracked.Count; i++)
            {
                if (tracked[i] != null && tracked[i].QuestID == questId) return tracked[i];
            }
            return null;
        }

        /// <summary>The list: ACTIVE quests, then COMPLETED, one clickable row each; the picked one gold.</summary>
        private void RefreshList(QuestManager quests)
        {
            for (int i = 0; i < listRows.Count; i++) if (listRows[i] != null) Destroy(listRows[i]);
            listRows.Clear();
            List<QuestSO> tracked = quests != null ? quests.GetTrackedQuests() : null;
            QuestSO firstActive = null;
            if (FindTracked(quests, pickedQuestId) == null)
            {
                pickedQuestId = null;
                for (int i = 0; tracked != null && i < tracked.Count; i++)
                {
                    if (tracked[i] != null && quests.GetQuestState(tracked[i].QuestID) == QuestState.InProgress) { firstActive = tracked[i]; break; }
                }
                if (firstActive != null) pickedQuestId = firstActive.QuestID;
            }
            float y = 0f;
            for (int pass = 0; pass < 2; pass++)
            {
                QuestState wanted = pass == 0 ? QuestState.InProgress : QuestState.Completed;
                bool header = false;
                for (int i = 0; tracked != null && i < tracked.Count; i++)
                {
                    QuestSO quest = tracked[i];
                    if (quest == null || quests.GetQuestState(quest.QuestID) != wanted) continue;
                    if (!header)
                    {
                        header = true;
                        listRows.Add(ListHeader(pass == 0 ? "ACTIVE" : "COMPLETED", ref y));
                    }
                    listRows.Add(ListRow(quest, quests, wanted == QuestState.Completed, ref y));
                }
            }
            questList.sizeDelta = new Vector2(questList.sizeDelta.x, y);
            emptyText.gameObject.SetActive(listRows.Count == 0);
        }

        private GameObject ListHeader(string title, ref float y)
        {
            TMP_Text text = QuestUIBuilder.CreateLabel(questList, "List_" + title, 13f, FontStyles.Bold, new Color(0.70f, 0.66f, 0.58f, 1f),
                TextAlignmentOptions.BottomLeft, Vector4.zero);
            text.text = title;
            text.characterSpacing = 3f;
            RectTransform rect = text.rectTransform;
            rect.anchorMin = new Vector2(0f, 1f);
            rect.anchorMax = new Vector2(1f, 1f);
            rect.pivot = new Vector2(0.5f, 1f);
            rect.anchoredPosition = new Vector2(0f, -y);
            rect.sizeDelta = new Vector2(0f, 24f);
            y += 26f;
            return text.gameObject;
        }

        private GameObject ListRow(QuestSO quest, QuestManager quests, bool completed, ref float y)
        {
            bool picked = quest.QuestID == pickedQuestId;
            GameObject row = new GameObject("Quest_" + quest.QuestID, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(Button));
            row.transform.SetParent(questList, false);
            RectTransform rect = (RectTransform)row.transform;
            rect.anchorMin = new Vector2(0f, 1f);
            rect.anchorMax = new Vector2(1f, 1f);
            rect.pivot = new Vector2(0.5f, 1f);
            rect.anchoredPosition = new Vector2(0f, -y);
            rect.sizeDelta = new Vector2(0f, RowHeight);
            y += RowHeight + 4f;
            Image back = row.GetComponent<Image>();
            back.sprite = HudShapes.RoundedSquare;
            back.type = Image.Type.Sliced;
            back.pixelsPerUnitMultiplier = 3f;
            back.color = picked ? new Color(0.36f, 0.27f, 0.11f, 1f) : new Color(0.10f, 0.09f, 0.08f, 0.9f);
            Button button = row.GetComponent<Button>();
            button.targetGraphic = back;
            string id = quest.QuestID;
            button.onClick.AddListener(() =>
            {
                SFXManager.Instance?.PlaySFX(SFXClipType.ButtonClick, Vector3.zero);
                PickQuest(id);
            });

            int required = Mathf.Max(1, quest.RequiredAmount);
            int current = Mathf.Clamp(quests.GetQuestProgress(quest.QuestID), 0, required);
            string state = completed ? "<color=#6FCF6F>done</color>"
                : current >= required ? "<color=#6FCF6F>hand in</color>"
                : "<color=#F1C40F>" + current + "/" + required + "</color>";
            TMP_Text label = QuestUIBuilder.CreateLabel(row.transform, "Label", 16f, picked ? FontStyles.Bold : FontStyles.Normal,
                completed ? new Color(0.62f, 0.60f, 0.55f, 1f) : (picked ? UITheme.GoldAccent : UITheme.CreamText),
                TextAlignmentOptions.MidlineLeft, new Vector4(12f, 0f, 80f, 0f));
            label.text = quest.QuestTitle;
            label.textWrappingMode = TextWrappingModes.NoWrap;
            label.overflowMode = TextOverflowModes.Ellipsis;
            TMP_Text right = QuestUIBuilder.CreateLabel(row.transform, "State", 14f, FontStyles.Bold, UITheme.SoftText,
                TextAlignmentOptions.MidlineRight, new Vector4(12f, 0f, 12f, 0f));
            right.text = state;
            return row;
        }

        /// <summary>
        /// Journal contents: active quests first, then completed ones.
        /// </summary>
        public static string BuildJournalText(QuestManager quests, StringBuilder sb = null)
        {
            if (sb == null) sb = new StringBuilder(1024);
            sb.Clear();

            List<QuestSO> tracked = quests != null ? quests.GetTrackedQuests() : null;
            bool anyActive = false;
            bool anyDone = false;

            if (tracked != null)
            {
                for (int i = 0; i < tracked.Count; i++)
                {
                    QuestSO quest = tracked[i];
                    if (quest == null || quests.GetQuestState(quest.QuestID) != QuestState.InProgress) continue;
                    if (!anyActive) sb.Append("<color=#EBC76B><b>ACTIVE</b></color>\n\n");
                    anyActive = true;
                    AppendQuest(sb, quests, quest, false);
                }

                for (int i = 0; i < tracked.Count; i++)
                {
                    QuestSO quest = tracked[i];
                    if (quest == null || quests.GetQuestState(quest.QuestID) != QuestState.Completed) continue;
                    if (!anyDone) sb.Append(anyActive ? "\n<color=#EBC76B><b>COMPLETED</b></color>\n\n" : "<color=#EBC76B><b>COMPLETED</b></color>\n\n");
                    anyDone = true;
                    AppendQuest(sb, quests, quest, true);
                }
            }

            if (!anyActive && !anyDone)
            {
                sb.Append("No quests yet.\n\n<color=#A0AEC0>Villagers marked with <color=#F1C40F><b>!</b></color> have work for you.</color>");
            }

            return sb.ToString();
        }

        #endregion

        #region Formatting

        private static void AppendQuest(StringBuilder sb, QuestManager quests, QuestSO quest, bool completed)
        {
            int required = Mathf.Max(1, quest.RequiredAmount);
            int current = Mathf.Clamp(quests.GetQuestProgress(quest.QuestID), 0, required);
            bool ready = !completed && current >= required;

            sb.Append("<size=22><b>").Append(quest.QuestTitle).Append("</b></size>  ");
            if (completed) sb.Append("<color=#2ECC71>Completed</color>");
            else if (ready) sb.Append("<color=#2ECC71>Ready to hand in</color>");
            else sb.Append("<color=#F1C40F>In progress</color>");
            sb.Append('\n');

            if (!string.IsNullOrEmpty(quest.QuestGiverName))
            {
                sb.Append("<color=#A0AEC0>Given by ").Append(quest.QuestGiverName);
                if (!string.IsNullOrEmpty(quest.ObjectiveLocation)) sb.Append("  •  ").Append(quest.ObjectiveLocation);
                sb.Append("</color>\n");
            }
            else if (!completed && !string.IsNullOrEmpty(quest.ObjectiveLocation))
            {
                // story quests without a giver line (A Rose for Vargrave) still say where to go
                sb.Append("<color=#A0AEC0>").Append(quest.ObjectiveLocation).Append("</color>\n");
            }

            if (!completed && !string.IsNullOrEmpty(quest.Description))
            {
                sb.Append(quest.Description).Append('\n');
            }

            if (completed)
            {
                sb.Append("<color=#A0AEC0>Reward received:</color> ");
            }
            else
            {
                sb.Append("Objective: ").Append(quest.ObjectiveSummary).Append(' ');
                sb.Append(ready ? "<color=#2ECC71>" : "<color=#F1C40F>").Append(current).Append('/').Append(required).Append("</color>");
                if (ready)
                {
                    string giver = string.IsNullOrEmpty(quest.QuestGiverName) ? "the quest giver" : quest.QuestGiverName;
                    sb.Append("  <color=#2ECC71>Return to ").Append(giver).Append("</color>");
                }
                sb.Append("\n<color=#A0AEC0>Reward:</color> ");
            }

            ItemSO item = quests.GetRewardItem(quest);
            sb.Append(QuestNotificationUI.FormatRewards(quests.GetRewardGold(quest), item, quest.RewardItemAmount));
            sb.Append("\n\n");
        }

        #endregion

        #region Internals

        private static bool CanOpenNow()
        {
            // Only while exploring a zone (not in the main menu, a fight, a conversation, the shop or the map)
            if (Party.Leader == null) return false;

            // Exploring or in a fight (Vili, 2026-10-13), not while talking or shopping
            GameManager game = FindAnyObjectByType<GameManager>();
            if (game != null && game.CurrentMode != GamePlayMode.Exploration && game.CurrentMode != GamePlayMode.Combat) return false;

            DungeonMapUIController map = DungeonMapUIController.Instance;
            return map == null || !map.IsMapOpen;
        }

        private void HandleQuestStateUpdated(string questID, QuestState state)
        {
            if (IsOpen) Refresh();
        }

        private void HandleQuestProgressUpdated(string questID, int current, int required)
        {
            if (IsOpen) Refresh();
        }

        private void EnsurePanel()
        {
            if (journalPanel != null) return;

            Canvas canvas = QuestUIBuilder.CreateOverlayCanvas(transform, "Quest_Journal_Canvas", 70);

            // Dim the world behind the journal
            GameObject dim = new GameObject("Quest_Journal", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            dim.transform.SetParent(canvas.transform, false);
            RectTransform dimRect = dim.GetComponent<RectTransform>();
            dimRect.anchorMin = Vector2.zero;
            dimRect.anchorMax = Vector2.one;
            dimRect.offsetMin = Vector2.zero;
            dimRect.offsetMax = Vector2.zero;
            dim.GetComponent<Image>().color = new Color(0f, 0f, 0f, 0.55f);
            journalPanel = dim;

            RectTransform panel = QuestUIBuilder.CreatePanel(dim.transform, "Journal_Panel",
                new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1000f, 660f), new Color(0.06f, 0.07f, 0.1f, 0.97f));
            CombatLogPanel.DockRight(panel); // the shared side panel spot (A+C HUD, Vili 2026-10-17)

            TMP_Text title = QuestUIBuilder.CreateLabel(panel, "Journal_Title", 24f, FontStyles.Bold, UITheme.GoldAccent,
                TextAlignmentOptions.TopLeft, new Vector4(28f, 24f, 28f, 600f));
            title.text = "QUESTS";
            title.characterSpacing = 3f;

            TMP_Text hint = QuestUIBuilder.CreateLabel(panel, "Journal_Close_Hint", 14f, FontStyles.Normal, UITheme.SoftText,
                TextAlignmentOptions.TopRight, new Vector4(28f, 30f, 28f, 600f));
            hint.text = "[J] / [Esc] close";

            // Gold divider under the title
            GameObject divider = new GameObject("Journal_Divider", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            divider.transform.SetParent(panel, false);
            RectTransform divRect = divider.GetComponent<RectTransform>();
            divRect.anchorMin = new Vector2(0f, 1f);
            divRect.anchorMax = new Vector2(1f, 1f);
            divRect.pivot = new Vector2(0.5f, 1f);
            divRect.anchoredPosition = new Vector2(0f, -70f);
            divRect.sizeDelta = new Vector2(-56f, 3f);
            Image divImage = divider.GetComponent<Image>();
            Sprite divSprite = UITheme.GetSprite("Assets/UI/Sprites/UI_Fantasy_Divider_Gold.png");
            if (divSprite != null)
            {
                divImage.sprite = divSprite;
                divImage.type = Image.Type.Sliced;
            }
            else
            {
                divImage.color = UITheme.GoldAccent;
            }

            // 1. The list (scrolls when long)
            GameObject viewport = new GameObject("Journal_List", typeof(RectTransform), typeof(RectMask2D), typeof(CanvasRenderer), typeof(Image));
            viewport.transform.SetParent(panel, false);
            RectTransform viewRect = (RectTransform)viewport.transform;
            viewRect.anchorMin = new Vector2(0f, 1f);
            viewRect.anchorMax = new Vector2(1f, 1f);
            viewRect.pivot = new Vector2(0.5f, 1f);
            viewRect.offsetMin = new Vector2(24f, -ListTop - ListHeight);
            viewRect.offsetMax = new Vector2(-24f, -ListTop);
            viewport.GetComponent<Image>().color = new Color(0f, 0f, 0f, 0.001f);
            questList = new GameObject("Content", typeof(RectTransform)).GetComponent<RectTransform>();
            questList.SetParent(viewRect, false);
            questList.anchorMin = new Vector2(0f, 1f);
            questList.anchorMax = new Vector2(1f, 1f);
            questList.pivot = new Vector2(0.5f, 1f);
            questList.anchoredPosition = Vector2.zero;
            questList.sizeDelta = Vector2.zero;
            ScrollRect scroll = viewport.AddComponent<ScrollRect>();
            scroll.content = questList;
            scroll.horizontal = false;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            scroll.scrollSensitivity = 30f;
            emptyText = QuestUIBuilder.CreateLabel(viewRect, "Journal_Empty", 15f, FontStyles.Normal, UITheme.SoftText,
                TextAlignmentOptions.TopLeft, Vector4.zero);
            emptyText.text = "No quests yet.";

            // 2. A thin line, then the picked quest's page
            GameObject split = new GameObject("Journal_Split", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            split.transform.SetParent(panel, false);
            RectTransform splitRect = (RectTransform)split.transform;
            splitRect.anchorMin = new Vector2(0f, 1f);
            splitRect.anchorMax = new Vector2(1f, 1f);
            splitRect.pivot = new Vector2(0.5f, 1f);
            splitRect.anchoredPosition = new Vector2(0f, -ListTop - ListHeight - 10f);
            splitRect.sizeDelta = new Vector2(-48f, 1.5f);
            split.GetComponent<Image>().color = new Color(0.62f, 0.48f, 0.26f, 0.5f);

            bodyText = QuestUIBuilder.CreateLabel(panel, "Journal_Body", 16f, FontStyles.Normal, UITheme.CreamText,
                TextAlignmentOptions.TopLeft, new Vector4(28f, ListTop + ListHeight + 24f, 24f, 24f));
            bodyText.overflowMode = TextOverflowModes.Ellipsis;
        }

        #endregion
    }
}
