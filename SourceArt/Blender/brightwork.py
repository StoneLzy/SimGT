"""Working headlamp pods and coachwork details for the six production cars."""
from geometry import *

HINGE=Vector((0,1.512,.697))
OPEN=math.radians(31.)
def folding_lamps():
    # Model the pods in their deployed position. Convert to the closed rest
    # pose about the fixed transverse hinge shared with the original covers.
    glass=Part('Lift optic','PopLamp','Lamps',HINGE)
    seal=Part('Lift bezel','Trim','Lamps',HINGE)
    frame=Part('Lift reflectors','Metal','Lamps',HINGE)
    for side in [-1,1]:
        ax=norm(X+Y*(-side*.194))
        fwd=norm(Z.cross(ax)+Z*.039)
        up=ax.cross(fwd)
        axes=(ax,fwd,up)
        q=Vector((.591*side,1.773,.6718))
        # Opaque rear reflector and rounded rubber flange
        seal.rounded(q-fwd*.081,(.222,.171,.132),.019,0x1c1d21,axes,5)
        seal.rounded(q-fwd*.011,(.225,.033,.129),.011,0x252730,axes,4)
        seal.rounded(q,(.213,.024,.121),.01,0x0a0c0e,axes,4)
        frame.rounded(q+fwd*.008,(.197,.014,.109),.006,0x8c8c89,axes,4)
        glass.rounded(q+fwd*.011,(.189,.017,.102),.008,0xbfc7ce,axes,5)
        for s in [-1,1]:
            for t in [-1,1]:
                a=q+ax*(.102*s)+up*(.048*t)+fwd*.012
                frame.cyl(a,a+fwd*.0018,.0023,0x939397,9)
        # Thin triangular fillet below each curved lid edge
        for s in [-1,1]:
            da=.107*s
            front=q+ax*da
            path=[front-fwd*.005+up*.062,front-fwd*.113+up*.068,front-fwd*.214+up*.042,
                  front-fwd*.232-up*.055,front-fwd*.001-up*.068]
            seal.face(path,0x131519,hint=ax*s)
    # The rear outer corner of the FD housing stood through the curved
    # painted panel. Fit it to this exact cover in hinge space. Clamping
    # before the inverse rotation maintains clearance throughout the sweep.
    from mathutils.bvhtree import BVHTree
    cap=bpy.data.objects['Lift Paint'].data
    deployed=Matrix.Rotation(OPEN,3,'X')
    skin=BVHTree.FromPolygons([deployed@v.co+HINGE for v in cap.vertices],
                             [f.vertices[:] for f in cap.polygons],all_triangles=True)
    for i,v in enumerate(seal.v):
        p=vec(v).copy()
        roof=skin.ray_cast((p.x,p.y,1.3),-Z)[0]
        # The tapered rear edge of the lid is narrower than the shell.
        if roof:p.z=min(p.z,roof.z-.008)
        p.z=min(p.z,.685+(p.y-1.512)*.255)
        # Keep the bottom rim tucked behind the nose.
        if p.z<.616:
            p.z-=.018*clamp((.616-p.z)/.014)
        seal.v[i]=p
    inv=Matrix.Rotation(-OPEN,3,'X')
    for part in (glass,seal,frame):
        part.v=[inv@(vec(p)-HINGE) for p in part.v]
        part.bake()
    # A light-tight recess inside the swept cut-out.
    tub=Part('Headlight pockets','Interior','Lamps')
    for side in [-1,1]:
        tub.rounded((side*.594,1.678,.490),(.276,.318,.062),.028,0x101216,steps=3)
    tub.bake()

def front_plate():
    plate=Part('Front registration','Trim','Brightwork')
    q=Vector((0,2.059,.465))
    plate.rounded(q,(.359,.007,.158),.003,0x191a1b)
    plate.rounded(q+Y*.0037,(.343,.003,.147),.0014,0xe1decf)
    plate.label('SIM GT',q+Y*.0055,-X*.254,Z*.079,0x242328,True)
    for s in [-1,1]:
        p=q+X*(s*.115)+Z*.056
        plate.cyl(p,p+Y*.0069,.0041,0x616669,12)
    plate.bake()

def details(name):
    if name=='FD':
        folding_lamps();front_plate()
