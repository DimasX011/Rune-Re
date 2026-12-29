using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

public static class NordicLandscapeV6
{
    const string Root = "Assets/NordicLandscapeV6";
    const string Generated = Root + "/Generated";
    const string Group = "V6 - Landscape";
    const string OldTerrain = "01 - Terrain & paths";
    const string OldRocks = "02 - Cliffs & boulders";
    const float X0=-45f, Z0=-42f, Y0=-4f, W=90f, D=96f, H=14f;
    const int HeightRes=257, AlphaRes=512;
    static readonly string[] Layers = { "Moss", "Earth", "Granite", "Shore" };
    static readonly float[] Tiling = { 4f, 3.2f, 4.5f, 2.6f };
    static readonly string[] Models = { "Crag_A", "Crag_B", "Crag_C", "Shelf", "Boulder" };

    [MenuItem("Rune Remake/Landscape v6/Build or activate landscape")]
    public static void Build()
    {
        Transform world = FindWorld();
        if (world == null) return;
        Transform oldLand = world.Find(OldTerrain), oldCliffs = world.Find(OldRocks);
        if (oldLand == null || oldCliffs == null)
        {
            Fail("Не найдены группы рельефа v4. Ничего не изменено.");
            return;
        }
        Transform existing = world.Find(Group);
        if (existing != null)
        {
            Toggle(existing, oldLand, oldCliffs, true);
            return;
        }
        if (!oldLand.gameObject.activeSelf || !oldCliffs.gameObject.activeSelf)
        {
            Fail("Старые группы уже отключены, а V6 не найден. Операция остановлена.");
            return;
        }

        TerrainData data;
        Material terrainMat, rockMat, waterMat;
        Dictionary<string,GameObject> models = new Dictionary<string,GameObject>();
        List<Placement> positions;
        try
        {
            RenderPipelineAsset pipe = GraphicsSettings.currentRenderPipeline;
            bool urp = pipe != null && pipe.GetType().Name.Contains("Universal");
            if (pipe != null && !urp) throw new InvalidOperationException("Supported pipelines: Built-in and URP.");
            Shader lit = Shader.Find(urp ? "Universal Render Pipeline/Lit" : "Standard");
            Shader terrainShader = Shader.Find(urp ? "Universal Render Pipeline/Terrain/Lit" : "Nature/Terrain/Standard");
            if (lit == null || terrainShader == null) throw new InvalidOperationException("Lit/Terrain shader not found.");
            if (!AssetDatabase.IsValidFolder(Generated)) AssetDatabase.CreateFolder(Root,"Generated");
            foreach (string model in Models)
            {
                var asset=AssetDatabase.LoadAssetAtPath<GameObject>(Root+"/Models/"+model+".fbx");
                if (asset == null || asset.GetComponentsInChildren<MeshFilter>(true).Length==0)
                    throw new InvalidOperationException("Missing model "+model);
                models.Add(model,asset);
            }
            positions=ReadPlacements(models);
            data=PrepareTerrainData();
            terrainMat=GetMaterial("TerrainLit",terrainShader);
            rockMat=SurfaceMaterial("CliffGranite","Granite",lit,urp,.16f,.92f,Vector2.one);
            waterMat=SurfaceMaterial("WaterPlaceholder","Water",lit,urp,.58f,.43f,new Vector2(42,38));
            AssetDatabase.SaveAssets();
        }
        catch (Exception ex)
        {
            Debug.LogException(ex);
            Fail("Подготовка ресурсов не завершена. Старая сцена не изменена. Проверь Console.");
            return;
        }
        Undo.IncrementCurrentGroup();
        int undo=Undo.GetCurrentGroup();
        Undo.SetCurrentGroupName("Build landscape v6");
        try
        {
            GameObject group = MakeGroup(Group,world);
            GameObject land = Terrain.CreateTerrainGameObject(data);
            if (land == null) throw new InvalidOperationException("Terrain creation failed.");
            land.name="Editable Terrain - 90 x 96 m";
            land.transform.SetParent(group.transform,false);
            land.transform.localPosition = new Vector3(X0,Y0,Z0);
            Undo.RegisterCreatedObjectUndo(land,"Create native Terrain");
            Terrain terrain=land.GetComponent<Terrain>();
            terrain.materialTemplate=terrainMat;
            terrain.heightmapPixelError=5f;
            terrain.basemapDistance=100f;
            terrain.drawInstanced=true;
            TerrainCollider tc=land.GetComponent<TerrainCollider>();
            if (tc == null) tc=land.AddComponent<TerrainCollider>();
            tc.terrainData=data;
            GameObject cliffs=MakeGroup("Cliffs and rock shelves",group.transform);
            GameObject scatter=MakeGroup("Coastal stones",group.transform);
            foreach (Placement p in positions)
            {
                Transform parent=p.Model=="Boulder"?scatter.transform:cliffs.transform;
                GameObject rock=PrefabUtility.InstantiatePrefab(models[p.Model],parent) as GameObject;
                if (rock==null) throw new InvalidOperationException("Could not instantiate "+p.Model);
                Undo.RegisterCreatedObjectUndo(rock,"Create rock");
                if(PrefabUtility.IsPartOfPrefabInstance(rock))
                    PrefabUtility.UnpackPrefabInstance(rock,PrefabUnpackMode.Completely,InteractionMode.AutomatedAction);
                rock.name=p.Model+" - "+parent.childCount.ToString("00");
                float ny=Mathf.Clamp01((p.Z-Z0)/D), nx=Mathf.Clamp01((p.X-X0)/W);
                // Bury some of the base so crags sit on slopes rather than floating.
                float sink=p.Model=="Boulder" ? .06f*p.Sy : .33f*p.Sy;
                float elevation=Y0+data.GetInterpolatedHeight(nx,ny)-sink;
                rock.transform.localPosition=new Vector3(p.X,elevation,p.Z);
                rock.transform.localRotation=Quaternion.Euler(0,p.Yaw,0);
                rock.transform.localScale=new Vector3(p.Sx,p.Sy,p.Sz);
                foreach (MeshRenderer renderer in rock.GetComponentsInChildren<MeshRenderer>(true))
                {
                    Material[] mm=renderer.sharedMaterials;
                    if(mm.Length==0) mm=new Material[1];
                    for(int j=0;j<mm.Length;j++) mm[j]=rockMat;
                    renderer.sharedMaterials=mm;
                    if(p.Model=="Boulder" && p.Sx<.48f) continue;
                    MeshFilter mf=renderer.GetComponent<MeshFilter>();
                    if(mf!=null && mf.sharedMesh!=null && renderer.GetComponent<Collider>()==null)
                    {
                        MeshCollider collider=Undo.AddComponent<MeshCollider>(renderer.gameObject);
                        collider.sharedMesh=mf.sharedMesh;
                    }
                }
            }
            // Temporary fjord water, separate from the terrain and collision.
            GameObject water=GameObject.CreatePrimitive(PrimitiveType.Plane);
            water.name="Fjord surface - placeholder for v8";
            water.transform.SetParent(group.transform,false);
            water.transform.localPosition=new Vector3(0,-.88f,-22);
            water.transform.localScale=new Vector3(18,1,16);
            Undo.RegisterCreatedObjectUndo(water,"Create fjord surface");
            Collider waterCollider=water.GetComponent<Collider>();
            if(waterCollider!=null) Undo.DestroyObjectImmediate(waterCollider);
            water.GetComponent<MeshRenderer>().sharedMaterial=waterMat;
            Undo.RecordObjects(new Object[]{oldLand.gameObject,oldCliffs.gameObject},"Hide v4 geometry");
            oldLand.gameObject.SetActive(false);
            oldCliffs.gameObject.SetActive(false);
            EditorSceneManager.MarkSceneDirty(world.gameObject.scene);
            Undo.CollapseUndoOperations(undo);
            Selection.activeGameObject=land;
            EditorUtility.DisplayDialog("Nordic Landscape v6","Terrain и скалы созданы. Старый рельеф отключён.\nПроверь проходы, пристань, дома, затем сохрани сцену (Ctrl+S).","OK");
        }
        catch(Exception ex)
        {
            Debug.LogException(ex);
            Undo.RevertAllDownToGroup(undo);
            Fail("Создание сцены прервано. Изменения сцены отменены. Подробности в Console.");
        }
    }

    [MenuItem("Rune Remake/Landscape v6/Restore v4 terrain")]
    public static void Restore()
    {
        Transform world=FindWorld();
        if(world==null)return;
        Transform modern=world.Find(Group), oldLand=world.Find(OldTerrain), oldCliffs=world.Find(OldRocks);
        if(modern==null || oldLand==null || oldCliffs==null){Fail("Набор v6 не найден.");return;}
        Toggle(modern,oldLand,oldCliffs,false);
    }

    static void Toggle(Transform modern,Transform oldLand,Transform oldCliffs,bool newOn)
    {
        Undo.RecordObjects(new Object[]{modern.gameObject,oldLand.gameObject,oldCliffs.gameObject},"Switch landscape version");
        modern.gameObject.SetActive(newOn);
        oldLand.gameObject.SetActive(!newOn);
        oldCliffs.gameObject.SetActive(!newOn);
        EditorSceneManager.MarkSceneDirty(modern.gameObject.scene);
        Selection.activeGameObject=newOn?modern.gameObject:oldLand.gameObject;
    }

    static Transform FindWorld()
    {
        if(EditorApplication.isPlayingOrWillChangePlaymode){Fail("Выйди из Play Mode.");return null;}
        Scene s=SceneManager.GetActiveScene();
        if(!s.IsValid() || !s.isLoaded){Fail("Открой сцену поселения.");return null;}
        foreach(GameObject root in s.GetRootGameObjects())
        {
            if(root.name!="WORLD - Detailed Nordic Village" || !root.activeInHierarchy)continue;
            if(Quaternion.Angle(root.transform.rotation,Quaternion.identity)>.1f ||
                (root.transform.lossyScale-Vector3.one).sqrMagnitude>.0001f)
            {Fail("Мир изменил масштаб или поворот. Патч ожидает исходный масштаб 1:1, поворот 0.");return null;}
            Transform b=root.transform.Find("03 - Viking buildings");
            if(b==null || b.Find("V5 - Detailed houses")==null || !b.Find("V5 - Detailed houses").gameObject.activeInHierarchy)
            {Fail("Сначала активируй дома v5.");return null;}
            return root.transform;
        }
        Fail("Не найден WORLD - Detailed Nordic Village."); return null;
    }

    static GameObject MakeGroup(string name,Transform parent)
    {
        var g=new GameObject(name);g.transform.SetParent(parent,false);
        Undo.RegisterCreatedObjectUndo(g,"Create landscape group");return g;
    }

    static TerrainData PrepareTerrainData()
    {
        string path=Generated+"/NordicTerrain.asset";
        TerrainData existing=AssetDatabase.LoadAssetAtPath<TerrainData>(path);
        // Never overwrite a terrain sculpted or painted by the user.
        if(existing!=null)
        {
            if(existing.heightmapResolution!=HeightRes || existing.terrainLayers.Length!=4 ||
                (existing.size-new Vector3(W,H,D)).sqrMagnitude>.001f)
                throw new InvalidOperationException("Existing v6 TerrainData dimensions/layers changed; asset left untouched.");
            return existing;
        }
        TextAsset height=AssetDatabase.LoadAssetAtPath<TextAsset>(Root+"/Data/Height257.bytes");
        TextAsset alpha=AssetDatabase.LoadAssetAtPath<TextAsset>(Root+"/Data/Layers512.bytes");
        if(height==null || height.bytes.Length!=HeightRes*HeightRes*2 ||
            alpha==null || alpha.bytes.Length!=AlphaRes*AlphaRes*4)
            throw new InvalidOperationException("Invalid terrain height/alpha asset.");
        TerrainLayer[] layers=new TerrainLayer[4];
        for(int i=0;i<4;i++)
        {
            string lp=Generated+"/"+Layers[i]+".terrainlayer";
            TerrainLayer l=AssetDatabase.LoadAssetAtPath<TerrainLayer>(lp);
            if(l==null)
            {
                l=new TerrainLayer();
                l.diffuseTexture=Texture(Layers[i]+"_Albedo",false);
                l.normalMapTexture=Texture(Layers[i]+"_Normal",true);
                l.normalScale=.76f; l.metallic=0; l.smoothness=.12f;
                l.tileSize=new Vector2(Tiling[i],Tiling[i]);
                AssetDatabase.CreateAsset(l,lp);
            }
            layers[i]=l;
        }

        TerrainData data=new TerrainData();
        data.heightmapResolution=HeightRes;
        data.size=new Vector3(W,H,D);
        byte[] raw=height.bytes;
        float[,] heights=new float[HeightRes,HeightRes];
        for(int z=0;z<HeightRes;z++)for(int x=0;x<HeightRes;x++)
        {
            int i=(z*HeightRes+x)*2;
            heights[z,x]=(raw[i]+(raw[i+1]<<8))/65535f;
        }
        data.SetHeights(0,0,heights);
        data.terrainLayers=layers;
        data.alphamapResolution=AlphaRes;
        data.baseMapResolution=1024;
        byte[] weights=alpha.bytes;
        float[,,] map=new float[AlphaRes,AlphaRes,4];
        for(int z=0;z<AlphaRes;z++)for(int x=0;x<AlphaRes;x++)
        {
            int i=(z*AlphaRes+x)*4;
            float sum=weights[i]+weights[i+1]+weights[i+2]+weights[i+3];
            for(int j=0;j<4;j++) map[z,x,j]=sum>0?weights[i+j]/sum:(j==0?1f:0f);
        }
        data.SetAlphamaps(0,0,map);
        AssetDatabase.CreateAsset(data,path);
        EditorUtility.SetDirty(data);
        return data;
    }
    static Texture2D Texture(string name,bool normal)
    {
        string path=Root+"/Textures/"+name+".png";
        TextureImporter ti=AssetImporter.GetAtPath(path) as TextureImporter;
        if(ti==null)throw new InvalidOperationException("Missing texture "+path);
        ti.textureType=normal?TextureImporterType.NormalMap:TextureImporterType.Default;
        ti.sRGBTexture=!normal;
        ti.wrapMode=TextureWrapMode.Repeat;
        ti.filterMode=FilterMode.Trilinear;
        ti.anisoLevel=8;
        ti.mipmapEnabled=true;
        ti.maxTextureSize=1024;
        ti.npotScale=TextureImporterNPOTScale.None;
        ti.textureCompression=TextureImporterCompression.CompressedHQ;
        ti.SaveAndReimport();
        Texture2D tex=AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        if(tex==null)throw new InvalidOperationException("Import failed "+path);
        return tex;
    }
    static Material GetMaterial(string name,Shader shader)
    {
        string path=Generated+"/"+name+".mat";
        Material m=AssetDatabase.LoadAssetAtPath<Material>(path);
        if(m==null){m=new Material(shader);AssetDatabase.CreateAsset(m,path);}
        m.shader=shader;EditorUtility.SetDirty(m);return m;
    }
    static Material SurfaceMaterial(string name,string tex,Shader shader,bool urp,float smooth,float normalScale,Vector2 tiling)
    {
        Material m=GetMaterial(name,shader);
        string color=urp?"_BaseMap":"_MainTex";
        m.SetTexture(color,Texture(tex+"_Albedo",false));m.SetTextureScale(color,tiling);
        m.SetTexture("_BumpMap",Texture(tex+"_Normal",true));
        m.SetTextureScale("_BumpMap",tiling);
        if(m.HasProperty("_Color"))m.SetColor("_Color",Color.white);
        if(m.HasProperty("_BaseColor"))m.SetColor("_BaseColor",Color.white);
        if(m.HasProperty("_Metallic"))m.SetFloat("_Metallic",0);
        if(m.HasProperty("_Glossiness"))m.SetFloat("_Glossiness",smooth);
        if(m.HasProperty("_Smoothness"))m.SetFloat("_Smoothness",smooth);
        if(m.HasProperty("_BumpScale"))m.SetFloat("_BumpScale",normalScale);
        m.EnableKeyword("_NORMALMAP");
        EditorUtility.SetDirty(m);return m;
    }
    sealed class Placement
    {
        public string Model;
        public float X,Z,Sx,Sy,Sz,Yaw;
    }
    static List<Placement> ReadPlacements(Dictionary<string,GameObject> models)
    {
        TextAsset text=AssetDatabase.LoadAssetAtPath<TextAsset>(Root+"/Data/Placements.txt");
        if(text==null)throw new InvalidOperationException("Missing Placements.txt");
        var result=new List<Placement>();
        foreach(string str in text.text.Split('\n'))
        {
            string line=str.Trim();
            if(line.Length==0 || line.StartsWith("#"))continue;
            string[] f=line.Split(',');
            if(f.Length!=7 || !models.ContainsKey(f[0]))throw new FormatException("Bad placement: "+line);
            float[] a=new float[6];
            for(int i=0;i<6;i++)a[i]=float.Parse(f[i+1],CultureInfo.InvariantCulture);
            if(a[0]<X0 || a[0]>X0+W || a[1]<Z0 || a[1]>Z0+D || a[2]<=0 || a[3]<=0 || a[4]<=0)
                throw new FormatException("Out of range placement: "+line);
            result.Add(new Placement{Model=f[0],X=a[0],Z=a[1],Sx=a[2],Sy=a[3],Sz=a[4],Yaw=a[5]});
        }
        if(result.Count==0)throw new InvalidOperationException("No landscape placements.");
        return result;
    }
    static void Fail(string msg){EditorUtility.DisplayDialog("Nordic Landscape v6",msg,"OK");}
}
