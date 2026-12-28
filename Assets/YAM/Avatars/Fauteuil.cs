using System.Collections.Generic;
using UnityEngine;
using static Yam.Calc;

namespace Yam
{
    /// Lumières colorées des fauteuils et des véhicules.
    public static class Neon
    {
        static Mesh _plane;

        /// Halo au sol.
        public static Material Pool() => new Material(Materiaux.Shader_("YamHalo"));

        /// Liseré lumineux opaque.
        public static Material Line()
        {
            var m = Pool();
            m.SetFloat("_Pool", 0);
            m.SetFloat("_Src", 1);
            m.SetFloat("_Dst", 0);
            m.SetFloat("_ZW", 1);
            m.renderQueue = 2000;
            return m;
        }

        public static void Floor(Transform up, Material mat, Vector2 size)
        {
            if (_plane == null)
            {
                _plane = new Mesh { name = "Halo" };
                _plane.vertices = new[] { new Vector3(-0.5f, 0, -0.5f), new Vector3(0.5f, 0, -0.5f), new Vector3(-0.5f, 0, 0.5f), new Vector3(0.5f, 0, 0.5f) };
                _plane.uv = new[] { Vector2.zero, Vector2.right, Vector2.up, Vector2.one };
                _plane.triangles = new[] { 0, 2, 1, 1, 2, 3 };
                _plane.RecalculateBounds();
            }
            var t = Formes.Show(up, "Halo", _plane, false, mat).transform;
            t.localPosition = Vector3.up * 0.025f;
            t.localScale = new Vector3(size.x, 1, size.y);
        }
    }

    /// Fauteuil roulant personnalisable : couleur du cadre et de l'assise, roues et liseré lumineux.
    public class Fauteuil
    {
        const float Height = 0.47f; // assise à la hauteur des genoux : les cuisses reposent à plat
        public readonly GameObject Root;
        public readonly bool Powered;
        readonly List<(Transform t, float r)> _wheels = new List<(Transform, float)>();
        readonly List<Object> _mine = new List<Object>();
        readonly string _kind;
        readonly int _light, _glow;
        readonly Material _pool, _line;

        static readonly Dictionary<string, string> Models = new Dictionary<string, string> { ["chair_rouge"] = "fauteuil_rouge", ["chair_epilot"] = "epilot", ["chair_royal"] = "royal_comfort", ["chair_cloud"] = "cloud_comfort", ["chair_ichair"] = "ichair_pro", ["chair_q4"] = "q4_etron" };
        readonly Carrosserie _look;
        float _path;

        /// Modèles importés : leurs roues ne se choisissent pas.
        public static bool Imported(string id) => Models.ContainsKey(id);

        public Fauteuil(Obj look, Transform parent)
        {
            Root = new GameObject("Fauteuil");
            Root.transform.SetParent(parent, false);
            _kind = look.S("chair");
            Powered = _kind != "chair_sport" && _kind != "chair_ville";
            _light = look.I("chair_light");
            _glow = look.I("chair_glow");
            if (_light > 0)
            {
                _mine.Add(_pool = Neon.Pool());
                _mine.Add(_line = Neon.Line());
                Neon.Floor(Root.transform, _pool, new Vector2(1.3f, 1.5f));
            }
            if (Imported(_kind))
            {
                _look = Carrosserie.Make(Root.transform, ModeleAuto.Get(Models[_kind]), parent.gameObject.layer);
                _look.Colors(Catalogue.Col("CLOTH_COLORS", look.I("chair_color")), Catalogue.Col("CLOTH_COLORS", look.I("chair_seat")));
            }
            else Draw(look);
            Shine();
        }

        public void Free()
        {
            foreach (var o in _mine) Object.Destroy(o);
            Object.Destroy(Root);
        }

        public Assise Seat
        {
            get
            {
                if (_look?.M.Seat == null) return Drawn;
                // Les bords de l'assise partent de la place du bassin, le reste du centre du fauteuil.
                var c = _look.M.Seat;
                var s = new Assise { Top = c.Cushion + 0.015f, Front = c.At.y + c.Front - 0.04f, Back = c.At.y + c.Back, Lean = c.Lean, Wheel = new Vector3(0.285f, 0.31f, -0.08f) };
                s.Foot = c.Foot;
                s.Arm = c.Arm;
                s.Wall = c.Wall;
                if (c.Stick != null) s.Stick = c.Stick;
                else if (c.Helm != null) (s.Hold, s.HoldR, s.Bar) = (c.Helm, c.HelmR, true);
                return s;
            }
        }

        static readonly Appui Tall = new Appui(0.21f, 0.5f, -0.14f, -0.195f, 0.95f, -0.203f, -0.259f), Short = new Appui(0.21f, 0.5f, -0.153f, -0.208f, 0.77f, -0.192f, -0.247f);

        Assise Drawn => new Assise { Wall = _kind == "chair_sport" ? Short : Tall, Top = Height + 0.015f, Front = 0.2f, Back = -0.15f, Lean = 8, Rest = new Vector2(0.1f, 0.44f), Stick = Powered ? new Vector3(-0.225f, Height + 0.28f, 0.14f) : (Vector3?)null, Wheel = new Vector3(_kind == "chair_sport" ? 0.31f : 0.285f, 0.31f, -0.08f) };

        public void Roll(float distance)
        {
            if (_look != null) { _path += distance; _look.Roll(0, _path, 0); return; }
            foreach (var (t, r) in _wheels) t.Rotate(Vector3.right, distance / r * Mathf.Rad2Deg, Space.Self);
        }

        /// Liseré et halo. Rien ne clignote : respiration en 6 s, tour des couleurs en 24 s, fixe en mode calme.
        public void Shine()
        {
            if (_light <= 0) return;
            var c = Voitures.Glow(_light, Reglages.Calm ? 0 : _glow, Time.timeAsDouble);
            _pool.SetColor("_Neon", c);
            _line.SetColor("_Neon", c);
            _look?.Shine(Vector4.zero, Vector2.zero, c);
        }

        Transform Show(Transform up, Forme g)
        {
            var (mesh, mats) = g.Build();
            _mine.Add(mesh);
            return Formes.Show(up, "Pièce", mesh, true, mats).transform;
        }

        void Draw(Obj look)
        {
            Color frame = Catalogue.Col("CLOTH_COLORS", look.I("chair_color")), seat = Catalogue.Col("CLOTH_COLORS", look.I("chair_seat")), dark = Catalogue.Col("35263d");
            var g = new Forme();
            bool sport = _kind == "chair_sport";
            g.Box("sofa", new Vector3(0, Height - 0.02f, 0.01f), new Vector3(0.4f, 0.07f, 0.38f), seat);
            float back = sport ? 0.24f : 0.42f;
            g.Box("sofa", new Vector3(0, Height + 0.05f + back * 0.5f, -0.2f), new Vector3(0.38f, back, 0.055f), seat, 0.026f, Rot(-8));
            for (int s = -1; s < 2; s += 2)
            {
                g.Tube("metal", new[] { new Vector3(0.2f * s, Height + 0.06f + back, -0.25f), new Vector3(0.2f * s, Height - 0.03f, -0.19f), new Vector3(0.2f * s, Height - 0.04f, 0.2f), new Vector3(0.16f * s, 0.11f, 0.38f) }, new[] { 0.016f, 0.018f, 0.018f, 0.015f }, frame, 8);
                if (sport) g.Box("plastic", new Vector3(0.212f * s, Height + 0.05f, -0.03f), new Vector3(0.02f, 0.15f, 0.3f), frame, 0.009f);
                else
                {
                    g.Tube("plastic", new[] { new Vector3(0.2f * s, Height + 0.07f + back, -0.25f), new Vector3(0.2f * s, Height + 0.08f + back, -0.35f) }, new[] { 0.018f, 0.02f }, dark, 8);
                    g.Box("sofa", new Vector3(0.225f * s, Height + 0.17f, 0), new Vector3(0.05f, 0.035f, 0.27f), Dark(seat, 0.15f), 0.016f);
                    g.Tube("metal", new[] { new Vector3(0.215f * s, Height + 0.15f, 0.1f), new Vector3(0.205f * s, Height - 0.02f, 0.12f) }, new[] { 0.012f, 0.012f }, frame, 6);
                }
                g.Tube("metal", new[] { new Vector3(0.17f * s, Height - 0.05f, 0.16f), new Vector3(0.17f * s, 0.13f, 0.2f) }, new[] { 0.014f, 0.014f }, frame, 6);
            }
            g.Box("metal", new Vector3(0, 0.09f, 0.445f), new Vector3(0.34f, 0.02f, 0.21f), Dark(frame, 0.2f), 0.009f, Rot(8));
            if (Powered)
            {
                g.Box("plastic", new Vector3(0, 0.25f, -0.03f), new Vector3(0.32f, 0.2f, 0.36f), dark, 0.04f);
                g.Drum("metal", new Vector3(-0.225f, Height + 0.18f, 0.14f), 0.02f, 0.06f, Catalogue.Col("5a4a58"));
                g.Ball("gloss", new Vector3(-0.225f, Height + 0.265f, 0.14f), Vector3.one * 0.026f, Catalogue.Col("d6452f"), null, 10);
                g.Ball("glow_7ee08a", new Vector3(-0.225f, Height + 0.195f, 0.06f), new Vector3(0.01f, 0.006f, 0.01f), Color.white, null, 6);
            }
            Show(Root.transform, g);
            float big = Powered ? 0.19f : 0.31f;
            for (int s = -1; s < 2; s += 2)
            {
                Wheel(new Vector3((sport ? 0.29f : 0.265f) * s, big, -0.08f), big, Powered ? 0.032f : 0.022f, look, s, sport ? 14 : 0, !Powered);
                Wheel(new Vector3(0.17f * s, 0.075f, 0.24f), 0.075f, 0.018f, look, s, 0, false);
            }
        }

        void Wheel(Vector3 at, float r, float thick, Obj look, int side, float camber, bool rim)
        {
            var holder = new GameObject("Roue").transform;
            holder.SetParent(Root.transform, false);
            holder.localPosition = Rep.V(at);
            holder.localRotation = Rep.Q(Rot(0, 0, camber * side));
            var g = new Forme();
            var flat = Rot(0, 90);
            Color frame = Catalogue.Col("CLOTH_COLORS", look.I("chair_color")), pale = Catalogue.Col("e8e2ea");
            g.Ring("cloth", Vector3.zero, r - thick, thick, Catalogue.Col("2a2230"), flat, 0, 2 * Mathf.PI, 30);
            g.Ball("metal", Vector3.zero, new Vector3(0.026f, 0.034f, 0.034f), frame, null, 10);
            if (rim) g.Ring("metal", new Vector3(0.035f * side, 0, 0), r - thick * 2.4f, 0.009f, pale, flat, 0, 2 * Mathf.PI, 30);
            int style = look.I("chair_wheels");
            if (r < 0.1f) g.Drum("plastic", new Vector3(-0.008f, 0, 0), r * 0.62f, 0.016f, frame, Rot(0, 0, -90), 16);
            else if (style == 2 || style == 3)
            {
                g.Drum("plastic", new Vector3(-0.007f, 0, 0), r - thick * 1.4f, 0.014f, Light(frame, 0.12f), Rot(0, 0, -90));
                for (int i = 0; i < 5 && style == 3; i++)
                    for (int q = -1; q < 2; q += 2)
                    {
                        float a = i * 2 * Mathf.PI / 5;
                        g.Ball("gold", new Vector3(0.011f * q, Mathf.Cos(a) * r * 0.42f, Mathf.Sin(a) * r * 0.42f), new Vector3(0.006f, r * 0.27f, r * 0.09f), Catalogue.Col("ffc44d"), Rot(a * Mathf.Rad2Deg), 8);
                    }
            }
            else
                for (int i = 0; i < 10; i++)
                {
                    float a = i * Mathf.PI / 5, w = style == 0 ? 0.0055f : 0.009f;
                    g.Tube(style == 0 ? "metal" : "plastic", new[] { Vector3.zero, new Vector3(0, Mathf.Cos(a), Mathf.Sin(a)) * (r - thick) }, new[] { w, w }, style == 0 ? pale : Catalogue.Col("CLOTH_COLORS", 1 + i % 9), 5);
                }
            var spin = Show(holder, g);
            _wheels.Add((spin, r));
            if (_light <= 0 || r <= 0.1f) return;
            var ring = new Forme();
            for (int s = -1; s < 2; s += 2) ring.Ring("plastic", new Vector3(0.022f * s, 0, 0), r - thick * 1.6f - 0.008f, 0.008f, Color.white, flat, 0, 2 * Mathf.PI, 36);
            var (mesh, _) = ring.Build();
            _mine.Add(mesh);
            Formes.Show(spin, "Liseré", mesh, false, _line);
        }
    }
}
