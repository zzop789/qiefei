using System.Collections.Generic;
using UnityEngine;

namespace Qiefei
{
    // Coloured strips are built once. Their real depth and the flight lens drive all apparent motion.
    internal sealed class WinterVista
    {
        internal const float Width = 76f;
        readonly List<Vector3> positions = new List<Vector3>();
        readonly List<Color> colors = new List<Color>();
        readonly List<int> indices = new List<int>();

        static Color Paint(int rgb, float alpha = 1)
        {
            Color c = new Color32((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb, 255);
            c.a = alpha;
            return QualitySettings.activeColorSpace == ColorSpace.Linear ? c.linear : c;
        }

        // Each new column joins the previous one, from the valley floor to the feathered crest.
        void Point(float x, float y, Color color)
        {
            positions.Add(new Vector3(x,y,0));
            colors.Add(color);
        }

        void Join(int count)
        {
            int start = positions.Count - count * 2;
            for (int i = start; i < start + count - 1; i++)
            {
                indices.Add(i); indices.Add(i + 1); indices.Add(i + count);
                indices.Add(i + 1); indices.Add(i + count + 1); indices.Add(i + count);
            }
        }

        Mesh Finish(string name)
        {
            var mesh = new Mesh { name = name };
            mesh.SetVertices(positions);
            mesh.SetColors(colors);
            mesh.SetTriangles(indices, 0);
            return mesh;
        }

        // Individual heights at two-metre intervals. Wrap interpolation and shading at the same sample.
        static readonly float[] Far = {
            3.2f,3.8f,4.3f,5.7f,6.2f,5.1f,4.6f,3.3f,3.0f,3.4f,4.7f,4.2f,3.9f,
            2.6f,2.4f,3.1f,3.6f,5.2f,5.9f,5.4f,5.7f,4.8f,4.4f,3.1f,3.6f,3.2f,
            4.3f,4.9f,4.6f,5.2f,6.6f,5.6f,5.2f,4.1f,3.5f,3.9f,3.1f,2.7f
        };
        static readonly float[] Near = {
            1.4f,1.8f,2.6f,2.5f,2.0f,1.6f,1.4f,1.7f,2.4f,2.8f,3.4f,2.7f,2.3f,
            2.5f,2.1f,1.5f,1.3f,1.7f,1.8f,2.3f,2.1f,1.6f,1.2f,1.6f,2.0f,2.2f,
            2.8f,3.1f,2.7f,1.9f,1.3f,1.1f,1.3f,2.0f,2.5f,3.3f,2.3f,1.9f
        };

        static float Ridge(float[] heights, float x)
        {
            float f = Mathf.Repeat(x / Width, 1) * heights.Length;
            int k = Mathf.FloorToInt(f);
            float t = f-k;
            int n = heights.Length;
            float a = heights[(k+n-1)%n], b = heights[k%n], c = heights[(k+1)%n], d = heights[(k+2)%n];
            float h = b + .5f*t*(c-a + t*(2*a-5*b+4*c-d + t*(3*(b-c)+d-a)));
            float phase = x * (2*Mathf.PI / Width);
            return h + .06f*Mathf.Sin(34*phase) + .025f*Mathf.Sin(63*phase);
        }

        internal static Mesh Mountains(bool far)
        {
            var m = new WinterVista();
            var heights = far ? Far : Near;
            var haze = Paint(far ? 0xe3d0c9 : 0xc4cfd2);
            var basin = Paint(far ? 0xa8b7ca : 0x859fb7);
            var shade = Paint(far ? 0xc2cbdc : 0x9fb5c8);
            var snow = Paint(far ? 0xeed8c6 : 0xcad1d2);
            var rim = Paint(far ? 0xf6dfc6 : 0xe1d6ca);
            const int samples = 608;
            for (int i=0; i<=samples; i++)
            {
                float x = i * (Width / samples);
                float h = Ridge(heights, x);
                float a = i * (2*Mathf.PI / samples);
                // Light catches slopes facing right. Soft tongues of snow run below the shoulder.
                float slope = Ridge(heights, x-.66f)-Ridge(heights, x+.66f);
                float light = Mathf.SmoothStep(0, 1, .51f + .68f*slope);
                float fold = Mathf.Sin(23*a + 1.3f*Mathf.Sin(12*a)) + .52f*Mathf.Cos(49*a);
                float line = .78f + .061f*Mathf.Sin(12*a) + .07f*fold;
                var crest = Color.Lerp(shade, snow, light);
                var shoulder = Color.Lerp(basin, crest, .38f + .19f*fold);
                var edge = Color.Lerp(crest, rim, .24f + .5f*light);
                m.Point(x,-.5f, haze);
                m.Point(x,h*.29f, Color.Lerp(haze, basin, .23f));
                m.Point(x,h*(line-.22f), Color.Lerp(basin,haze,.33f));
                m.Point(x,h*(line-.025f), shoulder);
                m.Point(x,h*line, Color.Lerp(crest,basin,.18f-.11f*fold));
                m.Point(x,h*.96f, crest);
                m.Point(x,h-.025f, edge);
                edge.a = 0;
                m.Point(x,h+.024f, edge);
                if (i>0) m.Join(8);
            }
            if (!far) m.Foothills();
            else
            {
                m.Wisp(5,2.45f,4.2f,.11f,.21f);
                m.Wisp(23,2,6.3f,.17f,.22f);
                m.Wisp(42,2.65f,5.1f,.16f,.2f);
                m.Wisp(59,3.16f,4.6f,.09f,.18f);
            }
            return m.Finish(far ? "Distant sunlit snow" : "Glacier foothills");
        }

        static float Hill(float x)
        {
            float a = x * (2*Mathf.PI/Width);
            return .66f + .2f*Mathf.Cos(4*a) + .11f*Mathf.Sin(9*a);
        }

        // Distant tree groups break up the skyline without adding objects to the course or using its RNG.
        void Foothills()
        {
            var mist = Paint(0xb0c4cd);
            var fir = Paint(0x819eb0);
            var crown = Paint(0x8da7b8);
            for (int i=1; i<190; i++)
            {
                float x = .4f*i + .12f*Mathf.Cos(i*4.7f);
                float stand = .42f + .4f*Mathf.Sin(x*1.34f) + .3f*Mathf.Sin(x*2.1f);
                if (stand<.35f) continue;
                float y = Hill(x)-.08f;
                float h = .23f + stand*(.37f+.19f*Mathf.Cos(i*8.6f));
                // Three overlapping boughs taper into the same colour as the ridge at their feet.
                for (int j=0; j<3; j++)
                {
                    float w = h*(.27f-.04f*j);
                    float baseY = y + j*h*.23f;
                    int start=positions.Count;
                    Point(x-w,baseY,fir);
                    Point(x,baseY+h*.54f,crown);
                    Point(x+w,baseY,fir);
                    indices.Add(start); indices.Add(start+1); indices.Add(start+2);
                }
            }
            for (int i=0; i<=304; i++)
            {
                float x = i * .25f;
                float y = Hill(x);
                Point(x,-.5f,mist);
                Point(x,y-.02f,fir);
                Point(x,y,new Color(fir.r,fir.g,fir.b,0));
                if (i>0) Join(3);
            }
        }

        // Wind-stretched translucent strands. Leave open sky around the player's usual height.
        internal static Mesh Clouds()
        {
            var m = new WinterVista();
            for (int k = 0; k < 9; k++)
            {
                float x = 4.2f + k*8.4f, y = 7.45f + 2.4f*Mathf.Sin(4.35f*k+.8f);
                float w = 2.1f + k%3 * .86f;
                m.Wisp(x,y,w,.12f,.32f);
                m.Wisp(x+.29f*w*Mathf.Cos(k*5),y+.095f,w*.68f,.2f,.31f);
                if (k%3 != 2) m.Wisp(x-.31f*w,y-.17f,w*.45f,.055f,.22f);
            }
            return m.Finish("High cirrus");
        }

        void Wisp(float x, float y, float w, float height, float opacity)
        {
            var solar = Paint(0xffe6cf, 0);
            for (int i = 0; i<=24; i++)
            {
                float t = i/12f - 1, weight = 1 - t*t;
                float u = x + w*t, v = y + .06f*t + .024f*Mathf.Sin(7*t+x);
                Point(u,v-height*weight,solar);
                Point(u,v,new Color(solar.r,solar.g,solar.b,weight*opacity));
                Point(u,v+height*weight,solar);
                if (i>0) Join(3);
            }
        }
    }
}
