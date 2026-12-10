using UnityEngine;
using static Qiefei.ArcticMesh;

namespace Qiefei
{
    // The cast shares a painted-wood palette. All coordinates are authored for the +X forward play plane.
    internal static class ArcticCast
    {
        internal const int Ink=0x182f46, Deep=0x253e55, Shell=0xfaf4dd, Snow=0xf3faf3;
        internal const int Orange=0xffa53b, Red=0xe6553a, DarkRed=0xa94437, Gold=0xffc654;
        internal const int Boot=0x594d58, Fur=0x9a6958, Tan=0xe4a976, Aqua=0x368e99;
        internal const int Elephant=0x8496b1, Ear=0xd4a4aa, Ochre=0xe9a553, Spot=0x9b593d;

        // Both penguins share this silhouette. Their own Actors scripts supply colours and accessories.
        internal static void PenguinBody(ArcticMesh m, int coat)
        {
            m.Stone(V(-.10f,0),V(.98f,.68f,.64f),coat);
            m.Stone(V(-.04f,-.13f,-.09f),V(.78f,.44f,.55f),Shell);
            m.Stone(V(.31f,.12f),V(.60f,.58f,.55f),coat);
            m.Stone(V(.39f,.12f,-.20f),V(.36f,.37f,.20f),Shell,13);
            m.Rod(V(.49f,.05f,-.025f),V(.82f,.075f,-.025f),.12f,.014f,Orange);
            Eye(m,V(.449f,.19f,-.294f),.099f);
            m.Stone(V(-.245f,-.04f,-.30f),V(.64f,.24f,.115f),Deep,17);
            m.Rod(V(-.41f,-.17f,-.13f),V(-.66f,-.25f,-.15f),.084f,.026f,Orange);
            m.Rod(V(-.42f,-.15f,.13f),V(-.60f,-.27f,.14f),.07f,.024f,Gold);
            m.Rod(V(-.43f,.03f,.02f),V(-.72f,.10f,.02f),.13f,.016f,Deep);
        }

        internal static void Eye(ArcticMesh m,Vector3 center,float diameter)
        {
            m.Stone(center,V(diameter,diameter,diameter*.52f),Ink,0,8,4);
            m.Stone(center+V(diameter*.18f,diameter*.16f,-diameter*.24f),
                V(diameter*.32f,diameter*.32f,diameter*.18f),Snow,0,6,3);
        }
    }
}
