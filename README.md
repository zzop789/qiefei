# 大飞企鹅

3D 横版游戏《大飞企鹅》的 Unity 6 工程。Windows Demo 已实现从雪人击飞、空中调姿、动物接力到落地结算的可玩回合。

**设计研究 · 待试玩**　[特技与长颈鹿的取舍](docs/design/flight-rhythm.md) · [单文件审阅页](docs/design/大飞企鹅-飞行节奏与接力取舍审阅.html)　下载 HTML 后可离线观看原速接力、切换三条航线和六个释放角，另附 1,024 条赛道的试算与复核包。现行玩法和数值保持不变。

## 当前试玩 · 平飞、卷旗与触雪声

[单文件审阅与五组声音对比](docs/design/大飞企鹅-平飞与卷旗审阅.html) · [13.5 秒画面对照](docs/design/flag-flight/comparison.mp4) · [38.4 秒完整实录](docs/design/flag-flight/flight.mp4) · [调参与验证](docs/design/flag-flight.md) · [复测材料](docs/design/flag-flight/evidence.zip)

稳定滑翔时，主角按喙尖与尾部挂点校准画面倾角。场景旗放大到 1.5 米宽，过线卷到前方。风声和滑行声交叠，落地轻重随接触前的下降速度变化。齿轮里的 BGM 可以单独关闭。

[《冬日暖阳》新版试听](docs/design/winter-sun/music.mp3) · [配乐复测材料](docs/design/winter-sun/retune.zip)　持续低音从 220 Hz 降到 209 Hz，该频带的振幅降低约三分之一。琴音同步移调，仍为 128 秒循环。

**调卷旗**　进入「Qiefei → 数值工作台 → 节点旗、伙伴救援与冲刺」，点「定位地面旗、卷飞、气泡距离和旗面素材」。在「地面旗与卷飞」调宽度、卷飞时长、前移和扬起高度。平飞轻摆在「数值工作台 → 平飞摆幅」。

**调声音**　进入「Qiefei → 项目导航 → 定位场景中的飞行与声音参数」，在 WindSound 的「声层衔接」分别调风雪交叠、音高过渡、接触让位、暂停淡化和触雪响度。

![主角贴地掠过第一面节点旗，整面旗随气流向前卷起](docs/design/flag-flight/toss.png)

### 冬日暖阳

[离线山景对照与配乐试听](docs/design/大飞企鹅-冬日暖阳审阅.html) · [38.4 秒原声实机](docs/design/winter-sun/flight.mp4) · [13 秒同输入对照](docs/design/winter-sun/compare.mp4) · [单听配乐](docs/design/winter-sun/music.mp3) · [制作与验证记录](docs/design/winter-sun.md) · [复测材料](docs/design/winter-sun/evidence.zip)

远山改用柔和雪线、蓝灰背坡和暖色天光。右上角齿轮中的 **BGM** 单独控制背景音乐，默认 30%。点击这一行的喇叭可只留游戏音效。重新开局会接着播放，暂停时音乐也暂停。

![暖阳和薄雾下，企鹅沿雪山上空向前飞行](docs/design/winter-sun/after.png)

### 前方节点旗

[单文件审阅](docs/design/大飞企鹅-前方节点旗审阅.html) · [11.5 秒新旧对照](docs/design/node-cues/comparison.mp4) · [原速实机](docs/design/node-cues/flight.mp4) · [调参与测试记录](docs/design/node-cues.md) · [复测材料](docs/design/node-cues/evidence.zip)

左下「前方接力」标出 150 米内的节点旗，刻度下方仍显示动物。右侧小气泡提示离下一面旗还有几米，越近数字跳得越明显。到旗即收，首局也能看见。两处预告与实际旗子共用同一张旗面。

**改提示距离**　打开 **Qiefei → 数值工作台 → 节点旗、伙伴救援与冲刺**，点「定位地面旗、卷飞、气泡距离和旗面素材」。在检查器的「镜头与撞击反馈」里调「节点旗气泡 · 提前距离」，默认 150 米，填 0 可单独关掉气泡。数值工作台的「小地图和气泡 · 数字弹跳」同时控制两处数字。

![企鹅和长颈鹿之间的红旗，距企鹅还有 70 米](docs/design/node-cues/approach.png)

### 伙伴新造型

[单文件审阅与三维转台](docs/design/大飞企鹅-伙伴新造型审阅.html) · [六角色相对大小](docs/design/partners/cast.png) · [制作与接入说明](docs/design/partners.md) · [原速实机](docs/design/partners/flight.mp4) · [新旧接力同步近景](docs/design/partners/comparison.mp4) · [复测材料](docs/design/partners/evidence.zip)

[五位伙伴的造型定稿](docs/design/大飞企鹅-伙伴造型方向稿.html)已做成可编辑的三维模型。雪人抬眼握棒，野人跨步抱接，大象俯身卷鼻，长颈鹿弓颈探头，白眉接力企鹅收翼贴雪滑行。红围巾主角和雪坑中的伙伴保持原样。审阅页可对照原画、旋转模型、切换白模、逐帧看动作和原速接力。

![五位伙伴改版前后](docs/design/partners/pair.png)

### 节点旗与伙伴救援

[上一版规则审阅](docs/design/大飞企鹅-节点旗与伙伴救援审阅.html) · [六角色总览](docs/design/rescue-flags/cast.png) · [开发与调参记录](docs/design/rescue-flags.md) · [原速实机](docs/design/rescue-flags/flight.mp4) · [同种子新旧画面对照](docs/design/rescue-flags/comparison.mp4) · [复核数据](docs/design/rescue-flags/evidence.zip)

左上看速度和已通过的节点。每 500 米卷起一面旗，同级五面合成更高一级。右上小地图平时按原宽高的三分之一显示，接近上局停点时展开。飞过倒栽在雪坑的伙伴，救出它并获得一次 3–5 秒的全速冲刺。用减小的摆幅和自然尾流表现速度，整趟接力仍按最远实距结算。

- **马上试玩**　将 Windows 包完整解压，运行 `Qiefei.exe`。正常滑停后，下一局会在这个位置看到伙伴。也可直接双击 `500米救援试飞.cmd`，在第一面旗旁试救伙伴，关闭后保留正式记录。
- **调手感**　运行 Flight，打开 **Qiefei → 数值工作台 → 平飞摆幅**。左右摆幅默认 0.4，设 0 关闭附加摆动。切到 **节点旗、伙伴救援与冲刺** 可改间距、小地图和奖励。勾选「仅试跑时模拟伙伴位置」，用「同种子试跑草稿」与已发布值对照，确认后点「保存并发布」。
- **换旗面**　**Qiefei → 项目导航 → 替换节点旗面与救援标志** 可定位引用。地面、卷起、地图、仪表、接力尺和气泡共用同一组旗布贴图。
- **看动作**　**Qiefei → 角色动画 → 动作预览** 支持播放、循环、暂停和拖动。项目导航可分别定位主角、挥棒雪人、大象、长颈鹿、奔跑野人与接力企鹅的 Prefab、模型、状态机及控制脚本。

## 角色模板与标准企鹅

**发起 3D 美术需求**　打开[离线填空单](docs/design/大飞企鹅-3D美术需求单.html)，在“工程清单”核对当前绑定、候选和源文件。填写目标与验收画面，就能同时交付美术需求单和电脑操作 AI 提示词。导回返修意见生成下一版。[填写说明与空白模板](docs/design/art-brief.md)

**同步工程资源**　Unity 完成导入后自动检查并更新需求单。需要立即核对时，点 **Qiefei → 角色动画 → 同步美术需求单**。技术清单取自本次检出，视觉要求维护在[角色规范](docs/design/actor-template-standard.md)的“随需求单下发的制作要求”表。旧单保留，受影响的订单会提示复核。最新版离线包在 `Builds/大飞企鹅-3D美术需求单-离线包.zip`。

**校验后自动清理**　需求单工具会清理自己登记的临时文件。[保留名单](docs/design/art-brief/cleanup-keep.json)可直接编辑。清理范围、预览命令和独立检出的缓存处理见[维护说明](docs/design/art-brief.md#校验结束后保留什么)。

**换角色先看[角色模板规范与替换清单](docs/design/大飞企鹅-角色模板规范与替换清单.html)或[规范 Markdown](docs/design/actor-template-standard.md)。** 这里汇总六个角色的当前绑定、必需动作、可选挂点、换装与回退步骤，以及美术资源、控制脚本和测试入口。标准企鹅是额外的主角样例。

打开[美术资产模板与换装审阅](docs/design/大飞企鹅-美术资产模板与换装审阅.html)或[同版 Markdown](docs/design/actor-template-review.md)，查看实机对照、骨骼和验证结果。单独分享[离线三维预览](docs/design/大飞企鹅-标准企鹅三维预览.html)也可逐帧检查六段动作与挂点。

- **试用**　Unity 选择 **Qiefei → 项目导航 → 主角候选模板**，预览并绑定雪冠企鹅、标准企鹅或原版企鹅，重新进入 Play。正式目录使用[雪冠企鹅](Assets/Qiefei/Actors/HeroPenguin/Snowcap)与五个 Aurora 模板。六份当前的 [Blender 源文件](ArtSource) 可直接编辑。最新离线素材与代码摘录在 `Builds/大飞企鹅-角色模板资料.zip`。
- **美术**　[换装说明](docs/design/大飞企鹅-美术使用说明.html) · [Markdown](docs/design/actor-art-guide.md) · [Blender 源文件](ArtSource/Penguin/Penguin.blend) · [Unity 模板与 FBX](Assets/Qiefei/Actors/HeroPenguin/Standard) · [独立导入包](docs/design/actor-template/StandardPenguin.unitypackage)
- **程序**　[代码接入说明](docs/design/大飞企鹅-角色模板开发说明.html) · [Markdown](docs/design/actor-code-guide.md)。动作选择由表现层负责，模板保存映射与挂点，特殊控制组件按模型选配。

## 上版视觉参考

[雪痕追逐与全速冲刺](docs/design/snow-chase.md)与[原速审阅](docs/design/大飞企鹅-雪痕追逐与全速冲刺审阅.html)保留上版行为与测量。自然尾流的参考来自[最初的 HTML 预演](docs/design/大飞企鹅-雪痕追逐与全速冲刺演示.html)。地面印痕和掠雪声见[早期设计](docs/design/snow-track.md)及[实机审阅](docs/design/大飞企鹅-雪痕与掠雪声审阅.html)。

## 翻转特技

[独立审阅页](docs/design/大飞企鹅-翻转特技审阅.html) · [同版 Markdown](docs/design/stunt-stage-1.md) · [三段同种子对照](docs/design/stunts/comparison.mp4) · [连续一局与原声](docs/design/stunts/flight.mp4) · [验证包](docs/design/stunts/evidence.zip)

稳住姿态可以保住速度。主动前翻或后翻满一圈得到 100 分，最多存一次。空中按一下空格扑翼，滑行时按一下空格肚皮跳。也可以先不花，把积分带过接力。两种动作只改变竖直速度，成绩仍按最远实距计算。

打开 **Qiefei → 数值工作台 → 特技**，用草稿对比同一棒的五条路线，查看首位接力者和整局距离。离线审阅页可以拖动实机轨迹，按种子和翻转方向查询试跑，导出真人反馈。

## 动物间距与试玩配置

[动物间距离线预览](docs/design/大飞企鹅-动物间距审阅.html)与[规则和验证记录](docs/design/animal-spacing.md)保留 v3 改版样本。生成器只在第一只使用首只范围，之后全程均匀抽取间距，物种按权重独立抽取。仓库默认首只 52–71 米，后续 33–253 米，大象、奔跑野人、长颈鹿、接力企鹅的权重依次为 30、20、25、25。

本次两版 Windows 包沿用本地调参，首只 20–53 米，后续 53–153 米，权重依次为 30、10、15、45。[救援验证包](docs/design/rescue-flags/evidence.zip)中的 `Tuning/local.csv` 可复现实机配置。常规组每组 1,000 局自动输入，无历史目标时中位数为 1,898.03 米、38.09 秒，连续继承上局停点时为 2,563.94 米、44.84 秒。中位时长仍低于 120–180 秒的调参目标。

在 **Qiefei → 数值工作台 → 动物间距** 调节距离与权重，输入种子试排前六只。可用草稿批量试跑，保存并发布后下局读取。修改 [Balance.csv](Assets/Qiefei/Tuning/Balance.csv) 后在工作台重新载入并发布。

## 挥棒与速度变焦

以下影像和航程数据基于旧版动物布局，保留作镜头与击球手感的历史对照。打开[独立审阅页](docs/design/大飞企鹅-连续蓄力与触球审阅.html)或[同版 Markdown](docs/design/live-strike.md)。在同一条轨迹上看[开局与接力实录](docs/design/swing-camera/speed-flight.mp4)和[新旧镜头对照](docs/design/swing-camera/comparison.mp4)。离线页也可以自己试一棒、切换同一位置的近远景、标注帧号和导出反馈。[验证包](docs/design/swing-camera/evidence.zip)收录逐步运动、镜头记录、航程样本与复测脚本。历史数据见[透视变焦与万米飞行](docs/design/dolly-range.md)、[蓄力与变速镜头](docs/design/strike-speed.md)和[第二阶段试玩记录](docs/design/phase-2-review.md)。

- 基线版（纯净版）使用 `main`，搞笑增量版使用 `funny-incremental`。蓄力和起挥前保持待机取景，挥棒拉近，击飞加速时拉远，减速时收近。接力再抛同样响应速度。固定地平线与企鹅横向位置，旋转中心最高到屏幕 70%。
- **Qiefei → 数值工作台** 可调 **蓄力与击球**、**镜头点位**、**特技**、**动物间距**、**平飞摆幅** 和 **节点旗、伙伴救援与冲刺**。改草稿后可试算三次离棒或批量试跑航程。**Qiefei → 航程试跑** 可以直接对发布值跑 100、500 或 1,000 局，导出 CSV。脚本试跑结果和真人试玩记录分开评估。
- **Qiefei → 项目导航 → 调节拖尾、自然气流与镜头** 可调挥棒特写、退出时长、低速放大和前后景透视强度。**Qiefei → 飞行遥测** 可观察开局计时、连线角、离棒角、空速、镜头倍率、可见宽度、视场角与机距。早期[拖尾回放](docs/design/flight-wake.html)和[验收记录](docs/design/flight-wake.md)保留作历史对照。
- 飞行时左下预览前方 150 米。在准备、暂停或结算界面点击种子条可锁住赛道。结算页显示最近十局随机赛道的距离与时长中位数，挥空计零，练习和中途重开不计。搞笑版用 F8 独立切换漫画音效。

## 第一阶段工程结构（已通过）

- [第一阶段审阅稿（单文件 HTML）](docs/design/大飞企鹅-第一阶段结构审阅.html) 与[同版 Markdown](docs/design/phase-1-structure.md) 列出可操作的工程入口、两个阶段的边界、回放证据和第二阶段逐步验收目标。
- 第一阶段交付对应提交 `c4e2bed`。打开 Unity 菜单 **Qiefei → 项目导航**，可直接定位场景的九项飞行参数、风声组件、七个运行模块和六种角色。**Qiefei → Validate Demo** 可以检查场景与资产引用。
- [试玩后的系统改版设计](docs/design/demo-systems-revision.md) 及其[离线 HTML](docs/design/大飞企鹅-试玩改版审阅稿.html) 保存滑翔、动画、随机赛道、音效与数据导入的详细目标。[协作约定](AGENTS.md) 记录当前阶段、模块边界和交付要求。

## Windows Demo

- 两份本地交付包放在 `Builds/`，分别为 `大飞企鹅-平飞与卷旗-纯净版-Windows-x64.zip` 和 `大飞企鹅-平飞与卷旗-搞笑版-Windows-x64.zip`。完整解压后运行 `Qiefei.exe`。第一局正常滑停后，下一局可在该处救援伙伴。
- 按住空格或蓄力按钮开始计时，自行决定松手时机。松手让企鹅下落。实时力度和棒头连线角会继续变化，触球时才确定初速与方向。初击解锁后用 A / D 调姿或翻转，满分时按空格或点橙色按钮发动特技。Esc 暂停，R 重来。
- [早期 Demo 说明（HTML）](docs/demo/大飞企鹅-Demo试玩说明.html) 和[同版 Markdown](docs/demo/windows-demo.md)保留早期操作与构建记录。

## 分步开发计划

- [离线 HTML 开发计划](docs/design/大飞企鹅-分步开发计划.html) 按十个实现步骤审核架构边界、功能行为、测试输入与通过标准。
- [开发计划 Markdown](docs/design/development-plan.md) 保存同版正文，按用例号维护规则测试、场景测试、人工体验验收与回归记录。
- [开发能力与资产分工（离线 HTML）](docs/design/大飞企鹅-开发能力与资产分工.html) 和[同版 Markdown](docs/design/agent-capabilities.md) 对照十步计划，区分 Codex 可直接交付、需人工精校和需人工制作或引入的内容。

## 开发架构审核

- [离线 HTML 审核稿](docs/design/大飞企鹅-开发架构审核稿.html) 用于团队评审，末章列出四项待审核决定。
- [开发架构 Markdown](docs/design/development-architecture.md) 保存同版正文、技术选型依据、模块契约和验证用例。继续架构讨论时先读这份记录，修订后同步 HTML。

## 策划讨论稿

- [大飞企鹅策划讨论稿（单文件 HTML）](docs/design/大飞企鹅-策划讨论稿.html) 汇总玩法与声音设计，可离线打开、转发和打印。
- [击飞、滑翔与动物接力策划案](docs/design/game-design.md) 记录已确认的玩法、模块分工、镜头方案和待讨论的问题。
- [飞行风声与混音设计](docs/design/flight-audio.md) 记录翻滚、平稳飞行、加减速及动物接力时的声音表现与试听标准。

## 打开工程

1. 安装 Unity 6.4 Beta 编辑器 `6000.4.0b9`。
2. 克隆仓库，在 Unity Hub 的「项目」中选择「从磁盘添加」，选中包含 `Assets`、`Packages` 和 `ProjectSettings` 的仓库根目录。
3. 等待首次导入完成，打开 `Assets/Scenes/Flight.unity` 并按 Play。试玩场景使用通用渲染管线（URP）。

## 版本分支

| 分支 | 用途 |
| --- | --- |
| `main` | 基线版（纯净版），也是默认分支，承载基础玩法和共用资源。 |
| `funny-incremental` | 搞笑增量版，合入基线版的共用更新，并维护专属演出和素材。 |

关闭编辑器后，可以用 `git switch main` 或 `git switch funny-incremental` 切换版本。新增或移动 Unity 资源时，请一起提交对应的 `.meta` 文件，以保留场景和资源之间的引用。
