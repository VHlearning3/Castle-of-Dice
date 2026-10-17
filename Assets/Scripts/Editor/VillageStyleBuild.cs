using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace CastleOfTheD20.Editor
{
    // Village-style pass (2026-10-18): cuts tileable swatches out of the LowPolyVillageAll pack's
    // hand-painted textures and puts them on Claude-made prop materials through the
    // "CastleOfDice/Village Triplanar" shader. The pack's own files are only read.
    // Batch only: -executeMethod CastleOfTheD20.Editor.VillageStyleBuild.Run
    public static class VillageStyleBuild
    {
        const string Pack = "Assets/LowPolyVillageAll/Textures Summer/";
        const string OutDir = "Assets/Materials/VillageStyle/Textures/";
        const string ShaderName = "CastleOfDice/Village Triplanar";
        const int Size = 512;

        // A square crop of a pack texture, in pixels from the image's top-left corner.
        struct Crop
        {
            public string file; public int x, y, size;
            public Crop(string f, int x, int y, int s) { file = f; this.x = x; this.y = y; size = s; }
        }

        static readonly Crop WoodGrain = new Crop(Pack + "Hammer_anvil_texture.PNG", 30, 400, 640);
        static readonly Crop Iron = new Crop(Pack + "Hammer_anvil_texture.PNG", 40, 1300, 700);
        static readonly Crop Plaster = new Crop(Pack + "Tavern_texture.PNG", 745, 1255, 420);
        static readonly Crop AwningBlue = new Crop(Pack + "Awning_texture.PNG", 135, 40, 130);
        static readonly Crop AwningCream = new Crop(Pack + "Awning_texture.PNG", 290, 40, 150);
        static readonly Crop Ground = new Crop("Assets/LowPolyVillageAll/Grass/Textures/Summer_textures/Ground_1.PNG", 0, 0, 0);

        public static void Run()
        {
            Directory.CreateDirectory(OutDir);
            var cache = new Dictionary<string, Texture2D>();

            var wood = Tileable(Read(WoodGrain, cache));
            var iron = Tileable(Read(Iron, cache));
            var plaster = Tileable(Read(Plaster, cache));
            var ground = Read(Ground, cache); // already tileable
            Color blue = Mean(Read(AwningBlue, cache));
            Color cream = Mean(Read(AwningCream, cache));

            Save("VS_Wood", wood);
            Save("VS_Iron", iron);
            Save("VS_Gold", Recolor(iron, new Color(0.84f, 0.64f, 0.24f), 1.3f));
            Save("VS_ClothBlue", Recolor(plaster, new Color(0.2f, 0.33f, 0.54f), 0.55f));
            Save("VS_ClothCream", Recolor(plaster, cream * 1.25f, 0.55f));
            Save("VS_ClothRed", Recolor(plaster, new Color(0.66f, 0.2f, 0.16f), 0.55f));
            Save("VS_ClothCanvas", Recolor(plaster, new Color(0.82f, 0.72f, 0.55f), 0.55f));
            Save("VS_ClothPurple", Recolor(plaster, new Color(0.42f, 0.22f, 0.5f), 0.55f));
            Save("VS_Burlap", Recolor(wood, new Color(0.72f, 0.6f, 0.42f), 0.6f));
            Save("VS_Straw", Recolor(wood, new Color(0.88f, 0.72f, 0.36f), 1.1f));
            Save("VS_Soil", Recolor(ground, new Color(0.36f, 0.25f, 0.16f), 1.2f));
            Save("VS_PaintOrange", Recolor(plaster, new Color(0.88f, 0.47f, 0.16f), 0.7f));
            Save("VS_PaintRed", Recolor(plaster, new Color(0.74f, 0.18f, 0.14f), 0.7f));
            Save("VS_PaintCabbage", Recolor(plaster, new Color(0.52f, 0.72f, 0.34f), 0.7f));
            Save("VS_PaintLeaf", Recolor(plaster, new Color(0.3f, 0.55f, 0.2f), 0.7f));
            AssetDatabase.Refresh();

            // material -> texture, tint, metres per repeat, grain on long side, smoothness
            Apply("Village/M_Village_Wood", "VS_Wood", Color.white, 0.9f, true, 0.08f);
            Apply("Village/M_Village_WoodDark", "VS_Wood", new Color(0.66f, 0.52f, 0.42f), 0.9f, true, 0.08f);
            Apply("Village/M_Village_Metal", "VS_Iron", Color.white, 0.6f, false, 0.35f);
            Apply("Village/M_Village_Gold", "VS_Gold", Color.white, 0.5f, false, 0.45f);
            Apply("Village/M_Village_StripeBlue", "VS_ClothBlue", Color.white, 1.4f, false, 0.05f);
            Apply("Village/M_Village_StripeWhite", "VS_ClothCream", Color.white, 1.4f, false, 0.05f);
            Apply("Village/M_Village_StripeRed", "VS_ClothRed", Color.white, 1.4f, false, 0.05f);
            Apply("Village/M_Village_Canvas", "VS_ClothCanvas", Color.white, 1.4f, false, 0.05f);
            Apply("Village/M_Village_BannerPurple", "VS_ClothPurple", Color.white, 1.2f, false, 0.05f);
            Apply("Village/M_Village_Sack", "VS_Burlap", Color.white, 0.5f, true, 0.02f);
            Apply("Village/M_Village_Hay", "VS_Straw", Color.white, 0.7f, true, 0.02f);
            Apply("Village/M_Village_Wheat", "VS_Straw", new Color(1.04f, 1.04f, 0.98f), 0.4f, true, 0.02f);
            Apply("Village/M_Village_Soil", "VS_Soil", Color.white, 2.5f, false, 0.02f);
            Apply("Village/M_Village_Pumpkin", "VS_PaintOrange", Color.white, 0.6f, false, 0.2f);
            Apply("Village/M_Village_Apple", "VS_PaintRed", Color.white, 0.4f, false, 0.25f);
            Apply("Village/M_Village_Cabbage", "VS_PaintCabbage", Color.white, 0.6f, false, 0.1f);
            Apply("Village/M_Village_LeafGreen", "VS_PaintLeaf", Color.white, 0.5f, false, 0.1f);
            AssetDatabase.SaveAssets();
        }

        // ---- materials ----

        static void Apply(string mat, string tex, Color tint, float tile, bool grain, float smooth)
        {
            var m = AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/" + mat + ".mat");
            if (!m) { Debug.LogError("VillageStyle: missing material " + mat); return; }
            var t = AssetDatabase.LoadAssetAtPath<Texture2D>(OutDir + tex + ".png");
            m.shader = Shader.Find(ShaderName);
            m.SetTexture("_BaseMap", t);
            m.SetColor("_BaseColor", tint);
            m.SetFloat("_TileSize", tile);
            m.SetFloat("_GrainFollowsLength", grain ? 1f : 0f);
            m.SetFloat("_Smoothness", smooth);
            EditorUtility.SetDirty(m);
        }

        // ---- pixels (row 0 = top) ----

        class Img { public int n; public Color[] p; public Img(int n) { this.n = n; p = new Color[n * n]; } }

        static Img Read(Crop c, Dictionary<string, Texture2D> cache)
        {
            if (!cache.TryGetValue(c.file, out var src))
            {
                src = new Texture2D(2, 2, TextureFormat.RGBA32, false);
                src.LoadImage(File.ReadAllBytes(c.file));
                cache[c.file] = src;
            }
            int s = c.size > 0 ? c.size : Mathf.Min(src.width, src.height);
            var img = new Img(Size);
            for (int y = 0; y < Size; y++)
            for (int x = 0; x < Size; x++)
            {
                float u = (c.x + (x + 0.5f) * s / Size) / src.width;
                float v = 1f - (c.y + (y + 0.5f) * s / Size) / src.height;
                img.p[y * Size + x] = src.GetPixelBilinear(u, v);
            }
            return img;
        }

        // Cross-fade with a half-shifted copy so the edges wrap without a seam.
        static Img Tileable(Img a)
        {
            int n = a.n, h = n / 2;
            var o = new Img(n);
            for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                float fx = Mathf.Clamp01(Mathf.Min(x, n - 1 - x) / (n * 0.22f));
                float fy = Mathf.Clamp01(Mathf.Min(y, n - 1 - y) / (n * 0.22f));
                float w = Mathf.SmoothStep(0, 1, fx) * Mathf.SmoothStep(0, 1, fy);
                Color s = a.p[((y + h) % n) * n + (x + h) % n];
                o.p[y * n + x] = Color.Lerp(s, a.p[y * n + x], w);
            }
            return o;
        }

        static Color Mean(Img a)
        {
            Color m = Color.clear;
            foreach (var c in a.p) m += c;
            m /= a.p.Length; m.a = 1;
            return m;
        }

        // Keep the brush strokes (luminance around its mean), swap in a new colour.
        static Img Recolor(Img a, Color target, float contrast)
        {
            float mean = 0;
            foreach (var c in a.p) mean += c.grayscale;
            mean /= a.p.Length;
            var o = new Img(a.n);
            for (int i = 0; i < a.p.Length; i++)
            {
                float k = 1f + contrast * (a.p[i].grayscale / mean - 1f);
                var c = target * k; c.a = 1;
                o.p[i] = c;
            }
            return o;
        }

        static void Save(string name, Img a)
        {
            var t = new Texture2D(a.n, a.n, TextureFormat.RGB24, false);
            var px = new Color[a.p.Length];
            for (int y = 0; y < a.n; y++)
            for (int x = 0; x < a.n; x++)
                px[(a.n - 1 - y) * a.n + x] = a.p[y * a.n + x];
            t.SetPixels(px);
            t.Apply();
            string path = OutDir + name + ".png";
            File.WriteAllBytes(path, t.EncodeToPNG());
            Object.DestroyImmediate(t);
            AssetDatabase.ImportAsset(path);
            var imp = (TextureImporter)AssetImporter.GetAtPath(path);
            imp.wrapMode = TextureWrapMode.Repeat;
            imp.anisoLevel = 2;
            imp.maxTextureSize = 512;
            imp.mipmapEnabled = true;
            imp.SaveAndReimport();
        }
    }
}
