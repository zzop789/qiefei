using UnityEngine;

namespace Qiefei
{
    public sealed partial class FlightHud
    {
        // Flow: a distant edge pennant becomes a pin on the real mark. Never extrapolate a flight path.
        // Its tip stays on the world stop while the backing slides in from the edge of a narrow display.
        void DrawSnowPin()
        {
            if (Event.current.type != EventType.Repaint) return;
            float anchor = Snow.Pin.x * width;
            float ground = Snow.Pin.y * height;
            if (anchor < 0) return;
            const float half = 68f;
            bool ahead = anchor > width;
            float centre = Mathf.Clamp(anchor, half + 20, width - half - 23);
            float tagY = ground - Mathf.Clamp(height * .185f, 110, 175);
            if (width < 1040) tagY = Mathf.Min(tagY, height - 212);
            var original = GUI.color;
            float alpha = Snow.MarkerAlpha;

            // Do not hide the glider when it passes the sign at the same height.
            float separation = Mathf.Abs(centre - PenguinScreenX / scale);
            float overlap = Mathf.Clamp01((separation - 66) / 65);
            float planeY = ground - Snow.PivotHeight * height;
            float clear = Mathf.Clamp01((Mathf.Abs(planeY - (tagY + 16)) - 38f) / 38f);
            float backing = alpha * Mathf.Max(clear, overlap);
            if (!ahead)
            {
                // Keep a light line behind the card and leave the last few pixels above the ice clear.
                GUI.color = new Color(1,1,1,alpha * (.36f + .55f * overlap));
                float top = tagY + 36, end = ground - 7;
                for (float y = top; y < end - 6; y += 11)
                {
                    float x = Mathf.Lerp(centre, anchor, (y - top) / (end - top));
                    Fill(Box(x - 1.5f, y, 3, 6), Ink);
                    Fill(Box(x - .5f, y, 1, 5), Orange);
                }
                for (int i = 0; i < 4; i++)
                    Fill(Box(anchor - 7 + 2 * i, end - 6 + i * 2, 14 - 4 * i, 2), Ink);
            }

            GUI.color = new Color(1,1,1,backing);
            Fill(Box(centre - half, tagY, 2 * half, 33), Ink);
            Fill(Box(centre - half, tagY, 4, 33), Orange);
            Label(Box(centre - half + 9, tagY + 1, 42, 30), "上局", 15, Orange, true, true);
            Label(Box(centre - 21, tagY + 1, 83, 30), $"{Snow.Target:0.#} 米", 15, Paper, true, true);
            if (ahead)
            {
                // A small right-facing tail distinguishes an offscreen point from an on-course pin.
                for (int i = 0; i < 7; i++)
                    Fill(Box(centre + half + 2 * i, tagY + 3 + 2 * i, 2, 27 - 4 * i), Ink);
            }
            GUI.color = original;
        }
    }
}
