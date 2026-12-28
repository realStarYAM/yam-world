using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

namespace Yam
{
    /// Panneau de verre liquide : flou du monde derrière, réfraction sur le biseau, reflets et ombre portée.
    /// Le mode « interface opaque » le rend lisible pour tous.
    public class Verre : VisualElement
    {
        static readonly List<Verre> All = new List<Verre>();
        const int Corner = 9, Around = Corner * 4;
        const float Pad = 18;
        // Distances au bord, de l'extérieur vers l'intérieur.
        static readonly float[] Out = { 17.5f, 13, 9, 6, 3.5f, 1.5f, 0 }, In = { -0.6f, 0.6f, 1.2f, 1.9f, 2.8f, 5, 9, 14, 20 };

        readonly float _radius, _tint;
        Vector2 _at;

        public Verre(VisualElement content, float radius = 26, float pad = 14, float tint = 0.52f)
        {
            _radius = radius;
            _tint = tint;
            style.paddingLeft = style.paddingRight = style.paddingTop = style.paddingBottom = pad;
            style.flexShrink = 0;
            Add(new Decor());
            if (content != null) Add(content);
            generateVisualContent += Draw;
            RegisterCallback<AttachToPanelEvent>(_ => All.Add(this));
            RegisterCallback<DetachFromPanelEvent>(_ => All.Remove(this));
        }

        static int _version = -1;

        /// L'image derrière dépend de la place du panneau : on redessine quand il bouge.
        public static void Follow()
        {
            bool moves = Decor.Tick(Time.unscaledDeltaTime);
            bool all = _version != Flou.Version || moves && Ui.T.Rgb;
            _version = Flou.Version;
            foreach (var v in All)
            {
                if (moves && Ui.T.Motif != "") v[0].MarkDirtyRepaint();
                var at = v.worldBound.position + v.worldBound.size * 7;
                if (!all && at == v._at) continue;
                v._at = at;
                v.MarkDirtyRepaint();
            }
        }

        public static void Refresh() { foreach (var v in All) { v.MarkDirtyRepaint(); v[0].MarkDirtyRepaint(); } }

        static float Box(Vector2 p, Vector2 half, float r)
        {
            var q = new Vector2(Mathf.Abs(p.x), Mathf.Abs(p.y)) - half + Vector2.one * r;
            return Vector2.Max(q, Vector2.zero).magnitude + Mathf.Min(Mathf.Max(q.x, q.y), 0) - r;
        }

        void Draw(MeshGenerationContext c)
        {
            var size = contentRect.size + new Vector2(resolvedStyle.paddingLeft + resolvedStyle.paddingRight, resolvedStyle.paddingTop + resolvedStyle.paddingBottom);
            if (size.x < 4 || size.y < 4 || float.IsNaN(size.x)) return;
            var half = size * 0.5f;
            var look = Ui.T;
            float r = Mathf.Min(_radius * look.Radius, Mathf.Min(half.x, half.y)), bevel = Mathf.Min(20, Mathf.Min(size.x, size.y) * 0.4f);

            // Point du contour décalé de `inset` vers l'intérieur, et sa normale.
            (Vector2 p, Vector2 n) Edge(int k, float inset)
            {
                int q = k / Corner;
                float a = (q * 90 + 90f * (k % Corner) / (Corner - 1)) * Mathf.Deg2Rad, left = Mathf.Max(r - inset, 0);
                var n = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
                var center = new Vector2(q == 0 || q == 3 ? 1 : -1, q < 2 ? 1 : -1) * Vector2.Max(half - Vector2.one * (inset + left), Vector2.zero);
                return (center + n * left, n);
            }

            void Rings(float[] insets, System.Func<Vector2, Vector2, float, Color> col, System.Func<Vector2, Vector2, float, Vector2> uv, Texture tex, bool fill)
            {
                int rings = insets.Length;
                var m = c.Allocate(rings * Around + (fill ? 1 : 0), (rings - 1) * Around * 6 + (fill ? Around * 3 : 0), tex);
                for (int i = 0; i < rings; i++)
                    for (int k = 0; k < Around; k++)
                    {
                        var (p, n) = Edge(k, insets[i]);
                        var o = p + half;
                        m.SetNextVertex(new Vertex { position = new Vector3(o.x, o.y, Vertex.nearZ), tint = col(p, n, insets[i]), uv = uv == null ? Vector2.zero : uv(o, n, insets[i]) });
                    }
                if (fill) m.SetNextVertex(new Vertex { position = new Vector3(half.x, half.y, Vertex.nearZ), tint = col(Vector2.zero, Vector2.zero, 99), uv = uv == null ? Vector2.zero : uv(half, Vector2.zero, 99) });
                void Tri(int x, int y, int z) { m.SetNextIndex((ushort)x); m.SetNextIndex((ushort)y); m.SetNextIndex((ushort)z); }
                for (int i = 0; i < rings - 1; i++)
                    for (int k = 0; k < Around; k++)
                    {
                        int a = i * Around + k, b = i * Around + (k + 1) % Around;
                        Tri(a, b, a + Around);
                        Tri(b, b + Around, a + Around);
                    }
                for (int k = 0; fill && k < Around; k++) Tri((rings - 1) * Around + k, (rings - 1) * Around + (k + 1) % Around, rings * Around);
            }

            // Couleur du liseré : unie, en dégradé, ou arc-en-ciel qui fait un tour en 16 secondes.
            Color Edged(Vector2 p, Vector2 n) => look.Rgb ? Color.HSVToRGB(Mathf.Repeat(Mathf.Atan2(p.y, p.x) / (2 * Mathf.PI) + Decor.Clock / 16, 1), 0.78f, 1) : Color.Lerp(look.Rim, look.Rim2, p.x / size.x + 0.5f);

            // Ombre portée, un peu plus bas que le panneau.
            var outer = System.Array.ConvertAll(Out, d => -d);
            Rings(outer, (p, n, d) =>
            {
                float s = 0.24f * look.Glow * Mathf.Exp(-Mathf.Max(Box(p - new Vector2(0, 5), half, r), 0) / (Pad * 0.3f)) * (1 - Calc.Step(Pad * 0.55f, Pad * 0.95f, -d));
                var k = look.Dark && look.Glow > 1.1f ? Edged(p, n) : look.Shadow; // thèmes lumineux : le halo prend la couleur du liseré
                return new Color(k.r, k.g, k.b, Mathf.Clamp01(s * 1.35f));
            }, null, null, false);

            var inner = System.Array.ConvertAll(In, d => d <= 2.8f ? d : 2.8f + (d - 2.8f) / 17.2f * (bevel - 2.8f));
            float Bend(float d) { float e = Calc.Step(-bevel, 0, -d); return e * e; }
            float Aa(float d) => d < 0 ? 0 : 1;
            float veil = Ui.GlassAlpha(_tint);
            var pic = Ui.Opaque ? null : Flou.Picture;
            if (pic != null)
            {
                var screen = panel.visualTree.worldBound.size;
                Rings(inner, (p, n, d) => new Color(1, 1, 1, Aa(d)), (o, n, d) =>
                {
                    var w = this.LocalToWorld(o) - n * Bend(d) * 26;
                    return new Vector2(w.x / screen.x, 1 - w.y / screen.y);
                }, pic, true);
            }
            else veil = 0.97f;
            Rings(inner, (p, n, d) =>
            {
                float a = veil * Mathf.Lerp(1, 0.62f, Bend(d));
                var glass = Color.Lerp(look.Tint, look.Tint2, p.y / size.y + 0.5f);
                return new Color(glass.r, glass.g, glass.b, (Ui.Dark && pic != null ? Ui.DarkAlpha(a) : a) * Aa(d));
            }, null, null, true);

            // Liseré : lumineux en haut à gauche, contre-reflet en bas à droite.
            var light = new Vector2(-0.55f, -0.83f).normalized;
            Rings(inner, (p, n, d) =>
            {
                float facing = Vector2.Dot(n, light), rim = Calc.Step(-2.6f, -0.9f, -d);
                float a = 0.03f * (1 - (p.y + half.y) / size.y) + rim * (0.12f + 0.5f * Mathf.Max(look.RimK - 1, 0) + 0.75f * Mathf.Pow(Mathf.Max(facing, 0), 2) + 0.38f * Mathf.Pow(Mathf.Max(-facing, 0), 3)) * (Ui.Dark ? 0.55f : 0.9f) * look.RimK;
                var k = Edged(p, n);
                return new Color(k.r, k.g, k.b, Mathf.Clamp01(a) * Aa(d));
            }, null, null, true);
        }
    }
}
