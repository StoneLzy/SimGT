# SimGT

[下载 v1.0](https://github.com/StoneLzy/SimGT/releases/tag/v1.0)　·　[开发指南](Docs/Development.md)　·　[版本说明](Docs/Release.md)　·　[素材来源](NOTICE.md)

![夕阳下的伊莫拉赛道](Docs/Media/Light/ImolaSun.png)

SimGT 是一款用 Unity 制作的场地赛车游戏，收录 **38 款车、13 条赛道和 13 项四站杯赛**。你可以自己驾驶，也可以坐上指挥席，观察车手攻防、调整节奏和安排进站。

## 下载安装

只需下载对应平台的两份文件。运行游戏无需安装 Unity 或 Blender。[查看文件校验值](https://github.com/StoneLzy/SimGT/releases/download/v1.0/SHA256SUMS.txt)

### Windows x64

[下载程序包](https://github.com/StoneLzy/SimGT/releases/download/v1.0/SimGT-v1.0-Windows-x64-Player.zip)　·　[下载数据包](https://github.com/StoneLzy/SimGT/releases/download/v1.0/SimGT-v1.0-Windows-x64-Data.zip)

将两个 ZIP **解压到同一个目录**，合并同名的 `SimGT` 文件夹，然后运行 `SimGT\SimGT.exe`。请保留目录里的运行库和 `SimGT_Data` 文件夹。

Windows 版使用 Unity Mono 和 DirectX，包含游戏原声。**此版本尚未在 Windows 上运行测试。**

### macOS · Apple Silicon

[下载镜像](https://github.com/StoneLzy/SimGT/releases/download/v1.0/SimGT-v1.0-macOS-arm64.dmg)　·　[下载第二卷](https://github.com/StoneLzy/SimGT/releases/download/v1.0/SimGT-v1.0-macOS-arm64.002.dmgpart)

把 `.dmg` 和 `.002.dmgpart` 放进同一个文件夹，保留原文件名。双击 `.dmg`，将 SimGT 拖入「应用程序」。

建议使用 macOS 13 或更高版本。应用采用本地签名，未经 Apple 公证。可选的 Apple Music 播放控制仅在 Mac 上提供。

## 第一场比赛

从首页进入「赛事中心」，在世界地图上选择赛道。想熟悉车感，可以先去筑波跑计时挑战。想体验攻防，试试铃鹿八车冲刺赛，把 AI 难度设为标准或进阶。

发车前可选轮胎和载油量。想让 AI 驾驶自己的车，在冲刺赛或杯赛的发车设定左下角选择「车队指挥」。

### 键盘与鼠标

- **菜单**　方向键移动，Enter 确认，Esc 返回，Q 和 E 切换分类。
- **驾驶**　W 加速，S 制动，A 和 D 转向。
- **视角**　C 切换镜头或跳过开场。移动鼠标或轻滑触控板即可环顾，Z 或鼠标右键回正。
- **回放**　按 Esc 打开暂停菜单，选择「即时回放」。

### Xbox 手柄

- **菜单**　十字键移动，A 确认，B 返回，LB 和 RB 切换分类。
- **驾驶**　RT 加速，LT 制动，左摇杆转向。
- **视角**　Y 切换镜头或跳过开场。拨动右摇杆环顾，短按右摇杆回正。
- **回放**　按 Menu 打开暂停菜单，选择「即时回放」。

## 调校与策略

轮胎、悬挂、动力和车重会改变性能点数和驾驶感受。出弯时留意路肩、草地和碎石上的抓地力变化，用分段计时对比不同走线。

![东京高速路夜赛](Docs/Media/Light/NightPass.png)

比赛中可根据天气雷达决定何时换胎。沿维修区入口直接驶入，换胎期间可以取消加油，开始加油后也能提前停止。

![东京高速路暴雨跟车](Docs/Media/Light/TokyoStorm.png)

## 从源码构建

项目使用 Unity 6000.6.0f1。首次打开工程前，在仓库根目录运行以下命令，下载与本版匹配的模型及环境资源。

```sh
python3 Tools/restore.py
```

随后打开 `Assets/Scenes/Club.unity`。离线导入和各平台的构建命令见[开发指南](Docs/Development.md)。

首个公开版本 **v1.0** 对应游戏内 **3.4.0 / Build 340**。
