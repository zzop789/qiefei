using System;
using UnityEngine;

namespace Qiefei
{
    // Flow: App publishes the last simulation frame; this overlay only emits player intent.
    public sealed class FlightHud : MonoBehaviour
    {
        public Action PrimaryPressed, PrimaryReleased, RestartRequested, PauseRequested;
        public Action<float> VolumeChanged;
        public Action SeedModeChanged;
        int seed;
        public LaunchTiming.ReleaseGuide ReleaseGuide { private get; set; }
        public RelayForecast Forecast { private get; set; }
        int recentCount;
        float recentDistance, recentTime;

        // Calls: DemoGame publishes the rolling sample. The HUD has no access to PlayerPrefs.
        public void SetRecent(int count, float distance, float seconds)
        {
            recentCount = count;
            recentDistance = distance;
            recentTime = seconds;
        }

        static string Duration(float seconds)
        {
            int whole = Mathf.Max(0, Mathf.FloorToInt(seconds));
            return $"{whole / 60:00}:{whole % 60:00}";
        }
        bool lockedSeed;
        public void SetCourse(int current, bool locked) { seed = current; lockedSeed = locked; }
        public float TouchTilt { get; private set; }
        public Vector2 ScoreOffsetPixels { private get; set; }
        public Vector2 BatterScreenPoint { private get; set; }
        public float PenguinScreenX { private get; set; }
        public float Volume { get; private set; } = 0.8f;

        static readonly Color Ink = new Color32(15, 42, 52, 243);
        static readonly Color Paper = new Color32(250, 251, 239, 255);
        static readonly Color Quiet = new Color32(186, 211, 209, 255);
        static readonly Color Mint = new Color32(148, 226, 193, 255);
        static readonly Color Orange = new Color32(255, 186, 107, 255);
        static readonly Color Line = new Color32(70, 102, 109, 255);

        readonly BatterChargeMeter meter = new BatterChargeMeter();
        RunFrame frame;
        float lastSpeed, lastDegrees, showStrikeUntil, lastPower = -1;
        float lastHeld;
        float best, scale, width, height;
        bool paused, soundOpen, primaryHeld;
        int heldControl, cancelledControl;
        Font interfaceFont;
        GUIStyle type;

        // App owns the round and records. A phase change also dismisses stale touch input.
        public void Present(RunFrame next, float record, bool isPaused)
        {
            // Keep the preceding attempt local to this session. A relay never overwrites the exit numbers.
            if (next.LaunchSpeed > 0 && frame.LaunchSpeed <= 0)
            {
                showStrikeUntil = next.Time + 1.65f;
                lastSpeed = next.LaunchSpeed;
                lastDegrees = next.LaunchDegrees;
                lastPower = next.Charge;
                lastHeld = next.ShotTime - next.FallTime;
            }
            if (next.Phase == RunPhase.Ready && frame.Phase != RunPhase.Ready && heldControl != 0)
            {
                primaryHeld = false;
                TouchTilt = 0;
                cancelledControl = heldControl;
                heldControl = 0;
            }
            frame = next;
            best = record;
            paused = isPaused;
            if (paused || frame.Phase != RunPhase.Flight) TouchTilt = 0f;
        }

        void Awake()
        {
            // Jump: Content owns the bundled Chinese font shared by both editions.
            interfaceFont = GameAssets.HudFont;
        }

        void OnGUI()
        {
            if (type == null)
                type = new GUIStyle(GUI.skin.label) { font = interfaceFont, padding = new RectOffset(), clipping = TextClipping.Clip };
            if (cancelledControl != 0)
            {
                if (GUIUtility.hotControl == cancelledControl) GUIUtility.hotControl = 0;
                cancelledControl = 0;
            }
            float aspect = Screen.width / (float)Mathf.Max(1, Screen.height);
            scale = Mathf.Min(Screen.width / (aspect < 1.16f ? 800f : 1280f), Screen.height / 720f);
            scale = Mathf.Max(0.2f, scale);
            width = Screen.width / scale;
            height = Screen.height / scale;
            bool end = frame.Phase == RunPhase.Miss || frame.Phase == RunPhase.Finished;

            // Raw release is handled before phase-specific visuals, even if the pointer leaves a button.
            var current = Event.current;
            if (current.rawType == EventType.MouseUp && current.button == 0 && heldControl != 0)
            {
                ReleasePointer();
                current.Use();
            }

            if (frame.Phase == RunPhase.Ready && !paused)
                DrawIntro();
            else if (!paused && !end)
            {
                GUI.BeginGroup(new Rect(ScoreOffsetPixels.x, ScoreOffsetPixels.y, Screen.width, Screen.height));
                DrawScore();
                GUI.EndGroup();
                if (Forecast != null && Forecast.Visible) DrawForecast();
            }
            if (!paused && !end)
                DrawPlayControls();
            if (paused || end)
                DrawResult(paused);
            DrawTools(end);
            if (paused || end || frame.Phase == RunPhase.Ready)
            {
                // Keep the practice toggle off the batter, the gauge and the launch button.
                float seedX = width < 1190 ? width - 364 : 26;
                float seedY = width < 1190 ? (soundOpen ? 139 : 80) : height - 60;
                var bounds = Box(seedX, seedY, 338, 36);
                Fill(bounds, Ink);
                Label(Box(seedX + 10, seedY + 3, 320, 29), (lockedSeed ? "练习种子  " : "随机种子  ") + seed +
                    (lockedSeed ? "   · 点此解锁" : "   · 点此锁定"), 16, Mint);
                if (GUI.Button(bounds, GUIContent.none, GUIStyle.none)) SeedModeChanged?.Invoke();
            }
        }

        // Ready leaves the centre of the scene visible for learning the drop and swing timing.
        void DrawIntro()
        {
            Rect panel = Box(26, 24, 396, 150);
            Fill(panel, Ink);
            Fill(Box(26, 24, 6, 150), Mint);
            Label(Box(51, 35, 340, 55), "大飞企鹅", 39, Paper, true);
            Label(Box(53, 91, 358, 31), lastPower >= 0
                ? $"上棒按住 {lastHeld:F2} 秒   ·   {lastDegrees:F1}°  /  {lastSpeed:F1} m/s"
                : "接力飞行，挑战最远距离。", 18, Quiet);
            Label(Box(53, 127, 320, 26), "最远纪录   " + best.ToString("0.0") + " 米", 17, Mint);
        }

        void DrawScore()
        {
            Fill(Box(26, 23, 225, 94), Ink);
            Fill(Box(26, 23, 4, 94), Mint);
            bool striking = frame.Phase == RunPhase.Charging || frame.Phase == RunPhase.Drop;
            Label(Box(44, 30, 133, 25), striking ? "棒头至旋转中心" : "本次最远   /   米", 15, Quiet);
            Label(Box(173, 30, 74, 25), striking ? $"{frame.ShotTime:F2}s" : Duration(frame.Time), 16, Mint, true, true);
            string reading = striking ? $"{frame.LineDegrees:F1}°" : frame.Distance.ToString("0.0");
            Label(Box(42, 52, 197, 53), reading, frame.Distance >= 100000f ? 31 : 39, Paper, true);
            string status = PhaseLabel();
            Fill(Box(26, 122, 225, 33), Ink);
            Label(Box(38, 125, 202, 26), status, 16, Mint);
            if (frame.LaunchSpeed > 0 && frame.Phase == RunPhase.Flight && frame.Swing > 0 &&
                frame.Time < showStrikeUntil)
            {
                Fill(Box(256, 23, 260, 75), Ink);
                Label(Box(271, 28, 232, 26), $"按住 {lastHeld:F2} 秒   ·   触球 {lastPower * 100:F0}%", 15, Quiet);
                Label(Box(270, 53, 233, 36), $"{lastDegrees:F1}°  /  {lastSpeed:F1} m/s", 20, Orange, true);
            }
        }

        // Keep all markers under the ice line. Compression of a custom course never overlaps labels.
        void DrawForecast()
        {
            if (Event.current.type != EventType.Repaint) return;
            float y = height - 81f;
            Fill(Box(26, y, 392, 59), Ink);
            Label(Box(41, y + 2, 195, 23), "前方接力  /  150 米", 15, Quiet);
            float speed = Mathf.Sqrt(frame.Vx * frame.Vx + frame.Vy * frame.Vy);
            Label(Box(286, y + 2, 126, 23), $"{speed:F1} m/s", 17, Paper, true, true);
            const float left = 54, span = 335;
            Fill(Box(left, y + 29, span, 2), Line);
            Fill(Box(left - 1, y + 26, 3, 8), Orange);
            for (int j = 1; j <= 3; j++) Fill(Box(left + span * j / 3, y + 26, 1, 7), Quiet);
            float last = -100f;
            for (int i = 0; i < Forecast.Count; i++)
            {
                var actor = Forecast[i];
                float x = left + span * (actor.X - Forecast.Origin) / RelayForecast.Range;
                string name = actor.Kind == AnimalKind.Elephant ? "大象" :
                    actor.Kind == AnimalKind.Giraffe ? "长颈鹿" :
                    actor.Kind == AnimalKind.Runner ? "野人" : "企鹅";
                var color = actor.Kind == AnimalKind.Runner ? Orange : Mint;
                Fill(Box(x - 3, y + 27, 6, 6), color);
                if (x < last + 46f) continue;
                Label(Box(x - 27, y + 34, 54, 23), name, 15, color, true, true);
                last = x;
            }
        }

        string PhaseLabel()
        {
            switch (frame.Phase)
            {
                case RunPhase.Charging: return frame.ChargeReturning ? "开局  /  力度回弹" : "开局  /  蓄力";
                case RunPhase.Drop: return frame.Swing > 0 ? "开局  /  挥棒" : "开局  /  企鹅下落";
                case RunPhase.Flight:
                    if (frame.LockRemaining > 0f) return "离棒  /  暂时失控";
                    return frame.GravityFree ? "空中  /  高速滑翔" : "空中  /  自由调姿";
                case RunPhase.Slide: return "滑行  /  " + SurfaceName(frame.Surface);
                case RunPhase.Stacked: return "接力  /  双企鹅叠滑";
                case RunPhase.Held:
                    return frame.HolderKind == AnimalKind.Elephant ? "接力  /  大象卷鼻"
                        : frame.HolderKind == AnimalKind.Giraffe ? "接力  /  长颈鹿横摆" : "接力  /  野人抱跑";
                default: return "";
            }
        }

        static string SurfaceName(SurfaceKind surface)
        {
            return surface == SurfaceKind.Ice ? "冰面" : surface == SurfaceKind.Powder ? "松雪" : "硬雪";
        }

        void DrawPlayControls()
        {
            bool ready = frame.Phase == RunPhase.Ready;
            bool charging = frame.Phase == RunPhase.Charging;
            if (ready || charging || frame.Phase == RunPhase.Drop)
            {
                meter.Draw(frame, BatterScreenPoint, PenguinScreenX, scale, interfaceFont, ReleaseGuide, lastPower);
                float w = Mathf.Min(438, width - 52), x = (width - w) * .5f, y = height - 88;
                Rect area = Box(x, y, w, 68);
                Fill(area, Ink);
                bool releaseNow = ReleaseGuide.Contains(frame);
                Color accent = charging && !releaseNow ? Orange : Mint;
                Fill(Box(x, y, 5, 68), accent);
                string pass = ReleaseGuide.Returning ? "回弹" : "上行";
                bool passed = ReleaseGuide.Returning
                    ? frame.ChargeReturning && frame.Charge < ReleaseGuide.Low
                    : frame.ChargeReturning || frame.Charge > ReleaseGuide.High;
                string title = ready ? "按住空格或此处蓄力"
                    : releaseNow ? "现在松手，让企鹅下落"
                    : charging && passed ? "已过绿区，可等下一轮"
                    : charging ? pass + "进入绿区时松手"
                    : frame.ChargeReturning ? "下落中  ·  力度回弹" : "下落中  ·  力度上行";
                string hint = ready ? pass + "到绿区松手，下落后力度和角度继续变化"
                    : charging ? $"已按住 {frame.ShotTime:F2} 秒   ·   松手下落，触球才定力度和角度"
                    : lastPower >= 0 ? $"下落 {frame.FallTime:F2} 秒   ·   金色刻度是上一棒的触球力度"
                    : $"下落 {frame.FallTime:F2} 秒   ·   触球瞬间的连线决定出手方向";
                Label(Box(x + 8, y + 2, w - 16, 35), title, 23, ready ? Paper : accent, true, true);
                Label(Box(x + 8, y + 36, w - 16, 25), hint, 16, Quiet, false, true);
                if (ready && PointerDown(area, 104701))
                {
                    primaryHeld = true;
                    PrimaryPressed?.Invoke();
                }
                return;
            }

            if (frame.Phase == RunPhase.Flight)
            {
                float x = width - 323, y = height - 80;
                TiltButton(Box(x, y, 143, 54), "左转  A", -1);
                TiltButton(Box(x + 151, y, 143, 54), "右转  D", 1);
            }
        }

        void TiltButton(Rect rect, string text, int direction)
        {
            bool selected = TouchTilt == direction;
            Fill(rect, selected ? Mint : Ink);
            Label(rect, text, 20, selected ? Ink : Paper, true, true);
            if (PointerDown(rect, 104703 + direction)) TouchTilt = direction;
        }

        // App maps keyboard edges separately. IMGUI owns mouse/touch edges only over these controls.
        bool PointerDown(Rect rect, int hint)
        {
            Event e = Event.current;
            int control = GUIUtility.GetControlID(hint, FocusType.Passive, rect);
            if (heldControl != 0 || e.type != EventType.MouseDown || e.button != 0 || !rect.Contains(e.mousePosition))
                return false;
            GUIUtility.hotControl = heldControl = control;
            e.Use();
            return true;
        }

        void ReleasePointer()
        {
            if (GUIUtility.hotControl == heldControl) GUIUtility.hotControl = 0;
            heldControl = 0;
            TouchTilt = 0f;
            if (!primaryHeld) return;
            primaryHeld = false;
            PrimaryReleased?.Invoke();
        }

        void OnApplicationFocus(bool focused)
        {
            // The OS can swallow a pointer-up while tabbing away. Clear gameplay intent on focus loss.
            if (focused || heldControl == 0) return;
            cancelledControl = heldControl;
            heldControl = 0;
            TouchTilt = 0;
            if (primaryHeld) PrimaryReleased?.Invoke();
            primaryHeld = false;
        }

        void DrawResult(bool isPause)
        {
            Fill(new Rect(0, 0, Screen.width, Screen.height), new Color(0.025f, 0.09f, 0.11f, 0.56f));
            float w = 470, x = (width - w) / 2, y = (height - 272) / 2;
            Fill(Box(x, y, w, 272), Ink);
            Fill(Box(x, y, w, 4), isPause ? Mint : Orange);
            bool missed = frame.Phase == RunPhase.Miss;
            // Include misses in the ten-attempt summary, but keep locked practice results separate.
            if (!isPause)
            {
                Fill(Box(x, y + 278, w, 65), Ink);
                string summary = recentCount == 0 ? "完成随机赛道后可查看最近成绩"
                    : $"最近 {recentCount} 局中位数    {recentDistance:F0} 米    {Duration(recentTime)}";
                Label(Box(x + 14, y + 282, w - 28, 29), summary, 18, Mint, true, true);
                Label(Box(x + 14, y + 312, w - 28, 25), "仅统计最近 10 局随机赛道，含挥空，练习不计", 15, Quiet, false, true);
            }
            string heading = isPause ? "已暂停" : missed ? "这次挥空了" : "本次飞行结束";
            Label(Box(x + 30, y + 20, w - 60, 58), heading, 33, Paper, true);
            string info = isPause ? "继续后回到当前飞行位置。" : missed
                ? $"按住 {frame.ShotTime - frame.FallTime:F2} 秒，试试{(ReleaseGuide.Returning ? "回弹" : "上行")}到绿区松手。"
                : $"本次最远   {frame.Distance:F1} 米     {Duration(frame.Time)}";
            Label(Box(x + 32, y + 89, w - 64, 48), info, 22, isPause || missed ? Quiet : Orange);
            string result = $"最远纪录   {best:F1} 米";
            if (!isPause && !missed) result += $"     离棒  {frame.LaunchDegrees:F1}°  /  {frame.LaunchSpeed:F1} m/s";
            Label(Box(x + 32, y + 140, w - 64, 31), result, 15, Quiet);
            if (isPause)
            {
                if (Button(Box(x + 32, y + 195, 210, 48), "继续   Esc", Mint, Ink)) PauseRequested?.Invoke();
                if (Button(Box(x + 254, y + 195, 184, 48), "重新开始   R", Line, Paper)) RestartRequested?.Invoke();
            }
            else if (Button(Box(x + 32, y + 195, w - 64, 48), "再来一局   R", Mint, Ink)) RestartRequested?.Invoke();
        }

        void DrawTools(bool end)
        {
            bool canPause = !end && frame.Phase != RunPhase.Ready;
            float x = width - 213;
            if (Button(Box(canPause ? x : width - 135, 24, 109, 42), "音量 " + Mathf.RoundToInt(Volume * 100), Ink, Paper))
                soundOpen = !soundOpen;
            if (canPause && Button(Box(x + 116, 24, 71, 42), paused ? "继续" : "暂停", Ink, Paper))
                PauseRequested?.Invoke();
            if (!soundOpen) return;
            Fill(Box(x, 72, 187, 56), Ink);
            if (Button(Box(x + 6, 79, 52, 40), "−", Line, Paper)) ChangeVolume(-0.1f);
            Label(Box(x + 58, 78, 71, 42), Mathf.RoundToInt(Volume * 100) + "%", 18, Paper, true, true);
            if (Button(Box(x + 129, 79, 52, 40), "+", Line, Paper)) ChangeVolume(0.1f);
        }

        void ChangeVolume(float delta)
        {
            Volume = Mathf.Clamp01(Mathf.Round((Volume + delta) * 10f) / 10f);
            VolumeChanged?.Invoke(Volume);
        }

        Rect Box(float x, float y, float w, float h) => new Rect(x * scale, y * scale, w * scale, h * scale);

        static void Fill(Rect rect, Color color)
        {
            Color saved = GUI.color;
            GUI.color = color;
            GUI.DrawTexture(rect, Texture2D.whiteTexture);
            GUI.color = saved;
        }

        void Label(Rect rect, string value, int size, Color color, bool bold = false, bool center = false)
        {
            type.fontSize = Mathf.Max(10, Mathf.RoundToInt(size * scale));
            type.fontStyle = bold ? FontStyle.Bold : FontStyle.Normal;
            type.alignment = center ? TextAnchor.MiddleCenter : TextAnchor.MiddleLeft;
            type.normal.textColor = color;
            GUI.Label(rect, value, type);
        }

        bool Button(Rect rect, string text, Color bg, Color fg)
        {
            bool clicked = GUI.Button(rect, GUIContent.none, GUIStyle.none);
            Fill(rect, bg);
            Label(rect, text, 17, fg, true, true);
            return clicked;
        }
    }
}
