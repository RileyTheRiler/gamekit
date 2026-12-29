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

        private const string CheckInPrefix = "checkin:";
        private const string TopicPrefix = "topic:";

        public bool HasCheckedIn(string a, string b)
        {
            if (string.IsNullOrEmpty(a) || string.IsNullOrEmpty(b) || a == b)
                return false;
            var note = Recall(a, CheckInPrefix + b);
            return note.Count > 0 && StoryJson.AsLong(note["visit"]) == Visit;
        }

        public bool LearnTopic(string who, string topic)
        {
            if (string.IsNullOrEmpty(who) || string.IsNullOrEmpty(topic))
                return false;
            return Remember(who, TopicPrefix + topic);
        }

        public bool KnowsTopic(string who, string topic)
        {
            if (string.IsNullOrEmpty(who) || string.IsNullOrEmpty(topic))
                return false;
            return Recall(who, TopicPrefix + topic).Count > 0;
        }

        public List<string> Topics(string who)
        {
            var result = new List<string>();
            if (string.IsNullOrEmpty(who)) return result;
            object pObj;
            if (!_people.TryGetValue(who, out pObj)) return result;
            var notes = pObj as Dictionary<string, object>;
            if (notes == null) return result;
            foreach (var kv in notes)
            {
                if (kv.Key.StartsWith(TopicPrefix, StringComparison.Ordinal))
                    result.Add(kv.Key.Substring(TopicPrefix.Length));
            }
            result.Sort(StringComparer.Ordinal);
            return result;
        }

        /// <summary>
        /// Organic once-per-visit check-in between two characters: records the meeting for both,
        /// shares any known topics between them, and optionally introduces a new topic.
        /// Returns true if a fresh check-in occurred this visit, false if they already checked in.
        /// </summary>
        public bool TryCheckIn(string a, string b, string topic = null)
        {
            if (string.IsNullOrEmpty(a) || string.IsNullOrEmpty(b) || a == b)
                return false;
            if (HasCheckedIn(a, b))
                return false;

            Remember(a, CheckInPrefix + b);
            Remember(b, CheckInPrefix + a);

            var aTopics = Topics(a);
            var bTopics = Topics(b);
            for (int i = 0; i < aTopics.Count; i++)
                LearnTopic(b, aTopics[i]);
            for (int i = 0; i < bTopics.Count; i++)
                LearnTopic(a, bTopics[i]);

            if (!string.IsNullOrEmpty(topic))
            {
                LearnTopic(a, topic);
                LearnTopic(b, topic);
            }
            return true;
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
            int visit = (int)StoryJson.AsLong(SaveData.Number(data, "visit"));
            string place = SaveData.Text(data, "place");
            var people = SaveData.Map(data, "people");
            var ties = SaveData.Map(data, "ties");

            Visit = visit;
            Place = place;
            _people = (Dictionary<string, object>)StoryJson.DeepCopy(people);
            _ties = (Dictionary<string, object>)StoryJson.DeepCopy(ties);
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
