using UnityEngine;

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

    // Flow: 只读最远进度与真实落点。保留旧表的 Snow 分组名，存档无需迁移。
    internal sealed class SnowTrack
    {
        readonly ArcticStage stage;
        readonly Transform decor;
        readonly ActorPrefabCatalog catalog;
        RescuePartner partner;
        SnowTuning settings;
        float target, origin, crossedAt;
        internal SnowReading Reading { get; private set; }

        internal SnowTrack(ArcticStage stage, Transform decor, ActorPrefabCatalog catalog)
        {
            this.stage=stage;
            this.decor=decor;
            this.catalog=catalog;
        }

        // 首局和未启用救援显示时不额外创建角色。后续重开复用同一副本。
        internal void Begin(SnowTuning tuning, float priorMetres, float launchX)
        {
            settings = tuning;
            target = priorMetres;
            origin = launchX;
            crossedAt = -1f;
            Reading = default;
            if (target>0 && settings.TrackEnabled>0 && partner==null)
                partner = new RescuePartner(stage,decor,catalog);
            partner?.Hide();
        }

        internal Vector3 Project(Camera film) => partner?.Project(film) ?? Vector3.zero;
        internal void Dispose() => partner?.Dispose();

        internal void Present(RunFrame f, DollyLens lens)
        {
            if (settings == null || settings.TrackEnabled <= 0 || f.LaunchSpeed <= 0 || target<=0)
            {
                if (Reading.Target>0) partner?.Hide();
                Reading = default;
                return;
            }
            float gap = origin + target - f.X;
            if (f.Chase.Crossed) crossedAt = Mathf.Min(f.Time,f.Chase.CrossedAt);
            else if (crossedAt < 0 && f.Distance > target) crossedAt = f.Time;
            float age = crossedAt<0 ? -1 : f.Time-crossedAt;
            Reading = new SnowReading(target,gap,age,settings,lens,f);
            partner?.Present(f,lens,origin+target,age,settings);
        }
    }
}
