# 大飞企鹅 · 角色模板规范与替换清单

**第 3 版 · 雪冠企鹅与接力伙伴 · 随本工程的 Unity 资源自动同步**

换外观时保留角色 ID 和玩法规则。把模型、动画映射、挂点和专用控制组件装在外层 Prefab 中，验过候选后只改角色目录中的一个引用。

**看当前资源，请以第 1 节的工程清单为准。** 导入新模型不会替换现有角色。第 5 节保留历次验收的时间和范围。

![标准企鹅平飞姿势，红围巾版本是可选样例](actor-template/glide.png)

## 1. 选角色，查动作

正式目录是 [QiefeiActors.asset](../../Assets/Qiefei/Runtime/Content/Resources/QiefeiActors.asset)。下表由 Unity 读取已保存的目录和模板生成。核对工程版别再制作。分支、独立试装和本地未提交资源都可能造成差异。

<!-- BEGIN UNITY INVENTORY -->

**Unity 6000.4.0b9 · 清单 `cfd88c64b0dc`**　6 个正式角色，31 个必需动作槽，13 个模板。未绑定 7 个，其中待修 0 个。

| 角色与 ID | 当前绑定 | 动画模式需要的动作 | 当前模式、控制及已设挂点 |
| --- | --- | --- | --- |
| 主角企鹅 `HeroPenguin` | [HeroPenguin.prefab](../../Assets/Qiefei/Actors/HeroPenguin/Snowcap/HeroPenguin.prefab) | `Drop`、`Impact`、`Tumble`、`Glide`、`Caught`、`Slide` | Controller · SnowcapWings · bodyOrigin、grip、trail、beak、back、foot |
| 挥棒雪人 `SnowBatter` | [SnowBatter.prefab](../../Assets/Qiefei/Actors/SnowBatter/Aurora/SnowBatter.prefab) | `Idle`、`Charge`、`Swing`、`Miss`、`Recover` | Controller · ClubPose · grip |
| 大象 `Elephant` | [Elephant.prefab](../../Assets/Qiefei/Actors/Elephant/Aurora/Elephant.prefab) | `Idle`、`Catch`、`Hold`、`Release`、`Recover` | Controller · GripCurvePose、ElephantLiftPose · grip |
| 长颈鹿 `Giraffe` | [Giraffe.prefab](../../Assets/Qiefei/Actors/Giraffe/Aurora/Giraffe.prefab) | `Idle`、`Catch`、`Hold`、`Release`、`Recover` | Controller · GripCurvePose · grip、beak |
| 奔跑野人 `Runner` | [Runner.prefab](../../Assets/Qiefei/Actors/Runner/Aurora/Runner.prefab) | `Idle`、`Catch`、`Hold`、`Release`、`Recover` | Controller · GripCurvePose、RunnerCarryPose · grip |
| 接力企鹅 `RelayPenguin` | [RelayPenguin.prefab](../../Assets/Qiefei/Actors/RelayPenguin/Aurora/RelayPenguin.prefab) | `Idle`、`Catch`、`Hold`、`Release`、`Recover` | Controller · grip、back |

**未绑定模板**　以下资源不改变游戏里的角色。校验只覆盖模板技术条件，视觉效果需另行验收。

- [Elephant.prefab](../../Assets/Qiefei/Actors/Elephant/Elephant.prefab)　Elephant · 候选 · Controller · 模板校验通过
- [Giraffe.prefab](../../Assets/Qiefei/Actors/Giraffe/Giraffe.prefab)　Giraffe · 候选 · Controller · 模板校验通过
- [HeroPenguin.prefab](../../Assets/Qiefei/Actors/HeroPenguin/HeroPenguin.prefab)　HeroPenguin · 候选 · Controller · 模板校验通过
- [StandardPenguin.prefab](../../Assets/Qiefei/Actors/HeroPenguin/Standard/StandardPenguin.prefab)　HeroPenguin · 样例 · Clips · 模板校验通过
- [RelayPenguin.prefab](../../Assets/Qiefei/Actors/RelayPenguin/RelayPenguin.prefab)　RelayPenguin · 候选 · Controller · 模板校验通过
- [Runner.prefab](../../Assets/Qiefei/Actors/Runner/Runner.prefab)　Runner · 候选 · Controller · 模板校验通过
- [SnowBatter.prefab](../../Assets/Qiefei/Actors/SnowBatter/SnowBatter.prefab)　SnowBatter · 候选 · Controller · 模板校验通过

<!-- END UNITY INVENTORY -->

**动作观感参考**　原版主角头朝下入场，受击后回弹。看翻滚轴、平飞轮廓、尾迹和落地。雪人用 `Aim` 对齐挥棒方向。核对蓄力、实际命中和挥空收势，保持玩家自行判断松手时机。

大象在 `Hold → Coil` 时用 `TwoLinks` 控制象鼻。长颈鹿在 `Hold → Sweep` 时用 `Neck` 控制颈部。野人用 `Idle → Run`、`Hold → Carry` 表现奔跑与抱持。接力企鹅在 `Hold → Stack` 时核对上下两只的腹背贴合。接人的一方用 `Catch`，主角被接住用 `Caught`。模型可有自己的骨名、状态名和片段名。

**红围巾样例**　标准企鹅复用 `HeroPenguin`，以 `Clips` 方式提供参考。完整的当前动作名、层索引、实际挂点路径与候选模型可在[美术需求单](大飞企鹅-3D美术需求单.html)的“工程清单”查看。原版动作参考图和过往测试截图保留采集时的外观。

## 2. 分清必需项和可选项

### Unity 会拦截的错误

| 检查对象 | 通过条件 |
| --- | --- |
| 正式目录与模板根 | 六个 ID 各有一个有效引用。Prefab 根已激活且有 `ActorArtTemplate`。制作时选定目标角色，已填的 `role` 必须和目录 ID 一致。底层校验兼容空角色字段。 |
| 网格、材质与蒙皮 | 至少有一组启用且层级激活的有效网格。支持 `MeshFilter + MeshRenderer` 和 `SkinnedMeshRenderer`。子网格有足够的材质槽，槽内有材质。蒙皮骨骼与绑定数量匹配，显式骨骼引用在模板内。优化导入的内置骨架有单独兼容处理。 |
| 层级引用 | 已填的模型根、Animator 和挂点均在模板内。根上的可选 `ActorPoseDriver` 通过自身骨架检查。 |
| `Static` 静态模式 | 满足上面的公共要求即可，不依赖 Animator 和动作映射。适合先看模型比例。 |
| `Clips` 与 `Controller` 共用 | 指定一个启用且层级激活的 Animator，关闭 `Apply Root Motion`。表内动作行有效、动作键不重复，覆盖该角色的全部必需槽。 |
| `Clips` 片段模式 | 每行绑定一个有效的非 Legacy 片段。无需 Animator Controller。 |
| `Controller` 状态机模式 | 控制器有效，层索引匹配，选择有 Motion 的完整状态路径，例如 `Flight.Air.Soar`。同步层选源图层。若填动作参数，控制器中要有同名 Int 参数。 |

### 制作和验收时还要检查

- 主角平飞时喙朝本地 `+X`，背朝 `+Y`，`-Z` 靠近镜头。按米校准比例，在子模型上修正朝向和缩放。外层交给游戏摆位。预览会自动取景，真实大小回场景看。
- 动画负责相对动作和形变。游戏按动作进度采样，额外的动画播放器会停用。不要用动画事件、根运动或控制脚本决定命中、接力、计分或飞行轨迹。
- Generic 曲线路径全未匹配会发出警告，仍可能通过检查。逐段看模型是否真在动，特别检查受击复原、遮挡和穿插。静态模板通过校验只说明它能装入。
- 骨数、骨名、六个挂点名、FBX 格式、BlendShape 和特定状态机均无统一强制要求。标准企鹅用蒙皮骨骼实现形变。多段象鼻、串联 IK 或特殊表情可能需要独立适配。

### 随需求单下发的制作要求

维护人员可以在下表直接增减要求。用 `角色模板`、`独立资产`、`全部` 或具体角色 ID 限定范围，每行一条。同步后，美术同事和电脑操作 AI 会收到相同内容。视觉方向和人工验收意见仍由负责人决定。

<!-- BEGIN BRIEF RULES -->

| 范围 | 检查主题 | 制作要求 |
| --- | --- | --- |
| 角色模板 | 规则边界 | 保留角色 ID 和规则层。游戏负责整体位移、命中、接力和计分，旋转中心 70% 限高不变。不用动画事件或脚本改玩法。 |
| HeroPenguin | 侧视轮廓 | 分别核对受击、平飞和被接住时的头尾方向。用同一侧视角留图，方便对照。 |
| SnowBatter | 挥棒表现 | 只跟随实际挥棒与触球结果。松手后相位与力度继续变化，允许挥空。不得预定命中或用动作、画面和音效提示松手时机。 |
| 独立资产 | 安装面 | 交付时标出朝向、安装面和实际尺寸。只在独立预览中核对位置。 |

<!-- END BRIEF RULES -->

## 3. 设挂点和骨架

六个挂点均可选。可直接拖入模板内已有骨骼。Inspector 的 **按标准名补齐空挂点** 只填名称唯一的空栏，保留手工选择，跳过缺失和重名。运行时读取保存的引用。

| 字段 | 样例挂点与父节点 | 运行时用途和留空行为 |
| --- | --- | --- |
| `bodyOrigin` | `Root → SO_Origin` | 主角加载时记录躯干中心。留空用模板原点。躯干中心与规则旋转中心可以分开，70% 限高仍看规则旋转中心。 |
| `grip` | `Chest → SO_Grip` | 主角被抱住时提供随动画移动的三维目标。留空沿用规则中心的 XY。接力角色同名字段便于核对末端，单填它不会自动产生跟随。 |
| `trail` | `Tail → SO_Trail` | 主角尾迹起点。留空从规则旋转中心发出。 |
| `beak` | `Beak → SO_Beak` | 喙部附件预留。可留空。 |
| `back` | `Spine → SO_Back` | 背部附件预留。可留空。 |
| `foot` | `Foot.L → SO_Foot` | 脚底参考与附件预留。可留空。 |

### 本次六份 3D 角色模板

游戏使用 `Runtime/Content/Resources/QiefeiActors.asset` 的当前绑定。原版、标准企鹅和每个新模板可以单独切换。美术可在 `ArtSource/<角色 ID>/` 打开源文件，贴图都已打包。主角用 `Snowcap.blend`，其他五个角色用 `Aurora.blend`。在 Action Editor 中选动作，范围为第 1 至 31 帧，每秒 30 帧。关闭脚本执行也能直接编辑。

| 角色 | Unity 子目录与素材 | 模板控制和复查动作 |
| --- | --- | --- |
| 主角 | `Actors/HeroPenguin/Snowcap/`，独用 `Plumage.png` 和 `Satin.mat` | 红围巾主角有 9 根骨骼。鳍肢、脚掌交给 `SnowcapWings`。受击允许压缩，滑行保持躯干比例。查看平飞、翻滚、滑行和雪坑中的副本。 |
| 雪人 | `Actors/SnowBatter/Aurora/` | 雪人的视线朝上，深色手套握住同一支原木球棒。`ClubPose` 让棒尖沿实际挥棒弧线走。观察触球和挥空时棒头、手套与肩膀的关系。 |
| 大象 | `Actors/Elephant/Aurora/` | `ElephantLiftPose` 先以后脚为支撑抬身，`GripCurvePose` 再调整 17 节象鼻。低位卷起，中位避让脸部，高位托举后收鼻。 |
| 长颈鹿 | `Actors/Giraffe/Aurora/` | `GripCurvePose` 连接 11 节颈骨与独立头骨。侧面应能看见错开的四蹄、鬃毛和颈部曲线。接住时嘴衔企鹅后身，躯干站定。 |
| 野人 | `Actors/Runner/Aurora/` | `RunnerCarryPose` 控制跨步、起跳和远侧托手。`GripCurvePose` 控制近侧手臂。两臂各 7 节，分别检查低身抄起、高处接住、带行与放手。 |
| 接力企鹅 | `Actors/RelayPenguin/Aurora/` | 下方企鹅用白眉、细长喙和橙色脚蹼辨认，叠滑时近侧鳍肢沿腹部收起。主角保留红围巾。叠滑和恢复由动作片段演出，可用 `heldOffset` 调整下方企鹅的位置。 |

五位伙伴按 2026 年 12 月 27 日确认的造型稿建模。共用 `Runtime/Content/Aurora/` 下的 `Aurora.png`（4096 × 2048）、`Aurora.mat` 和 `AuroraSnowLight.shader`。复制到其他 Unity 6 URP 工程时，三项资源及各自的 `.meta` 要一起带上。材质面板可调雪地反光、主光强度、轮廓光颜色、强度与收窄程度。外部模板可单独选择合适的材质。

贴图重排时，五套 UV、FBX 和源文件内嵌图集要成套更新。修改前先确认是否要影响全部角色。只改一位时复制贴图和材质，在对应的外层 Prefab 上改蒙皮渲染器。模型、状态机和外层 Prefab 位于同一角色子目录。源文件以米为单位，FBX 使用 −Z Forward、Y Up，导出网格和骨架、所有动作，关闭叶骨、NLA 条带和关键帧简化。回到 Unity 核对侧视朝 +X、Generic 动画、禁用根运动及贴图引用。

### 代码如何适配新模型

1. 先在 `ActorArtTemplate` 填动作映射。单独的 FBX 动作只演身体姿势。片段预览不会生成飞行目标、挥棒命中或接力轨迹，必须再进 Play 核对。
2. 雪冠企鹅的 `SO_Origin` 在外层，`SO_Grip` 与 `SO_Back` 跟随躯干，`SO_Beak`、`SO_Foot`、`SO_Trail` 分别跟随头、近侧脚掌和尾部。在 Inspector 中按标准名补齐空挂点，已有手工指定的引用保持不变。
3. 需要追踪时，给外层增加可选的 `ActorPoseDriver`。动作采样后，先由 `PrepareContact` 摆放支撑身体的骨骼，再统一执行 `Apply(in ActorContact)` 对齐末端。两步均可读取模板坐标下的目标、起点、进度、抓取状态、扑翼量和放手过渡。`ApproachWeight` 与 `ApproachHeight` 供预备动作使用，擦肩而过时也会出现。只有 `Holding` 为真才允许抓取。雪坑中的副本另收 `ApplyRescue(clock, buried)`。用 `ResetPose` 清除上次回收前的缓存，`ValidateRig` 检查引用。动画按展示时钟采样，暂停时相同输入必须保留相同姿势。
4. `GripCurvePose` 适用于同一父节点下按根到末端排列的控制骨。两根贝塞尔控制柄和过渡弯曲值使用模板局部米。嘴部添加独立头骨和颈部连接点。手或鼻尖的挂点放在末节下面。`bindSkin` 可读回真正的绑定姿势，要求控制骨与共同父节点都在蒙皮中。留空时以实例初始姿势为准。`fullReach` 决定近处的收弯距离，`overheadHeights` 决定何时渐换到高位控制柄。`followTip` 让末节顺着曲线转向。普通父子串联骨骼可以自带适配脚本。替换时移除不匹配的组件。
5. 运行时不读取具体骨名。检查 `Qiefei → 项目导航` 中的模板、模型、状态机和控制脚本。用 `主角候选模板 → 雪冠企鹅` 可切回本次主角。保留的原版位于 `Actors/<角色 ID>/<角色 ID>.prefab`。

**标准企鹅参考骨架**　22 个节点含 14 个身体节点、2 个围巾节点和 6 个挂点。主链为 `Root → Pelvis → Spine → Chest → Neck → Head → Beak`。胸部挂鳍肢和围巾，骨盆挂双脚与尾巴。样例 FBX 导入后朝 `-X`，现成模板已将子模型绕 Y 轴转 180° 并指定 `Frost.mat`。直接使用时无需再转。

**外观校正**　`offset` 调整整体外观，`heldOffset` 用于下方接力企鹅的叠滑位置。需要末端跟随时在模板根选配 `ActorReachDriver`。`Pin` 支持嵌套末端，`pinSocket` 应在末端内。`Aim` 要求沿 `+X` 的直接子节点。`TwoLinks` 和 `Neck` 要两个独立的直接子节点及正的原始长度。其他骨架可实现 `ActorPoseDriver`，只消费表现目标。

## 4. 替换与回退

1. **记录现状。** 在 `Qiefei → 项目导航 → 角色模板与资源` 点对应的 **模板**，记下角色 ID、实际旧 Prefab 路径和版本。旧模板可能是团队自定义版本。保留旧文件及其依赖，移动 Unity 资产时连同原 `.meta` 一起移动。
2. **另建候选。** 在 Project 选中源模型或 Prefab 根资源，右键 `Qiefei → 从模型创建角色模板`。选角色和已有的 Assets 子目录，另取新文件名。先不勾 **创建后绑定到角色目录**。创建器默认 `Static`，外层引用源模型。已有模板可直接进入下一步。
3. **保存并预览。** 打开候选 Prefab，校准子模型，选动作模式，补齐动作与需要的挂点。保存后点 **检查模板** 和 **预览模板**。在 `Qiefei → 角色动画 → 动作预览` 中填 **临时模板** 看新版，清空看当前绑定。检查动作进度 0、0.5、1 及连续播放。此步骤不改目录。
4. **只切换目标角色。** 停止 Play，在候选根 Inspector 点 **绑定到角色目录**。只试现有两只主角时，可走 `Qiefei → 项目导航 → 主角候选模板 → 绑定为主角`。核对 `Assets/Qiefei/Runtime/Content/Resources/QiefeiActors.asset` 中只有目标条目改动，其余五个引用保持不变。
5. **重新进入游戏。** 执行 `Qiefei → 角色动画 → 检查角色资产` 和 `Qiefei → Validate Demo`。前者只查已绑定的六项，未绑定的候选要单独检查。打开 `Assets/Scenes/Flight.unity`，重新进入 Play 才会创建新实例。按住空格蓄力，松手让企鹅下落，触球后等待解锁，用 A / D 调姿，按 R 重试。
6. **回退。** 停止 Play，把第 1 步记录的旧 Prefab 重新绑定到同一 ID。再次检查目录、验证场景并重进 Play。若改写了共用模型或材质，仅换回引用不能还原文件内容，应按原版本恢复相应依赖。

**修改边界**　新外观使用原角色 ID。新增玩法角色、改变接力规则或重写计分要另做规则设计与测试。旧演示模型制作脚本只在编辑器中使用，日常替换无需重新生成原版。

## 5. 换装验收记录

每次替换记录角色 ID、旧模板与版本、候选路径、动作模式、验收人、结论及截图或问题。临时试装结束后记明是否已回退，方便下次复查。

- [ ] 已登记原绑定，候选及依赖可以独立保留，原版文件和 GUID 完整。
- [ ] 候选检查通过。按选定模式核对动作和挂点，记录静态占位或曲线警告。
- [ ] 正式切换只影响目标 ID，六个目录项及 Demo 校验通过。
- [ ] 已重进 Play，查看对应角色的接触、遮挡、形变和动作衔接。
- [ ] 已用相同种子、相同输入对照运动结果，另记真人观感。
- [ ] 已确认最终保留的模板。试装需恢复时已复查原绑定和实际画面。

**本次目录复核 · 2026-12-15**　在独立检出中用 Unity 分别检查基线版 `1e6e6b5` 与搞笑增量版 `a0b67ed` 的场景和正式目录。逐个校验 7 个 Prefab，在内存目录副本中试绑各自的实例、故意绑定到错误角色，再恢复原引用。两版各 7 组均通过，其他角色及正式目录保持不变。基线版另通过 75 项 EditMode 和 9 项 PlayMode 测试。造型和接触观感留给人工评审。

**已有实机基准 · 2026-12-14**　种子 13 解锁后 D 输入 4 个固定步，野人在 X = 48.265 米首次接住。输入 88 步则大象在 X = 28.975 米首次接住。种子 51 的四类接力回放最远 324.87 米。精确数值用于同输入回放，手按时长会有误差。看长颈鹿遮挡、围巾回弹和叠滑穿插仍需人工审阅。

## 6. 找文件和工具

### 美术交付与复查

| 要做的事 | 资料和位置 |
| --- | --- |
| 发起角色制作与返修 | [美术需求填空单](大飞企鹅-3D美术需求单.html) · [填写说明与空白模板](art-brief.md) · 同时生成美术需求和电脑操作 AI 提示词 |
| 看完整的制作步骤 | [美术使用说明](大飞企鹅-美术使用说明.html) · [美术 Markdown](actor-art-guide.md) |
| 看动画、骨架和挂点 | [离线三维预览](大飞企鹅-标准企鹅三维预览.html) · [Blender 源文件](../../ArtSource/Penguin/Penguin.blend) |
| 取 Unity 样例 | [模板](../../Assets/Qiefei/Actors/HeroPenguin/Standard/StandardPenguin.prefab) · [FBX](../../Assets/Qiefei/Actors/HeroPenguin/Standard/Penguin.fbx) · [材质](../../Assets/Qiefei/Actors/HeroPenguin/Standard/Frost.mat) · [贴图](../../Assets/Qiefei/Actors/HeroPenguin/Standard/Frost.png) · [独立导入包](actor-template/StandardPenguin.unitypackage) |
| 接代码和自定义控制 | [角色模板开发说明](大飞企鹅-角色模板开发说明.html) · [开发 Markdown](actor-code-guide.md) |
| 看双版实机对照 | [换装审阅](大飞企鹅-美术资产模板与换装审阅.html) · [审阅 Markdown](actor-template-review.md) · [搞笑版记录](actor-template/funny-check.txt) |
| 查原始证据 | [短按](actor-template/tap.csv) · [长按](actor-template/hold.csv) · [四类接力](actor-template/relays.csv) · [回放摘要](actor-template/comparison.csv) · [上次测试](actor-template/test-cases.csv) · [本次测试](actor-template/test-report-20261215.csv) · [本次模板检查](actor-template/role-audit.csv) |

工程已有样例，直接用 `Assets/Qiefei/Actors/HeroPenguin/Standard/` 即可。独立包面向空白 Unity 6 URP 工程，包含模板、模型、材质、贴图和配置脚本。游戏流程、动作调度和接力逻辑仍由本项目提供。

### 程序与验证入口

以下路径相对 `Assets/Qiefei/`。读取顺序为角色目录、模板、动作采样、可选接触校正。规则层独占运动结果。

| 职责 | 文件位置 |
| --- | --- |
| 目录与动作契约 | `Runtime/Content/` 下的 `GameAssets.cs`、`ActorPrefabCatalog.cs`、`Resources/QiefeiActors.asset` 和 `ActorArtTemplate.cs`。按角色查 `RequiredActions`。 |
| 创建、绑定与校验 | `Editor/` 下的 `ProjectNavigation.cs`、`ActorTemplateWindow.cs`、`ActorTemplateEditor.cs`、`ActorArtTemplateInspector.cs`、`ActorAssetBuilder.cs`、`DemoBuild.cs`。单项检查从 `ValidateTemplate` 进入。 |
| 预览与取景 | `Editor/ActorPreviewWindow.cs`、`Editor/ActorPreviewSkin.cs`。 |
| 实例与动画 | `View/ArcticStage.cs`、`View/ActorAnimator.cs`。主角与雪人分别在各自角色目录的 `Scripts/HeroPenguinVisual.cs`、`Scripts/SnowBatterVisual.cs`。 |
| 四类接力与可选控制 | `View/` 下的 `RelayActorPool.cs`、`RelayActorVisual.cs`、`ActorPoseDriver.cs`、`ActorReachDriver.cs`、`GripCurvePose.cs`。主角和雪人的 `Scripts/` 下分别有 `SnowcapWings.cs` 和 `ClubPose.cs`。 |
| 旧样例制作 | `Editor/` 下的 `DemoActorAuthoring.cs`、`ActorClipAuthoring.cs`、`DemoPaint.cs` 和各角色 `Scripts/Editor/` 下的制作脚本。 |
| 编辑器测试 | `Tests/EditMode/` 下的 `ActorAnimationTests.cs`、`ActorTemplateTests.cs`、`WinterArtTests.cs`。 |
| 运行测试 | `Tests/PlayMode/` 下的 `ActorPresentationTests.cs`、`ActorTemplatePresentationTests.cs`、`StandardPenguinTests.cs`、`WinterMotionTests.cs`、`FlightSceneTests.cs`。 |

**范围**　这份规范管理六种角色外观及其候选模板。场地、界面、声音和数值有各自的入口，如 `View/ArcticLandscape.cs`、`View/FlightHud.cs`、`Runtime/Audio/WindSound.cs` 和 `Tuning/Balance.csv`。公共材质、字体、镜头和尾迹配置位于 `Runtime/Content/Resources/QiefeiContent.asset`。这些内容不经过角色目录。Unity 的场景模板设置也不参与角色换装。

**后续维护**　使用工程对应版本的 Unity 打开工程，导入完成后会自动更新第 1 节中带标记的清单、同版 HTML、需求单和离线包。也可以点 **Qiefei → 角色动画 → 同步美术需求单**。当前工程检查结果见 [Unity 清单 JSON](actor-template/current-inventory.json)。上方 2026-12-15 的 CSV 保留原始审核结果。制作建议和人工视觉标准由负责人维护，修改自动区外的正文即可。

在仓库根目录执行 `py -3 -B docs/design/actor-template/sync_standard.py` 可只读检查工程指纹、清单和正文。`--write` 按最近一次通过 Unity 校验且与磁盘一致的记录重新生成。安装要求、故障处理与旧需求的复核方法见[填写说明](art-brief.md)。
