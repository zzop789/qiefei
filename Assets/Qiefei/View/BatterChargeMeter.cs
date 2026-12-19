using UnityEngine;

namespace Qiefei
{
    // Flow: the stage projects a position next to the batter. This read-only gauge shares the rules'
    // live power. The spring on the housing only acknowledges the beginning of the fall.
    internal sealed class BatterChargeMeter
    {
        static readonly Color Plate = new Color32(15, 42, 52, 247);
        static readonly Color Track = new Color32(61, 93, 103, 255);
        static readonly Color Paper = new Color32(255, 252, 231, 255);
        static readonly Color Mint = new Color32(122, 239, 193, 255);
        static readonly Color Amber = new Color32(255, 182, 93, 255);
        static readonly Color Target = new Color32(50, 157, 130, 255);
        GUIStyle type;

        // Coordinates are physical pixels. Anchor clamping keeps the gauge reachable on narrow screens.
        internal void Draw(RunFrame frame, Vector2 anchor, float penguinX, float scale, Font font,
            LaunchTiming.ReleaseGuide guide, float lastPower)
        {
            if (Event.current.type != EventType.Repaint) return;
            type ??= new GUIStyle(GUI.skin.label) {
                font = font, fontStyle = FontStyle.Bold, padding = new RectOffset(), clipping = TextClipping.Clip
            };
            bool dropping = frame.Phase == RunPhase.Drop;
            bool charging = frame.Phase == RunPhase.Charging;
            float power = Mathf.Clamp01(frame.Charge);
            float spring = dropping ? Mathf.Sin(frame.PhaseTime * 34f) * Mathf.Exp(-frame.PhaseTime * 11f) : 0;
            float crest = charging || dropping ? Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.83f, 1f, power)) : 0;
            // Reserve the whole fall lane before release. The same geometry keeps the overlay out of
            // the bird's path during the rebound and the small release animation.
            float margin = Mathf.Clamp(.075f * Screen.height / scale, 44, 105);
            float lane = penguinX / scale;
            float w = Mathf.Clamp(lane - margin - 12f, 150f, 238f + 12f * crest), h = 68f;
            float x = Mathf.Max(10, Mathf.Min(anchor.x / scale - .5f * w, lane - margin - w));
            float pointer = Mathf.Clamp(anchor.x / scale - x, 18, w - 18);
            float y = Mathf.Max(174f, anchor.y / scale - h - 10f - 6f * crest + 9f * spring);
            Rect Box(float dx, float dy, float width, float height) =>
                new Rect((x + dx) * scale, (y + dy) * scale, width * scale, height * scale);

            // The release cue and contact power have different meanings. Retire the cue as soon
            // as the bird drops and let the live needle continue through the top and the rebound.
            bool inCue = guide.Contains(frame);
            Color fill = inCue || dropping && power >= .9f ? Mint : Amber;
            string status = !charging && !dropping ? "实时力度"
                : inCue ? "现在松手" : frame.ChargeReturning ? "力度回弹" : "力度上行";
            Paint(Box(0, 3, w, h), new Color(.05f, .16f, .20f, .23f), 8f * scale);
            Paint(Box(0, 0, w, h), Plate, 8f * scale);
            Paint(Box(pointer - 6, h - 1, 12, 5), Plate, 2f * scale);
            Text(Box(12, 3, w - 77, 30), status, w < 168 ? 14 : 16, Paper, false, scale);
            Text(Box(w - 79, 2, 67, 31), Mathf.RoundToInt(power * 100) + "%", 20, fill, true, scale);
            float length = w - 28, position = 14 + length * power;
            Paint(Box(14, 38, length, 15), Track, 3 * scale);
            if (power > 0) Paint(Box(14, 38, length * power, 15), fill, 2 * scale);
            for (int i = 1; i < 10; i++)
                Paint(Box(14 + length * i / 10f, 38, 1.6f, 15), Plate);
            if (!dropping)
            {
                float start = 14 + guide.Low * length, span = (guide.High - guide.Low) * length;
                bool active = !charging || frame.ChargeReturning == guide.Returning;
                Paint(Box(start, 36, span, 19), active ? Target : Track, 2 * scale);
                Paint(Box(start, 33, span, 3), active ? Mint : Track, scale);
                Paint(Box(start, 55, span, 3), active ? Mint : Track, scale);
            }
            Paint(Box(position - 2, 33, 4, 25), Paper, scale);
            if (dropping && lastPower >= 0)
            {
                float previous = 14 + length * lastPower;
                Paint(Box(previous - 1, 53, 2, 9), Amber);
                Paint(Box(previous - 4, 59, 8, 4), Amber, scale);
            }
        }

        static void Paint(Rect rect, Color color, float corner = 0f) =>
            GUI.DrawTexture(rect, Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0f, color, 0f, corner);

        void Text(Rect rect, string text, int size, Color color, bool right, float scale)
        {
            type.fontSize = Mathf.Max(9, Mathf.RoundToInt(size * scale));
            type.alignment = right ? TextAnchor.MiddleRight : TextAnchor.MiddleLeft;
            type.normal.textColor = color;
            GUI.Label(rect, text, type);
        }
    }
}
