# RippleLoop 高速效果逆向资料（飞行效果设计输入）

> 来源：Steam《RippleLoop Demo》v0.2.0（Godot 4.5.2）。
> 已完整解包 + 反编译，93 个脚本 / 10975 行还原为可读 GDScript。
> 本目录是给《大飞企鹅》飞行效果（表现层）用的设计输入，**不含任何需要引入本项目的第三方代码**。

## 0. 一句话结论

这套游戏的"快"不是某个特效，而是 **同一个速度标量喂给 6 个不同时间常数的子系统**：
短记忆（0.13 s）的拖尾、长记忆（1.4 s）的尾流环、中记忆（0.3 s）的相机，
再加上"速度改颜色"和"背景视差"。抄它的结构，不要抄单个特效。

## 1. 资料在哪

| 路径 | 内容 |
|---|---|
| `C:\Users\ZYF\rl_re\src_out\` | 93 个还原脚本，目录结构与原工程一致（`scenes/`、`autoloads/`、`addons/`） |
| `C:\Users\ZYF\rl_re\deliverable\README.md` | 6 层机制拆解 + 公式 + 参数表 + 调优清单（Godot 视角） |
| `C:\Users\ZYF\rl_re\deliverable\speed_fx\` | 可运行的 Godot 实现（拖尾 / 环 / 相机 / 速度线 shader） |
| `docs/reference/rippleloop_src/` | 本目录：4 个关键脚本 + 2 个水面 shader 的原文副本 |
| `docs/reference/unity/SpeedFxReference.cs` | 上面的 Unity 6 移植版（独立可编译，参考用） |

## 2. 六层模型与实测数值

| 层 | 原作文件 | 关键参数 | 作用 |
|---|---|---|---|
| ① 主体 | `stone.gd:272` | `ANGLE_FACTOR=2`、`SPIN_RATE=0.15`、`SPIN_MAX_ANGULAR_VEL=24`、`scale.x 0.5..1` | 旋转只跟随速度方向的一半，像被拖着走 |
| ② 拖尾 | `stone.gd:345` | 8 个采样点；档位 `3/5/7/9/11/13 m/s`；过渡窗 `±0.3` | 逐点颜色 = 该点速度，头亮尾淡 |
| ③ 尾流环 | `slipstream_effect.gd` | 6 环 / `1.1 s` 周期 / 历史 `1.4 s` / 淡入 `500 px·s⁻¹`、淡出 `350` | 透视压扁椭圆 + 历史 Y 偏移 |
| ④ 相机 | `camera_controller.gd` | 速段 `1.5 / 4.0 / 6.5 m/s`；前瞻 `-300 / +300 px` | 低速看"来路"，高速看"去路" |
| ⑤ 水面 | `ripple_pass.gdshader` | 640×360 预渲染，8 条水带共享 | 像素吸附消抖动 + 近处视差全速滚动 |
| ⑥ 反馈 | `hud.gd:115`、`water_jet_effect.gd` | 抖动 `1 s / ±6 px / 47+31 Hz` | **屏幕不抖，只有 HUD 抖** |

单位换算：原作 `PIXELS_PER_METER = 100`，速度 = `|V| / 100`。

## 3. 三段关键实现（原文照抄，可直接对照阅读）

### 3.1 速度 → 渐变坐标（无硬切档位）

```gdscript
func _speed_to_gradient_t(speed_ms: float) -> float:
	var n := trail_speed_stops_ms.size()
	if speed_ms <= trail_speed_stops_ms[0]: return 0.0
	if speed_ms >= trail_speed_stops_ms[n-1]: return 1.0
	var half_w := trail_speed_blend_window_ms * 0.5
	for i in range(1, n):
		var threshold := trail_speed_stops_ms[i]
		if speed_ms <= threshold + half_w:
			if speed_ms >= threshold - half_w:
				var t_before := float(i-1) / float(n-1)
				var t_after := float(i) / float(n-1)
				return lerpf(t_before, t_after,
					smoothstep(threshold - half_w, threshold + half_w, speed_ms))
			return float(i-1) / float(n-1)
	return 1.0
```

要点：**档位是给"参数"用的，不是给"硬切"用的**。±0.3 m/s 的 smoothstep 窗口让颜色过渡肉眼无法定位切换点。

### 3.2 尾流环的长度与被"记忆"的轨迹

```gdscript
# 长度限速逼近：加速时长出来、减速时缩回去，都不是瞬移
if _visual_max_dist < target_max_dist:
	_visual_max_dist = minf(_visual_max_dist + 500.0 * delta, target_max_dist)
elif _visual_max_dist > target_max_dist:
	_visual_max_dist = maxf(_visual_max_dist - 350.0 * delta, 0.0)

# 每个环取"自己诞生那一刻"的 y → 石头起伏时环会跟着扭
var history_time := _time - (1.0 - t) * RING_PERIOD
var y_offset := (_sample_history_y(history_time) - stone_world_y) / VERTICAL_SQUASH * effective_spread
```

这条 `y_history` 是整套特效里最值钱的一招：**环的弯曲不是动画出来的，是从真实运动历史里读出来的**，所以永远对得上。

### 3.3 相机前瞻的三段速段

```gdscript
if v <= low_speed_threshold:      base_offset = max_lookbehind   # -300
elif v >= high_speed_threshold:   base_offset = max_lookahead    # +300
elif v < equilibrium_speed:       base_offset = lerp(-300, 0, t)
else:                             base_offset = lerp(0, +300, t)

_current_offset = lerpf(_current_offset, base_offset, 1.0 - exp(-offset_lerp_speed * delta))
```

`1 - exp(-k·dt)` 是帧率无关的指数插值，且永远追不上目标 → 镜头有重量。

## 4. 映射到《大飞企鹅》（Unity 6）

### 4.1 现有接口

- 规则层快照 `Qiefei.RunFrame` 已带 `Vx, Vy, Angle, Omega, Phase, Impact`（`Assets/Qiefei/Runtime/Contracts/Contracts.cs:33`），
  速度直接取 `Mathf.Sqrt(Vx*Vx + Vy*Vy)`，**不需要任何新的物理量**。
- 表现层已经按快照消费：`HeroPenguinVisual.Present(RunFrame f)`，其中已有 `"Air streaks"` 和 `"Impact sparks"` 两个可复用挂点。
- 声音已经由空速驱动（`WindSound.cs`），可作为"速度感强度"的第二参照。

### 4.2 硬约束（来自 AGENTS.md）

1. **规则层独占运动结果，表现与声音消费快照** → 所有飞行效果**只读** `RunFrame`，永不回写位置/速度。
2. 资源迁移要连带 `.meta`/GUID；新增表现脚本必须自包含，不引入第三方包。
3. 交付要能复现：给种子、给参数、给验收方法。

### 4.3 三个方案（建议按 A → C → B 落地）

#### 方案 A：滑翔拖尾 + 尾流环（首选，纯表现，零物理改动）

- 触发：`Phase == Flight`，强度 = `speed / topSpeed`（滑翔期顶速自己定，建议取当前 Demo 实测的最大空速）。
- 拖尾：`LineRenderer` 8 点，`colorGradient` 每帧重建（Unity `Gradient` 上限 8 个色键，刚好对齐原作）。
  宽度随速度 `1 → 1.5` 倍，另加一层 ×4 宽的半透明光晕（`glowAlpha ≈ 0.18`）。
- 尾流环：只在"接力连携 / 长距离滑翔"时开（原作是连携机制），长度 = `clamp(speed × 0.16, 60, 420)`，
  `spreadRatio = speed / topSpeed`，`anchorY` 用企鹅的 Y。
- 验收：种子 13 复现两次主动输入，肉眼可见"最高速时尾巴变白、变粗；松手减速时尾巴缩回"；
  规则层回放数据与改动前逐帧一致（把 `RunFrame` 序列导出来 diff）。

#### 方案 B：屏幕空间速度线（后处理 / 全屏 quad）

- 原作没有这一层，是从"冲刺提示"角度补的：`speed²` 驱动的径向条纹（见 `C:\Users\ZYF\rl_re\deliverable\speed_fx\speed_streaks.gdshader`，逻辑可直接翻译成 Unity shader graph 或 HLSL）。
- 只在 `speed > 0.8 × top` 时开启，避免全程脏屏。
- 验收：满速帧截图里条纹只在画面外圈、中心留白不挡角色。

#### 方案 C：相机前瞻 + 速度变焦 + trauma² 震动

- 横版：前瞻沿 X；企鹅高速时镜头前压，低速时压后（原作 -300/+300 px 换成世界单位，按当前镜头正交尺寸等比换算）。
- 变焦：满速时 `orthographicSize` 收 8%（视野变大 = 主观更快），不要超过 12%，否则角色变小失真。
- 震动：**只给撞击（`f.Impact`）和接力失败**，用 `trauma²` + Perlin 噪声；**不要给常规加速**（原作也是抖 HUD 不抖镜头）。
- 验收：连续 3 次滑翔无累积漂移；撞击帧 `trauma=0.4` 衰减 0.3 s 内归零。

### 4.4 建议参数起步值（世界单位按 1 单位 = 1 米换算）

| 参数 | 起步值 | 备注 |
|---|---|---|
| 拖尾点数 | 8 | 与 Unity Gradient 色键上限一致 |
| 拖尾宽度 | 0.05 m（头部） | 光晕层 ×4 |
| 速度档位 | 顶速的 25/45/65/85/100 % | 少于 6 档也可 |
| 环数量 / 周期 | 6 / 1.1 s | 环太多会糊 |
| 环历史 | 1.4 s | 与滑翔周期同量级 |
| 前瞻 | 镜头宽度的 ±12% | 原作 ±300px ≈ 半屏的 94%，横版要收着用 |
| 变焦 | 0~8% | 正交 `orthographicSize` 或透视 `fieldOfView` |
| 震动强度 | 0.15~0.2 m | `trauma` 平方后生效 |

## 5. 验收清单

- [ ] 满速时拖尾是白的、粗的；低速时几乎看不见，但**不是突然消失**（限速淡出）
- [ ] 加速瞬间尾巴是"长出来"的，松开按键后是"缩回去"的
- [ ] 环的弯曲跟着企鹅真实上下轨迹走，不像是独立动画
- [ ] 高速时镜头前压，能提前看到落点；低速时能看见来路
- [ ] 屏幕本体不抖（除撞击），角色与 HUD 才有反馈
- [ ] 规则层回放逐帧 diff 为空（表现层零副作用）
- [ ] 帧率：滑翔段在目标机型上不掉帧（拖尾 2 个 LineRenderer + 6 个环 ≈ 无感）

## 6. 参考实现

`docs/reference/unity/SpeedFxReference.cs` 里三个类可直接对照移植：

- `SpeedTrailFx`：双层 LineRenderer + 逐点速度着色（等价 `stone.gd._update_trail`）
- `SlipstreamRingsFx`：`maxDistance / spreadRatio / anchorY` 三个输入即可用（等价 `slipstream_effect.gd`）
- `SpeedCameraFx`：三段速段 + 变焦 + trauma 震动（等价 `camera_controller.gd` + `hud.gd` 抖动）

它们是**参考代码**，不接进 `Assets/Qiefei` 的运行时程序集；落地时按本项目命名与程序集边界重写。
