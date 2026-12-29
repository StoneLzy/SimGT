# 开发与构建

## 恢复运行资源

可直接克隆 v3.0.0 标签，也可从[发布页](https://github.com/StoneLzy/SimGT/releases/tag/v3.0.0)下载 `SimGT-v3.0.0-Source.zip`，解压后在工程根目录按下方步骤恢复资源。

仓库包含游戏代码、Unity 场景、着色器、音效与资源处理脚本。较大的模型、贴图、字体和赛道环境资源随对应的 GitHub Release 发布。**首次打开 Unity 前先恢复资源**，避免导入不完整的项目。

```sh
git clone --branch v3.0.0 https://github.com/StoneLzy/SimGT.git
cd SimGT
python3 Tools/restore.py
```

Windows 上可用 `py -3` 替代 `python3`。脚本调用系统的 curl，按 [资源包清单](../Tools/UnityPacks.sha256)下载两个归档，并按[逐文件清单](../Tools/UnityResources.sha256)检查内容。它只补入缺失文件。遇到已改动的文件时会停下并提示路径，可以先将本地改动另存。

离线环境可从 [v3.0.0 附件](https://github.com/StoneLzy/SimGT/releases/tag/v3.0.0) 取得 `SimGT-v3.0.0-Unity-Environment.tar.gz` 和 `SimGT-v3.0.0-Unity-Models.tar.gz`，保留原名放到同一目录。

```sh
python3 Tools/restore.py --from-dir /path/to/packs
```

只查看资源是否齐全可用 `python3 Tools/restore.py --check`。工程需要 Unity **6000.6.0f1**。等待资源导入后打开 `Assets/Scenes/Club.unity`。

## 构建玩家端

合并版使用 **SimGT → Build Combined → macOS 或 Windows x64**。命令行入口为 `SimGT.Editor.ClubBuild.Combined` 和 `SimGT.Editor.ClubBuild.CombinedWindows`，输出在 `Builds/Beta`。构建环境可通过 `SIMGT_RELAY_PROJECT` 传入公开的 Unity Cloud 项目标识。不要将密钥打包进客户端。复现这一版的独立测试存档时，设置环境变量 `SIMGT_EVOLUTION_PREVIEW=1`。玩法见[联机指南](Combined.md)。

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

完成资产导出后，维护者可运行 `python3 Tools/make-packs.py /path/to/output` 重新生成两个 Unity 资源包，并同步更新两份 SHA-256 清单。发布新版本时，恢复脚本的下载地址、资源包文件名和 Git 标签要保持一致。
