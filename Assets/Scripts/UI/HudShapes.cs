using System.Collections.Generic;
using UnityEngine;

namespace CastleOfTheD20.UI
{
    /// <summary>
    /// Plain shapes for the A+C combat HUD (Vili, 2026-10-17): discs, rings, the action economy marks
    /// (circle = action, triangle = bonus action, diamond = reaction) and a padlock. Drawn once into small
    /// textures on first use and cached, so the HUD needs no extra art files for them.
    /// </summary>
    public static class HudShapes
    {
        private const int Size = 128;
        private static readonly Dictionary<string, Sprite> cache = new Dictionary<string, Sprite>();

        /// <summary>A filled white circle (masks, portrait backs, the END button).</summary>
        public static Sprite Disc => Get("disc", (x, y) => Circle(x, y, 0.5f));

        /// <summary>A white ring 12 % of the radius thick (the HP ring, the END rim).</summary>
        public static Sprite Ring => Get("ring", (x, y) => Mathf.Min(Circle(x, y, 0.5f), 1f - Circle(x, y, 0.44f)));

        /// <summary>A thin white ring (portrait frames on the turn order list).</summary>
        public static Sprite ThinRing => Get("thinring", (x, y) => Mathf.Min(Circle(x, y, 0.5f), 1f - Circle(x, y, 0.46f)));

        /// <summary>An upward triangle (bonus action).</summary>
        public static Sprite Triangle => Get("triangle", (x, y) =>
        {
            // Apex at the top centre, base along the bottom (texture y runs upwards)
            float half = 0.46f * (0.92f - y) / 0.84f;
            return Edge(Mathf.Min(half - Mathf.Abs(x - 0.5f), y - 0.08f) * Size);
        });

        /// <summary>A diamond (reaction).</summary>
        public static Sprite Diamond => Get("diamond", (x, y) => Edge((0.5f - (Mathf.Abs(x - 0.5f) + Mathf.Abs(y - 0.5f))) * Size * 0.7f));

        /// <summary>A rounded square (slot backs, menu buttons, panels).</summary>
        public static Sprite RoundedSquare => Get("rsquare", (x, y) =>
        {
            float r = 0.16f;
            float dx = Mathf.Max(Mathf.Abs(x - 0.5f) - (0.5f - r), 0f);
            float dy = Mathf.Max(Mathf.Abs(y - 0.5f) - (0.5f - r), 0f);
            return Edge((r - Mathf.Sqrt(dx * dx + dy * dy)) * Size);
        }, new Vector4(24f, 24f, 24f, 24f));

        /// <summary>A rounded-square outline (the gold frame around a selected slot).</summary>
        public static Sprite RoundedFrame => Get("rframe", (x, y) =>
        {
            float r = 0.16f;
            float dx = Mathf.Max(Mathf.Abs(x - 0.5f) - (0.5f - r), 0f);
            float dy = Mathf.Max(Mathf.Abs(y - 0.5f) - (0.5f - r), 0f);
            float d = r - Mathf.Sqrt(dx * dx + dy * dy);
            return Edge(d * Size) * Edge((0.05f - d) * Size);
        }, new Vector4(24f, 24f, 24f, 24f));

        /// <summary>A padlock (the locked level-4 slot).</summary>
        public static Sprite Padlock => Get("padlock", (x, y) =>
        {
            float body = Box(x, y, 0.22f, 0.10f, 0.78f, 0.56f);
            float shackleOuter = Circle(x, y - 0.12f, 0.24f, 0.5f, 0.56f);
            float shackleInner = Circle(x, y - 0.12f, 0.15f, 0.5f, 0.56f);
            float shackle = Mathf.Min(shackleOuter, 1f - shackleInner) * (y > 0.5f ? 1f : 0f);
            float legs = Mathf.Max(Box(x, y, 0.26f, 0.5f, 0.35f, 0.7f), Box(x, y, 0.65f, 0.5f, 0.74f, 0.7f));
            float keyhole = Circle(x, y, 0.06f, 0.5f, 0.36f);
            return Mathf.Clamp01(Mathf.Max(Mathf.Max(body, shackle), legs) - keyhole);
        });

        private delegate float Shape(float x, float y);

        private static Sprite Get(string key, Shape shape, Vector4 border = default)
        {
            if (cache.TryGetValue(key, out Sprite sprite) && sprite != null) return sprite;

            Texture2D tex = new Texture2D(Size, Size, TextureFormat.RGBA32, false)
            {
                name = "HudShape_" + key,
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear,
                hideFlags = HideFlags.DontSave
            };
            Color32[] pixels = new Color32[Size * Size];
            for (int y = 0; y < Size; y++)
            {
                for (int x = 0; x < Size; x++)
                {
                    float a = Mathf.Clamp01(shape((x + 0.5f) / Size, (y + 0.5f) / Size));
                    pixels[y * Size + x] = new Color32(255, 255, 255, (byte)(a * 255f));
                }
            }
            tex.SetPixels32(pixels);
            tex.Apply(false, true);

            sprite = Sprite.Create(tex, new Rect(0, 0, Size, Size), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, border);
            sprite.name = tex.name;
            sprite.hideFlags = HideFlags.DontSave;
            cache[key] = sprite;
            return sprite;
        }

        // 1 inside, 0 outside, a one-pixel soft edge
        private static float Edge(float signedPixels) => Mathf.Clamp01(signedPixels + 0.5f);

        private static float Circle(float x, float y, float radius, float cx = 0.5f, float cy = 0.5f)
        {
            float d = Mathf.Sqrt((x - cx) * (x - cx) + (y - cy) * (y - cy));
            return Edge((radius - d) * Size);
        }

        private static float Box(float x, float y, float x0, float y0, float x1, float y1)
        {
            return Edge(Mathf.Min(Mathf.Min(x - x0, x1 - x), Mathf.Min(y - y0, y1 - y)) * Size);
        }
    }
}
