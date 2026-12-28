<h1 align="center">
  <img src="Assets/Art/SimGT.png" width="128" height="128" alt="SimGT 应用图标"><br>
  SimGT
</h1>

<p align="center">
  <strong>56 款车　·　13 条赛道　·　16 项锦标赛　·　50 项驾照挑战</strong>
</p>

<p align="center">
  <a href="https://github.com/StoneLzy/SimGT/releases/tag/v2.1.0"><strong>单机版 v2.1.0</strong></a>&ensp;·&ensp;<a href="https://github.com/StoneLzy/SimGT/releases/tag/online-v0.1.0"><strong>联机预览 v0.1.0</strong></a>&ensp;·&ensp;<a href="https://github.com/StoneLzy/SimGT/releases/download/v2.1.0/SimGT-v2.1.0-Trailer-1080p60.mp4">宣传片 1080p60</a>&ensp;·&ensp;<a href="https://github.com/StoneLzy/SimGT/releases/download/v2.1.0/SimGT-v2.1.0-Preview-480p.mp4">手机预览</a>&ensp;·&ensp;<a href="Docs/Release.md">更新记录</a>
</p>

SimGT 是一款用 Unity 制作的场地赛车游戏。你可以开着 AE86 在富士练漂移，跟随幽灵车找出一圈里丢掉的半秒，也可以坐上指挥席，为一场天气多变的 GT 比赛安排进站。

[![黄昏的富士高速赛道，白色 AE86 领漂，黄色 RX-7 紧随其后](Docs/Media/Light/FujiDuo-2.1-F0343.png)](https://github.com/StoneLzy/SimGT/releases/download/v2.1.0/SimGT-v2.1.0-Preview-480p.mp4)

## 下载安装

要和远方的朋友同场比赛，请另下 **[SimGT Online v0.1.0 联机预览](https://github.com/StoneLzy/SimGT/releases/tag/online-v0.1.0)**。最多 4 名玩家，可另加 0 到 4 名 AI 车手。大家使用同一版联机包，在「联机大厅」输入房间码即可加入。详见[联机指南](Docs/Online.md)。

**单机版 v2.1.0** 请下载下方对应平台的两份文件。 运行游戏无需安装 Unity 或 Blender。想核对下载是否完整，可以查看 [SHA-256 校验值](https://github.com/StoneLzy/SimGT/releases/download/v2.1.0/SHA256SUMS.txt)。

### Windows x64

[① 程序包 · Player.zip](https://github.com/StoneLzy/SimGT/releases/download/v2.1.0/SimGT-v2.1.0-Windows-x64-Player.zip)　＋　[② 数据包 · Data.zip](https://github.com/StoneLzy/SimGT/releases/download/v2.1.0/SimGT-v2.1.0-Windows-x64-Data.zip)

1. 把两个 ZIP 分别解压到**同一个空目录**，合并同名的 `SimGT` 文件夹。
2. 打开 `SimGT` 文件夹，保持 `SimGT_Data`、`MonoBleedingEdge` 和各运行库的位置不变，运行 `SimGT.exe`。

如果解压工具自动创建了两个外层文件夹，把数据包中的 `SimGT_Data` 合并到 `SimGT.exe` 旁边的同名目录即可。

### macOS · Apple Silicon

[① 安装镜像 · .dmg](https://github.com/StoneLzy/SimGT/releases/download/v2.1.0/SimGT-v2.1.0-macOS-arm64.dmg)　＋　[② 第二卷 · .002.dmgpart](https://github.com/StoneLzy/SimGT/releases/download/v2.1.0/SimGT-v2.1.0-macOS-arm64.002.dmgpart)

1. 把两卷放进同一个文件夹，保留下载时的文件名。
2. 双击 `.dmg`，将 SimGT 拖入「应用程序」。第二卷会自动读取。

建议使用 macOS 13 或更高版本。应用采用本地签名，未经 Apple 公证。Mac 版可选用本机的「音乐」App 播放和控制 Apple Music。

> 单机版对应内部版本 **4.2.0（Build 420）**。首次启动会尝试复制上一版的车手资料和个人幽灵记录，保留原存档。联机版单独安装、单独存档。

## 这次更新

- **Toyota GR Supra RZ（A90）** 加入车库。轮圈可单独选表面质感，换胎时能看见胎纹变化，改装和涂装后的车也会更新缩略图。
- **键盘驾驶** 仍用 WASD。轻点 S 可以轻刹，持续按住逐渐加大制动力，左右转向也有过渡。自动换挡时的异常转速回冲已修正。
- **画面设置** 默认使用 SDR，可在游戏内调亮度或在兼容的显示器上开启 HDR。黄昏与夜赛的光束从灯罩向前展开。

## 从第一圈开始

**先找刹车点。** 在「驾照学院」从起步和制动练到整圈考核。五个等级各有十项挑战，跑完可以查看分段差距。熟悉基本操作后，在「赛事中心」选筑波的计时挑战，从最后一个弯开始准备飞驰圈。每条赛道都有低、中、高三档基准幽灵。

**再试一次不同的调校。** 去「改装车商店」切换原厂与改装版，先免费试驾再决定是否购入。喜欢自己动手，可以在「改装工坊」从建议方案出发，调整轮胎、宽体、车高和外倾角。过大的负外倾会牺牲直线制动和出弯牵引。车牌在「车手资料」里设置。

<p>
  <img src="Docs/Media/Light/AcademyGhost.jpg" alt="亚斯码头赛道的示范幽灵车与实时计时差" width="49%">
  <img src="Docs/Media/Light/TunerSalon.jpg" alt="改装车商店里的 Altezza RS200 Z Edition" width="49%">
</p>

**用 AE86 练漂移。** 在「改装车商店 → 漂移工房」试驾「赤松短轴」。这辆 AE86 已装好漂移胎，适合练习二挡小半径弯。转向时轻点手刹，车尾滑出后松开手刹，反打方向，用油门控制角度。想反复练同一个弯，可以开自己的车进入「自由模式」，不限圈数和时间。

**坐上车队指挥席。** 进入冲刺赛或锦标赛，在发车设定中选择「车队指挥」。B-Spec 模式下，车手负责驾驶，你来决定追击、超车、防守和进站的时机。国际 GT 邀请赛从蒙扎出发，第三站在斯帕迎战动态天气，最后一站在亚斯码头跑过昼夜交替。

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

## 联机预览

在「车手资料」改好昵称后，打开「联机大厅 → 房间码」。房主创建房间并分享房间码，朋友加入后即可发车。每个人都能在本机立即操作自己的车，房主负责 AI、碰撞与比赛结果。

发车后，视野内的近车上方会显示车手名。可在「设置 → 视角与赛道」分别调整单机和联机名牌。房间码连接依赖 Unity 中继，玩家无需注册 Unity 账号，也可以使用[局域网或 Tailscale](Docs/DirectNetworks.md)。

## 操作速查

- **菜单与发车**　方向键或十字键移动，键盘 `Q / E` 或手柄 `LB / RB` 切换标签。在发车设定中按 `Enter` 或手柄 `X` 快速发车。
- **键盘驾驶**　`W / S` 加速和制动，`A / D` 转向，`E / Q` 升降挡，空格拉手刹。`C` 切换镜头，`L` 开关近光灯。移动鼠标环顾，`Z` 回正。
- **Xbox 手柄**　左摇杆转向，`RT / LT` 线性加速和制动，`RB / LB` 升降挡，`A` 拉手刹。`Y` 切换镜头，右摇杆环顾，按下回正。
- **驾驶辅助**　在「设置 → 驾驶辅助」选择「均衡」起步，再分别调整弯道转向、入弯减速、辅助线和制动区提示。驾照考核会暂停弯道转向与减速辅助。
- **天气与进站**　按 `M` 或手柄 `L3 + ↓` 调整天气雷达范围。直接驶入维修区，换胎期间仍可取消加油，开始加油后也可提前停止。
- **即时回放**　按 `Esc` 或手柄 `Menu` 打开暂停菜单，选择「即时回放」。

## 从源码构建

在首次用 Unity **6000.6.0f1** 打开项目前，从仓库根目录执行以下命令。脚本会单机版 v2.1.0 的模型包和环境包，核对每个文件的校验值，保留已经修改过的本地文件。

```sh
python3 Tools/restore.py
```

Windows 也可使用 `py -3 Tools/restore.py`。资源恢复后打开 `Assets/Scenes/Club.unity`，从 **SimGT** 菜单选择目标平台。离线恢复、命令行构建和目录说明见[开发指南](Docs/Development.md)。

SimGT 是独立制作的非商业项目。车型、商标和第三方素材的权利与许可见[署名与许可](NOTICE.md)和[素材来源](Docs/Sources.md)。
