using UnityEngine;
using UnityEngine.UI;
using TMPro;
using CastleOfTheD20.Combat;
using CastleOfTheD20.Core;
using CastleOfTheD20.Data;
using CastleOfTheD20.World;

namespace CastleOfTheD20.UI
{
    /// <summary>
    /// The party's portraits down the left edge of the screen, Baldur's Gate 3 style (Vili, 2026-11-29; column and
    /// fights 2026-11-30). One framed portrait per hero of the chosen crew in roster order (F1-F3), each with an HP bar
    /// and "26/26", the level and the key. The hero you control (in a fight: the hero whose turn it is) has the gold
    /// frame; a downed hero greys out. While exploring a click or the key takes control of that hero
    /// (<see cref="PartySwitch"/>). Shown whenever more than one hero travels: under the hero card while exploring,
    /// under the turn order in a fight. Built in code under the PlayerHUD, no scene changes.
    /// </summary>
    public class PartyFrameUI : MonoBehaviour
    {
        public const string RootName = "Party_Frame";
        public const float PortraitSize = 84f;
        public const float HpBarHeight = 16f;
        public const float SlotHeight = PortraitSize + 4f + HpBarHeight;
        public const float SlotSpacing = 12f;
        public const float LeftMargin = 24f;
        /// <summary>Exploring: the column's top, below the hero card, its status badges and the [C] hint.</summary>
        public const float ExploringTop = -214f;
        private const float GapUnderTurnOrder = 18f;
        private const int MaxSlots = Party.MaxSize;

        private const float RefreshInterval = 0.2f;
        private static readonly Color FrameIdle = new Color(0.36f, 0.30f, 0.22f, 0.95f);
        private static readonly Color FrameLeader = new Color(0.98f, 0.80f, 0.30f, 1f);
        private static readonly Color PortraitBack = new Color(0.06f, 0.05f, 0.05f, 0.92f);
        private static readonly Color HpHigh = new Color(0.30f, 0.72f, 0.30f, 1f);
        private static readonly Color HpLow = new Color(0.82f, 0.22f, 0.18f, 1f);
        private static readonly Color Downed = new Color(0.35f, 0.35f, 0.38f, 1f);

        private class Slot
        {
            public CharacterClassType classType;
            public GameObject root;
            public Image frame;
            public Image portrait;
            public Image hpFill;
            public TMP_Text hpText;
            public TMP_Text level;
            public TMP_Text key;
            public TMP_Text downLabel;
            public GameObject levelUpBadge;
            public bool shownLevelUp;
            public int shownHp = int.MinValue, shownMax = int.MinValue, shownLevel = int.MinValue;
            public bool shownLeader;
            public bool shownDown;
            public bool shownPresent = true;
        }

        private readonly Slot[] slots = new Slot[MaxSlots];
        private readonly CharacterClassType[] builtFor = new CharacterClassType[MaxSlots];
        private int builtCount = -1;
        private CanvasGroup group;
        private RectTransform rect;
        private float nextRefresh;
        private bool shown = true;
        private static readonly Vector3[] Corners = new Vector3[4];

        /// <summary>Builds the frame under <paramref name="hud"/> once and returns it.</summary>
        public static PartyFrameUI Ensure(Transform hud)
        {
            if (hud == null) return null;
            Transform existing = hud.Find(RootName);
            if (existing != null)
            {
                PartyFrameUI found = existing.GetComponent<PartyFrameUI>();
                if (found != null)
                {
                    found.RebuildIfCrewChanged();
                    return found;
                }
            }

            GameObject root = existing != null ? existing.gameObject : new GameObject(RootName, typeof(RectTransform));
            root.transform.SetParent(hud, false);
            RectTransform r = (RectTransform)root.transform;
            r.anchorMin = r.anchorMax = new Vector2(0f, 1f);
            r.pivot = new Vector2(0f, 1f);
            r.anchoredPosition = new Vector2(LeftMargin, ExploringTop);
            r.sizeDelta = new Vector2(PortraitSize, MaxSlots * SlotHeight + (MaxSlots - 1) * SlotSpacing);

            // Explicit checks: in the Editor GetComponent returns a fake null that ?? does not see
            PartyFrameUI frame = root.GetComponent<PartyFrameUI>();
            if (frame == null) frame = root.AddComponent<PartyFrameUI>();
            frame.rect = r;
            frame.RebuildIfCrewChanged();
            return frame;
        }

        /// <summary>
        /// The slots follow the chosen crew (2026-11-30): built for the crew of the moment, rebuilt when it changes,
        /// so a party picked on the main menu after the HUD woke up still gets its own portraits.
        /// </summary>
        private void RebuildIfCrewChanged()
        {
            CharacterClassType[] members = PartySwitch.CurrentMembers();
            int count = Mathf.Min(members.Length, MaxSlots);
            bool same = count == builtCount;
            for (int i = 0; same && i < count; i++) same = builtFor[i] == members[i];
            if (same) return;

            for (int i = transform.childCount - 1; i >= 0; i--)
            {
                if (Application.isPlaying) Destroy(transform.GetChild(i).gameObject);
                else DestroyImmediate(transform.GetChild(i).gameObject);
            }
            group = GetComponent<CanvasGroup>();
            if (group == null) group = gameObject.AddComponent<CanvasGroup>();
            if (rect == null) rect = (RectTransform)transform;

            for (int i = 0; i < MaxSlots; i++)
            {
                slots[i] = i < count ? BuildSlot(i, members[i]) : null;
                if (i < count) builtFor[i] = members[i];
            }
            builtCount = count;
            shown = !shown;          // force the next SetShown to apply
            SetShown(!shown);
            nextRefresh = 0f;
        }

        private Slot BuildSlot(int index, CharacterClassType classType)
        {
            var slot = new Slot { classType = classType };
            GameObject root = new GameObject("Party_Slot_" + classType, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(Button));
            root.transform.SetParent(transform, false);
            RectTransform r = (RectTransform)root.transform;
            r.anchorMin = r.anchorMax = new Vector2(0f, 1f);
            r.pivot = new Vector2(0f, 1f);
            r.anchoredPosition = new Vector2(0f, -index * (SlotHeight + SlotSpacing));
            r.sizeDelta = new Vector2(PortraitSize, PortraitSize);
            slot.root = root;
            slot.frame = root.GetComponent<Image>();
            slot.frame.sprite = HudShapes.RoundedSquare;
            slot.frame.type = Image.Type.Sliced;
            slot.frame.pixelsPerUnitMultiplier = 1.5f;
            slot.frame.color = FrameIdle;

            Button button = root.GetComponent<Button>();
            button.targetGraphic = slot.frame;
            CharacterClassType captured = classType;
            button.onClick.AddListener(() =>
            {
                // In a fight the turn order decides who acts; switching is for exploring
                if (GameManager.Instance != null && GameManager.Instance.CurrentMode == GamePlayMode.Combat) return;
                PartySwitch.SwitchTo(captured);
            });

            Image back = Child("Portrait_Back", root.transform, 3f, PortraitBack);
            back.sprite = HudShapes.RoundedSquare;
            back.type = Image.Type.Sliced;
            back.pixelsPerUnitMultiplier = 1.8f;

            slot.portrait = Child("Portrait", root.transform, 5f, Color.white);
            slot.portrait.sprite = HeroOrbUI.PortraitFor(classType);
            slot.portrait.preserveAspect = true;

            // HP bar under the portrait, with "26/26" on it
            GameObject track = new GameObject("HP_Track", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            track.transform.SetParent(root.transform, false);
            RectTransform trackRect = (RectTransform)track.transform;
            trackRect.anchorMin = new Vector2(0f, 0f);
            trackRect.anchorMax = new Vector2(1f, 0f);
            trackRect.pivot = new Vector2(0.5f, 1f);
            trackRect.anchoredPosition = new Vector2(0f, -4f);
            trackRect.sizeDelta = new Vector2(0f, HpBarHeight);
            Image trackImage = track.GetComponent<Image>();
            trackImage.sprite = HudShapes.RoundedSquare;
            trackImage.type = Image.Type.Sliced;
            trackImage.pixelsPerUnitMultiplier = 3f;
            trackImage.color = new Color(0.05f, 0.04f, 0.04f, 0.92f);
            trackImage.raycastTarget = false;

            slot.hpFill = Child("HP_Fill", track.transform, 2f, HpHigh);
            slot.hpFill.sprite = HudShapes.RoundedSquare;
            slot.hpFill.type = Image.Type.Sliced;
            slot.hpFill.pixelsPerUnitMultiplier = 4f;

            slot.hpText = Label("HP_Text", track.transform, 13f, TextAlignmentOptions.Center);
            Stretch(slot.hpText.rectTransform, 0f);

            // Level (bottom left) and key (top right) on the portrait's corners
            slot.level = Label("Level", root.transform, 14f, TextAlignmentOptions.BottomLeft);
            Stretch(slot.level.rectTransform, 6f);
            slot.key = Label("Key", root.transform, 12f, TextAlignmentOptions.TopRight);
            Stretch(slot.key.rectTransform, 6f);
            slot.key.text = "F" + (index + 1);
            slot.key.color = new Color(0.90f, 0.84f, 0.66f, 1f);

            slot.downLabel = Label("Downed", root.transform, 15f, TextAlignmentOptions.Center);
            Stretch(slot.downLabel.rectTransform, 0f);
            slot.downLabel.text = "DOWN";
            slot.downLabel.color = new Color(0.95f, 0.35f, 0.30f, 1f);
            slot.downLabel.gameObject.SetActive(false);

            slot.levelUpBadge = BuildLevelUpBadge(root.transform, classType);
            slot.levelUpBadge.SetActive(false);
            return slot;
        }

        public const string LevelUpBadgeName = "LevelUp_Badge";
        private static readonly Color BadgeGold = new Color(0.98f, 0.80f, 0.30f, 1f);

        /// <summary>
        /// "LEVEL UP" on the top of the portrait (BG3's level up ready mark, playtest 2026-12-01): the hero reached a
        /// level whose pick is still to be made. A click opens that hero's level-up window.
        /// </summary>
        private static GameObject BuildLevelUpBadge(Transform parent, CharacterClassType classType)
        {
            GameObject badge = new GameObject(LevelUpBadgeName, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(Button));
            badge.transform.SetParent(parent, false);
            RectTransform r = (RectTransform)badge.transform;
            r.anchorMin = new Vector2(0f, 1f);
            r.anchorMax = new Vector2(1f, 1f);
            r.pivot = new Vector2(0.5f, 0.5f);
            r.anchoredPosition = new Vector2(0f, -2f);
            r.sizeDelta = new Vector2(8f, 22f);

            Image back = badge.GetComponent<Image>();
            back.sprite = HudShapes.RoundedSquare;
            back.type = Image.Type.Sliced;
            back.pixelsPerUnitMultiplier = 3f;
            back.color = BadgeGold;
            back.raycastTarget = true;

            Button button = badge.GetComponent<Button>();
            button.targetGraphic = back;
            CharacterClassType captured = classType;
            button.onClick.AddListener(() => OpenLevelUp(captured));

            TMP_Text text = Label("Text", badge.transform, 13f, TextAlignmentOptions.Center);
            Stretch(text.rectTransform, 0f);
            text.text = "LEVEL UP";
            text.color = new Color(0.16f, 0.10f, 0.04f, 1f);
            text.outlineWidth = 0f;
            return badge;
        }

        /// <summary>Opens the level-up window of the hero of <paramref name="classType"/> (the badge's click).</summary>
        public static bool OpenLevelUp(CharacterClassType classType)
        {
            PlayerUnit hero = HeroFor(classType);
            LevelUpUIController ui = LevelUpUIController.Instance;
            return hero != null && ui != null && ui.OpenPendingFor(hero);
        }

        /// <summary>Whether <paramref name="hero"/> has a level-up pick waiting that no window is showing yet.</summary>
        public static bool HasLevelUpReady(PlayerUnit hero)
        {
            if (hero == null) return false;
            PlayerDataSO data = hero.OwnProgression;
            if (data == null || data.PendingLevelUps <= 0) return false;
            LevelUpUIController ui = LevelUpUIController.Instance;
            return ui == null || (!ui.IsModalOpen && !ui.IsQueuedFor(hero));
        }

        private static Image Child(string name, Transform parent, float inset, Color colour)
        {
            GameObject go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            go.transform.SetParent(parent, false);
            RectTransform r = (RectTransform)go.transform;
            r.anchorMin = Vector2.zero;
            r.anchorMax = Vector2.one;
            r.offsetMin = new Vector2(inset, inset);
            r.offsetMax = new Vector2(-inset, -inset);
            Image image = go.GetComponent<Image>();
            image.color = colour;
            image.raycastTarget = false;
            return image;
        }

        private static void Stretch(RectTransform r, float inset)
        {
            r.anchorMin = Vector2.zero;
            r.anchorMax = Vector2.one;
            r.pivot = new Vector2(0.5f, 0.5f);
            r.offsetMin = new Vector2(inset, inset * 0.5f);
            r.offsetMax = new Vector2(-inset, -inset * 0.5f);
        }

        private static TMP_Text Label(string name, Transform parent, float size, TextAlignmentOptions align)
        {
            GameObject go = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI));
            go.transform.SetParent(parent, false);
            TMP_Text text = go.GetComponent<TMP_Text>();
            text.fontSize = size;
            text.fontStyle = FontStyles.Bold;
            text.alignment = align;
            text.color = UITheme.CreamText;
            text.raycastTarget = false;
            text.textWrappingMode = TextWrappingModes.NoWrap;
            text.outlineWidth = 0.25f;
            text.outlineColor = new Color32(0, 0, 0, 255);
            return text;
        }

        private void Update()
        {
            for (int i = 0; i < builtCount; i++)
            {
                if (GameInput.IsPartySlotHotkeyPressed(i))
                {
                    PartySwitch.SwitchTo(PartySwitch.SlotClass(i));
                    nextRefresh = 0f;
                }
            }

            if (Time.unscaledTime < nextRefresh) return;
            nextRefresh = Time.unscaledTime + RefreshInterval;
            Refresh();
        }

        /// <summary>The live hero shown in a slot: the leader or that class's companion, or null.</summary>
        public static PlayerUnit HeroFor(CharacterClassType classType)
        {
            PlayerUnit leader = Party.Leader;
            if (leader != null && leader.CharacterClass != null && leader.CharacterClass.ClassType == classType) return leader;
            return PartySpawner.Instance != null ? PartySpawner.Instance.FindCompanion(classType) : null;
        }

        /// <summary>Re-reads every slot (cheap: texts change only when a number does).</summary>
        public void Refresh()
        {
            RebuildIfCrewChanged();
            bool fighting = GameManager.Instance != null && GameManager.Instance.CurrentMode == GamePlayMode.Combat;
            int present = 0;
            for (int i = 0; i < MaxSlots; i++)
            {
                if (slots[i] != null && HeroFor(slots[i].classType) != null) present++;
            }
            SetShown(present > 1);
            if (!shown) return;
            PlaceColumn(fighting);

            // In a fight the gold frame follows the turn; while exploring it marks the hero you control
            PlayerUnit marked = fighting ? Party.Acting : Party.Leader;
            int row = 0;
            for (int i = 0; i < MaxSlots; i++)
            {
                Slot slot = slots[i];
                if (slot == null) continue;
                PlayerUnit hero = HeroFor(slot.classType);
                bool isPresent = hero != null;
                if (isPresent != slot.shownPresent)
                {
                    slot.shownPresent = isPresent;
                    slot.root.SetActive(isPresent);
                }
                if (!isPresent) continue;

                // Present heroes stack without gaps
                ((RectTransform)slot.root.transform).anchoredPosition = new Vector2(0f, -row * (SlotHeight + SlotSpacing));
                row++;

                bool isMarked = hero == marked;
                if (isMarked != slot.shownLeader)
                {
                    slot.shownLeader = isMarked;
                    slot.frame.color = isMarked ? FrameLeader : FrameIdle;
                }

                bool down = hero.IsDowned || hero.IsDead || !hero.IsAlive;
                if (down != slot.shownDown)
                {
                    slot.shownDown = down;
                    slot.portrait.color = down ? Downed : Color.white;
                    slot.downLabel.gameObject.SetActive(down);
                }

                int hp = Mathf.Max(0, hero.CurrentHP), max = Mathf.Max(1, hero.MaxHP);
                if (hp != slot.shownHp || max != slot.shownMax)
                {
                    slot.shownHp = hp;
                    slot.shownMax = max;
                    float ratio = Mathf.Clamp01((float)hp / max);
                    RectTransform fillRect = (RectTransform)slot.hpFill.transform;
                    fillRect.anchorMax = new Vector2(ratio, 1f);
                    slot.hpFill.enabled = ratio > 0f;
                    slot.hpFill.color = ratio > 0.5f ? HpHigh : HpLow;
                    slot.hpText.text = hp + "/" + max;
                }

                if (hero.Level != slot.shownLevel)
                {
                    slot.shownLevel = hero.Level;
                    slot.level.text = "Lv" + hero.Level;
                }

                // LEVEL UP while a pick waits (picked while exploring, not mid-fight)
                bool ready = !fighting && HasLevelUpReady(hero);
                if (ready != slot.shownLevelUp)
                {
                    slot.shownLevelUp = ready;
                    if (slot.levelUpBadge != null) slot.levelUpBadge.SetActive(ready);
                }
            }
        }

        /// <summary>Tests: the hero class slot <paramref name="index"/> answers to.</summary>
        public CharacterClassType SlotClassShown(int index) => slots[index] != null ? slots[index].classType : default;

        /// <summary>Exploring: under the hero card. Fighting: just under the turn order list on the left.</summary>
        private void PlaceColumn(bool fighting)
        {
            if (rect == null) rect = (RectTransform)transform;
            float top = ExploringTop;
            RectTransform parent = rect.parent as RectTransform;
            RectTransform rail = fighting && CombatHud.Instance != null ? CombatHud.Instance.Rail : null;
            if (rail != null && parent != null && rail.gameObject.activeInHierarchy)
            {
                rail.GetWorldCorners(Corners);
                float railBottom = parent.InverseTransformPoint(Corners[0]).y;
                top = railBottom - parent.rect.yMax - GapUnderTurnOrder;
            }
            Vector2 wanted = new Vector2(LeftMargin, top);
            if ((rect.anchoredPosition - wanted).sqrMagnitude > 0.25f) rect.anchoredPosition = wanted;
        }

        private void SetShown(bool show)
        {
            if (shown == show) return;
            shown = show;
            if (group == null) group = GetComponent<CanvasGroup>();
            if (group == null) return;
            group.alpha = show ? 1f : 0f;
            group.blocksRaycasts = show;
            group.interactable = show;
        }

        /// <summary>Tests: whether the frame is visible.</summary>
        public bool IsShown => shown;

        /// <summary>Tests: how many portraits the column holds (the chosen crew).</summary>
        public int SlotCount => builtCount;

        /// <summary>Tests: whether slot <paramref name="index"/> shows the LEVEL UP mark.</summary>
        public bool SlotShowsLevelUp(int index) => slots[index] != null && slots[index].shownLevelUp;

        /// <summary>Tests: whether slot <paramref name="index"/> shows the gold frame.</summary>
        public bool SlotIsLeader(int index) => slots[index] != null && slots[index].shownLeader;

        /// <summary>Tests: the portrait (frame) of slot <paramref name="index"/>, or null.</summary>
        public RectTransform SlotRect(int index) => slots[index] != null ? (RectTransform)slots[index].root.transform : null;
    }
}
