> **历史：已由用户认可的 [R3](EngineContinuity-R3.md) 取代。** R2保留回退；不要同时合并两个完整音频提交。

# SimGT 实录发动机 R2 · 给原 PC 开发 Agent 的音频专项交接

2026-12-31 晚。以用户的原桌面 4.4.2 为基准。用户试听上轮 Audio 版报告“滋拉滋拉”；本轮仅音频源码、离线试验、试听和合并交接。不重新打 Mac 应用、不接触玩家存档、不在用户玩 Switch 时部署。旧桌面 4.4.2 保留。

## 1. 直接接手：只取独立的桌面音频提交

- 原桌面发布源基线：**b6f01a1**（发布 v3.0.1，内部 Combined 4.4.2 / build 442）。原 4.4.2 的 Assembly-CSharp.dll 创建时间 2026-12-30 00:34:42，距该提交 13 秒；包内原发动机声库已逐字节匹配该提交的原声库。不是原桌面临时文件的全量逐字节源码证明，但这是本项目明确的发布基线。
- **纯桌面音频提交 68aa9e3790857d4d0a0d53e2f58e796a30797482**，本地独立分支 simgt-desktop-audio-r2-final，父提交 b6f01a1。差异严格限制为四个文件：

  - Assets/Scripts/Simulation/Trackside.cs
  - Assets/Resources/Audio/Trackside.bytes
  - SourceArt/Sound/cycle_balance.py
  - SourceArt/Sound/trackside.py

- 交接用独立 Git 二进制补丁：本地 Builds/SimGT-Audio-20261231/Revision2/SimGT-desktop-audio-R2.patch。没有 push。若原 PC Agent 在同一仓库中继续，确认工作区没有冲突后，只 cherry-pick 上述音频提交；不要合并 simgt-nx 分支。若已在其他 PC 工作区，把补丁交给原 Agent，以 git am --3way 或在独立分支应用为宜，保留其未提交代码。已有新的音频改动则手动检查冲突，勿覆盖。示例：

    git status -sb
    git show --stat 68aa9e3790857d4d0a0d53e2f58e796a30797482
    git cherry-pick 68aa9e3790857d4d0a0d53e2f58e796a30797482

- Switch 当前 simgt-nx 工作树已同步同一声库和共享源码，提交 fa9bc71adf5d261d514d42a8ba2d136b417a461a（含前置音频提交 b6ac1a8）。当前实际主机 0.7.8 尚不含 R2，版本号、构建和主机都未动。收到用户确认后才继续 Switch 单机开发。

上轮桌面 Audio APP 实际从 NX 工作树打包，除音频还有36个不同的 Assets 路径（包括公共 HUD/轮胎/赛季/网络编码/日照重构及 ShiftArc 资源），不能说其它完全没动。本轮独立提交解决这个合并问题；不将这些 refactor 带入原 PC 分支。

## 2. 存档差异已定位，不需要迁移

两个旧 APP 都标记 com.meridianworks.simgt.combined / 4.4.2 / 442，Unity app.info 均为 Meridian Works / SimGT，但原版实际是 SIMGT_COMBINED + SIMGT_ONLINE + **SIMGT_PREVIEW**，因此正常存档为 Application.persistentDataPath/Club-Evolution。上一轮缺少 Preview 定义，走了 Club-Combined。

- 原应用实际 DLL 的 Preview-Inspection 和 Club-Evolution 字符串存在；Combined-Inspection 不存在。上轮 Audio DLL 刚好相反。两份外部 Driver.json 文件均在，且元数据表明各自在用户试听期间有更新。本轮没有读取内容、拷贝、合并、迁移或写回。
- 下一次原 PC Agent 构建同身份的 4.4.2 本地继续玩时，用现有 SimGT.Editor.ClubBuild.Combined 入口，并设置 **SIMGT_EVOLUTION_PREVIEW=1**。按原有公开项目配置及本地编译环境处理；别将此设定永久写入普通发行版 ProjectSettings。实际玩家档与 APP 二进制分开，用户旧档应自然沿用 Club-Evolution。
- 准备新候选时仍用新 APP 路径，不覆盖用户已认可的原版。核对 Bundle 标识及已编译 DLL 走 Preview-Inspection，隔离 QA 用 -simCheck，不用真实档试验。若用户只有自动化隔离验证结果，不能宣称真实档往返已实测。
- 已按用户本轮授权删除不佳的 Builds/SimGT-4.4.2-Audio.app；原 Builds/SimGT-4.4.2.app 签名及内置原始声库均在，两个个人档案文件同时保留。本轮未构建新的 Mac APP。

## 3. “滋啦”诊断与实际修复

上轮 C# 对短录音做逐工作循环的平滑切换，离线将主要周期侧带压低。它显著减少 4.375Hz 重复波动，但出现新的感知问题。按相同仿真输入和原始实录逐步消融，得到：

1. 在 4200rpm，单源录音工作循环接缝的 99% 一阶差分不高于普通采样变化，未找到明显接缝跳值；上轮高频绝对能量也没有整体爆增。把随机选择延长到多个完整工作循环并平滑过渡没有解决低负荷问题：关闭切换、仅保留上轮声库，收油低频快速包络仍很大。故不能把滋啦简单归因于“接缝砰声”。
2. 25–300Hz 低频的快速包络（18–150Hz 包络功率积分）在 Fit、Swift 收油时由 2.69、3.08 dB² 上升到 5.82、6.22；实际低频能量分别下降 3.6、5.8 dB，而 300–1000Hz 稍增。这是可重复的音色偏薄和粗糙度风险，不是心理声学听感的直接测量。
3. 原测 CivicOff 的近点火侧带在低负荷显著，主点火频率在各测量片段之间的相位原本并不统一。抑制侧带以后，保留的主频在独立随机初始化的拉力、进气和收油层间可能发生相消。以原车种子和中间源转速行估计，Fit、Swift 的拉力与收油主点火初始相差约105°、139°。明确调原始层初相位后，低频能量回升；只作整体降音量或抹高频没有解决这个机制。
4. 新版离线声库在抑制这些非整数侧带时，将第一点火组**被去掉的局部能量**补入同一真实载波，保持载波的原始相位、发动机阶次和行RMS，补偿幅度最多1.8x。其余频率不作全局EQ。仅 CivicOff/Jazz/SwiftRev 三个确诊音源表改动。
5. Take 加载时从实际录音的中间行测量首个点火频率相位。相位调整最终只对用户反馈的 Fit、Swift 生效：pull 和 coast 同步，induction 取固定的八分之一点火周期相位差，避免所有脉冲峰完全重合。原本的微观循环细节及转速跟随不变。每次换挡不会重置相位，仍用原本曲轴推进。其它车型没有改变其相位分配。未增加热路径分配、锁、IO或每采样三角函数；不随机升降音高，不修改物理/车速，不引入新声音素材。

最终原声→上轮→R2，NX 相同4200rpm固定输入：

| 诊断量 | Fit | Swift |
|---|---:|---:|
| 轻踩低频/音量周期跨度 dB | 3.57→0.79→0.77 | 3.87→1.15→0.66 |
| 收油低频18–150Hz包络积分 dB² | 2.69→5.82→3.01 | 3.08→6.22→2.36 |
| 收油25–300Hz能量 dBFS（近似） | -24.2→-27.8→-25.8 | -25.2→-31.0→-26.0 |

最终的第一阶段未限定车型的相位处理通过初步指标，但 Civic 部分工况大增约3.6dB、Swift车内+2.4dB，未作为交付。最终限制对齐为 Fit/Swift 并保留进气相位差；Civic 的整体电平最大差从3.6降至0.29dB，Prius≤0.88dB，其余共用 Jazz/SwiftRev 声源的车型 Roadster/Yaris/AZ1≤0.20dB。Fit≤0.65dB、Swift≤1.45dB，Swift的有益低频恢复仍有少量实际音量变化；试听在等响下对照。R34/Corolla/Ferrari 的72对PCM逐字节一致。桌面配置轻踩跨度 Fit3.66→0.82→0.79dB、Swift3.97→1.17→0.67dB；桌面收油快速低频包络积分 Fit2.73→5.87→3.02、Swift3.12→6.20→2.37。这一方案保持六组实录匹配的周期相关门槛（Fit 强弱/音色绝对最大 .297/.234，Swift .372/.351，都低于 .4），避免引入新的低频节拍。提高首点火组的能量不是随意低通；用户原来喜欢的 R34 未改。粗糙度代理仍不是主观听觉评分，Fit 收油仍略高于原版，普通用户扬声器/音量和长时间听感需自己确认，当前仅提供 A/B/C。

## 4. 复核与试听

证据在本机 Builds/SimGT-Audio-20261231/Revision2：

- Listen.html：A 原版，B 用户不满意的上一版，C R2；四种场景各车六秒等响片段及两份10分钟长试听。
- matrix.csv / matched.csv / verify.log：严格桌面原发布 Simulation 源码，只换音频代码与源库，调用现有桌面和NX配置离线渲染，重复实录原转速轨迹。实际360个PCM片段、72个对照对逐字节一致、216条实录周期测量，全部预设门槛通过。verify_revision.py 可复跑。
- 01–06 消融的原脚本、测量表、摘要。raw-seam-check.py / .txt：独立单声源首阶差分诊断（不是实际混音，也不等于听感）。
- desktop-exhaust/audio/spaces/hybrid.log：独立 b6f01a1 + 四文件音频提交实际运行，67 车和所列音频检查527315条，零失败。
- Fit-stint/Swift-stint.log/.csv 及两份10分钟 m4a：当前共享混音器真实240Hz筑波八车仿真，各完成144000步/7圈；144/135次换挡；最大PCM幅值 .362/.300；混音线程无分配。本轮使用的长时入口是 NX 分支上原有的 Tests/run enginestint 离线测试，非主机扬声器、非Unity玩家端完整测试。

新声库 SHA256 为 71c1f3c600d084635df014412c2156991df9a399710cc9e384b235c57da8203f。完整原始包仍由 b6f01a1 原始提交保存，df5349a1b9c0395cbfedd21541eabc44ba738a065637da92676441a8d5831275。对原包进行一次 cycle_balance.py 迁移后与本次提交声库完全一致；全量 trackside.py 从录音生成时调用同一处理，录音母带和许可不变。不要对已修库进行二次处理。若需从原素材复核，保留现有授权录音，不下载或混入其它音源。

只在用户授权新编译时构建测试。用户在 Switch 上试玩，本轮没有改任何其它 Switch 功能，没有部署；等待用户确认后再继续。
