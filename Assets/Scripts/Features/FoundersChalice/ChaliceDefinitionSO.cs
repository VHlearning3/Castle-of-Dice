using UnityEngine;
using CastleOfTheD20.Core;
using CastleOfTheD20.Data;

namespace CastleOfTheD20.Features.FoundersChalice
{
    /// <summary>
    /// One of the five chalices on the Founder's altar (Vili 2026-11-30). The assets live in
    /// <c>Resources/FoundersChalice</c>; <see cref="ChaliceCatalog"/> loads them in altar order.
    /// </summary>
    [CreateAssetMenu(fileName = "Chalice_", menuName = "Castle of Dice Data/Founder's Chalice", order = 40)]
    public class ChaliceDefinitionSO : ScriptableObject
    {
        [Tooltip("Stable id used in story flags (Chalice:Clue:<id>). Never rename once shipped.")]
        [SerializeField] private string chaliceId = "chalice";

        [Tooltip("Name shown to the player, e.g. 'Ruby Gold Chalice'.")]
        [SerializeField] private string displayName = "Chalice";

        [Tooltip("Place on the altar, left to right (0-4).")]
        [SerializeField] private int altarSlot;

        [Tooltip("The one chalice that heals instead of killing.")]
        [SerializeField] private bool isCorrect;

        [Tooltip("How a wrong chalice kills its drinker.")]
        [SerializeField] private ChaliceDeathType deathType = ChaliceDeathType.None;

        [Tooltip("What [Inspect Closer] shows before any clue is found.")]
        [TextArea(2, 4)]
        [SerializeField] private string inspectText = string.Empty;

        [Tooltip("Skills the passive check may use; each hero rolls with the best of them.")]
        [SerializeField] private HeroSkill[] checkSkills = new HeroSkill[0];

        [Tooltip("DC of the passive check.")]
        [SerializeField] private int checkDC = 10;

        [Tooltip("Clue added to the inspect text once any living hero succeeds.")]
        [TextArea(2, 4)]
        [SerializeField] private string clueText = string.Empty;

        [Tooltip("Short overhead line spoken by the hero who found the clue.")]
        [SerializeField] private string barkText = string.Empty;

        [Tooltip("The chalice as an inventory item (taken from the altar once the vault is resolved).")]
        [SerializeField] private ItemSO item;

        public string ChaliceId => chaliceId;
        public string DisplayName => displayName;
        public int AltarSlot => altarSlot;
        public bool IsCorrect => isCorrect;
        public ChaliceDeathType DeathType => deathType;
        public string InspectText => inspectText;
        public HeroSkill[] CheckSkills => checkSkills;
        public int CheckDC => checkDC;
        public string ClueText => clueText;
        public string BarkText => barkText;
        public ItemSO Item => item;

        /// <summary>Fills a chalice in code (tests and debug tools).</summary>
        public void Initialize(string id, string name, int slot, bool correct, ChaliceDeathType death, string inspect,
            HeroSkill[] skills, int dc, string clue, string bark, ItemSO asItem = null)
        {
            chaliceId = id;
            displayName = name;
            altarSlot = slot;
            isCorrect = correct;
            deathType = correct ? ChaliceDeathType.None : death;
            inspectText = inspect;
            checkSkills = skills ?? new HeroSkill[0];
            checkDC = dc;
            clueText = clue;
            barkText = bark;
            item = asItem;
        }

        /// <summary>A skill list written for the player, e.g. "History or Religion".</summary>
        public string SkillLabel()
        {
            if (checkSkills == null || checkSkills.Length == 0) return "Wisdom";
            if (checkSkills.Length == 1) return HeroAttributes.GetSkillName(checkSkills[0]);
            string label = HeroAttributes.GetSkillName(checkSkills[0]);
            for (int i = 1; i < checkSkills.Length; i++)
            {
                label += (i == checkSkills.Length - 1 ? " or " : ", ") + HeroAttributes.GetSkillName(checkSkills[i]);
            }
            return label;
        }

        /// <summary>The inspect text, with the clue appended once it has been found.</summary>
        public string DescribeForPlayer(bool clueFound)
        {
            if (!clueFound || string.IsNullOrEmpty(clueText)) return inspectText;
            return inspectText + "\n\n<color=#E8B64C>" + clueText + "</color>";
        }
    }
}
