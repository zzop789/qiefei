using System;

namespace Qiefei
{
    // The course owns world-space anchors and snow types. Both the simulation and
    // the stage sample the same course so a moving hand stays at its actual catch point.
    public sealed class ArcticCourse : ICourse
    {
        private const float FirstAnchor = 14f;
        private const float Spacing = 16f;

        // Flow: Relay sweeps nearby anchors; the camera uses the same index for pooled actors.
        public int FirstNear(float x)
        {
            return Math.Max(0, (int)Math.Floor((x - FirstAnchor - 8f) / Spacing));
        }

        public ActorSpec ActorAt(int index, float time)
        {
            float x = FirstAnchor + index * Spacing + (index % 3) * 1.6f;
            var anchor = new ActorSpec { Index = index, X = x };
            switch (index % 4)
            {
                case 0:
                    anchor.Kind = AnimalKind.Elephant;
                    anchor.Y = 2.05f;
                    anchor.Radius = 1.55f;
                    break;
                case 1:
                    anchor.Kind = AnimalKind.Runner;
                    anchor.X += 3.1f * (float)Math.Sin(time * 1.24f + index);
                    anchor.Y = 1.42f + 0.08f * (float)Math.Sin(time * 9f);
                    anchor.Radius = 1.32f;
                    break;
                case 2:
                    anchor.Kind = AnimalKind.Giraffe;
                    anchor.Y = 3.72f;
                    anchor.Radius = 1.34f;
                    break;
                default:
                    anchor.Kind = AnimalKind.Penguin;
                    anchor.Y = 0.54f;
                    anchor.Radius = 0.90f;
                    break;
            }
            return anchor;
        }

        // Jump: sliding friction and the displayed ground strip both read this material.
        public SurfaceKind SurfaceAt(float x)
        {
            int band = Math.Max(0, (int)Math.Floor(x / 12f)) % 7;
            if (band == 1 || band == 2 || band == 5) return SurfaceKind.Ice;
            if (band == 4 || band == 6) return SurfaceKind.Powder;
            return SurfaceKind.Snow;
        }
    }
}
