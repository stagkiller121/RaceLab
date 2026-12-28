using System;
using System.Collections.Generic;
using UnityEngine;
namespace CitiesStreetRacing {
 // Police v6 (2026-10-30, user request):
 //  - Roadblocks are three police cars parked side by side across the road where the racer is heading (heat 2+).
 //    Racers that see one on their route take another way; hitting it is a crash.
 //  - Units in a pursuit drive like racers (their own top speed, acceleration and cornering); outside a pursuit they
 //    drive normally. (v10: their top speed scales with the racers' - Top speed slider - 84-98 km/h at the default:
 //    at 61-71 km/h every racer outran them since v8 sped the racers up.)
 //  - A unit that sees a racer calls in the free police cars close by, which join the chase.
 //  - Shoves: a unit side by side with a racer at speed can knock it off the road (besides the PIT from behind).
 //  - A police helicopter (heat 2+) shadows the racer, then flies far enough ahead to set up and drops a spike strip
 //    on the racer's road. (v11; user: "make sure that the helicopter uses one of the actualy assets already in the game or
 //    from a modded asset ... and make sure that the helicopter only spawns in if the player has a police station with a
 //    police helicopter available": it is a real police helicopter - one of the loaded police helicopter models, vanilla
 //    or workshop - sent from the nearest police helicopter depot with one to spare, taking off from its helipad; the
 //    pursuit flies it (CopterStep writes its frames) and hands it back to the game after, which sends it home. No depot
 //    with a free helicopter: no helicopter. It keeps the racer in sight from overhead, except in tunnels.)
 public struct ChopperView {public Vector3 Position,Look;public float Yaw;public bool Light;public int State;public ushort Vehicle;}
 sealed class Chopper {internal Chase C;internal Vector3 Pos,Vel,Drop,DropAlong;internal float DropHalf,StateAt,NextDrop;internal int State;internal bool Leaving;internal ushort Vehicle,Prefab,Depot;internal float LaunchY,Yaw,YawRate;}
 public static class BlockRules {
  public const int Units=3;public const float Reach=28f,JoinRange=300f,JoinEvery=4f,AvoidEvery=6f;
  // Slot k of n across the road: centred, spread over the usable width.
  public static float Slot(int k,int n,float halfWidth){if(n<=1)return 0f;float spread=Math.Max(2.6f,halfWidth*.68f);return (k-(n-1)*.5f)*spread;}
  // Side-by-side contact: the unit's centre beside the racer, overlapping along its length.
  public static bool Side(float x,float y,float z,float carLength){return Math.Abs(y)<1.5f&&Math.Abs(x)>1.2f&&Math.Abs(x)<2.9f&&Math.Abs(z)<carLength*.55f;}
  public static int ShoveChance(int heat){return Math.Min(60,25+heat*8);}
 }
 public static class ChopperRules {
  public const float Speed=28f,Cruise=45f,Low=9f,Shadow=30f,ShadowSeconds=6f,DropAhead=350f,DropAheadMin=220f,DescendSeconds=2.5f,ClimbSeconds=4f,Cooldown=25f,Arrive=18f,ClimbSpeed=7f;
  public const int Inbound=0,Shadowing=1,Ahead=2,Descend=3,Climb=4;
 }
 public static partial class Pursuits {
  public static volatile Vector3[] Blockades=new Vector3[0];public static volatile ChopperView[] Choppers=new ChopperView[0];public static volatile bool UseChopper=true;public static volatile int Blocks,Joined,Shoves,ChopperDrops;
  static readonly Few<Chopper> choppers=new Few<Chopper>();
  static readonly RacerStats[] policeStats=new RacerStats[65536];

  // ---- roadblocks ----
  // Where this unit parks in the chase's blockade (units with roles 2-4: Blocker; v11 - roles 1-3 before, which left the
  // lead alone on the racer's tail), recomputed when the racer passes it or turns away.
  static bool BlockadeSlot(Chase c,Patrol p,Vector3 suspect,Vector3 velocity,out Vector3 slot,out Quaternion rot){
   slot=Vector3.zero;rot=Quaternion.identity;
   bool stale=c.BlockAt==Vector3.zero;if(!stale){Vector3 to=c.BlockAt-suspect;to.y=0;stale=to.sqrMagnitude>450f*450f||to.sqrMagnitude>40f*40f&&velocity.sqrMagnitude>1f&&Vector3.Dot(to,velocity)<0f;}
   if(stale){Vector3 at,along;float half;if(!AheadOnPath(c.Suspect,PursuitRules.BlockAhead(velocity.magnitude)+60f,out at,out along,out half))return false;c.BlockAt=at;c.BlockAlong=along;c.BlockHalf=half;Blocks++;foreach(Patrol o in c.Cars)if(!o.OnFoot)o.Blocked=false;}
   int n=0;foreach(Patrol o in c.Cars)if(Blocker(o)&&!o.OnFoot)n++;int k=Math.Max(0,Math.Min(n-1,p.Role-2));
   Vector3 right=Vector3.Cross(Vector3.up,c.BlockAlong);slot=c.BlockAt+right*BlockRules.Slot(k,n,c.BlockHalf);slot.y=c.BlockAt.y;rot=Quaternion.LookRotation(k%2==0?right:-right);return true;}
  // Racer (or suspect) heading into a blockade on its route.
  internal static bool BlockadeAhead(ushort car,out Vector3 block){block=Vector3.zero;Vector3[] all=Blockades;if(all.Length==0)return false;
   for(float d=50f;d<=300f;d+=50f){Vector3 at,along;float half;if(!AheadOnPath(car,d,out at,out along,out half))return false;foreach(Vector3 b in all){Vector3 x=b-at;x.y=0;if(x.sqrMagnitude<BlockRules.Reach*BlockRules.Reach&&Math.Abs(b.y-at.y)<4f){block=b;return true;}}}
   return false;}
  static void PublishBlockades(){List<Vector3> list=new List<Vector3>();foreach(Chase c in chases){if(c.BlockAt==Vector3.zero)continue;foreach(Patrol p in c.Cars)if(p.Blocked&&!p.OnFoot){list.Add(c.BlockAt);break;}}Blockades=list.ToArray();}
  // A fleeing suspect sees the roadblock ahead and turns off.
  static void AvoidBlock(Chase c,Vehicle.Frame f){if(c.Foot!=0||Clock<c.AvoidAt||Street.IsRacer(c.Suspect))return;Vector3 block;if(!BlockadeAhead(c.Suspect,out block))return;c.AvoidAt=Clock+BlockRules.AvoidEvery;
   Vector3 away=f.m_position-block;away.y=0;if(away.sqrMagnitude<1f)away=Vector3.Cross(Vector3.up,f.m_velocity);Vector3 goal;if(Street.FleePoint(f.m_position,away.normalized,out goal)){Street.RouteTo(c.Suspect,goal);Status="Car "+c.Suspect+" spotted the roadblock and turned off.";}}

  // ---- backup ----
  static void JoinNearby(Chase c,Vector3 at){if(Clock<c.JoinAt)return;c.JoinAt=Clock+BlockRules.JoinEvery;if(c.Cars.Count>=8)return;Vehicle[] b=VehicleManager.instance.m_vehicles.m_buffer;
   foreach(ushort id in Street.NearbyVehicles(at,BlockRules.JoinRange)){ref Vehicle v=ref b[id];if(patrols.ContainsKey(id)||v.Info==null||!(v.Info.m_vehicleAI is PoliceCarAI)||(v.m_flags&(Vehicle.Flags.Spawned|Vehicle.Flags.Emergency2|Vehicle.Flags.Stopped))!=Vehicle.Flags.Spawned||v.Info.m_class.m_level>=ItemClass.Level.Level4||v.m_transferSize>0||ZombieOwns(id))continue;
    if((v.GetLastFramePosition()-at).sqrMagnitude>BlockRules.JoinRange*BlockRules.JoinRange)continue;
    Recruit(c,c.Cars.Count+1,false);Joined++;Note("A unit nearby joined the chase of car "+c.Suspect);if(!c.JoinAnnounced){c.JoinAnnounced=true;StreetNews.Post(StreetNews.Police,"Units in the area joining the pursuit "+StreetNews.Place(c.Suspect)+". #pursuit",c.Suspect);}break;}}

  // ---- racer-like driving in a pursuit ----
  internal static bool Chasing(ushort id){Patrol p;return Active&&patrols.TryGetValue(id,out p)&&!p.Blocked&&!p.OnFoot;}
  internal static RacerStats PoliceStats(ushort id){RacerStats s=policeStats[id];if(s==null){ref ColossalFramework.Math.Randomizer r=ref SimulationManager.instance.m_randomizer;float u1=r.Int32(1000u)/1000f,u2=r.Int32(1000u)/1000f,u3=r.Int32(1000u)/1000f;
    VehicleInfo own=VehicleManager.instance.m_vehicles.m_buffer[id].Info;s=RacerRules.Police(u1,u2,u3,own==null?null:CarBook.Duty(own.name));s.Top=Mathf.Clamp(s.Top*Mathf.Clamp(CarSetup.TopScale,.8f,2f),RacerRules.MinTop,RacerRules.MaxTop);s.LastYaw=float.NaN;policeStats[id]=s;}return s;}
  // The same car for the racing engine (v11): its top speed before the Top speed scale (the engine's car setup applies it).
  internal static RacerStats EngineStats(ushort id){RacerStats p=PoliceStats(id),s=RacerRules.Police(0f,0f,0f);s.Top=p.Top/Mathf.Clamp(CarSetup.TopScale,.8f,2f);s.Accel=p.Accel;s.Handling=p.Handling;s.Grip=p.Grip;s.Brakes=p.Brakes;return s;}
  static void ForgetPoliceStats(ushort id){policeStats[id]=null;}

  // ---- shoves ----
  static bool Shove(Chase c,Patrol p,ref Vehicle suspect,Vehicle.Frame f){ref Vehicle cop=ref VehicleManager.instance.m_vehicles.m_buffer[p.ID];Vector3 d=Quaternion.Inverse(f.m_rotation)*(cop.GetLastFramePosition()-f.m_position);
   if(!BlockRules.Side(d.x,d.y,d.z,suspect.Info.m_generatedInfo.m_size.z))return false;if(SimulationManager.instance.m_randomizer.Int32(100u)>=BlockRules.ShoveChance(c.Heat)){c.NextCrash=Clock+2;return false;}
   c.NextCrash=Clock+8;Spin(c.Suspect,f,d.x>0?-1.3f:1.3f,f.m_velocity.magnitude>9);c.Hits++;Shoves++;Note("Shove: unit "+p.ID+" knocked car "+c.Suspect+" sideways");ActionCamera.Request(c.Suspect,"Shoved off the road",4);
   StreetNews.Post(StreetNews.Police,"Officers shoved a street racer off the road "+StreetNews.Place(c.Suspect)+"! #pursuit",c.Suspect);return true;}

  // ---- the helicopter (every frame) ----
  static void ChopperStep(float dt){
   foreach(Chase c in chases){if(!UseChopper||c.Foot!=0||c.Heat<SpikeHeat||RoadDrama.CrashEngine.Owns(c.Suspect)||Clock<c.CopterAt)continue;bool has=false;foreach(Chopper h in choppers)if(h.C==c){has=true;break;}if(has)continue;
    c.CopterAt=Clock+20f;Vector3 s=VehicleManager.instance.m_vehicles.m_buffer[c.Suspect].GetLastFramePosition();ushort depot;ushort id=LaunchCopter(s,out depot);
    if(id==0){if(!c.NoCopterNoted){c.NoCopterNoted=true;Note("No helicopter for car "+c.Suspect+": no police helicopter depot with one free");}continue;}
    ref Vehicle hv=ref VehicleManager.instance.m_vehicles.m_buffer[id];Vector3 at=hv.GetLastFramePosition();Chopper nh=new Chopper{C=c,Pos=at,LaunchY=at.y,State=ChopperRules.Inbound,StateAt=Clock,Vehicle=id,Prefab=hv.m_infoIndex,Depot=depot,Yaw=Mathf.Atan2((s-at).x,(s-at).z)};choppers.Add(nh);copters[id]=nh;
    Note("Helicopter "+id+" took off from depot "+depot+" for car "+c.Suspect);StreetNews.Post(StreetNews.Police,"Air unit is up over the pursuit "+StreetNews.Place(c.Suspect)+". #pursuit",c.Suspect);}
   for(int i=choppers.Count-1;i>=0;i--){Chopper h=choppers[i];
    if(!Live(h.Vehicle,h.Prefab)){copters.Remove(h.Vehicle);choppers.RemoveAt(i);continue;} // the game took the helicopter away
    bool live=chases.Contains(h.C)&&h.C.Foot==0&&Live(h.C.Suspect,h.C.Prefab)&&!RoadDrama.CrashEngine.Owns(h.C.Suspect);if(!live&&!h.Leaving){h.Leaving=true;h.StateAt=Clock;}
    Vector3 goal;float since=Clock-h.StateAt;
    if(h.Leaving){HandBack(h);choppers.RemoveAt(i);continue;} // the chase is over: the game flies it (home, or to a crime)
    else{Vehicle.Frame f=VehicleManager.instance.m_vehicles.m_buffer[h.C.Suspect].GetLastFrameData();Vector3 heading=f.m_velocity.sqrMagnitude>1f?f.m_velocity.normalized:f.m_rotation*Vector3.forward;heading.y=0;
     switch(h.State){
      case ChopperRules.Inbound:goal=f.m_position-heading*ChopperRules.Shadow+Vector3.up*ChopperRules.Cruise;if(h.Pos.y<h.LaunchY+ChopperRules.Cruise*.6f&&Flat(h.Pos,goal)>60f)goal=new Vector3(h.Pos.x,h.LaunchY+ChopperRules.Cruise,h.Pos.z); // off the helipad: straight up first
       if(Flat(h.Pos,goal)<120f){h.State=ChopperRules.Shadowing;h.StateAt=Clock;}break;
      case ChopperRules.Shadowing:goal=f.m_position-heading*ChopperRules.Shadow+Vector3.up*ChopperRules.Cruise;
       if(Spikes&&since>=ChopperRules.ShadowSeconds&&Clock>=h.NextDrop&&!StreetSpikes.HasActive(h.C)){Vector3 at,along;float half;if(AheadOnPath(h.C.Suspect,ChopperRules.DropAhead,out at,out along,out half)&&Flat(at,f.m_position)>=ChopperRules.DropAheadMin){h.Drop=at;h.DropAlong=along;h.DropHalf=half;h.State=ChopperRules.Ahead;h.StateAt=Clock;}}break;
      case ChopperRules.Ahead:goal=h.Drop+Vector3.up*ChopperRules.Cruise;if(Flat(f.m_position,h.Drop)<60f||since>25f){h.State=ChopperRules.Shadowing;h.StateAt=Clock;h.NextDrop=Clock+8f;break;} // too late: the racer got there first
       if(Flat(h.Pos,h.Drop)<ChopperRules.Arrive){h.State=ChopperRules.Descend;h.StateAt=Clock;}break;
      case ChopperRules.Descend:goal=h.Drop+Vector3.up*ChopperRules.Low;if(since>=ChopperRules.DescendSeconds){StreetSpikes.Lay(h.C,h.Drop,h.DropAlong,h.DropHalf,Clock);ChopperDrops++;h.C.NextSpike=Clock+20f;h.NextDrop=Clock+ChopperRules.Cooldown;h.State=ChopperRules.Climb;h.StateAt=Clock;Status="The helicopter dropped a spike strip ahead of car "+h.C.Suspect+".";Note(Status);StreetNews.Post(StreetNews.Police,"Air unit dropped a spike strip in the racer's path "+StreetNews.PlaceAt(h.Drop)+". #pursuit",h.C.Suspect);}break;
      default:goal=h.Drop+Vector3.up*ChopperRules.Cruise;if(since>=ChopperRules.ClimbSeconds){h.State=ChopperRules.Shadowing;h.StateAt=Clock;}break;}}
    float top=h.State==ChopperRules.Inbound&&h.Pos.y<h.LaunchY+ChopperRules.Cruise*.6f?ChopperRules.ClimbSpeed:ChopperRules.Speed; // a steady climb off the pad
    Vector3 to=goal-h.Pos;float max=top*dt;Vector3 want=to.magnitude>max?to.normalized*top:to/Math.Max(dt,.001f);h.Vel=Vector3.Lerp(h.Vel,want,Mathf.Clamp01(dt*1.5f));h.Pos+=h.Vel*dt;
    // its heading: along its way when moving, else turned to the car it watches; the turn rate for the bank
    Vector3 flat=h.Vel;flat.y=0f;Vector3 face=flat.sqrMagnitude>16f?flat:VehicleManager.instance.m_vehicles.m_buffer[h.C.Suspect].GetLastFramePosition()-h.Pos;face.y=0f;
    if(face.sqrMagnitude>1f){float yaw=Mathf.Atan2(face.x,face.z),turn=Mathf.DeltaAngle(h.Yaw*Mathf.Rad2Deg,yaw*Mathf.Rad2Deg)*Mathf.Deg2Rad,step=Mathf.Clamp(turn,-1.2f*dt,1.2f*dt);h.Yaw+=step;h.YawRate=Mathf.Lerp(h.YawRate,step/Math.Max(dt,.001f),Mathf.Clamp01(dt*2f));}}
   ChopperView[] views=new ChopperView[choppers.Count];for(int i=0;i<choppers.Count;i++){Chopper h=choppers[i];Vector3 look=h.Leaving||!Live(h.C.Suspect,h.C.Prefab)?h.Pos+Vector3.down*30f:VehicleManager.instance.m_vehicles.m_buffer[h.C.Suspect].GetLastFramePosition();
    views[i]=new ChopperView{Position=h.Pos,Look=look,Yaw=h.Yaw*Mathf.Rad2Deg,Light=!h.Leaving,State=h.State,Vehicle=h.Vehicle};}Choppers=views;}
  static readonly ById<Chopper> copters=new ById<Chopper>();
  // The helicopter's own step (PoliceCopterAI, prefix): while the pursuit has it, its frame is where the pursuit flies it -
  // nose down with its speed, banked into its turns, rotor at full speed, lights flashing - and the game's AI is skipped.
  public static bool CopterStep(ushort vehicleID,ref Vehicle vehicleData,ref Vehicle.Frame frameData){Chopper h;if(!Active||!copters.TryGetValue(vehicleID,out h))return true;
   Vector3 fw=new Vector3(Mathf.Sin(h.Yaw),0f,Mathf.Cos(h.Yaw)),rt=new Vector3(fw.z,0f,-fw.x);float ahead=Vector3.Dot(h.Vel,fw),side=Vector3.Dot(h.Vel,rt);
   Vector3 sway=new Vector3(Mathf.Clamp(h.YawRate*.35f+side*.004f,-.3f,.3f),0f,Mathf.Clamp(ahead/ChopperRules.Speed*.16f,-.08f,.2f));
   frameData.m_position=h.Pos;frameData.m_velocity=h.Vel*CarPhysics.StepSeconds;frameData.m_rotation=Quaternion.Euler(0f,h.Yaw*Mathf.Rad2Deg,0f);frameData.m_angleVelocity=-h.YawRate*CarPhysics.StepSeconds;
   frameData.m_swayVelocity=new Vector3(sway.x-frameData.m_swayPosition.x,10f,sway.z-frameData.m_swayPosition.z);frameData.m_swayPosition=sway;frameData.m_steerAngle=0f;frameData.m_travelDistance+=10f;
   frameData.m_lightIntensity=new Vector4(5f,5f,5f,10f);frameData.m_blinkState=10f;frameData.m_underground=false;frameData.m_transition=false;
   vehicleData.m_flags=(vehicleData.m_flags&~(Vehicle.Flags.TakingOff|Vehicle.Flags.Landing|Vehicle.Flags.WaitingTarget|Vehicle.Flags.GoingBack|Vehicle.Flags.Stopped))|Vehicle.Flags.Flying|Vehicle.Flags.Emergency2;
   vehicleData.m_waitCounter=0;vehicleData.m_blockCounter=0;Vector4 t=new Vector4(h.Pos.x,h.Pos.y,h.Pos.z,0f);vehicleData.m_targetPos0=vehicleData.m_targetPos1=vehicleData.m_targetPos2=vehicleData.m_targetPos3=t;return false;}
  // Overhead and not lost in a tunnel: the helicopter sees the car it watches (within 160 m across the ground).
  static bool ChopperSees(Chase c,Vector3 at,bool underground){if(underground)return false;foreach(Chopper h in choppers)if(h.C==c&&!h.Leaving&&h.State!=ChopperRules.Inbound&&Flat(h.Pos,at)<160f)return true;return false;}
  // Back to the game: in the air, no target - it takes a crime job if one comes up, else flies home (PoliceCopterAI).
  static void HandBack(Chopper h){copters.Remove(h.Vehicle);if(!Live(h.Vehicle,h.Prefab))return;ref Vehicle v=ref VehicleManager.instance.m_vehicles.m_buffer[h.Vehicle];
   v.m_flags=(v.m_flags&~(Vehicle.Flags.TakingOff|Vehicle.Flags.Landing|Vehicle.Flags.Emergency2))|Vehicle.Flags.Flying;v.m_waitCounter=0;try{v.Info.m_vehicleAI.SetTarget(h.Vehicle,ref v,0);}catch(Exception ex){Debug.LogError("[StreetRacing] Helicopter hand-back: "+ex);}
   Note("Helicopter "+h.Vehicle+" released: back to the game");}
  static void HandBackCopters(){if(Active)foreach(Chopper h in choppers)HandBack(h);copters.Clear();}
  // The nearest police helicopter depot with a helicopter to spare (its count at its budget, less the ones it has out on a
  // police job), and one of its helicopters made there on its pad (SetSource: the depot's own, as the game sends them).
  static ushort LaunchCopter(Vector3 near,out ushort depot){depot=0;Building[] b=BuildingManager.instance.m_buildings.m_buffer;float bd=float.MaxValue;
   for(int i=1;i<b.Length;i++){if((b[i].m_flags&(Building.Flags.Created|Building.Flags.Abandoned|Building.Flags.Collapsed|Building.Flags.BurnedDown|Building.Flags.Evacuating))!=Building.Flags.Created||b[i].Info==null||b[i].m_fireIntensity!=0)continue;
    HelicopterDepotAI ai=b[i].Info.m_buildingAI as HelicopterDepotAI;if(ai==null||b[i].Info.m_class.m_service!=ItemClass.Service.PoliceDepartment)continue;float d=(b[i].m_position-near).sqrMagnitude;if(d>=bd||CopterSpare(ref b[i],ai)<=0)continue;bd=d;depot=(ushort)i;}
   if(depot==0)return 0;ref Building dp=ref b[depot];VehicleInfo info=VehicleManager.instance.GetRandomVehicleInfo(ref SimulationManager.instance.m_randomizer,dp.Info.m_class.m_service,dp.Info.m_class.m_subService,dp.Info.m_class.m_level,VehicleInfo.VehicleType.Helicopter);
   if(info==null||!(info.m_vehicleAI is PoliceCopterAI))return 0;ushort id;if(!VehicleManager.instance.CreateVehicle(out id,ref SimulationManager.instance.m_randomizer,info,dp.m_position,TransferManager.TransferReason.Crime,true,false))return 0;
   ref Vehicle v=ref VehicleManager.instance.m_vehicles.m_buffer[id];info.m_vehicleAI.SetSource(id,ref v,depot);v.Spawn(id);v.m_flags|=Vehicle.Flags.Emergency2;CoptersUp++;return id;}
  static int CopterSpare(ref Building s,HelicopterDepotAI ai){int n=0,guard=0;ushort o=s.m_ownVehicles;Vehicle[] vb=VehicleManager.instance.m_vehicles.m_buffer;while(o!=0&&guard++<16384){if(vb[o].m_transferType==(byte)TransferManager.TransferReason.Crime)n++;o=vb[o].m_nextOwnVehicle;}
   int rate=PlayerBuildingAI.GetProductionRate(s.m_productionRate,EconomyManager.instance.GetBudget(s.Info.m_class));return (rate*ai.m_helicopterCount+99)/100-n;}
  public static volatile int CoptersUp;
  static float Flat(Vector3 a,Vector3 b){Vector3 d=a-b;d.y=0;return d.magnitude;}
  internal static void ClearV6(){choppers.Clear();copters.Clear();Choppers=new ChopperView[0];Blockades=new Vector3[0];Array.Clear(policeStats,0,policeStats.Length);}
 }

 // Unity thread: the searchlight under the pursuit's helicopter, on the racer (v11: the helicopter is a real vehicle the
 // game draws; the light hangs where the game draws it - the frames it shows trail the pursuit's own by a step or so).
 public sealed class ChopperVisuals:MonoBehaviour {
  readonly List<Light> lights=new List<Light>();
  void Update(){if(!Street.Active)return;ChopperView[] views=Pursuits.Choppers;
   while(lights.Count<views.Length){GameObject g=new GameObject("Street Racing chopper light");Light l=g.AddComponent<Light>();l.type=LightType.Spot;l.spotAngle=22f;l.range=90f;l.intensity=6f;l.color=new Color(1f,.97f,.9f);l.shadows=LightShadows.None;lights.Add(l);}
   for(int i=0;i<lights.Count;i++){Light l=lights[i];if(i>=views.Length){l.enabled=false;continue;}ChopperView v=views[i];l.enabled=v.Light;Vector3 at=v.Position;
    if(v.Vehicle!=0){ref Vehicle hv=ref VehicleManager.instance.m_vehicles.m_buffer[v.Vehicle];if((hv.m_flags&Vehicle.Flags.Spawned)!=0)at=hv.GetSmoothPosition(v.Vehicle);}
    l.transform.position=at+Vector3.down*1.5f;Vector3 dir=v.Look-l.transform.position;if(dir.sqrMagnitude>1f)l.transform.rotation=Quaternion.LookRotation(dir);}}
  void OnDestroy(){foreach(Light l in lights)if(l!=null)Destroy(l.gameObject);}
 }
}
