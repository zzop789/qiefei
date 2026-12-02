using UnityEngine;
using static Qiefei.ArcticCast;
using static Qiefei.ArcticMesh;

namespace Qiefei
{
    // The moving course anchor sets the runner's stride origin. Its palm tracks the relay target.
    internal sealed class RunnerVisual : RelayActorVisual
    {
        internal const string AssetKey = "actor.runner";
        private readonly Transform body, sleeve, palm, legA, legB;

        internal RunnerVisual(ArcticStage stage, Transform parent) : base(parent, AnimalKind.Runner)
        {
            body = stage.Part(Root, "Tundra runner", Body, AssetKey);
            sleeve = stage.Part(Root, "Sleeve", Sleeve, AssetKey + ".sleeve");
            palm = stage.Part(Root, "Palm", Palm, AssetKey + ".palm");
            legA = stage.Part(Root, "Runner leg", Leg, AssetKey + ".leg");
            legB = stage.Part(Root, "Runner leg", Leg, AssetKey + ".leg");
        }

        internal override void Present(ActorSpec actor, RunFrame frame)
        {
            Vector3 target = PositionAtAnchor(actor, frame, .63f, out _);
            float stride = Mathf.Sin(frame.Time * 10f + actor.Index);
            body.localPosition = V(0, .042f * Mathf.Abs(stride));
            legA.localPosition = V(-.18f, .60f, .16f);
            legB.localPosition = V(.12f, .61f, -.16f);
            legA.localRotation = Quaternion.Euler(0, 0, 29f * stride);
            legB.localRotation = Quaternion.Euler(0, 0, -29f * stride);
            Vector3 shoulder = V(.14f, 1.34f, -.24f) + body.localPosition;
            Vector3 elbow = Vector3.Lerp(shoulder, target, .50f) + V(.035f, -.16f);
            Stretch(sleeve, shoulder, elbow);
            Stretch(palm, elbow, target);
        }

        private static void Body(ArcticMesh m)
        {
            m.Stone(V(0,1.04f),V(.94f,1.05f,.72f),Fur,-9);
            m.Stone(V(.02f,.87f,-.18f),V(.75f,.57f,.48f),Aqua,-9);
            m.Rod(V(0,.69f),V(.01f,.77f),.413f,.40f,Boot,9);
            m.Stone(V(.12f,1.72f),V(.70f,.70f,.64f),Fur,-8);
            m.Stone(V(.22f,1.69f,-.165f),V(.57f,.45f,.43f),Tan);
            m.Stone(V(.40f,1.71f,-.22f),V(.24f,.21f,.24f),Tan);
            Eye(m,V(.29f,1.81f,-.354f),.089f);
            m.Stone(V(.04f,1.96f),V(.76f,.32f,.61f),Boot,-7);
            m.Rod(V(-.15f,1.99f,-.12f),V(-.32f,2.19f,-.14f),.092f,.018f,Shell);
            m.Rod(V(.25f,2.00f,.10f),V(.35f,2.17f,.12f),.08f,.01f,Shell);
            m.Rod(V(-.22f,1.38f,.15f),V(-.48f,1.09f,.23f),.15f,.12f,Tan);
            m.Stone(V(-.51f,1.07f,.22f),V(.25f,.24f,.22f),Tan);
        }

        private static void Leg(ArcticMesh m)
        {
            m.Rod(V(0,0),V(-.07f,-.53f),.157f,.096f,Fur);
            m.Stone(V(.015f,-.53f,-.012f),V(.40f,.19f,.25f),Boot);
        }

        private static void Sleeve(ArcticMesh m)
        {
            m.Rod(V(0,0), V(1,0), .152f, .12f, Fur);
        }

        private static void Palm(ArcticMesh m)
        {
            m.Rod(V(0,0), V(1,0), .126f, .086f, Tan);
            m.Stone(V(.95f,0), V(.20f,.21f,.22f), Tan);
        }
    }
}
