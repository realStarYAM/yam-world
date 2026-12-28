using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using UnityEngine;
using static Yam.Calc;

namespace Yam
{
    /// Forme du dossier vue de côté : pour chaque hauteur, l'avancée de sa face avant et de sa face arrière. Les cheveux n'y entrent pas.
    public class Appui
    {
        public readonly float Half, Top;
        readonly Vector3[] _cut;

        public Appui(float half, params float[] cut)
        {
            Half = half;
            _cut = Enumerable.Range(0, cut.Length / 3).Select(i => new Vector3(cut[i * 3], cut[i * 3 + 1], cut[i * 3 + 2])).ToArray();
            Top = _cut[_cut.Length - 1].x;
        }

        public (float front, float back) At(float y)
        {
            int i = 1;
            while (i < _cut.Length - 1 && _cut[i].x < y) i++;
            var c = Vector3.Lerp(_cut[i - 1], _cut[i], Mathf.InverseLerp(_cut[i - 1].x, _cut[i].x, y));
            return (c.y, c.z);
        }
    }

    /// Assise dans le repère de l'avatar.
    public class Assise
    {
        public float Top = 0.38f, Front = 0.17f, Back = -0.4f, Floor;
        public bool Ride, Bar;
        public Vector3? Foot, Stick, Hold, Arm; // Foot : écart, hauteur, avancée ; Arm : main gauche sur un accoudoir haut
        public Appui Wall;
        public Vector2? Rest; // repose-pieds : hauteur, avancée
        public Vector3 Wheel;
        public float HoldR, Turn, Lean; // Lean : inclinaison du dossier, en degrés
    }

    /// Affiche un modèle humanoïde GLB, glTF ou VRM et lui transmet les poses de notre squelette.
    /// Le modèle reste sur l'appareil : il n'est jamais envoyé aux autres joueurs.
    public class Corps
    {
        const float Tallest = 1.62f, Small = 1.42f; // les petits personnages stylisés le restent un peu

        public class Porte { public Nappe Own; public Piece Part; public SkinnedMeshRenderer R; public Material Base; }
        class Main_ { public Vector3 At, Elbow, Fingers, Palm; }

        public readonly Modele M;
        public readonly Tenue Worn;
        public readonly GameObject Root;
        public readonly List<Porte> Own = new List<Porte>(), Parts = new List<Porte>();
        public readonly Visage Face = new Visage();
        public readonly int[] Up;
        public readonly int[][] Kids;
        public float Height, Unit = 1;
        public Assise Seat; // null si debout
        public Vector3? Meet; // main droite tendue vers une autre personne
        public string Gesture = "";
        public float GestureT;
        public bool Pushing, Dancing, Hush; // Hush : cheveux et tissus figés
        public Vector3? GazeAt; // point regardé, dans nos axes et le repère du monde

        readonly Transform[] _t;
        readonly Pos[] _rest, _restG, _g;
        readonly Quaternion[] _l;
        readonly Vector3[] _p;
        readonly int[] _order;
        readonly Dictionary<string, int> _bones;
        readonly int[] _of = new int[Poses.Count];
        readonly Quaternion?[] _align = new Quaternion?[Poses.Count];
        readonly Quaternion[] _src = new Quaternion[Poses.Count];
        readonly List<UnityEngine.Object> _mine = new List<UnityEngine.Object>();
        readonly List<GameObject> _hung = new List<GameObject>();
        readonly Quaternion _frame, _inv;
        readonly bool _legs, _arms;
        readonly float[] _arm = new float[2];
        readonly Main_[] _hold = new Main_[2];
        Ressorts _springs;
        Pos _place;
        bool _solid, _folded;
        float _thigh, _size, _footRest, _sitK, _ground, _pushT, _gazeWait = 1;
        Assise _last;
        Vector2 _gaze, _gazeGoal;

        public Pos To => M.To;
        public Quaternion Turn => M.To.q;
        public Dictionary<string, int> Bones => _bones;
        public Pos RestG(int i) => _restG[i];
        public Pos RestLocal(int i) => _rest[i];
        public Vector3 LocalPlace(int i) => _p[i];

        /// Déplace l'attache d'un os, dans le repère de son parent.
        public void SetPlace(int i, Vector3 p)
        {
            if (_p[i] == p) return;
            _p[i] = p;
            _t[i].localPosition = Rep.V(p);
        }

        public bool HairBehind => _springs?.Behind ?? false;
        public int SpringCount => _springs?.Count ?? 0;
        public int Index(string b) => _bones.TryGetValue(b, out int i) ? i : -1;
        public Transform Bone(string b) => _bones.TryGetValue(b, out int i) ? _t[i] : null;

        /// `outfit` : tenue ajustée par le tailleur. `hidden` : rôles d'origine qu'elle remplace.
        public Corps(Modele m, Transform parent, Tenue outfit, ICollection<string> hidden)
        {
            M = m;
            Worn = outfit;
            M.Hold();
            Worn?.Hold();
            _from = outfit == null ? new Modele[0] : outfit.Parts.Select(p => p.From).Where(f => f != null).Distinct().ToArray();
            foreach (var f in _from) f.Hold();
            _bones = m.Bones;
            _frame = m.To.q;
            _inv = Quaternion.Inverse(_frame);
            int n = m.Names.Length, more = outfit?.Grafts.Count ?? 0, all = n + more;
            Up = new int[all];
            _rest = new Pos[all];
            _restG = new Pos[all];
            Array.Copy(m.Up, Up, n);
            Array.Copy(m.Rest, _rest, n);
            Array.Copy(m.RestG, _restG, n);
            for (int i = 0; i < more; i++)
            {
                var g = outfit.Grafts[i];
                Up[n + i] = Find(g.Up);
                _restG[n + i] = g.Rest;
                _rest[n + i] = _restG[Up[n + i]].Inverse * g.Rest;
            }
            Kids = Enumerable.Range(0, all).Select(i => new int[0]).ToArray();
            foreach (var g in Enumerable.Range(0, all).Where(i => Up[i] >= 0).GroupBy(i => Up[i])) Kids[g.Key] = g.ToArray();
            var order = new List<int>(Enumerable.Range(0, all).Where(i => Up[i] < 0));
            for (int i = 0; i < order.Count; i++) order.AddRange(Kids[order[i]]);
            _order = order.ToArray();
            _g = new Pos[all];
            _l = _rest.Select(r => r.q).ToArray();
            _p = _rest.Select(r => r.p).ToArray();
            for (int i = 0; i < Poses.Count; i++) _of[i] = _bones.TryGetValue(Poses.Names[i], out int b) ? b : -1;
            _legs = Enumerable.Range(Poses.LLeg, 6).All(i => _of[i] >= 0);
            _arms = Enumerable.Range(Poses.LArm, 6).All(i => _of[i] >= 0);

            Root = new GameObject("Avatar");
            Root.transform.SetParent(parent, false);
            _t = new Transform[all];
            foreach (int i in _order)
            {
                _t[i] = new GameObject(i < n ? m.Names[i] : outfit.Grafts[i - n].Name).transform;
                _t[i].SetParent(Up[i] < 0 ? Root.transform : _t[Up[i]], false);
                _t[i].localPosition = Rep.V(_rest[i].p);
                _t[i].localRotation = Rep.Q(_rest[i].q);
                _t[i].localScale = i < n ? m.Scale[i] : Vector3.one * _rest[i].s;
            }
            foreach (var s in m.Surfs)
            {
                if (Hidden(s, outfit, hidden)) continue;
                var mesh = m.Mesh(s);
                Own.Add(new Porte { Own = s, Base = m.Material(s.Mat), R = Skin(s.Material == "" ? s.MeshName : s.Material, mesh, s.MeshBones.Select(b => _t[b]).ToArray()) });
            }
            if (outfit != null)
                foreach (var p in outfit.Parts)
                    Parts.Add(new Porte { Part = p, Base = p.From.Material(p.Mat), R = Skin(p.Slot + " " + p.Id, p.Mesh(outfit, m), p.Refs.Select(r => _t[Find(r)]).ToArray()) });
            foreach (var p in Own.Concat(Parts)) p.R.sharedMaterial = p.Base;
            Fit();
            Measure();
            Fingers();
            Supple(hidden);
            FaceUp();
        }

        static bool Hidden(Nappe s, Tenue outfit, ICollection<string> hidden) => outfit != null && (hidden.Contains(s.Role) || outfit.Hide.Contains(s.Id));

        /// Prépare images et maillages sans bloquer l'affichage : lecture en arrière-plan, puis envoi par petites tranches.
        public static async Task Prepare(Modele m, Tenue outfit, ICollection<string> hidden)
        {
            var clock = new Tranche();
            var own = m.Surfs.Where(s => !Hidden(s, outfit, hidden)).ToList();
            await m.Warm(own.Select(s => s.Mat), clock);
            foreach (var s in own) { m.Mesh(s); await clock.Next(); }
            if (outfit == null) return;
            foreach (var g in outfit.Parts.GroupBy(p => p.From)) await g.Key.Warm(g.Select(p => p.Mat), clock);
            foreach (var p in outfit.Parts) { p.Mesh(outfit, m); await clock.Next(); }
        }

        SkinnedMeshRenderer Skin(string name, Mesh mesh, Transform[] bones)
        {
            var o = new GameObject(name) { layer = Couche.Person };
            o.transform.SetParent(Root.transform, false);
            var r = o.AddComponent<SkinnedMeshRenderer>();
            r.sharedMesh = mesh;
            r.bones = bones;
            r.rootBone = _t[_bones["Hips"]];
            r.localBounds = new Bounds(Vector3.zero, Vector3.one * 3.2f);
            r.motionVectorGenerationMode = MotionVectorGenerationMode.Camera;
            r.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off;
            r.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Off;
            return r;
        }

        /// Numéro d'un os, d'origine ou greffé. -1 s'il n'existe pas.
        public int Find(int id) => id >= 0 ? id < M.Names.Length ? id : -1 : Worn != null && Worn.Index.TryGetValue(id, out int k) ? M.Names.Length + k : -1;

        /// Matériau propre à cet avatar, détruit avec lui.
        public Material Keep(Material m) { _mine.Add(m); return m; }

        /// À appeler quand les matériaux ont changé : les expressions en tiennent compte.
        public void FaceUp() => Face.Setup(M.Data, Own.Where(p => p.Own.Morphs.Count > 0 || M.Data.Expressions.Any(e => e.Value.Colors.Count > 0)).Select(p => (p.Own, p.R)).ToList());

        public void Unhang()
        {
            foreach (var g in _hung) UnityEngine.Object.Destroy(g);
            _hung.Clear();
        }

        /// Accroche un objet à un os. `at` : place dans le repère de cet os.
        public void Attach(int bone, Mesh mesh, Material[] mats, Pos? at = null, bool mine = true)
        {
            var o = new GameObject("Accessoire") { layer = Couche.Person };
            o.transform.SetParent(_t[bone], false);
            if (at is Pos p)
            {
                o.transform.localPosition = Rep.V(p.p);
                o.transform.localRotation = Rep.Q(p.q);
                o.transform.localScale = Vector3.one * p.s;
            }
            o.AddComponent<MeshFilter>().sharedMesh = mesh;
            o.AddComponent<MeshRenderer>().sharedMaterials = mats;
            if (mine) _mine.Add(mesh);
            _hung.Add(o);
        }

        /// Dessiné par au moins une caméra, ombre comprise.
        public bool Seen { get { foreach (var p in Own) if (p.R.isVisible) return true; foreach (var p in Parts) if (p.R.isVisible) return true; return false; } }

        readonly Modele[] _from; // modèles dont viennent les vêtements
        bool _freed;

        public void Free()
        {
            if (_freed) return;
            _freed = true;
            M.Release();
            Worn?.Release();
            foreach (var f in _from) f.Release();
            foreach (var o in _mine) if (o != null) UnityEngine.Object.Destroy(o);
            _mine.Clear();
            if (Root != null) UnityEngine.Object.Destroy(Root);
        }

        // --- Mise en place -----------------------------------------------------------------------

        void Fit()
        {
            var box = M.Box;
            if (Worn != null) foreach (var p in Worn.Parts) foreach (var v in p.V) box.Add(To.At(v));
            // La taille vient du squelette : une coiffure, un chapeau ou des ailes ne rapetissent pas le corps.
            float Y(string b) => To.At(_restG[_bones[b]].p).y - box.min.y;
            float h = Mathf.Max(box.Size.y, 0.01f), tall = Mathf.Clamp(_bones.ContainsKey("LeftEye") && _bones.ContainsKey("RightEye") ? Y("LeftEye") / 0.93f : Y("Head") / 0.865f, h * 0.5f, h);
            Unit = Mathf.Clamp(M.Data.Kind != "" ? tall : Tallest, Small, Tallest) / tall;
            Height = h * Unit;
            // Les semelles portées touchent le sol, quelle que soit leur épaisseur.
            float ground = Worn == null || float.IsInfinity(Worn.Sole) ? box.min.y : Worn.Sole;
            _place = new Pos(new Vector3(0, -ground * Unit, 0), Quaternion.identity, Unit) * To;
            Root.transform.localPosition = Rep.V(_place.p);
            Root.transform.localRotation = Rep.Q(_place.q);
            Root.transform.localScale = Vector3.one * _place.s;
            _thigh = Mathf.Clamp(M.Thigh * Unit, 0.045f, 0.13f);
        }

        public Vector3 RestSpot(int i, Vector3 local = default) => _place.At(_restG[i].At(local));

        void Measure()
        {
            float hip = RestSpot(_bones["Hips"]).y;
            _footRest = _legs ? Mathf.Min(RestSpot(_of[Poses.LLeg + 2]).y, RestSpot(_of[Poses.RLeg + 2]).y) : 0;
            _size = (hip - _footRest) / 0.42f;
            // Un modèle au repos en A plutôt qu'en T garderait les bras trop bas dans tous les gestes.
            foreach (var (a, dir) in new[] { (Poses.LArm, Vector3.right), (Poses.RArm, Vector3.left), (Poses.LLeg, Vector3.down), (Poses.RLeg, Vector3.down) })
                for (int i = a; i < a + 2; i++)
                {
                    if (_of[i] < 0 || _of[i + 1] < 0) continue;
                    var now = (RestSpot(_of[i + 1]) - RestSpot(_of[i])).normalized;
                    if (Vector3.Angle(now, dir) > 8) _align[i] = Quaternion.FromToRotation(now, dir);
                    if (i == a + 1 && dir.y == 0) _align[i + 1] = _align[i];
                }
        }

        /// Doigts légèrement repliés plutôt que tendus, dans le repère de chaque main.
        void Fingers()
        {
            foreach (var side in new[] { "Left", "Right" })
                foreach (var finger in new[] { "Index", "Middle", "Ring", "Little" })
                {
                    var before = Quaternion.identity;
                    float angle = 0;
                    foreach (var (part, bend) in new[] { ("Proximal", 9f), ("Intermediate", 13f), ("Distal", 9f) })
                    {
                        if (!_bones.TryGetValue(side + finger + part, out int i) || Up[i] < 0) continue;
                        angle += bend + (finger == "Little" ? 3 : 0);
                        var now = _inv * Rot(0, 0, side == "Left" ? -angle : angle) * _frame;
                        _l[i] = Quaternion.Inverse(before * _restG[Up[i]].q) * now * _restG[i].q;
                        before = now;
                    }
                }
        }

        void Supple(ICollection<string> hidden)
        {
            List<Vrm.Chaine> chains = M.Data.Springs;
            var walls = M.Data.Colliders;
            if (Worn != null)
            {
                // Chaîne souple d'un élément masqué : inutile de la calculer.
                bool Gone(Vrm.Chaine s)
                {
                    int b = s.Joints.Count > 0 ? Find(s.Joints[0].Node) : -1;
                    var name = b >= 0 ? M.Names[b].ToLowerInvariant() : "";
                    return hidden.Contains("hair") && name.Contains("hair") || hidden.Contains("top") && hidden.Contains("bottom") && new[] { "skirt", "sleeve", "hood", "bust" }.Any(name.Contains);
                }
                int first = walls.Count;
                walls = walls.Concat(Worn.Colliders).ToList();
                chains = chains.Where(s => !Gone(s)).Concat(Worn.Springs.Select(s => new Vrm.Chaine { Tree = s.Tree, Joints = s.Joints, Center = s.Center, Colliders = s.Colliders.Select(c => c + first).ToList() })).ToList();
            }
            _springs = new Ressorts(this, chains, walls);
            if (_springs.Count == 0) _springs = null;
        }

        /// À appeler après un déplacement instantané.
        public void Settle() => _springs?.Reset();

        /// Garde les gestes en cours quand la tenue change.
        public void Follow(Corps old)
        {
            _sitK = old._sitK;
            _last = old._last;
            _ground = old._ground;
            Array.Copy(old._arm, _arm, 2);
            Array.Copy(old._hold, _hold, 2);
            (Seat, Gesture, GestureT, Dancing, Pushing, GazeAt) = (old.Seat, old.Gesture, old.GestureT, old.Dancing, old.Pushing, old.GazeAt);
            (Face.Mood, Face.Closed, Face.Talk) = (old.Face.Mood, old.Face.Closed, old.Face.Talk);
        }

        // --- Pose de chaque image ------------------------------------------------------------------

        /// Place d'un os dans le repère du corps. Avant `Solid`, elle se recalcule en remontant le squelette.
        Pos Global(int i)
        {
            if (_solid) return _g[i];
            var o = new Pos(_p[i], _l[i], _rest[i].s);
            for (int k = Up[i]; k >= 0; k = Up[k]) o = new Pos(_p[k], _l[k], _rest[k].s) * o;
            return o;
        }

        public Pos Spot(int i) => i < 0 ? _place : _place * Global(i);
        Vector3 At(int bone) => _place.At(Global(bone).p);
        Vector3 At(string b) => At(_bones[b]);
        Quaternion UpTurn(int i) => Up[i] >= 0 ? Global(Up[i]).q : Quaternion.identity;

        /// Utilisé par les ressorts : la rotation s'applique tout de suite aux os suivants.
        public void SetLocal(int i, Quaternion q)
        {
            _l[i] = q;
            _g[i] = Up[i] >= 0 ? _g[Up[i]] * new Pos(_p[i], q, _rest[i].s) : new Pos(_p[i], q, _rest[i].s);
        }

        /// Transfère la rotation globale de chaque os par rapport au repos, ce qui marche quel que soit l'axe des os du modèle.
        /// Les mains et les pieds sont ensuite placés d'après les vraies longueurs du modèle.
        public void Step(Pose pose, float delta, in Pos world)
        {
            _solid = false;
            for (int i = 0; i < Poses.Count; i++)
            {
                _src[i] = Poses.Up[i] < 0 ? pose.Q[i] : _src[Poses.Up[i]] * pose.Q[i];
                // Le dos suit le dossier du fauteuil ; la nuque compense pour garder le regard droit.
                if (_last != null && _last.Lean != 0 && _sitK > 0 && i <= Poses.Neck) _src[i] *= Rot(_last.Lean * _sitK * (i == Poses.Hips ? -0.65f : i == Poses.Spine ? -0.35f : i == Poses.Neck ? 0.75f : 0));
                if (_of[i] < 0) continue;
                var turn = _src[i];
                if (i == Poses.LArm || i == Poses.RArm)
                {
                    float s = i == Poses.LArm ? 1 : -1;
                    var dir = turn * new Vector3(s, 0, 0);
                    Shoulder(s, dir);
                    // Les bras d'un corps humain, plus longs, tombent un peu plus près du corps, sans s'y coller.
                    turn = Rot(0, 0, -s * 5.5f * Calc.Step(0.75f, 0.93f, -dir.y) * (1 - _sitK)) * turn;
                }
                if (_align[i] is Quaternion a) turn *= a;
                TurnBone(_of[i], turn);
            }
            _sitK = Mathf.MoveTowards(_sitK, Seat == null ? 0 : 1, delta * 5);
            if (Seat != null) _last = Seat;
            PlaceHips(pose.Hip, pose.Free, delta);
            if (_sitK > 0 && _legs) PlaceLegs();
            Fold();
            if (_arms) PlaceHands(delta);
            Look(delta, world);
            foreach (int i in _order) _g[i] = Up[i] >= 0 ? _g[Up[i]] * new Pos(_p[i], _l[i], _rest[i].s) : new Pos(_p[i], _l[i], _rest[i].s);
            _solid = true;
            _springs?.Lean(Seat != null && _sitK >= 1 ? Seat.Wall : null, Seat?.Top ?? 0);
            if (!Hush) _springs?.Step(delta, world, false);
            for (int i = 0; i < _t.Length; i++) _t[i].localRotation = Rep.Q(_l[i]);
            _t[_bones["Hips"]].localPosition = Rep.V(_p[_bones["Hips"]]);
            Face.Step(delta, _gaze);
        }

        /// Oriente un os : `turn` est sa rotation par rapport au repos, dans nos axes.
        void TurnBone(int i, Quaternion turn, float weight = 1)
        {
            var q = Quaternion.Inverse(UpTurn(i)) * (_inv * turn * _frame) * _restG[i].q;
            _l[i] = weight >= 1 ? q : Quaternion.Slerp(_l[i], q, weight);
        }

        /// Au-dessus de l'horizontale, l'épaule accompagne le bras. Sans cela, le vêtement se pince.
        void Shoulder(float s, Vector3 dir)
        {
            if (!_bones.TryGetValue(s > 0 ? "LeftShoulder" : "RightShoulder", out int i) || Up[i] < 0) return;
            float up = Mathf.Asin(Mathf.Clamp(dir.y, -1, 1));
            var r = _inv * Quaternion.AngleAxis(s * Mathf.Clamp(up * 0.35f + 0.05f, -0.06f, 0.4f) * Mathf.Rad2Deg, Vector3.forward) * _frame;
            _l[i] = Quaternion.Inverse(_restG[Up[i]].q) * r * _restG[i].q;
        }

        /// Debout, le pied d'appui reste au sol. Assis, les cuisses reposent sur l'assise.
        void PlaceHips(Vector3 hip, float free, float delta)
        {
            int i = _bones["Hips"];
            var moved = hip * Mathf.Min(_size, 1.6f);
            _p[i] = _rest[i].p;
            if (_legs)
            {
                float low = float.PositiveInfinity;
                foreach (int leg in new[] { Poses.LLeg, Poses.RLeg })
                {
                    low = Mathf.Min(low, At(_of[leg + 2]).y - _footRest);
                    if (_bones.TryGetValue(leg == Poses.LLeg ? "LeftToes" : "RightToes", out int toe)) low = Mathf.Min(low, At(toe).y - RestSpot(toe).y);
                }
                // Danse au sol : une main, un genou ou la tête peut porter le corps.
                if (free > 0) low = Mathf.Lerp(low, Mathf.Min(low, Touch()), free);
                _ground = Mathf.Lerp(_ground, -low, 1 - Mathf.Exp(-delta * 30));
            }
            moved.y += _ground;
            if (_sitK > 0)
            {
                var at = (At("LeftUpperLeg") + At("RightUpperLeg")) * 0.5f;
                // Assez en avant pour que les genoux dépassent le bord, sans traverser le dossier.
                float thigh = _of[Poses.LLeg + 1] >= 0 ? Limb(Poses.LLeg) : 0.35f;
                // Un manteau épais éloigne un peu le dos du dossier.
                float back = _last.Back + 0.13f + (Worn == null ? 0 : Mathf.Clamp((RestSpot(_of[Poses.LLeg]).z + RestSpot(_of[Poses.RLeg]).z) * 0.5f - Worn.Back - 0.12f, 0, 0.07f));
                float z = Mathf.Clamp(_last.Front + 0.05f - thigh, back, Mathf.Max(_last.Front - 0.06f, back));
                moved = Vector3.Lerp(moved, new Vector3(-at.x, _last.Top + _thigh - at.y, z - at.z), Calc.Step(0, 1, _sitK));
            }
            var pb = Up[i] >= 0 ? Quaternion.Inverse(_restG[Up[i]].q) : Quaternion.identity;
            _p[i] = _rest[i].p + pb * (_inv * moved) / (Unit * (Up[i] >= 0 ? _restG[Up[i]].s : 1));
        }

        /// Hauteur du corps au-dessus du sol, tous appuis compris.
        public float Lowest() => Mathf.Min(Touch(), Mathf.Min(At(_of[Poses.LLeg + 2]).y, At(_of[Poses.RLeg + 2]).y) - _footRest);

        /// Hauteur du point le plus bas du corps, pieds non compris.
        float Touch()
        {
            float low = At("Hips").y - 0.12f * Mathf.Min(_size, 1.6f) * 0.6f;
            foreach (var (b, thick) in new[] { (Poses.LArm + 1, 0.04f), (Poses.RArm + 1, 0.04f), (Poses.LArm + 2, 0.03f), (Poses.RArm + 2, 0.03f), (Poses.LLeg + 1, 0.06f), (Poses.RLeg + 1, 0.06f) })
                if (_of[b] >= 0) low = Mathf.Min(low, At(_of[b]).y - thick);
            if (!_bones.TryGetValue("Head", out int head)) return low;
            // Sommet du crâne, porté par la tête.
            var rest = RestSpot(head);
            var g = Global(head);
            var up = _frame * g.q * Quaternion.Inverse(_restG[head].q) * _inv * Vector3.up;
            return Mathf.Min(low, _place.At(g.p).y + up.y * Mathf.Max(0, Height - rest.y));
        }

        /// Assis, une jupe passe à sa version pliée sur les cuisses.
        void Fold()
        {
            bool on = _sitK > 0.2f;
            if (on == _folded) return;
            _folded = on;
            foreach (var p in Parts.Where(p => p.Part.Sit != null))
            {
                var part = on ? p.Part.Sit : p.Part;
                p.R.sharedMesh = part.Mesh(Worn, M);
                p.R.bones = part.Refs.Select(r => _t[Find(r)]).ToArray();
            }
        }

        /// Longueur du segment qui part de l'os `i` de notre squelette.
        float Limb(int i) => Vector3.Distance(RestSpot(_of[i]), RestSpot(_of[i + 1]));

        void PlaceLegs()
        {
            float w = Calc.Step(0, 1, _sitK), thigh = Limb(Poses.LLeg), shin = Limb(Poses.LLeg + 1);
            for (int s = -1; s < 2; s += 2)
            {
                int leg = s > 0 ? Poses.LLeg : Poses.RLeg;
                var hip = At(_of[leg]);
                var foot = new Vector3(hip.x + s * 0.02f, 0, 0);
                if (_last.Foot is Vector3 f) foot = new Vector3(s * f.x, f.y + _footRest, f.z - 0.05f);
                else if (_last.Rest is Vector2 r) { foot.y = r.x + _footRest; foot.z = r.y - 0.05f; }
                else
                {
                    foot.y = _last.Floor + _footRest;
                    // Cuisse à peine relevée ; le tibia descend droit s'il le peut, sinon le pied avance.
                    float kneeY = hip.y;
                    for (int step = 0; step < 6; step++)
                    {
                        kneeY = hip.y + thigh * Mathf.Sin(4 * step * Mathf.Deg2Rad);
                        if (kneeY - foot.y >= shin * 0.86f) break;
                    }
                    float kneeZ = hip.z + Mathf.Sqrt(Mathf.Max(thigh * thigh - (kneeY - hip.y) * (kneeY - hip.y), 0)), drop = kneeY - foot.y;
                    if (drop >= shin)
                    {
                        drop = shin * 0.995f; // siège haut, jambes courtes : les pieds pendent
                        foot.y = kneeY - drop;
                    }
                    foot.z = kneeZ + Mathf.Sqrt(Mathf.Max(shin * shin - drop * drop, 0));
                }
                if (_last.Foot != null || _last.Rest != null)
                    // Longues jambes : le pied avance un peu sur le repose-pieds plutôt que de décoller la cuisse de l'assise.
                    for (int step = 0; step < 4; step++)
                    {
                        Vector2 d = new Vector2(foot.z - hip.z, foot.y - hip.y);
                        float far = Mathf.Min(d.magnitude, (thigh + shin) * 0.995f), knee = Mathf.Atan2(d.y, d.x) + Mathf.Acos(Mathf.Clamp((thigh * thigh + far * far - shin * shin) / (2 * thigh * far), -1, 1));
                        if (knee < 9 * Mathf.Deg2Rad) break;
                        foot.z += 0.01f;
                    }
                // Colonne ou guidon devant : les genoux s'écartent.
                Reach(leg, foot, hip + new Vector3(s * (_last.Ride ? 0.3f : _last.Bar && _last.Foot != null ? 0.26f : 0.05f), 0.6f, 0.6f), w);
                TurnBone(_of[leg + 2], Rot(0, s * 6), w);
            }
        }

        /// Place l'extrémité d'un membre à deux segments sur un point ; `pole` indique le côté du coude ou du genou.
        void Reach(int a, Vector3 goal, Vector3 pole, float weight)
        {
            var start = At(_of[a]);
            goal = Vector3.Lerp(At(_of[a + 2]), goal, weight);
            float l1 = Limb(a), l2 = Limb(a + 1);
            var line = goal - start;
            float d = Mathf.Clamp(line.magnitude, Mathf.Abs(l1 - l2) + 0.01f, (l1 + l2) * 0.998f);
            var dir = line.normalized;
            var bend = pole - start;
            bend = (bend - dir * Vector3.Dot(bend, dir)).normalized;
            var now = At(_of[a + 1]) - start;
            now -= dir * Vector3.Dot(now, dir);
            if (now.magnitude > 0.001f && Vector3.Dot(now.normalized, bend) > -0.98f) bend = Vector3.Slerp(now.normalized, bend, weight).normalized;
            float along = (l1 * l1 - l2 * l2 + d * d) / (2 * d);
            Aim(a, start + dir * along + bend * Mathf.Sqrt(Mathf.Max(l1 * l1 - along * along, 0)));
            Aim(a + 1, start + dir * d);
        }

        void Aim(int b, Vector3 goal)
        {
            int i = _of[b];
            var at = At(i);
            Vector3 now = (At(_of[b + 1]) - at).normalized, want = (goal - at).normalized;
            if (Vector3.Dot(now, want) < -0.9999f) return;
            _l[i] = Quaternion.Inverse(UpTurn(i)) * (_inv * Quaternion.FromToRotation(now, want) * _frame) * Global(i).q;
        }

        /// Mains posées à un endroit précis : cuisses, applaudissements, cœur, salut, roues du fauteuil.
        void PlaceHands(float delta)
        {
            if (Pushing) _pushT += delta;
            for (int s = -1; s < 2; s += 2)
            {
                int k = s > 0 ? 0 : 1, arm = s > 0 ? Poses.LArm : Poses.RArm;
                var goal = Hand(s);
                if (goal != null) _hold[k] = goal;
                _arm[k] = Mathf.MoveTowards(_arm[k], goal == null ? 0 : 1, delta * 4.5f);
                if (goal == null) Clear(arm, 1 - Calc.Step(0, 1, _arm[k]));
                if (_arm[k] <= 0 || _hold[k] == null) continue;
                goal = _hold[k];
                float w = Calc.Step(0, 1, _arm[k]);
                Reach(arm, goal.At, At(_of[arm]) + goal.Elbow, w);
                // Doigts vers `Fingers`, paume vers `Palm`.
                var f = goal.Fingers.normalized;
                var y = -(goal.Palm - f * Vector3.Dot(goal.Palm, f)).normalized;
                TurnBone(_of[arm + 2], Axes(f * s, y, Vector3.Cross(f * s, y)).rotation, w);
            }
        }

        /// Danse ou geste en position assise : la main passe au-dessus des cuisses, jamais au travers.
        void Clear(int arm, float weight)
        {
            if (_sitK <= 0 || !_legs || weight <= 0) return;
            Vector3 hand = At(_of[arm + 2]);
            foreach (int leg in new[] { Poses.LLeg, Poses.RLeg })
            {
                Vector3 hip = At(_of[leg]), knee = At(_of[leg + 1]);
                float along = Mathf.Clamp01((hand.z - hip.z) / Mathf.Max(knee.z - hip.z, 0.05f)), side = Mathf.Abs(hand.x - Mathf.Lerp(hip.x, knee.x, along));
                float near = (1 - Calc.Step(0.1f, 0.2f, side)) * (1 - Calc.Step(0.06f, 0.16f, hand.z - knee.z)) * Calc.Step(-0.16f, -0.06f, hand.z - hip.z);
                hand.y += Mathf.Max(0, Mathf.Lerp(hip.y, knee.y, along) + _thigh + 0.05f - hand.y) * near;
            }
            if (hand.y - At(_of[arm + 2]).y < 0.002f) return;
            var turn = Global(_of[arm + 2]).q;
            Reach(arm, hand, At(_of[arm + 1]) + (At(_of[arm + 1]) - (At(_of[arm]) + hand) * 0.5f) * 3, weight * Calc.Step(0, 1, _sitK));
            _l[_of[arm + 2]] = Quaternion.Inverse(UpTurn(_of[arm + 2])) * turn;
        }

        static Main_ To_(Vector3 at, Vector3 elbow, Vector3 fingers, Vector3 palm) => new Main_ { At = at, Elbow = elbow, Fingers = fingers, Palm = palm };
        static Vector3 V(float x, float y, float z) => new Vector3(x, y, z);

        Main_ Hand(int s)
        {
            const float tau = 2 * Mathf.PI;
            var chest = (At("LeftUpperArm") + At("RightUpperArm")) * 0.5f;
            float arm = Limb(Poses.LArm) + Limb(Poses.LArm + 1);
            var wide = V(s * 0.5f, -0.5f, -0.25f);
            switch (Gesture)
            {
                case "clap":
                    float open = Mathf.Abs(Mathf.Sin(GestureT / 3 * tau * 4));
                    return To_(chest + V(s * (0.03f + 0.11f * open), -0.12f, arm * 0.62f), wide, V(-s * 0.25f, 0.75f, 0.6f), V(-s, 0, 0));
                case "love":
                    return To_(chest + V(s * (s > 0 ? 0.055f : 0.075f), -0.13f - 0.02f * s, 0.17f + 0.02f * s), wide, V(-s, 0.45f, 0), V(0, 0, -1));
                case "laugh":
                    return s < 0 ? To_(At("Head") + V(-0.07f, -0.075f, 0.17f), wide, V(0.75f, 0.75f, 0), V(0, 0, -1)) : To_(chest + V(0.12f, -0.27f, 0.17f), wide, V(-1, 0.1f, 0.1f), V(0, 0, -1));
                case "wave" when s < 0:
                    float sway = Mathf.Sin(GestureT / 3 * tau * 5);
                    return To_(At("Head") + V(-0.27f - 0.05f * sway, 0.05f, 0.12f), V(-0.7f, -0.6f, 0), V(-0.35f * sway - 0.1f, 1, 0.05f), V(0, 0, 1));
            }
            if (Meet is Vector3 meet && s < 0)
            {
                var to = new Vector3(meet.x, 0, meet.z).normalized;
                var left = new Vector3(to.z, 0, -to.x);
                return To_(meet - to * 0.085f - left * 0.012f, V(-0.35f, -0.6f, -0.2f), to + V(0, 0.12f, 0), left);
            }
            if (Seat == null || Gesture == "jump") return null;
            if (Gesture == "" && Seat.Stick is Vector3 stick && s < 0) return To_(stick + V(0, 0.025f, -0.05f), Seat.Lean != 0 ? V(-0.9f, -0.6f, 0.1f) : V(-0.5f, -0.5f, -0.4f), V(0.05f, 0.05f, 1), V(0.2f, -1, 0));
            if (Gesture == "" && !Dancing && Seat.Arm is Vector3 rest && s > 0) return To_(rest, V(0.9f, -0.75f, -0.1f), V(-0.05f, 0, 1), V(0, -1, 0));
            if (Gesture == "" && Seat.Hold is Vector3 hold)
            {
                float t = Mathf.Clamp(Seat.Turn, -0.6f, 0.6f) * Mathf.Rad2Deg;
                // Guidon : une main sur chaque poignée ; elles suivent le braquage.
                if (Seat.Bar) return To_(hold + Quaternion.AngleAxis(t, Vector3.up) * V(s * Seat.HoldR, 0, 0) + V(0, 0.012f, -0.075f), V(s * 0.6f, -0.45f, -0.2f), V(-s * 0.15f, 0, 1), V(0, -1, 0.1f));
                // Mains à dix heures dix sur le volant ; elles accompagnent un peu le braquage.
                const float a = 24 * Mathf.Deg2Rad;
                var rim = Rot(24) * (Quaternion.AngleAxis(t, Vector3.forward) * V(Mathf.Cos(a) * s * Seat.HoldR, Mathf.Sin(a) * Seat.HoldR, 0));
                return To_(hold + rim + V(s * 0.015f, -0.01f, -0.05f), V(s * 0.45f, -0.7f, -0.1f), V(-s * 0.25f, 0.45f, 1), V(-s * 0.75f, -0.5f, 0.35f));
            }
            if (Pushing)
            {
                float a = Mathf.Lerp(-0.45f, 0.75f, 0.5f - 0.5f * Mathf.Cos(_pushT / 0.9f * tau));
                var c = Seat.Wheel;
                return To_(V(s * c.x, c.y + Mathf.Cos(a) * 0.35f, c.z + Mathf.Sin(a) * 0.35f), V(s * 0.4f, -0.2f, -0.8f), V(0, -0.45f, 1), V(-s * 0.3f, -1, 0));
            }
            if (Gesture != "" || Dancing || !_legs) return null;
            int leg = s > 0 ? Poses.LLeg : Poses.RLeg;
            Vector3 hip = At(_of[leg]), knee = At(_of[leg + 1]);
            return To_(Vector3.Lerp(hip, knee, 0.52f) + V(s * 0.01f, _thigh + 0.022f, 0), Seat.Lean != 0 ? V(s * 0.75f, -0.45f, -0.3f) : V(s * 0.55f, -0.4f, -0.55f), (knee - hip).normalized + V(-s * 0.25f, -0.05f, 0), V(0, -1, 0));
        }

        void Look(float delta, in Pos world)
        {
            _gazeWait -= delta;
            if (_gazeWait <= 0)
            {
                _gazeWait = UnityEngine.Random.Range(1.2f, 4f);
                _gazeGoal = new Vector2(UnityEngine.Random.Range(-0.35f, 0.35f), UnityEngine.Random.Range(-0.15f, 0.15f));
            }
            var goal = _gazeGoal;
            if (GazeAt is Vector3 look)
            {
                int h = _bones["Head"];
                var g = Global(h);
                var turn = _frame * g.q * Quaternion.Inverse(_restG[h].q) * _inv;
                var dir = Quaternion.Inverse(turn) * (world.Inverse.At(look) - _place.At(g.p)).normalized;
                goal = dir.z < 0.1f ? Vector2.zero : new Vector2(Mathf.Clamp(Mathf.Atan2(dir.x, dir.z) * Mathf.Rad2Deg / 35, -1, 1), Mathf.Clamp(-Mathf.Asin(Mathf.Clamp(dir.y, -1, 1)) * Mathf.Rad2Deg / 25, -1, 1));
            }
            _gaze = Vector2.Lerp(_gaze, goal, 1 - Mathf.Exp(-delta * 14));
            if (!M.Data.LookBones || !_bones.ContainsKey("LeftEye") || !_bones.ContainsKey("RightEye")) return;
            // Angles limités par les plages du modèle.
            float yaw = _gaze.x * Mathf.Min(35 / Mathf.Max(M.Data.LookH.x, 1), 1) * Mathf.Min(M.Data.LookH.y, 25), pitch = _gaze.y * Mathf.Min(25 / Mathf.Max(M.Data.LookV.x, 1), 1) * Mathf.Min(M.Data.LookV.y, 20);
            foreach (var b in new[] { "LeftEye", "RightEye" })
            {
                int i = _bones[b];
                if (Up[i] >= 0) _l[i] = Quaternion.Inverse(_restG[Up[i]].q) * _inv * Rot(pitch, yaw) * _frame * _restG[i].q;
            }
        }

        /// Boîte de la tête, du menton au sommet du crâne, dans la pose actuelle.
        public Bounds HeadBox()
        {
            var neck = At("Head");
            float tall = Mathf.Max(Height - RestSpot(_bones["Head"]).y, 0.12f);
            return new Bounds(neck + Vector3.up * tall * 0.5f, Vector3.one * tall);
        }
    }
}
