using System;
using System.Collections.Generic;
using UnityEngine;

namespace Yam
{
    /// Position, rotation et taille uniforme. Les avatars se calculent dans le repère de la v0.5
    /// (main gauche vers +X, visage vers +Z) ; seule l'écriture dans les Transform passe dans celui d'Unity.
    public struct Pos
    {
        public Vector3 p;
        public Quaternion q;
        public float s;

        public Pos(Vector3 at, Quaternion turn, float size = 1) { p = at; q = turn; s = size; }
        public static readonly Pos Id = new Pos(Vector3.zero, Quaternion.identity);
        public static Pos operator *(in Pos a, in Pos b) => new Pos(a.p + a.q * (b.p * a.s), a.q * b.q, a.s * b.s);
        public Vector3 At(Vector3 v) => p + q * (v * s);
        public Pos Inverse
        {
            get
            {
                var i = Quaternion.Inverse(q);
                return new Pos(i * (-p / s), i, 1 / s);
            }
        }
        public Matrix4x4 M => Matrix4x4.TRS(p, q, Vector3.one * s);
    }

    /// Boîte alignée, vide au départ.
    public struct Boite
    {
        public Vector3 min, max;
        public bool Any;

        public Boite(Vector3 a, Vector3 b) { min = a; max = b; Any = true; }

        public void Add(Vector3 p)
        {
            if (!Any) { min = max = p; Any = true; return; }
            min = Vector3.Min(min, p);
            max = Vector3.Max(max, p);
        }

        public void Add(Boite b) { if (b.Any) { Add(b.min); Add(b.max); } }
        public Boite Grow(float k) => new Boite(min - Vector3.one * k, max + Vector3.one * k);
        public Vector3 Size => max - min;
        public Vector3 Center => (min + max) * 0.5f;
    }

    public static class Calc
    {
        public static float Step(float a, float b, float v)
        {
            float k = Mathf.Clamp01((v - a) / (b - a));
            return k * k * (3 - 2 * k);
        }

        public static Quaternion Rot(float x = 0, float y = 0, float z = 0) => Quaternion.Euler(x, y, z);
        public static Color Dark(Color c, float k) => new Color(c.r * (1 - k), c.g * (1 - k), c.b * (1 - k), c.a);
        public static Color Light(Color c, float k) => new Color(c.r + (1 - c.r) * k, c.g + (1 - c.g) * k, c.b + (1 - c.b) * k, c.a);
        public static float Clear(Color srgb) { var l = srgb.linear; return Mathf.Pow(0.2126f * l.r + 0.7152f * l.g + 0.0722f * l.b, 0.4545f); }

        /// Matrice de nos axes vers ceux d'Unity.
        public static Matrix4x4 Mirror(Matrix4x4 m)
        {
            m.m01 = -m.m01; m.m02 = -m.m02; m.m03 = -m.m03; m.m10 = -m.m10; m.m20 = -m.m20;
            return m;
        }

        /// Base donnée par ses trois axes et une origine.
        public static Matrix4x4 Axes(Vector3 x, Vector3 y, Vector3 z, Vector3 o = default)
        {
            var m = Matrix4x4.identity;
            m.SetColumn(0, x);
            m.SetColumn(1, y);
            m.SetColumn(2, z);
            m.SetColumn(3, new Vector4(o.x, o.y, o.z, 1));
            return m;
        }
    }

    /// Clignement naturel : intervalle irrégulier de 2,4 à 6,5 secondes. Jamais deux clignements rapprochés.
    public class Clignement
    {
        const float Close = 0.08f, Hold = 0.04f, Open = 0.14f;
        float _wait = UnityEngine.Random.Range(1f, 4f), _t = -1;

        public float Step(float delta)
        {
            if (_t < 0)
            {
                _wait -= delta;
                if (_wait <= 0) _t = 0;
                return 0;
            }
            _t += delta;
            if (_t < Close) return Calc.Step(0, 1, _t / Close);
            if (_t < Close + Hold) return 1;
            if (_t < Close + Hold + Open) return 1 - Calc.Step(0, 1, (_t - Close - Hold) / Open);
            _t = -1;
            _wait = UnityEngine.Random.Range(2.4f, 6.5f);
            return 0;
        }
    }

    /// Fabrique de maillages : accumule des formes arrondies, regroupées par matériau, avec leurs couleurs.
    public class Forme
    {
        class Surf { public List<Vector3> v = new List<Vector3>(), n = new List<Vector3>(); public List<Color> c = new List<Color>(); public List<int> i = new List<int>(); }

        public Matrix4x4 At = Matrix4x4.identity;
        readonly Dictionary<string, Surf> _surf = new Dictionary<string, Surf>();
        public bool Empty => _surf.Count == 0;

        Surf Get(string mat) => _surf.TryGetValue(mat, out var s) ? s : _surf[mat] = new Surf();

        void Vert(Surf s, Vector3 p, Vector3 n, Color c)
        {
            s.v.Add(At.MultiplyPoint3x4(p));
            s.n.Add(At.MultiplyVector(n));
            s.c.Add(c);
        }

        static void Quads(Surf s, int first, int rows, int cols)
        {
            for (int r = 0; r < rows; r++)
                for (int c = 0; c < cols; c++)
                {
                    int a = first + r * (cols + 1) + c, d = a + cols + 1;
                    s.i.AddRange(new[] { a, d, a + 1, a + 1, d, d + 1 });
                }
        }

        static IEnumerable<Vector3> Sphere(int seg, int rows)
        {
            for (int i = 0; i <= rows; i++)
                for (int j = 0; j <= seg; j++)
                {
                    float t = Mathf.PI * i / rows, f = 2 * Mathf.PI * j / seg;
                    yield return new Vector3(Mathf.Sin(t) * Mathf.Cos(f), Mathf.Cos(t), Mathf.Sin(t) * Mathf.Sin(f));
                }
        }

        static Vector3 Div(Vector3 a, Vector3 b) => new Vector3(a.x / b.x, a.y / b.y, a.z / b.z);

        public void Ball(string mat, Vector3 c, Vector3 r, Color col, Quaternion? turn = null, int seg = 14)
        {
            var s = Get(mat);
            var q = turn ?? Quaternion.identity;
            int first = s.v.Count, rows = Mathf.Max(5, seg * 2 / 3);
            foreach (var d in Sphere(seg, rows)) Vert(s, c + q * Vector3.Scale(d, r), q * Div(d, r), col);
            Quads(s, first, rows, seg);
        }

        /// Coque ouverte (chapeau) : couvre depuis le sommet jusqu'à un angle qui dépend de la direction.
        public void Shell(string mat, Vector3 c, Vector3 r, Color col, float front, float side, float back, float flare = 0)
        {
            const int rows = 13, seg = 30;
            var s = Get(mat);
            int first = s.v.Count;
            for (int i = 0; i <= rows; i++)
                for (int j = 0; j <= seg; j++)
                {
                    float f = 2 * Mathf.PI * j / seg, z = Mathf.Sin(f);
                    float limit = z > 0 ? Mathf.Lerp(side, front, Calc.Step(0.35f, 0.95f, z)) : Mathf.Lerp(side, back, Calc.Step(0, 0.9f, -z));
                    float k = i / (rows - 1f), t = limit * Mathf.Deg2Rad * Mathf.Min(k, 1);
                    var d = new Vector3(Mathf.Sin(t) * Mathf.Cos(f), Mathf.Cos(t), Mathf.Sin(t) * Mathf.Sin(f));
                    // Le dernier rang est replié vers le crâne.
                    Vert(s, c + Vector3.Scale(d, i == rows ? r * 0.88f : r * (1 + flare * k * k)), Div(d, r), col);
                }
            Quads(s, first, rows, seg);
        }

        /// Tube arrondi le long de points.
        public void Tube(string mat, Vector3[] pts, float[] radii, Color col, int seg = 12) => Tube(mat, pts, Array.ConvertAll(radii, r => new Vector2(r, r)), col, seg);

        public void Tube(string mat, Vector3[] pts, Vector2[] radii, Color col, int seg = 12)
        {
            var s = Get(mat);
            int first = s.v.Count, n = pts.Length;
            var rings = new List<(Vector3 at, Vector2 r, Vector3 dir, float slope)>();
            for (int i = 0; i < n; i++)
            {
                int a = Mathf.Max(i - 1, 0), b = Mathf.Min(i + 1, n - 1);
                var dir = (pts[b] - pts[a]).normalized;
                var r = radii[i];
                if (i == 0)
                    foreach (float k in new[] { 85f, 60f, 30f })
                    {
                        float q = k * Mathf.Deg2Rad;
                        rings.Add((pts[0] - dir * Mathf.Min(r.x, r.y) * Mathf.Sin(q), r * Mathf.Cos(q), dir, -Mathf.Sin(q)));
                    }
                rings.Add((pts[i], r, dir, -(radii[b].x - radii[a].x) / Mathf.Max(Vector3.Distance(pts[a], pts[b]), 0.001f)));
                if (i == n - 1)
                    foreach (float k in new[] { 30f, 60f, 85f })
                    {
                        float q = k * Mathf.Deg2Rad;
                        rings.Add((pts[i] + dir * Mathf.Min(r.x, r.y) * Mathf.Sin(q), r * Mathf.Cos(q), dir, Mathf.Tan(q)));
                    }
            }
            var u = Vector3.zero;
            foreach (var g in rings)
            {
                if (u == Vector3.zero) u = Vector3.Cross(Mathf.Abs(g.dir.z) < 0.95f ? Vector3.back : Vector3.right, g.dir).normalized;
                else u = (u - g.dir * Vector3.Dot(u, g.dir)).normalized;
                var v = Vector3.Cross(g.dir, u);
                for (int j = 0; j <= seg; j++)
                {
                    float f = 2 * Mathf.PI * j / seg, c = Mathf.Cos(f), d = Mathf.Sin(f);
                    Vert(s, g.at + u * c * g.r.x + v * d * g.r.y, (u * c / Mathf.Max(g.r.x, 0.001f) + v * d / Mathf.Max(g.r.y, 0.001f)).normalized + g.dir * g.slope, col);
                }
            }
            Quads(s, first, rings.Count - 1, seg);
        }

        public void Ring(string mat, Vector3 c, float radius, float thick, Color col, Quaternion? turn = null, float from = 0, float to = 2 * Mathf.PI, int seg = 28, float squash = 1)
        {
            const int side = 8;
            var s = Get(mat);
            var q = turn ?? Quaternion.identity;
            int first = s.v.Count;
            for (int i = 0; i <= seg; i++)
            {
                float a = from + (to - from) * i / seg;
                var o = new Vector3(Mathf.Cos(a), Mathf.Sin(a) * squash, 0);
                for (int j = 0; j <= side; j++)
                {
                    float f = 2 * Mathf.PI * j / side;
                    var n = o.normalized * Mathf.Cos(f) - Vector3.forward * Mathf.Sin(f);
                    Vert(s, c + q * (o * radius + n * thick), q * n, col);
                }
            }
            Quads(s, first, seg, side);
        }

        /// Boîte à bords arrondis, donnée par son centre et ses dimensions.
        public void Box(string mat, Vector3 c, Vector3 size, Color col, float bevel = 0.03f, Quaternion? turn = null)
        {
            var s = Get(mat);
            var q = turn ?? Quaternion.identity;
            var h = size * 0.5f;
            bevel = Mathf.Min(bevel, Mathf.Min(h.x, h.y, h.z) * 0.96f);
            var core = h - Vector3.one * bevel;
            var steps = new[] { -1f, -0.62f, 0f };
            for (int axis = 0; axis < 3; axis++)
                foreach (float sign in new[] { -1f, 1f })
                {
                    int ua = (axis + 1) % 3, va = (axis + 2) % 3;
                    if (sign < 0) (ua, va) = (va, ua);
                    int first = s.v.Count;
                    float Edge(int k, float half) => k < 3 ? -half + bevel * steps[k] : half - bevel * steps[5 - k];
                    for (int v = 0; v < 6; v++)
                        for (int u = 0; u < 6; u++)
                        {
                            var p = Vector3.zero;
                            p[axis] = h[axis] * sign;
                            p[ua] = Edge(u, core[ua]);
                            p[va] = Edge(v, core[va]);
                            var inner = Vector3.Max(Vector3.Min(p, core), -core);
                            var n = (p - inner).normalized;
                            Vert(s, c + q * (inner + n * bevel), q * n, col);
                        }
                    Quads(s, first, 5, 5);
                }
        }

        /// Surface plate, sommets donnés dans l'ordre du contour ; visible du côté de `n`.
        public void Flat(string mat, Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 n, Color col)
        {
            var s = Get(mat);
            int first = s.v.Count;
            foreach (var p in new[] { a, b, d, c }) Vert(s, p, n, col);
            bool turned = Vector3.Dot(Vector3.Cross(b - a, d - a), n) < 0; // la construction retourne ensuite l'axe gauche-droite
            s.i.AddRange(turned ? new[] { first, first + 1, first + 2, first + 1, first + 3, first + 2 } : new[] { first, first + 2, first + 1, first + 1, first + 2, first + 3 });
        }

        /// Cylindre vertical à arêtes adoucies, posé sur `c`.
        public void Drum(string mat, Vector3 c, float r, float h, Color col, Quaternion? turn = null, int seg = 28, float top = -1)
        {
            var s = Get(mat);
            var q = turn ?? Quaternion.identity;
            int first = s.v.Count;
            float rt = top < 0 ? r : top, b = Mathf.Min(0.025f, h * 0.4f, Mathf.Min(r, rt) * 0.4f);
            var prof = new[] { new Vector3(0, h, 1), new Vector3(rt - b, h, 1), new Vector3(rt, h - b, 0), new Vector3(r, b, 0), new Vector3(r - b, 0, -1), new Vector3(0, 0, -1) };
            foreach (var p in prof)
                for (int j = 0; j <= seg; j++)
                {
                    float f = 2 * Mathf.PI * j / seg;
                    var d = new Vector3(Mathf.Cos(f), 0, Mathf.Sin(f));
                    Vert(s, c + q * (d * p.x + new Vector3(0, p.y, 0)), q * (d * (1 - Mathf.Abs(p.z)) + new Vector3(0, p.z, 0)), col);
                }
            Quads(s, first, 5, seg);
        }

        /// Maillage dans le repère d'Unity, après une dernière transformation, et ses matériaux.
        public (Mesh mesh, Material[] mats) Build(Matrix4x4? to = null)
        {
            var m = new Mesh { name = "Forme" };
            var v = new List<Vector3>();
            var n = new List<Vector3>();
            var c = new List<Color>();
            var mats = new List<Material>();
            var at = to ?? Matrix4x4.identity;
            var nat = at.inverse.transpose;
            foreach (var s in _surf.Values)
                for (int i = 0; i < s.v.Count; i++)
                {
                    v.Add(Rep.V(at.MultiplyPoint3x4(s.v[i])));
                    n.Add(Rep.V(nat.MultiplyVector(s.n[i]).normalized));
                    c.Add(s.c[i]);
                }
            if (v.Count > 65000) m.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            m.SetVertices(v);
            m.SetNormals(n);
            m.SetColors(c);
            m.subMeshCount = _surf.Count;
            int first = 0, sub = 0;
            foreach (var e in _surf)
            {
                // La v0.5 et Unity montrent les faces tournant dans le même sens à l'écran : le miroir garde l'ordre des sommets.
                var t = e.Value.i.ToArray();
                for (int i = 0; i < t.Length; i++) t[i] += first;
                m.SetTriangles(t, sub++);
                first += e.Value.v.Count;
                mats.Add(Materiaux.Get(e.Key));
            }
            m.RecalculateBounds();
            return (m, mats.ToArray());
        }
    }
}
