using System;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using TMPro;
using CastleOfTheD20.Core;
using CastleOfTheD20.Audio;
using CastleOfTheD20.Combat;
using CastleOfTheD20.World;

namespace CastleOfTheD20.UI
{
    /// <summary>
    /// Defeat Screen Controller. Displays a dramatic game over modal upon party defeat
    /// with options to retry the battle or retreat to Oakhaven Village.
    /// Fulfills the "Defeat screen" requirement from the notebook.
    /// </summary>
    public class DefeatUIController : MonoBehaviour
    {
        #region Singleton

        public static DefeatUIController Instance { get; private set; }

        #endregion

        #region Serialized Fields

        [Header("UI Panels")]
        [Tooltip("Root defeat screen canvas or modal container.")]
        [SerializeField] private GameObject defeatModalPanel;

        [Header("Text Labels")]
        [SerializeField] private TMP_Text titleText;
        [SerializeField] private TMP_Text messageText;

        [Header("Action Buttons")]
        [SerializeField] private Button retryButton;
        [SerializeField] private Button returnToVillageButton;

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

            EnsureUIHierarchy();
        }

        private void OnEnable()
        {
            TurnManager.OnTurnStateChanged += HandleTurnStateChanged;

            if (retryButton != null)
            {
                retryButton.onClick.AddListener(OnRetryClicked);
            }
            if (returnToVillageButton != null)
            {
                returnToVillageButton.onClick.AddListener(OnReturnToVillageClicked);
            }
        }

        private void OnDisable()
        {
            TurnManager.OnTurnStateChanged -= HandleTurnStateChanged;

            if (retryButton != null)
            {
                retryButton.onClick.RemoveListener(OnRetryClicked);
            }
            if (returnToVillageButton != null)
            {
                returnToVillageButton.onClick.RemoveListener(OnReturnToVillageClicked);
            }
        }

        private void Start()
        {
            Hide();
        }

        #endregion

        #region Show / Hide

        public void Show(string customMessage = null)
        {
            EnsureUIHierarchy();

            if (defeatModalPanel != null)
            {
                defeatModalPanel.SetActive(true);
            }

            // A lost fist fight with a villager is no death in the castle (audit 2026-10-06)
            bool brawl = NpcBrawlerUnit.Active != null;

            if (titleText != null)
            {
                titleText.text = brawl ? "KNOCKED DOWN!" : "YOUR PARTY HAS FALLEN";
            }

            if (messageText != null)
            {
                string defaultMessage = brawl
                    ? $"{NpcBrawlerUnit.Active.UnitName} wins the scuffle and offers you a hand up.\nNo harm done, only your pride."
                    : "The shadows of the castle were too strong this time...\nYet fortune's dice may still turn in your favor.";
                messageText.text = string.IsNullOrEmpty(customMessage) ? defaultMessage : customMessage;
            }

            // BG3 (2026-11-30): a lost fight is a Game Over that loads a save. Without saves (tests, a fresh
            // editor run) the old Try Again and Return to Oakhaven still work.
            SetButtonLabel(retryButton, brawl ? "Rematch" : SaveSystem.HasAutosave ? "Load Autosave" : "Try Again");
            SetButtonLabel(returnToVillageButton, brawl ? "Walk It Off" : SaveSystem.HasSavedGame() ? "Load Game" : "Return to Oakhaven");

            if (SFXManager.Instance != null)
            {
                SFXManager.Instance.PlaySFX(SFXClipType.Defeat);
            }
        }

        private static void SetButtonLabel(Button button, string label)
        {
            if (button == null) return;
            TMP_Text text = button.GetComponentInChildren<TMP_Text>(true);
            if (text != null) text.text = label;
        }

        /// <summary>
        /// Opens the Game Over screen outside a fight too (a scripted death such as the Founder's Vault). Its buttons
        /// load the automatic save and the player's own save. Returns false when the screen cannot be built.
        /// </summary>
        public static bool ShowGameOver(string customMessage = null)
        {
            DefeatUIController ui = Instance != null ? Instance : FindAnyObjectByType<DefeatUIController>(FindObjectsInactive.Include);
            if (ui == null) return false;
            if (!ui.gameObject.activeSelf) ui.gameObject.SetActive(true);
            ui.Show(customMessage);
            return true;
        }

        public void Hide()
        {
            if (defeatModalPanel != null)
            {
                defeatModalPanel.SetActive(false);
            }
        }

        #endregion

        #region Event Callbacks

        private void HandleTurnStateChanged(TurnState newState)
        {
            if (newState == TurnState.Defeat)
            {
                Show();
            }
        }

        private void OnRetryClicked()
        {
            if (SFXManager.Instance != null)
            {
                SFXManager.Instance.PlaySFX(SFXClipType.ButtonClick);
            }

            Hide();

            // Load Autosave: back to just before the fight, with the health the party walked in with
            if (NpcBrawlerUnit.Active == null && GameLoader.LoadAutosave()) return;

            // The fallen hero is deactivated by CombatUnit.Die(), so include inactive objects in the search
            PlayerUnit player = Party.LeaderIncludingInactive;
            if (player != null)
            {
                player.Revive();
                player.HasActedThisTurn = false;
                player.HasMovedThisTurn = false;
            }
            Party.ReviveAll(); // the downed companions get up too (party, 2026-11-29)

            // Lost a fight picked with a villager: square up with them again on the same spot
            NpcBrawlerUnit brawl = NpcBrawlerUnit.Active;
            if (brawl != null && player != null)
            {
                brawl.Restart(player);
                return;
            }

            // Restart the encounter that was lost, and only that one (the Forest Path holds two): its hostiles
            // come back at full strength on their starting spots and the room enrolls just them again
            DungeonRoomController room = FindLostEncounter();
            if (room != null && TurnManager.Instance != null)
            {
                room.ResetEncounter();
                room.TriggerEncounter();
            }
            else if (TurnManager.Instance != null)
            {
                TurnManager.Instance.EndCombat(false);
            }
        }

        /// <summary>
        /// The room whose fight is running: the one the hero just lost. Null for a fight without a room.
        /// </summary>
        public static DungeonRoomController FindLostEncounter()
        {
            DungeonRoomController[] rooms = FindObjectsByType<DungeonRoomController>(FindObjectsSortMode.None);
            for (int i = 0; i < rooms.Length; i++)
            {
                if (rooms[i].CurrentState == RoomState.CombatActive) return rooms[i];
            }
            return null;
        }

        private void OnReturnToVillageClicked()
        {
            if (SFXManager.Instance != null)
            {
                SFXManager.Instance.PlaySFX(SFXClipType.ButtonClick);
            }

            Hide();

            // Load Game: the player's own last save
            if (NpcBrawlerUnit.Active == null && GameLoader.LoadManualSave()) return;

            // End combat mode and bring the fallen hero back at full health
            PlayerUnit player = Party.LeaderIncludingInactive;
            if (player != null)
            {
                player.Revive();
            }
            Party.ReviveAll(); // the downed companions get up too (party, 2026-11-29)

            if (TurnManager.Instance != null)
            {
                TurnManager.Instance.EndCombat(false);
            }

            // The villager who won the brawl returns to where they stood and can be talked to again
            NpcBrawlerUnit brawl = NpcBrawlerUnit.Active;
            if (brawl != null)
            {
                // Walk it off: the hero gets up where the scuffle was instead of being sent to the village start
                brawl.Recover();
                return;
            }

            // The lost fight waits, unlocked, until the hero walks back in
            DungeonRoomController[] rooms = FindObjectsByType<DungeonRoomController>(FindObjectsSortMode.None);
            for (int i = 0; i < rooms.Length; i++)
            {
                rooms[i].ResetEncounter();
            }

            // Fell in a castle zone: travel back to Oakhaven itself (the zone resets when next visited)
            string villageScene = VillageNPC.StartingVillageSceneName;
            if (SceneManager.GetActiveScene().name != villageScene && SceneLoader.Instance != null
                && Application.CanStreamedLevelBeLoaded(villageScene))
            {
                SceneLoader.Instance.LoadScene(villageScene, "StartSpawn");
                return;
            }

            if (GameManager.Instance != null)
            {
                GameManager.Instance.SetLocation(GameLocation.Village);
                GameManager.Instance.SetPlayMode(GamePlayMode.Exploration);
            }

            // Teleport player back to village start point
            GameObject spawnPoint = GameObject.Find("StartSpawn") ?? GameObject.Find("Village_PlayerExitPoint");
            if (spawnPoint != null && player != null)
            {
                player.transform.position = spawnPoint.transform.position + Vector3.up * 0.2f;
                player.transform.rotation = spawnPoint.transform.rotation;
            }
        }

        #endregion

        #region Hierarchy Construction Fallback

        private void EnsureUIHierarchy()
        {
            if (defeatModalPanel != null) return;

            Canvas canvas = GetComponentInParent<Canvas>() ?? FindAnyObjectByType<Canvas>();
            if (canvas == null) return;

            // Check if already in canvas
            Transform existing = canvas.transform.Find("DefeatModalPanel");
            if (existing != null)
            {
                defeatModalPanel = existing.gameObject;
                return;
            }

            GameObject panel = new GameObject("DefeatModalPanel");
            panel.transform.SetParent(canvas.transform, false);
            defeatModalPanel = panel;

            RectTransform rect = panel.AddComponent<RectTransform>();
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.sizeDelta = Vector2.zero;

            Image backdrop = panel.AddComponent<Image>();
            backdrop.color = new Color(0.12f, 0.02f, 0.02f, 0.88f); // Deep ominous red tint

            // Modal Card Box
            GameObject card = new GameObject("Defeat_Card");
            card.transform.SetParent(panel.transform, false);
            RectTransform cardRect = card.AddComponent<RectTransform>();
            cardRect.sizeDelta = new Vector2(480f, 320f);
            cardRect.anchoredPosition = Vector2.zero;

            Image cardBg = card.AddComponent<Image>();
            cardBg.color = new Color(0.15f, 0.15f, 0.18f, 0.98f);

            Outline cardOutline = card.AddComponent<Outline>();
            cardOutline.effectColor = new Color(0.8f, 0.2f, 0.2f, 0.9f);
            cardOutline.effectDistance = new Vector2(3f, -3f);

            // Title
            GameObject titleObj = new GameObject("Title_Text");
            titleObj.transform.SetParent(card.transform, false);
            RectTransform titleRect = titleObj.AddComponent<RectTransform>();
            titleRect.anchoredPosition = new Vector2(0f, 95f);
            titleRect.sizeDelta = new Vector2(440f, 50f);
            titleText = titleObj.AddComponent<TextMeshProUGUI>();
            titleText.text = "YOUR HERO HAS FALLEN";
            titleText.fontSize = 32f;
            titleText.fontStyle = FontStyles.Bold;
            titleText.alignment = TextAlignmentOptions.Center;
            titleText.color = new Color(1f, 0.3f, 0.3f);

            // Message
            GameObject msgObj = new GameObject("Message_Text");
            msgObj.transform.SetParent(card.transform, false);
            RectTransform msgRect = msgObj.AddComponent<RectTransform>();
            msgRect.anchoredPosition = new Vector2(0f, 25f);
            msgRect.sizeDelta = new Vector2(420f, 70f);
            messageText = msgObj.AddComponent<TextMeshProUGUI>();
            messageText.text = "The shadows of the castle were too strong this time...\nYet fortune's dice may still turn in your favor.";
            messageText.fontSize = 16f;
            messageText.alignment = TextAlignmentOptions.Center;
            messageText.color = new Color(0.85f, 0.85f, 0.85f);

            // Retry Button
            retryButton = CreateModalButton(card.transform, "Retry_Button", "Try Again", new Vector2(0f, -45f), new Color(0.2f, 0.5f, 0.25f));

            // Return to Village Button
            returnToVillageButton = CreateModalButton(card.transform, "ReturnVillage_Button", "Return to Oakhaven", new Vector2(0f, -105f), new Color(0.3f, 0.3f, 0.4f));

            panel.SetActive(false);
        }

        private Button CreateModalButton(Transform parent, string name, string label, Vector2 pos, Color normalColor)
        {
            return UIFactory.CreateTextButton(parent, name, label, pos, new Vector2(260f, 44f), normalColor);
        }

        #endregion
    }
}
