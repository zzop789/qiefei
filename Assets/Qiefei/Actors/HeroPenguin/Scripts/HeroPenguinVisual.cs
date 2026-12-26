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
        internal void Present(RunFrame f, Vector2 impactOffset, FlightWakeSettings wakeSettings)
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
