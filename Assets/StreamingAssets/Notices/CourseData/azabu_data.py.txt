"""Extract Minato west of the original Shibaura window.

Supply Azabu-35.648.osm and Azabu-35.658.osm under the directory passed
on the command line. Each is the public map extract for bounding box
139.734,south,139.746,south+0.01. Keep IDs for boundary deduplication.
Map data © OpenStreetMap contributors, ODbL 1.0.
"""
import xml.etree.ElementTree as et,sys
from pathlib import Path
import numpy as np,collections,re
from pyproj import Transformer
from shapely import Polygon,LineString
import json
from scipy.spatial import cKDTree
from survey import ROOT,SRC
base=Path(sys.argv[1]) if len(sys.argv)>1 else ROOT/'.work/ref'
source=[base/'Azabu-35.648.osm',base/'Azabu-35.658.osm']
tf=Transformer.from_crs('EPSG:4326',f'+proj=aeqd +lat_0=35.658 +lon_0=139.758 +datum=WGS84 +units=m',always_xy=True)
def num(x):
 t=re.match(r'[0-9.]+',x or '');return float(t.group(0)) if t and t.group(0).count('.')<=1 else 0
def data():
 done=set()
 for file in source:
  osm=et.parse(str(file));ns={n.get("id"):tf.transform(float(n.get("lon")),float(n.get("lat")))for n in osm.findall("node")}
  for way in osm.findall("way"):
   oid=int(way.get("id"))
   if oid in done:continue
   done.add(oid)
   t={a.get('k'):a.get('v') for a in way.findall('tag')}
   kind=next((k for k in ['building','building:part','highway','railway','landuse','leisure','natural','waterway','man_made','bridge'] if k in t),None)
   if not kind:continue
   p=np.asarray([ns[a.get('ref')]for a in way.findall('nd') if a.get('ref') in ns])
   if len(p)<2:continue
   closed=len(p)>3 and (p[0]==p[-1]).all()
   poly=Polygon(p).buffer(0) if closed else LineString(p)
   if poly.is_empty:continue
   yield kind,t[kind],t,poly,oid

def extract():
    lookup=cKDTree(np.array(json.loads((SRC/'TK.json').read_text())['centerline']))
    east={o['id'] for o in json.loads((SRC/'Shibaura.json').read_text())['objects']}
    out=[]
    for k,typ,t,p,oid in data():
        if oid in east:continue
        x,y=p.centroid.coords[0]
        d=float(lookup.query([x,y])[0])
        if k=='building':
            if p.area<34 or p.geom_type!='Polygon' or x>-1081 or x<-2170:continue
            if (x+1138)**2+(y-66)**2<89**2:continue
            h=num(t.get('height'));levels=num(t.get('building:levels'))
            giant=max(h,levels*3.54)
            if giant<57 and (d>743 or (d>352 and p.area<350)or (d>225 and p.area<130)):continue
            if d>700 and giant<82:continue
            shape=p.simplify(.43 if d<90 else 1.35 if d<202 else 2.23)
            if shape.area<34:continue
            row=dict(id=oid,kind=k,type=typ,points=np.round(shape.exterior.coords,2).tolist(),height=h,levels=levels)
            if giant>=50:row['name']=t.get('name','')
        elif k in ('leisure','natural','landuse') and typ in ('park','garden','forest','wood','grass') and p.geom_type=='Polygon' and p.area>86 and d<610:
            row=dict(id=oid,kind='park',type=typ,points=np.round(p.simplify(1.02).exterior.coords,2).tolist())
        elif k in ('highway','waterway') and typ in ('motorway','motorway_link','primary','trunk','secondary','residential','unclassified','tertiary','river') and p.geom_type=='LineString' and d<800:
            row=dict(id=oid,kind=k,type=typ,points=np.round(p.simplify(.92).coords,2).tolist())
        else:continue
        out.append(row)
    print(collections.Counter(row['kind'] for row in out))
    return dict(attribution='© OpenStreetMap contributors, ODbL 1.0. https://www.openstreetmap.org/copyright',
                origin=[139.758,35.658],source_bounds=[139.734,35.648,139.746,35.668],objects=out)

if __name__=='__main__':
    (SRC/'Azabu.json').write_text(json.dumps(extract(),ensure_ascii=False,separators=(',',':'))+'\n')
