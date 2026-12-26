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
        // 每段自由飞行各自留迹，接住时彻底断开，放手后从新的挂点起算。
        float startTime;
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
                return;
            }

            var values = new FlightWakeSettings.Values(settings);
            var current = new Sample {
                Time = frame.Time, Position = new Vector3(start.x, start.y, .02f),
                Speed = Mathf.Sqrt(frame.Vx * frame.Vx + frame.Vy * frame.Vy)
            };
            float dt = current.Time - head.Time;
            // 时间跳跃、重开或新接力不应跨过这些空档连接旧轨迹。
            if (count == 0 || dt < -.05f || dt > FlightWakeSettings.MaxHistorySeconds)
            {
                startTime = current.Time;
                nextTick = 1;
                count = 0;
                Store(current);
                head = current;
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

            // 先取真实尾挂点历史，再在表现层叠加柔和偏移。刚离手时没有的那段历史不能冒出竖线。
            float span = Mathf.Min(values.TrailSeconds, head.Time - startTime);
            for (int i = 0; i < positions.Length; i++)
            {
                float age = span * i / (positions.Length - 1);
                var point = SampleAt(head.Time - age);
                positions[i] = point.Position;
                strengths[i] = Mathf.Clamp01(point.Speed / values.FullSpeed);
            }
            lines.DrawTrail(positions, strengths, head.Time, values);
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

    }
}
