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
    }
}
