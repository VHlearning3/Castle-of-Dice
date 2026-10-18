using UnityEditor;
using UnityEngine;

namespace CastleOfTheD20.Editor
{
    // Village-style pass, characters: the colour textures baked by BlenderSources/VillageStyle_PaintCharacter.py
    // (painted occlusion, lighter tops, caught edges) replace the Tripo textures on the character materials.
    // The originals stay in place; a missing painted texture leaves its material alone.
    public static partial class VillageStyleBuild
    {
        const string CharacterDir = "Assets/Materials/VillageStyle/Characters/";

        static readonly (string mat, string painted, float smooth, float metallic)[] PaintedCharacters =
        {
            ("Assets/Characters/Materials/M_PlayerKnight", "VS_Knight_Painted", 0.2f, 0.1f),
            ("Assets/Characters/Materials/M_Enemy_Zombie", "VS_Zombie_Painted", 0.05f, 0f),
        };

        static void ApplyPaintedCharacters(System.Text.StringBuilder log)
        {
            foreach (var c in PaintedCharacters)
            {
                string path = CharacterDir + c.painted + ".png";
                var imp = AssetImporter.GetAtPath(path) as TextureImporter;
                if (imp == null) continue;
                if (imp.maxTextureSize != 2048 || !imp.mipmapEnabled)
                {
                    imp.maxTextureSize = 2048;
                    imp.mipmapEnabled = true;
                    imp.SaveAndReimport();
                }
                var m = AssetDatabase.LoadAssetAtPath<Material>(c.mat + ".mat");
                if (!m) { Debug.LogError("VillageStyle: missing material " + c.mat); continue; }
                var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
                foreach (var prop in new[] { "_BaseMap", "_MainTex" })
                    if (m.HasProperty(prop)) m.SetTexture(prop, tex);
                m.SetFloat("_Smoothness", c.smooth);
                m.SetFloat("_Metallic", c.metallic);
                EditorUtility.SetDirty(m);
                log.AppendLine(c.mat + " painted texture " + c.painted);
            }
        }
    }
}
