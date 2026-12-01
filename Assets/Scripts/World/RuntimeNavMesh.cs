using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;
using CastleOfTheD20.Combat;

namespace CastleOfTheD20.World
{
    /// <summary>
    /// Walking paths for click-to-move (Vili, 2026-10-07). No zone has a baked NavMesh and the zones are built
    /// in code, so a NavMesh is built at runtime from the physics colliders around the hero and the clicked spot,
    /// the first time a click needs it and again when a click lands outside the built area.
    /// People, doors and other interactables (layer 8) and units (layer 9) are left out: the path runs through
    /// them and the hero's CharacterController handles the bump.
    /// </summary>
    public static class RuntimeNavMesh
    {
        private const float MinBuildSize = 90f;
        private const float MaxBuildSize = 200f;
        private const float BuildHeight = 60f;
        private const float EdgeMargin = 8f;
        private const float RebuildAfterSeconds = 20f;

        private static NavMeshData data;
        private static NavMeshDataInstance instance;
        private static Bounds builtBounds;
        private static float builtTime = -1000f;
        private static int builtSceneHandle = -1;
        private static readonly List<NavMeshBuildSource> sources = new List<NavMeshBuildSource>();
        private static readonly List<NavMeshBuildMarkup> markups = new List<NavMeshBuildMarkup>();
        private static NavMeshPath path;
        private const int ApproachDirections = 12;
        private const float ApproachSampleRadius = 1.5f;
        private static readonly Vector3[] approachCorners = new Vector3[64];
        private static AsyncOperation refreshing;

        /// <summary>
        /// Makes sure the NavMesh covers both points, building it if needed. Returns false when nothing walkable
        /// was found (the caller then walks straight).
        /// </summary>
        public static bool EnsureCovers(Vector3 a, Vector3 b, Transform hero)
        {
            int sceneHandle = SceneManager.GetActiveScene().handle;
            if (sceneHandle != builtSceneHandle) Clear();

            if (data != null && Time.unscaledTime - builtTime < RebuildAfterSeconds && Covers(a) && Covers(b)) return true;
            // A background refresh is still working on the NavMesh: keep walking on the current one meanwhile
            if (data != null && refreshing != null && !refreshing.isDone) return true;

            Vector3 center = (a + b) * 0.5f;
            float span = Mathf.Max(Mathf.Abs(a.x - b.x), Mathf.Abs(a.z - b.z)) + EdgeMargin * 4f;
            float size = Mathf.Clamp(span, MinBuildSize, MaxBuildSize);
            Bounds bounds = new Bounds(center, new Vector3(size, BuildHeight, size));

            if (!CollectFor(bounds, hero)) return false;
            NavMeshBuildSettings settings = BuildSettings();

            if (data == null)
            {
                data = NavMeshBuilder.BuildNavMeshData(settings, sources, bounds, Vector3.zero, Quaternion.identity);
                if (data == null) return false;
                instance = NavMesh.AddNavMeshData(data);
            }
            else if (!NavMeshBuilder.UpdateNavMeshData(data, settings, sources, bounds))
            {
                return false;
            }

            builtBounds = bounds;
            builtTime = Time.unscaledTime;
            builtSceneHandle = sceneHandle;
            return true;
        }

        /// <summary>
        /// Fills <paramref name="corners"/> with a walking path. Returns the corner count, or 0 when there is no
        /// usable path (walk straight instead).
        /// </summary>
        public static int FindPath(Vector3 from, Vector3 to, Vector3[] corners)
        {
            return FindPath(from, to, corners, out _);
        }

        /// <summary>
        /// As <see cref="FindPath(Vector3, Vector3, Vector3[])"/>; <paramref name="complete"/> tells whether the path
        /// really reaches <paramref name="to"/> (a partial one stops where the NavMesh around it ends).
        /// </summary>
        public static int FindPath(Vector3 from, Vector3 to, Vector3[] corners, out bool complete)
        {
            complete = false;
            if (data == null) return 0;

            if (!NavMesh.SamplePosition(from, out NavMeshHit fromHit, 2.5f, NavMesh.AllAreas)) return 0;
            if (!NavMesh.SamplePosition(to, out NavMeshHit toHit, 3f, NavMesh.AllAreas)) return 0;

            if (path == null) path = new NavMeshPath();
            if (!NavMesh.CalculatePath(fromHit.position, toHit.position, NavMesh.AllAreas, path)) return 0;
            if (path.status == NavMeshPathStatus.PathInvalid) return 0;

            complete = path.status == NavMeshPathStatus.PathComplete;
            return path.GetCornersNonAlloc(corners);
        }

        /// <summary>
        /// Walking path to a spot from which the hero can use something (a chest boxed in by crates, a gate whose
        /// pivot sits up in its arch). Tries floor spots just outside <paramref name="target"/> all the way round,
        /// at its foot, and keeps the shortest path that really gets there. Returns the corner count, or 0.
        /// </summary>
        public static int FindApproachPath(Vector3 from, Bounds target, float standOff, Vector3[] corners)
        {
            if (data == null) return 0;
            if (!NavMesh.SamplePosition(from, out NavMeshHit fromHit, 2.5f, NavMesh.AllAreas)) return 0;
            if (path == null) path = new NavMeshPath();

            float footY = target.min.y;
            float bestScore = float.MaxValue;
            int bestCount = 0;
            for (int i = -1; i < ApproachDirections; i++)
            {
                // First the side facing the hero, then all the way round
                Vector3 dir;
                if (i < 0)
                {
                    dir = from - target.center;
                    dir.y = 0f;
                    if (dir.sqrMagnitude < 0.01f) continue;
                    dir.Normalize();
                }
                else
                {
                    float angle = i * (360f / ApproachDirections) * Mathf.Deg2Rad;
                    dir = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle));
                }

                Vector3 far = target.center + dir * (target.extents.magnitude + 1f);
                Vector3 spot = target.ClosestPoint(far) + dir * standOff;
                spot.y = footY + 0.3f;
                if (!NavMesh.SamplePosition(spot, out NavMeshHit hit, ApproachSampleRadius, NavMesh.AllAreas)) continue;
                if (!NavMesh.CalculatePath(fromHit.position, hit.position, NavMesh.AllAreas, path)) continue;
                if (path.status != NavMeshPathStatus.PathComplete) continue;

                int count = path.GetCornersNonAlloc(approachCorners);
                float length = 0f;
                for (int c = 1; c < count; c++) length += Vector3.Distance(approachCorners[c - 1], approachCorners[c]);
                float offX = hit.position.x - spot.x, offZ = hit.position.z - spot.z;
                // Prefer the floor at the thing's foot (not a crate top or the storey below) and spots right beside it
                float score = length + 4f * Mathf.Abs(hit.position.y - footY) + 2f * Mathf.Sqrt(offX * offX + offZ * offZ);
                if (score >= bestScore) continue;
                bestScore = score;
                bestCount = Mathf.Min(count, corners.Length);
                System.Array.Copy(approachCorners, corners, bestCount);
            }
            return bestCount;
        }

        /// <summary>
        /// The sources the NavMesh would be built from inside <paramref name="bounds"/>, after the same filtering a
        /// click uses (tests check that none of them needs a mesh the WebGL player cannot read).
        /// </summary>
        public static void CollectSources(Bounds bounds, Transform hero, List<NavMeshBuildSource> into)
        {
            CollectFor(bounds, hero);
            into.Clear();
            into.AddRange(sources);
        }

        /// <summary>
        /// Updates the current NavMesh in the background after walls move (the Tower's sinking wall). Only the
        /// changed tiles are redone, over a few frames, and the old paths stay usable until it is ready, so there
        /// is no one-frame full rebuild on the next click.
        /// </summary>
        public static void RefreshAsync(Transform hero)
        {
            if (data == null || builtSceneHandle != SceneManager.GetActiveScene().handle)
            {
                Clear();
                return;
            }
            if (!CollectFor(builtBounds, hero)) return;
            refreshing = NavMeshBuilder.UpdateNavMeshDataAsync(data, BuildSettings(), new List<NavMeshBuildSource>(sources), builtBounds);
            builtTime = Time.unscaledTime;
        }

        /// <summary>Forgets the NavMesh (scene change).</summary>
        public static void Clear()
        {
            if (instance.valid) instance.Remove();
            instance = default;
            data = null;
            refreshing = null;
            builtTime = -1000f;
            builtSceneHandle = -1;
        }

        private static bool CollectFor(Bounds bounds, Transform hero)
        {
            int mask = ~((1 << 2) | (1 << 8) | (1 << 9));
            sources.Clear();
            markups.Clear();
            NavMeshBuilder.CollectSources(bounds, mask, NavMeshCollectGeometry.PhysicsColliders, 0, markups, sources);
            FilterSources(hero);
            return sources.Count > 0;
        }

        private static NavMeshBuildSettings BuildSettings()
        {
            NavMeshBuildSettings settings = NavMesh.GetSettingsByID(0);
            settings.agentRadius = 0.45f;
            settings.agentHeight = 1.9f;
            settings.agentClimb = 0.35f;
            settings.agentSlope = 45f;
            settings.overrideVoxelSize = true;
            settings.voxelSize = 0.2f;
            settings.overrideTileSize = true;
            settings.tileSize = 128;
            return settings;
        }

        private static bool Covers(Vector3 p)
        {
            Vector3 min = builtBounds.min, max = builtBounds.max;
            return p.x > min.x + EdgeMargin && p.x < max.x - EdgeMargin
                && p.z > min.z + EdgeMargin && p.z < max.z - EdgeMargin
                && p.y > min.y && p.y < max.y;
        }

        private static void FilterSources(Transform hero)
        {
            int keep = 0;
            for (int i = 0; i < sources.Count; i++)
            {
                NavMeshBuildSource source = sources[i];
                Component component = source.component;
                if (component != null)
                {
                    if (component is Collider col && (col.isTrigger || col is CharacterController)) continue;
                    if (hero != null && component.transform.IsChildOf(hero)) continue;
                    if (component.GetComponentInParent<CombatUnit>() != null) continue;
                }
                if (source.shape == NavMeshBuildSourceShape.Mesh && source.sourceObject is Mesh mesh && !mesh.isReadable)
                {
                    // A WebGL player cannot read meshes imported without Read/Write (the LowPolyVillageAll pack's
                    // UCX_ collision hulls on trees, rocks, barrels and plants): the NavMesh builder drops them with
                    // an error and paths run straight through them. A box of the mesh's own bounds, turned and
                    // scaled with it, keeps them in the way. Shapes that are walked on or through (arches, houses,
                    // stairs, the tavern, the vault) are imported readable and keep their exact mesh.
                    Bounds local = mesh.bounds;
                    source.shape = NavMeshBuildSourceShape.Box;
                    source.size = local.size;
                    source.transform = source.transform * Matrix4x4.Translate(local.center);
                    source.sourceObject = null;
                }
                sources[keep++] = source;
            }
            sources.RemoveRange(keep, sources.Count - keep);
        }
    }
}
