using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEngine;
using UnityEngine.Rendering;

namespace Yam
{
    /// Repère du jeu : celui de la v0.5 (x, hauteur, y de la grille, main droite). Unity est à main gauche : on retourne l'axe x.
    public static class Rep
    {
        public static Vector3 V(Vector3 p) => new Vector3(-p.x, p.y, p.z);
        public static Vector3 V(float x, float h, float z) => new Vector3(-x, h, z);
        public static Quaternion Q(Quaternion q) => new Quaternion(q.x, -q.y, -q.z, q.w);
        public static Quaternion Yaw(double radians) => Quaternion.Euler(0, -(float)radians * Mathf.Rad2Deg, 0);
        /// Centre d'une case.
        public static Vector3 Tile(Vector2 t, float h = 0) => new Vector3(-t.x - 0.5f, h, t.y + 0.5f);
        public static Vector2 Grid(Vector3 unity) => new Vector2(-unity.x - 0.5f, unity.z - 0.5f);
    }

    /// Lecteur de fichiers GLB. Les fichiers peuvent venir de l'extérieur : tout est contrôlé, une erreur lève FormatException.
    public class Glb
    {
        public Obj Root;
        byte[] _bin;
        const int MaxVertices = 4_000_000;

        public class Part { public string Material; public int MaterialIndex; }

        int[] _bases = { 0 };
        string _folder;

        public static Glb Open(string path) => path.ToLowerInvariant().EndsWith(".gltf") ? Split(path) : Read(File.ReadAllBytes(path));

        /// glTF séparé en plusieurs fichiers : seuls les fichiers du même dossier sont acceptés.
        static Glb Split(string path)
        {
            var g = new Glb { _folder = Path.GetDirectoryName(Path.GetFullPath(path)), Root = Json.Parse(File.ReadAllText(path)) as Obj };
            if (g.Root == null) throw new FormatException("Fichier glTF illisible.");
            var all = new List<byte>();
            var at = new List<int>();
            foreach (var b in g.List("buffers"))
            {
                at.Add(all.Count);
                all.AddRange(g.Uri(b.S("uri")));
            }
            g._bin = all.ToArray();
            g._bases = at.ToArray();
            return g;
        }

        byte[] Uri(string uri)
        {
            int k = uri.IndexOf(";base64,", StringComparison.Ordinal);
            if (uri.StartsWith("data:") && k > 0) return Convert.FromBase64String(uri.Substring(k + 8));
            if (_folder == null || uri == "" || uri.Contains(":")) throw new FormatException("Fichier lié introuvable.");
            var full = Path.GetFullPath(Path.Combine(_folder, System.Uri.UnescapeDataString(uri)));
            if (!full.StartsWith(_folder + Path.DirectorySeparatorChar)) throw new FormatException("Fichier lié hors du dossier du modèle.");
            return File.ReadAllBytes(full);
        }

        /// Contenu d'une image, tel quel (PNG ou JPEG).
        public byte[] Image(int i)
        {
            var o = Item("images", i);
            return o.ContainsKey("bufferView") ? Bytes(o.I("bufferView")) : Uri(o.S("uri"));
        }

        public static Glb Read(byte[] b)
        {
            if (b.Length < 20 || BitConverter.ToUInt32(b, 0) != 0x46546C67 || BitConverter.ToUInt32(b, 4) != 2) throw new FormatException("Ce n'est pas un fichier GLB 2.0.");
            var g = new Glb();
            long at = 12;
            while (at + 8 <= b.Length)
            {
                long n = BitConverter.ToUInt32(b, (int)at);
                uint kind = BitConverter.ToUInt32(b, (int)at + 4);
                if (at + 8 + n > b.Length) throw new FormatException("Fichier GLB tronqué.");
                if (kind == 0x4E4F534A && g.Root == null) g.Root = Json.Parse(Encoding.UTF8.GetString(b, (int)at + 8, (int)n).TrimEnd('\0', ' ')) as Obj;
                else if (kind == 0x004E4942 && g._bin == null)
                {
                    g._bin = new byte[n];
                    Buffer.BlockCopy(b, (int)at + 8, g._bin, 0, (int)n);
                }
                at += 8 + (n + 3) / 4 * 4;
            }
            if (g.Root == null) throw new FormatException("Fichier GLB sans description.");
            g._bin = g._bin ?? new byte[0];
            return g;
        }

        public List<Obj> List(string key) => (Root.L(key) ?? new List<object>()).Select(o => o as Obj ?? new Obj()).ToList();

        public Obj Item(string key, int i)
        {
            var l = Root.L(key);
            if (l == null || i < 0 || i >= l.Count || !(l[i] is Obj o)) throw new FormatException($"Référence invalide : {key} {i}.");
            return o;
        }

        (int from, int length, int stride) View(int i)
        {
            var v = Item("bufferViews", i);
            int from = v.I("byteOffset"), n = v.I("byteLength");
            if ((uint)v.I("buffer") >= _bases.Length || from < 0 || n < 0 || (long)from + _bases[v.I("buffer")] + n > _bin.Length) throw new FormatException("Zone de données hors du fichier.");
            return (from + _bases[v.I("buffer")], n, v.I("byteStride"));
        }

        public byte[] Bytes(int view)
        {
            var v = View(view);
            var b = new byte[v.length];
            Buffer.BlockCopy(_bin, v.from, b, 0, v.length);
            return b;
        }

        static int Width(string type)
        {
            switch (type)
            {
                case "SCALAR": return 1;
                case "VEC2": return 2;
                case "VEC3": return 3;
                case "VEC4": return 4;
                case "MAT4": return 16;
                default: throw new FormatException("Type de données inconnu.");
            }
        }

        static int Bytes_(int component) => component == 5120 || component == 5121 ? 1 : component == 5122 || component == 5123 ? 2 : component == 5125 || component == 5126 ? 4 : throw new FormatException("Format de nombre inconnu.");

        float Number(int at, int component, bool norm)
        {
            switch (component)
            {
                case 5120: return norm ? Mathf.Max((sbyte)_bin[at] / 127f, -1) : (sbyte)_bin[at];
                case 5121: return norm ? _bin[at] / 255f : _bin[at];
                case 5122: return norm ? Mathf.Max(BitConverter.ToInt16(_bin, at) / 32767f, -1) : BitConverter.ToInt16(_bin, at);
                case 5123: return norm ? BitConverter.ToUInt16(_bin, at) / 65535f : BitConverter.ToUInt16(_bin, at);
                case 5125: return BitConverter.ToUInt32(_bin, at);
                default:
                    float f = BitConverter.ToSingle(_bin, at);
                    return float.IsNaN(f) || float.IsInfinity(f) ? 0 : f;
            }
        }

        /// Valeurs d'un accesseur, à plat, et nombre de composantes. Les accesseurs creux sont pris en charge.
        public (float[] data, int width) Floats(int accessor)
        {
            var a = Item("accessors", accessor);
            int w = Width(a.S("type")), count = a.I("count"), c = a.I("componentType"), size = Bytes_(c);
            bool norm = a.B("normalized");
            if (count < 0 || count > MaxVertices * 6) throw new FormatException("Trop de données.");
            var d = new float[count * w];
            if (a.ContainsKey("bufferView")) Fill(d, a.I("bufferView"), a.I("byteOffset"), count, w, c, size, norm, null);
            var sparse = a.O("sparse");
            if (sparse != null)
            {
                int n = sparse.I("count");
                var ix = sparse.O("indices") ?? new Obj();
                var va = sparse.O("values") ?? new Obj();
                if (n < 0 || n > count) throw new FormatException("Données creuses invalides.");
                var at = new float[n];
                Fill(at, ix.I("bufferView", -1), ix.I("byteOffset"), n, 1, ix.I("componentType"), Bytes_(ix.I("componentType")), false, null);
                Fill(d, va.I("bufferView", -1), va.I("byteOffset"), n, w, c, size, norm, at);
            }
            return (d, w);
        }

        void Fill(float[] d, int view, int offset, int count, int w, int c, int size, bool norm, float[] slots)
        {
            var v = View(view);
            int stride = v.stride > 0 ? v.stride : w * size;
            if (offset < 0 || count > 0 && (long)offset + (long)stride * (count - 1) + w * size > v.length) throw new FormatException("Accesseur hors du fichier.");
            for (int i = 0; i < count; i++)
            {
                int to = slots == null ? i : (int)slots[i];
                if (to < 0 || (to + 1) * w > d.Length) throw new FormatException("Indice hors limites.");
                for (int k = 0; k < w; k++) d[to * w + k] = Number(v.from + offset + stride * i + k * size, c, norm);
            }
        }

        public int[] Ints(int accessor)
        {
            var a = Item("accessors", accessor);
            var v = View(a.I("bufferView", -1));
            int count = a.I("count"), c = a.I("componentType"), size = Bytes_(c), stride = v.stride > 0 ? v.stride : size, off = a.I("byteOffset");
            if (count < 0 || off < 0 || count > 0 && (long)off + (long)stride * (count - 1) + size > v.length) throw new FormatException("Accesseur hors du fichier.");
            var d = new int[count];
            for (int i = 0; i < count; i++)
            {
                int at = v.from + off + i * stride;
                d[i] = c == 5125 ? (int)BitConverter.ToUInt32(_bin, at) : c == 5123 ? BitConverter.ToUInt16(_bin, at) : _bin[at];
            }
            return d;
        }

        public Vector3[] Points(int accessor)
        {
            var (d, w) = Floats(accessor);
            if (w != 3) throw new FormatException("Points attendus.");
            var p = new Vector3[d.Length / 3];
            for (int i = 0; i < p.Length; i++) p[i] = new Vector3(-d[i * 3], d[i * 3 + 1], d[i * 3 + 2]);
            return p;
        }

        /// Place, rotation et taille d'un nœud, dans le repère d'Unity.
        public static (Vector3 p, Quaternion q, Vector3 s) Local(Obj node)
        {
            float[] Get(string k, params float[] by) { var l = node.L(k); return l != null && l.Count == by.Length ? l.Select(v => (float)Obj.Num(v)).ToArray() : by; }
            if (node.L("matrix")?.Count == 16)
            {
                var a = Get("matrix", new float[16]);
                var m = Matrix(a, 0);
                return (m.GetPosition(), m.rotation, m.lossyScale);
            }
            var t = Get("translation", 0, 0, 0);
            var r = Get("rotation", 0, 0, 0, 1);
            var s = Get("scale", 1, 1, 1);
            var q = new Quaternion(r[0], -r[1], -r[2], r[3]);
            return (new Vector3(-t[0], t[1], t[2]), q.normalized, new Vector3(s[0], s[1], s[2]));
        }

        /// Matrice glTF (par colonnes) passée dans le repère d'Unity.
        public static Matrix4x4 Matrix(float[] a, int from)
        {
            var m = new Matrix4x4();
            for (int i = 0; i < 16; i++) m[i] = a[from + i];
            m.m01 = -m.m01; m.m02 = -m.m02; m.m10 = -m.m10; m.m20 = -m.m20; m.m03 = -m.m03;
            return m;
        }

        /// Construit un maillage de décor (positions, normales, couleurs). Une partie par matériau.
        public (Mesh mesh, List<Part> parts) Build(int meshIndex)
        {
            var b = Cut(meshIndex);
            return (b.Make(), b.Parts);
        }

        /// Maillage lu, pas encore envoyé à Unity.
        public class Brut
        {
            public List<Vector3> Points, Normals;
            public List<Color> Colors;
            public List<int[]> Tris;
            public List<Part> Parts;

            public Mesh Make()
            {
                var m = new Mesh { indexFormat = Points.Count > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16 };
                m.SetVertices(Points);
                m.SetNormals(Normals);
                m.SetColors(Colors);
                m.subMeshCount = Tris.Count;
                for (int i = 0; i < Tris.Count; i++) m.SetTriangles(Tris[i], i);
                m.RecalculateBounds();
                return m;
            }
        }

        /// Lecture seule, possible hors du fil principal.
        public Brut Cut(int meshIndex)
        {
            var points = new List<Vector3>();
            var normals = new List<Vector3>();
            var colors = new List<Color>();
            var tris = new List<int[]>();
            var parts = new List<Part>();
            foreach (Obj p in Item("meshes", meshIndex).L("primitives"))
            {
                var at = p.O("attributes");
                var v = Points(at.I("POSITION", -1));
                int first = points.Count;
                points.AddRange(v);
                normals.AddRange(at.ContainsKey("NORMAL") ? Points(at.I("NORMAL")) : new Vector3[v.Length]);
                if (at.ContainsKey("COLOR_0"))
                {
                    var (c, w) = Floats(at.I("COLOR_0"));
                    for (int i = 0; i < v.Length; i++) colors.Add(new Color(c[i * w], c[i * w + 1], c[i * w + 2], w > 3 ? c[i * w + 3] : 1));
                }
                else colors.AddRange(Enumerable.Repeat(Color.white, v.Length));
                tris.Add(Triangles(p, v.Length, first));
                parts.Add(new Part { MaterialIndex = p.I("material", -1), Material = p.ContainsKey("material") ? Item("materials", p.I("material")).S("name") : "" });
            }
            return new Brut { Points = points, Normals = normals, Colors = colors, Tris = tris, Parts = parts };
        }

        /// Triangles d'une partie, sens inversé par le changement de repère.
        public int[] Triangles(Obj primitive, int vertices, int first = 0)
        {
            var t = primitive.ContainsKey("indices") ? Ints(primitive.I("indices")) : Enumerable.Range(0, vertices).ToArray();
            int n = t.Length / 3 * 3;
            if (n != t.Length) Array.Resize(ref t, n);
            for (int i = 0; i < n; i += 3)
            {
                if ((uint)t[i] >= vertices || (uint)t[i + 1] >= vertices || (uint)t[i + 2] >= vertices) throw new FormatException("Triangle hors limites.");
                (t[i], t[i + 1], t[i + 2]) = (t[i] + first, t[i + 2] + first, t[i + 1] + first);
            }
            return t;
        }
    }
}
