using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace Qiefei.Tests
{
    public sealed class ActorPresentationTests
    {
        [UnityTest]
        public IEnumerator FlightWakeFollowsSnapshotTimeAndClearsBetweenFlights()
        {
            var host = new GameObject("Flight wake fixture");
            var tuning = ScriptableObject.CreateInstance<ContentCatalog>();
            try
            {
                var stage = host.AddComponent<ArcticStage>();
                stage.Initialize(new DenseCourse(), new FlightSettings(), tuning);
                // Exercise the rule-pivot fallback even if an artist assigned a moving tail on the selected skin.
                var hero = host.transform.Find("Expedition diorama/Flight pivot").GetComponentInChildren<ActorArtTemplate>();
                hero.trail = null;
                var root = host.transform.Find("Expedition diorama/Flight wake");
                var core = root.Find("Trail core").GetComponent<LineRenderer>();
                var glow = root.Find("Trail glow").GetComponent<LineRenderer>();
                var filament = root.Find("Air filament 2").GetComponent<LineRenderer>();
                var trails = root.GetComponentsInChildren<LineRenderer>();
                Assert.AreEqual(5, trails.Length);
                foreach (var line in trails) Assert.IsFalse(line.loop);
                Assert.IsNull(root.Find("Wake ring 1"));
                Assert.That(core.sharedMaterial.shader.isSupported, Is.True);

                // Cruise-scale motion must consume the authored trail history at real game speed.
                var frame = new RunFrame { Phase = RunPhase.Flight, Vx = 95f, Y = 4, HolderIndex = -1 };
                for (int tick = 0; tick <= 40; tick++)
                {
                    frame.Time = frame.PhaseTime = tick * .02f;
                    frame.X = frame.Vx * frame.Time;
                    stage.Present(frame);
                }
                Assert.That(filament.enabled, Is.True);
                Assert.That(core.positionCount, Is.EqualTo(32));
                Assert.That(core.GetPosition(0).x - core.GetPosition(31).x, Is.EqualTo(frame.Vx * tuning.FlightWake.TrailSeconds).Within(.001f));
                Assert.That(glow.widthMultiplier, Is.EqualTo(core.widthMultiplier * tuning.FlightWake.GlowWidthMultiplier).Within(.0001f));
                Assert.AreNotEqual(core.GetPosition(17), filament.GetPosition(17));
                Vector3 pausedVertex = filament.GetPosition(17);
                yield return null;
                stage.Present(frame);
                Assert.That(filament.GetPosition(17), Is.EqualTo(pausedVertex));

                // A designer can change the profile while looking at the very same snapshot.
                tuning.FlightWake.TrailSeconds = .25f;
                tuning.FlightWake.GlowAlpha = 0f;
                stage.Present(frame);
                Assert.That(core.GetPosition(0).x - core.GetPosition(31).x, Is.EqualTo(frame.Vx * .25f).Within(.001f));
                Assert.That(glow.enabled, Is.False);
                var model = hero.transform;
                Vector3 previousModel = model.position;
                Vector3 previousCamera = Camera.main.transform.position;
                stage.OnRunFact(frame, new RunEvent(EventKind.Hit));
                stage.Present(frame);
                Assert.That(Camera.main.transform.position, Is.EqualTo(previousCamera));
                Assert.That(model.position, Is.EqualTo(previousModel));
                // Optional character recoil must remain isolated from the lens and the rules pivot.
                tuning.FlightCamera.ImpactScale = .18f;
                stage.Present(frame);
                Assert.That(Camera.main.transform.position, Is.EqualTo(previousCamera));
                Assert.That((model.position - previousModel).sqrMagnitude, Is.GreaterThan(0f));
                Assert.That(core.GetPosition(0).x, Is.EqualTo(frame.X).Within(.0001f));

                frame.Phase = RunPhase.Held;
                stage.Present(frame);
                Assert.That(core.enabled || glow.enabled || filament.enabled, Is.False);
                frame.Phase = RunPhase.Flight;
                frame.Time += .02f;
                frame.PhaseTime = 0;
                frame.X = 60;
                stage.Present(frame);
                frame.Time += .02f;
                frame.PhaseTime = .02f;
                frame.X += .4f;
                stage.Present(frame);
                Assert.That(core.GetPosition(31).x, Is.EqualTo(60f).Within(.001f));
                Assert.That(filament.enabled, Is.True, "A relay release can form a wake before 0.6 s.");
                frame = new RunFrame { Phase = RunPhase.Ready, HolderIndex = -1 };
                stage.Present(frame);
                Assert.That(core.enabled || glow.enabled || filament.enabled, Is.False);
            }
            finally
            {
                Object.Destroy(host);
                Object.Destroy(tuning);
            }
            yield return null;
        }

        // All 24 near actors fit the camera. A special off-index holder must also remain present.
        sealed class DenseCourse : ICourse, ICourseBounds
        {
            internal AnimalKind Holder;
            public int FirstNear(float x) => 0;
            public int EndNear(float x) => 24;
            public SurfaceKind SurfaceAt(float x) => SurfaceKind.Snow;
            public ActorSpec ActorAt(int index, float t) => new ActorSpec {
                Index=index, Kind=index==50 ? Holder : AnimalKind.Penguin,
                X=index==50 ? 6 : index*.18f, Y=1.0f, Radius=.5f
            };
        }

        // The fixture owns its roster. Artist replacements in QiefeiActors must not inherit these example rig checks.
#if UNITY_EDITOR
        static ActorPrefabCatalog ExampleRoster()
        {
            var roster = ScriptableObject.CreateInstance<ActorPrefabCatalog>();
            string[] ids = { "HeroPenguin", "SnowBatter", "Elephant", "Giraffe", "Runner", "RelayPenguin" };
            roster.actors = System.Array.ConvertAll(ids, id => new ActorPrefabCatalog.Entry {
                id = id,
                prefab = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>($"Assets/Qiefei/Actors/{id}/{id}.prefab")
            });
            return roster;
        }
#endif

        // Flow: committed snapshot -> stage roster -> bundled Animator and procedural contact alignment.
        [UnityTest]
        public IEnumerator DenseRosterAndReusedHolderFollowCommittedSnapshots()
        {
            var host = new GameObject("Actor presentation fixture");
            ActorPrefabCatalog roster = null;
            try
            {
#if UNITY_EDITOR
                roster = ExampleRoster();
#endif
                var course = new DenseCourse();
                var stage = host.AddComponent<ArcticStage>();
                stage.Initialize(course, new FlightSettings(), actors: roster);
                var frame = new RunFrame { Phase=RunPhase.Held, HolderIndex=50, Time=2, PhaseTime=.45f, X=6.3f,Y=1.3f };
                var kinds = new[]{AnimalKind.Elephant,AnimalKind.Giraffe,AnimalKind.Runner};
                for (int i=0;i<kinds.Length;i++)
                {
                    course.Holder = frame.HolderKind = kinds[i];
                    stage.Present(frame);
                    var actors = host.GetComponentsInChildren<ActorArtTemplate>();
                    Assert.That(actors.Length,Is.EqualTo(27), "24 visible actors, one out-of-interval holder and two opening roles");
#if UNITY_EDITOR
                    var model = System.Array.Find(actors,a=>a.role == kinds[i].ToString());
                    Assert.That(model,Is.Not.Null);
                    var hold = model.Binding(ActorAction.Hold);
                    Assert.That(model.animator.GetCurrentAnimatorStateInfo(hold.layer).IsName(hold.statePath),Is.True);
                    Assert.That(model.grip, Is.Not.Null);
                    Assert.That(Vector2.Distance(model.grip.position,new Vector2(frame.X,frame.Y)),Is.LessThan(.015f));
                    var skin=model.GetComponentInChildren<SkinnedMeshRenderer>();
                    float weight=skin.GetBlendShapeWeight(0);
                    yield return null;
                    stage.Present(frame);
                    Assert.That(skin.GetBlendShapeWeight(0),Is.EqualTo(weight).Within(.001f),"paused snapshot should keep its exact pose");
#endif
                    frame.Time+=.02f;
                }
            }
            finally
            {
                Object.Destroy(host);
                if (roster) Object.Destroy(roster);
            }
            yield return null;
        }
    }
}
