using UnityEngine;

namespace Qiefei
{
    // Samples only the displayed flight. Neither render cadence nor the trail feeds back into Rules.
    internal sealed class FlightWake
    {
        const int SamplesPerSecond = 60;
        static readonly FlightWakeSettings Defaults = new FlightWakeSettings();

        struct Sample
        {
            internal float Time, Speed;
            internal Vector3 Position;

            internal static Sample Between(Sample a, Sample b, float t)
            {
                return new Sample {
                    Time = Mathf.Lerp(a.Time, b.Time, t),
                    Speed = Mathf.Lerp(a.Speed, b.Speed, t),
                    Position = Vector3.Lerp(a.Position, b.Position, t)
                };
            }
        }

        readonly FlightWakeLines lines;
        // One extra interval on either side allows interpolation at the oldest requested time.
        readonly Sample[] history = new Sample[Mathf.CeilToInt(FlightWakeSettings.MaxHistorySeconds * SamplesPerSecond) + 2];
        readonly Vector3[] positions = new Vector3[FlightWakeLines.TrailPoints];
        readonly float[] strengths = new float[FlightWakeLines.TrailPoints];
        int nextSlot, count, nextTick;
        float startTime, ringLength;
        bool released;
        RunPhase lastPhase;
        Sample head;
        FlightWakeSettings settings;

        internal FlightWakeSettings Settings { set => settings = value ?? Defaults; }

        internal FlightWake(Transform parent) : this(parent, null) { }

        internal FlightWake(Transform parent, FlightWakeSettings settings)
        {
            Settings = settings;
            lines = new FlightWakeLines(parent, GameAssets.WakeMaterial);
            lines.Hide();
        }

        internal void Present(RunFrame frame, Vector3 start)
        {
            if (frame.Phase != RunPhase.Flight)
            {
                if (count > 0) lines.Hide();
                count = 0;
                lastPhase = frame.Phase;
                return;
            }

            var values = new FlightWakeSettings.Values(settings);
            var current = new Sample {
                Time = frame.Time, Position = new Vector3(start.x, start.y, .02f),
                Speed = Mathf.Sqrt(frame.Vx * frame.Vx + frame.Vy * frame.Vy)
            };
            float dt = current.Time - head.Time;
            if (count == 0 || dt < -.05f || dt > Mathf.Max(1.4f, values.RingHistorySeconds))
            {
                released = lastPhase == RunPhase.Held || lastPhase == RunPhase.Stacked;
                startTime = current.Time;
                nextTick = 1;
                ringLength = 0;
                count = 0;
                Store(current);
                head = current;
                lastPhase = RunPhase.Flight;
                lines.Hide();
                return;
            }
            if (dt < 0) return; // A small interpolation rewind on resume.
            if (dt == 0 && current.Time == startTime) return; // No segment to draw yet.

            if (dt > 0)
            {
                float tickTime = startTime + nextTick / (float)SamplesPerSecond;
                while (tickTime <= current.Time)
                {
                    Store(Sample.Between(head, current, (tickTime - head.Time) / dt));
                    nextTick++;
                    tickTime = startTime + nextTick / (float)SamplesPerSecond;
                }
                head = current;
            }

            // Pausing freezes the clock and history but keeps Inspector edits visible.
            for (int i = 0; i < positions.Length; i++)
            {
                float age = values.TrailSeconds * i / (positions.Length - 1);
                var point = SampleAt(head.Time - age);
                positions[i] = point.Position;
                strengths[i] = Mathf.Clamp01(point.Speed / values.FullSpeed);
            }
            lines.DrawTrail(positions, strengths, values);

            float targetLength = released || frame.PhaseTime >= values.RingDelay ? Mathf.Clamp(head.Speed * .16f, .6f, 4.2f) : 0;
            bool hadRings = ringLength > 0;
            ringLength = Mathf.MoveTowards(ringLength, targetLength, dt * (targetLength > ringLength ? 5f : 3.5f));
            if (ringLength > 0) DrawRings(strengths[0], values);
            else if (hadRings) lines.HideRings();
        }

        void Store(Sample sample)
        {
            history[nextSlot] = sample;
            nextSlot = (nextSlot + 1) % history.Length;
            count = Mathf.Min(count + 1, history.Length);
        }

        Sample SampleAt(float time)
        {
            var newer = head;
            for (int i = 0; i < count; i++)
            {
                var older = history[(nextSlot + history.Length - 1 - i) % history.Length];
                if (older.Time <= time)
                {
                    return Sample.Between(older, newer, Mathf.InverseLerp(older.Time, newer.Time, time));
                }
                newer = older;
            }
            return newer;
        }

        void DrawRings(float strength, in FlightWakeSettings.Values values)
        {
            for (int i = 0; i < FlightWakeLines.RingCount; i++)
            {
                float phase = Mathf.Repeat((head.Time - startTime) / values.RingPeriod + i / (float)FlightWakeLines.RingCount, 1f);
                float distance = (.15f + .85f * phase) * ringLength;
                // Retain the long climb/dive silhouette inside the short, metre-scaled wake.
                var past = SampleAt(head.Time - phase * values.RingHistorySeconds);
                var center = head.Position;
                center.x = Mathf.MoveTowards(center.x, past.Position.x, distance);
                center.y = Mathf.Lerp(center.y, past.Position.y, values.RingHeightRatio * strength);
                float opacity = strength * Mathf.Clamp01(ringLength) * Mathf.Sin(Mathf.PI * phase);
                float radius = (.16f + .4f * phase) * strength;
                lines.DrawRing(i, center, radius, opacity);
            }
        }
    }
}
