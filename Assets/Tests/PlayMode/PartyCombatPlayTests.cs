using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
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
    /// Party phase 4 (Vili, 2026-11-29): in the Whispering Woods all three heroes fight the zombie on the grid, the
    /// bar, camera and orb follow whoever's turn it is, a fallen companion lies downed until Help gets them up, a
    /// won fight gets the downed up, and only the whole party falling loses the fight. With PARTY_SHOTS_DIR set,
    /// saves screenshots.
    /// </summary>
    public class PartyCombatPlayTests
    {
        private const string SaveKey = "CastleOfDice_SaveData";
        private string saveBackup;
        private string shots;

        [SetUp]
        public void Backup()
        {
            saveBackup = PlayerPrefs.HasKey(SaveKey) ? PlayerPrefs.GetString(SaveKey) : null;
            shots = Environment.GetEnvironmentVariable("PARTY_SHOTS_DIR");
            if (!string.IsNullOrEmpty(shots)) Directory.CreateDirectory(shots);
            PartySpawner.Enabled = true;
        }

        [TearDown]
        public void Restore()
        {
            if (saveBackup != null) PlayerPrefs.SetString(SaveKey, saveBackup);
            else PlayerPrefs.DeleteKey(SaveKey);
            PlayerPrefs.Save();
        }

        [UnityTest, Timeout(900000)]
        public IEnumerator TheWholeParty_Fights_GoesDown_GetsUp_AndOnlyLosesTogether()
        {
            LogAssert.ignoreFailingMessages = true;
            SceneManager.LoadScene("Zone_1_VillageAndCellar");
            for (int i = 0; i < 10; i++) yield return null;
            MainMenuController menu = MainMenuController.Instance ?? UnityEngine.Object.FindAnyObjectByType<MainMenuController>(FindObjectsInactive.Include);
#if UNITY_EDITOR
            CharacterClassSO warrior = UnityEditor.AssetDatabase.LoadAssetAtPath<CharacterClassSO>("Assets/Data/Character_Warrior_SirRoland.asset");
#else
            CharacterClassSO warrior = null;
#endif
            menu.SelectCharacterClass(warrior);
            yield return WaitForLoad();
            StoryPanelUI.CloseIfOpen();
            SceneLoader.Instance.LoadScene("Zone_2_ForestPath", "Spawn_From_Village");
            yield return WaitForLoad();
            StoryPanelUI.CloseIfOpen();
            yield return new WaitForSecondsRealtime(2f);

            PlayerUnit leader = Party.Leader;
            DungeonRoomController zombieRoom = FindRoom("Zombie");
            Assert.IsNotNull(zombieRoom, "the Forest's zombie fight");

            // 1. Into the fight: everyone on the grid
            Teleport(leader, zombieRoom.transform.position + new Vector3(0f, 0.5f, 0f));
            yield return new WaitForSecondsRealtime(1.5f);
            TurnManager tm = TurnManager.Instance;
            if (tm == null || !tm.IsCombatActive)
            {
                zombieRoom.BeginEncounter(leader);
                tm = TurnManager.Instance;
            }
            yield return new WaitForSecondsRealtime(1f);
            StoryPanelUI.CloseIfOpen();
            Assert.IsNotNull(tm);
            Assert.IsTrue(tm.IsCombatActive, "the zombie fight starts");

            List<PlayerUnit> heroes = HeroesIn(tm);
            Assert.AreEqual(3, heroes.Count, "Roland, Elisa and Sylvaine all fight");
            foreach (PlayerUnit hero in heroes)
            {
                Assert.IsTrue(hero.gameObject.activeInHierarchy, hero.UnitName + " stands on the grid");
                GridTile tile = GridManager.Instance.GetTileAt(hero.GridPosition);
                Assert.IsNotNull(tile, hero.UnitName + " has a tile");
                Assert.AreSame(hero, tile.OccupyingUnit, hero.UnitName + " holds their tile");
            }
            PartyFrameUI frame = PlayerHUD.Instance.transform.Find(PartyFrameUI.RootName)?.GetComponent<PartyFrameUI>();
            Assert.IsNotNull(frame);
            frame.Refresh();
            Assert.IsTrue(frame.IsShown, "in a fight the party's portraits stay on the left, under the turn order (Vili 2026-11-30)");
            yield return Shot("fight_start");

            // 2. Each hero's turn hands the bar and the camera to that hero
            CameraFollow cam = UnityEngine.Object.FindAnyObjectByType<CameraFollow>();
            var turnsSeen = new HashSet<PlayerUnit>();
            for (int turn = 0; turn < 6 && turnsSeen.Count < 3; turn++)
            {
                yield return WaitForHeroTurn(tm);
                if (!tm.IsCombatActive) break;
                PlayerUnit acting = tm.CurrentActiveUnit as PlayerUnit;
                Assert.IsNotNull(acting);
                yield return null;
                Assert.AreSame(acting, CombatUIController.Instance.ActivePlayer, "the bar acts for " + acting.UnitName);
                Assert.AreSame(acting, Party.Acting);
                Assert.AreSame(acting.transform, cam.Target, "the camera follows " + acting.UnitName);
                if (turnsSeen.Add(acting)) yield return Shot("turn_" + CharacterSheetUI.ShortName(acting.UnitName));
                tm.EndPlayerTurn();
            }
            Assert.AreEqual(3, turnsSeen.Count, "all three heroes get turns");

            // 3. A companion falls: downed, still on the grid, the fight goes on
            PlayerUnit fallen = heroes.Find(h => h.IsCompanion && h.IsAlive);
            Assert.IsNotNull(fallen);
            fallen.Die();
            yield return null;
            Assert.IsTrue(fallen.IsDowned, fallen.UnitName + " is downed");
            Assert.IsTrue(fallen.gameObject.activeInHierarchy, "and still lies on the battlefield");
            Assert.IsTrue(tm.IsCombatActive, "one hero down does not lose the fight");
            yield return Shot("companion_downed");

            // 4. Help gets them up
            yield return WaitForHeroTurn(tm);
            PlayerUnit helper = tm.CurrentActiveUnit as PlayerUnit;
            Assert.IsNotNull(helper);
            GridTile beside = FreeTileNextTo(fallen.GridPosition);
            Assert.IsNotNull(beside, "room to stand beside the fallen hero");
            helper.MoveToTile(beside);
            helper.HasActedThisTurn = false;
            Assert.IsTrue(helper.CanHelp, helper.UnitName + " can Help");
            CombatUIController.Instance.OnRowActionClicked(CombatUIController.RowAction.Help);
            Assert.IsTrue(fallen.IsAlive, fallen.UnitName + " is back up");
            Assert.AreEqual(PlayerUnit.HelpUpHP, fallen.CurrentHP);
            Assert.IsTrue(helper.HasActedThisTurn, "Help spends the action");
            yield return Shot("helped_up");

            // 5. Downed again, then the enemies fall: BG3 (2026-11-30) the downed stay down, stable, until helped
            fallen.Die();
            Assert.IsTrue(fallen.IsDowned);
            foreach (CombatUnit unit in new List<CombatUnit>(tm.ActiveUnits))
            {
                if (unit is EnemyUnit enemy && enemy.IsAlive) enemy.Die();
            }
            yield return new WaitForSecondsRealtime(3f);
            Assert.IsFalse(tm.IsCombatActive, "the fight is won");
            Assert.IsTrue(fallen.IsDowned && fallen.IsStable, "a won fight leaves the downed lying, stable");
            StoryPanelUI.CloseIfOpen();
            if (GameManager.Instance.CurrentMode != GamePlayMode.Exploration) GameManager.Instance.SetMode(GamePlayMode.Exploration);
            yield return new WaitForSecondsRealtime(1.5f);
            Assert.IsTrue(fallen.IsDowned, "exploring does not get them up either");
            DownedHelpInteractable help = fallen.GetComponentInChildren<DownedHelpInteractable>();
            Assert.IsNotNull(help, "a downed ally can be clicked to help them up");
            help.Interact(leader);
            Assert.IsTrue(fallen.IsAlive && !fallen.IsDowned, "Help gets them up");
            Assert.AreEqual(PlayerUnit.HelpUpHP, fallen.CurrentHP);
            Assert.AreSame(leader.transform, cam.Target, "after the fight the camera is back on the leader");

            // 6. Only the whole party falling loses: the ambush, everyone down
            DungeonRoomController ambush = FindRoom("Ambush");
            Assert.IsNotNull(ambush, "the Forest's ambush");
            Teleport(leader, ambush.transform.position + new Vector3(0f, 0.5f, 0f));
            yield return new WaitForSecondsRealtime(1.5f);
            if (!tm.IsCombatActive) ambush.BeginEncounter(leader);
            yield return new WaitForSecondsRealtime(1f);
            StoryPanelUI.CloseIfOpen();
            Assert.IsTrue(tm.IsCombatActive, "the ambush starts");
            heroes = HeroesIn(tm);
            Assert.AreEqual(3, heroes.Count);
            for (int i = 0; i < heroes.Count; i++)
            {
                if (heroes[i] == leader) continue;
                heroes[i].Die();
                Assert.IsTrue(tm.IsCombatActive, "the fight goes on while a hero stands");
            }
            leader.Die();
            yield return null;
            Assert.IsFalse(tm.IsCombatActive, "the last hero falling loses the fight");
            Assert.AreEqual(TurnState.Defeat, tm.CurrentState);

            Party.ReviveAll();
            foreach (PlayerUnit hero in heroes)
            {
                Assert.IsTrue(hero.IsAlive, hero.UnitName + " gets up for another try");
                Assert.IsFalse(hero.IsDowned);
                Assert.AreEqual(hero.MaxHP, hero.CurrentHP);
            }
            DefeatUIController.Instance?.Hide();
        }

        private static List<PlayerUnit> HeroesIn(TurnManager tm)
        {
            var heroes = new List<PlayerUnit>();
            foreach (CombatUnit unit in tm.ActiveUnits) if (unit is PlayerUnit hero && hero != null) heroes.Add(hero);
            return heroes;
        }

        private static DungeonRoomController FindRoom(string nameContains)
        {
            foreach (DungeonRoomController room in UnityEngine.Object.FindObjectsByType<DungeonRoomController>(FindObjectsSortMode.None))
            {
                if (room.name.IndexOf(nameContains, StringComparison.OrdinalIgnoreCase) >= 0) return room;
            }
            return null;
        }

        private static GridTile FreeTileNextTo(Vector2Int pos)
        {
            foreach (GridTile tile in GridManager.Instance.GetTilesInRadius(pos, 1))
            {
                if (tile != null && tile.IsWalkable && !tile.IsOccupied && tile.GridPosition != pos) return tile;
            }
            return null;
        }

        private static IEnumerator WaitForHeroTurn(TurnManager tm)
        {
            float until = Time.realtimeSinceStartup + 30f;
            while (Time.realtimeSinceStartup < until && tm.IsCombatActive
                && !(tm.CurrentState == TurnState.PlayerTurn && tm.CurrentActiveUnit is PlayerUnit p && p.IsAlive))
            {
                StoryPanelUI.CloseIfOpen();
                yield return null;
            }
            yield return null;
        }

        private static void Teleport(PlayerUnit hero, Vector3 pos)
        {
            PlayerExplorationMovement move = hero.GetComponent<PlayerExplorationMovement>();
            if (move != null) move.TeleportTo(pos, hero.transform.rotation);
            else hero.transform.position = pos;
        }

        private static IEnumerator WaitForLoad()
        {
            float until = Time.realtimeSinceStartup + 40f;
            while (SceneLoader.Instance != null && SceneLoader.Instance.IsLoading && Time.realtimeSinceStartup < until) yield return null;
            for (int i = 0; i < 30; i++) yield return null;
        }

        private IEnumerator Shot(string name)
        {
            if (string.IsNullOrEmpty(shots)) yield break;
            yield return new WaitForSecondsRealtime(0.8f);
            Camera cam = Camera.main;
            if (cam == null) yield break;
            var rt = new RenderTexture(1600, 900, 24);
            cam.targetTexture = rt;
            var switched = new List<Canvas>();
            foreach (Canvas canvas in UnityEngine.Object.FindObjectsByType<Canvas>(FindObjectsSortMode.None))
            {
                if (!canvas.isRootCanvas || canvas.renderMode != RenderMode.ScreenSpaceOverlay) continue;
                canvas.renderMode = RenderMode.ScreenSpaceCamera;
                canvas.worldCamera = cam;
                canvas.planeDistance = 1f + (1000 - Mathf.Clamp(canvas.sortingOrder, 0, 999)) * 0.001f;
                switched.Add(canvas);
            }
            yield return null;
            Canvas.ForceUpdateCanvases();
            cam.Render();
            foreach (Canvas canvas in switched) if (canvas != null) canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            RenderTexture.active = rt;
            var tex = new Texture2D(1600, 900, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, 1600, 900), 0, 0);
            File.WriteAllBytes(Path.Combine(shots, name + ".png"), tex.EncodeToPNG());
            cam.targetTexture = null;
            RenderTexture.active = null;
            UnityEngine.Object.Destroy(rt);
            UnityEngine.Object.Destroy(tex);
        }
    }
}
