# 赛道草地、明暗与天气参照

2026-12-29 在浏览器内观察 GT7 官方画面。下表取相邻纯色小区的平均 8 位 RGB，算 HSV 色相、饱和度与亮度指标 Y′ = 0.2126R + 0.7152G + 0.0722B。截图经过游戏曝光、色调映射、缩放和压缩，适合比较同帧反差，不能直接当作材质反照率、HDR 峰值或能见距离。仅记录链接与读数，未收录图片。

## 赛道取样

| 赛道与实看镜头 | 草地 RGB | H / S | 草地与沥青 Y′ | 观察 |
|---|---|---|---|---|
| 纽北 [红色保时捷过弯](https://www.gran-turismo.com/images/c/i1eRapbFk4pkpG.jpg) | 124/112/74 | 46° / 40% | 112 与 104 | 路旁混枯草和土色，树影中草降至 44，路面降至 55。白边局部反光很强。 |
| 铃鹿 [直道发车编队](https://www.gran-turismo.com/images/c/i12FNeNdDf9W2b.jpg) | 87/93/56 | 69° / 40% | 89 与 86 | 草地和路面靠色相区分。车影约 50，进气口仍低至 15。 |
| 斯帕 [林间远景](https://www.gran-turismo.com/images/c/i1cLyZUlKr1GpG.jpg) | 91/93/70 | 64° / 25% | 91 与 103 | 针叶林从近到远约 2、40、66、95，远层偏灰，梢尖清楚。 |
| 斯帕 [房前弯角](https://www.gran-turismo.com/images/c/i1VqQf8rN1uLG7E.jpg) | 60/63/39 | 67° / 39% | 61 与 68 | 红黄路肩外深绿铺装 H101°。白房朝阳、背阴两面分别约 199、111。 |
| 富士 [原型赛车直道](https://www.gran-turismo.com/images/c/i1BS8HR1SvdvMb.jpg) | 85/92/57 | 71° / 38% | 88 与 75–78 | 草穗有零星反光，近草 71，护栏投影 40，远坡林带 128，天空 194。 |
| 红牛环 [湿地逆光](https://www.gran-turismo.com/images/c/i1RKsk93v3gy97E.jpg) | 58/62/34 | 69° / 45% | 59 与 74–164 | 黄绿草坡深浅交错，路面高亮主要集中在天空反射方向。 |
| 红牛环 [主直道雨战](https://www.gran-turismo.com/images/c/i1aw14KzFZaMESB.jpg) | 45/50/31 | 74° / 37% | 47 与 83–119 | 右侧草带沉暗，积水与车群尾流分开，水雾约 131。 |
| 戴通纳 [公路赛共用椭圆弯](https://www.gran-turismo.com/images/c/i1I6FcgUBx08lEc.jpg) | 46/53/22 | 73° / 58% | 49 与 85–94 | 内场深草、灰色缓冲区和双黄线分层明显。 |

除纽北外，上表为官方赛事外部机位。场次见[铃鹿和斯帕](https://www.gran-turismo.com/gb/gt7/news/00_1843846.html)、[富士](https://www.gran-turismo.com/gb/gt7/news/00_1668358.html)、[红牛环](https://www.gran-turismo.com/nz/gt7/news/00_4679918.html)及[戴通纳](https://www.gran-turismo.com/au/gt7/news/00_5660874.html)。复测时先匹配太阳角、湿度和镜头，再看草地与路面的相对明暗。统一提亮草地会丢掉树影和湿地反光的差异。

## 驾驶标记

[官方教程驾驶视图](https://www.gran-turismo.com/images/c/i1v09CqgRaP3i.jpg)在 1383×778 的画面内可见两枚黄色镂空水滴，尖端指向路面。入弯点约 21×32 像素，孔径约 10 像素，远处侧视标记约 6×18 像素。近标记上缘 RGB 约 223/234/95。右侧天然草、绿色铺装、普通柏油的 Y′ 分别为 91、94、92，左侧路面局部反光达 200。

## 天气与能见度

[铃鹿 35 圈同场战报](https://www.gran-turismo.com/gb/gt7/news/00_8814433)记录第 11 圈前后降雨、约第 19 圈雨势转小，第 23–24 圈已有车队换回干胎。以下三张图机位和曝光各异，适合观察过程，不能作同机位差值测试。

| 状态与镜头 | 观察和可复核的读数 |
|---|---|
| 铃鹿 [晴天起步](https://www.gran-turismo.com/images/c/i10Y0wNq8lPmi.jpg) | 蓝天约 95，白云 135，干路 47，车身投影 13，路肩和硬影边分明。 |
| 铃鹿 [强降雨车阵](https://www.gran-turismo.com/images/c/i1o9rg9HvAefe8c.jpg) | 前车清楚，轮后水幕遮住中排车漆，远排仅余灯点。湿路 74，近车下 12，尾流 124，灯下两片短反光 119–147。 |
| 铃鹿 [后段并排争位](https://www.gran-turismo.com/images/c/i1pH9Er9s4DH87E.jpg) | 路面近处 54、远处 74。胎迹再度清晰，云下漫射光柔和，轮底仍深。 |
| [雨中驾驶席](https://www.gran-turismo.com/images/c/i1ktQWwZwIUtxO.jpg) | 云底 171，低处透光带 215，近林 40，远林 84，路面 65。前方水雾集中在车列高度，护栏近端清楚。 |
| [阴天湿地发夹弯](https://www.gran-turismo.com/images/c/i1n4shJqB1yFcb.jpg) | 淡蓝灰云层 201，远山 148，中林 82，近树 46。深色车辙 47，两边 64–75，局部水花 80。 |
| [晴空湿路跟车](https://www.gran-turismo.com/images/c/i1UxgAdJaDrNmTB.jpg) | 蓝天仍有水花。路面暗区 51、亮带 89，尾流约 143。雨停后保留残水，并让行车线优先变干。 |
| [晴朗逆光](https://www.gran-turismo.com/images/c/i1x3VZnN7fMmEC.jpg)与[薄云逆光](https://www.gran-turismo.com/images/c/i1Qth0RYFgA9tSH.jpg) | 前者蓝天 131、云块 239、山阴 54，路面由 80 升到高光 241。后者光源更宽，山体被暖色散射抬至 222，近草仍只有 51。 |

末四行来自[官网时间和天气展示](https://www.gran-turismo.com/us/products/gt7/)，页面未给出精确机位与气象参数。建议把云层遮光、远景散射、近车尾流和地面蓄水分别检验。同样是雨天，红牛环暖逆光和铃鹿低能见度车阵就有截然不同的路面反差。
