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
    /// Castle Courtyard rebuilt after Vili's castle reference (2026-10-11): the hero walks (click-to-move) from the
    /// Forest gate past the fountain, the Cursed Commander waits in front of the keep door, his talk and fight start
    /// when the hero comes near, and the combat grid leaves a walkable way from the hero to him. With
    /// COURTYARD_SHOTS_DIR set, saves follow-camera screenshots.
    /// </summary>
    public class CourtyardRebuildPlayTests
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
        public IEnumerator Hero_WalksToTheCommanderInFrontOfTheKeep()
        {
            LogAssert.ignoreFailingMessages = true;
            string shots = Environment.GetEnvironmentVariable("COURTYARD_SHOTS_DIR");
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

            SceneLoader.Instance.LoadScene("Zone_3_CastleCourtyard", "Spawn_From_Forest");
            yield return Frames(2);
            yield return WaitForLoad();
            Assert.AreEqual("Zone_3_CastleCourtyard", SceneManager.GetActiveScene().name);
            StoryPanelUI.CloseIfOpen();

            // The new shell is in, the old cube walls are out
            Assert.IsNotNull(GameObject.Find("Courtyard_Rebuild"), "rebuilt walls, towers and keep");
            Assert.IsNull(GameObject.Find("Courtyard_Wall_West"), "the old cube walls are switched off");
            GameObject boss = FindInactive("Boss_CursedCommander");
            Assert.IsNotNull(boss);
            Assert.Less(Flat(boss.transform.position - new Vector3(0f, 0f, 36f)), 0.5f, "the Commander waits in front of the keep door");
            DoorTeleporter hallDoor = FindDoor("Zone_5_CastleHall");
            Assert.IsNotNull(hallDoor, "the keep door still leads into the Castle Hall");
            Assert.Greater(hallDoor.transform.position.z, boss.transform.position.z, "the Commander stands between the courtyard and the door");
            GameObject npc = GameObject.Find("NPC_CursedCommander");
            Assert.IsNotNull(npc, "his dialogue double stands where he waits");
            Assert.Less(Flat(npc.transform.position - boss.transform.position), 0.5f);

            // The exit sign hangs on the keep, in front of the stone (the Forest exit moved to the south end of the
            // approach road on 2026-10-11, see GraveyardApproachPlayTests)
            foreach (string target in new[] { "Zone_5_CastleHall" })
            {
                Transform gate = FindDoor(target).transform.parent;
                ZoneExitSign sign = gate.GetComponentInChildren<ZoneExitSign>();
                Assert.IsNotNull(sign, target + " sign");
                Assert.That(sign.transform.position.y, Is.InRange(9.5f, 12f), target + " sign height");
                // Keep face at z 45, gate lintel face at z -45: the board hangs on the courtyard side of both
                Assert.Less(Mathf.Abs(sign.transform.position.z), 44.95f, target + " sign hangs in front of the stone");
            }

            // The Forest arrival is out on the approach road now: start just inside the open gate
            PlayerUnit hero = Hero();
            hero.GetComponent<PlayerExplorationMovement>().TeleportTo(new Vector3(0f, 1.2f, -40f), Quaternion.identity);
            yield return Frames(20);
            if (takeShots) yield return Shot(Path.Combine(shots, "courtyard_arrival.png"));

            // Click-to-move from the gate, round the fountain, to the middle of the yard
            yield return WalkTo(new Vector3(-6f, 0f, 2f), 25f);
            Assert.Less(Flat(hero.transform.position - new Vector3(-6f, 0f, 2f)), 1.5f, "the nav mesh reaches the middle of the courtyard");
            Assert.IsFalse(TurnManager.Instance != null && TurnManager.Instance.IsCombatActive, "no fight yet this far from the keep");
            if (takeShots) yield return Shot(Path.Combine(shots, "courtyard_middle.png"));

            // The stable corner and the well are reachable too
            yield return WalkTo(new Vector3(32f, 0f, -18f), 25f);
            Assert.Less(Flat(hero.transform.position - new Vector3(32f, 0f, -18f)), 1.5f, "the hero walks over to the stable");
            if (takeShots) yield return Shot(Path.Combine(shots, "courtyard_stable.png"));
            yield return WalkTo(new Vector3(-6f, 0f, 2f), 25f);

            // Walking on toward the keep sets off the Commander's talk
            DungeonRoomController room = null;
            foreach (DungeonRoomController r in UnityEngine.Object.FindObjectsByType<DungeonRoomController>(FindObjectsSortMode.None))
            {
                if (r.bossIdentifier == "CursedCommander") room = r;
            }
            Assert.IsNotNull(room);
            PlayerExplorationMovement move = hero.GetComponent<PlayerExplorationMovement>();
            move.MoveTo(new Vector3(0f, hero.transform.position.y, 22f), false);
            float until = Time.realtimeSinceStartup + 20f;
            while (!room.IsAwaitingBossDialogue && !(TurnManager.Instance != null && TurnManager.Instance.IsCombatActive) && Time.realtimeSinceStartup < until) yield return null;
            Assert.Greater(hero.transform.position.z, 11f, "the encounter waits until the hero is near the keep");
            Assert.IsTrue(room.IsAwaitingBossDialogue || (TurnManager.Instance != null && TurnManager.Instance.IsCombatActive), "the Commander speaks up");
            if (takeShots) yield return Shot(Path.Combine(shots, "courtyard_commander_talk.png"));

            if (DialogueController.Instance != null && DialogueController.Instance.IsInDialogue) DialogueController.Instance.EndDialogue();
            yield return Frames(10);
            Assert.IsTrue(TurnManager.Instance != null && TurnManager.Instance.IsCombatActive, "the fight starts");

            GridManager grid = GridManager.Instance;
            Assert.IsNotNull(grid);
            EnemyUnit commander = boss.GetComponent<EnemyUnit>();
            Assert.IsNotNull(commander.CurrentTile, "the Commander stands on the grid");
            Assert.IsNotNull(hero.CurrentTile, "the hero stands on the grid");
            Assert.Less(Flat(commander.transform.position - new Vector3(0f, 0f, 36f)), 2.5f, "he fights in front of the keep door");
            int walkable = 0;
            foreach (GridTile tile in grid.Tiles.Values) if (tile.IsWalkable) walkable++;
            // The 22x22 grid (2026-10-18) has 484 tiles: most of them stay open
            Assert.Greater(walkable, grid.Tiles.Count * 3 / 4, "the courtyard leaves plenty of open tiles");

            Vector2Int front = commander.GridPosition + Vector2Int.down;
            Assert.IsNotNull(grid.FindPath(hero.GridPosition, front), "a way across the grid to the Commander");
            if (takeShots) yield return Shot(Path.Combine(shots, "courtyard_commander_fight.png"));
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

        private static GameObject FindInactive(string name)
        {
            foreach (GameObject root in SceneManager.GetActiveScene().GetRootGameObjects())
            {
                foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
                {
                    if (t.name == name) return t.gameObject;
                }
            }
            return null;
        }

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
