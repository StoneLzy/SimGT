"""Roadside trees in metres. Forks, tapered trunks and curved leaf clusters.
Tsukuba has taller field trees, Monterey has low spreading oak crowns. Closed
forms in the distance use the old orthographic whole-tree render from grove.py.
"""
from geometry import *
from random import Random

def wood(m,path,radii,tint,sides,random,fluted=False):
    # Transport a frame along each tapered limb, varying the silhouette and
    # carrying bark UV in metres. Displace the lower buttress of old trunks.
    u=random.uniform
    phase=u(-3.,3.)
    lateral=None
    pts=[];v=[phase];scale=[]
    for k,p in enumerate(path):
        if k:v.append(v[-1]+(p-path[k-1]).length)
        axis=norm(path[min(k+1,len(path)-1)]-path[max(k-1,0)])
        lateral=basis(axis)[0] if lateral is None else norm(lateral-axis*lateral.dot(axis))
        vertical=axis.cross(lateral)
        group=[];shade=[]
        for j in range(sides):
            angle=2*pi*j/sides+.08*sin(phase+k)
            r=radii[k]
            fissure=cos(4*angle+phase+sin(k*.54)*.45)
            if fluted:r*=1+(.061+.193*max(0,1-.55*k))*fissure
            group.append(p+(lateral*cos(angle)+vertical*sin(angle))*r)
            shade.append(max(.33,(.84+.137*fissure)*(.63+.37*min(1,k)) if fluted else .965))
        pts.append(group);scale.append(shade)
    m.grid(pts,lambda j,i:tone(tint,scale[j][i]),
           lambda j,i:(2*pi*i*radii[0]/sides+phase,v[j]),loop=True)

def branch(part,root,tip,roll,size,c,japan,rng,finest):
    """Bend a spray around the local growth axis. The wood in the alpha
    image starts on the last fork instead of floating inside an ellipsoid."""
    u=rng.uniform
    stem=norm(tip-root)
    span,_,up=basis(stem)
    wide=span*cos(roll)+up*sin(roll)
    across=wide.cross(stem)
    variant=rng.randrange(4)
    x,y=variant*.25,0. if japan else .5
    width=size*u(1.00,1.29)
    height=size*u(.795,1.063)
    sag=u(.041,.114)*width
    sign=rng.choice((-1,1))
    # A directed growth vector varies smoothly over the branch, keeping
    # both the sun and the underside light coherent across adjacent blades.
    extent=(.0,.5,1.) if finest else (.0,1.)
    section=[];tints=[]
    for t in extent:
        row=[];colours=[]
        for h in extent:
            spine=root+stem*((t-.06)*height)+wide*((h-.5)*width)
            curve=-(2*h-1)**2*sag-((t-.39)**2-.108)*sag*1.42
            v=spine+across*curve-Z*max(0,t-.55)**2*sag
            row.append(v)
            rgba0=tone(c,.812+.205*t+.036*abs(h-.5))
            colours.append((*rgba0[:3],int(255*t)))
        section.append(row);tints.append(colours)
    part.grid(section,lambda j,i:tints[j][i],
        lambda j,i:(x+.002+(.246*extent[i] if sign>0 else .246*(1-extent[i])),y+.5*extent[j]))

def roadside(index,t,b,base,height,tint,tc,distance):
    rng=Random(36287+int(index)*227+int(tc)*720013)
    u=rng.uniform
    finest=distance<(27 if tc else 34)
    # Open field oaks lean a little downhill. At an exposed site the crown
    # becomes wider, the main fork moves down and the branches turn outward.
    young=u(0,1)
    breadth=(u(.195,.357) if tc else u(.354,.559))*(1-.13*young)
    fork=u(.241,.39) if tc else u(.134,.242)
    bole=height*(.0183 if tc else .032)*u(.876,1.18)
    lean=u(0,6.28)
    axis=Vector((sin(lean),cos(lean),0))
    angle=u(.028,.097) if tc else u(.053,.173)
    tr=axis*height*angle
    twist=Z.cross(axis)
    entry=base-Z*(.98 if tc else 1.42)
    p1=base+Z*height*.042+tr*.076
    p2=base+Z*(fork*height*.62)+tr*.21+twist*(bole*.43)
    seat=base+Z*(fork*height)+tr*.52
    stem=seat+Z*height*(.31 if tc else .194)+tr*.53+twist*bole*.41
    bark=rng.choice([0x62584b,0x60594c,0x776651,0x605751]) if tc else rng.choice([0x514a43,0x584d42,0x686052,0x5a5046])
    wood(t,[entry,p1,p2,seat,stem],[i*bole for i in (1.77,1.38,1.,.891,.14)],bark,10 if finest else 7,rng,True)
    if finest:
        for i in range(4):
            n=norm(Vector((cos(1.572*i+lean),sin(1.572*i+lean),0)))
            a=p1+n*bole*.83+Z*.113
            c=p1+n*bole*u(2.3,3.25)-Z*.154
            wood(t,[a,c,c+n*bole-Z*.41],[bole*.469,bole*.308,bole*.117],bark,5,rng)
    groups=11 if tc else 12
    side=u(.81,1.26)
    leafRng=Random(2188+int(index)*7433)
    for j in range(groups):
        v=(j+u(.13,.89))/groups
        theta=lean+j*2.3999632+u(-.36,.36)
        rad=Vector((cos(theta)*side,sin(theta)/side,0))
        around=Z.cross(rad).normalized()
        extent=breadth*u(.59,1.11)*sqrt(max(.081,1-v*v))
        reach=height*extent
        # Forks leave the trunk at varying levels. An older oak can have a
        # long nearly horizontal primary limb before the first upward crook.
        he=(.412+.332*v+u(-.033,.067)) if tc else (.324+.369*v+u(-.034,.061))
        point=base+tr*.71+Z*height*he+rad*reach
        fraction=v*1.29-.18
        start=p2.lerp(seat,clamp(.74+fraction*1.7)) if fraction<.0 else seat.lerp(stem,clamp(fraction))
        bend=start.lerp(point,u(.317,.48))+around*u(-.55,.435)+Z*height*u(-.043,.072)
        elbow=bend.lerp(point,u(.41,.77))+around*u(-.21,.29)+Z*height*u(-.063,.019)
        girth=bole*u(.346,.541)*(1.06-.38*v)
        mid=bend.lerp(elbow,.46)+around*height*.006+Z*(.09 if tc else .18)
        # Small bends over the length of the branch prevent a sharp crease
        # where one cylindrical segment ends and another begins.
        wood(t,[start,start.lerp(bend,.81),bend.lerp(mid,.19),mid,elbow,point],
            [girth,girth*.791,girth*.677,girth*.566,girth*.402,girth*.17],bark,5 if finest else 4,rng)
        tint0=tone(tint,u(.91,1.124)*(.953+.099*v))
        for i in range(3):
            vec=rad*(.68 if i==0 else .24)+Z*u(.63,1.32)+around*(-.96 if i==1 else .96 if i==2 else .14)
            q=point if i==0 else mid.lerp(elbow,u(.449,1.))
            shoot=q+norm(vec)*height*u(.052,.105)
            wood(t,[q,shoot],[girth*.326,girth*.086],bark,4 if finest else 3,rng)
            end=shoot+vec
            reach=height*(u(.197,.305) if tc else u(.273,.397))
            roll=u(-1.43,1.5)
            branch(b,shoot,end,roll,reach,tint0,tc,rng,True)
            if finest or i!=1:
                branch(b,shoot,end+Z*.37-rad*.48,roll+1.46,reach*.936,tint0,tc,leafRng,True)
            # Off-axis shoots break up flat arcs in silhouette. The last
            # twig forks from the node of the parent branch.
            if i==0 or finest and i==2:
                fork=norm(vec)*.348+around*(1 if i==0 else -1)*.75-Z*.136
                branch(b,shoot,shoot+fork,roll+.98,reach*.89,tint0,tc,leafRng,True)
    # Crown and a few small, lower shoots from the thickest wood.
    for j in range(6):
        start=stem if j<4 else p2.lerp(seat,u(.03,.89))
        side=norm(Vector((cos(lean+1.521*j),sin(lean+1.521*j),u(.48,1.5))))
        branch(b,start,start+side,1.44*j,height*(u(.258,.389) if j<4 else u(.098,.157)),tint,tc,rng,True)

def link_textures():
    # Keep the editable Blender projects readable in material preview too.
    for key,file in [('Branch','GroveTips'),('Grove','Grove'),('Sugi','SugiGrove'),('Spray','SugiGrove')]:
        m=bpy.data.materials.get(key)
        if not m:continue
        tree=m.node_tree
        n=tree.nodes;link=tree.links.new
        a=next(v for v in n if v.type=='VERTEX_COLOR')
        shader=next(v for v in n if v.type=='BSDF_PRINCIPLED')
        img=n.new('ShaderNodeTexImage');img.location=(-694,-82)
        img.image=bpy.data.images.load(str(ROOT/'Assets/Resources/Surface'/(file+'.png')),check_existing=True)
        img.image.filepath='//../../Assets/Resources/Surface/'+file+'.png'
        mix=n.new('ShaderNodeMixRGB');mix.blend_type='MULTIPLY';mix.inputs[0].default_value=1.;mix.location=(-337,124)
        link(a.outputs['Color'],mix.inputs[1]);link(img.outputs['Color'],mix.inputs[2])
        link(mix.outputs['Color'],shader.inputs['Base Color'])
        link(img.outputs['Alpha'],shader.inputs['Alpha'])
        shader.inputs['Roughness'].default_value=.85
        m.surface_render_method='DITHERED'
