using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using UnityEngine;

namespace Yam
{
    /// Lit un véhicule GLB ou glTF : taille, orientation, normales, puis séparation des roues.
    /// Les roues viennent des noms de pièces s'il y en a, sinon elles sont découpées dans le maillage.
    /// Tout se calcule dans les axes de la v0.5, hors du fil principal.
    public static class ImportAuto
    {
        const float Length = 4.2f; // longueur d'une voiture, en cases
        const float Crease = 0.62f; // cosinus de l'angle au-delà duquel une arête reste vive
        const int MaxTriangles = 600000;
        static readonly string[] WheelWords = { "wheel", "roue", "tire", "tyre", "rim", "jante", "pneu" };

        /// Triangles à plat d'un même matériau.
        public class Lot
        {
            public readonly List<Vector3> P = new List<Vector3>(), N = new List<Vector3>();
            public readonly List<Vector2> U = new List<Vector2>();
            public int Mat;
            public string Name;
            public Lot Like() => new Lot { Mat = Mat, Name = Name };
            public void Add(Vector3 p, Vector3 n, Vector2 u) { P.Add(p); N.Add(n); U.Add(u); }
        }

        public class Roue { public List<Lot> Parts; public Vector3 Hub; public float R, Half; public bool Cut; }

        public class Lu
        {
            public string Error = "", Notes = "";
            public Vector3 Size;
            public List<Lot> Body;
            public List<Roue> Wheels = new List<Roue>();
            public Modele From; // garde les images et les matériaux
        }

        static Lu Bad(string text) => new Lu { Error = text };

        public static Lu Read(string path, bool flip)
        {
            try
            {
                var m = Modele.ReadProp(path);
                return Build(m, Collect(m), flip);
            }
            catch (Exception e) when (e is FormatException || e is IOException || e is UnauthorizedAccessException || e is IndexOutOfRangeException || e is ArgumentException || e is NullReferenceException || e is OverflowException || e is OutOfMemoryException)
            {
                Debug.LogWarning("Véhicule : " + e.Message);
                return Bad("Ce fichier n'est pas un GLB ou glTF lisible.");
            }
        }

        static List<Lot> Collect(Modele m)
        {
            var nodes = m.File_.List("nodes");
            var all = new Matrix4x4[nodes.Count];
            var done = new bool[nodes.Count];
            Matrix4x4 World(int i)
            {
                if (done[i]) return all[i];
                float[] Get(string k, params float[] by) { var l = nodes[i].L(k); return l != null && l.Count == by.Length ? l.Select(v => (float)Obj.Num(v)).ToArray() : by; }
                Matrix4x4 t;
                if (nodes[i].L("matrix")?.Count == 16)
                {
                    var a = Get("matrix", new float[16]);
                    t = new Matrix4x4();
                    for (int k = 0; k < 16; k++) t[k] = a[k];
                }
                else
                {
                    float[] p = Get("translation", 0, 0, 0), q = Get("rotation", 0, 0, 0, 1), s = Get("scale", 1, 1, 1);
                    t = Matrix4x4.TRS(new Vector3(p[0], p[1], p[2]), new Quaternion(q[0], q[1], q[2], q[3]).normalized, new Vector3(s[0], s[1], s[2]));
                }
                all[i] = m.Up[i] >= 0 ? World(m.Up[i]) * t : t;
                done[i] = true;
                return all[i];
            }
            string Named(int i)
            {
                var s = "";
                for (int k = i, n = 0; k >= 0 && n < 500; k = m.Up[k], n++) s += m.Names[k].ToLowerInvariant() + "/";
                return s;
            }
            // Mêmes surfaces, dans le même ordre, pour savoir lesquelles ont des normales.
            var smooth = new List<bool>();
            foreach (var n in nodes)
                if (n.ContainsKey("mesh"))
                    foreach (var p in (m.File_.Item("meshes", n.I("mesh")).L("primitives") ?? new List<object>()).OfType<Obj>())
                        if (p.I("mode", 4) == 4) smooth.Add(p.O("attributes")?.ContainsKey("NORMAL") == true);
            var l = new List<Lot>();
            for (int k = 0; k < m.Surfs.Count; k++)
            {
                var s = m.Surfs[k];
                var t = World(s.Node);
                var turn = t.inverse.transpose;
                bool mirror = t.determinant < 0;
                var lot = new Lot { Mat = s.Mat, Name = Named(s.Node) };
                for (int i = 0; i + 2 < s.I.Length; i += 3)
                    for (int c = 0; c < 3; c++)
                    {
                        int j = s.I[i + (mirror && c > 0 ? 3 - c : c)];
                        lot.Add(t.MultiplyPoint3x4(s.V[j]), turn.MultiplyVector(s.N[j]).normalized, s.UV[j]);
                    }
                if (!smooth[k]) Smooth(lot);
                l.Add(lot);
            }
            return l;
        }

        static Lu Build(Modele from, List<Lot> parts, bool flip)
        {
            int count = parts.Sum(p => p.P.Count) / 3;
            var box = new Boite();
            foreach (var p in parts) foreach (var v in p.P) box.Add(v);
            if (count < 12 || !box.Any || box.max.y - box.min.y < 0.0001f) return Bad("Ce fichier ne contient pas de véhicule en volume.");
            if (count > MaxTriangles) return Bad($"Ce véhicule a {count} triangles. La limite est de {MaxTriangles}.");
            // La longueur va selon Z, le sol à zéro, le tout à l'échelle du jeu.
            var size = box.max - box.min;
            bool side = size.x > size.z;
            var turn = Quaternion.AngleAxis((side ? 90 : 0) + (flip ? 180 : 0), Vector3.up);
            float k = Length / Mathf.Max(size.x, size.z);
            var mid = (box.min + box.max) * 0.5f;
            mid.y = box.min.y;
            foreach (var p in parts)
                for (int i = 0; i < p.P.Count; i++) (p.P[i], p.N[i]) = (turn * (p.P[i] - mid) * k, turn * p.N[i]);
            var car = new Lu { From = from, Size = (side ? new Vector3(size.z, size.y, size.x) : size) * k };
            car.Wheels = ByName(parts);
            if (car.Wheels.Count > 0) car.Notes = "roues reconnues par leur nom";
            else
            {
                car.Wheels = ByShape(parts, car.Size);
                car.Notes = car.Wheels.Count > 0 ? "roues découpées dans le maillage" : "roues non trouvées : elles restent fixes";
            }
            car.Body = parts;
            return car;
        }

        /// Normales lisses, sauf aux arêtes vives. Les coutures de texture ne se voient pas : on raccorde par position.
        static void Smooth(Lot l)
        {
            var box = new Boite();
            foreach (var v in l.P) box.Add(v);
            float fine = 20000 / Mathf.Max((box.max - box.min).magnitude, 0.0001f) * 4;
            Vector3Int Key(Vector3 v) => Vector3Int.RoundToInt((v - box.min) * fine);
            var faces = new Vector3[l.P.Count / 3];
            var at = new Dictionary<Vector3Int, List<int>>();
            for (int f = 0; f < faces.Length; f++)
            {
                faces[f] = Vector3.Cross(l.P[f * 3 + 1] - l.P[f * 3], l.P[f * 3 + 2] - l.P[f * 3]);
                for (int c = 0; c < 3; c++)
                {
                    var key = Key(l.P[f * 3 + c]);
                    if (!at.TryGetValue(key, out var list)) at[key] = list = new List<int>();
                    list.Add(f);
                }
            }
            Vector3 Unit(Vector3 v) { float n = v.magnitude; return n > 0 ? v / n : Vector3.zero; }
            for (int f = 0; f < faces.Length; f++)
            {
                var own = Unit(faces[f]);
                for (int c = 0; c < 3; c++)
                {
                    var sum = Vector3.zero;
                    foreach (int g in at[Key(l.P[f * 3 + c])]) if (Vector3.Dot(own, Unit(faces[g])) > Crease) sum += faces[g];
                    l.N[f * 3 + c] = sum.sqrMagnitude > 0 ? Unit(sum) : own != Vector3.zero ? own : Vector3.up;
                }
            }
        }

        // --- Roues --------------------------------------------------------------------------------

        static int Corner(Vector3 v) => (v.z > 0 ? 0 : 2) + (v.x > 0 ? 0 : 1);

        static List<Roue> ByName(List<Lot> parts)
        {
            var sets = Enumerable.Range(0, 4).Select(_ => new List<Lot>()).ToArray();
            var kept = new List<Lot>();
            foreach (var p in parts)
            {
                if (!WheelWords.Any(p.Name.Contains) || p.Name.Contains("steering") || p.Name.Contains("volant")) { kept.Add(p); continue; }
                // Une même pièce peut contenir plusieurs roues : on trie triangle par triangle.
                var split = Enumerable.Range(0, 4).Select(_ => p.Like()).ToArray();
                for (int i = 0; i < p.P.Count; i += 3)
                {
                    var to = split[Corner((p.P[i] + p.P[i + 1] + p.P[i + 2]) / 3)];
                    for (int q = i; q < i + 3; q++) to.Add(p.P[q], p.N[q], p.U[q]);
                }
                for (int c = 0; c < 4; c++) if (split[c].P.Count > 0) sets[c].Add(split[c]);
            }
            var l = new List<Roue>();
            foreach (var set in sets)
            {
                var box = new Boite();
                foreach (var p in set) foreach (var v in p.P) box.Add(v);
                var s = box.max - box.min;
                // Une roue est ronde de profil et touche presque le sol.
                if (!box.Any || s.y < Length * 0.08f || Mathf.Abs(s.y - s.z) > s.y * 0.25f || box.min.y > Length * 0.05f) return new List<Roue>();
                l.Add(new Roue { Parts = set, Hub = (box.min + box.max) * 0.5f, R = s.y * 0.5f, Half = s.x * 0.5f });
            }
            parts.Clear();
            parts.AddRange(kept);
            return l;
        }

        static List<Roue> ByShape(List<Lot> parts, Vector3 size)
        {
            var l = new List<Roue>();
            for (int c = 0; c < 4; c++)
            {
                var w = Find(parts, c, size);
                if (w == null) return new List<Roue>();
                l.Add(w);
            }
            // Même diamètre et même largeur partout, essieux bien droits.
            float r = l.Average(w => w.R), half = l.Average(w => w.Half);
            var flat = l.Select((w, c) => new Vector3((Mathf.Abs(w.Hub.x) + Mathf.Abs(l[c ^ 1].Hub.x)) * 0.5f * (c % 2 == 0 ? 1 : -1), r, (w.Hub.z + l[c ^ 1].Hub.z) * 0.5f)).ToArray();
            for (int c = 0; c < 4; c++) (l[c].Hub, l[c].R, l[c].Half, l[c].Cut) = (flat[c], r, half, true);
            foreach (var w in l) w.Parts = Cut(parts, w);
            return l;
        }

        /// Le bas d'un pneu est l'arc le plus proche du sol : on y ajuste un cercle.
        static Roue Find(List<Lot> parts, int corner, Vector3 size)
        {
            float low = size.z * 0.012f, x0 = float.MaxValue, x1 = float.MinValue;
            var zs = new List<float>();
            foreach (var p in parts)
                foreach (var v in p.P)
                {
                    if (v.y >= low || Corner(v) != corner) continue;
                    zs.Add(v.z);
                    x0 = Mathf.Min(x0, Mathf.Abs(v.x));
                    x1 = Mathf.Max(x1, Mathf.Abs(v.x));
                }
            if (zs.Count < 4 || x1 - x0 < 0.05f || x1 - x0 > size.x * 0.4f) return null;
            zs.Sort();
            // Profil : point le plus bas dans chaque tranche, dans la largeur du pneu.
            float mid = zs[zs.Count / 2], step = size.z * 0.004f, reach = size.z * 0.075f;
            var slots = new Dictionary<int, Vector2>();
            foreach (var p in parts)
                foreach (var v in p.P)
                {
                    float x = Mathf.Abs(v.x);
                    if (Corner(v) != corner || x <= Mathf.Lerp(x0, x1, 0.15f) || x >= Mathf.Lerp(x0, x1, 0.85f) || Mathf.Abs(v.z - mid) >= reach) continue;
                    int s = Mathf.RoundToInt((v.z - mid) / step);
                    if (!slots.TryGetValue(s, out var was) || v.y < was.y) slots[s] = new Vector2(v.z, v.y);
                }
            var pts = slots.Values.Where(q => q.y < size.z * 0.035f).ToArray();
            if (pts.Length < 6) return null;
            // Un bas de caisse très bas se mêle au profil du pneu : au-delà de `cap`, un point ne pèse pas davantage.
            float cap = size.z * 0.006f, least = float.MaxValue, radius = 0, at = 0;
            // Le cercle touche le sol : il reste deux inconnues, sa position et son rayon.
            for (int ri = 50; ri <= 120; ri++)
                for (int zi = -10; zi <= 10; zi++)
                {
                    float r = size.z * ri * 0.001f, zc = mid + zi * step, err = 0;
                    foreach (var q in pts) err += Mathf.Min(Mathf.Abs(new Vector2(q.x - zc, q.y - r).magnitude - r), cap);
                    if (err < least) (least, radius, at) = (err, r, zc);
                }
            if (least / pts.Length > size.z * 0.004f) return null;
            return new Roue { Hub = new Vector3((x0 + x1) * 0.5f * (corner % 2 == 0 ? 1 : -1), radius, at), R = radius, Half = (x1 - x0) * 0.5f };
        }

        struct Coin { public Vector3 P, N; public Vector2 U; }

        /// Sépare du maillage tout ce qui est dans le cylindre de la roue ; les triangles à cheval sont coupés net.
        static List<Lot> Cut(List<Lot> parts, Roue w)
        {
            float side = Mathf.Sign(w.Hub.x), r = w.R * 1.025f, inner = Mathf.Abs(w.Hub.x) - w.Half * 1.12f;
            float Round(Vector3 v) => new Vector2(v.y - w.Hub.y, v.z - w.Hub.z).magnitude - r;
            float Flat(Vector3 v) => inner - v.x * side;
            var l = new List<Lot>();
            for (int k = 0; k < parts.Count; k++)
            {
                Lot p = parts[k], rest = p.Like(), mine = p.Like();
                for (int i = 0; i < p.P.Count; i += 3)
                {
                    var c = (p.P[i] + p.P[i + 1] + p.P[i + 2]) / 3;
                    float span = Mathf.Max(Vector3.Distance(p.P[i], c), Vector3.Distance(p.P[i + 1], c), Vector3.Distance(p.P[i + 2], c));
                    if (Round(c) > span || Flat(c) > span)
                    {
                        for (int q = i; q < i + 3; q++) rest.Add(p.P[q], p.N[q], p.U[q]);
                        continue;
                    }
                    var poly = new List<Coin>();
                    for (int q = i; q < i + 3; q++) poly.Add(new Coin { P = p.P[q], N = p.N[q], U = p.U[q] });
                    var (near, far) = Split(poly, Round);
                    Fan(rest, far);
                    var (ins, outs) = Split(near, Flat);
                    Fan(rest, outs);
                    Fan(mine, ins);
                }
                parts[k] = rest;
                if (mine.P.Count > 0) l.Add(mine);
            }
            return l;
        }

        static void Fan(Lot to, List<Coin> poly)
        {
            for (int i = 1; i < poly.Count - 1; i++)
                foreach (var c in new[] { poly[0], poly[i], poly[i + 1] }) to.Add(c.P, c.N, c.U);
        }

        /// Coupe un polygone là où `side` change de signe.
        static (List<Coin> ins, List<Coin> outs) Split(List<Coin> poly, Func<Vector3, float> side)
        {
            List<Coin> ins = new List<Coin>(), outs = new List<Coin>();
            for (int i = 0; i < poly.Count; i++)
            {
                Coin a = poly[i], b = poly[(i + 1) % poly.Count];
                bool ia = side(a.P) <= 0, ib = side(b.P) <= 0;
                (ia ? ins : outs).Add(a);
                if (ia == ib) continue;
                float lo = 0, hi = 1;
                for (int s = 0; s < 14; s++)
                {
                    float m = (lo + hi) * 0.5f;
                    if (side(Vector3.Lerp(a.P, b.P, m)) <= 0 == ia) lo = m; else hi = m;
                }
                float k = (lo + hi) * 0.5f;
                var cut = new Coin { P = Vector3.Lerp(a.P, b.P, k), N = Vector3.Lerp(a.N, b.N, k).normalized, U = Vector2.Lerp(a.U, b.U, k) };
                ins.Add(cut);
                outs.Add(cut);
            }
            return (ins, outs);
        }

        // --- Maillages ------------------------------------------------------------------------------

        public class Brut { public string Name; public List<Vector3> V = new List<Vector3>(), N = new List<Vector3>(); public List<Vector2> U = new List<Vector2>(); public List<Color32> C = new List<Color32>(); public List<int[]> T = new List<int[]>(); public List<int> Mats = new List<int>(); }

        /// Matériau de la gomme et des passages de roue, à la place d'un numéro de matériau du fichier.
        public const int Rubber = -99;
        static readonly Color32 White = new Color32(255, 255, 255, 255), Dark = new Color32(13, 14, 17, 255), Core = new Color32(22, 23, 26, 255);

        /// Pièces prêtes pour Unity : la caisse avec ses passages de roue, puis chaque roue autour de son moyeu.
        public static List<Brut> Pieces(Lu car)
        {
            var l = new List<Brut> { Pack("corps", car.Body, Vector3.zero) };
            foreach (var w in car.Wheels.Where(w => w.Cut)) Arch(l[0], w);
            for (int i = 0; i < car.Wheels.Count; i++)
            {
                var b = Pack("roue_" + i, car.Wheels[i].Parts, car.Wheels[i].Hub);
                if (car.Wheels[i].Cut) Drum(b, car.Wheels[i]);
                l.Add(b);
            }
            return l;
        }

        static Brut Pack(string name, List<Lot> parts, Vector3 origin)
        {
            var b = new Brut { Name = name };
            foreach (var g in parts.Where(p => p.P.Count > 0).GroupBy(p => p.Mat))
            {
                var known = new Dictionary<(Vector3, Vector3, Vector2), int>();
                var t = new List<int>();
                foreach (var p in g)
                    for (int i = 0; i < p.P.Count; i += 3)
                        foreach (int q in new[] { i, i + 2, i + 1 }) // sens inversé par le changement de repère
                        {
                            var key = (p.P[q], p.N[q], p.U[q]);
                            if (!known.TryGetValue(key, out int k))
                            {
                                known[key] = k = b.V.Count;
                                b.V.Add(Rep.V(p.P[q] - origin));
                                b.N.Add(Rep.V(p.N[q]));
                                b.U.Add(p.U[q]);
                                b.C.Add(White);
                            }
                            t.Add(k);
                        }
                b.T.Add(t.ToArray());
                b.Mats.Add(g.Key);
            }
            return b;
        }

        /// Ajoute des triangles visibles des deux côtés, dans nos axes.
        static void Sheet(Brut b, List<(Vector3 p, Vector3 n)> tris, Color32 c)
        {
            if (tris.Count == 0) return;
            var t = new List<int>();
            for (int i = 0; i < tris.Count; i += 3)
                for (int face = 0; face < 2; face++)
                    for (int q = 0; q < 3; q++)
                    {
                        var (p, n) = tris[i + (face == 1 && q > 0 ? 3 - q : q)];
                        var up = Vector3.Cross(tris[i + 1].p - tris[i].p, tris[i + 2].p - tris[i].p);
                        // La face tournée vers la normale demandée la garde, l'autre prend l'opposée.
                        bool with = Vector3.Dot(up, n) > 0 == (face == 1);
                        t.Add(b.V.Count);
                        b.V.Add(Rep.V(p));
                        b.N.Add(Rep.V(with ? n : -n));
                        b.U.Add(Vector2.zero);
                        b.C.Add(c);
                    }
            int at = b.Mats.IndexOf(Rubber);
            if (at < 0) { b.Mats.Add(Rubber); b.T.Add(t.ToArray()); }
            else b.T[at] = b.T[at].Concat(t).ToArray();
        }

        /// Intérieur sombre des passages de roue, laissé vide par la découpe.
        static void Arch(Brut b, Roue w)
        {
            float side = Mathf.Sign(w.Hub.x), r = w.R * 1.03f;
            Vector3 a = w.Hub - new Vector3(side * w.Half * 1.12f, 0, 0), e = w.Hub + new Vector3(side * w.Half * 0.9f, 0, 0), up = new Vector3(side, 0, 0);
            var l = new List<(Vector3, Vector3)>();
            for (int i = 0; i < 28; i++)
            {
                // Le bas reste ouvert : on ne garde que ce qui passe au-dessus du bas de caisse.
                Vector3 Way(int k) { float t = Mathf.PI * (-0.12f + 1.24f * k / 28); return new Vector3(0, Mathf.Sin(t), Mathf.Cos(t)); }
                Vector3 u = Way(i), v = Way(i + 1);
                l.AddRange(new[] { (a + u * r, -u), (e + u * r, -u), (e + v * r, -v), (a + u * r, -u), (e + v * r, -v), (a + v * r, -v), (a, up), (a + u * r, up), (a + v * r, up) });
            }
            Sheet(b, l, Dark);
        }

        /// Tambour sombre au cœur de la roue : bouche les trous de la découpe et garde le pneu bien rond.
        static void Drum(Brut b, Roue w)
        {
            float side = Mathf.Sign(w.Hub.x), r = w.R * 0.95f, x0 = -side * w.Half * 0.95f, x1 = x0 + side * w.Half * 1.35f;
            var l = new List<(Vector3, Vector3)>();
            for (int i = 0; i < 40; i++)
            {
                Vector3 Way(int k) { float t = 2 * Mathf.PI * k / 40; return new Vector3(0, Mathf.Sin(t), Mathf.Cos(t)); }
                Vector3 u = Way(i), v = Way(i + 1), a = new Vector3(x0, 0, 0), e = new Vector3(x1, 0, 0), o = new Vector3(side, 0, 0);
                l.AddRange(new[] { (a + u * r, u), (e + u * r, u), (e + v * r, v), (a + u * r, u), (e + v * r, v), (a + v * r, v), (a, -o), (a + u * r, -o), (a + v * r, -o), (e, o), (e + u * r, o), (e + v * r, o) });
            }
            Sheet(b, l, Core);
        }
    }

    /// Véhicules GLB de l'appareil. Comme les avatars, ils ne sont visibles que par la personne qui les conduit.
    public static class Remise
    {
        public static readonly string[] Extensions = { ".glb", ".gltf" };
        const long MaxFile = 150L * 1024 * 1024;
        static bool _busy;

        /// File : fiche du véhicule, gardée dans les réglages. Source : modèle d'origine copié à côté.
        public class Fiche { public string Id, Name, File, Notes, Source, Error = ""; public bool Flip; }

        public static string Root => Path.Combine(Reglages.Folder, "vehicules");

        public static List<Fiche> Entries() => !Directory.Exists(Root) ? new List<Fiche>() : Directory.GetDirectories(Root).OrderBy(d => d).Select(Read).Where(e => e != null).ToList();

        static Fiche Read(string dir)
        {
            var file = Path.Combine(dir, "fiche.json");
            var o = Dossier.Read(file);
            var source = Path.GetFileName(o?.S("source") ?? "");
            if (source == "" || !System.IO.File.Exists(Path.Combine(dir, source))) return null;
            return new Fiche { Id = Path.GetFileName(dir), Name = Dossier.Left(o.S("name", "Véhicule"), 40), File = file, Notes = o.S("notes"), Flip = o.B("flip"), Source = source };
        }

        public static async Task<Fiche> Add(string path)
        {
            if (!Extensions.Contains(Path.GetExtension(path).ToLowerInvariant())) return new Fiche { Error = "Choisissez un fichier .glb ou .gltf." };
            if (!System.IO.File.Exists(path)) return new Fiche { Error = "Fichier introuvable." };
            if (new FileInfo(path).Length > MaxFile) return new Fiche { Error = "Ce fichier dépasse 150 Mo." };
            return await Prepare(path, Dossier.NewId(), Dossier.Left(Path.GetFileNameWithoutExtension(path), 40), false, true);
        }

        /// Certains fichiers ont l'avant à l'arrière : on refait la préparation dans l'autre sens.
        public static Task<Fiche> TurnRound(Fiche e) => Prepare(Path.Combine(Root, e.Id, e.Source), e.Id, e.Name, !e.Flip, false);

        static async Task<Fiche> Prepare(string path, string id, string title, bool flip, bool copy)
        {
            if (_busy) return new Fiche { Error = "Un véhicule est déjà en préparation." };
            _busy = true;
            var dir = Path.Combine(Root, id);
            try
            {
                var car = await Fond.Run(() => ImportAuto.Read(path, flip));
                if (car.Error != "") return new Fiche { Error = car.Error };
                var source = "modele" + Path.GetExtension(path).ToLowerInvariant();
                if (copy)
                {
                    Directory.CreateDirectory(dir);
                    System.IO.File.Copy(path, Path.Combine(dir, source));
                    if (source.EndsWith("gltf")) Bibliotheque.Neighbours(path, dir);
                }
                var file = Path.Combine(dir, "fiche.json");
                if (!Dossier.Write(file, new Obj { ["name"] = title, ["notes"] = car.Notes, ["flip"] = flip, ["source"] = source, ["mesures"] = Measures(car) })) throw new IOException();
                ModeleAuto.Forget(file);
                return Read(dir);
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException || e is FormatException || e is ArgumentException)
            {
                if (copy) Dossier.Wipe(dir);
                return new Fiche { Error = "La copie a échoué. Vérifiez l'espace disque." };
            }
            finally { _busy = false; }
        }

        static List<object> L(Vector3 v) => new List<object> { (double)v.x, (double)v.y, (double)v.z };

        static Obj Measures(ImportAuto.Lu car) => new Obj { ["size"] = L(car.Size), ["radius"] = car.Wheels.Count > 0 ? (double)car.Wheels[0].R : 0.35, ["hubs"] = car.Wheels.Select(w => (object)L(w.Hub)).ToList() };

        /// Mesures d'un véhicule. Celles d'un véhicule repris de la v0.5 sont calculées une fois puis gardées.
        public static (Obj measures, string source, bool flip, string notes) Describe(string file)
        {
            var e = Read(Path.GetDirectoryName(file)) ?? throw new FormatException("Véhicule absent : " + file);
            var o = Dossier.Read(file);
            var source = Path.Combine(Root, e.Id, e.Source);
            if (o.O("mesures") == null)
            {
                var car = ImportAuto.Read(source, e.Flip);
                if (car.Error != "") throw new FormatException(car.Error);
                o["mesures"] = Measures(car);
                Dossier.Write(file, o);
            }
            return (o.O("mesures"), source, e.Flip, e.Notes);
        }

        public static void Remove(Fiche e)
        {
            if (!Dossier.Plain(e.Id)) return;
            ModeleAuto.Forget(e.File);
            Dossier.Wipe(Path.Combine(Root, e.Id));
        }
    }
}
