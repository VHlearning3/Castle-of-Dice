using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using CastleOfTheD20.Combat;
using CastleOfTheD20.Core;
using CastleOfTheD20.Data;
using CastleOfTheD20.Economy;
using CastleOfTheD20.World;

namespace CastleOfTheD20.Dialogue
{
    /// <summary>
    /// The conversations of "A Rose for Vargrave" (script Castle_of_Dice_vampyyrijuoni_v2, Vili 2026-10-27), written in
    /// code like the Castle Hall's. A node can carry an action that runs when the conversation reaches it (a passed or a
    /// failed check lands on its own node), and a choice can carry one that runs when it is picked (starting a fight).
    /// The romance is open to all three heroes and written gender-neutrally; Casimir is the doc's default vampire.
    /// </summary>
    public static class VargraveDialogues
    {
        public const string CasimirName = "Lord Casimir Vargrave";
        public const string GrannyName = "Granny Bramble";
        public const string ElowenName = "Elowen";
        public const string AldousName = "Lord Aldous Vargrave";
        public const string HollowName = "Mother Hollow";
        public const string MirabelName = "Mirabel the Herbalist";
        public const string TildaName = "Tilda";

        public const string GarlicCharmId = "vargrave_garlic_charm";
        public const string RoseBroochId = "vargrave_rose_brooch";
        public const string FamilyKeyId = "vargrave_family_key";
        public const string DawnlightId = "vargrave_dawnlight_formula";

        private static readonly Dictionary<DialogueNodeSO, Action> nodeActions = new Dictionary<DialogueNodeSO, Action>();
        private static readonly Dictionary<DialogueOption, Action> optionActions = new Dictionary<DialogueOption, Action>();
        private static readonly List<DialogueNodeSO> built = new List<DialogueNodeSO>();
        private static bool hooked;

        #region Hooks

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Hook()
        {
            if (hooked) return;
            hooked = true;
            DialogueController.OnDialogueStarted += RunNodeAction;
            DialogueController.OnDialogueUpdated += RunNodeAction;
            DialogueController.OnOptionSelected += RunOptionAction;
            DialogueController.OnDialogueEnded += VargraveNpc.RefreshAll;
            StoryFlags.OnFlagSet += HandleFlagSet;
            DungeonRoomController.OnRoomCleared += HandleRoomCleared;
            // a character who turns into the enemy of a fight steps out of the way while it runs
            DungeonRoomController.OnRoomCombatStarted += room => VargraveNpc.RefreshAll();
            DungeonRoomController.OnRoomReset += room => VargraveNpc.RefreshAll();
            QuestManager.OnQuestAccepted += q => { if (q != null && q.QuestID == VargraveQuest.QuestId) VargraveQuest.Refresh(); };
            // steps that are done by arriving somewhere (the marsh, the tower, the Skull Gate, the Undercroft)
            UnityEngine.SceneManagement.SceneManager.sceneLoaded += (scene, mode) => { if (VargraveQuest.IsAccepted) VargraveQuest.Refresh(); };
        }

        private static void RunNodeAction(DialogueNodeSO node)
        {
            if (node != null && nodeActions.TryGetValue(node, out Action a)) a?.Invoke();
        }

        private static void RunOptionAction(DialogueOption option)
        {
            if (option != null && optionActions.TryGetValue(option, out Action a)) a?.Invoke();
        }

        private static void HandleFlagSet(string flag)
        {
            if (!VargraveQuest.IsQuestFlag(flag) && !flag.StartsWith("Casimir_", StringComparison.OrdinalIgnoreCase)
                && !flag.StartsWith("Aldous_", StringComparison.OrdinalIgnoreCase)) return;
            VargraveQuest.Refresh();
            DialogueController dc = DialogueController.Instance;
            if (dc == null || !dc.IsInDialogue) VargraveNpc.RefreshAll();
        }

        /// <summary>Fights of the subplot move the story on when they are won.</summary>
        private static void HandleRoomCleared(DungeonRoomController room)
        {
            if (room == null) return;
            switch (room.roomKey)
            {
                case VargraveQuest.MarshRoomKey:
                    StoryFlags.Set(VargraveQuest.MarshFightWonFlag);
                    Toast(Has(VargraveQuest.MarshInterruptedFlag)
                        ? "A storm of bats tears across the pumpkin field and the cult scatters into the fog.\nOut of it steps a tall figure in a red cloak..."
                        : "The last pumpkin bursts. Out of the fog steps a tall figure in a red cloak...");
                    break;
                case VargraveQuest.MarshDuelRoomKey:
                    // hunter's path, first fight: he flies off, and the invitation stands
                    StoryFlags.Set(VargraveQuest.HuntedFlag);
                    VargraveQuest.CompleteStep(VargraveQuest.MetCasimirFlag);
                    Toast("The bats wheel away over the black water towards a house on the far shore.\n\"The invitation stands, hunter!\" The ferry by the bridge will take you to Vargrave Manor.");
                    break;
                case VargraveQuest.ManorCasimirRoomKey:
                    // hunter's path, second fight: he falls in his own hall and the cult takes his heart (script 7.4)
                    StoryFlags.Set(VargraveQuest.HuntedFlag);
                    StoryFlags.Set(VargraveQuest.CasimirSlainFlag);
                    StoryFlags.Set(VargraveQuest.FateStakedFlag);
                    VargraveQuest.CompleteStep(VargraveQuest.SupperFlag);
                    Toast("Lord Vargrave falls to ash beside the empty chair. Lantern light slides past the windows: someone was watching.\n" +
                          "When you look back, the ashes are gone, and his heart with them. His notes speak of Elowen's Tower, east across the marsh.");
                    break;
                case VargraveQuest.AldousRoomKey:
                    StoryFlags.Set(VargraveQuest.AldousDefeatedFlag);
                    GiveItem(FamilyKeyId);
                    VargraveQuest.CompleteStep(VargraveQuest.FamilyKeyFlag);
                    Toast("Lord Aldous crumbles back into his wrappings. An old iron key lies in the dust: the Vargrave Family Key.");
                    break;
                case VargraveQuest.HollowRoomKey:
                    VargraveQuest.CompleteStep(VargraveQuest.HollowDefeatedFlag, 100);
                    if (Has(VargraveQuest.CasimirSlainFlag))
                    {
                        // hunter's path: nobody waits at the manor, the story goes straight back to Mirabel
                        VargraveQuest.CompleteStep(VargraveQuest.FateChosenFlag, 0);
                        Toast("Mother Hollow falls, and a dead man's heart goes dark in her lantern. Far away Oakhaven's sleepers stir.\n" +
                              "Nobody waits at Vargrave Manor now. Tell Mirabel that Tilda is safe.");
                        break;
                    }
                    Toast("Mother Hollow falls. Every lantern in the Undercroft goes dark, and far away Oakhaven's sleepers stir.\n" +
                          "A narrow stair behind the throne leads up to Vargrave Manor.");
                    break;
                case VargraveQuest.TowerRoomKey:
                    Toast("The cultists are gone. Somewhere above, a woman's voice hums an old song: the spiral stairs lead up.");
                    break;
            }
            VargraveQuest.Refresh();
            VargraveNpc.RefreshAll();
        }

        private static void Toast(string text)
        {
            CastleOfTheD20.UI.LockpickMinigameUI.ShowToast(text);
        }

        #endregion

        #region Building blocks

        private static DialogueNodeSO N(string speaker, string text, Action onEnter = null)
        {
            DialogueNodeSO node = ScriptableObject.CreateInstance<DialogueNodeSO>();
            node.name = "Vargrave_" + speaker + "_" + built.Count;
            node.hideFlags = HideFlags.DontSave;
            node.Initialize(speaker, text, null, false);
            built.Add(node);
            if (onEnter != null) nodeActions[node] = onEnter;
            return node;
        }

        private static DialogueOption O(string text, DialogueNodeSO next, Action onPick = null)
        {
            var o = new DialogueOption(text, next);
            if (onPick != null) optionActions[o] = onPick;
            return o;
        }

        private static DialogueOption Check(string text, string skill, int dc, DialogueNodeSO ok, DialogueNodeSO fail)
        {
            return new DialogueOption(text, ok, true, dc, skill, fail);
        }

        private static DialogueOption Leave(string text = "[Leave] Farewell.")
        {
            return new DialogueOption(text, null, false, 10, "", null, DialogueActionTrigger.TAG_CLOSE_DIALOGUE);
        }

        private static void Opts(DialogueNodeSO node, params DialogueOption[] options)
        {
            var list = new List<DialogueOption>();
            foreach (DialogueOption o in options) if (o != null) list.Add(o);
            node.SetOptions(list);
        }

        /// <summary>Releases the nodes of earlier conversations (they are rebuilt every time someone is spoken to).</summary>
        private static void Reset()
        {
            DialogueController dc = DialogueController.Instance;
            if (dc != null && dc.IsInDialogue) return; // the conversation on screen still uses them
            foreach (DialogueNodeSO n in built) if (n != null) UnityEngine.Object.Destroy(n);
            built.Clear();
            nodeActions.Clear();
            optionActions.Clear();
            fateNodes.Clear();
        }

        private static CharacterClassType HeroClass(PlayerUnit hero)
        {
            return hero != null && hero.CharacterClass != null ? hero.CharacterClass.ClassType : CharacterClassType.Warrior;
        }

        private static bool Has(string flag) => StoryFlags.Has(flag);

        public static void GiveItem(string id)
        {
            InventoryManager inv = InventoryManager.Instance;
            if (inv == null) return;
            ItemSO item = inv.FindItemByID(id);
            if (item == null) item = Resources.Load<ItemSO>("Items/Item_" + id);
            if (item != null && !inv.HasItem(item, 1)) inv.AddItem(item, 1);
        }

        /// <summary>Starts a conversation's fight once the dialogue window has closed.</summary>
        private static void StartFight(DungeonRoomController room)
        {
            if (room == null) return;
            DialogueController.Instance?.EndDialogue();
            PlayerUnit hero = Party.Leader;
            room.StartCoroutine(StartNextFrame(room, hero));
        }

        private static IEnumerator StartNextFrame(DungeonRoomController room, PlayerUnit hero)
        {
            yield return null;
            ApplyHollowWeakening(room);
            room.TriggerEncounter();
        }

        /// <summary>Mother Hollow's fight follows the hero's words before it (script act 6): no shield, no healing or no pumpkins.</summary>
        private static void ApplyHollowWeakening(DungeonRoomController room)
        {
            if (room.roomKey != VargraveQuest.HollowRoomKey) return;
            foreach (GameObject go in room.roomEnemies)
            {
                if (go == null) continue;
                EnemyUnit e = go.GetComponent<EnemyUnit>();
                if (e == null) continue;
                bool boss = e.UnitName.IndexOf(HollowName, StringComparison.OrdinalIgnoreCase) >= 0;
                if (e is MotherHollowBoss hollow)
                {
                    // her own rules read the story flags: no shield, no healing, the hunter's path
                    hollow.PrepareForFight();
                }
                else if (boss)
                {
                    int cut = (Has(VargraveQuest.HollowShieldBrokenFlag) ? 12 : 0) + (Has(VargraveQuest.HollowNoHealFlag) ? 8 : 0);
                    if (cut > 0) e.WeakenBeforeFight(cut);
                }
                else if (Has(VargraveQuest.HollowNoWaveFlag))
                {
                    room.roomEnemies.Remove(go);
                    go.SetActive(false);
                    break;
                }
            }
        }

        #endregion

        /// <summary>The opening node for a character of the subplot, for the hero speaking to them.</summary>
        public static DialogueNodeSO Build(VargraveNpc npc, PlayerUnit hero)
        {
            Reset();
            switch (npc.NpcKind)
            {
                case VargraveNpc.Kind.CasimirMarsh: return CasimirMarsh();
                case VargraveNpc.Kind.GrannyBramble: return Granny();
                case VargraveNpc.Kind.CasimirManor: return CasimirManor(hero);
                case VargraveNpc.Kind.Elowen: return Elowen(hero);
                case VargraveNpc.Kind.CultNote: return CultNote();
                case VargraveNpc.Kind.Aldous: return Aldous(npc);
                case VargraveNpc.Kind.LanternShelf: return LanternShelf();
                case VargraveNpc.Kind.CasimirCage: return CasimirCage();
                case VargraveNpc.Kind.Prisoner: return Prisoner();
                case VargraveNpc.Kind.MotherHollow: return MotherHollow(npc, hero);
                case VargraveNpc.Kind.Tilda: return Tilda();
                default: return null;
            }
        }

        #region Act 1: Mirabel (Oakhaven)

        /// <summary>The subplot's choice in Mirabel's conversation, or null when she has nothing new to say about it.</summary>
        public static DialogueOption BuildMirabelOption(string npcName, PlayerUnit hero)
        {
            if (string.IsNullOrEmpty(npcName) || npcName.IndexOf("Mirabel", StringComparison.OrdinalIgnoreCase) < 0) return null;
            QuestManager quests = QuestManager.Instance;
            QuestState state = quests != null ? quests.GetQuestState(VargraveQuest.QuestId) : QuestState.NotStarted;
            if (state == QuestState.Completed) return null;
            Reset();

            if (!VargraveQuest.IsAccepted)
            {
                DialogueNodeSO accept = N(MirabelName,
                    "Bless you. Take this garlic charm; it's silly, but it's what my grandmother gave me. The fen is west of the " +
                    "Whispering Woods: there's a gate in the old wall where the path bends. Bring her back to me.",
                    () => { VargraveQuest.Accept(); GiveItem(GarlicCharmId); });
                Opts(accept, Leave("[Leave] I'll go at once."));

                DialogueNodeSO burns = N(MirabelName,
                    "(You lift Tilda's hair. Two small round burns, not bites, like the touch of a hot lantern.)\n\n" +
                    "\"Burns? Not teeth? Then... maybe it wasn't him at all.\"",
                    () => StoryFlags.Set(VargraveQuest.BurnClueFlag));
                DialogueNodeSO nothing = N(MirabelName, "(You see nothing but a pale girl, breathing slowly, deep asleep.)");
                DialogueNodeSO intro = N(MirabelName,
                    "Tilda has been asleep for three days. She breathes, she dreams, but she won't wake. And this was on her pillow.\n\n" +
                    "(She holds up a black rose.)\n\n\"The village says the vampire of the fen came for her. Lord Vargrave. " +
                    "They want someone to drive a stake through him.\"");
                var options = new List<DialogueOption>
                {
                    Check("(Look at Tilda's neck.)", "Investigation", 12, burns, nothing),
                };
                if (HeroClass(hero) == CharacterClassType.Mage)
                    options.Add(O("[Mage] A sleep that won't break is a spell, not a bite. Let me see her.", burns));
                options.Add(O("Then I'll find this Lord Vargrave.", accept));
                options.Add(Leave("[Leave] Not now."));
                intro.SetOptions(options);
                Opts(burns, options.ToArray());
                Opts(nothing, options.ToArray());
                return O("Mirabel, you look worried. Is something wrong with Tilda?", intro);
            }

            if (Has(VargraveQuest.FateChosenFlag))
            {
                DialogueNodeSO thanks = N(MirabelName, MirabelEnding(), () =>
                {
                    QuestManager q = QuestManager.Instance;
                    if (q != null) { VargraveQuest.Refresh(); q.CompleteQuest(VargraveQuest.QuestId); }
                });
                Opts(thanks, Leave("[Leave] Look after her."));
                return O("[Quest] Tilda is safe. (Tell Mirabel everything.)", thanks);
            }

            DialogueNodeSO status = N(MirabelName, MirabelStatus());
            Opts(status, Leave("[Leave] I'm on it."));
            return O("About Tilda...", status);
        }

        private static string MirabelStatus()
        {
            if (Has(VargraveQuest.LanternBrokenFlag))
                return "She woke this morning and asked for porridge! Whatever you did down there, it worked. " +
                       "But you look like there's still something unfinished. Go on, then.";
            if (Has(VargraveQuest.SupperFlag))
                return "A cult? Lanterns? Gods. And you had supper with the vampire? Never mind. Just bring her back.";
            return "Still asleep. Paler every morning. The fen is west of the Whispering Woods, through the gate in the old wall.";
        }

        private static string MirabelEnding()
        {
            string reward = "\n\n(She presses a purse of 100 gold into your hands.)";
            if (Has(VargraveQuest.FateDarkGiftFlag))
                return "Tilda's awake and singing in the garden. But you... you don't come out in daylight any more, do you? " +
                       "I won't ask. Just don't ever look at Tilda like that." + reward;
            if (Has(VargraveQuest.FateStakedFlag))
                return "Tilda is awake. The fen is quiet. I know you did what you thought was right. " +
                       "The black roses still grow on his grave, they say." + reward;
            if (Has(VargraveQuest.FateCuredFlag) && Has(VargraveQuest.RomanceLockedFlag))
                return "Lord Vargrave came to the harvest market at noon, squinting at the sun like a man meeting an old friend. " +
                       "He asked me where you like to sit. I told him." + reward;
            if (Has(VargraveQuest.FateCuredFlag))
                return "Lord Vargrave watched the sunrise from our church steps and cried like a child. " +
                       "Then he bought every pastry in the bakery. Tilda is awake and won't stop talking about him." + reward;
            return "Every night since, there's been a red cloak on the forest road, and not a single wolf has come near Oakhaven. " +
                   "Tilda is awake, and quite in love with the idea of a vampire." + reward;
        }

        private static DialogueNodeSO Tilda()
        {
            if (!Has(VargraveQuest.LanternBrokenFlag))
                return Single(TildaName, "(Tilda is fast asleep. A faint smell of candle wax hangs around her pillow.)", "[Leave] Sleep well.");
            string line = Has(VargraveQuest.AllSleepersFlag)
                ? "Everyone woke on the same morning! I dreamed of lanterns, and of a man in red who apologised a lot."
                : "I dreamed of lanterns, and of a man in red who apologised a lot. Was he real? He was, wasn't he?";
            return Single(TildaName, line, "[Leave] He was.");
        }

        private static DialogueNodeSO Single(string speaker, string text, string leave)
        {
            DialogueNodeSO n = N(speaker, text);
            Opts(n, Leave(leave));
            return n;
        }

        #endregion

        #region Act 2: Blackfen Marsh

        private static DialogueNodeSO CasimirMarsh()
        {
            DialogueNodeSO invite = N(CasimirName,
                "Come to Vargrave Manor at moonrise. The ferry knows the way. I will answer every question you have, " +
                "and I will even feed you. Not on you. Just you.",
                () => VargraveQuest.CompleteStep(VargraveQuest.MetCasimirFlag));
            Opts(invite, Leave("[Leave] Until moonrise, then."));

            DialogueNodeSO start = N(CasimirName,
                "Five against one, and they call me the monster. You must be the hunter Oakhaven sent. You have the look: " +
                "brave, tired, slightly underfed.");
            DialogueNodeSO took = N(CasimirName,
                "I have not taken anyone from Oakhaven in eighty years. I am terribly proud of it. Whoever put that girl to sleep " +
                "left a black rose to sign my name. Rude, and botanically inaccurate.");
            DialogueNodeSO truth = N(CasimirName, "(He isn't lying. He looks offended, and under that, worried.)",
                () => StoryFlags.Set(VargraveQuest.TrustFlag));
            DialogueNodeSO unreadable = N(CasimirName, "(You can't read him. A hundred years of practice hides a great deal.)");
            DialogueNodeSO flirt = N(CasimirName, "One must make an effort. The frogs notice.",
                () => StoryFlags.Set(VargraveQuest.HeartPrefix + "1"));
            // the hunter's path (script 7.4): a duel here, which he leaves at half health, and a second one in his hall
            DialogueNodeSO attack = N(CasimirName,
                "(He sighs.) Pity. I so rarely get guests who arrive with their own weapons. Very well, hunter: one turn about " +
                "the pumpkin field. Do try to keep up.");
            Opts(attack,
                O("[Fight] (Draw your weapon.)", null, () =>
                {
                    // the hunter's path begins when the duel is decided (HandleRoomCleared), so a lost duel that is
                    // loaded again from its autosave leaves the choice open
                    DungeonRoomController duel = VargraveEncounters.PrepareCasimirFight(VargraveQuest.MarshDuelRoomKey, VargraveNpc.Kind.CasimirMarsh);
                    if (duel != null)
                    {
                        StartFight(duel);
                        return;
                    }
                    StoryFlags.Set(VargraveQuest.HuntedFlag);
                    VargraveQuest.CompleteStep(VargraveQuest.MetCasimirFlag);
                }),
                O("(Lower your weapon.) ...Who are you, really?", invite));

            DialogueOption[] main =
            {
                O("Did you take Tilda?", took),
                Check("(Is he lying?)", "Insight", 13, truth, unreadable),
                O("[Flirt] You're very well dressed for a swamp.", flirt),
                O("[Attack] I didn't come here to talk.", attack),
                O("[Continue] Who are you, really?", invite),
            };
            Opts(start, main);
            Opts(took, main);
            Opts(truth, main);
            Opts(unreadable, main);
            Opts(flirt, main);
            return start;
        }

        private static DialogueNodeSO Granny()
        {
            DialogueNodeSO start = N(GrannyName,
                "Lanterns, dearie. Somebody's been stuffing sleeping folk into pumpkins. Smell the wax? " +
                "Same wax as the cult down by the skull.");
            DialogueNodeSO cult = N(GrannyName,
                "The Hollow Harvest. Big candles, small hearts, and a mistress who never seems to get any older. They nest under " +
                "the old skull in the deep fen, past my hut. That gate's sealed with cult wax: it won't open for you until they " +
                "open it themselves. Lately they've been sniffing round Elowen's old tower, east along the torches. " +
                "Whatever they're after, they'll have left their mark there.");
            DialogueNodeSO lord = N(GrannyName,
                "Vargrave? Pays his ferry fare, minds his manners, never touches my chickens. If he's a monster, he's the " +
                "politest one in the fen. The ferry at the bridge takes you to his house.");
            DialogueNodeSO poor = N(GrannyName, "Coin first, dearie. Even swamp witches have rent.");
            DialogueNodeSO sold = N(GrannyName, "There. Drink it before you need it, not after.");
            var buy = new DialogueOption("[Buy] A Greater Health Potion (45 gold)", sold, false, 10, "", poor,
                "[ACTION_BUY:" + ShopManager.GREATER_POTION_ID + ":45]");
            DialogueOption[] main = { O("What cult?", cult), O("What do you know about Lord Vargrave?", lord), buy, Leave() };
            Opts(start, main);
            Opts(cult, main);
            Opts(lord, main);
            Opts(poor, main);
            Opts(sold, main);
            return start;
        }

        #endregion

        #region Acts 3 and 7: Vargrave Manor

        private static DialogueNodeSO CasimirManor(PlayerUnit hero)
        {
            if (Has(VargraveQuest.FateChosenFlag)) return CasimirAfter();
            if (Has(VargraveQuest.HollowDefeatedFlag)) return Dance();
            if (Has(VargraveQuest.HuntedFlag) && !Has(VargraveQuest.SupperFlag)) return CasimirHunted(hero);
            if (Has(VargraveQuest.SupperFlag))
                return Single(CasimirName,
                    "Elowen's tower stands east across the marsh, past the torches. Whatever she left there, bring it to me. " +
                    "And mind the stairs; she never trusted railings.", "[Leave] I'll be back.");
            return Supper(hero);
        }

        /// <summary>The hunter's path: the hero attacked him in the marsh, so the second fight waits here, unless the hero lowers
        /// the weapon (Vili 2026-12-03): that drops the hunter's path and the supper goes on as if the marsh duel never happened.</summary>
        private static DialogueNodeSO CasimirHunted(PlayerUnit hero)
        {
            DialogueNodeSO peace = N(CasimirName,
                "(He studies you for a long moment, then pulls out a chair.) A hunter who knows when to stop. Rarer than an " +
                "honest priest. Sit, then. The soup has waited a hundred years; it can wait for an apology.",
                () => StoryFlags.Remove(VargraveQuest.HuntedFlag));
            Opts(peace, O("[Sit down] Thank you, my lord.", Supper(hero)));

            DialogueNodeSO start = N(CasimirName,
                "So the hunter does accept invitations. I laid a place for you, and I see you brought a stake instead of an " +
                "appetite. Mind the carpets; they are older than your village.");
            Opts(start,
                O("[Fight] This ends tonight, vampire.", null, () =>
                {
                    DungeonRoomController hall = VargraveEncounters.PrepareCasimirFight(VargraveQuest.ManorCasimirRoomKey, VargraveNpc.Kind.CasimirManor);
                    if (hall != null) StartFight(hall);
                }),
                O("[Lower your weapon] I was wrong about you. Can we talk instead?", peace),
                Leave("[Leave] Not yet."));
            return start;
        }

        private static DialogueNodeSO Supper(PlayerUnit hero)
        {
            DialogueNodeSO end = N(CasimirName,
                "Elowen kept her notes in her tower, east across the marsh. If her formula can be reversed, I want to know. " +
                "I don't ask for myself. Well. Mostly not for myself.",
                () => VargraveQuest.CompleteStep(VargraveQuest.SupperFlag));
            Opts(end, Leave("[Leave] I'll find her tower."));

            DialogueNodeSO start = N(CasimirName,
                "Welcome. Sit anywhere except the chair by the fire; that one is reserved for a ghost who never visits.");
            DialogueNodeSO rose = N(CasimirName,
                "The Hollow Harvest. A little cult with big candles. They steal the light out of sleepers and keep it in carved " +
                "pumpkins. Their leader has lived a very long time on other people's dreams. She would love to add mine.");
            DialogueNodeSO why = N(CasimirName,
                "A vampire's heart-blood keeps forever better than any wax. Their mistress needs one last ingredient for her " +
                "lantern. I am, regrettably, an ingredient.");
            DialogueNodeSO portrait = N(CasimirName,
                "Elowen. She brewed the draught that made me what I am, so I could outlive the King's curse and see the castle " +
                "wake. She meant it as a gift. I have been opening it for a hundred years.");
            DialogueNodeSO lantern = N(CasimirName,
                "(He grows serious.) Burns like a lantern's touch? Then Tilda's light is in one of their pumpkins. Break the " +
                "right lantern, and she wakes.");
            DialogueNodeSO shrug = N(CasimirName, "(He listens politely, but your description of the sleep doesn't tell him much.)");
            DialogueNodeSO friend = N(CasimirName, "A friend. How novel. I accept.", () => StoryFlags.Set(VargraveQuest.FriendFlag));

            var main = new List<DialogueOption>
            {
                O("Tell me about the black rose.", rose),
                O("Why do they want you?", why),
                O("Who is the woman in the portrait?", portrait),
                Check("(Tell him about Tilda's sleep.)", "Medicine Arcana", 12, lantern, shrug),
            };
            DialogueNodeSO classLine = ClassRomanceLine(hero);
            if (classLine != null) main.Add(O(ClassRomancePrompt(hero), classLine));
            main.Add(O("[Friendship] I'd rather have you as a friend.", friend));
            main.Add(O("[Continue] What do you want from me?", end));
            DialogueOption[] arr = main.ToArray();
            foreach (DialogueNodeSO n in new[] { start, rose, why, portrait, lantern, shrug, friend }) Opts(n, arr);
            if (classLine != null) Opts(classLine, arr);
            return start;
        }

        private static string ClassRomancePrompt(PlayerUnit hero)
        {
            switch (HeroClass(hero))
            {
                case CharacterClassType.Warrior: return "[Roland] My order sent twelve knights up the castle road. Did you know any of them?";
                case CharacterClassType.Mage: return "[Elisa] Elowen's formula should not have worked. Draughts don't change what a body is.";
                default: return "[Sylvaine] You'll outlive everyone you meet. So will I.";
            }
        }

        private static DialogueNodeSO ClassRomanceLine(PlayerUnit hero)
        {
            Action heart = () => StoryFlags.Set(VargraveQuest.HeartPrefix + "2");
            switch (HeroClass(hero))
            {
                case CharacterClassType.Warrior:
                    return N(CasimirName, "I knew all of them. I danced at two of their weddings. Sit down, Sir Roland. " +
                                          "Let me tell you who they were.", heart);
                case CharacterClassType.Mage:
                    return N(CasimirName, "She said exactly that, with exactly that frown, right before it worked. You would have " +
                                          "liked each other. I am trying very hard not to find that unsettling.", heart);
                default:
                    return N(CasimirName, "Then we should be careful whom we meet. (He pours you wine.) And careless, now and then.", heart);
            }
        }

        private static DialogueNodeSO Dance()
        {
            DialogueNodeSO choice = N(CasimirName, "So. Sunrise in a bottle. What will you do with Elowen's elixir?");
            DialogueNodeSO danced = N(CasimirName,
                "(You dance across the round red rug while the lanterns flicker. He was right: badly. Neither of you minds.)");
            Opts(danced, O("[Continue]", choice));
            DialogueNodeSO ask = N(CasimirName,
                (VargraveQuest.HasBothFormulaHalves ? "You hold both halves of her elixir. " : "You hold what is left of her elixir. ") +
                "Sunrise in a bottle. Before you decide what to do with it... would you dance with me? Once. Badly. " +
                "I haven't practised since the King's wedding.");
            Opts(ask,
                O("[Dance] (Take his hand.)", danced),
                O("[Friendship] Just this once, as friends.", danced, () => StoryFlags.Set(VargraveQuest.FriendFlag)));

            DialogueNodeSO message = N(CasimirName, "(He is quiet for a long time.) Then I can stop apologising to an empty chair.",
                () => { StoryFlags.Set(VargraveQuest.ElowenMessageFlag); StoryFlags.Set(VargraveQuest.HeartPrefix + "3"); });
            Opts(message, O("[Continue]", ask));

            DialogueNodeSO start = N(CasimirName,
                "Elowen's chair. I kept it empty for a hundred years. Tonight it finally looks like furniture." +
                (Has(VargraveQuest.BroochFlag) ? " (Her rose brooch rests on the cushion where you set it.)" : ""));
            var opening = new List<DialogueOption>();
            if (Has(VargraveQuest.BroochFlag)) opening.Add(O("She told me to tell you: she died happy.", message));
            opening.Add(O("[Continue]", ask));
            start.SetOptions(opening);

            var fates = new List<DialogueOption>();
            DialogueNodeSO kiss = N(CasimirName, "(He kisses you back, very carefully, as if you might break.) \"Well. That settles one question.\"",
                () => { StoryFlags.Set(VargraveQuest.RomanceLockedFlag); RewriteFateLines(); });
            bool romanceOpen = VargraveQuest.Heart >= 3 && !Has(VargraveQuest.FriendFlag);
            if (romanceOpen) fates.Add(O("[Romance] [Kiss him]", kiss));
            if (VargraveQuest.HasBothFormulaHalves)
                fates.Add(O("[Give him the Dawnlight Elixir]", Fate(VargraveQuest.FateCuredFlag,
                    () => Has(VargraveQuest.RomanceLockedFlag)
                        ? "(He drinks. Colour climbs into his face for the first time in a century.) \"I would like to grow old. Preferably next to you.\""
                        : "(He drinks. Colour climbs into his face for the first time in a century.) \"I'm going to watch a sunrise. Then a hundred more.\"")));
            fates.Add(O("[Keep the elixir] Stay as you are. Guard Oakhaven by night.", Fate(VargraveQuest.FateNightWatchFlag,
                () => Has(VargraveQuest.RomanceLockedFlag)
                    ? "\"Then come back after dark. Every dark.\""
                    : "\"A night watchman with a hundred years of practice. Oakhaven's wolves will be so disappointed.\"")));
            if (VargraveQuest.Heart >= 2)
                fates.Add(O("[Accept the Dark Gift] Make me like you.", Fate(VargraveQuest.FateDarkGiftFlag,
                    () => "(He hesitates for a long moment, then bends to your neck.) \"Forever is a long time. Let's not spend it bored.\"")));
            fates.Add(O("[Stake] I'm sorry. It ends here.", Fate(VargraveQuest.FateStakedFlag,
                () => "(He doesn't defend himself. He only looks at the empty chair.) \"Tell her I kept it for her.\"")));
            choice.SetOptions(fates);
            Opts(kiss, fates.ToArray());
            return start;
        }

        // Fate nodes and their lines: a line depends on the romance flag the kiss may set earlier in the same conversation
        private static readonly List<(DialogueNodeSO node, Func<string> line)> fateNodes = new List<(DialogueNodeSO, Func<string>)>();

        private static DialogueNodeSO Fate(string fateFlag, Func<string> line)
        {
            DialogueNodeSO node = N(CasimirName, line(), () =>
            {
                StoryFlags.Set(fateFlag);
                VargraveQuest.CompleteStep(VargraveQuest.FateChosenFlag);
            });
            Opts(node, Leave("[Leave] (Return to Mirabel in Oakhaven.)"));
            fateNodes.Add((node, line));
            return node;
        }

        private static void RewriteFateLines()
        {
            foreach (var (node, line) in fateNodes)
            {
                if (node == null) continue;
                node.Initialize(CasimirName, line(), null, false);
                Opts(node, Leave("[Leave] (Return to Mirabel in Oakhaven.)"));
            }
        }

        private static DialogueNodeSO CasimirAfter()
        {
            string line = Has(VargraveQuest.FateCuredFlag)
                ? "Breakfast! I had forgotten breakfast. Tell Mirabel the tea is on me."
                : Has(VargraveQuest.FateDarkGiftFlag)
                    ? "How does the dark feel? You get used to the quiet. I'll teach you the rest."
                    : "The forest road is quiet tonight. I intend to keep it that way.";
            return Single(CasimirName, line, "[Leave] Goodnight, Casimir.");
        }

        #endregion

        #region Act 4: Elowen's Tower

        private static DialogueNodeSO Elowen(PlayerUnit hero)
        {
            bool slain = Has(VargraveQuest.CasimirSlainFlag);
            if (Has(VargraveQuest.FormulaHalfTowerFlag))
                return Single(ElowenName, slain
                    ? "Go. There are sleepers still to wake, and I have a hundred years of mourning to begin."
                    : "Go. He's waiting, and he is terrible at waiting quietly.", "[Leave] Rest well, Elowen.");

            DialogueNodeSO end = N(ElowenName, slain
                ? "Take the half I have, and my brooch. It is no use to him now, but the woman who stole the other half is still " +
                  "putting your village to sleep. Hurry: I heard them downstairs, rummaging for the same notes."
                : "Take my brooch, too. Cas will know it. And hurry: I heard them downstairs, rummaging for the same notes.",
                () =>
                {
                    StoryFlags.Set(VargraveQuest.FormulaHalfTowerFlag);
                    StoryFlags.Set(VargraveQuest.BroochFlag);
                    GiveItem(RoseBroochId);
                    GiveItem(DawnlightId);
                    PlayerProgressionManager.Instance?.AwardExperience(50, "Elowen's formula", "Vargrave:ElowenFormula");
                });
            Opts(end, Leave("[Leave] (Go back downstairs.)"));

            DialogueNodeSO start = N(ElowenName, slain
                ? "You smell of roses and ash. Then it is done, and you were the one who did it. (She is quiet for a long time.) " +
                  "He never hurt a soul in Oakhaven, hunter. I hope someone told you before the end."
                : "You smell of roses and old wine. Then he is still alive. Of course he is. That was the point.");
            DialogueNodeSO waits = N(ElowenName,
                "I know. I made him promise to live, and he took it far too literally. A hundred years of loyalty to a woman who " +
                "grew old and died happy. Tell him I did die happy. Tell him that first.");
            DialogueNodeSO undo = N(ElowenName,
                "The Dawnlight Elixir. Sunrise in a bottle. It makes him mortal again: one life, one heartbeat, the ordinary kind. " +
                "My apprentice stole half the recipe. The other half is here. (She points at the cauldron.)");
            DialogueNodeSO sabine = N(ElowenName,
                "And the brightest one I had. I taught her that every light can be kept. I never thought to teach her it can also be taken.");
            DialogueNodeSO smile = N(ElowenName, "(Elowen only smiles, sadly, and says nothing.)");
            var main = new List<DialogueOption> { slain ? null : O("He still waits for you.", waits), O("Can the draught be undone?", undo) };
            main.RemoveAll(o => o == null);
            if (HeroClass(hero) == CharacterClassType.Mage)
                main.Add(Check("[Elisa] Sabine Thorne was your apprentice.", "Arcana", 13, sabine, smile));
            main.Add(O("[Continue] I'll take your formula to him.", end));
            DialogueOption[] arr = main.ToArray();
            foreach (DialogueNodeSO n in new[] { start, waits, undo, sabine, smile }) Opts(n, arr);
            return start;
        }

        private static DialogueNodeSO CultNote()
        {
            DialogueNodeSO n = N("Note pinned with a black rose", Has(VargraveQuest.CasimirSlainFlag)
                ? "\"You did our work for us, hunter, and so neatly. His heart burns in my lantern now, and it burns bright. " +
                  "Come down to Vargrave's own cellar and see.\n\n- M. H.\"\n\n(The wax seal on the Skull Gate will have melted by now.)"
                : "\"Your vampire came looking for us. How gallant. Come and fetch him from Vargrave's own cellar, hunter, before " +
                  "the sun does.\n\n- M. H.\"\n\n(The wax seal on the Skull Gate will have melted by now.)",
                () => VargraveQuest.CompleteStep(VargraveQuest.CasimirTakenFlag));
            Opts(n, Leave("[Leave] The Skull Gate, then."));
            return n;
        }

        #endregion

        #region Act 5: The Skull Gate

        private static DialogueNodeSO Aldous(VargraveNpc npc)
        {
            Action calm = () =>
            {
                StoryFlags.Set(VargraveQuest.AldousCalmedFlag);
                GiveItem(FamilyKeyId);
                VargraveQuest.CompleteStep(VargraveQuest.FamilyKeyFlag, 100);
            };
            DialogueNodeSO calmed = N(AldousName,
                "...Casimir? That boy owes me forty years of letters. (He steps aside and presses an old iron key into your hand.) " +
                "Take it. The Undercroft stairs are behind my teeth.", calm);
            Opts(calmed, Leave("[Leave] Rest well, my lord."));
            DialogueNodeSO brooch = N(AldousName,
                "Elowen's. She embalmed me, you know. Lovely girl. Terrible with knots. (He gives you the family key.) " +
                "Go on. The stairs are behind my teeth.", calm);
            Opts(brooch, Leave("[Leave] Thank you, my lord."));

            var fight = O("[Fight] Back in the box, grandfather.", null, () => StartFight(npc.FightRoom));
            DialogueNodeSO lies = N(AldousName, "LIES! (The mummy's wrappings uncoil from the sarcophagus.)");
            Opts(lies, fight);

            DialogueNodeSO start = N(AldousName, "WHO... DISTURBS... the eternal rest... of House Vargrave?");
            var main = new List<DialogueOption> { Check("Your grandson's in trouble.", "Persuasion", 14, calmed, lies) };
            if (Has(VargraveQuest.BroochFlag)) main.Add(O("[Show the Rose Brooch]", brooch));
            main.Add(fight);
            main.Add(Leave("[Leave] (Back away slowly.)"));
            start.SetOptions(main);
            return start;
        }

        #endregion

        #region Act 6: Vargrave Undercroft

        private static DialogueNodeSO LanternShelf()
        {
            if (Has(VargraveQuest.LanternBrokenFlag))
                return Single("Lantern Shelves", "(The shelves are dark now. Only cold wax and carved rinds are left.)", "[Leave]");
            Action broken = () =>
            {
                StoryFlags.Set(VargraveQuest.FormulaHalfLabFlag);
                VargraveQuest.CompleteStep(VargraveQuest.LanternBrokenFlag, 100);
            };
            DialogueNodeSO found = N("Lantern Shelves",
                "(A lantern with a tiny sprig of feverfew tucked behind its stem: Mirabel's apprentice. You smash it, and a warm " +
                "light rushes up the chimney towards Oakhaven.)\n\nUnder the shelf lies the other half of the Dawnlight formula.", broken);
            DialogueNodeSO slow = N("Lantern Shelves",
                "(Every lantern looks alike. You break them one by one until, at last, a warm light rushes up the chimney towards " +
                "Oakhaven.)\n\nUnder the shelf lies the other half of the Dawnlight formula.", broken);
            DialogueNodeSO all = N("Lantern Shelves",
                "(You sweep every lantern off the shelves. Dozens of small lights rush up the chimney: every sleeper in Oakhaven " +
                "will wake tomorrow.)\n\nUnder the shelf lies the other half of the Dawnlight formula.",
                () => { StoryFlags.Set(VargraveQuest.AllSleepersFlag); broken(); });
            foreach (DialogueNodeSO n in new[] { found, slow, all }) Opts(n, Leave("[Leave]"));
            DialogueNodeSO start = N("Lantern Shelves",
                "(Dozens of carved pumpkin lanterns glow on the shelves, each holding a small, sleeping light. One of them must be Tilda's.)");
            Opts(start,
                Check("(Find the lantern that feels like Tilda.)", "Investigation", 12, found, slow),
                O("[Break them all] (Smash every lantern.)", all),
                Leave("[Leave] Not yet."));
            return start;
        }

        private static DialogueNodeSO CasimirCage()
        {
            DialogueNodeSO after = N(CasimirName,
                "Mother Hollow waits in the great hall, on my family's throne. Rude. I'll be at the manor when it's done; " +
                "sunlight and I disagree, and she has plenty of both in her stained glass.");
            Opts(after, Leave("[Leave] See you at the manor."));
            DialogueNodeSO all = N(CasimirName,
                "(The cage door and the cell locks give at once. The villagers stumble out, blinking, and Casimir lands beside you " +
                "with a bow.)",
                () => { StoryFlags.Set(VargraveQuest.PrisonersFreedFlag); StoryFlags.Set(VargraveQuest.CasimirFreedFlag); });
            DialogueNodeSO one = N(CasimirName,
                "(The cage lock gives, but the cells hold. Casimir pulls the last bars apart himself.) \"Go on. I'll see them out.\"",
                () => StoryFlags.Set(VargraveQuest.CasimirFreedFlag));
            Opts(all, O("[Continue]", after));
            Opts(one, O("[Continue]", after));
            DialogueNodeSO hoped = N(CasimirName, "I hoped. Hoping is new for me. It's awful.",
                () => StoryFlags.Set(VargraveQuest.HeartPrefix + "4"));
            DialogueNodeSO start = N(CasimirName, "Ah. My rescuer. I'd stand, but the ceiling is close and my dignity is closer.");
            DialogueOption[] main =
            {
                Check("(Free him and the prisoners together.)", "Athletics Sleight of Hand", 13, all, one),
                O("[Romance] Did you really think I wouldn't come?", hoped),
                Leave("[Leave] Hang on."),
            };
            Opts(start, main);
            Opts(hoped, main);
            return start;
        }

        private static DialogueNodeSO Prisoner()
        {
            if (Has(VargraveQuest.CasimirSlainFlag))
            {
                // hunter's path: the cage hangs empty, so the cells are opened here
                DialogueNodeSO freed = N("Prisoner",
                    "(You break the cell locks one by one. The villagers stumble out, blinking.) \"Bless you. They said the lord of " +
                    "the manor would come for us. Nobody came but you.\"",
                    () => StoryFlags.Set(VargraveQuest.PrisonersFreedFlag));
                Opts(freed, Leave("[Leave] Get out while the stairs are clear."));
                return freed;
            }
            return Single("Prisoner",
                "Please, the cage first! The lord in the cage keeps telling us jokes. It's the only thing that's kept us sane.",
                "[Leave] Hold on.");
        }

        private static DialogueNodeSO MotherHollow(VargraveNpc npc, PlayerUnit hero)
        {
            var fight = O("[Fight] The lanterns go out tonight.", null, () => StartFight(npc.FightRoom));
            DialogueNodeSO laugh = N(HollowName, "(She laughs, and the pumpkins at her feet laugh with her.)");
            Opts(laugh, fight);
            DialogueNodeSO start = N(HollowName,
                "Elowen's little hero. Do you know how many sleepers it takes to buy one more year? I stopped counting at " +
                "Oakhaven's grandmothers. Give me his heart, and I'll let you keep yours.");
            var main = new List<DialogueOption> { fight };
            switch (HeroClass(hero))
            {
                case CharacterClassType.Mage:
                {
                    DialogueNodeSO ok = N(HollowName, "(Her crown-lantern gutters.) \"What did you DO?\"",
                        () => StoryFlags.Set(VargraveQuest.HollowShieldBrokenFlag));
                    Opts(ok, fight);
                    main.Add(Check("[Elisa] Your lanterns are Elowen's spell, inverted. I can turn them back.", "Arcana", 14, ok, laugh));
                    break;
                }
                case CharacterClassType.Rogue:
                {
                    DialogueNodeSO ok = N(HollowName, "(Her hand closes on an empty lantern where her crown-light used to be.) \"Thief!\"",
                        () => StoryFlags.Set(VargraveQuest.HollowNoHealFlag));
                    Opts(ok, fight);
                    main.Add(Check("[Sylvaine] (Swap her crown-lantern for Tilda's empty one.)", "Sleight of Hand", 14, ok, laugh));
                    break;
                }
                default:
                {
                    DialogueNodeSO ok = N(HollowName, "(Her pumpkins hesitate and roll back into the shadows.)",
                        () => StoryFlags.Set(VargraveQuest.HollowNoWaveFlag));
                    Opts(ok, fight);
                    main.Add(Check("[Roland] I've faced a cursed king's guard. You're a woman with a pumpkin.", "Intimidation", 14, ok, laugh));
                    break;
                }
            }
            start.SetOptions(main);
            return start;
        }

        #endregion
    }
}
