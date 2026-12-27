"""Separate connected OEM meshes for the 992, FD3S, FC3S and Type 1.
All tests run in the source's metric, nose-positive Blender space. They only
partition faces of the licensed assets. UV colours serve as labels on Type 1.
"""
from functools import lru_cache
import numpy as np

def islands(p,ix):
    # Group disconnected parts even across coincident split UV seams.
    from scipy.sparse.csgraph import connected_components
    from scipy.sparse import coo_matrix
    from scipy.ndimage import maximum,minimum
    positions,ids=np.unique(np.rint(p*100000).astype(np.int32),axis=0,return_inverse=True)
    root=ids.ravel()[ix]
    a=root.ravel();b=root[:,[1,2,0]].ravel()
    count,group=connected_components(coo_matrix((np.ones(len(a),bool),(a,b)),shape=(len(positions),)*2),directed=False)
    v=group[ids.ravel()]
    lo=np.column_stack([minimum(z,v,index=range(count)) for z in p.T])
    hi=np.column_stack([maximum(z,v,index=range(count)) for z in p.T])
    return v[ix[:,0]],lo,hi

@lru_cache(1)
def swatches():
    import io
    from PIL import Image
    from production import extract
    data=extract('Bug')[1]['Beetle_Mat'][-1]
    return np.asarray(Image.open(io.BytesIO(data)).convert('RGB'))

def assign(name,obj,key,g,islands):
    p,n,uv,ix,_=g
    centre=p[ix].mean(axis=1)
    x,y,z=centre.T
    ax=abs(x)
    labels=np.zeros(len(ix),np.int32)
    names=[('Shell','Trim')]
    def put(mask,material,part='Shell'):
        labels[mask]=len(names)
        names.append((part,material))
    if name=='Savanna':
        code=int(obj.split('_')[-1])
        if code==6:
            put(ax<.793,'Glass')
            put(ax>=.793,'SideMirror')
        elif code==8:
            put(y>0,'Indicator')
            put(y<0,'Strip')
        elif code==10:
            put(z>1.84,'Cluster')
            put((z<=1.84)&(ax>.57),'Indicator')
            put((z<=1.84)&(ax<=.57),'Back')
        elif code==16:put(slice(None),'Low','Lift')
        else:return None
    elif name=='Carrera':
        code=int(obj.split('_')[-1])
        idx,lo,hi=islands(p,ix)
        a,b=lo[idx],hi[idx]
        cx,cy,cz=((a+b)*.5).T
        ca=abs(cx)
        allf=slice(None)
        if code==4:put(allf,'Paint')
        elif code==6:return []
        elif code==8:
            put(cz>.35,'Paint')
            put((cy< -1.7)&(cz>.89),'Factory')
        elif code==10:put(allf,'Rubber','Wheels')
        elif code==12:
            put(allf,'Metal')
            wheeled=(ca>.58)&(abs(abs(cy)-1.27)<.325)&(b[:,2]<.693)
            put(wheeled,'Rim','Wheels')
            put(wheeled&(b[:,2]-a[:,2]>.32)&(b[:,2]-a[:,2]<.4)&(b[:,0]-a[:,0]<.07),'Disc','Wheels')
            put((cy>1.65)&(cz>.65),'Cup')
            # The 992's two tips are open, with continuous chrome inside
            # right up to the silencer in the source. Keep its rolled lip,
            # but stop lighting the bore as exposed, polished sheet metal.
            pipe=(ca>.45)&(ca<.48)&(cy< -1.89)&(cz<.435)&(b[:,2]-a[:,2]<.11)
            normal=n[ix].mean(1)
            inward=normal[:,0]*(x-cx)+normal[:,2]*(z-cz)
            put(pipe&((y> -2.054)|(inward<-.013)),'Bottom')
        elif code==14:
            put(cy<1.,'Metal','Steering')
            put(cy>=1.,'Decals@Carrera_0')
        elif code==16:
            put(allf,'Interior')
            put((cx<-.29)&(cy>.39)&(cz>.74),'Hand','Steering')
        elif code==18:
            put(cy<1.5,'Glass')
            put(cy>=1.5,'Low')
        elif code==20:
            put((cy<0)&(cz>.65),'Cluster')
            put((cy<0)&(cz>.92),'Strip')
            put((cy<0)&(cz<.65),'Reflector')
            put(cy>=0,'Cup')
        elif code==22:put(allf,'Bottom')
        elif code==24:
            put(ca>.4,'SideMirror')
            put(ca<=.4,'Mirror')
        elif code==26:
            put((ca<.72)&(abs(cy)<1.17),'Interior')
            put((ca>.725)&(abs(abs(cy)-1.27)<.255)&(b[:,2]<.5),'Caliper','Wheels')
            put((cy>1.6)&(cz>.61),'Cup')
            put((cy>1.9)&(cz>.37)&(cz<.41),'Position')
        elif code==28:put(allf,'FactoryBase')
        elif code==32:put(allf,'Glass')
        elif code!=30:raise ValueError((name,obj))
    elif name=='Bug':
        ids,low,high=islands(p,ix)
        mid=(low+high)*.5
        mx,my,mz=mid[ids].T
        delta=(high-low)[ids]
        ab=np.abs(mx)
        colours=swatches()
        u,v=(uv[ix].mean(1)%1).T
        tex=colours[np.int32((1-v)*(len(colours)-1)+.5),np.int32(u*(colours.shape[1]-1)+.5)]
        red,green,blue=tex.astype('i4').T
        # Retire the artwork on the reference UV map. Refinish the entire
        # hood and doors uniformly, including the printed circle and number.
        paint=(delta[:,2]>.925)|((ab>.47)&(delta[:,2]>.99))|((red>153)&(red-blue>8))
        put((~paint)&(red>99),'Metal')
        put(paint,'Paint')
        put(paint&(z<.357)&(red<112),'Bottom')
        put((z>.943)&(z<1.38)&(red<=91)&(red>=30)&(blue>=red-2),'Glass')
        put((z>.94)&(z<1.38)&(red<30),'Weatherstrip')
        put((ab>.63)&(mz>1.06)&(delta[:,1]<.03),'SideMirror')
        # Exclude the short, fixed wipers on the donor screen.
        blades=(ab<.53)&(my>.587)&(my<.735)&(mz>1.03)&(delta[:,2]<.11)
        put(blades,None)
        # The source has a second 28.4 mm diameter tube and a recessed
        # end plate. Preserve the polished rolled edge and the outer tube.
        pipe=(my< -1.68)&(ab<.2)&(mz<.34)&(delta[:,1]>.5)&(delta[:,2]<.09)
        bore=np.hypot(abs(p[ix][:,:,0])-.1719,p[ix][:,:,2]-.3081)
        put(pipe&(bore.max(1)<.0156),'Bottom')
        put((ax>.379)&(y>1.654)&(z>.522)&(red>215)&(green>213),'Low')
        put((ax>.46)&(y< -1.53)&(z>.481)&(red>214)&(blue>211),'Cluster')
        put((ax>.49)&(y>1.38)&(z>.812)&(red>215),'Indicator')
        wheel=(ab>.4)&(ab<.58)&(mz<.4)&(delta[:,2]>.61)&(delta[:,1]>.61)&(delta[:,1]<.71)
        # Keep the split on the actual 204 mm bead ring of the source.
        # A test on a face centre cuts adjacent triangle pairs in half.
        lip=np.hypot(p[ix][:,:,1]-my[:,None],p[ix][:,:,2]-mz[:,None]).max(axis=1)<.209
        put(wheel&(ax<.53),'Bottom')
        put(wheel&(ax>=.53)&lip,'Rim','Wheels')
        put(wheel&(ax>=.53)&~lip,'Rubber','Wheels')
    else:return None
    return [(names[i],labels==i) for i in np.unique(labels) if names[i][1] is not None]

