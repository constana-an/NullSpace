using UnityEngine;

namespace NullSpace.Puzzles
{
    /// <summary>
    /// Ch6 §1.4 greybox steam look shared by <see cref="GreyboxSteamPresenter"/> and <see cref="IceBlock"/>: a generated
    /// 2×2 atlas of soft, billowy, self-shaded cloud puffs (no texture asset) and the particle material made from the
    /// level's steam material. Steam is grey-white and translucent with a darker underside, so it reads as vapour (a
    /// thing in the room) rather than as a shaft of light. The inn bakes the same pixels for its melt effects.
    /// </summary>
    public static class SteamLook
    {
        /// <summary>Atlas tiles per side (<see cref="ParticleSystem.TextureSheetAnimationModule"/> picks one per puff).</summary>
        public const int Tiles = 2;
        /// <summary>Lit side / shadow side of a puff (multiplied by the per-puff start colour).</summary>
        public static readonly Color PuffTint = new Color(0.95f, 0.955f, 0.96f, 1f);

        const int TileSize = 96;
        public const int AtlasSize = TileSize * Tiles;
        static Texture2D s_Atlas;

        /// <summary>A per-use copy of the steam material with the puff atlas and the grey-white tint.</summary>
        public static Material PuffMaterial(Material template, Texture2D atlas = null)
        {
            if (template == null) return null;
            var material = new Material(template) { name = template.name + "_Puffs" };
            if (material.HasProperty("_BaseMap")) material.SetTexture("_BaseMap", atlas != null ? atlas : Atlas());
            if (material.HasProperty("_BaseColor")) material.SetColor("_BaseColor", PuffTint);
            return material;
        }

        /// <summary>Lets a particle system pick a random puff of the atlas per particle (no animation).</summary>
        public static void RandomTile(ParticleSystem system)
        {
            var sheet = system.textureSheetAnimation;
            sheet.enabled = true;
            sheet.mode = ParticleSystemAnimationMode.Grid;
            sheet.numTilesX = Tiles;
            sheet.numTilesY = Tiles;
            sheet.animation = ParticleSystemAnimationType.WholeSheet;
            sheet.frameOverTime = new ParticleSystem.MinMaxCurve(0f);
            sheet.startFrame = new ParticleSystem.MinMaxCurve(0f, Tiles * Tiles - 0.001f);
            sheet.cycleCount = 1;
        }

        /// <summary>The 2×2 puff atlas (generated once, deterministic).</summary>
        public static Texture2D Atlas()
        {
            if (s_Atlas != null) return s_Atlas;
            s_Atlas = new Texture2D(AtlasSize, AtlasSize, TextureFormat.RGBA32, false)
            {
                wrapMode = TextureWrapMode.Clamp,
                name = "SteamPuffAtlas",
                hideFlags = HideFlags.DontSave
            };
            s_Atlas.SetPixels32(AtlasPixels());
            s_Atlas.Apply(false, true);
            return s_Atlas;
        }

        public static Color32[] AtlasPixels()
        {
            const int tile = TileSize, n = AtlasSize;
            var pixels = new Color32[n * n];
            for (int ty = 0; ty < Tiles; ty++)
                for (int tx = 0; tx < Tiles; tx++)
                {
                    int seed = 17 + ty * Tiles + tx;
                    // 4–6 overlapping lobes make a cauliflower outline instead of a clean disc.
                    var rng = new System.Random(seed * 7919);
                    int lobes = 4 + rng.Next(3);
                    var lx = new float[lobes]; var ly = new float[lobes]; var lr = new float[lobes];
                    for (int i = 0; i < lobes; i++)
                    {
                        float a = (float)(rng.NextDouble() * Mathf.PI * 2.0);
                        float d = i == 0 ? 0f : 0.18f + 0.22f * (float)rng.NextDouble();
                        lx[i] = Mathf.Cos(a) * d; ly[i] = Mathf.Sin(a) * d - 0.05f;
                        lr[i] = i == 0 ? 0.5f : 0.26f + 0.16f * (float)rng.NextDouble();
                    }
                    for (int y = 0; y < tile; y++)
                        for (int x = 0; x < tile; x++)
                        {
                            float u = (x + 0.5f) / tile * 2f - 1f, v = (y + 0.5f) / tile * 2f - 1f;
                            float density = 0f;
                            for (int i = 0; i < lobes; i++)
                            {
                                float dx = (u - lx[i]) / lr[i], dy = (v - ly[i]) / lr[i];
                                density = Mathf.Max(density, Mathf.Clamp01(1f - Mathf.Sqrt(dx * dx + dy * dy)));
                            }
                            float edge = Mathf.Clamp01(1f - Mathf.Sqrt(u * u + v * v)); // never touch the tile border
                            float fbm = Fbm(u * 2.2f + seed * 3.1f, v * 2.2f - seed * 1.7f);
                            float body = Mathf.Clamp01(density * 1.3f + (fbm - 0.5f) * 0.5f) * Smooth(0f, 0.45f, edge);
                            float alpha = Smooth(0f, 0.9f, body) * (0.7f + 0.3f * fbm);
                            // Fake top light: brighter upper side, greyer belly, a little noise in the shading.
                            float shade = Mathf.Clamp01(0.9f + 0.08f * v + 0.1f * (fbm - 0.5f) + 0.04f * density);
                            byte c = (byte)(shade * 255f);
                            pixels[(ty * tile + y) * n + tx * tile + x] = new Color32(c, c, (byte)Mathf.Min(255, c + 4), (byte)(alpha * 255f));
                        }
                }
            return pixels;
        }

        /// <summary>GLSL smoothstep (Mathf.SmoothStep is an interpolation between its first two arguments).</summary>
        static float Smooth(float e0, float e1, float x)
        {
            float t = Mathf.Clamp01((x - e0) / (e1 - e0));
            return t * t * (3f - 2f * t);
        }

        static float Fbm(float x, float y)
        {
            float sum = 0f, amp = 0.5f, freq = 1f;
            for (int o = 0; o < 4; o++)
            {
                sum += amp * Mathf.PerlinNoise(x * freq + 31.7f, y * freq + 47.3f);
                amp *= 0.5f; freq *= 2.1f;
            }
            return sum / 0.9375f;
        }
    }
}
