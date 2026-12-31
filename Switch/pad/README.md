# SimGT NX Pad · 实机联调

只用于自己的主机和可信局域网。需要完整应用模式下的 Sphaira、NXlink 和一次 SD 安装。以后不必为每一版重启或进 Hekate。普通驾驶无需启动此模块。

## 日常操作

1. 按住 R 运行游戏，进入 Sphaira 的自制软件列表。打开 **SimGT NX - Pad test**。等到 RUNNING，停在这里就能接收 Mac 的单次测试。当前启动器在前台最多保活 15 分钟。切勿在测试期间查看私人页面，模块能读取当前屏幕。
2. 在项目根目录使用下方命令。替换 Switch 的局域网地址。开始前先构建驾驶程序，首次使用的四张基准图见下文。脚本只跑完指定的一轮。选择 `--park` 时会在整批结束后回到等待页。这里叫 Park，便于继续开发。它只等待连接和确认画面，不跑一遍手柄按键测试。
3. 完成后从测试页按 **B** 停止模块，或在 Mac 发 `stop`。按 **+** 仅退出测试页，保留联调。断开手柄不会停止模块。手柄无输入约 30 秒自动断开，模块无已认证请求约 30 分钟后退出。重启不会自动启动。联调结束后可在 Sphaira 关闭 NXlink。

```sh
py=.work/nx/remote/venv/bin/python
ip=192.168.1.10
"$py" Switch/pad/client.py "$ip" status
# 只改比赛逻辑时用 grid 核对比赛与结算，不测帧率
caffeinate -i "$py" Switch/pad/cycle.py "$ip" --from-standby --test grid --park
# 同一台保留原始 0.6.0 完整包的主机，场景不变时可只发 Dev 版
NX_REUSE_060=1 caffeinate -i "$py" Switch/pad/cycle.py "$ip" --from-standby --test enduro --park
# 0.7.2 的完整功能验收批次。按以后改动范围缩减
NX_REUSE_060=1 caffeinate -i "$py" Switch/pad/cycle.py "$ip" --from-standby --test ui grid career --park
"$py" Switch/pad/client.py "$ip" stop
```

新增可选用例（全部隔离，不动玩家档，结束可 `--park`）：

- `school`：车库→比赛周末→驾校首课，验证示范、越界失败、两次金牌、奖金不重复与恢复原车。
- `mastery`：用原规则在 Mac 产生的隔离进度样本进入后段，逐步实际跑完雨地七门与北环末课；读回奖牌、奖金和两份奖车。
- `guides`：筑波原厂固定基准，然后车库车辆的自由计时，单独保存个人最佳与 SGL4 车影，重进能显示。
- `roadgrain`：筑波与北环四组固定镜头各取旧版/新版一对；只在该用例临时启用旧着色器。查看 `screens.csv` 和 `roadgrain-1…8.png`，并以 `.work/venv/bin/python Switch/tests/roadgrain.py <现场目录>` 复核。不是性能跑分。

开发包需要保留 `switch/SimGT-NX-Drive-060/SimGT-NX-Drive-060.nro`。资源变动、基础包丢失或移动后，去掉 `NX_REUSE_060=1` 发普通自带资源的版本。两种部署使用不同目录。Dev 入口在名称末尾标出 Dev。`tour` 校验逐站切换，`enduro` 校验四圈八车的进站及完整排名，两者包含阻塞截图。`cup` 使用临时目录完成俱乐部杯首站并读取赛季积分、奖金和车手经验。`career` 核对指挥生涯首站和第二站解锁，同样隔离玩家存档。

`climate` 连续检查十组气象样本并取图。`wet` 和 `race` 分别在暴雨夜间和晴天正午独立计时，不在途中截图。

界面检查（ui）用 22 个记录帧完成 12 个页面检查和 4 次输出复核。保持场景 540p，另一个输出尺寸只在程序内部短暂启用，不模拟真实底座或改变硬件档位。回传 PNG 分辨率与场景分开记录。Park 菜单识别走独立的系统 JPEG 通道，仍需 1280×720。遇到不同尺寸、识别失败或未知页面即停，先人工确认。仅在初配、修改输入接口或排障时单测手柄。

从 Sphaira 列表直接开始时去掉 `--from-standby`。每项单独启动 NRO，每次核对结果再回列表。批内不进 Park。任一画面不匹配、帧流或图片不完整均停下检查。

仅在需要第一次校准时才手动走一遍流程。用 `client.py "$ip" shot` 获取当前图像，检查本机 `.work/nx/pad/screen.jpg`，逐页执行 `cycle.py "$ip" --enroll 名称 --source .work/nx/pad/screen.jpg`。四个名称分别为 standby（模块运行的测试页）、sphaira（自制软件列表）、result（TEST COMPLETE 且 Frame log saved）、home（HOME 第一格已选中用户的 Sphaira 图标）。每份模板只保存局部像素，不覆盖已有文件。使用 `--verify 名称` 可单独检查。不同图标、主题、分辨率或焦点需要重新人工确认。超时先看屏幕。不要反复发按键。

脚本核对连续两张 1280×720 截图再发送菜单输入。结果页用 + 退出，只有在 HOME 上匹配名称和选中图标才发 R+A，随后确认 Sphaira 并断开手柄。没有自动选用户、移动焦点或确认弹窗的功能。画面识别无法消除用户同时操作的风险。不要同时操作。测试期间不做截屏轮询，完成后才取 result.jpg。系统相册录像由测试项目单独决定。

## 首次准备和移除

先构建一次驾驶版获得 icon.jpg。以下地址是 **Mac** 的内网地址，供模块校验连接来源。镜像由相邻 Switch 开发环境提供。依赖版本见 requirements.txt。

```sh
python3 -m venv .work/nx/remote/venv
py=.work/nx/remote/venv/bin/python
"$py" -m pip install -r Switch/pad/requirements.txt
"$py" Switch/pad/test_cycle.py
Switch/pad/build.sh 192.168.1.11
# 仅在已确认挂载的是本人主机的 SD 卡时使用
python3 Switch/pad/install.py "/Volumes/SD"
```

安装器拒绝覆盖已有目录并核验内容。没有 boot2.flag。安全推出 SD 后才能回主机。移除时先停模块，备份 SD，仅移走 `atmosphere/contents/4200000053475450` 与 `switch/SimGT-NX-Pad` 两个专用目录。程序、配置、密钥与模板在本机忽略目录 `.work/nx/pad`。生成的 exefs.nsp 内含配对密钥，切勿共享。Mac 地址改变后先确认地址和 DHCP 租约。换密钥需重建并更换配对模块。

模块使用 TCP 35168，限制来源 IP，由主机产生随机挑战，以 [libsodium secretbox](https://doc.libsodium.org/secret-key_cryptography/secretbox) 和 [PyNaCl](https://pynacl.readthedocs.io/en/latest/secret/) 认证加密。只支持查询状态、连接或断开虚拟手柄、单张 JPEG、上、R、+、R+A 和停止。没有文件读写、进程内存访问或通用指令执行接口。该配对只保护 Pad 连接，Sphaira 的 NXlink 仍需可信网络。[HDLS 示例](https://github.com/switchbrew/switch-examples/blob/master/hid/hdls/source/main.c) · [截图接口](https://switchbrew.github.io/libnx/capssc_8h.html) · [按需启动和终止](https://github.com/WerWolv/ovl-sysmodules/blob/master/source/gui_main.cpp)
