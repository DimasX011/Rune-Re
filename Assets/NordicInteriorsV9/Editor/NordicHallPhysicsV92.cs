using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace NordicInteriorsV9
{
    public static class NordicHallPhysicsV92
    {
        const string StageName="V9 - Doors and interiors";
        const string NewName="V9.2 - Unified hall collision";
        const string Gen="Assets/NordicInteriorsV9/Generated";
        [MenuItem("Rune Remake/Interiors v9.2/Rebuild longhouse passage physics")]
        public static void Build()
        {
            if(!Locate(out Transform house,out Transform stage,out NordicDoorV9 door,out Terrain terrain,out CharacterController player))return;
            Transform old=stage.Find(NewName);
            if(old)
            {
                var state=old.GetComponent<NordicHallPassageV92>();
                if(!state||!state.walkable){Fail("Неполная группа v9.2. Ничего не изменено.");return;}
                Switch(state,true);return;
            }
            if(!EditorUtility.DisplayDialog("Hall physics v9.2",
                "Пересоздать только физику передней стены, пола и входа большого дома?\nМодели дома и мебель сохраняются. Старые коллайдеры будут отключены, но не удалены.",
                "Исправить","Отмена"))return;
            Transform geom=house.Find("Geometry - FBX");
            var deck=geom?geom.GetComponentsInChildren<MeshFilter>(true).FirstOrDefault(f=>f.name.StartsWith("FLOOR_Timber deck")):null;
            if(!deck||!deck.sharedMesh){Fail("Не найден исходный пол v5.");return;}
            Transform frame=stage.Find("01 - Entrance cut and structure/Door frame and entrance steps");
            Transform boards=stage.Find("03 - Floor and exposed rafters/Board floor collision");
            if(!frame||!boards){Fail("Не найдены вход и пол v9.");return;}
            Transform[] steps=frame.Cast<Transform>().Where(t=>t.name.StartsWith("Stone entrance step ")).ToArray();
            if(steps.Length==0){Fail("Не найдены исходные каменные ступени.");return;}
            Undo.IncrementCurrentGroup();int undo=Undo.GetCurrentGroup();Undo.SetCurrentGroupName("Hall passage collision v9.2");
            List<string> assets=new List<string>();
            try
            {
                if((stage.localPosition).sqrMagnitude>.000001f||Quaternion.Angle(stage.localRotation,Quaternion.identity)>.05f||
                    (stage.localScale-Vector3.one).sqrMagnitude>.000001f)
                    throw new Exception("V9 stage transform changed; cannot align a local mesh.");
                Bounds floor=MeshBounds(house,deck);
                Bounds board=BoxBounds(house,boards.GetComponent<BoxCollider>());
                float top=Mathf.Max(floor.max.y,board.max.y);
                Vector3 dp=house.InverseTransformPoint(door.transform.position);
                float front=floor.min.z-.065f;
                if(Mathf.Abs(dp.z-(front-.18f))>.30f||floor.size.x<5f)
                    throw new Exception("Unexpected longhouse size or direction.");
                float center=dp.x,clear=Mathf.Clamp(door.width+.055f,1.18f,1.40f);
                float rampWidth=Mathf.Max(clear+.18f,1.40f);
                float landing=dp.z-.26f,outer=landing-1.38f;
                float low=GroundFootprint(terrain,house,center,outer,rampWidth)+.01f;
                float required=Mathf.Max(1.38f,(top-low)/Mathf.Tan(22f*Mathf.Deg2Rad));
                outer=landing-Mathf.Min(required,2.10f);
                low=GroundFootprint(terrain,house,center,outer,rampWidth)+.01f;
                if(top-low<-.12f||top-low>1.1f)throw new Exception("Unexpected ground-to-floor elevation.");
                float x0=floor.min.x,x1=floor.max.x,z0=floor.min.z,z1=floor.max.z;
                float wallLeft=x0-.075f,wallRight=x1+.075f;
                float rampLeft=center-rampWidth*.5f,rampRight=center+rampWidth*.5f;
                float bottom=Mathf.Min(low,top)-.22f;
                if(rampLeft<x0||rampRight>x1||landing>=z0)throw new Exception("Unexpected ramp alignment.");

                // Collect only known, superseded collision components before creating new ones.
                List<Collider> replaced=new List<Collider>();
                foreach(Collider c in house.GetComponentsInChildren<Collider>(true))
                {
                    if(c==null||c.transform==door.hinge||c.transform.IsChildOf(door.hinge))continue;
                    string n=c.name;
                    bool foundation=n.StartsWith("FOUND_Solid plinth");
                    bool oldFloor=n.StartsWith("FLOOR_Timber deck")||n=="Board floor collision";
                    bool oldStep=n.StartsWith("FLOOR_Entry step")||n.StartsWith("Stone entrance step ");
                    bool frontWall=n.StartsWith("WALL_Front")||n.StartsWith("WALL_Door lintel")||
                        n.StartsWith("Trimmed WALL_Front")||n.StartsWith("Trimmed WALL_Door lintel")||
                        n.StartsWith("Heavy door jamb")||n.StartsWith("Carved lintel");
                    bool oldRamp=n=="Continuous stone threshold and ramp";
                    if(foundation||oldFloor||oldStep||frontWall||oldRamp)replaced.Add(c);
                }
                if(!replaced.Any(c=>c.name.StartsWith("FLOOR_Timber deck"))&&!replaced.Any(c=>c.name=="Board floor collision"))
                    throw new Exception("No v9 floor collision to replace.");
                var hidden=steps.Select(t=>t.gameObject).ToList();
                Transform v91=stage.Find("V9.1 - Continuous hall entrance");
                if(v91)hidden.Add(v91.gameObject);
                Transform group=Group(NewName,stage);
                NordicHallPassageV92 state=Undo.AddComponent<NordicHallPassageV92>(group.gameObject);
                state.house=house;state.door=door;
                state.centerX=center;state.openingWidth=clear;state.frontZ=front;state.outerZ=outer;
                state.landingZ=landing;state.deckFrontZ=z0;state.deckRearZ=z1;state.lowY=low;state.highY=top;
                state.originalColliders=replaced.ToArray();
                state.originalColliderEnabled=replaced.Select(c=>c.enabled).ToArray();
                state.originalObjects=hidden.ToArray();
                state.originalObjectActive=hidden.Select(g=>g.activeSelf).ToArray();
                state.originalDoorPassable=door.passableWhenOpen;state.originalDoorAngle=door.passableAngle;

                // One T-shaped collider: narrow ramp and broad hall floor share the
                // exact same edge, with no duplicate floors/protruding stair risers.
                Mesh surface=MakeWalkable(x0,x1,z0,z1,rampLeft,rampRight,outer,landing,low,top,bottom);
                Save(surface,"UnifiedHallWalkableV92",assets);
                Transform walk=Group("One continuous floor and entry collision",group);
                MeshCollider mc=Undo.AddComponent<MeshCollider>(walk.gameObject);
                mc.sharedMesh=surface;mc.convex=false;mc.isTrigger=false;state.walkable=mc;
                // Stone ramp visual matches the new physics and original floor level.
                Mesh visual=MakeWalkable(rampLeft,rampRight,z0,z0+.015f,rampLeft,rampRight,outer,landing,low,top,bottom);
                Save(visual,"HallEntryVisualV92",assets);
                Transform v=Group("Stone approach - visual",group);
                Undo.AddComponent<MeshFilter>(v.gameObject).sharedMesh=visual;
                MeshRenderer mr=Undo.AddComponent<MeshRenderer>(v.gameObject);
                MeshRenderer original=steps[0].GetComponentInChildren<MeshRenderer>(true);
                if(!original||!original.sharedMaterial)throw new Exception("Stone material missing.");
                mr.sharedMaterial=original.sharedMaterial;

                // Front physics is now three explicit, solid boxes. Their edges are
                // OUTSIDE the opening; no clipped concave triangle can catch the capsule.
                float leftEnd=center-clear*.5f,rightStart=center+clear*.5f;
                var backing=geom.GetComponentsInChildren<MeshFilter>(true).FirstOrDefault(f=>f.name.StartsWith("WALL_Front left")&&f.sharedMesh);
                float wallBottom=bottom,lintel=top+2.15f;
                float wallTop=Mathf.Max(lintel+.22f,backing?MeshBounds(house,backing).max.y:top+2.42f);
                float wallZ=front-.055f,wallDepth=.38f;
                AddBox(group,"Front collision LEFT",new Vector3((wallLeft+leftEnd)*.5f,(wallBottom+wallTop)*.5f,wallZ),
                    new Vector3(leftEnd-wallLeft,wallTop-wallBottom,wallDepth));
                AddBox(group,"Front collision RIGHT",new Vector3((rightStart+wallRight)*.5f,(wallBottom+wallTop)*.5f,wallZ),
                    new Vector3(wallRight-rightStart,wallTop-wallBottom,wallDepth));
                AddBox(group,"Front collision LINTEL",new Vector3(center,(lintel+wallTop)*.5f,wallZ),
                    new Vector3(clear,wallTop-lintel,wallDepth));
                ApplyOriginalState(state,true);
                Physics.SyncTransforms();
                string report=Audit(state,player,terrain);
                AssetDatabase.SaveAssets();
                EditorSceneManager.MarkSceneDirty(house.gameObject.scene);
                Undo.CollapseUndoOperations(undo);
                Selection.activeGameObject=group.gameObject;
                Debug.Log("[Hall v9.2] Replaced "+replaced.Count+" collider components. Opening "+clear.ToString("F2")+
                    " x 2.15m. "+report);
                EditorUtility.DisplayDialog("Hall physics v9.2","Установлена единая коллизия пола и входа.\n"+report+
                    "\nCtrl+S, Play, войди и выйди. При затруднении ищи [Hall v9.2] в Console.","OK");
            }
            catch(Exception e)
            {
                Undo.RevertAllDownToGroup(undo);foreach(string path in assets)AssetDatabase.DeleteAsset(path);
                Debug.LogException(e);Fail("Установка отменена. Подробности в Console.");
            }
        }
        [MenuItem("Rune Remake/Interiors v9.2/Restore previous longhouse physics")]
        public static void Restore()
        {
            if(!Locate(out Transform house,out Transform stage,out NordicDoorV9 door,out Terrain terrain,out CharacterController player))return;
            Transform g=stage.Find(NewName);var s=g?g.GetComponent<NordicHallPassageV92>():null;
            if(!s){Fail("v9.2 ещё не установлен.");return;}Switch(s,false);
        }
        static void Switch(NordicHallPassageV92 state,bool use)
        {
            Undo.IncrementCurrentGroup();int group=Undo.GetCurrentGroup();
            ApplyOriginalState(state,use);Undo.RecordObject(state.gameObject,"Toggle hall collision v9.2");state.gameObject.SetActive(use);
            Physics.SyncTransforms();EditorSceneManager.MarkSceneDirty(state.gameObject.scene);Undo.CollapseUndoOperations(group);
            Debug.Log("[Hall v9.2] "+(use?"Active":"Restored previous collision"));
        }
        static void ApplyOriginalState(NordicHallPassageV92 s,bool use)
        {
            for(int i=0;i<s.originalColliders.Length;i++)
            {
                Collider c=s.originalColliders[i];if(!c)continue;
                Undo.RecordObject(c,"Toggle previous hall collision");c.enabled=!use&&s.originalColliderEnabled[i];
            }
            for(int i=0;i<s.originalObjects.Length;i++)
            {
                GameObject g=s.originalObjects[i];if(!g)continue;
                Undo.RecordObject(g,"Toggle previous hall approach");g.SetActive(!use&&s.originalObjectActive[i]);
            }
            Undo.RecordObject(s.door,"Set hall door physics");
            s.door.passableWhenOpen=use||s.originalDoorPassable;s.door.passableAngle=use?65f:s.originalDoorAngle;
            BoxCollider leaf=s.door.hinge.GetComponent<BoxCollider>();
            Undo.RecordObject(leaf,"Restore closed leaf collision");leaf.enabled=true;
        }
        static string Audit(NordicHallPassageV92 s,CharacterController player,Terrain terrain)
        {
            var hits=new HashSet<string>();
            BoxCollider leaf=s.door.hinge.GetComponent<BoxCollider>();bool enabled=leaf.enabled;
            leaf.enabled=false;
            try
            {
                Physics.SyncTransforms();
                float radius=player?Mathf.Max(.12f,player.radius-player.skinWidth*.35f):.305f;
                float height=player?player.height:1.88f;
                int count=Mathf.CeilToInt((s.deckFrontZ+.55f-s.outerZ)/.085f);
                for(int side=-1;side<=1;side++)
                    for(int i=0;i<=count;i++)
                    {
                        float z=Mathf.Lerp(s.outerZ,s.deckFrontZ+.55f,(float)i/count);
                        Vector3 foot=s.house.TransformPoint(new Vector3(s.centerX+side*.08f,s.SurfaceY(z)+.065f,z));
                        Vector3 a=foot+Vector3.up*radius,b=foot+Vector3.up*(height-radius);
                        foreach(Collider c in Physics.OverlapCapsule(a,b,radius,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore))
                        {
                            if(!c||c==s.walkable||c==leaf||c==player||(player&&c.transform.IsChildOf(player.transform)))continue;
                            if(c.bounds.max.y<=foot.y+.02f)continue;
                            if(c.transform==terrain.transform||c.transform.IsChildOf(terrain.transform))continue;
                            hits.Add(c.name);
                        }
                    }
            }
            finally{leaf.enabled=enabled;Physics.SyncTransforms();}
            return hits.Count==0?"Аудит: посторонних пересечений капсулы не найдено.":"Аудит CHECK: "+string.Join(", ",hits);
        }
        static bool Locate(out Transform house,out Transform stage,out NordicDoorV9 door,out Terrain terrain,out CharacterController player)
        {
            house=null;stage=null;door=null;terrain=null;player=null;
            if(EditorApplication.isPlayingOrWillChangePlaymode){Fail("Выйди из Play Mode.");return false;}
            Scene scene=SceneManager.GetActiveScene();
            if(!scene.IsValid()||!scene.isLoaded){Fail("Открой сцену поселения.");return false;}
            GameObject world=scene.GetRootGameObjects().FirstOrDefault(g=>g.name=="WORLD - Detailed Nordic Village"&&g.activeInHierarchy);
            Transform buildings=world?world.transform.Find("03 - Viking buildings/V5 - Detailed houses"):null;
            house=buildings?buildings.Cast<Transform>().FirstOrDefault(t=>t.name.StartsWith("Longhouse - editable")):null;
            stage=house?house.Find(StageName):null;
            Transform d=stage?stage.Find("02 - Interactive door (E)"):null;door=d?d.GetComponent<NordicDoorV9>():null;
            if(!house||!stage||!stage.gameObject.activeInHierarchy||!door||!door.hinge||!door.hinge.GetComponent<BoxCollider>())
            {Fail("Не найден активный большой дом v9 с дверью.");return false;}
            var controller=scene.GetRootGameObjects().SelectMany(g=>g.GetComponentsInChildren<NordicAdventurerController>(false)).FirstOrDefault(c=>c.isActiveAndEnabled);
            player=controller?controller.GetComponent<CharacterController>():null;terrain=controller&&controller.terrain?controller.terrain:Terrain.activeTerrain;
            if(!terrain||terrain.terrainData==null){Fail("Не найден активный Terrain v6.");return false;}return true;
        }
        static Transform Group(string name,Transform parent)
        {
            var g=new GameObject(name);g.transform.SetParent(parent,false);Undo.RegisterCreatedObjectUndo(g,"Create "+name);return g.transform;
        }
        static void AddBox(Transform parent,string name,Vector3 center,Vector3 size)
        {
            Transform t=Group(name,parent);t.localPosition=center;Undo.AddComponent<BoxCollider>(t.gameObject).size=size;
        }
        static Bounds MeshBounds(Transform root,MeshFilter f){return ConvertBounds(f.sharedMesh.bounds,root.worldToLocalMatrix*f.transform.localToWorldMatrix);}
        static Bounds BoxBounds(Transform root,BoxCollider c)
        {
            if(!c)throw new Exception("Board floor collider missing.");
            return ConvertBounds(new Bounds(c.center,c.size),root.worldToLocalMatrix*c.transform.localToWorldMatrix);
        }
        static Bounds ConvertBounds(Bounds b,Matrix4x4 m)
        {
            Bounds o=new Bounds(m.MultiplyPoint3x4(b.min),Vector3.zero);
            for(int i=0;i<8;i++)o.Encapsulate(m.MultiplyPoint3x4(new Vector3((i&1)==0?b.min.x:b.max.x,(i&2)==0?b.min.y:b.max.y,(i&4)==0?b.min.z:b.max.z)));
            return o;
        }
        static float GroundFootprint(Terrain t,Transform house,float x,float z,float width)
        {
            float result=float.NegativeInfinity;TerrainData d=t.terrainData;
            for(int i=-1;i<=1;i++)
            {
                Vector3 p=t.transform.InverseTransformPoint(house.TransformPoint(new Vector3(x+i*width*.43f,0,z)));
                if(p.x<0||p.z<0||p.x>d.size.x||p.z>d.size.z)throw new Exception("Hall entry outside terrain");
                Vector3 world=t.transform.TransformPoint(new Vector3(p.x,d.GetInterpolatedHeight(p.x/d.size.x,p.z/d.size.z),p.z));
                result=Mathf.Max(result,house.InverseTransformPoint(world).y);
            }
            return result;
        }
        // A single watertight T-shaped mesh. Top faces share exact vertices
        // along the ramp/landing/floor junction; no coplanar overlap or gap.
        static Mesh MakeWalkable(float x0,float x1,float z0,float z1,float left,float right,float outer,float landing,float low,float high,float bottom)
        {
            var v=new List<Vector3>();var tri=new List<int>();var map=new Dictionary<Vector3,int>();
            Func<Vector3,int> idx=p=>{if(map.TryGetValue(p,out int k))return k;k=v.Count;map.Add(p,k);v.Add(p);return k;};
            Action<Vector3,Vector3,Vector3,Vector3> quad=(a,b,c,d)=>{int i=idx(a),j=idx(b),k=idx(c),l=idx(d);tri.Add(i);tri.Add(j);tri.Add(k);tri.Add(i);tri.Add(k);tri.Add(l);};
            Action<float,float,float,float,float,float> panel=(a,b,c,d,yA,yB)=>
            {
                quad(new Vector3(a,yA,c),new Vector3(a,yB,d),new Vector3(b,yB,d),new Vector3(b,yA,c));
                quad(new Vector3(a,bottom,c),new Vector3(b,bottom,c),new Vector3(b,bottom,d),new Vector3(a,bottom,d));
            };
            panel(left,right,outer,landing,low,high);
            panel(left,right,landing,z0,high,high);
            panel(left,right,z0,z1,high,high);
            if(left>x0+.001f)panel(x0,left,z0,z1,high,high);
            if(right<x1-.001f)panel(right,x1,z0,z1,high,high);
            var ring=new List<Vector3>{new Vector3(left,low,outer),new Vector3(left,high,landing),new Vector3(left,high,z0)};
            if(left>x0+.001f){ring.Add(new Vector3(x0,high,z0));ring.Add(new Vector3(x0,high,z1));}
            ring.Add(new Vector3(left,high,z1));ring.Add(new Vector3(right,high,z1));
            if(right<x1-.001f){ring.Add(new Vector3(x1,high,z1));ring.Add(new Vector3(x1,high,z0));}
            ring.Add(new Vector3(right,high,z0));ring.Add(new Vector3(right,high,landing));ring.Add(new Vector3(right,low,outer));
            for(int i=0;i<ring.Count;i++)
            {
                Vector3 a=ring[i],b=ring[(i+1)%ring.Count];
                quad(new Vector3(a.x,bottom,a.z),new Vector3(b.x,bottom,b.z),b,a);
            }
            var uv=v.Select(p=>new Vector2(p.x,p.z+.6f*p.y)).ToList();
            Mesh mesh=new Mesh();mesh.SetVertices(v);mesh.SetUVs(0,uv);mesh.SetTriangles(tri,0);mesh.RecalculateNormals();mesh.RecalculateBounds();mesh.RecalculateTangents();return mesh;
        }
        static void Save(Mesh mesh,string name,List<string> paths)
        {
            if(!AssetDatabase.IsValidFolder(Gen))AssetDatabase.CreateFolder("Assets/NordicInteriorsV9","Generated");
            mesh.name=name;string path=AssetDatabase.GenerateUniqueAssetPath(Gen+"/"+name+".asset");AssetDatabase.CreateAsset(mesh,path);paths.Add(path);
        }
        static void Fail(string text){EditorUtility.DisplayDialog("Hall physics v9.2",text,"OK");}
    }
}
