using System;
using System.Collections.Generic;

namespace GameKit.Core
{
    /// <summary>
    /// Campaign social memory. Stable string IDs only, no scene references.
    /// </summary>
    public sealed class SocialMemory
    {
        public int Visit { get; private set; }
        public string Place { get; private set; }
        private Dictionary<string, object> _people = new Dictionary<string, object>();
        private Dictionary<string, object> _ties = new Dictionary<string, object>();

        public SocialMemory()
        {
            Place = "";
        }

        public void Enter(string location)
        {
            Visit += 1;
            Place = location;
        }

        public bool Remember(string who, string ev)
        {
            var notes = GetOrAdd(_people, who);
            object existingObj;
            if (notes.TryGetValue(ev, out existingObj))
            {
                var existing = existingObj as Dictionary<string, object>;
                if (existing != null && StoryJson.AsLong(existing["visit"]) == Visit)
                    return false;
            }
            long count = 0;
            object prevObj;
            if (notes.TryGetValue(ev, out prevObj))
            {
                var prev = prevObj as Dictionary<string, object>;
                if (prev != null) count = StoryJson.AsLong(prev["count"]);
            }

            notes[ev] = new Dictionary<string, object>
            {
                { "visit", (long)Visit },
                { "place", Place },
                { "count", count + 1 }
            };
            return true;
        }

        public Dictionary<string, object> Recall(string who, string ev)
        {
            object pObj;
            if (!_people.TryGetValue(who, out pObj)) return new Dictionary<string, object>();
            var notes = pObj as Dictionary<string, object>;
            if (notes == null) return new Dictionary<string, object>();
            object evObj;
            if (!notes.TryGetValue(ev, out evObj)) return new Dictionary<string, object>();
            var note = evObj as Dictionary<string, object>;
            if (note == null) return new Dictionary<string, object>();
            return (Dictionary<string, object>)StoryJson.DeepCopy(note);
        }

        public bool Earlier(string who, string ev)
        {
            var note = Recall(who, ev);
            return note.Count > 0 && StoryJson.AsLong(note["visit"]) < Visit;
        }

        public int Affinity(string a, string b)
        {
            object aObj;
            if (!_ties.TryGetValue(a, out aObj)) return 0;
            var links = aObj as Dictionary<string, object>;
            if (links == null) return 0;
            object bObj;
            return links.TryGetValue(b, out bObj) ? (int)StoryJson.AsLong(bObj) : 0;
        }

        public void Adjust(string a, string b, int amount)
        {
            if (a == b) return;
            var links = GetOrAdd(_ties, a);
            int next = Math.Max(-3, Math.Min(3, Affinity(a, b) + amount));
            links[b] = (long)next;
        }

        public Dictionary<string, object> Snapshot()
        {
            return (Dictionary<string, object>)StoryJson.DeepCopy(new Dictionary<string, object>
            {
                { "visit", (long)Visit },
                { "place", Place },
                { "people", _people },
                { "ties", _ties }
            });
        }

        public void Restore(Dictionary<string, object> data)
        {
            Visit = (int)StoryJson.AsLong(data["visit"]);
            Place = StoryJson.FormatValue(data["place"]);
            _people = (Dictionary<string, object>)StoryJson.DeepCopy(data["people"]);
            _ties = (Dictionary<string, object>)StoryJson.DeepCopy(data["ties"]);
        }

        private static Dictionary<string, object> GetOrAdd(Dictionary<string, object> root, string key)
        {
            object obj;
            if (root.TryGetValue(key, out obj))
            {
                var d = obj as Dictionary<string, object>;
                if (d != null) return d;
            }
            var created = new Dictionary<string, object>();
            root[key] = created;
            return created;
        }
    }
}
