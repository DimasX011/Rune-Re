import bpy, math, random, os, sys
from mathutils import Vector
from pathlib import Path
ROOT=Path.cwd()/'build'; TEX=ROOT/'Assets/NordicArchitectureV5/Textures'; MOD=ROOT/'Assets/NordicArchitectureV5/Models'
random.seed(971)
def reset():
    bpy.ops.object.select_all(action='SELECT'); bpy.ops.object.delete(use_global=False)
    for m in list(bpy.data.materials): bpy.data.materials.remove(m)
def mat(name):
    m=bpy.data.materials.new(name); m.use_nodes=True
    nodes=m.node_tree.nodes; links=m.node_tree.links; bs=nodes.get('Principled BSDF')
    for suffix,label in [('_Albedo','color'),('_Normal','normal'),('_MetallicSmoothness','rough')]:
        img=bpy.data.images.load(str(TEX/(name+suffix+'.png')),check_existing=True)
        if label!='color': img.colorspace_settings.name='Non-Color'
        t=nodes.new('ShaderNodeTexImage'); t.image=img
        if label=='color': links.new(t.outputs['Color'],bs.inputs['Base Color'])
        elif label=='normal':
            n=nodes.new('ShaderNodeNormalMap'); n.inputs['Strength'].default_value=.75; links.new(t.outputs['Color'],n.inputs['Color']); links.new(n.outputs['Normal'],bs.inputs['Normal'])
        else:
            inv=nodes.new('ShaderNodeMath'); inv.operation='SUBTRACT'; inv.inputs[0].default_value=1; links.new(t.outputs['Alpha'],inv.inputs[1]); links.new(inv.outputs[0],bs.inputs['Roughness'])
    bs.inputs['Metallic'].default_value=.82 if name=='Iron' else 0
    return m
def mesh_obj(name,vs,faces,uvs,material):
    me=bpy.data.meshes.new(name); me.from_pydata(vs,[],faces); me.update()
    uv=me.uv_layers.new(name='UVMap')
    for poly,uvface in zip(me.polygons,uvs):
        for li,flat in zip(poly.loop_indices,uvface): uv.data[li].uv=flat
    ob=bpy.data.objects.new(name,me); bpy.context.collection.objects.link(ob); ob.data.materials.append(material); return ob
def box(name,center,size,material,rot=None,grain=None,bevel=0):
    a,b,c=[d*.5 for d in size]
    v=[(-a,-b,-c),(a,-b,-c),(a,b,-c),(-a,b,-c),(-a,-b,c),(a,-b,c),(a,b,c),(-a,b,c)]
    f=[(3,2,1,0),(4,5,6,7),(0,1,5,4),(1,2,6,5),(2,3,7,6),(3,0,4,7)]
    uvs=[]
    for face in f:
        axes=[i for i in range(3) if max(v[k][i] for k in face)-min(v[k][i] for k in face)>1e-5]
        va=grain if grain in axes else max(axes,key=lambda i:size[i]); ua=next(i for i in axes if i!=va)
        # Wood fibres follow the longest axis; tile in metres rather than stretch once per plank.
        uvs.append([(v[k][ua]/.75+.5,v[k][va]/1.25+.5) for k in face])
    ob=mesh_obj(name,v,f,uvs,material); ob.location=center
    if rot is not None: ob.rotation_euler=rot
    if bevel:
        mod=ob.modifiers.new('Soft worn edges','BEVEL'); mod.width=bevel; mod.segments=1
        mo=ob.modifiers.new('Weighted normals','WEIGHTED_NORMAL'); mo.keep_sharp=True
    return ob
def beam(name,a,b,section,material,bevel=.012):
    a,b=Vector(a),Vector(b); delta=b-a
    ob=box(name,(a+b)/2,(section[0],section[1],delta.length),material,grain=2,bevel=bevel)
    ob.rotation_mode='QUATERNION'; ob.rotation_quaternion=delta.to_track_quat('Z','Y')
    return ob
def combine(items,name):
    bpy.ops.object.select_all(action='DESELECT')
    for ob in items: ob.select_set(True)
    bpy.context.view_layer.objects.active=items[0]
    bpy.ops.object.join(); items[0].name=name
    return items[0]
def house(w,d,h,large):
    mats={n:mat(n) for n in ['Timber','Trim','Shingle','Stone','Iron']}
    wood,trim,shingle,stone,iron=[mats[k] for k in ['Timber','Trim','Shingle','Stone','Iron']]
    floor=.33; half=w/2; depth=d/2; pitch=.68 if large else .72; over=.42 if large else .32
    # sunk structural foundation and stone blocks in two courses
    box('FOUND_Solid plinth',(0,0,.035),(w+.08,d+.08,.59),stone,bevel=.025)
    for side in [-1,1]:
        for row in range(2):
            for axis,length,offset in [(0,w,depth),(1,d,half)]:
                n=math.ceil(length/.59); step=length/n
                for i in range(n):
                    pos=-length/2+step*(i+.5)
                    center=(pos,side*offset,.01+row*.17) if axis==0 else (side*offset,pos,.01+row*.17)
                    dims=(step-.025,.28,.16) if axis==0 else (.28,step-.025,.16)
                    box('Stone course',center,dims,stone,(0,0,random.uniform(-.035,.035)),bevel=.025)
    box('FLOOR_Timber deck',(0,0,.34),(w-.13,d-.13,.13),wood,bevel=.015)
    # Actual board sections: front door and shutter openings, no wall hidden behind them.
    doorw=1.24 if large else .94; doorh=1.90 if large else 1.54
    def wall_section(name,a,b,lo,hi,side,axis):
        if b<=a or hi<=lo: return
        # Continuous collision/backing panel, then visible individually modelled boards.
        center=((a+b)/2,side*(depth-.055),(lo+hi)/2) if axis==0 else (side*(half-.055),(a+b)/2,(lo+hi)/2)
        size=(b-a,.125,hi-lo) if axis==0 else (.125,b-a,hi-lo)
        box('WALL_'+name,center,size,trim)
        count=max(1,math.ceil((b-a)/.255)); step=(b-a)/count
        for i in range(count):
            pos=a+step*(i+.5)
            center=(pos,side*(depth+.018),(lo+hi)/2) if axis==0 else (side*(half+.018),pos,(lo+hi)/2)
            size=(step-.012,.095,hi-lo-.006) if axis==0 else (.095,step-.012,hi-lo-.006)
            box('Board '+name,center,size,wood if random.random()>.17 else trim,grain=2,bevel=.008)
    front=-1
    wall_section('Front left',-half,-doorw/2,floor,h,front,0)
    wall_section('Front right',doorw/2,half,floor,h,front,0)
    wall_section('Door lintel fill',-doorw/2,doorw/2,floor+doorh,h,front,0)
    wall_section('Rear',-half,half,floor,h,1,0)
    for side in [-1,1]:
        win=.77 if large else .6; wl=floor+.87; wh=min(h-.20,wl+.56)
        wall_section('Side A',-depth,-win/2,floor,h,side,1)
        wall_section('Side B',win/2,depth,floor,h,side,1)
        wall_section('Sill',-win/2,win/2,floor,wl,side,1)
        wall_section('Head',-win/2,win/2,wh,h,side,1)
        xx=side*(half+.085)
        box('Shutter closed',(xx,0,(wl+wh)/2),(.13,win,wh-wl),trim,bevel=.012)
        for yy in [-win/2,win/2]:
            box('Shutter jamb',(xx,yy,(wl+wh)/2),(.2,.10,wh-wl+.16),wood,bevel=.009)
        for zz in [wl,wh]:
            box('Window frame',(xx,0,zz),(.22,win+.22,.11),wood,bevel=.012)
        box('Shutter cross rail',(xx+side*.085,0,(wl+wh)/2),(.07,win-.08,.11),wood,bevel=.012)
    for X in [-half+.04,half-.04]:
        for Y in [-depth+.04,depth-.04]:
            box('Corner timber',(X,Y,(floor+h)/2),(.29,.29,h-floor+.13),trim,bevel=.025)
    for side in [-1,1]:
        for zz in [floor+.08,h-.075]:
            box('Front rear tie beam',(0,side*(depth+.075),zz),(w+.15,.20,.18),trim,bevel=.018)
            box('Side tie beam',(side*(half+.075),0,zz),(.20,d+.15,.18),trim,bevel=.018)
    # Door leaves and wrought-iron hardware. Door body collision can be removed or animated later.
    box('DOOR_Closed leaf',(0,-depth-.075,floor+doorh/2),(doorw-.045,.14,doorh-.04),trim,bevel=.01)
    for i in range(6):
        box('Door plank',(-doorw/2+(i+.5)*doorw/6,-depth-.16,floor+doorh/2),(doorw/6-.012,.065,doorh-.075),wood,grain=2,bevel=.009)
    for x in [-doorw/2-.07,doorw/2+.07]:
        box('Door jamb',(x,-depth-.18,floor+doorh/2),(.15,.20,doorh+.14),trim,bevel=.018)
    box('Door header',(0,-depth-.18,floor+doorh+.055),(doorw+.29,.22,.17),trim,bevel=.018)
    for zz in [floor+.38,floor+doorh-.38]:
        box('Forged hinge strap',(-doorw*.13,-depth-.206,zz),(doorw*.69,.035,.11),iron,bevel=.015)
        for x in [-doorw*.37,0,doorw*.19]:
            box('Iron rivet',(x,-depth-.232,zz),(.045,.03,.045),iron,bevel=.012)
    box('Door handle',(doorw*.28,-depth-.24,floor+doorh*.53),(.10,.1,.20),iron,bevel=.03)
    # Roof defined from a single roof plane y=peak-slope*abs(x); no mismatched rotated roof cubes.
    peak=h+pitch*half+.035; eaveX=half+over; eaveZ=peak-pitch*eaveX; roofDepth=depth+over
    for side in [-1,1]:
        # solid slab whose underside meets the wall tops, plus tiles laid from eave up to ridge
        a=Vector((side*eaveX,0,eaveZ)); b=Vector((0,0,peak))
        t=(b-a).normalized(); n=Vector((side*pitch,0,1)).normalized(); span=(b-a).length
        angle=math.atan2(-side*pitch,1)
        box('Roof deck',(a+b)/2+n*.065,(span,roofDepth*2,.13),trim,(0,-angle,0),grain=0,bevel=.009)
        # box rotation around Y: positive rotates local X down in Z, so side positive pitch descends.
        rows=math.ceil(span/.34); rowstep=span/rows
        for row in range(rows):
            center=a+t*((row+.5)*rowstep)+n*(.17+row*.003)
            tiles=[]; ncols=math.ceil(roofDepth*2/.34); step=roofDepth*2/ncols
            for i in range(ncols):
                # stagger seams; clip end pieces to roof boundary
                y0=-roofDepth+i*step+(step*.5 if row%2 else 0); y1=min(roofDepth,y0+step)
                if y1-y0>.035:
                    q=center.copy(); q.y=(y0+y1)/2
                    tiles.append(box('Shingle',q,(rowstep+.045,y1-y0-.012,.065),shingle,(0,side*math.atan(pitch),0),grain=0))
            if row%2:
                q=center.copy(); q.y=-roofDepth+step*.25
                tiles.append(box('Shingle edge',q,(rowstep+.045,step*.5-.012,.065),shingle,(0,side*math.atan(pitch),0),grain=0))
            combine(tiles,'Roof shingles row %02d'%row)
        # fascia along gable slopes, eaves along length
        for yy in [-roofDepth-.035,roofDepth+.035]:
            beam('Gable rake beam',(a.x,yy,a.z+.09),(0,yy,peak+.16),(.16,.19),trim)
        box('Eave beam',(a.x,0,a.z+.04),(.16,roofDepth*2+.12,.16),trim,bevel=.02)
    box('Ridge cap',(0,0,peak+.19),(.32,roofDepth*2+.17,.145),trim,bevel=.04)
    for side in [-1,1]:
        # triangular gable infill with individually trimmed planks; upper edges follow roof plane
        count=math.ceil(w/.24); step=w/count
        for i in range(count):
            x0=-half+i*step+.006; x1=-half+(i+1)*step-.006
            top0=peak-pitch*abs(x0); top1=peak-pitch*abs(x1)
            yy=side*(depth+.015); th=.12
            vs=[(x0,yy-th/2,h),(x1,yy-th/2,h),(x1,yy-th/2,top1),(x0,yy-th/2,top0),(x0,yy+th/2,h),(x1,yy+th/2,h),(x1,yy+th/2,top1),(x0,yy+th/2,top0)]
            faces=[(0,1,2,3),(7,6,5,4),(4,5,1,0),(3,2,6,7),(0,3,7,4),(1,5,6,2)]
            uvs=[[(vs[k][0]/.75,vs[k][2]/1.25) for k in f] for f in faces]
            mesh_obj('Gable board',vs,faces,uvs,wood if i%5 else trim)
        yy=side*(depth+.11)
        beam('Gable center post',(0,yy,h),(0,yy,peak-.06),(.16,.16),trim)
        for sign in [-1,1]:
            beam('Gable diagonal brace',(sign*half*.78,yy,h+.05),(0,yy,h+pitch*half*.64),(.13,.15),trim)
    # Short stone/wood entry step
    box('FLOOR_Entry step',(0,-depth-.37,.07),(doorw+.35,.48,.24),stone,bevel=.025)
    # Fix gable windings robustly using edit mode recalculation all mesh normals if needed.
    bpy.ops.object.select_all(action='DESELECT')
    for ob in bpy.context.scene.objects:
        if ob.type=='MESH' and ob.name.startswith('Gable board'): ob.select_set(True); bpy.context.view_layer.objects.active=ob
    bpy.ops.object.mode_set(mode='EDIT'); bpy.ops.mesh.select_all(action='SELECT'); bpy.ops.mesh.normals_make_consistent(inside=False); bpy.ops.object.mode_set(mode='OBJECT'); bpy.ops.object.select_all(action='DESELECT')

def export(name):
    bpy.ops.object.select_all(action='SELECT')
    bpy.ops.export_scene.fbx(filepath=str(MOD/(name+'.fbx')),use_selection=True,object_types={'MESH'},axis_forward='-Z',axis_up='Y',apply_unit_scale=True,apply_scale_options='FBX_SCALE_UNITS',use_mesh_modifiers=True,add_leaf_bones=False,embed_textures=False,path_mode='STRIP')
    bpy.ops.file.pack_all(); bpy.ops.wm.save_as_mainfile(filepath=str(ROOT/'Blender_Source'/(name+'.blend')))

def preview():
    # actual asset rendered, not a target illustration
    bpy.ops.mesh.primitive_plane_add(size=200,location=(0,0,-.27)); ground=bpy.context.object
    m=bpy.data.materials.new('Backdrop'); m.diffuse_color=(.15,.17,.15,1); ground.data.materials.append(m)
    world=bpy.context.scene.world; world.use_nodes=True; world.node_tree.nodes['Background'].inputs[0].default_value=(.40,.48,.56,1); world.node_tree.nodes['Background'].inputs[1].default_value=.42
    def light(loc,power,size,color):
        bpy.ops.object.light_add(type='AREA',location=loc); o=bpy.context.object; o.data.energy=power; o.data.shape='DISK'; o.data.size=size; o.data.color=color; o.rotation_euler=(Vector((0,0,2))-o.location).to_track_quat('-Z','Y').to_euler()
    light((-8,-11,13),2200,8,(1,.83,.66)); light((9,4,10),1700,8,(.68,.81,1))
    bpy.ops.object.camera_add(location=(12,-14,9)); cam=bpy.context.object; cam.rotation_euler=(Vector((0,0,2.5))-cam.location).to_track_quat('-Z','Y').to_euler(); cam.data.type='ORTHO'; cam.data.ortho_scale=12.5
    s=bpy.context.scene; s.camera=cam; s.render.engine='CYCLES'; s.cycles.samples=16; s.cycles.use_denoising=True; s.render.resolution_x=1000; s.render.resolution_y=780; s.render.resolution_percentage=100
    s.render.image_settings.file_format='PNG'; s.render.filepath=str(ROOT/'Architecture_preview.png'); bpy.ops.render.render(write_still=True)

reset(); house(7.4,5.2,2.68,True); export('Nordic_Longhouse')
# snapshot for preview after hut exported
reset(); house(4.2,3.5,2.30,False); export('Nordic_Hut')
bpy.ops.wm.open_mainfile(filepath=str(ROOT/'Blender_Source/Nordic_Longhouse.blend')); preview()
