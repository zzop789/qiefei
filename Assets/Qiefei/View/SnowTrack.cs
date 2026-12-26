using UnityEngine;
using static Qiefei.ArcticMesh;

namespace Qiefei
{
    // One displayed frame, shared by the distance panel and the world mark. No access to saves or rules.
    public readonly struct SnowReading
    {
        // The scorecard displays tenths of a metre. Keep its "same spot" case and the mesh in sync.
        internal const float SameStop = .05f;
        public readonly float Target, Remaining, Approach, Opacity;
        public readonly bool Passed;
        // Screen fractions are on the true playing plane. The horizon stays fixed when the lens opens.
        public readonly float Metres, MarkerAlpha, PivotHeight;
        public readonly Vector2 Pin;

        // Flow: the stage supplies signed metres to the stop and the first actual crossing time.
        internal SnowReading(float target, float remaining, float passedFor, SnowTuning settings,
            DollyLens lens, RunFrame display)
        {
            Target = target;
            Remaining = remaining;
            Passed = passedFor >= 0;
            Approach = Mathf.Clamp01(1f - remaining / settings.ApproachMetres);
            float fade = Mathf.Min(.4f, settings.PassSeconds);
            Opacity = !Passed ? 1f : fade > 0f ? Mathf.Clamp01((settings.PassSeconds - passedFor) / fade) : 0f;
            Metres = display.Distance;
            PivotHeight = display.Y / (2f * lens.HalfHeight);
            Pin = new Vector2(.5f + (remaining - lens.ShiftX) / (2f * lens.HalfWidth),
                .5f + lens.ShiftY / (2f * lens.HalfHeight));
            MarkerAlpha = settings.MarkerOpacity * Mathf.SmoothStep(0, 1, Approach * 6) *
                (Passed ? Mathf.Clamp01(1f - passedFor / .22f) : 1f);
        }
    }

    // Two pooled impressions on the front lip of the shelf. Neither can catch an animal or affect motion.
    internal sealed class SnowTrack
    {
        readonly Transform previous, fresh;
        SnowTuning settings;
        float target, origin, crossedAt, slideStart;
        bool sliding;
        internal SnowReading Reading { get; private set; }

        // Calls: ArcticStage owns the shared mesh, palette, transforms and their lifetime.
        internal SnowTrack(ArcticStage stage, Transform decor)
        {
            previous = stage.Part(decor, "Previous snow print", Impression, "Snow furrow");
            fresh = stage.Part(decor, "Settling snow print", Impression, "Snow furrow");
            Hide();
        }

        // Only normal restart or workbench audition changes the target. An animal never restarts the fade.
        internal void Begin(SnowTuning tuning, float priorMetres, float launchX)
        {
            settings = tuning;
            target = priorMetres;
            origin = launchX;
            crossedAt = -1f;
            sliding = false;
            Hide();
            previous.localPosition = V(origin + target, 0);
            previous.localScale = V(tuning.TrackLength, 1, 1);
        }

        void Hide()
        {
            ArcticStage.Toggle(previous, false);
            ArcticStage.Toggle(fresh, false);
            Reading = default;
        }

        // The existing lens is level with the ground. A shallow relief on the lip remains legible at grazing angles.
        internal void Present(RunFrame f, DollyLens lens)
        {
            if (settings == null || settings.TrackEnabled <= 0 || f.LaunchSpeed <= 0)
            {
                Hide();
                return;
            }

            float gap = origin + target - f.X;
            bool visible = false;
            if (target > 0)
            {
                // First crossing is latched even if an animal subsequently carries the penguin back a little.
                // 最远成绩可能在两个渲染帧间越线又被带回，线的位置仍取真实旋转中心。
                if (f.Chase.Crossed) crossedAt = Mathf.Min(f.Time, f.Chase.CrossedAt);
                else if (crossedAt < 0 && (f.Distance > target || gap < 0)) crossedAt = f.Time;
                Reading = new SnowReading(target, gap, crossedAt < 0 ? -1f : f.Time - crossedAt, settings, lens, f);
                float left = lens.ShiftX - lens.HalfWidth;
                float right = lens.ShiftX + lens.HalfWidth;
                visible = gap >= left - 1 && gap <= right + settings.TrackLength + 1;
                ArcticStage.Toggle(previous, visible);
                if (visible) previous.localScale = V(settings.TrackLength, 1, 1);
            }

            // Leave a real imprint as a slide slows. Short contacts and launches do not paint a full trail.
            bool finished = f.Phase == RunPhase.Finished;
            bool onIce = f.Phase == RunPhase.Slide || finished;
            if (onIce && !sliding) slideStart = f.X;
            sliding = onIce;
            float length = Mathf.Clamp(f.X - slideStart, 0f, settings.TrackLength);
            float settle = finished ? 1f : Mathf.SmoothStep(0, 1, Mathf.InverseLerp(14f, 4f, Mathf.Abs(f.Vx)));
            bool show = onIce && settle > .03f && (finished || length > .1f);
            ArcticStage.Toggle(fresh, show);
            if (!show) return;
            fresh.localPosition = V(f.X, 0);
            float freshLength = finished ? settings.TrackLength : length;
            if (visible)
            {
                // Clip only the leading track's tail. Both noses stay at the exact world stops.
                // A near miss should leave a visible stretch of ice, even if the marks overlap.
                float distance = Mathf.Abs(gap);
                float room = distance - Mathf.Min(.32f, distance * .18f);
                if (distance < SnowReading.SameStop) ArcticStage.Toggle(previous, false);
                else if (gap > 0f) previous.localScale = V(Mathf.Min(settings.TrackLength, room), 1, 1);
                else freshLength = Mathf.Min(freshLength, room);
            }
            fresh.localScale = V(freshLength, settle, 1);
        }

        // Local x = 0 is the stopping point. Length stretches the tail, never the point used for crossing.
        static void Impression(ArcticMesh m)
        {
            const int hollow = 0x24657b, shade = 0x3a92a3, packed = 0x88cede, snow = 0xfffdf4;
            var front = Vector3.back;
            void Ribbon(float a, float b, float ya, float yb, float wa, float wb, float z, int colour)
            {
                m.Quad(V(a,ya-wa,z), V(b,yb-wb,z), V(b,yb+wb,z), V(a,ya+wa,z), colour, front);
            }
            // A long tapered groove with two compressed ridges and a small roll of snow at the nose.
            Ribbon(-1, -.21f, -.06f, -.105f, .004f, .147f, -2.18f, packed);
            Ribbon(-.21f, 0, -.105f, -.065f, .147f, .14f, -2.18f, packed);
            Ribbon(-.94f, -.18f, -.09f, -.127f, .006f, .074f, -2.20f, hollow);
            Ribbon(-.18f, 0, -.127f, -.07f, .074f, .058f, -2.20f, hollow);
            Ribbon(-.73f, -.04f, -.038f, .018f, .009f, .035f, -2.22f, snow);
            Ribbon(-.72f, -.055f, -.16f, -.246f, .002f, .034f, -2.24f, snow);
            Ribbon(-.48f, -.085f, -.235f, -.31f, .005f, .019f, -2.26f, shade);
            m.Stone(V(-.07f,.026f,.42f), V(.19f,.32f,.43f), packed, 0, 8, 4);
            m.Stone(V(-.032f,.087f,.39f), V(.13f,.39f,.52f), snow, 0, 8, 5);
            m.Stone(V(-.175f,.036f,.35f), V(.09f,.16f,.33f), snow, 0, 7, 4);
            m.Stone(V(-.31f,.036f,.3f), V(.055f,.102f,.2f), snow, 0, 6, 4);
            // The short notch and snow cap line up with the actual pivot, even under a changing perspective.
            m.Face(V(-.044f,-.02f,-2.29f), V(0,-.38f,-2.29f), V(0,.12f,-2.29f), hollow, front);
            m.Face(V(0,-.38f,-2.29f), V(.025f,.015f,-2.29f), V(0,.12f,-2.29f), snow, front);
        }
    }
}
