using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Qiefei
{
    // Adapts scene-owned physical surfaces to Rules; outside the authored patches the endless course continues.
    public sealed class SceneCourse : ICourse, ICourseBounds, IRelayCourse
    {
        readonly Scene scene;
        ICourse fallback;
        readonly RoundTuning defaults = new RoundTuning();
        readonly Dictionary<Collider, CourseSurfaceStrip> markers = new Dictionary<Collider, CourseSurfaceStrip>();
        PhysicsScene physics;
        RaycastHit[] hits = new RaycastHit[8];
        float[] edges = Array.Empty<float>();
        CourseSurfaceStrip[] intervals = Array.Empty<CourseSurfaceStrip>();
        float rayTop, rayBottom;
        int queryMask;
        bool axisAligned;

        public SceneCourse(Scene scene, ICourse fallback = null)
        {
            this.scene = scene;
            this.fallback = fallback ?? new ArcticCourse();
            Refresh();
        }

        // Call after moving/adding/removing level geometry. The normal race treats these boxes as stationary.
        public void Refresh()
        {
            if (!scene.IsValid() || !scene.isLoaded) throw new ArgumentException("A loaded course scene is required.");
            physics = scene.GetPhysicsScene();
            markers.Clear();
            queryMask = 0;
            axisAligned = true;
            rayTop = float.NegativeInfinity;
            rayBottom = float.PositiveInfinity;
            var boundaries = new SortedSet<float>();
            Physics.SyncTransforms();
            foreach (GameObject root in scene.GetRootGameObjects())
            {
                foreach (CourseSurfaceStrip marker in root.GetComponentsInChildren<CourseSurfaceStrip>())
                {
                    var box = marker.GetComponent<BoxCollider>();
                    if (!marker.isActiveAndEnabled || !box.enabled) continue;
                    Bounds b = box.bounds;
                    if (b.min.z > 0 || b.max.z < 0 || b.size.x <= 0 || b.size.y <= 0) continue;
                    markers.Add(box, marker);
                    queryMask |= 1 << box.gameObject.layer;
                    boundaries.Add(b.min.x);
                    boundaries.Add(b.max.x);
                    rayTop = Mathf.Max(rayTop, b.max.y + 1f);
                    rayBottom = Mathf.Min(rayBottom, b.min.y - 1f);
                    // An oblique box's top can vary across X. Query it at the real point at runtime.
                    if (Quaternion.Angle(box.transform.rotation, Quaternion.identity) > 0.001f) axisAligned = false;
                }
            }
            edges = new float[boundaries.Count];
            boundaries.CopyTo(edges);
            intervals = new CourseSurfaceStrip[Math.Max(0, edges.Length - 1)];
            if (!axisAligned) return;
            // Flat authored boxes have a constant ray result between adjacent faces. Physics resolves the
            // winning marker once per interval; moving, sliding and rendering can then sample allocation-free.
            for (int i = 0; i < intervals.Length; i++)
                intervals[i] = Query((edges[i] + edges[i + 1]) * 0.5f);
        }

        public ActorSpec ActorAt(int index, float time) => fallback.ActorAt(index, time);
        public void BeginRound(ArcticCourse layout) => fallback = layout;
        public int EndNear(float x) => fallback is ICourseBounds bounds ? bounds.EndNear(x) : fallback.FirstNear(x) + 24;
        public RelayProfile Profile(AnimalKind kind) => fallback is IRelayCourse layout ? layout.Profile(kind) : defaults.Animal(kind);
        public void ParkPenguin(int index, float x) => (fallback as IRelayCourse)?.ParkPenguin(index, x);
        public void ResetActors() => (fallback as IRelayCourse)?.ResetActors();
        public int FirstNear(float x) => fallback.FirstNear(x);

        // Half-open intervals give a shared boundary to the strip immediately ahead on +X.
        public SurfaceKind SurfaceAt(float x)
        {
            if (edges.Length < 2 || x < edges[0] || x >= edges[edges.Length - 1]) return fallback.SurfaceAt(x);
            int i = Array.BinarySearch(edges, x);
            if (i < 0) i = ~i - 1;
            CourseSurfaceStrip marker = axisAligned ? intervals[i] : Query(x);
            return marker != null ? marker.Surface : fallback.SurfaceAt(x);
        }

        CourseSurfaceStrip Query(float x)
        {
            var origin = new Vector3(x, rayTop, 0);
            int count;
            // Ignore scenery and components from other additive scenes sharing this physics scene.
            // Grow on saturation so a decoration above a marked box cannot mask the surface underneath.
            while ((count = physics.Raycast(origin, Vector3.down, hits, rayTop - rayBottom, queryMask,
                QueryTriggerInteraction.Collide)) == hits.Length)
                Array.Resize(ref hits, checked(hits.Length * 2));
            int winner = -1;
            CourseSurfaceStrip result = null;
            for (int i = 0; i < count; i++)
            {
                if (!markers.TryGetValue(hits[i].collider, out var marker)) continue;
                if (winner < 0 || hits[i].distance < hits[winner].distance)
                {
                    winner = i;
                    result = marker;
                }
            }
            return result;
        }
    }
}
