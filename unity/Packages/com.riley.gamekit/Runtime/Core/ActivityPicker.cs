using System;
using System.Collections.Generic;

namespace GameKit.Core
{
    /// <summary>
    /// Local, seeded ambient activity selector using Mulberry32 for deterministic replay.
    /// </summary>
    public sealed class ActivityPicker
    {
        private readonly Mulberry32 _rng;
        public double Now { get; private set; }
        public Dictionary<string, object> Facts { get; set; }

        private Dictionary<string, double> _events = new Dictionary<string, double>();
        private Dictionary<string, Dictionary<string, double>> _readyAt = new Dictionary<string, Dictionary<string, double>>();
        private Dictionary<string, string> _last = new Dictionary<string, string>();

        public ActivityPicker(long initialSeed = -1)
        {
            long seed = initialSeed < 0 ? DateTime.UtcNow.Ticks : initialSeed;
            _rng = new Mulberry32(seed);
            Facts = new Dictionary<string, object>();
        }

        public void Advance(double seconds)
        {
            Now += Math.Max(0.0, seconds);
            var expired = new List<string>();
            foreach (var kv in _events)
            {
                if (kv.Value <= Now) expired.Add(kv.Key);
            }
            for (int i = 0; i < expired.Count; i++)
                _events.Remove(expired[i]);
        }

        public void NotifyEvent(string key, double lifetime = 6.0)
        {
            if (lifetime > 0.0)
                _events[key] = Now + lifetime;
        }

        public bool RequiresMet(Dictionary<string, object> required)
        {
            if (required == null) return true;
            foreach (var kv in required)
            {
                object val;
                if (!Facts.TryGetValue(kv.Key, out val) || !StoryJson.DeepEquals(val, kv.Value))
                    return false;
            }
            return true;
        }

        public Dictionary<string, object> Choose(string channel, IList<Dictionary<string, object>> options)
        {
            var eligible = new List<Dictionary<string, object>>();
            double bestPriority = double.NegativeInfinity;

            Dictionary<string, double> timers;
            if (!_readyAt.TryGetValue(channel, out timers))
            {
                timers = new Dictionary<string, double>();
                _readyAt[channel] = timers;
            }

            for (int i = 0; i < options.Count; i++)
            {
                var item = options[i];
                string id = StoryJson.FormatValue(item["id"]);
                double ready;
                if (timers.TryGetValue(id, out ready) && ready > Now)
                    continue;
                object wObj;
                double weight = item.TryGetValue("weight", out wObj) ? StoryJson.AsDouble(wObj, 1.0) : 1.0;
                if (weight <= 0.0)
                    continue;
                object evObj;
                if (item.TryGetValue("event", out evObj))
                {
                    string evName = StoryJson.FormatValue(evObj);
                    if (!_events.ContainsKey(evName)) continue;
                }
                object whenObj;
                if (item.TryGetValue("when", out whenObj))
                {
                    var req = whenObj as Dictionary<string, object>;
                    if (req != null && !RequiresMet(req)) continue;
                }
                object pObj;
                double rank = item.TryGetValue("priority", out pObj) ? StoryJson.AsDouble(pObj, 0.0) : 0.0;
                if (rank > bestPriority)
                {
                    eligible.Clear();
                    bestPriority = rank;
                }
                if (rank == bestPriority)
                    eligible.Add(item);
            }

            if (eligible.Count == 0)
                return new Dictionary<string, object>();

            string previous;
            if (eligible.Count > 1 && _last.TryGetValue(channel, out previous))
            {
                var fresh = new List<Dictionary<string, object>>();
                for (int i = 0; i < eligible.Count; i++)
                {
                    if (StoryJson.FormatValue(eligible[i]["id"]) != previous)
                        fresh.Add(eligible[i]);
                }
                if (fresh.Count > 0) eligible = fresh;
            }

            double totalWeight = 0.0;
            for (int i = 0; i < eligible.Count; i++)
            {
                object wObj;
                totalWeight += eligible[i].TryGetValue("weight", out wObj) ? StoryJson.AsDouble(wObj, 1.0) : 1.0;
            }

            double roll = _rng.Next() * totalWeight;
            double acc = 0.0;
            var result = eligible[eligible.Count - 1];
            for (int i = 0; i < eligible.Count; i++)
            {
                object wObj;
                acc += eligible[i].TryGetValue("weight", out wObj) ? StoryJson.AsDouble(wObj, 1.0) : 1.0;
                if (roll < acc)
                {
                    result = eligible[i];
                    break;
                }
            }

            string chosenId = StoryJson.FormatValue(result["id"]);
            _last[channel] = chosenId;
            object cdObj;
            double cooldown = result.TryGetValue("cooldown", out cdObj) ? StoryJson.AsDouble(cdObj, 0.0) : 0.0;
            timers[chosenId] = Now + Math.Max(0.0, cooldown);
            object consumedEv;
            if (result.TryGetValue("event", out consumedEv))
                _events.Remove(StoryJson.FormatValue(consumedEv));

            return result;
        }

        /// <summary>Everything needed to carry on after a load, except Facts, which the game sets.</summary>
        public Dictionary<string, object> Snapshot()
        {
            var events = new Dictionary<string, object>();
            foreach (var kv in _events) events[kv.Key] = kv.Value;
            var readyAt = new Dictionary<string, object>();
            foreach (var channel in _readyAt)
            {
                var timers = new Dictionary<string, object>();
                foreach (var kv in channel.Value) timers[kv.Key] = kv.Value;
                readyAt[channel.Key] = timers;
            }
            var last = new Dictionary<string, object>();
            foreach (var kv in _last) last[kv.Key] = kv.Value;
            return new Dictionary<string, object>
            {
                { "rng", (long)_rng.State }, { "now", Now }, { "events", events }, { "ready_at", readyAt }, { "last", last }
            };
        }

        public void Restore(Dictionary<string, object> data)
        {
            uint rng = (uint)StoryJson.AsLong(SaveData.Number(data, "rng"));
            double now = StoryJson.AsDouble(SaveData.Number(data, "now"));
            var events = Times(SaveData.Map(data, "events"));
            var readyAt = new Dictionary<string, Dictionary<string, double>>();
            var channels = SaveData.Map(data, "ready_at");
            foreach (var channel in channels.Keys)
                readyAt[channel] = Times(SaveData.Map(channels, channel));
            var last = new Dictionary<string, string>();
            var lastIds = SaveData.Map(data, "last");
            foreach (var channel in lastIds.Keys)
                last[channel] = SaveData.Text(lastIds, channel);

            _rng.State = rng;
            Now = now;
            _events = events;
            _readyAt = readyAt;
            _last = last;
        }

        private static Dictionary<string, double> Times(Dictionary<string, object> data)
        {
            var times = new Dictionary<string, double>();
            foreach (var key in data.Keys)
                times[key] = StoryJson.AsDouble(SaveData.Number(data, key));
            return times;
        }
    }
}
