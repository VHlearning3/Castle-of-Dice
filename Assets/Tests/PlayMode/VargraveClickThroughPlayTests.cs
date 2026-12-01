using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Text;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using CastleOfTheD20.Combat;
using CastleOfTheD20.Core;
using CastleOfTheD20.Data;
using CastleOfTheD20.Dialogue;
using CastleOfTheD20.Economy;
using CastleOfTheD20.UI;
using CastleOfTheD20.World;

namespace CastleOfTheD20.Tests.PlayMode
{
    /// <summary>
    /// "A Rose for Vargrave" acts 4 to 7 played the way a player does it (Vili 2026-12-01: he could not find the way from
    /// Elowen's Tower to the Skull Gate): from the marsh after supper, every move is a click on a door, a person, the
    /// stairs or the floor in front of a fight (<see cref="PlayerExplorationMovement.WalkToInteract"/> and
    /// <see cref="PlayerExplorationMovement.MoveTo"/>, the same calls a mouse click makes), and every answer is a picked
    /// choice. Nothing is teleported. Fights are started by walking into them and won by felling the foes on the grid.
    /// When a click does not get there, the step is written down as STUCK (with where the hero stood), the test pushes on
    /// by hand so the later acts are still checked, and fails at the end with the whole list. The report goes to
    /// Logs/vargrave_clicks.txt (or VARGRAVE_CLICKS_DIR). Also checks the guidance on the way: the journal's next step,
    /// the glow on the stairs and the note, and what the locked Skull Gate says.
    /// </summary>
    [Category("Slow")]
    public class VargraveClickThroughPlayTests
    {
        private const float WalkTimeout = 90f;
        private readonly StringBuilder log = new StringBuilder();
        private readonly List<string> stuck = new List<string>();
        private string saveBackup;

        [SetUp]
        public void Backup()
        {
            saveBackup = PlayerPrefs.HasKey(TestSaveIsolation.Key) ? PlayerPrefs.GetString(TestSaveIsolation.Key) : null;
            log.Clear();
            stuck.Clear();
        }

        [TearDown]
        public void Restore()
        {
            Time.timeScale = 1f;
            StoryPanelUI.CloseIfOpen();
            if (DialogueController.Instance != null && DialogueController.Instance.IsInDialogue) DialogueController.Instance.EndDialogue();
            PlayerPrefs.DeleteKey(SaveSystem.AutosaveKey);
            if (saveBackup != null) PlayerPrefs.SetString(TestSaveIsolation.Key, saveBackup);
            else PlayerPrefs.DeleteKey(TestSaveIsolation.Key);
            PlayerPrefs.Save();
            string dir = Environment.GetEnvironmentVariable("VARGRAVE_CLICKS_DIR");
            if (string.IsNullOrEmpty(dir)) dir = "Logs";
            Directory.CreateDirectory(dir);
            File.WriteAllText(Path.Combine(dir, "vargrave_clicks.txt"), log.ToString());
        }

        [UnityTest, Timeout(2400000)]
        public IEnumerator Acts4To7_PlayWithClicksOnly()
        {
            yield return StartAdventure("Character_Warrior_SirRoland");
            foreach (string f in new[] { VargraveQuest.AcceptedFlag, VargraveQuest.MarshFightWonFlag, VargraveQuest.MetCasimirFlag, VargraveQuest.SupperFlag })
                StoryFlags.Set(f);
            VargraveQuest.Accept();
            yield return Load(VargraveZones.SwampScene, VargraveZones.SpawnMarshFromManor);
            Note("Start: Blackfen Marsh at the ferry, after supper. Objective: " + VargraveQuest.CurrentObjective());

            // The Skull Gate before the tower: what does it tell a lost player?
            DoorTeleporter skullGate = Door("Door_Marsh_SkullGate");
            Assert.IsTrue(skullGate.IsStoryLocked);
            StringAssert.Contains("Elowen's Tower", skullGate.LockedText, "The sealed Skull Gate points at the tower.");
            StringAssert.Contains("Elowen's Tower", VargraveQuest.CurrentObjective(), "The journal sends the hero to the tower.");

            // ---- Act 4: Elowen's Tower
            yield return ClickDoor("Door_Marsh_Tower", VargraveZones.TowerScene);
            yield return ClickFight(VargraveQuest.TowerRoomKey);
            StringAssert.Contains("spiral stairs", VargraveQuest.CurrentObjective(), "After the fight: up the stairs.");
            VargraveNpc up = Npc(VargraveNpc.Kind.StairsUp);
            Assert.IsTrue(up.Beacon != null && up.Beacon.IsShowing, "The stairs up glow.");
            yield return ClickStairs(VargraveNpc.Kind.StairsUp, true);
            yield return ClickTalk(VargraveNpc.Kind.Elowen, "Can the draught be undone?", "[Continue] I'll take your formula");
            Assert.IsTrue(StoryFlags.Has(VargraveQuest.FormulaHalfTowerFlag), "Elowen gives her half of the formula.");
            yield return Frames(10);
            StringAssert.Contains("downstairs", VargraveQuest.CurrentObjective(), "After Elowen: back down to the note.");
            VargraveNpc note = Npc(VargraveNpc.Kind.CultNote);
            Assert.IsTrue(note.Beacon != null && note.Beacon.IsShowing, "The cult's note glows.");
            VargraveNpc down = Npc(VargraveNpc.Kind.StairsDown);
            Assert.IsTrue(down.Beacon != null && down.Beacon.IsShowing, "The stairs down glow.");
            yield return ClickStairs(VargraveNpc.Kind.StairsDown, false);
            yield return ClickTalk(VargraveNpc.Kind.CultNote, "[Leave] The Skull Gate");
            Assert.IsTrue(StoryFlags.Has(VargraveQuest.CasimirTakenFlag), "Reading the note opens the Skull Gate.");
            Assert.IsFalse(note.Beacon.IsShowing, "A read note stops glowing.");
            StringAssert.Contains("Skull Gate", VargraveQuest.CurrentObjective());

            // ---- Act 5: the Skull Gate
            yield return ClickDoor("Door_Tower_Marsh", VargraveZones.SwampScene);
            yield return ClickDoor("Door_Marsh_SkullGate", VargraveZones.SkullScene);
            StringAssert.Contains("Aldous", Door("Door_Skull_Undercroft").LockedText, "The skull's iron door names who holds the key.");
            yield return ClickTalk(VargraveNpc.Kind.Aldous, "[Show the Rose Brooch]");
            Assert.IsTrue(StoryFlags.Has(VargraveQuest.FamilyKeyFlag), "Lord Aldous gives the family key.");

            // ---- Act 6: the Vargrave Undercroft
            yield return ClickDoor("Door_Skull_Undercroft", VargraveZones.UndercroftScene);
            yield return ClickTalk(VargraveNpc.Kind.LanternShelf, "[Break them all]");
            Assert.IsTrue(StoryFlags.Has(VargraveQuest.LanternBrokenFlag), "Tilda's lantern is broken.");
            yield return ClickTalk(VargraveNpc.Kind.CasimirCage, "(Free him");
            yield return ClickTalk(VargraveNpc.Kind.MotherHollow, "[Fight]");
            yield return WinCurrentFight("Mother Hollow (from her conversation)", 30f);
            Assert.IsTrue(StoryFlags.Has(VargraveQuest.HollowDefeatedFlag), "Mother Hollow is beaten.");

            // ---- Act 7: one dance at Vargrave
            yield return ClickDoor("Door_Undercroft_Manor", VargraveZones.ManorScene);
            yield return ClickTalk(VargraveNpc.Kind.CasimirManor, "She told me to tell you", "[Continue]", "[Dance]", "[Continue]", "[Give him the Dawnlight Elixir]");
            Assert.IsTrue(StoryFlags.Has(VargraveQuest.FateChosenFlag), "Casimir's fate is chosen.");
            Assert.IsTrue(QuestManager.Instance.IsReadyToTurnIn(VargraveQuest.QuestId), "Every act is done.");
            StringAssert.Contains("Mirabel", VargraveQuest.CurrentObjective());

            Note(stuck.Count == 0 ? "RESULT: every step was reached with clicks." : "RESULT: " + stuck.Count + " step(s) stuck:\n  " + string.Join("\n  ", stuck));
            Debug.Log("[VargraveClickThrough]\n" + log);
            Assert.IsEmpty(stuck, "Steps a click did not reach:\n" + string.Join("\n", stuck));
        }

        #region Clicks

        /// <summary>Clicks a door (walks to it and goes through) and waits for the next zone.</summary>
        private IEnumerator ClickDoor(string doorName, string toScene)
        {
            DoorTeleporter door = Door(doorName);
            Assert.IsFalse(door.IsStoryLocked, doorName + " is open: " + door.LockedText);
            yield return new WaitForSecondsRealtime(1.2f); // doors ignore the first moments after a load
            yield return Walk(doorName, door, () => SceneManager.GetActiveScene().name == toScene || Loading());
            if (SceneManager.GetActiveScene().name != toScene && !Loading())
            {
                Stuck(doorName, door.transform);
                door.PerformTeleport(Hero().gameObject);
                yield return Frames(2);
            }
            yield return WaitForLoad();
            CloseModals();
            Assert.AreEqual(toScene, SceneManager.GetActiveScene().name, "Through " + doorName);
            Note("Through " + doorName + " into " + toScene + ". Objective: " + VargraveQuest.CurrentObjective());
            yield return new WaitForSecondsRealtime(1f);
        }

        /// <summary>Clicks the tower stairs and checks the hero changed floor.</summary>
        private IEnumerator ClickStairs(VargraveNpc.Kind kind, bool goingUp)
        {
            VargraveNpc stairs = Npc(kind);
            Func<bool> arrived = () => goingUp ? Hero().transform.position.y > 4f : Hero().transform.position.y < 4f;
            yield return Walk(kind.ToString(), stairs, arrived);
            if (!arrived())
            {
                Stuck(kind.ToString(), stairs.transform);
                stairs.Interact(Hero());
            }
            yield return Frames(20);
            Assert.IsTrue(arrived(), kind + " changes floor");
            Note(kind + ": hero now at " + Hero().transform.position);
        }

        /// <summary>Clicks a person or story object, waits for the conversation and picks the given choices in order.</summary>
        private IEnumerator ClickTalk(VargraveNpc.Kind kind, params string[] picks)
        {
            VargraveNpc npc = Npc(kind);
            Assert.IsTrue(npc.IsInteractable, kind + " is part of the story now");
            DialogueController dc = DialogueController.Instance;
            yield return Walk(kind.ToString(), npc, () => dc.IsInDialogue);
            if (!dc.IsInDialogue)
            {
                Stuck(kind.ToString(), npc.transform);
                npc.Interact(Hero());
                yield return Frames(5);
            }
            Assert.IsTrue(dc.IsInDialogue, kind + " speaks");
            foreach (string pick in picks)
            {
                yield return Pick(pick);
            }
            yield return Frames(5);
            if (dc.IsInDialogue) dc.EndDialogue();
            CloseModals();
            yield return Frames(10);
            Note("Talked to " + kind + ". Objective: " + VargraveQuest.CurrentObjective());
        }

        /// <summary>Walks into a fight (a click on the floor in the middle of it) and wins it.</summary>
        private IEnumerator ClickFight(string roomKey)
        {
            DungeonRoomController room = Room(roomKey);
            if (room.IsCleared) yield break;
            if (!InCombat())
            {
                PlayerExplorationMovement mover = Hero().GetComponent<PlayerExplorationMovement>();
                mover.MoveTo(room.transform.position, true);
                float until = Time.realtimeSinceStartup + WalkTimeout;
                while (Time.realtimeSinceStartup < until && !InCombat() && !room.IsCleared)
                {
                    if (!mover.IsMoving) mover.MoveTo(room.transform.position, true);
                    yield return new WaitForSecondsRealtime(0.25f);
                }
                if (!InCombat() && !room.IsCleared)
                {
                    Stuck("fight " + roomKey, room.transform);
                    room.TriggerEncounter();
                }
            }
            yield return WinCurrentFight(roomKey, 30f);
            Assert.IsTrue(room.IsCleared, roomKey + " is won");
        }

        /// <summary>
        /// The click itself: <see cref="PlayerExplorationMovement.WalkToInteract"/>, clicked again (up to three times) when
        /// the hero stops short. A fight that starts on the way is won and the walk goes on.
        /// </summary>
        private IEnumerator Walk(string label, Interactable target, Func<bool> arrived)
        {
            PlayerUnit hero = Hero();
            PlayerExplorationMovement mover = hero.GetComponent<PlayerExplorationMovement>();
            Assert.IsNotNull(mover, "The hero walks by click");
            Vector3 from = hero.transform.position;
            int clicks = 0;
            float until = Time.realtimeSinceStartup + WalkTimeout;
            while (Time.realtimeSinceStartup < until && !arrived() && clicks < 3)
            {
                if (InCombat())
                {
                    yield return WinCurrentFight("on the way to " + label, 30f);
                    continue;
                }
                clicks++;
                bool started = mover.WalkToInteract(target);
                Vector3 last = hero.transform.position;
                float still = Time.realtimeSinceStartup;
                yield return Frames(3);
                while (Time.realtimeSinceStartup < until && !arrived() && !InCombat())
                {
                    if ((hero.transform.position - last).sqrMagnitude > 0.01f) { last = hero.transform.position; still = Time.realtimeSinceStartup; }
                    if (!mover.IsMoving && Time.realtimeSinceStartup - still > 1.5f) break;
                    yield return null;
                }
                if (!started && !arrived()) Note($"  click {clicks} on {label} did not start a walk (hero at {hero.transform.position})");
            }
            Note($"Walk to {label}: {(arrived() ? "reached" : "NOT reached")} after {clicks} click(s), {Flat(from, hero.transform.position):0.0} m walked");
        }

        private IEnumerator WinCurrentFight(string label, float startWait)
        {
            float until = Time.realtimeSinceStartup + startWait;
            while (Time.realtimeSinceStartup < until && !InCombat()) yield return null;
            if (!InCombat())
            {
                Note("Fight " + label + ": did not start");
                yield break;
            }
            var names = new List<string>();
            until = Time.realtimeSinceStartup + 180f;
            while (InCombat() && Time.realtimeSinceStartup < until)
            {
                if (RerollableRoll.IsAwaitingDecision) RerollableRoll.Accept();
                TurnManager tm = TurnManager.Instance;
                if (tm.CurrentState == TurnState.PlayerTurn && tm.CurrentActiveUnit is PlayerUnit)
                {
                    var foes = new List<EnemyUnit>();
                    foreach (CombatUnit u in tm.ActiveUnits)
                    {
                        if (u is EnemyUnit e && e.IsAlive) foes.Add(e);
                    }
                    foreach (EnemyUnit e in foes)
                    {
                        if (!names.Contains(e.UnitName)) names.Add(e.UnitName);
                        e.TakeDamage(999);
                    }
                    yield return new WaitForSecondsRealtime(0.5f);
                }
                yield return null;
            }
            yield return Frames(40);
            CloseModals();
            if (DialogueController.Instance != null && DialogueController.Instance.IsInDialogue) DialogueController.Instance.EndDialogue();
            Note("Fight " + label + " won against " + string.Join(", ", names));
        }

        private IEnumerator Pick(string text)
        {
            DialogueController dc = DialogueController.Instance;
            float until = Time.realtimeSinceStartup + 20f;
            while (Time.realtimeSinceStartup < until)
            {
                if (dc.IsInDialogue)
                {
                    foreach (DialogueOption o in dc.GetVisibleOptions(dc.CurrentNode))
                    {
                        if (!o.OptionText.StartsWith(text, StringComparison.Ordinal) && !o.OptionText.Contains(text)) continue;
                        DialogueNodeSO before = dc.CurrentNode;
                        dc.SelectOption(o);
                        // a skill check rolls the dice first
                        float rollUntil = Time.realtimeSinceStartup + 20f;
                        while (Time.realtimeSinceStartup < rollUntil && dc.IsInDialogue && dc.CurrentNode == before)
                        {
                            if (RerollableRoll.IsAwaitingDecision) RerollableRoll.Accept();
                            else if (DiceUIController.Instance != null && DiceUIController.Instance.IsDisplaying) DiceUIController.Instance.Dismiss();
                            yield return null;
                        }
                        yield return Frames(5);
                        yield break;
                    }
                }
                yield return null;
            }
            string choices = dc.IsInDialogue ? string.Join(" | ", dc.GetVisibleOptions(dc.CurrentNode).ConvertAll(x => x.OptionText)) : "(no conversation)";
            Assert.Fail("Choice '" + text + "' not offered. Choices: " + choices);
        }

        #endregion

        #region Helpers

        private void Note(string line)
        {
            log.AppendLine(line);
        }

        private void Stuck(string label, Transform target)
        {
            PlayerUnit hero = Hero();
            string line = $"{SceneManager.GetActiveScene().name}: {label} not reached by clicking. Hero at {hero.transform.position}, " +
                          $"target {target.name} at {target.position} ({Flat(hero.transform.position, target.position):0.0} m away).";
            stuck.Add(line);
            Note("STUCK " + line);
        }

        private static PlayerUnit Hero() => Party.Leader ?? PlayerHUD.FindHero();

        private static float Flat(Vector3 a, Vector3 b)
        {
            a.y = 0f;
            b.y = 0f;
            return Vector3.Distance(a, b);
        }

        private static IEnumerator Frames(int n)
        {
            for (int i = 0; i < n; i++) yield return null;
        }

        private static bool InCombat() => TurnManager.Instance != null && TurnManager.Instance.IsCombatActive;

        private static bool Loading() => SceneLoader.Instance != null && SceneLoader.Instance.IsLoading;

        private static DoorTeleporter Door(string name)
        {
            GameObject go = GameObject.Find(name);
            Assert.IsNotNull(go, name + " exists in " + SceneManager.GetActiveScene().name);
            DoorTeleporter door = go.GetComponent<DoorTeleporter>() ?? go.GetComponentInChildren<DoorTeleporter>();
            Assert.IsNotNull(door, name + " is a door");
            return door;
        }

        private static VargraveNpc Npc(VargraveNpc.Kind kind)
        {
            foreach (VargraveNpc npc in UnityEngine.Object.FindObjectsByType<VargraveNpc>(FindObjectsSortMode.None))
            {
                if (npc.NpcKind == kind) return npc;
            }
            Assert.Fail("No " + kind + " in " + SceneManager.GetActiveScene().name);
            return null;
        }

        private static DungeonRoomController Room(string key)
        {
            foreach (DungeonRoomController r in UnityEngine.Object.FindObjectsByType<DungeonRoomController>(FindObjectsSortMode.None))
            {
                if (r.roomKey == key) return r;
            }
            Assert.Fail("No fight " + key + " in " + SceneManager.GetActiveScene().name);
            return null;
        }

        private static void CloseModals()
        {
            StoryPanelUI.CloseIfOpen();
            LevelUpUIController levelUp = LevelUpUIController.Instance;
            if (levelUp != null)
            {
                levelUp.DiscardPendingLevelUps();
                for (int i = 0; i < 5 && levelUp.IsModalOpen; i++) levelUp.CloseLevelUpModal();
            }
        }

        private static IEnumerator Load(string scene, string spawn)
        {
            SceneLoader.Instance.LoadScene(scene, spawn);
            yield return Frames(2);
            yield return WaitForLoad();
            CloseModals();
            yield return new WaitForSecondsRealtime(1f);
        }

        private static IEnumerator WaitForLoad()
        {
            float until = Time.realtimeSinceStartup + 60f;
            while (Loading() && Time.realtimeSinceStartup < until) yield return null;
            for (int i = 0; i < 30; i++) yield return null;
        }

        private static IEnumerator StartAdventure(string classAsset)
        {
            LogAssert.ignoreFailingMessages = true;
            SceneManager.LoadScene("Zone_1_VillageAndCellar");
            for (int i = 0; i < 10; i++) yield return null;
            MainMenuController menu = MainMenuController.Instance ?? UnityEngine.Object.FindAnyObjectByType<MainMenuController>(FindObjectsInactive.Include);
#if UNITY_EDITOR
            CharacterClassSO cls = UnityEditor.AssetDatabase.LoadAssetAtPath<CharacterClassSO>($"Assets/Data/{classAsset}.asset");
#else
            CharacterClassSO cls = null;
#endif
            Assert.IsTrue(menu != null && cls != null, "Main menu and the class load.");
            menu.SelectCharacterClass(cls);
            for (int i = 0; i < 5; i++) yield return null;
            yield return WaitForLoad();
            StoryPanelUI.CloseIfOpen();
            yield return null;
        }

        #endregion
    }
}
