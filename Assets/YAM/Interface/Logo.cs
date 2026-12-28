using System.Collections.Generic;
using System.IO;
using System.Linq;
using Unity.VectorGraphics;
using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering;

namespace Yam
{
    /// Un logo SVG lu au lancement avec le module vectoriel d'Unity.
    /// Ses contours donnent deux images calculées par la carte graphique : la distance au bord (pour le verre et le morphing) et les couleurs.
    /// Remplacer le fichier dans StreamingAssets/yam/logos suffit pour changer de logo.
    public class Logo
    {
        public RenderTexture Distance { get; private set; }
        public RenderTexture Colours { get; private set; }

        class Trace { public int From, Count; public bool Odd; public Color[] Tints; public float[] Stops; public Vector3 U, V; public bool Radial; public float Opacity, Width; }

        static readonly int Lines = Shader.PropertyToID("_Lignes"), Range = Shader.PropertyToID("_Plage"), Tints = Shader.PropertyToID("_Teintes"), Stops = Shader.PropertyToID("_Reperes"),
            GradU = Shader.PropertyToID("_DegradeU"), GradV = Shader.PropertyToID("_DegradeV"), Shape_ = Shader.PropertyToID("_Forme"), Px = Shader.PropertyToID("_Pixel");
        const int MaxStops = 8;

        public static Logo Load(string name, Material mat, int side)
        {
            var logo = new Logo();
            SVGParser.SceneInfo svg;
            var text = File.ReadAllText(Path.Combine(Appareil.Donnees, "logos", name));
            using (var r = new StringReader(text)) svg = SVGParser.ImportSVG(r);
            bool even = text.Contains("evenodd"); // la règle pair-impair se perd à l'import des tracés en dégradé
            var clock = System.Diagnostics.Stopwatch.StartNew();
            var lines = new List<Vector4>();
            var traces = new List<Trace>();
            var view = svg.SceneViewport.width > 0 ? svg.SceneViewport : VectorUtils.ApproximateSceneNodeBounds(svg.Scene.Root);
            // Le dessin entier tient dans un carré de côté 1, quelle que soit sa forme.
            float k = 1 / Mathf.Max(view.width, view.height);
            var shift = new Vector2(0.5f, 0.5f) - view.center * k;
            foreach (var n in VectorUtils.WorldTransformedSceneNodes(svg.Scene.Root, svg.NodeOpacity))
                foreach (var s in n.Node.Shapes ?? new List<Shape>())
                {
                    if (s.Contours == null) continue;
                    var stroke = s.PathProps.Stroke;
                    if (s.Fill != null) Add(s, s.Fill, s.FillTransform, 0);
                    if (stroke != null && stroke.HalfThickness > 0) Add(s, stroke.Fill, stroke.FillTransform, stroke.HalfThickness * k);
                    void Add(Shape shape, IFill fill, Matrix2D fillAt, float width)
                    {
                        var t = new Trace { From = lines.Count, Odd = fill.Mode == FillMode.OddEven || even && fill is GradientFill, Opacity = n.WorldOpacity * fill.Opacity, Width = width };
                        Vector2 lo = Vector2.positiveInfinity, hi = Vector2.negativeInfinity;
                        foreach (var c in shape.Contours)
                        {
                            if (c.Segments == null || c.Segments.Length < 2) continue;
                            var pts = new List<Vector2>();
                            foreach (var b in VectorUtils.SegmentsInPath(c.Segments, c.Closed)) Flatten(b, pts);
                            foreach (var p in pts) (lo, hi) = (Vector2.Min(lo, p), Vector2.Max(hi, p));
                            for (int i = 0; i < pts.Count; i++)
                            {
                                if (i == pts.Count - 1 && width > 0 && !c.Closed) break;
                                Vector2 a = At(pts[i]), z = At(pts[(i + 1) % pts.Count]);
                                if (a != z) lines.Add(new Vector4(a.x, a.y, z.x, z.y));
                            }
                        }
                        t.Count = lines.Count - t.From;
                        if (t.Count == 0) return;
                        if (fill is GradientFill g && g.Stops.Length > 0)
                        {
                            var stops = g.Stops.Take(MaxStops).ToArray();
                            (t.Tints, t.Stops, t.Radial) = (stops.Select(x => x.Color).ToArray(), stops.Select(x => x.StopPercentage).ToArray(), g.Type == GradientFillType.Radial);
                            // Le dégradé est affine : trois points suffisent pour le connaître partout.
                            var back = n.WorldTransform.Inverse();
                            var size = Vector2.Max(hi - lo, Vector2.one * 1e-5f);
                            Vector2 Uv(Vector2 q) { var p = back.MultiplyPoint((q - shift) / k); return fillAt.MultiplyPoint((p - lo) / size); }
                            Vector2 o = Uv(Vector2.zero), x1 = Uv(Vector2.right) - o, y1 = Uv(Vector2.up) - o;
                            (t.U, t.V) = (new Vector3(x1.x, y1.x, o.x), new Vector3(x1.y, y1.y, o.y));
                        }
                        else (t.Tints, t.Stops) = (new[] { fill is SolidFill f ? f.Color : Color.white }, new[] { 0f });
                        traces.Add(t);
                    }
                    Vector2 At(Vector2 p) => (Vector2)n.WorldTransform.MultiplyPoint(p) * k + shift;
                }
            // La distance ne compte que le vrai contour de l'ensemble, pas les arêtes cachées sous d'autres tracés.
            var edge = new Trace { From = lines.Count, Odd = true, Opacity = 1, Tints = new[] { Color.white }, Stops = new[] { 0f } };
            lines.AddRange(Outline(lines, traces.Where(t => t.Width == 0).ToList()));
            edge.Count = lines.Count - edge.From;
            logo.Draw(lines, traces, edge, mat, side);
            Debug.Log($"YAM logo {name} : {traces.Count} tracés, {lines.Count} segments, {traces.Count(t => t.Odd)} pair-impair, {clock.ElapsedMilliseconds} ms");
            return logo;
        }

        static List<Vector4> Outline(List<Vector4> lines, List<Trace> shapes)
        {
            bool Inside(float x, float y)
            {
                foreach (var s in shapes)
                {
                    int w = 0, n = 0;
                    for (int i = s.From; i < s.From + s.Count; i++)
                    {
                        var l = lines[i];
                        if (l.y <= y == l.w <= y || x >= l.x + (y - l.y) * (l.z - l.x) / (l.w - l.y)) continue;
                        n++;
                        w += l.w > l.y ? 1 : -1;
                    }
                    if (s.Odd ? (n & 1) == 1 : w != 0) return true;
                }
                return false;
            }
            var kept = new List<Vector4>();
            var cuts = new List<float>();
            foreach (var s in shapes)
                for (int i = s.From; i < s.From + s.Count; i++)
                {
                    var a = lines[i];
                    float rx = a.z - a.x, ry = a.w - a.y, len = Mathf.Sqrt(rx * rx + ry * ry);
                    cuts.Clear();
                    cuts.Add(0);
                    cuts.Add(1);
                    foreach (var o in shapes)
                        for (int j = o.From; j < o.From + o.Count; j++)
                        {
                            var b = lines[j];
                            float qx = b.z - b.x, qy = b.w - b.y, den = rx * qy - ry * qx;
                            if (Mathf.Abs(den) < 1e-10f) continue;
                            float t = ((b.x - a.x) * qy - (b.y - a.y) * qx) / den, u = ((b.x - a.x) * ry - (b.y - a.y) * rx) / den;
                            if (t > 0 && t < 1 && u >= 0 && u <= 1) cuts.Add(t);
                        }
                    cuts.Sort();
                    float nx = -ry / len * 2e-5f, ny = rx / len * 2e-5f;
                    for (int k = 0; k + 1 < cuts.Count; k++)
                    {
                        if (cuts[k + 1] == cuts[k]) continue;
                        float m = (cuts[k] + cuts[k + 1]) * 0.5f, x = a.x + rx * m, y = a.y + ry * m;
                        if (Inside(x + nx, y + ny) != Inside(x - nx, y - ny)) kept.Add(new Vector4(a.x + rx * cuts[k], a.y + ry * cuts[k], a.x + rx * cuts[k + 1], a.y + ry * cuts[k + 1]));
                    }
                }
            return kept;
        }

        /// Courbe vers segments : un seul pour une droite, seize pour un arrondi.
        static void Flatten(BezierSegment b, List<Vector2> pts)
        {
            var d = (b.P3 - b.P0).normalized;
            float Off(Vector2 p) => Mathf.Abs((p.x - b.P0.x) * d.y - (p.y - b.P0.y) * d.x);
            int n = Off(b.P1) + Off(b.P2) < 0.05f ? 1 : 16;
            for (int i = 0; i < n; i++) pts.Add(VectorUtils.Eval(b, i / (float)n));
        }

        void Draw(List<Vector4> lines, List<Trace> traces, Trace edge, Material mat, int side)
        {
            RenderTexture Make(GraphicsFormat f, bool mips)
            {
                var t = new RenderTexture(side, side, 0, f) { filterMode = mips ? FilterMode.Trilinear : FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp, useMipMap = mips, autoGenerateMips = false, hideFlags = HideFlags.DontSave };
                t.Create();
                return t;
            }
            Distance = Make(GraphicsFormat.R16_SFloat, false);
            Colours = Make(GraphicsFormat.R8G8B8A8_SRGB, true);
            var buffer = new Texture2D(256, lines.Count / 256 + 1, TextureFormat.RGBAFloat, false, true) { filterMode = FilterMode.Point, hideFlags = HideFlags.DontSave };
            buffer.SetPixelData(lines.Concat(new Vector4[256 - lines.Count % 256]).ToArray(), 0);
            buffer.Apply(false);
            var cmd = new CommandBuffer { name = "Logo" };
            // Distance au contour et « dedans ou dehors » sont calculés à part, puis réunis.
            int both = Shader.PropertyToID("_Brut");
            cmd.GetTemporaryRT(both, side, side, 0, FilterMode.Point, GraphicsFormat.R16G16_SFloat);
            cmd.SetRenderTarget(both);
            cmd.ClearRenderTarget(false, true, new Color(2, 2, 2, 2));
            Each(new List<Trace> { edge }, 0);
            Each(traces, 3);
            cmd.SetRenderTarget(Distance);
            cmd.SetGlobalTexture(both, both);
            cmd.DrawProcedural(Matrix4x4.identity, mat, 4, MeshTopology.Triangles, 3);
            cmd.ReleaseTemporaryRT(both);
            cmd.SetRenderTarget(Colours);
            cmd.ClearRenderTarget(false, true, Color.clear);
            Each(traces, 1);
            cmd.GenerateMips(Colours);
            Graphics.ExecuteCommandBuffer(cmd);
            cmd.Release();
            Object.Destroy(buffer);
            void Each(List<Trace> list, int pass)
            {
                foreach (var t in list)
                {
                    var p = new MaterialPropertyBlock();
                    p.SetTexture(Lines, buffer);
                    p.SetVector(Range, new Vector4(t.From, t.Count, t.Odd ? 1 : 0, t.Width));
                    p.SetVector(Shape_, new Vector4(t.Tints.Length, t.Radial ? 1 : 0, t.Opacity, 0));
                    p.SetVector(GradU, t.U);
                    p.SetVector(GradV, t.V);
                    p.SetFloat(Px, 1f / side);
                    p.SetVectorArray(Tints, Enumerable.Range(0, MaxStops).Select(i => (Vector4)t.Tints[Mathf.Min(i, t.Tints.Length - 1)]).ToArray());
                    p.SetFloatArray(Stops, Enumerable.Range(0, MaxStops).Select(i => t.Stops[Mathf.Min(i, t.Stops.Length - 1)]).ToArray());
                    cmd.DrawProcedural(Matrix4x4.identity, mat, pass, MeshTopology.Triangles, 3, 1, p);
                }
            }
        }

        public void Free()
        {
            foreach (var t in new[] { Distance, Colours }) if (t != null) { t.Release(); Object.Destroy(t); }
        }
    }
}
