import bpy, math, random, os
from pathlib import Path
from mathutils import Vector
ROOT=Path(__file__).resolve().parents[1]
AS=ROOT/'Assets/NordicInteriorsV9'
OLD=ROOT.parent/'build/Assets/NordicArchitectureV5/Textures'
if not OLD.exists(): OLD=ROOT.parent/'Assets/NordicArchitectureV5/Textures'
if not OLD.exists(): OLD=ROOT/'Assets/NordicArchitectureV5/Textures'
random.seed(8273)
bpy.ops.object.select_all(action='SELECT');bpy.ops.object.delete(use_global=False)
M={}
for n in ['Timber','Trim','Stone','Iron','WoolBlue','WoolRust','Linen','Straw','Leather','Clay','Rug']:
 m=bpy.data.materials.new(n);m.use_nodes=True;bs=m.node_tree.nodes.get('Principled BSDF');nodes=m.node_tree.nodes;links=m.node_tree.links
 src=OLD if n in ['Timber','Trim','Stone','Iron'] else AS/'Textures'
 for suffix in ['Albedo','Normal']:
  path=src/(n+'_'+suffix+'.png');t=nodes.new('ShaderNodeTexImage');t.image=bpy.data.images.load(str(path),check_existing=True)
  if suffix=='Normal':
   t.image.colorspace_settings.name='Non-Color';normal=nodes.new('ShaderNodeNormalMap');normal.inputs['Strength'].default_value=.65;links.new(t.outputs['Color'],normal.inputs['Color']);links.new(normal.outputs['Normal'],bs.inputs['Normal'])
  else:links.new(t.outputs['Color'],bs.inputs['Base Color'])
 bs.inputs['Roughness'].default_value=.8 if n!='Iron' else .52;bs.inputs['Metallic'].default_value=.65 if n=='Iron' else 0
 M[n]=m
def assign(o,n):
 o.data.materials.append(M[n]);return o
def box(n,loc,dim,mat,bev=.012,grain=None,rot=None):
 a,b,c=[d/2 for d in dim];vs=[(-a,-b,-c),(a,-b,-c),(a,b,-c),(-a,b,-c),(-a,-b,c),(a,-b,c),(a,b,c),(-a,b,c)];fs=[(3,2,1,0),(4,5,6,7),(0,1,5,4),(1,2,6,5),(2,3,7,6),(3,0,4,7)]
 me=bpy.data.meshes.new(n);me.from_pydata(vs,[],fs);me.update();uv=me.uv_layers.new()
 for face in me.polygons:
  axes=[i for i in range(3) if max(vs[k][i] for k in face.vertices)-min(vs[k][i] for k in face.vertices)>1e-5];v=grain if grain in axes else max(axes,key=lambda i:dim[i]);u=next(i for i in axes if i!=v)
  for li,vi in zip(face.loop_indices,face.vertices):
   uv.data[li].uv=(vs[vi][u]/(.65 if mat not in ['Rug','WoolBlue','WoolRust','Linen','Straw'] else max(.001,dim[u]))+.5,vs[vi][v]/(1.0 if mat not in ['Rug','WoolBlue','WoolRust','Linen','Straw'] else max(.001,dim[v]))+.5)
 o=bpy.data.objects.new(n,me);bpy.context.collection.objects.link(o);o.location=loc
 if rot:o.rotation_euler=rot
 if bev:
  mod=o.modifiers.new('Worn edges','BEVEL');mod.width=bev;mod.segments=2
  o.modifiers.new('Normals','WEIGHTED_NORMAL')
 return assign(o,mat)
def cyl(n,loc,r,d,mat,verts=24,rot=None):
 bpy.ops.mesh.primitive_cylinder_add(vertices=verts,radius=r,depth=d,location=loc);o=bpy.context.object;o.name=n
 if rot:o.rotation_euler=rot
 return assign(o,mat)
def ell(n,loc,scale,mat):
 bpy.ops.mesh.primitive_uv_sphere_add(segments=16,ring_count=8,location=loc);o=bpy.context.object;o.name=n;o.scale=scale
 bpy.ops.object.transform_apply(location=False,rotation=False,scale=True)
 for p in o.data.polygons:p.use_smooth=True
 return assign(o,mat)
def torus(n,loc,r,t,mat,rot=None):
 bpy.ops.mesh.primitive_torus_add(major_segments=24,minor_segments=8,location=loc,major_radius=r,minor_radius=t);o=bpy.context.object;o.name=n
 if rot:o.rotation_euler=rot
 return assign(o,mat)
def lathe(n,profile,mat,sides=28):
 v=[];f=[]
 for z,r in profile:
  for i in range(sides):
   a=2*math.pi*i/sides;v.append((r*math.cos(a),r*math.sin(a),z))
 for j in range(len(profile)-1):
  for i in range(sides):f.append((j*sides+i,j*sides+(i+1)%sides,(j+1)*sides+(i+1)%sides,(j+1)*sides+i))
 me=bpy.data.meshes.new(n);me.from_pydata(v,[],f);me.update();uv=me.uv_layers.new()
 for p in me.polygons:
  p.use_smooth=True
  for li,vi in zip(p.loop_indices,p.vertices):uv.data[li].uv=(vi%sides/sides, (vi//sides)/(len(profile)-1))
 o=bpy.data.objects.new(n,me);bpy.context.collection.objects.link(o);return assign(o,mat)
def finish(name,fn):
 before=set(bpy.context.scene.objects);fn();objs=[o for o in bpy.context.scene.objects if o not in before and o.type=='MESH']
 bpy.ops.object.select_all(action='DESELECT')
 for o in objs:o.select_set(True)
 bpy.context.view_layer.objects.active=objs[0];bpy.ops.object.join();o=bpy.context.object;o.name=name
 bpy.ops.object.transform_apply(location=True,rotation=True,scale=True)
 bpy.ops.export_scene.fbx(filepath=str(AS/'Models'/(name+'.fbx')),use_selection=True,object_types={'MESH'},axis_forward='-Z',axis_up='Y',apply_unit_scale=True,apply_scale_options='FBX_SCALE_UNITS',use_mesh_modifiers=True,add_leaf_bones=False,bake_anim=False,path_mode='STRIP')
 return o
def table():
 for i in range(5):box('Split oak tabletop',(0,(i-2)*.145,.755),(1.78,.14,.075),'Timber',grain=0)
 for x in [-.70,.70]:
  for y in [-.25,.25]:box('Square leg',(x,y,.355),(.115,.115,.71),'Trim',grain=2)
  box('Trestle cross beam',(x,0,.24),(.105,.62,.095),'Trim',grain=1)
 box('Long stretcher',(0,0,.24),(1.45,.13,.105),'Trim',grain=0)
 for x in [-.65,.65]:
  for y in [-.25,.25]:cyl('Peg',(x,y,.804),.014,.012,'Iron',12)
def bench():
 for i in range(2):box('Seat board',(0,(i-.5)*.155,.435),(1.57,.15,.075),'Timber',grain=0)
 for x in [-.60,.60]:
  box('Bench trestle',(x,0,.195),(.16,.28,.39),'Trim')
 box('Low tie',(0,0,.17),(1.25,.09,.09),'Trim',grain=0)
def bed():
 for x in [-.43,.43]:
  box('Bed side rail',(x,0,.24),(.09,1.78,.20),'Trim',grain=1)
  for y in [-.79,.79]:box('Bed post',(x,y,.31 if y>0 else .235),(.10,.10,.62 if y>0 else .47),'Trim',grain=2)
 for i in range(9):box('Bed slat',(0,(i-4)*.18,.28),(.82,.14,.07),'Timber',grain=0)
 box('Straw tick',(0,0,.365),(.81,1.58,.16),'Straw',.045)
 box('Wool blanket',(0,-.22,.464),(.82,1.12,.045),'WoolBlue',.018)
 for side in [-1,1]:box('Blanket draped edge',(side*.407,-.22,.397),(.035,1.12,.16),'WoolBlue',.012)
 box('Folded rusty cloth',(0,-.63,.502),(.78,.25,.06),'WoolRust',.023)
 ell('Linen pillow',(0,.58,.485),(.35,.18,.085),'Linen')
 for z in [.38,.51]:box('Headboard',(0,.80,z),(.88,.065,.12),'Timber',grain=0)
def chest():
 for i in range(5):box('Body plank',(0,(i-2)*.094,.24),(.74,.090,.43),'Timber',grain=0)
 box('Lid',(0,0,.482),(.79,.50,.09),'Trim',grain=0)
 for x in [-.27,.27]:
  box('Black iron strap',(x,-.252,.266),(.075,.025,.43),'Iron',.005)
  box('Lid strap',(x,0,.538),(.075,.5,.026),'Iron',.005)
  for z in [.10,.35]:ell('Rivet',(x,-.275,z),(.017,.010,.017),'Iron')
 box('Lockplate',(0,-.267,.38),(.12,.025,.14),'Iron',.01);torus('Hasp',(0,-.287,.36),.038,.009,'Iron',(math.pi/2,0,0))
def barrel():
 prof=[(.02,.23),(.08,.27),(.25,.31),(.46,.31),(.64,.27),(.70,.23)]
 # individual staves with tapered faceted profile
 for i in range(18):
  a=2*math.pi*i/18;verts=[];faces=[]
  for z,r in prof:
   for da in [-.163,.163]:
    verts.append((r*math.cos(a+da),r*math.sin(a+da),z))
  for j in range(len(prof)-1):faces.append((j*2,j*2+1,(j+1)*2+1,(j+1)*2))
  me=bpy.data.meshes.new('Stave');me.from_pydata(verts,[],faces);me.update();uv=me.uv_layers.new()
  for p in me.polygons:
   for li,vi in zip(p.loop_indices,p.vertices):uv.data[li].uv=(vi%2,(vi//2)/5)
  o=bpy.data.objects.new('Stave',me);bpy.context.collection.objects.link(o);assign(o,'Timber')
 cyl('Lid',(0,0,.694),.232,.035,'Trim',28)
 for z,r in [(.11,.282),(.35,.317),(.59,.282)]:torus('Iron hoop',(0,0,z),r,.018,'Iron')
def shelf():
 for x in [-.54,.54]:
  for y in [-.14,.14]:box('Upright',(x,y,.70),(.065,.065,1.4),'Trim',grain=2)
 for z in [.18,.67,1.14]:
  box('Shelf',(0,0,z),(1.16,.39,.07),'Timber',grain=0)
 for x in [-.4,.0,.40]:
  for z in [.35,.93]:box('Back slat',(x,.175,z),(.10,.035,.46),'Trim',grain=2)
def jug():
 lathe('Wheel thrown pottery',[(0,0),(.025,.073),(.06,.11),(.19,.115),(.27,.085),(.30,.044),(.33,.048),(.34,.063),(.35,.062),(.35,.044),(.31,.036),(.29,.039),(.23,.07),(.07,.095),(.045,0)],'Clay')
 torus('Jug handle',(.098,0,.24),.065,.014,'Clay',(math.pi/2,0,0))
def bowl():
 lathe('Wooden bowl',[(0,0),(.014,.05),(.035,.095),(.078,.13),(.096,.132),(.10,.12),(.077,.11),(.04,.06),(.025,0)],'Timber')
def cup():
 lathe('Cup',[(0,0),(.015,.051),(.117,.061),(.124,.065),(.13,.060),(.13,.048),(.028,.038),(.023,0)],'Clay')
def basket():
 for i in range(24):
  a=i*2*math.pi/24;box('Wicker rib',(.16*math.cos(a),.16*math.sin(a),.14),(.024,.024,.27),'Straw',.004)
 for j in range(11):torus('Coiled wicker',(0,0,.018+j*.026),.15+j*.003,.013,'Straw')
 cyl('Basket base',(0,0,.018),.155,.036,'Straw')
def rack():
 for x in [-.52,.52]:
  box('Rack upright',(x,0,.69),(.09,.10,1.38),'Trim',grain=2)
  box('Rack foot',(x,0,.05),(.14,.47,.10),'Trim',grain=1)
 for z in [.35,.78,1.30]:box('Tool crossbar',(0,0,z),(1.12,.08,.10),'Timber')
 # axe-like wooden craft tools, mallet, rope coil
 for x,ang in [(-.33,-.13),(.10,.11)]:
  box('Tool shaft',(x,-.075,.86),(.047,.05,.76),'Timber',grain=2,rot=(0,ang,0))
 box('Mallet head',(-.38,-.075,1.20),(.22,.095,.10),'Trim')
 box('Iron plane blade',(.14,-.075,1.18),(.16,.04,.11),'Iron')
 for i in range(5):torus('Coiled rope',(.37,-.17,.79+i*.017),.10,.013,'Straw',(math.pi/2,0,0))
def shield():
 cyl('Wooden shield',(0,0,.31),.29,.043,'Timber',40,(math.pi/2,0,0))
 torus('Shield iron rim',(0,-.024,.31),.287,.014,'Iron',(math.pi/2,0,0))
 ell('Shield central boss',(0,-.057,.31),(.072,.046,.072),'Iron')
 for i in range(12):
  a=i*math.tau/12;ell('Rim peg',(.268*math.cos(a),-.037,.31+.268*math.sin(a)),(.011,.008,.011),'Iron')
def candle():
 cyl('Candle holder',(0,0,.025),.072,.045,'Iron');cyl('Wax candle',(0,0,.105),.032,.15,'Linen');cyl('Wick',(0,0,.19),.007,.025,'Leather',10)
def hearth():
 for i in range(15):
  a=math.tau*i/15;box('Uneven hearth stone',(.42*math.cos(a),.42*math.sin(a),.10),(.20,.20,.20),'Stone',.035,rot=(.04*math.sin(i),.04*math.cos(i),a))
 cyl('Hearth bed',(0,0,.032),.38,.06,'Stone')
def rug():box('Woven rug',(0,0,.012),(1.14,1.78,.025),'Rug',.006,grain=1)
def door():
 # normalized door geometry: width 1, height 2; pivot at centre bottom; editor scales to measured opening
 for i in range(6):box('Door board',((i-2.5)/6,0,1),(.158,.115,1.98),'Timber',.007,grain=2)
 for yy in [-.067,.067]:
  for z in [.34,1.65]:
   box('Cross brace',(0,yy,z),(.94,.043,.115),'Trim',.008,grain=0)
   for x in [-.39,.39]:ell('Hand forged nails',(x,yy+(.026 if yy>0 else -.026),z),(.019,.009,.019),'Iron')
  box('Latch plate',(.35,yy,1.03),(.11,.04,.15),'Iron',.009)
  torus('Ring handle',(.35,yy+(.045 if yy>0 else -.045),1.03),.045,.013,'Iron',(math.pi/2,0,0))
 for z in [.34,1.65]:
  box('Hinge strap',(-.27,-.097,z),(.42,.026,.072),'Iron',.005);cyl('Hinge barrel',(-.49,-.09,z),.035,.14,'Iron')
models={}
for n,fn in [('HallTable',table),('Bench',bench),('Bed',bed),('Chest',chest),('Barrel',barrel),('Shelf',shelf),('Jug',jug),('Bowl',bowl),('Cup',cup),('Basket',basket),('ToolRack',rack),('Shield',shield),('Candle',candle),('Hearth',hearth),('Rug',rug),('DoorLeaf',door)]:
 models[n]=finish(n,fn)
# save editable packed source arranged as a model catalogue
for i,(n,o) in enumerate(models.items()):o.location=(4*(i%4),4*(i//4),0)
bpy.ops.file.pack_all();bpy.ops.wm.save_as_mainfile(filepath=str(ROOT/'Source/Interior_models.blend'))
# Actual new model arrangement: preview only, without claiming Unity render.
for o in models.values():o.hide_render=True
def put(name,loc,ang=0,scale=(1,1,1)):
 o=models[name].copy();o.data=models[name].data;bpy.context.collection.objects.link(o);o.hide_render=False;o.location=loc;o.rotation_euler.z=ang;o.scale=scale;return o
# Hall: open cutaway with two timber walls, framing, furnishings.
for i in range(22):box('Floor plank',((i-10.5)*.28,0,-.075),(.273,4.8,.15),'Timber',.005,grain=1)
for i in range(22):box('Back panel',((i-10.5)*.28,2.35,1.22),(.275,.13,2.44),'Trim',.005,grain=2)
for i in range(17):box('Left panel',(-3.04,(i-8)*.28,1.22),(.13,.275,2.44),'Trim',.005,grain=2)
for xx in [-2.75,-1.4,0,1.4,2.75]:box('Stud',(xx,2.24,1.23),(.12,.16,2.46),'Timber')
for yy in [-1.9,0,1.9]:
 box('Roof tie',(0,yy,2.64),(5.99,.17,.18),'Trim')
 for side in [-1,1]:
  a=Vector((side*3.04,yy,2.45));b=Vector((0,yy,4.03));d=b-a;ob=box('Rafter',(a+b)/2,(.13,.15,d.length),'Trim');ob.rotation_mode='QUATERNION';ob.rotation_quaternion=d.to_track_quat('Z','Y')
put('HallTable',(1.46,.55,0),math.pi/2);put('Bench',(.76,.55,0),math.pi/2);put('Bench',(2.17,.55,0),math.pi/2)
put('Hearth',(-1.58,.1,0));put('Rug',(0,-1.20,0),math.pi/2);put('Chest',(-2.4,1.82,0));put('Shelf',(1.66,2.05,0));put('Barrel',(-2.55,-1.25,0));put('Shield',(-1.45,2.20,1.18))
for name,loc in [('Jug',(1.46,.95,.80)),('Bowl',(1.46,.35,.80)),('Cup',(1.46,-.00,.80)),('Candle',(1.46,.54,.80)),('Basket',(-2.2,1.18,0)),('Jug',(1.45,2.05,1.19)),('Bowl',(1.85,2.05,.72))]:put(name,loc)
# Representative little warm hearth, shown with glowing original flames via simple emissive preview-only cards.
flameMat=bpy.data.materials.new('Preview flame');flameMat.use_nodes=True;N=flameMat.node_tree.nodes;L=flameMat.node_tree.links;N.clear();tex=N.new('ShaderNodeTexImage');tex.image=bpy.data.images.load(str(ROOT.parent/'v81/Assets/NordicFireV81/Textures/Flames/Flame_07.png'));em=N.new('ShaderNodeEmission');em.inputs['Strength'].default_value=2.4;tr=N.new('ShaderNodeBsdfTransparent');mix=N.new('ShaderNodeMixShader');out=N.new('ShaderNodeOutputMaterial');L.new(tex.outputs['Color'],em.inputs['Color']);L.new(tex.outputs['Alpha'],mix.inputs[0]);L.new(tr.outputs[0],mix.inputs[1]);L.new(em.outputs[0],mix.inputs[2]);L.new(mix.outputs[0],out.inputs[0])
for a in [0,1.05,2.1]:
 me=bpy.data.meshes.new('Flame');me.from_pydata([(-.25,0,0),(.25,0,0),(.25,0,.65),(-.25,0,.65)],[],[(0,1,2,3)]);me.update();uv=me.uv_layers.new()
 for i,coord in enumerate([(0,0),(1,0),(1,1),(0,1)]):uv.data[i].uv=coord
 o=bpy.data.objects.new('Flame',me);bpy.context.collection.objects.link(o);o.location=(-1.58,.1,.12);o.rotation_euler.z=a;me.materials.append(flameMat)
bpy.ops.object.light_add(type='POINT',location=(-1.58,.1,.68));o=bpy.context.object;o.data.energy=120;o.data.color=(1,.39,.11);o.data.shadow_soft_size=.30
bpy.ops.object.light_add(type='AREA',location=(1,-3,5.5));o=bpy.context.object;o.data.energy=600;o.data.shape='DISK';o.data.size=5;o.rotation_euler=(Vector((0,0,1.1))-o.location).to_track_quat('-Z','Y').to_euler()
scene=bpy.context.scene;scene.world.use_nodes=True;scene.world.node_tree.nodes['Background'].inputs[0].default_value=(.19,.23,.29,1);scene.world.node_tree.nodes['Background'].inputs[1].default_value=.22
bpy.ops.object.camera_add(location=(7,-9,5.7));cam=bpy.context.object;cam.rotation_euler=(Vector((0,.1,1.1))-cam.location).to_track_quat('-Z','Y').to_euler();cam.data.type='ORTHO';cam.data.ortho_scale=9.8;scene.camera=cam;scene.render.engine='CYCLES';scene.cycles.samples=16;scene.cycles.use_denoising=False;scene.render.resolution_x=1100;scene.render.resolution_y=800;scene.render.resolution_percentage=100;scene.render.image_settings.file_format='PNG';scene.render.filepath=str(ROOT/'Interior_preview.png');bpy.ops.render.render(write_still=True)
