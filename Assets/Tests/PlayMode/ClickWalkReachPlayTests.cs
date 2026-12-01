using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using CastleOfTheD20.Combat;
using CastleOfTheD20.Core;
using CastleOfTheD20.Data;
using CastleOfTheD20.Dialogue;
using CastleOfTheD20.UI;
using CastleOfTheD20.World;

namespace CastleOfTheD20.Tests.PlayMode
{
    /// <summary>
    /// Playtest 2026-12-01 (M4): clicking these walked the hero part of the way and stopped, because the spot
    /// beside them was off the NavMesh (the forest gate's pivot sits up in its arch, the knight's crate barricade sits
    /// in the Great Hall's corner, the Witch stands by her desk). One click must now take the hero all the way and use them.
    /// </summary>
    public class ClickWalkReachPlayTests
    {
        private const string SaveKey = TestSaveIsolation.Key;
        private string saveBackup;

        [SetUp]
        public void BackupSave()
        {
            saveBackup = PlayerPrefs.HasKey(SaveKey) ? PlayerPrefs.GetString(SaveKey) : null;
        }

        [TearDown]
        public void RestoreSave()
        {
            Time.timeScale = 1f;
            if (saveBackup != null) PlayerPrefs.SetString(SaveKey, saveBackup);
            else PlayerPrefs.DeleteKey(SaveKey);
            PlayerPrefs.Save();
            PartySpawner.ClearChosenCrew();
        }

        [UnityTest, Timeout(600000)]
        public IEnumerator OneClick_ReachesForestGate_HallCorner_AndWitch()
        {
            LogAssert.ignoreFailingMessages = true;
            SceneManager.LoadScene("Zone_1_VillageAndCellar");
            yield return Frames(10);
            MainMenuController menu = MainMenuController.Instance ?? Object.FindAnyObjectByType<MainMenuController>(FindObjectsInactive.Include);
            Assert.IsNotNull(menu, "main menu");
            // The playtest's party start: three heroes, the companions following the leader
            PartySpawner.Enabled = true;
            menu.OpenClassSelection();
            yield return null;
            HeroRosterSO roster = HeroRosterSO.Instance;
            menu.PickHero(roster.ClassFor(CharacterClassType.Warrior));
            menu.PickHero(roster.ClassFor(CharacterClassType.Mage));
            menu.PickHero(roster.ClassFor(CharacterClassType.Rogue));
            menu.BeginPickedAdventure();
            yield return WaitForLoad();
            StoryPanelUI.CloseIfOpen();
            yield return Wait(1f);

            // Village start -> forest gate: the click ends in the Whispering Woods
            DoorTeleporter gate = FindDoor("Zone_2_ForestPath");
            Assert.IsNotNull(gate, "village forest gate");
            Assert.Greater(Flat(Hero().transform.position, gate.transform.position), 15f, "the hero starts well away from the gate");
            Vector3 gateAt = gate.transform.position;
            LogDirectPath(gate);
            Assert.IsTrue(Mover().WalkToInteract(gate), "click on the gate starts a walk");
            Assert.IsFalse(Mover().WalkingStraight, "the gate walk follows a NavMesh path (a straight walk got stuck on a lantern in the playtest)");
            float until = Time.realtimeSinceStartup + 45f;
            while (Time.realtimeSinceStartup < until && SceneManager.GetActiveScene().name != "Zone_2_ForestPath") yield return null;
            Assert.AreEqual("Zone_2_ForestPath", SceneManager.GetActiveScene().name,
                $"one click on the forest gate walks there and goes through (hero stopped {Flat(Hero().transform.position, gateAt):0.0} m from it)");
            yield return WaitForLoad();

            // Great Hall, north-east corner: the knight's crate barricade (the armoury chest behind it stays out of
            // reach until the crates are broken, on purpose)
            yield return Go("Zone_5_CastleHall");
            yield return WalkAndReach(Named("Knight_Crates"), "Knight_Crates");

            // Grand Archives: the Shadow Witch
            yield return Go("Zone_4_Library");
            // Her room wakes her when the hero walks in; with the fights off, wake her as that does
            Interactable witch = Named("NPC_Malakor");
            Assert.IsNotNull(witch, "the Shadow Witch");
            witch.IsInteractable = true;
            yield return WalkAndReach(witch, "NPC_Malakor");
        }

        private static IEnumerator WalkAndReach(Interactable target, string label)
        {
            Assert.IsNotNull(target, label + " interactable");
            Assert.IsTrue(target.isActiveAndEnabled && target.IsInteractable, label + " can be used");
            PlayerUnit hero = Hero();
            Assert.Greater(target.DistanceTo(hero.transform.position), target.InteractionRadius, label + ": the hero starts out of reach");

            bool used = false;
            System.Action<PlayerUnit> onUse = _ => used = true;
            target.OnInteracted += onUse;
            try
            {
                LogDirectPath(target);
                Assert.IsTrue(Mover().WalkToInteract(target), label + ": click starts a walk");
                Assert.IsFalse(Mover().WalkingStraight, label + ": the walk follows a NavMesh path, not a straight line");
                float until = Time.realtimeSinceStartup + 40f;
                while (Time.realtimeSinceStartup < until && !used && Mover().HasDestination) yield return null;
                yield return Wait(0.3f);
                Assert.IsTrue(used, $"{label}: one click walks up to it and uses it (hero stopped {target.DistanceTo(hero.transform.position):0.0} m away, reach {target.InteractionRadius:0.0} m)");
            }
            finally
            {
                target.OnInteracted -= onUse;
            }
            CloseOverlays();
            yield return Wait(0.5f);
            CloseOverlays();
        }

        /// <summary>Logs whether a plain path to the thing's own spot would have got there (before the 2026-12-01 fix).</summary>
        private static void LogDirectPath(Interactable target)
        {
            Vector3 from = Hero().transform.position, to = target.transform.position;
            var corners = new Vector3[64];
            bool complete = false;
            int count = RuntimeNavMesh.EnsureCovers(from, to, Hero().transform) ? RuntimeNavMesh.FindPath(from, to, corners, out complete) : 0;
            Debug.Log($"[ClickWalkReach] {target.name}: direct path corners {count}, complete {complete}");
        }

        private static void CloseOverlays()
        {
            if (DialogueController.Instance != null && DialogueController.Instance.IsInDialogue) DialogueController.Instance.EndDialogue();
            StoryPanelUI.CloseIfOpen();
            if (GameManager.Instance != null && GameManager.Instance.CurrentMode != GamePlayMode.Exploration)
                GameManager.Instance.SetMode(GamePlayMode.Exploration);
        }

        private static IEnumerator Go(string scene)
        {
            SceneLoader.Instance.LoadScene(scene);
            yield return Frames(2);
            yield return WaitForLoad();
            Assert.AreEqual(scene, SceneManager.GetActiveScene().name);
            StoryPanelUI.CloseIfOpen();
            // Fights would take over the click; this is about walking
            foreach (DungeonRoomController room in Object.FindObjectsByType<DungeonRoomController>(FindObjectsSortMode.None))
            {
                room.gameObject.SetActive(false);
            }
            yield return Wait(1.5f);
            CloseOverlays();
        }

        private static Interactable Named(string name)
        {
            foreach (Interactable i in Object.FindObjectsByType<Interactable>(FindObjectsSortMode.None))
            {
                if (i.name == name) return i;
                if (i.transform.parent != null && i.transform.parent.name == name) return i;
            }
            return null;
        }

        private static PlayerUnit Hero() => Party.Leader;

        private static PlayerExplorationMovement Mover() => Hero().GetComponent<PlayerExplorationMovement>();

        private static DoorTeleporter FindDoor(string targetScene)
        {
            foreach (DoorTeleporter door in Object.FindObjectsByType<DoorTeleporter>(FindObjectsSortMode.None))
                if (door.TargetSceneName == targetScene) return door;
            return null;
        }

        private static float Flat(Vector3 a, Vector3 b) { a.y = 0f; b.y = 0f; return Vector3.Distance(a, b); }

        private static IEnumerator WaitForLoad()
        {
            float until = Time.realtimeSinceStartup + 30f;
            while (SceneLoader.Instance != null && SceneLoader.Instance.IsLoading && Time.realtimeSinceStartup < until) yield return null;
            yield return Frames(10);
        }

        private static IEnumerator Wait(float seconds)
        {
            float until = Time.realtimeSinceStartup + seconds;
            while (Time.realtimeSinceStartup < until) yield return null;
        }

        private static IEnumerator Frames(int count)
        {
            for (int i = 0; i < count; i++) yield return null;
        }
    }
}
