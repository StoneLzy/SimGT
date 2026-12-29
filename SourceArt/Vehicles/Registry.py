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

# Preserve the existing save IDs. Gearsets are in the driven-axle domain,
# including seven selectable virtual steps for the Indian-market Yaris CVT.
cars.update({
    'Yaris':RoadSpec(('TOYOTA','Yaris 1.5 VX','XP150',2018,'2NR-FE   1.5 L   I4  NA','FF',4),
        (4425,1730,1455,2550,1475,1460,302,302,185,185),
        (1130,107,140,4200,6000,6550),(.531,.607,.619,.007,1.276,0,.129),
        (5.356,1.913,2.48,1.68,1.215,.908,.688,.516,.396),
        (640,61,1050,88,1660,109,2530,125,3400,136,4990,137.5,5580,132,6320,117,6550,105,7070,67),
        17800,0xaa0e1c,'Yaris 1.5 VX CVT · Toyota Kirloskar Motor, 2018',
        'https://www.team-bhp.com/forum/attachments/official-new-car-reviews/1815852d1541525583-toyota-yaris-official-review-2018-07-20-yaris.pdf#page=22'),
    'Supra':RoadSpec(('TOYOTA','Supra RZ','JZA80',1993,'2JZ-GTE   3.0 L   I6  TT','FR',6),
        (4520,1810,1275,2550,1520,1525,316,326,225,245),
        (1490,280,431.5,3600,5600,6900),(.468,.527,.638,.049,1.664,.263,.228),
        (3.266,3.280,3.827,2.360,1.685,1.312,1,.793),
        (670,117,1270,201,1980,308,2540,375,3110,423,3980,410,4450,424,4980,393,6100,314,6520,274,6900,220,7330,154),
        49800,0xe5e4df,'Supra RZ · 6MT, 1993',
        'https://toyota.jp/ucar/catalog/brand-TOYOTA/car-SUPRA/199305/1000910/'),
    'Altezza':RoadSpec(('TOYOTA','Altezza RS200 Z Edition','SXE10',2001,'3S-GE   2.0 L   I4  NA','FR',4),
        (4400,1725,1410,2670,1495,1485,313,313,215,215),
        (1360,210,216,6400,7600,7900),(.493,.524,.654,.009,1.548,0,.249),
        (4.300,3.672,3.874,2.175,1.484,1.223,1,.869),
        (800,76,1600,123,2500,155,3500,174,4310,183,5210,201,6040,212,7100,208,7900,165,8550,100),
        26400,0xb1b5bb,'Altezza RS200 Z Edition · May 2001, six-speed manual',
        'https://toyota.jp/ucar/catalog/brand-TOYOTA/car-ALTEZZA/200105/1009947/'),
    'AMGGT':RoadSpec(('MERCEDES-AMG','GT R','C190',2017,'M178   4.0 L   V8  TT','FR',8),
        (4551,2007,1284,2630,1693,1681,338,352,275,325),
        (1555,585,700,1900,6250,7000),(.449,.473,.745,.219,2.037,.131,.088),
        (3.875,2.791,3.077,2.186,1.626,1.286,1.029,.839,.693),
        (711,182,1090,308,1510,533,1820,663,2500,700,3400,700,4750,700,5500,700,5910,688,6520,620,6850,562,7000,522,7580,332),
        173000,0x558e41,'Mercedes-AMG GT R · 2017, DIN mass',
        'https://media.mercedes-benz.com/en/article/eb8672e7-c690-4615-84fc-37b82474fb32'),
    'LC500':RoadSpec(('LEXUS','LC 500 S Package','URZ100',2017,'2UR-GSE   5.0 L   V8  NA','FR',8),
        (4770,1920,1345,2870,1630,1635,365,363,245,275),
        (1960,477,540,4800,7100,7300),(.484,.522,.735,.078,1.563,0,.123),
        (2.937,5.169,4.923,3.153,2.349,1.879,1.462,1.193,1,.792,.640,.598),
        (712,218,1150,313,1720,389,2380,438,3330,473,4110,515,5300,532,6020,521,6600,501,7300,432,7820,292),
        128000,0x9e0f23,'LC 500 S Package · Direct Shift 10AT, 2017',
        'https://toyota.jp/ucar/catalog/brand-LEXUS/car-LC/201704/10109790/'),
    # GXPA16 iMT uses a second final drive for gears 5, 6 and R. The
    # simulator takes one final drive, so fold that ratio into those gears.
    'GRYaris':RoadSpec(('TOYOTA','GR Yaris RZ High Performance','GXPA16',2024,'G16E-GTS   1.6 L   I3  T','AWD',3),
        (3995,1805,1455,2560,1535,1565,319,319,225,225),
        (1280,304,400,3250,6500,7200),(.487,.588,.711,.036,1.811,.149,.205),
        (3.941,3.831*3.350/3.941,3.538,2.238,1.535,1.162,1.081*3.350/3.941,.902*3.350/3.941),
        (720,81,1310,132,1910,217,2460,325,3000,392,3520,400,4600,400,5120,387,5810,360,6820,302,7200,269,7650,187),
        39100,0xf1efec,'GR Yaris RZ High Performance · 2024 Japanese 6iMT',
        'https://toyota.jp/pages/contents/gryaris/001_p_002/5.0/pdf/spec/gryaris_spec_202403.pdf#page=1'),
})

# Local-only, SHA-256 pinned sources. Display names follow physical geometry.
# Race outputs and masses are simulation balance presets. Geometry comes
# from the manufacturer sheet where given and the scaled source elsewhere.
# Public homologation data do not establish the torque curve or ratios.
cars.update({
    'MustangGT3':RoadSpec(('FORD','Mustang GT3','S650',2024,'COYOTE   5.4 L   V8  NA','FR',8),
        (4993,2015,1300,2719,1660,1646,332,345,310,325),
        (1288,553,594,5400,7350,8050),(.404,.514,.869,1.705,2.712,0,.073),
        (3.624,2.841,2.794,2.037,1.593,1.307,1.118,.969),
        (860,171,1690,298,2500,391,3350,461,4270,544,5100,579,6120,576,6750,555,7700,497,8100,448,8580,369),
        529000,0x152c61,'Mustang GT3 · 2024 Multimatic',
        'https://www.multimaticmotorsports.com/wp-content/uploads/2024/07/2024_07_24_Mustang-GT3-Specification-Sheet.pdf#page=1'),
    'M4GT3':RoadSpec(('BMW','M4 GT3 EVO','G82',2025,'P58   3.0 L   I6  TT','FR',6),
        (5020,2040,1308,2917,1676,1680,345,350,325,325),
        (1288,590,660,4100,6750,7390),(.389,.505,.873,1.785,2.813,.146,.068),
        (3.48,2.834,2.689,1.961,1.561,1.274,1.08,.932),
        (903,148,1830,318,2530,435,3220,568,3860,651,4660,654,5410,642,6150,627,7010,587,7450,500,7820,373),
        567000,0x153c75,'M4 GT3 EVO · BMW M Motorsport',
        'https://www.bmw-m.com/en/fastlane/motorsport/race-cars/bmw-m4-gt3-evo.html'),
    'MaseratiGT3':RoadSpec(('MASERATI','GT2','MC20',2023,'NETTUNO   3.0 L   V6  TT','MR',6),
        (4838,2029,1250,2700,1676,1668,332,350,305,325),
        (1325,621,705,3550,7340,7990),(.392,.431,.802,1.309,2.565,.197,.082),
        (3.519,2.871,2.83,2.064,1.589,1.296,1.092,.935),
        (800,172,1420,247,2260,386,2870,540,3330,678,4570,698,5220,666,6170,637,6830,620,7660,564,8050,478,8470,357),
        478000,0x2354a0,'Maserati GT2 · MC20-based competition car',
        'https://www.maserati.com/global/en/corse/gt2/gt2-technical-specifications'),
})

# Local-only, SHA-256 pinned sources. Display names follow physical geometry.
# Race outputs and masses are simulation balance presets. Geometry comes
# from the manufacturer sheet where given and the scaled source elsewhere.
# Public homologation data do not establish the torque curve or ratios.
cars.update({
    'AMGGT3':RoadSpec(('MERCEDES-AMG','GT3 EVO','C190',2020,'M159   6.2 L   V8  NA','FR',8),
        (4746,2049,1238,2630,1660,1654,340,355,340,350),
        (1285,550,635,4750,6540,7540),(.398,.501,.845,1.741,2.732,0,.067),
        (3.69,2.813,2.659,1.932,1.474,1.227,1.012,.891),
        (793,184,1640,339,2110,396,3130,516,3750,582,4440,621,5150,624,5700,603,6180,595,6840,553,7520,435,7950,366),
        469000,0x084dc8,'Mercedes-AMG Customer Racing · GT3 2020',
        'https://customerracing.mercedes-amg.com/dam/acr/dokumente/2020/2020_GT3-GT4_Brochure.pdf/_jcr_content/renditions/original.1596443534004./2020_GT3-GT4_Brochure.pdf#page=11'),
    'SupraGT300':RoadSpec(('TOYOTA','GR Supra GT300','A90',2021,'2UR-G   5.4 L   V8  NA','FR',8),
        (4490,1940,1106,2590,1610,1604,326,321,307,318),
        (1250,520,580,4850,7010,7820),(.381,.484,.865,1.866,2.882,0,.075),
        (3.866,2.810,2.645,1.939,1.507,1.235,1.046,.874),
        (934,169,1760,269,2640,365,3330,470,3940,541,4340,569,5310,563,5940,547,6460,542,7210,498,7760,414,8170,335),
        456000,0xc92728,'SUPER GT · GR Supra GT300',
        'https://supergt.net/teams_and_drivers/old_team?team_id=4222'),
    'CorvetteGT3':RoadSpec(('CHEVROLET','Corvette C8.R','GTD PRO',2022,'LT6.R   5.5 L   V8  NA','MR',8),
        (4762,2050,1158,2709,1716,1702,340,351,317,333),
        (1315,532,562,5520,7620,8380),(.375,.438,.848,1.824,2.795,0,.069),
        (3.882,2.901,2.786,1.988,1.579,1.304,1.106,.955),
        (920,139,1670,245,2530,336,3480,428,4280,498,5040,544,5960,545,6660,513,7300,506,7800,463,8320,396,8820,298),
        527000,0xf2c513,'Corvette Racing · C8.R GTD PRO',
        'https://news.chevrolet.com/newsroom.detail.html/Pages/news/us/en/2021/nov/1111-racing.html'),
    'FerrariGT3':RoadSpec(('FERRARI','296 GT3','F171',2024,'F163   3.0 L   V6  TT','MR',6),
        (4619,2050,1191,2660,1726,1710,340,355,325,331),
        (1250,600,710,4750,7250,7940),(.384,.437,.858,1.846,2.825,.155,.069),
        (3.657,2.841,2.734,1.965,1.562,1.294,1.113,.941),
        (925,134,1540,243,2300,354,2910,480,3480,592,4270,692,5220,672,6020,631,6580,603,7000,589,7480,525,7910,447,8320,352),
        605000,0xb7b7b4,'ADAC GT Masters · Ferrari 296 GT3',
        'https://www.adac-motorsport.de/adac-gt-masters/news/2022/ferrari-zeigt-den-neuen-296-gt3/'),
})

# Local-only, SHA-256 pinned sources. Display names follow physical geometry.
# Race outputs and masses are simulation balance presets. Geometry comes
# from the manufacturer sheet where given and the scaled source elsewhere.
# Public homologation data do not establish the torque curve or ratios.
cars.update({
    'GT3RS':RoadSpec(('PORSCHE','911 GT3 RS','992',2023,'MA2.75   4.0 L   F6  NA','RR',6),
        (4572,1900,1322,2457,1630,1582,350,367,275,335),
        (1450,525,465,6300,8500,9000),(.417,.391,.784,1.674,2.354,0,.064),
        (4.27,3.42,3.75,2.38,1.72,1.34,1.11,.96,.84),
        (925,153,1800,243,2900,347,3850,388,4860,423,5300,443,5860,454,6840,459,7290,451,7830,446,8260,439,8800,408,9010,390,9360,326),
        286000,0xa6a79c,'Porsche Newsroom · 911 GT3 RS technical data',
        'https://newsroom.porsche.com/dam/jcr%3A1d390f77-93c3-49c0-89c7-634f5f02b26a/S22_3515_en.pdf'),
    'M3Comp':RoadSpec(('BMW','M3 Competition','G80',2021,'S58   3.0 L   I6  TT','FR',6),
        (4794,1903,1433,2857,1617,1605,338,340,275,285),
        (1730,510,650,2750,6250,7200),(.489,.533,.758,.138,1.923,.159,.095),
        (3.154,3.478,5.,3.2,2.143,1.72,1.313,1.,.823,.64),
        (761,125,1350,262,1850,409,2300,569,2600,636,3490,650,4620,650,5500,650,5920,602,6600,529,7040,463,7210,417,7620,317),
        98500,0xb81722,'BMW Group · M3 Competition Sedan technical data',
        'https://www.press.bmwgroup.com/global/article/attachment/T0321405EN/466906'),
})

# Local originals. Keep GT R (41) and the competition variant (47) distinct.
cars.update({
    'SLS':RoadSpec(('MERCEDES-AMG','SLS AMG','C197',2010,'M159   6.2 L   V8  NA','FR',8),
        (4638,1939,1262,2680,1682,1653,334,343,265,295),
        (1620,571,650,4750,6800,7200),(.465,.470,.748,.098,1.851,0.,.117),
        (3.67,2.79,3.4,2.19,1.63,1.29,1.03,.84,.72),
        (720,170,1150,315,1600,431,2300,531,3000,590,3800,621,4220,638,5150,643,5800,631,6300,614,7030,559,7200,518,7620,368),
        192000,0xc4c6c8,'Mercedes-Benz · SLS AMG technical data, September 2009',
        'https://www.ausmotive.com/2009/09/10/mercedes-benz-sls-amg-photo-gallery.html'),
    'AMGGT16':RoadSpec(('MERCEDES-AMG','GT','C190',2016,'M178   4.0 L   V8  TT','FR',8),
        (4546,1939,1288,2630,1680,1651,331,344,255,295),
        (1540,462,600,1600,6000,7000),(.456,.470,.718,.107,1.883,.144,.099),
        (3.67,2.79,3.38,2.19,1.63,1.29,1.03,.84,.63),
        (700,151,1000,316,1300,483,1490,572,2100,600,3300,600,4400,600,5000,600,5530,572,5800,553,6300,503,6700,461,7000,418,7450,299),
        122000,0xfaad17,'Mercedes-Benz · AMG GT coupé, technical data (UK, 2015)',
        'https://xr793.com/wp-content/uploads/2022/12/2015-Mercedes-Benz-AMG-GT-V2-UK.pdf#page=40'),
})

# User-supplied road-going A90. Do not reuse the A80 or GT300 slot.
# May 2019 Japan RZ 8AT. Nominal tyre radii from 255/35 and 275/35 R19.
cars.update({
    'GRSupra':RoadSpec(('TOYOTA','GR Supra RZ','A90',2019,'B58   3.0 L   I6  T','FR',6),
        (4380,1865,1290,2470,1595,1590,331,338,255,275),
        (1520,340,500,1600,5000,7000),(.452,.501,.643,.093,1.862,.118,.094),
        (3.154,3.712,5.25,3.36,2.172,1.720,1.316,1.,.822,.640),
        (680,137,980,253,1280,389,1470,467,2120,500,3400,500,4500,500,4800,491,5300,450,5600,426,5900,404,6200,385,6500,367,6850,330,7000,298,7500,213),
        68900,0xc4171d,'Toyota · Supra RZ, Japan, May 2019',
        'https://toyota.jp/pages/contents/carlineup/archive/supra/2019-05/pdf/supra_main_s_201905.pdf'),
})

# Road versions are Japanese-market references. The IX wide-body is a separate
# workshop chassis. Its track, arches, body envelope and tyres follow the GLB.
cars.update({
    'Evo3':RoadSpec(('MITSUBISHI','Lancer Evolution III GSR','CE9A',1995,'4G63   2.0 L   I4  T','AWD',4),
        (4310,1695,1420,2510,1465,1470,313,313,205,205),
        (1260,270,308.9,3000,6250,7500),(.504,.591,.685,.039,1.79,.261,.228),
        (5.358,3.166,2.750,1.684,1.160,.862,.617),
        (720,97,1350,141,2050,194,2600,265,3700,308,4520,307,5350,305,5800,304,6710,270,7300,226,7600,201,8000,124),
        34900,0xf1eedf,'Lancer GSR Evolution III, February 1995',
        'https://gazoo.com/catalog/maker/MITSUBISHI/LANCER/199110/4005896/'),
    'Evo9':RoadSpec(('MITSUBISHI','Lancer Evolution IX MR','CT9A',2006,'4G63 MIVEC   2.0 L   I4  T','AWD',4),
        (4490,1770,1440,2625,1515,1515,322,322,235,235),
        (1420,280,400,3000,6500,7600),(.501,.589,.717,.088,1.91,.165,.193),
        (4.583,2.926,2.909,1.944,1.434,1.100,.868,.693),
        (730,102,1500,156,2100,255,2550,346,3400,395,4000,391,4600,374,5100,359,5650,341,6050,322,6850,279,7450,236,7650,204,8050,143),
        52500,0xfaad17,'Lancer GSR Evolution IX MR, August 2006',
        'https://gazoo.com/catalog/maker/MITSUBISHI/LANCER/200102/10035874/'),
    'EvoX':RoadSpec(('MITSUBISHI','Lancer Evolution Final Edition','CZ4A',2015,'4B11   2.0 L   I4  T','AWD',4),
        (4495,1810,1480,2650,1545,1545,327,327,245,245),
        (1530,313,429,3500,6500,7400),(.512,.579,.746,.078,1.84,.133,.187),
        (4.687,2.892,2.857,1.950,1.444,1.096,.761),
        (740,109,1480,178,2060,253,2630,370,3080,407,3900,423,4360,410,4900,395,5470,378,5880,363,6100,353,6850,303,7200,270,7550,211,7950,130),
        57900,0xcb1017,'Lancer Evolution Final Edition, August 2015',
        'https://www.goo-net.com/catalog/MITSUBISHI/LANCER/10096712/'),
})
ix=cars['Evo9']
cars['Evo9Wide']=ix._replace(identity=('MITSUBISHI','Lancer Evolution IX Widebody','CT9A W',2006,*ix.identity[4:]),
    size=(4640,2020,1375,2625,1570,1750,304,304,265,275),
    power=(1436,*ix.power[1:]),chassis=(.465,.579,.816,.317,2.16,.181,.173),
    price=64700,colour=0x134db6,ref='Evo IX, custom wide-body conversion. SimGT estimates.')

# Private workshop. Power for the newer prototypes and Prius is the combined
# system target. Do not add an uncapped electric bonus to the rated output.
# Race trim and final drives are simulation choices, not homologation data.
cars.update({
    'Mazda787B':RoadSpec(('MAZDA','787B','R26B',1991,'R26B   2.6 L   4 ROTOR  NA','MR',4),
        (4782,1994,1003,2662,1534,1504,320,355,300,355),
        (839,700,608,6500,9000,9600),(.326,.432,.836,2.064,3.12,0,.163),
        (3.758,2.788,2.69,1.873,1.418,1.131,.934),
        (840,177,1710,260,2700,328,3850,414,4810,525,5650,587,6100,601,6930,606,7750,589,8540,563,9400,492,9700,388,10300,235),
        1580000,0xff670d,'Mazda, Le Mans 1991 win, R26B','https://www.mazda.com/en/experience/mspr/motorsports/lemans/mazda787b/'),
    'Ferrari499P':RoadSpec(('FERRARI','499P','LMH',2024,'F163   3.0 L   V6  TT HYBRID','AWD',6),
        (5073,2000,1055,3148,1607,1621,355,355,310,340),
        (1030,680,760,4850,7400,8150),(.327,.460,.827,3.04,3.42,.105,.05),
        (3.7,2.872,2.805,2.145,1.688,1.344,1.112,.927,.788),
        (810,178,1720,254,2300,399,3050,552,3610,659,4070,722,5450,752,6000,738,6600,710,7100,672,7700,614,8150,542,8620,362),
        1770000,0xf00612,'FIA WEC, Ferrari Hypercar, simulated 500 kW envelope','https://www.fiawec.com/en/news/the-ferrari-499p/7470'),
    'Porsche963':RoadSpec(('PORSCHE','963','LMDh',2023,'9RD   4.6 L   V8  TT HYBRID','MR',8),
        (5100,2000,1060,3148,1634,1613,355,355,310,340),
        (1030,700,785,5200,7600,8150),(.320,.449,.837,2.965,3.4,.115,.049),
        (3.685,2.872,2.78,2.106,1.67,1.356,1.118,.926,.792),
        (720,212,1630,308,2200,448,2760,541,3610,663,4240,737,4780,775,5570,783,6120,759,6740,713,7190,678,7950,592,8300,516,8770,319),
        1600000,0xffffff,'Porsche Motorsport, 963 at Le Mans 2023','https://newsroom.porsche.com/en/press-kits/le-mans-2023/The-Porsche-963-banks-on-powerful-DNA-from-RS-Spyder-and-918-Spyder-.html'),
    'Z432':RoadSpec(('NISSAN','Fairlady Z 432','PS30',1969,'S20   2.0 L   I6  NA','FR',6),
        (4115,1630,1290,2305,1355,1345,314,314,175,175),
        (1040,160,177,5600,7000,8000),(.458,.529,.737,.002,1.50,0,.302),
        (4.444,3.382,2.957,1.858,1.311,1.,.852),
        (640,53,1100,82,2060,113,3020,133,4200,154,4850,168,5330,176,6160,175,6640,168,7380,147,7800,127,8140,103,8710,65),
        154000,0xec6925,'Nissan Heritage Collection, Fairlady Z 432','https://www.nissan-global.com/EN/HERITAGE_COLLECTION/fairlady_z_432.html'),
    'Z240':RoadSpec(('NISSAN','Fairlady 240Z Wide','S30',1971,'L24   2.4 L   I6  NA','FR',6),
        (4115,1735,1220,2305,1460,1460,300,300,225,225),
        (1065,150,206,4800,5600,6800),(.426,.523,.769,.087,1.864,0,.254),
        (3.90,3.382,3.321,2.077,1.308,1.,.864),
        (610,69,1380,108,2260,143,2770,162,3420,182,3810,193,4430,203,5050,202,5350,195,5880,177,6400,154,6830,115,7260,81),
        77600,0x204672,'Custom S30. L24 performance reference only. Short nose and widened body follow the local model.','https://www.nissan-global.com/EN/HERITAGE_COLLECTION/340_fairlady_240zg.html'),
    'AZ1':RoadSpec(('MAZDA','Autozam AZ-1','PG6SA',1992,'F6A   0.66 L   I3  T','MR',3),
        (3295,1395,1150,2235,1200,1195,266,266,155,155),
        (720,64,85.3,4000,6500,9000),(.394,.434,.523,.009,1.657,.245,.251),
        (4.705,3.583,3.818,2.277,1.521,1.03,.837),
        (750,28,1720,36,2240,48,2810,62,3470,80,4640,83,5350,80,6010,74,7080,61,7600,56,8150,48,8850,37,9230,29,9600,19),
        32500,0xdd2322,'Mazda Autozam AZ-1, October 1992','https://gazoo.com/catalog/maker/MAZDA/AUTOZAM_AZ1/199210/2501730/'),
    'Prius':RoadSpec(('TOYOTA','Prius','ZVW30',2012,'2ZR-FXE   1.8 L   I4  HYBRID','FF',4),
        (4480,1745,1490,2700,1525,1520,317,317,195,195),
        (1350,136,208,3620,5200,5540),(.534,.583,.559,.014,1.415,0,.077),
        # MG2 reduction in either direction. The engine has no stepped gears.
        (3.267,2.636,2.636),
        (640,147,1000,168,1670,187,2300,198,3070,205,4110,205,4640,197,4940,191,5470,169,5740,137,6010,89),
        23500,0x92a4a2,'Toyota USA, 2012 Prius, combined system power. Equivalent torque curve.','https://pressroom.toyota.com/2012-toyota-prius-hybrid-styling-advanced-infotainment-features/'),
})
