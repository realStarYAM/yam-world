using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.TextCore.LowLevel;
using UnityEngine.TextCore.Text;

namespace Yam
{
    /// Langue de l'interface. Le texte français du code sert de clé : en français, rien ne change.
    /// Les traductions viennent de Outils/langues (construire.py) et sont lues dans yam/langues.
    public static class Langue
    {
        /// Code, nom écrit dans la langue elle-même, monde correspondant.
        public static readonly (string id, string name, string world)[] All = {
            ("fr", "Français", "Monde français"), ("en", "English", "Monde anglais"), ("es", "Español", "Monde espagnol"),
            ("it", "Italiano", "Monde italien"), ("ar", "العربية", "Monde arabe"), ("ja", "日本語", "Monde japonais") };

        public static string Id { get; private set; } = "fr";
        /// Lecture de droite à gauche.
        public static bool Rtl => Id == "ar";
        public static string Name(string id) => All.FirstOrDefault(l => l.id == id).name ?? "";

        /// Texte à trous : « {0} cases sur {1} ». Un trou « {0!} » contient un nom, jamais traduit.
        class Phrase
        {
            public string[] Bits, Out;
            public int[] Holes;
            public bool[] Raw;
            public int[] OutHoles;
            public string Longest;
            public int Letters;
        }

        static Dictionary<string, string> _exact = new Dictionary<string, string>();
        static List<Phrase> _phrases = new List<Phrase>();
        static readonly Dictionary<string, string> _seen = new Dictionary<string, string>();
        /// Essais : textes affichés sans traduction.
        public static readonly HashSet<string> Missing = new HashSet<string>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Reset() { Id = "fr"; _exact = new Dictionary<string, string>(); _phrases = new List<Phrase>(); _seen.Clear(); Missing.Clear(); }

        /// La langue choisie, sinon celle de l'appareil, sinon l'anglais. Les essais restent en français sans demande contraire.
        public static string Wanted()
        {
            // Sur le Web, la page d'accueil et le jeu partagent le même choix.
            var asked = Options.Has("langue") ? Options.Get("langue") : !Options.Has("essai") && Navigateur.Language != "" ? Navigateur.Language : Reglages.S("langue");
            if (All.Any(l => l.id == asked)) return asked;
            if (Options.Has("essai")) return "fr";
            var device = Application.systemLanguage switch
            {
                SystemLanguage.French => "fr", SystemLanguage.Spanish => "es", SystemLanguage.Italian => "it", SystemLanguage.Arabic => "ar", SystemLanguage.Japanese => "ja", _ => "en",
            };
            return All.Any(l => l.id == device) ? device : "en";
        }

        /// Lit une langue et sa police. Sur le Web, elles sont téléchargées à ce moment-là.
        public static async Task Load(string id)
        {
            Id = "fr";
            _exact = new Dictionary<string, string>();
            _phrases = new List<Phrase>();
            _seen.Clear();
            if (id == "fr") return;
            var path = Path.Combine(Catalogue.Root, "langues", id + ".json");
            if (!await Fichiers.Need(path) || !File.Exists(path)) { Debug.LogWarning("YAM langue absente : " + id); return; }
            Read(id, Json.Parse(File.ReadAllText(path)) as Obj);
            if (id == "ar" || id == "ja") await Polices.Load(id);
        }

        public static void Read(string id, Obj words)
        {
            foreach (var w in words)
            {
                var to = (string)w.Value;
                if (w.Key.IndexOf('{') < 0) { _exact[w.Key] = to; continue; }
                var p = new Phrase();
                var raw = new List<bool>();
                (p.Bits, p.Holes) = Cut(w.Key, raw);
                p.Raw = raw.ToArray();
                (p.Out, p.OutHoles) = Cut(to, null);
                p.Longest = p.Bits.OrderByDescending(b => b.Length).First();
                p.Letters = p.Bits.Sum(b => b.Count(char.IsLetter));
                _phrases.Add(p);
            }
            _phrases = _phrases.OrderByDescending(p => p.Bits.Sum(b => b.Length)).ToList();
            Id = id;
        }

        static (string[], int[]) Cut(string s, List<bool> raw)
        {
            var bits = new List<string>();
            var holes = new List<int>();
            int at = 0;
            foreach (Match m in Regex.Matches(s, @"\{(\d+)(!?)\}"))
            {
                bits.Add(s.Substring(at, m.Index - at));
                holes.Add(int.Parse(m.Groups[1].Value));
                raw?.Add(m.Groups[2].Value != "");
                at = m.Index + m.Length;
            }
            bits.Add(s.Substring(at));
            return (bits.ToArray(), holes.ToArray());
        }

        const char Mark = '\u2063';

        /// Ce qu'une personne a écrit (pseudonyme, message, nom de lieu) : entouré d'un signe invisible, il traverse la traduction sans changer.
        public static string Brut(string s) => string.IsNullOrEmpty(s) || s[0] == Mark ? s : Mark + s.Replace(Mark.ToString(), "") + Mark;
        public static string Strip(string s) => s == null || s.IndexOf(Mark) < 0 ? s : s.Replace(Mark.ToString(), "");

        /// Message écrit : tel quel, sauf une phrase rapide du jeu, que chacun lit dans sa langue.
        public static string Dit(string s) => Catalogue.Quick.Contains(s) ? s : Brut(s);

        /// Traduit un texte de l'interface.
        public static string T(string s)
        {
            if (string.IsNullOrEmpty(s)) return s;
            if (s.IndexOf(Mark) < 0) return Id == "fr" ? s : Find(s);
            if (Id == "fr") return Strip(s);
            // Chaque passage écrit par une personne devient un signe unique le temps de la traduction.
            var bits = s.Split(Mark);
            if (bits.Length % 2 == 0) return Find(Strip(s));
            var b = new StringBuilder();
            for (int i = 0; i < bits.Length; i++) if (i % 2 == 0) b.Append(bits[i]); else b.Append((char)(0xE000 + i / 2));
            var to = new StringBuilder();
            foreach (var c in Find(b.ToString())) if (c >= 0xE000 && (c - 0xE000) * 2 + 1 < bits.Length) to.Append(bits[(c - 0xE000) * 2 + 1]); else to.Append(c);
            return to.ToString();
        }

        static string Find(string s)
        {
            if (_exact.TryGetValue(s, out var to)) return to;
            if (_seen.TryGetValue(s, out to)) return to;
            to = Work(s, out bool done);
            if (!done && Options.Has("essai") && s.Any(char.IsLetter)) Missing.Add(s);
            if (_seen.Count > 4000) _seen.Clear();
            return _seen[s] = to;
        }

        static string Work(string s, out bool done)
        {
            done = true;
            if (_exact.TryGetValue(s, out var to)) return to;
            if (!s.Any(char.IsLetter)) return s;
            // Espaces au bord : gardées telles quelles.
            var trim = s.Trim();
            if (trim.Length > 0 && trim.Length != s.Length) return s.Substring(0, s.Length - s.TrimStart().Length) + Work(trim, out done) + s.Substring(s.TrimEnd().Length);
            // Un modèle dont chaque partie est comprise. Sinon les morceaux séparés, et en dernier le modèle incomplet.
            string half = null;
            foreach (var p in _phrases)
            {
                if (!Fits(p, s, out var filled, out bool whole)) continue;
                if (whole) return filled;
                half ??= filled;
            }
            // « Dans 19 min. » : la phrase sans son point, puis le point.
            if (s.Length > 2 && s[s.Length - 1] == '.' && s[s.Length - 2] != '.')
            {
                var body = Work(s.Substring(0, s.Length - 1), out bool ok);
                if (ok) return body + (Id == "ja" ? "。" : body.EndsWith(".") ? "" : ".");
            }
            // Plusieurs phrases ou morceaux réunis : chacun est traduit de son côté.
            foreach (var (cut, glue) in Cuts)
            {
                var bits = cut.Split(s);
                if (bits.Length < 2) continue;
                bool any = false, all = true;
                for (int i = 0; i < bits.Length; i++) { bits[i] = Work(bits[i], out bool ok); any |= ok; all &= ok; }
                if (!any) continue;
                if (!all && half != null) break;
                done = all;
                return string.Join(Id == "ja" ? glue.ja : Id == "ar" ? glue.ar : glue.other, bits);
            }
            done = false;
            return half ?? s;
        }

        static readonly (Regex cut, (string other, string ar, string ja) glue)[] Cuts = {
            (new Regex("\n"), ("\n", "\n", "\n")), (new Regex("(?<=[.!?…]) +(?=[A-ZÀ-Ý«0-9])"), (" ", " ", "")), (new Regex(" · "), (" · ", " · ", "・")),
            (new Regex(" : "), (": ", ": ", "：")), (new Regex(", "), (", ", "، ", "、")) };

        static readonly Regex Two = new Regex("[.!?…] +[A-ZÀ-Ý«0-9]|\n");

        static bool Fits(Phrase p, string s, out string filled, out bool whole)
        {
            filled = null;
            whole = true;
            if (s.IndexOf(p.Longest, StringComparison.Ordinal) < 0 || !s.StartsWith(p.Bits[0], StringComparison.Ordinal) || !s.EndsWith(p.Bits[p.Bits.Length - 1], StringComparison.Ordinal)) return false;
            var args = new Dictionary<int, string>();
            int at = p.Bits[0].Length;
            bool digits = false;
            for (int i = 0; i < p.Holes.Length; i++)
            {
                var next = p.Bits[i + 1];
                int to = i == p.Holes.Length - 1 ? s.Length - next.Length : s.IndexOf(next, Math.Min(at + 1, s.Length), StringComparison.Ordinal);
                if (to <= at) return false;
                var part = s.Substring(at, to - at);
                if (!p.Raw[i] && Two.IsMatch(part)) return false;
                // « {0} h » ou « {0} s » : seulement après un nombre.
                digits |= p.Raw[i] || part.Any(char.IsDigit);
                bool ok = true;
                args[p.Holes[i]] = p.Raw[i] ? part : Work(part, out ok);
                whole &= ok;
                at = to + next.Length;
            }
            if (at != s.Length || p.Letters < 4 && !digits) return false;
            var b = new StringBuilder(p.Out[0]);
            for (int i = 0; i < p.OutHoles.Length; i++) b.Append(args[p.OutHoles[i]]).Append(p.Out[i + 1]);
            filled = b.ToString();
            return true;
        }

        /// Date, dans l'ordre habituel de la langue.
        public static string Day(this DateTime d, bool hour = false, string between = " ")
        {
            var c = System.Globalization.CultureInfo.InvariantCulture;
            return d.ToString(Id == "ja" ? "yyyy'/'MM'/'dd" : "dd'/'MM'/'yyyy", c) + (hour ? between + d.ToString("HH':'mm", c) : "");
        }
    }

    /// Polices ajoutées à celle du jeu : arabe et japonais. Lues seulement quand un texte en a besoin.
    public static class Polices
    {
        static readonly Dictionary<string, Task> Coming = new Dictionary<string, Task>();
        public static readonly HashSet<string> Ready = new HashSet<string>();
        public static event Action Arrived;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Reset()
        {
            Coming.Clear();
            Ready.Clear();
            Arrived = null;
            if (Resources.Load<FontAsset>("Interface/Police") is FontAsset f) f.fallbackFontAssetTable = new List<FontAsset>();
        }

        /// Fait redessiner chaque texte d'une interface.
        public static void Redraw(UnityEngine.UIElements.VisualElement root)
        {
            if (root == null) return;
            UnityEngine.UIElements.UQueryExtensions.Query<UnityEngine.UIElements.TextElement>(root).ForEach(e =>
            {
                if (e.text == null || !e.text.Any(c => c >= 0x0600)) return;
                // Un champ en cours de saisie garde son curseur.
                if (e.GetFirstAncestorOfType<UnityEngine.UIElements.TextField>() != null) { e.MarkDirtyRepaint(); return; }
                var t = e.text;
                ((UnityEngine.UIElements.INotifyValueChanged<string>)e).SetValueWithoutNotify("");
                ((UnityEngine.UIElements.INotifyValueChanged<string>)e).SetValueWithoutNotify(t);
            });
        }

        public static bool Arab(char c) => c >= 0x0600 && c <= 0x06ff || c >= 0x0750 && c <= 0x077f || c >= 0xfb50 && c <= 0xfdff || c >= 0xfe70 && c <= 0xfeff;
        static bool Asian(char c) => c >= 0x3000 && c <= 0x30ff || c >= 0x4e00 && c <= 0x9fff || c >= 0xff00 && c <= 0xffef;
        public static bool Arab(string s) { if (s != null) foreach (var c in s) if (Arab(c)) return true; return false; }

        /// Demande la police d'un texte écrit par une personne, dans n'importe quel monde.
        public static void Need(string s)
        {
            if (string.IsNullOrEmpty(s)) return;
            foreach (var c in s)
            {
                if (c < 0x0600) continue;
                if (Arab(c)) _ = Load("ar");
                else if (Asian(c)) _ = Load("ja");
            }
        }

        public static Task Load(string id)
        {
            if (Coming.TryGetValue(id, out var t) && !(t.IsCompleted && !Ready.Contains(id))) return t;
            return Coming[id] = Try(id);
        }

        /// Une police qui manque ne doit pas échouer sans un mot.
        static async Task Try(string id)
        {
            try { await Bring(id); }
            catch (Exception e) { Debug.LogException(e); }
        }

        /// Le moteur de texte d'Unity 6000.7 ne lit les polices de secours qu'une fois, à la création de la police principale.
        /// Sa fonction de mise à jour n'est pas publique ; link.xml la garde dans les versions compilées.
        static readonly System.Reflection.MethodInfo Relink = typeof(FontAsset).GetMethod("UpdateFallbacks", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic, null, Type.EmptyTypes, null);
        public static bool Linked => Relink != null;
        /// Faux si une police reçue ne peut pas être dessinée : le texte serait vide ou en losanges.
        public static bool Drawable => Linked && Ui.Font()?.fallbackFontAssetTable is List<FontAsset> l && l.Count == Ready.Count && l.All(f => f != null && f.sourceFontFile != null);

        static async Task Bring(string id)
        {
            var path = Path.Combine(Catalogue.Root, "polices", id == "ar" ? "NotoSansArabic.ttf" : "NotoSansJP.otf");
            if (!await Fichiers.Need(path) || !File.Exists(path)) return;
            // Le moteur de texte demande un objet Font, pas seulement un chemin.
            var f = FontAsset.CreateFontAsset(new Font(path), id == "ja" ? 48 : 56, 6, GlyphRenderMode.SDFAA, 1024, 1024);
            if (f == null) { Debug.LogWarning("YAM police illisible : " + id); return; }
            f.name = "Police " + id;
            f.isMultiAtlasTexturesEnabled = true;
            // Sa planche de lettres existe avant le premier texte : créée pendant un dessin, elle restait parfois vide.
            f.TryAddCharacters(id == "ja" ? "日本語のはいをんアイ設定" : "العربيةمنكوسحد", out _);
            f.boldStyleSpacing = 1;
            if (Ui.Font() is FontAsset main)
            {
                main.fallbackFontAssetTable ??= new List<FontAsset>();
                main.fallbackFontAssetTable.Add(f);
                if (Linked) Relink.Invoke(main, null);
                else Debug.LogWarning("YAM polices : mise à jour impossible");
            }
            Ready.Add(id);
            // Les textes déjà à l'écran sont redessinés avec elle.
            await Awaitable.NextFrameAsync();
            Arrived?.Invoke();
        }
    }
}
