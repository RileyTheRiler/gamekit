using System;
using System.Collections.Generic;

namespace GameKit.Core
{
    /// <summary>Something that happened in the game world, and who can know about it.</summary>
    public sealed class SimEvent
    {
        public string Type = "";
        public string Actor = "";
        public string Target = "";
        /// <summary>"public" or "private".</summary>
        public string Audience = "private";
        /// <summary>0 to 1; scales how strongly feelings and relationships move.</summary>
        public double Intensity = 1.0;
        /// <summary>Characters who saw it without being its target.</summary>
        public List<string> Witnesses = new List<string>();
        /// <summary>Characters who only heard about it.</summary>
        public List<string> ToldTo = new List<string>();
        /// <summary>What anyone who perceives the event can tell.</summary>
        public Dictionary<string, object> Facts = new Dictionary<string, object>();
        /// <summary>True things no NPC can perceive. They never reach an NPC's rules.</summary>
        public Dictionary<string, object> HiddenFacts = new Dictionary<string, object>();
        /// <summary>Which original event this one follows from.</summary>
        internal long Chain;

        /// <summary>"target", "witness", "told", or "" when this character can't know of the event.</summary>
        public string RoleOf(string who)
        {
            if (who == Actor) return "";
            if (who == Target) return "target";
            if (Witnesses.Contains(who)) return "witness";
            return ToldTo.Contains(who) ? "told" : "";
        }

        internal Dictionary<string, object> ToData()
        {
            return new Dictionary<string, object>
            {
                { "type", Type }, { "actor", Actor }, { "target", Target }, { "audience", Audience },
                { "intensity", Intensity },
                { "witnesses", new List<object>(Witnesses.ToArray()) },
                { "told_to", new List<object>(ToldTo.ToArray()) },
                { "facts", StoryJson.DeepCopy(Facts) }, { "hidden_facts", StoryJson.DeepCopy(HiddenFacts) },
                { "chain", Chain }
            };
        }

        internal static SimEvent FromData(Dictionary<string, object> data)
        {
            object chain;
            data.TryGetValue("chain", out chain); // saves from before chain limits have none
            return new SimEvent
            {
                Chain = StoryJson.AsLong(chain),
                Type = (string)data["type"],
                Actor = (string)data["actor"],
                Target = (string)data["target"],
                Audience = (string)data["audience"],
                Intensity = StoryJson.AsDouble(data["intensity"]),
                Witnesses = ((List<object>)data["witnesses"]).ConvertAll(o => (string)o),
                ToldTo = ((List<object>)data["told_to"]).ConvertAll(o => (string)o),
                Facts = (Dictionary<string, object>)StoryJson.DeepCopy(data["facts"]),
                HiddenFacts = (Dictionary<string, object>)StoryJson.DeepCopy(data["hidden_facts"])
            };
        }
    }

    /// <summary>What the simulation reports. Presentation code listens to these and never changes the sim.</summary>
    public sealed class NpcEvent
    {
        /// <summary>data: event, role.</summary>
        public const string Perceived = "npc_perceived";
        /// <summary>data: event, axis, from, to.</summary>
        public const string RelationshipChanged = "npc_relationship_changed";
        /// <summary>data: rule, appraisal, motive.</summary>
        public const string Appraised = "npc_appraised";
        /// <summary>data: stress, energy, emotions.</summary>
        public const string StateChanged = "npc_state_changed";
        /// <summary>data: action, rule, motive, visible, chance, options, blocked.</summary>
        public const string Acted = "npc_acted";
        /// <summary>The NPC wanted to respond but every action was blocked. data: blocked.</summary>
        public const string Held = "npc_held";

        public int Tick;
        public string Type = "";
        public string Npc = "";
        /// <summary>The character whose action the NPC is reacting to.</summary>
        public string Other = "";
        public Dictionary<string, object> Data = new Dictionary<string, object>();

        public override string ToString()
        {
            return StoryJson.Stringify(new Dictionary<string, object>
            {
                { "tick", (long)Tick }, { "type", Type }, { "npc", Npc }, { "other", Other }, { "data", Data }
            });
        }
    }

    /// <summary>An NPC's changing state. The profile it came from never changes.</summary>
    public sealed class NpcMind
    {
        public NpcProfile Profile { get; private set; }
        public double Stress;
        public double Energy;
        public string CurrentGoal = "";
        public Dictionary<string, double> Emotions { get; private set; }
        internal Dictionary<string, object> Memory = new Dictionary<string, object>();

        internal NpcMind(NpcProfile profile)
        {
            Profile = profile;
            Stress = profile.Stress;
            Energy = profile.Energy;
            Emotions = new Dictionary<string, double>(profile.Emotions);
        }

        public double Feels(string emotion)
        {
            double value;
            return Emotions.TryGetValue(emotion, out value) ? value : 0.0;
        }

        /// <summary>How many times this NPC has perceived this kind of event from this character.</summary>
        public long Times(string who, string type)
        {
            object seen;
            object count;
            return Memory.TryGetValue(who, out seen)
                && ((Dictionary<string, object>)seen).TryGetValue(type, out count) ? StoryJson.AsLong(count) : 0;
        }

        internal void Remember(string who, string type)
        {
            object seen;
            if (!Memory.TryGetValue(who, out seen))
            {
                seen = new Dictionary<string, object>();
                Memory[who] = seen;
            }
            ((Dictionary<string, object>)seen)[type] = Times(who, type) + 1;
        }

        internal void Recover()
        {
            double share = Profile.Recovery;
            Stress += (Profile.Stress - Stress) * share;
            Energy += (Profile.Energy - Energy) * share;
            foreach (var name in new List<string>(Emotions.Keys))
            {
                double baseline;
                Profile.Emotions.TryGetValue(name, out baseline);
                Emotions[name] += (baseline - Emotions[name]) * share;
            }
        }

        internal void Feel(NpcRule rule, double intensity)
        {
            // Emotional characters (10) react three times as strongly as unemotional ones (0).
            double scale = intensity * (0.5 + Profile.Traits["emotionality"] / 10.0);
            Stress = Clamp(Stress + rule.Stress * scale, 100.0);
            foreach (var kv in rule.Emotions)
                Emotions[kv.Key] = Clamp(Feels(kv.Key) + kv.Value * scale, 1.0);
        }

        internal Dictionary<string, object> StateData()
        {
            var emotions = new Dictionary<string, object>();
            foreach (var kv in Emotions) emotions[kv.Key] = kv.Value;
            return new Dictionary<string, object>
            {
                { "stress", Stress }, { "energy", Energy }, { "emotions", emotions }
            };
        }

        internal Dictionary<string, object> Snapshot()
        {
            var data = StateData();
            data["profile"] = Profile.Id;
            data["goal"] = CurrentGoal;
            data["memory"] = StoryJson.DeepCopy(Memory);
            return data;
        }

        internal void Restore(Dictionary<string, object> data)
        {
            Stress = StoryJson.AsDouble(SaveData.Number(data, "stress"));
            Energy = StoryJson.AsDouble(SaveData.Number(data, "energy"));
            CurrentGoal = SaveData.Text(data, "goal");
            Memory = (Dictionary<string, object>)StoryJson.DeepCopy(SaveData.Map(data, "memory"));
            var emotions = SaveData.Map(data, "emotions");
            Emotions = new Dictionary<string, double>();
            foreach (var name in emotions.Keys)
                Emotions[name] = StoryJson.AsDouble(SaveData.Number(emotions, name));
        }

        private static double Clamp(double value, double max)
        {
            return Math.Max(0.0, Math.Min(max, value));
        }
    }

    /// <summary>
    /// Runs NPC personalities in discrete ticks. Events raised before a Step are handled in that Step;
    /// what an NPC does becomes an event that others can perceive in the next one. The same library,
    /// seed and events always give the same result.
    /// </summary>
    public sealed class NpcSim
    {
        public int Tick { get; private set; }
        public NpcRelationships Relationships { get; private set; }
        /// <summary>Conditions that failed while running. Empty in a healthy game.</summary>
        public List<string> Errors { get; private set; }
        public event Action<NpcEvent> Emitted;
        /// <summary>The game's own check that an NPC (first) can do an action (second) right now.</summary>
        public Func<string, string, bool> CanAct;

        /// <summary>
        /// How many visible actions one NPC can take in the chain of reactions that one raised event sets
        /// off. Without it, NPCs who answer each other never stop, and groups multiply. 0 means no limit.
        /// </summary>
        public int MaxActionsPerChain = 3;

        private readonly NpcLibrary _library;
        private readonly Mulberry32 _rng;
        private long _lastChain;
        // Chain id -> NPC id -> visible actions so far. Holds only chains that can still go on.
        private Dictionary<string, object> _chains = new Dictionary<string, object>();
        private List<NpcMind> _minds = new List<NpcMind>();
        private List<SimEvent> _queue = new List<SimEvent>();

        public NpcSim(NpcLibrary library, long seed)
        {
            _library = library;
            _rng = new Mulberry32(seed);
            Relationships = new NpcRelationships();
            Errors = new List<string>();
        }

        public NpcMind Add(string profileId)
        {
            return AddTo(_minds, profileId);
        }

        private NpcMind AddTo(List<NpcMind> minds, string profileId)
        {
            NpcProfile profile;
            if (!_library.Profiles.TryGetValue(profileId, out profile))
                throw new ArgumentException("unknown profile '" + profileId + "'");
            if (minds.Exists(m => m.Profile.Id == profileId))
                throw new ArgumentException("'" + profileId + "' is already in the simulation");
            var mind = new NpcMind(profile);
            minds.Add(mind);
            return mind;
        }

        public NpcMind Mind(string id)
        {
            return _minds.Find(m => m.Profile.Id == id);
        }

        /// <summary>Queues something that happened. It starts a new chain of reactions.</summary>
        public void Raise(SimEvent e)
        {
            _lastChain += 1;
            e.Chain = _lastChain;
            _queue.Add(e);
        }

        public void Step()
        {
            Tick += 1;
            var events = _queue;
            _queue = new List<SimEvent>();
            for (int m = 0; m < _minds.Count; m++)
                _minds[m].Recover();
            for (int i = 0; i < events.Count; i++)
                for (int m = 0; m < _minds.Count; m++)
                    React(_minds[m], events[i]);
            ForgetFinishedChains();
        }

        private void ForgetFinishedChains()
        {
            var live = new Dictionary<string, object>();
            for (int i = 0; i < _queue.Count; i++)
            {
                object actions;
                string chain = StoryJson.FormatValue(_queue[i].Chain);
                if (_chains.TryGetValue(chain, out actions)) live[chain] = actions;
            }
            _chains = live;
        }

        private long ChainActions(SimEvent e, string npc)
        {
            object actions;
            object count;
            return _chains.TryGetValue(StoryJson.FormatValue(e.Chain), out actions)
                && ((Dictionary<string, object>)actions).TryGetValue(npc, out count) ? StoryJson.AsLong(count) : 0;
        }

        private void CountChainAction(SimEvent e, string npc)
        {
            string chain = StoryJson.FormatValue(e.Chain);
            object actions;
            if (!_chains.TryGetValue(chain, out actions))
            {
                actions = new Dictionary<string, object>();
                _chains[chain] = actions;
            }
            ((Dictionary<string, object>)actions)[npc] = ChainActions(e, npc) + 1;
        }

        public Dictionary<string, object> Snapshot()
        {
            // A list, because NPCs take their turns in the order they were added.
            var minds = new List<object>();
            for (int i = 0; i < _minds.Count; i++)
                minds.Add(_minds[i].Snapshot());
            var queue = new List<object>();
            for (int i = 0; i < _queue.Count; i++)
                queue.Add(_queue[i].ToData());
            return new Dictionary<string, object>
            {
                { "tick", (long)Tick }, { "rng", (long)_rng.State }, { "minds", minds },
                { "relationships", Relationships.Snapshot() }, { "queue", queue },
                { "last_chain", _lastChain }, { "chains", StoryJson.DeepCopy(_chains) }
            };
        }

        /// <summary>
        /// Loads a snapshot, replacing every NPC in the simulation. Throws and changes nothing when the
        /// snapshot is damaged or names a profile the library no longer has.
        /// </summary>
        public void Restore(Dictionary<string, object> data)
        {
            int tick = (int)StoryJson.AsLong(SaveData.Number(data, "tick"));
            uint rng = (uint)StoryJson.AsLong(SaveData.Number(data, "rng"));
            var minds = new List<NpcMind>();
            foreach (Dictionary<string, object> mind in SaveData.List(data, "minds"))
                AddTo(minds, SaveData.Text(mind, "profile")).Restore(mind);
            var relationships = SaveData.Map(data, "relationships");
            var queue = SaveData.List(data, "queue").ConvertAll(o => SimEvent.FromData((Dictionary<string, object>)o));
            // Saves from before chain limits have neither key.
            long lastChain = data.ContainsKey("last_chain") ? StoryJson.AsLong(SaveData.Number(data, "last_chain")) : 0;
            var chains = data.ContainsKey("chains")
                ? (Dictionary<string, object>)StoryJson.DeepCopy(SaveData.Map(data, "chains")) : new Dictionary<string, object>();

            Tick = tick;
            _rng.State = rng;
            _minds = minds;
            Relationships.Restore(relationships);
            _queue = queue;
            _lastChain = lastChain;
            _chains = chains;
        }

        private void React(NpcMind mind, SimEvent e)
        {
            string id = mind.Profile.Id;
            string role = e.RoleOf(id);
            if (!mind.Profile.Perceives.Contains(role)) return;
            Emit(NpcEvent.Perceived, id, e.Actor, new Dictionary<string, object> { { "event", e.Type }, { "role", role } });

            var context = new NpcContext(_library, mind, Relationships, e, role);
            UpdateRelationships(mind, e, role, context);

            var matched = new List<NpcRule>();
            for (int i = 0; i < mind.Profile.Rules.Count; i++)
            {
                var rule = mind.Profile.Rules[i];
                if (rule.Trigger == e.Type && rule.Roles.Contains(role) && Holds(rule.When, context, "rule '" + rule.Id + "'"))
                    matched.Add(rule);
            }
            mind.Remember(e.Actor, e.Type);
            if (matched.Count == 0) return;

            for (int i = 0; i < matched.Count; i++)
            {
                mind.Feel(matched[i], e.Intensity);
                Emit(NpcEvent.Appraised, id, e.Actor, new Dictionary<string, object>
                {
                    { "rule", matched[i].Id }, { "appraisal", matched[i].Appraisal }, { "motive", matched[i].Motive }
                });
            }
            Act(mind, e, matched);
            Emit(NpcEvent.StateChanged, id, e.Actor, mind.StateData());
        }

        private void UpdateRelationships(NpcMind mind, SimEvent e, string role, NpcContext context)
        {
            if (e.Actor == "") return;
            string id = mind.Profile.Id;

            // Every condition is checked before anything moves, so rule order can't change the result.
            var active = _library.RelationRules.FindAll(
                r => r.Event == e.Type && Holds(r.When, context, "relationship rule for '" + e.Type + "'"));
            for (int i = 0; i < active.Count; i++)
            {
                double scale = e.Intensity * (role == "target" ? 1.0 : active[i].BystanderScale);
                foreach (var kv in active[i].Change)
                {
                    double moved = Relationships.Adjust(id, e.Actor, kv.Key, kv.Value * scale);
                    if (moved == 0.0) continue;
                    double now = Relationships.Get(id, e.Actor, kv.Key);
                    Emit(NpcEvent.RelationshipChanged, id, e.Actor, new Dictionary<string, object>
                    {
                        { "event", e.Type }, { "axis", kv.Key }, { "from", now - moved }, { "to", now }
                    });
                }
            }
        }

        private bool Holds(StoryExpression when, NpcContext context, string at)
        {
            if (when == null) return true;
            object result;
            string error;
            if (when.TryEvaluate(context, out result, out error)) return context.IsTruthy(result);
            Errors.Add("tick " + Tick + ", " + at + ": " + error);
            return false;
        }

        private sealed class Option
        {
            public NpcStrategy Strategy;
            public NpcRule Rule;
            public double Score;
            public double Chance;
        }

        private void Act(NpcMind mind, SimEvent e, List<NpcRule> rules)
        {
            var options = new List<Option>();
            var blocked = new Dictionary<string, object>();
            for (int i = 0; i < rules.Count; i++)
            {
                for (int s = 0; s < rules[i].Strategies.Count; s++)
                {
                    var strategy = rules[i].Strategies[s];
                    string reason = WhyBlocked(mind, strategy, e);
                    if (reason != null)
                    {
                        blocked[strategy.Action] = reason;
                        continue;
                    }
                    var option = new Option { Strategy = strategy, Rule = rules[i] };
                    option.Score = Score(mind, e.Actor, option);
                    // Two rules can suggest the same action; only its best reason counts.
                    int same = options.FindIndex(o => o.Strategy.Action == strategy.Action);
                    if (same < 0) options.Add(option);
                    else if (option.Score > options[same].Score) options[same] = option;
                }
            }
            for (int i = 0; i < options.Count; i++)
                blocked.Remove(options[i].Strategy.Action);

            if (options.Count == 0)
            {
                Emit(NpcEvent.Held, mind.Profile.Id, e.Actor, new Dictionary<string, object> { { "blocked", blocked } });
                return;
            }

            var chosen = Pick(options, mind.Profile.Variety);
            mind.Energy = Math.Max(0.0, mind.Energy - chosen.Strategy.Energy);
            mind.CurrentGoal = chosen.Rule.Motive;

            var chances = new Dictionary<string, object>();
            for (int i = 0; i < options.Count; i++)
                chances[options[i].Strategy.Action] = options[i].Chance;
            Emit(NpcEvent.Acted, mind.Profile.Id, e.Actor, new Dictionary<string, object>
            {
                { "action", chosen.Strategy.Action }, { "rule", chosen.Rule.Id }, { "motive", chosen.Rule.Motive },
                { "visible", chosen.Strategy.Visible }, { "chance", chosen.Chance },
                { "options", chances }, { "blocked", blocked }
            });
            if (chosen.Strategy.Visible)
            {
                CountChainAction(e, mind.Profile.Id);
                _queue.Add(ActionEvent(mind.Profile.Id, chosen.Strategy.Action, e));
            }
        }

        private string WhyBlocked(NpcMind mind, NpcStrategy strategy, SimEvent e)
        {
            if (mind.Profile.Never.Contains(strategy.Action)) return "never";
            if (mind.Energy < strategy.Energy) return "energy";
            if (CanAct != null && !CanAct(mind.Profile.Id, strategy.Action)) return "not possible";
            if (strategy.Visible && MaxActionsPerChain > 0 && ChainActions(e, mind.Profile.Id) >= MaxActionsPerChain)
                return "chain limit";
            return null;
        }

        private double Score(NpcMind mind, string other, Option option)
        {
            var s = option.Strategy;
            double goal;
            mind.Profile.Goals.TryGetValue(option.Rule.Motive, out goal);
            double score = s.Base + goal;
            foreach (var kv in s.Traits)
                score += kv.Value * (mind.Profile.Traits[kv.Key] - 5.0) / 5.0;
            foreach (var kv in s.Goals)
            {
                double importance;
                if (mind.Profile.Goals.TryGetValue(kv.Key, out importance)) score += kv.Value * importance;
            }
            foreach (var kv in s.Beliefs)
            {
                double strength;
                if (mind.Profile.Beliefs.TryGetValue(kv.Key, out strength)) score += kv.Value * strength;
            }
            foreach (var kv in s.Relation)
                score += kv.Value * NpcRelationships.Lean(kv.Key, Relationships.Get(mind.Profile.Id, other, kv.Key));
            foreach (var kv in s.State)
            {
                if (kv.Key == "stress") score += kv.Value * mind.Stress / 100.0;
                else if (kv.Key == "energy") score += kv.Value * mind.Energy / 100.0;
                else score += kv.Value * mind.Feels(kv.Key);
            }
            return score;
        }

        /// <summary>Softmax choice. One roll is always used, so changing Variety doesn't shift later rolls.</summary>
        private Option Pick(List<Option> options, double variety)
        {
            double roll = _rng.Next();
            var best = options[0];
            for (int i = 1; i < options.Count; i++)
                if (options[i].Score > best.Score) best = options[i];
            if (variety <= 0.0)
            {
                best.Chance = 1.0;
                return best;
            }

            double total = 0.0;
            for (int i = 0; i < options.Count; i++)
            {
                options[i].Chance = ExpOfNegative((options[i].Score - best.Score) / variety);
                total += options[i].Chance;
            }
            Option chosen = null;
            double sum = 0.0;
            for (int i = 0; i < options.Count; i++)
            {
                options[i].Chance /= total;
                sum += options[i].Chance;
                if (chosen == null && roll < sum) chosen = options[i];
            }
            return chosen ?? best;
        }

        /// <summary>
        /// Approximates e^x for x at or below 0 with plain arithmetic. Math.Exp may round differently
        /// between Unity, .NET and Mono, which could break identical replays.
        /// </summary>
        private static double ExpOfNegative(double x)
        {
            double y = Math.Max(0.0, 1.0 + x / 1024.0);
            for (int i = 0; i < 10; i++) y *= y;
            return y;
        }

        /// <summary>The NPC's action as others perceive it: same setting, aimed back at whoever caused it.</summary>
        private static SimEvent ActionEvent(string npc, string action, SimEvent cause)
        {
            var e = new SimEvent
            {
                Type = action, Actor = npc, Target = cause.Actor, Audience = cause.Audience, Intensity = cause.Intensity,
                Chain = cause.Chain
            };
            var present = new List<string>(cause.Witnesses);
            if (cause.Target != "") present.Add(cause.Target);
            for (int i = 0; i < present.Count; i++)
                if (present[i] != npc && present[i] != cause.Actor) e.Witnesses.Add(present[i]);
            return e;
        }

        private void Emit(string type, string npc, string other, Dictionary<string, object> data)
        {
            var handler = Emitted;
            if (handler != null)
                handler(new NpcEvent { Tick = Tick, Type = type, Npc = npc, Other = other, Data = data });
        }
    }
}
