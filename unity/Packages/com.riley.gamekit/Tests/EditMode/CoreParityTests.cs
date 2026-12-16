using System;
using System.Collections.Generic;
using System.IO;
using GameKit.Core;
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

                // Open diagonal pulls straight to 1 waypoint
                Assert.IsTrue(walk.PlanTo(new Vector3(-3f, 0f, -3f), new Vector3(3f, 0f, -3f)));
                Assert.AreEqual(1, walk.Path.Count);

                // Blocked straight line plans around obstacle with clear segments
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
        public void MoodPresets_AppliesAllFourPalettes()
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
                }
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(go);
            }
        }
    }
}
