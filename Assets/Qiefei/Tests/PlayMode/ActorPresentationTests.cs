using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace Qiefei.Tests
{
    public sealed class ActorPresentationTests
    {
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

        // Editor clip sampling is covered in EditMode. This exercises player Animator + the real contact alignment.
        [UnityTest]
        public IEnumerator DenseRosterAndReusedHolderFollowCommittedSnapshots()
        {
            var host = new GameObject("Actor presentation fixture");
            try
            {
                var course = new DenseCourse();
                var stage = host.AddComponent<ArcticStage>();
                stage.Initialize(course, new FlightSettings());
                var frame = new RunFrame { Phase=RunPhase.Held, HolderIndex=50, Time=2, PhaseTime=.45f, X=6.3f,Y=1.3f };
                var kinds = new[]{AnimalKind.Elephant,AnimalKind.Giraffe,AnimalKind.Runner};
                var ends = new[]{"LowerTrunk","Head","Palm"};
                var states = new[]{"Coil","Sweep","Carry"};
                for (int i=0;i<kinds.Length;i++)
                {
                    course.Holder = frame.HolderKind = kinds[i];
                    stage.Present(frame);
                    var animators = host.GetComponentsInChildren<Animator>();
                    Assert.That(animators.Length,Is.EqualTo(27), "24 visible actors, one out-of-interval holder and two opening roles");
                    var model = System.Array.Find(animators,a=>a.name.StartsWith(kinds[i]+"("));
                    Assert.That(model,Is.Not.Null);
                    Assert.That(model.GetCurrentAnimatorStateInfo(0).IsName("Base Layer."+states[i]),Is.True);
                    var limb=model.transform.Find(ends[i]);
                    Vector3 end = i==1 ? limb.position : limb.TransformPoint(Vector3.right);
                    Assert.That(Vector2.Distance(end,new Vector2(frame.X,frame.Y)),Is.LessThan(.015f));
                    var skin=model.GetComponentInChildren<SkinnedMeshRenderer>();
                    float weight=skin.GetBlendShapeWeight(0);
                    yield return null;
                    stage.Present(frame);
                    Assert.That(skin.GetBlendShapeWeight(0),Is.EqualTo(weight).Within(.001f),"paused snapshot should keep its exact pose");
                    frame.Time+=.02f;
                }
            }
            finally { Object.Destroy(host); }
            yield return null;
        }
    }
}
