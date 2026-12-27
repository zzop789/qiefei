using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace Qiefei.Tests
{
    public sealed class WorldFlagTests
    {
        [UnityTest]
        public IEnumerator RescueTagClearsTheExtendedPoleAcrossWidthsAndZoom()
        {
            var host = new GameObject("Rescue clearance");
            var assets = Object.Instantiate(GameAssets.Catalog);
            var field = new WorldFlagField(host.transform, assets);
            try
            {
                var nodes = new NodeProgress(496, 500);
                foreach (float width in new[] { .6f, 1.5f, 2.5f })
                foreach (float ppm in new[] { 26, 40, 75 })
                {
                    assets.WorldFlags.Width = width;
                    float cap = (WorldFlagModel.Mast + .62f + .09f) * width * ppm;
                    Assert.Greater(field.RescueClearance(nodes, 500, ppm) - 23, cap);
                    Assert.Greater(field.RescueClearance(nodes, 499.9f, ppm) - 23, cap);
                    Assert.Zero(field.RescueClearance(nodes, 513, ppm));
                }
            }
            finally { field.Dispose(); Object.Destroy(assets); Object.Destroy(host); }
            yield return null;
        }

        [UnityTest]
        public IEnumerator FifthFlagUsesTheSameTextureFliesAheadAndFreezesWithDisplayTime()
        {
            var host = new GameObject("Node flight test");
            try
            {
                var hud = host.AddComponent<FlightHud>();
                var settings = new FlightSettings();
                var catalog = GameAssets.Catalog;
                var style = catalog.WorldFlags;
                var frame = new RunFrame { Phase = RunPhase.Flight, Vx = 82, Y = 11.3f,
                    Time = 30, PhaseTime = 3, LaunchSpeed = 132, Distance = 2498 };
                void Sample()
                {
                    frame.X = frame.Distance + settings.PivotUp;
                    var lens = new DollyLens(frame, 16f / 9, settings, catalog.FlightCamera, .8f, .8f);
                    hud.ShowFlight(frame, new ChaseProjection(default, default, 1, lens, frame.Distance));
                }

                Sample();
                var flags = host.GetComponentsInChildren<MeshRenderer>();
                var flag = System.Array.Find(flags, r => r.enabled && r.name == "Node flag");
                Assert.IsNotNull(flag);
                Assert.IsNull(flag.GetComponent<Collider>());
                Assert.Greater(flag.transform.localScale.x, .9f);
                var block = new MaterialPropertyBlock();
                flag.GetPropertyBlock(block);
                Assert.AreSame(catalog.NodeFlag(1), block.GetTexture("_MainTex"));
                Assert.AreEqual(4, hud.Nodes.Count);
                frame.Time += .025f;
                frame.Distance = 2500;
                Sample();
                Assert.AreEqual(5, hud.Nodes.Count);
                Assert.AreEqual(1, hud.PickupRank);
                Assert.AreEqual(0f, hud.PickupAge, .0001f);
                var start = flag.transform.position;
                Assert.That(start.x, Is.EqualTo(frame.X).Within(.001f));
                frame.Time += style.Duration * .4f;
                frame.Distance += 31;
                Sample();
                var middle = flag.transform.position;
                Assert.Greater(middle.x - frame.X, 2);
                Assert.Greater(middle.y, start.y + 2);
                Assert.Greater(Quaternion.Angle(flag.transform.rotation, Quaternion.identity), 50);
                flag.GetPropertyBlock(block);
                Assert.AreSame(catalog.NodeFlag(hud.PickupRank), block.GetTexture("_MainTex"));
                var rotation = flag.transform.rotation;
                for (int i = 0; i < 4; i++) Sample();
                Assert.AreEqual(middle, flag.transform.position);
                Assert.AreEqual(rotation, flag.transform.rotation);
                // Holding the score while carrying the penguin may never re-trigger the old flag.
                frame.Phase = RunPhase.Held;
                frame.Time += style.Duration;
                Sample();
                Assert.False(flag.enabled);
                hud.BeginChase(new ChaseTuning(), new SnowTuning());
                Assert.Zero(hud.Nodes.Count);
                Assert.False(flag.enabled);
            }
            finally { Object.Destroy(host); }
            yield return null;
        }
    }
}
