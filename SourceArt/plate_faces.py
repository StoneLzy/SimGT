"""Separate original dealer tags that share a mesh with paint or badges.

An original vehicle can keep its own tag. The replacement panel and its
original must not both draw. Partition connected islands at export rather
than adding a fragment shader branch to every car. Preserve fitted LODs.
"""
from pathlib import Path
import struct
import numpy as np
from scipy.sparse import coo_matrix
from scipy.sparse.csgraph import connected_components

targets={'Civic':b'Wrap@Civic_0','Fit':b'Wrap@Fit_0','E36':b'Decals@E36_2','Kenmeri':b'Decals@Kenmeri_19'}

def islands(model,points,triangles):
    # Quantise only to match UV split vertices; original positions survive.
    _,inv=np.unique(np.rint(points*5000).astype('i4'),axis=0,return_inverse=True)
    faces=inv.ravel()[triangles]
    i=faces.ravel();j=np.roll(faces,1,axis=1).ravel()
    count=int(inv.max())+1
    _,group=connected_components(coo_matrix((np.ones(len(i),bool),(i,j)),shape=(count,count)),directed=False)
    labels=group[faces[:,0]]
    # Measured island centres, not the final player tag offsets.
    anchors={
        'Civic':[(1,409,2178,404),(1,768,-1879,404)],
        'E36':[(-538,327,1989,260),(5,750,-2196,266)],
        'Kenmeri':[(0,409,-2270,347)],
        'Fit':[(-4,870,-1699,378)]}
    lo,hi=points[triangles].min(1),points[triangles].max(1)
    selected=[]
    for x,y,z,width in anchors[model]:
        centre=np.array([x,y,z])*.001
        close=(np.abs((lo+hi)*.5-centre)<[.225,.120,.078]).all(1)
        matches=[]
        for label in np.unique(labels[close]):
            use=labels==label
            a,b=lo[use].min(0),hi[use].max(0)
            if np.linalg.norm((a+b)*.5-centre)<.013 and abs(b[0]-a[0]-width*.001)<.013:matches.append(label)
        if len(matches)!=1:raise ValueError((model,'Check donor plate at',centre,matches))
        selected.extend(matches)
    return np.isin(labels,selected)

def separate(model,parts):
    if model not in targets or any(label==b'Original plate' for label,*_ in parts):return parts
    index,=[i for i,(ob,m,*_) in enumerate(parts) if m==targets[model] and ob.startswith(b'Shell ')]
    label,mat,org,v,ix=parts[index]
    tri=ix.reshape(-1,3)
    mask=islands(model,v['p']+np.array(org,np.float32),tri)
    def part(name,keep):
        ids,remap=np.unique(tri[keep],return_inverse=True)
        return name,mat,org,v[ids],np.asarray(remap.ravel(),'<u4')
    result=list(parts)
    result[index]=part(label,~mask)
    result.append(part(b'Original plate',mask))
    assert 0<mask.sum()<len(tri) and sum(len(p[-1]) for p in parts)==sum(len(p[-1]) for p in result)
    return result

def write(path,parts,previous=None):
    if previous:
        from coach_layers import write_part
    with path.open('wb') as f:
        f.write(struct.pack('<4si',b'SGD1' if previous else b'SGM3',len(parts)))
        for i,(ob,mat,org,v,ix) in enumerate(parts):
            for value in (ob,mat):f.write(struct.pack('<H',len(value))+value)
            f.write(struct.pack('<fff',*org))
            if not previous:
                f.write(struct.pack('<ii',len(v),len(ix)//3))
                f.write(v.tobytes());f.write(ix.tobytes())
            else:
                assert previous[i][:3]==(ob,mat,org)
                if np.array_equal(previous[i][4],ix) and np.array_equal(previous[i][3],v):
                    f.write(struct.pack('<ii',0,0))
                else:write_part(f,v,ix)

def export(model,folder):
    from detail import load
    parts=list(load(model,folder))
    write(folder/(model+'.sgmesh'),separate(model,parts))

if __name__=='__main__':
    import argparse
    import detail
    parser=argparse.ArgumentParser()
    parser.add_argument('--out',type=Path,required=True)
    args=parser.parse_args();args.out.mkdir(parents=True,exist_ok=True)
    for model in targets:
        previous=None
        for band in ('',*detail.levels):
            parts=separate(model,list(detail.load(model+band)))
            print(model,band,len(parts[-1][4])//3)
            write(args.out/(model+band+'.sgmesh'),parts,previous)
            previous=parts
