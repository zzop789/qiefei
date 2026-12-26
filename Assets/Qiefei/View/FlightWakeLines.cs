using UnityEngine;
using UnityEngine.Rendering;

namespace Qiefei
{
    internal sealed class FlightWakeLines
    {
        internal const int TrailPoints = 8, RingCount = 6;
        const int RingSegments = 24;

        // 实速提亮白芯和浅蓝尾环，冲刺时由同挂点的屏幕尾流接续。
        static readonly Color LowSpeed = new Color32(97, 182, 208, 255);
        static readonly Color MidSpeed = new Color32(207, 247, 253, 255);
        static readonly Color RingColor = new Color32(226, 254, 255, 255);
        static readonly Color Halo = new Color32(177, 246, 255, 255);

        readonly LineRenderer core, glow;
        readonly LineRenderer[] rings = new LineRenderer[RingCount];
        readonly Vector3[] unitRing = new Vector3[RingSegments];
        readonly Vector3[] ringPositions = new Vector3[RingSegments];
        readonly Gradient coreGradient = new Gradient(), glowGradient = new Gradient();
        readonly GradientColorKey[] colors = new GradientColorKey[TrailPoints];
        readonly GradientColorKey[] haloColors = { new GradientColorKey(Halo, 0), new GradientColorKey(Halo, 1) };
        readonly GradientAlphaKey[] coreAlphas = new GradientAlphaKey[TrailPoints];
        readonly GradientAlphaKey[] glowAlphas = new GradientAlphaKey[TrailPoints];

        internal FlightWakeLines(Transform parent, Material material)
        {
            Transform root = ArcticStage.Group(parent, "Flight wake");
            glow = MakeLine(root, "Trail glow", material, TrailPoints, 1);
            core = MakeLine(root, "Trail core", material, TrailPoints, 2);
            var taper = AnimationCurve.Linear(0, 1, 1, .12f);
            glow.widthCurve = taper;
            core.widthCurve = taper;

            for (int i = 0; i < RingSegments; i++)
            {
                float angle = 2f * Mathf.PI * i / RingSegments;
                unitRing[i] = new Vector3(.32f * Mathf.Cos(angle), Mathf.Sin(angle), 0);
            }
            for (int i = 0; i < rings.Length; i++)
            {
                var ring = MakeLine(root, "Wake ring " + (i + 1), material, RingSegments, 0);
                ring.loop = true;
                rings[i] = ring;
            }
        }

        static LineRenderer MakeLine(Transform parent, string name, Material material, int points, int order)
        {
            var line = ArcticStage.Group(parent, name).gameObject.AddComponent<LineRenderer>();
            line.enabled = false;
            line.sharedMaterial = material;
            line.shadowCastingMode = ShadowCastingMode.Off;
            line.receiveShadows = false;
            line.useWorldSpace = true;
            line.alignment = LineAlignment.View;
            line.sortingOrder = order;
            line.positionCount = points;
            return line;
        }

        internal void Hide()
        {
            core.enabled = false;
            glow.enabled = false;
            HideRings();
        }

        internal void HideRings()
        {
            foreach (var ring in rings) ring.enabled = false;
        }

        internal void DrawTrail(Vector3[] positions, float[] strengths, in FlightWakeSettings.Values settings)
        {
            for (int i = 0; i < TrailPoints; i++)
            {
                float along = i / (float)(TrailPoints - 1);
                float speed = strengths[i];
                Color color = speed < .65f
                    ? Color.Lerp(LowSpeed, MidSpeed, Mathf.InverseLerp(.25f, .65f, speed))
                    : Color.Lerp(MidSpeed, Color.white, Mathf.InverseLerp(.65f, .95f, speed));
                float alpha = Mathf.SmoothStep(0f, 1f, speed) * (1f - along);
                colors[i] = new GradientColorKey(color, along);
                coreAlphas[i] = new GradientAlphaKey(alpha, along);
                glowAlphas[i] = new GradientAlphaKey(alpha * settings.GlowAlpha, along);
            }
            coreGradient.SetKeys(colors, coreAlphas);
            // A cool edge keeps the full-speed white core visible against snow and bright sky.
            glowGradient.SetKeys(haloColors, glowAlphas);
            core.colorGradient = coreGradient;
            glow.colorGradient = glowGradient;
            core.widthMultiplier = Mathf.Lerp(settings.CoreWidth, 1.5f * settings.CoreWidth, strengths[0]);
            glow.widthMultiplier = settings.GlowWidthMultiplier * core.widthMultiplier;
            core.SetPositions(positions);
            glow.SetPositions(positions);
            core.enabled = true;
            glow.enabled = settings.GlowAlpha > 0f;
        }

        internal void DrawRing(int index, Vector3 center, float radius, float strength)
        {
            var ring = rings[index];
            ring.enabled = strength > .001f && radius > 0;
            if (!ring.enabled) return;

            for (int i = 0; i < RingSegments; i++)
                ringPositions[i] = center + radius * unitRing[i];
            ring.SetPositions(ringPositions);
            var color = RingColor;
            color.a = .8f * strength;
            ring.startColor = color;
            ring.endColor = color;
            ring.widthMultiplier = Mathf.Lerp(.028f, .057f, strength);
        }
    }
}
