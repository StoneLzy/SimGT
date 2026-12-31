# SimGT NX · 初代 Switch 的基准与移植依据

<a id="nx073"></a>
## 0.7.3 · 驾照 100 课与首课实机验收

2026-12-31，`simgt-nx` 代码 `ac3c8c5`。Mac `Switch/tests/mac.sh --features` 全过；现场连接自己的初代 Switch，并确认 Park 后执行 `sg-school`，结束回 Park、手柄断开。未启用实况录像或读取玩家档。

| 首课（指定 Fit 1.5S；停车框 222–240 m） | Switch 实测 | 隔离档冷读结果 |
|---|---:|---|
| 观看示范 | 13.446 秒；停在 223.246 m | 无成绩，175,000 CR |
| 只加速、越过停车框 | 12.404 秒；至 240.092 m 判失败 | 无成绩，175,000 CR |
| 重试，以参考控制驾驶（正常学员结算） | 13.446 秒；停在 223.282 m，金牌 | +4,900 CR，179,900 CR |
| 再跑一次 | 同一成绩 | +0 CR；原车 R34、奖牌、余额不变 |

首课端到端取自 `Builds/NX/live/20261231-201201-673007/{school.csv,school-*.png,frames.csv,screens.csv}`，3,850 帧、7 张 1280×720 原生界面图；课内场景 540p。Mac 同样按真实前台顺序验证；另以实际 240 Hz 仿真跑完标准 50 + 大师 50 课，100 个真实金牌结算，10 个阶段、20 份证书赠车及重复考试、读档验证；不是 100 次人工或真机游玩。固定输入，非帧率测量。v7 存档为原 v6 追加驾照区，v1–6 迁移和未知版本拒写在现有回归中验证。


测量日期为 2026-12-31。设备是个人的一代续航版 Switch。启动环境为 Sphaira 1.4.1，系统菜单进入完整应用模式，掌机显示。数字按来源分为本机测量、从资源计算的大小、已发表的经验和待验证实验。适用范围到这台机器、这次构建和采样路段为止。首轮未记录系统频率、温度与后台插件。0.2.3 起有时钟采样，0.2.5 起另采样供电类别与温度。

## 第一轮实机结果

首轮 M0、M1 均为 0.1.0。按时间取了 11:46:43、11:46:55、11:47:33 三张系统截图。拍摄时设备实际使用的相册目录为 `emuMMC/SD00/Nintendo/Album/2026/12/31`。原图与对应 NRO、ELF 保存在本机 `Builds/NX/SD-0.1.0/`。工具从 devkitPro 的 libnx 读取字模，按 16×16 网格匹配。三张原图在阈值处理后均逐格吻合。

| 证据 | 观察 | 能据此做的决定 |
|---|---|---|
| M0 控制器 | 左摇杆 X −20997、Y +25154，A 计数 1，ZL 和 ZR 同时为开，下一张均归零 | 输入链路可用，驾驶版还需验证转向曲线和油门 |
| M0 进程 | APPLICATION，3189 MiB 进程额度，3183 MiB 原生堆范围，允许核心掩码 0x7 | 以实际进程为起点。掩码允许 0、1、2 三个核心，不能推断三个核心一直空闲 |
| M1 运行时 | Mono AOT 初始化后原生堆范围 1579 MiB | 单独统计图形、C/C++ 和托管分配，避免把两边的堆当成可互换的闲置空间 |
| M1 结果 | 三组里程和末速都与 Mac .NET 对照吻合到显示的两位小数 | 保留原始 240 Hz 仿真，暂不改写轮胎和动力总成。尚未证明逐步或跨平台位级一致 |

### 每八步物理的墙钟时间

[原始记录](tests/handheld-0.1.0.csv) · [测试实现](m1/Physics.cs) · [原始仿真](../Assets/Scripts/Simulation/Session.cs)

| 筑波 R34 | 均值 ms | P50 | P99 | 最慢 | 里程 m | 末速 km/h |
|---|---:|---:|---:|---:|---:|---:|
| 单车晴 | 1.092 | 1.153 | 1.380 | 4.256 | 710.14 | 96.60 |
| 八车晴 | 9.806 | 9.668 | 13.038 | 13.424 | 650.18 | 48.32 |
| 八车雨 | 10.122 | 9.911 | 13.262 | 14.374 | 589.61 | 64.69 |

每场采用 AI 控制，排位起步，Stage 后预热 240 步，再计 900 组，每组 8 步。每场一共经过 31 秒模拟时间。P99 取升序第 891 项。2,700 组中无一超过 33⅓ ms，三场测量区间内 GC0 计数增量都是 0。采样时定期刷新文字，但计时只包围仿真步。单个测试只有 30 秒有效采样，未覆盖整圈、长时间热状态和切换比赛的峰值。

以 30 FPS 为实验目标，8 步对应 33⅓ ms。八车雨天的 P99 占该时段约 39.8%。串行剩余约 20.07 ms 还要容纳输入、渲染提交、音频、同步等。CPU 和 GPU 可重叠执行，不能用这个差值充当 GPU 预算，也不能把 8 步时间除以二声称达成 60 FPS。下一轮需同场记录 4 步或完整帧。

### 文件读取

[原始记录](tests/sd-0.1.0.csv) · [测试实现](m0/main.c)

| 请求 | 次数 | 有效吞吐 MiB/s | 单次最慢 ms |
|---|---:|---:|---:|
| 连续 4 KiB | 2048 | 10.11 | 6.911 |
| 连续 64 KiB | 128 | 32.06 | 5.419 |
| 连续 256 KiB | 32 | 60.99 | 6.502 |
| 置换顺序 64 KiB | 128 | 33.30 | 3.108 |

实测经过 Switch 的 sdmc 文件系统，每次计 lseek 和 read，剔除界面刷新，固定顺序读同一新文件开头 8 MiB。置换顺序按 73 步长遍历 128 块，保证块不重复。256 KiB 在这次样本中比 4 KiB 快约 6.03 倍。不同顺序的缓存状态、请求数量、对齐与后台干扰不同，不能把四个最大值排成介质延迟排名，或凭此认定随机读更快。

这次测试无法诊断放置已久的数据。需要对比时，只选择用户确认可读且有原始校验值的旧文件副本，先备份，跨不同文件区间采样，分开记录首读和重复读，以同样大小、对齐和调用方式交错测试。遇到短读或错误先停止。不要通过重写旧文件、填满盘、强制修复来验证猜测。Hekate UMS 在 Mac 上测到的是另一条链路。[Hekate 对 UMS 的说明](https://github.com/CTCaer/hekate) · [libnx 文件读取实现](https://github.com/switchbrew/libnx/blob/master/nx/source/runtime/devices/fs_dev.c)

任天堂建议 UHS-I 和 60–95 MB/s，这是选卡建议。60.99 MiB/s 约为 63.95 MB/s，单个热区的有效吞吐不足以证明整张卡健康。[任天堂 microSD 说明](https://www.nintendo.com/au/support/articles/which-microsd-cards-are-supported/)

## 内存和资源调度

### 已采用的办法

- M0 通过 svcGetInfo 查询进程额度，并读 newlib 堆起止地址。libnx 可继承加载器给的堆，也能自己申请。范围包含已用空间，不能当剩余量。mono-nx rel-3 自定义堆初始化，把约一半留给 Mono 并向 4 MiB 边界对齐。M1 与驾驶版可执行体大小不同，应分别测量。[libnx 初始化](https://github.com/switchbrew/libnx/blob/master/nx/source/runtime/init.c) · [mono-nx 堆划分](https://github.com/exelix11/mono-nx/blob/rel-3/native/shared/heap.c)
- 进入筑波前只取本场车辆和赛道。游戏本体、运行库和资源都在一个 NRO。转换器按原版 SGM3、SGD1 规则继承部件，使用当前选定的 Tour 车身。赛道按平面空间分组，超出 16 位索引范围时重排为局部批次。模型使用 24 字节交错顶点、16 位索引，在一块 GPU buffer 内分段存储。[源导入器](../Assets/Editor/MeridianImporter.cs) · [格式与打包](tools/pack.py)
- 用 256 KiB 标准库缓冲连续读取一个资源包，Zstandard 每块独立带校验。缓冲大小不等于每次底层请求长度。按块上传后复用解压缓冲，加载结束释放临时空间。先生成纹理 mip、编译着色器、画静态阴影，首次展示车辆后才进入驾驶。驾驶和重试不在应用层重新读取赛道、车辆与录音。运行时或驱动仍可能有延迟初始化。加载条按解压字节和阶段推进，不能当作剩余秒数。[加载实现](drive/renderer.cpp) · [Zstandard 接口](https://github.com/facebook/zstd/blob/dev/lib/zstd.h)
- 实机用图形 API 分配的驱动内部内存、交换链和对齐均需另外统计。减少分配尖峰应先观察峰值，避免一次性把解压包、转换后 CPU 数组、GPU 上传副本和所有 LOD 同时留在内存。为将来多车共享相同车身和轮胎几何预留资源表，按实例只传矩阵与材质参数。

### 从驾驶版 0.2.0 数据计算的静态大小

| 项目 | 大小 | 口径 |
|---|---:|---|
| 完整 NRO | 109,284,456 字节 | 可执行段、元数据、运行时、ICU 和资源 |
| 压缩赛道包 | 41,090,767 字节 | 569 个可独立校验的块，约 39.19 MiB |
| 累计解压 | 87,699,866 字节 | 最大单块 8 MiB，累计量不等于峰值 |
| 共用几何缓冲 | 48,755,520 字节 | 约 46.50 MiB，含分段补齐 |
| 表面纹理数组 | 约 37.33 MiB | 7 层 1024² RGBA8，含 mip |
| 天空纹理 | 约 10.67 MiB | 2048×1024 RGBA8，含 mip |
| 静态太阳阴影 | 名义 12 MiB | 2048² D24，驱动可能按 32 位存储 |
| 540p 颜色与深度 | 名义 3.46 MiB | 单份 RGBA8 和 D24，不含呈现缓冲 |
| 720p 颜色与深度 | 名义 6.15 MiB | 同上，像素数为 540p 的 1.78 倍 |

同一预算不能既把整个堆算作已用，又把其中分配的资源全部加一次。下一轮在运行时启动、解包、上传、进入驾驶、连续重试、退出时记录进程额度、原生分配峰值、托管存活量和显式 GPU 对象。驱动归属不明的差额单独列出。先看多次切换后高水位能否稳定，再决定要不要改 Mono 堆比例。

## 处理器、带宽和图形调试

1. 先核对应用模式、掌机或底座、固件、插件、系统设置和是否正在录屏。保留默认运行条件。重复同一个 AI 示范，分别记录前一分钟、连续行驶、热机与重试。M0 读取的是计时器和核心掩码，计时器频率不代表 CPU 主频。统计等待时须区分线程占用与墙钟时间。[libnx 的 svcGetInfo 定义](https://github.com/switchbrew/libnx/blob/master/nx/include/switch/kernel/svc.h) · [社区的逐线程实测方法](https://github.com/GustavoHenriqueRocha/guia-port-switch/blob/main/docs/08-medicao-de-frame-time.md)
2. 保持仿真顺序不变，优先分析 AI 配速、接触、轮胎与调用驱动的提交耗时。此前项目曾因重复全圈规划出现尖峰，已有等价优化。若加线程，先拆对当前 tick 无写入依赖的工作，记录同步等待。不要只根据核心数量硬绑线程或把 C# 全改成 C++。若要试 Neon，先定位连续批处理热点并比较每圈轨迹、速度和数值误差。[项目既有证据](../Docs/RingBench.md) · [Apple ARM64 ABI](https://developer.apple.com/documentation/xcode/writing-arm64-code-for-apple-platforms)
3. Mesa OpenGL 使用 EGL 和 glad，便于与 Mac 共用 GLSL。0.2.0 采用前向绘制，固定日光的静态阴影只生成一次。默认 960×540，切换到 1280×720 重建颜色与深度，HUD 仍按 720p 画。若同镜位升分辨率后帧时明显增加，优先对照全屏通道、透明覆盖与带宽。变化小也可能是垂直同步封顶或几何瓶颈，需要独立计时。[上游分辨率示例](https://github.com/switchbrew/switch-examples/blob/master/graphics/opengl/dynamic_resolution/source/main.cpp)
4. 用同一批顶点、同一镜头、同一输出尺寸对比 deko3d。它需要 uam 离线编译 DKSH、显式内存块和命令缓冲。先用围栏管理上传区复用，核对 CPU 写入和 GPU 缓存可见性。用管线时间戳、延迟读取结果分析 GPU，避免每帧等待 GPU 空闲。OpenGL 计时查询必须先检查可用性。只有确定驱动提交占比高且新后端同画面改善帧时，才切换默认管线。[deko3d Primer](https://github.com/devkitPro/deko3d/blob/master/Primer.md) · [uam](https://github.com/devkitPro/uam) · [社区双后端记录](https://github.com/GustavoHenriqueRocha/guia-port-switch/blob/main/docs/04-gpu-mesa-e-deko3d.md)
5. 在当前 devkitA64 镜像里已分别编译 Switchbrew 的 textured_cube、dynamic_resolution、deko_examples。它们仅验证工具和链接，未复制进卡或在主机上比较。图形版不能照搬 M0 的控制台输出。可在 GL 上叠加计时文字，诊断构建按需启用 nxlink，查看 EGL 日志、着色器编译和链接错误。现有程序未启动远程调试服务。[OpenGL 示例说明](https://github.com/switchbrew/switch-examples/blob/master/graphics/opengl/README.md) · [libnx 的 nxlink 实现](https://github.com/switchbrew/libnx/blob/master/nx/source/runtime/nxlink.c)
6. 录屏支持取决于宿主和应用模式。libnx 的手动录制初始化会申请 0x6000000 字节，即 96 MiB。自动录制模式不需手动初始化，当前程序没有申请这块缓冲。计时优先使用系统截图且在记录窗口结束后操作。[libnx applet 接口](https://github.com/switchbrew/libnx/blob/master/nx/include/switch/services/applet.h) · [系统录制说明](https://en-americas-support.nintendo.com/app/answers/detail/a_id/27540/~/how-to-capture-and-edit-gameplay-video-on-nintendo-switch)

## 开发者经验如何用于 SimGT

| 资料 | 公开说明 | 对项目的意义 |
|---|---|---|
| [《怪物猎人：崛起》开发者访谈](https://www.nintendolife.com/news/2021/06/feature_monster_hunter_rise_director_talks_re_engine_on_switch) | 因带宽约束调整为前向渲染，加入 ASTC | 已用前向路径。ASTC 需先查当前驱动是否原生支持，再与可用块压缩格式对照 |
| [GRID Autosport 移植团队访谈](https://www.nintendolife.com/news/2020/12/feature_feral_interactive_on_the_pleasures_and_pitfalls_of_porting_to_switch) | CPU 分析成本高，采用不同性能与画质档位 | 先在固定场景做可控切换，再决定档位 |
| [《巫师 3》开发者访谈](https://www.videogameschronicle.com/features/interviews/the-secrets-of-witcher-3s-lavish-switch-port/) 与 [GDC 议题摘要](https://www.gdcvault.com/play/1026635/-Witcher-3-on-the) | 纹理压缩、距离和 CPU 与内存取舍 | 商业版本的可用内存不能直接套在 Homebrew 上 |
| [Unity 与 Subnautica 团队](https://create.unity.com/creating-the-undersea-world-of-subnautica-case-study) | 调整资源装载架构解决内存与卡顿 | 把选定赛车和赛道作为一个可释放集合，在上场前装入 |
| [PPSSPP 的 Switch 移植笔记](https://github.com/hrydgard/ppsspp/blob/master/docs/switch.md) 与 [mono-nx 工程记录](https://github.com/exelix11/mono-nx/blob/rel-3/notes/writeup.md) | 前者用 Switch Mesa，后者记录了运行时与静态链接限制 | 保留 Mac 和 Switch 两个薄平台层，仿真和绘制策略复用 |

长加载画面本身不能证明某款游戏整关常驻内存。此处的赛前整包加载是由本场资产规模和实测读盘结果决定的设计。没有把《大乱斗》或《荒野》的内部资源调度当作已证实资料。

## 对齐 Mac 原版的时间点

**M3 单车稳定跑圈后，M4 八车之前**做首轮同镜位视觉对照。取 Unity 原版、Mac 上的 NX 渲染器和实机三列，固定车色、太阳、相机 FOV、里程和姿态。优先取维修区前后 3/4 视角、起终点围栏、第一弯和远景弯道。静帧比高光位置、车漆层次、轮胎接触、柏油与路肩。连续片段比远处闪烁、LOD 跳变和转弯卡顿。每次只改一项，记录时间与峰值内存。之后在八车、雨夜和底座模式重复。此前猜测的面数、提交数、容量和帧率全部不作为验收线。

## 单机版的画面目标

**初代 Switch 版《GRID Autosport》在实际比赛中的视觉质量**是 SimGT NX 单机版最终目标。SimGT 的 Mac 版仍用于对照车辆材质、镜头、赛道和原有美术风格。两者分开记录。优先比较掌机的画质模式，底座单独测。这里选择的对照条件是项目工作假设，尚未定下最终帧率上限或渲染分辨率。

Feral 团队公布的 Graphics Mode 以 30 FPS 配合最高细节，Performance Mode 以 60 FPS 为目标并降低细节。团队特别指出地面、阴影、反射和观众四项差异。[Feral 模式答疑](https://www.reddit.com/r/NintendoSwitch/comments/d5iu1y/comment/f0o35jf/) 团队公开答复掌机 720p、底座 1080p。这些数字不足以证明每个渲染通道都按同一尺寸计算。[Feral 分辨率答复](https://www.reddit.com/r/NintendoSwitch/comments/d5iu1y/comment/f0miky5/) 高清车辆贴图为可选内容，记录参考画面是否使用该包，尤其在电视模式下。[任天堂商店说明](https://ec.nintendo.com/NZ/en/aocs/70050000013972)

| 实机采样 | 观察内容 | SimGT NX 0.2.x 的起点 |
|---|---|---|
| 晴天跟车，起跑与直道 | 车漆和玻璃是否随周围明暗变化，后翼、车窗、贴花和尾灯在运动中是否清楚 | 天空反射与简化车身材质，需要补充环境变化和近景层次 |
| 中午弯道，车身压到路肩 | 阴影方向、车底接地、路肩高度、轮胎相对路面的运动 | 静态场景阴影和简化车底阴影。0.2.1 在同一发夹弯复测，尾灯中点往复位移明显下降 |
| 刹车区到弯心 | 柏油粗糙度、橡胶痕、白线和标志的远处可读性 | 已有地面贴图，现有实机视频中沥青明暗变化有限 |
| 高速掠过护栏和看台 | 栅网和树叶的闪烁、看台密度、景物突然消失、弯中视线连续性 | 有围栏、树木和看台。用连续片段检查远处细线与植被 |
| 多车起步与第一个弯 | 对手阴影、遮挡、车身细节切换、帧间隔和输入响应 | 0.2.x 仅单车。八车物理测量未覆盖多车画面 |

参照图优先使用同台设备实际行驶时的截图和原速短片，注明掌机或底座、游戏版本、画质档、可选贴图和车辆数。无相同赛道时，按视角、天气、车身占屏比例、速度和场景密度选择相似路段。每个场景同时留静帧和连续片段。系统录像用于观察运动，性能取自 NX 自己的帧日志。额外单列正在保存视频的帧。记录未测、差距明显、接近或达到及具体证据。当前没有同机 GRID 参考样本，不给出已经达标的结论。[Feral 官方画面](https://www.feralinteractive.com/en/games/gridautosport/switch/visuals/)

## 转弯抖动与录屏保存

### 0.2.0 实机视频

同一台机器 12:04:23 的 AI 视频有 886 帧，12:06:39 的自由驾驶视频有 890 帧。两段均为 1280×720，视频流分别约 29.53 和 29.67 秒。用 FFprobe 查媒体时间戳，匹配圈表数字，逐帧检测两颗外尾灯红色区域的中心。圈表是仿真时间。视频约 30 FPS 的采样无法直接反推出引擎帧率。

AI 视频第 3.73–3.90 秒，外尾灯中点的横向位置在约 687 和 679 像素间反复切换，连线角度变化约 0.2°。同一时段的圈表约为 0:24，足以在无人操控时观察到现象。数据见[短片逐帧记录](tests/turn-0.2.0.csv)。未用手动驾驶截取的单帧方向突变来判断物理异常。压缩和颜色阈值会影响亚像素读数。

旧版先绘制上次积分结束的车身，再用刚取得的帧间隔推进物理，镜头却已用新间隔更新。长短帧交替会让镜头和车辆的时间不匹配。0.2.1 在绘制前推进仿真，按原来的 240 Hz 同步更新 [ChaseResponse](../Assets/Scripts/View/ChaseResponse.cs)，在相邻两个物理状态间插值，轮胎角度跨圈、重置和切场景分别处理。显示姿态因此滞后仿真时钟一个物理步，约 4.17 ms。控制输入、车辆和 AI 物理未改。参照 [SimGT 原版镜头](../Assets/Scripts/View/Director.cs)、[原版姿态](../Assets/Scripts/View/RoadCar.cs) 和 [Unity 关于物理插值的说明](https://docs.unity3d.com/cn/2023.1/Manual/rigidbody-interpolation.html)。

### Mac 同一路线的帧间隔实验

用真实 AI 的第一圈 23.95–24.25 秒。下表是相邻两次显示时镜头相对车头水平角度的最大变化，保留了正常转向引起的变化。每组数字来自同一条仿真轨迹，所有节奏均为合成输入，不能据此声称 Switch 实机跑到对应帧率。[自动回归](tests/MotionTest.cs)

| 设定间隔，以 240 Hz 物理步计 | 平均 FPS | 0.2.0 | 0.2.1 |
|---|---:|---:|---:|
| 8 | 30 | 0.0282° | 0.0324° |
| 6 | 40 | 0.0256° | 0.0274° |
| 4 | 60 | 0.0193° | 0.0210° |
| 3 与 5 交替 | 60 | 0.3610° | 0.0208° |
| 4 与 8 交替 | 40 | 0.7049° | 0.0324° |
| 4 与 12 交替 | 30 | 1.3855° | 0.0425° |

另用 Mac CGL 实际绘制旧版 d529e42 和 0.2.1 的同一场景，蓝色 R34、540p 场景、720p 输出、默认跟车。交替输入 4 步和 8 步。在两组圈表恰好相同的连续 12 张图中，两颗外尾灯中点的相邻帧最大水平位移从 7.92 px 降到 0.27 px。[同圈表实测](tests/turn-comparison.csv) 结果只适用于这个短弯道和测试条件。旧版在均匀帧间隔时已经很平顺，改动主要解决长短帧交替时相机相对车辆往复移动。整圈 Mac 测试仍为 72.22 秒。下文补充同机视频对照。

### 首轮测量的局限

实机已能直接保存视频。系统保存的是按下之前最多 30 秒，这两段视频没有提供其各自保存阶段的帧时间。两个原文件各 19,663,240 字节，不能按 30 秒平均推断实际保存带宽或延迟。M0 只测了读取。现有结果不能在 SD 写入、系统线程调度、内存带宽、驱动或呈现等待中确定主因。[任天堂录屏说明](https://en-americas-support.nintendo.com/app/answers/detail/a_id/27540/~/how-to-capture-and-edit-gameplay-video-on-nintendo-switch)

这台设备的配置显示文件型 emuMMC，启用该环境时，系统内置存储镜像和相册目录可能同在一张 SD 卡。把目的地改为主机内存无法保证换用另一块物理介质。首先保持系统和存储设置不变，按[同路段对照步骤](README.md#日常联调)测量。[Atmosphère 的 emuMMC 说明](https://github.com/Atmosphere-NX/Atmosphere/blob/master/emummc/README.md)

0.2.1 每帧记录循环起点间隔、主线程运行时间、输入及系统消息、仿真与镜头采样、CPU 绘制提交、音频、交换缓冲、仿真步数、圈表、赛道里程和 GC0。每秒查询一次进程内存用量，不能代表带宽。主线程运行时间和内存查询失败时记 −1。交换缓冲可能包含垂直同步或其他等待，绘制提交可能被驱动阻塞，两者都不等于 GPU 执行时间。系统消息如有 93 则可辅助定位保存完成，未收到也不能推断没有保存。日志限定在预分配内存中，仅在打标并按 + 退出时新建文件。[采样实现](drive/trace.cpp) · [libnx 计数器](https://github.com/switchbrew/libnx/blob/master/nx/include/switch/kernel/svc.h) · [libnx 消息处理](https://github.com/switchbrew/libnx/blob/master/nx/source/services/applet.c)

### 0.2.1 掌机录像

12:27:35 这段 29.53 秒、886 帧。取两版录像中圈表 [23.95, 24.25) 秒的同一 AI 弯道，每版各 9 张，按 1280×720 原画面测两颗外尾灯中点。连续帧水平位移绝对值的中位数从 7.53 px 降到 0.08 px，最大值从 7.88 px 降到 0.35 px。这个弯道的往复摆动明显减轻，不能外推到所有镜头和路段。[两版视频采样](tests/turn-handheld.csv)

12:27:41 这段 4.93 秒、113 帧。在 FFprobe 视频时间戳 0.367 到 1.933 秒之间，12 个间隔平均只录到 7.66 张画面/秒，最长 233.27 ms。前后恢复到约 30 张/秒。HUD 圈表从 53.653 秒走到 55.028 秒。两段没看到 MARK，卡上没找到对应帧日志。录像时间戳只能量化录制端的现象。[视频逐帧数据](tests/save-0.2.1.csv)

### 0.2.2 掌机自动测试

2026-12-31 12:43，Sphaira 的 NXlink 接收并启动 109,314,664 字节的 NRO。Mac 经 nxlink 收到 14,279 帧，序号和微秒时间戳连续，包含计时线前的起步。未传画面。完整记录在本机 Builds/NX/live/20261231-124324-867002/，NRO 和 ELF 在 Builds/NX/0.2.2/。NRO SHA-256 为 `ea9b863b946426157c28561a0c89b8196d651b6c9134983711ba96fdac74fd7b`。未从 SD 独立回读这次网络传输的副本。

[整圈和分窗明细](tests/handheld-0.2.2.csv) · [保存前后逐帧记录](tests/save-0.2.2.csv) · [分析工具](tools/trace.py)

| AI 跟车 | 计时帧数 | 平均 FPS | P99 ms | 最慢 ms | 超过 40 ms |
|---|---:|---:|---:|---:|---:|
| 540p | 3655 | 50.61 | 34.05 | 34.42 | 0 |
| 720p | 2680 | 37.11 | 50.50 | 50.92 | 127 |
| 540p 对照 | 3655 | 50.61 | 34.07 | 34.31 | 0 |
| 540p 保存 | 3618 | 50.02 | 34.17 | 134.07 | 12 |

整圈只计第一圈起点后到下一次过线前的循环。平均帧率为帧数除以帧时之和，P99 取升序第 ⌈0.99 n⌉ 项。在 24 秒弯道标记后的两秒，540p 约 40.0 FPS，720p 约 27.5 FPS。用三维位置投影的外尾灯中点在 [23.95, 24.25) 秒的相邻帧最大水平位移分别为 0.264、0.281 px。这个几何量不含视频编码和像素阈值误差，不能和视频逐像素等同。保持 540p 为默认渲染尺寸，尚未稳定到 60 FPS。

第三、四圈在 53.319 和 53.324 秒打标，相差约 0.1 米。前五秒两圈都是 40.3 FPS。第四圈调用 [appletRequestFlushGamePlayingMovieForDebug](https://github.com/switchbrew/libnx/blob/master/nx/include/switch/services/applet.h) 用时 0.528 ms，返回 0。未收到消息 93，未查看本次相册，不能确认文件最终保存成功。

- 第四圈在请求后 0.916 至 2.451 秒连续 12 帧超过 40 ms，总长 1.535 秒，帧率 7.82 FPS。以相同相对时间筛选第三圈，52 帧约 33.20 FPS，最长 34.08 ms。两圈在标记后 10 到 15 秒均恢复到约 60 FPS。单次对照复现了录屏请求后的大幅掉帧。
- 这 12 帧中，帧均 127.88 ms，绘制函数墙钟 124.10 ms，主线程运行 3.43 ms，仿真 2.26 ms，交换缓冲 0.15 ms，回传阶段 0.18 ms。8 帧越过 120 ms 的物理追赶上限。GC0 未增加。帧日志先放内存，比赛中没有调用项目的 SD 写日志逻辑。
- 等待集中在绘制函数内。绘制函数可能等待驱动、GPU 或显示缓冲，尚未分辨。进程内存查询值全程为 3,261,488 KiB，不能说明瞬时带宽、SD 写速或实际工作集大小。下一轮先分段测量绘制提交，独立查询 GPU 时间和时钟。仅凭这些数据没有更换卡或修改系统频率的证据。

### 0.2.3 六圈对照

0.2.2 的 540p 多次出现 16.7 和 33.3 ms 交替，720p 有 127 个计时帧超过 40 ms，物理阶段均值约 1 ms。本轮保持 240 Hz 物理、资产、相机、阴影、分辨率和跑圈路线可比。下方列出测量设计与掌机结果。

- **A** 保留原有包围球裁剪和天空先画的顺序。**B** 把静态场景原有的索引按连续 512 个三角形分组，打包时计算各组包围盒。只跳过完全离开视锥的组，合并相邻可见范围，使用 [OpenGL 多范围绘制](https://registry.khronos.org/OpenGL/extensions/ARB/ARB_draw_elements_base_vertex.txt)。HUD 中的 draws 统计实际索引范围数。B 把天空放到通过深度测试的背景区域，减少被挡住的像素着色。[NVIDIA 深度剔除建议](https://developer.nvidia.com/docs/drive/drive-os/7.2.5/public/drive-os-linux-sdk-ea/embedded-software-components/DRIVE_AGX_SoC/Graphics_Programming/OpenGL_ES_Programming_Tips/ShaderPrograms72.html) 这份通用建议不能证明在本机一定加速。A 和 B 同时改了两项，如果成绩有差异，还要拆开复测才能归因。
- **六圈次序**为 540p A、540p B、720p B、720p A、540p B 对照、540p B 保存。同分辨率看计时帧、P99、超过 40 ms 的帧和最长连续卡顿。第五和第六圈在 53.3 秒对齐。结论限定于一次运行，不混合不同底座状态。若绘制提交量降低但帧时间未改善，保留 A，依据分段数据调整下一轮。
- **计时**把 draw 拆成准备、天空、赛道、车辆、合成、HUD 六段墙钟。profile 另用 [GL_TIME_ELAPSED](https://registry.khronos.org/OpenGL/extensions/ARB/ARB_timer_query.txt) 跨帧延迟读取绘制耗时。最多 16 个未返回查询，只取已经就绪的结果。原始 CSV 的 gpu_us 属于 gpu_frame 指向的较早帧，分析器先对齐再汇总。末尾未返回的查询或不支持计时的设备按缺测处理。GPU 时间不覆盖整个系统或呈现流程。
- **频率**每隔至少 100 ms 尝试通过 [libnx clkrst](https://github.com/switchbrew/libnx/blob/master/nx/include/switch/services/clkrst.h) 读取 [CPU Bus、GPU、EMC](https://github.com/switchbrew/libnx/blob/master/nx/include/switch/services/pcv.h) 报告值，单位为 kHz。clock_age_ms 为距采样的时间，−1 代表无可用数据。probe_us 记录轮询本身的墙钟开销。频率不代表利用率或实际读写带宽。
- **Mac 回归**使用同一路线和 30 Hz 固定输入，每圈含起步共 2,271 个循环。A、B 每帧平均提交约 658,557 和 510,885 个三角形，减少 22.4%。两档分辨率各抽 11 个时刻，在 HUD 之前比较 1280×720 输出，22 对均逐像素一致。两档下每帧的车尾投影和里程相同。资源包从 41,090,767 到 41,153,737 字节。[图像与回传测试](tests/bench.py)
- **实机日志回放**把 0.2.2 的 14,279 行步数重新喂给 Mac 上的 AI 和车辆模型，比较整数圈表与里程，最大分别差 1 ms 和 1 dm。这只验证保存的采样值，无法重现实机的驱动等待或证明逐位一致。[回放实现](tests/MotionTest.cs)
- **工具验证**用本机 nxlink 和回环接收端核对 NRO 全文、目标路径和 sg-profile 参数，再由 Mac 离屏程序接续运行，13,626 条回传数据与本地备份相同。用 Perfetto v60 重新读入 0.2.2 时间线，[连续卡顿查询](tests/stalls.sql) 找到从第 13,397 帧开始、持续 1.535 秒的 12 帧。模拟回传不验证 Switch 驱动、时钟服务权限或相册写入。

#### 掌机结果

2026-12-31 15:21，0.2.3，提交 f8ea42f，NRO SHA-256 为 `ae3769b51d075618e3aeff436c58a2f1057a954a0d2d780b3c5e4e757931f9c9`。Mac 经 NXlink 收齐 21,818 帧，Perfetto 复核 21,810 个已对齐的 GL 计时。六圈物理重放的最大差异为 1 dm 和 1 ms。完整本地记录在 `Builds/NX/live/20261231-152159-282426/`。从 SD 回读 0.2.2、0.2.3 的两个 NRO，与对应构建散列一致。两个备份 CSV 与网络记录逐字节相同。相册中确认有对应的 12:48:26 和 15:29:33 视频，分别为 895 和 896 帧。原件留在卡上，副本在本机 Builds/NX 下按版本保存。

[分圈与标记窗口](tests/handheld-0.2.3.csv) · [保存前后对照帧](tests/save-0.2.3.csv)

| 顺序与场景 | 计时帧 | 平均 FPS | P99 ms | 最慢 ms | 超过 40 ms | 平均 GL ms | 每帧三角形 |
|---|---:|---:|---:|---:|---:|---:|---:|
| 1 · 540p A | 3656 | 50.63 | 34.01 | 34.29 | 0 | 11.49 | 623002 |
| 2 · 540p B | 3840 | 53.17 | 34.00 | 34.25 | 0 | 10.46 | 484064 |
| 3 · 720p B | 2964 | 41.05 | 50.20 | 51.10 | 64 | 14.84 | 468517 |
| 4 · 720p A | 2680 | 37.12 | 50.50 | 51.21 | 128 | 16.45 | 615037 |
| 5 · 540p B 对照 | 3840 | 53.17 | 33.99 | 34.17 | 0 | 10.46 | 484090 |
| 6 · 540p B 保存 | 3796 | 52.54 | 34.03 | 133.30 | 13 | 10.59 | 479729 |

- B 的整圈吞吐在 540p 提高约 5.0%，在 720p 提高约 10.6%。540p 第二和第五圈的均值接近。24 秒弯道标记后两秒，540p 从 40.16 到 44.14 FPS，720p 从 27.50 到 29.76 FPS。540p B 仍有 505/3840 帧长于 22 ms，P99 几乎没变。每帧三角形平均值按实际时间序列统计，帧数更多的路段所占权重更高。
- 第六圈请求耗时 0.303 ms，返回 0。1.033–2.568 秒内连续 13 帧超过 40 ms，总长 1.535 秒，8.47 FPS。同一相对时间区间的对照圈 56 帧，36.13 FPS。主线程时间从 2.18 到 3.50 ms，绘制墙钟从 25.62 到 113.26 ms，其中合成阶段从 24.95 到 112.77 ms。GL 查询平均从 16.93 到 63.35 ms。合成墙钟包含驱动和缓冲等待，不能据此算出合成着色器的开销。
- 整次测试仅第 20911–20923 帧报告 CPU 1785 MHz、GPU 76.8 MHz，恰好对应慢帧。其余有效读数为 CPU 1020 MHz、GPU 307.2 MHz，EMC 始终为 1331.2 MHz。按帧延迟取回的 GPU 计时比墙钟慢帧更早上升也更早恢复，时钟采样有延迟，流水线上有先前提交的工作。观察到的时钟切换及 GPU 时间增长与卡顿高度相关。没有测量总线利用率或相册写耗时，无法排除 SD 或内存竞争，也不据此改系统频率。
- 最慢帧远少于总帧数的 1%，P99 会漏掉整段保存卡顿。持续跟踪最慢帧、连续慢帧长度和标记前后的时钟，区分日常驾驶和系统录像保存。

### 帧节奏和抗锯齿

2026-12-31 记录用户反馈。性能回归与开发并行。以 60 Hz 为例，每次刷新约 16.67 ms，接近 16.7 和 33.3 ms 的帧交替会影响观感。实机 CSV 测的是主循环间隔，不能代替显示器逐帧呈现时间。用同车、同路线、同机位比较每项代价，内容齐备后再定最终帧率与画质档位。[Unity 的目标设备性能测试建议](https://unity.com/how-to/best-practices-for-profiling-game-performance) · [帧节奏示意，适用于理解长短帧](https://developer.android.com/games/sdk/frame-pacing)

原版[合成着色器](drive/shaders.h)在高反差处混入四邻域均值，最细的栅栏和标线仍可能闪烁。评估边缘抗锯齿时先独立处理场景，HUD 始终在合成后以 720p 绘制。固定跟车画面，分别比较轮廓锯齿、远景细线、运动闪烁和拖影，配套测量 GPU 增量与 P99。优先保证输入和音频稳定，未指定强制算法。[AMD FSR 1](https://gpuopen.com/fidelityfx-superresolution/) 需要已抗锯齿的输入。[FSR 2](https://gpuopen.com/fidelityfx-superresolution-2/) 有时域抗锯齿，需要颜色、深度和运动矢量。当前没有运动矢量输出。未找到可用于一代 Switch 自制环境的公开 NSSR 接口。

### 0.2.4 独立混音与实机回归

2026-12-31 15:47，掌机，NRO SHA-256 为 `70cfa6414e7cf080e493b7474743bc98ea775674110914fbd1b8e21ef68a5aa6`。[六圈数据](tests/handheld-0.2.4.csv) · [保存窗口](tests/save-0.2.4.csv) · [音频线程](drive/DriveAudio.cs) · [设备缓冲](drive/audio.cpp) · [libnx audout](https://switchbrew.github.io/libnx/audout_8h.html)

- 旧版推进发动机循环时以每转计算，项目的 [PowerVoice](../Assets/Scripts/Simulation/PowerVoice.cs) 以两转计算。现复用桌面端 MotorDSP、Orders 和 Trackside，独立线程每块合成 480 帧，48 kHz 双声道，设备有四个 10 ms 缓冲。无音乐。新 NRO 为 120,028,844 字节。
- Mac 离线固定 R34 满油门从 2,200 升到 7,000 rpm，再单独维持 6,000 rpm。稳态最后两秒的主峰由 600 Hz 回到 300 Hz，与直六四冲程的点火频率一致。本机 Builds/NX/0.2.4 下的两段同响度 WAV 只含前七秒加速。未做主机扬声器听感验收。
- 新版 A/B 分别为 540p 50.63 / 53.17 FPS 和 720p 37.10 / 41.03 FPS。B 组 540p 两次均为 53.17 FPS。计时圈没有新增 GC0。正常驾驶采用 B。Mac 收到 21,808 个连续帧，Perfetto 复核 21,800 个 GPU 计时，AI 重放里程与圈表最大差异为 1 dm、1 ms。前台活动报告 23 次全部成功。记录目录为 Builds/NX/live/20261231-154725-537885。
- 最后一次采样累计 45,433 个音频块。audio_gap_us、audio_mix_us 是每段呈现间隔内最大的提交间隔和混音时长，audio_empty 统计发现在设备释放缓冲后队列为空的次数。全程未观测到空队列，不能排除其他时刻或系统混音阶段的变化。保存时连续 16 帧超过 40 ms，合计 1.85 秒，8.65 FPS。只将它用于保存时的图形性能测量，不从录像音量判断断音或解释正常加速听感。

### 0.2.5 掌机性能档对照

2026-12-31 15:58，提交 0243ad3，NRO SHA-256 为 `86cbb7857873b576caf59dd9b6cf41172fc9c8442d4bf28c2cf3d60f7dfff625`。同一台续航版掌机连接 Mac USB，应用模式，AI R34 单车筑波，B 绘制路径，未请求保存视频或在计时圈读回画面。[分圈记录](tests/handheld-0.2.5.csv) · [APM](https://switchbrew.github.io/libnx/apm_8h.html) · [配置表](https://switchbrew.org/wiki/PTM_services#PerformanceConfiguration) · [libnx 预置示例](https://github.com/switchbrew/libnx/blob/master/nx/source/services/applet.c#L12-L13)

| 顺序 | 内部分辨率 | GPU / EMC MHz | 平均 FPS | P99 ms | 最慢 ms | >40 ms 帧数 | 平均 GL ms |
|---|---:|---:|---:|---:|---:|---:|---:|
| 起始 | 720p | 307.2 / 1331.2 | 41.04 | 49.99 | 50.04 | 65 | 14.85 |
| GPU | 720p | 460.8 / 1331.2 | 53.73 | 33.37 | 33.54 | 0 | 10.45 |
| GPU 和内存 | 720p | 460.8 / 1600 | 54.05 | 33.37 | 33.42 | 0 | 10.33 |
| 降分辨率 | 540p | 460.8 / 1600 | 59.59 | 16.81 | 33.40 | 0 | 7.38 |
| 恢复 | 720p | 307.2 / 1331.2 | 41.04 | 49.99 | 50.05 | 65 | 14.85 |

- 共 18,899 帧，Perfetto 复核 18,892 个 GL 样本。Mac AI 重放最大偏差 1 dm、1 ms。五个计时圈各有 631–667 次时钟采样，CPU 均为 1020 MHz，测到的三个时钟都与目标相符。每圈单独重新发车，起终点因呈现时刻不同有帧级偏差。局部对照按帧起点选 23.50–24.75 秒弯道，五组分别为 34.05、49.60、50.40、60.00、33.95 FPS。
- 720p 同一场景提高 GPU 频率带来约 31% 增益，再提高内存频率约 0.6%。仅此一组数据不足以判断后者是否稳定可重复。540p 高档有 32 个间隔超过 20 ms，不能称为锁 60。完整数据在本机 Builds/NX/live/20261231-155841-449218。
- [PSM](https://github.com/switchbrew/libnx/blob/master/nx/include/switch/services/psm.h) 报充电类型 2，低功率。电池显示 99% 到 98%，[SoC 外部传感器](https://switchbrew.github.io/libnx/ts_8h.html) 计时段 32.6–36.1 °C。电池百分比不用于换算平均耗电。HOS 23.6 读取 PSM 扩展字段为 6 和 5000，电压值不可信，两列只保留在原始日志，后续版本记 −1。
- 底座的常见参照为 CPU 1020、GPU 768、EMC 1600 MHz。[sys-clk 频率表](https://github.com/retronx-team/sys-clk#capping)列出了该模块在不同供电下的上限。它和[临时覆盖](https://github.com/retronx-team/sys-clk/blob/master/sysmodule/src/clock_manager.cpp)是全局模块行为，不能用作本应用已获得这个档位的证据。[ReverseNX-RT](https://github.com/masagrator/ReverseNX-RT) 改变软件看到的模式，同样不能代替时钟读数。这轮只向应用的 Normal 档申请两种掌机配置，未使用超频模块。真实底座表现和整机瓦数尚未测量。

### 0.2.6 至 0.2.8 抗锯齿与画面回归

同一台掌机和同一辆 AI R34，筑波跟车。每版跑六圈 `--test aa`。原档的 GPU / EMC 为 307.2 / 1331.2 MHz，快档为 460.8 / 1600 MHz，CPU 均为 1020 MHz。第六圈恢复原档。表里的原版保留原有五点合成滤镜。新版同时改变护网和边缘滤镜，两项开销没有单独归因。20 ms 用于统计明显偏离 60 Hz 周期的主循环间隔。读回画面和系统录像保存都排除在计时实验之外。

- 0.2.6 把护网单独分组。相对一个像素的投影宽度，对周期网线的覆盖率做积分，混合后方实际场景，远处淡出。色调映射后、仪表前做短距离方向搜索。方法参考 [NVIDIA FXAA 白皮书](https://developer.download.nvidia.com/assets/gamedev/files/sdk/11/FXAA_WhitePaper.pdf) 和 [GPU Gems 采样与滤波](https://developer.nvidia.com/gpugems/gpugems/part-iv-image-processing/chapter-24-high-quality-filtering)。没有使用时域历史或新增全屏纹理。
- 0.2.7 在 540p 放大时保留双线性插值，仅以五个采样点按局部反差调整边缘。720p 保留方向搜索。拆开不透明和需要剔除像素的材质，让不透明几何有机会提前通过深度测试排除遮挡。[NVIDIA Tegra 图形建议](https://docs.nvidia.com/jetson/archives/r39.2.2/DeveloperGuide/SD/Graphics/GraphicsProgramming/OpenglEsProgrammingTips.html) 同时修改多处，不能将帧率提高归于某一处。
- 0.2.8 修正 Mac 离屏的可见性回归。上版在有无细分剔除的画面对照中有少量地表纹理采样差异。改用镜头投影和切平面计算像素足迹，显式传给 textureGrad。路面纹理坐标不变，仅用横纵重复率的均值估计贴图层级。540p 和 720p 各 11 对 HUD 前画面逐像素一致。此项对比的是可见性方案，滤镜对比另计。
- [离屏误差记录](tests/edges-0.2.8.csv)取 13 个固定 AI 时刻，参考为 2560×1440 上每个输出像素平均 2×2 样本。540p 和 720p 的全图亮度均方根误差分别下降 5.2% 和 14.6%，车身区域分别接近不变和下降 7.3%。起始 8 帧护网区域下降 18.9% 和 30.7%，其相邻帧误差之差的均方根下降 19.9% 和 33.6%。这组离屏代理指标无法代替实机运动观感或 GRID Autosport 的整体验收。
- 单独运行 `--test stills`，圈表经过 4.5、24、54.5 秒时，用相同车辆状态、镜头和光照渲染 540p、720p 和两种滤镜的四张图，仪表前读取 1280×720 输出。直接在 Mac 的结果目录打开 compare.html。禁止把这个过程的帧时间并入性能数据。

[0.2.6 实测](tests/handheld-0.2.6.csv) · [0.2.7 实测](tests/handheld-0.2.7.csv) · [0.2.8 实测](tests/handheld-0.2.8.csv)

| 掌机测试顺序 | 0.2.6 FPS / 超过 20 ms 的帧 | 0.2.7 FPS / 超过 20 ms 的帧 | 0.2.8 FPS / 超过 20 ms 的帧 |
|---|---:|---:|---:|
| 原档 540p 原版 | 52.59 / 538 | 54.21 / 422 | 53.13 / 500 |
| 原档 540p 新版 | 51.00 / 681 | 54.05 / 434 | 52.98 / 510 |
| 快档 720p 原版 | 53.67 / 462 | 55.49 / 330 | 54.64 / 392 |
| 快档 720p 新版 | 52.32 / 559 | 54.39 / 409 | 53.40 / 482 |
| 快档 540p 新版 | 59.09 / 69 | 59.66 / 27 | 59.39 / 45 |
| 恢复 720p 新版 | 37.96 / 1487 | 41.84 / 1240 | 40.15 / 1334 |

- 0.2.6，提交 9b550b6，NRO SHA-256 前 12 位 a592c9cc1b09。23,242 帧、23,234 个已对齐 GL 样本。快档 540p 新版 P99 为 33.30 ms，最慢 33.44 ms。原始记录在本机 Builds/NX/live/20261231-160557-805007。
- 0.2.7，提交 c46de90，NRO SHA-256 前 12 位 ca7519c99c44。24,293 帧、24,285 个已对齐 GL 样本。快档 540p 新版 P99 为 16.82 ms，最慢 33.45 ms。原始记录在本机 Builds/NX/live/20261231-161630-689467。
- 0.2.8，提交 06554a7，NRO SHA-256 前 12 位 b83a2353b105。23,857 帧、23,849 个已对齐 GL 样本。快档 540p 新版 P99 为 33.24 ms，最慢 33.51 ms。原始记录在本机 Builds/NX/live/20261231-162636-650824。

三版均无系统录像请求，18 圈的档位与时钟均通过[分析器](tools/trace.py)校验。Mac AI 重放各版里程与圈表最大差异为 1 dm 和 1 ms。0.2.8 快档 540p 开新版抗锯齿后，45 个长于 20 ms 的帧有 42 个在圈表 52.0 至 59.2 秒。最差连续约一秒为 50.32 FPS，始于 53.419 秒。统计遍历每个可能的起始帧，取覆盖至少一秒的最短完整帧集合，再求这些窗口里最低的平均帧率。圈表用于标识位置，统计窗口长度按实际耗时计算。

掌机 FAST 的手动入口和自动测试共用系统配置。自动测试验证了实机档位和恢复，L3 的手动操作仅做了 Mac 输入回归。手动入口不主动修改系统全局配置。底座验证要求系统同时处于 Console 与 Boost、配置为 0x10001 且采样时钟符合 1020 / 768 / 1600 MHz。见 [PTM 模式限制](https://switchbrew.org/wiki/PTM_services#PerformanceConfiguration)、[libnx APM](https://github.com/switchbrew/libnx/blob/master/nx/include/switch/services/apm.h)、[验证用例](tests/power.py)。底座样本目前只做过合成输入校验。

### 0.2.9 提前提交离屏绘制

本机 devkitPro 镜像内 switch-mesa 版本为 [20.1.0-5](https://github.com/devkitPro/pacman-packages/blob/master/switch/mesa/PKGBUILD)。[该版窗口实现](https://github.com/devkitPro/pacman-packages/blob/master/switch/mesa/switch-mesa-20.1.0-5.patch#L498) 在申请后缓冲时调用 [nwindowDequeueBuffer](https://github.com/switchbrew/libnx/blob/master/nx/source/display/native_window.c#L202)，可能等待可用缓冲区。试验在切换到窗口之前调用 [glFlush](https://github.com/KhronosGroup/OpenGL-Refpages/blob/main/gl4/glFlush.xml)，保留垂直同步、绘制顺序、场景和着色器。Mac 52 张测试图与 13 张参考图和 0.2.8 逐像素相同。

[实机记录](tests/handheld-0.2.9.csv) · 提交 fb538e2，NRO SHA-256 前 12 位 7740182e88e2。实机 23,866 帧、23,858 个 GL 计时。重放差异最多 1 dm 和 0 ms。原始记录在本机 Builds/NX/live/20261231-163657-507331。六圈时钟均通过验证。

开新版抗锯齿的原档 540p 从 52.98 到 53.01 FPS，快档 720p 从 53.40 到 53.42 FPS，快档 540p 从 59.39 到 59.41 FPS。快档 540p 的长帧从 45 个到 44 个，最慢连续约一秒由 50.32 到 50.17 FPS。GL 计时跨越两次提交，可能包含命令间等待，不能将其差值解释为着色器成本。实测提升很小，0.2.10 移除 glFlush。

### 0.2.10 和 0.2.11　掌机驾驶与动态分辨率

- 0.2.10（c3494a4）去掉额外的 glFlush，将不透明路面与需裁剪的表面分开，去掉静态顶点的冗余变换，缩小接地阴影计算范围。[六圈计时](tests/handheld-0.2.10.csv) 24,906 帧，24,898 个 GPU 样本。另用正常驾驶的配置跑[四圈](tests/driving-0.2.10.csv)，17,232 帧，不启用 GL 计时。标准抗锯齿下，掌机原档 540p 为 55.50 FPS，FAST 540p 为 59.95 FPS，FAST 720p 为 56.08 FPS，恢复原档后回到 55.50 FPS。FAST 540p 的 P99 为 16.76 ms，5 帧超过 20 ms，最慢一秒为 57.00 FPS。
- 0.2.11（6e59c76）用 [meshoptimizer](https://github.com/zeux/meshoptimizer) 的空间排序分组地形。117,930 个有向三角形不变，512 三角形批次的包围盒对角线中位数从 1118.4 米缩至 213.6 米。Mac 跑圈平均提交从 510,467 减到 453,866 个三角形，52 张测试图和 13 张参考图与上版逐像素一致。
- AUTO 参照 [Epic 动态分辨率的反馈与阈值设计](https://dev.epicgames.com/documentation/en-us/unreal-engine/dynamic-resolution-in-unreal-engine)。[项目的数值](drive/resolution.h)用本机采样校准。先以 540p 进入，冷却 50 帧且连续 24 个有效样本低于 6.1 ms 才升至 720p。连续两次高于 9.5 ms、单次超过 10.6 ms、长帧或超时则退回。丢弃上一个分辨率和过期样本，仪表保持 720p。
- [五圈实测](tests/handheld-0.2.11.csv)共 22,156 帧，22,149 个 GPU 样本。FAST 固定 540p、AUTO、固定 720p、AUTO、恢复原档 540p 分别为 60.00、60.00、56.42、60.00、55.89 FPS。两轮 AUTO 的 720p 占比分别为 47.84% 和 48.05%，每轮切换 6 次，切换帧均未超过 20 ms。固定 720p 有 263 帧超过 20 ms。这组是单车 AI，八车、底座和其他赛道需分别复测。

### 0.3.0 至 0.4.1　八车比赛和车手记录

[0.3.0 实测](tests/sprint-0.3.0.csv)与[八车成绩](tests/results-0.3.0.csv)来自 57c3c79。3.27 秒发车准备，冲线后继续模拟到车阵正式排名。掌机 FAST 540p 开标准抗锯齿，4,651 个计时帧，平均 59.44 FPS，P99 为 33.29 ms，最长 33.49 ms，最慢一秒为 51.29 FPS。无 GC0。八车名次和毫秒用时与同条件下的桌面 Session 一致。示范车 P5，82.089 秒。0.3.0 的 model 列是当时的槽位，0.3.1 起改记桌面模型 ID，跨版按 driver、名次、圈数、罚时和总时间核对。

0.3.1 的第 36 辆车切换后尚无物理步就被上报，样本作废。0.3.2 等到实际物理步再核对。首次实机图像流未收完整，未计为通过。0.4.0 将整图改为无损压缩并区分无进展超时和整图超时。0.4.1 在真机使用独立测试目录试购两辆同款、分别设置颜色、回读车架和余额、删除临时文件，并核对了[全部 67 款车](tests/fleet-0.4.1.csv)。每辆至少有一次物理更新。测试入口不打开玩家存档。

车手初始 175,000 CR。Mac 使用指定排名的结算测试，干净的一圈第一名 12,900 CR，两圈第五名且有碰撞 8,700 CR。验证重复调用只结算一次、未判定干净的发车圈不覆盖最佳、余额不足、写入失败回滚、校验错误和损坏保护。完整赛程计算用原有 Tests/Podium/run series 另测，16 轮均通过。上述数据未用来声称已在真机手动完成整个生涯。

### 同机画面对照和抗锯齿

2026-12-31 在同一台初代 Switch 的掌机模式取得《GRID Autosport》画质档参考。本体、1.10.1 更新及高清车身纹理对应的 SD 内容分别核对到 5/5、5/5 和 2/2。已实际进入比赛。记录安装状态，未单独检查运行时选择的每级贴图。1 张起跑线静帧和 10 张行驶截图仅存本机 Builds/NX/reference/grid-handheld。无需复制参考游戏的任何资产。对照页为 Builds/NX/reference/compare.html，模板在 [tools/reference.html](tools/reference.html)。

108 km/h 的 GRID 与 107 km/h 的 SimGT NX 直道样本中，前者有明显侧向投影，近处墙面和地面沿运动方向柔化，尾翼和后窗仍然清楚。后者的近景护网和路肩有更强的明暗断续，路面和车身的环境色变化少。取样约每 0.8 秒一张，场景、车辆和 JPEG / PNG 编码均不同。不能从这些画面推断具体算法、帧率和逐帧闪烁。接下来的内容制作分别检查护栏的距离过渡、路面层次、投影方向和车辆反射。[Feral 自述的画质档细节](https://www.reddit.com/r/NintendoSwitch/comments/d5iu1y/comment/f0o35jf/)

0.3.2 起 HIGH 将 [2× 多重采样](https://github.com/KhronosGroup/OpenGL-Refpages/blob/main/gl4/glRenderbufferStorageMultisample.xml) 与[同尺寸合成](https://github.com/KhronosGroup/OpenGL-Refpages/blob/main/gl4/glBlitFramebuffer.xml)、五点细线滤波结合。两档缓冲都报告 2 个采样后才显示 HIGH。[Mac 固定镜头误差表](tests/edges-0.3.2.csv)的 aa=0 表示 ON，aa=1 表示 HIGH。13 个固定时刻的参考来自 2560×1440 画面按 2×2 平均。起始连续 8 帧按相邻帧误差差值的均方根取均值。540p / 720p 的车身区域分别改善 10.2% / 33.0%，近处护网仅改善 1.2% / 5.6%。低于预先选定的 15% 目标，默认保留 ON。后续只有新内容、回退或不同方法才重开这一项。

[0.4.1 标准档](tests/sprint-0.4.1.csv)和[HIGH 实测](tests/quality-0.4.1.csv)使用同一 NRO（e2d9a00，SHA-256 前 12 位 049c3e12a489）、同一车阵、掌机 FAST 540p、无录像和读图。CPU / GPU / EMC 采样为 1020 / 460.8 / 1600 MHz，无缺测，结束时的配置均恢复至 0x20003。两档的[正式成绩](tests/results-0.4.1.csv)逐字节相同，0.3.0 记录的驾驶员名次、圈数、罚时和用时也完全吻合。两档 renderbuffer 都在真机回报了两个样本。

| 抗锯齿 | 计时帧 | 平均 FPS | 最慢约一秒 FPS | P99 毫秒 | 最大毫秒 | 超过 20 毫秒 | 超过 40 毫秒 |
|---|---:|---:|---:|---:|---:|---:|---:|
| ON | 4,649 | 59.41 | 51.15 | 33.31 | 33.45 | 49 | 0 |
| HIGH | 4,462 | 57.02 | 44.52 | 33.39 | 33.50 | 237 | 0 |

HIGH 达到均值和 P99 条件，但护网目标未达，长于 20 毫秒的帧也更多，维持可选。这里的平均值不表示锁定 60 FPS。实时运行次数可以从本机 Builds/NX/0.4.1/console.log 核对。

### 0.5.0　离线工坊

- 掌机测试版本 c2399b5，NRO SHA-256 前 12 位 4698d6cd6eb2。[购车和工坊测试](drive/DriverBook.cs)使用专用临时目录。真机在未购买的车上修改 B，复制到 C 再撤销。核对同一种软胎的账单只收一次，重载后检查当前设置、库存和余额，再以此设置进入八车发车阵列推进物理。随后[遍历全部 67 款车](tests/fleet-0.5.0.csv)。这次工坊在真机测的是逻辑，菜单按键在 Mac 对同一套原生桥接做测试。
- [Mac 按键回归](tests/workshop.py)在 R34 的 B 档设置一级 ECU 和 SS 胎。付款前保持 175,000 CR，付款后为 173,680 CR，丢弃第二次编辑后参赛，重启后直接进入自由驾驶。另测版本 1 / 2 迁移、未来版本只读、重复车架、试驾车买断保留设置、双槽与写失败回滚。共享参数的二进制布局与原有协议一致。
- [标准八车基准](tests/sprint-0.5.0.csv)仍独立使用原厂 R34。掌机 FAST 540p、标准抗锯齿下计时 4,647 帧，均值 59.400 FPS，最慢连续约一秒 51.148 FPS，P99 33.309 毫秒，最长 33.422 毫秒。50 帧超过 20 毫秒，0 帧超过 40 毫秒。721 次时钟采样完整，结束恢复 0x20003。[全部八车成绩](tests/results-0.5.0.csv)和 0.4.1 逐字节相同。本机原始记录位于 Builds/NX/live/20261231-175929-506619 和 20261231-180035-946446。整批结束已核对 Park 和手柄断开。

### 0.6.0　原版 16 个布局

版本 afbd95a，完整 NRO 894,545,976 字节，SHA-256 前 12 位 10242368d21e。场景包 791,798,354 字节。原版布局顺序沿用 Tracks.Code，三条 Eifel 线路共用几何，按 Scenery.Attach 的分组标志选择对应路面。路面、排水和声学数据由原版 Road 读取。手动驾驶、示范、最佳圈键和奖金均按所选赛道。

- [Mac 整圈](tests/all-laps-0.6.0.csv)在同一程序的 CPU 测试入口跑 16 场原厂八车单圈冲刺。共享 240 Hz 物理和静态起跑准备，128 个车手席位全部分类，0 次复位，筑波 8 个成绩与 0.5.0 实机记录相同。另在各站检查 4 车、标准难度、P3、16 米滚动发车和无碰撞。控制测试覆盖先取消选择再切到拉古纳塞卡，7 车两圈、标准、P1、12 米滚动，转入驾驶后退回车库。
- [真机逐站检查](tests/circuits-0.6.0.csv)在同一个进程从筑波开始，通过周末菜单选赛道，进入示范各跑至少 5 秒。第 17 次回筑波。每条校验长度、两个区段、维修区进出口和车位，保留 17 张画面及 5,216 行日志。计时包括赛道读取、解压、上传、阴影和 GL 同步。第一条是开机阶段的赛道段读取，不包含公共资源、阴影与初始化。其余换场在 0.633 至 2.855 秒之间。画面读回会阻塞，排除出帧率评估。此次没有进行 16 个真机整圈或实际进站测试。
- 所有场景复用 356,917,536 字节几何缓冲。车辆占 201,432,720 字节。起终两次筑波合计均为 247,118,232 字节。进程内存读数全程 3,261,488 KiB，包含系统预留，仅凭此读数无法排除泄漏。回传原件在 Builds/NX/live/20261231-181356-263785。0.6.0 结束时回到了车库，Mac 误请求 FPS 报告。已按独立图像测试复核数据，再通过车库控件核对返回 Park。0.6.1 调整最后一步和结果报告。

### 0.6.1　开发包与换场复核

- 测试时选用只读挂载 0.6.0 的独立 Dev 文件。普通包 894,545,976 字节，Dev 包 102,747,796 字节，NXlink 压缩前减少 88.5%。Mac 在打包前对本地原包和赛道资源分别做 SHA-256 全量校验。主机核对约定路径、头部和范围，再通过 [libnx RomFS](https://github.com/switchbrew/libnx/blob/master/nx/include/switch/runtime/devices/romfs_dev.h) 读取。主机不对整张 SD 做哈希校验。未修改启动器。上传入口来自 [Sphaira NXlink](https://github.com/NaGaa95/sphaira/blob/74f861ca2dc5690fc836c18a1f43b1dcdbc29b31/sphaira/source/nxlink.cpp)。
- [逐站记录](tests/circuits-0.6.1.csv)核对全 16 个布局及回到筑波，共 17 张原尺寸图。换场耗时 0.615 至 2.715 秒，含几何读入、提交和阴影，不含首次启动。结果页和日志确认通过。换场与取图会阻塞，排除在帧率测量之外。
- [独立八车测试](tests/sprint-0.6.1.csv)使用掌机 FAST、540p、标准 AA。4,647 个计时帧，平均 59.40 FPS，最慢连续一秒 51.14 FPS，P99 33.33 ms。50 帧超过 20 ms，均未超过 40 ms。[名次和用时](tests/results-0.6.1.csv)与 0.5.0 逐毫秒相同。实测 GPU 460.8 MHz，内存 1600 MHz，完赛回到 0x20003。两项在同一批次结束后回 Park 一次。

### 0.6.2　耐力赛和驾驶设定

- 来源为 [发车设置](../Assets/Scripts/Frontend/GridSetup.cs)、[进站与完赛](../Assets/Scripts/Game/Competition.cs)、[周末计划](../Assets/Scripts/Game/WeekendPlan.cs)和 [Session](../Assets/Scripts/Simulation/Session.cs)。临时轮胎来自该车架库存。只在工坊确认购胎，比赛内换装无需再次付费。进站计数、漏停处罚和补给时长均由原模拟计算。
- Mac 跑通预选轮胎、64 L 载油、关闭 ABS、手动升降挡、预约、换胎、取消、暂停与返回。直接检查了保留轮胎、最后一圈、取消或结束补给以及电车电量。原项目 `Tests/SimGT.Spec.csproj` 的 service、strategy、shifts、guidance、pitaccess、pitspeed 六组测试通过。另已重新编译 Online 测试项目。
- 筑波八车四圈，掌机 540p、FAST、标准 AA。真机收到 20,305 帧及进站、停车、出站、完赛四张图。八车各[有效进站一次](tests/stops-0.6.2.csv)，[名次及罚时](tests/endurance-0.6.2.csv)与 Mac 相同。总时间差值按名次排序为 0、0、0、0、+8、−9、+1、+1 毫秒。示范车 P7，337.238 秒。取图阻塞，不能据此计算稳定帧率。手动按键已做 Mac 回归，真机跑的是自动车手。完整 16 站长距离和人工驾驶仍需覆盖。

### 0.6.3　天气和时段

- 复用原项目 [Weather](../Assets/Scripts/Simulation/Weather.cs) 的湿度、路面积水、时段、起步轮胎和 [Sunlight](../Assets/Scripts/View/Sunlight.cs) 的太阳方向。渲染读取原项目大气查找表及 14 份夜景照明数据。车灯、雨线和环境反射采用简化实现，烘焙的阴影没有逐帧跟随昼夜移动。
- 真机同一地点做了[十次取样](tests/weather-0.6.3.csv)，覆盖 7 种天气选择和 6 种时间设置。每次仿真约 4 秒，首尾均为晴天正午。检查降水、积水、灯光和轮胎。Mac 同一固定时间首尾像素一致，验证了 42 组存档键值和旧版黄昏记录。取图测试不计帧率。
- [21 点暴雨](tests/wet-0.6.3.csv)八车筑波，掌机 FAST、540p、标准抗锯齿，5,299 计时帧。平均 56.55 FPS，最慢连续一秒 42.29 FPS，P99 33.37 ms，328 帧超过 20 ms，无超过 40 ms 的帧。[八车排名](tests/wet-results-0.6.3.csv)和 Mac 一致，最大时间差 2 ms。
- [晴天正午](tests/sprint-0.6.3.csv)相同设备和档位，4,649 计时帧。平均 59.41 FPS，最慢连续一秒 51.15 FPS，P99 33.32 ms，49 帧超过 20 ms，无超过 40 ms 的帧。718 次时钟采样完整，结束回到 0x20003。[全部八车成绩](tests/results-0.6.3.csv)和 0.5.0 逐字节一致。三项顺序完成后回 Park 并断开虚拟手柄。开发包及记录在本机 Builds/NX/0.6.3/，基于 cae4937。

<a id="nx070"></a>

### 0.7.0　锦标赛和 B-Spec

- 接入 [原版四站规则](../Assets/Scripts/Game/WeekendPlan.cs)、[各杯赛进度](../Assets/Scripts/Game/SeasonProgress.cs) 和 [车手成长](../Assets/Scripts/Simulation/TeamBook.cs)。报名记住车辆、车架、调校槽及难度。工坊保留借车试调。车手成长只在整场结算时写入。真实玩家驾驶记录与指挥分开。
- Mac 跑通全部 18 个组别的发车检查和一个四站连续赛季。俱乐部杯每站重读磁盘，累计 8、16、18、28 分。核对重复结算、弃赛、重置、训练和不同车架。旧 v1 到 v4 载入通过。菜单按键另检查切换杯赛、借车、工坊、攻防、暂停、重开和改为自驾。
- Switch 取到报名、驾驶、完赛三张图，并收齐 9,541 帧，含阻塞取图，不计帧率。在独立临时目录的存档中，[八车两圈](tests/cup-classification-0.7.0.csv)与 Mac 同构建逐毫秒相同。[完赛回读](tests/cup-season-0.7.0.csv)为 P5、8 分、190,700 CR、48 XP，个人发车和胜场均为零。本机构建 b5692c0 和回传原件在 Builds/NX/0.7.0/。本次取样尚未接入每场不同的对手状态。
- 原项目独立测试 `careers` 123 项、`pitwall` 178 项通过。`cups` 72 场、532 次发车全部完赛，1,807 项检查有一项未过。车库 ID 56 至 59 的四款 Lancer Evolution 只有开放杯资格。按原版保留分组。`team` 257 项有两项未过，原测试在头车进站完赛后最多推进 495 秒，两条长赛道的第二辆车仍在途中。保留原测试，另用 [NX 实际结算循环](tests/CupTest.cs) 和原版 Tracks.LapWindow 按距离检查。NN、NE 的末车分别在 525.274 和 653.436 秒完赛，头车成绩全程保持 8.647 和 16.673 秒。未改动比赛规则或原测试断言。

### 0.7.1　指挥生涯

- [指挥生涯](../Assets/Scripts/Game/CommandSeason.cs)和 NX 共用 WeekendPlan.ForCommand，由原版 [TeamCareer](../Assets/Scripts/Simulation/TeamCareer.cs) 决定 15 站的目标、解锁和晋级。按桌面版加载分赛道的参考速度和专业走线，正式比赛按场次调用 BriefDrivers。固定示范不消耗场次。存档 v6 包含场次和独立的生涯进度，支持 v1 到 v5 迁移。
- Mac 从新档连续完成 15 站，每站重读，获得 42 / 45 个目标并升到 5 级。首站重跑不再发首次奖金。另验证未解锁场次、临时无线电干预和松开恢复、中途退出、工坊和杯赛。原版单独的指挥规则测试 178 项通过，桌面脚本编译无错误，保留 ListeningRoom.cs 既有未赋值警告。
- 真机运行第一站并发送了一次追击指令。筑波 6 车，[完赛排名](tests/career-classification-0.7.1.csv)与相同 Mac 脚本一致，前五辆用时逐毫秒相同，末车多 1 ms。[临时档重读](tests/career-season-0.7.1.csv)验证了 3 个目标、4,500 CR 奖励、余额 188,900 CR、47 XP、第二站解锁、第三站仍锁定。统计 5,798 帧及 3 张图，不用于帧率分析。构建 1719192 和实机记录保存在本机 Builds/NX/0.7.1/。

<a id="nx072"></a>

### 0.7.2　中文仪表和独立界面输出

2026-12-31，分支 `simgt-nx`，构建提交 `8393673d67519d2ead2832d2f2cb002c30cd2fa1`。本轮验收范围是菜单、独立输出、比赛结算和生涯读档。原件在本机 `Builds/NX/0.7.2/`。接班流程见[交接文档](HANDOFF.md)。

- **代码与构建**。两端共用 [DriverDisplay.cs](../Assets/Scripts/Frontend/DriverDisplay.cs)、[ShiftDial.cginc](../Assets/Resources/FX/ShiftDial.cginc) 和桌面字形图集。Mac 的 `Switch/tests/mac.sh --features` 退出码 0。桌面脚本引用 Unity 程序集编译为 0 错误，1 个既有警告 `ListeningRoom.cs` 的 CS0649。没有在本轮完整构建 Unity Player 或通过 Unity 重编全部着色器。Drive、Dev 两个 NRO 均通过打包检查，实机从 Dev 版启动三次，使用卡上原版 0.6.0 的场景。
- **Mac 覆盖**。16 个布局各八车完赛，计 128 条记录。67 款车通过选车、短试及返回。核对 42 种天气和时段起步组合、十组气象画面、四圈耐力赛与八车停站、18 组杯赛发车和一个四站赛季逐站读档。指挥生涯跑完 15 站、42 / 45 项目标、等级 5，重跑未重复发首次奖金。旧档 v1–v5 到 v6、重读、未知版本保护、损坏回退通过。受测中文页面开启缺字检查。两种输出起始顺序均恢复到原尺寸。
- **实机界面**。掌机 `ui` 22 条记录，[16 张原始图片尺寸](tests/ui-screens-0.7.2.csv)。前 12 张依次为车库、选车、工坊两页、周末、驾驶、杯赛、积分、训练、生涯、驾驶 HUD、暂停，均为 1280×720。第 13–15 张为驾驶、车库、周末，均为 1920×1080。第 16 张恢复 1280×720。全程 3D 为 540p。用 [platform.cpp](drive/platform.cpp) 释放并重建 EGL 窗口表面、保留上下文，依据为 [libnx 窗口尺寸检查](https://github.com/switchbrew/libnx/blob/master/nx/source/display/native_window.c#L113-L123) 和 [devkitPro Mesa 窗口缓冲生命周期](https://github.com/devkitPro/pacman-packages/blob/master/switch/mesa/switch-mesa-20.1.0-5.patch#L548-L648)。在应用内变更输出尺寸只验证渲染路径，本批没有接入真实底座、电视或切换底座时钟。
- **八车冲刺**。`grid` 收到 5,098 条记录和 5 张图。筑波一圈，示范车 P5，82.089 秒。[实机八车成绩](tests/grid-classification-0.7.2.csv)与 Mac 同版本 `mac/all-laps.csv` 的 TC 组按名次对齐，逐车车手、车型、圈数、罚时、排名和毫秒成绩全部相同。
- **指挥生涯**。`career` 收到 5,750 条记录和 3 张图。首站 P1，90.233 秒。[六车成绩](tests/career-classification-0.7.2.csv)和 Mac 的名次、车手、车型、圈数、罚时一致。按排名的实机减 Mac 总时间差为 0、0、0、0、0、+1 毫秒。[临时档回读](tests/career-season-0.7.2.csv)与 Mac 相同，3 个目标、188,900 CR、47 XP，回读标记为 1。玩家正式档未参与。
- **结束状态**。一批 `ui grid career`，收齐 10,870 条连续帧记录和 24 张有效 PNG。三次 `Confirmed result`，最后虚拟手柄断开并 `Confirmed standby`，脚本退出码 0。全部记录 `docked=0`、`capture_rc=-1`，测试含阻塞图像回读，未触发系统录像，不用这组记录推算帧率、功耗或声效表现。后续框架及待验项见[单机路线](ROADMAP.md)。
