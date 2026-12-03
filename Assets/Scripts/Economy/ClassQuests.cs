using UnityEngine;
using CastleOfTheD20.Combat;
using CastleOfTheD20.Core;

namespace CastleOfTheD20.Economy
{
    /// <summary>
    /// Each hero's own quest (Vili, 2026-10-06). The knight smashes the boarded-up crates in the Castle Hall,
    /// the mage puts the Witch's tomes back in order so the Library's great shelves open on a secret room, and
    /// the rogue picks the Forest Path gate and finds the smugglers' strongbox on the Hidden Trail. A village
    /// NPC hands each one out (Baldur, Othelia, Barnaby); the reward is a weapon upgrade (+1 damage) and
    /// 150 XP, once per adventure, even when the hero finds it before being told about it.
    /// </summary>
    public static class ClassQuests
    {
        /// <summary>One hero's quest.</summary>
        public sealed class Definition
        {
            public CharacterClassType Class;
            public string QuestId;
            public string Title;
            public string Description;
            public string Objective;
            public string Location;
            public string GiverName;

            /// <summary>Story flag set once the reward has been given (saved with the adventure).</summary>
            public string RewardFlag => QuestId + "_rewarded";
        }

        public static readonly Definition Knight = new Definition
        {
            Class = CharacterClassType.Warrior,
            QuestId = "quest_class_warrior",
            Title = "The King's Old Armoury",
            Description = "Baldur says the King's finest blades lie in crates nailed shut in a corner of the Castle Hall. Only a knight's strength can break them.",
            Objective = "Smash the boarded-up crates in the Castle Hall",
            Location = "Castle Hall, north-east corner",
            GiverName = "Baldur"
        };

        public static readonly Definition Mage = new Definition
        {
            Class = CharacterClassType.Mage,
            QuestId = "quest_class_mage",
            Title = "The Witch's Catalogue",
            Description = "Put the Witch's five tomes back on their shelf in the right order and the Library's great bookshelves will open.",
            Objective = "Put the Witch's tomes back in order",
            Location = "The Library, by the north wall",
            GiverName = "Othelia"
        };

        public static readonly Definition Rogue = new Definition
        {
            Class = CharacterClassType.Rogue,
            QuestId = "quest_class_rogue",
            Title = "The Smugglers' Strongbox",
            Description = "Pick the lock of the Forest Path gate and find the strongbox the smugglers left on the Hidden Trail.",
            Objective = "Find the smugglers' strongbox",
            Location = "Hidden Trail, behind the Forest Path gate",
            GiverName = "Barnaby"
        };

        /// <summary>All three, knight first.</summary>
        public static readonly Definition[] All = { Knight, Mage, Rogue };

        // ---- The newer heroes' quests (Vili, 2026-12-03). Since the map expansion they have real places: the Castle
        // Courtyard graveyard (Cleric), Elderwood (Ranger, Bard), Ironridge Mine (Barbarian), the withered grove in
        // Blackfen Marsh (Druid), the Archive Cellars (Warlock) and Smugglers' Grotto (Pirate). Their givers always
        // offer them (ClassQuestDialogues); the "Unique quests test scene" still holds a copy of every station.

        public static readonly Definition Cleric = new Definition
        {
            Class = CharacterClassType.Cleric,
            QuestId = "quest_class_cleric",
            Title = "The Restless Chapel Yard",
            Description = "Four of the King's guard lie in the Castle Courtyard graveyard with no rite said over them. Read each epitaph, say the right rite and lay them to rest.",
            Objective = "Lay the four restless graves to rest",
            Location = "Castle Courtyard, the graveyard",
            GiverName = "Othelia"
        };

        public static readonly Definition Ranger = new Definition
        {
            Class = CharacterClassType.Ranger,
            QuestId = "quest_class_ranger",
            Title = "The White Hart's Trail",
            Description = "Poachers lost their cache chasing the white hart into Elderwood. Read its tracks past their false trails and shoot the cache down from its tree.",
            Objective = "Track the white hart to the poachers' cache",
            Location = "Elderwood, north of the Whispering Woods",
            GiverName = "Old Hermit"
        };

        public static readonly Definition Barbarian = new Definition
        {
            Class = CharacterClassType.Barbarian,
            QuestId = "quest_class_barbarian",
            Title = "The Collapsed Shaft",
            Description = "Three boulders seal Ironridge Mine and the miners' strongbox behind them. No team of oxen could shift them; a barbarian's fury might.",
            Objective = "Heave the three boulders off the mine entrance",
            Location = "Ironridge Mine, beyond Elderwood",
            GiverName = "Baldur"
        };

        public static readonly Definition Bard = new Definition
        {
            Class = CharacterClassType.Bard,
            QuestId = "quest_class_bard",
            Title = "The Song of the Singing Stones",
            Description = "A ring of crystal stones in Elderwood's moonlit glade sings an elven air. Sing their song back to them and the vault of elven instruments opens.",
            Objective = "Answer the singing stones",
            Location = "Elderwood, the moonlit glade",
            GiverName = "Blonde Elf"
        };

        public static readonly Definition Druid = new Definition
        {
            Class = CharacterClassType.Druid,
            QuestId = "quest_class_druid",
            Title = "The Wolf in the Withered Grove",
            Description = "A wounded wolf has crawled into Mirabel's grove in Blackfen Marsh and the grove is dying with it. Calm the beast, mend it, and the green will come back.",
            Objective = "Calm and heal the wounded wolf",
            Location = "Blackfen Marsh, the withered grove",
            GiverName = "Mirabel"
        };

        public static readonly Definition Warlock = new Definition
        {
            Class = CharacterClassType.Warlock,
            QuestId = "quest_class_warlock",
            Title = "The Ghost's Bargain",
            Description = "A patron of the deep dark squats in three sigil stones in the Archive Cellars, offering pacts with a lie in every pair. Strike three true bargains and he pays out his hoard.",
            Objective = "Strike three true bargains at the sigil stones",
            Location = "Archive Cellars, under the Grand Archives",
            GiverName = "Pip"
        };

        public static readonly Definition Pirate = new Definition
        {
            Class = CharacterClassType.Pirate,
            QuestId = "quest_class_pirate",
            Title = "Powderbeard's Buried Hoard",
            Description = "An old sailor's chart names the marks to lay the cannon in Smugglers' Grotto by. Read it, aim true and blast open the walled-up inner cave.",
            Objective = "Blast open the smugglers' hoard",
            Location = "Smugglers' Grotto, south shore of Blackfen Marsh",
            GiverName = "Barnaby"
        };

        /// <summary>The newer heroes' quests.</summary>
        public static readonly Definition[] Extended = { Cleric, Ranger, Barbarian, Bard, Druid, Warlock, Pirate };

        /// <summary>Every class quest: the three originals and the newer heroes'.</summary>
        public static readonly Definition[] Every = { Knight, Mage, Rogue, Cleric, Ranger, Barbarian, Bard, Druid, Warlock, Pirate };

        /// <summary>Whether <paramref name="def"/> is one of the newer heroes' quests.</summary>
        public static bool IsExtended(Definition def)
        {
            if (def == null) return false;
            for (int i = 0; i < Extended.Length; i++)
            {
                if (Extended[i] == def) return true;
            }
            return false;
        }

        /// <summary>The quest of a class.</summary>
        public static Definition For(CharacterClassType cls)
        {
            for (int i = 0; i < Every.Length; i++)
            {
                if (Every[i].Class == cls) return Every[i];
            }
            return null;
        }

        /// <summary>The quest of a hero (null without a class).</summary>
        public static Definition For(PlayerUnit hero)
        {
            return hero != null && hero.CharacterClass != null ? For(hero.CharacterClass.ClassType) : null;
        }

        /// <summary>Builds the runtime quest (no asset). The giver name is left empty so the NPC's own quest still resolves.</summary>
        public static QuestSO Create(Definition def)
        {
            QuestSO quest = ScriptableObject.CreateInstance<QuestSO>();
            quest.name = "Quest_" + def.QuestId + " (Runtime)";
            quest.hideFlags = HideFlags.DontSave;
            quest.Initialize(def.QuestId, def.Title, def.Description, QuestState.NotStarted, 1, 0, 0, null);
            quest.ConfigureObjective(QuestObjectiveType.Manual, def.Objective, def.Location, "");
            return quest;
        }

        /// <summary>Whether this hero's reward has already been given in this adventure.</summary>
        public static bool IsRewarded(Definition def) => def != null && StoryFlags.Has(def.RewardFlag);

        /// <summary>
        /// Gives <paramref name="hero"/> the reward of their own quest: +1 weapon damage and 150 XP, and marks
        /// the quest done (accepting it first if nobody told them about it). Returns false when the hero's
        /// class does not match <paramref name="def"/> or the reward was already given.
        /// </summary>
        public static bool GrantReward(Definition def, PlayerUnit hero)
        {
            if (def == null || hero == null || hero.CharacterClass == null) return false;
            if (hero.CharacterClass.ClassType != def.Class || IsRewarded(def)) return false;

            StoryFlags.Set(def.RewardFlag);
            hero.AddWeaponDamageBonus(1);

            QuestManager quests = QuestManager.Instance;
            if (quests != null && quests.GetQuest(def.QuestId) != null)
            {
                if (quests.GetQuestState(def.QuestId) == QuestState.NotStarted) quests.StartQuest(def.QuestId);
                quests.SetQuestProgress(def.QuestId, 1);
                quests.CompleteQuest(def.QuestId);
            }

            PlayerProgressionManager.Instance?.AwardExperience(ExperienceTable.ClassQuestXP, def.Title + " completed", "ClassQuest:" + def.QuestId);
            return true;
        }
    }
}
