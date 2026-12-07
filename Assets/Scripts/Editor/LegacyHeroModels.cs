using System.Collections.Generic;
using CastleOfTheD20.DevTools;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace CastleOfTheD20.Editor
{
    /// <summary>
    /// One-off helper for the "Heroes: old vs new" row of the animation test bench.
    /// Assets/Art/_Legacy/Heroes holds the hero models as they were before the December 2026 remodels,
    /// copied from git history with fresh GUIDs (so replacing a model in place never touches them).
    /// <see cref="Extract"/> cuts each hero's model child out of a remapped PlayerHero snapshot
    /// (_PlayerHero_Snapshot.prefab, taken just before that hero's remodel) into its own Legacy_*.prefab and then deletes the snapshot.
    /// Nothing here is in Build Settings or Resources, so none of it reaches the WebGL build.
    /// Batch: -executeMethod CastleOfTheD20.Editor.LegacyHeroModels.Extract
    /// </summary>
    public static class LegacyHeroModels
    {
        public const string Folder = "Assets/Art/_Legacy/Heroes";
        private const string SnapshotPath = Folder + "/_PlayerHero_Snapshot.prefab";

        /// <summary>PlayerHero child name -> legacy prefab name.</summary>
        public static readonly string[,] Models =
        {
            { "Mage_Model", "Legacy_Elisa" },
            { "Pirate_Model", "Legacy_Bram" },
            { "Ranger_Model", "Legacy_Kestrel" },
            { "Bard_Model", "Legacy_Fennick" },
            { "Cleric_Model", "Legacy_Maren" },
            { "Druid_Model", "Legacy_Wren" },
            { "Barbarian_Model", "Legacy_Grisa" },
            { "Warlock_Model", "Legacy_Vesper" },
        };

        public static void Extract()
        {
            AssetDatabase.Refresh();
            GameObject snapshot = AssetDatabase.LoadAssetAtPath<GameObject>(SnapshotPath);
            if (snapshot == null)
            {
                Debug.LogError("[LegacyHeroModels] No snapshot at " + SnapshotPath);
                return;
            }

            for (int i = 0; i < Models.GetLength(0); i++)
            {
                string child = Models[i, 0];
                string outPath = Folder + "/" + Models[i, 1] + ".prefab";
                // A legacy prefab is frozen once made: a later snapshot would already hold the remodels
                if (AssetDatabase.LoadAssetAtPath<GameObject>(outPath) != null)
                {
                    Debug.Log($"[LegacyHeroModels] {outPath} exists, kept.");
                    continue;
                }
                GameObject root = (GameObject)PrefabUtility.InstantiatePrefab(snapshot);
                PrefabUtility.UnpackPrefabInstance(root, PrefabUnpackMode.OutermostRoot, InteractionMode.AutomatedAction);
                Transform model = FindDeep(root.transform, child);
                if (model == null)
                {
                    Debug.LogError($"[LegacyHeroModels] {child} not found in the snapshot.");
                    Object.DestroyImmediate(root);
                    continue;
                }
                model.SetParent(null, true);
                // The snapshot's root sat away from the origin; the bench places each model at its station
                model.position = Vector3.zero;
                model.gameObject.SetActive(true);
                model.name = Models[i, 1];
                PrefabUtility.SaveAsPrefabAsset(model.gameObject, outPath, out bool ok);
                Debug.Log($"[LegacyHeroModels] {child} -> {outPath} ({(ok ? "ok" : "FAILED")})");
                Object.DestroyImmediate(model.gameObject);
                Object.DestroyImmediate(root);
            }

            AssetDatabase.DeleteAsset(SnapshotPath);
            AssetDatabase.SaveAssets();
        }

        /// <summary>
        /// Writes only the "Heroes: old vs new" entries into the existing AnimationTest scene's bench
        /// (after the Heroes entries), leaving every other entry, the camera, light and ground untouched.
        /// Batch: -executeMethod CastleOfTheD20.Editor.LegacyHeroModels.AddCompareRow
        /// </summary>
        public static void AddCompareRow()
        {
            Scene scene = EditorSceneManager.OpenScene(AnimationTestSceneBuilder.ScenePath, OpenSceneMode.Single);
            AnimationTestBench bench = Object.FindFirstObjectByType<AnimationTestBench>();
            if (bench == null)
            {
                Debug.LogError("[LegacyHeroModels] No AnimationTestBench in " + AnimationTestSceneBuilder.ScenePath);
                return;
            }

            AnimationTestBench.Entry[] compare = AnimationTestSceneBuilder.BuildEntries(AnimationTestBench.CompareGroup);
            List<AnimationTestBench.Entry> list = new List<AnimationTestBench.Entry>();
            int insertAt = 0;
            foreach (AnimationTestBench.Entry e in bench.entries)
            {
                if (e == null || e.group == AnimationTestBench.CompareGroup) continue;
                list.Add(e);
                if (e.group == "Heroes") insertAt = list.Count;
            }
            list.InsertRange(insertAt, compare);
            bench.entries = list.ToArray();

            EditorUtility.SetDirty(bench);
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Debug.Log($"[LegacyHeroModels] Bench now has {bench.entries.Length} entries ({compare.Length} in '{AnimationTestBench.CompareGroup}').");
        }

        private static Transform FindDeep(Transform parent, string name)
        {
            if (parent.name == name) return parent;
            for (int i = 0; i < parent.childCount; i++)
            {
                Transform found = FindDeep(parent.GetChild(i), name);
                if (found != null) return found;
            }
            return null;
        }
    }
}
