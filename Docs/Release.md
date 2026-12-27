# SimGT v1.0

首个公开版本沿用内部版本 **3.4.0 · Build 340**。[下载正式附件](https://github.com/StoneLzy/SimGT/releases/tag/v1.0)　·　[操作与安装](../README.md)　·　[代码和资源](Development.md)

## 平台

- **macOS / Apple Silicon**　沿用验收版本的游戏数据。发布副本清理了调试符号的本机路径并重新本地签名，未做 Apple 公证。[原包清单](Tests/Package.json)和[公开包清单](Tests/PublicPackage.json)可对照查看。
- **Windows / x64**　使用 Unity Mono 和 DirectX，游戏原声可用，未接入 macOS 专属的 Apple Music 控制。编译包未经 Windows 运行测试。

## 既有验收记录

以下数据来自本次公开前的 macOS 包及独立模拟用例。

- [独立应用检查](Tests/Release.csv)覆盖 40 组主要检查和 8 组补测，共 2,882 项断言，包括存档、进站、天气、回放和重复加载。
- [车辆与赛道](Tests/PhysicsChecks.csv)涵盖 38 款车、11 种轮胎与赛道坡度。[杯赛](Tests/Cups.csv)覆盖五档难度，共 260 场、1,900 辆次完赛。[普通比赛](Tests/Rivalry.csv)中，39 场脚本比赛有 28 场出现符合判据的对手间超车。
- [戴通纳接地阴影](Media/Light/DaytonaAfter.png)　·　[富士路面](Tests/FujiRelease.csv)　·　[车体复拍差异](Tests/VehicleRepeatPixels.csv)　·　[草地复拍](Tests/TurfStable.csv)

HDR 校准检查了输出信号，未测量屏幕物理亮度。手柄测试使用模拟 Xbox 输入。首轮车身复拍有 18 个差异像素，后续复测未再出现。当前版本没有完整的跨平台帧率基准，60 FPS 是默认上限。
