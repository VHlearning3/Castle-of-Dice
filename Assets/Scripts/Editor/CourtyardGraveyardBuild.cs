using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using CastleOfTheD20.World;

namespace CastleOfTheD20.Editor
{
    /// <summary>
    /// The approach to the Castle Courtyard (Zone 3) on the Forest side, after Vili's sketch (2026-10-11): the hero
    /// arrives at the south end of a forest road (same grass, dirt road and trees as the Forest Path) next to a save
    /// shrine, follows the road north through a small spooky graveyard (chapel on a low hill, headstones, coffins, dead
    /// trees, green mist; two zombies and a skeleton guard), crosses a still, murky moat on a plank bridge and walks
    /// through the now open castle gate into the courtyard. The way back to the Forest Path is a gate at the road's
    /// south end.
    ///
    /// Everything new lives under one <see cref="RootName"/> root that a rerun replaces. The few edits to existing
    /// objects are small and repeatable: CourtyardRebuild's outer meadow and gate ramp are switched off (the new ground
    /// and bridge replace them), the gate's door leaves stand open, its dark passage is hidden, and the Forest exit
    /// trigger, the arrival spawn, the hero and the camera move to the road's south end.
    /// Graveyard props come from BlenderSources/Graveyard_build.py (Assets/Models/Graveyard).
    /// Batch only (no menu item): -executeMethod CastleOfTheD20.Editor.CourtyardGraveyardBuild.BatchBuildAndScreenshots
    /// (shots to the GRAVEYARD_SHOTS_DIR env var, else Screenshots/Graveyard). Rerun after CourtyardRebuild.
    /// </summary>
    public static class CourtyardGraveyardBuild
    {
        public const string RootName = "Courtyard_Approach";
        public const string ExitGateName = "Door_Courtyard_ForestRoad";
        public const string EncounterRoomKey = "Courtyard_Graveyard";
        private const string ScenePath = CourtyardRebuild.ScenePath;

        private const string ModelDir = "Assets/Models/Graveyard";
        private const string MatDir = "Assets/Materials/Graveyard";
        private const string TexDir = "Assets/Textures/Graveyard";
        private const string MeshAsset = ModelDir + "/Graveyard_Meshes.asset";

        /// <summary>Ground level outside the walls (CourtyardRebuild's meadow height).</summary>
        public const float G0 = -0.06f;

        // Moat: centre line around the whole castle, half width, water level
        public const float MoatHalfWidth = 4.5f;
        public const float WaterY = -0.85f;
        private const float BankWidth = 2.2f, MoatDepth = 2.0f;
        private static readonly Vector2[] MoatControl =
        {
            new Vector2(-38f, -58f), new Vector2(38f, -58f), new Vector2(56f, -42f), new Vector2(58f, 22f), new Vector2(46f, 58f),
            new Vector2(26f, 62f), new Vector2(24f, 84f), new Vector2(-24f, 84f), new Vector2(-26f, 62f), new Vector2(-44f, 58f),
            new Vector2(-56f, 40f), new Vector2(-56f, -42f),
        };

        // Bridge from the gate over the south moat
        public const float BridgeHalf = 3.0f, BridgeNorth = -49.6f, BridgeSouth = -64.6f, DeckTop = 0.18f;

        // Graveyard, forest road, arrival end
        public static readonly Rect Graveyard = new Rect(-30f, -100f, 60f, 34f);   // x -30..30, z -100..-66
        public static readonly Vector3 ChapelHill = new Vector3(-20f, 1.6f, -80f);
        private const float HillTop = 5.8f, HillFoot = 11f;
        public static readonly Vector3 SpawnPoint = new Vector3(0f, 0.5f, -150f);
        public static readonly Vector3 ExitGate = new Vector3(0f, 0f, -163f);
        public static readonly Vector3 ShrineSpot = new Vector3(6.6f, G0, -144.5f);
        /// <summary>The graveyard fight's trigger box (x/z) = the area its combat grid stays inside.</summary>
        public static readonly Rect FightArea = new Rect(-11f, -96f, 22f, 24f);

        private static readonly Vector2[] RoadControl =
        {
            new Vector2(0f, -62f), new Vector2(0f, -66f), new Vector2(0.4f, -80f), new Vector2(0f, -100f), new Vector2(3.5f, -111f),
            new Vector2(-2.5f, -124f), new Vector2(2.5f, -138f), new Vector2(0f, -150f), new Vector2(0f, -163f), new Vector2(0f, -178f),
            new Vector2(-3f, -200f), new Vector2(-5f, -215f),
        };

        private static Material grass, deadGrass, mud, dirt, water, scum, stone, stoneDark, planks, timber, mist, glowGreen;
        private static readonly List<Mesh> meshes = new List<Mesh>();
        private static Transform root;
        private static List<Vector2> moatLine;
        private static List<Vector2> roadLine;
        private static System.Random rng;

        #region Entry points

        public static void BatchBuildAndScreenshots()
        {
            Build();
            string dir = System.Environment.GetEnvironmentVariable("GRAVEYARD_SHOTS_DIR");
            Screenshots(string.IsNullOrEmpty(dir) ? "Screenshots/Graveyard" : dir, "after");
        }

        public static void BatchScreenshotsOnly()
        {
            EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            string dir = System.Environment.GetEnvironmentVariable("GRAVEYARD_SHOTS_DIR");
            Screenshots(string.IsNullOrEmpty(dir) ? "Screenshots/Graveyard" : dir, "after");
        }

        public static void Build()
        {
            Scene scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            // The Forest exit trigger lives in the exit gate: give it back to its old group before the old root goes
            Transform keptTrigger = FindPath(RootName + "/" + ExitGateName + "/Door_Courtyard_Forest_Trigger");
            Transform oldGroup = FindPath("Door_Courtyard_Forest");
            if (keptTrigger != null && oldGroup != null) keptTrigger.SetParent(oldGroup, true);
            foreach (GameObject go in scene.GetRootGameObjects())
            {
                if (go.name == RootName) Object.DestroyImmediate(go);
            }
            rng = new System.Random(20261011);
            meshes.Clear();
            EnsureFolder(MatDir);
            EnsureFolder(TexDir);
            BuildMaterials();
            ImportModels();
            moatLine = Chaikin(MoatControl, 3, true);
            roadLine = CatmullRom(RoadControl, 1f);

            root = new GameObject(RootName).transform;
            BuildGround();
            BuildMoat();
            BuildBridge();
            BuildRoad();
            BuildForest();
            BuildGraveyard();
            BuildEncounter();
            BuildShrine(scene);
            BuildExitGate();
            BuildBorders();
            SaveMeshes();
            EditExistingObjects();

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            AssetDatabase.SaveAssets();
            Debug.Log("[CourtyardGraveyardBuild] Built " + meshes.Count + " meshes under " + RootName + ".");
        }

        #endregion

        #region Height field

        /// <summary>Ground height outside the walls: flat, the moat channel, the chapel hill and soft hills far away.</summary>
        public static float Height(float x, float z)
        {
            float h = G0;
            float d = MoatDistance(x, z);
            if (d < MoatHalfWidth)
            {
                float t = Mathf.Clamp01((MoatHalfWidth - d) / BankWidth);
                return G0 - MoatDepth * t;
            }
            // Chapel hill: a flat top and a smooth fall
            float r = new Vector2(x - ChapelHill.x, z - ChapelHill.z).magnitude;
            if (r < HillFoot) h += ChapelHill.y * (1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(HillTop, HillFoot, r)));
            // Rolling ground far from where the hero walks
            float far = FarFromWalkable(x, z, d);
            if (far > 4f)
            {
                float lift = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(4f, 30f, far));
                float n = Mathf.PerlinNoise(x * 0.035f + 31.7f, z * 0.035f + 12.3f) * 0.75f + Mathf.PerlinNoise(x * 0.11f + 5.1f, z * 0.11f + 7.9f) * 0.25f;
                h += lift * (n * 3.2f - 0.4f);
            }
            return h;
        }

        private static float FarFromWalkable(float x, float z, float moatD)
        {
            float a = RectDistance(x, z, -40f, 40f, -104f, -60f);
            float b = RectDistance(x, z, -22f, 22f, -176f, -100f);
            float ring = InsideMoat(x, z) ? 0f : Mathf.Max(0f, moatD - MoatHalfWidth);
            return Mathf.Min(a, Mathf.Min(b, ring));
        }

        private static float RectDistance(float x, float z, float x0, float x1, float z0, float z1)
        {
            float dx = Mathf.Max(0f, Mathf.Max(x0 - x, x - x1));
            float dz = Mathf.Max(0f, Mathf.Max(z0 - z, z - z1));
            return Mathf.Sqrt(dx * dx + dz * dz);
        }

        private static float MoatDistance(float x, float z)
        {
            var p = new Vector2(x, z);
            float best = float.MaxValue;
            for (int i = 0; i < moatLine.Count; i++)
            {
                Vector2 a = moatLine[i], b = moatLine[(i + 1) % moatLine.Count];
                best = Mathf.Min(best, SegmentDistance(p, a, b));
            }
            return best;
        }

        private static bool InsideMoat(float x, float z)
        {
            bool inside = false;
            for (int i = 0, j = moatLine.Count - 1; i < moatLine.Count; j = i++)
            {
                Vector2 a = moatLine[i], b = moatLine[j];
                if ((a.y > z) != (b.y > z) && x < (b.x - a.x) * (z - a.y) / (b.y - a.y) + a.x) inside = !inside;
            }
            return inside;
        }

        private static float SegmentDistance(Vector2 p, Vector2 a, Vector2 b)
        {
            Vector2 ab = b - a;
            float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / Mathf.Max(1e-6f, ab.sqrMagnitude));
            return (p - (a + ab * t)).magnitude;
        }

        #endregion

        #region Ground

        private static void BuildGround()
        {
            Transform g = Group("Ground", root);
            const float step = 1.6f, x0 = -104f, x1 = 104f, z0 = -214.4f, z1 = 104f;
            int nx = Mathf.RoundToInt((x1 - x0) / step) + 1, nz = Mathf.RoundToInt((z1 - z0) / step) + 1;
            var verts = new Vector3[nx * nz];
            var uvs = new Vector2[nx * nz];
            for (int j = 0; j < nz; j++)
            {
                for (int i = 0; i < nx; i++)
                {
                    float x = x0 + i * step, z = z0 + j * step;
                    float y = Height(x, z);
                    verts[j * nx + i] = new Vector3(x, y, z);
                    uvs[j * nx + i] = new Vector2(x * 0.1f, z * 0.1f);
                }
            }
            var subGrass = new List<int>();
            var subDead = new List<int>();
            var subMud = new List<int>();
            var collide = new List<int>();
            for (int j = 0; j < nz - 1; j++)
            {
                for (int i = 0; i < nx - 1; i++)
                {
                    int a = j * nx + i, b = a + 1, c = a + nx, d = c + 1;
                    foreach (int[] t in new[] { new[] { a, c, b }, new[] { b, c, d } })
                    {
                        Vector3 p = (verts[t[0]] + verts[t[1]] + verts[t[2]]) / 3f;
                        float minY = Mathf.Min(verts[t[0]].y, Mathf.Min(verts[t[1]].y, verts[t[2]].y));
                        // Inside the walls the courtyard paving covers the ground
                        if (InsideCastle(p.x, p.z)) continue;
                        List<int> sub = minY < G0 - 0.12f ? subMud : Graveyard.Contains(new Vector2(p.x, p.z)) ? subDead : subGrass;
                        sub.AddRange(t);
                        if (minY > G0 - 0.08f) collide.AddRange(t);
                    }
                }
            }
            var mesh = new Mesh { name = "GY_Approach_Ground", indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
            mesh.vertices = verts;
            mesh.uv = uvs;
            mesh.subMeshCount = 3;
            mesh.SetTriangles(subGrass, 0);
            mesh.SetTriangles(subDead, 1);
            mesh.SetTriangles(subMud, 2);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            mesh.RecalculateTangents();
            meshes.Add(mesh);
            var go = new GameObject("Approach_Ground");
            go.transform.SetParent(g, false);
            go.isStatic = true;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterials = new[] { grass, deadGrass, mud };

            // Walkable surface: the flat ground and the hill, never the moat banks
            var colMesh = new Mesh { name = "GY_Approach_Ground_Collision", indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
            colMesh.vertices = verts;
            colMesh.SetTriangles(collide, 0);
            colMesh.RecalculateBounds();
            meshes.Add(colMesh);
            var col = new GameObject("Approach_Ground_Collider");
            col.transform.SetParent(g, false);
            col.isStatic = true;
            col.AddComponent<MeshCollider>().sharedMesh = colMesh;
        }

        private static bool InsideCastle(float x, float z)
        {
            // Inner wall polygon (CourtyardRebuild corners) grown a little; the keep reaches north to z 75
            if (x > -43f && x < 45f && z > -43f && z < 45f) return true;
            return x > -17f && x < 17f && z >= 45f && z < 74f;
        }

        #endregion

        #region Moat and bridge

        private static void BuildMoat()
        {
            Transform m = Group("Moat", root);
            Vector2 centre = new Vector2(1f, 12f);
            int n = moatLine.Count;
            var normals = new Vector2[n];
            for (int i = 0; i < n; i++)
            {
                Vector2 prev = moatLine[(i + n - 1) % n], next = moatLine[(i + 1) % n];
                Vector2 dir = (next - prev).normalized;
                Vector2 nrm = new Vector2(dir.y, -dir.x);
                if (Vector2.Dot(nrm, moatLine[i] - centre) < 0f) nrm = -nrm;
                normals[i] = nrm;
            }

            // Still, murky water with floating scum
            var wb = new MeshBuild(1).Tile(0, new Vector2(10f, 10f));
            const float wHalf = 3.9f;
            for (int i = 0; i < n; i++)
            {
                int k = (i + 1) % n;
                Vector3 a0 = V3(moatLine[i] - normals[i] * wHalf, WaterY), a1 = V3(moatLine[i] + normals[i] * wHalf, WaterY);
                Vector3 b0 = V3(moatLine[k] - normals[k] * wHalf, WaterY), b1 = V3(moatLine[k] + normals[k] * wHalf, WaterY);
                wb.Quad(0, a0, a1, b1, b0, Vector3.up);
            }
            GameObject waterGo = Piece("Moat_Water", m, Vector3.zero, 0f, wb, water);
            waterGo.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

            var sb = new MeshBuild(1).Tile(0, new Vector2(10f, 10f));
            for (int s = 0; s < 26; s++)
            {
                int i = rng.Next(n);
                Vector2 c = moatLine[i] + normals[i] * ((float)rng.NextDouble() * 4f - 2f);
                if (Mathf.Abs(c.x) < BridgeHalf + 2f && c.y < -48f && c.y > -68f) continue;
                float r = 0.5f + (float)rng.NextDouble() * 1.3f;
                sb.Disc(0, V3(c, WaterY + 0.015f), r, 7, (float)rng.NextDouble() * 6f);
            }
            GameObject scumGo = Piece("Moat_Scum", m, Vector3.zero, 0f, sb, scum);
            scumGo.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

            // Low stone kerbs along both banks: the hero cannot step into the water
            foreach (int side in new[] { -1, 1 })
            {
                var kb = new MeshBuild(2);
                Transform cols = Group(side < 0 ? "Kerb_Inner_Colliders" : "Kerb_Outer_Colliders", m);
                float off = MoatHalfWidth + 0.25f;
                for (int i = 0; i < n; i++)
                {
                    int k = (i + 1) % n;
                    Vector2 a = moatLine[i] + normals[i] * side * off, b = moatLine[k] + normals[k] * side * off;
                    Vector2 mid = (a + b) * 0.5f;
                    if (Mathf.Abs(mid.x) < BridgeHalf + 0.2f && mid.y < -48f && mid.y > -68f) continue;
                    Vector2 dir = b - a;
                    float len = dir.magnitude;
                    if (len < 0.01f) continue;
                    dir /= len;
                    Vector3 along = new Vector3(dir.x, 0f, dir.y), across = new Vector3(-dir.y, 0f, dir.x);
                    Vector3 c = V3(mid, G0 + 0.3f);
                    kb.Box(0, c, along, across, new Vector3(len * 0.5f + 0.12f, 0.36f, 0.32f), false);
                    kb.Box(1, c + Vector3.up * 0.38f, along, across, new Vector3(len * 0.5f + 0.14f, 0.05f, 0.38f), false);
                    BoxCol(cols, "Kerb_" + i, c + Vector3.up * 0.25f, along, new Vector3(0.7f, 1.2f, len + 0.2f));
                }
                Piece(side < 0 ? "Moat_Kerb_Inner" : "Moat_Kerb_Outer", m, Vector3.zero, 0f, kb, stone, stoneDark);
            }
        }

        private static void BuildBridge()
        {
            Transform b = Group("Moat_Bridge", root);
            var mb = new MeshBuild(4).Tile(0, new Vector2(2.57f, 1.2f)).Tile(1, new Vector2(2.57f, 1.2f));
            Vector3 x = Vector3.right, z = Vector3.forward;
            float zc = (BridgeNorth + BridgeSouth) * 0.5f, zh = (BridgeNorth - BridgeSouth) * 0.5f;
            // Deck planks across the bridge, with gaps showing the beams
            for (float pz = BridgeSouth + 0.25f; pz < BridgeNorth; pz += 0.62f)
            {
                float jitter = (float)rng.NextDouble() * 0.05f;
                mb.Box(0, new Vector3(0f, DeckTop - 0.06f + jitter * 0.3f, pz), x, z, new Vector3(BridgeHalf + (float)rng.NextDouble() * 0.15f, 0.06f, 0.28f), true);
            }
            // Beams under the deck and piers standing in the water
            foreach (float bx in new[] { -2.3f, 0f, 2.3f })
            {
                mb.Box(1, new Vector3(bx, DeckTop - 0.28f, zc), x, z, new Vector3(0.18f, 0.16f, zh), true);
            }
            foreach (float pz in new[] { -54.5f, -59.5f })
            {
                foreach (float px in new[] { -2.6f, 2.6f })
                {
                    mb.Box(1, new Vector3(px, (WaterY - 0.6f + DeckTop - 0.3f) * 0.5f, pz), x, z, new Vector3(0.22f, (DeckTop - 0.3f - WaterY + 0.6f) * 0.5f, 0.22f), false);
                }
                mb.Box(1, new Vector3(0f, DeckTop - 0.48f, pz), x, z, new Vector3(2.8f, 0.12f, 0.16f), false);
            }
            // Posts and rails on both sides, a little past the banks
            for (int s = -1; s <= 1; s += 2)
            {
                for (float pz = BridgeSouth; pz <= BridgeNorth + 0.01f; pz += 3f)
                {
                    mb.Box(1, new Vector3(s * (BridgeHalf + 0.1f), 0.55f, pz), x, z, new Vector3(0.14f, 0.75f, 0.14f), false);
                    mb.Box(1, new Vector3(s * (BridgeHalf + 0.1f), 1.33f, pz), x, z, new Vector3(0.18f, 0.05f, 0.18f), false);
                }
                mb.Box(0, new Vector3(s * (BridgeHalf + 0.1f), 1.1f, zc), x, z, new Vector3(0.07f, 0.07f, zh), false);
                mb.Box(0, new Vector3(s * (BridgeHalf + 0.1f), 0.62f, zc), x, z, new Vector3(0.06f, 0.06f, zh), false);
            }
            // Stone abutments at the south bank, iron bands on the posts
            mb.Box(2, new Vector3(0f, (G0 + DeckTop - 0.12f) * 0.5f - 0.3f, BridgeSouth + 0.2f), x, z, new Vector3(BridgeHalf + 0.6f, 0.45f, 0.7f), false);
            for (int s = -1; s <= 1; s += 2)
            {
                mb.Box(2, new Vector3(s * (BridgeHalf + 0.7f), 0.45f, BridgeSouth - 0.3f), x, z, new Vector3(0.45f, 0.55f, 0.45f), false);
                mb.Box(3, new Vector3(s * (BridgeHalf + 0.1f), 0.9f, BridgeNorth), x, z, new Vector3(0.16f, 0.04f, 0.16f), false);
            }
            Piece("Bridge", b, new Vector3(0f, 0f, zc), 0f, mb, planks, timber, stoneDark, stoneDark);

            BoxCol(b, "Bridge_Deck_Collider", new Vector3(0f, DeckTop - 0.2f, zc), Vector3.forward, new Vector3(BridgeHalf * 2f + 0.3f, 0.4f, zh * 2f + 1.2f));
            for (int s = -1; s <= 1; s += 2)
            {
                BoxCol(b, "Bridge_Rail_Collider", new Vector3(s * (BridgeHalf + 0.1f), 0.8f, zc), Vector3.forward, new Vector3(0.3f, 1.6f, zh * 2f + 0.4f));
            }
        }

        #endregion

        #region Road

        private static void BuildRoad()
        {
            Transform r = Group("Forest_Road", root);
            var mb = new MeshBuild(1).Tile(0, new Vector2(10f, 10f));
            Ribbon(mb, roadLine, 2.7f, 0.35f, 7);
            // A short side path up the hill to the chapel door
            var side = new List<Vector2>();
            for (float x = -1.5f; x >= -15.5f; x -= 1f) side.Add(new Vector2(x, -80f + Mathf.Sin(x * 0.4f) * 0.5f));
            Ribbon(mb, side, 1.3f, 0.2f, 11);
            Piece("Road_Dirt", r, Vector3.zero, 0f, mb, dirt).GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        /// <summary>A flat strip along a polyline, lying 3 cm over the ground, with a wobbling width.</summary>
        private static void Ribbon(MeshBuild mb, List<Vector2> line, float half, float wobble, int seed)
        {
            for (int i = 0; i < line.Count - 1; i++)
            {
                Vector2 a = line[i], b = line[i + 1];
                if (a.y > BridgeSouth - 0.2f && b.y > BridgeSouth - 0.2f) continue;   // the bridge carries the road over the moat
                Vector2 na = Side(line, i), nb = Side(line, i + 1);
                float ha = half + (Mathf.PerlinNoise(i * 0.37f, seed) - 0.5f) * 2f * wobble;
                float hb = half + (Mathf.PerlinNoise((i + 1) * 0.37f, seed) - 0.5f) * 2f * wobble;
                Vector2 a0 = a - na * ha, a1 = a + na * ha, b0 = b - nb * hb, b1 = b + nb * hb;
                // Subdivide across so the strip follows the ground
                const int across = 4;
                for (int k = 0; k < across; k++)
                {
                    float t0 = (float)k / across, t1 = (float)(k + 1) / across;
                    Vector2 p00 = Vector2.Lerp(a0, a1, t0), p01 = Vector2.Lerp(a0, a1, t1), p10 = Vector2.Lerp(b0, b1, t0), p11 = Vector2.Lerp(b0, b1, t1);
                    mb.Quad(0, G(p00, 0.03f), G(p01, 0.03f), G(p11, 0.03f), G(p10, 0.03f), Vector3.up);
                }
            }
        }

        private static Vector2 Side(List<Vector2> line, int i)
        {
            Vector2 d = line[Mathf.Min(i + 1, line.Count - 1)] - line[Mathf.Max(i - 1, 0)];
            d.Normalize();
            return new Vector2(-d.y, d.x);
        }

        /// <summary>Distance from the road's centre line (x/z).</summary>
        private static float RoadDistance(float x, float z)
        {
            var p = new Vector2(x, z);
            float best = float.MaxValue;
            for (int i = 0; i < roadLine.Count - 1; i++) best = Mathf.Min(best, SegmentDistance(p, roadLine[i], roadLine[i + 1]));
            return best;
        }

        #endregion

        #region Forest

        private static readonly string[] TreePrefabs =
        {
            "Assets/PREFABS/Pine_tree.prefab", "Assets/PREFABS/Pine_tree_2.prefab", "Assets/PREFABS/Pine_tree_2_1.prefab",
            "Assets/PREFABS/Pine_tree_2.prefab", "Assets/PREFABS/Tree_1.prefab", "Assets/PREFABS/Tree_2.prefab",
        };

        private static void BuildForest()
        {
            Transform f = Group("Forest", root);
            Transform trees = Group("Trees", f);
            // Three loose rows of trees on both sides of the road, from the graveyard down past the exit gate
            for (int s = -1; s <= 1; s += 2)
            {
                for (int row = 0; row < 4; row++)
                {
                    float baseX = 20.5f + row * 4.6f;
                    for (float z = -103f - row * 1.7f; z > -212f; z -= 3.4f + (float)rng.NextDouble() * 1.6f)
                    {
                        float x = s * (baseX + (float)rng.NextDouble() * 2.4f) + RoadBend(z);
                        Tree(trees, x, z, 0.85f + (float)rng.NextDouble() * 0.45f + row * 0.06f);
                    }
                }
                // Around the graveyard, outside its fence, thinning toward the castle
                for (int row = 0; row < 3; row++)
                {
                    float baseX = 37.5f + row * 5f;
                    for (float z = -104f; z < -66f + row * 2f; z += 4.2f + (float)rng.NextDouble() * 2.2f)
                    {
                        float x = s * (baseX + (float)rng.NextDouble() * 2.5f);
                        if (rng.NextDouble() < 0.25) DeadTree(trees, new Vector3(x, 0f, z), rng.NextDouble() < 0.5 ? "A" : "B", (float)rng.NextDouble() * 360f, 0.9f + (float)rng.NextDouble() * 0.3f);
                        else Tree(trees, x, z, 0.9f + (float)rng.NextDouble() * 0.4f);
                    }
                }
                // Between the graveyard's corner and the corridor
                for (float x = 22.5f; x < 37f; x += 3.6f + (float)rng.NextDouble())
                {
                    Tree(trees, s * x, -104.5f - (float)rng.NextDouble() * 2.5f, 0.9f + (float)rng.NextDouble() * 0.35f);
                }
            }

            // A looser wood further out on both sides, so the road runs through a forest rather than a lawn
            for (int i = 0; i < 190; i++)
            {
                float x = (float)(rng.NextDouble() * 2 - 1) * 100f;
                float z = -212f + (float)rng.NextDouble() * 175f;
                if (Mathf.Abs(x) < 40f && z > -106f) continue;
                if (Mathf.Abs(x - RoadBend(z)) < 34f && z <= -106f) continue;
                Tree(trees, x, z, 0.95f + (float)rng.NextDouble() * 0.5f);
            }
            for (int i = 0; i < 70; i++)
            {
                float x = (rng.NextDouble() < 0.5 ? -1f : 1f) * (66f + (float)rng.NextDouble() * 34f);
                float z = -45f + (float)rng.NextDouble() * 140f;
                Tree(trees, x, z, 0.95f + (float)rng.NextDouble() * 0.5f);
            }

            // Undergrowth along the road edges and under the trees
            Transform under = Group("Undergrowth", f);
            string[] small = { "Grass_1", "Grass_2", "Grass_3", "Grass_1", "Fern", "Bush_1", "Bush_2", "Mushroom_1", "Mushroom_2", "Mushroom_3", "Flowers_1" };
            for (int i = 0; i < 230; i++)
            {
                float z = -103f - (float)rng.NextDouble() * 75f;
                float x = ((float)rng.NextDouble() * 2f - 1f) * 19f + RoadBend(z);
                if (RoadDistance(x, z) < 3.6f) continue;
                if (new Vector2(x - ShrineSpot.x, z - ShrineSpot.z).magnitude < 3f) continue;
                if (Mathf.Abs(z - ExitGate.z) < 3f && Mathf.Abs(x) < 7f) continue;
                string p = small[rng.Next(small.Length)];
                PlaceProp(under, "Assets/PREFABS/" + p + ".prefab", new Vector3(x, Height(x, z), z), (float)rng.NextDouble() * 360f, 0.8f + (float)rng.NextDouble() * 0.6f);
            }
            // Rocks, stumps and logs at the edges (they keep their colliders)
            string[] big = { "Rock_1", "Rock_2", "Rock_3", "Rock_4", "Stump", "Log" };
            for (int i = 0; i < 26; i++)
            {
                float z = -104f - (float)rng.NextDouble() * 70f;
                int s = rng.NextDouble() < 0.5 ? -1 : 1;
                float x = s * (11f + (float)rng.NextDouble() * 8f) + RoadBend(z);
                string p = big[rng.Next(big.Length)];
                float scale = p.StartsWith("Rock") ? 0.35f + (float)rng.NextDouble() * 0.35f : 0.8f + (float)rng.NextDouble() * 0.3f;
                PlaceProp(under, "Assets/PREFABS/" + p + ".prefab", new Vector3(x, Height(x, z), z), (float)rng.NextDouble() * 360f, scale);
            }
        }

        private static float RoadBend(float z)
        {
            // The road's x near z (for keeping the corridor centred on it)
            float bestD = float.MaxValue, x = 0f;
            foreach (Vector2 p in roadLine)
            {
                float d = Mathf.Abs(p.y - z);
                if (d < bestD) { bestD = d; x = p.x; }
            }
            return x * 0.5f;
        }

        private static void Tree(Transform parent, float x, float z, float scale)
        {
            if (MoatDistance(x, z) < MoatHalfWidth + 2.5f || InsideMoat(x, z)) return;
            string p = TreePrefabs[rng.Next(TreePrefabs.Length)];
            PlaceProp(parent, p, new Vector3(x, Height(x, z) - 0.3f, z), (float)rng.NextDouble() * 360f, scale);
        }

        #endregion

        #region Graveyard

        private static void BuildGraveyard()
        {
            Transform gy = Group("Graveyard", root);

            // Iron fence on a stone plinth all round, open at the arch (south) and toward the bridge (north)
            Transform fence = Group("Fence", gy);
            float xa = Graveyard.xMin, xb = Graveyard.xMax, za = Graveyard.yMin, zb = Graveyard.yMax;
            FenceRun(fence, new Vector2(xa, zb), new Vector2(-3.6f, zb), true);
            FenceRun(fence, new Vector2(3.6f, zb), new Vector2(xb, zb), true);
            FenceRun(fence, new Vector2(xb, zb), new Vector2(xb, za), false);
            FenceRun(fence, new Vector2(xb, za), new Vector2(3.5f, za), true);
            FenceRun(fence, new Vector2(-3.5f, za), new Vector2(xa, za), true);
            FenceRun(fence, new Vector2(xa, za), new Vector2(xa, zb), false);

            // Entrance arch on the forest side
            GameObject arch = PlaceModel("GY_Arch", gy, new Vector3(0f, G0, za), 0f, 1f);
            for (int s = -1; s <= 1; s += 2) BoxCol(arch.transform, "Arch_Pillar_Collider", new Vector3(s * 2.8f, 2f, za), Vector3.forward, new Vector3(1.15f, 4f, 1.25f));

            // The chapel on its hill, door toward the path
            GameObject chapel = PlaceModel("GY_Chapel", gy, new Vector3(ChapelHill.x, G0 + ChapelHill.y, ChapelHill.z), -90f, 1f);
            BoxCol(chapel.transform, "Chapel_Collider", new Vector3(ChapelHill.x - 0.1f, G0 + ChapelHill.y + 2.6f, ChapelHill.z), Vector3.right, new Vector3(6.8f, 5.2f, 10.6f));
            Light(gy, "Chapel_Window_Glow", new Vector3(ChapelHill.x, G0 + ChapelHill.y + 2.4f, ChapelHill.z), new Color(0.45f, 1f, 0.5f), 1.2f, 9f);

            // Headstones in loose rows facing south, mounds in front of some
            Transform graves = Group("Graves", gy);
            string[] kinds = { "GY_Tomb_Round", "GY_Tomb_Round", "GY_Tomb_Pointed", "GY_Tomb_Pointed", "GY_Tomb_Cross", "GY_WoodCross", "GY_WoodCross", "GY_Tomb_Obelisk" };
            float[] rows = { -96.5f, -90.5f, -84.5f, -78.5f, -72.5f, -68.5f };
            foreach (float rz in rows)
            {
                for (int s = -1; s <= 1; s += 2)
                {
                    for (float ax = 6.8f; ax < 28f; ax += 3.3f)
                    {
                        float gx = s * (ax + (float)rng.NextDouble() * 0.6f - 0.3f);
                        float gz = rz + (float)rng.NextDouble() * 0.8f - 0.4f;
                        if (rng.NextDouble() < 0.14) continue;
                        if (new Vector2(gx - ChapelHill.x, gz - ChapelHill.z).magnitude < HillFoot + 1.2f) continue;
                        if (Mathf.Abs(gz + 80f) < 2.2f && gx < 0f) continue;                     // side path to the chapel
                        bool inFight = FightArea.Contains(new Vector2(gx, gz));
                        string kind = kinds[rng.Next(inFight ? kinds.Length - 1 : kinds.Length)];
                        Grave(graves, kind, gx, gz);
                    }
                }
            }

            // An open grave by the path: mound, open coffin with its lid leaning on a headstone, and a closed one
            Transform dug = Group("Open_Grave", gy);
            PlaceModel("GY_Grave_Mound", dug, G(new Vector2(9.6f, -75.6f), 0f), 90f, 1.2f);
            GameObject coffin = PlaceModel("GY_Coffin_Open", dug, G(new Vector2(6.6f, -75.2f), 0f), 82f, 1f);
            BoxCol(dug, "Coffin_Collider", G(new Vector2(6.6f, -75.2f), 0.3f), Quaternion.Euler(0f, 82f, 0f) * Vector3.forward, new Vector3(0.95f, 0.6f, 2.05f));
            GameObject lid = PlaceModel("GY_Coffin_Lid", dug, G(new Vector2(6.4f, -73.6f), 0.55f), 76f, 1f);
            lid.transform.rotation = Quaternion.AngleAxis(-62f, Quaternion.Euler(0f, 76f, 0f) * Vector3.forward) * lid.transform.rotation;
            PlaceModel("GY_Coffin_Closed", dug, G(new Vector2(-8.4f, -95.5f), 0f), 8f, 1f);
            BoxCol(dug, "Coffin_Closed_Collider", G(new Vector2(-8.4f, -95.5f), 0.32f), Quaternion.Euler(0f, 8f, 0f) * Vector3.forward, new Vector3(0.95f, 0.65f, 2.05f));
            PlaceModel("GY_Grave_Mound", dug, G(new Vector2(-24.5f, -93.5f), 0f), 5f, 1.1f);

            // Bare twisted trees in the corners and by the chapel
            Transform dead = Group("Dead_Trees", gy);
            DeadTree(dead, new Vector3(-26.5f, 0f, -96.8f), "A", 30f, 1.05f);
            DeadTree(dead, new Vector3(26.2f, 0f, -69.4f), "B", 200f, 1.1f);
            DeadTree(dead, new Vector3(-27.2f, 0f, -69.2f), "B", 110f, 0.95f);
            DeadTree(dead, new Vector3(27.0f, 0f, -97.2f), "A", 290f, 1.0f);
            DeadTree(dead, new Vector3(-13.5f, 0f, -73.2f), "A", 160f, 0.85f);
            DeadTree(dead, new Vector3(13.8f, 0f, -103.5f), "B", 60f, 1.1f);
            DeadTree(dead, new Vector3(-12.2f, 0f, -103.8f), "A", 250f, 1.05f);

            // Lantern posts with green flames along the path, green glow and ground mist over the graves
            Transform glow = Group("Green_Glow", gy);
            foreach (Vector3 l in new[] { new Vector3(3.7f, 0f, -69.5f), new Vector3(-3.7f, 0f, -82f), new Vector3(3.7f, 0f, -94.5f), new Vector3(-3.9f, 0f, -101.6f) })
            {
                float yaw = l.x > 0f ? -90f : 90f;
                GameObject post = PlaceModel("GY_LanternPost", glow, G(new Vector2(l.x, l.z), 0f), yaw, 1f);
                Vector3 lampAt = G(new Vector2(l.x, l.z), 1.7f) + Quaternion.Euler(0f, yaw, 0f) * new Vector3(0f, 0f, -0.79f);
                Light(glow, "Lantern_Light", lampAt, new Color(0.45f, 1f, 0.45f), 1.6f, 9f);
                BoxCol(post.transform, "Post_Collider", G(new Vector2(l.x, l.z), 1.2f), Vector3.forward, new Vector3(0.3f, 2.4f, 0.3f));
            }
            Light(glow, "Graveyard_Glow_W", new Vector3(-13f, 4.5f, -88f), new Color(0.40f, 0.95f, 0.45f), 1.1f, 22f);
            Light(glow, "Graveyard_Glow_E", new Vector3(14f, 4.5f, -80f), new Color(0.40f, 0.95f, 0.45f), 1.1f, 22f);
            Mist(glow, "Graveyard_Mist", new Vector3(0f, 0.35f, -83f), new Vector3(58f, 0.5f, 32f), 9f, 110, new Color(0.45f, 0.95f, 0.5f, 0.11f));
            Mist(glow, "Chapel_Mist", new Vector3(ChapelHill.x, G0 + ChapelHill.y + 0.3f, ChapelHill.z), new Vector3(16f, 0.4f, 14f), 6f, 30, new Color(0.5f, 1f, 0.55f, 0.1f));
        }

        private static void Grave(Transform parent, string kind, float x, float z)
        {
            float yaw = (float)rng.NextDouble() * 16f - 8f;
            float scale = 0.95f + (float)rng.NextDouble() * 0.2f;
            Vector3 at = G(new Vector2(x, z), 0f);
            GameObject g = PlaceModel(kind, parent, at, yaw, scale);
            // A few lean over as the ground settled
            if (rng.NextDouble() < 0.45)
            {
                Vector3 axis = Quaternion.Euler(0f, yaw + (rng.NextDouble() < 0.5 ? 0f : 90f), 0f) * Vector3.right;
                g.transform.RotateAround(at, axis, (float)rng.NextDouble() * 14f - 7f);
            }
            Vector3 size;
            switch (kind)
            {
                case "GY_Tomb_Cross": size = new Vector3(0.95f, 1.5f, 0.7f); break;
                case "GY_Tomb_Obelisk": size = new Vector3(1.1f, 2.3f, 1.1f); break;
                case "GY_WoodCross": size = new Vector3(0.5f, 1.3f, 0.3f); break;
                case "GY_Tomb_Pointed": size = new Vector3(1.0f, 1.35f, 0.5f); break;
                default: size = new Vector3(1.05f, 1.1f, 0.45f); break;
            }
            BoxCol(g.transform, "Grave_Collider", at + Vector3.up * size.y * 0.5f, Quaternion.Euler(0f, yaw, 0f) * Vector3.forward, size * scale);
            if (kind != "GY_Tomb_Obelisk" && rng.NextDouble() < 0.4)
            {
                PlaceModel("GY_Grave_Mound", parent, G(new Vector2(x, z - 1.45f), 0f), yaw, 0.9f);
            }
        }

        private static void FenceRun(Transform parent, Vector2 a, Vector2 b, bool endPost)
        {
            Vector2 d = b - a;
            float len = d.magnitude;
            int n = Mathf.Max(1, Mathf.RoundToInt(len / 3f));
            float seg = len / n;
            Vector2 dir = d / len;
            float yaw = Mathf.Atan2(-dir.y, dir.x) * Mathf.Rad2Deg;   // model +x along the run
            for (int i = 0; i < n; i++)
            {
                Vector2 p = a + dir * (seg * i);
                Vector2 mid = p + dir * (seg * 0.5f);
                GameObject piece = PlaceModel("GY_Fence", parent, new Vector3(p.x, Height(mid.x, mid.y), p.y), yaw, 1f);
                piece.transform.localScale = new Vector3(piece.transform.localScale.x * seg / 3f, piece.transform.localScale.y, piece.transform.localScale.z);
            }
            if (endPost) PlaceModel("GY_FencePost", parent, new Vector3(b.x, Height(b.x, b.y), b.y), yaw, 1f);
            BoxCol(parent, "Fence_Collider", new Vector3((a.x + b.x) * 0.5f, Height((a.x + b.x) * 0.5f, (a.y + b.y) * 0.5f) + 1f, (a.y + b.y) * 0.5f),
                new Vector3(dir.x, 0f, dir.y), new Vector3(0.6f, 2f, len + 0.5f));
        }

        private static void DeadTree(Transform parent, Vector3 at, string kind, float yaw, float scale)
        {
            Vector3 p = G(new Vector2(at.x, at.z), -0.05f);
            GameObject t = PlaceModel("GY_DeadTree_" + kind, parent, p, yaw, scale);
            var cap = new GameObject("Trunk_Collider");
            cap.transform.SetParent(t.transform, true);
            cap.transform.position = p + Vector3.up * 2f;
            cap.transform.rotation = Quaternion.identity;
            var c = cap.AddComponent<CapsuleCollider>();
            c.radius = 0.45f * scale;
            c.height = 4f;
        }

        #endregion

        #region Encounter, shrine, exit gate, borders

        private static void BuildEncounter()
        {
            Transform enc = Group("Graveyard_Encounter", root);
            Vector3 centre = new Vector3(FightArea.center.x, G0, FightArea.center.y);

            var gridPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/PREFABS/CombatGrid.prefab");
            var grid = (GameObject)PrefabUtility.InstantiatePrefab(gridPrefab, enc);
            grid.name = "CombatGrid_Graveyard";
            grid.transform.position = centre + Vector3.up * 0.05f;

            var zombie = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/PREFABS/Enemies/Enemy_Zombie.prefab");
            var skeleton = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/PREFABS/Enemies/Enemy_SkeletonGuard.prefab");
            var enemies = new List<GameObject>
            {
                Enemy(enc, zombie, "Graveyard_Zombie_A", new Vector3(-3.1f, 0f, -82.6f), 165f),
                Enemy(enc, zombie, "Graveyard_Zombie_B", new Vector3(3.3f, 0f, -85.2f), 200f),
                Enemy(enc, skeleton, "Graveyard_Skeleton", new Vector3(0.4f, 0f, -79.4f), 180f),
            };

            var trig = new GameObject("Graveyard_Trigger");
            trig.transform.SetParent(enc, false);
            trig.transform.position = centre + Vector3.up * 2.5f;
            var box = trig.AddComponent<BoxCollider>();
            box.isTrigger = true;
            box.size = new Vector3(FightArea.width, 6f, FightArea.height);
            var room = trig.AddComponent<DungeonRoomController>();
            room.roomLocation = "Courtyard";
            room.roomKey = EncounterRoomKey;
            room.roomEnemies = enemies;
            room.exitBarriers = new List<GameObject>();
            room.showEnemiesBeforeFight = true;
            room.maxEnemiesInFight = 3;
            room.generateGridOnCombat = true;
            room.gridWidth = 12;
            room.gridHeight = 12;
            room.gridTileSize = 1.6f;
            room.fitGridAroundPlayer = true;
            room.gridCenterOffset = Vector3.zero;
            EditorUtility.SetDirty(room);
        }

        private static GameObject Enemy(Transform parent, GameObject prefab, string name, Vector3 at, float yaw)
        {
            var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
            go.name = name;
            go.transform.SetPositionAndRotation(new Vector3(at.x, Height(at.x, at.z) + 1.5f, at.z), Quaternion.Euler(0f, yaw, 0f));
            go.SetActive(false);
            return go;
        }

        /// <summary>The Castle Hall's save altar (same prefab, crystal, glow and SavePoint settings) beside the road.</summary>
        private static void BuildShrine(Scene zone3)
        {
            Scene hall = EditorSceneManager.OpenScene("Assets/Scenes/Zone_5_CastleHall.unity", OpenSceneMode.Additive);
            GameObject source = null;
            foreach (GameObject go in hall.GetRootGameObjects())
            {
                if (go.GetComponent<SavePoint>() != null) { source = go; break; }
            }
            if (source == null)
            {
                Debug.LogError("[CourtyardGraveyardBuild] No save shrine in the Castle Hall.");
                EditorSceneManager.CloseScene(hall, true);
                return;
            }
            var altar = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(source));
            var shrine = (GameObject)PrefabUtility.InstantiatePrefab(altar, root);
            shrine.name = "Rune_Save_Shrine";
            var save = shrine.AddComponent<SavePoint>();
            EditorUtility.CopySerialized(source.GetComponent<SavePoint>(), save);
            var srcBox = source.GetComponent<BoxCollider>();
            if (srcBox != null)
            {
                BoxCollider dst = shrine.GetComponent<BoxCollider>();
                if (dst == null) dst = shrine.AddComponent<BoxCollider>();
                EditorUtility.CopySerialized(srcBox, dst);
            }
            foreach (Transform child in source.transform)
            {
                if (PrefabUtility.IsPartOfPrefabInstance(child.gameObject) && !PrefabUtility.IsAddedGameObjectOverride(child.gameObject)) continue;
                var copy = Object.Instantiate(child.gameObject, shrine.transform, false);
                copy.name = child.name;
            }
            shrine.transform.SetPositionAndRotation(new Vector3(ShrineSpot.x, Height(ShrineSpot.x, ShrineSpot.z), ShrineSpot.z), Quaternion.Euler(0f, -90f, 0f));
            EditorSceneManager.CloseScene(hall, true);
            SceneManager.SetActiveScene(zone3);
        }

        private static void BuildExitGate()
        {
            // Gate group like the Forest Path's own gates: two pillars, braziers, a beam with the sign, the walk-in trigger
            var gate = new GameObject(ExitGateName).transform;
            gate.SetParent(root, false);
            gate.SetPositionAndRotation(new Vector3(ExitGate.x, Height(ExitGate.x, ExitGate.z), ExitGate.z), Quaternion.Euler(0f, 180f, 0f));
            var pillar = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/PREFABS/Pillar.prefab");
            const float px = 5.4f;
            float pillarTop = 6.5f;
            for (int s = -1; s <= 1; s += 2)
            {
                var p = (GameObject)PrefabUtility.InstantiatePrefab(pillar, gate);
                p.name = s < 0 ? "Gate_Pillar_R" : "Gate_Pillar_L";
                p.transform.localRotation = Quaternion.identity;
                p.transform.localScale = pillar.transform.localScale * 1.3f;
                p.transform.position = Vector3.zero;
                Bounds pb = default;
                bool any = false;
                foreach (Renderer r in p.GetComponentsInChildren<Renderer>())
                {
                    if (!any) { pb = r.bounds; any = true; }
                    else pb.Encapsulate(r.bounds);
                }
                Vector3 want = gate.TransformPoint(new Vector3(s * px, 0f, 0f));
                p.transform.position = any ? new Vector3(want.x - pb.center.x, want.y - pb.min.y, want.z - pb.center.z) : want;
                if (any) pillarTop = pb.size.y;
                BoxCol(gate, s < 0 ? "Blocker_R" : "Blocker_L", gate.TransformPoint(new Vector3(s * (px + 1.6f), 3f, 0f)), gate.forward, new Vector3(3.2f, 6f, 2f));
            }
            float beamY = pillarTop + 0.2f;
            for (int s = -1; s <= 1; s += 2)
            {
                var top = new GameObject(s < 0 ? "PillarTop_R" : "PillarTop_L").transform;
                top.SetParent(gate, false);
                top.localPosition = new Vector3(s * px, beamY + 0.2f, 0f);
            }
            var mb = new MeshBuild(1).Tile(0, new Vector2(2.57f, 1.2f));
            mb.Box(0, gate.TransformPoint(new Vector3(0f, beamY, 0f)), Vector3.right, Vector3.forward, new Vector3(px + 0.7f, 0.2f, 0.24f), true);
            Piece("Sign_Beam", gate, gate.position, 0f, mb, timber);
            var anchor = new GameObject(ZoneExitSign.SignAnchorName).transform;
            anchor.SetParent(gate, false);
            anchor.localPosition = new Vector3(0f, beamY - 1.65f, 0f);

            // The Forest exit trigger moves here from the old castle door group
            Transform trigger = FindPath("Door_Courtyard_Forest/Door_Courtyard_Forest_Trigger");
            if (trigger == null) trigger = FindPath(RootName + "/" + ExitGateName + "/Door_Courtyard_Forest_Trigger");
            if (trigger == null)
            {
                foreach (DoorTeleporter d in Object.FindObjectsByType<DoorTeleporter>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                {
                    if (d.TargetSceneName == "Zone_2_ForestPath") trigger = d.transform;
                }
            }
            if (trigger == null) { Debug.LogError("[CourtyardGraveyardBuild] No Forest exit trigger found."); return; }
            trigger.SetParent(gate, false);
            trigger.localPosition = new Vector3(0f, 1.5f, 0f);
            trigger.localRotation = Quaternion.identity;
            var box = trigger.GetComponent<BoxCollider>();
            box.center = Vector3.zero;
            box.size = new Vector3(px * 2f - 1.6f, 4f, 3f);
            EditorUtility.SetDirty(box);
        }

        private static void BuildBorders()
        {
            // Invisible walls round the walkable approach, hidden in the tree lines
            Transform b = Group("Borders", root);
            Vector2[] outline =
            {
                new Vector2(-37f, -62.4f), new Vector2(-37f, -101.5f), new Vector2(-19.5f, -104.5f), new Vector2(-19.5f, -168.5f),
                new Vector2(19.5f, -168.5f), new Vector2(19.5f, -104.5f), new Vector2(37f, -101.5f), new Vector2(37f, -62.4f),
            };
            for (int i = 0; i < outline.Length - 1; i++)
            {
                Vector2 a = outline[i], c = outline[i + 1];
                Vector2 d = c - a;
                BoxCol(b, "Border_" + i, new Vector3((a.x + c.x) * 0.5f, 2.5f, (a.y + c.y) * 0.5f), new Vector3(d.x, 0f, d.y).normalized, new Vector3(1f, 6f, d.magnitude + 1f));
            }
        }

        #endregion

        #region Existing objects

        private static void EditExistingObjects()
        {
            // The new ground and the bridge replace CourtyardRebuild's flat meadow and plank ramp
            SetActive(CourtyardRebuild.RootName + "/Ground/Outer_Meadow", false);
            SetActive(CourtyardRebuild.RootName + "/Ground/Gate_Ramp", false);

            // The gate stands open: leaves swung in, the dark passage gone, no auto swing
            Transform door = FindPath("Door_Courtyard_Forest/Door_Model");
            if (door != null)
            {
                var swing = door.GetComponent<SwingDoor>();
                if (swing != null)
                {
                    var so = new SerializedObject(swing);
                    so.FindProperty("autoOpen").boolValue = false;
                    so.FindProperty("playSound").boolValue = false;
                    so.ApplyModifiedPropertiesWithoutUndo();
                    Transform passage = so.FindProperty("passage").objectReferenceValue as Transform;
                    if (passage != null) passage.gameObject.SetActive(false);
                    // Leaves turn 95 degrees about their hinges, the way that swings them into the courtyard (+z)
                    foreach (Transform leaf in swing.Leaves)
                    {
                        if (leaf == null) continue;
                        var mf = leaf.GetComponent<MeshFilter>();
                        Quaternion closed = leaf.parent.rotation;   // shut, the leaves share the model's turn
                        Quaternion best = closed;
                        float bestZ = float.MinValue;
                        foreach (float sign in new[] { -1f, 1f })
                        {
                            leaf.rotation = Quaternion.AngleAxis(sign * 95f, Vector3.up) * closed;
                            float cz = mf != null ? leaf.TransformPoint(mf.sharedMesh.bounds.center).z : leaf.position.z;
                            if (cz > bestZ) { bestZ = cz; best = leaf.rotation; }
                        }
                        leaf.rotation = best;
                    }
                }
            }

            // Arrival at the south end of the road, camera behind the hero looking up the road toward the castle
            Quaternion north = Quaternion.identity;
            Transform spawn = FindPath("Spawn_From_Forest");
            if (spawn != null) spawn.SetPositionAndRotation(new Vector3(SpawnPoint.x, Height(SpawnPoint.x, SpawnPoint.z) + 0.5f, SpawnPoint.z), north);
            Transform hero = FindPath("PlayerHero");
            if (hero != null) hero.SetPositionAndRotation(new Vector3(SpawnPoint.x, Height(SpawnPoint.x, SpawnPoint.z) + 0.5f, SpawnPoint.z), north);
            Transform cam = FindPath("Main Camera");
            if (cam != null) cam.position = new Vector3(SpawnPoint.x - 6f, 12.5f, SpawnPoint.z - 12f);
        }

        private static void SetActive(string path, bool active)
        {
            Transform t = FindPath(path);
            if (t != null) t.gameObject.SetActive(active);
            else Debug.LogWarning("[CourtyardGraveyardBuild] Not found: " + path);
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

        private static Vector3 V3(Vector2 p, float y) => new Vector3(p.x, y, p.y);

        /// <summary>A point on the ground plus a height.</summary>
        private static Vector3 G(Vector2 p, float up) => new Vector3(p.x, Height(p.x, p.y) + up, p.y);

        private static Transform Group(string name, Transform parent)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            return go.transform;
        }

        private static void BoxCol(Transform parent, string name, Vector3 centre, Vector3 forward, Vector3 size)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, true);
            go.transform.position = centre;
            forward.y = 0f;
            go.transform.rotation = forward.sqrMagnitude > 1e-6f ? Quaternion.LookRotation(forward.normalized, Vector3.up) : Quaternion.identity;
            go.transform.localScale = new Vector3(1f / Mathf.Max(1e-4f, parent.lossyScale.x), 1f / Mathf.Max(1e-4f, parent.lossyScale.y), 1f / Mathf.Max(1e-4f, parent.lossyScale.z));
            go.isStatic = true;
            go.AddComponent<BoxCollider>().size = size;
        }

        private static void Light(Transform parent, string name, Vector3 at, Color c, float intensity, float range)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = at;
            var l = go.AddComponent<Light>();
            l.type = LightType.Point;
            l.color = c;
            l.intensity = intensity;
            l.range = range;
            l.shadows = LightShadows.None;
        }

        private static void Mist(Transform parent, string name, Vector3 at, Vector3 box, float size, int max, Color tint)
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
            main.startColor = tint;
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
            var gr = new Gradient();
            gr.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.3f), new GradientAlphaKey(1f, 0.7f), new GradientAlphaKey(0f, 1f) });
            col.color = new ParticleSystem.MinMaxGradient(gr);
            var rot = ps.rotationOverLifetime;
            rot.enabled = true;
            rot.z = new ParticleSystem.MinMaxCurve(-0.08f, 0.08f);
            var vel = ps.velocityOverLifetime;
            vel.enabled = true;
            vel.space = ParticleSystemSimulationSpace.World;
            vel.x = new ParticleSystem.MinMaxCurve(-0.15f, 0.15f);
            vel.y = new ParticleSystem.MinMaxCurve(0f, 0f);
            vel.z = new ParticleSystem.MinMaxCurve(-0.15f, 0.15f);
            var r = go.GetComponent<ParticleSystemRenderer>();
            r.renderMode = ParticleSystemRenderMode.HorizontalBillboard;
            r.sharedMaterial = mist;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            r.maxParticleSize = 4f;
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

        /// <summary>Places one of the Blender models by its origin (their front looks along +Z in the FBX).</summary>
        private static GameObject PlaceModel(string model, Transform parent, Vector3 pos, float yaw, float scale)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(ModelDir + "/" + model + ".fbx");
            if (prefab == null) { Debug.LogWarning("[CourtyardGraveyardBuild] Missing model " + model); return new GameObject(model + "_Missing"); }
            var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
            go.name = model;
            go.transform.position = pos;
            go.transform.rotation = Quaternion.Euler(0f, yaw + 180f, 0f) * prefab.transform.rotation;
            go.transform.localScale = prefab.transform.localScale * scale;
            foreach (Transform t in go.GetComponentsInChildren<Transform>(true)) t.gameObject.isStatic = true;
            return go;
        }

        /// <summary>Places a pack prefab so its renderers' footprint centre sits on <paramref name="at"/> (xz) and its base on at.y.</summary>
        private static GameObject PlaceProp(Transform parent, string path, Vector3 at, float yaw, float scale)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (prefab == null) { Debug.LogWarning("[CourtyardGraveyardBuild] Missing prefab " + path); return null; }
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

        private static List<Vector2> Chaikin(Vector2[] pts, int iterations, bool closed)
        {
            var list = new List<Vector2>(pts);
            for (int it = 0; it < iterations; it++)
            {
                var next = new List<Vector2>();
                int n = list.Count;
                for (int i = 0; i < n; i++)
                {
                    Vector2 a = list[i], b = list[(i + 1) % n];
                    next.Add(Vector2.Lerp(a, b, 0.25f));
                    next.Add(Vector2.Lerp(a, b, 0.75f));
                }
                list = next;
            }
            return list;
        }

        private static List<Vector2> CatmullRom(Vector2[] pts, float spacing)
        {
            var outPts = new List<Vector2>();
            for (int i = 0; i < pts.Length - 1; i++)
            {
                Vector2 p0 = pts[Mathf.Max(i - 1, 0)], p1 = pts[i], p2 = pts[i + 1], p3 = pts[Mathf.Min(i + 2, pts.Length - 1)];
                int steps = Mathf.Max(1, Mathf.CeilToInt((p2 - p1).magnitude / spacing));
                for (int s = 0; s < steps; s++)
                {
                    float t = (float)s / steps, t2 = t * t, t3 = t2 * t;
                    outPts.Add(0.5f * (2f * p1 + (-p0 + p2) * t + (2f * p0 - 5f * p1 + 4f * p2 - p3) * t2 + (-p0 + 3f * p1 - 3f * p2 + p3) * t3));
                }
            }
            outPts.Add(pts[pts.Length - 1]);
            return outPts;
        }

        #endregion

        #region Materials and models

        private static void BuildMaterials()
        {
            grass = AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/Village/M_Village_Grass.mat");
            dirt = AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/Village/M_Village_Dirt.mat");
            deadGrass = Variant(grass, "M_GY_DeadGrass", new Color(0.62f, 0.62f, 0.50f));
            mud = Variant(dirt, "M_GY_Mud", new Color(0.42f, 0.38f, 0.30f));
            stone = AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/Courtyard/M_CY_WallStone.mat");
            stoneDark = Variant(stone, "M_GY_StoneDark", new Color(0.52f, 0.52f, 0.52f));
            planks = AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/Courtyard/M_CY_Planks.mat");
            timber = AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/Courtyard/M_CY_Timber.mat");
            water = Lit("M_GY_MoatWater", null, new Color(0.17f, 0.20f, 0.10f), 0.72f);
            scum = Lit("M_GY_MoatScum", null, new Color(0.30f, 0.36f, 0.15f), 0.1f);
            glowGreen = Lit("M_GY_Glow", null, new Color(0.45f, 1f, 0.45f), 0.3f, new Color(0.55f, 1.6f, 0.55f));

            // Ground mist: the Library's soft mist texture on an additive particle material, tinted per system
            string mistTex = TexDir + "/GY_Mist.png";
            if (!File.Exists(mistTex) && File.Exists("Assets/Textures/Library/LB_Mist.png"))
            {
                File.Copy("Assets/Textures/Library/LB_Mist.png", mistTex);
                AssetDatabase.ImportAsset(mistTex);
            }
            string mistPath = MatDir + "/M_GY_Mist.mat";
            if (AssetDatabase.LoadAssetAtPath<Material>(mistPath) == null) AssetDatabase.CopyAsset("Assets/Resources/Combat/M_GridTile_Overlay.mat", mistPath);
            mist = AssetDatabase.LoadAssetAtPath<Material>(mistPath);
            var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(mistTex);
            mist.SetTexture("_BaseMap", tex);
            mist.mainTexture = tex;
            mist.SetColor("_BaseColor", Color.white);
            EditorUtility.SetDirty(mist);
            AssetDatabase.SaveAssets();
        }

        private static Material Variant(Material source, string name, Color tint)
        {
            string path = MatDir + "/" + name + ".mat";
            Material m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null)
            {
                m = new Material(source);
                AssetDatabase.CreateAsset(m, path);
            }
            else
            {
                m.CopyPropertiesFromMaterial(source);
            }
            Color baseCol = source.HasProperty("_BaseColor") ? source.GetColor("_BaseColor") : Color.white;
            m.SetColor("_BaseColor", baseCol * tint);
            EditorUtility.SetDirty(m);
            return m;
        }

        private static Material Lit(string name, Texture2D tex, Color tint, float smooth, Color? emission = null)
        {
            string path = MatDir + "/" + name + ".mat";
            Material m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null)
            {
                m = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                AssetDatabase.CreateAsset(m, path);
            }
            m.SetTexture("_BaseMap", tex);
            m.SetColor("_BaseColor", tint);
            m.SetFloat("_Smoothness", smooth);
            m.SetFloat("_Metallic", 0f);
            if (emission.HasValue)
            {
                m.EnableKeyword("_EMISSION");
                m.SetColor("_EmissionColor", emission.Value);
                m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            }
            else
            {
                m.DisableKeyword("_EMISSION");
            }
            EditorUtility.SetDirty(m);
            return m;
        }

        private static void ImportModels()
        {
            Texture2D wallTex = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Textures/Courtyard/CY_Wall_Stone.png");
            var mats = new Dictionary<string, Material>
            {
                { "GY_Stone", Variant(stone, "M_GY_Stone", new Color(0.78f, 0.78f, 0.76f)) },
                { "GY_StoneDark", stoneDark },
                { "GY_Moss", Lit("M_GY_Moss", null, new Color(0.17f, 0.25f, 0.12f), 0.05f) },
                { "GY_Roof", Lit("M_GY_Roof", null, new Color(0.12f, 0.13f, 0.17f), 0.35f) },
                { "GY_Wood", Lit("M_GY_Wood", null, new Color(0.30f, 0.21f, 0.14f), 0.1f) },
                { "GY_WoodDark", Lit("M_GY_WoodDark", null, new Color(0.13f, 0.09f, 0.06f), 0.1f) },
                { "GY_Iron", Lit("M_GY_Iron", null, new Color(0.06f, 0.06f, 0.07f), 0.45f) },
                { "GY_Engraving", Lit("M_GY_Engraving", null, new Color(0.07f, 0.07f, 0.07f), 0.05f) },
                { "GY_Bark", Lit("M_GY_Bark", null, new Color(0.17f, 0.14f, 0.12f), 0.05f) },
                { "GY_Dirt", Variant(dirt, "M_GY_GraveDirt", new Color(0.85f, 0.8f, 0.72f)) },
                { "GY_Lining", Lit("M_GY_Lining", null, new Color(0.32f, 0.03f, 0.04f), 0.25f) },
                { "GY_Glow", glowGreen },
                { "GY_Bone", Lit("M_GY_Bone", null, new Color(0.78f, 0.75f, 0.64f), 0.2f) },
            };
            foreach (string path in Directory.GetFiles(ModelDir, "*.fbx"))
            {
                string p = path.Replace('\\', '/');
                var importer = AssetImporter.GetAtPath(p) as ModelImporter;
                if (importer == null) continue;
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

        private static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            string parent = Path.GetDirectoryName(path).Replace('\\', '/');
            EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
        }

        #endregion

        #region Screenshots

        public static void Screenshots(string dir, string tag)
        {
            Directory.CreateDirectory(dir);
            var camGo = new GameObject("ShotCam");
            Camera cam = camGo.AddComponent<Camera>();
            cam.fieldOfView = 40f;
            cam.farClipPlane = 900f;
            GameObject main = GameObject.Find("Main Camera");
            Camera mc = main != null ? main.GetComponent<Camera>() : null;
            if (mc != null) { cam.clearFlags = mc.clearFlags; cam.backgroundColor = mc.backgroundColor; main.SetActive(false); }
            bool fog = RenderSettings.fog;
            RenderSettings.fog = false;
            Shot(cam, new Vector3(0f, 150f, -95f), Vector3.zero, dir + "/" + tag + "_top.png", 1400, 1600, true, 62f);
            Shot(cam, new Vector3(-70f, 70f, -175f), new Vector3(0f, 0f, -70f), dir + "/" + tag + "_overview.png", 1920, 1080);
            Shot(cam, new Vector3(45f, 32f, -120f), new Vector3(0f, 0f, -80f), dir + "/" + tag + "_graveyard.png", 1920, 1080);
            Shot(cam, new Vector3(-30f, 16f, -66f), new Vector3(0f, 2f, -52f), dir + "/" + tag + "_moat_bridge.png", 1920, 1080);
            Shot(cam, new Vector3(4f, 7f, -66f), new Vector3(0f, 3f, -45f), dir + "/" + tag + "_gate_outside.png", 1600, 900);
            Shot(cam, new Vector3(-5f, 9f, -26f), new Vector3(0f, 2f, -50f), dir + "/" + tag + "_gate_inside.png", 1600, 900);
            Shot(cam, new Vector3(-6f, 6f, -76f), new Vector3(-18f, 3f, -81f), dir + "/" + tag + "_chapel.png", 1600, 900);
            Shot(cam, new Vector3(-8f, 9f, -128f), new Vector3(2f, 1f, -150f), dir + "/" + tag + "_arrival_gate.png", 1600, 900);
            RenderSettings.fog = fog;
            // In-game follow camera offset (-6, 12, -12), looking north up the road
            Vector3[] targets = { SpawnPoint, new Vector3(1f, 0f, -128f), new Vector3(0f, 0f, -103f), new Vector3(0f, 0f, -86f), new Vector3(-8f, 0f, -80f), new Vector3(0f, 0f, -67f), new Vector3(0f, 0f, -56f), new Vector3(0f, 0f, -46f) };
            for (int i = 0; i < targets.Length; i++)
            {
                Vector3 t = new Vector3(targets[i].x, Height(targets[i].x, targets[i].z), targets[i].z);
                Shot(cam, t + new Vector3(-6f, 12f, -12f), t + Vector3.up, dir + "/" + tag + "_game" + (i + 1) + ".png", 1600, 900);
            }
            Object.DestroyImmediate(camGo);
            if (main != null) main.SetActive(true);
        }

        private static void Shot(Camera cam, Vector3 pos, Vector3 look, string file, int w, int h, bool straightDown = false, float fov = 40f)
        {
            cam.fieldOfView = fov;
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
            cam.fieldOfView = 40f;
        }

        #endregion

        #region Mesh building

        /// <summary>Faces in world space with world-space planar UVs, handed out as a mesh in its GameObject's local space.</summary>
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
                    tiles[i] = new Vector2(CourtyardRebuild.StoneTile, CourtyardRebuild.StoneTile);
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

            public void Quad(int s, Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 outward)
            {
                Tri(s, a, b, c, outward);
                Tri(s, a, c, d, outward);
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

            /// <summary>A flat, irregular disc lying on the water.</summary>
            public void Disc(int s, Vector3 c, float r, int sides, float phase)
            {
                for (int i = 0; i < sides; i++)
                {
                    float a0 = i * Mathf.PI * 2f / sides + phase, a1 = (i + 1) * Mathf.PI * 2f / sides + phase;
                    float r0 = r * (0.75f + 0.25f * Mathf.Sin(a0 * 3f + phase)), r1 = r * (0.75f + 0.25f * Mathf.Sin(a1 * 3f + phase));
                    Tri(s, c, c + new Vector3(Mathf.Cos(a0), 0f, Mathf.Sin(a0)) * r0, c + new Vector3(Mathf.Cos(a1), 0f, Mathf.Sin(a1)) * r1, Vector3.up);
                }
            }

            public Mesh ToMesh(Transform space, string name)
            {
                var mesh = new Mesh { name = "GY_" + name };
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
