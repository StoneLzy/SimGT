# 开发与构建

## 恢复运行资源

可克隆 v3.0.2 标签，也可解压 [v3.0.2 源码](https://github.com/StoneLzy/SimGT/archive/refs/tags/v3.0.2.zip)。本次补丁复用 v3.0.0 的两个 Unity 资源包。v3.0.1 的四张车库图和 v3.0.2 的引擎声库随源码提供。

仓库包含游戏代码、Unity 场景、着色器、音效与资源处理脚本。较大的模型、贴图、字体和赛道环境资源随对应的 GitHub Release 发布。**首次打开 Unity 前先恢复资源**，避免导入不完整的项目。

```sh
git clone --branch v3.0.2 https://github.com/StoneLzy/SimGT.git
cd SimGT
python3 Tools/restore.py
```

Windows 上可用 `py -3` 替代 `python3`。脚本调用系统的 curl，按 [资源包清单](../Tools/UnityPacks.sha256)下载两个归档，并按[逐文件清单](../Tools/UnityResources.sha256)检查内容。之后按照[补丁清单](../Tools/UnityOverrides.sha256)应用四张车库图。已经恢复过 v3.0.0 资源时，本次更新可离线完成。只替换与旧版散列完全一致的原图，遇到本地改动会停下并提示路径。

离线环境可从 [v3.0.0 附件](https://github.com/StoneLzy/SimGT/releases/tag/v3.0.0) 取得 `SimGT-v3.0.0-Unity-Environment.tar.gz` 和 `SimGT-v3.0.0-Unity-Models.tar.gz`，保留原名放到同一目录。

```sh
python3 Tools/restore.py --from-dir /path/to/packs
```

只查看资源是否齐全可用 `python3 Tools/restore.py --check`。工程需要 Unity **6000.6.0f1**。等待资源导入后打开 `Assets/Scenes/Club.unity`。

## 构建玩家端

合并版使用 **SimGT → Build Combined → macOS 或 Windows x64**。命令行入口为 `SimGT.Editor.ClubBuild.Combined` 和 `SimGT.Editor.ClubBuild.CombinedWindows`，输出在 `Builds/Beta`。构建环境可通过 `SIMGT_RELAY_PROJECT` 传入公开的 Unity Cloud 项目标识。不要将密钥打包进客户端。复现 v3.0.2 正式版时设置环境变量 `SIMGT_EVOLUTION_PREVIEW=1`，以沿用 v3.0.1 的 `Club-Evolution` 存档目录。玩法见[联机指南](Combined.md)。

以下命令保留单机版构建方式。

### Windows x64

在 Unity Hub 为同一编辑器安装 **Windows Build Support (Mono)**，选择菜单 **SimGT → Build Windows x64 player**。也可在项目根目录运行以下命令，将 `Unity` 换成编辑器可执行文件的完整路径。

```sh
Unity -batchmode -quit -projectPath . -buildTarget StandaloneWindows64 -executeMethod SimGT.Editor.ClubBuild.Windows
```

默认输出到 `Builds/Windows/SimGT.exe`。运行和分发均需保留整个目录，包括 D3D12、DirectStorage、MonoBleedingEdge、UnityPlayer.dll 和 SimGT_Data。

### macOS · Apple Silicon

选择 **SimGT → Build macOS player**，或在 Mac 上运行 `Tools/build-macos.sh`。脚本默认输出到 `Builds/Local/SimGT.app`。可设置 `UNITY_EDITOR` 指向编辑器，`SIMGT_BUILD` 指向一个新的应用路径。原生插件的构建脚本位于 `SourceArt/Metal/build`。

## 目录速览

- `Assets/Scripts/Simulation` 管理车辆动力学、轮胎、赛道、天气、车手和驾照课程。
- `Assets/Scripts/Game` 负责比赛流程、输入、存档、声音与回放，实机检查集中在 `Checks`。
- `Assets/Scripts/Frontend` 和 `View` 负责菜单、HUD、镜头和场景显示。
- `Assets/Resources/FX` 与 `Assets/Editor` 分别存放着色器和资源导入、构建工具。
- `SourceArt` 包含 Blender 处理脚本、车辆来源、赛道数据和原生插件代码。
- `Tests` 提供独立用例。历史数据与当前版本的区别见[版本说明](Release.md)。

## 资源制作

构建游戏只需要已经导出的运行资源。Mac 上可使用 `Tools/setup-art.sh` 准备可选的美术工具环境。重新制作某些车辆和音频需要原始 GLB、Blender 文件或录音母带，这些输入单独保存。车辆索引中的 `localOnly` 表示原始输入只从本地读取。发布包包含按各自许可改编的运行资源，详见[署名与许可](../NOTICE.md)。

下一次完整发布时，维护者可在更新版本号和清单后运行 `python3 Tools/make-packs.py /path/to/output` 重新生成两个 Unity 资源包，并同步更新两份 SHA-256 清单。发布新版本时，恢复脚本的下载地址、资源包文件名和 Git 标签要保持一致。

## 制作和验证增量补丁

使用 macOS 与 Go 1.24 或更新版本。在发布机上准备两端 v3.0.1 正式版和 v3.0.2 的构建结果。请使用上次正式补丁实际生成的 v3.0.1 文件，重新编译同一份源码也可能产生不同的构建标识。Windows 各目录含原有说明与署名，去除 Unity 的开发备份目录。Mac 指向签名后的应用包。输出目录必须尚未创建。

```sh
python3 Tools/Patch/release.py /old/Combined-3.0.1 /new/Combined-3.0.2 /old/SimGT-4.4.2.app /new/SimGT-4.4.3.app /out/patches
```

打包器只在发布机上索引大文件。更新程序内嵌差异数据、版本和逐文件 SHA-256。它从原版读取匹配的数据块，在新目录生成文件并核对散列。Mac 还会校验应用签名。验证补丁时，在对应平台从官方原版安装，逐文件比对更新结果和目标构建。

Mac 打包器默认查找 `/opt/homebrew/opt/lz4`，也可用 `SIMGT_LZ4_PREFIX` 指定包含 `include/lz4.h` 和 `lib/liblz4.a` 的目录。找到静态库时，打包器会尝试重组发生偏移的 UnityFS 压缩块。只有与目标构建逐字节一致的块才会复用。缺少静态库时使用普通文件差分，补丁体积可能增加。玩家无需另装 LZ4。

联机回归命令为 `dotnet run --project Tests/Online/Online.csproj -c Release`。三名客机分别模拟约 100、186、306 毫秒往返延迟，叠加抖动、乱序和丢包。整圈对照从相同发车位起步，对比独立单机与客机每一帧的横向和纵向位置、航向、车速、显示位置及反馈采样次数。固定帧率和变帧率各跑三组，后者含一次 115 毫秒卡顿。碰撞、尾流和救援另行测试。
