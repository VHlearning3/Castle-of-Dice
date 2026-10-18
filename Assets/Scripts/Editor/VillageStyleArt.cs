using System.IO;
using UnityEditor;
using UnityEngine;

namespace CastleOfTheD20.Editor
{
    // Village-style pass, round 2: the Great Hall's paintings, portraits and woven carpets.
    // Landscapes are views of the game's own hand-painted world (VillageStyleShots, magenta sky, sources in
    // ArtSources/VillageStyle), given a painted sky, a colour mood and an oil-paint (Kuwahara) filter with canvas.
    // Portraits and carpets get the same brushwork on copies; the originals stay as they were.
    public static partial class VillageStyleBuild
    {
        const string ArtSourceDir = "ArtSources/VillageStyle/";

        struct Mood
        {
            public Color horizon, zenith, scene; public bool moon, autumn, winter;
        }

        static void PaintArt(System.Text.StringBuilder log)
        {
            var plaster = PlasterRatios(out int pw);
            void Landscape(string name, Mood mood)
            {
                string src = ArtSourceDir + "Painting_" + name + ".png";
                if (!File.Exists(src)) { Debug.LogError("VillageStyle: missing painting source " + src); return; }
                var px = LoadPixels(src, out int w, out int h);
                for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    int i = y * w + x;
                    Color c = px[i];
                    float key = Mathf.Clamp01(1f - (Mathf.Abs(c.r - 1f) + c.g + Mathf.Abs(c.b - 1f)) / 0.6f);
                    Color scene = Grade(c, mood);
                    px[i] = Color.Lerp(scene, Sky((float)x / w, (float)y / h, mood), key);
                }
                // the canvas is 3:2 but the texture is square: squeeze, the material's UVs stretch it back
                var sq = ResampleTo(px, w, h, 768, 768);
                sq = Kuwahara(sq, 768, 768, 4, false);
                Finish(sq, 768, 768, plaster, pw, 0.3f, true);
                SetPainting("HallDecor/M_HD_Painting_" + name, Save("VS_HD_Painting_" + name, sq, 768, 768, TextureWrapMode.Clamp), log);
            }

            var sky = new Color(0.45f, 0.65f, 0.9f);
            Landscape("OakhavenHills", new Mood { horizon = new Color(0.95f, 0.88f, 0.75f), zenith = sky, scene = new Color(1.05f, 1f, 0.95f) });
            Landscape("GoldenHills", new Mood { horizon = new Color(1f, 0.82f, 0.55f), zenith = new Color(0.55f, 0.65f, 0.85f), scene = new Color(1.1f, 0.98f, 0.82f) });
            Landscape("AutumnValley", new Mood { horizon = new Color(1f, 0.85f, 0.65f), zenith = new Color(0.5f, 0.62f, 0.8f), scene = Color.white, autumn = true });
            Landscape("AlpineDawn", new Mood { horizon = new Color(1f, 0.72f, 0.62f), zenith = new Color(0.42f, 0.5f, 0.78f), scene = new Color(1.08f, 0.92f, 0.9f) });
            Landscape("AlpineNoon", new Mood { horizon = new Color(0.85f, 0.92f, 1f), zenith = new Color(0.35f, 0.6f, 0.95f), scene = Color.white });
            Landscape("SeaCliffs", new Mood { horizon = new Color(0.9f, 0.9f, 0.92f), zenith = new Color(0.5f, 0.62f, 0.78f), scene = new Color(0.95f, 0.98f, 1.02f) });
            Landscape("NightPeaks", new Mood { horizon = new Color(0.32f, 0.36f, 0.58f), zenith = new Color(0.08f, 0.1f, 0.26f), scene = new Color(0.62f, 0.68f, 0.95f), moon = true });
            Landscape("WinterMoon", new Mood { horizon = new Color(0.75f, 0.8f, 0.95f), zenith = new Color(0.25f, 0.32f, 0.55f), scene = new Color(0.9f, 0.93f, 1.05f), moon = true, winter = true });

            // portraits: brushwork on copies (the originals are also the dialogue portraits)
            foreach (var who in new[] { "CursedCommander", "GargoyleKing" })
            {
                var px = LoadPixels("Assets/Resources/Portraits/" + who + ".png", out int w, out int h);
                for (int i = 0; i < px.Length; i++) px[i] = new Color(px[i].r * 1.5f, px[i].g * 1.42f, px[i].b * 1.3f, 1); // the renders are very dark
                var big = ResampleTo(px, w, h, 512, 512);
                big = Kuwahara(big, 512, 512, 3, false);
                Finish(big, 512, 512, plaster, pw, 0.25f, true);
                SetPainting("HallDecor/M_HD_Portrait_" + who, Save("VS_HD_Portrait_" + who, big, 512, 512, TextureWrapMode.Clamp), log);
            }

            // woven carpets: soft brushwork and fabric blotches, still tiling
            Carpet("Assets/Textures/HallDecor/HD_Carpet_Weave.png", "VS_HD_Carpet_Weave", 3, 0.6f, plaster, pw,
                new[] { "HallDecor/M_HD_Carpet_Black", "HallDecor/M_HD_Carpet_Blue", "HallDecor/M_HD_Carpet_Purple", "HallDecor/M_HD_Carpet_Red" }, log);
            Carpet("Assets/Textures/HallDecor/HD_Carpet_Trim.png", "VS_HD_Carpet_Trim", 2, 0.5f, plaster, pw,
                new[] { "HallDecor/M_HD_Carpet_TrimGold", "HallDecor/M_HD_Carpet_TrimSilver" }, log);
            Carpet("Assets/Textures/HallDecor/HD_Rug_Living.png", "VS_HD_Rug_Living", 4, 0.5f, plaster, pw,
                new[] { "HallDecor/M_HD_Rug_Living" }, log);
        }

        static void Carpet(string src, string outName, int radius, float blotch, float[] plaster, int pw, string[] mats, System.Text.StringBuilder log)
        {
            var px = LoadPixels(src, out int w, out int h);
            px = Kuwahara(px, w, h, radius, true);
            Finish(px, w, h, plaster, pw, blotch, false);
            var srcImp = (TextureImporter)AssetImporter.GetAtPath(src);
            var tex = Save(outName, px, w, h, srcImp ? srcImp.wrapMode : TextureWrapMode.Repeat);
            foreach (var mp in mats)
            {
                var m = AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/" + mp + ".mat");
                if (!m) { Debug.LogError("VillageStyle: missing material " + mp); continue; }
                foreach (var prop in new[] { "_BaseMap", "_MainTex" })
                    if (m.HasProperty(prop) && m.GetTexture(prop) != null) m.SetTexture(prop, tex);
                EditorUtility.SetDirty(m);
            }
            log.AppendLine(outName + " -> " + mats.Length + " materials");
        }

        // paintings hang in a dim hall: a little self-light, as if the gallery lamps were on them
        static void SetPainting(string mp, Texture2D tex, System.Text.StringBuilder log)
        {
            var m = AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/" + mp + ".mat");
            if (!m) { Debug.LogError("VillageStyle: missing material " + mp); return; }
            m.SetTexture("_BaseMap", tex);
            if (m.HasProperty("_MainTex")) m.SetTexture("_MainTex", tex);
            m.SetTexture("_EmissionMap", tex);
            m.SetColor("_EmissionColor", new Color(0.28f, 0.27f, 0.25f, 1f));
            m.EnableKeyword("_EMISSION");
            m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
            EditorUtility.SetDirty(m);
            log.AppendLine(mp + " painted");
        }

        static Color Grade(Color c, Mood mood)
        {
            if (mood.autumn && c.g > c.r * 1.05f && c.g > c.b)
            {
                float f = Mathf.Clamp01((c.g - c.r) * 4f) * 0.6f;
                c = Color.Lerp(c, new Color(c.g * 1.15f, c.g * 0.62f, c.b * 0.35f), f);
            }
            if (mood.winter)
            {
                float lum = c.grayscale;
                float snow = c.g > c.r && c.g > c.b ? Mathf.Clamp01((c.g - c.b) * 3f) : 0f;
                c = Color.Lerp(c, new Color(lum, lum, lum), 0.5f);
                c = Color.Lerp(c, new Color(0.9f, 0.93f, 1f) * Mathf.Clamp01(lum * 1.6f + 0.2f), snow * 0.75f);
            }
            return new Color(c.r * mood.scene.r, c.g * mood.scene.g, c.b * mood.scene.b, 1f);
        }

        // painted sky: gradient, soft brushy clouds, optional moon (v = 0 at the bottom)
        static Color Sky(float u, float v, Mood mood)
        {
            float t = Mathf.Pow(Mathf.Clamp01((v - 0.3f) / 0.7f), 0.8f);
            Color c = Color.Lerp(mood.horizon, mood.zenith, t);
            float n1 = 0.5f + 0.5f * Mathf.Sin(Tau * (1.3f * u + 0.15f * Mathf.Sin(Tau * 3f * v)));
            float n2 = 0.5f + 0.5f * Mathf.Sin(Tau * (2.3f * v + 0.3f * u + 0.2f * Mathf.Sin(Tau * 2f * u)));
            float n3 = 0.5f + 0.5f * Mathf.Sin(Tau * (3.7f * u - 1.1f * v) + 1.7f);
            float cloud = Smooth(0.45f, 0.8f, n1 * n2 * 0.7f + n3 * 0.3f) * Smooth(0.35f, 0.6f, v);
            Color cloudCol = Color.Lerp(mood.horizon, Color.white, 0.6f) * (mood.moon ? 0.45f : 1f);
            c = Color.Lerp(c, cloudCol, cloud * 0.75f);
            if (mood.moon)
            {
                float d = Vector2.Distance(new Vector2(u * 1.5f, v), new Vector2(0.8f * 1.5f, 0.85f));
                c = Color.Lerp(c, new Color(1f, 0.97f, 0.85f), 1f - Smooth(0.045f, 0.055f, d));
                c += new Color(0.25f, 0.27f, 0.3f) * (1f - Smooth(0.05f, 0.2f, d));
            }
            c.a = 1;
            return c;
        }

        // ---- image helpers (row 0 = bottom, sRGB) ----

        static Color[] LoadPixels(string path, out int w, out int h)
        {
            var t = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            t.LoadImage(File.ReadAllBytes(path));
            w = t.width; h = t.height;
            var px = t.GetPixels();
            Object.DestroyImmediate(t);
            return px;
        }

        static float[] PlasterRatios(out int size)
        {
            var px = LoadPixels(OutDir + DetailFile[D.Plaster] + ".png", out size, out _);
            var r = new float[px.Length];
            for (int i = 0; i < px.Length; i++) r[i] = px[i].r * 2f; // stored linear, 0.5 = neutral
            return r;
        }

        static Color[] ResampleTo(Color[] src, int w, int h, int nw, int nh)
        {
            var t = new Texture2D(w, h, TextureFormat.RGBA32, false);
            t.SetPixels(src); t.Apply();
            var o = new Color[nw * nh];
            for (int y = 0; y < nh; y++)
            for (int x = 0; x < nw; x++)
                o[y * nw + x] = t.GetPixelBilinear((x + 0.5f) / nw, (y + 0.5f) / nh);
            Object.DestroyImmediate(t);
            return o;
        }

        // Kuwahara oil-paint filter: each pixel takes the mean of its calmest quadrant
        static Color[] Kuwahara(Color[] src, int w, int h, int r, bool wrap)
        {
            var o = new Color[src.Length];
            int[] qx = { -r, 0, -r, 0 }, qy = { -r, -r, 0, 0 };
            for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                float best = float.MaxValue; Color bestMean = src[y * w + x];
                for (int q = 0; q < 4; q++)
                {
                    float sr = 0, sg = 0, sb = 0, sl = 0, sl2 = 0; int n = 0;
                    for (int dy = 0; dy <= r; dy++)
                    for (int dx = 0; dx <= r; dx++)
                    {
                        int sx = x + qx[q] + dx, sy = y + qy[q] + dy;
                        if (wrap) { sx = (sx % w + w) % w; sy = (sy % h + h) % h; }
                        else { sx = Mathf.Clamp(sx, 0, w - 1); sy = Mathf.Clamp(sy, 0, h - 1); }
                        Color c = src[sy * w + sx];
                        float l = c.r * 0.3f + c.g * 0.59f + c.b * 0.11f;
                        sr += c.r; sg += c.g; sb += c.b; sl += l; sl2 += l * l; n++;
                    }
                    float mean = sl / n, variance = sl2 / n - mean * mean;
                    if (variance < best) { best = variance; bestMean = new Color(sr / n, sg / n, sb / n, 1); }
                }
                o[y * w + x] = bestMean;
            }
            return o;
        }

        // brush blotches, a faint canvas weave and (for framed pictures) a soft vignette
        static void Finish(Color[] px, int w, int h, float[] plaster, int pw, float blotch, bool framed)
        {
            for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                int i = y * w + x;
                float b = Mathf.Lerp(1f, plaster[((y * pw / h) % pw) * pw + (x * pw / w) % pw], blotch);
                float weave = 1f + 0.03f * Mathf.Sin(Tau * x / 3.1f) * Mathf.Sin(Tau * y / 3.1f);
                float vig = 1f;
                if (framed)
                {
                    float u = (x + 0.5f) / w - 0.5f, v = (y + 0.5f) / h - 0.5f;
                    vig = 1f - 0.35f * Smooth(0.25f, 0.75f, Mathf.Sqrt(u * u + v * v) * 1.2f);
                }
                float k = b * weave * vig;
                Color c = px[i];
                px[i] = new Color(Mathf.Clamp01(c.r * k), Mathf.Clamp01(c.g * k), Mathf.Clamp01(c.b * k), 1);
            }
        }

        static Texture2D Save(string name, Color[] px, int w, int h, TextureWrapMode wrapMode)
        {
            var t = new Texture2D(w, h, TextureFormat.RGB24, false);
            t.SetPixels(px); t.Apply();
            string path = OutDir + name + ".png";
            File.WriteAllBytes(path, t.EncodeToPNG());
            Object.DestroyImmediate(t);
            AssetDatabase.ImportAsset(path);
            var imp = (TextureImporter)AssetImporter.GetAtPath(path);
            imp.wrapMode = wrapMode;
            imp.maxTextureSize = Mathf.Max(w, h) > 512 ? 1024 : 512;
            imp.mipmapEnabled = true;
            imp.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }
    }
}
