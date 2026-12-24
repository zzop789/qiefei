using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace Qiefei
{
    public sealed partial class PlayerProof
    {
        // Optional observer for the same live keyboard replay used by StuntProof. It never drives a pose.
        sealed class SnowCapture
        {
            readonly ArcticStage stage;
            readonly AudioSource skim;
            readonly List<string> rows = new List<string> {
                "time,phase,target,remaining,approach,passed,opacity,y,vx,vy,skimVolume"
            };

            internal SnowCapture(DemoGame game)
            {
                stage = game.GetComponent<ArcticStage>();
                foreach (var source in game.GetComponents<AudioSource>())
                    if (source.loop && source.clip && source.clip.name == "Skim") skim = source;
            }

            // Calls: read back the visible goal, actual source volume and committed motion after presentation.
            internal void Sample(PlayerProof proof, RunFrame f)
            {
                var g = stage.Snow;
                float gain = skim ? skim.volume : 0f;
                rows.Add(FormattableString.Invariant(
                    $"{f.Time:R},{f.Phase},{g.Target:R},{g.Remaining:R},{g.Approach:R},{g.Passed},{g.Opacity:R},{f.Y:R},{f.Vx:R},{f.Vy:R},{gain:R}"));
                if (g.Target <= 0) return;
                if (!g.Passed && g.Approach > .6f) proof.Still("snow-near");
                if (!g.Passed && g.Remaining < 11) proof.Still("snow-print");
                if (g.Passed && g.Opacity > 0) proof.Still("snow-passed");
                if (g.Passed && g.Opacity == 0) proof.Still("snow-cleared");
                if (f.Phase == RunPhase.Flight && f.Vy < 0 && gain > .07f) proof.Still("snow-skim");
            }

            internal void Save(string folder) => File.WriteAllLines(Path.Combine(folder, "snow.csv"), rows);
        }
    }
}
