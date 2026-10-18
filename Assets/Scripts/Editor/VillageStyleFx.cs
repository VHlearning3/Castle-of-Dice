using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace CastleOfTheD20.Editor
{
    // Village-style pass, round 2 (2026-10-18): glows, glass, gems, potions, water and lava.
    // Same shader as the props; these use its glow / gradient / rim / shine / scroll inputs.
    // The leaded windows of the Throne Room get repainted copies of their pictures instead.
    public static partial class VillageStyleBuild
    {
        struct Fx
        {
            public string mat; public D detail; public float tile, contrast, smooth, shine, shineSize, rim; public Color top; public Vector2 scroll;
            public bool keepEmission; // emission driven by a script at runtime (RunePillar): leave _EmissionColor, no glow
        }

        static readonly List<Fx> FxEntries = new List<Fx>();
        static readonly Color NoTint = Color.white;

        static void F(string mat, D d, float tile, float contrast, Color top, float shine = 0f, float rim = 0f,
            float scrollX = 0f, float scrollY = 0f, float smooth = 0.3f, float shineSize = 0.92f, bool keepEmission = false)
            => FxEntries.Add(new Fx
            {
                mat = mat, detail = d, tile = tile, contrast = contrast, top = top, shine = shine, rim = rim,
                scroll = new Vector2(scrollX, scrollY), smooth = smooth, shineSize = shineSize, keepEmission = keepEmission,
            });

        static void DefineFx()
        {
            FxEntries.Clear();
            // flames: painted strokes, warm core at the bottom fading to a redder tip
            var flameTip = new Color(1f, 0.72f, 0.45f);
            foreach (var m in new[] { "Zones/M_Zone_Flame", "HallDecor/M_HD_Flame", "ThroneRoom/M_TR_Flame", "Tower/M_Mirror_Flame" })
                F(m, D.Plaster, 0.25f, 0.6f, flameTip, smooth: 0f);
            F("ClassQuests/Candle_Glow", D.Plaster, 0.25f, 0.9f, new Color(1f, 0.6f, 0.4f), smooth: 0f);
            F("Zones/M_Zone_FlameTeal", D.Plaster, 0.25f, 0.9f, new Color(0.55f, 0.8f, 1f), smooth: 0f);
            F("Zones/M_Zone_Coals", D.Lava, 0.4f, 1.3f, NoTint, smooth: 0f);
            // candle wax
            foreach (var m in new[] { "Zones/M_Zone_Candle", "HallDecor/M_HD_Candle", "ThroneRoom/M_TR_Candle" })
                F(m, D.Plaster, 0.15f, 0.5f, NoTint, smooth: 0.2f);
            // lit windows, lantern glass, stained-glass blocks: pack-like panes with diagonal shine streaks
            foreach (var m in new[] { "Cellar/M_Cellar_LanternGlow", "Tavern/M_Tavern_Glow", "Graveyard/M_GY_Glow", "Zones/M_Zone_WindowWarm",
                "Tavern/M_Tavern_Window", "Library/M_LB_UpperGlass" })
                F(m, D.Glass, 1.5f, 0.9f, new Color(1f, 0.88f, 0.75f), smooth: 0.5f);
            foreach (var m in new[] { "Zones/M_Zone_GlassBlue", "Zones/M_Zone_GlassGold", "Zones/M_Zone_GlassPurple", "Zones/M_Zone_GlassRed",
                "Zones/M_Zone_GlassTeal" })
                F(m, D.Glass, 2.5f, 0.9f, new Color(0.9f, 0.9f, 1f), smooth: 0.5f);
            // gems and crystals: the pack's crystal facets, a painted shine spot and a rim glow
            foreach (var m in new[] { "Zones/M_Zone_GemGreen", "Library/M_LB_Crystal", "ThroneRoom/M_TR_Ruby", "Vault/M_Vault_Ruby",
                "Vault/M_Vault_Sapphire", "Tower/M_Mirror_Gem", "Zones/M_Zone_Cyan", "ReviewContent/Seal_Glow", "Library/M_LB_GlassOrb",
                "Zones/M_Zone_Arcane" })
                F(m, D.Crystal, 0.35f, 1.2f, NoTint, shine: 1f, rim: 0.8f, smooth: 0.6f, shineSize: 0.9f);
            F("ReviewContent/RunePillar_Crystal", D.Crystal, 0.35f, 1.2f, NoTint, shine: 1f, rim: 0.6f, smooth: 0.6f, shineSize: 0.9f, keepEmission: true);
            F("Zones/M_Zone_GoldGlow", D.Iron, 0.4f, 1.3f, NoTint, shine: 0.8f, smooth: 0.5f);
            // potions: liquid strokes, shine spot, soft rim
            foreach (var m in new[] { "Zones/M_Zone_PotionBlue", "Zones/M_Zone_PotionGreen", "Zones/M_Zone_PotionPurple", "Zones/M_Zone_PotionRed",
                "Library/M_LB_PotionBlue", "Library/M_LB_PotionGreen", "Library/M_LB_PotionPurple", "Library/M_LB_PotionRed" })
                F(m, D.Plaster, 0.25f, 0.5f, NoTint, shine: 1.2f, rim: 0.6f, smooth: 0.6f, shineSize: 0.9f);
            F("Library/M_LB_CauldronBrew", D.Water, 1.5f, 1.1f, NoTint, rim: 0.4f, scrollX: 0.03f, scrollY: 0.02f, smooth: 0.5f);
            // water and lava: painted ripples drifting slowly
            F("Zones/M_Zone_PondWater", D.Water, 7f, 1.1f, NoTint, rim: 0.5f, scrollX: 0.06f, scrollY: 0.035f, smooth: 0.7f);
            F("Graveyard/M_GY_MoatWater", D.Water, 8f, 1f, NoTint, rim: 0.3f, scrollX: 0.03f, scrollY: 0.02f, smooth: 0.6f);
            F("Graveyard/M_GY_MoatScum", D.Plaster, 2.5f, 0.9f, NoTint, scrollX: 0.015f, scrollY: 0.01f, smooth: 0.1f);
            F("Zones/M_Zone_WaterGreen", D.Water, 4f, 1.1f, NoTint, rim: 0.4f, scrollX: 0.05f, scrollY: 0.04f, smooth: 0.6f);
            F("Zones/M_Zone_Lava", D.Lava, 2f, 1.4f, NoTint, scrollX: 0.01f, scrollY: 0.006f, smooth: 0.1f);
        }

        static void MakeFxDetails(Dictionary<string, Texture2D> cache)
        {
            MakeDetail(D.Crystal, Gray(Tileable(Read(Pack + "Crystals_texture.PNG", 60, 840, 560, cache))));
            MakeDetail(D.Water, WaterSwatch());
            MakeDetail(D.Lava, LavaSwatch());
            MakeDetail(D.Glass, GlassSwatch());
        }

        static void ApplyFx(System.Text.StringBuilder log)
        {
            DefineFx();
            var shader = Shader.Find(ShaderName);
            foreach (var e in FxEntries)
            {
                var m = AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/" + e.mat + ".mat");
                if (!m) { Debug.LogError("VillageStyle: missing material " + e.mat); continue; }
                bool rerun = m.shader == shader;
                if (!rerun)
                {
                    Color baseC = m.GetColor("_BaseColor");
                    baseC.a = 1;
                    // some builder-made materials have an emission colour but lost the _EMISSION keyword; the colour shows what was meant
                    Color emis = m.HasProperty("_EmissionColor") ? m.GetColor("_EmissionColor") : Color.black;
                    float glow = e.keepEmission ? 0f : emis.maxColorComponent / Mathf.Max(baseC.maxColorComponent, 0.05f);
                    m.shader = shader;
                    m.SetColor("_BaseColor", baseC);
                    m.SetColor("_EmissionColor", e.keepEmission ? emis : Color.black);
                    m.SetFloat("_Glow", glow);
                    Color rim = (baseC * 0.5f + Color.white * 0.25f) * e.rim * (1f + glow * 0.3f);
                    rim.a = 1;
                    m.SetColor("_RimColor", rim);
                    log.AppendLine(e.mat + " fx glow " + glow.ToString("F2"));
                }
                m.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(OutDir + DetailFile[e.detail] + ".png"));
                m.SetTextureScale("_BaseMap", Vector2.one);
                m.SetTextureOffset("_BaseMap", Vector2.zero);
                m.SetFloat("_TileSize", e.tile);
                m.SetFloat("_Contrast", e.contrast);
                m.SetFloat("_GrainFollowsLength", 0f);
                m.SetFloat("_Smoothness", e.smooth);
                m.SetFloat("_Shine", e.shine);
                m.SetFloat("_ShineSize", e.shineSize);
                m.SetColor("_TopColor", e.top);
                m.SetVector("_ScrollSpeed", new Vector4(e.scroll.x, e.scroll.y, 0, 0));
                // flames: tint along the mesh UV v (primitive cones run 0..1 up their sides, combined prop meshes carry it
                // in their flame tongues); object height only suits single primitives
                m.SetFloat("_GradientFromUV", e.mat.Contains("Flame") || e.mat.Contains("Candle_Glow") ? 1f : 0f);
                EditorUtility.SetDirty(m);
            }
        }

        // ---- generated swatches (all periodic, so they tile by construction) ----

        static Img Gray(Img a)
        {
            for (int i = 0; i < a.p.Length; i++) { float g = a.p[i].grayscale; a.p[i] = new Color(g, g, g, 1); }
            return a;
        }

        static float Smooth(float e0, float e1, float x) => Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(e0, e1, x));
        const float Tau = Mathf.PI * 2f;

        // calm water: soft blotches, long wavy light strokes, a few darker troughs
        static Img WaterSwatch()
        {
            var img = new Img(Size, Size);
            for (int y = 0; y < Size; y++)
            for (int x = 0; x < Size; x++)
            {
                float u = (float)x / Size, v = (float)y / Size;
                // big soft light and dark patches
                float g = 0.45f + 0.08f * Mathf.Sin(Tau * (u + v)) + 0.06f * Mathf.Sin(Tau * (2 * u - v) + 1.3f) + 0.04f * Mathf.Sin(Tau * (3 * u + 2 * v) + 0.5f);
                // a few long wavy highlight strokes, broken into dashes (integer frequencies only, so it tiles)
                float s1 = Mathf.Sin(Tau * (3 * v + 0.12f * Mathf.Sin(Tau * u + 0.4f)));
                float dash1 = Smooth(0.15f, 0.55f, Mathf.Sin(Tau * (4 * u + v) + 0.7f));
                float s2 = Mathf.Sin(Tau * (5 * v + u + 0.08f * Mathf.Sin(Tau * 2 * u + 2.1f)));
                float dash2 = Smooth(0.3f, 0.7f, Mathf.Sin(Tau * (3 * u - 2 * v) + 2f));
                g += 0.38f * Smooth(0.95f, 0.995f, s1) * dash1;
                g += 0.25f * Smooth(0.965f, 0.995f, s2) * dash2;
                g -= 0.08f * Smooth(0.92f, 0.99f, -s1);
                img.p[y * Size + x] = new Color(g, g, g, 1);
            }
            return img;
        }
        // lava: dark crust plates split by glowing cracks (wrapped Voronoi)
        static Img LavaSwatch()
        {
            var rnd = new System.Random(7);
            const int n = 22;
            var pts = new Vector2[n];
            for (int i = 0; i < n; i++) pts[i] = new Vector2((float)rnd.NextDouble(), (float)rnd.NextDouble());
            var img = new Img(Size, Size);
            for (int y = 0; y < Size; y++)
            for (int x = 0; x < Size; x++)
            {
                var q = new Vector2((float)x / Size, (float)y / Size);
                float f1 = 9, f2 = 9;
                for (int i = 0; i < n; i++)
                {
                    float dx = Mathf.Abs(q.x - pts[i].x); dx = Mathf.Min(dx, 1 - dx);
                    float dy = Mathf.Abs(q.y - pts[i].y); dy = Mathf.Min(dy, 1 - dy);
                    float d = Mathf.Sqrt(dx * dx + dy * dy);
                    if (d < f1) { f2 = f1; f1 = d; } else if (d < f2) f2 = d;
                }
                float edge = f2 - f1;
                float crust = 0.16f + 0.1f * Mathf.Clamp01(1f - f1 * 6f) + 0.03f * Mathf.Sin(Tau * (4 * q.x + 3 * q.y));
                float crack = 1f - Smooth(0.004f, 0.02f, edge);
                float halo = 1f - Smooth(0f, 0.07f, edge);
                float g = Mathf.Lerp(crust + 0.25f * halo, 1f, crack);
                img.p[y * Size + x] = new Color(g, g, g, 1);
            }
            return img;
        }

        // glass pane: gentle blotches and two diagonal shine streaks, as on the pack's windows
        static Img GlassSwatch()
        {
            var img = new Img(Size, Size);
            for (int y = 0; y < Size; y++)
            for (int x = 0; x < Size; x++)
            {
                float u = (float)x / Size, v = (float)y / Size;
                float g = 0.5f + 0.05f * Mathf.Sin(Tau * (u + 2 * v)) + 0.04f * Mathf.Sin(Tau * (3 * u - v) + 0.7f);
                float d = Mathf.Repeat((u + v) * 2f, 1f);
                g += 0.32f * (1f - Smooth(0.03f, 0.08f, Mathf.Abs(d - 0.3f)));
                g += 0.28f * (1f - Smooth(0.008f, 0.02f, Mathf.Abs(d - 0.42f)));
                g -= 0.06f * (1f - Smooth(0.05f, 0.15f, Mathf.Abs(d - 0.8f)));
                img.p[y * Size + x] = new Color(g, g, g, 1);
            }
            return img;
        }

        // ---- Throne Room leaded windows: repaint each pane like the pack's glass ----

        static void PaintLeadedGlass(System.Text.StringBuilder log)
        {
            PaintLeaded("ThroneRoom/M_TR_StainedGlass", "Assets/Textures/ThroneRoom/TR_Stained_Glass.png", "VS_TR_StainedGlass", log);
            PaintLeaded("ThroneRoom/M_TR_WindowGlass", "Assets/Textures/ThroneRoom/TR_Window_Quarry.png", "VS_TR_WindowQuarry", log);
        }

        static void PaintLeaded(string matPath, string srcPath, string outName, System.Text.StringBuilder log)
        {
            var m = AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/" + matPath + ".mat");
            var srcTex = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            srcTex.LoadImage(File.ReadAllBytes(srcPath));
            int w = srcTex.width, h = srcTex.height, n = w * h;
            Color[] src = srcTex.GetPixels(); // row 0 = bottom
            Object.DestroyImmediate(srcTex);

            // painterly blotches from the plaster swatch (stored linear, 0.5 = neutral)
            var pl = new Texture2D(2, 2, TextureFormat.RGBA32, false, true);
            pl.LoadImage(File.ReadAllBytes(OutDir + DetailFile[D.Plaster] + ".png"));
            int pw = pl.width;
            Color[] plaster = pl.GetPixels();
            Object.DestroyImmediate(pl);

            var lead = new bool[n];
            for (int i = 0; i < n; i++) lead[i] = src[i].grayscale < 0.22f;

            // distance (4-neighbour steps, wrapping) from every pane pixel to the nearest lead line
            var dist = new int[n];
            var queue = new Queue<int>();
            for (int i = 0; i < n; i++) { dist[i] = lead[i] ? 0 : int.MaxValue; if (lead[i]) queue.Enqueue(i); }
            while (queue.Count > 0)
            {
                int i = queue.Dequeue(), x = i % w, y = i / w;
                int[] nb = { y * w + (x + 1) % w, y * w + (x + w - 1) % w, ((y + 1) % h) * w + x, ((y + h - 1) % h) * w + x };
                foreach (int j in nb)
                    if (dist[j] == int.MaxValue) { dist[j] = dist[i] + 1; queue.Enqueue(j); }
            }

            // label panes; centroid and size per pane (wrap-aware offsets from the seed pixel)
            var label = new int[n];
            for (int i = 0; i < n; i++) label[i] = -1;
            var cx = new List<float>(); var cy = new List<float>(); var rad = new List<float>();
            var offX = new int[n]; var offY = new int[n];
            for (int s = 0; s < n; s++)
            {
                if (lead[s] || label[s] >= 0) continue;
                int id = cx.Count, sx = s % w, sy = s / w, count = 0;
                double sumX = 0, sumY = 0;
                label[s] = id; offX[s] = 0; offY[s] = 0; queue.Enqueue(s);
                while (queue.Count > 0)
                {
                    int i = queue.Dequeue(), x = i % w, y = i / w;
                    count++; sumX += offX[i]; sumY += offY[i];
                    int[] dxs = { 1, -1, 0, 0 }, dys = { 0, 0, 1, -1 };
                    for (int k = 0; k < 4; k++)
                    {
                        int nx = (x + dxs[k] + w) % w, ny = (y + dys[k] + h) % h, j = ny * w + nx;
                        if (lead[j] || label[j] >= 0) continue;
                        label[j] = id; offX[j] = offX[i] + dxs[k]; offY[j] = offY[i] + dys[k];
                        queue.Enqueue(j);
                    }
                }
                cx.Add(sx + (float)(sumX / count)); cy.Add(sy + (float)(sumY / count));
                rad.Add(Mathf.Max(2f, Mathf.Sqrt(count / Mathf.PI)));
            }

            var outPx = new Color[n];
            for (int i = 0; i < n; i++)
            {
                Color c = src[i];
                if (lead[i]) { outPx[i] = c; continue; }
                int x = i % w, y = i / w, id = label[i];
                float r = rad[id];
                float rx = Wrap(x - cx[id], w) / r, ry = Wrap(y - cy[id], h) / r; // +ry = up
                float rim = Smooth(0f, 1f, dist[i] / (0.35f * r));
                float shade = Mathf.Lerp(0.7f, 1f, rim) * (1f + 0.12f * Mathf.Clamp(-rx + ry, -1.5f, 1.5f));
                // a soft white highlight in the upper left of every pane, longer along the diagonal
                float hx = rx + 0.35f, hy = ry - 0.35f;
                float along = (hx - hy) * 0.7071f, across = (hx + hy) * 0.7071f;
                float hl = 1f - Smooth(0.1f, 0.3f, Mathf.Sqrt(along * along * 0.35f + across * across * 1.6f));
                Color p = plaster[((y * pw / h) % pw) * pw + (x * pw / w) % pw];
                float blot = Mathf.Lerp(1f, p.r * 2f, 0.4f);
                c = new Color(c.r * shade * blot, c.g * shade * blot, c.b * shade * blot, 1);
                outPx[i] = Color.Lerp(c, Color.white, 0.5f * hl);
            }

            var outTex = new Texture2D(w, h, TextureFormat.RGB24, false);
            outTex.SetPixels(outPx);
            outTex.Apply();
            string path = OutDir + outName + ".png";
            File.WriteAllBytes(path, outTex.EncodeToPNG());
            Object.DestroyImmediate(outTex);
            AssetDatabase.ImportAsset(path);
            var srcImp = (TextureImporter)AssetImporter.GetAtPath(srcPath);
            var imp = (TextureImporter)AssetImporter.GetAtPath(path);
            imp.wrapMode = srcImp.wrapMode;
            imp.filterMode = srcImp.filterMode;
            imp.maxTextureSize = srcImp.maxTextureSize;
            imp.mipmapEnabled = srcImp.mipmapEnabled;
            imp.SaveAndReimport();

            var painted = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            foreach (var prop in new[] { "_BaseMap", "_MainTex", "_EmissionMap" })
                if (m.HasProperty(prop) && m.GetTexture(prop) != null) m.SetTexture(prop, painted);
            EditorUtility.SetDirty(m);
            log.AppendLine(matPath + " repainted " + cx.Count + " panes");
        }

        static float Wrap(float d, int size)
        {
            if (d > size * 0.5f) d -= size;
            if (d < -size * 0.5f) d += size;
            return d;
        }
    }
}
