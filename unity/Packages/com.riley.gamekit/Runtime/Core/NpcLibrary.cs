using System;
using System.Collections.Generic;

namespace GameKit.Core
{
    /// <summary>One way an NPC may answer a trigger. Weights push its score up or down.</summary>
    public sealed class NpcStrategy
    {
        public string Action = "";
        public double Base;
        /// <summary>Energy spent; the action is blocked when the NPC has less than this.</summary>
        public double Energy;
        /// <summary>False when nobody else can tell it happened, such as hiding disagreement.</summary>
        public bool Visible = true;
        public Dictionary<string, double> Traits = new Dictionary<string, double>();
        /// <summary>Goals this action serves (positive) or gives up (negative).</summary>
        public Dictionary<string, double> Goals = new Dictionary<string, double>();
        public Dictionary<string, double> Beliefs = new Dictionary<string, double>();
        public Dictionary<string, double> Relation = new Dictionary<string, double>();
        public Dictionary<string, double> State = new Dictionary<string, double>();
    }

    /// <summary>Behavioral signature: trigger, appraisal, motive and feeling, then possible actions.</summary>
    public sealed class NpcRule
    {
        public string Id = "";
        public string Trigger = "";
        public List<string> Roles = new List<string>();
        public StoryExpression When;
        public string Appraisal = "";
        public string Motive = "";
        public double Stress;
        public Dictionary<string, double> Emotions = new Dictionary<string, double>();
        public List<NpcStrategy> Strategies = new List<NpcStrategy>();
    }

    /// <summary>How perceiving an event changes the perceiver's view of whoever did it.</summary>
    public sealed class NpcRelationRule
    {
        public string Event = "";
        public StoryExpression When;
        /// <summary>Share of the change felt by someone who only watched or was told.</summary>
        public double BystanderScale = 0.5;
        public Dictionary<string, double> Change = new Dictionary<string, double>();
    }

    public sealed class NpcProfile
    {
        public string Id = "";
        public string Name = "";
        /// <summary>HEXACO traits, 0 to 10; 5 is average.</summary>
        public Dictionary<string, double> Traits = new Dictionary<string, double>();
        /// <summary>Goal name to importance, 0 to 1.</summary>
        public Dictionary<string, double> Goals = new Dictionary<string, double>();
        /// <summary>Belief id to strength, 0 to 1.</summary>
        public Dictionary<string, double> Beliefs = new Dictionary<string, double>();
        public Dictionary<string, string> BeliefText = new Dictionary<string, string>();
        /// <summary>Ways this NPC can learn of an event: "target", "witness", "told".</summary>
        public List<string> Perceives = new List<string>();
        /// <summary>Actions this NPC never takes.</summary>
        public List<string> Never = new List<string>();
        /// <summary>0 always takes the best-scoring action; higher values spread the odds.</summary>
        public double Variety = 0.35;
        /// <summary>Share of the gap back to baseline that stress, energy and feelings close each tick.</summary>
        public double Recovery = 0.1;
        public double Stress;
        public double Energy = 100.0;
        public Dictionary<string, double> Emotions = new Dictionary<string, double>();
        /// <summary>Shared rules with this NPC's own rules added, or replaced where ids match.</summary>
        public List<NpcRule> Rules = new List<NpcRule>();
    }

    /// <summary>
    /// NPC profiles, behavior rules and relationship rules loaded from one JSON file. Loading reports
    /// every problem at once (misspelled traits, unknown goals, broken conditions) instead of ignoring it.
    /// Conditions ("when") use StoryExpression with: role, audience, intensity, stress, energy,
    /// trait('x'), goal('x'), belief('x'), feels('x'), rel('trust'), times('event'), fact('x').
    /// </summary>
    public sealed class NpcLibrary
    {
        public static readonly string[] TraitNames =
        {
            "honesty_humility", "emotionality", "extraversion", "agreeableness", "conscientiousness", "openness"
        };

        public static readonly string[] RoleNames = { "target", "witness", "told" };

        public Dictionary<string, NpcProfile> Profiles { get; private set; }
        public List<NpcRelationRule> RelationRules { get; private set; }

        private readonly List<string> _errors = new List<string>();
        private readonly HashSet<string> _goals = new HashSet<string>();
        private readonly HashSet<string> _beliefs = new HashSet<string>();
        private readonly HashSet<string> _emotions = new HashSet<string>();

        private NpcLibrary()
        {
            Profiles = new Dictionary<string, NpcProfile>();
            RelationRules = new List<NpcRelationRule>();
        }

        /// <summary>Returns true only when the file has no problems.</summary>
        public static bool TryLoad(string json, out NpcLibrary library, out List<string> errors)
        {
            library = new NpcLibrary();
            errors = library._errors;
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
            library.Read(root);
            return errors.Count == 0;
        }

        /// <summary>True when any rule reacts to this event type.</summary>
        public bool KnowsEvent(string type)
        {
            for (int i = 0; i < RelationRules.Count; i++)
                if (RelationRules[i].Event == type) return true;
            foreach (var profile in Profiles.Values)
                for (int i = 0; i < profile.Rules.Count; i++)
                    if (profile.Rules[i].Trigger == type) return true;
            return false;
        }

        public bool KnowsAction(string action)
        {
            foreach (var profile in Profiles.Values)
                for (int i = 0; i < profile.Rules.Count; i++)
                    for (int s = 0; s < profile.Rules[i].Strategies.Count; s++)
                        if (profile.Rules[i].Strategies[s].Action == action) return true;
            return false;
        }

        private void Read(Dictionary<string, object> root)
        {
            var reader = new NpcJson(_errors);
            reader.OnlyKeys(root, "library", "profiles", "rules", "relationship_rules");
            var profiles = reader.Objects(root, "profiles", "library");

            // Names are gathered first so a rule can be checked against every profile's vocabulary.
            for (int i = 0; i < profiles.Count; i++)
                GatherNames(profiles[i]);
            var rules = reader.Objects(root, "rules", "library");
            GatherEmotions(rules);
            for (int i = 0; i < profiles.Count; i++)
                GatherEmotions(NpcJson.ObjectsIn(profiles[i], "rules"));

            var shared = ReadRules(reader, rules, "rules");
            var changes = reader.Objects(root, "relationship_rules", "library");
            for (int i = 0; i < changes.Count; i++)
                RelationRules.Add(ReadRelationRule(reader, changes[i], "relationship_rules[" + i + "]"));
            for (int i = 0; i < profiles.Count; i++)
                ReadProfile(reader, profiles[i], shared, i);
            CheckNeverLists();
        }

        private void GatherNames(Dictionary<string, object> data)
        {
            foreach (var key in NpcJson.KeysOf(data, "goals")) _goals.Add(key);
            foreach (var key in NpcJson.KeysOf(data, "emotions")) _emotions.Add(key);
            var beliefs = NpcJson.ObjectsIn(data, "beliefs");
            for (int i = 0; i < beliefs.Count; i++)
            {
                object id;
                if (beliefs[i].TryGetValue("id", out id)) _beliefs.Add(StoryJson.FormatValue(id));
            }
        }

        private void GatherEmotions(List<Dictionary<string, object>> rules)
        {
            for (int i = 0; i < rules.Count; i++)
                foreach (var key in NpcJson.KeysOf(rules[i], "emotions")) _emotions.Add(key);
        }

        private void ReadProfile(NpcJson r, Dictionary<string, object> data, List<NpcRule> shared, int index)
        {
            var p = new NpcProfile();
            p.Id = r.Text(data, "id", "profiles[" + index + "]", true);
            string at = "profile '" + p.Id + "'";
            r.OnlyKeys(data, at, "id", "name", "notes", "traits", "goals", "beliefs", "perceives", "never",
                "variety", "recovery", "stress", "energy", "emotions", "rules");
            p.Name = r.Text(data, "name", at, false);
            p.Traits = r.Numbers(data, "traits", at, 0.0, 10.0, TraitNames);
            for (int i = 0; i < TraitNames.Length; i++)
                if (!p.Traits.ContainsKey(TraitNames[i])) p.Traits[TraitNames[i]] = 5.0;
            p.Goals = r.Numbers(data, "goals", at, 0.0, 1.0, null);
            p.Emotions = r.Numbers(data, "emotions", at, 0.0, 1.0, null);
            var beliefs = r.Objects(data, "beliefs", at);
            for (int i = 0; i < beliefs.Count; i++)
            {
                string beliefAt = at + " beliefs[" + i + "]";
                string id = r.Text(beliefs[i], "id", beliefAt, true);
                r.OnlyKeys(beliefs[i], beliefAt, "id", "text", "strength");
                p.Beliefs[id] = r.Number(beliefs[i], "strength", beliefAt, 1.0, 0.0, 1.0);
                p.BeliefText[id] = r.Text(beliefs[i], "text", beliefAt, false);
            }
            p.Perceives = r.Texts(data, "perceives", at, RoleNames);
            if (!data.ContainsKey("perceives")) p.Perceives.AddRange(RoleNames);
            p.Never = r.Texts(data, "never", at, null);
            p.Variety = r.Number(data, "variety", at, p.Variety, 0.0, 10.0);
            p.Recovery = r.Number(data, "recovery", at, p.Recovery, 0.0, 1.0);
            p.Stress = r.Number(data, "stress", at, p.Stress, 0.0, 100.0);
            p.Energy = r.Number(data, "energy", at, p.Energy, 0.0, 100.0);

            p.Rules.AddRange(shared);
            var own = ReadRules(r, r.Objects(data, "rules", at), at + " rules");
            for (int i = 0; i < own.Count; i++)
            {
                string id = own[i].Id;
                int same = p.Rules.FindIndex(rule => rule.Id == id);
                if (same >= 0) p.Rules[same] = own[i];
                else p.Rules.Add(own[i]);
            }
            if (Profiles.ContainsKey(p.Id)) _errors.Add("duplicate profile id '" + p.Id + "'");
            Profiles[p.Id] = p;
        }

        private List<NpcRule> ReadRules(NpcJson r, List<Dictionary<string, object>> items, string where)
        {
            var result = new List<NpcRule>();
            var seen = new HashSet<string>();
            for (int i = 0; i < items.Count; i++)
            {
                var data = items[i];
                var rule = new NpcRule();
                rule.Id = r.Text(data, "id", where + "[" + i + "]", true);
                string at = "rule '" + rule.Id + "'";
                if (!seen.Add(rule.Id)) _errors.Add("duplicate rule id '" + rule.Id + "' in " + where);
                r.OnlyKeys(data, at, "id", "trigger", "roles", "when", "appraisal", "motive", "stress",
                    "emotions", "strategies");
                rule.Trigger = r.Text(data, "trigger", at, true);
                rule.Roles = r.Texts(data, "roles", at, RoleNames);
                if (!data.ContainsKey("roles")) rule.Roles.Add("target");
                rule.When = ReadWhen(r, data, at);
                rule.Appraisal = r.Text(data, "appraisal", at, true);
                rule.Motive = r.Text(data, "motive", at, true);
                if (rule.Motive != "" && !_goals.Contains(rule.Motive))
                    _errors.Add(at + ": motive '" + rule.Motive + "' is not a goal of any profile");
                rule.Stress = r.Number(data, "stress", at, 0.0, -100.0, 100.0);
                rule.Emotions = r.Numbers(data, "emotions", at, -1.0, 1.0, null);
                var strategies = r.Objects(data, "strategies", at);
                if (strategies.Count == 0) _errors.Add(at + ": needs at least one strategy");
                for (int s = 0; s < strategies.Count; s++)
                    rule.Strategies.Add(ReadStrategy(r, strategies[s], at));
                result.Add(rule);
            }
            return result;
        }

        private NpcStrategy ReadStrategy(NpcJson r, Dictionary<string, object> data, string ruleAt)
        {
            var s = new NpcStrategy();
            s.Action = r.Text(data, "action", ruleAt + " strategy", true);
            string at = ruleAt + " action '" + s.Action + "'";
            r.OnlyKeys(data, at, "action", "base", "energy", "visible", "traits", "goals", "beliefs", "relationship", "state");
            s.Base = r.Number(data, "base", at, 0.0, -10.0, 10.0);
            s.Energy = r.Number(data, "energy", at, 0.0, 0.0, 100.0);
            s.Visible = r.Flag(data, "visible", at, true);
            s.Traits = r.Numbers(data, "traits", at, -10.0, 10.0, TraitNames);
            s.Goals = r.Numbers(data, "goals", at, -10.0, 10.0, _goals);
            s.Beliefs = r.Numbers(data, "beliefs", at, -10.0, 10.0, _beliefs);
            s.Relation = r.Numbers(data, "relationship", at, -10.0, 10.0, NpcRelationships.Axes);
            var states = new HashSet<string>(_emotions);
            states.Add("stress");
            states.Add("energy");
            s.State = r.Numbers(data, "state", at, -10.0, 10.0, states);
            return s;
        }

        private NpcRelationRule ReadRelationRule(NpcJson r, Dictionary<string, object> data, string at)
        {
            var rule = new NpcRelationRule();
            r.OnlyKeys(data, at, "event", "when", "bystander_scale", "change");
            rule.Event = r.Text(data, "event", at, true);
            rule.When = ReadWhen(r, data, at);
            rule.BystanderScale = r.Number(data, "bystander_scale", at, 0.5, 0.0, 1.0);
            rule.Change = r.Numbers(data, "change", at, -100.0, 100.0, NpcRelationships.Axes);
            if (rule.Change.Count == 0) _errors.Add(at + ": needs a non-empty change");
            return rule;
        }

        private StoryExpression ReadWhen(NpcJson r, Dictionary<string, object> data, string at)
        {
            string source = r.Text(data, "when", at, false);
            if (source == "") return null;
            StoryExpression expression;
            string error;
            if (!StoryExpression.TryParse(source, out expression, out error))
            {
                _errors.Add(at + ": bad condition: " + error);
                return null;
            }
            var probe = new NpcContext(this);
            object ignored;
            expression.TryEvaluate(probe, out ignored, out error);
            if (probe.BadName != null) _errors.Add(at + ": bad condition: " + probe.BadName);
            return expression;
        }

        internal bool IsGoal(string name) { return _goals.Contains(name); }
        internal bool IsBelief(string name) { return _beliefs.Contains(name); }
        internal bool IsEmotion(string name) { return _emotions.Contains(name); }

        private void CheckNeverLists()
        {
            foreach (var p in Profiles.Values)
                for (int i = 0; i < p.Never.Count; i++)
                    if (!KnowsAction(p.Never[i]))
                        _errors.Add("profile '" + p.Id + "': never lists unknown action '" + p.Never[i] + "'");
        }
    }
}
