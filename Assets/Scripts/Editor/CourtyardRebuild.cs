using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace CastleOfTheD20.Editor
{
    /// <summary>
    /// Castle Courtyard (Zone 3) after Vili's low-poly castle reference (2026-10-11): an irregular paved courtyard
    /// inside clean light-grey curtain walls with even crenellations, round corner towers, a gatehouse at the Forest
    /// gate, a square keep whose arched door leads into the Castle Hall, and a wooden stable along the east wall.
    /// The Cursed Commander waits in front of the keep door.
    ///
    /// Everything new lives under one <see cref="RootName"/> root that a rerun replaces. The old cube walls, pillars,
    /// square towers, battlements, gatehouse and door wall fills are switched off (not deleted); the floor collider
    /// stays and only its renderer is hidden. Stone and paving textures are generated tileable and every face gets
    /// world-space UVs, so the stone keeps one scale everywhere.
    /// Batch: -executeMethod CastleOfTheD20.Editor.CourtyardRebuild.BatchBuildAndScreenshots (shots to Screenshots/Courtyard).
    /// </summary>
    public static class CourtyardRebuild
    {
        public const string RootName = "Courtyard_Rebuild";
        public const string ScenePath = "Assets/Scenes/Zone_3_CastleCourtyard.unity";

        private const string TexDir = "Assets/Textures/Courtyard";
        private const string MatDir = "Assets/Materials/Courtyard";
        private const string MeshAsset = "Assets/Models/Courtyard/Courtyard_Meshes.asset";
        private const string WallTex = TexDir + "/CY_Wall_Stone.png";
        private const string WallNormal = TexDir + "/CY_Wall_Stone_Normal.png";
        private const string PavingTex = TexDir + "/CY_Paving.png";
        private const string PavingNormal = TexDir + "/CY_Paving_Normal.png";
        private const string PlankTex = "Assets/Materials/Cellar/Cellar_WoodPlanks.png";
        private const string GrassTex = "Assets/Materials/Village/Village_Meadow_Grass.png";

        /// <summary>Metres of wall covered by one repeat of the generated stone and paving textures.</summary>
        public const float StoneTile = 4f;
        public const float WallHeight = 9f;
        public const float WallThickness = 2.6f;
        public const float KeepFront = 45f;
        public const float KeepHalfWidth = 15f;
        public const float KeepBack = 72f;
        public const float KeepHeight = 18f;

        /// <summary>Where the Cursed Commander (and his dialogue double) waits: in front of the keep door, facing the gate.</summary>
        public static readonly Vector3 CommanderSpot = new Vector3(0f, 1.8f, 36f);

        // Inner face of the curtain wall, counter-clockwise seen from above (courtyard on the left of each edge)
        private static readonly Vector2[] Corners =
        {
            new Vector2(-30f, -44f), // A: south-west, big tower
            new Vector2(30f, -44f),  // B: south-east, big tower
            new Vector2(44f, -30f),  // C: turret
            new Vector2(46f, 20f),   // D: turret
            new Vector2(32f, 46f),   // E: north-east, big tower
            new Vector2(-30f, 46f),  // H: north-west, big tower (the keep stands on the north edge between E and H)
            new Vector2(-44f, 30f),  // I: turret
            new Vector2(-44f, -30f), // J: turret
        };

        private static readonly bool[] BigTower = { true, true, false, false, true, true, false, false };
        private const float BigTowerRadius = 4.6f, BigTowerHeight = 13.5f;
        private const float TurretRadius = 2.8f, TurretHeight = 12f;
        private const float GateHalf = 4.65f;             // half width of the door frame model
        private const float GateTowerX = 7.6f, GateTowerZ = -46.2f, GateTowerRadius = 3.2f, GateTowerHeight = 12.5f;
        private const float LintelInner = -45f;            // gate lintel face, behind the braziers on the door frame
        private const float DoorTop = 8.8f;

        /// <summary>One repeat of the cellar plank texture (620 x 290 px, four planks high).</summary>
        private static readonly Vector2 Plank = new Vector2(2.57f, 1.2f);

        private static Material stone, trim, paving, road, grass, slate, window, wood, woodDark, roof, hay, water, redBanner;
        private static readonly List<Mesh> meshes = new List<Mesh>();
        private static Transform root;

        #region Entry points

        [MenuItem("CastleOfDice/Courtyard Walls + Keep (Zone 3)")]
        public static void BuildMenu()
        {
            if (!EditorUtility.DisplayDialog("Courtyard Walls + Keep",
                    "Rebuilds the " + RootName + " root in Zone_3_CastleCourtyard (walls, towers, keep, stable, props), " +
                    "switches the old walls off and moves the Cursed Commander in front of the keep door. Other objects stay.",
                    "Build", "Cancel"))
                return;
            Build();
        }

        public static void BatchBuildAndScreenshots()
        {
            Build();
            Screenshots("Screenshots/Courtyard", "after");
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

            root = new GameObject(RootName).transform;
            BuildGround();
            BuildCurtainWalls();
            BuildTowers();
            BuildGatehouse();
            BuildKeep();
            BuildStable();
            BuildProps();

            SaveMeshes();
            RetireOldShell(scene);
            PlaceGameplay(scene);

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            AssetDatabase.SaveAssets();
            Debug.Log("[CourtyardRebuild] Built " + meshes.Count + " meshes under " + RootName + ".");
        }

        #endregion

        #region Ground

        private static void BuildGround()
        {
            Transform ground = Group("Ground", root);

            // Paved courtyard: the inner polygon of the walls (the keep covers its north edge)
            var mb = new MeshBuild(1);
            Vector3 c = Vector3.zero;
            foreach (Vector2 p in Corners) c += new Vector3(p.x, 0f, p.y);
            c /= Corners.Length;
            c.y = 0.005f;
            for (int i = 0; i < Corners.Length; i++)
            {
                Vector2 a = Corners[i], b = Corners[(i + 1) % Corners.Length];
                mb.Tri(0, c, new Vector3(b.x, 0.005f, b.y), new Vector3(a.x, 0.005f, a.y), Vector3.up);
            }
            Piece("Courtyard_Paving", ground, Vector3.zero, 0f, mb, paving);

            // A lighter flagstone road from the gate to the keep door, around the fountain
            var rb = new MeshBuild(1);
            const float half = 3.5f, y = 0.014f;
            rb.FlatQuad(0, -half, -44f, half, -36.2f, y);
            rb.FlatQuad(0, -half, -15.8f, half, KeepFront - 0.3f, y);
            rb.Annulus(0, new Vector3(0f, y + 0.004f, -26f), 7.7f, 10.4f, 40);
            // A small square before the keep door where the Commander stands
            rb.FlatQuad(0, -9f, 31f, 9f, KeepFront - 0.3f, y + 0.002f);
            Piece("Courtyard_Road", ground, Vector3.zero, 0f, rb, road);

            // Meadow beyond the walls so the gaps between towers do not show the void
            var gb = new MeshBuild(1).Tile(0, new Vector2(9f, 9f));
            gb.FlatQuad(0, -150f, -140f, 150f, 160f, -0.06f);
            Piece("Outer_Meadow", ground, Vector3.zero, 0f, gb, grass);

            // Plank ramp in front of the gate, outside
            var ramp = new MeshBuild(1).Tile(0, Plank);
            ramp.Box(0, new Vector3(0f, 0.12f, -50.3f), new Vector3(1, 0, 0), new Vector3(0, 0, 1), new Vector3(3.4f, 0.12f, 3.6f));
            for (int s = -1; s <= 1; s += 2)
                ramp.Box(0, new Vector3(s * 3.55f, 0.35f, -50.3f), new Vector3(1, 0, 0), new Vector3(0, 0, 1), new Vector3(0.18f, 0.35f, 3.6f));
            Piece("Gate_Ramp", ground, Vector3.zero, 0f, ramp, wood);
        }

        #endregion

        #region Curtain walls

        private static void BuildCurtainWalls()
        {
            Transform walls = Group("Curtain_Walls", root);
            for (int i = 0; i < Corners.Length; i++)
            {
                Vector2 a = Corners[i], b = Corners[(i + 1) % Corners.Length];
                if (i == 4)
                {
                    // North edge: the keep (x -15..15) stands in it
                    WallRun(walls, "Wall_North_E", a, new Vector2(KeepHalfWidth, a.y), i, -1);
                    WallRun(walls, "Wall_North_W", new Vector2(-KeepHalfWidth, b.y), b, -1, (i + 1) % Corners.Length);
                }
                else if (i == 0)
                {
                    // South edge: the Forest gate opening in the middle
                    WallRun(walls, "Wall_South_W", a, new Vector2(-GateHalf, a.y), i, -1);
                    WallRun(walls, "Wall_South_E", new Vector2(GateHalf, b.y), b, -1, i + 1);
                }
                else
                {
                    WallRun(walls, "Wall_" + "ABCDEHIJ"[i] + "ABCDEHIJ"[(i + 1) % Corners.Length], a, b, i, (i + 1) % Corners.Length);
                }
            }
        }

        private static float TowerRadiusAt(int corner) => corner < 0 ? 0f : BigTower[corner] ? BigTowerRadius : TurretRadius;

        /// <summary>
        /// One straight run of curtain wall along the inner line a→b, cut into pieces of at most 6 m so the camera
        /// cut-away hides only the stretch in front of the hero. Merlons are spaced along the whole run.
        /// </summary>
        private static void WallRun(Transform parent, string name, Vector2 a, Vector2 b, int towerA, int towerB)
        {
            Vector3 p0 = new Vector3(a.x, 0f, a.y), p1 = new Vector3(b.x, 0f, b.y);
            Vector3 along = (p1 - p0);
            float length = along.magnitude;
            along /= length;
            Vector3 inward = new Vector3(-along.z, 0f, along.x);   // courtyard is on the left
            Vector3 outward = -inward;

            // Merlon centres along the run, kept clear of the towers at its ends
            float startClear = TowerRadiusAt(towerA) + 0.6f, endClear = TowerRadiusAt(towerB) + 0.6f;
            const float merlonW = 1.2f, merlonGap = 0.95f;
            float usable = length - startClear - endClear;
            int merlonCount = Mathf.Max(0, Mathf.FloorToInt((usable + merlonGap) / (merlonW + merlonGap)));
            float spare = usable - (merlonCount * (merlonW + merlonGap) - merlonGap);
            var merlons = new List<float>();
            for (int m = 0; m < merlonCount; m++) merlons.Add(startClear + spare * 0.5f + merlonW * 0.5f + m * (merlonW + merlonGap));

            int pieces = Mathf.Max(1, Mathf.CeilToInt(length / 6f));
            float step = length / pieces;
            for (int k = 0; k < pieces; k++)
            {
                float s0 = k * step, s1 = (k + 1) * step;
                Vector3 mid = p0 + along * ((s0 + s1) * 0.5f) + outward * (WallThickness * 0.5f);
                var mb = new MeshBuild(2);
                // Body, from the inner line outward, plus a plinth along the inner foot
                Vector3 bodyC = mid + Vector3.up * (WallHeight * 0.5f);
                mb.Box(0, bodyC, along, outward, new Vector3((s1 - s0) * 0.5f, WallHeight * 0.5f, WallThickness * 0.5f), false);
                Vector3 baseLine = p0 + along * ((s0 + s1) * 0.5f);
                mb.Box(1, baseLine + inward * 0.12f + Vector3.up * 0.35f, along, outward, new Vector3((s1 - s0) * 0.5f, 0.35f, 0.24f), false);
                // Cornice band under the battlements, proud of both faces
                mb.Box(1, mid + Vector3.up * (WallHeight - 0.3f), along, outward, new Vector3((s1 - s0) * 0.5f, 0.3f, WallThickness * 0.5f + 0.22f), false);
                // Battlements on the outer edge, a low parapet on the inner edge
                foreach (float m in merlons)
                {
                    if (m < s0 || m >= s1) continue;
                    Vector3 mc = p0 + along * m + outward * (WallThickness - 0.4f) + Vector3.up * (WallHeight + 0.65f);
                    mb.Box(1, mc, along, outward, new Vector3(merlonW * 0.5f, 0.65f, 0.4f), false);
                }
                Vector3 lip = p0 + along * ((s0 + s1) * 0.5f) + outward * (WallThickness - 0.4f) + Vector3.up * (WallHeight + 0.2f);
                mb.Box(1, lip, along, outward, new Vector3((s1 - s0) * 0.5f, 0.2f, 0.4f), false);
                Vector3 innerLip = p0 + along * ((s0 + s1) * 0.5f) + outward * 0.25f + Vector3.up * (WallHeight + 0.3f);
                mb.Box(1, innerLip, along, outward, new Vector3((s1 - s0) * 0.5f, 0.3f, 0.25f), false);

                float yaw = Mathf.Atan2(along.x, along.z) * Mathf.Rad2Deg;
                GameObject piece = Piece(name + "_" + k, parent, mid, yaw, mb, stone, trim);
                var box = piece.AddComponent<BoxCollider>();
                // Local axes: z = along (yaw from +z), x = right of along = outward
                box.center = new Vector3(0f, WallHeight * 0.5f, 0f);
                box.size = new Vector3(WallThickness, WallHeight, s1 - s0);
            }
        }

        #endregion

        #region Towers

        private static void BuildTowers()
        {
            Transform towers = Group("Towers", root);
            for (int i = 0; i < Corners.Length; i++)
            {
                Vector3 at = new Vector3(Corners[i].x, 0f, Corners[i].y);
                if (BigTower[i]) RoundTower(towers, "Tower_" + "ABCDEHIJ"[i], at, BigTowerRadius, BigTowerHeight, false);
                else RoundTower(towers, "Turret_" + "ABCDEHIJ"[i], at, TurretRadius, TurretHeight, true);
            }
        }

        private static GameObject RoundTower(Transform parent, string name, Vector3 at, float r, float h, bool coneRoof)
        {
            var mb = new MeshBuild(4);
            int sides = r > 4f ? 24 : 16;
            mb.Cylinder(1, at, r + 0.35f, 0f, 0.8f, sides, true);          // plinth
            mb.Cylinder(0, at, r, 0.8f, h - 1.2f, sides, false);           // shaft
            if (coneRoof)
            {
                mb.Cylinder(1, at, r + 0.3f, h - 1.2f, h, sides, true);    // eaves band
                mb.Cone(3, at, r + 0.75f, h, h + r * 1.7f, sides);
            }
            else
            {
                mb.Cylinder(1, at, r + 0.45f, h - 1.2f, h, sides, true);   // corbelled crown
                int merlons = Mathf.Max(6, Mathf.RoundToInt(2f * Mathf.PI * (r + 0.2f) / 2.2f));
                for (int m = 0; m < merlons; m++)
                {
                    float ang = (m + 0.5f) * Mathf.PI * 2f / merlons;
                    Vector3 radial = new Vector3(Mathf.Cos(ang), 0f, Mathf.Sin(ang));
                    Vector3 tangent = new Vector3(-radial.z, 0f, radial.x);
                    mb.Box(1, at + radial * (r + 0.05f) + Vector3.up * (h + 0.65f), tangent, radial, new Vector3(0.6f, 0.65f, 0.38f), false);
                }
            }
            // Arrow slits all round, two rows
            int slits = r > 4f ? 6 : 4;
            for (int m = 0; m < slits; m++)
            {
                float ang = (m + 0.25f) * Mathf.PI * 2f / slits;
                Vector3 radial = new Vector3(Mathf.Cos(ang), 0f, Mathf.Sin(ang));
                for (int row = 0; row < 2; row++)
                {
                    float y = h * (0.38f + row * 0.3f);
                    mb.Slit(2, at + radial * (r + 0.02f) + Vector3.up * y, radial, 0.28f, 1.5f);
                }
            }

            GameObject go = Piece(name, parent, at, 0f, mb, stone, trim, window, slate);
            var cap = go.AddComponent<CapsuleCollider>();
            cap.radius = r + 0.2f;
            cap.height = h + 2f * (r + 0.2f);
            cap.center = new Vector3(0f, h * 0.5f, 0f);
            return go;
        }

        #endregion

        #region Gatehouse

        private static void BuildGatehouse()
        {
            Transform gate = Group("Gatehouse", root);
            for (int s = -1; s <= 1; s += 2)
            {
                RoundTower(gate, s < 0 ? "Gate_Tower_W" : "Gate_Tower_E", new Vector3(s * GateTowerX, 0f, GateTowerZ), GateTowerRadius, GateTowerHeight, false);
            }

            // Lintel block over the door, set back behind the braziers that stand on the door frame
            var mb = new MeshBuild(2);
            const float top = 12f;
            float back = -44f - WallThickness;
            Vector3 x = Vector3.right, z = Vector3.forward;
            mb.Box(0, new Vector3(0f, (DoorTop + top) * 0.5f, (LintelInner + back) * 0.5f), x, z,
                new Vector3(GateTowerX, (top - DoorTop) * 0.5f, (LintelInner - back) * 0.5f), false);
            mb.Box(1, new Vector3(0f, top - 0.3f, (LintelInner + back) * 0.5f), x, z, new Vector3(GateTowerX - 2f, 0.3f, (LintelInner - back) * 0.5f + 0.22f), false);
            for (int m = -2; m <= 2; m++)
            {
                mb.Box(1, new Vector3(m * 2.15f, top + 0.65f, back + 0.4f), x, z, new Vector3(0.6f, 0.65f, 0.4f), false);
            }
            mb.Box(1, new Vector3(0f, top + 0.3f, LintelInner - 0.25f), x, z, new Vector3(GateTowerX - 2f, 0.3f, 0.25f), false);
            // Iron portcullis teeth just showing under the lintel
            for (int t = -3; t <= 3; t++)
            {
                mb.Box(1, new Vector3(t * 1.25f, DoorTop - 0.05f, back + 0.9f), x, z, new Vector3(0.07f, 0.25f, 0.07f), false);
            }
            GameObject lintel = Piece("Gate_Lintel", gate, new Vector3(0f, 0f, (LintelInner + back) * 0.5f), 0f, mb, stone, trim);
            var box = lintel.AddComponent<BoxCollider>();
            box.center = new Vector3(0f, (DoorTop + top) * 0.5f + 0.4f, 0f);
            box.size = new Vector3(GateTowerX * 2f, top - DoorTop + 0.8f, LintelInner - back);
        }

        #endregion

        #region Keep

        private static void BuildKeep()
        {
            Transform keep = Group("Keep", root);
            Vector3 x = Vector3.right, z = Vector3.forward;
            const float frontWall = 3f; // front wall depth around the door passage

            // Front wall either side of the door and over it, then the body behind the passage
            KeepBlock(keep, "Keep_Front_W", new Vector3(-(KeepHalfWidth + GateHalf) * 0.5f, 0f, KeepFront + frontWall * 0.5f),
                new Vector3((KeepHalfWidth - GateHalf) * 0.5f, KeepHeight * 0.5f, frontWall * 0.5f), 0f, true);
            KeepBlock(keep, "Keep_Front_E", new Vector3((KeepHalfWidth + GateHalf) * 0.5f, 0f, KeepFront + frontWall * 0.5f),
                new Vector3((KeepHalfWidth - GateHalf) * 0.5f, KeepHeight * 0.5f, frontWall * 0.5f), 0f, true);
            KeepBlock(keep, "Keep_Front_Over_Door", new Vector3(0f, DoorTop, KeepFront + frontWall * 0.5f),
                new Vector3(GateHalf, (KeepHeight - DoorTop) * 0.5f, frontWall * 0.5f), 0f, true);
            float bodyFront = KeepFront + frontWall;
            KeepBlock(keep, "Keep_Body", new Vector3(0f, 0f, (bodyFront + KeepBack) * 0.5f),
                new Vector3(KeepHalfWidth, KeepHeight * 0.5f, (KeepBack - bodyFront) * 0.5f), 0f, false);

            // Battlements, cornice and windows as one dressing mesh (no collider)
            var mb = new MeshBuild(3);
            float cy = KeepHeight - 0.35f;
            float cz = (KeepFront + KeepBack) * 0.5f, hz = (KeepBack - KeepFront) * 0.5f;
            mb.Box(1, new Vector3(0f, cy, KeepFront + 0.15f), x, z, new Vector3(KeepHalfWidth, 0.35f, 0.4f), false);
            mb.Box(1, new Vector3(0f, cy, KeepBack - 0.15f), x, z, new Vector3(KeepHalfWidth, 0.35f, 0.4f), false);
            mb.Box(1, new Vector3(-KeepHalfWidth + 0.15f, cy, cz), x, z, new Vector3(0.4f, 0.35f, hz), false);
            mb.Box(1, new Vector3(KeepHalfWidth - 0.15f, cy, cz), x, z, new Vector3(0.4f, 0.35f, hz), false);
            // Merlons along the four roof edges
            for (float mx = -KeepHalfWidth + 4f; mx <= KeepHalfWidth - 3.9f; mx += 2.2f)
            {
                mb.Box(1, new Vector3(mx, KeepHeight + 0.65f, KeepFront + 0.4f), x, z, new Vector3(0.6f, 0.65f, 0.4f), false);
                mb.Box(1, new Vector3(mx, KeepHeight + 0.65f, KeepBack - 0.4f), x, z, new Vector3(0.6f, 0.65f, 0.4f), false);
            }
            for (float mz = KeepFront + 4f; mz <= KeepBack - 3.9f; mz += 2.2f)
            {
                mb.Box(1, new Vector3(-KeepHalfWidth + 0.4f, KeepHeight + 0.65f, mz), x, z, new Vector3(0.4f, 0.65f, 0.6f), false);
                mb.Box(1, new Vector3(KeepHalfWidth - 0.4f, KeepHeight + 0.65f, mz), x, z, new Vector3(0.4f, 0.65f, 0.6f), false);
            }
            // Pointed windows: one above the door, a pair on each side face
            mb.ArchWindow(2, new Vector3(0f, 13.4f, KeepFront - 0.02f), -z, 1.5f, 3.4f);
            mb.Box(1, new Vector3(0f, 13.25f, KeepFront - 0.12f), x, z, new Vector3(1.1f, 0.12f, 0.14f), false);
            foreach (float wz in new[] { 56f, 65f })
            {
                mb.ArchWindow(2, new Vector3(-KeepHalfWidth - 0.02f, 10.5f, wz), -x, 1.4f, 3.2f);
                mb.ArchWindow(2, new Vector3(KeepHalfWidth + 0.02f, 10.5f, wz), x, 1.4f, 3.2f);
            }
            Piece("Keep_Battlements", keep, new Vector3(0f, 0f, cz), 0f, mb, stone, trim, window);

            // Square corner turrets rising above the roof
            foreach (Vector2 c in new[] { new Vector2(-KeepHalfWidth, KeepFront), new Vector2(KeepHalfWidth, KeepFront),
                         new Vector2(-KeepHalfWidth, KeepBack), new Vector2(KeepHalfWidth, KeepBack) })
            {
                SquareTurret(keep, "Keep_Turret", new Vector3(c.x, 0f, c.y), 2.5f, 22.5f);
            }

            // Red banners either side of the door
            GameObject bannerMeshSource = null;
            Transform dressing = FindPath("Zone_Dressing/Banners");
            if (dressing != null && dressing.childCount > 0) bannerMeshSource = dressing.GetChild(0).gameObject;
            if (bannerMeshSource != null)
            {
                for (int s = -1; s <= 1; s += 2)
                {
                    GameObject banner = Object.Instantiate(bannerMeshSource, keep);
                    banner.name = "Keep_Banner_Red";
                    banner.SetActive(true);
                    banner.transform.position = new Vector3(s * 8.6f, 16.6f, KeepFront - 0.08f);
                    banner.transform.rotation = Quaternion.identity;
                    banner.transform.localScale = new Vector3(1.35f, 1.45f, 1f);
                    var r = banner.GetComponent<MeshRenderer>();
                    Material[] ms = r.sharedMaterials;
                    for (int i = 0; i < ms.Length; i++)
                    {
                        if (ms[i] != null && ms[i].name.Contains("BannerPurple")) ms[i] = redBanner;
                    }
                    r.sharedMaterials = ms;
                }
            }
        }

        private static void KeepBlock(Transform parent, string name, Vector3 baseCentre, Vector3 half, float yaw, bool plinth)
        {
            var mb = new MeshBuild(2);
            Vector3 c = baseCentre + Vector3.up * half.y;
            mb.Box(0, c, Vector3.right, Vector3.forward, half, false);
            if (plinth)
            {
                mb.Box(1, new Vector3(c.x, baseCentre.y + 0.4f, baseCentre.z - half.z - 0.12f), Vector3.right, Vector3.forward, new Vector3(half.x, 0.4f, 0.24f), false);
            }
            GameObject go = Piece(name, parent, new Vector3(c.x, 0f, c.z), yaw, mb, stone, trim);
            var box = go.AddComponent<BoxCollider>();
            box.center = new Vector3(0f, c.y, 0f);
            box.size = half * 2f;
        }

        private static void SquareTurret(Transform parent, string name, Vector3 at, float half, float h)
        {
            var mb = new MeshBuild(2);
            Vector3 x = Vector3.right, z = Vector3.forward;
            mb.Box(1, at + Vector3.up * 0.4f, x, z, new Vector3(half + 0.3f, 0.4f, half + 0.3f), false);
            mb.Box(0, at + Vector3.up * (h * 0.5f), x, z, new Vector3(half, h * 0.5f, half), false);
            mb.Box(1, at + Vector3.up * (h - 0.4f), x, z, new Vector3(half + 0.4f, 0.4f, half + 0.4f), false);
            for (int side = 0; side < 4; side++)
            {
                Vector3 n = Quaternion.Euler(0f, side * 90f, 0f) * Vector3.forward;
                Vector3 t = new Vector3(n.z, 0f, -n.x);
                for (int m = -1; m <= 1; m++)
                {
                    mb.Box(1, at + n * (half + 0.05f) + t * (m * 1.75f) + Vector3.up * (h + 0.6f), t, n, new Vector3(0.5f, 0.6f, 0.35f), false);
                }
            }
            GameObject go = Piece(name, parent, at, 0f, mb, stone, trim);
            var box = go.AddComponent<BoxCollider>();
            box.center = new Vector3(0f, h * 0.5f, 0f);
            box.size = new Vector3(half * 2f, h, half * 2f);
        }

        #endregion

        #region Stable

        private static void BuildStable()
        {
            Transform stable = Group("Stable", root);
            const float back = 43.6f, front = 37f, z0 = -27f, z1 = -3f, eaveFront = 3.2f, eaveBack = 5f;
            Vector3 x = Vector3.right, z = Vector3.forward;
            var mb = new MeshBuild(5).Tile(0, Plank).Tile(1, Plank).Tile(2, Plank); // 0 planks, 1 dark timber, 2 roof, 3 straw, 4 water

            // Back and end walls, end walls cut to the roof slope
            mb.Box(0, new Vector3(back, eaveBack * 0.5f, (z0 + z1) * 0.5f), x, z, new Vector3(0.15f, eaveBack * 0.5f, (z1 - z0) * 0.5f), false);
            foreach (float ez in new[] { z0, z1 })
            {
                mb.Prism(0, new List<Vector3>
                {
                    new Vector3(front + 0.2f, 0f, ez), new Vector3(back, 0f, ez), new Vector3(back, eaveBack, ez), new Vector3(front + 0.2f, eaveFront, ez)
                }, new Vector3(0f, 0f, ez == z0 ? 0.15f : -0.15f));
            }
            // Posts, a beam over the front, stall partitions and rails
            for (float pz = z0; pz <= z1 + 0.01f; pz += 6f)
            {
                mb.Box(1, new Vector3(front, eaveFront * 0.5f, pz), x, z, new Vector3(0.2f, eaveFront * 0.5f, 0.2f), false);
                if (pz > z0 + 0.1f && pz < z1 - 0.1f)
                {
                    mb.Box(0, new Vector3((front + back) * 0.5f + 0.6f, 0.9f, pz), x, z, new Vector3((back - front) * 0.5f - 0.6f, 0.9f, 0.08f), false);
                }
            }
            mb.Box(1, new Vector3(front, eaveFront - 0.15f, (z0 + z1) * 0.5f), x, z, new Vector3(0.22f, 0.18f, (z1 - z0) * 0.5f + 0.2f), false);
            for (float pz = z0; pz < z1 - 0.1f; pz += 6f)
            {
                // Rails across each stall front with a gap in the middle (the stall gate stands open)
                foreach (float ry in new[] { 0.6f, 1.15f })
                {
                    mb.Box(1, new Vector3(front, ry, pz + 1.35f), x, z, new Vector3(0.07f, 0.06f, 1.2f), false);
                    mb.Box(1, new Vector3(front, ry, pz + 4.65f), x, z, new Vector3(0.07f, 0.06f, 1.2f), false);
                }
                // An open stall gate swung against the partition
                mb.Box(1, new Vector3(front + 1.05f, 0.85f, pz + 2.6f), x, z, new Vector3(1.0f, 0.45f, 0.05f), false);
            }
            // Roof: plank slab on the slope, overhanging the front
            const float overhang = 1.2f;
            float slope = (eaveBack - eaveFront) / (back - front);
            float fx = front - overhang, fy = eaveFront - slope * overhang;
            mb.Prism(2, new List<Vector3>
            {
                new Vector3(fx, fy, z0 - 0.6f), new Vector3(back + 0.4f, eaveBack + slope * 0.4f, z0 - 0.6f),
                new Vector3(back + 0.4f, eaveBack + slope * 0.4f + 0.22f, z0 - 0.6f), new Vector3(fx, fy + 0.22f, z0 - 0.6f)
            }, new Vector3(0f, 0f, z1 - z0 + 1.2f));
            // Straw floor and a water trough out front
            mb.FlatQuad(3, front, z0 + 0.15f, back - 0.15f, z1 - 0.15f, 0.03f);
            mb.Box(1, new Vector3(front - 1.4f, 0.4f, -21f), x, z, new Vector3(0.45f, 0.4f, 2.4f), false);
            mb.FlatQuad(4, front - 1.75f, -23.2f, front - 1.05f, -18.8f, 0.72f);

            GameObject go = Piece("Stable_Shell", stable, new Vector3((front + back) * 0.5f, 0f, (z0 + z1) * 0.5f), 0f, mb, wood, woodDark, roof, hay, water);
            var box = go.AddComponent<BoxCollider>();
            box.center = new Vector3(-0.3f, 1.8f, 0f);
            box.size = new Vector3(back - front + 0.8f, 3.6f, z1 - z0 + 0.4f);

            // Hay in the stalls and a stack by the south end
            for (int i = 0; i < 4; i++)
            {
                PlaceProp(stable, "Assets/PREFABS/Village/Village_HayBale.prefab", new Vector3(42.3f, 0f, z0 + 3f + i * 6f), 90f + i * 17f, 1.1f);
            }
            PlaceProp(stable, "Assets/PREFABS/Village/Village_HayBale.prefab", new Vector3(34.4f, 0f, -29.4f), 10f, 1.15f);
            PlaceProp(stable, "Assets/PREFABS/Village/Village_HayBale.prefab", new Vector3(35.9f, 0f, -30.0f), 75f, 1.15f);
            PlaceProp(stable, "Assets/PREFABS/Village/Village_HayBale.prefab", new Vector3(35.1f, 1.25f, -29.7f), 40f, 1.15f);
            PlaceProp(stable, "Assets/PREFABS/Village/Village_Cart.prefab", new Vector3(31.5f, 0f, -8f), 200f, 1.15f);
            PlaceProp(stable, "Assets/PREFABS/Village/Village_Sack.prefab", new Vector3(34.6f, 0f, -12.4f), 20f, 1.2f);
            PlaceProp(stable, "Assets/PREFABS/Village/Village_Sack.prefab", new Vector3(35.2f, 0f, -13.1f), 70f, 1.2f);
        }

        #endregion

        #region Props

        private static void BuildProps()
        {
            Transform props = Group("Props", root);
            PlaceProp(props, "Assets/PREFABS/Well.prefab", new Vector3(-24f, 0f, -4f), 25f, 1.15f);

            // Stores by the gate
            PlaceProp(props, "Assets/PREFABS/Box_1.prefab", new Vector3(-21.5f, 0f, -40.6f), 8f, 1f);
            PlaceProp(props, "Assets/PREFABS/Box_3.prefab", new Vector3(-18.6f, 0f, -41.2f), -4f, 1f);
            PlaceProp(props, "Assets/PREFABS/Box_1.prefab", new Vector3(-21.4f, 1.55f, -40.7f), 30f, 0.8f);
            PlaceProp(props, "Assets/PREFABS/Barrel.prefab", new Vector3(-24.6f, 0f, -39.6f), 0f, 1f);
            PlaceProp(props, "Assets/PREFABS/Barrel.prefab", new Vector3(-23.9f, 0f, -37.9f), 40f, 1f);
            PlaceProp(props, "Assets/PREFABS/Village/Village_Woodpile.prefab", new Vector3(21.5f, 0f, -40.8f), 90f, 1f);
            PlaceProp(props, "Assets/PREFABS/Barrel.prefab", new Vector3(17.4f, 0f, -41.4f), 0f, 1f);

            // Supplies against the keep, either side of the Commander's square
            PlaceProp(props, "Assets/PREFABS/Box_3.prefab", new Vector3(-20.5f, 0f, 43.3f), 0f, 1f);
            PlaceProp(props, "Assets/PREFABS/Box_1.prefab", new Vector3(-23.6f, 0f, 43.2f), 12f, 1f);
            PlaceProp(props, "Assets/PREFABS/Barrel.prefab", new Vector3(-18.2f, 0f, 43.4f), 0f, 1f);
            PlaceProp(props, "Assets/PREFABS/Barrel.prefab", new Vector3(20.2f, 0f, 43.5f), 0f, 1f);
            PlaceProp(props, "Assets/PREFABS/Barrel.prefab", new Vector3(21.8f, 0f, 43.1f), 50f, 1f);
            PlaceProp(props, "Assets/PREFABS/Village/Village_Sack.prefab", new Vector3(23.5f, 0f, 43.4f), 0f, 1.2f);
            PlaceProp(props, "Assets/PREFABS/Box_1.prefab", new Vector3(25.2f, 0f, 42.9f), -10f, 1f);

            // Training yard extras on the west side
            PlaceProp(props, "Assets/PREFABS/Village/Village_HayBale.prefab", new Vector3(-39.5f, 0f, -24.6f), 0f, 1.1f);
            PlaceProp(props, "Assets/PREFABS/Barrel.prefab", new Vector3(-41.4f, 0f, 3.5f), 0f, 1f);
        }

        #endregion

        #region Old shell, gameplay objects

        /// <summary>Switches off the old cube walls, square towers, battlements and gate dressing (kept in the scene, inactive).</summary>
        private static void RetireOldShell(Scene scene)
        {
            SetActive("Walls", false);
            SetActive("Door_Courtyard_CastleHall/Door_Wall_Fill", false);
            SetActive("Door_Courtyard_Forest/Door_Wall_Fill", false);
            SetActive("Zone_Dressing/Courtyard_Battlements", false);
            SetActive("Zone_Dressing/Gatehouse", false);
            Transform towers = FindPath("Zone_Dressing/Corner_Towers");
            if (towers != null)
            {
                foreach (Transform t in towers)
                {
                    if (t.name == "Tower") t.gameObject.SetActive(false);
                }
            }

            // The floor collider stays for raycasts and the nav mesh; it now reaches under the wider north and east walls
            Transform floor = FindPath("Courtyard_Floor");
            if (floor != null)
            {
                floor.localScale = new Vector3(100f, 1f, 100f);
                var r = floor.GetComponent<MeshRenderer>();
                if (r != null) r.enabled = false;
            }

            // Purple banners onto the north curtain walls either side of the keep
            Transform banners = FindPath("Zone_Dressing/Banners");
            if (banners != null)
            {
                float[] xs = { -26f, -19.5f, 20.5f, 27f };
                for (int i = 0; i < banners.childCount && i < xs.Length; i++)
                {
                    banners.GetChild(i).position = new Vector3(xs[i], 8.25f, 46f - 0.06f);
                }
            }
        }

        private static void PlaceGameplay(Scene scene)
        {
            Quaternion facingGate = Quaternion.Euler(0f, 180f, 0f);
            Transform boss = FindPath("Enemies/Boss_CursedCommander");
            if (boss != null) boss.SetPositionAndRotation(CommanderSpot, facingGate);
            Transform npc = FindPath("NPC_CursedCommander");
            if (npc != null) npc.SetPositionAndRotation(CommanderSpot, facingGate);
            Transform guard = FindPath("Enemies/Courtyard_Skeleton");
            if (guard != null) guard.SetPositionAndRotation(new Vector3(-7f, 1.5f, 33f), facingGate);

            // The encounter starts once the hero crosses z 12, about 15 tiles short of the Commander; the 32x32 grid
            // keeps its centre (z 19) and so still spans z -6.6..44.6 between the fountain and the keep
            Transform trigger = FindPath("Courtyard_Encounter_Trigger");
            if (trigger != null)
            {
                var box = trigger.GetComponent<BoxCollider>();
                if (box != null)
                {
                    box.center = new Vector3(1f, 0f, 44f - trigger.position.z - 16f);
                    box.size = new Vector3(92f, 6f, 32f);
                    EditorUtility.SetDirty(box);
                }
            }

            // Exit signs hang flat on the keep and the gate lintel instead of sinking into the stone
            SignAnchor("Door_Courtyard_CastleHall", new Vector3(0f, 10.9f, KeepFront - 0.2f));
            SignAnchor("Door_Courtyard_Forest", new Vector3(0f, 10.6f, LintelInner + 0.2f));
        }

        private static void SignAnchor(string doorPath, Vector3 world)
        {
            Transform door = FindPath(doorPath);
            if (door == null) return;
            Transform anchor = door.Find(ZoneExitSignAnchorName);
            if (anchor == null)
            {
                anchor = new GameObject(ZoneExitSignAnchorName).transform;
                anchor.SetParent(door, false);
            }
            anchor.position = world;
            anchor.rotation = door.rotation;
        }

        private const string ZoneExitSignAnchorName = "Sign_Anchor";

        private static void SetActive(string path, bool active)
        {
            Transform t = FindPath(path);
            if (t != null) t.gameObject.SetActive(active);
            else Debug.LogWarning("[CourtyardRebuild] Not found: " + path);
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

        /// <summary>
        /// Places a pack prefab so its renderers' footprint centre sits on <paramref name="at"/> (xz) and its base on
        /// at.y; several pack prefabs keep their mesh far from the prefab origin.
        /// </summary>
        private static GameObject PlaceProp(Transform parent, string path, Vector3 at, float yaw, float scale)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (prefab == null) { Debug.LogWarning("[CourtyardRebuild] Missing prefab " + path); return null; }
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
            EnsureFolder(Path.GetDirectoryName(MeshAsset).Replace('\\', '/'));
            AssetDatabase.DeleteAsset(MeshAsset);
            AssetDatabase.CreateAsset(meshes[0], MeshAsset);
            for (int i = 1; i < meshes.Count; i++) AssetDatabase.AddObjectToAsset(meshes[i], MeshAsset);
            AssetDatabase.ImportAsset(MeshAsset);
        }

        #endregion

        #region Materials and textures

        private static void BuildTextures()
        {
            EnsureFolder(TexDir);
            // Clean light-grey ashlar, 4 courses per 4 m
            StoneTexture(WallTex, WallNormal, new[] { 1f, 1f, 1f, 1f }, 1.3f, 2.5f, 0.03f, 0.06f, 20261011, 0.07f, 0f,
                new Color(0.72f, 0.72f, 0.70f), new Color(0.64f, 0.645f, 0.63f), new Color(0.40f, 0.40f, 0.39f), new Color(0.80f, 0.80f, 0.78f), 0.5f);
            // Hand-laid flagstones: rows of uneven width, short slabs, wobbly joints and more tone per slab
            StoneTexture(PavingTex, PavingNormal, new[] { 0.95f, 0.6f, 0.8f, 0.55f, 0.65f, 0.45f }, 0.5f, 1.35f, 0.04f, 0.05f, 20261012, 0.16f, 0.035f,
                new Color(0.62f, 0.615f, 0.59f), new Color(0.53f, 0.525f, 0.505f), new Color(0.26f, 0.26f, 0.25f), new Color(0.68f, 0.67f, 0.64f), 0.2f);
        }

        private static void BuildMaterials()
        {
            EnsureFolder(MatDir);
            Texture2D wallTex = AssetDatabase.LoadAssetAtPath<Texture2D>(WallTex);
            Texture2D wallNrm = AssetDatabase.LoadAssetAtPath<Texture2D>(WallNormal);
            Texture2D paveTex = AssetDatabase.LoadAssetAtPath<Texture2D>(PavingTex);
            Texture2D paveNrm = AssetDatabase.LoadAssetAtPath<Texture2D>(PavingNormal);
            Texture2D planks = AssetDatabase.LoadAssetAtPath<Texture2D>(PlankTex);
            Texture2D meadow = AssetDatabase.LoadAssetAtPath<Texture2D>(GrassTex);

            stone = Lit("M_CY_WallStone", wallTex, wallNrm, new Color(0.93f, 0.93f, 0.92f), 0.08f);
            trim = Lit("M_CY_StoneTrim", wallTex, wallNrm, Color.white, 0.08f);
            paving = Lit("M_CY_Paving", paveTex, paveNrm, new Color(0.92f, 0.92f, 0.91f), 0.12f);
            road = Lit("M_CY_Road", paveTex, paveNrm, new Color(1f, 0.99f, 0.96f), 0.12f);
            grass = Lit("M_CY_Meadow", meadow, null, new Color(0.36f, 0.42f, 0.34f), 0.02f);
            slate = Lit("M_CY_Slate", null, null, new Color(0.24f, 0.27f, 0.34f), 0.2f);
            window = Lit("M_CY_Window", null, null, new Color(0.035f, 0.035f, 0.045f), 0f);
            wood = Lit("M_CY_Planks", planks, null, new Color(0.86f, 0.80f, 0.74f), 0.05f);
            woodDark = Lit("M_CY_Timber", planks, null, new Color(0.50f, 0.40f, 0.33f), 0.05f);
            roof = Lit("M_CY_RoofPlanks", planks, null, new Color(0.62f, 0.40f, 0.30f), 0.05f);
            hay = AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/Zones/M_Zone_Hay.mat");
            water = AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/Zones/M_Zone_WaterGreen.mat");
            redBanner = AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/Zones/M_Zone_CarpetRed.mat");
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

        /// <summary>
        /// Paints a tileable stone texture (block courses in running bond with rounded corners, joints and a pale rim)
        /// covering <see cref="StoneTile"/> metres, plus a normal map from the block bevels.
        /// </summary>
        private static void StoneTexture(string albedoPath, string normalPath, float[] rowHeights, float minLen, float maxLen, float mortar, float bevel, int seed,
            float tintSpread, float wobble, Color stoneA, Color stoneB, Color joint, Color rim, float rimStrength)
        {
            int rows = rowHeights.Length;
            // Course boundaries scaled so the rows fill the tile exactly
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
                    // Wobble the joints a little so slabs look hand-cut (tileable noise keeps the repeat seamless)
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

        /// <summary>Overview, top-down and follow-camera shots of the courtyard (batch mode renders through Camera.Render).</summary>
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
            Shot(cam, new Vector3(0f, 95f, -95f), new Vector3(0f, 0f, 4f), dir + "/" + tag + "_overview.png", 1920, 1080);
            Shot(cam, new Vector3(0f, 150f, 4f), Vector3.zero, dir + "/" + tag + "_top.png", 1400, 1400, true);
            Shot(cam, new Vector3(-70f, 45f, -60f), new Vector3(0f, 0f, 8f), dir + "/" + tag + "_corner.png", 1920, 1080);
            Shot(cam, new Vector3(60f, 30f, -45f), new Vector3(20f, 0f, 0f), dir + "/" + tag + "_stable.png", 1920, 1080);
            RenderSettings.fog = fog;
            // In-game follow camera offset (-6, 12, -12)
            Vector3[] targets = { new Vector3(0f, 0f, -28f), new Vector3(0f, 0f, 0f), new Vector3(0f, 0f, 30f), new Vector3(-30f, 0f, 20f), new Vector3(28f, 0f, -12f) };
            for (int i = 0; i < targets.Length; i++)
            {
                Shot(cam, targets[i] + new Vector3(-6f, 12f, -12f), targets[i] + Vector3.up, dir + "/" + tag + "_game" + (i + 1) + ".png", 1600, 900);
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

            /// <summary>Metres covered by one texture repeat on a submesh (planks, meadow) instead of the stone tile.</summary>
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

            /// <summary>Vertical cylinder with flat facets; UVs wrap a whole number of stone repeats around it.</summary>
            public void Cylinder(int s, Vector3 c, float r, float y0, float y1, int sides, bool capTop)
            {
                float around = Mathf.Max(1, Mathf.Round(2f * Mathf.PI * r / StoneTile));
                for (int i = 0; i < sides; i++)
                {
                    float a0 = i * Mathf.PI * 2f / sides, a1 = (i + 1) * Mathf.PI * 2f / sides;
                    Vector3 d0 = new Vector3(Mathf.Cos(a0), 0f, Mathf.Sin(a0)), d1 = new Vector3(Mathf.Cos(a1), 0f, Mathf.Sin(a1));
                    Vector3 mid = (d0 + d1).normalized;
                    float u0 = -(float)i / sides * around, u1 = -(float)(i + 1) / sides * around;
                    Quad(s, c + d0 * r + Vector3.up * y0, c + d0 * r + Vector3.up * y1, c + d1 * r + Vector3.up * y1, c + d1 * r + Vector3.up * y0, mid,
                        new[] { new Vector2(u0, y0 / StoneTile), new Vector2(u0, y1 / StoneTile), new Vector2(u1, y1 / StoneTile), new Vector2(u1, y0 / StoneTile) });
                    if (capTop) Tri(s, c + Vector3.up * y1, c + d0 * r + Vector3.up * y1, c + d1 * r + Vector3.up * y1, Vector3.up);
                }
            }

            public void Cone(int s, Vector3 c, float r, float y0, float apex, int sides)
            {
                Vector3 top = c + Vector3.up * apex;
                for (int i = 0; i < sides; i++)
                {
                    float a0 = i * Mathf.PI * 2f / sides, a1 = (i + 1) * Mathf.PI * 2f / sides;
                    Vector3 p0 = c + new Vector3(Mathf.Cos(a0), 0f, Mathf.Sin(a0)) * r + Vector3.up * y0;
                    Vector3 p1 = c + new Vector3(Mathf.Cos(a1), 0f, Mathf.Sin(a1)) * r + Vector3.up * y0;
                    Vector3 outward = ((p0 + p1) * 0.5f - c);
                    outward.y = 0f;
                    outward = outward.normalized + Vector3.up * 0.5f;
                    Tri(s, p0, top, p1, outward);
                    Tri(s, c + Vector3.up * y0, p1, p0, Vector3.down);
                }
            }

            public void Annulus(int s, Vector3 c, float r0, float r1, int sides)
            {
                for (int i = 0; i < sides; i++)
                {
                    float a0 = i * Mathf.PI * 2f / sides, a1 = (i + 1) * Mathf.PI * 2f / sides;
                    Vector3 d0 = new Vector3(Mathf.Cos(a0), 0f, Mathf.Sin(a0)), d1 = new Vector3(Mathf.Cos(a1), 0f, Mathf.Sin(a1));
                    Quad(s, c + d0 * r0, c + d0 * r1, c + d1 * r1, c + d1 * r0, Vector3.up);
                }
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

            /// <summary>A dark arrow slit on a wall face (a thin quad just proud of it).</summary>
            public void Slit(int s, Vector3 c, Vector3 normal, float halfW, float halfH)
            {
                Vector3 t = Vector3.Cross(normal, Vector3.up).normalized * halfW;
                Vector3 up = Vector3.up * halfH;
                Quad(s, c - t - up, c - t + up, c + t + up, c + t - up, normal);
            }

            /// <summary>A pointed-arch window: a dark rectangle with a gable on top, flat on the wall.</summary>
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
                var mesh = new Mesh { name = "CY_" + name };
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
