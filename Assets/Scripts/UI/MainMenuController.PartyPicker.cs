using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using TMPro;
using CastleOfTheD20.Audio;
using CastleOfTheD20.Core;
using CastleOfTheD20.Data;
using CastleOfTheD20.World;

namespace CastleOfTheD20.UI
{
    /// <summary>
    /// Choose Your Hero with the whole roster (Vili, 2026-11-30): every hero of Resources/HeroRoster gets a card in a
    /// grid of five. The first card clicked leads, the next two join as companions (F1-F3 in that order); clicking a
    /// picked card again drops it. Begin Adventure starts once three are picked. The three scene cards and Bram's
    /// card are reused, the others are built at runtime (the scene is not changed).
    /// </summary>
    public partial class MainMenuController
    {
        public const int PickerColumns = 5;
        public const float PickerCardScale = 0.8f;
        private const float PickerSpacingX = 232f;
        private static readonly float[] PickerRowY = { 199f, -183f };
        private static readonly Vector2 PickerPortraitSize = new Vector2(170f, 150f);
        private const float DifficultyRowY = -360f;
        private const float PickerButtonsY = -488f;

        private static readonly Color LeaderColor = new Color(1f, 0.78f, 0.2f, 1f);
        private static readonly Color CompanionColor = new Color(0.45f, 0.75f, 1f, 1f);
        private static readonly Color IdleOutline = new Color(0.85f, 0.7f, 0.2f, 0.8f);

        /// <summary>Card name, role and line for the heroes whose cards are built at runtime.</summary>
        private static readonly Dictionary<CharacterClassType, string[]> CardTexts = new Dictionary<CharacterClassType, string[]>
        {
            { CharacterClassType.Pirate, new[] { "PIRATE", "Blunderbuss blasts, grapeshot and powder kegs. Fights dirty." } },
            { CharacterClassType.Cleric, new[] { "CLERIC", "Mace of Dawn, radiant prayers and healing for the whole party." } },
            { CharacterClassType.Ranger, new[] { "RANGER", "Longbow volleys, snaring arrows and camouflage. Fast on her feet." } },
            { CharacterClassType.Barbarian, new[] { "BARBARIAN", "Bearded axe, rage and ground slams. The toughest hide of all." } },
            { CharacterClassType.Bard, new[] { "BARD", "Vicious mockery, songs of healing and inspiration for allies." } },
            { CharacterClassType.Druid, new[] { "DRUID", "Thorn whips, entangling vines, swamp mending and lightning." } },
            { CharacterClassType.Warlock, new[] { "WARLOCK", "Eldritch blasts, hexes, shadow armour and a misty step away." } },
        };

        private readonly List<CharacterClassSO> partyPicks = new List<CharacterClassSO>(3);
        private readonly List<CharacterClassSO> pickerHeroes = new List<CharacterClassSO>(12);
        private readonly List<Transform> pickerCards = new List<Transform>(12);
        private TextMeshProUGUI partyStatusText;
        private Button beginAdventureButton;

        /// <summary>Heroes picked so far: the leader first, then the companions.</summary>
        public IReadOnlyList<CharacterClassSO> PartyPicks => partyPicks;

        /// <summary>The card of every hero on Choose Your Hero, in roster order.</summary>
        public IReadOnlyList<Transform> PickerCards => pickerCards;

        /// <summary>Card object name of a hero class (Warrior_Card, ..., Warlock_Card).</summary>
        public static string CardName(CharacterClassType type) => type + "_Card";

        /// <summary>Builds the missing cards, lays all of them out in the grid and wires them to the party picker.</summary>
        private void EnsurePartyPicker(Transform panel)
        {
            if (panel == null) return;
            LoadClassAssetsIfMissing();

            pickerHeroes.Clear();
            pickerCards.Clear();
            HeroRosterSO roster = HeroRosterSO.Instance;
            if (roster != null)
            {
                for (int i = 0; i < roster.Heroes.Count; i++)
                {
                    if (roster.Heroes[i] != null && !pickerHeroes.Contains(roster.Heroes[i])) pickerHeroes.Add(roster.Heroes[i]);
                }
            }
            // Without a roster (old scenes in tests) the three scene heroes still work
            if (pickerHeroes.Count == 0)
            {
                if (warriorClass != null) pickerHeroes.Add(warriorClass);
                if (mageClass != null) pickerHeroes.Add(mageClass);
                if (rogueClass != null) pickerHeroes.Add(rogueClass);
            }

            // The painted screen from the concept art (2026-11-30); the card grid below is the fallback
            if (TryBuildArtPicker(panel))
            {
                RefreshPartyPicker();
                return;
            }

            for (int i = 0; i < pickerHeroes.Count; i++)
            {
                CharacterClassSO cls = pickerHeroes[i];
                string cardName = CardName(cls.ClassType);
                Transform card = panel.Find(cardName);
                if (card == null)
                {
                    string role = cls.ClassType.ToString().ToUpperInvariant();
                    string line = cls.BackgroundLore;
                    if (CardTexts.TryGetValue(cls.ClassType, out string[] texts)) { role = texts[0]; line = texts[1]; }
                    CreateClassCard(panel, cardName, cls.CharacterName, role, line, Vector2.zero, () => { });
                    card = panel.Find(cardName);
                }
                CharacterClassSO captured = cls;
                WireClassCard(card, () => PickHero(captured));
                AddPortrait(card, cls.ClassType.ToString());
                pickerCards.Add(card);
            }

            LayOutPicker(panel);
            EnsurePickerControls(panel);
            RefreshPartyPicker();
        }

        private void LayOutPicker(Transform panel)
        {
            int count = pickerCards.Count;
            int rows = Mathf.Max(1, Mathf.CeilToInt(count / (float)PickerColumns));
            for (int i = 0; i < count; i++)
            {
                RectTransform card = (RectTransform)pickerCards[i];
                int row = i / PickerColumns;
                int inRow = Mathf.Min(PickerColumns, count - row * PickerColumns);
                int col = i % PickerColumns;
                float x = (col - (inRow - 1) * 0.5f) * PickerSpacingX;
                float y = rows == 1 ? PickerRowY[0] - 120f : PickerRowY[Mathf.Min(row, PickerRowY.Length - 1)];
                card.anchoredPosition = new Vector2(x, y);
                card.localScale = Vector3.one * PickerCardScale;

                Transform portrait = card.Find("Hero_Portrait");
                if (portrait != null)
                {
                    RectTransform pr = (RectTransform)portrait;
                    pr.sizeDelta = PickerPortraitSize;
                    pr.anchoredPosition = new Vector2(0f, card.sizeDelta.y * 0.5f + 8f + PickerPortraitSize.y * 0.5f);
                }
            }

            Transform difficulty = panel.Find("Difficulty_Row");
            if (difficulty != null) ((RectTransform)difficulty).anchoredPosition = new Vector2(0f, DifficultyRowY);
            Transform back = panel.Find("Back_Btn");
            if (back != null) ((RectTransform)back).anchoredPosition = new Vector2(-170f, PickerButtonsY);
        }

        private void EnsurePickerControls(Transform panel)
        {
            Transform status = panel.Find("Party_Status");
            if (status == null)
            {
                GameObject obj = new GameObject("Party_Status", typeof(RectTransform));
                obj.transform.SetParent(panel, false);
                RectTransform r = (RectTransform)obj.transform;
                r.anchoredPosition = new Vector2(0f, -432f);
                r.sizeDelta = new Vector2(1100f, 36f);
                partyStatusText = obj.AddComponent<TextMeshProUGUI>();
                partyStatusText.fontSize = 22f;
                partyStatusText.alignment = TextAlignmentOptions.Center;
                partyStatusText.color = UITheme.CreamText;
                partyStatusText.raycastTarget = false;
            }
            else
            {
                partyStatusText = status.GetComponent<TextMeshProUGUI>();
            }

            Transform begin = panel.Find("Begin_Btn");
            if (begin == null)
            {
                beginAdventureButton = CreateMenuButton(panel, "Begin_Btn", "Begin Adventure", new Vector2(170f, PickerButtonsY), UITheme.ActionGreen);
                beginAdventureButton.onClick.AddListener(BeginPickedAdventure);
            }
            else
            {
                beginAdventureButton = begin.GetComponent<Button>();
            }
        }

        /// <summary>Empties the picks (each time Choose Your Hero opens).</summary>
        public void ResetPartyPicks()
        {
            partyPicks.Clear();
            RefreshPartyPicker();
        }

        /// <summary>
        /// A click on a hero's card: the first pick leads, the next two are companions, a picked hero is dropped
        /// (dropping the leader makes the first companion lead).
        /// </summary>
        public void PickHero(CharacterClassSO hero)
        {
            if (hero == null) return;
            if (SFXManager.Instance != null) SFXManager.Instance.PlaySFX(SFXClipType.ButtonClick);
            int index = partyPicks.IndexOf(hero);
            if (index >= 0) partyPicks.RemoveAt(index);
            else if (partyPicks.Count < PartySpawner.PartySize) partyPicks.Add(hero);
            RefreshPartyPicker();
        }

        /// <summary>Begin Adventure: starts with the picked leader and companions.</summary>
        public void BeginPickedAdventure()
        {
            if (partyPicks.Count < PartySpawner.PartySize) return;
            var companions = new List<CharacterClassType>(PartySpawner.PartySize - 1);
            for (int i = 1; i < partyPicks.Count; i++) companions.Add(partyPicks[i].ClassType);
            StartAdventure(partyPicks[0], companions);
        }

        private void RefreshPartyPicker()
        {
            if (HeroSelectUsesArt) RefreshArtCards();
            else for (int i = 0; i < pickerCards.Count && i < pickerHeroes.Count; i++)
            {
                Transform card = pickerCards[i];
                if (card == null) continue;
                int pick = partyPicks.IndexOf(pickerHeroes[i]);
                Outline outline = card.GetComponent<Outline>();
                if (outline != null)
                {
                    outline.effectColor = pick == 0 ? LeaderColor : pick > 0 ? CompanionColor : IdleOutline;
                    outline.effectDistance = pick >= 0 ? new Vector2(5f, -5f) : new Vector2(2f, -2f);
                }
                Transform select = card.Find("SelectBtn");
                TextMeshProUGUI label = select != null ? select.GetComponentInChildren<TextMeshProUGUI>(true) : null;
                if (label != null) label.text = pick == 0 ? "LEADER" : pick > 0 ? "COMPANION" : "Pick";
                Image btnImg = select != null ? select.GetComponent<Image>() : null;
                if (btnImg != null) btnImg.color = pick == 0 ? new Color(0.75f, 0.55f, 0.1f) : pick > 0 ? new Color(0.2f, 0.42f, 0.7f) : UITheme.ActionGreen;
            }

            if (partyStatusText != null)
            {
                switch (partyPicks.Count)
                {
                    case 0: partyStatusText.text = "Pick the hero who leads, then two companions."; break;
                    case 1: partyStatusText.text = $"{partyPicks[0].CharacterName} leads. Pick two companions."; break;
                    case 2: partyStatusText.text = $"{partyPicks[0].CharacterName} leads with {partyPicks[1].CharacterName}. Pick one more companion."; break;
                    default:
                        partyStatusText.text = $"Your party: {partyPicks[0].CharacterName} (leader), {partyPicks[1].CharacterName} and {partyPicks[2].CharacterName}.";
                        break;
                }
            }
            if (beginAdventureButton != null) beginAdventureButton.interactable = partyPicks.Count >= PartySpawner.PartySize;
        }
    }
}
