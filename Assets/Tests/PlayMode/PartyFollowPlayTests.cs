using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.AI;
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
    /// Party phase 2 (Vili, 2026-11-29): Sir Roland leads, Elisa and Sylvaine appear beside him in the village,
    /// follow his click-walks, come along to the Whispering Woods and the Great Hall, and walk with him up to the
    /// Hall's doors without opening any. With PARTY_SHOTS_DIR set, saves screenshots.
    /// </summary>
    public class PartyFollowPlayTests
    {
        private const string SaveKey = "CastleOfDice_SaveData";
        private const float NearLeader = 5f;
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

        [UnityTest, Timeout(600000)]
        public IEnumerator Companions_FollowTheLeader_ThroughTheVillageWoodsAndHall()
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
            yield return new WaitForSecondsRealtime(2f);

            // 1. The village: Roland leads, the other two stand beside him
            PlayerUnit leader = Party.Leader;
            Assert.IsNotNull(leader);
            Assert.IsFalse(leader.IsCompanion, "the scene's hero leads");
            Assert.AreEqual(CharacterClassType.Warrior, leader.CharacterClass.ClassType);
            AssertCompanionsNear(leader, "in the village at the start");
            CameraFollow cam = UnityEngine.Object.FindAnyObjectByType<CameraFollow>();
            Assert.AreSame(leader.transform, cam.Target, "the camera follows the leader");
            yield return Shot("village_start");

            // 2. A click-walk across the village green: the companions keep up
            yield return WalkLeader(leader, 12f, "village");
            AssertCompanionsNear(leader, "after a village walk");
            yield return Shot("village_after_walk");

            // Until the whole party fights (phase 4), the companions step aside during a fight and come back after it
            GameManager.Instance.SetMode(GamePlayMode.Combat);
            yield return null;
            Assert.AreEqual(0, ShownCompanions(), "companions hide during a fight");
            Assert.AreSame(leader, Party.Leader);
            GameManager.Instance.SetMode(GamePlayMode.Exploration);
            yield return new WaitForSecondsRealtime(1f);
            Assert.AreEqual(2, ShownCompanions(), "companions return after the fight");
            AssertCompanionsNear(leader, "after a fight");

            // 3. The woods
            SceneLoader.Instance.LoadScene("Zone_2_ForestPath", "Spawn_From_Village");
            yield return WaitForLoad();
            StoryPanelUI.CloseIfOpen();
            yield return new WaitForSecondsRealtime(2f);
            leader = Party.Leader;
            Assert.AreEqual("Zone_2_ForestPath", SceneManager.GetActiveScene().name);
            DisableFights();
            AssertCompanionsNear(leader, "arriving in the woods");
            yield return Shot("forest_arrival");
            yield return WalkLeader(leader, 10f, "forest");
            AssertCompanionsNear(leader, "after a forest walk");
            yield return Shot("forest_after_walk");

            // 4. The Great Hall: walk up to every door, stopping short of it; no companion opens one
            SceneLoader.Instance.LoadScene("Zone_5_CastleHall", "Spawn_From_Courtyard");
            yield return WaitForLoad();
            StoryPanelUI.CloseIfOpen();
            yield return new WaitForSecondsRealtime(2f);
            leader = Party.Leader;
            Assert.AreEqual("Zone_5_CastleHall", SceneManager.GetActiveScene().name);
            DisableFights();
            AssertCompanionsNear(leader, "arriving in the Great Hall");
            yield return Shot("hall_arrival");

            Vector3 hallCentre = leader.transform.position;
            DoorTeleporter[] doors = UnityEngine.Object.FindObjectsByType<DoorTeleporter>(FindObjectsSortMode.None);
            Assert.Greater(doors.Length, 0, "the hall has doors");
            int visited = 0;
            foreach (DoorTeleporter door in doors)
            {
                if (door == null) continue;
                Vector3 toCentre = hallCentre - door.transform.position;
                toCentre.y = 0f;
                if (toCentre.sqrMagnitude < 1f) continue;
                Vector3 goal = door.transform.position + toCentre.normalized * 5f;
                if (!NavMesh.SamplePosition(goal, out NavMeshHit hit, 3f, NavMesh.AllAreas) && !RuntimeNavMesh.EnsureCovers(leader.transform.position, goal, leader.transform)) continue;

                PlayerExplorationMovement move = leader.GetComponent<PlayerExplorationMovement>();
                move.MoveTo(goal);
                float until = Time.realtimeSinceStartup + 20f;
                yield return new WaitForSecondsRealtime(0.5f);
                while (Time.realtimeSinceStartup < until && move.IsMoving)
                {
                    if (TurnManager.Instance != null && TurnManager.Instance.IsCombatActive) TurnManager.Instance.EndCombat(false);
                    yield return null;
                }
                yield return new WaitForSecondsRealtime(2.5f);
                Assert.AreEqual("Zone_5_CastleHall", SceneManager.GetActiveScene().name, "no companion walked through " + door.name);
                AssertCompanionsNear(leader, "beside the leader at " + door.name);
                visited++;
            }
            Debug.Log($"[PartyFollow] walked to {visited} of {doors.Length} hall doors");
            Assert.Greater(visited, 0, "the party walked to at least one hall door");
            yield return Shot("hall_by_a_door");
        }

        // Fights would stop the walks; this test is about following, so the encounter triggers are switched off
        private static void DisableFights()
        {
            foreach (DungeonRoomController room in UnityEngine.Object.FindObjectsByType<DungeonRoomController>(FindObjectsSortMode.None))
            {
                foreach (Collider c in room.GetComponents<Collider>()) c.enabled = false;
            }
        }

        private static int ShownCompanions()
        {
            var heroes = new List<PlayerUnit>();
            Party.GetRegistered(heroes);
            int shown = 0;
            foreach (PlayerUnit hero in heroes)
            {
                if (hero != null && hero.IsCompanion && hero.gameObject.activeInHierarchy) shown++;
            }
            return shown;
        }

        private static void AssertCompanionsNear(PlayerUnit leader, string where)
        {
            var heroes = new List<PlayerUnit>();
            Party.GetRegistered(heroes);
            var types = new List<CharacterClassType>();
            foreach (PlayerUnit hero in heroes)
            {
                if (hero == null || !hero.IsCompanion || !hero.gameObject.activeInHierarchy) continue;
                types.Add(hero.CharacterClass.ClassType);
                Vector3 d = hero.transform.position - leader.transform.position;
                float flat = new Vector2(d.x, d.z).magnitude;
                Debug.Log($"[PartyFollow] {where}: {hero.UnitName} {flat:F1} m from {leader.UnitName}, dy {d.y:F2}");
                Assert.Less(flat, NearLeader, $"{hero.UnitName} stays near the leader {where}");
                Assert.Less(Mathf.Abs(d.y), 2f, $"{hero.UnitName} stands on the leader's floor {where}");
                Assert.AreNotSame(PlayerDataSO.Session, hero.OwnProgression, "a companion keeps its own progression");
            }
            types.Sort();
            Assert.AreEqual(new[] { CharacterClassType.Mage, CharacterClassType.Rogue }, types, "Elisa and Sylvaine travel with Roland " + where);
        }

        private static IEnumerator WalkLeader(PlayerUnit leader, float distance, string label)
        {
            PlayerExplorationMovement move = leader.GetComponent<PlayerExplorationMovement>();
            Vector3 start = leader.transform.position;
            Vector3[] dirs = { leader.transform.forward, -leader.transform.forward, leader.transform.right, -leader.transform.right };
            bool walking = false;
            foreach (Vector3 dir in dirs)
            {
                Vector3 goal = start + new Vector3(dir.x, 0f, dir.z).normalized * distance;
                if (!RuntimeNavMesh.EnsureCovers(start, goal, leader.transform)) continue;
                if (!NavMesh.SamplePosition(goal, out NavMeshHit hit, 2f, NavMesh.AllAreas)) continue;
                walking = move.MoveTo(hit.position);
                if (walking) break;
            }
            Assert.IsTrue(walking, "the leader can walk somewhere in the " + label);
            float until = Time.realtimeSinceStartup + 20f;
            yield return new WaitForSecondsRealtime(0.5f);
            while (Time.realtimeSinceStartup < until && move.IsMoving)
            {
                if (TurnManager.Instance != null && TurnManager.Instance.IsCombatActive) TurnManager.Instance.EndCombat(false);
                yield return null;
            }
            Debug.Log($"[PartyFollow] {label}: leader walked {Vector3.Distance(start, leader.transform.position):F1} m");
            yield return new WaitForSecondsRealtime(3f);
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
