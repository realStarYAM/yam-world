using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Yam
{
    /// Monde affiché : reçoit les événements de l'autorité et transforme les gestes de la souris en intentions.
    public partial class MondeVue : MonoBehaviour
    {
        const float DragPx = 9; // pixels avant qu'un clic devienne un glissement

        public event Action<string> PersonClicked, ObjectOpened;
        public event Action<int, string> EditPicked; // meuble de la pièce choisi pour être déplacé
        public event Action EditDone;
        public bool Editing { get; private set; }
        /// YAM Camera est ouverte : la vue bouge toujours, mais aucun clic ne fait agir l'avatar.
        public bool Posing;
        public Lieu Place { get; private set; }
        public CameraYam Rig { get; private set; }
        public Grille Grid { get; private set; }
        public List<Rect> Walls { get; private set; } = new List<Rect>();
        public readonly Dictionary<string, Personne> People = new Dictionary<string, Personne>();
        /// L'interface dit si la souris est au-dessus d'elle.
        public Func<Vector2, bool> OverUi = _ => false;

        readonly Dictionary<int, Ramassage> _pickups = new Dictionary<int, Ramassage>();
        (string action, int uid, string id)? _pending;
        MeshRenderer _marker, _lines;
        Meuble _ghost;
        int _ghostUid = -1;
        Meuble _hover;
        List<Meuble> _faded = new List<Meuble>();
        Vector2 _press, _last;
        int _button = -1;
        bool _drag;
        float _lastClick = -9, _fadeT;

        class Ramassage : MonoBehaviour { public int Uid; public Vector2Int Tile; public Transform Shape; }

        public Personne Me => People.TryGetValue(Partie.Me, out var p) ? p : null;

        void Awake()
        {
            foreach (int l in new[] { Couche.Person, Couche.Pickup, Couche.Ground, Couche.Flat }) Physics.IgnoreLayerCollision(Couche.Car, l);
            Place = new GameObject("Lieu").AddComponent<Lieu>();
            Place.transform.SetParent(transform, false);
            Rig = new GameObject("Caméra").AddComponent<CameraYam>();
            Rig.transform.SetParent(transform, false);
            Rig.SetThird(Reglages.S("camera") == "third");
            Qualite.Volume(transform);
            Qualite.Apply(Rig.Cam);
            _marker = Formes.Show(transform, "Repère", Formes.Ring(0.4f, 0.022f), false, Materiaux.Veil(new Color(1, 1, 1, 0.85f)));
            _marker.gameObject.SetActive(false);
            _lines = Formes.Show(transform, "Cases", Squares(Vector2Int.one * Catalogue.HomeSize), false, Materiaux.Veil(new Color(1, 1, 1, 0.22f)));
            _lines.gameObject.SetActive(false);
            Partie.RoomChanged += LoadRoom;
            Partie.Event += OnEvent;
            Reglages.Changed += OnPref;
        }

        void OnDestroy()
        {
            Partie.RoomChanged -= LoadRoom;
            Partie.Event -= OnEvent;
            Reglages.Changed -= OnPref;
        }

        void OnPref(string key)
        {
            if (key == "camera") Rig.SetThird(Reglages.S("camera") == "third");
            else if (key == "model") Me?.Mine();
            else if (key == "car_model") RefreshMyCar();
            else if (key == "fps" || key == "vsync") Qualite.Pace();
            else if (key == "daytime") Place.Light();
            else if (key == "quality")
            {
                Qualite.Apply(Rig.Cam);
                Place.Ground();
                Place.Light();
            }
        }

        void Regrid()
        {
            Grid = Grille.Build(Place.Size, Partie.Room.L("items"), Place.City);
            Walls = _fixedWalls = Marcheur.Solids(Partie.Room.L("items"));
            _carTiles.Clear();
            MarkCars();
        }

        public void LoadRoom()
        {
            SetEditing(false);
            _pending = null;
            _hover = null;
            _faded.Clear();
            ClearCars();
            foreach (var p in People.Values) Remove(p);
            People.Clear();
            foreach (var p in _pickups.Values) Remove(p);
            _pickups.Clear();
            Place.Setup(Partie.Room);
            Regrid();
            foreach (Obj p in Partie.Room.L("players")) AddPerson(p);
            foreach (Obj p in Partie.Room.L("pickups")) AddPickup(p);
            foreach (var c in Partie.Room.L("cars") ?? new List<object>()) ShowCar((Obj)c);
            Rig.ReleasePan();
            Rig.Snap(Focus());
            if (Me != null && Me.State == "drive") StartDriving();
        }

        /// La place vide, en décor derrière la création du personnage.
        public void Decor()
        {
            var items = new List<object>();
            foreach (List<object> o in Catalogue.Rooms.O(Partie.Square).L("objects")) items.Add(Maison.Item(items.Count + 1, (string)o[0], Obj.Int(o[1]), Obj.Int(o[2]), Obj.Int(o[3])));
            Place.Setup(new Obj { ["id"] = Partie.Square, ["items"] = items });
            Rig.Snap(new Vector3(Place.Size.x * 0.5f, 0.2f, Place.Size.y * 0.5f));
        }

        static void Remove(Component c) { c.gameObject.SetActive(false); Destroy(c.gameObject); }

        void AddPerson(Obj view)
        {
            RemovePerson(view.S("id"));
            var p = new GameObject().AddComponent<Personne>();
            p.transform.SetParent(transform, false);
            p.View = this;
            p.Setup(view, view.S("id") == Partie.Me, view.S("state") == "sit" ? Place.SeatAt(new Vector2Int(view.I("x"), view.I("y"))) : null);
            People[p.Pid] = p;
            if (p.IsMe) p.Arrived += OnArrived;
            if (view.O("aide") is Obj aide) Link(view.S("id"), aide.S("id"), aide.B("a"), aide.B("push"), aide.B("drive"));
        }

        void RemovePerson(string pid)
        {
            if (!People.TryGetValue(pid, out var p)) return;
            Remove(p);
            People.Remove(pid);
        }

        void AddPickup(Obj d)
        {
            var go = new GameObject("Igname dorée") { layer = Couche.Pickup };
            go.transform.SetParent(transform, false);
            var r = go.AddComponent<Ramassage>();
            r.Uid = d.I("uid");
            r.Tile = new Vector2Int(d.I("x"), d.I("y"));
            go.transform.localPosition = Rep.Tile(r.Tile);
            var c = go.AddComponent<SphereCollider>();
            c.radius = 0.38f;
            c.center = Vector3.up * 0.35f;
            r.Shape = new GameObject("Forme").transform;
            r.Shape.SetParent(go.transform, false);
            r.Shape.localPosition = Vector3.up * 0.35f;
            Formes.Ball(r.Shape, new Vector3(0.2f, 0.13f, 0.13f), "gold", Catalogue.Col("ffc933")).transform.localRotation = Quaternion.Euler(0, 0, -24);
            var leaf = Formes.Ball(r.Shape, new Vector3(0.07f, 0.025f, 0.035f), "leaf", Catalogue.Col("6fae5a")).transform;
            leaf.localPosition = new Vector3(-0.2f, 0.12f, 0);
            leaf.localRotation = Quaternion.Euler(0, 0, -40);
            _pickups[r.Uid] = r;
        }

        void OnEvent(string ev, Obj d)
        {
            People.TryGetValue(d.S("id"), out var p);
            switch (ev)
            {
                case "joined": AddPerson(d); break;
                case "left": RemovePerson(d.S("id")); break;
                case "move": p?.Walk(Personne.Tiles(d.L("path")), (float)d.F("speed", Pas.Walk)); break;
                case "state": p?.Settle(d, Place.SeatAt(new Vector2Int(d.I("x"), d.I("y")))); break;
                case "shake": OnDuo(d, "main"); break;
                case "duo": OnDuo(d, d.S("kind")); break;
                case "shake_ask": DuoOffered?.Invoke(d.S("id"), d.S("name"), "main"); break;
                case "duo_ask": DuoOffered?.Invoke(d.S("id"), d.S("name"), d.S("kind")); break;
                case "duo_no": Partie.Say(Langue.Brut(d.S("name")) + " préfère ne pas le faire maintenant."); break;
                case "aide_mode_ask": DriveOffered?.Invoke(d); break;
                case "aide_mode":
                    if (People.TryGetValue(d.S("a"), out var guide)) guide.Steer(d.B("drive"));
                    HelpChanged?.Invoke();
                    break;
                case "aide_ask": HelpOffered?.Invoke(d); break;
                case "aide":
                    if (d.B("on")) Link(d.S("a"), d.S("b"), true, d.B("push"));
                    else if (People.TryGetValue(d.S("a"), out var was_)) was_.Part();
                    HelpChanged?.Invoke();
                    break;
                case "emote": p?.Emote(d.S("emote")); break;
                case "look": p?.Dress(d.O("look")); break;
                case "chat": p?.Say(d.S("text")); break;
                case "vip": p?.Mark(d.S("role"), d.S("bubble"), p.Pet != null); break;
                case "pet": p?.Lead(d.B("pet")); break;
                case "car": ShowCar(d); break;
                case "car_gone": RemoveCar(d.S("id")); break;
                case "crash":
                    if (!Cars.TryGetValue(d.S("id"), out var car)) break;
                    if (!car.Driving) CrashAt(car, d.I("zone"), (float)d.F("force"));
                    car.Crash(d);
                    break;
                case "pickup": AddPickup(d); break;
                case "pickup_gone":
                    if (!_pickups.TryGetValue(d.I("uid"), out var r)) break;
                    Remove(r);
                    _pickups.Remove(r.Uid);
                    break;
                case "event":
                    foreach (var q in _pickups.Values) Remove(q);
                    _pickups.Clear();
                    break;
                case "home":
                    var h = d.O("home");
                    var was = Partie.Room.O("home");
                    bool style = was.I("floor") != h.I("floor") || was.I("wall") != h.I("wall");
                    Partie.Room["items"] = h.L("items");
                    was.With("floor", h.I("floor")).With("wall", h.I("wall"));
                    _hover = null;
                    _faded.Clear();
                    if (style) Place.Ground();
                    Place.Items();
                    Regrid();
                    break;
            }
        }

        /// Les autres personnes debout, et si elles marchent.
        public List<(Vector2, bool)> Crowd(Personne who) => People.Values.Where(o => o != who && o != who.Mate && (o.State != "sit" && o.State != "drive" && o.State != "bus" || o.Settling)).Select(o => (o.Shown, o.Walking)).ToList();

        Vector3 Focus()
        {
            var mid = new Vector3(Place.Size.x * 0.5f, 0.2f, Place.Size.y * 0.5f);
            if (Me == null || Editing) return mid;
            if (Driven != null) return Rep.V(Driven.transform.position);
            var p = Rep.V(Me.transform.localPosition);
            p.y = Mathf.Max(Me.Tall * 0.72f - 0.55f, 0.3f);
            return Rig.Third || Place.City ? p : Vector3.Lerp(mid, p, 0.5f);
        }

        void LateUpdate()
        {
            if (Partie.Room.Count == 0) return;
            Mouse_();
            StepCars();
            Rig.Ignored.Clear();
            IgnoreCars();
            if (Me != null && Me.State == "sit")
                foreach (var c in Place.SeatAt(Vector2Int.RoundToInt(Me.Pos))?.GetComponentsInChildren<Collider>() ?? new Collider[0]) Rig.Ignored.Add(c);
            Rig.Follow(Focus(), Time.deltaTime);
            Place.HideWalls(Rig.transform.position);
            if (QualitySettings.renderPipeline is UnityEngine.Rendering.Universal.UniversalRenderPipelineAsset a) a.shadowDistance = Rig.Distance + Mathf.Min(Place.Size.x, 26);
            // Tout contre la caméra, le corps boucherait la vue.
            if (Me != null && (Me.Riding || Me.State != "drive" && Me.State != "bus")) Me.Body.gameObject.SetActive(Rig.Distance > 0.55f);
            if (!Reglages.Calm)
                foreach (var r in _pickups.Values)
                {
                    r.Shape.localRotation = Quaternion.Euler(0, Time.time * 69, 0);
                    r.Shape.localPosition = Vector3.up * (0.36f + Mathf.Sin(Time.time * 2) * 0.05f);
                }
            _fadeT -= Time.deltaTime;
            if (_fadeT <= 0) FadeObstacles();
        }

        /// Rend translucide ce qui cache notre personnage.
        void FadeObstacles()
        {
            _fadeT = 0.12f;
            var now = new List<Meuble>();
            var eye = Rig.transform.position;
            if (Me != null && !Editing)
            {
                var to = Me.transform.position + Vector3.up - eye;
                foreach (var h in Physics.RaycastAll(eye, to.normalized, to.magnitude, 1 << Couche.Item))
                    if (h.collider.GetComponentInParent<Meuble>() is Meuble f && f.Height > 0.9f) now.Add(f);
            }
            foreach (var f in GarageNear()) if (!now.Contains(f)) now.Add(f);
            if (Rig.Third || Driven != null)
                foreach (var f in Place.Furniture.Values)
                {
                    var near = f.transform.position;
                    near.y = Mathf.Clamp(eye.y, 0, f.Height);
                    if (f.Height > 0.6f && Vector3.Distance(near, eye) < 1.5f && !now.Contains(f)) now.Add(f);
                }
            foreach (var f in _faded) if (f != null && !now.Contains(f)) f.Fade(false);
            foreach (var f in now) if (!_faded.Contains(f)) f.Fade(true);
            _faded = now;
        }

        // --- Souris --------------------------------------------------------------------

        /// Au volant, la souris commande la voiture ; sans le pointeur, glisser fait tourner la vue.
        public static bool Conduit => !Appareil.Mobile && Reglages.B("drive_pointer");

        void Mouse_()
        {
            var m = Mouse.current;
            if (Intro.Active || Fingers()) return;
            if (m == null || Intro.Active || !Application.isFocused && !Options.Has("save")) return;
            var at = m.position.ReadValue();
            bool ui = OverUi(at);
            if (!ui && m.scroll.ReadValue().y != 0) Rig.Zoom(m.scroll.ReadValue().y > 0 ? 1.1f : 1 / 1.1f);
            var buttons = new[] { m.leftButton, m.rightButton, m.middleButton };
            for (int i = 0; i < 3; i++)
                if (buttons[i].wasPressedThisFrame && !ui)
                {
                    _press = at;
                    _button = i;
                    _drag = false;
                }
            if (_button >= 0 && buttons[_button].isPressed)
            {
                if (!_drag && Vector2.Distance(at, _press) > DragPx) _drag = true;
                if (_drag)
                {
                    var d = at - _last;
                    if (Driven != null && Conduit) { }
                    else if (_button == 0 && !Rig.Third && Driven == null) Rig.Pan(new Vector2(d.x, -d.y), Screen.height);
                    else
                    {
                        Rig.Rotate(-d.x * 0.35f);
                        Rig.Tilt(-d.y * 0.2f);
                    }
                }
            }
            else if (_button >= 0)
            {
                int was = _button;
                _button = -1;
                if (!_drag && was == 1 && Editing) RotateGhost();
                if (!_drag && was == 0 && Driven == null)
                {
                    bool twice = Time.unscaledTime - _lastClick < 0.35f;
                    _lastClick = Time.unscaledTime;
                    Click(at, twice);
                }
                _drag = false;
            }
            _last = at;
            Hover(at, ui || _drag || Driven != null);
        }

        // --- Doigts ----------------------------------------------------------------------
        // Un doigt : toucher pour agir, glisser pour déplacer la vue (ou le meuble à poser).
        // Deux doigts : pincer pour zoomer, tourner, incliner. Chaque geste a aussi son bouton à l'écran.

        readonly List<int> _down = new List<int>(); // doigts posés sur le monde, pas sur l'interface
        Vector2 _spread;
        float _middle, _held;
        bool _two;

        /// Vrai si l'écran tactile est utilisé : la souris est alors ignorée.
        bool Fingers()
        {
            var screen = Touchscreen.current;
            if (screen == null) return false;
            bool any = false;
            var at = new List<Vector2>();
            foreach (var t in screen.touches)
            {
                var phase = t.phase.ReadValue();
                if (phase == UnityEngine.InputSystem.TouchPhase.None) continue;
                any = true;
                int id = t.touchId.ReadValue();
                var p = t.position.ReadValue();
                bool ends = phase == UnityEngine.InputSystem.TouchPhase.Ended || phase == UnityEngine.InputSystem.TouchPhase.Canceled;
                if (t.press.wasPressedThisFrame && !_down.Contains(id) && _down.Count < 2 && !OverUi(t.startPosition.ReadValue()))
                {
                    _down.Add(id);
                    if (_down.Count == 1)
                    {
                        (_press, _last, _drag, _two, _held) = (p, p, false, false, Time.unscaledTime);
                    }
                    else (_two, _spread) = (true, Vector2.zero);
                }
                if (!_down.Contains(id)) continue;
                if (!ends) { at.Add(p); continue; }
                _down.Remove(id);
                _spread = Vector2.zero;
                _last = Vector2.positiveInfinity;
                if (phase == UnityEngine.InputSystem.TouchPhase.Canceled || _drag || _two || _down.Count > 0 || Driven != null) continue;
                // Un doigt posé longtemps sans bouger n'est pas un appui voulu.
                if (Time.unscaledTime - _held > 0.8f) continue;
                bool twice = Time.unscaledTime - _lastClick < 0.35f;
                _lastClick = Time.unscaledTime;
                Hover(p, false);
                Click(p, twice);
                if (_ghost == null) Hover(p, true);
            }
            if (!any) _down.Clear();
            if (at.Count == 2) Pinch(at[0], at[1]);
            else if (at.Count == 1 && !_two)
            {
                if (!_drag && Vector2.Distance(at[0], _press) > Mathf.Max(DragPx, Appareil.Dpi * 0.06f)) _drag = true;
                if (_drag && !float.IsInfinity(_last.x))
                {
                    var d = at[0] - _last;
                    if (_ghost != null) Hover(at[0], false);
                    else if (!Rig.Third && Driven == null) Rig.Pan(new Vector2(d.x, -d.y), Screen.height);
                    else
                    {
                        float k = 160 / Appareil.Dpi;
                        Rig.Rotate(-d.x * 0.35f * k);
                        Rig.Tilt(-d.y * 0.2f * k);
                    }
                }
                _last = at[0];
            }
            return any;
        }

        void Pinch(Vector2 a, Vector2 b)
        {
            var now = b - a;
            float mid = (a.y + b.y) * 0.5f;
            if (_spread != Vector2.zero && now.magnitude > 1)
            {
                Rig.Zoom(now.magnitude / _spread.magnitude);
                Rig.Rotate(-Vector2.SignedAngle(_spread, now));
                Rig.Tilt(-(mid - _middle) * 0.2f * 160 / Appareil.Dpi);
            }
            (_spread, _middle) = (now, mid);
        }

        /// Ce que vise la souris. Les décors sans usage laissent passer le clic.
        Component Pick(Vector2 at)
        {
            var ray = Rig.Cam.ScreenPointToRay(at);
            foreach (var h in Physics.RaycastAll(ray, 160, Editing ? Couche.Mask(Couche.Item, Couche.Flat) : Couche.Mask(Couche.Item, Couche.Person, Couche.Pickup, Couche.Car)).OrderBy(h => h.distance))
            {
                if (h.collider.GetComponent<Ramassage>() is Ramassage r) return r;
                if (h.collider.GetComponent<Vehicule>() is Vehicule v) return v;
                if (h.collider.GetComponent<Personne>() is Personne p) { if (!p.IsMe) return p; continue; }
                if (h.collider.GetComponentInParent<Meuble>() is Meuble f && (Editing || f.Useful)) return f;
            }
            return null;
        }

        Vector2Int TileUnder(Vector2 at)
        {
            var ray = Rig.Cam.ScreenPointToRay(at);
            if (ray.direction.y > -0.01f) return new Vector2Int(-99, -99);
            var p = Rep.V(ray.origin - ray.direction * (ray.origin.y / ray.direction.y));
            return new Vector2Int(Mathf.FloorToInt(p.x), Mathf.FloorToInt(p.z));
        }

        void Hover(Vector2 at, bool off)
        {
            if (_ghost != null)
            {
                if (off) return;
                _ghost.Place(TileUnder(at), _ghost.Rot);
                _ghost.Ghost(GhostOk);
                return;
            }
            off |= Posing;
            var hit = off ? null : Pick(at);
            var item = hit as Meuble;
            if (item != _hover)
            {
                if (_hover != null) _hover.Highlight(null);
                _hover = item;
                if (item != null) item.Highlight(new Color(1, 0.72f, 0.35f, 0.3f));
            }
            var t = TileUnder(at);
            _marker.gameObject.SetActive(!off && !Editing && hit == null && Grid.Free(t));
            _marker.transform.localPosition = Rep.Tile(t, 0.035f);
        }

        public async void Click(Vector2 at, bool twice)
        {
            if (Posing) return;
            if (Editing) { ClickEdit(at); return; }
            var hit = Pick(at);
            var t = TileUnder(at);
            if (hit is Personne p) PersonClicked?.Invoke(p.Pid);
            else if (hit is Vehicule v) ClickCar(v);
            else if (hit is Ramassage r) GoAnd("collect", r.Uid, new RectInt(r.Tile, Vector2Int.one), Vector2Int.zero);
            else if (hit is Meuble f) GoAnd("interact", f.Uid, f.Area, Approche.FrontOf(f.Item, f.Rot));
            else
            {
                if (Aboard) { Partie.Say("Pour descendre du bus, utilisez le bouton Descendre."); return; }
                _pending = null;
                if (!Grid.Free(t)) return;
                Rig.ReleasePan();
                await Partie.Act(twice || Reglages.B("run") ? "run" : "move", new Obj { ["x"] = t.x, ["y"] = t.y }, true);
            }
        }

        public async void GoAnd(string action, int uid, RectInt rect, Vector2Int front)
        {
            if (Me == null) return;
            var from = Vector2Int.RoundToInt(Me.Pos);
            var path = Approche.Best(Grid, new Vector2Int(Mathf.Clamp(from.x, 0, Grid.Size.x - 1), Mathf.Clamp(from.y, 0, Grid.Size.y - 1)), rect, front);
            _pending = (action, uid, "");
            if (path.Count == 0)
            {
                _pending = null;
                Partie.Say("Impossible d'aller là.", "error");
            }
            else if (path.Count == 1 && !Me.Walking) OnArrived();
            else
            {
                var goal = path[path.Count - 1];
                var res = await Partie.Act(Reglages.B("run") ? "run" : "move", new Obj { ["x"] = goal.x, ["y"] = goal.y }, true);
                if (!res.B("ok")) _pending = null;
            }
        }

        async void OnArrived()
        {
            if (_pending == null) return;
            var todo = _pending.Value;
            _pending = null;
            if (todo.action == "duo") { Approach(todo.id); return; }
            if (todo.action == "car_enter") { EnterCar(); return; }
            if (todo.action == "bus_board") { _ = Partie.Act("bus_board", new Obj { ["id"] = todo.id }); return; }
            var res = await Partie.Act(todo.action, new Obj { ["uid"] = todo.uid });
            if (res.B("ok") && res.O("data").ContainsKey("open")) ObjectOpened?.Invoke(res.O("data").S("open"));
        }

        // --- Aménagement ---------------------------------------------------------------------

        /// Quadrillage affiché pendant l'aménagement.
        static Mesh Squares(Vector2Int n)
        {
            var v = new List<Vector3>();
            void Strip(float x, float z, float w, float d) => v.AddRange(new[] { Rep.V(x, 0.02f, z), Rep.V(x + w, 0.02f, z), Rep.V(x + w, 0.02f, z + d), Rep.V(x, 0.02f, z + d) });
            for (int i = 0; i <= n.x; i++) Strip(i - 0.012f, 0, 0.024f, n.y);
            for (int i = 0; i <= n.y; i++) Strip(0, i - 0.012f, n.x, 0.024f);
            var m = new Mesh { name = "Cases" };
            m.SetVertices(v);
            m.SetIndices(Enumerable.Range(0, v.Count).ToArray(), MeshTopology.Quads, 0);
            return m;
        }

        public void SetEditing(bool on)
        {
            Editing = on;
            CancelGhost();
            if (on)
            {
                var f = _lines.GetComponent<MeshFilter>();
                Destroy(f.sharedMesh);
                f.sharedMesh = Squares(Place.Size);
            }
            _lines.gameObject.SetActive(on);
            if (!on) return;
            Rig.ReleasePan();
            _marker.gameObject.SetActive(false);
        }

        public void StartGhost(string item, int uid = -1, int rot = 0)
        {
            CancelGhost();
            _ghostUid = uid;
            var at = !Appareil.Mobile && Mouse.current != null ? TileUnder(Mouse.current.position.ReadValue()) : TileUnder(new Vector2(Screen.width, Screen.height) * 0.5f);
            _ghost = Meuble.Make(transform, item, rot, at, -1, false);
            _ghost.Ghost(GhostOk);
            if (uid >= 0 && Place.Furniture.TryGetValue(uid, out var f)) f.Fade(true);
        }

        public void CancelGhost()
        {
            if (_ghost != null) Remove(_ghost);
            _ghost = null;
            if (_ghostUid >= 0 && Place.Furniture.TryGetValue(_ghostUid, out var f)) f.Fade(false);
            if (_hover != null) _hover.Highlight(null);
            _hover = null;
            _ghostUid = -1;
        }

        public void RotateGhost()
        {
            if (_ghost == null) return;
            _ghost.Place(_ghost.Tile, (_ghost.Rot + 1) % 4);
            _ghost.Ghost(GhostOk);
        }

        bool GhostOk => Maison.CanPlace(Partie.Room.O("home").Copy().With("items", Partie.Room.L("items")), _ghost.Item, _ghost.Tile.x, _ghost.Tile.y, _ghost.Rot, _ghostUid);

        async void ClickEdit(Vector2 at)
        {
            if (_ghost == null)
            {
                if (!(Pick(at) is Meuble f)) return;
                EditPicked?.Invoke(f.Uid, f.Item);
                StartGhost(f.Item, f.Uid, f.Rot);
                return;
            }
            var t = TileUnder(at);
            var id = _ghost.Item;
            int uid = _ghostUid;
            var data = new Obj { ["x"] = t.x, ["y"] = t.y, ["rot"] = _ghost.Rot };
            data[uid >= 0 ? "uid" : "item"] = uid >= 0 ? (object)uid : id;
            if (!(await Partie.Act(uid >= 0 ? "home_move" : "home_place", data)).B("ok")) return;
            Sons.Play("place");
            if (uid < 0 && Partie.Profile.O("furniture").I(id) >= 1) return;
            CancelGhost();
            EditDone?.Invoke();
        }
    }
}
