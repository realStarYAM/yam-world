using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

namespace Yam
{
    /// Compteur de vitesse rond, dessiné sur un disque de verre liquide.
    public class Compteur : VisualElement
    {
        const float From = 135, Span = 270;
        static bool Own => Ui.T.Id == "classic";
        static Color Hot => Own ? Catalogue.Col("ff6a2f") : Ui.T.Accent;
        static Color Warm => Own ? Catalogue.Col("ffb45e") : Color.Lerp(Ui.T.Accent, Ui.T.Rim2, 0.5f);
        static Color Plum => Ui.T.Link;
        public float Kmh, Top = 100, Auto = -1; // allure automatique en km/h, ou -1
        public string Gear = "N";
        public int Blink; // 1 gauche, 2 droite, 3 les deux
        public bool Beam;
        readonly Label _speed = Mid(36, 700), _unit = Mid(12, 600, "doux"), _gear = Mid(21, 700);
        readonly List<Label> _marks = new List<Label>();
        float _shown, _px;

        static Label Mid(float size, int weight, string tone = "")
        {
            var l = Ui.Label("", size, weight, tone);
            l.style.position = Position.Absolute;
            l.style.left = l.style.right = 0;
            l.style.unityTextAlign = TextAnchor.MiddleCenter;
            return l;
        }

        public Compteur()
        {
            name = "Compteur de vitesse";
            this.Ghost();
            _unit.text = "km/h";
            Add(_speed);
            Add(_unit);
            Add(_gear);
            generateVisualContent += Draw;
        }

        public void Fit(float px, float top)
        {
            if (px == _px && top == Top) return;
            (_px, Top) = (px, top);
            this.Size(px, px);
            float k = px / 168;
            void Row(Label l, float y, float size) { l.style.fontSize = size * k; l.style.top = (84 + y) * k - 24 * k; l.style.height = 48 * k; }
            Row(_speed, -4, 36);
            Row(_unit, 21, 12);
            Row(_gear, 49, 21);
            foreach (var m in _marks) m.RemoveFromHierarchy();
            _marks.Clear();
            for (float v = 0; v <= top + 0.1f; v += 20)
            {
                var l = Mid(11 * k, 600);
                l.text = v + "";
                var d = Way(v) * (px * 0.44f - 24 * k);
                l.style.right = StyleKeyword.Auto;
                l.style.width = 40 * k;
                l.style.height = 20 * k;
                l.style.left = px * 0.5f + d.x - 20 * k;
                l.style.top = px * 0.5f + d.y - 10 * k;
                l.style.opacity = 0.75f;
                Add(l);
                _marks.Add(l);
            }
        }

        float Deg(float v) => From + Span * Mathf.Clamp01(v / Top);
        Vector2 Way(float v) { float a = Deg(v) * Mathf.Deg2Rad; return new Vector2(Mathf.Cos(a), Mathf.Sin(a)); }

        public void Step(float dt)
        {
            _shown = Reglages.Calm ? Kmh : Mathf.Lerp(_shown, Kmh, 1 - Mathf.Exp(-dt * 12));
            var n = Mathf.RoundToInt(_shown) + "";
            if (_speed.text != n) _speed.text = n;
            if (_gear.text != Gear) _gear.text = Gear;
            _gear.style.color = Gear == "R" ? new StyleColor(Hot) : new StyleColor(StyleKeyword.Null);
            MarkDirtyRepaint();
        }

        void Draw(MeshGenerationContext c)
        {
            var p = c.painter2D;
            var ink = resolvedStyle.color;
            Vector2 mid = contentRect.size * 0.5f;
            float r = contentRect.width * 0.44f, k = contentRect.width / 168;
            p.lineCap = LineCap.Round;
            void Arc(float a, float b, Color col)
            {
                p.strokeColor = col;
                p.lineWidth = 7 * k;
                p.BeginPath();
                p.Arc(mid, r, a, b);
                p.Stroke();
            }
            Color Soft(float a) => new Color(ink.r, ink.g, ink.b, a);
            Arc(From, From + Span, Soft(0.14f));
            if (_shown > 0.3f)
            {
                float to = Deg(_shown);
                int n = Mathf.Max(1, (int)((to - From) / 9));
                for (int i = 0; i < n; i++) Arc(Mathf.Lerp(From, to, i / (float)n), Mathf.Lerp(From, to, (i + 1) / (float)n), Color.Lerp(Warm, Hot, (i + 1) / (float)n));
            }
            void Line(Vector2 a, Vector2 b, float w, Color col)
            {
                p.strokeColor = col;
                p.lineWidth = w * k;
                p.BeginPath();
                p.MoveTo(a);
                p.LineTo(b);
                p.Stroke();
            }
            void Dot(Vector2 at, float q, Color col) { p.fillColor = col; p.BeginPath(); p.Arc(at, q, 0, 360); p.Fill(); }
            for (float v = 0; v <= Top + 0.1f; v += 20) Line(mid + Way(v) * (r - 8 * k), mid + Way(v) * (r - 14 * k), 2, Soft(0.65f));
            if (Auto >= 0) Dot(mid + Way(Auto) * (r + 1), 5 * k, Plum);
            Line(mid + Way(_shown) * r * 0.62f, mid + Way(_shown) * (r - 6 * k), 3, Hot);
            foreach (int side in new[] { 1, 2 })
            {
                if ((Blink & side) == 0) continue;
                float m = side == 1 ? -1 : 1;
                p.fillColor = new Color(0.18f, 0.56f, 0.29f, 0.3f + 0.7f * Vehicule.Pulse());
                p.BeginPath();
                p.MoveTo(mid + new Vector2(m * 40, -30) * k);
                p.LineTo(mid + new Vector2(m * 27, -38) * k);
                p.LineTo(mid + new Vector2(m * 27, -22) * k);
                p.ClosePath();
                p.Fill();
            }
            if (Beam) Dot(mid + new Vector2(0, -34) * k, 4 * k, Catalogue.Col("2f78d8"));
        }
    }

    /// Volant à l'écran : on le fait tourner à la souris ou au doigt, il revient au centre quand on le lâche.
    public class Volant : VisualElement
    {
        const float Lock = 2; // radians d'un côté à l'autre du centre
        public float Turn; // -1 à gauche, 1 à droite
        public bool Held { get; private set; }
        public bool Follow; // affiche seulement la direction donnée au pointeur
        public bool Keep; // sans maintien : le volant reste où on le laisse, un clic au milieu le remet droit
        float _grab, _moved;
        int _finger = -1;

        public Volant()
        {
            name = "Volant";
            this.Size(124, 124);
            style.flexShrink = 0;
            generateVisualContent += Draw;
            float Angle(Vector2 at) { var d = at - contentRect.size * 0.5f; return Mathf.Atan2(d.y, d.x); }
            RegisterCallback<PointerDownEvent>(e =>
            {
                if (Held) return;
                Held = true;
                _moved = 0;
                _finger = e.pointerId;
                this.CapturePointer(_finger);
                _grab = Angle(e.localPosition) - Turn * Lock;
                e.StopPropagation();
            });
            RegisterCallback<PointerMoveEvent>(e =>
            {
                if (!Held || e.pointerId != _finger) return;
                _moved += e.deltaPosition.magnitude;
                if (Keep && _moved < 6) return;
                float a = Mathf.Repeat(Angle(e.localPosition) - _grab - Turn * Lock + Mathf.PI, 2 * Mathf.PI) - Mathf.PI;
                Turn = Mathf.Clamp(Turn + a / Lock, -1, 1);
            });
            RegisterCallback<PointerUpEvent>(e =>
            {
                if (e.pointerId != _finger) return;
                if (Keep && _moved < 6)
                {
                    // Simple clic : un cran à gauche, un cran à droite, ou droit au milieu.
                    float x = (e.localPosition.x - contentRect.width * 0.5f) / contentRect.width;
                    Turn = Mathf.Abs(x) < 0.17f ? 0 : Mathf.Clamp(Turn + Mathf.Sign(x) * 0.25f, -1, 1);
                }
                Drop();
            });
            RegisterCallback<PointerCaptureOutEvent>(_ => Held = false);
        }

        public void Drop()
        {
            if (_finger >= 0 && this.HasPointerCapture(_finger)) this.ReleasePointer(_finger);
            Held = false;
            _finger = -1;
        }

        public void Step(float dt)
        {
            if (!Held && !Follow && !Keep) Turn = Mathf.MoveTowards(Turn, 0, dt * 2.6f);
            MarkDirtyRepaint();
        }

        void Draw(MeshGenerationContext c)
        {
            var p = c.painter2D;
            Vector2 mid = contentRect.size * 0.5f;
            float r = contentRect.width * 0.43f, turn = Turn * Lock;
            var ink = resolvedStyle.color;
            Color hot = Ui.T.Id == "classic" ? Catalogue.Col("ff6a2f") : Ui.T.Accent;
            void Arc(float a, float b, Color col)
            {
                p.strokeColor = col;
                p.lineWidth = 11;
                p.BeginPath();
                p.Arc(mid, r, a, b);
                p.Stroke();
            }
            float top = (turn - Mathf.PI * 0.5f) * Mathf.Rad2Deg;
            Arc(0, 360, ink);
            Arc(top - 9, top + 9, hot);
            foreach (float a in new[] { 0.12f, Mathf.PI - 0.12f, Mathf.PI * 0.5f })
            {
                var d = new Vector2(Mathf.Cos(a + turn), Mathf.Sin(a + turn));
                p.strokeColor = ink;
                p.lineWidth = 9;
                p.BeginPath();
                p.MoveTo(mid + d * r * 0.25f);
                p.LineTo(mid + d * r * 0.95f);
                p.Stroke();
            }
            void Dot(float q, Color col) { p.fillColor = col; p.BeginPath(); p.Arc(mid, q, 0, 360); p.Fill(); }
            Dot(r * 0.33f, ink);
            Dot(r * 0.2f, Ui.T.Id == "classic" ? Catalogue.Col("ff8f4f") : Ui.T.Accent);
        }
    }

    /// Pédale : appuyée tant qu'on la tient, ou à bascule quand on conduit sans maintenir.
    public class Pedale
    {
        public readonly Button B;
        public bool Latch;
        public bool Down { get; private set; }
        int _finger = -1;

        public Pedale(string icon, string hint, string caption)
        {
            B = Ui.IconButton(icon, hint, null, caption, 30);
            B.RegisterCallback<PointerDownEvent>(e =>
            {
                if (Latch) return;
                _finger = e.pointerId;
                Set(true);
            }, TrickleDown.TrickleDown);
            void Up(int id) { if (!Latch && id == _finger) { _finger = -1; Set(false); } }
            B.RegisterCallback<PointerUpEvent>(e => Up(e.pointerId), TrickleDown.TrickleDown);
            B.RegisterCallback<PointerCancelEvent>(e => Up(e.pointerId), TrickleDown.TrickleDown);
            B.RegisterCallback<PointerCaptureOutEvent>(e => Up(e.pointerId));
            B.clicked += () => { if (Latch) Set(!Down); };
        }

        public void Set(bool on)
        {
            Down = on;
            B.Pressed(on);
        }
    }

    /// Poste de conduite. Tout se fait à la souris ou au doigt, sans rien maintenir si on le souhaite :
    /// l'allure automatique garde la vitesse et la voiture suit le pointeur.
    public class PosteConduite : VisualElement
    {
        const float Pace = 10; // km/h par clic
        static float Kmh => (float)Catalogue.Cars.F("KMH");

        readonly Hud _hud;
        Vehicule _car;
        public readonly Volant Wheel = new Volant();
        readonly Compteur _speedo = new Compteur();
        public readonly Pedale Go, Brake;
        readonly Verre _bar, _side, _lights, _guard;
        Verre _dial;
        readonly Pile _grid;
        readonly List<Button> _buttons = new List<Button>(), _blink = new List<Button>();
        readonly Button _auto, _reverse, _pointer, _latch, _doors, _beam;
        float _speed = 30, _px, _top;
        bool _fullStop, _sceneGas, _sceneStop, _cruise, _back;

        public PosteConduite(Hud hud)
        {
            _hud = hud;
            name = "conduite";
            this.Stretch().Ghost();
            Brake = new Pedale("brake", "Freiner. Maintenu à l'arrêt : reculer", "Freiner");
            Go = new Pedale("gas", "Accélérer", "Accélérer");
            bool low = Appareil.Mobile;
            foreach (var p in new[] { Brake, Go }) { p.B.style.width = 84; p.B.style.height = low ? 108 : 124; }
            _auto = Ui.IconButton("cruise", "Allure automatique : garde la vitesse choisie sans rien maintenir", () => Auto(!_cruise), "30 km/h");
            _auto.style.width = 90;
            Button Small(string icon, string hint, float by) { var b = Ui.IconButton(icon, hint, () => Change(by), "", 18); b.style.width = b.style.minWidth = 43; b.style.height = 44; return b; }
            Ui.Straight = true;
            var pace = Ui.Col(6, _auto, Ui.Row(4, Small("minus", "Allure automatique : moins vite", -Pace), Small("plus", "Allure automatique : plus vite", Pace)));
            _bar = Put(new Verre(Ui.Row(10, Wheel, pace, Brake.B, Go.B), 34, 12, 0.6f));
            Ui.Straight = false;
            _pointer = Ui.IconButton("pointer", "La voiture suit le pointeur. Clic gauche : accélérer, clic droit : freiner", () => { Reglages.Put("drive_pointer", !Reglages.B("drive_pointer")); }, "Pointeur");
            _reverse = Ui.IconButton("reverse", "Marche arrière", () => _reverse.Pressed(_back = !_back), "Reculer");
            _latch = Ui.IconButton("latch", "Sans maintenir : un clic accélère, un clic freine, et le volant reste où vous le laissez", () => Reglages.Put("drive_latch", !Reglages.B("drive_latch")), "Un clic");
            _doors = Ui.IconButton("door", "Ouvrir ou fermer les portes et la rampe. Elles s'ouvrent aussi toutes seules à l'arrêt", ToggleDoors, "Portes");
            _grid = Ui.Flow(6);
            foreach (var b in new[] {
                Ui.IconButton("exit", "Sortir de la voiture", Leave, "Sortir"), _doors, _reverse, low ? null : _pointer, _latch,
                Ui.IconButton("camera", "Changer de vue : normale, éloignée, rapprochée, conducteur", () => _hud.Toast(_hud.World.Rig.NextCarView()), "Caméra"),
                Ui.IconButton("garage", "Ranger la voiture et revenir près du garage", async () => { if (await _hud.World.CarHome()) _hud.Toast("Votre voiture est au garage"); }, "Ranger") })
            {
                if (b == null) continue;
                _buttons.Add(b);
                _grid.Put(b);
            }
            _side = Put(new Verre(_grid, 30, 10));
            Ui.Straight = true;
            var row = Ui.Row(6);
            Ui.Straight = false;
            Button Lamp(string icon, string hint, int side)
            {
                // Un second clic éteint. Le clignotant s'éteint aussi tout seul à la fin du virage.
                var b = Ui.IconButton(icon, hint, () => _car?.Signal(_car.Data.I("blink") == side ? 0 : side));
                b.userData = side;
                _blink.Add(b);
                return b;
            }
            _beam = Ui.IconButton("beam", "Phares : automatiques, allumés ou éteints", () => _car?.Signal(_car.Data.I("blink"), (_car.Data.I("beam") + 1) % 3), "Auto", 20);
            row.Put(Lamp("blink_left", "Clignotant gauche", 1), Lamp("hazard", "Feux de détresse", 3), _beam, Lamp("blink_right", "Clignotant droit", 2));
            _lights = Put(new Verre(row, 26, 8));
            _guard = Put(new Verre(Ui.Label("Freinage automatique", 14, 600), 20, 10, 0.75f));
            _guard.Ghost();
            Reglages.Changed += OnPref;
            OnPref("drive_latch");
            this.Show(false);
        }

        T Put<T>(T e) where T : VisualElement
        {
            e.style.position = Position.Absolute;
            Add(e);
            return e;
        }

        /// Panneaux affichés, pour vérifier qu'ils tiennent à l'écran.
        public IEnumerable<VisualElement> Panels => new VisualElement[] { _bar, _side, _lights, _dial };

        void OnPref(string key)
        {
            _pointer.Pressed(Reglages.B("drive_pointer"));
            if (key != "drive_latch") return;
            bool on = Reglages.B("drive_latch");
            _latch.Pressed(on);
            Go.Latch = Wheel.Keep = on;
            if (!on) Go.Set(false);
        }

        public void Begin(Vehicule c)
        {
            _car = c;
            _top = Mathf.Ceil(c.Top * Kmh * 1.12f / 20) * 20;
            _fullStop = _sceneGas = _sceneStop = _cruise = _back = false;
            _auto.Pressed(false);
            _reverse.Pressed(false);
            Go.Set(false);
            Brake.Set(false);
            Wheel.Drop();
            Wheel.Turn = 0;
            _doors.Show(c.M.Kind == "bus");
            this.Show(true);
            _px = 0;
        }

        public void Finish()
        {
            this.Show(false);
            Wheel.Drop();
            _car = null;
        }

        /// `left` : place prise par la barre de chat.
        public void Lay(float left)
        {
            var view = Hud.View;
            float edge = Appareil.Mobile ? 8 : 16, bw = 124 + 90 + 84 * 2 + 30 + 24, bh = 124 + 24; // la hauteur du volant
            // Sur un téléphone étroit, le poste passe au-dessus de la barre de chat.
            float barY = view.y - bh - edge, barX = view.x - bw - edge;
            if (barX < left + 8) barY -= 70;
            (_bar.style.left, _bar.style.top) = (barX, barY);
            float gap = barX - left, px = Mathf.Clamp(Mathf.Min(gap - 40, view.y * 0.3f), Appareil.Mobile ? 96 : 120, 168), dial = px + 16;
            if (px != _px)
            {
                _px = px;
                _dial?.RemoveFromHierarchy();
                _speedo.Fit(px, _top);
                _dial = Put(new Verre(_speedo, dial * 0.5f, 8, 0.6f));
                _dial.Ghost();
            }
            // Le compteur se range entre le chat et le poste, sinon à gauche du poste, au-dessus du chat.
            bool between = gap > dial + 8;
            var at = between ? new Vector2(left + (gap - dial) * 0.5f, view.y - dial - edge) : new Vector2(barX - dial - 8, Mathf.Min(barY + (bh - dial) * 0.5f, view.y - 78 - edge - dial));
            (_dial.style.left, _dial.style.top) = (at.x, at.y);
            int shown = 0;
            foreach (var b in _buttons) if (b.Shown()) shown++;
            const float tall = 56;
            // Fenêtre basse : la barre latérale passe sur plusieurs colonnes.
            int cols = 1;
            float High(int c) => Mathf.CeilToInt(shown / (float)c) * (tall + 6) - 6 + 20;
            while (cols < shown && High(cols) > barY - 10 - edge) cols++;
            foreach (var b in _buttons) { b.style.width = 82; b.style.height = b.style.minHeight = tall; }
            _grid.style.width = cols * 88 + 4;
            float sideW = cols * 88 - 2 + 20 + 6;
            (_side.style.left, _side.style.top, _side.style.width) = (view.x - sideW - edge, Mathf.Max(edge, (barY - High(cols)) * 0.5f), sideW);
            float lights = 4 * 52 + 18 + 30, ly = barY - 74, lx = barX;
            // Jamais sous la barre latérale.
            if (lx + lights > view.x - sideW - edge - 8 && ly + 74 > Mathf.Max(edge, (barY - High(cols)) * 0.5f)) lx = Mathf.Max(edge, view.x - sideW - edge - 8 - lights);
if (lx < at.x + dial + 6 && ly + 74 > at.y) at.x = Mathf.Max(between ? left + 2 : edge, lx - dial - 8);
            (_dial.style.left, _dial.style.top) = (at.x, at.y);
            (_lights.style.left, _lights.style.top) = (lx, ly);
            (_guard.style.left, _guard.style.top) = ((view.x - 190) * 0.5f, 96);
        }

        void Auto(bool on)
        {
            _cruise = on;
            _auto.Pressed(on);
            _fullStop = false;
            if (on && _car != null && Mathf.Abs(_car.Speed) * Kmh > _speed) _speed = Mathf.Round(Mathf.Abs(_car.Speed) * Kmh / Pace) * Pace;
            _auto.Q<Label>().text = _speed + " km/h";
        }

        void Change(float by)
        {
            _speed = Mathf.Clamp(_speed + by, Pace, _car != null ? Mathf.Max(Pace, Mathf.Floor(_car.Top * Kmh / Pace) * Pace) : 50);
            _cruise = true;
            _fullStop = false;
            _auto.Pressed(true);
            _auto.Q<Label>().text = _speed + " km/h";
        }

        void Halt()
        {
            _cruise = false;
            _auto.Pressed(false);
            Go.Set(false);
            _fullStop = true;
        }

        public void Leave() => _ = _hud.World.LeaveCar(Halt);

        void ToggleDoors()
        {
            if (_car == null) return;
            if (Mathf.Abs(_car.Speed) > 0.6f) { _hud.Toast(Catalogue.Texts.O("errors").S("bus_moving")); return; }
            _car.Door(!_car.Data.B("door"));
        }

        public void Step(float dt, bool typing)
        {
            if (_car == null) return;
            bool pointing = MondeVue.Conduit, blocked = _hud.Window != null || typing;
            var m = Mouse.current;
            var at = Appareil.Pointeur;
            bool over = at == null || _hud.Over(at.Value);
            if (m != null && pointing)
            {
                // Boutons de la souris sur le décor.
                if (m.leftButton.wasPressedThisFrame && !over)
                {
                    if (Go.Latch) Go.Set(!Go.Down);
                    else _sceneGas = true;
                }
                if (m.rightButton.wasPressedThisFrame && !over) _sceneStop = true;
            }
            if (m == null || !m.leftButton.isPressed) _sceneGas = false;
            if (m == null || !m.rightButton.isPressed) _sceneStop = false;
            var k = Keyboard.current;
            bool Key(params Key[] all) { if (blocked || k == null) return false; foreach (var q in all) if (k[q].isPressed) return true; return false; }
            float keys = (Key(UnityEngine.InputSystem.Key.D, UnityEngine.InputSystem.Key.RightArrow) ? 1 : 0) - (Key(UnityEngine.InputSystem.Key.A, UnityEngine.InputSystem.Key.LeftArrow) ? 1 : 0);
            bool up = Key(UnityEngine.InputSystem.Key.W, UnityEngine.InputSystem.Key.UpArrow), down = Key(UnityEngine.InputSystem.Key.S, UnityEngine.InputSystem.Key.DownArrow, UnityEngine.InputSystem.Key.Space);
            Wheel.Follow = pointing && !Wheel.Held;
            if (keys != 0) Wheel.Turn = Mathf.MoveTowards(Wheel.Turn, keys, dt * 4);
            else if (Wheel.Follow) Wheel.Turn = over || !Application.isFocused && !Options.Has("save") ? 0 : Aim(at.Value.x);
            Wheel.Step(dt);
            bool braking = Brake.Down || _sceneStop || down;
            if (braking && Go.Latch) { Go.Set(false); _fullStop = true; }
            if (braking)
            {
                // Un simple clic sur le frein pendant l'allure automatique arrête la voiture.
                if (_cruise) { Auto(false); _fullStop = true; }
            }
            else if (Go.Down || _sceneGas || up || _cruise || Mathf.Abs(_car.Speed) < 0.3f) _fullStop = false;
            _car.Steer = Wheel.Turn;
            _car.Gas = (Go.Down || _sceneGas || up) && !braking ? 1 : 0;
            _car.Stop = braking || _fullStop ? 1 : 0;
            _car.Back = _back;
            _car.Cruise = _cruise ? _speed / Kmh : -1;
            _speedo.Kmh = Mathf.Abs(_car.Speed) * Kmh;
            _speedo.Auto = _cruise ? _speed : -1;
            _speedo.Gear = _car.Speed < -0.25f || _back ? "R" : _car.Speed > 0.25f || _cruise ? "D" : "N";
            _speedo.Blink = _car.Data.I("blink");
            _speedo.Beam = Vehicule.Lit(_car.Data);
            _speedo.Step(dt);
            _guard.Show(_car.Guarding);
            _doors.Pressed(_car.Data.B("door"));
            foreach (var b in _blink) b.Pressed(_speedo.Blink == (int)b.userData);
            var beam = new[] { "Auto", "Allumés", "Éteints" }[Mathf.Clamp(_car.Data.I("beam"), 0, 2)];
            _beam.Q<Label>().Words(beam);
        }

        /// Écart du pointeur au milieu de l'écran, avec une zone neutre.
        static float Aim(float px)
        {
            float x = (px - Screen.width * 0.5f) / (Screen.width * 0.36f);
            return Mathf.Clamp(Mathf.Sign(x) * Mathf.Max(Mathf.Abs(x) - 0.06f, 0) / 0.94f, -1, 1);
        }
    }
}
