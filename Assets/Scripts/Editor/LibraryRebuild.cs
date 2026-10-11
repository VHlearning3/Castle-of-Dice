using System.Collections.Generic;
using System.IO;
using CastleOfTheD20.World;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace CastleOfTheD20.Editor
{
    /// <summary>
    /// Grand Archives (Zone 4) as a two-storey magical library after Vili's reference and floor sketch (2026-10-11):
    /// a golden rune circle just inside the Hall door, a wide carpeted staircase rising west to a landing that splits
    /// into a north and a south flight, bridges on to a gallery along the north and south walls, and a narrow stair
    /// up the west wall beside the Rogue's secret door. The gallery copies the ground floor's furnishings (shelves,
    /// aisles, reading table, spell circle, balcony, window) except the mage's warded lectern and secret room.
    ///
    /// Everything new lives under one <see cref="RootName"/> root that a rerun replaces. The old 8 m wall cubes keep
    /// their colliders but their stretched renderers are switched off; the Witch's fight square moves west of the
    /// stairs (19x19 grid, x -28.7..2.3), the spell circle and the reading table step aside for the stairs.
    /// Stone, planks and carpet use world-space UVs so every texture keeps one even scale.
    /// Batch: -executeMethod CastleOfTheD20.Editor.LibraryRebuild.BatchBuildAndScreenshots (shots to Screenshots/Library).
    /// </summary>
    public static partial class LibraryRebuild
    {
        public const string RootName = "Library_Rebuild";
        public const string ScenePath = "Assets/Scenes/Zone_4_Library.unity";

        private const string TexDir = "Assets/Textures/Library";
        private const string MatDir = "Assets/Materials/Library";
        private const string MeshAsset = "Assets/Models/Library/Library_Meshes.asset";
        private const string WallTex = TexDir + "/LB_Wall_Stone.png";
        private const string WallNormal = TexDir + "/LB_Wall_Stone_Normal.png";
        private const string StairTex = TexDir + "/LB_Stair_Stone.png";
        private const string StairNormal = TexDir + "/LB_Stair_Stone_Normal.png";
        private const string CircleOuterTex = TexDir + "/LB_GoldCircle_Outer.png";
        private const string CircleInnerTex = TexDir + "/LB_GoldCircle_Inner.png";
        private const string MistTex = TexDir + "/LB_Mist.png";
        private const string ShaftTex = TexDir + "/LB_LightShaft.png";
        private const string PlankTex = "Assets/Materials/Cellar/Cellar_WoodPlanks.png";

        /// <summary>Metres covered by one repeat of the generated stone textures.</summary>
        public const float StoneTile = 4f;

        /// <summary>Inner faces of the outer walls (the room is x, z -44..44).</summary>
        public const float Inner = 44f;
        public const float WallThickness = 2f;
        public const float WallTop = 16.5f;

        /// <summary>Walking height of the upper floor (gallery wings and bridges).</summary>
        public const float UpperY = 8f;
        public const float SlabThickness = 0.5f;

        /// <summary>The gallery wings run along the north and south walls, from the wall to |z| = 32.</summary>
        public const float WingInnerZ = 32f;

        // Main flight: rises west from x 24 (floor) to x 14 (landing, 4 m), 12 m wide
        public const float MainBottomX = 24f, MainTopX = 14f, MainHalfWidth = 6f, LandingY = 4f, LandingWestX = 6f;
        // Side flights: x 6.6..13.4, from the landing edge |z| 6 up to |z| 16 (8 m), then bridges to the wings
        public const float SideCentreX = 10f, SideHalfWidth = 3.4f, SideStartZ = 6f, SideTopZ = 16f;
        public const float BridgeX0 = 6f, BridgeX1 = 14f;
        // The Rogue's stair: along the west wall from z 14 (just north of the secret door) up to the north wing
        public const float RogueX0 = -44f, RogueX1 = -40.5f, RogueStartZ = 14f;

        public const float Tread = 0.5f;
        public const int MainSteps = 20, SideSteps = 20, RogueSteps = 36;

        /// <summary>The golden circle just inside the Castle Hall door.</summary>
        public static readonly Vector3 CircleCentre = new Vector3(33f, 0f, 0f);
        public const float CircleRadius = 5.5f;

        /// <summary>The Shadow Witch's fight square (31 x 31 m, 19x19 grid), west of the stairs.</summary>
        public static readonly Rect WitchArea = new Rect(-28.7f, -19f, 31f, 31f);

        /// <summary>One repeat of the cellar plank texture (620 x 290 px, four planks high).</summary>
        private static readonly Vector2 Plank = new Vector2(2.57f, 1.2f);

        private static Material wall, trim, stairStone, planks, beam, rail, carpet, carpetTrim, carpetDark, gold, circleOuter, circleInner,
            orb, crystalMat, glass, mist, shaft, statue;
        private static readonly List<Mesh> meshes = new List<Mesh>();
        private static Transform root;
        private static Mesh orbMesh, crystalMesh;

        #region Entry points

        [MenuItem("CastleOfDice/Magic Library (Zone 4)")]
        public static void BuildMenu()
        {
            if (!EditorUtility.DisplayDialog("Magic Library",
                    "Rebuilds the " + RootName + " root in Zone_4_Library (walls, stairs, gallery, golden circle, mood), " +
                    "hides the old wall cubes, moves the spell circle, reading table and the Witch's fight square. Other objects stay.",
                    "Build", "Cancel"))
                return;
            Build();
        }

        public static void BatchBuildAndScreenshots()
        {
            Build();
            Screenshots("Screenshots/Library", "after");
        }

        public static void BatchScreenshotsOnly()
        {
            EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            Screenshots("Screenshots/Library", "before");
        }

        public static void Build()
        {
            Scene scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            foreach (GameObject go in scene.GetRootGameObjects())
            {
                if (go.name == RootName) Object.DestroyImmediate(go);
            }

            BuildTextures();
            BuildMaterials();
            meshes.Clear();
            orbMesh = OrbMesh();
            crystalMesh = CrystalMesh();

            root = new GameObject(RootName).transform;
            MoveGroundDressing();
            BuildWalls();
            BuildGallery();
            BuildStairs();
            BuildRailings();
            BuildColumns();
            BuildGoldenCircle();
            CopyGroundFloorUpstairs();
            BuildMood();

            SaveMeshes();
            RetireOldShell();
            PlaceGameplay();

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            AssetDatabase.SaveAssets();
            Debug.Log("[LibraryRebuild] Built " + meshes.Count + " meshes under " + RootName + ".");
        }

        #endregion

        #region Walls

        private static void BuildWalls()
        {
            Transform walls = Group("Walls", root);
            float o = Inner + WallThickness;
            // North and south run the full width including the corners; east and west fit between them
            WallRun(walls, "Wall_North", new Vector3(-o, 0f, Inner), Vector3.right, 2f * o, 0f, WallTop, true);
            WallRun(walls, "Wall_South", new Vector3(o, 0f, -Inner), Vector3.left, 2f * o, 0f, WallTop, true);

            // East: the Castle Hall door (frame z -4.7..4.7, 8.8 m tall)
            WallRun(walls, "Wall_East_S", new Vector3(Inner, 0f, -Inner), Vector3.forward, Inner - 4.5f, 0f, WallTop, true);
            WallRun(walls, "Wall_East_Door", new Vector3(Inner, 0f, -4.5f), Vector3.forward, 9f, 8.8f, WallTop, false);
            WallRun(walls, "Wall_East_N", new Vector3(Inner, 0f, 4.5f), Vector3.forward, Inner - 4.5f, 0f, WallTop, true);

            // West: the Rogue's secret door to the Hidden Trail (opening z 7.8..10.2, 4.9 m tall, as the old cut)
            WallRun(walls, "Wall_West_S", new Vector3(-Inner, 0f, -Inner), Vector3.forward, Inner + 7.8f, 0f, WallTop, true);
            WallRun(walls, "Wall_West_Door", new Vector3(-Inner, 0f, 7.8f), Vector3.forward, 2.4f, 4.9f, WallTop, false);
            WallRun(walls, "Wall_West_N", new Vector3(-Inner, 0f, 10.2f), Vector3.forward, Inner - 10.2f, 0f, WallTop, true);

            // Tall arched windows on the upper storey, dark blue glass, where no shelf stands against the wall
            var mb = new MeshBuild(2);
            foreach (float a in new[] { -36f, -24f, -12f, 12f, 24f, 36f })
            {
                UpperWindow(mb, new Vector3(Inner - 0.02f, 10f, a), Vector3.left);
                UpperWindow(mb, new Vector3(-Inner + 0.02f, 10f, a), Vector3.right);
            }
            UpperWindow(mb, new Vector3(-Inner + 0.02f, 10f, 0f), Vector3.right);
            foreach (float a in new[] { -36f, -12f, 0f, 12f, 36f }) UpperWindow(mb, new Vector3(a, 10f, -Inner + 0.02f), Vector3.forward);
            foreach (float a in new[] { 12f, 36f }) UpperWindow(mb, new Vector3(a, 10f, Inner - 0.02f), Vector3.back);
            GameObject win = Piece("Upper_Windows", walls, Vector3.zero, 0f, mb, glass, trim);
            win.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        private static void UpperWindow(MeshBuild mb, Vector3 bottomCentre, Vector3 normal)
        {
            const float halfW = 1.1f, h = 5f;
            mb.ArchWindow(0, bottomCentre + normal * 0.06f, normal, halfW, h);
            Vector3 t = Vector3.Cross(normal, Vector3.up).normalized;
            // Stone frame: sill and jambs
            mb.Box(1, bottomCentre + normal * 0.12f - Vector3.up * 0.15f, t, normal, new Vector3(halfW + 0.35f, 0.15f, 0.14f), true);
            for (int s = -1; s <= 1; s += 2)
            {
                mb.Box(1, bottomCentre + t * s * (halfW + 0.15f) + normal * 0.1f + Vector3.up * (h - halfW * 1.1f) * 0.5f, t, normal,
                    new Vector3(0.15f, (h - halfW * 1.1f) * 0.5f, 0.12f), true);
            }
        }

        /// <summary>
        /// One straight wall from <paramref name="start"/> (on the inner face, at the floor) along <paramref name="along"/>,
        /// covering y0..y1, cut into pieces of at most 6 m with their own box colliders so the camera cut-away hides only
        /// the stretch in front of the hero. Full-height runs get a wooden wainscot, a cornice at the gallery level and a cap.
        /// </summary>
        private static void WallRun(Transform parent, string name, Vector3 start, Vector3 along, float length, float y0, float y1, bool full)
        {
            Vector3 inward = Vector3.Cross(Vector3.up, along).normalized;   // room side
            // Room side is to the left of along when seen from above for the north/east runs; pick the side facing the centre
            Vector3 mid0 = start + along * (length * 0.5f);
            if (Vector3.Dot(inward, -new Vector3(mid0.x, 0f, mid0.z)) < 0f) inward = -inward;
            Vector3 outward = -inward;

            int pieces = Mathf.Max(1, Mathf.CeilToInt(length / 6f));
            float step = length / pieces;
            for (int k = 0; k < pieces; k++)
            {
                float s0 = k * step, s1 = (k + 1) * step;
                Vector3 baseLine = start + along * ((s0 + s1) * 0.5f);
                Vector3 mid = baseLine + outward * (WallThickness * 0.5f);
                var mb = new MeshBuild(3).Tile(2, Plank);
                float hy = (y1 - y0) * 0.5f;
                mb.Box(0, mid + Vector3.up * (y0 + hy), along, outward, new Vector3((s1 - s0) * 0.5f, hy, WallThickness * 0.5f), y0 > 0.01f);
                if (full)
                {
                    // Dark wooden wainscot along the foot, a stone cornice at the gallery floor and a cap on top
                    mb.Box(2, baseLine + inward * 0.06f + Vector3.up * 0.7f, along, outward, new Vector3((s1 - s0) * 0.5f, 0.7f, 0.06f));
                    mb.Box(1, baseLine + inward * 0.05f + Vector3.up * 1.44f, along, outward, new Vector3((s1 - s0) * 0.5f, 0.06f, 0.1f));
                    mb.Box(1, baseLine + inward * 0.1f + Vector3.up * (UpperY - 0.2f), along, outward, new Vector3((s1 - s0) * 0.5f, 0.28f, 0.2f), true);
                }
                if (y1 >= WallTop - 0.01f)
                {
                    mb.Box(1, mid + Vector3.up * (y1 + 0.15f), along, outward, new Vector3((s1 - s0) * 0.5f, 0.15f, WallThickness * 0.5f + 0.25f), true);
                }
                float yaw = Mathf.Atan2(along.x, along.z) * Mathf.Rad2Deg;
                GameObject piece = Piece(name + "_" + k, parent, mid, yaw, mb, wall, trim, beam);
                var box = piece.AddComponent<BoxCollider>();
                // Local axes: z = along, x = right of along
                Vector3 localOut = piece.transform.InverseTransformDirection(outward);
                box.center = new Vector3(0f, y0 + hy, 0f);
                box.size = new Vector3(WallThickness, y1 - y0, s1 - s0);
                if (Mathf.Abs(localOut.x) < 0.5f) box.size = new Vector3(s1 - s0, y1 - y0, WallThickness);
            }
        }

        #endregion

        #region Gallery

        private static void BuildGallery()
        {
            Transform gallery = Group("Gallery", root);
            for (int side = -1; side <= 1; side += 2)
            {
                string wing = side > 0 ? "North" : "South";
                float zIn = side * WingInnerZ, zOut = side * Inner;
                const int pieces = 15;
                float step = 2f * Inner / pieces;
                for (int k = 0; k < pieces; k++)
                {
                    float x0 = -Inner + k * step, x1 = x0 + step;
                    Slab(gallery, "Wing_" + wing + "_" + k, x0, Mathf.Min(zIn, zOut), x1, Mathf.Max(zIn, zOut), side > 0 ? -1 : 1, 0);
                }

                // Bridge from the top of the side flight to the wing
                float b0 = side * SideTopZ, b1 = side * WingInnerZ;
                for (int k = 0; k < 3; k++)
                {
                    float z0 = Mathf.Lerp(b0, b1, k / 3f), z1 = Mathf.Lerp(b0, b1, (k + 1) / 3f);
                    Slab(gallery, "Bridge_" + wing + "_" + k, BridgeX0, Mathf.Min(z0, z1), BridgeX1, Mathf.Max(z0, z1), 0, 2);
                }
            }
        }

        /// <summary>
        /// A piece of upper floor: plank top at <see cref="UpperY"/>, dark timber sides and underside with joists, and a
        /// stone fascia on the open edges (fasciaZ: -1/1 the low/high z edge of a wing, 0 none; fasciaX: 2 both x edges).
        /// </summary>
        private static void Slab(Transform parent, string name, float x0, float z0, float x1, float z1, int fasciaZ, int fasciaX)
        {
            var mb = new MeshBuild(3).Tile(0, Plank).Tile(1, Plank);
            float yTop = UpperY, yBot = UpperY - SlabThickness;
            mb.FlatQuad(0, x0, z0, x1, z1, yTop);
            mb.Quad(1, new Vector3(x0, yBot, z0), new Vector3(x1, yBot, z0), new Vector3(x1, yBot, z1), new Vector3(x0, yBot, z1), Vector3.down);
            mb.Quad(1, new Vector3(x0, yBot, z0), new Vector3(x0, yTop, z0), new Vector3(x1, yTop, z0), new Vector3(x1, yBot, z0), Vector3.back);
            mb.Quad(1, new Vector3(x0, yBot, z1), new Vector3(x0, yTop, z1), new Vector3(x1, yTop, z1), new Vector3(x1, yBot, z1), Vector3.forward);
            mb.Quad(1, new Vector3(x0, yBot, z0), new Vector3(x0, yTop, z0), new Vector3(x0, yTop, z1), new Vector3(x0, yBot, z1), Vector3.left);
            mb.Quad(1, new Vector3(x1, yBot, z0), new Vector3(x1, yTop, z0), new Vector3(x1, yTop, z1), new Vector3(x1, yBot, z1), Vector3.right);
            // Joists under the boards
            bool alongX = (z1 - z0) < (x1 - x0) && fasciaX == 2 ? false : true;
            if (fasciaX == 2)
            {
                for (float z = z0 + 1f; z < z1 - 0.5f; z += 2f)
                    mb.Box(1, new Vector3((x0 + x1) * 0.5f, yBot - 0.18f, z), Vector3.right, Vector3.forward, new Vector3((x1 - x0) * 0.5f, 0.18f, 0.14f), true);
            }
            else if (alongX)
            {
                for (float x = x0 + 1f; x < x1 - 0.2f; x += 2f)
                    mb.Box(1, new Vector3(x, yBot - 0.18f, (z0 + z1) * 0.5f), Vector3.right, Vector3.forward, new Vector3(0.14f, 0.18f, (z1 - z0) * 0.5f), true);
            }
            // Stone fascia under the open edge
            if (fasciaZ != 0)
            {
                float z = fasciaZ > 0 ? z1 : z0;
                mb.Box(2, new Vector3((x0 + x1) * 0.5f, yTop - 0.42f, z + fasciaZ * 0.12f), Vector3.right, Vector3.forward, new Vector3((x1 - x0) * 0.5f, 0.45f, 0.14f), true);
            }
            if (fasciaX == 2)
            {
                for (int s = 0; s < 2; s++)
                {
                    float x = s == 0 ? x0 - 0.12f : x1 + 0.12f;
                    mb.Box(2, new Vector3(x, yTop - 0.42f, (z0 + z1) * 0.5f), Vector3.right, Vector3.forward, new Vector3(0.14f, 0.45f, (z1 - z0) * 0.5f), true);
                }
            }
            Vector3 c = new Vector3((x0 + x1) * 0.5f, 0f, (z0 + z1) * 0.5f);
            GameObject go = Piece(name, parent, c, 0f, mb, planks, beam, trim);
            var box = go.AddComponent<BoxCollider>();
            box.center = new Vector3(0f, UpperY - SlabThickness * 0.5f, 0f);
            box.size = new Vector3(x1 - x0, SlabThickness, z1 - z0);
        }

        #endregion

        #region Stairs

        private static void BuildStairs()
        {
            Transform stairs = Group("Stairs", root);

            // Grand flight from the circle up to the landing
            {
                var mb = new MeshBuild(4).Tile(0, new Vector2(StoneTile, StoneTile));
                Steps(mb, new Vector3(MainBottomX, 0f, 0f), Vector3.left, Vector3.forward, MainHalfWidth, MainSteps, LandingY / MainSteps, 0f, 3f, false);
                for (int s = -1; s <= 1; s += 2)
                {
                    float z = s * MainHalfWidth;
                    Parapet(mb, new Vector2(MainBottomX + 0.6f, 0f), new Vector2(MainTopX, LandingY), new Vector3(0f, 0f, z), new Vector3(0f, 0f, s * 0.6f), true);
                    // Newel posts at the foot
                    mb.Box(0, new Vector3(MainBottomX + 0.45f, 0.85f, z + s * 0.3f), Vector3.right, Vector3.forward, new Vector3(0.5f, 0.85f, 0.5f));
                    mb.Box(1, new Vector3(MainBottomX + 0.45f, 1.76f, z + s * 0.3f), Vector3.right, Vector3.forward, new Vector3(0.56f, 0.06f, 0.56f));
                }
                GameObject go = Piece("Grand_Flight", stairs, new Vector3((MainBottomX + MainTopX) * 0.5f, 0f, 0f), 0f, mb, stairStone, trim, carpet, carpetTrim);
                var col = new MeshBuild(1);
                col.Prism(0, new List<Vector3> { new Vector3(MainBottomX + 0.2f, 0f, -MainHalfWidth), new Vector3(MainTopX, LandingY + 0.08f, -MainHalfWidth), new Vector3(MainTopX, 0f, -MainHalfWidth) },
                    new Vector3(0f, 0f, 2f * MainHalfWidth));
                ConvexCollider(go, col, "Grand_Flight_Ramp");
                for (int s = -1; s <= 1; s += 2)
                {
                    var pc = new MeshBuild(1);
                    pc.Prism(0, new List<Vector3> { new Vector3(MainBottomX + 0.95f, 0f, s * MainHalfWidth), new Vector3(MainBottomX + 0.95f, 1.8f, s * MainHalfWidth),
                        new Vector3(MainTopX, LandingY + 1.1f, s * MainHalfWidth), new Vector3(MainTopX, 0f, s * MainHalfWidth) }, new Vector3(0f, 0f, s * 0.6f));
                    ConvexCollider(go, pc, s < 0 ? "Grand_Flight_Side_S" : "Grand_Flight_Side_N");
                }
            }

            // Landing, with a stone parapet on its west edge
            {
                var mb = new MeshBuild(4);
                mb.Box(0, new Vector3((LandingWestX + MainTopX) * 0.5f, LandingY * 0.5f, 0f), Vector3.right, Vector3.forward,
                    new Vector3((MainTopX - LandingWestX) * 0.5f, LandingY * 0.5f, MainHalfWidth));
                mb.Box(1, new Vector3((LandingWestX + MainTopX) * 0.5f, LandingY - 0.15f, 0f), Vector3.right, Vector3.forward,
                    new Vector3((MainTopX - LandingWestX) * 0.5f + 0.12f, 0.15f, MainHalfWidth + 0.12f));
                // Carpet: the grand runner reaches x 12, a cross runner joins the two side flights
                mb.Box(2, new Vector3(13f, LandingY + 0.012f, 0f), Vector3.right, Vector3.forward, new Vector3(1f, 0.012f, 3f));
                mb.Box(2, new Vector3(SideCentreX, LandingY + 0.012f, 0f), Vector3.right, Vector3.forward, new Vector3(2f, 0.012f, MainHalfWidth));
                for (int s = -1; s <= 1; s += 2)
                {
                    mb.Box(3, new Vector3(13f, LandingY + 0.016f, s * 3.1f), Vector3.right, Vector3.forward, new Vector3(1f, 0.016f, 0.08f));
                    mb.Box(3, new Vector3(SideCentreX + s * 2.1f, LandingY + 0.016f, 0f), Vector3.right, Vector3.forward, new Vector3(0.08f, 0.016f, MainHalfWidth));
                }
                // West parapet
                mb.Box(0, new Vector3(LandingWestX + 0.3f, LandingY + 0.55f, 0f), Vector3.right, Vector3.forward, new Vector3(0.3f, 0.55f, MainHalfWidth));
                mb.Box(1, new Vector3(LandingWestX + 0.3f, LandingY + 1.13f, 0f), Vector3.right, Vector3.forward, new Vector3(0.38f, 0.05f, MainHalfWidth + 0.05f));
                GameObject go = Piece("Landing", stairs, new Vector3((LandingWestX + MainTopX) * 0.5f, 0f, 0f), 0f, mb, stairStone, trim, carpet, carpetTrim);
                var box = go.AddComponent<BoxCollider>();
                box.center = new Vector3(0f, LandingY * 0.5f, 0f);
                box.size = new Vector3(MainTopX - LandingWestX, LandingY, 2f * MainHalfWidth);
                var wallBox = go.AddComponent<BoxCollider>();
                wallBox.center = new Vector3(LandingWestX + 0.3f - (LandingWestX + MainTopX) * 0.5f, LandingY + 0.6f, 0f);
                wallBox.size = new Vector3(0.6f, 1.2f, 2f * MainHalfWidth);
            }

            // North and south flights from the landing up to the bridges
            for (int s = -1; s <= 1; s += 2)
            {
                string side = s > 0 ? "North" : "South";
                Vector3 dir = new Vector3(0f, 0f, s);
                var mb = new MeshBuild(4);
                Steps(mb, new Vector3(SideCentreX, LandingY, s * SideStartZ), dir, Vector3.right, SideHalfWidth, SideSteps, (UpperY - LandingY) / SideSteps, 0f, 2f, false);
                for (int e = -1; e <= 1; e += 2)
                {
                    float x = SideCentreX + e * SideHalfWidth;
                    ParapetZ(mb, s * SideStartZ, LandingY, s * SideTopZ, UpperY, x, e * 0.6f);
                }
                GameObject go = Piece("Flight_" + side, stairs, new Vector3(SideCentreX, 0f, s * (SideStartZ + SideTopZ) * 0.5f), 0f, mb, stairStone, trim, carpet, carpetTrim);
                var col = new MeshBuild(1);
                float x0 = SideCentreX - SideHalfWidth;
                col.Prism(0, new List<Vector3>
                {
                    new Vector3(x0, 0f, s * SideStartZ), new Vector3(x0, LandingY + 0.08f, s * SideStartZ),
                    new Vector3(x0, UpperY + 0.04f, s * SideTopZ), new Vector3(x0, 0f, s * SideTopZ)
                }, new Vector3(2f * SideHalfWidth, 0f, 0f));
                ConvexCollider(go, col, "Flight_" + side + "_Ramp");
                for (int e = -1; e <= 1; e += 2)
                {
                    float x = SideCentreX + e * SideHalfWidth;
                    var pc = new MeshBuild(1);
                    pc.Prism(0, new List<Vector3>
                    {
                        new Vector3(x, 0f, s * SideStartZ), new Vector3(x, LandingY + 1.1f, s * SideStartZ),
                        new Vector3(x, UpperY + 1.1f, s * SideTopZ), new Vector3(x, 0f, s * SideTopZ)
                    }, new Vector3(e * 0.6f, 0f, 0f));
                    ConvexCollider(go, pc, "Flight_" + side + (e < 0 ? "_Side_W" : "_Side_E"));
                }
            }

            // The Rogue's narrow stair up the west wall, beside the secret door
            {
                float rise = UpperY / RogueSteps;
                float cx = (RogueX0 + RogueX1) * 0.5f, half = (RogueX1 - RogueX0) * 0.5f;
                float topZ = RogueStartZ + RogueSteps * Tread;
                var mb = new MeshBuild(4);
                Steps(mb, new Vector3(cx, 0f, RogueStartZ), Vector3.forward, Vector3.right, half, RogueSteps, rise, 0f, 0.8f, true);
                ParapetZ(mb, RogueStartZ, 0f, topZ, UpperY, RogueX1, 0.6f);
                mb.Box(0, new Vector3(RogueX1 + 0.3f, 0.8f, RogueStartZ + 0.2f), Vector3.right, Vector3.forward, new Vector3(0.42f, 0.8f, 0.42f));
                mb.Box(1, new Vector3(RogueX1 + 0.3f, 1.66f, RogueStartZ + 0.2f), Vector3.right, Vector3.forward, new Vector3(0.48f, 0.06f, 0.48f));
                GameObject go = Piece("Rogue_Stair", stairs, new Vector3(cx, 0f, (RogueStartZ + topZ) * 0.5f), 0f, mb, stairStone, trim, carpetDark, carpetTrim);
                var col = new MeshBuild(1);
                col.Prism(0, new List<Vector3> { new Vector3(RogueX0, 0f, RogueStartZ - 0.2f), new Vector3(RogueX0, UpperY + 0.04f, topZ), new Vector3(RogueX0, 0f, topZ) },
                    new Vector3(RogueX1 - RogueX0, 0f, 0f));
                ConvexCollider(go, col, "Rogue_Stair_Ramp");
                var pc = new MeshBuild(1);
                pc.Prism(0, new List<Vector3>
                {
                    new Vector3(RogueX1, 0f, RogueStartZ - 0.2f), new Vector3(RogueX1, 1.7f, RogueStartZ - 0.2f),
                    new Vector3(RogueX1, UpperY + 1.1f, topZ), new Vector3(RogueX1, 0f, topZ)
                }, new Vector3(0.6f, 0f, 0f));
                ConvexCollider(go, pc, "Rogue_Stair_Side");
            }
        }

        /// <summary>
        /// A flight of solid stone steps from <paramref name="start"/> (front edge centre of the first step, at its floor)
        /// in <paramref name="dir"/>, each step a block down to <paramref name="bottomY"/>, with a carpet runner (half
        /// width <paramref name="carpetHalf"/>, 0 = none) and gold edging on treads and risers.
        /// </summary>
        private static void Steps(MeshBuild mb, Vector3 start, Vector3 dir, Vector3 side, float halfWidth, int count, float rise, float bottomY, float carpetHalf, bool darkCarpet)
        {
            for (int i = 0; i < count; i++)
            {
                float top = start.y + (i + 1) * rise;
                Vector3 c = start + dir * (Tread * (i + 0.5f));
                c.y = (bottomY + top) * 0.5f;
                mb.Box(0, c, dir, side, new Vector3(Tread * 0.5f, (top - bottomY) * 0.5f, halfWidth));
                // Nosing: a slightly proud lip on each step
                Vector3 front = start + dir * (Tread * i);
                mb.Box(1, new Vector3(front.x, top - 0.04f, front.z) + dir * 0.04f, dir, side, new Vector3(0.06f, 0.04f, halfWidth), true);
                if (carpetHalf <= 0f) continue;
                Vector3 tc = start + dir * (Tread * (i + 0.5f));
                mb.Box(2, new Vector3(tc.x, top + 0.012f, tc.z), dir, side, new Vector3(Tread * 0.5f + 0.01f, 0.012f, carpetHalf));
                // Riser
                Vector3 rc = front - dir * 0.025f;
                rc.y = top - rise * 0.5f;
                mb.Box(2, rc, dir, side, new Vector3(0.02f, rise * 0.5f, carpetHalf));
                for (int e = -1; e <= 1; e += 2)
                {
                    mb.Box(3, new Vector3(tc.x, top + 0.016f, tc.z) + side * e * (carpetHalf + 0.08f), dir, side, new Vector3(Tread * 0.5f + 0.01f, 0.016f, 0.08f));
                }
            }
        }

        /// <summary>Sloped stone parapet beside a flight that runs along x (from bottom.x at floor to top.x at top.y).</summary>
        private static void Parapet(MeshBuild mb, Vector2 bottom, Vector2 top, Vector3 sideLine, Vector3 thickness, bool withCap)
        {
            float z = sideLine.z;
            var poly = new List<Vector3>
            {
                new Vector3(bottom.x, 0f, z), new Vector3(bottom.x, bottom.y + 1.1f, z),
                new Vector3(top.x, top.y + 1.1f, z), new Vector3(top.x, 0f, z)
            };
            mb.Prism(0, poly, thickness);
            if (withCap)
            {
                Vector3 a = new Vector3(bottom.x, bottom.y + 1.1f, z + thickness.z * 0.5f), b = new Vector3(top.x, top.y + 1.1f, z + thickness.z * 0.5f);
                SlopedCap(mb, a, b, Mathf.Abs(thickness.z) * 0.5f + 0.08f);
            }
        }

        /// <summary>Sloped stone parapet beside a flight that runs along z, standing on the floor, its inner face at x.</summary>
        private static void ParapetZ(MeshBuild mb, float z0, float y0, float z1, float y1, float x, float thickness)
        {
            var poly = new List<Vector3>
            {
                new Vector3(x, 0f, z0), new Vector3(x, y0 + 1.1f, z0),
                new Vector3(x, y1 + 1.1f, z1), new Vector3(x, 0f, z1)
            };
            mb.Prism(0, poly, new Vector3(thickness, 0f, 0f));
            SlopedCap(mb, new Vector3(x + thickness * 0.5f, y0 + 1.1f, z0), new Vector3(x + thickness * 0.5f, y1 + 1.1f, z1), Mathf.Abs(thickness) * 0.5f + 0.08f);
        }

        private static void SlopedCap(MeshBuild mb, Vector3 a, Vector3 b, float halfW)
        {
            Vector3 along = b - a;
            Vector3 flat = new Vector3(along.x, 0f, along.z).normalized;
            Vector3 side = Vector3.Cross(Vector3.up, flat).normalized * halfW;
            Vector3 up = Vector3.up * 0.1f;
            var poly = new List<Vector3> { a - side, a + side, b + side, b - side };
            mb.Prism(1, poly, up);
        }

        private static void ConvexCollider(GameObject owner, MeshBuild mb, string name)
        {
            var go = new GameObject(name);
            go.transform.SetParent(owner.transform, false);
            go.isStatic = true;
            Mesh mesh = mb.ToMesh(go.transform, name);
            meshes.Add(mesh);
            var mc = go.AddComponent<MeshCollider>();
            mc.sharedMesh = mesh;
            mc.convex = true;
        }

        #endregion

        #region Railings

        private static void BuildRailings()
        {
            Transform rails = Group("Balustrades", root);
            float zr = WingInnerZ + 0.12f;
            // North wing edge, open where the Rogue stair and the north bridge arrive
            Balustrade(rails, "Rail_North_W", new Vector3(RogueX1 + 0.6f, UpperY, zr), new Vector3(BridgeX0, UpperY, zr));
            Balustrade(rails, "Rail_North_E", new Vector3(BridgeX1, UpperY, zr), new Vector3(Inner, UpperY, zr));
            Balustrade(rails, "Rail_South_W", new Vector3(-Inner, UpperY, -zr), new Vector3(BridgeX0, UpperY, -zr));
            Balustrade(rails, "Rail_South_E", new Vector3(BridgeX1, UpperY, -zr), new Vector3(Inner, UpperY, -zr));
            for (int s = -1; s <= 1; s += 2)
            {
                string side = s > 0 ? "North" : "South";
                Balustrade(rails, "Rail_Bridge_" + side + "_W", new Vector3(BridgeX0 + 0.12f, UpperY, s * SideTopZ), new Vector3(BridgeX0 + 0.12f, UpperY, s * WingInnerZ));
                Balustrade(rails, "Rail_Bridge_" + side + "_E", new Vector3(BridgeX1 - 0.12f, UpperY, s * SideTopZ), new Vector3(BridgeX1 - 0.12f, UpperY, s * WingInnerZ));
            }
            // The Rogue stair's top edge: a short rail on the wing side of the stair well
        }

        /// <summary>
        /// Wooden balustrade from a to b (both at floor level): posts with blue glass orbs, top and bottom rails and
        /// turned balusters, in pieces of at most 6 m, each with a box collider so nobody walks off the gallery.
        /// </summary>
        private static void Balustrade(Transform parent, string name, Vector3 a, Vector3 b)
        {
            Vector3 d = b - a;
            float length = d.magnitude;
            if (length < 0.3f) return;
            Vector3 along = d / length;
            Vector3 side = Vector3.Cross(Vector3.up, along).normalized;
            int pieces = Mathf.Max(1, Mathf.CeilToInt(length / 6f));
            float step = length / pieces;
            for (int k = 0; k < pieces; k++)
            {
                Vector3 p0 = a + along * (k * step), p1 = a + along * ((k + 1) * step);
                Vector3 mid = (p0 + p1) * 0.5f;
                var mb = new MeshBuild(2).Tile(0, Plank);
                const float railTop = 1.15f;
                // Posts at both ends (the first piece's start post once)
                Vector3[] posts = k == 0 ? new[] { p0, p1 } : new[] { p1 };
                foreach (Vector3 p in posts)
                {
                    mb.Box(0, p + Vector3.up * 0.65f, along, side, new Vector3(0.13f, 0.65f, 0.13f));
                    mb.Box(0, p + Vector3.up * 1.33f, along, side, new Vector3(0.16f, 0.03f, 0.16f));
                }
                mb.Box(0, mid + Vector3.up * (railTop - 0.06f), along, side, new Vector3(step * 0.5f, 0.06f, 0.09f), true);
                mb.Box(0, mid + Vector3.up * 0.14f, along, side, new Vector3(step * 0.5f, 0.05f, 0.07f), true);
                int balusters = Mathf.Max(1, Mathf.FloorToInt(step / 0.32f));
                for (int i = 1; i < balusters; i++)
                {
                    Vector3 bp = p0 + along * (step * i / balusters);
                    mb.Box(0, bp + Vector3.up * 0.62f, along, side, new Vector3(0.035f, 0.43f, 0.035f));
                    mb.Box(0, bp + Vector3.up * 0.62f, along, side, new Vector3(0.055f, 0.08f, 0.055f));
                }
                GameObject go = Piece(name + "_" + k, parent, mid, 0f, mb, rail, orb);
                // Glass orbs on the posts
                foreach (Vector3 p in posts) Orb(go.transform, p + Vector3.up * 1.48f, 0.15f);
                var colGo = new GameObject("Rail_Collider");
                colGo.transform.SetParent(go.transform, false);
                colGo.transform.SetPositionAndRotation(mid + Vector3.up * 0.65f, Quaternion.LookRotation(along, Vector3.up));
                colGo.isStatic = true;
                var box = colGo.AddComponent<BoxCollider>();
                box.size = new Vector3(0.3f, 1.3f, step + 0.2f);
            }
        }

        private static GameObject Orb(Transform parent, Vector3 at, float radius)
        {
            var go = new GameObject("Glass_Orb");
            go.transform.SetParent(parent, false);
            go.transform.position = at;
            go.transform.localScale = Vector3.one * radius;
            go.isStatic = true;
            go.AddComponent<MeshFilter>().sharedMesh = orbMesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = orb;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return go;
        }

        #endregion

        #region Columns

        private const string PillarPrefab = "Assets/PREFABS/Pillar.prefab";

        private static void BuildColumns()
        {
            Transform cols = Group("Columns", root);
            // Pale stone columns (the pack pillar, 7.5 m) under the open edge of each wing and under the bridges
            float[] xs = { -33f, -20f, -7f, 3f, 22f, 33f, 40.5f };
            for (int s = -1; s <= 1; s += 2)
            {
                foreach (float x in xs) Column(cols, new Vector3(x, 0f, s * (WingInnerZ + 0.7f)));
                Column(cols, new Vector3(BridgeX0 + 1.1f, 0f, s * 24.5f));
                Column(cols, new Vector3(BridgeX1 - 1.1f, 0f, s * 24.5f));
            }
        }

        private static void Column(Transform parent, Vector3 at)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PillarPrefab);
            if (prefab == null) { Debug.LogWarning("[LibraryRebuild] Missing " + PillarPrefab); return; }
            var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
            go.name = "Column";
            go.transform.localScale = new Vector3(1.2f, 1.6f, 1.2f);
            go.transform.position = at;
            go.transform.rotation = Quaternion.identity;
        }

        #endregion

        #region Golden circle

        private static void BuildGoldenCircle()
        {
            Transform circle = Group("Golden_Circle", root);
            circle.position = CircleCentre;

            GameObject outer = TexturedDisc(circle, "Circle_Outer", CircleRadius, 0.014f, circleOuter);
            GameObject inner = TexturedDisc(circle, "Circle_Inner", CircleRadius * 0.69f, 0.02f, circleInner);
            var spin = inner.AddComponent<ZoneAmbientMotion>();
            spin.kind = ZoneAmbientMotion.MotionKind.Float;
            spin.amount = 0f;
            spin.speed = 0f;
            spin.spin = 5f;
            inner.isStatic = false;

            // Raised brass rim
            var mb = new MeshBuild(1);
            RingBand(mb, CircleCentre, CircleRadius - 0.12f, CircleRadius + 0.05f, 0.06f, 64);
            RingBand(mb, CircleCentre, CircleRadius * 0.69f - 0.06f, CircleRadius * 0.69f + 0.02f, 0.04f, 48);
            Piece("Circle_Rim", circle, CircleCentre, 0f, mb, gold);

            var lightGo = new GameObject("Circle_Light");
            lightGo.transform.SetParent(circle, false);
            lightGo.transform.position = CircleCentre + Vector3.up * 1.6f;
            var l = lightGo.AddComponent<Light>();
            l.type = LightType.Point;
            l.color = new Color(1f, 0.74f, 0.36f);
            l.intensity = 2.2f;
            l.range = 10f;
            var pulse = lightGo.AddComponent<ZoneAmbientMotion>();
            pulse.kind = ZoneAmbientMotion.MotionKind.Pulse;
            pulse.amount = 0.15f;
            pulse.speed = 0.25f;

            // Golden motes rising off the rim
            Motes(circle, "Circle_Motes", CircleCentre + Vector3.up * 0.2f, new Color(1f, 0.8f, 0.4f, 0.8f), CircleRadius, 8f);

            // Two arcane pylons with floating blue crystals flank the circle
            for (int s = -1; s <= 1; s += 2) Pylon(circle, CircleCentre + new Vector3(-2.5f, 0f, s * 8.2f));

            // Stone lions on plinths guard the foot of the grand staircase, looking toward the door
            for (int s = -1; s <= 1; s += 2) Lion(root, new Vector3(MainBottomX + 2.6f, 0f, s * 7.7f));
        }

        private const string LionModel = "Assets/Models/Library/Library_Lion.fbx";

        /// <summary>The seated lion from BlenderSources/LibraryLion_build.py, faced east and stood on the floor.</summary>
        private static void Lion(Transform parent, Vector3 at)
        {
            var model = AssetDatabase.LoadAssetAtPath<GameObject>(LionModel);
            if (model == null) { Debug.LogWarning("[LibraryRebuild] Missing " + LionModel); return; }
            var go = (GameObject)PrefabUtility.InstantiatePrefab(model, parent);
            go.name = "Stone_Lion";
            go.transform.rotation = Quaternion.Euler(0f, LionYaw, 0f) * model.transform.rotation;
            go.transform.position = Vector3.zero;
            Bounds b = default;
            bool any = false;
            foreach (Renderer r in go.GetComponentsInChildren<Renderer>())
            {
                r.sharedMaterial = statue;
                if (!any) { b = r.bounds; any = true; } else b.Encapsulate(r.bounds);
            }
            go.transform.position = new Vector3(at.x - b.center.x, at.y - b.min.y, at.z - b.center.z);
            var box = go.AddComponent<BoxCollider>();
            box.center = go.transform.InverseTransformPoint(new Vector3(at.x, 0.7f, at.z));
            Vector3 size = go.transform.InverseTransformVector(new Vector3(b.size.x, 1.4f, b.size.z));
            box.size = new Vector3(Mathf.Abs(size.x), Mathf.Abs(size.y), Mathf.Abs(size.z));
            foreach (Transform t in go.GetComponentsInChildren<Transform>()) t.gameObject.isStatic = true;
        }

        /// <summary>Turns the Blender lion (it comes in facing -X) to face the Castle Hall door (+X in the scene).</summary>
        private const float LionYaw = 180f;

        private static GameObject TexturedDisc(Transform parent, string name, float radius, float y, Material mat)
        {
            var mb = new MeshBuild(1);
            Vector3 c = new Vector3(CircleCentre.x, y, CircleCentre.z);
            mb.Quad(0, c + new Vector3(-radius, 0f, -radius), c + new Vector3(-radius, 0f, radius), c + new Vector3(radius, 0f, radius), c + new Vector3(radius, 0f, -radius), Vector3.up,
                new[] { new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(1f, 0f) });
            GameObject go = Piece(name, parent, c, 0f, mb, mat);
            go.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return go;
        }

        private static void RingBand(MeshBuild mb, Vector3 c, float r0, float r1, float h, int sides)
        {
            for (int i = 0; i < sides; i++)
            {
                float a0 = i * Mathf.PI * 2f / sides, a1 = (i + 1) * Mathf.PI * 2f / sides;
                Vector3 d0 = new Vector3(Mathf.Cos(a0), 0f, Mathf.Sin(a0)), d1 = new Vector3(Mathf.Cos(a1), 0f, Mathf.Sin(a1));
                Vector3 up = Vector3.up * h;
                mb.Quad(0, c + d0 * r0 + up, c + d0 * r1 + up, c + d1 * r1 + up, c + d1 * r0 + up, Vector3.up);
                mb.Quad(0, c + d0 * r1, c + d0 * r1 + up, c + d1 * r1 + up, c + d1 * r1, (d0 + d1));
                mb.Quad(0, c + d0 * r0, c + d0 * r0 + up, c + d1 * r0 + up, c + d1 * r0, -(d0 + d1));
            }
        }

        private static void Pylon(Transform parent, Vector3 at)
        {
            var mb = new MeshBuild(2);
            mb.Box(0, at + Vector3.up * 0.15f, Vector3.right, Vector3.forward, new Vector3(0.75f, 0.15f, 0.75f));
            mb.Box(0, at + Vector3.up * 0.95f, Vector3.right, Vector3.forward, new Vector3(0.45f, 0.65f, 0.45f));
            mb.Box(1, at + Vector3.up * 1.64f, Vector3.right, Vector3.forward, new Vector3(0.6f, 0.05f, 0.6f));
            GameObject go = Piece("Arcane_Pylon", parent, at, 0f, mb, stairStone, gold);
            var box = go.AddComponent<BoxCollider>();
            box.center = new Vector3(0f, 0.85f, 0f);
            box.size = new Vector3(1.5f, 1.7f, 1.5f);
            var crystal = new GameObject("Floating_Crystal");
            crystal.transform.SetParent(go.transform, false);
            crystal.transform.position = at + Vector3.up * 2.6f;
            crystal.transform.localScale = new Vector3(0.45f, 0.8f, 0.45f);
            crystal.AddComponent<MeshFilter>().sharedMesh = crystalMesh;
            crystal.AddComponent<MeshRenderer>().sharedMaterial = crystalMat;
            var motion = crystal.AddComponent<ZoneAmbientMotion>();
            motion.kind = ZoneAmbientMotion.MotionKind.Float;
            motion.amount = 0.18f;
            motion.speed = 1.1f;
            motion.spin = 20f;
        }

        #endregion

        #region Upper floor copies

        /// <summary>
        /// The gallery gets a copy of every ground-floor furnishing except the mage's lectern and secret room: the wall
        /// bookshelves, all aisle shelves (back to back), the balcony with its ladder, the stained-glass window, the
        /// spell circle with its candles and floating books, the reading table with its scrolls and the corner pillars.
        /// </summary>
        private static void CopyGroundFloorUpstairs()
        {
            Transform up = Group("Upper_Floor_Furnishings", root);
            Vector3 lift = Vector3.up * UpperY;

            // Wall bookshelves along the back walls of both wings
            List<Transform> units = Children("Zone_Dressing/Bookshelves");
            float[] unitX = { -24f, -20f, -16f, 16f, 20f, 24f };
            for (int i = 0; i < units.Count && i < 12; i++)
            {
                bool north = i < 6;
                Transform t = units[i];
                Vector3 at = new Vector3(unitX[i % 6], UpperY, north ? 42.7f : -42.7f);
                GameObject c = Clone(t, up, at, Quaternion.Euler(0f, north ? 0f : 180f, 0f) * Quaternion.Euler(0f, -t.eulerAngles.y, 0f) * t.rotation);
                if (c != null && c.GetComponent<Collider>() == null) c.AddComponent<BoxCollider>();
            }

            // Aisle shelves, back to back in eight pairs per wing
            List<Transform> aisles = Children("Zone_Dressing/Shelf_Aisles");
            float[] pairX = { -34f, -28f, -22f, -16f, 18f, 24f, 30f, 36f };
            int n = 0;
            for (int w = 0; w < 2; w++)
            {
                float z = w == 0 ? 37.35f : -37.35f;
                foreach (float x in pairX)
                {
                    for (int b = 0; b < 2 && n < aisles.Count; b++, n++)
                    {
                        Transform t = aisles[n];
                        Clone(t, up, new Vector3(x + b * 1.45f, UpperY, z), Quaternion.Euler(0f, b == 0 ? 90f : 270f, 0f));
                    }
                }
            }

            // Balcony, ladder and stained glass straight above the originals
            foreach (Transform t in Children("Zone_Dressing/Ladder_And_Balcony")) Clone(t, up, t.position + lift, t.rotation);
            foreach (Transform t in Children("Zone_Dressing/Stained_Glass_Window")) Clone(t, up, t.position + lift, t.rotation);

            // Spell circle on the north wing, reading table on the south wing
            Transform circle = FindPath("Zone_Dressing/Spell_Circle");
            if (circle != null) CloneGroup(circle, up, "Upper_Spell_Circle", new Vector3(-2f, UpperY, 38f) - SpellCircleCentre());
            Transform reading = FindPath("Zone_Dressing/Reading_Table");
            if (reading != null) CloneGroup(reading, up, "Upper_Reading_Table", new Vector3(0f, UpperY, -38f) - ReadingTableCentre());

            // Corner pillars
            for (int i = 0; i < 4; i++)
            {
                Transform p = FindPath("Walls/Library_Pillar_" + i);
                if (p != null) Clone(p, up, p.position + lift, p.rotation);
            }
        }

        private static Vector3 SpellCircleCentre()
        {
            Transform p = FindPath("Zone_Dressing/Spell_Circle/Pentagram");
            return p != null ? new Vector3(p.position.x, 0f, p.position.z) : new Vector3(-4f, 0f, 18f);
        }

        private static Vector3 ReadingTableCentre()
        {
            Transform p = FindPath("Zone_Dressing/Reading_Table/Table");
            return p != null ? new Vector3(p.position.x, 0f, p.position.z) : new Vector3(-5f, 0f, -28f);
        }

        private static void CloneGroup(Transform group, Transform parent, string name, Vector3 offset)
        {
            var g = new GameObject(name).transform;
            g.SetParent(parent, false);
            foreach (Transform t in group) Clone(t, g, t.position + offset, t.rotation);
        }

        private static GameObject Clone(Transform source, Transform parent, Vector3 pos, Quaternion rot)
        {
            if (source == null) return null;
            GameObject c;
            if (PrefabUtility.IsAnyPrefabInstanceRoot(source.gameObject))
            {
                var prefab = PrefabUtility.GetCorrespondingObjectFromSource(source.gameObject);
                c = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
                c.transform.localScale = source.lossyScale;
            }
            else
            {
                c = Object.Instantiate(source.gameObject, parent);
                c.transform.localScale = source.lossyScale;
            }
            c.name = source.name;
            c.transform.SetPositionAndRotation(pos, rot);
            return c;
        }

        private static List<Transform> Children(string path)
        {
            var list = new List<Transform>();
            Transform t = FindPath(path);
            if (t == null) { Debug.LogWarning("[LibraryRebuild] Not found: " + path); return list; }
            foreach (Transform c in t) list.Add(c);
            return list;
        }

        #endregion

        #region Mood

        private static void BuildMood()
        {
            Transform mood = Group("Mood", root);

            // Candles on the newel posts at the foot of the stairs and on the landing parapet, warm and flickering
            Transform candleSource = FindPath("Zone_Dressing/Spell_Circle/Candles");
            Vector3[] candleSpots =
            {
                new Vector3(MainBottomX + 0.45f, 1.82f, MainHalfWidth + 0.3f), new Vector3(MainBottomX + 0.45f, 1.82f, -MainHalfWidth - 0.3f),
                new Vector3(LandingWestX + 0.3f, LandingY + 1.18f, 4.5f), new Vector3(LandingWestX + 0.3f, LandingY + 1.18f, -4.5f),
                new Vector3(RogueX1 + 0.3f, 1.72f, RogueStartZ + 0.2f),
            };
            for (int i = 0; i < candleSpots.Length; i++)
            {
                if (candleSource != null)
                {
                    GameObject c = Clone(candleSource, mood, candleSpots[i], Quaternion.Euler(0f, i * 73f, 0f));
                    c.transform.localScale = candleSource.lossyScale * 0.55f;
                }
                if (i < 2 || i == 4)
                {
                    PointLight(mood, "Candle_Light", candleSpots[i] + Vector3.up * 0.9f, new Color(1f, 0.66f, 0.34f), 1.4f, 7f, ZoneAmbientMotion.MotionKind.FlickerLight, 0.2f, 7f);
                }
            }

            // Cold blue glow over the landing and along both wings
            PointLight(mood, "Landing_Glow", new Vector3(SideCentreX, LandingY + 3f, 0f), new Color(0.45f, 0.62f, 1f), 1.6f, 11f, ZoneAmbientMotion.MotionKind.Pulse, 0.12f, 0.2f);
            // Along the gallery: cold arcane glows between warm reading lamps
            float[] galleryX = { -36f, -20f, 20f, 36f };
            for (int s = -1; s <= 1; s += 2)
            {
                for (int i = 0; i < galleryX.Length; i++)
                {
                    bool warm = (i + (s > 0 ? 0 : 1)) % 2 == 0;
                    PointLight(mood, warm ? "Gallery_Lamp" : "Gallery_Glow", new Vector3(galleryX[i], UpperY + 4.5f, s * 37.5f),
                        warm ? new Color(1f, 0.7f, 0.42f) : new Color(0.45f, 0.6f, 1f), warm ? 1.5f : 2f, 14f,
                        warm ? ZoneAmbientMotion.MotionKind.FlickerLight : ZoneAmbientMotion.MotionKind.Pulse, warm ? 0.12f : 0.1f, warm ? 5f : 0.15f);
                }
            }

            // Glass orbs on the shelf ends along the wing edges
            for (int s = -1; s <= 1; s += 2)
            {
                foreach (float x in new[] { -33f, -20f, -7f, 22f, 33f })
                    Orb(mood, new Vector3(x, UpperY + 0.25f, s * (WingInnerZ + 1.4f)), 0.25f);
            }

            // Mist creeping over the ground floor
            Mist(mood, "Floor_Mist", new Vector3(0f, 0.5f, 0f), new Vector3(84f, 0.6f, 84f), 13f, 110);
            Mist(mood, "Stair_Mist", new Vector3(MainBottomX + 4f, 0.4f, 0f), new Vector3(10f, 0.3f, 16f), 2.5f, 30);

            // Light shafts from the stained glass windows, falling south across the hall
            var mb = new MeshBuild(1);
            float[] lowX = { -5f, -2f, 1.5f, 4.5f };
            foreach (float x in lowX) Shaft(mb, new Vector3(x, 6.8f, Inner - 0.6f), new Vector3(x * 1.3f, 0f, 24f), 1.6f);
            float[] highX = { -4.5f, -0.5f, 3.5f };
            foreach (float x in highX) Shaft(mb, new Vector3(x, 14.8f, Inner - 0.6f), new Vector3(x * 1.4f - 2f, 0f, 12f), 1.9f);
            GameObject shafts = Piece("Light_Shafts", mood, new Vector3(0f, 0f, 30f), 0f, mb, shaft);
            var sr = shafts.GetComponent<MeshRenderer>();
            sr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            sr.receiveShadows = false;
            shafts.layer = 2;

            // Rubble from crumbling shelves and stonework in the quiet corners
            string[] rocks = { "Assets/PREFABS/Rock_1.prefab", "Assets/PREFABS/Rock_2.prefab", "Assets/PREFABS/Rock_3.prefab", "Assets/PREFABS/Rock_4.prefab" };
            Vector3[] rubble =
            {
                new Vector3(41.5f, 0f, -14f), new Vector3(40.5f, 0f, -16.5f), new Vector3(41.8f, 0f, 17f), new Vector3(26f, 0f, -11f),
                new Vector3(-41.5f, 0f, -12f), new Vector3(-40f, 0f, -14.5f), new Vector3(-18f, 0f, 41.5f), new Vector3(36f, UpperY, 41.8f),
                new Vector3(-6f, UpperY, -41.5f), new Vector3(27f, 0f, 11.5f),
            };
            for (int i = 0; i < rubble.Length; i++)
            {
                GameObject r = PlaceProp(mood, rocks[i % rocks.Length], rubble[i], i * 47f, 0.22f + 0.06f * (i % 3));
                if (r == null) continue;
                r.name = "Rubble";
                foreach (Collider c in r.GetComponentsInChildren<Collider>()) Object.DestroyImmediate(c);
            }

            // A gloomier, bluer night
            RenderSettings.ambientLight = new Color(0.12f, 0.10f, 0.21f);
            RenderSettings.fogColor = new Color(0.075f, 0.055f, 0.15f);
            Transform sun = FindPath("Directional Light");
            if (sun != null)
            {
                var l = sun.GetComponent<Light>();
                if (l != null)
                {
                    l.intensity = 0.3f;
                    l.color = new Color(0.33f, 0.33f, 0.6f);
                    EditorUtility.SetDirty(l);
                }
            }
        }

        private static void PointLight(Transform parent, string name, Vector3 at, Color color, float intensity, float range, ZoneAmbientMotion.MotionKind kind, float amount, float speed)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = at;
            var l = go.AddComponent<Light>();
            l.type = LightType.Point;
            l.color = color;
            l.intensity = intensity;
            l.range = range;
            l.shadows = LightShadows.None;
            var m = go.AddComponent<ZoneAmbientMotion>();
            m.kind = kind;
            m.amount = amount;
            m.speed = speed;
        }

        /// <summary>Two crossed soft quads from a window down to the floor (additive, fading toward the floor).</summary>
        private static void Shaft(MeshBuild mb, Vector3 top, Vector3 bottom, float width)
        {
            Vector3 dir = (bottom - top).normalized;
            Vector3 s1 = Vector3.Cross(dir, Vector3.up).normalized;
            Vector3 s2 = Vector3.Cross(dir, s1).normalized;
            foreach (Vector3 s in new[] { s1, s2 })
            {
                Vector3 a = top - s * width * 0.5f, b = top + s * width * 0.5f;
                Vector3 c = bottom + s * width * 0.75f, d = bottom - s * width * 0.75f;
                Vector2[] uv = { new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(1f, 0f), new Vector2(0f, 0f) };
                Vector3 n = Vector3.Cross(b - a, d - a);
                mb.Quad(0, a, b, c, d, n, uv);
                mb.Quad(0, a, b, c, d, -n, uv);
            }
        }

        private static void Mist(Transform parent, string name, Vector3 at, Vector3 box, float size, int max)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = at;
            go.layer = 2;
            var ps = go.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.loop = true;
            main.prewarm = true;
            main.duration = 10f;
            main.startLifetime = new ParticleSystem.MinMaxCurve(14f, 20f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.05f, 0.25f);
            main.startSize = new ParticleSystem.MinMaxCurve(size * 0.7f, size * 1.4f);
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.startColor = new Color(0.55f, 0.66f, 1f, 0.065f);
            main.maxParticles = max;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            var em = ps.emission;
            em.rateOverTime = max / 17f;
            var sh = ps.shape;
            sh.shapeType = ParticleSystemShapeType.Box;
            sh.scale = box;
            sh.randomDirectionAmount = 1f;
            var col = ps.colorOverLifetime;
            col.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.3f), new GradientAlphaKey(1f, 0.7f), new GradientAlphaKey(0f, 1f) });
            col.color = new ParticleSystem.MinMaxGradient(g);
            var rot = ps.rotationOverLifetime;
            rot.enabled = true;
            rot.z = new ParticleSystem.MinMaxCurve(-0.08f, 0.08f);
            var vel = ps.velocityOverLifetime;
            vel.enabled = true;
            vel.space = ParticleSystemSimulationSpace.World;
            vel.y = new ParticleSystem.MinMaxCurve(0f, 0f);
            vel.x = new ParticleSystem.MinMaxCurve(-0.15f, 0.15f);
            vel.z = new ParticleSystem.MinMaxCurve(-0.15f, 0.15f);
            var r = go.GetComponent<ParticleSystemRenderer>();
            r.renderMode = ParticleSystemRenderMode.HorizontalBillboard;
            r.sharedMaterial = mist;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            r.maxParticleSize = 4f;
        }

        private static void Motes(Transform parent, string name, Vector3 at, Color color, float radius, float rate)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = at;
            go.layer = 2;
            var ps = go.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.loop = true;
            main.prewarm = true;
            main.startLifetime = new ParticleSystem.MinMaxCurve(2.5f, 4.5f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.3f, 0.8f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.06f, 0.16f);
            main.startColor = color;
            main.maxParticles = 60;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            var em = ps.emission;
            em.rateOverTime = rate;
            var sh = ps.shape;
            sh.shapeType = ParticleSystemShapeType.Circle;
            sh.radius = radius;
            sh.radiusThickness = 0.15f;
            sh.rotation = new Vector3(-90f, 0f, 0f);
            var col = ps.colorOverLifetime;
            col.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.2f), new GradientAlphaKey(0f, 1f) });
            col.color = new ParticleSystem.MinMaxGradient(g);
            var r = go.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = shaft;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        #endregion

        #region Ground floor and gameplay

        /// <summary>The spell circle and the reading table step aside for the side flights and the south wing.</summary>
        private static void MoveGroundDressing()
        {
            Transform circle = FindPath("Zone_Dressing/Spell_Circle");
            if (circle != null && Mathf.Abs(SpellCircleCentre().x) < 0.5f) circle.position += new Vector3(-4f, 0f, 0f);
            Transform reading = FindPath("Zone_Dressing/Reading_Table");
            if (reading != null && Mathf.Abs(ReadingTableCentre().x) < 0.5f) reading.position += new Vector3(-5f, 0f, 6f);
        }

        private static readonly string[] OldWallRenderers =
        {
            "Walls/Library_Wall_North", "Walls/Library_Wall_South", "Walls/Library_Wall_West_L", "Walls/Library_Wall_East_L",
            "Walls/Library_Wall_East_R", "Walls/Library_Wall_West_R_Cut_S", "Walls/Library_Wall_West_R_Cut_N",
            "Walls/Library_Wall_West_R_Cut_Top_Cut_S", "Walls/Library_Wall_West_R_Cut_Top_Cut_N", "Walls/Library_Wall_West_R_Cut_Top_Cut_Top",
            "Door_Library_CastleHall/Door_Wall_Fill/Fill_L", "Door_Library_CastleHall/Door_Wall_Fill/Fill_R",
        };

        /// <summary>The old 8 m wall cubes (one stretched texture each) keep their colliders; only their renderers go off.</summary>
        private static void RetireOldShell()
        {
            foreach (string path in OldWallRenderers)
            {
                Transform t = FindPath(path);
                if (t == null) { Debug.LogWarning("[LibraryRebuild] Not found: " + path); continue; }
                var r = t.GetComponent<MeshRenderer>();
                if (r != null) { r.enabled = false; EditorUtility.SetDirty(r); }
            }
        }

        private static void PlaceGameplay()
        {
            // The Witch's square moves west of the stairs; the grid, the Witch, her mirror image and her dialogue double with it
            float dx = WitchArea.center.x;
            Transform trigger = FindPath("Library_Encounter_Trigger");
            if (trigger != null)
            {
                trigger.position = new Vector3(dx, trigger.position.y, trigger.position.z);
                var room = trigger.GetComponent<DungeonRoomController>();
                if (room != null)
                {
                    room.gridAreaXZ = WitchArea;
                    EditorUtility.SetDirty(room);
                }
            }
            Transform grid = FindPath("CombatGrid_Library");
            if (grid != null) grid.position = new Vector3(dx, grid.position.y, grid.position.z);
            Quaternion facingDoor = Quaternion.Euler(0f, 90f, 0f);
            Transform boss = FindPath("Enemies/Boss_ShadowMageMalakor");
            if (boss != null) boss.SetPositionAndRotation(new Vector3(dx, boss.position.y, 9f), facingDoor);
            Transform decoy = FindPath("Enemies/Shadow_Decoy");
            if (decoy != null) decoy.SetPositionAndRotation(new Vector3(dx + 6f, decoy.position.y, 5f), facingDoor);
            Transform npc = FindPath("NPC_Malakor");
            if (npc != null) npc.SetPositionAndRotation(new Vector3(dx, npc.position.y, -12f), facingDoor);

            // Exit signs hang flat on the taller walls above both doors
            SignAnchor("Door_Library_CastleHall", new Vector3(Inner - 0.2f, 10.8f, 0f));
            SignAnchor("Door_Library_SecretSide", new Vector3(-Inner + 0.2f, 7.4f, 9f));
        }

        private static void SignAnchor(string doorPath, Vector3 world)
        {
            Transform door = FindPath(doorPath);
            if (door == null) return;
            Transform anchor = door.Find(ZoneExitSign.SignAnchorName);
            if (anchor == null)
            {
                anchor = new GameObject(ZoneExitSign.SignAnchorName).transform;
                anchor.SetParent(door, false);
            }
            anchor.position = world;
            anchor.rotation = door.rotation;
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

        private static GameObject PlaceProp(Transform parent, string path, Vector3 at, float yaw, float scale)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (prefab == null) { Debug.LogWarning("[LibraryRebuild] Missing prefab " + path); return null; }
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
            meshes.Add(orbMesh);
            meshes.Add(crystalMesh);
            EnsureFolder(Path.GetDirectoryName(MeshAsset).Replace('\\', '/'));
            AssetDatabase.DeleteAsset(MeshAsset);
            AssetDatabase.CreateAsset(meshes[0], MeshAsset);
            for (int i = 1; i < meshes.Count; i++) AssetDatabase.AddObjectToAsset(meshes[i], MeshAsset);
            AssetDatabase.ImportAsset(MeshAsset);
        }

        private static Mesh OrbMesh()
        {
            var mesh = new Mesh { name = "LB_Orb" };
            const int lat = 8, lon = 12;
            var v = new List<Vector3>();
            var t = new List<int>();
            for (int i = 0; i <= lat; i++)
            {
                float a = Mathf.PI * i / lat;
                for (int j = 0; j <= lon; j++)
                {
                    float b = Mathf.PI * 2f * j / lon;
                    v.Add(new Vector3(Mathf.Sin(a) * Mathf.Cos(b), Mathf.Cos(a), Mathf.Sin(a) * Mathf.Sin(b)));
                }
            }
            for (int i = 0; i < lat; i++)
            {
                for (int j = 0; j < lon; j++)
                {
                    int p = i * (lon + 1) + j, q = p + lon + 1;
                    t.AddRange(new[] { p, p + 1, q, p + 1, q + 1, q });
                }
            }
            mesh.SetVertices(v);
            mesh.SetNormals(v);
            mesh.SetTriangles(t, 0);
            mesh.RecalculateBounds();
            return mesh;
        }

        private static Mesh CrystalMesh()
        {
            var mb = new MeshBuild(1);
            Vector3 top = Vector3.up, bottom = Vector3.down;
            const int sides = 6;
            for (int i = 0; i < sides; i++)
            {
                float a0 = i * Mathf.PI * 2f / sides, a1 = (i + 1) * Mathf.PI * 2f / sides;
                Vector3 p0 = new Vector3(Mathf.Cos(a0), 0f, Mathf.Sin(a0)) * 0.5f, p1 = new Vector3(Mathf.Cos(a1), 0f, Mathf.Sin(a1)) * 0.5f;
                Vector3 mid = (p0 + p1) * 0.5f;
                mb.Tri(0, p0, top, p1, mid + Vector3.up * 0.3f);
                mb.Tri(0, p0, p1, bottom, mid + Vector3.down * 0.3f);
            }
            var holder = new GameObject("tmp");
            Mesh m = mb.ToMesh(holder.transform, "Crystal");
            Object.DestroyImmediate(holder);
            return m;
        }

        #endregion

        #region Materials and textures

        private static void BuildTextures()
        {
            EnsureFolder(TexDir);
            // Cool dark ashlar for the walls
            StoneTexture(WallTex, WallNormal, new[] { 1f, 1f, 1f, 1f, 1f }, 1.0f, 2.2f, 0.03f, 0.05f, 20261041, 0.1f, 0f,
                new Color(0.46f, 0.45f, 0.52f), new Color(0.38f, 0.37f, 0.44f), new Color(0.16f, 0.15f, 0.2f), new Color(0.55f, 0.54f, 0.6f), 0.35f);
            // Pale cut stone for the stairs, columns' plinths and pylons
            StoneTexture(StairTex, StairNormal, new[] { 1f, 1f }, 1.2f, 2.4f, 0.02f, 0.04f, 20261042, 0.05f, 0f,
                new Color(0.80f, 0.78f, 0.74f), new Color(0.72f, 0.70f, 0.67f), new Color(0.45f, 0.43f, 0.41f), new Color(0.86f, 0.85f, 0.82f), 0.3f);
            GoldCircleTextures();
            MistTexture();
            ShaftTexture();
        }

        private static void BuildMaterials()
        {
            EnsureFolder(MatDir);
            Texture2D wallT = AssetDatabase.LoadAssetAtPath<Texture2D>(WallTex);
            Texture2D wallN = AssetDatabase.LoadAssetAtPath<Texture2D>(WallNormal);
            Texture2D stairT = AssetDatabase.LoadAssetAtPath<Texture2D>(StairTex);
            Texture2D stairN = AssetDatabase.LoadAssetAtPath<Texture2D>(StairNormal);
            Texture2D plankT = AssetDatabase.LoadAssetAtPath<Texture2D>(PlankTex);

            wall = Lit("M_LB_Wall", wallT, wallN, new Color(0.95f, 0.95f, 1f), 0.08f);
            trim = Lit("M_LB_Trim", stairT, stairN, new Color(0.62f, 0.6f, 0.62f), 0.1f);
            stairStone = Lit("M_LB_StairStone", stairT, stairN, Color.white, 0.12f);
            planks = Lit("M_LB_Planks", plankT, null, new Color(0.85f, 0.7f, 0.58f), 0.1f);
            beam = Lit("M_LB_Timber", plankT, null, new Color(0.30f, 0.22f, 0.18f), 0.05f);
            rail = Lit("M_LB_Balustrade", plankT, null, new Color(0.42f, 0.27f, 0.19f), 0.2f);
            carpet = AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/Zones/M_Zone_CarpetRed.mat");
            carpetTrim = AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/Zones/M_Zone_CarpetTrim.mat");
            carpetDark = AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/Zones/M_Zone_CarpetDark.mat");
            gold = AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/Zones/M_Zone_Gold.mat");

            circleOuter = Lit("M_LB_GoldCircle_Outer", AssetDatabase.LoadAssetAtPath<Texture2D>(CircleOuterTex), null, new Color(1f, 0.82f, 0.42f), 0.6f);
            Cutout(circleOuter, new Color(0.9f, 0.62f, 0.2f) * 0.9f);
            circleInner = Lit("M_LB_GoldCircle_Inner", AssetDatabase.LoadAssetAtPath<Texture2D>(CircleInnerTex), null, new Color(1f, 0.82f, 0.42f), 0.6f);
            Cutout(circleInner, new Color(0.95f, 0.66f, 0.22f) * 1.1f);
            circleOuter.SetFloat("_Metallic", 0.6f);
            circleInner.SetFloat("_Metallic", 0.6f);

            orb = Lit("M_LB_GlassOrb", null, null, new Color(0.25f, 0.5f, 1f), 0.9f);
            Emissive(orb, new Color(0.35f, 0.75f, 2.2f));
            statue = Lit("M_LB_Statue", null, null, new Color(0.62f, 0.6f, 0.58f), 0.15f);
            crystalMat = Lit("M_LB_Crystal", null, null, new Color(0.35f, 0.62f, 1f), 0.95f);
            Emissive(crystalMat, new Color(0.08f, 0.22f, 0.6f));
            glass = Lit("M_LB_UpperGlass", null, null, new Color(0.04f, 0.06f, 0.14f), 0.85f);
            Emissive(glass, new Color(0.06f, 0.12f, 0.36f));

            mist = Particle("M_LB_Mist", "Assets/Resources/Combat/M_GridTile_Overlay.mat", MistTex, Color.white);
            shaft = Particle("M_LB_LightShaft", "Assets/Resources/VFX/M_PickupBeacon.mat", ShaftTex, new Color(0.55f, 0.6f, 0.85f, 0.2f));
            AssetDatabase.SaveAssets();
        }

        private static Material Lit(string name, Texture2D tex, Texture2D normal, Color tint, float smooth)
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
            EditorUtility.SetDirty(m);
            return m;
        }

        private static void Cutout(Material m, Color emission)
        {
            m.SetFloat("_AlphaClip", 1f);
            m.SetFloat("_Cutoff", 0.4f);
            m.EnableKeyword("_ALPHATEST_ON");
            m.renderQueue = (int)UnityEngine.Rendering.RenderQueue.AlphaTest;
            m.SetOverrideTag("RenderType", "TransparentCutout");
            m.SetTexture("_EmissionMap", m.GetTexture("_BaseMap"));
            Emissive(m, emission);
        }

        private static void Emissive(Material m, Color emission)
        {
            m.SetColor("_EmissionColor", emission);
            m.EnableKeyword("_EMISSION");
            m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            EditorUtility.SetDirty(m);
        }

        private static Material Particle(string name, string templatePath, string texPath, Color tint)
        {
            string path = MatDir + "/" + name + ".mat";
            if (AssetDatabase.LoadAssetAtPath<Material>(path) == null) AssetDatabase.CopyAsset(templatePath, path);
            Material m = AssetDatabase.LoadAssetAtPath<Material>(path);
            Texture2D tex = AssetDatabase.LoadAssetAtPath<Texture2D>(texPath);
            m.SetTexture("_BaseMap", tex);
            m.mainTexture = tex;
            m.SetColor("_BaseColor", tint);
            EditorUtility.SetDirty(m);
            return m;
        }

        /// <summary>The floor disc: outer bands, tick marks and a ring of glyphs; the inner disc: an eight-point star.</summary>
        private static void GoldCircleTextures()
        {
            const int size = 1024;
            var outer = new Color[size * size];
            var inner = new Color[size * size];
            Color goldA = new Color(1f, 0.86f, 0.5f), goldB = new Color(0.85f, 0.62f, 0.25f);
            float px = 2f / size;   // one pixel in disc units (-1..1)
            const int glyphs = 24;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float u = (x + 0.5f) / size * 2f - 1f, v = (y + 0.5f) / size * 2f - 1f;
                    float r = Mathf.Sqrt(u * u + v * v);
                    float ang = Mathf.Atan2(v, u);
                    float deg = Mathf.Repeat(ang * Mathf.Rad2Deg, 360f);

                    // Outer disc (r 0.69..1)
                    float a = 0f;
                    a = Mathf.Max(a, Band(r, 0.955f, 0.995f, px));
                    a = Mathf.Max(a, Band(r, 0.915f, 0.93f, px));
                    float tickLen = Mathf.Repeat(deg, 15f) < 0.9f ? 1f : (Mathf.Repeat(deg, 5f) < 0.5f ? 0.5f : 0f);
                    if (tickLen > 0f) a = Mathf.Max(a, Band(r, 0.93f, 0.93f + 0.025f * tickLen, px));
                    a = Mathf.Max(a, Band(r, 0.885f, 0.897f, px));
                    a = Mathf.Max(a, Band(r, 0.77f, 0.782f, px));
                    a = Mathf.Max(a, Band(r, 0.70f, 0.72f, px));
                    // Glyphs between 0.782 and 0.885
                    float cell = 360f / glyphs;
                    int gi = Mathf.FloorToInt(deg / cell);
                    float gc = (gi + 0.5f) * cell * Mathf.Deg2Rad;
                    Vector2 gcen = new Vector2(Mathf.Cos(gc), Mathf.Sin(gc)) * 0.8335f;
                    Vector2 radial = gcen.normalized, tang = new Vector2(-radial.y, radial.x);
                    Vector2 rel = new Vector2(u, v) - gcen;
                    Vector2 g = new Vector2(Vector2.Dot(rel, tang), Vector2.Dot(rel, radial)) / 0.04f;
                    a = Mathf.Max(a, Glyph(gi % 6, g, px / 0.04f));
                    // Small dots between glyphs
                    float dc = (gi + 1f) * cell * Mathf.Deg2Rad;
                    Vector2 dot = new Vector2(Mathf.Cos(dc), Mathf.Sin(dc)) * 0.8335f;
                    a = Mathf.Max(a, Disc((new Vector2(u, v) - dot).magnitude, 0.008f, px));
                    float shade = 0.5f + 0.5f * Mathf.Sin(r * 40f + ang * 3f);
                    outer[y * size + x] = new Color(Mathf.Lerp(goldB.r, goldA.r, shade), Mathf.Lerp(goldB.g, goldA.g, shade), Mathf.Lerp(goldB.b, goldA.b, shade), a);

                    // Inner disc: its own UV space covers r 0..0.69 of the circle, so rescale
                    float ri = r;
                    float b = 0f;
                    b = Mathf.Max(b, Band(ri, 0.93f, 0.97f, px));
                    b = Mathf.Max(b, Band(ri, 0.62f, 0.645f, px));
                    b = Mathf.Max(b, Band(ri, 0.25f, 0.28f, px));
                    b = Mathf.Max(b, Disc(ri, 0.09f, px));
                    // Eight-point star: two squares' outlines
                    for (int sq = 0; sq < 2; sq++)
                    {
                        float rotA = sq * Mathf.PI / 4f;
                        float cu = u * Mathf.Cos(rotA) + v * Mathf.Sin(rotA), cv = -u * Mathf.Sin(rotA) + v * Mathf.Cos(rotA);
                        float box = Mathf.Max(Mathf.Abs(cu), Mathf.Abs(cv));
                        b = Mathf.Max(b, Band(box, 0.6f, 0.625f, px));
                    }
                    // Spokes
                    float spoke = Mathf.Abs(Mathf.Repeat(deg + 11.25f, 22.5f) - 11.25f) * Mathf.Deg2Rad * ri;
                    if (ri > 0.28f && ri < 0.62f) b = Mathf.Max(b, 1f - Mathf.Clamp01((spoke - 0.006f) / px));
                    if (ri > 1f) b = 0f;
                    inner[y * size + x] = new Color(Mathf.Lerp(goldB.r, goldA.r, shade), Mathf.Lerp(goldB.g, goldA.g, shade), Mathf.Lerp(goldB.b, goldA.b, shade), b);
                }
            }
            SaveTextureRGBA(CircleOuterTex, outer, size, size, true);
            SaveTextureRGBA(CircleInnerTex, inner, size, size, true);
        }

        private static float Band(float r, float r0, float r1, float px)
        {
            float d = Mathf.Max(r0 - r, r - r1);
            return 1f - Mathf.Clamp01(d / px + 0.5f);
        }

        private static float Disc(float d, float radius, float px) => 1f - Mathf.Clamp01((d - radius) / px + 0.5f);

        /// <summary>Six simple rune shapes in a -1..1 cell (line width ~0.18).</summary>
        private static float Glyph(int kind, Vector2 p, float px)
        {
            const float w = 0.16f;
            float d;
            switch (kind)
            {
                case 0: // diamond
                    d = Mathf.Abs(Mathf.Abs(p.x) + Mathf.Abs(p.y) - 0.75f);
                    break;
                case 1: // circle with a dot
                    d = Mathf.Min(Mathf.Abs(p.magnitude - 0.62f), Mathf.Max(0f, p.magnitude - 0.18f));
                    break;
                case 2: // triangle
                    d = Mathf.Abs(Mathf.Max(Mathf.Abs(p.x) * 0.866f + p.y * 0.5f, -p.y) - 0.42f);
                    break;
                case 3: // cross
                    d = Mathf.Min(Seg(p, new Vector2(-0.7f, 0f), new Vector2(0.7f, 0f)), Seg(p, new Vector2(0f, -0.7f), new Vector2(0f, 0.7f)));
                    break;
                case 4: // arrow up
                    d = Mathf.Min(Seg(p, new Vector2(0f, -0.75f), new Vector2(0f, 0.75f)),
                        Mathf.Min(Seg(p, new Vector2(0f, 0.75f), new Vector2(-0.45f, 0.25f)), Seg(p, new Vector2(0f, 0.75f), new Vector2(0.45f, 0.25f))));
                    break;
                default: // hourglass
                    d = Mathf.Min(Seg(p, new Vector2(-0.55f, -0.7f), new Vector2(0.55f, 0.7f)),
                        Mathf.Min(Seg(p, new Vector2(0.55f, -0.7f), new Vector2(-0.55f, 0.7f)),
                            Mathf.Min(Seg(p, new Vector2(-0.55f, 0.7f), new Vector2(0.55f, 0.7f)), Seg(p, new Vector2(-0.55f, -0.7f), new Vector2(0.55f, -0.7f)))));
                    break;
            }
            if (Mathf.Abs(p.x) > 1f || Mathf.Abs(p.y) > 1f) return 0f;
            return 1f - Mathf.Clamp01((d - w * 0.5f) / px + 0.5f);
        }

        private static float Seg(Vector2 p, Vector2 a, Vector2 b)
        {
            Vector2 ab = b - a;
            float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / ab.sqrMagnitude);
            return (p - (a + ab * t)).magnitude;
        }

        private static void MistTexture()
        {
            const int size = 128;
            var px = new Color[size * size];
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float u = (x + 0.5f) / size * 2f - 1f, v = (y + 0.5f) / size * 2f - 1f;
                    float r = Mathf.Sqrt(u * u + v * v);
                    float n = Mathf.PerlinNoise(x * 0.06f + 3.1f, y * 0.06f + 7.7f) * 0.6f + Mathf.PerlinNoise(x * 0.15f + 11f, y * 0.15f + 2f) * 0.4f;
                    float a = Mathf.Clamp01(1f - r);
                    a = a * a * (0.55f + 0.9f * n);
                    px[y * size + x] = new Color(1f, 1f, 1f, Mathf.Clamp01(a));
                }
            }
            SaveTextureRGBA(MistTex, px, size, size, false);
        }

        private static void ShaftTexture()
        {
            const int w = 64, h = 256;
            var px = new Color[w * h];
            for (int y = 0; y < h; y++)
            {
                float along = (y + 0.5f) / h;   // 1 at the window, 0 at the floor
                float fade = Mathf.SmoothStep(0f, 1f, along) * Mathf.SmoothStep(1f, 0.85f, along);
                for (int x = 0; x < w; x++)
                {
                    float across = (x + 0.5f) / w * 2f - 1f;
                    float a = Mathf.Exp(-across * across * 4.5f) * fade;
                    px[y * w + x] = new Color(1f, 1f, 1f, a);
                }
            }
            SaveTextureRGBA(ShaftTex, px, w, h, false);
        }

        private static void SaveTextureRGBA(string path, Color[] pixels, int w, int h, bool repeat)
        {
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
            tex.SetPixels(pixels);
            tex.Apply();
            File.WriteAllBytes(path, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            importer.textureType = TextureImporterType.Default;
            importer.sRGBTexture = true;
            importer.alphaSource = TextureImporterAlphaSource.FromInput;
            importer.alphaIsTransparency = true;
            importer.wrapMode = repeat ? TextureWrapMode.Repeat : TextureWrapMode.Clamp;
            importer.mipmapEnabled = true;
            importer.maxTextureSize = 1024;
            importer.SaveAndReimport();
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
            const float corner = 0.1f;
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
                    c = Color.Lerp(c, c * 0.92f, Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((n2 - 0.55f) * 4f)));
                    float rimT = Mathf.Clamp01(1f - Mathf.Abs(d - 0.03f) / 0.02f);
                    c = Color.Lerp(c, rim, rimT * rimStrength);
                    c = Color.Lerp(joint, c, 0.4f + 0.6f * edge);
                    c.a = 1f;
                    albedo[idx] = c;
                }
            }

            var normals = new Color[size * size];
            const float strength = 5f;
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
            SaveTexture(albedoPath, albedo, size, false);
            SaveTexture(normalPath, normals, size, true);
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

        /// <summary>Overview, top-down, game-camera and close-up shots (batch mode renders through Camera.Render).</summary>
        public static void Screenshots(string dir, string tag)
        {
            Directory.CreateDirectory(dir);
            foreach (ParticleSystem ps in Object.FindObjectsByType<ParticleSystem>(FindObjectsSortMode.None)) ps.Simulate(12f, true, true);
            var camGo = new GameObject("ShotCam");
            Camera cam = camGo.AddComponent<Camera>();
            cam.fieldOfView = 40f;
            cam.farClipPlane = 800f;
            GameObject main = GameObject.Find("Main Camera");
            Camera mc = main != null ? main.GetComponent<Camera>() : null;
            if (mc != null) { cam.clearFlags = mc.clearFlags; cam.backgroundColor = mc.backgroundColor; main.SetActive(false); }
            GameObject hero = GameObject.Find("PlayerHero");

            bool fog = RenderSettings.fog;
            RenderSettings.fog = false;
            if (hero != null) hero.SetActive(false);
            Shot(cam, new Vector3(70f, 85f, -80f), new Vector3(0f, 2f, 2f), dir + "/" + tag + "_overview.png", 1920, 1080);
            Shot(cam, new Vector3(0f, 150f, 0f), Vector3.zero, dir + "/" + tag + "_top.png", 1400, 1400, true);
            Shot(cam, new Vector3(-65f, 55f, 55f), new Vector3(5f, 3f, 0f), dir + "/" + tag + "_overview_nw.png", 1920, 1080);
            RenderSettings.fog = fog;

            // Close-ups
            Shot(cam, new Vector3(46f, 9f, -14f), new Vector3(16f, 2.5f, 0f), dir + "/" + tag + "_stairs_from_door.png", 1920, 1080);
            Shot(cam, new Vector3(26f, 13f, 22f), new Vector3(10f, 4f, 0f), dir + "/" + tag + "_stairs_split.png", 1920, 1080);
            Shot(cam, new Vector3(CircleCentre.x - 9f, 10f, -9f), CircleCentre, dir + "/" + tag + "_circle.png", 1920, 1080);
            Shot(cam, new Vector3(33f, 4.5f, -14f), new Vector3(MainBottomX + 2.6f, 1.8f, -7.7f), dir + "/" + tag + "_lion.png", 1920, 1080);
            Shot(cam, new Vector3(-10f, 20f, 12f), new Vector3(-12f, UpperY, 38f), dir + "/" + tag + "_upper_north.png", 1920, 1080);
            Shot(cam, new Vector3(10f, 20f, -12f), new Vector3(8f, UpperY, -38f), dir + "/" + tag + "_upper_south.png", 1920, 1080);
            Shot(cam, new Vector3(-28f, 12f, 8f), new Vector3(-42f, 3f, 22f), dir + "/" + tag + "_rogue_stair.png", 1920, 1080);
            Shot(cam, new Vector3(0f, 20f, -26f), new Vector3(-19f, 0f, -3f), dir + "/" + tag + "_witch_square.png", 1920, 1080);
            Shot(cam, new Vector3(-21f, 4f, -6f), new Vector3(-25.2f, 1.4f, -11.5f), dir + "/" + tag + "_mirror.png", 1920, 1080);
            Shot(cam, new Vector3(-30f, 8f, -2f), new Vector3(-40f, 1f, -11f), dir + "/" + tag + "_lab.png", 1920, 1080);
            Shot(cam, new Vector3(-16f, 10f, -14f), new Vector3(2f, 2f, 0f), dir + "/" + tag + "_west_flight.png", 1920, 1080);
            Shot(cam, new Vector3(22f, 10f, 16f), new Vector3(14f, 2f, 36f), dir + "/" + tag + "_mage_room.png", 1920, 1080);
            if (hero != null) hero.SetActive(true);

            // In-game follow camera (about 16 m back, pitch 50) at spots along the way
            var spots = new (Vector3 at, float yaw, string name)[]
            {
                (new Vector3(38f, 0f, 0f), 200f, "arrival"), (new Vector3(27f, 0f, 0f), 270f, "stair_foot"), (new Vector3(11f, LandingY, 0f), 300f, "landing"),
                (new Vector3(SideCentreX, 6f, 11f), 0f, "north_flight"), (new Vector3(SideCentreX, UpperY, 25f), 20f, "bridge"),
                (new Vector3(-20f, UpperY, 34.5f), 0f, "north_wing"), (new Vector3(0f, UpperY, -34.5f), 180f, "south_wing"),
                (new Vector3(-42f, 4f, 23f), 0f, "rogue_stair"), (new Vector3(-39f, 0f, 9f), 90f, "rogue_door"), (new Vector3(-19f, 0f, -3f), 270f, "witch_square"), (new Vector3(-36f, 0f, -10f), 270f, "lab"),
            };
            for (int i = 0; i < spots.Length; i++)
            {
                if (hero != null) hero.transform.position = spots[i].at + Vector3.up * 0.05f;
                Quaternion rot = Quaternion.Euler(50f, spots[i].yaw, 0f);
                Vector3 look = spots[i].at + Vector3.up * 1.2f;
                Vector3 camPos = look + rot * Vector3.back * 17f;
                // Hide what the game camera would cut away between the hero and the camera
                Physics.SyncTransforms();
                var hidden = new List<Renderer>();
                foreach (RaycastHit hit in Physics.SphereCastAll(look, 0.6f, (camPos - look).normalized, (camPos - look).magnitude, ~((1 << 2) | (1 << 8) | (1 << 9)), QueryTriggerInteraction.Ignore))
                {
                    if (hero != null && hit.collider.transform.IsChildOf(hero.transform)) continue;
                    Renderer[] rs = hit.collider.GetComponentsInChildren<Renderer>();
                    if (rs.Length == 0 && hit.collider.transform.parent != null) rs = hit.collider.transform.parent.GetComponents<Renderer>();
                    foreach (Renderer r in rs)
                    {
                        if (r.enabled && !r.bounds.Contains(look)) { r.enabled = false; hidden.Add(r); }
                    }
                }
                Shot(cam, camPos, look, dir + "/" + tag + "_game_" + (i + 1) + "_" + spots[i].name + ".png", 1600, 900);
                foreach (Renderer r in hidden) r.enabled = true;
            }
            Object.DestroyImmediate(camGo);
            if (main != null) main.SetActive(true);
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

            /// <summary>A planar convex polygon extruded along <paramref name="extrude"/>.</summary>
            public void Prism(int s, List<Vector3> poly, Vector3 extrude)
            {
                Vector3 centre = Vector3.zero;
                foreach (Vector3 p in poly) centre += p;
                centre /= poly.Count;
                Vector3 mid = centre + extrude * 0.5f;
                Vector3 faceN = Vector3.Cross(poly[1] - poly[0], poly[2] - poly[0]).normalized;
                if (Vector3.Dot(faceN, extrude) > 0f) faceN = -faceN;
                for (int i = 1; i < poly.Count - 1; i++)
                {
                    Tri(s, poly[0], poly[i], poly[i + 1], faceN);
                    Tri(s, poly[0] + extrude, poly[i] + extrude, poly[i + 1] + extrude, -faceN);
                }
                for (int i = 0; i < poly.Count; i++)
                {
                    Vector3 a = poly[i], b = poly[(i + 1) % poly.Count];
                    Vector3 outward = (a + b) * 0.5f + extrude * 0.5f - mid;
                    Quad(s, a, b, b + extrude, a + extrude, outward);
                }
            }

            /// <summary>A pointed-arch window: a rectangle with a gable on top, flat on the wall.</summary>
            public void ArchWindow(int s, Vector3 bottomCentre, Vector3 normal, float halfW, float height)
            {
                Vector3 t = Vector3.Cross(normal, Vector3.up).normalized;
                float rectH = height - halfW * 1.1f;
                Vector3 b0 = bottomCentre - t * halfW, b1 = bottomCentre + t * halfW;
                Quad(s, b0, b0 + Vector3.up * rectH, b1 + Vector3.up * rectH, b1, normal);
                Tri(s, b0 + Vector3.up * rectH, bottomCentre + Vector3.up * height, b1 + Vector3.up * rectH, normal);
            }

            public Mesh ToMesh(Transform space, string name)
            {
                var mesh = new Mesh { name = "LB_" + name };
                if (v.Count > 65000) mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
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
