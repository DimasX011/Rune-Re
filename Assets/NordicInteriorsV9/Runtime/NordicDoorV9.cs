using System.Collections.Generic;
using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace NordicInteriorsV9
{
    [DisallowMultipleComponent]
    public sealed class NordicDoorV9 : MonoBehaviour
    {
        public Transform hinge;
        public Transform player;
        public float width=1.14f, height=2.10f;
        public float openAngle=100f, degreesPerSecond=150f, interactRange=1.65f;
        public bool showPrompt=true;
        [Tooltip("v9.1: clear the large entrance once the door is swung open.")]
        public bool passableWhenOpen=false;
        [Range(55f,90f)] public float passableAngle=76f;
        BoxCollider leafCollider;
        readonly static List<NordicDoorV9> doors=new List<NordicDoorV9>();
        float angle, goal;
        bool blocked;
        Quaternion closed;
        GUIStyle style;
        void Awake()
        {
            if(hinge)
            {
                closed=hinge.localRotation;
                leafCollider=hinge.GetComponent<BoxCollider>();
                RefreshLeafCollision();
            }
        }
        void OnEnable(){if(!doors.Contains(this))doors.Add(this);RefreshLeafCollision();}
        void OnDisable(){doors.Remove(this);}
        Transform ResolvePlayer()
        {
            if(player&&player.gameObject.activeInHierarchy)return player;
            NordicAdventurerController c=Object.FindAnyObjectByType<NordicAdventurerController>();
            player=c?c.transform:null;return player;
        }
        Vector3 DoorCenter(){return transform.TransformPoint(new Vector3(0,height*.45f,0));}
        bool InRange(out float distance)
        {
            distance=float.PositiveInfinity;
            if(!hinge||!ResolvePlayer())return false;
            Vector3 p=player.position+Vector3.up*.85f;
            distance=Vector3.Distance(p,DoorCenter());return distance<=interactRange;
        }
        // Registration order resolves ties without any deprecated Unity object ID API.
        bool Nearest()
        {
            NordicDoorV9 best=null;float bestDistance=float.PositiveInfinity;
            foreach(NordicDoorV9 other in doors)
                if(other&&other.isActiveAndEnabled&&other.InRange(out float d)&&d<bestDistance-.0001f)
                {best=other;bestDistance=d;}
            return best==this;
        }
        public float CurrentAngle{get{return angle;}}
        public bool IsPassageOpen
        {
            get{return passableWhenOpen&&Mathf.Abs(angle)>=passableAngle&&leafCollider!=null&&!leafCollider.enabled;}
        }
        static bool Interact()
        {
#if ENABLE_INPUT_SYSTEM
            return Keyboard.current!=null&&Keyboard.current.eKey.wasPressedThisFrame;
#elif ENABLE_LEGACY_INPUT_MANAGER
            return Input.GetKeyDown(KeyCode.E);
#else
            return false;
#endif
        }
        void Update()
        {
            if(!hinge)return;
            if(Interact()&&Nearest())
            {
                if(Mathf.Abs(goal)>1f)goal=0f;
                else
                {
                    // Swing away from the player. Front is local -Z.
                    float side=transform.InverseTransformPoint(player.position).z;
                    goal=side<0f?-Mathf.Abs(openAngle):Mathf.Abs(openAngle);
                }
            }
            blocked=false;
            float next=Mathf.MoveTowards(angle,goal,degreesPerSecond*Time.deltaTime);
            if(Mathf.Abs(next-angle)<.001f)return;
            bool opening=Mathf.Abs(next)>Mathf.Abs(angle);
            if(PlayerBlocks(next)&&!(passableWhenOpen&&opening&&Mathf.Abs(angle)>=passableAngle))
            {blocked=true;return;}
            angle=next;hinge.localRotation=closed*Quaternion.Euler(0,angle,0);
            RefreshLeafCollision();
            Physics.SyncTransforms();
        }
        void RefreshLeafCollision()
        {
            if(!passableWhenOpen||!leafCollider)return;
            // A nearly perpendicular leaf cannot physically trap the user.
            // While closing, PlayerBlocks still protects the sweep.
            leafCollider.enabled=Mathf.Abs(angle)<passableAngle;
        }
        bool PlayerBlocks(float next)
        {
            if(!ResolvePlayer())return false;
            CharacterController cc=player.GetComponent<CharacterController>();
            float radius=cc?cc.radius*Mathf.Max(player.lossyScale.x,player.lossyScale.z):.32f;
            float playerHeight=cc?cc.height*player.lossyScale.y:1.88f;
            Vector3 local=transform.InverseTransformPoint(player.position);
            if(local.y>height+.04f||local.y+playerHeight<0f)return false;
            Vector3 pos=hinge.parent.InverseTransformPoint(player.position)-hinge.localPosition;
            pos=Quaternion.Inverse(closed*Quaternion.Euler(0,next,0))*pos;
            // Horizontal capsule/leaf segment overlap. Pause rather than push the character.
            float nearest=Mathf.Clamp(pos.x,0f,width);
            float sq=(pos.x-nearest)*(pos.x-nearest)+pos.z*pos.z;
            float gap=radius+.06f;
            // Permit motion away from a player already within the safety margin.
            Vector3 oldPos=Quaternion.Inverse(closed*Quaternion.Euler(0,angle,0))*(hinge.parent.InverseTransformPoint(player.position)-hinge.localPosition);
            float oldNear=Mathf.Clamp(oldPos.x,0f,width);
            float oldSq=(oldPos.x-oldNear)*(oldPos.x-oldNear)+oldPos.z*oldPos.z;
            return sq<gap*gap&&sq<=oldSq+.000001f;
        }
        void OnGUI()
        {
            if(!showPrompt||!Nearest())return;
            if(style==null)
            {
                style=new GUIStyle(GUI.skin.label){alignment=TextAnchor.MiddleCenter,fontSize=Mathf.Clamp(Screen.height/43,16,27),fontStyle=FontStyle.Bold};
                style.normal.textColor=new Color(1f,.90f,.70f);
            }
            string message=blocked?"Освободите проход":Mathf.Abs(goal)>1f?"E — закрыть дверь":"E — открыть дверь";
            Rect rect=new Rect(Screen.width*.5f-155,Screen.height*.79f,310,44);
            Color old=GUI.color;
            GUI.color=new Color(0f,0f,0f,.62f);GUI.DrawTexture(rect,Texture2D.whiteTexture);
            GUI.color=Color.white;GUI.Label(rect,message,style);GUI.color=old;
        }
    }
}
