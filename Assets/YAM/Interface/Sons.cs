using System;
using System.Collections.Generic;
using UnityEngine;

namespace Yam
{
    /// Petits sons synthétisés au démarrage : aucun fichier audio à fournir.
    public static class Sons
    {
        const int Rate = 22050;
        const float Tau = 2 * Mathf.PI;
        static readonly Dictionary<string, AudioClip> Bank = new Dictionary<string, AudioClip>();
        static readonly List<AudioSource> Players = new List<AudioSource>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Reset() { Bank.Clear(); Players.Clear(); }

        public static void Load(GameObject on)
        {
            void Add(string id, List<float> d)
            {
                var c = AudioClip.Create(id, d.Count, 1, Rate, false);
                c.SetData(d.ToArray(), 0);
                Bank[id] = c;
            }
            Add("tap", Tone(0.05f, 0.16f, 520));
            Add("coin", Tone(0.09f, 0.2f, 880, 1318));
            Add("pop", Tone(0.045f, 0.16f, 420, 640));
            Add("error", Tone(0.09f, 0.16f, 240, 190));
            Add("win", Tone(0.1f, 0.2f, 523, 659, 784, 1046));
            Add("place", Tone(0.04f, 0.24f, 300, 220));
            Add("boom", Thud(0.55f, 95, 0.55f, 900));
            Add("crunch", Thud(0.28f, 170, 0.4f, 2600));
            Add("boing", Spring());
            Add("clank", Tone(0.05f, 0.12f, 1240, 930, 1420));
            Add("door", Thud(0.5f, 0, 0.16f, 1500));
            Add("repair", Tone(0.07f, 0.18f, 392, 523, 659, 880));
            for (int i = 0; i < 5; i++)
            {
                var p = on.AddComponent<AudioSource>();
                p.volume = 0.4f; // -8 dB
                p.playOnAwake = false;
                Players.Add(p);
            }
        }

        public static void Play(string id)
        {
            if (Reglages.B("muted") || !Bank.TryGetValue(id, out var c)) return;
            foreach (var p in Players)
            {
                if (p.isPlaying) continue;
                p.clip = c;
                p.Play();
                return;
            }
        }

        static List<float> Tone(float length, float gain, params float[] notes)
        {
            var o = new List<float>();
            for (int n = 0; n < notes.Length; n++)
            {
                int count = (int)(Rate * length * (n == notes.Length - 1 ? 2.2f : 1));
                for (int i = 0; i < count; i++)
                {
                    float t = (float)i / Rate, env = Mathf.Min(1, i / 90f) * Mathf.Pow(1 - (float)i / count, 2);
                    o.Add(Mathf.Clamp((Mathf.Sin(Tau * notes[n] * t) + 0.3f * Mathf.Sin(Tau * notes[n] * 2 * t)) * env * gain, -1, 1));
                }
            }
            return o;
        }

        /// Coup sourd et bruit filtré : choc de bande dessinée ou souffle des portes, jamais strident.
        static List<float> Thud(float length, float hz, float gain, float cut)
        {
            var o = new List<float>();
            var rng = new System.Random(4);
            int count = (int)(Rate * length);
            float low = 0, phase = 0;
            for (int i = 0; i < count; i++)
            {
                float k = (float)i / count;
                low = Mathf.Lerp(low, (float)rng.NextDouble() * 2 - 1, Mathf.Min(Tau * cut * (1 - k * 0.7f) / Rate, 1));
                phase += Tau * hz * (1 - k * 0.55f) / Rate;
                o.Add(Mathf.Clamp((low * 0.9f + (hz > 0 ? Mathf.Sin(phase) : 0)) * Mathf.Min(1, i / 120f) * Mathf.Pow(1 - k, 2.2f) * gain, -1, 1));
            }
            return o;
        }

        /// Ressort qui vibre.
        static List<float> Spring()
        {
            var o = new List<float>();
            int count = (int)(Rate * 0.42f);
            float phase = 0;
            for (int i = 0; i < count; i++)
            {
                float k = (float)i / count;
                phase += Tau * (190 + 60 * Mathf.Sin(k * 46) * (1 - k) + 90 * k) / Rate;
                o.Add(Mathf.Sin(phase) * Mathf.Min(1, i / 90f) * Mathf.Pow(1 - k, 1.6f) * 0.22f);
            }
            return o;
        }
    }
}
