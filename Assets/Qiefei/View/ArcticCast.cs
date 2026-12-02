using UnityEngine;
using static Qiefei.ArcticMesh;

namespace Qiefei
{
    // The cast shares a painted-wood palette. All coordinates are authored for the +X forward play plane.
    internal static class ArcticCast
    {
        internal const int Ink=0x182f46, Deep=0x253e55, Shell=0xfaf4dd, Snow=0xf3faf3;
        internal const int Orange=0xffa53b, Red=0xe6553a, DarkRed=0xa94437, Gold=0xffc654;
        const int Boot=0x594d58, Fur=0x9a6958, Tan=0xe4a976, Aqua=0x368e99;
        const int Elephant=0x8496b1, Ear=0xd4a4aa, Ochre=0xe9a553, Spot=0x9b593d;

        internal static void Penguin(ArcticMesh m, bool hero)
        {
            int coat = hero ? Ink : 0x355869;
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
            if (hero)
            {
                m.Rod(V(.13f,-.035f,0),V(.10f,.09f,0),.296f,.295f,Red,12);
                m.Face(V(.10f,.16f,-.28f),V(-.33f,.36f,-.24f),V(-.19f,.17f,-.33f),Red,Vector3.back);
                m.Face(V(-.18f,.24f,-.31f),V(-.48f,.22f,-.27f),V(-.32f,.14f,-.32f),DarkRed,Vector3.back);
            }
            else m.Rod(V(.11f,.01f,0),V(.09f,.09f,0),.275f,.28f,Aqua,10);
        }

        static void Eye(ArcticMesh m,Vector3 center,float diameter)
        {
            m.Stone(center,V(diameter,diameter,diameter*.52f),Ink,0,8,4);
            m.Stone(center+V(diameter*.18f,diameter*.16f,-diameter*.24f),
                V(diameter*.32f,diameter*.32f,diameter*.18f),Snow,0,6,3);
        }

        internal static void Batter(ArcticMesh m)
        {
            m.Stone(V(0,.55f),V(1.18f,1.10f,1.04f),0xdbe9eb);
            m.Stone(V(.035f,1.17f),V(1.02f,.92f,.92f),Snow);
            m.Stone(V(.10f,1.80f),V(.82f,.79f,.78f),Snow);
            m.Rod(V(.08f,1.44f),V(.10f,1.54f),.456f,.45f,Red,12);
            m.Box(V(-.12f,1.26f,-.40f),V(.16f,.45f,.09f),DarkRed);
            m.Box(V(-.12f,1.12f,-.455f),V(.16f,.055f,.025f),Gold);
            m.Stone(V(.05f,2.065f),V(.84f,.38f,.79f),Aqua,-8);
            m.Rod(V(.07f,1.995f),V(.08f,2.065f),.431f,.425f,Ink,12);
            m.Stone(V(-.10f,2.29f),V(.20f,.20f,.20f),Gold);
            m.Rod(V(.34f,1.79f,-.20f),V(.79f,1.77f,-.20f),.119f,.011f,Orange);
            Eye(m,V(.23f,1.88f,-.353f),.096f);
            for (int k=0;k<3;k++)
                m.Stone(V(.10f+.045f*k,1.29f-.24f*k,-.43f),V(.11f,.12f,.075f),Deep);
            m.Rod(V(-.33f,1.38f,.02f),V(-.77f,1.52f,.04f),.059f,.041f,Fur);
            m.Rod(V(-.77f,1.52f,.04f),V(-.89f,1.69f,.04f),.041f,.019f,Fur);
            m.Rod(V(.07f,1.36f,-.32f),V(.47f,1.23f,-.43f),.086f,.058f,Fur);
            m.Stone(V(.49f,1.23f,-.43f),V(.22f,.17f,.22f),Red);
        }

        // A coloured grip and two barrel bands keep the exact end of the animated bat easy to read.
        internal static void Bat(ArcticMesh m)
        {
            m.Rod(V(-.12f,0),V(.48f,0),.073f,.08f,Ink);
            m.Rod(V(-.12f,0),V(-.075f,0),.11f,.11f,Red);
            for(int i=0;i<4;i++) m.Rod(V(.03f+i*.089f,0),V(.055f+i*.089f,0),.082f,.082f,Shell);
            m.Rod(V(.43f,0),V(.84f,0),.076f,.142f,0xc78552);
            m.Rod(V(.84f,0),V(1.40f,0),.142f,.158f,0xf0bc78);
            m.Rod(V(1.39f,0),V(1.47f,0),.158f,.098f,0x985734);
            m.Rod(V(1.23f,0),V(1.27f,0),.164f,.164f,Red);
        }

        internal static void ElephantBody(ArcticMesh m)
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

        internal static void GiraffeBody(ArcticMesh m)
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

        internal static void GiraffeHead(ArcticMesh m)
        {
            m.Stone(V(-.32f,.15f),V(.72f,.39f,.41f),Ochre,-10);
            m.Stone(V(-.09f,.02f),V(.36f,.21f,.36f),0xf1ce91);
            m.Rod(V(-.50f,.24f,-.05f),V(-.68f,.48f,-.11f),.076f,.028f,Ochre);
            m.Stone(V(-.68f,.48f,-.11f),V(.12f,.12f,.12f),Boot);
            m.Stone(V(-.64f,.28f,-.09f),V(.27f,.105f,.17f),Ochre,-23);
            Eye(m,V(-.31f,.19f,-.195f),.095f);
        }

        internal static void RunnerBody(ArcticMesh m)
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

        internal static void RunnerLeg(ArcticMesh m)
        {
            m.Rod(V(0,0),V(-.07f,-.53f),.157f,.096f,Fur);
            m.Stone(V(.015f,-.53f,-.012f),V(.40f,.19f,.25f),Boot);
        }

        // Stretch these independent links to the published mouth, trunk or palm on each frame.
        internal static void Link(ArcticMesh m, string part)
        {
            switch(part)
            {
                case "Neck":
                    m.Rod(V(0,0),V(1,0),.184f,.125f,Ochre);
                    for(int i=0;i<4;i++) m.Stone(V(.10f+i*.215f,.01f,-.135f),V(.10f,.095f,.07f),Spot,11,7,4);
                    break;
                case "Upper trunk": m.Rod(V(0,0),V(1,0),.167f,.13f,Elephant); break;
                case "Lower trunk":
                    m.Rod(V(0,0),V(1,0),.133f,.092f,Elephant);
                    m.Rod(V(.93f,0),V(1,0),.097f,.095f,0x687c98);
                    break;
                case "Sleeve": m.Rod(V(0,0),V(1,0),.152f,.12f,Fur); break;
                case "Palm":
                    m.Rod(V(0,0),V(1,0),.126f,.086f,Tan);
                    m.Stone(V(.95f,0),V(.20f,.21f,.22f),Tan);
                    break;
            }
        }
    }
}
