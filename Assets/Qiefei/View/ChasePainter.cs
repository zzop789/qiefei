using System;
using UnityEngine;

namespace Qiefei
{
    // Flow: 最远进度 -> 小地图局部坐标。旗与头像用相同的投影，越线时一定相遇。
    internal readonly struct ChaseRoute
    {
        internal readonly float Flag, Bird, Span;

        internal ChaseRoute(ChaseReading r)
        {
            if (!r.HasGoal)
            {
                // 一局尚无停点时只展示经过的轨迹，不编一个百分比或目标。
                Span = .45f;
                Flag = 468 + Mathf.Sin(r.Clock * .25f) * 36;
                Bird = 155;
                return;
            }
            float move = Mathf.SmoothStep(0, 1, r.PassedFor / 1.9f);
            float follow = Mathf.InverseLerp(.6f, 1f, r.Ratio);
            Span = Mathf.Max(.14f, 1f - .86f * follow);
            // 很短的上一局也要看得清越线。通过之后逐渐放宽比例尺，避免旗子每秒扫过几十屏。
            float distance = r.Ratio - 1f;
            if (r.Passed)
            {
                float ahead = distance * Mathf.Min(1, r.Target / 900f);
                distance = .45f * (1 - Mathf.Exp(-ahead/.45f));
            }
            float dx = distance * 352 / Span;
            Bird = 376 - move * .49f * 352 + Mathf.Min(0,dx);
            Flag = Bird - dx;
        }

        // Jump: ChaseIce.shader 的 TrailHeight 同步使用这一坐标曲线。
        internal float Y(float x)
        {
            float a = 1 + (x - Flag) * Span / 352;
            return 125 + 9.7f * Mathf.Sin(a * 12.7f + .7f) + 5.7f * Mathf.Sin(a * 23.48f - 1.2f) -
                5.5f * Mathf.Sin(a * 5.7f - 3);
        }
    }

    // 每个 HUD 拥有一个材质。静态图集与着色器由 GameAssets 管理，渲染不产生逐帧纹理或网格。
    internal sealed class ChasePainter : IDisposable
    {
        internal readonly Texture2D Sheet = GameAssets.ChaseArt;
        readonly Material material = new Material(GameAssets.ChaseIce) { hideFlags = HideFlags.HideAndDontSave };
        static readonly int Route = Shader.PropertyToID("_Route"), State = Shader.PropertyToID("_MapState"),
            Burst = Shader.PropertyToID("_Burst"), Bird = Shader.PropertyToID("_Bird"), Trail = Shader.PropertyToID("_Trail");

        // GUI 的左上角坐标统一转换为图集 UV，切片边缘留出半个像素避免双线性采到相邻图。
        internal void Icon(Rect at, float x, float y, float w, float h, Color tint)
        {
            if (Event.current.type != EventType.Repaint || at.width <= 0 || at.height <= 0 || tint.a <= 0) return;
            var uv = new Rect((x+.5f)/1024, 1-(y+h-.5f)/1024, (w-1)/1024, (h-1)/1024);
            var saved = GUI.color;
            GUI.color = tint;
            GUI.DrawTextureWithTexCoords(at, Sheet, uv, true);
            GUI.color = saved;
        }

        // 航线、扫光、虚实段在同一次绘制中完成。图集只提供静态山景。
        internal void Map(Rect padded, ChaseReading r, ChaseRoute route, ChaseTuning c)
        {
            float amount = r.Hot ? .67f + .22f * Mathf.Sin(9.1f * r.Clock) : r.Glow;
            if (c.SoftFlash > 0) amount *= .48f;
            material.SetVector(Route, new Vector4(route.Flag,route.Bird,route.Span,r.HasGoal ? 1 : 0));
            material.SetVector(State, new Vector4(r.Clock, r.Hot ? 1 : 0, r.Passed ? 1 : 0, amount));
            Graphics.DrawTexture(padded, Sheet, new Rect(0,0,1,1), 0, 0, 0, 0, Color.white, material, 0);
        }

        // Calls: FlightHud 在全部文字和按钮之前合成冰蓝尾流。只看真实的速度、模型位置和回合时钟。
        internal void Flight(RunFrame f, ChaseProjection anchor, ChaseReading r, ChaseTuning c)
        {
            float intensity = c.BurstIntensity * r.Glow;
            if (intensity < .004f || r.BurstAge < 0 || anchor.BodyUnit <= 0) return;
            float age = r.BurstAge, phase = (age - .113f) / .111f;
            float slope = Mathf.Clamp(-f.Vy / Mathf.Max(1, f.Vx), -.36f, .36f);
            material.SetVector(Burst, new Vector4(age, intensity, c.SoftFlash > 0 ? .46f : 1f, Mathf.Exp(-phase*phase)));
            material.SetVector(Bird, new Vector4(anchor.Body.x, 1-anchor.Body.y, anchor.BodyUnit,
                Screen.width / (float)Mathf.Max(1,Screen.height)));
            material.SetVector(Trail, new Vector4(anchor.Trail.x, 1-anchor.Trail.y, slope, 0));
            Graphics.DrawTexture(new Rect(0,0,Screen.width,Screen.height), Sheet, new Rect(0,0,1,1), 0, 0, 0, 0, Color.white, material, 1);
        }

        // HUD 退出场景时不销毁共享资源，只回收自己的运行时材质。
        public void Dispose()
        {
            if (!material) return;
            if (Application.isPlaying) UnityEngine.Object.Destroy(material);
            else UnityEngine.Object.DestroyImmediate(material);
        }
    }
}
