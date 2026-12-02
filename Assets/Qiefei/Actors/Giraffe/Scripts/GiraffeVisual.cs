using UnityEngine;
using static Qiefei.ArcticCast;
using static Qiefei.ArcticMesh;

namespace Qiefei
{
    // The giraffe keeps its feet at the course anchor and aligns its muzzle with the relay pose.
    internal sealed class GiraffeVisual : RelayActorVisual
    {
        internal const string AssetKey = "actor.giraffe";
        private readonly Transform neck, head;

        internal GiraffeVisual(ArcticStage stage, Transform parent) : base(parent, AnimalKind.Giraffe)
        {
            stage.Part(Root, "Spotted giraffe", Body, AssetKey);
            neck = stage.Part(Root, "Neck", Neck, AssetKey + ".neck");
            head = stage.Part(Root, "Giraffe muzzle", Head, AssetKey + ".head");
        }

        internal override void Present(ActorSpec actor, RunFrame frame)
        {
            Vector3 target = PositionAtAnchor(actor, frame, 1.05f, out bool held);
            float idle = Mathf.Sin(frame.Time * 2.4f + actor.Index);
            head.localPosition = target;
            head.localRotation = Quaternion.Euler(0, 0, held ? -13 * Mathf.Sin(frame.PhaseTime * 5) : idle * 2);
            Stretch(neck, V(.38f, 1.68f), target + head.localRotation * V(-.48f, .19f));
        }

        private static void Body(ArcticMesh m)
        {
            for(int k=0;k<4;k++)
            {
                float x=(k%2==0?-.43f:.39f)+(k>=2?.095f:0), z=k<2?.22f:-.22f;
                m.Rod(V(x,.11f,z),V(x,1.49f,z),.075f,.145f,Ochre);
                m.Rod(V(x,.06f,z),V(x,.22f,z),.098f,.084f,Boot);
            }
            m.Stone(V(0,1.47f),V(1.65f,.93f,.81f),Ochre,4);
            m.Rod(V(-.65f,1.59f,.11f),V(-.97f,1.02f,.06f),.042f,.035f,Ochre);
            m.Stone(V(-.99f,.98f,.06f),V(.16f,.26f,.14f),Spot,-18);
            for(int k=0;k<5;k++)
            {
                float x=-.57f+k*.25f,y=k%2==0?1.52f:1.66f;
                m.Stone(V(x,y,-.355f+Mathf.Abs(x)*.10f),V(.18f,.21f,.113f),Spot,21*k,7,4);
            }
        }

        private static void Head(ArcticMesh m)
        {
            m.Stone(V(-.32f,.15f),V(.72f,.39f,.41f),Ochre,-10);
            m.Stone(V(-.09f,.02f),V(.36f,.21f,.36f),0xf1ce91);
            m.Rod(V(-.50f,.24f,-.05f),V(-.68f,.48f,-.11f),.076f,.028f,Ochre);
            m.Stone(V(-.68f,.48f,-.11f),V(.12f,.12f,.12f),Boot);
            m.Stone(V(-.64f,.28f,-.09f),V(.27f,.105f,.17f),Ochre,-23);
            Eye(m,V(-.31f,.19f,-.195f),.095f);
        }

        private static void Neck(ArcticMesh m)
        {
            m.Rod(V(0,0), V(1,0), .184f, .125f, Ochre);
            for (int i=0; i<4; i++)
                m.Stone(V(.10f+i*.215f,.01f,-.135f), V(.10f,.095f,.07f), Spot, 11, 7, 4);
        }
    }
}
