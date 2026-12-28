using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.Rendering;

namespace Yam
{
    /// Retouche d'une matière : tout est facultatif.
    public class Facon
    {
        public int Finish = -1, Motif;
        public Color? Color, LayerColor;
        public Color Color2 = UnityEngine.Color.white;
        public float Ref = 0.6f, Size = 7, LayerRef = 0.3f, PrintSize = 4;
        public Vector3? Tone;
        public Texture2D Layer, Print;
        public bool Plain => Finish <= 0 && Tone == null && Layer == null && Print == null && Color == null;
    }

    /// Matériaux des avatars : dessin d'origine du modèle, puis version teinte, à motif ou brillante.
    /// Le matériau d'origine n'est jamais modifié.
    public static class Matiere
    {
        static readonly Dictionary<string, Texture2D> Pictures = new Dictionary<string, Texture2D>();
        static Texture2D _clear, _flat;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Reset() { Pictures.Clear(); _clear = _flat = null; }

        static Texture2D Dot(Color c, bool linear)
        {
            var t = new Texture2D(1, 1, TextureFormat.RGBA32, false, linear);
            t.SetPixel(0, 0, c);
            t.Apply();
            return t;
        }

        static Material New(string shader)
        {
            var m = new Material(Materiaux.Shader_(shader));
            m.SetTexture("_Layer", _clear ??= Dot(new Color(0, 0, 0, 0), false));
            m.SetTexture("_PrintTex", _clear);
            m.SetTexture("_NormalTex", _flat ??= Dot(new Color(0.5f, 0.5f, 1), true));
            return m;
        }

        /// Texture de mesures plutôt que de couleurs.
        public static bool Data(string slot) => slot == "_NormalTex" || slot == "_ShiftTex" || slot == "_OutlineTex" || slot == "_UvMask" || slot == "_MetalTex";

        public static Material Make(Vrm.Toon t, Modele from)
        {
            var m = New(t.Plain ? "YamTissu" : "YamToon");
            foreach (var c in t.Colors) m.SetColor(c.Key, c.Value);
            foreach (var f in t.Floats) m.SetFloat(f.Key, f.Value);
            foreach (var v in t.Vectors) m.SetVector(v.Key, v.Value);
            foreach (var x in t.Textures)
            {
                var tex = x.Value < 0 ? null : from.Texture(x.Value, Data(x.Key), x.Key == "_MatcapTex");
                if (tex == null) continue;
                m.SetTexture(x.Key, tex);
                if (x.Key == "_NormalTex") m.SetFloat("_Bumped", 1);
            }
            if (t.Unlit) m.SetFloat("_Unlit", 1);
            m.SetFloat("_Mask", t.Mode == "MASK" ? 1 : 0);
            m.SetFloat("_Cull", t.Cull);
            m.SetFloat("_OutlineScreen", t.Outline == "screenCoordinates" ? 1 : 0);
            bool edge = !t.Plain && t.Outline != "none" && t.Mode != "BLEND" && t.Floats.TryGetValue("_OutlineWidth", out float w) && w > 0;
            m.SetShaderPassEnabled("SRPDefaultUnlit", edge);
            m.renderQueue = (int)(t.Mode == "MASK" ? RenderQueue.AlphaTest : RenderQueue.Geometry);
            if (t.Mode == "BLEND") See(m, t.ZWrite, Mathf.Clamp(t.Order, 1, 100));
            return m;
        }

        static void See(Material m, bool write, int order)
        {
            m.SetFloat("_Src", (float)BlendMode.SrcAlpha);
            m.SetFloat("_Dst", (float)BlendMode.OneMinusSrcAlpha);
            m.SetFloat("_ZW", write ? 1 : 0);
            m.renderQueue = (int)RenderQueue.Transparent + order;
            foreach (var p in new[] { "ShadowCaster", "DepthNormals", "DepthOnly" }) m.SetShaderPassEnabled(p, false);
        }

        public static Texture2D Drawing(string name)
        {
            var key = "yam:" + name;
            if (Pictures.TryGetValue(key, out var t) && t != null) return t;
            return Pictures[key] = Image2D.Open(Path.Combine(Catalogue.Root, "fashion", name + ".png")).Upload(name.StartsWith("motif"));
        }

        /// Image choisie par le joueur, réduite à 2048 pixels au plus.
        public static Texture2D Picture(string path)
        {
            if (!File.Exists(path) || new FileInfo(path).Length > 40L * 1024 * 1024) return null;
            var key = path + "|" + File.GetLastWriteTimeUtc(path).Ticks;
            if (Pictures.TryGetValue(key, out var t) && t != null) return t;
            return Pictures[key] = Image2D.Open(path).Upload(false);
        }

        /// Nouvelle matière d'après l'originale. À détruire avec l'avatar qui la porte.
        public static Material Dress(Material from, Facon how)
        {
            from ??= New("YamTissu");
            var m = new Material(from);
            // Les passes coupées ne sont pas toujours recopiées avec le matériau.
            foreach (var p in new[] { "SRPDefaultUnlit", "ShadowCaster", "DepthNormals", "DepthOnly" }) m.SetShaderPassEnabled(p, from.GetShaderPassEnabled(p));
            if (how == null || how.Plain) return m;
            if (how.Finish >= 2)
            {
                m.shader = Materiaux.Shader_("YamTissu");
                m.SetFloat("_Finish", how.Finish);
            }
            else if (from.shader.name == "YAM/Tissu")
            {
                // Matériau standard d'un GLB, redessiné en ombrage doux pour être teint.
                var c = from.GetColor("_BaseColor");
                m.shader = Materiaux.Shader_("YamToon");
                m.SetColor("_ShadeColor", new Color(c.r * 0.72f, c.g * 0.68f, c.b * 0.76f));
                m.SetTexture("_ShadeTex", from.GetTexture("_BaseTex"));
                m.SetFloat("_Toony", 0.4f);
                m.SetShaderPassEnabled("SRPDefaultUnlit", false);
            }
            m.renderQueue = from.renderQueue;
            m.SetFloat("_Dressed", 1);
            if (how.Color is Color dye)
            {
                m.SetFloat("_DyeOn", 1);
                m.SetColor("_Dye", dye);
                m.SetColor("_Dye2", how.Color2);
                m.SetFloat("_DyeRef", how.Ref);
                if (how.Motif > 0)
                {
                    m.SetTexture("_Motif", Drawing("motif_" + how.Motif));
                    m.SetFloat("_MotifSize", how.Motif == 8 ? -1 : how.Size);
                }
            }
            if (how.Tone is Vector3 t) m.SetVector("_Tone", t);
            if (how.Layer != null)
            {
                m.SetTexture("_Layer", how.Layer);
                if (how.LayerColor is Color l)
                {
                    m.SetFloat("_LayerDye", 1);
                    m.SetColor("_LayerColor", l);
                    m.SetFloat("_LayerRef", how.LayerRef);
                }
            }
            if (how.Print != null)
            {
                m.SetTexture("_PrintTex", how.Print);
                m.SetFloat("_PrintSize", how.PrintSize);
                m.SetFloat("_DyeRef", how.Color == null ? 0.8f : how.Ref);
            }
            return m;
        }
    }
}
