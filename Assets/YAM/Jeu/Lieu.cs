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
        public bool City => Catalogue.Base(Id) == "city";
        string Shape => Catalogue.Base(Id); // le terrain est commun à tous les mondes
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
            var h = _snap.O("home");
            Size = Home ? new Vector2Int(h.I("w", Catalogue.HomeSize), h.I("h", Catalogue.HomeSize)) : Catalogue.V2(def.L("size"));
            Outdoor = Home ? h.B("out") : def.B("outdoor");
            _skyColors[0] = Catalogue.Col(Home ? "8fd0d6" : def.L("sky")[0]);
            _skyColors[1] = Catalogue.Col(Home ? "f7d9b0" : def.L("sky")[1]);
            Materiaux.Season(def?.O("tints"));
            Ground();
            Items();
        }

        static void Clear(Transform t)
        {
            foreach (Transform c in t) { c.gameObject.SetActive(false); Destroy(c.gameObject); }
        }

        /// Fichiers d'un lieu, pour les lire avant d'y entrer. Vide pour la maison d'une autre personne.
        public static List<string> Files(string id)
        {
            var (owner, n) = id == "home" ? (Partie.Me, 0) : Modules.ReadPlace(id);
            var home = owner != "" && owner == Partie.Me ? Modules.LotOf(Partie.Profile, n) : null;
            if (home != null) return Shells(home).Concat(home.L("items").Cast<Obj>().Select(i => "meubles/" + i.S("item"))).ToList();
            var def = Catalogue.Rooms.O(id);
            if (def == null) return new List<string>();
            return def.L("objects").Cast<List<object>>().Select(o => "meubles/" + o[0]).Prepend("salles/" + Catalogue.Base(id)).ToList();
        }

        /// Fichiers d'un lieu d'après la description reçue de l'autorité.
        public static List<string> Files(Obj room)
        {
            var home = room.O("home");
            var l = (room.L("items") ?? home?.L("items") ?? new List<object>()).Cast<Obj>().Select(i => "meubles/" + i.S("item"));
            return l.Concat(home != null ? Shells(home) : new[] { "salles/" + Catalogue.Base(room.S("id")) }).ToList();
        }

        /// La maison d'origine, de 9 cases sur 9, garde ses modèles de la v0.5. Les autres dimensions et styles sont dessinés sur place.
        static bool Exported(Obj h) => h.I("w", 9) == 9 && h.I("h", 9) == 9 && h.I("floor") < 5 && h.I("wall") < 5 && !h.B("out") && !Modules.Outdoor(h);
        static string[] Shells(Obj h) => Exported(h) ? new[] { "salles/maison_" + h.I("floor"), "salles/maison_" + h.I("wall") } : new[] { "salles/maison_0" };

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
                var info = Catalogue.Read("salles/" + Shape);
                foreach (var m in Formes.Load("salles/" + Shape)) Piece(m, info);
                if (Outdoor) Grass(info.L("grass").Cast<List<object>>().Select(Catalogue.V2).ToList());
                if (Catalogue.Rooms.O(Id).L("dance") is List<object> d) DanceFloor(d.Select(v => Obj.Int(v)).ToArray());
            }
            else if (!Exported(_snap.O("home")))
            {
                var info = Catalogue.Read("salles/maison_0");
                foreach (var m in Formes.Load("salles/maison_0")) if (m.Name.StartsWith("nuage_")) Piece(m, info);
                Shell(_snap.O("home"));
            }
            else
            {
                // La v0.5 a exporté chaque style une fois : le sol vient de l'un, les murs de l'autre.
                int f = _snap.O("home").I("floor"), w = _snap.O("home").I("wall");
                var info = Catalogue.Read("salles/maison_" + f);
                foreach (var m in Formes.Load("salles/maison_" + f)) if (!m.Name.StartsWith("mur_") && !m.Name.StartsWith("bas_")) Piece(m, info);
                foreach (var m in Formes.Load("salles/maison_" + w)) if (m.Name.StartsWith("mur_") || m.Name.StartsWith("bas_")) Piece(m, info);
            }
            if (Appareil.Leger) Formes.Leave(Home ? Shells(_snap.O("home")) : new[] { "salles/" + Shape });
            if (!Outdoor) WallBodies();
            if (City) Edges();
            MoveClouds();
            Paint();
        }

        MeshRenderer Built(string name, Forme g, bool shadow = true)
        {
            var (mesh, mats) = g.Build();
            mesh.UploadMeshData(true);
            var r = Formes.Show(_static, name, mesh, shadow, mats);
            Propre.To(r, mesh);
            return r;
        }

        /// Sol, murs et fenêtres d'une maison ou d'un terrain de n'importe quelle dimension.
        void Shell(Obj h)
        {
            float w = Size.x, d = Size.y, door = Size.y / 2 + 0.5f;
            Vector3 V(float x, float y, float z) => new Vector3(x, y, z);
            var floor = (Obj)Catalogue.Floors[h.I("floor")];
            Color a = Catalogue.Col(floor.S("a")), b = Catalogue.Col(floor.S("b")), wall = Catalogue.Col(((Obj)Catalogue.Walls[h.I("wall")]).S("a")), cream = Catalogue.Col("fff4e4");
            var g = new Forme();
            bool lawn = h.I("floor") == 6;
            string mat = lawn ? "grass" : floor.S("style") == "wood" ? "wood" : floor.S("style") == "check" ? h.I("floor") == 7 ? "gloss" : "stone" : "sofa";
            g.Box(Outdoor ? "stone" : "wood", V(w * 0.5f, -0.3f, d * 0.5f), V(w + 0.4f, 0.56f, d + 0.4f), Catalogue.Col(Outdoor ? "b99a78" : "a9764d"), 0.08f);
            void Tile(float x, float z, float sx, float sz, Color c) => g.Flat(mat, V(x, 0, z), V(x + sx, 0, z), V(x + sx, 0, z + sz), V(x, 0, z + sz), Vector3.up, c);
            if (floor.S("style") == "check") for (int x = 0; x < Size.x; x++) for (int z = 0; z < Size.y; z++) Tile(x, z, 1, 1, (x + z) % 2 == 0 ? a : b);
            else if (floor.S("style") == "wood")
                for (int row = 0; row < Size.y * 4; row++)
                    for (float x = row % 2 * -1; x < w; x += 2) Tile(Mathf.Max(x, 0), row * 0.25f, Mathf.Min(x + 2, w) - Mathf.Max(x, 0), 0.25f, Color.Lerp(a, b, Mathf.Repeat(row * 0.37f + x * 0.21f, 1)));
            else for (int z = 0; z < Size.y; z++) Tile(0, z, w, 1, z % 2 == 0 ? a : b);
            g.Flat(mat, V(-0.2f, -0.004f, -0.2f), V(w + 0.2f, -0.004f, -0.2f), V(w + 0.2f, -0.004f, d + 0.2f), V(-0.2f, -0.004f, d + 0.2f), Vector3.up, b);
            g.Box("sofa", V(w - 0.5f, 0.008f, door), V(0.76f, 0.02f, 0.76f), Catalogue.Col("e8927c"), 0.008f);
            if (Outdoor)
            {
                // Clôture basse, ouverte devant l'entrée.
                void Post(float x, float z) => g.Box("wood", V(x, 0.26f, z), V(0.1f, 0.56f, 0.1f), Catalogue.Col("f6e2c4"), 0.03f);
                void Rail(Vector3 at, Vector3 size) { foreach (float y in new[] { 0.2f, 0.4f }) g.Box("wood", at + Vector3.up * y, size, Catalogue.Col("e6cda6"), 0.02f); }
                for (int x = 0; x <= Size.x; x++) { Post(x, -0.1f); Post(x, d + 0.1f); }
                for (int z = 0; z <= Size.y; z++) { Post(-0.1f, z); Post(w + 0.1f, z); }
                Rail(V(w * 0.5f, 0, -0.1f), V(w, 0.06f, 0.04f));
                Rail(V(w * 0.5f, 0, d + 0.1f), V(w, 0.06f, 0.04f));
                Rail(V(-0.1f, 0, d * 0.5f), V(0.04f, 0.06f, d));
                Rail(V(w + 0.1f, 0, (door - 0.5f) * 0.5f), V(0.04f, 0.06f, door - 0.5f));
                Rail(V(w + 0.1f, 0, (d + door + 0.5f) * 0.5f), V(0.04f, 0.06f, d - door - 0.5f));
                Built("sol", g);
                if (lawn) Grass(Enumerable.Range(0, Size.x * Size.y).Select(i => new Vector2Int(i % Size.x, i / Size.x)).ToList());
                return;
            }
            Built("sol", g);
            for (int s = 0; s < 4; s++)
            {
                var side = Sides[s];
                bool along = side.x == 0;
                float len = along ? w : d;
                // u : le long du mur ; y : hauteur. Le mur fait 20 centimètres d'épaisseur, vers l'extérieur.
                Vector3 At(float u, float y, float deep = 0.1f) => along ? V(u, y, side.z < 0 ? -deep : d + deep) : V(side.x < 0 ? -deep : w + deep, y, u);
                Vector3 Sized(float u, float y, float thick) => along ? V(u, y, thick) : V(thick, y, u);
                var low = new Forme();
                low.Box("plastic", At(len * 0.5f, 0.1f), Sized(len + 0.4f, 0.24f, 0.21f), cream, 0.02f);
                Built("bas_" + s, low);
                var m = new Forme();
                int many = Mathf.Max(1, Mathf.RoundToInt(len / 4.5f));
                float last = -0.2f;
                void Panel(float from, float to, float y0, float y1) { if (to - from > 0.01f) m.Box("wall", At((from + to) * 0.5f, (y0 + y1) * 0.5f), Sized(to - from, y1 - y0, 0.2f), wall, 0.004f); }
                for (int i = 0; i < many; i++)
                {
                    float mid = len * (i + 0.5f) / many;
                    if (s == 3 && Mathf.Abs(mid - door) < 1.5f) continue;
                    Panel(last, mid - 0.75f, 0.2f, 2.5f);
                    Panel(mid - 0.75f, mid + 0.75f, 0.2f, 0.95f);
                    Panel(mid - 0.75f, mid + 0.75f, 2.05f, 2.5f);
                    last = mid + 0.75f;
                    m.Box("glass", At(mid, 1.5f), Sized(1.5f, 1.1f, 0.02f), new Color(0.82f, 0.94f, 1, 0.28f), 0.005f);
                    foreach (float y in new[] { 0.95f, 2.05f }) m.Box("plastic", At(mid, y, 0.08f), Sized(1.66f, 0.08f, 0.28f), cream, 0.02f);
                    foreach (float u in new[] { -0.75f, 0, 0.75f }) m.Box("plastic", At(mid + u, 1.5f, 0.08f), Sized(u == 0 ? 0.05f : 0.08f, 1.1f, u == 0 ? 0.08f : 0.26f), cream, 0.02f);
                }
                Panel(last, len + 0.2f, 0.2f, 2.5f);
                m.Box("plastic", At(len * 0.5f, 2.53f), Sized(len + 0.46f, 0.08f, 0.26f), cream, 0.02f);
                if (s == 3)
                {
                    m.Box("plastic", At(door, 1.04f, 0.02f), Sized(1.16f, 2.12f, 0.08f), cream, 0.02f);
                    m.Box("wood", At(door, 1.02f, -0.02f), Sized(0.98f, 2, 0.06f), Catalogue.Col("b9794f"), 0.02f);
                    m.Ball("gold", At(door + 0.38f, 1, -0.07f), Vector3.one * 0.045f, Catalogue.Col("ffc44d"), null, 12);
                }
                _walls.Add((Built("mur_" + s, m).gameObject, side));
            }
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
            for (int i = 0; i < (Home ? 0 : per * (Size.x + Size.y) * 2); i++) // un terrain s'arrête à sa clôture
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
            var mat = new Material(Materiaux.Shader_("YamHerbe"));
            m.UploadMeshData(true);
            Propre.To(Formes.Show(_static, "Herbe", m, false, mat), m, mat);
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
                    Propre.To(go.transform, m);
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
                var plane = new Vector3(Size.x * 0.5f, 0, Size.y * 0.5f) + w.dir * ((w.dir.x == 0 ? Size.y : Size.x) * 0.5f);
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
