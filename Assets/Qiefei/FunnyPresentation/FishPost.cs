using UnityEngine;

namespace Qiefei.Funny
{
    // The funny branch installs an optional visual observer after the level is ready.
    // Flow: DemoGame.Fact -> comic stamp and flying fish; the round remains read-only.
    public sealed class FishPost : MonoBehaviour
    {
        const float Lifetime = 1.05f;
        DemoGame game;
        Camera film;
        Texture2D burst, fish;
        GUIStyle lettering;
        bool showing, release;
        float started;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Attach()
        {
            var entry = Object.FindAnyObjectByType<DemoGame>();
            if (entry != null && !entry.TryGetComponent<FishPost>(out _))
                entry.gameObject.AddComponent<FishPost>();
        }

        void Awake()
        {
            game = GetComponent<DemoGame>();
            GetComponent<WindSound>().EnableComicLayer();
            film = Camera.main;
            burst = DrawStamp();
            fish = DrawFish();
        }

        void OnEnable()
        {
            if (game != null) game.Fact += Cue;
        }

        void OnDisable()
        {
            if (game != null) game.Fact -= Cue;
            showing = false;
        }

        // Replacing a running stamp keeps rapid relays readable and bounds the effect count.
        void Cue(RunFrame frame, RunEvent fact)
        {
            if (fact.Kind != EventKind.Hit && fact.Kind != EventKind.Release) return;
            started = frame.Time;
            release = fact.Kind == EventKind.Release;
            showing = true;
        }

        void OnGUI()
        {
            if (!showing || Event.current.type != EventType.Repaint || game.Paused) return;
            RunFrame frame = game.Frame;
            float u = (frame.Time - started) / Lifetime;
            if (u < 0f || u >= 1f || frame.Phase == RunPhase.Ready || frame.Phase == RunPhase.Miss)
            {
                showing = false;
                return;
            }

            if (film == null) film = Camera.main;
            if (film == null) return;
            Vector3 hero = film.WorldToScreenPoint(new Vector3(frame.X, frame.Y, 0f));
            if (hero.z < 0f) return;
            float scale = Mathf.Clamp(Mathf.Min(Screen.width / 1152f, Screen.height / 648f), 0.45f, 2.4f);
            float alpha = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.68f, 1f, u));
            float pop = 0.95f + 0.17f * Mathf.Sin(Mathf.Clamp01(u / 0.28f) * Mathf.PI);
            float w = (release ? 203 : 168) * scale * pop, h = 83 * scale * pop;
            float cx = Mathf.Clamp(hero.x - (release ? 90 : 83) * scale, w / 2f + 9, Screen.width - w / 2f - 9);
            float cy = Screen.height - hero.y - (57f + 38f * u) * scale;
            if (cy - h / 2f < 13f) cy = Screen.height - hero.y + (67f + 15f * u) * scale;
            cy = Mathf.Clamp(cy, h / 2f, Screen.height - h / 2f);

            if (lettering == null)
                lettering = new GUIStyle(GUI.skin.label)
                {
                    font = Resources.Load<Font>("QiefeiHud"), alignment = TextAnchor.MiddleCenter,
                    fontStyle = FontStyle.BoldAndItalic, clipping = TextClipping.Clip, padding = new RectOffset()
                };

            // Project above and behind the penguin. Keep UI buttons in front and avoid input capture.
            Matrix4x4 matrix = GUI.matrix;
            Color color = GUI.color;
            int depth = GUI.depth;
            GUI.depth = 1;
            GUIUtility.RotateAroundPivot(release ? 7f : -8f, new Vector2(cx, cy));
            GUI.color = new Color(1f, release ? 1f : 0.83f, release ? 0.81f : 0.60f, alpha);
            Rect panel = new Rect(cx - w / 2f, cy - h / 2f, w, h);
            GUI.DrawTexture(panel, burst);
            GUI.color = new Color(1f, 1f, 1f, alpha);
            lettering.fontSize = Mathf.Max(12, Mathf.RoundToInt((release ? 25 : 30) * scale * pop));
            lettering.normal.textColor = new Color32(22, 47, 50, 255);
            GUI.Label(panel, release ? "WHOOSH!" : "BONK!", lettering);
            GUI.matrix = matrix;
            for (int i = 0; i < 3; i++)
            {
                float t = Mathf.Clamp01(u * 1.23f - i * 0.09f);
                float size = (25f + i * 3f) * scale;
                float x = cx + (24f + 37f * i + 43f * t) * scale;
                float y = cy - (14f + 14f * i + 67f * Mathf.Sin(t * Mathf.PI) - 18f * t) * scale;
                GUIUtility.RotateAroundPivot(-34f + t * 86f + i * 14f, new Vector2(x, y));
                GUI.DrawTexture(new Rect(x - size / 2f, y - size / 4f, size, size / 2f), fish);
                GUI.matrix = matrix;
            }
            GUI.color = color;
            GUI.depth = depth;
        }

        // Rasterize antialiased ink outlines once. Both textures have transparent margins.
        static Texture2D DrawStamp()
        {
            const int w = 224, h = 106;
            var pixels = new Color32[w * h];
            for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                float dx = (x + 0.5f - w / 2f) / (w / 2f - 3f);
                float dy = (y + 0.5f - h / 2f) / (h / 2f - 3f);
                float theta = Mathf.Atan2(dy, dx);
                float jag = Mathf.PingPong((theta + Mathf.PI) * (13f / Mathf.PI), 1f);
                float edge = 0.81f + 0.17f * jag - Mathf.Sqrt(dx * dx + dy * dy);
                Color pixel = Color.Lerp(new Color32(24, 48, 47, 255), new Color32(255, 252, 221, 255),
                    Mathf.Clamp01((edge - 0.062f) * 96f));
                pixel.a = Mathf.Clamp01(edge * 62f);
                pixels[y * w + x] = pixel;
            }
            return Texture("Comic stamp", w, h, pixels);
        }

        static Texture2D DrawFish()
        {
            const int w = 66, h = 35;
            var pixels = new Color32[w * h];
            for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                float u = (x + 0.5f) / w, v = (y + 0.5f) / h - 0.5f;
                float body = 1f - Mathf.Sqrt(Mathf.Pow((u - 0.60f) / 0.36f, 2f) + Mathf.Pow(v / 0.40f, 2f));
                float tail = Mathf.Min((u - 0.04f) * 5f, Mathf.Min(0.38f - u, (0.38f - u) * 1.17f - Mathf.Abs(v)) * 3f);
                float edge = Mathf.Max(body, tail);
                Color fill = v > 0f ? new Color32(82, 191, 174, 255) : new Color32(213, 246, 210, 255);
                Color pixel = Color.Lerp(new Color32(23, 58, 56, 255), fill, Mathf.Clamp01((edge - 0.10f) * 17f));
                if ((u - 0.77f) * (u - 0.77f) * 4f + (v - 0.085f) * (v - 0.085f) < 0.0062f)
                    pixel = new Color32(18, 49, 50, 255);
                pixel.a = Mathf.Clamp01(edge * 20f);
                pixels[y * w + x] = pixel;
            }
            return Texture("Flying fish", w, h, pixels);
        }

        static Texture2D Texture(string title, int width, int height, Color32[] pixels)
        {
            var result = new Texture2D(width, height, TextureFormat.RGBA32, false)
            { name = title, filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
            result.SetPixels32(pixels);
            result.Apply(false, true);
            return result;
        }

        void OnDestroy()
        {
            if (burst != null) Destroy(burst);
            if (fish != null) Destroy(fish);
        }
    }
}
