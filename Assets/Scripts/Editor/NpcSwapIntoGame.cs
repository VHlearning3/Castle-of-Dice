using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using CastleOfTheD20.Combat;

namespace CastleOfTheD20.Editor
{
    /// <summary>
    /// Puts the new UBC NPC models (NpcImportSetup, Assets/Characters/NPC_UBC) into the game.
    /// Report: lists every place an old model is used. Swap: replaces the model inside the existing Visual_* prefabs
    /// (keeps the prefab GUIDs, so scenes follow) and points the Vargrave cultist variants to their own visuals.
    /// Batch: -executeMethod CastleOfTheD20.Editor.NpcSwapIntoGame.Report | .Swap
    /// </summary>
    public static partial class NpcSwapIntoGame
    {
        const string V = "Assets/PREFABS/Characters/";
        const string VN = "Assets/PREFABS/Characters/NewZones/";

        // old visual prefab -> new NPC (NpcImportSetup entry name)
        public static readonly (string visual, string npc)[] Swaps =
        {
            (V + "Visual_Enemy_Cultist.prefab", "Cultist"),
            (V + "Visual_Boss_Malakor.prefab", "ShadowWitch"),
            (V + "Visual_NPC_Pip_Ghost.prefab", "Pip"),
            (V + "Visual_NPC_Aldric_Ghost.prefab", "SirAldric"),
            (VN + "Visual_Casimir.prefab", "Casimir"),
            (VN + "Visual_MotherHollow.prefab", "MotherHollow"),
            (VN + "Visual_Mummy.prefab", "Aldous"),
            (VN + "Visual_Pumpkin_Grin.prefab", "Gourdling"),
            (VN + "Visual_Pumpkin_Witch.prefab", "PumpkinBrute"),
        };

        static readonly string[] Scenes =
        {
            "Assets/Scenes/Zone_2_ForestPath.unity", "Assets/Scenes/Zone_4_Library.unity", "Assets/Scenes/Zone_5_CastleHall.unity",
            "Assets/Scenes/Zone_8_BlackfenMarsh.unity", "Assets/Scenes/Zone_9_VargraveManor.unity", "Assets/Scenes/Zone_10_ElowensTower.unity",
            "Assets/Scenes/Zone_11_VargraveUndercroft.unity", "Assets/Scenes/Skull_Cave_Entrance_area.unity",
        };

        static string ScenePath(string s) => File.Exists(s) ? s : AssetDatabase.FindAssets(Path.GetFileNameWithoutExtension(s) + " t:Scene")
            .Select(AssetDatabase.GUIDToAssetPath).FirstOrDefault(p => Path.GetFileName(p) == Path.GetFileName(s));

        static string Path_(Transform t) { var sb = new StringBuilder(t.name); while (t.parent) { t = t.parent; sb.Insert(0, t.name + "/"); } return sb.ToString(); }

        static Mesh MeshOf(Renderer r)
        {
            if (r is SkinnedMeshRenderer s) return s.sharedMesh;
            var mf = r.GetComponent<MeshFilter>(); return mf != null ? mf.sharedMesh : null;
        }

        static HashSet<string> OldModelPaths()
        {
            var set = new HashSet<string>();
            foreach (var (visual, _) in Swaps)
            {
                var go = AssetDatabase.LoadAssetAtPath<GameObject>(visual); if (!go) continue;
                foreach (var r in go.GetComponentsInChildren<Renderer>(true))
                {
                    Mesh m = MeshOf(r);
                    if (m) set.Add(AssetDatabase.GetAssetPath(m));
                }
            }
            return set;
        }

        public static void Report()
        {
            var old = OldModelPaths();
            var sb = new StringBuilder("[NpcSwap] old model files: " + string.Join(", ", old) + "\n");
            foreach (var sp in Scenes.Select(ScenePath).Where(p => p != null))
            {
                var scene = EditorSceneManager.OpenScene(sp, OpenSceneMode.Single);
                foreach (var root in scene.GetRootGameObjects())
                    foreach (var r in root.GetComponentsInChildren<Renderer>(true))
                    {
                        Mesh m = MeshOf(r);
                        if (!m || !old.Contains(AssetDatabase.GetAssetPath(m))) continue;
                        var inst = PrefabUtility.GetOutermostPrefabInstanceRoot(r.gameObject);
                        var nearest = PrefabUtility.GetNearestPrefabInstanceRoot(r.gameObject);
                        var unit = r.GetComponentInParent<CombatUnit>();
                        sb.AppendLine($"{Path.GetFileNameWithoutExtension(sp)} | {Path_(r.transform)} | mesh {Path.GetFileName(AssetDatabase.GetAssetPath(m))} | " +
                                      $"nearest prefab {(nearest ? AssetDatabase.GetAssetPath(PrefabUtility.GetCorrespondingObjectFromSource(nearest)) : "-")} | " +
                                      $"unit {(unit ? unit.UnitName : "-")}");
                    }
            }
            File.WriteAllText(@"D:\Unity\_shots\2026-11-30_npc\swap_report.txt", sb.ToString());
            Debug.Log(sb.ToString());
        }
    }
}
