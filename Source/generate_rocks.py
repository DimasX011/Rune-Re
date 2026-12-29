import bpy, math, random, pathlib, os
from mathutils import Vector
BASE=pathlib.Path(__file__).resolve().parents[1]; AS=BASE/'Assets/NordicLandscapeV6'; MODELS=AS/'Models'
bpy.ops.object.select_all(action='SELECT'); bpy.ops.object.delete(use_global=False)
m=bpy.data.materials.new('Granite'); m.use_nodes=True; n=m.node_tree.nodes; l=m.node_tree.links
bs=n.get('Principled BSDF'); bs.inputs['Roughness'].default_value=.82
for typ in ('Albedo','Normal'):
    t=n.new('ShaderNodeTexImage'); t.image=bpy.data.images.load(str(AS/'Textures'/('Granite_'+typ+'.png')),check_existing=True)
    if typ=='Albedo': l.new(t.outputs['Color'],bs.inputs['Base Color'])
    else:
        t.image.colorspace_settings.name='Non-Color'; nn=n.new('ShaderNodeNormalMap'); nn.inputs['Strength'].default_value=.8; l.new(t.outputs['Color'],nn.inputs['Color']); l.new(nn.outputs[0],bs.inputs['Normal'])
def rock(name,seed,rx,ry,height,lean):
    r=random.Random(seed); sides=10
    angles=[2*math.pi*i/sides+r.uniform(-.12,.12) for i in range(sides)]
    rad=[r.uniform(.78,1.20) for i in range(sides)]
    # horizontal, offset stratum rings with chipped uneven shoulders
    levels=[(0,.77),(.12,1),(.31,.93),(.48,1.04),(.67,.79),(.86,.69),(1,.42)]
    verts=[]
    for j,(z,ratio) in enumerate(levels):
        for i,a in enumerate(angles):
            v=rad[i]*ratio*r.uniform(.90,1.10)
            zz=height*(z+(0 if j==0 else r.uniform(-.048,.048)))
            verts.append((math.cos(a)*rx*v+lean*z,math.sin(a)*ry*v+height*.10*z,zz-.12))
    faces=[tuple(reversed(range(sides)))]
    for j in range(len(levels)-1):
        for i in range(sides):
            a=j*sides+i; b=j*sides+(i+1)%sides; c=b+sides; d=a+sides
            if (j+i)%3==0: faces.extend([(a,b,d),(b,c,d)])
            else: faces.append((a,b,c,d))
    faces.append(tuple((len(levels)-1)*sides+i for i in range(sides)))
    me=bpy.data.meshes.new(name); me.from_pydata(verts,[],faces); me.update()
    ob=bpy.data.objects.new(name,me); bpy.context.collection.objects.link(ob); me.materials.append(m)
    # box-projected UVs set at physical metre scale, seams hidden by facets.
    uv=me.uv_layers.new(name='UVMap')
    for poly in me.polygons:
        normal=poly.normal
        axis=max(range(3),key=lambda a:abs(normal[a]))
        dims=[i for i in range(3) if i!=axis]
        for li in poly.loop_indices:
            v=me.vertices[me.loops[li].vertex_index].co
            uv.data[li].uv=(v[dims[0]]/2.5,v[dims[1]]/2.5)
    # Small bevel on exposed ridges so normals catch sunlight; keep fractured faces distinct.
    bevel=ob.modifiers.new('Chipped rock edges','BEVEL'); bevel.width=.035; bevel.segments=1; bevel.limit_method='ANGLE'; bevel.angle_limit=.32
    weighted=ob.modifiers.new('Weighted normals','WEIGHTED_NORMAL'); weighted.keep_sharp=True
    bpy.ops.object.select_all(action='DESELECT'); ob.select_set(True); bpy.context.view_layer.objects.active=ob
    bpy.ops.export_scene.fbx(filepath=str(MODELS/(name+'.fbx')),use_selection=True,object_types={'MESH'},axis_forward='-Z',axis_up='Y',apply_unit_scale=True,apply_scale_options='FBX_SCALE_UNITS',use_mesh_modifiers=True,add_leaf_bones=False,path_mode='STRIP')
    return ob
models=[]
for args in [('Crag_A',71,1.8,1.25,3.6,.42),('Crag_B',81,2.0,1.5,2.8,-.3),('Crag_C',26,1.35,1.2,4.0,-.52),('Shelf',12,2.1,1.55,1.5,.25),('Boulder',93,.92,.76,1.05,.08)]:
    models.append(rock(*args))
for i,o in enumerate(models): o.location.x=(i-2)*5
bpy.ops.file.pack_all(); bpy.ops.wm.save_as_mainfile(filepath=str(BASE/'Source/Cliff_models.blend'))
