using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace CastleOfTheD20.Editor
{
    /// <summary>
    /// Places asset library props (Assets/PREFABS/AssetLibrary) as decoration in the castle and Vargrave zones.
    /// Everything goes under one root per scene, "AssetLibrary_Decor", which is the only thing this replaces;
    /// the rest of each scene stays as it is. Zone 1 (the village) is never opened.
    /// Props are set down by ray against the scene's own meshes (temporary MeshColliders, removed before saving),
    /// so they sit on tables, shelves and floors and hang on walls.
    /// Batch: -executeMethod CastleOfTheD20.Editor.AssetLibraryPlacement.Run
    /// </summary>
    public static class AssetLibraryPlacement
    {
        public const string RootName = "AssetLibrary_Decor";
        private static readonly List<Collider> tempColliders = new List<Collider>();
        private static Transform root;

        public static void Run()
        {
            Courtyard();
            ThroneRoom();
            Tower();
            Library();
            Manor();
            ElowensTower();
            SkullCave();
            Undercroft();
            AssetDatabase.SaveAssets();
            Debug.Log("[AssetLibraryPlacement] Done.");
        }

        // ---------------------------------------------------------------- scenes

        /// <summary>Training yard: weapons leaning on the inner side of the four spiked fences.</summary>
        private static void Courtyard()
        {
            Open("Zone_3_CastleCourtyard");
            string[] east = { "Spears/Spear_01_BarbedLeaf", "Swords/Sword_01_Longsword", "Axes/Axe_05_Halberd", "Hammers/Hammer_04_FlangedMace",
                              "Spears/Spear_05_LeafPartisan", "Swords/Sword_08_RustyBroad" };
            string[] west = { "Spears/Spear_04_CrossbarPike", "Swords/Sword_03_Slim", "Axes/Axe_01_Bearded", "Hammers/Hammer_06_IronMallet",
                              "Spears/Spear_07_NotchedGlaive", "Shields/Shield_01_PlankHeater" };
            float[] zs = { 7.2f, 9.6f, 11.0f, 13.6f, 15.4f, 16.8f };
            for (int i = 0; i < zs.Length; i++)
            {
                // the fence's inner face is 41.9 m out; rays would slip between its bars
                LeanOnWall(east[i], new Vector3(40.9f, 1.2f, zs[i]), Vector3.right, 0.4f, 12f, 15f * (i % 2 == 0 ? 1 : -1), 1.35f, false, 1.0f);
                LeanOnWall(west[i], new Vector3(-40.9f, 1.2f, zs[i]), Vector3.left, 0.4f, 12f, 15f * (i % 2 == 0 ? -1 : 1), 1.35f, false, 1.0f);
            }
            Save();
        }

        /// <summary>A shield on the inner face of each arcade column, under its banner.</summary>
        private static void ThroneRoom()
        {
            Open("Zone_7_ThroneRoom");
            string[] shields = { "Shield_05_HolyBlue", "Shield_03_WhiteCross", "Shield_07_WingedKite", "Shield_02_OctagonCross", "Shield_10_TowerKite" };
            float[] zs = { -32.09f, -15.18f, 1.73f, 18.64f, 35.55f };
            for (int i = 0; i < zs.Length; i++)
            {
                HangOnWall("Shields/" + shields[i], new Vector3(-24f, 2.3f, zs[i]), Vector3.left, 0.04f, 1.25f);
                HangOnWall("Shields/" + shields[i], new Vector3(24f, 2.3f, zs[i]), Vector3.right, 0.04f, 1.25f);
            }
            Save();
        }

        /// <summary>Treasure Tower: library bottles and bombs along the top of both potion shelves (seen from the game camera).</summary>
        private static void Tower()
        {
            Open("Zone_6_Tower");
            string[] row = { "Potion_01_FlaskGreen", "Potion_04_BottleGreen", "Bomb_01_Black", "Potion_02_FlaskRed", "Potion_05_BottleOrange",
                             "Potion_03_FlaskBlue", "Bomb_02_Banded", "Potion_06_BottleBlue" };
            for (int i = 0; i < row.Length; i++)
            {
                float z = -1.3f + i * 0.95f;
                SetDown("Items/" + row[i], new Vector3(-13.4f, 3.6f, z), 2.2f, 90f + (i * 37) % 40 - 20);
                SetDown("Items/" + row[row.Length - 1 - i], new Vector3(13.4f, 3.6f, z), 2.2f, -90f + (i * 29) % 40 - 20);
            }
            Save();
        }

        /// <summary>Grand Archives: tomes on the reading table, bottles and a tome on the laboratory work table, staves by the lab.</summary>
        private static void Library()
        {
            Open("Zone_4_Library");
            LayFlat("Items/Book_02_ArcaneTome", new Vector3(-9.6f, 3f, -27.4f), 1.6f, 25f);
            LayFlat("Items/Book_01_HolyTome", new Vector3(-0.8f, 3f, -28.5f), 1.6f, -15f);
            LayFlat("Items/Book_02_ArcaneTome", new Vector3(-36.0f, 3f, -8.1f), 1.6f, 80f);
            SetDown("Items/Potion_03_FlaskBlue", new Vector3(-36.3f, 3f, -5.6f), 1.8f, 10f);
            SetDown("Items/Potion_06_BottleBlue", new Vector3(-35.9f, 3f, -5.1f), 1.8f, 40f);
            SetDown("Items/Potion_01_FlaskGreen", new Vector3(-36.4f, 3f, -4.7f), 1.8f, -30f);
            LeanOnWall("Staves/Staff_04_CrescentOrb", new Vector3(-36.5f, 1.0f, -10.5f), Vector3.forward, 0.45f, 8f, 0f);
            LeanOnWall("Staves/Staff_10_MoonStar", new Vector3(-35.8f, 1.0f, -10.5f), Vector3.forward, 0.45f, 8f, 20f);
            Save();
        }

        /// <summary>Vargrave Manor: an arcane tome on Casimir's study desk.</summary>
        private static void Manor()
        {
            Open("Zone_9_VargraveManor");
            LayFlat("Items/Book_02_ArcaneTome", new Vector3(31.05f, 3f, 11.55f), 1.5f, 15f);
            LayFlat("Items/Book_01_HolyTome", new Vector3(35.25f, 4f, 22.5f), 1.4f, -30f);
            Save();
        }

        /// <summary>Elowen's tower: an arcane tome and a bottle on the upper desk.</summary>
        private static void ElowensTower()
        {
            Open("Zone_10_ElowensTower");
            // the desk (turned 300 degrees) has a free strip right of its papers and a free front-left corner
            SetDown("Items/Potion_06_BottleBlue", new Vector3(-7.13f, 9f, 5.28f), 1.8f, 30f);
            LayFlat("Items/Book_02_ArcaneTome", new Vector3(-7.35f, 9f, 4.48f), 1.4f, -60f);
            Save();
        }

        /// <summary>Skull Cave: grave goods in Aldous' open sarcophagus.</summary>
        private static void SkullCave()
        {
            Open("Skull_Cave_Entrance_area");
            LayFlat("Swords/Sword_06_GoldWinged", new Vector3(-7.7f, 2f, -8.5f), 1.45f, 90f, true);
            SetDown("Items/Helmet_02_Nasal", new Vector3(-8.35f, 2f, -8.5f), 1.6f, -90f);
            LayFlat("Daggers/Dagger_06_GoldStar", new Vector3(-6.3f, 2f, -8.6f), 1.8f, 60f, true);
            Save();
        }

        /// <summary>Undercroft barracks: a horned helmet on the free end of the wall shelf, a bomb and arrows by the chests.</summary>
        private static void Undercroft()
        {
            Open("Zone_11_VargraveUndercroft");
            SetDown("Items/Helmet_01_Horned", new Vector3(21.45f, 4.6f, -14.75f), 1.0f, 180f);
            SetDown("Items/Bomb_02_Banded", new Vector3(27.9f, 3f, -14.2f), 2.0f, 0f);
            LayFlat("Items/Arrow_01_Iron", new Vector3(30.4f, 3f, -13.6f), 1.6f, 80f, true);
            LayFlat("Items/Arrow_03_Bodkin", new Vector3(30.6f, 3f, -13.4f), 1.6f, 95f, true);
            Save();
        }

        // ---------------------------------------------------------------- helpers

        private static void Open(string scene)
        {
            EditorSceneManager.OpenScene("Assets/Scenes/" + scene + ".unity", OpenSceneMode.Single);
            GameObject old = GameObject.Find(RootName);
            if (old != null) Object.DestroyImmediate(old);
            root = new GameObject(RootName).transform;
            tempColliders.Clear();
            foreach (MeshFilter mf in Object.FindObjectsByType<MeshFilter>(FindObjectsSortMode.None))
            {
                if (mf.sharedMesh == null || mf.GetComponent<Collider>() != null) continue;
                var mc = mf.gameObject.AddComponent<MeshCollider>();
                mc.sharedMesh = mf.sharedMesh;
                tempColliders.Add(mc);
            }
            Physics.SyncTransforms();
        }

        private static void Save()
        {
            foreach (Collider c in tempColliders) if (c != null) Object.DestroyImmediate(c);
            tempColliders.Clear();
            var scene = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Debug.Log($"[AssetLibraryPlacement] {scene.name}: {root.childCount} props.");
        }

        private static GameObject Spawn(string prefab, float scale)
        {
            var asset = AssetDatabase.LoadAssetAtPath<GameObject>(AssetLibraryImport.PrefabRoot + "/" + prefab + ".prefab");
            if (asset == null) { Debug.LogError("[AssetLibraryPlacement] Missing " + prefab); return null; }
            var go = (GameObject)PrefabUtility.InstantiatePrefab(asset, root);
            go.transform.localScale = Vector3.one * scale;
            go.isStatic = true;
            foreach (Transform t in go.GetComponentsInChildren<Transform>()) t.gameObject.isStatic = true;
            return go;
        }

        private static Bounds BoundsOf(GameObject go)
        {
            Renderer[] rs = go.GetComponentsInChildren<Renderer>();
            Bounds b = rs[0].bounds;
            foreach (Renderer r in rs) b.Encapsulate(r.bounds);
            return b;
        }

        /// <summary>Surface height straight below <paramref name="from"/> (ignoring the props themselves).</summary>
        private static float GroundY(Vector3 from)
        {
            foreach (RaycastHit h in SortedHits(from, Vector3.down))
                if (Solid(h)) return h.point.y;
            return from.y - 2f;
        }

        /// <summary>A visible surface of the scene (not one of the props, not an invisible blocker volume).</summary>
        private static bool Solid(RaycastHit h)
        {
            if (h.collider.transform.IsChildOf(root)) return false;
            var r = h.collider.GetComponent<Renderer>();
            return r != null && r.enabled && r.gameObject.activeInHierarchy;
        }

        private static IEnumerable<RaycastHit> SortedHits(Vector3 from, Vector3 dir)
        {
            RaycastHit[] hits = Physics.RaycastAll(from, dir, 60f, ~0, QueryTriggerInteraction.Ignore);
            System.Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));
            return hits;
        }

        /// <summary>Stands the prop upright on the surface below <paramref name="above"/>.</summary>
        private static void SetDown(string prefab, Vector3 above, float scale, float yaw)
        {
            GameObject go = Spawn(prefab, scale);
            if (go == null) return;
            go.transform.SetPositionAndRotation(above, Quaternion.Euler(0f, yaw, 0f));
            Drop(go, above);
        }

        /// <summary>Lays the prop on its back (books, blades) on the surface below.</summary>
        private static void LayFlat(string prefab, Vector3 above, float scale, float yaw, bool onSide = false)
        {
            GameObject go = Spawn(prefab, scale);
            if (go == null) return;
            // long axis (+Y) becomes horizontal; books lie face up, blades lie on their flat
            go.transform.SetPositionAndRotation(above, Quaternion.Euler(0f, yaw, 0f) * Quaternion.Euler(90f, 0f, 0f));
            Drop(go, above);
        }

        private static void Drop(GameObject go, Vector3 above)
        {
            Bounds b = BoundsOf(go);
            float ground = GroundY(new Vector3(b.center.x, above.y, b.center.z));
            go.transform.position += Vector3.up * (ground - b.min.y + 0.005f);
        }

        /// <summary>
        /// Leans a long prop against the wall found from <paramref name="probe"/> along <paramref name="toWall"/>: its foot
        /// stands on the floor <paramref name="footOut"/> metres out from the wall, its top tilted <paramref name="tilt"/>
        /// degrees into the wall, turned <paramref name="yaw"/> degrees about its own long axis.
        /// </summary>
        private static void LeanOnWall(string prefab, Vector3 probe, Vector3 toWall, float footOut, float tilt, float yaw,
            float scale = 1f, bool fixedFoot = false, float wallDist = -1f)
        {
            Vector3 wall = probe + toWall * (wallDist >= 0f ? wallDist : 2f);
            if (wallDist < 0f)
            foreach (RaycastHit h in SortedHits(probe, toWall))
            {
                if (!Solid(h)) continue;
                wall = h.point;
                break;
            }
            GameObject go = Spawn(prefab, scale);
            if (go == null) return;
            Vector3 axis = Vector3.Cross(Vector3.up, toWall);
            Quaternion facing = Quaternion.LookRotation(-toWall, Vector3.up) * Quaternion.Euler(0f, yaw, 0f);
            go.transform.rotation = Quaternion.AngleAxis(-tilt, axis) * facing;
            go.transform.position = (fixedFoot ? probe : wall - toWall * footOut);
            // foot on the floor, then slide in until the top touches the wall
            Bounds b = BoundsOf(go);
            float floor = GroundY(new Vector3(go.transform.position.x, probe.y + 0.5f, go.transform.position.z));
            go.transform.position += Vector3.up * (floor - b.min.y);
            if (!fixedFoot)
            {
                b = BoundsOf(go);
                float reach = Vector3.Dot(b.extents, new Vector3(Mathf.Abs(toWall.x), Mathf.Abs(toWall.y), Mathf.Abs(toWall.z)));
                float gap = Vector3.Dot(wall - b.center, toWall) - reach;
                go.transform.position += toWall * (gap - 0.01f);
            }
        }

        /// <summary>Hangs a flat prop (a shield, front facing -Z) on the wall found from <paramref name="probe"/>.</summary>
        private static void HangOnWall(string prefab, Vector3 probe, Vector3 toWall, float gap, float scale)
        {
            Vector3 hitPoint = probe + toWall * 4f;
            Vector3 normal = -toWall;
            foreach (RaycastHit h in SortedHits(probe, toWall))
            {
                if (!Solid(h)) continue;
                hitPoint = h.point; normal = h.normal; break;
            }
            GameObject go = Spawn(prefab, scale);
            if (go == null) return;
            normal.y = 0f; normal.Normalize();
            // front (-Z) faces away from the wall
            go.transform.rotation = Quaternion.LookRotation(-normal, Vector3.up);
            go.transform.position = hitPoint;
            Bounds b = BoundsOf(go);
            float back = Vector3.Dot(b.center - hitPoint, -normal) - Vector3.Dot(b.extents, new Vector3(Mathf.Abs(normal.x), Mathf.Abs(normal.y), Mathf.Abs(normal.z)));
            go.transform.position += normal * (gap - back);
        }
    }
}
