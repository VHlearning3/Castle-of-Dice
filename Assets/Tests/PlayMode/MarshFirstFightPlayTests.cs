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
    /// Blackfen Marsh's first fight, reached the way a player does (Vili 2026-11-29: coming from the Whispering Woods'
    /// west gate, the pumpkin field's fight showed no grid and the game did not go on). The marsh scene has no combat
    /// grid of its own and the Forest's is gone with the Forest, so the room has to make one. The hero walks from the
    /// arrival into the field: the grid must be there with tiles, the hero and the foes on them, and the hero's turn
    /// must come.
    /// </summary>
    public class MarshFirstFightPlayTests
    {
        private const string SaveKey = TestSaveIsolation.Key;
        private string saveBackup;

        [SetUp]
        public void Backup()
        {
            saveBackup = PlayerPrefs.HasKey(SaveKey) ? PlayerPrefs.GetString(SaveKey) : null;
        }

        [TearDown]
        public void Restore()
        {
            Time.timeScale = 1f;
            if (saveBackup != null) PlayerPrefs.SetString(SaveKey, saveBackup);
            else PlayerPrefs.DeleteKey(SaveKey);
            PlayerPrefs.Save();
        }

        [UnityTest, Timeout(400000)]
        public IEnumerator FromTheForestGate_PumpkinFieldFightHasAGridAndGoesOn()
        {
            LogAssert.ignoreFailingMessages = true;
            SceneManager.LoadScene("Zone_1_VillageAndCellar");
            for (int i = 0; i < 10; i++) yield return null;
            MainMenuController menu = MainMenuController.Instance ?? Object.FindAnyObjectByType<MainMenuController>(FindObjectsInactive.Include);
#if UNITY_EDITOR
            CharacterClassSO cls = UnityEditor.AssetDatabase.LoadAssetAtPath<CharacterClassSO>("Assets/Data/Character_Warrior_SirRoland.asset");
#else
            CharacterClassSO cls = null;
#endif
            Assert.IsTrue(menu != null && cls != null, "Main menu and the class load.");
            menu.SelectCharacterClass(cls);
            yield return WaitForLoad();
            StoryPanelUI.CloseIfOpen();

            // the Forest, then through its west gate into the marsh (the gate is built at runtime)
            SceneLoader.Instance.LoadScene(VargraveZones.ForestScene, VargraveZones.SpawnForestFromMarsh);
            yield return WaitForLoad();
            StoryPanelUI.CloseIfOpen();
            Assert.IsNotNull(GridManager.Instance, "The Forest has its combat grid.");
            GameObject gate = GameObject.Find(VargraveRuntime.MarshGateName);
            Assert.IsNotNull(gate, "The Forest has its marsh gate.");
            DoorTeleporter door = gate.GetComponentInChildren<DoorTeleporter>();
            yield return new WaitForSecondsRealtime(1.2f); // doors ignore the first moments after a load
            door.PerformTeleport(Hero().gameObject);
            yield return null;
            yield return WaitForLoad();
            StoryPanelUI.CloseIfOpen();
            Assert.AreEqual(VargraveZones.SwampScene, SceneManager.GetActiveScene().name, "The gate opens the marsh.");

            DungeonRoomController room = null;
            foreach (DungeonRoomController r in Object.FindObjectsByType<DungeonRoomController>(FindObjectsSortMode.None))
            {
                if (r.roomKey == Economy.VargraveQuest.MarshRoomKey) room = r;
            }
            Assert.IsNotNull(room, "The pumpkin field's fight is in the marsh.");
            Assert.AreEqual(RoomState.Unexplored, room.CurrentState, "A new game has not fought it yet.");

            // walk from the arrival into the field, as a click would
            PlayerUnit hero = Hero();
            PlayerExplorationMovement move = hero.GetComponent<PlayerExplorationMovement>();
            yield return new WaitForSecondsRealtime(1f);
            Assert.IsTrue(move.MoveTo(room.transform.position), "A path leads from the arrival into the pumpkin field.");
            float until = Time.realtimeSinceStartup + 25f;
            while (Time.realtimeSinceStartup < until && !InCombat()) yield return null;
            Assert.IsTrue(InCombat(), "Walking into the pumpkin field starts its fight.");

            GridManager grid = GridManager.Instance;
            Assert.IsTrue(grid != null, "The fight has a combat grid.");
            Assert.AreEqual(VargraveZones.SwampScene, grid.gameObject.scene.name, "The grid lives in the marsh and unloads with it.");
            Assert.Greater(grid.Tiles.Count, 0, "The grid has tiles.");
            int walkable = 0, shown = 0;
            foreach (GridTile tile in grid.Tiles.Values)
            {
                if (tile.IsWalkable) walkable++;
                Renderer rend = tile.GetComponentInChildren<Renderer>();
                if (rend != null && rend.enabled && rend.gameObject.activeInHierarchy) shown++;
            }
            Debug.Log($"[MarshFirstFight] grid {grid.Width}x{grid.Height}, {walkable} walkable, {shown} shown, at {grid.transform.position}");
            Assert.Greater(walkable, grid.Tiles.Count / 2, "Most of the field's tiles can be walked on.");
            Assert.Greater(shown, 0, "The grid is drawn.");

            Assert.IsNotNull(hero.CurrentTile, "The hero stands on a tile.");
            Assert.Less(Mathf.Abs(hero.transform.position.y - hero.CurrentTile.transform.position.y), 0.6f, "The hero stands on the grid's floor.");
            var foes = new List<EnemyUnit>();
            foreach (EnemyUnit e in room.GetComponentsInChildren<EnemyUnit>(true))
            {
                if (e.gameObject.activeInHierarchy && e.IsAlive) foes.Add(e);
            }
            Assert.Greater(foes.Count, 0, "Foes join the fight.");
            foreach (EnemyUnit e in foes) Assert.IsNotNull(e.CurrentTile, e.name + " stands on a tile.");

            // the fight goes on: the hero's turn comes
            until = Time.realtimeSinceStartup + 60f;
            while (Time.realtimeSinceStartup < until
                && !(TurnManager.Instance.CurrentState == TurnState.PlayerTurn && TurnManager.Instance.CurrentActiveUnit is PlayerUnit))
            {
                if (RerollableRoll.IsAwaitingDecision) RerollableRoll.Accept();
                yield return null;
            }
            Assert.AreEqual(TurnState.PlayerTurn, TurnManager.Instance.CurrentState, "The hero's turn comes.");

            foreach (EnemyUnit e in foes) e.TakeDamage(999);
            // 2026-12-03: the field owes a wave (2 Gourdlings out of the fog); with the field empty it comes at once
            int late = 0;
            until = Time.realtimeSinceStartup + 60f;
            while (InCombat() && Time.realtimeSinceStartup < until)
            {
                if (RerollableRoll.IsAwaitingDecision) RerollableRoll.Accept();
                TurnManager tm = TurnManager.Instance;
                if (tm.CurrentState == TurnState.PlayerTurn && tm.CurrentActiveUnit is PlayerUnit)
                {
                    var wave = new List<EnemyUnit>();
                    foreach (CombatUnit u in tm.ActiveUnits) if (u is EnemyUnit e && e.IsAlive) wave.Add(e);
                    late += wave.Count;
                    foreach (EnemyUnit e in wave) e.TakeDamage(999);
                }
                yield return null;
            }
            Assert.AreEqual(EncounterWaves.MarshWaveSize, late, "The wave of Gourdlings came before the field could be won.");
            for (int i = 0; i < 40; i++) yield return null;
            StoryPanelUI.CloseIfOpen();
            Assert.IsTrue(room.IsCleared, "The pumpkin field is won.");
        }

        private static bool InCombat() => TurnManager.Instance != null && TurnManager.Instance.IsCombatActive;

        private static PlayerUnit Hero() => PlayerHUD.FindHero() ?? Party.Leader;

        private static IEnumerator WaitForLoad()
        {
            float until = Time.realtimeSinceStartup + 40f;
            while (SceneLoader.Instance != null && SceneLoader.Instance.IsLoading && Time.realtimeSinceStartup < until) yield return null;
            for (int i = 0; i < 30; i++) yield return null;
        }
    }
}
