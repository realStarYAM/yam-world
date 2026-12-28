using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;

namespace Yam
{
    /// Objet de données souple : profils, tenues et messages gardent le format JSON de la version Godot.
    public class Obj : Dictionary<string, object>
    {
        public string S(string k, string d = "") => TryGetValue(k, out var v) && v is string s ? s : d;
        public int I(string k, int d = 0) => TryGetValue(k, out var v) ? Int(v, d) : d;
        public double F(string k, double d = 0) => TryGetValue(k, out var v) ? Num(v, d) : d;
        public bool B(string k, bool d = false) => TryGetValue(k, out var v) && v is bool b ? b : d;
        public Obj O(string k) => TryGetValue(k, out var v) ? v as Obj : null;
        public List<object> L(string k) => TryGetValue(k, out var v) ? v as List<object> : null;
        public Obj With(string k, object v) { this[k] = v; return this; }

        public static bool IsNum(object v) => v is int || v is double d && !double.IsNaN(d) && !double.IsInfinity(d);
        public static double Num(object v, double d = 0) => !IsNum(v) ? d : v is int i ? i : (double)v;
        public static int Int(object v, int d = 0) => IsNum(v) ? (int)Math.Max(int.MinValue, Math.Min(int.MaxValue, Num(v))) : d;

        public Obj Copy() => (Obj)Clone(this);

        public static object Clone(object v)
        {
            if (v is Obj o)
            {
                var c = new Obj();
                foreach (var e in o) c[e.Key] = Clone(e.Value);
                return c;
            }
            return v is List<object> l ? l.Select(Clone).ToList() : v;
        }

        public static bool Same(object a, object b)
        {
            if (a is Obj x && b is Obj y) return x.Count == y.Count && x.All(e => y.ContainsKey(e.Key) && Same(e.Value, y[e.Key]));
            if (a is List<object> l && b is List<object> m) return l.Count == m.Count && !l.Where((t, i) => !Same(t, m[i])).Any();
            return IsNum(a) && IsNum(b) ? Num(a) == Num(b) : Equals(a, b);
        }
    }

    /// Lecture et écriture JSON sans dépendance. Un texte invalide donne null.
    public static class Json
    {
        public static object Parse(string text)
        {
            int i = 0;
            try
            {
                var v = Value(text, ref i, 0);
                Skip(text, ref i);
                return i == text.Length ? v : null;
            }
            catch (Exception e) when (e is FormatException || e is IndexOutOfRangeException || e is ArgumentException) { return null; }
        }

        static void Skip(string s, ref int i) { while (i < s.Length && (char.IsWhiteSpace(s[i]) || s[i] == '\uFEFF')) i++; }

        static object Value(string s, ref int i, int depth)
        {
            if (depth > 128) throw new FormatException();
            Skip(s, ref i);
            char c = s[i];
            if (c == '{')
            {
                var o = new Obj();
                i++;
                Skip(s, ref i);
                if (s[i] == '}') { i++; return o; }
                while (true)
                {
                    Skip(s, ref i);
                    var k = Text(s, ref i);
                    Skip(s, ref i);
                    if (s[i++] != ':') throw new FormatException();
                    o[k] = Value(s, ref i, depth + 1);
                    Skip(s, ref i);
                    if (s[i] == ',') { i++; continue; }
                    if (s[i++] == '}') return o;
                    throw new FormatException();
                }
            }
            if (c == '[')
            {
                var l = new List<object>();
                i++;
                Skip(s, ref i);
                if (s[i] == ']') { i++; return l; }
                while (true)
                {
                    l.Add(Value(s, ref i, depth + 1));
                    Skip(s, ref i);
                    if (s[i] == ',') { i++; continue; }
                    if (s[i++] == ']') return l;
                    throw new FormatException();
                }
            }
            if (c == '"') return Text(s, ref i);
            foreach (var w in new[] { "true", "false", "null" })
                if (string.CompareOrdinal(s, i, w, 0, w.Length) == 0)
                {
                    i += w.Length;
                    return w == "null" ? null : (object)(w == "true");
                }
            int from = i;
            while (i < s.Length && "+-0123456789.eE".IndexOf(s[i]) >= 0) i++;
            var n = s.Substring(from, i - from);
            if (int.TryParse(n, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out int whole)) return whole;
            return double.Parse(n, NumberStyles.Float, CultureInfo.InvariantCulture);
        }

        static string Text(string s, ref int i)
        {
            if (s[i++] != '"') throw new FormatException();
            var b = new StringBuilder();
            while (s[i] != '"')
            {
                char c = s[i++];
                if (c != '\\') { b.Append(c); continue; }
                c = s[i++];
                switch (c)
                {
                    case 'n': b.Append('\n'); break;
                    case 't': b.Append('\t'); break;
                    case 'r': b.Append('\r'); break;
                    case 'b': b.Append('\b'); break;
                    case 'f': b.Append('\f'); break;
                    case 'u': b.Append((char)Convert.ToInt32(s.Substring(i, 4), 16)); i += 4; break;
                    default: b.Append(c); break;
                }
            }
            i++;
            return b.ToString();
        }

        public static string Write(object v, string indent = "", string pad = "")
        {
            var b = new StringBuilder();
            Write(b, v, indent, pad);
            return b.ToString();
        }

        static void Write(StringBuilder b, object v, string tab, string pad)
        {
            string nl = tab == "" ? "" : "\n", deep = pad + tab;
            switch (v)
            {
                case null: b.Append("null"); break;
                case bool x: b.Append(x ? "true" : "false"); break;
                case string t: Quote(b, t); break;
                case int n: b.Append(n.ToString(CultureInfo.InvariantCulture)); break;
                case double d: b.Append(d.ToString("R", CultureInfo.InvariantCulture)); break;
                case float f: b.Append(((double)f).ToString("R", CultureInfo.InvariantCulture)); break;
                case Obj o:
                    b.Append('{');
                    bool first = true;
                    foreach (var e in o)
                    {
                        b.Append(first ? nl : "," + nl).Append(deep);
                        first = false;
                        Quote(b, e.Key);
                        b.Append(tab == "" ? ":" : ": ");
                        Write(b, e.Value, tab, deep);
                    }
                    b.Append(first ? "" : nl + pad).Append('}');
                    break;
                case List<object> l:
                    b.Append('[');
                    for (int i = 0; i < l.Count; i++)
                    {
                        b.Append(i == 0 ? nl : "," + nl).Append(deep);
                        Write(b, l[i], tab, deep);
                    }
                    b.Append(l.Count == 0 ? "" : nl + pad).Append(']');
                    break;
                default: throw new ArgumentException("Type non prévu en JSON : " + v.GetType());
            }
        }

        static void Quote(StringBuilder b, string s)
        {
            b.Append('"');
            foreach (char c in s)
                if (c == '"' || c == '\\') b.Append('\\').Append(c);
                else if (c == '\n') b.Append("\\n");
                else if (c < 32) b.Append("\\u").Append(((int)c).ToString("x4"));
                else b.Append(c);
            b.Append('"');
        }
    }
}
