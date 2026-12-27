"""Original licensed-for-SimGT club and street circuits. PI coordinates
in local metres with a radius at each tangent intersection. Consecutive
arcs share tangents. The survey step adds short transitions and profiles.
"""
from survey import *
from shapely.geometry import LineString
import math

layouts={
'TK':((-268,-547),[
 (-624,-500,88),(63,-590,61),(152,-577,67),(198,-523,67),(195,-13,174),
 (108,116,103),(420,593,128),(591,647,110),(803,883,75),(646,1030,78),
 (369,939,92),(257,1002,45),(130,946,106),(41,754,65),(-73,710,89),
 (-323,869,95),(-714,729,176),(-891,759,84),(-1004,583,78),
 (-768,443,149),(-656,228,169),(-591,-98,89),(-721,-131,69),
 (-939,9,83),(-1073,-43,72),(-1073,-301,163),(-914,-391,91),
 (-868,-533,60),(-733,-557,67)])}

def shape(layout):
    p=np.array(layout,dtype=float)
    control=p[:,:2]
    points=[]
    for i,(x,y,r) in enumerate(p):
        a=control[i-1];v=control[i];b=control[(i+1)%len(control)]
        f=unit(v-a);g=unit(b-v)
        turn=math.atan2(f[0]*g[1]-f[1]*g[0],f@g)
        if abs(turn)<.02:continue
        factor=math.tan(.5*abs(turn))
        tangent=min(r*factor,.47*min(length(v-a),length(b-v)))
        radius=tangent/factor
        p0=v-tangent*f
        middle=p0-right(f)*math.copysign(radius,turn)
        z=p0-middle
        angle=math.atan2(z[1],z[0])
        t=np.linspace(angle,angle+turn,max(5,round(radius*abs(turn)/3.7)))
        points.extend(middle+radius*np.c_[np.cos(t),np.sin(t)])
    points=np.round(points+[points[0]],4)
    path=LineString(points)
    assert path.is_simple,'Course would need a separate grade crossing'
    return points

def build(code):
    target,l=layouts[code]
    pts=shape(l)
    print(code,'%.2f'%stations(pts)[-1])
    data=dict(credit='SimGT original circuit',centerline=pts.tolist(),pit=[],objects=[])
    (SRC/(code+'.json')).write_text(json.dumps(data,separators=(',',':')))
if __name__=='__main__':
    for key in (sys.argv[1:] or layouts):build(key)
