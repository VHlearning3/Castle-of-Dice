using System;
using UnityEngine;
using UnityEngine.UI;
using TMPro;
using CastleOfTheD20.Audio;
using CastleOfTheD20.Combat;
using CastleOfTheD20.Core;
using CastleOfTheD20.UI;

namespace CastleOfTheD20.World
{
    /// <summary>
    /// The party board's window in the Unique quests test scene (2026-12-03): "Lead with ..." for the seven newer
    /// heroes and the original three. Code-built like TomeShelfMinigameUI; counts as a quest panel while open
    /// (<see cref="ClassQuestMinigames"/>), so party switching waits until it closes.
    /// </summary>
    public class UniqueQuestsPartyPanel : MonoBehaviour
    {
        public static UniqueQuestsPartyPanel Instance { get; private set; }

        /// <summary>Whether the window is up.</summary>
        public static bool IsOpen => Instance != null && Instance.modalRoot != null && Instance.modalRoot.activeSelf;

        private GameObject modalRoot;
        private TMP_Text leaderText;
        private readonly Button[] buttons = new Button[UniqueQuestsPartyBoard.BoardOrder.Length];
        private readonly TMP_Text[] labels = new TMP_Text[UniqueQuestsPartyBoard.BoardOrder.Length];
        private Action<CharacterClassType> onPicked;
        private bool isBuilt;
        private int openedFrame;

        /// <summary>Opens the window; <paramref name="picked"/> runs after it has closed.</summary>
        public static void Open(Action<CharacterClassType> picked)
        {
            if (Instance == null)
            {
                GameObject root = new GameObject("UniqueQuestsPartyPanel");
                Instance = root.AddComponent<UniqueQuestsPartyPanel>();
            }
            Instance.Begin(picked);
        }

        /// <summary>Closes without a pick.</summary>
        public void Close() => Finish(null);

        /// <summary>Picks the hero in row <paramref name="index"/> (tests and the buttons).</summary>
        public void Pick(int index)
        {
            if (index < 0 || index >= UniqueQuestsPartyBoard.BoardOrder.Length) return;
            Finish(UniqueQuestsPartyBoard.BoardOrder[index]);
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
            if (IsOpen)
            {
                GameInput.SetExplorationInputEnabled(true);
                ClassQuestMinigames.Closed();
            }
            Instance = null;
        }

        private void Begin(Action<CharacterClassType> picked)
        {
            BuildUI();
            if (IsOpen) return;
            onPicked = picked;
            openedFrame = Time.frameCount;
            Refresh();
            modalRoot.SetActive(true);
            GameInput.SetExplorationInputEnabled(false);
            ClassQuestMinigames.Opened();
            Play(SFXClipType.ButtonClick);
        }

        private void Update()
        {
            if (!IsOpen) return;
            if (Time.frameCount != openedFrame && GameInput.GetKeyDown(KeyCode.Escape)) Finish(null);
        }

        private void Finish(CharacterClassType? picked)
        {
            if (!IsOpen) return;
            Action<CharacterClassType> callback = onPicked;
            onPicked = null;
            modalRoot.SetActive(false);
            GameInput.SetExplorationInputEnabled(true);
            ClassQuestMinigames.Closed();
            if (picked.HasValue)
            {
                Play(SFXClipType.ButtonClick);
                callback?.Invoke(picked.Value);
            }
        }

        private void Refresh()
        {
            PlayerUnit leader = Party.Leader;
            CharacterClassType? current = leader != null && leader.CharacterClass != null ? leader.CharacterClass.ClassType : (CharacterClassType?)null;
            leaderText.text = current.HasValue
                ? $"Leading now: <color=#F6D578>{UniqueQuestsPartyBoard.HeroName(current.Value)}</color>"
                : "No hero leads.";
            for (int i = 0; i < labels.Length; i++)
            {
                CharacterClassType cls = UniqueQuestsPartyBoard.BoardOrder[i];
                bool inParty = Party.Find(cls) != null;
                string tail = current.HasValue && current.Value == cls ? "  (leads)" : inParty ? "  (in party)" : string.Empty;
                labels[i].text = $"Lead with {UniqueQuestsPartyBoard.HeroName(cls)} <size=70%>({cls})</size>{tail}";
            }
        }

        private static void Play(SFXClipType clip)
        {
            SFXManager.Instance?.PlaySFX(clip, Vector3.zero);
        }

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
            modalRoot = new GameObject("UniqueQuestsPartyModal", typeof(RectTransform));
            modalRoot.transform.SetParent(transform, false);
            RectTransform dimRect = (RectTransform)modalRoot.transform;
            dimRect.anchorMin = Vector2.zero;
            dimRect.anchorMax = Vector2.one;
            dimRect.offsetMin = Vector2.zero;
            dimRect.offsetMax = Vector2.zero;
            modalRoot.AddComponent<Image>().color = new Color(0f, 0f, 0f, 0.6f);

            RectTransform panel = Rect("UniqueQuestsPartyModal_Panel", modalRoot.transform, new Vector2(820f, 900f), Vector2.zero);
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

            TMP_Text title = Text("Title", panel, "The Party Board", 38f, UITheme.GoldAccent, new Vector2(0f, 395f), new Vector2(700f, 50f));
            title.fontStyle = FontStyles.Bold;
            Text("Subtitle", panel, "Each hero's own quest is offered only to that hero when they lead.", 19f, UITheme.ParchmentText, new Vector2(0f, 350f), new Vector2(720f, 30f)).fontStyle = FontStyles.Italic;
            leaderText = Text("Leader", panel, string.Empty, 22f, UITheme.CreamText, new Vector2(0f, 312f), new Vector2(720f, 32f));

            const float rowHeight = 54f;
            const float gap = 8f;
            float y = 252f;
            for (int i = 0; i < buttons.Length; i++)
            {
                if (i == 7)
                {
                    Text("Originals", panel, "The original three", 18f, UITheme.SoftText, new Vector2(0f, y - 6f), new Vector2(600f, 26f));
                    y -= 30f;
                }
                int index = i;
                RectTransform row = Rect("Hero_" + UniqueQuestsPartyBoard.BoardOrder[i], panel, new Vector2(640f, rowHeight), new Vector2(0f, y));
                Image bg = row.gameObject.AddComponent<Image>();
                bg.color = i < 7 ? new Color(0.22f, 0.17f, 0.11f, 0.95f) : new Color(0.15f, 0.15f, 0.18f, 0.95f);
                Button b = row.gameObject.AddComponent<Button>();
                b.targetGraphic = bg;
                ColorBlock colors = b.colors;
                colors.highlightedColor = new Color(1.35f, 1.25f, 1f, 1f);
                b.colors = colors;
                b.onClick.AddListener(() => Pick(index));
                buttons[i] = b;
                labels[i] = Text("Label", row, string.Empty, 24f, UITheme.CreamText, Vector2.zero, new Vector2(620f, rowHeight));
                y -= rowHeight + gap;
            }

            RectTransform close = Rect("Close", panel, new Vector2(220f, 46f), new Vector2(0f, -405f));
            Image closeBg = close.gameObject.AddComponent<Image>();
            closeBg.color = new Color(0.35f, 0.12f, 0.10f, 0.95f);
            Button closeButton = close.gameObject.AddComponent<Button>();
            closeButton.targetGraphic = closeBg;
            closeButton.onClick.AddListener(Close);
            Text("Label", close, "Close (Esc)", 22f, UITheme.CreamText, Vector2.zero, new Vector2(210f, 46f));

            modalRoot.SetActive(false);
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
            return tmp;
        }

        #endregion
    }
}
