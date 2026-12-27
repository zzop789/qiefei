using UnityEngine;
using static Qiefei.ArcticMesh;

namespace Qiefei
{
    // The landscape is made from repeatable painted ice shelves. Only the playable strip follows world metres.
    internal static class ArcticLandscape
    {
        internal const float GroundWidth = 12f;
        static readonly Vector3 Front = Vector3.back;

        static void Surface(ArcticMesh m,Vector3 a,Vector3 b,Vector3 c,Vector3 d,int ink)
        {
            m.Quad(a,b,c,d,ink,Vector3.up+Front);
        }

        internal static void Ground(ArcticMesh m,SurfaceKind kind,int pattern)
        {
            bool ice=kind==SurfaceKind.Ice, soft=kind==SurfaceKind.Powder;
            int top=ice?0x83b7be:soft?0xd3bba6:0xb4c4ca;
            int edge=ice?0x72abb4:soft?0xb6a396:0x92abb9;
            // At 100 m/s two-metre repeated teeth advance a whole period per physics step.
            // Keep surface cues at the lip, with broad low-contrast irregular facets underneath.
            int wall=ice?0x61879b:soft?0x798d9b:0x6e889c;
            int facet=ice?0x7498ac:soft?0x879ea9:0x829db1;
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
                    m.Rod(V(pos,-.11f,-1.31f),V(pos+.57f,-.18f,-1.73f),.015f,.010f,0xb9d6d6,5);
                    m.Rod(V(pos+.57f,-.18f,-1.73f),V(pos+.38f,-.23f,-1.92f),.012f,.007f,0xb9d6d6,5);
                }
                else
                {
                    float breadth=soft?.83f:.42f;
                    m.Stone(V(pos,-.03f,-.74f),V(breadth,.075f,.24f),top,0,7,3);
                    m.Stone(V(pos+.40f,-.16f,-1.65f),V(.22f,.045f,.11f),top,0,7,3);
                }
            }
            // World-locked ice seams remain visible on long stretches between relay points.
            int depth = ice ? 0x567b8f : soft ? 0x617886 : 0x5b7689;
            int seam = ice ? 0x61899e : soft ? 0x728898 : 0x68849a;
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
                Crystal(m,V(9.2f,0,2.22f),.63f,0x7aabb5);
                Crystal(m,V(9.51f,0,2.21f),.36f,0x99bec2);
            }
            else
            {
                m.Stone(V(8.8f,0,2.25f),V(1.45f,.41f,.83f),0x95aeb9,7,7,4);
                m.Stone(V(8.72f,.10f,2.19f),V(1.23f,.26f,.76f),top,7,7,4);
                m.Stone(V(9.57f,.02f,2.17f),V(.58f,.24f,.46f),top,-9,8,4);
            }
        }

        static void Crystal(ArcticMesh m,Vector3 p,float height,int ink)
        {
            m.Rod(p,p+V(.11f,height*.66f),height*.23f,height*.18f,ink,5);
            m.Rod(p+V(.11f,height*.66f),p+V(.15f,height),height*.18f,.005f,0xaac9ca,5);
        }

    }
}
