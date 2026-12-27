"""Koyo Bay, an original coastal motorsport park for the SimGT map.
Shared coordinates are metres east, north and up. The camera exports a
little extra sky and foreground for wide displays. Unity projects each icon
and any moving traffic with the same intrinsics.
"""
import os,sys,math,random,functools,json,time
from pathlib import Path
import numpy as np
import bpy
from mathutils import Vector,Matrix
from math import atan2,sin,cos,pi,sqrt
from scipy.interpolate import CubicSpline
import shapely as sh
from shapely import Polygon,LineString,Point
from geometry import (ROOT,SOURCE,Part,X,Y,Z,O,vec,tone,clamp,rgba,mix,reset,material,
                      letters,collection,norm,basis)
C=(X,Y,Z)
tau=2*pi
U=random.uniform
I=random.randint
P=random.choice
def yes(chance=.5):return random.random()<chance
Z0=4.5
def circle(t):return X*cos(t)+Y*sin(t)
def axes(t):
    a=circle(t)
    return a,Z.cross(a),Z
def spline(points,n=100,loop=False):
    p=np.array(points,float)
    if loop and np.any(abs(p[0]-p[-1])>1.e-4):p=np.vstack([p,p[0]])
    d=np.r_[0,np.cumsum(np.linalg.norm(np.diff(p,axis=0),axis=-1))]
    return CubicSpline(d,p,bc_type='periodic' if loop else 'natural')(np.linspace(0,d[-1],n,endpoint=not loop))
def loop(points,n=100):return spline(points,n,True)
def area(points):
    shape=Polygon(points).buffer(0.)
    return max(shape.geoms,key=lambda g:g.area) if hasattr(shape,'geoms') else shape
class Group:
    def __init__(self,name):
        self.name=name
        self.items={}
    def __call__(self,key='Enamel'):
        if key not in self.items:self.items[key]=Part(self.name+' • '+key,key,self.name)
        return self.items[key]
    def finish(self):
        for p in self.items.values():
            if p.v:p.bake()
        self.items.clear()
    def __enter__(self):return self
    def __exit__(self,*exc):
        if exc[0] is None:self.finish()

class Site:
    """Local drawing coordinates for buildings, lighting and furniture."""
    def __init__(self,g,p,t=0):
        self.g=g;self.origin=vec(p);self.angle=t
        self.x,self.y,self.z=axes(t)
    def __call__(self,x=0,y=0,h=0):return self.origin+self.x*x+self.y*y+Z*h
    def dirs(self,t):
        return axes(self.angle+t)
    def box(self,p,d,c,s='Enamel',t=0,bevel=0):
        if bevel:self.g(s).rounded(self(*p),d,bevel,c,self.dirs(t),3)
        else:self.g(s).box(self(*p),d,c,self.dirs(t))
    def mast(self,p,height,r,c,s='Enamel',r2=None,n=10):
        a=self(*p);self.g(s).cyl(a,a+Z*height,r,c,n,r2)
    def sign(self,text,p,w,h,c,s='Enamel',t=0):
        self.g(s).label(text,self(*p),self.dirs(t)[0]*w,Z*h,c,True)
    def bar(self,a,b,w,h,c,s='Enamel'):self.g(s).beam(self(*a),self(*b),w,h,c)
    def pipe(self,path,r,c,s='Enamel',n=7,ring=False):self.g(s).pipe([self(*p) for p in path],r,c,n,ring)
    def wall(self,pts,c,s='Enamel'):self.g(s).face([self(*p) for p in pts],c)
    def section(self,x,y,z=0,t=0):return Site(self.g,self(x,y,z),self.angle+t)

def poly(g,shape,h,c,s='Paving'):
    if shape.is_empty:return
    p=g(s)
    for piece in sh.constrained_delaunay_triangles(shape).geoms:
        p.face([(x,y,h) for x,y in list(piece.exterior.coords)[:3]],c,hint=Z)
def flange(g,shape,h0,h1,c,s='Paving'):
    for shape in getattr(shape,'geoms',[shape]):
        if shape.is_empty:continue
        for contour in [shape.exterior,*shape.interiors]:
            pts=list(contour.coords)
            for (x,y),(u,v) in zip(pts,pts[1:]):
                g(s).face([(x,y,h0),(u,v,h0),(u,v,h1),(x,y,h1)],c)
def pad(site,x,y,width,depth,h=.16,c=0xb3ad9b,s='Paving',r=3):
    p=np.array([site(x+i,y+j,0)[:2] for i,j in
                  [(-width/2,-depth/2),(width/2,-depth/2),(width/2,depth/2),(-width/2,depth/2)]])
    rect=Polygon(p).buffer(-r).buffer(r,quad_segs=5) if r else Polygon(p)
    o=site.origin.z
    poly(site.g,rect,h+o,c,s);flange(site.g,rect,o-.1,h+o,tone(c,.73),s)
    return rect
def strip(part,pts,w,c,shift=0,loop=False):
    v=np.asarray(pts)
    t=np.roll(v,-1,axis=0)-np.roll(v,1,axis=0)
    if not loop:t[0]=v[1]-v[0];t[-1]=v[-1]-v[-2]
    side=np.column_stack([t[:,1],-t[:,0],t[:,0]*0])
    side/=np.maximum(.001,np.linalg.norm(side,axis=1)[:,None])
    return part.grid([v+side*(shift+w*.5),v+side*(shift-w*.5)],c,loop=loop)

def stock(name,make):
    if name in bpy.data.meshes:return bpy.data.meshes[name]
    p=Part(name,'Foliage','Nursery')
    make(p)
    ob=p.bake();mesh=ob.data;mesh.use_fake_user=True
    bpy.data.objects.remove(ob,do_unlink=True)
    return mesh
def place(mesh,where,angle,scale,group):
    item=bpy.data.objects.new(mesh.name,mesh)
    item.location=where;item.scale=scale;item.rotation_euler[2]=angle
    collection(group).objects.link(item)
    return item

class Bay:
    def __init__(self):
        self.verges=[];self.land=[];self.blocked=[]
        self.traffic=[];self.pins={};self.piers=[];self.lamps=[]
    def occupy(self,shape,pad=0):
        self.blocked.append(shape.buffer(pad,quad_segs=3) if pad else shape)
    def pin(self,name,p):self.pins[name]=list(map(float,p))
    def route(self,n,p,loop=True):
        self.traffic.append(dict(name=n,pts=[list(map(float,v)) for v in p],loop=loop))
    def lamp(self,p,size=1):self.lamps.append([*map(float,p),float(size)])
    def export(self,filename):
        obj=dict(markers=[dict(id=key,point=x) for key,x in self.pins.items()],roads=[dict(r,pts=[dict(x=x,y=y,z=z) for x,y,z in r["pts"]]) for r in self.traffic],lights=self.lamps)
        filename.write_text(json.dumps(obj,separators=(',',':')),encoding='utf8')
def xyz(pts,z):
    return np.column_stack([pts,np.broadcast_to(z,len(pts))])
def angle_span(n):return np.arange(n)*(2*pi/n)

# Fixed centre crop. Calibration is shared by the landmarks and map projection.
EYE=(0.,-768.,248.)
PITCH=math.radians(18.75)
HALF=.70
MARGIN=1.16
def project(p):
    x,y,z=vec(p)-vec(EYE)
    d=y*cos(PITCH)-z*sin(PITCH)
    return (960+960*x/(d*HALF),540-960*(z*cos(PITCH)+y*sin(PITCH))/(d*HALF),d)
def configure_camera():
    scene=bpy.context.scene
    data=bpy.data.cameras.new('Overlook • 26 mm')
    ob=bpy.data.objects.new('Aerial survey',data);collection('Rig').objects.link(ob)
    ob.location=EYE;ob.rotation_euler=(pi*.5-PITCH,0,0)
    data.type='PERSP';data.sensor_width=36.;data.sensor_fit='HORIZONTAL'
    data.lens=18./(HALF*MARGIN)
    data.clip_start=4;data.clip_end=65000
    scene.camera=ob
    return ob

