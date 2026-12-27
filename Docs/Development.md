# 开发与构建

## 恢复 Unity 工程

1. 克隆本仓库，在项目根目录执行 `python3 Tools/restore.py`。Windows 也可使用 `py -3 Tools/restore.py`。下载使用系统的 curl。
2. 离线导入时，从 [v1.0 附件](https://github.com/StoneLzy/SimGT/releases/tag/v1.0)下载两个 `Unity-*.tar.gz` 到同一目录，执行 `python3 Tools/restore.py --from-dir <目录>`。已有资源可用 `--check` 核对。校验文件在 [Tools](../Tools)。
3. 用 Unity 6000.6.0f1 打开项目，等待首次导入。打开 `Assets/Scenes/Club.unity`，在 SimGT 菜单中选择目标平台。

## 构建入口

- **Windows x64**　安装 Windows Build Support (Mono)，选择 `SimGT → Build Windows x64 player`。命令行入口为 `-batchmode -quit -projectPath <项目目录> -buildTarget StandaloneWindows64 -executeMethod SimGT.Editor.ClubBuild.Windows`。默认输出在 `Builds/Windows`，分发时保留完整输出，包括 D3D12、DirectStorage、MonoBleedingEdge、SimGT_Data、可执行文件与运行库。
- **macOS arm64**　在 Mac 上运行 `Tools/build-macos.sh`，默认输出到 `Builds/Local/SimGT.app`。可设置 `UNITY_EDITOR` 指向 Unity 可执行文件，`SIMGT_BUILD` 指向新的应用路径。原生插件的构建脚本位于 `SourceArt/Metal/build`。
- **仿真**　`Tests/run engineering` 和 `Tests/run service` 使用 .NET 8，支持独立检查。macOS 的 `Tests/player` 用隔离的车手资料采集实机画面，需有图形桌面。

## 目录

| 路径 | 内容 |
| --- | --- |
| `Assets/Scripts/Simulation` | 车辆、接地、轮胎、天气、AI 与赛程 |
| `Assets/Scripts/Game` | 比赛流程、输入、存档、声音与回放，实机检查集中在 `Checks` |
| `Assets/Scripts/Frontend`、`View` | 菜单、HUD、镜头和场景显示 |
| `Assets/Resources/FX` | 着色器与公共渲染代码 |
| `Assets/Editor` | 模型导入器和跨平台构建入口 |
| `SourceArt` | Blender 处理脚本、赛道数据、模型来源和原生插件源码 |
| `Tests`、`Docs/Tests` | 独立用例与版本验收记录 |

运行和构建使用已经导出的资源。可选的 `Tools/setup-art.sh` 在 Mac 上创建美术工具环境。原始 Blender 工程、录音母带、部分地理源数据及内部采集录像保留在本地，重新制作部分资产还需要这些输入。游戏引用的第三方作品见[来源与许可](../NOTICE.md)。
