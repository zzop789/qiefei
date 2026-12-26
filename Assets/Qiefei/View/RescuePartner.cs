using UnityEngine;
using static Qiefei.ArcticMesh;

namespace Qiefei
{
    // Flow: SnowTrack 给出上局真实落点和一次越线时刻。这个副本只演动作，不进入接力、碰撞或计分。
    internal sealed class RescuePartner
    {
        readonly Transform pit, partner;
        readonly Transform[] flakes = new Transform[9];
        readonly ActorAnimator motion;
        readonly HeroWingPose flippers;

        internal RescuePartner(ArcticStage stage, Transform decor, ActorPrefabCatalog actors)
        {
            pit = stage.Part(decor,"Rescue pit",SnowHollow);
            partner = ArcticStage.Group(decor,"Rescue partner");
            motion = new ActorAnimator("HeroPenguin",partner,actors);
            flippers = motion.Template.GetComponent<HeroWingPose>();
            for (int i = 0; i < flakes.Length; i++)
                flakes[i] = stage.Part(decor,"Rescue powder",m => m.Stone(V(0,0),V(1,.79f,.83f),0xffffff,0,6,4));
            Hide();
        }

        // 只给屏幕速度线一个避让位置，输入和镜头均不读它。
        internal Vector3 Project(Camera film) => partner.gameObject.activeSelf
            ? film.WorldToViewportPoint(partner.position) : Vector3.zero;

        internal void Dispose() => motion.Dispose();

        internal void Hide()
        {
            ArcticStage.Toggle(pit,false);
            ArcticStage.Toggle(partner,false);
            foreach (var flake in flakes) ArcticStage.Toggle(flake,false);
            motion.ResetPose();
        }

        // 镜头与地面齐平。雪坑用前后两道雪唇包住头部，中间保留暗色的凹坑。
        static void SnowHollow(ArcticMesh m)
        {
            // 后沿高、前沿低。斜坡的亮面与内壁冷色分开，低机位也能看见坑底。
            m.Stone(V(.02f,.17f,.41f),V(2.01f,.53f,.44f),0xeafaff,1,15,6);
            m.Stone(V(.02f,.21f,.28f),V(1.82f,.377f,.43f),0x5d92ad,1,16,6);
            m.Stone(V(.04f,.13f,.16f),V(1.47f,.38f,.36f),0x224c6c,-2,13,6);
            m.Stone(V(-.77f,.17f,-.07f),V(.71f,.34f,.87f),0xeefbfc,18,9,5);
            m.Stone(V(.80f,.18f,.01f),V(.68f,.42f,.85f),0xf8feff,-22,9,5);
            m.Stone(V(.05f,.041f,-.64f),V(2.18f,.26f,.44f),0xacd9e6,2,14,5);
            m.Stone(V(.04f,.135f,-.69f),V(1.28f,.225f,.41f),0xedf9fe,-6,14,6);
            m.Stone(V(-.58f,.193f,-.72f),V(.86f,.267f,.30f),0xf8fdff,-15,11,5);
            m.Stone(V(.67f,.19f,-.60f),V(.71f,.29f,.41f),0xffffff,21,10,5);
            m.Stone(V(.94f,.098f,-.53f),V(.62f,.21f,.21f),0xdbf2f7,-12,9,4);
            m.Stone(V(-1.11f,.074f,-.51f),V(.38f,.16f,.28f),0xf3ffff,0,7,4);
            m.Stone(V(1.32f,.058f,-.42f),V(.16f,.13f,.18f),0xf2ffff,0,7,4);
        }

        // 侧视修正仅作用于雪坑与副本，保持斜插角度和遮挡在画面两端一致。
        static void Place(Transform node, Vector3 p, in DollyLens lens)
        {
            node.localPosition = p;
            var normal = V(p.x - lens.FocusX,0,p.z - lens.CameraZ).normalized;
            node.localRotation = Quaternion.LookRotation(normal);
            node.localScale = V(normal.z,1,1);
        }

        // 先从雪中拔出，再短暂跟上尾流。实际落点不动，角色按游戏时钟掠过镜头左边缘。
        internal void Present(RunFrame f, in DollyLens lens, float stop, float age, SnowTuning settings)
        {
            float gap = stop-f.X;
            bool seen = gap >= lens.ShiftX-lens.HalfWidth-1.4f && gap <= lens.ShiftX+lens.HalfWidth+1.4f;
            bool trapped = age < 0;
            bool visible = trapped ? seen : age < settings.PassSeconds;
            ArcticStage.Toggle(pit,seen);
            if (seen) Place(pit,V(stop,0,DollyLens.FlightPlaneZ),lens);
            ArcticStage.Toggle(partner,visible);
            Powder(f,age);
            if (!visible) return;

            float t = f.Time, seconds = Mathf.Max(0,age);
            float u = Mathf.Clamp01(seconds / Mathf.Max(.01f,settings.PassSeconds));
            float pull = Mathf.SmoothStep(0,1,Mathf.Min(1,seconds/.34f));
            float snap = 1-Mathf.Exp(-seconds*10);
            float exit = Mathf.InverseLerp(.55f,1,u);
            float x = trapped ? stop : f.X - settings.TrackLength*(.51f*snap+.49f*u)
                - exit*exit*(lens.HalfWidth+2);
            float y = .065f + .014f*Mathf.Sin(t*9.4f) + 2.64f*snap + pull*(.23f*Mathf.Sin(7*seconds)
                + Mathf.Min(6.35f,Mathf.Max(0,f.Y-3)*.74f)) + exit*.6f;
            float tilt = Mathf.Lerp(-66f+2.9f*Mathf.Sin(t*7.4f),8+13f*Mathf.Sin(5.3f*seconds),pull);
            Place(partner,V(x,y,DollyLens.FlightPlaneZ+.04f),lens);
            var rotation = Quaternion.Euler(0,0,tilt);
            float size = Mathf.Lerp(1.45f,1f,pull);
            motion.Root.localRotation = rotation;
            motion.Root.localScale = Vector3.one * size;
            motion.Root.localPosition = motion.Template.offset - rotation*(motion.BodyOffset * size);
            motion.Sample(pull<.5f ? ActorAction.Drop : ActorAction.Glide,Mathf.Repeat(t*.91f,1));
            float stroke = Mathf.Lerp(-.37f+.22f*Mathf.Sin(8.6f*t),.64f*Mathf.Sin(14*seconds),pull);
            motion.Contact(Vector3.zero,Vector3.zero,0,false,stroke);
            if (flippers && flippers.isActiveAndEnabled) flippers.Struggle(t,1-pull);
        }

        void Powder(RunFrame f, float age)
        {
            for (int i=0;i<flakes.Length;i++)
            {
                float u = age/(.32f+.043f*(i%4));
                var flake = flakes[i];
                bool live = u>=0 && u<1;
                ArcticStage.Toggle(flake, live);
                if (!live) continue;
                float x = f.X + .57f*((i%3)-1) - (1.4f+.36f*i)*u;
                float y = .15f + (.83f+.32f*((i*7)%5))*4*u*(1-u);
                flake.localPosition = V(x,y,-.88f);
                flake.localScale = Vector3.one*(.18f+.05f*(i%3))*(1-u);
            }
        }
    }
}
