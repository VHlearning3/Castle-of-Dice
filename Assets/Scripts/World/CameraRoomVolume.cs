using System.Collections.Generic;
using UnityEngine;
using CastleOfTheD20.Combat;

namespace CastleOfTheD20.World
{
    /// <summary>
    /// An indoor room the camera treats the BG3 way (Vili, 2026-11-30, village cellar): while the hero stands inside
    /// the box, every wall piece on the camera's side of the room is cut away whole (wall, planks, beams, posts),
    /// tall pieces inside the room (pillars, stacked stores) are cut away while they hide anyone in the room or the
    /// view's centre, and panning keeps the view inside the room so the fight never slides off screen.
    /// Pieces are found once from the renderers under this object, sorted by where they stand in the box.
    /// </summary>
    [DisallowMultipleComponent]
    [ExecuteAlways]
    public class CameraRoomVolume : MonoBehaviour
    {
        [Tooltip("Centre of the room box in this object's space (the floor sits at the box bottom).")]
        [SerializeField] private Vector3 center = new Vector3(0f, 2.5f, 0f);

        [Tooltip("Size of the room box in metres, measured to the inside of the walls' outer faces.")]
        [SerializeField] private Vector3 size = new Vector3(18f, 5f, 18f);

        [Tooltip("Pieces whose middle is this close to a side of the box belong to that wall.")]
        [SerializeField] private float wallBand = 2.2f;

        [Tooltip("Pieces lower than this above the floor never block the view and are left alone.")]
        [SerializeField] private float minOccluderHeight = 1.5f;

        [Tooltip("A wall is cut away once the camera is this far round to its side (dot of the wall's outward normal and the camera's direction from the room centre).")]
        [Range(-0.2f, 0.9f)]
        [SerializeField] private float wallFacingThreshold = 0.4f;

        [Tooltip("How close to the walls (metres) the view's centre may be panned.")]
        [SerializeField] private float panMargin = 1.5f;

        [Tooltip("Pieces that always stay drawn, such as the exit ladder and the reward chest.")]
        [SerializeField] private Transform[] keepVisible = new Transform[0];

        private const float UnitRefreshInterval = 0.5f;

        private struct Piece
        {
            public Renderer Renderer;
            public Collider[] Colliders;
            public int Sides; // bit 0 +X, 1 -X, 2 +Z, 3 -Z; 0 = inside the room
        }

        private static readonly List<CameraRoomVolume> s_all = new List<CameraRoomVolume>();
        private readonly List<Piece> pieces = new List<Piece>();
        private readonly List<CombatUnit> unitsInside = new List<CombatUnit>();
        private bool collected;
        private float nextUnitRefresh;

        /// <summary>Room box centre in this object's space.</summary>
        public Vector3 Center { get => center; set { center = value; collected = false; } }

        /// <summary>Room box size in metres.</summary>
        public Vector3 Size { get => size; set { size = value; collected = false; } }

        /// <summary>Pieces that always stay drawn.</summary>
        public Transform[] KeepVisible { get => keepVisible; set { keepVisible = value ?? new Transform[0]; collected = false; } }

        private void OnEnable()
        {
            if (!s_all.Contains(this)) s_all.Add(this);
        }

        private void OnDisable()
        {
            s_all.Remove(this);
        }

        /// <summary>The active room whose box holds <paramref name="worldPoint"/>, or null outside every room.</summary>
        public static CameraRoomVolume Containing(Vector3 worldPoint)
        {
            for (int i = 0; i < s_all.Count; i++)
            {
                CameraRoomVolume room = s_all[i];
                if (room != null && room.isActiveAndEnabled && room.Contains(worldPoint)) return room;
            }
            return null;
        }

        /// <summary>Whether <paramref name="worldPoint"/> is inside the room (a metre of slack above and below).</summary>
        public bool Contains(Vector3 worldPoint)
        {
            Vector3 local = transform.InverseTransformPoint(worldPoint) - center;
            Vector3 half = size * 0.5f;
            return Mathf.Abs(local.x) <= half.x && Mathf.Abs(local.z) <= half.z && Mathf.Abs(local.y) <= half.y + 1f;
        }

        /// <summary>Keeps a view centre inside the room, <see cref="panMargin"/> from the walls.</summary>
        public Vector3 ClampFocus(Vector3 worldFocus)
        {
            Vector3 local = transform.InverseTransformPoint(worldFocus) - center;
            float hx = Mathf.Max(0f, size.x * 0.5f - panMargin);
            float hz = Mathf.Max(0f, size.z * 0.5f - panMargin);
            local.x = Mathf.Clamp(local.x, -hx, hx);
            local.z = Mathf.Clamp(local.z, -hz, hz);
            return transform.TransformPoint(local + center);
        }

        /// <summary>
        /// Adds the room pieces that should be cut away for a camera at <paramref name="cameraPoint"/>:
        /// the walls on the camera's side, and inside pieces that stand in front of <paramref name="lookPoints"/>
        /// or of anyone fighting in the room.
        /// </summary>
        public void CollectHidden(Vector3 cameraPoint, IList<Vector3> lookPoints, List<Renderer> renderers, List<Collider> colliders)
        {
            if (!collected) Collect();
            RefreshUnits();

            Vector3 fromCentre = transform.InverseTransformPoint(cameraPoint) - center;
            fromCentre.y = 0f;
            int facing = 0;
            if (fromCentre.sqrMagnitude > 0.0001f)
            {
                fromCentre.Normalize();
                if (fromCentre.x > wallFacingThreshold) facing |= 1;
                if (-fromCentre.x > wallFacingThreshold) facing |= 2;
                if (fromCentre.z > wallFacingThreshold) facing |= 4;
                if (-fromCentre.z > wallFacingThreshold) facing |= 8;
            }

            for (int i = 0; i < pieces.Count; i++)
            {
                Piece piece = pieces[i];
                if (piece.Renderer == null) continue;

                bool hide;
                if (piece.Sides != 0) hide = (piece.Sides & facing) != 0;
                else hide = BlocksAny(cameraPoint, piece.Renderer.bounds, lookPoints);

                if (!hide) continue;
                renderers.Add(piece.Renderer);
                if (piece.Colliders != null) colliders.AddRange(piece.Colliders);
            }
        }

        private bool BlocksAny(Vector3 cameraPoint, Bounds box, IList<Vector3> lookPoints)
        {
            if (lookPoints != null)
            {
                for (int i = 0; i < lookPoints.Count; i++)
                {
                    if (!box.Contains(lookPoints[i]) && CameraFollow.SegmentHitsBox(cameraPoint, lookPoints[i], box)) return true;
                }
            }

            for (int i = 0; i < unitsInside.Count; i++)
            {
                CombatUnit unit = unitsInside[i];
                if (unit == null || !unit.isActiveAndEnabled) continue;
                Vector3 feet = unit.transform.position;
                // Both the body and the tile under it should show
                if (CameraFollow.SegmentHitsBox(cameraPoint, feet + Vector3.up * 1.2f, box)) return true;
                if (CameraFollow.SegmentHitsBox(cameraPoint, feet + Vector3.up * 0.1f, box)) return true;
            }
            return false;
        }

        private void RefreshUnits()
        {
            if (Time.unscaledTime < nextUnitRefresh) return;
            nextUnitRefresh = Time.unscaledTime + UnitRefreshInterval;

            unitsInside.Clear();
            CombatUnit[] units = FindObjectsByType<CombatUnit>(FindObjectsSortMode.None);
            for (int i = 0; i < units.Length; i++)
            {
                CombatUnit unit = units[i];
                if (unit != null && unit.IsAlive && Contains(unit.transform.position)) unitsInside.Add(unit);
            }
        }

        /// <summary>Sorts this room's meshes into wall sides and inside pieces. Called on first use.</summary>
        public void Collect()
        {
            pieces.Clear();
            collected = true;

            float floorY = transform.TransformPoint(center - Vector3.up * size.y * 0.5f).y;
            Vector3 half = size * 0.5f;
            Renderer[] all = GetComponentsInChildren<Renderer>(true);

            for (int i = 0; i < all.Length; i++)
            {
                Renderer rend = all[i];
                if (!(rend is MeshRenderer) && !(rend is SkinnedMeshRenderer)) continue;
                if (rend.GetComponentInParent<CombatUnit>() != null) continue;
                if (IsKept(rend.transform)) continue;

                Bounds box = rend.bounds;
                if (box.max.y - floorY < minOccluderHeight) continue;

                Vector3 local = transform.InverseTransformPoint(box.center) - center;
                int sides = 0;
                if (half.x - local.x <= wallBand) sides |= 1;
                if (half.x + local.x <= wallBand) sides |= 2;
                if (half.z - local.z <= wallBand) sides |= 4;
                if (half.z + local.z <= wallBand) sides |= 8;

                pieces.Add(new Piece
                {
                    Renderer = rend,
                    Colliders = rend.GetComponents<Collider>(),
                    Sides = sides
                });
            }
        }

        private bool IsKept(Transform t)
        {
            if (keepVisible == null) return false;
            for (int i = 0; i < keepVisible.Length; i++)
            {
                if (keepVisible[i] != null && t.IsChildOf(keepVisible[i])) return true;
            }
            return false;
        }

        /// <summary>How many pieces were sorted onto a wall side and how many stand inside (for tests and tools).</summary>
        public void CountPieces(out int wallPieces, out int insidePieces)
        {
            if (!collected) Collect();
            wallPieces = 0;
            insidePieces = 0;
            for (int i = 0; i < pieces.Count; i++)
            {
                if (pieces[i].Sides != 0) wallPieces++;
                else insidePieces++;
            }
        }

        private void OnDrawGizmosSelected()
        {
            Gizmos.color = new Color(0.3f, 0.8f, 1f, 0.6f);
            Gizmos.matrix = transform.localToWorldMatrix;
            Gizmos.DrawWireCube(center, size);
        }
    }
}
