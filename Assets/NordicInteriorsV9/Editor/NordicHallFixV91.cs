using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace NordicInteriorsV9
{
    public static class NordicHallFixV91
    {
        const string Root="Assets/NordicInteriorsV9";
        const string Generated=Root+"/Generated";
        const string FixName="V9.1 - Continuous hall entrance";
        const string StageName="V9 - Doors and interiors";
        const string HousePath="03 - Viking buildings/V5 - Detailed houses";
        const string RampName="Continuous stone threshold and ramp";

        [MenuItem("Rune Remake/Interiors v9.1/Fix longhouse exit")]
        public static void Repair()
        {
            if(!Locate(out Transform house,out Transform stage,out NordicDoorV9 door,out Terrain terrain,out NordicAdventurerController player))return;
            Transform frame=stage.Find("01 - Entrance cut and structure/Door frame and entrance steps");
            if(!frame){Fail("Не найдена группа ступеней v9. Проверь сцену; ничего не изменено.");return;}
            Transform[] steps=frame.Cast<Transform>().Where(t=>t.name.StartsWith("Stone entrance step ",StringComparison.Ordinal)).ToArray();
            if(steps.Length==0){Fail("Не найдены исходные ступени большого дома. Ничего не изменено.");return;}
            Transform existing=stage.Find(FixName);
            if(existing)
            {
                if(!existing.Find(RampName)||!existing.Find(RampName).GetComponent<MeshCollider>())
                {Fail("Частичная группа v9.1. Не перестраиваю, чтобы не потерять правки.");return;}
                Undo.IncrementCurrentGroup();int group=Undo.GetCurrentGroup();
                Undo.RecordObject(existing.gameObject,"Activate hall entrance v9.1");existing.gameObject.SetActive(true);
                ToggleSteps(steps,false);SetDoor(door,true);
                EditorSceneManager.MarkSceneDirty(house.gameObject.scene);
                Undo.CollapseUndoOperations(group);
                Debug.Log("[Interiors v9.1] Existing hall entrance activated; no duplicate objects.");
                return;
            }
            if(!EditorUtility.DisplayDialog("Interiors v9.1","Заменить ступени большого дома на непрерывный каменный подъём и сделать открытую дверь проходимой?\n\nМалые дома, мебель и Terrain останутся прежними.","Исправить","Отмена"))return;

            Undo.IncrementCurrentGroup();int undo=Undo.GetCurrentGroup();Undo.SetCurrentGroupName("Fix large hall threshold v9.1");
            string createdAsset=null;
            try
            {
                Transform geom=house.Find("Geometry - FBX");
                MeshFilter deck=geom?geom.GetComponentsInChildren<MeshFilter>(true).FirstOrDefault(f=>f.name.StartsWith("FLOOR_Timber deck",StringComparison.Ordinal)):null;
                if(!deck||!deck.sharedMesh)throw new InvalidOperationException("Original deck not found.");
                Bounds db=LocalBounds(house,deck);
                float floorY=db.max.y;
                Transform board=stage.Find("03 - Floor and exposed rafters/Board floor collision");
                if(board&&board.TryGetComponent<BoxCollider>(out var boardCol))
                {
                    Bounds b=BoxBounds(house,boardCol);
                    floorY=Mathf.Max(floorY,b.max.y);
                }
                Vector3 doorPos=house.InverseTransformPoint(door.transform.position);
                // The v9 door plane is 0.18 m outside the old front plane.
                float front=db.min.z-.065f;
                if(Mathf.Abs(doorPos.z-(front-.18f))>.30f)
                    throw new InvalidOperationException("Door/deck alignment differs from v9; check house transform.");
                float center=doorPos.x;
                float width=Mathf.Clamp(door.width+.26f,1.34f,1.65f);
                float insideZ=db.min.z+.27f;
                float landingZ=doorPos.z-.24f;
                float outerZ=landingZ-1.35f;
                float low=TerrainAtFootprint(terrain,house,center,outerZ,width);
                float required=Mathf.Max(1.35f,(floorY-low)/Mathf.Tan(23f*Mathf.Deg2Rad));
                outerZ=landingZ-Mathf.Min(2.15f,required);
                low=TerrainAtFootprint(terrain,house,center,outerZ,width)+.008f;
                float rise=floorY-low;
                if(rise<-.12f||rise>1.10f||insideZ<=landingZ||landingZ<=outerZ)
                    throw new InvalidOperationException("Unexpected hall approach height.");
                // The surface is continuous: terrain -> ramp -> horizontal landing -> deck.
                // No separate overlapping colliders or stair risers are left at the exit.
                float bottom=Mathf.Min(low,floorY)-.18f;
                Mesh mesh=RampMesh(center,width,outerZ,landingZ,insideZ,low,floorY,bottom);
                if(!AssetDatabase.IsValidFolder(Generated))AssetDatabase.CreateFolder(Root,"Generated");
                createdAsset=AssetDatabase.GenerateUniqueAssetPath(Generated+"/HallEntranceV91.asset");
                AssetDatabase.CreateAsset(mesh,createdAsset);
                Transform holder=Group(FixName,stage);
                Transform ramp=Group(RampName,holder);
                // All coordinates of the mesh are house-local, and all group transforms are identity.
                if((stage.localPosition).sqrMagnitude>.000001f||
                    Quaternion.Angle(stage.localRotation,Quaternion.identity)>.05f||
                    (stage.localScale-Vector3.one).sqrMagnitude>.000001f)
                    throw new InvalidOperationException("V9 stage transform was altered; cannot place ramp safely.");
                MeshFilter filter=Undo.AddComponent<MeshFilter>(ramp.gameObject);filter.sharedMesh=mesh;
                MeshRenderer renderer=Undo.AddComponent<MeshRenderer>(ramp.gameObject);
                MeshRenderer oldRenderer=steps[0].GetComponentInChildren<MeshRenderer>(true);
                if(!oldRenderer||!oldRenderer.sharedMaterial)throw new InvalidOperationException("Original stone step material missing.");
                renderer.sharedMaterial=oldRenderer.sharedMaterial;
                MeshCollider collider=Undo.AddComponent<MeshCollider>(ramp.gameObject);
                collider.sharedMesh=mesh;collider.convex=false;collider.isTrigger=false;
                // Keep the old steps disabled, not deleted. Their old physical and visual
                // meshes cannot overlap the continuous surface.
                ToggleSteps(steps,false);SetDoor(door,true);
                Physics.SyncTransforms();
                var hits=CheckCorridor(house,door,terrain,player,collider,center,
                    outerZ,landingZ,insideZ,low,floorY);
                AssetDatabase.SaveAssets();
                EditorSceneManager.MarkSceneDirty(house.gameObject.scene);
                Undo.CollapseUndoOperations(undo);
                Selection.activeGameObject=holder.gameObject;
                float angle=Mathf.Atan2(rise,landingZ-outerZ)*Mathf.Rad2Deg;
                string result="[Interiors v9.1] Hall ramp: width "+width.ToString("F2")+
                    " m, rise "+rise.ToString("F3")+" m, slope "+angle.ToString("F1")+
                    "°, doorway centerline clearance: "+(hits.Count==0?"no unexpected collider overlaps":"CHECK "+string.Join(", ",hits));
                if(hits.Count==0)Debug.Log(result);else Debug.LogWarning(result);
                EditorUtility.DisplayDialog("Interiors v9.1",
                    "Большой дом: непрерывный порог установлен. Открытая дверь больше не блокирует проход.\n"
                    +"Контрольные положения капсулы: "+(hits.Count==0?"посторонних пересечений не обнаружено.":"есть возможные пересечения; смотри Console.")+
                    "\nСохрани Ctrl+S, проверь вход и выход в Play Mode.","OK");
            }
            catch(Exception ex)
            {
                Undo.RevertAllDownToGroup(undo);
                if(!string.IsNullOrEmpty(createdAsset))AssetDatabase.DeleteAsset(createdAsset);
                Debug.LogException(ex);Fail("Установка отменена; сцена восстановлена. Проверь Console.");
            }
        }

        [MenuItem("Rune Remake/Interiors v9.1/Restore original hall steps")]
        public static void Restore()
        {
            if(!Locate(out Transform house,out Transform stage,out NordicDoorV9 door,out Terrain terrain,out NordicAdventurerController player))return;
            Transform holder=stage.Find(FixName);
            Transform frame=stage.Find("01 - Entrance cut and structure/Door frame and entrance steps");
            if(!holder||!frame){Fail("Патч входа ещё не установлен.");return;}
            Undo.IncrementCurrentGroup();int g=Undo.GetCurrentGroup();
            Undo.RecordObject(holder.gameObject,"Restore old hall steps");holder.gameObject.SetActive(false);
            ToggleSteps(frame.Cast<Transform>().Where(t=>t.name.StartsWith("Stone entrance step ",StringComparison.Ordinal)).ToArray(),true);
            SetDoor(door,false);
            Undo.CollapseUndoOperations(g);
            EditorSceneManager.MarkSceneDirty(house.gameObject.scene);
        }

        static bool Locate(out Transform house,out Transform stage,out NordicDoorV9 door,out Terrain terrain,out NordicAdventurerController player)
        {
            house=null;stage=null;door=null;terrain=null;player=null;
            if(EditorApplication.isPlayingOrWillChangePlaymode){Fail("Выйди из Play Mode.");return false;}
            Scene scene=SceneManager.GetActiveScene();
            if(!scene.IsValid()||!scene.isLoaded){Fail("Открой сцену поселения.");return false;}
            GameObject world=scene.GetRootGameObjects().FirstOrDefault(g=>g.name=="WORLD - Detailed Nordic Village"&&g.activeInHierarchy);
            Transform houses=world?world.transform.Find(HousePath):null;
            house=houses?houses.Cast<Transform>().FirstOrDefault(t=>t.name.StartsWith("Longhouse - editable",StringComparison.Ordinal)):null;
            stage=house?house.Find(StageName):null;
            if(!house||!stage||!stage.gameObject.activeInHierarchy){Fail("Активный большой дом с интерьером v9 не найден.");return false;}
            Transform d=stage.Find("02 - Interactive door (E)");
            door=d?d.GetComponent<NordicDoorV9>():null;
            if(!door||!door.hinge||!door.hinge.GetComponent<BoxCollider>()){Fail("Дверь v9 или её коллайдер не найдены.");return false;}
            player=scene.GetRootGameObjects().SelectMany(g=>g.GetComponentsInChildren<NordicAdventurerController>(false)).FirstOrDefault(c=>c.isActiveAndEnabled);
            terrain=player&&player.terrain?player.terrain:Terrain.activeTerrain;
            if(!terrain||terrain.terrainData==null){Fail("Не найден Terrain.");return false;}
            return true;
        }
        static Transform Group(string name,Transform parent)
        {
            GameObject go=new GameObject(name);go.transform.SetParent(parent,false);Undo.RegisterCreatedObjectUndo(go,"Create "+name);return go.transform;
        }
        static void ToggleSteps(Transform[] steps,bool active)
        {
            foreach(Transform t in steps)
            {
                Undo.RecordObject(t.gameObject,"Toggle original hall step");t.gameObject.SetActive(active);
            }
        }
        static void SetDoor(NordicDoorV9 door,bool active)
        {
            Undo.RecordObject(door,"Set passable open door");door.passableWhenOpen=active;door.passableAngle=76f;
            BoxCollider c=door.hinge.GetComponent<BoxCollider>();
            Undo.RecordObject(c,"Ensure closed door collision");c.enabled=true;
        }
        static Bounds LocalBounds(Transform house,MeshFilter mesh)
        {
            Bounds b=mesh.sharedMesh.bounds;Matrix4x4 m=house.worldToLocalMatrix*mesh.transform.localToWorldMatrix;
            return TransformBounds(b,m);
        }
        static Bounds BoxBounds(Transform house,BoxCollider col)
        {
            return TransformBounds(new Bounds(col.center,col.size),house.worldToLocalMatrix*col.transform.localToWorldMatrix);
        }
        static Bounds TransformBounds(Bounds b,Matrix4x4 m)
        {
            Bounds result=new Bounds(m.MultiplyPoint3x4(b.min),Vector3.zero);
            for(int i=0;i<8;i++)
                result.Encapsulate(m.MultiplyPoint3x4(new Vector3((i&1)==0?b.min.x:b.max.x,(i&2)==0?b.min.y:b.max.y,(i&4)==0?b.min.z:b.max.z)));
            return result;
        }
        static float TerrainLocal(Terrain terrain,Transform house,float x,float z)
        {
            Vector3 p=terrain.transform.InverseTransformPoint(house.TransformPoint(new Vector3(x,0,z)));
            TerrainData d=terrain.terrainData;
            if(p.x<0||p.z<0||p.x>d.size.x||p.z>d.size.z)throw new Exception("Entrance outside terrain.");
            float local=d.GetInterpolatedHeight(p.x/d.size.x,p.z/d.size.z);
            return house.InverseTransformPoint(terrain.transform.TransformPoint(new Vector3(p.x,local,p.z))).y;
        }
        static float TerrainAtFootprint(Terrain terrain,Transform house,float x,float z,float width)
        {
            float h=float.NegativeInfinity;
            for(int i=-1;i<=1;i++)h=Mathf.Max(h,TerrainLocal(terrain,house,x+i*width*.45f,z));
            return h;
        }
        static void Face(List<Vector3> vertices,List<Vector2> uv,List<int> indices,Vector3 a,Vector3 b,Vector3 c,Vector3 d)
        {
            int i=vertices.Count;
            vertices.Add(a);vertices.Add(b);vertices.Add(c);vertices.Add(d);
            // UV by metres; the original stone material remains editable.
            float u=Vector3.Distance(a,d),v=Vector3.Distance(a,b);
            uv.Add(new Vector2(0,0));uv.Add(new Vector2(0,v));uv.Add(new Vector2(u,v));uv.Add(new Vector2(u,0));
            indices.Add(i);indices.Add(i+1);indices.Add(i+2);indices.Add(i);indices.Add(i+2);indices.Add(i+3);
        }
        static Mesh RampMesh(float center,float width,float outer,float landing,float inside,float low,float high,float bottom)
        {
            float l=center-width*.5f,r=center+width*.5f;
            float[] z={outer,landing,inside};float[] y={low,high,high};
            var v=new List<Vector3>();var uv=new List<Vector2>();var tri=new List<int>();
            for(int i=0;i<2;i++)
            {
                Vector3 a=new Vector3(l,y[i],z[i]),b=new Vector3(l,y[i+1],z[i+1]),
                    c=new Vector3(r,y[i+1],z[i+1]),d=new Vector3(r,y[i],z[i]);
                Vector3 ba=new Vector3(l,bottom,z[i]),bb=new Vector3(l,bottom,z[i+1]),
                    bc=new Vector3(r,bottom,z[i+1]),bd=new Vector3(r,bottom,z[i]);
                Face(v,uv,tri,a,b,c,d); // top: +Y
                Face(v,uv,tri,ba,bb,b,a); // left: -X
                Face(v,uv,tri,d,c,bc,bd); // right: +X
                Face(v,uv,tri,ba,bd,bc,bb); // bottom: -Y
                if(i==0)Face(v,uv,tri,ba,a,d,bd); // outer: -Z
                if(i==1)Face(v,uv,tri,bb,bc,c,b); // inner: +Z
            }
            Mesh mesh=new Mesh{name=RampName};mesh.SetVertices(v);mesh.SetUVs(0,uv);mesh.SetTriangles(tri,0);
            mesh.RecalculateNormals();mesh.RecalculateBounds();mesh.RecalculateTangents();
            return mesh;
        }
        static float Surface(float z,float outer,float landing,float inside,float low,float high,float terrain)
        {
            if(z<outer||z>inside)return Mathf.Max(terrain,z>inside?high:terrain);
            if(z>=landing)return Mathf.Max(terrain,high);
            return Mathf.Max(terrain,Mathf.Lerp(low,high,Mathf.InverseLerp(outer,landing,z)));
        }
        static HashSet<string> CheckCorridor(Transform house,NordicDoorV9 door,Terrain terrain,NordicAdventurerController player,
            MeshCollider ramp,float center,float outer,float landing,float inside,float low,float high)
        {
            HashSet<string> blockers=new HashSet<string>();
            BoxCollider leaf=door.hinge.GetComponent<BoxCollider>();bool old=leaf.enabled;
            // Diagnostic only: approximate the fully open state without changing pose.
            leaf.enabled=false;
            try
            {
                Physics.SyncTransforms();
                CharacterController cc=player?player.GetComponent<CharacterController>():null;
                float radius=cc?cc.radius*Mathf.Max(Mathf.Abs(cc.transform.lossyScale.x),Mathf.Abs(cc.transform.lossyScale.z)):.32f;
                float height=cc?cc.height*Mathf.Abs(cc.transform.lossyScale.y):1.88f;
                radius=Mathf.Max(.15f,radius-.015f);
                height=Mathf.Max(radius*2+.01f,height);
                float start=outer-.25f,end=inside+.28f;
                int count=Mathf.CeilToInt((end-start)/.09f);
                // Samples in the center and a small offset to each side,
                // static samples are direction-independent; actual movement still needs Play Mode.
                for(int lane=-1;lane<=1;lane++)
                    for(int i=0;i<=count;i++)
                    {
                        float x=center+lane*.10f,z=Mathf.Lerp(start,end,(float)i/count);
                        float support=Surface(z,outer,landing,inside,low,high,TerrainLocal(terrain,house,x,z));
                        Vector3 foot=house.TransformPoint(new Vector3(x,support, z))+Vector3.up*.045f;
                        Vector3 a=foot+Vector3.up*radius,b=foot+Vector3.up*(height-radius);
                        foreach(Collider hit in Physics.OverlapCapsule(a,b,radius,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore))
                        {
                            if(!hit||hit==ramp||hit==leaf)continue;
                            if(player&&(hit.transform==player.transform||hit.transform.IsChildOf(player.transform)))continue;
                            if(hit.transform==terrain.transform||hit.transform.IsChildOf(terrain.transform))continue;
                            if(hit.bounds.max.y<=foot.y+.035f)continue;
                            blockers.Add(hit.gameObject.name);
                        }
                    }
            }
            finally{leaf.enabled=old;Physics.SyncTransforms();}
            return blockers;
        }
        static void Fail(string message){EditorUtility.DisplayDialog("Interiors v9.1",message,"OK");}
    }
}
