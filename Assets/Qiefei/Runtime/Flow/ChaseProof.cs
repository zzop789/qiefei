using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;

namespace Qiefei
{
    // Flow: 隔离播放器 -> 按键回放 -> 真实运动、投影、主总线和屏幕。看不到目标时录同输入对照。
    public sealed partial class PlayerProof
    {
        IEnumerator ExerciseChase(int limit)
        {
            Time.captureFramerate = 50;
            yield return null;
            if (!StartRecording()) yield break;
            var stage = game.GetComponent<ArcticStage>();
            var hud = game.GetComponent<FlightHud>();
            var args = Environment.GetCommandLineArgs();
            float stop = game.PreviousStop;
            int at = Array.IndexOf(args, "-qiefei-hold");
            int ticks = at >= 0 && at+1 < args.Length && int.TryParse(args[at+1],out int n) ? n : 52;
            int boosts = 0;
            var rows = new List<string> {
                "frame,time,phase,distance,target,percent10,hot,remainingOrLead,crossed,burstAge,active,glow,speed,bodyX,bodyY,tailX,tailY,pivotX,pivotY,horizon,field,zoom,duration,spent,reserved,held,mapScale,nodeCount,nodeRank,flags,pickupAge,partnerGap,partnerAlpha,spacing"
            };
            // 和成对输入对照使用相同的动态键盘回调，只送按键，不设置角色位置和速度。
            void Next()
            {
                if (InputState.currentUpdateType != InputUpdateType.Dynamic) return;
                var phase = game.Frame.Phase;
                if (phase == RunPhase.Ready || phase == RunPhase.Charging && steps.Count-1 < ticks) Keys(Key.Space);
                else Keys();
            }
            void Count(RunFrame f, RunEvent fact)
            {
                if (fact.Kind == EventKind.SnowBurst) boosts++;
            }
            var end = new WaitForEndOfFrame();
            game.Fact += Count;
            InputSystem.onBeforeUpdate += Next;
            try
            {
                for (int i=0; i<limit && !finished && !failed; i++)
                {
                    yield return end;
                    if (soundtrack != null) CaptureMedia();
                    // 画面证据对齐实际展示的帧，逐步运动原始值另记在 fixed-steps.csv。
                    var f = hud.DisplayedFrame;
                    var r = hud.Chase;
                    var body = stage.ChaseProjection;
                    var pose = stage.CameraPose;
                    float speed = Mathf.Sqrt(f.Vx*f.Vx + f.Vy*f.Vy);
                    var pivot = filmCamera.WorldToViewportPoint(new Vector3(f.X,f.Y,DollyLens.FlightPlaneZ));
                    var ice = filmCamera.WorldToViewportPoint(new Vector3(f.X,0,DollyLens.FlightPlaneZ));
                    rows.Add(FormattableString.Invariant(
                        $"{i},{f.Time:R},{f.Phase},{f.Distance:R},{r.Target:R},{r.Tenths},{r.Hot},{r.Metres},{r.Passed},{r.BurstAge:R},{r.Boosting},{r.Glow:R},{speed:R},{body.Body.x:R},{body.Body.y:R},{body.Trail.x:R},{body.Trail.y:R},{pivot.x:R},{pivot.y:R},{ice.y:R},{pose.Lens.FieldOfView:R},{pose.ZoomFraction:R},{f.Chase.Duration:R},{f.Chase.Elapsed(f.Time):R},{f.Chase.Remaining(f.Time):R},{f.Chase.Contacted},{r.MapSize:R},{hud.Nodes.Count},{hud.PickupRank},{hud.Nodes.Pennants},{hud.PickupAge:R},{stage.Snow.Remaining:R},{stage.Snow.Opacity:R},{hud.Nodes.Spacing:R}"));
                    if (i==0) Still("ready");
                    if (f.Phase==RunPhase.Charging && f.PhaseTime>.56f) Still("charging");
                    if (f.LaunchSpeed>0 && f.PhaseTime>.56f && f.Phase==RunPhase.Flight) Still("flying");
                    if (r.HasGoal && !r.Passed && r.Ratio>.80f) Still("pursuit");
                    if (!r.Passed && r.Ratio>=.90f) Still("expand");
                    if (r.HasGoal && !r.Passed && stage.Snow.Remaining>0 && stage.Snow.Remaining<9) Still("partner");
                    if (r.Hot) Still("countdown");
                    if (r.Hot && r.Metres<=13) Still("flag");
                    if (r.Boosting) Still("boost");
                    if (r.Boosting && r.BurstAge>.105f) Still("flash");
                    if (r.Boosting && r.BurstAge>.24f) Still("jet");
                    if (r.Boosting && r.BurstAge>.62f) Still("sustain");
                    if (r.Passed && r.BurstAge>1.62f) Still("lead");
                    if (r.Boosting && r.BurstAge>2) Still("reward-2s");
                    if (r.Passed && r.PassedFor>2.44f) Still("compact");
                    if (r.Passed && r.BurstAge>f.Chase.Duration+.44f) Still("after");
                    if (f.Distance>hud.Nodes.Spacing-9 && hud.Nodes.Count==0) Still("first-pole");
                    if (hud.Nodes.Count==1 && hud.PickupAge>=.105f) Still("first-flag");
                    if (hud.Nodes.Count==4 && f.Distance>hud.Nodes.Spacing*5-9) Still("fifth-pole");
                    if (hud.Nodes.Count==5 && hud.PickupAge>=.105f) Still("fifth-flag");
                }
            }
            finally
            {
                game.Fact -= Count;
                InputSystem.onBeforeUpdate -= Next;
                EndRecording();
                File.WriteAllLines(Path.Combine(directory,"chase.csv"),rows);
            }
            if (failed) yield break;
            if (!hit || chargedTicks != ticks || boosts != (stop>0 ? 1 : 0))
            {
                Fail($"Chase verification: hit={hit} held={chargedTicks} triggers={boosts}");
                yield break;
            }
            facts.Add(FormattableString.Invariant(
                $"PASS chase target={stop:R} triggers={boosts} frames={rows.Count-1} revision={game.Revision}"));
            SaveEvidence();
            Debug.Log("QIEFEI_CHASE_PASSED");
            Application.Quit(0);
        }
    }
}
