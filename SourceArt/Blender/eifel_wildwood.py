"""Near-field canopies in Blender. The denser edge is tied to the survey,
not to the car or to the camera. Tree silhouettes stay fixed in replays.
"""
from math import cos,sin
from random import Random
from geometry import Vector,Z,norm,tone
from woodland import wood,branch

def specimen(i,trunk,leaves,base,h,colour,spruce,roadGap):
    """Eight bowed sprays around a five-sided stem. Keep real forks near
    the road, with the same twig UV convention as the high detail oak.
    Roots sink through the sloped bank so the trunk never floats on a cut.
    """
    r=Random(2939+int(i)*7717)
    u=r.uniform
    phase=u(0,6.283)
    lean=Vector((cos(phase),sin(phase),0))*h*u(.009,.043 if spruce else .073)
    radius=h*u(.011,.019)
    # Clip the physical spread on the inside of narrow mountain passes.
    spread=min(.83*roadGap/h+.09,u(.265,.338) if spruce else u(.354,.453))
    colour=tone(colour,u(.96,1.08))
    bark=r.choice((0x5a5146,0x6c6558,0x706253,0x4c473f,0x797164))
    fork=h*(u(.15,.24) if spruce else u(.245,.334))
    node=base+Z*fork+lean*.24
    heart=base+Z*h*.539+lean*.7
    peak=base+Z*h*.705+lean
    wood(trunk,[base-Z*1.32,node,heart,peak],[1.37*radius,radius,.62*radius,.11*radius],bark,5,r)
    # A staggered whorl follows the rising stem. Alternate leaf spreads
    # show the upper faces in an aerial and the undersides in a chase shot.
    ax=u(.92,1.07)
    for k in range(8):
        a=phase+2.39996323*k+u(-.24,.24)
        v=Vector((cos(a)*ax,sin(a)/ax,0))
        if k<3:
            start=node.lerp(heart,u(.02,.24))
            elbow=start+v*h*spread*u(.24,.41)+Z*h*u(.04,.11)
            wood(trunk,[start,elbow],[radius*u(.44,.67),radius*.21],bark,3,r)
            up=u(.37,.61) if spruce else u(.49,.78)
            size=h*u(.34,.42)
            roll=u(.61,1.21)
        elif k<6:
            elbow=node.lerp(heart,u(.62,.91))
            up=u(.64,.98) if spruce else u(.74,1.23)
            size=h*u(.4,.50)
            roll=u(-.4,.43)
        else:
            elbow=heart.lerp(peak,u(.25,.54))
            up=u(1.34,2.07)
            size=h*u(.388,.474)
            roll=u(-.75,.07)
        stem=norm(v*(spread/.385)+Z*up)
        roll=roll if k%2 else -roll
        tint=tone(colour,u(.873,.998)+k*.021)
        branch(leaves,elbow,elbow+stem,roll,size,tint,True,r,True)
