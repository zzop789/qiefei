# 实录与剪辑来源

三份输入均为作者在 Freesound 发布的 CC0 录音，允许修改、再分发和商用。这里只保留实际使用的素材区间。许可全文可查 [CC0 1.0](https://creativecommons.org/publicdomain/zero/1.0/)。

| 保留输入 | 作者与原录制 | 在工程中的用法 |
| --- | --- | --- |
| WinterWind-0-24s.flac | a23spyro 用 Sony Cybershot 录制的冬季窗边风，保留公开 HQ MP3 的开头 24 秒。 | 分别裁取不同时段，均衡与交叠，制作风底、稳飞、侧身掠风、加速、减速和地面摩擦的气流质地。地表声使用风录音拟制。 [Winter Wind.wav](https://freesound.org/people/a23spyro/sounds/329002/) |
| BambooSwing.flac | qubodup 使用 Zoom H2 实录的竹竿挥动，保留公开 HQ MP3 的完整 0.426 秒。 | 挥棒、挥空与释放使用不同速度、滤波和振幅。 [Whoosh](https://freesound.org/people/qubodup/sounds/60013/) |
| WoodKnocks.flac | Mediaman57 于 2005 年使用 Sony Mini-Disc 录制室内木门八次敲击，保留公开 HQ MP3 的完整 2.224 秒。 | 截取单次打击制作棒击、接住、结束、着地的轻触声，以及搞笑层的双击。 [Loud Knock On Door](https://freesound.org/people/Mediaman57/sounds/347144/) |

归档输入为从作者公开试听源解码的 44.1 kHz、16-bit 立体声 FLAC。工程不依赖网络。转换脚本采用 NumPy、SciPy 和 SoundFile，先混至单声道，重采样至 24 kHz，输出 16-bit PCM。循环声长 4 秒，以 0.25 秒等功率叠接处理循环边界。将来加入单独的雪、冰滑擦素材时可替换 Ground 槽。

触雪声 `Land.wav` 取 235 毫秒，将短木敲、竹竿擦风与三段冬风叠在一起，保留轻触的起音与松散的雪粉尾音。滑行声 `Ground.wav` 的冬风带通范围改为 430–4200 Hz。两者均为已有实录拟音，未新增外部录音。运行时根据触地前最后一帧的下降速度调整触雪响度，风声和滑行层交叠过渡。

掠雪声 `Skim.wav` 单独使用上述冬风从 5.6 秒开始的实录片段。保留 1,550–5,800 Hz，取 5.7 秒循环，另留 0.25 秒交叠。它按飞行高度和水平速度淡入，地表滑行仍使用 Ground。没有新增合成声。

在仓库根目录运行以下命令，从归档源重做十五条导入素材。

```powershell
py -3 docs/design/audio-v2/prepare_recordings.py
```

特技另用三条单次音效。在这十五条素材生成后运行 `py -3 docs/design/audio-v2/prepare_stunts.py`。满分提示 StuntReady 用两段加快的 Catch 木敲声，扑翼 WingFlap 交叠 Release 和 Swing 的竹竿掠风，肚皮跳 BellyHop 单独从木敲原录音还原之前的低敲声，再与 Release 接合。更换触雪声不会改动肚皮跳。它们走共享动作总线，搞笑版单独静音不影响这三条声音。

越过上局停点时的单次风声使用同一批冬季风录音。运行 `py -3 docs/design/audio-v2/prepare_snow_burst.py` 会从已有的 Rise、Air 和 Steady 取片段，改变播放速度并叠加短促起音和渐弱尾音，生成 `SnowBurst.wav`。它是 24 kHz、16 位、单声道的 0.60 秒拟音。动作总线播放一次，Rise 风层随实际推进结束或接力接触淡出。数值表中的 RushGain 同时调节这两处增量，不改变普通滑翔声。
