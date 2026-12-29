using System.Collections.Generic;
using UnityEngine;

namespace NordicInteriorsV9
{
    // Runtime correction is deliberately local to one clear, fully open doorway.
    // It does not remove walls, resize the player, or teleport through occupied space.
    public sealed class NordicHallPassageV92 : MonoBehaviour
    {
        public Transform house;
        public NordicDoorV9 door;
        public MeshCollider walkable;
        public float centerX,openingWidth=1.24f;
        public float frontZ,outerZ,landingZ,deckFrontZ,deckRearZ,lowY,highY;
        public bool allowContactAssist=true,printBlockedDiagnostics=true;
        public float stuckDelay=.20f;
        public Collider[] originalColliders;
        public bool[] originalColliderEnabled;
        public GameObject[] originalObjects;
        public bool[] originalObjectActive;
        public bool originalDoorPassable;
        public float originalDoorAngle;
        static readonly List<NordicHallPassageV92> active=new List<NordicHallPassageV92>();
        float stalled,nextReport,nextAssist;
        void OnEnable(){if(!active.Contains(this))active.Add(this);}
        void OnDisable(){active.Remove(this);stalled=0;}
        public float SurfaceY(float z)
        {
            if(z<=outerZ)return lowY;
            if(z>=landingZ)return highY;
            return Mathf.Lerp(lowY,highY,Mathf.InverseLerp(outerZ,landingZ,z));
        }
        public static bool TryResolve(CharacterController cc,Vector3 wish,Vector3 before,Vector3 requested,CollisionFlags flags,
            string contact,float dt,out Vector3 destination)
        {
            destination=cc?cc.transform.position:before;
            if(!cc||!cc.enabled)return false;
            foreach(NordicHallPassageV92 helper in active)
            {
                if(helper&&helper.isActiveAndEnabled&&helper.Check(cc,wish,before,requested,flags,contact,dt,out destination))
                    return true;
            }
            return false;
        }
        bool Check(CharacterController cc,Vector3 wish,Vector3 before,Vector3 requested,CollisionFlags flags,string contact,float dt,out Vector3 dest)
        {
            dest=cc.transform.position;
            if(!house||!door||!walkable){stalled=0;return false;}
            Vector3 local=house.InverseTransformPoint(dest);
            Vector3 localWish=house.InverseTransformDirection(wish);
            float scaledRadius=cc.radius*Mathf.Max(Mathf.Abs(cc.transform.lossyScale.x),Mathf.Abs(cc.transform.lossyScale.z));
            float half=openingWidth*.5f;
            float maxCenter=Mathf.Max(.02f,half-scaledRadius+.055f);
            bool near=local.z>=outerZ-.04f&&local.z<=deckFrontZ+.68f&&Mathf.Abs(local.x-centerX)<=half+.42f;
            if(!near||Mathf.Abs(localWish.z)<.55f||wish.sqrMagnitude<.15f){stalled=0;return false;}
            Vector3 expected=requested;expected.y=0;
            Vector3 actual=dest-before;actual.y=0;
            float progress=Vector3.Dot(actual,wish.normalized);
            if(expected.magnitude<.001f||progress>expected.magnitude*.22f){stalled=0;return false;}
            stalled+=dt;
            if(stalled<stuckDelay)return false;
            bool open=door.IsPassageOpen;
            // This report distinguishes a door that was requested open from one actually open.
            bool reportNow=printBlockedDiagnostics&&Time.unscaledTime>=nextReport;
            if(reportNow)
            {
                nextReport=Time.unscaledTime+1.2f;
                Debug.LogWarning("[Hall v9.2] Blocked: local="+local.ToString("F2")+" direction="+localWish.ToString("F2")+
                    " door angle="+door.CurrentAngle.ToString("F1")+" open="+open+
                    " flags="+flags+" contact="+(string.IsNullOrEmpty(contact)?"none":contact),this);
            }
            if(Mathf.Abs(local.x-centerX)>maxCenter+.12f||!open||!allowContactAssist||Time.unscaledTime<nextAssist)return false;
            // Try a modest step onto the connected surface, only through the central lane.
            // Require body clearance at EVERY intermediate point; never pass through a
            // closed door, side wall, furniture, or unrelated collider.
            float sign=Mathf.Sign(localWish.z);
            float amount=Mathf.Clamp(expected.magnitude*1.30f,.075f,.16f);
            float targetZ=Mathf.Clamp(local.z+sign*amount,outerZ,deckFrontZ+.70f);
            if(Mathf.Abs(targetZ-local.z)<.015f)return false;
            float safeX=Mathf.Max(.015f,half-scaledRadius-.025f);
            float targetX=Mathf.MoveTowards(local.x,centerX,.055f);
            targetX=Mathf.Clamp(targetX,centerX-safeX,centerX+safeX);
            // Only minor vertical contact correction; no climbing through a floor.
            float targetY=SurfaceY(targetZ)+.012f;
            if(Mathf.Abs(targetY-local.y)>.20f)return false;
            Vector3 target=new Vector3(targetX,targetY,targetZ);
            var obstructed=new HashSet<string>();
            // Body test excludes only our explicitly installed support mesh and the
            // player's own components. The ground remains physically collidable.
            for(int i=1;i<=4;i++)
            {
                Vector3 sample=Vector3.Lerp(local,target,i/4f);
                sample.y=SurfaceY(sample.z)+.028f;
                if(!ClearCapsule(cc,house.TransformPoint(sample),obstructed))
                {
                    if(reportNow)
                        Debug.LogWarning("[Hall v9.2] Assist rejected: "+string.Join(", ",obstructed),this);
                    return false;
                }
            }
            dest=house.TransformPoint(target);
            stalled=0;nextAssist=Time.unscaledTime+.09f;
            if(printBlockedDiagnostics)Debug.Log("[Hall v9.2] Clear threshold micro-step "+amount.ToString("F3")+" m.",this);
            return true;
        }
        bool ClearCapsule(CharacterController cc,Vector3 root,HashSet<string> hits)
        {
            float sx=Mathf.Max(Mathf.Abs(cc.transform.lossyScale.x),Mathf.Abs(cc.transform.lossyScale.z));
            float sy=Mathf.Abs(cc.transform.lossyScale.y);
            float radius=Mathf.Max(.10f,(cc.radius-cc.skinWidth*.50f)*sx);
            float height=Mathf.Max(radius*2f+.01f,cc.height*sy);
            Vector3 center=root+Vector3.up*(cc.center.y*sy);
            Vector3 a=center-Vector3.up*(height*.5f-radius),b=center+Vector3.up*(height*.5f-radius);
            foreach(Collider c in Physics.OverlapCapsule(a,b,radius,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore))
            {
                if(!c||c==cc||c==walkable||c.transform==cc.transform||c.transform.IsChildOf(cc.transform))continue;
                if(Physics.GetIgnoreLayerCollision(cc.gameObject.layer,c.gameObject.layer))continue;
                // Support already below the player's foot is not a body obstruction.
                if(c.bounds.max.y<=root.y+.015f)continue;
                hits.Add(c.name);
            }
            return hits.Count==0;
        }
    }
}
