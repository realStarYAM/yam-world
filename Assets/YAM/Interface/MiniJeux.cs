using System;
using System.Collections.Generic;
using System.Linq;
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
            _count.text = Score + " ignames";
            _clock.text = Mathf.CeilToInt(Mathf.Max(_left, 0)) + " s";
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

        void Tell() => _status.text = $"Paires : {_found} sur {Picks.Length}, essais : {_moves}";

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
}
