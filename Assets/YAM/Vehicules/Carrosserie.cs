using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Yam
{
    /// Dessin d'un véhicule : carrosserie, roues, volant, portes, peinture, feux et tôle froissée.
    /// Sert en ville, dans la concession, dans les aperçus et pour les fauteuils des avatars.
    public class Carrosserie : MonoBehaviour
    {
        const float Far = 17; // distance où la carrosserie allégée prend le relais

        public ModeleAuto M { get; private set; }
        public Transform[] Rims { get; private set; } = new Transform[0];
        public Transform[] Stills { get; private set; } = new Transform[0]; // étriers et flou de jante : braquent sans tourner
        public Transform Helm { get; private set; }
        public Transform[] Leaves { get; private set; } = new Transform[0]; // portes du bus
        public Manette Stick { get; private set; } // fauteuils électriques
        Transform _pod, _cap;
        bool _wantLeft;
        /// Commande à gauche : le boîtier du modèle passe de l'autre côté, en miroir.
        public bool Left
        {
            set
            {
                _wantLeft = value;
                if (Stick == null) return;
                Stick.Left = value;
                _pod.localScale = new Vector3(value ? -1 : 1, 1, 1);
                if (_cap != null && _cap.gameObject.activeSelf != value) _cap.gameObject.SetActive(value);
            }
        }
        public Transform Hull { get; private set; } // tout sauf les roues : roule et tangue
        public bool Ready { get; private set; }
        public event System.Action Dressed;

        readonly Dictionary<(string, bool), Material> _mats = new Dictionary<(string, bool), Material>();
        readonly List<MeshRenderer> _veils = new List<MeshRenderer>(), _seen = new List<MeshRenderer>();
        MeshRenderer _near, _far;
        Color _paint, _cloth, _neon;
        Vector4 _lights, _blink, _hurt, _lost;
        float _veil, _piece;
        bool _gone;

        public static Carrosserie Make(Transform parent, ModeleAuto m, int layer, bool left = false)
        {
            var go = new GameObject("Carrosserie") { layer = layer };
            go.transform.SetParent(parent, false);
            var c = go.AddComponent<Carrosserie>();
            c.M = m;
            c._wantLeft = left;
            c.Hull = new GameObject("Caisse") { layer = layer }.transform;
            c.Hull.SetParent(go.transform, false);
            c.Paint(0);
            c.Cloth(0);
            c.Build();
            return c;
        }

        /// Une pièce du modèle, vide tant que le maillage n'est pas lu.
        Transform Slot(string name, Transform up, Vector3 at)
        {
            var t = new GameObject(name) { layer = gameObject.layer }.transform;
            t.SetParent(up, false);
            t.localPosition = Rep.V(at);
            return t;
        }

        async void Build()
        {
            Rims = M.Wheels.Select((w, i) => Slot(w, transform, M.Hubs[i])).ToArray();
            Stills = M.Wheels.Select((w, i) => Slot("Étrier", transform, M.Hubs[i])).ToArray();
            Leaves = M.Doors.Select(d => Slot(d, Hull, Vector3.zero)).ToArray();
            Helm = Slot("volant", Hull, M.HelmAt.p);
            TurnHelm(0);
            if (M.Kind == "chair" && M.Seat?.Stick is Vector3 stick) Stick = new Manette(Hull, stick, M.Seat.Stem);
            if (Stick != null)
            {
                _pod = Slot("Boîtier", Hull, Vector3.zero);
                if (M.Seat.Cap is float[] c)
                {
                    // Embout de l'accoudoir droit, quand la commande passe à gauche.
                    var g = new Forme();
                    var at = M.Seat.Stick.Value;
                    g.Box("plastic", new Vector3(c[0], c[1], c[2]), new Vector3(c[3], c[4], c[5]), Catalogue.Col("35263d"), 0.018f);
                    g.Ball("plastic", at + Vector3.down * 0.04f, new Vector3(0.024f, 0.008f, 0.024f), Catalogue.Col("35263d"), null, 12);
                    _cap = Slot("Embout", Hull, Vector3.zero);
                    Stick.Show(_cap, g);
                }
                _seen.AddRange(Stick.Seen);
                Left = _wantLeft;
            }
            await M.Load();
            if (_gone) return;
            _near = Show("corps", Hull, true);
            _far = Show("loin", Hull, true);
            if (_pod != null) Show("commande", _pod, true);
            var glass = Show("vitres", Hull, true);
            if (glass != null) glass.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            Show("volant", Helm, false);
            for (int i = 0; i < Rims.Length; i++)
            {
                Show(M.Wheels[i], Rims[i], false);
                if (M.Calipers.Length == 2) Show(M.Calipers[i % 2], Stills[i], false);
                if (M.Veils.Length != 2) continue;
                var v = Show(M.Veils[i % 2], Stills[i], false);
                if (v == null) continue;
                v.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                v.enabled = false;
                _veils.Add(v);
            }
            for (int i = 0; i < Leaves.Length; i++) Show(M.Doors[i], Leaves[i], true);
            Ready = true;
            Push();
            Detail(0);
            Dressed?.Invoke();
        }

        MeshRenderer Show(string name, Transform up, bool shell)
        {
            var p = M.Part(name);
            if (p == null) return null;
            var r = Formes.Show(up, name, p.Mesh, true, p.Own ?? p.Mats.Select(id => Mat(id, shell)).ToArray());
            r.gameObject.layer = gameObject.layer;
            _seen.Add(r);
            return r;
        }

        /// Matériaux propres à ce véhicule : ceux de la caisse se froissent, pas ceux des roues.
        Material Mat(string id, bool shell)
        {
            if (_mats.TryGetValue((id, shell), out var m)) return m;
            m = new Material(Materiaux.Shader_(id == "vehicle" ? "YamVehicule" : "YamVehiculeClair")) { name = id };
            if (id == "vehicle_decal") { m.SetFloat("_Mode", 1); m.SetTexture("_Sheet", ModeleAuto.Sheet); m.renderQueue = 2990; }
            if (id == "vehicle_veil") m.SetFloat("_Mode", 2);
            return _mats[(id, shell)] = m;
        }

        void OnDestroy()
        {
            _gone = true;
            Stick?.Free();
            foreach (var m in _mats.Values) Destroy(m);
        }

        // --- Réglages d'apparence ------------------------------------------------------------------

        static Color Of(string table, int i) => Catalogue.Col(((Obj)Catalogue.Cars.L(table)[Mathf.Clamp(i, 0, Voitures.Count(table) - 1)]).S("c")).linear;

        public void Paint(int i) { _paint = Of("PAINTS", i); Push(); }
        public void Cloth(int i) { _cloth = Of("CLOTHS", i); Push(); }
        public void Colors(Color paint, Color cloth) { (_paint, _cloth) = (paint.linear, cloth.linear); Push(); }

        /// Phares, feux de jour, frein, recul ; clignotants gauche et droit ; liseré.
        public void Shine(Vector4 lights, Vector2 blink, Color neon)
        {
            if (lights == _lights && (Vector4)blink == _blink && neon == _neon) return;
            (_lights, _blink, _neon) = (lights, blink, neon);
            Push();
        }

        /// Tôle froissée. `piece` de 1 à 4 : ne montrer que la pièce tombée de ce côté.
        public void Hurt(Vector4 hurt, int lost, int piece = 0)
        {
            _hurt = hurt;
            _lost = new Vector4(lost & 1, lost >> 1 & 1, lost >> 2 & 1, lost >> 3 & 1);
            _piece = piece;
            Push();
        }

        void Push()
        {
            foreach (var e in _mats)
            {
                var m = e.Value;
                m.SetVector("_Paint", _paint);
                m.SetVector("_Cloth", _cloth);
                m.SetVector("_Neon", _neon);
                m.SetVector("_Lights", _lights);
                m.SetVector("_Blink", _blink);
                m.SetFloat("_Veil", _veil);
                if (!e.Key.Item2) continue;
                bool bad = _hurt != Vector4.zero || _lost != Vector4.zero || _piece > 0;
                if (bad) m.EnableKeyword("_HURT"); else m.DisableKeyword("_HURT");
                m.SetVector("_Hurt", _hurt);
                m.SetVector("_Lost", _lost);
                m.SetVector("_Zone", M.Cut);
                m.SetVector("_Crushing", new Vector4(M.Size.z * 0.5f, -M.Size.z * 0.5f, M.Wide, M.Deep));
                m.SetFloat("_Piece", _piece);
            }
        }

        // --- Mouvements ----------------------------------------------------------------------------

        /// Roues : `turn` en radians, positif à gauche ; `path` : distance parcourue.
        public void Roll(float turn, float path, float speed)
        {
            for (int i = 0; i < Rims.Length; i++)
            {
                var t = Quaternion.AngleAxis(System.Array.IndexOf(M.Turns, i) >= 0 ? turn * Mathf.Rad2Deg : 0, Vector3.up);
                float r = M.Kind == "car" || M.Hubs[i].y < 0.02f ? M.Radius : M.Hubs[i].y;
                Rims[i].localRotation = Rep.Q(t * Quaternion.AngleAxis(Mathf.Repeat(path / r, 2 * Mathf.PI) * Mathf.Rad2Deg, Vector3.right));
                Stills[i].localRotation = Rep.Q(t);
            }
            float veil = Calc.Step(4, 8, Mathf.Abs(speed));
            if (_veils.Count > 0 && Mathf.Abs(veil - _veil) > 0.005f)
            {
                _veil = veil;
                foreach (var v in _veils) v.enabled = veil > 0.01f;
                foreach (var e in _mats) e.Value.SetFloat("_Veil", veil);
            }
            TurnHelm(turn);
        }

        void TurnHelm(float turn)
        {
            Helm.localRotation = Rep.Q(M.HelmAt.q * Quaternion.AngleAxis(-turn * 2.6f * Mathf.Rad2Deg, Vector3.forward));
            Helm.localScale = Vector3.one * M.HelmAt.s;
        }

        /// Vantaux du bus : ils sortent un peu, puis glissent le long de la carrosserie.
        public void Open(float k)
        {
            for (int i = 0; i < Leaves.Length; i++)
                Leaves[i].localPosition = Rep.V(-0.075f * Calc.Step(0, 0.25f, k), 0, 0.62f * Calc.Step(0.15f, 1, k) * (i == 0 ? 1 : -1));
        }

        /// Carrosserie allégée au loin.
        public void Detail(float distance)
        {
            if (_near == null || _far == null) return;
            bool far = distance > (Far + Mathf.Max(M.Size.z - 4.2f, 0)) * (Qualite.Rank == 0 ? 0.6f : 1);
            _near.enabled = !far;
            _far.enabled = far;
        }

        public void Visible(bool on) { foreach (var r in _seen) r.enabled = on && !_veils.Contains(r); if (on) Detail(0); }
    }
}
