using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using CastleOfTheD20.Combat;
using CastleOfTheD20.World;

namespace CastleOfTheD20.Editor
{
    /// <summary>
    /// Adds one optional fight to each zone of the map expansion (Vili 2026-12-03), using the enemy prefabs of
    /// <see cref="EnemiesV2Setup"/> (Resources/Enemies):
    /// <list type="bullet">
    /// <item><c>Zone_13_Elderwood</c>: the Moonfang Wolf and 2 Thornlings (roomKey <c>ElderwoodMoonfang</c>).</item>
    /// <item><c>Zone_14_IronridgeMine</c>: 2 Dead Miners and a Cave Bat Swarm (<c>IronridgeDeadMiners</c>).</item>
    /// <item><c>Zone_15_ArchiveCellars</c>: a Pact Acolyte and 2 Bound Tomes (<c>ArchiveCellarsPact</c>).</item>
    /// <item><c>Zone_16_SmugglersGrotto</c>: 2 Smuggler Cutthroats and a Powderman (<c>SmugglersGrottoCrew</c>).</item>
    /// </list>
    /// How to run (after merging the branch that holds those scenes, editor closed):
    /// <c>Unity.exe -batchmode -quit -projectPath &lt;worktree&gt; -executeMethod CastleOfTheD20.Editor.MapExpansionEncounters.Apply</c>
    /// (or <c>ApplyAndShots</c> to also render each fight to D:\Unity\_shots\2026-12-03_enemies\encounters).
    ///
    /// What it does to a scene: it adds ONE root object, <c>Encounters_&lt;Zone&gt;</c> (replaced on a rerun), with a
    /// trigger box + DungeonRoomController and the enemies as prefab instances standing in plain sight, so the fight
    /// can be seen and walked round. Nothing else in the scene is touched. A scene that is missing is skipped, and so
    /// is a zone where no open spot is found (a warning is logged; nothing is saved).
    ///
    /// Where the fight goes: a named anchor <c>Encounter_Anchor</c> (or <c>Anchor_Encounter</c>) in the scene wins.
    /// Otherwise it starts from a preferred point for that zone and searches outwards (2 m steps, up to 18 m) for the
    /// nearest open spot: level ground under a 4.5 m ring, nothing solid standing on it, the same floor as the zone's
    /// arrival point, and at least 8 m from every spawn point, door, quest station and chest.
    /// </summary>
    public static class MapExpansionEncounters
    {
        public const string RootPrefix = "Encounters_";
        private const string ShotsDir = @"D:\Unity\_shots\2026-12-03_enemies\encounters";

        public class Plan
        {
            public string Scene;
            public string Location;
            public string RoomKey;
            public Vector3 Preferred;
            public string FloorAnchor;
            public string[] Enemies;
            public int Grid = 10;
            /// <summary>A hand-picked spot used when the scene has no Encounter_Anchor (the search found none in the mine and the cellars).</summary>
            public Vector3? Fixed;
        }

        public static readonly Plan[] Plans =
        {
            new Plan { Scene = "Zone_13_Elderwood", Location = "Elderwood", RoomKey = "ElderwoodMoonfang", Preferred = new Vector3(22f, 0f, -6f),
                FloorAnchor = "Spawn_Elderwood_From_Forest", Grid = 12,
                Enemies = new[] { EnemyTactics.MoonfangWolf, EnemyTactics.Thornling, EnemyTactics.Thornling } },
            new Plan { Scene = "Zone_14_IronridgeMine", Location = "IronridgeMine", RoomKey = "IronridgeDeadMiners", Preferred = new Vector3(8f, 0f, -8f),
                FloorAnchor = "Spawn_Mine_From_Elderwood", Fixed = new Vector3(-9f, 0f, -4f), // west yard, between the rails and the arrival path
                Enemies = new[] { EnemyTactics.DeadMiner, EnemyTactics.DeadMiner, EnemyTactics.CaveBatSwarm } },
            new Plan { Scene = "Zone_15_ArchiveCellars", Location = "ArchiveCellars", RoomKey = "ArchiveCellarsPact", Preferred = new Vector3(10.5f, 0f, -8f),
                FloorAnchor = "Spawn_Cellars_From_Library", Fixed = new Vector3(0f, 0f, -3.5f), // the hall left free for a fight
                Enemies = new[] { EnemyTactics.PactAcolyte, EnemyTactics.BoundTome, EnemyTactics.BoundTome } },
            new Plan { Scene = "Zone_16_SmugglersGrotto", Location = "SmugglersGrotto", RoomKey = "SmugglersGrottoCrew", Preferred = new Vector3(5f, 0f, 5f),
                FloorAnchor = "Spawn_Grotto_From_Marsh",
                Enemies = new[] { EnemyTactics.SmugglerCutthroat, EnemyTactics.SmugglerCutthroat, EnemyTactics.SmugglerPowderman } },
        };

        // Things an optional fight must keep away from
        private static readonly string[] KeepClearOf = { "Spawn_", "Door_", "Station_", "ChestSpot", "_Chest", "_Quest", "SavePoint", "Altar" };
        private const float KeepClearDistance = 8f;
        private const float RingRadius = 4.5f;
        private const float MaxSearch = 18f;

        public static string ScenePath(string scene) => "Assets/Scenes/" + scene + ".unity";

        /// <summary>Adds (or replaces) the fight in every expansion scene that exists. Returns how many scenes were changed.</summary>
        public static int Apply()
        {
            return Run(false);
        }

        /// <summary><see cref="Apply"/>, then a picture of each fight from the game camera's angle.</summary>
        public static int ApplyAndShots()
        {
            return Run(true);
        }

        private static int Run(bool shots)
        {
            int changed = 0;
            foreach (Plan plan in Plans)
            {
                if (!File.Exists(ScenePath(plan.Scene)))
                {
                    Debug.Log($"[MapExpansionEncounters] {plan.Scene} is not in this project: skipped.");
                    continue;
                }
                foreach (string enemy in plan.Enemies)
                {
                    if (AssetDatabase.LoadAssetAtPath<GameObject>(EnemiesV2Setup.PathOf(enemy)) == null)
                        throw new Exception($"Missing enemy prefab {EnemiesV2Setup.PathOf(enemy)}: run EnemiesV2Setup.BuildAll first.");
                }

                Scene scene = EditorSceneManager.OpenScene(ScenePath(plan.Scene), OpenSceneMode.Single);
                Physics.SyncTransforms();
                GameObject root = Build(scene, plan);
                if (root == null) continue;
                EditorSceneManager.MarkSceneDirty(scene);
                EditorSceneManager.SaveScene(scene);
                changed++;
                if (shots) Shot(root, plan);
            }
            Debug.Log($"[MapExpansionEncounters] Fights added to {changed} scene(s).");
            return changed;
        }

        /// <summary>
        /// Builds the fight in an open scene (not saved here): removes this class's old root, finds the spot and adds
        /// the new root. Returns null when no open spot was found.
        /// </summary>
        public static GameObject Build(Scene scene, Plan plan)
        {
            string rootName = RootPrefix + plan.Scene;
            foreach (GameObject go in scene.GetRootGameObjects())
            {
                if (go.name == rootName) UnityEngine.Object.DestroyImmediate(go);
            }
            Physics.SyncTransforms();

            if (!TryFindSpot(scene, plan, out Vector3 spot, out Vector3 arrival))
            {
                Debug.LogWarning($"[MapExpansionEncounters] {plan.Scene}: no open spot within {MaxSearch} m of {plan.Preferred}. " +
                                 "Add an empty object named Encounter_Anchor where the fight should stand and run again.");
                return null;
            }

            var root = new GameObject(rootName);
            SceneManager.MoveGameObjectToScene(root, scene);

            var fight = new GameObject("Fight_" + plan.RoomKey);
            fight.transform.SetParent(root.transform, false);
            Vector3 triggerSize = new Vector3(9f, 5f, 9f);
            fight.transform.position = spot + Vector3.up * triggerSize.y * 0.5f;
            BoxCollider box = fight.AddComponent<BoxCollider>();
            box.isTrigger = true;
            box.size = triggerSize;

            var enemies = new List<GameObject>();
            Vector3 toHero = arrival - spot;
            toHero.y = 0f;
            Quaternion facing = toHero.sqrMagnitude > 0.01f ? Quaternion.LookRotation(toHero) : Quaternion.identity;
            for (int i = 0; i < plan.Enemies.Length; i++)
            {
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(EnemiesV2Setup.PathOf(plan.Enemies[i]));
                var enemy = (GameObject)PrefabUtility.InstantiatePrefab(prefab, scene);
                enemy.name = plan.RoomKey + "_" + plan.Enemies[i].Replace("Enemy_", "") + "_" + (char)('A' + i);
                // the leader in the middle, the others a step back on either side
                Vector3 local = i == 0 ? Vector3.zero : new Vector3(i % 2 == 1 ? -2.6f : 2.6f, 0f, -1.4f - 0.6f * (i / 2));
                Vector3 pos = spot + facing * local;
                pos.y = GroundAt(pos, spot.y + 6f, out _, out _);
                CapsuleCollider col = enemy.GetComponent<CapsuleCollider>();
                enemy.transform.SetPositionAndRotation(pos + Vector3.up * (col != null ? col.height * 0.5f : 1f), facing);
                enemy.transform.SetParent(fight.transform, true);
                enemies.Add(enemy);
            }

            DungeonRoomController room = fight.AddComponent<DungeonRoomController>();
            room.roomLocation = plan.Location;
            room.roomKey = plan.RoomKey;
            room.bossIdentifier = "";
            room.roomEnemies = enemies;
            room.exitBarriers = new List<GameObject>();
            room.showEnemiesBeforeFight = true;
            room.maxEnemiesInFight = enemies.Count;
            room.generateGridOnCombat = true;
            room.gridWidth = plan.Grid;
            room.gridHeight = plan.Grid;
            room.gridTileSize = 1.6f;
            room.fitGridAroundPlayer = true;
            EditorUtility.SetDirty(room);
            Debug.Log($"[MapExpansionEncounters] {plan.Scene}: {plan.RoomKey} at {spot} ({enemies.Count} enemies), facing the arrival at {arrival}.");
            return root;
        }

        #region Finding an open spot

        /// <summary>The fight's spot: the scene's Encounter_Anchor, or the open spot nearest to the plan's preferred point.</summary>
        public static bool TryFindSpot(Scene scene, Plan plan, out Vector3 spot, out Vector3 arrival)
        {
            var keepClear = new List<Vector3>();
            Transform anchor = null;
            Transform floor = null;
            foreach (GameObject rootGo in scene.GetRootGameObjects())
            {
                foreach (Transform t in rootGo.GetComponentsInChildren<Transform>(true))
                {
                    string n = t.name;
                    if (n == "Encounter_Anchor" || n == "Anchor_Encounter") anchor = t;
                    if (n == plan.FloorAnchor) floor = t;
                    for (int i = 0; i < KeepClearOf.Length; i++)
                    {
                        if (n.IndexOf(KeepClearOf[i], StringComparison.OrdinalIgnoreCase) >= 0) { keepClear.Add(t.position); break; }
                    }
                }
            }
            arrival = floor != null ? floor.position : plan.Preferred + new Vector3(0f, 0f, -10f);
            float floorY = floor != null ? GroundAt(floor.position, floor.position.y + 3f, out _, out _) : 0f;

            if (anchor == null && plan.Fixed.HasValue)
            {
                spot = plan.Fixed.Value;
                spot.y = GroundAt(spot, floorY + 4f, out _, out _);
                return true;
            }
            if (anchor != null)
            {
                spot = anchor.position;
                spot.y = GroundAt(spot, spot.y + 4f, out _, out _);
                return true;
            }

            Vector3 preferred = plan.Preferred;
            for (float radius = 0f; radius <= MaxSearch; radius += 2f)
            {
                int steps = radius < 0.1f ? 1 : Mathf.CeilToInt(radius * 2f * Mathf.PI / 2f);
                for (int s = 0; s < steps; s++)
                {
                    float a = steps == 1 ? 0f : s * Mathf.PI * 2f / steps;
                    Vector3 c = preferred + new Vector3(Mathf.Cos(a) * radius, 0f, Mathf.Sin(a) * radius);
                    if (IsOpen(c, floorY, keepClear, out float y))
                    {
                        spot = new Vector3(c.x, y, c.z);
                        return true;
                    }
                }
            }
            spot = preferred;
            return false;
        }

        /// <summary>Level, empty ground on the zone's floor, away from everything in <paramref name="keepClear"/>.</summary>
        public static bool IsOpen(Vector3 c, float floorY, List<Vector3> keepClear, out float groundY)
        {
            groundY = GroundAt(c, floorY + 6f, out bool hit, out string surface);
            if (!hit || !IsGround(surface) || Mathf.Abs(groundY - floorY) > 2.5f) return false;
            for (int i = 0; i < keepClear.Count; i++)
            {
                Vector3 d = keepClear[i] - c;
                d.y = 0f;
                if (d.magnitude < KeepClearDistance) return false;
            }
            for (int i = 0; i < 8; i++)
            {
                float a = i * Mathf.PI / 4f;
                Vector3 p = c + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * RingRadius;
                float y = GroundAt(p, floorY + 6f, out bool ringHit, out string ringSurface);
                if (!ringHit || !IsGround(ringSurface) || Mathf.Abs(y - groundY) > 0.6f) return false;
            }
            // nothing solid stands on the patch (trees, crates, pillars, walls); the ground itself is below the capsule
            Vector3 centre = new Vector3(c.x, groundY + 1.7f, c.z);
            Vector3 half = new Vector3(RingRadius * 0.75f, 0.9f, RingRadius * 0.75f);
            return !Physics.CheckBox(centre, half, Quaternion.identity, ~(1 << 2), QueryTriggerInteraction.Ignore);
        }

        private static bool IsGround(string colliderName)
        {
            string n = colliderName ?? string.Empty;
            return n.IndexOf("Water", StringComparison.OrdinalIgnoreCase) < 0
                && n.IndexOf("Lagoon", StringComparison.OrdinalIgnoreCase) < 0
                && n.IndexOf("Safety", StringComparison.OrdinalIgnoreCase) < 0
                && n.IndexOf("Outer_Ground", StringComparison.OrdinalIgnoreCase) < 0
                && n.IndexOf("Border", StringComparison.OrdinalIgnoreCase) < 0
                && n.IndexOf("Blocker", StringComparison.OrdinalIgnoreCase) < 0;
        }

        /// <summary>The highest solid surface under a point, looking down from <paramref name="fromY"/> (layer 2 and triggers ignored).</summary>
        public static float GroundAt(Vector3 at, float fromY, out bool hit, out string surface)
        {
            RaycastHit[] hits = Physics.RaycastAll(new Vector3(at.x, fromY, at.z), Vector3.down, 60f, ~(1 << 2), QueryTriggerInteraction.Ignore);
            float best = float.MinValue;
            surface = null;
            foreach (RaycastHit h in hits)
            {
                if (h.point.y > best)
                {
                    best = h.point.y;
                    surface = h.collider.name;
                }
            }
            hit = best > float.MinValue;
            return hit ? best : at.y;
        }

        #endregion

        private static void Shot(GameObject root, Plan plan)
        {
            Directory.CreateDirectory(ShotsDir);
            Transform fight = root.transform.GetChild(0);
            foreach (Transform enemy in fight) EnemyVisualAudit.SampleIdle(enemy.gameObject);
            Camera cam = new GameObject("EncounterShotCam").AddComponent<Camera>();
            cam.fieldOfView = 40f;
            cam.farClipPlane = 300f;
            Vector3 target = fight.position;
            Vector3 dir = Quaternion.Euler(48f, 20f, 0f) * Vector3.back;
            cam.transform.position = target + dir * 22f;
            cam.transform.LookAt(target);
            var rt = new RenderTexture(1400, 900, 24) { antiAliasing = 4 };
            cam.targetTexture = rt; cam.Render(); cam.Render();
            RenderTexture.active = rt;
            var tex = new Texture2D(1400, 900, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, 1400, 900), 0, 0); tex.Apply();
            RenderTexture.active = null; cam.targetTexture = null;
            File.WriteAllBytes(Path.Combine(ShotsDir, plan.Scene + ".png"), tex.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(rt);
            UnityEngine.Object.DestroyImmediate(tex);
            UnityEngine.Object.DestroyImmediate(cam.gameObject);
            if (AnimationMode.InAnimationMode()) AnimationMode.StopAnimationMode();
        }
    }
}
