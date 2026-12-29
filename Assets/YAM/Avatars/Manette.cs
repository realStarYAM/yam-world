using System.Collections.Generic;
using UnityEngine;

namespace Yam
{
    /// Commande d'un fauteuil électrique : un boîtier sur l'accoudoir et un joystick qui penche selon la direction.
    public class Manette
    {
        const float Low = 0.038f; // du boîtier au centre de la poignée
        readonly Transform _root, _lever;
        readonly Vector3 _at;
        public readonly List<MeshRenderer> Seen = new List<MeshRenderer>();
        readonly List<Mesh> _mine = new List<Mesh>();
        Vector2 _lean;
        int _side = -1;

        /// `at` : centre de la poignée au repos, à droite, dans nos axes et le repère de `up`.
        public Manette(Transform up, Vector3 at, string style = "")
        {
            _at = at;
            _root = Node("Commande", up);
            _lever = Node("Joystick", _root);
            _lever.localPosition = Vector3.down * Low;
            Color dark = Catalogue.Col("35263d"), grey = Catalogue.Col("5a4a58");
            // « champignon » et « tige » se posent sur le boîtier du modèle ; sinon la commande a le sien.
            var box = new Forme();
            if (style == "") box.Box("plastic", new Vector3(0, -0.067f, -0.015f), new Vector3(0.058f, 0.058f, 0.12f), dark, 0.014f);
            box.Ball("plastic", new Vector3(0, -Low, 0), style == "tige" ? new Vector3(0.017f, 0.008f, 0.017f) : new Vector3(0.022f, 0.01f, 0.022f), grey, null, 12);
            if (style == "") box.Ball("glow_7ee08a", new Vector3(0, -Low, 0.031f), new Vector3(0.006f, 0.003f, 0.006f), Color.white, null, 6);
            Show(_root, box);
            var stick = new Forme();
            stick.Tube("metal", new[] { Vector3.zero, Vector3.up * Low }, new[] { 0.006f, 0.006f }, grey, 8);
            if (style == "champignon") stick.Ball("plastic", Vector3.up * Low, new Vector3(0.0165f, 0.011f, 0.0165f), dark, null, 14);
            else if (style == "tige") stick.Tube("plastic", new[] { Vector3.up * 0.014f, Vector3.up * (Low + 0.004f) }, new[] { 0.008f, 0.01f }, dark, 10);
            else stick.Ball("gloss", Vector3.up * Low, new Vector3(0.0135f, 0.016f, 0.0135f), Catalogue.Col("d6452f"), null, 12);
            Show(_lever, stick);
            Left = false;
        }

        static Transform Node(string name, Transform up)
        {
            var t = new GameObject(name) { layer = up.gameObject.layer }.transform;
            t.SetParent(up, false);
            return t;
        }

        public void Show(Transform up, Forme g)
        {
            var (mesh, mats) = g.Build();
            _mine.Add(mesh);
            var r = Formes.Show(up, "Commande", mesh, true, mats);
            r.gameObject.layer = up.gameObject.layer;
            Seen.Add(r);
        }

        /// Commande posée à gauche plutôt qu'à droite.
        public bool Left
        {
            get => _side == 1;
            set
            {
                int side = value ? 1 : 0;
                if (side == _side) return;
                _side = side;
                _root.localPosition = Rep.V(new Vector3(value ? -_at.x : _at.x, _at.y, _at.z));
            }
        }

        public Vector2 Lean => _lean;
        /// Centre de la poignée, dans le monde.
        public Vector3 Knob => _lever.TransformPoint(Vector3.up * Low);

        /// Direction voulue : x vers la gauche, y vers l'avant, de -1 à 1. Le ressort ramène au centre.
        public void Drive(Vector2 want, float delta)
        {
            _lean = Vector2.MoveTowards(_lean, Vector2.ClampMagnitude(want, 1), delta * 4.5f);
            _lever.localRotation = Rep.Q(Quaternion.FromToRotation(Vector3.up, new Vector3(_lean.x * 0.34f, 1, _lean.y * 0.34f)));
        }

        public void Free() { foreach (var m in _mine) Object.Destroy(m); }
    }
}
