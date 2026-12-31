# SimGT NX

一代 Switch 自制软件原型，目标是保留 SimGT 的车辆物理和驾驶手感。与桌面版共用 [Simulation](../Assets/Scripts/Simulation)，图形、输入、音频和启动层独立。 [开发依据与实机记录](BASELINES.md)

## 项目目标

1. **稳定的单机版**。在初代 Switch 上稳定运行，保留核心驾驶体验。最终实机比赛画面以初代 Switch 版《GRID Autosport》为基准，见[视觉对照方法](BASELINES.md#单机版的画面目标)。
2. **与 PC 版互通的联机版**。Switch 和 PC 玩家可以加入同一场比赛。

2026-12-31 记录。目前优先推进单机驾驶和实机验证。联机目标暂不做可行性评估或技术选型。

## 在主机上启动

1. 若正在用 Hekate 的 USB 大容量存储，先在访达推出 SD 卷，等卷消失、主机结束 USB 存储，再按平时的方式进入系统。不要在 eMMC 分区里找程序。[Apple 推出设备说明](https://support.apple.com/guide/mac-help/connect-storage-devices-mac-mchl027f1d66/mac)
2. 按住右肩键 **R** 打开一款已安装、可正常启动的游戏。选择用户期间保持按住，看到 Sphaira 即可松开。Atmosphère 默认用 R 选择应用接管。相册入口通常给小程序内存，驾驶版要求完整应用。若整合包改了快捷键，以 M0 的 `APPLICATION` 为准。[Atmosphère 配置](https://github.com/Atmosphere-NX/Atmosphere/blob/master/config_templates/override_config.ini)
3. 在自制软件列表选 **SimGT NX - Tsukuba 0.2.1**。SD 卡路径为 `switch/SimGT-NX-Drive-021/SimGT-NX-Drive-021.nro`。旧版 0.2.0 名字末尾无版本号，仍在 `switch/SimGT-NX-Drive/`。不替换根目录 hbmenu.nro。Sphaira 扫描 switch 目录，优先按文件夹同名 NRO 识别。[Sphaira 扫描实现](https://github.com/NaGaa95/sphaira/blob/master/sphaira/source/nro.cpp)
4. 运行时和 ICU 初始化期间可能短暂黑屏，之后显示加载进度。正常进入车库可以按 Y 看示范，按 A 自驾。按 + 退出，Mono 版可能直接回 HOME。应用不建立车手存档，不要求网络。相册和 Sphaira 自己可能记录截图和启动历史。

| 场景 | 控制 |
|---|---|
| 车库 | 左右摇杆旋转，右摇杆上下俯仰，按下右摇杆切自动转台，ZL/ZR 拉远或拉近，方向键左右循环车漆 |
| 出发 | A 单车自由驾驶，Y 同车 AI 示范 |
| 驾驶 | 左摇杆转向，ZR 油门，ZL 刹车或停车后倒车，右摇杆上推油门、下拉刹车，L 手刹 |
| 驾驶中 | R 循环三种视角，X 回赛道，− 暂停或继续，暂停时 A 重新开始，B 返回车库 |
| 诊断 | 方向键上显隐统计，下切 960×540 或 1280×720。短按截图键保存当前画面，+ 退出 |
| 帧时间记录 | 0.2.1 驾驶中按方向键右打标，+ 正常退出时才导出 CSV。未打标不写日志 |

0.2.x 仅有 R34、晴天筑波、单车和 AI 示范。使用前向渲染、天空反射、静态日照阴影、简化接地阴影和项目发动机采样。没有 Unity 的完整车漆、动态环境反射、全天候、对手、完整音频混合、存档或联机。NRO 内嵌本场资源。素材归属见 [来源](../Docs/Sources.md)、[录音](../Docs/Legal/Trackside.txt) 及 [权利说明](../NOTICE.md)。按个人实验使用。

## 0.2.1 复测转弯和系统录屏

1. 用相同宿主、掌机模式和默认的跟车视角。保持同一分辨率和统计栏开关。按 **Y** 看 AI 示范，观察左上圈表 0:23 到 0:26 的发夹弯，注意车尾有没有快速左右抽动。
2. 第一次在圈表约 **0:24** 按一下方向键右，出现 MARK 01。保持驾驶，不按截图键。到 0:40 后按 B 回车库。
3. 再按 Y，同一圈表位置按方向键右，看到 MARK 02 后立刻长按系统截图键保存视频。等保存提示消失后继续约 10 秒，至少跑到 0:40。
4. 按 **+** 正常退出，等保存日志并回到系统，再通过 Hekate 接电脑。CSV 在 SD 卡 `config/SimGT-NX/nx021-*.csv`。日志包含最近 16,384 帧，在 60 FPS 下约 4 分 33 秒。需要重测时分开退出，避免覆盖缓冲内的早期数据。每次导出均新建文件。HOME 强制关闭不会导出。

方向键右只记时间点，实际录屏由系统处理。标记与长按会有手动操作的时间差。画面和控制器状态不写入 CSV。两轮须使用同一版本，避免把镜头变更混入存储实验。系统视频仅覆盖按键前最多 30 秒，帧日志能覆盖保存期间。[任天堂录屏说明](https://en-americas-support.nintendo.com/app/answers/detail/a_id/27540/~/how-to-capture-and-edit-gameplay-video-on-nintendo-switch)

用下列命令分别比较标记前 5 秒、标记后 0–2、2–5、5–10、10–15 秒的帧时和各阶段平均耗时。额外列出标记后最慢一帧。对比时留意两次标记的里程、分辨率和视角是否相同。时间窗按帧开始时刻分组，标为 partial 的窗口采样不足。thread 为当前线程的 CPU 时间，和各阶段墙钟重叠，不能相加。swap 包含等待，不能直接做 GPU 计时。

```sh
python3 Switch/tools/trace.py "/Volumes/NO NAME/config/SimGT-NX/"nx021-*.csv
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
python3 Switch/tools/check.py M0 M1 Drive
Switch/tests/mac.sh
```

host 跑 M1 的 .NET 对照。构建先使用 ILLink 对接 mono-nx 的 .NET 9 运行库，再生成 ARM64 静态模块。上游链接器会报告 IL2026 和 IL2100 等裁剪警告。每次改用新运行库或引入反射、动态加载、P/Invoke 时须重做实机测试。图形版从三份筑波物理资源和自定义模型格式构建，无须 Unity Player。Docker 编译阶段禁网且不挂载 SD 卡。中间文件在 .work/nx，产物和工作目录指针在 Builds/NX。AOT 每次重新生成 ID，保留同一轮的 ELF 与 NRO 用于地址解析。

```sh
# 首次复制到空白子目录，拒绝覆盖。明确给出 USB FAT32 SD 卷
python3 Switch/tools/copy-new.py "/Volumes/NO NAME" Drive

# 只给出同版本 ELF 和已经减去模块基址的偏移
Switch/tools/symbolize.sh Builds/NX/SD-0.2.0/SimGT-NX-Drive.elf 0xb7c0

# 只解读 M0 / M1 的 1280×720 原始文字截图。其他画面需另行查看
.work/venv/bin/python Switch/tools/read-console.py Builds/NX/SD-0.1.0/11*.jpg
```

本机的 SD-0.1.0、SD-0.2.0、SD-0.2.1 目录是各次部署的本地留档，不随 Git 分发。第一版驾驶程序模块偏移 0xb7c0 已定位到 drive_frame。其他构建不要套用该地址。当前程序不提供远程断点或实时视频。

## 回归与状态

[Mac 离屏测试](tests/mac.sh) 使用相同的 C# 物理、C++ 绘制代码和 GLSL，经 CGL 生成帧。用固定 1/30 秒的模拟间隔检查完整示范圈、两档分辨率、三视角、手动输入、暂停、复位、标记导出和异常资源包。另测六组渲染节奏下的跟车稳定性。输出在 .work/nx/mac。固定步长的 30 FPS 标记只描述测试输入。M0/M1 已实测，驾驶版 0.2.0 收到 AI 和手动两段实机视频。0.2.1 已构建并回读校验，实机验证待补。
