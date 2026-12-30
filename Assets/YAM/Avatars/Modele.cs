using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.Rendering;

namespace Yam
{
    /// Partie d'un modèle portant un seul matériau.
    public class Nappe
    {
        public int Id, Node, MeshId, Mat, Skin;
        public string Material = "", MeshName = "", Role = "";
        public Vector3[] V, N;
        public Vector2[] UV;
        public int[] I, B; // B : os, quatre par sommet
        public float[] W;
        public List<(int index, Vector3[] dp, Vector3[] dn)> Morphs = new List<(int, Vector3[], Vector3[])>();
        public Dictionary<int, string> MorphNames = new Dictionary<int, string>();
        public Mesh Mesh; // créé à la première utilisation
        public int[] MeshBones;
        public int Local(int morph) => Morphs.FindIndex(m => m.index == morph);
    }

    /// Sommets d'une nappe au repos, dans nos axes. Le tailleur travaille sur une copie.
    public class Points
    {
        public Vector3[] V, N;
        public Vector2[] UV;
        public int[] I, B;
        public float[] W;
        public Image2D Alpha;
        public Points Copy() => new Points { V = (Vector3[])V.Clone(), N = (Vector3[])N.Clone(), UV = UV, I = I, B = B, W = W, Alpha = Alpha };
    }

    /// Partage un long travail entre plusieurs images : rend la main dès que la tranche est épuisée.
    public class Tranche
    {
        const float Most = 0.004f;
        float _since = Time.realtimeSinceStartup;
        int _frame = Time.frameCount;

        public async Task Next()
        {
            if (_frame != Time.frameCount) (_frame, _since) = (Time.frameCount, Time.realtimeSinceStartup);
            if (Time.realtimeSinceStartup - _since < Most) return;
            await Awaitable.NextFrameAsync();
            (_frame, _since) = (Time.frameCount, Time.realtimeSinceStartup);
        }
    }

    /// Modèle humanoïde GLB, glTF ou VRM lu en mémoire. La lecture se fait hors du fil principal.
    public class Modele
    {
        public const long MaxBytes = 150L * 1024 * 1024;
        static int Keep => Appareil.Leger ? 2 : 6; // modèles importés ; ceux du jeu restent en mémoire

        public string Error = "", Path_;
        public Glb File_;
        public Vrm Data;
        public string[] Names;
        public int[] Up;
        public Pos[] Rest, RestG;
        public Vector3[] Scale;
        public int[][] Kids;
        public List<Nappe> Surfs = new List<Nappe>();
        public Dictionary<string, int> Bones; // nom humanoïde -> os
        public Pos To = Pos.Id; // du modèle vers nos axes
        public Mesure Frame;
        public Boite Box; // encombrement au repos, dans nos axes
        public float Thigh, BackLow, BackHigh, ArmRadius;
        public readonly object Lock = new object();
        List<(int[] joints, Matrix4x4[] bind)> _skins = new List<(int[], Matrix4x4[])>();
        Image2D[] _images;
        int[] _texImage;
        readonly Dictionary<(int, bool, bool), Texture2D> _tex = new Dictionary<(int, bool, bool), Texture2D>(); // image, mesures, bords arrêtés
        readonly Dictionary<int, Material> _mats = new Dictionary<int, Material>();
        readonly Dictionary<Nappe, Points> _points = new Dictionary<Nappe, Points>();

        public static readonly string[] Required = { "Hips", "Head", "LeftUpperArm", "RightUpperArm", "LeftUpperLeg", "RightUpperLeg" };

        // --- Mémoire ---------------------------------------------------------------------------

        static readonly Dictionary<string, Task<Modele>> Cache = new Dictionary<string, Task<Modele>>();
        static readonly List<string> Own = new List<string>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Reset() { Cache.Clear(); Own.Clear(); Idle.Clear(); }

        public static string Key(string path) => path.StartsWith(Catalogue.Root) ? path : path + "|" + (File.Exists(path) ? File.GetLastWriteTimeUtc(path).Ticks : 0);

        public static Task<Modele> Load(string path)
        {
            var key = Key(path);
            if (Cache.TryGetValue(key, out var t))
            {
                if (Own.Remove(key)) Own.Add(key); // le plus récent en dernier
                return t;
            }
            Cache[key] = t = VroidHub.Is(path) ? FromHub(path, key) : Fond.Web ? FromWeb(path, key) : Task.Run(() => Read(path));
            if (!path.StartsWith(Catalogue.Root))
            {
                Own.Add(key);
                for (int i = 0; Own.Count > Keep && i < Own.Count - 1;) if (Busy(Own[i])) i++; else Evict(Own[i]);
            }
            return t;
        }

        /// Dans un navigateur : le fichier est d'abord reçu. Un échec n'est pas retenu, pour pouvoir réessayer.
        static async Task<Modele> FromWeb(string path, string key)
        {
            bool ok = await Fichiers.Need(path);
            var m = ok ? await Fond.Run(() => Read(path)) : Bad("Téléchargement impossible. Vérifiez la connexion.");
            if (ok) Fichiers.Done(path); else { await Task.Yield(); Cache.Remove(key); }
            return m;
        }

        // --- Qui s'en sert ? ---------------------------------------------------------------------

        static readonly List<Modele> Idle = new List<Modele>(); // plus portés, encore prêts sur la carte graphique
        int _users;

        static int Spare(bool game) => Appareil.Leger ? game ? 4 : 0 : game ? 16 : 1;
        bool Game => (Path_ ?? "").StartsWith(Catalogue.Root);

        static bool Busy(string key) => Cache.TryGetValue(key, out var t) && (!t.IsCompleted || t.Result._users > 0);

        static void Evict(string key)
        {
            if (Cache.TryGetValue(key, out var t) && t.IsCompleted) t.Result.Drop();
            Cache.Remove(key);
            Own.Remove(key);
            Tailleur.Drop(key);
        }

        public void Hold() { _users++; Idle.Remove(this); }
        public void Release() { if (--_users == 0) Rest_(); }

        /// Plus personne ne le porte : seuls les derniers restent prêts à être remis.
        void Rest_()
        {
            Idle.Remove(this);
            Idle.Add(this);
            bool game = Game;
            var same = Idle.Where(m => m.Game == game).ToList();
            for (int i = 0; i < same.Count - Spare(game); i++) same[i].Drop();
        }

        /// Rend la mémoire graphique. Tout se refait au besoin à partir du fichier déjà lu.
        void Drop()
        {
            Idle.Remove(this);
            if (_users > 0) return;
            foreach (var m in _mats.Values) if (m != null) UnityEngine.Object.Destroy(m);
            foreach (var t in _tex.Values) if (t != null) UnityEngine.Object.Destroy(t);
            foreach (var s in Surfs) { if (s.Mesh != null) UnityEngine.Object.Destroy(s.Mesh); s.Mesh = null; }
            _mats.Clear();
            _tex.Clear();
            if (_images != null) foreach (var i in _images) i?.Drop();
        }

        static readonly SemaphoreSlim Hands = new SemaphoreSlim(Mathf.Clamp(Environment.ProcessorCount / 2, 1, 4));

        /// Lit les images de ces matières en arrière-plan, puis les envoie à la carte graphique par petites tranches.
        public async Task Warm(IEnumerable<int> mats, Tranche clock)
        {
            Idle.Remove(this);
            var ids = mats.Distinct().ToList();
            var need = ids.Where(Data.Materials.ContainsKey).SelectMany(i => Data.Materials[i].Textures).Where(x => x.Value >= 0)
                .Select(x => (tex: x.Value, data: Matiere.Data(x.Key), clamp: x.Key == "_MatcapTex")).Distinct().Where(x => Picture(x.tex) != null && !_tex.ContainsKey(Slot(x.tex, x.data, x.clamp))).ToList();
            var jobs = need.Select(x => (x, job: Fond.Web ? Fond.Run(() => Picture(x.tex).Decode()) : Task.Run(async () =>
            {
                await Hands.WaitAsync().ConfigureAwait(false);
                try { Picture(x.tex).Decode(); } finally { Hands.Release(); }
            }))).ToList();
            foreach (var (x, job) in jobs)
            {
                await job;
                Texture(x.tex, x.data, x.clamp);
                await clock.Next();
            }
            foreach (var i in ids) Material(i);
            if (_users == 0) Rest_();
        }

        /// Le modèle peut-il être demandé ? Un avatar VRoid Hub n'est pas un fichier.
        public static bool Exists(string path) => VroidHub.Is(path) || File.Exists(path);

        /// Avatar VRoid Hub : reçu en mémoire, jamais modifié. Un échec n'est pas retenu, pour pouvoir réessayer.
        static async Task<Modele> FromHub(string path, string key)
        {
            await Task.Yield();
            var (data, bad) = await VroidHub.Bytes(path);
            var m = bad != "" ? Bad(bad) : await Fond.Run(() => Safe(() =>
            {
                if (data.Length > MaxBytes) return Bad("Cet avatar est trop lourd (150 Mo maximum).");
                var o = new Modele { Path_ = path, File_ = Glb.Read(data) };
                o.Parse();
                o.File_ = null;
                o.Data.Locked = true;
                return o;
            }));
            if (m.Error != "") { Cache.Remove(key); Own.Remove(key); }
            return m;
        }

        /// Mémoire presque pleine sur un téléphone : oublie les modèles importés, relus au besoin.
        public static void Forget()
        {
            foreach (var k in Own.Where(k => !Busy(k)).ToList()) Evict(k);
            foreach (var m in Idle.ToList()) m.Drop();
            Resources.UnloadUnusedAssets();
        }

        // --- Lecture ---------------------------------------------------------------------------

        public static Modele Read(string path) => Safe(() =>
            {
                if (!File.Exists(path)) return Bad("Fichier introuvable.");
                if (!new[] { ".glb", ".gltf", ".vrm" }.Contains(Path.GetExtension(path).ToLowerInvariant())) return Bad("Format non pris en charge. Choisissez un fichier VRM, GLB ou glTF.");
                if (new FileInfo(path).Length > MaxBytes) return Bad("Fichier illisible ou trop lourd (150 Mo maximum).");
                var m = new Modele { Path_ = path, File_ = Glb.Open(path) };
                m.Parse();
                m.File_ = null; // tout est lu
                return m;
            });

        static Modele Safe(Func<Modele> read)
        {
            try { return read(); }
            catch (Exception e) when (e is FormatException || e is IOException || e is UnauthorizedAccessException) { return Bad("Ce modèle ne peut pas être lu. " + e.Message); }
            catch (Exception e) when (e is IndexOutOfRangeException || e is ArgumentException || e is NullReferenceException || e is OverflowException || e is OutOfMemoryException) { return Bad("Ce modèle ne peut pas être lu."); }
        }

        /// Objet sans squelette : seulement ses surfaces et son encombrement.
        public static Modele ReadProp(string path)
        {
            var m = new Modele { Path_ = path, File_ = Glb.Open(path), Prop = true };
            m.Parse();
            foreach (var s in m.Surfs) foreach (var p in m.Points(s).V) m.Box.Add(p);
            return m;
        }

        public bool Prop;

        static Modele Bad(string text) => new Modele { Error = text };

        void Parse()
        {
            Data = Vrm.Parse(File_.Root);
            var nodes = File_.List("nodes");
            int n = nodes.Count;
            Names = nodes.Select((o, i) => o.S("name", "noeud" + i)).ToArray();
            Up = Enumerable.Repeat(-1, n).ToArray();
            Kids = new int[n][];
            for (int i = 0; i < n; i++)
            {
                Kids[i] = (nodes[i].L("children") ?? new List<object>()).Select(v => Obj.Int(v, -1)).Where(c => c >= 0 && c < n && c != i).ToArray();
                foreach (int c in Kids[i]) if (Up[c] < 0) Up[c] = i; else throw new FormatException("Un os a deux parents.");
            }
            Rest = new Pos[n];
            RestG = new Pos[n];
            Scale = new Vector3[n];
            for (int i = 0; i < n; i++)
            {
                var (p, q, s) = Glb.Local(nodes[i]);
                // Glb rend le repère d'Unity : on revient dans celui du fichier.
                Rest[i] = new Pos(Rep.V(p), Rep.Q(q), (Mathf.Abs(s.x) + Mathf.Abs(s.y) + Mathf.Abs(s.z)) / 3);
                Scale[i] = s;
            }
            var done = new bool[n];
            for (int i = 0; i < n; i++) Global(i, done, 0);
            foreach (var s in File_.List("skins"))
            {
                var joints = (s.L("joints") ?? new List<object>()).Select(v => Obj.Int(v, -1)).ToArray();
                if (joints.Any(j => j < 0 || j >= n)) throw new FormatException("Peau invalide.");
                var bind = Enumerable.Repeat(Matrix4x4.identity, joints.Length).ToArray();
                if (s.ContainsKey("inverseBindMatrices"))
                {
                    var (d, w) = File_.Floats(s.I("inverseBindMatrices"));
                    if (w != 16 || d.Length < joints.Length * 16) throw new FormatException("Peau incomplète.");
                    for (int j = 0; j < joints.Length; j++) for (int k = 0; k < 16; k++) bind[j][k] = d[j * 16 + k];
                }
                _skins.Add((joints, bind));
            }
            Humans();
            var mats = File_.List("materials");
            var shapes = new List<(string, int, int)>();
            for (int i = 0; i < n; i++)
            {
                if (!nodes[i].ContainsKey("mesh")) continue;
                int id = nodes[i].I("mesh"), skin = nodes[i].I("skin", -1);
                var mesh = File_.Item("meshes", id);
                if (skin >= _skins.Count) skin = -1;
                int firstSurf = Surfs.Count;
                foreach (var p in (mesh.L("primitives") ?? new List<object>()).OfType<Obj>())
                    if (p.I("mode", 4) == 4) Surfs.Add(Surface(p, i, id, skin, mesh, mats));
                var names = mesh.O("extras")?.L("targetNames") ?? (mesh.L("primitives")?.FirstOrDefault() as Obj)?.O("extras")?.L("targetNames");
                for (int k = 0; names != null && k < names.Count; k++)
                {
                    var nm = names[k] + "";
                    shapes.Add((nm, id, k));
                    for (int si = firstSurf; si < Surfs.Count; si++) Surfs[si].MorphNames[k] = nm;
                }
            }
            if (Surfs.Count == 0) throw new FormatException("Ce modèle est vide.");
            if (!Prop && _skins.Count == 0 && Data.Kind == "") throw new FormatException("Ce modèle n'a pas de squelette.");
            if (Data.Expressions.Count == 0) Data.Guess(shapes);
            foreach (var expr in Data.Expressions)
                foreach (var b in expr.Value.Binds)
                    foreach (var s in Surfs)
                        if ((b.Node >= 0 && b.Node == s.Node || b.Mesh >= 0 && b.Mesh == s.MeshId) && b.Index >= 0 && (!s.MorphNames.TryGetValue(b.Index, out var cur) || cur == ""))
                            s.MorphNames[b.Index] = expr.Key;
            var images = File_.List("images");
            _texImage = File_.List("textures").Select(t => t.I("source", -1)).ToArray();
            _images = new Image2D[images.Count];
            foreach (int k in Data.Materials.Values.SelectMany(t => t.Textures.Values).Where(t => t >= 0 && t < _texImage.Length).Select(t => _texImage[t]).Where(k => k >= 0 && k < images.Count).Distinct())
                _images[k] = Image2D.Read(File_.Image(k));
            if (Prop || !Required.All(Bones.ContainsKey)) return;
            var left = RestG[Bones["LeftUpperArm"]].p;
            // Le modèle regarde-t-il vers -Z (VRM 0.x) ? Sa main gauche est alors du côté -X.
            if (left.x < RestG[Bones["RightUpperArm"]].p.x) To = new Pos(Vector3.zero, Quaternion.Euler(0, 180, 0));
            Measure();
        }

        /// Encombrement, épaisseur de la cuisse, profondeur du dos et rayon de l'avant-bras : servent à l'assise et aux aides techniques.
        void Measure()
        {
            var hipL = To.At(RestG[Bones["LeftUpperLeg"]].p);
            var hipR = To.At(RestG[Bones["RightUpperLeg"]].p);
            var hipMid = (hipL + hipR) * 0.5f;
            var shL = To.At(RestG[Bones["LeftUpperArm"]].p);
            var shR = To.At(RestG[Bones["RightUpperArm"]].p);
            var shMid = (shL + shR) * 0.5f;
            float shHalf = Mathf.Max(Mathf.Abs(shL.x - shR.x) * 0.5f, 0.1f);
            float torsoH = Mathf.Max(shMid.y - hipMid.y, 0.15f);
            var axis = Bones.TryGetValue("LeftLowerLeg", out int knee) ? To.At(RestG[knee].p) - hipL : Vector3.down * 0.4f;
            var axisR = Bones.TryGetValue("RightLowerLeg", out int kneeR) ? To.At(RestG[kneeR].p) - hipR : Vector3.down * 0.4f;
            int lElb = -1, lHand = -1, rElb = -1, rHand = -1;
            bool hasLArm = Bones.TryGetValue("LeftLowerArm", out lElb) && Bones.TryGetValue("LeftHand", out lHand);
            bool hasRArm = Bones.TryGetValue("RightLowerArm", out rElb) && Bones.TryGetValue("RightHand", out rHand);
            Vector3 lElbP = hasLArm ? To.At(RestG[lElb].p) : Vector3.zero, lFore = hasLArm ? To.At(RestG[lHand].p) - lElbP : Vector3.right * 0.25f;
            Vector3 rElbP = hasRArm ? To.At(RestG[rElb].p) : Vector3.zero, rFore = hasRArm ? To.At(RestG[rHand].p) - rElbP : Vector3.left * 0.25f;
            var trunk = new HashSet<int>();
            foreach (var b in new[] { "Hips", "Spine", "Chest", "UpperChest", "LeftShoulder", "RightShoulder", "LeftUpperLeg", "RightUpperLeg" })
                if (Bones.TryGetValue(b, out int id)) trunk.Add(id);
            int legL = Bones["LeftUpperLeg"], legR = Bones["RightUpperLeg"];
            var found = new List<float>();
            var lowBack = new List<float>();
            var highBack = new List<float>();
            var armRad = new List<float>();
            foreach (var s in Surfs)
            {
                var a = Points(s);
                foreach (var p in a.V) Box.Add(p);
                bool hair = s.Role == "hair";
                for (int i = 0; s.Skin >= 0 && i < a.V.Length; i += 2)
                {
                    float wLegL = 0, wLegR = 0, wTrunk = 0, wLArm = 0, wRArm = 0;
                    for (int q = i * 4; q < i * 4 + 4; q++)
                    {
                        int b = a.B[q];
                        float w = a.W[q];
                        if (w <= 0) continue;
                        if (b == legL) wLegL += w;
                        if (b == legR) wLegR += w;
                        if (trunk.Contains(b)) wTrunk += w;
                        if (hasLArm && b == lElb) wLArm += w;
                        if (hasRArm && b == rElb) wRArm += w;
                    }
                    var v = a.V[i];
                    if (wLegL > 0.45f)
                    {
                        var p = v - hipL;
                        float t = Vector3.Dot(p, axis) / Mathf.Max(axis.sqrMagnitude, 1e-5f), back = -(p - axis * t).z;
                        if (t > 0.22f && t < 0.62f && back > 0 && back < 0.25f) found.Add(back);
                    }
                    else if (wLegR > 0.45f)
                    {
                        var p = v - hipR;
                        float t = Vector3.Dot(p, axisR) / Mathf.Max(axisR.sqrMagnitude, 1e-5f), back = -(p - axisR * t).z;
                        if (t > 0.22f && t < 0.62f && back > 0 && back < 0.25f) found.Add(back);
                    }
                    if (!hair && wTrunk > 0.35f && Mathf.Abs(v.x - hipMid.x) <= shHalf + 0.08f)
                    {
                        float u = Mathf.Clamp01((v.y - hipMid.y) / torsoH);
                        float depth = Mathf.Lerp(hipMid.z, shMid.z, u) - v.z;
                        if (depth > 0.02f && depth < 0.30f)
                        {
                            if (v.y >= hipMid.y - 0.04f && v.y < hipMid.y + torsoH * 0.55f) lowBack.Add(depth);
                            if (v.y >= hipMid.y + torsoH * 0.45f && v.y <= shMid.y + 0.05f) highBack.Add(depth);
                        }
                    }
                    if (!hair && wLArm > 0.5f && lFore.sqrMagnitude > 1e-5f)
                    {
                        var p = v - lElbP;
                        float t = Vector3.Dot(p, lFore) / lFore.sqrMagnitude;
                        if (t > 0.2f && t < 0.8f) { float r = (p - lFore * t).magnitude; if (r > 0.01f && r < 0.14f) armRad.Add(r); }
                    }
                    if (!hair && wRArm > 0.5f && rFore.sqrMagnitude > 1e-5f)
                    {
                        var p = v - rElbP;
                        float t = Vector3.Dot(p, rFore) / rFore.sqrMagnitude;
                        if (t > 0.2f && t < 0.8f) { float r = (p - rFore * t).magnitude; if (r > 0.01f && r < 0.14f) armRad.Add(r); }
                    }
                }
            }
            float k = axis.magnitude / 0.4f;
            found.Sort();
            lowBack.Sort();
            highBack.Sort();
            armRad.Sort();
            Thigh = found.Count > 20 ? found[(int)(found.Count * 0.8f)] : 0.08f * k;
            BackLow = lowBack.Count > 15 ? lowBack[(int)(lowBack.Count * 0.9f)] : 0.11f * k;
            BackHigh = highBack.Count > 15 ? highBack[(int)(highBack.Count * 0.9f)] : 0.10f * k;
            ArmRadius = armRad.Count > 10 ? armRad[(int)(armRad.Count * 0.85f)] : 0.042f * k;
        }

        void Global(int i, bool[] done, int depth)
        {
            if (done[i]) return;
            if (depth > 500) throw new FormatException("Squelette en boucle.");
            if (Up[i] >= 0) { Global(Up[i], done, depth + 1); RestG[i] = RestG[Up[i]] * Rest[i]; }
            else RestG[i] = Rest[i];
            done[i] = true;
        }

        static readonly (string, string[])[] Aliases =
        {
            ("Hips", new[] { "hips", "pelvis", "jbipchips" }), ("Spine", new[] { "spine", "jbipcspine" }), ("Chest", new[] { "chest", "spine1", "upperchest", "jbipcchest" }), ("Neck", new[] { "neck", "jbipcneck" }), ("Head", new[] { "head", "jbipchead" }),
            ("LeftUpperArm", new[] { "leftupperarm", "leftarm", "upperarml", "jbiplupperarm" }), ("LeftLowerArm", new[] { "leftlowerarm", "leftforearm", "lowerarml", "forearml", "jbipllowerarm" }), ("LeftHand", new[] { "lefthand", "handl", "jbiplhand" }),
            ("RightUpperArm", new[] { "rightupperarm", "rightarm", "upperarmr", "jbiprupperarm" }), ("RightLowerArm", new[] { "rightlowerarm", "rightforearm", "lowerarmr", "forearmr", "jbiprlowerarm" }), ("RightHand", new[] { "righthand", "handr", "jbiprhand" }),
            ("LeftUpperLeg", new[] { "leftupperleg", "leftupleg", "upperlegl", "thighl", "jbiplupperleg" }), ("LeftLowerLeg", new[] { "leftlowerleg", "leftleg", "lowerlegl", "shinl", "calfl", "jbipllowerleg" }), ("LeftFoot", new[] { "leftfoot", "footl", "jbiplfoot" }),
            ("RightUpperLeg", new[] { "rightupperleg", "rightupleg", "upperlegr", "thighr", "jbiprupperleg" }), ("RightLowerLeg", new[] { "rightlowerleg", "rightleg", "lowerlegr", "shinr", "calfr", "jbiprlowerleg" }), ("RightFoot", new[] { "rightfoot", "footr", "jbiprfoot" }),
        };

        /// Os portant un rôle humanoïde : fiche VRM si elle existe, sinon noms courants (Mixamo, Blender, VRoid).
        void Humans()
        {
            if (Data.Kind != "") { Bones = Data.Human.Where(b => b.Value >= 0 && b.Value < Names.Length).ToDictionary(b => b.Key, b => b.Value); return; }
            Bones = new Dictionary<string, int>();
            for (int i = 0; i < Names.Length; i++)
            {
                var raw = new string(Names[i].ToLowerInvariant().Replace("mixamorig", "").Where(c => !"_.:- ".Contains(c)).ToArray());
                foreach (var (b, words) in Aliases) if (!Bones.ContainsKey(b) && words.Contains(raw)) Bones[b] = i;
            }
        }

        Nappe Surface(Obj p, int node, int meshId, int skin, Obj mesh, List<Obj> mats)
        {
            var at = p.O("attributes") ?? throw new FormatException("Maillage incomplet.");
            float[] Get(string k, int w)
            {
                if (!at.ContainsKey(k)) return null;
                var (d, width) = File_.Floats(at.I(k));
                return width == w ? d : null;
            }
            var pos = Get("POSITION", 3) ?? throw new FormatException("Maillage sans sommets.");
            float[] nor = Get("NORMAL", 3), uv = Get("TEXCOORD_0", 2), jo = Get("JOINTS_0", 4), we = Get("WEIGHTS_0", 4);
            int count = pos.Length / 3;
            var tri = p.ContainsKey("indices") ? File_.Ints(p.I("indices")) : Enumerable.Range(0, count).ToArray();
            Array.Resize(ref tri, tri.Length / 3 * 3);
            // Seuls les sommets utilisés sont gardés : plusieurs matériaux partagent souvent le même tableau.
            var slot = Enumerable.Repeat(-1, count).ToArray();
            var used = new List<int>();
            for (int i = 0; i < tri.Length; i++)
            {
                if ((uint)tri[i] >= count) throw new FormatException("Triangle hors limites.");
                if (slot[tri[i]] < 0) { slot[tri[i]] = used.Count; used.Add(tri[i]); }
                tri[i] = slot[tri[i]];
            }
            int n = used.Count, mat = p.I("material", -1);
            var s = new Nappe { Id = Surfs.Count, Node = node, MeshId = meshId, Skin = skin, Mat = mat, Material = mat >= 0 && mat < mats.Count ? mats[mat].S("name") : "", MeshName = mesh.S("name"), I = tri, V = new Vector3[n], N = new Vector3[n], UV = new Vector2[n], B = new int[n * 4], W = new float[n * 4] };
            s.Role = Tailleur.Role(s.Material, s.MeshName);
            var joints = skin >= 0 && jo != null && we != null && jo.Length >= count * 4 && we.Length >= count * 4 ? _skins[skin].joints : null;
            if (joints == null) s.Skin = -1;
            for (int i = 0; i < n; i++)
            {
                int k = used[i];
                s.V[i] = new Vector3(pos[k * 3], pos[k * 3 + 1], pos[k * 3 + 2]);
                if (nor != null && nor.Length >= count * 3) s.N[i] = new Vector3(nor[k * 3], nor[k * 3 + 1], nor[k * 3 + 2]);
                if (uv != null && uv.Length >= count * 2) s.UV[i] = new Vector2(uv[k * 2], uv[k * 2 + 1]);
                float sum = 0;
                for (int q = 0; joints != null && q < 4; q++)
                {
                    int j = (int)jo[k * 4 + q];
                    if ((uint)j >= joints.Length) throw new FormatException("Os hors limites.");
                    s.B[i * 4 + q] = j;
                    sum += s.W[i * 4 + q] = Mathf.Max(0, we[k * 4 + q]);
                }
                if (sum > 0.0001f) for (int q = 0; q < 4; q++) s.W[i * 4 + q] /= sum;
                else s.W[i * 4] = 1;
            }
            if (nor == null) Normals(s);
            var targets = p.L("targets") ?? new List<object>();
            for (int k = 0; k < targets.Count; k++)
            {
                var o = targets[k] as Obj ?? new Obj();
                Vector3[] Delta(string key)
                {
                    if (!o.ContainsKey(key)) return null;
                    var (d, w) = File_.Floats(o.I(key));
                    if (w != 3 || d.Length < count * 3) return null;
                    var r = new Vector3[n];
                    bool any = false;
                    for (int i = 0; i < n; i++)
                    {
                        int q = used[i] * 3;
                        r[i] = new Vector3(d[q], d[q + 1], d[q + 2]);
                        any |= r[i].sqrMagnitude > 1e-12f;
                    }
                    return any ? r : null;
                }
                var dp = Delta("POSITION");
                if (dp != null) s.Morphs.Add((k, dp, Delta("NORMAL")));
            }
            return s;
        }

        static void Normals(Nappe s)
        {
            for (int i = 0; i < s.I.Length; i += 3)
            {
                var n = Vector3.Cross(s.V[s.I[i + 1]] - s.V[s.I[i]], s.V[s.I[i + 2]] - s.V[s.I[i]]);
                for (int k = 0; k < 3; k++) s.N[s.I[i + k]] += n;
            }
            for (int i = 0; i < s.N.Length; i++) s.N[i] = s.N[i].normalized;
        }

        (Vector3 lips, Vector3 left, Vector3 right)? _mouth;

        /// Milieu des lèvres et joues au repos, dans nos axes : trouvés sur le visage grâce aux formes de la bouche.
        public (Vector3 lips, Vector3 left, Vector3 right) Mouth()
        {
            if (_mouth != null) return _mouth.Value;
            var head = To.At(RestG[Bones["Head"]].p);
            float k = Mathf.Max(Box.max.y - head.y, 0.1f) / 0.25f; // taille de la tête
            var lips = head + new Vector3(0, 0.03f, 0.085f) * k;
            Vector3 left = lips + new Vector3(0.04f, 0.015f, -0.02f) * k, right = lips + new Vector3(-0.04f, 0.015f, -0.02f) * k;
            foreach (var name in new[] { "ou", "aa", "oh" })
            {
                if (!Data.Expressions.TryGetValue(name, out var e)) continue;
                float sum = 0, high = 0;
                Points face = null;
                foreach (var b in e.Binds)
                    foreach (var s in Surfs)
                    {
                        if (!(b.Node >= 0 && b.Node == s.Node || b.Mesh >= 0 && b.Mesh == s.MeshId) || s.Local(b.Index) is var m && m < 0) continue;
                        var dp = s.Morphs[m].dp;
                        float most = dp.Max(v => v.magnitude);
                        if (most < 1e-5f) continue;
                        var p = Points(s);
                        for (int i = 0; i < dp.Length; i++)
                        {
                            float w = dp[i].magnitude / most;
                            if (w < 0.35f || Mathf.Abs(p.V[i].x - head.x) > 0.05f * k) continue;
                            sum += w;
                            high += w * p.V[i].y;
                            face = p;
                        }
                    }
                if (sum <= 0) continue;
                high /= sum;
                // Point de la peau le plus en avant autour d'un endroit du visage.
                Vector3 Skin(float x, float y, Vector3 by)
                {
                    var best = by;
                    float z = float.NegativeInfinity;
                    foreach (var v in face.V)
                        if (Mathf.Abs(v.x - x) < 0.011f * k && Mathf.Abs(v.y - y) < 0.011f * k && v.z > z) (best, z) = (new Vector3(x, y, v.z), v.z);
                    return best;
                }
                lips = Skin(head.x, high, new Vector3(head.x, high, lips.z));
                left = Skin(head.x + 0.04f * k, high + 0.014f * k, lips + new Vector3(0.04f, 0.014f, -0.02f) * k);
                right = Skin(head.x - 0.04f * k, high + 0.014f * k, lips + new Vector3(-0.04f, 0.014f, -0.02f) * k);
                break;
            }
            _mouth = (lips, left, right);
            return _mouth.Value;
        }

        /// Sommets au repos dans nos axes, indices d'os du squelette.
        public Points Points(Nappe s)
        {
            lock (_points)
            {
                if (_points.TryGetValue(s, out var got)) return got.Copy();
                int n = s.V.Length;
                var o = new Points { V = new Vector3[n], N = new Vector3[n], UV = s.UV, I = s.I, W = s.W, B = new int[n * 4], Alpha = Alpha(s) };
                var rest = To.M;
                if (s.Skin < 0)
                {
                    var m = rest * RestG[s.Node].M;
                    for (int i = 0; i < n; i++)
                    {
                        o.V[i] = m.MultiplyPoint3x4(s.V[i]);
                        o.N[i] = m.MultiplyVector(s.N[i]).normalized;
                        for (int q = 0; q < 4; q++) o.B[i * 4 + q] = s.Node;
                    }
                }
                else
                {
                    var (joints, bind) = _skins[s.Skin];
                    var ms = joints.Select((j, k) => rest * RestG[j].M * bind[k]).ToArray();
                    for (int i = 0; i < n; i++)
                    {
                        Vector3 p = Vector3.zero, r = Vector3.zero;
                        for (int q = 0; q < 4; q++)
                        {
                            int j = s.B[i * 4 + q];
                            float w = s.W[i * 4 + q];
                            o.B[i * 4 + q] = joints[j];
                            if (w <= 0) continue;
                            p += ms[j].MultiplyPoint3x4(s.V[i]) * w;
                            r += ms[j].MultiplyVector(s.N[i]) * w;
                        }
                        o.V[i] = p;
                        o.N[i] = r.normalized;
                    }
                }
                _points[s] = o;
                return o.Copy();
            }
        }

        /// Découpe de la texture : le tailleur sait ainsi qu'une dentelle ne cache pas la peau.
        Image2D Alpha(Nappe s)
        {
            if (!Data.Materials.TryGetValue(s.Mat, out var t) || t.Mode == "OPAQUE") return null;
            var img = Picture(t.Textures.TryGetValue("_BaseTex", out int k) ? k : -1);
            return img != null && img.Alpha ? img : null;
        }

        public Image2D Picture(int tex) => tex >= 0 && tex < _texImage.Length && _texImage[tex] >= 0 && _texImage[tex] < _images.Length ? _images[_texImage[tex]] : null;

        // --- Carte graphique (fil principal) -----------------------------------------------------

        (int, bool, bool) Slot(int i, bool linear, bool clamp) => (i >= 0 && i < _texImage.Length ? _texImage[i] : -1, linear, clamp);

        public Texture2D Texture(int i, bool linear, bool clamp = false)
        {
            var k = Slot(i, linear, clamp);
            if (_tex.TryGetValue(k, out var t)) return t;
            return _tex[k] = Picture(i)?.Upload(linear, clamp);
        }

        public Material Material(int i)
        {
            if (_mats.TryGetValue(i, out var m) && m != null) return m;
            return _mats[i] = Matiere.Make(Data.Materials.TryGetValue(i, out var t) ? t : new Vrm.Toon { Plain = true }, this);
        }

        public Mesh Mesh(Nappe s)
        {
            if (s.Mesh != null) return s.Mesh;
            var used = s.Skin < 0 ? new[] { 0 } : s.B.Distinct().OrderBy(b => b).ToArray();
            var slot = used.Select((b, k) => (b, k)).ToDictionary(e => e.b, e => e.k);
            s.MeshBones = s.Skin < 0 ? new[] { s.Node } : used.Select(b => _skins[s.Skin].joints[b]).ToArray();
            var m = Construire(s.MeshName, s.V, s.N, s.UV, null, s.I, s.B.Select(b => slot[b]).ToArray(), s.W);
            m.bindposes = s.Skin < 0 ? new[] { Matrix4x4.identity } : used.Select(b => Calc.Mirror(_skins[s.Skin].bind[b])).ToArray();
            foreach (var f in s.Morphs) m.AddBlendShapeFrame("f" + f.index, 100, Array.ConvertAll(f.dp, Rep.V), f.dn == null ? null : Array.ConvertAll(f.dn, Rep.V), null);
            m.UploadMeshData(Options.Get("ui") != "bras"); // cet essai mesure les cheveux
            return s.Mesh = m;
        }

        /// Maillage articulé, du repère du fichier vers celui d'Unity.
        public static Mesh Construire(string name, Vector3[] v, Vector3[] n, Vector2[] uv, Vector2[] uv2, int[] tri, int[] b, float[] w)
        {
            var m = new Mesh { name = name, indexFormat = v.Length > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16 };
            m.SetVertices(Array.ConvertAll(v, Rep.V));
            m.SetNormals(Array.ConvertAll(n, Rep.V));
            m.SetUVs(0, uv);
            if (uv2 != null) m.SetUVs(1, uv2);
            var t = (int[])tri.Clone();
            for (int i = 0; i < t.Length; i += 3) (t[i + 1], t[i + 2]) = (t[i + 2], t[i + 1]);
            m.SetTriangles(t, 0);
            var bw = new BoneWeight[v.Length];
            for (int i = 0; i < v.Length; i++)
                bw[i] = new BoneWeight { boneIndex0 = b[i * 4], boneIndex1 = b[i * 4 + 1], boneIndex2 = b[i * 4 + 2], boneIndex3 = b[i * 4 + 3], weight0 = w[i * 4], weight1 = w[i * 4 + 1], weight2 = w[i * 4 + 2], weight3 = w[i * 4 + 3] };
            m.boneWeights = bw;
            return m;
        }
    }
}
