using System;
using System.Collections.Generic;

namespace GameKit.Core
{
    /// <summary>Typed reads from parsed NPC JSON. Every mistake is added to the error list with its place.</summary>
    internal sealed class NpcJson
    {
        private readonly List<string> _errors;

        public NpcJson(List<string> errors)
        {
            _errors = errors;
        }

        public static ICollection<string> KeysOf(Dictionary<string, object> data, string key)
        {
            object value;
            var map = data.TryGetValue(key, out value) ? value as Dictionary<string, object> : null;
            return map != null ? (ICollection<string>)map.Keys : new string[0];
        }

        public static List<Dictionary<string, object>> ObjectsIn(Dictionary<string, object> data, string key)
        {
            return new NpcJson(new List<string>()).Objects(data, key, "");
        }

        public void OnlyKeys(Dictionary<string, object> data, string at, params string[] allowed)
        {
            foreach (var key in data.Keys)
                if (Array.IndexOf(allowed, key) < 0) _errors.Add(at + ": unknown key '" + key + "'");
        }

        public string Text(Dictionary<string, object> data, string key, string at, bool required)
        {
            object value;
            if (data.TryGetValue(key, out value))
            {
                var text = value as string;
                if (!string.IsNullOrEmpty(text)) return text;
                _errors.Add(at + ": '" + key + "' must be non-empty text");
            }
            else if (required)
            {
                _errors.Add(at + ": missing '" + key + "'");
            }
            return "";
        }

        public double Number(Dictionary<string, object> data, string key, string at, double fallback, double min, double max)
        {
            object value;
            if (!data.TryGetValue(key, out value)) return fallback;
            return CheckNumber(value, key, at, min, max, fallback);
        }

        public bool Flag(Dictionary<string, object> data, string key, string at, bool fallback)
        {
            object value;
            if (!data.TryGetValue(key, out value)) return fallback;
            if (value is bool) return (bool)value;
            _errors.Add(at + ": '" + key + "' must be true or false");
            return fallback;
        }

        public Dictionary<string, double> Numbers(Dictionary<string, object> data, string key, string at,
            double min, double max, ICollection<string> allowed)
        {
            var result = new Dictionary<string, double>();
            var map = Map(data, key, at);
            foreach (var kv in map)
            {
                if (allowed != null && !allowed.Contains(kv.Key))
                    _errors.Add(at + ": unknown name '" + kv.Key + "' in " + key);
                else
                    result[kv.Key] = CheckNumber(kv.Value, key + "." + kv.Key, at, min, max, 0.0);
            }
            return result;
        }

        public Dictionary<string, object> Map(Dictionary<string, object> data, string key, string at)
        {
            object value;
            if (!data.TryGetValue(key, out value)) return new Dictionary<string, object>();
            var map = value as Dictionary<string, object>;
            if (map != null) return map;
            _errors.Add(at + ": '" + key + "' must be an object");
            return new Dictionary<string, object>();
        }

        public List<string> Texts(Dictionary<string, object> data, string key, string at, ICollection<string> allowed)
        {
            var result = new List<string>();
            var items = Items(data, key, at);
            for (int i = 0; i < items.Count; i++)
            {
                var text = items[i] as string;
                if (string.IsNullOrEmpty(text) || (allowed != null && !allowed.Contains(text)))
                    _errors.Add(at + ": unknown name '" + StoryJson.FormatValue(items[i]) + "' in " + key);
                else
                    result.Add(text);
            }
            return result;
        }

        public List<Dictionary<string, object>> Objects(Dictionary<string, object> data, string key, string at)
        {
            var result = new List<Dictionary<string, object>>();
            var items = Items(data, key, at);
            for (int i = 0; i < items.Count; i++)
            {
                var map = items[i] as Dictionary<string, object>;
                if (map != null) result.Add(map);
                else _errors.Add(at + ": " + key + "[" + i + "] must be an object");
            }
            return result;
        }

        private List<object> Items(Dictionary<string, object> data, string key, string at)
        {
            object value;
            if (!data.TryGetValue(key, out value)) return new List<object>();
            var items = value as List<object>;
            if (items != null) return items;
            _errors.Add(at + ": '" + key + "' must be a list");
            return new List<object>();
        }

        private double CheckNumber(object value, string key, string at, double min, double max, double fallback)
        {
            if (!StoryJson.IsNumber(value))
            {
                _errors.Add(at + ": '" + key + "' must be a number");
                return fallback;
            }
            double number = StoryJson.AsDouble(value);
            if (number < min || number > max)
                _errors.Add(at + ": '" + key + "' must be " + StoryJson.FormatValue(min) + " to " + StoryJson.FormatValue(max));
            return number;
        }
    }
}
