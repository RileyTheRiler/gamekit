using System.Collections.Generic;
using System.Linq;
using GameKit.Core;
using NUnit.Framework;

namespace GameKit.Tests
{
    public sealed class NpcSimTests
    {
        private const string Library = @"{
            ""profiles"": [{ ""id"": ""guard"", ""traits"": { ""extraversion"": 8 }, ""goals"": { ""order"": 1 } }],
            ""rules"": [{
                ""id"": ""insult"", ""trigger"": ""insulted"", ""appraisal"": ""disrespect"", ""motive"": ""order"",
                ""when"": ""rel('trust') < 60"", ""stress"": 10, ""emotions"": { ""anger"": 0.5 },
                ""strategies"": [
                    { ""action"": ""warn"", ""traits"": { ""extraversion"": 0.5 } },
                    { ""action"": ""ignore"" }
                ]
            }],
            ""relationship_rules"": [{ ""event"": ""insulted"", ""change"": { ""trust"": -10, ""resentment"": 20 } }]
        }";

        private static List<NpcEvent> Play(long seed, out NpcSim sim)
        {
            NpcLibrary library;
            List<string> errors;
            Assert.IsTrue(NpcLibrary.TryLoad(Library, out library, out errors), string.Join("; ", errors));
            sim = new NpcSim(library, seed);
            var log = new List<NpcEvent>();
            sim.Emitted += e => log.Add(e);
            sim.Add("guard");
            for (int i = 0; i < 5; i++)
            {
                sim.Raise(new SimEvent { Type = "insulted", Actor = "visitor", Target = "guard" });
                sim.Step();
            }
            return log;
        }

        [Test]
        public void NpcSim_ReportsAppraisalActionAndRelationshipChange()
        {
            NpcSim sim;
            var log = Play(1, out sim);
            Assert.AreEqual(5, log.Count(e => e.Type == NpcEvent.Appraised));
            Assert.AreEqual(5, log.Count(e => e.Type == NpcEvent.Acted));
            Assert.AreEqual(0.0, sim.Relationships.Get("guard", "visitor", "trust"));
            Assert.AreEqual(100.0, sim.Relationships.Get("guard", "visitor", "resentment"));
            Assert.AreEqual(50.0, sim.Relationships.Get("visitor", "guard", "trust"));
            Assert.IsEmpty(sim.Errors);
        }

        [Test]
        public void NpcSim_SameSeedReplaysExactly()
        {
            NpcSim a, b;
            CollectionAssert.AreEqual(
                Play(9, out a).Select(e => e.ToString()).ToList(),
                Play(9, out b).Select(e => e.ToString()).ToList());
        }
    }
}
