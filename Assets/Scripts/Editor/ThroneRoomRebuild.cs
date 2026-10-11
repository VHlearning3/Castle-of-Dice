using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace CastleOfTheD20.Editor
{
    /// <summary>
    /// The Throne Room (Zone 7) after Vili's gothic throne hall reference (2026-10-11): a narrower hall (inner
    /// x -36..36, z -49..44, the Great Hall door stays in the middle of the south wall) with rows of fine white
    /// clustered columns and pointed arches along both long sides, side aisles with tall bright lancet windows,
    /// a stained-glass window over the throne, red dragon banners, iron ring chandeliers, a red carpet up a
    /// stepped dais and a Blender throne (BlenderSources/ThroneRoom_build.py).
    ///
    /// Everything new lives under one <see cref="RootName"/> root that a rerun replaces. The old cube walls,
    /// corner braziers, pillars, torches, dais, throne, carpet and door wall fills are switched off (not deleted);
    /// the floor collider stays and only its renderer is hidden. Stone, marble and floor textures are generated
    /// tileable and every face gets world-space UVs, so they keep one scale everywhere.
    /// The Gargoyle King's 20x20 grid (32 m) still fits: the encounter area shrinks to the new walls.
    /// Batch only, no menu item (so nobody reruns it over later hand edits in the editor):
    /// -executeMethod CastleOfTheD20.Editor.ThroneRoomRebuild.BatchBuildAndScreenshots (shots to Screenshots/ThroneRoom).
    /// </summary>
    public static class ThroneRoomRebuild
    {
        public const string RootName = "ThroneRoom_Rebuild";
        public const string ScenePath = "Assets/Scenes/Zone_7_ThroneRoom.unity";

        private const string TexDir = "Assets/Textures/ThroneRoom";
        private const string MatDir = "Assets/Materials/ThroneRoom";
        private const string ModelDir = "Assets/Models/ThroneRoom";
        private const string MeshAsset = ModelDir + "/ThroneRoom_Meshes.asset";
        private const string WallTex = TexDir + "/TR_Wall_Stone.png";
        private const string WallNormal = TexDir + "/TR_Wall_Stone_Normal.png";
        private const string FloorTex = TexDir + "/TR_Floor_Marble.png";
        private const string FloorNormal = TexDir + "/TR_Floor_Marble_Normal.png";
        private const string MarbleTex = TexDir + "/TR_White_Marble.png";
        private const string QuarryTex = TexDir + "/TR_Window_Quarry.png";
        private const string StainedTex = TexDir + "/TR_Stained_Glass.png";
        private const string ShaftTex = TexDir + "/TR_Light_Shaft.png";

        /// <summary>Metres of surface covered by one repeat of the generated stone, marble and floor textures.</summary>
        public const float StoneTile = 4f;

        // Hall shell (inner faces)
        public const float InnerX = 36f;
        public const float SouthZ = -49f;
        public const float NorthZ = 44f;
        public const float WallHeight = 16f;
        public const float WallThickness = 2f;

        // Arcades: clustered white columns at x = +-ArcadeX, eleven bays from wall to wall
        public const float ArcadeX = 28f;
        public const int Bays = 11;
        public const float SpringY = 8.45f;
        private const float ArchRise = 3.85f;
        private const float ArcadeTop = 13.6f;
        private const float ArcadeThickness = 1.3f;
        private const float AbacusHalf = 0.95f;
        private const float PilasterRadius = 0.45f;

        // Dais and throne
        public const float DaisFront = 27f;
        public const float DaisBack = 41f;
        public const float DaisHalfWidth = 10.5f;
        private const int DaisSteps = 5;
        private const float StepRise = 0.24f;
        private const float StepRun = 0.8f;
        public static readonly Vector3 ThroneSpot = new Vector3(0f, 1.2f, 37f);

        /// <summary>Where the ring chandeliers hang over the nave (ring height y 11).</summary>
        public static readonly float[] ChandelierZ = { -34f, -16f, 2f, 20f };
        private const float ChandelierY = 11f;

        private static Material outerGround, stone, marble, floor, carpet, carpetTrim, quarry, stained, iron, shaft, gold;
        private static readonly List<Mesh> meshes = new List<Mesh>();
        private static Transform root;
        private static float doorHalf = 4.65f, doorTop = 8.8f;
        private static Vector3 sunDir = new Vector3(0.69f, -0.71f, 0.12f).normalized;

        private static float BayLength => (NorthZ - SouthZ) / Bays;
        private static float SupportZ(int k) => SouthZ + k * BayLength;

        #region Entry points

        public static void BatchBuildAndScreenshots()
        {
            EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            if (FindPath(RootName) == null) Screenshots("Screenshots/ThroneRoom", "before");
            Build();
            Screenshots("Screenshots/ThroneRoom", "after");
        }

        public static void BatchScreenshotsOnly()
        {
            EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            Screenshots("Screenshots/ThroneRoom", "after");
        }

        public static void Build()
        {
            Scene scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            foreach (GameObject go in scene.GetRootGameObjects())
            {
                if (go.name == RootName) Object.DestroyImmediate(go);
            }

            MeasureDoor();
            BuildTextures();
            BuildMaterials();
            ImportModels();
            meshes.Clear();

            root = new GameObject(RootName).transform;
            BuildFloor();
            BuildOuterWalls();
            BuildArcades();
            BuildDais();
            BuildFurniture();
            BuildLights();

            SaveMeshes();
            RetireOldShell();
            PlaceGameplay();
            SetMood();

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            AssetDatabase.SaveAssets();
            Debug.Log("[ThroneRoomRebuild] Built " + meshes.Count + " meshes under " + RootName + ".");
        }

        /// <summary>The door frame model decides the opening in the south wall and the lintel height.</summary>
        private static void MeasureDoor()
        {
            Transform model = FindPath("Door_ThroneRoom_CastleHall/Door_Model");
            if (model == null) return;
            Bounds b = default;
            bool any = false;
            foreach (Renderer r in model.GetComponentsInChildren<Renderer>(true))
            {
                if (!any) { b = r.bounds; any = true; }
                else b.Encapsulate(r.bounds);
            }
            if (!any) return;
            doorHalf = Mathf.Clamp(b.extents.x - 0.1f, 3f, 6f);
            doorTop = Mathf.Clamp(b.max.y - 0.2f, 6f, 11f);
            Debug.Log("[ThroneRoomRebuild] Door frame half width " + doorHalf + ", top " + doorTop);
        }

        #endregion

        #region Floor and carpet

        private static void BuildFloor()
        {
            Transform g = Group("Floor", root);
            // Polished marble slabs in chunks of 12 m, so each chunk picks its own nearest lights
            const float chunk = 12f;
            for (float x0 = -InnerX; x0 < InnerX - 0.01f; x0 += chunk)
            {
                for (float z0 = SouthZ; z0 < NorthZ - 0.01f; z0 += chunk)
                {
                    float x1 = Mathf.Min(x0 + chunk, InnerX), z1 = Mathf.Min(z0 + chunk, NorthZ);
                    var mb = new MeshBuild(1);
                    mb.FlatQuad(0, x0, z0, x1, z1, 0.004f);
                    Piece("Floor_" + Mathf.RoundToInt(x0) + "_" + Mathf.RoundToInt(z0), g, new Vector3((x0 + x1) * 0.5f, 0f, (z0 + z1) * 0.5f), 0f, mb, floor);
                }
            }

            // Red runner with gold edges from the door to the dais, then up the steps to the throne
            var cb = new MeshBuild(2);
            const float half = 2.6f, trimW = 0.28f, y = 0.022f;
            cb.FlatQuad(0, -half + trimW, SouthZ + 0.3f, half - trimW, DaisFront, y);
            cb.FlatQuad(1, -half, SouthZ + 0.3f, -half + trimW, DaisFront, y);
            cb.FlatQuad(1, half - trimW, SouthZ + 0.3f, half, DaisFront, y);
            for (int i = 0; i < DaisSteps; i++)
            {
                float z0 = DaisFront + i * StepRun, top = (i + 1) * StepRise + 0.012f;
                float z1 = i == DaisSteps - 1 ? ThroneSpot.z - 1.5f : z0 + StepRun;
                cb.FlatQuad(0, -half + trimW, z0, half - trimW, z1, top);
                cb.FlatQuad(1, -half, z0, -half + trimW, z1, top);
                cb.FlatQuad(1, half - trimW, z0, half, z1, top);
                // riser
                cb.Quad(0, new Vector3(-half, top - StepRise, z0 - 0.012f), new Vector3(-half, top, z0 - 0.012f), new Vector3(half, top, z0 - 0.012f), new Vector3(half, top - StepRise, z0 - 0.012f), Vector3.back);
            }
            Piece("Carpet_Runner", g, new Vector3(0f, 0f, 0f), 0f, cb, carpet, carpetTrim);
        }

        #endregion

        #region Outer walls and windows

        private static void BuildOuterWalls()
        {
            Transform g = Group("Walls", root);
            float bay = BayLength;
            // Long walls: one piece per bay (its own collider, so the camera cut-away hides only that bay),
            // each with a tall lancet window and the pilaster that carries the aisle rib
            for (int side = -1; side <= 1; side += 2)
            {
                for (int b = 0; b < Bays; b++)
                {
                    float z0 = SupportZ(b), z1 = SupportZ(b + 1);
                    float faceX = side * InnerX;
                    Vector3 inward = new Vector3(-side, 0f, 0f);
                    var mb = new MeshBuild(4).Tile(2, new Vector2(0.9f, 0.9f)); // 0 stone, 1 marble, 2 glass, 3 iron
                    Vector3 mid = new Vector3(faceX + side * WallThickness * 0.5f, 0f, (z0 + z1) * 0.5f);
                    mb.Box(0, mid + Vector3.up * (WallHeight * 0.5f), Vector3.right, Vector3.forward, new Vector3(WallThickness * 0.5f, WallHeight * 0.5f, (z1 - z0) * 0.5f));
                    WallTrim(mb, new Vector3(faceX, 0f, z0), new Vector3(faceX, 0f, z1), inward);
                    if (b < Bays - 1) Pilaster(mb, new Vector3(faceX, 0f, z1), inward);
                    LancetWindow(mb, new Vector3(faceX, 0f, (z0 + z1) * 0.5f), inward, 1.35f, 3.0f, 9.7f, 2.5f, side < 0);
                    GameObject piece = Piece((side < 0 ? "Wall_W_" : "Wall_E_") + b, g, mid, 0f, mb, stone, marble, quarry, iron);
                    var box = piece.AddComponent<BoxCollider>();
                    box.center = new Vector3(0f, WallHeight * 0.5f, 0f);
                    box.size = new Vector3(WallThickness, WallHeight, z1 - z0);
                }
            }

            // South wall either side of the Great Hall door and the lintel above it
            WallRun(g, "Wall_S_W", new Vector3(-InnerX, 0f, SouthZ), new Vector3(-doorHalf, 0f, SouthZ), Vector3.forward);
            WallRun(g, "Wall_S_E", new Vector3(doorHalf, 0f, SouthZ), new Vector3(InnerX, 0f, SouthZ), Vector3.forward);
            {
                var mb = new MeshBuild(2);
                Vector3 c = new Vector3(0f, (doorTop + WallHeight) * 0.5f, SouthZ - WallThickness * 0.5f);
                mb.Box(0, c, Vector3.right, Vector3.forward, new Vector3(doorHalf, (WallHeight - doorTop) * 0.5f, WallThickness * 0.5f), true);
                mb.Box(1, new Vector3(0f, WallHeight - 0.25f, SouthZ + 0.1f), Vector3.right, Vector3.forward, new Vector3(doorHalf, 0.25f, 0.2f));
                // a pointed relieving arch over the door, in marble
                var arch = Pointed(doorHalf - 0.3f, doorTop + 0.2f, 2.6f, 10);
                var pts = new List<Vector3>();
                foreach (Vector2 p in arch) pts.Add(new Vector3(p.x, p.y, SouthZ + 0.01f));
                mb.Strip(1, pts, Vector3.forward, 0.45f, 0.16f);
                GameObject lintel = Piece("Wall_S_Lintel", g, new Vector3(0f, 0f, SouthZ - WallThickness * 0.5f), 0f, mb, stone, marble);
                var box = lintel.AddComponent<BoxCollider>();
                box.center = new Vector3(0f, (doorTop + WallHeight) * 0.5f, 0f);
                box.size = new Vector3(doorHalf * 2f, WallHeight - doorTop, WallThickness);
            }

            // North wall behind the throne, with the great stained-glass window in its middle piece
            WallRun(g, "Wall_N_W", new Vector3(-InnerX, 0f, NorthZ), new Vector3(-4.2f, 0f, NorthZ), Vector3.back);
            WallRun(g, "Wall_N_E", new Vector3(4.2f, 0f, NorthZ), new Vector3(InnerX, 0f, NorthZ), Vector3.back);
            {
                var mb = new MeshBuild(4); // 0 stone, 1 marble, 2 stained glass, 3 iron
                Vector3 mid = new Vector3(0f, 0f, NorthZ + WallThickness * 0.5f);
                mb.Box(0, mid + Vector3.up * (WallHeight * 0.5f), Vector3.right, Vector3.forward, new Vector3(4.2f, WallHeight * 0.5f, WallThickness * 0.5f));
                WallTrim(mb, new Vector3(-4.2f, 0f, NorthZ), new Vector3(4.2f, 0f, NorthZ), Vector3.back);
                RoseLancet(mb, new Vector3(0f, 0f, NorthZ), Vector3.back, 3.1f, 3.6f, 10.6f, 4.3f);
                GameObject piece = Piece("Wall_N_Window", g, mid, 0f, mb, stone, marble, stained, iron);
                var box = piece.AddComponent<BoxCollider>();
                box.center = new Vector3(0f, WallHeight * 0.5f, 0f);
                box.size = new Vector3(8.4f, WallHeight, WallThickness);
            }

            // Ground plane outside the walls, so the gaps above the walls never look into a void below
            var ob = new MeshBuild(1);
            ob.FlatQuad(0, -120f, -120f, 120f, 120f, -0.3f);
            Piece("Outer_Ground", g, Vector3.zero, 0f, ob, outerGround);
        }

        /// <summary>A straight wall run along its inner line a→b, in pieces of at most 6 m, each with its own collider.</summary>
        private static void WallRun(Transform parent, string name, Vector3 a, Vector3 b, Vector3 inward)
        {
            Vector3 along = b - a;
            float length = along.magnitude;
            along /= length;
            Vector3 outward = -inward;
            int pieces = Mathf.Max(1, Mathf.CeilToInt(length / 6f));
            float step = length / pieces;
            for (int k = 0; k < pieces; k++)
            {
                Vector3 p0 = a + along * (k * step), p1 = a + along * ((k + 1) * step);
                Vector3 mid = (p0 + p1) * 0.5f + outward * (WallThickness * 0.5f);
                var mb = new MeshBuild(2);
                mb.Box(0, mid + Vector3.up * (WallHeight * 0.5f), along, outward, new Vector3(step * 0.5f, WallHeight * 0.5f, WallThickness * 0.5f));
                WallTrim(mb, p0, p1, inward);
                GameObject piece = Piece(name + "_" + k, parent, mid, 0f, mb, stone, marble);
                var box = piece.AddComponent<BoxCollider>();
                bool alongX = Mathf.Abs(along.x) > 0.5f;
                box.center = new Vector3(0f, WallHeight * 0.5f, 0f);
                box.size = alongX ? new Vector3(step, WallHeight, WallThickness) : new Vector3(WallThickness, WallHeight, step);
            }
        }

        /// <summary>Marble plinth along the foot of a wall face and a moulded cornice along its top.</summary>
        private static void WallTrim(MeshBuild mb, Vector3 p0, Vector3 p1, Vector3 inward)
        {
            Vector3 along = (p1 - p0).normalized;
            float half = (p1 - p0).magnitude * 0.5f;
            Vector3 mid = (p0 + p1) * 0.5f;
            mb.Box(1, mid + inward * 0.14f + Vector3.up * 0.32f, along, inward, new Vector3(half, 0.32f, 0.14f));
            mb.Box(1, mid + inward * 0.06f + Vector3.up * 0.7f, along, inward, new Vector3(half, 0.06f, 0.06f));
            mb.Box(1, mid + inward * 0.2f + Vector3.up * (WallHeight - 0.35f), along, inward, new Vector3(half, 0.35f, 0.2f));
            mb.Box(1, mid + inward * 0.1f + Vector3.up * (WallHeight - 0.9f), along, inward, new Vector3(half, 0.12f, 0.1f));
        }

        /// <summary>A half-round white shaft on the wall that carries one aisle rib, with base and capital.</summary>
        private static void Pilaster(MeshBuild mb, Vector3 foot, Vector3 inward)
        {
            Vector3 c = foot;
            mb.Box(1, c + inward * 0.35f + Vector3.up * 0.45f, Vector3.Cross(inward, Vector3.up), inward, new Vector3(0.7f, 0.45f, 0.35f));
            mb.Cylinder(1, c, PilasterRadius, 0.9f, SpringY - 0.75f, 12, false);
            mb.Frustum(1, c, PilasterRadius + 0.05f, PilasterRadius + 0.32f, SpringY - 0.75f, SpringY - 0.18f, 12);
            mb.Box(1, c + inward * 0.42f + Vector3.up * (SpringY - 0.09f), Vector3.Cross(inward, Vector3.up), inward, new Vector3(0.82f, 0.09f, 0.42f));
        }

        /// <summary>
        /// A tall lancet window on a wall face: pale leaded glass, a marble frame, a central mullion, two small
        /// lancet heads and a round light in the arch.
        /// </summary>
        private static void LancetWindow(MeshBuild mb, Vector3 foot, Vector3 inward, float hw, float sill, float spring, float rise, bool sunny)
        {
            Vector3 t = Vector3.Cross(Vector3.up, inward).normalized; // along the wall
            Vector3 P(float s, float y, float off) => foot + t * s + Vector3.up * y + inward * off;
            List<Vector2> head = Pointed(hw, spring, rise, 10);
            var glass = new List<Vector3> { P(-hw, sill, 0.03f), P(hw, sill, 0.03f) };
            for (int i = head.Count - 1; i >= 0; i--) glass.Add(P(head[i].x, head[i].y, 0.03f));
            mb.Fan(2, glass, inward);

            var frame = new List<Vector3> { P(-hw, sill, 0.02f) };
            foreach (Vector2 p in head) frame.Add(P(p.x, p.y, 0.02f));
            frame.Add(P(hw, sill, 0.02f));
            mb.Strip(1, frame, inward, 0.34f, 0.2f);
            // deep sill
            mb.Box(1, P(0f, sill - 0.12f, 0.25f), t, inward, new Vector3(hw + 0.35f, 0.12f, 0.25f));
            // mullion and the two lancet heads
            mb.Strip(1, new List<Vector3> { P(0f, sill, 0.02f), P(0f, spring, 0.02f) }, inward, 0.16f, 0.14f);
            float sub = hw * 0.5f;
            foreach (float s in new[] { -sub, sub })
            {
                List<Vector2> lancet = Pointed(sub, spring, sub * 1.6f, 6);
                var lp = new List<Vector3>();
                foreach (Vector2 p in lancet) lp.Add(P(s + p.x, p.y, 0.02f));
                mb.Strip(1, lp, inward, 0.12f, 0.12f);
            }
            // round light in the head
            float rr = hw * 0.42f, cy = spring + rise * 0.56f;
            var ring = new List<Vector3>();
            for (int i = 0; i <= 16; i++)
            {
                float a = i * Mathf.PI * 2f / 16;
                ring.Add(P(Mathf.Cos(a) * rr, cy + Mathf.Sin(a) * rr, 0.02f));
            }
            mb.Strip(1, ring, inward, 0.12f, 0.12f);
            // two iron saddle bars across the glass
            foreach (float y in new[] { sill + (spring - sill) * 0.35f, sill + (spring - sill) * 0.7f })
            {
                mb.Box(3, P(0f, y, 0.06f), t, inward, new Vector3(hw, 0.03f, 0.03f));
            }
        }

        /// <summary>The great window over the throne: stained glass in three lancets under a rose.</summary>
        private static void RoseLancet(MeshBuild mb, Vector3 foot, Vector3 inward, float hw, float sill, float spring, float rise)
        {
            Vector3 t = Vector3.Cross(Vector3.up, inward).normalized;
            Vector3 P(float s, float y, float off) => foot + t * s + Vector3.up * y + inward * off;
            List<Vector2> head = Pointed(hw, spring, rise, 14);
            var glass = new List<Vector3> { P(-hw, sill, 0.03f), P(hw, sill, 0.03f) };
            for (int i = head.Count - 1; i >= 0; i--) glass.Add(P(head[i].x, head[i].y, 0.03f));
            float top = spring + rise;
            mb.Fan(2, glass, inward, w =>
            {
                float s = Vector3.Dot(w - foot, t);
                return new Vector2((s + hw) / (2f * hw), (w.y - sill) / (top - sill));
            });
            var frame = new List<Vector3> { P(-hw, sill, 0.02f) };
            foreach (Vector2 p in head) frame.Add(P(p.x, p.y, 0.02f));
            frame.Add(P(hw, sill, 0.02f));
            mb.Strip(1, frame, inward, 0.5f, 0.28f);
            mb.Box(1, P(0f, sill - 0.15f, 0.3f), t, inward, new Vector3(hw + 0.5f, 0.15f, 0.3f));
            float third = hw * 2f / 3f;
            foreach (float s in new[] { -third * 0.5f, third * 0.5f })
            {
                mb.Strip(1, new List<Vector3> { P(s, sill, 0.02f), P(s, spring, 0.02f) }, inward, 0.16f, 0.16f);
            }
            for (int l = -1; l <= 1; l++)
            {
                List<Vector2> lancet = Pointed(third * 0.5f, spring, third * 0.85f, 6);
                var lp = new List<Vector3>();
                foreach (Vector2 p in lancet) lp.Add(P(l * third + p.x, p.y, 0.02f));
                mb.Strip(1, lp, inward, 0.13f, 0.14f);
            }
            float rr = hw * 0.48f, cy = spring + rise * 0.55f;
            var ring = new List<Vector3>();
            for (int i = 0; i <= 24; i++)
            {
                float a = i * Mathf.PI * 2f / 24;
                ring.Add(P(Mathf.Cos(a) * rr, cy + Mathf.Sin(a) * rr, 0.02f));
            }
            mb.Strip(1, ring, inward, 0.15f, 0.16f);
            for (int i = 0; i < 8; i++)
            {
                float a = i * Mathf.PI * 2f / 8;
                mb.Strip(1, new List<Vector3> { P(Mathf.Cos(a) * rr * 0.25f, cy + Mathf.Sin(a) * rr * 0.25f, 0.02f), P(Mathf.Cos(a) * rr, cy + Mathf.Sin(a) * rr, 0.02f) }, inward, 0.08f, 0.1f);
            }
        }

        #endregion

        #region Arcades

        private static void BuildArcades()
        {
            Transform g = Group("Arcades", root);
            for (int side = -1; side <= 1; side += 2)
            {
                string tag = side < 0 ? "W" : "E";
                float x = side * ArcadeX;
                // Free-standing clustered columns
                for (int k = 1; k < Bays; k++)
                {
                    float z = SupportZ(k);
                    var mb = new MeshBuild(1);
                    Column(mb, new Vector3(x, 0f, z));
                    GameObject col = Piece("Column_" + tag + "_" + k, g, new Vector3(x, 0f, z), 0f, mb, marble);
                    var cap = col.AddComponent<CapsuleCollider>();
                    cap.radius = 0.85f;
                    cap.height = SpringY + 1.7f;
                    cap.center = new Vector3(0f, SpringY * 0.5f, 0f);
                    // Red dragon banners on every other column, facing the nave
                    if (k % 2 == 0)
                    {
                        PlaceModel("Banner_Dragon", col.transform, new Vector3(x - side * 0.82f, SpringY - 0.55f, z), side < 0 ? -90f : 90f, 1f);
                    }
                }

                // Half columns against the end walls
                foreach (int k in new[] { 0, Bays })
                {
                    float z = SupportZ(k);
                    var mb = new MeshBuild(2);
                    Vector3 inward = k == 0 ? Vector3.forward : Vector3.back;
                    Pilaster(mb, new Vector3(x, 0f, z), inward);
                    Piece("Respond_" + tag + "_" + k, g, new Vector3(x, 0f, z), 0f, mb, marble);
                }

                // Pointed arches between the supports, each bay its own piece with a collider over the spandrel only
                for (int k = 0; k < Bays; k++)
                {
                    float z0 = SupportZ(k), z1 = SupportZ(k + 1);
                    var mb = new MeshBuild(2);
                    ArcadeBay(mb, x, z0, z1);
                    GameObject bay = Piece("Arch_" + tag + "_" + k, g, new Vector3(x, 0f, (z0 + z1) * 0.5f), 0f, mb, stone, marble);
                    var box = bay.AddComponent<BoxCollider>();
                    box.center = new Vector3(0f, (SpringY + ArcadeTop) * 0.5f + 1.2f, 0f);
                    box.size = new Vector3(ArcadeThickness, ArcadeTop - SpringY - 2.4f, z1 - z0);
                }

                // Ribs across the aisle from each column to its pilaster on the outer wall
                for (int k = 1; k < Bays; k++)
                {
                    float z = SupportZ(k);
                    var mb = new MeshBuild(1);
                    float xa = x + side * AbacusHalf, xb = side * (InnerX - PilasterRadius - 0.1f);
                    Rib(mb, new Vector3(xa, 0f, z), new Vector3(xb, 0f, z), SpringY, 0.5f, 0.42f);
                    Piece("Rib_" + tag + "_" + k, g, new Vector3((xa + xb) * 0.5f, 0f, z), 0f, mb, marble);
                }
            }
        }

        /// <summary>A slender clustered pier: plinth, round core with four attached shafts, necking, flared capital, abacus.</summary>
        private static void Column(MeshBuild mb, Vector3 c)
        {
            Vector3 x = Vector3.right, z = Vector3.forward;
            mb.Box(0, c + Vector3.up * 0.3f, x, z, new Vector3(0.85f, 0.3f, 0.85f));
            mb.Frustum(0, c, 0.82f, 0.7f, 0.6f, 0.82f, 16);
            mb.Frustum(0, c, 0.7f, 0.58f, 0.82f, 0.95f, 16);
            mb.Cylinder(0, c, 0.48f, 0.95f, SpringY - 0.75f, 16, false);
            foreach (Vector3 d in new[] { x, -x, z, -z })
            {
                Vector3 sc = c + d * 0.5f;
                mb.Cylinder(0, sc, 0.17f, 0.95f, SpringY - 0.75f, 8, false);
                mb.Cylinder(0, sc, 0.21f, 4.1f, 4.22f, 8, true);   // shaft ring halfway up
            }
            mb.Cylinder(0, c, 0.74f, SpringY - 0.75f, SpringY - 0.62f, 16, true);
            mb.Frustum(0, c, 0.72f, 0.98f, SpringY - 0.62f, SpringY - 0.18f, 16);
            mb.Box(0, c + Vector3.up * (SpringY - 0.09f), x, z, new Vector3(AbacusHalf, 0.09f, AbacusHalf));
        }

        /// <summary>
        /// One arcade bay along z at x: a stone spandrel over a pointed arch from abacus to abacus, a marble
        /// archivolt on both faces and a marble string course on top.
        /// </summary>
        private static void ArcadeBay(MeshBuild mb, float x, float z0, float z1)
        {
            float hw = (z1 - z0) * 0.5f - AbacusHalf;
            float zc = (z0 + z1) * 0.5f;
            float th = ArcadeThickness * 0.5f;
            List<Vector2> arch = Pointed(hw, SpringY, ArchRise, 12);   // (offset along z from zc, y)
            float top = ArcadeTop;
            for (int f = -1; f <= 1; f += 2)
            {
                float fx = x + f * th;
                Vector3 n = new Vector3(f, 0f, 0f);
                // the solid ends over the abaci
                mb.Quad(0, new Vector3(fx, SpringY, z0), new Vector3(fx, top, z0), new Vector3(fx, top, zc - hw), new Vector3(fx, SpringY, zc - hw), n);
                mb.Quad(0, new Vector3(fx, SpringY, zc + hw), new Vector3(fx, top, zc + hw), new Vector3(fx, top, z1), new Vector3(fx, SpringY, z1), n);
                for (int i = 0; i < arch.Count - 1; i++)
                {
                    Vector2 a = arch[i], b = arch[i + 1];
                    mb.Quad(0, new Vector3(fx, a.y, zc + a.x), new Vector3(fx, top, zc + a.x), new Vector3(fx, top, zc + b.x), new Vector3(fx, b.y, zc + b.x), n);
                }
                // archivolt roll along the arch
                var pts = new List<Vector3>();
                foreach (Vector2 p in arch) pts.Add(new Vector3(fx, p.y, zc + p.x));
                mb.Strip(1, pts, n, 0.38f, 0.12f);
                // hood moulding further out
                var hood = Pointed(hw + 0.5f, SpringY + 0.1f, ArchRise + 0.55f, 12);
                var hp = new List<Vector3>();
                foreach (Vector2 p in hood) hp.Add(new Vector3(fx, p.y, zc + p.x));
                mb.Strip(1, hp, n, 0.14f, 0.1f);
            }
            // soffit under the arch
            for (int i = 0; i < arch.Count - 1; i++)
            {
                Vector2 a = arch[i], b = arch[i + 1];
                Vector3 mid = new Vector3(x, (a.y + b.y) * 0.5f, zc + (a.x + b.x) * 0.5f);
                Vector3 toCentre = new Vector3(x, SpringY, zc) - mid;
                mb.Quad(1, new Vector3(x - th, a.y, zc + a.x), new Vector3(x + th, a.y, zc + a.x), new Vector3(x + th, b.y, zc + b.x), new Vector3(x - th, b.y, zc + b.x), toCentre);
            }
            // top and string course
            mb.Quad(0, new Vector3(x - th, top, z0), new Vector3(x - th, top, z1), new Vector3(x + th, top, z1), new Vector3(x + th, top, z0), Vector3.up);
            mb.Box(1, new Vector3(x, top + 0.2f, zc), Vector3.right, Vector3.forward, new Vector3(th + 0.18f, 0.2f, (z1 - z0) * 0.5f));
            mb.Box(1, new Vector3(x, top - 0.55f, zc), Vector3.right, Vector3.forward, new Vector3(th + 0.08f, 0.08f, (z1 - z0) * 0.5f));
            // small quatrefoil roundel in each spandrel face
            for (int f = -1; f <= 1; f += 2)
            {
                float fx = x + f * (th + 0.01f);
                var ring = new List<Vector3>();
                float rr = 0.42f, cy = SpringY + ArchRise + 0.62f;
                if (cy + rr > top - 0.6f) continue;
                for (int i = 0; i <= 12; i++)
                {
                    float a = i * Mathf.PI * 2f / 12;
                    ring.Add(new Vector3(fx, cy + Mathf.Sin(a) * rr, zc + Mathf.Cos(a) * rr));
                }
                mb.Strip(1, ring, new Vector3(f, 0f, 0f), 0.1f, 0.08f);
            }
        }

        /// <summary>A pointed rib (rectangular section) in the vertical plane through a and b, springing at y.</summary>
        private static void Rib(MeshBuild mb, Vector3 a, Vector3 b, float spring, float width, float depth)
        {
            Vector3 along = b - a;
            along.y = 0f;
            float span = along.magnitude;
            along /= span;
            Vector3 side = Vector3.Cross(along, Vector3.up).normalized * (width * 0.5f);
            Vector3 mid = (a + b) * 0.5f;
            List<Vector2> inner = Pointed(span * 0.5f, spring, ArchRise, 12);
            List<Vector2> outer = Pointed(span * 0.5f + depth * 0.4f, spring, ArchRise + depth, 12);
            Vector3 W(Vector2 p) => new Vector3(mid.x, 0f, mid.z) + along * p.x + Vector3.up * p.y;
            Vector3 centre = W(new Vector2(0f, spring));
            for (int i = 0; i < inner.Count - 1; i++)
            {
                Vector3 i0 = W(inner[i]), i1 = W(inner[i + 1]), o0 = W(outer[i]), o1 = W(outer[i + 1]);
                mb.Quad(0, i0 - side, i0 + side, i1 + side, i1 - side, centre - (i0 + i1) * 0.5f);
                mb.Quad(0, o0 - side, o0 + side, o1 + side, o1 - side, (o0 + o1) * 0.5f - centre);
                mb.Quad(0, i0 + side, o0 + side, o1 + side, i1 + side, side);
                mb.Quad(0, i0 - side, o0 - side, o1 - side, i1 - side, -side);
            }
        }

        #endregion

        #region Dais

        private static void BuildDais()
        {
            Transform g = Group("Dais", root);
            var mb = new MeshBuild(2); // white marble treads and risers
            for (int i = 0; i < DaisSteps; i++)
            {
                float z0 = DaisFront + i * StepRun, y1 = (i + 1) * StepRise;
                float hx = DaisHalfWidth - i * 0.15f;
                Vector3 c = new Vector3(0f, y1 * 0.5f, (z0 + DaisBack) * 0.5f);
                mb.Box(1, c, Vector3.right, Vector3.forward, new Vector3(hx, y1 * 0.5f, (DaisBack - z0) * 0.5f));
                mb.FlatQuad(0, -hx + 0.12f, z0 + 0.12f, hx - 0.12f, DaisBack - 0.12f, y1 + 0.003f);
            }
            GameObject dais = Piece("Dais_Steps", g, new Vector3(0f, 0f, (DaisFront + DaisBack) * 0.5f), 0f, mb, marble, marble);
            for (int i = 0; i < DaisSteps; i++)
            {
                float z0 = DaisFront + i * StepRun, y1 = (i + 1) * StepRise;
                float hx = DaisHalfWidth - i * 0.15f;
                var box = dais.AddComponent<BoxCollider>();
                box.center = new Vector3(0f, y1 * 0.5f, (z0 + DaisBack) * 0.5f - dais.transform.position.z);
                box.size = new Vector3(hx * 2f, y1, DaisBack - z0);
            }
        }

        #endregion

        #region Throne, chandeliers, banners and props

        private static void BuildFurniture()
        {
            Transform g = Group("Furniture", root);

            GameObject throne = PlaceModel("Throne_Gothic", g, ThroneSpot, 0f, 1f);
            if (throne != null)
            {
                var box = throne.AddComponent<BoxCollider>();
                box.center = new Vector3(0f, 2.2f, 0f);
                box.size = new Vector3(3.9f, 4.4f, 2.9f);
            }

            // Candelabras flanking the throne and the foot of the steps
            foreach (Vector3 p in new[] { new Vector3(-4.6f, 1.2f, 37.4f), new Vector3(4.6f, 1.2f, 37.4f), new Vector3(-12.2f, 0f, 29.6f), new Vector3(12.2f, 0f, 29.6f) })
            {
                GameObject c = PlaceModel("Candelabra", g, p, 0f, 1.25f);
                if (c == null) continue;
                var cap = c.AddComponent<CapsuleCollider>();
                cap.radius = 0.45f;
                cap.height = 2.6f;
                cap.center = new Vector3(0f, 1.3f, 0f);
            }

            // Ring chandeliers over the nave; a collider on each ring lets the camera cut-away hide it
            Transform ch = Group("Chandeliers", g);
            foreach (float z in ChandelierZ)
            {
                GameObject c = PlaceModel("Chandelier", ch, new Vector3(0f, ChandelierY, z), 15f, 1.35f);
                if (c == null) continue;
                var box = c.AddComponent<BoxCollider>();
                box.center = new Vector3(0f, 0.25f, 0f);
                box.size = new Vector3(3.8f, 1.6f, 3.8f);
            }

            // Two great banners on the back wall either side of the stained glass
            foreach (float x in new[] { -10.5f, 10.5f })
            {
                PlaceModel("Banner_Dragon", g, new Vector3(x, 13.6f, NorthZ - 0.25f), 0f, 1.45f);
            }

            // Wooden benches (village pack) under the aisle windows
            Transform benches = Group("Benches", g);
            for (int side = -1; side <= 1; side += 2)
            {
                for (int b = 1; b < Bays - 1; b++)
                {
                    if (b % 2 == 0) continue;
                    float z = (SupportZ(b) + SupportZ(b + 1)) * 0.5f;
                    PlaceProp(benches, "Assets/PREFABS/Village/Village_Bench.prefab", new Vector3(side * (InnerX - 1.1f), 0f, z), side < 0 ? 90f : -90f, 1.2f);
                }
            }

            // Sunlight falling through the west windows
            Transform shafts = Group("Light_Shafts", g);
            for (int b = 1; b < Bays; b++)
            {
                float z = (SupportZ(b) + SupportZ(b + 1)) * 0.5f;
                var mb = new MeshBuild(1);
                LightShaft(mb, new Vector3(-InnerX + 0.1f, 0f, z), 1.25f, 3.2f, 10.5f);
                GameObject s = Piece("Shaft_" + b, shafts, new Vector3(-InnerX, 0f, z), 0f, mb, shaft);
                s.isStatic = false;
                var r = s.GetComponent<MeshRenderer>();
                r.shadowCastingMode = ShadowCastingMode.Off;
                r.receiveShadows = false;
            }
        }

        /// <summary>A slanted see-through sheet from a west window down to its patch of sunlight on the floor.</summary>
        private static void LightShaft(MeshBuild mb, Vector3 foot, float hw, float y0, float y1)
        {
            Vector3 d = sunDir;
            Vector3 Floor(Vector3 p) => p + d * (p.y / -d.y);
            Vector3 a = foot + new Vector3(0f, y1, -hw), b = foot + new Vector3(0f, y1, hw);
            Vector3 c = Floor(foot + new Vector3(0f, y0, hw)), e = Floor(foot + new Vector3(0f, y0, -hw));
            c.y = e.y = 0.05f;
            mb.Quad(0, a, b, c, e, Vector3.up, new[] { new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(1f, 0f), new Vector2(0f, 0f) });
            Vector3 a2 = foot + new Vector3(0f, y0, -hw), b2 = foot + new Vector3(0f, y0, hw);
            Vector3 c2 = Floor(b2), e2 = Floor(a2);
            Vector3 c1 = Floor(foot + new Vector3(0f, y1, hw)), e1 = Floor(foot + new Vector3(0f, y1, -hw));
            c1.y = e1.y = c2.y = e2.y = 0.05f;
            mb.Quad(0, a, e1, c1, b, Vector3.up, new[] { new Vector2(0f, 1f), new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(1f, 1f) });
        }

        #endregion

        #region Lights and mood

        private static void BuildLights()
        {
            Transform g = Group("Lights", root);
            Color candle = new Color(1f, 0.72f, 0.42f);
            foreach (float z in ChandelierZ)
            {
                AddLight(g, "Chandelier_Light", new Vector3(0f, ChandelierY - 0.2f, z), candle, 2.2f, 24f);
            }
            AddLight(g, "Candelabra_Light_W", new Vector3(-4.6f, 4.8f, 36.6f), candle, 1.6f, 9f);
            AddLight(g, "Candelabra_Light_E", new Vector3(4.6f, 4.8f, 36.6f), candle, 1.6f, 9f);
            AddLight(g, "StainedGlass_Glow", new Vector3(0f, 8.5f, NorthZ - 4f), new Color(0.75f, 0.45f, 0.95f), 1.2f, 14f);
            // Aisle lights so the windows' side stays bright in the follow camera
            for (int side = -1; side <= 1; side += 2)
            {
                foreach (float z in new[] { -30f, 0f, 30f })
                {
                    AddLight(g, "Aisle_Light", new Vector3(side * 32f, 6f, z), new Color(1f, 0.86f, 0.68f), 1.1f, 16f);
                }
            }
        }

        private static void AddLight(Transform parent, string name, Vector3 pos, Color color, float intensity, float range)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = pos;
            var l = go.AddComponent<Light>();
            l.type = LightType.Point;
            l.color = color;
            l.intensity = intensity;
            l.range = range;
            l.shadows = LightShadows.None;
        }

        /// <summary>Warm sunlit hall instead of the old cold teal court; the lava phase still turns it red.</summary>
        private static void SetMood()
        {
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.52f, 0.48f, 0.42f);
            RenderSettings.ambientEquatorColor = new Color(0.38f, 0.34f, 0.29f);
            RenderSettings.ambientGroundColor = new Color(0.22f, 0.19f, 0.16f);
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = new Color(0.36f, 0.31f, 0.26f);
            RenderSettings.fogStartDistance = 55f;
            RenderSettings.fogEndDistance = 170f;

            Transform sun = FindPath("Directional Light");
            if (sun != null)
            {
                sun.rotation = Quaternion.LookRotation(sunDir, Vector3.up);
                var l = sun.GetComponent<Light>();
                if (l != null)
                {
                    l.color = new Color(1f, 0.88f, 0.70f);
                    l.intensity = 1.25f;
                    EditorUtility.SetDirty(l);
                }
            }
            SetLight("CrownLight_Center", new Color(1f, 0.80f, 0.55f), 2.2f);
            SetLight("CrownLight_Throne", new Color(1f, 0.76f, 0.45f), 2.4f);

            Transform cam = FindPath("Main Camera");
            if (cam != null)
            {
                var c = cam.GetComponent<Camera>();
                if (c != null)
                {
                    c.backgroundColor = new Color(0.10f, 0.085f, 0.07f);
                    EditorUtility.SetDirty(c);
                }
            }
        }

        private static void SetLight(string path, Color color, float intensity)
        {
            Transform t = FindPath(path);
            var l = t != null ? t.GetComponent<Light>() : null;
            if (l == null) return;
            l.color = color;
            l.intensity = intensity;
            EditorUtility.SetDirty(l);
        }

        #endregion

        #region Old shell, gameplay objects

        /// <summary>Switches off the old cube walls, braziers, pillars, torches, dais, throne and carpet (kept, inactive).</summary>
        private static void RetireOldShell()
        {
            SetActive("Walls", false);
            SetActive("Throne_Col_L", false);
            SetActive("Throne_Col_R", false);
            SetActive("Throne_Dais", false);
            SetActive("Zone_Dressing/Pillar_Rows", false);
            SetActive("Zone_Dressing/Torches", false);
            SetActive("Zone_Dressing/Throne", false);
            SetActive("Zone_Dressing/Carpet", false);
            SetActive("Door_ThroneRoom_CastleHall/Door_Wall_Fill", false);

            // The floor collider stays for raycasts and the nav mesh; the marble chunks draw the floor now
            Transform f = FindPath("ThroneRoom_Floor");
            if (f != null)
            {
                var r = f.GetComponent<MeshRenderer>();
                if (r != null) r.enabled = false;
            }
        }

        private static void PlaceGameplay()
        {
            // The encounter area (and so the grid's limits) follows the new walls: x -36..36, z -3..44
            Transform trigger = FindPath("CrownHall_Encounter_Trigger");
            if (trigger != null)
            {
                var box = trigger.GetComponent<BoxCollider>();
                if (box != null)
                {
                    const float south = -3f;
                    box.size = new Vector3(InnerX * 2f, box.size.y, NorthZ - south);
                    box.center = new Vector3(0f, box.center.y, (NorthZ + south) * 0.5f - trigger.position.z);
                    EditorUtility.SetDirty(box);
                }
            }

            // The royal chest stands on the new dais top, in front of the throne
            Transform chest = FindPath("CrownHall_Treasure_Chest");
            if (chest != null)
            {
                Vector3 p = chest.position;
                chest.position = new Vector3(p.x, p.y, 34.2f);
            }

            // The exit sign hangs flat on the wall above the door
            SignAnchor("Door_ThroneRoom_CastleHall", new Vector3(0f, doorTop + 1.6f, SouthZ + 0.25f));
        }

        private static void SignAnchor(string doorPath, Vector3 world)
        {
            Transform door = FindPath(doorPath);
            if (door == null) return;
            Transform anchor = door.Find("Sign_Anchor");
            if (anchor == null)
            {
                anchor = new GameObject("Sign_Anchor").transform;
                anchor.SetParent(door, false);
            }
            anchor.position = world;
            anchor.rotation = door.rotation;
        }

        private static void SetActive(string path, bool active)
        {
            Transform t = FindPath(path);
            if (t != null) t.gameObject.SetActive(active);
            else Debug.LogWarning("[ThroneRoomRebuild] Not found: " + path);
        }

        private static Transform FindPath(string path)
        {
            string[] parts = path.Split('/');
            Scene scene = SceneManager.GetActiveScene();
            foreach (GameObject go in scene.GetRootGameObjects())
            {
                if (go.name != parts[0]) continue;
                Transform t = go.transform;
                for (int i = 1; i < parts.Length && t != null; i++) t = t.Find(parts[i]);
                if (t != null) return t;
            }
            return null;
        }

        #endregion

        #region Scene helpers

        private static Transform Group(string name, Transform parent)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            return go.transform;
        }

        private static GameObject Piece(string name, Transform parent, Vector3 pos, float yaw, MeshBuild mb, params Material[] mats)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = pos;
            go.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
            go.isStatic = true;
            Mesh mesh = mb.ToMesh(go.transform, name);
            meshes.Add(mesh);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            var used = new Material[mesh.subMeshCount];
            for (int i = 0; i < used.Length; i++) used[i] = mats[Mathf.Min(i, mats.Length - 1)];
            r.sharedMaterials = used;
            return go;
        }

        /// <summary>Places one of the Blender models (Assets/Models/ThroneRoom) by its origin.</summary>
        private static GameObject PlaceModel(string model, Transform parent, Vector3 pos, float yaw, float scale)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(ModelDir + "/" + model + ".fbx");
            if (prefab == null) { Debug.LogWarning("[ThroneRoomRebuild] Missing model " + model); return null; }
            var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
            go.name = model;
            go.transform.position = pos;
            go.transform.rotation = Quaternion.Euler(0f, yaw + 180f, 0f) * prefab.transform.rotation;   // the FBX front looks along +Z
            go.transform.localScale = prefab.transform.localScale * scale;
            foreach (Transform t in go.GetComponentsInChildren<Transform>(true)) t.gameObject.isStatic = true;
            return go;
        }

        /// <summary>
        /// Places a pack prefab so its renderers' footprint centre sits on <paramref name="at"/> (xz) and its base on
        /// at.y; several pack prefabs keep their mesh far from the prefab origin.
        /// </summary>
        private static GameObject PlaceProp(Transform parent, string path, Vector3 at, float yaw, float scale)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (prefab == null) { Debug.LogWarning("[ThroneRoomRebuild] Missing prefab " + path); return null; }
            var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
            go.transform.localScale = prefab.transform.localScale * scale;
            go.transform.rotation = Quaternion.Euler(0f, yaw, 0f) * prefab.transform.rotation;
            go.transform.position = Vector3.zero;
            Bounds b = default;
            bool any = false;
            foreach (Renderer r in go.GetComponentsInChildren<Renderer>())
            {
                if (!any) { b = r.bounds; any = true; }
                else b.Encapsulate(r.bounds);
            }
            if (any) go.transform.position = new Vector3(at.x - b.center.x, at.y - b.min.y, at.z - b.center.z);
            else go.transform.position = at;
            return go;
        }

        private static void SaveMeshes()
        {
            EnsureFolder(ModelDir);
            AssetDatabase.DeleteAsset(MeshAsset);
            AssetDatabase.CreateAsset(meshes[0], MeshAsset);
            for (int i = 1; i < meshes.Count; i++) AssetDatabase.AddObjectToAsset(meshes[i], MeshAsset);
            AssetDatabase.ImportAsset(MeshAsset);
        }

        /// <summary>Pointed (two-centred) arch outline from the left springing over the apex to the right, as (offset, y).</summary>
        private static List<Vector2> Pointed(float hw, float spring, float rise, int segs)
        {
            float r = (hw * hw + rise * rise) / (2f * hw);
            float cx = r - hw;
            float aEnd = Mathf.Acos(Mathf.Clamp(-cx / r, -1f, 1f));
            var left = new List<Vector2>();
            for (int i = 0; i <= segs; i++)
            {
                float a = Mathf.PI - (Mathf.PI - aEnd) * i / segs;
                left.Add(new Vector2(cx + r * Mathf.Cos(a), spring + r * Mathf.Sin(a)));
            }
            left[segs] = new Vector2(0f, spring + rise);
            var all = new List<Vector2>(left);
            for (int i = segs - 1; i >= 0; i--) all.Add(new Vector2(-left[i].x, left[i].y));
            return all;
        }

        #endregion

        #region Models

        private static void ImportModels()
        {
            var mats = new Dictionary<string, Material>
            {
                { "Throne_Wood", Lit("M_TR_ThroneWood", null, null, new Color(0.30f, 0.17f, 0.11f), 0.35f) },
                { "Throne_WoodDark", Lit("M_TR_ThroneWoodDark", null, null, new Color(0.16f, 0.09f, 0.06f), 0.3f) },
                { "Throne_Stone", Lit("M_TR_ThroneStone", null, null, new Color(0.42f, 0.40f, 0.38f), 0.2f) },
                { "Throne_Gold", gold },
                { "Throne_Velvet", Lit("M_TR_Velvet", null, null, new Color(0.55f, 0.04f, 0.06f), 0.12f) },
                { "Throne_Ruby", Lit("M_TR_Ruby", null, null, new Color(0.85f, 0.05f, 0.12f), 0.85f, new Color(0.45f, 0f, 0.05f)) },
                { "Throne_Iron", iron },
                { "Throne_Candle", Lit("M_TR_Candle", null, null, new Color(0.95f, 0.90f, 0.78f), 0.25f, new Color(0.18f, 0.12f, 0.05f)) },
                { "Throne_Flame", Lit("M_TR_Flame", null, null, new Color(1f, 0.8f, 0.45f), 0f, new Color(2.6f, 1.5f, 0.55f)) },
                { "Throne_BannerRed", Lit("M_TR_BannerRed", null, null, new Color(0.60f, 0.05f, 0.06f), 0.08f) },
            };
            foreach (string model in new[] { "Throne_Gothic", "Chandelier", "Candelabra", "Banner_Dragon" })
            {
                string path = ModelDir + "/" + model + ".fbx";
                var importer = AssetImporter.GetAtPath(path) as ModelImporter;
                if (importer == null) { Debug.LogWarning("[ThroneRoomRebuild] No importer for " + path); continue; }
                importer.globalScale = 1f;
                importer.useFileScale = true;
                importer.importAnimation = false;
                importer.animationType = ModelImporterAnimationType.None;
                importer.importCameras = false;
                importer.importLights = false;
                importer.importNormals = ModelImporterNormals.Import;
                importer.addCollider = false;
                importer.isReadable = false;
                importer.materialImportMode = ModelImporterMaterialImportMode.ImportViaMaterialDescription;
                foreach (var pair in mats)
                {
                    if (pair.Value != null) importer.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), pair.Key), pair.Value);
                }
                importer.SaveAndReimport();
            }
        }

        #endregion

        #region Materials and textures

        private static void BuildTextures()
        {
            EnsureFolder(TexDir);
            // Pale warm ashlar, five courses per 4 m
            StoneTexture(WallTex, WallNormal, new[] { 1f, 0.8f, 1f, 0.9f }, 1.3f, 2.6f, 0.014f, 0.035f, 20261111, 0.07f, 0.02f,
                new Color(0.84f, 0.81f, 0.74f), new Color(0.76f, 0.72f, 0.65f), new Color(0.58f, 0.54f, 0.48f), new Color(0.88f, 0.86f, 0.80f), 0.25f);
            MarbleTexture(MarbleTex, new Color(0.95f, 0.94f, 0.91f), new Color(0.74f, 0.73f, 0.72f), 20261112);
            FloorTexture(FloorTex, FloorNormal);
            QuarryTexture(QuarryTex);
            StainedGlassTexture(StainedTex);
            ShaftTexture(ShaftTex);
        }

        private static void BuildMaterials()
        {
            EnsureFolder(MatDir);
            Texture2D wallTex = AssetDatabase.LoadAssetAtPath<Texture2D>(WallTex);
            Texture2D wallNrm = AssetDatabase.LoadAssetAtPath<Texture2D>(WallNormal);
            Texture2D floorTex = AssetDatabase.LoadAssetAtPath<Texture2D>(FloorTex);
            Texture2D floorNrm = AssetDatabase.LoadAssetAtPath<Texture2D>(FloorNormal);
            Texture2D marbleTex = AssetDatabase.LoadAssetAtPath<Texture2D>(MarbleTex);

            stone = Lit("M_TR_WallStone", wallTex, wallNrm, Color.white, 0.08f);
            marble = Lit("M_TR_WhiteMarble", marbleTex, null, Color.white, 0.45f);
            floor = Lit("M_TR_FloorMarble", floorTex, floorNrm, Color.white, 0.55f);
            carpet = AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/Zones/M_Zone_CarpetRed.mat");
            carpetTrim = AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/Zones/M_Zone_CarpetTrim.mat");
            quarry = Lit("M_TR_WindowGlass", AssetDatabase.LoadAssetAtPath<Texture2D>(QuarryTex), null, new Color(0.9f, 0.88f, 0.8f), 0.6f, new Color(1.25f, 1.12f, 0.9f));
            quarry.SetTexture("_EmissionMap", AssetDatabase.LoadAssetAtPath<Texture2D>(QuarryTex));
            stained = Lit("M_TR_StainedGlass", AssetDatabase.LoadAssetAtPath<Texture2D>(StainedTex), null, Color.white, 0.6f, new Color(1.5f, 1.5f, 1.5f));
            stained.SetTexture("_EmissionMap", AssetDatabase.LoadAssetAtPath<Texture2D>(StainedTex));
            outerGround = Lit("M_TR_OuterGround", null, null, new Color(0.07f, 0.06f, 0.05f), 0f);
            iron = Lit("M_TR_Iron", null, null, new Color(0.10f, 0.10f, 0.11f), 0.45f);
            iron.SetFloat("_Metallic", 0.7f);
            gold = Lit("M_TR_Gold", null, null, new Color(1f, 0.74f, 0.30f), 0.6f, new Color(0.10f, 0.06f, 0.01f));
            gold.SetFloat("_Metallic", 0.85f);
            shaft = ShaftMaterial(AssetDatabase.LoadAssetAtPath<Texture2D>(ShaftTex));
            AssetDatabase.SaveAssets();
        }

        private static Material Lit(string name, Texture2D tex, Texture2D normal, Color tint, float smooth, Color? emission = null)
        {
            string path = MatDir + "/" + name + ".mat";
            Material m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null)
            {
                m = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                AssetDatabase.CreateAsset(m, path);
            }
            m.SetTexture("_BaseMap", tex);
            m.mainTexture = tex;
            m.SetColor("_BaseColor", tint);
            if (normal != null)
            {
                m.SetTexture("_BumpMap", normal);
                m.SetFloat("_BumpScale", 1f);
                m.EnableKeyword("_NORMALMAP");
            }
            else
            {
                m.SetTexture("_BumpMap", null);
                m.DisableKeyword("_NORMALMAP");
            }
            m.SetFloat("_Smoothness", smooth);
            m.SetFloat("_Metallic", 0f);
            if (emission.HasValue)
            {
                m.SetColor("_EmissionColor", emission.Value);
                m.EnableKeyword("_EMISSION");
                m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
            }
            else
            {
                m.SetColor("_EmissionColor", Color.black);
                m.DisableKeyword("_EMISSION");
            }
            EditorUtility.SetDirty(m);
            return m;
        }

        /// <summary>Additive, unlit, double-sided sheet for the window light shafts.</summary>
        private static Material ShaftMaterial(Texture2D tex)
        {
            string path = MatDir + "/M_TR_LightShaft.mat";
            Material m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null)
            {
                m = new Material(Shader.Find("Universal Render Pipeline/Unlit"));
                AssetDatabase.CreateAsset(m, path);
            }
            m.SetTexture("_BaseMap", tex);
            m.mainTexture = tex;
            m.SetColor("_BaseColor", new Color(1f, 0.86f, 0.62f, 0.16f));
            m.SetFloat("_Surface", 1f);
            m.SetFloat("_Blend", 2f);   // additive
            m.SetFloat("_Cull", 0f);
            m.SetFloat("_ZWrite", 0f);
            m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            m.SetFloat("_DstBlend", (float)BlendMode.One);
            m.SetFloat("_SrcBlendAlpha", (float)BlendMode.One);
            m.SetFloat("_DstBlendAlpha", (float)BlendMode.One);
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m.SetOverrideTag("RenderType", "Transparent");
            m.renderQueue = (int)RenderQueue.Transparent;
            EditorUtility.SetDirty(m);
            return m;
        }

        /// <summary>
        /// Paints a tileable stone texture (block courses in running bond with rounded corners, joints and a pale rim)
        /// covering <see cref="StoneTile"/> metres, plus a normal map from the block bevels.
        /// </summary>
        private static void StoneTexture(string albedoPath, string normalPath, float[] rowHeights, float minLen, float maxLen, float mortar, float bevel, int seed,
            float tintSpread, float wobble, Color stoneA, Color stoneB, Color joint, Color rim, float rimStrength)
        {
            int rows = rowHeights.Length;
            var rowEdges = new float[rows + 1];
            float sum = 0f;
            foreach (float rh in rowHeights) sum += rh;
            for (int r = 0; r < rows; r++) rowEdges[r + 1] = rowEdges[r] + rowHeights[r] / sum * StoneTile;
            const int size = 1024;
            const float corner = 0.08f;
            var rng = new System.Random(seed);
            var courses = new List<float>[rows];
            var tints = new List<float>[rows];
            for (int r = 0; r < rows; r++)
            {
                var edges = new List<float>();
                var tint = new List<float>();
                float start = (float)rng.NextDouble() * minLen;
                float x = start;
                while (true)
                {
                    edges.Add(x);
                    tint.Add(1f - tintSpread + (float)rng.NextDouble() * tintSpread * 2f);
                    float w = minLen + (float)rng.NextDouble() * (maxLen - minLen);
                    if (x + w > start + StoneTile - minLen) break;
                    x += w;
                }
                edges.Add(start + StoneTile);
                courses[r] = edges;
                tints[r] = tint;
            }

            var height = new float[size * size];
            var albedo = new Color[size * size];
            for (int py = 0; py < size; py++)
            {
                float y0 = (py + 0.5f) / size * StoneTile;
                for (int px = 0; px < size; px++)
                {
                    float x0 = (px + 0.5f) / size * StoneTile;
                    float x = Mathf.Repeat(x0 + (TileNoise(x0, y0, 0.5f, seed + 61) - 0.5f) * 2f * wobble, StoneTile);
                    float y = Mathf.Repeat(y0 + (TileNoise(x0, y0, 0.5f, seed + 67) - 0.5f) * 2f * wobble, StoneTile);
                    int r = 0;
                    while (r < rows - 1 && y >= rowEdges[r + 1]) r++;
                    float dy = Mathf.Min(y - rowEdges[r], rowEdges[r + 1] - y);
                    List<float> edges = courses[r];
                    float xs = x < edges[0] ? x + StoneTile : x;
                    int k = 0;
                    while (k < edges.Count - 2 && xs >= edges[k + 1]) k++;
                    float dx = Mathf.Min(xs - edges[k], edges[k + 1] - xs);
                    float edgeDist = dx < corner && dy < corner
                        ? corner - new Vector2(corner - dx, corner - dy).magnitude
                        : Mathf.Min(dx, dy);
                    float d = edgeDist - mortar;

                    float n1 = TileNoise(x, y, 1f, seed + 11) * 0.5f + TileNoise(x, y, 0.5f, seed + 23) * 0.3f + TileNoise(x, y, 0.25f, seed + 5) * 0.2f;
                    float n2 = TileNoise(x, y, 0.4f, seed + 37) * 0.6f + TileNoise(x, y, 0.2f, seed + 41) * 0.25f + TileNoise(x, y, 0.1f, seed + 43) * 0.15f;
                    int idx = py * size + px;
                    if (d <= 0f)
                    {
                        height[idx] = 0f;
                        albedo[idx] = joint * (0.9f + 0.2f * n2);
                        albedo[idx].a = 1f;
                        continue;
                    }
                    float edge = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(d / bevel));
                    height[idx] = edge * (0.88f + 0.12f * n1) - (d < bevel ? 0.2f * n2 * (1f - edge) : 0f);
                    float tint = tints[r][Mathf.Min(k, tints[r].Count - 1)];
                    Color c = Color.Lerp(stoneB, stoneA, n1) * tint;
                    c = Color.Lerp(c, c * 0.93f, Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((n2 - 0.55f) * 4f)));
                    float rimT = Mathf.Clamp01(1f - Mathf.Abs(d - 0.03f) / 0.02f);
                    c = Color.Lerp(c, rim, rimT * rimStrength);
                    c = Color.Lerp(joint, c, 0.4f + 0.6f * edge);
                    c.a = 1f;
                    albedo[idx] = c;
                }
            }
            SaveTexture(albedoPath, albedo, size, false);
            SaveTexture(normalPath, NormalsFrom(height, size, 2.5f), size, true);
        }

        private static float Veins(float x, float y, int seed)
        {
            // Tileable warped stripes: the warp is tileable noise, the stripe frequency a whole number per tile
            float warp = TileNoise(x, y, 1f, seed + 3) * 1.4f + TileNoise(x, y, 0.5f, seed + 7) * 0.6f + TileNoise(x, y, 0.25f, seed + 9) * 0.3f;
            float v = Mathf.Sin((x / StoneTile * 2f + y / StoneTile * 1f) * Mathf.PI * 2f + warp * 4.5f);
            float vein = Mathf.Pow(1f - Mathf.Abs(v), 14f);
            float v2 = Mathf.Sin((x / StoneTile * 1f - y / StoneTile * 3f) * Mathf.PI * 2f + warp * 6f + 1.3f);
            vein = Mathf.Max(vein, Mathf.Pow(1f - Mathf.Abs(v2), 22f) * 0.6f);
            return vein;
        }

        private static void MarbleTexture(string path, Color baseColor, Color veinColor, int seed)
        {
            const int size = 1024;
            var px = new Color[size * size];
            for (int py = 0; py < size; py++)
            {
                float y = (py + 0.5f) / size * StoneTile;
                for (int pxi = 0; pxi < size; pxi++)
                {
                    float x = (pxi + 0.5f) / size * StoneTile;
                    float cloud = TileNoise(x, y, 0.5f, seed + 21) * 0.6f + TileNoise(x, y, 0.25f, seed + 29) * 0.4f;
                    Color c = Color.Lerp(baseColor * 0.965f, baseColor, cloud);
                    c = Color.Lerp(c, veinColor, Veins(x, y, seed) * 0.55f);
                    c.a = 1f;
                    px[py * size + pxi] = c;
                }
            }
            SaveTexture(path, px, size, false);
        }

        /// <summary>Polished floor: 2 m slabs in a checker of cream and warm grey marble with fine joints.</summary>
        private static void FloorTexture(string albedoPath, string normalPath)
        {
            const int size = 1024;
            const float slab = 2f, joint = 0.012f, bevel = 0.03f;
            var px = new Color[size * size];
            var height = new float[size * size];
            Color cream = new Color(0.86f, 0.82f, 0.74f), grey = new Color(0.58f, 0.54f, 0.49f);
            for (int py = 0; py < size; py++)
            {
                float y = (py + 0.5f) / size * StoneTile;
                for (int pxi = 0; pxi < size; pxi++)
                {
                    float x = (pxi + 0.5f) / size * StoneTile;
                    int cx = Mathf.FloorToInt(x / slab), cy = Mathf.FloorToInt(y / slab);
                    bool dark = (cx + cy) % 2 == 1;
                    float dx = Mathf.Min(x - cx * slab, (cx + 1) * slab - x);
                    float dy = Mathf.Min(y - cy * slab, (cy + 1) * slab - y);
                    float d = Mathf.Min(dx, dy) - joint;
                    int idx = py * size + pxi;
                    if (d <= 0f)
                    {
                        px[idx] = new Color(0.30f, 0.27f, 0.23f, 1f);
                        height[idx] = 0f;
                        continue;
                    }
                    int seed = dark ? 41 : 17;
                    float cloud = TileNoise(x, y, 0.5f, seed + 21) * 0.6f + TileNoise(x, y, 0.25f, seed + 29) * 0.4f;
                    Color b = dark ? grey : cream;
                    Color c = Color.Lerp(b * 0.95f, b * 1.03f, cloud);
                    c = Color.Lerp(c, dark ? new Color(0.36f, 0.33f, 0.30f) : new Color(0.66f, 0.62f, 0.56f), Veins(x + (dark ? 1.3f : 0f), y, seed) * 0.5f);
                    float e = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(d / bevel));
                    c = Color.Lerp(c * 0.8f, c, e);
                    c.a = 1f;
                    px[idx] = c;
                    height[idx] = e;
                }
            }
            SaveTexture(albedoPath, px, size, false);
            SaveTexture(normalPath, NormalsFrom(height, size, 3f), size, true);
        }

        /// <summary>Diamond leaded panes of pale warm glass; one repeat per 0.9 m of window.</summary>
        private static void QuarryTexture(string path)
        {
            const int size = 512;
            var px = new Color[size * size];
            const int diamonds = 3;
            for (int py = 0; py < size; py++)
            {
                for (int pxi = 0; pxi < size; pxi++)
                {
                    float u = (pxi + 0.5f) / size * diamonds, v = (py + 0.5f) / size * diamonds;
                    float a = u + v * 0.62f, b = u - v * 0.62f;   // tall diamonds
                    float fa = Mathf.Abs(a - Mathf.Round(a)), fb = Mathf.Abs(b - Mathf.Round(b));
                    float lead = Mathf.Min(fa, fb);
                    int ca = Mathf.FloorToInt(a), cb = Mathf.FloorToInt(b);
                    float h = Hash(ca + 50, cb + 50, 997, 77);
                    Color glass = Color.Lerp(new Color(0.93f, 0.90f, 0.78f), new Color(0.84f, 0.88f, 0.86f), h);
                    float shine = Mathf.Clamp01(1f - (fa + fb) * 1.4f) * 0.08f;
                    Color c = lead < 0.035f ? new Color(0.12f, 0.11f, 0.10f) : glass + new Color(shine, shine, shine);
                    c.a = 1f;
                    px[py * size + pxi] = c;
                }
            }
            SaveTexture(path, px, size, false);
        }

        /// <summary>Stained glass for the great window: cells of jewel colours in lead, a golden rose and a ruby border.</summary>
        private static void StainedGlassTexture(string path)
        {
            const int w = 512, h = 1024;
            var rng = new System.Random(20261113);
            var seeds = new List<Vector2>();
            for (int i = 0; i < 260; i++) seeds.Add(new Vector2((float)rng.NextDouble(), (float)rng.NextDouble()));
            Color[] palette =
            {
                new Color(0.10f, 0.22f, 0.65f), new Color(0.14f, 0.30f, 0.78f), new Color(0.08f, 0.16f, 0.48f),
                new Color(0.70f, 0.08f, 0.10f), new Color(0.55f, 0.06f, 0.20f), new Color(0.95f, 0.70f, 0.18f),
                new Color(0.18f, 0.50f, 0.25f), new Color(0.45f, 0.18f, 0.60f),
            };
            var px = new Color[w * h];
            for (int py = 0; py < h; py++)
            {
                for (int pxi = 0; pxi < w; pxi++)
                {
                    float u = (pxi + 0.5f) / w, v = (py + 0.5f) / h;
                    Vector2 p = new Vector2(u, v * 2f);
                    float d1 = 9f, d2 = 9f;
                    int best = 0;
                    for (int i = 0; i < seeds.Count; i++)
                    {
                        Vector2 s = new Vector2(seeds[i].x, seeds[i].y * 2f);
                        float d = (s - p).sqrMagnitude;
                        if (d < d1) { d2 = d1; d1 = d; best = i; }
                        else if (d < d2) d2 = d;
                    }
                    float edge = Mathf.Sqrt(d2) - Mathf.Sqrt(d1);
                    Vector2 sc = seeds[best];
                    // design: a golden rose in the head, ruby and gold border, blues and greens elsewhere
                    Vector2 rose = new Vector2(0.5f, 0.86f * 2f);
                    float rd = (new Vector2(sc.x, sc.y * 2f) - rose).magnitude;
                    Color c;
                    if (rd < 0.08f) c = palette[5];
                    else if (rd < 0.2f) c = (best % 3 == 0) ? palette[3] : palette[5] * 0.9f;
                    else if (rd < 0.3f) c = palette[best % 2 == 0 ? 0 : 7];
                    else if (sc.x < 0.1f || sc.x > 0.9f) c = (best % 2 == 0) ? palette[3] : palette[4];
                    else if (Mathf.Abs(sc.x - 0.5f) < 0.07f && sc.y < 0.7f) c = palette[5];
                    else c = palette[(best * 7) % 3] * (0.85f + 0.3f * (float)((best * 13) % 10) / 10f);
                    if (best % 11 == 0 && rd >= 0.3f) c = palette[6];
                    float lead = 0.006f;
                    if (edge < lead) c = new Color(0.06f, 0.05f, 0.05f);
                    // horizontal saddle-bar lines every 1/6 of the height
                    if (Mathf.Abs(Mathf.Repeat(v * 6f, 1f)) < 0.006f) c = new Color(0.06f, 0.05f, 0.05f);
                    c.a = 1f;
                    px[py * w + pxi] = c;
                }
            }
            var tex = new Texture2D(w, h, TextureFormat.RGB24, false);
            tex.SetPixels(px);
            tex.Apply();
            File.WriteAllBytes(path, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.mipmapEnabled = true;
            importer.maxTextureSize = 1024;
            importer.SaveAndReimport();
        }

        private static void ShaftTexture(string path)
        {
            const int size = 128;
            var px = new Color[size * size];
            for (int py = 0; py < size; py++)
            {
                float v = (py + 0.5f) / size;
                for (int pxi = 0; pxi < size; pxi++)
                {
                    float u = (pxi + 0.5f) / size;
                    float side = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(Mathf.Min(u, 1f - u) * 5f));
                    float a = side * Mathf.Lerp(0.15f, 1f, v) * Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((1f - v) * 6f) + 0.2f);
                    px[py * size + pxi] = new Color(a, a, a, a);
                }
            }
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            tex.SetPixels(px);
            tex.Apply();
            File.WriteAllBytes(path, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.alphaIsTransparency = true;
            importer.SaveAndReimport();
        }

        private static Color[] NormalsFrom(float[] height, int size, float strength)
        {
            var normals = new Color[size * size];
            for (int py = 0; py < size; py++)
            {
                for (int px = 0; px < size; px++)
                {
                    float l = height[py * size + (px + size - 1) % size];
                    float rr = height[py * size + (px + 1) % size];
                    float dn = height[((py + size - 1) % size) * size + px];
                    float up = height[((py + 1) % size) * size + px];
                    Vector3 nrm = new Vector3((l - rr) * strength, (dn - up) * strength, 1f).normalized;
                    normals[py * size + px] = new Color(nrm.x * 0.5f + 0.5f, nrm.y * 0.5f + 0.5f, nrm.z * 0.5f + 0.5f, 1f);
                }
            }
            return normals;
        }

        private static void SaveTexture(string path, Color[] pixels, int size, bool normalMap)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGB24, false);
            tex.SetPixels(pixels);
            tex.Apply();
            File.WriteAllBytes(path, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            importer.textureType = normalMap ? TextureImporterType.NormalMap : TextureImporterType.Default;
            importer.sRGBTexture = !normalMap;
            importer.wrapMode = TextureWrapMode.Repeat;
            importer.mipmapEnabled = true;
            importer.maxTextureSize = 1024;
            importer.anisoLevel = 4;
            importer.SaveAndReimport();
        }

        private static float TileNoise(float x, float y, float cell, int seed)
        {
            int period = Mathf.Max(1, Mathf.RoundToInt(StoneTile / cell));
            float fx = x / StoneTile * period, fy = y / StoneTile * period;
            int x0 = Mathf.FloorToInt(fx), y0 = Mathf.FloorToInt(fy);
            float tx = fx - x0, ty = fy - y0;
            tx = tx * tx * (3f - 2f * tx);
            ty = ty * ty * (3f - 2f * ty);
            float a = Hash(x0, y0, period, seed), b = Hash(x0 + 1, y0, period, seed);
            float c = Hash(x0, y0 + 1, period, seed), d = Hash(x0 + 1, y0 + 1, period, seed);
            return Mathf.Lerp(Mathf.Lerp(a, b, tx), Mathf.Lerp(c, d, tx), ty);
        }

        private static float Hash(int x, int y, int period, int seed)
        {
            x = ((x % period) + period) % period;
            y = ((y % period) + period) % period;
            unchecked
            {
                int h = x * 374761393 + y * 668265263 + seed * 1442695041;
                h = (h ^ (h >> 13)) * 1274126177;
                return ((h ^ (h >> 16)) & 0xFFFF) / 65535f;
            }
        }

        private static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            string parent = Path.GetDirectoryName(path).Replace('\\', '/');
            EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
        }

        #endregion

        #region Screenshots

        /// <summary>Overview, top-down, throne close-up and follow-camera shots (batch mode renders through Camera.Render).</summary>
        public static void Screenshots(string dir, string tag)
        {
            Directory.CreateDirectory(dir);
            var camGo = new GameObject("ShotCam");
            Camera cam = camGo.AddComponent<Camera>();
            cam.fieldOfView = 40f;
            cam.farClipPlane = 800f;
            GameObject main = GameObject.Find("Main Camera");
            Camera mc = main != null ? main.GetComponent<Camera>() : null;
            if (mc != null) { cam.clearFlags = mc.clearFlags; cam.backgroundColor = mc.backgroundColor; main.SetActive(false); }
            bool fog = RenderSettings.fog;
            RenderSettings.fog = false;
            Shot(cam, new Vector3(0f, 95f, -110f), new Vector3(0f, 0f, 0f), dir + "/" + tag + "_overview.png", 1920, 1080);
            Shot(cam, new Vector3(0f, 165f, -2f), Vector3.zero, dir + "/" + tag + "_top.png", 1400, 1400, true);
            Shot(cam, new Vector3(-30f, 40f, -70f), new Vector3(0f, 2f, 10f), dir + "/" + tag + "_corner.png", 1920, 1080);
            RenderSettings.fog = fog;
            Shot(cam, new Vector3(6.5f, 5.2f, 24f), new Vector3(0f, 3.4f, 37f), dir + "/" + tag + "_throne.png", 1920, 1080);
            Shot(cam, new Vector3(0f, 6f, -36f), new Vector3(0f, 5f, 20f), dir + "/" + tag + "_nave.png", 1920, 1080);
            Shot(cam, new Vector3(14f, 4.5f, -20f), new Vector3(-36f, 7f, 0f), dir + "/" + tag + "_arcade.png", 1920, 1080);
            // In-game follow camera zoomed out (about 22 m), with the walls in front of the hero cut away as CameraFollow does
            Vector3[] targets = { new Vector3(0f, 0f, -42f), new Vector3(0f, 0f, -12f), new Vector3(0f, 0f, 18f), new Vector3(-31f, 0f, -6f), new Vector3(31f, 0f, 10f), new Vector3(4f, 0f, 30f) };
            for (int i = 0; i < targets.Length; i++)
            {
                Vector3 look = targets[i] + Vector3.up;
                Vector3 pos = targets[i] + new Vector3(-8f, 16f, -14f);
                var hidden = CutAway(look, pos);
                Shot(cam, pos, look, dir + "/" + tag + "_game" + (i + 1) + ".png", 1600, 900);
                foreach (var pair in hidden) pair.Key.shadowCastingMode = pair.Value;
            }
            Object.DestroyImmediate(camGo);
            if (main != null) main.SetActive(true);
        }

        private static Dictionary<Renderer, ShadowCastingMode> CutAway(Vector3 from, Vector3 to)
        {
            Physics.SyncTransforms();
            var hidden = new Dictionary<Renderer, ShadowCastingMode>();
            Vector3 d = to - from;
            foreach (RaycastHit hit in Physics.SphereCastAll(from, 0.6f, d.normalized, d.magnitude, ~(1 << 2), QueryTriggerInteraction.Ignore))
            {
                foreach (Renderer r in hit.collider.GetComponentsInChildren<Renderer>())
                {
                    if (r.bounds.Contains(from) || hidden.ContainsKey(r)) continue;
                    hidden[r] = r.shadowCastingMode;
                    r.shadowCastingMode = ShadowCastingMode.ShadowsOnly;
                }
            }
            return hidden;
        }

        private static void Shot(Camera cam, Vector3 pos, Vector3 look, string file, int w, int h, bool straightDown = false)
        {
            cam.transform.position = pos;
            if (straightDown) cam.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
            else cam.transform.LookAt(look);
            var rt = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32) { antiAliasing = 4 };
            cam.targetTexture = rt;
            cam.Render();
            RenderTexture.active = rt;
            var tex = new Texture2D(w, h, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, w, h), 0, 0);
            tex.Apply();
            File.WriteAllBytes(file, tex.EncodeToPNG());
            cam.targetTexture = null;
            RenderTexture.active = null;
            Object.DestroyImmediate(rt);
            Object.DestroyImmediate(tex);
        }

        #endregion

        #region Mesh building

        /// <summary>
        /// Collects faces in world space with world-space UVs (planar per face: x/z on flat faces, along/up on walls),
        /// then hands out a mesh in the local space of its GameObject.
        /// </summary>
        private class MeshBuild
        {
            private readonly List<Vector3> v = new List<Vector3>();
            private readonly List<Vector3> n = new List<Vector3>();
            private readonly List<Vector2> uv = new List<Vector2>();
            private readonly List<int>[] tris;
            private readonly Vector2[] tiles;

            public MeshBuild(int submeshes)
            {
                tris = new List<int>[submeshes];
                tiles = new Vector2[submeshes];
                for (int i = 0; i < submeshes; i++)
                {
                    tris[i] = new List<int>();
                    tiles[i] = new Vector2(StoneTile, StoneTile);
                }
            }

            /// <summary>Metres covered by one texture repeat on a submesh instead of the stone tile.</summary>
            public MeshBuild Tile(int sub, Vector2 metres)
            {
                tiles[sub] = metres;
                return this;
            }

            private Vector2 WorldUv(Vector3 w, Vector3 normal, int sub)
            {
                Vector2 tile = tiles[sub];
                if (Mathf.Abs(normal.y) > 0.7f) return new Vector2(w.x / tile.x, w.z / tile.y);
                Vector3 h = new Vector3(normal.x, 0f, normal.z).normalized;
                Vector3 t = Vector3.Cross(h, Vector3.up);
                return new Vector2(Vector3.Dot(w, t) / tile.x, w.y / tile.y);
            }

            public void Tri(int s, Vector3 a, Vector3 b, Vector3 c, Vector3 outward)
            {
                Vector3 nrm = Vector3.Cross(b - a, c - a);
                if (Vector3.Dot(nrm, outward) < 0f) { Vector3 t = b; b = c; c = t; }
                nrm = Vector3.Cross(b - a, c - a).normalized;
                int i0 = v.Count;
                foreach (Vector3 p in new[] { a, b, c })
                {
                    v.Add(p);
                    n.Add(nrm);
                    uv.Add(WorldUv(p, nrm, s));
                }
                tris[s].Add(i0); tris[s].Add(i0 + 1); tris[s].Add(i0 + 2);
            }

            public void Quad(int s, Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 outward, Vector2[] uvs = null)
            {
                Vector3 nrm = Vector3.Cross(b - a, c - a);
                if (nrm.sqrMagnitude < 1e-10f) nrm = Vector3.Cross(c - a, d - a);
                bool flip = Vector3.Dot(nrm, outward) < 0f;
                nrm = (flip ? -nrm : nrm).normalized;
                int i0 = v.Count;
                Vector3[] ps = { a, b, c, d };
                for (int i = 0; i < 4; i++)
                {
                    v.Add(ps[i]);
                    n.Add(nrm);
                    uv.Add(uvs != null ? uvs[i] : WorldUv(ps[i], nrm, s));
                }
                if (!flip) { tris[s].AddRange(new[] { i0, i0 + 1, i0 + 2, i0, i0 + 2, i0 + 3 }); }
                else { tris[s].AddRange(new[] { i0, i0 + 2, i0 + 1, i0, i0 + 3, i0 + 2 }); }
            }

            public void FlatQuad(int s, float x0, float z0, float x1, float z1, float y)
            {
                Quad(s, new Vector3(x0, y, z0), new Vector3(x0, y, z1), new Vector3(x1, y, z1), new Vector3(x1, y, z0), Vector3.up);
            }

            /// <summary>Convex planar polygon as a triangle fan around its centre (optional custom UVs).</summary>
            public void Fan(int s, List<Vector3> poly, Vector3 outward, System.Func<Vector3, Vector2> uvOf = null)
            {
                Vector3 c = Vector3.zero;
                foreach (Vector3 p in poly) c += p;
                c /= poly.Count;
                Vector3 nrm = outward.normalized;
                for (int i = 0; i < poly.Count; i++)
                {
                    Vector3 a = poly[i], b = poly[(i + 1) % poly.Count];
                    if ((a - b).sqrMagnitude < 1e-8f) continue;
                    bool flip = Vector3.Dot(Vector3.Cross(a - c, b - c), nrm) < 0f;
                    Vector3[] ps = flip ? new[] { c, b, a } : new[] { c, a, b };
                    int i0 = v.Count;
                    foreach (Vector3 p in ps)
                    {
                        v.Add(p);
                        n.Add(nrm);
                        uv.Add(uvOf != null ? uvOf(p) : WorldUv(p, nrm, s));
                    }
                    tris[s].Add(i0); tris[s].Add(i0 + 1); tris[s].Add(i0 + 2);
                }
            }

            /// <summary>Box from its centre, two horizontal unit axes and half extents along (ax, up, az).</summary>
            public void Box(int s, Vector3 c, Vector3 ax, Vector3 az, Vector3 half, bool bottom = false)
            {
                Vector3 X = ax * half.x, Y = Vector3.up * half.y, Z = az * half.z;
                Vector3 P(int i, int j, int k) => c + X * i + Y * j + Z * k;
                Quad(s, P(1, -1, -1), P(1, 1, -1), P(1, 1, 1), P(1, -1, 1), ax);
                Quad(s, P(-1, -1, -1), P(-1, 1, -1), P(-1, 1, 1), P(-1, -1, 1), -ax);
                Quad(s, P(-1, -1, 1), P(-1, 1, 1), P(1, 1, 1), P(1, -1, 1), az);
                Quad(s, P(-1, -1, -1), P(-1, 1, -1), P(1, 1, -1), P(1, -1, -1), -az);
                Quad(s, P(-1, 1, -1), P(-1, 1, 1), P(1, 1, 1), P(1, 1, -1), Vector3.up);
                if (bottom) Quad(s, P(-1, -1, -1), P(-1, -1, 1), P(1, -1, 1), P(1, -1, -1), Vector3.down);
            }

            /// <summary>Vertical cylinder with flat facets; UVs wrap a whole number of texture repeats around it.</summary>
            public void Cylinder(int s, Vector3 c, float r, float y0, float y1, int sides, bool capTop)
            {
                Frustum(s, c, r, r, y0, y1, sides);
                if (!capTop) return;
                for (int i = 0; i < sides; i++)
                {
                    float a0 = i * Mathf.PI * 2f / sides, a1 = (i + 1) * Mathf.PI * 2f / sides;
                    Vector3 d0 = new Vector3(Mathf.Cos(a0), 0f, Mathf.Sin(a0)), d1 = new Vector3(Mathf.Cos(a1), 0f, Mathf.Sin(a1));
                    Tri(s, c + Vector3.up * y1, c + d0 * r + Vector3.up * y1, c + d1 * r + Vector3.up * y1, Vector3.up);
                }
            }

            /// <summary>Vertical truncated cone from radius r0 at y0 to r1 at y1 (open ends).</summary>
            public void Frustum(int s, Vector3 c, float r0, float r1, float y0, float y1, int sides)
            {
                float tile = tiles[s].x;
                float around = Mathf.Max(1f, Mathf.Round(2f * Mathf.PI * Mathf.Max(r0, r1) / tile));
                if (2f * Mathf.PI * Mathf.Max(r0, r1) < tile * 0.75f) around = 2f * Mathf.PI * Mathf.Max(r0, r1) / tile;
                for (int i = 0; i < sides; i++)
                {
                    float a0 = i * Mathf.PI * 2f / sides, a1 = (i + 1) * Mathf.PI * 2f / sides;
                    Vector3 d0 = new Vector3(Mathf.Cos(a0), 0f, Mathf.Sin(a0)), d1 = new Vector3(Mathf.Cos(a1), 0f, Mathf.Sin(a1));
                    Vector3 mid = (d0 + d1).normalized + Vector3.up * ((r0 - r1) / Mathf.Max(0.01f, y1 - y0));
                    float u0 = -(float)i / sides * around, u1 = -(float)(i + 1) / sides * around;
                    float v0 = (c.y + y0) / tiles[s].y, v1 = (c.y + y1) / tiles[s].y;
                    Quad(s, c + d0 * r0 + Vector3.up * y0, c + d0 * r1 + Vector3.up * y1, c + d1 * r1 + Vector3.up * y1, c + d1 * r0 + Vector3.up * y0, mid,
                        new[] { new Vector2(u0, v0), new Vector2(u0, v1), new Vector2(u1, v1), new Vector2(u1, v0) });
                }
            }

            /// <summary>
            /// A raised band along a polyline lying on a wall plane (normal <paramref name="normal"/>): width across
            /// the line, depth out of the wall. Front and side faces only (the back sits on the wall).
            /// </summary>
            public void Strip(int s, List<Vector3> pts, Vector3 normal, float width, float depth)
            {
                Vector3 nrm = normal.normalized;
                for (int i = 0; i < pts.Count - 1; i++)
                {
                    Vector3 a = pts[i], b = pts[i + 1];
                    Vector3 d = b - a;
                    if (d.sqrMagnitude < 1e-8f) continue;
                    Vector3 across = Vector3.Cross(nrm, d).normalized * (width * 0.5f);
                    // mitre-free: extend each segment a little so neighbours overlap at the joints
                    Vector3 ext = d.normalized * Mathf.Min(width * 0.25f, d.magnitude * 0.5f);
                    Vector3 a0 = a - ext - across, a1 = a - ext + across, b0 = b + ext - across, b1 = b + ext + across;
                    Vector3 o = nrm * depth;
                    Quad(s, a0 + o, a1 + o, b1 + o, b0 + o, nrm);
                    Quad(s, a0, a0 + o, b0 + o, b0, -across);
                    Quad(s, a1, a1 + o, b1 + o, b1, across);
                    Quad(s, a0, a0 + o, a1 + o, a1, -d);
                    Quad(s, b0, b0 + o, b1 + o, b1, d);
                }
            }

            public Mesh ToMesh(Transform space, string name)
            {
                var mesh = new Mesh { name = "TR_" + name };
                if (v.Count > 65000) mesh.indexFormat = IndexFormat.UInt32;
                var lv = new Vector3[v.Count];
                var ln = new Vector3[n.Count];
                for (int i = 0; i < v.Count; i++)
                {
                    lv[i] = space.InverseTransformPoint(v[i]);
                    ln[i] = space.InverseTransformDirection(n[i]);
                }
                mesh.vertices = lv;
                mesh.normals = ln;
                mesh.uv = uv.ToArray();
                int used = 0;
                for (int i = 0; i < tris.Length; i++) if (tris[i].Count > 0) used = i + 1;
                mesh.subMeshCount = Mathf.Max(1, used);
                for (int i = 0; i < mesh.subMeshCount; i++) mesh.SetTriangles(tris[i], i);
                mesh.RecalculateBounds();
                mesh.RecalculateTangents();
                return mesh;
            }
        }

        #endregion
    }
}
