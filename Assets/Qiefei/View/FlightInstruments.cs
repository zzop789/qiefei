using UnityEngine;

namespace Qiefei
{
    // 绘制飞行仪表与音量入口。宽度和位置由 FlightHud 的同一套屏幕换算决定。
    public sealed partial class FlightHud
    {
        float restoreVolume = DefaultVolume, restoreMusic = DefaultMusicVolume;
        int sliderControl;
        // 地图在鼠标按下到抬起期间可能变宽。只固定本次交互的命中位置，读数和地图继续走。
        bool pinTools;
        float pinnedToolX, pinnedWidth, pinnedHeight;

        // 松手可能发生在重开、切窗或按钮换位之后，不能把热控件留给下一次点击。
        void CancelSlider()
        {
            pinTools = false;
            if (sliderControl == 0) return;
            cancelledControl = sliderControl;
            sliderControl = 0;
        }
        static readonly Color Glass = new Color32(16,48,69,240);
        static readonly Color BoostBar = new Color32(0,124,227,255);

        // 只读本帧速度和已通过节点。最远实距仍在结算页保留。
        void DrawSpeed()
        {
            if (Event.current.type != EventType.Repaint) return;
            float speed = Mathf.Sqrt(display.Vx*display.Vx + display.Vy*display.Vy);
            bool burst = Chase.Boosting;
            if (burst) Panel(Box(24,22,206,137), Cyan, 15);
            Panel(Box(26,24,202,133), Glass, 13);
            painter.Icon(Box(41,38,18,18),900,360,100,100,burst ? Cyan : Aqua);
            Label(Box(65,33,87,26),burst ? "救援加速" : "速度",14,burst ? Cyan : Quiet,true);
            Label(Box(147,33,67,26),Duration(display.Time),14,Quiet,true,true);
            int tenths = Mathf.RoundToInt(speed*10f);
            string whole = (tenths/10).ToString(Numbers);
            float n = Mathf.Min(42,104f / (whole.Length * .57f));
            float end = 42 + n * whole.Length*.57f;
            Digits(whole,end,82,n,Cloud);
            Digits("."+(tenths%10).ToString(Numbers),end+24,87,27,Quiet);
            Label(Box(end+30,72,47,30),"m/s",16,burst ? Cyan : Aqua,true);
            Color panel = burst ? BoostBar : Ink;
            Panel(Box(26,111,202,46),panel,13);
            Fill(Box(26,111,202,13),panel);
            DrawNodePanel();
            Panel(Box(26,161,202,31),Ink,8);
            Label(Box(29,163,196,25),PhaseLabel(),15,Mint,false,true);
        }

        // 从右往左依次是地图、齿轮、暂停。首棒蓄力与结算没有地图也能调音量。
        void DrawTools(bool end)
        {
            bool canPause = !end && frame.Phase != RunPhase.Ready;
            float x = HasMap ? MapLeft-62 : width-74;
            var e = Event.current;
            // 从按下到松开使用同一个热区，避免 80% 到越线的过程中错点暂停或拖动失效。
            if (pinTools && (pinnedWidth != width || pinnedHeight != height || e.rawType == EventType.MouseLeaveWindow))
                pinTools = false;
            if (e.type == EventType.MouseDown && e.button == 0)
            {
                pinTools = soundOpen || Box(x-58,24,106,48).Contains(e.mousePosition);
                pinnedToolX = x;
                pinnedWidth = width;
                pinnedHeight = height;
            }
            if (pinTools) x = pinnedToolX;
            if (e.rawType == EventType.MouseUp && e.button == 0) pinTools = false;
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

            // 弹层在地图左下方，不挡剩余米数。极窄窗口优先避开左侧速度读数。
            float left = x-190;
            float top = 82;
            // 窄屏固定在完整地图下方，收回不会带着正在拖动的滑杆上下移动。
            if (HasMap && left < 233) { left = width-264; top = 38 + 177*MapLimit/420f; }
            var popup = Box(left,top,238,96);
            if (e.type == EventType.MouseDown && !gear.Contains(e.mousePosition) && !popup.Contains(e.mousePosition))
            {
                soundOpen = false;
                return;
            }
            Panel(popup,Ink,13);
            VolumeRow(left, top, false);
            VolumeRow(left, top+48, true);
        }

        // 沿用弹层尺寸，滑杆与喇叭各自控制一行。关闭全部声音时保留 BGM 的相对音量。
        void VolumeRow(float left, float top, bool music)
        {
            float level = music ? MusicVolume : Volume;
            if (GUI.Button(Box(left+6,top+2,44,44),GUIContent.none,GUIStyle.none))
            {
                if (music) SetMusicVolume(level > 0 ? 0 : restoreMusic);
                else SetVolume(level > 0 ? 0 : restoreVolume);
            }

            // 两条滑杆必须按自身 ID 处理拖动。越过另一行或拖到面板外也只改变最初按下的那一行。
            float x=left+61, y=top+33;
            const float w=151;
            var hit = Box(x-10, top+20, w+20, 27);
            int id = GUIUtility.GetControlID(music ? 104764 : 104763,FocusType.Passive,hit);
            var e = Event.current;
            if (e.type==EventType.MouseDown && e.button==0 && hit.Contains(e.mousePosition))
                GUIUtility.hotControl = sliderControl = id;
            if (sliderControl == id && GUIUtility.hotControl == id)
            {
                if (e.type==EventType.MouseDown || e.type==EventType.MouseDrag)
                {
                    float value = (e.mousePosition.x/scale-x)/w;
                    if (music) SetMusicVolume(value);
                    else SetVolume(value);
                    e.Use();
                }
                else if (e.rawType==EventType.MouseUp) { GUIUtility.hotControl=sliderControl=0; e.Use(); }
            }
            level = music ? MusicVolume : Volume;
            painter.Icon(Box(left+15,top+11,26,26),level>0 ? 0 : 100,700,100,100,Cloud);
            Label(Box(left+56,top+3,98,21),music ? "BGM" : "全部音量",15,Paper,true);
            Label(Box(left+163,top+3,62,21),level>0 ? Mathf.RoundToInt(level*100)+"%" : "已静音",14,Mint,true,true);
            Panel(Box(x,y-3,w,6),Line,3);
            if (level>0) Panel(Box(x,y-3,w*level,6),Aqua,3);
            Panel(Box(x+w*level-8,y-8,16,16),Aqua,8);
        }

        // Jump: DemoGame 只订阅一次，WindSound 保留各独立风层的混音比例。
        public void SetVolume(float value)
        {
            Volume = Mathf.Round(Mathf.Clamp01(value)*100)/100;
            if (Volume>0) restoreVolume=Volume;
            VolumeChanged?.Invoke(Volume);
        }

        public void SetMusicVolume(float value)
        {
            MusicVolume = Mathf.Round(Mathf.Clamp01(value)*100)/100;
            if (MusicVolume>0) restoreMusic=MusicVolume;
            MusicVolumeChanged?.Invoke(MusicVolume);
        }
    }
}
