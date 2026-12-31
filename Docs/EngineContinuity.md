# 实录发动机连续性修订（2026-12-31，第一轮历史）

**用户试听反馈及纠正后的当前交接见 [R2](EngineContinuity-R2.md)。** 第一轮实际桌面APP缺少 Preview 编译定义，且从NX工作树构建；以下为历史测量和当时的构建记录，不能据此继续使用不佳APP。该APP已按授权删除，原4.4.2保留。

## 现象和修复

Fit 和 Swift 轻负荷巡航出现规律性的高低起伏，初始录音表含每 8 个四冲程工作循环重复的音量及音色变化。在 4200 rpm 下每秒 35 个工作循环，35/8=4.375 Hz。两车的 CivicOff 收油层在低油门时参与混音，关路面/轮胎声、改变车速都不能消除。Jazz 与 SwiftRev 也影响循环。R34 与 Corolla 是未改对照。

- [素材构建](../SourceArt/Sound/cycle_balance.py)：仅处理三组录音，保留整数工作循环阶次（含不等缸脉冲）及其相位。靠近点火谐波的非整数侧带保留 15% 幅值；匹配原行 RMS，不削波。不是固定 Hz 低通，也没有复制其他车型的音色。全量生成 [trackside.py](../SourceArt/Sound/trackside.py) 也调用同一处理；固定原始包只需一次迁移。其余录音及阀门样本不变。
- [播放](../Assets/Scripts/Simulation/Trackside.cs)：这三个录音沿 720° 曲轴相位，从原始录音的多工作循环片段中选择细节。使用确定且长周期的序列，首 40% 工作循环在上一个片段的自然延续与下一个片段间平滑衔接。发动机转速、点火次数、负荷与变速器更新完全不变，不随机变调。不增加热路径内存分配、锁或文件读写。
- 单变量“只处理侧带”可以压强弱跨度，但实录匹配收油仍有较高周期相关；只改变片段顺序也不足以降低跨度。最终采用同时限制周期振幅、避免细节每几个周期重现的方案。没有使用原先试听 B 的声库。

## 复核数据

从项目原有的[用户交接与数据](../Builds/SimGT-Audio-20261231/AGENT-HANDOFF.md)复用原版声库、实录 SHA 校验及转速跟踪；[最终试听](../Builds/SimGT-Audio-20261231/Final/Listen.html)、[完整工况表](../Builds/SimGT-Audio-20261231/Final/cases.csv)及[实录匹配](../Builds/SimGT-Audio-20261231/Final/matched.csv)在本机生成目录。

| 车 | 固定工况 P95−P5 音量跨度（旧→新） | 真实定速仿真（旧→新） | 点火频率固定工况 |
|---|---:|---:|---:|
| Fit | 3.57→0.79 dB | 3.64→0.84 dB | 140→140 Hz |
| Swift | 3.87→1.15 dB | 4.00→1.08 dB | 140→140 Hz |
| R34（对照） | 0.95→0.95 dB | PCM 相同 | 210→210 Hz |

等转速 29% 油门，NX 配置，12 秒，5ms 功率块、15ms 高斯标准差。实录转速匹配 6 类片段、6/8/10/12 工作循环间隔，绝对相关的最大值：Fit 强弱 .880→.155、音色 .927→.322；Swift 强弱 .924→.296、音色 .915→.286。最长两段加载及长收油的 8 周期相关均低于 .4；保留真实片段的低频变化，并非消除所有振幅变化。真实加速的全段电平变化不能按稳态指标判负；新旧 10 车 × 工况 × 3 混音配置共 280 个 PCM 片段，R34/Corolla/Ferrari 的 42 对逐字节相同，其它 7 车的电平差不超过 0.79 dB，主频在固定工况保持原值、未见削波。exhaust（67车型）、audio、spaces（8车压力回归）、hybrid 共 527,315 条检查零失败。

Fit 和 Swift 筑波八车各持续 600 秒，真实物理 144,000 步、各完成 7 圈，换挡分别 144、135 次。共享混音器 48kHz 峰值 .363/.278，热路径无 GC，Mac 混音时间约占一核 2.92%/2.93%；这不是桌面 Unity 的完整性能测量。输出可试听长段，未由助手主观听验。原游戏背景音乐未参与这轮对照。真实主机音频队列测试见 [NX 0.7.8](../Switch/BASELINES.md#nx078)。

## 复现与保留

从当前项目根目录：

    git show 662d7bf:Assets/Resources/Audio/Trackside.bytes > /tmp/SimGT-original.bytes
    .work/venv/bin/python SourceArt/Sound/cycle_balance.py /tmp/SimGT-original.bytes /tmp/SimGT-balanced.bytes
    cmp /tmp/SimGT-balanced.bytes Assets/Resources/Audio/Trackside.bytes
    .work/venv/bin/python Builds/SimGT-Audio-20261231/Final/verify.py
    Tests/run exhaust
    Tests/run audio
    Tests/run spaces
    Tests/run hybrid
    # 自选本地临时输出位置；生成的是48kHz立体声float32 PCM
    Tests/run enginestint Fit /tmp/SimGT-Fit.f32 TC 600
    Tests/run enginestint Swift /tmp/SimGT-Swift.f32 TC 600 cabin

正式包 SHA-256：00ef0dae93b91ebcb14c8e4da1e05a8a01a9d194c0a95625f5ebabbf9459ad62。固定原始包 df5349a1b9c0395cbfedd21541eabc44ba738a065637da92676441a8d5831275 由原提交保留。所有原始录音及许可维持不变。音色与听觉疲劳仍需用户同一音量亲听确认；NPC 距离/扬声器/真实座舱与当前固定监听并不等价，不应宣布完成所有主观声音优化。下一轮清理仍以 [CLEANUP](../Builds/SimGT-Audio-20261231/CLEANUP.md) 为准。


## 桌面 Combined 4.4.2 候选与存档边界

本机可运行候选为 Builds/SimGT-4.4.2-Audio.app。与原 Builds/SimGT-4.4.2.app 具有相同 4.4.2、build 442、bundle ID 和已有公开项目配置。正式 Combined 构建成功（4354 MiB、54.1s），重新签名校验通过，63 份来源/许可文件与仓库字节一致。对实际 UnityFS 中的整个发动机样本包 10,616,135 字节做精确匹配，通过。[实际包声库校验脚本](../Builds/SimGT-Audio-20261231/Final/verify_player_bank.py)。只剩既有 Film.shader:695 关于 rearSample 的编译器警告，本轮未改画面。正式玩家端使用原有 fleet QA，仅 Fit、Swift，隔离档从经销商、购买、改装、ABC 重读到真实赛道行驶（各6.24秒）；13.0 秒零错误，退出 CHECK DRAINED 0。[运行证据](../Builds/SimGT-Audio-20261231/Final/combined-runtime.log)。

**已纠正：** 正常双击第一轮候选走 Club-Combined，原 Combined 4.4.2 实际使用 SIMGT_PREVIEW，走 Club-Evolution；两者名字/Bundle ID虽一样但档位不同。两个外部档案均保留。第一轮不佳 APP 已删除。下一次由原PC Agent使用正确 Preview 构建参数；不要人为迁移玩家档。

已经实际通过的隔离 QA 启动方法（并非手动自由游玩）：

    SIMGT_TEST_MODELS=Fit,Swift SIMGT_BUILD="$PWD/Builds/SimGT-4.4.2-Audio.app" Tests/player fleet 960

脚本附带 -simCheck，Pilot.Trial 为 true、Pilot.Load 创建新的内存档，Save 不写玩家档。不要以旧单机4.2.0标识作为新4.4.2发行包；本轮误打出的单机临时APP已经在验证正确Combined包后安全删除。不要重复上述通过的测试，后续以用户实际同音量试听为准。
