using UnityEngine;

namespace Yam
{
    /// Yamou, la petite boule de feuilles du potager : elle trottine derrière la personne qui la promène.
    public class Yamou : MonoBehaviour
    {
        const float Near = 0.72f;
        static Mesh _mesh;
        static Material[] _mats;
        Personne _who;
        Transform _shape;
        float _hop, _yaw;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Reset() { _mesh = null; _mats = null; }

        public static Yamou With(Personne who)
        {
            var y = new GameObject("Yamou de " + who.Name).AddComponent<Yamou>();
            y.transform.SetParent(who.View.transform, false);
            y._who = who;
            y._shape = new GameObject("Forme").transform;
            y._shape.SetParent(y.transform, false);
            y.transform.position = y.Behind();
            y._yaw = who.Body.eulerAngles.y;
            if (_mesh == null) (_mesh, _mats) = Draw();
            Formes.Show(y._shape, "Corps", _mesh, true, _mats);
            return y;
        }

        /// Dessin original : un bouquet rond de feuilles, deux yeux doux, une pousse et quatre petites pattes.
        static (Mesh, Material[]) Draw()
        {
            var g = new Forme();
            Color C(string h) => Catalogue.Col(h);
            Vector3 V(float x, float y, float z) => new Vector3(x, y, z);
            g.Ball("leaf", V(0, 0.2f, 0), V(0.17f, 0.155f, 0.17f), C("7dbb63"), null, 18);
            for (int ring = 0; ring < 3; ring++)
                for (int i = 0; i < 9; i++)
                {
                    float a = (i + ring * 0.5f) * 2 * Mathf.PI / 9, tilt = (0.15f + ring * 0.5f), y = 0.2f + 0.13f * Mathf.Sin(tilt), r = 0.165f * Mathf.Cos(tilt);
                    // Le devant reste dégagé pour le visage.
                    if (Mathf.Sin(a) > 0.72f && ring < 2) continue;
                    g.Ball("leaf", V(Mathf.Cos(a) * r, y, Mathf.Sin(a) * r), V(0.035f, 0.07f, 0.055f), C(i % 2 == 0 ? "6fae5a" : "93cc73"), Quaternion.Euler(-28 * Mathf.Sin(a), 0, 28 * Mathf.Cos(a)), 8);
                }
            foreach (float s in new[] { -1f, 1f })
            {
                g.Ball("gloss", V(0.062f * s, 0.225f, 0.155f), V(0.022f, 0.03f, 0.014f), C("2b1633"), null, 9);
                g.Ball("gloss", V(0.062f * s + 0.007f, 0.236f, 0.167f), Vector3.one * 0.007f, Color.white, null, 6);
                g.Ball("cloth", V(0.1f * s, 0.185f, 0.142f), V(0.022f, 0.012f, 0.008f), C("ff9fa8"), null, 7);
                g.Ball("leaf", V(0.045f * s, 0.4f, 0), V(0.05f, 0.016f, 0.028f), C("a7dc83"), Quaternion.Euler(0, 0, 32 * s), 8);
                foreach (float z in new[] { -0.07f, 0.08f }) g.Ball("wood", V(0.08f * s, 0.035f, z), V(0.034f, 0.036f, 0.044f), C("b98a5c"), null, 8);
            }
            g.Tube("wood", new[] { V(0, 0.33f, 0), V(0.006f, 0.37f, 0), V(0, 0.4f, 0) }, new[] { 0.012f, 0.01f, 0.008f }, C("8a5f3a"), 7);
            g.Ring("gloss", V(0, 0.197f, 0.166f), 0.02f, 0.005f, C("2b1633"), null, Mathf.PI * 1.1f, Mathf.PI * 1.9f, 8);
            var (m, mats) = g.Build();
            m.name = "yamou";
            return (m, mats);
        }

        Vector3 Behind()
        {
            var b = _who.Body;
            var at = _who.transform.position - b.forward * Near * 0.8f + b.right * Near * 0.5f;
            at.y = 0;
            return at;
        }

        void LateUpdate()
        {
            bool seen = _who.Body.gameObject.activeSelf && !_who.Riding;
            if (_shape.gameObject.activeSelf != seen) { _shape.gameObject.SetActive(seen); transform.position = Behind(); }
            if (!seen) return;
            Vector3 at = transform.position, foot = _who.transform.position;
            foot.y = at.y = 0;
            var gap = foot - at;
            float far = gap.magnitude, dt = Time.deltaTime;
            if (far > 5) { transform.position = Behind(); return; }
            // Elle part quand on s'éloigne et s'arrête à côté, jamais dans les pieds.
            float speed = far > Near ? Mathf.Min((far - Near) * 3.2f, 5.5f) : 0;
            transform.position = at + gap.normalized * speed * dt;
            var look = speed > 0.1f || far > 0.05f ? gap : _who.Body.forward;
            _yaw = Mathf.LerpAngle(_yaw, Mathf.Atan2(look.x, look.z) * Mathf.Rad2Deg, 1 - Mathf.Exp(-9 * dt));
            transform.rotation = Quaternion.Euler(0, _yaw, 0);
            bool runs = speed > 0.25f;
            _hop = runs || _hop % Mathf.PI > 0.15f ? _hop + dt * 11 : 0;
            float up = Mathf.Abs(Mathf.Sin(_hop)) * 0.07f;
            _shape.localPosition = Vector3.up * up;
            _shape.localScale = new Vector3(1 - up * 0.6f, 1 + up, 1 - up * 0.6f);
        }
    }
}
