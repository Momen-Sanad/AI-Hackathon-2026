# Tools for the models of the village: parts, painted materials, baking and export. Z is up, the front looks to -Y.
import bpy, bmesh, math, random, os, sys
import numpy as np
from mathutils import Vector, Matrix, noise
OUT=os.path.join(os.path.dirname(os.path.abspath(__file__)),'out'); os.makedirs(OUT,exist_ok=True)

def reset():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    p=bpy.context.preferences.addons['cycles'].preferences; p.compute_device_type='OPTIX'; p.get_devices()
    for d in p.devices: d.use=d.type=='OPTIX'
    s=bpy.context.scene; s.render.engine='CYCLES'; s.cycles.device='GPU'; s.view_settings.view_transform='Standard'
    MATS.clear()
MATS={}
PAINT={'pred':('b03a26','8d2b1b'),'pblue':('356c91','28536f'),'pgreen':('5d8c58','46703f'),'pgold':('e0a935','c48a22'),'pwhite':('f2ead6','ddcba6'),'pskin':('9c5231','83412a'),'pblack':('38302a','2a2420'),'pyellow':('d8a55b','c58c42')}
FRUIT={'lentil':('a8552c','8a4020'),'flame':('ffb43c','ff8a1e'),'lotus':('8fa6d6','6d86c4'),'pomegranate':('b8332c','8c2320'),'fig':('5b3150','43243c'),'melon':('6f9a3c','557f2c'),'lemon':('e2b33c','cc9427'),'fish':('9fa7a3','7c8683'),'bread':('c98f4c','a87036')}
def srgb(h):
    c=[int(h[i:i+2],16)/255 for i in(0,2,4)]; return tuple(x/12.92 if x<=.04045 else ((x+.055)/1.055)**2.4 for x in c)+(1,)

class N:   # a short way to write shader nodes
    def __init__(s,m): s.t=m.node_tree; s.n=s.t.nodes; s.l=s.t.links
    def add(s,kind,**k):
        n=s.n.new(kind)
        for a,v in k.items():
            if a.startswith('i_'):
                key=a[2:]; key=int(key) if key.isdigit() else key.replace('_',' ')
                if hasattr(v,'links'): s.l.new(v,n.inputs[key])
                else: n.inputs[key].default_value=v
            else: setattr(n,a,v)
        return n
    def noise(s,scale,detail=4,rough=.55,vec=None,dist=0):
        n=s.add('ShaderNodeTexNoise',i_Scale=scale,i_Detail=detail,i_Roughness=rough,i_Distortion=dist)
        s.l.new(vec or s.pos,n.inputs['Vector']); return n.outputs['Fac']
    def ramp(s,f,a,b):
        n=s.add('ShaderNodeMapRange',i_1=a,i_2=b,i_Value=f); n.interpolation_type='SMOOTHSTEP'; return n.outputs['Result']
    def mix(s,f,a,b,mode='MIX'):
        n=s.n.new('ShaderNodeMix'); n.data_type='RGBA'; n.blend_type=mode; n.clamp_factor=True
        for i,v in((0,f),(6,a),(7,b)):
            if hasattr(v,'links'): s.l.new(v,n.inputs[i])
            else: n.inputs[i].default_value=v
        return n.outputs[2]
    def math(s,op,a,b=0.):
        n=s.n.new('ShaderNodeMath'); n.operation=op
        for i,v in((0,a),(1,b)):
            if hasattr(v,'links'): s.l.new(v,n.inputs[i])
            else: n.inputs[i].default_value=v
        return n.outputs[0]

def material(role):
    if role in MATS: return MATS[role]
    m=bpy.data.materials.new(role); m.use_nodes=True; n=N(m); bs=n.n['Principled BSDF']; bs.inputs['Roughness'].default_value=.9
    geo=n.add('ShaderNodeNewGeometry'); n.pos=geo.outputs['Position']; sep=n.add('ShaderNodeSeparateXYZ'); n.l.new(n.pos,sep.inputs[0]); z=sep.outputs['Z']
    C=srgb; height=None
    def vary(a,b,scale,lo=.35,hi=.68,detail=5): return n.mix(n.ramp(n.noise(scale,detail),lo,hi),a,b)
    if role in('plaster','plaster2'):
        a,b=(C('f1e6cf'),C('dcc9a4')) if role=='plaster' else (C('ead8b4'),C('cfb486'))
        col=vary(a,b,1.6); col=n.mix(n.ramp(n.noise(9),.5,.75),col,C('fbf4e4'))
        # bricks show where the plaster fell off
        br=n.add('ShaderNodeTexBrick',i_Scale=1.0,i_Mortar_Size=.012,i_Brick_Width=.24,i_Row_Height=.09); br.inputs['Color1'].default_value=C('a87646'); br.inputs['Color2'].default_value=C('8f6238'); br.inputs['Mortar'].default_value=C('c49a68')
        comb=n.add('ShaderNodeCombineXYZ'); n.l.new(n.math('ADD',sep.outputs['X'],sep.outputs['Y']),comb.inputs[0]); n.l.new(z,comb.inputs[1]); n.l.new(comb.outputs[0],br.inputs['Vector'])
        low=n.ramp(z,1.0,0.0); mask=n.ramp(n.math('ADD',n.noise(1.9,6,.6),n.math('MULTIPLY',low,.10)),.665,.69)
        # dust of the street on the foot of the wall, streaks under the roof
        foot=n.math('MULTIPLY',n.ramp(n.math('ADD',z,n.math('MULTIPLY',n.noise(3.5),.7)),.95,.30),.8)
        col=n.mix(foot,col,C('bd8a50')); st=n.add('ShaderNodeMapping'); st.inputs['Scale'].default_value=(7,7,.55); n.l.new(n.pos,st.inputs[0])
        col=n.mix(n.math('MULTIPLY',n.ramp(n.noise(1,4,.6,st.outputs[0]),.55,.8),.35),col,C('b18a58'))
        col=n.mix(mask,col,br.outputs['Color'])
        height=n.math('ADD',n.math('MULTIPLY',n.noise(5,6,.6),.6),n.math('MULTIPLY',mask,-.5)); height=n.math('ADD',height,n.math('MULTIPLY',n.math('MULTIPLY',mask,br.outputs['Fac']),-.35))
    elif role=='mud':
        col=vary(C('c59a63'),C('a87a45'),2.2); col=n.mix(n.ramp(n.noise(14),.55,.75),col,C('d8b27c')); height=n.noise(8,6)
    elif role=='brick':
        br=n.add('ShaderNodeTexBrick',i_Scale=1.0,i_Mortar_Size=.011,i_Brick_Width=.24,i_Row_Height=.09); br.inputs['Color1'].default_value=C('b5834f'); br.inputs['Color2'].default_value=C('966a3d'); br.inputs['Mortar'].default_value=C('cda673')
        comb=n.add('ShaderNodeCombineXYZ'); n.l.new(n.math('ADD',sep.outputs['X'],sep.outputs['Y']),comb.inputs[0]); n.l.new(z,comb.inputs[1]); n.l.new(comb.outputs[0],br.inputs['Vector'])
        col=n.mix(n.math('MULTIPLY',n.ramp(n.noise(3),.4,.7),.5),br.outputs['Color'],C('c99c62')); height=n.math('ADD',n.math('MULTIPLY',br.outputs['Fac'],-.6),n.math('MULTIPLY',n.noise(12),.3))
    elif role in('red','redband'):
        g=n.add('ShaderNodeMapping'); g.inputs['Scale'].default_value=(16,16,1.2); n.l.new(n.pos,g.inputs[0]); grain=n.noise(1,5,.65,g.outputs[0])
        col=n.mix(n.ramp(grain,.35,.7),C('a63420'),C('7c2113')); col=n.mix(n.ramp(n.noise(11,6,.7),.62,.74),col,C('9a6c45')); height=grain
    elif role in('stone','carved'):
        col=vary(C('ecdcba'),C('d3bb8c'),3); col=n.mix(n.ramp(n.noise(22),.55,.72),col,C('bfa271')); height=n.noise(13,6)
    elif role=='wood':
        g=n.add('ShaderNodeMapping'); g.inputs['Scale'].default_value=(12,12,2); n.l.new(n.pos,g.inputs[0]); grain=n.noise(1.5,5,.6,g.outputs[0]); col=n.mix(n.ramp(grain,.3,.7),C('8a5b32'),C('5b3819')); height=grain
    elif role=='reed':
        w=n.add('ShaderNodeTexWave',i_Scale=9.,i_Distortion=.6,i_Detail=2); n.l.new(n.pos,w.inputs['Vector']); w2=n.add('ShaderNodeTexWave',i_Scale=2.2,i_Distortion=.2); w2.bands_direction='Y'; n.l.new(n.pos,w2.inputs['Vector'])
        col=n.mix(n.ramp(w.outputs['Fac'],.2,.8),C('b98f45'),C('e2c178')); col=n.mix(n.math('MULTIPLY',n.ramp(w2.outputs['Fac'],.86,.97),.6),col,C('84602a')); height=w.outputs['Fac']
    elif role=='clay':
        col=vary(C('b7633a'),C('96482a'),5); col=n.mix(n.math('MULTIPLY',n.ramp(n.noise(3),.55,.7),.4),col,C('d79a68')); height=n.noise(18)
    elif role=='blueclay':
        w=n.math('FRACT',n.math('MULTIPLY',z,7.)); col=n.mix(n.ramp(n.math('ABSOLUTE',n.math('SUBTRACT',w,.5)),.3,.36),C('d9c4a0'),C('4f86a0')); height=n.noise(18)
    elif role=='dark': col=C('2b1a10')
    elif role=='straw': col=vary(C('d2b26c'),C('a98847'),14); height=n.noise(24)
    elif role=='dates': col=vary(C('6b2f16'),C('8f4a1e'),20)
    elif role=='gold': col=vary(C('e8b23a'),C('c98d20'),5); height=n.noise(9)
    elif role.startswith('linen'):
        base={'linen':('f2ead8','dccdaa'),'linenred':('b23a26','8d2718'),'linenblue':('3f7391','2c566f'),'linenochre':('d79a35','b87a22')}[role]; col=vary(C(base[0]),C(base[1]),4); height=n.noise(30)
    elif role=='rock':
        st=n.add('ShaderNodeMapping'); st.inputs['Scale'].default_value=(.12,.12,2.1); n.l.new(n.pos,st.inputs[0]); band=n.noise(1.,5,.62,st.outputs[0],.5)
        vs=n.add('ShaderNodeMapping'); vs.inputs['Scale'].default_value=(1.9,1.9,.16); n.l.new(n.pos,vs.inputs[0]); streak=n.noise(1.,5,.6,vs.outputs[0])
        col=n.mix(n.ramp(band,.36,.64),C('f0d9b0'),C('cf9f68')); col=n.mix(n.math('MULTIPLY',n.ramp(streak,.52,.72),.55),col,C('a8733f')); col=n.mix(n.math('MULTIPLY',n.ramp(n.noise(.55,4),.5,.7),.5),col,C('f7e6c6'))
        up=n.add('ShaderNodeSeparateXYZ'); n.l.new(geo.outputs['True Normal'],up.inputs[0]); sand=n.ramp(n.math('ADD',up.outputs['Z'],n.math('MULTIPLY',n.noise(1.4,6,.65),.35)),.80,1.0)
        col=n.mix(sand,col,n.mix(n.ramp(n.noise(2.6,7,.7),.40,.66),C('dba765'),C('c18a4b'))); height=n.math('ADD',n.math('MULTIPLY',band,1.1),n.math('ADD',n.math('MULTIPLY',streak,.7),n.math('MULTIPLY',n.noise(3,8,.68),.9)))
    elif role=='sand':
        w=n.add('ShaderNodeTexWave',i_Scale=2.5,i_Distortion=3.0,i_Detail=2.5); w.inputs['Detail Scale'].default_value=.7; w.bands_direction='X'; n.l.new(n.pos,w.inputs['Vector'])
        col=n.mix(n.ramp(n.noise(.7,5),.35,.65),C('cba377'),C('bd9164')); col=n.mix(n.math('MULTIPLY',n.ramp(w.outputs['Fac'],.35,.9),.14),col,C('dfbd92')); height=n.math('ADD',n.math('MULTIPLY',w.outputs['Fac'],.30),n.math('MULTIPLY',n.noise(14),.10))
    elif role=='fur':
        col=vary(C('9c8a78'),C('7d6b5a'),4); under=n.add('ShaderNodeSeparateXYZ'); n.l.new(geo.outputs['Normal'],under.inputs[0]); col=n.mix(n.ramp(under.outputs['Z'],-.2,-.75),col,C('e6dac6')); back=n.math('MULTIPLY',n.ramp(n.math('ABSOLUTE',sep.outputs['X']),.034,.020),n.ramp(under.outputs['Z'],.3,.5)); cross=n.math('MULTIPLY',n.ramp(n.math('ABSOLUTE',n.math('ADD',sep.outputs['Y'],.27)),.034,.020),n.ramp(z,.86,.92)); col=n.mix(n.math('MULTIPLY',n.math('MAXIMUM',back,cross),.8),col,C('43352b')); height=n.noise(40)
    elif role=='furdark': col=vary(C('4d3e33'),C('362a22'),8)
    elif role=='muzzle': col=vary(C('eadfcd'),C('cfc0a8'),8)
    elif role=='hoof': col=C('4a3b30')
    elif role=='trunk':
        w=n.math('FRACT',n.math('MULTIPLY',z,5.5)); col=n.mix(n.ramp(w,.0,.9),C('6f4a2b'),C('a57a4c')); col=n.mix(n.ramp(n.noise(12),.5,.7),col,C('5a3a20')); height=n.math('ADD',w,n.noise(16))
    elif role=='bark': col=vary(C('7a5636'),C('553820'),7); height=n.noise(9,7)
    elif role in('leafA','leafB','leafC','leafT','leafS'):
        a,b={'leafA':('86a83e','5f8631'),'leafB':('a0b852','72973a'),'leafC':('b8a854','8f9343'),'leafT':('a9b981','88a066'),'leafS':('9cb250','789440')}[role]; col=vary(C(a),C(b),3)
    elif role=='flower': col=C('f0c23a')
    elif role=='reedgreen': col=vary(C('a9a055'),C('84853f'),9); height=n.noise(26)
    elif role in PAINT:   # old paint on stone: worn off here and there
        p=PAINT[role]; col=vary(C(p[0]),C(p[1]),5); col=n.mix(n.math('MULTIPLY',n.ramp(n.noise(9,7,.7),.60,.70),.75),col,C('dcc598')); height=n.noise(16)
    elif role=='cornice':   # the painted leaves of an Egyptian cornice
        w=n.math('FRACT',n.math('MULTIPLY',n.math('ADD',sep.outputs['X'],sep.outputs['Y']),1.35)); col=C('ead9b4')
        for lo,c in((.0,'b23c28'),(.25,'ead9b4'),(.34,'3c6f8f'),(.59,'ead9b4'),(.68,'5f8a55'),(.92,'ead9b4')): col=n.mix(n.math('GREATER_THAN',w,lo),col,C(c))
        col=n.mix(n.math('MULTIPLY',n.ramp(n.noise(6,7,.7),.56,.68),.8),col,C('e3cfa2')); height=n.noise(13,6)
    elif role in('stripes','stripesred','stripesblue'):
        w=n.math('FRACT',n.math('MULTIPLY',sep.outputs['X'],1.9 if role!='stripes' else 1.5)); a,b={'stripes':('efe3cb','b5432c'),'stripesred':('a83826','d9973a'),'stripesblue':('efe3cb','3d6f8c')}[role]
        col=n.mix(n.math('GREATER_THAN',w,.62),C(a),C(b)); col=n.mix(n.math('MULTIPLY',n.ramp(n.noise(5),.4,.75),.3),col,C('caa877')); height=n.noise(30)
    elif role=='bank':   # mud that is wet at the water and dry as sand further out
        col=vary(C('b08a56'),C('94703f'),2.2); col=n.mix(n.ramp(z,.30,.05),col,C('c18b50')); col=n.mix(n.math('MULTIPLY',n.ramp(n.noise(2.4,6),.45,.62),n.ramp(z,.25,.42)),col,C('7d8a45')); height=n.noise(7,6)
    elif role=='soil': col=vary(C('5a3d26'),C('432c1b'),6); height=n.noise(10,7)
    elif role=='papyrus': col=vary(C('ecd9a6'),C('d6bb7c'),14); height=n.noise(40)
    elif role=='pad': col=vary(C('5f9a4a'),C('437a3a'),6)
    elif role=='rug':   # bands of woven colour, one over the other
        w=n.math('FRACT',n.math('MULTIPLY',sep.outputs['X'],1.15)); col=C('a5402c')
        for lo,c in((.0,'9c3b2a'),(.30,'e6d3ab'),(.36,'2f5d74'),(.52,'e6d3ab'),(.58,'c98b34'),(.74,'e6d3ab'),(.80,'9c3b2a')): col=n.mix(n.math('GREATER_THAN',w,lo),col,C(c))
        zig=n.math('PINGPONG',sep.outputs['Y'],.09); col=n.mix(n.math('MULTIPLY',n.math('GREATER_THAN',n.math('ADD',zig,n.math('ABSOLUTE',n.math('SUBTRACT',w,.44))),.105),0),col,C('2f5d74')); col=n.mix(n.math('MULTIPLY',n.ramp(n.noise(6),.45,.75),.35),col,C('caa877')); height=n.noise(40)
    elif role=='goathair':
        w=n.math('FRACT',n.math('MULTIPLY',sep.outputs['X'],.9)); col=n.mix(n.math('GREATER_THAN',w,.8),vary(C('5d4331'),C('493324'),6),C('b08a5a')); height=n.noise(34)
    elif role=='ebony': col=vary(C('2b2622'),C('1d1a18'),6); height=n.noise(20)
    elif role in FRUIT: col=vary(C(FRUIT[role][0]),C(FRUIT[role][1]),12)
    else: raise KeyError(role)
    if hasattr(col,'links'): n.l.new(col,bs.inputs['Base Color'])
    else: bs.inputs['Base Color'].default_value=col
    if height is not None:
        bu=n.add('ShaderNodeBump',i_Strength=.55,i_Distance=.03 if role!='rock' else .12); n.l.new(height,bu.inputs['Height']); n.l.new(bu.outputs[0],bs.inputs['Normal'])
    MATS[role]=m; return m

def obj(name,bm,role,smooth=True,bevel=0,segs=2):
    me=bpy.data.meshes.new(name); bm.to_mesh(me); bm.free(); o=bpy.data.objects.new(name,me); bpy.context.collection.objects.link(o)
    roles=[role] if isinstance(role,str) else role
    for r in roles: me.materials.append(material(r))
    if bevel: b=o.modifiers.new('b','BEVEL'); b.width=bevel; b.segments=segs; b.limit_method='ANGLE'; b.angle_limit=math.radians(35); b.harden_normals=False
    for p in me.polygons: p.use_smooth=smooth
    return o
def rough(bm,amount,freq,seed=0):
    for v in bm.verts:
        d=noise.noise_vector(v.co*freq+Vector((seed*7.3,seed*3.1,seed*1.7))); v.co+=d*amount
def box(size,at,role,bevel=.02,cut=0,shake=0,taper=0,seed=0,turn=None,segs=2):
    bm=bmesh.new(); bmesh.ops.create_cube(bm,size=1)
    if cut: bmesh.ops.subdivide_edges(bm,edges=bm.edges[:],cuts=cut,use_grid_fill=True)
    for v in bm.verts:
        k=1-taper*(v.co.z+.5); v.co=Vector((v.co.x*size[0]*k,v.co.y*size[1]*k,v.co.z*size[2]))
    if turn: bmesh.ops.rotate(bm,verts=bm.verts,matrix=Matrix.Rotation(turn[0],3,turn[1]))
    bmesh.ops.translate(bm,verts=bm.verts,vec=at)
    if shake: rough(bm,shake,1.7,seed)
    return obj('box',bm,role,True,bevel,segs)
def room(x0,x1,y0,y1,z0,z1,role='plaster',wall=.17,deep=.26,taper=.03,seed=0,roof='mud'):
    """A house block with a parapet round its roof, uneven as if made by hand."""
    bm=bmesh.new(); bmesh.ops.create_cube(bm,size=1); sx,sy=x1-x0,y1-y0; cx,cy=(x0+x1)/2,(y0+y1)/2
    for v in bm.verts: k=1-taper*(v.co.z+.5); v.co=Vector((cx+v.co.x*sx*k,cy+v.co.y*sy*k,z0+(v.co.z+.5)*(z1-z0)))
    top=max(bm.faces,key=lambda f:f.calc_center_median().z); bottom=min(bm.faces,key=lambda f:f.calc_center_median().z); bm.faces.remove(bottom)
    bmesh.ops.inset_region(bm,faces=[top],thickness=wall); r=bmesh.ops.extrude_face_region(bm,geom=[top]); new=[g for g in r['geom'] if isinstance(g,bmesh.types.BMFace)]
    bmesh.ops.translate(bm,verts=[v for v in r['geom'] if isinstance(v,bmesh.types.BMVert)],vec=(0,0,-deep)); 
    if top.is_valid: bm.faces.remove(top)
    for f in bm.faces: f.material_index=0
    for f in new: f.material_index=1
    long=[e for e in bm.edges if e.calc_length()>.5]
    bmesh.ops.subdivide_edges(bm,edges=long,cuts=5,use_grid_fill=True); rough(bm,.022,1.5,seed); rough(bm,.008,5,seed+4)
    bm.normal_update(); return obj('room',bm,[role,roof],True,.035,3)
def lathe(profile,at,role,n=14,tilt=0):
    bm=bmesh.new(); rings=[]
    for r,z in profile: rings.append([bm.verts.new((r*math.cos(2*math.pi*i/n),r*math.sin(2*math.pi*i/n),z)) for i in range(n)])
    for a,b in zip(rings,rings[1:]):
        for i in range(n): bm.faces.new((a[i],a[(i+1)%n],b[(i+1)%n],b[i]))
    bm.faces.new(rings[0][::-1]); 
    if profile[-1][0]>.001: bm.faces.new(rings[-1])
    if tilt: bmesh.ops.rotate(bm,verts=bm.verts,matrix=Matrix.Rotation(tilt,3,'X'))
    bmesh.ops.translate(bm,verts=bm.verts,vec=at); return obj('lathe',bm,role)
def jar(at,h=.45,role='clay',tilt=0,n=14):
    s=h; o=lathe([(.10*s,0),(.24*s,.12*s),(.34*s,.42*s),(.31*s,.62*s),(.16*s,.80*s),(.15*s,.90*s),(.20*s,.97*s),(.20*s,1*s),(.14*s,.99*s),(.12*s,.86*s)],at,role,n,tilt); o.data.materials.append(material('dark')); o.data.polygons[-1].material_index=1; return o
def pole(a,b,r,role='wood',n=7,r2=None):
    a,b=Vector(a),Vector(b); bm=bmesh.new(); bmesh.ops.create_cone(bm,cap_ends=True,segments=n,radius1=r,radius2=r2 or r,depth=(b-a).length); q=(b-a).to_track_quat('Z','Y').to_matrix(); bmesh.ops.rotate(bm,verts=bm.verts,matrix=q); bmesh.ops.translate(bm,verts=bm.verts,vec=(a+b)/2); return obj('pole',bm,role)
def cloth(p00,p10,p01,p11,role,sag=.1,nx=10,ny=6,thick=.012,wave=.02,seed=0):
    P=[Vector(p) for p in(p00,p10,p01,p11)]; bm=bmesh.new(); g=[]
    for j in range(ny+1):
        row=[]
        for i in range(nx+1):
            u,v=i/nx,j/ny; p=P[0].lerp(P[1],u).lerp(P[2].lerp(P[3],u),v); p.z-=sag*4*u*(1-u)*(.4+.6*4*v*(1-v)) if ny>1 else 0; p+=Vector(noise.noise_vector(p*3+Vector((seed,0,0))))*wave; row.append(bm.verts.new(p))
        g.append(row)
    for j in range(ny):
        for i in range(nx): bm.faces.new((g[j][i],g[j][i+1],g[j+1][i+1],g[j+1][i]))
    bm.normal_update(); o=obj('cloth',bm,role); s=o.modifiers.new('s','SOLIDIFY'); s.thickness=thick; return o
def door(x,y,z=0,w=.78,h=1.62):
    """A red door in a frame of limestone, seen from -Y."""
    box((w+.34,.16,.12),(x,y-.02,z+.05),'stone',.02); box((.17,.17,h),(x-w/2-.085,y-.03,z+h/2),'stone',.018); box((.17,.17,h),(x+w/2+.085,y-.03,z+h/2),'stone',.018)
    box((w+.46,.20,.22),(x,y-.04,z+h+.11),'stone',.02); box((w+.56,.26,.07),(x,y-.06,z+h+.25),'stone',.02); box((w*.9,.02,.10),(x,y-.145,z+h+.11),'red',.004)
    for i in range(4): box((w/4-.012,.06,h-.12),(x-w/2+w/8+i*w/4,y+.0,z+.11+(h-.12)/2),'red',.008)
    for k in(.35,1.2): box((w-.03,.03,.09),(x,y-.045,z+k),'wood',.008)
    lathe([(.035,0),(.045,.02),(.02,.05)],(x+w/2-.14,y-.06,z+.8),'gold',8)
    for s in(-1,1):   # the red signs down the jambs
        for k in range(5): box((.06,.012,.05+.03*((k*7+s)%3)),(x+s*(w/2+.085),y-.12,z+.35+k*.24),'red',0,segs=1)
def window(x,y,z,w=.42,h=.34,side=False):
    def b(s,p,r,v=.012): return box((s[1],s[0],s[2]) if side else s,(y+0*p[0] if side else p[0],p[0] if side else p[1],p[2]),r,v) if not side else box((s[1],s[0],s[2]),(y+(p[1]-y),p[0],p[2]),r,v)
    b((w,.05,h),(x,y,z),'dark',0); b((w+.16,.13,.08),(x,y-.02,z-h/2-.03),'stone'); b((w+.16,.13,.09),(x,y-.02,z+h/2+.03),'stone')
    for s in(-1,1): b((.08,.12,h),(x+s*(w/2+.02),y-.02,z),'stone')
    for i in range(4): b((.045,.07,h),(x-w/2+w*(i+.5)/4,y-.02,z),'stone',.008)
def beams(x0,x1,y,z,n):
    for i in range(n): x=x0+(x1-x0)*(i+.5)/n; pole((x,y+.12,z),(x,y-.13,z+.01),.048)
def canopy(x0,x1,y0,y1,z0,z1,mat='reed',lean=.12):
    for x in(x0,x1):
        for y in(y0,y1): pole((x,y,z0),(x,y,z1+(lean if y==y1 else 0)),.032)
    for y,zz in((y0,z1),(y1,z1+lean)): pole((x0-.1,y,zz),(x1+.1,y,zz),.028)
    for i in range(4): x=x0+(x1-x0)*i/3; pole((x,y0-.1,z1+.03),(x,y1+.1,z1+lean+.03),.018)
    cloth((x0-.14,y0-.14,z1+.075),(x1+.14,y0-.14,z1+.075),(x0-.14,y1+.14,z1+lean+.095),(x1+.14,y1+.14,z1+lean+.095),mat,0,12,8,.03,.006)
def ladder(a,b,w=.3,n=7,side=(1,0,0)):
    a,b,s=Vector(a),Vector(b),Vector(side)*w/2; pole(a-s,b-s,.026); pole(a+s,b+s,.026)
    for i in range(n): p=a.lerp(b,(i+.7)/n); pole(p-s*1.15,p+s*1.15,.018,n=6)
def basket(at,r=.2,fill='dates'):
    lathe([(r*.7,0),(r*.95,r*.5),(r*1.02,r*.85),(r*.9,r*.84),(r*.85,r*.7)],at,'straw',12); bm=bmesh.new(); bmesh.ops.create_uvsphere(bm,u_segments=12,v_segments=7,radius=r*.86)
    for v in bm.verts: v.co.z=v.co.z*.35+r*.72
    rough(bm,.02,14); bmesh.ops.translate(bm,verts=bm.verts,vec=at); obj('fill',bm,fill)

def finish(name,size=2048,ao=.62,scale=1.0,normal=True,angle=66,margin=.0025,crown=None):
    """Makes one mesh of all parts, lays out its picture, paints it and writes the files."""
    dg=bpy.context.evaluated_depsgraph_get()
    for o in [o for o in bpy.context.scene.objects if o.type=='MESH']:
        me=bpy.data.meshes.new_from_object(o.evaluated_get(dg)); o.modifiers.clear(); o.data=me
    bpy.ops.object.select_all(action='SELECT'); obs=[o for o in bpy.context.selected_objects if o.type=='MESH']; bpy.context.view_layer.objects.active=obs[0]; bpy.ops.object.join(); o=bpy.context.object; o.name=o.data.name=name
    bpy.ops.object.mode_set(mode='EDIT'); bpy.ops.mesh.select_all(action='SELECT'); 
    while o.data.uv_layers: o.data.uv_layers.remove(o.data.uv_layers[0])
    bpy.ops.mesh.uv_texture_add(); bpy.ops.uv.smart_project(angle_limit=math.radians(angle),island_margin=margin,area_weight=0,correct_aspect=True); bpy.ops.object.mode_set(mode='OBJECT')
    try: bpy.ops.object.shade_smooth_by_angle(angle=math.radians(38))
    except Exception as e: print(e)
    leaf=soft(o,crown) if crown else None
    bake(o,name,size,ao,normal)
    if crown: soften(o,crown,leaf)
    export([o],name,scale); 
    o.data.calc_loop_triangles(); print('DONE',name,'tris',len(o.data.loop_triangles),'size',[round(x,2) for x in o.dimensions],'z0',round(min(v.co.z for v in o.data.vertices),2)); return o
def crownward(c,mid): v=c-Vector(mid); v=v.normalized() if v.length>.01 else Vector((0,0,1)); return (v*.75+Vector((0,0,.75))).normalized()
def soft(o,mid):
    """Leaves take their light as one round crown does, so that a bush does not turn black inside. First turn them to the light."""
    me=o.data; names=[m.name for m in me.materials]; bm=bmesh.new(); bm.from_mesh(me); leaf=[]
    for f in bm.faces:
        if names[f.material_index].startswith('leaf'):
            leaf.append(f.index)
            if f.normal.dot(crownward(f.calc_center_median(),mid))<0: f.normal_flip()
    bm.to_mesh(me); bm.free(); return set(leaf)
def soften(o,mid,leaf):
    me=o.data; nor=[tuple(c.vector) for c in me.corner_normals]
    for p in me.polygons:
        if p.index in leaf:
            for l in p.loop_indices: nor[l]=tuple(crownward(me.vertices[me.loops[l].vertex_index].co,mid))
    me.normals_split_custom_set(nor)
def bake(o,name,size,ao=.62,normal=True):
    s=bpy.context.scene; s.render.bake.margin=6; s.render.bake.use_pass_direct=s.render.bake.use_pass_indirect=False; s.render.bake.use_pass_color=True
    if not s.world: s.world=bpy.data.worlds.new('w')
    s.world.light_settings.distance=1.0
    ground=None
    pics={}
    for kind,smp in(('DIFFUSE',4),('AO',48))+((('NORMAL',4),) if normal else ()):
        im=bpy.data.images.new(name+kind,size,size,alpha=False,float_buffer=kind=='AO'); 
        if kind!='DIFFUSE': im.colorspace_settings.name='Non-Color'
        for m in o.data.materials:
            t=m.node_tree.nodes.get('bake') or m.node_tree.nodes.new('ShaderNodeTexImage'); t.name='bake'; t.image=im; m.node_tree.nodes.active=t
        s.cycles.samples=smp; s.cycles.use_denoising=False; bpy.ops.object.select_all(action='DESELECT'); o.select_set(True); bpy.context.view_layer.objects.active=o; bpy.ops.object.bake(type=kind); pics[kind]=im
    def px(im): a=np.empty(size*size*4,np.float32); im.pixels.foreach_get(a); return a.reshape(size,size,4)
    a=px(pics['AO'])[...,0]; b=a.copy()
    for _ in range(2): b=(b+np.roll(b,1,0)+np.roll(b,-1,0)+np.roll(b,1,1)+np.roll(b,-1,1))/5
    c=px(pics['DIFFUSE']); k=(1-ao)+ao*np.clip(b,0,1)**.9; warm=np.stack([k**.88,k,k**1.10],-1); c[...,:3]*=warm; im=pics['DIFFUSE']; im.pixels.foreach_set(c.ravel()); im.update()
    im.filepath_raw=f'{OUT}/{name}.png'; im.file_format='PNG'; im.save()
    if normal: q=pics['NORMAL']; q.filepath_raw=f'{OUT}/{name} Normal.png'; q.file_format='PNG'; q.save()
    fin=bpy.data.materials.new(name); fin.use_nodes=True; n=N(fin); t=n.add('ShaderNodeTexImage',image=im); bs=n.n['Principled BSDF']; bs.inputs['Roughness'].default_value=.92; n.l.new(t.outputs[0],bs.inputs['Base Color'])
    if normal: t2=n.add('ShaderNodeTexImage',image=pics['NORMAL']); nm=n.add('ShaderNodeNormalMap'); n.l.new(t2.outputs[0],nm.inputs['Color']); n.l.new(nm.outputs[0],bs.inputs['Normal'])
    for p in o.data.polygons: p.material_index=0
    o.data.materials.clear(); o.data.materials.append(fin)
def export(obs,name,scale=1.0):
    bpy.ops.object.select_all(action='DESELECT')
    for o in obs: o.select_set(True)
    bpy.ops.export_scene.fbx(filepath=f'{OUT}/{name}.fbx',use_selection=True,apply_scale_options='FBX_SCALE_ALL',global_scale=scale,axis_forward='-Z',axis_up='Y',bake_space_transform=True,object_types={'MESH','EMPTY'},mesh_smooth_type='FACE',use_tspace=False,add_leaf_bones=False,bake_anim=False,path_mode='STRIP')
def picture(file,center=(0,0,1.4),size=5.2,yaw=45,pitch=49,w=900,h=700,ground=True):
    s=bpy.context.scene
    if ground:
        bm=bmesh.new(); bmesh.ops.create_grid(bm,x_segments=1,y_segments=1,size=60); g=obj('ground',bm,'dark',False); m=bpy.data.materials.new('sand'); m.use_nodes=True; m.node_tree.nodes['Principled BSDF'].inputs['Base Color'].default_value=srgb('c28a4c'); m.node_tree.nodes['Principled BSDF'].inputs['Roughness'].default_value=1; g.data.materials.clear(); g.data.materials.append(m)
    for o in [o for o in s.objects if o.type in('LIGHT','CAMERA')]: bpy.data.objects.remove(o)
    l=bpy.data.lights.new('sun','SUN'); l.energy=3.6; l.angle=.02; l.color=(1,.88,.70); lo=bpy.data.objects.new('sun',l); lo.rotation_euler=(math.radians(48),0,math.radians(-62)); s.collection.objects.link(lo)
    if not s.world: s.world=bpy.data.worlds.new('w')
    s.world.use_nodes=True; s.world.node_tree.nodes['Background'].inputs[0].default_value=(.75,.66,.55,1); s.world.node_tree.nodes['Background'].inputs[1].default_value=.55
    c=bpy.data.cameras.new('c'); c.type='ORTHO'; c.ortho_scale=size; co=bpy.data.objects.new('c',c); s.collection.objects.link(co); s.camera=co
    a,p=math.radians(yaw),math.radians(pitch); d=Vector((math.sin(a)*math.cos(p),-math.cos(a)*math.cos(p),math.sin(p))); co.location=Vector(center)+d*40; co.rotation_euler=(-d).to_track_quat('-Z','Y').to_euler(); c.clip_end=200
    s.render.resolution_x,s.render.resolution_y=w,h; s.render.resolution_percentage=100; s.cycles.samples=48; s.cycles.use_denoising=True; s.render.filepath=file; s.render.image_settings.file_format='PNG'; bpy.ops.render.render(write_still=True)
