using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

public static class NordicArchitectureV5
{
    const string AssetsRoot = "Assets/NordicArchitectureV5";
    const string WorldName = "WORLD - Detailed Nordic Village";
    const string BuildingsName = "03 - Viking buildings";
    const string NewName = "V5 - Detailed houses";
    const string ArchiveName = "V5 - Archived v4 houses";
    static readonly string[] SurfaceNames = { "Timber", "Trim", "Shingle", "Stone", "Iron" };
    static readonly HashSet<string> LegacyNames = new HashSet<string> {
        "Longhouse walls", "Hut walls", "Roof left slope", "Roof right slope", "Roof ridge",
        "Roof ridge beam", "Heavy corner timber", "Front log course", "Rear log course",
        "Entrance door", "Dark window opening", "Hut roof left", "Hut roof right", "Hut door"
    };

    [MenuItem("Rune Remake/Architecture v5/Build or activate detailed houses")]
    public static void Build()
    {
        Transform buildings = Locate();
        if (buildings == null) return;
        Transform existing = buildings.Find(NewName);
        Transform archive = buildings.Find(ArchiveName);
        if (existing != null && archive != null)
        {
            Toggle(existing, archive, true);
            return;
        }
        if (existing != null || archive != null)
        {
            Fail("Найдена только одна группа v5. Во избежание потери изменений операция остановлена.");
            return;
        }

        List<Transform> originals = new List<Transform>();
        List<Transform> walls = new List<Transform>();
        foreach (Transform child in buildings)
        {
            if (LegacyNames.Contains(child.name)) originals.Add(child);
            if (child.name == "Longhouse walls" || child.name == "Hut walls") walls.Add(child);
        }
        int longCount = 0;
        foreach (Transform wall in walls) if (wall.name == "Longhouse walls") longCount++;
        if (walls.Count != 3 || longCount != 1)
        {
            Fail("Ожидались один Longhouse walls и два Hut walls в группе v4. Ничего не изменено. Если постройки переименованы, пришли скрин Hierarchy.");
            return;
        }

        GameObject longModel = AssetDatabase.LoadAssetAtPath<GameObject>(AssetsRoot + "/Models/Nordic_Longhouse.fbx");
        GameObject hutModel = AssetDatabase.LoadAssetAtPath<GameObject>(AssetsRoot + "/Models/Nordic_Hut.fbx");
        if (longModel == null || hutModel == null)
        {
            Fail("FBX не найдены. Проверь, что скопирована вся папка NordicArchitectureV5.");
            return;
        }
        Dictionary<string, Material> materials;
        try { materials = PrepareMaterials(); }
        catch (Exception ex) { Debug.LogException(ex); Fail("Не удалось создать материалы. Старые постройки не изменены."); return; }

        Undo.IncrementCurrentGroup();
        int group = Undo.GetCurrentGroup();
        Undo.SetCurrentGroupName("Build Nordic Architecture v5");
        GameObject stage = null;
        try
        {
            stage = new GameObject(NewName);
            stage.transform.SetParent(buildings, false);
            // Register parent first; subsequent objects and changes are individually registered.
            Undo.RegisterCreatedObjectUndo(stage, "Create v5 group");
            int hutIndex = 0;
            foreach (Transform wall in walls)
            {
                bool isLong = wall.name == "Longhouse walls";
                Vector3 o = wall.TransformPoint(new Vector3(0, -.5f, 0));
                string name = isLong ? "Longhouse - editable" : "Hut " + (++hutIndex) + " - editable";
                BuildHouse(stage.transform, name, isLong ? longModel : hutModel, o, wall.rotation, materials);
            }

            // Only after all models are created successfully move the old house pieces.
            GameObject oldGroup = new GameObject(ArchiveName);
            oldGroup.transform.SetParent(buildings, false);
            Undo.RegisterCreatedObjectUndo(oldGroup, "Archive original buildings");
            foreach (Transform child in originals)
                Undo.SetTransformParent(child, oldGroup.transform, "Archive v4 part");
            Undo.RecordObject(oldGroup, "Hide archived houses");
            oldGroup.SetActive(false);
            EditorSceneManager.MarkSceneDirty(buildings.gameObject.scene);
            Undo.CollapseUndoOperations(group);
            Selection.activeGameObject = stage;
            EditorUtility.DisplayDialog("Nordic Architecture v5",
                "Построены три дома. Старые элементы сохранены в архивной группе.\nПроверь Game и сохрани сцену (Ctrl+S).", "OK");
        }
        catch (Exception ex)
        {
            Debug.LogException(ex);
            Undo.RevertAllDownToGroup(group);
            Fail("Импорт не завершён. Изменения сцены отменены; подробности в Console.");
        }
    }

    [MenuItem("Rune Remake/Architecture v5/Restore v4 houses")]
    public static void Restore()
    {
        Transform buildings = Locate();
        if (buildings == null) return;
        Transform modern = buildings.Find(NewName);
        Transform archive = buildings.Find(ArchiveName);
        if (modern == null || archive == null) { Fail("Архив v5 не найден."); return; }
        Toggle(modern, archive, false);
    }

    static Transform Locate()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            Fail("Останови Play Mode."); return null;
        }
        Scene scene = SceneManager.GetActiveScene();
        if (!scene.IsValid() || !scene.isLoaded)
        {
            Fail("Открой сцену поселения."); return null;
        }
        foreach (GameObject root in scene.GetRootGameObjects())
        {
            if (root.name != WorldName || !root.activeInHierarchy) continue;
            Transform found = root.transform.Find(BuildingsName);
            if (found != null && found.gameObject.activeInHierarchy) return found;
        }
        Fail("Не найдена активная группа WORLD - Detailed Nordic Village / 03 - Viking buildings. Открой сцену после применения v4.");
        return null;
    }

    static void Toggle(Transform modern, Transform archive, bool useV5)
    {
        Undo.RecordObjects(new Object[] { modern.gameObject, archive.gameObject }, "Switch architecture version");
        modern.gameObject.SetActive(useV5);
        archive.gameObject.SetActive(!useV5);
        EditorSceneManager.MarkSceneDirty(modern.gameObject.scene);
        Selection.activeGameObject = useV5 ? modern.gameObject : archive.gameObject;
    }

    static void BuildHouse(Transform parent, string name, GameObject model, Vector3 position, Quaternion rotation,
        Dictionary<string, Material> materials)
    {
        GameObject pivot = new GameObject(name);
        pivot.transform.SetParent(parent, false);
        pivot.transform.SetPositionAndRotation(position, rotation);
        Undo.RegisterCreatedObjectUndo(pivot, "Create house root");
        GameObject instance = PrefabUtility.InstantiatePrefab(model, pivot.transform) as GameObject;
        if (instance == null) throw new InvalidOperationException("Unable to instantiate " + model.name);
        Undo.RegisterCreatedObjectUndo(instance, "Import house model");
        if (PrefabUtility.IsPartOfPrefabInstance(instance))
            PrefabUtility.UnpackPrefabInstance(instance, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
        instance.name = "Geometry - FBX";
        // FBX import handles Blender's up-axis and unit conversion. The entrance should face negative local Z
        // (the original buildings did). Detect its actual direction rather than assuming FBX handedness.
        Transform door = null;
        foreach (Transform t in instance.GetComponentsInChildren<Transform>(true))
            if (t.name.StartsWith("DOOR_", StringComparison.OrdinalIgnoreCase)) { door = t; break; }
        if (door != null)
        {
            Vector3 local = pivot.transform.InverseTransformPoint(door.position);
            if (local.z > 0)
                instance.transform.localRotation = Quaternion.Euler(0, 180, 0) * instance.transform.localRotation;
        }

        MeshRenderer[] renderers = instance.GetComponentsInChildren<MeshRenderer>(true);
        if (renderers.Length < 25)
            throw new InvalidOperationException("Unexpected FBX mesh hierarchy: " + model.name);

        // Guard accidental scale errors. Imported roof width must be roughly the designed width.
        // Use actual mesh vertices/bounds in pivot space, which works with rotated FBX roots.
        Bounds bounds = LocalBounds(pivot.transform, renderers);
        float expected = model.name.Contains("Longhouse") ? 8.24f : 4.84f;
        if (bounds.size.x < expected * .8f || bounds.size.x > expected * 1.25f)
            throw new InvalidOperationException("Unexpected model width " + bounds.size.x + " m: " + model.name);

        foreach (MeshRenderer renderer in renderers)
        {
            Material[] original = renderer.sharedMaterials;
            Material[] replacement = new Material[Math.Max(1, original.Length)];
            for (int i = 0; i < replacement.Length; i++)
            {
                string src = i < original.Length && original[i] != null ? original[i].name : "";
                replacement[i] = materials[ResolveSurface(src, renderer.gameObject.name)];
            }
            renderer.sharedMaterials = replacement;
            string n = renderer.gameObject.name;
            if (n.StartsWith("WALL_", StringComparison.OrdinalIgnoreCase) ||
                n.StartsWith("FOUND_", StringComparison.OrdinalIgnoreCase) ||
                n.StartsWith("FLOOR_", StringComparison.OrdinalIgnoreCase) ||
                n.StartsWith("DOOR_", StringComparison.OrdinalIgnoreCase) ||
                n.StartsWith("Shutter closed", StringComparison.OrdinalIgnoreCase))
            {
                MeshFilter mesh = renderer.GetComponent<MeshFilter>();
                if (mesh != null && mesh.sharedMesh != null && renderer.GetComponent<Collider>() == null)
                {
                    MeshCollider collider = renderer.gameObject.AddComponent<MeshCollider>();
                    collider.sharedMesh = mesh.sharedMesh;
                }
            }
        }
    }

    static Bounds LocalBounds(Transform pivot, MeshRenderer[] renderers)
    {
        bool any = false;
        Bounds result = new Bounds();
        foreach (MeshRenderer renderer in renderers)
        {
            MeshFilter filter = renderer.GetComponent<MeshFilter>();
            if (filter == null || filter.sharedMesh == null) continue;
            Bounds b = filter.sharedMesh.bounds;
            for (int mask = 0; mask < 8; mask++)
            {
                Vector3 point = new Vector3((mask & 1) == 0 ? b.min.x : b.max.x,
                    (mask & 2) == 0 ? b.min.y : b.max.y, (mask & 4) == 0 ? b.min.z : b.max.z);
                point = pivot.InverseTransformPoint(filter.transform.TransformPoint(point));
                if (!any) { result = new Bounds(point, Vector3.zero); any = true; }
                else result.Encapsulate(point);
            }
        }
        if (!any) throw new InvalidOperationException("FBX mesh bounds unavailable.");
        return result;
    }

    static string ResolveSurface(string material, string obj)
    {
        foreach (string s in SurfaceNames)
            if (material.StartsWith(s, StringComparison.OrdinalIgnoreCase)) return s;
        string name = obj.ToLowerInvariant();
        if (name.Contains("shingle")) return "Shingle";
        if (name.Contains("stone") || name.StartsWith("found_") || name.Contains("entry step")) return "Stone";
        if (name.Contains("iron") || name.Contains("forged") || name.Contains("rivet") || name.Contains("handle")) return "Iron";
        if (name.Contains("beam") || name.Contains("frame") || name.Contains("jamb") ||
            name.Contains("brace") || name.StartsWith("wall_") || name.Contains("ridge") ||
            name.Contains("roof deck") || name.Contains("corner") || name.Contains("shutter")) return "Trim";
        return "Timber";
    }

    static Dictionary<string, Material> PrepareMaterials()
    {
        RenderPipelineAsset pipeline = GraphicsSettings.currentRenderPipeline;
        bool urp = pipeline != null && pipeline.GetType().Name.Contains("Universal");
        if (pipeline != null && !urp)
            throw new InvalidOperationException("This patch supports Built-in and URP, not HDRP or custom pipelines.");
        Shader shader = Shader.Find(urp ? "Universal Render Pipeline/Lit" : "Standard");
        if (shader == null) throw new InvalidOperationException("Lit shader not found.");
        string materialFolder = AssetsRoot + "/Materials";
        if (!AssetDatabase.IsValidFolder(materialFolder)) AssetDatabase.CreateFolder(AssetsRoot, "Materials");
        var result = new Dictionary<string, Material>();
        foreach (string surface in SurfaceNames)
        {
            Texture2D albedo = ImportTexture(surface + "_Albedo", false, true);
            Texture2D normal = ImportTexture(surface + "_Normal", true, false);
            Texture2D ms = ImportTexture(surface + "_MetallicSmoothness", false, false);
            Texture2D ao = ImportTexture(surface + "_AO", false, false);
            string path = materialFolder + "/" + surface + ".mat";
            Material m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null) { m = new Material(shader); AssetDatabase.CreateAsset(m, path); }
            m.shader = shader;
            m.color = Color.white;
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", Color.white);
            SetTexture(m, urp ? "_BaseMap" : "_MainTex", albedo);
            SetTexture(m, "_BumpMap", normal);
            SetTexture(m, "_MetallicGlossMap", ms);
            SetTexture(m, "_OcclusionMap", ao);
            SetFloat(m, "_BumpScale", .72f);
            SetFloat(m, "_Metallic", surface == "Iron" ? .82f : 0f);
            SetFloat(m, "_WorkflowMode", 1f);
            SetFloat(m, "_Glossiness", 1f);
            SetFloat(m, "_GlossMapScale", 1f);
            SetFloat(m, "_Smoothness", 1f);
            SetFloat(m, "_OcclusionStrength", .75f);
            SetFloat(m, "_SmoothnessTextureChannel", 0f);
            m.EnableKeyword("_NORMALMAP");
            m.EnableKeyword("_METALLICGLOSSMAP");
            if (urp) m.EnableKeyword("_METALLICSPECGLOSSMAP");
            m.DisableKeyword("_SPECULAR_SETUP");
            m.EnableKeyword("_OCCLUSIONMAP");
            m.DisableKeyword("_SMOOTHNESS_TEXTURE_ALBEDO_CHANNEL_A");
            EditorUtility.SetDirty(m);
            result.Add(surface, m);
        }
        AssetDatabase.SaveAssets();
        return result;
    }

    static void SetTexture(Material m, string property, Texture2D tex)
    {
        if (m.HasProperty(property)) m.SetTexture(property, tex);
    }
    static void SetFloat(Material m, string property, float value)
    {
        if (m.HasProperty(property)) m.SetFloat(property, value);
    }
    static Texture2D ImportTexture(string name, bool normal, bool srgb)
    {
        string path = AssetsRoot + "/Textures/" + name + ".png";
        TextureImporter ti = AssetImporter.GetAtPath(path) as TextureImporter;
        if (ti == null) throw new InvalidOperationException("Missing texture: " + path);
        TextureImporterType type = normal ? TextureImporterType.NormalMap : TextureImporterType.Default;
        ti.textureType = type;
        ti.sRGBTexture = srgb;
        ti.wrapMode = TextureWrapMode.Repeat;
        ti.filterMode = FilterMode.Trilinear;
        ti.anisoLevel = 4;
        ti.mipmapEnabled = true;
        ti.maxTextureSize = 1024;
        ti.npotScale = TextureImporterNPOTScale.None;
        ti.alphaSource = name.EndsWith("_MetallicSmoothness", StringComparison.Ordinal) ? TextureImporterAlphaSource.FromInput : TextureImporterAlphaSource.None;
        ti.textureCompression = TextureImporterCompression.CompressedHQ;
        ti.SaveAndReimport();
        Texture2D tex = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        if (tex == null) throw new InvalidOperationException("Unable to import " + path);
        return tex;
    }

    static void Fail(string message)
    {
        EditorUtility.DisplayDialog("Nordic Architecture v5", message, "OK");
    }
}
