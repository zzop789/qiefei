using System;
using UnityEngine;

namespace Qiefei
{
    // The preview scene lacks the game's skinning update loop. Bake each scrubbed pose before rendering it.
    internal sealed class ActorPreviewSkin : IDisposable
    {
        readonly SkinnedMeshRenderer source;
        readonly Mesh sampled;
        readonly GameObject display;

        internal ActorPreviewSkin(GameObject instance)
        {
            source = instance.GetComponentInChildren<SkinnedMeshRenderer>();
            display = new GameObject("Preview surface");
            display.transform.SetParent(source.transform, false);
            sampled = new Mesh();
            sampled.MarkDynamic();
            display.AddComponent<MeshFilter>().sharedMesh = sampled;
            display.AddComponent<MeshRenderer>().sharedMaterial = source.sharedMaterial;
            source.enabled = false;
        }

        internal void Refresh() => source.BakeMesh(sampled);
        public void Dispose()
        {
            UnityEngine.Object.DestroyImmediate(display);
            UnityEngine.Object.DestroyImmediate(sampled);
        }
    }
}
