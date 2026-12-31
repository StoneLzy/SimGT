# 发动机声音 R3（2026-12-31，用户已试听认可）

用户反馈 R2 的 Honda Fit「加速、收油」18–19 秒有明显呲声，不局限该处。该时刻实际为同车全油门、约5692rpm。真实混音消融排除路噪和 AAC，定位 Jazz 实录排气连续性：300–1000Hz、18–150Hz 快速包络积分，原版2.56，R2 4.11，关 Jazz排气1.05、仅停止 Jazz 每720°重选3.01。最终 **6b75a36**：连续读取，4–8工作循环重新选段，3循环平滑过渡；仅对 Jazz、CivicOff、SwiftRev 低中阶非整数边带有限处理，保留整数阶次、原高阶纹理、基频补偿及每行 RMS；Fit 的 Casing 进气保留原相位，Swift 原有对齐不变。用户同段1.35；听觉带代理 R2 8.59→R3 2.60（不是主观烦躁评分）。用户亲听 D 明确认可。

## 桌面交接与状态
**28af314463904ea6480ca37b02abf4a54bfb023f**，独立分支 simgt-desktop-audio-r3-final，父 b6f01a1，仅四个音频源码/声库文件。未打包 Mac，原版4.4.2是 Evolution Preview（SIMGT_EVOLUTION_PREVIEW=1 / Club-Evolution），原 APP、档案保留。R2 独立分支仍留作回退，不再是推荐合并对象。已有 R2 的桌面分支只取 6b75a36 音频增量。合并文件、测试/试听与复现：本机 `Builds/SimGT-Audio-20261231/Revision3/PC_AGENT_HANDOFF.md`、`Listen.html`、`SimGT-desktop-audio-R3.patch`。最终声库 SHA 05488b1d3a532df139aa9932c43670cb5c9aac2ce50d6caa9f9767b8bfdc4be5。

## 结果
1408 PCM/704匹配工况，整车1000–6200rpm、三档油门及真实移动/换挡/扫转速；Fit 59/80快速包络代理改善（中位−30%），Swift 73/80（中位−24.1%）；并非每个工况均改善。所有有限无削波，224对未改 R34/Corolla/Ferrari逐样本相同。Fit/Swift 六组原始转速轨迹的强弱/音色循环相关绝对最大值.231/.304、.372/.292。最终试听 PCM 与验证程序完全相同。严格原桌面 audio/exhaust/spaces/hybrid 527315检查全通过；八车筑波两组三分钟各43200物理步、2圈、43/42次换挡、无GC分配、峰值≤.369。R3 未在Switch发布，已得用户恢复后续 NX 单机开发授权，下一独立发布纳入R3并针对实际改动验收。
