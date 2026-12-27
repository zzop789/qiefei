using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace Qiefei.Tests
{
    public sealed class GlideProjectionTests
    {
        sealed class Empty : ICourse
        {
            public int FirstNear(float x) => 0;
            public ActorSpec ActorAt(int index, float time) => default;
            public SurfaceKind SurfaceAt(float x) => SurfaceKind.Snow;
        }

        [UnityTest]
        public IEnumerator StableFlightFollowsTheRuleAngleOnScreenWithOrWithoutSway()
        {
            var host = new GameObject("glide test");
            try
            {
                var stage = host.AddComponent<ArcticStage>();
                stage.Initialize(new Empty(), new FlightSettings());
                var art = System.Array.Find(host.GetComponentsInChildren<ActorArtTemplate>(), t=>t.role=="HeroPenguin");
                var camera = Camera.main;
                Assert.NotNull(art);
                float Angle(Vector3 a, Vector3 b)
                {
                    var d = camera.WorldToScreenPoint(b) - camera.WorldToScreenPoint(a);
                    return Mathf.Atan2(d.y,d.x)*Mathf.Rad2Deg;
                }
                float largestError = 0;
                foreach (float sway in new[] { .4f, 0f, 1f })
                {
                    stage.BeginGlide(new ChaseTuning { SwayAmount = sway });
                    var frame = new RunFrame { Phase = RunPhase.Flight, Vx = 81.7f, LaunchSpeed = 130,
                        X = 88, PhaseTime = 2, GravityFree = true };
                    foreach (float h in new[] { 11.3f, 4, 8, 12 })
                    foreach (float t in new[] { 4.46f, 5.56f, 8.12f })
                    foreach (float degrees in new[] { -8, 0, 8 })
                    {
                        frame.Time = t;
                        frame.Y = h;
                        frame.Angle = degrees * Mathf.Deg2Rad;
                        stage.Present(frame);
                        float measured = Angle(art.trail.position, art.beak.position);
                        float error = Mathf.Abs(Mathf.DeltaAngle(measured, degrees));
                        largestError = Mathf.Max(largestError, error);
                        Assert.Less(error, .25f, $"h={h} t={t} sway={sway} pitch={degrees} measured={measured}");
                        if (h == 11.3f && t == 4.46f && degrees == 0)
                            Debug.Log($"Glide at 81.7 m/s, sway={sway}, pitch={measured:F3} degrees");
                        var tail = art.trail.position;
                        stage.Present(frame);
                        Assert.Less(Vector3.Distance(tail, art.trail.position), .0001f, "Paused pose accumulated trim");
                    }
                }
                Debug.Log($"Largest screen pitch error in 108 samples: {largestError:F3} degrees");
            }
            finally { Object.Destroy(host); }
            yield return null;
        }
    }
}
