"""Independent colourimetric check of the illuminant probes in SimGT.
Run .work/py Tests/WhiteReference.py .work/QA282/palette1600
"""
import sys
from pathlib import Path
import numpy as np

# All matrices constructed from primaries and white coordinates, independent
# of the fused forward and inverse sensor matrices in the Metal shader.
D65=np.array([.3127,.329,.3583])/.329
D50=np.array([.3457,.3585,.2958])/.3585
R=np.array([[.64,.3,.15],[.33,.6,.06],[.03,.1,.79]])
Y=R@np.diag(np.linalg.solve(R,D65))
B=np.array([[.8951,.2664,-.1614],[-.7502,1.7135,.0367],[.0389,-.0685,1.0296]])
colours=np.array([[.52,.44,.39],[.036,.2,.64],[.64,.043,.021],[15.5,.012,.009]])


def uv(q):
    return q[:2]*[4.,9.]/np.dot(q,[1.,15.,3.])


def check(path):
    values=np.loadtxt(path/'white.csv',delimiter=',',skiprows=1).reshape(-1,5,12)
    assert len(values)==175 and np.isfinite(values).all()
    assert (values[:,:,-3:]>=0).all()
    assert np.max(np.abs(values[-6:-3,:,6:8]))<.000001
    daylight=uv(D50)-uv(D65);daylight/=np.linalg.norm(daylight)
    axes=np.column_stack((daylight,np.array([-daylight[1],daylight[0]])))
    error=np.zeros(4)
    for item in values:
        key=item[0,1:4]
        gain=np.exp2(np.clip(np.log2(key[1]/key),-.151,.159))
        lighting=Y@(1/gain)
        transform=np.linalg.inv(B)@np.diag((B@D65)/(B@lighting))@B
        expected=(np.linalg.inv(Y)@transform@Y@colours.T).T
        region=np.clip(expected.min(1)/expected.max(1)/.051,0,1)
        factor=region*region*(3-2*region)
        expected=expected*factor[:,None]+(colours*gain)*(1-factor[:,None])
        temp=(uv(Y@key)-uv(D65))@axes*16
        neutral=np.ptp(item[0,-3:]) if item[0,0]<169 else 0
        residual=np.abs(expected-item[1:,-3:])
        error=np.maximum(error,[neutral,np.max(abs(temp-item[0,4:6])),residual[:3].max(),residual[3].max()])
    assert np.all(error<[3e-5,2e-5,3e-5,3e-4]),error
    print("illumination",len(values),"max neutral spread, UV reading (x16), surface RGB, lamp RGB",*(f"{x:.8f}" for x in error))
    print("D65 point",values[84,0,4:8],"rejected RGB primaries",np.max(np.abs(values[-6:-3,:,6:8])))


if __name__=='__main__':check(Path(sys.argv[1]))
