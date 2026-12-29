using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

namespace Yam
{
    /// Récolte express : déplacer le panier avec la souris, le doigt ou les flèches.
    public class Recolte : VisualElement
    {
        const float Time_ = 30;
        class Fruit { public float X, Y, V; public bool Rock; }
        class Bulle { public float X, Y, T; public Label L; }
        public int Score { get; private set; }
        /// Où placer le panier pour la prochaine igname (essais).
        public float Best => _drops.Where(d => !d.Rock && d.Y < 0.9f).OrderByDescending(d => d.Y).Select(d => d.X).DefaultIfEmpty(0.5f).First();
        readonly List<Fruit> _drops = new List<Fruit>();
        readonly List<Bulle> _pops = new List<Bulle>();
        readonly Label _count = Ui.Label("0 ignames", 24, 700), _clock = Ui.Label("30 s", 24, 700);
        float _left = Time_, _next = 0.4f, _x = 0.5f, _last;

        public Recolte(Action<int> finished)
        {
            style.height = 420;
            style.overflow = Overflow.Hidden;
            style.borderTopLeftRadius = style.borderTopRightRadius = style.borderBottomLeftRadius = style.borderBottomRightRadius = 22;
            style.backgroundColor = Catalogue.Col("a6dbd3");
            foreach (var l in new[] { _count, _clock })
            {
                l.style.position = Position.Absolute;
                l.style.top = 12;
                l.style.color = Ui.DarkInk;
                Add(l);
            }
            _count.style.left = _clock.style.right = 20;
            generateVisualContent += Draw;
            RegisterCallback<PointerMoveEvent>(e => _x = Mathf.Clamp(e.localPosition.x / contentRect.width, 0.06f, 0.94f));
            _last = Time.unscaledTime;
            IVisualElementScheduledItem job = null;
            job = schedule.Execute(() =>
            {
                float now = Time.unscaledTime;
                Step(Mathf.Min(now - _last, 0.1f));
                _last = now;
                if (_left > 0) return;
                job.Pause();
                finished(Score);
            }).Every(0);
        }

        void Step(float delta)
        {
            _left -= delta;
            var k = Keyboard.current;
            float axis = k == null ? 0 : (k.rightArrowKey.isPressed ? 1 : 0) - (k.leftArrowKey.isPressed ? 1 : 0);
            _x = Mathf.Clamp(_x + axis * delta * 1.1f, 0.06f, 0.94f);
            if ((_next -= delta) <= 0)
            {
                _next = Mathf.Lerp(0.42f, 0.62f, _left / Time_);
                _drops.Add(new Fruit { X = UnityEngine.Random.Range(0.08f, 0.92f), Y = -0.05f, V = UnityEngine.Random.Range(0.36f, 0.5f) * (1.5f - 0.5f * _left / Time_), Rock = UnityEngine.Random.value < 0.24f });
            }
            foreach (var d in _drops.ToList())
            {
                d.Y += d.V * delta;
                if (d.Y > 0.83f && d.Y < 0.93f && Mathf.Abs(d.X - _x) < 0.085f)
                {
                    _drops.Remove(d);
                    Score = d.Rock ? Mathf.Max(0, Score - 3) : Score + 1;
                    var l = Ui.Label(d.Rock ? "-3" : "+1", 26, 700);
                    l.style.position = Position.Absolute;
                    l.style.color = d.Rock ? Catalogue.Col("a3261c") : Ui.DarkInk;
                    Add(l);
                    _pops.Add(new Bulle { X = d.X, L = l });
                    Sons.Play(d.Rock ? "error" : "pop");
                }
                else if (d.Y > 1.1f) _drops.Remove(d);
            }
            foreach (var p in _pops.ToList())
            {
                p.T += delta;
                p.L.style.left = p.X * contentRect.width - 14;
                p.L.style.top = contentRect.height * 0.7f - p.T * 60;
                if (p.T <= 0.7f) continue;
                p.L.RemoveFromHierarchy();
                _pops.Remove(p);
            }
            _count.Words(Score + " ignames");
            _clock.Words(Mathf.CeilToInt(Mathf.Max(_left, 0)) + " s");
            MarkDirtyRepaint();
        }

        void Draw(MeshGenerationContext c)
        {
            float w = contentRect.width, h = contentRect.height;
            var p = c.painter2D;
            void Poly(string col, Vector2 at, params float[] q)
            {
                p.fillColor = Catalogue.Col(col);
                p.BeginPath();
                for (int i = 0; i < q.Length; i += 2) { var v = at + new Vector2(q[i], q[i + 1]); if (i == 0) p.MoveTo(v); else p.LineTo(v); }
                p.ClosePath();
                p.Fill();
            }
            void Line(Color col, float wide, Vector2 a, Vector2 b)
            {
                p.strokeColor = col;
                p.lineWidth = wide;
                p.BeginPath();
                p.MoveTo(a);
                p.LineTo(b);
                p.Stroke();
            }
            void Hill(string col, float x, float rx, float ry)
            {
                var q = new float[50];
                for (int i = 0; i < 25; i++) { float a = Mathf.PI * (1 + i / 24f); q[i * 2] = Mathf.Cos(a) * rx * w; q[i * 2 + 1] = Mathf.Sin(a) * ry * h; }
                Poly(col, new Vector2(x * w, h * 0.93f), q);
            }
            p.fillColor = Catalogue.Col("ffe6a6");
            p.BeginPath();
            p.Arc(new Vector2(w * 0.84f, h * 0.18f), 34, 0, 360);
            p.Fill();
            Hill("8fcb82", 0.25f, 0.25f, 0.26f);
            Hill("7dbd6c", 0.7f, 0.3f, 0.17f);
            Poly("86583f", Vector2.zero, 0, h * 0.92f, w, h * 0.92f, w, h, 0, h);
            foreach (var d in _drops)
            {
                var at = new Vector2(d.X * w, d.Y * h);
                if (d.Rock)
                {
                    Poly("6d6172", at, -17, 6, -11, -11, 4, -15, 17, -3, 12, 12, -9, 13);
                    Line(new Color(1, 1, 1, 0.3f), 3, at + new Vector2(-8, -7), at + new Vector2(3, -10));
                }
                else Icone.Yam(p, at, 17, Catalogue.Col("e07b45"));
            }
            var b = new Vector2(_x * w, h * 0.88f);
            Poly("b97a4a", b, -46, -18, 46, -18, 34, 24, -34, 24);
            for (int i = 0; i < 3; i++) Line(Catalogue.Col("99603a"), 3, b + new Vector2(-42 + i * 3, -6 + i * 11), b + new Vector2(42 - i * 3, -6 + i * 11));
            Line(Catalogue.Col("e2b27c"), 8, b + new Vector2(-48, -18), b + new Vector2(48, -18));
        }
    }

    /// Mémo : huit paires de meubles à retrouver.
    public class Memo : VisualElement
    {
        static readonly string[] Picks = { "fauteuil", "plante", "borne", "lit", "jukebox", "tele", "lampe", "aquarium" };
        class Carte { public string Id; public Button B; public VisualElement Back, Pic; }
        readonly List<Carte> _cards = new List<Carte>(), _open = new List<Carte>();
        readonly Label _status = Ui.Label("", 17, 600);
        readonly Action<int> _finished;
        int _moves, _found;
        bool _busy;

        public Memo(Action<int> finished)
        {
            _finished = finished;
            var grid = Ui.Flow(10);
            var deck = Picks.Concat(Picks).OrderBy(_ => UnityEngine.Random.value).ToList();
            for (int i = 0; i < deck.Count; i++)
            {
                var c = new Carte { Id = deck[i], Back = new Icone("star", 34, "prune"), Pic = Apercu.Furniture(deck[i], 76, 104) };
                c.B = Ui.Button("", () => Flip(c)).Size(84, 112);
                c.B.style.paddingLeft = c.B.style.paddingRight = 0;
                c.B.style.alignItems = Align.Center;
                c.B.style.justifyContent = Justify.Center;
                c.B.name = "Carte " + (i + 1);
                c.B.userData = deck[i];
                c.Pic.Show(false);
                c.B.Add(c.Back);
                c.B.Add(c.Pic);
                _cards.Add(c);
                grid.Put(c.B);
            }
            Add(Ui.Col(10, _status, grid));
            Tell();
        }

        void Tell() => _status.Words($"Paires : {_found} sur {Picks.Length}, essais : {_moves}");

        void Turn(Carte c, bool on)
        {
            c.Pic.Show(on);
            c.Back.Show(!on);
            c.B.Pressed(on);
        }

        void Flip(Carte c)
        {
            if (_busy || c.Pic.Shown()) return;
            Turn(c, true);
            _open.Add(c);
            if (_open.Count < 2) return;
            _moves++;
            if (_open[0].Id == _open[1].Id)
            {
                _found++;
                Sons.Play("coin");
                _open.Clear();
                Tell();
                if (_found == Picks.Length) schedule.Execute(() => _finished(Mathf.Max(10, 50 - 2 * Mathf.Max(0, _moves - 10)))).StartingIn(500);
                return;
            }
            _busy = true;
            Tell();
            schedule.Execute(() =>
            {
                foreach (var o in _open) Turn(o, false);
                _open.Clear();
                _busy = false;
            }).StartingIn(800);
        }
    }

    /// Fusion : pousser les tuiles numérotées, au clavier, au doigt ou avec les flèches à l'écran.
    public class Fusions : VisualElement
    {
        const float Gap = 8, Slide = 0.09f;
        static readonly string[] Tones = { "fff1dc", "ffe0b0", "ffc888", "ffab6b", "ff8f5a", "f2708a", "d95aa0", "b04fb3", "8446b0", "5d3f9e", "2f8f7a" };

        public readonly Fusion Rules;
        public readonly StringBuilder Moves = new StringBuilder();
        readonly VisualElement _board = new VisualElement();
        readonly Label _score = Ui.Label("0", 26, 700), _say = Ui.Label("Atteignez 2048 pour gagner 5 YAMS.", 15, 600);
        readonly Label[] _tiles = new Label[16];
        readonly float _cell;
        readonly Action _won, _over;
        IVisualElementScheduledItem _settle;
        Vector2 _from;
        bool _drag, _done;

        public Fusions(string token, float side, Action won, Action over)
        {
            Rules = new Fusion(token);
            (_won, _over) = (won, over);
            _cell = (side - Gap * 5) / 4;
            _board.Size(side, side);
            _board.name = "Grille";
            Round(_board, 16);
            _board.style.backgroundColor = Catalogue.Col("4a2f57");
            for (int i = 0; i < 16; i++)
            {
                var hole = Place(new VisualElement(), i);
                hole.style.backgroundColor = new Color(1, 1, 1, 0.12f);
                _board.Add(hole);
            }
            _board.RegisterCallback<PointerDownEvent>(e => { _drag = true; _from = e.position; _board.CapturePointer(e.pointerId); e.StopPropagation(); });
            _board.RegisterCallback<PointerUpEvent>(e => { _drag = false; _board.ReleasePointer(e.pointerId); e.StopPropagation(); });
            _board.RegisterCallback<PointerMoveEvent>(e =>
            {
                if (!_drag) return;
                e.StopPropagation();
                var d = (Vector2)e.position - _from;
                if (Mathf.Max(Mathf.Abs(d.x), Mathf.Abs(d.y)) < 28) return;
                _drag = false;
                Go(Mathf.Abs(d.x) > Mathf.Abs(d.y) ? d.x > 0 ? 'd' : 'g' : d.y > 0 ? 'b' : 'h');
            });
            Button Arrow(string text, char way, float turn)
            {
                var icon = new Icone("left", 26);
                icon.style.rotate = new Rotate(turn);
                var b = Ui.Button("", () => Go(way)).Size(56, 52);
                b.name = text;
                b.tooltip = text;
                b.style.paddingLeft = b.style.paddingRight = 0;
                b.style.alignItems = Align.Center;
                b.style.justifyContent = Justify.Center;
                b.focusable = false; // les flèches du clavier restent au jeu
                b.Add(icon);
                return b;
            }
            Ui.Straight = true;
            var arrows = Ui.Col(6, Arrow("Vers le haut", 'h', 90), Ui.Row(6, Arrow("Vers la gauche", 'g', 0), Arrow("Vers le bas", 'b', -90), Arrow("Vers la droite", 'd', 180)));
            Ui.Straight = false;
            arrows.style.alignItems = Align.Center;
            _say.style.whiteSpace = WhiteSpace.Normal;
            var side_ = Ui.Col(10, Ui.Label("Score", 15), _score, _say, arrows);
            side_.style.width = 190;
            Add(Ui.Row(18, _board, side_));
            Show();
            schedule.Execute(Keys).Every(0);
        }

        static void Round(VisualElement e, float r) => e.style.borderTopLeftRadius = e.style.borderTopRightRadius = e.style.borderBottomLeftRadius = e.style.borderBottomRightRadius = r;

        T Place<T>(T e, int i) where T : VisualElement
        {
            e.style.position = Position.Absolute;
            e.style.width = e.style.height = _cell;
            Move(e, i);
            Round(e, 10);
            e.pickingMode = PickingMode.Ignore;
            return e;
        }

        void Move(VisualElement e, int i)
        {
            e.style.left = Gap + i % 4 * (_cell + Gap);
            e.style.top = Gap + i / 4 * (_cell + Gap);
        }

        void Keys()
        {
            var k = Keyboard.current;
            if (k == null) return;
            if (k.upArrowKey.wasPressedThisFrame || k.wKey.wasPressedThisFrame) Go('h');
            else if (k.downArrowKey.wasPressedThisFrame || k.sKey.wasPressedThisFrame) Go('b');
            else if (k.leftArrowKey.wasPressedThisFrame || k.aKey.wasPressedThisFrame) Go('g');
            else if (k.rightArrowKey.wasPressedThisFrame || k.dKey.wasPressedThisFrame) Go('d');
        }

        public void Go(char way)
        {
            if (_done || panel == null) return;
            if (_settle != null) Show(); // coup précédent encore en mouvement
            bool had = Rules.Won;
            int score = Rules.Score;
            var to = Rules.Push(way);
            if (to == null) return;
            if (!had) Moves.Append(way); // après la victoire, plus rien n'est à vérifier
            bool calm = Reglages.Calm;
            for (int i = 0; i < 16; i++)
            {
                if (_tiles[i] == null || to[i] == i) continue;
                var t = _tiles[i];
                if (!calm)
                {
                    t.style.transitionProperty = new List<StylePropertyName> { "left", "top" };
                    t.style.transitionDuration = new List<TimeValue> { new TimeValue(Slide) };
                }
                Move(t, to[i]);
            }
            if (Rules.Score > score) Sons.Play("pop");
            if (calm) Show(); else _settle = schedule.Execute(Show).StartingIn((long)(Slide * 1000));
            if (Rules.Won && !had)
            {
                _say.Words("2048 ! Continuez pour le plaisir.");
                _won();
            }
            if (!Rules.Stuck) return;
            _done = true;
            schedule.Execute(() => _over()).StartingIn(900);
        }

        void Show()
        {
            _settle?.Pause();
            _settle = null;
            _score.Words(Ui.Count(Rules.Score));
            for (int i = 0; i < 16; i++)
            {
                _tiles[i]?.RemoveFromHierarchy();
                _tiles[i] = null;
                int v = Rules.Cells[i];
                if (v == 0) continue;
                var l = _tiles[i] = Place(Ui.Label((1 << v).ToString(), v < 7 ? 34 : v < 10 ? 29 : v < 14 ? 24 : 19, 700), i);
                l.style.unityTextAlign = TextAnchor.MiddleCenter;
                l.style.color = v < 7 ? Ui.DarkInk : Color.white;
                l.style.backgroundColor = Catalogue.Col(Tones[Mathf.Min(v, Tones.Length) - 1]);
                _board.Add(l);
                if (i != Rules.Fresh || Reglages.Calm || Moves.Length == 0) continue;
                l.style.scale = new Scale(Vector3.one * 0.6f);
                l.schedule.Execute(() =>
                {
                    l.style.transitionProperty = new List<StylePropertyName> { "scale" };
                    l.style.transitionDuration = new List<TimeValue> { new TimeValue(0.1f) };
                    l.style.scale = new Scale(Vector3.one);
                });
            }
        }
    }
}
