"""Read glassbank and beamroad captures at matching resolution and fixed exposure.
The on/off pair is captured with the SAME replay, camera, pose and sky.
Use the illuminated area and road difference, not absolute image brightness.
"""
from pathlib import Path
import argparse,csv,sys
from PIL import Image
import numpy as np
sys.path.insert(0,str(Path(__file__).resolve().parents[1]/"SourceArt/Vehicles"))
from Registry import cars
from Handling import handling

names=['FD','Civic','R34','Ferrari','Turbo','R35',*cars]
pop={0,6,7,8,25,36}
fluted={9,10,12,13,14,15,16,19,20,24,26,27,37}
multi={17,29,33,34,35}
def light(file):
    with Image.open(file) as im:
        a=np.asarray(im,dtype='f')[:,:,:3]/255
    return a[:,:,0]*.242+a[:,:,1]*.684+a[:,:,2]*.074
def check(root,i):
    name=names[i]
    get=lambda kind,k:light(root/f'{kind}-{i}-{k}.png')
    src=get('Lamp',1)-get('Lamp',6)
    h,w=src.shape
    crop=src[int(.21*h):int(.77*h)]
    half=w//2
    front=[round(np.count_nonzero(zone>.118)*1280*720/(h*w)) for zone in (crop[:,:half],crop[:,half:])]
    # Ignore the sky, trackside boards and the lower corners. Check that
    # the road ahead, not just body specular highlights, receives light.
    projected=get('Lamp',7)-get('Lamp',8)
    road=projected[int(.49*h):int(.88*h),int(.3*w):int(.7*w)]
    power=float(road.mean())
    area=float((road>.034).mean())
    surf=get('Lens',1)-get('Lens',0)
    a,b=surf.shape
    centre=surf[int(.24*a):int(.76*a),int(.31*b):int(.69*b)]
    glass=int((centre>.067).sum()*1024*576/(a*b))
    failures=[]
    if min(front)<88:failures.append('head')
    if power<.012 or area<.06:failures.append('road')
    if glass<135:failures.append('lens')
    family='popup' if i in pop else 'original' if i<6 else 'ribbed' if i in fluted else 'array' if i in multi else 'projector'
    xyz=handling[name].low[:3] if name in handling else ('','','')
    return [i,name,family,*xyz,glass,*front,round(power,4),round(area,4),' '.join(failures) or 'pass']

if __name__=='__main__':
    p=argparse.ArgumentParser()
    p.add_argument('folder',type=Path)
    p.add_argument('--models',type=int,nargs='+',default=range(len(names)))
    p.add_argument('--out',type=Path)
    a=p.parse_args()
    rows=[check(a.folder,i) for i in a.models]
    for row in rows:print(','.join(map(str,row)))
    if a.out:
        with open(a.out,'w',newline='') as stream:
            table=csv.writer(stream)
            table.writerow(['id','model','family','light_x_m','light_y_m','light_z_m','lens_response_px','left_px','right_px','road_luma_gain','road_coverage','result'])
            table.writerows(rows)
    passed=sum(r[-1]=='pass' for r in rows)
    print(f'{passed}/{len(rows)} complete pairs')
    if passed!=len(rows):sys.exit(1)
