using UnityEngine;

namespace Yam
{
    /// Jingle officiel d'ouverture (Resources/Sons/Ouverture.wav), joué une fois pendant l'introduction.
    /// Il part au début de la transformation : la montée suit le verre liquide, l'accent (Accent) tombe quand le logo YAM World est formé.
    public class Jingle : MonoBehaviour
    {
        public const float Accent = 1.3f;
        const float Rise = 0.08f, Cut = 0.15f;

        public AudioSource Source { get; private set; }
        public bool Started { get; private set; }
        public float Volume { get; private set; }
        AudioListener _ear;
        float _gain, _fall; // volume actuel de 0 à 1 ; durée de la descente, 0 tant qu'il joue

        void Awake()
        {
            Source = gameObject.AddComponent<AudioSource>();
            Source.playOnAwake = Source.loop = false;
            Source.spatialBlend = 0;
            Source.priority = 0;
            Source.volume = 0;
            Source.clip = Resources.Load<AudioClip>("Sons/Ouverture");
        }

        /// À appeler au début de la transformation. Ne fait rien si le son est coupé.
        public void Play()
        {
            if (Started) return;
            Started = true;
            Volume = Reglages.B("muted") || Appareil.Silencieux ? 0 : Mathf.Clamp01((float)Reglages.F("jingle"));
            if (Volume <= 0 || Source.clip == null) return;
            // La caméra du monde porte l'écoute ; si elle tarde, on écoute d'ici.
            if (FindAnyObjectByType<AudioListener>() == null) _ear = gameObject.AddComponent<AudioListener>();
            Source.Play();
        }

        /// Baisse le son jusqu'au silence, puis l'arrête. Une demande plus courte l'emporte.
        public void Stop(float over = Cut)
        {
            Started = true; // passée avant la transformation : il ne partira pas
            _fall = _fall > 0 ? Mathf.Min(_fall, over) : over;
        }

        void Update()
        {
            if (!Source.isPlaying) return;
            if (Reglages.B("muted")) _fall = Cut;
            _gain = Mathf.Clamp01(_gain + Time.unscaledDeltaTime * (_fall > 0 ? -1 / _fall : 1 / Rise));
            Source.volume = Volume * _gain * _gain * (3 - 2 * _gain);
            if (_fall > 0 && _gain <= 0) Source.Stop();
            if (_ear != null && FindObjectsByType<AudioListener>().Length > 1) Destroy(_ear);
        }
    }
}
