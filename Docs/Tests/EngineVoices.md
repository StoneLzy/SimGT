# 67 款车的动力声源

67 款车的玩家声部与邻车声部都使用了实录。实时模型生成燃烧压力、机械噪声、气流、增压和电驱谐波。录音来自不同年份、配置、场地和麦克风。部分车型借用结构相似的发动机录音，再按游戏中的转速和点火节奏重排。

全车库共用 **55 个录音文件、85 组循环、645 段角度采样及一条泄压声**。文件数包含同一台车的多条录音。此次沿用已有授权录音库。

- [逐车声部表](EngineTakes.csv) 给出负载、进气、收油、怠速各自使用的录音键。它们是混音分工，原始麦克风可能位于车内、车外或发动机舱。Honda e 只有一条电机采样，空载静止时静音。
- [录音与署名](../Legal/Trackside.txt) 可按录音键找到作者、原始链接及许可。包内镜像在 `Assets/StreamingAssets/Notices/Trackside.txt`。12 条 CC0 1.0、10 条 CC BY 4.0、33 条 CC BY 3.0。
- [各车原厂、改装、座舱测量](EngineAudio.csv) 来自相同的五秒怠速、负载爬升与收油测试。改装列只把进排气设为三级。混动测试中转子电流保持为零。数值是相对满量程的数字电平或线性峰值，不代表车外声压。最后一列为原厂与改装波形之差的电平。
- [混音参数](../../Assets/Scripts/Simulation/EngineVoicing.cs) 包含 67 套车型配置及一套高改 Altezza。共振中心、气门开启过渡、增益和不同来源的配比是听感调校。

## 哪些录音接近本车

“车款”表示主录音作者明确写出该款车或底盘与发动机，仍可能改过排气。“相关”表示至少一个声部来自同系列、同机型或接近的配置，表中注明用在哪一层。“替代”表示按结构、点火节奏或声学角色选择其他车辆，亦包括仅能确认通用机型的录音。表内列出主要依据，所有混合层以逐车声部表为准。

| 游戏键 | 来源关系 | 主要录音与局限 |
|---|---|---|
| FD | 相关 | RX-8 双转子加速及回落，另做涡轮响应。13B-REW 的进排气不同。 |
| Civic | 相关 | CR-X 1.6 加速、F20C 高转和 2001 年 Civic 收油。没有确认 EK9 B16B。 |
| R34 | 相关 | BNR32 GT-R V-Spec 改 HKS 排气，使用扫转和怠速，另叠 Supra 增压声。 |
| Ferrari | 相关 | 仅怠速取自 458 Italia 改排气。高转取自赛道 R8 及 F20C，没有采用过载的 458 片段。 |
| Turbo | 替代 | 991 Turbo 马力机加速和收油，另叠水平对置声。930 年代及冷却方式不同。 |
| R35 | 相关 | 2016 R35 外置话筒加速、收油和怠速，改 Fi Exhaust，游戏为 2007 年款。 |
| Trueno | 相关 | AE86 Corolla 1600 GT 冬季拉力先导车通过录音，收油与怠速另取自 NA6CE。 |
| Roadster | 车款 | 原作者注明 NA6CE、原装 B6-ZE 和定制排气。使用加速、收油与怠速。 |
| NSX | 替代 | 原作者注明 3.2 L V6 VTEC，无法确认车型。游戏 NA1 为 3.0 L。 |
| E36 | 相关 | BMW M3 加速，原作者未注明代号，另用 Z4 M 怠速。 |
| Kenmeri | 替代 | 老式赛车扫转、BMW 和日产直六层。没有确认 S20。 |
| Stingray | 相关 | C6 Z06 7.0 原厂消声器之间的录音。游戏 C7 LT1 排量不同。 |
| Cooper | 相关 | 1969 Morris Mini Cooper Mk II 998 cc，游戏为 1.3 L Cooper S。 |
| Corolla | 替代 | 老 Mini 和 Panda 负载，怠速来自 Corolla 2.0，游戏 KE70 为 1.3 L。 |
| Quattro | 替代 | Audi RS3 涡轮直五稳态，按五缸事件重排，未确认早期 WR。 |
| Elise | 相关 | Toyota 1.8 Elise 改歧管和尾鼓，原作者未注明发动机代号。 |
| FordGT | 相关 | 1965 GT40 赛道拉升，具体排量未确认，收油用 C6 Z06。 |
| LeMans | 替代 | A4 2.0 TDI 柴油录音按 R18 六缸节奏播放，电机声由实时模型补充。 |
| Fit | 相关 | 2005 Jazz 1.3 加速，游戏为 1.5S。 |
| Golf | 相关 | Golf GTI 驶离，作者未标明代际。 |
| Uno | 替代 | 老式 Fiat Panda 起步，另叠 Mini。 |
| Swift | 相关 | 2007 Swift 1.3 怠速及扫转。游戏为 2020 年 1.2 L。 |
| Abarth | 相关 | Fiat 500 Abarth 负载、收油及怠速，具体版本存疑。 |
| City | 替代 | Tesla Model S Plaid 加速中分离出的上行电驱频带。Honda e 的齿轮与回收声由实时模型补足。 |
| Hako | 替代 | 老式赛车、车内 BMW 和日产直六怠速，未取得 KPGC10 的 S20。 |
| MR2 | 替代 | Eclipse GSX 的 4G63T 与 190E 16V，模拟 2.0 L 涡轮四缸。 |
| E30 | 替代 | 同底盘 318is 直四拉升及 190E 16V，无法确认 S14。 |
| Mustang | 替代 | Ford 5.0 V8 和 Corvette 7.0 V8，游戏为 FE 390。 |
| R8 | 替代 | V8 负载采用 Z06，进气层采用赛道 R8，后者未确认排量。 |
| SVJ | 车款 | Aventador SVJ 改 Fi Exhaust，取纯发动机片段。低转采用 SV LP750-4。 |
| LMP | 替代 | GT40 V8 主负载和赛道 R8 声部，增压由实时压力驱动。 |
| GT1 | 替代 | 991 Turbo 与 992 Carrera GTS 水平对置六缸。 |
| LMS | 相关 | Zolder 赛道 R8 和确认排量的 5.2 V10 公路 R8。未核实 GT3 赛车版本。 |
| Hybrid | 替代 | Evo IX 拉力和 Abarth 的四缸涡轮录音，另合成混动声，没有 919 V4 原始录音。 |
| EcoGT | 替代 | GT-R 涡轮 V6 叠加 BMW 高转声。 |
| Carrera | 相关 | 992 Carrera GTS 改排气，收油用 991 Turbo。游戏为 Carrera 4S。 |
| Savanna | 相关 | RX-8 双转子扫转，另调进气、低转及涡轮响应，游戏为 FC3S。 |
| Bug | 相关 | 1984 Beetle 换装 1600 cc 发动机，游戏为 1200 cc。 |
| Yaris | 替代 | Jazz 及 Golf 四缸，收油取自 Mini 接触式麦克风。 |
| Supra | 相关 | 原作者注明涡轮 Supra 底盘马力机，未注明代际。避开失真的峰值区，收油用 IS300。 |
| Altezza | 替代 | 原厂配置用 Toyota 1.8 Elise 与 S2000。锻造 3S 装涡轮后切到 Eclipse 4G63T 负载与收油、Elise 进气。没有取得原车 BEAMS 录音。 |
| AMGGT | 相关 | AMG GT 改装排气只用于怠速。主负载采用 Z06 和 GS F。 |
| LC500 | 相关 | Lexus GS F 5.0 V8 的低转、高转及怠速。收油另取自 Z06。 |
| GRYaris | 替代 | 改排气 BMW i8 三缸涡轮扫转及 Fiesta Rally3 三缸实录。i8 的录音可能包含电机。 |
| MustangGT3 | 替代 | GT40 和 Ford V8 负载，Mustang Mach 1 冷车快怠速，未取得 GT3 版本。 |
| M4GT3 | 替代 | G80 M3 Competition 与 Supra 直六，未取得 P58 赛车录音。 |
| MaseratiGT3 | 替代 | 对应游戏 Maserati GT2，采用 R35 涡轮 V6 和 991 Turbo 声部。 |
| AMGGT3 | 替代 | Z06 和 GT40 的 V8 录音，怠速取自 AMG GT。 |
| SupraGT300 | 替代 | Lexus GS F 5.0 V8 和 GT40，游戏为 5.4 L 赛车。 |
| CorvetteGT3 | 替代 | GT40 和 R8 高转，C6 Z06 收油与怠速，未取得 LT6.R 原车。 |
| FerrariGT3 | 替代 | R35 涡轮 V6 和赛道 R8 声部，游戏为 296 GT3。 |
| GT3RS | 替代 | 992 Carrera GTS 和 991 Turbo 的水平对置六缸，另调高转进气。 |
| M3Comp | 车款 | G80 M3 Competition，Fi Exhaust 尾段，原厂头段。负载、进气和收油取自该车。 |
| SLS | 替代 | Z06 和 Ford V8，另叠 AMG GT 怠速，未取得 M159。 |
| AMGGT16 | 相关 | AMG GT 改装排气怠速，负载为 Z06，配较轻的机械声。 |
| GRSupra | 替代 | G80 直六与涡轮 Supra 马力机，335i N55 怠速，未确认 B58。 |
| Evo3 | 相关 | 1995 Eclipse GSX 原厂 4G63T 加速、收油和怠速。 |
| Evo9 | 相关 | 4G63T 主负载和 Evo IX 冬季拉力通过录音。拉力车状态与公路 MR 有区别。 |
| EvoX | 替代 | Abarth 500 涡轮四缸的加速、收油与怠速，叠加 Mini Cooper S 的接触式麦克风录音。没有取得 4B11T 的独立录音。 |
| Evo9Wide | 相关 | Evo IX 冬季拉力车作为主负载，4G63T 进气及收油，另调进排气共振。 |
| Mazda787B | 相关 | RX-8 双转子的加速与收油，叠加 R8 赛道及 Abarth 怠速。R26B 四转子的排气事件、扫气和进气共振由程序模拟，没有 787B 原车录音。 |
| Ferrari499P | 替代 | R35 双涡轮 V6、R8 高转，前轴电机由程序模拟。音高跟随前轮，减速时按回收电流改变谐波。 |
| Porsche963 | 替代 | GS F V8、R8 赛道、Z06 怠速与收油。后置电机按变速箱输入转速合成。 |
| Z432 | 替代 | 老式赛车加速、M3 直六高转与收油、Z4 M 怠速。没有 S20 的独立录音。 |
| Z240 | 替代 | M3 和老式赛车负载，IS300 收油，335i 怠速。低转调校比 Z432 更厚，没有 L24 原车录音。 |
| AZ1 | 替代 | BMW i8 三缸增压的加速与收油，Suzuki Swift 补进气和怠速。按三缸事件重排，未使用 GR Yaris 的专属谐波。 |
| Prius | 替代 | CR-X、Jazz、Civic 和 Corolla 的燃油声部。电动部分混用通用电车录音和按电机转速、正负电流生成的声音。没有原车 2ZR-FXE 录音。 |

## 动力切换与实跑采集

[FieldPass.cs](../../Tests/FieldPass.cs) 在平直测试路面运行实际车辆模型，单独输出车外、驾驶舱和一辆邻车的动力声轨。每条 9 秒、48 kHz 双声道。关闭背景音乐、玩家轮胎声和赛道环境声，邻车仍有自身的气流。结果保存在 `.work/qa/music/exhaust/scenes`，`voices.csv` 逐帧记录速度、挡位、转速、油门、增压、电机和三条音轨的电平。测试覆盖 11 台新增车、296 GT3 和两套 Altezza，另行切换 296 的 69 号涂装作对照。

- 787B 每两圈输出轴生成八次排气事件，按转子端口调整高转进气。表内 `cylinders` 对这辆车表示四个转子。
- Prius 测试先以小油门纯电行驶，第 2.05 秒加深油门，随后收油、制动、停住再出发。汽油声随真实转速逐渐加入，电机相位连续。第 2.10–2.20 秒车外声轨 RMS 从修改前的 −28.6 降到 −59.2 dBFS。停车稳定后玩家和邻车的电驱均为静音。499P 和 963 均在实跑中触发了电助力与制动回收。
- 296 GT3 的原车与 69 号涂装三路声音逐样本相同。Altezza 的 700 PP 以上锻造涡轮套件独立测试，9 秒车外 RMS 为 −17.4 dBFS，同条件原厂为 −19.3 dBFS。

## 信号与验证

每组循环先按提取到的点火频率或电机频带换算到角度域。多段录音叠接时对齐相位，并根据相邻段的相关性补偿混合电平。运行时连续读取，收油和切换视角不重启循环。多普勒只改变播放间隔，气门过渡、红线和增压使用车辆自身状态。GR Yaris 参考[丰田技术评论第 66 卷第 3 节图 3、图 4](https://global.toyota/pages/global_toyota/mobility/technology/toyota-technical-review/TTR_Vol66_E.pdf#page=136)调校 315 Hz 排气共振及中高转阶次变化。具体增益为游戏调校值。

`exhaust` 检查所有循环的接缝、相邻段中点电平，逐车对比有无录音的输出，并检查怠速、电机回收、相同发动机切镜、增压改装、视角和扬声器采样率。两列 ResidualDb 是关闭录音库后输出**波形之差**的电平，包含回退合成与混音处理的差异，不能换算为“真实录音占比”。`audio` 与 `spaces` 另测轮胎提示、背景音乐开启时的让位、回声及八车并行。

```sh
dotnet run --project Tests/SimGT.Spec.csproj -c Release -- exhaust scenes
dotnet run --project Tests/SimGT.Spec.csproj -c Release -- hybrid
dotnet run --project Tests/SimGT.Spec.csproj -c Release -- audio EngineAudio
dotnet run --project Tests/SimGT.Spec.csproj -c Release -- spaces EngineSpace
```

运行游戏只需打包好的 `Assets/Resources/Audio/Trackside.bytes` 与原有 `Orders.bytes`。要重制采样，将[清单](../../SourceArt/Sound/recordings.json)里的本地母带放在 `SourceArt/Sound/Microphones`。母带随制作环境保留，不随游戏分发。脚本通过 SHA-256 校验实录文件，并只读出 [trackside.py](../../SourceArt/Sound/trackside.py) 与 [fieldwork.py](../../SourceArt/Sound/fieldwork.py) 指定的时间区段。SVJ 本地文件已先截取原素材的 146.0 至 165.5 秒，时间点基于该截段。需要 FFmpeg、NumPy 和 SciPy。

```sh
python3 SourceArt/Sound/trackside.py --notices
```
