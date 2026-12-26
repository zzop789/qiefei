using NUnit.Framework;
using UnityEngine;

namespace Qiefei.Tests
{
    // Flow: 地面旗、卷起旗与面板末面同级。越过多个节点仍按真实累计数合成。
    public sealed class NodeProgressTests
    {
        [TestCase(0,0,0,0)]
        [TestCase(499.999f,0,0,0)]
        [TestCase(500,1,1,0)]
        [TestCase(2499.99f,4,4,0)]
        [TestCase(2500,5,1,1)]
        [TestCase(3000,6,2,0)]
        [TestCase(7500,15,3,1)]
        [TestCase(12000,24,8,0)]
        [TestCase(12500,25,1,2)]
        [TestCase(62500,125,1,3)]
        public void CarryAtVisibleThresholds(float metres,int nodes,int pennants,int rank)
        {
            var c = new NodeProgress(metres,new ChaseTuning().NodeSpacing);
            Assert.AreEqual(nodes,c.Count);
            Assert.AreEqual(pennants,c.Pennants);
            Assert.AreEqual(rank,NodeProgress.RankAt(nodes));
            if (nodes>0) Assert.Greater(c.AtRank(rank),0);
        }

        [Test]
        public void DenseAndLongRunsUseTheSameBaseFiveWithNoEarlierTrigger()
        {
            for (int node=1;node<=20000;node++)
            {
                var c = new NodeProgress(node*77.5f,77.5f);
                int units=1, check=0, last=c.TopRank;
                for (int rank=0;rank<=c.TopRank;rank++)
                {
                    int flags=c.AtRank(rank);
                    if (flags>0 && rank<last) last=rank;
                    if (flags<0 || flags>=5) Assert.Fail("Unmerged tier "+rank);
                    check+=flags*units;
                    units*=5;
                }
                if (check!=node || last!=NodeProgress.RankAt(node)) Assert.Fail("Wrong carry at "+node);
            }
            Assert.AreEqual(13,NodeProgress.RankAt(1220703125));
            Assert.AreEqual(500,new NodeProgress(500,0).Spacing);
            Assert.AreEqual(0,new NodeProgress(-1000,250).Count);
        }

        [Test]
        public void MapAndGroundRespectRealMetresAndDoNotSnapPartnerToTheNearestFlag()
        {
            var c = new ChaseTuning();
            foreach (float stop in new[]{2401.6f,2500f,2500.1f})
            {
                var f = new RunFrame {Time=5, LaunchSpeed=110, Phase=RunPhase.Flight, Distance=2496, X=2496.08f, Y=4};
                var lens = new FlightCameraMotion(new FlightSettings()).Sample(f, 16f/9, new FlightCameraSettings()).Lens;
                var projection = new ChaseProjection(default,default,1,lens,2496);
                var snow = new SnowReading(stop,stop-f.Distance,-1,new SnowTuning(),lens,f);
                var route = new ChaseRoute(new ChaseReading(f,snow,c,true),c.NodeSpacing);
                float stopPixel = route.Bird+(stop-f.Distance)/route.MetresPerUnit;
                Assert.That(stopPixel,Is.EqualTo(route.Flag).Within(.003f));
                Assert.That(projection.NodeX(stop),Is.EqualTo(snow.Pin.x).Within(.0001f));
                Assert.AreEqual(4,new NodeProgress(f.Distance,c.NodeSpacing).Count);
                Assert.That(projection.NodeX(2500),Is.GreaterThan(projection.Pivot));
            }
        }

        [Test]
        public void AllFlagSourcesAreSeparateRgbaAssetsWithOneDeterministicLookup()
        {
            var catalog = GameAssets.Catalog;
            Assert.IsNotNull(catalog.RescueBadge);
            Assert.That(catalog.FlagKinds,Is.GreaterThanOrEqualTo(2));
            for(int rank=0;rank<catalog.FlagKinds;rank++)
            {
                Assert.IsNotNull(GameAssets.NodeFlag(rank));
                Assert.AreSame(GameAssets.NodeFlag(rank),catalog.NodeFlag(rank));
                Assert.AreNotSame(GameAssets.RescueBadge,catalog.NodeFlag(rank));
            }
            Assert.AreSame(catalog.NodeFlag(catalog.FlagKinds-1),catalog.NodeFlag(100));
        }
    }
}
