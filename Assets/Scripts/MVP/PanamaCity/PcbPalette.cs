using System.Collections.Generic;
using UnityEngine;

namespace DripKings.MVP.PanamaCity
{
    public enum PcbRole
    {
        Asphalt,
        Kerb,
        Sidewalk,
        PaintWhite,
        PaintYellow,
        Sand,
        DuneGrass,
        Water,
        Foam,
        Roof,
        Concrete,
        Metal,
        DarkMetal,
        Wood,
        PalmTrunk,
        PalmLeaf,
        Glass,
        FacadeLight,
        FacadeWarm,
        FacadePink,
        StuccoWhite,
        StuccoCream,
        NeonTeal,
        Checker,
        CarPaintA,
        CarPaintB,
        CarPaintC
    }

    /// <summary>
    /// One shared material per surface family, plus small procedurally generated
    /// textures. No imported art is required, and every textured surface uses world
    /// UVs so a combined city mesh tiles correctly without per-object texture setup.
    /// </summary>
    public sealed class PcbPalette
    {
        private readonly Dictionary<PcbRole, Material> materials = new Dictionary<PcbRole, Material>();
        private readonly Dictionary<Texture2D, Color32[]> sources = new Dictionary<Texture2D, Color32[]>();
        private readonly List<Texture2D> textures = new List<Texture2D>();
        private readonly List<Material> owned = new List<Material>();

        public PcbPalette()
        {
            Texture2D asphalt = NoiseTexture("PCB Asphalt", new Color32(41, 43, 48, 255), 20,
                new Color32(120, 118, 112, 255), 0.004f, 11);
            Texture2D concrete = NoiseTexture("PCB Concrete", new Color32(168, 164, 155, 255), 14,
                new Color32(94, 92, 88, 255), 0.002f, 23);
            Texture2D sand = SandTexture();
            Texture2D dune = NoiseTexture("PCB Dune Grass", new Color32(112, 124, 74, 255), 26,
                new Color32(58, 72, 42, 255), 0.003f, 37);
            Texture2D water = WaterTexture();
            Texture2D wood = PlankTexture();
            Texture2D checker = CheckerTexture();
            Texture2D roof = NoiseTexture("PCB Roof Gravel", new Color32(122, 120, 118, 255), 22,
                new Color32(70, 70, 72, 255), 0.002f, 53);
            Texture2D facadeLight = FacadeTexture("PCB Facade Light", new Color32(238, 236, 228, 255),
                new Color32(64, 96, 118, 255), 71);
            Texture2D facadeWarm = FacadeTexture("PCB Facade Warm", new Color32(224, 204, 172, 255),
                new Color32(52, 82, 104, 255), 83);
            Texture2D facadePink = FacadeTexture("PCB Facade Pink", new Color32(232, 198, 190, 255),
                new Color32(58, 88, 110, 255), 97);

            Add(PcbRole.Asphalt, new Color32(150, 150, 150, 255), 0.22f, 0f, asphalt, 1f / 9f, 3.2f);
            Add(PcbRole.Kerb, new Color32(196, 192, 184, 255), 0.15f, 0f, concrete, 1f / 4f, 2.4f);
            Add(PcbRole.Sidewalk, new Color32(206, 202, 194, 255), 0.16f, 0f, concrete, 1f / 6f, 2.6f);
            Add(PcbRole.PaintWhite, new Color32(242, 242, 236, 255), 0.28f, 0f, null, 1f);
            Add(PcbRole.PaintYellow, new Color32(238, 190, 62, 255), 0.28f, 0f, null, 1f);
            Add(PcbRole.Sand, new Color32(238, 222, 190, 255), 0.10f, 0f, sand, 1f / 8f, 1.6f);
            Add(PcbRole.DuneGrass, new Color32(150, 158, 96, 255), 0.06f, 0f, dune, 1f / 5f, 2.2f);
            Add(PcbRole.Water, new Color32(84, 168, 190, 255), 0.74f, 0.08f, water, 1f / 80f, 1.6f);
            Add(PcbRole.Foam, new Color32(236, 244, 246, 255), 0.42f, 0f, null, 1f);
            Add(PcbRole.Roof, new Color32(176, 174, 170, 255), 0.12f, 0f, roof, 1f / 5f, 2.4f);
            Add(PcbRole.Concrete, new Color32(178, 174, 166, 255), 0.14f, 0f, concrete, 1f / 8f, 2.4f);
            Add(PcbRole.Metal, new Color32(186, 192, 200, 255), 0.62f, 0.75f, null, 1f);
            Add(PcbRole.DarkMetal, new Color32(74, 78, 86, 255), 0.52f, 0.65f, null, 1f);
            Add(PcbRole.Wood, new Color32(176, 150, 120, 255), 0.10f, 0f, wood, 1f / 3f, 2f);
            Add(PcbRole.PalmTrunk, new Color32(126, 108, 86, 255), 0.05f, 0f, wood, 1f / 2f, 2f);
            Add(PcbRole.PalmLeaf, new Color32(74, 118, 62, 255), 0.10f, 0f, null, 1f);
            // Fronds are single quads; with back faces culled they vanish when the car
            // looks up at a palm. Rendering both faces costs nothing and saves the crown.
            MakeDoubleSided(materials[PcbRole.PalmLeaf]);
            // Dark and slightly rough: at 0.94 smoothness every window became a mirror of
            // the sky and tower bases read as cyan sheets at street level.
            Add(PcbRole.Glass, new Color32(58, 82, 100, 255), 0.80f, 0.22f, null, 1f);
            Add(PcbRole.FacadeLight, new Color32(255, 255, 255, 255), 0.35f, 0.02f, facadeLight, 1f / 3.6f, 2.2f);
            Add(PcbRole.FacadeWarm, new Color32(255, 255, 255, 255), 0.30f, 0.02f, facadeWarm, 1f / 3.6f, 2.2f);
            Add(PcbRole.FacadePink, new Color32(255, 255, 255, 255), 0.30f, 0.02f, facadePink, 1f / 3.6f, 2.2f);
            Add(PcbRole.StuccoWhite, new Color32(240, 238, 230, 255), 0.14f, 0f, null, 1f);
            Add(PcbRole.StuccoCream, new Color32(226, 206, 172, 255), 0.14f, 0f, null, 1f);
            Add(PcbRole.NeonTeal, new Color32(64, 226, 210, 255), 0.75f, 0.10f, null, 1f);
            Add(PcbRole.Checker, new Color32(255, 255, 255, 255), 0.30f, 0f, checker, 1f / 2f);
            Add(PcbRole.CarPaintA, new Color32(198, 40, 52, 255), 0.72f, 0.35f, null, 1f);
            Add(PcbRole.CarPaintB, new Color32(44, 92, 176, 255), 0.72f, 0.35f, null, 1f);
            Add(PcbRole.CarPaintC, new Color32(224, 224, 228, 255), 0.72f, 0.35f, null, 1f);
        }

        public Material Get(PcbRole role)
        {
            materials.TryGetValue(role, out Material material);
            return material;
        }

        private void Add(PcbRole role, Color color, float smoothness, float metallic,
            Texture2D map, float uvScale, float bump = 0f)
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null) shader = Shader.Find("Standard");
            if (shader == null) shader = Shader.Find("Sprites/Default");

            var material = new Material(shader) { name = "PCB " + role };
            if (material.HasProperty("_BaseColor")) material.SetColor("_BaseColor", color);
            if (material.HasProperty("_Color")) material.SetColor("_Color", color);
            if (material.HasProperty("_Smoothness")) material.SetFloat("_Smoothness", smoothness);
            if (material.HasProperty("_Glossiness")) material.SetFloat("_Glossiness", smoothness);
            if (material.HasProperty("_Metallic")) material.SetFloat("_Metallic", metallic);
            if (map != null)
            {
                // Mesh UVs are authored in metres; the material tiles that into texture repeats.
                var scale = new Vector2(uvScale, uvScale);
                if (material.HasProperty("_BaseMap"))
                {
                    material.SetTexture("_BaseMap", map);
                    material.SetTextureScale("_BaseMap", scale);
                }
                if (material.HasProperty("_MainTex"))
                {
                    material.SetTexture("_MainTex", map);
                    material.SetTextureScale("_MainTex", scale);
                }
                if (bump > 0f) ApplyNormalMap(material, map, scale, bump);
            }
            materials[role] = material;
            owned.Add(material);
        }

        private static void MakeDoubleSided(Material material)
        {
            if (material == null) return;
            // CullMode.Off. URP Lit exposes it as _CullMode; the Standard shader as _Cull.
            if (material.HasProperty("_CullMode")) material.SetFloat("_CullMode", 0f);
            if (material.HasProperty("_Cull")) material.SetFloat("_Cull", 0f);
        }

        /// <summary>
        /// Relief for a surface that would otherwise read as flat plastic. The height
        /// field is the albedo's own luminance, so every texture gets matching grain
        /// without a second authoring pass, and the result is a tangent-space normal map
        /// sized to exactly the same tiling as the base colour.
        /// </summary>
        private void ApplyNormalMap(Material material, Texture2D map, Vector2 scale, float strength)
        {
            if (!material.HasProperty("_BumpMap")) return;
            Texture2D normal = NormalMap(map, strength);
            if (normal == null) return;

            material.SetTexture("_BumpMap", normal);
            material.SetTextureScale("_BumpMap", scale);
            if (material.HasProperty("_BumpScale")) material.SetFloat("_BumpScale", 1f);
            material.EnableKeyword("_NORMALMAP");
        }

        private Texture2D NormalMap(Texture2D source, float strength)
        {
            if (!sources.TryGetValue(source, out Color32[] pixels)) return null;
            int size = source.width;
            var result = new Color32[size * size];
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                // Wrap the samples so the tile still seams correctly.
                float left = Luminance(pixels[y * size + (x - 1 + size) % size]);
                float right = Luminance(pixels[y * size + (x + 1) % size]);
                float down = Luminance(pixels[((y - 1 + size) % size) * size + x]);
                float up = Luminance(pixels[((y + 1) % size) * size + x]);

                var normal = new Vector3((left - right) * strength, (down - up) * strength, 1f).normalized;
                result[y * size + x] = new Color32(
                    (byte)Mathf.Clamp(Mathf.RoundToInt((normal.x * 0.5f + 0.5f) * 255f), 0, 255),
                    (byte)Mathf.Clamp(Mathf.RoundToInt((normal.y * 0.5f + 0.5f) * 255f), 0, 255),
                    (byte)Mathf.Clamp(Mathf.RoundToInt((normal.z * 0.5f + 0.5f) * 255f), 0, 255),
                    255);
            }
            return Finish(source.name + " Normal", result, size);
        }

        private static float Luminance(Color32 color)
            => (color.r * 0.299f + color.g * 0.587f + color.b * 0.114f) / 255f;

        public void Dispose()
        {
            foreach (Material material in owned)
                Discard(material);
            foreach (Texture2D texture in textures)
                Discard(texture);
            owned.Clear();
            textures.Clear();
            sources.Clear();
            materials.Clear();
        }

        private static void Discard(Object target)
        {
            if (target == null) return;
            if (Application.isPlaying) Object.Destroy(target);
            else Object.DestroyImmediate(target);
        }

        private Texture2D Finish(string name, Color32[] pixels, int size)
        {
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, true)
            {
                name = name,
                wrapMode = TextureWrapMode.Repeat,
                filterMode = FilterMode.Bilinear,
                anisoLevel = 4
            };
            texture.SetPixels32(pixels);
            texture.Apply(true, false);
            textures.Add(texture);
            sources[texture] = pixels;
            return texture;
        }

        private static float Hash(int x, int y, int seed)
        {
            unchecked
            {
                int h = x * 374761393 + y * 668265263 + seed * 1274126177;
                h = (h ^ (h >> 13)) * 1274126177;
                h ^= h >> 16;
                return (h & 0x7fffffff) / (float)0x7fffffff;
            }
        }

        private Texture2D NoiseTexture(string name, Color32 baseColor, int spread,
            Color32 speckColor, float speckDensity, int seed)
        {
            const int size = 128;
            var pixels = new Color32[size * size];
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float noise = Hash(x, y, seed) - 0.5f;
                int offset = Mathf.RoundToInt(noise * spread);
                Color32 color = new Color32(
                    (byte)Mathf.Clamp(baseColor.r + offset, 0, 255),
                    (byte)Mathf.Clamp(baseColor.g + offset, 0, 255),
                    (byte)Mathf.Clamp(baseColor.b + offset, 0, 255),
                    baseColor.a);
                if (Hash(x, y, seed + 991) < speckDensity) color = speckColor;
                pixels[y * size + x] = color;
            }
            return Finish(name, pixels, size);
        }

        private Texture2D SandTexture()
        {
            const int size = 128;
            var pixels = new Color32[size * size];
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float grain = Hash(x, y, 17) - 0.5f;
                // Subtle wind ripple; heavy banding reads as corduroy, not sand.
                float ripple = Mathf.Sin((x * 0.7f + y * 0.3f)) * 0.012f;
                float value = 0.94f + grain * 0.09f + ripple;
                byte r = (byte)Mathf.Clamp(value * 244f, 0, 255);
                byte g = (byte)Mathf.Clamp(value * 232f, 0, 255);
                byte b = (byte)Mathf.Clamp(value * 208f, 0, 255);
                pixels[y * size + x] = (Hash(x, y, 41) < 0.012f)
                    ? new Color32(210, 196, 166, 255)
                    : new Color32(r, g, b, 255);
            }
            return Finish("PCB Sand", pixels, size);
        }

        private Texture2D WaterTexture()
        {
            const int size = 128;
            var pixels = new Color32[size * size];
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                // Two swells on different headings plus fine chop. A single sine tiles
                // into an obvious quilt once the plane runs to the horizon.
                float swell = Mathf.Sin((x * 0.13f + y * 0.05f)) * 0.5f
                            + Mathf.Sin((y * 0.17f - x * 0.06f)) * 0.5f;
                float chop = (Hash(x, y, 7) - 0.5f);
                float value = 0.70f + swell * 0.10f + chop * 0.10f;
                pixels[y * size + x] = new Color32(
                    (byte)Mathf.Clamp(value * 96f, 0, 255),
                    (byte)Mathf.Clamp(value * 196f, 0, 255),
                    (byte)Mathf.Clamp(value * 212f, 0, 255),
                    255);
            }
            return Finish("PCB Water", pixels, size);
        }

        private Texture2D PlankTexture()
        {
            const int size = 128;
            var pixels = new Color32[size * size];
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                int plank = y / 16;
                float shade = 0.86f + Hash(plank, 3, 61) * 0.18f;
                float grain = (Hash(x, y, 19) - 0.5f) * 0.12f;
                bool gap = y % 16 == 0;
                float value = gap ? 0.45f : shade + grain;
                pixels[y * size + x] = new Color32(
                    (byte)Mathf.Clamp(value * 206f, 0, 255),
                    (byte)Mathf.Clamp(value * 174f, 0, 255),
                    (byte)Mathf.Clamp(value * 132f, 0, 255),
                    255);
            }
            return Finish("PCB Wood", pixels, size);
        }

        private Texture2D CheckerTexture()
        {
            const int size = 128;
            var pixels = new Color32[size * size];
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                bool light = ((x / 16) + (y / 16)) % 2 == 0;
                pixels[y * size + x] = light
                    ? new Color32(244, 244, 240, 255)
                    : new Color32(26, 28, 34, 255);
            }
            return Finish("PCB Checker", pixels, size);
        }

        /// <summary>
        /// One tile covers 3.6 m of height and about 4.8 m of width: one condo floor
        /// with two window bays. Stucco spandrel below, glass with a sky reflection above.
        /// </summary>
        private Texture2D FacadeTexture(string name, Color32 stucco, Color32 glass, int seed)
        {
            const int size = 128;
            var pixels = new Color32[size * size];
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float noise = (Hash(x, y, seed) - 0.5f) * 0.07f;
                Color32 color = Shade(stucco, noise);

                // Window bays: 8..56 and 72..120 horizontally, 26..104 vertically.
                bool inBay = (x >= 8 && x <= 56) || (x >= 72 && x <= 120);
                bool inRow = y >= 26 && y <= 104;
                if (inBay && inRow)
                {
                    float vertical = (y - 26) / 78f;
                    // Sky reflection is strongest at the top of the glass.
                    Color32 reflection = Color32.Lerp(glass, new Color32(180, 214, 228, 255), vertical * 0.55f);
                    color = Shade(reflection, noise * 0.5f);
                    bool mullion = x % 64 == 62 || x % 64 == 63;
                    if (mullion) color = Shade(stucco, -0.12f);
                }
                else if (y < 26 && y > 18)
                {
                    color = Shade(stucco, -0.16f); // sill shadow
                }
                else if (y <= 12)
                {
                    color = Shade(stucco, -0.10f); // floor separation band
                }

                pixels[y * size + x] = color;
            }
            return Finish(name, pixels, size);
        }

        private static Color32 Shade(Color32 color, float amount)
        {
            return new Color32(
                (byte)Mathf.Clamp(color.r * (1f + amount), 0, 255),
                (byte)Mathf.Clamp(color.g * (1f + amount), 0, 255),
                (byte)Mathf.Clamp(color.b * (1f + amount), 0, 255),
                color.a);
        }
    }
}
