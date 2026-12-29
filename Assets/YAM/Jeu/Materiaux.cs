using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Yam
{
    /// Matériaux partagés, nommés comme dans la v0.5. La couleur vient des sommets.
    public static class Materiaux
    {
        static readonly Dictionary<string, Material> Cache = new Dictionary<string, Material>();
        static readonly int Grain = Shader.PropertyToID("_YamGrain");

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Reset() => Cache.Clear();

        public static Shader Shader_(string name) => Resources.Load<Shader>("Shaders/" + name);

        /// Matériau `id`. `see` donne sa version translucide, pour laisser voir ce qu'il cache.
        public static Material Get(string id, bool see = false)
        {
            var key = see ? id + "~" : id;
            if (Cache.TryGetValue(key, out var m) && m != null) return m;
            if (Cache.Count == 0) Shader.SetGlobalTexture(Grain, Noise());
            m = Make(id);
            m.name = key;
            if (see && m.HasProperty("_Alpha")) Clear(m, 0.3f);
            return Cache[key] = m;
        }

        /// Teinte des feuillages, de l'herbe, des pavés et des murs, propre à chaque monde. Vide : les couleurs d'origine.
        public static void Season(Obj tints)
        {
            foreach (var id in new[] { "leaf", "grass", "stone", "wall" })
                foreach (var see in new[] { false, true })
                {
                    var tint = tints?.L(id);
                    var c = tint == null ? Color.clear : Catalogue.Col(tint[0]).linear;
                    if (tint != null) c.a = System.Convert.ToSingle(tint[1]);
                    Get(id, see).SetVector("_Overlay", c);
                }
        }

        public static Material Veil(Color c)
        {
            var m = new Material(Shader_("YamVoile"));
            m.SetColor("_Color", c);
            return m;
        }

        static void Clear(Material m, float alpha)
        {
            m.SetFloat("_Src", (float)BlendMode.SrcAlpha);
            m.SetFloat("_Dst", (float)BlendMode.OneMinusSrcAlpha);
            m.SetFloat("_ZW", 0);
            m.SetFloat("_Alpha", alpha);
            m.renderQueue = (int)RenderQueue.Transparent;
            m.SetShaderPassEnabled("DepthOnly", false);
            m.SetShaderPassEnabled("DepthNormals", false);
        }

        static Material Make(string id)
        {
            if (id == "water") return new Material(Shader_("YamEau"));
            var m = new Material(Shader_("YamObjet"));
            void Set(float rough, float rim = 0, float tint = 0, float metal = 0)
            {
                m.SetFloat("_Smoothness", 1 - rough);
                m.SetFloat("_Rim", rim);
                m.SetFloat("_RimTint", tint);
                m.SetFloat("_Metallic", metal);
            }
            void Detail(float grain, float bump, Vector3 scale, bool world = false)
            {
                m.SetFloat("_Grain", grain);
                m.SetFloat("_Bump", bump);
                m.SetVector("_GrainScale", scale);
                m.SetFloat("_World", world ? 1 : 0);
            }
            Set(0.75f);
            if (id.StartsWith("glow"))
            {
                var c = Catalogue.Col(id.Substring(5)).linear;
                m.SetColor("_Emission", c * 1.5f);
                c.a = 1;
                m.SetVector("_Overlay", c); // la lumière garde sa couleur, quelle que soit celle des sommets
            }
            switch (id)
            {
                case "skin": Set(0.55f, 0.35f, 0.7f); break;
                case "hair": Set(0.42f, 0.3f, 0.8f); break;
                case "cloth": Set(0.92f, 0.22f, 0.9f); break;
                case "sofa": Set(0.92f, 0.22f, 0.9f); Detail(0, 0.35f, Vector3.one * 5); break;
                case "gloss": Set(0.12f); break;
                case "plastic": Set(0.38f); break;
                case "rubber": Set(0.9f); break;
                case "metal": Set(0.32f, 0, 0, 0.85f); break;
                case "wood": Set(0.62f); Detail(0.5f, 0, new Vector3(0.35f, 2.2f, 2.2f)); break;
                case "asphalt": Set(0.95f); Detail(0.5f, 0, Vector3.one * 0.6f, true); break;
                case "stone": Set(0.88f); Detail(0.5f, 0.4f, Vector3.one * 0.8f); break;
                case "grass": Set(1); Detail(0.5f, 0, Vector3.one * 0.25f, true); break;
                case "wall": Set(0.95f); Detail(0, 0.18f, Vector3.one * 2.4f); break;
                case "leaf": Set(0.85f, 0.4f, 0.9f); break;
                case "window": case "window_lit": Set(0.12f); break;
                case "glass": Set(0.06f); Clear(m, 1); break;
                case "gold": Set(0.25f, 0, 0, 0.7f); m.SetColor("_Emission", Catalogue.Col("c98a10").linear * 0.5f); break;
                case "cloud": Set(1); m.SetColor("_Emission", new Color(0.42f, 0.4f, 0.42f).linear); m.SetFloat("_Shadowless", 1); break;
            }
            return m;
        }

        /// Bruit doux répétable : valeur en rouge, pente en vert et bleu.
        static Texture2D Noise()
        {
            const int n = 256;
            var h = new float[n * n];
            float low = 9, high = -9;
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float v = 0;
                    for (int o = 0, cells = 6; o < 4; o++, cells *= 2) v += Periodic(x * cells / (float)n, y * cells / (float)n, cells, o * 37) / (1 << o);
                    h[y * n + x] = v;
                    low = Mathf.Min(low, v);
                    high = Mathf.Max(high, v);
                }
            var px = new Color32[n * n];
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float v = h[y * n + x], dx = h[y * n + (x + 1) % n] - v, dy = h[(y + 1) % n * n + x] - v;
                    px[y * n + x] = new Color(Mathf.InverseLerp(low, high, v), Mathf.Clamp01(0.5f + dx * 4), Mathf.Clamp01(0.5f + dy * 4));
                }
            var t = new Texture2D(n, n, TextureFormat.RGBA32, true, true) { wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Trilinear, anisoLevel = 8, name = "Grain" };
            t.SetPixels32(px);
            t.Apply(true, true);
            return t;
        }

        static float Periodic(float x, float y, int cells, int seed)
        {
            int a = Mathf.FloorToInt(x), b = Mathf.FloorToInt(y);
            float u = x - a, v = y - b;
            float H(int i, int k)
            {
                uint q = (uint)((i % cells) * 374761393 + (k % cells) * 668265263 + seed * 1442695041);
                q = (q ^ (q >> 13)) * 1274126177;
                return ((q ^ (q >> 16)) & 0xffff) / 65535f;
            }
            u = u * u * (3 - 2 * u);
            v = v * v * (3 - 2 * v);
            return Mathf.Lerp(Mathf.Lerp(H(a, b), H(a + 1, b), u), Mathf.Lerp(H(a, b + 1), H(a + 1, b + 1), u), v);
        }
    }
}
