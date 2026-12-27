using System.Collections.Generic;
using UnityEngine;

namespace Qiefei
{
    // Unit-width model shared by the planted and airborne flags. U >= 0 marks fabric.
    // Negative U marks the painted pole. V = 0 on the foot allows the rescue pole to extend.
    internal static class WorldFlagModel
    {
        internal const float Mast = 1.56f;
        internal const float Pivot = .78f;

        internal static Mesh Create()
        {
            var points = new List<Vector3>();
            var colors = new List<Color>();
            var uv = new List<Vector2>();
            var triangles = new List<int>();
            void Add(float x, float y, float z, Color color, float u = -1, float v = 1)
            {
                points.Add(new Vector3(x, y - Pivot, z));
                uv.Add(new Vector2(u, v));
                colors.Add(color);
            }
            void Quad(int a, int b, int c, int d)
            {
                triangles.Add(a); triangles.Add(b); triangles.Add(c);
                triangles.Add(a); triangles.Add(c); triangles.Add(d);
            }

            // Two-sided ice-blue shaft with a sunlit ridge. Bands and the finial turn with the shaft.
            void Shaft(float bottom, float top, float radius, float depth, Color light, Color shade)
            {
                for (int i = 0; i <= 8; i++)
                {
                    float a = (i / 8f - .5f) * Mathf.PI;
                    float x = radius * Mathf.Sin(a), z = depth - radius * Mathf.Cos(a);
                    Color tint = Color.Lerp(shade, light, Mathf.Pow(Mathf.Max(0f, Mathf.Cos(a + .30f)), 2));
                    int k = points.Count;
                    Add(x, bottom, z, tint, -1, bottom <= 0 ? 0 : 1);
                    Add(x, top, z, tint);
                    if (i > 0) Quad(k - 2, k - 1, k + 1, k);
                }
            }
            Color ink = new Color32(16, 46, 69, 255), frost = new Color32(245, 253, 255, 255);
            Color honey = new Color32(255, 216, 106, 255);
            Shaft(0, Mast, .032f, 0, frost, ink);
            Shaft(.10f, .18f, .037f, -.006f, honey, ink);
            Shaft(Mast - .72f, Mast - .66f, .038f, -.006f, honey, ink);
            Shaft(Mast - .065f, Mast, .038f, -.006f, honey, ink);

            // The flag is fixed along the stitched edge. The shader curls each column in Y and Z.
            const int columns = 24, rows = 5;
            for (int i = 0; i <= columns; i++)
            for (int j = 0; j <= rows; j++)
            {
                float u = i / (float)columns, v = j / (float)rows;
                int k = points.Count;
                Add(.006f + u, Mast - .75f * (1 - v), -.012f, Color.white, u, v);
                if (i > 0 && j > 0) Quad(k - rows - 2, k - rows - 1, k, k - 1);
            }

            // Small faceted cap, with outline visible against both sky and snow.
            void Cap(float r, float depth, Color light, Color shade)
            {
                int origin = points.Count;
                Add(-r * .28f, Mast + .028f, depth - r, light);
                for (int i = 0; i <= 12; i++)
                {
                    float a = 2 * Mathf.PI * i / 12;
                    Add(r * Mathf.Cos(a), Mast + r * Mathf.Sin(a) + .014f, depth, shade);
                    if (i == 0) continue;
                    triangles.Add(origin); triangles.Add(origin + i); triangles.Add(origin + i + 1);
                }
            }
            Cap(.072f, -.038f, ink, ink);
            Cap(.054f, -.052f, frost, honey);
            var mesh = new Mesh { name = "Snow pennant" };
            mesh.SetVertices(points);
            mesh.SetColors(colors);
            mesh.SetUVs(0, uv);
            mesh.SetTriangles(triangles, 0);
            // Include the extended mast and the fabric wave in frustum culling.
            mesh.bounds = new Bounds(new Vector3(.46f, .45f, 0), new Vector3(1.35f, 3.15f, .7f));
            mesh.UploadMeshData(true);
            return mesh;
        }
    }
}
