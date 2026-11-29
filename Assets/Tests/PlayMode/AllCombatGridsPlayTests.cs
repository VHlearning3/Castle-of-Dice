using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Text;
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
    /// Every fight in the game (Vili, 2026-10-11): each encounter in each zone, plus the Tower's mirror twin,
    /// is started and checked that nobody floats over or sinks into the grid, and that the walkable tiles lie
    /// on the floor. Writes a report of grid sizes. Set ALL_GRIDS_SHOTS to a folder for the report and a
    /// screenshot per fight, ALL_GRIDS_HERO to run one hero only (part of its asset name).
    /// </summary>
    [Category("Slow")] // over a minute: left out of the fast PlayMode run (Tools/run-tests.ps1 without -Full)
    public class AllCombatGridsPlayTests
    {
        private static readonly string[] SavedKeys = { TestSaveIsolation.Key, PauseMenuUI.MusicVolumeKey, PauseMenuUI.SfxVolumeKey };
        private readonly string[] backup = new string[3];
        private readonly bool[] had = new bool[3];

        public static readonly string[] Heroes = { "Character_Warrior_SirRoland", "Character_Mage_Elira", "Character_Rogue_Corvo" };

        private static readonly string[] Zones =
        {
            "Zone_1_VillageAndCellar", "Zone_2_ForestPath", "Zone_2.5_SecretForestPath", "Zone_3_CastleCourtyard",
            "Zone_4_Library", "Zone_5_CastleHall", "Zone_6_Tower", "Zone_7_ThroneRoom", "Zone_Tavern"
        };

        /// <summary>How far a fighter's feet may be from their tile's floor before they count as floating or sunk.</summary>
        private const float FeetTolerance = 0.15f;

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

        [UnityTest, Timeout(1800000)]
        public IEnumerator EveryFight_NobodyFloats([ValueSource(nameof(Heroes))] string hero)
        {
            string only = Environment.GetEnvironmentVariable("ALL_GRIDS_HERO");
            if (!string.IsNullOrEmpty(only) && !hero.Contains(only)) yield break;
            LogAssert.ignoreFailingMessages = true;
            string shots = Environment.GetEnvironmentVariable("ALL_GRIDS_SHOTS");
            bool takeShots = !string.IsNullOrEmpty(shots);
            if (takeShots) Directory.CreateDirectory(shots);

            var report = new StringBuilder();
            var failures = new List<string>();
            report.AppendLine($"== {hero}");
            yield return StartAdventure(hero);

            string zoneFilter = Environment.GetEnvironmentVariable("ALL_GRIDS_ZONE");
            foreach (string zone in Zones)
            {
                if (!string.IsNullOrEmpty(zoneFilter) && !zone.Contains(zoneFilter)) continue;
                yield return Travel(zone);
                List<string> rooms = RoomNames();
                if (rooms.Count == 0) report.AppendLine($"{zone}: no fights");
                for (int i = 0; i < rooms.Count; i++)
                {
                    if (i > 0) yield return Travel(zone);
                    DungeonRoomController room = FindRoom(rooms[i]);
                    if (room == null) { failures.Add($"{zone}/{rooms[i]}: room not found after reload"); continue; }
                    yield return StartRoom(room);
                    yield return Measure($"{zone} / {Label(room)}", room, report, failures, shots, takeShots);
                    yield return StopFight(room);
                }
            }

            // The Tower's secret mirror room opens once its challenge is done
            StoryFlags.Set(TowerChallenge.RunesSolvedFlag);
            StoryFlags.Set(TowerChallenge.GuardianDefeatedFlag);
            StoryFlags.Set(TowerChallenge.CompletedFlag);
            StoryFlags.Set(Economy.MirrorTwinQuest.WordSpokenFlag); // the elf's word opened the wall
            yield return Travel("Zone_6_Tower");
            MirrorTwinEncounter encounter = UnityEngine.Object.FindAnyObjectByType<MirrorTwinEncounter>();
            if (encounter == null)
            {
                failures.Add("Mirror room: no encounter");
            }
            else
            {
                Teleport(new Vector3(0f, Hero().transform.position.y, 25f), Quaternion.identity);
                yield return WaitForCombat(20f);
                DungeonRoomController room = null;
                foreach (DungeonRoomController r in UnityEngine.Object.FindObjectsByType<DungeonRoomController>(FindObjectsSortMode.None))
                    if (r.CurrentState == RoomState.CombatActive) room = r;
                yield return Measure("Zone_6_Tower / Mirror Twin", room, report, failures, shots, takeShots);
            }

            report.AppendLine(failures.Count == 0 ? "ALL OK" : "PROBLEMS:\n" + string.Join("\n", failures));
            if (takeShots) File.AppendAllText(Path.Combine(shots, "grids.txt"), report.ToString());
            Debug.Log(report.ToString());
            Assert.IsEmpty(failures, string.Join("\n", failures));
        }

        #region Fights

        private static List<string> RoomNames()
        {
            var names = new List<string>();
            foreach (DungeonRoomController r in UnityEngine.Object.FindObjectsByType<DungeonRoomController>(FindObjectsSortMode.None))
            {
                if (r.IsCleared || !r.generateGridOnCombat && r.GetComponentInChildren<GridManager>() == null && GridManager.Instance == null) continue;
                string path = PathOf(r.transform);
                if (!names.Contains(path)) names.Add(path);
            }
            names.Sort(StringComparer.Ordinal);
            return names;
        }

        private static DungeonRoomController FindRoom(string path)
        {
            foreach (DungeonRoomController r in UnityEngine.Object.FindObjectsByType<DungeonRoomController>(FindObjectsSortMode.None))
                if (PathOf(r.transform) == path) return r;
            return null;
        }

        private static string PathOf(Transform t) => t.parent == null ? t.name : PathOf(t.parent) + "/" + t.name;

        private static string Label(DungeonRoomController r)
        {
            string label = r.roomLocation;
            if (!string.IsNullOrEmpty(r.bossIdentifier)) label += " boss " + r.bossIdentifier;
            if (!string.IsNullOrEmpty(r.roomKey)) label += " [" + r.roomKey + "]";
            return label + " (" + r.name + ")";
        }

        private static IEnumerator StartRoom(DungeonRoomController room)
        {
            // Stand where the room is, as a hero walking in would
            Vector3 at = room.transform.position;
            Collider trigger = null;
            foreach (Collider c in room.GetComponentsInChildren<Collider>())
                if (c.isTrigger) { trigger = c; break; }
            if (trigger != null) at = trigger.bounds.center;
            if (FloorUnder(at + Vector3.up * 3f, out float y)) at.y = y;
            Teleport(at, Hero().transform.rotation);
            yield return Frames(5);

            room.BeginEncounter(Hero());
            yield return WaitForCombat(6f);
        }

        private static IEnumerator WaitForCombat(float seconds)
        {
            float until = Time.realtimeSinceStartup + seconds;
            while (Time.realtimeSinceStartup < until)
            {
                if (DialogueController.Instance != null && DialogueController.Instance.IsInDialogue) DialogueController.Instance.EndDialogue();
                if (TurnManager.Instance != null && TurnManager.Instance.IsCombatActive) break;
                yield return null;
            }
            yield return Frames(30);
        }

        private static IEnumerator StopFight(DungeonRoomController room)
        {
            if (TurnManager.Instance != null && TurnManager.Instance.IsCombatActive) TurnManager.Instance.EndCombat(false);
            yield return Frames(3);
            DefeatUIController defeat = UnityEngine.Object.FindAnyObjectByType<DefeatUIController>();
            if (defeat != null) defeat.Hide();
            if (room != null) room.ResetEncounter();
            PlayerUnit hero = UnityEngine.Object.FindAnyObjectByType<PlayerUnit>(FindObjectsInactive.Include);
            if (hero != null && !hero.IsAlive) hero.Revive();
            GameManager.Instance?.SetMode(GamePlayMode.Exploration);
            yield return Frames(3);
        }

        #endregion

        #region Measuring

        private static IEnumerator Measure(string label, DungeonRoomController room, StringBuilder report, List<string> failures, string shots, bool takeShots)
        {
            TurnManager turns = TurnManager.Instance;
            GridManager grid = GridManager.Instance;
            if (turns == null || !turns.IsCombatActive || grid == null)
            {
                report.AppendLine($"{label}: fight did not start");
                failures.Add($"{label}: fight did not start");
                yield break;
            }

            int open = 0, shut = 0, buried = 0, hanging = 0;
            foreach (GridTile tile in grid.GetComponentsInChildren<GridTile>())
            {
                if (!tile.IsWalkable) { shut++; continue; }
                open++;
                if (!FloorUnder(tile.transform.position + Vector3.up * 0.6f, out float floor)) continue;
                float dy = tile.transform.position.y - floor;
                if (dy < -0.03f) buried++;
                else if (dy > 0.35f) hanging++;
            }

            string line = $"{label}: grid {grid.Width}x{grid.Height} (tile {grid.TileSize:F1} m, {grid.Width * grid.TileSize:F0} x {grid.Height * grid.TileSize:F0} m), open {open}, blocked {shut}";
            if (buried > 0 || hanging > 0) line += $", tiles under floor {buried}, tiles in air {hanging}";
            report.AppendLine(line);

            foreach (CombatUnit unit in turns.ActiveUnits)
            {
                if (unit == null || !unit.gameObject.activeInHierarchy) continue;
                GridTile tile = unit.CurrentTile;
                if (tile == null) { report.AppendLine($"   {unit.UnitName}: no tile"); continue; }
                // The real floor under the unit (the tile lies 0.05 above it)
                float tileFloor = FloorUnder(tile.transform.position + Vector3.up * 0.6f, out float under) ? under : tile.transform.position.y - 0.05f;
                float feet = FeetY(unit.gameObject);
                float gap = feet - tileFloor;
                string verdict = gap > FeetTolerance ? "FLOATS" : gap < -FeetTolerance - 0.1f ? "SUNK" : "ok";
                report.AppendLine($"   {unit.UnitName}: feet {gap:+0.00;-0.00} m from the floor ({verdict}); pivot {unit.transform.position.y - tileFloor:+0.00;-0.00}, tile {tile.transform.position.y - tileFloor:+0.00;-0.00}");
                if (verdict != "ok") failures.Add($"{label}: {unit.UnitName} {verdict} {gap:+0.00;-0.00} m");
            }
            if (buried > 3) failures.Add($"{label}: {buried} open tiles under the floor");
            if (hanging > 3) failures.Add($"{label}: {hanging} open tiles in the air");

            if (takeShots)
            {
                string file = label.Replace(" / ", "_").Replace(' ', '_').Replace("(", "").Replace(")", "").Replace("[", "").Replace("]", "");
                yield return Shot(GameCamera(), System.IO.Path.Combine(shots, $"{Short(Hero())}_{file}.png"));

                // A low side view of each fighter's feet on their tile
                if (!string.IsNullOrEmpty(Environment.GetEnvironmentVariable("ALL_GRIDS_CLOSEUPS")))
                {
                    var camObj = new GameObject("FeetCamera");
                    Camera cam = camObj.AddComponent<Camera>();
                    cam.fieldOfView = 35f;
                    int n = 0;
                    foreach (CombatUnit unit in turns.ActiveUnits)
                    {
                        if (unit == null || !unit.gameObject.activeInHierarchy) continue;
                        Vector3 at = unit.transform.position;
                        if (unit.CurrentTile != null) at.y = unit.CurrentTile.transform.position.y;
                        Vector3 side = Vector3.Cross(Vector3.up, unit.transform.forward).normalized;
                        camObj.transform.position = at + side * 4.5f + unit.transform.forward * 1.5f + Vector3.up * 0.9f;
                        camObj.transform.LookAt(at + Vector3.up * 0.7f);
                        yield return Shot(cam, System.IO.Path.Combine(shots, $"{Short(Hero())}_{file}_feet{n++}.png"));
                    }
                    UnityEngine.Object.Destroy(camObj);
                }
            }
        }

        /// <summary>The first solid floor under <paramref name="from"/>: skips triggers, units, grid tiles and roofs.</summary>
        private static bool FloorUnder(Vector3 from, out float y)
        {
            RaycastHit[] hits = Physics.RaycastAll(from, Vector3.down, 30f, ~0, QueryTriggerInteraction.Ignore);
            Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));
            foreach (RaycastHit h in hits)
            {
                if (h.collider.GetComponentInParent<CombatUnit>() != null) continue;
                if (h.collider.GetComponentInParent<GridTile>() != null) continue;
                if (h.collider.GetComponentInParent<VillageNPC>() != null) continue;
                if (h.collider.GetComponent<ClickThrough>() != null) continue;
                if (h.normal.y < 0.7f) continue;
                y = h.point.y;
                return true;
            }
            y = 0f;
            return false;
        }

        private static float FeetY(GameObject root)
        {
            bool any = false;
            float min = 0f;
            var mesh = new Mesh();
            var verts = new List<Vector3>();
            foreach (SkinnedMeshRenderer smr in root.GetComponentsInChildren<SkinnedMeshRenderer>())
            {
                if (!smr.enabled || !smr.gameObject.activeInHierarchy) continue;
                smr.BakeMesh(mesh, true);
                mesh.GetVertices(verts);
                Matrix4x4 m = smr.transform.localToWorldMatrix;
                foreach (Vector3 v in verts)
                {
                    float wy = m.MultiplyPoint3x4(v).y;
                    if (!any || wy < min) { min = wy; any = true; }
                }
            }
            UnityEngine.Object.Destroy(mesh);
            if (any) return min;
            foreach (MeshRenderer r in root.GetComponentsInChildren<MeshRenderer>())
            {
                if (!r.enabled) continue;
                if (!any || r.bounds.min.y < min) { min = r.bounds.min.y; any = true; }
            }
            return any ? min : root.transform.position.y;
        }

        #endregion

        #region Helpers

        private static IEnumerator StartAdventure(string hero)
        {
            SceneManager.LoadScene(TavernEntrance.VillageSceneName);
            yield return Frames(10);
            MainMenuController menu = MainMenuController.Instance ?? UnityEngine.Object.FindAnyObjectByType<MainMenuController>(FindObjectsInactive.Include);
            Assert.IsNotNull(menu, "main menu");
#if UNITY_EDITOR
            CharacterClassSO cls = UnityEditor.AssetDatabase.LoadAssetAtPath<CharacterClassSO>($"Assets/Data/{hero}.asset");
#else
            CharacterClassSO cls = null;
#endif
            menu.SelectCharacterClass(cls);
            yield return WaitForLoad();
            StoryPanelUI.CloseIfOpen();
            yield return null;
        }

        private static IEnumerator Travel(string scene)
        {
            StoryPanelUI.CloseIfOpen();
            GameManager.Instance?.SetMode(GamePlayMode.Exploration);
            if (SceneLoader.Instance != null) SceneLoader.Instance.LoadScene(scene);
            else SceneManager.LoadScene(scene);
            yield return Frames(2);
            yield return WaitForLoad();
            StoryPanelUI.CloseIfOpen();
            yield return Frames(5);
        }

        private static IEnumerator WaitForLoad()
        {
            float until = Time.realtimeSinceStartup + 30f;
            while (SceneLoader.Instance != null && SceneLoader.Instance.IsLoading && Time.realtimeSinceStartup < until) yield return null;
            yield return Frames(10);
        }

        private static PlayerUnit Hero() => UnityEngine.Object.FindAnyObjectByType<PlayerUnit>();

        private static string Short(PlayerUnit hero)
        {
            if (hero == null || hero.CharacterClass == null) return "Hero";
            string n = hero.CharacterClass.name;
            return n.Substring(n.LastIndexOf('_') + 1);
        }

        private static Camera GameCamera()
        {
            CameraFollow follow = UnityEngine.Object.FindAnyObjectByType<CameraFollow>();
            return follow != null ? follow.GetComponent<Camera>() : Camera.main;
        }

        private static void Teleport(Vector3 position, Quaternion rotation)
        {
            PlayerExplorationMovement move = Hero().GetComponent<PlayerExplorationMovement>();
            if (move != null) move.TeleportTo(position, rotation);
            else Hero().transform.position = position;
        }

        private static IEnumerator Shot(Camera cam, string file)
        {
            yield return null;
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

        private static IEnumerator Frames(int count)
        {
            for (int i = 0; i < count; i++) yield return null;
        }

        #endregion
    }
}
