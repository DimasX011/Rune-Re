using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace NordicFireV81
{
    public static class NordicFireV81Installer
    {
        const string Root = "Assets/NordicFireV81";
        const string Generated = Root + "/Generated";
        const string NewGroup = "V8.1 - Animated fire";
        const string Archive = "V8.1 - Archived original fire";
        static readonly string[] SurfaceNames = { "Bark", "Charcoal", "CutEnd", "Iron", "Ember" };

        [MenuItem("Rune Remake/Fire v8.1/Build or activate fire effects")]
        public static void Build()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) { Debug.LogWarning("Exit Play Mode before installing fire."); return; }
            Transform props = FindProps();
            if (!props) { EditorUtility.DisplayDialog("Fire v8.1", "Group '05 - Village props' was not found. Open the existing village scene.", "OK"); return; }
            Transform oldNew = props.Find(NewGroup);
            Transform archived = props.Find(Archive);
            if (oldNew)
            {
                Undo.RecordObject(oldNew.gameObject, "Activate fire v8.1");
                oldNew.gameObject.SetActive(true);
                if (archived) { Undo.RecordObject(archived.gameObject, "Archive original fire"); archived.gameObject.SetActive(false); }
                EditorSceneManager.MarkSceneDirty(props.gameObject.scene);
                return;
            }

            Transform[] children = props.Cast<Transform>().ToArray();
            Transform[] bowls = children.Where(t => t.name == "Iron fire bowl").ToArray();
            Transform[] baskets = children.Where(t => t.name == "Torch basket").ToArray();
            Transform[] old = children.Where(t => t.name == "Firewood" || t.name == "Fire glow" || t.name == "Torch basket" || t.name == "Torch ember").ToArray();
            if (bowls.Length == 0 || baskets.Length == 0 || archived)
            {
                EditorUtility.DisplayDialog("Fire v8.1", "Expected original bowl and torch baskets were not found, or a partial archive exists. No scene objects changed.", "OK");
                return;
            }
            Undo.IncrementCurrentGroup();
            int undoGroup = Undo.GetCurrentGroup();
            Undo.SetCurrentGroupName("Install fire v8.1");
            try
            {
                if (!AssetDatabase.IsValidFolder(Generated)) AssetDatabase.CreateFolder(Root, "Generated");
                var materials = new Dictionary<string, Material>(StringComparer.OrdinalIgnoreCase);
                foreach (string name in SurfaceNames) materials.Add(name, Surface(name));
                Texture2D[] frames = new Texture2D[24];
                for (int i = 0; i < frames.Length; i++)
                    frames[i] = Texture(Root + "/Textures/Flames/Flame_" + i.ToString("00") + ".png", false, true);
                Texture2D sparkTex = Texture(Root + "/Textures/Spark.png", false, true);
                Material flame = Transparent("Flame", frames[0]);
                Material spark = Transparent("Spark", sparkTex);
                Mesh quad = QuadAsset();
                GameObject a = Model("CampfireLog_A"), b = Model("CampfireLog_B"), bed = Model("EmberBed"), basket = Model("TorchBasket");
                Transform group = Create(NewGroup, props);
                foreach (Transform bowl in bowls)
                {
                    Renderer br = bowl.GetComponentInChildren<Renderer>();
                    Vector3 origin = bowl.position;
                    origin.y = br ? br.bounds.max.y + .01f : origin.y + .18f;
                    Transform source = Create("Campfire - embers, logs and flame", group);
                    source.position = origin;
                    Spawn(bed, source, Vector3.zero, 0, materials);
                    Spawn(a, source, new Vector3(0,.065f,-.11f), -12f, materials);
                    Spawn(b, source, new Vector3(-.02f,.065f,.14f), -160f, materials);
                    Spawn(a, source, new Vector3(-.07f,.14f,0), -93f, materials);
                    Spawn(b, source, new Vector3(.16f,.166f,.01f), -127f, materials);
                    Spawn(b, source, new Vector3(-.17f,.175f,-.025f), -31f, materials);
                    Light light = NearestLight(children, "Firelight", origin);
                    if (!light) light = NewLight(source, new Vector3(0,.45f,0), 2.0f, 6f);
                    Effect(source, light, frames, quad, flame, spark, true);
                }
                foreach (Transform oldBasket in baskets)
                {
                    Transform source = Create("Torch - forged basket and flame", group);
                    source.position = oldBasket.position;
                    Spawn(basket, source, Vector3.zero, 0, materials);
                    Light light = NearestLight(children, "Torch light", source.position);
                    if (!light) light = NewLight(source, new Vector3(0,.35f,0), 1.35f, 4f);
                    Effect(source, light, frames, quad, flame, spark, false);
                }

                // Archive only the superseded meshes, preserving old lights, bowl and shafts.
                Transform archive = Create(Archive, props);
                foreach (Transform t in old) Undo.SetTransformParent(t, archive, "Archive old fire geometry");
                Undo.RecordObject(archive.gameObject, "Disable original fire");
                archive.gameObject.SetActive(false);
                EditorSceneManager.MarkSceneDirty(props.gameObject.scene);
                AssetDatabase.SaveAssets();
                Undo.CollapseUndoOperations(undoGroup);
                Selection.activeGameObject = group.gameObject;
                Debug.Log("[Fire v8.1] Installed: " + bowls.Length + " campfire(s), " + baskets.Length + " torch(es). Save the scene (Ctrl+S).");
            }
            catch (Exception e)
            {
                Undo.RevertAllDownToGroup(undoGroup);
                Debug.LogError("[Fire v8.1] Installation cancelled: " + e);
            }
        }

        [MenuItem("Rune Remake/Fire v8.1/Restore original fire")]
        public static void Restore()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            Transform props = FindProps();
            if (!props) return;
            Transform newer = props.Find(NewGroup), old = props.Find(Archive);
            if (!newer || !old) { Debug.LogWarning("[Fire v8.1] Nothing to restore."); return; }
            Undo.RecordObjects(new UnityEngine.Object[] {newer.gameObject, old.gameObject}, "Restore original fire");
            newer.gameObject.SetActive(false);
            old.gameObject.SetActive(true);
            EditorSceneManager.MarkSceneDirty(props.gameObject.scene);
        }

        static Transform FindProps()
        {
            foreach (GameObject root in SceneManager.GetActiveScene().GetRootGameObjects())
                foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
                    if (t.name == "05 - Village props" && t.gameObject.activeInHierarchy) return t;
            return null;
        }

        static Transform Create(string name, Transform parent)
        {
            GameObject go = new GameObject(name);
            Undo.RegisterCreatedObjectUndo(go, "Create " + name);
            go.transform.SetParent(parent, false);
            return go.transform;
        }

        static Texture2D Texture(string path, bool normal, bool alpha = false)
        {
            var importer = AssetImporter.GetAtPath(path) as TextureImporter;
            if (!importer) throw new Exception("Texture not found: " + path);
            importer.textureType = normal ? TextureImporterType.NormalMap : TextureImporterType.Default;
            importer.sRGBTexture = !normal;
            importer.npotScale = TextureImporterNPOTScale.None;
            importer.wrapMode = alpha ? TextureWrapMode.Clamp : TextureWrapMode.Repeat;
            importer.filterMode = FilterMode.Bilinear;
            importer.mipmapEnabled = true;
            if (alpha)
            {
                importer.alphaSource = TextureImporterAlphaSource.FromInput;
                importer.alphaIsTransparency = true;
                importer.textureCompression = TextureImporterCompression.Uncompressed;
                importer.maxTextureSize = 512;
            }
            importer.SaveAndReimport();
            Texture2D result = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            if (!result) throw new Exception("Cannot load " + path);
            return result;
        }

        static bool URP()
        {
            return GraphicsSettings.currentRenderPipeline != null &&
                GraphicsSettings.currentRenderPipeline.GetType().Name.IndexOf("Universal", StringComparison.OrdinalIgnoreCase) >= 0;
        }

        static Material MaterialAsset(string name, Shader shader)
        {
            if (!shader) throw new Exception("Required shader not found. This patch supports Built-in and URP.");
            string path = Generated + "/" + name + ".mat";
            Material m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!m) { m = new Material(shader); m.name = name; AssetDatabase.CreateAsset(m, path); }
            else m.shader = shader;
            return m;
        }
        static void SetTex(Material m, string property, Texture tex) { if (m.HasProperty(property)) m.SetTexture(property, tex); }
        static void SetFloat(Material m, string property, float value) { if (m.HasProperty(property)) m.SetFloat(property, value); }

        static Material Surface(string name)
        {
            Material m = MaterialAsset(name, Shader.Find(URP() ? "Universal Render Pipeline/Lit" : "Standard"));
            string path = Root + "/Textures/Materials/" + name;
            Texture2D albedo = Texture(path + "_Albedo.png", false);
            SetTex(m, "_MainTex", albedo);
            SetTex(m, "_BaseMap", albedo);
            SetFloat(m, "_Metallic", name == "Iron" ? .68f : 0f);
            SetFloat(m, "_Glossiness", name == "Iron" ? .33f : .13f);
            SetFloat(m, "_Smoothness", name == "Iron" ? .33f : .13f);
            if (name != "Ember")
            {
                SetTex(m, "_BumpMap", Texture(path + "_Normal.png", true));
                m.EnableKeyword("_NORMALMAP");
                SetFloat(m, "_BumpScale", .8f);
            }
            else
            {
                SetTex(m, "_EmissionMap", Texture(path + "_Emission.png", false));
                if (m.HasProperty("_EmissionColor")) m.SetColor("_EmissionColor", Color.white * 2.2f);
                m.EnableKeyword("_EMISSION");
                m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            }
            EditorUtility.SetDirty(m);
            return m;
        }

        static Material Transparent(string name, Texture2D tex)
        {
            bool urp = URP();
            Material m = MaterialAsset(name, Shader.Find(urp ? "Universal Render Pipeline/Unlit" : "Unlit/Transparent"));
            SetTex(m, "_MainTex", tex);
            SetTex(m, "_BaseMap", tex);
            if (urp)
            {
                SetFloat(m, "_Surface", 1);
                SetFloat(m, "_Blend", 0);
                SetFloat(m, "_SrcBlend", (float)BlendMode.SrcAlpha);
                SetFloat(m, "_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
                SetFloat(m, "_SrcBlendAlpha", (float)BlendMode.One);
                SetFloat(m, "_DstBlendAlpha", (float)BlendMode.OneMinusSrcAlpha);
                SetFloat(m, "_ZWrite", 0);
                SetFloat(m, "_Cull", 0);
                m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                m.DisableKeyword("_ALPHATEST_ON");
                m.DisableKeyword("_ALPHAPREMULTIPLY_ON");
                m.SetOverrideTag("RenderType", "Transparent");
            }
            m.renderQueue = (int)RenderQueue.Transparent;
            EditorUtility.SetDirty(m);
            return m;
        }

        static Mesh QuadAsset()
        {
            string path = Generated + "/Double sided flame quad.asset";
            Mesh mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (mesh) return mesh;
            mesh = new Mesh { name = "Double sided flame quad" };
            mesh.vertices = new[] {new Vector3(-.5f,0,0),new Vector3(.5f,0,0),new Vector3(.5f,1,0),new Vector3(-.5f,1,0)};
            mesh.uv = new[] {Vector2.zero,Vector2.right,Vector2.one,Vector2.up};
            mesh.triangles = new[] {0,1,2,0,2,3};
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            AssetDatabase.CreateAsset(mesh, path);
            return mesh;
        }
        static GameObject Model(string name)
        {
            string path = Root + "/Models/" + name + ".fbx";
            ModelImporter importer = AssetImporter.GetAtPath(path) as ModelImporter;
            if (importer != null && importer.materialImportMode == ModelImporterMaterialImportMode.None)
            {
                importer.materialImportMode = ModelImporterMaterialImportMode.ImportStandard;
                importer.SaveAndReimport();
            }
            GameObject asset = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (!asset) throw new Exception("Model not found: " + name);
            return asset;
        }
        static void Spawn(GameObject asset, Transform parent, Vector3 pos, float angle, Dictionary<string, Material> mats)
        {
            GameObject instance = (GameObject)PrefabUtility.InstantiatePrefab(asset, parent);
            if (!instance) throw new Exception("Cannot instantiate " + asset.name);
            Undo.RegisterCreatedObjectUndo(instance, "Create " + asset.name);
            instance.transform.localPosition = pos;
            instance.transform.localRotation = Quaternion.Euler(0, angle, 0) * asset.transform.localRotation;
            instance.transform.localScale = asset.transform.localScale;
            foreach (Renderer renderer in instance.GetComponentsInChildren<Renderer>(true))
            {
                Material[] slots = renderer.sharedMaterials;
                for (int i = 0; i < slots.Length; i++)
                {
                    string key = slots[i] ? slots[i].name : "";
                    string match = SurfaceNames.FirstOrDefault(s => key.StartsWith(s, StringComparison.OrdinalIgnoreCase));
                    if (match == null) throw new Exception("Unknown FBX material: " + asset.name + " / " + key);
                    slots[i] = mats[match];
                }
                renderer.sharedMaterials = slots;
            }
        }
        static Light NearestLight(Transform[] children, string name, Vector3 position)
        {
            return children.Where(t => t.name == name).Select(t => t.GetComponent<Light>())
                .Where(l => l != null).OrderBy(l => (l.transform.position - position).sqrMagnitude).FirstOrDefault();
        }
        static Light NewLight(Transform parent, Vector3 pos, float intensity, float range)
        {
            Transform t = Create("Flickering point light", parent);
            t.localPosition = pos;
            Light light = Undo.AddComponent<Light>(t.gameObject);
            light.type = LightType.Point;
            light.color = new Color(1f, .54f, .20f);
            light.intensity = intensity;
            light.range = range;
            return light;
        }
        static MeshRenderer Card(Transform parent, string name, Mesh mesh, Material mat, Vector3 pos, Vector3 scale, float yaw)
        {
            Transform t = Create(name, parent);
            t.localPosition = pos;
            t.localScale = scale;
            t.localRotation = Quaternion.Euler(0,yaw,0);
            Undo.AddComponent<MeshFilter>(t.gameObject).sharedMesh = mesh;
            MeshRenderer r = Undo.AddComponent<MeshRenderer>(t.gameObject);
            r.sharedMaterial = mat;
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            return r;
        }
        static void Effect(Transform source, Light light, Texture2D[] frames, Mesh quad, Material flame, Material spark, bool camp)
        {
            var effect = Undo.AddComponent<NordicFireEffect>(source.gameObject);
            effect.fireLight = light;
            effect.flameFrames = frames;
            effect.sparkHeight = camp ? .99f : .68f;
            effect.sparkSpread = camp ? .29f : .15f;
            effect.flameSheets = new MeshRenderer[camp ? 3 : 2];
            for (int i = 0; i < effect.flameSheets.Length; i++)
            {
                float width = camp ? .52f - i * .04f : .33f - i * .04f;
                float height = camp ? .83f - i * .09f : .55f - i * .06f;
                effect.flameSheets[i] = Card(source, "Flame layer " + (i+1), quad, flame,
                    new Vector3((i-1)*.028f, camp ? .15f : .16f, (i-1)*.022f),
                    new Vector3(width,height,1), i*60f);
            }
            effect.sparks = new MeshRenderer[camp ? 9 : 5];
            for (int i = 0; i < effect.sparks.Length; i++)
            {
                float angle = i * 2.4f;
                effect.sparks[i] = Card(source, "Flying ember " + (i+1), quad, spark,
                    new Vector3(Mathf.Cos(angle)*.13f,.25f+i*.053f,Mathf.Sin(angle)*.13f),
                    new Vector3(.018f,.018f,1), 0);
            }
        }
    }
}
