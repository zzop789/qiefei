using UnityEngine;
using static Qiefei.DemoPaint;
using static Qiefei.ArcticMesh;

namespace Qiefei
{
    // Only used to reconstruct missing demonstration assets. Templates do not depend on this geometry.
    internal static class DemoHeroPenguinRecipe
    {
        internal static void Body(ArcticMesh m)
        {
            PenguinBody(m, Ink);
            m.Stone(V(-.245f,-.04f,.30f),V(.64f,.24f,.115f),Deep,17);
            m.Rod(V(.13f,-.035f,0),V(.10f,.09f,0),.296f,.295f,Red,12);
            m.Face(V(.10f,.16f,-.28f),V(-.33f,.36f,-.24f),V(-.19f,.17f,-.33f),Red,Vector3.back);
            m.Face(V(-.18f,.24f,-.31f),V(-.48f,.22f,-.27f),V(-.32f,.14f,-.32f),DarkRed,Vector3.back);
        }

        // 只有演示网格使用这些附加形变。使用颜色分区选中两只脚和背面的翅膀，不修改通用骨架或动作表。
        internal static void AddStruggle(Mesh mesh, ArcticPalette palette)
        {
            var points = mesh.vertices;
            var uv = mesh.uv;
            var normals = mesh.normals;
            void Bend(string label, int ink, float limit, Vector3 hinge, float angle, Vector3 reach)
            {
                var shifts = new Vector3[points.Length];
                var turns = new Vector3[points.Length];
                var colour = palette.Ink(ink);
                var rotate = Quaternion.Euler(0,0,angle);
                for (int i = 0; i < points.Length; i++)
                {
                    var p = points[i];
                    if (uv[i] != colour || (ink == Deep ? p.z < limit : p.x > limit)) continue;
                    float t = Mathf.Clamp01((hinge.x-p.x)*4.2f);
                    shifts[i] = hinge + rotate*(p-hinge) + t*reach - p;
                    turns[i] = rotate*normals[i] - normals[i];
                }
                mesh.AddBlendShapeFrame(label,100,shifts,turns,null);
            }
            Bend("KickLeft",Orange,-.34f,V(-.41f,-.17f,-.13f),35,V(-.18f,-.05f,-.04f));
            Bend("KickRight",Gold,-.34f,V(-.42f,-.15f,.13f),-86,V(-.38f,.39f,0));
            Bend("FarWing",Deep,.21f,V(-.02f,0,.30f),-96,V(-.015f,.18f,.04f));
        }
    }
}
