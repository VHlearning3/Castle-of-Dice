using System;
using System.Collections;
using System.IO;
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
    /// Throne Room rebuilt as a gothic hall (2026-10-11): the hero arrives at the Great Hall door, click-to-move
    /// reaches both aisles, the dais top in front of the throne and the corners behind it, the Gargoyle King's
    /// talk and fight start in the nave, and his 20x20 grid stays inside the narrower walls with a way to him.
    /// With THRONE_SHOTS_DIR set, saves follow-camera screenshots.
    /// </summary>
    public class ThroneRoomRebuildPlayTests
    {
        private static readonly string[] SavedKeys = { "CastleOfDice_SaveData", "CastleOfDice_MusicVolume", "CastleOfDice_SfxVolume" };
        private readonly string[] backup = new string[3];
        private readonly bool[] had = new bool[3];

        [SetUp]
        public void BackupSave()
        {
            for (int i = 0; i < SavedKeys.Length; i++)
            {
                had[i] = PlayerPrefs.HasKey(SavedKeys[i]);
                if (!had[i]) continue;
                backup[i] = i == 0 ? PlayerPrefs.GetString(SavedKeys[i]) : PlayerPrefs.GetFloat(SavedKeys[i]).ToString("R", System.Globalization.CultureInfo.InvariantCulture);
            }
        }

        [TearDown]
        public void RestoreSave()
        {
            Time.timeScale = 1f;
            for (int i = 0; i < SavedKeys.Length; i++)
            {
                if (!had[i]) PlayerPrefs.DeleteKey(SavedKeys[i]);
                else if (i == 0) PlayerPrefs.SetString(SavedKeys[i], backup[i]);
                else PlayerPrefs.SetFloat(SavedKeys[i], float.Parse(backup[i], System.Globalization.CultureInfo.InvariantCulture));
            }
            PlayerPrefs.Save();
        }

        [UnityTest, Timeout(300000)]
        public IEnumerator Hero_WalksTheHallAndMeetsTheGargoyleKing()
        {
            LogAssert.ignoreFailingMessages = true;
            string shots = Environment.GetEnvironmentVariable("THRONE_SHOTS_DIR");
            bool takeShots = !string.IsNullOrEmpty(shots);
            if (takeShots) Directory.CreateDirectory(shots);

            SceneManager.LoadScene("Zone_1_VillageAndCellar");
            yield return Frames(10);
            MainMenuController menu = MainMenuController.Instance ?? UnityEngine.Object.FindAnyObjectByType<MainMenuController>(FindObjectsInactive.Include);
            Assert.IsNotNull(menu, "main menu");
#if UNITY_EDITOR
            CharacterClassSO cls = UnityEditor.AssetDatabase.LoadAssetAtPath<CharacterClassSO>("Assets/Data/Character_Warrior_SirRoland.asset");
#else
            CharacterClassSO cls = null;
#endif
            menu.SelectCharacterClass(cls);
            yield return WaitForLoad();
            StoryPanelUI.CloseIfOpen();

            SceneLoader.Instance.LoadScene("Zone_7_ThroneRoom", "Spawn_From_Hall");
            yield return Frames(2);
            yield return WaitForLoad();
            Assert.AreEqual("Zone_7_ThroneRoom", SceneManager.GetActiveScene().name);
            StoryPanelUI.CloseIfOpen();

            // The new hall is in, the old cube walls and pillars are out
            Assert.IsNotNull(GameObject.Find("ThroneRoom_Rebuild"), "rebuilt hall");
            Assert.IsNull(GameObject.Find("ThroneRoom_Wall_West"), "the old cube walls are switched off");
            Assert.IsNull(GameObject.Find("Pillar_Rows"), "the old pillar rows are switched off");
            Assert.IsNotNull(GameObject.Find("Throne_Gothic"), "the Blender throne stands on the dais");

            // The door back to the Great Hall works and its sign hangs on the wall above it, inside the hall
            DoorTeleporter hallDoor = FindDoor("Zone_5_CastleHall");
            Assert.IsNotNull(hallDoor, "the door still leads back into the Great Hall");
            ZoneExitSign sign = hallDoor.transform.parent.GetComponentInChildren<ZoneExitSign>();
            Assert.IsNotNull(sign, "exit sign");
            Assert.That(sign.transform.position.y, Is.InRange(8f, 15.5f), "sign height");
            Assert.Greater(sign.transform.position.z, -49.1f, "the sign hangs on the hall side of the wall");

            PlayerUnit hero = Hero();
            Assert.Less(hero.transform.position.z, -38f, "the hero arrives at the Great Hall door");
            if (takeShots) yield return Shot(Path.Combine(shots, "throne_arrival.png"));

            // Click-to-move: both aisles behind the columns (before the encounter line at z -3)
            yield return WalkTo(new Vector3(-32f, 0f, -20f), 30f);
            Assert.Less(Flat(hero.transform.position - new Vector3(-32f, 0f, -20f)), 1.5f, "the hero walks into the west aisle");
            if (takeShots) yield return Shot(Path.Combine(shots, "throne_west_aisle.png"));
            yield return WalkTo(new Vector3(32f, 0f, -12f), 40f);
            Assert.Less(Flat(hero.transform.position - new Vector3(32f, 0f, -12f)), 1.5f, "the hero walks over to the east aisle");
            if (takeShots) yield return Shot(Path.Combine(shots, "throne_east_aisle.png"));
            Assert.IsFalse(TurnManager.Instance != null && TurnManager.Instance.IsCombatActive, "no fight yet in the south half");

            // The nav mesh leads up the dais steps to the throne and round behind it, and along the north aisles
            foreach (Vector3 goal in new[] { new Vector3(0f, 1.2f, 33.2f), new Vector3(0f, 0f, 42.5f), new Vector3(-32f, 0f, 40f), new Vector3(32f, 0f, 40f), new Vector3(-20f, 0f, 30f) })
            {
                Vector3 from = hero.transform.position;
                Assert.IsTrue(RuntimeNavMesh.EnsureCovers(from, goal, hero.transform), "nav mesh around " + goal);
                var corners = new Vector3[64];
                int count = RuntimeNavMesh.FindPath(from, goal, corners);
                Assert.Greater(count, 0, "a walking path to " + goal);
                Assert.Less(Flat(corners[count - 1] - goal), 1f, "the path reaches " + goal);
                Assert.Less(Mathf.Abs(corners[count - 1].y - goal.y), 0.5f, "at the right height for " + goal);
            }

            // Walking on into the nave sets off the King's talk, then the fight
            DungeonRoomController room = null;
            foreach (DungeonRoomController r in UnityEngine.Object.FindObjectsByType<DungeonRoomController>(FindObjectsSortMode.None))
            {
                if (r.bossIdentifier == "GargoyleKing") room = r;
            }
            Assert.IsNotNull(room);
            yield return WalkTo(new Vector3(0f, 0f, -8f), 30f);
            PlayerExplorationMovement move = hero.GetComponent<PlayerExplorationMovement>();
            move.MoveTo(new Vector3(0f, hero.transform.position.y, 8f), false);
            float until = Time.realtimeSinceStartup + 20f;
            while (!room.IsAwaitingBossDialogue && !(TurnManager.Instance != null && TurnManager.Instance.IsCombatActive) && Time.realtimeSinceStartup < until) yield return null;
            Assert.IsTrue(room.IsAwaitingBossDialogue || (TurnManager.Instance != null && TurnManager.Instance.IsCombatActive), "the Gargoyle King speaks up");
            if (takeShots) yield return Shot(Path.Combine(shots, "throne_king_talk.png"));

            if (DialogueController.Instance != null && DialogueController.Instance.IsInDialogue) DialogueController.Instance.EndDialogue();
            yield return Frames(10);
            Assert.IsTrue(TurnManager.Instance != null && TurnManager.Instance.IsCombatActive, "the fight starts");

            GridManager grid = GridManager.Instance;
            Assert.IsNotNull(grid);
            float minX = float.MaxValue, maxX = float.MinValue;
            int walkable = 0;
            foreach (GridTile tile in grid.Tiles.Values)
            {
                Vector3 p = tile.transform.position;
                minX = Mathf.Min(minX, p.x);
                maxX = Mathf.Max(maxX, p.x);
                if (tile.IsWalkable) walkable++;
            }
            Assert.AreEqual(400, grid.Tiles.Count, "the King's grid is still 20x20");
            Assert.GreaterOrEqual(minX, -35.2f, "the grid stays inside the west wall");
            Assert.LessOrEqual(maxX, 35.2f, "the grid stays inside the east wall");
            Assert.Greater(walkable, 330, "the nave leaves plenty of open tiles");

            EnemyUnit king = null;
            foreach (EnemyUnit e in UnityEngine.Object.FindObjectsByType<EnemyUnit>(FindObjectsSortMode.None))
            {
                if (e.IsAlive && e.CurrentTile != null) king = e;
            }
            Assert.IsNotNull(king, "the King stands on the grid");
            Assert.IsNotNull(hero.CurrentTile, "the hero stands on the grid");
            GridTile next = null;
            foreach (Vector2Int d in new[] { Vector2Int.down, Vector2Int.left, Vector2Int.right, Vector2Int.up })
            {
                GridTile t = grid.GetTileAt(king.GridPosition + d);
                if (t != null && t.IsWalkable && !t.IsOccupied) { next = t; break; }
            }
            Assert.IsNotNull(next, "an open tile beside the King");
            Assert.IsNotNull(grid.FindPath(hero.GridPosition, next.GridPosition), "a way across the grid to the King");
            if (takeShots) yield return Shot(Path.Combine(shots, "throne_king_fight.png"));
        }

        private static IEnumerator WalkTo(Vector3 point, float seconds)
        {
            PlayerExplorationMovement move = Hero().GetComponent<PlayerExplorationMovement>();
            point.y = Hero().transform.position.y;
            Assert.IsTrue(move.MoveTo(point, false), "a path to " + point);
            float until = Time.realtimeSinceStartup + seconds;
            while (Time.realtimeSinceStartup < until && Flat(Hero().transform.position - point) > 1f) yield return null;
            yield return Frames(30);
        }

        private static PlayerUnit Hero() => UnityEngine.Object.FindAnyObjectByType<PlayerUnit>();

        private static float Flat(Vector3 v)
        {
            v.y = 0f;
            return v.magnitude;
        }

        private static DoorTeleporter FindDoor(string targetScene)
        {
            foreach (DoorTeleporter door in UnityEngine.Object.FindObjectsByType<DoorTeleporter>(FindObjectsSortMode.None))
            {
                if (door.TargetSceneName == targetScene) return door;
            }
            return null;
        }

        private static IEnumerator Shot(string file)
        {
            yield return Frames(20);
            Camera cam = Camera.main;
            if (cam == null)
            {
                CameraFollow follow = UnityEngine.Object.FindAnyObjectByType<CameraFollow>();
                cam = follow != null ? follow.GetComponent<Camera>() : UnityEngine.Object.FindAnyObjectByType<Camera>();
            }
            if (cam == null) yield break;
            const int w = 1600, h = 900;
            RenderTexture rt = new RenderTexture(w, h, 24);
            RenderTexture prev = cam.targetTexture;
            cam.targetTexture = rt;
            cam.Render();
            RenderTexture.active = rt;
            Texture2D tex = new Texture2D(w, h, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, w, h), 0, 0);
            tex.Apply();
            File.WriteAllBytes(file, tex.EncodeToPNG());
            cam.targetTexture = prev;
            RenderTexture.active = null;
            UnityEngine.Object.Destroy(rt);
            UnityEngine.Object.Destroy(tex);
        }

        private static IEnumerator WaitForLoad()
        {
            float until = Time.realtimeSinceStartup + 30f;
            while (SceneLoader.Instance != null && SceneLoader.Instance.IsLoading && Time.realtimeSinceStartup < until) yield return null;
            yield return Frames(10);
        }

        private static IEnumerator Frames(int count)
        {
            for (int i = 0; i < count; i++) yield return null;
        }
    }
}
