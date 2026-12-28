using System;
using Unity.IL2CPP.CompilerServices;
using System.Collections;
using System.IO;
using System.IO.Compression;
using Unity.Collections;
using UnityEngine;

namespace Yam
{
    /// Image lue hors du fil principal, ligne du haut en premier. Seul le fichier compressé reste en mémoire :
    /// les pixels ne vivent que le temps d'arriver sur la carte graphique.
    public class Image2D
    {
        const int Small = 128;
        const byte Solid_ = 153;
        /// Côté maximal des textures d'avatars, selon le niveau graphique.
        public static int Most = 4096;

        readonly object _lock = new object();
        readonly byte[] _file;
        NativeArray<byte> _px; // RGBA, hors de la mémoire du ramasse-miettes
        int _pw, _ph;
        int _w, _h; // taille d'origine
        BitArray _solid; // pixels opaques, à pleine finesse : le tailleur y lit la dentelle
        byte[] _mini; // aperçu des couleurs
        int _mw, _mh;
        bool _read, _odd; // JPEG et formats rares : lus par Unity au moment de l'affichage

        Image2D(byte[] file) { _file = file; }

        public static Image2D Open(string path) => new Image2D(File.ReadAllBytes(path));
        public static Image2D Read(byte[] b) => new Image2D(b);

#if !UNITY_EDITOR
        ~Image2D() { if (_px.IsCreated) _px.Dispose(); }
#endif

        /// Prépare les pixels. Peut être appelé de n'importe quel fil.
        public void Decode()
        {
            lock (_lock)
            {
                if (_px.IsCreated || _odd) return;
                try { _odd = !Png(_file); }
                catch (Exception e) when (e is InvalidDataException || e is IndexOutOfRangeException || e is ArgumentException || e is IOException) { _odd = true; }
                if (_odd) Drop();
                _read = true;
            }
        }

        /// Rend la mémoire des pixels ; ils seront relus au besoin.
        public void Drop() { lock (_lock) if (_px.IsCreated) _px.Dispose(); }

        void Look() { if (!_read) Decode(); }

        /// L'image a-t-elle des trous ? Inconnu, donc faux, pour les formats lus par Unity.
        public bool Alpha { get { Look(); return _solid != null; } }
        public bool Known { get { Look(); return _mini != null; } }

        static int At(float u, int n) => Mathf.Clamp((int)((u - Mathf.Floor(u)) * n), 0, n - 1);
        public bool Solid(float u, float v) => _solid == null || _solid[At(v, _h) * _w + At(u, _w)];

        public Color32 Get(float u, float v)
        {
            int i = (At(v, _mh) * _mw + At(u, _mw)) * 4;
            return new Color32(_mini[i], _mini[i + 1], _mini[i + 2], _mini[i + 3]);
        }

        static int Int(byte[] b, int i) => b[i] << 24 | b[i + 1] << 16 | b[i + 2] << 8 | b[i + 3];

        int _cut;
        int[] _sum;
        byte[] _line;

        void Begin(int w, int h)
        {
            (_w, _h) = (w, h);
            for (_cut = 1; Mathf.Max(w, h) / _cut > Most && w % (_cut * 2) == 0 && h % (_cut * 2) == 0;) _cut *= 2;
            (_pw, _ph) = (w / _cut, h / _cut);
            int all = 0;
            for (int k = 0; k < Levels; k++) all += Side(_pw, k) * Side(_ph, k) * 4;
            _px = new NativeArray<byte>(all, Allocator.Persistent, NativeArrayOptions.UninitializedMemory);
            _sum = _cut > 1 ? new int[_pw * 4] : null;
            _line = _cut > 1 ? new byte[_pw * 4] : null;
            if (_mini != null) return;
            (_mw, _mh) = (Mathf.Min(w, Small), Mathf.Min(h, Small));
            _mini = new byte[_mw * _mh * 4];
        }

        int Levels => Mathf.FloorToInt(Mathf.Log(Mathf.Max(_pw, _ph), 2) + 0.0001f) + 1;
        static int Side(int n, int level) => Mathf.Max(1, n >> level);

        /// Niveaux de détail, calculés ici plutôt que sur le fil principal.
        void Mips()
        {
            int from = 0, levels = Levels;
            for (int k = 1; k < levels; k++)
            {
                int w0 = Side(_pw, k - 1), h0 = Side(_ph, k - 1), w = Side(_pw, k), h = Side(_ph, k), to = from + w0 * h0 * 4;
                byte[] a = new byte[w0 * 4], b = new byte[w0 * 4], o = new byte[w * 4];
                int dx = w0 > 1 ? 4 : 0;
                for (int y = 0; y < h; y++)
                {
                    NativeArray<byte>.Copy(_px, from + y * 2 * w0 * 4, a, 0, a.Length);
                    NativeArray<byte>.Copy(_px, from + Mathf.Min(y * 2 + 1, h0 - 1) * w0 * 4, b, 0, b.Length);
                    for (int x = 0; x < w; x++)
                        for (int c = 0, i = x * 8, j = x * 4; c < 4; c++, i++, j++)
                            o[j] = (byte)(a[i] + a[i + dx] + b[i] + b[i + dx] + 2 >> 2);
                    NativeArray<byte>.Copy(o, 0, _px, to + y * w * 4, o.Length);
                }
                from = to;
            }
        }

        /// Une ligne de l'image d'origine, du haut vers le bas.
        void Row(int y, byte[] rgba, bool first)
        {
            if (first)
            {
                for (int m = (y * _mh + _h - 1) / _h; m < _mh && m * _h / _mh == y; m++)
                    for (int x = 0; x < _mw; x++) Buffer.BlockCopy(rgba, x * _w / _mw * 4, _mini, (m * _mw + x) * 4, 4);
                for (int x = 0; x < _w; x++)
                {
                    if (rgba[x * 4 + 3] == 255) continue;
                    _solid ??= new BitArray(_w * _h, true);
                    if (rgba[x * 4 + 3] < Solid_) _solid[y * _w + x] = false;
                }
            }
            if (_cut == 1) { NativeArray<byte>.Copy(rgba, 0, _px, y * _w * 4, _w * 4); return; }
            for (int x = 0; x < _w; x++) for (int c = 0; c < 4; c++) _sum[x / _cut * 4 + c] += rgba[x * 4 + c];
            if (y % _cut != _cut - 1) return;
            for (int i = 0; i < _sum.Length; i++) { _line[i] = (byte)(_sum[i] / (_cut * _cut)); _sum[i] = 0; }
            NativeArray<byte>.Copy(_line, 0, _px, y / _cut * _pw * 4, _line.Length);
        }

        /// Remet une ligne en clair. Boucle la plus longue de la lecture : sans contrôle d'indice, tous sont bornés par la taille des lignes.
        [Il2CppSetOption(Option.ArrayBoundsChecks, false), Il2CppSetOption(Option.NullChecks, false)]
        static void Unfilter(byte[] raw, byte[] up, byte[] now, int ch)
        {
            int row = Math.Min(raw.Length - 1, Math.Min(up.Length, now.Length)), x = 0;
            if (ch > row) return;
            switch (raw[0])
            {
                case 1:
                    for (; x < ch; x++) now[x] = raw[1 + x];
                    for (; x < row; x++) now[x] = (byte)(raw[1 + x] + now[x - ch]);
                    break;
                case 2:
                    for (; x < row; x++) now[x] = (byte)(raw[1 + x] + up[x]);
                    break;
                case 3:
                    for (; x < ch; x++) now[x] = (byte)(raw[1 + x] + up[x] / 2);
                    for (; x < row; x++) now[x] = (byte)(raw[1 + x] + (now[x - ch] + up[x]) / 2);
                    break;
                case 4:
                    for (; x < ch; x++) now[x] = (byte)(raw[1 + x] + up[x]);
                    for (; x < row; x++)
                    {
                        int a = now[x - ch], u = up[x], c = up[x - ch], pa = u - c, pb = a - c, pc = pa + pb;
                        if (pa < 0) pa = -pa;
                        if (pb < 0) pb = -pb;
                        if (pc < 0) pc = -pc;
                        now[x] = (byte)(raw[1 + x] + (pa <= pb && pa <= pc ? a : pb <= pc ? u : c));
                    }
                    break;
                default:
                    Buffer.BlockCopy(raw, 1, now, 0, row);
                    break;
            }
        }

        bool Png(byte[] b)
        {
            if (b.Length < 33 || Int(b, 0) != unchecked((int)0x89504E47)) return false;
            int w = Int(b, 16), h = Int(b, 20), depth = b[24], kind = b[25];
            if (depth != 8 || b[28] != 0 || w <= 0 || h <= 0 || (long)w * h > 8192 * 8192) return false; // entrelacé ou 16 bits : Unity s'en charge
            int ch = kind == 0 || kind == 3 ? 1 : kind == 2 ? 3 : kind == 4 ? 2 : kind == 6 ? 4 : 0;
            if (ch == 0) return false;
            byte[] pal = null, trans = null;
            var data = new MemoryStream(b.Length);
            for (int at = 8; at + 12 <= b.Length;)
            {
                int n = Int(b, at), type = Int(b, at + 4);
                if (n < 0 || at + 12 + (long)n > b.Length) break;
                if (type == 0x49444154) data.Write(b, at + 8, n);
                else if (type == 0x504C5445 || type == 0x74524E53)
                {
                    var part = new byte[n];
                    Buffer.BlockCopy(b, at + 8, part, 0, n);
                    if (type == 0x504C5445) pal = part; else trans = part;
                }
                at += 12 + n;
            }
            data.Position = 2; // en-tête zlib
            bool first = !_read;
            Begin(w, h);
            int row = w * ch;
            byte[] raw = new byte[row + 1], up = new byte[row], now = new byte[row], rgba = new byte[w * 4];
            using var z = new DeflateStream(data, CompressionMode.Decompress);
            for (int y = 0; y < h; y++)
            {
                for (int got = 0; got <= row;)
                {
                    int k = z.Read(raw, got, row + 1 - got);
                    if (k == 0) throw new InvalidDataException("Image tronquée");
                    got += k;
                }
                Unfilter(raw, up, now, ch);
                for (int x = 0; x < w; x++)
                {
                    int to = x * 4, i = x * ch;
                    if (kind == 3)
                    {
                        int k = now[i];
                        rgba[to] = pal[k * 3];
                        rgba[to + 1] = pal[k * 3 + 1];
                        rgba[to + 2] = pal[k * 3 + 2];
                        rgba[to + 3] = trans != null && k < trans.Length ? trans[k] : (byte)255;
                    }
                    else
                    {
                        rgba[to] = now[i];
                        rgba[to + 1] = ch >= 3 ? now[i + 1] : now[i];
                        rgba[to + 2] = ch >= 3 ? now[i + 2] : now[i];
                        rgba[to + 3] = ch == 4 ? now[i + 3] : ch == 2 ? now[i + 1] : (byte)255;
                    }
                }
                Row(y, rgba, first);
                (up, now) = (now, up);
            }
            Mips();
            return true;
        }

        /// Format lu par Unity, sur le fil principal.
        bool Odd()
        {
            var t = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            try
            {
                if (!t.LoadImage(_file)) return false;
                var c = t.GetPixels32();
                bool first = _mini == null;
                Begin(t.width, t.height);
                var rgba = new byte[_w * 4];
                for (int y = 0; y < _h; y++)
                {
                    for (int x = 0; x < _w; x++)
                    {
                        var q = c[(_h - 1 - y) * _w + x];
                        int i = x * 4;
                        (rgba[i], rgba[i + 1], rgba[i + 2], rgba[i + 3]) = (q.r, q.g, q.b, q.a);
                    }
                    Row(y, rgba, first);
                }
                Mips();
                return true;
            }
            finally { UnityEngine.Object.Destroy(t); }
        }

        /// Texture pour la carte graphique. La coordonnée v = 0 est la ligne du haut, comme dans les modèles.
        public Texture2D Upload(bool linear, bool clamp = false)
        {
            lock (_lock)
            {
                Decode();
                if (!_px.IsCreated && !Odd()) return null;
                var o = new Texture2D(_pw, _ph, TextureFormat.RGBA32, true, linear) { filterMode = FilterMode.Trilinear, anisoLevel = 8, wrapMode = clamp ? TextureWrapMode.Clamp : TextureWrapMode.Repeat };
                for (int k = 0, at = 0; k < o.mipmapCount; at += Side(_pw, k) * Side(_ph, k) * 4, k++) o.SetPixelData(_px, k, at);
                o.Apply(false, true);
                Drop();
                return o;
            }
        }
    }
}
