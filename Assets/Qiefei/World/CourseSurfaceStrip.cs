using UnityEngine;

namespace Qiefei
{
    // A static, scene-authored material region. The 3D box crosses the X/Y gameplay plane at Z=0.
    [DisallowMultipleComponent, RequireComponent(typeof(BoxCollider))]
    public sealed class CourseSurfaceStrip : MonoBehaviour
    {
        [SerializeField] private SurfaceKind surface = SurfaceKind.Snow;
        public SurfaceKind Surface => surface;

        // Flow: scene builder -> named strip with its top at ground level -> SceneCourse's downward query.
        public void Configure(SurfaceKind material, float startX, float endX)
        {
            if (endX <= startX) throw new System.ArgumentException("The strip must have positive length.");
            surface = material;
            transform.position = new Vector3((startX + endX) * 0.5f, -0.25f, 0);
            transform.rotation = Quaternion.identity;
            transform.localScale = Vector3.one;
            var box = GetComponent<BoxCollider>();
            box.center = Vector3.zero;
            box.size = new Vector3(endX - startX, 0.5f, 4f);
            box.isTrigger = true;
        }
    }
}
