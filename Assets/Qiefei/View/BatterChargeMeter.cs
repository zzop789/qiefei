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
        static readonly Color Amber = new Color32(255, 182, 93, 255);
        GUIStyle type;

        // Coordinates are physical pixels. Anchor clamping keeps the gauge reachable on narrow screens.
        internal void Draw(RunFrame frame, Vector2 anchor, float penguinX, float scale, Font font)
        {
            if (Event.current.type != EventType.Repaint) return;
            type ??= new GUIStyle(GUI.skin.label) {
                font = font, fontStyle = FontStyle.Bold, padding = new RectOffset(), clipping = TextClipping.Clip
            };
            bool dropping = frame.Phase == RunPhase.Drop;
            float power = Mathf.Clamp01(frame.Charge);
            float spring = dropping ? Mathf.Sin(frame.PhaseTime * 34f) * Mathf.Exp(-frame.PhaseTime * 11f) : 0;
            // Reserve the whole fall lane before release. The same geometry keeps the overlay out of
            // the bird's path during the rebound and the small release animation.
            float margin = Mathf.Clamp(.075f * Screen.height / scale, 44, 105);
            float lane = penguinX / scale;
            float w = Mathf.Clamp(lane - margin - 12f, 150f, 238f), h = 68f;
            float x = Mathf.Max(10, Mathf.Min(anchor.x / scale - .5f * w, lane - margin - w));
            float pointer = Mathf.Clamp(anchor.x / scale - x, 18, w - 18);
            float y = Mathf.Max(174f, anchor.y / scale - h - 10f + 9f * spring);
            Rect Box(float dx, float dy, float width, float height) =>
                new Rect((x + dx) * scale, (y + dy) * scale, width * scale, height * scale);

            // Only the fill length, needle and numeric reading follow power. The scale stays
            // uniform on both passes and when a previous attempt is available.
            Paint(Box(0, 3, w, h), new Color(.05f, .16f, .20f, .23f), 8f * scale);
            Paint(Box(0, 0, w, h), Plate, 8f * scale);
            Paint(Box(pointer - 6, h - 1, 12, 5), Plate, 2f * scale);
            Text(Box(12, 3, w - 77, 30), "实时力度", w < 168 ? 14 : 16, Paper, false, scale);
            Text(Box(w - 79, 2, 67, 31), Mathf.RoundToInt(power * 100) + "%", 20, Amber, true, scale);
            float length = w - 28, position = 14 + length * power;
            Paint(Box(14, 38, length, 15), Track, 3 * scale);
            if (power > 0) Paint(Box(14, 38, length * power, 15), Amber, 2 * scale);
            for (int i = 1; i < 10; i++)
                Paint(Box(14 + length * i / 10f, 38, 1.6f, 15), Plate);
            Paint(Box(position - 2, 33, 4, 25), Paper, scale);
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
