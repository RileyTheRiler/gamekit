using System;
using System.Collections.Generic;

namespace GameKit.Core
{
    /// <summary>What a "when" condition may read. Hidden facts are deliberately not reachable from here.</summary>
    internal sealed class NpcContext : StoryExpression.IEvalContext
    {
        /// <summary>First name the condition used that doesn't exist, or null.</summary>
        public string BadName { get; private set; }

        private readonly NpcLibrary _library;
        private readonly NpcMind _mind;
        private readonly NpcRelationships _relationships;
        private readonly SimEvent _event;
        private readonly string _role;

        /// <summary>A blank context for checking names while loading.</summary>
        public NpcContext(NpcLibrary library)
            : this(library, new NpcMind(BlankProfile()), new NpcRelationships(), new SimEvent(), "target")
        {
        }

        public NpcContext(NpcLibrary library, NpcMind mind, NpcRelationships relationships, SimEvent e, string role)
        {
            _library = library;
            _mind = mind;
            _relationships = relationships;
            _event = e;
            _role = role;
        }

        public bool IsTruthy(object value)
        {
            if (value == null) return false;
            if (value is bool) return (bool)value;
            if (StoryJson.IsNumber(value)) return StoryJson.AsDouble(value) != 0.0;
            var text = value as string;
            return text == null || text.Length > 0;
        }

        public bool TryGetVariable(string name, out object value)
        {
            switch (name)
            {
                case "role": value = _role; return true;
                case "audience": value = _event.Audience; return true;
                case "intensity": value = _event.Intensity; return true;
                case "stress": value = _mind.Stress; return true;
                case "energy": value = _mind.Energy; return true;
            }
            value = null;
            Bad("unknown name '" + name + "'");
            return false;
        }

        public bool TryCallMethod(string name, object[] args, out object result, out string error)
        {
            result = null;
            error = null;
            string key = args.Length == 1 ? args[0] as string : null;
            if (key == null)
            {
                error = Bad(name + "() needs one name in quotes");
                return false;
            }
            bool known = true;
            double number;
            switch (name)
            {
                case "trait":
                    known = _mind.Profile.Traits.TryGetValue(key, out number);
                    result = number;
                    break;
                case "goal":
                    known = _library.IsGoal(key);
                    _mind.Profile.Goals.TryGetValue(key, out number);
                    result = number;
                    break;
                case "belief":
                    known = _library.IsBelief(key);
                    _mind.Profile.Beliefs.TryGetValue(key, out number);
                    result = number;
                    break;
                case "feels":
                    known = _library.IsEmotion(key);
                    result = _mind.Feels(key);
                    break;
                case "rel":
                    known = Array.IndexOf(NpcRelationships.Axes, key) >= 0;
                    if (known) result = _relationships.Get(_mind.Profile.Id, _event.Actor, key);
                    break;
                case "times":
                    result = _mind.Times(_event.Actor, key);
                    break;
                case "fact":
                    _event.Facts.TryGetValue(key, out result);
                    break;
                default:
                    error = Bad("unknown function '" + name + "'");
                    return false;
            }
            if (!known) error = Bad("unknown name '" + key + "' in " + name + "()");
            return known;
        }

        private string Bad(string problem)
        {
            if (BadName == null) BadName = problem;
            return problem;
        }

        private static NpcProfile BlankProfile()
        {
            var profile = new NpcProfile();
            for (int i = 0; i < NpcLibrary.TraitNames.Length; i++)
                profile.Traits[NpcLibrary.TraitNames[i]] = 5.0;
            return profile;
        }
    }
}
