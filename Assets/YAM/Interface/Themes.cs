using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using UnityEngine;
using UnityEngine.UIElements;

namespace Yam
{
    /// Thème d'interface : toutes les couleurs, la forme des panneaux et leur décor.
    /// Seule source : Themes.uss est écrit à partir de cette liste (Projet.Themes), les panneaux dessinés la lisent directement.
    public class Theme
    {
        public string Id, Name, Motif = "";
        public bool Dark, Rgb;
        /// Réservé aux membres YVIP actifs. Metal : liseré doré immobile. Gold : liseré lumineux, d'or, d'ambre et de champagne.
        public bool Vip, Metal, Gold;
        public Color Ink, Soft, Accent, OnAccent, Chosen, Full, Tint, Tint2, Rim, Rim2, Shadow, Draw, Link;
        public float Alpha = 1, Radius = 1, RimK = 1, Glow = 1;

        static Color C(string hex) => Catalogue.Col(hex);

        static Theme T(string id, string name, bool dark, string ink, string soft, string accent, string onAccent, string chosen, string full, string tint, string tint2, string rim, string shadow, string link, string motif = "", string draw = "ffffff") => new Theme
        {
            Id = id, Name = name, Dark = dark, Ink = C(ink), Soft = C(soft), Accent = C(accent), OnAccent = C(onAccent), Chosen = C(chosen), Full = C(full), Tint = C(tint), Tint2 = C(tint2), Rim = C(rim), Rim2 = C(rim), Shadow = C(shadow), Link = C(link), Motif = motif, Draw = C(draw),
        };

        Theme Set(float alpha = 1, float radius = 1, float rim = 1, float glow = 1, bool rgb = false, string rim2 = null)
        {
            (Alpha, Radius, RimK, Glow, Rgb) = (alpha, radius, rim, glow, rgb);
            if (rim2 != null) Rim2 = C(rim2);
            return this;
        }

        /// YAM Classic garde ses deux versions de la v0.5.
        public static readonly Theme Clair = T("classic", "YAM Classic", false, "2b1633", "5e4568", "ff9a5c", "2b1633", "ffdbb8", "fff4e6", "fff6e8", "fff6e8", "ffffff", "2b1433", "7d4a9c");
        public static readonly Theme Sombre = T("classic", "YAM Classic", true, "fffaf0", "d9c6e0", "ff9a5c", "2b1633", "9a5638", "33203c", "21132b", "21132b", "ffffff", "2b1433", "cfa2ea");

        public static readonly Theme[] All =
        {
            Clair,
            T("verre", "Liquid Glass", false, "14202b", "3b4b59", "1f6fd6", "ffffff", "cfe6ff", "f2f7fc", "f6faff", "e4eef8", "ffffff", "24425e", "1a5fb8").Set(0.78f, 1.25f, 1.35f),
            T("verre_sombre", "Liquid Glass Dark", true, "f4f8fc", "b9c8d6", "7db8ff", "0b1826", "2b5a8c", "1b2530", "18222d", "101820", "cfe6ff", "000814", "9ccaff").Set(0.82f, 1.25f, 1.35f),
            T("rgb", "RGB Gaming", true, "f5f7ff", "aab2c8", "6f4cf5", "ffffff", "4a35a8", "12131a", "0f1016", "0a0b10", "ffffff", "000000", "b7a6ff").Set(1.3f, 0.5f, 1.8f, 1.2f, true),
            T("cyberpunk", "Cyberpunk", true, "f7f3ff", "9fe8f0", "fcee0a", "14061f", "8a1f6a", "1b0b2a", "1c0a2e", "091a30", "00e5ff", "7a0050", "5ff0ff", "lignes", "00e5ff").Set(1.25f, 0.25f, 1.7f, 1.4f, false, "ff2a9d"),
            T("sakura", "Sakura", false, "4a1a33", "7a4460", "f78fb3", "3a1026", "ffd0e0", "fff3f7", "fff2f7", "ffe0eb", "ffffff", "8a3a5e", "a03a6c", "petales", "f59ab8").Set(1.45f, 1.15f),
            T("kabylie", "Kabylie", false, "1c2a5e", "465082", "f2b90c", "1c2230", "ffe08a", "fff9ea", "fffaf0", "f4efdc", "2456b8", "1c2a5e", "2456b8", "kabyle", "2456b8").Set(1.4f, 0.7f, 1.2f, 1, false, "2f8f4e"),
            T("ocean", "Ocean", false, "06304a", "2a5a73", "0b7399", "ffffff", "aee6f2", "ecfaff", "e9f9ff", "c2eaf6", "ffffff", "0a4a68", "0a6688", "vagues", "3aa6cc").Set(1.5f, 1.1f),
            T("or", "Luxury Gold", true, "fbf1d8", "d8c698", "e0b44c", "241a05", "6b5118", "1e1910", "17130b", "2a2112", "f0cf7a", "000000", "f0cf7a", "eclats", "e8c25a").Set(1.3f, 0.6f, 1.6f),
            T("minuit", "Midnight", true, "eef2ff", "b3bfe0", "8fa8ff", "0b1030", "34458c", "131a35", "0d1430", "161e46", "8fa8ff", "00020c", "a9bcff", "etoiles", "c8d4ff").Set(1.2f),
            T("galaxie", "Galaxy", true, "f8efff", "d2b8ec", "ff8ad8", "2b0b33", "6a2f9c", "22103a", "1a0b34", "3c1558", "d9a0ff", "0a0018", "e6b8ff", "galaxie", "e8c8ff").Set(1.2f, 1.1f, 1.3f, 1.2f, false, "7ad8ff"),
            T("candy", "Candy", false, "5a1548", "7c3c66", "ff7ab6", "3d0a2c", "c2f3e2", "fff3fa", "fff2fa", "e6fbf4", "ffffff", "a0407c", "a8327e", "bonbons", "ff9ccb").Set(1.45f, 1.3f),
            T("retro", "Retro 90s", false, "1a1a40", "45456e", "ffd23f", "1a1a40", "7fe0d8", "dcdce6", "e0e0ea", "d2d2de", "ffffff", "1a1a40", "5a2f9c", "memphis", "e0457b").Set(1.9f, 0.1f, 1.3f, 1.3f),
            T("y2k", "Y2K", false, "1b2a55", "46547e", "ff7ac8", "2a0c2e", "cfd9ff", "eef2ff", "f0f4ff", "cedaf7", "ffffff", "34488a", "4a3fb0", "bulles", "7fa0f5").Set(1.4f, 1.4f, 1.5f),
            T("foret", "Forest", true, "f0f7e8", "bcd3ab", "a6d65c", "16260c", "3f6b2f", "1c2e1a", "17291a", "24402a", "a6d68c", "040d04", "b9e08a", "feuilles", "8cc46a").Set(1.2f, 1.05f),
            T("desert", "Desert", false, "4a2410", "70472e", "e8894a", "2a1206", "ffd59a", "fff3e0", "fdeed6", "f3d2a6", "fff6e6", "6b3314", "934012", "dunes", "d99a5a").Set(1.45f),
            T("glace", "Ice Crystal", false, "10345c", "3d5c82", "2a6cbd", "ffffff", "c6e4ff", "f3faff", "f4fbff", "d8eefc", "ffffff", "1f5080", "1f5fae", "cristaux", "84bfec").Set(1.4f, 0.8f, 1.5f),
            T("neon", "Neon", true, "ffffff", "cdbdea", "ff5cc0", "1c0018", "0a6f80", "110a1c", "0b0714", "150a22", "ff3fb4", "8a0a5c", "ff9ad8").Set(1.35f, 0.9f, 2, 1.7f, false, "2ff3ff"),
            T("minimal_clair", "Minimal Light", false, "1d1d1f", "55555c", "1d1d1f", "ffffff", "d9d9de", "ffffff", "ffffff", "ffffff", "c8c8ce", "202024", "3a3a42").Set(1.75f, 0.6f, 0.7f, 0.6f),
            T("minimal_sombre", "Minimal Dark", true, "f2f2f2", "b5b5ba", "f2f2f2", "161616", "4a4a50", "1c1c1e", "161618", "161618", "8a8a90", "000000", "d0d0d6").Set(1.35f, 0.6f, 0.6f, 0.6f),
        };

        /// Thèmes YVIP. Ils ne se choisissent pas dans les réglages de l'appareil : le serveur dit si le membre est actif.
        public static readonly Theme[] Vips =
        {
            T("or_verre", "Liquid Glass Or", false, "33220a", "5a4316", "d9a636", "261803", "f1cf7c", "fff8e6", "fff6dc", "f3dda0", "fff3c8", "6b4a10", "734a05", "reflets", "ffffff").Set(0.95f, 1.25f, 1.5f).Member(true, false),
            T("rgb_or", "RGB Or", true, "fff7e6", "dcc9a2", "f0b429", "241703", "6b4a12", "191309", "16110a", "0e0b06", "ffe1a0", "000000", "f5cf7a").Set(1.3f, 0.6f, 1.8f, 1.2f, true).Member(false, true),
        };

        public static IEnumerable<Theme> Every => All.Concat(Vips);

        Theme Member(bool metal, bool gold) { (Vip, Metal, Gold) = (true, metal, gold); return this; }

        /// Teinte choisie pour le thème RGB, null pour l'arc-en-ciel.
        public static Color? Hue;
        /// Intensité des bordures lumineuses, et leur mouvement.
        public static float Shine = 1;
        public static bool Live = true;

        public static Theme Get(string id) => All.FirstOrDefault(t => t.Id == id) ?? Clair;
        public static Theme GetVip(string id) => Vips.FirstOrDefault(t => t.Id == id);

        static readonly Color[] Metals = { C("9a6a1c"), C("f3cf6b"), C("fff6d6"), C("d9a63a"), C("8a5a12"), C("e9bf57") }, Golds = { C("f5c542"), C("ffa02e"), C("ffd98a"), C("f9e8c8") };

        /// Dégradé fermé, sans saut entre la dernière couleur et la première.
        static Color Ramp(Color[] c, float t)
        {
            t = Mathf.Repeat(t, 1) * c.Length;
            int i = (int)t % c.Length;
            return Color.Lerp(c[i], c[(i + 1) % c.Length], Mathf.SmoothStep(0, 1, t - (int)t));
        }

        /// Couleur du liseré : unie, en dégradé, métallique, dorée ou arc-en-ciel. Un tour complet prend 16 secondes, sans aucun saut de lumière.
        public Color Edge(Vector2 p, Vector2 size)
        {
            float turn = Mathf.Atan2(p.y, p.x) / (2 * Mathf.PI);
            if (Metal) return Ramp(Metals, turn * 2 + 0.55f);
            if (Gold) return Ramp(Golds, turn + Decor.Clock / 16);
            if (Rgb) return Hue is Color own ? Color.Lerp(own, Color.white, 0.25f * (p.x / size.x + 0.5f)) : Color.HSVToRGB(Mathf.Repeat(turn + Decor.Clock / 16, 1), 0.78f, 1);
            return Color.Lerp(Rim, Rim2, p.x / size.x + 0.5f);
        }

        // --- Contrastes ------------------------------------------------------------------------------

        static float Lum(Color c) { var l = c.linear; return 0.2126f * l.r + 0.7152f * l.g + 0.0722f * l.b; }
        public static float Contrast(Color a, Color b) { float x = Lum(a) + 0.05f, y = Lum(b) + 0.05f; return x > y ? x / y : y / x; }

        /// Couples texte et fond de ce thème, tous à lire sans effort.
        public IEnumerable<(string what, Color a, Color b)> Pairs()
        {
            foreach (var (n, back) in new[] { ("panneau", Tint), ("panneau bas", Tint2), ("fond uni", Full) })
            {
                yield return ("texte sur " + n, Ink, back);
                yield return ("texte doux sur " + n, Soft, back);
                yield return ("lien sur " + n, Link, back);
            }
            yield return ("texte choisi", Ink, Chosen);
            yield return ("bouton principal", OnAccent, Accent);
        }

        // --- Feuille de style ------------------------------------------------------------------------

        static string Css(Color c, float a = 1)
        {
            Color32 k = c;
            return a >= 1 ? $"rgb({k.r}, {k.g}, {k.b})" : $"rgba({k.r}, {k.g}, {k.b}, {a.ToString("0.###", CultureInfo.InvariantCulture)})";
        }

        public static string Sheet()
        {
            var s = new StringBuilder("/* Écrit par Projet.Themes à partir de Themes.cs : ne pas modifier ici. */\n");
            foreach (var t in Every.Skip(1))
            {
                float edge = t.Dark ? 0.1f : 0.5f;
                s.Append($".theme-{t.Id.Replace('_', '-')} {{\n");
                void V(string k, string v) => s.Append($"    --{k}: {v};\n");
                V("encre", Css(t.Ink));
                V("doux", Css(t.Soft));
                V("prune", Css(t.Link));
                V("choisi", Css(t.Chosen));
                V("plein", Css(t.Full));
                V("accent", Css(t.Accent));
                V("accent-vif", Css(Color.Lerp(t.Accent, Color.white, 0.18f)));
                V("accent-bas", Css(Color.Lerp(t.Accent, Color.black, 0.12f)));
                V("sur-accent", Css(t.OnAccent));
                V("bord", Css(t.Rim, Mathf.Min(edge * t.RimK, 0.8f)));
                V("bord-vif", Css(t.Rim, Mathf.Min(edge * 2.2f * t.RimK, 0.95f)));
                V("bulle", Css(t.Dark ? t.Full : t.Ink));
                V("sur-bulle", Css(t.Dark ? t.Ink : t.Full));
                V("rayon", Mathf.RoundToInt(Mathf.Clamp(14 * t.Radius, 1, 20)) + "px");
                V("rayon-grand", Mathf.RoundToInt(Mathf.Clamp(20 * t.Radius, 2, 28)) + "px");
                s.Append("}\n");
            }
            return s.ToString();
        }
    }

    /// Décor discret derrière le contenu d'un panneau. Dérive lente, jamais de clignotement ; immobile en mode calme.
    public class Decor : VisualElement
    {
        /// Temps du décor, arrêté par le mode sans animations.
        public static float Clock;
        static float _seen;
        readonly int _seed;
        static int _next;

        public Decor()
        {
            _seed = ++_next * 37;
            pickingMode = PickingMode.Ignore;
            this.Stretch();
            generateVisualContent += Draw;
        }

        /// Vrai quand les panneaux animés doivent se redessiner : vingt fois par seconde au plus.
        public static bool Tick(float dt)
        {
            if (Reglages.Calm || !(Ui.T.Rgb ? Theme.Live : Ui.T.Motif != "" && Ui.T.Motif != "reflets")) return false;
            Clock += Mathf.Min(dt, 0.1f);
            if (Clock - _seen < (Appareil.Mobile ? 0.066f : 0.05f)) return false;
            _seen = Clock;
            return true;
        }

        float R(int i, int k) => Mathf.Repeat(Mathf.Sin((_seed + i * 12.9898f + k * 78.233f) * 0.7f) * 43758.547f, 1);

        void Draw(MeshGenerationContext c)
        {
            var t = Ui.T;
            float w = contentRect.width, h = contentRect.height;
            if (t.Motif == "" || float.IsNaN(w) || w < 30 || h < 24) return;
            var p = c.painter2D;
            p.lineCap = LineCap.Round;
            float strong = t.Dark ? 0.3f : 0.34f, edge = Mathf.Min(14, h * 0.2f);
            // Près des bords, le décor s'efface : rien ne dépasse des arrondis.
            float Fade(Vector2 at) => Mathf.Clamp01(Mathf.Min(Mathf.Min(at.x, w - at.x), Mathf.Min(at.y, h - at.y)) / edge - 0.35f);
            Color Tone(Color k, float a) => new Color(k.r, k.g, k.b, a);
            void Dot(Vector2 at, float r, Color k) { p.fillColor = k; p.BeginPath(); p.Arc(at, r, 0, 360); p.Fill(); }
            void Poly(Color k, params Vector2[] q) { p.fillColor = k; p.BeginPath(); p.MoveTo(q[0]); for (int i = 1; i < q.Length; i++) p.LineTo(q[i]); p.ClosePath(); p.Fill(); }
            void Line(Color k, float wide, params Vector2[] q) { p.strokeColor = k; p.lineWidth = wide; p.BeginPath(); p.MoveTo(q[0]); for (int i = 1; i < q.Length; i++) p.LineTo(q[i]); p.Stroke(); }
            Vector2 Turn(Vector2 v, float a) { float co = Mathf.Cos(a), si = Mathf.Sin(a); return new Vector2(v.x * co - v.y * si, v.x * si + v.y * co); }
            int n = Mathf.Clamp((int)(w * h / 11000), 3, 22);
            switch (t.Motif)
            {
                case "petales":
                case "feuilles":
                case "bulles":
                case "cristaux":
                case "bonbons":
                    for (int i = 0; i < n; i++)
                    {
                        float speed = 5 + 6 * R(i, 1), up = t.Motif == "bulles" ? -1 : 1, a = R(i, 2) * 6.28f + Clock * (R(i, 3) - 0.5f) * 0.5f, s = 4 + 5 * R(i, 4);
                        var at = new Vector2(R(i, 5) * w + Mathf.Sin(Clock * 0.35f + i) * 9, Mathf.Repeat(R(i, 6) * h + Clock * speed * up, h));
                        float k = Fade(at) * strong;
                        if (k <= 0.01f) continue;
                        if (t.Motif == "petales" || t.Motif == "feuilles")
                        {
                            p.fillColor = Tone(t.Draw, k);
                            p.BeginPath();
                            p.MoveTo(at + Turn(new Vector2(0, -s), a));
                            p.QuadraticCurveTo(at + Turn(new Vector2(s, -s * 0.2f), a), at + Turn(new Vector2(0, s), a));
                            p.QuadraticCurveTo(at + Turn(new Vector2(-s, -s * 0.2f), a), at + Turn(new Vector2(0, -s), a));
                            p.Fill();
                            if (t.Motif == "feuilles") Line(Tone(t.Tint, k), 1, at + Turn(new Vector2(0, -s * 0.7f), a), at + Turn(new Vector2(0, s), a));
                        }
                        else if (t.Motif == "bulles")
                        {
                            p.strokeColor = Tone(t.Draw, k * 1.3f);
                            p.lineWidth = 1.4f;
                            p.BeginPath();
                            p.Arc(at, s, 0, 360);
                            p.Stroke();
                            Dot(at + new Vector2(-s, -s) * 0.35f, s * 0.2f, Tone(Color.white, k * 1.6f));
                        }
                        else if (t.Motif == "cristaux")
                            for (int q = 0; q < 3; q++) Line(Tone(t.Draw, k * 1.2f), 1.3f, at + Turn(new Vector2(0, s), a + q * 1.047f), at - Turn(new Vector2(0, s), a + q * 1.047f));
                        else Dot(at, s * 0.8f, Tone(i % 3 == 0 ? new Color(0.45f, 0.85f, 0.75f) : i % 3 == 1 ? t.Draw : new Color(1, 0.85f, 0.45f), k));
                    }
                    break;
                case "etoiles":
                case "galaxie":
                case "eclats":
                    if (t.Motif == "galaxie")
                        for (int i = 0; i < 3; i++) for (int q = 3; q > 0; q--) { float r = Mathf.Min(w, h) * 0.13f * q; var at = new Vector2(Mathf.Lerp(r, w - r, R(i, 1)), Mathf.Lerp(r, h - r, R(i, 2))); if (w > 2 * r && h > 2 * r) Dot(at, r, Tone(i == 1 ? t.Rim2 : t.Rim, 0.03f)); }
                    for (int i = 0; i < n * 2; i++)
                    {
                        var at = new Vector2(Mathf.Repeat(R(i, 5) * w + Clock * (0.6f + R(i, 1)), w), R(i, 6) * h);
                        // Respiration très lente : un tour en plus de douze secondes.
                        float k = Fade(at) * strong * (0.75f + 0.25f * Mathf.Sin(Clock * 0.5f + i)), s = 0.7f + 1.3f * R(i, 4);
                        if (t.Motif == "eclats" && i % 3 == 0) { s *= 2.6f; Poly(Tone(t.Draw, k), at + new Vector2(0, -s), at + new Vector2(s * 0.25f, -s * 0.25f), at + new Vector2(s, 0), at + new Vector2(s * 0.25f, s * 0.25f), at + new Vector2(0, s), at + new Vector2(-s * 0.25f, s * 0.25f), at + new Vector2(-s, 0), at + new Vector2(-s * 0.25f, -s * 0.25f)); }
                        else Dot(at, s, Tone(t.Draw, k * 1.4f));
                    }
                    break;
                case "reflets":
                    // Deux reflets doux en biais, immobiles : ce thème ne demande aucun dessin répété.
                    if (h < 30) break;
                    for (int i = 0; i < 2; i++)
                        for (int q = 4; q > 0; q--)
                        {
                            float mid = w * (0.24f + 0.47f * i), half = Mathf.Min(w * 0.045f, 34) * q * 0.5f, lean = Mathf.Min(h * 0.35f, 60), r = Mathf.Min(40, h * 0.5f);
                            float X(float x) => Mathf.Clamp(x, r, w - r);
                            if (w > 2 * r + 20) Poly(Tone(t.Draw, 0.055f), new Vector2(X(mid - half + lean), 3), new Vector2(X(mid + half + lean), 3), new Vector2(X(mid + half - lean), h - 3), new Vector2(X(mid - half - lean), h - 3));
                        }
                    break;
                case "vagues":
                case "dunes":
                    for (int i = 0; i < 3; i++)
                    {
                        float y0 = h - 8 - i * Mathf.Min(13, h * 0.14f);
                        var q = new Vector2[Mathf.Clamp((int)(w / 14), 6, 60)];
                        for (int x = 0; x < q.Length; x++)
                        {
                            float u = 12 + (w - 24) * x / (q.Length - 1f);
                            q[x] = new Vector2(u, y0 + (t.Motif == "vagues" ? Mathf.Sin(u * 0.045f + Clock * 0.6f + i * 1.7f) * 3.4f : Mathf.Sin(u * 0.014f + i * 2.1f) * 5 + Mathf.Sin(u * 0.05f + Clock * 0.15f + i) * 0.8f));
                        }
                        Line(Tone(t.Draw, strong * (0.95f - i * 0.25f)), 2, q);
                    }
                    break;
                case "lignes":
                    for (float y = 10; y < h - 8; y += 9) Line(Tone(t.Draw, 0.035f), 1, new Vector2(8, y), new Vector2(w - 8, y));
                    float scan = Mathf.Repeat(Clock * 12, h);
                    Line(Tone(t.Draw, 0.12f * Fade(new Vector2(w * 0.5f, scan))), 2, new Vector2(8, scan), new Vector2(w - 8, scan));
                    foreach (var (x, y, dx, dy) in new[] { (5f, 5f, 1, 1), (w - 5, h - 5, -1, -1) }) Line(Tone(t.Accent, 0.8f), 2, new Vector2(x, y + 16 * dy), new Vector2(x, y), new Vector2(x + 26 * dx, y));
                    break;
                case "kabyle":
                    // Frise de losanges et de chevrons, comme sur les poteries et les bijoux kabyles.
                    if (h < 40) break;
                    int count = Mathf.Max(3, (int)((w - 36) / 16));
                    float step = (w - 36) / count;
                    var hues = new[] { t.Draw, new Color(0.95f, 0.72f, 0.05f), new Color(0.18f, 0.56f, 0.3f), new Color(0.78f, 0.2f, 0.17f) };
                    for (int i = 0; i < count; i++)
                    {
                        float x = 18 + step * (i + 0.5f), y = h - 7;
                        var k = Tone(hues[i % 4], 0.75f);
                        Poly(k, new Vector2(x, y - 4), new Vector2(x + step * 0.36f, y), new Vector2(x, y + 4), new Vector2(x - step * 0.36f, y));
                        if (h > 80) Line(k, 1.5f, new Vector2(x - step * 0.36f, 9), new Vector2(x, 4.5f), new Vector2(x + step * 0.36f, 9));
                    }
                    break;
                case "memphis":
                    for (int i = 0; i < n; i++)
                    {
                        var at = new Vector2(R(i, 5) * w, R(i, 6) * h);
                        float k = Fade(at) * strong, a = R(i, 2) * 6.28f + Clock * 0.08f * (i % 2 * 2 - 1);
                        var col = Tone(i % 3 == 0 ? t.Draw : i % 3 == 1 ? new Color(0.05f, 0.6f, 0.62f) : new Color(0.95f, 0.65f, 0.05f), k);
                        if (i % 3 == 0) Line(col, 2.4f, at + Turn(new Vector2(-10, 0), a), at + Turn(new Vector2(-5, -5), a), at + Turn(new Vector2(0, 0), a), at + Turn(new Vector2(5, -5), a), at + Turn(new Vector2(10, 0), a));
                        else if (i % 3 == 1) Poly(col, at + Turn(new Vector2(0, -6), a), at + Turn(new Vector2(6, 5), a), at + Turn(new Vector2(-6, 5), a));
                        else { p.strokeColor = col; p.lineWidth = 2.4f; p.BeginPath(); p.Arc(at, 5, 0, 360); p.Stroke(); }
                    }
                    break;
            }
        }
    }
}
