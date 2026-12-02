using UnityEngine;
using static Qiefei.ArcticCast;
using static Qiefei.ArcticMesh;

namespace Qiefei
{
    // The course supplies the elephant's anchor. Its two-piece trunk follows the caught penguin.
    internal sealed class ElephantVisual : RelayActorVisual
    {
        internal const string AssetKey = "actor.elephant";
        private readonly Transform upper, lower;

        internal ElephantVisual(ArcticStage stage, Transform parent) : base(parent, AnimalKind.Elephant)
        {
            stage.Part(Root, "Blanketed elephant", Body, AssetKey);
            upper = stage.Part(Root, "Upper trunk", UpperTrunk, AssetKey + ".upper-trunk");
            lower = stage.Part(Root, "Lower trunk", LowerTrunk, AssetKey + ".lower-trunk");
        }

        internal override void Present(ActorSpec actor, RunFrame frame)
        {
            Vector3 target = PositionAtAnchor(actor, frame, 1.47f, out bool held);
            Vector3 basePoint = V(1.04f, 1.65f, -.13f);
            Vector3 elbow = Vector3.Lerp(basePoint, target, .50f) + V(.02f, held ? -.32f : -.48f);
            Stretch(upper, basePoint, elbow);
            Stretch(lower, elbow, target);
        }

        private static void Body(ArcticMesh m)
        {
            for(int i=0;i<4;i++)
            {
                float x=(i%2==0?-.49f:.46f)+(i>=2?.13f:0);
                float z=i<2?.27f:-.27f;
                m.Rod(V(x,.13f,z),V(x,1.10f,z),.19f,.225f,i<2?0x78879e:Elephant);
                m.Stone(V(x+.04f,.12f,z),V(.46f,.24f,.45f),Elephant);
            }
            m.Stone(V(-.03f,1.24f),V(1.95f,1.50f,1.04f),Elephant);
            m.Stone(V(.69f,1.72f),V(1.12f,1.15f,.98f),Elephant);
            m.Stone(V(.54f,1.68f,-.427f),V(.74f,.88f,.25f),0x91a3bc,-17);
            m.Stone(V(.56f,1.68f,-.525f),V(.49f,.60f,.11f),Ear,-17);
            m.Rod(V(.93f,1.42f,-.28f),V(1.30f,1.39f,-.30f),.081f,.02f,Shell);
            Eye(m,V(.98f,1.85f,-.39f),.115f);
            m.Rod(V(-.88f,1.40f,.10f),V(-1.05f,.73f,.08f),.035f,.025f,Elephant);
            m.Stone(V(-1.05f,.72f,.08f),V(.13f,.21f,.13f),Boot);
            m.Stone(V(-.22f,1.83f,-.08f),V(.74f,.19f,.94f),Aqua);
            m.Box(V(-.23f,1.63f,-.47f),V(.67f,.36f,.065f),Aqua);
            m.Box(V(-.23f,1.51f,-.52f),V(.65f,.055f,.05f),Gold);
        }

        private static void UpperTrunk(ArcticMesh m)
        {
            m.Rod(V(0,0), V(1,0), .167f, .13f, Elephant);
        }

        private static void LowerTrunk(ArcticMesh m)
        {
            m.Rod(V(0,0), V(1,0), .133f, .092f, Elephant);
            m.Rod(V(.93f,0), V(1,0), .097f, .095f, 0x687c98);
        }
    }
}
