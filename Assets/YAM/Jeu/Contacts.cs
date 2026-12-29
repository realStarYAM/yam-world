using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Yam
{
    /// Bruits de contact, calculés sur l'appareil à partir de ce qui est affiché. Personne n'est blessé : les trajets ne changent pas.
    /// Aucun personnage ne parle ni n'écrit de lui-même après un contact.
    public class Contacts : MonoBehaviour
    {
        public const float Pause = 5; // chaque bruit au plus toutes les 5 secondes
        const float Reach = 14; // seulement près de nous

        // Deux bruitages, jamais mélangés, chacun avec sa source et sa pause. Un fauteuil roulant n'en fait aucun :
        //  - Boom : une personne à pied touche un meuble ou le décor, jamais quelqu'un ;
        //  - Voiture : choc entre une voiture et autre chose, déclenché par la conduite seule (Crash).
        public class Bruit { public float At; public string Id, Pid; }
        public readonly List<Bruit> Sounds = new List<Bruit>();
        public AudioSource Boom { get; private set; }
        public AudioSource Car { get; private set; }
        const float Brush = 0.36f; // distance à un meuble en dessous de laquelle le corps le touche
        float _nextBoom, _nextCrash;

        readonly Dictionary<string, AudioClip> _clips = new Dictionary<string, AudioClip>();
        readonly Dictionary<string, float> _seen = new Dictionary<string, float>();
        float _tick;

        void Awake()
        {
            Boom = Effect("Boom");
            Car = Effect("CollisionVoiture");
            foreach (var id in new[] { "Boom", "CollisionVoiture" }) _clips[id] = Even(Resources.Load<AudioClip>("Sons/" + id), 0.06f);
        }

        static AudioSource Effect(string name)
        {
            var s = new GameObject(name).AddComponent<AudioSource>();
            s.playOnAwake = s.loop = false;
            s.spatialBlend = 1;
            s.dopplerLevel = 0;
            s.rolloffMode = AudioRolloffMode.Linear;
            s.priority = 80;
            s.volume = 0.7f;
            return s;
        }

        public AudioClip Clip(string id) => _clips[id];
        /// Même niveau moyen pour les deux bruitages, sans jamais dépasser 70 % de l'amplitude.
        static AudioClip Even(AudioClip c, float level)
        {
            if (c == null) return null;
            var d = new float[c.samples * c.channels];
            if (!c.LoadAudioData() || !c.GetData(d, 0)) return c;
            Measure(d, out float mean, out float peak);
            if (mean <= 0) return c;
            float gain = Mathf.Min(level / mean, 0.7f / peak);
            for (int i = 0; i < d.Length; i++) d[i] *= gain;
            var o = AudioClip.Create(c.name, c.samples, c.channels, c.frequency, false);
            o.SetData(d, 0);
            Resources.UnloadAsset(c);
            return o;
        }

        /// Niveau moyen (les silences ne comptent pas) et crête.
        public static void Measure(float[] d, out float mean, out float peak)
        {
            peak = d.Length == 0 ? 0 : d.Max(Mathf.Abs);
            double sum = 0;
            long n = 0;
            for (int i = 0; i + 882 <= d.Length; i += 882)
            {
                double e = 0;
                for (int k = i; k < i + 882; k++) e += d[k] * d[k];
                if (e / 882 < peak * peak * 0.0025f) continue;
                sum += e;
                n += 882;
            }
            mean = n == 0 ? 0 : (float)Math.Sqrt(sum / n);
        }

        void LateUpdate()
        {
            if (Time.time < _tick || Intro.Active) return;
            _tick = Time.time + 0.08f;
            var w = Jeu.Vue;
            if (Reglages.B("muted") || w == null || w.Me == null || w.Editing) return;
            foreach (var k in _seen.Where(e => Time.time - e.Value > 1.5f).Select(e => e.Key).ToList()) _seen.Remove(k);
            foreach (var p in w.People.Values)
            {
                if (!p.Walking || p.Heading == Vector2.zero || p.Avatar.Rolling || p.State == "sit" || p.State == "drive" || p.State == "bus" || p.Settling || !p.IsMe && Vector2.Distance(p.Pos, w.Me.Pos) >= Reach) continue;
                for (int i = 0; i < w.Walls.Count; i++)
                    if (Touching(p, w.Walls[i]) && Fresh(p.Pid + "=" + i)) Bump(Boom, "Boom", p.Pid, Rep.Tile(p.Pos) + Vector3.up * 0.5f, ref _nextBoom);
            }
        }

        /// Un fauteuil roulant conduit passe tout près de quelqu'un : la personne sursaute, sans un mot ni un bruit.
        public void Brushed(Personne who) { if (Fresh(who.Pid + "/conduite")) who.Avatar.Startle(1.8f); }

        /// Collision de voiture, et rien d'autre. À appeler par la conduite.
        public void Crash(string driver, Vector3 at) => Bump(Car, "CollisionVoiture", driver, at, ref _nextCrash);

        /// Un bruit à l'endroit du choc, au plus toutes les 5 secondes par catégorie.
        void Bump(AudioSource s, string id, string pid, Vector3 at, ref float next)
        {
            if (Reglages.B("muted") || Time.time < next) return;
            next = Time.time + Pause;
            s.transform.position = at;
            s.minDistance = Jeu.Vue.Rig.Distance + 1;
            s.maxDistance = s.minDistance + Reach + 2;
            s.clip = _clips[id];
            if (!Appareil.Silencieux && s.clip != null) s.Play();
            Sounds.Add(new Bruit { At = Time.time, Id = id, Pid = pid });
            if (Sounds.Count > 100) Sounds.RemoveAt(0);
        }

        /// Le corps touche-t-il ce meuble en avançant vers lui ?
        static bool Touching(Personne p, Rect r)
        {
            var to = new Vector2(Mathf.Clamp(p.Pos.x, r.xMin, r.xMax), Mathf.Clamp(p.Pos.y, r.yMin, r.yMax)) - p.Pos;
            return to.magnitude < Brush && to.magnitude > 0.001f && Vector2.Dot(p.Heading, to.normalized) > 0.1f;
        }

        /// Vrai la première fois : rester contre un meuble ne fait pas de bruit en boucle.
        bool Fresh(string key)
        {
            bool known = _seen.ContainsKey(key);
            _seen[key] = Time.time;
            return !known;
        }
    }
}
