import bpy, math, random, pathlib
from mathutils import Vector
BASE=pathlib.Path(__file__).resolve().parents[1];AS=BASE/'Assets/NordicFireV81';TEX=AS/'Textures/Materials'
bpy.ops.object.select_all(action='SELECT');bpy.ops.object.delete(use_global=False)
def material(n):
    m=bpy.data.materials.new(n);m.use_nodes=True;nds=m.node_tree.nodes;l=m.node_tree.links;bs=nds.get('Principled BSDF')
    bs.inputs['Roughness'].default_value=.88 if n!='Iron' else .59
    bs.inputs['Metallic'].default_value=.75 if n=='Iron' else 0
    t=nds.new('ShaderNodeTexImage');t.image=bpy.data.images.load(str(TEX/(n+'_Albedo.png')),check_existing=True);l.new(t.outputs['Color'],bs.inputs['Base Color'])
    path=TEX/(n+'_Normal.png')
    if path.exists():
        tn=nds.new('ShaderNodeTexImage');tn.image=bpy.data.images.load(str(path),check_existing=True);tn.image.colorspace_settings.name='Non-Color'
        nm=nds.new('ShaderNodeNormalMap');nm.inputs['Strength'].default_value=.8;l.new(tn.outputs['Color'],nm.inputs['Color']);l.new(nm.outputs[0],bs.inputs['Normal'])
    if n=='Ember':
        e=nds.new('ShaderNodeTexImage');e.image=bpy.data.images.load(str(TEX/'Ember_Emission.png'),check_existing=True)
        l.new(e.outputs['Color'],bs.inputs['Emission Color']);bs.inputs['Emission Strength'].default_value=2.1
    return m
M={n:material(n) for n in ['Bark','Charcoal','CutEnd','Iron','Ember']}
def mesh(n,vs,fs,uv,materials,indices):
    me=bpy.data.meshes.new(n);me.from_pydata(vs,[],fs);me.update()
    layer=me.uv_layers.new(name='UVMap')
    for m in materials:me.materials.append(M[m])
    for p,fc,idx in zip(me.polygons,uv,indices):
        p.material_index=idx
        for li,c in zip(p.loop_indices,fc):layer.data[li].uv=c
    o=bpy.data.objects.new(n,me);bpy.context.collection.objects.link(o);return o
def log(name,seed,length,radius):
    r=random.Random(seed);sides=26;rings=8
    a=[2*math.pi*i/sides+r.uniform(-.035,.035) for i in range(sides)]
    rr=[r.uniform(.87,1.17) for i in range(sides)]
    vs=[]
    for j in range(rings):
        t=j/(rings-1);x=-length/2+t*length
        for i,ang in enumerate(a):
            rad=radius*rr[i]*r.uniform(.95,1.05)*(1+.045*math.sin(t*6+i))
            dx=r.uniform(-.017,.017) if j in (0,rings-1) else r.uniform(-.012,.012)
            vs.append((x+dx,math.cos(ang)*rad+.013*math.sin(t*3),math.sin(ang)*rad+.009*math.sin(t*5)))
    fs=[];uv=[];inds=[]
    for j in range(rings-1):
        for i in range(sides):
            k=(i+1)%sides;fs.append((j*sides+i,j*sides+k,(j+1)*sides+k,(j+1)*sides+i))
            uv.append([(i/sides,j/(rings-1)),((i+1)/sides,j/(rings-1)),((i+1)/sides,(j+1)/(rings-1)),(i/sides,(j+1)/(rings-1))])
            # Charred middle, uneven scorch transition.
            inds.append(1 if 1<j<5 and (r.random()<.66 or i%7==0) else 0)
    for j in [0,rings-1]:
        # outward winding (corrected via recalc below)
        face=tuple(reversed([j*sides+i for i in range(sides)])) if j==0 else tuple(j*sides+i for i in range(sides))
        fs.append(face);uv.append([(vs[k][1]/(radius*2.4)+.5,vs[k][2]/(radius*2.4)+.5) for k in face]);inds.append(2)
    obj=mesh(name,vs,fs,uv,['Bark','Charcoal','CutEnd'],inds)
    bpy.ops.object.select_all(action='DESELECT');obj.select_set(True);bpy.context.view_layer.objects.active=obj
    bpy.ops.object.mode_set(mode='EDIT');bpy.ops.mesh.select_all(action='SELECT');bpy.ops.mesh.normals_make_consistent(inside=False);bpy.ops.object.mode_set(mode='OBJECT')
    return obj
def primitive(name,typ,loc,scale,material,rot=(0,0,0)):
    if typ=='cube':bpy.ops.mesh.primitive_cube_add(size=1,location=loc)
    elif typ=='ico':bpy.ops.mesh.primitive_ico_sphere_add(subdivisions=1,radius=1,location=loc)
    elif typ=='cylinder':bpy.ops.mesh.primitive_cylinder_add(vertices=20,radius=1,depth=2,location=loc)
    o=bpy.context.object;o.name=name;o.scale=scale;o.rotation_euler=rot;o.data.materials.append(M[material]);return o
def rod(name,a,b,r,material):
    a,b=Vector(a),Vector(b);delta=b-a
    o=primitive(name,'cylinder',(a+b)/2,(r,r,delta.length/2),material);o.rotation_mode='QUATERNION';o.rotation_quaternion=delta.to_track_quat('Z','Y');return o
def join(name,items):
    bpy.ops.object.select_all(action='DESELECT')
    for o in items:o.select_set(True)
    bpy.context.view_layer.objects.active=items[0];bpy.ops.object.join();o=bpy.context.object;o.name=name
    bpy.ops.object.transform_apply(location=True,rotation=True,scale=True);return o
def basket():
    items=[]
    # iron foot, open basket bars and horizontal rings
    o=primitive('Basket base','cylinder',(0,0,.025),(.066,.066,.025),'Iron');items.append(o)
    for z,r in [(.06,.085),(.225,.122)]:
        bpy.ops.mesh.primitive_torus_add(major_segments=28,minor_segments=8,location=(0,0,z),major_radius=r,minor_radius=.012)
        o=bpy.context.object;o.data.materials.append(M['Iron']);items.append(o)
    for i in range(8):
        a=2*math.pi*i/8;lo=(math.cos(a)*.072,math.sin(a)*.072,.042);mid=(math.cos(a+.04)*.095,math.sin(a+.04)*.095,.145);hi=(math.cos(a)*.119,math.sin(a)*.119,.225)
        items.extend([rod('Forged stave',lo,mid,.010,'Iron'),rod('Forged stave',mid,hi,.010,'Iron')])
    for i in range(5):
        a=i*2.4;r=.036
        items.append(primitive('Hot coal','ico',(math.cos(a)*r,math.sin(a)*r,.105),(.047,.04,.043),'Ember',(i*.25,i*.15,i)))
    return join('TorchBasket',items)
def emberbed():
    r=random.Random(826);items=[]
    for i in range(24):
        a=r.uniform(0,math.tau);d=r.uniform(.025,.28)
        s=r.uniform(.033,.070)
        items.append(primitive('Coal chip','ico',(math.cos(a)*d,math.sin(a)*d,r.uniform(.028,.065)),(s,s*.72,s*.45),'Ember' if i%3 else 'Charcoal',(r.random(),r.random(),a)))
    return join('EmberBed',items)
def export(name,o):
    bpy.ops.object.select_all(action='DESELECT');o.select_set(True);bpy.context.view_layer.objects.active=o
    bpy.ops.export_scene.fbx(filepath=str(AS/'Models'/(name+'.fbx')),use_selection=True,object_types={'MESH'},axis_forward='-Z',axis_up='Y',apply_unit_scale=True,apply_scale_options='FBX_SCALE_UNITS',use_mesh_modifiers=True,add_leaf_bones=False,bake_anim=False,path_mode='STRIP')
A=log('CampfireLog_A',101,.84,.082);B=log('CampfireLog_B',541,.72,.091);C=basket();E=emberbed()
for n,o in [('CampfireLog_A',A),('CampfireLog_B',B),('TorchBasket',C),('EmberBed',E)]:export(n,o)
# Preserve source models in separate positions.
for i,o in enumerate([A,B,C,E]):o.location.x=i*.95
bpy.ops.file.pack_all();bpy.ops.wm.save_as_mainfile(filepath=str(BASE/'Source/Fire_models.blend'))
# Real asset preview; prop arrangement at true metre scale.
for o in [A,B,C,E]:o.hide_render=True
def copy(o,loc,rot=(0,0,0),scale=(1,1,1)):
    q=o.copy();q.data=o.data;bpy.context.collection.objects.link(q);q.hide_render=False;q.location=loc;q.rotation_euler=rot;q.scale=scale;return q
# Ground and iron bowl; existing Unity bowl represented here.
bpy.ops.mesh.primitive_plane_add(size=200,location=(0,0,-.012));ground=bpy.context.object
m=bpy.data.materials.new('Slate ground');m.diffuse_color=(.09,.105,.10,1);ground.data.materials.append(m)
primitive('Existing iron bowl','cylinder',(-.48,0,.115),(.49,.49,.095),'Iron')
copy(E,(-.48,0,.21))
logs=[(A,(-.48,-.11,.275),(.02,.05,.22)),(B,(-.50,.14,.275),(0,-.03,2.79)),(A,(-.55,0,.35),(.08,.10,1.63)),(B,(-.32,.01,.376),(-.1,-.06,2.22)),(B,(-.65,-.025,.385),(.02,.13,.55))]
for o,loc,rot in logs:copy(o,loc,rot)
primitive('Original timber torch shaft','cylinder',(.63,.08,.56),(.044,.044,.56),'Bark')
copy(C,(.63,.08,1.10))
def flame_mat(frame):
    mat=bpy.data.materials.new('Fire texture '+str(frame));mat.use_nodes=True;n=mat.node_tree.nodes;l=mat.node_tree.links;n.clear()
    tex=n.new('ShaderNodeTexImage');tex.image=bpy.data.images.load(str(AS/'Textures/Flames'/f'Flame_{frame:02d}.png'),check_existing=True)
    trans=n.new('ShaderNodeBsdfTransparent');emit=n.new('ShaderNodeEmission');emit.inputs['Strength'].default_value=2.4
    mix=n.new('ShaderNodeMixShader');out=n.new('ShaderNodeOutputMaterial')
    l.new(tex.outputs['Alpha'],mix.inputs[0]);l.new(trans.outputs[0],mix.inputs[1]);l.new(tex.outputs['Color'],emit.inputs[0]);l.new(emit.outputs[0],mix.inputs[2]);l.new(mix.outputs[0],out.inputs['Surface']);return mat
def flame(x,y,z,w,h,angle,frame):
    v=[(-w/2,0,0),(w/2,0,0),(w/2,0,h),(-w/2,0,h)]
    me=bpy.data.meshes.new('Flame card');me.from_pydata(v,[],[(0,1,2,3)]);me.update()
    u=me.uv_layers.new();coords=[(0,0),(1,0),(1,1),(0,1)]
    for i,co in enumerate(coords):u.data[i].uv=co
    o=bpy.data.objects.new('Actual flame frame',me);bpy.context.collection.objects.link(o);o.location=(x,y,z);o.rotation_euler.z=angle;me.materials.append(flame_mat(frame))
for i in range(3):flame(-.48+(i-1)*.11,-.02+i*.02,.38,.50-i*.04,.74+i*.03,(-.55+i*.55),[6,14,21][i])
flame(.63,.08,1.25,.30,.55,0,6);flame(.65,.095,1.28,.23,.45,.75,17)
def light(loc,power,color):
    bpy.ops.object.light_add(type='POINT',location=loc);o=bpy.context.object;o.data.energy=power;o.data.color=color;o.data.shadow_soft_size=.18
light((-.48,0,.66),58,(1,.30,.06));light((.63,.08,1.45),26,(1,.38,.10))
s=bpy.context.scene;s.world.use_nodes=True;s.world.node_tree.nodes['Background'].inputs[0].default_value=(.18,.24,.31,1);s.world.node_tree.nodes['Background'].inputs[1].default_value=.27
bpy.ops.object.light_add(type='AREA',location=(-2,-3,4));o=bpy.context.object;o.data.energy=150;o.data.size=4;o.data.color=(.6,.74,1);o.rotation_euler=(Vector((0,0,.6))-o.location).to_track_quat('-Z','Y').to_euler()
bpy.ops.object.camera_add(location=(1.7,-4,2.5));cam=bpy.context.object;cam.rotation_euler=(Vector((0,0,.75))-cam.location).to_track_quat('-Z','Y').to_euler();cam.data.type='ORTHO';cam.data.ortho_scale=2.35;s.camera=cam
s.render.engine='CYCLES';s.cycles.samples=40;s.cycles.use_denoising=False;s.render.resolution_x=1100;s.render.resolution_y=900;s.render.resolution_percentage=100;s.render.image_settings.file_format='PNG';s.render.filepath=str(BASE/'Fire_preview.png')
bpy.ops.render.render(write_still=True)
