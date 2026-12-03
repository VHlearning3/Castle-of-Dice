using System;
using UnityEngine;
using UnityEngine.UI;
using TMPro;
using CastleOfTheD20.Audio;
using CastleOfTheD20.Combat;
using CastleOfTheD20.Core;
using CastleOfTheD20.World;

namespace CastleOfTheD20.UI
{
    /// <summary>
    /// The bard's lute panel for the Singing Stones (2026-12-03): five coloured strings (click or keys 1-5),
    /// "Listen again", and three round pips. Each round the stones sing a phrase (the world stones light up
    /// through the caller's note callback) and the bard plays it back; a wrong note replays the round. Before a
    /// round the bard may roll Performance DC 12 ("Feel the rhythm"): on a success the phrase plays at half speed
    /// and the right string glows. ESC steps away. Builds its own overlay canvas on first use.
    /// </summary>
    public class MelodyMinigameUI : MonoBehaviour
    {
        public static MelodyMinigameUI Instance { get; private set; }

        /// <summary>Whether the panel is up (also while its Performance roll is on screen).</summary>
        public static bool IsOpen => Instance != null && Instance.isOpen;

        private enum Phase { Ready, Rolling, Playing, Input, Hold }
        private enum After { Replay, NextRound, Win }

        private const float NormalInterval = 0.6f;
        private const float SlowInterval = 1.2f;
        private const float LeadIn = 0.5f;
        private const float StringWidth = 130f;
        private const float StringHeight = 300f;
        private const float StringGap = 40f;

        private static readonly string[] XpKeys = { "UQ:Bard:1", "UQ:Bard:2", "UQ:Bard:3" };
        private static readonly KeyCode[] Keys = { KeyCode.Alpha1, KeyCode.Alpha2, KeyCode.Alpha3, KeyCode.Alpha4, KeyCode.Alpha5 };

        private GameObject modalRoot;
        private TMP_Text statusText;
        private TMP_Text roundText;
        private Button rhythmButton;
        private TMP_Text rhythmLabel;
        private Button listenButton;
        private TMP_Text listenLabel;
        private readonly Image[] stringImages = new Image[StoneMelody.NoteCount];
        private readonly Image[] stringOutlines = new Image[StoneMelody.NoteCount];
        private readonly float[] flash = new float[StoneMelody.NoteCount];
        private readonly Image[] pips = new Image[3];

        private StoneMelody melody;
        private PlayerUnit bard;
        private Action<int, float> playNote;
        private Action<bool> onFinished;
        private bool isOpen;
        private bool isBuilt;
        private int openedFrame;

        private Phase phase;
        private After after;
        private float timer;
        private float interval;
        private int noteIndex;
        private bool assist;
        private bool rolled;

        /// <summary>
        /// Opens the panel on <paramref name="song"/> for <paramref name="hero"/>. <paramref name="note"/> plays a
        /// stone (index, glow seconds); <paramref name="finished"/> gets true when all rounds are sung back.
        /// </summary>
        public static void Open(StoneMelody song, PlayerUnit hero, Action<int, float> note, Action<bool> finished)
        {
            if (song == null) return;
            EnsureInstance().Begin(song, hero, note, finished);
        }

        /// <summary>The song being played (tests).</summary>
        public static StoneMelody CurrentMelody => Instance != null ? Instance.melody : null;

        /// <summary>Plucks a string (buttons, keys and tests). Only counts while the bard is answering.</summary>
        public void Pluck(int note)
        {
            if (!isOpen || phase != Phase.Input || melody == null || note < 0 || note >= StoneMelody.NoteCount) return;
            playNote?.Invoke(note, 0.5f);
            flash[note] = 1f;
            switch (melody.Press(note))
            {
                case StoneMelody.PressResult.Wrong:
                    Play(SFXClipType.CriticalFailure);
                    statusText.text = "<color=#E07060>A sour note! The stones sing the phrase again.</color>";
                    Hold(After.Replay, 1.2f);
                    break;
                case StoneMelody.PressResult.RoundComplete:
                    Play(SFXClipType.CriticalSuccess);
                    statusText.text = "<color=#F6D578>The stones hum back, pleased.</color>";
                    RefreshRound();
                    Hold(After.NextRound, 1.3f);
                    break;
                case StoneMelody.PressResult.Finished:
                    Play(SFXClipType.QuestComplete);
                    statusText.text = "<color=#F6D578>The last phrase rings on and on...</color>";
                    RefreshRound();
                    Hold(After.Win, 1.5f);
                    break;
            }
        }

        /// <summary>Plays the round's phrase again.</summary>
        public void ListenAgain()
        {
            if (!isOpen || (phase != Phase.Ready && phase != Phase.Input)) return;
            rolled = true;
            StartPhrase();
        }

        /// <summary>Rolls Performance DC 12 before the round ("Feel the rhythm").</summary>
        public void FeelTheRhythm()
        {
            if (!isOpen || rolled || (phase != Phase.Ready && phase != Phase.Input)) return;
            rolled = true;
            phase = Phase.Rolling;
            modalRoot.SetActive(false); // the dice window sits below this canvas
            int round = Mathf.Clamp(melody.Round, 0, XpKeys.Length - 1);
            ClassQuestRoll.Skill(bard, HeroSkill.Performance, SingingStones.RhythmDc, AdvantageType.None, XpKeys[round], OnRhythm);
        }

        /// <summary>Steps away; the song starts this round over next time.</summary>
        public void Close()
        {
            Finish(false);
        }

        private static MelodyMinigameUI EnsureInstance()
        {
            if (Instance == null)
            {
                GameObject root = new GameObject("MelodyMinigameUI");
                Instance = root.AddComponent<MelodyMinigameUI>();
            }
            Instance.BuildUI();
            return Instance;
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
            if (isOpen)
            {
                GameInput.SetExplorationInputEnabled(true);
                ClassQuestMinigames.Closed();
            }
            Instance = null;
        }

        private void Begin(StoneMelody song, PlayerUnit hero, Action<int, float> note, Action<bool> finished)
        {
            if (isOpen) return;
            melody = song;
            bard = hero;
            playNote = note;
            onFinished = finished;
            openedFrame = Time.frameCount;
            isOpen = true;
            modalRoot.SetActive(true);
            GameInput.SetExplorationInputEnabled(false);
            ClassQuestMinigames.Opened();
            EnterReady();
        }

        private void EnterReady()
        {
            phase = Phase.Ready;
            assist = false;
            rolled = false;
            melody.RestartRound();
            int len = melody.CurrentPhrase.Length;
            statusText.text = $"The stones will sing {len} notes. Feel the rhythm first, or just listen.";
            int bonus = bard != null ? HeroAttributes.GetSkillBonus(bard, HeroSkill.Performance) : 0;
            rhythmLabel.text = $"Feel the rhythm (Performance DC {SingingStones.RhythmDc}, {ClassQuestRoll.Signed(bonus)})";
            RefreshRound();
            RefreshButtons();
        }

        private void OnRhythm(DiceResult result)
        {
            if (!isOpen) return;
            modalRoot.SetActive(true);
            GameInput.SetExplorationInputEnabled(false);
            assist = result.isSuccess;
            StartPhrase();
            statusText.text = assist
                ? "<color=#F6D578>You feel the beat. The stones sing slowly for you.</color>"
                : "The rhythm slips away. Listen closely.";
        }

        private void StartPhrase()
        {
            melody.RestartRound();
            phase = Phase.Playing;
            noteIndex = 0;
            timer = LeadIn;
            interval = assist ? SlowInterval : NormalInterval;
            if (!assist) statusText.text = "Listen...";
            RefreshButtons();
        }

        private void Hold(After next, float seconds)
        {
            phase = Phase.Hold;
            after = next;
            timer = seconds;
            RefreshButtons();
        }

        private void Update()
        {
            if (!isOpen) return;
            float dt = Time.unscaledDeltaTime;
            UpdateStrings(dt);

            switch (phase)
            {
                case Phase.Rolling:
                    return;

                case Phase.Playing:
                    timer -= dt;
                    if (timer > 0f) break;
                    int[] phrase = melody.CurrentPhrase;
                    if (noteIndex < phrase.Length)
                    {
                        int n = phrase[noteIndex++];
                        playNote?.Invoke(n, interval * 0.9f);
                        flash[n] = 1f;
                        timer = interval;
                    }
                    else
                    {
                        phase = Phase.Input;
                        statusText.text = "Your turn: play it back on the strings.";
                        RefreshButtons();
                    }
                    break;

                case Phase.Input:
                    for (int i = 0; i < Keys.Length; i++)
                    {
                        if (GameInput.GetKeyDown(Keys[i])) Pluck(i);
                    }
                    break;

                case Phase.Hold:
                    timer -= dt;
                    if (timer > 0f) break;
                    if (after == After.Win)
                    {
                        Finish(true);
                        return;
                    }
                    if (after == After.NextRound) EnterReady();
                    else StartPhrase();
                    break;
            }

            if (isOpen && phase != Phase.Hold && Time.frameCount != openedFrame && GameInput.GetKeyDown(KeyCode.Escape))
            {
                Finish(false);
            }
        }

        private void UpdateStrings(float dt)
        {
            int expected = assist && phase == Phase.Input ? melody.Expected : -1;
            for (int i = 0; i < stringImages.Length; i++)
            {
                if (flash[i] > 0f) flash[i] = Mathf.Max(0f, flash[i] - dt * 3f);
                stringImages[i].color = Color.Lerp(Dim(SingingStones.NoteColors[i]), Color.white, flash[i] * 0.7f);
                stringOutlines[i].enabled = i == expected;
            }
        }

        private void Finish(bool sung)
        {
            if (!isOpen) return;
            isOpen = false;
            Action<bool> callback = onFinished;
            onFinished = null;
            playNote = null;
            modalRoot.SetActive(false);
            GameInput.SetExplorationInputEnabled(true);
            ClassQuestMinigames.Closed();
            if (!sung) melody?.RestartRound();
            callback?.Invoke(sung);
        }

        private void RefreshRound()
        {
            int round = melody.Round;
            int count = melody.RoundCount;
            roundText.text = round >= count ? "All rounds sung" : $"Round {round + 1} of {count}";
            for (int i = 0; i < pips.Length; i++)
            {
                pips[i].color = i < round ? UITheme.GoldAccent : (i == round ? new Color(0.62f, 0.58f, 0.50f, 1f) : new Color(0.18f, 0.15f, 0.12f, 1f));
            }
        }

        private void RefreshButtons()
        {
            bool canAct = phase == Phase.Ready || phase == Phase.Input;
            rhythmButton.gameObject.SetActive(!rolled && canAct);
            listenButton.interactable = canAct;
            listenLabel.text = phase == Phase.Ready ? "Just listen" : "Listen again";
        }

        private static Color Dim(Color c) => new Color(c.r * 0.8f, c.g * 0.8f, c.b * 0.8f, 1f);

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
            modalRoot = new GameObject("MelodyModal", typeof(RectTransform));
            modalRoot.transform.SetParent(transform, false);
            RectTransform dimRect = (RectTransform)modalRoot.transform;
            dimRect.anchorMin = Vector2.zero;
            dimRect.anchorMax = Vector2.one;
            dimRect.offsetMin = Vector2.zero;
            dimRect.offsetMax = Vector2.zero;
            modalRoot.AddComponent<Image>().color = new Color(0f, 0f, 0f, 0.45f);

            RectTransform panel = Rect("MelodyModal_Panel", modalRoot.transform, new Vector2(1040f, 780f), Vector2.zero);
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

            TMP_Text title = Text("Title", panel, "The Singing Stones", 38f, UITheme.GoldAccent, new Vector2(0f, 335f), new Vector2(900f, 50f));
            title.fontStyle = FontStyles.Bold;

            roundText = Text("Round", panel, string.Empty, 22f, UITheme.CreamText, new Vector2(-90f, 282f), new Vector2(300f, 30f));
            for (int i = 0; i < pips.Length; i++)
            {
                RectTransform pip = Rect("Pip" + (i + 1), panel, new Vector2(26f, 26f), new Vector2(90f + i * 40f, 282f));
                pips[i] = pip.gameObject.AddComponent<Image>();
            }

            statusText = Text("Status", panel, string.Empty, 23f, UITheme.CreamText, new Vector2(0f, 228f), new Vector2(940f, 60f));
            statusText.enableWordWrapping = true;

            // The lute's five strings
            float startX = -2f * (StringWidth + StringGap);
            for (int i = 0; i < StoneMelody.NoteCount; i++)
            {
                int note = i;
                RectTransform holder = Rect("String" + (i + 1), panel, new Vector2(StringWidth + 12f, StringHeight + 12f), new Vector2(startX + i * (StringWidth + StringGap), 25f));
                Image outline = holder.gameObject.AddComponent<Image>();
                outline.color = UITheme.CoinGold;
                outline.enabled = false;
                stringOutlines[i] = outline;

                RectTransform face = Rect("Face", holder, new Vector2(StringWidth, StringHeight), Vector2.zero);
                Image image = face.gameObject.AddComponent<Image>();
                image.color = Dim(SingingStones.NoteColors[i]);
                stringImages[i] = image;
                Button button = face.gameObject.AddComponent<Button>();
                button.targetGraphic = image;
                button.transition = Selectable.Transition.None;
                Navigation nav = button.navigation;
                nav.mode = Navigation.Mode.None;
                button.navigation = nav;
                button.onClick.AddListener(() => Pluck(note));

                // A thin dark "string" down the middle of each coloured fret
                RectTransform wire = Rect("Wire", face, new Vector2(6f, StringHeight - 30f), Vector2.zero);
                Image wireImage = wire.gameObject.AddComponent<Image>();
                wireImage.color = new Color(0.12f, 0.09f, 0.07f, 0.85f);
                wireImage.raycastTarget = false;

                TMP_Text label = Text("Key", face, (i + 1) + "\n" + StoneNotes.Names[i], 30f, new Color(0.12f, 0.09f, 0.07f, 1f), new Vector2(0f, -StringHeight * 0.5f + 48f), new Vector2(StringWidth - 10f, 80f));
                label.fontStyle = FontStyles.Bold;
            }

            rhythmButton = MakeButton("Rhythm", panel, new Vector2(-150f, -225f), new Vector2(560f, 64f), out rhythmLabel);
            rhythmButton.onClick.AddListener(FeelTheRhythm);
            listenButton = MakeButton("Listen", panel, new Vector2(300f, -225f), new Vector2(260f, 64f), out listenLabel);
            listenButton.onClick.AddListener(ListenAgain);

            Text("Hint", panel, "Play the phrase back on the strings (keys 1-5).     ESC: step away", 18f, UITheme.ParchmentText, new Vector2(0f, -320f), new Vector2(940f, 28f));

            modalRoot.SetActive(false);
        }

        private static Button MakeButton(string name, Transform parent, Vector2 position, Vector2 size, out TMP_Text label)
        {
            RectTransform rect = Rect(name, parent, size, position);
            Image image = rect.gameObject.AddComponent<Image>();
            image.color = new Color(0.30f, 0.22f, 0.13f, 1f);
            Button button = rect.gameObject.AddComponent<Button>();
            button.targetGraphic = image;
            Navigation nav = button.navigation;
            nav.mode = Navigation.Mode.None;
            button.navigation = nav;
            label = Text("Label", rect, string.Empty, 22f, UITheme.CreamText, Vector2.zero, size - new Vector2(16f, 8f));
            return button;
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
