"""Mount the original SimGT title as actual geometry on the showroom signs."""
import re
from math import radians,tan
from pathlib import Path
from xml.etree import ElementTree
from mathutils import Vector
from mathutils.geometry import tessellate_polygon

def contours():
    title=Path(__file__).resolve().parents[1]/'Brand'/'Direction'/'Title.svg'
    group=ElementTree.parse(title).find('.//{*}g')
    for node in group:
        path=re.findall(r'[A-Z]|-?(?:\d+\.?\d*|\.\d+)',node.attrib['d'])
        it=iter(path)
        def point():
            return Vector((float(next(it)),float(next(it))))
        v=[]
        for command in it:
            if command in ('M','L'):v.append(point())
            elif command=='H':v.append(Vector((float(next(it)),v[-1].y)))
            elif command=='V':v.append(Vector((v[-1].x,float(next(it)))))
            elif command in ('C','Q'):
                a=v[-1];b=point();c=point();d=point() if command=='C' else None
                for j in range(1,8):
                    t=j/7;u=1-t
                    v.append(a*u**2+2*b*t*u+c*t**2 if d is None else
                        a*u**3+3*b*u*u*t+3*c*t*t*u+d*t**3)
            elif command!='Z':raise ValueError(command)
        if (v[0]-v[-1]).length<1e-4:v.pop()
        glyph=[Vector(((p.x+15+tan(radians(-8.5))*p.y-190)/380,(46-p.y)/380,0)) for p in v]
        yield glyph,tessellate_polygon([glyph]),'fill' in node.attrib

def wordmark(part,centre,axis,up,colour=0xf6f5ef):
    up=up.normalized()*axis.length
    for points,triangles,dot in contours():
        for triangle in triangles:
            part.face([centre+points[i].x*axis+points[i].y*up for i in triangle],
                      0xf33621 if dot else colour,hint=axis.cross(up))
