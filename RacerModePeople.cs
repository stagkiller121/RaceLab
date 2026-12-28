using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using UnityEngine;
using CitiesZombieLab;
namespace CitiesStreetRacing {
 // Racer mode: people who can be knocked over (v20; user: "make it to where you can also hit pedestrians and they ragdoll and
 // that also gets the police called").
 //  - A racer's car that meets somebody on foot or on a bicycle: the person is not drawn by the game and not moved by it for
 //    a while; a body with their own model and colours takes the knock (RmDoll, RacerModeDoll.cs), slides, lies a moment,
 //    gets up, and the person walks on from there. Everybody is treated the same, nobody is hurt, nothing counts in the
 //    city and nothing is saved: at any moment the city has an ordinary person standing in the street.
 //  - Most people see a car coming and step aside; animals always do and are never hit.
 //  - If one of the hooks below can't be put in, People can't be knocked over and everybody jumps clear, as before.
 // The game's side: who is held where they are, on the simulation's thread.
 public static class RmPeople {
  // Citizen, Info: whose number it was when they were hit (the city gives numbers out again). Gone: the city has them back, or has no more use for them.
  public sealed class Down {public ushort Id,Info;public uint Citizen;public volatile bool Gone;}
  static volatile bool works;static readonly Dictionary<ushort,Down> people=new Dictionary<ushort,Down>();static volatile int lying;
  static readonly bool[] bikes=new bool[65536]; // bicycles the mode has hidden
  public static readonly bool[] Hidden=new bool[65536];
  public static bool Works{get{return works;}}
  public static bool Live{get{return works&&RacerMode.People&&!RacerMode.folkOff;}} // (given up on after errors: everybody jumps clear again)
  public static int Count{get{return lying;}}
  static void Off(string what,Exception ex){works=false;Debug.LogWarning("[RaceLab] Racer mode: people can't be knocked over in this game ("+what+": "+ex.Message+"). The rest works.");}
  static HarmonyMethod Mine(string name){return new HarmonyMethod(typeof(RmPeople).GetMethod(name));}
  static MethodInfo Need(Type t,string name,params Type[] p){MethodInfo m=t.GetMethod(name,BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic,null,p,null);if(m==null)throw new Exception(t.Name+"."+name+" not found");return m;}
  // (when the city loads) Every person's own step ends in CitizenAI's; the private release is the one both ways of letting a person go come through.
  public static void Install(Harmony h){works=false;try{Type person=typeof(CitizenInstance).MakeByRefType();
    h.Patch(Need(typeof(CitizenAI),"SimulationStep",typeof(ushort),person,typeof(Vector3)),prefix:Mine("PersonHeld"));
    h.Patch(Need(typeof(CitizenManager),"ReleaseCitizenInstanceImplementation",typeof(ushort),person),prefix:Mine("PersonGone"));
    h.Patch(Need(typeof(VehicleManager),"ReleaseVehicle",typeof(ushort)),prefix:Mine("BikeGone"));works=true;}catch(Exception ex){Off("hooks",ex);}}
  // (when the mode is first used)
  public static void Drawing(Harmony h){if(!works)return;try{h.Patch(Need(typeof(CitizenInstance),"RenderInstance",typeof(RenderManager.CameraInfo),typeof(ushort)),prefix:Mine("Person"));}catch(Exception ex){Off("drawing",ex);}}
  public static bool Person(ushort instanceID,ref bool __result){if(RmCity.Now==null||!Hidden[instanceID])return true;__result=false;return false;}

  // ---- from Unity's thread ----
  // From now on they are ours (null: they are already).
  public static Down Hold(ushort id,uint citizen,ushort info){lock(people){if(people.ContainsKey(id))return null;Down d=new Down{Id=id,Citizen=citizen,Info=info};people[id]=d;lying=people.Count;Hidden[id]=true;return d;}}
  public static void Let(Down d,Vector3 at,float yaw){if(d.Gone)return;SimulationManager.instance.AddAction(delegate{PersonUp(d,at,yaw);});}
  public static void Nudge(ushort id,uint citizen,Vector3 step){SimulationManager.instance.AddAction(delegate{PersonAside(id,citizen,step);});}
  // Everything back (the mode is left, or the city closes: then there is nobody left to give back to).
  internal static void Reset(bool unload){if(unload){lock(people){foreach(Down d in people.Values)d.Gone=true;people.Clear();lying=0;}Array.Clear(Hidden,0,Hidden.Length);Array.Clear(bikes,0,bikes.Length);works=false;return;}
   if(lying==0)return;List<Down> all;lock(people)all=new List<Down>(people.Values);foreach(Down d in all)Let(d,new Vector3(float.NaN,0f,0f),0f);} /* (no place: where they stood) */

  // ---- the simulation's thread ----
  public static bool PersonHeld(ushort instanceID,ref CitizenInstance data){SimGuard.Look(instanceID);if(lying==0||!Hidden[instanceID])return true;
   lock(people){Down d;if(!people.TryGetValue(instanceID,out d))return true;
    if(data.m_citizen!=d.Citizen||data.m_infoIndex!=d.Info||(data.m_flags&CitizenInstance.Flags.Character)==0){Drop(d);return true;}return false;}}
  public static void PersonGone(ushort instance){if(lying==0||!Hidden[instance])return;lock(people){Down d;if(people.TryGetValue(instance,out d))Drop(d);}}
  static void Drop(Down d){people.Remove(d.Id);Hidden[d.Id]=false;lying=people.Count;d.Gone=true;}
  public static void PersonUp(Down d,Vector3 at,float yaw){Stand(CitizenManager.instance,d,at,yaw);}
  // On their feet again; where they were going, and their way there, the game still knows. (Placed first, shown after.)
  public static void Stand(CitizenManager cm,Down d,Vector3 at,float yaw){lock(people){Down k;if(!people.TryGetValue(d.Id,out k)||!ReferenceEquals(k,d))return;} /* (theirs until the Drop below; the game is called outside the lock) */
    try{ref CitizenInstance c=ref cm.m_instances.m_buffer[d.Id];const CitizenInstance.Flags need=CitizenInstance.Flags.Created|CitizenInstance.Flags.Character;
     if(c.m_citizen==d.Citizen&&c.m_infoIndex==d.Info&&(c.m_flags&(need|CitizenInstance.Flags.Deleted))==need){CitizenInstance.Frame f=c.GetLastFrameData();f.m_velocity=Vector3.zero;bool move=RmMath.Ok(at)&&RmMath.Ok(yaw);if(move){f.m_position=at;f.m_rotation=RmMath.Stand(yaw,Vector3.up);cm.RemoveFromGrid(d.Id,ref c);}
      c.m_frame0=c.m_frame1=c.m_frame2=c.m_frame3=f;if(move){cm.AddToGrid(d.Id,ref c);c.m_flags&=~(CitizenInstance.Flags.AtTarget|CitizenInstance.Flags.RequireSlowStart); /* (or whoever sat on a bench is shown sitting in the street) */
       if((c.m_flags&CitizenInstance.Flags.RidingBicycle)!=0&&c.m_citizen!=0)Bring(VehicleManager.instance,cm.m_citizens.m_buffer[c.m_citizen].m_vehicle,at,f.m_rotation);}}}
    finally{lock(people){Down k;if(people.TryGetValue(d.Id,out k)&&ReferenceEquals(k,d))Drop(d);}}}
  // A hidden bicycle goes with its rider: left where they were hit, it was seen sliding down the street after them.
  public static void Bring(VehicleManager vm,ushort id,Vector3 at,Quaternion q){if(id==0||!bikes[id])return;ref Vehicle v=ref vm.m_vehicles.m_buffer[id];if((v.m_flags&(Vehicle.Flags.Created|Vehicle.Flags.Spawned|Vehicle.Flags.Deleted))!=(Vehicle.Flags.Created|Vehicle.Flags.Spawned))return;
   Vehicle.Frame g=v.GetLastFrameData();g.m_position=at;g.m_rotation=q;g.m_velocity=Vector3.zero;vm.RemoveFromGrid(id,ref v,false);v.m_frame0=v.m_frame1=v.m_frame2=v.m_frame3=g;vm.AddToGrid(id,ref v,false);}
  public static void PersonAside(ushort id,uint citizen,Vector3 step){CitizenManager cm=CitizenManager.instance;ref CitizenInstance c=ref cm.m_instances.m_buffer[id];const CitizenInstance.Flags need=CitizenInstance.Flags.Created|CitizenInstance.Flags.Character;if(c.m_citizen==citizen&&(c.m_flags&need)==need&&!Hidden[id])Shift(cm,id,ref c,step);}
  // A person moved a little, and in the city's lists of who is where too. (Moved without that over the edge of a square of
  // the grid, the game took them out of the wrong list, and people dropped out of sight or stood in two lists at once.)
  public static void Shift(CitizenManager cm,ushort id,ref CitizenInstance c,Vector3 step){Vector3 a=c.GetLastFramePosition(),b=a+step;bool over=RmFolk.Cell(a.x)!=RmFolk.Cell(b.x)||RmFolk.Cell(a.z)!=RmFolk.Cell(b.z);if(over)cm.RemoveFromGrid(id,ref c);
   c.m_frame0.m_position+=step;c.m_frame1.m_position+=step;c.m_frame2.m_position+=step;c.m_frame3.m_position+=step;if(over)cm.AddToGrid(id,ref c);}
  // Those in a car's way step aside: most of them, in time or not; animals always.
  public static void Dodge(Vector3 p,Vector3 v){bool all=!Live;float speed=Mathf.Sqrt(v.x*v.x+v.z*v.z);if(speed<(all?3f:.4f)||!RmMath.Ok(p)||!RmMath.Ok(speed))return;Vector3 f=new Vector3(v.x/speed,0f,v.z/speed);CitizenManager cm=CitizenManager.instance;float ahead=Mathf.Clamp(speed*.9f,8f,45f);Vector3 m=p+f*(ahead*.5f);float r=ahead*.5f+4f;
   int x0=Mathf.Clamp((int)((m.x-r)/8f+1080f),0,2159),x1=Mathf.Clamp((int)((m.x+r)/8f+1080f),0,2159),z0=Mathf.Clamp((int)((m.z-r)/8f+1080f),0,2159),z1=Mathf.Clamp((int)((m.z+r)/8f+1080f),0,2159);
   for(int z=z0;z<=z1;z++)for(int x=x0;x<=x1;x++){ushort id=cm.m_citizenGrid[z*2160+x];int guard=0;while(id!=0&&guard++<65536){ref CitizenInstance c=ref cm.m_instances.m_buffer[id];ushort next=c.m_nextGridInstance;
     if((c.m_flags&(CitizenInstance.Flags.Created|CitizenInstance.Flags.Character))==(CitizenInstance.Flags.Created|CitizenInstance.Flags.Character)&&!Hidden[id]){Vector3 d=c.GetLastFramePosition()-p;float along=d.x*f.x+d.z*f.z,side=d.x*f.z-d.z*f.x;
      if(Math.Abs(side)<2.6f&&Math.Abs(d.y)<3f&&along<ahead&&along>-3f){float by=RmFolk.Aside(along,side,speed,ahead,id,all||Animal(ref c));if(by!=0f)Shift(cm,id,ref c,new Vector3(f.z*by,0f,-f.x*by));}}
     id=next;}}}
  static bool Animal(ref CitizenInstance c){CitizenInfo i=c.Info;return !ReferenceEquals(i,null)&&!ReferenceEquals(i.m_citizenAI,null)&&i.m_citizenAI.IsAnimal();}

  // ---- bicycles ----
  // A bicycle is moved by its rider, never by the hook that gives thrown cars back (RmHooks.Held is on CarAI), so one that was
  // held stayed out of sight for good (v20): it is only hidden, and seen again when RmHooks.Let says so. True: it is one.
  internal static bool Bike(ushort id,VehicleInfo info){if(!Bike(info))return false;bikes[id]=true;return true;}
  internal static bool Bike(VehicleInfo info){return !ReferenceEquals(info,null)&&(info.m_vehicleType&VehicleInfo.VehicleType.Bicycle)!=0;}
  // With people to knock over, a bicycle is not one of the cars in the way: whoever rides it is hit.
  internal static bool Skip(VehicleInfo info){return Live&&Bike(info);}
  public static void BikeGone(ushort vehicle){if(!bikes[vehicle])return;bikes[vehicle]=false;RmHooks.Hidden[vehicle]=false;}
 }

 public sealed partial class RmCity {
  // The ground under a point of somebody who has been knocked over, and what they can't go through.
  internal RmBody.Floor FolkFloor(RmNear n){return delegate(Vector3 at,out float y){float g;return Ground(n,at,.3f,out y,out g);};}
  internal void FolkBy(RmNear n,Vector3 p){Fresh(n,p,1.5f);}
  readonly List<RmContact> folkHits=new List<RmContact>();
  internal void FolkWalls(RmNear n,Vector3 mid,Vector3 v,float dt,List<RmDoll.Wall> into){into.Clear();float far=Mathf.Min(.6f,Mathf.Sqrt(v.x*v.x+v.z*v.z)*dt*.5f);Vector3 c=mid+new Vector3(v.x,0f,v.z)*(dt*.5f);RmBox b=new RmBox(c,0f,.45f+far,.45f+far);folkHits.Clear();Still(n,b,mid.y-.2f,mid.y+.3f,folkHits);
   for(int i=0;i<folkHits.Count&&into.Count<10;i++){RmContact h=folkHits[i];if(h.Break<=0f&&h.N.sqrMagnitude>.5f&&RmMath.Ok(h.Depth))into.Add(RmFolk.Wall(h,b));}}
  // Is there room to stand here (no wall, post or rail in it)?
  internal bool FolkRoom(RmNear n,Vector3 p){folkHits.Clear();Still(n,new RmBox(p,0f,.15f,.15f),p.y+.45f,p.y+1.2f,folkHits);for(int i=0;i<folkHits.Count;i++)if(folkHits[i].Break<=0f)return false;return true;}
  // A bicycle goes flying on its own; its vehicle is seen again when this one is taken away.
  internal RmThrown FolkBike(ushort id,VehicleInfo info,Vector3 p,float yaw,Vector3 car,System.Random r){Vector3 s=info.m_generatedInfo.m_size;RmMover m=new RmMover{Id=id,Info=info,P=p,Was=p,Yaw=yaw,Size=new Vector3(Math.Max(.5f,s.x),Math.Max(.8f,s.y),Math.Max(1f,s.z)),Mass=40f};
   Throw(m,Vector3.zero,p+new Vector3((float)r.NextDouble()-.5f,.35f,(float)r.NextDouble()-.5f),new Vector3(car.x*.6f,2f+car.magnitude*.05f,car.z*.6f)*m.Mass);int n=Thrown.Count-1;return n>=0&&Thrown[n].Id==id&&!Thrown[n].Parked?Thrown[n]:null;}
 }

 // Unity's thread: hits, bodies, getting up.
 public sealed partial class RacerMode {
  public static bool People=true; // the player's switch "People can be knocked over"
  const int FolkMost=8,FolkBodies=12;
  // A person's model, moved by us alone. J: its joints in RmDoll's order.
  sealed class FolkBody {
   internal GameObject Go;internal CitizenInfo Info;internal CustomSkeleton Rig;internal Material Paint;internal readonly Transform[] J=new Transform[RmDoll.N];internal Transform Trunk,Neck,Head;internal bool Whole; // Whole: every limb can be moved; otherwise it tumbles as one stiff piece
   internal readonly List<Transform> Moved=new List<Transform>();internal Quaternion[] Lay;internal Vector3 LayP;internal Quaternion LayQ;
   // how the bones lay to the body when it was hit
   Quaternion trunkQ,neckQ,headQ;Vector3 trunkP,headD;readonly Quaternion[] limbQ=new Quaternion[8];readonly Vector3[] limbD=new Vector3[8];readonly Vector3[] p=new Vector3[RmDoll.N];
   static readonly int[] from={RmDoll.ShL,RmDoll.ShR,RmDoll.ElL,RmDoll.ElR,RmDoll.HiL,RmDoll.HiR,RmDoll.KnL,RmDoll.KnR},to={RmDoll.ElL,RmDoll.ElR,RmDoll.HaL,RmDoll.HaR,RmDoll.KnL,RmDoll.KnR,RmDoll.FoL,RmDoll.FoR}; // (upper before lower)
   static readonly HumanBodyBones[] roles={HumanBodyBones.Head,HumanBodyBones.LeftUpperArm,HumanBodyBones.RightUpperArm,HumanBodyBones.LeftLowerArm,HumanBodyBones.RightLowerArm,HumanBodyBones.LeftHand,HumanBodyBones.RightHand,HumanBodyBones.LeftUpperLeg,HumanBodyBones.RightUpperLeg,HumanBodyBones.LeftLowerLeg,HumanBodyBones.RightLowerLeg,HumanBodyBones.LeftFoot,HumanBodyBones.RightFoot};
   internal void Find(){Trunk=Go.transform;Whole=false;if(Rig==null||!Rig.Ready)return;bool all=true;for(int i=0;i<RmDoll.N;i++){J[i]=Rig.Bone(roles[i]);if(J[i]==null)all=false;}Transform hips=Rig.Bone(HumanBodyBones.Hips);if(!all||hips==null)return;
    // the bone everything hangs from: the hips, or what is above them if the limbs don't hang from the hips themselves
    while(hips!=Go.transform&&!Holds(hips)){hips=hips.parent;if(hips==null)return;}if(hips==Go.transform)return;for(int s=0;s<2;s++)if(!J[RmDoll.ElL+s].IsChildOf(J[RmDoll.ShL+s])||!J[RmDoll.HaL+s].IsChildOf(J[RmDoll.ElL+s])||!J[RmDoll.KnL+s].IsChildOf(J[RmDoll.HiL+s])||!J[RmDoll.FoL+s].IsChildOf(J[RmDoll.KnL+s]))return;
    Trunk=hips;Head=J[RmDoll.Head];Neck=Rig.Bone(HumanBodyBones.Neck);if(Neck==Head||Neck!=null&&!Head.IsChildOf(Neck))Neck=null;Whole=true;
    foreach(HumanBodyBones b in new[]{HumanBodyBones.Spine,HumanBodyBones.Chest,HumanBodyBones.Neck})Move(Rig.Bone(b));foreach(Transform t in J)Move(t);Lay=new Quaternion[Moved.Count];}
   void Move(Transform t){if(t!=null&&t!=Trunk&&!Moved.Contains(t))Moved.Add(t);}
   bool Holds(Transform t){return Head_().IsChildOf(t)&&J[RmDoll.ShL].IsChildOf(t)&&J[RmDoll.ShR].IsChildOf(t)&&J[RmDoll.HiL].IsChildOf(t)&&J[RmDoll.HiR].IsChildOf(t);}
   Transform Head_(){return J[RmDoll.Head];}
   internal void Place(Vector3 at,float yaw,RigMotion how,float time,float speed){Go.transform.position=at;Go.transform.rotation=RmMath.Stand(yaw,Vector3.up);if(Rig!=null&&Rig.Ready){Rig.Root.localPosition=Vector3.zero;Rig.Root.localRotation=Quaternion.identity;Rig.Sample(how,time,speed);}}
   // Where its joints are now.
   internal void Read(Vector3[] into,Vector3 at,float yaw){Vector3 right=new Vector3(Mathf.Cos(yaw),0f,-Mathf.Sin(yaw));if(Whole){for(int i=0;i<RmDoll.N;i++)into[i]=J[i].position;RmDoll.Spread(into,RmDoll.ShL,RmDoll.ShR,right,.09f);RmDoll.Spread(into,RmDoll.HiL,RmDoll.HiR,right,.09f);into[RmDoll.Head]+=RmTurn.Unit(into[RmDoll.ShL]+into[RmDoll.ShR]-into[RmDoll.HiL]-into[RmDoll.HiR],Vector3.up)*.1f;if(RmDoll.Good(into))return;}
    RmDoll.Man(at,yaw,Info.m_height,into);}
   internal void Bind(RmDoll d){Quaternion t=RmTurn.Frame(d.Front,d.Up),i=RmTurn.Inv(t);trunkQ=i*Trunk.rotation;trunkP=i*(Trunk.position-d.Hips);if(!Whole)return;headQ=i*Head.rotation;if(Neck!=null)neckQ=i*Neck.rotation;headD=i*RmTurn.Unit(d.P[RmDoll.Head]-(d.P[RmDoll.ShL]+d.P[RmDoll.ShR])*.5f,Vector3.up);
    for(int k=0;k<8;k++){limbQ[k]=i*J[from[k]].rotation;limbD[k]=i*RmTurn.Unit(d.P[to[k]]-d.P[from[k]],Vector3.down);}}
   // The model as the doll lies, a of the way from its last step to this one.
   internal void Pose(RmDoll d,float a){for(int i=0;i<RmDoll.N;i++){p[i]=d.Was[i]+(d.P[i]-d.Was[i])*a;if(!RmMath.Ok(p[i]))return;}
    Vector3 hip=(p[RmDoll.HiL]+p[RmDoll.HiR])*.5f,sh=(p[RmDoll.ShL]+p[RmDoll.ShR])*.5f,up=RmTurn.Unit(sh-hip,Vector3.up);Quaternion t=RmTurn.Frame(Vector3.Cross(p[RmDoll.ShR]-p[RmDoll.ShL]+p[RmDoll.HiR]-p[RmDoll.HiL],up),up);
    if(!Whole){Trunk.rotation=t*trunkQ;Trunk.position=hip+t*trunkP;return;}
    Go.transform.position=hip;Trunk.rotation=t*trunkQ;Trunk.position=hip+t*trunkP; /* (the rest of the body hangs from it as it did) */
    Vector3 now=RmTurn.Unit(p[RmDoll.Head]-sh,up);Quaternion s=RmTurn.Swing(t*headD,now);if(Neck!=null)Neck.rotation=RmMath.Norm(Quaternion.Slerp(t,s*t,.5f))*neckQ;Head.rotation=s*t*headQ;
    for(int k=0;k<8;k++)J[from[k]].rotation=RmTurn.Swing(t*limbD[k],RmTurn.Unit(p[to[k]]-p[from[k]],t*limbD[k]))*t*limbQ[k];}
   internal void Lying(){LayP=Trunk.position;LayQ=Trunk.rotation;for(int k=0;k<Moved.Count;k++)Lay[k]=Moved[k].localRotation;}
   // From how it lay to standing at a place, k 0-1.
   internal void Rise(Vector3 at,float yaw,float k,float time){Place(at,yaw,RigMotion.Idle,time,0f);float turn=Mathf.SmoothStep(0f,1f,Mathf.Clamp01(k*1.25f)),lift=Mathf.SmoothStep(0f,1f,k);Quaternion q=Trunk.rotation;Vector3 w=Trunk.position;
    Trunk.rotation=Quaternion.Slerp(LayQ,q,turn);Trunk.position=new Vector3(Mathf.Lerp(LayP.x,w.x,lift),Mathf.Lerp(LayP.y,w.y,lift),Mathf.Lerp(LayP.z,w.z,lift));for(int i=0;i<Moved.Count;i++)Moved[i].localRotation=Quaternion.Slerp(Lay[i],Moved[i].localRotation,turn);}
   // On a motorcycle that stands at p, turned q (its lean in it): hips on the seat, bent forward, hands on the bars, feet on the
   // pegs - or one on the road when it stands. hip: the seat, from the bike's middle at the ground.
   internal void Sit(Vector3 p,Quaternion q,Vector3 hip,bool foot){Vector3 r=q*Vector3.right,u=q*Vector3.up,f=q*Vector3.forward;Go.transform.position=p;Go.transform.rotation=q;if(!Whole){Go.transform.position=p+q*new Vector3(0f,hip.y-.85f,hip.z);return;}
    Rig.Root.localPosition=Vector3.zero;Rig.Root.localRotation=Quaternion.identity;Rig.Reset();Trunk.position=p+q*hip;
    Transform spine=Rig.Bone(HumanBodyBones.Spine);if(spine!=null&&spine!=Trunk)spine.rotation=RmMath.Axis(r,.5f)*spine.rotation;else Trunk.rotation=RmMath.Axis(r,.5f)*Trunk.rotation;Head.rotation=RmMath.Axis(r,-.38f)*Head.rotation;
    for(int s=0;s<2;s++){float side=s==0?-1f:1f;Vector3 to=foot&&s==0?p+q*new Vector3(-.34f,.1f,hip.z+.24f):p+q*new Vector3(side*.19f,.37f,hip.z+.1f);Quaternion shoe=J[RmDoll.FoL+s].rotation;CustomSkeleton.Solve(J[RmDoll.HiL+s],J[RmDoll.KnL+s],J[RmDoll.FoL+s],to,f+r*(side*.25f));J[RmDoll.FoL+s].rotation=shoe;
     CustomSkeleton.Solve(J[RmDoll.ShL+s],J[RmDoll.ElL+s],J[RmDoll.HaL+s],p+q*new Vector3(side*.31f,1.04f,hip.z+.64f),r*(side*.8f)-u*.7f);}}
   internal void Free(){if(Go!=null)Destroy(Go);if(Paint!=null)Destroy(Paint);Go=null;Paint=null;}
  }
  enum FolkIs {Falling,Lying,Rising,Given} // Given: back to the city, their body stays until the city shows them
  sealed class FolkOne {internal RmPeople.Down Who;internal FolkBody Body;internal RmDoll Doll;internal readonly RmNear Near=new RmNear();internal RmBody.Floor Floor;internal FolkIs Is;internal float Age,In,Yaw;internal Vector3 From,At;internal float FromYaw;internal RmThrown Bike;internal bool Dust;}
  readonly List<FolkOne> folk=new List<FolkOne>();readonly List<FolkBody> folkPool=new List<FolkBody>();readonly HashSet<CitizenInfo> folkBad=new HashSet<CitizenInfo>();readonly Dictionary<ushort,float> folkSpared=new Dictionary<ushort,float>();readonly Vector3[] folkP=new Vector3[RmDoll.N];
  GameObject folkRoot;int folkErrors,folkMade,folkKnocks;internal static volatile bool folkOff;float folkWarm,folkSaid=-9f;

  // Once a picture, after the cars have moved.
  void Folk(float dt){if(folkOff)return;try{Folk_(dt);}
   catch(Exception ex){Debug.LogWarning("[RaceLab] Racer mode, people: "+ex);Try(FolkClear);if(++folkErrors>=4){folkOff=true;Debug.LogWarning("[RaceLab] Racer mode: people can't be knocked over any more until the mode is started again.");}}}
  void Folk_(float dt){if(!RmPeople.Live){if(folk.Count>0||folkPool.Count>0)FolkClear();return;}
   folkMade=1;folkKnocks=2;for(int k=0;k<rides.Count;k++){Ride r=rides[k]; /* (by number: a hit can bring a police car into the list) */if(!r.Gone&&r.C.Speed>=RmFolk.Hard&&r.C.Sane&&(r.C.P-city.Focus).sqrMagnitude<150f*150f)FolkHits(r,dt);}
   for(int k=folk.Count-1;k>=0;k--)if(!FolkStep(folk[k],dt)){FolkBack(folk[k].Body);folk.RemoveAt(k);}
   FolkSeen();if(folkSpared.Count>200)folkSpared.Clear();
   if((folkWarm-=dt)<=0f){folkWarm=1.5f;if(folkMade>0)FolkReady();}}

  // Who does this car meet?
  void FolkHits(Ride r,float dt){CitizenManager cm=CitizenManager.instance;RmCar c=r.C;float half=c.HalfWidth,len=c.S.Size.z*.5f,reach=len+half+4f+c.Speed*dt; /* (they are drawn half a second behind where the game has them) */
   int x0=RmFolk.Cell(c.P.x-reach),x1=RmFolk.Cell(c.P.x+reach),z0=RmFolk.Cell(c.P.z-reach),z1=RmFolk.Cell(c.P.z+reach);
   const CitizenInstance.Flags need=CitizenInstance.Flags.Created|CitizenInstance.Flags.Character,not=CitizenInstance.Flags.Deleted|CitizenInstance.Flags.Underground|CitizenInstance.Flags.InsideBuilding|CitizenInstance.Flags.Blown|CitizenInstance.Flags.Floating|CitizenInstance.Flags.EnteringVehicle;
   for(int z=z0;z<=z1;z++)for(int x=x0;x<=x1;x++){ushort id=cm.m_citizenGrid[z*2160+x];int guard=0;while(id!=0&&guard++<4096){CitizenInstance p=cm.m_instances.m_buffer[id];ushort at=id;id=p.m_nextGridInstance; /* (a copy: the simulation goes on moving them meanwhile) */
     if((p.m_flags&(need|not))!=need||RmPeople.Hidden[at])continue;Vector3 w;Quaternion q;p.GetSmoothPosition(at,out w,out q);if(!RmMath.Ok(w)||!RmFolk.Hit(c.P,c.Yaw,half,len,c.V,dt,w))continue;
     CitizenInfo info=p.Info;if(info==null||info.m_citizenAI==null||info.m_citizenAI.IsAnimal())continue;float till;if(folkSpared.TryGetValue(at,out till)&&Time.time<till)continue;if(folkKnocks<=0)return;
     FolkKnock(r,at,ref p,info,w,q);}}}
  void FolkKnock(Ride r,ushort id,ref CitizenInstance p,CitizenInfo info,Vector3 at,Quaternion q){RmCar c=r.C;float side=RmFolk.Side(c.P,c.V,c.HalfWidth,at);
   FolkBody body=null;bool wait=false;if(FolkSlot())body=FolkTake(info,out wait);if(wait)return; /* (one new body a picture: they are still in the car's way in the next) */
   if(body==null){folkSpared[id]=Time.time+.4f;Vector3 f=c.V/Math.Max(1f,c.V.magnitude);RmPeople.Nudge(id,p.m_citizen,new Vector3(f.z,0f,-f.x)*((side>=0f?1f:-1f)*(c.HalfWidth+.9f-Math.Abs(side)*(c.HalfWidth+.35f))));return;}
   RmPeople.Down who=RmPeople.Hold(id,p.m_citizen,p.m_infoIndex);if(who==null){FolkBack(body);return;}folkKnocks--;
   Vector3 face=q*Vector3.forward;float yaw=RmMath.Ok(face)&&face.x*face.x+face.z*face.z>.01f?Mathf.Atan2(face.x,face.z):0f;
   FolkOne n=new FolkOne{Who=who,Body=body,From=at,FromYaw=yaw,At=at,Yaw=yaw};folk.Add(n);city.FolkBy(n.Near,at);n.Floor=city.FolkFloor(n.Near); /* (from here on whatever goes wrong gives them back) */
   FolkColour(body,id,ref p);body.Go.SetActive(true);body.Place(at,yaw,RigMotion.Walk,id*.37f+Time.time,p.GetLastFrameData().m_velocity.sqrMagnitude>.01f?1f:0f);FolkTopple(n,c,at,yaw);
   if((p.m_flags&CitizenInstance.Flags.RidingBicycle)!=0&&p.m_citizen!=0){ushort v=CitizenManager.instance.m_citizens.m_buffer[p.m_citizen].m_vehicle;if(v!=0&&!RmHooks.Hidden[v]){VehicleInfo b=VehicleManager.instance.m_vehicles.m_buffer[v].Info;if(b!=null&&b.m_generatedInfo!=null&&RmPeople.Bike(b))n.Bike=city.FolkBike(v,b,at,yaw,c.V,rnd);}}
   c.V*=.97f;FolkDust(at+Vector3.up*.5f,c.V*.12f,4);FolkThud(at,5f);if(r==me){combo=0f;if(Time.time-folkSaid>1.2f){folkSaid=Time.time;Popup("WATCH OUT!",1f,Color.white);}}
   if(!r.Cop)Crime(r,18f,at,true);}
  // The knock itself, from however the body is just now.
  void FolkTopple(FolkOne n,RmCar c,Vector3 at,float yaw){n.Body.Read(folkP,at,yaw);n.Doll=new RmDoll(folkP);Vector3 v,spin;RmDoll.Launch(c.V,RmFolk.Side(c.P,c.V,c.HalfWidth,at),out v,out spin);n.Body.Bind(n.Doll);n.Doll.Knock(v,spin,rnd);n.Is=FolkIs.Falling;n.In=0f;n.Dust=false;}
  static void FolkColour(FolkBody b,ushort id,ref CitizenInstance p){if(b.Paint==null)return;CitizenManager cm=CitizenManager.instance;b.Paint.color=b.Info.m_citizenAI.GetColor(id,ref p,InfoManager.InfoMode.None,InfoManager.SubInfoMode.Default);
   if(b.Info.m_hasFourColorChannels){Color x,y,z;b.Info.m_citizenAI.GetExtraColors(id,out x,out y,out z);b.Paint.SetColor(cm.ID_ColorV1,x);b.Paint.SetColor(cm.ID_ColorV2,y);b.Paint.SetColor(cm.ID_ColorV3,z);}}
  static void FolkDust(Vector3 at,Vector3 v,int n){if(RaceFx.Me==null)return;for(int k=0;k<n;k++)RaceFx.Me.RmSmoke(at+UnityEngine.Random.insideUnitSphere*.35f,v+UnityEngine.Random.insideUnitSphere*.7f+Vector3.up*.5f,.5f+.2f*UnityEngine.Random.value,.6f,new Color(.84f,.8f,.72f,.35f),1f,.1f);}
  void FolkThud(Vector3 at,float hard){if(sound!=null&&(at-me.C.P).sqrMagnitude<45f*45f)sound.Hit(hard,0);}

  // One of them, a moment on. False: done with.
  bool FolkStep(FolkOne n,float dt){n.Age+=dt;n.In+=dt;
   if(n.Is==FolkIs.Given)return !n.Who.Gone&&n.In<5f;
   Vector3 mid=n.Is==FolkIs.Rising?n.At:n.Doll.Mid;if(!RmMath.Ok(mid)||!n.Doll.Sane){FolkGive(n,n.From,n.FromYaw);return true;}
   if((mid-city.Focus).sqrMagnitude>170f*170f||n.Age>20f||mid.y<n.From.y-150f){FolkGiveHere(n);return true;}
   if(n.Is==FolkIs.Rising){foreach(Ride r in rides)if(r.C.Speed>=RmFolk.Hard&&r.C.Sane&&RmFolk.Hit(r.C.P,r.C.Yaw,r.C.HalfWidth-.2f,r.C.S.Size.z*.5f-.2f,r.C.V,dt,n.At)){FolkTopple(n,r.C,n.At,n.Yaw);FolkThud(n.At,4f);return true;}
    float k=n.In/1.1f;if(k>=1f){n.Body.Place(n.At,n.Yaw,RigMotion.Idle,n.Age,0f);FolkGive(n,n.At,n.Yaw);}else n.Body.Rise(n.At,n.Yaw,k,n.Age);return true;}
   if(n.Is==FolkIs.Lying){foreach(Ride r in rides)if(r.C.Speed>2f&&r.C.Sane&&RmFolk.Hit(r.C.P,r.C.Yaw,r.C.HalfWidth,r.C.S.Size.z*.5f,r.C.V,dt,mid)){n.Doll.Wake();n.Is=FolkIs.Falling;n.In=0f;FolkThud(mid,3f);break;}
    if(n.Is==FolkIs.Lying){if(n.In<1.5f)return true;Vector3 at;if(!FolkSpot(n,out at)){FolkGive(n,n.From,n.FromYaw);return true;}if(!FolkClearOf(n,ref at))return true;n.At=at;n.Yaw=n.Doll.Facing;n.Body.Lying();n.Is=FolkIs.Rising;n.In=0f;return true;}}
   // falling
   float a=DollStep(n.Doll,n.Near,n.Floor,dt,null);n.Body.Pose(n.Doll,a);if(!n.Dust&&n.Doll.Landed){n.Dust=true;Vector3 g=n.Doll.Hips;FolkDust(g,n.Doll.Drift*.15f,3);FolkThud(g,3f);}
   if(n.Doll.Rest){n.Is=FolkIs.Lying;n.In=0f;}return true;}
  // One that is falling, a moment on, among the walls and cars there are (not: a bike that doesn't run into its own rider).
  float DollStep(RmDoll doll,RmNear near,RmBody.Floor floor,float dt,Ride not){Vector3 mid=doll.Mid;city.FolkBy(near,mid);city.FolkWalls(near,mid,doll.Drift,dt,doll.Walls);List<RmDoll.Car> cars=doll.Cars;cars.Clear();
   foreach(Ride r in rides){if(r==not)continue;RmCar c=r.C;Vector3 d=c.P-mid;if(d.x*d.x+d.z*d.z<64f&&Math.Abs(d.y)<4f&&c.Sane)cars.Add(new RmDoll.Car{P=c.P,V=c.V,Yaw=c.Yaw,Half=c.HalfWidth,Long=c.S.Size.z*.5f,High=c.S.Size.y});}
   foreach(RmMover m in city.Close){Vector3 d=m.P-mid;float far=m.Size.z*.5f+3f;if(d.x*d.x+d.z*d.z<far*far&&Math.Abs(d.y)<4f)cars.Add(new RmDoll.Car{P=m.P,V=m.V,Yaw=m.Yaw,Half=m.Size.x*.48f,Long=m.Size.z*.49f,High=m.Size.y});}
   return doll.Go(dt,floor);}
  // Where somebody lying there can stand up: ground under their hips, out of the water, not in a wall.
  bool FolkSpot(FolkOne n,out Vector3 at){at=n.From;if(city==null||n.Doll==null||!n.Doll.Sane)return false;Vector3 h=n.Doll.Hips;city.FolkBy(n.Near,h);float y;if(!n.Floor(h+Vector3.up*.2f,out y)||!RmMath.Ok(y)||Math.Abs(h.y-y)>2.4f)return false;at=new Vector3(h.x,y,h.z);return FolkGround(n,at);}
  bool FolkGround(FolkOne n,Vector3 at){return TerrainManager.instance.WaterLevel(RmMath.Flat(at))<=at.y+.4f&&city.FolkRoom(n.Near,at);}
  // A car is where they would stand (they lie on its roof, or it stopped over them): beside it, if there is room; false: they
  // wait until it has gone.
  bool FolkClearOf(FolkOne n,ref Vector3 at){for(int tries=0;tries<3;tries++){bool car=false;Vector3 p=at,v=at;float yaw=0f,half=0f;foreach(Ride r in rides)if(FolkIn(r.C.P,r.C.Yaw,r.C.HalfWidth,r.C.S.Size.z*.5f,at)){car=true;p=r.C.P;v=r.C.V;yaw=r.C.Yaw;half=r.C.HalfWidth;break;}
    if(!car)foreach(RmMover m in city.Close)if(FolkIn(m.P,m.Yaw,m.Size.x*.5f,m.Size.z*.5f,at)){car=true;p=m.P;v=m.V;yaw=m.Yaw;half=m.Size.x*.5f;break;}
    if(!car)return true;if(tries==2||v.x*v.x+v.z*v.z>1f)return false;Vector3 right=new Vector3(Mathf.Cos(yaw),0f,-Mathf.Sin(yaw));float side=Vector3.Dot(at-p,right),to=(side>=0f?1f:-1f)*(half+.65f);bool found=false;
    for(int s=0;s<2&&!found;s++){Vector3 q=at+right*((s==0?to:-to)-side);float y;if(n.Floor(q+Vector3.up*.3f,out y)&&RmMath.Ok(y)&&Math.Abs(y-at.y)<1f){q.y=y;if(FolkGround(n,q)){at=q;found=true;}}}if(!found)return false;}return false;}
  static bool FolkIn(Vector3 car,float yaw,float half,float length,Vector3 at){return RmFolk.Hit(car,yaw,half-.05f,length-.05f,Vector3.zero,0f,at);}
  void FolkGive(FolkOne n,Vector3 at,float yaw){if(n.Is==FolkIs.Given)return;n.Is=FolkIs.Given;n.In=0f;folkSpared[n.Who.Id]=Time.time+1f;if(n.Bike!=null){n.Bike.B.Age=99f;n.Bike=null;} /* (taken away at the next look, and the real one is there again) */RmPeople.Let(n.Who,at,yaw);}
  void FolkGiveHere(FolkOne n){Vector3 at;if(n.Is==FolkIs.Rising)FolkGive(n,n.At,n.Yaw);else if(FolkSpot(n,out at))FolkGive(n,at,n.Doll.Facing);else FolkGive(n,n.From,n.FromYaw);}
  // Room for one more: if there is none, whoever has lain longest gets up now.
  bool FolkSlot(){int busy=0;FolkOne old=null;foreach(FolkOne n in folk){if(n.Is==FolkIs.Given)continue;busy++;if(n.Is!=FolkIs.Falling&&(old==null||n.Age>old.Age))old=n;}if(busy<FolkMost)return true;if(old==null)return false;FolkGiveHere(old);return true;}

  // ---- the bodies: kept for the next one who wears the same model ----
  FolkBody FolkTake(CitizenInfo info,out bool wait){wait=false;for(int k=folkPool.Count-1;k>=0;k--)if(folkPool[k].Info==info){FolkBody b=folkPool[k];folkPool.RemoveAt(k);if(b.Go!=null)return b;b.Free();}
   if(folkBad.Contains(info)||info.m_skinRenderer==null)return null;if(folkMade<=0){wait=true;return null;}folkMade--;FolkBody n=FolkMake(info);if(n==null)folkBad.Add(info);return n;}
  void FolkBack(FolkBody b){if(b==null)return;if(b.Go==null){b.Free();return;}b.Go.SetActive(false);folkPool.Add(b);while(folkPool.Count>0&&folkPool.Count+folk.Count>FolkBodies){folkPool[0].Free();folkPool.RemoveAt(0);}}
  FolkBody FolkMake(CitizenInfo info,GameObject under=null){FolkBody b=new FolkBody{Info=info};try{if(under==null){if(folkRoot==null)folkRoot=new GameObject("RaceLab racer mode people");under=folkRoot;}
    b.Go=Instantiate(info.gameObject);b.Go.name="RaceLab racer mode person";b.Go.transform.SetParent(under.transform,false);b.Go.SetActive(true);
    foreach(MonoBehaviour m in b.Go.GetComponentsInChildren<MonoBehaviour>(true))if(m!=null)m.enabled=false;foreach(Collider c in b.Go.GetComponentsInChildren<Collider>(true))c.enabled=false;
    // only the body itself is drawn: a handbag or umbrella isn't moved by our bones
    Mesh mesh=info.m_skinRenderer.sharedMesh;SkinnedMeshRenderer skin=null;foreach(Renderer rd in b.Go.GetComponentsInChildren<Renderer>(true)){SkinnedMeshRenderer s=rd as SkinnedMeshRenderer;bool body=s!=null&&skin==null&&s.sharedMesh==mesh;rd.enabled=body;if(body){skin=s;rd.gameObject.SetActive(true);}}
    if(skin==null||mesh==null||skin.sharedMaterial==null)throw new Exception("no body to draw");
    b.Rig=new CustomSkeleton(b.Go);b.Paint=new Material(skin.sharedMaterial);skin.sharedMaterial=b.Paint;skin.updateWhenOffscreen=true;skin.gameObject.layer=CitizenManager.instance.m_citizenLayer;
    if(!b.Rig.Ready)foreach(Animator a in b.Go.GetComponentsInChildren<Animator>(true)){a.applyRootMotion=false;a.speed=0f;}
    b.Find();b.Go.SetActive(false);return b;}
   catch(Exception ex){Debug.LogWarning("[RaceLab] Racer mode: no body for "+info.name+": "+ex.Message);b.Free();return null;}}
  // A few bodies are made before they are wanted, for the models walking near the player: making one takes a moment.
  void FolkReady(){if(folkPool.Count+folk.Count>=6)return;CitizenManager cm=CitizenManager.instance;Vector3 p=me.C.P+me.C.Forward*20f;int x0=RmFolk.Cell(p.x-32f),x1=RmFolk.Cell(p.x+32f),z0=RmFolk.Cell(p.z-32f),z1=RmFolk.Cell(p.z+32f);
   for(int z=z0;z<=z1;z++)for(int x=x0;x<=x1;x++){ushort id=cm.m_citizenGrid[z*2160+x];if(id==0||(cm.m_instances.m_buffer[id].m_flags&CitizenInstance.Flags.Character)==0)continue;CitizenInfo info=cm.m_instances.m_buffer[id].Info;if(info==null||info.m_citizenAI==null||info.m_skinRenderer==null||info.m_citizenAI.IsAnimal()||folkBad.Contains(info))continue;
     bool have=false;foreach(FolkBody b in folkPool)if(b.Info==info)have=true;if(have)continue;folkMade--;FolkBody n=FolkMake(info);if(n==null)folkBad.Add(info);else FolkBack(n);return;}}

  // Traffic brakes for whoever lies in the road (RmHooks.Mind), as it does for the racers; called after Publish.
  void FolkSeen(){int n=0;foreach(FolkOne f in folk)if(f.Is==FolkIs.Lying||f.Is==FolkIs.Rising||f.Is==FolkIs.Falling&&f.In>.7f)n++;if(n==0)return;RmHooks.Seen[] a=RmHooks.Racers,b=new RmHooks.Seen[a.Length+n];Array.Copy(a,b,a.Length);int k=a.Length;foreach(FolkOne f in folk)if(f.Is==FolkIs.Lying||f.Is==FolkIs.Rising||f.Is==FolkIs.Falling&&f.In>.7f)b[k++]=new RmHooks.Seen{P=f.Is==FolkIs.Rising?f.At:f.Doll.Hips,Half=.5f,Long=.9f};RmHooks.Racers=b;}
  // ... and the other drivers steer round them.
  void FolkBlocks(List<RmDriver.Block> into){foreach(FolkOne f in folk)if(f.Is!=FolkIs.Given)into.Add(new RmDriver.Block{P=f.Is==FolkIs.Rising?f.At:f.Doll.Hips,Half=.5f,Long=.6f});}

  // Everybody back on their feet where they lie, the bodies put away.
  void FolkClear(){foreach(FolkOne n in folk){try{FolkGiveHere(n);}catch(Exception){Try(delegate{RmPeople.Let(n.Who,n.From,n.FromYaw);});}}foreach(FolkOne n in folk)n.Body.Free();folk.Clear();foreach(FolkBody b in folkPool)b.Free();folkPool.Clear();if(folkRoot!=null)Destroy(folkRoot);folkRoot=null;}
  // The mode is left: every body, its paint and the object they hang under are destroyed.
  void FolkEnd(){try{FolkClear();}finally{folkBad.Clear();folkSpared.Clear();folkErrors=0;folkOff=false;folkWarm=0f;}}
 }
}
