using System;
using System.Collections.Generic;
using UnityEngine;
using CastleOfTheD20.Combat;
using CastleOfTheD20.Core;
using CastleOfTheD20.Economy;

namespace CastleOfTheD20.Dialogue
{
    /// <summary>
    /// The village lines that hand out each hero's own quest (Vili, 2026-10-06): Baldur tells the knight about
    /// the King's crated blades, Othelia reads the Witch's catalogue to the mage, and Barnaby whispers to the
    /// rogue about the smugglers' strongbox. The choice shows only for that hero, only at that villager and
    /// only until the quest is taken or done.
    /// </summary>
    public static class ClassQuestDialogues
    {
        private struct Lines
        {
            public string Npc;
            public string Speaker;
            public string Ask;
            public string Answer;
            public string Accept;
            public string Farewell;
        }

        private static readonly Dictionary<CharacterClassType, Lines> lines = new Dictionary<CharacterClassType, Lines>
        {
            [CharacterClassType.Warrior] = new Lines
            {
                Npc = "Baldur",
                Speaker = "Baldur the Smith",
                Ask = "[Warrior] You know steel, smith. Where would a knight find a blade worth carrying?",
                Answer = "Ha! A real knight at my anvil. Listen: before the stone came, the King kept his finest blades in the Castle Hall, " +
                         "crated up in the north-east corner and nailed shut with oak a hand thick. No lock, no key. It takes a knight's shoulder " +
                         "to break those boards. Do it, and you'll carry an edge no forge of mine can match.",
                Accept = "[Accept] I'll break them open.",
                Farewell = "Mind the splinters. And bring that steel back past my forge so I can look at it!"
            },
            [CharacterClassType.Mage] = new Lines
            {
                Npc = "Othelia",
                Speaker = "Elder Othelia",
                Ask = "[Mage] Your family book has a list in the margin. Is that a library catalogue?",
                Answer = "Sharp eyes, Scholar. Queen Isolde copied it the night she fled: the order the Witch kept her five great tomes in. " +
                         "Sun, Moon, Star, the Mountain's Bone, and the Dark last of all. Isolde wrote that the Library's great shelves open " +
                         "for anyone who puts those tomes back in that order... but only a true scholar can read the ward that holds them.",
                Accept = "[Accept] I'll find those shelves.",
                Farewell = "Then may the old ink guide you, Scholar."
            },
            [CharacterClassType.Rogue] = new Lines
            {
                Npc = "Barnaby",
                Speaker = "Innkeeper Barnaby",
                Ask = "[Rogue] (Lean on the bar and lower your voice.) Heard any whispers about the forest gate?",
                Answer = "Hah, an elf who listens. Smugglers used to run a trail behind the locked gate on the Forest Path, right up to the " +
                         "Library's back wall. When the dead started walking they dropped a strongbox somewhere on that trail and never came " +
                         "back for it. Nobody's had fingers nimble enough for that gate lock since. Yours look nimble.",
                Accept = "[Accept] Then I'll see what they left behind.",
                Farewell = "Keep it quiet. And buy a round when you're rich."
            },

            // ---- The newer heroes (2026-12-03): offered only while ExtendedQuestsEnabled (the test scene) ----
            [CharacterClassType.Cleric] = new Lines
            {
                Npc = "Othelia",
                Speaker = "Elder Othelia",
                Ask = "[Cleric] The chapel bell rang by itself last night, Elder. Is something unquiet?",
                Answer = "It rings for the old yard behind the chapel, Sister. Four of the King's guard were buried there in haste when the stone came, " +
                         "with no rite said over them. Their flames burn blue at night and the crypt slab will not shift for any spade. " +
                         "Each stone still bears its man's epitaph. Read them, say the rite each man would have wanted, and the dawn may hear you.",
                Accept = "[Accept] I'll say the rites they never had.",
                Farewell = "Read the stones before you pray, Sister. The dead are particular."
            },
            [CharacterClassType.Ranger] = new Lines
            {
                Npc = "Hermit",
                Speaker = "Old Hermit",
                Ask = "[Ranger] Your snares are old, hermit, but someone else's are new. Who's hunting these woods?",
                Answer = "Poachers. They were after the white hart, the one that shows itself when the forest's in danger. It led them a merry chase " +
                         "and they lost their whole cache up a tree past the clearing. The hart's tracks will take you there, if you can read 'em. " +
                         "Fools laid false trails too, to keep the village off it.",
                Accept = "[Accept] Tracks don't lie to me.",
                Farewell = "Mind the snares. And if you see the hart, let it go."
            },
            [CharacterClassType.Barbarian] = new Lines
            {
                Npc = "Baldur",
                Speaker = "Baldur the Smith",
                Ask = "[Barbarian] Your iron's soft, smith. Where'd you dig it?",
                Answer = "Soft? Hah! Fair. The good ore came from the old shaft past the hill, until the quake dropped half the hill on the entrance. " +
                         "Three boulders, each heavier than my anvil. The miners' strongbox is still in there, a whole season's pay. " +
                         "No team of oxen could shift them... but you look like you eat oxen.",
                Accept = "[Accept] Stand back, smith.",
                Farewell = "Lift with your legs! And bring me a chunk of that ore."
            },
            [CharacterClassType.Bard] = new Lines
            {
                Npc = "Blonde Elf",
                Speaker = "The Blonde Elf",
                Ask = "[Bard] (Tune the lute.) That's an elven air you're humming. Where did you learn it?",
                Answer = "From the stones, minstrel. There's a ring of crystal stones in the old glade that sing when the wind is right. " +
                         "My grandmother said they guard a vault of elven instruments, and that they open for anyone who sings their song back to them. " +
                         "Nobody here can carry a tune that long. Can you?",
                Accept = "[Accept] I've never met a tune I couldn't steal.",
                Farewell = "If you get it right, play it for me some night. On the house."
            },
            [CharacterClassType.Druid] = new Lines
            {
                Npc = "Mirabel",
                Speaker = "Mirabel the Herbalist",
                Ask = "[Druid] Your herb baskets are half empty, Mirabel. Has the grove gone bad?",
                Answer = "Withered, child, all of it, since a wolf crawled in there with a poacher's bolt in its side. It's half mad with pain and " +
                         "snaps at anyone who comes near, and the grove is dying with it. The old druids kept a seed chest in the hollow oak. " +
                         "Calm the beast, mend it, and the green will come back.",
                Accept = "[Accept] Leave the wolf to me.",
                Farewell = "Gently, now. Fear bites harder than hunger."
            },
            [CharacterClassType.Warlock] = new Lines
            {
                Npc = "Pip",
                Speaker = "Pip the Peddler",
                Ask = "[Warlock] You're dead, peddler, and still trading. Who do you owe?",
                Answer = "Ooh, a fellow debtor! I sold a ring of sigil stones to the wrong sort, and now a patron of the deep dark squats in them, " +
                         "offering deals to anyone who passes. Three stones, three bargains. Strike them true and he pays out his hoard. " +
                         "But he lies, mind: one tongue in every two. Only someone already bound can hear which.",
                Accept = "[Accept] I know how patrons talk.",
                Farewell = "Read the small print, dearie. I didn't."
            },
            [CharacterClassType.Pirate] = new Lines
            {
                Npc = "Barnaby",
                Speaker = "Innkeeper Barnaby",
                Ask = "[Pirate] (Slap a coin on the bar.) Barkeep, any old charts in this landlocked rathole?",
                Answer = "Ha! As it happens, Captain, a sailor left one on the wall years back to pay his tab. Marks and bearings for an old cannon " +
                         "on the lake bluff, and a cove walled up behind a sea rock. Nobody here knows powder from flour. You, I'd guess, do.",
                Accept = "[Accept] Give it here. X marks the spot.",
                Farewell = "Half's mine if it's real! ...A quarter. A round, then."
            }
        };

        /// <summary>
        /// Whether the newer heroes' quests are handed out. Off in the real game; the Unique quests test scene turns it on
        /// while it is loaded (UniqueQuestsTestBootstrap). Remove the gate when the quests get their real places.
        /// </summary>
        public static bool ExtendedQuestsEnabled;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => ExtendedQuestsEnabled = false;

        /// <summary>
        /// The quest choice <paramref name="hero"/> gets from the villager named <paramref name="npcName"/>, or null.
        /// Created nodes are added to <paramref name="createdNodes"/> so the caller can destroy them.
        /// </summary>
        public static DialogueOption BuildOption(string npcName, PlayerUnit hero, List<DialogueNodeSO> createdNodes)
        {
            ClassQuests.Definition def = ClassQuests.For(hero);
            if (def == null || string.IsNullOrEmpty(npcName)) return null;
            if (ClassQuests.IsExtended(def) && !ExtendedQuestsEnabled) return null;
            if (!lines.TryGetValue(def.Class, out Lines l)) return null;
            if (npcName.IndexOf(l.Npc, StringComparison.OrdinalIgnoreCase) < 0) return null;
            if (!IsOffered(def)) return null;

            DialogueNodeSO farewell = Node(l.Speaker, l.Farewell, createdNodes);
            farewell.SetOptions(new List<DialogueOption>
            {
                new DialogueOption("[Leave] Farewell.", null, false, 10, "", null, DialogueActionTrigger.TAG_CLOSE_DIALOGUE)
            });

            DialogueNodeSO answer = Node(l.Speaker, l.Answer, createdNodes);
            answer.SetOptions(new List<DialogueOption>
            {
                new DialogueOption(l.Accept, farewell, false, 10, "", null, $"[ACTION_ACCEPT_QUEST:{def.QuestId}]"),
                new DialogueOption("[Leave] Maybe later.", null, false, 10, "", null, DialogueActionTrigger.TAG_CLOSE_DIALOGUE)
            });

            return new DialogueOption(l.Ask, answer);
        }

        /// <summary>The villager who hands out a class's quest (tests and the journal).</summary>
        public static string GiverOf(CharacterClassType cls) => lines.TryGetValue(cls, out Lines l) ? l.Npc : null;

        /// <summary>
        /// Returns a copy of <paramref name="node"/> with <paramref name="extra"/> placed before its exit
        /// choices, so the quest choice shows on the opening line only.
        /// </summary>
        public static DialogueNodeSO WithOption(DialogueNodeSO node, DialogueOption extra, List<DialogueNodeSO> createdNodes)
        {
            if (node == null || extra == null) return node;
            DialogueNodeSO copy = ScriptableObject.CreateInstance<DialogueNodeSO>();
            copy.name = node.name + "_WithClassQuest";
            copy.hideFlags = HideFlags.DontSave;
            copy.Initialize(node.SpeakerName, node.DialogueText, node.SpeakerPortrait, node.IsExitNode);
            copy.SetOptions(DialogueController.ComposeOptions(node, new List<DialogueOption> { extra }));
            createdNodes?.Add(copy);
            return copy;
        }

        private static bool IsOffered(ClassQuests.Definition def)
        {
            if (ClassQuests.IsRewarded(def)) return false;
            QuestManager quests = QuestManager.Instance;
            return quests == null || quests.GetQuestState(def.QuestId) == QuestState.NotStarted;
        }

        private static DialogueNodeSO Node(string speaker, string text, List<DialogueNodeSO> createdNodes)
        {
            DialogueNodeSO node = ScriptableObject.CreateInstance<DialogueNodeSO>();
            node.name = "ClassQuest_" + speaker;
            node.hideFlags = HideFlags.DontSave;
            node.Initialize(speaker, text, null, false);
            createdNodes?.Add(node);
            return node;
        }
    }
}
