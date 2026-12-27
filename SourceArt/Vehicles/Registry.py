"""Metric reference geometry and performance data for additional cars.
For measurements and adaptations see Docs/Sources.md and Docs/Dimensions.md.
Numbers here are target variants, not a dyno measurement of the artist's car.
"""
from dataclasses import dataclass
from pathlib import Path
from typing import NamedTuple

class RoadSpec(NamedTuple):
    identity:tuple   # make, name, code, year, engine, drive, cylinders
    size:tuple       # mm L W H WB track F/R radius F/R tyre width F/R
    power:tuple      # kg, PS, Nm, max torque rpm, power rpm, limit
    chassis:tuple    # cg, front share, CdA, downforce area, springs Hz, lag, shift
    gears:tuple      # final, reverse, forward
    torque:tuple     # measured peaks constrained in generator, other knots estimated
    price:int
    colour:int
    ref:str
    source:str
    @property
    def metres(self):return tuple(v*.001 for v in self.size)

cars={
    'Trueno':RoadSpec(('TOYOTA','Sprinter Trueno GT APEX','AE86',1983,'4A-GEU   1.6 L   I4  NA','FR',4),
        (4205,1625,1335,2400,1355,1345,295,295,185,185),
        (940,130,149,5200,6600,7600),(.486,.528,.694,.003,1.47,0,.262),
        (4.30,3.484,3.587,2.022,1.384,1,.861),
        (700,72,1800,109,3000,130,4220,139,5800,146,7150,120,7600,101,8100,68),
        18600,0xf4f1e8,'Toyota 75 years','https://www.toyota.co.jp/jpn/company/history/75years/vehicle_lineage/car/id60009032/'),
    'Roadster':RoadSpec(('EUNOS','Roadster','NA6CE',1989,'B6-ZE   1.6 L   I4  NA','FR',4),
        (3970,1675,1235,2265,1405,1420,289,289,185,185),
        (940,120,137.3,5500,6500,7200),(.462,.513,.682,.005,1.49,0,.236),
        (4.3,3.758,3.136,1.888,1.330,1,.814),
        (700,74,1700,106,2400,121,3500,129,4620,132,6000,136,7000,113,7700,74),
        17200,0xcd201a,'Eunos Roadster · 1989','https://gazoo.com/catalog/maker/EUNOS/EUNOS_ROADSTER/198909/3000128/'),
    'NSX':RoadSpec(('HONDA','NSX','NA1',1990,'C30A   3.0 L   V6  NA','MR',6),
        (4430,1810,1170,2530,1510,1530,293,316,205,225),
        (1350,280,294.2,5400,7300,8000),(.431,.42,.553,.107,1.78,0,.23),
        (4.062,3.186,3.071,1.952,1.400,1.033,.771),
        (700,115,1600,196,2600,238,3900,269,4900,278,6000,289,6700,286,7650,248,8000,225,8500,162),
        87300,0xc7231c,'Honda · 1990','https://global.honda/jp/news/1990/4900913.html'),
    'E36':RoadSpec(('BMW','M3 Coupé','E36',1994,'S50B30   3.0 L   I6  NA','FR',6),
        (4435,1710,1335,2710,1420,1445,310,310,235,235),
        (1460,286,320.7,3600,7000,7400),(.501,.509,.623,.077,1.67,0,.245),
        (3.15,3.89,4.20,2.49,1.66,1.24,1.0),
        (700,116,1600,216,2700,291,4600,317,5750,312,6350,305,7400,251,7900,164),
        41600,0xfecc21,'BMW M3 Coupé · 1994','https://gazoo.com/catalog/maker/BMW/M3/199402/9001142/'),
    'Kenmeri':RoadSpec(('NISSAN','Skyline 2000GT-R','KPGC110',1973,'S20   2.0 L   I6  NA','FR',6),
        (4460,1695,1380,2610,1395,1375,318,318,175,175),
        (1145,160,177,5600,7000,7600),(.509,.554,.797,-.017,1.41,0,.292),
        (4.444,3.382,2.957,1.858,1.311,1,.852),
        (700,74,1700,108,2800,135,3800,154,4850,170,6200,175,7500,142,8100,96),
        62500,0xc5c7c6,'Nissan Heritage · 1973','https://www.nissan-global.com/EN/HERITAGE_COLLECTION/068_skyline_2000gtr.html'),
    'Stingray':RoadSpec(('CHEVROLET','Corvette Stingray','C7',2015,'LT1   6.2 L   V8  NA','FR',8),
        (4492,1872,1239,2710,1600,1564,327,340,245,285),
        (1539,466,630,4600,6000,6600),(.456,.50,.646,.241,1.87,0,.191),
        (3.42,2.90,2.966,2.066,1.426,1,.709,.567,.478),
        (600,295,1200,426,2000,516,3100,568,4010,612,5100,614,5570,588,6400,477,6900,366,7100,320),
        72400,0x1b75be,'GM · Stingray technical data','https://media.gm.com/content/dam/Media/documents/INTL/chevrolet/tech-data/corvette-stingray/Chevrolet-Corvette-Stingray-Technical-Data_en.pdf'),
}
# Preserve delivery numbers by appending to this dictionary.
cars.update({
    'Cooper':RoadSpec(('AUSTIN','Mini Cooper S','Mk II',1968,'A-SERIES   1.3 L   I4  NA','FF',4),
        (3054,1410,1346,2036,1206,1166,246,246,145,145),
        (686,77,107,3000,5800,6500),(.466,.624,.709,0,1.39,0,.334),
        (3.44,3.284,3.32,2.088,1.353,1),
        (650,55,1400,88,2300,103,3900,105,4700,103,5280,98,6200,82,6800,61),
        14100,0x145c48,'Mini Cooper S 1275 · FIA 5028','https://historicdb.fia.com/node/66322'),
    'Corolla':RoadSpec(('TOYOTA','Corolla 1.3 DX','KE70',1980,'4K-U   1.3 L   I4  NA','FR',4),
        (4050,1610,1385,2400,1320,1335,281,281,155,155),
        (790,72,103,3600,5600,6200),(.50,.53,.767,-.019,1.31,0,.324),
        (4.1,4.316,3.789,2.22,1.435,1),
        (650,56,1650,85,2400,96,3100,101,4200,101,4860,97,5900,78,6500,59),
        8950,0xaf5537,'Toyota Corolla · 1979','https://www.toyota.co.jp/jpn/company/history/75years/vehicle_lineage/car/id60003543/index.html'),
    'Quattro':RoadSpec(('AUDI','quattro','B2',1980,'WR   2.1 L   I5  TURBO','AWD',5),
        (4404,1723,1344,2524,1421,1458,303,303,205,205),
        (1290,200,285,3500,5500,6500),(.501,.601,.736,.058,1.56,.343,.297),
        (3.889,3.5,3.6,2.125,1.458,1.071,.778),
        (700,94,1850,156,2400,193,3000,241,4000,283,4680,278,5100,269,6150,213,6800,149),
        42800,0xe7e7e4,'Audi · 40 years of five-cylinder engines','https://www.audi-mediacenter.com/en/press-releases/40-years-of-audi-five-cylinder-engines-6616'),
    'Elise':RoadSpec(('LOTUS','Elise 111R','S2',2004,'2ZZ-GE   1.8 L   I4  NA','MR',4),
        (3800,1720,1130,2300,1455,1505,299,317,175,225),
        (880,192,181,6800,7800,8500),(.401,.393,.546,.084,1.85,0,.218),
        (4.529,3.25,3.166,2.05,1.481,1.166,.916,.815),
        (700,74,1700,120,3000,144,4500,159,5800,152,6200,169,7190,180,8280,149,8950,98),
        46500,0xf4cb13,'Elise 111R · 2004','https://gazoo.com/catalog/maker/LOTUS/ELISE/199909/10020365/'),
    'FordGT':RoadSpec(('FORD','GT40 Mk I','GT40',1966,'289   4.7 L   V8  NA','MR',8),
        (4064,1778,1016,2413,1372,1372,313,340,218,267),
        (935,385,455,4900,6500,7100),(.377,.406,.602,.178,2.16,0,.265),
        (3.31,2.86,2.23,1.47,1.04,.846,.705),
        (700,168,1800,287,2780,351,3600,408,4300,443,5450,452,6040,439,6800,381,7450,293),
        416000,0x91cbd7,'Ford GT40 · FIA 224','https://historicdb.fia.com/node/99636'),
    'LeMans':RoadSpec(('AUDI','R18 e-tron quattro','R18',2013,'TDI   3.7 L   V6  HYBRID','AWD',6),
        (4650,2000,1030,2910,1655,1647,355,355,340,340),
        (915,490,850,2800,4400,5030),(.324,.461,.851,2.762,3.15,.137,.067),
        (2.91,2.612,2.452,1.782,1.334,1.075,.877,.713),
        (650,257,1250,491,1700,655,2200,812,3210,845,3680,825,4010,809,4750,682,5240,426),
        620000,0xf2f2ee,'Audi WEC · 2013, p. 21','https://www.mfspeed.ch/libraries.files/Audi_Booklet_WEC_2013.pdf#page=21')
})
# Light road cars and single-ratio rear electric.
cars.update({
    'Fit':RoadSpec(('HONDA','Fit 1.5S','GD3',2005,'L15A   1.5 L   I4  NA','FF',4),
        (3850,1675,1525,2450,1440,1430,292,292,185,185),
        (1010,110,143,4800,5800,6600),(.534,.612,.681,.004,1.48,0,.254),
        (4.111,3.23,3.461,1.869,1.235,.948,.809),
        (750,52,1450,91,2430,124,3650,133,4310,139,5310,141,6250,119,6980,78),
        12100,0x154db6,'Honda Fit 1.5S 5MT · 2005','https://gazoo.com/catalog/maker/HONDA/FIT/200106/10031088/'),
    'Golf':RoadSpec(('VOLKSWAGEN','Golf II GTI','Mk 2',1984,'EV   1.8 L   I4  NA','FF',4),
        (3985,1665,1395,2475,1429,1422,288,288,185,185),
        (920,112,150,3500,5500,6400),(.489,.607,.666,.013,1.56,0,.237),
        (3.667,3.167,3.455,2.118,1.444,1.129,.912),
        (650,58,1350,108,2100,129,2900,147,4450,149,5080,148,5850,133,6730,95),
        13650,0xcf1919,'Volkswagen Golf II GTI 1.8 · 1984','https://www.volkswagen-newsroom.com/en/vehicle-data-golf-2-gti-profile-19503'),
    'Uno':RoadSpec(('FIAT','Uno Mille Fire','Mille',2001,'FIRE   1.0 L   I4  NA','FF',4),
        (3693,1548,1445,2361,1337,1357,282,282,145,145),
        (825,55,83.4,3250,5500,6200),(.529,.605,.689,.006,1.31,0,.311),
        (4.067,3.909,4.273,2.316,1.52,1.156,.919),
        (710,33,1400,54,2210,75,2780,81,4300,79,5050,75,5760,64,6500,43),
        5400,0xf1f2e9,'Fiat Uno Mille Fire · 2001','https://carzin.com.br/fiat/carros/uno-mille/2001/ficha-tecnica/uno-mille-fire-10/'),
    'Swift':RoadSpec(('SUZUKI','Swift XG','ZC83S',2020,'K12C   1.2 L   I4  NA','FF',4),
        (3845,1695,1500,2450,1490,1495,304,304,175,175),
        (860,91,118,4400,6000,6550),(.527,.611,.669,.005,1.45,0,.237),
        (4.294,3.272,3.545,1.904,1.24,.914,.757),
        (740,49,1500,76,2440,97,3300,110,3900,116,5100,116,5670,111,6350,95,6800,66),
        14450,0xcc2524,'Suzuki Swift XG 5MT · 2020','https://gazoo.com/catalog/maker/SUZUKI/SWIFT/201701/10129650/'),
    'Abarth':RoadSpec(('ABARTH','500','312',2009,'T-JET   1.4 L   I4  TURBO','FF',4),
        (3655,1625,1515,2300,1415,1410,291,291,195,195),
        (1110,135,180,4500,5500,6480),(.51,.626,.687,.029,1.715,.186,.235),
        (3.353,3.909,3.909,2.238,1.52,1.156,.872),
        (690,54,1450,105,2230,148,3080,167,3890,177,4970,178,5840,159,6350,137,6900,80),
        20300,0xf6f5f3,'Abarth 500 5MT · 2009','https://gazoo.com/catalog/maker/ABARTH/ABARTH_500/200904/10054520/'),
    'City':RoadSpec(('HONDA','Honda e Advance','ZC7',2020,'MCF5   35.5 kWh   PMSM','RR',0),
        (3895,1750,1510,2530,1510,1505,308,317,205,225),
        (1540,154,315,2000,3497,13200),(.437,.496,.701,.008,1.59,0,.069),
        (9.545,1,1),
        (0,315,750,315,2690,314,3260,313,4800,225,6200,174,8300,130,10000,108,11500,66,12400,22,13200,0),
        35800,0xf0f1ea,'Honda e Advance · 2020','https://www.honda.co.jp/honda-e/common/pdf/honda-e_spec_list.pdf')
})

# Fast road and homologation models. Numeric wheel envelopes are targets.
cars.update({
    'Hako':RoadSpec(('NISSAN','Skyline 2000 GT-R','KPGC10',1972,'S20   2.0 L   I6  NA','FR',6),
        (4330,1665,1370,2570,1370,1365,311,311,165,165),
        (1100,160,176,5600,7000,7650),(.503,.547,.779,.015,1.48,0,.277),
        (4.444,2.922,2.957,1.858,1.311,1,.852),
        (680,76,1580,126,2800,144,3930,151,4750,161,6000,174,6600,169,7370,143,7800,118,8250,70),
        73000,0xbebec1,'Skyline hardtop 2000GT-R · 1972','https://www.nissan-global.com/EN/HERITAGE_COLLECTION/skyline_hardtop_2000gt-r.html'),
    'MR2':RoadSpec(('TOYOTA','MR2 GT-S','SW20',1996,'3S-GTE   2.0 L   I4  TURBO','MR',4),
        (4170,1695,1235,2400,1470,1450,298,303,195,225),
        (1300,245,304,4000,6000,7200),(.442,.431,.572,.09,1.805,.222,.231),
        (4.285,3.545,3.23,1.913,1.258,.918,.731),
        (680,104,1670,159,2520,206,3290,267,3800,296,4500,301,5300,296,6450,250,7180,204,7660,115),
        29300,0x316490,'Toyota MR2 GT-S 5MT · 1996','https://toyota.jp/ucar/catalog/brand-TOYOTA/car-MR2/199606/1007019/'),
    'E30':RoadSpec(('BMW','M3 Sport Evolution','E30',1990,'S14B25   2.5 L   I4  NA','FR',4),
        (4345,1680,1370,2565,1416,1430,304,304,225,225),
        (1200,238,240,4750,7000,7610),(.484,.529,.652,.117,1.788,0,.232),
        (3.15,4.23,3.72,2.40,1.77,1.26,1),
        (675,89,1660,159,2450,184,3100,192,4300,226,5260,235,6030,237,6550,239,7420,204,7830,160,8160,102),
        56000,0xdd2923,'BMW M3 Sport Evolution · 1990','https://www.bimmerfile.com/wp-content/uploads/2010/09/25yM3TecSpe_eng.pdf#page=5'),
    'Mustang':RoadSpec(('FORD','Mustang GT Fastback','390',1967,'FE   6.4 L   V8  NA','FR',8),
        (4663,1801,1311,2743,1473,1473,329,329,205,205),
        (1530,324,579,3200,4800,5630),(.537,.591,.943,0,1.376,0,.312),
        (3.25,2.32,2.32,1.69,1.29,1),
        (580,264,1200,434,2110,511,2750,558,3520,574,4220,524,5040,430,5410,379,5670,321,6000,188),
        48800,0x345275,'Ford Mustang dimensions · 1967','https://www.1967shelbyresearch.com/library/docs/files/1966-09-16%20Ford%20Press%20Release%20-%201967%20Mustang.pdf#page=10'),
    'R8':RoadSpec(('AUDI','R8 4.2 FSI quattro','42',2007,'BYH   4.2 L   V8  NA','AWD',8),
        (4435,1905,1250,2650,1635,1595,324,330,235,295),
        (1630,420,430,4500,7800,8250),(.437,.441,.676,.269,1.925,0,.126),
        (3.462,3.713,4.373,2.709,1.882,1.411,1.126,.928),
        (750,158,1650,316,2400,363,3350,399,3900,421,6000,430,6860,413,7300,397,8050,349,8470,289,8890,213),
        136500,0xecebe8,'Audi R8 4.2 FSI · 2007','https://gazoo.com/catalog/maker/AUDI/R8/200707/10049460/'),
    'SVJ':RoadSpec(('LAMBORGHINI','Aventador SVJ','LP770-4',2018,'L539   6.5 L   V12  NA','AWD',12),
        (4943,2098,1136,2700,1720,1701,343,378,255,355),
        (1525,770,720,6750,8500,8750),(.401,.434,.762,.975,2.28,0,.066),
        (4.10,2.93,3.909,2.438,1.81,1.458,1.185,.967,.844),
        (700,238,1400,413,2400,519,3650,595,4300,636,5320,667,5960,693,7380,709,8030,666,8690,597,9000,452,9310,279),
        454000,0xf48426,'Lamborghini Aventador SVJ · 2018','https://gazoo.com/catalog/maker/LAMBORGHINI/AVENTADOR/201103/10136188/')
})

# Endurance machinery. Homologation and period figures vary by restrictor,
# year and event. These are chosen configurations. Track widths, missing
# geometry, torque curves, gearsets and aero are engineering estimates.
cars.update({
    'LMP':RoadSpec(('AUDI','R8 LMP','R8 LMP',2001,'FSI   3.6 L   V8  TT','MR',8),
        (4650,2000,1080,2650,1650,1630,328,355,302,348),
        (900,618,700,5000,7000,7850),(.331,.445,.912,2.492,3.04,.155,.089),
        (3.23,2.875,2.936,2.083,1.562,1.274,1.08,.926),
        (790,201,1880,330,2680,461,3340,547,4320,671,5800,691,6500,649,7460,551,7820,477,8380,362),
        702000,0xc2c3c4,'Audi R8 LMP · 2001','https://rmsothebys.com/auctions/mo12/lots/r191-2001-audi-r8-lmp/'),
    'GT1':RoadSpec(('PORSCHE','911 GT1 ’98','GT1-98',1998,'M96   3.2 L   F6  TT','MR',6),
        (4925,2000,1140,2690,1660,1640,328,350,310,355),
        (970,550,630,5000,7200,7900),(.347,.433,.831,1.944,2.81,.203,.091),
        (3.44,2.885,2.756,1.962,1.546,1.267,1.069,.927),
        (790,213,1690,295,2640,351,3380,474,4310,593,5290,625,6230,578,6810,563,7630,472,8010,413,8500,287),
        795000,0xfcfbfb,'FIA GT 009 · official GT1 ’98 homologation','https://historicdb.fia.com/sites/default/files/car_attachment/1601035201/homologation_form_number_9_group_g.pdf#page=2'),
    'LMS':RoadSpec(('AUDI','R8 LMS GT3','LMS',2016,'FSI   5.2 L   V10  NA','MR',10),
        (4583,1997,1171,2650,1671,1667,340,355,300,310),
        (1225,585,560,6400,8250,8850),(.399,.431,.991,1.612,2.622,0,.072),
        (3.88,3.18,2.805,2.052,1.632,1.386,1.184,1.024),
        (820,203,1730,323,2800,408,3900,463,5100,506,5930,539,7000,553,7700,532,8440,479,8810,428,9200,357),
        386000,0xf3f0ee,'Audi R8 LMS · 2016','https://uploads.audi-mediacenter.com/system/production/uploaded_files/434/file/732a808eb6bebec6871825b4bf433e2eb49398bd/150115_Pressemappe_Audi_GT_Sport_2016_Technische_Daten_GB.pdf#page=1'),
    'Hybrid':RoadSpec(('PORSCHE','919 Hybrid','919',2017,'V4   2.0 L   TURBO  HYBRID','AWD',4),
        (4650,1900,1050,2950,1580,1570,355,355,310,310),
        (875,500,490,6750,8700,9250),(.32,.451,.739,2.975,3.23,.126,.061),
        (3.356,2.55,2.929,2.157,1.708,1.438,1.227,1.094,.971),
        (950,116,1800,165,2730,209,3760,254,4810,356,5530,421,6160,470,7210,479,7900,432,8410,416,9100,366,9660,242),
        1130000,0xf2f2f2,'Porsche 919 Hybrid · 2017','https://newsroom.porsche.com/dam/jcr%3A7c981d12-d361-4158-8c0b-4ba930696f40/Press-kit_LMP1_2017_English_Web.pdf#page=15')
})

cars['EcoGT']=RoadSpec(('FORD','GT LM GTE','GT-LM',2016,'EcoBoost   3.5 L   V6  TT','MR',6),
    (4763,2007,1105,2705,1670,1640,340,355,300,310),
    (1200,507,590,5000,6800,7360),(.369,.439,.816,1.852,2.817,.157,.084),
    (3.33,3.023,2.778,2.017,1.523,1.283,1.119,.965),
    (830,183,1490,262,2420,351,3470,446,4010,533,4700,589,5760,580,6280,545,7170,475,7450,412,7840,285),
    543000,0x28518a,'Ford GT · Le Mans 2016','https://www.thehenryford.org/collections/explore/artifact/442773?AssetId=THF176679')

# Append only. The ratios of the 992 use one combined transaxle reduction.
cars.update({
    'Carrera':RoadSpec(('PORSCHE','911 Carrera 4S','992',2020,'9A2   3.0 L   F6  TT','AWD',6),
        (4519,1852,1300,2450,1589,1557,340,358,245,305),
        (1582,450,530,2300,6500,7500),(.459,.389,.632,.125,1.92,.154,.086),
        (3.39*.92,3.99,4.89,3.17,2.15,1.56,1.18,.94,.76,.61),
        (790,164,1170,299,1560,431,1960,507,3100,530,4200,530,5000,530,5640,513,6120,498,6990,444,7500,385,8030,277),
        148500,0xa7acb6,'911 Carrera 4S PDK · 2020, US technical specifications','https://newsroom.porsche.com/dam/jcr%3Ad5712d5c-b376-41d9-8201-09731162e143/2020_911_Carrera_S_and_911_Carrera_4S_US_specifications.pdf.PDF'),
    'Savanna':RoadSpec(('MAZDA','Savanna RX-7 GT-X','FC3S',1989,'13B-T   1.3 L   2R  TURBO','FR',2),
        (4335,1690,1270,2430,1450,1440,314,314,205,205),
        (1250,205,269.7,3500,6500,7500),(.447,.506,.629,.021,1.62,.359,.246),
        (4.10,3.288,3.483,2.015,1.391,1.,.719),
        (770,79,1490,138,2060,166,2750,218,3200,258,4240,260,5120,250,5710,240,6220,229,6910,201,7450,166,7980,101),
        23100,0xe5e5e2,'Savanna RX-7 GT-X · 1989','https://toyota.jp/ucar/catalog/brand-MAZDA/car-SAVANNA_RX7/198904/2501608/'),
    'Bug':RoadSpec(('VOLKSWAGEN','Beetle 1200','Typ 1',1964,'Typ 1   1.2 L   F4  NA','RR',4),
        (4070,1540,1500,2400,1305,1288,321,321,155,155),
        (760,34,82,2000,3600,4370),(.556,.402,.902,0,1.252,0,.389),
        (4.375,3.88,3.80,2.06,1.32,.89),
        (650,36,960,57,1440,72,1660,78,2440,79.5,2810,77,3190,72,3790,61,4090,51,4410,40,4920,28),
        10700,0x557d73,'Volkswagen 1200 · 34 PS engine','https://www.volkswagen-newsroom.com/en/engine-versions-beetle-kaefer-12001200l-profile-19586'),
})
