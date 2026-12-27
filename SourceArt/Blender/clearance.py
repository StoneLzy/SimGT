"""Physical inspection of the vehicle corridor using Blender's triangle BVH."""
from geometry import *
from mathutils.bvhtree import BVHTree
import collections
def clearance(w,ds,where):
    # A slightly oversize road car swept along the fast and service lanes.
    s=np.arange(w.entry,w.exit,.5) if where!='racing' else np.arange(0,w.n,.55)
    if where=='racing':d=np.interp(s,w.s,w.line,period=w.n)
    else:d=w.apron(s,ds)
    from europe import service_position
    p=w.pos(s,d) if where=='racing' else service_position(w,s,d)
    f=np.gradient(p,axis=0);f=f/np.maximum(np.linalg.norm(f,axis=1)[:,None],.0001)
    bank=np.interp(s,w.s,w.bank,period=w.n)
    if w.code=='DY':bank*=np.clip(1+(d+np.interp(s,w.s,w.w,period=w.n))/1.24,0,1)
    r=np.stack([f[:,1],-f[:,0],-bank],axis=1)
    pts=np.stack([p+r*a+np.array([0,0,h]) for a,h in [(-1.051,.105),(1.051,.105),(1.051,1.441),(-1.051,1.441)]],axis=1)
    faces=[(j*4+k,j*4+(k+1)%4,(j+1)*4+(k+1)%4,(j+1)*4+k) for j in range(len(p)-1) for k in range(4)]
    target=BVHTree.FromPolygons(pts.reshape(-1,3),faces)
    return s,target
def inspect(w,obstacles=None):
    paths=[('racing',*clearance(w,None,'racing')),('fast',*clearance(w,None,'fast'))]
    for slot in range(8):
        d=w.stall(slot)
        paths.append(('pit'+str(slot),*clearance(w,d,'service')))
    findings={}
    for ob in bpy.context.scene.objects if obstacles is None else obstacles:
        if ob.type!='MESH' or ob.get('surface','') not in ['World','Window','Safety','Mesh','Crowd','Wood','Paddock','Field','Concrete','LampGlass','Flag']:continue
        if any(q in ob.name for q in ['Runoff turf','Apron','Gravel trap']):continue
        me=ob.data
        ix=np.empty((len(me.loop_triangles),3),np.int32);me.loop_triangles.foreach_get('vertices',ix.ravel())
        v=np.empty((len(me.vertices),3),np.float32);me.vertices.foreach_get('co',v.ravel())
        if not len(ix):continue
        v+=np.asarray(ob.location,dtype=np.float32)
        obstacle=BVHTree.FromPolygons(v,ix,all_triangles=True)
        for lane,s,target in paths:
            hits=target.overlap(obstacle)
            if hits:
                path=lane if lane=='racing' else 'pits'
                issue=findings.setdefault((ob.name,path),set())
                issue.update(int(round(s[a//4])) for a,b in hits)
    for key,stations in findings.items():
        vals=sorted(stations)
        spans=np.split(vals,np.where(np.diff(vals)>2)[0]+1)
        print('CHECK',w.code,key,' '.join('%d..%d'%(a[0],a[-1]) for a in spans),flush=True)
    print('Sweep',w.code,'tested',len(paths),'corridors,',len(findings),'objects with possible interference',flush=True)
    return findings
if __name__=='__main__':
    from weekend import Venue
    for code in (sys.argv[1:] or ['TC','LS']):
        w=Venue(code)
        bpy.ops.wm.open_mainfile(filepath=str(SOURCE/(w.name+'.blend')))
        inspect(w)
