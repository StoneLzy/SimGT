"""Street context for an original closed course in Minato.
© OpenStreetMap contributors, ODbL. The racing line is designed separately.
Fetch the four map extracts in .work/ref/ before rebuilding the derived layer.
"""
from pathlib import Path
import numpy as np
from pyproj import Transformer
import xml.etree.ElementTree as et
import json,collections,re
from shapely import Polygon, LineString
from survey import SRC,ROOT
origin=(139.758,35.658)
bounds=[(x,y,x+.012,y+.01)for y in [35.658,35.648]for x in [139.758,139.746]]
def metre(v):
    m=re.match(r'^[0-9.]+',v or '')
    return float(m[0]) if m and m[0].count('.')<2 else 0
def get():
    tf=Transformer.from_crs('EPSG:4326',f'+proj=aeqd +lat_0={origin[1]} +lon_0={origin[0]} +datum=WGS84 +units=m',always_xy=True)
    out={}
    for i in range(1,5):
        xml=et.parse(str(ROOT/'.work/ref'/f'TK{i}.osm'))
        tags=lambda o:{tag.get('k'):tag.get('v') for tag in o.findall('tag')}
        pts={n.get('id'):tf.transform(float(n.get('lon')),float(n.get('lat')))for n in xml.findall('node')}
        for way in xml.findall('way'):
            key=int(way.get('id'))
            if key in out:continue
            t=tags(way)
            kind=next((k for k in ['building','highway','railway','landuse','leisure','natural','waterway','man_made'] if k in t),None)
            if not kind:continue
            sub=t[kind]
            if kind=='highway'and sub not in ('motorway','motorway_link','primary','primary_link','secondary','tertiary','residential','unclassified','trunk','trunk_link'):continue
            if kind=='railway' and (sub not in ('rail','monorail','light_rail') or t.get('tunnel')=='yes'):continue
            if kind in ['landuse','leisure','natural','waterway','man_made'] and sub not in ('grass','wood','forest','park','garden','water','coastline','river','reservoir','canal','pier'):continue
            p=np.array([pts[q.get('ref')]for q in way.findall('nd') if q.get('ref')in pts])
            if len(p)<2 or min(abs(p).max(1))>1690:continue
            flat=(p[0]==p[-1]).all() and len(p)>3
            if kind=='building' and not flat:continue
            if flat:
                shape=Polygon(p).buffer(0).simplify(.98)
                if shape.geom_type!='Polygon' or shape.area<39:continue
                poly=shape.exterior
            else:poly=LineString(p).simplify(.77)
            out[key]=dict(id=key,kind=kind,type=sub,points=np.round(poly.coords,2).tolist(),
                height=metre(t.get('height')),levels=metre(t.get('building:levels')),name=t.get('name',''),ref=t.get('ref',''))
    print(collections.Counter(o['kind']for o in out.values()))
    for o in sorted(out.values(),key=lambda a:-max(a['height'],a['levels']*3.9))[:15]:
        print(o['name'][:16],o['height'],o['levels'],np.mean(o['points'],axis=0).round())
    return list(out.values())
if __name__=='__main__':
    d=dict(attribution='© OpenStreetMap contributors, ODbL 1.0. https://www.openstreetmap.org/copyright',origin=origin,objects=get())
    (SRC/'Shibaura.json').write_text(json.dumps(d,ensure_ascii=False,separators=(',',':')))

