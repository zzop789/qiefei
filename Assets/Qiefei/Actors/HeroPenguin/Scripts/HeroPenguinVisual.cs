using UnityEngine;
using static Qiefei.ArcticCast;
using static Qiefei.ArcticMesh;

namespace Qiefei
{
    // Flow: ArcticStage -> airborne player model, shadow and impact/speed feedback.
    internal sealed class HeroPenguinVisual
    {
        internal const string AssetKey = "actor.hero-penguin";
        private readonly FlightSettings settings;
        private readonly Transform hero, coat, shadow, impact;
        private readonly FlightWake wake;
        private readonly ActorAnimator motion;

        internal HeroPenguinVisual(ArcticStage stage, Transform parent, FlightSettings settings)
        {
            this.settings = settings;
            hero = ArcticStage.Group(parent, "Flight pivot");
            motion = new ActorAnimator("HeroPenguin", hero);
            coat = motion.Root;
            shadow = stage.Part(parent, "Penguin shadow", m => m.Stone(V(0, 0), V(1.02f, .062f, .32f), 0x698d9a, 0, 10, 4));
            wake = new FlightWake(parent);
            impact = stage.Part(parent, "Impact sparks", MakeImpact);
        }

        internal static void Body(ArcticMesh m)
        {
            PenguinBody(m, Ink);
            m.Rod(V(.13f,-.035f,0),V(.10f,.09f,0),.296f,.295f,Red,12);
            m.Face(V(.10f,.16f,-.28f),V(-.33f,.36f,-.24f),V(-.19f,.17f,-.33f),Red,Vector3.back);
            m.Face(V(-.18f,.24f,-.31f),V(-.48f,.22f,-.27f),V(-.32f,.14f,-.32f),DarkRed,Vector3.back);
        }

        // The model rotates around the rule pivot while the coat absorbs impact independently.
        internal void Present(RunFrame f, Vector2 impactOffset, FlightWakeSettings wakeSettings)
        {
            hero.localPosition=V(f.X,f.Y,-.38f);
            hero.localRotation=Quaternion.Euler(0,0,f.Angle*Mathf.Rad2Deg);
            // Keep the simulated pivot and its trail in place. Only the rendered model recoils.
            coat.localPosition=V(-settings.PivotForward,-settings.PivotUp)
                + Quaternion.Inverse(hero.localRotation) * (Vector3)impactOffset;
            if (f.Phase == RunPhase.Drop || f.Phase == RunPhase.Ready)
                motion.Sample("Drop", Mathf.Repeat(f.Time, 1));
            else if (f.Impact > .05f && f.Phase == RunPhase.Flight)
                motion.Sample("Impact", 1f - Mathf.Clamp01(f.Impact));
            else if (f.Phase == RunPhase.Stacked || f.Phase == RunPhase.Held)
                motion.Sample("Caught", Mathf.Clamp01(f.PhaseTime * 5f));
            else if (f.Phase == RunPhase.Flight)
                motion.Sample(f.LockRemaining > 0 || Mathf.Abs(f.Omega) > 2.5f ? "Tumble" : "Glide", Mathf.Repeat(f.Time * 1.4f, 1));
            else
                motion.Sample("Slide", Mathf.Repeat(f.Time, 1));
            shadow.localPosition=V(f.X,0,-.83f);
            shadow.localScale=Vector3.one*Mathf.Lerp(.43f,1.03f,1f-Mathf.Clamp01(f.Y/6f));
            wake.Settings = wakeSettings;
            wake.Present(f);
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
