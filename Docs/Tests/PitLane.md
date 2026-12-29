# 维修区限速与进出站

每场比赛全车共用同一上限。车手在分流处把车驶入维修道后，游戏接管制动、限速和出站汇流。车速在**入口限速线前**降下来，驶过**解除线**才可以继续提速。车位等待、弯道和汇入车流都可能让实际车速低于上限。预约可提前安排服务，直接驶入也能触发。

## 赛道与赛事规则

[限速选择和控制线](../../Assets/Scripts/Simulation/PitRegulations.cs)先检查五个场地特例，再检查[国际 GT 邀请赛](../../Assets/Scripts/Simulation/GTSeries.cs)，其次是耐力赛和其他锦标赛。其余模式归入常规列。表中三列是规则函数返回值，未开放的赛道与杯赛组合也列出以便回归。速度单位为 km/h，戴通纳除外。

- 常规 GP 采用 80。依据 [FIA F1 2026 运动规则 B1.6.3(a)](https://api.fia.com/system/files/documents/fia_2026_f1_regulations_-_section_b_sporting_-_iss_06_-_2026-04-28.pdf#page=10)，真实赛事总监可以另定上限。
- 耐力赛、普通杯赛及未另定的常规路线采用 60。参考 [FIA WEC 2026 运动规则，p.39](https://api.fia.com/system/files/documents/2026_fia_world_endurance_championship_sporting_regulations_clean_v1.2wmsc.pdf#page=39)。
- 国际 GT 邀请赛采用 50。参考 [2025 FIA GT 世界杯 §32.15](https://www.fia.com/sites/default/files/2025_fia_gt_world_cup_-_sporting_regulations_-_approved_by_wmsc_26.02.2025.pdf#page=23)。筑波、菲利普岛、布兰兹哈奇、东京高速和戴通纳优先使用本站规则。

桩号以游戏计时线为零，负值在过线前，正值在过线后。下列每一对桩号均为**游戏设定**。赛事图可用于核对分流、车库与汇流的大致关系，没有提供可直接换算到本项目的米桩。区段长度按本次[线路数据](../../Assets/Resources/Courses)的维修道快车线，在两个控制点间逐整数桩累加水平距离，四舍五入到 0.1 m。它不含进出停车位的绕行。

| 路线 | 常规 | 耐力及普通杯赛 | 国际 GT | 限速 / 解除桩号（m） | 区段长（m） | 选值依据和取舍 |
|---|---:|---:|---:|---:|---:|---|
| TC 筑波 | 40 | 40 | 40 | -87 / +111 | 196.6 | [筑波 2026 四轮规则，p.17](https://www.tsukuba-circuit.jp/race/tsukuba-series/pdf/4_rulebook2026.pdf#page=17)，维修道 40。 |
| LS 拉古纳塞卡 | 60 | 60 | 50 | -319 / +144 | 444.5 | [IMSA 兰博基尼单一品牌赛规 §32.3](https://www.imsa.com/wp-content/uploads/sites/32/2025/04/23/2025-IMSA-SPORTING-REGULATIONS-and-SSR-LST-Blackline-042325.pdf#page=37) 为 60。此处借用该系列规则。 |
| SZ 铃鹿 | 80 | 60 | 50 | -90 / +356 | 444.5 | [日本 GP 维修区图，p.3](https://www.fia.com/system/files/decision-document/2025_japanese_grand_prix_-_event_notes_-_circuit_map_pit_lane_quarantine_and_red_zone.pdf#page=3)，常规按 GP。 |
| FJ 富士 | 60 | 60 | 50 | -128 / +430 | 559.4 | [富士速度限制线图，p.53](https://fsw.tv/freeinfo/pdf-cms/037d8261e350ca041ea22d352abcc709cec35fab.pdf#page=53)，图示 60 及起止线。 |
| BH 布兰兹哈奇 | 50 | 50 | 50 | -270 / +17 | 281.6 | [GT 世界挑战赛欧洲站简报 §1.3](https://www.gt-world-challenge-europe.com/documents/notice/9078/35-6815c4a3bd26169b5adaa791-03-05-2025-07-24.pdf#page=1)，本站 50。 |
| MN 蒙扎 | 80 | 60 | 50 | -74 / +319 | 391.5 | [意大利 GP 维修区图，p.2](https://www.fia.com/sites/default/files/decision-document/2022%20Italian%20Grand%20Prix%20-%20Event%20Notes%20-%20Pit%20Lane%20Drawing%2C%20Red%20Zone%20and%20Pirelli%20Preview.pdf#page=2)，常规按 GP。 |
| SP 斯帕 | 80 | 60 | 50 | -81 / +282 | 363.8 | [比利时 GP 场地图](https://www.fia.com/system/files/decision-document/2025_belgian_grand_prix_-_event_notes_-_circuit_map_pit_lane_emergency_exits_quarantine_zone_and_red_zones.pdf#page=2)。国际 GT 另参考[斯帕车手简报](https://www.gt-world-challenge-europe.com/documents/notice/5279/Drivers%2Band%2BCompetitors%27%2BBriefing%2BNotes.pdf#page=1)的 50。 |
| RB 红牛环 | 80 | 60 | 50 | -121 / +300 | 420.5 | [奥地利 GP 维修区图，p.7](https://www.fia.com/sites/default/files/decision-document/2019%20Austrian%20Grand%20Prix%20-%20Race%20Directors%27%20Event%20Notes%20Version%202.pdf#page=7)，常规按 GP。 |
| IM 伊莫拉 | 80 | 60 | 50 | -316 / +211 | 520.7 | [艾米利亚-罗马涅 GP 维修区图，p.3](https://www.fia.com/system/files/decision-document/2025_emilia_romagna_grand_prix_-_race_director_event_notes_-_circuit_map_pit_lane_emergency_exits_quarantine_zone_and_red_zones.pdf#page=3)，常规按 GP。 |
| YM 亚斯码头 | 80 | 60 | 50 | -102 / +292 | 394.0 | [阿布扎比 F2 场地图，p.10](https://www.fia.com/sites/default/files/decision-document/2024%20Yas%20Marina%20Event%20-%20F2%20Event%20Notes.pdf#page=10)只参考出入口走向，常规速度按 GP。 |
| TK 东京高速 | 50 | 50 | 50 | -170 / +185 | 355.0 | 游戏城市路线。窄入口沿用 GT 的 50，属设计取值。 |
| PI 菲利普岛 | 40 | 40 | 40 | -697 / +29 | 666.4 | [2025 澳大利亚 GT 第一站公告 1](https://www.gt-world-challenge-australia.com/documents/notice/294/BULLETIN%2BNo%2B1%2B-%2BGTWC%2BAustralia%2BPhillip%2BIsland%2BRound%2B1.pdf#page=1)，本站 40。 |
| DY 戴通纳椭圆 | 55 mph | 55 mph | 55 mph | -299 / +300 | 567.8 | [2025 NASCAR 速度表](https://rbfiles.ndms.nascar.com/2025/02/2025-PIT-ROAD-SPEED-CHART_REVB.pdf#page=1)，采用椭圆赛道 55 mph。 |
| NN 北环 | 60 | 60 | 50 | -84 / +159 | 228.2 | [赛道官方 T13 计时基准](https://www.nuerburgring.de/info/nuerburgring/records?locale=en)。短维修道采用游戏耐力基准 60。 |
| NG 现代GP | 80 | 60 | 50 | -89 / +388 | 474.0 | [2020 艾费尔 GP 赛事文件](https://www.fia.com/sites/default/files/decision-document/2020%20Eifel%20Grand%20Prix%20-%20Race%20Directors%27%20Event%20Notes%20Version%203.pdf#page=13)，常规按 GP。 |
| NE 24小时组合 | 60 | 60 | 50 | -89 / +388 | 475.4 | [2025 ADAC 纽博格林 24 小时赛规，p.45](https://www.24h-information.de/formulare/5588/24h_race_regulations_2025.en.pdf#page=45)明确 60。 |

**三条纽博格林布局**。北环 NN 全长 20,832 m，以 T13 为基准。此处使用短维修道，限速来自游戏设定。现代大奖赛 NG 为 5,148 m，24 小时组合 NE 为 25,378 m。两者共用主看台前的维修区和 −89 / +388 桩。NG 的常规上限是 80，NE 的常规上限是 60。比赛改为耐力模式，两者都是 60。两条路线的分流路径和中心线采样不同，所以相同桩号对应的弧长略有差别。

**计量与路牌**。戴通纳按 55 × 0.44704 = 24.5872 m/s 计算，即 88.51392 km/h。菜单显示的 89 只作换算提示。[场边标志](../../Assets/Scripts/View/PitLimitMarkers.cs)跟随当前比赛规则。菲利普岛沿用模型中的标牌与横线，戴通纳沿用模型中的横线。

## 自行驶入、停车与汇出

1. [护栏开口](../../SourceArt/pitgates.py)限定分流位置。[入口判断](../../Assets/Scripts/Simulation/Road.cs)还检查车辆中心、维修道横向位置和护栏边界。车辆中心需越过赛道边界至少 0.51 m。捕获窗口在分隔墙前 1.5 桩或限速点前 16 桩中较早者截止，压路肩不会单独触发。
2. 限速区为 `[limitIn, limitOut)`。[行驶控制](../../Assets/Scripts/Simulation/Session.cs)通过 `PitArc` 计算到入口的剩余路程。默认制动预算为 9.4 m/s²，提前 2.6 m 留给车头。进入约 2.45 m 加一步行程的保护范围时，控制器直接限制上限。极晚进站时允许引导制动超过预算。
3. 停稳后，换胎先于补给。允许保留原胎、取消补给或在补给中停下。[容量与单位](FuelCapacities.md)随车型。通过解除线后，车辆仍在引导路径上，曲率、车流和剩余距离共同决定加速及交还操控的时间。
4. 进站圈和出站圈标记为 `Invalid.Service`。仍记录圈时和标记圈最佳值，干净圈最佳值单独保存。初始短发车圈另有标记。

## 游戏内物理回归

`Tests/run pitspeed` 在独立 .NET 物理场景中以 240 Hz 执行。[脚本](../../Tests/PitApproach.cs)每条路线测试 5 次，覆盖 132、227、355 km/h 的早、中、晚驶入，170 km/h 的国际 GT 邀请赛和暴雨耐力赛。使用 R35，国际 GT 使用 R8 LMS。车速是放置车辆时的初值，第一次限速采样在实际过线时取得。接管后仍持续输入满油门和反向转向。16 条路线、80 次进站、672 项检查全部通过。区间最高速度均未超过上限，判断容差 0.002 m/s。每站另检查 8 个车位、转速、停车、还车和圈时有效性。

更换 R8 LMS 与 Maserati GT2 的 ABS 调压逻辑后，重跑上述 672 项检查，全部通过。国际 GT 组的 16 次进站均使用 R8 LMS、32 L 载油和 170 km/h 初速。进站引导使用 `pitV` 管控速度，不能用这组数据评估紧急制动。可对照[平直试验道上的制动与 ABS 复测](FuelCapacities.md#制动与-abs-复测)查看 34 L、满油和逐升装载的结果。

下表第一列为脚本沿维修道中心逐桩试探得到的最早和最晚触发位置，不能代替实际限速线。其余列只取常规模式 132 km/h 早入这一例。时间从场景开始算，车速均为 km/h，取控制器的 `pitV`。末列为越过解除线至交还操控之间的最高值。

| 路线 | 首 / 末可触发桩（m） | 进入限速区（s） | 刚入区 | 区间最高 | 解除后最高 |
|---|---:|---:|---:|---:|---:|
| TC | -313 / -274 | 8.54 | 40.00 | 40.00 | 85.45 |
| LS | -425 / -356 | 4.48 | 25.92 | 60.00 | 153.00 |
| SZ | -232 / -156 | 4.12 | 80.00 | 80.00 | 130.88 |
| FJ | -539 / -196 | 13.39 | 60.00 | 60.00 | 141.57 |
| BH | -362 / -303 | 4.38 | 50.00 | 50.00 | 125.50 |
| MN | -183 / -107 | 3.32 | 80.00 | 80.00 | 150.12 |
| SP | -202 / -169 | 6.24 | 80.00 | 80.00 | 95.66 |
| RB | -449 / -407 | 11.70 | 80.00 | 80.00 | 131.53 |
| IM | -466 / -378 | 4.39 | 80.00 | 80.00 | 179.70 |
| YM | -181 / -130 | 2.07 | 80.00 | 80.00 | 120.44 |
| TK | -259 / -196 | 3.30 | 50.00 | 50.00 | 129.81 |
| PI | -725 / -714 | 1.31 | 40.00 | 40.00 | 127.52 |
| DY | -436 / -316 | 4.00 | 88.51 | 88.51 | 165.16 |
| NN | -145 / -119 | 2.61 | 60.00 | 60.00 | 91.79 |
| NG | -440 / -373 | 13.93 | 80.00 | 80.00 | 127.10 |
| NE | -326 / -266 | 7.15 | 60.00 | 60.00 | 120.57 |

拉古纳塞卡早入时受弯道限制，入区仅 25.92 km/h，稍后达到 60。解除后最高值随路况而变。另一个极端是菲利普岛以 355 km/h 从最晚位置切入，限速点之前只余约 16 m，引导控制器的瞬时减速度达 341.41 m/s²。这项压力测试只验证能否安全接管及遵守游戏限速，不能用来推断车辆刹车性能或实车制动点。
