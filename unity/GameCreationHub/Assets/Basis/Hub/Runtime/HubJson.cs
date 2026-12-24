using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace Basis.Hub
{
    /// <summary>
    /// Kleiner JSON-Leser. Unitys JsonUtility kann keine gemischten Typen (Zahl, Ja/Nein, Text im selben Feld).
    /// Ergebnis: Dictionary&lt;string, object&gt;, List&lt;object&gt;, double, bool, string oder null.
    /// Wirft nie: Kaputtes JSON gibt false.
    /// </summary>
    public static class HubJson
    {
        const int MaxTiefe = 64;

        public static bool Lies(string text, out object wert)
        {
            wert = null;
            if (string.IsNullOrEmpty(text)) return false;
            int i = text[0] == '\uFEFF' ? 1 : 0;
            if (!Wert(text, ref i, 0, out wert)) { wert = null; return false; }
            Leer(text, ref i);
            if (i == text.Length) return true;
            wert = null;
            return false;
        }

        /// <summary>Feld aus einem Objekt, sonst null.</summary>
        public static object Feld(object objekt, string name)
        {
            return objekt is Dictionary<string, object> d && d.TryGetValue(name, out object w) ? w : null;
        }

        static void Leer(string t, ref int i)
        {
            while (i < t.Length && (t[i] == ' ' || t[i] == '\n' || t[i] == '\r' || t[i] == '\t')) i++;
        }

        static bool Wert(string t, ref int i, int tiefe, out object w)
        {
            w = null;
            if (tiefe > MaxTiefe) return false;
            Leer(t, ref i);
            if (i >= t.Length) return false;
            switch (t[i])
            {
                case '{': return Objekt(t, ref i, tiefe, out w);
                case '[': return Liste(t, ref i, tiefe, out w);
                case '"':
                    if (!Text(t, ref i, out string s)) return false;
                    w = s;
                    return true;
                case 't': w = true; return Wort(t, ref i, "true");
                case 'f': w = false; return Wort(t, ref i, "false");
                case 'n': return Wort(t, ref i, "null");
                default: return Zahl(t, ref i, out w);
            }
        }

        static bool Wort(string t, ref int i, string wort)
        {
            if (string.CompareOrdinal(t, i, wort, 0, wort.Length) != 0) return false;
            i += wort.Length;
            return true;
        }

        static bool Zahl(string t, ref int i, out object w)
        {
            w = null;
            int start = i;
            while (i < t.Length && (char.IsDigit(t[i]) || t[i] == '-' || t[i] == '+' || t[i] == '.' || t[i] == 'e' || t[i] == 'E')) i++;
            if (i == start) return false;
            if (!double.TryParse(t.Substring(start, i - start), NumberStyles.Float, CultureInfo.InvariantCulture, out double d)) return false;
            w = d;
            return true;
        }

        static bool Text(string t, ref int i, out string s)
        {
            s = null;
            var b = new StringBuilder();
            i++;
            while (i < t.Length)
            {
                char c = t[i++];
                if (c == '"') { s = b.ToString(); return true; }
                if (c != '\\') { b.Append(c); continue; }
                if (i >= t.Length) return false;
                c = t[i++];
                switch (c)
                {
                    case 'n': b.Append('\n'); break;
                    case 't': b.Append('\t'); break;
                    case 'r': b.Append('\r'); break;
                    case 'b': b.Append('\b'); break;
                    case 'f': b.Append('\f'); break;
                    case 'u':
                        if (i + 4 > t.Length) return false;
                        if (!ushort.TryParse(t.Substring(i, 4), NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out ushort u)) return false;
                        b.Append((char)u);
                        i += 4;
                        break;
                    default: b.Append(c); break;
                }
            }
            return false;
        }

        static bool Objekt(string t, ref int i, int tiefe, out object w)
        {
            w = null;
            var d = new Dictionary<string, object>();
            i++;
            Leer(t, ref i);
            if (i < t.Length && t[i] == '}') { i++; w = d; return true; }
            while (true)
            {
                Leer(t, ref i);
                if (i >= t.Length || t[i] != '"' || !Text(t, ref i, out string name)) return false;
                Leer(t, ref i);
                if (i >= t.Length || t[i++] != ':') return false;
                if (!Wert(t, ref i, tiefe + 1, out object v)) return false;
                d[name] = v;
                Leer(t, ref i);
                if (i >= t.Length) return false;
                char c = t[i++];
                if (c == '}') { w = d; return true; }
                if (c != ',') return false;
            }
        }

        static bool Liste(string t, ref int i, int tiefe, out object w)
        {
            w = null;
            var l = new List<object>();
            i++;
            Leer(t, ref i);
            if (i < t.Length && t[i] == ']') { i++; w = l; return true; }
            while (true)
            {
                if (!Wert(t, ref i, tiefe + 1, out object v)) return false;
                l.Add(v);
                Leer(t, ref i);
                if (i >= t.Length) return false;
                char c = t[i++];
                if (c == ']') { w = l; return true; }
                if (c != ',') return false;
            }
        }
    }
}
