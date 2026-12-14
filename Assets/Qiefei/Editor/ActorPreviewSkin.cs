using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

[assembly: System.Runtime.CompilerServices.InternalsVisibleTo("Qiefei.Rules.Tests")]

namespace Qiefei
{
    // A preview scene doesn't run skinning every frame. Bake each visible skin on the
    // private instance, leaving ordinary meshes, their materials and hierarchy intact.
    internal sealed class ActorPreviewSkin : IDisposable
    {
        readonly List<(SkinnedMeshRenderer source, Mesh mesh, MeshRenderer display)> skins = new();
        readonly Renderer[] surfaces;

        internal ActorPreviewSkin(GameObject instance)
        {
            foreach (var source in instance.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                if (!source.sharedMesh || source.forceRenderingOff) continue;
                var display = new GameObject("Preview surface") { layer = source.gameObject.layer };
                SceneManager.MoveGameObjectToScene(display, instance.scene);
                display.transform.SetParent(source.transform, false);
                var mesh = new Mesh();
                mesh.MarkDynamic();
                display.AddComponent<MeshFilter>().sharedMesh = mesh;
                var renderer = display.AddComponent<MeshRenderer>();
                renderer.sharedMaterials = source.sharedMaterials;
                source.forceRenderingOff = true;
                skins.Add((source, mesh, renderer));
            }
            surfaces = instance.GetComponentsInChildren<Renderer>(true);
        }

        internal Bounds Refresh()
        {
            foreach (var (source, mesh, display) in skins)
            {
                display.enabled = source.enabled && source.sharedMesh;
                if (!display.enabled || !display.gameObject.activeInHierarchy) continue;
                source.BakeMesh(mesh);
                // Before the first draw Unity can still report the empty dynamic mesh's initial bounds.
                // Frame the deformed vertices immediately, even when the preview scene hasn't ticked.
                mesh.RecalculateBounds();
                display.localBounds = mesh.bounds;
            }
            Bounds? bounds = null;
            foreach (var renderer in surfaces)
            {
                if (!renderer.enabled || renderer.forceRenderingOff || !renderer.gameObject.activeInHierarchy) continue;
                if (renderer is not MeshRenderer && renderer is not SpriteRenderer) continue;
                var combined = bounds ?? renderer.bounds;
                combined.Encapsulate(renderer.bounds);
                bounds = combined;
            }
            return bounds ?? new Bounds(Vector3.zero, Vector3.one);
        }

        public void Dispose()
        {
            foreach (var (source, mesh, display) in skins)
            {
                if (source) source.forceRenderingOff = false;
                if (display) Object.DestroyImmediate(display.gameObject);
                Object.DestroyImmediate(mesh);
            }
            skins.Clear();
        }
    }
}
