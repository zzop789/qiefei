#if UNITY_EDITOR
using System;
using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace Qiefei.Tests
{
    // 测试只在自己的目录副本中使用冬季模型。美术替换正式目录后仍可独立运行。
    public sealed class WinterMotionTests
    {
        sealed class Course : ICourse, ICourseBounds
        {
            public AnimalKind Kind;
            public float X;
            public int FirstNear(float x) => 0;
            public int EndNear(float x) => 1;
            public SurfaceKind SurfaceAt(float x) => SurfaceKind.Snow;
            public ActorSpec ActorAt(int i, float time) => i == 0
                ? new ActorSpec { X = X, Y = 1.8f, Radius = 1, Index = 0, Kind = Kind }
                : default;
        }

        GameObject host;
        ActorPrefabCatalog catalog;
        ArcticStage stage;
        Course course;
        ActorArtTemplate hero;

        [SetUp]
        public void SetUp()
        {
            host = new GameObject("Six template snapshots");
            course = new Course();
            catalog = Object.Instantiate(GameAssets.Actors);
            for (int i = 0; i < catalog.actors.Length; i++)
            {
                var id = catalog.actors[i].id;
                string group = id == "HeroPenguin" ? "Snowcap" : "Aurora";
                catalog.actors[i].prefab = AssetDatabase.LoadAssetAtPath<GameObject>(
                    $"Assets/Qiefei/Actors/{id}/{group}/{id}.prefab");
            }
            stage = host.AddComponent<ArcticStage>();
            stage.Initialize(course, new FlightSettings(), actors: catalog);
            stage.BeginGlide(new ChaseTuning());
            hero = host.transform.Find("Expedition diorama/Flight pivot").GetComponentInChildren<ActorArtTemplate>();
        }

        [TearDown]
        public void TearDown()
        {
            Object.Destroy(host);
            Object.Destroy(catalog);
        }

        [UnityTest]
        public IEnumerator ActualTipFollowsWindupAndSwingIncludingTinyAngleChanges()
        {
            var bat = host.GetComponentInChildren<ClubPose>();
            var frame = new RunFrame { HolderIndex = -1, Phase = RunPhase.Drop, X = .02f, Y = 3.5f };
            for (int i = 0; i <= 120; i++)
            {
                frame.Time = i * .01f;
                frame.Swing = Mathf.InverseLerp(45, 120, i);
                frame.Charge = Mathf.PingPong(i * .019f, 1);
                PenguinRun.BatTip(frame.Swing, frame.Charge, out float x, out float y);
                stage.Present(frame);
                var goal = new Vector3(x, y, -.53f);
                Assert.That(Vector3.Distance(bat.tip.position, goal), Is.LessThan(.0001f));
                if (i % 30 != 0) continue;
                yield return null;
                Assert.That(Vector3.Distance(bat.tip.position, goal), Is.LessThan(.0001f));
            }
        }

        [UnityTest]
        public IEnumerator PausedGripSurvivesAnEngineUpdateAndAReleaseNeverTracksTheNextFlight()
        {
            var frame = new RunFrame { LaunchSpeed = 112, Time = 1, Swing = 1 };
            foreach (var kind in new[] { AnimalKind.Giraffe, AnimalKind.Runner, AnimalKind.Elephant, AnimalKind.Giraffe })
            {
                course.Kind = kind;
                course.X = 31;
                frame.Phase = RunPhase.Held;
                frame.HolderIndex = 0;
                frame.HolderKind = kind;
                float duration = new RoundTuning().Animal(kind).HoldSeconds;
                foreach (float t in new[] { .02f, .42f, .96f })
                {
                    frame.Time += .15f;
                    frame.PhaseTime = t * duration;
                    frame.Angle = .2f * (1 - t);
                    frame.X = course.X - 1.25f + 1.2f * t;
                    frame.Y = kind == AnimalKind.Giraffe ? 3.7f + t : .39f + 1.5f * t;
                    stage.Present(frame);
                    var curve = host.GetComponentsInChildren<GripCurvePose>().Single();
                    Assert.That(Vector3.Distance(curve.grip.position, hero.grip.position), Is.LessThan(.0001f));
                    yield return null;
                    Assert.That(Vector3.Distance(curve.grip.position, hero.grip.position), Is.LessThan(.0001f));
                    stage.Present(frame);
                    Assert.That(Vector3.Distance(curve.grip.position, hero.grip.position), Is.LessThan(.0001f));
                }

                frame.Phase = RunPhase.Flight;
                frame.HolderIndex = -1;
                frame.Time += .02f;
                frame.X += 2;
                stage.Present(frame);
                frame.Time += .07f;
                frame.X += 2;
                stage.Present(frame);
                var driver = host.GetComponentsInChildren<GripCurvePose>().Single();
                Vector3 wrist = driver.grip.localPosition;
                Vector3 elbow = driver.joints[2].localPosition;
                Assert.That(Vector3.Distance(driver.grip.position, hero.grip.position), Is.GreaterThan(2));
                yield return null;
                stage.Present(frame);
                Assert.That(driver.grip.localPosition, Is.EqualTo(wrist));
                Assert.That(driver.joints[2].localPosition, Is.EqualTo(elbow));

                frame.X = 95;
                frame.Time += .7f;
                stage.Present(frame);
                Assert.That(driver.gameObject.activeInHierarchy, Is.False);
            }
        }

        [UnityTest]
        public IEnumerator BuriedCopyKicksIndependentlyAndHasNoVisibleBeakOrExposedEyes()
        {
            stage.BeginSnowRound(new SnowTuning(), 500, 0);
            var partner = host.transform.Find("Expedition diorama/Rescue partner");
            var copy = partner.GetComponentInChildren<ActorArtTemplate>(true);
            var wings = copy.GetComponent<SnowcapWings>();
            var f = new RunFrame { HolderIndex = -1, Distance = 495, Phase = RunPhase.Flight,
                LaunchSpeed = 110, Vx = 76, Time = 10, X = 495, Y = 4, Swing = 1 };
            // 从源文件两只眼球的中心和半径建立保护范围，随同一根头骨旋转和缩放。
            var head = copy.beak.parent;
            Vector3 Eye(float side) => head.InverseTransformPoint(
                copy.transform.TransformPoint(.535f, .152f, side * .253f));
            var eyes = new[] { Eye(-1), Eye(1) };
            float motion = 0;
            Quaternion first = default;
            for (int i = 0; i < 24; i++)
            {
                f.Time = 10 + i * .053f;
                stage.Present(f);
                Assert.That(partner.gameObject.activeInHierarchy, Is.True);
                Assert.That(copy.beak.position.y, Is.LessThan(-.4f));
                foreach (var eye in eyes)
                    Assert.That(head.TransformPoint(eye).y + .08f * head.lossyScale.magnitude, Is.LessThan(0));
                Assert.That(wings.farFoot.position.y, Is.GreaterThan(.28f));
                Assert.That(wings.nearFoot.position.y, Is.GreaterThan(.28f));
                Assert.That(wings.farFoot.position.x - wings.nearFoot.position.x, Is.GreaterThan(.22f));
                Assert.That(hero.beak.position.y, Is.GreaterThan(3));
                if (i == 0) first = wings.nearFoot.localRotation;
                motion = Mathf.Max(motion, Quaternion.Angle(first, wings.nearFoot.localRotation));
            }
            Assert.That(motion, Is.GreaterThan(12));
            var foot = wings.farFoot.localPosition;
            yield return null;
            Assert.That(wings.farFoot.localPosition, Is.EqualTo(foot));
            stage.BeginSnowRound(new SnowTuning(), 0, 0);
            Assert.That(partner.gameObject.activeInHierarchy, Is.False);
        }
    }
}
#endif
