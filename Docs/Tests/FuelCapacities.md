# 全车油箱与发车储量

车库有 67 项，66 项使用液体燃料，共 34 种整升容量。最小的是 Autozam AZ-1 的 30 L，最大的是 GT40 Mk I 的推定值 140 L。Honda e 采用 35.5 kWh 电池，燃油容量记为 0。R18、919、499P、963 和 Prius 的混动电量独立于油箱，进站加油不能同时充满混动电池。

## 容量如何选取

按[车型键和车库配置](../../Assets/Scripts/Simulation/Garage.cs)逐项核对，车型顺序对应游戏车库。标称值包含备用油，非整升按最接近的整升处理。原厂资料包含厂商手册及其存档副本。目录为车型数据库或同期规格表，认证为 FIA 认证型号。赛车优先注明取自硬件规格还是指定赛季、场次的允许载油量。游戏固定每一车型的容量，未随每一站的性能平衡调整。定制车保留供体油箱的情况在末列说明。

| 车型键 | 年款和车型 | 油箱 L | 依据 | 来源与取值 |
|---|---|---:|---|---|
| `FD` | 1999 MAZDA RX-7 Type RS · FD3S | 76 | 目录 | [丰田车型档案](https://toyota.jp/ucar/catalog/brand-MAZDA/car-RX7/199901/2500970/) 1999 年 1 月日规 Type RS。 |
| `Civic` | 1997 HONDA Civic Type R · EK9 | 45 | 原厂 | [Honda Fact Book](https://www.honda.co.jp/factbook/auto/CIVIC/19970822/cv97-013.html) 1997 年 8 月 Type R。 |
| `R34` | 2000 NISSAN Skyline GT-R V·spec II · BNR34 | 65 | 目录 | [丰田车型档案](https://toyota.jp/ucar/catalog/brand-NISSAN/car-SKYLINE/200010/1505772/) 2000 年 10 月 V·spec II。 |
| `Ferrari` | 2011 FERRARI 458 Spider · F142 | 86 | 原厂 | [Ferrari 458 Spider](https://www.ferrari.com/en-EN/auto/458-spider) 含 16 L 备用量。 |
| `Turbo` | 1975 PORSCHE 911 Turbo 3.0 · 930 | 80 | 目录 | [Automobile Catalog](https://www.automobile-catalog.com/car/1975/25940/porsche_911_turbo.html) 1975 年欧洲 260 PS 的 3.0 版本。 |
| `R35` | 2007 NISSAN GT-R · R35 | 71 | 目录 | [丰田车型档案](https://toyota.jp/ucar/catalog/brand-NISSAN/car-GTR/200712/10043801/) 2007 年 12 月首批日规 GT-R。 |
| `Trueno` | 1983 TOYOTA Sprinter Trueno GT APEX · AE86 | 50 | 认证 | [FIA A-5179](https://historicdb.fia.com/sites/default/files/car_attachment/1601066401/homologation_form_number_5179_group_a.pdf#page=5) 第 401 项，AE86。 |
| `Roadster` | 1989 EUNOS Roadster · NA6CE | 45 | 目录 | [GAZOO](https://gazoo.com/catalog/maker/EUNOS/EUNOS_ROADSTER/198909/3000128/) 1989 年 9 月 NA6CE 1.6。 |
| `NSX` | 1990 HONDA NSX · NA1 | 70 | 原厂 | [Honda](https://global.honda/jp/news/1990/4900913.html) 发布资料 C30A 手动挡。 |
| `E36` | 1994 BMW M3 Coupé · E36 | 65 | 原厂 | [BMW](https://www.press.bmwgroup.com/italy/article/attachment/T0082320IT/125300#page=6) 历代 M3 1992–95 年 3.0 Coupé，见第 6 页。 |
| `Kenmeri` | 1973 NISSAN Skyline 2000GT-R · KPGC110 | 55 | 目录 | [日规 KPGC110 规格](https://rockyauto.co.jp/user_images/medias/pdf/173/G%E3%83%AF%E3%83%BC%E3%82%AF%E3%82%B9%E6%97%A7%E8%BB%8A%E3%81%AE%E3%81%99%E3%81%B9%E3%81%A6.pdf#page=6) 1973 年 KPGC110。 |
| `Stingray` | 2015 CHEVROLET Corvette Stingray · C7 | 70 | 原厂 | [GM](https://media.gm.com/content/dam/Media/documents/INTL/chevrolet/tech-data/corvette-stingray/Chevrolet-Corvette-Stingray-Technical-Data_en.pdf) 技术表 C7 6.2 L。 |
| `Cooper` | 1968 AUSTIN Mini Cooper S · Mk II | 50 | 认证 | [FIA 5028](https://historicdb.fia.com/sites/default/files/car_attachment/1601034301/homologation_form_number_5028_group_1.pdf#page=5) 采用 2 × 25 L 双箱，见[双油箱沿革](https://www.med-engineering.co.uk/blogs/news/classic-mini-petrol-tanks-essential-tips)。 |
| `Corolla` | 1980 TOYOTA Corolla 1.3 DX · KE70 | 50 | 认证 | [FIA A-5058](https://historicdb.fia.com/sites/default/files/car_attachment/1601071201/homologation_form_number_5058_group_a.pdf#page=5) 第 401 项，KE70。 |
| `Quattro` | 1980 AUDI quattro · B2 | 90 | 认证 | [FIA B-242](https://historicdb.fia.com/sites/default/files/car_attachment/1601078401/homologation_form_number_242_group_b.pdf#page=5) 初代 quattro 的核准容量。 |
| `Elise` | 2004 LOTUS Elise 111R · S2 | 40 | 原厂 | [Lotus 111R](https://xr793.com/wp-content/uploads/2025/01/2004-Lotus-Elise-111R-UK.pdf#page=2) 英国型录标称可装 40 L。 |
| `FordGT` | 1966 FORD GT40 Mk I · GT40 | 140 | 推定 | [Automobile Catalog](https://www.automobile-catalog.com/car/1965/830150/ford_gt40_mk_i.html) 取同代 289 竞赛版两侧合计值。[1966 年公路版资料](https://www.automobile-catalog.com/car/1966/830165/ford_gt40_mk_i_street_version.html)同为 140 L，[FIA 224](https://historicdb.fia.com/sites/default/files/car_attachment/1601034301/homologation_form_number_224_group_4.pdf#page=5)第 5 页容量栏空白，未找到该年竞赛版的容量记录。 |
| `LeMans` | 2013 AUDI R18 e-tron quattro · R18 | 58 | 赛事 | [FIA 2013](https://www.fia.com/sites/default/files/regulation/file/LMP%20%2813-14%29_08.03.2013.pdf#page=5) LMP1 混动柴油组限量，见第 5 页。 |
| `Fit` | 2005 HONDA Fit 1.5S · GD3 | 42 | 目录 | [丰田车型档案](https://toyota.jp/ucar/catalog/brand-HONDA/car-FIT/200512/10031088/) 2005 年 12 月 1.5S FF 5MT。 |
| `Golf` | 1984 VOLKSWAGEN Golf II GTI · Mk 2 | 55 | 沿用 | [Volkswagen](https://www.volkswagen-newsroom.com/en/golf-2-19831991-19470) 厂家回顾列出 Golf II 的 55 L，采用该代标准油箱。 |
| `Uno` | 2001 FIAT Uno Mille Fire · Mille | 50 | 目录 | [Carzin](https://carzin.com.br/fiat/carros/uno-mille/2001/ficha-tecnica/uno-mille-fire-10/) 巴西 2001 年 Mille Fire。 |
| `Swift` | 2020 SUZUKI Swift XG · ZC83S | 37 | 目录 | [丰田车型档案](https://toyota.jp/ucar/catalog/brand-SUZUKI/car-SWIFT/202005/10129650/) 2020 年日规 XG 2WD 5MT。 |
| `Abarth` | 2009 ABARTH 500 · 312 | 35 | 原厂 | [Abarth](https://www.media.stellantis.com/uk-en/abarth/press/abarth-500-rebirth-of-a-legend-press-pack) 发布资料 1.4 T-Jet 135 PS。 |
| `City` | 2020 HONDA Honda e Advance · ZC7 | 0 | 纯电 | [Honda e](https://www.honda.co.uk/content/dam/local/uk/brochures/cars/Honda_e.pdf#page=48) 配置表列出电池容量 35.5 kWh，起步电量与进站补给均按百分比。 |
| `Hako` | 1972 NISSAN Skyline 2000 GT-R · KPGC10 | 100 | 原厂 | [Nissan Heritage](https://www.nissan-global.com/EN/HERITAGE_COLLECTION/skyline_hardtop_2000gt-r.html) 硬顶 KPGC10 双门车型。 |
| `MR2` | 1996 TOYOTA MR2 GT-S · SW20 | 54 | 目录 | [丰田车型档案](https://toyota.jp/ucar/catalog/brand-TOYOTA/car-MR2/199606/1007019/) 1996 年日规 GT-S。 |
| `E30` | 1990 BMW M3 Sport Evolution · E30 | 62 | 原厂 | [BMW](https://www.press.bmwgroup.com/italy/article/attachment/T0082320IT/125300#page=5) 历代 M3 第 5 页 Sport Evolution 2.5 的专用值。 |
| `Mustang` | 1967 FORD Mustang GT Fastback · 390 | 61 | 原厂 | [Ford AMA](https://over-drive-magazine.com/wp-content/uploads/2023/05/1967-FORD-Mustang-AMA-Specs-1-32.pdf#page=12) 规格表 1967 年 390 GT，16 美制加仑合 60.57 L。 |
| `R8` | 2007 AUDI R8 4.2 FSI quattro · 42 | 90 | 目录 | [Carsensor](https://www.carsensor.net/catalog/audi/r8/F001/M001G001/) 2007 年日规 4.2 FSI quattro。 |
| `SVJ` | 2018 LAMBORGHINI Aventador SVJ · LP770-4 | 85 | 目录 | [みんカラ SVJ](https://minkara.carview.co.jp/car/lamborghini/aventador/spec/unit148966/?sls=32883&ti=148966) 双门 ISR。 |
| `LMP` | 2001 AUDI R8 LMP · R8 LMP | 90 | 目录 | [Racing Cars](https://tech-racingcars.wikidot.com/audi-r8) 2001 年 LMP900，按 2003 年前规格。 |
| `GT1` | 1998 PORSCHE 911 GT1 ’98 · GT1-98 | 100 | 目录 | [Ultimatecarpage](https://www.ultimatecarpage.com/spec/651/Porsche-911-GT1--98.html) 1998 年竞赛版。 |
| `LMS` | 2016 AUDI R8 LMS GT3 · LMS | 120 | 原厂 | [Audi Sport](https://uploads.audi-mediacenter.com/system/production/uploaded_files/434/file/732a808eb6bebec6871825b4bf433e2eb49398bd/150115_Pressemappe_Audi_GT_Sport_2016_Technische_Daten_GB.pdf#page=1) 2016 年 R8 LMS 技术表。 |
| `Hybrid` | 2017 PORSCHE 919 Hybrid · 919 | 62 | 原厂 | [Porsche LMP1](https://newsroom.porsche.com/dam/jcr%3A7c981d12-d361-4158-8c0b-4ba930696f40/Press-kit_LMP1_2017_English_Web.pdf#page=15) 2017 技术表 62.3 L，整升取 62。 |
| `EcoGT` | 2016 FORD GT LM GTE · GT-LM | 98 | 赛事 | [FIA D0021](https://www.fia.com/sites/default/files/16-d0021-lmgte-bop_updated_160609.pdf#page=2) 2016 勒芒 6 月 9 日 BoP，90 + 8 L。 |
| `Carrera` | 2020 PORSCHE 911 Carrera 4S · 992 | 67 | 原厂 | [Porsche US](https://newsroom.porsche.com/dam/jcr%3Ad5712d5c-b376-41d9-8201-09731162e143/2020_911_Carrera_S_and_911_Carrera_4S_US_specifications.pdf.PDF) Carrera 4S，17.6 美制加仑合 66.62 L。 |
| `Savanna` | 1989 MAZDA Savanna RX-7 GT-X · FC3S | 70 | 目录 | [丰田车型档案](https://toyota.jp/ucar/catalog/brand-MAZDA/car-SAVANNA_RX7/198904/2501608/) 1989 年 GT-X。 |
| `Bug` | 1964 VOLKSWAGEN Beetle 1200 · Typ 1 | 40 | 原厂 | [Volkswagen 1200](https://www.notice-facile.com/en/manual/3134721/volkswagen%2B1964-1200) 1964 用户手册容量表。 |
| `Yaris` | 2018 TOYOTA Yaris 1.5 VX · XP150 | 42 | 原厂 | [Toyota India](https://www.team-bhp.com/forum/attachments/official-new-car-reviews/1815852d1541525583-toyota-yaris-official-review-2018-07-20-yaris.pdf#page=22) 1.5 VX CVT。 |
| `Supra` | 1993 TOYOTA Supra RZ · JZA80 | 70 | 目录 | [丰田车型档案](https://toyota.jp/ucar/catalog/brand-TOYOTA/car-SUPRA/199305/1000910/) 1993 年日规 RZ 6MT。 |
| `Altezza` | 2001 TOYOTA Altezza RS200 Z Edition · SXE10 | 60 | 目录 | [丰田车型档案](https://toyota.jp/ucar/catalog/brand-TOYOTA/car-ALTEZZA/200105/1009947/) 2001 年 RS200 Z Edition，改装仍保留原箱。 |
| `AMGGT` | 2017 MERCEDES-AMG GT R · C190 | 65 | 原厂 | [Mercedes-AMG](https://www.rkg.de/fileadmin/user_upload/AMG_GT_R_C190_catalogue_NP_0317_00_DEU_eMB.pdf#page=36) 德版 GT R，含 10 L 备用量。 |
| `LC500` | 2017 LEXUS LC 500 S Package · URZ100 | 82 | 目录 | [丰田车型档案](https://toyota.jp/ucar/catalog/brand-LEXUS/car-LC/201704/10109790/) 2017 年 S Package。 |
| `GRYaris` | 2024 TOYOTA GR Yaris RZ High Performance · GXPA16 | 50 | 原厂 | [Toyota](https://toyota.jp/pages/contents/gryaris/001_p_002/5.0/pdf/spec/gryaris_spec_202403.pdf#page=1) 日本 2024 年 RZ High Performance 6iMT。 |
| `MustangGT3` | 2024 FORD Mustang GT3 · S650 | 113 | 赛事 | [IMSA 24-70](https://www.imsa.com/wp-content/uploads/sites/32/2024/10/01/TB-IWSC-24-70-MRRA-BoP-10012024.pdf#page=5) 2024 年 Road Atlanta，GTD PRO 总容量。 |
| `M4GT3` | 2025 BMW M4 GT3 EVO · G82 | 120 | 车队 | [Team WRT](https://www.w-racingteam.com/racing/cars/bmw-m4-gt3-evo) 赛车技术规格，EVO 版。 |
| `MaseratiGT3` | 2023 MASERATI GT2 · MC20 | 120 | 原厂 | [Maserati GT2](https://www.maserati.com/gb/en/corse/gt2/gt2-technical-specifications) MC20 系 GT2，FT3 安全油箱。 |
| `AMGGT3` | 2020 MERCEDES-AMG GT3 EVO · C190 | 120 | 原厂 | [Mercedes-AMG Customer Racing](https://customerracing.mercedes-amg.com/dam/acr/dokumente/2020/2020_GT3-GT4_Brochure.pdf/_jcr_content/renditions/original.1596443534004./2020_GT3-GT4_Brochure.pdf#page=11) 2020 款 GT3 安全油箱。 |
| `SupraGT300` | 2021 TOYOTA GR Supra GT300 · A90 | 100 | 推定 | [Car Watch](https://car.watch.impress.co.jp/docs/news/1276703.html) 暂取 2020 年 JAF 组别口径。[车队资料](https://supergt.net/teams_and_drivers/old_team?team_id=4222)未列油量，2021 年[另一款 GT300](https://jp.motorsport.com/all/news/sgt-2021-fuji2-subaru/6822465/)已扩容，不能据此推及本车。 |
| `CorvetteGT3` | 2022 CHEVROLET Corvette C8.R · GTD PRO | 88 | 赛事 | [IMSA 22-19](https://www.imsa.com/wp-content/uploads/sites/32/2022/05/05/TB-IWSC-22-19-Mid-Ohio-BoP-05052022.pdf#page=5) 2022 年 Mid-Ohio，C8.R GTD。 |
| `FerrariGT3` | 2024 FERRARI 296 GT3 · F171 | 105 | 赛事 | [IMSA 24-70](https://www.imsa.com/wp-content/uploads/sites/32/2024/10/01/TB-IWSC-24-70-MRRA-BoP-10012024.pdf#page=5) 2024 年 Road Atlanta，296 GT3。 |
| `GT3RS` | 2023 PORSCHE 911 GT3 RS · 992 | 64 | 原厂 | [Porsche](https://newsroom.porsche.com/dam/jcr%3A1d390f77-93c3-49c0-89c7-634f5f02b26a/S22_3515_en.pdf) 使用标配油箱，未选装 90 L。 |
| `M3Comp` | 2021 BMW M3 Competition · G80 | 59 | 原厂 | [BMW Group](https://www.press.bmwgroup.com/global/article/attachment/T0316649EN/476823#page=3) G80 Competition Sedan。 |
| `SLS` | 2010 MERCEDES-AMG SLS AMG · C197 | 85 | 原厂 | [Mercedes-Benz](https://www.ausmotive.com/2009/09/10/mercedes-benz-sls-amg-photo-gallery.html) 技术资料 C197 双门，含 14 L 备用量。 |
| `AMGGT16` | 2016 MERCEDES-AMG GT · C190 | 75 | 原厂 | [Mercedes-AMG](https://xr793.com/wp-content/uploads/2022/12/2015-Mercedes-Benz-AMG-GT-V2-UK.pdf#page=40) 英版 GT 基础款，含 10 L 备用量。 |
| `GRSupra` | 2019 TOYOTA GR Supra RZ · A90 | 52 | 原厂 | [Toyota](https://toyota.jp/pages/contents/carlineup/archive/supra/2019-05/pdf/supra_main_s_201905.pdf) 日本 2019 年 5 月 RZ。 |
| `Evo3` | 1995 MITSUBISHI Lancer Evolution III GSR · CE9A | 50 | 目录 | [丰田车型档案](https://toyota.jp/ucar/catalog/brand-MITSUBISHI/car-LANCER/199502/4005896/) 1995 年 2 月 GSR。 |
| `Evo9` | 2006 MITSUBISHI Lancer Evolution IX MR · CT9A | 55 | 目录 | [丰田车型档案](https://toyota.jp/ucar/catalog/brand-MITSUBISHI/car-LANCER/200608/10035874/) 2006 年 8 月 GSR Evolution IX MR。 |
| `EvoX` | 2015 MITSUBISHI Lancer Evolution Final Edition · CZ4A | 55 | 目录 | [丰田车型档案](https://toyota.jp/ucar/catalog/brand-MITSUBISHI/car-LANCER/201508/10096712/) 2015 年 8 月 Final Edition。 |
| `Evo9Wide` | 2006 MITSUBISHI Lancer Evolution IX Widebody · CT9A W | 55 | 沿用 | [CT9A](https://toyota.jp/ucar/catalog/brand-MITSUBISHI/car-LANCER/200608/10035874/) 原车档案 自定义宽体保留 Evo IX MR 油箱。 |
| `Mazda787B` | 1991 MAZDA 787B · R26B | 100 | 目录 | [1991 勒芒 55 号车资料](https://www.racingcardraws.com/product/mazda-787b-n-55/)列 100 L。早期 [FIA C1 规则 §257](https://historicdb.fia.com/sites/default/files/regulations/1439544603/appendix_j_1989.pdf#page=40)也给出 100 L 车载上限，仅作同代交叉参照。未找到这台底盘的原厂油箱证书。 |
| `Ferrari499P` | 2024 FERRARI 499P · LMH | 90 | 推定 | [FIA 斯帕站性能表第 2 页](https://www.fia.com/sites/default/files/wec_2024_d37_hypercar_bop_07052024_0.pdf#page=2)给单段能量 905 MJ。[独立车型目录](https://made-in-maranello.fr/en/model/ferrari-499p)列 90 L，未获厂商容量表确认。 |
| `Porsche963` | 2023 PORSCHE 963 · LMDh | 90 | 推定 | [Porsche 963 技术资料](https://newsroom.porsche.com/en_US/2023/motorsport/porsche-hypercar-gtp-prototype-963-technology-31050.html)确认后轴混动架构。[同站性能表](https://www.fia.com/sites/default/files/wec_2024_d37_hypercar_bop_07052024_0.pdf#page=2)列 904 MJ，游戏与 499P 采用同一容量假设。 |
| `Z432` | 1969 NISSAN Fairlady Z 432 · PS30 | 60 | 目录 | [日规 PS30 原始车型规格汇编](https://clicccar.com/2020/09/16/1012938/)，1969 年 10 月 S20 五速版。 |
| `Z240` | 1971 NISSAN Fairlady 240Z Wide · S30 | 60 | 沿用 | [FIA 3023，H(L)S30 第 2 页第 7 项](https://historicdb.fia.com/sites/default/files/car_attachment/1601076601/homologation_form_number_3023_group_b.pdf#page=2)，含备用油 60 L。游戏宽体沿用 240Z 基础车型油箱。 |
| `AZ1` | 1992 MAZDA Autozam AZ-1 · PG6SA | 30 | 目录 | [丰田车型档案](https://toyota.jp/ucar/catalog/brand-MAZDA/car-AUTOZAM_AZ1/199210/2501730/)，1992 年 10 月标准型。 |
| `Prius` | 2012 TOYOTA Prius · ZVW30 | 45 | 目录 | [丰田车型档案](https://toyota.jp/ucar/catalog/brand-TOYOTA/car-PRIUS/201112/10073435/)，2011 年 12 月至 2012 年 10 月的 ZVW30 S，非插电式。 |

**如何理解两台混动原型车的 90 L**。FIA 2024 年斯帕站的表格列出每个驾驶段可用的能量，单位是 MJ。两车限额相差约 0.1%，游戏为了给同组别赛车一个接近的补给基准，按同一容量模拟。表格没有给出这两辆实车的油箱容积，单段能量也不能直接折成升数。实际游戏续航还受动力分配、驾驶方式和制动回收影响。混动功率与电量测试见[混动回归](HybridDrive.md)。

## 发车和补给

- [发车页](../../Assets/Scripts/Frontend/GridSetup.cs)默认满载。允许自选的燃油车从 1 L 起，每步 1 L。Honda e 从 5% 起，每步 5 个百分点，100 表示满电。
- [车辆储量](../../Assets/Scripts/Simulation/Vehicle.cs)中，`Capacity` 和 `Stored` 分别为上限和当前值，以升或电量百分点计，`Remaining` 为 0–1 比例。模拟按 240 Hz 用双精度累计油耗。燃料质量统一使用 0.741 kg/L，未细分柴油。纯电车电量不改变车重，车辆姿态复位保留余量。
- [进站处理](../../Assets/Scripts/Simulation/Session.cs)取计划量和空余容量中较小的一项。游戏补给速度为 3.4 L/s 或每秒 16 个电量百分点，补给前另留 0.74 秒。可以跳过或提前结束。[维修区限速与计时](PitLane.md)单独计算。
- [联机测试](../../Tests/Online/Loopback.cs)按当前车型列表逐车生成 25% 和 75% 两个储量快照，检查远端插值还原到 50%、本地预测保持 75%。线上传比例，接收方按所选车辆的容量还原。

## 本轮离线回归

`Tests/run service` 在当前 67 项车库中完成 71,072 项检查，全部通过。包括[逐车容量、耗油、纯电及混动怠速、载重、空箱和超量限制](../../Tests/ServiceChecks.cs)，以及定量补给、加满、换胎和截断等流程。通过代表游戏数据与运行行为相符，不能替代对真实车辆容量的查证。

`Tests/run lab` 的[制动测试](../../Tests/Dynamics.cs)会写出 `.work/logs/LoadStops.csv`。共 149 组装载与轮胎组合，从 100 km/h 冷胎刹停。历史基准请求 34 L 和 Sport 胎，若容量不足则按上限装载，因此 AZ-1 的基准与满载均为 30 L。随后测满载 Sport，出厂胎不同的车另测满载出厂胎。电动车只测满电。每组均复测干地、湿地、雨胎和关闭 ABS。

### 制动与 ABS 复测

原有四项偏差涉及三辆车。修正后，2,189 项检查全部通过。判据保持不变。

- 赛车干地制动距离须大于 22 米且小于 34 米，公路车须大于 28 米且小于 49 米。
- 同胎湿地制动距离须超过干地的 1.12 倍。以该湿地距离为基准，换雨胎后须低于 94%，关闭 ABS 后须超过 104%。

[149 组完整结果](LoadStops.csv)由 `Tests/run lab` 生成。表内斜线前后分别是干地和湿地距离，单位为米。

| 车型 | 34 L · Sport | 满油 · Sport | 满油 · 出厂胎 | 修正前偏差 |
|---|---:|---:|---:|---|
| Uno Mille | 45.7046 / 52.0104 | 46.0941 / 52.1026 | 同 Sport | 满油湿地差 0.0458 m |
| R8 LMS | 32.8653 / 49.0541 | 32.9665 / 49.1775 | 29.8545 / 74.5547 | 满油 Sport 干地超 0.1305 m |
| Maserati GT2 | 33.8244 / 49.5543 | 33.8915 / 49.6442 | 30.2328 / 75.5457 | Sport 干地基准超 1.5553 m，满油超 0.9435 m |

- Uno 原设定下干路前轮还有余力，后轮已在持续调压。[出厂前制动力占比](../../SourceArt/Vehicles/Handling.py)从 65% 调到 66%，不重写已有调校。满油湿地距离高于要求 0.4772 米。
- 两款赛车原先会在急刹初段过度卸压。现在按车轮滑移和胎面变形的滞后逐步泄压与回压，转向时给横向抓地留余量。未增加制动力矩或轮胎抓地力。两车出厂胎均为 RaceMedium，湿地保留同胎用于对照，满油换 Rain 后分别为 39.1383 和 39.3782 米。
- [Audi Sport 的 2016 R8 LMS 技术表](https://uploads.audi-mediacenter.com/system/production/uploaded_files/59/file/792b68599828ece0e585b0682a8998218a76cc87/150105_Technische_Daten_Audi_R8_LMS_2015_GB.pdf?1484226768=&disposition=attachment#page=1)和 [Maserati GT2 原厂技术表](https://www.maserati.com/global/en/corse/gt2/gt2-technical-specifications)确认了赛车 ABS 配置。调压算法、系数与表中制动距离均为游戏仿真结果。

### 额外覆盖与边界

[逐升装载扫描](BrakeLoadSweep.csv)单独覆盖 66 款燃油车从 1 升到满载的 4,684 个装载状态。每升重新建车，按同样流程测试 Sport，另测 16 辆赛车共 1,574 个 RaceMedium 状态。三辆修正车型的所有装载均符合原判据，另 63 辆燃油车的扫描汇总与修正前一致。原有 `lab` 只检查基准与满载。扩展扫描中仍有 Mustang GT3 的 52/113 和 M4 GT3 的 5/120 个中间油量样本在 Sport 干路超过 34 米，最远分别为 34.2988 和 34.0459 米。两车 RaceMedium 全部通过。

三辆车以自动挡在 TC、SZ、FJ、NG、IM、LS 共跑 48 圈，覆盖晴天出厂胎、暴雨雨胎及两款赛车晴天 Sport，均完成且无撞墙或四轮出界。原有 50 课使用同一教练和成绩标准，修改前后的用时、评分和逐帧位置校验值一致。这些数据只描述游戏中的车辆模型。
