using UnityEngine;
using static Qiefei.ArcticMesh;

namespace Qiefei
{
    // The landscape is made from repeatable painted ice shelves. Only the playable strip follows world metres.
    internal static class ArcticLandscape
    {
        internal const float GroundWidth = 12f, RidgeWidth = 38f;
        static readonly Vector3 Front = Vector3.back;

        // Single-faced mountain wedges keep the skyline legible as the slower parallax layers move.
        internal static void Mountains(ArcticMesh m,bool distant,int variant)
        {
            float dx = variant==0 ? 0 : 2.9f;
            // 冰蓝侧面与白色积雪分层，保持原有地平线、拼接宽度和深度。
            int shadow = distant ? 0x8cb4cd : 0x6597b4;
            int light = distant ? 0xb5d4df : 0x96c4dc;
            int cap = distant ? 0xe8e9df : 0xe7f0e9;
            int capBlue = distant ? 0xb9d5df : 0xaed4df;
            for(int k=0;k<4;k++)
            {
                float x = k*10.8f-1.7f+(k%2==0?dx:-dx);
                float y = distant ? 5.15f+(k%3)*1.63f : 1.74f+(k%3)*1.15f;
                float w = 7.4f+k%2*2.2f;
                Vector3 top=V(x,y), left=V(x-w,-.32f), right=V(x+w,-.32f);
                Vector3 fold=V(x+w*.23f,-.32f,-.14f);
                m.Face(left,top,fold,light,Front);
                m.Face(top,right,fold,shadow,Front);
                // 山体折面使变焦时的前后景移动清晰，又不会增加新的实体或碰撞体。
                Vector3 foldA = Vector3.Lerp(top,fold,.58f) + V(0,0,-.05f);
                Vector3 foldB = Vector3.Lerp(top,right,.49f) + V(0,0,-.11f);
                Vector3 foldC = Vector3.Lerp(top,left,.61f) + V(0,0,-.12f);
                m.Face(foldA,right+V(0,0,-.15f),foldB,distant ? 0x9bc3d7 : 0x77b0ce,Front);
                m.Face(foldC,foldA,left+V(0,0,-.08f),distant ? 0xa4cddd : 0x85bdd4,Front);
                m.Face(foldA,foldC,fold+V(0,0,-.05f),distant ? 0x9bc3d7 : 0x72a9c6,Front);
                Vector3 lc=Vector3.Lerp(top,left,.42f), rc=Vector3.Lerp(top,right,.38f);
                Vector3 mid=Vector3.Lerp(top,fold,.52f)+V(0,0,-.08f);
                Vector3 tooth=Vector3.Lerp(top,left,.28f)+V(w*.15f,-.23f,-.06f);
                m.Face(top+V(0,0,-.035f),lc+V(0,0,-.05f),tooth,cap,Front);
                m.Face(top+V(0,0,-.035f),tooth,mid,cap,Front);
                m.Face(top+V(0,0,-.035f),mid,rc+V(0,0,-.05f),capBlue,Front);
            }
            if (!distant)
            {
                for(int k=0;k<8;k++)
                {
                    float x = 1.5f + k*4.5f, y=.20f+.11f*(k%3);
                    m.Stone(V(x,y,-.40f),V(3.6f,.40f+.18f*(k%3),.75f),0xa1c0c7,0,8,4);
                }
            }
        }

        internal static void Clouds(ArcticMesh m)
        {
            const int cloud=0xaaccd4, soft=0x98c5d1;
            for(int k=0;k<6;k++)
            {
                float x = k*8.6f-14f, y=6.7f+Mathf.Sin(k*4.9f)*1.52f;
                float w=2.4f+k%3*.85f;
                m.Stone(V(x,y,.02f),V(w,.085f,.055f),soft,0,9,4);
                m.Stone(V(x+w*.12f,y+.15f,0),V(w*.69f,.16f,.12f),cloud,0,9,4);
                m.Stone(V(x-w*.12f,y+.22f,-.04f),V(w*.31f,.11f,.09f),cloud,0,9,4);
            }
        }

        internal static void Sun(ArcticMesh m)
        {
            // Front-facing disc and warm reflection bands behind the distant peaks.
            for(int k=0;k<40;k++)
            {
                float a=k*Mathf.PI/20,b=(k+1)*Mathf.PI/20;
                m.Face(V(0,0),V(Mathf.Cos(a)*1.12f,Mathf.Sin(a)*1.12f),V(Mathf.Cos(b)*1.12f,Mathf.Sin(b)*1.12f),0xffda9a,Front);
            }
            m.Stone(V(.25f,-.79f,-.06f),V(2.65f,.075f,.11f),0xffe8bf,0,10,4);
            m.Stone(V(-.18f,-.93f,-.07f),V(1.95f,.057f,.1f),0xffe8bf,0,10,4);
        }

        static void Surface(ArcticMesh m,Vector3 a,Vector3 b,Vector3 c,Vector3 d,int ink)
        {
            m.Quad(a,b,c,d,ink,Vector3.up+Front);
        }

        internal static void Ground(ArcticMesh m,SurfaceKind kind,int pattern)
        {
            bool ice=kind==SurfaceKind.Ice, soft=kind==SurfaceKind.Powder;
            int top=ice?0x9dd7da:soft?0xffeee0:0xe4eeea;
            int edge=ice?0x72bdc8:soft?0xd7c7ba:0xb8d6d8;
            // At 100 m/s two-metre repeated teeth advance a whole period per physics step.
            // Keep surface cues at the lip, with broad low-contrast irregular facets underneath.
            int wall=ice?0x63a5c4:soft?0x78abbe:0x6ca7bc;
            int facet=ice?0x85bad0:soft?0x98bfc8:0x8abbd1;
            for(int k=0;k<6;k++)
            {
                float x=k*2f, xn=x+2;
                float lip0=-.29f-.08f*Mathf.Sin(k*Mathf.PI*2/3);
                float lip1=-.29f-.08f*Mathf.Sin((k+1)*Mathf.PI*2/3);
                Vector3 a=V(x,.025f,3.8f), b=V(xn,.025f,3.8f);
                Vector3 c=V(xn,.002f,-.62f), d=V(x,.002f,-.62f);
                Vector3 e=V(x,lip0,-2.15f),f=V(xn,lip1,-2.15f);
                // Extend the opaque shelf below the lowest supported game plane.
                Vector3 g=V(x,-9f,-2.4f),h=V(xn,-9f,-2.4f);
                Surface(m,a,b,c,d,top);
                Surface(m,d,c,f,e,edge);
                m.Quad(e,f,h,g,wall,Front);
                float pos=x+.40f+((k+pattern)%3)*.26f;
                if (ice)
                {
                    m.Rod(V(pos,-.11f,-1.31f),V(pos+.57f,-.18f,-1.73f),.015f,.010f,0xd6eeea,5);
                    m.Rod(V(pos+.57f,-.18f,-1.73f),V(pos+.38f,-.23f,-1.92f),.012f,.007f,0xd6eeea,5);
                }
                else
                {
                    float breadth=soft?.83f:.42f;
                    m.Stone(V(pos,-.03f,-.74f),V(breadth,.075f,.24f),top,0,7,3);
                    m.Stone(V(pos+.40f,-.16f,-1.65f),V(.22f,.045f,.11f),top,0,7,3);
                }
            }
            // World-locked ice seams remain visible on long stretches between relay points.
            int depth = ice ? 0x50899e : soft ? 0x638b98 : 0x5b8da0;
            int seam = ice ? 0x669db1 : soft ? 0x7199a7 : 0x6897a7;
            float fold = 3.2f + pattern * 1.25f;
            float lip = -1.32f - .19f * ((pattern + 2) % 4);
            m.Face(V(0,-.37f,-2.43f), V(fold,-.36f,-2.43f),
                V(fold * .72f, lip,-2.47f), facet, Front);
            m.Face(V(fold,-.36f,-2.44f), V(12,-.37f,-2.44f),
                V(9.1f - pattern * .73f,-1.42f,-2.46f), seam, Front);
            m.Face(V(0,-.64f,-2.48f), V(fold + 1.4f,-1.22f,-2.48f), V(12,-1.53f,-2.48f), depth, Front);
            m.Face(V(1.1f,-.48f,-2.49f), V(3.5f + pattern,-.51f,-2.49f),
                V(fold,-.57f,-2.49f), facet, Front);
            // Sparse foreground ice moves faster than the shelf during a dolly, without crossing
            // the horizon or hiding a relay. Keep strokes long enough to avoid high-speed flicker.
            float ledge = -1.16f - .10f * ((3 * pattern) % 5);
            m.Quad(V(0, -1.46f, -6.5f), V(6, ledge, -6.5f), V(6, -5, -6.5f), V(0, -5, -6.5f), depth, Front);
            m.Quad(V(6, ledge, -6.5f), V(12, -1.46f, -6.5f), V(12, -5, -6.5f), V(6, -5, -6.5f), depth, Front);
            m.Face(V(.5f, -1.51f, -6.55f), V(6, ledge - .02f, -6.55f), V(3.3f, -1.69f, -6.55f), seam, Front);
            m.Face(V(6, ledge - .04f, -6.55f), V(11.4f, -1.56f, -6.55f), V(8, -3.9f, -6.55f), wall, Front);
            // The edge colour identifies the surface. Break up the repeated crystal silhouette.
            if (pattern == 1 || pattern == 3) return;
            if(ice)
            {
                Crystal(m,V(9.2f,0,2.22f),.63f,0x88c7ce);
                Crystal(m,V(9.51f,0,2.21f),.36f,0xb3e5e1);
            }
            else
            {
                m.Stone(V(8.8f,0,2.25f),V(1.45f,.41f,.83f),0xb7d0d5,7,7,4);
                m.Stone(V(8.72f,.10f,2.19f),V(1.23f,.26f,.76f),top,7,7,4);
                m.Stone(V(9.57f,.02f,2.17f),V(.58f,.24f,.46f),top,-9,8,4);
            }
        }

        static void Crystal(ArcticMesh m,Vector3 p,float height,int ink)
        {
            m.Rod(p,p+V(.11f,height*.66f),height*.23f,height*.18f,ink,5);
            m.Rod(p+V(.11f,height*.66f),p+V(.15f,height),height*.18f,.005f,0xc7ece6,5);
        }

        // Physical course furniture gives the launch line a recognizable silhouette without HUD text.
        internal static void StartFlag(ArcticMesh m)
        {
            m.Rod(V(0,0),V(0,2.77f),.051f,.042f,0x566777);
            m.Stone(V(0,2.80f),V(.14f,.14f,.15f),ArcticCast.Gold);
            m.Quad(V(0,2.65f),V(.71f,2.58f),V(.66f,2.18f),V(0,2.24f),ArcticCast.Red,Front);
            m.Face(V(.67f,2.58f),V(1.06f,2.42f),V(.65f,2.18f),ArcticCast.DarkRed,Front);
            m.Quad(V(.17f,2.57f,-.01f),V(.22f,2.57f,-.01f),V(.44f,2.28f,-.01f),V(.33f,2.30f,-.01f),ArcticCast.Shell,Front);
            m.Stone(V(.07f,.03f),V(.72f,.20f,.55f),0xcadbdc,0,7,4);
        }

        internal static void Marker(ArcticMesh m)
        {
            m.Rod(V(0,0),V(0,.64f),.035f,.025f,0x677f89,6);
            m.Rod(V(0,.39f),V(0,.54f),.035f,.033f,ArcticCast.Shell,6);
            m.Rod(V(0,.54f),V(0,.66f),.032f,.029f,ArcticCast.Red,6);
            m.Face(V(0,.62f),V(.29f,.55f),V(0,.49f),ArcticCast.Red,Front);
        }
    }
}
