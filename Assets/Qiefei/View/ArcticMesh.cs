using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Qiefei
{
    // A single shared colour atlas lets the entire diorama use one material and one draw per rig part.
    internal sealed class ArcticPalette : IDisposable
    {
        readonly Dictionary<int, Vector2> swatches = new Dictionary<int, Vector2>();
        readonly Texture2D texture;
        bool dirty;
        internal readonly Material Material;
        internal Texture2D Atlas => texture;

        internal ArcticPalette()
        {
            // The serialized template keeps the URP Lit shader available in a stripped standalone build.
            var source = GameAssets.StageMaterial;
            texture = new Texture2D(256, 1, TextureFormat.RGBA32, false) {
                name = "Expedition colours", filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp
            };
            Material = new Material(source) { name = "Polar painted wood" };
            Material.SetTexture("_BaseMap", texture);
            Material.SetColor("_BaseColor", Color.white);
            Material.SetFloat("_Smoothness", 0.04f);
            Material.SetFloat("_Metallic", 0f);
            Material.enableInstancing = true;
        }

        // Geometry supplies RGB hex codes; atlas UVs stay stable across recycled terrain tiles.
        internal Vector2 Ink(int rgb)
        {
            if (swatches.TryGetValue(rgb, out var uv)) return uv;
            int index = swatches.Count;
            if (index >= texture.width) throw new InvalidOperationException("Arctic colour atlas is full.");
            texture.SetPixel(index, 0, new Color32((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb, 255));
            dirty = true;
            uv = new Vector2((index + 0.5f) / texture.width, 0.5f);
            swatches.Add(rgb, uv);
            return uv;
        }

        internal void Upload()
        {
            if (!dirty) return;
            texture.Apply(false, false);
            dirty = false;
        }

        public void Dispose()
        {
            if (Application.isPlaying)
            {
                UnityEngine.Object.Destroy(Material);
                UnityEngine.Object.Destroy(texture);
            }
            else
            {
                UnityEngine.Object.DestroyImmediate(Material);
                UnityEngine.Object.DestroyImmediate(texture);
            }
        }
    }

    // Flow: stage/animal factory -> faceted geometry -> a renderer with no gameplay collider.
    internal sealed class ArcticMesh
    {
        readonly List<Vector3> vertices = new List<Vector3>();
        readonly List<Vector3> normals = new List<Vector3>();
        readonly List<Vector2> uv = new List<Vector2>();
        readonly List<int> indices = new List<int>();
        readonly ArcticPalette palette;

        internal ArcticMesh(ArcticPalette palette) { this.palette = palette; }
        internal static Vector3 V(float x, float y, float z = 0) => new Vector3(x, y, z);

        // Triangles use independent normals. A surface hint keeps cylinder caps and silhouettes facing out.
        internal void Face(Vector3 a, Vector3 b, Vector3 c, int ink, Vector3 outward)
        {
            Vector3 normal = Vector3.Cross(b - a, c - a);
            if (normal.sqrMagnitude < 0.0000000001f) return;
            if (Vector3.Dot(normal, outward) < 0f) { var swap = b; b = c; c = swap; normal = -normal; }
            normal.Normalize();
            int start = vertices.Count;
            vertices.Add(a); vertices.Add(b); vertices.Add(c);
            normals.Add(normal); normals.Add(normal); normals.Add(normal);
            Vector2 colour = palette.Ink(ink);
            uv.Add(colour); uv.Add(colour); uv.Add(colour);
            indices.Add(start); indices.Add(start + 1); indices.Add(start + 2);
        }

        internal void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, int ink, Vector3 outward)
        {
            Face(a,b,c,ink,outward);
            Face(a,c,d,ink,outward);
        }

        // Ellipsoid sizes are full diameters; a Z rotation shapes the side-view silhouettes.
        internal void Stone(Vector3 p, Vector3 size, int ink, float angle = 0, int sides = 10, int rings = 6)
        {
            var rotation = Quaternion.Euler(0,0,angle);
            Vector3 Point(int row, int column)
            {
                float lat = (row / (float)rings - 0.5f) * Mathf.PI;
                float lon = column * 2f * Mathf.PI / sides;
                Vector3 unit = V(Mathf.Cos(lat) * Mathf.Cos(lon), Mathf.Sin(lat), Mathf.Cos(lat) * Mathf.Sin(lon));
                return p + rotation * Vector3.Scale(size * 0.5f, unit);
            }
            for (int j = 0; j < rings; j++)
            for (int i = 0; i < sides; i++)
            {
                Vector3 a = Point(j,i), b = Point(j,i+1), c = Point(j+1,i+1), d = Point(j+1,i);
                Quad(a,b,c,d,ink,(a+b+c+d)*0.25f-p);
            }
        }

        internal void Rod(Vector3 a, Vector3 b, float r1, float r2, int ink, int sides = 8)
        {
            Vector3 axis = (b-a).normalized;
            if (axis == Vector3.zero) return;
            Vector3 u = Vector3.Cross(axis, Mathf.Abs(axis.z) < 0.9f ? Vector3.forward : Vector3.up).normalized;
            Vector3 v = Vector3.Cross(axis,u);
            for (int k = 0; k < sides; k++)
            {
                float s = k*2*Mathf.PI/sides, t = (k+1)*2*Mathf.PI/sides;
                Vector3 s1 = u*Mathf.Cos(s)+v*Mathf.Sin(s), s2 = u*Mathf.Cos(t)+v*Mathf.Sin(t);
                Quad(a+s1*r1,a+s2*r1,b+s2*r2,b+s1*r2,ink,s1+s2);
                Face(a,a+s2*r1,a+s1*r1,ink,-axis);
                Face(b,b+s1*r2,b+s2*r2,ink,axis);
            }
        }

        internal void Box(Vector3 p, Vector3 size, int ink)
        {
            Vector3 h = size * 0.5f;
            for (int i = 0; i < 3; i++)
            {
                Vector3 n = i == 0 ? Vector3.right : i == 1 ? Vector3.up : Vector3.forward;
                Vector3 u = Vector3.Scale(i == 0 ? Vector3.up : Vector3.right,h);
                Vector3 v = Vector3.Scale(i == 2 ? Vector3.up : Vector3.forward,h);
                foreach (int sign in new[]{-1,1})
                {
                    Vector3 c = p + Vector3.Scale(n*sign,h);
                    Quad(c-u-v,c+u-v,c+u+v,c-u+v,ink,n*sign);
                }
            }
        }

        internal Mesh Finish(string name)
        {
            var mesh = new Mesh { name = name };
            if (vertices.Count > 65535) mesh.indexFormat = IndexFormat.UInt32;
            mesh.SetVertices(vertices); mesh.SetNormals(normals); mesh.SetUVs(0,uv);
            mesh.SetTriangles(indices,0); mesh.RecalculateBounds();
            return mesh;
        }
    }
}
