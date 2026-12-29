from pathlib import Path
import json,shutil,sys
sys.path.insert(0,str(Path(__file__).parent/'Vehicles'))
from Registry import cars
root=Path(__file__).resolve().parent.parent
src=root/'SourceArt'
out=root/'Assets/StreamingAssets/Notices'
out.mkdir(exist_ok=True,parents=True)
for path in (root/'Docs/Legal').glob('*.txt'):
    shutil.copyfile(path,out/path.name)
models=json.loads((src/'Vehicles/Credits.json').read_text())
credit=['# SimGT — Assets and references · 素材与实车资料','',
'SimGT is an independent project. Vehicle designs and marks belong to their respective owners. Neither manufacturers nor circuit operators endorse this work. The author licences below relate to the respective artwork. No game assets were taken from Gran Turismo.','',
'本项目以公开的实车尺寸、艺术家模型和赛道几何数据为基础独立制作。真实外观设计与商标归相应权利人所有。无厂商或赛道官方背书。','',
'## Vehicle artwork · 车辆模型','',
'The following publicly sourced models are adaptations of third-party artwork under [Creative Commons Attribution 4.0 International](https://creativecommons.org/licenses/by/4.0/). Attribution is retained below. Adaptations include scale correction, axle and wheel transforms, Blender reassembly, masks, lighting, occlusion, shaders, rigging, derived meshes for rendering, and custom equipment. The licence of the source artwork is unchanged.','']
changes={
'FD':'Replaced interior and dashboard. Retained the artist spoiler, wheels and original headlamp covers. Added retractable lamp housings, hinge motion, dual sealed beams and registration plates.',
'Civic':'Based on the credited artist’s rework of a widebody Civic by @Louweee___. Added gauges, split front and rear lens surfaces and rigged mirrors. EK9 dimensions are the engineering reference. The widebody kit and left-hand-drive cabin are an interpretation.',
'R34':'Artist model depicts a 2002 car. Reference data use the 2000 V·spec II. New six-spoke wheels, gauges, body-coloured bonnet, lights, trim, brake and plate details. Reworked the doors and centre display, rigged the steering column and wipers. The dual-filament lamp design uses the [Stanley two-door HID chart](https://www.stanley-electric.com/en/products/search-by-car/nissan/n0132.html) as a reference. Light output and bulb timing are visual approximations.',
'Ferrari':'The credited asset is titled Italia. Its open roof and engine cover are used here as a Spider interpretation. The [three.js example](https://github.com/mrdoob/three.js/blob/dev/examples/webgl_materials_car.html) supplies the converted mesh. See threejs-MIT.txt. Steering assembly separated and paint and glass reassigned. Added a driver, dynamic dual screens and an animated tachometer. The [two-piece hardtop](https://autocatalogarchive.com/wp-content/uploads/2016/05/Ferrari-458-Spider-2011.pdf#page=11) and side glass were newly modelled in Blender.',
'Turbo':'3D model credit to **Lionsharp Studios** and Karol Miklas. Vehicle design copyright Porsche AG. Additional cabin, remapped optics, wheel axes and aero. Wheels and tyres follow the artwork.',
'R35':'Also credited to PolyTigr. Model based on a red 2008 car, aligned to the early R35. Reassigned paint, brakes and factory wing and retained left-hand-drive cabin. Added working instruments and a multi-function display. Refitted panel curvature, glazing, four exhaust lips, flush door releases, fender outlets, wheel shading, rotor diameters and lamp optics.'}
changes.update({
 'Trueno':'Retained wheel, trim, lenses and interior. Calibrated the original pop-up assemblies for animated use. Additional instruments and interchangeable aero. Cabin components also appear in adaptations listed below.',
 'Roadster':'Left-hand-drive open-top artist model fitted to the early 1.6 litre mechanical specification. Re-rigged the left-hand steering wheel, mirrors and pop-up headlamps.',
 'NSX':'Re-rigged projector housings. Supplementary interior uses adapted dashboard, steering and seat parts by Martin Trafas (Trueno above).',
 'E36':'Retained and separated the original steering wheel and seats. Calibrated to the Japanese market 3.0 litre coupé specifications and M3 driveline.',
 'Kenmeri':'Reworked lamps, wheel assemblies and glass. Separated the four round headlamp covers, recessed their optics and the tail reflectors, separated side markers and restored the metal exhaust. Supplementary interior adapted from the licensed Trueno above. The artist wheels and arches differ from the factory vehicle.',
 'Stingray':'Rim, brake, lights, windscreen and axle pivots. Supplementary interior adapted from the credited Trueno above. LT1 dimensions from the European manual coupe.'
})
changes.update({
 'Cooper':'Separated contrasting roof, chrome, headlamps, brake housings, running gear, original wooden steering wheel and interior.',
 'Corolla':'Prepared for the 1.3 DX specification, split lamps, mirrors and wheels. Supplemental cockpit adapted from Martin Trafas’ Trueno listed above.',
 'Quattro':'Reworked lens materials and fender seams, retained the artist graphics. Additional interior parts adapted from the Trueno above. Road powertrain with competition-inspired livery.',
 'Elise':'Separated light clusters, mirrors, original steering wheel and rims. Adapted to 111R dimensions and gearing.',
 'FordGT':'Wheel assemblies, headlight optics and body finish adapted for the Mk I reference. Separated the original wheel and spokes from the static dashboard.',
 'LeMans':'Reassembled body, glass, lamps, wheels and aero from the shared atlas. Additional cockpit elements adapted from the Trueno above. Reference year for the hybrid drivetrain is 2013.'
})
changes.update({
 'Fit':'Rejoined the source atlas and separated wheels, steering, lamps and glass by UV/connected geometry. Retained the original left-hand interior, fitted to the 1.5S mechanical reference.',
 'Golf':'Converted to the Mk 2 1.8 GTI reference, split lamps and wheels. Interior adapted from the Trueno above.',
 'Uno':'Prepared to the 1.0 Fire reference, reconstructed texture masks and wheel pivots. Interior adapted from the Trueno above.',
 'Swift':'Original LHD interior, steering and lamp parts. Body details differ from the Japanese XG mechanical reference.',
 'Abarth':'Retained the scorpion graphics while separating the paint, lights and wheels. Supplemental interior adapted from the Trueno above.',
 'City':'Original camera pods, screen textures, interior, steering and lighting hardware. Adapted to a simulated rear-drive electric powertrain.'
})
changes.update({
 'Hako':'Hardtop S20 specification and lighting, articulated original wheel, interior and alloy rims. Glass adapted from the Kenmeri above.',
 'MR2':'SW20 GT-S mechanical reference. Lower-detail source, separated the four wheel assemblies and hinged the original pop-ups. Fascia adapted from the Trueno above.',
 'E30':'Sport Evolution specification, original dashboard, separated steering and brake lights. [BMW Group Classic](https://www.bmwgroup-classic.com/en/models/bmw-classics/product-description-page.ad-238-1.bmw-m3-e30-sport-evolution-evolution-iii.html).',
 'Mustang':'Adapted to 390 GT. Preserved custom wheels. Historic gross SAE rating and a four-speed manual approximation. [Period 390 road test](https://over-drive-magazine.com/wp-content/uploads/2023/05/1966-11-CD-1967-Ford-Mustang-390-Test-1-4.pdf#page=4).',
 'R8':'Early 4.2 FSI R tronic specification. [Viscous AWD reference](https://www.audi-mediacenter.com/en/40-years-of-quattro-the-all-conquering-technology-from-audi-12598/download#page=12). Supplementary cockpit from the Ford GT above.',
 'SVJ':'ISR ratios and aerodynamic response estimated. Supplementary cockpit from the Ford GT above. [Model reference](https://www.lamborghini.com/en-en/models/aventador/aventador-svj).'
})
changes.update({
 'LMP':'Open prototype. Original red inserts, wheel and rain light elements separated from paint. A 2001 race setup, estimated ratios, torque and wings.',
 'GT1':'Registered the axles and overhangs to FIA GT 009. Separated brake lights, the cockpit, the original single steering wheel and tyre islands from the two atlases. [Porsche 911 GT1 ’98](https://newsroom.porsche.com/dam/jcr%3A71046c08-076b-40ca-b815-d79a9a6d4b7c/Datenblatt%20Porsche%20911%20GT1%2098_%232084.pdf#page=1).',
 'LMS':'The artist livery uses a contemporary racing design. Added an adapted bucket seat, steering and fascia from the 911 GT1 above. [Audi dimensions](https://uploads.audi-mediacenter.com/system/production/uploaded_files/59/file/792b68599828ece0e585b0682a8998218a76cc87/150105_Technische_Daten_Audi_R8_LMS_2015_GB.pdf?1484226768=&disposition=attachment#page=1).',
 'Hybrid':'Reworked the high-density parts and original livery. Cockpit fittings adapted from the GT1 above. [2017 energy table](https://www.fia.com/sites/default/files/17-d0002-lmp1-eot.pdf#page=1) and [off-Le Mans scaling reference](https://www.fia.com/sites/default/files/2018_r.technique_lmp1_hybrides_yearbook2018_dc_12.01.2018.pdf#page=61). The 3.6 MJ storage window, exhaust recovery, onset, control and gearing are estimates.'
})
changes['EcoGT']='Regrouped Ford body, wheels and light units using author vertex colours. Race specification inspired by the 2016 LM GTE car. Adapted race seat and wheel from the GT1 and the dashboard from the Ford GT above.'
for item in ('LMP','LMS','Hybrid','GT1','EcoGT'):
    changes[item]+=' Display surface adapted from the Honda e screen, with original SimGT data graphics.'
for item in ('Uno','Golf','Abarth','MR2'):
    changes[item]+=' Undertray lining adapted from the Honda e by Xlay3D below.'
changes.update({
 'Carrera':'Calibrated the Aerokit body to the 992 Carrera 4S dimensions, re-rigged the alloys, optics, mechanical parts and cockpit for SimGT.',
 'Savanna':'Re-rigged the FC body, pop-up buckets, alloys and tail lamps. Additional cabin parts adapted from the credited Trueno.',
 'Bug':'Adapted to a 1964 1200 mechanical reference. New material assignments and road paint, separated the wheels, headlights, handles and bumpers. Additional cabin parts adapted from the credited Trueno.'})
changes.update({
 'Yaris':'Indian-market VX sedan. Removed emergency-response display props and static wipers. Reassigned original cabin, steering, dial graphics, moving wheels and separate clear headlamp lenses, indicators, light guides and reverse housings. Seven virtual driving steps represent the CVT.',
 'Supra':'Adapted the artist’s left-hand-drive cockpit, custom alloys, splitter and wing to the 1993 RZ mechanical reference. Separated the steering wheel, lamp chambers and brake rotors. Added inner projector optics and a registration plate.',
 'AMGGT':'Separated the original interior, moving wheel assemblies and removable wing. Interpolated smooth panels. Added projector glass, closed the rear lens openings and fitted a reverse light and registration plates.',
 'LC500':'Adapted the artist’s custom body, wheels, left-hand-drive interior and optics to the 2017 S Package reference. Corrected the axle poses and handwheel proportions. Separated the three projector modules, light guides and reverse window.'})
supplied=[]
for key,v in models.items():
    if not (root/'Assets/Resources/Models'/(key+'.sgmesh')).exists():continue
    # Issues of the catalogue may stage later licensed downloads.
    if key not in ('FD','Civic','R34','Ferrari','Turbo','R35') and key not in cars:continue
    if v.get('localOnly'):
        supplied.append(v)
        continue
    credit+=['- ['+v['title']+']('+v['source']+') — '+v['author']+'. '+changes[key]+' [Source package]('+v['file']+').']
team_map=src/'Vehicles/FerrariGT3_69.json'
if team_map.exists() and (root/'Assets/Resources/CarMaps/FerrariGT3_69.png').exists():
    supplied.append(json.loads(team_map.read_text()))
if supplied:
    credit+=['','## Additional vehicle artwork · 新增车辆作品','',
        'SimGT is distributed free of charge for non-commercial use. The following entries credit the supplied models and their adaptations. Each adaptation retains the licence linked in its entry, including the ShareAlike condition where applicable. The original GLB files are not distributed.','',
        '以下条目列明原作者、作品来源、改编内容和适用许可。使用同一方式共享许可的改编作品沿用相同许可。游戏和开发资源包均不附带原始 GLB 文件。','']
    for v in supplied:
        assert v['localFile'] and v['changes'] and v['sha256'] and v['license'].split()[0] in ('CC-BY-NC-SA-4.0','CC-BY-NC-4.0','CC-BY-4.0')
        credit+=['- ['+v['title']+']('+v['source']+') — '+v['author']+'. '+v['license']+'. '+v['changes']]
        if v.get('profile'):
            credit[-1]+=' [Current artist profile]('+v['profile']+').'
        if v.get('additionalCredit'):
            credit[-1]+=' '+v['additionalCredit']
        credit[-1]+=' [Adaptation licence]('+v['adaptationLicense']+').'
    credit+=['','## Shared components · 共用部件']
credit+=['','The floor and wheelhouse assemblies on all cars are individually refitted from the [Honda e](https://sketchfab.com/3d-models/free-honda-e-detailed-interior-2021-814cf3f8cfd64594b1c4f96e873c3cef) by [Xlay3D](https://sketchfab.com/Xlay3D), [CC BY 4.0](https://creativecommons.org/licenses/by/4.0/). Interior wall geometry, floor height and axle clearance were adapted in Blender. Changes to the R34 include remapping the steering-wheel stitching. The fenders on low prototypes were refitted for tyre travel.']
credit+=['','The publicly sourced packages above, except for the 458 conversion, were sourced through [Objaverse](https://huggingface.co/datasets/allenai/objaverse) ([ODC-By 1.0](https://opendatacommons.org/licenses/by/1-0/)). Individual models have their own licences. Source URLs are recorded in SourceArt/Vehicles/Credits.json.','',
'## Survey and design · 赛道','',
'World race atlas — made with public-domain [Natural Earth](https://www.naturalearthdata.com/about/terms-of-use/) coastline, lakes, [shaded relief](https://www.naturalearthdata.com/downloads/50m-raster-data/50m-shaded-relief/) and [populated places](https://www.naturalearthdata.com/downloads/10m-cultural-vectors/10m-populated-places/). The lights are stylised. Japan and Italy relief derived from [Mapzen Terrain Tiles](https://registry.opendata.aws/terrain-tiles/), [sources and attribution](https://github.com/tilezen/joerd/blob/master/docs/attribution.md).',
'Engine field recordings · 实录引擎声与改编说明 — [Trackside.txt](Legal/Trackside.txt) · see Notices/Trackside.txt in the game.', '',
'SimGT original soundtrack · Menus — Harbour Hours, Harbour Run, Tidal Letters, Pine Terrace. Racing — Open Switchbacks, Skyline Local, Lantern Ferry, Midnight Loop, Forest Express, Crosswind. Harbour Run was generated for SimGT with Sound, edited, mastered and looped for the game. Apple Music tracks and covers are not distributed with SimGT.','',
'Course layout and venue footprints © [OpenStreetMap contributors](https://www.openstreetmap.org/copyright). Database under [ODbL 1.0](https://opendatacommons.org/licenses/odbl/1-0/). The adapted course databases for TC, LS, SZ, FJ, BH, MN, SP, RB and IM (.json and .bytes) are available under ODbL 1.0 in Notices/CourseData. We used the four-wheel layouts, projected coordinates into metres, calibrated station lengths, interpolated slopes and widths, and added a reference line. See also the mapping for [Suzuka](https://www.openstreetmap.org/relation/284570) and [Fuji](https://www.openstreetmap.org/way/148622740). The scene meshes are produced works.','',
'Laguna Seca and European surrounding-terrain elevation data from [Mapzen terrain tiles](https://registry.opendata.aws/terrain-tiles/), hosted on AWS. See [tile sources and attribution](https://github.com/tilezen/joerd/blob/master/docs/attribution.md). Includes USGS elevation data. The elevation profiles, installation positions, corner radii and cambers are estimates. No venue was laser-scanned for this project.','',
'铃鹿和富士的地形与高程来自日本国土地理院。出典：国土地理院。地理院タイル（標高タイル）を加工して作成。 [GSI DEM tiles](https://maps.gsi.go.jp/development/demtile.html) · [Tile list](https://maps.gsi.go.jp/development/ichiran.html) · [GSI terms](https://www.gsi.go.jp/kikakuchousei/kikakuchousei40182.html). We resampled terrain elevations, filled gaps and edited the road, bridge, slopes and distant ridgelines. The seasonal snow pattern, vegetation and atmospheric shading are original interpretations.','',
'- [筑波赛道规格](https://www.tsukuba-circuit.jp/guide/course-spec.html) · [场内地图](https://www.tsukuba-circuit.jp/guide/guidemap.html) · [维修区参考](https://hm-r.co.jp/hmr-honda/2019/05/13/tsukubalicense/)',
'- [Laguna Seca 赛道资料](https://weathertechraceway.com/pages/track-information)',
'- [铃鹿赛道规格](https://www.suzukacircuit.jp/course_s/) · [摩天轮](https://www.suzukacircuit.jp/park/attraction/circuit-wheel/) · [FIA 赛道图和分段](https://www.fia.com/system/files/decision-document/2026_japanese_grand_prix_-_competition_notes_-_circuit_map_pit_lane_drawing_emergency_exits_map_battery_containment_area_and_red_zone.pdf#page=2) · [起点偏移](https://www.fia.com/sites/default/files/japanese_preview.pdf)',
'- [富士高速赛道规格及设施](https://www.fsw.tv/guide/facility/racing.html) · [富士赛道图及计时线](https://fsw.tv/freeinfo/pdf-cms/6d29dfc71374015d52fdf769da9a76dfaa830c26.pdf#page=55)','',
'- [Brands Hatch GP](https://www.brandshatch.co.uk/about/circuit-map) · [official course diagram and altitude plot](https://docs.msv.com/Session-3942.pdf#page=2) · [OSM 7218462](https://www.openstreetmap.org/relation/7218462)',
'- [Autodromo Nazionale Monza](https://www.monzanet.it/en/circuit/) · [FIA map](https://www.fia.com/system/files/decision-document/2025_monza_event_-_circuit_map_-_monza_2025.pdf#page=2) · [timing offset](https://www.fia.com/system/files/decision-document/2025_monza_event_-_visa_-_f3_monza_2025.pdf#page=3) · [OSM 284565](https://www.openstreetmap.org/relation/284565)',
'- [Imola circuit technical presentation](https://www.autodromoimola.it/downloads/Presentazione_MICE_Autodromo_2021_EN.pdf#page=4) · [FIA 2025 circuit map](https://www.fia.com/system/files/decision-document/2025_imola_event_-_circuit_map_-_imola_2025.pdf#page=2) · [OSM 9291096](https://www.openstreetmap.org/relation/9291096). Car layout 4,909 m, with the motorcycle-only Variante Bassa excluded. S1 and S2 are set 115 m before T7 and 190 m before T14. Height controls combine circuit data and DEM estimates. Width, crossfall, buildings, spectators and night lighting are interpretations.',
'- [Red Bull Ring, Spielberg](https://www.redbullring.com/en/events-tickets/formula-1/formula-1-circuit/) · [FIA 2025 circuit map](https://www.fia.com/system/files/decision-document/2025_spielberg_event_-_circuit_map_-_spielberg_2025_0.pdf#page=2) · [OSM 5309181](https://www.openstreetmap.org/relation/5309181). Four-wheel centreline of 4,326 m. S1 and S2 are set 170 m before T3 and 60 m before T7. The hill profile fits the public DEM to the published 65 m rise. Runoff, banking, architecture, bridges and night lighting are approximations.',
'- [Spa-Francorchamps FIA map](https://www.fia.com/system/files/decision-document/2025_spa_francorchamps_event_-_circuit_map_-_spa_2025.pdf#page=2) · [timing](https://www.fia.com/news/belgian-grand-prix-preview-2014) · [OSM 284560](https://www.openstreetmap.org/relation/284560)','',
"- [Yas Marina FIA event plan and pit lane](https://www.fia.com/system/files/decision-document/2025_abu_dhabi_grand_prix_-_event_notes_-_circuit_map_pit_lane_drawing_emergency_exits_map_quarantine_zone_and_red_zones.pdf#page=2) · [OSM layout 19882715](https://www.openstreetmap.org/relation/19882715) · [Elevation range](https://www.formula1.com/en/latest/article/highs-and-lows-which-f1-track-has-the-most-elevation-changes-.7I9JEcBw3R2AqXbnJ6hyvc.7I9JEcBw3R2AqXbnJ6hyvc) · [Grandstand structures](https://tilke.de/wp-content/uploads/2019/05/1904-TILKE-Portfolio-Mail.pdf#page=46) · [Architect](https://asymptote.net/projects/yas-marina-and-hotel/) · [Hotel gridshell](https://www.sbp.de/en/project/yas-hotel/) · [Lighting](https://www.arup.com/globalassets/downloads/insights/p/lighting-brochure-2021-version.pdf#page=72). Horizontal control points in `SourceArt/Survey/YM.json`. Pit tunnel profile, cant, turns and surrounding structures are interpreted in `marina.py` and `Blender/gulf.py`.",
"- Daytona International Speedway · [DIS circuit guide](https://www.daytonainternationalspeedway.com/wp-content/uploads/sites/1003/2021/03/05/2020_DIS_Media_Guide.pdf#page=41), [NASCAR bank angles](https://www.nascar.com/news-media/2019/07/03/daytona-101-tv-times-tires-rules-package-in-play-this-weekend/), [backstretch](https://www.nascar.com/news-media/2014/02/17/stats-advance-analyzing-the-daytona-500-2/), [pit speed](https://rbfiles.ndms.nascar.com/2025/02/2025-PIT-ROAD-SPEED-CHART_REVB.pdf#page=1), [facility plan](https://www.daytonainternationalspeedway.com/wp-content/uploads/sites/1025/2026/03/03/Daytona-2026-VIP-Welcome-Intro-Revised.pdf#page=4), [stands](https://www.daytonainternationalspeedway.com/daytona-rising/), [Musco](https://www.musco.com/news/daytona-international-speedway-to-install-state-of-the-art-musco-led-lighting-system-setting-new-global-standard-for-motorsports-venues/), [OSM relation 5254137](https://www.openstreetmap.org/relation/5254137). The centreline is a smooth fit to the mapped tri-oval. Nominal width is measured on the bank. The blend ramps, height profile, pit adaptation, timing splits, weather, buildings, lights and decoration are independent approximations.",
"- Phillip Island Grand Prix Circuit · [GT World Challenge Australia, competition map, sector loops, pit and control photographs](https://www.gt-world-challenge-australia.com/documents/notice/535/2026%2BGTWC%2BTeam%2BManagers%2B%2BBRIEFING%2BPRESENTATION%2Bat%2BRound%2B1%2BPI%2B-%2B26_03_2026.pdf#page=5) · [Location of timing line](https://resources.worldsbk.com/files/results/2026/AUS/SBK/L1A/MAP/Track.pdf?version=80f53d2ae7270a1b6fbf4a538023e6df#page=1) · [Facilities](https://www.phillipislandcircuit.com.au/circuit-info/circuit-map/) · [Photos](https://www.phillipislandcircuit.com.au/gallery/gallery-car-racing/). Plan and coastline © [OpenStreetMap contributors](https://www.openstreetmap.org/way/43598473), ODbL 1.0. Elevations derived from [Vicmap Elevation DEM 10 m](https://discover.data.vic.gov.au/dataset/vicmap-elevation-dem-10m), © State of Victoria, Australia, [CC BY 4.0](https://creativecommons.org/licenses/by/4.0/). Sampled, reprojected, filtered and adjusted to the road surface. Widths, camber, lighting for evening sessions, temporary stands and facilities are interpretations. The short exit is used for cars.",
"- Tokyo Shiodome · [Metropolitan Expressway network](https://www.shutoko.jp/driving/navi-map/) · [Route inventory](https://www.shutoko.co.jp/activities/database/route/) · [Takeshiba](https://www.shutoko.jp/ss/shutokodeikou/special/j34/takeshiba/04.html) · [Tokyo Tower](https://www.tokyotower.co.jp/maindeck/). An original closed road with custom slopes, redistribution of buildings, interchange ramps, pit deck and Shiba Park underpass. Minato building outlines, streets, railways and green areas © [OpenStreetMap contributors](https://www.openstreetmap.org/copyright) under [ODbL 1.0](https://opendatacommons.org/licenses/odbl/1-0/). The adapted databases in `CourseData/Shibaura.json` and `CourseData/Azabu.json` are available under ODbL 1.0. The Akabanebashi extension uses projected street and building outlines, with estimated heights where absent. See [Azabudai Hills](https://www.azabudai-hills.com/about/) and [architectural lighting references](https://lobsintl.com/project/azabudai-hills/). The vertical profile, race signs, 3D structures and fictional shops were created for SimGT.",
'- Nürburgring · [Nordschleife and GP lap lengths](https://nuerburgring.de/info/nuerburgring/records?locale=en), [24h lap length](https://www.24h-rennen.de/2024/06/02/zahlen-daten-fakten-orga/) and [ADAC 24h regulations, art. 1](https://24h-information.de/formulare/5588/24h_race_regulations_2025.en.pdf#page=5). The 25.378 km race uses the short GP connection, motorcycle chicane and both Nordschleife connections. The 20.832 km standalone course starts at T13. The 5.148 km layout uses the full GP arena and grand prix chicane.','',
'  Track plan, pits, buildings and land use © [OpenStreetMap contributors](https://www.openstreetmap.org/copyright), [Nordschleife](https://www.openstreetmap.org/relation/38566), [GP](https://www.openstreetmap.org/relation/38567). The adapted plan databases Eifel.json, NN, NG and NE (JSON and binary) in Notices/CourseData are available under [ODbL 1.0](https://opendatacommons.org/licenses/odbl/1-0/). Elevation data have separate attribution below.','',
'  © GeoBasis-DE / LVermGeoRP 2026, [www.lvermgeo.rlp.de](https://lvermgeo.rlp.de/geodaten-geoshop/open-data), [dl-de/by-2-0](https://www.govdata.de/dl-de/by-2-0). [DGM1](https://geoshop.rlp.de/opendata-dgm1.html) terrain samples were reprojected into local coordinates, filtered, resampled and adapted for the course and structures. [DOP20](https://geoshop.rlp.de/opendata-dop20.html) aerial photography was used as a placement reference. Banking, barriers, pits, stands, [Nürburg castle](https://www.eifel.info/pois/burgruine-nuerburg), track paint, vegetation and lighting are artistic reconstructions.','',
'Monza elevations — Tarquini S., I. Isola, M. Favalli, A. Battistini, G. Dotta, (2023). TINITALY, a digital elevation model of Italy with a 10 meters cell size (Version 1.1). Istituto Nazionale di Geofisica e Vulcanologia (INGV). [Dataset](https://doi.org/10.13127/tinitaly/1.1) · [CC BY 4.0](https://creativecommons.org/licenses/by/4.0/). We resampled tile w50550_s10 along the main course, adjusted overpasses and smoothed the grade.','',
'Spa heights and lateral samples — Service public de Wallonie, [Modèle numérique de terrain 2021–2022](https://geoportail.wallonie.be/catalogue/fe13bc84-e371-46ca-9632-8ad4139f1ee5.html), [RELIEF/WALLONIE_MNT_2021_2022](https://geoservices.wallonie.be/arcgis/rest/services/RELIEF/WALLONIE_MNT_2021_2022/MapServer), [CC BY 4.0](https://creativecommons.org/licenses/by/4.0/). We extracted profiles, filtered slopes and estimated banking, pit transitions and track widths.','',
'Atmospheric rendering reference — S. Hillaire, [A Scalable and Production Ready Sky and Atmosphere Rendering Technique](https://onlinelibrary.wiley.com/doi/full/10.1111/cgf.14050). Graphics, sky optics, venue props and trackside structures in this project are original approximations.','',
'## Technical references · 车型和调校','','- [Honda e Advance, UK specification, page 48](https://www.honda.co.uk/content/dam/local/uk/brochures/cars/Honda_e.pdf#page=48) · EV benchmark. Battery service is simulated with an accelerated pit swap. Charge rate, losses, lift-off braking and upgrade performance are game parameters.',
'- [Volkswagen Golf II engine range](https://www.volkswagen-newsroom.com/en/engine-versions-golf-2-gti-profile-19504)',
'- [FIA LMP1 technical regulations (2013), p. 6](https://www.fia.com/sites/default/files/regulation/file/LMP%20%2813-14%29_08.03.2013.pdf#page=6) · R18 deployment limits. Flywheel capacity and efficiencies are estimates. Braking zones are identified by a continuous 1 g deceleration for one second in the simulation.', '',
'The specifications identify reference variants. Dyno samples between published points, suspension rates, tyre forces, assistance, aero coefficients and shift timing are simulation tuning. Transmission data from nearby years or trims are used where necessary. Dimensions target length, width, height, wheelbase and tracks. Not manufacturer CAD, metrology, or verified engine maps.','',
'- [Mazda RX-7 Type RS](https://toyota.jp/ucar/catalog/brand-MAZDA/car-RX7/199901/2500970/)',
'- [Honda Civic Type R](https://www.honda.co.jp/factbook/auto/CIVIC/19970822/cv97-013.html)',
'- [Nissan Skyline GT-R V·spec II](https://www.nissan-global.com/EN/HERITAGE_COLLECTION/280_skyline_gt-r_v-spec_ii.html) · [BNR34 gearbox reference](https://www.nengun.com/oem/nissan/skyline-gt-r-bnr34/skyline-gt-r-m-spec-may-2001-brochure) · [R34 GT-R service supplement, BR-2 to BR-4, E-TS PRO sensor and clutch layout](https://netred.se/fakethinkpad/documents/R34_servicesupplement_OCR.pdf#page=64)',
'- [Ferrari 458 Spider](https://www.ferrari.com/en-EN/auto/458-spider) · [dimensions](https://www.auto-data.net/en/ferrari-458-spider-4.5-v8-570hp-18349) · [458 transmission](https://www.manualslib.com/manual/1584687/Ferrari-458-Italia.html?page=740) · [Spider performance figures, p. 34](https://autocatalogarchive.com/wp-content/uploads/2016/05/Ferrari-458-Spider-2011.pdf#page=34)',
'- [Porsche 911 Turbo 3.0](https://newsroom.porsche.com/dam/jcr%3A3c07547c-36bc-4e00-825c-5ac2bbe10805/Datenblatt%20911%20Turbo%203.0%20Coup%C3%A9.pdf) · [period technical sheet](https://porschecarshistory.com/wp-content/old/brochures/42/930%201975_EN.pdf). The dry reference mass is 1,195 kg. The simulation uses European output and four-speed reference ratios.',
'- [Nissan GT-R](https://www.nissan-global.com/EN/HERITAGE_COLLECTION/418_nissan_gt-r.html) · [Launch documentation and AWD concept](https://usa.nissannews.com/en-US/releases/all-new-2009-nissan-gt-r-comes-to-north-america)','',
'Exterior trim references for the R35 include [RM Sotheby’s](https://rmsothebys.com/auctions/az26/lots/r0049-2009-nissan-gtr/) and [MotorTrend](https://www.motortrend.com/reviews/2010-nissan-gt-r-four-seasons-wrap). Reference photographs are not part of the game.','',
'## Environment and type · 环境和字体','',
'[Poly Haven](https://polyhaven.com/license) supplies the following [CC0](https://creativecommons.org/publicdomain/zero/1.0/) environment textures and panoramas.','']
items={p.stem for p in (root/'Assets/Resources/Surface').glob('*.jpg')}
items.update(p.stem for p in (root/'Assets/Resources/Radiance').glob('*.hdr'))
for key in sorted(items):
    credit+=['- [Small Harbour Morning](https://polyhaven.com/a/small_harbour_morning) — Greg Zaal and Jarod Guest · Marina.hdr' if key=='Marina' else '- ['+key+'](https://polyhaven.com/a/'+key+')']
credit+=['','Barlow and Barlow Condensed by Jeremy Tribby and contributors, Noto Sans SC by the Noto project, SIL Open Font License 1.1. [Inter](https://github.com/rsms/inter) by the Inter Project Authors, SIL Open Font License 1.1. [Saira](https://github.com/Omnibus-Type/Saira) © 2020 The Saira Project Authors, SIL Open Font License 1.1. Includes static instances of Saira, Inter and Noto Sans SC. See the included OFL files.','']
credit+=['','## Further reference variants · 新增实车参考','',
'参考值按所列车型选取。外观源文件可能为不同市场、年款或改装版。轮胎有效半径、缺少公开数据的齿比、阻力与下压力、惯量、弹簧和中间扭矩点采用模拟估值。受限于可用模型，部分内饰由其他有署名许可的车舱组件适配。','']
for name,spec in cars.items():
    if not (root/'Assets/Resources/Models'/(name+'.sgmesh')).exists():continue
    credit.append('- '+spec.identity[2]+' · ['+spec.ref+']('+spec.source+')')
credit+=['','AE86 uses the [Toyota dimensions](https://www.toyota.co.jp/jpn/company/history/75years/vehicle_lineage/car/id60009032/) and 940 kg unladen from the [three-door MT specification](https://minkara.carview.co.jp/car/toyota/sprintertrueno/spec/unit18990/?sls=35136&ti=18990). The Toyota history table lists a different weight. See also [BMW M3 E36](https://www.bmwgroup-classic.com/en/models/bmw-classics/product-description-page.ad-463-7.bmw-m3-coupe-e36-286-hp.html) and [Mazda Roadster](https://www2.mazda.com/en/100th/cars/detail_013_eunosrs.html).','']
text='\n'.join(credit)
(root/'Docs/Sources.md').write_text(text)
(out/'Sources.txt').write_text(text)
sub=out/'CourseData'
sub.mkdir(exist_ok=True)
for k in ['TC','LS','SZ','FJ','BH','MN','SP','RB','IM','YM','TK','PI','DY','NN','NG','NE']:
    for p in [src/'Survey'/(k+'.json'), root/'Assets/Resources/Courses'/(k+'.bytes')]:shutil.copyfile(p,sub/p.name)
shutil.copyfile(src/'Survey'/'Shibaura.json',sub/'Shibaura.json')
shutil.copyfile(src/'Survey'/'Azabu.json',sub/'Azabu.json')
shutil.copyfile(src/'Survey'/'Eifel.json',sub/'Eifel.json')
shutil.copyfile(src/'survey.py',sub/'survey.py.txt')
for name in ['east','europe','europe_data','europe_relief','spielberg','imola','marina','metropolis','tokyo_data','azabu_data','designed','pitgates','island','coastal_relief','speedway','eifel','eifel_data']:
    shutil.copyfile(src/(name+'.py'),sub/(name+'.py.txt'))
for key in ['SP-2022.csv','SP-crossfall.csv']:
    shutil.copyfile(src/'Survey'/key,sub/(key+'.txt'))
