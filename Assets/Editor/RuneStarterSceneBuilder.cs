using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using System.IO;

public static class RuneStarterSceneBuilder
{
    private const string ScenePath = "Assets/Scenes/Rune_01_Nordic_Shore.unity";

    [MenuItem("Rune Remake/Build Starter Scene")]
    public static void Build()
    {
        if (!Directory.Exists("Assets/Scenes"))
            Directory.CreateDirectory("Assets/Scenes");

        Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        scene.name = "Rune_01_Nordic_Shore";

        Material grass = Mat("Mossy earth", new Color(0.19f, 0.24f, 0.17f));
        Material path = Mat("Worn earth path", new Color(0.30f, 0.25f, 0.18f));
        Material rock = Mat("Cold coastal stone", new Color(0.30f, 0.34f, 0.35f));
        Material wood = Mat("Weathered timber", new Color(0.25f, 0.15f, 0.09f));
        Material roof = Mat("Dark thatch", new Color(0.16f, 0.13f, 0.10f));
        Material leaves = Mat("Pine needles", new Color(0.10f, 0.19f, 0.14f));
        Material water = Mat("Deep fjord water", new Color(0.045f, 0.12f, 0.16f));
        Material iron = Mat("Dark iron", new Color(0.12f, 0.14f, 0.15f));
        Material fireMat = Mat("Fire core", new Color(1f, 0.32f, 0.06f), 0.0f, 0.0f, true);

        GameObject world = new GameObject("WORLD - Nordic Shore");
        GameObject terrain = new GameObject("Terrain & Ground"); terrain.transform.SetParent(world.transform);
        GameObject village = new GameObject("Village Buildings"); village.transform.SetParent(world.transform);
        GameObject nature = new GameObject("Nature & Rocks"); nature.transform.SetParent(world.transform);
        GameObject props = new GameObject("Props & Fires"); props.transform.SetParent(world.transform);

        // Main island ground and shoreline.
        Cube("Island ground", new Vector3(0, -0.65f, 4), new Vector3(42, 1.2f, 48), grass, terrain.transform);
        Cube("Fjord water", new Vector3(0, -1.15f, -23), new Vector3(70, 0.5f, 18), water, terrain.transform);
        Cube("Main winding path", new Vector3(0, -0.02f, 2), new Vector3(5.0f, 0.16f, 31), path, terrain.transform);
        Cube("Village square", new Vector3(0, 0.02f, 12), new Vector3(16, 0.18f, 11), path, terrain.transform);

        // Rocky ridge walls frame the playable area.
        for (int i = 0; i < 13; i++)
        {
            float z = -7 + i * 3.0f;
            RockCluster(nature.transform, new Vector3(-17f + Mathf.Sin(i * 1.7f), 1.0f, z), rock, 1.2f + (i % 3) * 0.45f);
            RockCluster(nature.transform, new Vector3(17f + Mathf.Cos(i * 1.3f), 1.2f, z + 1.1f), rock, 1.4f + (i % 2) * 0.5f);
        }
        RockCluster(nature.transform, new Vector3(-7, 2.2f, -13), rock, 2.3f);
        RockCluster(nature.transform, new Vector3(8, 2.0f, -14), rock, 2.5f);
        RockCluster(nature.transform, new Vector3(0, 1.6f, 23), rock, 2.1f);

        // Timber longhouse: intentionally assembled from editable primitives.
        BuildLonghouse(village.transform, new Vector3(5.5f, 0, 10), wood, roof);
        BuildSmallHut(village.transform, new Vector3(-6.2f, 0, 14), wood, roof);
        BuildSmallHut(village.transform, new Vector3(7.0f, 0, 18), wood, roof);

        // Simple dock and posts at the water's edge.
        Cube("Dock platform", new Vector3(0, -0.05f, -14.2f), new Vector3(7, 0.35f, 3.2f), wood, village.transform);
        for (int x = -3; x <= 3; x += 2)
            for (int z = -15; z <= -13; z += 2)
                Cylinder("Dock piling", new Vector3(x, -0.7f, z), new Vector3(0.22f, 1.7f, 0.22f), wood, village.transform);

        // Pine trees in small groups.
        Vector3[] treePositions = {
            new Vector3(-12,0,5), new Vector3(-13,0,10), new Vector3(-11,0,18),
            new Vector3(13,0,4), new Vector3(14,0,13), new Vector3(-9,0,-5),
            new Vector3(10,0,-5), new Vector3(12,0,22), new Vector3(-14,0,23)
        };
        foreach (Vector3 p in treePositions) BuildPine(nature.transform, p, wood, leaves);

        // Fire pits, torch stands, barrels and crates.
        BuildFire(props.transform, new Vector3(-1.8f, 0, 11.2f), iron, fireMat);
        BuildTorch(props.transform, new Vector3(3.2f, 0, 5.0f), wood, fireMat);
        BuildTorch(props.transform, new Vector3(-3.2f, 0, 5.0f), wood, fireMat);
        Cube("Supply crate A", new Vector3(-4.5f, 0.55f, 8), new Vector3(1.0f, 1.0f, 1.0f), wood, props.transform);
        Cube("Supply crate B", new Vector3(-5.6f, 0.45f, 8.5f), new Vector3(0.8f, 0.8f, 0.8f), wood, props.transform);
        Cylinder("Ale barrel", new Vector3(4.2f, 0.65f, 7.1f), new Vector3(0.55f, 0.65f, 0.55f), wood, props.transform);

        // Player start.
        GameObject player = GameObject.CreatePrimitive(PrimitiveType.Capsule);
        player.name = "PLAYER - Replace with character model";
        player.transform.position = new Vector3(0, 1.1f, -1.5f);
        player.transform.localScale = new Vector3(0.75f, 1.0f, 0.75f);
        player.GetComponent<Renderer>().sharedMaterial = Mat("Player placeholder", new Color(0.35f, 0.39f, 0.42f));
        Collider oldCollider = player.GetComponent<Collider>();
        Object.DestroyImmediate(oldCollider);
        CharacterController cc = player.AddComponent<CharacterController>();
        cc.height = 2.0f; cc.radius = 0.38f; cc.center = new Vector3(0, 0, 0);
        RuneThirdPersonController controller = player.AddComponent<RuneThirdPersonController>();

        GameObject cameraObject = new GameObject("Main Camera");
        cameraObject.tag = "MainCamera";
        Camera cam = cameraObject.AddComponent<Camera>();
        cam.fieldOfView = 65;
        cameraObject.AddComponent<AudioListener>();
        controller.cameraTransform = cameraObject.transform;
        cameraObject.transform.position = new Vector3(0, 3, -7);

        // Lighting and atmosphere.
        GameObject sun = new GameObject("Sun - Overcast Nordic light");
        Light sunLight = sun.AddComponent<Light>();
        sunLight.type = LightType.Directional;
        sunLight.intensity = 1.15f;
        sunLight.color = new Color(0.78f, 0.84f, 0.9f);
        sun.transform.rotation = Quaternion.Euler(38, -28, 0);
        RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
        RenderSettings.ambientLight = new Color(0.30f, 0.34f, 0.38f);
        RenderSettings.fog = true;
        RenderSettings.fogColor = new Color(0.43f, 0.50f, 0.54f);
        RenderSettings.fogMode = FogMode.Exponential;
        RenderSettings.fogDensity = 0.012f;
        Camera.main.backgroundColor = new Color(0.34f, 0.43f, 0.49f);

        EditorSceneManager.SaveScene(scene, ScenePath);
        AssetDatabase.SaveAssets();
        Selection.activeGameObject = player;
        EditorUtility.DisplayDialog("Rune Remake", "Starter scene created:\n" + ScenePath +
            "\n\nOpen it and press Play. Hold right mouse button to look around.", "OK");
    }

    static Material Mat(string name, Color color, float metallic = 0f, float smoothness = 0.15f, bool emission = false)
    {
        string folder = "Assets/Materials";
        if (!Directory.Exists(folder)) Directory.CreateDirectory(folder);
        string path = folder + "/" + name.Replace(" ", "_") + ".mat";
        Material m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (m == null)
        {
            Shader shader = Shader.Find("Standard");
            if (shader == null) shader = Shader.Find("Universal Render Pipeline/Lit");
            m = new Material(shader);
            AssetDatabase.CreateAsset(m, path);
        }
        m.name = name;
        if (m.HasProperty("_Color")) m.color = color;
        if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", color);
        if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", metallic);
        if (m.HasProperty("_Glossiness")) m.SetFloat("_Glossiness", smoothness);
        if (emission && m.HasProperty("_EmissionColor"))
        {
            m.EnableKeyword("_EMISSION");
            m.SetColor("_EmissionColor", color * 2.5f);
        }
        EditorUtility.SetDirty(m);
        return m;
    }

    static GameObject Cube(string name, Vector3 pos, Vector3 scale, Material mat, Transform parent)
    {
        GameObject g = GameObject.CreatePrimitive(PrimitiveType.Cube);
        g.name = name; g.transform.SetParent(parent); g.transform.position = pos; g.transform.localScale = scale;
        g.GetComponent<Renderer>().sharedMaterial = mat; return g;
    }

    static GameObject Cylinder(string name, Vector3 pos, Vector3 scale, Material mat, Transform parent)
    {
        GameObject g = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        g.name = name; g.transform.SetParent(parent); g.transform.position = pos; g.transform.localScale = scale;
        g.GetComponent<Renderer>().sharedMaterial = mat; return g;
    }

    static void RockCluster(Transform parent, Vector3 center, Material mat, float size)
    {
        for (int i = 0; i < 4; i++)
        {
            GameObject r = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            r.name = "Rock - editable";
            r.transform.SetParent(parent);
            r.transform.position = center + new Vector3((i - 1.5f) * size * 0.48f, Random.Range(-0.1f, 0.5f), Random.Range(-0.45f, 0.45f) * size);
            r.transform.localScale = new Vector3(size * Random.Range(0.65f, 1.15f), size * Random.Range(0.55f, 1.1f), size * Random.Range(0.7f, 1.2f));
            r.transform.rotation = Quaternion.Euler(Random.Range(-18,18), Random.Range(0,360), Random.Range(-15,15));
            r.GetComponent<Renderer>().sharedMaterial = mat;
        }
    }

    static void BuildPine(Transform parent, Vector3 p, Material trunk, Material needles)
    {
        Cylinder("Pine trunk", p + Vector3.up * 1.4f, new Vector3(0.28f, 1.4f, 0.28f), trunk, parent);
        for (int i = 0; i < 3; i++)
        {
            GameObject crown = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            crown.name = "Pine crown - editable";
            crown.transform.SetParent(parent);
            crown.transform.position = p + Vector3.up * (2.0f + i * 1.0f);
            crown.transform.localScale = new Vector3(2.5f - i * 0.55f, 1.25f, 2.5f - i * 0.55f);
            crown.transform.rotation = Quaternion.Euler(0, Random.Range(0,360), 0);
            crown.GetComponent<Renderer>().sharedMaterial = needles;
        }
    }

    static void BuildLonghouse(Transform parent, Vector3 p, Material wood, Material roof)
    {
        Cube("Longhouse walls", p + new Vector3(0,1.5f,0), new Vector3(7,3,5), wood, parent);
        Cube("Longhouse roof", p + new Vector3(0,3.5f,0), new Vector3(8,0.35f,6), roof, parent);
        for (int x = -3; x <= 3; x += 2)
        {
            Cylinder("Longhouse support post", p + new Vector3(x,1.5f,-2.55f), new Vector3(0.18f,1.5f,0.18f), roof, parent);
            Cylinder("Longhouse support post", p + new Vector3(x,1.5f,2.55f), new Vector3(0.18f,1.5f,0.18f), roof, parent);
        }
        Cube("Longhouse doorway", p + new Vector3(0,1.0f,-2.56f), new Vector3(1.25f,2.0f,0.12f), roof, parent);
    }

    static void BuildSmallHut(Transform parent, Vector3 p, Material wood, Material roof)
    {
        Cube("Hut walls", p + new Vector3(0,1.0f,0), new Vector3(4,2,3.5f), wood, parent);
        Cube("Hut roof", p + new Vector3(0,2.2f,0), new Vector3(4.8f,0.3f,4.2f), roof, parent);
        Cube("Hut door", p + new Vector3(0,0.85f,-1.8f), new Vector3(0.9f,1.7f,0.12f), roof, parent);
    }

    static void BuildFire(Transform parent, Vector3 p, Material iron, Material flame)
    {
        Cylinder("Fire bowl", p + Vector3.up * 0.35f, new Vector3(0.85f,0.18f,0.85f), iron, parent);
        GameObject glow = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        glow.name = "Fire - placeholder flame"; glow.transform.SetParent(parent);
        glow.transform.position = p + Vector3.up * 0.85f; glow.transform.localScale = new Vector3(0.55f,0.9f,0.55f);
        glow.GetComponent<Renderer>().sharedMaterial = flame;
        Object.DestroyImmediate(glow.GetComponent<Collider>());
        Light light = new GameObject("Firelight").AddComponent<Light>();
        light.transform.SetParent(parent); light.transform.position = p + Vector3.up * 1.0f;
        light.type = LightType.Point; light.range = 9; light.intensity = 2.2f;
        light.color = new Color(1f,0.43f,0.16f);
    }

    static void BuildTorch(Transform parent, Vector3 p, Material wood, Material flame)
    {
        Cylinder("Torch pole", p + Vector3.up * 1.2f, new Vector3(0.12f,1.2f,0.12f), wood, parent);
        GameObject tip = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        tip.name = "Torch flame"; tip.transform.SetParent(parent);
        tip.transform.position = p + Vector3.up * 2.45f; tip.transform.localScale = Vector3.one * 0.28f;
        tip.GetComponent<Renderer>().sharedMaterial = flame;
        Object.DestroyImmediate(tip.GetComponent<Collider>());
        Light l = new GameObject("Torch light").AddComponent<Light>();
        l.transform.SetParent(parent); l.transform.position = tip.transform.position;
        l.type = LightType.Point; l.range = 6; l.intensity = 1.5f; l.color = new Color(1f,0.48f,0.2f);
    }
}
