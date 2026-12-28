using System;
using System.IO;
using System.IO.Compression;
using UnityEngine;

namespace Yam
{
    /// Image décodée hors du fil principal, ligne du haut en premier, avec ses niveaux de détail.
    public class Image2D
    {
        public int W, H;
        public byte[] Px; // RGBA
        public bool Alpha;
        byte[] _later; // JPEG et formats rares : décodés par Unity au moment de l'affichage

        public static Image2D Open(string path) => Read(File.ReadAllBytes(path));

        public static Image2D Read(byte[] b)
        {
            try { return Png(b) ?? new Image2D { _later = b }; }
            catch (Exception e) when (e is InvalidDataException || e is IndexOutOfRangeException || e is ArgumentException || e is IOException) { return new Image2D { _later = b }; }
        }

        static int Int(byte[] b, int i) => b[i] << 24 | b[i + 1] << 16 | b[i + 2] << 8 | b[i + 3];

        static Image2D Png(byte[] b)
        {
            if (b.Length < 33 || Int(b, 0) != unchecked((int)0x89504E47)) return null;
            int w = Int(b, 16), h = Int(b, 20), depth = b[24], kind = b[25];
            if (depth != 8 || b[28] != 0 || w <= 0 || h <= 0 || (long)w * h > 8192 * 8192) return null; // entrelacé ou 16 bits : Unity s'en charge
            int ch = kind == 0 || kind == 3 ? 1 : kind == 2 ? 3 : kind == 4 ? 2 : kind == 6 ? 4 : 0;
            if (ch == 0) return null;
            byte[] pal = null, trans = null;
            var data = new MemoryStream();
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
            var raw = new byte[(w * ch + 1) * h];
            data.Position = 2; // en-tête zlib
            using (var z = new DeflateStream(data, CompressionMode.Decompress))
                for (int got = 0; got < raw.Length;)
                {
                    int k = z.Read(raw, got, raw.Length - got);
                    if (k == 0) throw new InvalidDataException("Image tronquée");
                    got += k;
                }
            var img = new Image2D { W = w, H = h, Px = new byte[w * h * 4] };
            int row = w * ch;
            var up = new byte[row];
            var now = new byte[row];
            for (int y = 0; y < h; y++)
            {
                int from = y * (row + 1), filter = raw[from++];
                for (int x = 0; x < row; x++)
                {
                    int a = x >= ch ? now[x - ch] : 0, u = up[x], c = x >= ch ? up[x - ch] : 0, add = 0;
                    if (filter == 1) add = a;
                    else if (filter == 2) add = u;
                    else if (filter == 3) add = (a + u) / 2;
                    else if (filter == 4)
                    {
                        int p = a + u - c, pa = Math.Abs(p - a), pb = Math.Abs(p - u), pc = Math.Abs(p - c);
                        add = pa <= pb && pa <= pc ? a : pb <= pc ? u : c;
                    }
                    now[x] = (byte)(raw[from + x] + add);
                }
                for (int x = 0; x < w; x++)
                {
                    int to = (y * w + x) * 4, i = x * ch;
                    if (kind == 3)
                    {
                        int k = now[i];
                        img.Px[to] = pal[k * 3];
                        img.Px[to + 1] = pal[k * 3 + 1];
                        img.Px[to + 2] = pal[k * 3 + 2];
                        img.Px[to + 3] = trans != null && k < trans.Length ? trans[k] : (byte)255;
                    }
                    else
                    {
                        img.Px[to] = now[i];
                        img.Px[to + 1] = ch >= 3 ? now[i + 1] : now[i];
                        img.Px[to + 2] = ch >= 3 ? now[i + 2] : now[i];
                        img.Px[to + 3] = ch == 4 ? now[i + 3] : ch == 2 ? now[i + 1] : (byte)255;
                    }
                    img.Alpha |= img.Px[to + 3] < 255;
                }
                (up, now) = (now, up);
            }
            return img;
        }

        public Color32 Get(float u, float v)
        {
            int x = Mathf.Clamp((int)((u - Mathf.Floor(u)) * W), 0, W - 1), y = Mathf.Clamp((int)((v - Mathf.Floor(v)) * H), 0, H - 1), i = (y * W + x) * 4;
            return new Color32(Px[i], Px[i + 1], Px[i + 2], Px[i + 3]);
        }

        /// Texture pour la carte graphique. La coordonnée v = 0 est la ligne du haut, comme dans les modèles.
        public Texture2D Upload(bool linear, bool clamp = false)
        {
            if (Px == null)
            {
                var t = new Texture2D(2, 2, TextureFormat.RGBA32, false, linear);
                if (_later == null || !t.LoadImage(_later)) { UnityEngine.Object.Destroy(t); return null; }
                var c = t.GetPixels32();
                W = t.width;
                H = t.height;
                var px = new byte[W * H * 4];
                for (int y = 0; y < H; y++)
                    for (int x = 0; x < W; x++)
                    {
                        var q = c[(H - 1 - y) * W + x];
                        int i = (y * W + x) * 4;
                        px[i] = q.r; px[i + 1] = q.g; px[i + 2] = q.b; px[i + 3] = q.a;
                        Alpha |= q.a < 255;
                    }
                Px = px;
                _later = null;
                UnityEngine.Object.Destroy(t);
            }
            var o = new Texture2D(W, H, TextureFormat.RGBA32, true, linear) { filterMode = FilterMode.Trilinear, anisoLevel = 8, wrapMode = clamp ? TextureWrapMode.Clamp : TextureWrapMode.Repeat };
            o.SetPixelData(Px, 0);
            o.Apply(true, true);
            return o;
        }
    }
}
