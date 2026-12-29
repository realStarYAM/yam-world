using System.Collections.Generic;
using UnityEngine;
using static Yam.Calc;

namespace Yam
{
    /// Aide à la marche tenue par un avatar : béquilles, déambulateur, canne, canne blanche.
    /// Posée au sol, elle avance avec la jambe opposée ; les mains la suivent par cinématique inverse.
    public class Equipement
    {
        const float Tall = 1.6f, Grip = 0.85f, Long = 1.15f; // taille de dessin, hauteur de la poignée, longueur de la canne blanche
        public readonly GameObject Root;
        public readonly string Kind;
        readonly List<(Transform t, int s)> _sticks = new List<(Transform, int)>();
        readonly List<Transform> _wheels = new List<Transform>();
        readonly List<Object> _mine = new List<Object>();
        readonly float[] _held = { 1, 1 };
        Transform _frame;
        float _swing;

        public Equipement(Obj look, Transform parent)
        {
            Kind = look.S("aid");
            Root = new GameObject("Aide à la marche");
            Root.transform.SetParent(parent, false);
            Color frame = Catalogue.Col("CLOTH_COLORS", look.I("chair_color")), dark = Catalogue.Col("35263d"), pale = Catalogue.Col("e8e2ea");
            if (Kind == "aid_deambulateur") { Walker(frame, dark); return; }
            for (int s = Kind == "aid_bequilles" ? 1 : -1; s >= -1; s -= 2)
            {
                var g = new Forme();
                if (Kind == "aid_canne_blanche")
                {
                    g.Tube("metal", new[] { new Vector3(0, 0.03f, 0), new Vector3(0, 0.24f, 0) }, new[] { 0.009f, 0.009f }, Catalogue.Col("d6342f"), 8);
                    g.Tube("metal", new[] { new Vector3(0, 0.24f, 0), new Vector3(0, Long - 0.12f, 0) }, new[] { 0.009f, 0.01f }, Color.white, 8);
                    g.Tube("plastic", new[] { new Vector3(0, Long - 0.12f, 0), new Vector3(0, Long + 0.1f, 0) }, new[] { 0.015f, 0.015f }, dark, 10);
                    g.Ball("plastic", new Vector3(0, 0.02f, 0), Vector3.one * 0.022f, pale, null, 10);
                }
                else
                {
                    g.Tube("plastic", new[] { Vector3.zero, new Vector3(0, 0.05f, 0) }, new[] { 0.022f, 0.016f }, dark, 10);
                    g.Tube("metal", new[] { new Vector3(0, 0.04f, 0), new Vector3(0, 0.4f, 0) }, new[] { 0.01f, 0.01f }, pale, 8);
                    g.Tube("metal", new[] { new Vector3(0, 0.38f, 0), new Vector3(0, Grip, 0) }, new[] { 0.014f, 0.014f }, frame, 8);
                    if (Kind == "aid_canne") g.Tube("plastic", new[] { new Vector3(0, Grip - 0.02f, -0.045f), new Vector3(0, Grip + 0.004f, 0), new Vector3(0, Grip, 0.095f) }, new[] { 0.014f, 0.018f, 0.015f }, dark, 10);
                    else
                    {
                        g.Tube("plastic", new[] { new Vector3(0, Grip, 0), new Vector3(0, Grip, 0.11f) }, new[] { 0.016f, 0.017f }, dark, 10);
                        g.Tube("metal", new[] { new Vector3(0, Grip, 0), new Vector3(0, Grip + 0.2f, -0.07f) }, new[] { 0.014f, 0.012f }, frame, 8);
                        // Collier ouvert vers l'avant, autour de l'avant-bras.
                        g.Ring("plastic", new Vector3(0, Grip + 0.2f, -0.02f), 0.05f, 0.012f, dark, Rot(72), Mathf.PI * 0.25f, Mathf.PI * 1.75f, 20);
                    }
                }
                _sticks.Add((Show(Root.transform, g), s));
            }
        }

        void Walker(Color frame, Color dark)
        {
            _frame = new GameObject("Cadre").transform;
            _frame.SetParent(Root.transform, false);
            var g = new Forme();
            for (int s = -1; s < 2; s += 2)
            {
                float x = 0.27f * s;
                g.Tube("metal", new[] { new Vector3(x, 0.05f, 0.04f), new Vector3(x, Grip - 0.03f, 0.13f), new Vector3(x, Grip, 0.18f), new Vector3(x, Grip, 0.36f), new Vector3(x, Grip - 0.04f, 0.42f), new Vector3(x, 0.09f, 0.54f) }, new[] { 0.013f, 0.013f, 0.013f, 0.013f, 0.013f, 0.013f }, frame, 8);
                g.Tube("plastic", new[] { new Vector3(x, Grip, 0.17f), new Vector3(x, Grip, 0.31f) }, new[] { 0.019f, 0.019f }, dark, 10);
                g.Tube("plastic", new[] { new Vector3(x, 0, 0.034f), new Vector3(x, 0.06f, 0.041f) }, new[] { 0.024f, 0.017f }, dark, 10);
                g.Tube("metal", new[] { new Vector3(x, 0.36f, 0.083f), new Vector3(x, 0.36f, 0.487f) }, new[] { 0.01f, 0.01f }, frame, 6);
            }
            foreach (float y in new[] { 0.42f, 0.66f }) g.Tube("metal", new[] { new Vector3(-0.27f, y, 0.42f + (Grip - 0.04f - y) * 0.19f), new Vector3(0.27f, y, 0.42f + (Grip - 0.04f - y) * 0.19f) }, new[] { 0.012f, 0.012f }, frame, 8);
            Show(_frame, g);
            for (int s = -1; s < 2; s += 2)
            {
                var hub = new GameObject("Roue").transform;
                hub.SetParent(_frame, false);
                hub.localPosition = Rep.V(new Vector3(0.3f * s, 0.075f, 0.545f));
                var w = new Forme();
                w.Ring("cloth", Vector3.zero, 0.06f, 0.015f, dark, Rot(0, 90), 0, 2 * Mathf.PI, 22);
                w.Drum("plastic", new Vector3(-0.007f, 0, 0), 0.05f, 0.014f, frame, Rot(0, 0, -90), 16);
                w.Tube("metal", new[] { new Vector3(0, -0.045f, 0), new Vector3(0, 0.045f, 0) }, new[] { 0.01f, 0.01f }, Color.white, 6);
                _wheels.Add(Show(hub, w));
            }
        }

        Transform Show(Transform up, Forme g)
        {
            var (mesh, mats) = g.Build();
            _mine.Add(mesh);
            var r = Formes.Show(up, "Pièce", mesh, true, mats);
            r.gameObject.layer = Root.transform.parent.gameObject.layer;
            return r.transform;
        }

        public void Free()
        {
            foreach (var o in _mine) Object.Destroy(o);
            Object.Destroy(Root);
        }

        /// `phase` : pas en cours, de 0 à 1 ; `pace` : 0 à l'arrêt, 1 en marche ; `left` et `right` : mains disponibles.
        public void Step(float delta, float phase, float pace, bool left, bool right, float height, float floor, Corps.Main_[] hands)
        {
            float k = height / Tall, a = phase * 2 * Mathf.PI;
            _swing += delta * pace;
            Root.transform.localPosition = Vector3.up * floor;
            _held[0] = Mathf.MoveTowards(_held[0], left ? 1 : 0, delta * 3);
            _held[1] = Mathf.MoveTowards(_held[1], right ? 1 : 0, delta * 3);
            if (_frame != null)
            {
                float w = Mathf.SmoothStep(0, 1, Mathf.Max(_held[0], _held[1]));
                _frame.localScale = Vector3.one * k;
                // Lâché, le déambulateur attend juste derrière.
                _frame.localPosition = Rep.V(0, 0, Mathf.Lerp(-0.85f * k, 0, w));
                foreach (var t in _wheels) t.Rotate(Vector3.right, delta * pace * Pas.Walk / 0.075f * Mathf.Rad2Deg, Space.Self);
                for (int i = 0; i < 2; i++) if ((i == 0 ? left : right) && w > 0.9f) hands[i] = Along(i == 0 ? 1 : -1, new Vector3((i == 0 ? 0.27f : -0.27f) * k, Grip * k, 0.24f * k));
                return;
            }
            foreach (var (t, s) in _sticks)
            {
                int i = s > 0 ? 0 : 1;
                float w = Mathf.SmoothStep(0, 1, _held[i]), wave = Mathf.Sin(a) * -s * pace, lift = Mathf.Max(0, Mathf.Cos(a) * -s) * 0.045f * pace;
                bool white = Kind == "aid_canne_blanche";
                float length = (white ? Long : Grip) * k;
                Vector3 tip, grip;
                if (white)
                {
                    // Balayage au ras du sol, d'un côté puis de l'autre.
                    float turn = Mathf.Sin(_swing * 2 * Mathf.PI / 1.24f) * 0.42f * pace;
                    grip = new Vector3(-0.1f, 0.95f, 0.27f) * k;
                    float far = Mathf.Sqrt(length * length - grip.y * grip.y);
                    tip = new Vector3(grip.x + Mathf.Sin(turn) * far, 0.004f, grip.z + Mathf.Cos(turn) * far);
                }
                else
                {
                    grip = new Vector3(0.245f * s, Grip, 0.1f + 0.09f * wave) * k;
                    tip = new Vector3(0.285f * s, lift, 0.13f + 0.2f * wave) * k;
                }
                // Lâchée, elle tient debout à côté.
                tip = Vector3.Lerp(new Vector3(0.43f * s * k, 0, -0.03f), tip, w);
                grip = Vector3.Lerp(new Vector3(0.43f * s * k, length, -0.03f), grip, w);
                var up = (grip - tip).normalized;
                var ahead = Vector3.Cross(Vector3.right, up).normalized;
                t.localScale = Vector3.one * k;
                t.localPosition = Rep.V(tip);
                t.localRotation = Rep.Q(Quaternion.LookRotation(ahead, up));
                grip = tip + up * length;
                if (!(s > 0 ? left : right) || w < 0.9f) continue;
                hands[i] = white ? new Corps.Main_ { At = grip + new Vector3(-0.012f, 0.035f, -0.055f) * k, Elbow = new Vector3(-0.5f, -0.6f, -0.5f), Fingers = new Vector3(0.12f, -0.55f, 0.85f), Palm = new Vector3(1, -0.25f, 0) }
                    : Along(s, grip + ahead * (Kind == "aid_canne" ? 0.025f : 0.055f) * k);
            }
        }

        /// Main refermée sur une poignée horizontale, dans le sens de la marche.
        public static Corps.Main_ Along(int s, Vector3 grip) => new Corps.Main_ { At = grip + new Vector3(s * 0.022f, 0.058f, -0.01f), Elbow = new Vector3(s * 0.35f, -0.2f, -0.9f), Fingers = new Vector3(-s * 0.2f, -1, 0.12f), Palm = new Vector3(-s, -0.15f, 0) };

        /// Main à plat contre le dossier d'un fauteuil sans poignées.
        public static Corps.Main_ Against(int s, Vector3 back) => new Corps.Main_ { At = back + new Vector3(0, -0.045f, -0.03f), Elbow = new Vector3(s * 0.6f, -0.7f, -0.45f), Fingers = new Vector3(-s * 0.15f, 1, 0.12f), Palm = new Vector3(0, -0.12f, 1), Close = -1 };

        /// Main posée sur une poignée de poussée, le poignet en arrière.
        public static Corps.Main_ Behind(int s, Vector3 grip) => new Corps.Main_ { At = grip + new Vector3(s * 0.012f, 0.045f, -0.05f), Elbow = new Vector3(s * 0.6f, -0.7f, -0.45f), Fingers = new Vector3(-s * 0.25f, -0.55f, 0.85f), Palm = new Vector3(-s * 0.45f, -0.85f, -0.2f) };
    }
}
