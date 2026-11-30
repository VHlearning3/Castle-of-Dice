using UnityEngine;
using UnityEngine.UI;
using TMPro;
using CastleOfTheD20.Combat;
using CastleOfTheD20.Core;
using CastleOfTheD20.World;

namespace CastleOfTheD20.UI
{
    /// <summary>
    /// The party's portraits while exploring (Vili, 2026-11-29; BG3 style): the party's three heroes in portrait
    /// order (<see cref="PartySwitch.SlotClass"/>) to the right of the hero card, each with HP, level and its key (F1-F3). The hero you control has a gold
    /// frame; a click or the key takes control of that hero (<see cref="PartySwitch"/>). Hidden in fights and
    /// when travelling alone. Built in code under the PlayerHUD, no scene changes.
    /// </summary>
    public class PartyFrameUI : MonoBehaviour
    {
        public const string RootName = "Party_Frame";
        public const float SlotSize = 72f;
        public const float SlotSpacing = 10f;

        private const float RefreshInterval = 0.25f;
        private static readonly Color FrameIdle = new Color(0.30f, 0.26f, 0.20f, 0.95f);
        private static readonly Color FrameLeader = new Color(0.96f, 0.78f, 0.25f, 1f);
        private static readonly Color HpHigh = new Color(0.25f, 0.72f, 0.30f, 1f);
        private static readonly Color HpLow = new Color(0.80f, 0.20f, 0.18f, 1f);

        private class Slot
        {
            public CharacterClassType classType;
            public GameObject root;
            public Image frame;
            public Image portrait;
            public Image hpFill;
            public TMP_Text level;
            public int shownHp = int.MinValue, shownMax = int.MinValue, shownLevel = int.MinValue;
            public bool shownLeader;
            public bool shownPresent = true;
        }

        private readonly Slot[] slots = new Slot[3];
        private CanvasGroup group;
        private float nextRefresh;
        private bool shown = true;

        /// <summary>Builds the frame under <paramref name="hud"/> once and returns it.</summary>
        public static PartyFrameUI Ensure(Transform hud)
        {
            if (hud == null) return null;
            Transform existing = hud.Find(RootName);
            if (existing != null)
            {
                PartyFrameUI found = existing.GetComponent<PartyFrameUI>();
                if (found != null) return found;
            }

            GameObject root = existing != null ? existing.gameObject : new GameObject(RootName, typeof(RectTransform));
            root.transform.SetParent(hud, false);
            RectTransform rect = (RectTransform)root.transform;
            rect.anchorMin = rect.anchorMax = new Vector2(0f, 1f);
            rect.pivot = new Vector2(0f, 1f);
            rect.anchoredPosition = new Vector2(24f + 460f + 14f, -18f); // right of the 460 px hero card
            rect.sizeDelta = new Vector2(3f * SlotSize + 2f * SlotSpacing, SlotSize + 34f);

            // Explicit checks: in the Editor GetComponent returns a fake null that ?? does not see
            PartyFrameUI frame = root.GetComponent<PartyFrameUI>();
            if (frame == null) frame = root.AddComponent<PartyFrameUI>();
            frame.Build();
            return frame;
        }

        private void Build()
        {
            for (int i = transform.childCount - 1; i >= 0; i--)
            {
                if (Application.isPlaying) Destroy(transform.GetChild(i).gameObject);
                else DestroyImmediate(transform.GetChild(i).gameObject);
            }
            group = GetComponent<CanvasGroup>();
            if (group == null) group = gameObject.AddComponent<CanvasGroup>();

            for (int i = 0; i < slots.Length; i++)
            {
                slots[i] = BuildSlot(i, PartySwitch.SlotClass(i));
            }
        }

        private Slot BuildSlot(int index, CharacterClassType classType)
        {
            var slot = new Slot { classType = classType };
            GameObject root = new GameObject("Party_Slot_" + classType, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(Button));
            root.transform.SetParent(transform, false);
            RectTransform rect = (RectTransform)root.transform;
            rect.anchorMin = rect.anchorMax = new Vector2(0f, 1f);
            rect.pivot = new Vector2(0f, 1f);
            rect.anchoredPosition = new Vector2(index * (SlotSize + SlotSpacing), 0f);
            rect.sizeDelta = new Vector2(SlotSize, SlotSize);
            slot.root = root;
            slot.frame = root.GetComponent<Image>();
            slot.frame.color = FrameIdle;

            Button button = root.GetComponent<Button>();
            button.targetGraphic = slot.frame;
            // The slot's hero is read on click: the party can be picked after the frame was built
            button.onClick.AddListener(() => PartySwitch.SwitchTo(slot.classType));

            GameObject pic = new GameObject("Portrait", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            pic.transform.SetParent(root.transform, false);
            RectTransform picRect = (RectTransform)pic.transform;
            picRect.anchorMin = Vector2.zero;
            picRect.anchorMax = Vector2.one;
            picRect.offsetMin = new Vector2(4f, 4f);
            picRect.offsetMax = new Vector2(-4f, -4f);
            slot.portrait = pic.GetComponent<Image>();
            slot.portrait.sprite = HeroOrbUI.PortraitFor(classType);
            slot.portrait.preserveAspect = true;
            slot.portrait.raycastTarget = false;

            // HP bar under the portrait
            GameObject track = new GameObject("HP_Track", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            track.transform.SetParent(root.transform, false);
            RectTransform trackRect = (RectTransform)track.transform;
            trackRect.anchorMin = new Vector2(0f, 0f);
            trackRect.anchorMax = new Vector2(1f, 0f);
            trackRect.pivot = new Vector2(0.5f, 1f);
            trackRect.anchoredPosition = new Vector2(0f, -4f);
            trackRect.sizeDelta = new Vector2(0f, 8f);
            Image trackImage = track.GetComponent<Image>();
            trackImage.color = new Color(0.08f, 0.08f, 0.08f, 0.9f);
            trackImage.raycastTarget = false;

            GameObject fill = new GameObject("HP_Fill", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            fill.transform.SetParent(track.transform, false);
            RectTransform fillRect = (RectTransform)fill.transform;
            fillRect.anchorMin = Vector2.zero;
            fillRect.anchorMax = Vector2.one;
            fillRect.offsetMin = new Vector2(1f, 1f);
            fillRect.offsetMax = new Vector2(-1f, -1f);
            slot.hpFill = fill.GetComponent<Image>();
            slot.hpFill.color = HpHigh;
            slot.hpFill.raycastTarget = false;

            slot.level = Label("Level", root.transform, new Vector2(0f, -16f), 13f, TextAlignmentOptions.Left);
            TMP_Text key = Label("Key", root.transform, new Vector2(0f, -16f), 13f, TextAlignmentOptions.Right);
            key.text = "F" + (index + 1);
            key.color = new Color(0.85f, 0.80f, 0.65f, 1f);
            return slot;
        }

        private static TMP_Text Label(string name, Transform parent, Vector2 offset, float size, TextAlignmentOptions align)
        {
            GameObject go = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI));
            go.transform.SetParent(parent, false);
            RectTransform rect = (RectTransform)go.transform;
            rect.anchorMin = new Vector2(0f, 0f);
            rect.anchorMax = new Vector2(1f, 0f);
            rect.pivot = new Vector2(0.5f, 1f);
            rect.anchoredPosition = offset;
            rect.sizeDelta = new Vector2(0f, 18f);
            TMP_Text text = go.GetComponent<TMP_Text>();
            text.fontSize = size;
            text.fontStyle = FontStyles.Bold;
            text.alignment = align;
            text.color = UITheme.CreamText;
            text.raycastTarget = false;
            text.textWrappingMode = TextWrappingModes.NoWrap;
            return text;
        }

        private void Update()
        {
            for (int i = 0; i < slots.Length; i++)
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
            bool exploring = GameManager.Instance == null || GameManager.Instance.CurrentMode != GamePlayMode.Combat;
            RebindSlots();
            int present = 0;
            for (int i = 0; i < slots.Length; i++)
            {
                if (slots[i] != null && HeroFor(slots[i].classType) != null) present++;
            }
            SetShown(exploring && present > 1);
            if (!shown) return;

            PlayerUnit leader = Party.Leader;
            for (int i = 0; i < slots.Length; i++)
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

                bool isLeader = hero == leader;
                if (isLeader != slot.shownLeader)
                {
                    slot.shownLeader = isLeader;
                    slot.frame.color = isLeader ? FrameLeader : FrameIdle;
                }

                int hp = hero.CurrentHP, max = Mathf.Max(1, hero.MaxHP);
                if (hp != slot.shownHp || max != slot.shownMax)
                {
                    slot.shownHp = hp;
                    slot.shownMax = max;
                    float ratio = Mathf.Clamp01((float)hp / max);
                    RectTransform fillRect = (RectTransform)slot.hpFill.transform;
                    fillRect.anchorMax = new Vector2(ratio, 1f);
                    slot.hpFill.color = ratio > 0.5f ? HpHigh : HpLow;
                }

                if (hero.Level != slot.shownLevel)
                {
                    slot.shownLevel = hero.Level;
                    slot.level.text = "Lv " + hero.Level;
                }
            }
        }

        /// <summary>
        /// Points each slot at the hero of the party that travels now (2026-11-30: the frame is built before a
        /// picked party or Bram's crew is read, so it used to keep Roland, Elisa and Sylvaine).
        /// </summary>
        private void RebindSlots()
        {
            for (int i = 0; i < slots.Length; i++)
            {
                Slot slot = slots[i];
                if (slot == null) continue;
                CharacterClassType classType = PartySwitch.SlotClass(i);
                if (slot.classType == classType) continue;
                slot.classType = classType;
                slot.root.name = "Party_Slot_" + classType;
                slot.portrait.sprite = HeroOrbUI.PortraitFor(classType);
                slot.shownHp = slot.shownMax = slot.shownLevel = int.MinValue;
                slot.shownLeader = false;
                slot.frame.color = FrameIdle;
            }
        }

        /// <summary>Tests: the hero class slot <paramref name="index"/> answers to.</summary>
        public CharacterClassType SlotClassShown(int index) => slots[index] != null ? slots[index].classType : default;

        private void SetShown(bool show)
        {
            if (shown == show) return;
            shown = show;
            Debug.Log($"[PartyFrameUI] {(show ? "shown" : "hidden")} (mode {(GameManager.Instance != null ? GameManager.Instance.CurrentMode.ToString() : "none")}).");
            group.alpha = show ? 1f : 0f;
            group.blocksRaycasts = show;
            group.interactable = show;
        }

        /// <summary>Tests: whether the frame is visible.</summary>
        public bool IsShown => shown;

        /// <summary>Tests: whether slot <paramref name="index"/> shows the leader's gold frame.</summary>
        public bool SlotIsLeader(int index) => slots[index] != null && slots[index].shownLeader;
    }
}
