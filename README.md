# SimGT

**[下载 v1.0](https://github.com/StoneLzy/SimGT/releases/tag/v1.0)　·　[开发与构建](Docs/Development.md)　·　[版本说明](Docs/Release.md)　·　[素材来源](NOTICE.md)**

一款使用 Unity 制作的场地赛车游戏。收录 38 款车、13 条赛道和 13 项四站杯赛。可以自己驾驶，也可以在车队指挥模式里选择节奏、安排进站，观察车手攻防。

![伊莫拉赛道，傍晚出弯](Docs/Media/Light/ImolaSun.png)

## 安装

在 [Release 附件](https://github.com/StoneLzy/SimGT/releases/tag/v1.0)里选择对应平台的两份文件。运行游戏无需 Unity、Blender 或开发资源包。

| 平台 | 下载文件 | 打开方式 |
| --- | --- | --- |
| macOS · Apple Silicon | `.dmg` 和 `.002.dmgpart` | 两卷放在同一目录，保持原名。双击 `.dmg`，将 SimGT 拖入「应用程序」。 |
| Windows · x64 | `Windows-x64-Player.zip` 和 `Windows-x64-Data.zip` | 两份 ZIP **解压到同一位置**，合并同名目录。打开 `SimGT/SimGT.exe`。 |

macOS 包使用本地签名，未经 Apple 公证。应用声明最低 macOS 12，原生插件以 macOS 13 为目标，建议使用 13 或更高版本。Windows 版未经运行测试，使用游戏内原声，未接入 macOS 专属的 Apple Music 控制。两平台均提供 SHA-256 校验清单。

## 第一场比赛

在首页进入「赛事中心」，从世界地图选择赛道。想熟悉车感可以先去筑波跑计时挑战。要看对手攻防，试试铃鹿八车冲刺赛，设为标准或进阶难度。发车前可以换轮胎、调载油量。想观察 AI 驾驶自己的车，可在冲刺赛或杯赛的发车设定左下角选择「车队指挥」。

| 操作 | 键盘与鼠标 | Xbox |
| --- | --- | --- |
| 选择、确认、返回 | 方向键、Enter、Esc | 十字键、A、B |
| 切换分类 | Q / E | LB / RB |
| 油门与制动 | W / S | RT / LT |
| 转向 | A / D | 左摇杆 |
| 切换镜头或跳过开场镜头 | C | Y |
| 环顾车辆 | 直接移动鼠标或轻滑触控板 | 拨动右摇杆 |
| 回正视角 | Z 或鼠标右键 | 短按右摇杆键 |
| 暂停与即时回放 | Esc 打开暂停菜单 | Menu 打开暂停菜单 |

## 比赛与调校

- 赛前选择库存轮胎和载油量。比赛中沿入口驶入维修区，换胎期间可以取消加油，加油中可以提前停止。
- 轮胎、悬挂、动力和车重影响性能点数与驾驶感受。草地、碎石、路肩和湿滑路面的抓地力各不相同。
- 比赛提供五档 AI 难度、分段计时、动态天气和昼夜变化。查看天气雷达决定进站时机，在即时回放里检查走线。

| 东京夜赛 | 雨中跟车 |
| --- | --- |
| ![东京车流](Docs/Media/Light/NightPass.png) | ![东京高速路暴雨](Docs/Media/Light/TokyoStorm.png) |

## 从源码开始

使用 Unity 6000.6.0f1。在第一次打开工程之前，从项目根目录执行以下命令。下载器只补全缺少的资源，遇到已修改的文件会停止。

```sh
python3 Tools/restore.py
```

随后打开 `Assets/Scenes/Club.unity`。构建平台、离线导入和目录说明见[开发指南](Docs/Development.md)。首个公开版本为 **v1.0**，沿用内部版本号 **3.4.0 / Build 340**。
