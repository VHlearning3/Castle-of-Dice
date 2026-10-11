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
    /// The two-storey Grand Archives (Vili, 2026-10-11): click-to-move climbs the grand staircase and its side flights
    /// to both gallery wings and back down to the golden circle, the Rogue's stair beside the secret door leads up to
    /// the north wing, the mage's lectern stays reachable downstairs, and the Shadow Witch's fight square west of the
    /// stairs is open floor holding her, her mirror image and her dialogue double.
    /// With LIBRARY_SHOTS_DIR set, saves game-camera screenshots along the way.
    /// </summary>
    public class MagicLibraryPlayTests
    {
        private const string SaveKey = "CastleOfDice_SaveData";
        private string saveBackup;
        private string shots;

        [SetUp]
        public void BackupSave()
        {
            saveBackup = PlayerPrefs.HasKey(SaveKey) ? PlayerPrefs.GetString(SaveKey) : null;
            shots = Environment.GetEnvironmentVariable("LIBRARY_SHOTS_DIR");
            if (!string.IsNullOrEmpty(shots)) Directory.CreateDirectory(shots);
        }

        [TearDown]
        public void RestoreSave()
        {
            Time.timeScale = 1f;
            if (saveBackup != null) PlayerPrefs.SetString(SaveKey, saveBackup);
            else PlayerPrefs.DeleteKey(SaveKey);
            PlayerPrefs.Save();
        }

        [UnityTest, Timeout(400000)]
        public IEnumerator ClickToMove_UpTheGrandStairsToBothGalleries()
        {
            yield return NewAdventureIn("Zone_4_Library");
            DungeonRoomController room = UnityEngine.Object.FindAnyObjectByType<DungeonRoomController>();
            Assert.IsNotNull(room);
            yield return Shot("lib_arrival.png");

            // From the Hall door over the golden circle, up the grand flight, the north flight and the bridge
            yield return Walk(new Vector3(-24.3f, 8f, 37f), 45f, "north wing");
            yield return Shot("lib_north_wing.png");
            Assert.AreEqual(RoomState.Unexplored, room.CurrentState, "climbing the stairs does not start the Witch's fight");

            // Along the wing, back over the bridge, down to the landing and up the south flight
            yield return Walk(new Vector3(0f, 8f, -34f), 60f, "south wing");
            yield return Shot("lib_south_wing.png");

            // And all the way down to the golden circle
            yield return Walk(new Vector3(33f, 0f, 3f), 45f, "golden circle");
            yield return Shot("lib_circle.png");
            Assert.AreEqual(RoomState.Unexplored, room.CurrentState);

            // Over the landing and down the west flight to the edge of the Witch's square (2026-10-11 second round)
            bool usedWestFlight = false;
            yield return Walk(new Vector3(-4.6f, 0f, 0f), 45f, "foot of the west flight", p =>
            {
                if (p.x > -3.5f && p.x < 5.5f && Mathf.Abs(p.z) < 6f && p.y > 1f) usedWestFlight = true;
            });
            Assert.IsTrue(usedWestFlight, "the grand staircase also runs down westward from the landing");
            yield return Shot("lib_west_flight.png");
            Assert.AreEqual(RoomState.Unexplored, room.CurrentState, "the foot of the west flight is outside the Witch's square");
        }

        [UnityTest, Timeout(300000)]
        public IEnumerator RogueStair_FromTheSecretDoorToTheNorthWing()
        {
            yield return NewAdventureIn("Zone_4_Library");
            Transform spawn = GameObject.Find(SecretForestPath.LibrarySpawnFromTrail).transform;
            Teleport(spawn.position);
            yield return Frames(5);
            yield return Shot("lib_rogue_door.png");

            bool usedRogueStair = false;
            yield return Walk(new Vector3(-36f, 8f, 36f), 40f, "north wing via the west stair", p =>
            {
                if (p.x < -40f && p.y > 2f && p.y < 6f) usedRogueStair = true;
            }, "lib_rogue_stair.png");
            Assert.IsTrue(usedRogueStair, "the shortest way up from the secret door is the narrow stair along the west wall");
            yield return Shot("lib_rogue_top.png");
        }

        [UnityTest, Timeout(300000)]
        public IEnumerator MageLecternAndWitchSquare_StayOnTheGroundFloor()
        {
            yield return NewAdventureIn("Zone_4_Library");

            // The warded lectern in front of the mage's secret room, under the north wing
            TomeShelfPuzzle lectern = UnityEngine.Object.FindAnyObjectByType<TomeShelfPuzzle>();
            Assert.IsNotNull(lectern);
            Assert.Less(lectern.transform.position.y, 1f, "the mage puzzle stays downstairs");
            // From the Hall door (a walk from the secret door would cross the Witch's square and start her fight)
            Teleport(GameObject.Find("Spawn_From_Hall").transform.position);
            yield return Frames(5);
            yield return Walk(lectern.transform.position + new Vector3(0f, 0f, -2f), 45f, "mage lectern");
            yield return Shot("lib_lectern.png");

            // The Witch's square: west of the stairs, free of stairs and gallery, with her people inside it
            DungeonRoomController room = UnityEngine.Object.FindAnyObjectByType<DungeonRoomController>();
            Rect area = room.GetGridArea();
            Assert.LessOrEqual(area.xMax, 3f, "the square ends west of the landing");
            foreach (string path in new[] { "NPC_Malakor" })
            {
                Vector3 p = GameObject.Find(path).transform.position;
                Assert.IsTrue(area.Contains(new Vector2(p.x, p.z)), $"{path} stands in the square ({p})");
            }
            foreach (EnemyUnit e in UnityEngine.Object.FindObjectsByType<EnemyUnit>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                Vector3 p = e.transform.position;
                Assert.IsTrue(area.Contains(new Vector2(p.x, p.z)), $"{e.name} waits in the square ({p})");
            }

            room.BeginEncounter(Hero());
            yield return Frames(3);
            if (DialogueController.Instance != null && DialogueController.Instance.IsInDialogue) DialogueController.Instance.EndDialogue();
            yield return Frames(10);
            Assert.AreEqual(RoomState.CombatActive, room.CurrentState);
            GridManager grid = GridManager.Instance;
            int walkable = 0;
            foreach (GridTile tile in grid.Tiles.Values)
            {
                if (tile.IsWalkable) walkable++;
                Assert.Less(Mathf.Abs(tile.transform.position.y), 0.5f, "every tile lies on the ground floor");
            }
            Assert.Greater(walkable, grid.Tiles.Count - 12, "the square is open floor (a few props may give cover)");

            // Four standing mirrors with the Witch's image, each blocking exactly its own tile
            Transform mirrors = GameObject.Find("Library_Additions/Witch_Mirrors").transform;
            Assert.AreEqual(4, mirrors.childCount);
            foreach (Transform m in mirrors)
            {
                Vector2Int at = grid.GetGridPosition(m.position);
                GridTile tile = grid.GetTileAt(at);
                Assert.IsNotNull(tile, $"{m.name} stands on the grid");
                Assert.IsFalse(tile.IsWalkable, $"{m.name} blocks its tile");
                Assert.Less(Flat(tile.transform.position - m.position), 0.2f, $"{m.name} stands in the middle of its tile");
                foreach (Vector2Int d in new[] { Vector2Int.up, Vector2Int.down, Vector2Int.left, Vector2Int.right })
                {
                    GridTile n = grid.GetTileAt(at + d);
                    Assert.IsTrue(n != null && n.IsWalkable, $"{m.name} leaves the tile {at + d} free");
                }
            }
            yield return Frames(20);
            yield return Shot("lib_witch_fight.png");
        }

        #region Helpers

        private IEnumerator Walk(Vector3 goal, float seconds, string label, Action<Vector3> watch = null, string midShot = null)
        {
            PlayerExplorationMovement move = Hero().GetComponent<PlayerExplorationMovement>();
            Assert.IsNotNull(move);
            Assert.IsTrue(move.MoveTo(goal, false), $"{label}: the click is taken");
            float start = Time.realtimeSinceStartup, until = start + seconds;
            float lastSend = start;
            bool shot = midShot == null;
            while (Time.realtimeSinceStartup < until)
            {
                Vector3 p = Hero().transform.position;
                watch?.Invoke(p);
                if (!shot && Time.realtimeSinceStartup - start > 3f && p.y > 2f)
                {
                    shot = true;
                    yield return Shot(midShot);
                }
                if (Flat(p - goal) < 1.5f && Mathf.Abs(p.y - goal.y) < 0.8f) yield break;
                // A long walk may stop at the edge of the built nav mesh: click again like a player would
                if (!move.HasDestination && Time.realtimeSinceStartup - lastSend > 1f)
                {
                    lastSend = Time.realtimeSinceStartup;
                    move.MoveTo(goal, false);
                }
                yield return null;
            }
            Vector3 end = Hero().transform.position;
            Assert.Fail($"{label}: the hero did not get to {goal} (stopped at {end})");
        }

        private IEnumerator NewAdventureIn(string sceneName)
        {
            LogAssert.ignoreFailingMessages = true;
            SceneManager.LoadScene("Zone_1_VillageAndCellar");
            yield return Frames(10);
            CharacterClassSO cls = LoadClass("Character_Warrior_SirRoland");
            MainMenuController menu = MainMenuController.Instance ?? UnityEngine.Object.FindAnyObjectByType<MainMenuController>(FindObjectsInactive.Include);
            Assert.IsNotNull(menu, "main menu");
            menu.SelectCharacterClass(cls);
            yield return WaitForLoad();
            StoryPanelUI.CloseIfOpen();
            SceneLoader.Instance.LoadScene(sceneName);
            yield return Frames(2);
            yield return WaitForLoad();
            Assert.AreEqual(sceneName, SceneManager.GetActiveScene().name);
            StoryPanelUI.CloseIfOpen();
            yield return Frames(10);
        }

        private static PlayerUnit Hero() => UnityEngine.Object.FindAnyObjectByType<PlayerUnit>();

        private static float Flat(Vector3 v)
        {
            v.y = 0f;
            return v.magnitude;
        }

        private static void Teleport(Vector3 position)
        {
            PlayerExplorationMovement move = Hero().GetComponent<PlayerExplorationMovement>();
            if (move != null) move.TeleportTo(position, Quaternion.Euler(0f, 90f, 0f));
            else Hero().transform.position = position;
        }

        private IEnumerator Shot(string file)
        {
            if (string.IsNullOrEmpty(shots)) yield break;
            yield return Frames(8);
            Camera cam = Camera.main;
            if (cam == null)
            {
                CameraFollow follow = UnityEngine.Object.FindAnyObjectByType<CameraFollow>();
                cam = follow != null ? follow.GetComponent<Camera>() : UnityEngine.Object.FindAnyObjectByType<Camera>();
            }
            if (cam == null) yield break;
            const int w = 1600, h = 900;
            RenderTexture rt = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32) { antiAliasing = 4 };
            RenderTexture previous = cam.targetTexture;
            cam.targetTexture = rt;
            cam.Render();
            RenderTexture.active = rt;
            Texture2D tex = new Texture2D(w, h, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, w, h), 0, 0);
            tex.Apply();
            File.WriteAllBytes(Path.Combine(shots, file), tex.EncodeToPNG());
            cam.targetTexture = previous;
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

        private static CharacterClassSO LoadClass(string assetName)
        {
#if UNITY_EDITOR
            return UnityEditor.AssetDatabase.LoadAssetAtPath<CharacterClassSO>($"Assets/Data/{assetName}.asset");
#else
            return null;
#endif
        }

        private static IEnumerator Frames(int count)
        {
            for (int i = 0; i < count; i++) yield return null;
        }

        #endregion
    }
}
