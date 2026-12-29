import sys,os; sys.path.insert(0,os.path.dirname(os.path.abspath(__file__))); from lib import *
# The Theban hills behind Deir el-Medina, with el-Qurn, the peak that looks like a pyramid by itself.
from mathutils.bvhtree import BVHTree
def smooth(a,b,x): t=max(0,min(1,(x-a)/(b-a))); return t*t*(3-2*t)
# (part of the radius, part of the height, kind) from the foot to the top: r = rubble, c = cliff, l = ledge
PEAK=[(1.0,-.02,'r'),(.93,.045,'r'),(.855,.105,'r'),(.835,.14,'c'),(.80,.30,'c'),(.775,.335,'c'),(.70,.352,'l'),(.60,.375,'l'),(.53,.43,'r'),(.505,.47,'c'),(.465,.615,'c'),(.445,.645,'c'),(.385,.665,'l'),(.31,.72,'r'),(.285,.755,'c'),(.235,.855,'c'),(.16,.905,'r'),(.07,.975,'r'),(.0,1.0,'r')]
LOW=[(1.0,-.02,'r'),(.93,.06,'r'),(.855,.13,'r'),(.835,.18,'c'),(.79,.43,'c'),(.765,.475,'c'),(.68,.50,'l'),(.56,.53,'l'),(.49,.60,'r'),(.465,.66,'c'),(.40,.86,'c'),(.375,.90,'c'),(.25,.95,'l'),(.0,1.0,'l')]
def hill(W,D,H,peak,seed,prof=PEAK,na=250,fine=5,square=3.2,role='rock'):
    """The foot fills a rough square of half sizes W and D; flat-topped steps of upright stone lead to the peak."""
    P=[]
    for (r0,h0,k0),(r1,h1,k1) in zip(prof,prof[1:]):
        m=fine if k1=='c' else max(2,fine-2)
        for i in range(m): t=i/m; P.append((r0+(r1-r0)*t,h0+(h1-h0)*t,k1))
    P.append(prof[-1]); bm=bmesh.new(); R=[]
    for r,h,k in P[:-1]:
        ring=[]
        for i in range(na):
            a=2*math.pi*i/na; ca,sa=math.cos(a),math.sin(a); base=(abs(ca)**square+abs(sa)**square)**(-1/square); circ=1.0+.0*a
            shape=base*smooth(0,1,r)*1.0+circ*(1-smooth(0,1,r)); front=smooth(.35,.95,-sa)
            q=Vector((ca*2.1,sa*2.1,seed)); low=noise.noise(q)*.5+noise.noise(q*2.3)*.3
            rr=r*(1+low*.16*smooth(1.0,.8,r)*smooth(0,.3,r)); hh=h*(1+.16*noise.noise(q*1.3+Vector((5,0,0)))*smooth(.05,.3,h)*smooth(1,.8,h))
            if r>.835: rr=.835+(rr-.835)*(1-.72*front) if rr>.835 else rr   # less rubble before the tombs
            # upright columns and clefts in the cliffs
            k0=6.5*max(.12,r)**.85; f=Vector((ca*k0,sa*k0,seed*3+h*2.2)); col=1-abs(noise.noise(f))*2; col2=1-abs(noise.noise(f*2.3+Vector((0,0,h*3))))*2; cleft=smooth(.16,.0,abs(noise.noise(Vector((ca*k0*.48,sa*k0*.48,seed*5+h*1.5)))))
            amp=.050 if k=='c' else .020; rr-=amp*(.65*max(0,col)+.35*max(0,col2))*smooth(0,.55,r); rr-=(.075 if k=='c' else .030)*cleft*smooth(.05,.6,r)*(1-.8*front*(h<.36))
            x=ca*rr*shape*W; y=sa*rr*shape*D; s=1-r; z=hh*H+(noise.noise(Vector((x*.42,y*.42,seed)))*.75+noise.noise(Vector((x*1.1,y*1.1,seed)))*.38)*smooth(.52,.75,h); w=noise.noise_vector(Vector((x*1.5,y*1.5,z*1.5+seed)))*.11*smooth(0,.1,h); d2=noise.noise_vector(Vector((x*4,y*4,z*4)))*.035*smooth(0,.1,h)
            x=max(-W,min(W,x+w.x+d2.x)); y=max(-D,min(D,y+w.y+d2.y)); ring.append(bm.verts.new((x+peak[0]*s,y+peak[1]*s,z+(w.z+d2.z)*(.7 if k!='l' else .4))))
        R.append(ring)
    top=bm.verts.new((peak[0],peak[1],H*1.01))
    for a,b in zip(R,R[1:]):
        for i in range(na): bm.faces.new((a[i],a[(i+1)%na],b[(i+1)%na],b[i]))
    for i in range(na): bm.faces.new((R[-1][i],R[-1][(i+1)%na],top))
    bm.normal_update(); tree=BVHTree.FromBMesh(bm); o=obj('hill',bm,role)
    def height(x,y): hit=tree.ray_cast(Vector((x,y,50)),Vector((0,0,-1))); return hit[0].z if hit[0] else 0
    def face(x,w,z,h): 
        ys=[]
        for i in range(7):
            for j in range(6): hit=tree.ray_cast(Vector((x-w/2+w*i/6,-60,z+.15+(h-.15)*j/5)),Vector((0,1,0))); ys.append(hit[0].y if hit[0] else 0)
        ys.sort(); return ys[len(ys)//6]
    height.face=face; return o,height
def boulders(height,spots,seed):
    random.seed(seed)
    for x,y,r in spots:
        bm=bmesh.new(); bmesh.ops.create_icosphere(bm,subdivisions=4 if r>.5 else 3,radius=r)
        for v in bm.verts: v.co.z*=.72; v.co+=Vector(noise.noise_vector(v.co*1.3/r+Vector((x,y,seed))))*r*.42; v.co+=Vector(noise.noise_vector(v.co*4/r))*r*.07
        bmesh.ops.rotate(bm,verts=bm.verts,matrix=Matrix.Rotation(random.uniform(0,6),3,'Z')); bmesh.ops.translate(bm,verts=bm.verts,vec=(x,y,max(0,height(x,y))+r*.25)); obj('rock',bm,'rock')
def tomb(hh,x,z=0,w=1.0,h=1.45,seed=0):
    """A door cut in the cliff, in a front of smooth white stone, with a small yard."""
    y=hh.face(x,w+.9,z,h+.7)-.12
    box((w+1.0,2.2,h+.80),(x,y+1.08,z+(h+.80)/2-.1),'plaster',.05,3,.02,.04,seed)
    box((w+1.25,.40,.13),(x,y+.04,z+h+.68),'stone',.03); box((w+1.02,.12,.10),(x,y-.02,z+h+.55),'red',.02)
    door(x,y-.03,z+.02,w*.74,h*.90); box((w*1.5,.75,.10),(x,y-.42,z+.02),'stone',.03)
    for s in(-1,1): box((.16,1.05,.62),(x+s*(w/2+.42),y-.50,z+.28),'plaster',.05,2,.02,.05,seed+s)
    jar((x+w/2+.18,y-.30,z+.02),.38,'clay' if seed%2 else 'blueclay')
def onledge(hh,x,y,s,seed):
    zs=sorted(hh(x+a*s,y+b*s) for a in(-1.2,-.6,0,.6,1.2) for b in(-1.0,-.5,0,.6,1.2)); z=zs[len(zs)//2]; box((3.0*s,2.9*s,.9),(x,y+.05,z-.42),'mud',.08,3,.05,-.05,seed); chapel(x,y,z+.02,s,False,seed)
def chapel(x,y,z,s=1.0,yard=True,seed=0):
    """A tomb chapel of the workmen: a yard, a white hall, and a small steep pyramid of bricks on its roof."""
    v0=set(bpy.data.objects)
    if yard:
        for sx in(-1,1): box((.16,1.9,.72),(sx*1.12,-1.55,.36),'plaster',.05,3,.02,0,seed+sx)
        for sx in(-1,1): box((.78,.34,1.25),(sx*.80,-2.5,.62),'plaster',.05,2,.015,.14,seed+3); box((.86,.40,.10),(sx*.80,-2.5,1.26),'stone',.03)
        box((.24,.16,.62),(.58,-.85,.31),'carved',.05); box((.16,.02,.40),(.58,-.935,.34),'red',.0); jar((-.72,-.85,0),.42); jar((-.75,-1.25,0),.32,'blueclay'); basket((.7,-1.35,0),.17,'straw')
    room(-1.2,1.2,-.6,1.2,0,1.85,'plaster',.14,.10,.05,seed); door(0,-.6,0,.64,1.22); box((2.5,.18,.12),(0,-.62,1.80),'stone',.03)
    for sx in(-1,1): pole((sx*.62,-.78,0),(sx*.62,-.78,1.5),.075,'plaster',10); lathe([(.07,0),(.13,.12),(.15,.18),(.06,.19)],(sx*.62,-.78,1.46),'gold',10)
    box((1.7,.5,.10),(0,-.76,1.70),'stone',.025)
    bm=bmesh.new(); b=.98; H=2.15; z0=1.76; base=[bm.verts.new((a*b,.30+c*b*.86,z0)) for a,c in((-1,-1),(1,-1),(1,1),(-1,1))]; k=.24; topv=[bm.verts.new((a*b*k,.30+c*b*.86*k,z0+H*(1-k))) for a,c in((-1,-1),(1,-1),(1,1),(-1,1))]
    for i in range(4): bm.faces.new((base[i],base[(i+1)%4],topv[(i+1)%4],topv[i]))
    bmesh.ops.subdivide_edges(bm,edges=bm.edges[:],cuts=4,use_grid_fill=True); rough(bm,.022,2.2,seed); obj('pyr',bm,'plaster',True,.03)
    bm=bmesh.new(); base=[bm.verts.new((a*b*(k+.03),.30+c*b*.86*(k+.03),z0+H*(1-k))) for a,c in((-1,-1),(1,-1),(1,1),(-1,1))]; t=bm.verts.new((0,.30,z0+H*1.03))
    for i in range(4): bm.faces.new((base[i],base[(i+1)%4],t))
    obj('tip',bm,'stone',False,.012); 
    box((.42,.10,.52),(0,-.36,2.42),'stone',.02); box((.28,.06,.36),(0,-.40,2.40),'dark',0); box((.13,.05,.26),(0,-.41,2.37),'red',.03)
    c,q=math.cos(0),0
    for o in set(bpy.data.objects)-v0: o.data.transform(Matrix.Translation((x,y,z))@Matrix.Scale(s,4)); o.data.update()
def path(points,height,w=.5):
    bm=bmesh.new(); prev=None
    P=[]; 
    for a,b in zip(points,points[1:]):
        for i in range(8): P.append(Vector(a).lerp(Vector(b),i/8))
    for i,p in enumerate(P[:-1]):
        d=(P[i+1]-p).normalized(); s=Vector((-d.y,d.x)); c=[]
        for k in(-1,0,1): q=p+s*w*.5*k; c.append(bm.verts.new((q.x,q.y,height(q.x,q.y)+.05+.02*(k==0))))
        if prev:
            for k in range(2): bm.faces.new((prev[k],prev[k+1],c[k+1],c[k]))
        prev=c
    obj('path',bm,'mud')
# Sizes are in the metres of the scene. The front looks to -Y: that is the village.
def Peak():
    o,h=hill(7.3,7.3,8.9,(.2,1.1),3.0)
    for i,x in enumerate((-3.7,-.2,3.5)): tomb(h,x,0,(.95,1.1,.95)[i],(1.4,1.55,1.4)[i],i+1)
    onledge(h,-1.9,-4.0,.60,7); onledge(h,1.75,-4.05,.56,8); boulders(h,[(-6.1,-5.6,.5),(-5.5,-6.2,.3),(6.2,-5.7,.55),(5.5,-6.3,.28),(1.7,-6.5,.3),(-2.0,-6.6,.26),(6.6,1.2,.45),(-6.7,2.2,.5),(-6.3,5.6,.6),(5.9,6.0,.5)],2)
def East():
    o,h=hill(6.1,6.1,6.4,(.7,.9),9.0,LOW); tomb(h,-2.3,0,.95,1.4,11); tomb(h,1.5,0,1.0,1.45,12); onledge(h,-.5,-3.2,.60,13)
    boulders(h,[(-5.0,-4.9,.5),(-4.4,-5.4,.3),(4.9,-5.0,.5),(-.4,-5.5,.28),(5.5,1.0,.4),(-5.6,1.5,.45),(4.6,5.2,.5)],4)
def West():
    o,h=hill(4.9,4.9,5.4,(.3,.8),15.0,LOW,210); tomb(h,.9,0,.9,1.35,21); onledge(h,-1.3,-2.6,.52,22); boulders(h,[(-4.0,-4.1,.42),(4.0,-4.0,.4),(4.4,.6,.35),(-4.4,1.4,.4),(-1.2,-4.5,.26)],6)
def Chapel():   # stands where the sphinx was: 2.4 wide and 6.4 long there, 1.23 times larger in the village
    chapel(0,1.4,0,1.0,True,31); box((.9,3.2,.04),(0,-1.6,.0),'stone',.01)
def Outcrop():   # low rocks at the foot of the cliffs
    o,h=hill(2.6,1.7,1.5,(.2,.2),41.0,LOW,120,3,2.4); boulders(h,[(-2.3,-1.1,.32),(2.2,-1.2,.36),(1.5,1.3,.25),(-2.4,.7,.22)],8)
def Dune():   # one crescent of sand: a long side to the wind and a steep side in its lee
    bm=bmesh.new(); nx,ny=88,56; g=[]
    for j in range(ny+1):
        row=[]
        for i in range(nx+1):
            x=-3.55+7.1*i/nx; y=-2.15+4.3*j/ny; u,v=x/3.55,y/2.15; crest=.16+.46*v*v+.05*math.sin(v*4.2+1); e=1-smooth(.55,1.0,math.hypot(u*.96,v*.98)); up=smooth(-1.02,crest,u); down=1-smooth(crest,crest+.30,u)*.86
            z=1.36*(1-.55*v*v)*(up**1.25)*down*e+.05*noise.noise(Vector((x*.7,y*.7,3)))*e; row.append(bm.verts.new((x,y,z-.05*(1-smooth(0,.12,e)))))
        g.append(row)
    for j in range(ny):
        for i in range(nx): bm.faces.new((g[j][i],g[j][i+1],g[j+1][i+1],g[j+1][i]))
    bm.normal_update(); obj('dune',bm,'sand')
def Rocks():   # a group of weathered limestone blocks
    boulders(lambda x,y:-.12,[(0,0,.62),(.72,.30,.36),(-.58,.42,.30),(.40,-.62,.22),(-.72,-.38,.18)],23)
S={'Dune':('Sand Dune',1024),'Rocks':('Desert Rocks',1024),'Peak':('Theban Peak',2048),'East':('Theban Cliff East',2048),'West':('Theban Cliff West',2048),'Chapel':('Tomb Chapel',2048),'Outcrop':('Desert Outcrop',1024)}
for w in sys.argv[sys.argv.index('--')+1:]:
    reset(); globals()[w](); n,px=S[w]; o=finish(n,px,.6); m=max(o.dimensions); picture(f'{OUT}/view {n}.png',(0,-m*.06,o.dimensions.z*.38),m*1.15,yaw=25 if w!='Chapel' else 35,pitch=40,w=1100,h=800)
