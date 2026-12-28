"""SLS metric import for the local, author-tagged 2010 GLB.
Preserve its component geometry, UVs and trim while separating moving parts.
The component numbers are specific to the SHA-256 below.
"""
import hashlib,io,json,struct
from pathlib import Path
from collections import defaultdict
import bpy
import numpy as np
from PIL import Image
from geometry import reset,rgba
from mathutils import Vector
from roadparts import islands
from instruments import dial as make_dial
import production as P

fingerprint='9a066c0b7f794daf3e8d795f30c663ef6caf13fb028288b10975cf3233758077'

def dial(m,g,p,r,col,kind,*args):
    # The original twin instrument barrels sit well either side of the display.
    if kind=="Speed":args=(360,12,*args[2:])
    make_dial(m,g,Vector((-.51981 if kind=='Speed' else -.32974,.074,.805)),.0425,col,kind,*args)

# Centre boss, paddles, switchgear, leather, stitching and inserts. The
# column surround, cowl and indicator stalks stay in the fixed interior.
wheel={17:[14,26,15,22,24],18:[19,33,8,9,35],19:[26,28],20:[0,1],
       21:[22,23],22:[18,20,23],23:[64,47,45,49,62,65,48,58,66,46,59,63,50],24:list(range(12))}
cabin={17:('Badges',21),18:('Metal',22),19:('Badges',23),20:('Hand',None,0x282930),
       21:('Metal',None,0xb5b6b7),22:('Interior',25),23:('Interior',None,0x292a2d),
       24:('Interior',12),25:('Interior',12),26:('Interior',None,0x424449),27:('Interior',12),
       28:('Interior',None,0x353638),29:('Interior',30),31:('Interior',12),
       32:('Interior',None,0x1a1b1d),33:('Metal',None,0x767778),34:('Interior',None,0x313237),
       35:('Interior',None,0x252526),36:('Interior',None,0xd5d5da),37:('Interior',None,0x981f18),
       38:('Interior',None,0x9d8359),39:('Interior',None,0x1d1e23),40:('Metal',None,0x99999b),
       41:('Interior',None,0x303234)}

def read(file,texture_dir):
    from assembly import subset,tints,cars
    s=Path(file).read_bytes()
    assert hashlib.sha256(s).hexdigest()==fingerprint
    length=struct.unpack_from('<I',s,12)[0]
    model=json.loads(s[20:20+length]);offset=28+length
    names={d['name']:i for i,d in enumerate(model['materials'])}
    def blob(tex):
        image=model['images'][model['textures'][tex]['source']]
        v=model['bufferViews'][image['bufferView']];k=offset+v.get('byteOffset',0)
        return s[k:k+v['byteLength']],'.png' if image['mimeType']=='image/png' else '.jpg'
    texture_dir=Path(texture_dir);texture_dir.mkdir(exist_ok=True,parents=True)
    reset()
    bpy.ops.import_scene.gltf(filepath=str(file),import_pack_images=True,merge_vertices=False)
    body=defaultdict(list);rolling=[]
    for ob in list(bpy.context.scene.objects):
        if ob.type!='MESH':continue
        i=names[ob.data.materials[0].name]
        # Skip only duplicate motion, inner glass, stacked gauge screen and
        # collision damage overlays. The game supplies its own double-sided panes.
        if i in (3,4,30,43,48):continue
        p,n,u,f=P.geometry(ob);p*=(-1,-1,1);n*=(-1,-1,1)
        g,lo,hi=islands(p,f)
        x,y,z=((hi+lo)/2).T
        all_faces=np.ones(len(f),bool)
        def emit(mask,material,texture=None,tint=None,part='Shell'):
            if not np.any(mask):return
            if texture is not None:
                b,ext=blob(texture);key='SLS_'+str(texture)
                path=texture_dir/(key+ext)
                if not path.exists() or path.read_bytes()!=b:path.write_bytes(b)
                material+='@'+key
            c=np.tile(np.asarray(rgba(tint if tint is not None else tints.get(material,0xffffff)),np.float32)/255,(len(p),1))
            sub=subset((p,n,u,f,c),mask)
            if part=='Wheels':rolling.append((material,sub))
            else:body[part,material].append(sub)
        if i==0:
            exhaust=np.isin(g,[35,50])
            emit(exhaust,'Exhaust',None,0xbcbfc3)
            emit(~exhaust,'Metal')
        elif i==1:emit(all_faces,'Rim',None,0xbabcc0,'Wheels')
        elif i==2:
            rolling_mark=((abs(x)>.89)&(abs(y)>1.))[g]
            emit(rolling_mark,'Badges',3,part='Wheels');emit(~rolling_mark,'Badges',3)
        elif i==5:emit(all_faces,'Rubber',7,part='Wheels')
        elif i==6:
            # Remove the authored parked arms, blades and clips in favour of
            # both articulated rain wipers. Keep cowl and fixed sockets.
            emit(~np.isin(g,[11,15,18,24,25,27]),'Trim')
        elif i==7:emit(all_faces,'Paint',None,cars['SLS'].colour)
        elif i==8:emit(all_faces,'Trim',10)
        elif i==9:emit(all_faces,'Trim',11)
        elif i==10:emit(all_faces,'Interior',12)
        elif i==11:emit(all_faces,'Metal',None,0xc4c6c9)
        elif i==12:emit(all_faces,'Trim',15)
        elif i==13:
            # Restrict running/brake and reverse illumination to the authored
            # red guide and clear reverse chambers, using original atlas UVs.
            q=u[f].mean(1)%1
            main=np.isin(g,[0,3])
            reverse=main&(q[:,0]>.768)&(q[:,1]>.45)&(q[:,1]<.758)
            pixels=np.asarray(Image.open(io.BytesIO(blob(16)[0])).convert('RGB'))
            h,w=pixels.shape[:2];red,green,_=pixels[((1-q[:,1])*h).astype(int)%h,(q[:,0]*w).astype(int)%w].T
            stop=main&~reverse&(red>green*1.4)&(red>48)
            emit(g==1,'Strip');emit(stop,'Stop');emit(reverse,'Back')
            emit((g!=1)&~stop&~reverse,'Trim',16)
        elif i==14:emit(all_faces,'Disc',part='Wheels')
        elif i==15:emit(all_faces,'Trim') # blank backing for the game's dynamic plate
        elif i==16:emit(all_faces,'Caliper',20,part='Wheels')
        elif i in cabin:
            movable=np.isin(g,wheel.get(i,()))
            emit(~movable,*cabin[i])
            if np.any(movable):
                a=.04078;R=np.array([[np.cos(a),np.sin(a),0],[-np.sin(a),np.cos(a),0],[0,0,1]])
                pivot=[-.42934,-.1178,.769]
                p=(p-pivot)@R+pivot;n=n@R
                emit(movable,*cabin[i],part='Steering')
        elif i==42:
            for j in np.unique(g):
                q=np.unique(f[g==j]);v=p[q][:,[0,2]]
                u[q]=(v-v.min(0))/np.maximum(np.ptp(v,axis=0),.001)
            emit(g==1,'Mirror');emit(g!=1,'SideMirror')
        elif i==44:
            projector=np.isin(g,[10,18])
            position=np.bincount(g)[g]==4
            emit(projector,'Low');emit(position,'Position')
            emit(~projector&~position,'Trim',41)
        elif i==45:emit(all_faces,'Badges',42)
        elif i==46:emit(all_faces,'Clear')
        elif i==47:emit(all_faces,'Glass')
        else:raise ValueError(i)
    reset();return body,rolling

def fit_aero(st):
    # Match the removable workshop carbon parts to this bumper's actual
    # return and undertray. The standard straight bar leaves a visible gap
    # on the SLS nose. Keep the original sheet metal and factory vents.
    from geometry import Part
    carbon=0x28292d
    skirt=st.aero=Part('Splitter','Carbon','Kits')
    edge=[(0,2.219),(.084,2.209),(.195,2.184),(.33,2.151),(.424,2.124),
          (.49,2.094),(.556,2.082),(.61,2.066),(.68,2.028),(.736,1.982),
          (.76,1.961),(.793,1.914),(.81,1.882),(.829,1.835),(.85,1.772),(.863,1.716)]
    edge=[(-x,y) for x,y in edge[:0:-1]]+edge
    rows=[]
    for i,(x,y) in enumerate(edge):
        dx,dy=np.subtract(edge[min(i+1,len(edge)-1)],edge[max(i-1,0)])
        outward=np.array([-dy,dx])/np.hypot(dx,dy)
        k=abs(x)/.863
        # Flush upper return under the bumper with a rounded, raked lip.
        rows.append([(x+outward[0]*s,y+outward[1]*s,h+.011*k**4) for s,h in
                     ((-.105,.165),(-.015,.164),(.005,.146),(.056,.135),
                      (.064,.13),(.061,.119),(.045,.116),(-.105,.119))])
    skirt.grid(rows,carbon,flip=True,loop=True)
    for row,sign in ((rows[0],-1),(rows[-1],1)):
        skirt.face(row,carbon,hint=(sign,0,0))
    for side in (-1,1):
        rows=[]
        for y in (-.935,-.89,-.752,-.55,-.24,.25,.547,.786,.9,.932):
            k=(abs(y)/.935)**5
            rows.append([(side*(x-.009*k),y,z+.012*k) for x,z in
                         ((.839,.17),(.871,.169),(.907,.147),(.937,.145),
                          (.945,.139),(.942,.125),(.93,.121),(.839,.124))])
        skirt.grid(rows,carbon,flip=side<0,loop=True)
        for row,sign in ((rows[0],-1),(rows[-1],1)):
            skirt.face(row,carbon,hint=(0,sign,0))
