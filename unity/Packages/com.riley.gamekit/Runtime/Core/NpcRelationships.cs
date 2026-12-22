using System;
using System.Collections.Generic;

namespace GameKit.Core
{
    /// <summary>
    /// One-way feelings between characters, 0 to 100 on each axis. A's trust in B is separate from
    /// B's trust in A, and axes move independently, so high rivalry can sit beside high affection.
    /// </summary>
    public sealed class NpcRelationships
    {
        public static readonly string[] Axes =
        {
            "trust", "affection", "respect", "admiration", "fear", "resentment", "dependency", "intimacy",
            "obligation", "rivalry", "influence", "understanding", "attachment_anxiety", "attachment_avoidance"
        };

        private Dictionary<string, object> _links = new Dictionary<string, object>();

        /// <summary>Value between strangers: 50 for trust and respect, which can go either way, else 0.</summary>
        public static double Neutral(string axis)
        {
            return axis == "trust" || axis == "respect" ? 50.0 : 0.0;
        }

        /// <summary>Distance from neutral: -1 to 1 for trust and respect, 0 to 1 for the rest.</summary>
        public static double Lean(string axis, double value)
        {
            double neutral = Neutral(axis);
            return (value - neutral) / (100.0 - neutral);
        }

        public double Get(string from, string to, string axis)
        {
            CheckAxis(axis);
            object link;
            object value;
            if (_links.TryGetValue(from, out link)
                && ((Dictionary<string, object>)link).TryGetValue(to, out link)
                && ((Dictionary<string, object>)link).TryGetValue(axis, out value))
                return StoryJson.AsDouble(value);
            return Neutral(axis);
        }

        public void Set(string from, string to, string axis, double value)
        {
            CheckAxis(axis);
            Child(Child(_links, from), to)[axis] = Math.Max(0.0, Math.Min(100.0, value));
        }

        /// <summary>Changes one axis, stopping at 0 and 100. Returns how much it really moved.</summary>
        public double Adjust(string from, string to, string axis, double amount)
        {
            double before = Get(from, to, axis);
            Set(from, to, axis, before + amount);
            return Get(from, to, axis) - before;
        }

        public Dictionary<string, object> Snapshot()
        {
            return (Dictionary<string, object>)StoryJson.DeepCopy(_links);
        }

        public void Restore(Dictionary<string, object> data)
        {
            _links = (Dictionary<string, object>)StoryJson.DeepCopy(data);
        }

        private static void CheckAxis(string axis)
        {
            if (Array.IndexOf(Axes, axis) < 0)
                throw new ArgumentException("unknown relationship axis '" + axis + "'");
        }

        private static Dictionary<string, object> Child(Dictionary<string, object> parent, string key)
        {
            object child;
            if (!parent.TryGetValue(key, out child))
            {
                child = new Dictionary<string, object>();
                parent[key] = child;
            }
            return (Dictionary<string, object>)child;
        }
    }
}
