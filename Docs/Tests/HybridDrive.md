# Prius、499P 与 963 的混动回归

三车的标称功率均代表整套动力总成。测试按每个物理步的前后桥扭矩和相应角速度计算输出，检查两轴功率之和不超过当时的系统功率预算乘以传动效率。回收、发电和电助力各自核算，并扣除充放电损耗。原有 R18、919 的标定保持独立。

## Prius ZVW30

美国版 2012 Prius 的汽油机输出 98 hp，整套系统为 134 hp，折合约 136 PS 或 100 kW。英国资料给出 27 kW 电池输出和 10.4 秒的 0–62 mph 加速时间。动力电机 MG2 的 60 kW 包含由汽油机带动 MG1 发电提供的部分。游戏只将电池净放电量计入额外动力。[Toyota 美国 2012 款资料](https://pressroom.toyota.com/2012-toyota-prius-hybrid-styling-advanced-infotainment-features/) [Toyota 英国第三代 Prius 技术说明](https://media.toyota.co.uk/new-toyota-prius-technology-and-innovation/) [Toyota 欧洲技术参数，第 23 页](https://newsroom.toyota.eu/download/251986/toyota-geneva-2014-ms-en.pdf#page=23)

仿真采用 30 齿太阳轮与 78 齿齿圈、3.267 主减速比、2.636 电机减速比和 13,500 rpm 的 MG2 转速上限。发动机与电机分别受 142 Nm 和 207 Nm 约束。MG1 转速边界 10,000 rpm、201.6 V 6.5 Ah 电池中 40% 的可用区间、85.5% 等效传动效率和原厂约 180 km/h 的平滑限速均作为游戏标定。没有逐个求解行星架和两台电机的电流与热状态。[橡树岭国家实验室动力拆测，第 50 页](https://info.ornl.gov/sites/publications/files/Pub26762.pdf#page=50) [电机减速机构，第 17 页](https://info.ornl.gov/sites/publications/files/Pub46325.pdf#page=17) [驱动电机试验，第 115 页](https://info.ornl.gov/sites/publications/files/Pub21475.pdf#page=115)

低速轻踩可纯电行驶。发动机按需求、车速和储能余量起停，油门加深时连续升转。D 与 R 之间可以切换，手动升挡不会产生虚拟挡位。旧存档里的多挡齿比字段继续保留并忽略。松油时，在前轮制动能力内分配回收制动力，满电或回收调至零仍保留高速发动机制动。轻点油门可抵消拖曳。

## 原型车

* 499P 保留 680 PS 总功率和 200 kW 前电机上限。干地、湿地均采用 2024 年斯帕站公布的 190 km/h 前桥驱动门槛，未套用该站整套 BoP。低速为后驱，高速按前后轴实际转速分配功率。前桥助力增加时后桥等量扣回。2.7 MJ 可用储能是仿真设定。[FIA WEC 499P 发布资料](https://www.fiawec.com/en/news/la-ferrari-499p/7470) [FIA 斯帕站 BoP，第 2 页](https://www.fia.com/sites/default/files/wec_2024_d37_hypercar_bop_07052024_0.pdf#page=2)
* 963 的电机与发动机共用后轮传动路径。采用 1.35 kWh 电池和 50 kW 助力上限，电助力替代等额燃油机输出。游戏沿用 700 PS 的车型标定，回收上限取 50 kW。具体赛事的动力平衡和电池保护策略会有差异。[Porsche 963 技术说明](https://newsroom.porsche.com/en_US/2023/motorsport/porsche-hypercar-gtp-prototype-963-technology-31050.html)

仪表中的 HYB 或 ERS 百分比表示当前可用储能窗口。加油仍以升为单位。复位不补充混动电量。网络沿用原有储能字段，远端车辆未新增逐帧电功率传输。

## 复测

在仓库根目录运行 `Tests/run hybrid`。逐 240 Hz 物理步检查功率与储能，20 Hz 采样输出到 `.work/logs/HybridDrive.csv`。四套配置依次为原厂、两套推荐改装、改装商店整车。以下为原厂满油直线工况，Prius 全油门 48 秒，原型车各 14 秒，随后紧急制动。表中是本次工况峰值。

| 车型 | 0–100 km/h | 两轴合计功率 | 电助力 | 回收 | 首次前桥正向驱动 |
|---|---:|---:|---:|---:|---|
| Prius | 10.43 s | 85.50 kW | 27.00 kW | 27.00 kW | 起步 |
| 499P | 3.38 s | 456.70 kW | 122.35 kW | 200.00 kW | 190.034 km/h |
| 963 | 3.33 s | 465.66 kW | 50.00 kW | 50.00 kW | 全程无 |

* Prius 的 0–60 mph 用时 9.83 秒。由 92 km/h 松油 2 秒，默认回收时降至 85.91 km/h 并补入 24.1 kJ，关闭回收时降至 88.99 km/h，保持 5.2% 踏板滑行时为 89.94 km/h。停车静音、纯电滚动、发动机介入分别在驾驶员和对手音频路径检查。
* 四套 499P 的第一次前桥驱动发生在 190.006–190.072 km/h。三车十二套加速及制动测试的最大储能核算误差为 69.6 J。混动测试共 397,560 项断言通过。
* `Tests/run shifts` 保留原判据。963 在关闭牵引力控制时，后轴空转后的二升三曾高估接合转速约 450 rpm。仅该车改用接合物理步的轮速预测后，65 辆有级变速车最大偏差为原厂 140.1 rpm、其余测试 143.4 rpm。
* 另通过 `ev`、`endurance`、`drive`、`gridpedal`、`engineering`、`workshop`、`service`、`exhaust`。这些结果来自独立 .NET 物理与音频回归，座舱数字表的实际可见性由游戏画面检查。
