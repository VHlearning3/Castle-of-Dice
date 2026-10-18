using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace CastleOfTheD20.Editor
{
    // Village-style pass (2026-10-18): cuts tileable grey "detail" swatches out of the LowPolyVillageAll
    // pack's hand-painted textures and puts them on Claude-made materials through the
    // "CastleOfDice/Village Triplanar" shader (colour = material colour x detail). The pack's files are only read.
    // Batch only: -executeMethod CastleOfTheD20.Editor.VillageStyleBuild.Run
    public static partial class VillageStyleBuild
    {
        const string Pack = "Assets/LowPolyVillageAll/Textures Summer/";
        const string OutDir = "Assets/Materials/VillageStyle/Textures/";
        const string ShaderName = "CastleOfDice/Village Triplanar";
        const int Size = 512;

        enum D { Wood, Iron, Plaster, Brick, Floor, Ground, Crystal, Water, Lava, Glass }

        static readonly Dictionary<D, string> DetailFile = new Dictionary<D, string>
        {
            { D.Wood, "VS_Detail_Wood" }, { D.Iron, "VS_Detail_Iron" }, { D.Plaster, "VS_Detail_Plaster" },
            { D.Brick, "VS_Detail_Brick" }, { D.Floor, "VS_Detail_Floor" }, { D.Ground, "VS_Detail_Ground" },
            { D.Crystal, "VS_Detail_Crystal" }, { D.Water, "VS_Detail_Water" }, { D.Lava, "VS_Detail_Lava" },
            { D.Glass, "VS_Detail_Glass" },
        };

        // sRGB mean colour of each swatch before it was turned grey ("native" pack colour)
        static readonly Dictionary<D, Color> NativeColor = new Dictionary<D, Color>();

        static readonly Color Keep = new Color(-1, -1, -1, -1);
        static Color Native(D d, float r = 1, float g = 1, float b = 1) => new Color(r, g, b, -2 - (int)d);

        struct Entry
        {
            public string mat; public D detail; public Color color; public float tile, contrast, smooth; public bool grain, palette;
        }

        static readonly List<Entry> Entries = new List<Entry>();
        static void E(string mat, D d, Color color, float tile, bool grain, float contrast, float smooth = 0.08f)
            => Entries.Add(new Entry { mat = mat, detail = d, color = color, tile = tile, grain = grain, contrast = contrast, smooth = smooth });
        // palette models (Blender props with a colour-swatch texture on their UVs): keep the swatch, add the painted detail
        static void P(string mat, D d, float tile, bool grain, float contrast, float smooth = 0.15f)
            => Entries.Add(new Entry { mat = mat, detail = d, color = Keep, tile = tile, grain = grain, contrast = contrast, smooth = smooth, palette = true });

        // Templates for props built in code (VillageStyleMaterials.Make): Resources/VillageStyle/VS_Template_<Kind>
        const string TemplateDir = "Assets/Resources/VillageStyle/";
        static readonly (string kind, D detail, float tile, bool grain, float contrast, float smooth)[] Templates =
        {
            ("Wood", D.Wood, 0.6f, true, 1.1f, 0.1f), ("Iron", D.Iron, 0.4f, false, 1.2f, 0.4f), ("Plaster", D.Plaster, 0.6f, false, 0.6f, 0.05f),
            ("Brick", D.Brick, 3.2f, false, 1f, 0.1f), ("Floor", D.Floor, 2.4f, false, 1f, 0.1f),
        };

        static void DefineEntries()
        {
            Entries.Clear();
            // ---- Zone 1 village props (colours picked against the pack in pass 1) ----
            E("Village/M_Village_Wood", D.Wood, Native(D.Wood), 0.9f, true, 1f);
            E("Village/M_Village_WoodDark", D.Wood, Native(D.Wood, 0.66f, 0.52f, 0.42f), 0.9f, true, 1f);
            E("Village/M_Village_Metal", D.Iron, Native(D.Iron), 0.6f, false, 1f, 0.35f);
            E("Village/M_Village_Gold", D.Iron, new Color(0.84f, 0.64f, 0.24f), 0.5f, false, 1.3f, 0.45f);
            E("Village/M_Village_StripeBlue", D.Plaster, new Color(0.2f, 0.33f, 0.54f), 1.4f, false, 0.55f, 0.05f);
            E("Village/M_Village_StripeWhite", D.Plaster, new Color(0.72f, 0.67f, 0.6f), 1.4f, false, 0.55f, 0.05f);
            E("Village/M_Village_StripeRed", D.Plaster, new Color(0.66f, 0.2f, 0.16f), 1.4f, false, 0.55f, 0.05f);
            E("Village/M_Village_Canvas", D.Plaster, new Color(0.82f, 0.72f, 0.55f), 1.4f, false, 0.55f, 0.05f);
            E("Village/M_Village_BannerPurple", D.Plaster, new Color(0.42f, 0.22f, 0.5f), 1.2f, false, 0.55f, 0.05f);
            E("Village/M_Village_Sack", D.Wood, new Color(0.72f, 0.6f, 0.42f), 0.5f, true, 0.6f, 0.02f);
            E("Village/M_Village_Hay", D.Wood, new Color(0.88f, 0.72f, 0.36f), 0.7f, true, 1.1f, 0.02f);
            E("Village/M_Village_Wheat", D.Wood, new Color(0.92f, 0.75f, 0.36f), 0.4f, true, 1.1f, 0.02f);
            E("Village/M_Village_Soil", D.Ground, new Color(0.36f, 0.25f, 0.16f), 2.5f, false, 1.2f, 0.02f);
            E("Village/M_Village_Pumpkin", D.Plaster, new Color(0.88f, 0.47f, 0.16f), 0.6f, false, 0.7f, 0.2f);
            E("Village/M_Village_Apple", D.Plaster, new Color(0.74f, 0.18f, 0.14f), 0.4f, false, 0.7f, 0.25f);
            E("Village/M_Village_Cabbage", D.Plaster, new Color(0.52f, 0.72f, 0.34f), 0.6f, false, 0.7f, 0.1f);
            E("Village/M_Village_LeafGreen", D.Plaster, new Color(0.3f, 0.55f, 0.2f), 0.5f, false, 0.7f, 0.1f);

            // ---- wood (colour kept from each material) ----
            foreach (var m in new[] { "Zones/M_Zone_Wood", "Zones/M_Zone_WoodDark", "Doors/M_Door_Wood", "Doors/M_Door_WoodDark",
                "Doors/M_Door_Wood_Gloom", "Doors/M_Door_WoodDark_Gloom", "Graveyard/M_GY_Wood", "Graveyard/M_GY_WoodDark",
                "ThroneRoom/M_TR_ThroneWood", "ThroneRoom/M_TR_ThroneWoodDark", "ClassQuests/Crate_Wood", "ClassQuests/Crate_Planks",
                "ClassQuests/Lectern_Wood", "ClassQuests/Study_Wood" })
                E(m, D.Wood, Keep, 0.9f, true, 1.1f);
            E("Graveyard/M_GY_Bark", D.Wood, Keep, 0.6f, true, 1.4f, 0.02f);
            E("Zones/M_Zone_Charred", D.Wood, Keep, 0.8f, true, 1.4f, 0.02f);
            E("HallDecor/M_HD_Fur", D.Wood, Keep, 0.3f, true, 0.9f, 0.02f);
            E("HallDecor/M_HD_FurDark", D.Wood, Keep, 0.3f, true, 0.9f, 0.02f);
            E("HallDecor/M_HD_Straw", D.Wood, Keep, 0.5f, true, 1.1f, 0.02f);
            E("HallDecor/M_HD_Burlap", D.Wood, Keep, 0.5f, true, 0.6f, 0.02f);
            E("Zones/M_Zone_Hay", D.Wood, Keep, 0.7f, true, 1.1f, 0.02f);

            // ---- metal ----
            foreach (var m in new[] { "Zones/M_Zone_Iron", "Doors/M_Door_Iron", "Doors/M_Door_Iron_Gloom", "Graveyard/M_GY_Iron",
                "HallDecor/M_HD_Iron", "HallDecor/M_HD_Steel", "HallDecor/M_HD_Pewter", "ThroneRoom/M_TR_Iron", "Cellar/M_Cellar_Iron",
                "Vault/M_Vault_IronPlate", "Vault/M_Vault_IronDark", "ReviewContent/Vault_Iron", "ReviewContent/Trap_Plate" })
                E(m, D.Iron, Keep, 0.6f, false, 1.2f, 0.35f);
            foreach (var m in new[] { "Zones/M_Zone_Gold", "HallDecor/M_HD_Gold", "HallDecor/M_HD_Brass", "Library/M_LB_Brass",
                "ThroneRoom/M_TR_Gold", "Tower/M_Mirror_Gold", "Tower/M_Mirror_GoldDark", "Vault/M_Vault_Gold" })
                E(m, D.Iron, Keep, 0.5f, false, 1.3f, 0.45f);
            foreach (var m in new[] { "Courtyard/M_CY_Slate", "Doors/M_Stair_Roof", "Graveyard/M_GY_Roof" })
                E(m, D.Floor, Keep, 1.6f, false, 0.9f, 0.1f);

            // ---- cloth, paper, books, food ----
            foreach (var m in new[] { "Zones/M_Zone_BannerBlue", "Zones/M_Zone_BannerGold", "Zones/M_Zone_BannerPurple",
                "Zones/M_Zone_CarpetRed", "Zones/M_Zone_CarpetTrim", "Zones/M_Zone_CarpetDark", "Zones/M_Zone_Cloth",
                "HallDecor/M_HD_ClothBlue", "HallDecor/M_HD_Linen", "HallDecor/M_HD_VelvetRed", "HallDecor/M_HD_VelvetGreen",
                "HallDecor/M_HD_RopeRed", "HallDecor/M_HD_Leather", "ThroneRoom/M_TR_BannerRed", "ThroneRoom/M_TR_Velvet",
                "Tower/M_Mirror_Carpet", "Tower/M_Mirror_CarpetHem", "Graveyard/M_GY_Lining", "Vault/M_Vault_ShieldBlue" })
                E(m, D.Plaster, Keep, 1.2f, false, 0.6f, 0.05f);
            foreach (var m in new[] { "Zones/M_Zone_BookBlue", "Zones/M_Zone_BookGreen", "Zones/M_Zone_BookPurple", "Zones/M_Zone_BookRed",
                "Zones/M_Zone_BookTan", "HallDecor/M_HD_Book_Blue", "HallDecor/M_HD_Book_Brown", "HallDecor/M_HD_Book_Green",
                "HallDecor/M_HD_Book_Purple", "HallDecor/M_HD_Book_Red", "HallDecor/M_HD_Book_Tan" })
                E(m, D.Plaster, Keep, 0.35f, false, 0.6f, 0.1f);
            foreach (var m in new[] { "Zones/M_Zone_Paper", "ReviewContent/Parchment", "ClassQuests/Book_Pages", "HallDecor/M_HD_Bone",
                "Graveyard/M_GY_Bone" })
                E(m, D.Plaster, Keep, 0.4f, false, 0.5f, 0.05f);
            foreach (var m in new[] { "HallDecor/M_HD_Bread", "HallDecor/M_HD_Roast", "HallDecor/M_HD_Apple", "HallDecor/M_HD_Grape" })
                E(m, D.Plaster, Keep, 0.3f, false, 0.7f, 0.2f);
            foreach (var m in new[] { "Zones/M_Zone_Leaf", "Zones/M_Zone_LeafDark", "Graveyard/M_GY_Moss" })
                E(m, D.Plaster, Keep, 0.6f, false, 0.8f, 0.05f);

            // ---- stone ----
            foreach (var m in new[] { "Zones/M_Zone_Stone", "Zones/M_Zone_StoneDark", "Zones/M_Zone_StoneLight", "Doors/M_Door_Stone",
                "Doors/M_Door_StoneTrim", "Doors/M_Door_Stone_Gloom", "Doors/M_Door_StoneTrim_Gloom", "Doors/M_Stair_Stone",
                "ReviewContent/RunePillar_Stone", "ThroneRoom/M_TR_ThroneStone" })
                E(m, D.Brick, Keep, 3.2f, false, 1f, 0.1f);
            foreach (var m in new[] { "Zones/M_Zone_StoneStatue", "Library/M_LB_Statue", "HallDecor/M_HD_StatueStone", "HallDecor/M_HD_Marble",
                "ThroneRoom/M_TR_WhiteMarble" })
                E(m, D.Plaster, Keep, 1.6f, false, 0.55f, 0.2f);
            // generated brick textures -> pack bricks, colour = old texture's mean x tint
            foreach (var m in new[] { "Courtyard/M_CY_WallStone", "Courtyard/M_CY_StoneTrim", "Graveyard/M_GY_Stone", "Graveyard/M_GY_StoneDark",
                "Walls/M_Hall_Wall_Stone", "Walls/M_Tower_Stone", "Tavern/M_Tavern_Stone", "ThroneRoom/M_TR_WallStone",
                "Library/M_LB_Wall", "Library/M_LB_Trim" })
                E(m, D.Brick, Keep, 4.5f, false, 1.25f, 0.1f);
            foreach (var m in new[] { "Courtyard/M_CY_Paving", "Courtyard/M_CY_Road", "Library/M_LB_StairStone", "ThroneRoom/M_TR_FloorMarble",
                "Zones/M_Zone_Floor_Courtyard", "Zones/M_Zone_Floor_Hall", "Zones/M_Zone_Floor_Library", "Zones/M_Zone_Floor_Throne",
                "Zones/M_Zone_Floor_Tower" })
                E(m, D.Floor, Keep, 2.4f, false, 1f, 0.1f);
            E("Zones/M_Zone_Dirt", D.Ground, Keep, 2.5f, false, 1f, 0.02f);
            // the cellar's posts used a sub-rectangle of the tavern atlas, which showed roof tiles and windows on the cubes
            E("Cellar/M_Cellar_Beam", D.Wood, Native(D.Wood, 0.8f, 0.68f, 0.58f), 0.9f, true, 1.1f);

            P("Tavern/M_Tavern_Props", D.Wood, 0.6f, true, 0.8f);
            P("Assets/Models/Items/M_LowPolyItems", D.Plaster, 0.3f, false, 0.6f, 0.3f);
        }

        public static void Run()
        {
            Directory.CreateDirectory(OutDir);
            var cache = new Dictionary<string, Texture2D>();
            MakeDetail(D.Wood, Tileable(Read(Pack + "Hammer_anvil_texture.PNG", 30, 400, 640, cache)));
            MakeDetail(D.Iron, Tileable(Read(Pack + "Hammer_anvil_texture.PNG", 40, 1300, 700, cache)));
            MakeDetail(D.Plaster, Tileable(Read(Pack + "Tavern_texture.PNG", 745, 1255, 420, cache)));
            MakeDetail(D.Brick, MillBricks(cache));
            MakeDetail(D.Floor, Read("Assets/LowPolyVillageAll/Grass/Textures/Summer_textures/Stone_floor_texture.PNG", 0, 0, 512, cache));
            MakeDetail(D.Ground, Read("Assets/LowPolyVillageAll/Grass/Textures/Summer_textures/Ground_1.PNG", 0, 0, 0, cache));
            MakeFxDetails(cache);
            AssetDatabase.Refresh();
            foreach (var d in DetailFile.Values) ImportDetail(OutDir + d + ".png");

            DefineEntries();
            var log = new System.Text.StringBuilder();
            foreach (var e in Entries) Apply(e, log);
            MakeTemplates();
            ApplyFx(log);
            PaintLeadedGlass(log);
            PaintArt(log);
            ApplyPaintedCharacters(log);
            WritePropMeshes(log);
            ApplyPaintedPatrons(log);
            BuildDetailedLass(log);
            AssetDatabase.SaveAssets();
            File.WriteAllText(Path.Combine(Path.GetTempPath(), "villagestyle_apply.txt"), log.ToString());
        }

        // ---- materials ----

        static void MakeTemplates()
        {
            Directory.CreateDirectory(TemplateDir);
            var shader = Shader.Find(ShaderName);
            foreach (var t in Templates)
            {
                string path = TemplateDir + "VS_Template_" + t.kind + ".mat";
                var m = AssetDatabase.LoadAssetAtPath<Material>(path);
                if (!m) { m = new Material(shader); AssetDatabase.CreateAsset(m, path); }
                m.shader = shader;
                m.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(OutDir + DetailFile[t.detail] + ".png"));
                m.SetColor("_BaseColor", NativeColor[t.detail]);
                m.SetFloat("_TileSize", t.tile);
                m.SetFloat("_GrainFollowsLength", t.grain ? 1f : 0f);
                m.SetFloat("_Contrast", t.contrast);
                m.SetFloat("_Smoothness", t.smooth);
                EditorUtility.SetDirty(m);
            }
        }

        static void Apply(Entry e, System.Text.StringBuilder log)
        {
            string path = e.mat.StartsWith("Assets/") ? e.mat + ".mat" : "Assets/Materials/" + e.mat + ".mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!m) { Debug.LogError("VillageStyle: missing material " + e.mat); return; }
            var shader = Shader.Find(ShaderName);
            if (e.palette)
            {
                Texture swatch = m.shader == shader ? m.GetTexture("_ColorMap") : m.GetTexture("_BaseMap");
                Color tint = m.HasProperty("_BaseColor") ? m.GetColor("_BaseColor") : Color.white;
                Color glow = m.HasProperty("_EmissionColor") && (m.shader == shader || m.IsKeywordEnabled("_EMISSION")) ? m.GetColor("_EmissionColor") : Color.black;
                m.shader = shader;
                m.SetTexture("_ColorMap", swatch);
                m.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(OutDir + DetailFile[e.detail] + ".png"));
                m.SetColor("_BaseColor", tint);
                m.SetColor("_EmissionColor", glow);
                m.SetFloat("_Contrast", e.contrast);
                m.SetFloat("_TileSize", e.tile);
                m.SetFloat("_GrainFollowsLength", e.grain ? 1f : 0f);
                m.SetFloat("_Smoothness", e.smooth);
                EditorUtility.SetDirty(m);
                log.AppendLine(e.mat + " palette " + (swatch ? swatch.name : "none"));
                return;
            }
            Color color = e.color;
            if (color.a <= -2f)
            {
                var n = NativeColor[(D)(int)(-2 - color.a)];
                color = new Color(n.r * color.r, n.g * color.g, n.b * color.b, 1);
            }
            else if (color.a < 0f)
            {
                if (m.shader == shader) color = m.GetColor("_BaseColor"); // already converted: keep its colour
                else
                {
                    color = m.HasProperty("_BaseColor") ? m.GetColor("_BaseColor") : Color.white;
                    var old = m.HasProperty("_BaseMap") ? m.GetTexture("_BaseMap") as Texture2D : null;
                    if (old)
                    {
                        var mean = MeanOf(AssetDatabase.GetAssetPath(old));
                        color = new Color(color.r * mean.r, color.g * mean.g, color.b * mean.b, 1);
                    }
                }
            }
            color.a = 1;
            bool rerun = m.shader == shader; // a second run leaves colours alone (Get/SetColor round trips drift in the last digits)
            Color emission = m.HasProperty("_EmissionColor") && (rerun || m.IsKeywordEnabled("_EMISSION")) ? m.GetColor("_EmissionColor") : Color.black;
            m.shader = shader;
            m.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(OutDir + DetailFile[e.detail] + ".png"));
            m.SetTextureScale("_BaseMap", Vector2.one);
            m.SetTextureOffset("_BaseMap", Vector2.zero);
            if (!rerun || e.color.a > -1f) m.SetColor("_BaseColor", color);
            if (!rerun) m.SetColor("_EmissionColor", emission);
            m.SetFloat("_Contrast", e.contrast);
            m.SetFloat("_TileSize", e.tile);
            m.SetFloat("_GrainFollowsLength", e.grain ? 1f : 0f);
            m.SetFloat("_Smoothness", e.smooth);
            EditorUtility.SetDirty(m);
            log.AppendLine(e.mat + " " + e.detail + " " + ColorUtility.ToHtmlStringRGB(color));
        }

        static Color MeanOf(string path)
        {
            var t = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            t.LoadImage(File.ReadAllBytes(path));
            var px = t.GetPixels32();
            double r = 0, g = 0, b = 0;
            for (int i = 0; i < px.Length; i += 7)
            {
                r += Mathf.GammaToLinearSpace(px[i].r / 255f);
                g += Mathf.GammaToLinearSpace(px[i].g / 255f);
                b += Mathf.GammaToLinearSpace(px[i].b / 255f);
            }
            int n = (px.Length + 6) / 7;
            Object.DestroyImmediate(t);
            return new Color(Mathf.LinearToGammaSpace((float)(r / n)), Mathf.LinearToGammaSpace((float)(g / n)), Mathf.LinearToGammaSpace((float)(b / n)));
        }

        // ---- pixels (row 0 = top, sRGB) ----

        class Img { public int w, h; public Color[] p; public Img(int w, int h) { this.w = w; this.h = h; p = new Color[w * h]; } }

        static Texture2D Src(string file, Dictionary<string, Texture2D> cache)
        {
            if (!cache.TryGetValue(file, out var src))
            {
                src = new Texture2D(2, 2, TextureFormat.RGBA32, false);
                src.LoadImage(File.ReadAllBytes(file));
                cache[file] = src;
            }
            return src;
        }

        // square crop (x, y from the top-left), resampled to Size
        static Img Read(string file, int x0, int y0, int s, Dictionary<string, Texture2D> cache)
        {
            var src = Src(file, cache);
            if (s <= 0) s = Mathf.Min(src.width, src.height);
            return Resample(src, x0, y0, s, s);
        }

        static Img Resample(Texture2D src, float x0, float y0, float w, float h)
        {
            var img = new Img(Size, Size);
            for (int y = 0; y < Size; y++)
            for (int x = 0; x < Size; x++)
            {
                float u = (x0 + (x + 0.5f) * w / Size) / src.width;
                float v = 1f - (y0 + (y + 0.5f) * h / Size) / src.height;
                img.p[y * Size + x] = src.GetPixelBilinear(u, v);
            }
            return img;
        }

        // Ten rows of the Mill texture's running-bond wall (rows A B A' B ...), five bricks wide,
        // so the swatch repeats on brick joints both ways.
        static Img MillBricks(Dictionary<string, Texture2D> cache)
        {
            var src = Src(Pack + "Mill_texture.PNG", cache);
            const int x0 = 991, w = 521;
            int[][] rows = { new[] { 1628, 1677 }, new[] { 1677, 1730 }, new[] { 1730, 1787 }, new[] { 1677, 1730 } };
            var seq = new List<int[]>();
            for (int i = 0; i < 10; i++) seq.Add(rows[i % 4]);
            int total = 0; foreach (var r in seq) total += r[1] - r[0];
            var img = new Img(Size, Size);
            for (int y = 0; y < Size; y++)
            {
                float sy = (y + 0.5f) * total / Size;
                int k = 0; float acc = 0;
                while (k < seq.Count - 1 && acc + (seq[k][1] - seq[k][0]) <= sy) { acc += seq[k][1] - seq[k][0]; k++; }
                float py = seq[k][0] + (sy - acc);
                for (int x = 0; x < Size; x++)
                {
                    float px = x0 + (x + 0.5f) * w / Size;
                    img.p[y * Size + x] = src.GetPixelBilinear(px / src.width, 1f - py / src.height);
                }
            }
            return img;
        }

        // Cross-fade with a half-shifted copy so the edges wrap without a seam.
        static Img Tileable(Img a)
        {
            int n = a.w, h = n / 2;
            var o = new Img(n, n);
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

        // Grey detail: each channel divided by its linear mean, stored linear at 0.5 = "the material colour".
        static void MakeDetail(D d, Img a)
        {
            double r = 0, g = 0, b = 0;
            var lin = new Color[a.p.Length];
            for (int i = 0; i < a.p.Length; i++)
            {
                var c = a.p[i].linear; lin[i] = c;
                r += c.r; g += c.g; b += c.b;
            }
            int n = a.p.Length;
            float mr = (float)(r / n), mg = (float)(g / n), mb = (float)(b / n);
            NativeColor[d] = new Color(Mathf.LinearToGammaSpace(mr), Mathf.LinearToGammaSpace(mg), Mathf.LinearToGammaSpace(mb), 1);
            var t = new Texture2D(a.w, a.h, TextureFormat.RGB24, false, true);
            var px = new Color[n];
            for (int y = 0; y < a.h; y++)
            for (int x = 0; x < a.w; x++)
            {
                var c = lin[y * a.w + x];
                px[(a.h - 1 - y) * a.w + x] = new Color(Mathf.Clamp01(0.5f * c.r / mr), Mathf.Clamp01(0.5f * c.g / mg), Mathf.Clamp01(0.5f * c.b / mb));
            }
            t.SetPixels(px);
            t.Apply();
            File.WriteAllBytes(OutDir + DetailFile[d] + ".png", t.EncodeToPNG());
            Object.DestroyImmediate(t);
        }

        static void ImportDetail(string path)
        {
            AssetDatabase.ImportAsset(path);
            var imp = (TextureImporter)AssetImporter.GetAtPath(path);
            if (!imp) return;
            imp.sRGBTexture = false;
            imp.wrapMode = TextureWrapMode.Repeat;
            imp.anisoLevel = 2;
            imp.maxTextureSize = 512;
            imp.mipmapEnabled = true;
            imp.SaveAndReimport();
        }
    }
}
