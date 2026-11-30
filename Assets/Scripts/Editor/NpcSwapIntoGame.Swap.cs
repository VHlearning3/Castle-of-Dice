using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace CastleOfTheD20.Editor
{
    public static partial class NpcSwapIntoGame
    {
        const string NV = "Assets/PREFABS/Characters/NPC_UBC/";
        static string NpcPrefab(string npc) => NpcImportSetup.Root + "/" + npc + "/NPC_" + npc + ".prefab";

        /// <summary>World bounds from the real vertices (baked skin in the current pose), ignoring particles and
        /// AssetLibrary props; Renderer.bounds of skinned meshes is unreliable outside play mode.</summary>
        static Bounds RendBounds(GameObject go)
        {
            bool any = false; Bounds b = new Bounds(go.transform.position, Vector3.zero);
            var tmp = new Mesh();
            foreach (var r in go.GetComponentsInChildren<Renderer>(true))
            {
                if (r is ParticleSystemRenderer || r is TrailRenderer || r is LineRenderer) continue;
                var src = PrefabUtility.GetCorrespondingObjectFromOriginalSource(r.gameObject);
                if (src && AssetDatabase.GetAssetPath(src).Contains("/AssetLibrary/")) continue;
                Vector3[] vs; Matrix4x4 m;
                if (r is SkinnedMeshRenderer smr && smr.sharedMesh)
                {
                    smr.BakeMesh(tmp, true); vs = tmp.vertices;
                    m = Matrix4x4.TRS(smr.transform.position, smr.transform.rotation, Vector3.one);
                }
                else
                {
                    var mf = r.GetComponent<MeshFilter>(); if (mf == null || mf.sharedMesh == null) continue;
                    vs = mf.sharedMesh.vertices; m = r.transform.localToWorldMatrix;
                }
                foreach (var v in vs)
                {
                    var w = m.MultiplyPoint3x4(v);
                    if (!any) { b = new Bounds(w, Vector3.zero); any = true; } else b.Encapsulate(w);
                }
            }
            Object.DestroyImmediate(tmp);
            return b;
        }

        /// <summary>NPC model under parent: targetH tall, feet at feetY (world), centred on the parent.</summary>
        static GameObject PlaceModel(Transform parent, string npc, float targetH, float feetY)
        {
            var go = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(NpcPrefab(npc)), parent);
            go.name = "Model";
            go.transform.localRotation = Quaternion.identity; go.transform.localPosition = Vector3.zero; go.transform.localScale = Vector3.one;
            Bounds b = RendBounds(go);
            float s = b.size.y > 0.01f ? targetH / b.size.y : 1f;
            go.transform.localScale = Vector3.one * s;
            b = RendBounds(go);
            go.transform.position += Vector3.up * (feetY - b.min.y);
            return go;
        }

        static void ClearChildren(Transform t) { for (int i = t.childCount - 1; i >= 0; i--) Object.DestroyImmediate(t.GetChild(i).gameObject); }

        /// <summary>Replace the model inside an existing Visual_* prefab (GUID kept, so every scene follows).</summary>
        static float SwapPrefab(string visualPath, string npc, float heightScale = 1f)
        {
            var root = PrefabUtility.LoadPrefabContents(visualPath);
            try
            {
                Bounds ob = RendBounds(root); float h = ob.size.y;
                foreach (var anim in root.GetComponents<Animator>()) Object.DestroyImmediate(anim);
                ClearChildren(root.transform);
                PlaceModel(root.transform, npc, h * heightScale, ob.min.y);
                PrefabUtility.SaveAsPrefabAsset(root, visualPath);
                Debug.Log($"[NpcSwap] {Path.GetFileName(visualPath)} -> {npc}, height {h:F2} x{heightScale}");
                return h;
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
        }

        static string MakeVisual(string npc)
        {
            Directory.CreateDirectory(NV);
            string path = NV + "Visual_" + npc + ".prefab";
            var root = new GameObject("Visual_" + npc);
            try
            {
                var m = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(NpcPrefab(npc)), root.transform);
                m.name = "Model";
                PrefabUtility.SaveAsPrefabAsset(root, path);
            }
            finally { Object.DestroyImmediate(root); }
            return path;
        }

        /// <summary>Swap a scene object's "Visuals" child for an instance of a new visual prefab of the given height.</summary>
        static void SwapSceneVisual(Transform visuals, string newVisual, float targetH)
        {
            Bounds ob = RendBounds(visuals.gameObject);
            Transform parent = visuals.parent; int idx = visuals.GetSiblingIndex();
            Vector3 lp = visuals.localPosition; Quaternion lr = visuals.localRotation; bool active = visuals.gameObject.activeSelf;
            var nv = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(newVisual), parent);
            nv.name = "Visuals"; nv.transform.SetSiblingIndex(idx);
            nv.transform.localPosition = lp; nv.transform.localRotation = lr; nv.transform.localScale = Vector3.one;
            Bounds nb = RendBounds(nv);
            float s = nb.size.y > 0.01f ? targetH / nb.size.y : 1f;
            nv.transform.localScale = Vector3.one * s;
            nb = RendBounds(nv);
            nv.transform.position += Vector3.up * (ob.min.y - nb.min.y);
            nv.SetActive(active);
            Object.DestroyImmediate(visuals.gameObject);
        }

        static void SwapSceneModelInside(Transform visuals, string npc, float targetH)
        {
            Bounds ob = RendBounds(visuals.gameObject);
            foreach (var anim in visuals.GetComponents<Animator>()) Object.DestroyImmediate(anim);
            ClearChildren(visuals);
            PlaceModel(visuals, npc, targetH, ob.min.y);
        }

        public static void Swap()
        {
            AssetDatabase.Refresh();
            // 1) shared visuals: model replaced inside, GUID kept
            float cultH = SwapPrefab(V + "Visual_Enemy_Cultist.prefab", "Cultist");
            SwapPrefab(V + "Visual_Boss_Malakor.prefab", "ShadowWitch");
            SwapPrefab(V + "Visual_NPC_Pip_Ghost.prefab", "Pip");
            SwapPrefab(V + "Visual_NPC_Aldric_Ghost.prefab", "SirAldric", 0.72f);   // old ghost was 3.15 tall with its raised sword and tails
            SwapPrefab(VN + "Visual_Casimir.prefab", "Casimir");
            SwapPrefab(VN + "Visual_MotherHollow.prefab", "MotherHollow");
            SwapPrefab(VN + "Visual_Mummy.prefab", "Aldous");
            // Visual_Pumpkin_Grin / _Witch stay pumpkins (the Undercroft lantern shelves use Grin); the fighters get new visuals.
            string reaper = MakeVisual("HollowReaper"), acolyte = MakeVisual("LanternAcolyte"),
                   gourd = MakeVisual("Gourdling"), brute = MakeVisual("PumpkinBrute");
            AssetDatabase.SaveAssets();
            Debug.Log($"[NpcSwap] cultist height {cultH:F2}");
            // 2) scenes
            foreach (var sp in Scenes.Select(ScenePath).Where(p => p != null))
            {
                var scene = EditorSceneManager.OpenScene(sp, OpenSceneMode.Single);
                int n = 0;
                var all = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<Transform>(true)).ToList();
                foreach (var t in all)
                {
                    if (t == null || t.name != "Visuals" || t.parent == null) continue;
                    string owner = t.parent.name;
                    var src = PrefabUtility.GetCorrespondingObjectFromSource(t.gameObject);
                    string srcPath = src ? AssetDatabase.GetAssetPath(src) : "";
                    float oldH = RendBounds(t.gameObject).size.y;
                    if (srcPath.EndsWith("Visual_Enemy_Cultist.prefab") && owner.Contains("Reaper")) { SwapSceneVisual(t, reaper, oldH); n++; }
                    else if (srcPath.EndsWith("Visual_Enemy_Cultist.prefab") && owner.Contains("Acolyte")) { SwapSceneVisual(t, acolyte, oldH); n++; }
                    else if (srcPath.EndsWith("Visual_Pumpkin_Grin.prefab") && owner.Contains("Gourdling")) { SwapSceneVisual(t, gourd, 1.30f); n++; }
                    else if (srcPath.EndsWith("Visual_Pumpkin_Witch.prefab") && owner.Contains("PumpkinBrute")) { SwapSceneVisual(t, brute, 2.70f); n++; }
                    else if (!src && owner == "Pip_The_Peddler") { SwapSceneModelInside(t, "Pip", 1.75f); n++; }
                    else if (!src && owner == "Ghost_Of_Sir_Aldric") { SwapSceneModelInside(t, "SirAldric", 2.30f); n++; }
                    else continue;
                    Debug.Log($"[NpcSwap]   {owner} (old height {oldH:F2})");
                }
                if (n > 0) { EditorSceneManager.MarkSceneDirty(scene); EditorSceneManager.SaveScene(scene); }
                Debug.Log($"[NpcSwap] {Path.GetFileName(sp)}: {n} visual(s) swapped");
            }
            AssetDatabase.SaveAssets();
            Debug.Log("[NpcSwap] done");
        }
    }
}
