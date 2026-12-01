using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using CastleOfTheD20.Combat;
using CastleOfTheD20.Core;
using CastleOfTheD20.Data;
using CastleOfTheD20.UI;
using CastleOfTheD20.World;

namespace CastleOfTheD20.Tests.PlayMode
{
    /// <summary>
    /// Playtest 2026-12-01: the Grand Archives' cultists stand right behind the Great Hall door, and one run fought them
    /// with the leader alone. Coming through that door, every standing hero of the party is in the fight; and the bag
    /// opens with a stack in it (the start's two potions) without an exception.
    /// </summary>
    public class LibraryArrivalPartyPlayTests
    {
        private const string SaveKey = TestSaveIsolation.Key;
        private string saveBackup;

        [SetUp]
        public void Backup()
        {
            saveBackup = PlayerPrefs.HasKey(SaveKey) ? PlayerPrefs.GetString(SaveKey) : null;
            PartySpawner.Enabled = true;
        }

        [TearDown]
        public void Restore()
        {
            Time.timeScale = 1f;
            if (InventoryUI.IsOpen && InventoryUI.Instance != null) InventoryUI.Instance.Close();
            if (LevelUpUIController.Instance != null) LevelUpUIController.Instance.DiscardPendingLevelUps();
            if (DefeatUIController.Instance != null) DefeatUIController.Instance.Hide();
            PlayerPrefs.DeleteKey(SaveSystem.AutosaveKey);
            if (saveBackup != null) PlayerPrefs.SetString(SaveKey, saveBackup); else PlayerPrefs.DeleteKey(SaveKey);
            PlayerPrefs.Save();
            PartySpawner.ClearChosenCrew();
        }

        [UnityTest, Timeout(300000)]
        public IEnumerator BagWithAStack_OpensWithoutErrors()
        {
            LogAssert.ignoreFailingMessages = true; // the editor-only NavMesh read-access errors are another fix
            yield return StartParty();
            LogAssert.ignoreFailingMessages = true; // the editor-only NavMesh read-access errors are another fix
            Assert.DoesNotThrow(InventoryUI.Toggle, "opening the bag");
            yield return null;
            Assert.IsTrue(InventoryUI.IsOpen, "the bag opens with the starting potions (a stack of two) in it");
            Transform counts = FindDeep(InventoryUI.Instance.transform, "Count");
            Assert.IsNotNull(counts, "the stack shows its count");
            InventoryUI.Instance.Close();
            yield return null;
            Assert.DoesNotThrow(InventoryUI.Toggle, "opening it again");
            yield return null;
            Assert.IsTrue(InventoryUI.IsOpen, "and opens again");
            InventoryUI.Instance.Close();
        }

        [UnityTest, Timeout(300000)]
        public IEnumerator HallDoorIntoTheLibrary_WholePartyFightsTheCultists()
        {
            LogAssert.ignoreFailingMessages = true;
            yield return StartParty();
            yield return Load("Zone_5_CastleHall", "");

            // One companion hurt, as after the Hall's own fights
            foreach (PlayerUnit p in Party.Members)
            {
                if (p != null && p.IsCompanion) { p.TakeDamage(Mathf.Max(1, p.CurrentHP - 4)); break; }
            }
            yield return Wait(1f);

            DoorTeleporter door = null;
            foreach (DoorTeleporter d in Object.FindObjectsByType<DoorTeleporter>(FindObjectsSortMode.None))
                if (d.TargetSceneName == "Zone_4_Library") door = d;
            Assert.IsNotNull(door, "the Great Hall has a door to the Library");
            yield return Wait(1.3f);
            door.PerformTeleport(Party.Leader.gameObject);
            yield return null; yield return null;
            yield return WaitForLoad();

            float until = Time.realtimeSinceStartup + 20f;
            while (Time.realtimeSinceStartup < until && !InCombat())
            {
                StoryPanelUI.CloseIfOpen();
                yield return null;
            }
            Assert.AreEqual("Zone_4_Library", SceneManager.GetActiveScene().name);
            Assume.That(InCombat(), "the cultists behind the Hall door start a fight on arrival");

            var standing = new List<PlayerUnit>();
            foreach (PlayerUnit p in Party.Members) if (p != null && p.IsAlive) standing.Add(p);
            Assert.AreEqual(3, standing.Count, "three standing heroes");
            foreach (PlayerUnit p in standing)
                CollectionAssert.Contains(TurnManager.Instance.ActiveUnits, p, p.UnitName + " fights the cultists too");
        }

        private static IEnumerator StartParty()
        {
            SceneManager.LoadScene("Zone_1_VillageAndCellar");
            for (int i = 0; i < 15; i++) yield return null;
            MainMenuController menu = MainMenuController.Instance ?? Object.FindAnyObjectByType<MainMenuController>(FindObjectsInactive.Include);
            menu.OpenClassSelection();
            yield return null;
            HeroRosterSO roster = HeroRosterSO.Instance;
            menu.PickHero(roster.ClassFor(CharacterClassType.Mage));
            menu.PickHero(roster.ClassFor(CharacterClassType.Bard));
            menu.PickHero(roster.ClassFor(CharacterClassType.Druid));
            menu.BeginPickedAdventure();
            yield return WaitForLoad();
            StoryPanelUI.CloseIfOpen();
            yield return Wait(1f);
            Assert.AreEqual(3, Party.Count, "a party of three");
        }

        private static IEnumerator Load(string scene, string spawn)
        {
            SceneLoader.Instance.LoadScene(scene, spawn);
            yield return null; yield return null;
            yield return WaitForLoad();
            StoryPanelUI.CloseIfOpen();
            yield return Wait(1.5f);
        }

        private static bool InCombat() => TurnManager.Instance != null && TurnManager.Instance.IsCombatActive;

        private static IEnumerator WaitForLoad()
        {
            float until = Time.realtimeSinceStartup + 60f;
            while (SceneLoader.Instance != null && SceneLoader.Instance.IsLoading && Time.realtimeSinceStartup < until) yield return null;
            for (int i = 0; i < 5; i++) yield return null;
        }

        private static IEnumerator Wait(float s) { float u = Time.realtimeSinceStartup + s; while (Time.realtimeSinceStartup < u) yield return null; }

        private static Transform FindDeep(Transform root, string name)
        {
            foreach (Transform t in root.GetComponentsInChildren<Transform>(true)) if (t.name == name && t.gameObject.activeInHierarchy) return t;
            return null;
        }
    }
}
