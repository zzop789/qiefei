# 大飞企鹅 · 角色模板开发说明

**Unity 6000.4.0b9 ｜ 运行时、编辑器与回归测试 ｜ 2026-12-14**

替换模型时保留角色 ID，更新预制件里的动作映射、挂点和外观校正。只有现有片段无法对齐交互目标时，才需要为该套骨架编写一个可选的控制组件。

[查看美术使用说明](actor-art-guide.md) · [查看换装审阅](actor-template-review.md) · [打开标准企鹅三维预览](大飞企鹅-标准企鹅三维预览.html)

## 1. 从哪里改

下表路径均相对于 `Assets/Qiefei/`。运行入口是 `Runtime/Flow/DemoGame.cs`，角色载入集中于舞台初始化。

| 模块 | 入口 | 负责的工作 |
|---|---|---|
| Qiefei.Content | `Runtime/Content/GameAssets.cs`、`ActorPrefabCatalog.cs` | 载入 `Resources/QiefeiActors.asset`，以六个角色 ID 查模板 |
| Qiefei.Content | `Runtime/Content/ActorArtTemplate.cs` | 保存资源引用、角色语义、姿态偏移及动作表，无每帧更新 |
| Qiefei.View | `View/ArcticStage.cs`、`ActorAnimator.cs` | 注入目录、实例化、采样、停用额外动画播放器、释放播放图 |
| Qiefei.View | `Actors/HeroPenguin/Scripts/HeroPenguinVisual.cs`、`Actors/SnowBatter/Scripts/SnowBatterVisual.cs` | 主角回合姿态与挥棒时机，转发外观目标 |
| Qiefei.View | `View/RelayActorPool.cs`、`RelayActorVisual.cs` | 按赛道编号复用，四种接力共用同一组语义动作 |
| Qiefei.View | `View/ActorPoseDriver.cs`、`ActorReachDriver.cs` | 可选接触校正和自定义骨架控制接口 |
| Qiefei.Editor | `Editor/ActorTemplateEditor.cs`、`ActorArtTemplateInspector.cs`、`ActorAssetBuilder.cs` | 创建、配置、绑定、检查模板。预览和构建也走同一校验器 |
| Qiefei.Editor | `Editor/DemoActorAuthoring.cs`、`Actors/*/Scripts/Editor/` | 旧样例的制作与补建。子目录的 asmref 指向 Editor，运行时不编译这些网格配方 |

```text
DemoGame → RunFrame → ArcticStage → 主角 / 挥棒 / 通用接力表现
                              ↓
GameAssets.Actors → ActorPrefabCatalog → 实例上的 ActorArtTemplate
                              ↓
                   ActorAction + 归一化进度
                              ↓
             Controller / Clips / Static → 可选 ActorPoseDriver
                              ↓
                 蒙皮、接触末端、尾迹和挂件
```

**边界**　运动、判定、成绩和镜头上限由规则快照决定。表现从快照读取位置、速度、阶段和时间。不要把模型的骨骼、材质或动画事件回写到规则。模型内的脚本也不应控制游戏输入、相机或物理对象。

## 2. 替换一个模型

在 Unity 工程中，打开 **Qiefei → 项目导航 → 主角候选模板** 就能预览或切换主角。正式绑定只替换一个目录条目，已生成的舞台会保留当前实例，下次进入 Play 时从新目录创建。

需要自动化时，以下代码放入 `Qiefei.Editor` 的编辑器脚本。示例从原始 FBX **另建**一个静态模板，输出目录必须已存在。调用者决定何时把它绑定到正式目录。

```csharp
using UnityEditor;
using UnityEngine;
using Qiefei;

public static class NewHeroArt
{
    [MenuItem("Qiefei/示例/另建主角模板")]
    public static void Create()
    {
        const string folder = "Assets/Qiefei/Actors/HeroPenguin/Standard/";
        var source = AssetDatabase.LoadAssetAtPath<GameObject>(folder + "Penguin.fbx");
        var path = AssetDatabase.GenerateUniqueAssetPath(folder + "Alternative.prefab");
        var prefab = ActorTemplateEditor.CreateTemplate(source, "HeroPenguin", path);
        Selection.activeObject = prefab;
    }
}
```

1. 子模型仍引用源 FBX 或 Prefab。导入器禁用内嵌材质时，在外层覆盖子网格的材质。标准样例使用同目录的 `Frost.mat`。
2. 模板根承载配置，子模型负责单位和朝向。本项目从左向右飞，Unity 的局部 +X 指向喙尖，+Y 朝上。装配已有模型时，优先调整包装层内子模型的变换，保留原骨骼和动画路径。
3. 在 `ActorArtTemplate` 填好引用。可手选节点，或点击 **按标准名补齐空挂点**。对应 API 为 `ActorTemplateEditor.FillStandardSockets(template)`，只填唯一匹配的空槽，保留手工选择。保存预制件，再调用 `ActorAssetBuilder.ValidateTemplate("HeroPenguin", prefab)`。错误抛出 `InvalidOperationException`。Inspector 的绑定操作会先校验，并支持 Undo。
4. 对已具备材质的模型，可以传入第四参 `ActorPrefabCatalog bindTo` 在创建静态模板时同时完成绑定。任意同名输出均拒绝覆盖。不要把创建静态外壳误当成自动生成动作。

## 3. 在独立测试里注入目录

下例用于程序化创建的**新舞台**。主流程通常省略 `actors`，通过 `GameAssets.Actors` 读取正式配置。示例调用者负责销毁舞台与临时目录。

```csharp
using System;
using Qiefei;
using UnityEngine;

public static class ArtTrial
{
    public static ActorPrefabCatalog Initialize(ArcticStage stage, ICourse course,
        FlightSettings settings, GameObject candidate)
    {
        var roster = UnityEngine.Object.Instantiate(GameAssets.Actors);
        int i = Array.FindIndex(roster.actors, entry => entry.id == "HeroPenguin");
        roster.actors[i].prefab = candidate;
        stage.Initialize(course, settings, actors: roster);
        return roster;
    }
}
```

舞台只初始化一次。连续调用 `stage.Present(frame)` 回放快照，结束后用 `Object.Destroy` 销毁测试宿主和临时目录。资源需要在建舞台前载入。单纯修改目录不会给正在飞行或已入池的角色热换皮。

## 4. 动作采样的约定

| 模式 | 输入 | 需要注意 |
|---|---|---|
| Static | 可见网格和材质 | 忽略动作表，停用实例中的 Animator 和旧式 Animation，可先测试体量与朝向 |
| Clips | 子级或根 Animator，各动作一个非 Legacy 片段 | 手动 PlayableGraph，按快照进度采样。实例复用时保留图，销毁舞台时统一释放。片段路径相对于所选 Animator |
| Controller | Animator、层索引、含层名的完整路径，可选整型参数 | 支持子状态机与 Animator Override Controller。切换时关闭其余已映射非零层。同步层直接选用源层，避免过渡条件抢走采样姿态 |

- 游戏关闭 Root Motion 和动画事件，额外 Animator 与旧 Animation 在实例上停用。关掉 Root Motion 后也要复查片段是否仍在移动子模型。
- 主角按阶段取 `Drop / Impact / Tumble / Glide / Caught / Slide`。雪人取 `Idle / Charge / Swing / Miss / Recover`。接力角色取 `Idle / Catch / Hold / Release / Recover`。野人的待机槽可以映射奔跑动作。
- 接住后的前 20% 采样 Catch，后 80% 采样 Hold。离开后先用 0.18 秒 Release，再用 0.28 秒 Recover。视觉时间不决定抛出时刻。
- 旧样例里的 `Action`、`Coil`、`Sweep` 等值只存在于资源和示例制作代码里。模型没有指定 BlendShape、固定骨数、特定控制器参数或特定层级的要求。
- 片段曲线全部失配只给警告。Generic、Humanoid 和优化后的 Avatar 有不同的绑定机制。预览时请检查是否有真实形变，不能仅看动作名称。

## 5. 坐标与挂点

```text
Flight pivot                 规则中心，按快照角度旋转
└─ HeroPenguin placement     外观位移和受击反馈
   └─ 模板根                 ActorArtTemplate + 可选控制组件
      └─ 导入的模型           Animator、骨骼、渲染器和挂点
```

- 主角的局部位移等于 `offset - 休止躯干中心 - (PivotForward, PivotUp) + 受击偏移的局部量`。躯干中心只在创建时采一次，避免逐帧抵消骨骼动画。模型换装不会改变中心的 70% 限高。
- 主角配置 `trail` 后，飞行尾迹使用该点在舞台中的 XY。配置 `grip` 后，在 Held 阶段，接力动物的末端跟随主角采样后的抓取挂点。两者留空时均退回规则中心的 XY。喙、脚底、背部用于挂件和预览。挂点均不决定实际命中。
- 其他角色用 `offset` 相对地面锚点校正。叠滑时，接力企鹅在 0.13 秒内过渡至主角的水平位置并加上 `heldOffset`。个体体型差异放在外观层处理。

## 6. 为特定模型配控制代码

先尝试纯片段。需要动态触达游戏目标时，可把 `ActorReachDriver` 加到模板根并拖入控制节点。Pin 让末端移到目标，支持任意层级，选填 `pinSocket` 可让子挂点对齐目标。Aim 使独立道具绕指定支点对准目标。TwoLinks 用两个独立杆件连接肩部与末端，`heldBend` 让持有时的关节路径避开身体。Neck 连接头部与颈部。后三种按模板根下直接子物体、局部 +X 轴制作，不适合直接拉伸串联骨架。

如果骨架已有 IK，做一个适配器，把目标传给该骨架自己的控制器。下例将一个**独立的 IK 目标对象**在持有阶段放到目标位置，离开后还原其初始局部位置。把文件命名为 `MyGripTarget.cs` 放在对应角色的 `Scripts/` 目录，由 `Qiefei.View` 编译。把组件挂在模板根，拖入模板内部的目标节点。示例本身不包含 IK 求解器。

```csharp
using System;
using Qiefei;
using UnityEngine;

public sealed class MyGripTarget : ActorPoseDriver
{
    [SerializeField] Transform target;
    Vector3 home;
    void Awake() => home = target.localPosition;

    public override void Apply(in ActorContact contact)
    {
        if (contact.Holding)
            target.position = transform.TransformPoint(contact.Target);
        else
            ResetPose();
    }

    public override void ResetPose() => target.localPosition = home;

    public override void ValidateRig()
    {
        if (!target || target == transform || !target.IsChildOf(transform))
            throw new InvalidOperationException("请将 IK 目标绑定到模板内部子节点");
    }
}
```

- 控制器仅在模板根收集一次。每次显示快照时，先采样姿态，再调用启用的控制器。可以在同一帧多次采样，避免使用 `Time.deltaTime` 累加、随机漂移或依赖 Animator Event。
- `Target` 与 `Origin` 都已转到模板根局部坐标。雪人收到棒尖与棒轴，接力角色收到接触目标与赛道锚点，主角收到自己的旋转中心。接力时 `Holding` 表示本实例正在接球，`Progress` 是整个接力进度。主角和挥棒角色使用自身阶段进度。
- 回池时清理临时状态。实现有约束的骨架时，应明确约束求值的先后顺序，在暂停与重复采样下核对末端位置。预览窗展示片段与挂点，运行时接触约束要进实际场景验证。
- 给同一规则角色换外观不需要扩充 `AnimalKind`。新增具有不同判定或抛射规则的物种仍需新增规则、赛道配置、目录角色和测试。

## 7. 交付前复核

| 检查 | 入口 | 成功条件 |
|---|---|---|
| 快速预检 | Qiefei → 角色动画 → 检查角色资产 | 六角色唯一，引用、模型、材质、动画路径和控制节点有效 |
| 编辑器 | Test Runner → EditMode → Qiefei.Tests | 嵌套来源保留，错误配置可定位，目录只换目标槽 |
| 换装 | PlayMode → ActorTemplatePresentationTests | 改名分层控制器、子级 Animator、偏心与尾迹、池复用和静态替换正常 |
| 标准资产 | PlayMode → StandardPenguinTests | 六个独立导入片段真实变形，暂停无漂移，挂点方向正确 |
| 接力 | PlayMode → ActorPresentationTests | 原始示例末端对齐、密集演员和镜头外接力成立 |
| 打包 | Qiefei → Validate Demo / Build Windows Demo | 测试正式目录，验证模板不依赖 Editor 程序集 |

命令行运行时用独立检出。为两种外观分别构建播放器，为每种输入设置独立的输出目录。以下参数分别传给同一个 Windows 播放器，抓图时保持窗口可见。

```text
-qiefei-check Proof/tap    -qiefei-seed 13 -qiefei-aim tap
-qiefei-check Proof/hold   -qiefei-seed 13 -qiefei-aim hold
-qiefei-check Proof/relays -qiefei-seed 51 -qiefei-all-relays
```

核对 `player-check.txt` 中没有 FAIL，并查看实际 PNG。对比每次的 `fixed-steps.csv`，确认输入、角速度、位移、免重力状态和成绩未改变。具体本轮结果见[换装审阅](actor-template-review.md)。
