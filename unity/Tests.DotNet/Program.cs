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
            string npcs = File.ReadAllText(Path.Combine(repoRoot, "story", "example_npcs.json"));
            string scenarios = File.ReadAllText(Path.Combine(repoRoot, "story", "example_npc_scenarios.json"));

            // "npc-lab [runs]" prints how often each NPC picks each action, for tuning.
            if (args.Length > 0 && args[0] == "npc-lab")
                return PrintNpcLab(npcs, scenarios, args.Length > 1 ? int.Parse(args[1]) : 1000);

            RunSuite("mulberry32", TestMulberry32);
            RunSuite("story_runner", () => TestStoryRunner(exampleStory));
            RunSuite("cast_saves_refs", () => TestCastAndSaves(castScene));
            RunSuite("story_numbers", TestStoryNumbers);
            RunSuite("save_slot", TestSaveSlot);
            RunSuite("save_slot_recovery", TestSaveSlotRecovery);
            RunSuite("save_slot_contents", TestSaveSlotContents);
            RunSuite("restore_all_or_nothing", () => TestRestoreAllOrNothing(npcs));
            RunSuite("journal", TestJournal);
            RunSuite("activity_picker", TestActivityPicker);
            RunSuite("activity_picker_saves", TestActivityPickerSaves);
            RunSuite("social_memory", TestSocialMemory);
            RunSuite("npc_library_errors", () => TestNpcLibraryErrors(npcs, scenarios));
            RunSuite("npc_relationships", TestNpcRelationships);
            RunSuite("npc_perception", () => TestNpcPerception(npcs));
            RunSuite("npc_choice", () => TestNpcChoice(npcs, scenarios));
            RunSuite("npc_state_and_memory", () => TestNpcStateAndMemory(npcs));
            RunSuite("npc_replay_and_saves", () => TestNpcReplayAndSaves(npcs));
            RunSuite("npc_chain_limit", TestNpcChainLimit);
            RunSuite("npc_scenarios", () => TestNpcScenarios(npcs, scenarios));

            if (_failures == 0)
            {
                Console.WriteLine("ALL GAMEKIT.CORE C# TESTS PASSED (20/20)");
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

        private static void TestStoryNumbers()
        {
            var r = new StoryRunner();
            Assert(r.LoadStoryText(@"{ ""nodes"": {}, ""half"": 0.5, ""whole"": 2.0, ""list"": [1, -1.25] }"), "load");
            AssertEq("decimal in a story file", r.Data["half"], 0.5);
            Assert(r.Data["whole"] is long, "2.0 in a story file is a whole number");
            AssertEq("decimal in a list", r.Data["list"], new List<object> { 1L, -1.25 });

            Action<string, string, object> run = (op, key, arg) =>
                r.RunFx(new List<object> { new List<object> { op, key, arg } });
            r.State["trust"] = 0L;
            for (int i = 0; i < 9; i++) run("add", "trust", 0.5);
            AssertEq("0.5 added nine times", r.State["trust"], 4.5);
            run("add", "trust", 0.5);
            Assert(r.State["trust"] is long && (long)r.State["trust"] == 5, "a whole total is a whole number");
            run("add", "trust", 2L);
            AssertEq("whole add", r.State["trust"], 7L);
            run("floor", "trust", 7.5);
            AssertEq("decimal floor", r.State["trust"], 7.5);
            run("floor", "trust", 3L);
            AssertEq("floor keeps a higher decimal", r.State["trust"], 7.5);
            Assert(r.Errors.Count == 0, string.Join("; ", r.Errors));

            run("push", "trust", 1L);
            run("push_all", "trust", new List<object> { 1L });
            Assert(r.Errors.Count == 2 && r.Errors.All(e => e.Contains("'trust'")), "push onto a number is reported");
            AssertEq("push onto a number changes nothing", r.State["trust"], 7.5);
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

        private static void WithSlot(Action<string> body)
        {
            string prefix = Path.Combine(Path.GetTempPath(), "gamekit_slot_" + Guid.NewGuid().ToString("N") + ".");
            try
            {
                body(prefix);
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

        private static void Fill(string prefix, params string[] bodies)
        {
            var s = new SaveSlot(prefix);
            foreach (string body in bodies) Assert(s.SaveText(body), "test setup: save " + body);
        }

        private static FileStream Lock(string file)
        {
            return new FileStream(file, FileMode.Open, FileAccess.ReadWrite, FileShare.None);
        }

        // Each case: what loads, whether the problem is reported, and what the next save may replace.
        private static void TestSaveSlotRecovery()
        {
            WithSlot(p =>
            {
                Fill(p, "v1");
                var s = new SaveSlot(p);
                Assert(s.LoadText() == "v1" && !s.Recovered, "a slot saved once is healthy");
            });
            WithSlot(p =>
            {
                Fill(p, "v1", "v2", "v3", "v4");
                File.Delete(p + 1);
                var s = new SaveSlot(p);
                Assert(s.LoadText() == "v3" && s.Recovered, "newest missing: not reported");
                Assert(s.SaveText("v5") && s.LoadText() == "v5" && !s.Recovered, "newest missing: next save");
            });
            WithSlot(p =>
            {
                Fill(p, "v1", "v2", "v3", "v4");
                var s = new SaveSlot(p);
                using (Lock(p + 1))
                {
                    Assert(s.LoadText() == "v3" && s.Recovered, "newest locked: load");
                    Assert(!s.SaveText("v3b"), "newest locked: saved while locked");
                }
                Assert(!s.SaveText("v3b"), "newest locked: save replaced a newer save");
                Assert(s.LoadText() == "v4" && !s.Recovered, "newest locked: newest save lost");
                Assert(s.SaveText("v5") && s.LoadText() == "v5", "newest locked: loading again allows saving");
            });
            WithSlot(p =>
            {
                Fill(p, "v1", "v2", "v3", "v4");
                var s = new SaveSlot(p);
                using (Lock(p + 0))
                using (Lock(p + 1))
                    Assert(s.LoadText() == "" && s.Recovered, "both locked: load");
                Assert(!s.SaveText("new game") && s.LoadText() == "v4", "both locked: save replaced unseen saves");
            });
            WithSlot(p =>
            {
                Fill(p, "v1", "v2");
                File.WriteAllText(p + 0, "junk 0");
                File.WriteAllText(p + 1, "junk 1");
                var s = new SaveSlot(p);
                Assert(s.LoadText() == "" && s.Recovered, "both corrupt: load");
                Assert(!s.SaveText("new") && !new SaveSlot(p).SaveText("new"), "both corrupt: replaced unasked");
                Assert(File.ReadAllText(p + 0) == "junk 0" && File.ReadAllText(p + 1) == "junk 1", "both corrupt: files changed");
            });
            WithSlot(p =>
            {
                Fill(p, "v1", "v2", "v3");
                var a = new SaveSlot(p);
                var b = new SaveSlot(p);
                a.LoadText();
                b.LoadText();
                Assert(b.SaveText("b4"), "opened twice: first writer");
                Assert(!a.SaveText("a4") && b.SaveText("b5") && !a.SaveText("a4"), "opened twice: stale save reported success");
                Assert(a.LoadText() == "b5" && a.SaveText("a6") && b.LoadText() == "a6", "opened twice: works after loading");
            });
        }

        private static string StorySave(int version, string node)
        {
            var r = new StoryRunner { StoryName = "slots", SaveVersion = version };
            r.State["node"] = node;
            return r.ToSave();
        }

        private static void TestSaveSlotContents()
        {
            var runner = new StoryRunner { StoryName = "slots" };
            Func<string, SaveSlot> open = p => new SaveSlot(p) { Check = runner.CheckSave };
            string good = StorySave(1, "good");

            Assert(runner.CheckSave(good) == SaveCheck.Ok, "check: good");
            Assert(runner.CheckSave(StorySave(2, "x")) == SaveCheck.TooNew, "check: newer game");
            Assert(runner.CheckSave(good.Replace("\"gamekit_save\": 1", "\"gamekit_save\": 2")) == SaveCheck.TooNew, "check: newer format");
            Assert(runner.CheckSave("{\"half\":") == SaveCheck.Broken, "check: junk");
            Assert(runner.CheckSave(good.Replace("\"slots\"", "\"other\"")) == SaveCheck.Broken, "check: other story");
            Assert(runner.CheckSave(good.Replace("\"state\"", "\"stat\"")) == SaveCheck.Broken, "check: no state");
            Assert(runner.Errors.Count == 0, "checking a save is not an error");

            // Right checksum, broken contents: the previous save loads and is kept.
            WithSlot(p =>
            {
                Fill(p, good, "{\"half\":");
                var s = open(p);
                Assert(s.LoadText() == good && s.Status == SaveStatus.Recovered, "broken contents: previous save not offered");
                string next = StorySave(1, "next");
                Assert(s.Save(next) == SaveResult.Saved && File.ReadAllText(p + 0).Contains("good"), "broken contents: replaced the good save");
                Assert(s.LoadText() == next && s.Status == SaveStatus.Good, "broken contents: next save");
            });

            // Saves from a newer game stay until the player agrees, then go one at a time.
            WithSlot(p =>
            {
                Fill(p, StorySave(2, "late1"), StorySave(2, "late2"));
                var s = open(p);
                Assert(s.LoadText() == "" && s.Status == SaveStatus.TooNew, "newer game: load");
                for (int i = 0; i < 2; i++)
                    Assert(s.Save(good) == SaveResult.TooNew && open(p).Save(good) == SaveResult.TooNew, "newer game: replaced unasked");
                Assert(File.ReadAllText(p + 0).Contains("late1") && File.ReadAllText(p + 1).Contains("late2"), "newer game: files changed");
                Assert(s.Save(good, true) == SaveResult.Saved && File.ReadAllText(p + 1).Contains("late2"), "newer game: newest kept once agreed");
                Assert(s.LoadText() == good && s.Status == SaveStatus.Good && s.SaveText(good), "newer game: asked again");
            });
            WithSlot(p =>
            {
                Fill(p, good, StorySave(2, "late"));
                var s = open(p);
                Assert(s.LoadText() == "" && s.Status == SaveStatus.TooNew && !s.SaveText(good), "newer game over an older save");
            });

            WithSlot(p =>
            {
                var s = open(p);
                Assert(s.LoadText() == "" && s.Status == SaveStatus.Empty && !s.Recovered, "empty slot");
                Fill(p, good);
                Assert(s.Save(good) == SaveResult.ChangedOnDisk, "slot filled by someone else");
                Assert(s.Save(good, true) == SaveResult.Saved && s.Save(good) == SaveResult.Saved, "agreed after a change");
                File.WriteAllText(p + 0, "junk");
                File.WriteAllText(p + 1, "junk");
                Assert(s.Save(good) == SaveResult.Unreadable, "both corrupt: result");
                s.LoadText();
                Assert(s.Status == SaveStatus.Unreadable, "both corrupt: status");
                Assert(s.Save(good, true) == SaveResult.Saved && s.LoadText() == good, "both corrupt: agreed");
                Assert(s.Save("") == SaveResult.Failed, "empty body");
                using (Lock(p + 0))
                    Assert(s.Save(good, true) == SaveResult.Unreadable, "locked: agreeing can't help");
            });
        }

        private static void ExpectWholeRestore(string what, Dictionary<string, object> good, Func<Dictionary<string, object>> snapshot,
            Action<Dictionary<string, object>> restore, params string[] optional)
        {
            string before = StoryJson.Stringify(snapshot());
            foreach (string key in good.Keys)
            {
                if (optional.Contains(key)) continue;
                foreach (bool isNull in new[] { false, true })
                {
                    var bad = (Dictionary<string, object>)StoryJson.DeepCopy(good);
                    if (isNull) bad[key] = null;
                    else bad.Remove(key);
                    bool threw = false;
                    try { restore(bad); }
                    catch (Exception) { threw = true; }
                    string how = what + (isNull ? " with null " : " without ") + key;
                    Assert(threw, how + " was accepted");
                    Assert(StoryJson.Stringify(snapshot()) == before, how + " was half loaded");
                }
            }
            restore(good);
            AssertEq(what + " after a good restore", snapshot(), good);
        }

        private static void TestRestoreAllOrNothing(string npcs)
        {
            var m = new SocialMemory();
            m.Enter("a");
            m.TryCheckIn("one", "two", "storm");
            m.Adjust("one", "two", 2);
            var m2 = new SocialMemory();
            m2.Enter("b");
            m2.Enter("c");
            ExpectWholeRestore("social memory", m.Snapshot(), m2.Snapshot, m2.Restore);

            var options = new List<Dictionary<string, object>> { new Dictionary<string, object> { { "id", "a" }, { "cooldown", 3.0 } } };
            var a = new ActivityPicker(1);
            a.Choose("work", options);
            var a2 = new ActivityPicker(2);
            a2.Advance(50.0);
            a2.NotifyEvent("call", 9.0);
            a2.Choose("rest", options);
            ExpectWholeRestore("activity picker", a.Snapshot(), a2.Snapshot, a2.Restore);

            var library = LoadNpcs(npcs);
            var s = new NpcSim(library, 1);
            s.Add(Mara);
            s.Add(Foil);
            Provoke(s, 0, 5);
            var s2 = new NpcSim(library, 2);
            s2.Add(Foil);
            Provoke(s2, 0, 9);
            var saved = s.Snapshot();
            string before = StoryJson.Stringify(s2.Snapshot());
            var gone = (Dictionary<string, object>)StoryJson.DeepCopy(saved);
            ((Dictionary<string, object>)((List<object>)gone["minds"])[1])["profile"] = "REMOVED";
            bool threw = false;
            try { s2.Restore(gone); }
            catch (Exception) { threw = true; }
            Assert(threw && StoryJson.Stringify(s2.Snapshot()) == before, "removed profile was half loaded");
            ExpectWholeRestore("npc sim", saved, s2.Snapshot, s2.Restore, "last_chain", "chains");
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

        private static void TestActivityPickerSaves()
        {
            var options = new List<Dictionary<string, object>>
            {
                new Dictionary<string, object> { { "id", "a" }, { "cooldown", 3.5 } },
                new Dictionary<string, object> { { "id", "b" }, { "weight", 2.0 }, { "cooldown", 1.0 } },
                new Dictionary<string, object> { { "id", "c" } },
                new Dictionary<string, object> { { "id", "reply" }, { "event", "call" }, { "priority", 5L } }
            };
            Func<ActivityPicker, int, int, List<object>> play = (p, from, to) =>
            {
                var picks = new List<object>();
                for (int i = from; i < to; i++)
                {
                    if (i % 7 == 0) p.NotifyEvent("call", 2.0);
                    p.Advance(0.5);
                    object id;
                    picks.Add(p.Choose(i % 2 == 0 ? "host" : "guest", options).TryGetValue("id", out id) ? id : "");
                }
                return picks;
            };
            for (int cut = 1; cut < 40; cut++)
            {
                var whole = play(new ActivityPicker(5), 0, 60);
                var first = new ActivityPicker(5);
                play(first, 0, cut);
                first.NotifyEvent("call", 3.0);
                var control = new ActivityPicker(5);
                play(control, 0, cut);
                control.NotifyEvent("call", 3.0);

                var loaded = new ActivityPicker(999);
                loaded.NotifyEvent("stale", 100.0);
                loaded.Restore((Dictionary<string, object>)StoryJson.Parse(StoryJson.Stringify(first.Snapshot())));
                AssertEq("snapshot after load at " + cut, loaded.Snapshot(), first.Snapshot());
                AssertEq("picks after load at " + cut, play(loaded, cut, 60), play(control, cut, 60));
                Assert(whole.Distinct().Count() >= 4, "test should pick every option");
            }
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

        private const string Mara = "ORG-0001";
        private const string Foil = "EX-FOIL";

        private static NpcLibrary LoadNpcs(string json)
        {
            NpcLibrary library;
            List<string> errors;
            Assert(NpcLibrary.TryLoad(json, out library, out errors), "npc file: " + string.Join("; ", errors));
            return library;
        }

        private static NpcScenarioLab LoadLab(string npcs, string scenarios)
        {
            NpcScenarioLab lab;
            List<string> errors;
            Assert(NpcScenarioLab.TryLoad(LoadNpcs(npcs), scenarios, out lab, out errors), "scenario file: " + string.Join("; ", errors));
            return lab;
        }

        private static string Replace(string text, string from, string to)
        {
            Assert(text.Contains(from), "test setup: '" + from + "' is not in the example file");
            return text.Replace(from, to);
        }

        private static void ExpectNpcError(string json, string expected)
        {
            NpcLibrary library;
            List<string> errors;
            Assert(!NpcLibrary.TryLoad(json, out library, out errors), "accepted a file with: " + expected);
            Assert(errors.Any(e => e.Contains(expected)), "wanted '" + expected + "', got: " + string.Join("; ", errors));
        }

        private static List<NpcEvent> Listen(NpcSim sim)
        {
            var log = new List<NpcEvent>();
            sim.Emitted += e => log.Add(e);
            return log;
        }

        private static void TestNpcLibraryErrors(string npcs, string scenarios)
        {
            LoadLab(npcs, scenarios);
            ExpectNpcError("{", "invalid JSON");
            ExpectNpcError("[]", "top level must be an object");
            ExpectNpcError(Replace(npcs, "\"extraversion\": 6", "\"extravrsion\": 6"), "unknown name 'extravrsion' in traits");
            ExpectNpcError(Replace(npcs, "\"extraversion\": 6", "\"extraversion\": 60"), "must be 0 to 10");
            ExpectNpcError(Replace(npcs, "\"motive\": \"security\"", "\"motive\": \"saftey\""), "motive 'saftey' is not a goal");
            ExpectNpcError(Replace(npcs, "\"appraisal\"", "\"apraisal\""), "unknown key 'apraisal'");
            ExpectNpcError(Replace(npcs, "audience == 'public'", "audiance == 'public'"), "unknown name 'audiance'");
            ExpectNpcError(Replace(npcs, "audience == 'public'", "rel('trsut') > 5"), "unknown name 'trsut' in rel()");
            ExpectNpcError(Replace(npcs, "audience == 'public'", "audience =="), "bad condition");
            ExpectNpcError(Replace(npcs, "\"never\": [\"lie_for_them\"]", "\"never\": [\"lye\"]"), "never lists unknown action 'lye'");
            ExpectNpcError(Replace(npcs, Foil, Mara), "duplicate profile id");

            NpcScenarioLab lab;
            List<string> errors;
            string typo = Replace(scenarios, "\"type\": \"harm_revealed\"", "\"type\": \"harm_reveeled\"");
            Assert(!NpcScenarioLab.TryLoad(LoadNpcs(npcs), typo, out lab, out errors)
                && errors.Any(e => e.Contains("no rule reacts to 'harm_reveeled'")), "scenario event typo reported");
        }

        private static void TestNpcRelationships()
        {
            var r = new NpcRelationships();
            Assert(r.Get("a", "b", "trust") == 50.0 && r.Get("a", "b", "resentment") == 0.0, "stranger values");
            Assert(r.Adjust("a", "b", "trust", 30.0) == 30.0, "trust moves");
            Assert(r.Get("b", "a", "trust") == 50.0, "one-way");
            Assert(r.Adjust("a", "b", "trust", 90.0) == 20.0 && r.Get("a", "b", "trust") == 100.0, "stops at 100");
            Assert(r.Adjust("a", "b", "fear", -5.0) == 0.0, "stops at 0");
            r.Set("a", "b", "affection", 80.0);
            r.Set("a", "b", "rivalry", 90.0);
            Assert(r.Get("a", "b", "affection") == 80.0, "axes are independent");
            var saved = r.Snapshot();
            r.Set("a", "b", "affection", 10.0);
            r.Restore(saved);
            r.Set("a", "b", "rivalry", 0.0);
            Assert(r.Get("a", "b", "affection") == 80.0, "restored");
            r.Restore(saved);
            Assert(r.Get("a", "b", "rivalry") == 90.0, "snapshot is a separate copy");
            bool threw = false;
            try { r.Get("a", "b", "trsut"); }
            catch (ArgumentException) { threw = true; }
            Assert(threw, "misspelled axis is an error");
        }

        private static void TestNpcPerception(string npcs)
        {
            var library = LoadNpcs(npcs);

            // Nobody who wasn't there learns of an event.
            var sim = new NpcSim(library, 1);
            var log = Listen(sim);
            sim.Add(Mara);
            sim.Raise(new SimEvent { Type = "promise_broken", Actor = "friend", Target = "someone" });
            sim.Step();
            Assert(log.Count == 0 && sim.Relationships.Get(Mara, "friend", "trust") == 50.0, "unseen event changed something");

            // Being the target counts in full; only hearing of it counts half.
            sim.Raise(new SimEvent { Type = "promise_broken", Actor = "friend", Target = Mara });
            sim.Raise(new SimEvent { Type = "promise_broken", Actor = "stranger", Target = "x", ToldTo = new List<string> { Mara } });
            sim.Step();
            Assert(sim.Relationships.Get(Mara, "friend", "trust") == 30.0, "target loses 20 trust");
            Assert(sim.Relationships.Get(Mara, "stranger", "trust") == 40.0, "hearsay loses 10 trust");
            Assert(sim.Relationships.Get("friend", Mara, "trust") == 50.0, "other direction untouched");

            // An NPC that ignores hearsay learns nothing from it.
            var deaf = new NpcSim(LoadNpcs(Replace(npcs, "\"name\": \"Mara Venn\"",
                "\"name\": \"Mara Venn\", \"perceives\": [\"target\", \"witness\"]")), 1);
            deaf.Add(Mara);
            deaf.Raise(new SimEvent { Type = "promise_broken", Actor = "stranger", ToldTo = new List<string> { Mara } });
            deaf.Step();
            Assert(deaf.Relationships.Get(Mara, "stranger", "trust") == 50.0, "perceives list respected");

            // The same fact matters when visible and has no effect when hidden.
            Assert(HarmAppraisal(library, true, false) == "i_hurt_someone", "visible fact used");
            Assert(HarmAppraisal(library, false, true) == "i_am_being_blamed", "hidden fact leaked to the NPC");
            Assert(HarmAppraisal(library, false, false) == "i_am_being_blamed", "missing fact");

            // An invisible action reaches nobody; a visible one reaches the person it answers next tick.
            Assert(ActionSeenByFoil(npcs, "hide_disagreement") == 0, "hidden disagreement was noticed");
            Assert(ActionSeenByFoil(npcs, "refuse_openly") == 1, "open refusal was missed");
        }

        private static string HarmAppraisal(NpcLibrary library, bool visible, bool hidden)
        {
            var sim = new NpcSim(library, 1);
            var log = Listen(sim);
            sim.Add(Mara);
            var e = new SimEvent { Type = "harm_revealed", Actor = "coworker", Target = Mara };
            if (visible) e.Facts["credible"] = true;
            if (hidden) e.HiddenFacts["credible"] = true;
            sim.Raise(e);
            sim.Step();
            return (string)log.Single(x => x.Type == NpcEvent.Appraised).Data["appraisal"];
        }

        private static int ActionSeenByFoil(string npcs, string action)
        {
            var sim = new NpcSim(LoadNpcs(npcs), 1);
            var log = Listen(sim);
            sim.Add(Mara);
            sim.Add(Foil);
            sim.CanAct = (who, what) => what == action;
            sim.Raise(new SimEvent { Type = "unfair_order", Actor = Foil, Target = Mara });
            sim.Step();
            Assert(log.Count(e => e.Type == NpcEvent.Acted) == 1, action + " was not taken");
            Assert(!log.Any(e => e.Npc == Foil), "action was perceived in the tick it happened");
            sim.Step();
            return log.Count(e => e.Npc == Foil && e.Type == NpcEvent.Perceived && (string)e.Data["event"] == action);
        }

        private static void TestNpcChoice(string npcs, string scenarios)
        {
            // With variety 0 the best-scoring action always wins.
            var fixedLab = LoadLab(Replace(npcs, "\"name\": \"Mara Venn\"", "\"name\": \"Mara Venn\", \"variety\": 0"), scenarios);
            var sure = fixedLab.RunMany("SCN-013", Mara, 50);
            Assert(sure.FirstActions.Count == 1, "variety 0 gave more than one action");

            // Reported chances match what really happens over many seeds.
            var lab = LoadLab(npcs, scenarios);
            var acted = lab.Run("SCN-013", Mara, 1).Events.First(e => e.Type == NpcEvent.Acted);
            var report = lab.RunMany("SCN-013", Mara, 1000);
            var chances = (Dictionary<string, object>)acted.Data["options"];
            Assert(Math.Abs(chances.Values.Sum(v => (double)v) - 1.0) < 1e-9, "chances add to 1");
            foreach (var kv in chances)
                Assert(Math.Abs((double)kv.Value - report.Share(kv.Key)) < 0.05, kv.Key + ": chance "
                    + kv.Value + " but happened " + report.Share(kv.Key));

            // Feelings toward the person change the odds, in the expected direction.
            Assert(ChanceOf(npcs, "refuse_openly", "fear", 90.0) < ChanceOf(npcs, "refuse_openly", "fear", 0.0), "fear should lower open refusal");
            Assert(ChanceOf(npcs, "comply", "fear", 90.0) > ChanceOf(npcs, "comply", "fear", 0.0), "fear should raise compliance");

            // Someone who prizes autonomy gives in less than the same person would without that goal.
            string meek = Replace(npcs, "\"autonomy\": 0.9", "\"autonomy\": 0.0");
            Assert(ChanceOf(npcs, "comply", "fear", 40.0) < ChanceOf(meek, "comply", "fear", 40.0), "goals should steer the choice");

            // A "never" action is blocked however likely it would otherwise be.
            var favor = lab.Run("SCN-005", Foil, 1).Events.First(e => e.Type == NpcEvent.Acted);
            Assert((string)((Dictionary<string, object>)favor.Data["blocked"])["lie_for_them"] == "never", "never list");

            // No possible action is reported, not forced. Low energy blocks costly actions.
            var sim = new NpcSim(LoadNpcs(npcs), 1);
            var log = Listen(sim);
            sim.Add(Mara).Energy = 0.0;
            sim.CanAct = (who, action) => action == "demonstrate_competence";
            sim.Raise(new SimEvent { Type = "competence_challenged", Actor = "client", Target = Mara });
            sim.Step();
            var held = log.Single(e => e.Type == NpcEvent.Held);
            var blocked = (Dictionary<string, object>)held.Data["blocked"];
            Assert((string)blocked["demonstrate_competence"] == "energy" && (string)blocked["persuade"] == "not possible", "block reasons");
            Assert(!log.Any(e => e.Type == NpcEvent.Acted), "blocked NPC still acted");
        }

        private static double ChanceOf(string npcs, string action, string axis, double value)
        {
            var sim = new NpcSim(LoadNpcs(npcs), 1);
            var log = Listen(sim);
            sim.Add(Mara);
            sim.Relationships.Set(Mara, "supervisor", axis, value);
            sim.Raise(new SimEvent { Type = "unfair_order", Actor = "supervisor", Target = Mara });
            sim.Step();
            return (double)((Dictionary<string, object>)log.Single(e => e.Type == NpcEvent.Acted).Data["options"])[action];
        }

        private static void TestNpcStateAndMemory(string npcs)
        {
            // One bad moment raises stress, which then settles back to the NPC's own baseline.
            var sim = new NpcSim(LoadNpcs(npcs), 3);
            var mara = sim.Add(Mara);
            sim.Raise(new SimEvent { Type = "unfair_order", Actor = "supervisor", Target = Mara });
            sim.Step();
            double peak = mara.Stress;
            Assert(peak > 35.0 && mara.Feels("anger") > 0.2 && mara.CurrentGoal == "autonomy", "event was felt");
            sim.Step();
            Assert(mara.Stress < peak, "stress starts to settle");
            for (int i = 0; i < 100; i++) sim.Step();
            Assert(Math.Abs(mara.Stress - 20.0) < 0.01 && mara.Feels("anger") < 0.01, "back to baseline");
            Assert(sim.Relationships.Get(Mara, "supervisor", "resentment") == 15.0, "the relationship change stays");

            // Repeated apologies stop working, and each person is remembered separately.
            for (int i = 0; i < 4; i++)
            {
                sim.Raise(new SimEvent { Type = "apologized_to", Actor = "old_partner", Target = Mara });
                sim.Step();
            }
            Assert(mara.Times("old_partner", "apologized_to") == 4 && mara.Times("friend", "apologized_to") == 0, "memory counts");
            Assert(sim.Relationships.Get(Mara, "old_partner", "trust") == 62.0, "only the first two apologies add trust");
            sim.Raise(new SimEvent { Type = "apologized_to", Actor = "friend", Target = Mara });
            sim.Step();
            Assert(sim.Relationships.Get(Mara, "friend", "trust") == 56.0, "a different person's first apology still counts");
            Assert(sim.Errors.Count == 0, string.Join("; ", sim.Errors));
        }

        private static void Provoke(NpcSim sim, int from, int to)
        {
            string[] types = { "unfair_order", "competence_challenged", "apologized_to", "suspicious_behavior", "harm_revealed" };
            for (int i = from; i < to; i++)
            {
                bool maraActs = i % 2 == 0;
                sim.Raise(new SimEvent
                {
                    Type = types[i % types.Length], Actor = maraActs ? Mara : Foil, Target = maraActs ? Foil : Mara,
                    Audience = "public", Witnesses = new List<string> { "coworker" }
                });
                sim.Step();
            }
        }

        private static void TestNpcReplayAndSaves(string npcs)
        {
            var library = LoadNpcs(npcs);
            Func<long, NpcSim> make = seed =>
            {
                var s = new NpcSim(library, seed);
                s.Add(Mara);
                s.Add(Foil);
                return s;
            };
            var a = make(7);
            var b = make(7);
            var c = make(8);
            var logA = Listen(a);
            var logB = Listen(b);
            var logC = Listen(c);
            Provoke(a, 0, 40);
            Provoke(b, 0, 20);
            Provoke(c, 0, 40);
            Assert(!logA.Select(e => e.ToString()).SequenceEqual(logC.Select(e => e.ToString())), "seed has no effect");

            // Save half way (with an action still waiting to be perceived), load elsewhere, play on.
            string save = StoryJson.Stringify(b.Snapshot());
            Assert(((List<object>)b.Snapshot()["queue"]).Count > 0, "test should save with an event waiting");
            var loaded = new NpcSim(library, 999);
            loaded.Restore((Dictionary<string, object>)StoryJson.Parse(save));
            var logLoaded = Listen(loaded);
            Provoke(loaded, 20, 40);
            var joined = logB.Concat(logLoaded).Select(e => e.ToString()).ToList();
            Assert(logA.Select(e => e.ToString()).SequenceEqual(joined), "saved and loaded run differs from the unbroken run");
            AssertEq("final state", loaded.Snapshot(), a.Snapshot());
            Assert(a.Errors.Count == 0, string.Join("; ", a.Errors));
        }

        private static void TestNpcChainLimit()
        {
            const int count = 5;
            const string rule = @"{ ""id"": ""r"", ""trigger"": ""shout"", ""roles"": [""target"", ""witness""],
                ""appraisal"": ""noise"", ""motive"": ""order"", ""strategies"": [{ ""action"": ""shout"" }] }";
            string profiles = string.Join(",", Enumerable.Range(0, count)
                .Select(i => "{ \"id\": \"n" + i + "\", \"goals\": { \"order\": 1 } }"));
            var library = LoadNpcs("{ \"profiles\": [" + profiles + "], \"rules\": [" + rule + "] }");
            Func<NpcSim> make = () =>
            {
                var s = new NpcSim(library, 1);
                for (int i = 0; i < count; i++) s.Add("n" + i);
                return s;
            };
            Action<NpcSim> shout = s => s.Raise(new SimEvent
            {
                Type = "shout", Actor = "player", Target = "n0", Witnesses = new List<string> { "n1", "n2", "n3", "n4" }
            });

            // Everyone answers everyone's shouts: without a limit this grows fourfold every tick.
            var sim = make();
            var log = Listen(sim);
            shout(sim);
            for (int t = 0; t < 8; t++) sim.Step();
            Func<int> acted = () => log.Count(e => e.Type == NpcEvent.Acted);
            Assert(acted() == count * sim.MaxActionsPerChain, "one shout caused " + acted() + " actions");
            Assert(log.Any(e => e.Type == NpcEvent.Held
                && (string)((Dictionary<string, object>)e.Data["blocked"])["shout"] == "chain limit"), "the limit is reported");
            Assert(((List<object>)sim.Snapshot()["queue"]).Count == 0, "the chain ends");

            // A new event from the game starts a fresh chain.
            shout(sim);
            for (int t = 0; t < 8; t++) sim.Step();
            Assert(acted() == 2 * count * sim.MaxActionsPerChain, "a new event gets its own limit");

            // The count so far is saved, so loading in the middle of a chain can't extend it.
            var saved = make();
            var before = Listen(saved);
            shout(saved);
            saved.Step();
            var loaded = make();
            loaded.Restore((Dictionary<string, object>)StoryJson.Parse(StoryJson.Stringify(saved.Snapshot())));
            var after = Listen(loaded);
            for (int t = 0; t < 7; t++) loaded.Step();
            Assert(before.Concat(after).Count(e => e.Type == NpcEvent.Acted) == count * loaded.MaxActionsPerChain,
                "the limit survives a save");
        }

        private static void TestNpcScenarios(string npcs, string scenarios)
        {
            var lab = LoadLab(npcs, scenarios);
            const int runs = 500;
            foreach (var scenario in lab.Scenarios)
            {
                var mara = lab.RunMany(scenario.Id, Mara, runs);
                var foil = lab.RunMany(scenario.Id, Foil, runs);
                foreach (var report in new[] { mara, foil })
                {
                    Assert(report.Errors.Count == 0, scenario.Id + ": " + string.Join("; ", report.Errors));
                    Assert(report.Share("(none)") == 0.0 && report.Share("(held)") == 0.0, scenario.Id + ": no response");
                }
                Assert(mara.FirstActions.Values.Count(n => n >= runs / 20) >= 2, scenario.Id + ": Mara has only one likely response");
                double gap = mara.FirstActions.Keys.Union(foil.FirstActions.Keys)
                    .Sum(k => Math.Abs(mara.Share(k) - foil.Share(k))) / 2.0;
                Assert(gap >= 0.15, scenario.Id + ": the two NPCs act nearly the same (" + gap + ")");
            }
            Assert(lab.RunMany("SCN-005", Foil, runs).Share("lie_for_them") == 0.0, "foil never lies for a friend");
        }

        private static int PrintNpcLab(string npcs, string scenarios, int runs)
        {
            var library = LoadNpcs(npcs);
            var lab = LoadLab(npcs, scenarios);
            foreach (var scenario in lab.Scenarios)
            {
                Console.WriteLine(scenario.Id + " " + scenario.Situation);
                foreach (var profile in library.Profiles.Values)
                {
                    var report = lab.RunMany(scenario.Id, profile.Id, runs);
                    var parts = report.FirstActions.OrderByDescending(kv => kv.Value)
                        .Select(kv => kv.Key + " " + (100.0 * kv.Value / runs).ToString("0.0") + "%");
                    Console.WriteLine("  " + profile.Name + ": " + string.Join(", ", parts));
                    foreach (string error in report.Errors) Console.WriteLine("  ERROR " + error);
                }
            }
            return 0;
        }
    }
}
