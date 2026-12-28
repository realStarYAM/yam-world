using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.Networking;

namespace Yam
{
    /// Reçoit un fichier d'Internet sans attendre la fin : les octets arrivés sont lisibles tout de suite.
    public class Arrivee : DownloadHandlerScript
    {
        public readonly byte[] Data;
        public int Got { get; private set; }
        public Arrivee(long size) : base(new byte[16384]) => Data = new byte[size];

        protected override bool ReceiveData(byte[] data, int n)
        {
            if (Got + n > Data.Length) return false; // plus gros que prévu : ce n'est pas notre fichier
            Buffer.BlockCopy(data, 0, Data, Got, n);
            Got += n;
            return true;
        }
    }

    /// Lit un MP3 à débit fixe pendant son arrivée. Unity n'ouvre que des fichiers entiers : on lui donne donc des tranches
    /// de 6 secondes, coupées entre deux trames. Chaque tranche commence un peu avant la fin de la précédente ;
    /// on retrouve l'endroit exact où les sons se superposent, et le raccord ne s'entend pas.
    public class FluxMp3 : IDisposable
    {
        public const int Hz = 48000, Frame = 384, Step = 1152; // octets et échantillons par trame à 128 kb/s
        const int Slice = 250, Warm = 10, Mute = 3, Match = 512;
        public const float SliceTime = Slice * Step / (float)Hz;

        readonly byte[] _data;
        readonly string _folder;
        int _head = -1, _slice, _shift = -1, _at, _turn, _frames;
        long _queued;
        readonly Queue<float[]> _ready = new Queue<float[]>();
        float[] _tail;
        UnityWebRequest _open;
        string _file;

        /// Toutes les tranches sont décodées.
        public bool Whole { get; private set; }
        public string Error { get; private set; } = "";
        /// Écart mesuré au dernier raccord, de 0 (parfait) à 1.
        public float Seam { get; private set; }

        public FluxMp3(byte[] data, string folder, int slice)
        {
            (_data, _folder, _slice) = (data, folder, slice);
        }

        /// Secondes décodées et pas encore jouées.
        public float Ahead { get { lock (_ready) return _queued / 2f / Hz; } }

        /// Appelé par le son, hors du fil principal.
        public void Read(float[] to)
        {
            lock (_ready)
            {
                int n = 0;
                while (n < to.Length && _ready.Count > 0)
                {
                    var b = _ready.Peek();
                    int k = Math.Min(to.Length - n, b.Length - _at);
                    Array.Copy(b, _at, to, n, k);
                    (n, _at, _queued) = (n + k, _at + k, _queued - k);
                    if (_at == b.Length) { _ready.Dequeue(); _at = 0; }
                }
                Array.Clear(to, n, to.Length - n);
            }
        }

        /// Fait avancer le décodage. `got` : octets arrivés.
        public void Run(int got)
        {
            if (Error != "" || Whole) return;
            if (_open != null)
            {
                if (_open.isDone) Take();
                return;
            }
            if (Ahead > SliceTime * 2) return;
            if (_head < 0)
            {
                if (got < 10) return;
                // L'étiquette ID3 du début ne contient pas de son.
                _head = _data[0] == 'I' && _data[1] == 'D' && _data[2] == '3' ? 10 + (_data[6] << 21 | _data[7] << 14 | _data[8] << 7 | _data[9]) : 0;
            }
            int from = _head + Math.Max(0, _slice * Slice - Warm) * Frame, to = Math.Min(_head + (_slice + 1) * Slice * Frame, _data.Length);
            if (from >= _data.Length) { Whole = true; return; }
            if (got < to) return;
            if (_data[from] != 0xff || (_data[from + 1] & 0xe0) != 0xe0) { Error = "trame introuvable"; return; }
            try
            {
                Directory.CreateDirectory(_folder);
                _file = Path.Combine(_folder, $"tranche-{_turn++ % 2}.tmp");
                using var f = File.Create(_file);
                // Une trame MP3 puise dans les précédentes. Trois trames muettes tiennent ce rôle, sinon le décodeur refuse parfois la tranche.
                var mute = new byte[Frame];
                Array.Copy(_data, from, mute, 0, 4);
                for (int i = 0; _slice > 0 && i < Mute; i++) f.Write(mute, 0, Frame);
                f.Write(_data, from, to - from);
                _frames = (to - from) / Frame + (_slice > 0 ? Mute : 0);
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { Error = e.Message; return; }
            var url = new Uri(_file).AbsoluteUri;
            _open = new UnityWebRequest(url, UnityWebRequest.kHttpVerbGET) { downloadHandler = new DownloadHandlerAudioClip(url, AudioType.MPEG) };
            _open.SendWebRequest();
        }

        void Take()
        {
            var clip = _open.result == UnityWebRequest.Result.Success ? ((DownloadHandlerAudioClip)_open.downloadHandler).audioClip : null;
            if (clip == null) { Error = "tranche illisible : " + _open.error; Close(); return; }
            if (clip.loadState == AudioDataLoadState.Loading || clip.loadState == AudioDataLoadState.Unloaded) return;
            bool good = clip.channels == 2 && clip.frequency == Hz;
            var pcm = good ? new float[clip.samples * 2] : null;
            good = good && clip.GetData(pcm, 0);
            UnityEngine.Object.Destroy(clip);
            Close();
            if (!good) { Error = "son illisible"; return; }
            int start = _slice == 0 ? 0 : _tail == null ? (Warm + Mute) * Step * 2 : Join(pcm);
            _slice++;
            if (_head + _slice * Slice * Frame >= _data.Length) Whole = true;
            // Unity annonce un peu plus de son qu'il n'y en a : la fin est vide. La dernière trame est reprise par la tranche suivante.
            int end = Math.Min(pcm.Length, (_frames - (Whole ? 0 : 2)) * Step * 2);
            if (start >= end) return;
            var part = new float[end - start];
            Array.Copy(pcm, start, part, 0, part.Length);
            if (part.Length >= Match * 2)
            {
                _tail = new float[Match * 2];
                Array.Copy(part, part.Length - _tail.Length, _tail, 0, _tail.Length);
            }
            lock (_ready) { _ready.Enqueue(part); _queued += part.Length; }
        }

        /// Place, dans la nouvelle tranche, du son qui suit la fin de la précédente.
        int Join(float[] pcm)
        {
            float power = 1e-9f;
            foreach (var x in _tail) power += x * x;
            float best = float.MaxValue;
            int at = -1, last = Math.Min((Warm + Mute + 1) * Step * 2, pcm.Length) - _tail.Length;
            if (power > 1e-4f)
                for (int i = Step * 2 * 3; i <= last; i += 2)
                {
                    float sum = 0;
                    for (int k = 0; k < _tail.Length && sum < best; k++) { float d = pcm[i + k] - _tail[k]; sum += d * d; }
                    if (sum < best) (best, at) = (sum, i);
                }
            Seam = at < 0 ? 0 : best / power;
            // Silence : le décalage du décodeur ne change pas d'une tranche à l'autre.
            if (at < 0 || Seam > 0.2f) return _shift >= 0 ? _shift : (Warm + Mute - 2) * Step * 2;
            return _shift = at + _tail.Length;
        }

        void Close()
        {
            _open?.Dispose();
            _open = null;
            try { if (_file != null) File.Delete(_file); }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { }
            _file = null;
        }

        public void Dispose()
        {
            _open?.Abort();
            Close();
            lock (_ready) { _ready.Clear(); _queued = 0; }
        }
    }
}
