import sys,os; sys.path.insert(0,os.path.dirname(os.path.abspath(__file__))); from lib import *
# A donkey of about 1.15 m at the shoulder; it looks to -Y. Head, tail and legs are parts of their own, so that they can move.
def blob(rings,role,n=16,name='b',closed=True):
    """A body from rings (x, y, z, half width, half height, pitch)."""
    bm=bmesh.new(); R=[]
    for x,y,z,w,h,a in rings:
        c=[]
        for i in range(n):
            t=2*math.pi*i/n; sx=math.copysign(abs(math.cos(t))**.88,math.cos(t))*w; sz=math.copysign(abs(math.sin(t))**.92,math.sin(t))*h; c.append(bm.verts.new((x+sx,y-sz*math.sin(a),z+sz*math.cos(a))))
        R.append(c)
    for a,b in zip(R,R[1:]):
        for i in range(n): bm.faces.new((a[i],b[i],b[(i+1)%n],a[(i+1)%n]))
    if closed: bm.faces.new(R[0]); bm.faces.new(R[-1][::-1])
    bmesh.ops.recalc_face_normals(bm,faces=bm.faces); o=obj(name,bm,role); s=o.modifiers.new('s','SUBSURF'); s.levels=1; return o
def eyeball(x,y,z,r,role): bm=bmesh.new(); bmesh.ops.create_uvsphere(bm,u_segments=10,v_segments=8,radius=r); bmesh.ops.translate(bm,verts=bm.verts,vec=(x,y,z)); return obj('eye',bm,role)
def leg(x,y,top,front):
    k=.0; kn=.46 if front else .54
    blob([(x,y,top,.085,.10,math.pi/2),(x,y+(.0 if front else .05),top-.16,.070,.085,math.pi/2),(x,y+(.0 if front else .02),kn+.06,.045,.052,math.pi/2),(x,y+(-.005 if front else .05),kn-.02,.046,.052,math.pi/2),(x,y+(.0 if front else .045),kn-.14,.030,.034,math.pi/2),(x,y+(.0 if front else .02),.16,.029,.032,math.pi/2),(x,y-.01,.11,.038,.042,math.pi/2)],'fur',10)
    blob([(x,y-.012,.125,.038,.042,math.pi/2),(x,y-.03,.06,.044,.052,math.pi/2),(x,y-.036,.0,.052,.062,math.pi/2)],'hoof',10)
def body():
    blob([(0,.62,.90,.05,.06,0),(0,.58,.89,.15,.17,0),(0,.42,.88,.205,.225,0),(0,.18,.85,.225,.235,0),(0,-.08,.84,.225,.235,0),(0,-.30,.86,.195,.235,0),(0,-.45,.88,.15,.20,-.1),(0,-.53,.90,.075,.11,-.2)],'fur',18)
def load(kind):
    cloth((-.30,-.18,.86),(.30,-.18,.86),(-.30,.40,.86),(.30,.40,.86),'linenred',0,14,8,.02,.0)
    c=bpy.context.collection.objects[-1]
    for v in c.data.vertices: t=v.co.x/.30; v.co.z=.86+.262*math.sqrt(max(0,1-(t*.92)**2))-(.03 if abs(t)>.9 else 0)
    for y in(-.16,-.10,.32,.38):
        o=cloth((-.30,y-.02,.86),(.30,y-.02,.86),(-.30,y+.02,.86),(.30,y+.02,.86),'linenochre' if y in(-.16,.38) else 'linenblue',0,14,1,.012,0)
        for v in o.data.vertices: t=v.co.x/.30; v.co.z=.872+.262*math.sqrt(max(0,1-(t*.92)**2))-(.03 if abs(t)>.9 else 0)
    if kind=='jars':
        for y in(-.08,.30): pole((-.40,y,1.13),(.40,y,1.13),.022)
        for s in(-1,1):
            for y in(-.08,.30): pole((s*.38,y,1.14),(s*.38,y,.74),.014,'straw',5)
            pole((s*.38,-.12,.76),(s*.38,.36,.76),.018); 
            lathe([(.13,0),(.20,.10),(.22,.22),(.215,.23)],(s*.38,.11,.62),'straw',14)
            jar((s*.38,.11,.68),.58,'clay',0,16); lathe([(.085,0),(.098,.02),(.05,.045),(.0,.05)],(s*.38,.11,1.245),'linen',10)
    else:
        for s in(-1,1):
            blob([(s*.33,-.16,.86,.05,.10,0),(s*.34,-.10,.84,.15,.22,0),(s*.35,.12,.82,.17,.25,0),(s*.34,.34,.84,.14,.22,0),(s*.33,.40,.86,.05,.10,0)],'linen',14)
            for y in(.0,.24):
                q=[(s*.345+.176*math.cos(k*math.pi/8),y,.825+.255*math.sin(k*math.pi/8)) for k in range(17)]
                for a,b in zip(q,q[1:]): pole(a,b,.012,'straw',5)
        pole((-.36,.12,1.215),(.36,.12,1.215),.085,'reed',14)
        for x in(-.22,.22): pole((x-.02,.12,1.215),(x+.02,.12,1.215),.092,'linenred',14)
def head():   # the neck starts at the shoulder
    blob([(0,-.36,.90,.135,.21,-.75),(0,-.47,.99,.105,.165,-.85),(0,-.57,1.10,.080,.130,-.90),(0,-.655,1.22,.070,.110,-.8)],'fur',14)
    blob([(0,-.61,1.31,.050,.055,.5),(0,-.69,1.28,.090,.115,.5),(0,-.79,1.21,.088,.112,.6),(0,-.92,1.10,.064,.080,.7)],'fur',14)
    blob([(0,-.895,1.122,.060,.076,.7),(0,-.965,1.055,.062,.072,.7),(0,-1.03,.995,.061,.064,.7),(0,-1.058,.968,.036,.038,.7)],'muzzle',14)
    for s in(-1,1):
        eyeball(s*.076,-.775,1.262,.023,'dark'); eyeball(s*.036,-1.052,1.012,.011,'dark')
        o=blob([(s*.052,-.655,1.36,.022,.020,1.35),(s*.075,-.640,1.43,.040,.024,1.3),(s*.105,-.625,1.54,.045,.022,1.3),(s*.125,-.615,1.63,.028,.016,1.3),(s*.132,-.612,1.68,.008,.008,1.3)],'fur',10)
        blob([(s*.066,-.662,1.42,.018,.008,1.3),(s*.098,-.650,1.53,.026,.008,1.3),(s*.118,-.640,1.61,.012,.006,1.3)],'muzzle',8)
    for i in range(12): t=i/11; y=-.33-.27*t; z=1.085+.245*t; box((.028,.05,.10),(0,y+.045,z+.02),'furdark',.008,0,0,turn=(math.radians(38),'X'))
    for a,b in(((-.085,-.745,1.345),(.085,-.745,1.345)),): pole(a,b,.012,'linenred',6)
    for s in(-1,1): pole((s*.092,-.745,1.345),(s*.075,-.925,1.12),.011,'linenred',6)
    pole((-.070,-.878,1.186),(.070,-.878,1.186),.011,'linenred',6)
def tail(): 
    pole((0,.60,1.00),(0,.70,.86),.026,'fur',8,.020); pole((0,.70,.86),(0,.73,.62),.020,'fur',8,.015); blob([(0,.73,.64,.016,.016,math.pi/2),(0,.735,.54,.036,.036,math.pi/2),(0,.735,.44,.026,.026,math.pi/2),(0,.735,.37,.006,.006,math.pi/2)],'furdark',8)
kind=sys.argv[-1]; name='Donkey with '+('water jars' if kind=='jars' else 'grain sacks')
reset(); groups=[]
def group(label,f,pivot):
    before=set(bpy.data.objects); f(); groups.append((label,[o.name for o in bpy.data.objects if o not in before],pivot))
group('Body',lambda:(body(),load(kind)),(0,0,0)); group('Head',head,(0,-.42,.98)); group('Tail',tail,(0,.60,.99))
for lab,x,y,top,fr in(('Leg FL',.115,-.33,.80,True),('Leg FR',-.115,-.33,.80,True),('Leg BL',.115,.42,.86,False),('Leg BR',-.115,.42,.86,False)): group(lab,lambda:leg(x,y,top,fr),(x,y,top-.03))
dg=bpy.context.evaluated_depsgraph_get(); mark={}
for i,(l,names,p) in enumerate(groups):
    for n in names:
        o=bpy.data.objects[n]; me=bpy.data.meshes.new_from_object(o.evaluated_get(dg)); o.modifiers.clear(); o.data=me; at=me.attributes.new('part','INT','FACE'); at.data.foreach_set('value',[i]*len(me.polygons))
o=finish(name,1024,.6,normal=False,margin=.003); s=bpy.context.scene; picture(f'{OUT}/view Donkey {kind}.png',(0,0,.75),2.6,yaw=60,pitch=30,w=800,h=700)
# take the painted animal apart again
parts=[]; root=bpy.data.objects.new(name,None); s.collection.objects.link(root)
for i,(l,_,p) in enumerate(groups):
    c=o.copy(); c.data=o.data.copy(); c.name=c.data.name=l; s.collection.objects.link(c); bm=bmesh.new(); bm.from_mesh(c.data); lay=bm.faces.layers.int['part']; bmesh.ops.delete(bm,geom=[f for f in bm.faces if f[lay]!=i],context='FACES'); bmesh.ops.translate(bm,verts=bm.verts,vec=-Vector(p)); bm.to_mesh(c.data); bm.free(); c.location=p; c.parent=root; parts.append(c)
bpy.data.objects.remove(o); export([root]+parts,name); print('DONE parts',[(p.name,len(p.data.polygons)) for p in parts])
