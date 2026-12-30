using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Yam
{
    /// Souplesse des cheveux et des tissus : simulation VRM Spring Bone, dans les axes de la v0.5.
    /// Réglée sur 60 pas par seconde, puis corrigée pour garder la même tenue quelle que soit la fréquence d'affichage.
    public class Ressorts
    {
        const float Leaf = 0.07f;
        static readonly int[] None = new int[0];

        class Os { public int Bone, Up; public Vector3 Axis, Tail, Before; public float Len, Radius, Stiff, Gravity, Drag; public Vector3 Dir; }
        class Corde { public List<Os> List = new List<Os>(); public int[] Hits; public bool Back, Loose, Queue, Skirt; } // Loose : mèche dont l'attache flotte plus bas que la tête

        readonly Corps _body;
        readonly List<Corde> _ropes = new List<Corde>();
        readonly List<Vrm.Obstacle> _walls;
        readonly (Vector3 a, Vector3 b, float r)[] _at;
        float _last = 1 / 60f;
        bool _fresh = true;
        public int Count => _ropes.Count;

        public Ressorts(Corps body, List<Vrm.Chaine> chains, List<Vrm.Obstacle> walls)
        {
            _body = body;
            _walls = walls;
            _at = new (Vector3, Vector3, float)[walls.Count];
            var taken = new HashSet<int>();
            foreach (var s in chains)
            {
                if (s.Joints.Count == 0) continue;
                if (!s.Tree)
                {
                    var bones = new List<int>();
                    foreach (var j in s.Joints)
                    {
                        int b = body.Find(j.Node);
                        if (b < 0 || taken.Contains(b) || bones.Count > 0 && !Below(b, bones[bones.Count - 1])) break;
                        bones.Add(b);
                    }
                    if (bones.Count < 2) continue;
                    Add(bones, s, false, taken);
                    continue;
                }
                var todo = new Queue<int>();
                int root = body.Find(s.Joints[0].Node);
                if (root >= 0) todo.Enqueue(root);
                while (todo.Count > 0)
                {
                    var bones = Longest(todo.Dequeue(), taken);
                    if (bones.Count == 0) continue;
                    Add(bones, s, true, taken);
                    foreach (int b in bones) foreach (int c in body.Kids[b]) if (!taken.Contains(c)) todo.Enqueue(c);
                }
            }
        }

        bool Below(int bone, int up)
        {
            while (bone >= 0) if ((bone = _body.Up[bone]) == up) return true;
            return false;
        }

        List<int> Longest(int bone, HashSet<int> taken)
        {
            if (taken.Contains(bone)) return new List<int>();
            var best = new List<int>();
            foreach (int c in _body.Kids[bone])
            {
                var p = Longest(c, taken);
                if (p.Count > best.Count) best = p;
            }
            best.Insert(0, bone);
            return best;
        }

        void Add(List<int> bones, Vrm.Chaine s, bool leaf, HashSet<int> taken)
        {
            var c = new Corde { Hits = s.Colliders.Where(k => k >= 0 && k < _walls.Count && _body.Find(_walls[k].Node) >= 0).ToArray() };
            for (int i = 0; i < bones.Count; i++)
            {
                taken.Add(bones[i]);
                if (i == bones.Count - 1 && !leaf) break;
                var j = s.Joints[s.Tree ? 0 : i];
                // Bout de la chaîne : un petit segment prolonge le dernier os.
                var to = i + 1 < bones.Count ? _body.RestLocal(bones[i + 1]).p : (_body.RestLocal(bones[i]).p.sqrMagnitude > 1e-8f ? Quaternion.Inverse(_body.RestLocal(bones[i]).q) * _body.RestLocal(bones[i]).p.normalized : Vector3.down) * Leaf;
                if (to.magnitude < 0.0005f) continue;
                c.List.Add(new Os { Bone = bones[i], Up = _body.Up[bones[i]], Axis = to.normalized, Len = to.magnitude, Radius = j.Radius, Stiff = j.Stiffness, Gravity = j.Gravity, Drag = j.Drag, Dir = j.Dir.sqrMagnitude > 1e-6f ? _body.Turn * j.Dir.normalized : Vector3.down });
            }
            if (c.List.Count == 0) return;
            var rootName = _body.BoneName(bones[0]).ToLowerInvariant();
            c.Skirt = rootName.Contains("skirt") || rootName.Contains("coat") || rootName.Contains("dress") || rootName.Contains("cloak") || rootName.Contains("robe");
            _ropes.Add(c);
            // Cheveux de l'arrière de la tête : les seuls à rencontrer le dossier d'un fauteuil.
            int hips = _body.Index("Hips");
            if (hips >= 0 && _body.Up[bones[0]] == hips)
            {
                // Queue : une longue chaîne qui part loin derrière le bassin. Les pans de vêtement, plus courts, restent souples.
                float far = bones.Min(b => _body.RestSpot(b).z) - _body.RestSpot(hips).z;
                c.Queue = far < -0.2f && c.List.Sum(o => o.Len) * _body.Unit > 0.35f;
                return;
            }
            int head = _body.Bone("Head") == null ? -1 : _body.Index("Head");
            if (head < 0 || !Below(bones[0], head) && bones[0] != head) return;
            Vector3 h = _body.RestSpot(head), root = _body.RestSpot(bones[0]);
            var end = c.List[c.List.Count - 1];
            var tip = _body.RestSpot(end.Bone, end.Axis * end.Len);
            c.Back = tip.z < h.z - 0.02f && tip.y < h.y + 0.05f;
            c.Loose = c.Back && _body.Up[bones[0]] == head && root.y < h.y - 0.12f;
            if (c.Back) _reach = Mathf.Max(_reach, h.y - tip.y + 0.04f);
        }

        Appui _back;
        bool _behind;
        float _reach, _again, _seatTop;
        public bool Behind => _back != null && _behind;

        /// Appui contre lequel on est assis, ou null. Les cheveux très longs passent par-dessus un dossier bas et fin ; les autres restent devant.
        public void Lean(Appui back, float seat)
        {
            _seatTop = seat;
            if (back == _back) return;
            _back = back;
            _fresh = true;
            if (back == null || _reach <= 0) return;
            float head = _body.Spot(_body.Index("Head")).p.y;
            _behind = head - _reach < seat + 0.05f && back.Top < head - 0.12f && back.At(back.Top).back > -0.3f;
            _fresh = true;
            _again = 0.6f;
        }

        /// Dans un fauteuil, la queue contourne la hanche gauche et se pose sur les genoux au lieu de percer le dossier.
        void Curl(Corde c, in Pos world, float unit)
        {
            Vector3 hip = _body.Spot(_body.Index("LeftUpperLeg")).p, knee = _body.Spot(_body.Index("LeftLowerLeg")).p;
            var from = _body.Spot(c.List[0].Up).At(_body.LocalPlace(c.List[0].Bone));
            float side = hip.x + 0.11f, top = Mathf.Max(hip.y, knee.y) + 0.075f;
            Vector3 On(float x, float y, float k) => new Vector3(x, y, Mathf.Lerp(hip.z, knee.z, k));
            var way = new[] { from, On(side * 0.7f, hip.y, -0.25f), On(side, hip.y + 0.02f, 0), On(side, top - 0.03f, 0.22f), On(hip.x, top, 0.38f), On(0, top, 0.48f), On(-hip.x, top, 0.58f), On(-hip.x * 1.3f, top, 0.8f), On(-hip.x * 0.6f, top, 1) };
            Vector3 At(float t)
            {
                int i = Mathf.Min((int)t, way.Length - 2);
                Vector3 a = way[Mathf.Max(i - 1, 0)], b = way[i], d = way[i + 1], e = way[Mathf.Min(i + 2, way.Length - 1)];
                t -= i;
                return 0.5f * (2 * b + (d - a) * t + (2 * a - 5 * b + 4 * d - e) * t * t + (3 * b - a - 3 * d + e) * t * t * t);
            }
            float s = 0;
            foreach (var o in c.List)
            {
                var up = world * _body.Spot(o.Up);
                var q = up.q * _body.RestLocal(o.Bone).q;
                var head = up.At(_body.LocalPlace(o.Bone));
                float len = o.Len * unit;
                while (s < way.Length - 1 && (world.At(At(s)) - head).magnitude < len) s += 0.04f;
                var dir = (world.At(At(s)) - head).normalized;
                o.Tail = o.Before = head + dir * len;
                _body.SetLocal(o.Bone, Quaternion.Inverse(up.q) * Quaternion.FromToRotation(q * o.Axis, dir) * q);
            }
        }

        /// Repousse un point des cheveux hors du dossier. `p` est dans le repère du corps.
        bool Out(ref Vector3 p, float r)
        {
            if (Mathf.Abs(p.x) > _back.Half + (_behind ? 0.12f : 0.08f)) return false;
            var (front, back) = _back.At(p.y);
            var was = p;
            if (_behind)
            {
                // Au-dessus du bord, les cheveux glissent en pente vers l'arrière.
                float most = back - r - 0.03f + Mathf.Max(0, p.y - _back.Top) * 1.6f;
                if (p.y < _back.Top + 0.14f && p.z > most) p.z = most;
            }
            else if (p.y < _back.Top + 0.02f)
                p.z = Mathf.Max(p.z, front + r + Mathf.Lerp(0.12f, 0.04f, Mathf.InverseLerp(0.8f, 0.95f, p.y))) /* mèches épaisses en bas du dos */;
            return p != was;
        }

        /// À appeler après un déplacement instantané, pour que cheveux et tissus ne soient pas projetés.
        public void Reset() => _fresh = true;

        /// `world` place le corps dans le monde. Les rotations calculées sont écrites dans la pose du corps.
        public void Step(float delta, in Pos world, bool calm)
        {
            if (delta <= 0 && !_fresh) return;
            // Les bras ont fini de prendre place : les cheveux qu'ils ont accrochés au passage retombent.
            if (_again > 0 && (_again -= delta) <= 0) _fresh = true;
            float unit = world.s * _body.Unit;
            for (int i = 0; i < _walls.Count; i++)
            {
                int b = _body.Find(_walls[i].Node);
                if (b < 0) continue;
                var g = world * _body.Spot(b);
                _at[i] = (g.At(_walls[i].Offset), g.At(_walls[i].Tail), _walls[i].Radius * unit);
            }
            delta = Mathf.Clamp(delta, 0.0005f, 0.05f);
            int steps = Mathf.CeilToInt(delta * 45);
            float h = delta / steps;
            foreach (var c in _ropes)
                if (c.Queue && _back != null) Curl(c, world, unit);
                else Rope(c, steps, h, world, unit);
            _last = h;
            _fresh = false;
        }

        void Rope(Corde c, int steps, float h, in Pos world, float unit)
        {
            float push = h * h * 60 * unit;
            var back = world.Inverse;
            // Entre le dos et le dossier, seul le dossier guide les cheveux : les hanches les plieraient vers l'arrière.
            bool squeezed = _back != null && c.Back && !_behind;
            if (c.Loose)
            {
                var o = c.List[0];
                var up = world * _body.Spot(o.Up);
                var spot = _body.RestLocal(o.Bone).p;
                var p = back.At(up.At(spot));
                if (_back != null && Out(ref p, 0)) spot = up.Inverse.At(world.At(p));
                _body.SetPlace(o.Bone, spot);
            }
            for (int k = 0; k < steps; k++)
            {
                float keep = k == 0 ? h / _last : 1;
                foreach (var o in c.List)
                {
                    var up = world * _body.Spot(o.Up);
                    var rest = _body.RestLocal(o.Bone);
                    var q = up.q * rest.q;
                    var head = up.At(_body.LocalPlace(o.Bone));
                    float len = o.Len * unit;
                    if (_fresh) o.Tail = o.Before = head + q * o.Axis * len;
                    else
                    {
                        float drag = _back != null && c.Skirt ? Mathf.Max(o.Drag, 0.25f) : o.Drag;
                        float grav = _back != null && c.Skirt ? Mathf.Max(o.Gravity, 0.45f) : o.Gravity;
                        var gdir = o.Gravity > 0.01f ? o.Dir : Vector3.down;
                        var next = o.Tail + (o.Tail - o.Before) * (Mathf.Pow(1 - drag, h * 60) * keep) + q * o.Axis * (o.Stiff * push) + gdir * (grav * push);
                        next = head + (next - head).normalized * len;
                        float r = o.Radius * unit;
                        foreach (int n0 in squeezed ? None : c.Hits)
                        {
                            var w = _at[n0];
                            var line = w.b - w.a;
                            float n = line.sqrMagnitude;
                            var near = n < 1e-10f ? w.a : w.a + line * Mathf.Clamp01(Vector3.Dot(next - w.a, line) / n);
                            var d = next - near;
                            float gap = w.r + r;
                            if (d.sqrMagnitude < gap * gap && d.sqrMagnitude > 1e-12f) next = head + (near + d.normalized * gap - head).normalized * len;
                        }
                        // Assis, un pan de jupe/manteau ne traverse ni le dossier ni l'assise et ne se retourne jamais vers les épaules.
                        if (_back != null && c.Skirt)
                        {
                            if (next.y > head.y + len * 0.12f)
                            {
                                var flat = next - head;
                                flat.y = len * 0.12f;
                                if (flat.sqrMagnitude > 1e-8f) next = head + flat.normalized * len;
                            }
                            var ps = back.At(next);
                            bool moved = false;
                            if (Mathf.Abs(ps.x) <= _back.Half + 0.06f && ps.y < _back.Top + 0.02f)
                            {
                                float minZ = _back.At(ps.y).front + 0.02f;
                                if (ps.z < minZ) { ps.z = minZ; moved = true; }
                            }
                            if (Mathf.Abs(ps.x) <= _back.Half + 0.08f && ps.z > _back.At(_seatTop).front - 0.05f && ps.z < 0.28f && ps.y < _seatTop + 0.01f)
                            {
                                ps.y = _seatTop + 0.01f;
                                moved = true;
                            }
                            if (moved) next = head + (world.At(ps) - head).normalized * len;
                        }
                        bool held = false;
                        if (_back != null && c.Back)
                            for (int n = 0; n < 4; n++)
                            {
                                var p = back.At(next);
                                if (!Out(ref p, Mathf.Min(r, 0.03f))) break;
                                held = true;
                                next = head + (world.At(p) - head).normalized * len;
                            }
                        o.Before = held ? Vector3.Lerp(o.Tail, next, 0.7f) : o.Tail;
                        o.Tail = next;
                    }
                    var dir = (o.Tail - head).normalized;
                    if (dir == Vector3.zero) dir = q * o.Axis;
                    var g = Quaternion.FromToRotation(q * o.Axis, dir) * q;
                    _body.SetLocal(o.Bone, Quaternion.Inverse(up.q) * g);
                }
            }
        }
    }

    /// Expressions, clignement, bouche et regard d'un modèle.
    public class Visage
    {
        static readonly string[] Mouth = { "aa", "ih", "ou", "ee", "oh" };
        class Etat { public Vrm.Expression Exp; public List<(SkinnedMeshRenderer r, int shape, float w)> Shapes = new List<(SkinnedMeshRenderer, int, float)>(); public List<(Material m, string p, Color from, Color to)> Colors = new List<(Material, string, Color, Color)>(); }

        public string Mood = "";
        public bool Closed; // yeux fermés durablement (sommeil)
        public float Talk; // secondes de parole restantes
        readonly Dictionary<string, Etat> _known = new Dictionary<string, Etat>();
        readonly Dictionary<string, List<(SkinnedMeshRenderer r, int shape)>> _byName = new Dictionary<string, List<(SkinnedMeshRenderer, int)>>();
        readonly Dictionary<string, float> _base = new Dictionary<string, float>();
        readonly Dictionary<string, float> _now = new Dictionary<string, float>(), _want = new Dictionary<string, float>();
        readonly Dictionary<(SkinnedMeshRenderer, int), float> _set = new Dictionary<(SkinnedMeshRenderer, int), float>(), _sum = new Dictionary<(SkinnedMeshRenderer, int), float>();
        readonly Clignement _blink = new Clignement();
        float _t;

        public bool Has(string n) => _known.TryGetValue(n, out var e) && (e.Shapes.Count > 0 || e.Colors.Count > 0);
        public float Weight(string n) => _now.TryGetValue(n, out float w) ? w : 0;
        public IReadOnlyDictionary<string, float> BaseShapes => _base;

        public void SetBaseShapes(Obj shapes)
        {
            _base.Clear();
            if (shapes == null) return;
            foreach (var kv in shapes)
            {
                if (!_byName.ContainsKey(kv.Key)) continue;
                float v = Mathf.Clamp01((float)Obj.Num(kv.Value));
                if (v > 0.001f) _base[kv.Key] = v;
            }
        }

        /// `paint` : les couleurs changées par une expression partent des matériaux portés par cet avatar.
        public void Setup(Vrm data, List<(Nappe s, SkinnedMeshRenderer r)> list)
        {
            _known.Clear();
            _byName.Clear();
            _set.Clear();
            foreach (var (s, r) in list)
                for (int k = 0; k < s.Morphs.Count; k++)
                {
                    int idx = s.Morphs[k].index;
                    var nm = s.MorphNames.TryGetValue(idx, out var got) && got != "" ? got : "f" + idx;
                    if (!_byName.TryGetValue(nm, out var dst)) _byName[nm] = dst = new List<(SkinnedMeshRenderer, int)>();
                    dst.Add((r, k));
                }
            foreach (var x in data.Expressions)
            {
                var e = new Etat { Exp = x.Value };
                foreach (var b in x.Value.Binds)
                    foreach (var (s, r) in list)
                        if ((b.Node >= 0 && b.Node == s.Node || b.Mesh >= 0 && b.Mesh == s.MeshId) && s.Local(b.Index) is int k && k >= 0) e.Shapes.Add((r, k, b.Weight));
                foreach (var c in x.Value.Colors)
                    foreach (var (s, r) in list)
                        if (s.Mat == c.Material && r.sharedMaterial != null && r.sharedMaterial.HasProperty(c.Param)) e.Colors.Add((r.sharedMaterial, c.Param, r.sharedMaterial.GetColor(c.Param), c.Value));
                _known[x.Key] = e;
            }
        }

        public void Step(float delta, Vector2 gaze)
        {
            _t += delta;
            Talk = Mathf.Max(0, Talk - delta);
            _want.Clear();
            if (Mood != "")
            {
                // Un modèle sans « surpris » ou « détendu » garde une réaction lisible.
                var by = Mood == "surprised" ? "oh" : Mood == "relaxed" ? "happy" : Mood == "happy" ? "relaxed" : "";
                if (!Has(Mood) && by != "" && Has(by)) _want[by] = 0.7f;
                else _want[Mood] = 1;
            }
            if (Talk > 0)
            {
                int i = (int)(_t * 5);
                _want[Mouth[(i * 7 + i / 3) % 5]] = 0.55f + 0.25f * Mathf.Sin(_t * 9);
            }
            foreach (var n in _want.Keys) if (!_now.ContainsKey(n)) _now[n] = 0;
            float free = 1, mouth = 1;
            foreach (var n in _now.Keys.ToArray())
            {
                if (n == "blink" || n.StartsWith("look")) continue;
                bool lips = System.Array.IndexOf(Mouth, n) >= 0;
                float goal = _want.TryGetValue(n, out float w) ? w : 0, v = Mathf.Lerp(_now[n], goal, 1 - Mathf.Exp(-delta * (lips ? 16 : 8)));
                _now[n] = v < 0.002f && goal <= 0 ? 0 : v;
                if (!_known.TryGetValue(n, out var e)) continue;
                if (e.Exp.BlockBlink) free -= _now[n];
                if (e.Exp.BlockMouth && !lips) mouth -= _now[n];
            }
            _now["blink"] = Closed ? 1 : _blink.Step(delta) * Mathf.Clamp01(free);
            _now["lookLeft"] = Mathf.Max(gaze.x, 0);
            _now["lookRight"] = Mathf.Max(-gaze.x, 0);
            _now["lookDown"] = Mathf.Max(gaze.y, 0);
            _now["lookUp"] = Mathf.Max(-gaze.y, 0);
            _sum.Clear();
            foreach (var kv in _base)
                if (_byName.TryGetValue(kv.Key, out var targets))
                    foreach (var (r, sh) in targets)
                        _sum[(r, sh)] = (_sum.TryGetValue((r, sh), out float cur) ? cur : 0) + kv.Value;
            foreach (var x in _now)
            {
                if (!_known.TryGetValue(x.Key, out var e)) continue;
                float w = Mathf.Clamp01(x.Value) * (System.Array.IndexOf(Mouth, x.Key) >= 0 ? Mathf.Clamp01(mouth) : 1);
                if (e.Exp.Binary) w = w > 0.5f ? 1 : 0;
                foreach (var b in e.Shapes) _sum[(b.r, b.shape)] = (_sum.TryGetValue((b.r, b.shape), out float s) ? s : 0) + b.w * w;
                foreach (var c in e.Colors) if (c.m != null) c.m.SetColor(c.p, Color.Lerp(c.from, c.to, w));
            }
            foreach (var k in _set.Keys.ToArray())
                if (_set[k] > 0 && !_sum.ContainsKey(k)) _sum[k] = 0;
            foreach (var x in _sum)
            {
                float v = Mathf.Clamp01(x.Value);
                if (_set.TryGetValue(x.Key, out float was) && Mathf.Approximately(was, v)) continue;
                _set[x.Key] = v;
                if (x.Key.Item1 != null) x.Key.Item1.SetBlendShapeWeight(x.Key.Item2, v * 100);
            }
        }
    }
}
