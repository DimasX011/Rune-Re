using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using NordicFireV81;

public static class NordicGroundingV82
{
    const string WorldName="WORLD - Detailed Nordic Village";
    const string PropsName="05 - Village props";
    const string ModernName="V8.1 - Animated fire";
    const string ArchiveName="V8.1 - Archived original fire";
    const string BasketAsset="Assets/NordicFireV81/Models/TorchBasket.fbx";
    const float Sink=.018f;
    static int changed, correctedBaskets;
    static float maxShift;

    [MenuItem("Rune Remake/Grounding v8.2/Fix props and torch baskets")]
    public static void Repair()
    {
        if(!Locate(out Transform world,out Terrain terrain))return;
        Transform props=world.Find(PropsName);
        if(!props){Fail("Группа 05 - Village props не найдена.");return;}
        Transform modern=props.Find(ModernName),archive=props.Find(ArchiveName);
        if(!modern||!archive){Fail("Сначала установи огонь v8.1. Ничего не изменено.");return;}
        GameObject basketAsset=AssetDatabase.LoadAssetAtPath<GameObject>(BasketAsset);
        if(!basketAsset){Fail("Не найден TorchBasket.fbx из v8.1.");return;}
        var direct=props.Cast<Transform>().Where(t=>t.gameObject.activeSelf).ToArray();
        var shafts=Named(direct,"Torch shaft").ToArray();
        var bowls=Named(direct,"Iron fire bowl").ToArray();
        var sources=modern.Cast<Transform>().ToArray();
        var torches=sources.Where(t=>t.name.StartsWith("Torch - forged basket",StringComparison.Ordinal)).ToArray();
        var fires=sources.Where(t=>t.name.StartsWith("Campfire - embers",StringComparison.Ordinal)).ToArray();
        if(shafts.Length==0||bowls.Length==0||torches.Length!=shafts.Length||fires.Length!=bowls.Length)
        {Fail("Не совпало число факелов/костров и эффектов. Ничего не изменено. Проверь Hierarchy.");return;}
        if(!EditorUtility.DisplayDialog("Grounding v8.2",
            "Привязать предметы и огонь к текущей поверхности Terrain?\n"
            +"Дома, лес, пристань, TerrainData и коллайдеры земли не перестраиваются.\n"
            +"Изменения объектов можно отменить Ctrl+Z.","Исправить","Отмена"))return;

        Begin("Ground village props v8.2",out int undo);
        try
        {
            // Original primitive sub-parts are siblings. Attach all their
            // relative shifts to the anchor's delta, never snap rings separately.
            foreach(Transform crate in Named(direct,"Supply crate"))
            {
                var details=PartsOf(crate,Named(direct,"Supply crate"),Named(direct,"Crate front slat"));
                float dy=Ground(crate,terrain,Sink);
                foreach(Transform t in details)Translate(t,dy);
            }
            foreach(Transform barrel in Named(direct,"Oak barrel"))
            {
                var details=PartsOf(barrel,Named(direct,"Oak barrel"),Named(direct,"Barrel iron hoop"));
                float dy=Ground(barrel,terrain,Sink);
                foreach(Transform t in details)Translate(t,dy);
            }
            foreach(Transform t in Named(direct,"Small scattered stone"))
                Ground(t,terrain,.025f);

            // Every fence post is grounded individually. Rails remain long
            // continuous pieces and track the elevation difference at the ends.
            foreach(Transform post in Named(direct,"Fence post"))
                Ground(post,terrain,.035f);
            foreach(Transform t in Named(direct,"Fence upper rail"))
                GroundRail(t,terrain,1.25f);
            foreach(Transform t in Named(direct,"Fence lower rail"))
                GroundRail(t,terrain,.65f);

            // Match by horizontal distance before any move; keep lights and the
            // archived v4 meshes aligned for a future restore.
            HashSet<Transform> used=new HashSet<Transform>();
            foreach(Transform shaft in shafts)
            {
                Transform source=Nearest(shaft,torches.Where(t=>!used.Contains(t)));
                if(!source)throw new InvalidOperationException("Torch effect missing.");
                used.Add(source);
                var oldParts=PartsOf(shaft,shafts,archive.Cast<Transform>().Where(t=>
                    t.name=="Torch basket"||t.name=="Torch ember"));
                float dy=Ground(shaft,terrain,.025f);
                foreach(Transform t in oldParts)Translate(t,dy);
                Bounds shaftBounds=BoundsOf(shaft);
                Vector3 top=new Vector3(shaftBounds.center.x,shaftBounds.max.y,shaftBounds.center.z);
                SetPosition(source,top);
                Transform basket=source.Cast<Transform>().FirstOrDefault(t=>t.name.StartsWith("TorchBasket",StringComparison.OrdinalIgnoreCase));
                if(!basket)throw new InvalidOperationException("TorchBasket instance missing in "+source.name);
                CorrectBasket(basket,basketAsset,top);
                // Flames retain vertical billboard orientation, now starting inside the upright basket.
                NordicFireEffect fx=source.GetComponent<NordicFireEffect>();
                if(fx && fx.flameSheets!=null)
                    foreach(MeshRenderer r in fx.flameSheets)
                        if(r)
                        {
                            Vector3 local=r.transform.localPosition;
                            local.y=.135f;
                            SetLocalPosition(r.transform,local);
                        }
                if(fx&&fx.fireLight)SetPosition(fx.fireLight.transform,top+Vector3.up*.29f);
                else
                {
                    Transform light=Nearest(shaft,Named(direct,"Torch light"));
                    if(light)SetPosition(light,top+Vector3.up*.29f);
                }
            }
            used.Clear();
            foreach(Transform bowl in bowls)
            {
                Transform source=Nearest(bowl,fires.Where(t=>!used.Contains(t)));
                if(!source)throw new InvalidOperationException("Campfire effect missing.");
                used.Add(source);
                var oldParts=PartsOf(bowl,bowls,archive.Cast<Transform>().Where(t=>t.name=="Firewood"||t.name=="Fire glow"));
                float dy=Ground(bowl,terrain,Sink);
                foreach(Transform t in oldParts)Translate(t,dy);
                Bounds bb=BoundsOf(bowl);
                Vector3 top=new Vector3(bb.center.x,bb.max.y+.008f,bb.center.z);
                SetPosition(source,top);
                NordicFireEffect fx=source.GetComponent<NordicFireEffect>();
                if(fx&&fx.fireLight)SetPosition(fx.fireLight.transform,top+Vector3.up*.55f);
                else
                {
                    Transform l=Nearest(bowl,Named(direct,"Firelight"));
                    if(l)SetPosition(l,top+Vector3.up*.55f);
                }
            }

            // Terrain LOD accuracy near the feet. No modification to terrain asset or physics.
            if(terrain.heightmapPixelError>1f)
            {
                Undo.RecordObject(terrain,"Improve visible terrain precision");
                terrain.heightmapPixelError=1f;
            }
            Physics.SyncTransforms();
            EditorSceneManager.MarkSceneDirty(world.gameObject.scene);
            Undo.CollapseUndoOperations(undo);
            string report="[Grounding v8.2] "+changed+" transform changes; "+correctedBaskets+
                " upright baskets; max vertical shift "+maxShift.ToString("F3")+" m.";
            Debug.Log(report);
            EditorUtility.DisplayDialog("Grounding v8.2","Факелы исправлены: "+correctedBaskets+
                "\nИзменений Transform: "+changed+"\nМакс. смещение по высоте: "+maxShift.ToString("F3")+
                " м.\nСохрани сцену Ctrl+S и запусти Play.","OK");
        }
        catch(Exception e)
        {
            Undo.RevertAllDownToGroup(undo);
            Debug.LogException(e);
            Fail("Операция отменена. Подробности в Console.");
        }
    }

    // Additional user-created props: explicitly selected whole objects only.
    [MenuItem("Rune Remake/Grounding v8.2/Ground selected objects")]
    public static void GroundSelection()
    {
        if(!Locate(out Transform world,out Terrain terrain))return;
        var chosen=Selection.transforms.Where(t=>t.gameObject.scene==world.gameObject.scene
            && t.IsChildOf(world)&&t!=world&&t.parent!=world
            && !t.name.StartsWith("V5 - ")&&!t.name.StartsWith("V7 - ")&&!t.name.StartsWith("Dock ")
            && t.GetComponentInChildren<Terrain>(true)==null
            && t.GetComponentInChildren<Light>(true)==null
            && !t.GetComponentsInChildren<Transform>(true).Any(x=>x.name.StartsWith("V8.1 - ")||x.name.StartsWith("V6 - ")))
            .Where(t=>!Selection.transforms.Any(p=>p!=t&&t.IsChildOf(p))).ToArray();
        if(chosen.Length==0){Fail("Выдели отдельный предмет или его корневой объект в Hierarchy. Не группу ландшафта, домов или огня.");return;}
        if(!EditorUtility.DisplayDialog("Ground selected","Переместить "+chosen.Length+" выбранных объектов по высоте? Все дочерние элементы останутся вместе.","OK","Отмена"))return;
        Begin("Ground selected objects v8.2",out int undo);
        try
        {
            foreach(Transform t in chosen)Ground(t,terrain,Sink);
            EditorSceneManager.MarkSceneDirty(world.gameObject.scene);
            Undo.CollapseUndoOperations(undo);
            Debug.Log("[Grounding v8.2] Selected objects grounded: "+changed);
        }
        catch(Exception e){Undo.RevertAllDownToGroup(undo);Debug.LogException(e);}
    }

    [MenuItem("Rune Remake/Grounding v8.2/Enable scene sun shadows")]
    public static void SunShadows()
    {
        if(!Locate(out Transform world,out Terrain terrain))return;
        Light light=RenderSettings.sun;
        if(!light||light.type!=LightType.Directional)
            light=world.gameObject.scene.GetRootGameObjects().SelectMany(g=>g.GetComponentsInChildren<Light>(false))
                .FirstOrDefault(l=>l.type==LightType.Directional&&l.enabled);
        if(!light){Fail("Направленный свет не найден в сцене.");return;}
        Undo.RecordObject(light,"Enable directional sun shadows");
        light.shadows=LightShadows.Soft;
        light.shadowStrength=Mathf.Max(.75f,light.shadowStrength);
        EditorSceneManager.MarkSceneDirty(light.gameObject.scene);
        Debug.Log("[Grounding v8.2] Directional light shadows enabled. If still absent, inspect Quality / render-pipeline shadow settings.");
    }

    static void Begin(string name,out int undo)
    {
        changed=0;correctedBaskets=0;maxShift=0f;
        Undo.IncrementCurrentGroup();undo=Undo.GetCurrentGroup();Undo.SetCurrentGroupName(name);
    }
    static bool Locate(out Transform world,out Terrain terrain)
    {
        world=null;terrain=null;
        if(EditorApplication.isPlayingOrWillChangePlaymode){Fail("Выйди из Play Mode.");return false;}
        Scene scene=SceneManager.GetActiveScene();
        if(!scene.IsValid()||!scene.isLoaded){Fail("Открой сцену поселения.");return false;}
        world=scene.GetRootGameObjects().Where(g=>g.name==WorldName&&g.activeInHierarchy).Select(g=>g.transform).FirstOrDefault();
        if(!world){Fail("Не найден активный мир поселения.");return false;}
        Transform land=world.Find("V6 - Landscape");
        if(land)terrain=land.GetComponentInChildren<Terrain>(false);
        if(!terrain||terrain.terrainData==null){Fail("Не найден активный Terrain v6.");return false;}
        return true;
    }

    static IEnumerable<Transform> Named(IEnumerable<Transform> list,string name){return list.Where(t=>t.name==name);}
    static float XZDist(Transform a,Transform b)
    {
        Vector3 d=a.position-b.position;return d.x*d.x+d.z*d.z;
    }
    static Transform Nearest(Transform anchor,IEnumerable<Transform> items)
    {return items.OrderBy(t=>XZDist(anchor,t)).FirstOrDefault();}
    static Transform[] PartsOf(Transform anchor,IEnumerable<Transform> anchors,IEnumerable<Transform> items)
    {
        return items.Where(t=>Nearest(t,anchors)==anchor&&XZDist(anchor,t)<4f).ToArray();
    }
    static bool TryHeight(Terrain terrain,Vector3 pos,out float h)
    {
        TerrainData d=terrain.terrainData;
        Vector3 local=terrain.transform.InverseTransformPoint(pos);
        h=0f;
        if(local.x<0||local.z<0||local.x>d.size.x||local.z>d.size.z)return false;
        float y=d.GetInterpolatedHeight(local.x/d.size.x,local.z/d.size.z);
        h=terrain.transform.TransformPoint(new Vector3(local.x,y,local.z)).y;return true;
    }
    static Bounds BoundsOf(Transform t)
    {
        Renderer[] rs=t.GetComponentsInChildren<Renderer>(true).Where(r=>r.enabled&&r is MeshRenderer).ToArray();
        if(rs.Length==0)throw new InvalidOperationException("No mesh renderer in "+t.name);
        Bounds b=rs[0].bounds;
        foreach(Renderer r in rs)b.Encapsulate(r.bounds);
        return b;
    }
    static float Ground(Transform t,Terrain terrain,float sink)
    {
        Bounds b=BoundsOf(t);
        float min=float.PositiveInfinity;
        // Lowest sampled point under footprint: prevents hovering downhill.
        // A slight embed is intentional; keep level rather than tilt barrel or box.
        for(int x=-1;x<=1;x++)for(int z=-1;z<=1;z++)
        {
            Vector3 p=b.center+new Vector3(x*b.extents.x*.82f,0,z*b.extents.z*.82f);
            if(TryHeight(terrain,p,out float h))min=Mathf.Min(min,h);
        }
        if(float.IsInfinity(min)){Debug.LogWarning("[Grounding v8.2] Outside Terrain: "+t.name);return 0f;}
        float dy=min-sink-b.min.y;
        if(Mathf.Abs(dy)>2f){Debug.LogWarning("[Grounding v8.2] Large shift skipped: "+t.name+" ("+dy.ToString("F2")+" m)");return 0f;}
        Translate(t,dy);return dy;
    }
    static void GroundRail(Transform t,Terrain terrain,float height)
    {
        Bounds b=BoundsOf(t);
        Vector3 horizontal=Vector3.ProjectOnPlane(t.right,Vector3.up).normalized;
        if(horizontal.sqrMagnitude<.1f)return;
        MeshFilter mesh=t.GetComponent<MeshFilter>();
        float half=mesh!=null&&mesh.sharedMesh!=null?mesh.sharedMesh.bounds.extents.x*Mathf.Abs(t.lossyScale.x):Mathf.Max(b.extents.x,b.extents.z);
        Vector3 a=b.center-horizontal*half, c=b.center+horizontal*half;
        if(!TryHeight(terrain,a,out float ay)||!TryHeight(terrain,c,out float cy))return;
        Vector3 desired=(c-a)+Vector3.up*(cy-ay);
        SetRotation(t,Quaternion.FromToRotation(t.right,desired.normalized)*t.rotation);
        SetPosition(t,new Vector3(t.position.x,(ay+cy)*.5f+height-.035f,t.position.z));
    }

    static void CorrectBasket(Transform basket,GameObject asset,Vector3 top)
    {
        // Restore the import's axis conversion discarded by v8.1.
        SetLocalRotation(basket,asset.transform.localRotation);
        List<Vector3> points=new List<Vector3>();
        foreach(MeshFilter mf in basket.GetComponentsInChildren<MeshFilter>(true))
        {
            if(!mf.sharedMesh)continue;
            try
            {
                foreach(Vector3 p in mf.sharedMesh.vertices)points.Add(mf.transform.TransformPoint(p));
            }
            catch(Exception){/* Editor fallback: use import orientation and mesh bounds. */}
        }
        if(points.Count>20)
        {
            Bounds bounds=new Bounds(points[0],Vector3.zero);
            foreach(Vector3 p in points)bounds.Encapsulate(p);
            Vector3 size=bounds.size;
            int axis=size.x<size.y?(size.x<size.z?0:2):(size.y<size.z?1:2);
            Vector3 normal=axis==0?Vector3.right:axis==1?Vector3.up:Vector3.forward;
            // Basket is wider than tall; the widest ring is at the open end.
            // Determine polarity from actual radial width at the two ends.
            float len=size[axis];
            float lo=0,hi=0;
            foreach(Vector3 p in points)
            {
                float axial=Vector3.Dot(p-bounds.center,normal);
                float rad=Vector3.ProjectOnPlane(p-bounds.center,normal).sqrMagnitude;
                if(axial < -len*.31f)lo=Mathf.Max(lo,rad);
                if(axial > len*.31f)hi=Mathf.Max(hi,rad);
            }
            if(lo>hi)normal=-normal;
            SetRotation(basket,Quaternion.FromToRotation(normal,Vector3.up)*basket.rotation);
        }
        Bounds b=BoundsOf(basket);
        if(b.size.y<.12f||b.size.y>.40f||b.size.x>.45f||b.size.z>.45f)
            throw new InvalidOperationException("Unexpected torch basket dimensions: "+b.size);
        // Fit its actual lowest point and horizontal centre to the shaft top.
        SetPosition(basket,basket.position+new Vector3(top.x-b.center.x,top.y-b.min.y-.006f,top.z-b.center.z));
        correctedBaskets++;
    }

    static void Translate(Transform t,float dy){if(Mathf.Abs(dy)>.0002f)SetPosition(t,t.position+Vector3.up*dy);}
    static void SetPosition(Transform t,Vector3 pos)
    {
        if((pos-t.position).sqrMagnitude<.00000004f)return;
        maxShift=Mathf.Max(maxShift,Mathf.Abs(pos.y-t.position.y));
        Undo.RecordObject(t,"Ground "+t.name);t.position=pos;
        PrefabUtility.RecordPrefabInstancePropertyModifications(t);changed++;
    }
    static void SetLocalPosition(Transform t,Vector3 p)
    {
        if((p-t.localPosition).sqrMagnitude<.00000004f)return;
        Undo.RecordObject(t,"Align "+t.name);t.localPosition=p;
        PrefabUtility.RecordPrefabInstancePropertyModifications(t);changed++;
    }
    static void SetRotation(Transform t,Quaternion q)
    {
        if(Quaternion.Angle(t.rotation,q)<.04f)return;
        Undo.RecordObject(t,"Align "+t.name);t.rotation=q;
        PrefabUtility.RecordPrefabInstancePropertyModifications(t);changed++;
    }
    static void SetLocalRotation(Transform t,Quaternion q)
    {
        if(Quaternion.Angle(t.localRotation,q)<.04f)return;
        Undo.RecordObject(t,"Restore FBX orientation");t.localRotation=q;
        PrefabUtility.RecordPrefabInstancePropertyModifications(t);changed++;
    }
    static void Fail(string message){EditorUtility.DisplayDialog("Grounding v8.2",message,"OK");}
}
