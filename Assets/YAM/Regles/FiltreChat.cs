using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace Yam
{
    /// Premier niveau de modération : masque les gros mots, refuse insultes graves et informations personnelles.
    public static class FiltreChat
    {
        public const int MaxLength = 120;
        // Les mots de chaque langue sont dans catalogue.json (« CHAT »), écrits par Outils/langues/filtre.py.
        static readonly Obj L = Catalogue.Data.O("CHAT");
        static readonly HashSet<string> Mask = Of("mask"), Words = Of("words"), Parts = Of("parts"), Reserved = Of("reserved"), RawMask = Of("raw_mask"), ArWords = Of("ar_words"), ArParts = Of("ar_parts"), RawReserved = Of("raw_reserved");
        static readonly string[] JaParts = L.S("ja_parts").Split(' '), JaMask = L.S("ja_mask").Split(' ');
        static readonly Dictionary<string, HashSet<string>> After = L.O("after").ToDictionary(e => e.Key, e => Set((string)e.Value));
        static HashSet<string> Of(string key) => Set(L.S(key));
        static readonly Regex[] Pii = new[]
        {
            @"[\w.+-]+\s*(@|\(at\)|\barobase\b)\s*[\w-]+",
            @"(https?://|www\.)\S+",
            @"\b[\w-]{2,}\s?(\.|\bpoint\b)\s?(com|fr|net|org|gg|io|me|tv|be|ch|ca|ru|xyz)\b",
            @"(\d[\s.\-_/]*){8,}",
            @"\b(snap|snapchat|insta|instagram|discord|whatsapp|telegram|tiktok)\b",
            @"\b\d{1,4}\s*(bis|ter)?,?\s+(rue|avenue|boulevard|impasse|chemin|allee|place)\b",
            @"\b(mon|ton|quel est ton)\s+(numero|adresse|mot de passe|mdp|ecole|college|lycee)\b",
        }.Concat(L.L("pii").Cast<string>()).Select(p => new Regex(p, RegexOptions.CultureInvariant)).ToArray();

        static HashSet<string> Set(string s) => new HashSet<string>(s.Split(' '));

        /// "ok", "refuse", "pii" ou "empty", avec le texte éventuellement masqué.
        public static (string verdict, string text) Check(string raw)
        {
            var text = Clean(raw);
            if (text == "") return ("empty", "");
            var plain = Fold(text);
            if (Pii.Any(r => r.IsMatch(plain))) return ("pii", "");
            if (Severe(plain)) return ("refuse", "");
            var all = text.Split(' ');
            var res = string.Join(" ", all.Select((w, i) => Mask.Contains(Bare(w)) || French(Bare(w), i > 0 ? Bare(all[i - 1]) : "", all.Length == 1) || RawMask.Contains(w.ToLowerInvariant().Trim('¡', '¿', '!', '?', '.', ',', ';', ':', '؟', '،')) ? new string('♥', Math.Min(w.Length, 5)) : w));
            foreach (var p in JaMask) res = res.Replace(p, new string('♥', p.Length));
            return ("ok", res);
        }

        /// Chaîne vide si le pseudo est accepté, sinon un code d'erreur.
        public static string CheckName(string raw)
        {
            var name = Clean(raw);
            if (name.Length < (name.Any(c => c >= 0x3040 && c <= 0x30FF || c >= 0x4E00 && c <= 0x9FFF) ? 2 : 3) || name.Length > 16) return "name_length";
            if (!Regex.IsMatch(name, @"^[\p{L}\p{N}][\p{L}\p{N} _-]*\z")) return "name_chars";
            var bare = Bare(name);
            if (Reserved.Any(bare.Contains) || RawReserved.Any(Fold(name).Contains)) return "name_reserved";
            var c = Check(name);
            if (c.verdict != "ok" || c.text != name) return "name_refused";
            return Words.Any(w => w.Length >= 4 && bare.Contains(w) && bare.Length <= w.Length + 3) ? "name_refused" : "";
        }

        /// Retire les caractères de contrôle, invisibles et bidirectionnels, puis réduit les espaces.
        public static string Clean(string raw)
        {
            var b = new StringBuilder();
            if (raw.Length > MaxLength * 2) raw = raw.Substring(0, MaxLength * 2);
            for (int i = 0; i < raw.Length; i++)
            {
                char c = raw[i];
                // Emojis : deux moitiés inséparables, parfois réunies par une liaison invisible (familles, métiers).
                if (char.IsHighSurrogate(c))
                {
                    if (i + 1 < raw.Length && char.IsLowSurrogate(raw[i + 1])) b.Append(c).Append(raw[++i]);
                    continue;
                }
                if (char.IsLowSurrogate(c)) continue;
                if (c == 0x200D && b.Length > 0 && (char.IsLowSurrogate(b[b.Length - 1]) || b[b.Length - 1] == 0xFE0F) && i + 1 < raw.Length && (char.IsHighSurrogate(raw[i + 1]) || raw[i + 1] >= 0x2600 && raw[i + 1] < 0x27C0)) { b.Append(c); continue; }
                if (c < 32 || c >= 127 && c < 160) b.Append(' ');
                else if (c >= 0x200B && c <= 0x200F || c >= 0x202A && c <= 0x202E || c >= 0x2060 && c <= 0x206F || c == 0xFEFF || c == 0xAD || c >= 0x0300 && c <= 0x036F) continue;
                else b.Append(c);
            }
            var s = Regex.Replace(b.ToString(), " {2,}", " ").Trim();
            return s.Length > MaxLength ? s.Substring(0, char.IsHighSurrogate(s[MaxLength - 1]) ? MaxLength - 1 : MaxLength).Trim() : s;
        }

        /// « con » et « bite » ne sont des gros mots qu'en français, après certains mots ou seuls.
        static bool French(string bare, string before, bool alone) => After.TryGetValue(bare, out var l) && (alone || l.Contains(before));

        /// Mot arabe, puis le même sans « et », « ô » ni article.
        static string[] Arabic(string w)
        {
            var a = new string(w.Where(c => c >= 0x620 && c <= 0x64A).ToArray());
            return new[] { a, Regex.Replace(a, "^(و|يا)?(ال)?", "") };
        }

        static bool Severe(string plain)
        {
            var words = plain.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
            if (JaParts.Any(p => plain.IndexOf(p, StringComparison.Ordinal) >= 0)) return true;
            var ar = new StringBuilder();
            var before = "";
            var joined = new StringBuilder();
            var spelled = ""; // lettres isolées : « c o n n a r d »
            foreach (var w in words)
            {
                var bare = Bare(w);
                if (Words.Contains(bare) || bare == "bite" && French(bare, before, words.Length == 1)) return true;
                before = bare;
                var forms = Arabic(w);
                if (forms[0] != "") { if (forms.Any(ArWords.Contains)) return true; ar.Append(forms[0]); }
                joined.Append(bare);
                if (bare.Length == 1) { spelled += bare; continue; }
                if (spelled.Length >= 2 && Words.Contains(spelled)) return true;
                spelled = "";
            }
            var all = joined.ToString();
            return spelled.Length >= 2 && Words.Contains(spelled) || Parts.Any(all.Contains) || ArParts.Any(ar.ToString().Contains);
        }

        const string Hamza = "أإآٱةىؤئ", Plain = "ااااهيوي";
        static string Fold(string text)
        {
            const string from = "àâäáãçéèêëîïíìôöóòõûüúùÿñ", to = "aaaaaceeeeiiiiooooouuuuyn";
            var b = new StringBuilder();
            foreach (char c in text.ToLowerInvariant())
            {
                if (c >= 0x64B && c <= 0x652 || c == 0x670 || c == 0x640) continue; // voyelles brèves et allongement arabes
                if (c >= 0xFF01 && c <= 0xFF5E) { b.Append(char.ToLowerInvariant((char)(c - 0xFEE0))); continue; } // lettres pleine largeur
                int i = from.IndexOf(c), a = Hamza.IndexOf(c);
                if (a >= 0) b.Append(Plain[a]); // formes arabes équivalentes
                else if (i >= 0) b.Append(to[i]);
                else if (c == 'œ') b.Append("oe");
                else if (c == 'æ') b.Append("ae");
                else b.Append(c);
            }
            return b.ToString();
        }

        /// Forme de comparaison : sans accents, chiffres-lettres convertis, lettres triplées réduites.
        static string Bare(string word)
        {
            const string from = "013457@$!€", to = "oieastasie";
            var b = new StringBuilder();
            foreach (char raw in Fold(word).TrimEnd('!', '?', '.', ',', ';', ':'))
            {
                int i = from.IndexOf(raw);
                char c = i >= 0 ? to[i] : raw;
                if (!(c >= 'a' && c <= 'z' || c >= '0' && c <= '9')) continue;
                if (b.Length >= 2 && b[b.Length - 1] == c && b[b.Length - 2] == c) continue;
                b.Append(c);
            }
            return b.ToString();
        }
    }
}
