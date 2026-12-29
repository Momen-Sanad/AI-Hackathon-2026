import sys,os; sys.path.insert(0,os.path.dirname(os.path.abspath(__file__))); from lib import *
def flat(points,y,role,thick=.022,at=(0,0),s=1.0,flip=1):
    """A painted shape on a wall that looks to -Y."""
    bm=bmesh.new(); f=bm.faces.new([bm.verts.new((at[0]+flip*s*p[0],y,at[1]+s*p[1])) for p in points]); r=bmesh.ops.extrude_face_region(bm,geom=[f]); bmesh.ops.translate(bm,verts=[v for v in r['geom'] if isinstance(v,bmesh.types.BMVert)],vec=(0,-thick,0)); bmesh.ops.recalc_face_normals(bm,faces=bm.faces[:]); bmesh.ops.triangulate(bm,faces=[f for f in bm.faces if len(f.verts)>4]); return obj('flat',bm,role,False)
def disc(x,z,r,y,role,n=18,thick=.03,sx=1): return flat([(sx*r*math.cos(2*math.pi*i/n),r*math.sin(2*math.pi*i/n)) for i in range(n)],y,role,thick,(x,z))
# Signs of the real script, each in a square of one: water n, stool p, loaf t, mouth r, sun, house, stroke, reed i, feather of Maat.
SIGN={'n':[[(-.5,.40),(-.33,.60),(-.17,.40),(0,.60),(.17,.40),(.33,.60),(.5,.40),(.5,.52),(.33,.72),(.17,.52),(0,.72),(-.17,.52),(-.33,.72),(-.5,.52)]],'p':[[(-.3,.2),(.3,.2),(.3,.8),(-.3,.8)]],'t':[[(-.4,.3)]+[(-.4*math.cos(math.pi*i/8),.3+.4*math.sin(math.pi*i/8)) for i in range(1,8)]+[(.4,.3)]],
 'r':[[(-.5,.5),(-.25,.64),(0,.68),(.25,.64),(.5,.5),(.25,.36),(0,.32),(-.25,.36)]],'sun':[[(.32*math.cos(math.pi*i/7),.5+.32*math.sin(math.pi*i/7)) for i in range(14)]],'pr':[[(-.45,.2),(-.45,.8),(.45,.8),(.45,.2),(.12,.2),(.12,.32),(.32,.32),(.32,.68),(-.32,.68),(-.32,.32),(-.12,.32),(-.12,.2)]],
 'z':[[(-.08,.1),(.08,.1),(.08,.9),(-.08,.9)]],'i':[[(-.05,0),(.05,0),(.07,.4),(.20,.75),(.10,1.0),(-.12,.9),(-.16,.55)]],'maat':[[(-.05,0),(.05,0),(.06,.25),(.22,.55),(.24,.85),(.08,1.0),(-.14,.98),(-.12,.8),(-.16,.4)]]}
def signs(x0,z0,cols,rows,size,y,seed,colours=('pred','pblue','pgreen','pblack'),lines=True):
    r=random.Random(seed); k=list(SIGN)
    for c in range(cols):
        x=x0+c*size*1.25
        if lines and c: box((.018,.012,rows*size*1.12),(x-size*.62,y-.004,z0+rows*size*.56-size*.06),'pblue',0,segs=1)
        for q in range(rows):
            for poly in SIGN[r.choice(k)]: flat(poly,y,r.choice(colours),.016,(x,z0+q*size*1.12),size*.9)
def wings(x,z,w,y):
    """The winged sun: it watches over every gate."""
    disc(x,z,.13*w,y-.02,'pred',20,.05)
    for s in(-1,1):
        for row,(c,l,h0,h1) in enumerate((('pblue',1,.03,-.12),('pgreen',.86,.07,-.04),('pgold',.7,.11,.03))):
            flat([(.12,h0+.05),(l,h0+.02),(l*1.0,h0-.05),(l*.7,h1-.0),(.10,h1)],y-.006*row,c,.02,(x,z),w,s)
def blockring(w,d,z): return [(-w/2,-d/2,z),(w/2,-d/2,z),(w/2,d/2,z),(-w/2,d/2,z)]
def cornice(w,d,at,h=.5,out=.26):
    """A round rod, the curved leaves over it, and a flat top."""
    x,y,z=at
    for a,b in(((-w/2,-d/2),(w/2,-d/2)),((w/2,-d/2),(w/2,d/2)),((w/2,d/2),(-w/2,d/2)),((-w/2,d/2),(-w/2,-d/2))): pole((x+a[0],y+a[1],z),(x+b[0],y+b[1],z),.06,'pyellow',8)
    bm=bmesh.new(); prev=None
    for i in range(7):
        t=i/6; o=2*out*(1-math.cos(t*math.pi/2))**1.1; ring=[bm.verts.new((x+p[0],y+p[1],p[2])) for p in blockring(w+o,d+o,z+.03+h*.8*t)]
        if prev: [bm.faces.new((prev[j],prev[(j+1)%4],ring[(j+1)%4],ring[j])) for j in range(4)]
        prev=ring
    bm.faces.new(prev); obj('cornice',bm,'cornice',True); box((w+2*out+.02,d+2*out+.02,h*.22),(x,y,z+.03+h*.9),'stone',.03)
def tower(x,w,d,h,lean=.10,role='plaster',seed=0,cut=5):
    bm=bmesh.new(); bmesh.ops.create_cube(bm,size=1); bmesh.ops.subdivide_edges(bm,edges=bm.edges[:],cuts=cut,use_grid_fill=True)
    for v in bm.verts: k=1-lean*(v.co.z+.5); v.co=Vector((x+v.co.x*w*(1-(1-k)*min(1,d/w*1.0)),v.co.y*d*(1-(1-k)*1.6),(v.co.z+.5)*h))
    rough(bm,.014,1.6,seed); return obj('tower',bm,role,True,.04,3)
def face(d,h,lean,z): return -(d/2)*(1-lean*1.6*z/h)
def deity(x,z,s,y,kind,flip):
    """Thoth with the head of an ibis writes; Maat wears her feather. Drawn as the old painters did: legs and head from the side, shoulders from the front."""
    P=lambda pts,role,t=.02,dy=0: flat(pts,y-dy,role,t,(x,z),s,flip)
    skin='pskin' if kind=='thoth' else 'pyellow'
    if kind=='thoth':
        P([(-.16,0),(-.30,0),(-.30,.03),(-.20,.05),(-.17,.46),(-.05,.46),(-.10,.05)],skin); P([(.12,0),(.34,0),(.34,.02),(.22,.05),(.12,.46),(-.02,.46),(.10,.05)],skin)
        P([(-.20,.36),(.24,.36),(.13,.72),(-.11,.72)],'pwhite',.02,.012); P([(-.115,.69),(.135,.69),(.135,.745),(-.115,.745)],'pgold',.022,.02)
        P([(-.10,.74),(.12,.74),(.24,1.04),(-.22,1.04)],skin); 
    else:
        P([(-.12,0),(.18,0),(.18,.03),(.10,.05),(.13,.55),(.12,.80),(-.10,.80),(-.13,.55),(-.09,.05),(-.12,.03)],'pred',.02); P([(-.15,-.0+.05),(.13,.05),(.14,.09),(-.14,.09)],'pgold',.02,.01); P([(-.09,.79),(.11,.79),(.20,1.04),(-.19,1.04)],skin); P([(-.02,.79),(.05,.79),(.12,1.04),(.06,1.04)],'pred',.02,.01)
    for a in range(3): P([(-.17+.03*a,1.05-.045*a),(.19-.03*a,1.05-.045*a),(.17-.03*a,1.01-.045*a),(-.15+.03*a,1.01-.045*a)],('pblue','pgold','pgreen')[a],.02,.018)
    P([(-.20,1.03),(-.27,.80),(-.28,.56),(-.23,.56),(-.20,.80),(-.13,.99)],skin,.02,.004); P([(.21,1.03),(.36,.84),(.52,.90),(.52,.85),(.36,.77),(.13,.97)],skin,.02,.004)
    P([(-.13,1.02),(-.14,1.26),(-.06,1.36),(.05,1.36),(.10,1.26),(.04,1.20),(.06,1.02)],'pblue' if kind=='thoth' else 'pblack',.02,.006)
    if kind=='thoth':
        P([(.0,1.30),(.03,1.22),(.10,1.19),(.17,1.20),(.27,1.13),(.33,1.02),(.36,.98),(.35,1.06),(.28,1.20),(.18,1.29),(.09,1.34)],'pblack',.022,.012); P([(-.10,1.40),(.10,1.40),(.13,1.47),(-.13,1.47)],'pgold'); disc(x,z+s*1.50,.085*s,y,'pwhite',14)
        P([(.50,.80),(.56,.80),(.56,1.02),(.50,1.02)],'pwhite',.02,.01)
    else:
        P([(.02,1.03),(.10,1.06),(.13,1.17),(.17,1.19),(.12,1.24),(.12,1.31),(.04,1.33),(.00,1.24)],skin,.022,.012); P([(-.13,1.27),(.12,1.30),(.12,1.335),(-.12,1.31)],'pred',.02,.02); P([(-.02,1.33),(.03,1.33),(.06,1.45),(.15,1.62),(.13,1.80),(.02,1.86),(-.07,1.80),(-.08,1.60),(-.04,1.45)],'pwhite'); P([(.02,1.36),(.03,1.36),(.05,1.82),(.03,1.82)],'pblue',.02,.01)
    P([(.505,0),(.54,0),(.54,1.42),(.62,1.52),(.50,1.50),(.505,1.40)],'pgold',.018,.014)   # the staff
def eyes(): pass
def Pylon():   # two towers of white plaster with a door of stone between them: 7 wide, 6.1 high, 1.9 deep. The opening is 2.5 wide
    H=4.75; L=.11
    for s in(-1,1):
        tower(s*2.38,2.26,1.72,H,L,'plaster',s+3); cornice(2.26*(1-L*.76),1.72*(1-L*1.6),(s*2.38,0,H-.02),.52,.24)
        y=face(1.72,H,L,1.9)-.055
        deity(s*2.42,1.0,1.32,y+.03,'thoth' if s<0 else 'maat',-s)
        for c in range(2): signs(s*2.38-.78+c*.0+(1.42 if c else 0),3.35,1,2,.30,face(1.72,H,L,3.7)-.03,7+c+s)
        signs(s*2.38-.42,3.62,4,1,.27,face(1.72,H,L,3.8)-.03,23+s,lines=False)
        box((2.2,.03,.05),(s*2.38,face(1.72,H,L,.92)-.02,.92),'pblue',.006); box((2.2,.03,.05),(s*2.38,face(1.72,H,L,.80)-.02,.80),'pred',.006)
        # a mast with a streamer in front of each tower
        pole((s*1.62,-1.02,0),(s*1.62,-.86,5.9),.055,'wood',8,.035); lathe([(.05,0),(.07,.05),(.0,.16)],(s*1.62,-.86,5.88),'gold',8); cloth((s*1.62,-.87,5.75),(s*1.62+.05,-.95,4.6),(s*1.62+.42*s,-.92,5.72),(s*1.62+.36*s,-1.02,4.45),'linenred' if s<0 else 'linenblue',0,8,4,.01,.05,s); box((.26,.26,.22),(s*1.62,-1.02,.11),'stone',.02)
    for s in(-1,1): box((.24,1.25,3.0),(s*1.30,0,1.5),'stone',.03); signs(s*1.30,.7,1,8,.21,-.635,31+s)
    box((2.95,1.35,.52),(0,0,3.24),'stone',.03); wings(0,3.26,1.12,-.69); cornice(2.9,1.30,(0,0,3.52),.40,.16); box((2.35,1.2,.05),(0,0,.0),'stone',.01)
def Gate():   # the only way into the village: walls of brick on both sides, jambs of white stone. 6.4 wide, 1.8 deep. The opening is as before
    H=3.6
    for s in(-1,1):
        tower(s*2.35,1.72,1.70,H,.07,'plaster2',s+12); cornice(1.66,1.55,(s*2.35,0,H-.05),.34,.13); box((.26,1.42,2.72),(s*1.42,0,1.36),'stone',.03); signs(s*1.42,.55,1,8,.20,-.72,41+s)
        box((.95,.05,1.25),(s*2.36,-.86,1.55),'stone',.02); wing=s; signs(s*2.36-.27,1.08,3,4,.22,-.89,51+s); box((1.02,.09,.10),(s*2.36,-.86,2.22),'stone',.02)
        for k in range(3): pole((s*2.35-.5+.5*k,-.72,3.05),(s*2.35-.5+.5*k,-.98,3.06),.05)
        jar((s*2.9,-1.0,0),.62 if s<0 else .5,'clay' if s<0 else 'blueclay'); box((1.3,.34,.36),(s*2.3,-.98,.18),'plaster2',.05,2,.012)
        # the leaf of the door stands open
        b=box((.07,.78,2.5),(s*1.25,.98,1.30),'red',.012); [box((.03,.74,.10),(s*1.20,.98,z),'wood',.01) for z in(.55,1.35,2.15)]
    box((3.25,1.46,.42),(0,0,2.92),'stone',.03); wings(0,2.93,1.0,-.74); cornice(3.2,1.42,(0,0,3.13),.42,.18); box((2.6,1.5,.05),(0,0,.0),'stone',.01)
def Shrine():   # the house of the god: 3.9 square, 3.7 high
    room(-1.75,1.75,-.95,1.85,0,2.75,'plaster',.16,.10,.05,61); cornice(3.30,2.62,(0,.45,2.72),.46,.20); door(0,-.95,.12,.82,1.62)
    for s in(-1,1): column((s*1.38,-1.55,.12),2.42,.20); box((.36,.9,2.42),(s*1.60,-.98+.0,1.30),'plaster',.03,2,.008); deity(s*1.02,.34,1.0,-1.0,'maat' if s>0 else 'thoth',-s)
    box((3.5,.62,.30),(0,-1.55,2.70),'stone',.03); wings(0,2.70,.98,-1.87); cornice(3.44,.60,(0,-1.55,2.86),.36,.12); box((3.9,3.9,.14),(0,0,.05),'stone',.03); box((1.4,.4,.08),(0,-2.0,.02),'stone',.02)
    box((.5,.34,.62),(-.0,-1.62,.40),'carved',.03); jar((.0,-1.62,.71),.26,'blueclay'); jar((1.0,-1.62,.12),.4); 
def column(at,h,r):
    """A bundle of papyrus in stone: a foot of leaves, painted bands, and a bud that opens."""
    x,y,z=at; k=h; lathe([(r*1.55,0),(r*1.55,.07*k),(r*1.35,.085*k)],at,'stone',16)
    prof=[(r*.80,.08),(r*.98,.13),(r*1.0,.25),(r*.92,.50),(r*.84,.70)]; n=16; bm=bmesh.new(); rings=[]
    for q,t in prof: rings.append([bm.verts.new((x+q*(1-.07*(i%2))*math.cos(2*math.pi*i/n),y+q*(1-.07*(i%2))*math.sin(2*math.pi*i/n),z+t*k)) for i in range(n)])
    for a,b in zip(rings,rings[1:]): [bm.faces.new((a[i],a[(i+1)%n],b[(i+1)%n],b[i])) for i in range(n)]
    obj('shaft',bm,'pwhite',True)
    for i in range(8): a=2*math.pi*i/8; flat([(-.075,0),(.075,0),(0,.36)],0,'pgreen',.012,(0,0),k*.42).data.transform(Matrix.Translation((x,y,z+.09*k))@Matrix.Rotation(a,4,'Z')@Matrix.Translation((0,-r*.99,0)))
    for i,c in enumerate(('pred','pblue','pgold','pblue','pred')): lathe([(r*.90,0),(r*.92,.012*k),(r*.90,.024*k)],(x,y,z+(.68+.026*i)*k),c,14)
    lathe([(r*.86,.81),(r*1.02,.85),(r*1.45,.915),(r*1.62,.935),(r*1.55,.945)],(x,y,z),'pgreen',16) if False else None
    b=[(r*.86,.81*k),(r*1.0,.85*k),(r*1.42,.915*k),(r*1.60,.935*k),(r*1.50,.945*k)]; lathe(b,(x,y,z),'pgreen',16)
    for i in range(8): a=2*math.pi*(i+.5)/8; o=flat([(-.05,0),(.05,0),(.09,.22),(0,.27),(-.09,.22)],0,('pblue','pred')[i%2],.012,(0,0),k*.42); o.data.transform(Matrix.Translation((x,y,z+.815*k))@Matrix.Rotation(a,4,'Z')@Matrix.Translation((0,-r*.90,0))@Matrix.Rotation(math.radians(32),4,'X'))
    box((r*1.9,r*1.9,.06*k),(x,y,z+.97*k),'stone',.02)
def Column(): column((0,0,0),4.7,.42)
def Broken():
    column((0,0,0),4.7,.42); bm=bmesh.new()
    for o in list(bpy.context.scene.objects):
        if o.type!='MESH': continue
        bm=bmesh.new(); bm.from_mesh(o.data); r=bmesh.ops.bisect_plane(bm,geom=bm.verts[:]+bm.edges[:]+bm.faces[:],plane_co=(0,0,1.25),plane_no=(.28,.1,1),clear_outer=True); 
        ed=[e for e in r['geom_cut'] if isinstance(e,bmesh.types.BMEdge)]
        if ed: bmesh.ops.holes_fill(bm,edges=ed,sides=0)
        bm.to_mesh(o.data); bm.free()
        if not o.data.polygons: bpy.data.objects.remove(o)
    v0=set(bpy.data.objects); lathe([(.38,0),(.41,.02),(.40,.62),(.36,.64)],(0,0,0),'pwhite',16); lathe([(.405,0),(.42,.05),(.405,.1)],(0,0,.3),'pred',16)
    for o in set(bpy.data.objects)-v0: o.data.transform(Matrix.Translation((.72,-.45,.40))@Matrix.Rotation(math.radians(35),4,'Z')@Matrix.Rotation(math.radians(88),4,'Y'))
    for i,(x,y,q) in enumerate(((-.7,-.5,.2),(-.55,-.75,.13),(.2,-.9,.16),(-.8,.3,.14))): box((q*1.5,q*1.2,q),(x,y,q*.42),'stone',.02,2,.03,0,i,(i,'Z'))
def Obelisk():   # one piece of stone with a golden tip, 1.4 wide and 6.7 high
    box((1.4,1.4,.34),(0,0,.17),'stone',.03); box((1.12,1.12,.26),(0,0,.47),'stone',.03); bm=bmesh.new(); a=[bm.verts.new((p[0],p[1],.60)) for p in blockring(.80,.80,0)]; b=[bm.verts.new((p[0],p[1],5.75)) for p in blockring(.52,.52,0)]
    for i in range(4): bm.faces.new((a[i],a[(i+1)%4],b[(i+1)%4],b[i]))
    obj('shaft',bm,'pyellow',True,.02); bm=bmesh.new(); b=[bm.verts.new((p[0],p[1],5.74)) for p in blockring(.54,.54,0)]; t=bm.verts.new((0,0,6.55)); [bm.faces.new((b[i],b[(i+1)%4],t)) for i in range(4)]; obj('tip',bm,'gold',False)
    for q in range(4):
        v0=set(bpy.data.objects); r=random.Random(q)
        for k in range(12):
            z=.95+k*.385; y=-(.40-.14*(z-.6)/5.15)
            for poly in SIGN[r.choice(list(SIGN))]: flat(poly,y+.004,('pred','pblack','pblue')[k%3],.016,(0,z),.30-.008*k)
        for o in set(bpy.data.objects)-v0: o.data.transform(Matrix.Rotation(q*math.pi/2,4,'Z'))
def Stele():   # a tablet with a round top: the sun above, Thoth and Maat, and the words below. 1.6 wide, 2.5 high, .4 deep
    pts=[(-.72,.2),(.72,.2),(.72,1.75)]+[(.72*math.cos(math.pi*i/14),1.75+.66*math.sin(math.pi*i/14)) for i in range(1,14)]+[(-.72,1.75)]
    o=flat(pts,.14,'stone',.26); m=o.modifiers.new('b','BEVEL'); m.width=.03; m.segments=2; m.angle_limit=math.radians(50); box((1.6,.46,.24),(0,0,.12),'stone',.03)
    y=-.115; wings(0,2.12,.52,y); box((1.3,.03,.03),(0,y-.01,1.90),'pblue',0,segs=1); deity(-.36,1.10,.43,y,'thoth',1); deity(.36,1.10,.43,y,'maat',-1); box((1.3,.03,.03),(0,y-.01,1.06),'pblue',0,segs=1)
    box((.16,.03,.30),(0,y-.01,1.26),'pwhite',.01); lathe([(.02,0),(.07,.05),(.05,.12)],(0,y-.03,1.41),'pgold',8)
    for r in range(3): signs(-.56,.32+r*.25,8,1,.15,y,70+r,lines=False); box((1.3,.02,.014),(0,y-.005,.30+r*.25),'pred',0,segs=1)
def animal(joints,links,role,sub=2):
    me=bpy.data.meshes.new('a'); me.from_pydata([j[0] for j in joints],links,[]); o=bpy.data.objects.new('a',me); bpy.context.collection.objects.link(o); sk=o.modifiers.new('k','SKIN')
    for i,j in enumerate(joints): v=me.skin_vertices[0].data[i]; v.radius=j[1] if isinstance(j[1],tuple) else (j[1],j[1]); v.use_root=i==0
    s=o.modifiers.new('s','SUBSURF'); s.levels=s.render_levels=sub; me.materials.append(material(role)); 
    dg=bpy.context.evaluated_depsgraph_get(); n=bpy.data.meshes.new_from_object(o.evaluated_get(dg)); o.modifiers.clear(); o.data=n
    for p in n.polygons: p.use_smooth=True; p.material_index=0
    n.materials.clear(); n.materials.append(material(role)); return o
def ear(at,h,w,role,lean=0,out=0):
    bm=bmesh.new(); bmesh.ops.create_cone(bm,cap_ends=True,segments=8,radius1=w,radius2=.004,depth=h)
    for v in bm.verts: v.co.y*=.45
    bmesh.ops.rotate(bm,verts=bm.verts,matrix=Matrix.Rotation(out,3,'Y')@Matrix.Rotation(lean,3,'X')); bmesh.ops.translate(bm,verts=bm.verts,vec=at); return obj('ear',bm,role)
def Jackal():   # Anubis lies on his chest and watches: 1.1 wide, 1.2 deep, 3.1 high in the old model; this one is lower and longer
    box((1.02,1.75,.16),(0,0,.08),'stone',.03); box((.84,1.55,.92),(0,0,.62),'pwhite',.02,0,0,.07); box((.90,1.62,.08),(0,0,1.10),'pgold',.015)
    for s in(-1,1): signs(0,0,1,1,.01,99,1) if False else None
    for q,(d,n) in enumerate(((.80,2),(.44,4),(.80,2),(.44,4))):
        v0=set(bpy.data.objects); signs(-(n-1)*.17,.36,n,2,.26,-d+.02,80+q)
        for o in set(bpy.data.objects)-v0: o.data.transform(Matrix.Rotation(q*math.pi/2,4,'Z'))
    cornice(.80,1.50,(0,0,1.12),.22,.08); z=1.36
    animal([((0,.52,z+.17),(.15,.15)),((0,.18,z+.20),(.14,.16)),((0,-.18,z+.24),(.15,.19)),((0,-.36,z+.46),(.10,.12)),((0,-.42,z+.66),(.085,.10)),((0,-.47,z+.76),(.095,.095)),((0,-.62,z+.735),(.052,.05)),((0,-.80,z+.70),(.034,.032)),
            ((.12,-.22,z+.12),.07),((.13,-.50,z+.055),.055),((.13,-.80,z+.045),.05),((-.12,-.22,z+.12),.07),((-.13,-.50,z+.055),.055),((-.13,-.80,z+.045),.05),
            ((.17,.45,z+.13),(.09,.13)),((.20,.18,z+.06),.055),((.20,.02,z+.04),.045),((-.17,.45,z+.13),(.09,.13)),((-.20,.18,z+.06),.055),((-.20,.02,z+.04),.045),((0,.66,z+.10),.045),((0,.80,z-.12),.04),((0,.82,z-.42),.05)],
           [(0,1),(1,2),(2,3),(3,4),(4,5),(5,6),(6,7),(2,8),(8,9),(9,10),(2,11),(11,12),(12,13),(0,14),(14,15),(15,16),(0,17),(17,18),(18,19),(0,20),(20,21),(21,22)],'ebony')
    for s in(-1,1): ear((s*.06,-.42,z+.98),.32,.055,'ebony',math.radians(4),s*math.radians(7)); ear((s*.062,-.435,z+.965),.24,.032,'gold',math.radians(4),s*math.radians(7)); disc(0,0,.001,9,'gold',3) if False else None; bm=bmesh.new(); bmesh.ops.create_uvsphere(bm,u_segments=8,v_segments=6,radius=.02); bmesh.ops.translate(bm,verts=bm.verts,vec=(s*.062,-.555,z+.785)); obj('eye',bm,'gold')
    lathe([(.112,0),(.135,.03),(.135,.07),(.112,.10)],(0,0,0),'gold',16).data.transform(Matrix.Translation((0,-.355,z+.40))@Matrix.Rotation(math.radians(14),4,'X'))
def Cat():   # Bastet sits on a stone: 1.0 square, 1.5 high
    box((.92,.92,.12),(0,0,.06),'stone',.025); box((.74,.74,.36),(0,0,.30),'pwhite',.02,0,0,.05); box((.80,.80,.06),(0,0,.50),'pgold',.012); signs(-.13,.17,2,1,.24,-.375,5); z=.53
    animal([((0,.10,z+.16),(.16,.17)),((0,.04,z+.36),(.13,.14)),((0,-.04,z+.54),(.095,.10)),((0,-.07,z+.66),(.07,.075)),((0,-.10,z+.78),(.10,.10)),((0,-.20,z+.755),(.045,.04)),
            ((.07,-.13,z+.34),.05),((.07,-.17,z+.10),.04),((.07,-.23,z+.03),.042),((-.07,-.13,z+.34),.05),((-.07,-.17,z+.10),.04),((-.07,-.23,z+.03),.042),((.13,.02,z+.12),(.07,.11)),((.14,-.12,z+.035),.045),((-.13,.02,z+.12),(.07,.11)),((-.14,-.12,z+.035),.045),((.10,.24,z+.05),.035),((.22,.10,z+.03),.03),((.22,-.08,z+.03),.026)],
           [(0,1),(1,2),(2,3),(3,4),(4,5),(2,6),(6,7),(7,8),(2,9),(9,10),(10,11),(0,12),(12,13),(0,14),(14,15),(0,16),(16,17),(17,18)],'ebony')
    for s in(-1,1): ear((s*.062,-.07,z+.92),.15,.05,'ebony',0,s*math.radians(9)); bm=bmesh.new(); bmesh.ops.create_uvsphere(bm,u_segments=8,v_segments=6,radius=.017); bmesh.ops.translate(bm,verts=bm.verts,vec=(s*.045,-.185,z+.80)); obj('eye',bm,'gold')
    lathe([(.082,0),(.10,.02),(.10,.045),(.082,.065)],(0,-.065,z+.60),'gold',14)
def Tower():   # the guards of the tombs look over the desert from here: 3.2 square, 6.1 high
    H=4.1; tower(0,2.75,2.75,H,.10,'plaster2',91,6); w=2.75*.9
    bm=bmesh.new(); 
    for s,(a,b) in enumerate((((-1,-1),(1,-1)),((1,-1),(1,1)),((1,1),(-1,1)),((-1,1),(-1,-1)))):
        p,q=Vector((a[0]*w/2,a[1]*w/2,H)),Vector((b[0]*w/2,b[1]*w/2,H))
        for i in range(4): c=p.lerp(q,(i+.5)/4); box((.42 if s%2==0 else .20,.20 if s%2==0 else .42,.50),(c.x,c.y,H+.22),'plaster2',.05,1,.01,0,s*5+i)
    bm.free(); box((w-.1,w-.1,.10),(0,0,H+.0),'mud',.02); door(0,-1.36,0,.74,1.5); beams(-1.1,1.1,-1.26,3.5,6); window(0,-1.28,2.75,.36,.4); window(.0,-1.32,2.7,.34,.4,side=False) if False else None
    canopy(-.85,.85,-.8,.85,H+.05,H+1.25,'reed',.12); ladder((1.0,-.6,H-.2),(1.0,-.2,H+.9),.3,5) if False else None
    ladder((-1.62,-.1,0),(-1.30,-.1,H+.55),.42,13,(0,1,0)); jar((.7,.6,H+.05),.42); jar((.35,.75,H+.05),.32,'blueclay'); basket((-.7,.6,H+.05),.2,'straw'); jar((1.0,-1.55,0),.55); jar((1.45,-1.3,0),.4,'blueclay')
    pole((1.1,1.1,H),(1.1,1.1,H+2.0),.03); cloth((1.1,1.1,H+1.95),(1.7,1.02,H+1.85),(1.1,1.1,H+1.45),(1.62,1.0,H+1.42),'linenred',0,6,4,.01,.05)
def heap(at,r,role,n,seed,size=.07,basketed=True):
    if basketed: lathe([(r*.7,0),(r*.95,r*.45),(r*1.02,r*.7),(r*.9,r*.69),(r*.85,r*.55)],at,'straw',12)
    q=random.Random(seed)
    for i in range(n):
        a,d=i*2.4,r*.72*math.sqrt((i+.3)/n); bm=bmesh.new(); bmesh.ops.create_icosphere(bm,subdivisions=1 if size<.08 else 2,radius=size*(.9+.25*q.random())); bmesh.ops.translate(bm,verts=bm.verts,vec=(at[0]+d*math.cos(a),at[1]+d*math.sin(a),at[2]+(r*.62 if basketed else 0)+size*(1.15-d/r*.8))); obj('fruit',bm,role)
def counter(w,d,h,y,cover):
    box((w,d,.07),(0,y,h),'wood',.012); 
    for x in(-w/2+.09,0,w/2-.09):
        for q in(-d/2+.08,d/2-.08): pole((x,y+q,0),(x,y+q,h),.035)
    cloth((-w/2-.02,y-d/2-.02,h+.045),(w/2+.02,y-d/2-.02,h+.045),(-w/2,y+d/2,h+.045),(w/2,y+d/2,h+.045),cover,0,10,4,.012,.004); cloth((-w/2-.02,y-d/2-.03,h+.045),(w/2+.02,y-d/2-.03,h+.045),(-w/2-.0,y-d/2-.07,h-.52),(w/2,y-d/2-.07,h-.55),cover,0,14,5,.012,.045,3)
def roofed(w,y0,y1,h0,h1,cover,sag=.16,over=.14):
    """A cloth on four poles. The beams run under the cloth, also where it hangs."""
    for x in(-1,1):
        pole((x*w/2,y0,0),(x*w/2,y0,h0-.02),.045,'wood',7,.036); pole((x*w/2,y1,0),(x*w/2,y1,h1-.02),.045,'wood',7,.036); pole((x*w/2,y0-.08,h0-.07),(x*w/2,y1+.08,h1-.07),.028)
    pole((-w/2-.1,y0,h0-.14),(w/2+.1,y0,h0-.14),.030); pole((-w/2-.1,y1,h1-.14),(w/2+.1,y1,h1-.14),.030)
    cloth((-w/2-.16,y0-over,h0+.05),(w/2+.16,y0-over,h0+.05),(-w/2-.16,y1+.14,h1+.08),(w/2+.16,y1+.14,h1+.08),cover,sag*.8,16,10,.016,.02,2); cloth((-w/2-.16,y0-over,h0+.05),(w/2+.16,y0-over,h0+.05),(-w/2-.16,y0-over-.02,h0-.22),(w/2+.16,y0-over-.02,h0-.22),cover,.05*sag/.16,18,2,.012,.04,5)
def StallLinen():   # bread, grain and jars under white linen. The front looks to -Y: 3.4 wide, 2.1 deep, 2.8 high
    roofed(3.1,-.22,.92,2.15,2.60,'linen'); counter(2.7,.66,.86,-.70,'linenochre'); h=.92
    for i in range(7): a=(i%4)*.21-.95; bm=bmesh.new(); bmesh.ops.create_uvsphere(bm,u_segments=10,v_segments=6,radius=.11); [setattr(v.co,'z',v.co.z*.5) for v in bm.verts]; bmesh.ops.translate(bm,verts=bm.verts,vec=(a+(.1 if i>3 else 0),-.82+(.17 if i<4 else .02),h+.05+(.075 if i>3 else 0))); obj('loaf',bm,'bread')
    basket((.05,-.70,h),.22,'dates'); basket((.52,-.72,h),.22,'straw'); basket((.98,-.68,h),.21,'dates') 
    for x,y,s,r in((-1.25,.45,.62,'clay'),(-.85,.55,.5,'blueclay'),(1.2,.5,.66,'clay'),(.8,.6,.46,'clay'),(-1.52,-.62,.5,'clay')): jar((x,y,0),s,r)
    sack(.35,.5,.34); sack(-.25,.55,.30); box((1.0,.32,.34),(0.1,.42+.6,.17),'wood',.02) if False else None
def sack(x,y,r,role='linen',z=0):
    lathe([(r*.75,0),(r*1.0,r*.35),(r*.95,r*.9),(r*.62,r*1.35),(r*.78,r*1.55),(r*.66,r*1.52),(r*.5,r*1.3)],(x,y,z),role,12); bm=bmesh.new(); bmesh.ops.create_uvsphere(bm,u_segments=10,v_segments=6,radius=r*.62); [setattr(v.co,'z',v.co.z*.4) for v in bm.verts]; bmesh.ops.translate(bm,verts=bm.verts,vec=(x,y,z+r*1.36)); obj('grain',bm,'straw')
def StallFruit():   # fruit, vegetables and fish under a striped cloth: 3.4 wide, 2.6 deep, 2.9 high
    roofed(3.1,-.25,1.1,2.2,2.68,'stripes'); counter(2.7,.76,.80,-.78,'linenblue'); h=.86
    heap((-1.0,-.79,h),.24,'pomegranate',9,1,.085); heap((-.42,-.79,h),.24,'fig',16,2,.06); heap((.16,-.79,h),.24,'lemon',11,3,.075)
    for i in range(5): o=lathe([(.004,0),(.045,.06),(.05,.16),(.03,.27),(.012,.31),(.05,.37)],(0,0,0),'fish',8); o.data.transform(Matrix.Translation((.62+.11*i,-.62,h+.05))@Matrix.Rotation(math.radians(82),4,'X')@Matrix.Scale(.6,4,(1,0,0)))
    for i,(x,y) in enumerate(((-1.05,.55),(-.72,.62),(-.9,.36))): bm=bmesh.new(); bmesh.ops.create_uvsphere(bm,u_segments=12,v_segments=8,radius=.17); [setattr(v.co,'x',v.co.x*1.25) for v in bm.verts]; bmesh.ops.translate(bm,verts=bm.verts,vec=(x,y,.16)); obj('melon',bm,'melon')
    basket((.15,.55,0),.30,'dates'); jar((1.2,.6,0),.62); jar((.8,.72,0),.46,'blueclay'); sack(.62,.30,.27); basket((1.58,-.55,0),.22,'straw'); heap((-1.60,-.6,0),.25,'pomegranate',9,6,.085)
def Awning():   # shade for those who drink and talk: 3.2 square, 2.3 high, open to all sides
    roofed(2.7,-1.25,1.25,1.95,2.25,'stripesblue',.20,.18)
def Pavilion():   # the tent of a merchant who came with the caravan: 4.5 square, 3.4 high
    w=1.95
    for a in(-1,1):
        for b in(-1,1): pole((a*w,b*w,0),(a*w,b*w,2.05),.05,'wood',7,.04); pole((a*w*1.28,b*w*1.28,0),(a*(w+.20),b*(w+.20),1.93),.012,'straw',5); box((.08,.08,.22),(a*w*1.28,b*w*1.28,.08),'wood',.01)
    pole((0,0,0),(0,0,3.38),.055,'wood',8,.04); lathe([(.05,0),(.09,.05),(.0,.2)],(0,0,3.34),'gold',8)
    bm=bmesh.new(); n=8; g=[]
    for k in range(7):
        t=k/6; row=[]
        for i in range(4*n):
            s,u=divmod(i,n); u/=n; c=[(-1,-1),(1,-1),(1,1),(-1,1)]; a,b=Vector(c[s]),Vector(c[(s+1)%4]); p=a.lerp(b,u)*(w+.22)*t; z=3.30-(1.28*t**.72)-.16*math.sin(math.pi*u)*t; row.append(bm.verts.new((p.x,p.y,z)) if k else None)
        g.append(row)
    top=bm.verts.new((0,0,3.32))
    for i in range(4*n):
        j=(i+1)%(4*n); bm.faces.new((g[1][i],g[1][j],top)); [bm.faces.new((g[k+1][i],g[k+1][j],g[k][j],g[k][i])) for k in range(1,6)]
    low=[bm.verts.new(v.co+Vector((0,0,-.26-.05*(i%2)))) for i,v in enumerate(g[6])]; [bm.faces.new((low[i],low[(i+1)%(4*n)],g[6][(i+1)%(4*n)],g[6][i])) for i in range(4*n)]
    bmesh.ops.recalc_face_normals(bm,faces=bm.faces[:]); o=obj('roof',bm,'stripesred'); m=o.modifiers.new('s','SOLIDIFY'); m.thickness=.016
    cloth((-w,w,.02),(w,w,.02),(-w,w-.04,1.80),(w,w-.04,1.80),'linenochre',0,18,6,.012,.06,4)
    cloth((-1.4,-1.3,.03),(1.4,-1.3,.03),(-1.4,1.3,.03),(1.4,1.3,.03),'linenred',0,8,8,.02,.008); cloth((-1.15,-1.05,.05),(1.15,-1.05,.05),(-1.15,1.05,.05),(1.15,1.05,.05),'linenblue',0,8,8,.02,.008)
    box((.9,.5,.42),(-.9,1.2,.25),'wood',.02); box((.94,.54,.07),(-.9,1.2,.49),'wood',.02)
    for i,r in enumerate(('linen','linenred','linenblue','linenochre')): box((.55,.34,.075),(-.9,1.2,.57+i*.078),r,.025)
    for i,r in enumerate(('linenochre','linenblue','linenred')): o=lathe([(.10,0),(.11,.02),(.11,1.1),(.10,1.12)],(0,0,0),r,10); o.data.transform(Matrix.Translation((.35+.24*i,1.45-.1*i,.05))@Matrix.Rotation(math.radians(-8),4,'X'))
    jar((1.45,.9,0),.6); jar((1.5,.4,0),.45,'blueclay'); basket((1.4,-.1,.03),.22,'dates')
def Tent():   # goat hair over poles, open to the front, as herdsmen still make it: 4.6 wide, 4.3 deep, 1.9 high
    top=1.9; X=(-2.1,-.7,.7,2.1); H=(1.55,1.9,1.9,1.55); bm=bmesh.new(); g=[]
    for j in range(13):
        v=j/12; y=-1.55+3.45*v; row=[]
        for i in range(17):
            u=i/16; x=-2.2+4.4*u; s=u*3; k=min(2,int(s)); f=s-k; hh=H[k]*(1-f)+H[k+1]*f-.12*math.sin(math.pi*f); z=hh*(1-.14*(1-v/.30) if v<.30 else 1-((v-.30)/.70)**1.5*.93); z=max(.06,z); row.append(bm.verts.new((x*(1+.05*(v>.8)),y,z+.02*noise.noise(Vector((x*2,y*2,3))))))
        g.append(row)
    for j in range(12): [bm.faces.new((g[j][i],g[j][i+1],g[j+1][i+1],g[j+1][i])) for i in range(16)]
    bm.normal_update(); o=obj('roof',bm,'goathair'); m=o.modifiers.new('s','SOLIDIFY'); m.thickness=.025
    for s in(-1,1): cloth((s*2.2,-1.5,1.36),(s*2.25,1.75,.12),(s*2.35,-1.45,.03),(s*2.3,1.75,.03),'goathair',0,8,5,.014,.05,s)
    for x,h in zip(X,H): pole((x,-1.35,0),(x,-1.35,h*.93),.04); pole((x,-.45,0),(x,-.45,h+.01),.042); pole((x*1.05,-2.15,.02),(x,-1.55,h*.87),.012,'straw',5); box((.07,.07,.2),(x*1.05,-2.15,.06),'wood',.01)
    cloth((-1.6,-1.2,.03),(.4,-1.2,.03),(-1.6,.6,.03),(.4,.6,.03),'stripesred',0,8,6,.02,.01); box((.7,.3,.16),(-1.2,.35,.12),'linenblue',.05); box((.6,.28,.15),(-.4,.4,.12),'linenred',.05); jar((1.3,-.9,0),.5); jar((1.65,-.6,0),.38,'blueclay'); basket((.95,-.6,0),.22,'dates'); sack(1.5,.1,.3)
def Jar(): jar((0,0,0),1.0,'clay',0,16)
def JarBlue(): jar((0,0,0),1.0,'blueclay',0,16)
def Amphora():
    lathe([(.0,0),(.05,.02),(.16,.16),(.25,.42),(.26,.60),(.18,.76),(.095,.84),(.085,.95),(.125,.985),(.12,1.0),(.07,.99),(.06,.9)],(0,0,0),'clay',14)
    for s in(-1,1): P=[(s*.085,.93),(s*.20,.90),(s*.235,.80),(s*.19,.72)]; [pole((a[0],0,a[1]),(b[0],0,b[1]),.022,'clay',6) for a,b in zip(P,P[1:])]
def Basket(): basket((0,0,0),.5,'dates')
def Boat():   # bundles of papyrus tied together: 2.6 long, .8 wide, 1.1 high
    for k,(w,z,r) in enumerate(((0,.12,.17),(-.20,.20,.13),(.20,.20,.13),(-.33,.32,.085),(.33,.32,.085))):
        P=[]
        for i in range(13):
            t=i/12*2-1; P.append(Vector((w*(1-abs(t)**2.2*.92),1.45*t*(1-.05*abs(t)),z*(1-.4*abs(t)**2)+.78*abs(t)**3.4)))
        for i,(a,b) in enumerate(zip(P,P[1:])): q=lambda j:r*(1-.62*abs(j/12*2-1)**2.4); pole(a,b,q(i),'reedgreen' if k<3 else 'straw',9,q(i+1))
    for y in(-.9,-.45,0,.45,.9):
        n=10; pts=[Vector((.40*(1-abs(y/1.45)**2.2*.8)*math.cos(math.pi+math.pi*i/n),y,.30+.55*abs(y/1.45)**3.4-.29*math.sin(math.pi*i/n)*(1-abs(y/1.45)**2*.5))) for i in range(n+1)]; [pole(a,b,.014,'straw',5) for a,b in zip(pts,pts[1:])]
    pole((.05,-.6,.38),(.35,1.15,.62),.022); box((.05,.34,.10),(.40,1.32,.66),'wood',.01,turn=(math.radians(-9),'Z')); basket((0,.25,.26),.17,'straw'); 
def Papyrus():   # a clump that grows in the water: about 1 high
    r=random.Random(4)
    for i in range(13):
        a,d=r.random()*6.28,.16*math.sqrt(r.random()); h=.62+.40*r.random(); q=Vector((d*math.cos(a),d*math.sin(a),0)); e=q+Vector((.24*math.cos(a)*r.random(),.24*math.sin(a)*r.random(),h)); m=q.lerp(e,.5)+Vector((-.03*math.cos(a),-.03*math.sin(a),.02)); pole(q,m,.011,'leafB',5,.009); pole(m,e,.009,'leafB',5,.007)
        n=13; bm=bmesh.new()
        for k in range(n):
            b=k*2.399; up=.95-1.15*((k+.5)/n); u=Vector((math.cos(b)*math.sqrt(max(.05,1-up*up)),math.sin(b)*math.sqrt(max(.05,1-up*up)),up)); L=.15+.05*r.random(); s=u.cross(Vector((0,0,1))).normalized()*.011; tip=e+u*L+Vector((0,0,-.03)); vs=[bm.verts.new(p) for p in(e-s*.4,e+s*.4,e+u*L*.6+s,tip,e+u*L*.6-s)]; bm.faces.new(vs)
        obj('umbel',bm,'leafA',True)
    for i in range(9): a=r.random()*6.28; q=Vector((.12*math.cos(a),.12*math.sin(a),0)); e=q+Vector((.30*math.cos(a),.30*math.sin(a),.38+.25*r.random())); bm=bmesh.new(); s=Vector((-math.sin(a),math.cos(a),0))*.018; m=q.lerp(e,.55)+Vector((0,0,.10)); vs=[bm.verts.new(p) for p in(q-s,q+s,m+s,e,m-s)]; bm.faces.new(vs); obj('blade',bm,'leafC',True)
ALL={'Pylon':('Temple Pylon',2048,7.6,2.6),'Gate':('Village Gate',2048,7,1.8),'Shrine':('Inner Shrine',2048,5.6,1.7),'Column':('Papyrus Column',1024,5,2.2),'Broken':('Fallen Column',1024,3,.6),'Obelisk':('Obelisk',1024,6.4,3),'Stele':('Painted Stele',1024,2.8,1.1),'Jackal':('Anubis Guardian',1024,3,1),'Cat':('Cat of Bastet',1024,2,.7),'Tower':('Guard Tower',2048,7,2.6),'StallLinen':('Bread Stall',1024,4.4,1.1),'StallFruit':('Fruit Stall',1024,4.4,1.1),'Awning':('Tea Awning',1024,4,1),'Pavilion':('Merchant Tent',2048,5.6,1.4),'Tent':('Goat Hair Tent',1024,5.6,.9),'Jar':('Clay Jar',512,1.6,.5),'JarBlue':('Painted Jar',512,1.6,.5),'Amphora':('Amphora',512,1.6,.5),'Basket':('Date Basket',512,1.6,.3),'Boat':('Papyrus Boat',1024,3.4,.4),'Papyrus':('Papyrus',1024,1.6,.5)}
if __name__=='__main__':
    for w in sys.argv[sys.argv.index('--')+1:]:
        n,size,view,mid=ALL[w]; reset(); globals()[w](); finish(n,size,normal=size>512 and w!='Papyrus',crown=(0,0,.45) if w=='Papyrus' else None); picture(f'{OUT}/view {n}.png',(0,0,mid),view)
