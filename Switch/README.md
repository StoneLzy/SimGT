# SimGT NX


**驾照怎么进：** 车库按 **B** → 比赛周末按 **右摇杆（R3）**。上下选课，L/R 换级别，Y 观看示范，A 挑战或在准备页起跑。结算页 A 重试、X 下一课、B 回选课。首课的绿色框要在框内停稳，越过红线即失败。借车、示范和失败不改变车库；只按原版规则发放改善奖牌奖励和证书赠车。[0.7.3 实测范围](BASELINES.md#nx073)
**赛道基准与个人计时：** 在选课页按 **X**，左右换赛道、上下换基准等级，Y 示范、A 挑战。基准板 **R3** 用自己车和调校自由计时；选课/基准板的 **−** 调整幽灵显示、提前量与分段对齐。普通模式不要按 + 进设置，+ 是退出游戏。

**0.7.8 驾照HUD与引擎声音修订版** · [实机及音频验收](BASELINES.md#nx078) · [北环路面新旧对照](BASELINES.md#nx076) · [启动提示词](START_HERE.txt) · [完整交接](HANDOFF.md) · [后续功能与验收](ROADMAP.md)。

一代 Switch 的个人自制软件移植项目。完整单机功能以当前 [SimGT 桌面源码](../Assets/Scripts/) 为准，每个构建记录提交号。与桌面版共用 [Simulation](../Assets/Scripts/Simulation)，图形、输入、音频和启动层独立。 [开发依据与实机记录](BASELINES.md)

## 项目目标

1. **稳定的单机版**。按[单机路线与验收](ROADMAP.md)覆盖桌面版的单机功能。最终实机比赛画面以初代 Switch 版《GRID Autosport》为基准，见[视觉对照方法](BASELINES.md#单机版的画面目标)。
2. **与 PC 版互通的联机版**。Switch 和 PC 玩家可以加入同一场比赛。

2026-12-31 记录。当前已接入中文菜单与分层 HUD。联机目标暂不做可行性评估或技术选型。先完成单机功能，保留必要的可运行性和可读性回归。功能完成后再集中做画面及性能优化，届时重点观察车身轮廓、护网、远处白线和运动闪烁，见[评测口径](BASELINES.md#帧节奏和抗锯齿)。

## 在主机上启动

1. 若正在用 Hekate 的 USB 大容量存储，先在访达推出 SD 卷，等卷消失、主机结束 USB 存储，再按平时的方式进入系统。不要在 eMMC 分区里找程序。[Apple 推出设备说明](https://support.apple.com/guide/mac-help/connect-storage-devices-mac-mchl027f1d66/mac)
2. 按住右肩键 **R** 打开一款已安装、可正常启动的游戏。选择用户期间保持按住，看到 Sphaira 即可松开。Atmosphère 默认用 R 选择应用接管。相册入口通常给小程序内存，驾驶版要求完整应用。若整合包改了快捷键，以 M0 的 `APPLICATION` 为准。[Atmosphère 配置](https://github.com/Atmosphere-NX/Atmosphere/blob/master/config_templates/override_config.ini)
3. 联机调试时停在自制软件列表。手动玩时选 **SimGT NX - Drive 0.7.8 Dev**。保留同一张卡上 `switch/SimGT-NX-Drive-060/SimGT-NX-Drive-060.nro` 供开发版读取场景。独立包只有一个 NRO，文件夹和文件使用相同名称。各版目录独立。不替换根目录 hbmenu.nro。Sphaira 扫描 switch 目录，优先按文件夹同名 NRO 识别。[Sphaira 扫描实现](https://github.com/NaGaa95/sphaira/blob/master/sphaira/source/nro.cpp)
4. 运行时和 ICU 初始化期间可能短暂黑屏，之后显示加载进度。正常进入车库可以按 Y 看示范，按 A 自驾。按 + 退出，Mono 版可能直接回 HOME。普通启动无需网络。只有使用 NXlink 传入测试参数时，程序才尝试连接发起测试的 Mac。相册和 Sphaira 自己可能记录截图和启动历史。

| 场景 | 控制 |
|---|---|
| 车库 | 左右摇杆旋转，右摇杆上下俯仰，按下右摇杆切自动转台，ZL/ZR 拉远或拉近，方向键左右循环车漆 |
| 掌机性能档 | 车库按下左摇杆 L3 切 STANDARD 和 FAST。默认标准（STANDARD），选择仅在这次运行有效 |
| 选车 | 车库按 − 打开 67 车列表。上下移动，左右或 L / R 翻页，A 选定，B 取消。X 查看价格，A 确认购买，B 取消。Y 切换同款车的不同车架 |
| 调校 | 车库轻按并松开 L。L / R 翻页，上下选项，左右调整，− 切换 A/B/C，Y 复制到下一套，X 撤销，R3 恢复原厂。A 保存并启用，B 返回。有新轮胎费用时再按 A 确认 |
| 比赛周末 | 车库按 B，L / R 快速选赛道。上下选项，左右调整，A 确认，B 取消。冲刺赛可选 1 至 12 圈，耐力赛 4 至 12 圈。可设 2 至 8 车、5 档 AI、发车位、静态或三种滚动发车间距、碰撞。自由驾驶可切换带速起步和油电轮胎消耗 |
| 天气和时段 | 在比赛周末页末尾选择晴天、多云、雨、暴雨、阵雨、转晴或动态天气。时段可选黎明、早晨、正午、黄昏、夜晚或昼夜循环。驾驶页按 Y 开关自动选湿地胎，保留原厂或工坊的设定 |
| 发车设定 | 在周末设置按 X 切换驾驶页，配置自动或手动挡、ABS、牵引力、稳定、转向、过弯和制动辅助。汽油车起步油量每格 1 L，电车每格 5%。临时选胎不写回车库 |
| 锦标赛 | 车库 B 再按 Y。L / R 切换杯赛，上下选项，左右调整，X 进工坊，Y 切换自驾或指挥，A 开始或续赛。− 查看积分和训练，R3 重置当前未完成赛季，需再按 A 确认。中途按 B 放弃本场，已完成站次保留 |
| B-Spec | 冲刺、耐力赛也可在驾驶页设置。A 在常规、追击、全力和节省间切换，Y 超车，X 防守，L 循环左、右和自动，进站同自驾。正式指挥可赚奖金、积分和车手经验，不计入个人圈速、发车和胜场 |
| 指挥生涯 | 车库 B 再按 −。L / R 选择章节，上下换站，Y 跳到推荐场次，A 开始。使用车库当前车和调校。临时干预时按住 R，再用 X 超车、A 跟车、方向键左右选线、ZL / ZR 刹车或加速，松开恢复。轻按 R 切视角 |
| 进站 | 按下右摇杆 R3 预约或取消，L3 循环库存轮胎或保留原胎。进入维修区后 R3 切换补给，正在加油或充电时 R3 提前结束。最后一圈可手动驶入。耐力赛需至少一次有效服务，进站空跑不计入 |
| 出发 | R 循环自由驾驶、八车冲刺赛 1 / 2 / 3 圈、计时赛和耐力赛。A 亲自驾驶，Y 看 AI 示范。结算后 A 重赛，B 回车库 |
| 驾驶 | 左摇杆转向，ZR 油门，ZL 刹车或停车后倒车，右摇杆上推油门、下拉刹车，L 手刹。手动挡 A 升挡、Y 降挡 |
| 驾驶中 | R 循环三种视角，X 回赛道，− 暂停或继续，暂停时 A 重新开始，B 返回车库 |
| 画质 | 方向键下循环 540p、720p、AUTO。驾驶或示范中按方向键左切 ON、HIGH、OFF。默认 ON，HIGH 需要两个渲染目标都支持 2× MSAA。界面独立输出，掌机 720p，底座目标 1080p |
| 诊断 | 方向键上显隐统计。短按截图键保存当前画面，+ 退出 |
| 帧时间记录 | 普通驾驶中按方向键右打标，按 + 正常退出时导出 CSV。未打标不写日志 |
| 离线测试 | 车库按 X 自动跑 540p 和 720p，0.2.10 起沿用所选性能档和抗锯齿。L + X 固定当前分辨率，跑对照圈和一次保存录像实验。B 中止或返回车库 |

0.7.2 开放全部 16 个赛道布局的自由驾驶、计时、冲刺、耐力赛和 18 个杯赛。自动示范使用同一个物理与排名系统。使用前向渲染、天空反射、静态日照阴影、简化接地阴影和项目的 MotorDSP。独立 NRO 内嵌全部场景，所有原厂车均可试驾。已可另购车辆并按车架保留四种车漆选择。动力、轮胎、悬挂、传动、差速器、空力和精调均可调整。外观套件的实际模型和完整涂装编辑器仍在移植。素材归属见 [来源](../Docs/Sources.md)、[录音](../Docs/Legal/Trackside.txt) 及 [权利说明](../NOTICE.md)。按个人实验使用。

## 车手记录

普通离线启动会载入 NX 专用车手记录。当前每张卡一个本地档，初始 175,000 CR。保存已选车辆、发车数、胜场、完成圈、有效圈和每款车各赛道、天气和时段的个人最佳。冲刺赛以正式排名结算，奖金与桌面版共用 [ShowroomStock](../Assets/Scripts/Game/ShowroomStock.cs)。碰撞或复位会影响奖励。初始拥有 R34，未收藏的车可自由试驾。选车器用 X 打开购买确认，扣款和交付共用 [Pilot.Order](../Assets/Scripts/Game/Collection.cs)。余额不足不会扣款。同款原车编号为 0，额外交付使用独立编号。当前格式最多保留 371 辆额外交付，买车时立即保存并回读。

两个交替文件为 `sdmc:/config/SimGT-NX/driver-0.zst` 和 `driver-1.zst`。出成绩、重开或切换驾驶状态、按 + 正常退出时才提交有变化的记录。驾驶中只更新内存，直接关进程可能丢掉尚未提交的变化。写完同步并回读校验。“已读取备份”表示仅旧槽有效，“只读模式”表示无法安全覆盖，“保存失败”表示本次写入未完成。遇到错误先备份两个文件。AI 示范不计成绩。通过 NXlink 运行测试时不读写玩家车手记录，体验存档请从列表正常启动。

0.5.0 沿用桌面版[工坊](../Assets/Scripts/Game/WorkshopSession.cs)。A/B/C 是每个车架独立的设置栏，单机直接使用当前设置。借车也能调校，首次购买会保留设置。轮胎费用按车架和配方计一次，同一车架的三套设置可共用已购胎。常规零件和预设沿用原版规则。空力件目前作用于物理，车身显示仍为原厂模型。0.5.0 当时使用格式 3。回退旧版前请备份两个档位，旧版无法读取新格式。

当前格式 v9：v7 加驾照、v8 加原厂基准、v9 加个人幽灵选项与关联回放。早期的生涯、车库和最佳成绩仍可读取；未知版本不强写。新个人最佳另存逐帧轨迹，备份进度请保留整个 `config/SimGT-NX` 目录，不要只拷两个 `.zst`。0.6.0 起可保存 2,048 个圈速组合。比赛周末参数在本次运行保留。

## 掌机与底座对照

3D 场景默认掌机 540p、底座 720p，运行期间分别记忆选择。0.7.2 在场景合成后独立绘制菜单与 HUD，掌机输出 1280×720，底座目标 1920×1080，申请失败尝试回退 720p。车库右下角“界面”显示实际输出。已在掌机验证测试窗口切换，真实底座热插拔及电视仍待验证。

以下时钟和性能命令为后续专项验证留档。选 FAST 后，开始驾驶或示范时才申请掌机 GPU 460.8 MHz、EMC 1600 MHz。暂停、回车库、失去前台、切换到底座或退出会尝试恢复。车库显示的是选择，驾驶中打开统计可看系统回报的 APM 档。实际时钟以自动测试日志为准。

在 Sphaira 列表使用 `python3 Switch/tools/live.py 192.168.1.10 --test power`，或在 Pad 等待页使用 [带画面确认的命令](pad/README.md) 并指定 `--test power`。仅在前台、掌机模式和已读回默认配置 0x20003 时，临时请求两组系统提供的掌机 APM 档。完成后恢复原档，B 取消、失去前台或正常退出时也会尝试恢复。无需修改全局时钟。发生拒绝、读数变化或缺失时，报告标为 unverified。通过采样到的 CPU、GPU、EMC 判断运行档位。充电类型和电池百分比不能换算成整机瓦数。

单机功能完成后，在真实供电底座上可用 `--test aa` 对照当前驾驶的画质，也可用 `--test power` 与 0.2.5 对比。整轮保持同一接法。底座不申请掌机档，报告只在读到 docked、Boost、0x10001，且采样 CPU / GPU / EMC 分别保持 1020 / 768 / 1600 MHz 时才标为 docked target verified。其它结果保留原读数。模式标志和 USB 连接本身都不能证明性能档。若底座改变局域网地址，先核对新的 Switch IP。

## 日常联调

功能阶段优先使用 [Pad 批次流程](pad/README.md)。按本次改动选择 ui、grid、fleet、tour、climate、enduro、cup、career、school、mastery、guides 或 roadgrain。ui 用隔离档依次取 12 张界面图，再取另一个输出尺寸的 3 张图和恢复后的 1 张图，场景始终为 540p。screens.csv 区分场景高度与实际输出。其余性能和录屏指令保留为历史工具，当前不作为默认流程。

已配对时可直接进入 [SimGT NX - Pad test](pad/README.md)，由 Mac 核对测试结果、HOME 焦点和列表，再完成下一次启动。跑圈时程序每 20 秒在前台报告活动，完成后恢复系统的空闲计时。测试等待页最多保活 15 分钟。未改全局亮度和休眠设置。

1. Switch 和 Mac 接入同一可信局域网，保持供电和唤醒。Sphaira 按 **Y → 网络 → NXlink** 开启，按 B 回到自制软件列表。上方 Wi-Fi 或以太网右侧显示 IP。隐藏时用 **Y → 主题 → 显示 IP 地址**。确认没有“小程序模式”提示。无需开启 MTP、FTP、USB 安装或后台传输，也不用 HDMI。[Sphaira 文档](https://github.com/NaGaa95/sphaira#building-from-source) · [菜单实现](https://github.com/NaGaa95/sphaira/blob/master/sphaira/source/ui/menus/menu_base.cpp)
2. 下面命令使用相邻开发环境提供的 [nxlink](https://github.com/switchbrew/switch-tools/blob/master/src/nxlink.c)。将示例地址换为主机**当前**的 IPv4。只定向发送到指定地址。首次创建该版本的目录，再次运行会替换同版本 NRO。不要在公共网络启用，结束后可以在 Sphaira 关闭 NXlink。
3. 每条命令对应一次启动。主机会自行加载并显示 LIVE，Mac 端逐秒更新。跑完后停在 TEST COMPLETE。手动 + 退出一般回到 HOME。下一次更换 NRO 再按住 R 打开游戏回 Sphaira。保留 mono-nx 的退出配置，同一进程再次初始化 Mono 存在崩溃风险。[上游配置](https://github.com/exelix11/mono-nx/blob/rel-3/native/aot/romfs/aot_config.ini)

```sh
# 默认只做分辨率对照。可加 --build 先完整重建
caffeinate -i python3 Switch/tools/live.py 192.168.1.10 --test laps
# 一次启动跑四圈，第四圈会请求保存一个系统视频
caffeinate -i python3 Switch/tools/live.py 192.168.1.10 --test suite
# 检查能否复用构建输入，跑六圈，最后请求一次系统录像
caffeinate -i python3 Switch/tools/live.py 192.168.1.10 --fast --test profile
```

| --test | 顺序 | 系统录像 |
|---|---|---|
| laps | 540p、720p 各一圈，在圈表 24 秒打标 | 不请求 |
| drive | 以驾驶入口的逻辑跑原档 540p、快档 540p、快档 720p、恢复 540p。固定新版抗锯齿，关闭调试面板和 GL 计时。保留测试条、时钟采样与帧日志 | 不请求 |
| save | 540p 对照、540p 保存，在圈表 53.3 秒打标 | 最后一圈请求一次 |
| suite | 先 laps 后 save，全程同一 AI、跟车镜头和车辆 | 最后一圈请求一次 |
| profile | A 540p、B 540p、B 720p、A 720p、B 540p 对照、B 540p 保存。约 8 分钟 | 最后一圈请求一次 |
| power | 720p 原档、提 GPU、再提内存、540p 同档、720p 恢复原档。约 6 分 20 秒 | 不请求 |
| aa | 540p 原档两圈、720p 快档两圈，每组原滤镜在前、新抗锯齿在后。再跑快档 540p 和恢复原档的 720p，均开新版。底座保持底座档 | 不请求 |
| auto | 快档 540p、AUTO、720p、AUTO，再恢复原档 540p。仅测单车 | 不请求 |
| fleet | 用独占临时目录验证购买、重复交付、颜色和重新载入，清理临时文件。按车库顺序试选所有车型，验证每辆都开始物理更新，回传五张图。每车只短暂启动 | 不请求，整轮不计时 |
| race | 八车一圈冲刺，540p FAST，抗锯齿 ON，记录八车正式成绩 | 不请求 |
| quality | 与 race 同条件，改用 HIGH。实测两档目标的采样数 | 不请求 |
| grid | 同一场冲刺，在发车、途中和结算回传五张带 HUD 的图 | 不请求，整轮不计时 |
| stills | 在护网直道、弯道和林荫直道分别冻结同一姿态，回传两档分辨率各两张 HUD 前无损图。0.3.2 起左边是 ON，右边是 HIGH。打开结果目录中的 compare.html 拖动比较 | 不请求，整轮不计时 |
| preview | 540p 一圈，单独回传 320×180 小图，最多每秒四张，更新 latest.png | 不请求，读回影响计时 |

profile 的 A 为旧绘制路径，B 细分可见范围并最后画天空。0.2.4 起正常驾驶和常规测试使用 B。结果页的 K TRIS 是计时范围内每帧平均的千三角形数。主机显示实测帧率和最长帧时，Mac 离屏测试留空。profile 仅在跑圈期间通过应用接口尝试防止自动休眠，完成、按 B 或正常退出时恢复，保留手动休眠。profile 只查询时钟。[libnx 应用接口](https://github.com/switchbrew/libnx/blob/master/nx/include/switch/services/applet.h)

0.4.0 起全尺寸测试图采用 Zstandard 无损传输。Mac 使用 Python 3.14 自带的 compression.zstd，较早 Python 需安装构建环境已有的 zstandard。普通计时没有像素读回，[程序](drive/lab.cpp)用 [libnx 回连](https://github.com/switchbrew/libnx/blob/master/nx/source/runtime/nxlink_stdio.c)发 CSV。Mac 在 Builds/NX/live/时间戳/ 保存 frames.csv、summary.csv 和 report.txt。若回传失败显示 LOCAL，不用马上退出。跑完后程序自动尝试在 SD 的 `config/SimGT-NX/nx版本号-*.csv` 新建备份，LOG FAILED 时按 + 重试。固定缓冲最多占 7 MiB，保留最近 32,768 帧。未完成时 Mac 已收到的记录仍可读。不要在同一次测试里改变底座状态或进入 HOME。

录屏实验通过 [libnx 的系统请求](https://github.com/switchbrew/libnx/blob/master/nx/include/switch/services/applet.h)模拟长按截图键。capture_rc 为 0 表示请求受理，−1 表示没有请求，−2 表示 Mac 测试。保存结果以系统相册为准。若主机提示 UNAVAILABLE，可在提示出现后手动长按，并在实验记录中注明。系统录像通常覆盖按下前最多 30 秒，帧日志能覆盖保存过程。[任天堂说明](https://en-americas-support.nintendo.com/app/answers/detail/a_id/27540/~/how-to-capture-and-edit-gameplay-video-on-nintendo-switch)

分析工具兼容 0.2.1 的手动标记。帧窗口按起始时间分组。整圈从圈表首次大于零开始，到计时重置之前结束。只报同机位、同分辨率、同模式的完整圈。thread 是当前线程运行时间，与墙钟阶段重叠。draw 和 swap 都可能包含等待。使用 [Perfetto](https://perfetto.dev/docs/getting-started/other-formats) 打开下列命令生成的本地 JSON，按 MARK 搜索或查看计数器。profile 自动生成 timeline.json。转换和以下命令均在本地运行。


```sh
csv=Builds/NX/live/20261231-124324-867002/frames.csv   # 示例，替换为本轮路径
python3 Switch/tools/trace.py "$csv" --summary summary.csv --perfetto timeline.json
# 安装了 Perfetto Trace Processor 的情况下，找最长的连续卡顿
trace_processor_shell query -f Switch/tests/stalls.sql timeline.json
# 只在 Mac 重放自动 AI 的物理步数，复核里程和圈表。无须启动图形或连接主机
Switch/tests/mac.sh --replay "$csv"
```

## 第一轮驾驶版实测

- 记录启动方式、分辨率、是否底座和运行版本。先在掌机模式保持系统设置不变。用 Y 开始示范，方向键上打开统计，至少跑过一整圈。第二轮在车库切换分辨率，再按 Y。避免在记录时切换视角或分辨率。
- 选择起终点直道、第一弯和回到起点三个位置，等统计刷新后短按截图。帧率和最大帧时约每秒更新，P99 口径是最近最多 300 帧。Sim 是仿真墙钟，绘制数和三角形只统计动态场景提交，不含一次性静态阴影、天空、全屏和 HUD。界面显示的是实际呈现循环耗时，不能当作纯 GPU 时间。物理每帧累积，最长追赶 0.12 秒。极慢帧有可能使模拟时间落后现实时间。
- 若启动或读包报错，保留屏幕提示、最后加载阶段、出现时间和操作。不要先格式化或反复重写卡。相册保存在 SD 时，重新挂载可在当前系统实际的 Nintendo/Album 下按日期定位。存到机器内存的截图可通过数据管理复制到 SD。[任天堂截图管理说明](https://www.nintendo.com/au/support/articles/how-to-manage-screenshots-and-captured-videos/)
- 第一次实机验证使用 M0/M1 0.1.0。M0 按 X 读取相邻的 M1 文件开头，M1 自动测单车、八车、八车雨天。结果页只显示，不落盘。0.1.1 增加截图权限请求和录屏支持状态，未主动开启录屏。M0/M1 不需要同驾驶版一起升级。

## 从 Mac 重建

这台主机是 Apple Silicon。默认从相邻的 Switch_Games_Devs/scripts/image 取固定 devkitPro 镜像，其他位置可设 NX_DEV_ROOT。Unity 6000.6.0f1 自带 .NET 8 SDK 8.0.318，可在 PATH 中提供等效 dotnet。AOT 用 Linux x64 工具，Docker Desktop 需要支持 linux/amd64。最终 NRO 是 Switch AArch64，不能直接运行 macOS 产物。[mono-nx rel-3](https://github.com/exelix11/mono-nx/tree/rel-3)

驾驶版还需要恢复项目本地的 Models、Radiance、Style 等资源。转换器使用 Python 3.11、NumPy、Pillow 和 zstandard。默认解释器在 .work/venv/bin/python，可用 NX_PYTHON 指向别处。Mac 图形回归需要 clang++、系统 OpenGL 框架和 /opt/homebrew 下的 zstd。所有命令从仓库根目录运行。

```sh
# 首次准备。只下载、校验项目本地依赖和 Docker 镜像
Switch/tools/bootstrap.sh

# 分开运行，也可以直接执行 Switch/build.sh 构建三个目标
Switch/build.sh host
Switch/build.sh M0
Switch/build.sh M1
Switch/build.sh Drive
Switch/build.sh Drive-fast    # 可选，复用上次成功构建的资源和静态模块
python3 Switch/tools/check.py M0 M1 Drive
Switch/tests/mac.sh
Switch/tests/edges.sh         # 在 mac.sh 之后，离屏渲染 2×2 超采样参考和测试画面
```

Drive-fast 总会重建托管程序集并校验结果。程序集、资源、打包与裁剪脚本、SDK、镜像、Python 库版本和缓存产物都符合预期才复用 AOT 和赛道包。之后在新目录编译原生代码并校验最终 NRO。未命中回退完整构建。live.py --fast 与 --build 分别调用快速和完整构建，不加选项直接验证并发送现有文件。

0.2.10 起只有 Switch 驾驶版的托管程序集关闭 [SDK 自动附加提交号](https://learn.microsoft.com/en-us/dotnet/core/project-sdk/msbuild-props#includesourcerevisionininformationalversion)。提交号另存为 Builds/NX/drive-revision.txt，避免只改着色器或文档也改变程序集散列。构建时有已跟踪的本地代码改动会另行标注，发布留档仍需同时保留对应的 NRO、ELF 和源文件。

host 跑 M1 的 .NET 对照。构建先使用 ILLink 对接 mono-nx 的 .NET 9 运行库，再生成 ARM64 静态模块。上游链接器会报告 IL2026 和 IL2100 等裁剪警告。每次改用新运行库或引入反射、动态加载、P/Invoke 时须重做实机测试。图形版使用原项目各赛道物理资源和自定义模型格式构建，无须 Unity Player。Docker 编译阶段禁网且不挂载 SD 卡。中间文件在 .work/nx，产物和工作目录指针在 Builds/NX。AOT 每次重新生成 ID，保留同一轮的 ELF 与 NRO 用于地址解析。

```sh
# 首次复制到空白子目录，拒绝覆盖。明确给出 USB FAT32 SD 卷
python3 Switch/tools/copy-new.py "/Volumes/NO NAME" Drive

# 只给出同版本 ELF 和已经减去模块基址的偏移
Switch/tools/symbolize.sh Builds/NX/SD-0.2.0/SimGT-NX-Drive.elf 0xb7c0

# 只解读 M0 / M1 的 1280×720 原始文字截图。其他画面需另行查看
.work/venv/bin/python Switch/tools/read-console.py Builds/NX/SD-0.1.0/11*.jpg
```

本机的 SD-0.1.0、SD-0.2.0、SD-0.2.1 目录是各次部署的本地留档，不随 Git 分发。第一版驾驶程序模块偏移 0xb7c0 已定位到 drive_frame。其他构建不要套用该地址。NXlink 传递日志和可选小图，不提供远程断点。

## 回归与状态

使用 `Switch/tests/mac.sh --features` 执行 0.7.2 的功能回归。两种输出起始顺序都要通过，受测页面缺字会失败。桌面固定步长结果用于规则、输入、计时和截图核对。实机验收见 [0.7.2 记录](BASELINES.md#nx072)。

[Mac 离屏测试](tests/mac.sh) 使用相同的 C# 物理、C++ 绘制代码和 GLSL，经 CGL 生成帧。用固定 1/30 秒的模拟间隔检查完整示范圈、两档分辨率、三视角、手动输入、暂停、复位、标记导出和异常资源包。另测六组渲染节奏下的跟车稳定性。输出在 .work/nx/mac。固定步长的 30 FPS 标记只描述测试输入。M0/M1 已实测，驾驶版 0.2.0 收到 AI 和手动两段实机视频。0.2.1 用同机视频复核了发夹弯。0.2.2 用 NXlink 在掌机模式自动跑完四圈。后续比赛、画质、车库进度和验收条件见[单机路线](ROADMAP.md)。见[分辨率与保存实测](BASELINES.md#022-掌机自动测试)。0.2.3 在同机跑完[六圈对照](BASELINES.md#023-六圈对照)，收齐 21,818 帧，Mac 重放和 SD 日志复核通过。
