using UnityEngine;
using static Qiefei.ArcticMesh;

namespace Qiefei
{
    // Flow: ArcticStage -> airborne player model, shadow and impact/speed feedback.
    internal sealed class HeroPenguinVisual
    {
        internal void Dispose() => motion.Dispose();
        private readonly FlightSettings settings;
        private readonly Transform hero, coat, shadow, impact;
        private readonly FlightWake wake;
        // Visual accents share the stage lifetime and sample the same immutable clock as the hero.
        private readonly StuntAccents stunts;
        private readonly ActorAnimator motion;
        // 外层模板允许更换模型。冲刺以实时躯干挂点取景，不读取具体骨名。
        internal ChaseTuning Glide { get; set; }
        internal float Silhouette => coat.localScale.x;
        internal Vector3 Body => motion.Template.bodyOrigin ? motion.Template.bodyOrigin.position : coat.position;
        internal Vector3 Tail => motion.Template.trail ? motion.Template.trail.position : Body;
        // Sample after the hero pose. Only the receiving rig consumes this visual contact, never the simulation.
        internal Vector3 ReceiverTarget(RunFrame frame)
        {
            var grip = motion.Template.grip;
            if (grip && frame.Phase == RunPhase.Held)
                return hero.parent.InverseTransformPoint(grip.position);
            return V(frame.X, frame.Y, -.25f);
        }

        internal HeroPenguinVisual(ArcticStage stage, Transform parent, FlightSettings settings, ActorPrefabCatalog catalog)
        {
            this.settings = settings;
            hero = ArcticStage.Group(parent, "Flight pivot");
            motion = new ActorAnimator("HeroPenguin", hero, catalog);
            coat = motion.Root;
            shadow = stage.Part(parent, "Penguin shadow", m => m.Stone(V(0, 0), V(1.02f, .062f, .32f), 0x698d9a, 0, 10, 4));
            wake = new FlightWake(parent);
            stunts = new StuntAccents(parent);
            impact = stage.Part(parent, "Impact sparks", MakeImpact);
        }

        // The model rotates around the rule pivot while the coat absorbs impact independently.
        internal void Present(RunFrame f, Vector2 impactOffset, FlightWakeSettings wakeSettings, Camera film)
        {
            // The dolly holds this real pivot at the same scale for every focal length.
            hero.localPosition=V(f.X,f.Y,DollyLens.FlightPlaneZ);
            hero.localRotation=Quaternion.Euler(0,0,f.Angle*Mathf.Rad2Deg);
            // 在模板自身躯干中心摆动。旋转中心、受击偏移和接力挂点各自独立。
            var sway = new GlideSway(f, Glide);
            coat.localRotation = sway.Rotation;
            coat.localScale = Vector3.one * sway.AirSize;
            coat.localPosition=motion.Template.offset - sway.Rotation * (motion.BodyOffset * sway.AirSize) + sway.Offset +
                V(-settings.PivotForward,-settings.PivotUp)
                + Quaternion.Inverse(hero.localRotation) * (Vector3)impactOffset;
            // Reuse the six template actions. A hop extends out of compression, a flap sweeps the
            // optional wing rig over the glide clip while the physical pivot keeps rotating.
            float stroke = 0;
            float age = f.Time - f.Stunts.UsedAt;
            bool playing = f.Stunts.SpentThisFlight && f.Phase == RunPhase.Flight && age >= 0;
            if (playing && f.Stunts.LastUse == StuntAction.WingFlap && age < .32f)
            {
                float t = age / .32f;
                motion.Sample(ActorAction.Glide, t);
                stroke = Mathf.Sin(2 * Mathf.PI * t) * Mathf.Sin(Mathf.PI * t);
            }
            else if (playing && f.Stunts.LastUse == StuntAction.BellyHop && age < .20f)
                motion.Sample(ActorAction.Impact, Mathf.Lerp(.18f, 1, age / .20f));
            else if (f.Phase == RunPhase.Drop || f.Phase == RunPhase.Ready || f.Phase == RunPhase.Charging)
                motion.Sample(ActorAction.Drop, Mathf.Repeat(f.Time, 1));
            else if (f.Impact > .05f && f.Phase == RunPhase.Flight)
                motion.Sample(ActorAction.Impact, 1f - Mathf.Clamp01(f.Impact));
            else if (f.Phase == RunPhase.Stacked || f.Phase == RunPhase.Held)
                motion.Sample(ActorAction.Caught, Mathf.Clamp01(f.PhaseTime * 5f));
            else if (f.Phase == RunPhase.Flight)
                motion.Sample(f.LockRemaining > 0 || Mathf.Abs(f.Omega) > 2.5f ? ActorAction.Tumble : ActorAction.Glide, Mathf.Repeat(f.Time * 1.4f, 1));
            else
                motion.Sample(ActorAction.Slide, Mathf.Repeat(f.Time, 1));
            motion.Contact(Vector3.zero, Vector3.zero, Mathf.Clamp01(f.PhaseTime * 5f),
                f.Phase == RunPhase.Held || f.Phase == RunPhase.Stacked, stroke);
            AlignGlide(film, f.Angle, sway.Alignment);
            stunts.Present(f);
            shadow.localPosition=V(f.X,0,-.83f);
            shadow.localScale=Vector3.one*Mathf.Lerp(.43f,1.03f,1f-Mathf.Clamp01(f.Y/6f));
            wake.Settings = wakeSettings;
            var trail = motion.Template.trail;
            Vector3 start = trail ? hero.parent.InverseTransformPoint(trail.position) :
                V(f.X, f.Y) + hero.localRotation * sway.Offset;
            wake.Present(f, start);
            ArcticStage.Toggle(impact,f.Impact>.35f);
            impact.localPosition=V(f.X,f.Y,-.6f);
            impact.localScale=Vector3.one*Mathf.Lerp(.86f,1.22f,1f-f.Impact);
        }

        // 模板和偏航都会让头尾在高空投影成斜线。只消除额外倾角，保留规则角和左右轻摆。
        // 以当前躯干为轴校正后再采样尾迹，规则旋转中心与动物接触位置始终由外层控制。
        void AlignGlide(Camera film, float radians, float weight)
        {
            var art = motion.Template;
            if (weight <= 0f || !art.beak || !art.trail) return;
            float target = radians * Mathf.Rad2Deg;
            // 偏航时喙尖和尾部深度不同，绕躯干转动后再消除一次剩余透视误差。
            for (int pass = 0; pass < 2; pass++)
            {
                var head = film.WorldToViewportPoint(art.beak.position);
                var tail = film.WorldToViewportPoint(art.trail.position);
                var axis = new Vector2((head.x - tail.x) * film.aspect, head.y - tail.y);
                if (head.z <= 0f || tail.z <= 0f || axis.sqrMagnitude < 1e-8f) return;
                float measured = Mathf.Atan2(axis.y, axis.x) * Mathf.Rad2Deg;
                if (pass == 0) target = Mathf.LerpAngle(measured, target, weight);
                float correction = Mathf.DeltaAngle(measured, target);
                // 可选挂点若装反，不让异常模板带着整个角色翻面。
                if (Mathf.Abs(correction) >= 45f || Mathf.Abs(correction) < .001f) return;
                coat.RotateAround(Body, film.transform.forward, correction);
            }
        }

        static void MakeImpact(ArcticMesh m)
        {
            for(int k=0;k<7;k++)
            {
                float a=k*2*Mathf.PI/7+.16f;
                Vector3 d=V(Mathf.Cos(a),Mathf.Sin(a)),n=V(-d.y,d.x);
                m.Face(d*.69f+n*.038f,d*(.88f+.11f*(k%2)),d*.66f-n*.04f,ArcticCast.Gold,Vector3.back);
            }
        }
    }
}
