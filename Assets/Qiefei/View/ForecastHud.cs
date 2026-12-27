using UnityEngine;

namespace Qiefei
{
    public sealed partial class FlightHud
    {
        // 跟随投影原点，不依赖是否有上局伙伴或当前是否有动物。
        internal NodeCue UpcomingFlag => Forecast != null && Forecast.Visible && display.LaunchSpeed > 0
            ? new NodeCue(Nodes, projection.Travel, GameAssets.Catalog.FlightCamera.NodeHintMetres) : default;

        // 标题占左列。旗布、伙伴标记、动物名各占不同高度，三者重合也能共用同一米数。
        void DrawForecast()
        {
            if (Event.current.type != EventType.Repaint) return;
            float y = height - 81;
            const float left = 135;
            // 给右边特技框或翻转按钮留 16 像素，末个动物名仍留半个标签宽度。
            const float padding = 29;
            float nextPanel = StackStunt ? TiltLeft : StuntLeft;
            float right = Mathf.Min(left + 335, nextPanel - 16 - padding);
            float perMetre = (right - left) / RelayForecast.Range;
            Panel(Box(26, y, right + padding - 26, 59), Ink, 11);
            Label(Box(32, y + 6, 78, 23), "前方接力", 15, Quiet, false, true);
            Label(Box(32, y + 29, 78, 23), "150 米", 15, Quiet, true, true);
            Fill(Box(112, y + 10, 1, 39), Line);
            Fill(Box(left, y + 29, right - left, 2), Line);
            Fill(Box(left - 1, y + 26, 3, 8), Orange);
            for (int j = 1; j <= 3; j++) Fill(Box(Mathf.Lerp(left, right, j / 3f), y + 26, 1, 7), Quiet);

            var cue = UpcomingFlag;
            const float size = 19;
            for (int n = cue.Next; n > 0; n = cue.NextMark(n, (size + 4) / perMetre))
            {
                float x = left + perMetre * cue.Offset(n);
                FlagAt(x * scale, (y + 29) * scale, size * scale, NodeProgress.RankAt(n), 1, 1.23f);
            }
            if (Snow.Target > 0 && !Snow.Passed && Snow.Remaining >= 0 && Snow.Remaining <= RelayForecast.Range)
            {
                float mark = left + perMetre * Snow.Remaining;
                Fill(Box(mark - 1, y + 22, 2, 9), Orange);
                Fill(Box(mark - 4, y + 22, 8, 3), Orange);
            }
            float last = -100;
            for (int i = 0; i < Forecast.Count; i++)
            {
                var actor = Forecast[i];
                float x = left + perMetre * (actor.X - Forecast.Origin);
                string name = actor.Kind == AnimalKind.Elephant ? "大象" :
                    actor.Kind == AnimalKind.Giraffe ? "长颈鹿" :
                    actor.Kind == AnimalKind.Runner ? "野人" : "企鹅";
                var color = actor.Kind == AnimalKind.Runner ? Orange : Mint;
                Fill(Box(x - 3, y + 27, 6, 6), color);
                if (x < last + 46f) continue;
                Label(Box(x - 27, y + 34, 54, 23), name, 15, color, true, true);
                last = x;
            }
            if (cue.InBubble) DrawFlagHint(cue);
        }

        // 右端小尖角朝前。气泡本身只在入场时平移，固定读数区内逐位弹跳。
        void DrawFlagHint(NodeCue cue)
        {
            float alpha = cue.Reveal;
            if (alpha <= .001f) return;
            float x = width - 153 + 9 * (1 - alpha), mid = height * .475f;
            float warmth = cue.Warmth;
            Color tone = Color.Lerp(Aqua, Gold, warmth);
            painter.Hint(Box(x - 4, mid - 30, 142, 60), tone, alpha);
            FlagAt((x + 15) * scale, (mid + 15) * scale, 26 * scale, cue.Rank, alpha);
            string digits = cue.Metres.ToString(Numbers);
            float size = Mathf.Lerp(24, 28, cue.Approach);
            float right = 71 + .285f * size * digits.Length;
            // 同一目标从入场起就与小地图同拍。独立节点以个位为节拍，少一位也不重启。
            float phase = Chase.Visible && cue.Matches(Chase.Target)
                ? CountdownPhase : cue.Phase(display.Time) + DigitStagger * (digits.Length - 1);
            Digits(digits, x + right, mid + 1, size, Opacity(Color.Lerp(Cloud, Gold, warmth), alpha),
                cue.Bounce * DigitSpring, phase);
            Label(Box(x + 96, mid - 10, 22, 24), "米", 15, Opacity(tone, alpha), true, true);
        }
    }
}
