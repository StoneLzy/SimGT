<h1 align="center">
  <img src="Assets/Art/SimGT.png" width="128" height="128" alt="SimGT 应用图标"><br>
  SimGT
</h1>

<p align="center">
  <strong>67 款车　·　16 条赛道布局　·　100 项驾照挑战　·　15 站指挥生涯</strong>
</p>

<p align="center">
  <a href="https://github.com/StoneLzy/SimGT/releases/tag/v3.0.2"><strong>下载 v3.0.2 补丁</strong></a>&ensp;·&ensp;<a href="https://github.com/StoneLzy/SimGT/releases/download/v3.0.0/SimGT-v3.0.0-Preview-480p.mp4">实机预告</a>&ensp;·&ensp;<a href="Docs/Release.md">更新记录</a>&ensp;·&ensp;<a href="Docs/Combined.md">联机指南</a>&ensp;·&ensp;<a href="Docs/Development.md">开发指南</a>
</p>

SimGT 是一款用 Unity 制作的场地赛车游戏。在纽博格林北环追赶自己的最佳圈，在东京的雨夜判断换胎时机，或是坐上指挥席，带车手从第一场比赛走到耐力赛的终点。

<p align="center">
  <a href="Docs/Media/Light/Nordschleife-v3.0.0.jpg"><img src="Docs/Media/Light/Nordschleife-v3.0.0.jpg" width="49%" alt="纽博格林北环，车群并排入弯"></a>
  <a href="Docs/Media/Light/FujiDuo-2.1-F0343.png"><img src="Docs/Media/Light/FujiDuo-2.1-F0343.png" width="49%" alt="富士高速赛道，白色 AE86 与黄色 RX-7 在黄昏双车漂移"></a>
</p>

## v3.0.2 · 后视镜、湿地画面与引擎声

改善东京高速后视镜里的天空闪烁，减少富士等赛道雨天跟车时车牌和灯组边缘的抖动。车手名牌经过计时板和地图边缘时会逐渐淡出。飞度、雨燕等车型的引擎声在持续加速和收油时衔接更平顺。

**已装 v3.0.1** 的玩家只需下载一个补丁。选择 [Windows x64 · 3.43 MB](https://github.com/StoneLzy/SimGT/releases/download/v3.0.2/SimGT-v3.0.2-Windows-x64-Patch.zip) 或 [Mac Apple Silicon · 4.91 MB](https://github.com/StoneLzy/SimGT/releases/download/v3.0.2/SimGT-v3.0.2-macOS-arm64-Patch.zip)，解压后选择原游戏。安装步骤见[双端更新说明](Docs/Combined.md)。

## v3.0.1 · 联机驾驶与轮拱修正

非房主自己的车按单机节奏计算输入、轮胎和车身运动，修正了网络抖动时直行横移的问题。保时捷 963 与法拉利 499P 的前后轮拱不再出现多余的黑色内衬。车库缩略图和上方预告里的相关镜头也已更新。

**已装 v3.0.0** 请先安装 [v3.0.1 补丁](https://github.com/StoneLzy/SimGT/releases/tag/v3.0.1)，再从生成的 v3.0.1 更新到 v3.0.2。

## v3.0.0 · 纽博格林与指挥生涯

- **一座赛车场，三条路线。** 先在 5.148 公里的 GP 赛道找刹车点，再挑战 20.832 公里的北环。24 小时赛布局把两段接成 25.378 公里的一圈。
- **从车手换到指挥席。** 在五个阶段的 15 场比赛中培养车手。出发前查看建议用胎，比赛中决定追击、守位和进站时机。
- **从第一个弯到完整一圈。** 标准与大师驾照各 50 项。先看示范，再跟随基准幽灵练习，或打开幽灵通行，与朋友并排练走线。
- **车库新成员。** 四款 Lancer Evolution、两款初代 Fairlady Z、Autozam AZ-1、Prius 和三款耐力赛车加入阵容。改装车商店另有 Altezza「咬地鲨」，296 GT3 增加 69 号车队涂装。

## 下载安装

**首次安装**请从 [v3.0.0 发布页](https://github.com/StoneLzy/SimGT/releases/tag/v3.0.0) 取得所用平台的两个原版分卷，然后依次应用 [v3.0.1 补丁](https://github.com/StoneLzy/SimGT/releases/tag/v3.0.1) 和 [v3.0.2 补丁](https://github.com/StoneLzy/SimGT/releases/tag/v3.0.2)。更新前请退出游戏。各版发布页提供 `SHA256SUMS.txt` 校验下载文件。运行游戏无需安装 Unity 或 Blender。

### Windows x64

1. 下载 `SimGT-v3.0.0-Windows-x64-Player.zip` 和 `SimGT-v3.0.0-Windows-x64-Data.zip`。
2. 把两个 ZIP 解压到同一个空目录，合并同名的 `Combined` 文件夹。确认 `SimGT-Combined.exe` 和 `SimGT-Combined_Data` 并排放置。
3. 将两份补丁分别解压，每次更新前预留约 8 GB。打开 `SimGT-Update-3.0.1.exe`，选择 `Combined/SimGT-Combined.exe`。
4. 打开 `SimGT-Update-3.0.2.exe`，选择上一步生成的 `Combined-3.0.1/SimGT-Combined.exe`。完成后运行 `Combined-3.0.2/SimGT-Combined.exe`。Windows 补丁未经数字签名。

### macOS · Apple Silicon

1. 下载 `SimGT-v3.0.0-macOS-arm64.dmg` 和 `SimGT-v3.0.0-macOS-arm64.002.dmgpart`，保留原名放进同一个文件夹。
2. 双击 `.dmg`，第二卷会自动读取。将 SimGT 拖入「应用程序」。
3. 将两份补丁分别解压，每次更新前预留约 5 GB。先打开 v3.0.1 补丁里的 `SimGT Update.app`，选择原版应用。
4. 打开 v3.0.2 补丁里的 `SimGT Update.app`，选择上一步生成的 `SimGT 3.0.1.app`。完成后打开旁边的 `SimGT 3.0.2.app`。原位置只读时，请到个人目录下的「应用程序」查找。

建议使用 macOS 13 或更高版本。应用采用本地签名，未经 Apple 公证。Mac 版还可以控制本机「音乐」App 播放 Apple Music。

v3.0.2（内部版本 4.4.3）沿用 v3.0.1 的车库、设置和存档。确认新版正常后可删除旧版游戏。首次建立存档时，优先导入 v2.2.0 Beta 进度，其次查找 v2.1.0 单机进度。原存档保留，新进度单独保存。联机请与朋友使用相同的游戏版本。

## 从第一圈开始

**先找刹车点。** 在「驾照学院」从起步和制动练到整圈考核。标准和大师两册各有五级，每级十项。跑完可以查看分段差距，或[查阅完整课程](Docs/Tests/Catalogue.csv)。熟悉基本操作后，在「赛事中心」选筑波的计时挑战，从最后一个弯开始准备飞驰圈。每条赛道都有低、中、高三档基准幽灵。

**再试一次不同的调校。** 去「改装车商店」切换原厂与改装版，先免费试驾再决定是否购入。喜欢自己动手，可以在「改装工坊」从建议方案出发，调整轮胎、宽体、车高和外倾角。过大的负外倾会牺牲直线制动和出弯牵引。车牌在「车手资料」里设置。

<p>
  <img src="Docs/Media/Light/AcademyGhost.jpg" alt="亚斯码头赛道的示范幽灵车与实时计时差" width="49%">
  <img src="Docs/Media/Light/TunerSalon.jpg" alt="改装车商店里的 Altezza RS200 Z Edition" width="49%">
</p>

**用 AE86 练漂移。** 在「改装车商店 → 漂移工房」试驾「赤松短轴」。这辆 AE86 已装好漂移胎，适合练习二挡小半径弯。转向时轻点手刹，车尾滑出后松开手刹，反打方向，用油门控制角度。想反复练同一个弯，可以开自己的车进入「自由模式」，不限圈数和时间。

**坐上车队指挥席。** 从主页进入「指挥生涯」，也可以在单机冲刺赛或锦标赛的发车设定中选择「车队指挥」。B-Spec 模式下，车手负责驾驶，你来决定追击、超车、防守和进站的时机。国际 GT 邀请赛从蒙扎出发，第三站在斯帕迎战动态天气，最后一站在亚斯码头跑过昼夜交替。

<p>
  <img src="Docs/Media/Light/TeamRadio.jpg" alt="B-Spec 车队指挥模式下向车手下达超车指令" width="49%">
  <img src="Docs/Media/Light/GTInvitation.jpg" alt="国际 GT 邀请赛中的多车攻防" width="49%">
</p>

## 从伊莫拉的黄昏到东京的夜晚

<p>
  <img src="Docs/Media/Light/ImolaSun.png" alt="夕阳下的伊莫拉，25 号保时捷 911 GT1 驶过树影" width="49%">
  <img src="Docs/Media/Light/NightPass.png" alt="东京高速路·汐留，蓝色 Skyline GT-R 领跑夜赛" width="49%">
</p>

在伊莫拉试一圈黄昏时段的干地。下坡前提早收油，入弯时留意内侧高路肩。换到东京高速路·汐留，借车道线判断车宽，给出弯时的车尾留出余地。

再把东京调成[雨夜](Docs/Media/Light/TokyoStorm.png)。右下角的天气预报告诉你未来 30、60、120 秒的雨势，「路面积水」显示车轮下的实际水量。雨停后路面还要一段时间才会干，可以结合积水和「建议用胎」决定哪一圈进站换回干胎。

## 联机大厅

在「车手资料」设置昵称。房主选择冲刺赛、自由练习或四站锦标赛，设定车型组别、PP 范围和用车规则，再选车、创建房间和分享邀请。朋友点击「加入房间」，粘贴邀请后选车并准备。每场支持 2 至 4 名玩家，另可添加最多 4 名 AI。

发车后，视野内的近车上方会显示名次和车手名。可在「设置 → 视角与赛道」分别调整单机和联机名牌。房间码连接依赖 Unity 中继，玩家无需注册 Unity 账号，也可以使用[局域网或 Tailscale](Docs/DirectNetworks.md)。

## 操作速查

- **菜单与发车**　方向键或十字键移动，键盘 `Q / E` 或手柄 `LB / RB` 切换标签。在发车设定中按 `Enter` 或手柄 `X` 快速发车。
- **键盘驾驶**　`W / S` 加速和制动，`A / D` 转向，`E / Q` 升降挡，空格拉手刹。可在「按键与操作」互换 S 和空格。`C` 切换镜头，`L` 开关近光灯。移动鼠标环顾，`Z` 回正。
- **Xbox 手柄**　左摇杆转向，`RT / LT` 线性加速和制动，`RB / LB` 升降挡，`A` 拉手刹。`Y` 切换镜头，右摇杆环顾，按下回正。
- **驾驶辅助**　在「设置 → 驾驶辅助」选择「均衡」起步，再分别调整弯道转向、入弯减速、辅助线、制动区和过弯标记。驾照考核会暂停弯道转向与减速辅助。
- **天气与进站**　按 `M` 或手柄 `L3 + ↓` 调整天气雷达范围。直接驶入维修区，换胎期间仍可取消加油，开始加油后也可提前停止。
- **即时回放**　按 `Esc` 或手柄 `Menu` 打开暂停菜单，选择「即时回放」。

## 从源码构建

需要 Unity **6000.6.0f1**。解压 [v3.0.2 源码](https://github.com/StoneLzy/SimGT/archive/refs/tags/v3.0.2.zip)，把 [v3.0.0 发布页](https://github.com/StoneLzy/SimGT/releases/tag/v3.0.0)的 `Unity-Models.tar.gz` 与 `Unity-Environment.tar.gz` 两个资源包保留完整文件名，放进同一个目录。首次打开 Unity 前，在工程根目录执行以下命令。

```sh
python3 Tools/restore.py --from-dir /path/to/packs
python3 Tools/restore.py --check
```

将 `/path/to/packs` 换成两个资源包所在目录。Windows 可使用 `py -3`。资源恢复后打开 `Assets/Scenes/Club.unity`，从 **SimGT → Build Combined** 选择平台。也可用 `python3 Tools/restore.py` 自动下载。更多构建选项见[开发指南](Docs/Development.md)。

SimGT 是独立制作的非商业项目。车型、商标和第三方素材的权利与许可见[署名与许可](NOTICE.md)和[素材来源](Docs/Sources.md)。
