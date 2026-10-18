using System.IO;
using UnityEditor;
using UnityEngine;

namespace CastleOfTheD20.Editor
{
    // Village-style pass: finer props modelled in BlenderSources/VillageStyle_CourtyardProps.py.
    // The Blender script writes one triangle list per material slot; they go into the existing mesh assets
    // (same asset, same slot order), so scenes and colliders that use those meshes pick them up untouched.
    public static partial class VillageStyleBuild
    {
        const string PropMeshSource = "ArtSources/VillageStyle/Meshes/";
        const string ZoneMeshDir = "Assets/Materials/Zones/Meshes/";

        [System.Serializable] class PropJson { public string name; public SubJson[] submeshes; }
        [System.Serializable] class SubJson { public string slot; public float[] positions, normals, uvs; }

        static void WritePropMeshes(System.Text.StringBuilder log)
        {
            foreach (var name in new[] { "Prop_CursedFountain", "Prop_Brazier" })
            {
                string src = PropMeshSource + name + ".json";
                var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(ZoneMeshDir + name + ".asset");
                if (!File.Exists(src) || !mesh) { Debug.LogError("VillageStyle: missing " + src + " or its mesh asset"); continue; }
                var data = JsonUtility.FromJson<PropJson>(File.ReadAllText(src));
                if (data.submeshes.Length != mesh.subMeshCount)
                {
                    Debug.LogError("VillageStyle: " + name + " has " + mesh.subMeshCount + " slots, the model " + data.submeshes.Length);
                    continue;
                }
                var verts = new System.Collections.Generic.List<Vector3>();
                var norms = new System.Collections.Generic.List<Vector3>();
                var uvs = new System.Collections.Generic.List<Vector2>();
                var tris = new int[data.submeshes.Length][];
                for (int s = 0; s < data.submeshes.Length; s++)
                {
                    var sm = data.submeshes[s];
                    int n = sm.positions.Length / 3;
                    tris[s] = new int[n];
                    for (int i = 0; i < n; i++)
                    {
                        tris[s][i] = verts.Count;
                        verts.Add(new Vector3(sm.positions[i * 3], sm.positions[i * 3 + 1], sm.positions[i * 3 + 2]));
                        norms.Add(new Vector3(sm.normals[i * 3], sm.normals[i * 3 + 1], sm.normals[i * 3 + 2]));
                        uvs.Add(new Vector2(sm.uvs[i * 2], sm.uvs[i * 2 + 1]));
                    }
                }
                mesh.Clear();
                mesh.indexFormat = verts.Count > 65000 ? UnityEngine.Rendering.IndexFormat.UInt32 : UnityEngine.Rendering.IndexFormat.UInt16;
                mesh.SetVertices(verts);
                mesh.SetNormals(norms);
                mesh.SetUVs(0, uvs);
                mesh.subMeshCount = tris.Length;
                for (int s = 0; s < tris.Length; s++) mesh.SetTriangles(tris[s], s);
                mesh.RecalculateBounds();
                mesh.RecalculateTangents();
                EditorUtility.SetDirty(mesh);
                log.AppendLine(name + " rebuilt: " + verts.Count / 3 + " triangles");
            }
        }
    }
}
