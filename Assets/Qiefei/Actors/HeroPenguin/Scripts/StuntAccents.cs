using UnityEngine;

namespace Qiefei
{
    // Flow: the hero samples a pair of tapered strokes from committed stunt times. No independent timers,
    // camera changes, per-frame objects or assumptions about the current model's rig.
    internal sealed class StuntAccents
    {
        const int Count = 36;
        readonly LineRenderer[] lines = new LineRenderer[2];
        readonly Vector3[] arc = new Vector3[Count];
        static readonly Color Gold = new Color32(255, 162, 48, 255);
        static readonly Color Gust = new Color32(19, 156, 191, 255);
        static readonly Color Turn = new Color32(19, 122, 161, 206);

        internal StuntAccents(Transform parent)
        {
            // ArcticStage owns the hierarchy. Reuse the shared transparent wake material.
            var root = ArcticStage.Group(parent, "Stunt strokes");
            for (int i = 0; i < lines.Length; i++)
            {
                var line = ArcticStage.Group(root, i == 0 ? "Left" : "Right").gameObject.AddComponent<LineRenderer>();
                line.sharedMaterial = GameAssets.WakeMaterial;
                line.useWorldSpace = false;
                line.positionCount = Count;
                line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                line.receiveShadows = false;
                line.sortingOrder = 3;
                line.widthCurve = new AnimationCurve(new Keyframe(0, 0), new Keyframe(.62f, 1), new Keyframe(1, .04f));
                line.enabled = false;
                lines[i] = line;
            }
        }

        // A full bank draws a brief split circle. The downward gust and snow spray have distinct paths.
        internal void Present(RunFrame f)
        {
            bool full = f.Stunts.Points == StuntState.Cost;
            // Keep normal aiming corrections quiet. Past a sixth of a revolution the arc around
            // the pivot shows the same angle as the HUD, so the player can keep watching the landing.
            if (!full && f.Phase == RunPhase.Flight && f.Stunts.TurnFraction > 1f / 6f)
            {
                Progress(f);
                return;
            }
            bool hop = f.Stunts.LastUse == StuntAction.BellyHop;
            float age = f.Time - (full ? f.Stunts.FilledAt : f.Stunts.UsedAt);
            float t = age / (full ? .36f : hop ? .29f : .32f);
            bool visible = t >= 0 && t < 1 && (full || f.Stunts.SpentThisFlight && f.Phase == RunPhase.Flight);
            for (int i = 0; i < lines.Length; i++)
            {
                var line = lines[i];
                line.enabled = visible;
                if (!visible) continue;
                float side = i == 0 ? -1 : 1;
                line.transform.localPosition = new Vector3(f.X, f.Y, DollyLens.FlightPlaneZ - .48f);
                Color tint = full ? Gold : Gust;
                tint.a = 1 - t * t;
                line.startColor = tint;
                line.endColor = Color.Lerp(tint, new Color(1, 1, 1, tint.a), .88f);
                line.widthMultiplier = .12f * (1 - .5f * t);
                for (int n = 0; n < Count; n++)
                {
                    float u = n / (Count - 1f);
                    if (full)
                    {
                        float a = u * 2.65f + t * 3.8f + i * Mathf.PI;
                        arc[n] = new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0) * (.79f + .48f * t);
                    }
                    else if (hop)
                        arc[n] = new Vector3(-.2f - u * (1.5f + t * 3f),
                            Mathf.Max(-f.Y + .05f, -.28f - u * .5f + side * .34f * Mathf.Sin(Mathf.PI * u) - .9f * t), 0);
                    else
                        arc[n] = new Vector3(side * (.47f + u * (1 + t)) - .5f * t,
                            -.28f + .78f * u - u * u * 1.22f - 1.2f * t, 0);
                }
                line.SetPositions(arc);
            }
        }

        void Progress(RunFrame f)
        {
            lines[1].enabled = false;
            var line = lines[0];
            line.enabled = true;
            line.transform.localPosition = new Vector3(f.X, f.Y, DollyLens.FlightPlaneZ - .48f);
            float progress = f.Stunts.TurnFraction;
            float opacity = Mathf.SmoothStep(0, 1, (progress - 1f / 6f) * 10);
            Color start = Turn, end = new Color32(20, 190, 156, 250);
            start.a *= opacity;
            end.a *= opacity;
            line.startColor = start;
            line.endColor = end;
            line.widthMultiplier = .088f;
            for (int n = 0; n < Count; n++)
            {
                float a = Mathf.PI * (.5f + 2 * f.Stunts.TurnDirection * progress * n / (Count - 1));
                arc[n] = new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0) * .91f;
            }
            line.SetPositions(arc);
        }
    }
}
