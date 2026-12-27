using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Qiefei
{
    // Flow: the same node sample drives the ground model, pickup, counter and map.
    // This pool has no colliders and never consumes course or rescue randomness.
    internal sealed class WorldFlagField
    {
        const float Depth = .86f;
        const int Threads = 3, Samples = 12;
        static readonly int Texture = Shader.PropertyToID("_MainTex"), Gust = Shader.PropertyToID("_Gust");
        readonly Transform root;
        readonly Mesh mesh;
        readonly Material material;
        readonly MaterialPropertyBlock block = new MaterialPropertyBlock();
        readonly List<MeshRenderer> pool = new List<MeshRenderer>();
        readonly LineRenderer[] strands = new LineRenderer[Threads];
        readonly Vector3[] points = new Vector3[Samples];
        readonly ContentCatalog catalog;
        readonly WorldFlagSettings style;
        FlagToss flight;
        int visible;

        internal WorldFlagField(Transform parent, ContentCatalog catalog)
        {
            this.catalog = catalog;
            style = catalog.WorldFlags;
            root = ArcticStage.Group(parent, "World flags");
            mesh = WorldFlagModel.Create();
            material = new Material(catalog.FlagCloth) { name = "Windblown pennant" };
            AddModel();
            AddModel();
            for (int i = 0; i < Threads; i++)
            {
                var line = ArcticStage.Group(root, "Loose snow").gameObject.AddComponent<LineRenderer>();
                line.enabled = false;
                line.sharedMaterial = catalog.WakeMaterial;
                line.useWorldSpace = false;
                line.shadowCastingMode = ShadowCastingMode.Off;
                line.receiveShadows = false;
                line.positionCount = Samples;
                line.widthCurve = AnimationCurve.Linear(0, 1, 1, .06f);
                line.widthMultiplier = i == 0 ? .092f : .051f;
                strands[i] = line;
            }
        }

        void AddModel()
        {
            var item = ArcticStage.Group(root, "Node flag").gameObject;
            item.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = item.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            renderer.enabled = false;
            pool.Add(renderer);
        }

        internal void Reset()
        {
            flight = default;
            foreach (var line in strands) line.enabled = false;
            foreach (var flag in pool) flag.enabled = false;
        }

        internal void Dispose()
        {
            Object.Destroy(material);
            Object.Destroy(mesh);
            if (root) Object.Destroy(root.gameObject);
        }

        // An extended base lets the partner remain in front of the same flag when both marks coincide.
        static float Extension(float metres, float target) =>
            target > 0 && Mathf.Abs(metres - target) < 1.6f ? .62f : 0;

        float Width(NodeProgress nodes) =>
            Mathf.Min(Mathf.Clamp(style.Width, .6f, 2.5f), nodes.Spacing * .82f);

        // Leave room for the real cap, flutter and the dot below the partner label, even during a zoom.
        internal float RescueClearance(NodeProgress nodes, float target, float pixelsPerMetre)
        {
            if (nodes.Spacing <= 0 || target <= 0 || pixelsPerMetre <= 0) return 0;
            int nearest = Mathf.Max(nodes.Count + 1, Mathf.RoundToInt(target / nodes.Spacing));
            float pole = nearest * nodes.Spacing;
            float width = Width(nodes);
            float extension = Extension(pole, target);
            float gap = Mathf.Max(pole - target, target - (pole + width)) * pixelsPerMetre;
            float overlap = extension > 0 ? 1 : Mathf.InverseLerp(70, 42, gap);
            return overlap * (width * (WorldFlagModel.Mast + extension + .12f) * pixelsPerMetre + 32);
        }

        internal void Present(RunFrame f, ChaseProjection view, SnowReading snow, NodeProgress nodes,
            bool crossed, float pickupAt, float pickupHeight)
        {
            if (view.Span <= 0 || f.LaunchSpeed <= 0 || f.Phase == RunPhase.Finished)
            {
                Reset();
                return;
            }
            var lens = view.Lens;
            float width = Width(nodes);
            if (crossed)
                flight = new FlagToss(NodeProgress.RankAt(nodes.Count), pickupAt, pickupHeight, width,
                    Extension(nodes.Count * nodes.Spacing, snow.Target), style, lens);

            visible = 0;
            int last = Mathf.FloorToInt((view.Travel + (1 - view.Pivot) * view.Span + .1f) / nodes.Spacing);
            for (int n = nodes.Count + 1; n > 0 && n <= last; n++)
            {
                float metres = n * nodes.Spacing, forward = metres - view.Travel;
                float clear = Mathf.Max(Mathf.InverseLerp(.35f, 1.45f, forward / width),
                    Mathf.InverseLerp(1, 2.5f, f.Y / width));
                Draw(lens, new Vector2(forward, width * WorldFlagModel.Pivot), width, NodeProgress.RankAt(n),
                    f.Time, Mathf.Lerp(.82f, 1, clear), Extension(metres, snow.Target), 0, 0);
            }

            float u = flight.Progress(f.Time);
            if (u >= 0 && u < 1)
            {
                float gust = FlagToss.Smooth(0, .2f, u);
                float size = flight.Width * (1 - .23f * FlagToss.Smooth(.58f, 1, u));
                float clear = Mathf.Max(FlagToss.Smooth(0, .14f, u), Mathf.InverseLerp(1, 2.5f, pickupHeight / size));
                Draw(lens, flight.At(u, lens), size, flight.Rank, f.Time,
                    FlagToss.Opacity(u) * Mathf.Lerp(.82f, 1, clear), flight.Extension * (1 - gust), u, FlagToss.Roll(u));
                DrawSlipstream(lens, u);
            }
            else foreach (var line in strands) line.enabled = false;
            for (int i = visible; i < pool.Count; i++) pool[i].enabled = false;
        }

        // Put the prop behind the player and compensate for parallax so the pole meets the real metre mark.
        static Vector3 OnPlane(DollyLens lens, Vector2 point)
        {
            float scale = lens.ScaleAt(Depth);
            return new Vector3(lens.FocusX + scale * point.x, scale * point.y, Depth);
        }

        void Draw(DollyLens lens, Vector2 at, float width, int rank, float clock, float alpha,
            float extension, float u, float angle)
        {
            if (visible == pool.Count) AddModel();
            var item = pool[visible++];
            var pivot = item.transform;
            pivot.localPosition = OnPlane(lens, at);
            float spin = Mathf.Sin(u * Mathf.PI * 3f);
            pivot.localRotation = Quaternion.Euler(12 * spin, -26 * spin, angle);
            pivot.localScale = Vector3.one * (width * lens.ScaleAt(Depth));
            block.SetTexture(Texture, catalog.NodeFlag(rank));
            block.SetVector(Gust, new Vector4(6.4f * clock + 1.87f * rank + u * 10f,
                FlagToss.Smooth(0, .26f, u), alpha, extension));
            item.SetPropertyBlock(block);
            item.sortingOrder = u > 0 ? 2 : 0;
            item.enabled = true;
        }

        // Tapered, open wisps trace the rising part of the same arc without adding a ring behind the player.
        void DrawSlipstream(DollyLens lens, float u)
        {
            float strength = FlagToss.Smooth(0, .09f, u) * (1 - FlagToss.Smooth(.38f, .82f, u));
            for (int k = 0; k < strands.Length; k++)
            {
                var line = strands[k];
                line.enabled = strength > .001f;
                if (!line.enabled) continue;
                float side = k == 0 ? 0 : k == 1 ? -.23f : .21f;
                for (int i = 0; i < Samples; i++)
                {
                    float p = i / (Samples - 1f);
                    float t = Mathf.Max(0, u - p * (.18f - .037f * k));
                    var v = flight.At(t, lens);
                    v.x += side * (1 + p * .5f);
                    v.y += side * Mathf.Cos(p * 4 + k) - flight.Width * .72f * (1 - FlagToss.Smooth(0, .14f, t));
                    points[i] = OnPlane(lens, v) + Vector3.forward * .08f;
                }
                line.startColor = new Color(.88f, .98f, 1, .95f * strength);
                line.endColor = new Color(.42f, .86f, 1, 0);
                line.SetPositions(points);
            }
        }
    }
}
