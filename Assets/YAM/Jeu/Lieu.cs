using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.Rendering;

namespace Yam
{
    /// Décor d'une salle : sol, murs, nature, ciel, soleil et cycle du jour.
    public class Lieu : MonoBehaviour
    {
        const float WallH = 2.5f;
        const double DayLength = 1200; // un jour dure 20 minutes
        static readonly Vector3[] Sides = { new Vector3(0, 0, -1), new Vector3(-1, 0, 0), new Vector3(0, 0, 1), new Vector3(1, 0, 0) };

        public Vector2Int Size = new Vector2Int(9, 9);
        public bool Outdoor = true;
        public readonly Dictionary<int, Meuble> Furniture = new Dictionary<int, Meuble>();
        public string Id => _snap?.S("id") ?? "";
        public bool City => Id == "city";
        bool Home => _snap.ContainsKey("home");

        Obj _snap;
        Transform _static, _items;
        Light _sun, _fill;
        Material _sky;
        readonly Color[] _skyColors = new Color[2];
        readonly List<(GameObject go, Vector3 dir)> _walls = new List<(GameObject, Vector3)>();
        readonly List<(Material m, int phase)> _dance = new List<(Material, int)>();
        readonly List<(Transform t, float a, float r, float y)> _clouds = new List<(Transform, float, float, float)>();
        float _t, _lightT;

        void Awake()
        {
            _static = Child("Décor");
            _items = Child("Meubles");
            _sky = new Material(Materiaux.Shader_("YamCiel"));
            RenderSettings.skybox = _sky;
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.defaultReflectionMode = DefaultReflectionMode.Skybox;
            RenderSettings.fog = false;
            _sun = Sun("Soleil");
            _sun.shadows = LightShadows.Soft;
            _fill = Sun("Contre-jour");
            _fill.color = Catalogue.Col("b9c8ff");
            _fill.transform.rotation = Quaternion.LookRotation(Dir(-30, -150));
            RenderSettings.sun = _sun;
        }

        Transform Child(string name)
        {
            var t = new GameObject(name).transform;
            t.SetParent(transform, false);
            return t;
        }

        Light Sun(string name)
        {
            var l = Child(name).gameObject.AddComponent<Light>();
            l.type = LightType.Directional;
            return l;
        }

        /// Direction d'une lumière de la v0.5 (vers −Z au repos) réglée par hauteur et cap, en degrés.
        static Vector3 Dir(float pitch, float yaw)
        {
            float p = pitch * Mathf.Deg2Rad, y = yaw * Mathf.Deg2Rad;
            return Rep.V(new Vector3(-Mathf.Sin(y) * Mathf.Cos(p), Mathf.Sin(p), -Mathf.Cos(y) * Mathf.Cos(p)));
        }

        public void Setup(Obj snap)
        {
            _snap = snap;
            var def = Home ? null : Catalogue.Rooms.O(Id);
            Size = Home ? Vector2Int.one * Catalogue.HomeSize : Catalogue.V2(def.L("size"));
            Outdoor = !Home && def.B("outdoor");
            _skyColors[0] = Catalogue.Col(Home ? "8fd0d6" : def.L("sky")[0]);
            _skyColors[1] = Catalogue.Col(Home ? "f7d9b0" : def.L("sky")[1]);
            Ground();
            Items();
        }

        static void Clear(Transform t)
        {
            foreach (Transform c in t) { c.gameObject.SetActive(false); Destroy(c.gameObject); }
        }

        /// Sol, murs et nuages. À refaire quand la maison change de style ou que la qualité change.
        public void Ground()
        {
            Clear(_static);
            _walls.Clear();
            _dance.Clear();
            _clouds.Clear();
            Formes.Box(_static, Couche.Ground, Rep.V(Size.x * 0.5f, -0.2f, Size.y * 0.5f), new Vector3(Size.x, 0.4f, Size.y));
            if (!Home)
            {
                var info = Catalogue.Read("salles/" + Id);
                foreach (var m in Formes.Load("salles/" + Id)) Piece(m, info);
                if (Outdoor) Grass(info.L("grass").Cast<List<object>>().Select(Catalogue.V2).ToList());
                if (Catalogue.Rooms.O(Id).L("dance") is List<object> d) DanceFloor(d.Select(v => Obj.Int(v)).ToArray());
            }
            else
            {
                // La v0.5 a exporté chaque style une fois : le sol vient de l'un, les murs de l'autre.
                int f = _snap.O("home").I("floor"), w = _snap.O("home").I("wall");
                var info = Catalogue.Read("salles/maison_" + f);
                foreach (var m in Formes.Load("salles/maison_" + f)) if (!m.Name.StartsWith("mur_") && !m.Name.StartsWith("bas_")) Piece(m, info);
                foreach (var m in Formes.Load("salles/maison_" + w)) if (m.Name.StartsWith("mur_") || m.Name.StartsWith("bas_")) Piece(m, info);
            }
            if (!Outdoor) WallBodies();
            if (City) Edges();
            MoveClouds();
            Paint();
        }

        void Piece(Formes.Modele m, Obj info)
        {
            bool cloud = m.Name.StartsWith("nuage_");
            var r = Formes.Show(_static, m, !cloud);
            if (cloud)
            {
                var c = (List<object>)info.L("clouds")[int.Parse(m.Name.Substring(6))];
                _clouds.Add((r.transform, (float)Obj.Num(c[0]), (float)Obj.Num(c[1]), (float)Obj.Num(c[2])));
            }
            else if (m.Name.StartsWith("mur_")) _walls.Add((r.gameObject, Sides[int.Parse(m.Name.Substring(4))]));
        }

        void WallBodies()
        {
            foreach (var s in Sides)
            {
                bool along = s.x == 0;
                var at = new Vector3(Size.x * 0.5f, WallH * 0.5f, Size.y * 0.5f) + s * ((along ? Size.y : Size.x) * 0.5f + 0.1f);
                Formes.Box(_static, Couche.Solid, Rep.V(at), along ? new Vector3(Size.x + 0.4f, WallH, 0.2f) : new Vector3(0.2f, WallH, Size.y + 0.4f));
            }
        }

        /// Bords de l'île : aucune voiture ne tombe.
        void Edges()
        {
            foreach (var s in Sides)
            {
                bool along = s.x == 0;
                var at = new Vector3(Size.x * 0.5f, 2, Size.y * 0.5f) + s * ((along ? Size.y : Size.x) * 0.5f);
                Formes.Box(_static, Couche.Edge, Rep.V(at), along ? new Vector3(Size.x, 4, 1) : new Vector3(1, 4, Size.y));
            }
        }

        void Grass(List<Vector2Int> tiles)
        {
            int per = Qualite.Grass / (City ? 2 : 1);
            if (per == 0) return;
            var rng = new System.Random(11);
            float R(float a, float b) => a + (float)rng.NextDouble() * (b - a);
            var v = new List<Vector3>();
            var c = new List<Color32>();
            var uv = new List<Vector3>();
            Color dark = Catalogue.Col("79b45c"), light = Catalogue.Col("a5d67f");
            void Tuft(float x, float z)
            {
                var col = (Color32)Color.Lerp(dark, light, (float)rng.NextDouble());
                var turn = Quaternion.Euler(0, R(0, 360), 0);
                float s = R(0.7f, 1.25f);
                var foot = Rep.V(x, -0.03f, z);
                for (int k = 0; k < 3; k++)
                {
                    var b = Quaternion.Euler(0, k * 62, 0);
                    void P(float px, float py, float pz, float up)
                    {
                        v.Add(foot + turn * ((b * new Vector3(px, py, pz) + new Vector3(k * 0.02f - 0.02f, 0, 0)) * s));
                        c.Add(col);
                        uv.Add(new Vector3(x, z, up));
                    }
                    P(-0.013f, 0, 0, 0);
                    P(0.013f, 0, 0, 0);
                    P(0.012f * (k - 1), 0.13f + k * 0.02f, 0.02f, 1);
                }
            }
            foreach (var t in tiles)
                for (int i = 0; i < per; i++) Tuft(t.x + R(0, 1), t.y + R(0, 1));
            for (int i = 0; i < per * (Size.x + Size.y) * 2; i++)
            {
                float u = R(-0.8f, Size.x + 0.8f), o = R(0.05f, 0.8f);
                switch (rng.Next(4))
                {
                    case 0: Tuft(u, -o); break;
                    case 1: Tuft(u, Size.y + o); break;
                    case 2: Tuft(-o, u); break;
                    default: Tuft(Size.x + o, u); break;
                }
            }
            var m = new Mesh { name = "Herbe", indexFormat = IndexFormat.UInt32 };
            m.SetVertices(v);
            m.SetColors(c);
            m.SetUVs(0, uv);
            m.SetTriangles(Enumerable.Range(0, v.Count).ToArray(), 0);
            Formes.Show(_static, "Herbe", m, false, new Material(Materiaux.Shader_("YamHerbe")));
        }

        void DanceFloor(int[] d)
        {
            for (int x = 0; x < d[2]; x++)
                for (int y = 0; y < d[3]; y++)
                {
                    var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    Destroy(go.GetComponent<Collider>());
                    go.name = "Dalle";
                    go.transform.SetParent(_static, false);
                    go.transform.localPosition = Rep.V(d[0] + x + 0.5f, 0.008f, d[1] + y + 0.5f);
                    go.transform.localScale = new Vector3(0.94f, 0.03f, 0.94f);
                    var m = new Material(Materiaux.Get("plastic"));
                    m.SetFloat("_Smoothness", 0.8f);
                    go.GetComponent<MeshRenderer>().sharedMaterial = m;
                    _dance.Add((m, x * 3 + y * 5));
                }
        }

        /// Les dalles changent de couleur par fondus très lents : jamais de clignotement.
        void Paint()
        {
            var pal = new[] { "ff8f4f", "7d4a9c", "3d8f88", "f3c13f" };
            float k = _t * 0.18f;
            foreach (var (m, phase) in _dance)
            {
                int i = (int)k + phase;
                var c = Color.Lerp(Catalogue.Col(pal[i % 4]), Catalogue.Col(pal[(i + 1) % 4]), Mathf.SmoothStep(0, 1, k % 1));
                c.a = 1;
                m.SetColor("_Overlay", c);
                m.SetColor("_Emission", c.linear * 0.12f);
            }
        }

        void MoveClouds()
        {
            foreach (var c in _clouds)
            {
                float a = c.a + _t * 0.006f;
                c.t.localPosition = Rep.V(Size.x * 0.5f + Mathf.Cos(a) * c.r, c.y, Size.y * 0.5f + Mathf.Sin(a) * c.r);
            }
        }

        /// Cache les murs situés entre la caméra et la pièce, quel que soit l'angle.
        public void HideWalls(Vector3 cam)
        {
            foreach (var w in _walls)
            {
                var plane = new Vector3(Size.x * 0.5f, 0, Size.y * 0.5f) + w.dir * (Size.x * 0.5f);
                w.go.SetActive(Vector3.Dot(Rep.V(cam) - plane, w.dir) < 0);
            }
        }

        public void Items()
        {
            Clear(_items);
            Furniture.Clear();
            foreach (Obj it in _snap.L("items"))
                Furniture[it.I("uid")] = Meuble.Make(_items, it.S("item"), it.I("rot"), new Vector2Int(it.I("x"), it.I("y")), it.I("uid"));
            Light();
        }

        public Meuble SeatAt(Vector2Int t) => Furniture.Values.FirstOrDefault(f => f.Area.Contains(t) && Catalogue.Thing(f.Item).B("seat"));

        void Update()
        {
            if (!Reglages.Calm)
            {
                _t += Time.deltaTime;
                MoveClouds();
                if (_dance.Count > 0) Paint();
            }
            Shader.SetGlobalFloat("_YamTime", _t);
            Shader.SetGlobalFloat("_YamCalm", Reglages.Calm ? 1 : 0);
            _lightT -= Time.deltaTime;
            if (_lightT <= 0 && _snap != null) Light();
        }

        /// Phase du jour en ce moment.
        public static float Dusk => DayPhase((DateTime.UtcNow - DateTime.UnixEpoch).TotalSeconds);

        /// 0 = plein jour, 1 = soir doré, 2 = nuit.
        public static float DayPhase(double unix)
        {
            switch (Reglages.S("daytime"))
            {
                case "jour": return 0;
                case "soir": return 1;
                case "nuit": return 2;
            }
            float k = (float)(unix / DayLength % 1);
            float S(float a, float b) => Mathf.SmoothStep(0, 1, Mathf.InverseLerp(a, b, k));
            return k < 0.5f ? 0 : k < 0.6f ? S(0.5f, 0.6f) : k < 0.68f ? 1 + S(0.6f, 0.68f) : k < 0.88f ? 2 : 2 * (1 - S(0.88f, 1));
        }

        static Color Mix(string a, string b, string c, float eve, float night) => Color.Lerp(Color.Lerp(Catalogue.Col(a), Catalogue.Col(b), eve), Catalogue.Col(c), night);

        public void Light()
        {
            _lightT = 0.25f;
            float p = Dusk, eve = Mathf.Clamp01(p), night = Mathf.Clamp01(p - 1);
            _sun.color = Mix("fff1da", "ffb070", "93a8f5", eve, night);
            _sun.intensity = Mathf.Lerp(Mathf.Lerp(1.25f, 1, eve), 0.4f, night);
            _sun.transform.rotation = Quaternion.LookRotation(Dir(Mathf.Lerp(Mathf.Lerp(-52, -30, eve), -55, night), 28));
            _fill.intensity = Mathf.Lerp(0.2f, 0.12f, night);
            RenderSettings.ambientLight = Mix("dfe6f5", "f2c9c4", "6a72b8", eve, night) * Mathf.Lerp(Mathf.Lerp(0.8f, 0.76f, eve), 0.73f, night);
            _sky.SetColor("_Top", Color.Lerp(Color.Lerp(_skyColors[0], Catalogue.Col("c98bb0"), eve * 0.8f), Catalogue.Col("1d1c46"), night));
            _sky.SetColor("_Bottom", Color.Lerp(Color.Lerp(_skyColors[1], Catalogue.Col("ffb385"), eve * 0.8f), Catalogue.Col("4a3a78"), night));
            _sky.SetFloat("_Night", night);
            if (City) Materiaux.Get("window_lit").SetColor("_Emission", Catalogue.Col("ffcf8a").linear * (eve * 0.6f + night * 0.7f));
            float lamps = Mathf.Max(Outdoor ? 0 : 0.25f, eve + night * 1.4f);
            foreach (var f in Furniture.Values)
            {
                if (f.Lamp == null) continue;
                f.Lamp.intensity = lamps * 1.6f;
                f.Lamp.enabled = lamps > 0.01f;
                f.Lamp.shadows = Qualite.LampShadows && !City ? LightShadows.Soft : LightShadows.None;
            }
            if (Mathf.Abs(p - _reflected) > 0.05f)
            {
                _reflected = p;
                DynamicGI.UpdateEnvironment();
            }
        }

        float _reflected = -9;
    }
}
