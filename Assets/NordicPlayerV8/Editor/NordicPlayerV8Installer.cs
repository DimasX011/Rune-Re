using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using Object=UnityEngine.Object;

public static class NordicPlayerV8Installer
{
    const string AssetsRoot="Assets/NordicPlayerV8";
    const string Generated=AssetsRoot+"/Generated";
    const string PlayerName="PLAYER - Nordic Adventurer v8";
    const string GroundGroup="V8 - Verified ground collision";
    const string WorldName="WORLD - Detailed Nordic Village";
    static readonly string[] Surfaces={"Wool","Linen","Trousers","Leather","DarkLeather","Iron","Brass","Skin","Hair","Beard","Wood","Paint","EyeWhite","Iris","Pupil","Lips","Shadow"};

    [MenuItem("Rune Remake/Player v8/Repair ground only")]
    public static void RepairOnly()
    {
        Transform world;Terrain t;
        if(!Locate(out world,out t))return;
        try
        {
            bool verified=BuildGround(t);
            EditorUtility.DisplayDialog("Player v8",verified
                ?"Созданы независимые MeshCollider и успешно пройдена проверка лучами. Сохрани сцену (Ctrl+S)."
                :"MeshCollider создан, но редактор не смог подтвердить столкновение лучами. Проверь Physics / Terrain Physics. Новый контроллер всё равно имеет защиту по высотам.","OK");
        }
        catch(Exception ex){Debug.LogException(ex);Fail("Коллизия не создана. Проверь Console и встроенные Physics / Terrain Physics.");}
    }

    [MenuItem("Rune Remake/Player v8/Install character and repair ground")]
    public static void Install()
    {
        Transform world;Terrain terrain;
        if(!Locate(out world,out terrain))return;
        GameObject old=FindLegacyPlayer(),existing=FindRoot(PlayerName);
        Camera cam=FindCamera();
        if(old==null){Fail("Старый PLAYER не найден. Ничего не заменено.");return;}
        if(cam==null){Fail("Main Camera не найдена. Ничего не заменено.");return;}
        bool groundOK=false;
        try{groundOK=BuildGround(terrain);}
        catch(Exception ex)
        {
            Debug.LogException(ex);
            Debug.LogWarning("Player v8: Physical ground repair failed; the new controller will use its terrain-height rescue.");
        }
        if(existing!=null)
        {
            NordicAdventurerController ready=existing.GetComponent<NordicAdventurerController>();
            if(ready==null){Fail("Есть одноимённый объект без нового контроллера. Проверь Hierarchy.");return;}
            Undo.RecordObjects(new Object[]{old,existing},"Switch v8 player");
            old.SetActive(false);existing.SetActive(true);
            Selection.activeGameObject=existing;
            EditorSceneManager.MarkSceneDirty(existing.scene);
            return;
        }

        GameObject model;
        Dictionary<string,Material> mats;
        try
        {
            string fbx=AssetsRoot+"/Models/Nordic_Adventurer.fbx";
            ModelImporter mi=AssetImporter.GetAtPath(fbx) as ModelImporter;
            if(mi==null)throw new InvalidOperationException("FBX not found.");
            if(mi.optimizeGameObjects||mi.importAnimation||mi.animationType!=ModelImporterAnimationType.Generic)
            {
                mi.optimizeGameObjects=false;
                mi.importAnimation=false;
                mi.animationType=ModelImporterAnimationType.Generic;
                mi.SaveAndReimport();
            }
            model=AssetDatabase.LoadAssetAtPath<GameObject>(fbx);
            if(model==null||model.GetComponentsInChildren<SkinnedMeshRenderer>(true).Length==0)
                throw new InvalidOperationException("Skinned mesh not found in FBX.");
            mats=PrepareMaterials();
        }
        catch(Exception ex){Debug.LogException(ex);Fail("Не удалось подготовить модель или материалы. Капсула сохранена.");return;}
        Undo.IncrementCurrentGroup();int undo=Undo.GetCurrentGroup();
        Undo.SetCurrentGroupName("Install original Nordic adventurer v8");
        try
        {
            Vector3 spawn=world.TransformPoint(new Vector3(0,0,-1.5f));
            TerrainData data=terrain.terrainData;
            Vector3 local=terrain.transform.InverseTransformPoint(spawn);
            float h=data.GetInterpolatedHeight(Mathf.Clamp01(local.x/data.size.x),Mathf.Clamp01(local.z/data.size.z));
            spawn=terrain.transform.TransformPoint(new Vector3(local.x,h+.075f,local.z));
            var player=new GameObject(PlayerName);
            player.transform.SetPositionAndRotation(spawn,Quaternion.identity);
            player.layer=0;
            Undo.RegisterCreatedObjectUndo(player,"Create player");
            CharacterController cc=Undo.AddComponent<CharacterController>(player);
            if(cc!=null)
            {
                cc.center=new Vector3(0,.94f,0);
                cc.height=1.88f;cc.radius=.32f;cc.skinWidth=.038f;
                cc.stepOffset=.34f;cc.slopeLimit=52f;cc.minMoveDistance=0;
            }

            var visualRoot=new GameObject("Visual - rig and skin");
            visualRoot.transform.SetParent(player.transform,false);
            Undo.RegisterCreatedObjectUndo(visualRoot,"Create visual root");
            GameObject visual=Object.Instantiate(model,visualRoot.transform,false);
            visual.name="Nordic_Adventurer";
            Undo.RegisterCreatedObjectUndo(visual,"Import rigged adventurer");
            foreach(Behaviour beh in visual.GetComponentsInChildren<Behaviour>(true))
                if(beh!=null&&beh.GetType().Name=="Animator")beh.enabled=false;
            Transform anchor=FindDeep(visual.transform,"FacingAnchor"), pelvis=FindDeep(visual.transform,"Pelvis");
            if(pelvis==null||FindDeep(visual.transform,"UpperArm_L")==null||FindDeep(visual.transform,"Thigh_R")==null)
                throw new InvalidOperationException("Rig joints are missing. Check FBX import settings.");
            Vector3 front;
            if(anchor!=null)front=anchor.position;
            else
            {
                Transform left=FindDeep(visual.transform,"Hand_L"),right=FindDeep(visual.transform,"Hand_R");
                front=left!=null&&right!=null?(left.position+right.position)*.5f:pelvis.position+visualRoot.transform.forward;
            }
            Vector3 face=visualRoot.transform.InverseTransformDirection(front-pelvis.position);
            face.y=0;
            if(face.sqrMagnitude>.001f)
            {
                float angle=Vector3.SignedAngle(face.normalized,Vector3.forward,Vector3.up);
                visual.transform.localRotation=Quaternion.Euler(0,angle,0)*visual.transform.localRotation;
            }
            // Assign all material slots, keeping each surface independently editable.
            Renderer[] renderers=visual.GetComponentsInChildren<Renderer>(true);
            int assigned=0;
            foreach(Renderer renderer in renderers)
            {
                Material[] src=renderer.sharedMaterials;
                Material[] dst=new Material[src.Length];
                for(int i=0;i<src.Length;i++)
                {
                    string n=src[i]!=null?src[i].name:"";
                    string surface=Resolve(n);
                    if(surface==null)throw new InvalidOperationException("Unknown imported material slot: "+n);
                    dst[i]=mats[surface];assigned++;
                }
                renderer.sharedMaterials=dst;
                SkinnedMeshRenderer skin=renderer as SkinnedMeshRenderer;
                if(skin!=null)skin.updateWhenOffscreen=true;
            }
            if(assigned<10)throw new InvalidOperationException("Imported FBX lost material slots.");
            // Automatic unit/feet verification from visible bounds.
            Bounds b=CombinedBounds(renderers);
            if(b.size.y<.01f||b.size.y>1000f)throw new InvalidOperationException("Unexpected model bounds.");
            float size=1.85f/b.size.y;
            if(size<.75f||size>1.25f)visualRoot.transform.localScale=Vector3.one*size;
            b=CombinedBounds(renderers);
            visualRoot.transform.position+=Vector3.up*(player.transform.position.y-b.min.y);
            NordicAdventurerController control=Undo.AddComponent<NordicAdventurerController>(player);
            control.terrain=terrain;control.visual=visualRoot.transform;control.viewCamera=cam;control.spawnPoint=spawn;
            if(cam.transform.IsChildOf(old.transform))Undo.SetTransformParent(cam.transform,null,"Keep main camera independent");
            Undo.RecordObject(cam.transform,"Set initial third-person view");
            cam.transform.position=spawn+new Vector3(0,2.3f,-4.25f);
            cam.transform.rotation=Quaternion.LookRotation(spawn+Vector3.up*1.3f-cam.transform.position,Vector3.up);
            // The old controller cannot move the same camera while the new player is active.
            Undo.RecordObject(old,"Archive old capsule");
            old.SetActive(false);
            EditorSceneManager.MarkSceneDirty(player.scene);
            Undo.CollapseUndoOperations(undo);
            Selection.activeGameObject=player;
            EditorUtility.DisplayDialog("Player v8","Персонаж установлен. Старая капсула отключена.\n"+
                (groundOK?"Коллизия земли проверена лучами.":"Проверка физических коллайдеров не подтверждена; включена независимая защита по высотам.")+
                "\nСохрани сцену, затем Play. WASD / Shift / Space / R / ПКМ / Esc.","OK");
        }
        catch(Exception ex)
        {
            Debug.LogException(ex);Undo.RevertAllDownToGroup(undo);
            Fail("Установка персонажа отменена. Старая капсула сохранена. Проверь Console.");
        }
    }

    [MenuItem("Rune Remake/Player v8/Restore old capsule")]
    public static void Restore()
    {
        if(EditorApplication.isPlayingOrWillChangePlaymode){Fail("Выйди из Play Mode.");return;}
        GameObject old=FindLegacyPlayer(),modern=FindRoot(PlayerName);
        if(old==null||modern==null){Fail("Обе версии игрока не найдены.");return;}
        Undo.RecordObjects(new Object[]{old,modern},"Restore capsule");
        modern.SetActive(false);old.SetActive(true);
        EditorSceneManager.MarkSceneDirty(old.scene);Selection.activeGameObject=old;
    }

    static bool BuildGround(Terrain terrain)
    {
        EnsureFolder();
        TerrainData data=terrain.terrainData;
        int res=data.heightmapResolution;
        if(res<2)throw new InvalidOperationException("Invalid heightmap.");
        Vector3 size=data.size;
        float[,] heights=data.GetHeights(0,0,res,res);
        Transform holder=terrain.transform.Find(GroundGroup);
        if(holder==null)
        {
            GameObject g=new GameObject(GroundGroup);g.transform.SetParent(terrain.transform,false);
            Undo.RegisterCreatedObjectUndo(g,"Create independent ground group");holder=g.transform;
        }
        Undo.RecordObject(holder.gameObject,"Enable independent ground");
        holder.gameObject.SetActive(true);
        holder.gameObject.layer=0;
        int cells=res-1;
        // No 32-bit-index-dependent single huge mesh: split into <=128x128-cell tiles.
        int parts=Mathf.CeilToInt(cells/128f);
        HashSet<string> active=new HashSet<string>();
        for(int tz=0;tz<parts;tz++)for(int tx=0;tx<parts;tx++)
        {
            int x0=tx*cells/parts,x1=(tx+1)*cells/parts;
            int z0=tz*cells/parts,z1=(tz+1)*cells/parts;
            int nx=x1-x0+1,nz=z1-z0+1;
            string name="GroundTile_"+tx+"_"+tz;active.Add(name);
            Vector3[] verts=new Vector3[nx*nz];
            for(int z=0;z<nz;z++)for(int x=0;x<nx;x++)
                verts[z*nx+x]=new Vector3((x+x0)*size.x/cells,heights[z+z0,x+x0]*size.y,(z+z0)*size.z/cells);
            int[] tri=new int[(nx-1)*(nz-1)*6];int k=0;
            for(int z=0;z<nz-1;z++)for(int x=0;x<nx-1;x++)
            {
                int i=z*nx+x;
                tri[k++]=i;tri[k++]=i+nx;tri[k++]=i+1;
                tri[k++]=i+1;tri[k++]=i+nx;tri[k++]=i+nx+1;
            }
            string path=Generated+"/"+name+".asset";
            Mesh mesh=AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if(mesh==null){mesh=new Mesh();mesh.name=name;AssetDatabase.CreateAsset(mesh,path);}
            mesh.Clear();mesh.indexFormat=IndexFormat.UInt16;mesh.vertices=verts;mesh.triangles=tri;
            mesh.RecalculateBounds();mesh.RecalculateNormals();EditorUtility.SetDirty(mesh);
            Transform tile=holder.Find(name);
            if(tile==null)
            {
                GameObject go=new GameObject(name);go.transform.SetParent(holder,false);
                Undo.RegisterCreatedObjectUndo(go,"Create ground tile");tile=go.transform;
            }
            Undo.RecordObject(tile.gameObject,"Enable tile");tile.gameObject.SetActive(true);tile.gameObject.layer=0;
            MeshCollider mc=tile.GetComponent<MeshCollider>();
            if(mc==null)mc=Undo.AddComponent<MeshCollider>(tile.gameObject);
            if(mc==null)throw new InvalidOperationException("Core MeshCollider unavailable. Enable Physics.");
            Undo.RecordObject(mc,"Set physical ground tile");
            mc.sharedMesh=null;mc.convex=false;mc.isTrigger=false;mc.sharedMesh=mesh;mc.enabled=true;
        }
        foreach(Transform child in holder)
            if(child.name.StartsWith("GroundTile_",StringComparison.Ordinal)&&!active.Contains(child.name))
            {Undo.RecordObject(child.gameObject,"Hide obsolete ground tile");child.gameObject.SetActive(false);}
        AssetDatabase.SaveAssets();
        Physics.SyncTransforms();
        bool verified=true;
        Vector2[] samples={new Vector2(.50f,.42f),new Vector2(.40f,.55f),new Vector2(.60f,.63f),new Vector2(.20f,.74f),new Vector2(.75f,.58f)};
        foreach(Vector2 p in samples)
        {
            Vector3 start=terrain.transform.TransformPoint(new Vector3(size.x*p.x,size.y+10,size.z*p.y));
            bool got=false;
            foreach(RaycastHit hit in Physics.RaycastAll(start,Vector3.down,size.y+30,~0,QueryTriggerInteraction.Ignore))
                if(hit.collider!=null&&hit.collider.transform.IsChildOf(holder)){got=true;break;}
            if(!got){verified=false;Debug.LogWarning("Player v8: No physical ground-tile hit at "+p);}
        }
        if(verified)
        {
            // Disable only redundant native/fallback colliders after the new tiles passed ray tests.
            foreach(Collider c in terrain.GetComponents<Collider>())
                if(c!=null&&c.enabled&&c.GetType().Name=="TerrainCollider"){Undo.RecordObject(c,"Disable redundant TerrainCollider");c.enabled=false;}
            Transform oldFallback=terrain.transform.Find("V7 - Terrain collision fallback");
            if(oldFallback!=null){Undo.RecordObject(oldFallback.gameObject,"Disable redundant v7 fallback");oldFallback.gameObject.SetActive(false);}
            Debug.Log("Player v8: "+(parts*parts)+" MeshCollider tiles verified by five terrain raycasts.");
        }
        if(Physics.GetIgnoreLayerCollision(0,0))
        {
            Debug.LogWarning("Player v8: Default layer does not collide with itself in Project Settings > Physics.");
            verified=false;
        }
        EditorSceneManager.MarkSceneDirty(terrain.gameObject.scene);
        return verified;
    }

    static Dictionary<string,Material> PrepareMaterials()
    {
        RenderPipelineAsset pipe=GraphicsSettings.currentRenderPipeline;
        bool urp=pipe!=null&&pipe.GetType().Name.Contains("Universal");
        if(pipe!=null&&!urp)throw new InvalidOperationException("Supported pipelines: Built-in and URP.");
        Shader shader=Shader.Find(urp?"Universal Render Pipeline/Lit":"Standard");
        if(shader==null)throw new InvalidOperationException("Lit shader missing.");
        EnsureFolder();var result=new Dictionary<string,Material>();
        foreach(string n in Surfaces)
        {
            string path=Generated+"/"+n+".mat";
            Material m=AssetDatabase.LoadAssetAtPath<Material>(path);
            if(m==null){m=new Material(shader);AssetDatabase.CreateAsset(m,path);}
            m.shader=shader;
            if(m.HasProperty("_Color"))m.SetColor("_Color",Color.white);
            if(m.HasProperty("_BaseColor"))m.SetColor("_BaseColor",Color.white);
            m.SetTexture(urp?"_BaseMap":"_MainTex",Texture(n+"_Albedo",false));
            bool metal=n=="Iron"||n=="Brass";
            SetFloat(m,"_Metallic",metal ? .78f : 0f);
            SetFloat(m,"_Smoothness",metal ? .58f : n=="Skin" ? .30f : .16f);
            SetFloat(m,"_Glossiness",metal ? .58f : n=="Skin" ? .30f : .16f);
            string normal=AssetsRoot+"/Textures/"+n+"_Normal.png";
            if(AssetImporter.GetAtPath(normal)!=null)
            {
                m.SetTexture("_BumpMap",Texture(n+"_Normal",true));SetFloat(m,"_BumpScale",.72f);m.EnableKeyword("_NORMALMAP");
            }
            else m.DisableKeyword("_NORMALMAP");
            EditorUtility.SetDirty(m);result.Add(n,m);
        }
        AssetDatabase.SaveAssets();return result;
    }
    static string Resolve(string material)
    {
        foreach(string n in Surfaces)
            if(material.Equals(n,StringComparison.OrdinalIgnoreCase)||material.StartsWith(n+".",StringComparison.OrdinalIgnoreCase)||
                material.StartsWith(n+"_",StringComparison.OrdinalIgnoreCase)||material.StartsWith(n+" ",StringComparison.OrdinalIgnoreCase))return n;
        return null;
    }
    static void SetFloat(Material m,string p,float v){if(m.HasProperty(p))m.SetFloat(p,v);}
    static Texture2D Texture(string n,bool normal)
    {
        string path=AssetsRoot+"/Textures/"+n+".png";
        TextureImporter ti=AssetImporter.GetAtPath(path) as TextureImporter;
        if(ti==null)throw new InvalidOperationException("Missing texture "+path);
        ti.textureType=normal?TextureImporterType.NormalMap:TextureImporterType.Default;
        ti.sRGBTexture=!normal;ti.wrapMode=TextureWrapMode.Repeat;ti.mipmapEnabled=true;
        ti.filterMode=FilterMode.Trilinear;ti.anisoLevel=4;ti.maxTextureSize=1024;
        ti.textureCompression=TextureImporterCompression.CompressedHQ;ti.SaveAndReimport();
        Texture2D tex=AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        if(tex==null)throw new InvalidOperationException("Failed texture import "+path);
        return tex;
    }

    static Bounds CombinedBounds(Renderer[] r)
    {
        bool any=false;Bounds b=new Bounds();
        foreach(Renderer v in r){if(!any){b=v.bounds;any=true;}else b.Encapsulate(v.bounds);}
        if(!any)throw new InvalidOperationException("Model has no renderers.");
        return b;
    }
    static Transform FindDeep(Transform t,string name)
    {
        foreach(Transform child in t.GetComponentsInChildren<Transform>(true))if(child.name==name)return child;
        return null;
    }
    static Camera FindCamera()
    {
        if(Camera.main!=null)return Camera.main;
        foreach(GameObject root in SceneManager.GetActiveScene().GetRootGameObjects())
        {
            if(root.name=="Main Camera")
            {
                Camera c=root.GetComponent<Camera>();if(c!=null)return c;
            }
        }
        return null;
    }
    static GameObject FindLegacyPlayer()
    {
        foreach(GameObject root in SceneManager.GetActiveScene().GetRootGameObjects())
        {
            if(root.name.StartsWith("PLAYER - Replace",StringComparison.OrdinalIgnoreCase))return root;
            foreach(MonoBehaviour b in root.GetComponents<MonoBehaviour>())
                if(b!=null&&b.GetType().Name=="RuneThirdPersonController")return root;
        }
        return null;
    }
    static GameObject FindRoot(string name)
    {
        foreach(GameObject root in SceneManager.GetActiveScene().GetRootGameObjects())if(root.name==name)return root;
        return null;
    }
    static bool Locate(out Transform world,out Terrain terrain)
    {
        world=null;terrain=null;
        if(EditorApplication.isPlayingOrWillChangePlaymode){Fail("Выйди из Play Mode.");return false;}
        GameObject w=FindRoot(WorldName);
        if(w==null||!w.activeInHierarchy){Fail("Открой исходную сцену после v6/v7.");return false;}
        Transform land=w.transform.Find("V6 - Landscape");
        if(land==null||!land.gameObject.activeInHierarchy){Fail("Активируй Landscape v6.");return false;}
        terrain=land.GetComponentInChildren<Terrain>(false);
        if(terrain==null||terrain.terrainData==null){Fail("Не найден Terrain v6.");return false;}
        world=w.transform;return true;
    }
    static void EnsureFolder(){if(!AssetDatabase.IsValidFolder(Generated))AssetDatabase.CreateFolder(AssetsRoot,"Generated");}
    static void Fail(string s){EditorUtility.DisplayDialog("Player v8",s,"OK");}
}
