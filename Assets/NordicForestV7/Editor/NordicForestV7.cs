using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

public static class NordicForestV7
{
    const string Root = "Assets/NordicForestV7";
    const string Generated = Root + "/Generated";
    const string WorldName = "WORLD - Detailed Nordic Village";
    const string LandscapeName = "V6 - Landscape";
    const string OldForest = "04 - Pine forest";
    const string NewForest = "V7 - Nordic forest and undergrowth";
    const string FallbackName = "V7 - Terrain collision fallback";
    static readonly string[] ModelNames = { "Spruce_A","Spruce_B","Pine_C","Fern","Shrub","Grass_A","Grass_B" };
    static readonly string[] SurfaceNames = { "Bark","Needles","Fern","Leaves","Grass" };

    [MenuItem("Rune Remake/Forest v7/Build or activate vegetation")]
    public static void Build()
    {
        Transform world; Terrain terrain;
        if (!Locate(out world,out terrain)) return;
        Transform old=world.Find(OldForest), existing=world.Find(NewForest);
        if(old==null) { Fail("Не найдена старая группа сосен. Ничего не удалено."); return; }
        // Collision is checked separately, even when reactivating the existing forest.
        try { RepairCollision(terrain); }
        catch(Exception ex) { Debug.LogException(ex); Fail("Не удалось подготовить коллизию рельефа. Проверь Console."); return; }
        if(existing!=null) { Toggle(existing,old,true); return; }
        if(!old.gameObject.activeSelf)
        { Fail("Старые деревья отключены, а группа v7 отсутствует. Операция остановлена."); return; }

        Dictionary<string,GameObject> models=new Dictionary<string,GameObject>();
        Dictionary<string,Material> materials;
        List<Plant> plants;
        try
        {
            foreach(string n in ModelNames)
            {
                GameObject m=AssetDatabase.LoadAssetAtPath<GameObject>(Root+"/Models/"+n+".fbx");
                if(m==null || m.GetComponentsInChildren<MeshFilter>(true).Length==0)
                    throw new InvalidOperationException("Missing FBX: "+n);
                models.Add(n,m);
            }
            plants=ReadPlants(models);
            materials=PrepareMaterials();
        }
        catch(Exception ex) { Debug.LogException(ex);Fail("Не удалось подготовить модели/материалы. Старый лес не изменён.");return; }

        Undo.IncrementCurrentGroup();int group=Undo.GetCurrentGroup();
        Undo.SetCurrentGroupName("Build Nordic Forest v7");
        try
        {
            GameObject root=Group(NewForest,world);
            Transform conifers=Group("Conifers - 3 original models",root.transform).transform;
            Transform ferns=Group("Ferns",root.transform).transform;
            Transform shrubs=Group("Shrubs",root.transform).transform;
            Transform grasses=Group("Grass patches",root.transform).transform;
            TerrainData data=terrain.terrainData;
            int count=0;
            foreach(Plant p in plants)
            {
                bool tree=IsTree(p.Model);
                Transform parent=tree?conifers:p.Model=="Fern"?ferns:p.Model=="Shrub"?shrubs:grasses;
                Vector3 sample=terrain.transform.InverseTransformPoint(world.TransformPoint(new Vector3(p.X,0,p.Z)));
                float x=sample.x/data.size.x,z=sample.z/data.size.z;
                if(x<0||x>1||z<0||z>1)throw new InvalidOperationException("Plant outside terrain: "+p.Model);
                float y=data.GetInterpolatedHeight(x,z);
                Vector3 ground=terrain.transform.TransformPoint(new Vector3(sample.x,y,sample.z));
                GameObject obj=Object.Instantiate(models[p.Model],parent,false);
                Undo.RegisterCreatedObjectUndo(obj,"Create plant");
                obj.name=p.Model+" - "+(++count).ToString("000");
                obj.transform.position=ground+Vector3.down*(tree ? .065f : .025f)*p.Scale;
                Vector3 up=terrain.transform.TransformDirection(data.GetInterpolatedNormal(x,z));
                Quaternion follow=tree?Quaternion.identity:Quaternion.Slerp(Quaternion.identity,Quaternion.FromToRotation(Vector3.up,up),.75f);
                obj.transform.rotation=follow*Quaternion.Euler(0,p.Yaw,0);
                obj.transform.localScale=Vector3.one*p.Scale;

                foreach(MeshRenderer renderer in obj.GetComponentsInChildren<MeshRenderer>(true))
                {
                    Material[] oldM=renderer.sharedMaterials;
                    Material[] newM=new Material[Math.Max(1,oldM.Length)];
                    for(int j=0;j<newM.Length;j++)
                    {
                        string matName=j<oldM.Length && oldM[j]!=null?oldM[j].name:"";
                        newM[j]=materials[Surface(renderer.gameObject.name,matName,p.Model)];
                    }
                    renderer.sharedMaterials=newM;
                }
                if(tree)
                {
                    // The trunk is solid, but branches and leaves don't block the player.
                    float height=p.Model=="Spruce_A"?7.4f:p.Model=="Spruce_B"?8.7f:7.7f;
                    CapsuleCollider c=Undo.AddComponent<CapsuleCollider>(obj);
                    c.direction=1;c.radius=.24f;c.height=height*.70f;c.center=new Vector3(0,c.height*.5f,0);
                }
            }
            Undo.RecordObject(old.gameObject,"Hide original cones");
            old.gameObject.SetActive(false);
            EditorSceneManager.MarkSceneDirty(world.gameObject.scene);
            Undo.CollapseUndoOperations(group);
            Selection.activeGameObject=root;
            EditorUtility.DisplayDialog("Nordic Forest v7","Посажено "+count+" объектов. Старые сосны сохранены, но отключены.\nКоллизия рельефа проверена. Проверь Play Mode и сохрани сцену.","OK");
        }
        catch(Exception ex)
        {
            Debug.LogException(ex);Undo.RevertAllDownToGroup(group);
            Fail("Создание леса прервано. Изменения растительности отменены. Подробности в Console.");
        }
    }

    [MenuItem("Rune Remake/Forest v7/Restore v4 trees")]
    public static void Restore()
    {
        Transform world;Terrain terrain;
        if(!Locate(out world,out terrain))return;
        Transform old=world.Find(OldForest),modern=world.Find(NewForest);
        if(old==null||modern==null){Fail("Группа растительности v7 не найдена.");return;}
        Toggle(modern,old,false);
    }

    [MenuItem("Rune Remake/Forest v7/Check or rebuild terrain collision")]
    public static void CheckCollision()
    {
        Transform world;Terrain terrain;
        if(!Locate(out world,out terrain))return;
        try
        {
            bool fallback=RepairCollision(terrain);
            EditorUtility.DisplayDialog("Nordic Forest v7",fallback
                ?"TerrainCollider отсутствует или выключен. Создан MeshCollider, повторяющий текущие высоты Terrain."
                :"Активный TerrainCollider найден. Резервный MeshCollider отключён.","OK");
        }
        catch(Exception ex){Debug.LogException(ex);Fail("Не удалось создать коллизию: проверь Console.");}
    }

    // Avoid any compile-time reference to TerrainCollider: this built-in module is disabled
    // in some projects (visible in the v6 screenshot). Core physics MeshCollider can serve as fallback.
    static bool RepairCollision(Terrain t)
    {
        bool native=false;
        foreach(Collider c in t.GetComponents<Collider>())
            if(c!=null && c.enabled && c.GetType().Name=="TerrainCollider") {native=true;break;}
        Transform fallback=t.transform.Find(FallbackName);
        if(native)
        {
            if(fallback!=null && fallback.gameObject.activeSelf)
            {
                Undo.RecordObject(fallback.gameObject,"Disable redundant terrain collider");
                fallback.gameObject.SetActive(false);
                EditorSceneManager.MarkSceneDirty(t.gameObject.scene);
            }
            return false;
        }
        EnsureGenerated();
        TerrainData data=t.terrainData;
        int res=data.heightmapResolution;
        Vector3 sz=data.size;
        if(res<2)throw new InvalidOperationException("Invalid terrain heightmap.");
        float[,] heights=data.GetHeights(0,0,res,res);
        Vector3[] verts=new Vector3[res*res];
        for(int z=0;z<res;z++)for(int x=0;x<res;x++)
            verts[z*res+x]=new Vector3(x*sz.x/(res-1),heights[z,x]*sz.y,z*sz.z/(res-1));
        int[] tri=new int[(res-1)*(res-1)*6];int k=0;
        for(int z=0;z<res-1;z++)for(int x=0;x<res-1;x++)
        {
            int i=z*res+x;tri[k++]=i;tri[k++]=i+res;tri[k++]=i+1;
            tri[k++]=i+1;tri[k++]=i+res;tri[k++]=i+res+1;
        }
        // A generated collider is safe to rebuild after the user sculpts Terrain.
        // Do not modify the actual TerrainData or its paint layers.
        string path=Generated+"/TerrainCollision.asset";
        Mesh mesh=AssetDatabase.LoadAssetAtPath<Mesh>(path);
        if(mesh==null){mesh=new Mesh();mesh.name="TerrainCollision";AssetDatabase.CreateAsset(mesh,path);}
        mesh.Clear(); mesh.indexFormat=verts.Length>65535?IndexFormat.UInt32:IndexFormat.UInt16;
        mesh.vertices=verts;mesh.triangles=tri;mesh.RecalculateBounds();
        EditorUtility.SetDirty(mesh);AssetDatabase.SaveAssets();
        if(fallback==null)fallback=Group(FallbackName,t.transform).transform;
        Undo.RecordObject(fallback.gameObject,"Activate fallback collider");fallback.gameObject.SetActive(true);
        MeshCollider mc=fallback.GetComponent<MeshCollider>();
        if(mc==null)mc=Undo.AddComponent<MeshCollider>(fallback.gameObject);
        if(mc==null)throw new InvalidOperationException("MeshCollider unavailable. Enable the Physics module.");
        Undo.RecordObject(mc,"Update terrain collision");
        mc.sharedMesh=null;mc.sharedMesh=mesh;mc.convex=false;mc.enabled=true;
        EditorSceneManager.MarkSceneDirty(t.gameObject.scene);
        return true;
    }

    static bool Locate(out Transform world,out Terrain terrain)
    {
        world=null;terrain=null;
        if(EditorApplication.isPlayingOrWillChangePlaymode){Fail("Выйди из Play Mode.");return false;}
        Scene s=SceneManager.GetActiveScene();
        if(!s.IsValid()||!s.isLoaded){Fail("Открой сцену поселения.");return false;}
        foreach(GameObject root in s.GetRootGameObjects())
        {
            if(root.name!=WorldName||!root.activeInHierarchy)continue;
            Transform land=root.transform.Find(LandscapeName);
            if(land==null||!land.gameObject.activeInHierarchy){Fail("Сначала активируй Landscape v6.");return false;}
            terrain=land.GetComponentInChildren<Terrain>(false);
            if(terrain==null||terrain.terrainData==null){Fail("Terrain v6 не найден.");return false;}
            world=root.transform;return true;
        }
        Fail("Не найден активный мир v4/v5/v6.");return false;
    }

    static GameObject Group(string n,Transform parent)
    {
        GameObject g=new GameObject(n);g.transform.SetParent(parent,false);
        Undo.RegisterCreatedObjectUndo(g,"Create forest group");return g;
    }
    static void Toggle(Transform modern,Transform old,bool useV7)
    {
        Undo.RecordObjects(new Object[]{modern.gameObject,old.gameObject},"Switch forest");
        modern.gameObject.SetActive(useV7);old.gameObject.SetActive(!useV7);
        EditorSceneManager.MarkSceneDirty(modern.gameObject.scene);
        Selection.activeGameObject=useV7?modern.gameObject:old.gameObject;
    }
    static bool IsTree(string n){return n.StartsWith("Spruce",StringComparison.Ordinal)||n.StartsWith("Pine",StringComparison.Ordinal);}
    static string Surface(string obj,string material,string model)
    {
        foreach(string s in SurfaceNames)
            if(obj.StartsWith(s+"_",StringComparison.OrdinalIgnoreCase)||material.StartsWith(s,StringComparison.OrdinalIgnoreCase))return s;
        if(model=="Fern")return "Fern";
        if(model=="Shrub")return "Leaves";
        if(model.StartsWith("Grass",StringComparison.Ordinal))return "Grass";
        return "Needles";
    }

    static void EnsureGenerated()
    {if(!AssetDatabase.IsValidFolder(Generated))AssetDatabase.CreateFolder(Root,"Generated");}

    static Dictionary<string,Material> PrepareMaterials()
    {
        RenderPipelineAsset pipeline=GraphicsSettings.currentRenderPipeline;
        bool urp=pipeline!=null&&pipeline.GetType().Name.Contains("Universal");
        if(pipeline!=null&&!urp)throw new InvalidOperationException("Supports Built-in or URP only.");
        Shader shader=Shader.Find(urp?"Universal Render Pipeline/Lit":"Standard");
        if(shader==null)throw new InvalidOperationException("Lit shader not found.");
        EnsureGenerated();var result=new Dictionary<string,Material>();
        foreach(string n in SurfaceNames)
        {
            bool alpha=n!="Bark";string path=Generated+"/"+n+".mat";
            Material m=AssetDatabase.LoadAssetAtPath<Material>(path);
            if(m==null){m=new Material(shader);AssetDatabase.CreateAsset(m,path);}
            m.shader=shader;
            SetTexture(m,urp?"_BaseMap":"_MainTex",Import(alpha?n:n+"_Albedo",false,alpha));
            if(m.HasProperty("_BaseColor"))m.SetColor("_BaseColor",Color.white);
            if(m.HasProperty("_Color"))m.SetColor("_Color",Color.white);
            SetFloat(m,"_Metallic",0);SetFloat(m,"_Smoothness",.13f);SetFloat(m,"_Glossiness",.13f);
            if(alpha)
            {
                // Both surfaces of cards are explicitly authored in the FBX.
                // Alpha-tested opaque rendering writes depth and avoids transparent sorting artifacts.
                SetFloat(m,"_Mode",1);SetFloat(m,"_Surface",0);SetFloat(m,"_AlphaClip",1);
                SetFloat(m,"_Cutoff",.30f);SetFloat(m,"_SrcBlend",(float)BlendMode.One);
                SetFloat(m,"_DstBlend",(float)BlendMode.Zero);SetFloat(m,"_ZWrite",1);
                m.SetOverrideTag("RenderType","TransparentCutout");m.renderQueue=(int)RenderQueue.AlphaTest;
                m.EnableKeyword("_ALPHATEST_ON");m.DisableKeyword("_ALPHABLEND_ON");m.DisableKeyword("_ALPHAPREMULTIPLY_ON");
                m.DisableKeyword("_SURFACE_TYPE_TRANSPARENT");m.DisableKeyword("_NORMALMAP");
            }
            else
            {
                SetFloat(m,"_Mode",0);SetFloat(m,"_Surface",0);SetFloat(m,"_AlphaClip",0);SetFloat(m,"_ZWrite",1);
                m.SetOverrideTag("RenderType","Opaque");m.renderQueue=(int)RenderQueue.Geometry;
                m.DisableKeyword("_ALPHATEST_ON");m.DisableKeyword("_ALPHABLEND_ON");m.DisableKeyword("_ALPHAPREMULTIPLY_ON");
                SetTexture(m,"_BumpMap",Import("Bark_Normal",true,false));SetFloat(m,"_BumpScale",.8f);m.EnableKeyword("_NORMALMAP");
            }
            m.enableInstancing=true;EditorUtility.SetDirty(m);result.Add(n,m);
        }
        AssetDatabase.SaveAssets();return result;
    }
    static void SetFloat(Material m,string p,float v){if(m.HasProperty(p))m.SetFloat(p,v);}
    static void SetTexture(Material m,string p,Texture2D v){if(m.HasProperty(p))m.SetTexture(p,v);}
    static Texture2D Import(string name,bool normal,bool alpha)
    {
        string path=Root+"/Textures/"+name+".png";
        TextureImporter ti=AssetImporter.GetAtPath(path) as TextureImporter;
        if(ti==null)throw new InvalidOperationException("Missing texture: "+path);
        ti.textureType=normal?TextureImporterType.NormalMap:TextureImporterType.Default;
        ti.sRGBTexture=!normal;ti.wrapMode=alpha?TextureWrapMode.Clamp:TextureWrapMode.Repeat;
        ti.mipmapEnabled=true;ti.filterMode=FilterMode.Trilinear;ti.anisoLevel=8;
        ti.maxTextureSize=1024;ti.npotScale=TextureImporterNPOTScale.None;
        ti.alphaSource=alpha?TextureImporterAlphaSource.FromInput:TextureImporterAlphaSource.None;
        ti.alphaIsTransparency=alpha;
        if(alpha){ti.mipMapsPreserveCoverage=true;ti.alphaTestReferenceValue=.30f;}
        ti.textureCompression=TextureImporterCompression.CompressedHQ;ti.SaveAndReimport();
        Texture2D tex=AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        if(tex==null)throw new InvalidOperationException("Texture import failed: "+path);
        return tex;
    }

    sealed class Plant {public string Model;public float X,Z,Scale,Yaw;}
    static List<Plant> ReadPlants(Dictionary<string,GameObject> models)
    {
        TextAsset file=AssetDatabase.LoadAssetAtPath<TextAsset>(Root+"/Data/Planting.txt");
        if(file==null)throw new InvalidOperationException("Missing Planting.txt");
        var result=new List<Plant>();
        foreach(string line0 in file.text.Split('\n'))
        {
            string line=line0.Trim();if(line.Length==0||line.StartsWith("#"))continue;
            string[] f=line.Split(',');
            if(f.Length!=5||!models.ContainsKey(f[0]))throw new FormatException("Invalid planting: "+line);
            float[] a=new float[4];for(int i=0;i<4;i++)a[i]=float.Parse(f[i+1],CultureInfo.InvariantCulture);
            if(a[2]<=0)throw new FormatException("Invalid scale: "+line);
            result.Add(new Plant{Model=f[0],X=a[0],Z=a[1],Scale=a[2],Yaw=a[3]});
        }
        if(result.Count==0)throw new InvalidOperationException("No plant placements.");
        return result;
    }
    static void Fail(string message){EditorUtility.DisplayDialog("Nordic Forest v7",message,"OK");}
}
