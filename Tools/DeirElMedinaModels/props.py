import sys,os; sys.path.insert(0,os.path.dirname(os.path.abspath(__file__))); from lib import *; import temple; from temple import signs,deity,flat,sack,heap,wings
WATER=[(-16.45,2.56),(-15.99,1.68),(-16.05,.69),(-14.73,.37),(-14.07,-.47),(-12.62,-.29),(-11.26,-.48),(-10.18,.36),(-8.69,.67),(-8.25,1.66),(-7.35,2.54),(-8.01,3.38),(-7.75,4.41),(-8.93,4.85),(-9.73,5.57),(-11.22,5.26),(-12.54,5.58),(-13.71,4.86),(-15.11,4.43),(-15.37,3.4)]
def edge(n=96):
    """The rim of the water of the scene, with its corners made round."""
    P=[Vector((-(x+11.9),-(z-2.55))) for x,z in WATER]; m=len(P); out=[]
    for k in range(n):
        t=k/n*m; i=int(t); f=t-i; a,b,c,d=P[i-1],P[i],P[(i+1)%m],P[(i+2)%m]; out.append(.5*((2*b)+(c-a)*f+(2*a-5*b+4*c-d)*f*f+(3*b-a-3*c+d)*f**3))
    return out
def Bank():
    """Mud and grass round the lake, and lotus on the water. It lies over the old rim, at its place in the scene."""
    E=edge(); n=len(E); c=sum(E,Vector((0,0)))/n; bm=bmesh.new(); prof=((-.22,.33),(-.08,.405),(.08,.47),(.34,.52),(.70,.47),(1.10,.33),(1.55,.13),(2.0,-.04)); rings=[]
    soft=[sum((E[(i+j)%n]*(8-abs(j)) for j in range(-7,8)),Vector((0,0)))/64 for i in range(n)]
    for o,z in prof:
        r=[]
        for i,p in enumerate(E):
            p=p.lerp(soft[i],max(0,min(1,(o-.1)/.6))); d=(p-c).normalized(); w=noise.noise(Vector((p.x*.8,p.y*.8,2))); q=p+d*(o*(1+.18*w)); r.append(bm.verts.new((q.x,q.y,z+(.05*noise.noise(Vector((q.x*1.3,q.y*1.3,7))) if o>0 else 0))))
        rings.append(r)
    for a,b in zip(rings,rings[1:]): [bm.faces.new((a[i],b[i],b[(i+1)%n],a[(i+1)%n])) for i in range(n)]
    bmesh.ops.recalc_face_normals(bm,faces=bm.faces[:]); 
    if sum(f.normal.z for f in bm.faces)<0: [f.normal_flip() for f in bm.faces]
    obj('bank',bm,'bank'); r=random.Random(3)
    for k in range(26):
        p=E[int(r.random()*n)]; d=(p-c).normalized(); q=p+d*(.02+.5*r.random()); s=.09+.15*r.random(); o=bmesh.new(); bmesh.ops.create_icosphere(o,subdivisions=2,radius=s); [setattr(v.co,'z',v.co.z*.6) for v in o.verts]; rough(o,s*.35,3/s*.25,k); bmesh.ops.translate(o,verts=o.verts,vec=(q.x,q.y,.45)); obj('stone',o,'stone')
    for k in range(60):   # grass
        p=E[int(r.random()*n)]; d=(p-c).normalized(); q=p+d*(.0+.55*r.random())
        for b in range(9):
            a=r.random()*6.28; h=.16+.20*r.random(); s=Vector((-math.sin(a),math.cos(a),0))*.014; b0=Vector((q.x+.07*math.cos(a),q.y+.07*math.sin(a),.44)); m=b0+Vector((.05*math.cos(a),.05*math.sin(a),h*.6)); e=b0+Vector((.14*math.cos(a),.14*math.sin(a),h)); o=bmesh.new(); o.faces.new([o.verts.new(v) for v in(b0-s,b0+s,m+s*.8,e,m-s*.8)]); obj('blade',o,r.choice(('leafA','leafB','leafC')))
    def pad(x,y,s,a):
        o=bmesh.new(); v=[o.verts.new((x,y,.50))]+[o.verts.new((x+s*math.cos(a+.18+5.92*i/13),y+s*math.sin(a+.18+5.92*i/13),.505+.012*(i%2))) for i in range(14)]; [o.faces.new((v[0],v[i],v[i+1])) for i in range(1,14)]; obj('pad',o,'pad',False)
    def lotus(x,y,s,role):
        for ring,(m,up) in enumerate(((8,.55),(6,1.1))):
            for i in range(m):
                a=2*math.pi*(i+.5*ring)/m; u=Vector((math.cos(a),math.sin(a),0)); w=Vector((-math.sin(a),math.cos(a),0))*s*.20; b0=Vector((x,y,.51)); mid=b0+u*s*.5/(1+ring*.6)+Vector((0,0,s*.35*up)); e=b0+u*s/(1+ring*.8)+Vector((0,0,s*.75*up)); o=bmesh.new(); o.faces.new([o.verts.new(v) for v in(b0,mid-w,e,mid+w)]); obj('petal',o,role,False)
        lathe([(s*.16,0),(s*.18,s*.2),(0,s*.24)],(x,y,.53),'pgold',7)
    for X,Z,m in((-10.25,2.40,9),(-14.6,2.3,7),(-9.4,4.3,6),(-12.0,.55,5)):   # the first group covers the leaf that was there
        for i in range(m): a,d=i*2.4,.27*math.sqrt(i)*1.25; pad(-(X+11.9)+d*math.cos(a),-(Z-2.55)+d*math.sin(a),(.40 if i==0 else .20+.09*r.random()),r.random()*6)
        for i in range(2+m//4): a,d=i*2.2+1,.24+.22*i; lotus(-(X+11.9)+d*math.cos(a),-(Z-2.55)+d*math.sin(a),.17,'pwhite' if i%2==0 else 'lotus')
def Lamp():   # a post with a bowl of oil: 2.6 high
    box((.34,.34,.16),(0,0,.08),'stone',.02); pole((0,0,.1),(0,0,2.18),.055,'wood',9,.042)
    for a in range(4): t=a*math.pi/2+.4; pole((0,0,1.98),(.17*math.cos(t),.17*math.sin(t),2.24),.016)
    for z,c in((1.62,'pred'),(1.70,'pgold'),(1.78,'pblue')): lathe([(.054,0),(.062,.02),(.062,.05),(.054,.07)],(0,0,z),c,10)
    lathe([(.05,0),(.17,.05),(.235,.15),(.245,.19),(.215,.185),(.19,.13),(0,.12)],(0,0,2.20),'clay',14); lathe([(.10,0),(.115,.07),(.07,.20),(.025,.32),(0,.38)],(0,0,2.30),'flame',8)
def RugRoll():   # cloth of a weaver, laid out to be seen: about 3.4 wide, 2.4 deep
    cloth((-1.35,-.35,.03),(.75,-.35,.03),(-1.35,1.0,.03),(.75,1.0,.03),'rug',0,14,8,.02,.012)
    for x in(-1.35,.75):
        for i in range(17): y=-.33+i*.083; pole((x,y,.028),(x+(.10 if x>0 else -.10),y+.01,.012),.008,'linen',4)
    for i,(c,y,z,l) in enumerate((('stripesblue',-.78,.14,2.2),('linenred',-1.07,.13,2.0),('rug',-.92,.36,2.1),('linenochre',-1.34,.11,1.8))):
        rr=(.14,.13,.125,.11)[i]; o=lathe([(rr*.9,0),(rr,.02),(rr,l-.02),(rr*.9,l)],(0,0,0),c,14); o.data.transform(Matrix.Translation((-1.2+.07*i,y,z))@Matrix.Rotation(math.radians(90),4,'Y'))
        o.data.materials.clear(); o.data.materials.append(material(c))
    box((.62,.42,.08),(1.30,.35,.10),'wood',.012); [box((.50,.34,.07),(1.30,.35,.18+.072*i),r,.025) for i,r in enumerate(('linen','linenblue','linenred','linen'))]
def Rug():   # 2.5 by 1.8
    cloth((-1.15,-.9,.03),(1.15,-.9,.03),(-1.15,.9,.03),(1.15,.9,.03),'rug',0,18,12,.022,.012)
    for x in(-1.15,1.15):
        for i in range(22): y=-.88+i*.084; pole((x,y,.028),(x+(.11 if x>0 else -.11),y+.012,.012),.008,'linen',4)
def Cushion(): 
    for i,(s,z,c) in enumerate(((.42,.10,'linenred'),(.36,.24,'linenochre'))): bm=bmesh.new(); bmesh.ops.create_uvsphere(bm,u_segments=16,v_segments=10,radius=s); [setattr(v,'co',Vector((math.copysign(abs(v.co.x/s)**.6*s,v.co.x),math.copysign(abs(v.co.y/s)**.6*s,v.co.y),v.co.z*.24+z))) for v in bm.verts]; obj('c',bm,c)
def Crate():   # figs and pomegranates in a box of reed: 1.0 by .7
    box((1.0,.68,.05),(0,0,.05),'wood',.008)
    for y in(-.33,.33): [box((1.0,.03,.085),(0,y,.12+.105*i),'wood',.008) for i in range(3)]
    for x in(-.485,.485): [box((.03,.68,.085),(x,0,.12+.105*i),'wood',.008) for i in range(3)]
    box((.03,.64,.3),(0,0,.2),'wood',.006); r=random.Random(2)
    for s,role,q in((-1,'pomegranate',.075),(1,'fig',.055)):
        for i in range(22): bm=bmesh.new(); bmesh.ops.create_icosphere(bm,subdivisions=2 if q>.06 else 1,radius=q); bmesh.ops.translate(bm,verts=bm.verts,vec=(s*(.24+.19*(r.random()*2-1)*.9),.25*(r.random()*2-1),.33+.06*r.random())); obj('f',bm,role)
        box((.42,.58,.2),(s*.24,0,.2),role,.02)
def WayStone():   # a boundary stone with a feather that points to the lane: 1.4 high
    pts=[(-.34,0),(.34,0),(.34,1.05)]+[(.34*math.cos(math.pi*i/12),1.05+.34*math.sin(math.pi*i/12)) for i in range(1,12)]+[(-.34,1.05)]
    o=flat(pts,.11,'stone',.22); m=o.modifiers.new('b','BEVEL'); m.width=.025; m.segments=2; m.angle_limit=math.radians(50); box((.92,.5,.14),(0,0,.07),'stone',.03); y=-.105
    wings(0,1.17,.27,y); box((.58,.02,.02),(0,y-.005,1.02),'pblue',0,segs=1); signs(-.17,.52,2,2,.22,y,4,lines=False); box((.58,.02,.02),(0,y-.005,.48),'pred',0,segs=1); signs(-.17,.22,2,1,.2,y,11,lines=False); jar((.52,.1,0),.36)
def Sacks():   # four sacks of grain: 2.4 by .8
    for i,(x,y,r,c) in enumerate(((-.90,.02,.34,'linen'),(-.28,-.05,.37,'linen'),(.36,.03,.35,'linen'),(.96,-.02,.32,'linen'))): sack(x,y,r,c)
    o=bpy.context.scene.objects; k=0
    for q in o:
        if q.name.startswith('grain'): q.data.materials.clear(); q.data.materials.append(material(('straw','bread','dates','lentil')[k])); k+=1
def BeerTray():   # beer jars and cups on a tray of reed, where a pot of tea was
    lathe([(.30,0),(.36,.02),(.37,.05),(.34,.05),(.32,.03)],(0,0,0),'straw',18); jar((-.06,.05,.03),.27,'blueclay'); jar((.17,-.10,.03),.12,'clay'); jar((-.20,-.14,.03),.12,'clay'); jar((.02,-.22,.03),.11,'clay'); 
    bm=bmesh.new(); bmesh.ops.create_uvsphere(bm,u_segments=10,v_segments=6,radius=.085); [setattr(v.co,'z',v.co.z*.5) for v in bm.verts]; bmesh.ops.translate(bm,verts=bm.verts,vec=(.18,.14,.07)); obj('loaf',bm,'bread')
def Storehouse():   # a small store for grain, for the word "house": 1.6 high, without its door
    room(-.86,.86,-.80,.80,0,1.42,'plaster',.12,.12,.05,51); beams(-.72,.72,-.77,1.17,5); box((1.16,.10,.14),(0,-.80,1.33),'stone',.02) if False else None
    window(-.02,-.80,1.33,.0001,.0001) if False else None
    v0=set(bpy.data.objects); window(0,-.86,.85,.34,.28)
    for o in set(bpy.data.objects)-v0: o.data.transform(Matrix.Rotation(math.radians(-90),4,'Z'))
    v0=set(bpy.data.objects); window(0,-.86,.85,.34,.28)
    for o in set(bpy.data.objects)-v0: o.data.transform(Matrix.Rotation(math.radians(90),4,'Z'))
    basket((-.45,.35,1.30),.20,'straw'); basket((.05,.42,1.30),.17,'dates'); jar((.48,.38,1.30),.34); jar((.50,-.05,1.30),.27,'blueclay'); cloth((-.62,-.55,1.32),(.2,-.55,1.32),(-.62,.0,1.32),(.2,.0,1.32),'reed',0,6,5,.02,.005)
def StoreDoor():   # the front looks to -Y, like the wall it stands in
    door(0,0,0,.62,1.08)
def Scroll():   # an open roll of papyrus on a low table, with the box of a scribe
    box((.96,.62,.06),(0,0,.37),'wood',.015); box((.98,.05,.05),(0,-.29,.33),'wood',.01); box((.98,.05,.05),(0,.29,.33),'wood',.01)
    for x in(-.42,.42):
        for y in(-.25,.25): lathe([(.035,0),(.03,.05),(.045,.10),(.03,.2),(.04,.34)],(x,y,0),'wood',8)
    cloth((-.32,-.20,.405),(.32,-.20,.405),(-.32,.20,.405),(.32,.20,.405),'papyrus',0,8,4,.008,.004)
    for s in(-1,1): o=lathe([(.02,0),(.062,.004),(.062,.44),(.02,.444)],(0,0,0),'papyrus',14); o.data.transform(Matrix.Translation((s*.35,.22,.46))@Matrix.Rotation(math.radians(90),4,'X')); o=lathe([(.064,0),(.068,.01),(.064,.02)],(0,0,0),'pred',14); o.data.transform(Matrix.Translation((s*.35,.01,.46))@Matrix.Rotation(math.radians(90),4,'X'))
    r=random.Random(5)
    for c in range(5):
        for q in range(5):
            for poly in temple.SIGN[r.choice(list(temple.SIGN))]: o=flat(poly,0,'pblack' if c else 'pred',.004,(-.25+c*.125,-.17+q*.07),.062); o.data.transform(Matrix.Translation((0,0,.417))@Matrix.Rotation(math.radians(-90),4,'X'))
def RoadMark():   # a paved piece of road between stones and grass, like the sign for a way: 2.6 by .85
    r=random.Random(8)
    for i in range(7):
        for j in range(3): box((.34,.22,.05),(-1.11+.37*i+r.uniform(-.015,.015),-.25+.25*j,.012+.012*r.random()),'stone',.018,1,.012,0,i*3+j)
    for s in(-1,1):
        for i in range(7): box((.33,.13,.15),(-1.11+.37*i,s*.44,.055),'plaster2',.03,1,.018,0,40+i+s)
    for k,(x,y) in enumerate(((-.9,.66),(0,-.66),(.9,.66))):
        for b in range(26):
            a=r.random()*6.28; h=.18+.2*r.random(); w=Vector((-math.sin(a),math.cos(a),0))*.012; b0=Vector((x+.05*math.cos(a),y+.05*math.sin(a),0)); m=b0+Vector((.07*math.cos(a),.07*math.sin(a),h*.6)); e=b0+Vector((.18*math.cos(a),.18*math.sin(a),h)); o=bmesh.new(); o.faces.new([o.verts.new(v) for v in(b0-w,b0+w,m+w*.8,e,m-w*.8)]); obj('blade',o,r.choice(('leafA','leafB','leafC')))
def Plot():   # a bed of dark mud with tall lettuces and leeks, as in the gardens of the tombs: 2.4 by .95
    bm=bmesh.new(); bmesh.ops.create_cube(bm,size=1); bmesh.ops.subdivide_edges(bm,edges=bm.edges[:],cuts=6,use_grid_fill=True)
    for v in bm.verts: k=1-.10*(v.co.z+.5); v.co=Vector((v.co.x*2.3*k,v.co.y*.85*k,(v.co.z+.5)*.13))
    rough(bm,.03,3,2); obj('soil',bm,'soil')
    for s in(-1,1): box((2.42,.09,.15),(0,s*.45,.06),'mud',.035,3,.02,0,s+4); box((.09,.95,.15),(s*1.19,0,.06),'mud',.035,3,.02,0,s+8)
    r=random.Random(6)
    for i in range(6):
        for j in(-.19,.19):
            x,y=-.95+.38*i,j; tall=i%2
            for b in range(12 if not tall else 9):
                a=b*2.4+r.random()*.5; h=(.34 if not tall else .62)*(.8+.35*r.random()); out=(.15 if not tall else .10)*(1-b/20); w=Vector((-math.sin(a),math.cos(a),0))*(.05 if not tall else .018); b0=Vector((x+.02*math.cos(a),y+.02*math.sin(a),.11)); m=b0+Vector((out*.8*math.cos(a),out*.8*math.sin(a),h*.55)); e=b0+Vector((out*1.35*math.cos(a),out*1.35*math.sin(a),h)); o=bmesh.new(); o.faces.new([o.verts.new(v) for v in(b0-w*.4,b0+w*.4,m+w,e,m-w)]); obj('leaf',o,('leafB','leafA')[tall])
def TallJar():   # one jar in a ring of clay: about 1 high
    lathe([(.20,0),(.24,.04),(.22,.12),(.17,.13)],(0,0,0),'mud',14); jar((0,0,.06),.94,'clay',0,18); lathe([(.262,0),(.268,.02),(.262,.04)],(0,0,.58),'pblue',18) if False else None
def LowTable():   # round, of wood: 1.0 wide, .405 high
    lathe([(.46,0),(.50,.015),(.50,.05),(.46,.06)],(0,0,.345),'wood',22)
    for i in range(3): a=i*2.094+.5; pole((.36*math.cos(a),.36*math.sin(a),0),(.26*math.cos(a),.26*math.sin(a),.35),.032,'wood',8)
    lathe([(.24,0),(.25,.015),(.24,.03)],(0,0,.15),'wood',14)
def SunStand():   # an altar round the plain block under the sun: .5 wide, 1 high
    box((.72,.72,.12),(0,0,.06),'stone',.025); box((.56,.56,.80),(0,0,.50),'pwhite',.015,0,0,.04)
    for q in range(4):
        v0=set(bpy.data.objects); disc=[(.13*math.cos(math.pi*i/10),.13*math.sin(math.pi*i/10)) for i in range(20)]; flat(disc,-.268,'pgold',.02,(0,.62)); [flat([(-.012,-.0),(.012,0),(.02,.24),(-.02,.24)],0,'pred',.012).data.transform(Matrix.Translation((0,-.268,.48))@Matrix.Rotation(math.radians(180+t),4,'Y')) for t in(-34,-12,12,34)]
        for o in set(bpy.data.objects)-v0: o.data.transform(Matrix.Rotation(q*math.pi/2,4,'Z'))
    temple.cornice(.50,.50,(0,0,.90),.14,.06)
def Bowl():   # a wide bowl with nothing in it; the dark bottom is the old one
    lathe([(.30,0),(.44,.03),(.53,.16),(.56,.31),(.545,.335),(.51,.33),(.485,.29),(.40,.246)],(0,0,0),'clay',26); o=bpy.context.scene.objects[-1]; bm=bmesh.new(); bm.from_mesh(o.data); top=max(bm.faces,key=lambda f:len(f.verts)*(1 if f.calc_center_median().z>.2 else 0)); bm.faces.remove(top); bm.to_mesh(o.data); bm.free()
    lathe([(.527,0),(.537,.02),(.533,.04)],(0,0,.17),'pblue',26) if False else None
ALL={'Storehouse':('Storehouse',1024,3,.8),'StoreDoor':('Storehouse Door',512,2,.6),'Scroll':('Scroll Table',1024,1.8,.3),'RoadMark':('Road Mark',512,3.4,.1),'Plot':('Garden Plot',1024,3.2,.3),'TallJar':('Tall Jar',512,1.8,.5),'LowTable':('Low Table',512,1.7,.2),'SunStand':('Sun Stand',512,1.8,.5),'Bowl':('Empty Bowl',512,1.6,.15),'Bank':('Lake Bank',2048,14,.4),'Lamp':('Oil Lamp',512,3.4,1.2),'RugRoll':('Weaver Cloth',1024,4.4,.2),'Rug':('Woven Mat',512,3.4,.1),'Cushion':('Cushion',512,1.4,.1),'Crate':('Fruit Crate',512,1.6,.2),'WayStone':('Way Stone',512,2,.6),'Sacks':('Grain Sacks',512,3.2,.3),'BeerTray':('Beer Tray',512,1.1,.1)}
if __name__=='__main__':
    for w in sys.argv[sys.argv.index('--')+1:]:
        n,size,view,mid=ALL[w]; reset(); globals()[w](); finish(n,size,normal=False,crown=(0,0,-60) if w in('Bank','RoadMark','Plot') else None); picture(f'{OUT}/view {n}.png',(0,0,mid),view)
