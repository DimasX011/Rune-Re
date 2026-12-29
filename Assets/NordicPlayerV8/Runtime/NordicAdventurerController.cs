using System.Collections.Generic;
using UnityEngine;
using NordicInteriorsV9;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

// A self-contained third-person controller for the original Nordic Adventurer.
// Feet are at the root origin. The terrain height guard deliberately does not
// depend on TerrainCollider, so a deleted built-in Terrain Physics component
// cannot make the player fall through the visible ground.
[DisallowMultipleComponent]
public sealed class NordicAdventurerController : MonoBehaviour
{
    public Terrain terrain;
    public Transform visual;
    public Camera viewCamera;
    public Vector3 spawnPoint;
    [Header("Movement")]
    public float walkSpeed=3.4f,runSpeed=6.2f,acceleration=17f,turnSpeed=650f;
    public float jumpHeight=1.05f,gravity=-24f;
    public float groundTolerance=.13f;
    [Header("Camera")]
    public float cameraDistance=4.4f,cameraHeight=1.30f,cameraRadius=.20f;
    [HideInInspector] public float cameraSmooth=18f; // legacy serialized value
    public float mouseSensitivity=.135f;
    public float yaw=0f,pitch=14f;
    [Header("v9.1 - Stable third-person camera")]
    [Min(.01f)] public float cameraFollowTime=.095f;
    [Min(.01f)] public float cameraVerticalTime=.19f;
    [Min(.01f)] public float cameraOrbitTime=.055f;
    [Min(.01f)] public float cameraReturnTime=.26f;
    [Min(0f)] public float cameraObstacleHold=.15f;
    [Min(.02f)] public float cameraCollisionPadding=.09f;
    [Header("Animation")]
    public bool animateRig=true;
    public float walkSwing=24f,runSwing=37f;
    [Header("v8.2 - Foot placement")]
    public bool useFootIK=true;
    public float walkStride=.255f, runStride=.365f;
    public float walkFootLift=.11f, runFootLift=.20f;
    public float soleClearance=.004f, visualFootOffset=0f;
    [Tooltip("Small sole embed for uneven grass; metres.")]
    public float groundContactBias=-.012f;
    [Tooltip("Extra knee flex at rest; metres.")]
    public float idleHipDrop=.028f;
    CharacterController cc;
    string lastSideContact;
    Vector3 velocity;
    float vertical,phase,blend;
    bool grounded,run;
    Vector3 visualRest;
    Vector3 filteredFocus,focusVelocity;
    float filteredYaw,filteredPitch,yawVelocity,pitchVelocity;
    float boomLength,boomVelocity,obstacleTimer;
    bool cameraReady;
    readonly RaycastHit[] cameraHits=new RaycastHit[48];
    Leg leftLeg,rightLeg;
    float runBlend;
    // The lengths and rest transforms are read from the imported FBX, not guessed.
    sealed class Leg
    {
        public Transform Thigh,Shin,Foot;
        public Vector3 RestFoot;
        public Quaternion RestFootRotation;
        public float ThighLength,ShinLength,AnkleHeight;
        public Vector3[] Sole;
    }
    struct FootTarget
    {
        public Vector3 Position;
        public Quaternion Rotation;
        public bool Valid;
    }
    readonly Dictionary<string,Joint> joints=new Dictionary<string,Joint>();
    sealed class Joint {public Transform Bone;public Quaternion Rest;public Vector3 Axis;}
    static readonly string[] JointNames={
        "Pelvis","Spine","Chest","Neck","Head","UpperArm_L","UpperArm_R","Forearm_L","Forearm_R",
        "Hand_L","Hand_R","Thigh_L","Thigh_R","Shin_L","Shin_R","Foot_L","Foot_R"
    };

    void Awake()
    {
        cc=GetComponent<CharacterController>();
        if(terrain==null)terrain=Terrain.activeTerrain;
        if(viewCamera==null)viewCamera=Camera.main;
        if(visual!=null)
        {
            visualRest=visual.localPosition;
            Transform[] all=visual.GetComponentsInChildren<Transform>(true);
            foreach(string name in JointNames)
            {
                foreach(Transform t in all)
                {
                    if(t.name!=name)continue;
                    joints[name]=new Joint{Bone=t,Rest=t.localRotation,Axis=t.InverseTransformDirection(visual.right).normalized};
                    break;
                }
            }
            leftLeg=CaptureLeg("L");
            rightLeg=CaptureLeg("R");
            CalibrateActualSoles();
            if(joints.Count<12)Debug.LogWarning("Nordic v8: Some animation joints are missing. Check imported FBX.",this);
        }
        if(cc==null)Debug.LogWarning("Nordic v8: CharacterController unavailable. Enable the Physics built-in module. Terrain-height rescue remains active.",this);
        Respawn();
    }
    void OnDisable()
    {
        if(Application.isPlaying){Cursor.lockState=CursorLockMode.None;Cursor.visible=true;}
    }
    void Update()
    {
        float dt=Mathf.Min(Time.deltaTime,.05f);
        if(dt<=0)return;
        HandleLook();
        if(ResetPressed()){Respawn();return;}
        if(!TryGround(transform.position,out float floor)){Respawn();return;}
        // A loaded scene or a missing collider may begin below the visible surface.
        if(transform.position.y<floor-.075f)
        {
            Warp(new Vector3(transform.position.x,floor+.035f,transform.position.z));
            vertical=-2f;
        }
        Vector2 input=ReadMove();
        float inputAmount=Mathf.Clamp01(input.magnitude);
        run=RunHeld()&&inputAmount>.01f;
        Quaternion bearing=Quaternion.Euler(0,yaw,0);
        Vector3 wish=bearing*new Vector3(input.x,0,input.y);
        wish=Vector3.ClampMagnitude(wish,1f);
        Vector3 target=wish*(run?runSpeed:walkSpeed);
        velocity=Vector3.MoveTowards(velocity,target,acceleration*dt);
        if(wish.sqrMagnitude>.015f)
        {
            Quaternion face=Quaternion.LookRotation(wish,Vector3.up);
            transform.rotation=Quaternion.RotateTowards(transform.rotation,face,turnSpeed*dt);
        }
        bool closeToTerrain=transform.position.y<=floor+groundTolerance&&vertical<=0;
        grounded=(cc!=null&&cc.enabled&&cc.isGrounded)||closeToTerrain;
        if(grounded&&vertical<0)vertical=-2f;
        if(grounded&&JumpPressed()){vertical=Mathf.Sqrt(jumpHeight*-2f*gravity);grounded=false;}
        vertical+=gravity*dt;
        Vector3 before=transform.position;
        Vector3 step=(velocity+Vector3.up*vertical)*dt;
        if(cc!=null&&cc.enabled)
        {
            lastSideContact=null;
            CollisionFlags flags=cc.Move(step);
            if((flags&CollisionFlags.Above)!=0&&vertical>0)vertical=-.5f;
            if((flags&CollisionFlags.Below)!=0&&vertical<=0){grounded=true;vertical=-2f;}
            if(vertical<=0&&NordicHallPassageV92.TryResolve(cc,wish,before,step,flags,lastSideContact,dt,out Vector3 clearStep))
            {
                Warp(clearStep);vertical=-2f;grounded=true;
            }
        }
        else transform.position+=step;

        // Independent analytical floor, only a lower bound; floors, platforms and
        // other geometry can still be stood upon via CharacterController physics.
        if(!TryGround(transform.position,out floor)){Respawn();return;}
        // The controller's skin can legitimately penetrate a few centimetres.
        // Do not disable/re-enable it on every tiny contact with the height map.
        // Keep the analytical rescue for missing collider and genuine penetration.
        bool physical=cc!=null&&cc.enabled;
        float rescueTolerance=physical?.065f:.004f;
        if(transform.position.y<floor-rescueTolerance&&vertical<=0)
        {
            Warp(new Vector3(transform.position.x,floor+.012f,transform.position.z));
            vertical=-2f;grounded=true;
        }
        else if(!physical&&transform.position.y<floor+.008f&&vertical<=0)
        {
            transform.position=new Vector3(transform.position.x,floor+.008f,transform.position.z);
            vertical=-2f;grounded=true;
        }
        if(vertical<=0 && transform.position.y<=floor+groundTolerance)grounded=true;
        // Swimming is not implemented: prevent a walk into deep fjord becoming
        // an endless underwater fall. Shallows / dock remain accessible.
        if(transform.position.y<-.98f&&floor<-1.10f){Respawn();return;}
        Vector3 travelled=transform.position-before; travelled.y=0;
        float planarSpeed=travelled.magnitude/Mathf.Max(dt,.001f);
        runBlend=Mathf.MoveTowards(runBlend,run?1f:0f,dt*4.5f);
        float cadence=Mathf.Lerp(10.1f,14.0f,runBlend);
        blend=Mathf.MoveTowards(blend,Mathf.Clamp01(planarSpeed/Mathf.Max(.1f,Mathf.Lerp(walkSpeed,runSpeed,runBlend))),dt*7f);
        phase+=dt*cadence*blend;
        if(phase>10000f)phase%=Mathf.PI*2f;
    }
    // CharacterController's actual contact, rather than guessing from bounds.
    void OnControllerColliderHit(ControllerColliderHit hit)
    {
        if(hit.collider!=null&&hit.normal.y<.72f)
            lastSideContact=hit.collider.name+" normal="+hit.normal.ToString("F2");
    }
    void LateUpdate()
    {
        AnimatePose();
        FollowCamera(false);
    }

    bool TryGround(Vector3 world,out float height)
    {
        height=0;
        if(terrain==null||terrain.terrainData==null)return false;
        TerrainData td=terrain.terrainData;
        Vector3 local=terrain.transform.InverseTransformPoint(world);
        if(local.x<0||local.z<0||local.x>td.size.x||local.z>td.size.z)return false;
        float h=td.GetInterpolatedHeight(local.x/td.size.x,local.z/td.size.z);
        height=terrain.transform.TransformPoint(new Vector3(local.x,h,local.z)).y;
        return true;
    }
    void Warp(Vector3 p)
    {
        bool enabled=cc!=null&&cc.enabled;
        if(enabled)cc.enabled=false;
        transform.position=p;
        if(enabled)cc.enabled=true;
    }
    public void Respawn()
    {
        Vector3 p=spawnPoint;
        if(TryGround(p,out float h))p.y=h+.075f;
        else if(terrain!=null)
        {
            TerrainData d=terrain.terrainData;
            p=terrain.transform.TransformPoint(new Vector3(d.size.x*.5f,0,d.size.z*.5f));
            if(TryGround(p,out h))p.y=h+.075f;
        }
        Warp(p);
        vertical=0;velocity=Vector3.zero;blend=0;runBlend=0;phase=0;grounded=true;
        transform.rotation=Quaternion.Euler(0,yaw,0);
        cameraReady=false;FollowCamera(true);
    }
    void HandleLook()
    {
        bool lockIt=false,unlock=false;Vector2 look=Vector2.zero;
#if ENABLE_INPUT_SYSTEM
        if(Mouse.current!=null)
        {
            lockIt=Mouse.current.rightButton.wasPressedThisFrame;
            look=Mouse.current.delta.ReadValue()*mouseSensitivity;
        }
        if(Keyboard.current!=null)unlock=Keyboard.current.escapeKey.wasPressedThisFrame;
#elif ENABLE_LEGACY_INPUT_MANAGER
        lockIt=Input.GetMouseButtonDown(1);unlock=Input.GetKeyDown(KeyCode.Escape);
        look=new Vector2(Input.GetAxisRaw("Mouse X"),Input.GetAxisRaw("Mouse Y"))*2.0f;
#endif
        if(lockIt){Cursor.lockState=CursorLockMode.Locked;Cursor.visible=false;}
        if(unlock){Cursor.lockState=CursorLockMode.None;Cursor.visible=true;}
        if(Cursor.lockState==CursorLockMode.Locked)
        {
            yaw+=look.x;pitch=Mathf.Clamp(pitch-look.y,-16f,66f);
        }
    }
    static Vector2 ReadMove()
    {
#if ENABLE_INPUT_SYSTEM
        var k=Keyboard.current;
        if(k==null)return Vector2.zero;
        float x=(k.dKey.isPressed||k.rightArrowKey.isPressed?1:0)-(k.aKey.isPressed||k.leftArrowKey.isPressed?1:0);
        float y=(k.wKey.isPressed||k.upArrowKey.isPressed?1:0)-(k.sKey.isPressed||k.downArrowKey.isPressed?1:0);
        return Vector2.ClampMagnitude(new Vector2(x,y),1);
#elif ENABLE_LEGACY_INPUT_MANAGER
        float x=(Input.GetKey(KeyCode.D)||Input.GetKey(KeyCode.RightArrow)?1:0)-(Input.GetKey(KeyCode.A)||Input.GetKey(KeyCode.LeftArrow)?1:0);
        float y=(Input.GetKey(KeyCode.W)||Input.GetKey(KeyCode.UpArrow)?1:0)-(Input.GetKey(KeyCode.S)||Input.GetKey(KeyCode.DownArrow)?1:0);
        return Vector2.ClampMagnitude(new Vector2(x,y),1);
#else
        return Vector2.zero;
#endif
    }
    static bool RunHeld()
    {
#if ENABLE_INPUT_SYSTEM
        return Keyboard.current!=null&&(Keyboard.current.leftShiftKey.isPressed||Keyboard.current.rightShiftKey.isPressed);
#elif ENABLE_LEGACY_INPUT_MANAGER
        return Input.GetKey(KeyCode.LeftShift)||Input.GetKey(KeyCode.RightShift);
#else
        return false;
#endif
    }
    static bool JumpPressed()
    {
#if ENABLE_INPUT_SYSTEM
        return Keyboard.current!=null&&Keyboard.current.spaceKey.wasPressedThisFrame;
#elif ENABLE_LEGACY_INPUT_MANAGER
        return Input.GetKeyDown(KeyCode.Space);
#else
        return false;
#endif
    }
    static bool ResetPressed()
    {
#if ENABLE_INPUT_SYSTEM
        return Keyboard.current!=null&&Keyboard.current.rKey.wasPressedThisFrame;
#elif ENABLE_LEGACY_INPUT_MANAGER
        return Input.GetKeyDown(KeyCode.R);
#else
        return false;
#endif
    }
    void Pose(string bone,float degrees)
    {
        if(joints.TryGetValue(bone,out Joint j))
            j.Bone.localRotation=j.Rest*Quaternion.AngleAxis(degrees,j.Axis);
    }
    Leg CaptureLeg(string side)
    {
        if(!joints.TryGetValue("Thigh_"+side,out Joint a) ||
           !joints.TryGetValue("Shin_"+side,out Joint b) ||
           !joints.TryGetValue("Foot_"+side,out Joint c)) return null;
        return new Leg {
            Thigh=a.Bone,Shin=b.Bone,Foot=c.Bone,
            RestFoot=visual.InverseTransformPoint(c.Bone.position),
            RestFootRotation=Quaternion.Inverse(visual.rotation)*c.Bone.rotation,
            ThighLength=Vector3.Distance(a.Bone.position,b.Bone.position),
            ShinLength=Vector3.Distance(b.Bone.position,c.Bone.position),
            AnkleHeight=Mathf.Max(.035f,Vector3.Distance(a.Bone.position,b.Bone.position)*(.132f/.42f))
        };
    }

    // Actual physical support (stairs, floors, rocks) or the analytical terrain.
    // Skip the player collider and vertical walls; do not snap onto ceilings.
    bool TrySupport(Vector3 at,float maxHeight,out float height,out Vector3 normal)
    {
        height=0;normal=Vector3.up;bool found=false;
        if(TryGround(at,out float ground)&&ground<=maxHeight)
        {
            height=ground;found=true;
            TerrainData td=terrain.terrainData;
            Vector3 lp=terrain.transform.InverseTransformPoint(at);
            normal=terrain.transform.TransformDirection(td.GetInterpolatedNormal(
                Mathf.Clamp01(lp.x/td.size.x),Mathf.Clamp01(lp.z/td.size.z))).normalized;
        }
        Vector3 from=new Vector3(at.x,maxHeight+.05f,at.z);
        foreach(RaycastHit hit in Physics.RaycastAll(from,Vector3.down,2.4f,~0,QueryTriggerInteraction.Ignore))
        {
            if(hit.collider==null||hit.collider.transform==transform||
               hit.collider.transform.IsChildOf(transform)||
               (terrain!=null && (hit.collider.transform==terrain.transform || hit.collider.transform.IsChildOf(terrain.transform)))||hit.normal.y<.48f||
               hit.point.y>maxHeight+.005f)continue;
            if(!found||hit.point.y>height){height=hit.point.y;normal=hit.normal;found=true;}
        }
        return found;
    }

    // Bake the actual imported, skinned geometry once, so imported renderer bounds
    // or a previous visual-root adjustment cannot inflate the ankle-to-sole distance.
    void CalibrateActualSoles()
    {
        if(leftLeg==null||rightLeg==null||visual==null)return;
        var left=new List<Vector3>();var right=new List<Vector3>();
        Mesh baked=new Mesh();
        try
        {
            foreach(SkinnedMeshRenderer skin in visual.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                if(skin.sharedMesh==null)continue;
                baked.Clear();
                skin.BakeMesh(baked,false);
                foreach(Vector3 vertex in baked.vertices)
                {
                    Vector3 p=skin.transform.TransformPoint(vertex);
                    Leg leg=Vector3.SqrMagnitude(p-leftLeg.Foot.position)<Vector3.SqrMagnitude(p-rightLeg.Foot.position)?leftLeg:rightLeg;
                    float scale=Mathf.Max(.25f,leg.ThighLength/.42f);
                    Vector3 d=p-leg.Foot.position;
                    // Reject shin, clothing, sword and all non-sole geometry.
                    if(d.y>-.035f*scale || d.y<-.27f*scale ||
                       Mathf.Abs(Vector3.Dot(d,visual.right))>.13f*scale ||
                       Mathf.Abs(Vector3.Dot(d,visual.forward))>.30f*scale)continue;
                    (leg==leftLeg?left:right).Add(p);
                }
            }
            float l=CaptureSole(leftLeg,left),r=CaptureSole(rightLeg,right);
            if(!float.IsInfinity(l)&&!float.IsInfinity(r))
            {
                // Normalize the visual origin to the real lowest boot vertex, then
                // retain the corrected origin for jumps as well as walking.
                float min=Mathf.Min(l,r);
                visual.position+=Vector3.up*(transform.position.y-min);
                visualRest=visual.localPosition;
                Debug.Log("[Player v8.2] Actual sole calibration: L="+leftLeg.Sole.Length+" / R="+rightLeg.Sole.Length+
                    " points; ankle-to-sole "+leftLeg.AnkleHeight.ToString("F3")+" / "+rightLeg.AnkleHeight.ToString("F3")+" m.",this);
            }
            else Debug.LogWarning("[Player v8.2] Boot geometry not recognized; using anatomical fallback.",this);
        }
        catch(System.Exception e)
        {
            Debug.LogWarning("[Player v8.2] Boot calibration fallback: "+e.Message,this);
        }
        finally{Destroy(baked);}
    }

    float CaptureSole(Leg leg,List<Vector3> candidates)
    {
        if(candidates.Count==0)
        {
            leg.AnkleHeight=leg.ThighLength*(.13f/.42f);
            return float.PositiveInfinity;
        }
        float min=float.PositiveInfinity;
        foreach(Vector3 p in candidates)min=Mathf.Min(min,p.y);
        leg.AnkleHeight=Mathf.Clamp(leg.Foot.position.y-min,.03f,.35f);
        float band=.033f*Mathf.Max(.25f,leg.ThighLength/.42f);
        // Eight low points covering the heel, toe, and both edges.
        // Bone-local values follow the actual ankle orientation after IK.
        var saved=new List<Vector3>();
        Vector3 lowest=Vector3.zero;
        foreach(Vector3 p in candidates)if(p.y<=min+.0001f){lowest=p;break;}
        saved.Add(leg.Foot.InverseTransformPoint(lowest));
        for(int i=0;i<8;i++)
        {
            float a=i*Mathf.PI*.25f;
            Vector3 axis=Mathf.Cos(a)*visual.right+Mathf.Sin(a)*visual.forward;
            float best=float.NegativeInfinity;Vector3 chosen=lowest;
            foreach(Vector3 p in candidates)
                if(p.y<=min+band)
                {
                    float score=Vector3.Dot(p-leg.Foot.position,axis);
                    if(score>best){best=score;chosen=p;}
                }
            saved.Add(leg.Foot.InverseTransformPoint(chosen));
        }
        leg.Sole=saved.ToArray();
        return min;
    }

    FootTarget PrepareFoot(Leg leg,float cycle)
    {
        FootTarget result=new FootTarget();
        if(leg==null||leg.ThighLength<.02f||leg.ShinLength<.02f)return result;
        float duty=Mathf.Lerp(.64f,.54f,runBlend);
        float stride=Mathf.Lerp(walkStride,runStride,runBlend)*blend;
        float lift=Mathf.Lerp(walkFootLift,runFootLift,runBlend)*blend;
        float forward,raised;
        if(cycle<duty){forward=Mathf.Lerp(stride,-stride,cycle/duty);raised=0;}
        else
        {
            float t=(cycle-duty)/(1f-duty);
            forward=Mathf.Lerp(-stride,stride,t*t*(3f-2f*t));
            raised=Mathf.Sin(t*Mathf.PI)*lift;
        }
        Vector3 target=visual.TransformPoint(leg.RestFoot)+visual.forward*forward;
        Vector3 supportNormal=Vector3.up;
        Quaternion level=visual.rotation*leg.RestFootRotation;
        if(TrySupport(target,transform.position.y+.24f,out float ground,out supportNormal))
        {
            Quaternion tilt=Quaternion.Slerp(Quaternion.identity,Quaternion.FromToRotation(Vector3.up,supportNormal),.82f);
            result.Rotation=tilt*level;
            float soleY=ground+leg.AnkleHeight;
            if(leg.Sole!=null&&leg.Sole.Length>0)
            {
                soleY=float.NegativeInfinity;
                bool onTerrain=TryGround(target,out float centerTerrain)&&Mathf.Abs(centerTerrain-ground)<.035f;
                foreach(Vector3 sample in leg.Sole)
                {
                    Vector3 offset=result.Rotation*Vector3.Scale(sample,leg.Foot.lossyScale);
                    Vector3 point=target+offset;
                    float surface=ground;
                    if(onTerrain&&TryGround(point,out float actual))surface=actual;
                    else if(!onTerrain&&supportNormal.y>.48f)
                        surface=ground-(supportNormal.x*offset.x+supportNormal.z*offset.z)/supportNormal.y;
                    soleY=Mathf.Max(soleY,surface-offset.y);
                }
            }
            target.y=soleY+soleClearance+visualFootOffset+groundContactBias+raised;
        }
        else{target.y+=raised;result.Rotation=level;}
        result.Position=target;result.Valid=true;
        return result;
    }

    // If the requested contact point is beyond leg reach, lower the visual hips
    // first rather than clipping the IK length and leaving the boot in mid-air.
    float ReachDrop(Leg leg,FootTarget target)
    {
        if(leg==null||!target.Valid)return 0f;
        Vector3 delta=target.Position-leg.Thigh.position;
        float reach=leg.ThighLength+leg.ShinLength-.005f;
        float horizontal=delta.x*delta.x+delta.z*delta.z;
        float allowed=Mathf.Sqrt(Mathf.Max(.001f,reach*reach-horizontal));
        return Mathf.Max(0f,-delta.y-allowed);
    }

    // Closed-form IK with a strictly forward knee pole.
    void PlantFoot(Leg leg,FootTarget desired)
    {
        if(leg==null||!desired.Valid)return;
        Vector3 target=desired.Position;
        Vector3 hip=leg.Thigh.position;
        Vector3 raw=target-hip;
        if(raw.sqrMagnitude<.000001f)return;
        float a=leg.ThighLength,b=leg.ShinLength;
        float length=Mathf.Clamp(raw.magnitude,Mathf.Abs(a-b)+.001f,a+b-.0015f);
        Vector3 axis=raw.normalized;
        // Project the forward pole onto the plane normal to the hip-ankle segment.
        Vector3 pole=Vector3.ProjectOnPlane(visual.forward,axis);
        if(pole.sqrMagnitude<.0001f)pole=Vector3.ProjectOnPlane(visual.right,axis);
        pole.Normalize();
        float along=(a*a-b*b+length*length)/(2f*length);
        float bend=Mathf.Sqrt(Mathf.Max(0,a*a-along*along));
        Vector3 knee=hip+axis*along+pole*bend;
        Vector3 ankle=hip+axis*length;
        Vector3 currentUpper=leg.Shin.position-leg.Thigh.position;
        if(currentUpper.sqrMagnitude>.000001f)
            leg.Thigh.rotation=Quaternion.FromToRotation(currentUpper,knee-hip)*leg.Thigh.rotation;
        Vector3 currentLower=leg.Foot.position-leg.Shin.position;
        if(currentLower.sqrMagnitude>.000001f)
            leg.Shin.rotation=Quaternion.FromToRotation(currentLower,ankle-leg.Shin.position)*leg.Shin.rotation;
        leg.Foot.rotation=desired.Rotation;
    }
    void AnimatePose()
    {
        if(!animateRig||visual==null||joints.Count==0)return;
        float wave=Mathf.Sin(phase);
        float swing=Mathf.Lerp(walkSwing,runSwing,runBlend)*blend;
        float breath=Mathf.Sin(Time.time*2.1f)*1.35f;
        // Reset local bind poses before solving legs, so rotations never accumulate.
        Pose("Thigh_L",0);Pose("Thigh_R",0);Pose("Shin_L",0);Pose("Shin_R",0);Pose("Foot_L",0);Pose("Foot_R",0);
        if(grounded)
        {
            float supportY=transform.position.y;
            if(TrySupport(transform.position,transform.position.y+.16f,out float h,out Vector3 ignoredNormal))supportY=h;
            // Cancel the CharacterController skin/terrain safeguard gap visually.
            // Lower hips slightly at speed so anatomically bent knees can reach the floor.
            float lower=idleHipDrop+Mathf.Lerp(.045f,.095f,runBlend)*blend;
            float correction=Mathf.Clamp(supportY-transform.position.y,-.42f,.14f);
            visual.localPosition=visualRest+Vector3.up*(correction-lower+soleClearance+visualFootOffset+groundContactBias);
            if(useFootIK&&leftLeg!=null&&rightLeg!=null)
            {
                float c=Mathf.Repeat(phase/(Mathf.PI*2f),1f);
                FootTarget l=PrepareFoot(leftLeg,c),r=PrepareFoot(rightLeg,Mathf.Repeat(c+.5f,1f));
                float extra=Mathf.Clamp(Mathf.Max(ReachDrop(leftLeg,l),ReachDrop(rightLeg,r)),0f,.25f);
                visual.position-=Vector3.up*extra;
                PlantFoot(leftLeg,l);PlantFoot(rightLeg,r);
            }
            else
            {
                // Corrected sign even if the rig is edited and IK is unavailable.
                Pose("Thigh_L",-wave*swing);Pose("Thigh_R",wave*swing);
                Pose("Shin_L",Mathf.Max(0,wave)*swing*1.10f);
                Pose("Shin_R",Mathf.Max(0,-wave)*swing*1.10f);
                Pose("Foot_L",-Mathf.Max(0,wave)*swing*.22f);
                Pose("Foot_R",-Mathf.Max(0,-wave)*swing*.22f);
            }
            Pose("UpperArm_L",wave*swing*.70f);Pose("UpperArm_R",-wave*swing*.70f);
            Pose("Forearm_L",-6f-blend*13f);Pose("Forearm_R",-6f-blend*13f);
            Pose("Spine",breath*.4f);Pose("Chest",breath+Mathf.Lerp(1f,5f,runBlend)*blend);Pose("Head",-breath*.45f);
        }
        else
        {
            // Air pose: thighs forward, lower legs back, never hyperextended.
            float rising=vertical>0?1f:.5f;
            visual.localPosition=visualRest+Vector3.up*visualFootOffset;
            Pose("Thigh_L",-18f*rising);Pose("Thigh_R",-12f*rising);
            Pose("Shin_L",31f*rising);Pose("Shin_R",27f*rising);
            Pose("Foot_L",-8);Pose("Foot_R",-8);
            Pose("UpperArm_L",-23f*rising);Pose("UpperArm_R",-22f*rising);
            Pose("Forearm_L",-23);Pose("Forearm_R",-23);Pose("Chest",5);Pose("Head",-3);
        }
    }
    // Camera-specific sweep: ignore own CharacterController, trigger volumes,
    // and objects on the standard Ignore Raycast layer. Physics stays unchanged.
    float CameraClearance(Vector3 origin,Vector3 direction,float length)
    {
        if(length<.001f)return 0f;
        float radius=Mathf.Clamp(cameraRadius,.08f,.45f);
        float safe=length;
        int mask=Physics.DefaultRaycastLayers;
        int count=Physics.SphereCastNonAlloc(origin,radius,direction,cameraHits,length,mask,QueryTriggerInteraction.Ignore);
        for(int i=0;i<count;i++)safe=CheckCameraHit(cameraHits[i],safe);
        // NonAlloc has a fixed-size buffer; maintain correctness in dense scenes.
        if(count==cameraHits.Length)
            foreach(RaycastHit h in Physics.SphereCastAll(origin,radius,direction,length,mask,QueryTriggerInteraction.Ignore))
                safe=CheckCameraHit(h,safe);
        return safe;
    }
    float CheckCameraHit(RaycastHit hit,float safe)
    {
        if(hit.collider==null||hit.collider.transform==transform||hit.collider.transform.IsChildOf(transform))return safe;
        // A zero-distance overlap at the cast origin is not a wall lying along the boom.
        if(hit.distance<=.012f)return safe;
        return Mathf.Min(safe,Mathf.Max(.12f,hit.distance-Mathf.Max(.02f,cameraCollisionPadding)));
    }
    void FollowCamera(bool instant)
    {
        if(viewCamera==null)return;
        float dt=Mathf.Clamp(Time.deltaTime,.001f,.05f);
        Vector3 actual=transform.position+Vector3.up*cameraHeight;
        bool reset=instant||!cameraReady||(actual-filteredFocus).sqrMagnitude>25f;
        if(reset)
        {
            filteredFocus=actual;focusVelocity=Vector3.zero;
            filteredYaw=yaw;filteredPitch=pitch;yawVelocity=0f;pitchVelocity=0f;
            boomLength=Mathf.Max(.15f,cameraDistance);boomVelocity=0f;obstacleTimer=0f;cameraReady=true;
        }
        else
        {
            // A separate vertical time absorbs step/skin-width/terrain changes.
            filteredFocus.x=Mathf.SmoothDamp(filteredFocus.x,actual.x,ref focusVelocity.x,Mathf.Max(.01f,cameraFollowTime),100f,dt);
            filteredFocus.z=Mathf.SmoothDamp(filteredFocus.z,actual.z,ref focusVelocity.z,Mathf.Max(.01f,cameraFollowTime),100f,dt);
            filteredFocus.y=Mathf.SmoothDamp(filteredFocus.y,actual.y,ref focusVelocity.y,Mathf.Max(.01f,cameraVerticalTime),50f,dt);
            // Prevent camera lag from crossing rooms or leaving the player behind.
            Vector3 horizontal=filteredFocus-actual;horizontal.y=0f;
            if(horizontal.sqrMagnitude>.40f*.40f)
            {
                horizontal=horizontal.normalized*.40f;
                filteredFocus.x=actual.x+horizontal.x;filteredFocus.z=actual.z+horizontal.z;
            }
            filteredFocus.y=Mathf.Clamp(filteredFocus.y,actual.y-.52f,actual.y+.52f);
            filteredYaw=Mathf.SmoothDampAngle(filteredYaw,yaw,ref yawVelocity,Mathf.Max(.01f,cameraOrbitTime),7200f,dt);
            filteredPitch=Mathf.SmoothDampAngle(filteredPitch,pitch,ref pitchVelocity,Mathf.Max(.01f,cameraOrbitTime),7200f,dt);
        }
        // If the filtered pivot is behind a solid obstruction, move it toward
        // the player's actual pivot before checking the camera boom.
        Vector3 lag=filteredFocus-actual;
        float lagLength=lag.magnitude;
        if(lagLength>.025f)
        {
            float allowed=CameraClearance(actual,lag/lagLength,lagLength);
            if(allowed<lagLength-.015f)
            {
                filteredFocus=actual+lag/lagLength*allowed;
                focusVelocity=Vector3.zero;
            }
        }
        Quaternion orbit=Quaternion.Euler(filteredPitch,filteredYaw,0);
        Vector3 direction=-(orbit*Vector3.forward).normalized;
        float nominalDistance=Mathf.Max(.25f,cameraDistance);
        Vector3 nominal=filteredFocus+direction*nominalDistance;
        // Resolve the desired ground height before testing the line of sight.
        // This avoids a post-cast y snap that can put the camera through a wall.
        if(TryGround(nominal,out float terrainY))nominal.y=Mathf.Max(nominal.y,terrainY+.28f);
        Vector3 delta=nominal-filteredFocus;
        nominalDistance=Mathf.Max(.12f,delta.magnitude);direction=delta/nominalDistance;
        float safe=CameraClearance(filteredFocus,direction,nominalDistance);
        bool obstructed=safe<nominalDistance-.025f;
        if(reset)
        {
            boomLength=safe;boomVelocity=0f;
            obstacleTimer=obstructed?cameraObstacleHold:0f;
        }
        else
        {
            // ONLY a genuine collision can shorten immediately. Player motion or
            // the distance to last frame's camera no longer triggers a teleport.
            if(safe<boomLength)
            {
                boomLength=safe;boomVelocity=0f;
                obstacleTimer=Mathf.Max(0f,cameraObstacleHold);
            }
            else
            {
                obstacleTimer=Mathf.Max(0f,obstacleTimer-dt);
                if(obstacleTimer<=0f)
                    boomLength=Mathf.SmoothDamp(boomLength,safe,ref boomVelocity,Mathf.Max(.02f,cameraReturnTime),20f,dt);
                else boomVelocity=0f;
            }
            boomLength=Mathf.Clamp(boomLength,.12f,Mathf.Max(.12f,safe));
        }
        Vector3 goal=filteredFocus+direction*boomLength;
        Transform cam=viewCamera.transform;
        cam.position=goal;
        Vector3 look=filteredFocus-goal;
        if(look.sqrMagnitude>.0001f)cam.rotation=Quaternion.LookRotation(look,Vector3.up);
        // Shorten the near clip in tight rooms only if the original setting is larger.
        if(reset&&viewCamera.nearClipPlane>.08f)viewCamera.nearClipPlane=.08f;
    }
}
