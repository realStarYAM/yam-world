using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Yam
{
    /// Réactions vocales des avatars : prévenir devant un obstacle, sursauter quand un fauteuil roulant les frôle.
    /// Calculées sur l'appareil à partir de ce qui est affiché. Personne n'est blessé : les trajets ne changent pas.
    public class Reactions : MonoBehaviour
    {
        public const float Pause = 5; // une seule voix à la fois, au plus toutes les 5 secondes
        public const float Touch = 0.68f, Ahead = 1f, WallAhead = 0.6f;
        const float Rest = 20, Reach = 14; // un habitant ne prévient pas d'un obstacle plus souvent, et seulement près de nous

        public static readonly Dictionary<string, string> Texts = new Dictionary<string, string>
        {
            ["Pied"] = "Attention à mon pied !", ["Cri"] = "Aaaaaaaah !", ["Oh"] = "Oh ! Attention à mon pied !",
        };
        static readonly string[] Warn = { "Pied", "Oh" }, Startled = { "Pied", "Cri", "Oh" };

        // Trois catégories, jamais mélangées, chacune avec sa source et sa pause :
        //  - fauteuil roulant : les voix des avatars, sans aucun bruitage ;
        //  - Boom : une personne à pied touche un meuble ou le décor, jamais quelqu'un ;
        //  - Voiture : choc entre une voiture et autre chose, déclenché par la conduite seule (Crash).
        public class Bruit { public float At; public string Id, Pid; }
        public readonly List<Bruit> Sounds = new List<Bruit>();
        public AudioSource Boom { get; private set; }
        public AudioSource Car { get; private set; }
        const float Brush = 0.36f; // distance à un meuble en dessous de laquelle le corps le touche
        float _nextBoom, _nextCrash;

        public class Trace { public float At; public string Pid, Kind, Clip, Text; }
        public readonly List<Trace> Log = new List<Trace>();
        public AudioSource Source { get; private set; }
        public event Action<string, string> Spoken; // personne, sous-titre

        readonly Dictionary<string, AudioClip> _clips = new Dictionary<string, AudioClip>();
        readonly Dictionary<string, float> _seen = new Dictionary<string, float>(), _rested = new Dictionary<string, float>();
        readonly Dictionary<string, string> _last = new Dictionary<string, string>();
        Personne _who;
        float _next, _tick;

        void Awake()
        {
            Source = gameObject.AddComponent<AudioSource>();
            Source.playOnAwake = Source.loop = false;
            Source.spatialBlend = 1;
            Source.dopplerLevel = 0;
            Source.rolloffMode = AudioRolloffMode.Linear;
            Source.priority = 64;
            Boom = Effect("Boom");
            Car = Effect("CollisionVoiture");
            foreach (var id in new[] { "Boom", "CollisionVoiture" }) _clips[id] = Even(Resources.Load<AudioClip>("Sons/" + id), 0.06f);
            foreach (var v in "FM") foreach (var t in Texts.Keys) _clips[v + "_" + t] = Even(Resources.Load<AudioClip>($"Sons/Voix{v}_{t}"), t == "Cri" ? 0.07f : 0.1f);
            Reglages.Changed += OnPref;
        }

        static AudioSource Effect(string name)
        {
            var s = new GameObject(name).AddComponent<AudioSource>();
            s.playOnAwake = s.loop = false;
            s.spatialBlend = 1;
            s.dopplerLevel = 0;
            s.rolloffMode = AudioRolloffMode.Linear;
            s.priority = 80;
            s.volume = 0.7f; // comme les voix par défaut
            return s;
        }

        void OnDestroy() => Reglages.Changed -= OnPref;

        void OnPref(string key)
        {
            if (key == "voices" && !Reglages.B("voices")) Source.Stop();
            else if (key == "voice_volume") Source.volume = Volume;
        }

        public AudioClip Clip(string id) => _clips[id];
        static float Volume => Mathf.Clamp01((float)Reglages.F("voice_volume"));

        /// Même niveau moyen pour toutes les voix, un peu plus bas pour les cris, sans jamais dépasser 70 % de l'amplitude.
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

        /// Niveau moyen des passages parlés (les silences ne comptent pas) et crête.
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

        /// Profil vocal : le choix de la personne pour son avatar, sinon celui prévu avec l'avatar porté.
        public static string Voice(Personne p) => p.IsMe && (Reglages.S("voice") == "F" || Reglages.S("voice") == "M") ? Reglages.S("voice") : Tenues.Voice(p.Look);

        /// Fait entendre un profil au moment où il est choisi.
        public void Sample(string voice)
        {
            if (!Reglages.B("voices")) return;
            _who = null;
            Source.spatialBlend = 0;
            Play(voice + "_Pied");
            _next = Time.time + Pause;
        }

        void Play(string id)
        {
            Source.Stop();
            Source.clip = _clips[id];
            Source.volume = Volume;
            if (!Appareil.Silencieux && Source.volume > 0 && Source.clip != null) Source.Play();
        }

        bool Say(Personne p, string kind)
        {
            if (Time.time < _next || !Reglages.B("voices")) return false;
            var voice = Voice(p);
            _last.TryGetValue(voice, out var last);
            var pool = (kind == "contact" ? Startled : Warn).Where(t => t != last).ToList();
            var pick = _last[voice] = pool[UnityEngine.Random.Range(0, pool.Count)];
            _next = Time.time + Pause;
            _who = p;
            Follow();
            Source.spatialBlend = 1;
            Play(voice + "_" + pick);
            p.Avatar.Talk(1.6f);
            if (kind == "contact") p.Avatar.Startle(1.8f);
            Log.Add(new Trace { At = Time.time, Pid = p.Pid, Kind = kind, Clip = voice + "_" + pick, Text = Texts[pick] });
            if (Log.Count > 100) Log.RemoveAt(0);
            Spoken?.Invoke(p.Pid, Texts[pick]);
            return true;
        }

        /// La voix suit la tête de la personne. Sa portée dépend du recul de la caméra : audible aussi en vue isométrique.
        void Follow()
        {
            if (_who == null) return;
            transform.position = _who.transform.position + Vector3.up * _who.Tall * 0.85f;
            Source.minDistance = Jeu.Vue.Rig.Distance + 1;
            Source.maxDistance = Source.minDistance + Reach + 2;
        }

        void LateUpdate()
        {
            Follow();
            if (Time.time < _tick || Intro.Active) return;
            _tick = Time.time + 0.08f;
            var w = Jeu.Vue;
            bool voices = Reglages.B("voices");
            if (!voices && Reglages.B("muted") || w == null || w.Me == null || w.Editing) return;
            foreach (var k in _seen.Where(e => Time.time - e.Value > 1.5f).Select(e => e.Key).ToList()) _seen.Remove(k);
            var all = w.People.Values.Where(p => p.State != "sit" && p.State != "drive" && p.State != "bus" && !p.Settling && (p.IsMe || Vector2.Distance(p.Pos, w.Me.Pos) < Reach)).ToList();
            foreach (var p in all)
            {
                if (!p.Walking || p.Heading == Vector2.zero) continue;
                foreach (var o in all)
                {
                    if (o == p) continue;
                    var to = o.Pos - p.Pos;
                    float d = to.magnitude, facing = d < 0.001f ? 1 : Vector2.Dot(p.Heading, to / d);
                    bool chairs = p.Avatar.Rolling || o.Avatar.Rolling;
                    if (chairs)
                    {
                        // Qui réagit : la personne à pied, sinon celle qui n'avançait pas.
                        var who = !p.Avatar.Rolling ? p : o;
                        if (d < Touch && facing > 0.1f && Fresh(who.Pid + "/" + (who == p ? o : p).Pid)) Say(who, "contact");
                    }
                    else if (d < Ahead && facing > 0.85f && Vector2.Distance(p.Pos, p.Goal) > 0.9f && Fresh(p.Pid + ">" + o.Pid)) Warning(p);
                }
                if (!p.Avatar.Rolling)
                    for (int i = 0; i < w.Walls.Count; i++)
                        if (Touching(p, w.Walls[i]) && Fresh(p.Pid + "=" + i)) Bump(Boom, "Boom", p.Pid, Rep.Tile(p.Pos) + Vector3.up * 0.5f, ref _nextBoom);
                if (Vector2.Distance(p.Pos, p.Goal) < 0.9f) continue;
                for (int i = 0; i < w.Walls.Count; i++)
                    if (!w.Walls[i].Contains(p.Pos) && w.Walls[i].Contains(p.Pos + p.Heading * WallAhead) && Fresh(p.Pid + "#" + i)) Warning(p);
            }
        }

        /// Un fauteuil roulant conduit passe tout près de quelqu'un : seulement une voix.
        public void Brushed(Personne who) { if (Fresh(who.Pid + "/conduite")) Say(who, "contact"); }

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

        void Warning(Personne p)
        {
            if (!p.IsMe && _rested.TryGetValue(p.Pid, out float t) && Time.time < t) return;
            if (Say(p, "obstacle")) _rested[p.Pid] = Time.time + Rest;
        }

        /// Vrai la première fois : rester côte à côte ne fait pas parler en boucle.
        bool Fresh(string key)
        {
            bool known = _seen.ContainsKey(key);
            _seen[key] = Time.time;
            return !known;
        }
    }
}
