import sys,os; sys.path.insert(0,os.path.dirname(os.path.abspath(__file__))); from lib import *
def tube(path,radii,role,n=8,cap=True):
    bm=bmesh.new(); rings=[]
    for i,p in enumerate(path):
        d=(Vector(path[min(i+1,len(path)-1)])-Vector(path[max(i-1,0)])).normalized(); q=d.to_track_quat('Z','X').to_matrix(); rings.append([bm.verts.new(Vector(p)+q@Vector((radii[i]*math.cos(2*math.pi*k/n),radii[i]*math.sin(2*math.pi*k/n),0))) for k in range(n)])
    for a,b in zip(rings,rings[1:]):
        for k in range(n): bm.faces.new((a[k],a[(k+1)%n],b[(k+1)%n],b[k]))
    if cap: bm.faces.new(rings[-1])
    return obj('tube',bm,role)
def palm(h,lean,seed,fronds=26,length=1.75,leaf=.40,trunk=.15,skirt=9,dates=3,pairs=17):
    random.seed(seed); P=[Vector((lean*(t**1.8),lean*.25*math.sin(t*2.2),h*t)) for t in [i/16 for i in range(17)]]
    # the trunk: rings of old leaf bases
    path=[];rad=[]
    for i in range(len(P)-1):
        for k in range(2):
            t=k/2; path.append(P[i].lerp(P[i+1],t)); r=trunk*(1.25-.45*min(1,(i+t)/5) if i<5 else .82); rad.append(r*(1.13 if k==0 else .94))
    path.append(P[-1]); rad.append(trunk*.9); tube(path,rad,'trunk',10)
    top=P[-1]
    for i in range(26):   # cut stems under the crown
        a=i*2.4; z=-.05-.42*(i/26); d=Vector((math.cos(a),math.sin(a),.9)); p=top+Vector((math.cos(a)*trunk*.72,math.sin(a)*trunk*.72,z)); pole(p,p+d*.13,.040,'trunk',5,.022)
    def frond(a,up,L,role,droop,dry=False):
        d=Vector((math.cos(a),math.sin(a),0)); pts=[]; ang=up; p=top+d*trunk*.45+Vector((0,0,.03)); n=12
        for i in range(n+1): pts.append(p.copy()); ang-=droop/n*(.5+1.3*i/n); p=p+(d*math.cos(ang)+Vector((0,0,math.sin(ang))))*(L/n)
        tube(pts,[.026*(1-.85*i/n)+.003 for i in range(n+1)],'leafC' if not dry else 'straw',4,False)
        bm=bmesh.new(); side=Vector((-d.y,d.x,0))
        for k in range(pairs):
            t=.16+.84*(k+.5)/pairs; f=t*n; i=min(int(f),n-1); q=pts[i].lerp(pts[i+1],f-i); ax=(pts[i+1]-pts[i]).normalized(); nor=side.cross(ax).normalized(); ln=leaf*L/1.75*(math.sin(math.pi*min(1,.18+t*.86))**.7)*(random.uniform(.88,1.1))
            for s in(-1,1):
                out=(side*s*.80+ax*.62+nor*(-.34 if nor.z<0 else .34)*(1 if not dry else -.3)).normalized(); tip=q+out*ln+Vector((0,0,-.22*ln-random.uniform(0,.04))); mid=q+out*ln*.5+Vector((0,0,.015)); w=ax*.028*(1.25 if ln>.2 else .9)
                v=[bm.verts.new(x) for x in(q-w*.6,q+w*.6,mid+w,mid-w,tip)]; bm.faces.new(v[:4]); bm.faces.new((v[3],v[2],v[4]))
        obj('leaf',bm,role,False)
    for i in range(fronds):
        u=i/fronds; a=i*2.39996+random.uniform(-.15,.15); up=math.radians(80-86*u+random.uniform(-6,6)); frond(a,up,length*random.uniform(.90,1.08)*(.72+.28*min(1,u*2.4)),random.choice(['leafA','leafB','leafA']) if u<.88 else 'leafC',math.radians(62+40*u))
    for i in range(skirt): frond(i*2.4+.7,math.radians(-28-random.uniform(0,18)),length*.62,'straw',math.radians(52),True)
    for i in range(dates):   # bunches of dates on orange stems
        a=i*2.1+.4; d=Vector((math.cos(a),math.sin(a),0)); s=top+d*trunk*.7; e=s+d*.24+Vector((0,0,-.12)); pole(s,e,.016,'gold',5); 
        for k in range(26):
            q=e+Vector((random.gauss(0,.050),random.gauss(0,.050),-random.uniform(0,.30))); bm=bmesh.new(); bmesh.ops.create_icosphere(bm,subdivisions=1,radius=.030); bmesh.ops.translate(bm,verts=bm.verts,vec=q); obj('date',bm,'dates')
def tree(h,seed,spread,clumps,leafrole,dens,r0,leafsize):
    random.seed(seed); ends=[]
    def grow(p,d,L,r,lev):
        pts=[p]; n=5
        for i in range(n): d=(d+Vector((random.gauss(0,.16),random.gauss(0,.16),random.gauss(.03,.08)))).normalized(); p=p+d*L/n; pts.append(p)
        tube(pts,[r*(1-.45*i/n) for i in range(n+1)],'bark',7 if lev==0 else 5)
        if lev>=2: ends.append(p); return
        if lev==1: ends.append(pts[3])
        for k in range(3 if lev==0 else 3): a=k*2.1+random.uniform(-.5,.5); grow(pts[-1] if k else pts[-2],(d*.55+Vector((math.cos(a),math.sin(a),.25))*spread).normalized(),L*.72,r*.55,lev+1)
    for k in range(clumps): a=k*2.3+.4; grow(Vector((math.cos(a)*.05,math.sin(a)*.05,0)),Vector((math.cos(a)*.28,math.sin(a)*.28,1)).normalized(),h*.42,r0,0)
    bm=bmesh.new(); bm2=bmesh.new()
    for e in ends:   # flat crowns of small leaves
        for i in range(dens):
            v=Vector((random.gauss(0,1),random.gauss(0,1),random.gauss(0,.42))); v=v.normalized()*random.random()**.4; q=e+Vector((v.x*h*.17,v.y*h*.17,v.z*h*.10+.03)); a=random.uniform(0,6.28); u=Vector((math.cos(a),math.sin(a),random.uniform(-.2,.45))).normalized(); w=Vector((-u.y,u.x,random.uniform(-.3,.3))); s=leafsize*random.uniform(.7,1.25); t=bm if random.random()<.6 else bm2
            vs=[t.verts.new(x) for x in(q-u*s,q+w*s*.42,q+u*s,q-w*s*.42)]; t.faces.new(vs)
    obj('leaves',bm,leafrole,False); obj('leaves2',bm2,'leafS' if leafrole=='leafS' else 'leafB',False)
def tuft(h,seed,n,flowers):   # halfa grass of the desert edge
    random.seed(seed)
    bm=bmesh.new(); bm2=bmesh.new()
    for i in range(n):
        a=random.uniform(0,6.28); r=random.random()**.6*.18; p=Vector((math.cos(a)*r,math.sin(a)*r,0)); lean=random.uniform(.15,.85); L=h*random.uniform(.6,1.1); w=Vector((-math.sin(a),math.cos(a),0))*.017; prev=None; t=bm if random.random()<.62 else bm2
        for k in range(5):
            u=k/4; q=p+Vector((math.cos(a)*lean*L*u*u*.8,math.sin(a)*lean*L*u*u*.8,L*(u-.28*lean*u*u))); ww=w*(1-u*.92); v=(t.verts.new(q-ww),t.verts.new(q+ww))
            if prev: t.faces.new((prev[0],prev[1],v[1],v[0]))
            prev=v
        if i<flowers*4 and lean<.45: top=q; pole(q,q+Vector((math.cos(a)*.03,math.sin(a)*.03,.13)),.018,'flower',5,.006)
    obj('g1',bm,'leafC',False); obj('g2',bm2,'leafS',False); lathe([(.26,-.03),(.2,.02),(.05,.04)],(0,0,0),'mud',12)
J={'Palm A':lambda:palm(3.05,.18,3),'Palm B':lambda:palm(2.85,-.42,8,24,1.8),'Palm C':lambda:palm(3.35,.5,14,28,1.65),'Palm Young':lambda:palm(.75,.05,5,20,1.35,.34,.13,5,0,14),'Acacia':lambda:tree(2.5,4,1.05,2,'leafS',95,.085,.062),'Tamarisk':lambda:tree(1.9,9,.75,3,'leafT',62,.045,.055),'Halfa Grass':lambda:tuft(.85,3,190,14)}
CROWN={'Palm A':(.18,0,2.7),'Palm B':(-.42,0,2.5),'Palm C':(.5,0,3.0),'Palm Young':(.05,0,.5),'Acacia':(.2,0,.9),'Tamarisk':(0,0,.7),'Halfa Grass':(0,0,-.2)}
for w in sys.argv[sys.argv.index('--')+1:]:
    reset(); J[w](); o=finish(w,1024,.28 if w in('Acacia','Tamarisk','Halfa Grass') else .45,normal=False,margin=.0015,angle=60,crown=CROWN[w]); picture(f'{OUT}/view {w}.png',(0,0,o.dimensions.z*.5),max(o.dimensions)*1.35+.4,w=700,h=600)
