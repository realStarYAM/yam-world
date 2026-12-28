using System;
using System.Collections.Generic;
using UnityEngine;

namespace Yam
{
    /// Meuble ou objet de décor, posé sur la grille.
    public class Meuble : MonoBehaviour
    {
        public string Item;
        public int Uid = -1, Rot;
        public Vector2Int Tile;
        public Light Lamp;
        public RectInt Area => Catalogue.Area(Item, Tile.x, Tile.y, Rot);
        public float Height { get; private set; }

        readonly List<(MeshRenderer r, Formes.Modele m)> _parts = new List<(MeshRenderer, Formes.Modele)>();
        readonly List<Action<float>> _movers = new List<Action<float>>();
        MaterialPropertyBlock _tint;
        float _t;

        public static Meuble Make(Transform parent, string item, int rot, Vector2Int at, int uid = -1, bool solid = true)
        {
            var go = new GameObject(item);
            go.transform.SetParent(parent, false);
            var f = go.AddComponent<Meuble>();
            f.Item = item;
            f.Uid = uid;
            f._t = UnityEngine.Random.value * 10;
            var box = new Bounds();
            foreach (var m in Formes.Load("meubles/" + (Catalogue.Furniture.ContainsKey(item) ? item : "pouf")))
            {
                f._parts.Add((Formes.Show(go.transform, m), m));
                box.Encapsulate(m.Mesh.bounds);
            }
            f.Height = Mathf.Max(0.05f, box.max.y);
            f.Extras();
            if (solid) f.Body(box);
            f.Place(at, rot);
            return f;
        }

        public void Place(Vector2Int at, int rot)
        {
            Tile = at;
            Rot = rot;
            var s = Catalogue.Footprint(Item, rot);
            transform.localPosition = Rep.V(at.x + s.x * 0.5f, 0, at.y + s.y * 0.5f);
            transform.localRotation = Rep.Yaw(-rot * Math.PI * 0.5);
        }

        void Body(Bounds box)
        {
            var size = Catalogue.V2(Catalogue.Thing(Item).L("size"));
            var s = new Vector3(Mathf.Min(box.size.x, size.x), Mathf.Max(box.max.y, 0.04f), Mathf.Min(box.size.z, size.y));
            if (Item.StartsWith("socle_")) s.y = 1.4f; // avec la voiture exposée
            if (Item == "arbre" || Item == "reverbere" || Item == "lampe" || Item == "vip_lampe" || Item == "palmier" || Item == "fete_parasol" || Item == "fete_etoiles") s = new Vector3(0.32f, s.y, 0.32f);
            Formes.Box(transform, Catalogue.Flat(Item) ? Couche.Flat : Couche.Item, new Vector3(0, s.y * 0.5f, 0), s);
        }

        /// Assise : hauteur, bord avant et dossier.
        public static (float top, float front, float back) Seat(string item)
        {
            var s = Catalogue.Seats.O(item);
            return s == null ? (0.4f, 0.25f, -0.2f) : ((float)s.F("top"), (float)s.F("front"), (float)s.F("back"));
        }

        public bool Useful => Catalogue.Thing(Item).B("seat") || Catalogue.Thing(Item).S("use") != "";

        public void Highlight(Color? c)
        {
            _tint = _tint ?? new MaterialPropertyBlock();
            _tint.SetColor("_Overlay", (c ?? Color.clear).linear);
            foreach (var p in _parts) p.r.SetPropertyBlock(c == null ? null : _tint);
        }

        public void Fade(bool on)
        {
            foreach (var p in _parts) p.r.sharedMaterials = on ? p.m.See : p.m.Solid;
        }

        /// Meuble en cours de placement : vert si la place convient, rouge sinon.
        public void Ghost(bool ok)
        {
            _tint = _tint ?? new MaterialPropertyBlock();
            var c = ok ? new Color(0.35f, 0.9f, 0.5f, 0.45f) : new Color(1, 0.3f, 0.25f, 0.55f);
            _tint.SetColor("_Overlay", c.linear);
            _tint.SetFloat("_Alpha", 0.75f);
            foreach (var p in _parts)
            {
                p.r.sharedMaterials = p.m.See;
                p.r.SetPropertyBlock(_tint);
            }
        }

        void Update()
        {
            if (_shown.Count > 0 && Hud.Me?.World?.Rig is CameraYam rig)
                foreach (var c in _shown) c.Detail(Vector3.Distance(rig.transform.position, c.transform.position));
            if (Reglages.Calm || _movers.Count == 0) return;
            _t += Time.deltaTime;
            foreach (var f in _movers) f(_t);
        }

        void Move(Transform n, Action<Transform, float> f)
        {
            _movers.Add(t => f(n, t));
            f(n, _t);
        }

        Transform Dot(float x, float y, float z, string mat, Color c) => Formes.Ball(transform, new Vector3(x, y, z), mat, c).transform;

        readonly List<Carrosserie> _shown = new List<Carrosserie>();

        /// Voiture exposée, immobile.
        void Exhibit(string id, int paint, Vector3 at, float turn)
        {
            var c = Carrosserie.Make(transform, ModeleAuto.Get(id), gameObject.layer);
            c.Paint(paint);
            c.transform.localPosition = Rep.V(at);
            c.transform.localRotation = Rep.Yaw(turn);
            _shown.Add(c);
        }

        static Font _letters;
        static Material _ink;

        /// Enseigne posée sur la façade.
        void Sign(string text, Vector3 at, float size)
        {
            if (_letters == null) _letters = Resources.Load<Font>("Interface/NotoSans-Regular");
            if (_ink == null) _ink = new Material(Materiaux.Shader_("YamLettres")) { color = Catalogue.Col("fff4e4") };
            var t = new GameObject("Enseigne").AddComponent<TextMesh>();
            t.transform.SetParent(transform, false);
            t.transform.localPosition = Rep.V(at);
            t.transform.localRotation = Quaternion.Euler(0, 180, 0);
            (t.font, t.fontStyle, t.fontSize, t.characterSize) = (_letters, FontStyle.Bold, 96, size * 10 / 96);
            (t.anchor, t.alignment, t.text) = (TextAnchor.MiddleCenter, TextAlignment.Center, text);
            _ink.mainTexture = _letters.material.mainTexture;
            t.GetComponent<MeshRenderer>().sharedMaterial = _ink;
        }

        /// Éléments vivants : lumières, eau, poissons, portail.
        void Extras()
        {
            if (Item == "reverbere" || Item == "lampe" || MeublesYam.Lights.ContainsKey(Item))
            {
                var (high, warm) = MeublesYam.Lights.TryGetValue(Item, out var own) ? own : (Item == "lampe" ? 1.2f : 1.92f, "ffcf85");
                var go = new GameObject("Lampe");
                go.transform.SetParent(transform, false);
                go.transform.localPosition = new Vector3(0, high, 0);
                Lamp = go.AddComponent<Light>();
                Lamp.type = LightType.Point;
                Lamp.color = Catalogue.Col(warm);
                Lamp.range = 5;
                Lamp.intensity = 0;
            }
            switch (Item)
            {
                case "fontaine":
                    for (int i = 0; i < 10; i++)
                    {
                        float a = i * Mathf.PI / 5, phase = i * 0.1f;
                        Move(Dot(0.035f, 0.035f, 0.035f, "glass", new Color(0.8f, 0.96f, 1, 0.8f)), (n, t) =>
                        {
                            float k = Mathf.Repeat(t * 0.55f + phase, 1);
                            n.localPosition = new Vector3(Mathf.Cos(a) * 0.62f * k, 1.12f + 0.75f * k - 1.55f * k * k, Mathf.Sin(a) * 0.62f * k);
                        });
                    }
                    break;
                case "aquarium":
                    for (int i = 0; i < 3; i++)
                    {
                        int q = i;
                        Move(Dot(0.075f, 0.05f, 0.03f, "gloss", Catalogue.Col(new[] { "ff8f4f", "ffd34f", "e985a9" }[i])), (n, t) =>
                        {
                            float a = t * (0.35f + q * 0.1f) + q * 2;
                            n.localPosition = new Vector3(Mathf.Cos(a) * 0.24f, 0.78f + q * 0.13f, Mathf.Sin(a) * 0.17f);
                            n.localRotation = Quaternion.Euler(0, -a * Mathf.Rad2Deg - 90, 0);
                        });
                    }
                    break;
                case "arche":
                    var veil = Dot(0.36f, 0.72f, 0.02f, "plastic", Color.white);
                    veil.GetComponent<MeshRenderer>().sharedMaterial = Materiaux.Veil(new Color(1, 0.86f, 0.55f, 0.55f) * 1.15f);
                    veil.localPosition = new Vector3(0, 0.82f, 0);
                    Move(veil, (n, t) => n.localScale = new Vector3(1 + Mathf.Sin(t * 0.9f) * 0.05f, 1, 1));
                    break;
                case "mare":
                    var duck = new GameObject("Canard").transform;
                    duck.SetParent(transform, false);
                    void Bit(string mat, Vector3 at, Vector3 r, string c) => Formes.Ball(duck, r, mat, Catalogue.Col(c)).transform.localPosition = at;
                    Bit("cloth", Vector3.zero, new Vector3(0.09f, 0.07f, 0.12f), "ffe08a");
                    Bit("cloth", new Vector3(0, 0.1f, 0.07f), Vector3.one * 0.06f, "ffe08a");
                    Bit("plastic", new Vector3(0, 0.09f, 0.14f), new Vector3(0.03f, 0.012f, 0.03f), "ff8f4f");
                    foreach (float x in new[] { -0.03f, 0.03f }) Bit("gloss", new Vector3(x, 0.12f, 0.115f), Vector3.one * 0.011f, "2b1633");
                    Move(duck, (n, t) =>
                    {
                        float a = t * 0.22f;
                        n.localPosition = new Vector3(-Mathf.Cos(a) * 0.52f, 0.08f + Mathf.Sin(t * 1.6f) * 0.006f, Mathf.Sin(a) * 0.5f);
                        n.localRotation = Rep.Yaw(-a);
                    });
                    break;
                case "concession":
                    Exhibit("bugatti_chiron", 0, new Vector3(-4.25f, 0.1f, 0.1f), 0.16f);
                    Exhibit("bmw_i8_police", 0, new Vector3(-1.15f, 0.1f, 0.1f), 0);
                    Exhibit("mercedes_holo", 0, new Vector3(1.95f, 0.1f, 0.1f), -0.16f);
                    Sign("YAM MOTORS", new Vector3(0, 3.12f, 2.87f), 0.36f);
                    break;
                case "socle_m8": Exhibit("bmw_m8", 0, new Vector3(0, 0.12f, 0), 0); break;
                case "socle_yamini": Exhibit("yamini", 6, new Vector3(0, 0.12f, 0), 0); break;
                case "garage_fond": Sign("GARAGE", new Vector3(0, 2.62f, 6.59f), 0.34f); break;
                case "boutique": Sign("MEUBLES", new Vector3(0, 2.05f, 1.9f), 0.22f); break;
                case "borne":
                    Move(Dot(0.05f, 0.04f, 0.008f, "glow:ff8f4f", Color.white), (n, t) => n.localPosition = new Vector3(-Mathf.Sin(t * 0.9f) * 0.2f, 0.93f, 0.24f));
                    break;
            }
        }
    }
}
