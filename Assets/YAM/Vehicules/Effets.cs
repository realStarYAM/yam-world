using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

namespace Yam
{
    /// Bouffées rondes de dessin animé : un nuage après un choc, ou un filet continu pour un véhicule très abîmé.
    public class Fumee : MonoBehaviour
    {
        class Bouffee { public Transform T; public MeshRenderer R; public Vector3 At, Go; public float Age, Size; }
        static readonly int Tint = Shader.PropertyToID("_Color");
        readonly List<Bouffee> _all = new List<Bouffee>();
        MaterialPropertyBlock _block;
        Material _mat;
        bool _steady;
        float _life;

        public static Fumee Make(Transform on, Vector3 at, bool steady)
        {
            var f = new GameObject("Fumée").AddComponent<Fumee>();
            f.transform.SetParent(on, false);
            f.transform.localPosition = at;
            f._steady = steady;
            f._life = steady ? 1.6f : 1;
            f._mat = Materiaux.Veil(Color.white);
            f._block = new MaterialPropertyBlock();
            int n = steady ? 7 : 16;
            for (int i = 0; i < n; i++)
            {
                var b = new Bouffee { R = Formes.Ball(f.transform, Vector3.one * 0.5f, "cloth", Color.white) };
                b.R.sharedMaterial = f._mat;
                b.R.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                b.T = b.R.transform;
                f.Launch(b);
                if (steady) b.Age = -i * f._life / n;
                f._all.Add(b);
            }
            f.Update();
            return f;
        }

        void Launch(Bouffee b)
        {
            b.Age = 0;
            b.At = Random.insideUnitSphere * 0.2f;
            var way = Quaternion.AngleAxis(Random.Range(0, 360f), Vector3.up) * Quaternion.AngleAxis(Random.Range(0, _steady ? 14 : 80f), Vector3.right) * Vector3.up;
            b.Go = way * (_steady ? Random.Range(0.5f, 0.9f) : Random.Range(1.2f, 3));
            b.Size = _steady ? Random.Range(0.22f, 0.4f) : Random.Range(0.3f, 0.65f);
        }

        void OnDestroy() => Destroy(_mat);

        void Update()
        {
            float dt = Time.deltaTime;
            bool any = false;
            foreach (var b in _all)
            {
                b.Age += dt;
                if (b.Age > _life && _steady) Launch(b);
                bool on = b.Age >= 0 && b.Age <= _life;
                b.R.enabled = on;
                if (!on) { any |= b.Age < 0; continue; }
                any = true;
                float k = b.Age / _life;
                b.Go = Vector3.MoveTowards(b.Go, Vector3.zero, 2 * dt) + Vector3.up * 0.5f * dt;
                b.At += b.Go * dt;
                b.T.localPosition = b.At;
                b.T.localScale = Vector3.one * b.Size * (k < 0.25f ? Mathf.Lerp(0.25f, 1, k * 4) : Mathf.Lerp(1, 0.7f, (k - 0.25f) / 0.75f));
                float light = Mathf.Lerp(0.8f, 0.7f, k) * Mathf.Lerp(1, 0.4f, Mathf.Clamp01(Lieu.Dusk - 0.5f));
                _block.SetColor(Tint, new Color(light, light, light * 1.05f, 0.75f * (1 - k)));
                b.R.SetPropertyBlock(_block);
            }
            if (!any) Destroy(gameObject);
        }
    }

    /// Pièce de carrosserie qui saute, rebondit au sol et s'efface. Elle ne touche personne.
    public class Morceau : MonoBehaviour
    {
        const float Gone = 6;
        Vector3 _go, _spin, _half;
        float _t;

        public static bool Shed(Vehicule car, int zone)
        {
            var box = car.M.PieceBox(zone);
            var part = car.M.Part("corps");
            if (box.size == Vector3.zero || part == null) return false;
            var m = new GameObject("Morceau").AddComponent<Morceau>();
            m.transform.SetParent(car.transform.parent, false);
            var mid = Rep.V(box.center);
            m.transform.SetPositionAndRotation(car.Frame.TransformPoint(mid), car.Frame.rotation);
            var look = Carrosserie.Make(m.transform, car.M, 0);
            look.transform.localPosition = -mid;
            look.Paint(car.Data.I("paint"));
            look.Hurt(new Vector4(0.35f, 0.35f, 0.2f, 0.2f), 0, zone + 1);
            void Only()
            {
                look.Helm.gameObject.SetActive(false);
                foreach (var t in look.Rims) t.gameObject.SetActive(false);
                foreach (var t in look.Stills) t.gameObject.SetActive(false);
                foreach (var t in look.Leaves) t.gameObject.SetActive(false);
                if (look.Hull.Find("vitres") is Transform g) g.gameObject.SetActive(false);
            }
            look.Dressed += Only;
            m._half = box.size * 0.5f;
            var way = car.transform.rotation * (zone switch { 0 => Vector3.forward, 1 => Vector3.back, 2 => Vector3.left, _ => Vector3.right });
            m._go = car.Velocity * 0.3f + way * 1.6f + Vector3.up * 3.4f;
            m._spin = Reglages.Calm ? Vector3.zero : new Vector3(143, -86, 115);
            return true;
        }

        void Update()
        {
            float dt = Mathf.Min(Time.deltaTime, 0.05f);
            _t += dt;
            _go += Vector3.down * 9.8f * dt;
            transform.position += _go * dt;
            transform.Rotate(_spin * dt, Space.World);
            // Hauteur de la boîte penchée : la pièce ne s'enfonce pas dans le sol.
            Vector3 x = transform.right * _half.x, y = transform.up * _half.y, z = transform.forward * _half.z;
            float low = Mathf.Abs(x.y) + Mathf.Abs(y.y) + Mathf.Abs(z.y);
            if (transform.position.y < low)
            {
                transform.position = new Vector3(transform.position.x, low, transform.position.z);
                _go = new Vector3(_go.x * 0.6f, Mathf.Abs(_go.y) > 0.8f ? -_go.y * 0.35f : 0, _go.z * 0.6f);
                _spin *= 0.5f;
                if (_go.y == 0)
                {
                    // Elle finit couchée à plat.
                    var flat = Quaternion.Euler(0, transform.eulerAngles.y, 0);
                    transform.rotation = Quaternion.Slerp(transform.rotation, flat, dt * 8);
                    _go = Vector3.MoveTowards(_go, Vector3.zero, dt * 4);
                }
            }
            if (_t > Gone) transform.localScale = Vector3.one * Mathf.Max(0.01f, 1 - (_t - Gone) * 2);
            if (_t > Gone + 0.5f) Destroy(gameObject);
        }
    }

    /// Étoile « BOOM ! » de bande dessinée. Elle grandit une fois puis s'efface : aucun éclair.
    /// En mode calme, elle apparaît sans bouger.
    public class Etoile : VisualElement
    {
        const float Life = 1.15f;
        static readonly (float size, Color col)[] Layers = { (1.16f, Catalogue.Col("2b1633")), (1, Catalogue.Col("ff8f2f")), (0.76f, Catalogue.Col("ffe066")) };
        readonly float _force;
        readonly Label _word;
        float _t, _r;

        public static string Word(float f) => f < 0.22f ? "BOING !" : f < 0.5f ? "CRAC !" : "BOOM !";

        public Etoile(float force)
        {
            _force = force;
            name = Word(force);
            this.Ghost();
            style.position = Position.Absolute;
            style.width = style.height = 0;
            style.overflow = Overflow.Visible;
            generateVisualContent += Draw;
            _word = Ui.Label(Word(force), 24, 700);
            _word.style.position = Position.Absolute;
            _word.style.color = Catalogue.Col("a3161f");
            _word.style.width = 300;
            _word.style.left = -150;
            _word.style.height = 60;
            _word.style.top = -30;
            _word.style.unityTextAlign = TextAnchor.MiddleCenter;
            _word.style.unityTextOutlineColor = Color.white;
            _word.style.unityTextOutlineWidth = 0.6f;
            _word.style.rotate = new Rotate(-7);
            Add(_word);
        }

        /// Faux quand elle a fini.
        public bool Step(float dt, Vector2? at)
        {
            _t += dt;
            if (_t > Life) { RemoveFromHierarchy(); return false; }
            this.Show(at != null);
            if (at != null) (style.left, style.top) = (at.Value.x, at.Value.y);
            float k = _t / Life;
            _r = Mathf.Lerp(34, 74, _force) * (Reglages.Calm ? 1 : (1 - Mathf.Pow(1 - Mathf.Min(k * 5, 1), 3)) * (1 + 0.08f * Mathf.Sin(k * 9) * (1 - k)));
            style.opacity = 1 - Calc.Step(0.6f, 1, k);
            _word.style.fontSize = Mathf.Max(_r * 0.52f, 8);
            MarkDirtyRepaint();
            return true;
        }

        void Draw(MeshGenerationContext c)
        {
            var p = c.painter2D;
            foreach (var (size, col) in Layers)
            {
                p.fillColor = col;
                p.BeginPath();
                for (int i = 0; i < 22; i++)
                {
                    float a = 2 * Mathf.PI * i / 22 - 0.12f, far = _r * size * (i % 2 == 0 ? 1 + 0.12f * Mathf.Sin(i * 2.7f) : 0.68f);
                    var v = new Vector2(Mathf.Cos(a) * 1.35f, Mathf.Sin(a)) * far;
                    if (i == 0) p.MoveTo(v); else p.LineTo(v);
                }
                p.ClosePath();
                p.Fill();
            }
        }
    }
}
