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
    /// Vili's second round on the Grand Archives (2026-10-11, on top of his hand edits): the grand staircase also runs
    /// down westward from the landing, the Shadow Witch's square (now 17x19 tiles, between the new flight and the
    /// lab) holds four standing mirrors that show her image and each block one tile, and a magical laboratory stands
    /// against the west wall beside her square.
    ///
    /// Everything new lives under <see cref="AdditionsRoot"/>, which a rerun replaces; the rest of the scene (Vili's
    /// hand edits included) is only touched in place: the old landing (with its west parapet) and the candles on that
    /// parapet are switched off, the encounter's trigger, grid size and area, and the Witch's people move.
    /// Batch: -executeMethod CastleOfTheD20.Editor.LibraryRebuild.BatchAdditionsAndScreenshots.
    /// </summary>
    public static partial class LibraryRebuild
    {
        public const string AdditionsRoot = "Library_Additions";
        private const string AdditionsMeshAsset = "Assets/Models/Library/Library_Additions_Meshes.asset";
        private const string MirrorTex = TexDir + "/LB_Mirror_Witch.png";

        /// <summary>The west flight runs from the landing (x 6, 4 m) down to the floor at x -4.</summary>
        public const float WestBottomX = -4f;

        /// <summary>The Witch's square: 17 x 19 tiles between the west flight and the lab, sized to the grid so it never shifts.</summary>
        public const int WitchGridWidth = 17, WitchGridHeight = 19;
        public const float WitchTile = 1.6f;
        public static readonly Vector2 WitchCentre = new Vector2(-18.8f, -3.5f);
        public static Rect WitchSquare => new Rect(WitchCentre.x - WitchGridWidth * WitchTile * 0.5f, WitchCentre.y - WitchGridHeight * WitchTile * 0.5f,
            WitchGridWidth * WitchTile, WitchGridHeight * WitchTile);

        /// <summary>Tiles (column, row) of the four standing mirrors.</summary>
        public static readonly Vector2Int[] MirrorTiles = { new Vector2Int(4, 4), new Vector2Int(12, 4), new Vector2Int(4, 14), new Vector2Int(12, 14) };

        public static Vector3 WitchTileCentre(int col, int row) =>
            new Vector3(WitchCentre.x + (col - (WitchGridWidth - 1) * 0.5f) * WitchTile, 0f, WitchCentre.y + (row - (WitchGridHeight - 1) * 0.5f) * WitchTile);

        private static Material mirrorGlass, mirrorFrame, potionGreen, potionBlue, potionRed, potionPurple, brass, cauldronBrew;
        private static Transform additions;

        public static void BatchAdditionsAndScreenshots()
        {
            BuildAdditions();
            Screenshots("Screenshots/Library", "lab");
        }

        public static void BuildAdditions()
        {
            Scene scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            BuildAdditionsInOpenScene();
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            AssetDatabase.SaveAssets();
        }

        private static void BuildAdditionsInOpenScene()
        {
            Scene scene = SceneManager.GetActiveScene();
            foreach (GameObject go in scene.GetRootGameObjects())
            {
                if (go.name == AdditionsRoot) Object.DestroyImmediate(go);
            }
            BuildMaterials();
            AdditionMaterials();
            meshes.Clear();
            orbMesh = AssetDatabase.LoadAllAssetsAtPath(MeshAsset).OfName<Mesh>("LB_Orb") ?? OrbMesh();

            additions = new GameObject(AdditionsRoot).transform;
            root = additions;
            BuildWestFlight();
            BuildWitchMirrors();
            BuildLab();
            SaveAdditionMeshes();
            PlaceWitchSquare();
            Debug.Log("[LibraryRebuild] Additions built: " + meshes.Count + " meshes under " + AdditionsRoot + ".");
        }

        #region West flight

        private static void BuildWestFlight()
        {
            // The old landing carries a parapet on its west edge; an open landing takes its place
            SetActiveIfFound("Library_Rebuild/Stairs/Landing", false);
            foreach (Transform t in Children("Library_Rebuild/Mood"))
            {
                if (t.name == "Candles" && Mathf.Abs(t.position.x - (LandingWestX + 0.3f)) < 0.6f && t.position.y > LandingY) t.gameObject.SetActive(false);
            }

            Transform stairs = Group("Stairs", additions);
            {
                var mb = new MeshBuild(4);
                mb.Box(0, new Vector3((LandingWestX + MainTopX) * 0.5f, LandingY * 0.5f, 0f), Vector3.right, Vector3.forward,
                    new Vector3((MainTopX - LandingWestX) * 0.5f, LandingY * 0.5f, MainHalfWidth));
                mb.Box(1, new Vector3((LandingWestX + MainTopX) * 0.5f, LandingY - 0.15f, 0f), Vector3.right, Vector3.forward,
                    new Vector3((MainTopX - LandingWestX) * 0.5f + 0.12f, 0.15f, MainHalfWidth + 0.12f));
                // Carpet: both grand runners meet the cross runner that joins the side flights
                mb.Box(2, new Vector3(13f, LandingY + 0.012f, 0f), Vector3.right, Vector3.forward, new Vector3(1f, 0.012f, 3f));
                mb.Box(2, new Vector3(7f, LandingY + 0.012f, 0f), Vector3.right, Vector3.forward, new Vector3(1f, 0.012f, 3f));
                mb.Box(2, new Vector3(SideCentreX, LandingY + 0.012f, 0f), Vector3.right, Vector3.forward, new Vector3(2f, 0.012f, MainHalfWidth));
                for (int s = -1; s <= 1; s += 2)
                {
                    mb.Box(3, new Vector3(13f, LandingY + 0.016f, s * 3.1f), Vector3.right, Vector3.forward, new Vector3(1f, 0.016f, 0.08f));
                    mb.Box(3, new Vector3(7f, LandingY + 0.016f, s * 3.1f), Vector3.right, Vector3.forward, new Vector3(1f, 0.016f, 0.08f));
                    mb.Box(3, new Vector3(SideCentreX + s * 2.1f, LandingY + 0.016f, 0f), Vector3.right, Vector3.forward, new Vector3(0.08f, 0.016f, MainHalfWidth));
                }
                GameObject go = Piece("Landing_Open", stairs, new Vector3((LandingWestX + MainTopX) * 0.5f, 0f, 0f), 0f, mb, stairStone, trim, carpet, carpetTrim);
                var box = go.AddComponent<BoxCollider>();
                box.center = new Vector3(0f, LandingY * 0.5f, 0f);
                box.size = new Vector3(MainTopX - LandingWestX, LandingY, 2f * MainHalfWidth);
            }
            {
                // West flight: from the floor at x -4 up east to the landing
                var mb = new MeshBuild(4);
                Steps(mb, new Vector3(WestBottomX, 0f, 0f), Vector3.right, Vector3.forward, MainHalfWidth, MainSteps, LandingY / MainSteps, 0f, 3f, false);
                for (int s = -1; s <= 1; s += 2)
                {
                    float z = s * MainHalfWidth;
                    Parapet(mb, new Vector2(WestBottomX - 0.6f, 0f), new Vector2(LandingWestX, LandingY), new Vector3(0f, 0f, z), new Vector3(0f, 0f, s * 0.6f), true);
                    mb.Box(0, new Vector3(WestBottomX - 0.45f, 0.85f, z + s * 0.3f), Vector3.right, Vector3.forward, new Vector3(0.5f, 0.85f, 0.5f));
                    mb.Box(1, new Vector3(WestBottomX - 0.45f, 1.76f, z + s * 0.3f), Vector3.right, Vector3.forward, new Vector3(0.56f, 0.06f, 0.56f));
                }
                GameObject go = Piece("West_Flight", stairs, new Vector3((WestBottomX + LandingWestX) * 0.5f, 0f, 0f), 0f, mb, stairStone, trim, carpet, carpetTrim);
                var col = new MeshBuild(1);
                col.Prism(0, new List<Vector3> { new Vector3(WestBottomX - 0.2f, 0f, -MainHalfWidth), new Vector3(LandingWestX, LandingY + 0.08f, -MainHalfWidth), new Vector3(LandingWestX, 0f, -MainHalfWidth) },
                    new Vector3(0f, 0f, 2f * MainHalfWidth));
                ConvexCollider(go, col, "West_Flight_Ramp");
                for (int s = -1; s <= 1; s += 2)
                {
                    var pc = new MeshBuild(1);
                    pc.Prism(0, new List<Vector3> { new Vector3(WestBottomX - 0.95f, 0f, s * MainHalfWidth), new Vector3(WestBottomX - 0.95f, 1.8f, s * MainHalfWidth),
                        new Vector3(LandingWestX, LandingY + 1.1f, s * MainHalfWidth), new Vector3(LandingWestX, 0f, s * MainHalfWidth) }, new Vector3(0f, 0f, s * 0.6f));
                    ConvexCollider(go, pc, s < 0 ? "West_Flight_Side_S" : "West_Flight_Side_N");
                }
            }

            // Candles on the new newel posts
            Transform candleSource = FindPath("Zone_Dressing/Spell_Circle/Candles");
            for (int s = -1; s <= 1; s += 2)
            {
                Vector3 at = new Vector3(WestBottomX - 0.45f, 1.82f, s * (MainHalfWidth + 0.3f));
                if (candleSource != null)
                {
                    GameObject c = Clone(candleSource, stairs, at, Quaternion.Euler(0f, 40f + s * 60f, 0f));
                    c.transform.localScale = candleSource.lossyScale * 0.55f;
                }
                PointLight(stairs, "Candle_Light", at + Vector3.up * 0.9f, new Color(1f, 0.66f, 0.34f), 1.3f, 7f, ZoneAmbientMotion.MotionKind.FlickerLight, 0.2f, 7f);
            }
        }

        #endregion

        #region Witch's mirrors

        private static void BuildWitchMirrors()
        {
            RenderWitchPortrait();
            AssetDatabase.ImportAsset(MirrorTex, ImportAssetOptions.ForceUpdate);
            Texture2D portrait = AssetDatabase.LoadAssetAtPath<Texture2D>(MirrorTex);
            mirrorGlass.SetTexture("_BaseMap", portrait);
            mirrorGlass.mainTexture = portrait;
            mirrorGlass.SetTexture("_EmissionMap", portrait);
            EditorUtility.SetDirty(mirrorGlass);

            Transform mirrors = Group("Witch_Mirrors", additions);
            Vector3 centre = new Vector3(WitchCentre.x, 0f, WitchCentre.y);
            for (int i = 0; i < MirrorTiles.Length; i++)
            {
                Vector3 at = WitchTileCentre(MirrorTiles[i].x, MirrorTiles[i].y);
                Vector3 face = (centre - at).normalized;
                float yaw = Mathf.Atan2(face.x, face.z) * Mathf.Rad2Deg;
                StandingMirror(mirrors, "Standing_Mirror_" + (i + 1), at, yaw);
            }
        }

        /// <summary>
        /// A tall standing mirror, glass facing local +z, on feet; its box collider (1.1 x 2.6 x 0.45 m) stays inside one
        /// 1.6 m tile so the grid marks exactly that tile as blocked (full cover).
        /// </summary>
        private static void StandingMirror(Transform parent, string name, Vector3 at, float yaw)
        {
            Quaternion rot = Quaternion.Euler(0f, yaw, 0f);
            Vector3 right = rot * Vector3.right, fwd = rot * Vector3.forward;
            const float halfW = 0.48f, y0 = 0.45f, rectH = 2.0f, archH = 0.45f;
            var mb = new MeshBuild(3);
            Vector3 b0 = at - right * halfW + Vector3.up * y0, b1 = at + right * halfW + Vector3.up * y0;
            Vector3 front = fwd * 0.06f;
            float total = rectH + archH;
            // Glass with the Witch's image (explicit UVs)
            mb.Quad(0, b0 + front, b0 + Vector3.up * rectH + front, b1 + Vector3.up * rectH + front, b1 + front, fwd,
                new[] { new Vector2(0f, 0f), new Vector2(0f, rectH / total), new Vector2(1f, rectH / total), new Vector2(1f, 0f) });
            Vector3 apex = at + Vector3.up * (y0 + total) + front;
            mb.Quad(0, b0 + Vector3.up * rectH + front, apex, apex, b1 + Vector3.up * rectH + front, fwd,
                new[] { new Vector2(0f, rectH / total), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(1f, rectH / total) });
            // Dark backing board
            mb.Box(1, at + Vector3.up * (y0 + rectH * 0.5f), right, fwd, new Vector3(halfW + 0.02f, rectH * 0.5f, 0.05f), true);
            mb.Prism(1, new List<Vector3> { b0 + Vector3.up * rectH - fwd * 0.05f, apex - front - fwd * 0.05f, b1 + Vector3.up * rectH - fwd * 0.05f }, fwd * 0.1f);
            // Gilded frame: jambs, sill, sloped top pieces, finial and feet
            for (int s = -1; s <= 1; s += 2)
            {
                mb.Box(2, at + right * s * (halfW + 0.06f) + Vector3.up * (y0 + rectH * 0.5f), right, fwd, new Vector3(0.07f, rectH * 0.5f + 0.05f, 0.09f), true);
                Vector3 c0 = at + right * s * (halfW + 0.06f) + Vector3.up * (y0 + rectH);
                Vector3 c1 = at + Vector3.up * (y0 + total + 0.06f);
                Vector3 dir = (c1 - c0);
                Vector3 mid = (c0 + c1) * 0.5f;
                var go = new List<Vector3>
                {
                    c0 - fwd * 0.09f + Vector3.down * 0.06f, c1 - fwd * 0.09f + Vector3.down * 0.06f,
                    c1 - fwd * 0.09f + Vector3.up * 0.06f, c0 - fwd * 0.09f + Vector3.up * 0.06f
                };
                mb.Prism(2, go, fwd * 0.18f);
                mb.Box(1, at + right * s * 0.42f + Vector3.up * 0.06f, right, fwd, new Vector3(0.1f, 0.06f, 0.24f), true);
                mb.Box(2, at + right * s * (halfW + 0.06f) + Vector3.up * 0.25f, right, fwd, new Vector3(0.05f, 0.22f, 0.05f), true);
            }
            mb.Box(2, at + Vector3.up * (y0 - 0.05f), right, fwd, new Vector3(halfW + 0.13f, 0.06f, 0.1f), true);
            mb.Box(2, at + Vector3.up * (y0 + total + 0.17f), right, fwd, new Vector3(0.06f, 0.1f, 0.06f), true);
            GameObject mirror = Piece(name, parent, at, yaw, mb, mirrorGlass, mirrorFrame, gold);
            var box = mirror.AddComponent<BoxCollider>();
            box.center = new Vector3(0f, 1.45f, 0f);
            box.size = new Vector3(1.1f, 2.9f, 0.45f);
            Orb(mirror.transform, at + Vector3.up * (y0 + total + 0.32f), 0.09f);
        }

        /// <summary>Renders the Shadow Witch (her visual prefab) against a dark violet haze into LB_Mirror_Witch.png.</summary>
        private static void RenderWitchPortrait()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/PREFABS/Characters/Visual_Boss_Malakor.prefab");
            if (prefab == null) { Debug.LogWarning("[LibraryRebuild] Witch visual not found"); return; }
            Vector3 stage = new Vector3(0f, -300f, 0f);
            var witch = (GameObject)Object.Instantiate(prefab, stage, Quaternion.identity);
            Bounds b = new Bounds(stage, Vector3.zero);
            bool any = false;
            foreach (Renderer r in witch.GetComponentsInChildren<Renderer>())
            {
                if (!any) { b = r.bounds; any = true; } else b.Encapsulate(r.bounds);
            }
            var lightGo = new GameObject("PortraitLight");
            var l = lightGo.AddComponent<Light>();
            l.type = LightType.Point;
            l.color = new Color(0.85f, 0.7f, 1f);
            l.intensity = 14f;
            l.range = 12f;
            lightGo.transform.position = b.center + new Vector3(1.2f, 1f, 3f);
            var camGo = new GameObject("PortraitCam");
            Camera cam = camGo.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.07f, 0.04f, 0.12f);
            cam.fieldOfView = 30f;
            float h = Mathf.Max(b.size.y, 1f);
            camGo.transform.position = new Vector3(b.center.x, b.center.y + h * 0.05f, b.center.z + h * 1.55f);
            camGo.transform.LookAt(b.center + Vector3.up * h * 0.05f);
            const int w = 256, hp = 512;
            var rt = new RenderTexture(w, hp, 24, RenderTextureFormat.ARGB32) { antiAliasing = 4 };
            cam.targetTexture = rt;
            cam.Render();
            RenderTexture.active = rt;
            var tex = new Texture2D(w, hp, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, w, hp), 0, 0);
            // A smoky vignette so she seems to stand inside the glass
            Color[] px = tex.GetPixels();
            for (int y = 0; y < hp; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    float u = (x + 0.5f) / w * 2f - 1f, v = (y + 0.5f) / hp * 2f - 1f;
                    float vig = Mathf.Clamp01(1.25f - (u * u * 0.9f + v * v * 0.6f));
                    float fog = Mathf.PerlinNoise(x * 0.03f, y * 0.02f) * 0.12f;
                    Color c = px[y * w + x] * vig + new Color(0.2f, 0.12f, 0.32f) * fog;
                    c.a = 1f;
                    px[y * w + x] = c;
                }
            }
            tex.SetPixels(px);
            tex.Apply();
            File.WriteAllBytes(MirrorTex, tex.EncodeToPNG());
            cam.targetTexture = null;
            RenderTexture.active = null;
            Object.DestroyImmediate(rt);
            Object.DestroyImmediate(tex);
            Object.DestroyImmediate(camGo);
            Object.DestroyImmediate(lightGo);
            Object.DestroyImmediate(witch);
        }

        #endregion

        #region Laboratory

        /// <summary>The magical laboratory against the west wall south of the secret door, x -44..-33, z -20..0.</summary>
        private static void BuildLab()
        {
            Transform lab = Group("Magic_Laboratory", additions);
            const float wallX = -Inner;

            // Rug under the lab
            var rug = new MeshBuild(2);
            rug.Box(0, new Vector3(-38.6f, 0.012f, -10f), Vector3.right, Vector3.forward, new Vector3(4.6f, 0.012f, 8.4f));
            rug.Box(1, new Vector3(-38.6f, 0.016f, -10f), Vector3.right, Vector3.forward, new Vector3(4.9f, 0.008f, 8.7f));
            GameObject rugGo = Piece("Lab_Rug", lab, new Vector3(-38.6f, 0f, -10f), 0f, rug, carpetDark, carpetTrim);
            rugGo.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

            // Long alchemy bench along the wall, shelves of jars above it
            var bench = new MeshBuild(2).Tile(0, Plank).Tile(1, Plank);
            Vector3 benchC = new Vector3(wallX + 1.0f, 0f, -10f);
            bench.Box(0, benchC + Vector3.up * 1.0f, Vector3.right, Vector3.forward, new Vector3(0.9f, 0.06f, 7f), true);
            for (int i = -3; i <= 3; i++)
                bench.Box(1, benchC + new Vector3(0f, 0.47f, i * 2.25f), Vector3.right, Vector3.forward, new Vector3(0.8f, 0.47f, 0.08f), true);
            bench.Box(1, benchC + Vector3.up * 0.25f, Vector3.right, Vector3.forward, new Vector3(0.82f, 0.03f, 6.9f), true);
            for (int r = 0; r < 3; r++)
                bench.Box(0, new Vector3(wallX + 0.3f, 2.1f + r * 0.85f, -10f), Vector3.right, Vector3.forward, new Vector3(0.3f, 0.04f, 6.5f), true);
            for (int i = -2; i <= 2; i++)
                bench.Box(1, new Vector3(wallX + 0.3f, 2.85f, -10f + i * 3.2f), Vector3.right, Vector3.forward, new Vector3(0.3f, 0.85f, 0.05f), true);
            GameObject benchGo = Piece("Alchemy_Bench", lab, benchC, 0f, bench, planks, beam);
            var bb = benchGo.AddComponent<BoxCollider>();
            bb.center = new Vector3(0f, 0.55f, 0f);
            bb.size = new Vector3(1.8f, 1.1f, 14f);

            // Flasks, jars and an alembic on the bench and the shelves
            var glassware = new MeshBuild(5);
            var rng = new System.Random(4011);
            for (int i = 0; i < 26; i++)
            {
                float z = -16.6f + i * 0.52f + (float)rng.NextDouble() * 0.2f;
                float x = wallX + 0.55f + (float)rng.NextDouble() * 1.1f;
                Flask(glassware, new Vector3(x, 1.06f, z), 0.07f + (float)rng.NextDouble() * 0.06f, 0.18f + (float)rng.NextDouble() * 0.22f, 1 + rng.Next(4));
            }
            for (int r = 0; r < 3; r++)
            {
                for (int i = 0; i < 18; i++)
                {
                    float z = -16.2f + i * 0.72f + (float)rng.NextDouble() * 0.25f;
                    Flask(glassware, new Vector3(wallX + 0.3f, 2.14f + r * 0.85f, z), 0.08f + (float)rng.NextDouble() * 0.04f, 0.22f + (float)rng.NextDouble() * 0.25f, 1 + rng.Next(4));
                }
            }
            Alembic(glassware, new Vector3(wallX + 1.0f, 1.06f, -6.2f));
            Alembic(glassware, new Vector3(wallX + 1.0f, 1.06f, -13.8f));
            GameObject glassGo = Piece("Glassware", lab, new Vector3(wallX + 1f, 0f, -10f), 0f, glassware, brass, potionGreen, potionBlue, potionRed, potionPurple);
            glassGo.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

            // Bubbling cauldron with a green glow
            Vector3 cauldronAt = new Vector3(-37.4f, 0f, -14.6f);
            GameObject cauldron = PlaceProp(lab, "Assets/PREFABS/Cauldron.prefab", cauldronAt, 20f, 1.6f);
            float brewY = 0.9f;
            if (cauldron != null)
            {
                Bounds cb = default;
                bool any = false;
                foreach (Renderer r in cauldron.GetComponentsInChildren<Renderer>()) { if (!any) { cb = r.bounds; any = true; } else cb.Encapsulate(r.bounds); }
                brewY = cb.max.y - 0.3f;
                if (cauldron.GetComponentInChildren<Collider>() == null)
                {
                    var cc = cauldron.AddComponent<BoxCollider>();
                    cc.center = cauldron.transform.InverseTransformPoint(cb.center);
                    cc.size = cauldron.transform.InverseTransformVector(cb.size);
                    cc.size = new Vector3(Mathf.Abs(cc.size.x), Mathf.Abs(cc.size.y), Mathf.Abs(cc.size.z));
                }
                var brew = new MeshBuild(1);
                Disc(brew, new Vector3(cauldronAt.x, brewY, cauldronAt.z), Mathf.Max(0.25f, Mathf.Min(cb.size.x, cb.size.z) * 0.3f), 20);
                Piece("Cauldron_Brew", lab, new Vector3(cauldronAt.x, brewY, cauldronAt.z), 0f, brew, cauldronBrew);
            }
            PointLight(lab, "Cauldron_Glow", cauldronAt + Vector3.up * (brewY + 0.8f), new Color(0.4f, 1f, 0.5f), 2.2f, 8f, ZoneAmbientMotion.MotionKind.FlickerLight, 0.25f, 3f);
            Motes(lab, "Cauldron_Bubbles", cauldronAt + Vector3.up * brewY, new Color(0.5f, 1f, 0.6f, 0.9f), 0.35f, 10f);

            // Work table with a crystal ball, open tome and candles
            var table = new MeshBuild(2).Tile(0, Plank).Tile(1, Plank);
            Vector3 tableC = new Vector3(-36.2f, 0f, -6.5f);
            table.Box(0, tableC + Vector3.up * 0.95f, Vector3.right, Vector3.forward, new Vector3(0.9f, 0.05f, 2.2f), true);
            for (int sx = -1; sx <= 1; sx += 2)
                for (int sz = -1; sz <= 1; sz += 2)
                    table.Box(1, tableC + new Vector3(sx * 0.75f, 0.45f, sz * 2.0f), Vector3.right, Vector3.forward, new Vector3(0.07f, 0.45f, 0.07f), true);
            table.Box(1, tableC + new Vector3(0.1f, 1.03f, -0.9f), Vector3.right, Vector3.forward, new Vector3(0.35f, 0.03f, 0.25f), true);   // closed book
            GameObject tableGo = Piece("Work_Table", lab, tableC, 0f, table, planks, beam);
            var tb = tableGo.AddComponent<BoxCollider>();
            tb.center = new Vector3(0f, 0.5f, 0f);
            tb.size = new Vector3(1.8f, 1.0f, 4.4f);
            GameObject ball = Orb(tableGo.transform, tableC + new Vector3(0f, 1.32f, 0.6f), 0.3f);
            ball.name = "Crystal_Ball";
            var stand = new MeshBuild(1);
            stand.Box(0, tableC + new Vector3(0f, 1.06f, 0.6f), Vector3.right, Vector3.forward, new Vector3(0.18f, 0.06f, 0.18f), true);
            Piece("Crystal_Ball_Stand", lab, tableC, 0f, stand, brass);
            PointLight(lab, "Crystal_Ball_Glow", tableC + new Vector3(0f, 1.9f, 0.6f), new Color(0.45f, 0.65f, 1f), 1.8f, 7f, ZoneAmbientMotion.MotionKind.Pulse, 0.25f, 0.3f);
            Transform candleSource = FindPath("Zone_Dressing/Spell_Circle/Candles");
            Transform bookSource = FindPath("Zone_Dressing/Spell_Circle/Floating_Books");
            if (candleSource != null)
            {
                GameObject c = Clone(candleSource, lab, tableC + new Vector3(0.3f, 1.0f, -1.7f), Quaternion.Euler(0f, 30f, 0f));
                c.transform.localScale = candleSource.lossyScale * 0.5f;
                GameObject c2 = Clone(candleSource, lab, new Vector3(wallX + 1.2f, 1.06f, -2.9f), Quaternion.Euler(0f, 100f, 0f));
                c2.transform.localScale = candleSource.lossyScale * 0.5f;
            }
            if (bookSource != null && bookSource.childCount > 0)
            {
                // Two tomes hover over the bench, turning slowly
                for (int i = 0; i < 2; i++)
                {
                    Transform book = bookSource.GetChild(i);
                    GameObject b = Clone(book, lab, new Vector3(wallX + 1.6f, 2.1f + i * 0.4f, -9f - i * 2.5f), book.rotation);
                    b.name = "Hovering_Tome";
                }
            }
            PointLight(lab, "Lab_Candle_Light", new Vector3(wallX + 1.6f, 2.0f, -3.5f), new Color(1f, 0.66f, 0.34f), 1.2f, 7f, ZoneAmbientMotion.MotionKind.FlickerLight, 0.2f, 6f);

            // Barrels and crates of reagents, and shelves closing the lab off at both ends
            GameObject barrel = PlaceProp(lab, "Assets/PREFABS/Barrel.prefab", new Vector3(wallX + 0.9f, 0f, -18.8f), 15f, 1f);
            if (barrel != null) barrel.name = "Reagent_Barrel";
            GameObject crate = PlaceProp(lab, "Assets/PREFABS/Box_1.prefab", new Vector3(wallX + 0.9f, 0f, -1.4f), 40f, 1f);
            if (crate != null) crate.name = "Reagent_Crate";
            Transform shelf = FindChildNamed("Zone_Dressing/Shelf_Aisles", "Aisle_Shelf");
            if (shelf != null)
            {
                Clone(shelf, lab, new Vector3(-41.4f, 0f, 0.4f), Quaternion.Euler(0f, 0f, 0f)).name = "Lab_Shelf_North";
                Clone(shelf, lab, new Vector3(-41.4f, 0f, -20.4f), Quaternion.Euler(0f, 180f, 0f)).name = "Lab_Shelf_South";
            }
        }

        private static void Flask(MeshBuild mb, Vector3 baseAt, float r, float h, int glassSub)
        {
            // Bulb, neck and a brass stopper (all axis-aligned boxes, low-poly)
            mb.Box(glassSub, baseAt + Vector3.up * (h * 0.35f), Vector3.right, Vector3.forward, new Vector3(r, h * 0.35f, r), true);
            mb.Box(glassSub, baseAt + Vector3.up * (h * 0.8f), Vector3.right, Vector3.forward, new Vector3(r * 0.4f, h * 0.12f, r * 0.4f), true);
            mb.Box(0, baseAt + Vector3.up * (h * 0.95f), Vector3.right, Vector3.forward, new Vector3(r * 0.5f, h * 0.04f, r * 0.5f), true);
        }

        private static void Alembic(MeshBuild mb, Vector3 baseAt)
        {
            mb.Box(0, baseAt + Vector3.up * 0.08f, Vector3.right, Vector3.forward, new Vector3(0.25f, 0.08f, 0.25f), true);
            mb.Box(1, baseAt + Vector3.up * 0.38f, Vector3.right, Vector3.forward, new Vector3(0.2f, 0.22f, 0.2f), true);
            mb.Box(0, baseAt + Vector3.up * 0.7f, Vector3.right, Vector3.forward, new Vector3(0.05f, 0.12f, 0.05f), true);
            // Copper pipe sloping down to a receiving flask
            Vector3 a = baseAt + Vector3.up * 0.8f, b = baseAt + new Vector3(0.1f, 0.25f, 0.9f);
            Vector3 d = (b - a).normalized;
            Vector3 side = Vector3.Cross(d, Vector3.up).normalized * 0.03f;
            Vector3 up = Vector3.Cross(side.normalized, d) * 0.03f;
            mb.Quad(0, a - side + up, b - side + up, b + side + up, a + side + up, up);
            mb.Quad(0, a - side - up, b - side - up, b - side + up, a - side + up, -side);
            mb.Quad(0, a + side - up, b + side - up, b + side + up, a + side + up, side);
            Flask(mb, baseAt + new Vector3(0.1f, 0f, 1.0f), 0.12f, 0.3f, 2);
        }

        private static void Disc(MeshBuild mb, Vector3 c, float r, int sides)
        {
            for (int i = 0; i < sides; i++)
            {
                float a0 = i * Mathf.PI * 2f / sides, a1 = (i + 1) * Mathf.PI * 2f / sides;
                mb.Tri(0, c, c + new Vector3(Mathf.Cos(a0), 0f, Mathf.Sin(a0)) * r, c + new Vector3(Mathf.Cos(a1), 0f, Mathf.Sin(a1)) * r, Vector3.up);
            }
        }

        #endregion

        #region Witch's square and helpers

        private static void PlaceWitchSquare()
        {
            Rect area = WitchSquare;
            Transform trigger = FindPath("Library_Encounter_Trigger");
            if (trigger != null)
            {
                trigger.position = new Vector3(WitchCentre.x, trigger.position.y, WitchCentre.y);
                var box = trigger.GetComponent<BoxCollider>();
                if (box != null)
                {
                    box.center = new Vector3(0f, box.center.y, 0f);
                    box.size = new Vector3(area.width, box.size.y, area.height);
                    EditorUtility.SetDirty(box);
                }
                var room = trigger.GetComponent<DungeonRoomController>();
                if (room != null)
                {
                    room.gridAreaXZ = area;
                    room.gridWidth = WitchGridWidth;
                    room.gridHeight = WitchGridHeight;
                    room.gridCenterOffset = Vector3.zero;
                    room.gridTileSize = WitchTile;
                    EditorUtility.SetDirty(room);
                }
            }
            Transform grid = FindPath("CombatGrid_Library");
            if (grid != null) grid.position = new Vector3(WitchCentre.x, grid.position.y, WitchCentre.y);

            // She waits in the corner nearest the lower pentagram (round 3), her mirror image and her double beside her
            Quaternion facingDoor = Quaternion.Euler(0f, 90f, 0f);
            Vector3 boss = WitchTileCentre(WitchSpotTile.x, WitchSpotTile.y), decoy = WitchTileCentre(DecoySpotTile.x, DecoySpotTile.y), npc = boss;
            Transform b = FindPath("Enemies/Boss_ShadowMageMalakor");
            if (b != null) b.SetPositionAndRotation(new Vector3(boss.x, b.position.y, boss.z), facingDoor);
            Transform d = FindPath("Enemies/Shadow_Decoy");
            if (d != null) d.SetPositionAndRotation(new Vector3(decoy.x, d.position.y, decoy.z), facingDoor);
            Transform n = FindPath("NPC_Malakor");
            if (n != null) n.SetPositionAndRotation(new Vector3(npc.x, n.position.y, npc.z), facingDoor);
        }

        private static void AdditionMaterials()
        {
            mirrorGlass = Lit("M_LB_MirrorGlass", AssetDatabase.LoadAssetAtPath<Texture2D>(MirrorTex), null, new Color(0.75f, 0.72f, 0.85f), 0.95f);
            Emissive(mirrorGlass, new Color(0.95f, 0.75f, 1.25f));
            mirrorGlass.SetTexture("_EmissionMap", mirrorGlass.GetTexture("_BaseMap"));
            mirrorFrame = Lit("M_LB_MirrorBack", null, null, new Color(0.12f, 0.08f, 0.1f), 0.3f);
            brass = Lit("M_LB_Brass", null, null, new Color(0.72f, 0.5f, 0.24f), 0.6f);
            brass.SetFloat("_Metallic", 0.7f);
            potionGreen = Potion("M_LB_PotionGreen", new Color(0.3f, 0.9f, 0.4f));
            potionBlue = Potion("M_LB_PotionBlue", new Color(0.3f, 0.55f, 1f));
            potionRed = Potion("M_LB_PotionRed", new Color(1f, 0.3f, 0.3f));
            potionPurple = Potion("M_LB_PotionPurple", new Color(0.75f, 0.4f, 1f));
            cauldronBrew = Potion("M_LB_CauldronBrew", new Color(0.35f, 1f, 0.45f));
            cauldronBrew.SetColor("_EmissionColor", new Color(0.25f, 0.9f, 0.35f) * 1.4f);
        }

        private static Material Potion(string name, Color c)
        {
            Material m = Lit(name, null, null, c * 0.8f, 0.92f);
            Emissive(m, c * 0.55f);
            return m;
        }

        private static void SaveAdditionMeshes()
        {
            EnsureFolder(Path.GetDirectoryName(AdditionsMeshAsset).Replace('\\', '/'));
            AssetDatabase.DeleteAsset(AdditionsMeshAsset);
            if (meshes.Count == 0) return;
            AssetDatabase.CreateAsset(meshes[0], AdditionsMeshAsset);
            for (int i = 1; i < meshes.Count; i++) AssetDatabase.AddObjectToAsset(meshes[i], AdditionsMeshAsset);
            AssetDatabase.ImportAsset(AdditionsMeshAsset);
        }

        private static void SetActiveIfFound(string path, bool active)
        {
            Transform t = FindPath(path);
            if (t != null) t.gameObject.SetActive(active);
            else Debug.LogWarning("[LibraryRebuild] Not found: " + path);
        }

        private static Transform FindChildNamed(string parentPath, string name)
        {
            Transform p = FindPath(parentPath);
            if (p == null) return null;
            foreach (Transform t in p) if (t.name == name) return t;
            return null;
        }

        private static T OfName<T>(this Object[] all, string name) where T : Object
        {
            if (all == null) return null;
            foreach (Object o in all) if (o is T t && o.name == name) return t;
            return null;
        }

        #endregion
    }
}
