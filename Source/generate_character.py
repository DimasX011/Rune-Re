import bpy, math, random
from mathutils import Vector, Quaternion, Matrix
from pathlib import Path
ROOT=Path(__file__).resolve().parents[1];AS=ROOT/'Assets/NordicPlayerV8'
bpy.ops.object.select_all(action='SELECT');bpy.ops.object.delete(use_global=False)
random.seed(179)
def mat(n):
    m=bpy.data.materials.new(n);m.use_nodes=True;nodes=m.node_tree.nodes;l=m.node_tree.links;bs=nodes.get('Principled BSDF')
    bs.inputs['Roughness'].default_value=.78 if n not in ['Iron','Brass'] else .38
    bs.inputs['Metallic'].default_value=.83 if n in ['Iron','Brass'] else 0
    if n=='Skin':bs.inputs['Subsurface Weight'].default_value=.075
    tex=nodes.new('ShaderNodeTexImage');tex.image=bpy.data.images.load(str(AS/'Textures'/(n+'_Albedo.png')),check_existing=True)
    l.new(tex.outputs['Color'],bs.inputs['Base Color'])
    path=AS/'Textures'/(n+'_Normal.png')
    if path.exists():
        t=nodes.new('ShaderNodeTexImage');t.image=bpy.data.images.load(str(path),check_existing=True);t.image.colorspace_settings.name='Non-Color'
        nm=nodes.new('ShaderNodeNormalMap');nm.inputs['Strength'].default_value=.75;l.new(t.outputs['Color'],nm.inputs['Color']);l.new(nm.outputs[0],bs.inputs['Normal'])
    return m
NAMES=['Wool','Linen','Trousers','Leather','DarkLeather','Iron','Brass','Skin','Hair','Beard','Wood','Paint','EyeWhite','Iris','Pupil','Lips','Shadow']
M={n:mat(n) for n in NAMES}
# original rig, metre-scale, front is Blender -Y.
arms=bpy.data.armatures.new('Nordic adventurer skeleton');rig=bpy.data.objects.new('AdventurerRig',arms);bpy.context.collection.objects.link(rig)
bpy.context.view_layer.objects.active=rig;rig.select_set(True);bpy.ops.object.mode_set(mode='EDIT')
def bone(n,a,b,p=None,deform=True):
    q=arms.edit_bones.new(n);q.head=a;q.tail=b;q.use_deform=deform
    if p:q.parent=arms.edit_bones[p]
    return q
bone('Root',(0,0,0),(0,0,.20),deform=False)
bone('Pelvis',(0,0,.89),(0,0,1.04),'Root')
bone('Spine',(0,0,1.04),(0,0,1.25),'Pelvis')
bone('Chest',(0,0,1.25),(0,0,1.48),'Spine')
bone('Neck',(0,0,1.48),(0,0,1.56),'Chest')
bone('Head',(0,0,1.56),(0,0,1.84),'Neck')
bone('FacingAnchor',(0,-.38,1.35),(0,-.38,1.45),'Chest',False)
for s,side in [(1,'R'),(-1,'L')]:
    shoulder=(s*.235,0,1.43);elbow=(s*.327,-.005,1.15);wrist=(s*.37,-.028,.93);hand=(s*.382,-.045,.845)
    bone('UpperArm_'+side,shoulder,elbow,'Chest')
    bone('Forearm_'+side,elbow,wrist,'UpperArm_'+side)
    bone('Hand_'+side,wrist,hand,'Forearm_'+side)
    hip=(s*.106,0,.89);knee=(s*.124,-.012,.47);ankle=(s*.13,.013,.13)
    bone('Thigh_'+side,hip,knee,'Pelvis');bone('Shin_'+side,knee,ankle,'Thigh_'+side)
    bone('Foot_'+side,ankle,(s*.13,-.17,.055),'Shin_'+side)
bpy.ops.object.mode_set(mode='OBJECT');rig.select_set(False)
objs=[]
def bind(ob,b,matname):
    ob.data.materials.append(M[matname]); vg=ob.vertex_groups.new(name=b);vg.add(list(range(len(ob.data.vertices))),1,'REPLACE')
    mod=ob.modifiers.new('Skin to original rig','ARMATURE');mod.object=rig
    ob.parent=rig
    objs.append(ob);return ob
def mesh(n,v,f,uv,matname,b,smooth=True):
    me=bpy.data.meshes.new(n);me.from_pydata(v,[],f);me.update()
    layer=me.uv_layers.new(name='UVMap')
    for p,fc in zip(me.polygons,uv):
        p.use_smooth=smooth
        for i,c in zip(p.loop_indices,fc):layer.data[i].uv=c
    ob=bpy.data.objects.new(n,me);bpy.context.collection.objects.link(ob);return bind(ob,b,matname)
def ell(n,p,s,matname,b,rot=(0,0,0),seg=20,rings=12):
    bpy.ops.mesh.primitive_uv_sphere_add(segments=seg,ring_count=rings,location=p);ob=bpy.context.object;ob.name=n;ob.scale=s;ob.rotation_euler=rot
    bpy.ops.object.transform_apply(location=False,rotation=False,scale=True)
    for f in ob.data.polygons:f.use_smooth=True
    return bind(ob,b,matname)
def box(n,p,s,matname,b,rot=(0,0,0),bev=.003):
    bpy.ops.mesh.primitive_cube_add(size=1,location=p);ob=bpy.context.object;ob.name=n;ob.dimensions=s;ob.rotation_euler=rot;bpy.ops.object.transform_apply(location=False,rotation=False,scale=True)
    if bev:mod=ob.modifiers.new('Soft edges','BEVEL');mod.width=bev;mod.segments=2
    return bind(ob,b,matname)
def ringmesh(n,sections,matname,b,sides=24,cap=True,smooth=True):
    # z, center x/y, radius x/y; organic elliptical profiles
    v=[]
    for z,cx,cy,rx,ry in sections:
        for i in range(sides):
            a=2*math.pi*i/sides;v.append((cx+rx*math.cos(a),cy+ry*math.sin(a),z))
    f=[];uv=[];total=max(.01,sections[-1][0]-sections[0][0])
    if cap:f.append(tuple(reversed(range(sides))));uv.append([(0,0)]*sides)
    for j in range(len(sections)-1):
        for i in range(sides):
            k=(i+1)%sides
            f.append((j*sides+i,j*sides+k,(j+1)*sides+k,(j+1)*sides+i))
            u0=i/sides;u1=(i+1)/sides;v0=(sections[j][0]-sections[0][0])/total;v1=(sections[j+1][0]-sections[0][0])/total
            uv.append([(u0,v0),(u1,v0),(u1,v1),(u0,v1)])
    if cap:f.append(tuple((len(sections)-1)*sides+i for i in range(sides)));uv.append([(0,0)]*sides)
    return mesh(n,v,f,uv,matname,b,smooth)
def tube(n,pts,rs,matname,b,segments=14,smooth=True):
    points=[Vector(x) for x in pts];v=[];d=[0]
    for j,p in enumerate(points):
        if j:d.append(d[-1]+(p-points[j-1]).length)
        ax=(points[min(j+1,len(points)-1)]-points[max(0,j-1)]).normalized()
        u=ax.cross(Vector((0,1,0)))
        if u.length<.01:u=ax.cross(Vector((1,0,0)))
        u.normalize();w=ax.cross(u).normalized()
        for i in range(segments):
            a=2*math.pi*i/segments;v.append(tuple(p+(u*math.cos(a)+w*math.sin(a))*rs[j]))
    f=[tuple(reversed(range(segments)))];uv=[[(0,0)]*segments]
    for j in range(len(points)-1):
        for i in range(segments):
            k=(i+1)%segments;f.append((j*segments+i,j*segments+k,(j+1)*segments+k,(j+1)*segments+i))
            uv.append([(i/segments,d[j]/.50),((i+1)/segments,d[j]/.50),((i+1)/segments,d[j+1]/.50),(i/segments,d[j+1]/.50)])
    f.append(tuple((len(points)-1)*segments+i for i in range(segments)));uv.append([(0,0)]*segments)
    return mesh(n,v,f,uv,matname,b,smooth)
def strap(n,a,b,width,material,bone,depth=.021):
    a,b=Vector(a),Vector(b);o=box(n,(a+b)/2,(width,depth,(a-b).length),material,bone,bev=.003)
    o.rotation_mode='QUATERNION';o.rotation_quaternion=(b-a).to_track_quat('Z','Y');return o
# clothing body, separate layered lower tunic and upper padded wool.
ringmesh('Tunic hem',[(.78,0,0,.251,.166),(.81,0,0,.245,.165),(.90,0,.006,.217,.154),(.95,0,0,.179,.132),(1.035,0,0,.168,.118)],'Wool','Pelvis')
ringmesh('Linen lower border',[(.765,0,0,.249,.165),(.787,0,0,.253,.169)],'Linen','Pelvis')
ringmesh('Fitted wool torso',[(.98,0,0,.166,.117),(1.05,0,0,.18,.128),(1.14,0,0,.205,.139),(1.31,0,.002,.229,.147),(1.40,0,.003,.247,.135),(1.466,0,0,.185,.10),(1.48,0,0,.085,.078)],'Wool','Chest')
ringmesh('Wide leather waist belt',[(.928,0,0,.18,.13),(.985,0,0,.177,.129)],'DarkLeather','Pelvis')
# central buckle, belt rivets and tongue
box('Brass belt buckle',(0,-.137,.957),(.092,.026,.060),'Brass','Pelvis',bev=.008)
box('Buckle inset',(0,-.154,.957),(.062,.012,.037),'DarkLeather','Pelvis',bev=.003)
box('Buckle pin',(0,-.165,.957),(.052,.009,.009),'Brass','Pelvis',bev=.002)
for x in [-.116,-.077,.079,.118]:
    ell('Belt rivet',(x,-.138+.095*abs(x),.958),(.008,.008,.008),'Brass','Pelvis',seg=10,rings=6)
# shoulder mantle with stitched leather lobes and laces
for s in [-1,1]:
    ell('Leather shoulder guard',(s*.206,.012,1.425),(.102,.119,.052),'Leather','Chest',rot=(0,s*.34,0))
    for j in range(4):
        ell('Guard rivet',(s*(.151+j*.024),-.104+j*.008,1.435-j*.006),(.008,.007,.008),'Brass','Chest',seg=10,rings=6)
    # chest side strap panels
    strap('Shield harness diagonal',(s*.17,-.106,1.432),(-s*.115,-.147,1.07),.046,'DarkLeather','Chest',.016)
    for z in [1.12,1.19,1.26,1.33]:
        x=s*(.11+(z-1.12)*.16)
        ell('Harness stud',(x,-.155,z),(.007,.005,.007),'Brass','Chest',seg=8,rings=6)
# neckline scarf and collar
ringmesh('Linen collar',[(1.465,0,0,.100,.092),(1.49,0,-.003,.097,.085),(1.536,0,0,.075,.072)],'Linen','Neck')
ringmesh('Neck',[(1.49,0,0,.065,.061),(1.565,0,0,.057,.056),(1.59,0,0,.063,.061)],'Skin','Neck')
# garment seam and clasp
strap('Front seam',(0,-.145,1.33),(0,-.13,1.02),.018,'DarkLeather','Chest',.009)
for z in [1.36,1.31,1.26]:
    for s in [-1,1]:ell('Tunic stitch',(s*.016,-.148,z),(.007,.006,.006),'Linen','Chest',seg=8,rings=6)
# limbs, cloth sleeves, fitted trousers, articulated boots and hands
for s,side in [(1,'R'),(-1,'L')]:
    u='UpperArm_'+side;f='Forearm_'+side;ha='Hand_'+side;th='Thigh_'+side;sh='Shin_'+side;fo='Foot_'+side
    tube('Wool upper sleeve '+side,[(s*.222,0,1.44),(s*.265,0,1.36),(s*.30,0,1.25),(s*.327,-.005,1.15)],[.081,.075,.064,.056],'Wool',u)
    ell('Elbow fabric '+side,(s*.328,-.005,1.15),(.058,.055,.06),'Wool',f)
    tube('Lower sleeve '+side,[(s*.328,-.005,1.15),(s*.348,-.016,1.05),(s*.37,-.028,.93)],[.056,.053,.037],'Linen',f)
    tube('Leather vambrace '+side,[(s*.342,-.012,1.105),(s*.36,-.022,1.015),(s*.371,-.028,.95)],[.058,.052,.045],'Leather',f)
    for t in [.02,.106]:
        z=.96+t; xx=s*(.371-(z-.95)*.17)
        tube('Wrist wrap '+side,[(xx,-.027,z),(xx-s*.002,-.027,z+.023)],[.048,.051],'DarkLeather',f,12)
    ell('Gloved palm '+side,(s*.381,-.043,.884),(.041,.039,.067),'DarkLeather',ha)
    for j in range(4):
        ell('Finger '+side,(s*(.357+j*.016),-.067,.849+abs(j-1.5)*.004),(.010,.015,.029),'Skin',ha,seg=12,rings=7)
    ell('Thumb '+side,(s*.346,-.043,.886),(.016,.018,.032),'Skin',ha,rot=(0,s*.35,0),seg=12,rings=8)
    pants=ringmesh('Continuous trousers '+side,[(.15,s*.13,.012,.046,.048),(.27,s*.129,.007,.055,.055),(.38,s*.126,-.002,.062,.062),(.465,s*.124,-.012,.068,.065),(.53,s*.122,-.007,.071,.071),(.66,s*.119,-.004,.083,.078),(.80,s*.111,0,.093,.086),(.91,s*.106,0,.090,.082)],'Trousers',th,sides=20)
    vg=pants.vertex_groups.get(th); low=pants.vertex_groups.new(name=sh)
    for vert in pants.data.vertices:
        high=max(0,min(1,(vert.co.z-.40)/.15))
        vg.add([vert.index],high,'REPLACE');low.add([vert.index],1-high,'REPLACE')
    tube('Tall leather boot '+side,[(s*.126,0,.36),(s*.13,.006,.28),(s*.13,.013,.14),(s*.13,.013,.087)],[.071,.062,.054,.052],'DarkLeather',sh)
    for z in [.28,.335]:
        tube('Boot strap '+side,[(s*.13,.005,z),(s*.13,.005,z+.029)],[.063,.066],'Leather',sh,14)
        box('Boot buckle '+side,(s*.13,-.064,z+.012),(.035,.014,.025),'Brass',sh,bev=.004)
    # toe silhouette, flat sole and heel
    ell('Boot leather foot '+side,(s*.13,-.065,.073),(.065,.143,.075),'DarkLeather',fo)
    box('Stitched sole '+side,(s*.13,-.06,.019),(.125,.263,.029),'Leather',fo,bev=.011)
    box('Boot heel '+side,(s*.13,.043,.039),(.123,.086,.069),'DarkLeather',fo,bev=.011)
# head shape (jaw, cheeks, brow), anatomically restrained stylized face
ringmesh('Face and skull',[(1.55,0,-.005,.056,.059),(1.58,0,-.010,.072,.076),(1.615,0,-.008,.083,.086),(1.66,0,.001,.091,.090),(1.70,0,.006,.097,.090),(1.735,0,.013,.095,.087),(1.78,0,.015,.086,.082),(1.82,0,.019,.058,.061),(1.835,0,.02,.012,.018)],'Skin','Head',sides=32)
for s in [-1,1]:
    ell('Ear',(s*.092,.003,1.681),(.022,.027,.041),'Skin','Head',rot=(0,s*.13,0),seg=16,rings=10)
    ell('Ear shadow',(s*.103,-.012,1.68),(.012,.015,.022),'Lips','Head',seg=12,rings=7)
    # eyes shallow to avoid protrusion. Eyebrow Ridge / lids
    ell('Eye socket',(s*.037,-.079,1.701),(.024,.010,.011),'Shadow','Head',seg=16,rings=10)
    ell('Eye',(s*.037,-.087,1.702),(.018,.009,.0068),'EyeWhite','Head',seg=16,rings=10)
    ell('Iris',(s*.037,-.095,1.701),(.006,.003,.006),'Iris','Head',seg=12,rings=8)
    ell('Pupil',(s*.037,-.0975,1.701),(.0029,.0015,.003),'Pupil','Head',seg=10,rings=8)
    ell('Eyebrow',(s*.037,-.083,1.721),(.027,.009,.005),'Hair','Head',rot=(0,s*.07,0),seg=16,rings=8)
    ell('Cheek',(s*.058,-.066,1.662),(.027,.017,.027),'Skin','Head',seg=18,rings=12)
# nose bridged shape and nostrils
ell('Nose bridge',(0,-.087,1.685),(.017,.025,.039),'Skin','Head',rot=(-.14,0,0))
ell('Nose tip',(0,-.111,1.665),(.020,.018,.016),'Skin','Head')
for s in [-1,1]:ell('Nostril',(s*.014,-.117,1.657),(.006,.004,.004),'Shadow','Head',seg=10,rings=6)
ell('Lower lip',(0,-.088,1.627),(.033,.011,.006),'Lips','Head',seg=18,rings=8)
# beard jaw volume distinct from skin; sculpted lobes and split moustache
ringmesh('Beard jaw',[(1.525,0,-.050,.027,.028),(1.544,0,-.071,.052,.044),(1.58,0,-.069,.077,.052),(1.615,0,-.048,.082,.041),(1.653,0,-.026,.069,.016)],'Beard','Head',sides=26)
for s in [-1,1]:
    ell('Moustache',(s*.025,-.102,1.643),(.033,.013,.010),'Beard','Head',rot=(0,s*.24,0))
    ell('Sideburn',(s*.081,-.007,1.668),(.016,.027,.043),'Hair','Head',rot=(0,s*.10,0))
# hair cap, top knot and individual locks
v=[];f=[];uv=[];steps=32;rings=10
for j in range(rings+1):
    t=j/rings
    for i in range(steps):
        a=2*math.pi*i/steps
        front=max(0,-math.sin(a));back=max(0,math.sin(a))
        theta=t*(1.60-0.30*front+.37*back+.13*math.sin(a*3+.5)*front)
        v.append((.102*math.sin(theta)*math.cos(a),.018+.100*math.sin(theta)*math.sin(a),1.755+.096*math.cos(theta)))
for j in range(rings):
    for i in range(steps):
        k=(i+1)%steps;f.append((j*steps+i,j*steps+k,(j+1)*steps+k,(j+1)*steps+i))
        uv.append([(i/steps,j/rings),((i+1)/steps,j/rings),((i+1)/steps,(j+1)/rings),(i/steps,(j+1)/rings)])
mesh('Swept scalp hair',v,f,uv,'Hair','Head')
ell('Tied back knot',(0,.111,1.765),(.050,.052,.041),'Hair','Head')
tube('Hair tie',[(0,.132,1.789),(0,.132,1.77)],[.045,.045],'DarkLeather','Head',12)
# braid segments behind head and small beard tie
for i in range(4):
    ell('Back braid',(0,.12+i*.008,1.735-i*.028),(.024,.027,.027),'Hair','Head',rot=(0,.12*(-1)**i,0),seg=14,rings=10)
ell('Beard tie',(0,-.061,1.543),(.031,.036,.010),'Brass','Head',seg=14,rings=10)
# pouches and belt equipment
ell('Leather belt pouch',( .181,.022,.886),(.07,.075,.09),'Leather','Pelvis')
box('Pouch flap',(.18,-.039,.925),(.108,.023,.055),'DarkLeather','Pelvis',bev=.008)
ell('Pouch clasp',(.182,-.057,.923),(.010,.006,.010),'Brass','Pelvis',seg=12,rings=8)
# sword in leather scabbard, stylized and non-functional accessory
scA=Vector((-.19,.045,.96));scB=Vector((-.22,.30,.31))
strap('Leather scabbard',scA,scB,.065,'DarkLeather','Pelvis',.040)
strap('Scabbard ferrule',scB,scB+(scA-scB).normalized()*.085,.068,'Iron','Pelvis',.044)
axis=(scA-scB).normalized();tip=scA+axis*.17
tube('Sword grip',[scA,tip],[.019,.017],'DarkLeather','Pelvis',12)
ell('Sword pommel',tip,(.031,.025,.023),'Iron','Pelvis',seg=14,rings=10)
box('Sword guard',scA+axis*.012,(.15,.027,.022),'Iron','Pelvis',rot=(.35,0,0),bev=.004)
# round wooden shield on back: geometry with painted quadrants, rim and metal centre.
def disk(n,c,r,dep,matname,b,segments=64,inner=0,quarter=None):
    cx,cy,cz=c;ang0,ang1=(0,2*math.pi) if quarter is None else quarter
    count=segments if quarter is None else max(8,segments//4)
    vv=[];ff=[];uvv=[]
    for y in [cy-dep/2,cy+dep/2]:
        for rad in [inner,r]:
            for i in range(count+1):
                a=ang0+(ang1-ang0)*i/count;vv.append((cx+rad*math.cos(a),y,cz+rad*math.sin(a)))
    C=count+1
    def face(q):ff.append(tuple(q));uvv.append([(vv[k][0]/(r*2)+.5,(vv[k][2]-cz)/(r*2)+.5) for k in q])
    for i in range(count):
        face((i,i+1,C+i+1,C+i));face((2*C+i,3*C+i,3*C+i+1,2*C+i+1))
        face((C+i,C+i+1,3*C+i+1,3*C+i));face((i,2*C+i,2*C+i+1,i+1))
    return mesh(n,vv,ff,uvv,matname,b,True)
shieldC=(0,.187,1.169);shieldR=.303
disk('Round shield wooden body',shieldC,shieldR,.048,'Wood','Chest')
for i in [0,2]:
    disk('Shield painted sector',(0,.215,1.169),.284,.008,'Paint','Chest',inner=.038,quarter=(i*math.pi/2,(i+1)*math.pi/2))
disk('Shield metal rim',(0,.207,1.169),.316,.040,'Iron','Chest',inner=.284)
disk('Shield central boss base',(0,.235,1.169),.081,.016,'Iron','Chest')
ell('Forged shield boss',(0,.255,1.169),(.061,.044,.061),'Iron','Chest',seg=24,rings=12)
for i in range(16):
    a=2*math.pi*i/16;ell('Rim rivet',(.300*math.cos(a),.235,1.169+.300*math.sin(a)),(.008,.007,.008),'Brass','Chest',seg=10,rings=6)
# planked shield texture grooves
for xx in [-.17,-.085,.085,.17]:
    zz=(shieldR**2-xx**2)**.5
    strap('Back shield plank seam',(xx,.219,1.169-zz+.028),(xx,.219,1.169+zz-.028),.005,'DarkLeather','Chest',.005)
# flexible torso skinning: blend the garment bottom between pelvis, spine and chest.
for ob in objs:
    if ob.name.startswith('Fitted wool torso'):
        vg=ob.vertex_groups.get('Chest'); sp=ob.vertex_groups.new(name='Spine');pe=ob.vertex_groups.new(name='Pelvis')
        for vert in ob.data.vertices:
            z=vert.co.z;ch=max(0,min(1,(z-1.04)/.24));pel=max(0,min(1,(1.08-z)/.10));spi=max(0,1-ch-pel)
            total=ch+pel+spi
            vg.add([vert.index],ch/total,'REPLACE');sp.add([vert.index],spi/total,'REPLACE');pe.add([vert.index],pel/total,'REPLACE')
# Optimized neutral bind-pose FBX: join copies, preserving vertex groups and
# material slots. Keep individual authored pieces in the Blender source.
copies=[]
for original in objs:
    dup=original.copy();dup.data=original.data.copy()
    bpy.context.collection.objects.link(dup);copies.append(dup)
    bpy.ops.object.select_all(action='DESELECT');dup.select_set(True);bpy.context.view_layer.objects.active=dup
    for mod in list(dup.modifiers):
        if mod.type!='ARMATURE':bpy.ops.object.modifier_apply(modifier=mod.name)
bpy.ops.object.select_all(action='DESELECT')
for dup in copies:dup.select_set(True)
bpy.context.view_layer.objects.active=copies[0]
bpy.ops.object.join()
game=bpy.context.object;game.name='Nordic_Adventurer_SkinnedMesh'
assert game.modifiers and len(game.vertex_groups)>10
bpy.ops.object.select_all(action='DESELECT');rig.select_set(True);game.select_set(True)
bpy.context.view_layer.objects.active=rig
bpy.ops.export_scene.fbx(filepath=str(AS/'Models/Nordic_Adventurer.fbx'),use_selection=True,object_types={'MESH','ARMATURE'},axis_forward='-Z',axis_up='Y',apply_unit_scale=True,apply_scale_options='FBX_SCALE_UNITS',use_mesh_modifiers=True,add_leaf_bones=False,bake_anim=False,path_mode='STRIP')
bpy.data.objects.remove(game,do_unlink=True)
# Example clips in source: rotations around model's lateral axis. Frames 1-25/31.
def action(name,frames,fn):
    act=bpy.data.actions.new(name);act.use_fake_user=True;rig.animation_data_create();rig.animation_data.action=act
    for frame in frames:
        phase=(frame-frames[0])/(frames[-1]-frames[0])*2*math.pi
        angles=fn(phase)
        for n,pb in rig.pose.bones.items():
            pb.rotation_mode='QUATERNION';axis=rig.data.bones[n].matrix_local.to_3x3().inverted()@Vector((1,0,0))
            pb.rotation_quaternion=Quaternion(axis,math.radians(angles.get(n,0)))
            pb.keyframe_insert(data_path='rotation_quaternion',frame=frame,group=n)
    rig.animation_data.action=None
    for pb in rig.pose.bones:pb.rotation_quaternion=Quaternion((1,0,0,0))
def walk(phase,run=False):
    amp=38 if run else 25;val=math.sin(phase)
    return {'Thigh_L':amp*val,'Thigh_R':-amp*val,'Shin_L':-max(0,-val)*44,'Shin_R':-max(0,val)*44,'UpperArm_L':-amp*.76*val,'UpperArm_R':amp*.76*val,'Forearm_L':-14,'Forearm_R':-14,'Chest':3 if run else 1}
action('Idle',[1,8,16,24,31],lambda p:{'Spine':math.sin(p)*1.8,'Chest':math.sin(p)*1.2})
action('Walk',[1,5,9,13,17,21,25],lambda p:walk(p))
action('Run',[1,4,7,10,13,16,19],lambda p:walk(p,True))
action('Jump',[1,7,13,19,25],lambda p:{'Thigh_L':18*math.sin(p/2),'Thigh_R':18*math.sin(p/2),'Shin_L':-36*math.sin(p/2),'Shin_R':-36*math.sin(p/2),'UpperArm_L':-20*math.sin(p/2),'UpperArm_R':-20*math.sin(p/2)})
bpy.context.scene.frame_set(1);bpy.ops.file.pack_all();bpy.ops.wm.save_as_mainfile(filepath=str(ROOT/'Source/Nordic_Adventurer.blend'))
# Actual front/back asset render, no concept art.
# Duplicate rig/meshes as a mirrored-view copy and keep source assets unchanged.
rigcopy=rig.copy();rigcopy.data=rig.data.copy();bpy.context.collection.objects.link(rigcopy)
rigcopy.location=(.93,.11,0);rigcopy.rotation_euler.z=math.pi
for ob in objs:
    clone=ob.copy();clone.data=ob.data; bpy.context.collection.objects.link(clone)
    clone.parent=rigcopy
    for mod in clone.modifiers:
        if mod.type=='ARMATURE':mod.object=rigcopy
rig.location=(-.53,0,0);rig.rotation_euler.z=-.22
bpy.ops.mesh.primitive_plane_add(size=200,location=(0,0,-.013));g=bpy.context.object
ground=bpy.data.materials.new('Slate ground');ground.diffuse_color=(.11,.13,.13,1);g.data.materials.append(ground)
s=bpy.context.scene;s.world.use_nodes=True;s.world.node_tree.nodes['Background'].inputs[0].default_value=(.46,.56,.70,1);s.world.node_tree.nodes['Background'].inputs[1].default_value=.55
def light(p,e,sz,col):
    bpy.ops.object.light_add(type='AREA',location=p);o=bpy.context.object;o.data.energy=e;o.data.shape='DISK';o.data.size=sz;o.data.color=col;o.rotation_euler=(Vector((.1,0,1))-o.location).to_track_quat('-Z','Y').to_euler()
light((-3,-4,5),260,4,(1,.83,.66));light((4,-1,4),230,3,(.66,.82,1));light((0,4,4),240,3,(.85,.86,1))
bpy.ops.object.camera_add(location=(.3,-5,2.25));cam=bpy.context.object;cam.rotation_euler=(Vector((.2,0,.94))-cam.location).to_track_quat('-Z','Y').to_euler();cam.data.type='ORTHO';cam.data.ortho_scale=2.75;s.camera=cam
s.render.engine='CYCLES';s.cycles.samples=32;s.cycles.use_denoising=False;s.render.resolution_x=1120;s.render.resolution_y=1000;s.render.resolution_percentage=100;s.render.image_settings.file_format='PNG';s.render.filepath=str(ROOT/'Character_preview.png')
bpy.ops.render.render(write_still=True)
