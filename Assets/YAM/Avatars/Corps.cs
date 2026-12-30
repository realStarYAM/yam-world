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
        public bool Ride, Bar, ByHand;
        public Vector3? Foot, Stick, Hold, Arm; // Foot : écart, hauteur, avancée ; Arm : main gauche sur un accoudoir haut
        public Appui Wall;
        public Vector2? Rest; // repose-pieds : hauteur, avancée
        public Vector3 Wheel;
        public Vector2 Stroke = new Vector2(-0.23f, 0.16f); // course de la main, d'arrière en avant
        public float WheelR = 0.35f; // paume sur la main courante
        public float Self; // fauteuil manuel conduit : allure de la poussée, négative en arrière
        public float HoldR, Turn, Lean, Camber, KneeSpread = 0.05f; // Lean : inclinaison du dossier, Camber : carrossage des roues en degrés
        public Vector3? ArmElbow, ArmOff, PushElbow, PushOff, StickElbow, StickOff, HelmElbow;
        public float ArmClose = -0.92f, PushClose = 0.68f, StickClose = 0.58f, HelmClose = 0.75f;
    }

    /// Affiche un modèle humanoïde GLB, glTF ou VRM et lui transmet les poses de notre squelette.
    /// Le modèle reste sur l'appareil : il n'est jamais envoyé aux autres joueurs.
    public class Corps
    {
        const float Tallest = 1.62f, Small = 1.42f; // les petits personnages stylisés le restent un peu

        public class Porte { public Nappe Own; public Piece Part; public SkinnedMeshRenderer R; public Material Base; }
        public class Main_ { public Vector3 At, Elbow, Fingers, Palm; public float Close; } // Close : doigts repliés, de 0 à 1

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
        public Vector3? Other; // pieds de l'autre personne, dans nos axes, pendant une interaction à deux
        public float OtherTall = 1.6f, Tall = 1.6f, GestureLength = 3;
        public Accroche Grip; // contact à atteindre pendant un câlin, un bisou ou un baiser
        public float Missed { get; private set; } // distance restante entre le visage et le point visé
        public float HandMiss { get; private set; } // idem pour la main la plus éloignée de son but
        public float HipHeight => At("Hips").y;
        float _lean, _turn, _grip;
        Pos _world = Pos.Id;
        Vector3 _to = Vector3.forward; // direction de l'autre personne
        public string Gesture = "";
        public float GestureT;
        public float PushRate = 1;
        float _let; // passage de la main, du joystick (0) au repos (1)
        bool _lever;
        public bool LetGo; // quelqu'un d'autre conduit : la main du joystick se repose
        public bool Pushing, Dancing, Hush; // Hush : cheveux et tissus figés
        /// Mains prises : poignées du fauteuil que l'on pousse, béquilles, déambulateur ou canne. Gauche, puis droite.
        public readonly Main_[] Carry = new Main_[2];
        public float Bend; // buste penché vers l'avant, en degrés
        readonly float[] _curl = new float[2];
        readonly Vector3?[] _fore = new Vector3?[2]; // direction des avant-bras, lissée
        /// Hauteur de l'épaule et longueur du bras, au repos.
        public (float shoulder, float arm) Span => (RestSpot(_of[Poses.LArm]).y, Limb(Poses.LArm) + Limb(Poses.LArm + 1));
        public float Palm => _palm;
        public float ArmRadius => _armR;
        public bool HasArms => _arms;
        public float Segment(int poseBone) => _of[poseBone] >= 0 && _of[poseBone + 1] >= 0 ? Limb(poseBone) : 0.25f;
        public Vector3 RestBone(int poseBone) => _of[poseBone] >= 0 ? RestSpot(_of[poseBone]) : Vector3.zero;
        public Vector3 PoseBone(int poseBone) => _of[poseBone] >= 0 ? At(_of[poseBone]) : Vector3.zero;
        public string BoneName(int i) => i >= 0 && i < M.Names.Length ? M.Names[i] : Worn != null && i >= M.Names.Length && i - M.Names.Length < Worn.Grafts.Count ? Worn.Grafts[i - M.Names.Length].Name : "";
        /// Orientation d'une main dans nos axes (s = +1 gauche, -1 droite) : direction des doigts et face de la paume.
        public (Vector3 wrist, Vector3 fingers, Vector3 palm) HandPose(int s)
        {
            int idx = _of[s > 0 ? Poses.LArm + 2 : Poses.RArm + 2];
            if (idx < 0) return (Vector3.zero, Vector3.forward, Vector3.down);
            var g = Global(idx);
            var rot = _frame * g.q * Quaternion.Inverse(_restG[idx].q) * _inv;
            return (_place.At(g.p), (rot * new Vector3(s, 0, 0)).normalized, (rot * Vector3.down).normalized);
        }
        public Vector3? GazeAt; // point regardé, dans nos axes et le repère du monde

        readonly Transform[] _t;
        readonly Pos[] _rest, _restG, _g;
        readonly Vector3[] _baseRestP, _baseScale;
        readonly Quaternion[] _l;
        readonly Vector3[] _p;
        readonly int[] _order;
        readonly Dictionary<string, int> _bones;
        readonly int[] _of = new int[Poses.Count];
        readonly Quaternion?[] _align = new Quaternion?[Poses.Count];
        readonly Quaternion[] _src = new Quaternion[Poses.Count];
        readonly List<UnityEngine.Object> _mine = new List<UnityEngine.Object>();
        readonly List<GameObject> _hung = new List<GameObject>();
        readonly List<int> _legSkirt = new List<int>(); // pans de jupe/manteau avant rattachés aux cuisses (ex. VRoid) : amortis en position assise
        readonly Quaternion _frame, _inv;
        readonly bool _legs, _arms;
        readonly float[] _arm = new float[2];
        readonly Main_[] _hold = new Main_[2];
        Ressorts _springs;
        Pos _place;
        bool _solid, _folded;
        float _palm = 0.075f, _thigh, _backLow = 0.12f, _backHigh = 0.11f, _armR = 0.045f, _size, _footRest, _sitK, _ground, _pushT, _gazeWait = 1;
        float _baseUnit = 1, _baseGround;
        string _editorBonesKey = "";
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
            _baseRestP = _rest.Select(r => r.p).ToArray();
            _baseScale = new Vector3[all];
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
                _baseScale[i] = i < n ? m.Scale[i] : Vector3.one * _rest[i].s;
                _t[i].localScale = _baseScale[i];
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
            if (_legs)
                foreach (int leg in new[] { _of[Poses.LLeg], _of[Poses.RLeg] })
                    foreach (int b in Kids[leg])
                    {
                        var nm = BoneName(b).ToLowerInvariant();
                        bool cloth = nm.Contains("skirt") || nm.Contains("coat") || nm.Contains("dress") || nm.Contains("cloak") || nm.Contains("robe");
                        if (cloth && RestSpot(b).z > RestSpot(leg).z + 0.02f) _legSkirt.Add(b);
                    }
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
            _baseUnit = Unit;
            _baseGround = ground;
            _place = new Pos(new Vector3(0, -ground * Unit, 0), Quaternion.identity, Unit) * To;
            Root.transform.localPosition = Rep.V(_place.p);
            Root.transform.localRotation = Rep.Q(_place.q);
            Root.transform.localScale = Vector3.one * _place.s;
            _thigh = Mathf.Clamp(M.Thigh * Unit, 0.055f, 0.13f);
            _backLow = Mathf.Clamp(M.BackLow * Unit, 0.10f, 0.22f);
            _backHigh = Mathf.Clamp(M.BackHigh * Unit, 0.095f, 0.22f);
            _armR = Mathf.Clamp(M.ArmRadius * Unit, 0.032f, 0.075f);
        }

        /// Applique les personnalisations temps réel (BlendShapes + proportions d'os humanoïdes) sans toucher au fichier VRM.
        public void ApplyEditor(Obj editor, bool allowed = true)
        {
            if (!allowed || editor == null)
            {
                Face.SetBaseShapes(null);
                if (_editorBonesKey != "") ApplyBoneProportions(null);
                return;
            }
            Face.SetBaseShapes(editor.O("shapes"));
            var bones = editor.O("bones");
            var key = bones == null || bones.Count == 0 ? "" : Json.Write(bones);
            if (key != _editorBonesKey) ApplyBoneProportions(bones);
        }

        void ApplyBoneProportions(Obj bones)
        {
            _editorBonesKey = bones == null || bones.Count == 0 ? "" : Json.Write(bones);
            float B(string k, float def = 1f)
            {
                var spec = EditeurAvatar.Spec(k);
                if (spec == null || bones == null || !bones.ContainsKey(k) || !Obj.IsNum(bones[k])) return def;
                return Mathf.Clamp((float)bones.F(k, def), spec.Value.Low, spec.Value.High);
            }
            float height = B("height", 1f);
            float head = B("head", 1f);
            float neck = B("neck", 1f);
            float shoulders = B("shoulders", 1f);
            float chest = B("chest", 1f);
            float waist = B("waist", 1f);
            float arms = B("arms", 1f);
            float legs = B("legs", 1f);
            float eyes = B("eyes", 1f);
            float eyeGap = B("eye_gap", 0f);
            float eyeY = B("eye_y", 0f);
            float jaw = B("jaw", 1f);

            // Remise aux valeurs de repos d'origine
            for (int i = 0; i < _rest.Length; i++)
            {
                _rest[i] = new Pos(_baseRestP[i], _rest[i].q, _rest[i].s);
                _p[i] = _baseRestP[i];
                _t[i].localScale = _baseScale[i];
            }
            // Recalcule la position globale d'origine pour connaître la hauteur de pied de référence.
            var origG = new Pos[_rest.Length];
            foreach (int i in _order) origG[i] = Up[i] >= 0 ? origG[Up[i]] * _rest[i] : _rest[i];
            float baseFootY = _legs ? Mathf.Min((_frame * origG[_of[Poses.LLeg + 2]].p).y, (_frame * origG[_of[Poses.RLeg + 2]].p).y) : 0f;
            float baseHeadY = _bones.TryGetValue("Head", out int h0) ? (_frame * origG[h0].p).y : 1.4f;
            float rawBoxTop = M.Box.max.y;
            if (Worn != null) foreach (var p in Worn.Parts) foreach (var v in p.V) rawBoxTop = Mathf.Max(rawBoxTop, To.At(v).y);
            float baseTopFromHead = Mathf.Max(rawBoxTop - baseHeadY, 0.14f);

            void ScaleXZ(int idx, float sxz)
            {
                if (idx < 0) return;
                var b = _t[idx].localScale;
                _t[idx].localScale = new Vector3(b.x * sxz, b.y, b.z * sxz);
            }
            void ScaleX(int idx, float sx)
            {
                if (idx < 0) return;
                var b = _t[idx].localScale;
                _t[idx].localScale = new Vector3(b.x * sx, b.y, b.z);
            }

            // 1. Taille de la tête et longueur du cou
            int headIdx = Index("Head");
            if (headIdx >= 0)
            {
                _t[headIdx].localScale = _baseScale[headIdx] * head;
                if (Mathf.Abs(neck - 1f) > 0.001f)
                {
                    if (_baseRestP[headIdx].sqrMagnitude > 1e-6f)
                        _rest[headIdx] = new Pos(_baseRestP[headIdx] * neck, _rest[headIdx].q, _rest[headIdx].s);
                    else if (_bones.TryGetValue("Neck", out int nkIdx) && _baseRestP[nkIdx].sqrMagnitude > 1e-6f)
                        _rest[nkIdx] = new Pos(_baseRestP[nkIdx] * neck, _rest[nkIdx].q, _rest[nkIdx].s);
                }
            }
            // 2. Yeux (taille, écartement, hauteur) si les os existent
            if (Mathf.Abs(eyes - 1f) > 0.001f || Mathf.Abs(eyeGap) > 0.0001f || Mathf.Abs(eyeY) > 0.0001f)
            {
                foreach (var (name, side) in new[] { ("LeftEye", 1f), ("RightEye", -1f) })
                {
                    if (!_bones.TryGetValue(name, out int eIdx)) continue;
                    _t[eIdx].localScale = _baseScale[eIdx] * eyes;
                    if ((Mathf.Abs(eyeGap) > 0.0001f || Mathf.Abs(eyeY) > 0.0001f) && Up[eIdx] >= 0)
                    {
                        var deltaBody = new Vector3(side * eyeGap, eyeY, 0f) / Mathf.Max(_baseUnit, 0.1f);
                        var deltaLocal = Quaternion.Inverse(origG[Up[eIdx]].q) * (_inv * deltaBody);
                        _rest[eIdx] = new Pos(_baseRestP[eIdx] + deltaLocal, _rest[eIdx].q, _rest[eIdx].s);
                    }
                }
            }
            // 3. Mâchoire
            if (_bones.TryGetValue("Jaw", out int jawIdx) && Mathf.Abs(jaw - 1f) > 0.001f)
                _t[jawIdx].localScale = _baseScale[jawIdx] * jaw;

            // 4. Bassin / taille (compensé sur le torse et les jambes)
            int hipsIdx = Index("Hips"), spineIdx = Index("Spine"), chestIdx = Index("Chest"), upperChestIdx = Index("UpperChest"), neckIdx = Index("Neck");
            if (Mathf.Abs(waist - 1f) > 0.001f)
            {
                float wHip = Mathf.Lerp(1f, waist, 0.55f);
                if (hipsIdx >= 0) ScaleXZ(hipsIdx, wHip);
                if (spineIdx >= 0) ScaleXZ(spineIdx, waist / wHip);
                if (chestIdx >= 0) ScaleXZ(chestIdx, 1f / waist);
                foreach (var leg in new[] { "LeftUpperLeg", "RightUpperLeg" })
                    if (_bones.TryGetValue(leg, out int li)) ScaleXZ(li, 1f / wHip);
            }
            // 5. Buste (compensé sur le cou et les épaules/bras)
            if (Mathf.Abs(chest - 1f) > 0.001f)
            {
                int targetChest = upperChestIdx >= 0 ? upperChestIdx : chestIdx;
                if (targetChest >= 0) ScaleXZ(targetChest, chest);
                if (neckIdx >= 0) ScaleXZ(neckIdx, 1f / chest);
                else if (headIdx >= 0 && Mathf.Abs(chest) > 0.01f)
                {
                    var b = _t[headIdx].localScale;
                    _t[headIdx].localScale = new Vector3(b.x / chest, b.y, b.z / chest);
                }
                foreach (var side in new[] { "Left", "Right" })
                {
                    int si = Index(side + "Shoulder");
                    if (si < 0) si = Index(side + "UpperArm");
                    if (si >= 0) ScaleXZ(si, 1f / chest);
                }
            }
            // 6. Épaules (écartement latéral des bras + léger élargissement du haut du buste)
            if (Mathf.Abs(shoulders - 1f) > 0.001f)
            {
                foreach (var side in new[] { "Left", "Right" })
                {
                    int ua = Index(side + "UpperArm");
                    if (ua >= 0 && Up[ua] >= 0)
                    {
                        var offsetBody = origG[Up[ua]].q * _baseRestP[ua];
                        var offsetFrame = _frame * offsetBody;
                        float dx = offsetFrame.x * (shoulders - 1f);
                        var dLocal = Quaternion.Inverse(origG[Up[ua]].q) * (_inv * new Vector3(dx, 0f, 0f));
                        _rest[ua] = new Pos(_baseRestP[ua] + dLocal, _rest[ua].q, _rest[ua].s);
                    }
                }
                int sc = upperChestIdx >= 0 ? upperChestIdx : chestIdx;
                if (sc >= 0)
                {
                    float sx = Mathf.Lerp(1f, shoulders, 0.35f);
                    ScaleX(sc, sx);
                    if (neckIdx >= 0) ScaleX(neckIdx, 1f / sx);
                }
            }
            // 7. Longueur des bras
            if (Mathf.Abs(arms - 1f) > 0.001f)
                foreach (var nm in new[] { "LeftLowerArm", "LeftHand", "RightLowerArm", "RightHand" })
                    if (_bones.TryGetValue(nm, out int ai))
                        _rest[ai] = new Pos(_baseRestP[ai] * arms, _rest[ai].q, _rest[ai].s);
            // 8. Longueur des jambes
            if (Mathf.Abs(legs - 1f) > 0.001f)
                foreach (var nm in new[] { "LeftLowerLeg", "LeftFoot", "RightLowerLeg", "RightFoot" })
                    if (_bones.TryGetValue(nm, out int li))
                        _rest[li] = new Pos(_baseRestP[li] * legs, _rest[li].q, _rest[li].s);

            // Recalcule _restG et synchronise _p / _t
            foreach (int i in _order)
            {
                _restG[i] = Up[i] >= 0 ? _restG[Up[i]] * _rest[i] : _rest[i];
                _p[i] = _rest[i].p;
                _t[i].localPosition = Rep.V(_p[i]);
            }

            // Remet les pieds au sol et met à jour Unit / Height / métriques
            float newFootY = _legs ? Mathf.Min((_frame * _restG[_of[Poses.LLeg + 2]].p).y, (_frame * _restG[_of[Poses.RLeg + 2]].p).y) : 0f;
            float footDelta = newFootY - baseFootY;
            Unit = _baseUnit * height;
            _place = new Pos(new Vector3(0, -(_baseGround + footDelta) * Unit, 0), Quaternion.identity, Unit) * To;
            Root.transform.localPosition = Rep.V(_place.p);
            Root.transform.localRotation = Rep.Q(_place.q);
            Root.transform.localScale = Vector3.one * _place.s;

            float headY = _bones.TryGetValue("Head", out int hh) ? RestSpot(hh).y : baseHeadY * Unit;
            Height = Mathf.Max(headY + baseTopFromHead * head * Unit, 0.5f);
            _thigh = Mathf.Clamp(M.Thigh * Unit, 0.055f, 0.13f);
            _backLow = Mathf.Clamp(M.BackLow * Unit, 0.10f, 0.22f);
            _backHigh = Mathf.Clamp(M.BackHigh * Unit, 0.095f, 0.22f);
            _armR = Mathf.Clamp(M.ArmRadius * Unit, 0.032f, 0.075f);
            if (_legs) _footRest = Mathf.Min(RestSpot(_of[Poses.LLeg + 2]).y, RestSpot(_of[Poses.RLeg + 2]).y);
            _size = (RestSpot(_bones["Hips"]).y - _footRest) / 0.42f;
            if (_bones.TryGetValue("RightHand", out int wrist) && _bones.TryGetValue("RightMiddleProximal", out int knuckle))
                _palm = Vector3.Distance(RestSpot(wrist), RestSpot(knuckle));
            Padding();
            _springs?.Reset();
        }

        public Vector3 RestSpot(int i, Vector3 local = default) => _place.At(_restG[i].At(local));

        /// Épaisseur des vêtements portés, à remettre chaque fois que les proportions changent.
        void Padding()
        {
            if (Worn == null) return;
            float wornBack = Worn.Back * Unit;
            float hipZ = _legs ? (RestSpot(_of[Poses.LLeg]).z + RestSpot(_of[Poses.RLeg]).z) * 0.5f : RestSpot(_bones["Hips"]).z;
            float shZ = _arms ? (RestSpot(_of[Poses.LArm]).z + RestSpot(_of[Poses.RArm]).z) * 0.5f : hipZ;
            _backLow = Mathf.Max(_backLow, Mathf.Clamp(hipZ - wornBack, 0.10f, 0.22f));
            _backHigh = Mathf.Max(_backHigh, Mathf.Clamp(shZ - wornBack, 0.095f, 0.22f));
            if (Worn.M != null && Worn.M.Size.TryGetValue("LeftLowerArm", out var armS))
                _armR = Mathf.Max(_armR, Mathf.Clamp(armS.R * Unit * 1.15f, 0.04f, 0.075f));
            if (Worn.Parts.Any(p => p.Slot == "jacket" || p.Slot == "top"))
                _armR = Mathf.Max(_armR, 0.052f);
        }

        void Measure()
        {
            float hip = RestSpot(_bones["Hips"]).y;
            _footRest = _legs ? Mathf.Min(RestSpot(_of[Poses.LLeg + 2]).y, RestSpot(_of[Poses.RLeg + 2]).y) : 0;
            _size = (hip - _footRest) / 0.42f;
            Padding();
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
            if (_bones.TryGetValue("RightHand", out int wrist) && _bones.TryGetValue("RightMiddleProximal", out int knuckle)) _palm = Vector3.Distance(RestSpot(wrist), RestSpot(knuckle));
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

        /// Referme les doigts sur ce que la main tient (> 0) ou les étend doucement à plat (< 0, ex. main posée sur un accoudoir).
        void Curl(int k, float shut_, float delta)
        {
            float was = _curl[k];
            _curl[k] = Mathf.MoveTowards(was, shut_, delta * 4);
            if (_curl[k] == was && was == 0) return;
            var side = k == 0 ? "Left" : "Right";
            float grip = Mathf.Max(_curl[k], 0), flat = Mathf.Max(-_curl[k], 0);
            // Le pouce descend de l'autre côté de l'objet ; à plat, il reste au niveau de la paume.
            var up = Quaternion.identity;
            float fold = 0;
            foreach (var part in new[] { "ThumbMetacarpal", "ThumbProximal", "ThumbIntermediate", "ThumbDistal" })
            {
                if (!_bones.TryGetValue(side + part, out int i) || Up[i] < 0) continue;
                fold = Mathf.Min(fold + 24, 58);
                var now = _inv * Rot(fold * grip, (k == 0 ? 0.55f : -0.55f) * fold * grip) * _frame;
                _l[i] = Quaternion.Inverse(up * _restG[Up[i]].q) * now * _restG[i].q;
                up = now;
            }
            foreach (var finger in new[] { "Index", "Middle", "Ring", "Little" })
            {
                var before = Quaternion.identity;
                float angle = 0;
                foreach (var (part, open, shut) in new[] { ("Proximal", 9f, 62f), ("Intermediate", 13f, 78f), ("Distal", 9f, 45f) })
                {
                    if (!_bones.TryGetValue(side + finger + part, out int i) || Up[i] < 0) continue;
                    float rest = open + (finger == "Little" ? 3 : 0);
                    angle += flat > 0 ? Mathf.Lerp(rest, 2f, flat) : Mathf.Lerp(rest, shut, grip);
                    var now = _inv * Rot(0, 0, k == 0 ? -angle : angle) * _frame;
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

        // --- Câlin, bisou, baiser : le buste, la nuque et la tête amènent le visage au point commun ---

        /// Part du geste déjà faite : on s'approche doucement, on tient, puis on se redresse.
        float Grasp() => Grip == null || !_legs || !_arms ? 0 : Calc.Step(0.65f, 1.7f, GestureT) * (1 - Calc.Step(GestureLength - 1.3f, GestureLength - 0.5f, GestureT));

        /// Point du visage dans le repère de la tête.
        Vector3 Tip(Contact with, float cheek)
        {
            int head = _bones["Head"];
            var (lips, left, right) = M.Mouth();
            var rest = _place * _restG[head];
            var body = _place * To.Inverse;
            if (with == Contact.Head) return rest.Inverse.At(new Vector3(rest.p.x, body.At(lips).y + 0.02f, rest.p.z + 0.02f));
            return rest.Inverse.At(body.At(with == Contact.Lips ? lips : cheek > 0 ? left : right));
        }

        /// Articulations de la colonne, tête comprise, puis point du visage, buste droit : avancée et hauteur. `seat` : null si debout.
        public Vector2[] Trunk(Assise seat, Contact with, float cheek)
        {
            var up = seat == null ? Vector3.zero : Sat(seat, (RestSpot(_bones["LeftUpperLeg"]) + RestSpot(_bones["RightUpperLeg"])) * 0.5f);
            return (seat == null ? Standing : Sitting).Select(c => RestSpot(_of[c.bone] >= 0 ? _of[c.bone] : _of[Poses.Spine])).Append(RestSpot(_bones["Head"]))
                .Append((_place * _restG[_bones["Head"]]).At(Tip(with, cheek))).Select(p => new Vector2(p.z + up.z, p.y + up.y)).ToArray();
        }

        /// Point du visage dans le monde, dans nos axes.
        public Vector3 Face_(Contact with, float cheek = 0) => _world.At((_place * _g[_bones["Head"]]).At(Tip(with, cheek)));

        /// Haut du dos dans le monde : milieu des épaules et orientation du buste.
        public Pos Torso()
        {
            int c = _of[Poses.Chest] >= 0 ? _of[Poses.Chest] : _of[Poses.Spine];
            var mid = (_place.At(_g[_of[Poses.LArm]].p) + _place.At(_g[_of[Poses.RArm]].p)) * 0.5f;
            return new Pos(_world.At(mid), _world.q * (_frame * _g[c].q * Quaternion.Inverse(_restG[c].q) * _inv));
        }

        /// Tourne un os et tout ce qu'il porte, dans nos axes.
        void Swing(int pose, Quaternion by)
        {
            int i = _of[pose];
            if (i >= 0) _l[i] = Quaternion.Inverse(UpTurn(i)) * (_inv * by * _frame) * Global(i).q;
        }

        void MoveHips(Vector3 by)
        {
            int i = _bones["Hips"];
            var pb = Up[i] >= 0 ? Quaternion.Inverse(_restG[Up[i]].q) : Quaternion.identity;
            _p[i] += pb * (_inv * by) / (Unit * (Up[i] >= 0 ? _restG[Up[i]].s : 1));
        }

        static float Heading(Vector3 v) => Mathf.Atan2(v.x, v.z) * Mathf.Rad2Deg;

        /// Articulations qui s'inclinent, et leur amplitude en degrés. Debout, on se penche surtout depuis les hanches.
        public static readonly (int bone, float most)[] Sitting = { (Poses.Spine, 34), (Poses.Chest, 28), (Poses.Neck, 16) }, Standing = { (Poses.Hips, 42), (Poses.Spine, 16), (Poses.Chest, 12), (Poses.Neck, 6) };

        void Embrace()
        {
            float w = _grip;
            var back = Quaternion.Inverse(_world.q);
            var goal = _world.Inverse.At(Grip.At);
            int head = _bones["Head"];
            var tip = Tip(Grip.With, Grip.Cheek);
            // Debout devant une personne plus basse : les genoux plient, le bassin recule un peu, les pieds restent posés.
            bool stand = _sitK <= 0;
            if (stand && Grip.Drop > 0) MoveHips(new Vector3(0, -Grip.Drop, -Grip.Drop * 0.3f) * w);
            // Le buste se tourne vers l'autre personne, sans forcer la taille.
            float turn = Mathf.Clamp(Heading(back * Grip.To), -50, 50) * w;
            Swing(Poses.Spine, Rot(0, turn * 0.5f));
            Swing(Poses.Chest, Rot(0, turn * 0.5f));
            float look = turn + Mathf.Clamp(Mathf.DeltaAngle(turn, Heading(back * Grip.Front)), -62, 62);
            var held = _l[head];
            Vector3 Now()
            {
                var want = Quaternion.Inverse(UpTurn(head)) * (_inv * (Rot(0, look) * Rot(Grip.Pitch, 0, Grip.Roll)) * _frame) * _restG[head].q;
                _l[head] = Quaternion.Slerp(held, want, w);
                return Spot(head).At(tip);
            }
            var aim = Vector3.Lerp(Now(), goal, w);
            var column = stand ? Standing : Sitting;
            var bent = column.Select(c => Quaternion.identity).ToArray();
            for (int pass = 0; pass < 12; pass++)
            {
                if ((Now() - aim).sqrMagnitude < 1e-6f) break;
                for (int k = 0; k < column.Length; k++)
                {
                    var (bone, most) = column[k];
                    if (_of[bone] < 0) continue;
                    var from = At(_of[bone]);
                    var step = Quaternion.Slerp(Quaternion.identity, Quaternion.FromToRotation(Now() - from, aim - from), 0.4f);
                    // Chaque articulation garde une amplitude humaine.
                    var next = Quaternion.RotateTowards(Quaternion.identity, step * bent[k], most);
                    Swing(bone, next * Quaternion.Inverse(bent[k]));
                    bent[k] = next;
                }
            }
            var left = aim - Now();
            if (stand)
            {
                // Debout, le bassin fait le petit reste du chemin, puis les jambes suivent.
                MoveHips(Vector3.ClampMagnitude(left, 0.12f));
                for (int s = -1; s < 2; s += 2)
                {
                    int leg = s > 0 ? Poses.LLeg : Poses.RLeg;
                    Reach(leg, RestSpot(_of[leg + 2]) + V(s * 0.015f, 0, 0), At(_of[leg]) + V(s * 0.22f, 0.2f, 0.8f), w);
                    TurnBone(_of[leg + 2], Rot(0, s * 8), w);
                }
            }
            else MoveHips(Vector3.ClampMagnitude(new Vector3(left.x, 0, left.z), 0.03f)); // à peine un appui sur le côté, toujours assis
            Missed = (goal - Now()).magnitude;
        }

        /// Mains sur l'autre personne : dans le dos, sur l'épaule ou sur le bras, d'après la place réelle de son buste.
        Main_ Hug(int s)
        {
            var peer = Grip.Peer;
            if (peer == null || peer._freed || !peer._arms) return null;
            var t = _world.Inverse * peer.Torso();
            float wide = Vector3.Distance(peer.RestSpot(peer._of[Poses.LArm]), peer.RestSpot(peer._of[Poses.RArm])) * 0.5f, arm = Limb(Poses.LArm) + Limb(Poses.LArm + 1);
            var to = _world.Inverse.q * Grip.To;
            var left = new Vector3(to.z, 0, -to.x);
            var start = At(_of[s > 0 ? Poses.LArm : Poses.RArm]);
            Vector3 On(float x, float y, float z) => t.At(new Vector3(x, y, z));
            var out_ = left * (s * 0.8f) - to * 0.1f;
            var shoulder = On(-s * (wide + 0.035f), -0.01f, 0.03f);
            Main_ Upper() => To_(shoulder, out_ + V(0, -0.45f, 0), to + V(0, 0.35f, 0) - left * (s * 0.35f), V(0, -0.6f, 0) - left * s);
            if (Gesture.StartsWith("duo_calin"))
            {
                // L'un passe les bras au-dessus des épaules, l'autre en dessous.
                bool over = Gesture == "duo_calin_a";
                var at = over ? On(-s * 0.075f, 0.005f, -0.135f) : On(-s * 0.085f, -0.15f, -0.135f);
                if (Vector3.Distance(start, at) > arm * 0.97f) return Upper();
                return To_(at, out_ + V(0, over ? 0.12f : -0.35f, 0), t.q * V(s, over ? -0.25f : 0.2f, 0), t.q * V(0, 0, 1));
            }
            if (Gesture == "duo_bisou_a" && s != Grip.Near || Gesture == "duo_bisou_b") return null;
            // Une main qui n'arrive pas jusqu'à l'autre reste posée sur les jambes plutôt que dans le vide.
            var arm_ = On(-s * (wide + 0.05f), -0.16f, 0.02f);
            if (Gesture == "duo_embrasser_b" && Vector3.Distance(start, arm_) < arm * 0.97f)
                return To_(arm_, out_ + V(0, -0.5f, 0), to + V(0, 0.3f, 0) - left * (s * 0.3f), left * -s + to * 0.2f);
            return Vector3.Distance(start, shoulder) < arm * 1.03f ? Upper() : null;
        }

        /// Temps de l'interaction où les deux personnes se tiennent.
        bool Holding => Other != null && GestureT > 0.75f && GestureT < GestureLength - 0.75f;

        /// Le buste se penche et se tourne vers l'autre personne, surtout depuis un fauteuil.
        void Tilt(float delta)
        {
            float lean = 0, turn = 0;
            if (Grip == null && Holding && Other is Vector3 o)
            {
                float far = new Vector2(o.x, o.z).magnitude;
                if (far > 0.05f) _to = new Vector3(o.x, 0, o.z) / far;
                turn = Mathf.Clamp(Mathf.Atan2(_to.x, _to.z) * Mathf.Rad2Deg, -62, 62);
            }
            float k = 1 - Mathf.Exp(-delta * 5);
            _lean = Mathf.Lerp(_lean, lean, k);
            _turn = Mathf.Lerp(_turn, turn, k);
        }

        Quaternion Tilted(int i)
        {
            float part = i == Poses.Spine ? 0.6f : i == Poses.Chest ? 0.4f : -0.45f;
            var bow = Quaternion.AngleAxis(_lean * part, Vector3.Cross(Vector3.up, _to));
            return i == Poses.Neck ? bow : bow * Quaternion.AngleAxis(_turn * (i == Poses.Spine ? 0.5f : 0.5f), Vector3.up);
        }

        /// Transfère la rotation globale de chaque os par rapport au repos, ce qui marche quel que soit l'axe des os du modèle.
        /// Les mains et les pieds sont ensuite placés d'après les vraies longueurs du modèle.
        public void Step(Pose pose, float delta, in Pos world)
        {
            _solid = false;
            _world = world;
            _grip = Grasp();
            Tilt(delta);
            for (int i = 0; i < Poses.Count; i++)
            {
                _src[i] = Poses.Up[i] < 0 ? pose.Q[i] : _src[Poses.Up[i]] * pose.Q[i];
                // Le dos suit le dossier du fauteuil ; la nuque compense pour garder le regard droit.
                if (_last != null && _last.Lean != 0 && _sitK > 0 && i <= Poses.Neck) _src[i] *= Rot(_last.Lean * _sitK * (i == Poses.Hips ? -0.65f : i == Poses.Spine ? -0.35f : i == Poses.Neck ? 0.75f : 0));
                if (Bend > 0.1f && (i == Poses.Spine || i == Poses.Neck)) _src[i] = Rot(i == Poses.Spine ? Bend : -Bend * 0.7f) * _src[i];
                if ((i == Poses.Spine || i == Poses.Chest || i == Poses.Neck) && (_lean > 0.01f || Mathf.Abs(_turn) > 0.01f)) _src[i] = Tilted(i) * _src[i];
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
            if (_legSkirt.Count > 0)
            {
                float sw = Calc.Step(0, 1, _sitK), keep = 1 - 0.80f * sw;
                foreach (int b in _legSkirt)
                {
                    int leg = Up[b];
                    if (sw <= 0.001f) { _p[b] = _rest[b].p; _l[b] = _rest[b].q; continue; }
                    var legDelta = _l[leg] * Quaternion.Inverse(_rest[leg].q);
                    var wantLeg = new Pos(_p[leg], Quaternion.Slerp(Quaternion.identity, legDelta, keep) * _rest[leg].q, _rest[leg].s);
                    var inLeg = new Pos(_p[leg], _l[leg], _rest[leg].s).Inverse * (wantLeg * _rest[b]);
                    _p[b] = inLeg.p;
                    _l[b] = inLeg.q;
                }
            }
            Fold();
            if (_grip > 0) Embrace();
            if (_arms) PlaceHands(delta);
            Look(delta, world);
            foreach (int i in _order) _g[i] = Up[i] >= 0 ? _g[Up[i]] * new Pos(_p[i], _l[i], _rest[i].s) : new Pos(_p[i], _l[i], _rest[i].s);
            _solid = true;
            _springs?.Lean(Seat != null && _sitK >= 1 ? Seat.Wall : null, Seat?.Top ?? 0);
            if (!Hush) _springs?.Step(delta, world, false);
            for (int i = 0; i < _t.Length; i++) _t[i].localRotation = Rep.Q(_l[i]);
            _t[_bones["Hips"]].localPosition = Rep.V(_p[_bones["Hips"]]);
            foreach (int b in _legSkirt) _t[b].localPosition = Rep.V(_p[b]);
            Face.Step(delta, _gaze);
        }

        /// Oriente un os : `turn` est sa rotation par rapport au repos, dans nos axes.
        void TurnBone(int i, Quaternion turn, float weight = 1)
        {
            var q = Quaternion.Inverse(UpTurn(i)) * (_inv * turn * _frame) * _restG[i].q;
            _l[i] = weight >= 1 ? q : Quaternion.Slerp(_l[i], q, weight);
        }

        /// Au-dessus de l'horizontale, l'épaule accompagne le bras. En propulsion basse, la clavicule s'abaisse légèrement.
        void Shoulder(float s, Vector3 dir)
        {
            if (!_bones.TryGetValue(s > 0 ? "LeftShoulder" : "RightShoulder", out int i) || Up[i] < 0) return;
            float up = Mathf.Asin(Mathf.Clamp(dir.y, -1, 1));
            float low = Pushing ? -0.14f : -0.06f;
            float angle = Pushing ? Mathf.Clamp(up * 0.35f - 0.04f, low, 0.4f) : Mathf.Clamp(up * 0.35f + 0.05f, low, 0.4f);
            var r = _inv * Quaternion.AngleAxis(s * angle * Mathf.Rad2Deg, Vector3.forward) * _frame;
            _l[i] = Quaternion.Inverse(_restG[Up[i]].q) * r * _restG[i].q;
        }

        /// Déplacement qui pose sur une assise le milieu des hanches `at`.
        Vector3 Sat(Assise seat, Vector3 at)
        {
            // Assez en avant pour que les genoux dépassent le bord, sans que le dos ni les épaules ne traversent le dossier.
            float thigh = _of[Poses.LLeg + 1] >= 0 ? Limb(Poses.LLeg) : 0.35f;
            float y0 = seat.Top + _thigh;
            float minZ = seat.Back + Mathf.Max(0.13f, _backLow + 0.02f);
            if (seat.Wall != null)
            {
                var hipRest = _legs ? (RestSpot(_of[Poses.LLeg]) + RestSpot(_of[Poses.RLeg])) * 0.5f : RestSpot(_bones["Hips"]);
                var shRest = _arms ? (RestSpot(_of[Poses.LArm]) + RestSpot(_of[Poses.RArm])) * 0.5f : hipRest + Vector3.up * 0.44f;
                float dyAll = Mathf.Max(shRest.y - hipRest.y, 0.25f), dzAll = shRest.z - hipRest.z;
                float rad = seat.Lean * Mathf.Deg2Rad, cos = Mathf.Cos(rad), sin = Mathf.Sin(rad);
                for (int k = 0; k <= 6; k++)
                {
                    float t = k / 6f;
                    float dy = dyAll * t, dz = dzAll * t;
                    float y = y0 + dy * cos + dz * sin;
                    if (y > seat.Wall.Top + 0.03f) continue;
                    float zOff = dz * cos - dy * sin;
                    float depth = Mathf.Lerp(_backLow, _backHigh, t);
                    float clear = Mathf.Lerp(0.012f, 0.020f, t);
                    float need = seat.Wall.At(y).front + depth + clear - zOff;
                    if (need > minZ) minZ = need;
                }
            }
            float z = Mathf.Clamp(seat.Front + 0.05f - thigh, minZ, Mathf.Max(seat.Front - 0.04f, minZ));
            return new Vector3(-at.x, y0 - at.y, z - at.z);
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
                moved = Vector3.Lerp(moved, Sat(_last, at), Calc.Step(0, 1, _sitK));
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
                float spread = _last.Ride ? 0.3f : _last.KneeSpread > 0.051f ? _last.KneeSpread : _last.Bar && _last.Foot != null ? 0.26f : _last.KneeSpread > 0 ? _last.KneeSpread : 0.05f;
                Reach(leg, foot, hip + new Vector3(s * spread, 0.6f, 0.6f), w);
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
            if (Pushing) _pushT = Mathf.Repeat(_pushT + delta * PushRate, 0.9f);
            HandMiss = 0;
            _let = Mathf.MoveTowards(_let, LetGo ? 1 : 0, delta * 1.8f);
            for (int s = -1; s < 2; s += 2)
            {
                int k = s > 0 ? 0 : 1, arm = s > 0 ? Poses.LArm : Poses.RArm;
                _lever = _let < 1;
                var goal = Hand(s);
                if (_let > 0 && _let < 1 && goal != null && Seat?.Stick != null)
                {
                    _lever = false;
                    goal = Between(goal, Hand(s), Calc.Step(0, 1, _let));
                }
                if (goal != null) _hold[k] = goal;
                Curl(k, goal != null && goal == Carry[k] && goal.Close == 0 ? 1 : (goal?.Close ?? 0), delta);
                _arm[k] = Mathf.MoveTowards(_arm[k], goal == null ? 0 : 1, delta * 4.5f);
                if (goal == null) Clear(arm, 1 - Calc.Step(0, 1, _arm[k]));
                if (_arm[k] <= 0 || _hold[k] == null) { _fore[k] = null; continue; }
                goal = _hold[k];
                float w = Calc.Step(0, 1, _arm[k]);
                var sh = At(_of[arm]);
                var pole = goal.Elbow;
                Reach(arm, goal.At, sh + pole, w);
                // Assis en fauteuil : garde toujours le coude devant le dossier et les bras à l'écart des accoudoirs.
                if (Seat?.Wall != null && _sitK > 0.5f && !Dancing && Gesture == "")
                {
                    var safe = V(s * 0.85f, -0.35f, 0.65f);
                    for (int pass = 0; pass < 4; pass++)
                    {
                        var el = At(_of[arm + 1]);
                        if (el.y > Seat.Wall.Top + 0.05f || Mathf.Abs(el.x) > Seat.Wall.Half + 0.18f) break;
                        float front = Seat.Wall.At(Mathf.Clamp(el.y, 0.45f, Seat.Wall.Top)).front;
                        if (el.z >= front + 0.03f) break;
                        pole = Vector3.Lerp(pole, safe, 0.45f);
                        Reach(arm, goal.At, sh + pole, w);
                    }
                }
                if (Seat?.Arm is Vector3 armRest && _sitK > 0.5f && !Dancing && Gesture == "")
                {
                    if (Pushing)
                    {
                        // Propulsion avec accoudoirs : le coude passe au-dessus et à l'extérieur de l'accoudoir, jamais au travers.
                        var clearArm = V(s * 0.96f, 0.55f, 0.18f);
                        for (int pass = 0; pass < 5; pass++)
                        {
                            var el = At(_of[arm + 1]);
                            var midFore = Vector3.Lerp(el, At(_of[arm + 2]), 0.45f);
                            bool Hit(Vector3 pt) => Mathf.Abs(pt.x) < armRest.x + 0.065f && pt.y < armRest.y + 0.045f && pt.z > Seat.Back - 0.08f && pt.z < armRest.z + 0.16f;
                            if (!Hit(el) && !Hit(midFore)) break;
                            pole = Vector3.Lerp(pole, clearArm, 0.45f);
                            Reach(arm, goal.At, sh + pole, w);
                        }
                    }
                    else if (Seat.Stick == null || s != (Seat.Stick.Value.x > 0 ? 1 : -1))
                    {
                        // Repos sur accoudoir : garde le coude bas et naturel, juste à l'extérieur du rebord (jamais levé en l'air).
                        var liftArm = V(s * 0.42f, -0.35f, -0.05f);
                        for (int pass = 0; pass < 3; pass++)
                        {
                            var el = At(_of[arm + 1]);
                            var midFore = Vector3.Lerp(el, At(_of[arm + 2]), 0.45f);
                            bool lowEl = Mathf.Abs(el.x) > armRest.x - 0.045f && Mathf.Abs(el.x) < armRest.x + 0.045f && el.y < armRest.y + 0.015f;
                            bool lowFore = Mathf.Abs(midFore.x) > armRest.x - 0.045f && Mathf.Abs(midFore.x) < armRest.x + 0.045f && midFore.y < armRest.y + 0.015f;
                            if (!lowEl && !lowFore) break;
                            pole = Vector3.Lerp(pole, liftArm, 0.35f);
                            Reach(arm, goal.At, sh + pole, w);
                        }
                    }
                }
                if (w >= 1) _fore[k] = Vector3.Slerp(_fore[k] ?? goal.Fingers.normalized, (At(_of[arm + 2]) - At(_of[arm + 1])).normalized, 1 - Mathf.Exp(-delta * 10));
                HandMiss = Mathf.Max(HandMiss, (At(_of[arm + 2]) - goal.At).magnitude);
                // Doigts vers `Fingers`, paume vers `Palm`.
                var f = goal.Fingers.normalized;
                var y = -(goal.Palm - f * Vector3.Dot(goal.Palm, f)).normalized;
                var handTurn = Axes(f * s, y, Vector3.Cross(f * s, y)).rotation;
                if (_align[arm + 2] is Quaternion ha) handTurn *= ha;
                TurnBone(_of[arm + 2], handTurn, w);
            }
        }

        /// D'une place à l'autre, la main se soulève un peu au lieu de traverser ce qui les sépare.
        static Main_ Between(Main_ a, Main_ b, float k)
        {
            if (b == null || (a.At - b.At).sqrMagnitude < 1e-6f) return a;
            var m = To_(Vector3.Lerp(a.At, b.At, k) + Vector3.up * (0.07f * Mathf.Sin(k * Mathf.PI)), Vector3.Slerp(a.Elbow, b.Elbow, k), Vector3.Slerp(a.Fingers, b.Fingers, k), Vector3.Slerp(a.Palm, b.Palm, k));
            m.Close = Mathf.Lerp(Mathf.Max(a.Close, 0), Mathf.Max(b.Close, 0), k);
            return m;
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
            if (Grip != null)
            {
                var held = _grip > 0.12f ? Hug(s) : null;
                if (held != null) return held;
            }
            else if (Gesture.StartsWith("duo_"))
            {
                var held = Holding ? Together(s, chest, arm) : null;
                if (held != null) return held;
            }
            if (Meet is Vector3 meet && s < 0)
            {
                var to = new Vector3(meet.x, 0, meet.z).normalized;
                var left = new Vector3(to.z, 0, -to.x);
                return To_(meet - to * 0.085f - left * 0.012f, V(-0.35f, -0.6f, -0.2f), to + V(0, 0.12f, 0), left);
            }
            if (Carry[s > 0 ? 0 : 1] is Main_ carried) return carried;
            if (Seat == null && Grip == null || Gesture == "jump") return null;
            var lever = _lever ? Seat?.Stick : null;
            int side = Seat?.Stick is Vector3 qs && qs.x > 0 ? 1 : -1; // côté équipé d'un joystick
            if (Gesture == "" && lever is Vector3 stick && s == side)
            {
                // La poignée se loge au creux des doigts : le poignet reste derrière elle, un peu plus haut.
                // La main suit l'avant-bras : le poignet ne se plie jamais de plus de 25 degrés.
                var ahead = V(-s * 0.08f, -0.12f, 1).normalized;
                if (_fore[s > 0 ? 0 : 1] is Vector3 fore) ahead = Vector3.RotateTowards(fore, ahead, 25 * Mathf.Deg2Rad, 0);
                var sOff = Seat.StickOff ?? V(0, 0.028f, 0);
                var sEl = Seat.StickElbow is Vector3 se ? V(s * se.x, se.y, se.z) : (Seat.Lean != 0 ? V(s * 0.65f, -0.75f, 0.25f) : V(s * 0.5f, -0.5f, -0.2f));
                var held = To_(stick - ahead * (_palm - 0.008f) + V(s * sOff.x, sOff.y, sOff.z), sEl, ahead, V(-s * 0.12f, -1, 0));
                held.Close = Seat.StickClose;
                return held;
            }
            if (Gesture == "" && !Dancing && !Pushing && Seat.Arm is Vector3 rest && (Seat.Stick == null || s == -side))
            {
                // Paume et doigts détendus posés juste sur le dessus de l'accoudoir, sans flotter ni le traverser.
                var aOff = Seat.ArmOff ?? V(0, 0.024f, 0);
                var aEl = Seat.ArmElbow is Vector3 ae ? V(s * ae.x, ae.y, ae.z) : V(s * 0.22f, -0.82f, 0.25f);
                var onArm = To_(V((rest.x + aOff.x) * s, rest.y + aOff.y, rest.z + aOff.z - _palm * 0.55f), aEl, V(-s * 0.04f, 0.06f, 1), V(0, -1, 0));
                onArm.Close = Seat.ArmClose;
                return onArm;
            }
            if (Gesture == "" && Seat.Hold is Vector3 hold)
            {
                float t = Mathf.Clamp(Seat.Turn, -0.6f, 0.6f) * Mathf.Rad2Deg;
                // Guidon : une main sur chaque poignée ; elles suivent le braquage.
                if (Seat.Bar)
                {
                    var hEl = Seat.HelmElbow is Vector3 he ? V(s * he.x, he.y, he.z) : V(s * 0.6f, -0.45f, 0.15f);
                    var grip = To_(hold + Quaternion.AngleAxis(t, Vector3.up) * V(s * Seat.HoldR, 0, 0) + V(0, 0.012f, -0.075f), hEl, V(-s * 0.15f, 0, 1), V(0, -1, 0.1f));
                    grip.Close = Seat.HelmClose;
                    return grip;
                }
                // Mains à dix heures dix sur le volant ; elles accompagnent un peu le braquage.
                const float a = 24 * Mathf.Deg2Rad;
                var rim = Rot(24) * (Quaternion.AngleAxis(t, Vector3.forward) * V(Mathf.Cos(a) * s * Seat.HoldR, Mathf.Sin(a) * Seat.HoldR, 0));
                return To_(hold + rim + V(s * 0.015f, -0.01f, -0.05f), V(s * 0.45f, -0.7f, -0.1f), V(-s * 0.25f, 0.45f, 1), V(-s * 0.75f, -0.5f, 0.35f));
            }
            if (Pushing)
            {
                // La main suit la main courante sur l'arc supérieur atteignable, les coudes gardés devant le dossier.
                var c = Seat.Wheel;
                float r = Seat.WheelR;
                var pOff = Seat.PushOff ?? V(0.012f, 0, 0);
                float camberSin = Mathf.Sin(Seat.Camber * Mathf.Deg2Rad);
                var up = At(_of[s > 0 ? Poses.LArm : Poses.RArm]);
                float strokeBack = Seat.Stroke.x;
                if (Seat.Wall != null && c.x <= Seat.Wall.Half + 0.02f)
                {
                    float rimTopY = c.y + r * 0.85f;
                    strokeBack = Mathf.Max(strokeBack, Seat.Wall.At(Mathf.Min(rimTopY, Seat.Wall.Top)).front + 0.03f);
                }
                float strokeFront = Mathf.Max(Seat.Stroke.y, Mathf.Min(c.z + r * 0.72f, strokeBack + 0.26f));
                float back = Mathf.Asin(Mathf.Clamp((strokeBack - c.z) / r, -0.55f, 0.65f));
                float front = Mathf.Asin(Mathf.Clamp((strokeFront - c.z) / r, -0.20f, 0.88f));
                if (front < back + 0.35f) front = Mathf.Min(0.88f, back + 0.45f);
                // Jamais plus loin que le bras : la course se resserre vers le point le plus proche de l'épaule.
                float near = Mathf.Atan2(up.z - c.z, up.y - c.y);
                Vector3 RimAt(float g) => V(s * (c.x + pOff.x - camberSin * (Mathf.Cos(g) * r)), c.y + Mathf.Cos(g) * r + pOff.y, c.z + Mathf.Sin(g) * r + pOff.z);
                float Held(float g)
                {
                    for (int i = 0; i < 14 && (RimAt(g) - up).magnitude > arm * 0.992f; i++) g = Mathf.Lerp(g, near, 0.15f);
                    return g;
                }
                (back, front) = (Held(back), Held(front));
                float a = Mathf.Lerp(back, front, 0.5f - 0.5f * Mathf.Cos(_pushT / 0.9f * tau));
                var tangent = V(0, -Mathf.Sin(a), Mathf.Cos(a));
                var radial = V(0, Mathf.Cos(a), Mathf.Sin(a));
                var pushPole = Seat.PushElbow is Vector3 pe ? V(s * pe.x, pe.y, pe.z) : (Seat.Arm != null ? V(s * 0.95f, 0.14f, 0.20f) : V(s * 0.85f, -0.45f, 0.22f));
                var rim = To_(RimAt(a), pushPole, (tangent * 0.65f - radial * 0.65f + V(-s * 0.30f, 0, 0)).normalized, (-radial * 0.65f + V(-s * 0.75f, 0, 0)).normalized);
                rim.Close = Seat.PushClose;
                return rim;
            }
            if (Gesture != "" && (Grip == null || _grip < 0.05f || Seat == null && Grip.Drop < 0.04f) || Dancing || !_legs) return null;
            int leg = s > 0 ? Poses.LLeg : Poses.RLeg;
            Vector3 hip = At(_of[leg]), knee = At(_of[leg + 1]);
            return To_(Vector3.Lerp(hip, knee, Seat == null ? 0.72f : 0.54f) + V(s * 0.015f, _thigh + 0.024f, 0), Seat != null && Seat.Lean != 0 ? V(s * 0.65f, -0.65f, 0.18f) : V(s * 0.55f, -0.55f, -0.15f), (knee - hip).normalized + V(-s * 0.2f, -0.05f, 0), V(0, -1, 0));
        }

        /// Mains pendant une interaction : dans le dos, sur l'épaule, sur le cœur, ou dans celles de l'autre.
        Main_ Together(int s, Vector3 chest, float arm)
        {
            var o = Other.Value;
            var to = _to;
            var left = new Vector3(to.z, 0, -to.x);
            var out_ = left * (s * 0.8f) + V(0, -0.35f, 0);
            var heart = V(s * 0.03f, -0.13f, 0.17f);
            switch (Gesture)
            {
                case "duo_amour_a":
                    return s < 0 ? To_(chest + V(0.02f, -0.12f, 0.16f), V(-0.5f, -0.5f, -0.25f), V(1, 0.4f, 0), V(0, 0, -1)) : To_(chest + to * (arm * 0.72f) + left * 0.08f + V(0, -0.2f, 0), V(0.4f, -0.7f, -0.1f), to + V(0, 0.1f, 0), V(0, 1, 0));
                case "duo_amour_b":
                    return To_(chest + heart, V(s * 0.5f, -0.5f, -0.25f), V(-s, 0.5f, 0), V(0, 0, -1));
                case "duo_danse_a":
                case "duo_danse_b":
                    // Main dans la main, de chaque côté.
                    bool lead = Gesture == "duo_danse_a";
                    float swing = Mathf.Sin(GestureT / GestureLength * 12 * Mathf.PI) * 0.03f * (lead ? s : -s);
                    return To_(new Vector3(o.x, 0, o.z) * 0.5f + left * (s * 0.24f) - to * 0.05f + V(0, (Tall + OtherTall) * 0.325f + swing + (lead ? -0.018f : 0.018f), 0), out_, to + V(0, 0.15f, 0), V(0, lead ? 1 : -1, 0));
            }
            return null;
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
