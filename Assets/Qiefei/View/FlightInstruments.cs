using UnityEngine;

namespace Qiefei
{
    // 绘制飞行仪表与音量入口。宽度和位置由 FlightHud 的同一套屏幕换算决定。
    public sealed partial class FlightHud
    {
        float restoreVolume = .8f;
        int sliderControl;

        // 松手可能发生在重开、切窗或按钮换位之后，不能把热控件留给下一次点击。
        void CancelSlider()
        {
            if (sliderControl == 0) return;
            cancelledControl = sliderControl;
            sliderControl = 0;
        }
        static readonly Color Glass = new Color32(16,48,69,240);
        static readonly Color BoostBar = new Color32(0,124,227,255);

        // 速度和最远值读取显示帧。脚下掠过雪痕时，左侧仪表和右侧小地图在同一帧响应。
        void DrawSpeed()
        {
            if (Event.current.type != EventType.Repaint) return;
            float speed = Mathf.Sqrt(display.Vx*display.Vx + display.Vy*display.Vy);
            bool burst = Chase.Boosting;
            if (burst) Panel(Box(24,22,206,137), Cyan, 15);
            Panel(Box(26,24,202,133), Glass, 13);
            Label(Box(42,33,106,26),"本次最远   米",14,Quiet,true);
            Label(Box(147,33,67,26),Duration(frame.Time),14,Quiet,true,true);
            int tenths = Mathf.FloorToInt(display.Distance*10f);
            string whole = (tenths/10).ToString("N0",Numbers);
            float n = Mathf.Min(40,142f / (whole.Length * .57f - (tenths >= 10000 ? .3f : 0)));
            float end = 43 + n * (whole.Length*.57f - (tenths >= 10000 ? .3f : 0));
            Digits(whole,end,82,n,Cloud,maxWidth:142);
            Digits("."+(tenths%10).ToString(Numbers),end+24,87,27,Quiet);
            Color panel = burst ? BoostBar : Ink;
            Panel(Box(26,111,202,46),panel,13);
            Fill(Box(26,111,202,13),panel);
            painter.Icon(Box(42,123,22,22),900,360,100,100,burst ? Cloud : Aqua);
            Digits(Mathf.RoundToInt(speed).ToString(Numbers),105,134,19,burst ? Cloud : Aqua);
            Label(Box(110,120,41,26),"m/s",13,burst ? Cloud : Aqua,true);
            int bars = Mathf.RoundToInt(Mathf.Clamp01(speed / Mathf.Max(1,tuning.BoostSpeed))*8);
            for (int i=0;i<8;i++)
                painter.Icon(Box(146+8*i,128,9,13),400,700,52,86,
                    i<bars ? burst ? Cloud : Aqua : new Color32(70,102,122,255));
            // 保留交接与锁控反馈，避免重复显示第二个雪痕百分比。
            Panel(Box(26,161,202,31),Ink,8);
            Label(Box(29,163,196,25),PhaseLabel(),15,Mint,false,true);
        }

        // 从右往左依次是地图、齿轮、暂停。首棒蓄力与结算没有地图也能调音量。
        void DrawTools(bool end)
        {
            bool canPause = !end && frame.Phase != RunPhase.Ready;
            float x = HasMap ? MapLeft-62 : width-74;
            var gear = Box(x,24,48,48);
            if (GUI.Button(gear, GUIContent.none, GUIStyle.none)) soundOpen = !soundOpen;
            Panel(gear, soundOpen ? Line : Ink, 12);
            painter.Icon(Box(x+9,33,30,30),576,360,124,124,Cloud);
            if (Volume <= 0) Panel(Box(x+36,29,7,7), Orange, 4);
            if (canPause)
            {
                var pause = Box(x-58,24,48,48);
                if (GUI.Button(pause,GUIContent.none,GUIStyle.none)) PauseRequested?.Invoke();
                Panel(pause,Ink,12);
                painter.Icon(Box(x-47,35,26,26),paused ? 800 : 700,360,100,100,Cloud);
            }
            if (!soundOpen) return;

            // 弹层在地图左下方，不挡剩余米数。极窄窗口优先避开左侧距离读数。
            float left = x-190;
            float top = 82;
            if (HasMap && left < 233) { left = width-264; top = 38 + 177*MapScale; }
            var popup = Box(left,top,238,96);
            var e = Event.current;
            if (e.type == EventType.MouseDown && !gear.Contains(e.mousePosition) && !popup.Contains(e.mousePosition))
            {
                soundOpen = false;
                return;
            }
            Panel(popup,Ink,13);
            Label(Box(left+16,top+9,134,29),"音量设置",16,Paper,true);
            Label(Box(left+154,top+9,74,28), Volume > 0 ? Mathf.RoundToInt(Volume*100)+"%" : "已静音",15,Mint,true,true);
            if (GUI.Button(Box(left+6,top+40,44,44),GUIContent.none,GUIStyle.none))
            {
                if (Volume>0) { restoreVolume=Volume; SetVolume(0); }
                else SetVolume(restoreVolume);
            }
            painter.Icon(Box(left+15,top+48,26,26), Volume>0 ? 0 : 100,700,100,100,Cloud);
            VolumeSlider(left+61, top+62, 151);
        }

        // 只捕获音量滑条上的按下，从浮层外松开也必须释放，不会把这次操作送给调姿。
        void VolumeSlider(float x, float y, float w)
        {
            var hit = Box(x-10, y-18, w+20, 36);
            int id = GUIUtility.GetControlID(104763,FocusType.Passive,hit);
            var e = Event.current;
            if (e.type==EventType.MouseDown && e.button==0 && hit.Contains(e.mousePosition))
                GUIUtility.hotControl = sliderControl = id;
            if (sliderControl != 0 && GUIUtility.hotControl==sliderControl)
            {
                if (e.type==EventType.MouseDown || e.type==EventType.MouseDrag)
                {
                    SetVolume(Mathf.Clamp01((e.mousePosition.x/scale-x)/w));
                    if (Volume>0) restoreVolume=Volume;
                    e.Use();
                }
                else if (e.rawType==EventType.MouseUp) { GUIUtility.hotControl=sliderControl=0; e.Use(); }
            }
            Panel(Box(x,y-3,w,6),Line,3);
            if (Volume>0) Panel(Box(x,y-3,w*Volume,6),Aqua,3);
            Panel(Box(x+w*Volume-8,y-8,16,16),Aqua,8);
        }

        // Jump: DemoGame 只订阅一次，WindSound 保留各独立风层的混音比例。
        void SetVolume(float value)
        {
            Volume = Mathf.Round(value*100)/100;
            VolumeChanged?.Invoke(Volume);
        }
    }
}
