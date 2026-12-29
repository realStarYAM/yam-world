using System;
using UnityEngine;
using UnityEngine.UIElements;

namespace Yam
{
    /// Pictogrammes vectoriels dessinés dans une grille de 24 x 24. Leur couleur suit celle du texte.
    public class Icone : VisualElement
    {
        const float Pi = Mathf.PI, Tau = 2 * Mathf.PI;
        string _kind;
        public string Kind { get => _kind; set { if (_kind == value) return; _kind = value; MarkDirtyRepaint(); } }
        Painter2D _p;
        float _s;
        Vector2 _o;
        Color _ink;

        public Icone(string kind, float px = 24, string tone = "")
        {
            _kind = kind;
            style.width = style.height = px;
            style.flexShrink = 0;
            pickingMode = PickingMode.Ignore;
            if (tone != "") AddToClassList(tone);
            generateVisualContent += Draw;
        }

        Vector2 At(float x, float y) => _o + new Vector2(x, y) * _s;

        void L(bool closed, float w, params float[] q)
        {
            _p.strokeColor = _ink;
            _p.lineWidth = w * _s;
            _p.BeginPath();
            _p.MoveTo(At(q[0], q[1]));
            for (int i = 2; i < q.Length; i += 2) _p.LineTo(At(q[i], q[i + 1]));
            if (closed) _p.ClosePath();
            _p.Stroke();
        }
        void L(params float[] q) => L(false, 2, q);
        void O(params float[] q) => L(true, 2, q);

        void Arc(float x, float y, float r, float from, float to, float w = 2, Color? col = null)
        {
            _p.strokeColor = col ?? _ink;
            _p.lineWidth = w * _s;
            _p.BeginPath();
            _p.Arc(At(x, y), r * _s, Angle.Radians(from), Angle.Radians(to));
            _p.Stroke();
        }
        void C(float x, float y, float r, float w = 2) => Arc(x, y, r, 0, Tau, w);

        void Dot(float x, float y, float r, Color? col = null)
        {
            _p.fillColor = col ?? _ink;
            _p.BeginPath();
            _p.Arc(At(x, y), r * _s, Angle.Radians(0), Angle.Radians(Tau));
            _p.Fill();
        }

        void Line(float x, float y, float x2, float y2, Color col, float w)
        {
            _p.strokeColor = col;
            _p.lineWidth = w * _s;
            _p.BeginPath();
            _p.MoveTo(At(x, y));
            _p.LineTo(At(x2, y2));
            _p.Stroke();
        }

        void Poly(Color col, params float[] q)
        {
            _p.fillColor = col;
            _p.BeginPath();
            _p.MoveTo(At(q[0], q[1]));
            for (int i = 2; i < q.Length; i += 2) _p.LineTo(At(q[i], q[i + 1]));
            _p.ClosePath();
            _p.Fill();
        }

        /// Une igname : corps, reflet et petite pousse.
        public static void Yam(Painter2D p, Vector2 c, float r, Color col)
        {
            Vector2 Turn(Vector2 v) { const float a = -0.45f; return new Vector2(v.x * Mathf.Cos(a) - v.y * Mathf.Sin(a), v.x * Mathf.Sin(a) + v.y * Mathf.Cos(a)); }
            p.fillColor = col;
            p.BeginPath();
            for (int i = 0; i < 26; i++)
            {
                float a = i * Tau / 26;
                var q = c + Turn(new Vector2(Mathf.Cos(a) * r * 1.15f, Mathf.Sin(a) * r * (0.78f + 0.16f * Mathf.Cos(a + 0.6f))));
                if (i == 0) p.MoveTo(q); else p.LineTo(q);
            }
            p.ClosePath();
            p.Fill();
            p.lineCap = LineCap.Round;
            p.strokeColor = new Color(1, 1, 1, 0.45f);
            p.lineWidth = r * 0.18f;
            p.BeginPath();
            p.Arc(c + new Vector2(-r * 0.1f, -r * 0.1f), r * 0.6f, Angle.Radians(Pi * 1.05f), Angle.Radians(Pi * 1.5f));
            p.Stroke();
            var tip = c + new Vector2(r * 0.95f, -r * 0.55f);
            p.strokeColor = Catalogue.Col("5c9a4c");
            p.lineWidth = r * 0.24f;
            p.BeginPath();
            p.MoveTo(tip);
            p.LineTo(tip + new Vector2(r * 0.4f, -r * 0.45f));
            p.Stroke();
        }

        void Draw(MeshGenerationContext c)
        {
            _p = c.painter2D;
            _p.lineCap = LineCap.Round;
            _p.lineJoin = LineJoin.Round;
            _s = Mathf.Min(contentRect.width, contentRect.height) / 24;
            _o = (contentRect.size - Vector2.one * 24 * _s) * 0.5f;
            _ink = resolvedStyle.color;
            switch (_kind)
            {
                case "map": O(3, 6, 9, 3.5f, 15, 6, 21, 3.5f, 21, 18, 15, 20.5f, 9, 18, 3, 20.5f); L(9, 3.5f, 9, 18); L(15, 6, 15, 20.5f); break;
                case "shirt": O(8, 3.5f, 3, 7, 5, 11, 7.5f, 10, 7.5f, 20.5f, 16.5f, 20.5f, 16.5f, 10, 19, 11, 21, 7, 16, 3.5f, 14, 5.5f, 10, 5.5f); break;
                case "home": L(3, 11.5f, 12, 3.5f, 21, 11.5f); L(5.5f, 10, 5.5f, 20, 18.5f, 20, 18.5f, 10); L(10, 20, 10, 14, 14, 14, 14, 20); break;
                case "shop": O(5, 8, 19, 8, 20, 20.5f, 4, 20.5f); Arc(12, 8, 4, Pi, Tau); break;
                case "game": case "games": O(7, 7, 17, 7, 21, 12, 20.5f, 18, 17.5f, 18, 15, 15, 9, 15, 6.5f, 18, 3.5f, 18, 3, 12); L(8.5f, 9.5f, 8.5f, 12.5f); L(7, 11, 10, 11); Dot(15.8f, 11, 1.4f); break;
                case "note": case "music": L(9, 18, 9, 5.5f, 19, 3.5f, 19, 16); Dot(6.6f, 18, 2.6f); Dot(16.6f, 16, 2.6f); break;
                case "play": Poly(_ink, 7.5f, 4.5f, 19.5f, 12, 7.5f, 19.5f); break;
                case "pause": Line(8.5f, 6, 8.5f, 18, _ink, 3.4f); Line(15.5f, 6, 15.5f, 18, _ink, 3.4f); break;
                case "next": Poly(_ink, 5, 5.5f, 15, 12, 5, 18.5f); Line(18.5f, 6, 18.5f, 18, _ink, 2.6f); break;
                case "prev": Poly(_ink, 19, 5.5f, 9, 12, 19, 18.5f); Line(5.5f, 6, 5.5f, 18, _ink, 2.6f); break;
                case "shuffle": L(3, 7, 7, 7, 15, 17, 20.5f, 17); L(3, 17, 7, 17, 9.3f, 14.2f); L(12.7f, 9.8f, 15, 7, 20.5f, 7); L(18, 4.5f, 20.5f, 7, 18, 9.5f); L(18, 14.5f, 20.5f, 17, 18, 19.5f); break;
                case "repeat": L(4, 11.5f, 4, 9, 6, 7, 19.5f, 7); L(17, 4.5f, 19.5f, 7, 17, 9.5f); L(20, 12.5f, 20, 15, 18, 17, 4.5f, 17); L(7, 14.5f, 4.5f, 17, 7, 19.5f); break;
                case "star": O(12, 3, 14.7f, 9, 21, 9.7f, 16.3f, 14, 17.6f, 20.5f, 12, 17.2f, 6.4f, 20.5f, 7.7f, 14, 3, 9.7f, 9.3f, 9); break;
                case "shield": O(12, 3, 20, 6, 19.4f, 13, 16.5f, 18, 12, 21, 7.5f, 18, 4.6f, 13, 4, 6); L(8.5f, 12, 11, 14.5f, 15.5f, 9.5f); break;
                case "smile": C(12, 12, 9); Dot(9, 10, 1.4f); Dot(15, 10, 1.4f); Arc(12, 12.5f, 4.4f, 0.35f, Pi - 0.35f); break;
                case "chat": O(4, 5, 20, 5, 20, 16, 11, 16, 7, 20, 7, 16, 4, 16); foreach (float x in new[] { 8.5f, 12, 15.5f }) Dot(x, 10.5f, 1.3f); break;
                case "send": O(3.5f, 12, 20.5f, 4, 15, 20.5f, 11.5f, 13); break;
                case "close": L(6, 6, 18, 18); L(18, 6, 6, 18); break;
                case "left": L(15, 5, 8, 12, 15, 19); break;
                case "right": L(9, 5, 16, 12, 9, 19); break;
                case "rotate": Arc(12, 12, 7.5f, -Pi * 0.35f, Pi * 1.35f); L(12.5f, 2.5f, 15.6f, 5.4f, 12.2f, 8.2f); break;
                case "seat": L(7, 3.5f, 7, 13, 17, 13, 17, 20.5f); L(7, 13, 7, 20.5f); break;
                case "box": O(4, 8, 12, 4, 20, 8, 20, 17, 12, 21, 4, 17); L(4, 8, 12, 12, 20, 8); L(12, 12, 12, 21); break;
                case "plus": L(12, 5, 12, 19); L(5, 12, 19, 12); break;
                case "minus": L(5, 12, 19, 12); break;
                case "turn_left": case "turn_right":
                    float m = _kind == "turn_right" ? 1 : -1;
                    var pts = new float[26];
                    for (int i = 0; i < 13; i++) { float a = Pi * (0.95f + i * 0.09f); pts[i * 2] = 12 + m * Mathf.Cos(a) * 8; pts[i * 2 + 1] = 14 + Mathf.Sin(a) * 6.5f; }
                    L(pts);
                    L(12 + m * 4.6f, 12.6f, 12 + m * 8.6f, 13.8f, 12 + m * 9.6f, 9.6f);
                    break;
                case "center": C(12, 12, 6); L(12, 2.5f, 12, 7); L(12, 17, 12, 21.5f); L(2.5f, 12, 7, 12); L(17, 12, 21.5f, 12); break;
                case "camera": O(3.5f, 7, 15, 7, 15, 17.5f, 3.5f, 17.5f); L(15, 11, 20.5f, 8, 20.5f, 16.5f, 15, 13.5f); break;
                case "run": Dot(15, 4.6f, 2.2f); L(13.5f, 8.5f, 10.5f, 13.5f, 14, 16, 12.5f, 21); L(10.5f, 13.5f, 8, 17, 4, 17); L(7, 10.5f, 9.5f, 7.8f, 13.5f, 8.5f, 16, 11.5f, 19, 11); break;
                case "keyboard": O(2.5f, 6.5f, 21.5f, 6.5f, 21.5f, 17.5f, 2.5f, 17.5f); foreach (float x in new[] { 6f, 10, 14, 18 }) Dot(x, 10, 1.1f); L(8, 14.2f, 16, 14.2f); break;
                case "person": C(12, 7.5f, 4.2f); L(4.5f, 20.5f, 5.5f, 16.5f, 8.5f, 14.5f, 15.5f, 14.5f, 18.5f, 16.5f, 19.5f, 20.5f); break;
                case "import": L(12, 3.5f, 12, 14.5f); L(7.5f, 10, 12, 14.5f, 16.5f, 10); L(4, 16, 4, 20.5f, 20, 20.5f, 20, 16); break;
                case "spin": Arc(12, 12, 8, -Pi * 0.1f, Pi * 1.55f); L(9.2f, 2.4f, 12.6f, 4.1f, 10.4f, 7.2f); break;
                case "car": O(3, 16.5f, 3, 12, 6, 11, 8, 6.5f, 16, 6.5f, 18.5f, 11, 21, 12, 21, 16.5f); C(7.5f, 17, 2.2f); C(16.5f, 17, 2.2f); break;
                case "garage": L(3, 20.5f, 3, 9, 12, 3.5f, 21, 9, 21, 20.5f); L(7, 20.5f, 7, 12, 17, 12, 17, 20.5f); L(7, 16, 17, 16); break;
                case "exit": L(13, 4, 5, 4, 5, 20, 13, 20); L(10, 12, 20.5f, 12); L(16.5f, 8, 20.5f, 12, 16.5f, 16); break;
                case "door": O(4, 4, 20, 4, 20, 20, 4, 20); L(12, 4, 12, 20); L(9, 9, 6.5f, 12, 9, 15); L(15, 9, 17.5f, 12, 15, 15); break;
                case "latch": L(9, 12, 9, 4.5f, 12, 4.5f, 12, 11, 18, 12.5f, 18, 17, 16, 20.5f, 9.5f, 20.5f, 5.5f, 14.5f, 9, 14); L(15, 4, 17, 6, 21, 2.5f); break;
                case "wrench": L(4, 20, 13, 11); Arc(16.2f, 7.8f, 4.6f, -0.3f, Pi * 1.55f, 3); break;
                case "reverse": L(8, 5, 3.5f, 9.5f, 8, 14); L(3.5f, 9.5f, 15, 9.5f, 20, 13, 20, 19.5f); break;
                case "pointer": O(5, 3.5f, 19, 11, 12.7f, 13, 9.5f, 19.5f); break;
                case "gas": L(7, 18, 12, 13, 17, 18); L(7, 11, 12, 6, 17, 11); break;
                case "brake": C(12, 12, 8.5f); L(false, 3, 8.5f, 12, 15.5f, 12); break;
                case "cruise": Arc(12, 14, 8.5f, Pi, Tau); L(12, 14, 16, 9); L(5, 19, 19, 19); break;
                case "blink_left": O(4, 12, 11.5f, 5, 11.5f, 9, 20, 9, 20, 15, 11.5f, 15, 11.5f, 19); break;
                case "blink_right": O(20, 12, 12.5f, 5, 12.5f, 9, 4, 9, 4, 15, 12.5f, 15, 12.5f, 19); break;
                case "hazard": O(12, 4, 21, 19.5f, 3, 19.5f); O(12, 10, 16, 16.8f, 8, 16.8f); break;
                case "beam": Arc(13, 12, 6.5f, -Pi * 0.5f, Pi * 0.5f); L(13, 5.5f, 13, 18.5f); foreach (float y in new[] { 7.5f, 12, 16.5f }) L(10, y, 3.5f, y + 1.5f); break;
                case "iams":
                    // Pièce argentée : tranche sombre, face claire, reflet blanc.
                    Dot(12, 12, 10, Catalogue.Col("7a8394"));
                    Dot(12, 11.4f, 9.6f, Catalogue.Col("dfe4ec"));
                    Arc(12, 11.4f, 7, 0, Tau, 1.4f, Catalogue.Col("a3acba"));
                    Arc(12, 11.4f, 8.5f, Pi * 1.05f, Pi * 1.45f, 1.5f, Color.white);
                    var ink = _ink;
                    _ink = Catalogue.Col("4a5160");
                    L(false, 1.8f, 9.4f, 7.8f, 14.6f, 7.8f);
                    L(false, 1.8f, 12, 7.8f, 12, 15);
                    L(false, 1.8f, 9.4f, 15, 14.6f, 15);
                    _ink = ink;
                    break;
                case "menu": foreach (float x in new[] { 6.5f, 17.5f }) foreach (float y in new[] { 6.5f, 17.5f }) C(x, y, 3.2f); Dot(12, 12, 1.8f); break;
                case "yamin": L(false, 2.6f, 5.5f, 6, 12, 13, 18.5f, 6); L(false, 2.6f, 12, 13, 12, 20.5f); Dot(5.5f, 4.6f, 2.4f); Dot(18.5f, 4.6f, 2.4f); break;
                case "photo": O(3, 8, 7.5f, 8, 9, 5, 15, 5, 16.5f, 8, 21, 8, 21, 19, 3, 19); C(12, 13.2f, 3.8f); break;
                case "album": O(6, 3.5f, 20.5f, 3.5f, 20.5f, 16.5f, 6, 16.5f); L(3.5f, 7.5f, 3.5f, 20, 17, 20); L(8, 14, 12, 9, 15, 12.5f, 16.5f, 11, 18.5f, 13.5f); break;
                case "up": L(5, 15, 12, 8, 19, 15); break;
                case "down": L(5, 9, 12, 16, 19, 9); break;
                case "back": L(9, 5, 4, 10, 9, 15); L(4, 10, 15, 10, 20, 14, 20, 19.5f); break;
                case "gear": C(12, 12, 3.4f); C(12, 12, 6.6f); for (int i = 0; i < 8; i++) { float a = i * Pi / 4; L(12 + 7.4f * Mathf.Cos(a), 12 + 7.4f * Mathf.Sin(a), 12 + 9.2f * Mathf.Cos(a), 12 + 9.2f * Mathf.Sin(a)); } break;
                case "help": C(12, 12, 9.2f); Arc(12, 9.6f, 2.9f, -Pi, Pi * 0.42f); L(12.6f, 12.3f, 12, 14); Dot(12, 17.2f, 1.4f); break;
                case "bag": O(5, 9, 19, 9, 20.5f, 20.5f, 3.5f, 20.5f); L(8, 9, 9, 4, 15, 4, 16, 9); L(8, 14, 16, 14); break;
                case "hammer": L(4, 20.5f, 13, 11); O(10.5f, 7.5f, 14.5f, 3.5f, 20.5f, 9.5f, 16.5f, 13.5f); break;
                case "paw": Dot(12, 16, 4.2f); Dot(5.6f, 11.5f, 2.1f); Dot(9.2f, 7, 2.2f); Dot(14.8f, 7, 2.2f); Dot(18.4f, 11.5f, 2.1f); break;
                case "friends": C(8.5f, 8.5f, 3.4f); L(2.5f, 19.5f, 3.5f, 15.5f, 8.5f, 14.4f, 13.5f, 15.5f, 14.5f, 19.5f); Arc(16.2f, 8, 2.8f, -Pi * 0.6f, Pi * 0.6f); L(17, 13.8f, 20.5f, 15.4f, 21.5f, 19); break;
                case "book": O(4, 5, 12, 7, 20, 5, 20, 18, 12, 20, 4, 18); L(12, 7, 12, 20); L(6.8f, 9.5f, 9.4f, 10.2f); L(14.6f, 10.2f, 17.2f, 9.5f); break;
                case "lock": O(5, 11, 19, 11, 19, 20.5f, 5, 20.5f); L(8, 11, 8, 8); L(16, 11, 16, 8); Arc(12, 8, 4, Pi, Tau); Dot(12, 15.6f, 1.7f); break;
                case "mail": O(3, 6, 21, 6, 21, 18.5f, 3, 18.5f); L(3.6f, 7, 12, 13.5f, 20.4f, 7); break;
                case "cup": O(7, 4, 17, 4, 16, 11.5f, 12, 14, 8, 11.5f); L(7, 6, 3.6f, 6, 4.6f, 10, 7.6f, 10.6f); L(17, 6, 20.4f, 6, 19.4f, 10, 16.4f, 10.6f); L(12, 14, 12, 18); L(8, 20, 16, 20); break;
                case "podium": O(9, 7, 15, 7, 15, 20, 9, 20); L(9, 11.5f, 3, 11.5f, 3, 20, 9, 20); L(15, 14.5f, 21, 14.5f, 21, 20, 15, 20); Dot(12, 3.6f, 1.5f); break;
                case "gem": O(7, 4.5f, 17, 4.5f, 21, 10, 12, 20.5f, 3, 10); L(3, 10, 21, 10); L(9, 10, 12, 20, 15, 10); break;
                case "news": O(3.5f, 5, 17, 5, 17, 19.5f, 3.5f, 19.5f); L(17, 9, 20.5f, 9, 20.5f, 19.5f, 17, 19.5f); L(6.5f, 9, 14, 9); L(6.5f, 12.5f, 14, 12.5f); L(6.5f, 16, 11, 16); break;
                case "scroll": O(6, 3.5f, 18, 3.5f, 18, 17, 15, 20.5f, 6, 20.5f); L(9, 8, 15, 8); L(9, 12, 15, 12); L(9, 16, 12, 16); break;
                case "target": C(12, 12, 9); C(12, 12, 4.8f); Dot(12, 12, 1.7f); break;
                case "market": L(4, 10, 4, 20.5f, 20, 20.5f, 20, 10); O(5, 4, 19, 4, 21.5f, 10, 2.5f, 10); L(9, 20, 9, 14.5f, 15, 14.5f, 15, 20); break;
                case "gift": O(4, 9, 20, 9, 20, 20.5f, 4, 20.5f); L(12, 9, 12, 20.5f); L(4, 14, 20, 14); C(9.4f, 6.2f, 2.5f); C(14.6f, 6.2f, 2.5f); break;
                case "swap": L(4, 8, 19, 8); L(15.5f, 4.5f, 19, 8, 15.5f, 11.5f); L(20, 16, 5, 16); L(8.5f, 12.5f, 5, 16, 8.5f, 19.5f); break;
                case "bell": L(5, 17, 7, 14.5f, 7, 10); L(19, 17, 17, 14.5f, 17, 10); Arc(12, 10, 5, Pi, Tau); L(5, 17, 19, 17); L(12, 5, 12, 3.4f); Arc(12, 18, 2.4f, 0.2f, Pi - 0.2f); break;
                case "access": C(12, 12, 9.3f, 1.8f); Dot(12, 7.4f, 1.6f); L(7.2f, 10.4f, 12, 11.4f, 16.8f, 10.4f); L(9, 17.6f, 12, 11.6f, 15, 17.6f); break;
                case "palette": C(12, 12, 9); Dot(8, 9.5f, 1.6f); Dot(13, 7.5f, 1.6f); Dot(16.8f, 11.5f, 1.6f); C(12.5f, 16, 2.2f); break;
                case "pin": O(8.5f, 3.5f, 15.5f, 3.5f, 14.5f, 10, 18, 14, 6, 14, 9.5f, 10); L(12, 14, 12, 21); break;
                case "share": C(6, 12, 2.8f); C(17.5f, 6, 2.8f); C(17.5f, 18, 2.8f); L(8.6f, 10.7f, 15, 7.3f); L(8.6f, 13.3f, 15, 16.7f); break;
                case "heart": Poly(Catalogue.Col("e5404f"), 4.1f, 10.4f, 19.9f, 10.4f, 12, 20); Dot(8, 8.8f, 4.2f, Catalogue.Col("e5404f")); Dot(16, 8.8f, 4.2f, Catalogue.Col("e5404f")); break;
                case "wow": var dark = Ui.DarkInk; Dot(12, 12, 10, Catalogue.Col("ffc97a")); Dot(8.4f, 9.4f, 1.6f, dark); Dot(15.6f, 9.4f, 1.6f, dark); Dot(12, 16, 2.7f, dark); break;
                case "support": Poly(Catalogue.Col("3fb59a"), 5.6f, 8.2f, 18.4f, 8.2f, 12, 15.6f); Dot(8.8f, 7, 3.4f, Catalogue.Col("3fb59a")); Dot(15.2f, 7, 3.4f, Catalogue.Col("3fb59a")); L(3, 15, 7, 19, 17, 19, 21, 15); break;
                case "check": L(5, 12.5f, 10, 17.5f, 19, 7); break;
                case "yam": Yam(_p, At(11, 13), 6.6f * _s, Catalogue.Col("e07b45")); break;
                case "crown": O(3.5f, 7.5f, 8, 11.5f, 12, 5, 16, 11.5f, 20.5f, 7.5f, 18.8f, 18.5f, 5.2f, 18.5f); L(8, 15.2f, 16, 15.2f); break;
                case "yvip":
                    // Médaillon doré à la couronne : le même partout, quel que soit le thème.
                    Dot(12, 12, 10.6f, Catalogue.Col("8a5a12"));
                    Dot(12, 11.5f, 10, Catalogue.Col("f3cf6b"));
                    Arc(12, 11.5f, 8.2f, Pi * 1.05f, Pi * 1.45f, 1.4f, Catalogue.Col("fff6d8"));
                    Poly(Catalogue.Col("6b3f0a"), 5.8f, 8.4f, 9, 11, 12, 6, 15, 11, 18.2f, 8.4f, 16.8f, 16.4f, 7.2f, 16.4f);
                    break;
                case "infini": Arc(7.2f, 12, 4.4f, Pi * 0.25f, Pi * 1.75f, 2.4f); Arc(16.8f, 12, 4.4f, -Pi * 0.75f, Pi * 0.75f, 2.4f); L(false, 2.4f, 10.3f, 8.9f, 13.7f, 15.1f); L(false, 2.4f, 10.3f, 15.1f, 13.7f, 8.9f); break;
                case "admin":
                    // Écu vert à étoile d'or, réservé au compte fondateur.
                    Poly(Catalogue.Col("8a5a12"), 12, 1, 21.5f, 4.6f, 20.6f, 13.6f, 17.2f, 19, 12, 23, 6.8f, 19, 3.4f, 13.6f, 2.5f, 4.6f);
                    Poly(Catalogue.Col("f3cf6b"), 12, 2, 20.6f, 5.3f, 19.7f, 13.3f, 16.6f, 18.3f, 12, 21.8f, 7.4f, 18.3f, 4.3f, 13.3f, 3.4f, 5.3f);
                    Poly(Catalogue.Col("0f6b45"), 12, 4, 18.8f, 6.6f, 18, 12.8f, 15.4f, 17, 12, 19.6f, 8.6f, 17, 6, 12.8f, 5.2f, 6.6f);
                    for (int k = 0; k < 5; k++)
                    {
                        float a = -Pi / 2 + k * Tau / 5, r = 4.8f, q = 1.9f;
                        Poly(Catalogue.Col("ffe08a"), 12, 11.4f, 12 + q * Mathf.Cos(a - Pi / 5), 11.4f + q * Mathf.Sin(a - Pi / 5), 12 + r * Mathf.Cos(a), 11.4f + r * Mathf.Sin(a), 12 + q * Mathf.Cos(a + Pi / 5), 11.4f + q * Mathf.Sin(a + Pi / 5));
                    }
                    break;
                case "calendar": O(4, 5.5f, 20, 5.5f, 20, 20.5f, 4, 20.5f); L(4, 10, 20, 10); L(8, 3.2f, 8, 7); L(16, 3.2f, 16, 7); foreach (float x in new[] { 8f, 12, 16 }) foreach (float y in new[] { 13.4f, 17 }) Dot(x, y, 1.1f); break;
                case "wheel": C(12, 12, 9.2f); Dot(12, 12, 2); for (int i = 0; i < 6; i++) { float a = i * Pi / 3; L(false, 1.6f, 12 + 2.6f * Mathf.Cos(a), 12 + 2.6f * Mathf.Sin(a), 12 + 9 * Mathf.Cos(a), 12 + 9 * Mathf.Sin(a)); } break;
                case "shake": L(false, 3.4f, 2.5f, 9, 7, 9, 12.5f, 14); L(false, 3.4f, 21.5f, 9, 17, 9, 11.5f, 14); L(8.5f, 17, 15.5f, 17); break;
                case "aider": C(15.5f, 16.5f, 4.6f); C(14, 5.6f, 2); L(13.6f, 9, 13.6f, 13.4f, 18.6f, 13.4f, 20.6f, 18.4f); L(10, 9.6f, 13.4f, 11); C(4.6f, 4.8f, 2); L(4.6f, 8, 4.6f, 14, 2.6f, 20.4f); L(4.6f, 14, 7, 20.4f); L(4.8f, 9, 10, 9.6f); break;
                case "hug": C(8.2f, 7, 3); C(15.8f, 7, 3); L(4, 20, 4.6f, 14, 8, 12.4f, 17.5f, 14.6f); L(20, 20, 19.4f, 14, 16, 12.4f, 6.5f, 17); break;
                case "duo": C(7.5f, 5.5f, 2.4f); C(16.5f, 5.5f, 2.4f); L(7.5f, 9, 7.5f, 14, 5, 20); L(7.5f, 14, 10, 20); L(16.5f, 9, 16.5f, 14, 14, 20); L(16.5f, 14, 19, 20); L(7.5f, 10, 12, 8, 16.5f, 10); break;
                case "kiss": case "lips":
                    var lips = Catalogue.Col("e5404f");
                    float ly = _kind == "kiss" ? 15 : 12;
                    Poly(lips, 3, ly, 8.5f, ly - 4.6f, 12, ly - 3, 15.5f, ly - 4.6f, 21, ly, 16, ly + 4.6f, 8, ly + 4.6f);
                    L(false, 1.4f, 5, ly, 12, ly + 0.8f, 19, ly);
                    if (_kind == "kiss") { Poly(lips, 15.3f, 4.6f, 21.7f, 4.6f, 18.5f, 8.4f); Dot(16.9f, 4.2f, 1.75f, lips); Dot(20.1f, 4.2f, 1.75f, lips); }
                    break;
                case "eye": O(2.5f, 12, 7, 7.2f, 12, 5.8f, 17, 7.2f, 21.5f, 12, 17, 16.8f, 12, 18.2f, 7, 16.8f); C(12, 12, 3); break;
                case "clock": C(12, 12, 9.2f); L(12, 6.5f, 12, 12, 16, 14.4f); break;
                case "search": C(10.5f, 10.5f, 6.4f); L(15.4f, 15.4f, 20.5f, 20.5f); break;
                case "leaf": O(4, 20, 5, 10, 12, 4.5f, 20.5f, 3.5f, 19.5f, 12, 14, 19, 4, 20); L(4, 20, 14.5f, 9.5f); break;
                case "dice": O(5, 5, 19, 5, 19, 19, 5, 19); Dot(9, 9, 1.5f); Dot(15, 15, 1.5f); Dot(12, 12, 1.5f); break;
                case "coin":
                    Dot(12, 12, 10, Catalogue.Col("c8701f"));
                    Dot(12, 11.4f, 9.6f, Catalogue.Col("ffc44d"));
                    Arc(12, 11.4f, 7, 0, Tau, 1.4f, Catalogue.Col("e39a2b"));
                    Yam(_p, At(12, 12), 4.2f * _s, Catalogue.Col("e07b45"));
                    break;
                default: Emote(); break;
            }
        }

        void Emote()
        {
            var ink = Ui.DarkInk;
            Dot(12, 12, 10, Catalogue.Col("ffc97a"));
            switch (_kind)
            {
                case "love":
                    var red = Catalogue.Col("e5404f");
                    foreach (float x in new[] { 8f, 16 }) { Dot(x - 1.3f, 9.5f, 1.7f, red); Dot(x + 1.3f, 9.5f, 1.7f, red); Poly(red, x - 2.9f, 10.2f, x + 2.9f, 10.2f, x, 13.4f); }
                    break;
                case "laugh": case "jump": case "clap": foreach (float x in new[] { 8f, 16 }) Arc(x, 10.5f, 2.2f, Pi + 0.2f, Tau - 0.2f, 1.6f, ink); break;
                case "sleep": foreach (float x in new[] { 8f, 16 }) Arc(x, 9, 2.2f, 0.3f, Pi - 0.3f, 1.6f, ink); break;
                default: Dot(8.5f, 10, 1.4f, ink); Dot(15.5f, 10, 1.4f, ink); break;
            }
            switch (_kind)
            {
                case "sad": Arc(12, 18.5f, 3.6f, Pi + 0.5f, Tau - 0.5f, 1.6f, ink); break;
                case "sleep": Dot(12, 16, 1.8f, ink); break;
                case "laugh": case "jump":
                    _p.fillColor = Catalogue.Col("8c2f35");
                    _p.BeginPath();
                    _p.Arc(At(12, 13.6f), 4.7f * _s, Angle.Radians(0), Angle.Radians(Pi));
                    _p.ClosePath();
                    _p.Fill();
                    break;
                default: Arc(12, 13, 4, 0.4f, Pi - 0.4f, 1.6f, ink); break;
            }
            var hand = Catalogue.Col("e07b45");
            if (_kind == "wave" || _kind == "clap" || _kind == "hello" || _kind == "bigwave" || _kind == "point") Line(20, 9, 22.6f, 5, hand, 3);
            if (_kind == "cheer") { Line(20, 7, 22.4f, 1.8f, hand, 3); Line(4, 7, 1.6f, 1.8f, hand, 3); }
            if (_kind == "bow") Line(6, 21.4f, 16, 19.4f, hand, 3);
            if (_kind == "bigwave") Line(22.6f, 5, 21, 1.5f, hand, 3);
            if (_kind == "point") Dot(23, 3, 1.4f, Catalogue.Col("7d4a9c"));
            if (_kind == "clap") Line(4, 9, 1.4f, 5, hand, 3);
            if (_kind.StartsWith("dance")) { Dot(20, 6.4f, 2, Catalogue.Col("7d4a9c")); Line(21.6f, 6.4f, 21.6f, 0.6f, Catalogue.Col("7d4a9c"), 1.6f); }
            if (_kind == "jump") { Line(4, 23.4f, 8, 23.4f, _ink, 1.6f); Line(16, 23.4f, 20, 23.4f, _ink, 1.6f); }
        }
    }
}
