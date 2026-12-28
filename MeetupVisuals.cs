using System;
using System.Collections.Generic;
using UnityEngine;
namespace CitiesStreetRacing {
 // Unity thread: race meet scenes (floating checkered-flag marker, start line, spectators, the flare-holder) and the
 // dim white glow that rides on every racer.
 public sealed class MeetupVisuals:MonoBehaviour {
  sealed class Person {internal Vector3 Vel,LH,RH,LHv,RHv,Look,Lookv;internal float Speed,Facing,FaceVel,Lean,LeanV,Glow;internal bool Posed; /* v14 the flagger */ internal GameObject Actor;internal Animator Animator;internal CitiesZombieLab.CustomSkeleton Rig;internal Transform LeftArm,RightArm;internal Quaternion LeftRest,RightRest;internal Vector3 Home;internal float Phase;internal bool Flagger;internal readonly int[] Fire=new int[2];}
  // v8 (user: "Add an option to remove the countdown, the standing red and green lights at the start of the race, and the
  // fireworks, since this is supposed to be a street race mod"): the start-light gantry and the finish arch are optional
  public static volatile bool StartLights,FinishArch=true;
  sealed class Scene {internal readonly List<Person> Fans=new List<Person>(),GateFans=new List<Person>();internal readonly MeetFire Fire=new MeetFire();internal Vector3[] FanGates;internal int GateBuilt;
   internal GameObject Gantry,Arch;internal Renderer[] Lamps;internal Light LampLight,Flash;internal float FlashUntil;internal Vector3 ArchAt;internal GameObject Root,Marker,Flag,Line;internal int SignKey=-1;internal string Sign="";internal readonly List<Person> People=new List<Person>();internal int Built;}
  readonly Dictionary<int,Scene> scenes=new Dictionary<int,Scene>();readonly HashSet<int> keep=new HashSet<int>();readonly List<int> gone=new List<int>();
  readonly Dictionary<ushort,Light> glows=new Dictionary<ushort,Light>(),nitros=new Dictionary<ushort,Light>();EffectInfo smoke;readonly HashSet<ushort> liveGlow=new HashSet<ushort>();readonly List<ushort> deadGlow=new List<ushort>();
  Material flagMaterial,lineMaterial,metalMaterial,lampMaterial;CitizenInfo[] crowd;
  internal static MeetupVisuals Me;internal MeetFire FireOf(int id){Scene s;return scenes.TryGetValue(id,out s)?s.Fire:null;} /* (v22, RaceMarks.cs) */
  static Shader Find(params string[] names){foreach(string n in names){Shader s=Shader.Find(n);if(s!=null)return s;}return Shader.Find("Diffuse");}
  void Start(){
   Texture2D flag=Checker(128,80,8,5);flagMaterial=new Material(Find("Unlit/Texture","Sprites/Default","Diffuse")){mainTexture=flag};
   lineMaterial=new Material(Find("Diffuse","Standard")){mainTexture=Checker(256,16,32,2)};
   metalMaterial=new Material(Find("Diffuse","Standard")){color=new Color(.22f,.23f,.25f)};lampMaterial=new Material(Find("Sprites/Default","Unlit/Color","Diffuse")){color=new Color(.12f,.12f,.12f)};
   try{smoke=Smoke(BuildingManager.instance.m_properties.m_fireEffect,0);if(smoke!=null)smoke.InitializeEffect();}catch(Exception){smoke=null;}
  }
  static EffectInfo Smoke(EffectInfo effect,int depth){if(effect==null||depth>8)return null;if(effect is ParticleEffect&&effect.name.ToLowerInvariant().Contains("smoke"))return effect;MultiEffect multi=effect as MultiEffect;if(multi!=null&&multi.m_effects!=null)foreach(MultiEffect.SubEffect sub in multi.m_effects){EffectInfo found=Smoke(sub.m_effect,depth+1);if(found!=null)return found;}return null;}
  static Texture2D Checker(int w,int h,int cols,int rows){Texture2D t=new Texture2D(w,h,TextureFormat.RGBA32,false){filterMode=FilterMode.Point,wrapMode=TextureWrapMode.Clamp};Color32[] px=new Color32[w*h];for(int y=0;y<h;y++)for(int x=0;x<w;x++){bool dark=((x*cols/w)+(y*rows/h))%2==0;px[y*w+x]=dark?new Color32(15,15,15,255):new Color32(245,245,245,255);}t.SetPixels32(px);t.Apply();return t;}
  void Update(){
   if(!Street.Active||flagMaterial==null)return;Camera cam=Camera.main;Vector3 eye=cam!=null?cam.transform.position:Vector3.zero;float t=Time.time;bool paused=SimulationManager.instance.SimulationPaused;
   keep.Clear();int created=0;
   foreach(MeetView v in Meetups.Published){keep.Add(v.Id);Scene s;if(!scenes.TryGetValue(v.Id,out s)){s=Build(v);scenes[v.Id]=s;}
    // Marker: waving checkered flag 28 m up over the smoke of the meet's flare, always facing the camera.
    s.Marker.transform.position=RaceMarks.Spot(v)+Vector3.up*28f;Vector3 face=eye-s.Marker.transform.position;face.y=0;if(face.sqrMagnitude>1)s.Marker.transform.rotation=Quaternion.LookRotation(-face.normalized);
    s.Flag.transform.localRotation=Quaternion.Euler(0,Mathf.Sin(t*2.3f)*12f,Mathf.Sin(t*3.1f)*3f);
    bool near=(eye-v.Spot).sqrMagnitude<600f*600f;s.Line.SetActive(near&&v.Phase!=MeetPhase.Dispersing);RaceMarks.Meet(v,s.Fire,eye);
    // the start lights: five reds lit one by one through the countdown, all green at the go
    if(s.Gantry!=null){bool show=StartLights&&near&&v.Phase!=MeetPhase.Dispersing;if(s.Gantry.activeSelf!=show)s.Gantry.SetActive(show);
     if(show){Vector3 g0=v.Line;g0.y=Ground(g0,v.Spot.y);s.Gantry.transform.position=g0;if(v.Along.sqrMagnitude>.01f)s.Gantry.transform.rotation=Quaternion.LookRotation(v.Along);
      int reds=v.Phase==MeetPhase.Countdown?Mathf.Clamp((int)(v.PhaseTime/(MeetRules.CountdownSeconds/5f))+1,0,5):0;bool green=v.Phase==MeetPhase.Racing&&v.PhaseTime<3f;
      for(int i=0;i<s.Lamps.Length;i++)s.Lamps[i].material.color=green?new Color(.2f,1f,.3f):i<reds?new Color(1f,.12f,.08f):new Color(.12f,.12f,.12f);
      s.LampLight.enabled=green||reds>0;if(s.LampLight.enabled){s.LampLight.color=green?new Color(.3f,1f,.35f):new Color(1f,.15f,.1f);s.LampLight.intensity=green?3f:1f+reds*.5f;}}}
    // a sprint's finish arch
    bool finishNear=v.Finish!=Vector3.zero&&(v.Phase==MeetPhase.Countdown||v.Phase==MeetPhase.Racing||v.Running)&&(eye-v.Finish).sqrMagnitude<800f*800f;
    if(FinishArch&&finishNear){if(s.Arch==null)s.Arch=Arch(s,v.HalfWidth);
     if(s.ArchAt!=v.Finish){s.ArchAt=v.Finish;Vector3 a0=v.Finish;a0.y=Ground(a0,v.Finish.y);s.Arch.transform.position=a0;s.Arch.transform.rotation=Quaternion.LookRotation(v.FinishAlong.sqrMagnitude>.01f?v.FinishAlong:Vector3.forward);}if(!s.Arch.activeSelf)s.Arch.SetActive(true);}
    else if(s.Arch!=null&&s.Arch.activeSelf)s.Arch.SetActive(false);
    // a crowd at a sprint's finish (both pavements, with or without the arch) and its red flares
    bool arch=finishNear;RaceMarks.Arch(s.Fire,arch,v);int madeUp=v.RealFinish>=6?0:6-v.RealFinish; // v14: real people at the finish take the made-up fans' places
    if(arch&&s.Fans.Count<madeUp&&created<2){int k=s.Fans.Count;float side=k%2==0?1f:-1f;Vector3 right=Vector3.Cross(Vector3.up,v.FinishAlong.sqrMagnitude>.01f?v.FinishAlong:Vector3.forward).normalized;
     Vector3 home=v.Finish+right*side*(Math.Max(v.HalfWidth,5f)+2.6f+.6f*(k/2))+v.FinishAlong*(-3f+3f*(k/2));Fan(s,v,home,v.Finish,s.Fans,v.Seed+(uint)(977*k));created++;}
    for(int i=0;i<s.Fans.Count;i++){Person p=s.Fans[i];if(p.Actor!=null)p.Actor.SetActive(arch&&i<madeUp);}
    // little crowds at the checkpoints nearest the camera while the heat is on
    bool racing=v.Phase==MeetPhase.Racing&&v.Gates!=null;if(racing&&!ReferenceEquals(s.FanGates,v.Gates)){s.FanGates=v.Gates;s.GateBuilt=0;foreach(Person p in s.GateFans)if(p.Actor!=null)Destroy(p.Actor);s.GateFans.Clear();}
    if(racing&&s.GateBuilt<9&&created<2){int slot=s.GateBuilt++;Vector3 g,dir;if(Gate(v,eye,slot/3,out g,out dir)){int k=slot%3;Vector3 right=Vector3.Cross(Vector3.up,dir).normalized;
      Vector3 home=g+right*(k==1?-1f:1f)*(7.5f+.7f*k)+dir*(k*1.5f-1.5f);Fan(s,v,home,g,s.GateFans,v.Seed+(uint)(7919*(slot+11)));created++;}else s.GateBuilt=9;} // three fans at each of the three nearest
    foreach(Person p in s.GateFans)if(p.Actor!=null)p.Actor.SetActive(racing&&(eye-p.Home).sqrMagnitude<600f*600f);
    // spectators' camera flashes around the start
    if(s.FlashUntil>0f&&t>s.FlashUntil){s.Flash.enabled=false;s.FlashUntil=0f;}
    if(s.Flash!=null&&near&&s.FlashUntil==0f&&(v.Phase==MeetPhase.Countdown||v.Phase==MeetPhase.Racing&&v.PhaseTime<4f)&&s.People.Count>1&&UnityEngine.Random.value<.12f){Person fp=s.People[1+UnityEngine.Random.Range(0,s.People.Count-1)];if(fp.Actor!=null&&fp.Actor.activeSelf){s.Flash.transform.position=fp.Actor.transform.position+Vector3.up*1.7f;s.Flash.enabled=true;s.FlashUntil=t+.06f;}}
    if(near&&v.Phase!=MeetPhase.Dispersing&&s.Built<v.Spectators+1&&created<2){AddPerson(s,v,s.Built);s.Built++;created++;}
    foreach(Person p in s.People){if(p.Actor==null)continue;p.Actor.SetActive(near&&v.Phase!=MeetPhase.Dispersing);if(!near||v.Phase==MeetPhase.Dispersing){if(p.Flagger)for(int i=0;i<2;i++)RmFlares.Out(ref p.Fire[i]);p.Glow=0f;}if(!near)continue;if(!paused)p.Phase+=Time.deltaTime;
     if(p.Animator!=null){p.Animator.SetInteger(CitizenManager.instance.ID_State,0);p.Animator.SetFloat(CitizenManager.instance.ID_Speed,0);}
     if(p.Flagger)Flagger(p,v,paused?0f:Time.deltaTime,t);
    }
   }
   gone.Clear();foreach(int id in scenes.Keys)if(!keep.Contains(id))gone.Add(id);foreach(int id in gone){Drop(scenes[id]);scenes.Remove(id);}
   // Racer glow: a dim white light riding on every racer.
   liveGlow.Clear();int lights=0;foreach(ushort car in Street.PublishedRacers){if(lights++>=16)break;liveGlow.Add(car);Light l;if(!glows.TryGetValue(car,out l)){GameObject g=new GameObject("Street Racing racer glow");l=g.AddComponent<Light>();l.type=LightType.Point;l.color=new Color(1f,1f,1f);l.intensity=.75f;l.range=9f;l.shadows=LightShadows.None;glows[car]=l;}
    ref Vehicle v=ref VehicleManager.instance.m_vehicles.m_buffer[car];if((v.m_flags&Vehicle.Flags.Spawned)==0){l.enabled=false;continue;}Vector3 pos;Quaternion rot;v.GetSmoothPosition(car,out pos,out rot);l.enabled=(eye-pos).sqrMagnitude<500f*500f;l.transform.position=pos+Vector3.up*1.6f;
    // Nitro: a flickering blue flame light at the exhaust.
    Light nl;bool on=Street.FxNitro[car]&&l.enabled;if(!nitros.TryGetValue(car,out nl)){GameObject g=new GameObject("Street Racing nitro");nl=g.AddComponent<Light>();nl.type=LightType.Point;nl.color=new Color(.25f,.55f,1f);nl.range=4.5f;nl.shadows=LightShadows.None;nitros[car]=nl;}
    nl.enabled=on;if(on){float half=v.Info!=null&&v.Info.m_generatedInfo!=null?v.Info.m_generatedInfo.m_size.z*.5f:2f;nl.transform.position=pos+rot*(CarPorts.Of(v.Info).Pipe[0]+new Vector3(0f,.1f,-.4f));nl.intensity=.9f+Mathf.PerlinNoise(t*20f,car*.1f)*.3f;}}
   deadGlow.Clear();foreach(ushort id in glows.Keys)if(!liveGlow.Contains(id))deadGlow.Add(id);foreach(ushort id in deadGlow){Destroy(glows[id].gameObject);glows.Remove(id);Light nl;if(nitros.TryGetValue(id,out nl)){Destroy(nl.gameObject);nitros.Remove(id);}}
  }

  void LateUpdate(){
   if(SimulationManager.instance.SimulationPaused)return;float t=Time.time;
   foreach(KeyValuePair<int,Scene> pair in scenes){MeetView v=default(MeetView);bool found=false;foreach(MeetView m in Meetups.Published)if(m.Id==pair.Key){v=m;found=true;break;}if(!found)continue;
    // the fans at the finish and the checkpoints cheer all through the heat (both arms up, waving)
    if(v.Phase==MeetPhase.Racing)foreach(List<Person> fans in new[]{pair.Value.Fans,pair.Value.GateFans})foreach(Person p in fans){if(p.Actor==null||!p.Actor.activeSelf)continue;float w=Mathf.Sin(t*6f+p.Phase*4f)*22f;
     if(p.RightArm!=null)p.RightArm.localRotation=p.RightRest*Quaternion.Euler(-135f+w,0,0);if(p.LeftArm!=null)p.LeftArm.localRotation=p.LeftRest*Quaternion.Euler(-120f-w,0,0);}
    bool cheer=v.Phase==MeetPhase.Countdown||v.Phase==MeetPhase.Racing&&v.PhaseTime<7f;
    foreach(Person p in pair.Value.People){if(p.Actor==null||!p.Actor.activeSelf)continue;
     if(p.Flagger){FlaggerPose(p,v,Time.deltaTime,t);continue;}
     else if(cheer&&p.RightArm!=null)p.RightArm.localRotation=p.RightRest*Quaternion.Euler(-120f+Mathf.Sin(t*7f+p.Phase*3f)*25f,0,0);}}
  }
  // ---- the flare-holder (v14; user: "make the animation for the flare person 10x better and smoother") ----
  // Moves like a person: eased walking (the rig's own walk cycle, stepping with the speed), turning to where it walks,
  // facing the grid while it waits and the road while it watches. Posed with the arm IK (CustomSkeleton.Solve: the hands
  // put where they should be, the elbows bending out) through a little choreography, every target eased critically
  // damped - no snaps:
  //   waiting      relaxed, flares low by the hips, breathing
  //   line-up      flares up to the chest, looking down the grid
  //   countdown    both flares overhead, swaying side to side, a pulse on each beat, a bounce in the knees
  //   GO           both flares dropped hard and out (the fastest easing), a lean into it
  //   off the road a jog to the kerb, flares held out to the sides
  //   watching     pumping the flares overhead in turn as the cars go, the head following them; ~6 s on the flares
  //                burn out and the arms come down
  void Flagger(Person p,MeetView v,float dt,float t){if(p.Actor==null)return;
   bool racing=v.Phase==MeetPhase.Racing;Vector3 side=v.Line+v.Right*(v.HalfWidth+1.6f)+v.Along*4f,front=v.Line+v.Along*4f;
   Vector3 target=racing&&v.PhaseTime>.45f?side:front;target.y=Ground(target,v.Spot.y);
   float top=racing?3.4f:1.9f; // jogs off the road, walks out to the grid
   if(dt>0f){p.Home=Vector3.SmoothDamp(p.Home,target,ref p.Vel,racing?.55f:.9f,top,dt);p.Home.y=Ground(p.Home,v.Spot.y);}
   Vector3 flat=new Vector3(p.Vel.x,0f,p.Vel.z);p.Speed=flat.magnitude;
   float want=p.Speed>.35f?Mathf.Atan2(flat.x,flat.z)*Mathf.Rad2Deg:racing?Mathf.Atan2(-v.Right.x,-v.Right.z)*Mathf.Rad2Deg:Mathf.Atan2(-v.Along.x,-v.Along.z)*Mathf.Rad2Deg;
   if(!p.Posed){p.Facing=want;}p.Facing=Mathf.SmoothDampAngle(p.Facing,want,ref p.FaceVel,.28f,720f,Math.Max(dt,1e-4f));
   p.Actor.transform.position=p.Home;p.Actor.transform.rotation=Quaternion.Euler(0f,p.Facing,0f);
   // the flares: burning till ~6 s into the race, then dying down; flickering on smooth noise
   float burn=racing&&v.PhaseTime>6f?0f:1f;p.Glow=Mathf.MoveTowards(p.Glow,burn,dt*(burn>p.Glow?3f:.6f));
   if(p.Glow<=.05f){for(int i=0;i<2;i++)RmFlares.Out(ref p.Fire[i]);}}
  // The pose, after the rig's walk or idle: spine lean, head, then both arms by IK to their eased hand targets.
  void FlaggerPose(Person p,MeetView v,float dt,float t){if(p.Rig==null||p.Actor==null)return;Transform root=p.Actor.transform;
   p.Rig.Sample(p.Speed>.15f?CitiesZombieLab.RigMotion.Walk:CitiesZombieLab.RigMotion.Idle,p.Phase,p.Speed);
   bool racing=v.Phase==MeetPhase.Racing,count=v.Phase==MeetPhase.Countdown,line=v.Phase==MeetPhase.Lineup||v.FlaresUp&&!count;float pt=v.PhaseTime;
   Vector3 l,r;float lean=0f,smooth=.16f;Vector3 look=-v.Along;
   if(count){float beat=pt-Mathf.Floor(pt),pulse=Mathf.Exp(-beat*7f)*.07f,sway=.2f*Mathf.Sin(t*2.6f),spread=.17f+.08f*Mathf.Sin(t*5.2f);
    l=new Vector3(-spread+sway,2.12f+pulse,.06f);r=new Vector3(spread+sway,2.12f+pulse+.03f*Mathf.Sin(t*5.2f+1f),.06f);lean=-5f;look=-v.Along+v.Right*.25f*Mathf.Sin(t*.9f);}
   else if(racing&&pt<.45f){l=new Vector3(-.62f,.92f,.42f);r=new Vector3(.62f,.92f,.42f);lean=14f;smooth=.055f;}
   else if(racing&&p.Speed>.6f){float bob=.06f*Mathf.Sin(t*9f);l=new Vector3(-.5f,1.3f+bob,.08f);r=new Vector3(.5f,1.3f-bob,.08f);lean=6f;look=new Vector3(p.Vel.x,0f,p.Vel.z);}
   else if(racing&&pt<6.5f){float a=Mathf.Max(0f,Mathf.Sin(t*5f)),b=Mathf.Max(0f,Mathf.Sin(t*5f+Mathf.PI));l=new Vector3(-.3f,1.62f+.48f*a,.12f);r=new Vector3(.3f,1.62f+.48f*b,.12f);look=v.Along+(-v.Right)*.6f;}
   else if(line){l=new Vector3(-.24f,1.36f,.34f);r=new Vector3(.24f,1.36f,.34f);look=-v.Along+v.Right*.4f*Mathf.Sin(t*.7f);}
   else{float br=.012f*Mathf.Sin(t*1.7f);l=new Vector3(-.3f,.95f+br,.16f);r=new Vector3(.3f,.95f+br,.16f);look=-v.Along+v.Right*.5f*Mathf.Sin(t*.35f);}
   // eased in the actor's frame (walking doesn't drag the hands behind), then put in the world
   if(!p.Posed){p.LH=l;p.RH=r;p.Look=look;p.Lean=lean;p.Posed=true;}
   float d=Math.Max(dt,1e-4f);p.LH=Vector3.SmoothDamp(p.LH,l,ref p.LHv,smooth,30f,d);p.RH=Vector3.SmoothDamp(p.RH,r,ref p.RHv,smooth,30f,d);p.Lean=Mathf.SmoothDamp(p.Lean,lean,ref p.LeanV,smooth*1.4f,400f,d);p.Look=Vector3.SmoothDamp(p.Look,look,ref p.Lookv,.35f,20f,d);
   Transform spine=p.Rig.Bone(HumanBodyBones.Spine),head=p.Rig.Bone(HumanBodyBones.Head);
   if(spine!=null&&Math.Abs(p.Lean)>.1f)spine.rotation=Quaternion.AngleAxis(p.Lean,root.right)*spine.rotation;
   if(head!=null){Vector3 lk=p.Look;lk.y=0f;if(lk.sqrMagnitude>.01f){Vector3 fw=root.forward;Vector3 ln=lk.normalized;float yaw=Mathf.Clamp(Mathf.Atan2(fw.z*ln.x-fw.x*ln.z,fw.x*ln.x+fw.z*ln.z)*Mathf.Rad2Deg,-55f,55f);head.rotation=Quaternion.AngleAxis(yaw,Vector3.up)*head.rotation;}}
   Arm(p,HumanBodyBones.LeftUpperArm,HumanBodyBones.LeftLowerArm,HumanBodyBones.LeftHand,root.TransformPoint(p.LH),root.TransformDirection(new Vector3(-1f,-.3f,-.6f)));
   Arm(p,HumanBodyBones.RightUpperArm,HumanBodyBones.RightLowerArm,HumanBodyBones.RightHand,root.TransformPoint(p.RH),root.TransformDirection(new Vector3(1f,-.3f,-.6f)));Held(p,0,HumanBodyBones.LeftHand,p.LH);Held(p,1,HumanBodyBones.RightHand,p.RH);}
  // The road flare in a hand (v22: the same as everywhere; it lights the road and smokes by itself).
  static readonly Color Flare=new Color(1f,.2f,.1f);
  static void Held(Person p,int k,HumanBodyBones hand,Vector3 rest){if(p.Glow<=.05f)return;Transform h=p.Rig.Bone(hand),r=p.Actor.transform;Vector3 at=h!=null?h.position:r.TransformPoint(rest);if(!RmFlares.Alive(p.Fire[k]))p.Fire[k]=RmFlares.Light(at,Flare,.6f);RmFlares.Move(p.Fire[k],at,r.rotation*new Quaternion(.17f,0f,k==0?.17f:-.17f,.97f));RmFlares.Fade(p.Fire[k],p.Glow);}
  static void Arm(Person p,HumanBodyBones u,HumanBodyBones l,HumanBodyBones h,Vector3 target,Vector3 bend){Transform a=p.Rig.Bone(u),b=p.Rig.Bone(l),c=p.Rig.Bone(h);if(a==null||b==null||c==null)return;try{CitiesZombieLab.CustomSkeleton.Solve(a,b,c,target,bend);}catch(Exception){}}
  Scene Build(MeetView v){
   Scene s=new Scene{Root=new GameObject("Street Racing meet "+v.Id)};
   s.Marker=new GameObject("Race meet marker");s.Marker.transform.SetParent(s.Root.transform,false);
   s.Flag=GameObject.CreatePrimitive(PrimitiveType.Quad);Strip(s.Flag);s.Flag.transform.SetParent(s.Marker.transform,false);s.Flag.transform.localScale=new Vector3(9f,5.6f,1f);s.Flag.GetComponent<Renderer>().sharedMaterial=flagMaterial;
   GameObject back=GameObject.CreatePrimitive(PrimitiveType.Quad);Strip(back);back.transform.SetParent(s.Flag.transform,false);back.transform.localRotation=Quaternion.Euler(0,180,0);back.GetComponent<Renderer>().sharedMaterial=flagMaterial;
   Gantry(s,v);
   s.Line=GameObject.CreatePrimitive(PrimitiveType.Cube);Strip(s.Line);s.Line.transform.SetParent(s.Root.transform,false);Vector3 line=v.Line;line.y=Ground(line,v.Spot.y)+.04f;s.Line.transform.position=line;s.Line.transform.rotation=Quaternion.LookRotation(v.Along);s.Line.transform.localScale=new Vector3(v.HalfWidth*2f,.02f,.9f);s.Line.GetComponent<Renderer>().sharedMaterial=lineMaterial;
   return s;
  }
  // The start gantry over the line: two posts, a beam, five lamps facing the grid, a checkered start/finish banner.
  void Gantry(Scene s,MeetView v){s.Gantry=new GameObject("Race start gantry");s.Gantry.transform.SetParent(s.Root.transform,false);float span=v.HalfWidth+1.2f;
   for(int side=-1;side<=1;side+=2)Block(s.Gantry,new Vector3(side*span,3.2f,0f),new Vector3(.35f,6.4f,.35f),metalMaterial);
   Block(s.Gantry,new Vector3(0f,6.3f,0f),new Vector3(span*2f+.35f,.55f,.5f),metalMaterial);Block(s.Gantry,new Vector3(0f,5.45f,0f),new Vector3(span*2f,.9f,.08f),lineMaterial);
   s.Lamps=new Renderer[5];for(int i=0;i<5;i++){GameObject lamp=GameObject.CreatePrimitive(PrimitiveType.Sphere);Strip(lamp);lamp.transform.SetParent(s.Gantry.transform,false);lamp.transform.localPosition=new Vector3((i-2)*.8f,6.3f,-.32f);lamp.transform.localScale=Vector3.one*.45f;Renderer r=lamp.GetComponent<Renderer>();r.material=new Material(lampMaterial);s.Lamps[i]=r;}
   GameObject ll=new GameObject("Race gantry light");ll.transform.SetParent(s.Gantry.transform,false);ll.transform.localPosition=new Vector3(0f,6.3f,-1.4f);s.LampLight=ll.AddComponent<Light>();s.LampLight.type=LightType.Point;s.LampLight.range=18f;s.LampLight.shadows=LightShadows.None;s.LampLight.enabled=false;
   GameObject fl=new GameObject("Race camera flash");fl.transform.SetParent(s.Root.transform,false);s.Flash=fl.AddComponent<Light>();s.Flash.type=LightType.Point;s.Flash.range=7f;s.Flash.intensity=6f;s.Flash.color=Color.white;s.Flash.shadows=LightShadows.None;s.Flash.enabled=false;}
  // The finish arch of a sprint: posts, a beam and a checkered banner across the road (its flares: RaceMarks.Arch).
  GameObject Arch(Scene s,float halfWidth){GameObject a=new GameObject("Race finish arch");a.transform.SetParent(s.Root.transform,false);float span=Math.Max(halfWidth,5f)+1.5f;
   for(int side=-1;side<=1;side+=2)Block(a,new Vector3(side*span,3.6f,0f),new Vector3(.45f,7.2f,.45f),metalMaterial);Block(a,new Vector3(0f,7f,0f),new Vector3(span*2f+.45f,.6f,.6f),metalMaterial);Block(a,new Vector3(0f,6.1f,0f),new Vector3(span*2f,1.2f,.08f),lineMaterial);
   return a;}
  // The checkpoint (index k among the heat's distinct ones) nearest the camera within 500 m, and the way the course
  // runs there (from the one before).
  static bool Gate(MeetView v,Vector3 eye,int k,out Vector3 at,out Vector3 dir){at=Vector3.zero;dir=Vector3.forward;Vector3[] g=v.Gates;
   List<int> order=new List<int>();for(int i=0;i<g.Length;i++){bool dup=false;foreach(int j in order)if((g[j]-g[i]).sqrMagnitude<30f*30f)dup=true;if(!dup)order.Add(i);}
   order.Sort((a,b)=>(g[a]-eye).sqrMagnitude.CompareTo((g[b]-eye).sqrMagnitude));if(k>=order.Count||(g[order[k]]-eye).sqrMagnitude>500f*500f)return false;
   int x=order[k];at=g[x];Vector3 from=x>0?g[x-1]:v.Line;dir=at-from;dir.y=0f;if(dir.sqrMagnitude<1f)dir=v.Along;dir.Normalize();return true;}
  // A fan at `home`, facing the road at `look`.
  void Fan(Scene s,MeetView v,Vector3 home,Vector3 look,List<Person> into,uint seed){CitizenInfo info=Pick(seed);if(info==null){into.Add(new Person());return;}Person p=new Person{Phase=(seed%97u)*.13f};home.y=Ground(home,v.Spot.y);p.Home=home;
   try{p.Actor=Instantiate(info.gameObject);}catch(Exception){into.Add(p);return;}
   p.Actor.name="Street Racing fan";p.Actor.transform.SetParent(s.Root.transform,true);p.Actor.SetActive(true);
   foreach(MonoBehaviour b in p.Actor.GetComponentsInChildren<MonoBehaviour>(true))b.enabled=false;foreach(Collider c in p.Actor.GetComponentsInChildren<Collider>(true))c.enabled=false;
   foreach(Renderer rd in p.Actor.GetComponentsInChildren<Renderer>(true)){rd.enabled=rd is SkinnedMeshRenderer;if(rd is SkinnedMeshRenderer)rd.gameObject.SetActive(true);}
   p.Animator=p.Actor.GetComponentInChildren<Animator>();if(p.Animator!=null){p.Animator.enabled=true;p.Animator.applyRootMotion=false;p.Animator.SetInteger(CitizenManager.instance.ID_State,0);p.Animator.SetFloat(CitizenManager.instance.ID_Speed,0);}
   p.Actor.transform.position=home;Vector3 to=look-home;to.y=0f;if(to.sqrMagnitude>.01f)p.Actor.transform.rotation=Quaternion.LookRotation(to);
   try{p.Rig=new CitiesZombieLab.CustomSkeleton(p.Actor);p.LeftArm=p.Rig.Bone(HumanBodyBones.LeftUpperArm);p.RightArm=p.Rig.Bone(HumanBodyBones.RightUpperArm);}catch(Exception){}
   if(p.LeftArm!=null)p.LeftRest=p.LeftArm.localRotation;if(p.RightArm!=null)p.RightRest=p.RightArm.localRotation;into.Add(p);}
  static GameObject Block(GameObject parent,Vector3 at,Vector3 size,Material m){GameObject b=GameObject.CreatePrimitive(PrimitiveType.Cube);Strip(b);b.transform.SetParent(parent.transform,false);b.transform.localPosition=at;b.transform.localScale=size;b.GetComponent<Renderer>().sharedMaterial=m;return b;}
  static void Strip(GameObject g){Collider c=g.GetComponent<Collider>();if(c!=null)Destroy(c);Renderer r=g.GetComponent<Renderer>();if(r!=null){r.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;r.receiveShadows=false;}}
  static float Ground(Vector3 p,float reference){try{return CityDrama.PedestrianRoutes.Ground(p,reference);}catch(Exception){return reference;}}
  // Person 0 is the flare-holder in front of the grid; the rest line both sidewalks around the start line.
  void AddPerson(Scene s,MeetView v,int index){
   CitizenInfo info=Pick(v.Seed+(uint)index*2654435761u);if(info==null)return;Person p=new Person{Flagger=index==0,Phase=index*.37f};
   System.Random r=new System.Random((int)(v.Seed^(uint)(index*7919)));
   if(p.Flagger){p.Home=v.Line+v.Along*4f;}else{int k=index-1;float side=k%2==0?1:-1;float along=-16f+(k/2)*3.4f+(float)r.NextDouble()*1.6f;p.Home=v.Line+v.Along*along+v.Right*side*(v.HalfWidth+1.6f+(float)r.NextDouble()*1.8f);}
   p.Home.y=Ground(p.Home,v.Spot.y);
   try{p.Actor=Instantiate(info.gameObject);}catch(Exception){return;}
   p.Actor.name="Street Racing meet person";p.Actor.transform.SetParent(s.Root.transform,true);p.Actor.SetActive(true);
   foreach(MonoBehaviour b in p.Actor.GetComponentsInChildren<MonoBehaviour>(true))b.enabled=false;foreach(Collider c in p.Actor.GetComponentsInChildren<Collider>(true))c.enabled=false;
   foreach(Renderer rd in p.Actor.GetComponentsInChildren<Renderer>(true)){rd.enabled=rd is SkinnedMeshRenderer;if(rd is SkinnedMeshRenderer)rd.gameObject.SetActive(true);}
   p.Animator=p.Actor.GetComponentInChildren<Animator>();if(p.Animator!=null){p.Animator.enabled=true;p.Animator.applyRootMotion=false;}
   p.Actor.transform.position=p.Home;Vector3 toRoad=v.Line-p.Home;toRoad.y=0;p.Actor.transform.rotation=p.Flagger?Quaternion.LookRotation(-v.Along):toRoad.sqrMagnitude>.01f?Quaternion.LookRotation(toRoad):Quaternion.identity;
   try{p.Rig=new CitiesZombieLab.CustomSkeleton(p.Actor);p.LeftArm=p.Rig.Bone(HumanBodyBones.LeftUpperArm);p.RightArm=p.Rig.Bone(HumanBodyBones.RightUpperArm);}catch(Exception){}
   if(p.LeftArm!=null)p.LeftRest=p.LeftArm.localRotation;if(p.RightArm!=null)p.RightRest=p.RightArm.localRotation;
   s.People.Add(p);
  }
  CitizenInfo Pick(uint seed){
   if(crowd==null){List<CitizenInfo> list=new List<CitizenInfo>();for(uint i=0;i<PrefabCollection<CitizenInfo>.LoadedCount();i++){CitizenInfo c=PrefabCollection<CitizenInfo>.GetLoaded(i);if(c!=null&&c.m_skinRenderer!=null&&c.m_citizenAI is ResidentAI&&c.m_agePhase>=Citizen.AgePhase.Young0)list.Add(c);}crowd=list.ToArray();}
   return crowd.Length==0?null:crowd[(int)(seed%(uint)crowd.Length)];
  }
  // a sign over each meet, from anywhere near: what is going on there (v20: the overlay kit's; the words made when they change)
  void Awake(){useGUILayout=false;Me=this;}
  static int guiErrors;
  void OnGUI(){if(!Street.Active||RacerMode.On||Event.current.type!=EventType.Repaint)return;Camera cam=Camera.main;if(cam==null)return;Color was=GUI.color;try{Signs(cam);}catch(Exception ex){GUI.color=was;if(guiErrors++<5)Debug.LogError("[StreetRacing] Signs over the meets: "+ex);}}
  void Signs(Camera cam){foreach(MeetView v in Meetups.Published){Scene s;if(v.Phase==MeetPhase.Dispersing||!scenes.TryGetValue(v.Id,out s)||RmCards.Shows(v.Id))continue;Vector2 at;float a;if(!Hud.Spot(cam,v.Spot+Vector3.up*34f,3600f,out at,out a))continue;
    int count=v.Phase==MeetPhase.Countdown&&RaceShow.CountdownOn?Mathf.Clamp(Mathf.CeilToInt(MeetRules.CountdownSeconds-v.PhaseTime),1,99):0,key=((int)v.Phase*100+count)*1000000+Mathf.Clamp(v.People,0,999)*1000+Mathf.Clamp(v.Needed,0,999);
    if(key!=s.SignKey){s.SignKey=key;s.Sign=UiExtras.Meet(v.Phase,v.People,v.Needed,count);}
    Hud.Tag(at,v.Phase==MeetPhase.Crowd||v.Phase==MeetPhase.Gathering?Ic.People:Ic.Flag,s.Sign,v.Phase==MeetPhase.Racing?Ui.Good:v.Phase==MeetPhase.Countdown?Ui.Warn:Color.white,a);}}
  // (a lamp of the start lights has a material of its own once it was coloured)
  static void Drop(Scene s){s.Fire.Free();foreach(Person p in s.People)for(int i=0;i<2;i++)RmFlares.Out(ref p.Fire[i]);if(s.Lamps!=null)foreach(Renderer r in s.Lamps)if(r!=null)Destroy(r.material);if(s.Root!=null)Destroy(s.Root);}
  void OnDestroy(){if(Me==this)Me=null;foreach(Scene s in scenes.Values)Drop(s);scenes.Clear();foreach(Light l in glows.Values)if(l!=null)Destroy(l.gameObject);glows.Clear();foreach(Light l in nitros.Values)if(l!=null)Destroy(l.gameObject);nitros.Clear();foreach(Material m in new[]{flagMaterial,lineMaterial,metalMaterial,lampMaterial})if(m!=null){if((m==flagMaterial||m==lineMaterial)&&m.mainTexture!=null)Destroy(m.mainTexture);Destroy(m);}if(smoke!=null)try{smoke.ReleaseEffect();}catch(Exception){}}
 }
}
