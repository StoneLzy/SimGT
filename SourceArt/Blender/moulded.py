"""Separate the clear exterior and the fluted return of sealed-beam lenses.

Both donors include a single bulb/glass surface. Preserve its atlas and every
mounting point. Fit the polished outer skin to measured points on the actual
face, then move the optical carrier in by the glass thickness.
"""
import numpy as np

def sealed(body,name):
    low=body['Shell','Low' if name=='AZ1' else 'Low@Z240_0']
    for sign in (-1,1):
        p=np.vstack([v[v[:,0]*sign>0] for v,*_ in low])
        if not len(p):raise ValueError('Empty sealed beam')
        vertices=np.unique(p.astype(float),axis=0)
        centre=(vertices.min(0)+vertices.max(0))*.5
        radii=np.ptp(vertices[:,[0,2]],axis=0)*.5
        assert radii.min()>.067
        local=(vertices[:,[0,2]]-centre[[0,2]])/radii
        # Sample only the outer surface. The AZ-1 has a flat lower return
        # and lateral section on the same glass piece.
        outer=vertices[:,1]>vertices[:,1].max()-.0145
        a,b=local[outer].T
        z=vertices[outer,1]
        coeff=np.linalg.lstsq(np.c_[a,b,a*b,a*a,b*b,np.ones(len(z))],z,rcond=None)[0]
        slopes=coeff[:5]
        angles=np.arange(32)*(np.pi/16)
        scale=np.array([.27,.53,.79,.97,1.])[:,None]
        x=np.r_[0,(scale*np.cos(angles)).ravel()]
        y=np.r_[0,(scale*np.sin(angles)).ravel()]
        height=np.c_[x,y,x*y,x*x,y*y,np.ones(len(x))]@coeff
        px,py=centre[[0,2]]
        rx,ry=radii
        coords=np.c_[px+rx*x,height+.0006,py+ry*y]
        normals=np.c_[-(slopes[0]+slopes[2]*y+2*x*slopes[3])/rx,
                       np.ones(len(x)),-(slopes[1]+slopes[2]*x+2*y*slopes[4])/ry]
        normals/=np.linalg.norm(normals,axis=1,keepdims=True)
        idx=np.arange(32)
        nxt=(idx+1)%32
        faces=[np.c_[idx*0,1+nxt,1+idx]]
        for row in range(len(scale)-1):
            first=1+32*row
            i,j=first+idx,first+nxt
            faces += [np.c_[i,j,j+32],np.c_[i,j+32,i+32]]
        colours=np.tile([.816,.854,.887,1.],(len(x),1))
        body['Shell','Clear'].append((coords.astype('f'),normals.astype('f'),np.zeros((len(x),2),'f'),
                                       np.vstack(faces).astype('i'),colours.astype('f')))
        print('cover',name,sign,'r',radii,'centre',centre,'Y',height[0], 'outer error',
           np.percentile(z-(np.c_[a,b,a*b,a*a,b*b,np.ones(len(z))]@coeff),[0,25,50,95,99,100])*1000)
    for p,*_ in low:p[:,1]-=.0027
