# 大飞企鹅 · 角色模板规范与替换清单

**第 1 版 · 2026-12-15 · Unity 6000.4.0b9 · 基线版与搞笑增量版共用**

换外观时保留角色 ID 和玩法规则。把模型、动画映射、挂点和专用控制组件装在外层 Prefab 中，验过候选后只改角色目录中的一个引用。

**6 个正式角色，7 个 Prefab，1 套独立源资产样例。** 当前主角仍用原版。红围巾标准企鹅可单独试用。其余五个角色都有可替换的 Unity 模板，尚未分别制作 Blender 源文件、FBX 和独立导入包。

![标准企鹅平飞姿势，红围巾版本是可选样例](actor-template/glide.png)

## 1. 选角色，查动作

正式目录是 [QiefeiActors.asset](../../Assets/Qiefei/Runtime/Content/Resources/QiefeiActors.asset)。下表给出仓库默认值。换装前请核对自己工程的实际绑定。模板位于 `Assets/Qiefei/Actors/<角色 ID>/`，原版的 `Model/`、`Animation/`、`Scripts/` 都在对应角色目录下。

| 角色与 ID | 默认模板 | 动画模式需要的动作 | 原版如何表现 · 人工看什么 |
| --- | --- | --- | --- |
| 主角企鹅 `HeroPenguin` | [HeroPenguin.prefab](../../Assets/Qiefei/Actors/HeroPenguin/HeroPenguin.prefab) | `Drop`、`Impact`、`Tumble`、`Glide`、`Caught`、`Slide` | 头朝下入场，受击后回弹。看翻滚轴、平飞轮廓、尾迹和落地。 |
| 挥棒雪人 `SnowBatter` | [SnowBatter.prefab](../../Assets/Qiefei/Actors/SnowBatter/SnowBatter.prefab) | `Idle`、`Charge`、`Swing`、`Miss`、`Recover` | `Aim` 对齐挥棒方向。看蓄力、命中时刻和挥空收势。 |
| 大象 `Elephant` | [Elephant.prefab](../../Assets/Qiefei/Actors/Elephant/Elephant.prefab) | `Idle`、`Catch`、`Hold`、`Release`、`Recover` | `Hold → Coil`，`TwoLinks` 控制象鼻。看卷住、斜甩和遮脸。 |
| 长颈鹿 `Giraffe` | [Giraffe.prefab](../../Assets/Qiefei/Actors/Giraffe/Giraffe.prefab) | `Idle`、`Catch`、`Hold`、`Release`、`Recover` | `Hold → Sweep`，`Neck` 控制颈部。看嘴部叼住和平甩时的穿插。 |
| 奔跑野人 `Runner` | [Runner.prefab](../../Assets/Qiefei/Actors/Runner/Runner.prefab) | `Idle`、`Catch`、`Hold`、`Release`、`Recover` | `Idle → Run`、`Hold → Carry`，`TwoLinks` 控制手臂。看抱跑时的掌心位置。 |
| 接力企鹅 `RelayPenguin` | [RelayPenguin.prefab](../../Assets/Qiefei/Actors/RelayPenguin/RelayPenguin.prefab) | `Idle`、`Catch`、`Hold`、`Release`、`Recover` | `Hold → Stack`。看上下两只一起滑时，腹部与背部能否贴合。 |

六个原版都用 `Controller`，共 31 个语义动作槽。接人的一方用 `Catch`，主角被接住用 `Caught`。动作槽规定用途，模型可有自己的骨名、状态名和片段名。

**第七个模板**　[StandardPenguin.prefab](../../Assets/Qiefei/Actors/HeroPenguin/Standard/StandardPenguin.prefab) 复用 `HeroPenguin`，使用 `Clips`。按表中主角的动作顺序，`FlightRig` 下六段片段依次为 `Dive`、`Rebound`、`Barrel`、`Cruise`、`Snug`、`Skim`。这套样例不会增加第七种玩法角色。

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

**标准企鹅参考骨架**　22 个节点含 14 个身体节点、2 个围巾节点和 6 个挂点。主链为 `Root → Pelvis → Spine → Chest → Neck → Head → Beak`。胸部挂鳍肢和围巾，骨盆挂双脚与尾巴。样例 FBX 导入后朝 `-X`，现成模板已将子模型绕 Y 轴转 180° 并指定 `Frost.mat`。直接使用时无需再转。

**外观校正**　`offset` 调整整体外观，`heldOffset` 用于下方接力企鹅的叠滑位置。需要末端跟随时在模板根选配 `ActorReachDriver`。`Pin` 支持嵌套末端，`pinSocket` 应在末端内。`Aim` 要求沿 `+X` 的直接子节点。`TwoLinks` 和 `Neck` 要两个独立的直接子节点及正的原始长度。其他骨架可实现 `ActorPoseDriver`，只消费表现目标。

## 4. 替换与回退

1. **记录现状。** 在 `Qiefei → 项目导航 → 角色模板与资源` 点对应的 **模板**，记下角色 ID、实际旧 Prefab 路径和版本。旧模板可能是团队自定义版本。保留旧文件及其依赖，移动 Unity 资产时连同原 `.meta` 一起移动。
2. **另建候选。** 在 Project 选中源模型或 Prefab 根资源，右键 `Qiefei → 从模型创建角色模板`。选角色和已有的 Assets 子目录，另取新文件名。先不勾 **创建后绑定到角色目录**。创建器默认 `Static`，外层引用源模型。已有模板可直接进入下一步。
3. **保存并预览。** 打开候选 Prefab，校准子模型，选动作模式，补齐动作与需要的挂点。保存后点 **检查模板** 和 **预览模板**。在 `Qiefei → 角色动画 → 动作预览` 中填 **临时模板** 看新版，清空看当前绑定。检查动作进度 0、0.5、1 及连续播放。此步骤不改目录。
4. **只切换目标角色。** 停止 Play，在候选根 Inspector 点 **绑定到角色目录**。只试现有两只主角时，可走 `Qiefei → 项目导航 → 主角候选模板 → 绑定为主角`。核对 `Assets/Qiefei/Runtime/Content/Resources/QiefeiActors.asset` 中只有目标条目改动，其余五个引用保持不变。
5. **重新进入游戏。** 执行 `Qiefei → 角色动画 → 检查角色资产` 和 `Qiefei → Validate Demo`。前者只查已绑定的六项，未绑定的候选要单独检查。打开 `Assets/Scenes/Flight.unity`，重新进入 Play 才会创建新实例。按住空格蓄力，松手挥棒，解锁后用 A / D 调姿，按 R 重试。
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
| 四类接力与可选控制 | `View/` 下的 `RelayActorPool.cs`、`RelayActorVisual.cs`、`ActorPoseDriver.cs`、`ActorReachDriver.cs`。 |
| 旧样例制作 | `Editor/` 下的 `DemoActorAuthoring.cs`、`ActorClipAuthoring.cs`、`DemoPaint.cs` 和各角色 `Scripts/Editor/` 下的制作脚本。 |
| 编辑器测试 | `Tests/EditMode/` 下的 `ActorAnimationTests.cs`、`ActorTemplateTests.cs`。 |
| 运行测试 | `Tests/PlayMode/` 下的 `ActorPresentationTests.cs`、`ActorTemplatePresentationTests.cs`、`StandardPenguinTests.cs`、`FlightSceneTests.cs`。 |

**范围**　这份规范管理六种角色外观及其候选模板。场地、界面、声音和数值有各自的入口，如 `View/ArcticLandscape.cs`、`View/FlightHud.cs`、`Runtime/Audio/WindSound.cs` 和 `Tuning/Balance.csv`。公共材质、字体、镜头和尾迹配置位于 `Runtime/Content/Resources/QiefeiContent.asset`。这些内容不经过角色目录。Unity 的场景模板设置也不参与角色换装。

**后续维护**　修改 `docs/design/actor-template-standard.md` 后，可在仓库根目录用 Python 3 和 Python-Markdown 3.7 运行 `py -3 docs/design/actor-template/sync_standard.py --write` 更新同版 HTML。省略 `--write` 只检查目录、清单、文件链接及正文同步情况。试装期间的目录差异只表示与清单快照不同。工具不会修改 Unity 资产，也不能代替 Unity 校验或人工审阅。
