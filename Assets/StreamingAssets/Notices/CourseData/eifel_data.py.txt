"""Compile the Nürburgring raw survey. Run once with a local directory of OSM map
extracts and 1 km DGM1 tiles (see Docs/Sources.md); Blender needs only the outputs.

Plan © OpenStreetMap contributors (ODbL). Elevations © GeoBasis-DE / LVermGeoRP
2026, dl-de/by-2-0, www.lvermgeo.rlp.de. Heights in metres above 440 m NHN.
"""
from pathlib import Path
import xml.etree.ElementTree as ET
import json,sys
import shapely as shp
import numpy as np
from PIL import Image
from pyproj import Transformer
from scipy.ndimage import distance_transform_edt
from scipy.spatial import cKDTree

folder=Path(sys.argv[1])
dst=Path(__file__).resolve().parent/'Survey'
origin=np.array([354000,5578000])
pos={};ways={};routes={};groves={}
for f in sorted(folder.glob('map*.osm')):
    root=ET.parse(f).getroot()
    for node in root.findall('node'):
        pos[int(node.get('id'))]=[float(node.get(k)) for k in ('lon','lat')]
    for way in root.findall('way'):
        ways[int(way.get('id'))]=([int(v.get('ref')) for v in way.findall('nd')],
                   {t.get('k'):t.get('v') for t in way.findall('tag')})
    for r in root.findall('relation'):
        routes[int(r.get('id'))]=[int(e.get('ref')) for e in r.findall('member') if e.get('type')=='way']
        tags={t.get('k'):t.get('v') for t in r.findall('tag')}
        if tags.get('landuse')=='forest' or tags.get('natural') in ('wood','scrub'):
            groves[int(r.get('id'))]=[int(e.get('ref')) for e in r.findall('member')
                                       if e.get('type')=='way' and e.get('role') in ('','outer','inner')]
tf=Transformer.from_crs(4326,25832,always_xy=True)
points=dict(zip(pos,np.column_stack(tf.transform(*np.array(list(pos.values())).T))-origin))

def curve(ids):
    out=[]
    for wid in ids:
        p=ways[wid][0]
        if out:assert out.pop()==p[0],wid
        out.extend(p)
    return out

def seg(ids):
    return np.array([points[i] for i in ids]).round(3).tolist()

def detour(seq,wid):
    a=ways[wid][0];i=seq.index(a[0]);j=seq.index(a[-1])
    assert i<j
    return seq[:i]+a+seq[j+1:]

def part(seq,begin,end):
    a=seq.index(begin);b=seq.index(end)
    return seq[a:b+1] if a<b else seq[a:-1]+seq[:b+1]

north=curve(routes[38566])
gpids=routes[38567].copy()
gpids.remove(820679450)
mid=gpids.index(1149161210)
gp=curve(gpids[:mid]+[1149161211]+gpids[mid:])   # Grand Prix chicane
sprint=detour(curve(gpids[:mid]+[820679450]+gpids[mid:]),31010602)
join=ways[26543901][0];leave=ways[27852583][0]
enduro=part(sprint,leave[-1],join[0])+join[1:-1]+part(north,join[-1],leave[0])+leave[1:-1]+[leave[-1]]
gp_lane=curve([30815119])
t13=curve([31009257,32894824,32894825,710354617,199642469,199642470])
def export(code,seq,dist,datum,pit):
    assert seq[0]==seq[-1] and len(set(seq[:-1]))==len(seq)-1
    widths=[];names=[]
    seqset=set(seq)
    for wid in routes[38566]+routes[38567]+[31010602,27852583,26543901,1149161211]:
        chain,d=ways[wid];name=d.get('name')
        common=[i for i in chain if i in seqset]
        if len(common)<2:continue
        if 'width' in d:widths.extend([[seq.index(i),float(d['width'])] for i in common[:-1]])
        if name:names.append([seq.index(common[0]),name])
    p=seg(seq)
    data=dict(code=code,metres=dist,control=points[datum].round(3).tolist(),centerline=p,pit=seg(pit),
         objects=[],width=sorted(widths),sections=sorted(names),source='© OpenStreetMap contributors (ODbL)')
    (dst/(code+'.json')).write_text(json.dumps(data,ensure_ascii=False,separators=(',',':')))
    print(code,len(seq),np.linalg.norm(np.diff(p,axis=0),axis=1).sum().round(1))
export('NN',north,20832,344795876,t13)
export('NG',gp,5148,370477491,gp_lane)
export('NE',enduro,25378,370477491,gp_lane)
# Store nearby features separately from the terrain dataset.
axis=np.array(seg(north+gp+enduro));tree=cKDTree(axis)
features=[]
for i,(a,d) in sorted(ways.items()):
    kind=d.get('building') or d.get('natural') or d.get('landuse') or d.get('barrier') or d.get('highway')
    if d.get('parking')=='surface' and i in (32938766,32894628,34289131,32894883,34435530,114676988,32894879,117564697,46565301,46565306):
        k='forecourt';kind=d.get('surface','asphalt')
    elif 'building' in d:k='building'
    elif kind in ('forest','wood','scrub','tree_row','hedge'):k='wood'
    elif kind in ('sand','shingle','grass','meadow','grassland','farmland','water'):k='field'
    elif kind=='city_wall' and d.get('historic')=='castle':k='ruins'
    elif kind in ('guard_rail','fence','wall'):k='wall'
    elif kind in ('primary','secondary','tertiary','residential','service','unclassified'):k='road'
    else:continue
    xy=np.array([points[j] for j in a])
    if tree.query(xy)[0].min() > {'building':870,'wood':1400,'wall':105,'road':260,'ruins':1800}.get(k,200):continue
    features.append(dict(id=i,kind=k,type=kind,points=xy.round(2).tolist(),**{name:d[name] for name in ('height','building:levels','name','bridge','tunnel') if name in d}))
# A large part of the eastern escarpment belongs to forest relations, with
# separate ways for the edges of the woods and holes for clearings.
for i,ids in sorted(groves.items()):
    lines=[shp.LineString([points[j] for j in ways[key][0]]) for key in ids if key in ways]
    if not lines:continue
    area=shp.build_area(shp.MultiLineString(lines)).simplify(.6)
    for poly in shp.get_parts(area):
        if poly.area<1:continue
        features.append(dict(id=i,kind='wood',type='forest',relation=True,
            points=np.array(poly.exterior.coords).round(2).tolist(),
            holes=[np.array(q.coords).round(2).tolist() for q in poly.interiors]))
(dst/'Eifel.json').write_text(json.dumps(dict(objects=features,source='© OpenStreetMap contributors (ODbL)'),ensure_ascii=False,separators=(',',':')))
if '--plan' in sys.argv:sys.exit(0)
# Store a coarse terrain lattice plus full-resolution 64 m squares around
# the race surfaces. Keeps high-resolution camber separate from terrain LOD.
e=np.zeros((10000,10000),np.int16)
for j in range(5575,5585):
    for i in range(350,360):
        src=next(folder.glob(f'dgm1_32_{i}_{j}_1_rp_*.tif'))
        p=np.asarray(Image.open(src))[::-1]
        assert p.shape==(1000,1000)
        m=(p<90)|(p>930)
        if m.any():
            loc=distance_transform_edt(m,return_distances=False,return_indices=True)
            p=p[tuple(loc)]
        x,y=(i-350)*1000,(j-5575)*1000
        e[y:y+1000,x:x+1000]=np.rint((p-440)*64).astype(np.int16)
centres=axis+[4000,3000]
key=np.unique(np.floor((centres[:,None,:]+np.mgrid[-110:111:50,-110:111:50].reshape(2,-1).T).reshape(-1,2)/64).astype(int),axis=0)
tiles=np.stack([e[y*64:y*64+64,x*64:x*64+64] for x,y in key])
# First differences compress significantly better than a float height map.
def pack(h):
    return np.diff(h,prepend=np.zeros_like(h[...,:1]),axis=-1)
lo=np.rint(e.reshape(2000,5,2000,5).mean((1,3))*.25).astype('<i2')
np.savez_compressed(dst/'Eifel.npz',key=key.astype('<i2'),close=pack(tiles),land=pack(lo))
print('features',len(features),'DEM tiles',len(key))
