using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace Qiefei.Tests
{
    public sealed class NodeCueTests
    {
        static NodeCue At(float travel, float spacing = 500, float hint = RelayForecast.Range) =>
            new NodeCue(new NodeProgress(travel, spacing), travel, hint);

        [Test]
        public void InspectorAndHintPainterResolveTheSameContentCatalog()
        {
            var catalog = AssetDatabase.LoadAssetAtPath<ContentCatalog>(ProjectNavigation.CatalogPath);
            Assert.AreSame(catalog, GameAssets.Catalog);
            using var serialized = new SerializedObject(catalog);
            var hint = serialized.FindProperty("flightCamera.NodeHintMetres");
            Assert.IsNotNull(hint);
            Assert.AreEqual(catalog.FlightCamera.NodeHintMetres, hint.floatValue);
            Assert.That(hint.floatValue, Is.InRange(0, RelayForecast.Range));
            var material = new Material(catalog.ChaseIce);
            try
            {
                Assert.AreEqual(2, material.FindPass("NodeFlag"));
                Assert.AreEqual(3, material.FindPass("NodeHint"));
            }
            finally { Object.DestroyImmediate(material); }
        }

        [TestCase(349.99f, 0, 0)]
        [TestCase(350f, 1, 150)]
        [TestCase(489.99f, 1, 11)]
        [TestCase(499.999f, 1, 1)]
        [TestCase(500f, 0, 0)]
        [TestCase(2350f, 5, 150)]
        [TestCase(2499.9f, 5, 1)]
        [TestCase(2500f, 0, 0)]
        [TestCase(12499.9f, 25, 1)]
        public void RangeIsInclusiveAndCollectedFlagsNeverLinger(float x, int next, int metres)
        {
            var cue = At(x);
            Assert.AreEqual(next, cue.Next);
            Assert.AreEqual(next != 0, cue.InBubble);
            Assert.AreEqual(metres, cue.Metres);
            Assert.AreEqual(NodeProgress.RankAt(next), cue.Rank);
            Assert.AreEqual(next != 0, cue.Reveal > 0);
            Assert.AreEqual(next != 0, cue.Matches(next * 500));
            Assert.IsFalse(cue.Matches(next * 500 + .1f));
        }

        [Test]
        public void HintCanStartLaterOrStayOffWithoutChangingTheStrip()
        {
            Assert.AreEqual(RelayForecast.Range, new FlightCameraSettings().NodeHintMetres);
            Assert.IsTrue(At(450, hint: 50).InBubble);
            foreach (float range in new[] { 49f, 0f, -1f })
            {
                var cue = At(450, hint: range);
                Assert.IsTrue(cue.InStrip);
                Assert.IsFalse(cue.InBubble);
                Assert.Zero(cue.Reveal);
                Assert.Zero(cue.Approach);
            }
            Assert.IsFalse(At(100, hint: 500).InBubble);
            Assert.IsTrue(At(400, hint: float.NaN).InBubble);
            Assert.IsFalse(default(NodeCue).InBubble);
            Assert.IsFalse(At(float.MaxValue).InStrip);
        }

        [Test]
        public void HeldMotionUsesCurrentTravelAndDoesNotRearmCollectedFlags()
        {
            var collected = new NodeProgress(2496, 500);
            var retreat = new NodeCue(collected, 2463.8f, 150);
            Assert.AreEqual(5, retreat.Next);
            Assert.AreEqual(1, retreat.Rank);
            Assert.AreEqual(37, retreat.Metres);
            var back = new NodeCue(new NodeProgress(2500, 500), 2480, 150);
            Assert.IsFalse(back.InStrip);
            Assert.IsFalse(back.InBubble);
        }

        [Test]
        public void DenseStripRetainsNearestThenWholeTiersAtTheirActualMetres()
        {
            foreach (float spacing in new[] { 1f, 2.3f, 7f, 10f, 14f, 30f, 50.5f, 77.5f, 150f, 500f })
            foreach (float gap in new[] { 10.3f, 13.8f })
            for (int step = 0; step < 180; step++)
            {
                float x = step * 73.19f;
                NodeProgress nodes = new NodeProgress(x, spacing);
                var cue = At(x, spacing);
                if (spacing <= RelayForecast.Range)
                {
                    Assert.AreEqual(nodes.Count + 1, cue.Next);
                    Assert.AreEqual(1, cue.Reveal);
                }
                int previous = 0;
                for (int n = cue.Next; n > 0; n = cue.NextMark(n, gap))
                {
                    float offset = cue.Offset(n);
                    Assert.That(offset, Is.InRange(float.Epsilon, RelayForecast.Range));
                    Assert.That(offset, Is.EqualTo(n * (double)spacing - x).Within(.001));
                    if (previous > 0)
                    {
                        Assert.Greater(n, previous);
                        Assert.GreaterOrEqual(offset - cue.Offset(previous), gap - .001f);
                        if (spacing < gap) Assert.Greater(NodeProgress.RankAt(n), 0);
                        else Assert.AreEqual(previous + 1, n);
                    }
                    previous = n;
                }
            }
        }

        [Test]
        public void MotionBuildsTowardsTheFlagWithoutDependingOnSessionLength()
        {
            var far = At(362);
            var middle = At(425);
            var near = At(494);
            Assert.Less(far.Reveal, middle.Reveal);
            Assert.Less(far.Bounce, middle.Bounce);
            Assert.Less(middle.Bounce, near.Bounce);
            Assert.Less(middle.Warmth, near.Warmth);
            Assert.That(near.Phase(820) - middle.Phase(820),
                Is.EqualTo(near.Phase(20) - middle.Phase(20)).Within(.002f));
            Assert.That(near.Phase(25.02f) - near.Phase(25), Is.EqualTo(.2f).Within(.001f));
        }
    }
}
