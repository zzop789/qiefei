// RippleLoop 高速效果 —— Unity 6 参考实现（独立可编译，不依赖本项目任何类型）
//
// 目的：把 Godot 版《RippleLoop》里"速度感"的三件事搬到 Unity：
//   1) SpeedTrailFx     —— 速度 → 逐点颜色/宽度 的双层拖尾（对应 stone.gd 的 _update_trail）
//   2) SlipstreamRingsFx—— 身后一串透视压扁、带历史轨迹的椭圆环（对应 slipstream_effect.gd）
//   3) SpeedCameraFx    —— 三段速段前瞻 + 速度变焦 + trauma² 震动（对应 camera_controller.gd + hud.gd 的抖动）
//
// 用法：把本文件放到 Assets 下即可编译；或按需把单个类拆出来。
// 约束：全部只读输入（位置/速度），不写任何运动状态 —— 与 AGENTS.md 第 3 条
//      "规则层独占运动结果，表现与声音消费快照" 一致。

using UnityEngine;

namespace QiefeiFx.Reference
{
    /// <summary>把速度映射成 0..1 的渐变坐标，档位之间用 smoothstep 平滑过渡。</summary>
    public static class SpeedRamp
    {
        // 原作用 3..13 m/s 分 6 档：灰蓝 → 青 → 紫 → 红 → 黄 → 白
        public static readonly float[] DefaultStops = { 3f, 5f, 7f, 9f, 11f, 13f };
        public static readonly Color[] DefaultColors =
        {
            new Color(0.484f, 0.513f, 0.620f, 0.784f),
            new Color(0.082f, 0.417f, 0.462f, 0.784f),
            new Color(0.559f, 0.186f, 0.600f, 0.784f),
            new Color(0.716f, 0.257f, 0.199f, 0.784f),
            new Color(0.860f, 0.631f, 0.138f, 0.784f),
            new Color(1.000f, 1.000f, 1.000f, 0.784f),
        };

        public static float ToT(float speedMs, float[] stops, float blendWindow = 0.6f)
        {
            int n = stops.Length;
            if (n < 2) return 0f;
            if (speedMs <= stops[0]) return 0f;
            if (speedMs >= stops[n - 1]) return 1f;
            float half = blendWindow * 0.5f;
            for (int i = 1; i < n; i++)
            {
                float th = stops[i];
                if (speedMs <= th + half)
                {
                    if (speedMs >= th - half)
                    {
                        float a = (i - 1) / (float)(n - 1);
                        float b = i / (float)(n - 1);
                        return Mathf.Lerp(a, b, SmoothStep(th - half, th + half, speedMs));
                    }
                    return (i - 1) / (float)(n - 1);
                }
            }
            return 1f;
        }

        public static float SmoothStep(float edge0, float edge1, float x)
        {
            float t = Mathf.Clamp01((x - edge0) / Mathf.Max(edge1 - edge0, 1e-5f));
            return t * t * (3f - 2f * t);
        }
    }

    /// <summary>双层 LineRenderer 拖尾：核心层 + 光晕层，逐点按"该点当时的速度"上色。</summary>
    [DisallowMultipleComponent]
    public sealed class SpeedTrailFx : MonoBehaviour
    {
        [Header("数据源")]
        public Transform target;
        [Tooltip("像素/米（决定速度单位）。1 单位 = 1 米时填 1")]
        public float pixelsPerMeter = 100f;
        [Tooltip("可选：外部直接给速度（米/秒）。留空则用位置差分")]
        public float speedMsOverride = -1f;

        [Header("采样")]
        [Range(2, 8)] public int points = 8;   // Godot Gradient 与 Unity Gradient 都限制 8 个色键

        [Header("速度 → 颜色")]
        public float[] speedStops = SpeedRamp.DefaultStops;
        public Color[] rampColors = SpeedRamp.DefaultColors;
        public float blendWindowMs = 0.6f;

        [Header("形状")]
        public float widthHead = 0.05f;
        [Range(0f, 1f)] public float widthTailRatio = 0f;
        public float widthFastMultiplier = 1.5f;
        public float glowWidthMultiplier = 4f;
        public float glowAlpha = 0.18f;
        public string sortingLayer = "Default";
        public int sortingOrder = 10;

        private LineRenderer _core, _glow;
        private readonly Vector3[] _pos = new Vector3[8];
        private readonly float[] _speeds = new float[8];
        private int _count;
        private Vector3 _lastPos;
        private bool _hasLast;

        private void Awake()
        {
            _core = MakeLine("Trail core", widthHead, Color.white);
            _glow = MakeLine("Trail glow", widthHead * glowWidthMultiplier, new Color(1f, 1f, 1f, glowAlpha));
        }

        private LineRenderer MakeLine(string name, float width, Color tint)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            var lr = go.AddComponent<LineRenderer>();
            lr.useWorldSpace = true;
            lr.positionCount = 0;
            lr.widthMultiplier = width;
            lr.numCapVertices = 4;
            lr.numCornerVertices = 4;
            lr.alignment = LineAlignment.View;
            lr.textureMode = LineTextureMode.Stretch;
            lr.sortingLayerName = sortingLayer;
            lr.sortingOrder = sortingOrder;
            lr.material = new Material(Shader.Find("Sprites/Default"));
            lr.startColor = tint;
            lr.endColor = tint;
            lr.colorGradient = TwoKey(new Color(1f, 1f, 1f, 1f), new Color(1f, 1f, 1f, 0f));
            return lr;
        }

        private static Gradient TwoKey(Color head, Color tail)
        {
            var g = new Gradient();
            g.SetKeys(
                new[] { new GradientColorKey(head, 0f), new GradientColorKey(tail, 1f) },
                new[] { new GradientAlphaKey(head.a, 0f), new GradientAlphaKey(tail.a, 1f) });
            return g;
        }

        /// <summary>清空历史（重置回合时调用）。</summary>
        public void Reset()
        {
            _count = 0;
            _hasLast = false;
            if (_core) _core.positionCount = 0;
            if (_glow) _glow.positionCount = 0;
        }

        private float SampleSpeedMs()
        {
            if (speedMsOverride >= 0f) return speedMsOverride;
            if (!target) return 0f;
            var p = target.position;
            if (!_hasLast) { _hasLast = true; _lastPos = p; return 0f; }
            float dt = Mathf.Max(Time.deltaTime, 1e-4f);
            float d = Vector3.Distance(p, _lastPos) * pixelsPerMeter;
            _lastPos = p;
            return d / dt;
        }

        private void LateUpdate()
        {
            if (!target) return;
            float speed = SampleSpeedMs();

            // 滚动历史：0 号是头（最新）
            for (int i = Mathf.Min(_count, points - 1); i > 0; i--)
            {
                _pos[i] = _pos[i - 1];
                _speeds[i] = _speeds[i - 1];
            }
            _pos[0] = target.position;
            _speeds[0] = speed;
            _count = Mathf.Min(_count + 1, points);
            if (_count < 2) return;

            // 逐点颜色 = f(该点速度)，alpha = 头亮尾淡
            var colorKeys = new GradientColorKey[_count];
            var alphaKeys = new GradientAlphaKey[_count];
            for (int i = 0; i < _count; i++)
            {
                float t = i / (float)(_count - 1);
                Color c = SampleRamp(SpeedRamp.ToT(_speeds[i], speedStops, blendWindowMs));
                c.a *= 1f - t;
                colorKeys[i] = new GradientColorKey(new Color(c.r, c.g, c.b), t);
                alphaKeys[i] = new GradientAlphaKey(c.a, t);
            }
            var g = new Gradient();
            g.SetKeys(colorKeys, alphaKeys);

            float headT = SpeedRamp.ToT(_speeds[0], speedStops, blendWindowMs);
            float w = widthHead * Mathf.Lerp(1f, widthFastMultiplier, headT);

            Apply(_core, w, g, 1f);
            Apply(_glow, w * glowWidthMultiplier, g, glowAlpha);
        }

        private void Apply(LineRenderer lr, float width, Gradient g, float alphaMul)
        {
            lr.positionCount = _count;
            lr.SetPositions(_pos);
            lr.widthMultiplier = width;
            lr.colorGradient = g;
            var c = lr.startColor;
            c.a = alphaMul;
            lr.startColor = c;
            c = lr.endColor;
            c.a = alphaMul;
            lr.endColor = c;
        }

        private Color SampleRamp(float t)
        {
            int n = Mathf.Min(speedStops.Length, rampColors.Length);
            if (n == 0) return Color.white;
            if (n == 1) return rampColors[0];
            float f = Mathf.Clamp01(t) * (n - 1);
            int i0 = Mathf.FloorToInt(f);
            int i1 = Mathf.Min(i0 + 1, n - 1);
            return Color.Lerp(rampColors[i0], rampColors[i1], f - i0);
        }
    }

    /// <summary>尾流环：6 个透视压扁的椭圆，长度限速逼近，纵向偏移取历史轨迹。</summary>
    [DisallowMultipleComponent]
    public sealed class SlipstreamRingsFx : MonoBehaviour
    {
        [Header("输入（每帧由外部写）")]
        [Tooltip("整条尾流覆盖长度（世界单位）")]
        public float maxDistance = 0f;
        [Tooltip("0..1，环张开程度")]
        public float spreadRatio = 0f;
        [Tooltip("主体当前高度，用于轨迹采样")]
        public float anchorY = 0f;

        [Header("环")]
        public int ringCount = 6;
        public float ringPeriod = 1.1f;
        public Color ringColor = new Color(0.7f, 0.7f, 0.7f, 1f);
        public float ringPeakAlpha = 1f;
        public float lineWidth = 0.02f;
        public int segments = 16;

        [Header("形状")]
        [Range(0.05f, 1f)] public float maxRadiusRatio = 0.3f;
        [Range(0.05f, 1f)] public float perspectiveRatio = 0.3f;
        [Range(0.1f, 1f)] public float maxRingAspect = 0.7f;
        [Range(0f, 1f)] public float minSpreadRatio = 0.35f;
        public float distNearFactor = 0.6f;
        public float distFarFactor = 0.95f;

        [Header("淡入淡出 / 历史")]
        public float fadeInRate = 500f;
        public float fadeOutRate = 350f;
        public float historyDuration = 1.4f;
        public float verticalSquash = 2f;

        private float _time, _visualDist, _visualSpread;
        private readonly float[] _histT = new float[256];
        private readonly float[] _histY = new float[256];
        private int _histCount;
        private LineRenderer[] _rings;

        private void Awake()
        {
            _rings = new LineRenderer[Mathf.Max(ringCount, 1)];
            for (int i = 0; i < _rings.Length; i++)
            {
                var go = new GameObject("Ring " + i);
                go.transform.SetParent(transform, false);
                var lr = go.AddComponent<LineRenderer>();
                lr.useWorldSpace = true;
                lr.loop = true;
                lr.positionCount = 0;
                lr.widthMultiplier = lineWidth;
                lr.numCapVertices = 2;
                lr.sortingOrder = 9;
                lr.material = new Material(Shader.Find("Sprites/Default"));
                _rings[i] = lr;
            }
        }

        public void ResetFx()
        {
            _time = _visualDist = _visualSpread = 0f;
            _histCount = 0;
            foreach (var r in _rings) if (r) r.positionCount = 0;
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            _time += dt;

            // 历史缓冲（环形写入，超出 historyDuration 的丢掉）
            if (_histCount == _histT.Length)
            {
                System.Array.Copy(_histT, 1, _histT, 0, _histT.Length - 1);
                System.Array.Copy(_histY, 1, _histY, 0, _histY.Length - 1);
                _histCount--;
            }
            _histT[_histCount] = _time;
            _histY[_histCount] = anchorY;
            _histCount++;

            if (_visualDist < maxDistance)
                _visualDist = Mathf.Min(_visualDist + fadeInRate * dt, maxDistance);
            else if (_visualDist > maxDistance)
                _visualDist = Mathf.Max(_visualDist - fadeOutRate * dt, 0f);

            _visualSpread = Mathf.Lerp(_visualSpread, spreadRatio, Mathf.Min(8f * dt, 1f));

            Draw();
        }

        private void Draw()
        {
            if (_visualDist < 0.5f)
            {
                foreach (var r in _rings) if (r) r.positionCount = 0;
                return;
            }

            float spread = Mathf.Max(_visualSpread, minSpreadRatio);
            for (int i = 0; i < _rings.Length; i++)
            {
                var lr = _rings[i];
                float phase = ringCount > 0 ? i / (float)ringCount : 0f;
                float t = Mathf.Repeat(_time / ringPeriod + phase, 1f);
                float dist = _visualDist * (1f - t);

                float tSpread = (spread - minSpreadRatio) / Mathf.Max(1f - minSpreadRatio, 1e-4f);
                float distFactor = Mathf.Lerp(distNearFactor, distFarFactor, tSpread);
                float drawn = dist * distFactor * spread;
                float ry = Mathf.Min(dist * maxRadiusRatio, drawn * maxRingAspect);
                float rx = ry * perspectiveRatio;
                float histTime = _time - (1f - t) * ringPeriod;
                float yOff = (SampleHistoryY(histTime) - anchorY) / Mathf.Max(verticalSquash, 1e-3f) * spread;

                float alpha = SpeedRamp.SmoothStep(0f, 0.2f, t) * (1f - SpeedRamp.SmoothStep(0.6f, 1f, t));
                var c = ringColor;
                c.a = alpha * ringPeakAlpha;

                lr.positionCount = segments + 1;
                Vector3 center = transform.position + new Vector3(-drawn, yOff, 0f);
                for (int s = 0; s <= segments; s++)
                {
                    float ang = Mathf.PI * 2f * s / segments;
                    lr.SetPosition(s, center + new Vector3(Mathf.Cos(ang) * rx, Mathf.Sin(ang) * ry, 0f));
                }
                lr.startColor = c;
                lr.endColor = c;
            }
        }

        private float SampleHistoryY(float queryTime)
        {
            if (_histCount == 0) return anchorY;
            if (queryTime <= _histT[0]) return _histY[0];
            if (queryTime >= _histT[_histCount - 1]) return _histY[_histCount - 1];
            for (int i = 0; i < _histCount - 1; i++)
            {
                if (_histT[i] <= queryTime && _histT[i + 1] > queryTime)
                {
                    float k = (queryTime - _histT[i]) / Mathf.Max(_histT[i + 1] - _histT[i], 1e-5f);
                    return Mathf.Lerp(_histY[i], _histY[i + 1], k);
                }
            }
            return anchorY;
        }
    }

    /// <summary>速度相机：三段速段前瞻 + 速度变焦 + trauma² 噪声震动。</summary>
    [DisallowMultipleComponent]
    public sealed class SpeedCameraFx : MonoBehaviour
    {
        public Transform target;
        public Camera cam;

        [Header("速段（米/秒）")]
        public float lowSpeed = 1.5f;
        public float equilibriumSpeed = 4f;
        public float highSpeed = 6.5f;

        [Header("前瞻（世界单位）")]
        public float maxLookahead = 3.0f;
        public float maxLookbehind = -3.0f;
        public float offsetLerpSpeed = 1.5f;
        public float followLerpSpeed = 5f;

        [Header("变焦 / 震动")]
        [Range(0f, 0.3f)] public float zoomOutAtMax = 0.08f;
        public float shakeDecay = 2.5f;
        public float shakeStrength = 0.18f;
        public float shakeFrequency = 28f;

        private float _offset, _trauma, _time, _baseSize;
        private bool _ortho;

        private void Awake()
        {
            if (!cam) cam = Camera.main;
            if (cam)
            {
                _ortho = cam.orthographic;
                _baseSize = _ortho ? cam.orthographicSize : cam.fieldOfView;
            }
        }

        public void AddTrauma(float amount) => _trauma = Mathf.Clamp01(_trauma + amount);

        /// <summary>由外部传入当前速度（米/秒）；不传则用位置差分。</summary>
        public float speedMs;

        private void LateUpdate()
        {
            if (!target || !cam) return;
            _time += Time.deltaTime;

            float v = speedMs;
            float baseOffset;
            if (v <= lowSpeed) baseOffset = maxLookbehind;
            else if (v >= highSpeed) baseOffset = maxLookahead;
            else if (v < equilibriumSpeed)
                baseOffset = Mathf.Lerp(maxLookbehind, 0f, (v - lowSpeed) / Mathf.Max(equilibriumSpeed - lowSpeed, 1e-4f));
            else
                baseOffset = Mathf.Lerp(0f, maxLookahead, (v - equilibriumSpeed) / Mathf.Max(highSpeed - equilibriumSpeed, 1e-4f));

            _offset = Mathf.Lerp(_offset, baseOffset, 1f - Mathf.Exp(-offsetLerpSpeed * Time.deltaTime));
            float desiredX = target.position.x + _offset;
            float x = Mathf.Lerp(cam.transform.position.x, desiredX, 1f - Mathf.Exp(-followLerpSpeed * Time.deltaTime));

            // 速度变焦
            float speedT = Mathf.Clamp01((v - equilibriumSpeed) / Mathf.Max(highSpeed - equilibriumSpeed, 1e-4f));
            float sizeTarget = _baseSize * (1f - zoomOutAtMax * speedT);
            if (_ortho) cam.orthographicSize = Mathf.Lerp(cam.orthographicSize, sizeTarget, 1f - Mathf.Exp(-4f * Time.deltaTime));
            else cam.fieldOfView = Mathf.Lerp(cam.fieldOfView, sizeTarget, 1f - Mathf.Exp(-4f * Time.deltaTime));

            // trauma² 震动：噪声不是正弦，才像手持/撞击
            _trauma = Mathf.Max(_trauma - shakeDecay * Time.deltaTime, 0f);
            float amp = shakeStrength * _trauma * _trauma;
            float ox = amp > 1e-3f ? (Mathf.PerlinNoise(_time * shakeFrequency, 0.37f) * 2f - 1f) * amp : 0f;
            float oy = amp > 1e-3f ? (Mathf.PerlinNoise(0.71f, _time * shakeFrequency) * 2f - 1f) * amp : 0f;

            cam.transform.position = new Vector3(x + ox, cam.transform.position.y + oy, cam.transform.position.z);
        }
    }
}
