# SimGT NX 开发交接

**当前交接（2026-12-31 夜）：0.7.14 港湾主页已经实机验证，0.7.15 世界/地区地图已实际验证；0.7.13 已完整独立包上传并完成隔离实机涂装/外观件验收，另用等价的定时开发版复查车库与八车比赛。** 代码 `8318769`；实机结果为 P5/82.089s，540p 57.91 FPS/P99 33.38ms/0帧>40ms，原.11同一场58.03 FPS。新场景取自桌面实际的工坊、展厅及转台；掌机标准档720p R34约56 FPS（.12为41.66），最重车型48.64（.12为37.60）。镜头和环境是原版修复，非严格同场像素对照。全67车、16布局、100课和48基准已有早期证据，未声称全25页完成。M5 真机独立 VIN/车牌/轮圈/包围/尾翼/贴花/样式/重读通过，真实玩家档未参与。详见[0.7.13基线](BASELINES.md#nx0713)。

**继续开发**：用户已授权夜间自动推进，已结束MTP。实机上次确认 192.168.31.24、HOS 23.6.0；每批前重新确认页面，禁止盲发输入，每批结束回 Park。0.7.14 隔离 Mac/实机通过，865帧16图，真实港湾11站点、基础档案/设置/赏车，保持选车、VIN和余额；0.7.15 原版世界地图、意大利/日本/德国地区和16条赛道关联模式检查通过Mac与实机，1354帧/22图；首轮传输58%超时未启动，核对列表后重试成功。首期仍未补音乐、设置持久化、原版完整档案、玩家回放和摄影存档。保留 `Builds/NX/0.7.13-lab-base` 完整实机包，场景不变时可用 `NX_REUSE_0713=1` 进行短部署，禁止覆盖或删掉它。永久保留原0.6.0完整NRO、仍被依赖的0.7.11场景包。已获批准的 R3 声音共享修复 6b75a36，[PC独立音频交接](../Docs/EngineContinuity-R3.md)，不打包或修改PC玩家安装。保持240Hz、默认AA、独立720/1080p UI与中文，服从 [ROADMAP](ROADMAP.md)、每阶段磁盘清理规范；功能期维持性能基线，之后 Deko3D 专项。

## 历史交接：0.7.2

**截至 2026-12-31，0.7.2 验收通过，本轮停工。** 用户要求确认版本能跑通后交接，不再启动下一个版本。测试已退出，最后确认在 Park，虚拟手柄已断开。Park 会超时，后续接手时重新确认面前的设备和页面。没有需要接班者在后台看护的构建或比赛。

| 要找的内容 | 入口 |
|---|---|
| 现有功能、玩家按键、手动启动 | [Switch/README.md](README.md) |
| 下阶段建议顺序、25 个桌面离线页面和验收清单 | [ROADMAP.md](ROADMAP.md) |
| 本版结果、来源及历版实测 | [0.7.2 记录](BASELINES.md#nx072) · [从头查阅](BASELINES.md) |
| 掌机联调和故障恢复 | [Pad 操作手册](pad/README.md) · [批次脚本](pad/cycle.py) |
| 桌面资源、原版构建、素材权属 | [开发说明](../Docs/Development.md) · [来源](../Docs/Sources.md) · [NOTICE](../NOTICE.md) |

## 可以直接交给下一位 Agent 的说明

用户准备恢复开发时，可直接粘贴[启动提示词](START_HERE.txt)。仅做交接阅读时使用下面的说明。

> 你的工作区是 Mac 上的 `/Users/stonelzy/Personal/Games/SimGT`，分支 `simgt-nx`。先读 `Switch/HANDOFF.md` 和 `Switch/ROADMAP.md`，检查当前工作区，不要重置用户改动。0.7.2 功能代码为 `8393673`，后续交接提交仅含文档和证据。已经完成实机 ui、grid、career，最后回到 Park，无需重复跑。只有收到用户的开发启动指令后，再以同分支 SimGT 桌面源码为准补齐完整中文离线版，复用已有规则和测试。推荐从标准驾照第一课“停在框内”的进入、试跑、评定、重试、奖励和重读开始。优先功能，全部完成后才集中优化画面和性能。PC 互通只记录。按改动范围做 Mac 回归和一批必要的真机验收，结束回 Park，列清已验证和未知项。涉及物理操作或陌生主机画面时，通过助手提问通知用户，禁止盲发按键。

## 一、本轮究竟交付了什么

- **项目定位**。用户自己的 SimGT 桌面赛车项目，一代 Switch 续航版的个人离线自制程序。采用 Sphaira 运行 NRO。当前目标是原版完整单机功能、中文 UI 与 HUD、手柄可用性及可靠存档。用户把同机《GRID Autosport》画质模式作为最终视觉对照，不移用对方程序或素材。第二目标为 PC 互通，用户暂不要求可行性判断、设计或开发。
- **实际进度**。启动、共享仿真、单车与八车比赛已通。67 款车和 16 个布局可选。已接入车手记录、购车、独立车架、调校、天气与昼夜、轮胎油电与进站、18 个杯赛、B-Spec、训练和 15 站指挥生涯。菜单仍从车库切入。M5 车库扩展与 M7 玩法有缺口，M8 多数功能未移植。总进度按功能和证据报告，25 个页面工作量不同，不能按截图数折算完成百分比。
- **本版变化**。共用桌面中文词条、字形、仪表计算和换挡表盘逻辑。加入选车、工坊、周末、杯赛、训练、生涯等中文页面及驾驶 HUD。车手名牌、实时名次与间距、圈速、地图、车速与油电、胎压温度磨损、辅助状态、进站指令、2 km 天气雷达及 30 / 60 / 120 秒预报均已有展示。诊断项目、车型代号和用于识别的测试完成页仍有英文。
- **分层输出**。3D 先按独立档位成像，再合成到实际输出，最后绘制 UI。掌机目标 1280×720，底座目标 1920×1080，申请失败尝试 720p。3D 默认掌机 540p、底座 720p，可选 AUTO。逻辑坐标 1280×720，1080p 输出时按 1.5 倍绘制。字体和线条无需先降至 540p 再放大。默认保留现有 AA ON，未在本版变更性能目标。
- **实机边界**。只用掌机实测，应用内部完成 720p → 1080p → 720p 输出切换。真实底座、HDMI 显示、热插拔、持续性能、所有页面对齐、逐车逐赛道长赛和人工驾驶还需后续验收。不能把本次功能截图当作帧率证据。

### 能复核的结果

| 路径 | 0.7.2 结果 | 证据 |
|---|---|---|
| Mac 离屏 | 功能脚本通过。16 布局 × 8 车整圈，67 车短试，42 组起步天气时段，四圈耐力、18 杯发车与一个完整赛季，15 站生涯 42 / 45 目标。两种界面切换顺序、旧档迁移、损坏与只读保护通过 | 本机 `mac/features.log`、`mac/all-laps.csv` 等 |
| 掌机 ui | 12 张页面截图、3 张 1080p 图、1 张恢复 720p 的图，3D 始终 540p | [尺寸表](tests/ui-screens-0.7.2.csv) |
| 掌机 grid | 筑波八车一圈，P5，82.089 秒。八车逐毫秒与同版 Mac 一致 | [排名](tests/grid-classification-0.7.2.csv) |
| 掌机 career | 首站六车 P1，90.233 秒。六车排名一致，末车比 Mac 多 1 ms。重读 3 项目标、188,900 CR、47 XP | [排名](tests/career-classification-0.7.2.csv) · [重读](tests/career-season-0.7.2.csv) |
| 整批 | 10,870 条连续帧、24 张 PNG、3 次确认结果页，退出码 0。未请求系统录像，未使用玩家正式档 | 本机 `console.log`、各子目录 `frames.csv`、`result.jpg` |

桌面 Unity 脚本另行编译无错误，`ListeningRoom.cs` 仍有既有的 CS0649 警告。不等同于 Unity 编辑器构建、着色器编译和完整玩家运行。Switch 本轮跑的是 Dev 版。独立 NRO 已构建及静态校验，未在本轮单独启动。

## 二、从哪里接手

**先确认代码和资源。** 本次没有推送远端。优先让下一位 Agent 直接打开原工作区。`main` 和公开版标签不含本分支的完整进度。若换电脑，单独迁移本地分支历史、用户授权的原版资源与所需构建依赖。本机交接压缩包包含本分支相对桌面版的 Git 增量，不含桌面基础仓库、完整资源、SDK、NRO 和配对资料。

```sh
cd /Users/stonelzy/Personal/Games/SimGT
git status --short --branch
git log -3 --oneline
git show -s --format='%H %s' 8393673
git diff --stat 8393673..HEAD -- Switch Assets/Scripts Assets/Resources/FX
python3 Tools/restore.py --check
# 下面两条仅在保留了本机 0.7.2 归档时使用
(cd Builds/NX/0.7.2 && shasum -a 256 -c SHA256SUMS)
(cd Builds/NX/0.7.2 && shasum -a 256 -c evidence.sha256)
```

| 位置 | 内容与注意事项 |
|---|---|
| `Switch/` | 可追踪的移植代码、工具、测试、精简 CSV 与文档。`drive/version.h` 为版本入口，`tools/nxversion.py` 生成名称和 SD 槽位 |
| `Assets/Scripts/`、`Assets/Resources/` | 桌面规则、资源和共享代码。大文件多受 Git 忽略，先查 `Tools/UnityResources.sha256` 及 `UnityOverrides.sha256` |
| `../Switch_Games_Devs/` | 用户已有开发套件，绝对路径 `/Users/stonelzy/Personal/Games/Switch_Games_Devs`。`scripts/image` 指定镜像，`.local/bin/nxlink` 负责上传。勿用其他示例的启动脚本替代本项目部署 |
| `.work/nx/` | 本机 SDK、运行时、mono-nx、构建工作区、Mac 回归、配对和临时日志。不随 Git 迁移。`.work/nx/pad/` 含私密配对资料，勿打包或提交 |
| `Builds/NX/` | 默认输出会被下次构建覆盖。`drive-work.txt` 指向本机编译目录，`drive-revision.txt` 记录来源。`live/` 为每次测试独立目录 |
| `Builds/NX/0.7.2/` | 本轮冻结档。包含 NRO、配套 ELF、构建日志、字形、来源提交、源码选集、校验清单、`mac/` 与 `ui/ grid/ career/`。`source.tar.gz` 不含完整 Unity 工程和大型素材 |
| `Builds/NX/0.6.0/` | Dev 构建所需的原始完整 NRO，严禁当成临时缓存清理 |
| `Builds/NX/reference/` | `compare.html` 与 `grid-handheld/` 存有用户实机画质模式 1 张静止和 10 张行驶参考，仅供后续内部对照 |

**版本身份**。实机功能代码 `8393673d67519d2ead2832d2f2cb002c30cd2fa1`。归档 `commit.txt` 是构建提交，`handoff-commit.txt` 是后续文档提交。复核时以 SHA-256 和同轮 ELF 为准。重新生成的 AOT 标识可能不同。

| 归档文件 | 字节 | SHA-256 |
|---|---:|---|
| `SimGT-NX-Drive-Dev.nro` | 132,279,052 | `04045900da2d4533c08b48ffba61a8dffc9cd05fe70b21bea7d9686d58d3ec25` |
| `SimGT-NX-Drive.nro` | 924,077,232 | `b4014b7284059524d050ae92003c3706c6ca38fb8575b6f6d98fdca30c8e6b2c` |

### 换工作区时如何还原本地分支

`Builds/NX/0.7.2/SimGT-NX-0.7.2-handoff.zip` 包含 `Switch/START_HERE.txt`、本文、路线、证据、实机原图与 `simgt-nx-0.7.2.bundle`。同一工作区交给新 Agent 不需要导入。若迁移到另一份具有下述桌面基线的 Git 仓库，可在解压后按以下步骤导入。若目标已有 `simgt-nx` 或存在未保存修改，先核对来源和工作状态，不覆盖现有分支。

```sh
# 在新的基础仓库内执行，替换为实际解压位置
bundle=/path/to/simgt-nx-0.7.2.bundle
git cat-file -e 'b6f01a184771902df83b55ad336279eb0d752a38^{commit}'
git bundle verify "$bundle"
git bundle list-heads "$bundle"
git fetch "$bundle" refs/heads/simgt-nx
git switch -c simgt-nx FETCH_HEAD
git rev-parse HEAD
```

最后的提交号应与压缩包的 `handoff-commit.txt` 一致。导入后在仓库内阅读文档，相对源码链接以仓库结构为准。没有原版大资源时，按下面的说明从用户原有文件恢复。

## 三、开发套件和恢复顺序

以下是当前 Mac 的已用配置，升级前先保留可复现版本。详见 [bootstrap.sh](tools/bootstrap.sh)、[build.sh](build.sh)、[Mac 功能脚本](tests/mac.sh)。

| 层 | 已用工具 |
|---|---|
| 主机 | Apple Silicon M5、Clang 21、C++17、系统 CGL / OpenGL 4.1、Homebrew `/opt/homebrew` 的 zstd、系统 zlib、sips、caffeinate |
| 桌面与托管 | Unity 6000.6.0f1，随附 .NET SDK 8.0.318，项目 net8.0。`.work/nx/runtime` 中的 osx-arm64 .NET 9.0.23 供工具使用。mono-nx rel-3 固定 `fec057748af9121d5cf363e772e817908d57c191`，ILLink 裁剪、Mono AOT |
| 容器 | Docker Desktop 29.5.3。`devkitpro/devkita64@sha256:1fc388c3a0d34bd2045a6dadcb1020e069d5f876a187fd705de14b4440c00282`。Linux amd64 跑 AOT，arm64 链接与打包。编译容器禁网，无 SD 挂载 |
| Switch | devkitA64 r29.2-1、libnx 4.12.0-1、switch-tools 1.13.1-1、Mesa 20.1.0-5、glad 0.1.27-1、GLM 0.9.9.7-2、libdrm_nouveau 1.0.1-2、zlib 1.3.1-1。主线是 EGL / OpenGL 4.3 / GLSL。容器另有 devkitA64-gdb 14.1-1、deko3d 0.5.0-1、uam 1.1.0-1，没有在本版建立第二条图形后端或远程断点流程 |
| Python | 打包环境 `.work/venv/bin/python` 为 3.11，依赖 [tools/requirements.txt](tools/requirements.txt) 的 NumPy、Pillow、zstandard、meshoptimizer。联调环境 `.work/nx/remote/venv/bin/python` 为 3.14，依赖 [pad/requirements.txt](pad/requirements.txt) 的 PyNaCl、NumPy、Pillow。两套 NumPy 版本不同，分开安装 |

现有机器用下方第一组即可。缺少资源时参照 [Docs/Development.md](../Docs/Development.md) 用原版两个 `SimGT-v3.0.0-Unity-*.tar.gz` 和清单恢复。先保留本地改动，不在当前项目重新克隆公开标签。校验失败先查清文件差异，尤其是 `MenuGlyphs.bytes`、Courses、Models、School、Audio 和 Radiance。

```sh
export NX_DEV_ROOT="$PWD/../Switch_Games_Devs"
export NX_PYTHON="$PWD/.work/venv/bin/python"
export PATH="/Applications/Unity/Hub/Editor/6000.6.0f1/Unity.app/Contents/Resources/Scripting/DotNetSdk:$PATH"
dotnet --version
docker version
cat "$NX_DEV_ROOT/scripts/image"
test -x "$NX_DEV_ROOT/.local/bin/nxlink"
git -C .work/nx/mono-nx rev-parse HEAD
```

```sh
# 仅在新环境且缺少对应输入时逐项执行，按实际路径替换资源目录
python3 Tools/restore.py --from-dir /path/to/packs
python3.11 -m venv .work/venv
.work/venv/bin/python -m pip install -r Switch/tools/requirements.txt
python3 -m venv .work/nx/remote/venv
.work/nx/remote/venv/bin/python -m pip install -r Switch/pad/requirements.txt
Switch/tools/bootstrap.sh
```

`bootstrap.sh` 会下载校验过的 SDK 和运行时、检出 mono-nx 并拉取双架构镜像。已有环境无需重复执行。更换 Mac 或 IP 后需要重新确认配对来源和模板。不要把原机密钥或内含密钥的模块放进交接包。

## 四、从桌面源码到掌机的代码路径

按数据流读代码，优先复用 [Drive.csproj](drive/Drive.csproj) 已编入的源文件。Mac 离屏与 NX 共用 Drive 的托管状态和大部分 C++，桌面 Unity Player 仍是另一套呈现和生命周期。

| 改动对象 | 优先阅读 | 两端的约定 |
|---|---|---|
| 物理、AI、车况、计时和处罚 | [Simulation](../Assets/Scripts/Simulation/) 的 `Session`、`Vehicle`、`Tracks`、`TeamCareer`，桌面 [Competition](../Assets/Scripts/Game/Competition.cs) | 已编入全部 Simulation。保留 240 Hz 固定步长和原赛制。`FrameSampler.cs` 与 `View/ChaseResponse.cs` 负责取样和跟车，不能把绘制速度当仿真速度 |
| 启动、输入、主循环 | [Drive.cs](drive/Drive.cs)、[Weekend.cs](drive/Weekend.cs)、`platform.cpp`、`renderer.cpp` | `drive_input` 返回动作与 43 个输入槽，托管端处理菜单与比赛，`game.Write` 写出 `Weekend.Size`，`drive_frame` 消费。确认释放、长按、取消、暂停与焦点恢复 |
| 桥接与 UI | [grid.h](drive/grid.h)、[Instruments.cs](drive/Instruments.cs)、[instruments.h](drive/instruments.h)、[glyphs.h](drive/glyphs.h) | 最多 8 车，每车 40 个 float，索引 0 永远是玩家。排名、完赛、罚时、车型位于 36–39。尾部依次有比赛、进站、天气、指挥、生涯、仪表和雷达数据。修改字段需同步两端偏移、容量和测试 |
| 中文与仪表 | [DriverDisplay.cs](../Assets/Scripts/Frontend/DriverDisplay.cs)、[ShiftDial.cginc](../Assets/Resources/FX/ShiftDial.cginc)、`Drive.Caption`、`drive_words` | 从共享的纯逻辑取词条和数值。桌面 SGT3 字形图集经 gzip 解压成 R8 SDF。按每个缓冲区的 UTF-8 字节上限留终止符，避免半个汉字。受测路径用 `NX_CHECK_TYPE=1` 检查缺字 |
| 渲染 | [renderer.cpp](drive/renderer.cpp)、`platform.cpp`、`shaders.h`、`resolution.h`、`WeatherView.cs` | 先 3D 和抗锯齿合成，再以实际输出视口绘制 `hud::layout`。切换尺寸走 `selectDisplay`，保留 GL 上下文。不要让动态分辨率影响中文、菜单和按键提示 |
| 车库和赛事 | `NxGarage.cs`、`WorkshopMenu.cs`、`CupMenu.cs` 对应桌面 `Game/Collection.cs`、`WorkshopSession.cs`、`WeekendPlan.cs`、`SeasonProgress.cs`、`CommandSeason.cs` | 可直接共享的纯类型由 csproj 引用，依赖 Unity 的外层由 NX 适配。桌面规则优先，特别是借车、轮胎库存、独立 VIN、参赛条件、首次奖励和退出路径 |
| 存档 | [DriverBook.cs](drive/DriverBook.cs)、`WorkshopStorage.cs`、`SeasonStorage.cs`、[journal.cpp](drive/journal.cpp) | 由托管端组织逻辑记录，原生端负责磁盘和临时目录。存档版本与应用版本独立 |
| 声音 | `DriveAudio.cs`、`audio.cpp`、`Simulation/MotorDSP.cs`、`EngineOrders.cs` | 先确认音频块间隔、队列和实际听感。用户指出系统保存视频时会压低声音，不能用这段证明平顺加速时存在引擎故障 |
| 资源及构建 | `tools/pack.py`、`mesh.py`、`reuse.py`、`trim.sh`、`aot.sh`、`link.sh`、`check.py`、`linked.py` | 资产转换、缓存、裁剪、交叉编译、链接、NRO 检查、选择只读场景基础包。改资源同步检查打包输入、版本和回退路径 |
| 自动化 | `drive/lab.cpp`、`lab.h`、`trace.cpp`、`trace.h`、[live.py](tools/live.py)、`trace.py`、[sprint.py](tests/sprint.py)、[cycle.py](pad/cycle.py) | 测试 ID、启动实参、二进制字段、CSV 表头、截图片数、用例结束条件及验收断言保持一致。`ui` 是用例 21。先查旧用例能否覆盖 |

### 数据和存档红线

1. 普通离线启动每卡一个档，初始 R34、175,000 CR。`sdmc:/config/SimGT-NX/driver-0.zst` 与 `driver-1.zst` 两槽交替。当前 v6，最多 2,048 个最佳圈组合和 371 辆额外交付。比赛中先记内存，在结算、状态变更及正常退出时提交。购买等关键操作要保存并回读。异常先保全两槽，不能拿清档当修复。
2. 单机允许试驾、借车调校。A/B/C 是每个车架的三套独立设定，轮胎按车架及配方共用库存。按 [Tuning](../Assets/Scripts/Frontend/Tuning.cs) 和 [Competition](../Assets/Scripts/Game/Competition.cs) 核对，不能移植联机专属限额或自行加购车门槛。特殊赛事按各自桌面规则走。
3. 新字段先设计可回读格式，保留 v1–v6。未知版本只读，损坏可回旧槽。新版本需验证全新档、旧档升级、同版本重启、半写入、磁盘错误、重复结算、余额与车架一致性。不得把版本号简单改回旧值。测试使用 `drive_scratch` 或 Mac 的临时 `NX_DRIVER_DIR`，不让自动测试改动玩家进度。
4. 保持原桌面 Simulation 为真值。纯算法或枚举优先拆出两端共享的源文件，避免复制规则表、奖金额和 UI 文本。新增 Unity 资源或脚本一并保留 `.meta`，检查预处理符号、ILLink、AOT 和共享编译。新增反射、动态加载或 P/Invoke 必须验证对应实机路径。

## 五、恢复开发后怎样构建和验收

以下是交接给后续开发使用的命令，本轮已经完成，接手时不必为熟悉环境重跑。默认在仓库根目录运行。

```sh
# 仅当底层仿真或运行库有改动时，host 跑 M1 的 .NET 参照
Switch/build.sh host
# 正常功能回归，含资源转换、C#、C++、CGL 离屏和临时档
Switch/tests/mac.sh --features
# 只复核上一步已编译好的本机库时可缩小范围，修改源码后须先更新库
NX_CHECK_TYPE=1 .work/venv/bin/python Switch/tests/sprint.py .work/nx/mac ui grid career

# 生成当前独立包和 ELF。需要强制重建全部输入时换为 Drive
Switch/build.sh Drive-fast
python3 Switch/tools/check.py Drive
# 可选。只在具备精确 0.6.0 场景包时生成 Dev，cycle 选择 Dev 时也会调用
python3 Switch/tools/linked.py
```

- 首次验证 M0、M1 或升级运行库时，可单独执行 `Switch/build.sh M0`、`Switch/build.sh M1`，三个目标均已有产物后可用 `python3 Switch/tools/check.py M0 M1 Drive`。M0 检查应用模式、输入、内存和读卡。M1 验证 Mono AOT 与原物理。常规玩法改动跳过这两项。
- `Drive-fast` 总会生成托管程序集并校验缓存。输入及已有产物匹配才复用。未命中自动完整构建。`--features` 用来验功能。无参数 `mac.sh` 还含性能工具，后续专项使用。桌面原版独立测试入口为 [Tests/SimGT.Spec.csproj](../Tests/SimGT.Spec.csproj) 和 [Game/Checks](../Assets/Scripts/Game/Checks/)。共享文件改动后按 [桌面构建说明](../Docs/Development.md) 再验 Unity。`.work/nx/weather/UnityCheck.csproj` 是本机引用 Unity 程序集的辅助编译文件，迁移后可能不存在。
- 每个候选版本先核对 `git status`，单独提交本次代码，确认 `drive/version.h`，再构建并查 `Builds/NX/drive-revision.txt`。若有 `local changes` 应记录差异。检查缓存输入清单是否覆盖新增共享文件。别把未跟踪文件误当作已包含在提交。
- 本版 NRO 路径分别为 `sdmc:/switch/SimGT-NX-Drive-072-Dev/SimGT-NX-Drive-072-Dev.nro` 与独立包的 `sdmc:/switch/SimGT-NX-Drive-072/SimGT-NX-Drive-072.nro`。实机此次只上传了前者。NXlink 会覆盖同名版本，请用新版本目录保留回退。
- **Dev 依赖原始 0.6.0**。Mac 端要有 `Builds/NX/0.6.0/SimGT-NX-Drive.nro`，卡上必须原样保留 `sdmc:/switch/SimGT-NX-Drive-060/SimGT-NX-Drive-060.nro`。[linked.py](tools/linked.py) 校验 Mac 原包和 `circuits.pack` 两个 SHA-256，[scene_base.h](drive/scene_base.h) 在主机只读挂载。资源变更、卡上路径缺失、散列不符时，去掉 `NX_REUSE_060=1` 发送自带场景的独立包。不要改校验值凑合通过。

### 真机操作与故障恢复

首选现有 [Pad 联调](pad/README.md)。掌机按住右肩 R 启动一款游戏直到 Sphaira，确认没有“小程序模式”。本机使用 Sphaira 1.4.1，Y → 网络 → NXlink，回列表。无需 MTP、FTP、DBI、OBS、Hekate 或 HDMI。普通玩家可直接选 **SimGT NX - Drive 0.7.2 Dev**。要远程操作且模块没运行时，手动打开 **SimGT NX - Pad test** 到 RUNNING。这里是 Park 等待页，不必每个版本做控制器测试。

```sh
# 仅在用户重新开启实机联调后使用。下方是上次地址，先确认当前租约与页面
py=.work/nx/remote/venv/bin/python
ip=192.168.31.24
"$py" Switch/pad/client.py "$ip" status
"$py" Switch/pad/cycle.py "$ip" --verify standby
# 0.7.2 用过的一批示例。后续只挑与变更有关的用例
NX_REUSE_060=1 caffeinate -i "$py" Switch/pad/cycle.py "$ip" --from-standby --test ui grid career --park
```

1. 上次配对的 Mac 为 `192.168.31.105`，Switch 为 `192.168.31.24`。只在用户授权的可信局域网定向连接。不要扫描其他设备。地址变更后核对配对来源。Park 前台保活最多 15 分钟，虚拟手柄约 30 秒无输入断开，模块约 30 分钟无认证请求退出，重启不自启。普通联调不改系统全局省电设置。
2. 从 Sphaira 列表开始需删掉 `--from-standby` 并先确认模块已运行。只需单次人工启动且不使用 Pad 时，`python3 Switch/tools/live.py "$ip" --test grid` 可从列表定向发送并接收日志，结束后需自行退出。批次模式每项独立启动，最后才回一次 Park。首次传输和 Mono 初始化可能短时无输出，不要同时发第二个包。
3. 自动循环依赖四种已校准的 1280×720 系统 JPEG。连续确认结果页 `TEST COMPLETE`、`Frame log saved` 后才按 +，确认 HOME 焦点为配对时的 Sphaira 图标后才 R+A。保持测试结束页文字和位置稳定。游戏内部 PNG 与系统识别 JPEG 是两条通路。若主题、焦点或分辨率变动，按 [Pad 手册](pad/README.md) 人工核验和校准。
4. 超时或未知页面立即停止按键。先看 `Builds/NX/live/` 最新目录、主机画面、供电、地址、配对和 NXlink。需要用户切页面时用助手的提问通知说明唯一需要的动作。切勿自动选用户、批准弹窗或尝试其他程序。仅在确认当前为本项目完成页后才可用 `--verify result` 和 `--return-from result --park`。正常验收无需循环录屏或等待用户手动驾驶。
5. 只有确实需要首次安装、备份或移除本项目文件才用已核实的 SD 卷。保留根目录 `hbmenu.nro`、其他软件、系统和存档。Hekate 只选 SD Card，绝不操作 eMMC。Mac 安全推出完成后再退出 USB 存储。配对模板、密钥、含密钥的 `exefs.nsp` 留在本机。

## 六、测试选择、判定与归档

| 变动 | 最小有意义的验证 | 看哪些证据 |
|---|---|---|
| 词条、字形、菜单、HUD | Mac `--features`，实机 `ui`，受影响的驾驶场景加 `grid` 等 | 关键页 PNG、`screens.csv`，中文缺字、遮挡、选中和返回、输出切换与恢复。12 张首轮图含工坊两页，不能映射为 12 个已完成的桌面页面 |
| 购车、VIN、轮胎、调校、存档 | `DriverBookTest.cs`、`workshop.py` 和临时档测试，实机 `fleet` 或相关赛事 | 重读后比对余额、编号、当前车、胎库、三套调校和回滚。`fleet` 只验证逐车短试 |
| 赛道、天气、车辆控制 | `CircuitTest.cs`、`circuits.py`、`smoke.py`，选 `tour`、`climate`、`grid` | 读完所有场景、回到首站，天气与起步轮胎正确。整圈以 `classification.csv` 为准 |
| 进站、耐力、锦标赛、指挥 | `CupTest.cs`、`CareerTest.cs`，选 `enduro`、`cup`、`career` | `stops.csv`、`classification.csv`、`season.csv`，按名次逐车核对，另查独立档重读、解锁、弃赛和重试 |
| 新模式 | 先复用桌面断言，补一条成功和一条失败路径，再通过同一套 `lab` 与 `live` 接入 | 记录真实菜单到结算的操作、临时档及输入脚本。没有测试入口时明确标记未测，不能用旧截图代替 |
| 后续专项 | `race`、`wet` 独立计时，`aa`、`auto`、`power`、`quality`、`edges.sh` 按需使用 | 禁止把取图、系统录像或固定模拟间隔的 Mac 日志当实际 FPS。`save`、`suite`、`profile` 会请求保存系统视频，避免当作日常用例 |

### 一次开发的完成条件

- 写清桌面来源和预期结果，按原版实现一个能从前台走通的功能。验证成功、取消、失败、重试、重启及旧档。菜单要中文、手柄可达、字号在 720p 清楚，切换 1080p 后无缺字和截断。功能阶段出现阻断、坏档、严重输入错误立即处理，纯画质与性能优化列入后续阶段。
- 比较同输入、同种子和同配置。检查退出码、连续帧号、用例完成标记、截图尺寸、完整车阵和存档标记。名次相同也要报告逐车时间差。缺帧、缺图、未结算、模拟与实机混淆均不能作为完成证据。用例结束后回 Park 一次。
- 归档到新的 `Builds/NX/<版本>/`。保留准确提交、NRO、同轮 ELF、构建与 AOT 日志、校验和、同轮 Mac 结果、实机 `live` 原件与结果图。仅将必要的无敏感信息 CSV 和结论放入 `Switch/tests/`、`BASELINES.md`，更新路线及 README。不要提交个人录像、整卡内容、配对信息或大包。提交前 `git diff --check`，只暂存本次文件。
- 崩溃时先保存原日志及当前构建，确认模块加载基址。用故障 PC 减去模块基址得到偏移，再以同轮 ELF 执行 `Switch/tools/symbolize.sh Builds/NX/0.7.2/SimGT-NX-Drive.elf 0x偏移`，将占位值换成十六进制数。`nxlink` 提供日志和回传，不提供 GDB 断点。构建的 IL2026、IL2100 等既有裁剪警告要和新引入的警告区分。

### 已知边界与不要重复追查的事项

- M0 原机完整应用报告进程额度 3,189 MiB，M1 初始化后的原生堆范围约 1,579 MiB。两者既非当前 Drive 的可用剩余量，也不能相加。内存看实际应用额度、托管堆、原生堆、图形缓冲、解压暂存及换场峰值。切场允许有加载过程，避免比赛中同步读大块内容。历史 SD 热区结果不足以断言整卡健康或损坏。细节与依据在 [BASELINES](BASELINES.md)。
- `cups` 既往 1,807 项中一项不通过，ID 56–59 的四款 Lancer Evolution 按桌面分组只有开放杯资格。`team` 有两项受 495 秒测试窗口限制，NN、NE 末车曾分别在 525.274、653.436 秒完赛。[0.7.0 记录](BASELINES.md#nx070) 有独立检查说明。不要为消掉历史断言而改分组、物理或罚时。
- 遇到引擎加速异响，先用无录屏、无截帧的正常加速样本对齐音频日志。系统保存录像时压低音量与掉帧是另一项观测。弯中横摇先用相同轨迹和不同绘制节奏对比 `FrameSampler`，保留现有插值。除非有可复现的阻断，随功能完成后集中复核。
- 插 USB 供电、应用内切 1080p、系统模式标记、真实供电底座分别记录。最终阶段参考 [掌机与底座对照](README.md#掌机与底座对照)。本轮没有改变系统全局频率、功耗或省电设置。

**交接终点**。最后一次有效操作是批次返回 Park。用户再次授权开展开发以后，从[后续安排](ROADMAP.md)选择一个有明确完成条件的任务。
