# SimGT NX · 初代 Switch 的基准与移植依据

测量日期为 2026-12-31。设备是个人的一代续航版 Switch。启动环境为 Sphaira 1.4.1，系统菜单进入完整应用模式，掌机显示。数字按来源分为本机测量、从资源计算的大小、已发表的经验和待验证实验。适用范围到这台机器、这次构建和采样路段为止。未记录系统频率、温度与后台插件，不能称为标准频率基准。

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
