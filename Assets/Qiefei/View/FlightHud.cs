using System;
using UnityEngine;

namespace Qiefei
{
    // Flow: App publishes the last simulation frame; this overlay only emits player intent.
    public sealed partial class FlightHud : MonoBehaviour
    {
        public Action PrimaryPressed, PrimaryReleased, RestartRequested, PauseRequested;
        public Action<float> VolumeChanged;
        public Action SeedModeChanged;
        int seed;
        public RelayForecast Forecast { private get; set; }
        // Flow: ArcticStage supplies the same signed distance that positions the groove in the ice.
        public SnowReading Snow { private get; set; }
        public float SettledMetres { private get; set; }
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
            if (next.Phase == RunPhase.Miss) lastPower = -1;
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
                // The pennant uses world projection, not the temporary score displacement on impact.
                if (Snow.MarkerAlpha > 0 && frame.LaunchSpeed > 0) DrawSnowPin();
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
                ? $"上棒   {lastDegrees:F1}°  /  {lastSpeed:F1} m/s"
                : "接力飞行，挑战最远距离。", 18, Quiet);
            Label(Box(53, 127, 320, 26), "最远纪录   " + best.ToString("0.0") + " 米", 17, Mint);
            // Explain the trade before the run. This disappears on the charge edge.
            Fill(Box(26, 179, 396, 66), Ink);
            Label(Box(51, 185, 360, 26), "按住 A 或 D 翻一圈，减速换 100 分", 17, Paper, true);
            Label(Box(52, 212, 362, 25), "空格  ·  空中扑翼，或留到滑行时肚皮跳", 16, Quiet);
        }

        void DrawScore()
        {
            Fill(Box(26, 23, 225, 94), Ink);
            Fill(Box(26, 23, 4, 94), Mint);
            bool striking = frame.Phase == RunPhase.Charging || frame.Phase == RunPhase.Drop;
            Label(Box(44, 30, 133, 25), striking ? "棒头至旋转中心" : "本次最远   /   米", 15, Quiet);
            Label(Box(173, 30, 74, 25), striking ? $"{frame.ShotTime:F2}s" : Duration(frame.Time), 16, Mint, true, true);
            // Align the score and the previous-stop countdown with the projected motion, including slow playback.
            float metres = Snow.Target > 0 ? Snow.Metres : frame.Distance;
            string reading = striking ? $"{frame.LineDegrees:F1}°" : metres.ToString("0.0");
            Label(Box(42, 52, 197, 53), reading, frame.Distance >= 100000f ? 31 : 39, Paper, true);
            string status = PhaseLabel();
            Fill(Box(26, 122, 225, 33), Ink);
            Label(Box(38, 125, 202, 26), status, 16, Mint);
            // Never show a trace during the charge or descent from the starting perch.
            if (!striking && Snow.Target > 0 && Snow.Opacity > 0) DrawSnowDistance();
            if (frame.LaunchSpeed > 0 && frame.Phase == RunPhase.Flight && frame.Swing > 0 &&
                frame.Time < showStrikeUntil)
            {
                Fill(Box(256, 23, 260, 75), Ink);
                Label(Box(271, 28, 232, 26), $"按住 {lastHeld:F2} 秒   ·   触球 {lastPower * 100:F0}%", 15, Quiet);
                Label(Box(270, 53, 233, 36), $"{lastDegrees:F1}°  /  {lastSpeed:F1} m/s", 20, Orange, true);
            }
        }

        // Use one quiet line under the score. Only the short approach counts down; the view never predicts a landing.
        void DrawSnowDistance()
        {
            bool near = Snow.Approach > 0f;
            Color saved = GUI.color;
            GUI.color = new Color(saved.r, saved.g, saved.b, saved.a * Snow.Opacity);
            var accent = Snow.Passed ? Mint : near ? Orange : Quiet;
            Fill(Box(26, 160, 225, 35), Ink);
            Label(Box(38, 163, 111, 25), Snow.Passed ? "越过雪痕" : near ? "距雪痕" : "上局雪痕", 15, accent, near);
            // Match the score's precision without displaying zero before a crossing.
            string value = near && !Snow.Passed ? $"{Mathf.Max(.1f, Snow.Remaining):F1} 米" : $"{Snow.Target:0.#} 米";
            Label(Box(124, 163, 119, 25), value, 16, Paper, true, true);
            if (near) Fill(Box(26, 192, 225 * Snow.Approach, 3), accent);
            GUI.color = saved;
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
            // A tick above the strip preserves the animal names below and uses the existing metre scale.
            if (Snow.Target > 0 && !Snow.Passed && Snow.Remaining <= RelayForecast.Range)
            {
                float mark = left + span * Snow.Remaining / RelayForecast.Range;
                Fill(Box(mark - 1, y + 22, 2, 9), Orange);
                Fill(Box(mark - 4, y + 22, 8, 3), Orange);
            }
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
                case RunPhase.Charging: return "开局  /  蓄力";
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
                meter.Draw(frame, BatterScreenPoint, PenguinScreenX, scale, interfaceFont);
                float w = Mathf.Min(438, width - 52), x = (width - w) * .5f, y = height - 88;
                Rect area = Box(x, y, w, 68);
                Fill(area, Ink);
                // The button explains input by phase. The player chooses when to release
                // from the moving gauge and the outcome of their own previous swing.
                Fill(Box(x, y, 5, 68), Orange);
                string title = ready ? "按住空格或此处蓄力" : charging ? "蓄力中" : "企鹅下落中";
                string hint = ready ? "松手让企鹅下落，触球时决定速度和方向"
                    : charging ? $"已按住 {frame.ShotTime:F2} 秒   ·   松手让企鹅下落"
                    : $"下落 {frame.FallTime:F2} 秒   ·   力度和角度继续变化";
                Label(Box(x + 8, y + 2, w - 16, 35), title, 23, Paper, true, true);
                Label(Box(x + 8, y + 36, w - 16, 25), hint, 16, Quiet, false, true);
                if (ready && PointerDown(area, 104701))
                {
                    primaryHeld = true;
                    PrimaryPressed?.Invoke();
                }
                return;
            }

            // Only show stunt feedback after the bat has released control. The charge display stays independent.
            if (frame.LockRemaining <= 0) DrawStunt();
            if (frame.Phase == RunPhase.Flight)
            {
                float x = width - 323, y = height - 80;
                TiltButton(Box(x, y, 143, 54), "前翻  A", -1);
                TiltButton(Box(x + 151, y, 143, 54), "后翻  D", 1);
            }
        }

        // Flow: rule offer -> same stationary touch target for either action -> RunFlow.Press.
        // The narrow layout stacks this above both tilt buttons, clear of the 150 m relay strip.
        void DrawStunt()
        {
            var s = frame.Stunts;
            bool usable = s.Available != StuntAction.None;
            bool full = s.Points == StuntState.Cost;
            bool airborne = frame.Phase == RunPhase.Flight;
            float x = width >= 1040 ? width - 605 : width - 295;
            float y = height - (width >= 1040 ? 81 : 150);
            Rect bounds = Box(x, y, 266, 59);
            Fill(bounds, Ink);
            if (usable)
            {
                Fill(Box(x, y, 5, 59), Orange);
                Label(Box(x + 15, y + 2, 116, 29), $"特技  {s.Points} 分", 17, Mint, true);
                Label(Box(x + 15, y + 29, 119, 24), airborne ? "落地能用肚皮跳" : "不跳可留到接力", 15, Quiet);
                Fill(Box(x + 137, y + 6, 122, 47), Orange);
                Label(Box(x + 137, y + 6, 122, 47),
                    s.Available == StuntAction.WingFlap ? "扑翼  空格" : "肚皮跳  空格", 18, Ink, true, true);
                if (PointerDown(bounds, 104709)) PrimaryPressed?.Invoke();
                return;
            }

            // An incomplete turn is displayed as rotation, never as spendable currency.
            bool turning = airborne && !full && !s.SpentThisFlight && !s.NeedsNewTilt;
            int angle = Mathf.Min(359, Mathf.FloorToInt(360 * s.TurnFraction));
            string title = full ? $"已存  {s.Points} 分" : s.SpentThisFlight ?
                (s.LastUse == StuntAction.BellyHop ? "肚皮跳已用" : "扑翼已用") : "特技";
            string hint = full ? (airborne ? "已到限高，积分保留" : "积分保留到下次飞行")
                : s.SpentThisFlight ? "接力后可再攒" : !airborne ? "空中翻一圈得 100 分"
                : s.NeedsNewTilt ? "松开方向键，再翻转" : "按住 A / D 翻一圈得 100 分";
            Label(Box(x + 13, y + 1, 164, 25), title, 16, full ? Mint : Paper, true);
            if (turning) Label(Box(x + 165, y + 1, 94, 25), $"{angle}° / 360°", 15, Mint, false, true);
            Fill(Box(x + 13, y + 26, 240, 4), Line);
            if (turning || full) Fill(Box(x + 13, y + 26, full ? 240 : 240 * s.TurnFraction, 4), Mint);
            Label(Box(x + 13, y + 30, 246, 27), hint, 15, Quiet);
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
            bool compare = !isPause && !missed && (Snow.Target > 0 || SettledMetres > 0);
            Label(Box(x + 30, y + (compare ? 7 : 20), w - 60, 58), heading, 33, Paper, true);
            // Compare the signed resting position with the old print. The score below remains the maximum.
            if (compare)
            {
                float delta = -Snow.Remaining;
                string relative = Mathf.Abs(delta) < SnowReading.SameStop ? "停在雪痕处" :
                    delta > 0 ? $"越过 {delta:F1} 米" : $"还差 {-delta:F1} 米";
                string note = Snow.Target > 0 ? $"上局雪痕  {Snow.Target:F1} 米     {relative}" :
                    $"留下雪痕   {SettledMetres:F1} 米";
                Label(Box(x + 32, y + 63, w - 64, 28), note, 17, Mint);
            }
            string info = isPause ? "继续后回到当前飞行位置。" : missed
                ? $"按住 {frame.ShotTime - frame.FallTime:F2} 秒     下落 {frame.FallTime:F2} 秒"
                : $"本次最远   {frame.Distance:F1} 米     {Duration(frame.Time)}";
            Label(Box(x + 32, y + 89, w - 64, 48), info, 22, isPause || missed ? Quiet : Orange);
            string result = $"最远纪录   {best:F1} 米";
            if (!isPause && !missed) result += $"     离棒  {frame.LaunchDegrees:F1}°  /  {frame.LaunchSpeed:F1} m/s";
            Label(Box(x + 32, y + 131, w - 64, 31), result, 15, Quiet);
            // Keep trick counts out of the best-distance score and the recent-round medians.
            if (frame.LaunchSpeed > 0)
            {
                var stunts = frame.Stunts;
                Label(Box(x + 32, y + 159, w - 64, 26),
                    $"翻转 {stunts.Turns} 圈     扑翼 {stunts.Flaps} 次     肚皮跳 {stunts.Hops} 次", 16, Mint);
            }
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
