using System;
using UnityEngine;

namespace Yam
{
    /// Musique d'ambiance : Island Discovery le jour, Cozy Night Loop la nuit, avec un fondu croisé qui suit le ciel.
    /// Séparée des effets sonores (Sons.cs) et du jingle d'ouverture (Jingle.cs) : elle commence une fois l'introduction terminée.
    public class Musique : MonoBehaviour
    {
        public const float Cross = 5;
        const float Quick = 0.6f; // coupure ou retour demandé par la personne

        /// Un morceau en boucle. Les deux fichiers finissent en s'éteignant et commencent par un court silence :
        /// la reprise démarre donc sous la fin du morceau, à l'échantillon près, sur une seconde source.
        public class Piste
        {
            readonly AudioSource[] _s = new AudioSource[2];
            readonly SonWeb[] _w = new SonWeb[2];
            readonly float _over;
            int _now;
            bool _next;
            public float Gain; // place dans le fondu, de 0 à 1
            public int Loops { get; private set; }

            public Piste(GameObject on, string file, float over)
            {
                _over = over;
                if (Fond.Web)
                {
                    // Lues au fil de l'eau par le navigateur : rien à télécharger d'avance, presque pas de mémoire.
                    for (int i = 0; i < 2; i++) _w[i] = new SonWeb(Fichiers.Url("musique/" + file + ".m4a"));
                    return;
                }
                var clip = Resources.Load<AudioClip>("Sons/" + file);
                for (int i = 0; i < 2; i++)
                {
                    var s = _s[i] = on.AddComponent<AudioSource>();
                    s.clip = clip;
                    s.playOnAwake = s.loop = false;
                    s.spatialBlend = 0;
                    s.priority = 1;
                    s.volume = 0;
                }
            }

            public AudioSource Now => _s[_now];
            public bool Playing => _w[0] != null ? _w[0].Plays || _w[1].Plays : _s[0].isPlaying || _s[1].isPlaying;

            bool _on;

            void TickWeb(bool on, float volume)
            {
                if (on != _on)
                {
                    _on = on;
                    _w[1 - _now].Pause();
                    _next = false;
                    if (on) _w[_now].Play(); else _w[_now].Pause();
                }
                if (!on) return;
                float left = _w[_now].Length - _w[_now].Time;
                if (!_next && left < _over) { _w[1 - _now].Time = 0; _w[1 - _now].Play(); _next = true; }
                _w[_now].Volume = volume * (_next ? Mathf.Clamp01(left / 0.4f) : 1);
                _w[1 - _now].Volume = _next ? volume : 0;
                if (_next && _w[_now].Ended) { _now = 1 - _now; _next = false; Loops++; }
            }

            public void Tick(bool on, float volume)
            {
                if (_w[0] != null) { TickWeb(on, volume); return; }
                if (Now.clip == null) return;
                if (!on)
                {
                    if (Playing) foreach (var s in _s) s.Stop();
                    _next = false;
                    return;
                }
                // Premier départ, ou reprise après un changement de casque ou de haut-parleur.
                if (!Playing) { _next = false; Now.time = 0; Now.Play(); }
                var other = _s[1 - _now];
                float left = Now.clip.length - (float)Now.timeSamples / Now.clip.frequency;
                if (!_next && Now.isPlaying && left < _over + 1.5f)
                {
                    other.Stop();
                    other.time = 0;
                    other.PlayScheduled(AudioSettings.dspTime + Mathf.Max(0.05f, left - _over));
                    _next = true;
                }
                Now.volume = volume * (_next ? Mathf.Clamp01(left / 0.4f) : 1); // la toute fin s'efface sans claquer
                other.volume = _next ? volume : 0;
                if (_next && !Now.isPlaying) { _now = 1 - _now; _next = false; Loops++; }
            }

            /// Pour les essais : avance dans le morceau.
            public void Jump(float beforeEnd)
            {
                if (_next) return;
                if (_w[0] != null) _w[_now].Time = _w[_now].Length - beforeEnd;
                else Now.time = Now.clip.length - beforeEnd;
            }
        }

        public Piste Day { get; private set; }
        public Piste Night { get; private set; }
        /// 0 = musique de jour, 1 = musique de nuit.
        public float Blend { get; private set; }
        public float Level { get; private set; }
        bool _night, _begun, _silent;
        float _check;

        void Awake()
        {
            Day = new Piste(gameObject, "MusiqueJour", 1.2f);
            Night = new Piste(gameObject, "MusiqueNuit", 2);
        }

        void Update()
        {
            if (Intro.Active) return; // le jingle est seul pendant l'introduction
            if (Time.unscaledTime >= _check)
            {
                _check = Time.unscaledTime + 1;
                _silent = Appareil.Silencieux;
            }
            float phase = Lieu.DayPhase((DateTime.UtcNow - DateTime.UnixEpoch).TotalSeconds);
            // Entre soir et nuit. L'écart entre les deux seuils évite les allers-retours.
            bool was = _night;
            _night = phase > (_night ? 1.4f : 1.6f);
            if (!_begun) { _begun = true; Blend = _night ? 1 : 0; }
            else if (was != _night) Debug.Log("YAM musique : " + (_night ? "nuit" : "jour"));
            float dt = Mathf.Min(Time.unscaledDeltaTime, 0.5f);
            Blend = Mathf.MoveTowards(Blend, _night ? 1 : 0, dt / Cross);
            bool on = Reglages.B("music") && !_silent && !Radio.Holds; // le lecteur prend la place de l'ambiance
            float want = on ? Mathf.Clamp01((float)Reglages.F("music_volume")) : 0;
            Level = Mathf.MoveTowards(Level, want, dt / Quick);
            // Puissance constante : pas de creux au milieu du fondu.
            Day.Gain = Mathf.Cos(Blend * Mathf.PI / 2);
            Night.Gain = Mathf.Sin(Blend * Mathf.PI / 2);
            Day.Tick(Level > 0 && Blend < 1, Level * Day.Gain);
            Night.Tick(Level > 0 && Blend > 0, Level * Night.Gain);
        }
    }
}
