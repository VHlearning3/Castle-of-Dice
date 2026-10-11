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
using CastleOfTheD20.UI;
using CastleOfTheD20.World;

namespace CastleOfTheD20.Tests.PlayMode
{
    /// <summary>
    /// The approach to the Castle Courtyard (Vili's sketch, 2026-10-11): the hero arrives from the Forest Path at the
    /// south end of a forest road beside a save shrine, meets two zombies and a skeleton guard in the graveyard, and
    /// (once they are beaten) crosses the moat bridge through the open gate into the courtyard. The moat water is
    /// never walkable. With GRAVEYARD_SHOTS_DIR set, saves follow-camera screenshots.
    /// </summary>
    public class GraveyardApproachPlayTests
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
        public IEnumerator Hero_ArrivesOnTheForestRoad_AndMeetsTheGraveyardDead()
        {
            LogAssert.ignoreFailingMessages = true;
            string shots = ShotsDir();
            yield return StartInCourtyard(false);

            // Arrival: south end of the road, the save shrine and the way back to the Forest beside it
            PlayerUnit hero = Hero();
            Assert.Less(Flat(hero.transform.position - new Vector3(0f, 0f, -150f)), 3f, "the hero arrives at the south end of the road");
            Assert.Less(FeetGap(hero), 0.15f, "the hero stands on the road, not above it");
            SavePoint shrine = UnityEngine.Object.FindAnyObjectByType<SavePoint>();
            Assert.IsNotNull(shrine, "a save shrine on the road");
            Assert.Less(Flat(shrine.transform.position - hero.transform.position), 12f, "the shrine stands near the arrival");
            DoorTeleporter back = FindDoor("Zone_2_ForestPath");
            Assert.IsNotNull(back, "the way back to the Forest Path");
            Assert.Less(back.transform.position.z, hero.transform.position.z, "the Forest gate is behind the hero, at the road's south end");
            Assert.Less(Flat(back.transform.position - hero.transform.position), 16f);
            if (shots != null) yield return Shot(Path.Combine(shots, "play_arrival.png"));

            // Up the road to the graveyard's arch; the dead wait among the graves
            yield return WalkTo(new Vector3(0f, 0f, -125f), 25f);
            if (shots != null) yield return Shot(Path.Combine(shots, "play_road.png"));
            yield return WalkTo(new Vector3(0.5f, 0f, -104f), 25f);
            Assert.Less(Flat(hero.transform.position - new Vector3(0.5f, 0f, -104f)), 1.5f, "the road leads to the graveyard arch");
            Assert.IsFalse(InCombat(), "no fight outside the graveyard");
            Transform encounter = FindInactive("Graveyard_Encounter").transform;
            int visible = 0;
            foreach (EnemyUnit e in encounter.GetComponentsInChildren<EnemyUnit>(true)) if (e.gameObject.activeInHierarchy) visible++;
            Assert.AreEqual(3, visible, "two zombies and a skeleton wait in plain sight");
            if (shots != null) yield return Shot(Path.Combine(shots, "play_graveyard_arch.png"));

            // Through the arch: the fight starts on a grid laid over the graves
            PlayerExplorationMovement move = hero.GetComponent<PlayerExplorationMovement>();
            move.MoveTo(new Vector3(0f, hero.transform.position.y, -86f), false);
            float until = Time.realtimeSinceStartup + 20f;
            while (!InCombat() && Time.realtimeSinceStartup < until) yield return null;
            Assert.IsTrue(InCombat(), "the graveyard fight starts");
            yield return Frames(30);

            GridManager grid = GridManager.Instance;
            Assert.IsNotNull(grid);
            Assert.AreEqual(144, grid.Tiles.Count, "a 12x12 grid");
            int walkable = 0, cover = 0;
            foreach (GridTile tile in grid.Tiles.Values)
            {
                if (!tile.IsWalkable) { cover++; continue; }   // blocked tiles (headstones) are hidden on purpose
                walkable++;
                Renderer r = tile.GetComponentInChildren<Renderer>();
                Assert.IsTrue(r != null && r.enabled && tile.gameObject.activeInHierarchy, "tile " + tile.GridPosition + " shows");
                if (Physics.Raycast(tile.transform.position + Vector3.up * 0.6f, Vector3.down, out RaycastHit hit, 2f, ~0, QueryTriggerInteraction.Ignore) && hit.collider.GetComponentInParent<GridTile>() == null)
                {
                    Assert.GreaterOrEqual(tile.transform.position.y, hit.point.y - 0.02f, "tile " + tile.GridPosition + " lies on the ground, not under it");
                }
            }
            Assert.Greater(walkable, 110, "most of the graveyard is open ground");
            Assert.Greater(cover, 2, "headstones give cover");
            Assert.IsNotNull(hero.CurrentTile, "the hero stands on the grid");
            Assert.Less(Mathf.Abs(FeetY(hero) - hero.CurrentTile.transform.position.y), 0.15f, "the hero stands on the tile, not floating over it");
            int onGrid = 0;
            foreach (EnemyUnit e in encounter.GetComponentsInChildren<EnemyUnit>(true))
            {
                if (!e.gameObject.activeInHierarchy) continue;
                Assert.IsNotNull(e.CurrentTile, e.name + " stands on the grid");
                onGrid++;
                Assert.IsNotNull(grid.FindPath(hero.GridPosition, e.GridPosition + Vector2Int.down) ?? grid.FindPath(hero.GridPosition, e.GridPosition + Vector2Int.left)
                    ?? grid.FindPath(hero.GridPosition, e.GridPosition + Vector2Int.right), "a way to " + e.name);
            }
            Assert.AreEqual(3, onGrid, "all three fight");
            if (shots != null) yield return Shot(Path.Combine(shots, "play_graveyard_fight.png"));
        }

        [UnityTest, Timeout(300000)]
        public IEnumerator Hero_CrossesTheMoatBridgeIntoTheCourtyard_AndCannotWalkIntoTheWater()
        {
            LogAssert.ignoreFailingMessages = true;
            string shots = ShotsDir();
            yield return StartInCourtyard(true);
            PlayerUnit hero = Hero();

            foreach (Vector3 leg in new[] { new Vector3(0f, 0f, -125f), new Vector3(0f, 0f, -100f), new Vector3(0f, 0f, -80f), new Vector3(0f, 0f, -67f) })
            {
                yield return WalkTo(leg, 25f);
                Assert.Less(Flat(hero.transform.position - leg), 1.5f, "the road reaches " + leg);
            }
            Assert.IsFalse(InCombat(), "the beaten graveyard stays quiet");
            if (shots != null) yield return Shot(Path.Combine(shots, "play_before_bridge.png"));

            // The water itself has no floor to stand on, and walking at it stops at the kerb
            Assert.IsFalse(Physics.Raycast(new Vector3(16f, 3f, -58f), Vector3.down, 6f, ~0, QueryTriggerInteraction.Ignore), "nothing to stand on in the moat");
            hero.GetComponent<PlayerExplorationMovement>().MoveTo(new Vector3(14f, hero.transform.position.y, -58f), false);
            float until = Time.realtimeSinceStartup + 8f;
            while (Time.realtimeSinceStartup < until) yield return null;
            Assert.Less(hero.transform.position.z, -62f, "the hero stays on the bank");
            Assert.Greater(hero.transform.position.y, -0.3f, "the hero did not fall into the moat");

            yield return WalkTo(new Vector3(0f, 0f, -66f), 15f);
            yield return WalkTo(new Vector3(0f, 0f, -56f), 15f);
            Assert.Less(Flat(hero.transform.position - new Vector3(0f, 0f, -56f)), 1.5f, "onto the bridge");
            Assert.Greater(FeetY(hero), 0.1f, "walking on the bridge deck");
            if (shots != null) yield return Shot(Path.Combine(shots, "play_bridge.png"));
            yield return WalkTo(new Vector3(0f, 0f, -38f), 20f);
            Assert.Less(Flat(hero.transform.position - new Vector3(0f, 0f, -38f)), 1.5f, "through the open gate into the courtyard");
            Assert.AreEqual("Zone_3_CastleCourtyard", SceneManager.GetActiveScene().name, "the gate no longer leads anywhere else");
            if (shots != null) yield return Shot(Path.Combine(shots, "play_inside_gate.png"));
        }

        private static IEnumerator StartInCourtyard(bool graveyardBeaten)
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
            if (graveyardBeaten) GameManager.Instance.MarkRewardClaimed("room:Courtyard_Graveyard");

            SceneLoader.Instance.LoadScene("Zone_3_CastleCourtyard", "Spawn_From_Forest");
            yield return Frames(2);
            yield return WaitForLoad();
            Assert.AreEqual("Zone_3_CastleCourtyard", SceneManager.GetActiveScene().name);
            StoryPanelUI.CloseIfOpen();
            // Batch frames are very short: give the hero game time to settle onto the ground
            float settle = Time.time + 1.5f;
            while (Time.time < settle) yield return null;
        }

        private static string ShotsDir()
        {
            string shots = Environment.GetEnvironmentVariable("GRAVEYARD_SHOTS_DIR");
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

        /// <summary>Gap between the hero's feet and the ground under them.</summary>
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
            // Let the camera settle and cut away the walls in front of the hero (batch frames are very short)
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
    }
}
