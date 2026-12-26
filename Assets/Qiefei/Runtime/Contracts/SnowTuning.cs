using System;

namespace Qiefei
{
    // Flow: TuningSheet -> RoundTuning snapshot -> SnowTrack and WindSound, never PenguinRun.
    [Serializable]
    public sealed class SnowTuning
    {
        // The two binary fields stay numeric so the shared five-column table can round-trip them.
        public float TrackEnabled = 1f, ApproachMetres = 240f, TrackLength = 4.8f, PassSeconds = 1.6f;
        // TrackLength 与 PassSeconds 沿用旧表键，现控制伙伴飞出距离和时间。MarkerOpacity 只影响求救气泡。
        public float MarkerOpacity = .95f;
        public float SkimEnabled = 1f, SkimStartHeight = 8f, SkimFullHeight = 1.2f;
        public float SkimGain = .30f, SkimResponseSeconds = .065f;

        // Calls: the workbench preview and runtime share a smooth fade between two pivot heights.
        public float Proximity(float height)
        {
            if (SkimEnabled <= 0f || height >= SkimStartHeight) return 0f;
            if (height <= SkimFullHeight) return 1f;
            float t = (SkimStartHeight - height) / (SkimStartHeight - SkimFullHeight);
            return t * t * (3f - 2f * t);
        }
    }
}
