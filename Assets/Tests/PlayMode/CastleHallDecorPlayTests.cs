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
    /// The Castle Hall interior (Vili's sketch, 2026-10-11): a carpet of its own colour to every door, door pieces on
    /// both sides of each door, four furnished corners, and two skeleton guards with a skeleton archer in plain sight
    /// in front of the Throne Room door. Walking up to them starts a 12x12 fight on the black carpet; the door stays
    /// shut until they fall, and they stay gone after a save and Continue. With HALLDECOR_SHOTS_DIR set, saves
    /// follow-camera screenshots.
    /// </summary>
    public class CastleHallDecorPlayTests
    {
        private const string GuardKey = "room:HallThroneGuards";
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
        public IEnumerator Hall_HasCarpetsDoorPiecesAndFurnishedCorners()
        {
            LogAssert.ignoreFailingMessages = true;
            yield return StartInHall(false);

            // A runner to every door, each in its own colour
            var carpets = new Dictionary<string, Color>();
            foreach (string name in new[] { "Carpet_ThroneRoom", "Carpet_Library", "Carpet_Tower", "Carpet_Courtyard" })
            {
                GameObject c = Find(name);
                Assert.IsNotNull(c, name);
                Material m = c.GetComponent<MeshRenderer>().sharedMaterials[0];
                Assert.IsNotNull(m.GetTexture("_BaseMap"), name + " is woven, not a flat colour");
                carpets[name] = m.GetColor("_BaseColor");
            }
            Assert.Less(carpets["Carpet_ThroneRoom"].maxColorComponent, 0.2f, "black towards the Throne Room");
            Assert.Greater(carpets["Carpet_Library"].r, carpets["Carpet_Library"].g * 2f, "purple towards the Library");
            Assert.Greater(carpets["Carpet_Library"].b, carpets["Carpet_Library"].g * 2f, "purple towards the Library");
            Assert.Greater(carpets["Carpet_Tower"].b, carpets["Carpet_Tower"].r * 2f, "blue towards the Tower");
            Assert.Greater(carpets["Carpet_Courtyard"].r, carpets["Carpet_Courtyard"].b * 2f, "red towards the Courtyard");
            Assert.IsFalse(Find("Carpet_North").activeInHierarchy, "the old north carpet is switched off");

            // Door pieces on both sides of every door
            AssertPair("Statue_Knight_W", "Statue_Knight_E", new Vector3(0f, 0f, 39.5f));
            AssertPair("Bookshelf_S", "Bookshelf_N", new Vector3(-39.5f, 0f, 0f));
            AssertPair("Painting_Tower_S", "Painting_Tower_N", new Vector3(39.5f, 0f, 0f));
            AssertPair("Armor_Stand_W", "Armor_Stand_E", new Vector3(0f, 0f, -39.5f));

            // The corners: dining hall south-west, living room north-east, gallery south-east, armoury north-west
            AssertCorner("Dining_Hall", -1f, -1f);
            AssertCorner("Living_Room", 1f, 1f);
            AssertCorner("Art_Gallery", 1f, -1f);
            AssertCorner("Armoury", -1f, 1f);

            // Everything that was there keeps working: shrine, Pip, Sir Aldric and the vault, the knight's crates
            Assert.IsNotNull(UnityEngine.Object.FindAnyObjectByType<SavePoint>(), "the save shrine");
            Assert.IsTrue(Find("Pip_The_Peddler").activeInHierarchy, "Pip the Peddler");
            Assert.IsTrue(Find("Ghost_Of_Sir_Aldric").activeInHierarchy, "Sir Aldric");
            Assert.IsTrue(Find("Queens_Vault").activeInHierarchy, "the Queen's vault");
            Assert.IsTrue(Find("Knight_Crates").activeInHierarchy, "the knight's crates");
            foreach (string door in new[] { "Zone_3_CastleCourtyard", "Zone_4_Library", "Zone_6_Tower", "Zone_7_ThroneRoom" })
            {
                Assert.IsNotNull(FindDoor(door), "the door to " + door);
            }

            // The hero walks from the Courtyard door round the hall: furniture does not block the main ways
            PlayerUnit hero = Hero();
            foreach (Vector3 p in new[] { new Vector3(0f, 0f, -12f), new Vector3(-30f, 0f, -6f), new Vector3(-30f, 0f, 8f), new Vector3(-14f, 0f, 14f),
                                          new Vector3(14f, 0f, 14f), new Vector3(30f, 0f, 8f), new Vector3(30f, 0f, -8f), new Vector3(30f, 0f, -22f) })
            {
                yield return WalkTo(p, 25f);
                Assert.Less(Flat(hero.transform.position - p), 1.5f, "the hero reaches " + p);
                Assert.Less(FeetGap(hero), 0.15f, "the hero walks on the floor at " + p);
            }
            Assert.IsFalse(InCombat(), "no fight away from the Throne Room door");
        }

        [UnityTest, Timeout(400000)]
        public IEnumerator ThroneGuards_StopTheHero_ThenStayGoneAfterSaveAndContinue()
        {
            LogAssert.ignoreFailingMessages = true;
            string shots = ShotsDir();
            yield return StartInHall(true);
            PlayerUnit hero = Hero();
            if (shots != null) yield return Shot(Path.Combine(shots, "play_arrival.png"));

            // Three skeletons wait in plain sight; the door will not open while they stand
            Transform encounter = Find("Throne_Guards").transform;
            DungeonRoomController room = encounter.GetComponentInChildren<DungeonRoomController>(true);
            Assert.IsNotNull(room);
            Assert.AreEqual(3, Visible(encounter), "two skeleton guards and an archer in front of the door");
            DoorTeleporter throneDoor = FindDoor("Zone_7_ThroneRoom");
            Assert.IsTrue(throneDoor.IsGuarded, "the Throne Room door is guarded");
            throneDoor.PerformTeleport(hero.gameObject);
            yield return Frames(20);
            Assert.AreEqual("Zone_5_CastleHall", SceneManager.GetActiveScene().name, "the guarded door stays shut");

            // Up the black carpet: nothing happens at the rune ring, the fight starts on the way to the guards
            yield return WalkTo(new Vector3(0f, 0f, 14f), 25f);
            Assert.IsFalse(InCombat(), "no fight at the rune ring");
            if (shots != null) yield return Shot(Path.Combine(shots, "play_guards_ahead.png"));
            hero.GetComponent<PlayerExplorationMovement>().MoveTo(new Vector3(0f, hero.transform.position.y, 26f), false);
            float until = Time.realtimeSinceStartup + 20f;
            while (!InCombat() && Time.realtimeSinceStartup < until) yield return null;
            Assert.IsTrue(InCombat(), "the guard fight starts");
            yield return Frames(30);

            GridManager grid = GridManager.Instance;
            Assert.IsNotNull(grid);
            Assert.AreEqual(144, grid.Tiles.Count, "a 12x12 grid");
            int walkable = 0, onCarpet = 0;
            foreach (GridTile tile in grid.Tiles.Values)
            {
                Vector3 p = tile.transform.position;
                Assert.Greater(p.z, 19.2f, "the grid lies in front of the Throne Room door");
                Assert.Less(Mathf.Abs(p.x), 9.7f, "the grid stays between the pillar rows");
                if (!tile.IsWalkable) continue;   // the statues' plinths
                walkable++;
                Renderer r = tile.GetComponentInChildren<Renderer>();
                Assert.IsTrue(r != null && r.enabled && tile.gameObject.activeInHierarchy, "tile " + tile.GridPosition + " shows");
                if (Mathf.Abs(p.x) < 3f)
                {
                    onCarpet++;
                    Assert.Greater(p.y, 0.03f, "tile " + tile.GridPosition + " lies on the carpet, not under it");
                }
                if (Physics.Raycast(p + Vector3.up * 0.6f, Vector3.down, out RaycastHit hit, 2f, ~0, QueryTriggerInteraction.Ignore) && hit.collider.GetComponentInParent<GridTile>() == null)
                {
                    Assert.GreaterOrEqual(p.y, hit.point.y - 0.02f, "tile " + tile.GridPosition + " lies on the floor, not under it");
                }
            }
            Assert.Greater(walkable, 120, "the nave in front of the door is open floor");
            Assert.Greater(onCarpet, 20, "tiles show on the black carpet");
            Assert.IsNotNull(hero.CurrentTile, "the hero stands on the grid");
            Assert.Less(Mathf.Abs(FeetY(hero) - hero.CurrentTile.transform.position.y), 0.15f, "the hero stands on the tile, not floating over it");
            var foes = new List<EnemyUnit>();
            foreach (EnemyUnit e in encounter.GetComponentsInChildren<EnemyUnit>(true))
            {
                if (!e.gameObject.activeInHierarchy) continue;
                Assert.IsNotNull(e.CurrentTile, e.name + " stands on the grid");
                foes.Add(e);
            }
            Assert.AreEqual(3, foes.Count, "all three guards fight (the room allows three)");
            if (shots != null) yield return Shot(Path.Combine(shots, "play_guard_fight.png"));

            // The guards fall: the door opens and the room is remembered
            foreach (EnemyUnit e in foes) e.TakeDamage(999);
            until = Time.realtimeSinceStartup + 20f;
            while (InCombat() && Time.realtimeSinceStartup < until) yield return null;
            yield return Frames(30);
            CloseModals();
            Assert.IsTrue(room.IsCleared, "the guard room is cleared");
            Assert.IsFalse(throneDoor.IsGuarded, "the Throne Room door is free");
            Assert.IsTrue(GameManager.Instance.IsRewardClaimed(GuardKey), "the win is recorded");
            if (shots != null) yield return Shot(Path.Combine(shots, "play_guards_beaten.png"));

            // Save at the shrine, forget the campaign (a new session), Continue: the guards stay gone
            SavePoint shrine = UnityEngine.Object.FindAnyObjectByType<SavePoint>();
            shrine.CommuneAndSave(Hero());
            PlayerSaveData save = SaveSystem.PeekSave();
            Assert.IsNotNull(save);
            CollectionAssert.Contains(save.claimedRewards, GuardKey, "the save keeps the guards beaten");
            GameManager.Instance.RestoreCampaignProgress(new List<string>(), new List<int>(), new List<string>());
            Assert.IsFalse(GameManager.Instance.IsRewardClaimed(GuardKey));
            SaveSystem.LoadGame();
            Assert.IsTrue(GameManager.Instance.IsRewardClaimed(GuardKey), "Continue brings the win back");
            SceneLoader.Instance.LoadScene("Zone_5_CastleHall", "Spawn_From_Courtyard");
            yield return Frames(2);
            yield return WaitForLoad();
            float settle = Time.time + 1.5f;
            while (Time.time < settle) yield return null;
            encounter = Find("Throne_Guards").transform;
            Assert.AreEqual(0, Visible(encounter), "the beaten guards never come back");
            Assert.IsFalse(FindDoor("Zone_7_ThroneRoom").IsGuarded, "the door stays free");
            yield return WalkTo(new Vector3(0f, 0f, 30f), 30f);
            Assert.IsFalse(InCombat(), "walking up to the door starts no fight");
            if (shots != null) yield return Shot(Path.Combine(shots, "play_door_free.png"));
        }

        [UnityTest, Timeout(300000)]
        public IEnumerator ArmouryChest_IsAMimic_AndStaysGoneOnceBeaten()
        {
            LogAssert.ignoreFailingMessages = true;
            string shots = ShotsDir();
            yield return StartInHall(false);
            PlayerUnit hero = Hero();

            MimicChest chest = null;
            foreach (MimicChest m in UnityEngine.Object.FindObjectsByType<MimicChest>(FindObjectsSortMode.None)) chest = m;
            Assert.IsNotNull(chest, "a chest hides in the hall");
            Assert.Less(chest.transform.position.x, -14f, "in the armoury corner (west)");
            Assert.Greater(chest.transform.position.z, 14f, "in the armoury corner (north)");
            Assert.IsTrue(chest.gameObject.activeInHierarchy && chest.IsInteractable, "the chest waits to be opened");

            yield return WalkTo(chest.transform.position + new Vector3(3f, 0f, 0f), 30f);
            Assert.IsFalse(InCombat(), "nothing happens until the chest is opened");
            if (shots != null) yield return Shot(Path.Combine(shots, "play_mimic_chest.png"));
            chest.Interact(hero);
            float until = Time.realtimeSinceStartup + 20f;
            while (!InCombat() && Time.realtimeSinceStartup < until) yield return null;
            Assert.IsTrue(InCombat(), "opening it starts the mimic fight");
            yield return Frames(30);
            GridManager grid = GridManager.Instance;
            Assert.AreEqual(144, grid.Tiles.Count, "a 12x12 grid");
            foreach (GridTile tile in grid.Tiles.Values)
            {
                Assert.Less(tile.transform.position.x, -19f, "the fight stays in the armoury");
                Assert.Greater(tile.transform.position.z, 19f, "the fight stays in the armoury");
            }
            MimicUnit mimic = UnityEngine.Object.FindAnyObjectByType<MimicUnit>();
            Assert.IsNotNull(mimic, "the mimic fights");
            Assert.IsNotNull(mimic.CurrentTile, "the mimic stands on the grid");
            if (shots != null) yield return Shot(Path.Combine(shots, "play_mimic_fight.png"));

            mimic.TakeDamage(999);
            until = Time.realtimeSinceStartup + 20f;
            while (InCombat() && Time.realtimeSinceStartup < until) yield return null;
            yield return Frames(30);
            CloseModals();
            Assert.IsTrue(GameManager.Instance.IsRewardClaimed("room:HallMimic"), "the mimic's defeat is recorded");
            Assert.IsFalse(StoryFlags.Has(TowerChallenge.GuardianDefeatedFlag), "the Tower's own mimic is a different one");

            SceneLoader.Instance.LoadScene("Zone_5_CastleHall", "Spawn_From_Courtyard");
            yield return Frames(2);
            yield return WaitForLoad();
            float settle = Time.time + 1.5f;
            while (Time.time < settle) yield return null;
            chest = null;
            foreach (MimicChest m in UnityEngine.Object.FindObjectsByType<MimicChest>(FindObjectsInactive.Include, FindObjectsSortMode.None)) chest = m;
            Assert.IsNotNull(chest);
            Assert.IsFalse(chest.gameObject.activeInHierarchy && chest.IsInteractable, "the beaten mimic stays gone");
        }

        #region Helpers

        private static void AssertPair(string a, string b, Vector3 door)
        {
            GameObject ga = Find(a), gb = Find(b);
            Assert.IsNotNull(ga, a);
            Assert.IsNotNull(gb, b);
            Vector3 pa = ga.transform.position, pb = gb.transform.position;
            Assert.Less(Flat(pa - door), 9f, a + " stands by its door");
            Assert.Less(Flat(pb - door), 9f, b + " stands by its door");
            Assert.Greater(Flat(pa - pb), 10f, a + " and " + b + " are on both sides of the door");
        }

        private static void AssertCorner(string group, float sx, float sz)
        {
            GameObject g = Find(group);
            Assert.IsNotNull(g, group);
            int pieces = 0;
            foreach (Renderer r in g.GetComponentsInChildren<Renderer>())
            {
                Vector3 c = r.bounds.center;
                if (c.x * sx > 10f && c.z * sz > 8f) pieces++;
            }
            Assert.Greater(pieces, 8, group + " furnishes its corner");
        }

        private static int Visible(Transform encounter)
        {
            int n = 0;
            foreach (EnemyUnit e in encounter.GetComponentsInChildren<EnemyUnit>(true)) if (e.gameObject.activeInHierarchy && e.IsAlive) n++;
            return n;
        }

        private static void CloseModals()
        {
            StoryPanelUI.CloseIfOpen();
            LevelUpUIController levelUp = LevelUpUIController.Instance;
            for (int i = 0; i < 5 && levelUp != null && levelUp.IsModalOpen; i++) levelUp.CloseLevelUpModal();
        }

        private static IEnumerator StartInHall(bool bossesBeaten)
        {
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
            if (bossesBeaten)
            {
                // The Throne Room is otherwise sealed until both wing bosses fall: open it, so only the guards bar it
                GameManager.Instance.NotifyBossDefeated("CursedCommander");
                GameManager.Instance.NotifyBossDefeated("ShadowMageMalakor");
                CloseModals();
            }

            SceneLoader.Instance.LoadScene("Zone_5_CastleHall", "Spawn_From_Courtyard");
            yield return Frames(2);
            yield return WaitForLoad();
            Assert.AreEqual("Zone_5_CastleHall", SceneManager.GetActiveScene().name);
            StoryPanelUI.CloseIfOpen();
            float settle = Time.time + 1.5f;
            while (Time.time < settle) yield return null;
        }

        private static string ShotsDir()
        {
            string shots = Environment.GetEnvironmentVariable("HALLDECOR_SHOTS_DIR");
            if (string.IsNullOrEmpty(shots)) return null;
            Directory.CreateDirectory(shots);
            return shots;
        }

        private static bool InCombat() => TurnManager.Instance != null && TurnManager.Instance.IsCombatActive;

        private static float FeetY(PlayerUnit hero)
        {
            CharacterController cc = hero.GetComponent<CharacterController>();
            return cc != null ? cc.bounds.min.y : hero.transform.position.y;
        }

        private static float FeetGap(PlayerUnit hero)
        {
            CharacterController cc = hero.GetComponent<CharacterController>();
            bool was = cc != null && cc.enabled;
            if (cc != null) cc.enabled = false;
            float gap = Physics.Raycast(hero.transform.position + Vector3.up, Vector3.down, out RaycastHit hit, 5f, ~0, QueryTriggerInteraction.Ignore)
                ? FeetY(hero) - hit.point.y : 99f;
            if (cc != null) cc.enabled = was;
            return Mathf.Abs(gap);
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

        private static GameObject Find(string name)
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
            float settle = Time.time + 0.8f;
            while (Time.time < settle) yield return null;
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

        #endregion
    }
}
