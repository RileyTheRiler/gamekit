using System;
using System.Collections.Generic;

namespace GameKit.Core
{
    /// <summary>A test situation. "$npc" in its events stands for whichever NPC is being tested.</summary>
    public sealed class NpcScenario
    {
        public string Id = "";
        public string Category = "";
        public string Situation = "";
        public string Constraint = "";
        public string Tension = "";
        /// <summary>Extra ticks to run after the last event.</summary>
        public int SettleTicks = 1;
        /// <summary>Actions possible in this situation; empty means all.</summary>
        public List<string> Allowed = new List<string>();
        internal double Stress = -1.0;
        internal Dictionary<string, Dictionary<string, double>> Relationships = new Dictionary<string, Dictionary<string, double>>();
        internal List<KeyValuePair<int, SimEvent>> Events = new List<KeyValuePair<int, SimEvent>>();
    }

    public sealed class NpcScenarioRun
    {
        public long Seed;
        /// <summary>What the NPC did, in order. "(held)" marks a response that was fully blocked.</summary>
        public List<string> Actions = new List<string>();
        public List<NpcEvent> Events = new List<NpcEvent>();
        public List<string> Errors = new List<string>();
        public NpcSim Sim;
    }

    public sealed class NpcScenarioReport
    {
        public int Runs;
        /// <summary>First action to number of runs. "(none)" means the NPC never responded.</summary>
        public Dictionary<string, int> FirstActions = new Dictionary<string, int>();
        public List<string> Errors = new List<string>();

        public double Share(string action)
        {
            int count;
            FirstActions.TryGetValue(action, out count);
            return Runs == 0 ? 0.0 : (double)count / Runs;
        }
    }

    /// <summary>Plays written situations against any NPC, once or over many seeds, without a game engine.</summary>
    public sealed class NpcScenarioLab
    {
        public const string Subject = "$npc";

        public List<NpcScenario> Scenarios { get; private set; }
        private readonly NpcLibrary _library;

        private NpcScenarioLab(NpcLibrary library)
        {
            _library = library;
            Scenarios = new List<NpcScenario>();
        }

        public static bool TryLoad(NpcLibrary library, string json, out NpcScenarioLab lab, out List<string> errors)
        {
            lab = new NpcScenarioLab(library);
            errors = new List<string>();
            object parsed;
            string error;
            if (!StoryJson.TryParse(json, out parsed, out error))
            {
                errors.Add("invalid JSON: " + error);
                return false;
            }
            var root = parsed as Dictionary<string, object>;
            if (root == null)
            {
                errors.Add("top level must be an object");
                return false;
            }
            var reader = new NpcJson(errors);
            reader.OnlyKeys(root, "scenario file", "scenarios");
            var items = reader.Objects(root, "scenarios", "scenario file");
            for (int i = 0; i < items.Count; i++)
            {
                var scenario = lab.Read(reader, items[i], i, errors);
                if (lab.Scenarios.Exists(s => s.Id == scenario.Id))
                    errors.Add("duplicate scenario id '" + scenario.Id + "'");
                lab.Scenarios.Add(scenario);
            }
            return errors.Count == 0;
        }

        public NpcScenario Find(string id)
        {
            var found = Scenarios.Find(s => s.Id == id);
            if (found == null) throw new ArgumentException("unknown scenario '" + id + "'");
            return found;
        }

        public NpcScenarioRun Run(string scenarioId, string npc, long seed)
        {
            var scenario = Find(scenarioId);
            var run = new NpcScenarioRun { Seed = seed };
            var sim = new NpcSim(_library, seed);
            run.Sim = sim;
            var mind = sim.Add(npc);
            if (scenario.Stress >= 0.0) mind.Stress = scenario.Stress;
            foreach (var other in scenario.Relationships)
                foreach (var axis in other.Value)
                    sim.Relationships.Set(npc, other.Key, axis.Key, axis.Value);
            if (scenario.Allowed.Count > 0)
                sim.CanAct = (who, action) => scenario.Allowed.Contains(action);
            sim.Emitted += e =>
            {
                run.Events.Add(e);
                if (e.Type == NpcEvent.Acted) run.Actions.Add((string)e.Data["action"]);
                else if (e.Type == NpcEvent.Held) run.Actions.Add("(held)");
            };

            int last = 0;
            for (int i = 0; i < scenario.Events.Count; i++)
                last = Math.Max(last, scenario.Events[i].Key);
            for (int tick = 1; tick <= last + scenario.SettleTicks; tick++)
            {
                for (int i = 0; i < scenario.Events.Count; i++)
                    if (scenario.Events[i].Key == tick) sim.Raise(ForSubject(scenario.Events[i].Value, npc));
                sim.Step();
            }
            run.Errors.AddRange(sim.Errors);
            return run;
        }

        /// <summary>Runs seeds 1 to runs and counts what the NPC did first.</summary>
        public NpcScenarioReport RunMany(string scenarioId, string npc, int runs)
        {
            var report = new NpcScenarioReport { Runs = runs };
            for (int seed = 1; seed <= runs; seed++)
            {
                var run = Run(scenarioId, npc, seed);
                string first = run.Actions.Count > 0 ? run.Actions[0] : "(none)";
                int count;
                report.FirstActions.TryGetValue(first, out count);
                report.FirstActions[first] = count + 1;
                for (int i = 0; i < run.Errors.Count; i++)
                    report.Errors.Add("seed " + seed + ": " + run.Errors[i]);
            }
            return report;
        }

        private NpcScenario Read(NpcJson r, Dictionary<string, object> data, int index, List<string> errors)
        {
            var s = new NpcScenario();
            s.Id = r.Text(data, "id", "scenarios[" + index + "]", true);
            string at = "scenario '" + s.Id + "'";
            r.OnlyKeys(data, at, "id", "category", "situation", "constraint", "tension", "stress",
                "settle_ticks", "allowed", "relationships", "events");
            s.Category = r.Text(data, "category", at, true);
            s.Situation = r.Text(data, "situation", at, true);
            s.Constraint = r.Text(data, "constraint", at, false);
            s.Tension = r.Text(data, "tension", at, false);
            s.Stress = r.Number(data, "stress", at, -1.0, 0.0, 100.0);
            s.SettleTicks = (int)r.Number(data, "settle_ticks", at, 1.0, 0.0, 1000.0);
            s.Allowed = r.Texts(data, "allowed", at, null);
            for (int i = 0; i < s.Allowed.Count; i++)
                if (!_library.KnowsAction(s.Allowed[i]))
                    errors.Add(at + ": allows unknown action '" + s.Allowed[i] + "'");
            var links = r.Map(data, "relationships", at);
            foreach (var other in links.Keys)
                s.Relationships[other] = r.Numbers(links, other, at, 0.0, 100.0, NpcRelationships.Axes);
            var events = r.Objects(data, "events", at);
            if (events.Count == 0) errors.Add(at + ": needs at least one event");
            for (int i = 0; i < events.Count; i++)
            {
                string eventAt = at + " events[" + i + "]";
                int tick = (int)r.Number(events[i], "tick", eventAt, 1.0, 1.0, 100000.0);
                s.Events.Add(new KeyValuePair<int, SimEvent>(tick, ReadEvent(r, events[i], eventAt, errors)));
            }
            return s;
        }

        private SimEvent ReadEvent(NpcJson r, Dictionary<string, object> data, string at, List<string> errors)
        {
            r.OnlyKeys(data, at, "tick", "type", "actor", "target", "audience", "intensity", "witnesses",
                "told_to", "facts", "hidden_facts");
            var e = new SimEvent();
            e.Type = r.Text(data, "type", at, true);
            if (e.Type != "" && !_library.KnowsEvent(e.Type))
                errors.Add(at + ": no rule reacts to '" + e.Type + "'");
            e.Actor = r.Text(data, "actor", at, false);
            if (data.ContainsKey("audience")) e.Audience = r.Text(data, "audience", at, false);
            if (e.Audience != "public" && e.Audience != "private")
                errors.Add(at + ": audience must be 'public' or 'private'");
            e.Intensity = r.Number(data, "intensity", at, 1.0, 0.0, 1.0);
            e.Witnesses = r.Texts(data, "witnesses", at, null);
            e.ToldTo = r.Texts(data, "told_to", at, null);
            e.Target = r.Text(data, "target", at, false);
            // Aimed at the tested NPC unless the scenario says otherwise.
            if (e.Target == "" && !e.Witnesses.Contains(Subject) && !e.ToldTo.Contains(Subject))
                e.Target = Subject;
            e.Facts = r.Map(data, "facts", at);
            e.HiddenFacts = r.Map(data, "hidden_facts", at);
            return e;
        }

        private static SimEvent ForSubject(SimEvent e, string npc)
        {
            Converter<string, string> name = who => who == Subject ? npc : who;
            return new SimEvent
            {
                Type = e.Type, Actor = name(e.Actor), Target = name(e.Target), Audience = e.Audience,
                Intensity = e.Intensity, Witnesses = e.Witnesses.ConvertAll(name), ToldTo = e.ToldTo.ConvertAll(name),
                Facts = e.Facts, HiddenFacts = e.HiddenFacts
            };
        }
    }
}
