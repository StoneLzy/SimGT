"""Offline OSM to SimGT survey import. Map extracts © OpenStreetMap
contributors, ODbL 1.0. Reproduction: provide the boxes in .work/ref/*.osm.
Only track positions and licensed public geometry are stored.
"""
bounds={'DY':(-81.0939,29.1726,-81.0507,29.2037),'PI':(145.2075,-38.525,145.264,-38.483),'YM':(54.5968,24.4616,54.6093,24.4832),'IM':(11.6908,44.3289,11.7313,44.3534),'RB':(14.7427,47.2073,14.7883,47.2342),'BH':(.2515,51.3459,.2983,51.3702),'MN':(9.2660,45.6031,9.3020,45.6380),'SP':(5.9485,50.4189,6.0020,50.4538)}
relations={'DY':(5254137,11371365,352067003),'PI':(None,43598473,1436851708),'YM':(19882715,168477013,176695254),'IM':(9291096,1021771403,196368195),'RB':(5309181,822592410,289111668),'BH':(7218462,25805012,4906930),'MN':(284565,19842206,38168747),'SP':(284560,175178443,323851541)}
from pathlib import Path
import xml.etree.ElementTree as et
import numpy as np
from pyproj import Transformer
import math,json,sys
origin={'DY':(-81.0695,29.18556),'PI':(145.2327,-38.5023),'YM':(54.6033,24.4718),'IM':(11.711,44.341),'RB':(14.7623,47.22291),'BH':(.2732,51.3579),'MN':(9.2853,45.6204),'SP':(5.9711,50.4357)}
def positions(t):
 x,y=origin[t]
 tf=Transformer.from_crs('EPSG:4326',f'+proj=aeqd +lat_0={y} +lon_0={x} +datum=WGS84 +units=m',always_xy=True)
 xml=et.parse('.work/ref/'+t+'.osm')
 def tags(k):return {v.get('k'):v.get('v') for v in k.findall('tag')}
 pts={n.get('id'):np.round(tf.transform(float(n.get('lon')),float(n.get('lat'))),3).tolist() for n in xml.findall('node')}
 return xml,pts,{int(w.get('id')):([n.get('ref') for n in w.findall("nd")],tags(w))for w in xml.findall('way')}
import collections
from scipy.spatial import cKDTree
def survey(code):
 xml,nodes,w=positions(code)
 rel,start,lane=relations[code]
 r=xml.find(f".//relation[@id='{rel}']")
 ways=[start] if rel is None else [int(m.get("ref")) for m in r.findall('member') if m.get("type")=="way" and int(m.get("ref"))!=lane]
 # Omit the motorbike long lap and the separate two-wheel chicane.
 if code=='RB':ways=[i for i in ways if i not in (823820476,1077423714)]
 if code=='DY':ways=[i for i in ways if i!=198465568]
 if code=='IM':ways=[i for i in ways if i not in (176764793,1025616646,1025616647)]
 assert len({w[n][0][0] for n in ways})==len(ways)
 next_way={w[n][0][0]:n for n in ways}
 sections=[start];pit=[lane]
 if code=='DY':pit.append(198465568)
 if code=='PI':pit.extend([1436851709,903048485])
 if code=='YM':pit.extend([176695255,176695253])
 while len(sections)<len(ways):
     sections.append(next_way[w[sections[-1]][0][-1]])
 assert set(sections)==set(ways) and w[sections[0]][0][0]==w[sections[-1]][0][-1]
 def path(ids):
    p=[]
    for idx in ids:
        q=[nodes[k] for k in w[idx][0]]
        assert not p or p[-1]==q[0]
        p+=q[1:] if len(p) else q
    return np.array(p)
 centerline=path(sections)
 s=np.r_[0,np.cumsum(np.linalg.norm(np.diff(centerline,axis=0),axis=1))]
 print(code, 'main',len(centerline),round(s[-1],2),'bbox',centerline.min(axis=0),centerline.max(axis=0))
 # print('straight waypoints',[(i,int(s[i]),round(x),round(y))for i,(x,y) in enumerate(centerline)if s[i]<840 or code=='FJ' and s[i]>2840][:54])
 mask=collections.Counter()
 pp=np.array([np.interp(np.arange(s[-1]),s,v)for v in centerline.T]).T
 tq=cKDTree(pp)
 objects=[]
 for id,(seq,tags) in w.items():
    if id in sections+pit:continue
    kind=next((k for k in ['attraction','building','barrier','natural','waterway','highway','leisure','amenity','landuse','man_made','railway','power'] if k in tags),None)
    if code=='YM' and id in (520940413,1228229328,1387292013):kind='building:part'
    if not kind or len(seq)<2 or any(q not in nodes for q in seq):continue
    sub=tags[kind]
    pts=np.array([nodes[q]for q in seq])
    dist,ii=tq.query(pts.mean(axis=0))
    if code=='DY' and (sub in ['grandstand','wood','raceway','water'] or kind=='building' and dist<270):pass
    elif code=='PI' and sub in ['coastline','beach','cliff','wood']:pass
    elif dist>700 or dist>400 and not kind in ['landuse','natural','railway','power']:continue
    if kind=='highway' and not sub in ['secondary','service','unclassified','residential','raceway','tertiary','track','footway','path','steps']:continue
    if kind=='building' and sub in ['residential','apartments','house','shed'] and dist>200:continue
    if kind in ('amenity','leisure') and sub not in ('parking','grandstand','pitch','stadium'):continue
    if kind=='building' and (sub=='grandstand' or dist<108 and np.linalg.norm(np.ptp(pts,axis=0))>94) or sub=='big_wheel':
       print(id,sub, tags.get('name',''), round(dist),ii, pts.mean(axis=0).round(),np.ptp(pts,axis=0).round())
    mask[sub]+=1
    objects.append(dict(id=id,kind=kind,type=sub,points=pts.tolist(),name=tags.get('name',''),height=tags.get('height',''),levels=tags.get('building:levels','')))
 print(mask.most_common(13))
 json.dump(dict(attribution='© OpenStreetMap contributors, ODbL 1.0. https://www.openstreetmap.org/copyright',origin=origin[code],relation=rel,ways=sections,pitWays=pit,wayNames=[w[j][1].get('name','') for j in sections],centerline=centerline.tolist(),pit=path(pit).tolist(),objects=objects),open('SourceArt/Survey/'+code+'.json','w'),separators=(',',':'))

if __name__=='__main__':
 for code in sys.argv[1:] or origin:survey(code)
