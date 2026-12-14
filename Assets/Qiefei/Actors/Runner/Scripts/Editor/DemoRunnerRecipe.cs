using UnityEngine;
using static Qiefei.DemoPaint;
using static Qiefei.ArcticMesh;

namespace Qiefei
{
    // Only used to reconstruct missing demonstration assets. Templates do not depend on this geometry.
    internal static class DemoRunnerRecipe
    {
        internal static void Body(ArcticMesh m)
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

        internal static void Leg(ArcticMesh m)
        {
            m.Rod(V(0,0),V(-.07f,-.53f),.157f,.096f,Fur);
            m.Stone(V(.015f,-.53f,-.012f),V(.40f,.19f,.25f),Boot);
        }

        internal static void Sleeve(ArcticMesh m)
        {
            m.Rod(V(0,0), V(1,0), .152f, .12f, Fur);
        }

        internal static void Palm(ArcticMesh m)
        {
            m.Rod(V(0,0), V(1,0), .126f, .086f, Tan);
            m.Stone(V(.95f,0), V(.20f,.21f,.22f), Tan);
        }
    }
}
