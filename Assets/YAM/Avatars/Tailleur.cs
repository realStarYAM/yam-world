using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine;

namespace Yam
{
    /// Carrure d'un modèle, dans nos axes : gauche vers +X, face vers +Z.
    public class Mesure
    {
        public class Taille { public float R, Wide, Front, Back; public bool Trunk; }
        public string Error = "";
        public Dictionary<string, Vector3> At = new Dictionary<string, Vector3>();
        public string[] Near; // os humanoïde le plus proche en remontant, pour chaque os
        public Dictionary<string, Taille> Size = new Dictionary<string, Taille>();
        public Dictionary<string, Boite> Feet = new Dictionary<string, Boite>();
        public Boite Head;
        public Vector3 Eye;
        public float Brow;
    }

    /// Pièce demandée au tailleur.
    public class Voulu
    {
        public string Id, Slot, File, Body = "", Cap = "";
        public List<string> Parts = new List<string>();
        public bool Exact;
    }

    /// Pièce ajustée, prête à porter. Refs : os de l'avatar (>= 0) ou os greffé (voir Tailleur.Ref).
    public class Piece
    {
        public string Id = "", Slot = "", File = "", Material = "";
        public Modele From;
        public int Mat = -1;
        public Vector3[] V, N;
        public Vector2[] UV, Fall;
        public int[] I, B, Refs;
        public float[] W;
        public Piece Sit;
        Mesh _mesh;
        public bool Made => _mesh != null;

        /// Maillage partagé par tous les avatars qui portent la même tenue.
        public Mesh Mesh(Tenue t, Modele m)
        {
            if (_mesh != null) return _mesh;
            _mesh = Modele.Construire(Material, V, N, UV, Fall, I, B, W);
            _mesh.bindposes = Refs.Select(r => Calc.Mirror((r >= 0 ? m.RestG[r] : t.Grafts[t.Index[r]].Rest).Inverse.M)).ToArray();
            _mesh.UploadMeshData(true);
            return _mesh;
        }

        public void Free() { if (_mesh != null) UnityEngine.Object.Destroy(_mesh); _mesh = null; Sit?.Free(); }
    }

    public class Greffe { public string Name; public int Up; public Pos Rest; }

    /// Tenue ajustée à un avatar.
    public class Tenue
    {
        public string Error = "";
        public float BareChest, BareHips, Hole;
        public List<Piece> Parts = new List<Piece>();
        public HashSet<int> Hide = new HashSet<int>(); // surfaces d'origine remplacées par une peau découpée
        public List<Greffe> Grafts = new List<Greffe>();
        public Dictionary<int, int> Index = new Dictionary<int, int>(); // référence -> rang dans Grafts
        public List<Vrm.Chaine> Springs = new List<Vrm.Chaine>();
        public List<Vrm.Obstacle> Colliders = new List<Vrm.Obstacle>();
        public float Sole = float.PositiveInfinity, Back, Front = 0.09f, Crown;
        public Boite Hair;
        public Mesure M;
        int _users;
        /// Combien d'avatars portent cette tenue. Personne : ses maillages quittent la carte graphique.
        public void Hold() => _users++;
        public void Release() { if (--_users == 0) foreach (var p in Parts) p.Free(); }
    }

    /// Ajuste des vêtements à un avatar humanoïde, quels que soient son squelette et sa carrure.
    /// Chaque sommet suit les os qui le portent : le vêtement garde son dessin, le corps n'est jamais déformé.
    public static class Tailleur
    {
        const float Cell = 0.035f;
        const float Skin = 0.0045f; // écart minimal entre un tissu et ce qu'il recouvre
        const float Tall = 0.022f;
        const int Turns = 24;

        static readonly Dictionary<string, string[]> Child = new Dictionary<string, string[]>
        {
            ["Hips"] = new[] { "Spine" }, ["Spine"] = new[] { "Chest", "Neck" }, ["Chest"] = new[] { "UpperChest", "Neck" }, ["UpperChest"] = new[] { "Neck" }, ["Neck"] = new[] { "Head" },
            ["Shoulder"] = new[] { "UpperArm" }, ["UpperArm"] = new[] { "LowerArm" }, ["LowerArm"] = new[] { "Hand" }, ["Hand"] = new[] { "MiddleProximal" }, ["UpperLeg"] = new[] { "LowerLeg" }, ["LowerLeg"] = new[] { "Foot" }, ["Foot"] = new[] { "Toes" },
        };
        static readonly string[] Trunk = { "Hips", "Spine", "Chest", "UpperChest" };
        static readonly string[] Limbs = { "UpperArm", "LowerArm", "UpperLeg", "LowerLeg" };

        /// Mots reconnus dans les noms de matériaux et de maillages (VRoid, Blender, Mixamo, anglais et français).
        static readonly (string role, string[] words)[] Words =
        {
            ("eye", new[] { "eyeiris", "iris", "pupil", "eyeball", "眼睛", "瞳" }),
            ("face", new[] { "facemouth", "eyewhite", "eyehighlight", "eyeline", "eyelash", "facebrow", "eyeextra", "eye", "brow", "mouth", "teeth", "tongue", "lash", "expression", "脸", "顔", "眉", "牙", "歯", "舌", "口腔", "眼", "目", "表情", "睫" }),
            ("shoes", new[] { "shoe", "boot", "sneaker", "sandal", "heel", "chaussure", "botte", "basket", "footwear", "鞋", "靴", "シューズ" }),
            ("jacket", new[] { "jacket", "coat", "blazer", "cardigan", "outer", "veste", "manteau", "外套", "上着", "ジャケット", "コート" }),
            ("dress", new[] { "onepiece", "onepice", "dress", "robe", "kimono", "jumpsuit", "连衣裙", "ワンピース", "ドレス" }),
            ("bottom", new[] { "bottom", "pants", "trouser", "jean", "skirt", "short", "legging", "pantalon", "jupe", "culotte", "裤", "裙子", "スカート", "ズボン", "パンツ" }),
            ("top", new[] { "tops", "shirt", "hoodie", "sweater", "blouse", "vest", "sleeve", "chemise", "haut_", "pull", "yam_tee", "yam_blouson", "衣服", "上衣", "袖", "シャツ", "トップス", "服" }),
            ("hair", new[] { "hair", "cheveu", "coiffure", "ponytail", "bangs", "头发", "髪", "ヘア" }),
            ("accessory", new[] { "accessory", "accessoire", "hat", "cap", "glasses", "ribbon", "tie", "bag", "belt", "ring", "necklace", "earring", "glove", "sock", "mask", "horn", "wing", "tail", "chapeau", "lunette", "饰", "环", "带", "帽", "リボン", "アクセ" }),
            ("face", new[] { "face" }),
            ("skin", new[] { "skin", "body", "peau", "corps", "皮肤", "肌", "体" }),
            ("other", new[] { "cloth", "outfit", "costume", "wear", "vetement" }),
        };

        static bool In(string v, params string[] l) => Array.IndexOf(l, v) >= 0;

        /// Rôle d'une surface d'après ses noms. "other" : inconnu ou vêtement fusionné.
        public static string Role(string material, string mesh = "")
        {
            foreach (var text in new[] { material.ToLowerInvariant(), mesh.ToLowerInvariant() })
                if (text != "")
                    foreach (var (role, words) in Words)
                        foreach (var w in words)
                            if (text.Contains(w)) return role;
            return "other";
        }

        // --- Mesure d'un modèle ------------------------------------------------------------------

        public static Mesure Frame(Modele e)
        {
            lock (e.Lock) return e.Frame ??= Measure(e);
        }

        static Mesure Measure(Modele e)
        {
            var f = new Mesure();
            foreach (var b in Modele.Required)
                if (!e.Bones.ContainsKey(b)) { f.Error = $"Squelette humanoïde incomplet : il manque l'os {b}."; return f; }
            var of = new Dictionary<int, string>();
            foreach (var b in e.Bones) { f.At[b.Key] = e.To.At(e.RestG[b.Value].p); of[b.Value] = b.Key; }
            f.Near = new string[e.Names.Length];
            for (int i = 0; i < f.Near.Length; i++)
            {
                int k = i;
                while (k >= 0 && !of.ContainsKey(k)) k = e.Up[k];
                f.Near[i] = k >= 0 ? of[k] : "Hips";
            }
            Girth(e, f);
            return f;
        }

        static int Best(float[] w, int i)
        {
            int best = i * 4;
            for (int q = 1; q < 4; q++) if (w[i * 4 + q] > w[best]) best = i * 4 + q;
            return best;
        }

        /// Carrure : rayon des membres, largeur et profondeur du tronc, largeur de la tête.
        static void Girth(Modele e, Mesure f)
        {
            var bare = e.Surfs.Where(s => s.Role == "skin").ToList();
            var got = new Dictionary<string, (List<float> r, List<float> z)>();
            foreach (var s in bare.Count > 0 ? bare : e.Surfs.Where(s => !In(s.Role, "hair", "accessory")).ToList())
            {
                var a = e.Points(s);
                for (int i = 0; i < a.V.Length; i += 2)
                {
                    int best = Best(a.W, i);
                    var b = f.Near[a.B[best]];
                    if (b.EndsWith("Foot") || b.EndsWith("Toes"))
                    {
                        var foot = b.Replace("Toes", "Foot");
                        f.Feet.TryGetValue(foot, out var box);
                        box.Add(a.V[i]);
                        f.Feet[foot] = box;
                    }
                    if (a.W[best] < 0.6f) continue;
                    if (!got.TryGetValue(b, out var g)) got[b] = g = (new List<float>(), new List<float>());
                    var p = a.V[i] - f.At[b];
                    var next = Next(f, b);
                    if (In(b, Trunk) || next == "") { g.r.Add(Mathf.Abs(p.x)); g.z.Add(p.z); }
                    else
                    {
                        var axis = (f.At[next] - f.At[b]).normalized;
                        g.r.Add((p - axis * Vector3.Dot(p, axis)).magnitude);
                    }
                }
            }
            foreach (var g in got)
            {
                var w = g.Value.r;
                w.Sort();
                if (w.Count < 12) continue;
                var size = new Mesure.Taille { R = w[w.Count / 2], Wide = w[(int)(w.Count * 0.85f)] };
                if (In(g.Key, Trunk))
                {
                    var z = g.Value.z;
                    z.Sort();
                    size.Trunk = true;
                    size.Front = z[(int)(z.Count * 0.88f)];
                    size.Back = z[(int)(z.Count * 0.12f)];
                }
                f.Size[g.Key] = size;
            }
            // Tête : la face du visage donne la largeur, le menton et l'avancée.
            bool Face(Nappe s) => (s.Role == "skin" || s.Role == "face") && (s.Material.ToLowerInvariant().Contains("face") || bare.Count == 0);
            foreach (var s in e.Surfs.Where(Face))
            {
                var a = e.Points(s);
                for (int i = 0; i < a.V.Length; i++)
                    if (In(f.Near[a.B[i * 4]], "Head", "LeftEye", "RightEye") && a.V[i].y > f.At["Head"].y) f.Head.Add(a.V[i]);
            }
            if (!f.Head.Any) return;
            Eyes(e, f);
            // L'arrière du crâne appartient souvent au maillage du corps.
            foreach (var s in bare)
            {
                var a = e.Points(s);
                for (int i = 0; i < a.V.Length; i++) if (a.V[i].y > f.Eye.y && f.Near[a.B[i * 4]] == "Head") f.Head.Add(a.V[i]);
            }
            // Largeur prise aux tempes : des oreilles pointues n'élargissent pas les coiffures.
            float side = 0, tall = f.Head.Size.y, mid = f.At["Head"].x;
            foreach (var s in e.Surfs.Where(Face))
                foreach (var p in e.Points(s).V)
                    if (p.y > f.Eye.y + tall * 0.16f) side = Mathf.Max(side, Mathf.Abs(p.x - mid));
            if (side > tall * 0.2f)
            {
                f.Head.min.x = mid - side;
                f.Head.max.x = mid + side;
            }
        }

        /// Place des yeux et avancée du visage à leur hauteur : c'est là que se posent les lunettes.
        static void Eyes(Modele e, Mesure f)
        {
            var sum = Vector3.zero;
            int count = 0;
            foreach (var s in e.Surfs.Where(s => s.Role == "eye"))
                foreach (var p in e.Points(s).V) { sum += new Vector3(Mathf.Abs(p.x), p.y, p.z); count++; }
            var size = f.Head.Size;
            f.Eye = count > 0 ? sum / count : new Vector3(size.x * 0.23f, f.Head.min.y + size.y * 0.5f, f.Head.max.z);
            float deep = float.NegativeInfinity;
            foreach (var s in e.Surfs.Where(s => s.Role == "face" || s.Material.ToLowerInvariant().Contains("face")))
                foreach (var p in e.Points(s).V)
                    if (Mathf.Abs(p.y - f.Eye.y) < size.y * 0.08f && Mathf.Abs(Mathf.Abs(p.x) - f.Eye.x) < size.x * 0.1f) deep = Mathf.Max(deep, p.z);
            f.Brow = float.IsInfinity(deep) ? f.Head.max.z : deep;
        }

        /// Centre du crâne, déduit des yeux et de la largeur du visage.
        static Vector3 Skull(Mesure f) => new Vector3(f.Head.Center.x, f.Eye.y + f.Head.Size.x * 0.12f, Mathf.Lerp(f.Head.min.z, f.Head.max.z, 0.45f));

        static string Side(string b) => b.StartsWith("Left") ? "Left" : b.StartsWith("Right") ? "Right" : "";

        static string Next(Mesure f, string b)
        {
            var side = Side(b);
            if (Child.TryGetValue(b.Substring(side.Length), out var list))
                foreach (var c in list) if (f.At.ContainsKey(side + c)) return side + c;
            return "";
        }

        // --- Ajustement ---------------------------------------------------------------------------

        static float Shoulders(Mesure f) => Mathf.Max(Vector3.Distance(f.At["LeftUpperArm"], f.At["RightUpperArm"]), 0.05f);
        static float HeadScale(Mesure a, Mesure t) => a.Head.Any && t.Head.Any ? Mathf.Clamp(t.Head.Size.x / Mathf.Max(a.Head.Size.x, 0.01f), 0.7f, 1.5f) : Mathf.Clamp(Shoulders(t) / Shoulders(a), 0.75f, 1.35f);
        static Matrix4x4 Moved(Matrix4x4 basis, Vector3 from, Vector3 to) { var o = to - basis.MultiplyVector(from); basis.SetColumn(3, new Vector4(o.x, o.y, o.z, 1)); return basis; }

        /// Transformation de chaque os humanoïde, du modèle d'origine `a` (carrure de `body`) vers l'avatar `t`.
        static Dictionary<string, Matrix4x4> Moves(Mesure a, Mesure body, Mesure t)
        {
            var o = new Dictionary<string, Matrix4x4>();
            foreach (var b in a.At.Keys)
            {
                var goal = b;
                while (!t.At.ContainsKey(goal))
                {
                    var up = goal switch
                    {
                        "UpperChest" => "Chest", "Chest" => "Spine", "Spine" => "Hips", "Neck" => "Head", "LeftShoulder" => "Chest", "RightShoulder" => "Chest", "LeftToes" => "LeftFoot", "RightToes" => "RightFoot",
                        "LeftEye" => "Head", "RightEye" => "Head", "Jaw" => "Head", _ => goal.StartsWith("Left") ? "LeftHand" : "RightHand",
                    };
                    if (up == goal || In(up, "LeftHand", "RightHand") && !t.At.ContainsKey(up)) { goal = up.Replace("Hand", "LowerArm"); break; }
                    goal = up;
                }
                if (!t.At.ContainsKey(goal)) continue;
                Vector3 from = goal != b && a.At.ContainsKey(goal) ? a.At[goal] : a.At[b], to = t.At[goal], da = Vector3.up, db = Vector3.up;
                var next = Next(a, a.At.ContainsKey(goal) ? goal : b);
                body.Size.TryGetValue(goal, out var s);
                t.Size.TryGetValue(goal, out var d);
                float len = 1, wide0 = Shoulders(t) / Shoulders(a);
                if (next != "" && t.At.ContainsKey(next))
                {
                    da = a.At[next] - from;
                    db = t.At[next] - to;
                    len = Mathf.Clamp(db.magnitude / Mathf.Max(da.magnitude, 0.001f), 0.6f, 1.6f);
                }
                Matrix4x4 basis;
                if (In(goal, Trunk))
                {
                    bool both = s != null && d != null;
                    float wide = both ? Mathf.Clamp(d.Wide / Mathf.Max(s.Wide, 0.001f), 0.75f, 1.4f) : wide0;
                    float deep = both && s.Trunk && d.Trunk ? Mathf.Clamp((d.Front - d.Back) / Mathf.Max(s.Front - s.Back, 0.01f), 0.75f, 1.4f) : wide;
                    basis = Matrix4x4.Scale(new Vector3(wide, len, deep));
                    if (both && s.Trunk && d.Trunk) to.z += (d.Front + d.Back) * 0.5f - (s.Front + s.Back) * 0.5f * deep;
                }
                else if (In(goal, "Head", "LeftEye", "RightEye")) basis = Matrix4x4.Scale(Vector3.one * HeadScale(body, t));
                else if (Limbs.Any(goal.EndsWith))
                {
                    float r = s != null && d != null ? Mathf.Clamp(d.R / Mathf.Max(s.R, 0.001f), 0.7f, 1.5f) : wide0;
                    var x = da.normalized;
                    var y = Vector3.Cross(x, Mathf.Abs(x.z) < 0.9f ? Vector3.forward : Vector3.up).normalized;
                    var m = Calc.Axes(x, y, Vector3.Cross(x, y));
                    basis = Matrix4x4.Rotate(Quaternion.FromToRotation(x, db.normalized)) * m * Matrix4x4.Scale(new Vector3(len, r, r)) * m.transpose;
                }
                else basis = Matrix4x4.Scale(Vector3.one * (goal.EndsWith("Foot") || goal.EndsWith("Hand") ? Mathf.Clamp(len, 0.75f, 1.35f) : wide0));
                o[b] = Moved(basis, from, to);
                // Une chaussure suit la longueur et la largeur du pied, pas celles de la jambe.
                var foot = goal.Replace("Toes", "Foot");
                if (body.Feet.TryGetValue(foot, out var p) && t.Feet.TryGetValue(foot, out var q) && body.At.ContainsKey(goal))
                {
                    var k = new Vector3(Mathf.Clamp(q.Size.x / Mathf.Max(p.Size.x, 0.01f), 0.7f, 1.5f), Mathf.Clamp(q.Size.y / Mathf.Max(p.Size.y, 0.01f), 0.7f, 1.5f), Mathf.Clamp(q.Size.z / Mathf.Max(p.Size.z, 0.01f), 0.7f, 1.5f));
                    var at = q.Center - Vector3.Scale(p.Center, k);
                    at.y = q.min.y - p.min.y * k.y;
                    o[b] = Matrix4x4.TRS(at, Quaternion.identity, k);
                }
            }
            return o;
        }

        /// Petite grille de voisinage : retrouve vite les points proches.
        class Grille3 : Dictionary<Vector3Int, List<(Vector3 p, Vector3 n)>>
        {
            public static Vector3Int Key(Vector3 p) => Vector3Int.FloorToInt(p / Cell);

            public void Put(Vector3 p, Vector3 n)
            {
                var c = Key(p);
                if (!TryGetValue(c, out var l)) this[c] = l = new List<(Vector3, Vector3)>();
                l.Add((p, n));
            }

            public void Put(Vector3[] v, Vector3[] n) { for (int i = 0; i < v.Length; i++) Put(v[i], n[i]); }

            public bool Nearest(Vector3 p, out (Vector3 p, Vector3 n) best)
            {
                best = default;
                var c = Key(p);
                float d = Cell * Cell * 1.6f;
                bool any = false;
                for (int x = -1; x < 2; x++) for (int y = -1; y < 2; y++) for (int z = -1; z < 2; z++)
                    if (TryGetValue(c + new Vector3Int(x, y, z), out var l))
                        foreach (var q in l)
                        {
                            float k = (p - q.p).sqrMagnitude;
                            if (k < d) { d = k; best = q; any = true; }
                        }
                return any;
            }

            /// Un tissu passe-t-il devant ce point de peau ? Un peu dessous compte aussi : c'est là qu'elle percerait.
            public bool Covers(Vector3 p, Vector3 n, float reach = 0.034f)
            {
                var c = Key(p);
                int s = reach > Cell ? 2 : 1;
                for (int x = -s; x <= s; x++) for (int y = -s; y <= s; y++) for (int z = -s; z <= s; z++)
                    if (TryGetValue(c + new Vector3Int(x, y, z), out var l))
                        foreach (var q in l)
                        {
                            var d = q.p - p;
                            float up = Vector3.Dot(d, n);
                            if (up > -0.045f && up < reach && (d - n * up).sqrMagnitude < 0.0006f && Vector3.Dot(n, q.n) > 0.25f) return true;
                        }
                return false;
            }
        }

        class Couche3 { public Voulu W; public Modele Src; public Nappe S; public Points A; public Mesure F; public HashSet<int> Used; public int Layer; }

        /// Numéro d'un os greffé, distinct des os de l'avatar.
        static int Ref(int layer, int bone) => -(layer * 100000 + bone) - 10;

        /// Tenue complète. `wanted` va de la couche la plus proche du corps à la plus haute.
        /// `gone` : rôles retirés du modèle d'origine, pour vérifier que les nouvelles pièces couvrent les mêmes endroits.
        public static Tenue Fit(Modele e, List<Voulu> wanted, ICollection<string> gone, Func<string, Modele> get)
        {
            var t = Frame(e);
            if (t.Error != "") return new Tenue { Error = t.Error };
            var o = new Tenue { M = t, Back = t.At.TryGetValue("Chest", out var chest) ? chest.z - 0.09f : -0.09f, Crown = t.Head.Any ? t.Head.max.y : 0 };
            var under = new Grille3();
            var skins = new List<(Nappe s, Points a)>();
            foreach (var s in e.Surfs.Where(s => s.Role == "skin" && !s.Material.ToLowerInvariant().Contains("face")))
            {
                var a = e.Points(s);
                skins.Add((s, a));
                under.Put(a.V, a.N);
            }
            var trunk = Trunks(skins.Select(k => k.a), t);
            var over = new Dictionary<(string, int, int), float>(); // vêtements déjà posés, sans la peau
            var stack = new List<Couche3>();
            var grafts = new List<Action>();
            int count = 0;
            foreach (var w in wanted)
            {
                var src = get(w.File);
                var f = Frame(src);
                if (f.Error != "") return new Tenue { Error = f.Error };
                var body = w.Body != "" ? Frame(get(w.Body)) : f;
                var moves = Moves(f, body, t);
                var used = new HashSet<int>();
                var layer = new List<Points>();
                bool hairy = w.Slot == "hair" || w.Slot == "head";
                foreach (var s in src.Surfs)
                {
                    if (!w.Parts.Any(k => w.Exact ? s.Material == k : s.Material.Contains(k))) continue;
                    var a = src.Points(s);
                    Place(a, f, moves, In(w.Slot, "top", "jacket"));
                    if (!hairy)
                    {
                        if (In(w.Slot, "top", "jacket")) Lift(a, f, t, trunk, true);
                        for (int i = 0; i < a.V.Length; i++)
                        {
                            if (!under.Nearest(a.V[i], out var q)) continue;
                            float gap = Vector3.Dot(a.V[i] - q.p, q.n);
                            if (gap < Skin && gap > -Cell) a.V[i] += q.n * (Skin - gap);
                        }
                        if (over.Count > 0)
                        {
                            if (w.Slot == "neck") Forward(a, t, over);
                            else if (w.Slot != "shoes" && w.Slot != "bottom") Lift(a, f, t, over);
                        }
                        if (w.Slot == "shoes") foreach (var p in a.V) o.Sole = Mathf.Min(o.Sole, p.y);
                    }
                    if (w.Slot == "hair" && t.Head.Any) HairBox(a, t, o);
                    layer.Add(a);
                    stack.Add(new Couche3 { W = w, Src = src, S = s, A = a, F = f, Used = used, Layer = count });
                }
                if (w.Cap != "" && t.Head.Any) foreach (var a in layer) UnderHat(a, o, w.Cap);
                if (!hairy)
                    foreach (var a in layer)
                    {
                        under.Put(a.V, a.N);
                        if (!In(w.Slot, "top", "jacket", "bottom")) continue;
                        Wrap(a, f, t, over);
                        if (w.Slot == "bottom") continue;
                        foreach (var p in a.V)
                            if (Mathf.Abs(p.x) < 0.09f && p.y > t.At["Spine"].y && p.y < t.At["LeftUpperArm"].y)
                            {
                                o.Back = Mathf.Min(o.Back, p.z);
                                o.Front = Mathf.Max(o.Front, p.z);
                            }
                    }
                int id = count++;
                grafts.Add(() => Graft(used, src, f, e, t, moves, id, o));
            }
            if (gone != null && gone.Count > 0) o.Hole = Hole(e, t, gone, skins, stack);
            // De la couche la plus haute à la plus basse : ce qui est couvert n'est pas dessiné et ne peut donc pas dépasser.
            stack.Reverse();
            var cover = new Grille3();
            for (int k = 0; k < stack.Count; k++)
            {
                var q = stack[k];
                bool cloth = !In(q.W.Slot, "hair", "head");
                var whole = q.A.I;
                if (cloth && cover.Count > 0) q.A.I = Uncovered(q.A, cover);
                if (cloth && (k + 1 == stack.Count || stack[k + 1].Layer != q.Layer))
                    for (int z = k; z >= 0 && stack[z].Layer == q.Layer; z--) Cover(stack[z].A, cover);
                if (q.A.I.Length == 0) q.A.I = whole.Take(3).ToArray();
                var part = Part(q.A, q.F, q.Src, e, t, q.Used, q.Layer);
                (part.Id, part.Slot, part.File, part.Material, part.From, part.Mat) = (q.W.Id, q.W.Slot, q.W.File, q.S.Material, q.Src, q.S.Mat);
                if (cloth && q.Used.Any(b => q.Src.Names[b].ToLowerInvariant() is var n && (n.Contains("skirt") || n.Contains("coat")))) part.Sit = Part(Seated(q.A, q.Src, q.F, e, t), t, e, e, t, null, -1);
                o.Parts.Add(part);
            }
            foreach (var g in grafts) g();
            // Sous un vêtement, la peau couverte n'est pas dessinée : elle ne peut pas dépasser quand on bouge.
            var veil = new Dictionary<(int, int), float>();
            foreach (var q in stack) if (!In(q.W.Slot, "hair", "head", "neck", "shoes")) Veil(q.A, q.F, t, veil);
            if (cover.Count > 0)
            {
                var tally = new int[4]; // buste nu, buste, bassin nu, bassin
                foreach (var (s, a) in skins)
                {
                    var all = a.I;
                    var kept = Uncovered(a, cover, t);
                    CountBare(a, t, all, veil, tally);
                    if (kept.Length == all.Length) continue;
                    a.I = kept;
                    o.Hide.Add(s.Id);
                    if (kept.Length == 0) continue;
                    var part = Part(a, t, e, e, t, null, -1);
                    (part.Slot, part.File, part.Material, part.From, part.Mat) = ("skin", e.Path_, s.Material, e, s.Mat);
                    o.Parts.Add(part);
                }
                // Un corps déjà creusé sous ses vêtements n'a presque plus de peau à montrer.
                o.BareChest = tally[1] > 60 ? tally[0] / (float)tally[1] : 0;
                o.BareHips = tally[3] > 60 ? tally[2] / (float)tally[3] : 0;
            }
            return o;
        }

        /// Volume de la coiffure au sommet du crâne : un bonnet doit le contenir.
        static void HairBox(Points a, Mesure t, Tenue o)
        {
            var mid = Skull(t);
            var high = a.V.Where(p => p.y > mid.y + t.Head.Size.x * 0.18f).ToList();
            if (high.Count == 0) return;
            var far = high.Select(p => p.x).OrderBy(x => x).ToList();
            var tops = high.Select(p => p.y).OrderBy(x => x).ToList();
            var deep = high.Select(p => p.z).OrderBy(x => x).ToList();
            int n = high.Count;
            o.Crown = Mathf.Max(o.Crown, tops[(int)(n * 0.97f)]);
            o.Hair.Add(new Boite(new Vector3(far[(int)(n * 0.03f)], mid.y, deep[(int)(n * 0.02f)]), new Vector3(far[(int)(n * 0.97f)], tops[n - 1], deep[(int)(n * 0.98f)])));
        }

        /// Part de la peau du buste et du bassin sans aucun tissu devant elle, même ample.
        static void CountBare(Points a, Mesure t, int[] all, Dictionary<(int, int), float> veil, int[] tally)
        {
            float low = t.At["Hips"].y, arm = t.At["LeftUpperArm"].y, high = Mathf.Lerp(t.At["Spine"].y, arm, 0.35f);
            for (int i = 0; i < all.Length; i += 3)
            {
                var p = a.V[all[i]];
                if (Mathf.Abs(p.x - t.At["Hips"].x) > Mathf.Abs(t.At["LeftUpperArm"].x) * 0.85f + (p.y < low + 0.05f ? 0.1f : 0)) continue;
                int zone = p.y > high && p.y < arm - 0.05f ? 0 : p.y > low - 0.17f && p.y < low + 0.05f ? 2 : -1;
                if (zone < 0) continue;
                tally[zone + 1]++;
                Around(t, "Spine", p, out var q);
                bool seen = false;
                for (int x = -1; x < 2; x++) for (int y = -1; y < 2; y++)
                    seen |= veil.TryGetValue((q.Row + y, Mod(q.Turn + x)), out float r) && r > q.Far - 0.03f;
                if (!seen) tally[zone]++;
            }
        }

        static int Mod(int turn) => (turn % Turns + Turns) % Turns;

        /// Rayon du tissu opaque autour du tronc.
        static void Veil(Points a, Mesure f, Mesure t, Dictionary<(int, int), float> veil)
        {
            for (int i = 0; i < a.I.Length; i += 3)
            {
                var b = Main(a, f, a.I[i]);
                if (!Solid(a, i) || b.EndsWith("Arm") || b.EndsWith("Hand")) continue;
                Vector3 x = a.V[a.I[i]], y = a.V[a.I[i + 1]], z = a.V[a.I[i + 2]];
                foreach (var p in new[] { (x + y + z) / 3, x, y, z })
                {
                    Around(t, "Spine", p, out var q);
                    var k = (q.Row, Mod(q.Turn));
                    veil[k] = Mathf.Max(veil.TryGetValue(k, out float r) ? r : 0, q.Far);
                }
            }
        }

        /// Part des endroits habillés par les vêtements retirés où il ne resterait ni peau ni tissu.
        static float Hole(Modele e, Mesure t, ICollection<string> gone, List<(Nappe s, Points a)> skins, List<Couche3> stack)
        {
            Dictionary<(string, int, bool), int> there = new Dictionary<(string, int, bool), int>(), before = new Dictionary<(string, int, bool), int>();
            foreach (var (_, a) in skins) Rows(a, t, there);
            foreach (var q in stack) if (!In(q.W.Slot, "hair", "head", "neck")) Rows(q.A, q.F, there);
            foreach (var s in e.Surfs)
            {
                if (In(s.Role, "face", "eye", "other") && !gone.Contains(s.Role)) Rows(e.Points(s), t, there);
                if (gone.Contains(s.Role) && !In(s.Role, "hair", "accessory")) Rows(e.Points(s), t, before);
            }
            return before.Count(k => k.Value > 3 && !there.ContainsKey(k.Key)) / (float)Mathf.Max(before.Count, 1);
        }

        /// Tranches de 6 cm occupées le long du tronc et de chaque membre.
        static void Rows(Points a, Mesure f, Dictionary<(string, int, bool), int> o)
        {
            float mid = f.At.TryGetValue("Spine", out var s) ? s.z : 0;
            for (int i = 0; i < a.V.Length; i++)
            {
                var b = Main(a, f, i);
                var p = a.V[i];
                (string, int, bool) k;
                if (b.EndsWith("Leg") || b.EndsWith("Foot") || b.EndsWith("Toes")) k = (b.Substring(0, 4), Mathf.FloorToInt(p.y / 0.06f), false);
                else if (b.EndsWith("Arm")) k = (b, Mathf.FloorToInt(Mathf.Abs(p.x) / 0.06f), false);
                else if (In(b, Trunk)) k = ("Tronc", Mathf.FloorToInt(p.y / 0.06f), p.z > mid);
                else continue;
                o[k] = (o.TryGetValue(k, out int n) ? n : 0) + 1;
            }
        }

        /// Range sous le chapeau les mèches qui en dépasseraient.
        static void UnderHat(Points a, Tenue o, string hat)
        {
            var at = Accessoires.Hat(o, hat, "");
            var back = at.inverse;
            bool cap = hat != "head_paille";
            var mid = Accessoires.Head + (cap ? new Vector3(0, 0.05f, -0.01f) : new Vector3(0, 0.15f, -0.02f));
            var r = cap ? new Vector3(0.33f, 0.33f, 0.33f) : new Vector3(0.285f, 0.22f, 0.285f);
            float low = mid.y + (cap ? 0.03f : -0.03f);
            for (int i = 0; i < a.V.Length; i++)
            {
                var p = back.MultiplyPoint3x4(a.V[i]);
                var d = new Vector3((p.x - mid.x) / r.x, (p.y - mid.y) / r.y, (p.z - mid.z) / r.z);
                if (p.y <= low || d.magnitude <= 1) continue;
                a.V[i] = at.MultiplyPoint3x4(Vector3.Lerp(p, mid + Vector3.Scale(d.normalized, r), Calc.Step(low, low + 0.05f, p.y)));
            }
        }

        /// `even` : le long du tronc, l'ajustement ne dépend que de la hauteur. Corsage et jupe restent ainsi joints à la taille.
        static void Place(Points a, Mesure f, Dictionary<string, Matrix4x4> moves, bool even = false)
        {
            var trunk = Array.ConvertAll(f.Near, b => even && In(b, Trunk));
            var steps = Trunk.Where(b => moves.ContainsKey(b) && f.At.ContainsKey(b)).Select(b => (f.At[b].y, m: moves[b])).OrderBy(k => k.y).ToList();
            Matrix4x4 Level(float y)
            {
                int k = steps.FindIndex(q => q.y > y);
                if (k == 0) return steps[0].m;
                if (k < 0) return steps[steps.Count - 1].m;
                float t = Mathf.InverseLerp(steps[k - 1].y, steps[k].y, y);
                var o = new Matrix4x4();
                for (int i = 0; i < 16; i++) o[i] = Mathf.Lerp(steps[k - 1].m[i], steps[k].m[i], t);
                return o;
            }
            var by = f.Near.Select(b => moves.TryGetValue(b, out var m) ? m : moves["Hips"]).ToArray();
            for (int i = 0; i < a.V.Length; i++)
            {
                Vector3 p = Vector3.zero, n = Vector3.zero;
                var level = even ? Level(a.V[i].y) : Matrix4x4.identity;
                for (int q = i * 4; q < i * 4 + 4; q++)
                {
                    float w = a.W[q];
                    if (w <= 0) continue;
                    var m = trunk[a.B[q]] ? level : by[a.B[q]];
                    p += m.MultiplyPoint3x4(a.V[i]) * w;
                    n += m.MultiplyVector(a.N[i]) * w;
                }
                a.V[i] = p;
                a.N[i] = n.normalized;
            }
        }

        struct Autour { public string Group; public int Row, Turn; public float Far; public Vector3 Dir; }

        /// Place d'un point autour du tronc ou d'un bras : tranche, direction et rayon. Faux ailleurs.
        static bool Around(Mesure t, string b, Vector3 p, out Autour o)
        {
            o = default;
            Vector3 from, axis = Vector3.up, x = Vector3.right;
            var group = "Tronc";
            if (b.EndsWith("Arm"))
            {
                var next = Next(t, b);
                if (next == "" || !t.At.ContainsKey(b)) return false;
                from = t.At[b];
                axis = (t.At[next] - from).normalized;
                x = Vector3.up;
                group = b;
            }
            else if (In(b, Trunk) || b.EndsWith("Shoulder") || b.EndsWith("UpperLeg"))
                from = new Vector3(t.At["Hips"].x, 0, (t.At["Hips"].z + (t.At.TryGetValue("Chest", out var c) || t.At.TryGetValue("Spine", out c) ? c.z : t.At["Hips"].z)) * 0.5f);
            else return false;
            var d = p - from;
            float along = Vector3.Dot(d, axis);
            d -= axis * along;
            var y = Vector3.Cross(axis, x).normalized;
            float angle = Mathf.Atan2(Vector3.Dot(d, y), Vector3.Dot(d, x));
            o = new Autour { Group = group, Row = Mathf.FloorToInt(along / Tall), Turn = Mathf.RoundToInt(angle / (2 * Mathf.PI) * Turns), Far = d.magnitude, Dir = d.normalized };
            return true;
        }

        /// Un nœud ou une cravate glisse devant le vêtement, sans être étiré.
        static void Forward(Points a, Mesure t, Dictionary<(string, int, int), float> env)
        {
            var box = new Boite();
            foreach (var p in a.V) box.Add(p);
            Around(t, "Spine", box.Center + new Vector3(0, 0, 0.001f), out var q);
            float need = 0;
            for (int y = Mathf.FloorToInt(box.min.y / Tall); y < Mathf.CeilToInt(box.max.y / Tall); y++)
                for (int x = -1; x < 2; x++)
                    if (env.TryGetValue(("Tronc", y, Mod(q.Turn + x)), out float r)) need = Mathf.Max(need, r);
            float push = Mathf.Clamp(need - q.Far - 0.004f, 0, 0.12f);
            for (int i = 0; i < a.V.Length; i++) a.V[i].z += push;
        }

        /// Enveloppe des vêtements déjà posés : rayon le plus grand par tranche et par direction.
        static void Wrap(Points a, Mesure f, Mesure t, Dictionary<(string, int, int), float> env)
        {
            for (int i = 0; i < a.V.Length; i++)
            {
                if (!Around(t, Main(a, f, i), a.V[i], out var q)) continue;
                var k = (q.Group, q.Row, Mod(q.Turn));
                env[k] = Mathf.Max(env.TryGetValue(k, out float r) ? r : 0, q.Far);
            }
        }

        /// Rayon moyen du buste dans chaque direction, bras et épaules non compris.
        static Dictionary<(string, int, int), float> Trunks(IEnumerable<Points> skins, Mesure t)
        {
            var sum = new Dictionary<(string, int, int), (float r, int n)>();
            foreach (var a in skins)
                for (int i = 0; i < a.I.Length; i += 3)
                {
                    int A = a.I[i], B = a.I[i + 1], C = a.I[i + 2];
                    if (!In(Main(a, t, A), Trunk) || !In(Main(a, t, B), Trunk) || !In(Main(a, t, C), Trunk)) continue;
                    for (int x = 0; x < 4; x++) for (int y = 0; y < 4 - x; y++)
                    {
                        if (!Around(t, "Spine", a.V[A] + (a.V[B] - a.V[A]) * (x / 3f) + (a.V[C] - a.V[A]) * (y / 3f), out var q)) continue;
                        var k = (q.Group, q.Row, Mod(q.Turn));
                        sum.TryGetValue(k, out var v);
                        sum[k] = (v.r + q.Far, v.n + 1);
                    }
                }
            return sum.ToDictionary(k => k.Key, k => k.Value.r / k.Value.n);
        }

        static string Main(Points a, Mesure f, int i) => f.Near[a.B[Best(a.W, i)]];

        /// Sommets confondus : un même numéro pour tous ceux qui sont au même endroit.
        static int[] Weld(Points a)
        {
            var weld = new Dictionary<Vector3Int, int>();
            var id = new int[a.V.Length];
            for (int i = 0; i < id.Length; i++)
            {
                var k = Vector3Int.RoundToInt(a.V[i] * 20000);
                if (!weld.TryGetValue(k, out id[i])) weld[k] = id[i] = i;
            }
            return id;
        }

        /// Écarte un vêtement de ceux qu'il recouvre, même épais. L'écart est lissé pour ne pas froisser le tissu.
        /// `body` : l'obstacle est le corps lui-même, et seul le tissu nettement enfoncé est écarté.
        static void Lift(Points a, Mesure f, Mesure t, Dictionary<(string, int, int), float> env, bool body = false)
        {
            int n = a.V.Length;
            var push = new float[n];
            var dir = new Vector3[n];
            var id = Weld(a);
            bool any = false;
            for (int i = 0; i < n; i++)
            {
                if (id[i] != i) continue;
                if (!Around(t, Main(a, f, i), a.V[i], out var q)) { dir[i] = a.N[i]; continue; }
                dir[i] = q.Dir;
                float top = 0;
                if (body)
                {
                    if (q.Group != "Tronc" || !env.TryGetValue((q.Group, q.Row, Mod(q.Turn)), out top) || top - q.Far < 0.012f) continue;
                }
                else for (int x = -1; x < 2; x++) for (int y = -1; y < 2; y++)
                    if (env.TryGetValue((q.Group, q.Row + y, Mod(q.Turn + x)), out float r)) top = Mathf.Max(top, r - (x == 0 && y == 0 ? 0 : 0.002f));
                if (top + Skin * 1.6f <= q.Far) continue;
                push[i] = Mathf.Min(top + Skin * 1.6f - q.Far, 0.14f);
                any = true;
            }
            if (!any) return;
            for (int turn = 0; turn < 8; turn++)
            {
                var sum = (float[])push.Clone();
                var count = Enumerable.Repeat(1, n).ToArray();
                for (int i = 0; i < a.I.Length; i += 3)
                {
                    int x = id[a.I[i]], y = id[a.I[i + 1]], z = id[a.I[i + 2]];
                    sum[x] += push[y] + push[z];
                    sum[y] += push[z] + push[x];
                    sum[z] += push[x] + push[y];
                    count[x] += 2; count[y] += 2; count[z] += 2;
                }
                for (int i = 0; i < n; i++) push[i] = turn < 4 ? Mathf.Max(push[i], sum[i] / count[i]) : Mathf.Lerp(push[i], sum[i] / count[i], 0.5f);
            }
            for (int turn = 0; turn < 5; turn++)
            {
                var mean = (Vector3[])dir.Clone();
                for (int i = 0; i < n; i++) dir[i] = dir[i].normalized;
                for (int i = 0; i < a.I.Length; i += 3)
                {
                    int x = id[a.I[i]], y = id[a.I[i + 1]], z = id[a.I[i + 2]];
                    mean[x] += dir[y] + dir[z];
                    mean[y] += dir[z] + dir[x];
                    mean[z] += dir[x] + dir[y];
                }
                dir = mean;
            }
            for (int i = 0; i < n; i++) a.V[i] += dir[id[i]].normalized * push[id[i]];
        }

        /// Version assise d'une jupe, d'une robe ou d'un manteau : le bas épouse les cuisses et se plie avec elles.
        static Points Seated(Points a, Modele src, Mesure f, Modele e, Mesure t)
        {
            // Un os souple rend sa part à l'os qui le porte.
            var o = new Points { V = a.V, N = a.N, UV = a.UV, I = a.I, B = a.B.Select(b => Target(e, f.Near[b])).ToArray(), W = a.W };
            if (!t.At.ContainsKey("LeftLowerLeg") || !t.At.ContainsKey("RightLowerLeg")) return o;
            o.V = (Vector3[])a.V.Clone();
            o.W = (float[])a.W.Clone();
            Vector3 hip = (t.At["LeftUpperLeg"] + t.At["RightUpperLeg"]) * 0.5f, knee = (t.At["LeftLowerLeg"] + t.At["RightLowerLeg"]) * 0.5f;
            float r = t.Size.TryGetValue("LeftUpperLeg", out var size) ? size.Wide : 0.08f, len = Mathf.Max(hip.y - knee.y, 0.05f);
            var ids = new[] { "Hips", "LeftUpperLeg", "RightUpperLeg", "LeftLowerLeg", "RightLowerLeg" }.Select(b => e.Bones[b]).ToArray();
            for (int i = 0; i < a.V.Length; i++)
            {
                var p = a.V[i];
                float leg = Calc.Step(-0.05f, 0.09f, hip.y - p.y), soft = 0;
                bool arm = false;
                for (int q = i * 4; q < i * 4 + 4; q++)
                {
                    var b = f.Near[a.B[q]];
                    if (!Human(src, f, a.B[q])) soft += a.W[q];
                    arm |= a.W[q] > 0.1f && (b.Contains("Arm") || b.Contains("Hand") || b.Contains("Shoulder"));
                }
                if (arm || leg <= 0 && soft < 0.05f) continue;
                float down = (hip.y - p.y) / len;
                var mid = Vector3.LerpUnclamped(hip, knee, Mathf.Clamp(down, 0, 1.4f));
                // Tissu tendu autour des deux jambes réunies, chaque épaisseur gardant son rang.
                float half = Mathf.Lerp(Mathf.Abs(t.At["LeftUpperLeg"].x - hip.x), Mathf.Abs(t.At["LeftLowerLeg"].x - knee.x), down);
                var core = new Vector2(mid.x + Mathf.Clamp(p.x - mid.x, -half, half), mid.z);
                var d = new Vector2(p.x, p.z) - core;
                float far = d.magnitude;
                if (far > 0.001f)
                {
                    var goal = core + d / far * (r + 0.016f + Mathf.Clamp(far - r, 0, 0.3f) * 0.1f);
                    o.V[i] = Vector3.Lerp(p, new Vector3(goal.x, p.y, goal.y), leg);
                }
                float side = Calc.Step(-0.05f, 0.05f, p.x - mid.x), low = Calc.Step(-0.04f, 0.05f, knee.y - p.y);
                var w = new[] { 1 - leg, leg * side * (1 - low), leg * (1 - side) * (1 - low), leg * side * low, leg * (1 - side) * low };
                var order = new[] { 0, 1, 2, 3, 4 };
                Array.Sort(order, (x, y) => w[y].CompareTo(w[x]));
                float sum = w[order[0]] + w[order[1]] + w[order[2]] + w[order[3]];
                for (int q = 0; q < 4; q++) { o.B[i * 4 + q] = ids[order[q]]; o.W[i * 4 + q] = w[order[q]] / sum; }
            }
            return o;
        }

        /// Points d'un vêtement, sommets et intérieur des triangles, pour savoir ce qu'il recouvre.
        static void Cover(Points a, Grille3 grid)
        {
            if (a.Alpha == null) grid.Put(a.V, a.N);
            for (int i = 0; i < a.I.Length; i += 3)
            {
                int A = a.I[i], B = a.I[i + 1], C = a.I[i + 2];
                Vector3 p = a.V[A], q = a.V[B], r = a.V[C];
                // Un point tous les 18 mm, même au milieu d'un grand triangle.
                int steps = Mathf.Min(Mathf.CeilToInt(Mathf.Sqrt(Mathf.Max((p - q).sqrMagnitude, (q - r).sqrMagnitude, (p - r).sqrMagnitude)) / 0.018f), 8);
                for (int x = 0; x <= steps; x++)
                    for (int y = 0; y <= steps - x; y++)
                    {
                        if (x == 0 && (y == 0 || y == steps) || x == steps) continue;
                        float u = (float)x / steps, v = (float)y / steps;
                        if (a.Alpha != null)
                        {
                            var uv = a.UV[A] + (a.UV[B] - a.UV[A]) * u + (a.UV[C] - a.UV[A]) * v;
                            if (!a.Alpha.Solid(uv.x, uv.y)) continue;
                        }
                        grid.Put(p + (q - p) * u + (r - p) * v, a.N[A]);
                    }
            }
        }

        /// Le milieu du triangle est-il opaque ?
        static bool Solid(Points a, int i)
        {
            if (a.Alpha == null) return true;
            var u = (a.UV[a.I[i]] + a.UV[a.I[i + 1]] + a.UV[a.I[i + 2]]) / 3;
            return a.Alpha.Solid(u.x, u.y);
        }

        /// Triangles à garder : ceux qui touchent une zone découverte, avec une marge.
        /// `t` : corps mesuré. Son buste reste caché même sous un tissu ample.
        static int[] Uncovered(Points a, Grille3 cover, Mesure t = null)
        {
            float low = t == null ? 0 : t.At["Spine"].y, high = t == null ? -1 : t.At["LeftUpperArm"].y - 0.04f, side = t == null ? 0 : Mathf.Abs(t.At["LeftUpperArm"].x);
            float Reach(Vector3 p) => p.y > low && p.y < high && Mathf.Abs(p.x) < side ? 0.065f : 0.034f;
            var id = Weld(a);
            var bare = new bool[id.Length];
            for (int i = 0; i < id.Length; i++) if (id[i] == i) bare[i] = !cover.Covers(a.V[i], a.N[i], Reach(a.V[i]));
            for (int ring = 0; ring < 3; ring++)
            {
                var more = (bool[])bare.Clone();
                for (int i = 0; i < a.I.Length; i += 3)
                {
                    int x = id[a.I[i]], y = id[a.I[i + 1]], z = id[a.I[i + 2]];
                    if (bare[x] || bare[y] || bare[z]) more[x] = more[y] = more[z] = true;
                }
                bare = more;
            }
            var o = new List<int>();
            for (int i = 0; i < a.I.Length; i += 3)
                if (bare[id[a.I[i]]] || bare[id[a.I[i + 1]]] || bare[id[a.I[i + 2]]]) { o.Add(a.I[i]); o.Add(a.I[i + 1]); o.Add(a.I[i + 2]); }
            return o.ToArray();
        }

        /// Pièce prête à porter : sommets dans le repère du fichier de l'avatar, un lien par os utilisé.
        /// layer < 0 : les os sont déjà ceux de l'avatar.
        static Piece Part(Points a, Mesure f, Modele src, Modele e, Mesure t, HashSet<int> used, int layer)
        {
            var refs = new List<int>();
            var slot = new Dictionary<int, int>();
            var b = new int[a.B.Length];
            for (int i = 0; i < b.Length; i++)
            {
                int bone = a.W[i] <= 0 ? a.B[Best(a.W, i / 4)] : a.B[i];
                if (!slot.TryGetValue(bone, out int k))
                {
                    slot[bone] = k = refs.Count;
                    if (layer < 0) refs.Add(bone);
                    else if (Human(src, f, bone)) refs.Add(Target(e, f.Near[bone]));
                    else { refs.Add(Ref(layer, bone)); used.Add(bone); }
                }
                b[i] = k;
            }
            var to = e.To.Inverse;
            // Seconde coordonnée : la hauteur dans le vêtement, pour les dégradés et les reflets arc-en-ciel.
            float low = float.PositiveInfinity, high = float.NegativeInfinity;
            foreach (var p in a.V) { low = Mathf.Min(low, p.y); high = Mathf.Max(high, p.y); }
            return new Piece
            {
                V = Array.ConvertAll(a.V, to.At), N = Array.ConvertAll(a.N, n => to.q * n), UV = a.UV, I = a.I, W = a.W, B = b, Refs = refs.ToArray(),
                Fall = Array.ConvertAll(a.V, p => new Vector2(0, (high - p.y) / Mathf.Max(high - low, 0.001f))),
            };
        }

        static bool Human(Modele m, Mesure f, int bone) => m.Bones.TryGetValue(f.Near[bone], out int b) && b == bone;
        static int Target(Modele e, string goal) => e.Bones.TryGetValue(goal, out int b) ? b : e.Bones[StandIn(e, goal)];

        static string StandIn(Modele e, string b)
        {
            string First(params string[] l) => l.FirstOrDefault(e.Bones.ContainsKey) ?? "Hips";
            if (In(b, "UpperChest", "LeftShoulder", "RightShoulder", "Chest", "Spine")) return First("UpperChest", "Chest", "Spine");
            if (In(b, "Neck", "LeftEye", "RightEye", "Jaw")) return "Head";
            var side = Side(b);
            if (b.EndsWith("Toes") || b.EndsWith("Foot") || b.EndsWith("LowerLeg")) return First(side + "Foot", side + "LowerLeg", side + "UpperLeg");
            return side == "" ? "Hips" : First(side + "Hand", side + "LowerArm", side + "UpperArm");
        }

        /// Os souples d'un vêtement (jupe, capuche, mèches) greffés sur l'avatar, avec leurs réglages de souplesse.
        static void Graft(HashSet<int> used, Modele src, Mesure f, Modele e, Mesure t, Dictionary<string, Matrix4x4> moves, int layer, Tenue o)
        {
            if (used.Count == 0) return;
            var keep = new SortedSet<int>();
            foreach (int bone in used)
                for (int k = bone; k >= 0 && !Human(src, f, k); k = src.Up[k]) keep.Add(k);
            // Les pointes de chaîne règlent la souplesse du dernier maillon.
            foreach (int i in Enumerable.Range(0, src.Names.Length).Where(i => !Human(src, f, i) && src.Up[i] >= 0 && keep.Contains(src.Up[i])).ToList()) keep.Add(i);
            Matrix4x4 Move(int i) => moves.TryGetValue(f.Near[i], out var m) ? m : moves["Hips"];
            var spin = Quaternion.Inverse(e.To.q) * src.To.q;
            // Un parent vient toujours avant ses enfants.
            int Depth(int i) { int d = 0; while ((i = src.Up[i]) >= 0) d++; return d; }
            foreach (int i in keep.OrderBy(Depth))
            {
                int up = src.Up[i];
                o.Index[Ref(layer, i)] = o.Grafts.Count;
                o.Grafts.Add(new Greffe
                {
                    Name = $"V{layer}_{src.Names[i]}", Up = up >= 0 && keep.Contains(up) ? Ref(layer, up) : Target(e, f.Near[i]),
                    Rest = new Pos(e.To.Inverse.At(Move(i).MultiplyPoint3x4(src.To.At(src.RestG[i].p))), spin * src.RestG[i].q),
                });
            }
            int first = o.Colliders.Count;
            foreach (var c in src.Data.Colliders)
            {
                var n = new Vrm.Obstacle { Node = int.MinValue, Offset = c.Offset, Tail = c.Tail, Radius = c.Radius };
                if (c.Node >= 0 && c.Node < f.Near.Length && e.Bones.TryGetValue(f.Near[c.Node], out int goal))
                {
                    n.Node = keep.Contains(c.Node) ? Ref(layer, c.Node) : goal;
                    var r = Quaternion.Inverse(keep.Contains(c.Node) ? spin * src.RestG[c.Node].q : e.RestG[goal].q) * spin * src.RestG[c.Node].q;
                    float k = Move(c.Node).GetColumn(0).magnitude;
                    n.Offset = r * c.Offset * k;
                    n.Tail = r * c.Tail * k;
                    n.Radius = c.Radius * k;
                }
                o.Colliders.Add(n);
            }
            foreach (var s in src.Data.Springs)
            {
                if (!keep.Contains(s.Joints[0].Node)) continue;
                o.Springs.Add(new Vrm.Chaine
                {
                    Tree = s.Tree, Colliders = s.Colliders.Select(c => first + c).ToList(),
                    Joints = s.Joints.Where(j => keep.Contains(j.Node)).Select(j => new Vrm.Maillon { Node = Ref(layer, j.Node), Radius = j.Radius, Stiffness = j.Stiffness, Gravity = j.Gravity, Drag = j.Drag, Dir = j.Dir }).ToList(),
                });
            }
        }

        // --- Demande et mémoire ---------------------------------------------------------------------

        static readonly Dictionary<string, Task<Tenue>> Made = new Dictionary<string, Task<Tenue>>();
        static readonly List<string> Order = new List<string>();
        static readonly SemaphoreSlim Room = new SemaphoreSlim(Mathf.Clamp(Environment.ProcessorCount / 3, 1, 4));

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Reset() { Made.Clear(); Order.Clear(); }

        public static string Key(string path, List<Voulu> wanted, IEnumerable<string> gone = null) =>
            Modele.Key(path) + "|" + string.Join(",", gone ?? new string[0]) + "|" + string.Join("|", wanted.Select(w => w.Id + "@" + w.File + w.Cap));

        /// Prépare une tenue en arrière-plan. La même demande n'est calculée qu'une fois.
        public static Task<Tenue> Make(string path, List<Voulu> wanted, List<string> gone = null)
        {
            var k = Key(path, wanted, gone);
            if (Made.TryGetValue(k, out var t)) return t;
            var files = new[] { path }.Concat(wanted.SelectMany(w => new[] { w.File, w.Body })).Where(f => f != "").Distinct().ToDictionary(f => f, Modele.Load);
            Made[k] = t = Fond.Run(async () =>
            {
                var models = new Dictionary<string, Modele>();
                foreach (var f in files)
                {
                    var m = await f.Value.ConfigureAwait(Fond.Web);
                    if (m.Error != "") return new Tenue { Error = m.Error };
                    models[f.Key] = m;
                }
                Tenue Sew()
                {
                    try { return Fit(models[path], wanted, gone, f => models[f]); }
                    catch (Exception e) when (e is KeyNotFoundException || e is IndexOutOfRangeException || e is ArgumentException)
                    {
                        Debug.LogException(e);
                        return new Tenue { Error = "Cette tenue ne convient pas à cet avatar." };
                    }
                }
                // Dans un navigateur, un sémaphore réveille les suivants sur un fil qui n'existe pas : chacun passe à son tour autrement.
                if (Fond.Web) return await Fond.Run(Sew);
                await Room.WaitAsync().ConfigureAwait(false);
                try { return Sew(); } finally { Room.Release(); }
            });
            Order.Add(k);
            if (Order.Count > 60) { Made.Remove(Order[0]); Order.RemoveAt(0); }
            return t;
        }

        /// Oublie les tenues ajustées à un modèle importé qui n'est plus en mémoire.
        public static void Drop(string key)
        {
            foreach (var k in Order.Where(k => k.StartsWith(key + "|")).ToList()) { Made.Remove(k); Order.Remove(k); }
        }

        public static void Forget(string path, List<Voulu> wanted) { var k = Key(path, wanted); Made.Remove(k); Order.Remove(k); }
    }
}
