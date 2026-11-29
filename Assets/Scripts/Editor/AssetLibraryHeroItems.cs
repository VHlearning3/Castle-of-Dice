using UnityEditor;
using UnityEngine;

namespace CastleOfTheD20.Editor
{
    /// <summary>
    /// Gives the hero weapons and the health potion pickup the asset library models:
    /// Scholar Elisa's staff becomes Staff_10_MoonStar, Sylvaine's daggers Dagger_02_ClipPoint, and the floating
    /// health potion pickup Potion_02_FlaskRed. The prefabs keep their own roots, components and pivots (the hand
    /// mounts in Resources/HeroWeaponMounts still point at them); only the mesh under them changes. Each library model
    /// is laid along the old mesh's long axis over the same stretch (same ends, so the grip stays in the hand).
    /// Batch: -executeMethod CastleOfTheD20.Editor.AssetLibraryHeroItems.Run
    /// </summary>
    public static class AssetLibraryHeroItems
    {
        private const string Items = "Assets/PREFABS/Items/";
        private const string Lib = AssetLibraryImport.PrefabRoot + "/";

        public static void Run()
        {
            SwapWeapon(Items + "Weapon_MageStaff.prefab", Lib + "Staves/Staff_10_MoonStar.prefab", true);
            SwapWeapon(Items + "Weapon_RogueDagger_R.prefab", Lib + "Daggers/Dagger_02_ClipPoint.prefab");
            SwapWeapon(Items + "Weapon_RogueDagger_L.prefab", Lib + "Daggers/Dagger_02_ClipPoint.prefab");
            SwapPickup("Assets/PREFABS/Pickups/Pickup_HealthPotion.prefab", Lib + "Items/Potion_02_FlaskRed.prefab", 0.7f);
            AssetDatabase.SaveAssets();
            Debug.Log("[AssetLibraryHeroItems] Done.");
        }

        private static void SwapWeapon(string prefabPath, string libraryPrefab, bool headIsWider = false)
        {
            GameObject root = PrefabUtility.LoadPrefabContents(prefabPath);
            try
            {
                var mf = root.GetComponent<MeshFilter>();
                var mr = root.GetComponent<MeshRenderer>();
                if (mf == null || mf.sharedMesh == null)
                {
                    // already swapped: refit the existing model child
                    Transform old = root.transform.Find("Model");
                    if (old == null) { Debug.LogError("[AssetLibraryHeroItems] No mesh in " + prefabPath); return; }
                    Debug.Log("[AssetLibraryHeroItems] " + prefabPath + " already uses a library model; left as is.");
                    return;
                }
                Bounds b = mf.sharedMesh.bounds; // root local space
                // long axis and the end farther from the grip (the head / blade tip)
                Vector3 size = b.size;
                int axis = size.x >= size.y && size.x >= size.z ? 0 : (size.y >= size.z ? 1 : 2);
                Vector3 dir = Vector3.zero;
                float far = Mathf.Abs(b.max[axis]) >= Mathf.Abs(b.min[axis]) ? 1f : -1f;
                if (headIsWider)
                {
                    // a staff's head (orb, crook) is wider than its foot: compare the outer fifths
                    float wMax = 0f, wMin = 0f, cut = size[axis] * 0.2f;
                    foreach (Vector3 v in mf.sharedMesh.vertices)
                    {
                        Vector3 off = v - b.center; off[axis] = 0f;
                        if (v[axis] > b.max[axis] - cut) wMax = Mathf.Max(wMax, off.magnitude);
                        if (v[axis] < b.min[axis] + cut) wMin = Mathf.Max(wMin, off.magnitude);
                    }
                    far = wMax >= wMin ? 1f : -1f;
                }
                dir[axis] = far;
                float oldLength = size[axis];

                Object.DestroyImmediate(mr);
                Object.DestroyImmediate(mf);

                var asset = AssetDatabase.LoadAssetAtPath<GameObject>(libraryPrefab);
                var model = (GameObject)PrefabUtility.InstantiatePrefab(asset, root.transform);
                model.name = "Model";
                model.transform.localPosition = Vector3.zero;
                // library models point their head / blade along +Y; keep the flat of the blade in the old mesh's thin plane
                Vector3 up = dir;
                Vector3 thin = Vector3.zero;
                int thinAxis = 0;
                for (int i = 1; i < 3; i++) if (size[i] < size[thinAxis]) thinAxis = i;
                if (thinAxis == axis) thinAxis = (axis + 1) % 3;
                thin[thinAxis] = 1f;
                model.transform.localRotation = Quaternion.LookRotation(thin, up);
                model.transform.localScale = Vector3.one;
                Bounds nb = LocalBounds(model, root.transform);
                float newLength = Vector3.Dot(nb.size, new Vector3(Mathf.Abs(dir.x), Mathf.Abs(dir.y), Mathf.Abs(dir.z)));
                model.transform.localScale = Vector3.one * (oldLength / Mathf.Max(0.001f, newLength));
                // span the same stretch of the hand axis as the old mesh (so the grip stays where the hand holds it)
                nb = LocalBounds(model, root.transform);
                Vector3 shift = Vector3.zero;
                shift[axis] = b.min[axis] - nb.min[axis];
                model.transform.localPosition = shift;
                PrefabUtility.SaveAsPrefabAsset(root, prefabPath);
                Debug.Log($"[AssetLibraryHeroItems] {prefabPath}: axis {axis} dir {dir} length {oldLength:F3} (library {newLength:F3}).");
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
        }

        private static void SwapPickup(string prefabPath, string libraryPrefab, float height)
        {
            GameObject root = PrefabUtility.LoadPrefabContents(prefabPath);
            try
            {
                Transform visual = root.transform.Find("Visual");
                if (visual == null) { Debug.LogError("[AssetLibraryHeroItems] No Visual in " + prefabPath); return; }
                Transform old = visual.Find("Model");
                if (old != null) Object.DestroyImmediate(old.gameObject);
                var asset = AssetDatabase.LoadAssetAtPath<GameObject>(libraryPrefab);
                var model = (GameObject)PrefabUtility.InstantiatePrefab(asset, visual);
                model.name = "Model";
                model.transform.localPosition = Vector3.zero;
                model.transform.localRotation = Quaternion.identity;
                model.transform.localScale = Vector3.one;
                Bounds b = LocalBounds(model, visual);
                float s = height / Mathf.Max(0.01f, b.size.y);
                model.transform.localScale = Vector3.one * s;
                model.transform.localPosition = new Vector3(0f, -b.min.y * s, 0f);
                PrefabUtility.SaveAsPrefabAsset(root, prefabPath);
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
        }

        /// <summary>Bounds of the mesh vertices of <paramref name="go"/> in <paramref name="space"/>'s local frame.</summary>
        private static Bounds LocalBounds(GameObject go, Transform space)
        {
            bool has = false;
            Bounds b = new Bounds();
            foreach (MeshFilter f in go.GetComponentsInChildren<MeshFilter>())
            {
                if (f.sharedMesh == null) continue;
                Matrix4x4 m = space.worldToLocalMatrix * f.transform.localToWorldMatrix;
                Bounds mb = f.sharedMesh.bounds;
                for (int i = 0; i < 8; i++)
                {
                    Vector3 c = mb.center + Vector3.Scale(mb.extents, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));
                    Vector3 p = m.MultiplyPoint3x4(c);
                    if (!has) { b = new Bounds(p, Vector3.zero); has = true; } else b.Encapsulate(p);
                }
            }
            return b;
        }
    }
}
