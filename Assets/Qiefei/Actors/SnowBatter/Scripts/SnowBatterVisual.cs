using UnityEngine;
using static Qiefei.ArcticCast;
using static Qiefei.ArcticMesh;

namespace Qiefei
{
    // Flow: ArcticStage -> opening batter and club. This actor owns the two meshes and their visual pose.
    internal sealed class SnowBatterVisual
    {
        internal const string AssetKey = "actor.snow-batter";
        private readonly Transform batter;
        private readonly ActorAnimator motion;
        private readonly Transform bat;

        internal SnowBatterVisual(ArcticStage stage, Transform parent)
        {
            motion = new ActorAnimator("SnowBatter", parent);
            batter = motion.Root;
            bat = batter.Find("Bat");
        }

        // The club shows the same fixed pivot and bat-tip arc used by the launch hit test.
        internal void Present(RunFrame frame)
        {
            bool strike = frame.Phase == RunPhase.Drop || frame.Phase == RunPhase.Ready;
            Vector3 pivot = V(PenguinRun.BatPivotX, PenguinRun.BatPivotY, -.53f);
            batter.localPosition = V(pivot.x - .49f, 0, .01f);
            if (frame.Phase == RunPhase.Ready) motion.Sample("Idle", 0);
            else if (strike && frame.Swing == 0) motion.Sample("Charge", frame.Charge);
            else if (frame.Swing < 1) motion.Sample("Swing", frame.Swing);
            else motion.Sample(frame.Phase == RunPhase.Miss ? "Miss" : "Recover", Mathf.Clamp01(frame.PhaseTime * 2));
            PenguinRun.BatTip(frame.Swing, out float tipX, out float tipY);
            bat.localPosition = pivot - batter.localPosition;
            bat.localRotation = Quaternion.Euler(0, 0, Mathf.Atan2(tipY - pivot.y, tipX - pivot.x) * Mathf.Rad2Deg);
        }

        internal static void Body(ArcticMesh m)
        {
            m.Stone(V(0,.55f),V(1.18f,1.10f,1.04f),0xdbe9eb);
            m.Stone(V(.035f,1.17f),V(1.02f,.92f,.92f),Snow);
            m.Stone(V(.10f,1.80f),V(.82f,.79f,.78f),Snow);
            m.Rod(V(.08f,1.44f),V(.10f,1.54f),.456f,.45f,Red,12);
            m.Box(V(-.12f,1.26f,-.40f),V(.16f,.45f,.09f),DarkRed);
            m.Box(V(-.12f,1.12f,-.455f),V(.16f,.055f,.025f),Gold);
            m.Stone(V(.05f,2.065f),V(.84f,.38f,.79f),Aqua,-8);
            m.Rod(V(.07f,1.995f),V(.08f,2.065f),.431f,.425f,Ink,12);
            m.Stone(V(-.10f,2.29f),V(.20f,.20f,.20f),Gold);
            m.Rod(V(.34f,1.79f,-.20f),V(.79f,1.77f,-.20f),.119f,.011f,Orange);
            Eye(m,V(.23f,1.88f,-.353f),.096f);
            for (int k=0;k<3;k++)
                m.Stone(V(.10f+.045f*k,1.29f-.24f*k,-.43f),V(.11f,.12f,.075f),Deep);
            m.Rod(V(-.33f,1.38f,.02f),V(-.77f,1.52f,.04f),.059f,.041f,Fur);
            m.Rod(V(-.77f,1.52f,.04f),V(-.89f,1.69f,.04f),.041f,.019f,Fur);
            m.Rod(V(.07f,1.36f,-.32f),V(.47f,1.23f,-.43f),.086f,.058f,Fur);
            m.Stone(V(.49f,1.23f,-.43f),V(.22f,.17f,.22f),Red);
        }

        internal static void Bat(ArcticMesh m)
        {
            m.Rod(V(-.12f,0),V(.48f,0),.073f,.08f,Ink);
            m.Rod(V(-.12f,0),V(-.075f,0),.11f,.11f,Red);
            for(int i=0;i<4;i++) m.Rod(V(.03f+i*.089f,0),V(.055f+i*.089f,0),.082f,.082f,Shell);
            m.Rod(V(.43f,0),V(.84f,0),.076f,.142f,0xc78552);
            m.Rod(V(.84f,0),V(1.40f,0),.142f,.158f,0xf0bc78);
            m.Rod(V(1.39f,0),V(1.47f,0),.158f,.098f,0x985734);
            m.Rod(V(1.23f,0),V(1.27f,0),.164f,.164f,Red);
        }
    }
}
