using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using NordicFireV81;
using Object=UnityEngine.Object;

namespace NordicInteriorsV9
{
    public static class NordicInteriorV9Installer
    {
        const string Root="Assets/NordicInteriorsV9";
        const string Gen=Root+"/Generated";
        const string StageName="V9 - Doors and interiors";
        static readonly string[] Models={"HallTable","Bench","Bed","Chest","Barrel","Shelf","Jug","Bowl","Cup","Basket","ToolRack","Shield","Candle","Hearth","Rug","DoorLeaf"};
        static readonly string[] Shared={"Timber","Trim","Stone","Iron"};
        static readonly string[] Unique={"WoolBlue","WoolRust","Linen","Straw","Leather","Clay","Rug"};
        static Dictionary<string,GameObject> models;
        static Dictionary<string,Material> mats;
        static int meshSerial;
        static Transform currentStage,currentHouse;
        static List<GameObject> originals;
        static List<bool> originalStates;

        [MenuItem("Rune Remake/Interiors v9/Build or activate doors and interiors")]
        public static void Build()
        {
            Transform houses=Locate();
            if(!houses)return;
            Transform[] roots=HouseRoots(houses);
            if(roots.Length!=3){Fail("Ожидались три дома v5: Longhouse и два Hut. Ничего не изменено.");return;}
            int installed=roots.Count(h=>h.Find(StageName)!=null);
            if(installed==roots.Length){Switch(roots,true);return;}
            if(installed!=0){Fail("Найдена частичная установка v9. Операция остановлена, чтобы сохранить изменения.");return;}
            if(!EditorUtility.DisplayDialog("Interiors v9","Добавить три интерьера, расширить дверные проёмы и установить двери?\nСуществующая геометрия сохраняется для отката.","Построить","Отмена"))return;
            try{PrepareAssets();}
            catch(Exception ex){Debug.LogException(ex);Fail("Не удалось подготовить ресурсы. Сцена не изменена.");return;}
            Undo.IncrementCurrentGroup();int undo=Undo.GetCurrentGroup();Undo.SetCurrentGroupName("Build original Nordic interiors v9");
            var createdAssets=new List<string>();
            try
            {
                meshSerial=0;
                Terrain terrain=Terrain.activeTerrain;
                NordicAdventurerController player=Object.FindAnyObjectByType<NordicAdventurerController>();
                if(player&&player.terrain)terrain=player.terrain;
                if(!terrain||terrain.terrainData==null)throw new InvalidOperationException("Active terrain unavailable.");
                for(int i=0;i<roots.Length;i++)BuildHouse(roots[i],i,terrain,player?player.transform:null,createdAssets);
                AssetDatabase.SaveAssets();
                Physics.SyncTransforms();
                EditorSceneManager.MarkSceneDirty(houses.gameObject.scene);
                Undo.CollapseUndoOperations(undo);
                Selection.activeGameObject=roots[0].Find(StageName).gameObject;
                Debug.Log("[Interiors v9] Three distinct houses, three moving doors, widened entry openings. Save the scene.");
                EditorUtility.DisplayDialog("Interiors v9","Три дома готовы. Сохрани сцену Ctrl+S, затем Play. Подойди к двери и нажми E.","OK");
            }
            catch(Exception ex)
            {
                Debug.LogException(ex);Undo.RevertAllDownToGroup(undo);
                foreach(string p in createdAssets)AssetDatabase.DeleteAsset(p);
                Fail("Установка отменена. Проверь Console; исходные дома сохранены.");
            }
            finally{currentStage=null;currentHouse=null;}
        }

        [MenuItem("Rune Remake/Interiors v9/Restore v5 houses")]
        public static void Restore()
        {
            Transform houses=Locate();if(houses)Switch(HouseRoots(houses),false);
        }
        static Transform Locate()
        {
            if(EditorApplication.isPlayingOrWillChangePlaymode){Fail("Выйди из Play Mode.");return null;}
            var scene=SceneManager.GetActiveScene();
            if(!scene.IsValid()||!scene.isLoaded){Fail("Открой сцену поселения.");return null;}
            var world=scene.GetRootGameObjects().FirstOrDefault(g=>g.name=="WORLD - Detailed Nordic Village"&&g.activeInHierarchy);
            Transform houses=world?world.transform.Find("03 - Viking buildings/V5 - Detailed houses"):null;
            if(!houses||!houses.gameObject.activeInHierarchy){Fail("Не найдена активная группа домов v5.");return null;}
            return houses;
        }
        static Transform[] HouseRoots(Transform t)
        {
            return t.Cast<Transform>().Where(h=>h.name.StartsWith("Longhouse - editable")||h.name.StartsWith("Hut ")).OrderBy(h=>h.name.StartsWith("Longhouse")?0:1).ThenBy(h=>h.name).ToArray();
        }
        static void Switch(Transform[] roots,bool active)
        {
            var stages=roots.Select(h=>h.Find(StageName)).ToArray();
            if(stages.Length!=3||stages.Any(t=>!t||!t.GetComponent<NordicHouseInteriorV9>()))
            {Fail("Не найдены три полные группы v9. Ничего не изменено.");return;}
            Undo.IncrementCurrentGroup();int group=Undo.GetCurrentGroup();
            foreach(Transform stage in stages)
            {
                NordicHouseInteriorV9 record=stage.GetComponent<NordicHouseInteriorV9>();
                for(int i=0;i<record.originalPieces.Length;i++)
                {
                    GameObject go=record.originalPieces[i];if(!go)continue;
                    Undo.RecordObject(go,"Toggle original house parts");
                    go.SetActive(!active&&record.originalActive[i]);
                }
                Undo.RecordObject(stage.gameObject,"Toggle v9 interiors");
                stage.gameObject.SetActive(active);
            }
            Undo.CollapseUndoOperations(group);
            EditorSceneManager.MarkSceneDirty(roots[0].gameObject.scene);
        }
        static void PrepareAssets()
        {
            if(!AssetDatabase.IsValidFolder(Gen))AssetDatabase.CreateFolder(Root,"Generated");
            models=new Dictionary<string,GameObject>();
            foreach(string n in Models)
            {
                string modelPath=Root+"/Models/"+n+".fbx";
                ModelImporter importer=AssetImporter.GetAtPath(modelPath) as ModelImporter;
                if(importer!=null&&importer.materialImportMode==ModelImporterMaterialImportMode.None)
                {importer.materialImportMode=ModelImporterMaterialImportMode.ImportStandard;importer.SaveAndReimport();}
                GameObject g=AssetDatabase.LoadAssetAtPath<GameObject>(modelPath);
                if(!g)throw new Exception("Missing model "+n);
                models[n]=g;
            }
            mats=new Dictionary<string,Material>(StringComparer.OrdinalIgnoreCase);
            bool urp=GraphicsSettings.currentRenderPipeline!=null;
            Shader shader=Shader.Find(urp?"Universal Render Pipeline/Lit":"Standard");
            if(!shader)throw new Exception("Supported Lit shader unavailable.");
            foreach(string n in Shared)
            {
                string path="Assets/NordicArchitectureV5/Materials/"+n+".mat";
                Material mat=AssetDatabase.LoadAssetAtPath<Material>(path);
                if(!mat)mat=Surface(n,"Assets/NordicArchitectureV5/Textures",shader);
                mats[n]=mat;
            }
            foreach(string n in Unique)mats[n]=Surface(n,Root+"/Textures",shader);
            mats["Floor"]=Tint("Floor",mats["Timber"],new Color(.72f,.63f,.54f));
            mats["Beam"]=Tint("Beam",mats["Trim"],new Color(.83f,.76f,.68f));
        }
        static Material Surface(string n,string folder,Shader shader)
        {
            string path=Gen+"/"+n+".mat";Material m=AssetDatabase.LoadAssetAtPath<Material>(path);
            if(!m){m=new Material(shader);m.name=n;AssetDatabase.CreateAsset(m,path);}
            Texture2D a=Texture(folder+"/"+n+"_Albedo.png",false);
            Texture2D normal=Texture(folder+"/"+n+"_Normal.png",true);
            if(m.HasProperty("_MainTex"))m.SetTexture("_MainTex",a);
            if(m.HasProperty("_BaseMap"))m.SetTexture("_BaseMap",a);
            if(m.HasProperty("_BumpMap"))m.SetTexture("_BumpMap",normal);
            m.EnableKeyword("_NORMALMAP");
            if(m.HasProperty("_BumpScale"))m.SetFloat("_BumpScale",.67f);
            if(m.HasProperty("_Metallic"))m.SetFloat("_Metallic",n=="Iron"?.6f:0f);
            if(m.HasProperty("_Smoothness"))m.SetFloat("_Smoothness",n=="Iron"?.32f:.17f);
            if(m.HasProperty("_Glossiness"))m.SetFloat("_Glossiness",n=="Iron"?.32f:.17f);
            EditorUtility.SetDirty(m);return m;
        }
        static Texture2D Texture(string path,bool normal)
        {
            TextureImporter ti=AssetImporter.GetAtPath(path) as TextureImporter;
            if(!ti)throw new Exception("Missing texture "+path);
            if(normal&&ti.textureType!=TextureImporterType.NormalMap){ti.textureType=TextureImporterType.NormalMap;ti.SaveAndReimport();}
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }
        static Material Tint(string key,Material source,Color c)
        {
            string path=Gen+"/"+key+".mat";Material m=AssetDatabase.LoadAssetAtPath<Material>(path);
            if(!m){m=new Material(source);m.name=key;AssetDatabase.CreateAsset(m,path);}
            if(m.HasProperty("_Color"))m.SetColor("_Color",c);
            if(m.HasProperty("_BaseColor"))m.SetColor("_BaseColor",c);
            EditorUtility.SetDirty(m);return m;
        }

        static void BuildHouse(Transform house,int index,Terrain terrain,Transform player,List<string> assets)
        {
            Transform geom=house.Find("Geometry - FBX");
            if(!geom)throw new Exception("Missing v5 geometry in "+house.name);
            MeshFilter[] filters=geom.GetComponentsInChildren<MeshFilter>(false);
            MeshFilter deck=filters.FirstOrDefault(f=>f.name.StartsWith("FLOOR_Timber deck"));
            MeshFilter oldDoor=filters.FirstOrDefault(f=>f.name.StartsWith("DOOR_Closed leaf"));
            MeshFilter left=filters.FirstOrDefault(f=>f.name.StartsWith("WALL_Front left"));
            MeshFilter side=filters.FirstOrDefault(f=>f.name.StartsWith("WALL_Side A"));
            if(!deck||!oldDoor||!left||!side)throw new Exception("Unexpected v5 mesh names: "+house.name);
            Bounds floor=Bounds(house,deck),door=Bounds(house,oldDoor),wall=Bounds(house,left);
            float floorY=floor.max.y;
            float width=floor.size.x+.13f,depth=floor.size.z+.13f;
            float front=floor.center.z-depth*.5f;
            bool hall=index==0;
            if(door.center.z>floor.center.z||width<3.4f||depth<2.8f||floorY<.1f||floorY>1.0f)
                throw new Exception("Unexpected house size/orientation: "+house.name+" "+floor);
            float cx=door.center.x;
            float opening=Mathf.Max(1.14f,door.size.x+.045f);
            float openingHeight=2.12f,top=floorY+openingHeight+.035f;
            currentHouse=house;currentStage=Group(StageName,house);
            originals=new List<GameObject>();originalStates=new List<bool>();
            Transform cutGroup=Group("01 - Entrance cut and structure",currentStage);
            // Keep original v5 pieces, turn off only those the new door supersedes.
            foreach(MeshFilter f in filters)
            {
                string n=f.name;
                Bounds b=Bounds(house,f);
                bool oldLeaf=n.StartsWith("DOOR_")||n.StartsWith("Door plank")||n.StartsWith("Door jamb")||
                    n.StartsWith("Door header")||n.StartsWith("Forged hinge strap")||n.StartsWith("Iron rivet")||
                    n.StartsWith("Door handle")||n.StartsWith("FLOOR_Entry step");
                if(oldLeaf&&b.center.z<floor.center.z){Hide(f.gameObject);continue;}
                bool frontPiece=b.center.z<front+.38f&&(n.StartsWith("WALL_Front")||n.StartsWith("WALL_Door lintel")||
                    n.StartsWith("Board Front")||n.StartsWith("Board Door lintel")||n.StartsWith("Front rear tie beam")||
                    n.StartsWith("Gable board")||n.StartsWith("Gable center post")||n.StartsWith("Gable diagonal brace"));
                if(frontPiece&&b.max.x>cx-opening*.5f+.0001f&&b.min.x<cx+opening*.5f-.0001f&&
                    b.max.y>floorY-.095f&&b.min.y<top)
                {
                    Mesh mesh=ClipEntrance(f,house,cx-opening*.5f,cx+opening*.5f,floorY-.095f,top);
                    if(mesh!=null)
                    {
                        mesh.name="Trimmed "+n;SaveMesh(mesh,index,assets);
                        Transform m=Group(mesh.name,cutGroup);
                        Undo.AddComponent<MeshFilter>(m.gameObject).sharedMesh=mesh;
                        MeshRenderer r=Undo.AddComponent<MeshRenderer>(m.gameObject);
                        MeshRenderer old=f.GetComponent<MeshRenderer>();
                        r.sharedMaterials=old.sharedMaterials;r.shadowCastingMode=old.shadowCastingMode;r.receiveShadows=old.receiveShadows;
                        if(f.GetComponent<Collider>()!=null)Undo.AddComponent<MeshCollider>(m.gameObject).sharedMesh=mesh;
                    }
                    Hide(f.gameObject);
                }
            }
            // New jambs are placed OUTSIDE the cleared width.
            Transform frame=Group("Door frame and entrance steps",cutGroup);
            float plane=front-.16f;
            for(int s=-1;s<=1;s+=2)
                Box(frame,"Heavy door jamb",new Vector3(cx+s*(opening*.5f+.075f),floorY+openingHeight*.5f,plane),
                    new Vector3(.15f,openingHeight+.07f,.25f),"Beam",true);
            Box(frame,"Carved lintel",new Vector3(cx,top+.065f,plane),new Vector3(opening+.30f,.18f,.27f),"Beam",true);
            // Door leaf has a hinge pivot on one side, not at its geometric center.
            Transform d=Group("02 - Interactive door (E)",currentStage);
            d.localPosition=new Vector3(cx,floorY+.015f,plane-.02f);
            Transform hinge=Group("Left hinge",d);
            hinge.localPosition=new Vector3(-opening*.5f+.025f,0,0);
            float leafWidth=opening-.055f,leafHeight=openingHeight-.035f;
            Transform leaf=Prop("DoorLeaf",hinge,new Vector3(leafWidth*.5f,0,0),0,new Vector3(leafWidth,leafHeight/2,1),false);
            BoxCollider blocker=Undo.AddComponent<BoxCollider>(hinge.gameObject);
            blocker.center=new Vector3(leafWidth*.5f,leafHeight*.5f,0);
            blocker.size=new Vector3(leafWidth,leafHeight,.13f);
            NordicDoorV9 logic=Undo.AddComponent<NordicDoorV9>(d.gameObject);
            logic.hinge=hinge;logic.width=leafWidth;logic.height=leafHeight;logic.player=player;
            // Two or three shallow solid steps bridge the existing terrain to deck.
            float low=TerrainHeight(terrain,house.TransformPoint(new Vector3(cx,0,front-.88f)),house);
            float rise=floorY-low;
            if(rise<-.15f||rise>1.15f)throw new Exception("Door approach terrain outside step range: "+house.name);
            int count=Mathf.Clamp(Mathf.CeilToInt(Mathf.Max(.01f,rise)/.24f),1,5);
            float run=.30f;
            for(int j=0;j<count;j++)
            {
                float h=Mathf.Lerp(low,floorY,(j+1f)/count);
                float z=front-(count-j-.5f)*run;
                float bottom=Mathf.Min(low-.06f,h-.12f);
                Box(frame,"Stone entrance step "+(j+1),new Vector3(cx,(h+bottom)*.5f,z),
                    new Vector3(opening+.16f,h-bottom,run+.025f),"Stone",true);
            }

            Transform structGroup=Group("03 - Floor and exposed rafters",currentStage);
            // Thin visible boards atop original deck, with ONE flat top collider.
            int boards=Mathf.CeilToInt((width-.22f)/.28f);
            float boardW=(width-.22f)/boards;
            for(int i=0;i<boards;i++)
            {
                float x=floor.center.x-(width-.22f)*.5f+(i+.5f)*boardW;
                Box(structGroup,"Floor board "+(i+1),new Vector3(x,floorY+.012f,floor.center.z),
                    new Vector3(boardW-.006f,.024f,depth-.20f),i%5==0?"Timber":"Floor",false);
            }
            Transform floorCollision=Group("Board floor collision",structGroup);
            floorCollision.localPosition=new Vector3(floor.center.x,floorY+.012f,floor.center.z);
            BoxCollider fc=Undo.AddComponent<BoxCollider>(floorCollision.gameObject);fc.size=new Vector3(width-.22f,.024f,depth-.20f);
            float baseY=floorY+.024f;
            float eave=wall.max.y;
            float pitch=hall?.68f:.72f;
            float inner=width*.5f-.22f;
            // Frame the existing roof, preserving a clear head-height under the cross ties.
            int bays=hall?3:2;
            for(int i=0;i<bays;i++)
            {
                float z=floor.center.z+(i-(bays-1)*.5f)*(depth-.65f)/bays;
                float yR=eave+pitch*(width*.5f)-.13f;
                for(int sign=-1;sign<=1;sign+=2)
                {
                    Vector3 a=new Vector3(sign*inner,eave+.07f,z),b=new Vector3(0,yR,z);
                    Beam(structGroup,"Exposed roof rafter",a,b,.12f,.15f);
                    Box(structGroup,"Wall stud",new Vector3(sign*(inner+.035f),(baseY+eave)*.5f,z),
                        new Vector3(.12f,eave-baseY,.14f),"Beam",false);
                }
                float tieY=Mathf.Max(baseY+2.13f,eave+.23f);
                float tieHalf=Mathf.Clamp((yR-tieY)/pitch,.30f,inner-.05f);
                if(yR>tieY+.05f)Box(structGroup,"High cross tie",new Vector3(0,tieY,z),
                    new Vector3(tieHalf*2,.13f,.14f),"Beam",false);
            }
            // Longitudinal beams are tucked against walls, not in the walking lane.
            for(int s=-1;s<=1;s+=2)
                Box(structGroup,"Interior wall beam",new Vector3(s*(inner+.025f),eave-.10f,floor.center.z),new Vector3(.14f,.15f,depth-.4f),"Beam",false);
            // Optional roof collision for the third-person camera; use non-rendering meshes.
            foreach(MeshFilter f in filters.Where(f=>f.name.StartsWith("Roof deck")&&f.GetComponent<Collider>()==null))
            {
                Mesh roof=CopyHouseMesh(f,house);
                roof.name="Roof camera collision";SaveMesh(roof,index,assets);
                Transform t=Group("Roof camera collision",structGroup);
                Undo.AddComponent<MeshCollider>(t.gameObject).sharedMesh=roof;
            }

            Transform decor=Group("04 - Furnishings - editable",currentStage);
            Transform lighting=Group("05 - Warm interior lights",currentStage);
            if(hall)Hall(decor,lighting,baseY,width,depth);
            else if(index==1)Home(decor,lighting,baseY,width,depth);
            else Workshop(decor,lighting,baseY,width,depth);
            NordicHouseInteriorV9 record=Undo.AddComponent<NordicHouseInteriorV9>(currentStage.gameObject);
            record.originalPieces=originals.ToArray();record.originalActive=originalStates.ToArray();
            Debug.Log("[Interiors v9] "+house.name+": opening "+opening.ToString("F2")+" x "+openingHeight.ToString("F2")+" m; "+count+" approach steps.");
        }

        static void Hall(Transform p,Transform lights,float y,float w,float d)
        {
            Prop("HallTable",p,new Vector3(1.65f,y,.48f),90,Vector3.one,true);
            Prop("Bench",p,new Vector3(.95f,y,.48f),90,Vector3.one,true);
            Prop("Bench",p,new Vector3(2.35f,y,.48f),90,Vector3.one,true);
            Prop("Jug",p,new Vector3(1.65f,y+.80f,.98f),25,Vector3.one,false);
            Prop("Bowl",p,new Vector3(1.65f,y+.80f,.35f),0,Vector3.one,false);
            Prop("Cup",p,new Vector3(1.65f,y+.80f,-.05f),0,Vector3.one,false);
            Prop("Candle",p,new Vector3(1.65f,y+.80f,.62f),0,Vector3.one,false);
            Fire(lights,new Vector3(1.65f,y+1.00f,.62f),.065f,.16f,1.3f,.65f);
            Prop("Hearth",p,new Vector3(-1.75f,y,.35f),0,Vector3.one,true);
            Transform logs=Group("Hearth logs and coals",p);
            logs.localPosition=new Vector3(-1.75f,y+.06f,.35f);
            OldFireModel(logs,"EmberBed",Vector3.zero,0,new Vector3(.8f,.8f,.8f));
            OldFireModel(logs,"CampfireLog_A",new Vector3(0,.09f,0),20,new Vector3(.82f,.82f,.82f));
            OldFireModel(logs,"CampfireLog_B",new Vector3(0,.14f,.04f),-75,new Vector3(.82f,.82f,.82f));
            Fire(lights,new Vector3(-1.75f,y+.20f,.35f),.42f,.72f,5.1f,2.0f);
            Prop("Rug",p,new Vector3(0,y,-.82f),0,new Vector3(.90f,1,.80f),false);
            Prop("Chest",p,new Vector3(-2.52f,y,1.78f),0,Vector3.one,true);
            Prop("Barrel",p,new Vector3(-2.82f,y,-1.25f),0,Vector3.one,true);
            Prop("Basket",p,new Vector3(-2.65f,y,1.15f),0,Vector3.one,false);
            Prop("Shelf",p,new Vector3(1.58f,y,2.10f),0,Vector3.one,true);
            Prop("Jug",p,new Vector3(1.28f,y+1.18f,2.10f),10,.74f*Vector3.one,false);
            Prop("Bowl",p,new Vector3(1.78f,y+.705f,2.10f),0,.78f*Vector3.one,false);
            Prop("Cup",p,new Vector3(1.95f,y+1.18f,2.10f),0,Vector3.one,false);
            Prop("Shield",p,new Vector3(-1.48f,y+1.0f,2.37f),0,Vector3.one,false);
            Prop("Shield",p,new Vector3(-2.18f,y+.85f,2.36f),0,.92f*Vector3.one,false);
            FillLight(lights,new Vector3(1.9f,y+2.10f,1.1f),3.7f,.75f,new Color(1,.70f,.43f));
        }
        static void Home(Transform p,Transform lights,float y,float w,float d)
        {
            Prop("Bed",p,new Vector3(-1.19f,y,.47f),0,.95f*Vector3.one,true);
            Prop("Chest",p,new Vector3(1.18f,y,1.13f),0,Vector3.one,true);
            Prop("Rug",p,new Vector3(.03f,y,.36f),0,new Vector3(.74f,1,.67f),false);
            Prop("HallTable",p,new Vector3(1.25f,y,-.18f),90,new Vector3(.62f,1,.76f),true);
            Prop("Bench",p,new Vector3(.79f,y,-.10f),90,new Vector3(.53f,1,.8f),true);
            Prop("Candle",p,new Vector3(1.25f,y+.80f,-.02f),0,Vector3.one,false);
            Fire(lights,new Vector3(1.25f,y+1.00f,-.02f),.065f,.15f,3.3f,1.3f);
            Prop("Cup",p,new Vector3(1.25f,y+.80f,.20f),0,Vector3.one,false);
            Prop("Bowl",p,new Vector3(1.25f,y+.80f,-.35f),0,.83f*Vector3.one,false);
            Prop("Basket",p,new Vector3(-1.48f,y,-.78f),0,.83f*Vector3.one,false);
            Prop("Shelf",p,new Vector3(.40f,y,1.37f),0,new Vector3(.76f,.88f,.85f),true);
            Prop("Jug",p,new Vector3(.52f,y+1.18f*.88f,1.37f),0,.76f*Vector3.one,false);
            FillLight(lights,new Vector3(-.75f,y+1.9f,.65f),3.5f,.81f,new Color(1,.72f,.48f));
        }
        static void Workshop(Transform p,Transform lights,float y,float w,float d)
        {
            Prop("HallTable",p,new Vector3(.48f,y,1.03f),0,new Vector3(.83f,1,.85f),true);
            Prop("ToolRack",p,new Vector3(-1.40f,y,.95f),90,.87f*Vector3.one,true);
            Prop("Barrel",p,new Vector3(1.48f,y,-.14f),0,.94f*Vector3.one,true);
            Prop("Barrel",p,new Vector3(1.45f,y,-.91f),0,.86f*Vector3.one,true);
            Prop("Chest",p,new Vector3(-1.40f,y,-.35f),90,Vector3.one*.93f,true);
            Prop("Basket",p,new Vector3(-1.36f,y,-1.08f),0,.8f*Vector3.one,false);
            Prop("Jug",p,new Vector3(.1f,y+.80f,1.15f),0,.85f*Vector3.one,false);
            Prop("Bowl",p,new Vector3(.65f,y+.80f,1.15f),0,.84f*Vector3.one,false);
            Prop("Candle",p,new Vector3(.91f,y+.80f,1.15f),0,Vector3.one,false);
            Fire(lights,new Vector3(.91f,y+1.0f,1.15f),.065f,.16f,3.2f,1.15f);
            Prop("Rug",p,new Vector3(.10f,y,.0f),0,new Vector3(.7f,1,.63f),false);
            FillLight(lights,new Vector3(-.6f,y+1.95f,.55f),3.6f,.70f,new Color(1,.65f,.39f));
        }

        static Transform Group(string name,Transform parent)
        {
            GameObject g=new GameObject(name);g.transform.SetParent(parent,false);Undo.RegisterCreatedObjectUndo(g,"Create "+name);return g.transform;
        }
        static Transform Box(Transform parent,string name,Vector3 pos,Vector3 size,string mat,bool collider)
        {
            GameObject g=GameObject.CreatePrimitive(PrimitiveType.Cube);g.name=name;
            Undo.RegisterCreatedObjectUndo(g,"Create "+name);
            g.transform.SetParent(parent,false);g.transform.localPosition=pos;g.transform.localScale=size;
            g.GetComponent<MeshRenderer>().sharedMaterial=mats[mat];
            if(!collider)Undo.DestroyObjectImmediate(g.GetComponent<BoxCollider>());
            return g.transform;
        }
        static void Beam(Transform parent,string name,Vector3 a,Vector3 b,float w,float d)
        {
            Vector3 delta=b-a;
            Transform t=Box(parent,name,(a+b)*.5f,new Vector3(w,d,delta.magnitude),"Beam",false);
            t.localRotation=Quaternion.FromToRotation(Vector3.forward,delta.normalized);
        }
        static Transform Prop(string name,Transform parent,Vector3 position,float yaw,Vector3 scale,bool solid)
        {
            Transform pivot=Group(name,parent);
            pivot.localPosition=position;pivot.localRotation=Quaternion.Euler(0,yaw,0);pivot.localScale=scale;
            GameObject g=(GameObject)PrefabUtility.InstantiatePrefab(models[name],pivot);
            if(!g)throw new Exception("Prefab instantiate failed "+name);
            Undo.RegisterCreatedObjectUndo(g,"Import "+name);
            // Preserve the FBX importer rotation, including its up-axis conversion.
            g.transform.localPosition=Vector3.zero;
            MeshFilter[] fs=g.GetComponentsInChildren<MeshFilter>(true);
            if(fs.Length==0)throw new Exception("Missing geometry "+name);
            foreach(MeshRenderer r in g.GetComponentsInChildren<MeshRenderer>(true))
            {
                var slots=r.sharedMaterials;
                for(int i=0;i<slots.Length;i++)
                {
                    string source=slots[i]?slots[i].name:"";
                    string key=Shared.Concat(Unique).FirstOrDefault(s=>source.StartsWith(s,StringComparison.OrdinalIgnoreCase));
                    if(key==null)throw new Exception("Unexpected material slot in "+name+": "+source);
                    slots[i]=mats[key];
                }
                r.sharedMaterials=slots;
            }
            Bounds bounds=Bounds(pivot,fs[0]);foreach(var f in fs)bounds.Encapsulate(Bounds(pivot,f));
            if(bounds.size.magnitude<.01f||bounds.size.magnitude>4f)throw new Exception("Unexpected prop size "+name+": "+bounds);
            if(name=="DoorLeaf"&&(bounds.size.y<1.80f||bounds.size.y>2.15f))throw new Exception("Door FBX axis/scale incorrect: "+bounds);
            g.transform.localPosition-=Vector3.up*bounds.min.y;
            bounds.center-=Vector3.up*bounds.min.y;
            if(solid)
            {
                BoxCollider c=Undo.AddComponent<BoxCollider>(pivot.gameObject);
                c.center=bounds.center;c.size=bounds.size;
            }
            return pivot;
        }
        static void OldFireModel(Transform parent,string name,Vector3 pos,float yaw,Vector3 scale)
        {
            GameObject asset=AssetDatabase.LoadAssetAtPath<GameObject>("Assets/NordicFireV81/Models/"+name+".fbx");
            if(!asset)return;
            Transform pivot=Group(name,parent);pivot.localPosition=pos;pivot.localRotation=Quaternion.Euler(0,yaw,0);pivot.localScale=scale;
            GameObject g=(GameObject)PrefabUtility.InstantiatePrefab(asset,pivot);
            Undo.RegisterCreatedObjectUndo(g,"Import interior firewood");
            g.transform.localPosition=Vector3.zero;
            foreach(MeshRenderer r in g.GetComponentsInChildren<MeshRenderer>())
            {
                Material[] slots=r.sharedMaterials;
                for(int i=0;i<slots.Length;i++)
                {
                    string k=slots[i]?slots[i].name:"";
                    string match=new[]{"Bark","Charcoal","CutEnd","Ember","Iron"}.FirstOrDefault(n=>k.StartsWith(n,StringComparison.OrdinalIgnoreCase));
                    Material material=match==null?null:AssetDatabase.LoadAssetAtPath<Material>("Assets/NordicFireV81/Generated/"+match+".mat");
                    slots[i]=material?material:mats["Timber"];
                }
                r.sharedMaterials=slots;
            }
        }
        static Light FillLight(Transform parent,Vector3 pos,float range,float intensity,Color color)
        {
            Transform t=Group("Warm point light",parent);t.localPosition=pos;
            Light l=Undo.AddComponent<Light>(t.gameObject);l.type=LightType.Point;l.range=range;l.intensity=intensity;l.color=color;l.shadows=LightShadows.None;return l;
        }
        static void Fire(Transform parent,Vector3 pos,float width,float height,float range,float intensity)
        {
            Transform source=Group("Animated flame and light",parent);source.localPosition=pos;
            Light light=FillLight(source,new Vector3(0,height*.45f,0),range,intensity,new Color(1,.47f,.16f));
            var mat=AssetDatabase.LoadAssetAtPath<Material>("Assets/NordicFireV81/Generated/Flame.mat");
            Mesh mesh=AssetDatabase.LoadAssetAtPath<Mesh>("Assets/NordicFireV81/Generated/Double sided flame quad.asset");
            Texture2D[] frames=Enumerable.Range(0,24).Select(i=>AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/NordicFireV81/Textures/Flames/Flame_"+i.ToString("00")+".png")).ToArray();
            if(!mat||!mesh||frames.Any(f=>!f))
            {
                NordicInteriorLightV9 flicker=Undo.AddComponent<NordicInteriorLightV9>(source.gameObject);flicker.source=light;return;
            }
            NordicFireEffect fx=Undo.AddComponent<NordicFireEffect>(source.gameObject);
            fx.fireLight=light;fx.flameFrames=frames;fx.flameSheets=new MeshRenderer[width>.2f?3:2];fx.sparks=new MeshRenderer[0];
            for(int i=0;i<fx.flameSheets.Length;i++)
            {
                Transform t=Group("Flame card "+(i+1),source);t.localPosition=new Vector3((i-1)*width*.04f,0,0);t.localScale=new Vector3(width,height*(1-i*.07f),1);t.localRotation=Quaternion.Euler(0,60*i,0);
                Undo.AddComponent<MeshFilter>(t.gameObject).sharedMesh=mesh;
                MeshRenderer r=Undo.AddComponent<MeshRenderer>(t.gameObject);r.sharedMaterial=mat;r.shadowCastingMode=ShadowCastingMode.Off;r.receiveShadows=false;fx.flameSheets[i]=r;
            }
        }

        static Bounds Bounds(Transform root,MeshFilter f)
        {
            Bounds b=f.sharedMesh.bounds;
            Matrix4x4 m=root.worldToLocalMatrix*f.transform.localToWorldMatrix;
            Bounds result=new Bounds(m.MultiplyPoint3x4(b.min),Vector3.zero);
            for(int i=0;i<8;i++)result.Encapsulate(m.MultiplyPoint3x4(new Vector3((i&1)==0?b.min.x:b.max.x,(i&2)==0?b.min.y:b.max.y,(i&4)==0?b.min.z:b.max.z)));
            return result;
        }
        static float TerrainHeight(Terrain t,Vector3 world,Transform house)
        {
            Vector3 local=t.transform.InverseTransformPoint(world);TerrainData data=t.terrainData;
            if(local.x<0||local.z<0||local.x>data.size.x||local.z>data.size.z)throw new Exception("House outside terrain.");
            Vector3 ground=t.transform.TransformPoint(new Vector3(local.x,data.GetInterpolatedHeight(local.x/data.size.x,local.z/data.size.z),local.z));
            return house.InverseTransformPoint(ground).y;
        }
        static void Hide(GameObject g)
        {
            if(originals.Contains(g))return;
            originals.Add(g);originalStates.Add(g.activeSelf);
            Undo.RecordObject(g,"Archive original v5 geometry");g.SetActive(false);
        }
        // Clip one mesh in house-local coordinates, keeping all triangle fragments OUTSIDE
        // the rectangular door hole. UV, normals and original material/submesh slots survive.
        struct P
        {
            public Vector3 v,n;public Vector2 uv;
            public P(Vector3 v,Vector3 n,Vector2 uv){this.v=v;this.n=n;this.uv=uv;}
            public static P Lerp(P a,P b,float t){return new P(Vector3.Lerp(a.v,b.v,t),Vector3.Lerp(a.n,b.n,t).normalized,Vector2.Lerp(a.uv,b.uv,t));}
        }
        static float Dist(P a,int plane,float xmin,float xmax,float ymin,float ymax)
        {switch(plane){case 0:return a.v.x-xmin;case 1:return xmax-a.v.x;case 2:return a.v.y-ymin;default:return ymax-a.v.y;}}
        static void Split(List<P> p,int plane,float xmin,float xmax,float ymin,float ymax,out List<P> inside,out List<P> outside)
        {
            inside=new List<P>();outside=new List<P>();
            if(p.Count==0)return;
            P a=p[p.Count-1];float da=Dist(a,plane,xmin,xmax,ymin,ymax);
            foreach(P b in p)
            {
                float db=Dist(b,plane,xmin,xmax,ymin,ymax);
                bool ia=da>=0,ib=db>=0;
                if(ia!=ib)
                {
                    P c=P.Lerp(a,b,da/(da-db));inside.Add(c);outside.Add(c);
                }
                if(ib)inside.Add(b);else outside.Add(b);
                a=b;da=db;
            }
        }
        static void AddPoly(List<P> p,List<Vector3> v,List<Vector3> n,List<Vector2> uv,List<int> tri)
        {
            if(p.Count<3)return;
            int start=v.Count;foreach(P a in p){v.Add(a.v);n.Add(a.n);uv.Add(a.uv);}
            for(int i=1;i<p.Count-1;i++)
            {
                if(Vector3.Cross(p[i].v-p[0].v,p[i+1].v-p[0].v).sqrMagnitude<1e-12f)continue;
                tri.Add(start);tri.Add(start+i);tri.Add(start+i+1);
            }
        }
        static Mesh ClipEntrance(MeshFilter filter,Transform house,float xmin,float xmax,float ymin,float ymax)
        {
            Mesh src=filter.sharedMesh;Vector3[] vertices=src.vertices,normals=src.normals;Vector2[] tex=src.uv;
            Matrix4x4 m=house.worldToLocalMatrix*filter.transform.localToWorldMatrix,nm=m.inverse.transpose;
            var v=new List<Vector3>();var n=new List<Vector3>();var uv=new List<Vector2>();var all=new List<int>[src.subMeshCount];
            for(int s=0;s<src.subMeshCount;s++)
            {
                all[s]=new List<int>();int[] ix=src.GetTriangles(s);
                for(int i=0;i<ix.Length;i+=3)
                {
                    var p=new List<P>(3);
                    Vector3 normal=Vector3.Cross(vertices[ix[i+1]]-vertices[ix[i]],vertices[ix[i+2]]-vertices[ix[i]]).normalized;
                    for(int j=0;j<3;j++)
                    {
                        int k=ix[i+j];p.Add(new P(m.MultiplyPoint3x4(vertices[k]),nm.MultiplyVector(normals.Length==vertices.Length?normals[k]:normal).normalized,tex.Length==vertices.Length?tex[k]:Vector2.zero));
                    }
                    for(int plane=0;plane<4&&p.Count>=3;plane++)
                    {
                        Split(p,plane,xmin,xmax,ymin,ymax,out List<P> inside,out List<P> outside);
                        AddPoly(outside,v,n,uv,all[s]);p=inside;
                    }
                }
            }
            if(all.Sum(x=>x.Count)==0)return null;
            var mesh=new Mesh();if(v.Count>65535)mesh.indexFormat=IndexFormat.UInt32;
            mesh.SetVertices(v);mesh.SetNormals(n);mesh.SetUVs(0,uv);mesh.subMeshCount=all.Length;
            for(int i=0;i<all.Length;i++)
            {
                if(m.determinant<0f)for(int k=0;k<all[i].Count;k+=3){int temp=all[i][k+1];all[i][k+1]=all[i][k+2];all[i][k+2]=temp;}
                mesh.SetTriangles(all[i],i);
            }
            mesh.RecalculateBounds();mesh.RecalculateTangents();return mesh;
        }
        static Mesh CopyHouseMesh(MeshFilter f,Transform house)
        {
            Mesh src=f.sharedMesh;Matrix4x4 m=house.worldToLocalMatrix*f.transform.localToWorldMatrix;
            Vector3[] v=src.vertices;for(int i=0;i<v.Length;i++)v[i]=m.MultiplyPoint3x4(v[i]);
            Mesh mesh=new Mesh();if(v.Length>65535)mesh.indexFormat=IndexFormat.UInt32;
            mesh.vertices=v;int[] tri=src.triangles;
            if(m.determinant<0f)for(int i=0;i<tri.Length;i+=3){int temp=tri[i+1];tri[i+1]=tri[i+2];tri[i+2]=temp;}
            mesh.triangles=tri;mesh.RecalculateBounds();return mesh;
        }
        static void SaveMesh(Mesh mesh,int index,List<string> paths)
        {
            string path=AssetDatabase.GenerateUniqueAssetPath(Gen+"/House"+index+"_Mesh_"+(++meshSerial).ToString("000")+".asset");
            AssetDatabase.CreateAsset(mesh,path);paths.Add(path);
        }
        static void Fail(string message){EditorUtility.DisplayDialog("Interiors v9",message,"OK");}
    }
}
