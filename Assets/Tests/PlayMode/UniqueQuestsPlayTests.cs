using System;
using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using CastleOfTheD20.Combat;
using CastleOfTheD20.Core;
using CastleOfTheD20.DevTools;
using CastleOfTheD20.Dialogue;
using CastleOfTheD20.Economy;
using CastleOfTheD20.UI;
using CastleOfTheD20.World;

namespace CastleOfTheD20.Tests.PlayMode
{
    /// <summary>
    /// The seven newer heroes' own quests in the "Unique quests test scene" (2026-12-03), played through Editor Test
    /// Start like EditorTestStartPlayTests: each hero arrives at its station, is offered the quest by the stand-in
    /// giver, accepts it, works the station through its real interactions (dice rolled for real, a failure retried;
    /// the dice window is skipped with RerollableRoll.CanPauseOverride) and opens the reward chest. Plus the class
    /// gate (a knight is refused at the cleric's graves and chest), the party board and the reset altar.
    /// </summary>
    [Category("Slow")]
    public class UniqueQuestsPlayTests
    {
        private const string SceneName = UniqueQuestsTestBootstrap.SceneName;
        private const int HeroLevel = 3; // 400 XP: the quest's checks and reward stay below level 4 (no level-up window)

        private static readonly string[] SavedKeys = { TestSaveIsolation.Key, "CastleOfDice_MusicVolume", "CastleOfDice_SfxVolume" };
        private readonly string[] backup = new string[3];
        private readonly bool[] had = new bool[3];
        private readonly List<string> questErrors = new List<string>();

        private static readonly string[] QuestCodeMarkers =
        {
            "UniqueQuests", "ClassQuest", "ClericGrave", "ClericChapelYard", "HartTrail", "HartFork", "HartCache", "HartSnare",
            "BoulderHeave", "BoulderShaft", "RageMeter", "SingingStones", "MelodyMinigame", "StoneMelody", "DruidWolf",
            "WarlockSigil", "WarlockCircle", "Powderbeard", "CannonAim", "CannonBallistics"
        };

        private static readonly CharacterClassType[] Heroes =
        {
            CharacterClassType.Cleric, CharacterClassType.Ranger, CharacterClassType.Barbarian, CharacterClassType.Bard,
            CharacterClassType.Druid, CharacterClassType.Warlock, CharacterClassType.Pirate
        };

        [SetUp]
        public void BackupSave()
        {
            for (int i = 0; i < SavedKeys.Length; i++)
            {
                had[i] = PlayerPrefs.HasKey(SavedKeys[i]);
                if (!had[i]) continue;
                backup[i] = i == 0 ? PlayerPrefs.GetString(SavedKeys[i]) : PlayerPrefs.GetFloat(SavedKeys[i]).ToString("R", System.Globalization.CultureInfo.InvariantCulture);
            }
            questErrors.Clear();
            Application.logMessageReceived += CatchQuestErrors;
            RerollableRoll.CanPauseOverride = () => false; // no dice window: a check resolves in the same call
            DiceSystem.SetSeed(20261203);
        }

        [TearDown]
        public void RestoreSave()
        {
            Application.logMessageReceived -= CatchQuestErrors;
            RerollableRoll.CanPauseOverride = null;
            RerollableRoll.Reset();
            if (DialogueController.IsAnyDialogueOpen) DialogueController.Instance.EndDialogue();
            StoryPanelUI.CloseIfOpen();
            EditorTestStart.End();
            TestSaveIsolation.Restore();
            Time.timeScale = 1f;
            for (int i = 0; i < SavedKeys.Length; i++)
            {
                if (!had[i]) PlayerPrefs.DeleteKey(SavedKeys[i]);
                else if (i == 0) PlayerPrefs.SetString(SavedKeys[i], backup[i]);
                else PlayerPrefs.SetFloat(SavedKeys[i], float.Parse(backup[i], System.Globalization.CultureInfo.InvariantCulture));
            }
            PlayerPrefs.Save();
        }

        private void CatchQuestErrors(string message, string stackTrace, LogType type)
        {
            if (type != LogType.Exception && type != LogType.Error && type != LogType.Assert) return;
            string text = message + "\n" + stackTrace;
            for (int i = 0; i < QuestCodeMarkers.Length; i++)
            {
                if (text.IndexOf(QuestCodeMarkers[i], StringComparison.Ordinal) >= 0)
                {
                    questErrors.Add(type + ": " + message + "\n" + stackTrace);
                    return;
                }
            }
        }

        private void AssertNoQuestErrors()
        {
            Assert.IsEmpty(questErrors, "errors logged from the unique quests' code:\n" + string.Join("\n---\n", questErrors));
        }

        // ------------------------------------------------------------------------------------------------------
        // Each hero's quest from offer to reward

        [UnityTest, Timeout(300000)]
        public IEnumerator Hero_PlaysOwnQuest_ToTheReward([ValueSource(nameof(Heroes))] CharacterClassType cls)
        {
            yield return Arrive(cls, "Spawn_UQ_" + cls);
            PlayerUnit hero = Hero();
            Assert.AreEqual(cls, hero.CharacterClass.ClassType, "the hero of the class leads");
            AssertNear("Spawn_UQ_" + cls);
            Assert.IsTrue(ClassQuestDialogues.ExtendedQuestsEnabled, "the test scene hands out the newer heroes' quests");

            ClassQuests.Definition def = ClassQuests.For(cls);
            Assert.IsNotNull(def);
            Transform station = Station(cls);

            // The stand-in giver offers the quest to this hero, and it is accepted
            VillageNPC giver = station.Find("Giver") != null ? station.Find("Giver").GetComponent<VillageNPC>() : null;
            Assert.IsNotNull(giver, "the station's giver is a VillageNPC");
            var nodes = new List<DialogueNodeSO>();
            DialogueOption offer = ClassQuestDialogues.BuildOption(giver.NpcName, hero, nodes);
            Assert.IsNotNull(offer, $"'{giver.NpcName}' offers {def.Title} to the {cls}");
            foreach (DialogueNodeSO n in nodes) UnityEngine.Object.Destroy(n);
            Assert.IsTrue(QuestManager.Instance.StartQuest(def.QuestId), "the quest is accepted");
            Assert.AreEqual(QuestState.InProgress, QuestManager.Instance.GetQuestState(def.QuestId));

            // The reward chest waits, hidden or out of reach, until the station is solved
            ClassQuestReward reward = Chest(station, cls);
            ChestRewardInteraction chest = reward.GetComponent<ChestRewardInteraction>();
            Assert.IsTrue(ChestClosedOff(station, chest), $"the {cls}'s chest is hidden or locked before the quest is done");
            Assert.IsFalse(ClassQuests.IsRewarded(def));

            yield return Solve(cls, station);
            for (int i = 0; i < 10; i++) yield return null;

            // Every animation has played out: the chest is there and in reach
            float until = Time.realtimeSinceStartup + 15f;
            while (ChestClosedOff(station, chest) && Time.realtimeSinceStartup < until) yield return null;
            Assert.IsFalse(ChestClosedOff(station, chest), $"the {cls}'s chest is reachable once the quest is done");

            int bonusBefore = hero.WeaponDamageBonus;
            int xpBefore = PlayerProgressionManager.Instance.Experience;
            yield return Use(chest);
            Assert.IsTrue(chest.IsOpen, "the chest opened");
            Assert.IsTrue(StoryFlags.Has(def.RewardFlag), "the reward flag is set");
            Assert.AreEqual(QuestState.Completed, QuestManager.Instance.GetQuestState(def.QuestId), "the quest is completed");
            Assert.AreEqual(bonusBefore + 1, hero.WeaponDamageBonus, "+1 weapon damage");
            Assert.AreEqual(xpBefore + ExperienceTable.ClassQuestXP, PlayerProgressionManager.Instance.Experience, "+150 XP");

            // Opening it again pays nothing more
            yield return Use(chest);
            Assert.AreEqual(bonusBefore + 1, hero.WeaponDamageBonus, "the reward is paid once");
            Assert.IsNull(ClassQuestDialogues.BuildOption(giver.NpcName, hero, null), "a finished quest is not offered again");
            AssertNoQuestErrors();
        }

        // ------------------------------------------------------------------------------------------------------
        // The class gate

        [UnityTest, Timeout(300000)]
        public IEnumerator Knight_IsRefused_AtTheClericsGraveAndChest_AndTheRewardWaits()
        {
            yield return Arrive(CharacterClassType.Warrior, "Spawn_UQ_" + CharacterClassType.Cleric);
            PlayerUnit knight = Hero();
            Assert.AreEqual(CharacterClassType.Warrior, knight.CharacterClass.ClassType);
            Assert.IsNull(Party.Find(CharacterClassType.Cleric), "no cleric travels with the knight");

            Transform station = Station(CharacterClassType.Cleric);
            ClassQuests.Definition def = ClassQuests.Cleric;
            VillageNPC giver = station.Find("Giver").GetComponent<VillageNPC>();
            Assert.IsNull(ClassQuestDialogues.BuildOption(giver.NpcName, knight, null), "Othelia's cleric quest is not offered to the knight");

            // The grave: a toast, no talk, nothing laid
            ClericGrave[] graves = station.GetComponentsInChildren<ClericGrave>(true);
            Assert.AreEqual(ClericRites.GraveCount, graves.Length);
            yield return Use(graves[0]);
            Assert.IsFalse(DialogueController.IsAnyDialogueOpen, "the knight gets no rite to speak");
            Assert.IsFalse(graves[0].IsLaid);
            Assert.IsFalse(StoryFlags.Has(ClericRites.LaidFlag(graves[0].GraveNumber)));

            // The crypt opened by other means (the public test path): the chest stays sealed for the knight
            foreach (ClericGrave g in graves) g.Lay();
            ClassQuestReward reward = Chest(station, CharacterClassType.Cleric);
            ChestRewardInteraction chest = reward.GetComponent<ChestRewardInteraction>();
            float until = Time.realtimeSinceStartup + 15f;
            while (ChestClosedOff(station, chest) && Time.realtimeSinceStartup < until) yield return null;
            Assert.IsFalse(ChestClosedOff(station, chest), "the crypt opened on the chest");

            int knightBonus = knight.WeaponDamageBonus;
            int xp = PlayerProgressionManager.Instance.Experience;
            Assert.AreEqual(ClassQuestReward.RefusalMessage(CharacterClassType.Cleric), reward.Refusal(knight));
            yield return Use(chest);
            Assert.IsFalse(chest.IsOpen, "the seal holds the lid for the knight");
            Assert.IsFalse(StoryFlags.Has(def.RewardFlag), "no reward given");
            Assert.AreEqual(knightBonus, knight.WeaponDamageBonus, "the knight's weapon is unchanged");
            Assert.AreEqual(xp, PlayerProgressionManager.Instance.Experience, "no XP");

            // The reward is not lost: once the cleric leads, the chest opens for her
            Assert.IsTrue(UniqueQuestsPartyBoard.MakeLeader(CharacterClassType.Cleric));
            for (int i = 0; i < 10; i++) yield return null;
            PlayerUnit cleric = Hero();
            Assert.AreEqual(CharacterClassType.Cleric, cleric.CharacterClass.ClassType);
            int clericBonus = cleric.WeaponDamageBonus;
            yield return Use(chest);
            Assert.IsTrue(chest.IsOpen);
            Assert.IsTrue(StoryFlags.Has(def.RewardFlag), "the cleric claims the reward");
            Assert.AreEqual(clericBonus + 1, cleric.WeaponDamageBonus);
            AssertNoQuestErrors();
        }

        // ------------------------------------------------------------------------------------------------------
        // The hub: party board and reset altar

        [UnityTest, Timeout(300000)]
        public IEnumerator PartyBoard_MakesTheChosenHeroLead()
        {
            yield return Arrive(CharacterClassType.Warrior, UniqueQuestsTestBootstrap.HubSpawnName);
            UniqueQuestsPartyBoard board = UnityEngine.Object.FindAnyObjectByType<UniqueQuestsPartyBoard>();
            Assert.IsNotNull(board, "the hub has a party board");

            // A hero from outside the party: the bard leads, the knight stays on as a companion
            yield return Use(board);
            Assert.IsTrue(UniqueQuestsPartyPanel.IsOpen, "the board's window opens");
            UniqueQuestsPartyPanel.Instance.Pick(Array.IndexOf(UniqueQuestsPartyBoard.BoardOrder, CharacterClassType.Bard));
            for (int i = 0; i < 20; i++) yield return null;
            Assert.IsFalse(UniqueQuestsPartyPanel.IsOpen);
            Assert.IsFalse(ClassQuestMinigames.AnyOpen, "the panel count is back to zero");
            Assert.AreEqual(CharacterClassType.Bard, Hero().CharacterClass.ClassType, "the bard leads");
            Assert.IsNotNull(Party.Find(CharacterClassType.Warrior), "the knight travels on as a companion");
            Assert.IsNotNull(ClassQuestDialogues.BuildOption("The Blonde Elf", Hero(), null), "the elf now offers the bard's quest");

            // A hero already in the party takes control the normal way
            yield return Use(board);
            UniqueQuestsPartyPanel.Instance.Pick(Array.IndexOf(UniqueQuestsPartyBoard.BoardOrder, CharacterClassType.Warrior));
            for (int i = 0; i < 30; i++) yield return null;
            PartySwitch.CanSwitch(out string why);
            PlayerUnit roland = PartySpawner.Instance != null ? PartySpawner.Instance.FindCompanion(CharacterClassType.Warrior) : null;
            Assert.AreEqual(CharacterClassType.Warrior, Hero().CharacterClass.ClassType,
                $"the knight leads again (switch: {why ?? "allowed"}; companion {(roland != null ? roland.name + " active " + roland.gameObject.activeInHierarchy : "missing")})");
            AssertNoQuestErrors();
        }

        [UnityTest, Timeout(300000)]
        public IEnumerator ResetStation_UndoesACompletedQuest()
        {
            yield return Arrive(CharacterClassType.Cleric, "Spawn_UQ_" + CharacterClassType.Cleric);
            PlayerUnit cleric = Hero();
            ClassQuests.Definition def = ClassQuests.Cleric;
            int bonusBefore = cleric.WeaponDamageBonus;
            Assert.IsTrue(QuestManager.Instance.StartQuest(def.QuestId));

            Transform station = Station(CharacterClassType.Cleric);
            foreach (ClericGrave g in station.GetComponentsInChildren<ClericGrave>(true)) g.Lay();
            ChestRewardInteraction chest = Chest(station, CharacterClassType.Cleric).GetComponent<ChestRewardInteraction>();
            float until = Time.realtimeSinceStartup + 15f;
            while (ChestClosedOff(station, chest) && Time.realtimeSinceStartup < until) yield return null;
            yield return Use(chest);
            Assert.IsTrue(StoryFlags.Has(def.RewardFlag));
            Assert.AreEqual(bonusBefore + 1, cleric.WeaponDamageBonus);

            // The altar on the hub resets the quests and reloads the scene
            UniqueQuestsResetStation altar = UnityEngine.Object.FindAnyObjectByType<UniqueQuestsResetStation>();
            Assert.IsNotNull(altar, "the hub has the reset altar");
            yield return Use(altar);
            yield return null;
            until = Time.realtimeSinceStartup + 60f;
            while (Time.realtimeSinceStartup < until && (SceneLoader.Instance != null && SceneLoader.Instance.IsLoading)) yield return null;
            for (int i = 0; i < 30; i++) yield return null;
            Assert.AreEqual(SceneName, SceneManager.GetActiveScene().name);

            Assert.IsFalse(StoryFlags.Has(def.RewardFlag), "the reward flag is cleared");
            Assert.IsFalse(StoryFlags.Has(ClericRites.BlessedFlag), "the crypt flag is cleared");
            for (int g = 1; g <= ClericRites.GraveCount; g++) Assert.IsFalse(ClericRites.IsLaid(g), "grave " + g + " is restless again");
            Assert.AreEqual(QuestState.NotStarted, QuestManager.Instance.GetQuestState(def.QuestId), "the quest is not started");
            Assert.AreEqual(bonusBefore, Hero().WeaponDamageBonus, "the +1 weapon damage is taken back");

            station = Station(CharacterClassType.Cleric);
            ChestRewardInteraction fresh = Chest(station, CharacterClassType.Cleric).GetComponent<ChestRewardInteraction>();
            Assert.IsTrue(ChestClosedOff(station, fresh), "the chest is hidden again");
            Assert.IsFalse(fresh.IsOpen, "the chest is closed again, ready to be earned");
            VillageNPC giver = station.Find("Giver").GetComponent<VillageNPC>();
            Assert.IsNotNull(ClassQuestDialogues.BuildOption(giver.NpcName, Hero(), null), "Othelia offers the quest again");
            AssertNoQuestErrors();
        }

        // ------------------------------------------------------------------------------------------------------
        // Solving each station through its real interactions

        private IEnumerator Solve(CharacterClassType cls, Transform station)
        {
            switch (cls)
            {
                case CharacterClassType.Cleric: yield return SolveCleric(station); break;
                case CharacterClassType.Ranger: yield return SolveRanger(station); break;
                case CharacterClassType.Barbarian: yield return SolveBarbarian(station); break;
                case CharacterClassType.Bard: yield return SolveBard(station); break;
                case CharacterClassType.Druid: yield return SolveDruid(station); break;
                case CharacterClassType.Warlock: yield return SolveWarlock(station); break;
                case CharacterClassType.Pirate: yield return SolvePirate(station); break;
            }
        }

        private IEnumerator SolveCleric(Transform station)
        {
            ClericGrave[] graves = station.GetComponentsInChildren<ClericGrave>(true);
            Assert.AreEqual(ClericRites.GraveCount, graves.Length, "four graves");
            foreach (ClericGrave grave in graves)
            {
                string rite = ClericRites.RiteName(ClericRites.Graves[grave.GraveNumber - 1].Wish);
                ClericGrave g = grave;
                yield return Talk(g, () => g.IsLaid, o => o.OptionText.Contains(rite));
                Assert.IsTrue(g.IsLaid, "grave " + g.GraveNumber + " is laid to rest");
            }
            Assert.IsTrue(StoryFlags.Has(ClericRites.BlessedFlag), "all four rest: the crypt opens");
        }

        private IEnumerator SolveRanger(Transform station)
        {
            HartForkMarker[] forks = station.GetComponentsInChildren<HartForkMarker>(true);
            HartTrail trail = station.GetComponentInChildren<HartTrail>(true);
            Assert.AreEqual(HartTrailState.ForkCount, forks.Length, "three forks");
            Assert.IsNotNull(trail);
            Array.Sort(forks, (a, b) => a.Fork.CompareTo(b.Fork));
            HartCacheRope rope = station.GetComponentInChildren<HartCacheRope>(true);
            Assert.IsNotNull(rope);

            // The rope can't be shot before the trail is read
            yield return Use(rope);
            Assert.IsFalse(rope.IsDropped, "the cache hangs until the forks are read");

            foreach (HartForkMarker fork in forks)
            {
                yield return Use(fork);
                Assert.IsTrue(trail.State.IsRead(fork.Fork), "fork " + (fork.Fork + 1) + " is read (sure or uncertain)");
            }
            Assert.IsTrue(trail.State.AllRead);

            for (int attempt = 0; attempt < 30 && !rope.IsDropped; attempt++)
            {
                yield return Use(rope);
                float until = Time.realtimeSinceStartup + 5f;
                while (!StoryFlags.Has(HartTrailState.CacheDroppedFlag) && Time.realtimeSinceStartup < until && RopeBusy(rope)) yield return null;
                yield return WaitSeconds(1.2f);
            }
            Assert.IsTrue(rope.IsDropped, "the shot snaps the rope");
            Assert.IsTrue(StoryFlags.Has(HartTrailState.CacheDroppedFlag));
        }

        private static bool RopeBusy(HartCacheRope rope) => !rope.IsDropped;

        private IEnumerator SolveBarbarian(Transform station)
        {
            BoulderShaft shaft = station.GetComponentInChildren<BoulderShaft>(true);
            Assert.IsNotNull(shaft);
            BoulderHeave[] boulders = shaft.Boulders;
            Assert.AreEqual(RageMeterMath.BoulderCount, boulders.Length);

            for (int b = 0; b < boulders.Length; b++)
            {
                BoulderHeave heave = boulders[b];
                for (int attempt = 0; attempt < 30 && !heave.IsMoved; attempt++)
                {
                    yield return Use(heave);
                    Assert.IsTrue(RageMeterUI.IsOpen, "the rage meter opens for boulder " + heave.Boulder);
                    RageMeterUI meter = RageMeterUI.Instance;
                    meter.BeginHold();
                    for (int t = 0; t < 400 && !RageMeterMath.InBand(meter.Value, heave.Boulder); t++) meter.Tick(0.005f);
                    meter.Release();
                    Assert.IsFalse(RageMeterUI.IsOpen);
                    yield return WaitDice();
                    float until = Time.realtimeSinceStartup + 5f;
                    while (!heave.IsMoved && Time.realtimeSinceStartup < until && !StoryFlags.Has(BoulderShaftState.MovedFlag(heave.Boulder))) yield return null;
                    if (!heave.IsMoved) yield return null;
                }
                Assert.IsTrue(heave.IsMoved, "boulder " + heave.Boulder + " is heaved aside");
                yield return WaitSeconds(1.2f); // the roll aside
            }
            Assert.IsTrue(StoryFlags.Has(BoulderShaftState.ClearedFlag), "the shaft is clear");
        }

        private IEnumerator SolveBard(Transform station)
        {
            SingingStones stones = station.GetComponentInChildren<SingingStones>(true);
            Assert.IsNotNull(stones);
            yield return Use(stones);
            Assert.IsTrue(MelodyMinigameUI.IsOpen, "the lute panel opens");
            MelodyMinigameUI.Instance.FeelTheRhythm(); // the Performance check of round one

            float until = Time.realtimeSinceStartup + 120f;
            while (!stones.IsAnswered && Time.realtimeSinceStartup < until)
            {
                StoneMelody melody = MelodyMinigameUI.CurrentMelody;
                if (MelodyMinigameUI.IsOpen && melody != null && !melody.IsFinished)
                {
                    MelodyMinigameUI.Instance.FeelTheRhythm(); // each new round starts with its own check (ignored once rolled)
                    MelodyMinigameUI.Instance.Pluck(melody.Expected); // counts only while the bard answers
                }
                yield return null;
            }
            Assert.IsTrue(stones.IsAnswered, "the song is sung back");
            Assert.IsTrue(StoryFlags.Has(SingingStones.AnsweredFlag));
            Assert.IsFalse(MelodyMinigameUI.IsOpen, "the lute panel closes");
            yield return WaitSeconds(4.5f); // the stones ring and the vault door sinks
        }

        private IEnumerator SolveDruid(Transform station)
        {
            DruidWolf wolf = station.GetComponentInChildren<DruidWolf>(true);
            Assert.IsNotNull(wolf);
            yield return Talk(wolf, () => StoryFlags.Has(DruidWolfSteps.HealedFlag), o => o.OptionText.StartsWith("[", StringComparison.Ordinal) && o.OptionText.Contains(" DC "));
            Assert.IsTrue(wolf.IsHealed, "the wolf is mended");
            yield return WaitSeconds(4f); // the grove regrows
        }

        private IEnumerator SolveWarlock(Transform station)
        {
            WarlockSigil[] sigils = station.GetComponentsInChildren<WarlockSigil>(true);
            Assert.AreEqual(WarlockPacts.StoneCount, sigils.Length);
            foreach (WarlockSigil sigil in sigils)
            {
                WarlockSigil s = sigil;
                WarlockPacts.Pair pair = WarlockPacts.Pairs[WarlockPacts.FirstPair(s.StoneNumber)];
                string honest = pair.TrueIndex == 0 ? "first pact" : "second pact";
                yield return Talk(s, () => s.IsLit, o => o.OptionText.Contains("small print") || o.OptionText.Contains(honest));
                Assert.IsTrue(s.IsLit, "sigil " + s.StoneNumber + " is sealed");
            }
            Assert.IsTrue(StoryFlags.Has(WarlockPacts.SealedFlag), "three sigils burn: the chest comes");
            yield return WaitSeconds(1.5f);
        }

        private IEnumerator SolvePirate(Transform station)
        {
            PowderbeardChart chart = station.GetComponentInChildren<PowderbeardChart>(true);
            PowderbeardCannon cannon = station.GetComponentInChildren<PowderbeardCannon>(true);
            Assert.IsNotNull(chart);
            Assert.IsNotNull(cannon);
            Assert.IsTrue(cannon.IsSolved, "the gun has a firing solution");

            // The gun won't fire before the chart is read
            yield return Use(cannon);
            Assert.IsFalse(CannonAimUI.IsOpen, "firing blind is refused");

            yield return Use(chart);
            Assert.IsTrue(StoryFlags.Has(PowderbeardCannon.ChartReadFlag), "the chart is read");
            StoryPanelUI.CloseIfOpen();
            yield return null;

            for (int attempt = 0; attempt < 30 && !cannon.IsOpened; attempt++)
            {
                if (!CannonAimUI.IsOpen) yield return Use(cannon);
                Assert.IsTrue(CannonAimUI.IsOpen, "the aim panel opens");
                CannonAimUI.Instance.SetAim(cannon.TargetYaw, cannon.TargetElevation);
                Assert.AreNotEqual(CannonBallistics.SureMiss, cannon.AimDc,
                    $"laid by the chart the gun can hit (yaw {cannon.Yaw:F1}/{cannon.TargetYaw:F1}, elevation {cannon.Elevation:F1}/{cannon.TargetElevation:F1}, off by {cannon.AimError:F2} m)");
                CannonAimUI.Instance.Fire();
                yield return WaitDice();
                float until = Time.realtimeSinceStartup + 6f;
                while (cannon.IsFiring && Time.realtimeSinceStartup < until) yield return null;
                yield return null;
            }
            Assert.IsTrue(cannon.IsOpened, "the sea wall bursts");
            Assert.IsTrue(StoryFlags.Has(PowderbeardCannon.CoveOpenedFlag));
            Assert.IsFalse(CannonAimUI.IsOpen, "the aim panel closes on a hit");
            yield return WaitSeconds(2.5f);
        }

        // ------------------------------------------------------------------------------------------------------
        // Helpers

        /// <summary>
        /// Talks <paramref name="target"/> through until <paramref name="done"/>: picks the first choice
        /// <paramref name="prefer"/> likes, else a "[Continue]" choice, else leaves; talks again when the window closes.
        /// </summary>
        private IEnumerator Talk(Interactable target, Func<bool> done, Func<DialogueOption, bool> prefer)
        {
            for (int step = 0; step < 120; step++)
            {
                if (done() && !DialogueController.IsAnyDialogueOpen) yield break;
                if (!DialogueController.IsAnyDialogueOpen)
                {
                    yield return Use(target);
                    Assert.IsTrue(DialogueController.IsAnyDialogueOpen || done(), $"'{target.name}' opens a talk");
                    continue;
                }

                DialogueNodeSO node = DialogueController.Instance.CurrentNode;
                Assert.IsNotNull(node);
                IReadOnlyList<DialogueOption> options = node.Options;
                DialogueOption pick = null;
                if (!done())
                {
                    for (int i = 0; i < options.Count && pick == null; i++)
                        if (options[i].Handler != null && prefer(options[i])) pick = options[i];
                    for (int i = 0; i < options.Count && pick == null; i++)
                        if (options[i].Handler != null && options[i].OptionText.StartsWith("[Continue]", StringComparison.Ordinal)) pick = options[i];
                }
                for (int i = 0; i < options.Count && pick == null; i++)
                    if (options[i].Handler == null) pick = options[i];
                Assert.IsNotNull(pick, $"a choice to make on \"{node.DialogueText}\"");
                DialogueController.Instance.SelectOption(pick);
                yield return WaitDice();
            }
            Assert.Fail($"'{target.name}' was not finished in 120 dialogue steps");
        }

        /// <summary>Steps the leader next to <paramref name="target"/> and uses it as a click would (TriggerInteraction).</summary>
        private static IEnumerator Use(Interactable target)
        {
            Assert.IsNotNull(target);
            StandBy(target);
            yield return null;
            PlayerUnit hero = Hero();
            Assert.IsTrue(target.DistanceTo(hero.transform.position) <= target.InteractionRadius,
                $"the hero stands within reach of '{target.name}' ({target.DistanceTo(hero.transform.position):F1} m > {target.InteractionRadius:F1} m)");
            target.TriggerInteraction(hero);
            yield return null;
            yield return WaitDice();
        }

        /// <summary>Waits for the d20 window (DiceUIController shows every roll) and the check's outcome after it.</summary>
        private static IEnumerator WaitDice()
        {
            yield return null;
            float until = Time.realtimeSinceStartup + 12f;
            while (DiceUIController.Instance != null && DiceUIController.Instance.IsDisplaying && Time.realtimeSinceStartup < until) yield return null;
            yield return null;
            yield return null;
        }

        private static void StandBy(Interactable target)
        {
            PlayerExplorationMovement movement = Party.LeaderMovement;
            Assert.IsNotNull(movement, "the leader can move");
            Vector3 at = target.transform.position;
            Vector3 from = movement.transform.position - at;
            from.y = 0f;
            from = from.sqrMagnitude > 0.01f ? from.normalized : Vector3.back;
            float reach = Mathf.Min(1.2f, target.InteractionRadius * 0.5f);
            Vector3 spot = at + from * reach;
            spot.y = movement.transform.position.y;
            if (NavMesh.SamplePosition(new Vector3(spot.x, at.y, spot.z), out NavMeshHit hit, 4f, NavMesh.AllAreas)) spot = hit.position;
            movement.StopMoving();
            movement.TeleportTo(spot, Quaternion.LookRotation(-from));
        }

        private static IEnumerator WaitSeconds(float seconds)
        {
            float until = Time.realtimeSinceStartup + seconds;
            while (Time.realtimeSinceStartup < until) yield return null;
        }

        /// <summary>Hidden (inactive), not openable, or shut behind the barbarian's boulders.</summary>
        private static bool ChestClosedOff(Transform station, ChestRewardInteraction chest)
        {
            if (!chest.gameObject.activeInHierarchy || !chest.IsInteractable) return true;
            BoulderShaft shaft = station.GetComponentInChildren<BoulderShaft>(true);
            if (shaft != null)
            {
                foreach (Collider c in shaft.Blockers)
                    if (c != null && c.enabled) return true;
            }
            return false;
        }

        private static Transform Station(CharacterClassType cls)
        {
            GameObject station = GameObject.Find("Station_" + cls);
            Assert.IsNotNull(station, "the scene has Station_" + cls);
            return station.transform;
        }

        private static ClassQuestReward Chest(Transform station, CharacterClassType cls)
        {
            foreach (ClassQuestReward r in station.GetComponentsInChildren<ClassQuestReward>(true))
                if (r.QuestClass == cls) return r;
            foreach (ClassQuestReward r in UnityEngine.Object.FindObjectsByType<ClassQuestReward>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                if (r.QuestClass == cls) return r;
            Assert.Fail("no reward chest for the " + cls);
            return null;
        }

        private IEnumerator Arrive(CharacterClassType hero, string spawn)
        {
            var setup = new EditorTestStartSetup
            {
                scene = SceneName,
                spawn = spawn,
                hero = hero,
                level = HeroLevel,
                runesOfFate = 0,
            };

            LogAssert.ignoreFailingMessages = true;
            SceneManager.LoadScene(TavernEntrance.VillageSceneName);
            yield return null;
            EditorTestStart.Begin(JsonUtility.ToJson(setup.BuildSave()), setup.spawn);

            float until = Time.realtimeSinceStartup + 90f;
            while (!EditorTestStart.IsReady && Time.realtimeSinceStartup < until) yield return null;
            Assert.IsTrue(EditorTestStart.IsReady, "the test start finished");
            for (int i = 0; i < 20; i++) yield return null;

            // Test Start sets the leader's level only: the companions' catch-up level-ups (and any left by an earlier
            // test) would hold PartySwitch ("Finish the level-up first."), as in LibraryArrivalPartyPlayTests
            if (LevelUpUIController.Instance != null) LevelUpUIController.Instance.DiscardPendingLevelUps();

            Assert.AreEqual(SceneName, SceneManager.GetActiveScene().name, "the hero is in the Unique quests test scene");
            Assert.AreEqual(GamePlayMode.Exploration, GameManager.Instance.CurrentMode);
            Assert.IsNotNull(Hero(), "a hero leads");
            Assert.AreEqual(hero, Hero().CharacterClass.ClassType);
            Assert.AreEqual(HeroLevel, Hero().Level);
            questErrors.Clear(); // only what happens in the scene counts
        }

        private static void AssertNear(string spawnName)
        {
            GameObject spawn = GameObject.Find(spawnName);
            Assert.IsNotNull(spawn, spawnName);
            Vector3 d = Hero().transform.position - spawn.transform.position;
            d.y = 0f;
            Assert.Less(d.magnitude, 3f, "the hero stands at " + spawnName);
        }

        private static PlayerUnit Hero() => Party.Leader;
    }
}
