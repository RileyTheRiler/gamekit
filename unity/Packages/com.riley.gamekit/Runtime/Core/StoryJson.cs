using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace GameKit.Core
{
    /// <summary>
    /// Zero-dependency JSON parser, serializer, and deep-copy/equality helpers.
    /// Compatible with Unity 6 (netstandard2.1), .NET CLI, and Windows csc.exe.
    /// Integers deserialize as long, decimals as double, objects as Dictionary&lt;string, object&gt;,
    /// and arrays as List&lt;object&gt;.
    /// </summary>
    public static class StoryJson
    {
        public static bool TryParse(string text, out object value, out string error)
        {
            value = null;
            error = null;
            if (text == null)
            {
                error = "input is null";
                return false;
            }
            var p = new Parser(text);
            try
            {
                value = p.ParseValue();
                p.SkipWhitespace();
                if (!p.IsEnd)
                {
                    error = "unexpected trailing characters at index " + p.Index;
                    return false;
                }
                return true;
            }
            catch (FormatException ex)
            {
                error = ex.Message;
                return false;
            }
        }

        public static object Parse(string text)
        {
            object value;
            string error;
            if (!TryParse(text, out value, out error))
                throw new FormatException("JSON parse error: " + error);
            return value;
        }

        /// <summary>Turns 2.0 into 2, all the way down. Decimals such as 0.5 stay as they are.</summary>
        public static object ToWholeNumbers(object v)
        {
            if (v is double)
            {
                double d = (double)v;
                return d == Math.Floor(d) && Math.Abs(d) < 9007199254740992.0 ? (long)d : v;
            }
            if (v is float) return ToWholeNumbers((double)(float)v);
            if (v is int) return (long)(int)v;
            var list = v as List<object>;
            if (list != null)
            {
                var outList = new List<object>(list.Count);
                for (int idx = 0; idx < list.Count; idx++)
                    outList.Add(ToWholeNumbers(list[idx]));
                return outList;
            }
            var dict = v as Dictionary<string, object>;
            if (dict != null)
            {
                var outDict = new Dictionary<string, object>(dict.Count);
                foreach (var kv in dict)
                    outDict[kv.Key] = ToWholeNumbers(kv.Value);
                return outDict;
            }
            return v;
        }

        public static object DeepCopy(object v)
        {
            var dict = v as Dictionary<string, object>;
            if (dict != null)
            {
                var copy = new Dictionary<string, object>(dict.Count);
                foreach (var kv in dict)
                    copy[kv.Key] = DeepCopy(kv.Value);
                return copy;
            }
            var list = v as List<object>;
            if (list != null)
            {
                var copy = new List<object>(list.Count);
                for (int i = 0; i < list.Count; i++)
                    copy.Add(DeepCopy(list[i]));
                return copy;
            }
            return v;
        }

        public static bool DeepEquals(object a, object b)
        {
            if (ReferenceEquals(a, b)) return true;
            if (a == null || b == null) return false;
            if (IsNumber(a) && IsNumber(b))
                return Convert.ToDouble(a, CultureInfo.InvariantCulture) == Convert.ToDouble(b, CultureInfo.InvariantCulture);
            var sa = a as string;
            var sb = b as string;
            if (sa != null && sb != null) return sa == sb;
            if (a is bool && b is bool) return (bool)a == (bool)b;
            var la = a as List<object>;
            var lb = b as List<object>;
            if (la != null && lb != null)
            {
                if (la.Count != lb.Count) return false;
                for (int i = 0; i < la.Count; i++)
                    if (!DeepEquals(la[i], lb[i])) return false;
                return true;
            }
            var da = a as Dictionary<string, object>;
            var db = b as Dictionary<string, object>;
            if (da != null && db != null)
            {
                if (da.Count != db.Count) return false;
                foreach (var kv in da)
                {
                    object other;
                    if (!db.TryGetValue(kv.Key, out other) || !DeepEquals(kv.Value, other))
                        return false;
                }
                return true;
            }
            return Equals(a, b);
        }

        public static bool IsNumber(object v)
        {
            return v is long || v is int || v is uint || v is ulong || v is short || v is byte || v is double || v is float;
        }

        public static long AsLong(object v, long fallback = 0)
        {
            if (v == null) return fallback;
            if (v is long) return (long)v;
            if (v is int) return (int)v;
            if (v is uint) return (uint)v;
            if (v is double) return (long)(double)v;
            if (v is float) return (long)(float)v;
            if (v is bool) return (bool)v ? 1 : 0;
            var s = v as string;
            long parsed;
            if (s != null && long.TryParse(s, NumberStyles.Integer, CultureInfo.InvariantCulture, out parsed))
                return parsed;
            return fallback;
        }

        public static double AsDouble(object v, double fallback = 0.0)
        {
            if (v == null) return fallback;
            if (v is double) return (double)v;
            if (v is float) return (float)v;
            if (v is long) return (long)v;
            if (v is int) return (int)v;
            if (v is uint) return (uint)v;
            if (v is bool) return (bool)v ? 1.0 : 0.0;
            var s = v as string;
            double parsed;
            if (s != null && double.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out parsed))
                return parsed;
            return fallback;
        }

        public static string FormatValue(object v)
        {
            if (v == null) return "<null>";
            if (v is bool) return (bool)v ? "true" : "false";
            var s = v as string;
            if (s != null) return s;
            if (v is long) return ((long)v).ToString(CultureInfo.InvariantCulture);
            if (v is int) return ((int)v).ToString(CultureInfo.InvariantCulture);
            if (v is uint) return ((uint)v).ToString(CultureInfo.InvariantCulture);
            if (v is double) return ((double)v).ToString(CultureInfo.InvariantCulture);
            if (v is float) return ((float)v).ToString(CultureInfo.InvariantCulture);
            return Stringify(v, false);
        }

        public static string Stringify(object value, bool indent = false)
        {
            var sb = new StringBuilder();
            WriteValue(sb, value, indent, 0);
            return sb.ToString();
        }

        private static void WriteValue(StringBuilder sb, object value, bool indent, int depth)
        {
            if (value == null)
            {
                sb.Append("null");
                return;
            }
            if (value is bool)
            {
                sb.Append((bool)value ? "true" : "false");
                return;
            }
            var s = value as string;
            if (s != null)
            {
                WriteString(sb, s);
                return;
            }
            if (value is long || value is int || value is uint || value is short || value is byte)
            {
                sb.Append(Convert.ToString(value, CultureInfo.InvariantCulture));
                return;
            }
            if (value is double)
            {
                double d = (double)value;
                if (double.IsNaN(d) || double.IsInfinity(d))
                    sb.Append("null");
                else
                    sb.Append(d.ToString("R", CultureInfo.InvariantCulture));
                return;
            }
            if (value is float)
            {
                float f = (float)value;
                if (float.IsNaN(f) || float.IsInfinity(f))
                    sb.Append("null");
                else
                    sb.Append(f.ToString("R", CultureInfo.InvariantCulture));
                return;
            }
            var list = value as List<object>;
            if (list != null)
            {
                sb.Append('[');
                if (list.Count > 0)
                {
                    for (int i = 0; i < list.Count; i++)
                    {
                        if (i > 0) sb.Append(',');
                        if (indent)
                        {
                            sb.Append('\n');
                            sb.Append('\t', depth + 1);
                        }
                        WriteValue(sb, list[i], indent, depth + 1);
                    }
                    if (indent)
                    {
                        sb.Append('\n');
                        sb.Append('\t', depth);
                    }
                }
                sb.Append(']');
                return;
            }
            var dict = value as Dictionary<string, object>;
            if (dict != null)
            {
                sb.Append('{');
                int count = 0;
                foreach (var kv in dict)
                {
                    if (count > 0) sb.Append(',');
                    if (indent)
                    {
                        sb.Append('\n');
                        sb.Append('\t', depth + 1);
                    }
                    WriteString(sb, kv.Key);
                    sb.Append(indent ? ": " : ":");
                    WriteValue(sb, kv.Value, indent, depth + 1);
                    count++;
                }
                if (indent && count > 0)
                {
                    sb.Append('\n');
                    sb.Append('\t', depth);
                }
                sb.Append('}');
                return;
            }
            WriteString(sb, value.ToString());
        }

        private static void WriteString(StringBuilder sb, string s)
        {
            sb.Append('"');
            for (int i = 0; i < s.Length; i++)
            {
                char c = s[i];
                switch (c)
                {
                    case '"': sb.Append("\\\""); break;
                    case '\\': sb.Append("\\\\"); break;
                    case '\b': sb.Append("\\b"); break;
                    case '\f': sb.Append("\\f"); break;
                    case '\n': sb.Append("\\n"); break;
                    case '\r': sb.Append("\\r"); break;
                    case '\t': sb.Append("\\t"); break;
                    default:
                        if (c < 0x20)
                            sb.Append("\\u").Append(((int)c).ToString("x4", CultureInfo.InvariantCulture));
                        else
                            sb.Append(c);
                        break;
                }
            }
            sb.Append('"');
        }

        private sealed class Parser
        {
            private readonly string _s;
            public int Index;
            public bool IsEnd { get { return Index >= _s.Length; } }

            public Parser(string s)
            {
                _s = s;
                Index = 0;
            }

            public void SkipWhitespace()
            {
                while (Index < _s.Length)
                {
                    char c = _s[Index];
                    if (c == ' ' || c == '\t' || c == '\r' || c == '\n')
                        Index++;
                    else
                        break;
                }
            }

            public object ParseValue()
            {
                SkipWhitespace();
                if (IsEnd) throw new FormatException("unexpected end of JSON");
                char c = _s[Index];
                if (c == '{') return ParseObject();
                if (c == '[') return ParseArray();
                if (c == '"') return ParseString();
                if (c == 't') { Expect("true"); return true; }
                if (c == 'f') { Expect("false"); return false; }
                if (c == 'n') { Expect("null"); return null; }
                if (c == '-' || (c >= '0' && c <= '9')) return ParseNumber();
                throw new FormatException("unexpected character '" + c + "' at index " + Index);
            }

            private void Expect(string lit)
            {
                if (Index + lit.Length > _s.Length || _s.Substring(Index, lit.Length) != lit)
                    throw new FormatException("expected '" + lit + "' at index " + Index);
                Index += lit.Length;
            }

            private Dictionary<string, object> ParseObject()
            {
                Index++;
                var dict = new Dictionary<string, object>();
                SkipWhitespace();
                if (!IsEnd && _s[Index] == '}')
                {
                    Index++;
                    return dict;
                }
                while (true)
                {
                    SkipWhitespace();
                    if (IsEnd || _s[Index] != '"')
                        throw new FormatException("expected string key at index " + Index);
                    string key = ParseString();
                    SkipWhitespace();
                    if (IsEnd || _s[Index] != ':')
                        throw new FormatException("expected ':' at index " + Index);
                    Index++;
                    dict[key] = ParseValue();
                    SkipWhitespace();
                    if (IsEnd) throw new FormatException("unterminated object");
                    if (_s[Index] == '}') { Index++; return dict; }
                    if (_s[Index] != ',') throw new FormatException("expected ',' or '}' at index " + Index);
                    Index++;
                }
            }

            private List<object> ParseArray()
            {
                Index++;
                var list = new List<object>();
                SkipWhitespace();
                if (!IsEnd && _s[Index] == ']')
                {
                    Index++;
                    return list;
                }
                while (true)
                {
                    list.Add(ParseValue());
                    SkipWhitespace();
                    if (IsEnd) throw new FormatException("unterminated array");
                    if (_s[Index] == ']') { Index++; return list; }
                    if (_s[Index] != ',') throw new FormatException("expected ',' or ']' at index " + Index);
                    Index++;
                }
            }

            private string ParseString()
            {
                Index++;
                var sb = new StringBuilder();
                while (!IsEnd)
                {
                    char c = _s[Index++];
                    if (c == '"') return sb.ToString();
                    if (c == '\\')
                    {
                        if (IsEnd) throw new FormatException("unterminated escape sequence");
                        char esc = _s[Index++];
                        switch (esc)
                        {
                            case '"': sb.Append('"'); break;
                            case '\\': sb.Append('\\'); break;
                            case '/': sb.Append('/'); break;
                            case 'b': sb.Append('\b'); break;
                            case 'f': sb.Append('\f'); break;
                            case 'n': sb.Append('\n'); break;
                            case 'r': sb.Append('\r'); break;
                            case 't': sb.Append('\t'); break;
                            case 'u':
                                if (Index + 4 > _s.Length) throw new FormatException("short unicode escape");
                                string hex = _s.Substring(Index, 4);
                                int code;
                                if (!int.TryParse(hex, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out code))
                                    throw new FormatException("invalid unicode escape \\u" + hex);
                                sb.Append((char)code);
                                Index += 4;
                                break;
                            default:
                                throw new FormatException("invalid escape \\" + esc);
                        }
                    }
                    else
                    {
                        sb.Append(c);
                    }
                }
                throw new FormatException("unterminated string");
            }

            private object ParseNumber()
            {
                int start = Index;
                if (_s[Index] == '-') Index++;
                if (IsEnd || _s[Index] < '0' || _s[Index] > '9')
                    throw new FormatException("invalid number at index " + start);
                while (!IsEnd && _s[Index] >= '0' && _s[Index] <= '9') Index++;
                bool isFloat = false;
                if (!IsEnd && _s[Index] == '.')
                {
                    isFloat = true;
                    Index++;
                    if (IsEnd || _s[Index] < '0' || _s[Index] > '9')
                        throw new FormatException("invalid fractional number at index " + start);
                    while (!IsEnd && _s[Index] >= '0' && _s[Index] <= '9') Index++;
                }
                if (!IsEnd && (_s[Index] == 'e' || _s[Index] == 'E'))
                {
                    isFloat = true;
                    Index++;
                    if (!IsEnd && (_s[Index] == '+' || _s[Index] == '-')) Index++;
                    if (IsEnd || _s[Index] < '0' || _s[Index] > '9')
                        throw new FormatException("invalid exponent at index " + start);
                    while (!IsEnd && _s[Index] >= '0' && _s[Index] <= '9') Index++;
                }
                string slice = _s.Substring(start, Index - start);
                if (!isFloat)
                {
                    long l;
                    if (long.TryParse(slice, NumberStyles.Integer, CultureInfo.InvariantCulture, out l))
                        return l;
                }
                double d;
                if (double.TryParse(slice, NumberStyles.Float, CultureInfo.InvariantCulture, out d))
                    return d;
                throw new FormatException("invalid number '" + slice + "'");
            }
        }
    }

    /// <summary>
    /// Reads required parts of a snapshot. Restore methods read everything through this before they change
    /// anything, so a damaged save throws and leaves the running game as it was.
    /// </summary>
    internal static class SaveData
    {
        public static Dictionary<string, object> Map(Dictionary<string, object> data, string key)
        {
            return Need(data, key) as Dictionary<string, object> ?? Bad<Dictionary<string, object>>(key);
        }

        public static List<object> List(Dictionary<string, object> data, string key)
        {
            return Need(data, key) as List<object> ?? Bad<List<object>>(key);
        }

        public static string Text(Dictionary<string, object> data, string key)
        {
            return Need(data, key) as string ?? Bad<string>(key);
        }

        public static object Number(Dictionary<string, object> data, string key)
        {
            object value = Need(data, key);
            return StoryJson.IsNumber(value) ? value : Bad<object>(key);
        }

        private static object Need(Dictionary<string, object> data, string key)
        {
            object value;
            if (data == null || !data.TryGetValue(key, out value))
                throw new FormatException("save has no '" + key + "'");
            return value;
        }

        private static T Bad<T>(string key)
        {
            throw new FormatException("save has a bad '" + key + "'");
        }
    }
}
