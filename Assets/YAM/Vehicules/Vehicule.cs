using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Yam
{
    /// Un véhicule en ville. Le mien est simulé (adhérence, freinage, chocs) ; ceux des autres suivent les
    /// positions validées par l'autorité. À l'arrêt, il est figé et sert d'obstacle.
    public class Vehicule : MonoBehaviour
    {
        const float Braking = 13, BackTop = 4.5f, Send = 0.09f, Grip = 2.6f, Gravity = 9.8f, Shut = 0.7f;
        public const float Fast = 1 / 120f, Slow = 1 / 50f; // pas de la physique au volant, et le reste du temps

        /// Masse, braquage à l'arrêt et lancé, vitesse où il se resserre, roulis.
        struct Feel { public float Mass, Lock, Fast, At, Roll; }
        static readonly Dictionary<string, Feel> Feels = new Dictionary<string, Feel>
        {
            ["car"] = new Feel { Mass = 1400, Lock = 0.62f, Fast = 0.085f, At = 20, Roll = 0.06f },
            ["bike"] = new Feel { Mass = 260, Lock = 0.5f, Fast = 0.05f, At = 20 },
            ["chair"] = new Feel { Mass = 150, Lock = 0.62f, Fast = 0.2f, At = 5 },
            ["bus"] = new Feel { Mass = 7000, Lock = 0.85f, Fast = 0.11f, At = 14, Roll = 0.03f },
        };

        public Obj Data { get; private set; }
        public ModeleAuto M { get; private set; }
        public Carrosserie Look { get; private set; }
        public bool Mine { get; private set; }
        public bool Driving { get; private set; }
        public bool Guarding { get; private set; } // freinage automatique devant un passant
        public bool Sending { get; private set; }
        public float Speed { get; private set; } // vers l'avant, en cases par seconde
        public float Steering { get; private set; } // radians, positif à gauche
        public float Top { get; private set; }
        public string Id => Data.S("car");
        public bool On => Data.B("on");

        // Commandes, écrites par le poste de conduite. Steer : -1 à gauche, 1 à droite. Cruise : allure à tenir, ou -1.
        public float Steer, Gas, Stop, Cruise = -1;
        public bool Back;

        MondeVue _view;
        Rigidbody _rb;
        Transform _frame; // tout ce qui se voit : penche avec la moto et rebondit après un choc
        Feel _feel;
        float _pull, _base, _k2; // empattement, et inertie rapportée à la masse
        float _pace, _turn, _path, _heading, _sendT, _still, _wobble, _touchT, _shockT = -1, _hitWait, _open, _parked, _unfold, _roll, _pitch, _accel;
        Vector3 _target, _was, _shock;
        Vector4 _glow, _dents;
        bool _turned, _kept, _braking;
        Material _halo;
        MeshRenderer _pool, _ramp;
        readonly List<Light> _beams = new List<Light>();
        Fumee _trail;

        // --- Repères --------------------------------------------------------------------------------

        static double Heading(Vector3 forward) => Math.Atan2(-forward.x, forward.z);
        /// Place et cap affichés, en cases et en radians.
        public Vector2 At => new Vector2(-transform.position.x, transform.position.z);
        public double Angle => Heading(transform.forward);
        /// Le véhicule tel que les règles le voient, là où il est affiché.
        public Obj Here => new Obj { ["car"] = Id, ["x"] = (double)At.x, ["y"] = (double)At.y, ["a"] = Angle };
        public Transform Frame => _frame;
        public Vector3 Velocity => _rb.isKinematic ? Vector3.zero : _rb.linearVelocity;

        // --- Construction ----------------------------------------------------------------------------

        public static Vehicule Make(Obj d, bool mine, MondeVue view)
        {
            var go = new GameObject("Véhicule de " + d.S("name")) { layer = Couche.Car };
            go.transform.SetParent(view.transform, false);
            var v = go.AddComponent<Vehicule>();
            v.Mine = mine;
            v._view = view;
            v.Data = d;
            v.Build();
            return v;
        }

        void Build()
        {
            var def = Voitures.All.O(Id);
            Top = (float)def.F("top");
            _pull = (float)def.F("pull");
            M = ModeleAuto.Get(Id);
            if (Mine && !Data.B("test") && M.Kind == "car" && Reglages.S("car_model") != "") M = ModeleAuto.Own(Reglages.S("car_model")) ?? M;
            _feel = Feels[M.Kind];
            _frame = new GameObject("Cadre").transform;
            _frame.SetParent(transform, false);
            Look = Carrosserie.Make(_frame, M, Couche.Car);
            var s = M.Size;
            float wide = M.Kind == "bike" || M.Kind == "chair" ? 0.5f : Mathf.Min(s.x, M.Kind == "bus" ? 2.3f : 2) * 0.94f;
            Box(new Vector3(wide, s.y * 0.42f, s.z * 0.97f), new Vector3(0, s.y * 0.41f, 0));
            Box(new Vector3(wide * 0.8f, s.y * 0.42f, s.z * 0.5f), new Vector3(0, s.y * 0.76f, -s.z * 0.04f));
            float front = s.z * 0.3f, rear = -front;
            var axles = M.Mounts.Length > 0 ? M.Mounts : M.Hubs;
            if (axles.Length > 0) (front, rear) = (axles.Max(h => h.z), axles.Min(h => h.z));
            _base = Mathf.Max(front - rear, 0.4f);
            _k2 = (s.z * s.z + wide * wide) / 12;
            _rb = gameObject.AddComponent<Rigidbody>();
            _rb.mass = _feel.Mass;
            _rb.useGravity = false;
            _rb.linearDamping = _rb.angularDamping = 0;
            _rb.constraints = RigidbodyConstraints.FreezePositionY | RigidbodyConstraints.FreezeRotationX | RigidbodyConstraints.FreezeRotationZ;
            _rb.maxAngularVelocity = 8;
            _rb.sleepThreshold = 0;
            _rb.isKinematic = true;
            Beams();
            _halo = Neon.Pool();
            Neon.Floor(transform, _halo, new Vector2(Mathf.Min(s.x, 2.4f) + 0.9f, s.z + 0.9f));
            _pool = transform.Find("Halo").GetComponent<MeshRenderer>();
            Ramp();
            Look.Paint(Data.I("paint"));
            Look.Cloth(Data.I("cloth"));
            _open = Data.B("door") ? 1 : 0;
            _dents = Hurt(Data);
            Dents();
            Put(Data);
        }

        static Vector4 Hurt(Obj d) { var l = d.L("hurt"); return l == null || l.Count != 4 ? Vector4.zero : new Vector4((float)Obj.Num(l[0]), (float)Obj.Num(l[1]), (float)Obj.Num(l[2]), (float)Obj.Num(l[3])); }

        static PhysicsMaterial _slick;

        void Box(Vector3 size, Vector3 at)
        {
            if (_slick == null) _slick = new PhysicsMaterial("Tôle") { dynamicFriction = 0.15f, staticFriction = 0.15f, bounciness = 0.12f, frictionCombine = PhysicsMaterialCombine.Minimum, bounceCombine = PhysicsMaterialCombine.Maximum };
            var b = gameObject.AddComponent<BoxCollider>();
            (b.size, b.center, b.sharedMaterial) = (size, at, _slick);
        }

        /// Deux faisceaux pour mon véhicule, un seul, plus court, pour ceux des autres.
        void Beams()
        {
            var from = Mine && M.Lamps.Length == 2 ? M.Lamps : new[] { new Vector3(0, 0.8f, M.Size.z * 0.5f) };
            foreach (var at in from)
            {
                var l = new GameObject("Phare").AddComponent<Light>();
                l.transform.SetParent(_frame, false);
                l.transform.localPosition = Rep.V(at + new Vector3(0, 0.08f, 0.08f));
                l.transform.localRotation = Quaternion.Euler(9, -Mathf.Sign(at.x) * (at.x == 0 ? 0 : 3), 0);
                l.type = LightType.Spot;
                l.range = Mine ? 20 : 11;
                l.spotAngle = 60;
                l.innerSpotAngle = 24;
                l.color = Catalogue.Col("fff0d2");
                l.shadows = LightShadows.None;
                l.enabled = false;
                _beams.Add(l);
            }
        }

        async void Ramp()
        {
            if (M.Kind != "bus" && M.Seat?.Chair != true) return;
            var p = ModeleAuto.Get("pieces");
            await p.Load();
            var part = p.Part(M.Kind == "bus" ? "rampe_bus" : "rampe");
            if (this == null || part == null) return;
            _ramp = Formes.Show(transform, "Rampe", part.Mesh, true, new Material(Materiaux.Shader_("YamVehicule")));
            _ramp.enabled = false;
        }

        void OnDestroy()
        {
            if (_halo != null) Destroy(_halo);
            if (_ramp != null) Destroy(_ramp.sharedMaterial);
            if (Driving) Time.fixedDeltaTime = Slow;
        }

        /// Pose le véhicule à l'endroit donné, à l'arrêt.
        void Put(Obj d)
        {
            _target = Rep.V((float)d.F("x"), 0, (float)d.F("y"));
            _heading = (float)d.F("a");
            var q = Rep.Yaw(_heading);
            transform.SetPositionAndRotation(_target, q);
            _rb.position = _target;
            _rb.rotation = q;
            if (!_rb.isKinematic) _rb.linearVelocity = _rb.angularVelocity = Vector3.zero;
            _was = Vector3.zero;
            Speed = _pace = 0;
        }

        /// Nouvel état reçu de l'autorité.
        public void Receive(Obj d)
        {
            // Réparé : les bosses ressortent.
            if (Hurt(d) == Vector4.zero && _dents != Vector4.zero) { _wobble = 1; Sons.Play("repair"); }
            bool dress = d.I("paint") != Data.I("paint") || d.I("cloth") != Data.I("cloth");
            Data = d;
            if (dress) { Look.Paint(d.I("paint")); Look.Cloth(d.I("cloth")); }
            if (Driving) return;
            if (Mine || !d.B("on")) { Put(d); return; }
            _target = Rep.V((float)d.F("x"), 0, (float)d.F("y"));
            _heading = (float)d.F("a");
            if (Vector3.Distance(transform.position, _target) > 8) Put(d);
            Speed = (float)d.F("v");
        }

        public void Begin()
        {
            Driving = true;
            Data["on"] = Data["out"] = true;
            Steer = Gas = Stop = Steering = 0;
            Back = false;
            Cruise = -1;
            _rb.isKinematic = false;
            _rb.interpolation = RigidbodyInterpolation.Interpolate;
            _rb.linearVelocity = _rb.angularVelocity = _was = Vector3.zero;
            _shockT = -1;
            _hitWait = 0.6f;
            Time.fixedDeltaTime = Fast;
        }

        public void End()
        {
            if (!Driving) return;
            Driving = Guarding = _braking = false;
            Data["on"] = false;
            _rb.linearVelocity = _rb.angularVelocity = Vector3.zero;
            _rb.interpolation = RigidbodyInterpolation.None;
            _rb.isKinematic = true;
            Steering = 0;
            Data["x"] = (double)-_rb.position.x;
            Data["y"] = (double)_rb.position.z;
            Data["a"] = Heading(_rb.rotation * Vector3.forward);
            Put(Data);
            Time.fixedDeltaTime = Slow;
        }

        // --- Conduite ----------------------------------------------------------------------------------

        void FixedUpdate()
        {
            if (!Driving) return;
            float dt = Time.fixedDeltaTime;
            var q = _rb.rotation;
            Vector3 ahead = q * Vector3.forward, right = q * Vector3.right, v = _rb.linearVelocity;
            Shock(dt, v);
            float u = Vector3.Dot(v, ahead), side = Vector3.Dot(v, right), spin = _rb.angularVelocity.y;
            Speed = u;
            float way = Back ? -1 : 1, limit = Back ? BackTop : Top, push = Gas, slow = Stop;
            Guarding = Ahead();
            if (Cruise >= 0 && Gas <= 0 && Stop <= 0)
            {
                float gap = Mathf.Min(Cruise, limit) - u * way;
                push = Mathf.Clamp01(gap * 0.6f);
                slow = Mathf.Clamp(-gap * 0.25f - 0.1f, 0, 0.5f);
            }
            if (Guarding) (push, slow) = (0, 1);
            if (M.Kind == "bus" && Doors(dt, push > 0.05f || Cruise > 0)) (push, slow) = (0, 1);
            // Frein gardé après l'arrêt : on recule doucement.
            _still = Stop <= 0 ? 0 : Mathf.Abs(u) < 0.4f || _still > 0.35f ? _still + dt : _still;
            if (Stop > 0 && _still > 0.35f && !Guarding && !(M.Kind == "bus" && (Data.B("door") || _open > 0.02f))) (way, limit, push, slow) = (-1, BackTop, 0.7f, 0);
            // On ne passe pas la marche arrière en roulant vers l'avant, et inversement.
            if (push > 0 && u * way < -0.5f) (push, slow) = (0, 1);
            _braking = slow > 0.05f;
            float speed = Mathf.Abs(u), before = u;
            u += way * _pull * push * Mathf.Clamp01(1 - Mathf.Pow(speed / limit, 3)) * dt;
            // Freinage calculé sur la vitesse : même distance d'arrêt quelle que soit la cadence.
            float drag = (slow * Braking + (push <= 0 ? 0.7f : 0)) * dt;
            if (push <= 0 && speed < 0.35f) drag += 14 * speed * dt; // frein de stationnement
            u = Mathf.MoveTowards(u, 0, drag);
            _accel = Mathf.Lerp(_accel, (u - before) / dt, 1 - Mathf.Exp(-dt * 10));
            float at = Mathf.Clamp01(speed / _feel.At);
            float most = Mathf.Lerp(_feel.Lock, _feel.Fast, Mathf.Pow(Mathf.SmoothStep(0, 1, at), 0.6f));
            Steering = Mathf.MoveTowards(Steering, -Mathf.Clamp(Steer, -1, 1) * most, dt * Mathf.Lerp(2.4f, 0.9f, at));
            Tyres(ref u, ref side, ref spin, dt);
            _was = ahead * u + right * side;
            _rb.linearVelocity = _was;
            _rb.angularVelocity = new Vector3(0, spin, 0);
            if ((_sendT -= dt) > 0) return;
            _sendT = Send;
            Tell();
        }

        /// Deux essieux qui refusent de glisser de côté, dans la limite de l'adhérence.
        void Tyres(ref float u, ref float side, ref float spin, float dt)
        {
            float half = _base * 0.5f, cos = Mathf.Cos(Steering), sin = Mathf.Sin(-Steering), most = Grip * Gravity * 0.5f * dt, jf = 0, jr = 0;
            float mf = 1 / (1 + half * half * cos * cos / _k2), mr = 1 / (1 + half * half / _k2);
            for (int i = 0; i < 6; i++)
            {
                float slip = -u * sin + (side + spin * half) * cos, j = Mathf.Clamp(jf - slip * mf, -most, most), d = j - jf;
                jf = j;
                u -= sin * d;
                side += cos * d;
                spin += cos * half * d / _k2;
                slip = side - spin * half;
                j = Mathf.Clamp(jr - slip * mr, -most, most);
                d = j - jr;
                jr = j;
                side += d;
                spin -= half * d / _k2;
            }
        }

        /// Passant dans la trajectoire : distance d'arrêt, plus une marge.
        bool Ahead()
        {
            if (Mathf.Abs(Speed) < 0.2f && Gas <= 0 && Cruise <= 0 && Stop <= 0) return false;
            float way = Mathf.Abs(Speed) > 0.3f ? Mathf.Sign(Speed) : Back || Stop > 0 ? -1 : 1;
            float reach = Speed * Speed / (2 * Braking * 0.85f) + Mathf.Abs(Speed) * 0.12f + 0.75f;
            foreach (var a in _view.People.Values)
            {
                if (a.IsMe || a.State == "drive" || a.State == "bus") continue;
                var p = Quaternion.Inverse(_rb.rotation) * (a.transform.position - _rb.position);
                float bend = Mathf.Tan(Steering) * p.z * p.z * 0.5f / _base; // la trajectoire suit les roues
                if (Mathf.Abs(p.x + bend) >= M.Size.x * 0.42f + 0.35f || p.z * way <= 0 || p.z * way >= M.Size.z * 0.5f + reach) continue;
                if (Mathf.Abs(Speed) > 1)
                {
                    a.Shield();
                    // Un fauteuil roulant ne fait jamais entendre de bruit de choc.
                    if (M.Kind == "chair") Jeu.Contacts?.Brushed(a);
                }
                return true;
            }
            return false;
        }

        async void Tell()
        {
            if (Sending) return;
            Sending = true;
            var res = await Partie.Act("car_move", Pose(Speed), true);
            Sending = false;
            // L'autorité a le dernier mot.
            if (this != null && Driving && res.S("error") == "bad_move" && res.O("data")?.O("car") is Obj c) Put(c);
        }

        Obj Pose(float v) => new Obj { ["x"] = (double)-_rb.position.x, ["y"] = (double)_rb.position.z, ["a"] = Heading(_rb.rotation * Vector3.forward), ["v"] = (double)v };

        /// Dernière position exacte, pour que l'autorité ouvre la portière au bon endroit.
        public async System.Threading.Tasks.Task Last()
        {
            while (Sending) await Awaitable.NextFrameAsync();
            Sending = true;
            await Partie.Act("car_move", Pose(0), true);
            Sending = false;
        }

        // --- Affichage -----------------------------------------------------------------------------------

        void Update()
        {
            float dt = Time.deltaTime;
            if (Driving) (_pace, _turn) = (Speed, Mathf.Lerp(_turn, Steering, 1 - Mathf.Exp(-dt * 18)));
            else if (!Mine && On)
            {
                float k = 1 - Mathf.Exp(-dt * 9);
                _target += Rep.V(Mathf.Sin(_heading), 0, Mathf.Cos(_heading)) * Speed * dt;
                double was = Angle;
                transform.SetPositionAndRotation(Vector3.Lerp(transform.position, _target, k), Quaternion.Slerp(transform.rotation, Rep.Yaw(_heading), k));
                _pace = Mathf.Lerp(_pace, Speed, k);
                // Braquage déduit de la courbe suivie : empattement / rayon du virage.
                float rate = Mathf.DeltaAngle((float)was * Mathf.Rad2Deg, (float)Angle * Mathf.Rad2Deg) * Mathf.Deg2Rad / Mathf.Max(dt, 0.001f);
                _turn = Mathf.Lerp(_turn, Mathf.Clamp(rate * _base / ((_pace < 0 ? -1 : 1) * Mathf.Max(Mathf.Abs(_pace), 2)), -0.55f, 0.55f), k);
            }
            else (_pace, _turn) = (0, Mathf.Lerp(_turn, 0, 1 - Mathf.Exp(-dt * 6)));
            _path = Mathf.Repeat(_path + _pace * dt, 5000);
            Look.Roll(_turn, _path, _pace);
            Look.Detail(Vector3.Distance(_view.Rig.transform.position, transform.position));
            Lean(dt);
            Shine(dt);
            if (M.Kind == "bus") Slide(dt); else Unfold(dt);
            Seats();
        }

        void Seats()
        {
            if (On && _view.People.TryGetValue(Data.S("id"), out var who) && who.State == "drive")
            {
                Look.Stick?.Drive(new Vector2(_turn * 2, Speed / 1.5f), Time.deltaTime);
                who.Ride(M, _frame, _turn, Look, _pace);
            }
            foreach (List<object> e in Data.L("riders") ?? new List<object>())
                if (_view.People.TryGetValue((string)e[0], out var p) && p.State == "bus" && Obj.Int(e[1]) >= 0 && Obj.Int(e[1]) < M.Places.Length) p.TakePlace(M.Places[Obj.Int(e[1])], _frame);
        }

        /// La moto penche vers l'intérieur du virage. La caisse tangue un peu, et après un choc elle s'écrase et
        /// rebondit comme du caoutchouc. En mode calme, elle ne bouge pas.
        void Lean(float dt)
        {
            float tilt = 0, k = 1 - Mathf.Exp(-dt * 7);
            if (M.Kind == "bike") tilt = On ? Mathf.Clamp(Mathf.Atan(_pace * Mathf.Abs(_pace) * Mathf.Tan(_turn) / _base / 9.8f * 1.16f), -0.75f, 0.75f) : 0.12f; // garée sur sa béquille
            var z = Mathf.LerpAngle(_frame.localEulerAngles.z, tilt * Mathf.Rad2Deg, k);
            _wobble = Mathf.MoveTowards(_wobble, 0, dt * 1.4f);
            bool calm = Reglages.Calm;
            float wave = calm ? 0 : Mathf.Sin(_wobble * 16) * _wobble * _wobble * 0.09f;
            _frame.localRotation = Quaternion.Euler(0, 0, z);
            _frame.localScale = new Vector3(1 + wave * 0.6f, 1 - wave, 1 + wave * 0.6f);
            bool still = calm || M.Kind == "bike" || M.Kind == "chair" || !Driving;
            _pitch = Mathf.Lerp(_pitch, still ? 0 : Mathf.Clamp(-_accel * 0.11f, -1.3f, 1.3f), k);
            _roll = Mathf.Lerp(_roll, still ? 0 : Mathf.Clamp(-_pace * _pace * Mathf.Tan(_turn) / _base * _feel.Roll * 3, -2.2f, 2.2f), k);
            Look.Hull.localRotation = Quaternion.Euler(_pitch, 0, _roll);
            var goal = Hurt(Data);
            if (goal == _dents) return;
            for (int i = 0; i < 4; i++) _dents[i] = calm ? goal[i] : Mathf.MoveTowards(_dents[i], goal[i], dt * 5);
            Dents();
        }

        void Dents()
        {
            Look.Hurt(_dents, Data.I("lost"));
            bool bad = Mathf.Max(_dents.x, _dents.y) > 0.7f;
            if (bad && _trail == null) _trail = Fumee.Make(transform, Rep.V(0, M.Size.y * 0.62f, M.Size.z * (_dents.x >= _dents.y ? 0.34f : -0.4f)), true);
            else if (!bad && _trail != null) { Destroy(_trail.gameObject); _trail = null; }
        }

        /// Battement des clignotants : une onde douce de trois quarts de battement par seconde, jamais un éclair.
        /// En mode calme, la lumière reste fixe.
        public static float Pulse() => Reglages.Calm ? 0.8f : 0.5f - 0.5f * Mathf.Cos((float)(Partie.Now % 4) * 0.75f * 2 * Mathf.PI);

        /// Phares allumés ? 0 : tout seuls la nuit, 1 : oui, 2 : non.
        public static bool Lit(Obj d) => d.B("on") && (d.I("beam") == 1 || d.I("beam") == 0 && Lieu.Dusk > 0.55f);

        void Shine(float dt)
        {
            bool slowing = Driving ? Stop > 0 || Guarding || _braking || Data.B("door") : On && Math.Abs(Data.F("v")) < 0.05;
            var want = new Vector4(Lit(Data) ? 1 : 0, On ? 1 : 0, slowing ? 1 : 0, On && (_pace < -0.25f || Driving && Back) ? 1 : 0);
            for (int i = 0; i < 4; i++) _glow[i] = Mathf.MoveTowards(_glow[i], want[i], dt * 4);
            int side = On ? Data.I("blink") : 0;
            float beat = Pulse();
            var neon = Voitures.Glow(Data.I("light"), Reglages.Calm ? 0 : Data.I("glow"), Time.timeAsDouble);
            _pool.enabled = neon != Color.black;
            _halo.SetColor("_Neon", neon * (On || Mine ? 1 : 0.5f));
            Look.Shine(_glow, new Vector2((side & 1) != 0 ? beat : 0, (side & 2) != 0 ? beat : 0), neon);
            foreach (var l in _beams)
            {
                l.enabled = _glow.x > 0.01f;
                l.intensity = _glow.x * 30 * (M.Kind == "chair" ? 0.45f : 1);
            }
            // Le clignotant s'arrête de lui-même une fois le virage terminé.
            if (!Driving || side != 1 && side != 2) { _turned = false; return; }
            float way = side == 1 ? _turn : -_turn;
            if (way > 0.16f) _turned = true;
            else if (_turned && way < 0.05f) { _turned = false; Signal(0); }
        }

        /// side : 0 éteint, 1 gauche, 2 droite, 3 détresse. beam : voir Lit.
        public void Signal(int side, int beam = -1)
        {
            Data["blink"] = side;
            if (beam >= 0) Data["beam"] = beam;
            _ = Partie.Act("car_lights", new Obj { ["beam"] = Data.I("beam"), ["blink"] = side }, true);
        }

        // --- Rampe et portes ---------------------------------------------------------------------------------

        bool RollingUp => _view.People.TryGetValue(Data.S("id"), out var who) && who.Look?.S("chair") != "" && !On && who.State != "drive" && Voitures.Gap(Here, who.Pos + Vector2.one * 0.5f) < 1.8f;
        public bool RampPending => _ramp != null && M.Kind != "bus" && _unfold < 1 && RollingUp;

        /// La rampe se déplie quand une personne en fauteuil arrive à la portière, puis se range.
        void Unfold(float dt)
        {
            if (_ramp == null) return;
            bool near = RollingUp;
            _unfold = near && Reglages.Calm ? 1 : Mathf.MoveTowards(_unfold, near ? 1 : 0, dt * 1.6f);
            _ramp.enabled = _unfold > 0.01f;
            _ramp.transform.localPosition = Rep.V(M.Size.x * 0.47f, 0.27f, M.Seat.At.y);
            _ramp.transform.localRotation = Rep.Q(Quaternion.AngleAxis(Mathf.Lerp(1.45f, -0.42f, Mathf.SmoothStep(0, 1, _unfold)) * Mathf.Rad2Deg, Vector3.forward));
        }

        /// Vrai tant que le bus doit attendre. À l'arrêt, les portes et la rampe s'ouvrent seules ;
        /// dès qu'on veut repartir, elles se referment d'abord.
        bool Doors(float dt, bool leaving)
        {
            bool open = Data.B("door");
            if (leaving)
            {
                _parked = 0;
                _kept = false;
                if (open) Door(false);
            }
            else if (Mathf.Abs(Speed) < 0.12f && !open && !_kept && !Back && Stop <= 0)
            {
                if ((_parked += dt) > 0.7f) { _parked = 0; Door(true); }
            }
            else if (Mathf.Abs(Speed) > 0.5f) _parked = 0;
            return open || _open > 0.02f;
        }

        public void Door(bool open)
        {
            Data["door"] = open;
            _kept = !open;
            _ = Partie.Act("bus_door", new Obj { ["open"] = open }, true);
        }

        public bool DoorsOpen => _open >= 1;

        void Slide(float dt)
        {
            var me = _view.Me;
            bool near = Mine && !On && me != null && me.State == "" && Vector2.Distance(Voitures.Door(Here), me.Pos + Vector2.one * 0.5f) < 2.2f;
            float want = Data.B("door") || near ? 1 : 0;
            if (want != _open && (_open == 0 || _open == 1) && (Mine || me != null && Vector2.Distance(me.Pos, At) < 14)) Sons.Play("door");
            _open = Reglages.Calm ? want : Mathf.MoveTowards(_open, want, dt / Shut);
            Look.Open(_open);
            if (_ramp == null) return;
            _ramp.enabled = _open > 0.3f;
            float r = Calc.Step(0.3f, 1, _open);
            _ramp.transform.localPosition = Rep.V(Mathf.Lerp(0.1f, -1.13f, Mathf.Min(r * 1.6f, 1)), 0.33f, Voitures.DoorAt);
            _ramp.transform.localRotation = Rep.Q(Quaternion.AngleAxis(Mathf.Asin(0.33f / 1.3f) * Mathf.Rad2Deg * Calc.Step(0.6f, 1, r), Vector3.forward));
        }

        // --- Chocs ---------------------------------------------------------------------------------------------

        void OnCollisionEnter(Collision c) => Touch(c);
        void OnCollisionStay(Collision c) => Touch(c);
        void Touch(Collision c) { if (Driving) _touchT = 0.05f; }

        /// Un choc se lit dans la vitesse perdue d'un coup, au contact d'un obstacle. Somme sur sept centièmes de seconde.
        void Shock(float dt, Vector3 v)
        {
            var lost = _was - v;
            lost.y = 0;
            _touchT -= dt;
            _hitWait -= dt;
            if (_touchT > 0 && lost.magnitude > 0.3f)
            {
                if (_shockT < 0) { _shock = Vector3.zero; _shockT = 0.07f; }
                _shock += lost;
            }
            if (_shockT < 0) return;
            _shockT -= dt;
            if (_shockT >= 0 || _shock.magnitude <= 1.8f || _hitWait > 0) return;
            _hitWait = 0.7f;
            Hit(_shock);
        }

        async void Hit(Vector3 shock)
        {
            var d = Quaternion.Inverse(_rb.rotation) * shock; // x vers la droite
            int zone = Mathf.Abs(d.z) >= Mathf.Abs(d.x) * 0.9f ? d.z > 0 ? 0 : 1 : d.x < 0 ? 2 : 3;
            float force = Mathf.Clamp((shock.magnitude - 1.2f) / 11, 0.05f, 1);
            // Une aide à la mobilité ne s'abîme jamais et ne fait aucun bruit de choc.
            if (!Voitures.Dents(Id)) { _wobble = 0.5f; return; }
            // On montre tout de suite, l'autorité confirme et retient les dégâts.
            _view.CrashAt(this, zone, force);
            await Partie.Act("car_hit", new Obj { ["zone"] = zone, ["force"] = (double)force }, true);
        }

        /// Effets d'un choc confirmé, pour tous les véhicules en vue.
        public void Crash(Obj d)
        {
            Data["hurt"] = d.L("hurt");
            int before = Data.I("lost");
            Data["lost"] = d.I("lost");
            _wobble = 1;
            Fumee.Make(transform, Nose(d.I("zone")), false);
            for (int z = 0; z < 4; z++)
                if ((d.I("fell") >> z & 1) == 1 && (before >> z & 1) == 0 && Morceau.Shed(this, z)) Sons.Play("clank");
            Dents();
        }

        /// Milieu d'un côté, là où l'on dessine le choc. Repère du véhicule.
        public Vector3 Nose(int zone)
        {
            var s = M.Size * 0.5f;
            return Rep.V(zone switch { 0 => new Vector3(0, s.y, s.z), 1 => new Vector3(0, s.y, -s.z), 2 => new Vector3(Mathf.Min(s.x, 1.2f), s.y, 0), _ => new Vector3(-Mathf.Min(s.x, 1.2f), s.y, 0) });
        }

        /// Ballon blanc devant le conducteur, gonflé puis dégonflé doucement.
        public void Airbag()
        {
            if (M.Kind != "car" || M.Seat?.Helm == null || _frame.Find("Ballon") != null) return;
            var b = Formes.Ball(_frame, new Vector3(0.24f, 0.2f, 0.24f), "cloth", Catalogue.Col("f7f4ee"));
            b.name = "Ballon";
            b.transform.localPosition = Rep.V(M.Seat.Helm.Value + new Vector3(0, 0.02f, -0.14f));
            b.gameObject.AddComponent<Ballon>();
        }

        class Ballon : MonoBehaviour
        {
            float _t;
            void Start() => Update();
            void Update()
            {
                _t += Time.deltaTime;
                float k = Mathf.Clamp01((_t - 1.12f) / 0.9f);
                transform.localScale = _t < 0.12f ? Vector3.one * Mathf.Lerp(0.2f, 1, _t / 0.12f) : Vector3.Lerp(Vector3.one, new Vector3(0.5f, 0.2f, 0.3f), k);
                if (k >= 1) Destroy(gameObject);
            }
        }
    }
}
