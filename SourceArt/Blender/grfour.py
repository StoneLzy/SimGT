"""2024 GXPA16. Retain MattDoesBlender's grille, badges, glazing, seats,
column and two-piece projectors. The cabin alone is reflected to RHD.
Original mesh and this adaptation remain CC BY-NC-SA 4.0. See Credits.json.
"""
import numpy as np

START={'Material__2125742284':0,'Red_Light':1,'Iron_Clean_Distorted':2,
       'GlassRed1':3,'mirror':8,'red':9,'refl_black':15,'steel2':34,'black':48,'body':76,'glasss':85}
COLOUR={'Rim':0x535458,'Metal':0xbec3cc,'Caliper':0xae211a,'Rubber':0x242426,
        'FixedBobbins':0x93959c,'Exhaust':0xa9a6a2,'ClearRed':0x8a1015,
        'Interior':0x303233,'Disc':0x939498,'Cluster':0x9f1917,'Low':0xf3f4ff,
        'DarkRoof':0x17191b,'Tint':0x1f2022,'Stop':0x94211f,'Clear':0xeaf1fa,
        'Reflector':0x991415,'Cup':0xb7babc,'Strip':0x872018,'Back':0xbfc2c7}

def classify(obj,material):
    return 'Shell','Trim'

def separate(obj,src,g):
    from assembly import islands,subset,tints,cars
    group,num=obj.split('.')[0],int(obj.split('.')[1] if '.' in obj else 0)
    src=group[1:-2]
    i=START[src]+num
    if src=='Iron_Clean_Distorted' and num:i+=2
    if src=='refl_black' and num==19:i=47
    p,n,uv,f,c=g
    tag,lo,hi=islands(p,f)
    x,y,z=((lo+hi)*.5).T
    ax=np.abs(x+.318)
    d=np.hypot(np.minimum(abs(y+34.39),abs(y+60.206)),z-3.70)
    wheel=(ax>5.8)&(d<3.21)&(z<6.88)&((hi-lo)[:,1:]<6.5).all(1)
    mat=np.full(len(x),'Trim',dtype='U22')
    node=np.where(wheel,'Wheels','Shell').astype('U10')
    if i==1:mat[:]='Cluster'
    if i==2:mat[:]='Decals'
    if i in (3,4):mat[:]='ClearRed'
    if i==8:mat[:]=np.where(ax>8.2,'SideMirror','Low')
    if i==13:mat[:]='Reflector'
    if i==14:mat[:]=np.where((y<-60)&(z>9),'ClearRed','Signal')
    if i==30:mat[:]='DarkRoof'
    if 34<=i<=46:
        mat[:]={35:'Back',36:'Position',37:'Strip',40:'Cup',41:'Exhaust',45:'Indicator'}.get(i,'Metal')
    if i==58:
        # Keep the existing bucket seats, column, steering wheel, airbag
        # and fascia. Correct winding after the interior-only reflection.
        p[:,0]=-.636-p[:,0];n[:,0]*=-1;f[:]=f[:,::-1].copy()
        mat[:]='Interior'
        hand=(abs(x+3.652)<.01)&(abs(y+42.91)<.07)
        assert hand.sum()==2
        node[hand]='Steering';mat[hand]='Hand'
    if i==63:mat[~wheel]='' # dynamic wiper in wetkit
    if 76<=i<=84:mat[:]='Paint'
    if i==85:mat[:]='ClearRed'
    if i in (86,89):mat[:]='Clear'
    if i==87:mat[:]=np.where(ax<1,'Glass','Clear')
    if i==88:mat[:]='Glass'
    if wheel.any():
        if i in (47,50,51,53,55,57,59,60,61,62):mat[wheel]='Rubber'
        elif i in (5,6,7,49,52,54,56,63,64,65,66,67,68,69,70,71):mat[wheel]='Disc'
        elif i in (9,10,11,12):mat[wheel]='Caliper'
        elif i in (34,37,38,39,40,43,44,45,48):
            # Toyota centre caps rotate with the spokes. Bolt heads on the
            # same material stream are riveted to the *fixed* calliper.
            mat[wheel]=np.where(d[wheel]<.45,'Rim','FixedBobbins')
        else:
            assert i in (15,24,25,26,31,32,33),i
            mat[wheel]='Rim'
    for key in np.unique(mat):
        if not key:continue
        for family in np.unique(node[mat==key]):
            sel=((mat==key)&(node==family))[tag]
            data=g if sel.all() else subset(g,sel)
            colour=COLOUR.get(key,tints.get(key,0xffffff))
            if i in (44,45) and key=='Rim':colour=0xa9acb2
            if key=='Paint':colour=cars['GRYaris'].colour
            data[4][:,:3]=np.array([(colour>>a)&255 for a in (16,8,0)])/255
            yield str(family),str(key),data

def prepare(body):
    from roadfleet import plate
    from assembly import subset
    # The factory twin tips retain their rolled stainless edges. The
    # narrowing bores and their recessed end faces are inside each tip,
    # including the portion hidden behind the oblique slash cut.
    g,=body['Shell','Exhaust']
    p,n,u,f,c=g
    radius=np.hypot(abs(p[:,0])-.527,p[:,2]-.255)
    inside=(radius[f].max(1)<.0545)&(p[f,1].max(1)<-1.72)
    assert inside.sum()==1142
    body['Shell','Exhaust']=[subset(g,~inside)]
    p,n,u,f,c=subset(g,inside)
    soot=np.clip((p[:,1]+1.884)/.125,0,1)
    c[:,:3]=np.array([.168,.164,.156])-soot[:,None]*.109
    body['Shell','Seal'].append((p,n,u,f,c))
    body.pop(("Shell","Decals"))
    plate(body,"GR FOUR",2.101,.44971,.446,.092,-.0401,True)
    plate(body,"GR FOUR",-1.727,.82821,.433,.094,-.3054)
