"""Instanced trees and gardens for Koyo Bay. Editable Geometry Nodes."""
from baybase import *
from collections import defaultdict

def lobe(p,where,r,aspect,tint,n=7,m=6):
    # Separate lobes with layers of warm, lighter new growth.
    t=angle_span(n)
    z=np.linspace(-1.51,1.51,m+1)
    pts=[]
    center=vec(where)
    for i,a in enumerate(z):
        v=t+U(-.41,.41)
        row=[]
        for j in range(n):
            d=circle(v[j])*cos(a)+Z*(aspect*sin(a))
            row.append(center+d*(r*U(.73,1.28)))
        pts.append(row)
    p.grid(pts,lambda i,j:tone(tint,U(.78,1.21)*(.65+.48*i/m)),loop=True)
def deciduous(p,tint,near):
    p.cyl((0,0,0),(0,0,.725),.024,0x584539,7,.011)
    lobe(p,(0,0,.71),.264,1.15,tint,9,6)
    for j in range(17 if near else 6):
        angle=j*2.33
        f=(j+.91)/(17 if near else 6)
        d=circle(angle)*(.282*sqrt(1.-f*f)*U(.46,.98))
        z=.521+.401*f
        c=Z*z+d
        if j<8 and near:p.cyl((0,0,z*.59),c,.009,0x6b5845,5,.002)
        size=U(.103,.19) if near else U(.161,.20)
        lobe(p,c,size,U(.83,1.28),tone(tint,.866+.23*f),6,4)
        if near:
            for _ in range(3):
                v=circle(U(0,tau))*.8+Z*U(-.24,.89)
                lobe(p,c+v*size,size*.571,1.13,tone(tint,U(.87,1.14)),5,3)
def conifer(p,tint,near):
    p.cyl((0,0,0),(0,0,.91),.016,0x573b2f,6,.008)
    for i,a in enumerate(np.linspace(.18,.8,11 if near else 6)):
        d=(1.-a*.811)*.269
        n=17 if near else 9
        pts=[]
        theta=angle_span(n)+i*.373
        for h,r in [(.01,.1),(0.,1.),(.062,.805),(.216,.011)]:
            pts.append([Z*(a+h+U(-.021,.021))+circle(t)*U(.55,1.21)*r*d for t in theta])
        p.grid(pts,lambda j,k:tone(tint,(.633+.43*a+.076*j)*U(.82,1.17)),loop=True)
def palm(p,tint,near):
    stem=U(.75,.90)
    crown=(.048,0,stem)
    p.cyl((0,0,0),crown,.021,0x896f51,8,.012)
    p.oval(crown,C,(.086,.086,.17),0x887045,7,5)
    for j in range(19):
        a=j*2.38
        r=U(.21,.33)
        droop=(j/19)*.32
        l=U(.10,.19)
        side=circle(a+pi/2)
        for i in range(12):
            def frond(t):return vec(crown)+circle(a)*(t*r)+Z*(l*t+sin(t*2.87)*.114-droop*t*t)
            u=frond(i/12);v=frond((i+1)/12)
            width=.036*(1.-(i/11)**2)+.009
            for k in (-1,1):
                w=u+side*width*k-Z*.022+circle(a)*.036
                x=v+side*width*k-Z*U(.017,.032)+circle(a)*.026
                p.face([u,v,x,w],tone(tint,U(.83,1.13)))
def spread(mesh,points,bucket):
    """Keep one source mesh per cultivar, including in the saved .blend."""
    cloud=bpy.data.meshes.new(bucket+' • planting')
    data=np.array(points,np.float32)
    cloud.from_pydata(data[:,:3].tolist(),[],[])
    for name,attr in [('Scale',data[:,4:7]),('Direction',np.c_[data[:,3]*0,data[:,3]*0,data[:,3]])]:
        cloud.attributes.new(name,'FLOAT_VECTOR','POINT').data.foreach_set('vector',attr.ravel())
    ob=bpy.data.objects.new(bucket,cloud);collection('Orchards').objects.link(ob)
    proto=bpy.data.objects.new(mesh.name,mesh);collection('Nursery').objects.link(proto)
    proto.location=(0,0,-120)
    mod=ob.modifiers.new('Grove','NODES')
    ng=mod.node_group=bpy.data.node_groups.new('Plant • '+bucket,'GeometryNodeTree')
    ng.interface.new_socket(name='Geometry',in_out='INPUT',socket_type='NodeSocketGeometry')
    ng.interface.new_socket(name='Geometry',in_out='OUTPUT',socket_type='NodeSocketGeometry')
    def node(name,x,y):
        n=ng.nodes.new(name);n.location=(x,y);return n
    inp=node('NodeGroupInput',-440,330);out=node('NodeGroupOutput',300,330)
    ins=node('GeometryNodeInstanceOnPoints',54,310)
    info=node('GeometryNodeObjectInfo',-428,158)
    info.inputs['Object'].default_value=proto;info.transform_space='ORIGINAL'
    link=ng.links.new
    link(inp.outputs[0],ins.inputs['Points']);link(info.outputs['Geometry'],ins.inputs['Instance'])
    for name,sock,y in [('Direction','Rotation',-110),('Scale','Scale',-320)]:
        v=node('GeometryNodeInputNamedAttribute',-402,y)
        v.data_type='FLOAT_VECTOR';v.inputs['Name'].default_value=name
        link(v.outputs['Attribute'],ins.inputs[sock])
    link(ins.outputs['Instances'],out.inputs[0])
def build(bay):
    samples=defaultdict(list)
    rng=np.random.default_rng(224)
    def plant(x,y,z,h,kind=None,close=None):
        if x<-.794*(y+903) or x>.795*(y+903):return
        if close is None:close=y<99
        if kind is None:kind='Oak' if yes(.84) else 'Cedar'
        widths={'Oak':U(.8,1.26),'Cedar':U(.67,1.08),'Palm':.92}
        col=P([0x466e2c,0x698531,0x63872f,0x467133,0x389144,0x446734,0x5d872b]) if kind=='Oak' else 0x477536 if kind=='Palm' else P([0x2b5a3f,0x396635,0x365b3a])
        if yes(.045) and kind=='Oak':col=P([0xac7330,0xada932,0xd1ad4f,0xb45829])
        w=widths[kind]*h
        samples[(kind,col,close)].append((x,y,z,U(.0,tau),w,w*U(.791,1.039),h))
    blocked=sh.union_all(bay.blocked)
    sh.prepare(blocked)
    shore=sh.union_all([q[0] for q in bay.land]).buffer(-2.)
    sh.prepare(shore)
    for shape,density,z,name in bay.land:
        hull=shape.buffer(-4.1)
        sh.prepare(hull)
        x0,y0,x1,y1=hull.bounds
        # A broken glade pattern with some tightly clustered stands.
        n=int((x1-x0)*(y1-y0)*density/(79. if y0>90 else 56.))
        x=rng.uniform(x0,x1,n)
        y=rng.uniform(max(-571.,y0),min(1560.,y1),n)
        d=.473+.23*np.cos(.042*y+.019*x)+.183*np.cos(.027*y-.039*x)+.192*np.sin(.093*y+.11*x)
        d+=.102*(y>100)
        d*=np.where(y>766,.42,np.where(y>276,.61,1.))
        ok=sh.contains_xy(hull,x,y)&~sh.contains_xy(blocked,x,y)&(rng.random(n)<d)
        for x,y in zip(x[ok],y[ok]):
            h=U(5.2,13.68) if y<80 else U(8.,19.3) if y<425 else U(9.,24.)
            if abs(x)<325 and y<-300:h*=.822
            if y<126 and yes(.146):h=U(1.9,3.82)
            plant(x,y,z-.16,h)
    for x,y in bay.verges:
        if sh.contains_xy(shore,x,y) and not sh.contains_xy(blocked,x,y) and yes(.86):
            plant(x,y,Z0-.1,U(8.6,13.4),'Palm' if y<70 and x>-389 else 'Oak')
    for name,where in bay.pins.items():
        x,y,z=where
        if name not in ('Garage','Dealer','Works','Livery'):continue
        width={'Garage':61,'Dealer':66,'Works':49,'Livery':63}[name]
        angle={'Garage':.194,'Dealer':.137,'Works':-.28,'Livery':-.236}[name]
        for side in (-1,1):
            for offset in (-26,-11,5,21):
                q=Vector((x,y,0))+circle(angle)*width*side+circle(angle+pi/2)*offset
                if sh.contains_xy(shore,q.x,q.y) and not sh.contains_xy(blocked,q.x,q.y):plant(q.x,q.y,Z0,12.7,'Palm')
    for (kind,tint,near),points in samples.items():
        name='%s %06x %s'%(kind,tint,'Garden' if near else 'Cove')
        make={'Cedar':conifer,'Oak':deciduous,'Palm':palm}[kind]
        mesh=stock(name,lambda p:make(p,tint,near))
        spread(mesh,points,name)
    print('Instanced',sum(map(len,samples.values())),'trees in',len(samples),'orchards',flush=True)

