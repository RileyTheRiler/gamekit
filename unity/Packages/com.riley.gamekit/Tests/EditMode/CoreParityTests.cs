using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using GameKit.Core;
using GameKit.Editor;
using GameKit.Unity;
using NUnit.Framework;
using UnityEngine;

namespace GameKit.Tests
{
    public sealed class CoreParityTests
    {
        [Test]
        public void Mulberry32_MatchesKnownVector()
        {
            var rng = new Mulberry32(1);
            Assert.That(rng.Next(), Is.EqualTo(0.6270739405881613).Within(1e-12));
        }

        [Test]
        public void SaveSlot_RotatesAndRecoversCorruption()
        {
            string prefix = Path.Combine(Path.GetTempPath(), "gk_unity_slot_" + Guid.NewGuid().ToString("N") + ".");
            try
            {
                var slot = new SaveSlot(prefix);
                Assert.AreEqual("", slot.LoadText());
                Assert.IsTrue(slot.SaveText("first"));
                Assert.IsTrue(slot.SaveText("second"));
                Assert.IsTrue(slot.SaveText("third"));

                var reopened = new SaveSlot(prefix);
                Assert.AreEqual("third", reopened.LoadText());
                File.WriteAllText(prefix + reopened.Latest, "corrupted");
                Assert.AreEqual("second", reopened.LoadText());
                Assert.IsTrue(reopened.Recovered);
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

        [Test]
        public void Journal_PreservesAnnotationsAcrossUpdates()
        {
            var j = new Journal();
            j.Put("History", "a", "First", "Original");
            j.Annotate("History", "a", "Private");
            j.Put("History", "a", "First", "Updated");
            var snap = j.Snapshot();
            j.Annotate("History", "a", "");
            j.Restore(snap);
            Assert.AreEqual("Private", j.Annotation("History", "a"));
        }

        [Test]
        public void SocialMemory_ClampsAndRoundTrips()
        {
            var m = new SocialMemory();
            m.Enter("a");
            Assert.IsTrue(m.Remember("one", "gift"));
            Assert.IsFalse(m.Remember("one", "gift"));
            m.Adjust("one", "two", 5);
            Assert.AreEqual(3, m.Affinity("one", "two"));
            Assert.AreEqual(0, m.Affinity("two", "one"));
        }

        [Test]
        public void ActivityPicker_DeterministicAndRespectsPriority()
        {
            var a = new ActivityPicker(14);
            var b = new ActivityPicker(14);
            var pair = new List<Dictionary<string, object>>
            {
                new Dictionary<string, object> { { "id", "a" } },
                new Dictionary<string, object> { { "id", "b" } }
            };
            var pickA = a.Choose("work", pair);
            var pickB = b.Choose("work", pair);
            Assert.AreEqual(pickA["id"], pickB["id"]);
            Assert.AreNotEqual(pickA["id"], a.Choose("work", pair)["id"]);
        }

        [Test]
        public void WalkArea_PlansAroundObstacleAndPullsStraight()
        {
            var go = new GameObject("WalkTest");
            try
            {
                var walk = go.AddComponent<WalkArea>();
                walk.Limits = new Rect(-5f, -5f, 10f, 10f);
                walk.Obstacles.Add(new Rect(-1f, -1f, 2f, 2f));

                Assert.IsTrue(walk.PlanTo(new Vector3(-3f, 0f, -3f), new Vector3(3f, 0f, -3f)));
                Assert.AreEqual(1, walk.Path.Count);

                Vector3 from = new Vector3(-3f, 0f, 0f);
                Vector3 to = new Vector3(3f, 0f, 0f);
                Assert.IsFalse(walk.ClearLine(from, to));
                Assert.IsTrue(walk.PlanTo(from, to));
                Assert.GreaterOrEqual(walk.Path.Count, 2);

                Vector3 prev = from;
                for (int i = 0; i < walk.Path.Count; i++)
                {
                    Assert.IsTrue(walk.ClearLine(prev, walk.Path[i]), "segment " + i + " blocked");
                    prev = walk.Path[i];
                }
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(go);
            }
        }

        [Test]
        public void WalkArea_NeverPlansThroughAnObstacleCorner()
        {
            var go = new GameObject("WalkCornerTest");
            var actor = new GameObject("Walker");
            try
            {
                var walk = go.AddComponent<WalkArea>();
                walk.Limits = new Rect(-5f, -5f, 10f, 10f);
                walk.Obstacles.Add(new Rect(-1f, -1f, 2f, 2f));

                Assert.IsFalse(walk.ClearLine(new Vector3(-3f, 0f, -3f), new Vector3(3f, 0f, 3f)), "corner to corner");
                Assert.IsFalse(walk.ClearLine(new Vector3(3f, 0f, -3f), new Vector3(-3f, 0f, 3f)), "other corners");
                Assert.IsFalse(walk.ClearLine(new Vector3(-1f, 0f, -3f), new Vector3(-1f, 0f, 3f)), "along the blocked edge");
                Assert.IsTrue(walk.ClearLine(new Vector3(1f, 0f, -3f), new Vector3(1f, 0f, 3f)), "along the open edge");
                Assert.IsTrue(walk.ClearLine(new Vector3(-3f, 0f, -3f), new Vector3(3f, 0f, -3f)), "open floor");

                // Every whole-metre pair on two sides of the block must be walkable to the end.
                for (int a = -4; a <= 4; a++)
                {
                    for (int b = -4; b <= 4; b++)
                    {
                        var goal = new Vector3(b, 0f, 3f);
                        actor.transform.position = new Vector3(a, 0f, -3f);
                        Assert.IsTrue(walk.PlanTo(actor.transform.position, goal));
                        for (int i = 0; i < 400 && walk.Path.Count > 0; i++)
                            walk.MoveActor(actor.transform, Vector2.zero, 0.05f);
                        Assert.Less((actor.transform.position - goal).magnitude, 0.1f, a + " to " + b + " got stuck");
                    }
                }
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(go);
                UnityEngine.Object.DestroyImmediate(actor);
            }
        }

        [Test]
        public void CastDirector_SummonFinishesWithBlockedAndUnreachableSeats()
        {
            var root = new GameObject("CastSeatTest");
            var npcA = new GameObject("NpcA");
            var npcB = new GameObject("NpcB");
            try
            {
                var walk = root.AddComponent<WalkArea>();
                walk.Limits = new Rect(-5f, -5f, 10f, 10f);
                walk.Obstacles.Add(new Rect(-0.4f, -0.4f, 0.8f, 0.8f)); // a chair
                walk.Obstacles.Add(new Rect(2f, -5f, 0.5f, 10f));       // a wall across the room

                var director = root.AddComponent<CastDirector>();
                director.WalkArea = walk;
                npcA.transform.position = new Vector3(-3f, 0f, -3f);
                npcB.transform.position = new Vector3(-3f, 0f, 3f);
                var chair = new Vector3(0f, 0f, 0f);
                director.Register("a", npcA.transform, chair);
                director.Register("b", npcB.transform, new Vector3(4f, 0f, 0f));

                int finished = 0;
                var missed = new List<string>();
                director.AllMembersSeated += () => finished++;
                director.SeatUnreachable += id => missed.Add(id);
                director.SummonAll(new Vector3(0f, 0f, 4f));
                float biggestStep = 0f;
                for (int i = 0; i < 400 && !director.AllSeated; i++)
                {
                    Vector3 before = npcA.transform.position;
                    director.Step(0.05f);
                    biggestStep = Mathf.Max(biggestStep, (npcA.transform.position - before).magnitude);
                }

                Assert.AreEqual(1, finished, "the summon should finish");
                CollectionAssert.AreEqual(new[] { "b" }, missed);
                Assert.Less((npcA.transform.position - chair).magnitude, 0.1f, "A should sit on the chair");
                Assert.Less(biggestStep, 0.2f, "A should step onto the chair, not jump");
                Assert.Less((npcB.transform.position - new Vector3(-3f, 0f, 3f)).magnitude, 0.01f, "B should stay put");

                // Someone sitting on furniture must be able to get up and go to an open seat.
                director.DismissSummon();
                var open = new Vector3(-3f, 0f, -3f);
                director.SummonAll(Vector3.zero, new Dictionary<string, Vector3> { { "a", open }, { "b", new Vector3(-3f, 0f, 2f) } });
                for (int i = 0; i < 400 && !director.AllSeated; i++)
                    director.Step(0.05f);
                Assert.AreEqual(2, finished, "the second summon should finish");
                Assert.AreEqual(1, missed.Count, "both second seats are reachable");
                Assert.Less((npcA.transform.position - open).magnitude, 0.1f, "A should leave the chair");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(root);
                UnityEngine.Object.DestroyImmediate(npcA);
                UnityEngine.Object.DestroyImmediate(npcB);
            }
        }

        [Test]
        public void MoodPresets_AppliesAllFourPalettesAndVolume()
        {
            var go = new GameObject("MoodTest");
            try
            {
                var mood = go.AddComponent<MoodPresets>();
                foreach (string name in new[] { "golden_hour", "overcast_rain", "moonlit_night", "warm_interior" })
                {
                    mood.BlendTo(name, 0f);
                    Assert.IsTrue(RenderSettings.fog);
                    Assert.Greater(RenderSettings.fogDensity, 0f);
                    Assert.IsNotNull(mood.PostVolume);
                    Assert.IsNotNull(mood.PostVolume.sharedProfile);
                }
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(go);
            }
        }

        [Test]
        public void MaterialLibrary_LoadsAllGameKitUrpShaders()
        {
            var lib = new MaterialLibrary();
            var wet = lib.Get("wet_stone");
            var stone = lib.Get("stone");
            var wood = lib.Get("wood");
            var plaster = lib.Get("plaster");
            var foliage = lib.Get("foliage");
            var metal = lib.Get("metal");

            Assert.IsNotNull(wet);
            Assert.AreEqual("GameKit/WetGround", wet.shader.name);
            Assert.AreEqual("GameKit/TriplanarSurface", stone.shader.name);
            Assert.AreEqual("GameKit/TriplanarSurface", wood.shader.name);
            Assert.AreEqual("GameKit/TriplanarSurface", plaster.shader.name);
            Assert.AreEqual("GameKit/FoliageSway", foliage.shader.name);
            Assert.IsNotNull(metal);
            Assert.AreSame(stone, lib.Get("stone"), "unmodified preset should be cached");
        }

        [Test]
        public void CameraMoves_ShotAndFollowMoveTowardTarget()
        {
            var go = new GameObject("CamTest");
            try
            {
                CameraMoves.Shot(go.transform, new Vector3(0f, 5f, -8f), Vector3.zero);
                Assert.AreEqual(new Vector3(0f, 5f, -8f), go.transform.position);
                Assert.Greater(Vector3.Dot(go.transform.forward, (Vector3.zero - go.transform.position).normalized), 0.99f);

                Vector3 before = go.transform.position;
                CameraMoves.Follow(go.transform, new Vector3(4f, 0f, 2f), new Vector3(0f, 5f, -8f), 0.25f);
                Assert.Greater(go.transform.position.x, before.x);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(go);
            }
        }

        [Test]
        public void PauseMenu_TogglesTimeScaleAndPagesCleanly()
        {
            float savedScale = Time.timeScale;
            var go = new GameObject("PauseTest");
            try
            {
                Time.timeScale = 1f;
                var menu = go.AddComponent<PauseMenu>();
                menu.Open("journal");
                Assert.IsTrue(menu.IsOpen);
                Assert.AreEqual("journal", menu.Page);
                Assert.AreEqual(0f, Time.timeScale);

                menu.Home("Saved");
                Assert.AreEqual("home", menu.Page);
                Assert.AreEqual("Saved", menu.StatusMessage);

                menu.Close();
                Assert.IsFalse(menu.IsOpen);
                Assert.AreEqual(1f, Time.timeScale);
            }
            finally
            {
                Time.timeScale = savedScale;
                UnityEngine.Object.DestroyImmediate(go);
            }
        }

        [Test]
        public void AssetCheck_ValidatesGoodAndRejectsBrokenGlbFixtures()
        {
            var ok = AssetCheck.CheckAsset("Assets/Fixtures/figure_ok.glb");
            Assert.IsTrue(ok.Passed, "figure_ok.glb failed: " + string.Join("; ", ok.Errors));

            var crate = AssetCheck.CheckAsset("Assets/Fixtures/crate_ok.glb", new AssetCheck.Rules { IsProp = true });
            Assert.IsTrue(crate.Passed, "crate_ok.glb failed: " + string.Join("; ", crate.Errors));

            var badBone = AssetCheck.CheckAsset("Assets/Fixtures/figure_bad_bone.glb");
            Assert.IsFalse(badBone.Passed);
            Assert.IsTrue(badBone.Errors.Any(e => e.Contains("missing required bone")), string.Join("; ", badBone.Errors));

            var giant = AssetCheck.CheckAsset("Assets/Fixtures/figure_giant.glb");
            Assert.IsFalse(giant.Passed);
            Assert.IsTrue(giant.Errors.Any(e => e.Contains("height")), string.Join("; ", giant.Errors));

            var floating = AssetCheck.CheckAsset("Assets/Fixtures/figure_floating.glb");
            Assert.IsFalse(floating.Passed);
            Assert.IsTrue(floating.Errors.Any(e => e.Contains("floor tolerance")), string.Join("; ", floating.Errors));
        }

        [Test]
        public void WalkArea_RendersGreenRedWalkmaskAndExportsPng()
        {
            var go = new GameObject("WalkmaskTest");
            string pngPath = Path.Combine(Path.GetTempPath(), "gk_walkmask_" + Guid.NewGuid().ToString("N") + ".png");
            try
            {
                var walk = go.AddComponent<WalkArea>();
                walk.Limits = new Rect(-4f, -4f, 8f, 8f);
                walk.Obstacles.Add(new Rect(-1f, -1f, 2f, 2f));
                walk.Cell = 0.5f;

                var tex = walk.RenderWalkmaskTexture(4, false, null);
                try
                {
                    Assert.Greater(tex.width, 0);
                    Assert.Greater(tex.height, 0);

                    // Center pixel sits inside the (-1,-1,2,2) obstacle -> red dominant
                    Color center = tex.GetPixel(tex.width / 2, tex.height / 2);
                    Assert.Greater(center.r, center.g, "blocked center should be red");

                    // Open corner cell -> green dominant
                    Color open = tex.GetPixel(6, 6);
                    Assert.Greater(open.g, open.r, "open floor should be green");
                }
                finally
                {
                    UnityEngine.Object.DestroyImmediate(tex);
                }

                walk.SetDebugOverlayVisible(true);
                Assert.IsTrue(walk.ShowDebugOverlay);
                Assert.IsNotNull(go.transform.Find("WalkmaskOverlay"));

                walk.ExportWalkmaskPng(pngPath, 4, false, null);
                Assert.IsTrue(File.Exists(pngPath));
                byte[] bytes = File.ReadAllBytes(pngPath);
                Assert.Greater(bytes.Length, 32);
                Assert.AreEqual(0x89, bytes[0]);
                Assert.AreEqual(0x50, bytes[1]);
                Assert.AreEqual(0x4E, bytes[2]);
                Assert.AreEqual(0x47, bytes[3]);
            }
            finally
            {
                if (File.Exists(pngPath)) File.Delete(pngPath);
                UnityEngine.Object.DestroyImmediate(go);
            }
        }

        [Test]
        public void CastDirector_FacesNearbyPlayerSummonsToSeatsAndChecksIn()
        {
            var root = new GameObject("CastDirectorTest");
            var player = new GameObject("Player");
            var npcA = new GameObject("NpcA");
            var npcB = new GameObject("NpcB");
            try
            {
                var walk = root.AddComponent<WalkArea>();
                walk.Limits = new Rect(-5f, -5f, 10f, 10f);
                walk.Obstacles.Add(new Rect(-0.8f, -0.8f, 1.6f, 1.6f));
                walk.Speed = 4.0f;

                var mem = new SocialMemory();
                mem.Enter("hall");
                mem.LearnTopic("a", "signal");

                var director = root.AddComponent<CastDirector>();
                director.WalkArea = walk;
                director.Player = player.transform;
                director.Memory = mem;
                director.AwarenessRadius = 3.5f;
                director.CheckInRadius = 1.8f;

                player.transform.position = new Vector3(-3f, 0f, -2f);
                npcA.transform.position = new Vector3(-3f, 0f, -3.5f);
                npcA.transform.rotation = Quaternion.LookRotation(Vector3.back, Vector3.up);
                npcB.transform.position = new Vector3(-2.1f, 0f, -3.5f);

                director.Register("a", npcA.transform, new Vector3(-2.5f, 0f, 2.5f), true);
                director.Register("b", npcB.transform, new Vector3(2.5f, 0f, 2.5f), true);

                int checkInCount = 0;
                director.CheckInOccurred += (x, y) => checkInCount++;

                // Step idle: A should turn to face Player, and A+B should check in once and share "signal"
                for (int i = 0; i < 40; i++)
                    director.Step(0.05f);

                Assert.AreEqual(1, checkInCount, "proximity check-in should fire exactly once per visit");
                Assert.IsTrue(mem.KnowsTopic("b", "signal"), "organic check-in should spread topic to b");

                Vector3 toPlayer = (player.transform.position - npcA.transform.position).normalized;
                Assert.Greater(Vector3.Dot(npcA.transform.forward, toPlayer), 0.95f, "idle NPC should turn to face nearby player");

                // Group summon ("Town Hall") around the central obstacle
                bool seatedEventFired = false;
                director.AllMembersSeated += () => seatedEventFired = true;
                Vector3 focus = new Vector3(0f, 0f, 3.8f);
                director.SummonAll(focus);

                for (int i = 0; i < 200 && !director.AllSeated; i++)
                    director.Step(0.05f);

                Assert.IsTrue(director.AllSeated, "all summoned cast should reach seats");
                Assert.IsTrue(seatedEventFired, "AllMembersSeated event should fire");
                Assert.Less(Vector3.Distance(npcA.transform.position, new Vector3(-2.5f, 0f, 2.5f)), 0.1f);
                Assert.Less(Vector3.Distance(npcB.transform.position, new Vector3(2.5f, 0f, 2.5f)), 0.1f);

                // Continue stepping briefly so seated facing settles toward focus
                for (int i = 0; i < 25; i++)
                    director.Step(0.05f);

                Vector3 aToFocus = (focus - npcA.transform.position).normalized;
                Vector3 bToFocus = (focus - npcB.transform.position).normalized;
                Assert.Greater(Vector3.Dot(npcA.transform.forward, aToFocus), 0.95f, "seated A should face focal point");
                Assert.Greater(Vector3.Dot(npcB.transform.forward, bToFocus), 0.95f, "seated B should face focal point");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(root);
                UnityEngine.Object.DestroyImmediate(player);
                UnityEngine.Object.DestroyImmediate(npcA);
                UnityEngine.Object.DestroyImmediate(npcB);
            }
        }
    }
}
