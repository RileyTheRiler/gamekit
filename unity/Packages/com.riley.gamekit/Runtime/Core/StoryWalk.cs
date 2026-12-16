using System;
using System.Collections.Generic;

namespace GameKit.Core
{
    public sealed class StoryWalkReport
    {
        public Dictionary<string, int> Endings { get; private set; }
        public List<string> Unreached { get; private set; }
        public List<string> Errors { get; private set; }
        public List<int> Stuck { get; private set; }

        public StoryWalkReport()
        {
            Endings = new Dictionary<string, int>();
            Unreached = new List<string>();
            Errors = new List<string>();
            Stuck = new List<int>();
        }
    }

    /// <summary>
    /// Seeded random playthroughs of any StoryRunner, matching testing/story_walk.gd.
    /// </summary>
    public static class StoryWalk
    {
        public static StoryWalkReport Run(
            Func<StoryRunner> makeRunner,
            Func<int, Dictionary<string, object>> makeState,
            int runs,
            Func<StoryRunner, Dictionary<string, object>, Mulberry32, Dictionary<string, object>> play = null,
            string startNode = "",
            int maxSteps = 500)
        {
            var report = new StoryWalkReport();
            var seen = new HashSet<string>();
            var allNodes = new List<string>();

            for (int seed = 0; seed < runs; seed++)
            {
                var r = makeRunner();
                if (allNodes.Count == 0)
                {
                    foreach (var k in r.Nodes.Keys) allNodes.Add(k);
                }
                var rng = new Mulberry32(seed + 1);
                r.State = makeState(seed);
                string entry = !string.IsNullOrEmpty(startNode) ? startNode : allNodes[0];
                var v = r.Enter(entry);
                int steps = 0;

                while (v != null && v.Count > 0)
                {
                    string id = StoryJson.FormatValue(v["id"]);
                    seen.Add(id);
                    object kObj;
                    string kind = v.TryGetValue("kind", out kObj) && kObj != null ? StoryJson.FormatValue(kObj) : null;
                    object cObj;
                    var choices = v.TryGetValue("choices", out cObj) ? cObj as List<object> : null;

                    if (kind == "ending" || (kind == "choices" && (choices == null || choices.Count == 0)) || kind == null)
                    {
                        if (kind == "ending")
                        {
                            int count;
                            report.Endings.TryGetValue(id, out count);
                            report.Endings[id] = count + 1;
                        }
                        break;
                    }

                    steps += 1;
                    if (steps > maxSteps)
                    {
                        report.Stuck.Add(seed);
                        break;
                    }

                    if (kind == "choices")
                    {
                        int pick = (int)(rng.Next() * choices.Count);
                        v = r.Choose(r.State, pick);
                    }
                    else if (play != null)
                    {
                        v = play(r, v, rng);
                    }
                    else
                    {
                        report.Stuck.Add(seed);
                        break;
                    }
                }

                if (v == null || v.Count == 0)
                    report.Stuck.Add(seed);

                for (int e = 0; e < r.Errors.Count; e++)
                    report.Errors.Add("seed " + seed + ": " + r.Errors[e]);
            }

            for (int i = 0; i < allNodes.Count; i++)
            {
                if (!seen.Contains(allNodes[i]))
                    report.Unreached.Add(allNodes[i]);
            }

            return report;
        }
    }
}
