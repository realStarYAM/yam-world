using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEngine;

namespace Yam
{
    /// Gestes et danses enregistrés, préparés par Outils/gestes.py à partir d'animations Mixamo.
    /// Même squelette de référence que les poses calculées.
    public static class Gestes
    {
        const int Fps = 30;

        class Clip
        {
            public bool Loop;
            public Quaternion[] Q;
            public Vector3[] Hip; // écart du bassin sur les côtés ; en y, hauteur du point le plus bas du corps
        }

        /// Ajoutés au menu, après les expressions d'origine.
        public static readonly (string id, string name)[] Added =
        {
            ("hello", "Coucou"), ("bigwave", "Grand salut"), ("point", "Montrer"),
            ("dance_swing", "Swing"), ("dance_hiphop", "Hip-hop"), ("dance_gangnam", "Gangnam"),
            ("dance_uprock", "Break debout"), ("dance_footwork", "Break au sol"), ("dance_freeze", "Break figure"), ("dance_breakend", "Break final"),
        };

        /// Danses au sol : en fauteuil roulant, la danse du fauteuil les remplace.
        static readonly HashSet<string> Low = new HashSet<string> { "footwork", "freeze", "breakend" };
        static Dictionary<string, Clip> _all;

        static Clip Get(string id)
        {
            if (_all == null)
            {
                // Sur Android, le fichier arrive un peu après le démarrage.
                var path = Path.Combine(Catalogue.Root, "gestes.bytes");
                if (!File.Exists(path)) return null;
                try { _all = Read(path); }
                catch (IOException) { return null; } // copie en cours
            }
            return _all.TryGetValue(id, out var c) ? c : null;
        }

        static Dictionary<string, Clip> Read(string path)
        {
            var all = new Dictionary<string, Clip>();
            using var r = new BinaryReader(File.OpenRead(path));
            if (Encoding.ASCII.GetString(r.ReadBytes(4)) != "YAMG") throw new InvalidDataException(path);
            for (int n = r.ReadInt32(); n > 0; n--)
            {
                var id = Encoding.ASCII.GetString(r.ReadBytes(r.ReadByte()));
                int frames = r.ReadUInt16();
                var c = new Clip { Loop = r.ReadByte() != 0, Q = new Quaternion[frames * Poses.Count], Hip = new Vector3[frames] };
                for (int f = 0; f < frames; f++)
                {
                    for (int i = 0; i < Poses.Count; i++)
                        c.Q[f * Poses.Count + i] = new Quaternion(r.ReadInt16() / 32767f, r.ReadInt16() / 32767f, r.ReadInt16() / 32767f, r.ReadInt16() / 32767f).normalized;
                    c.Hip[f] = new Vector3(r.ReadSingle(), r.ReadSingle(), r.ReadSingle()) * 0.46f; // jambe du squelette de référence
                }
                all[id] = c;
            }
            return all;
        }

        public static bool Has(string id) => id != "" && Get(id) != null;
        public static bool OnFloor(string dance) => Low.Contains(dance);
        /// Durée en secondes, ou zéro si ce n'est pas un geste enregistré.
        public static float Length(string id) => id != "" && Get(id) is Clip c ? c.Hip.Length / (float)Fps : 0;

        public static void Write(Pose p, string id, float time)
        {
            var c = Get(id);
            if (c == null) return;
            int n = c.Hip.Length;
            float at = Mathf.Max(0, time * Fps);
            at = c.Loop ? at % n : Mathf.Min(at, n - 1);
            int a = Mathf.Min((int)at, n - 1), b = c.Loop ? (a + 1) % n : Mathf.Min(a + 1, n - 1);
            for (int i = 0; i < Poses.Count; i++) p.Q[i] = Quaternion.Slerp(c.Q[a * Poses.Count + i], c.Q[b * Poses.Count + i], at - a);
            p.Hip = Vector3.Lerp(c.Hip[a], c.Hip[b], at - a);
            p.Free = 1;
        }
    }
}
