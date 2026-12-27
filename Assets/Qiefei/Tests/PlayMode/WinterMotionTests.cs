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

        // Jump: SO_Tip 可能在播放待机时被错误写回。球棒本身也必须到达物理棒尖。
        // 只核对 Aurora 这件木棒的前盖和两侧，外部模板仍可使用其他几何形状。
        [UnityTest]
        public IEnumerator AuroraClubBarrelFollowsTheTipAcrossTheActualArc()
        {
            var club = host.GetComponentInChildren<ClubPose>();
            var skin = club.GetComponentInChildren<SkinnedMeshRenderer>();
            var mesh = new Mesh();
            var points = new System.Collections.Generic.List<Vector3>();
            var frame = new RunFrame { HolderIndex = -1, X = .02f, Y = 3.5f };
            try
            {
                for (int i = 0; i <= 40; i++)
                {
                    frame.Time = .02f * i;
                    frame.Phase = i == 0 ? RunPhase.Ready : i <= 20 ? RunPhase.Charging : RunPhase.Drop;
                    frame.Charge = Mathf.Clamp01(i / 20f);
                    frame.Swing = Mathf.InverseLerp(20, 40, i);
                    stage.Present(frame);
                    if (i % 10 == 0) yield return null;
                    PenguinRun.BatTip(frame.Swing, frame.Charge, out float tx, out float ty);
                    var tip = new Vector3(tx, ty, -.53f);
                    var axis = (tip - new Vector3(PenguinRun.BatPivotX, PenguinRun.BatPivotY, tip.z)).normalized;
                    var across = new Vector3(-axis.y, axis.x, 0);
                    var barrel = tip - axis * .14f;
                    var sideA = barrel + across * .195f;
                    var sideB = barrel - across * .195f;
                    skin.BakeMesh(mesh, false);
                    mesh.GetVertices(points);
                    var space = skin.transform.localToWorldMatrix;
                    float cap = float.PositiveInfinity, a = cap, b = cap;
                    foreach (var local in points)
                    {
                        var p = space.MultiplyPoint3x4(local);
                        cap = Mathf.Min(cap, (p - tip).sqrMagnitude);
                        a = Mathf.Min(a, (p - sideA).sqrMagnitude);
                        b = Mathf.Min(b, (p - sideB).sqrMagnitude);
                    }
                    Assert.That(Mathf.Sqrt(cap), Is.LessThan(.04f), $"棒头 {i}");
                    Assert.That(Mathf.Sqrt(Mathf.Max(a, b)), Is.LessThan(.06f), $"棒身 {i}");
                }
            }
            finally { Object.Destroy(mesh); }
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

        // Flow: 先看见主角，再接触或擦肩而过。躯干先定姿，双臂和象鼻最后对齐。
        // 直接驱动实际模板，以免世界里程的大坐标误差遮盖腕部与脚底的细微偏差。
        [UnityTest]
        public IEnumerator HighCarryHasTwoHandsAndDoesNotStretchTheRunnerOrMoveItsAnchor()
        {
            using var actor = new ActorAnimator("Runner", host.transform, catalog);
            var grip = actor.Template.GetComponent<GripCurvePose>();
            var carry = actor.Template.GetComponent<RunnerCarryPose>();
            var root = actor.Template.transform;
            actor.Sample(ActorAction.Idle, .1f);
            actor.Contact(default, default, 0, false);
            var neutral = carry.body.position;
            var anchor = root.position;
            actor.Contact(default, default, 0, false, approachWeight: .5f, approachHeight: 3);
            Assert.That(carry.body.position.y - neutral.y, Is.InRange(.4f, 1));
            actor.Contact(default, default, 0, false);
            Assert.That(Vector3.Distance(carry.body.position, neutral), Is.LessThan(.0001f));

            foreach (var target in new[] { new Vector3(.92f, .29f, -.24f), new Vector3(.49f, 1.24f, -.24f),
                         new Vector3(2.4f, 3.34f, -.24f) })
            {
                actor.Sample(ActorAction.Hold, target.y / 4);
                actor.Contact(target, default, .5f, true);
                float length = 0;
                for (int i = 1; i < grip.joints.Length; i++)
                    length += Vector3.Distance(grip.joints[i - 1].position, grip.joints[i].position);
                Assert.That(length, Is.InRange(.7f, 2.10f));
                var far = target + carry.palmOffset;
                far.y = Mathf.Max(far.y, grip.minimumHeight);
                var last = carry.support[carry.support.Length - 1];
                yield return null;
                Assert.That(Vector3.Distance(grip.grip.position, root.TransformPoint(target)), Is.LessThan(.0002f));
                Assert.That(Vector3.Distance(last.position, root.TransformPoint(far)), Is.LessThan(.0002f));
                Assert.That(root.position, Is.EqualTo(anchor));
            }
            float rise = carry.body.position.y - neutral.y;
            Assert.That(rise, Is.GreaterThan(1));
            actor.Sample(ActorAction.Release, .5f);
            actor.Contact(default, default, 0, false, gripFade: .5f);
            Assert.That(carry.body.position.y - neutral.y, Is.EqualTo(rise * .5f).Within(.0001f));
            actor.ResetPose();
            Assert.That(Vector3.Distance(carry.body.position, neutral), Is.LessThan(.0001f));
        }

        [UnityTest]
        public IEnumerator ElephantBracesOnBothHindFeetAndResetsAfterAHighThrow()
        {
            using var actor = new ActorAnimator("Elephant", host.transform, catalog);
            var grip = actor.Template.GetComponent<GripCurvePose>();
            var lift = actor.Template.GetComponent<ElephantLiftPose>();
            actor.Sample(ActorAction.Idle, .1f);
            actor.Contact(default, default, 0, false);
            var near = lift.nearFoot.position;
            var far = lift.farFoot.position;
            var rest = lift.body.rotation;
            foreach (float y in new[] { .3f, 1.5f, 2.47f, 5.1f })
            {
                var target = new Vector3(y < 3 ? 1.35f : 3.94f, y, -.24f);
                actor.Sample(ActorAction.Hold, y / 6);
                actor.Contact(target, default, y / 6, true);
                yield return null;
                Assert.That(Vector3.Distance(lift.nearFoot.position, near), Is.LessThan(.0001f));
                Assert.That(Vector3.Distance(lift.farFoot.position, far), Is.LessThan(.0001f));
                Assert.That(Vector3.Distance(grip.grip.position, target), Is.LessThan(.0002f));
                var angle = Quaternion.Angle(lift.body.rotation, rest);
                if (y > 1) Assert.That(angle, Is.InRange(15, 46));
                else Assert.That(angle, Is.LessThan(.1f));
            }
            actor.ResetPose();
            Assert.That(Quaternion.Angle(lift.body.rotation, rest), Is.LessThan(.1f));
            Assert.That(Vector3.Distance(lift.nearFoot.position, near), Is.LessThan(.0001f));
        }

        // Jump: 从同一组接力截图里取低、中、高位的局部坐标，连同抓住到上抛的中间姿态一起检查。
        // 这里只驱动模板，不给规则层添加第二套捕获判定。外部模板不要求采用 Aurora 的骨架。
        [TestCase("Runner", 1.18f, .29f, 1.76f, .63f)]
        [TestCase("Runner", .82f, 1.64f, 1.4f, 1.99f)]
        [TestCase("Runner", 2.13f, 3f, 2.71f, 3.34f)]
        [TestCase("Elephant", 2.76f, .29f, 4.02f, 1.54f)]
        [TestCase("Elephant", 1.72f, 2.07f, 2.97f, 3.33f)]
        [TestCase("Elephant", 3.25f, 3.86f, 4.51f, 5.11f)]
        [TestCase("Giraffe", 3.8f, 2.01f, 5.06f, 2.35f)]
        [TestCase("Giraffe", 2.45f, 3.67f, 3.71f, 4.01f)]
        [TestCase("Giraffe", 3.8f, 5.32f, 5.06f, 5.66f)]
        public void AuroraFollowsTheCarryWithoutPullingItsFeetOffTheirSupports(
            string id, float x0, float y0, float x1, float y1)
        {
            using var actor = new ActorAnimator(id, host.transform, catalog);
            var rig = actor.Template;
            var curve = rig.GetComponent<GripCurvePose>();
            var lift = rig.GetComponent<ElephantLiftPose>();
            var carry = rig.GetComponent<RunnerCarryPose>();
            var anchor = rig.transform.position;
            actor.Sample(ActorAction.Idle, 0);
            actor.Contact(default, default, 0, false);
            var planted = lift ? new[] { lift.nearFoot, lift.farFoot } : rig
                .GetComponentInChildren<SkinnedMeshRenderer>().bones
                .Where(b => b.name == "RearR" || b.name == "RearL" || b.name == "ForeR" || b.name == "ForeL").ToArray();
            if (id == "Giraffe") Assert.That(planted, Has.Length.EqualTo(4));
            var rest = planted.Select(b => b.position).ToArray();

            for (int i = 0; i <= 10; ++i)
            {
                float t = i * .1f;
                var target = new Vector3(Mathf.SmoothStep(x0, x1, t),
                    Mathf.SmoothStep(y0, y1, t) + .30f * Mathf.Sin(t * Mathf.PI), -.24f);
                actor.Sample(ActorAction.Hold, t);
                actor.Contact(target, default, t, true);
                Assert.That(rig.transform.position, Is.EqualTo(anchor));
                Assert.That(Vector3.Distance(curve.grip.position, rig.transform.TransformPoint(target)), Is.LessThan(.0002f));
                for (int j = 0; j < planted.Length; ++j)
                    Assert.That(Vector3.Distance(planted[j].position, rest[j]), Is.LessThan(.0002f), planted[j].name);
                if (!carry) continue;

                float length = 0;
                for (int j = 1; j < curve.joints.Length; j++)
                    length += Vector3.Distance(curve.joints[j - 1].position, curve.joints[j].position);
                Assert.That(length, Is.InRange(.7f, 2.10f));
                var support = target + carry.palmOffset;
                support.y = Mathf.Max(support.y, curve.minimumHeight);
                Assert.That(Vector3.Distance(carry.support.Last().position, rig.transform.TransformPoint(support)),
                    Is.LessThan(.0002f));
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
