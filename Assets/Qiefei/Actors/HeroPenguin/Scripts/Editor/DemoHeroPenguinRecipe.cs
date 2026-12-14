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
            m.Rod(V(.13f,-.035f,0),V(.10f,.09f,0),.296f,.295f,Red,12);
            m.Face(V(.10f,.16f,-.28f),V(-.33f,.36f,-.24f),V(-.19f,.17f,-.33f),Red,Vector3.back);
            m.Face(V(-.18f,.24f,-.31f),V(-.48f,.22f,-.27f),V(-.32f,.14f,-.32f),DarkRed,Vector3.back);
        }
    }
}
