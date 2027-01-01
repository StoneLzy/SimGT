# SimGT v3.0.2 · 后视镜、湿地画面与引擎声

[Windows x64 增量补丁 · 3.43 MB](https://github.com/StoneLzy/SimGT/releases/download/v3.0.2/SimGT-v3.0.2-Windows-x64-Patch.zip)　·　[Apple Silicon Mac 增量补丁 · 4.91 MB](https://github.com/StoneLzy/SimGT/releases/download/v3.0.2/SimGT-v3.0.2-macOS-arm64-Patch.zip)　·　[SHA-256 校验清单](https://github.com/StoneLzy/SimGT/releases/download/v3.0.2/SHA256SUMS.txt)

**从 v3.0.1 正式版更新**。如果还在使用 v3.0.0，请先安装下方的 v3.0.1 补丁。安装步骤见[双端更新说明](Combined.md)。v3.0.2 的内部版本为 4.4.3，继续使用原来的车库、设置和存档。

- 调整屏幕上方后视镜与座舱内外后视镜的取样，稳定不同视距下的天空深度，避免刷新镜面时同时读取正在绘制的画面。
- 调整雨天、阵雨和雨停后湿地上的跟车镜头，减少车牌文字和灯组边缘抖动。保留刹车灯、雨滴、车轮水雾和路面反射。
- 车手名牌靠近计时板、地图和屏幕边界时逐渐淡出，减少车辆经过这些位置时的突然闪现。
- 更新飞度、雨燕等车使用的三组引擎录音及其循环衔接方式，减少持续加速和收油时的快速颤音。车辆物理与联机协议保持不变。

## v3.0.1 · 联机驾驶与轮拱修正

[Windows x64 增量补丁](https://github.com/StoneLzy/SimGT/releases/download/v3.0.1/SimGT-v3.0.1-Windows-x64-Patch.zip)　·　[Apple Silicon Mac 增量补丁](https://github.com/StoneLzy/SimGT/releases/download/v3.0.1/SimGT-v3.0.1-macOS-arm64-Patch.zip)　·　[更新步骤](https://github.com/StoneLzy/SimGT/blob/v3.0.1/Docs/Combined.md)

有 v3.0.0 正式版即可直接更新，车库和存档继续使用。**联机前请所有人升级**，新版房间使用第 7 版协议。

- 客机自己的车用与单机相同的 240 Hz 物理计算、画面插值和手柄反馈。修正延迟、丢包和短时卡顿造成的直行横移。短促的转向、换挡和踏板操作会随之后的输入重复发送。
- 房主按各车实际驾驶时刻确认输入，继续负责碰撞、出界救援、处罚和计时。尾流、接触或长时间断流仍可能改变车辆轨迹。
- 保时捷 963 和法拉利 499P 的前后轮拱移除多余黑色内衬。更新两车的原厂与改装缩略图。919 Hybrid 保持原样。
- 沿用 v3.0.0 预告的剪辑和原声，重拍两车出镜的 16 个镜头。下方预览与原片链接均已更新。

## v3.0.0 · 纽博格林与指挥生涯

![纽博格林北环，车群并排入弯](Media/Light/Nordschleife-v3.0.0.jpg)

[观看实机预告 · 480p](https://github.com/StoneLzy/SimGT/releases/download/v3.0.0/SimGT-v3.0.0-Preview-480p.mp4)　·　[下载 1080p60 原片](https://github.com/StoneLzy/SimGT/releases/download/v3.0.0/SimGT-v3.0.0-Trailer-1080p60.mp4)　·　[下载 v3.0.0 原版](https://github.com/StoneLzy/SimGT/releases/tag/v3.0.0)

## 三条路线，三种跑法

在 5.148 公里的纽博格林 GP 赛道练重刹，沿 20.832 公里的北环穿过林地和卡鲁塞尔弯，再把两段连成 25.378 公里的 24 小时赛布局。三条路线都支持昼夜变化和动态天气。

## 车库

- 三菱 Lancer Evolution III GSR、IX MR、Final Edition，以及改装车商店专属的 Evolution IX 宽体版。
- 日产 Fairlady Z 432 与 Fairlady 240Z Wide、马自达 Autozam AZ-1、丰田 Prius。
- 三台耐力赛车加入阵容，分别是 Mazda 787B、Ferrari 499P 和 Porsche 963。
- Ferrari 296 GT3 增加 69 号车队涂装。Altezza RS200 Z Edition 增加 700 PP 以上的「咬地鲨」改装方案，保留其他原有方案。
- 重新制作 Prius 前后灯组，调整车库缩略图照明、座舱后视镜和部分车辆的发动机声。

## 驾照与指挥生涯

- 从主页进入「指挥生涯」。在五个阶段、15 站比赛中培养车手，途中可下达追击、防守和进站指令。赛前提供轮胎建议，耐力赛还可查阅策略建议。
- 标准和大师驾照各 50 项。按键后开始倒计时，看完演示可直接挑战。新增领证动画和奖励车提示。
- 单机发车可调整起步位置。车手能力与领跑集团的竞争节奏随难度变化。
- 新增可选的「幽灵通行」。车辆接近相撞时才虚化，分开后恢复。默认保留车辆碰撞，联机由房主决定。

## 驾驶与画面

- 调整键盘转向、油门及制动的响应，手柄可选振动强度。追车镜头的跟随松紧可以单独调节。
- 车手名牌显示名次，发车前隐藏。调整计时与天气文字的描边和阴影，拓宽追车后视镜边框。
- 不同车型使用各自的油箱容量。进出维修区按限速线切换自动驾驶镜头。干净圈和非标准圈分别保存最佳时间，新增罚时提醒和离开赛道后的救援倒计时。
- 调整云层和光照过渡，回放增加低位转播视角、远距离跟拍和多车构图。

## 赛道景观与界面

- 重新布置纽堡林地和 GP 赛道设施，减少远处树冠闪烁。北环和 24 小时赛布局的默认小地图缩小，连续弯的线路更细。
- 入弯、弯心和出弯提示沿赛道白线显示，部分高速弯只标弯心。轮胎图示同时显示温度和剩余胎面。
- 修正播放器、工坊和部分菜单图像偏亮。封面每 20 秒转一圈，暂停时停在当前角度。

## 安装与存档

**Windows x64**　同时下载同版 Player.zip 和 Data.zip，解压到同一空目录并合并同名的 `Combined` 文件夹。运行 `Combined/SimGT-Combined.exe`。

**Apple Silicon Mac**　把 `.dmg` 和 `.002.dmgpart` 两卷保留原名放入同一文件夹，打开 `.dmg`，将 SimGT 拖入「应用程序」。本地签名，未经 Apple 公证。

**存档与联机**　可沿用已有的 4.4.0 存档。新建本版存档时优先导入 v2.2.0 Beta 进度，其次查找单机 v2.1.0。旧存档保留。联机请使用相同版本。

**开发者**　解压 `SimGT-v3.0.0-Source.zip`。将两份 Unity 资源包放在同一目录，首次打开 Unity 前在工程根目录运行 `python3 Tools/restore.py --from-dir /path/to/packs`。版本为 Unity 6000.6.0f1。玩家无需下载源码和 Unity 资源包。
