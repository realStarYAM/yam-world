using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.Rendering;

namespace Yam
{
    /// Véhicule prêt à rouler, dans les axes de la v0.5 : avant vers +z, gauche vers +x, sol à 0.
    /// La fiche se lit tout de suite ; les maillages arrivent un peu après, lus en arrière-plan.
    public class ModeleAuto
    {
        public class Piece { public Mesh Mesh; public string[] Mats; public Material[] Own; } // Own : matériaux d'un véhicule ajouté

        /// Place du conducteur. Null : habitacle inconnu, le conducteur n'est pas montré.
        public class Siege
        {
            public Vector2 At;
            public float Floor, Cushion, Roof, Front = 0.2f, Back = -0.2f, HelmR, Lean, Camber, KneeSpread = 0.05f;
            public float ArmClose = -0.92f, PushClose = 0.68f, StickClose = 0.58f, HelmClose = 0.75f;
            public bool Chair, Ride;
            public Vector3? Helm, Foot, Stick, Arm;
            public Vector3? ArmElbow, ArmOff, PushElbow, PushOff, StickElbow, StickOff, HelmElbow, PushMount;
            public float[] Pod, Cap; // zone du boîtier sculpté, et embout de l'accoudoir quand il passe à gauche
            public string Stem = ""; // forme du joystick de ce modèle
            public Vector4? Rim; // fauteuil manuel : grande roue, place de la main et rayon
            public Vector2 Stroke = new Vector2(-0.23f, 0.16f); // course de la main, d'arrière en avant
            public Vector3? Push; // poignées de poussée du modèle
            public bool Flat; // pas de poignées : mains à plat sur le dossier
            public Appui Wall;
        }

        public string Id, Kind, Notes;
        public Vector3 Size;
        public float Radius;
        public bool Paintable;
        public string[] Wheels, Veils, Calipers, Doors;
        public Vector3[] Hubs, Lamps, Mounts;
        public int[] Turns;
        public (Vector3 at, bool chair)[] Places;
        public Siege Seat;
        public (Vector3 p, Quaternion q, float s) HelmAt;
        public Dictionary<string, Piece> Pieces { get; private set; }
        Task _load;
        string _file;
        bool _flip, _added;

        static readonly Dictionary<string, ModeleAuto> Cache = new Dictionary<string, ModeleAuto>();
        static Obj _shocks;
        static Texture2D _sheet;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Reset() { Cache.Clear(); _shocks = null; _sheet = null; }

        static string Folder => Path.Combine(Catalogue.Root, "vehicules");

        /// Modèle du jeu. Un identifiant inconnu donne la Yamini.
        public static ModeleAuto Get(string id)
        {
            if (Cache.TryGetValue(id, out var m)) return m;
            if (id != "pieces" && !File.Exists(Path.Combine(Folder, id + ".json"))) id = "yamini";
            return Cache[id] = id == "pieces" ? new ModeleAuto { Id = id, _file = Path.Combine(Folder, "pieces.glb") } : Read(id, Folder, id);
        }

        /// Véhicule ajouté sur cet appareil, ou null s'il n'est plus lisible.
        public static ModeleAuto Own(string file)
        {
            if (Cache.TryGetValue(file, out var m)) return m;
            if (!File.Exists(file)) return null;
            try { return Cache[file] = Added(file); }
            catch (Exception e) when (e is IOException || e is FormatException || e is ArgumentException || e is NullReferenceException) { Debug.LogWarning(e.Message); return null; }
        }

        static ModeleAuto Added(string file)
        {
            var (o, source, flip, notes) = Remise.Describe(file);
            Vector3 P(object l) { var a = (List<object>)l; return new Vector3((float)Obj.Num(a[0]), (float)Obj.Num(a[1]), (float)Obj.Num(a[2])); }
            var hubs = o.L("hubs").Select(P).ToArray();
            string[] none = new string[0];
            return new ModeleAuto
            {
                Id = file, Kind = "car", Notes = notes, Size = P(o.L("size")), Radius = (float)o.F("radius", 0.35), Hubs = hubs, Wheels = hubs.Select((h, i) => "roue_" + i).ToArray(),
                Veils = none, Calipers = none, Doors = none, Lamps = new Vector3[0], Mounts = new Vector3[0], Turns = new[] { 0, 1 }, Places = new (Vector3, bool)[0],
                HelmAt = (Vector3.zero, Quaternion.identity, 1), _file = source, _flip = flip, _added = true,
            };
        }

        async Task Imported(Dictionary<string, Piece> d)
        {
            var (car, all) = await Fond.Run(() =>
            {
                var c = ImportAuto.Read(_file, _flip);
                return (c, c.Error != "" ? null : ImportAuto.Pieces(c));
            });
            if (all == null) throw new FormatException(car.Error);
            foreach (var b in all)
            {
                var m = new Mesh { name = b.Name, indexFormat = b.V.Count > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16 };
                m.SetVertices(b.V);
                m.SetNormals(b.N);
                m.SetColors(b.C);
                m.SetUVs(0, b.U);
                m.subMeshCount = b.T.Count;
                for (int i = 0; i < b.T.Count; i++) m.SetTriangles(b.T[i], i, false);
                m.RecalculateBounds();
                m.UploadMeshData(true);
                var mats = new Material[b.Mats.Count];
                for (int i = 0; i < mats.Length; i++)
                {
                    mats[i] = b.Mats[i] == ImportAuto.Rubber ? Materiaux.Get("plastic") : car.From.Material(b.Mats[i]);
                    await Awaitable.NextFrameAsync(); // une image à la fois
                }
                d[b.Name] = new Piece { Mesh = m, Mats = new string[0], Own = mats };
            }
        }

        public static void Forget(string file) => Cache.Remove(file);

        static ModeleAuto Read(string id, string folder, string name)
        {
            var o = Json.Parse(File.ReadAllText(Path.Combine(folder, name + ".json"))) as Obj ?? throw new FormatException("Fiche de véhicule illisible : " + name);
            float[] N(object l) => ((l as List<object>) ?? new List<object>()).Select(v => (float)Obj.Num(v)).ToArray();
            Vector3 P(object l) { var a = N(l); return a.Length == 3 ? new Vector3(a[0], a[1], a[2]) : Vector3.zero; }
            Vector3[] All(string k) => (o.L(k) ?? new List<object>()).Select(P).ToArray();
            string[] Names(string k) => (o.L(k) ?? new List<object>()).Cast<string>().ToArray();
            var m = new ModeleAuto
            {
                Id = id, Kind = o.S("kind", "car"), Notes = o.S("notes"), Size = P(o.L("size")), Radius = (float)o.F("radius", 0.35), Paintable = o.B("paintable"),
                Wheels = Names("wheels"), Veils = Names("veils"), Calipers = Names("calipers"), Doors = Names("doors"),
                Hubs = All("hubs"), Lamps = All("lamps"), Mounts = All("mounts"), Turns = N(o.L("turns")).Select(v => (int)v).ToArray(),
                Places = (o.L("places") ?? new List<object>()).Cast<Obj>().Select(p => (P(p.L("at")), p.B("chair"))).ToArray(),
                _file = Path.Combine(folder, name + ".glb"),
            };
            if (o.O("seat") is Obj s && s.ContainsKey("at"))
            {
                var at = N(s.L("at"));
                Vector3? Maybe(string k) => s.L(k)?.Count == 3 ? P(s.L(k)) : (Vector3?)null;
                m.Seat = new Siege
                {
                    At = new Vector2(at[0], at[1]), Floor = (float)s.F("floor"), Cushion = (float)s.F("cushion"), Roof = (float)s.F("roof"),
                    Front = (float)s.F("front", 0.2), Back = (float)s.F("back", -0.2), HelmR = (float)s.F("helm_r"), Lean = (float)s.F("lean"), Camber = (float)s.F("camber"), KneeSpread = (float)s.F("knee_spread", 0.05),
                    ArmClose = (float)s.F("arm_close", -0.92), PushClose = (float)s.F("push_close", 0.68), StickClose = (float)s.F("stick_close", 0.58), HelmClose = (float)s.F("helm_close", 0.75),
                    Chair = s.B("chair"), Ride = s.B("ride"),
                    Helm = Maybe("helm"), Foot = Maybe("foot"), Stick = Maybe("stick"), Arm = Maybe("arm"), Push = Maybe("push"), PushMount = Maybe("push_mount"),
                    ArmElbow = Maybe("arm_elbow"), ArmOff = Maybe("arm_off"), PushElbow = Maybe("push_elbow"), PushOff = Maybe("push_off"),
                    StickElbow = Maybe("stick_elbow"), StickOff = Maybe("stick_off"), HelmElbow = Maybe("helm_elbow"),
                    Stroke = s.ContainsKey("stroke") ? new Vector2(N(s.L("stroke"))[0], N(s.L("stroke"))[1]) : new Vector2(-0.23f, 0.16f), Flat = s.B("flat"), Stem = s.S("manette"), Rim = s.ContainsKey("rim") ? new Vector4(N(s.L("rim"))[0], N(s.L("rim"))[1], N(s.L("rim"))[2], N(s.L("rim"))[3]) : (Vector4?)null, Pod = s.ContainsKey("pod") ? N(s.L("pod")) : null, Cap = s.ContainsKey("cap") ? N(s.L("cap")) : null,
                    Wall = s.L("wall") is List<object> w && w.Count >= 6 ? new Appui((float)s.F("wall_w", 0.2), N(w)) : null,
                };
            }
            if (o.O("helm_at") is Obj h)
            {
                var q = N(h.L("q"));
                m.HelmAt = (P(h.L("p")), q.Length == 4 ? new Quaternion(q[0], q[1], q[2], q[3]).normalized : Quaternion.identity, (float)h.F("s", 1));
            }
            return m;
        }

        public bool Rolls => Wheels.Length >= 2;
        public Piece Part(string name) => Pieces != null && Pieces.TryGetValue(name, out var p) ? p : null;

        /// Charge les maillages, une seule fois. En cas d'échec, le véhicule reste sans dessin mais le jeu continue.
        public Task Load() => _load ??= Meshes();

        class Brut { public string Name; public Vector3[] V, N; public Color32[] C; public Vector4[] U; public List<int[]> T = new List<int[]>(); public string[] Mats; }

        async Task Meshes()
        {
            try
            {
                var d = new Dictionary<string, Piece>();
                if (_added) { await Imported(d); Pieces = d; return; }
                for (int n = 0; !await Fichiers.Need(_file); n++) await Awaitable.WaitForSecondsAsync(5);
                var all = await Fond.Run(() => Decode(_file, Kind == "chair" ? Seat : null));
                Fichiers.Done(_file);
                foreach (var b in all)
                {
                    var m = new Mesh { name = b.Name, indexFormat = b.V.Length > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16 };
                    m.SetVertices(b.V);
                    m.SetNormals(b.N);
                    m.SetColors(b.C);
                    m.SetUVs(0, b.U);
                    m.subMeshCount = b.T.Count;
                    for (int i = 0; i < b.T.Count; i++) m.SetTriangles(b.T[i], i, false);
                    m.RecalculateBounds();
                    m.UploadMeshData(Options.Get("essai") == ""); // l'essai des bras mesure la distance au cadre
                    d[b.Name] = new Piece { Mesh = m, Mats = b.Mats };
                    // Une pièce par image : poser un véhicule ne fait pas saccader le jeu.
                    await Awaitable.NextFrameAsync();
                }
                Pieces = d;
            }
            catch (Exception e) when (e is IOException || e is FormatException || e is ArgumentException || e is UnauthorizedAccessException)
            {
                Debug.LogError("Véhicule illisible : " + Id + ". " + e.Message);
                Pieces = new Dictionary<string, Piece>();
            }
        }

        /// Le boîtier de commande sculpté devient une pièce à part, qui peut passer à gauche.
        static List<Brut> Decode(string file, Siege seat = null)
        {
            var g = Glb.Open(file);
            var l = new List<Brut>();
            var pod = new List<(Vector3 v, Vector3 n, Color32 c, Vector4 u)>();
            foreach (var n in g.List("nodes"))
            {
                if (!n.ContainsKey("mesh")) continue;
                List<Vector3> v = new List<Vector3>(), nn = new List<Vector3>();
                var c = new List<Color32>();
                var u = new List<Vector4>();
                var b = new Brut { Name = n.S("name") };
                var mats = new List<string>();
                foreach (Obj p in g.Item("meshes", n.I("mesh")).L("primitives"))
                {
                    var at = p.O("attributes");
                    int first = v.Count;
                    var pts = g.Points(at.I("POSITION", -1));
                    v.AddRange(pts);
                    nn.AddRange(g.Points(at.I("NORMAL", -1)));
                    var (col, cw) = g.Floats(at.I("COLOR_0", -1));
                    var (a, aw) = g.Floats(at.I("TEXCOORD_0", -1));
                    var (k, kw) = g.Floats(at.I("TEXCOORD_1", -1));
                    byte B(float f) => (byte)(f * 255 + 0.5f);
                    for (int i = 0; i < pts.Length; i++)
                    {
                        c.Add(new Color32(B(col[i * cw]), B(col[i * cw + 1]), B(col[i * cw + 2]), cw > 3 ? B(col[i * cw + 3]) : (byte)255));
                        u.Add(new Vector4(a[i * aw], a[i * aw + 1], k[i * kw], 0));
                    }
                    var faces = g.Triangles(p, pts.Length, first);
                    if (seat?.Pod != null && (b.Name == "corps" || b.Name == "loin"))
                    {
                        var (rest, control) = Control(v, faces, seat);
                        faces = rest;
                        if (b.Name == "corps") pod.AddRange(control.Select(f => (v[f], nn[f], c[f], u[f])));
                    }
                    b.T.Add(faces);
                    mats.Add(p.ContainsKey("material") ? g.Item("materials", p.I("material")).S("name") : "vehicle");
                }
                (b.V, b.N, b.C, b.U, b.Mats) = (v.ToArray(), nn.ToArray(), c.ToArray(), u.ToArray(), mats.ToArray());
                l.Add(b);
            }
            if (pod.Count > 0)
            {
                var b = new Brut { Name = "commande", Mats = new[] { "vehicle" }, V = pod.Select(p => p.v).ToArray(), N = pod.Select(p => p.n).ToArray(), C = pod.Select(p => p.c).ToArray(), U = pod.Select(p => p.u).ToArray() };
                b.T.Add(Enumerable.Range(0, pod.Count).ToArray());
                l.Add(b);
            }
            return l;
        }

        /// Sépare le boîtier de commande d'origine du reste, et retire sa petite tige figée : un joystick animé la remplace.
        static (int[] rest, List<int> control) Control(List<Vector3> v, int[] faces, Siege seat)
        {
            var knob = Rep.V(seat.Stick.Value);
            var p = seat.Pod;
            int n = faces.Length / 3;
            var zone = new bool[n];
            var queue = new Queue<int>();
            var by = new Dictionary<Vector3Int, List<int>>();
            Vector3Int Key(Vector3 q) => Vector3Int.RoundToInt(q * 5000);
            var rest = new List<int>(faces.Length);
            var gone = new bool[n];
            for (int i = 0; i < n; i++)
            {
                var m = (v[faces[i * 3]] + v[faces[i * 3 + 1]] + v[faces[i * 3 + 2]]) / 3;
                var d = m - knob;
                if (Mathf.Abs(d.x) < 0.022f && Mathf.Abs(d.z) < 0.022f && d.y > -0.034f && d.y < 0.03f) { gone[i] = true; continue; }
                zone[i] = Mathf.Abs(d.x) < 0.09f && m.y > p[1] && d.y < 0.06f && (m.z > p[0] || p.Length > 3 && m.y < p[2] && m.z > p[3]);
                if (!zone[i]) continue;
                for (int j = 0; j < 3; j++)
                {
                    var k = Key(v[faces[i * 3 + j]]);
                    if (!by.TryGetValue(k, out var list)) by[k] = list = new List<int>();
                    list.Add(i);
                }
                if (Mathf.Abs(d.x) < 0.05f && m.y > 0.6f) { queue.Enqueue(i); zone[i] = false; gone[i] = true; }
            }
            var control = new List<int>();
            while (queue.Count > 0)
            {
                int i = queue.Dequeue();
                for (int j = 0; j < 3; j++)
                {
                    control.Add(faces[i * 3 + j]);
                    foreach (int o in by[Key(v[faces[i * 3 + j]])])
                        if (zone[o]) { queue.Enqueue(o); zone[o] = false; gone[o] = true; }
                }
            }
            for (int i = 0; i < n; i++) if (!gone[i]) for (int j = 0; j < 3; j++) rest.Add(faces[i * 3 + j]);
            return (rest.ToArray(), control);
        }

        /// Planche des lettrages (police, plaques).
        public static Texture2D Sheet
        {
            get
            {
                if (_sheet != null) return _sheet;
                _sheet = new Texture2D(2, 2, TextureFormat.RGBA32, true, true) { name = "Lettrages", wrapMode = TextureWrapMode.Clamp, anisoLevel = 4 };
                _sheet.LoadImage(File.ReadAllBytes(Path.Combine(Folder, "marquage.png")), true);
                return _sheet;
            }
        }

        // --- Zones de choc ------------------------------------------------------------------------

        static Obj Shocks => _shocks ??= Json.Parse(File.ReadAllText(Path.Combine(Folder, "chocs.json"))) as Obj ?? new Obj();

        /// Ligne du pare-chocs avant, du pare-chocs arrière, hauteur de coupe, écart des rétroviseurs. 9 : rien à détacher.
        public Vector4 Cut
        {
            get
            {
                var l = Shocks.O("CUTS")?.L(Id);
                return l == null ? new Vector4(Size.z * 0.5f - 0.48f, -Size.z * 0.5f + 0.48f, Size.y * 0.42f, 9) : new Vector4((float)Obj.Num(l[0]), (float)Obj.Num(l[1]), (float)Obj.Num(l[2]), (float)Obj.Num(l[3]));
            }
        }

        public float Wide => (float)(Shocks.O("WIDTHS")?.F(Id, Mathf.Min(Size.x, 2) * 0.47f) ?? 1);
        public float Deep => Kind == "bike" ? 0.16f : Kind == "bus" ? 0.55f : 0.42f;

        /// Pièce détachable d'un côté, dans les axes de la v0.5. Vide : ce modèle ne l'a pas.
        public Bounds PieceBox(int zone)
        {
            var c = Cut;
            float w = Wide, end = Size.z * 0.5f;
            Bounds Box(Vector3 lo, Vector3 size) => new Bounds(lo + size * 0.5f, size);
            if (zone == 0) return c.x < 8 ? Box(new Vector3(-w, 0.2f, c.x), new Vector3(w * 2, c.z - 0.2f, end - c.x)) : default;
            if (zone == 1) return Box(new Vector3(-w, 0.2f, -end), new Vector3(w * 2, c.z - 0.2f, end + c.y));
            if (c.w > 8) return default;
            float z = Id == "bus_cl1m02" ? 3.2f : Id == "yamini" ? 0.64f : 0.3f;
            return Box(new Vector3(zone == 2 ? c.w : -c.w - 0.22f, Size.y * (Kind != "bus" ? 0.55f : 0.5f), z - 0.12f), new Vector3(0.22f, 0.2f, 0.24f));
        }
    }
}
