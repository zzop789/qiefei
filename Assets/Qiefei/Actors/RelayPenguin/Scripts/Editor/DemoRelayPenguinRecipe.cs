using UnityEngine;
using static Qiefei.DemoPaint;
using static Qiefei.ArcticMesh;

namespace Qiefei
{
    // Only used to reconstruct missing demonstration assets. Templates do not depend on this geometry.
    internal static class DemoRelayPenguinRecipe
    {
        internal static void Body(ArcticMesh m)
        {
            PenguinBody(m, 0x355869);
            m.Rod(V(.11f,.01f,0), V(.09f,.09f,0), .275f, .28f, Aqua, 10);
        }
    }
}
