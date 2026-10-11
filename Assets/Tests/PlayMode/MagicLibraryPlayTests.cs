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
            DungeonRoomController room = WitchRoom();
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
            DungeonRoomController room = WitchRoom();
            Rect area = room.GetGridArea();
            Assert.LessOrEqual(area.xMax, 3f, "the square ends west of the landing");
            foreach (string path in new[] { "NPC_Malakor" })
            {
                Vector3 p = GameObject.Find(path).transform.position;
                Assert.IsTrue(area.Contains(new Vector2(p.x, p.z)), $"{path} stands in the square ({p})");
            }
            foreach (GameObject enemy in room.roomEnemies)
            {
                Vector3 p = enemy.transform.position;
                Assert.IsTrue(area.Contains(new Vector2(p.x, p.z)), $"{enemy.name} waits in the square ({p})");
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
                    Assert.IsNotNull(n);
                    StringAssert.DoesNotContain("Standing_Mirror", Blockers(n), $"{m.name} leaves the tile {at + d} free (combat props such as barrels may stand there)");
                }
            }
            yield return Frames(20);
            yield return Shot("lib_witch_fight.png");
        }

        [UnityTest, Timeout(300000)]
        public IEnumerator Pentagrams_CarryTheHeroUpAndDownIntoTheWitchFight()
        {
            yield return NewAdventureIn("Zone_4_Library");
            DungeonRoomController room = UnityEngine.Object.FindAnyObjectByType<DungeonRoomController>();
            foreach (DungeonRoomController r in UnityEngine.Object.FindObjectsByType<DungeonRoomController>(FindObjectsSortMode.None))
            {
                if (r.bossIdentifier == "ShadowMageMalakor") room = r;
            }
            PentagramPortal lower = GameObject.Find("Zone_Dressing/Spell_Circle/Pentagram").GetComponent<PentagramPortal>();
            PentagramPortal upper = GameObject.Find("Library_Rebuild/Upper_Floor_Furnishings/Upper_Spell_Circle/Pentagram").GetComponent<PentagramPortal>();
            Assert.IsNotNull(lower);
            Assert.IsNotNull(upper);
            Assert.AreSame(upper, lower.partner);
            Assert.AreSame(lower, upper.partner);

            // Up: step into the lower pentagram, arrive in the upper one and stay there
            Teleport(lower.transform.position + new Vector3(0f, 0.1f, -5.5f));
            yield return Frames(10);
            Hero().GetComponent<PlayerExplorationMovement>().MoveTo(lower.transform.position, false);
            yield return WaitUntilHero(p => p.y > 6f, 15f, "the lower pentagram carries the hero up");
            Assert.Less(Flat(Hero().transform.position - upper.transform.position), 1f, "arrives in the middle of the upper pentagram");
            yield return Shot("lib_pentagram_up.png");
            float stay = Time.realtimeSinceStartup + 1.5f;
            while (Time.realtimeSinceStartup < stay)
            {
                Assert.Greater(Hero().transform.position.y, 6f, "no bounce straight back down");
                yield return null;
            }
            Assert.AreEqual(RoomState.Unexplored, room.CurrentState, "going up starts no fight");

            // Out and back in: down again, straight into the Witch's fight
            yield return Walk(upper.transform.position + new Vector3(-4f, 0f, -3.5f), 20f, "out of the upper pentagram");
            yield return Frames(3);
            Assert.IsTrue(upper.IsArmed, "the pentagram works again once the hero has stepped out");
            Hero().GetComponent<PlayerExplorationMovement>().MoveTo(upper.transform.position, false);
            yield return WaitUntilHero(p => p.y < 1f, 15f, "the upper pentagram carries the hero down");
            Assert.Less(Flat(Hero().transform.position - lower.transform.position), 1f, "arrives in the middle of the lower pentagram");
            float until = Time.realtimeSinceStartup + 5f;
            while (Time.realtimeSinceStartup < until && room.CurrentState == RoomState.Unexplored && !room.IsAwaitingBossDialogue) yield return null;
            Assert.IsTrue(room.IsAwaitingBossDialogue || room.CurrentState == RoomState.CombatActive, "arriving below starts the Witch's fight");
            if (room.IsAwaitingBossDialogue && DialogueController.Instance != null) DialogueController.Instance.EndDialogue();
            yield return Frames(15);
            Assert.AreEqual(RoomState.CombatActive, room.CurrentState);

            // The Witch waits in the corner of her square nearest the lower pentagram
            Vector3 witch = GameObject.Find("Enemies").transform.Find("Boss_ShadowMageMalakor").position;
            Assert.Less(Flat(witch - lower.transform.position), 12f, $"the Witch stands near the lower pentagram ({witch})");
            yield return Shot("lib_pentagram_fight.png");

            // No jumps during the fight: standing in the pentagram does nothing
            PlayerExplorationMovement move = Hero().GetComponent<PlayerExplorationMovement>();
            move.TeleportTo(lower.transform.position + new Vector3(0f, 0.1f, 4f), Quaternion.identity);
            yield return Frames(5);
            move.TeleportTo(lower.transform.position + Vector3.up * 0.1f, Quaternion.identity);
            yield return Frames(30);
            Assert.Less(Hero().transform.position.y, 1f, "the pentagram does not carry the hero away during the fight");
        }

        [UnityTest, Timeout(300000)]
        public IEnumerator HallCultists_AttackOnTheFirstArrivalFromTheHall()
        {
            yield return NewAdventureIn("Zone_4_Library", hallCultists: true, spawn: "Spawn_From_Hall");
            DungeonRoomController room = null;
            foreach (DungeonRoomController r in UnityEngine.Object.FindObjectsByType<DungeonRoomController>(FindObjectsSortMode.None))
            {
                if (r.roomKey == "LibraryHallCultists") room = r;
            }
            Assert.IsNotNull(room, "the Hall door's cultist encounter");
            float until = Time.realtimeSinceStartup + 5f;
            while (Time.realtimeSinceStartup < until && room.CurrentState != RoomState.CombatActive) yield return null;
            Assert.AreEqual(RoomState.CombatActive, room.CurrentState, "the cultists attack as soon as the hero comes in from the Hall");
            Assert.AreEqual(2, room.roomEnemies.Count);
            foreach (GameObject e in room.roomEnemies) Assert.IsTrue(e.activeInHierarchy, $"{e.name} fights");
            Assert.AreEqual(144, GridManager.Instance.Tiles.Count, "a 12x12 grid in front of the door");
            yield return Frames(20);
            yield return Shot("lib_hall_cultists.png");

            // Once beaten they stay beaten: the next arrival from the Hall is quiet
            GameManager.Instance.MarkRewardClaimed(HallCultistsCleared);
            SceneLoader.Instance.LoadScene("Zone_4_Library", "Spawn_From_Hall");
            yield return Frames(2);
            yield return WaitForLoad();
            yield return Frames(20);
            foreach (DungeonRoomController r in UnityEngine.Object.FindObjectsByType<DungeonRoomController>(FindObjectsSortMode.None))
            {
                if (r.roomKey == "LibraryHallCultists") Assert.IsTrue(r.IsCleared, "no second ambush at the door");
                else Assert.AreNotEqual(RoomState.CombatActive, r.CurrentState);
            }
        }

        private static string Blockers(GridTile tile)
        {
            if (tile == null) return "no tile";
            var names = new System.Text.StringBuilder();
            foreach (Collider c in Physics.OverlapBox(tile.transform.position + Vector3.up * 1f, new Vector3(0.56f, 0.9f, 0.56f)))
            {
                if (c.isTrigger || c.GetComponentInParent<GridTile>() != null) continue;
                names.Append(c.transform.parent != null ? c.transform.parent.name + "/" : "").Append(c.name).Append(' ');
            }
            return names.ToString();
        }

        private static DungeonRoomController WitchRoom()
        {
            foreach (DungeonRoomController r in UnityEngine.Object.FindObjectsByType<DungeonRoomController>(FindObjectsSortMode.None))
            {
                if (r.bossIdentifier == "ShadowMageMalakor") return r;
            }
            return null;
        }

        private IEnumerator WaitUntilHero(Predicate<Vector3> done, float seconds, string label)
        {
            float until = Time.realtimeSinceStartup + seconds;
            while (Time.realtimeSinceStartup < until)
            {
                if (done(Hero().transform.position)) yield break;
                yield return null;
            }
            Assert.Fail($"{label}: not after {seconds} s (hero at {Hero().transform.position})");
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

        /// <summary>The Hall door's cultists (round 3) count as beaten unless a test is about them.</summary>
        private const string HallCultistsCleared = "room:LibraryHallCultists";

        private IEnumerator NewAdventureIn(string sceneName, bool hallCultists = false, string spawn = "")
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
            if (!hallCultists) GameManager.Instance.MarkRewardClaimed(HallCultistsCleared);
            SceneLoader.Instance.LoadScene(sceneName, spawn);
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
