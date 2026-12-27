"""Independent Lambertian checks for the offline circuit irradiance bake.

A matte floor under a completely open dome has exactly rho times the
incident radiance. A pair of opposed luminous plates also has a closed
form at each path length. Check both RGB and the sign of each direction.
"""
import sys
from pathlib import Path
import numpy as np
sys.path.insert(0,str(Path(__file__).resolve().parents[1]/'SourceArt'/'Blender'))
from indirect import Bounce, rtcore_scene, TriangleMesh, directions, factors, samples

RHO=np.float32([[.44,.23,.09],[.12,.27,.38]])
GLOW=np.float32([[.087,.031,.027],[.064,.147,.231]])


def chamber(closed):
    nodes=2 if closed else 1
    source=Bounce.__new__(Bounce)
    source.scene=rtcore_scene.EmbreeScene()
    # Extends beyond the ray distance, and has distinct plate normals.
    triangles=[];normals=[]
    for j in range(nodes):
        y=j*.8
        p=[[-400,y,-400],[400,y,-400],[400,y,400],[-400,y,400]]
        triangles.extend([[p[0],p[1],p[2]],[p[0],p[2],p[3]]])
        normals.extend([[0,1-2*j,0]]*2)
    source.geometry=TriangleMesh(source.scene,np.float32(triangles))
    source.normal=np.float32(normals)
    source.reflectance=RHO[:nodes].repeat(2,axis=0)
    source.window=GLOW[:nodes].repeat(2,axis=0)
    source.fixed=source.window[:,::-1].copy()
    source.lighting=lambda p,*args:(np.zeros_like(p),np.zeros_like(p))
    source.sun=np.float32([[0.,1.,0.],[.6,.8,0.],[0.,.6,.8],[-.8,.6,0.]])
    source.rays=0
    return source


def test():
    assert np.abs(np.sum(factors,axis=0)-1.).max()<1e-5
    points=np.random.default_rng(139).uniform(-.27,.27,(64,3)).astype('f')
    # The shallowest primary ray has vertical component 1/256.
    # Keep both plates inside the 182 m distance bound on those rays.
    points[:,1]=.4+.18*points[:,1]
    for closed in (False,True):
        source=chamber(closed)
        before=0.
        for depth in (1,2,3):
            tally=np.zeros((depth,7),'d')
            values,sky=source.trace(points,np.random.default_rng(4158),depth,tally)
            assert np.isfinite(values).all() and (values>=0).all()
            assert (values>=before-3e-6).all()
            before=values
            if not closed:
                assert np.allclose(sky[:,2],1.,atol=.0001)
                assert np.allclose(values[:,3,0],RHO[0],atol=.0001)
                assert np.allclose(values[:,3,1:5],source.sun[:,1,None]*RHO[0],atol=.0001)
                assert np.max(values[:,2])<.0001
                assert np.allclose(values[:,3,5],GLOW[0],atol=.0001)
            else:
                # Only rays almost tangent to a plate ever reach the finite
                # trace limit. Average over 64 independent probe rotations.
                assert np.max(sky)<.0001
                assert np.max(values[:,:,1:5])<.0001
                assert values[:,:,0].mean()<.0002
                for plane,side in [(0,3),(1,2)]:
                    for channel,emit in [(5,GLOW),(6,GLOW[:,::-1])]:
                        expected=np.zeros(3)
                        throughput=np.ones(3)
                        for hop in range(depth):
                            index=(plane+hop)%2
                            expected+=throughput*emit[index]
                            throughput*=RHO[index]
                        actual=values[:,side,channel].mean(0)
                        assert np.allclose(actual,expected,rtol=.002,atol=.00002),(depth,plane,actual,expected)
            print('closed' if closed else 'open',depth,'plate radiance',values[:,3,5].mean(0).round(6),
                  'up sky',round(float(sky[:,2].mean()),6),'floor tint',values[:,3,0].mean(0).round(6))
    print('Validated',samples,'primary directions on',len(points),'probes at three depths.')


if __name__=='__main__':test()
