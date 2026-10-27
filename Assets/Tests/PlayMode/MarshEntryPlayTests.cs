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
    /// Blackfen Marsh entered the way a player does (Vili 2026-10-27: "the player fell into the void"): Sylvaine walks
    /// by click-to-move from the Forest's village gate to the marsh gate, the marsh loads, and she walks around the marsh
    /// by clicks; she must stay on the ground the whole time. With MARSH_SHOTS_DIR set, saves screenshots.
    /// </summary>
    public class MarshEntryPlayTests
    {
        private const string SaveKey = "CastleOfDice_SaveData";
        private string saveBackup;
        private string shots;

        [SetUp]
        public void Backup()
        {
            saveBackup = PlayerPrefs.HasKey(SaveKey) ? PlayerPrefs.GetString(SaveKey) : null;
            shots = Environment.GetEnvironmentVariable("MARSH_SHOTS_DIR");
            if (!string.IsNullOrEmpty(shots)) Directory.CreateDirectory(shots);
        }

        [TearDown]
        public void Restore()
        {
            if (saveBackup != null) PlayerPrefs.SetString(SaveKey, saveBackup);
            else PlayerPrefs.DeleteKey(SaveKey);
            PlayerPrefs.Save();
        }

        [UnityTest, Timeout(600000)]
        public IEnumerator WalkingThroughTheForestGate_StaysOnTheMarshGround()
        {
            LogAssert.ignoreFailingMessages = true;
            SceneManager.LoadScene("Zone_1_VillageAndCellar");
            for (int i = 0; i < 10; i++) yield return null;
            MainMenuController menu = MainMenuController.Instance ?? UnityEngine.Object.FindAnyObjectByType<MainMenuController>(FindObjectsInactive.Include);
#if UNITY_EDITOR
            CharacterClassSO cls = UnityEditor.AssetDatabase.LoadAssetAtPath<CharacterClassSO>("Assets/Data/Character_Rogue_Corvo.asset");
#else
            CharacterClassSO cls = null;
#endif
            menu.SelectCharacterClass(cls);
            yield return WaitForLoad();
            StoryPanelUI.CloseIfOpen();

            SceneLoader.Instance.LoadScene(VargraveZones.ForestScene, "Spawn_From_Village");
            yield return WaitForLoad();
            StoryPanelUI.CloseIfOpen();

            GameObject gate = GameObject.Find(VargraveRuntime.MarshGateName);
            Assert.IsNotNull(gate, "The Forest has its marsh gate.");
            PlayerUnit hero = Hero();
            // the signpost where the trail leaves the forest road, then the gate with its lanterns
            Teleport(hero, new Vector3(-1f, 1f, -44f));
            yield return new WaitForSecondsRealtime(2f);
            yield return Shot("forest_signpost");
            Teleport(hero, gate.transform.position + new Vector3(7f, 1f, -3f));
            yield return new WaitForSecondsRealtime(2f);
            yield return Shot("forest_marsh_gate");
            // start on the open ground 14 m east of the gate and click on the gate
            Teleport(hero, gate.transform.position + new Vector3(14f, 1f, 0f));
            yield return new WaitForSecondsRealtime(1.5f);
            yield return Shot("forest_gate_approach");
            PlayerExplorationMovement move = hero.GetComponent<PlayerExplorationMovement>();
            DoorTeleporter door = gate.GetComponentInChildren<DoorTeleporter>();
            Assert.IsTrue(move.MoveTo(door.transform.position), "A path leads to the gate.");
            float until = Time.realtimeSinceStartup + 25f;
            while (Time.realtimeSinceStartup < until && SceneManager.GetActiveScene().name != VargraveZones.SwampScene) yield return null;
            Assert.AreEqual(VargraveZones.SwampScene, SceneManager.GetActiveScene().name, "Walking into the gate opens the marsh.");
            yield return WaitForLoad();
            StoryPanelUI.CloseIfOpen();

            hero = Hero();
            move = hero.GetComponent<PlayerExplorationMovement>();
            float minY = hero.transform.position.y;
            Debug.Log("[MarshEntry] arrived at " + hero.transform.position);
            for (float t = 0; t < 3f; t += Time.unscaledDeltaTime) { minY = Mathf.Min(minY, hero.transform.position.y); yield return null; }
            yield return Shot("marsh_arrival");
            Assert.Greater(minY, -2f, "Standing still after arriving, the hero stays on the ground.");

            // every spot of the marsh's ground answers a click from above: none falls through to the safety floor
            int holes = 0, probes = 0;
            for (float x = -40f; x <= 40f; x += 4f)
            {
                for (float z = -40f; z <= 40f; z += 4f)
                {
                    probes++;
                    if (!Physics.Raycast(new Vector3(x, 40f, z), Vector3.down, out RaycastHit hit, 80f, ~(1 << 2), QueryTriggerInteraction.Ignore)
                        || hit.collider.name == "Safety_Floor") holes++;
                }
            }
            Debug.Log($"[MarshEntry] ground probes {probes}, holes {holes}");
            Assert.AreEqual(0, holes, "The marsh ground has no gaps a click or the hero could fall through.");

            // the pumpkin field's fight would stop the walk: keep it out of the way, then click-walk across the pond
            foreach (DungeonRoomController room in UnityEngine.Object.FindObjectsByType<DungeonRoomController>(FindObjectsSortMode.None))
            {
                foreach (Collider c in room.GetComponents<Collider>()) c.enabled = false;
            }
            Teleport(hero, GameObject.Find(VargraveZones.SpawnMarshFromManor).transform.position);
            yield return new WaitForSecondsRealtime(1f);
            var pondPoints = new[] { new Vector3(15f, 0f, -3f), new Vector3(30f, 0f, -6f), new Vector3(-12f, 0f, -6f) };
            for (int i = 0; i < pondPoints.Length; i++)
            {
                bool walking = move.MoveTo(pondPoints[i]);
                Debug.Log($"[MarshEntry] wade to {pondPoints[i]}: {walking}");
                until = Time.realtimeSinceStartup + 15f;
                yield return new WaitForSecondsRealtime(0.5f);
                while (Time.realtimeSinceStartup < until && move.IsMoving) { minY = Mathf.Min(minY, hero.transform.position.y); yield return null; }
                Debug.Log($"[MarshEntry] waded to {hero.transform.position}, lowest y so far {minY}");
                Assert.Greater(minY, -2f, "Wading across the pond the hero stays on the ground.");
            }
            yield return Shot("marsh_in_the_pond");
            if (MapUI() != null)
            {
                MapUI().ShowMap();
                yield return new WaitForSecondsRealtime(1f);
                yield return Shot("marsh_map");
                MapUI().CloseMap();
            }

            // click-walk to Granny's hut, the ferry and back to the forest gate
            foreach (string target in new[] { "NPC_Granny_Bramble", "Door_Marsh_Ferry", "Door_Marsh_Forest" })
            {
                GameObject goal = GameObject.Find(target);
                Assert.IsNotNull(goal, target);
                Vector3 p = goal.transform.position + goal.transform.forward * 2.5f;
                bool walking = move.MoveTo(p);
                Debug.Log($"[MarshEntry] walk to {target} {p}: {walking}");
                until = Time.realtimeSinceStartup + 20f;
                yield return new WaitForSecondsRealtime(0.5f);
                while (Time.realtimeSinceStartup < until && move != null && move.IsMoving)
                {
                    // the forest gate loads another zone with its own hero: stop measuring this one
                    if (hero == null || SceneManager.GetActiveScene().name != VargraveZones.SwampScene) break;
                    minY = Mathf.Min(minY, hero.transform.position.y);
                    if (TurnManager.Instance != null && TurnManager.Instance.IsCombatActive) TurnManager.Instance.EndCombat(false);
                    yield return null;
                }
                if (hero == null || SceneManager.GetActiveScene().name != VargraveZones.SwampScene)
                {
                    yield return WaitForLoad();
                    Assert.AreEqual(VargraveZones.ForestScene, SceneManager.GetActiveScene().name, "The marsh's south gate leads back to the woods.");
                    yield return Shot("forest_back_from_marsh");
                    break;
                }
                Debug.Log($"[MarshEntry] reached {hero.transform.position}, lowest y so far {minY}");
                yield return Shot("marsh_walk_" + target);
                Assert.Greater(minY, -2f, "Walking to " + target + " the hero stays on the ground.");
            }
        }

        private static DungeonMapUIController MapUI() => UnityEngine.Object.FindAnyObjectByType<DungeonMapUIController>(FindObjectsInactive.Include);

        private static PlayerUnit Hero() => PlayerHUD.FindHero() ?? UnityEngine.Object.FindAnyObjectByType<PlayerUnit>();

        private static void Teleport(PlayerUnit hero, Vector3 pos)
        {
            CharacterController cc = hero.GetComponent<CharacterController>();
            if (cc != null) cc.enabled = false;
            hero.transform.position = pos;
            Physics.SyncTransforms();
            if (cc != null) cc.enabled = true;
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
            var switched = new System.Collections.Generic.List<Canvas>();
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
