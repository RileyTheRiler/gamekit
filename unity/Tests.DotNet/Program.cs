using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using GameKit.Core;

namespace GameKit.Tests.DotNet
{
    internal sealed class UpgradedRunner : StoryRunner
    {
        protected override Dictionary<string, object> Migrate(Dictionary<string, object> state, int fromVersion)
        {
            if (fromVersion == 1)
            {
                var flags = (Dictionary<string, object>)state["flags"];
                flags["migrated"] = true;
            }
            return state;
        }
    }

    internal static class Program
    {
        private static int _failures;

        private static int Main(string[] args)
        {
            string repoRoot = FindRepoRoot();
            string exampleStory = Path.Combine(repoRoot, "story", "example_story.json");
            string castScene = Path.Combine(repoRoot, "tests", "cast_scene.json");

            RunSuite("mulberry32", TestMulberry32);
            RunSuite("story_runner", () => TestStoryRunner(exampleStory));
            RunSuite("cast_saves_refs", () => TestCastAndSaves(castScene));
            RunSuite("save_slot", TestSaveSlot);
            RunSuite("journal", TestJournal);
            RunSuite("activity_picker", TestActivityPicker);
            RunSuite("social_memory", TestSocialMemory);

            if (_failures == 0)
            {
                Console.WriteLine("ALL GAMEKIT.CORE C# TESTS PASSED (7/7)");
                return 0;
            }
            Console.Error.WriteLine("FAILED: " + _failures + " suite(s)");
            return 1;
        }

        private static string FindRepoRoot()
        {
            string dir = Directory.GetCurrentDirectory();
            while (dir != null)
            {
                if (File.Exists(Path.Combine(dir, "story", "example_story.json")))
                    return dir;
                dir = Path.GetDirectoryName(dir);
            }
            throw new DirectoryNotFoundException("Could not locate gamekit repo root containing story/example_story.json");
        }

        private static void RunSuite(string name, Action body)
        {
            try
            {
                body();
                Console.WriteLine("PASS " + name);
            }
            catch (Exception ex)
            {
                _failures++;
                Console.Error.WriteLine("FAIL " + name + ": " + ex.Message);
            }
        }

        private static void Assert(bool cond, string msg)
        {
            if (!cond) throw new Exception(msg);
        }

        private static void AssertEq(string what, object got, object want)
        {
            if (!StoryJson.DeepEquals(got, want))
                throw new Exception(what + ": got " + StoryJson.Stringify(got) + ", want " + StoryJson.Stringify(want));
        }

        private static void TestMulberry32()
        {
            var r1 = new Mulberry32(1);
            var r2 = new Mulberry32(1);
            for (int i = 0; i < 100; i++)
            {
                double a = r1.Next();
                double b = r2.Next();
                Assert(a == b, "determinism failed at step " + i);
                Assert(a >= 0.0 && a < 1.0, "range failed: " + a);
            }
            var check = new Mulberry32(1);
            double first = check.Next();
            Assert(Math.Abs(first - 0.6270739405881613) < 1e-12, "mulberry32(1) first value mismatch: " + first);
        }

        private static void TestStoryRunner(string storyPath)
        {
            Func<StoryRunner> makeRunner = () =>
            {
                var runner = new StoryRunner();
                runner.StateInputs = new List<string> { "hour", "mood", "items", "shown" };
                Assert(runner.LoadStory(storyPath), "failed to load example_story.json");
                return runner;
            };

            var r = makeRunner();
            r.State = new Dictionary<string, object>
            {
                { "hour", 6L },
                { "mood", "calm" },
                { "items", new List<object> { "map", "key" } },
                { "shown", new List<object>() },
                { "flags", new Dictionary<string, object>() },
                { "transcript", new List<object>() }
            };

            var door = (Dictionary<string, object>)r.Nodes["door"];
            AssertEq("first visit", r.Paras(door["text"]), new List<object>
            {
                "Hello, traveller. It is hour 6.",
                "A keeper looks up."
            });

            var choices = r.BuildChoices(door);
            var labels = choices.Select(c => c["t"]).ToList();
            AssertEq("choices", labels, new List<object>
            {
                "Say hello.",
                "Show the map.",
                "Show the key."
            });

            r.RunFx(((Dictionary<string, object>)choices[2]["item"])["fx"], choices[2]["it"]);
            r.RunFx(((Dictionary<string, object>)choices[0]["item"])["fx"]);

            AssertEq("after effects", r.Paras(door["text"]), new List<object>
            {
                "Back again, traveller. It is hour 7.",
                "The keeper nods."
            });

            var lamp = (Dictionary<string, object>)r.Nodes["lamp"];
            AssertEq("lamp", r.Paras(lamp["text"]), new List<object>
            {
                "The lamp burns steady.",
                "You showed: key."
            });

            var report = StoryWalk.Run(
                makeRunner,
                _ => new Dictionary<string, object>
                {
                    { "hour", 6L },
                    { "mood", "wild" },
                    { "items", new List<object> { "map" } },
                    { "shown", new List<object>() },
                    { "flags", new Dictionary<string, object>() },
                    { "transcript", new List<object>() }
                },
                200,
                null,
                "door");

            Assert(report.Unreached.Count == 0, "unreached: " + string.Join(", ", report.Unreached));
            AssertEq("walk endings", report.Endings.Keys.Cast<object>().ToList(), new List<object> { "home" });
            Assert(report.Errors.Count == 0 && report.Stuck.Count == 0, "walk errors/stuck");
            Assert(r.Errors.Count == 0, "runner errors: " + string.Join("; ", r.Errors));
        }

        private static void TestCastAndSaves(string scenePath)
        {
            Func<StoryRunner> makeRunner = () =>
            {
                var runner = new StoryRunner { StoryName = "cast" };
                Assert(runner.LoadStory(scenePath), "failed to load cast_scene.json");
                return runner;
            };

            Func<int, Dictionary<string, object>> makeState = seed =>
            {
                var runner = makeRunner();
                return new Dictionary<string, object>
                {
                    { "flags", new Dictionary<string, object> { { "oil", "cellar" } } },
                    { "transcript", new List<object>() },
                    { "cast", runner.NewCast() }
                };
            };

            Func<int[], Dictionary<string, object>> play = picks =>
            {
                var runner = makeRunner();
                runner.State = makeState(0);
                runner.Enter("morning");
                for (int i = 0; i < picks.Length; i++)
                    runner.Choose(runner.State, picks[i]);
                Assert(runner.Errors.Count == 0, "play errors: " + string.Join("; ", runner.Errors));
                return runner.State;
            };

            Func<int, Dictionary<string, object>> walk = seed =>
            {
                var runner = makeRunner();
                runner.State = makeState(seed);
                var rng = new Mulberry32(seed + 1);
                var v = runner.Enter("morning");
                while ((string)v["kind"] != "ending")
                {
                    var ch = (List<object>)v["choices"];
                    v = runner.Choose(runner.State, (int)(rng.Next() * ch.Count));
                }
                return new Dictionary<string, object>
                {
                    { "transcript", runner.State["transcript"] },
                    { "ending", runner.State["ending"] }
                };
            };

            var r = makeRunner();
            Assert(r.CheckRefs().Count == 0, "clean scene had ref problems");

            var bad = makeRunner();
            var morningChoices = (List<object>)((Dictionary<string, object>)bad.Nodes["morning"])["choices"];
            ((Dictionary<string, object>)morningChoices[0])["next"] = "nowhere";
            var noonChoices = (List<object>)((Dictionary<string, object>)bad.Nodes["noon"])["choices"];
            ((List<object>)((Dictionary<string, object>)noonChoices[0])["fx"]).Add(new List<object> { "do", "no_macro" });
            ((List<object>)((Dictionary<string, object>)noonChoices[1])["fx"]).Add(new List<object> { "cast", "learn", "baker", "x" });
            ((Dictionary<string, object>)noonChoices[2])["fx"] = new List<object> { new List<object> { "cast", "shout", "guard" } };
            ((List<object>)((Dictionary<string, object>)bad.Nodes["afternoon"])["text"]).Add("{{ m('no_such') }}");
            var aftChoices = (List<object>)((Dictionary<string, object>)bad.Nodes["afternoon"])["choices"];
            ((Dictionary<string, object>)aftChoices[0])["if"] = "feels(it,";
            var problems = bad.CheckRefs();
            string[] expectedProblems =
            {
                "missing node 'nowhere'",
                "unknown effect macro 'no_macro'",
                "unknown cast member 'baker'",
                "unknown cast verb 'shout'",
                "unknown m 'no_such'",
                "does not parse"
            };
            for (int i = 0; i < expectedProblems.Length; i++)
            {
                string want = expectedProblems[i];
                Assert(problems.Any(p => p.Contains(want)), "CheckRefs missed: " + want);
            }

            var report = StoryWalk.Run(makeRunner, makeState, 400, null, "morning");
            Assert(report.Unreached.Count == 0, "unreached cast nodes");
            var endingsSorted = report.Endings.Keys.OrderBy(k => k, StringComparer.Ordinal).Cast<object>().ToList();
            AssertEq("walk endings", endingsSorted, new List<object> { "quarrel", "suspected", "ward_lit", "your_lamp" });
            Assert(report.Errors.Count == 0 && report.Stuck.Count == 0, "cast walk errors/stuck");

            AssertEq("seed 7 twice", walk(7)["transcript"], walk(7)["transcript"]);
            var outcomes = new HashSet<string>();
            for (int s = 0; s < 40; s++) outcomes.Add((string)walk(s)["ending"]);
            Assert(outcomes.Count >= 3, "40 seeds gave too few outcomes: " + outcomes.Count);

            var st = play(new[] { 2, 2, 0, 0 });
            var cook = (Dictionary<string, object>)((Dictionary<string, object>)st["cast"])["cook"];
            AssertEq("refused", new List<object>
            {
                ((Dictionary<string, object>)cook["state"])["answer"],
                st["ending"],
                ((Dictionary<string, object>)cook["feels"])["player"]
            }, new List<object> { "no", "ward_lit", -1L });

            st = play(new[] { 0, 2, 0, 0 });
            cook = (Dictionary<string, object>)((Dictionary<string, object>)st["cast"])["cook"];
            AssertEq("helped", new List<object>
            {
                ((Dictionary<string, object>)cook["state"])["answer"],
                st["ending"],
                cook["owes"]
            }, new List<object> { "yes", "your_lamp", new List<object> { "ward_lamp" } });

            st = play(new[] { 2, 2, 1, 0 });
            var guard = (Dictionary<string, object>)((Dictionary<string, object>)st["cast"])["guard"];
            AssertEq("guard unaware", new List<object>
            {
                ((Dictionary<string, object>)guard["knows"])["oil_in_cellar"],
                guard["memory"],
                st["ending"]
            }, new List<object> { false, new List<object>(), "ward_lit" });

            st = play(new[] { 2, 0, 1, 0 });
            guard = (Dictionary<string, object>)((Dictionary<string, object>)st["cast"])["guard"];
            AssertEq("guard likes cook", new List<object> { guard["memory"], st["ending"] },
                new List<object> { new List<object> { "left_oil_for_cook" }, "ward_lit" });

            st = play(new[] { 2, 1, 1, 0 });
            guard = (Dictionary<string, object>)((Dictionary<string, object>)st["cast"])["guard"];
            cook = (Dictionary<string, object>)((Dictionary<string, object>)st["cast"])["cook"];
            AssertEq("guard turned", new List<object>
            {
                ((Dictionary<string, object>)st["flags"])["oil"],
                guard["owes"],
                st["ending"]
            }, new List<object> { "guard", new List<object>(), "quarrel" });
            Assert(((Dictionary<string, object>)guard["knows"]).ContainsKey("cook_hoards"), "guard knows cook_hoards");
            Assert(!((Dictionary<string, object>)cook["knows"]).ContainsKey("cook_hoards"), "cook isolated from cook_hoards");
            AssertEq("cook blames guard", cook["memory"], new List<object> { "guard_took_bread", "blames_guard" });

            st = play(new[] { 2, 1, 0, 0 });
            cook = (Dictionary<string, object>)((Dictionary<string, object>)st["cast"])["cook"];
            var cookMem = (List<object>)cook["memory"];
            Assert(cookMem.Contains("blames_player") && !cookMem.Contains("blames_guard") && (string)st["ending"] == "suspected",
                "cook blames player");

            var whole = walk(11);
            var first = makeRunner();
            first.State = makeState(11);
            var saveRng = new Mulberry32(12);
            var v1 = first.Enter("morning");
            for (int i = 0; i < 2; i++)
            {
                var ch = (List<object>)v1["choices"];
                v1 = first.Choose(first.State, (int)(saveRng.Next() * ch.Count));
            }
            string saveText = first.ToSave(new Dictionary<string, object> { { "rng", (long)saveRng.State } });
            var second = makeRunner();
            var extra = second.FromSave(saveText);
            Assert(extra != null, "from_save returned null");
            var rng2 = new Mulberry32(StoryJson.AsLong(extra["rng"]));
            var v2 = (Dictionary<string, object>)second.State["view"];
            while ((string)v2["kind"] != "ending")
            {
                var ch = (List<object>)v2["choices"];
                v2 = second.Choose(second.State, (int)(rng2.Next() * ch.Count));
            }
            AssertEq("save and load", second.State["transcript"], whole["transcript"]);
            var loadedGuard = (Dictionary<string, object>)((Dictionary<string, object>)second.State["cast"])["guard"];
            Assert(((Dictionary<string, object>)loadedGuard["feels"])["cook"] is long, "save preserves integer type");

            var up = new UpgradedRunner { StoryName = "cast", SaveVersion = 2 };
            up.LoadStory(scenePath);
            Assert(up.FromSave(saveText) != null, "migration failed");
            AssertEq("migrated flag", ((Dictionary<string, object>)up.State["flags"])["migrated"], true);

            var old = makeRunner();
            old.SaveVersion = 0;
            Assert(old.FromSave(saveText) == null, "newer save should be refused");

            var other = makeRunner();
            other.StoryName = "other";
            Assert(other.FromSave(saveText) == null, "other story should be refused");
            Assert(makeRunner().FromSave("{not json") == null, "junk should be refused");

            string tmpFile = Path.Combine(Path.GetTempPath(), "gamekit_cast_test_" + Guid.NewGuid().ToString("N") + ".save");
            try
            {
                Assert(first.SaveFile(tmpFile, new Dictionary<string, object> { { "rng", (long)saveRng.State } }), "SaveFile failed");
                var loadedExtra = makeRunner().LoadFile(tmpFile);
                AssertEq("file round trip", loadedExtra, new Dictionary<string, object> { { "rng", (long)saveRng.State } });
            }
            finally
            {
                if (File.Exists(tmpFile)) File.Delete(tmpFile);
            }

            var brokenReport = StoryWalk.Run(() =>
            {
                var b = makeRunner();
                var nc = (List<object>)((Dictionary<string, object>)b.Nodes["noon"])["choices"];
                ((Dictionary<string, object>)nc[2])["next"] = "nowhere";
                return b;
            }, makeState, 30, null, "morning");
            Assert(brokenReport.Stuck.Count > 0 && brokenReport.Errors.Any(e => e.Contains("missing node 'nowhere'")),
                "broken walk not reported");

            var oob = makeRunner();
            oob.State = makeState(0);
            oob.Enter("morning");
            Assert(oob.Choose(oob.State, 5).Count == 0 && oob.Errors.Count == 1, "bad choice index");
        }

        private static void TestSaveSlot()
        {
            string prefix = Path.Combine(Path.GetTempPath(), "gamekit_slot_" + Guid.NewGuid().ToString("N") + ".");
            try
            {
                var s = new SaveSlot(prefix);
                Assert(s.LoadText() == "", "empty load");
                Assert(s.SaveText("first") && s.SaveText("second") && s.SaveText("third"), "save rotation");
                var reopened = new SaveSlot(prefix);
                Assert(reopened.LoadText() == "third", "reload latest");
                File.WriteAllText(prefix + reopened.Latest, "truncated");
                Assert(reopened.LoadText() == "second" && reopened.Recovered, "corruption recovery");
                Assert(reopened.SaveText("replacement") && reopened.LoadText() == "replacement", "replacement write");
            }
            finally
            {
                for (int i = 0; i < 2; i++)
                {
                    if (File.Exists(prefix + i)) File.Delete(prefix + i);
                    if (File.Exists(prefix + i + ".tmp")) File.Delete(prefix + i + ".tmp");
                }
            }
        }

        private static void TestJournal()
        {
            var j = new Journal();
            j.Put("History", "a", "First", "Original");
            j.Annotate("History", "a", "Private");
            j.Put("History", "a", "First", "Updated");
            var saved = j.Snapshot();
            j.Annotate("History", "a", "");
            Assert(j.Annotation("History", "a") == "", "cleared annotation");
            j.Restore(saved);
            Assert(j.Annotation("History", "a") == "Private", "restored annotation");
            var entry = (Dictionary<string, object>)((Dictionary<string, object>)j.Sections["History"])["a"];
            AssertEq("updated body", entry["body"], "Updated");
        }

        private static void TestActivityPicker()
        {
            var p = new ActivityPicker(14);
            var pair = new List<Dictionary<string, object>>
            {
                new Dictionary<string, object> { { "id", "a" } },
                new Dictionary<string, object> { { "id", "b" } }
            };
            var first = p.Choose("work", pair);
            Assert((string)p.Choose("work", pair)["id"] != (string)first["id"], "avoid immediate repeat");
            AssertEq("seeded determinism", new ActivityPicker(14).Choose("work", pair), first);

            var urgent = new Dictionary<string, object>
            {
                { "id", "reply" },
                { "priority", 5L },
                { "event", "call" },
                { "when", new Dictionary<string, object> { { "awake", true } } },
                { "cooldown", 4.0 }
            };
            p.NotifyEvent("call");
            Assert(p.Choose("social", new List<Dictionary<string, object>> { urgent }).Count == 0, "when not met");
            p.Facts["awake"] = true;
            var combined = new List<Dictionary<string, object>>(pair);
            combined.Add(urgent);
            AssertEq("priority event picked", p.Choose("social", combined), urgent);
            Assert(p.Choose("social", new List<Dictionary<string, object>> { urgent }).Count == 0, "event consumed + cooldown");
            p.NotifyEvent("call", 1.0);
            Assert(p.Choose("social", new List<Dictionary<string, object>> { urgent }).Count == 0, "still on cooldown");
            p.Advance(5.0);
            Assert(p.Choose("social", new List<Dictionary<string, object>> { urgent }).Count == 0, "event expired");
            p.NotifyEvent("call");
            AssertEq("ready after cooldown", p.Choose("social", new List<Dictionary<string, object>> { urgent }), urgent);
            Assert(p.Choose("work", new List<Dictionary<string, object>>
            {
                new Dictionary<string, object> { { "id", "never" }, { "weight", 0.0 } }
            }).Count == 0, "zero weight skipped");
        }

        private static void TestSocialMemory()
        {
            var m = new SocialMemory();
            m.Enter("a");
            Assert(m.Remember("one", "gift"), "first remember");
            Assert(!m.Remember("one", "gift"), "dedupe same visit");
            Assert(!m.Earlier("one", "gift"), "not earlier on same visit");
            m.Adjust("one", "two", 5);
            Assert(m.Affinity("two", "one") == 0, "asymmetric affinity");
            var copy = new SocialMemory();
            copy.Restore((Dictionary<string, object>)StoryJson.Parse(StoryJson.Stringify(m.Snapshot())));
            copy.Enter("b");
            Assert(copy.Earlier("one", "gift") && !copy.Earlier("two", "gift"), "earlier across visits");
            Assert(copy.Affinity("one", "two") == 3, "clamped +3");
            copy.Adjust("one", "two", -8);
            Assert(copy.Affinity("one", "two") == -3 && m.Affinity("one", "two") == 3, "clamped -3 and isolated");
            Assert(copy.Remember("one", "gift") && StoryJson.AsLong(copy.Recall("one", "gift")["count"]) == 2, "incremented count");

            // Daily check-in & organic topic spread
            copy.LearnTopic("one", "storm");
            Assert(copy.KnowsTopic("one", "storm") && !copy.KnowsTopic("two", "storm"), "initial topic knowledge");
            Assert(copy.TryCheckIn("one", "two"), "first check-in succeeds");
            Assert(!copy.TryCheckIn("two", "one"), "symmetric check-in deduped same visit");
            Assert(copy.HasCheckedIn("one", "two") && copy.HasCheckedIn("two", "one"), "both recorded check-in");
            Assert(copy.KnowsTopic("two", "storm"), "topic spread from one to two");
            copy.Enter("c");
            Assert(!copy.HasCheckedIn("one", "two"), "fresh visit resets daily check-in");
            Assert(copy.TryCheckIn("two", "three", "tide"), "check-in on new visit spreads old + new topic");
            Assert(copy.KnowsTopic("three", "storm") && copy.KnowsTopic("three", "tide"), "multi-hop gossip spread");
            Assert(!copy.TryCheckIn("one", "one"), "self check-in rejected");
        }
    }
}
