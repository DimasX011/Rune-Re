using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using System.IO;

// Rune Environment Upgrade v4 — roof clearance and procedural tiling albedo textures.
 // Unity 6.x compatible editor generator.
public static class RuneEnvironmentUpgrade
{
    [MenuItem("Rune Remake/Upgrade Environment - Detailed Nordic Village")]
    public static void Upgrade()
    {
        if (EditorApplication.isPlaying) { EditorUtility.DisplayDialog("Rune Remake", "Останови Play Mode перед обновлением.", "OK"); return; }
        GameObject old = GameObject.Find("WORLD - Nordic Shore"); if (old != null) old.SetActive(false);
        GameObject prev = GameObject.Find("WORLD - Detailed Nordic Village"); if (prev != null) Object.DestroyImmediate(prev);
        GameObject world = new GameObject("WORLD - Detailed Nordic Village");
        Transform terrain = Group("01 - Terrain & paths", world.transform), cliffs = Group("02 - Cliffs & boulders", world.transform), buildings = Group("03 - Viking buildings", world.transform), forest = Group("04 - Pine forest", world.transform), props = Group("05 - Village props", world.transform);

        Material moss = Mat("Nordic moss", new Color(.22f,.27f,.19f)), dirt = Mat("Packed earth", new Color(.29f,.24f,.17f)), stone = Mat("Weathered granite", new Color(.31f,.35f,.36f)), timber = Mat("Aged pine timber", new Color(.25f,.145f,.085f)), cut = Mat("Cut timber", new Color(.43f,.29f,.17f)), thatch = Mat("Dark turf roof", new Color(.14f,.17f,.12f)), pineA = Mat("Pine dark", new Color(.075f,.15f,.115f)), pineB = Mat("Pine mid", new Color(.11f,.21f,.15f)), water = Mat("Fjord water", new Color(.035f,.105f,.14f)), iron = Mat("Forged iron", new Color(.105f,.12f,.13f));

        GameObject land = new GameObject("Uneven mossy island terrain"); land.transform.SetParent(terrain); land.transform.position = new Vector3(0,-.12f,3);
        Mesh tm = TerrainMesh(48,52,48,52); land.AddComponent<MeshFilter>().sharedMesh=tm; land.AddComponent<MeshRenderer>().sharedMaterial=moss; land.AddComponent<MeshCollider>().sharedMesh=tm;
        Cube("Fjord surface",new Vector3(0,-1.15f,-25),new Vector3(75,.45f,22),water,terrain);
        Cube("Pebble beach",new Vector3(0,-.04f,-13.5f),new Vector3(25,.16f,5.5f),dirt,terrain);
        for(int i=0;i<10;i++){float z=-7+i*2.4f,x=Mathf.Sin(i*.42f)*1.7f; Cube("Winding path section",new Vector3(x,.02f,z),new Vector3(4.1f,.12f,2.8f),dirt,terrain);}
        Cube("Village square",new Vector3(0,.04f,11.7f),new Vector3(15,.14f,9),dirt,terrain);

        for(int i=0;i<18;i++){float z=-9+i*2f; Rock(cliffs,new Vector3(-19+Mathf.Sin(i*1.6f),.55f,z),stone,Random.Range(1.7f,3f)); Rock(cliffs,new Vector3(19+Mathf.Cos(i*1.2f),.65f,z+.6f),stone,Random.Range(1.8f,3.2f));}
        Rock(cliffs,new Vector3(-8,1,-12),stone,3.3f); Rock(cliffs,new Vector3(8,1.1f,-12),stone,3.8f); Rock(cliffs,new Vector3(-13,1.4f,23),stone,3.6f); Rock(cliffs,new Vector3(13,1.4f,24),stone,3.4f);

        Longhouse(buildings,new Vector3(5.4f,0,9.5f),timber,cut,thatch);
        Hut(buildings,new Vector3(-6.2f,0,14),timber,cut,thatch); Hut(buildings,new Vector3(7.6f,0,18),timber,cut,thatch);
        Dock(buildings,timber,cut);
        Vector3[] trees={new Vector3(-13,0,4),new Vector3(-14,0,10),new Vector3(-11,0,20),new Vector3(14,0,3),new Vector3(14,0,13),new Vector3(-10,0,-5),new Vector3(11,0,-5),new Vector3(12,0,23),new Vector3(-16,0,25),new Vector3(-8,0,27),new Vector3(17,0,28),new Vector3(16,0,-2)};
        for(int i=0;i<trees.Length;i++) Pine(forest,trees[i],timber,pineA,pineB,.85f+(i%4)*.12f);
        Fence(props,timber,new Vector3(-9.5f,0,8),5.5f); Fire(props,new Vector3(-1.7f,0,10.6f),iron); Torch(props,new Vector3(2,0,5.3f),timber,iron); Torch(props,new Vector3(-3.4f,0,5.3f),timber,iron); Crate(props,new Vector3(-4.7f,0,8.2f),timber,cut); Barrel(props,new Vector3(4.2f,0,6.5f),timber,iron);
        for(int i=0;i<28;i++){Vector3 q=new Vector3(Random.Range(-15f,15f),.05f,Random.Range(-10f,25f)); if(Mathf.Abs(q.x)<5&&q.z>0&&q.z<18)continue; Primitive(PrimitiveType.Sphere,"Small scattered stone",q,new Vector3(Random.Range(.18f,.5f),Random.Range(.12f,.3f),Random.Range(.2f,.55f)),stone,props);}
        Light sun=Object.FindAnyObjectByType<Light>(); if (sun != null && sun.type == LightType.Directional){sun.intensity=1.05f;sun.color=new Color(.78f,.84f,.92f);sun.transform.rotation=Quaternion.Euler(32,-35,0);}
        RenderSettings.ambientLight=new Color(.34f,.37f,.4f); RenderSettings.fog=true; RenderSettings.fogColor=new Color(.48f,.55f,.59f); RenderSettings.fogMode=FogMode.Exponential; RenderSettings.fogDensity=.009f;
        EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene()); EditorSceneManager.SaveScene(SceneManager.GetActiveScene()); Selection.activeGameObject=world;
        EditorUtility.DisplayDialog("Rune Remake","Детализированное окружение добавлено. Старая блок-аут сцена отключена, но сохранена в Hierarchy.","OK");
    }
    static Transform Group(string n,Transform p){GameObject g=new GameObject(n);g.transform.SetParent(p);return g.transform;}

    static Material Mat(string n,Color c)
    {
        string d="Assets/Materials";
        if (Directory.Exists(d) == false) Directory.CreateDirectory(d);
        string path=d+"/"+n.Replace(" ","_")+".mat";
        Material m=AssetDatabase.LoadAssetAtPath<Material>(path);
        if (m == null)
        {
            Shader s=Shader.Find("Universal Render Pipeline/Lit");
            if (s == null) s=Shader.Find("Standard");
            m=new Material(s);
            AssetDatabase.CreateAsset(m,path);
        }
        if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor",Color.white);
        if (m.HasProperty("_Color")) m.color=Color.white;

        string texDir="Assets/Textures";
        if (Directory.Exists(texDir) == false) Directory.CreateDirectory(texDir);
        string texPath=texDir+"/"+n.Replace(" ","_")+"_Albedo.asset";
        Texture2D tex=AssetDatabase.LoadAssetAtPath<Texture2D>(texPath);
        if (tex == null)
        {
            tex=MakeProceduralTexture(n,c);
            AssetDatabase.CreateAsset(tex,texPath);
        }
        tex.wrapMode=TextureWrapMode.Repeat;
        tex.filterMode=FilterMode.Bilinear;
        if (m.HasProperty("_BaseMap")) m.SetTexture("_BaseMap",tex);
        if (m.HasProperty("_MainTex")) m.SetTexture("_MainTex",tex);
        EditorUtility.SetDirty(m);
        return m;
    }

    static Texture2D MakeProceduralTexture(string materialName,Color baseColor)
    {
        const int size=256;
        Texture2D tex=new Texture2D(size,size,TextureFormat.RGBA32,false,true);
        tex.name=materialName.Replace(" ","_")+"_GeneratedAlbedo";
        bool wood=materialName.ToLower().Contains("timber") || materialName.ToLower().Contains("pine timber") || materialName.ToLower().Contains("cut");
        bool roof=materialName.ToLower().Contains("roof") || materialName.ToLower().Contains("turf");
        bool stone=materialName.ToLower().Contains("granite") || materialName.ToLower().Contains("stone");
        for(int y=0;y<size;y++)
        for(int x=0;x<size;x++)
        {
            float u=(float)x/size, v=(float)y/size;
            float n1=Mathf.PerlinNoise(u*(wood?7f:18f)+2.7f,v*(wood?2.2f:18f)+4.1f);
            float n2=Mathf.PerlinNoise(u*47f+11f,v*39f+5f);
            float streak=wood ? Mathf.PerlinNoise(u*36f, v*3.5f) : n1;
            float value=wood ? .72f+streak*.42f+(n2-.5f)*.10f :
                        roof ? .60f+n1*.52f+(n2-.5f)*.16f :
                        stone ? .68f+n1*.45f+(n2-.5f)*.22f :
                                .72f+n1*.48f+(n2-.5f)*.18f;
            Color col=baseColor*value;
            if (wood)
            {
                float grain=Mathf.PerlinNoise(u*95f,v*5f);
                col*=.88f+grain*.22f;
                if (grain<.22f) col*=.72f;
            }
            if (roof && n2>.82f) col*=.72f;
            col.a=1;
            tex.SetPixel(x,y,col);
        }
        tex.Apply(true,true);
        return tex;
    }
    static GameObject Primitive(PrimitiveType t,string n,Vector3 p,Vector3 s,Material m,Transform parent){GameObject g=GameObject.CreatePrimitive(t);g.name=n;g.transform.SetParent(parent);g.transform.position=p;g.transform.localScale=s;if (m != null) g.GetComponent<Renderer>().sharedMaterial = m;return g;}
    static GameObject Cube(string n,Vector3 p,Vector3 s,Material m,Transform par){return Primitive(PrimitiveType.Cube,n,p,s,m,par);}
    static Mesh TerrainMesh(int nx,int nz,float w,float d){Vector3[] v=new Vector3[(nx+1)*(nz+1)];int[] tr=new int[nx*nz*6];for(int z=0;z<=nz;z++)for(int x=0;x<=nx;x++){float px=((float)x/nx-.5f)*w,pz=((float)z/nz-.5f)*d;float h=(Mathf.PerlinNoise((px+80)*.095f,(pz+30)*.095f)-.5f)*1.0f;float flat=Mathf.Clamp01(1-Mathf.Abs(px)/12)*Mathf.Clamp01(1-Mathf.Abs(pz-8)/13);h*=1-flat*.88f;v[z*(nx+1)+x]=new Vector3(px,h,pz);}int k=0;for(int z=0;z<nz;z++)for(int x=0;x<nx;x++){int i=z*(nx+1)+x;tr[k++]=i;tr[k++]=i+nx+1;tr[k++]=i+1;tr[k++]=i+1;tr[k++]=i+nx+1;tr[k++]=i+nx+2;}Mesh m=new Mesh();m.name="Procedural Nordic terrain";m.vertices=v;m.triangles=tr;m.RecalculateNormals();return m;}
    static void Rock(Transform p,Vector3 pos,Material mat,float s){GameObject g=Primitive(PrimitiveType.Sphere,"Irregular granite boulder",pos,Vector3.one*s,mat,p);Mesh mesh=Object.Instantiate(g.GetComponent<MeshFilter>().sharedMesh);Vector3[] v=mesh.vertices;for(int i=0;i<v.Length;i++){float n=Mathf.PerlinNoise(v[i].x*5+pos.x,v[i].z*5+pos.z);v[i].x*=1+(n-.5f)*.32f;v[i].y*=1+(Mathf.PerlinNoise(v[i].y*4,v[i].x*4)-.5f)*.38f;v[i].z*=1+(n-.5f)*.28f;}mesh.vertices=v;mesh.RecalculateNormals();g.GetComponent<MeshFilter>().sharedMesh=mesh;g.transform.localScale=new Vector3(s*Random.Range(.8f,1.25f),s*Random.Range(.65f,1.05f),s*Random.Range(.8f,1.3f));g.transform.rotation=Quaternion.Euler(Random.Range(-12,12),Random.Range(0,360),Random.Range(-12,12));}

    static void Longhouse(Transform p,Vector3 o,Material wood,Material end,Material roof)
    {
        // Wall top is deliberately below the roof eaves to prevent mesh intersection.
        Cube("Longhouse walls",o+new Vector3(0,1.025f,0),new Vector3(7.4f,2.05f,5.2f),wood,p);
        Cube("Roof left slope",o+new Vector3(-1.65f,3.25f,0),new Vector3(4.2f,.30f,6.25f),roof,p).transform.rotation=Quaternion.Euler(0,0,28);
        Cube("Roof right slope",o+new Vector3(1.65f,3.25f,0),new Vector3(4.2f,.30f,6.25f),roof,p).transform.rotation=Quaternion.Euler(0,0,-28);
        Cube("Roof ridge beam",o+new Vector3(0,4.15f,0),new Vector3(.38f,.42f,6.5f),end,p);
        foreach(float x in new float[]{-3.45f,3.45f})
        foreach(float z in new float[]{-2.45f,2.45f})
            Cube("Heavy corner timber",o+new Vector3(x,1.02f,z),new Vector3(.34f,2.02f,.34f),end,p);
        for(int y=0;y<5;y++)
        {
            float yy=.30f+y*.40f;
            Cube("Front log course",o+new Vector3(0,yy,-2.63f),new Vector3(6.8f,.12f,.16f),end,p);
            Cube("Rear log course",o+new Vector3(0,yy,2.63f),new Vector3(6.8f,.12f,.16f),end,p);
        }
        Cube("Entrance door",o+new Vector3(0,.92f,-2.68f),new Vector3(1.25f,1.84f,.16f),roof,p);
        foreach(float x in new float[]{-2.3f,2.3f})
            Cube("Dark window opening",o+new Vector3(x,1.48f,-2.69f),new Vector3(.65f,.48f,.08f),roof,p);
    }
    static void Hut(Transform p,Vector3 o,Material wood,Material end,Material roof)
    {
        Cube("Hut walls",o+new Vector3(0,.85f,0),new Vector3(4.2f,1.7f,3.5f),wood,p);
        Cube("Hut roof left",o+new Vector3(-.9f,2.48f,0),new Vector3(2.7f,.25f,4.25f),roof,p).transform.rotation=Quaternion.Euler(0,0,27);
        Cube("Hut roof right",o+new Vector3(.9f,2.48f,0),new Vector3(2.7f,.25f,4.25f),roof,p).transform.rotation=Quaternion.Euler(0,0,-27);
        Cube("Hut door",o+new Vector3(0,.78f,-1.8f),new Vector3(.85f,1.56f,.12f),end,p);
    }
    static void Dock(Transform p,Material wood,Material end){Cube("Dock platform",new Vector3(0,-.02f,-14.4f),new Vector3(7.8f,.32f,3.7f),wood,p);for(int x=-3;x<=3;x+=2)for(int z=-16;z<=-13;z+=2)Primitive(PrimitiveType.Cylinder,"Dock piling",new Vector3(x,-.72f,z),new Vector3(.24f,1.55f,.24f),end,p);for(int i=0;i<9;i++)Cube("Individual dock plank",new Vector3(-3.4f+i*.85f,.17f,-14.4f),new Vector3(.78f,.08f,3.55f),end,p);}
    static Mesh Cone(float height,float radius){int n=16;Vector3[] v=new Vector3[n+1];int[] t=new int[n*3];v[0]=new Vector3(0,height,0);for(int i=0;i<n;i++){float a=2*Mathf.PI*i/n;v[i+1]=new Vector3(Mathf.Cos(a)*radius,0,Mathf.Sin(a)*radius);}for(int i=0;i<n;i++){int k=i*3;t[k]=0;t[k+1]=(i+1)%n+1;t[k+2]=i+1;}Mesh m=new Mesh();m.vertices=v;m.triangles=t;m.RecalculateNormals();return m;}
    static void Pine(Transform p,Vector3 o,Material trunk,Material a,Material b,float s){Primitive(PrimitiveType.Cylinder,"Pine trunk",o+Vector3.up*1.3f*s,new Vector3(.32f*s,1.3f*s,.32f*s),trunk,p);for(int i=0;i<4;i++){GameObject c=new GameObject("Layered pine crown");c.transform.SetParent(p);c.transform.position=o+Vector3.up*(2+i*.72f)*s;c.AddComponent<MeshFilter>().sharedMesh=Cone(1.65f*s,(1.5f-i*.25f)*s);c.AddComponent<MeshRenderer>().sharedMaterial=i%2==0?a:b;}for(int i=0;i<4;i++){float angle=i*90;GameObject r=Primitive(PrimitiveType.Cube,"Exposed pine root",o+Quaternion.Euler(0,angle,0)*new Vector3(.42f*s,.1f,0),new Vector3(.9f*s,.18f*s,.2f*s),trunk,p);r.transform.rotation=Quaternion.Euler(0,angle,12);}}
    static void Fence(Transform p,Material wood,Vector3 o,float length){for(int i=0;i<5;i++)Primitive(PrimitiveType.Cylinder,"Fence post",o+new Vector3(-length/2+i*length/4,.8f,0),new Vector3(.13f,.8f,.13f),wood,p);Cube("Fence upper rail",o+new Vector3(0,1.25f,0),new Vector3(length,.16f,.18f),wood,p);Cube("Fence lower rail",o+new Vector3(0,.65f,0),new Vector3(length,.16f,.18f),wood,p);}
    static void Fire(Transform p,Vector3 o,Material iron){Primitive(PrimitiveType.Cylinder,"Iron fire bowl",o+Vector3.up*.28f,new Vector3(.95f,.18f,.95f),iron,p);for(int i=0;i<5;i++){GameObject log=Primitive(PrimitiveType.Cylinder,"Firewood",o+Vector3.up*.52f,new Vector3(.12f,.65f,.12f),iron,p);log.transform.rotation=Quaternion.Euler(0,i*36,90);}GameObject f=Primitive(PrimitiveType.Sphere,"Fire glow",o+Vector3.up*.9f,new Vector3(.45f,.8f,.45f),Mat("Ember orange",new Color(1,.27f,.035f)),p);Object.DestroyImmediate(f.GetComponent<Collider>());Light l=new GameObject("Firelight").AddComponent<Light>();l.transform.SetParent(p);l.transform.position=o+Vector3.up*1.1f;l.type=LightType.Point;l.range=10;l.intensity=2.3f;l.color=new Color(1,.42f,.15f);}
    static void Torch(Transform p,Vector3 o,Material wood,Material iron){Primitive(PrimitiveType.Cylinder,"Torch shaft",o+Vector3.up,new Vector3(.12f,1,.12f),wood,p);Primitive(PrimitiveType.Cylinder,"Torch basket",o+Vector3.up*2,new Vector3(.2f,.2f,.2f),iron,p);GameObject f=Primitive(PrimitiveType.Sphere,"Torch ember",o+Vector3.up*2.25f,Vector3.one*.22f,Mat("Torch amber",new Color(1,.35f,.04f)),p);Object.DestroyImmediate(f.GetComponent<Collider>());Light l=new GameObject("Torch light").AddComponent<Light>();l.transform.SetParent(p);l.transform.position=o+Vector3.up*2.3f;l.range=7;l.intensity=1.6f;l.color=new Color(1,.48f,.2f);}
    static void Crate(Transform p,Vector3 o,Material wood,Material trim){Cube("Supply crate",o+Vector3.up*.45f,new Vector3(.95f,.9f,.95f),wood,p);for(int i=-1;i<=1;i++)Cube("Crate front slat",o+new Vector3(i*.28f,.45f,-.49f),new Vector3(.08f,.78f,.06f),trim,p);}
    static void Barrel(Transform p,Vector3 o,Material wood,Material iron){Primitive(PrimitiveType.Cylinder,"Oak barrel",o+Vector3.up*.58f,new Vector3(.58f,.58f,.58f),wood,p);for(int y=0;y<3;y++)Primitive(PrimitiveType.Cylinder,"Barrel iron hoop",o+Vector3.up*(.22f+y*.36f),new Vector3(.61f,.035f,.61f),iron,p);}
}
