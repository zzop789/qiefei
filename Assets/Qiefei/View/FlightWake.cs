using UnityEngine;

namespace Qiefei
{
    // Samples only the displayed flight. Neither render cadence nor the trail feeds back into Rules.
    internal sealed class FlightWake
    {
        const float TrailSeconds = .13f, HistorySeconds = 1.4f, RingPeriod = 1.1f;
        const int SamplesPerSecond = 60;
        const float TopSpeed = 24.44f; // Peak flight speed in both published seed-13 replays, in m/s.

        struct Sample
        {
            internal float Time, Strength;
            internal Vector3 Position;

            internal static Sample Between(Sample a, Sample b, float t)
            {
                return new Sample {
                    Time = Mathf.Lerp(a.Time, b.Time, t),
                    Strength = Mathf.Lerp(a.Strength, b.Strength, t),
                    Position = Vector3.Lerp(a.Position, b.Position, t)
                };
            }
        }

        readonly FlightWakeLines lines;
        // One extra interval on either side allows interpolation at the oldest requested time.
        readonly Sample[] history = new Sample[Mathf.CeilToInt(HistorySeconds * SamplesPerSecond) + 2];
        readonly Vector3[] positions = new Vector3[FlightWakeLines.TrailPoints];
        readonly float[] strengths = new float[FlightWakeLines.TrailPoints];
        int nextSlot, count, nextTick;
        float startTime, ringLength;
        bool released;
        RunPhase lastPhase;
        Sample head;

        internal FlightWake(Transform parent)
        {
            lines = new FlightWakeLines(parent, GameAssets.WakeMaterial);
            lines.Hide();
        }

        internal void Present(RunFrame frame)
        {
            if (frame.Phase != RunPhase.Flight)
            {
                if (count > 0) lines.Hide();
                count = 0;
                lastPhase = frame.Phase;
                return;
            }

            float speed = Mathf.Sqrt(frame.Vx * frame.Vx + frame.Vy * frame.Vy);
            var current = new Sample {
                Time = frame.Time, Position = new Vector3(frame.X, frame.Y, .02f),
                Strength = Mathf.Clamp01(speed / TopSpeed)
            };
            float dt = current.Time - head.Time;
            if (count == 0 || dt < -.05f || dt > HistorySeconds)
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
            if (dt <= 0) return; // Paused, duplicate, or a small interpolation rewind on resume.

            float tickTime = startTime + nextTick / (float)SamplesPerSecond;
            while (tickTime <= current.Time)
            {
                Store(Sample.Between(head, current, (tickTime - head.Time) / dt));
                nextTick++;
                tickTime = startTime + nextTick / (float)SamplesPerSecond;
            }
            head = current;
            for (int i = 0; i < positions.Length; i++)
            {
                float age = TrailSeconds * i / (positions.Length - 1);
                var point = SampleAt(head.Time - age);
                positions[i] = point.Position;
                strengths[i] = point.Strength;
            }
            lines.DrawTrail(positions, strengths);

            float targetLength = released || frame.PhaseTime >= .6f ? Mathf.Clamp(speed * .16f, .6f, 4.2f) : 0;
            ringLength = Mathf.MoveTowards(ringLength, targetLength, dt * (targetLength > ringLength ? 5f : 3.5f));
            if (ringLength > 0) DrawRings();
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

        void DrawRings()
        {
            for (int i = 0; i < FlightWakeLines.RingCount; i++)
            {
                float phase = Mathf.Repeat((head.Time - startTime) / RingPeriod + i / (float)FlightWakeLines.RingCount, 1f);
                float distance = (.15f + .85f * phase) * ringLength;
                // Retain the long climb/dive silhouette inside the short, metre-scaled wake.
                var past = SampleAt(head.Time - phase * HistorySeconds);
                var center = head.Position;
                center.x = Mathf.MoveTowards(center.x, past.Position.x, distance);
                center.y = Mathf.Lerp(center.y, past.Position.y, .5f * head.Strength);
                float opacity = head.Strength * Mathf.Clamp01(ringLength) * Mathf.Sin(Mathf.PI * phase);
                float radius = (.16f + .4f * phase) * head.Strength;
                lines.DrawRing(i, center, radius, opacity);
            }
        }
    }
}
