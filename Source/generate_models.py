import bpy, math, random
from mathutils import Vector, Quaternion
from pathlib import Path
ROOT=Path(__file__).resolve().parents[1]; AS=ROOT/'Assets/NordicForestV7'
bpy.ops.object.select_all(action='SELECT');bpy.ops.object.delete(use_global=False)
def material(name,alpha=False,normal=False):
    m=bpy.data.materials.new(name);m.use_nodes=True;n=m.node_tree.nodes;l=m.node_tree.links;bs=n.get('Principled BSDF')
    bs.inputs['Roughness'].default_value=.83
    t=n.new('ShaderNodeTexImage')
    fn=name+'.png' if alpha else name+'_Albedo.png'
    t.image=bpy.data.images.load(str(AS/'Textures'/fn),check_existing=True);l.new(t.outputs['Color'],bs.inputs['Base Color'])
    if alpha:
        # alpha testing in preview approximates Unity cutoff
        cmp=n.new('ShaderNodeMath');cmp.operation='GREATER_THAN';cmp.inputs[1].default_value=.30
        l.new(t.outputs['Alpha'],cmp.inputs[0]);l.new(cmp.outputs[0],bs.inputs['Alpha'])
        bs.inputs['Subsurface Weight'].default_value=.04
    if normal:
        t2=n.new('ShaderNodeTexImage');t2.image=bpy.data.images.load(str(AS/'Textures'/ (name+'_Normal.png')),check_existing=True);t2.image.colorspace_settings.name='Non-Color'
        nm=n.new('ShaderNodeNormalMap');nm.inputs['Strength'].default_value=.85;l.new(t2.outputs['Color'],nm.inputs['Color']);l.new(nm.outputs[0],bs.inputs['Normal'])
    return m
mats={n:material(n,alpha=(n!='Bark'),normal=(n=='Bark')) for n in ['Bark','Needles','Fern','Leaves','Grass']}
class Mesh:
    def __init__(self):self.v=[];self.f=[];self.uv=[]
    def face(self,coords,uv,back=False):
        i=len(self.v);self.v.extend([tuple(v) for v in coords]);self.f.append(tuple(range(i,i+len(coords))));self.uv.append(uv)
        if back:
            i=len(self.v);self.v.extend([tuple(v) for v in coords[::-1]]);self.f.append(tuple(range(i,i+len(coords))));self.uv.append(uv[::-1])
    def tube(self,points,radii,segments=8):
        pts=[Vector(p) for p in points];rings=[];ds=[0]
        for i,p in enumerate(pts):
            if i:ds.append(ds[-1]+(p-pts[i-1]).length)
            tangent=(pts[min(len(pts)-1,i+1)]-pts[max(0,i-1)]).normalized()
            a=tangent.cross(Vector((0,0,1)))
            if a.length<.01:a=tangent.cross(Vector((0,1,0)))
            a.normalize();b=tangent.cross(a).normalized()
            rings.append([p+(a*math.cos(2*math.pi*j/segments)+b*math.sin(2*math.pi*j/segments))*radii[i] for j in range(segments)])
        for i in range(len(pts)-1):
            for j in range(segments):
                k=(j+1)%segments;u0=j/segments;u1=(j+1)/segments
                self.face([rings[i][j],rings[i][k],rings[i+1][k],rings[i+1][j]],[(u0,ds[i]/1.4),(u1,ds[i]/1.4),(u1,ds[i+1]/1.4),(u0,ds[i+1]/1.4)])
        self.face(list(reversed(rings[0])),[(0,0)]*segments)
        self.face(rings[-1],[(0,0)]*segments)
    def sprig(self,start,end,width,roll=0,bend=.10):
        p=Vector(start);q=Vector(end);v=q-p;L=v.length
        if L<.001:return
        ax=v.normalized();side=ax.cross(Vector((0,0,1)))
        if side.length<.01:side=ax.cross(Vector((0,1,0)))
        side.normalize();side=Quaternion(ax,roll)@side
        c=[p,p+v*.5+Vector((0,0,bend*L)),q]
        widths=[width*.38,width*.5,width*.38]
        for i in range(2):
            t0=i*.5;t1=(i+1)*.5
            self.face([c[i]-side*widths[i],c[i+1]-side*widths[i+1],c[i+1]+side*widths[i+1],c[i]+side*widths[i]],
                [(t0,0),(t1,0),(t1,1),(t0,1)],True)
    def grass_card(self,start,h,w,ang,lean):
        p=Vector(start);s=Vector((math.cos(ang),math.sin(ang),0));d=Vector((-math.sin(ang),math.cos(ang),0))*lean
        self.face([p-s*w/2,p+s*w/2,p+s*w/2+Vector((0,0,h))+d,p-s*w/2+Vector((0,0,h))+d],[(0,0),(1,0),(1,1),(0,1)],True)
    def obj(self,name,mat):
        me=bpy.data.meshes.new(name);me.from_pydata(self.v,[],self.f);me.update()
        uv=me.uv_layers.new(name='UVMap')
        for p,f in zip(me.polygons,self.uv):
            for i,coord in zip(p.loop_indices,f):uv.data[i].uv=coord
        ob=bpy.data.objects.new(name,me);bpy.context.collection.objects.link(ob);me.materials.append(mat)
        return ob

def tree(name,seed,h,radius,crownStart,style):
    r=random.Random(seed);wood=Mesh();leaf=Mesh()
    lean=Vector((r.uniform(-.35,.35),r.uniform(-.3,.3),0))
    def ctr(t):return Vector((lean.x*t*t,lean.y*t*t,h*t))
    ts=[-.035,0,.08,.18,.33,.48,.65,.82,1]
    wood.tube([ctr(t) for t in ts],[.34 if t<0 else .25*(1-max(t,0))**.72+.012 for t in ts],11)
    for i in range(6):
        ang=2*math.pi*i/6+r.uniform(-.25,.25);a=Vector((math.cos(ang),math.sin(ang),0))
        wood.tube([ctr(.027),a*.45+Vector((0,0,.09)),a*r.uniform(.58,.84)+Vector((0,0,-.10))],[.16,.095,.025],6)
    tiers=16 if style=='spruce' else 12
    for j in range(tiers):
        t=crownStart+(1-crownStart)*(j+.20)/tiers
        base=ctr(t)
        # lower branches wider, upper branches gradually narrow (no geometric cones).
        if style=='pine':
            profile=math.sin(math.pi*min(.98,(t-crownStart)/(1-crownStart))*.83+.42)*(.98-(t-crownStart)*.65)
        else:profile=(1-(t-crownStart)/(1-crownStart))**.72
        n=(7 if j<tiers*.6 else 5) if style=='spruce' else (6 if j<tiers*.65 else 4)
        for k in range(n):
            a=2*math.pi*k/n+j*2.399+r.uniform(-.23,.23)
            direct=Vector((math.cos(a),math.sin(a),0));side=Vector((-math.sin(a),math.cos(a),0))
            L=radius*max(.10,profile)*r.uniform(.77,1.21)
            if style=='spruce':droop=-.17*L*(1-t)+.05*L
            else:droop=.13*L
            b=base+direct*L*.49+Vector((0,0,droop-.13*L))
            end=base+direct*L+Vector((0,0,droop+.08*L))
            wood.tube([base,b,end],[.045*(1-t)+.018,.028*(1-t)+.010,.007],5)
            # two axial foliage cards crossing around the branch, then lateral twig fans.
            st=base+direct*L*.28+Vector((0,0,-.08*L))
            for roll in [r.uniform(-.25,.25),r.choice([-1,1])*.75]:
                leaf.sprig(st,end+direct*.10*L,L*.74,roll,bend=.035)
            cuts=[.36,.56,.76] if j<tiers*.7 else [.48,.72]
            for f in cuts:
                for s in [-1,1]:
                    start=base+direct*(L*f)+Vector((0,0,-.11*L))
                    tl=L*(.34 if f<.6 else .27)*r.uniform(.8,1.2)
                    q=start+direct*(tl*.65)+side*(s*tl*.93)+Vector((0,0,tl*r.uniform(-.10,.22)))
                    leaf.sprig(start,q,tl*1.10,r.uniform(-.82,.82),bend=.05)
                    # separate upward sprig makes irregular 3D silhouette
                    if j<tiers*.65 and f<.65:
                        leaf.sprig(start,q+Vector((0,0,tl*.43)),tl*.82,r.uniform(.65,1.3),bend=.03)
    # narrow crown leader
    for i in range(7):
        a=i*2.399
        leaf.sprig(ctr(.92),ctr(1.02)+Vector((math.cos(a)*.14,math.sin(a)*.14,0)),.38,i*.6,.025)
    return [wood.obj('BARK_'+name,mats['Bark']),leaf.obj('NEEDLES_'+name,mats['Needles'])]

def fern():
    r=random.Random(95);m=Mesh()
    for i in range(11):
        a=i*2.399+r.uniform(-.3,.3);L=r.uniform(.65,1.02);d=Vector((math.cos(a),math.sin(a),0))
        m.sprig((0,0,.035),d*L+Vector((0,0,r.uniform(.23,.57))),.62*L,r.uniform(-.22,.22),.32)
    return [m.obj('FERN_Fan',mats['Fern'])]
def shrub():
    r=random.Random(193);m=Mesh();w=Mesh()
    for i in range(15):
        a=i*2.399+r.uniform(-.3,.3);L=r.uniform(.35,.72);q=Vector((math.cos(a)*L,math.sin(a)*L,r.uniform(.32,.77)))
        w.tube([(0,0,0),q*.56,q],[.022,.012,.004],5)
        for roll in [-.35,.67]:
            m.sprig((0,0,.10),q,.65,roll,.09)
        m.sprig(q*.48,q+Vector((0,0,.14)),.43,r.uniform(-1,1),.10)
    return [w.obj('BARK_Shrub',mats['Bark']),m.obj('LEAVES_Shrub',mats['Leaves'])]
def grass(seed,name):
    r=random.Random(seed);m=Mesh()
    for j in range(7):
        a0=j*2.399; dist=0 if j==0 else r.uniform(.24,.62)
        cx=math.cos(a0)*dist;cy=math.sin(a0)*dist
        for i in range(3):
            a=i*math.pi/3+r.uniform(-.24,.24)+a0
            m.grass_card((cx+r.uniform(-.06,.06),cy+r.uniform(-.06,.06),-.015),r.uniform(.23,.43),r.uniform(.28,.44),a,r.uniform(-.10,.10))
    return [m.obj('GRASS_'+name,mats['Grass'])]
def export(name,objs,offset):
    bpy.ops.object.select_all(action='DESELECT')
    for o in objs:o.select_set(True)
    bpy.context.view_layer.objects.active=objs[0]
    bpy.ops.export_scene.fbx(filepath=str(AS/'Models'/(name+'.fbx')),use_selection=True,object_types={'MESH'},axis_forward='-Z',axis_up='Y',apply_unit_scale=True,apply_scale_options='FBX_SCALE_UNITS',use_mesh_modifiers=True,add_leaf_bones=False,path_mode='STRIP')
    for o in objs:o.location.x+=offset
for name,objs,offset in [
    ('Spruce_A',tree('Spruce_A',127,7.4,2.5,.20,'spruce'),0),
    ('Spruce_B',tree('Spruce_B',612,8.7,2.7,.25,'spruce'),6),
    ('Pine_C',tree('Pine_C',41,7.7,2.6,.42,'pine'),12),
    ('Fern',fern(),18),('Shrub',shrub(),21),('Grass_A',grass(31,'A'),23),('Grass_B',grass(72,'B'),25)]:
    export(name,objs,offset)
bpy.ops.file.pack_all();bpy.ops.wm.save_as_mainfile(filepath=str(ROOT/'Source/Forest_models.blend'))
