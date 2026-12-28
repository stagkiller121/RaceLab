using System;
using System.Reflection;
using HarmonyLib;
using UnityEngine;
namespace CitiesStreetRacing {
 // How racers drive: their own top speed / acceleration / cornering, no speed limits, red lights and yield signs
 // ignored, later braking and smaller gaps, and real collisions: touching another vehicle at speed is a physics crash.
 public static partial class Street {
  internal static readonly RacerStats[] Stats=new RacerStats[65536];
  public static volatile ushort[] PublishedRacers=new ushort[0];
  public static volatile float SelfCrash=2f; // percent per minute of racing
  public static volatile int TrafficCrashes,SoloCrashes,NitroShots,Drifts;
  // Effects for the renderer (simulation writes, Unity thread reads): drift slip angle, nitro on, tyre smoke.
  public static readonly float[] FxSlip=new float[65536],FxDamage=new float[65536],FxBrake=new float[65536];public static readonly bool[] FxNitro=new bool[65536],FxSmoke=new bool[65536],FxDirt=new bool[65536];
  // Racers' wrecks smoking (about two in three on fire) for a while after the crash physics takes them: the car, its
  // prefab (the id is reused once it's gone), until which simulation frame. Simulation writes, the visuals read.
  public static readonly ushort[] BurnCar=new ushort[16];public static readonly VehicleInfo[] BurnInfo=new VehicleInfo[16];public static readonly uint[] BurnUntil=new uint[16];public static readonly bool[] BurnFire=new bool[16];static int burnNext;
  internal static void Burn(ushort car,VehicleInfo info,bool fire){int i=burnNext++&15;BurnCar[i]=0;BurnInfo[i]=info;BurnFire[i]=fire;BurnUntil[i]=SimulationManager.instance.m_currentFrameIndex+1600u;BurnCar[i]=car;
   FxNitro[car]=false;FxSmoke[car]=false;FxDamage[car]=0f;} // the wreck's smoke and fire from here on
  internal static void InstallDriving(Harmony h){
   Type[] seg={typeof(ushort),typeof(Vehicle).MakeByRefType(),typeof(PathUnit.Position),typeof(PathUnit.Position),typeof(uint),typeof(byte),typeof(PathUnit.Position),typeof(uint),typeof(byte),typeof(int),typeof(Vector3).MakeByRefType(),typeof(Vector3).MakeByRefType(),typeof(float).MakeByRefType()};
   h.Patch(typeof(CarAI).GetMethod("CalculateSegmentPosition",BindingFlags.NonPublic|BindingFlags.Instance,null,seg,null),prefix:new HarmonyMethod(typeof(Street).GetMethod("LightsPrefix")),postfix:new HarmonyMethod(typeof(Street).GetMethod("LightsPostfix")));
   Type[] lane={typeof(ushort),typeof(Vehicle).MakeByRefType(),typeof(PathUnit.Position),typeof(uint),typeof(byte),typeof(Vector3).MakeByRefType(),typeof(Vector3).MakeByRefType(),typeof(float).MakeByRefType()};
   h.Patch(typeof(CarAI).GetMethod("CalculateSegmentPosition",BindingFlags.NonPublic|BindingFlags.Instance,null,lane,null),postfix:new HarmonyMethod(typeof(Street).GetMethod("LanePostfix")));
   h.Patch(typeof(CarAI).GetMethod("CheckOtherVehicles",BindingFlags.Public|BindingFlags.Static),prefix:new HarmonyMethod(typeof(Street).GetMethod("Aggression")));
   h.Patch(typeof(CarAI).GetMethod("FrameDataUpdated"),postfix:new HarmonyMethod(typeof(Street).GetMethod("RacerFrame")));
   Type[] step={typeof(ushort),typeof(Vehicle).MakeByRefType(),typeof(Vehicle.Frame).MakeByRefType(),typeof(ushort),typeof(Vehicle).MakeByRefType(),typeof(int)};
   h.Patch(typeof(PassengerCarAI).GetMethod("SimulationStep",step),prefix:new HarmonyMethod(typeof(Street).GetMethod("HoldStep")));
  }
  // Red lights and yield signs: during the junction check a racer counts as an emergency vehicle (which ignores them).
  public static void LightsPrefix(ushort vehicleID,ref Vehicle vehicleData,out bool __state){__state=false;if(Active&&Stats[vehicleID]!=null&&(vehicleData.m_flags&Vehicle.Flags.Emergency2)==0){vehicleData.m_flags|=Vehicle.Flags.Emergency2;__state=true;}}
  public static void LightsPostfix(ushort vehicleID,ref Vehicle vehicleData,PathUnit.Position position,ref Vector3 pos,ref Vector3 dir,bool __state){if(__state)vehicleData.m_flags&=~Vehicle.Flags.Emergency2;Shift(vehicleID,position,ref pos,dir);}
  public static void LanePostfix(ushort vehicleID,PathUnit.Position position,ref Vector3 pos,ref Vector3 dir){Shift(vehicleID,position,ref pos,dir);}
  // Overtaking: the lane positions the car steers along are moved sideways, so it swings into the gap like a lane change.
  // The road decides how far: from this lane to either kerb of the segment (both directions); at junctions (the point is
  // off the segment) only a little, so racers do not cut across corners into buildings.
  static void Shift(ushort id,PathUnit.Position position,ref Vector3 pos,Vector3 dir){if(!Active)return;RacerStats s=Stats[id];if(s==null)return;Vector3 flat=dir;flat.y=0;if(flat.sqrMagnitude<.0001f)return;Vector3 right=Vector3.Cross(Vector3.up,flat.normalized);
   float min=-LineRules.Junction,max=LineRules.Junction;ref NetSegment seg=ref NetManager.instance.m_segments.m_buffer[position.m_segment];
   if(position.m_segment!=0&&seg.Info!=null&&(seg.m_flags&NetSegment.Flags.Created)!=0){Vector3 c,d;seg.GetClosestPositionAndDirection(pos,out c,out d);float half=seg.Info.m_halfWidth-seg.Info.m_pavementWidth;Vector3 off=pos-c;off.y=0;
    bool verge=seg.Info.m_pavementWidth<1f;s.Verge=verge;
    if(off.sqrMagnitude<(half+1f)*(half+1f))LineRules.Bounds(Vector3.Dot(off,right),half,verge?LineRules.Verge:0f,out min,out max);}
   s.LatMin=min;s.LatMax=max;float lat=Mathf.Clamp(s.Lateral,min,max);if(Math.Abs(lat)>.05f)pos+=right*lat;}
  public static void Aggression(ushort vehicleID,ref float maxDistance,ref float maxBraking){if(!Active)return;RacerStats s=Stats[vehicleID];if(s==null)return;maxBraking=RacerRules.Braking(maxBraking,s);maxDistance=RacerRules.Gap(maxDistance,s);}
  // Meet-up cars parked or lining up are posed by the meet (no AI step).
  public static bool HoldStep(ushort vehicleID,ref Vehicle vehicleData,ref Vehicle.Frame frameData){
   if(!Active)return true;
   // Drifting racers: the drawn frame carries the slip angle; the AI steers from the true heading.
   RacerStats rs=Stats[vehicleID];if(rs!=null&&rs.HasTrue){frameData.m_rotation=rs.TrueRotation;rs.HasTrue=false;}
   if(RaceEngine.Drives(vehicleID)&&RaceEngine.Step(vehicleID,ref vehicleData,ref frameData))return false; // the racing engine drives this racer (RaceEngine.cs)
   Vector3 position;Quaternion rotation;Vector3 velocity;velocity=Vector3.zero;if(!TrackDays.Pose(vehicleID,out position,out rotation)&&!Meetups.Pose(vehicleID,out position,out rotation,out velocity))return true;
   frameData.m_position=position;frameData.m_rotation=rotation;frameData.m_velocity=velocity;frameData.m_swayVelocity=Vector3.zero;frameData.m_swayPosition=Vector3.zero;vehicleData.m_blockCounter=0;vehicleData.m_waitCounter=0;vehicleData.m_flags&=~(Vehicle.Flags.Congestion|Vehicle.Flags.Arriving|Vehicle.Flags.Parking);
   return false;
  }
  // Acceleration and contact (every frame, racers only).
  public static void RacerFrame(ushort vehicleID,ref Vehicle vehicleData,ref Vehicle.Frame frameData){
   if(!Active)return;RacerStats s=Stats[vehicleID];
   if(s==null){if(Pursuits.Chasing(vehicleID)&&!RoadDrama.CrashEngine.Owns(vehicleID)&&!RaceEngine.Drives(vehicleID))PoliceFrame(vehicleID,ref vehicleData,ref frameData);return;}
   if(RoadDrama.CrashEngine.Owns(vehicleID)||vehicleData.Info==null||vehicleData.Info.m_generatedInfo==null)return;
   if(RaceEngine.Drives(vehicleID))return; // the racing engine does all of this itself (RaceEngine.cs)
   s.Lateral=PassRules.Step(s.Lateral,s.LateralTarget);if(++s.Look>=4){s.Look=0;Look(vehicleID,ref vehicleData,ref frameData,s);}
   bool nitro=s.NitroUntil>clock;float top=s.Top*NfsRules.SpeedFactor(nitro,s.Draft);
   float speed=frameData.m_velocity.magnitude;if(!RaceEngine.Drives(vehicleID)&&RacerRules.Accelerating(speed,s.LastSpeed,top))frameData.m_velocity=Vector3.ClampMagnitude(frameData.m_velocity*(RacerRules.Boost(s)+(nitro?.02f:0f)),top);
   if(speed>2f)Contact(vehicleID,ref vehicleData,ref frameData);
   // Drift: turn rate x speed kicks the tail out (poor handling more); the body is drawn at the slip angle.
   Vector3 vel=frameData.m_velocity;if(vel.sqrMagnitude>1f){float yaw=Mathf.Atan2(vel.x,vel.z)*Mathf.Rad2Deg;float rate=float.IsNaN(s.LastYaw)?0f:Mathf.Clamp(Mathf.DeltaAngle(s.LastYaw,yaw),-5f,5f);s.LastYaw=yaw;s.Rate=rate;
    float was=s.Slip;s.Slip=Mathf.Lerp(s.Slip,NfsRules.Slip(rate,speed,s.Handling,s.Grip,s.Drift),.12f);if(Math.Abs(was)<12f&&Math.Abs(s.Slip)>=12f)Drifts++;if(Math.Abs(s.Slip)>12f)frameData.m_velocity*=.997f;}
   else s.Slip*=.9f;
   // Suspension: the body leans in bends and dives under braking (soft setups much more).
   float accel=speed-s.LastSpeed;s.LastSpeed=speed;Ground(vehicleID,ref vehicleData,ref frameData,s,NfsRules.Lean(s.Rate,speed,accel,s.Suspension)*.6f);
   s.TrueRotation=frameData.m_rotation;s.HasTrue=true;if(Math.Abs(s.Slip)>1.5f)frameData.m_rotation=frameData.m_rotation*Quaternion.Euler(0,s.Slip,0);
   FxSlip[vehicleID]=s.Slip;FxNitro[vehicleID]=nitro;FxSmoke[vehicleID]=s.LaunchUntil>clock||Math.Abs(s.Slip)>12f;
  }
  // A unit in a pursuit: racer acceleration and suspension lean (no drift, no contact rules: shoves and PITs are the pursuit's).
  static void PoliceFrame(ushort id,ref Vehicle vehicleData,ref Vehicle.Frame frameData){RacerStats s=Pursuits.PoliceStats(id);float speed=frameData.m_velocity.magnitude;
   if(RacerRules.Accelerating(speed,s.LastSpeed,s.Top))frameData.m_velocity=Vector3.ClampMagnitude(frameData.m_velocity*RacerRules.Boost(s),s.Top);
   Vector3 vel=frameData.m_velocity;if(vel.sqrMagnitude>1f){float yaw=Mathf.Atan2(vel.x,vel.z)*Mathf.Rad2Deg;s.Rate=float.IsNaN(s.LastYaw)?0f:Mathf.Clamp(Mathf.DeltaAngle(s.LastYaw,yaw),-5f,5f);s.LastYaw=yaw;}
   float accel=speed-s.LastSpeed;s.LastSpeed=speed;if(vehicleData.Info!=null&&vehicleData.Info.m_generatedInfo!=null)Ground(id,ref vehicleData,ref frameData,s,NfsRules.Lean(s.Rate,speed,accel,s.Suspension)*.6f);}
  // The body sits on the ground under its four wheels: on the road surface its smooth height, on grass and verges the
  // detailed ground with its bumps and dips, so the car rocks over rough ground and follows rises and drops instead of
  // floating level. Bridges and tunnels (the car well above or below the ground) keep the road's own height.
  static void Ground(ushort id,ref Vehicle v,ref Vehicle.Frame f,RacerStats s,Vector3 lean){
   Vector3 p=f.m_position,target=lean;TerrainManager tm=TerrainManager.instance;float centre=tm.SampleRawHeightSmooth(p);
   if(Math.Abs(p.y-centre)<1.5f&&v.Info!=null&&v.Info.m_generatedInfo!=null){Vector3 size=v.Info.m_generatedInfo.m_size;float hl=Math.Max(1f,size.z*.4f),hw=Math.Max(.6f,size.x*.45f);
    Vector3 fwd=f.m_rotation*Vector3.forward,rt=f.m_rotation*Vector3.right;Vector3 ff=fwd;ff.y=0;rt.y=0;if(ff.sqrMagnitude>.01f&&rt.sqrMagnitude>.01f){ff.Normalize();rt.Normalize();
     float lat=Mathf.Clamp(s.Lateral,Math.Min(s.LatMin,s.LatMax),Math.Max(s.LatMin,s.LatMax)),edgeL=Math.Min(s.LatMin,s.LatMax)+(s.Verge?LineRules.Verge:0f)-LineRules.CarHalf,edgeR=Math.Max(s.LatMin,s.LatMax)-(s.Verge?LineRules.Verge:0f)+LineRules.CarHalf; // the paved road, lane-relative
     float front=Height(tm,p+ff*hl,lat,edgeL,edgeR),back=Height(tm,p-ff*hl,lat,edgeL,edgeR),left=Height(tm,p-rt*hw,lat-hw,edgeL,edgeR),right=Height(tm,p+rt*hw,lat+hw,edgeL,edgeR);
     float pitchNow=Mathf.Asin(Mathf.Clamp(-fwd.y,-1f,1f));target+=LineRules.Contact(front,back,left,right,p.y,hl,hw,pitchNow);}}
   s.Body=Vector3.Lerp(s.Body,target,.35f);f.m_swayPosition=s.Body;f.m_swayVelocity=Vector3.zero;}
  // Ground height at a wheel: off the paved road (beyond its kerbs, lane-relative) the detailed terrain with its bumps.
  static float Height(TerrainManager tm,Vector3 at,float laneX,float edgeL,float edgeR){return laneX<edgeL||laneX>edgeR?tm.SampleDetailHeightSmooth(at):tm.SampleRawHeightSmooth(at);}
  // Look ahead (every 8 frames): pick a line across the whole road. On straights the racer's own line, in bends the inside;
  // whatever line it wants, the nearest free one (nothing on it ahead, oncoming cars seen further ahead the faster they close).
  [ThreadStatic] static float[] lineOf;[ThreadStatic] static bool[] busyOf; // (each thread its own: SimGuard.cs)
  static void Look(ushort id,ref Vehicle v,ref Vehicle.Frame f,RacerStats s){float[] lines=lineOf??(lineOf=new float[12]);bool[] busy=busyOf??(busyOf=new bool[12]);
   VehicleManager vm=VehicleManager.instance;Vector3 p=f.m_position;Quaternion inverse=Quaternion.Inverse(f.m_rotation);float speed=f.m_velocity.magnitude,me=Math.Max(speed,s.Top*.6f);
   ushort blocker=0;float nearest=float.MaxValue;bool rivalAhead=false,draft=false;
   // candidate lines from kerb to kerb, about 1.7 m apart
   float lo=Math.Min(s.LatMin,s.LatMax),hi=Math.Max(s.LatMin,s.LatMax);int n=Math.Max(1,Math.Min(lines.Length,1+(int)((hi-lo)/LineRules.Spacing)));for(int k=0;k<n;k++){lines[k]=n==1?Mathf.Clamp(0f,lo,hi):Mathf.Lerp(lo,hi,k/(float)(n-1));busy[k]=false;}
   int cx=Mathf.Clamp((int)(p.x/32+270),0,539),cz=Mathf.Clamp((int)(p.z/32+270),0,539);
   for(int z=Math.Max(0,cz-3);z<=Math.Min(539,cz+3);z++)for(int x=Math.Max(0,cx-3);x<=Math.Min(539,cx+3);x++){ushort other=vm.m_vehicleGrid[z*540+x];int guard=0;
    while(other!=0&&guard++<256){ref Vehicle o=ref vm.m_vehicles.m_buffer[other];ushort current=other;other=o.m_nextGridVehicle;
     if(current==id||current==v.m_leadingVehicle||current==v.m_trailingVehicle||o.Info==null||(o.m_flags&Vehicle.Flags.Spawned)==0||(o.Info.m_vehicleType&VehicleInfo.VehicleType.Car)==0)continue;
     Vector3 local=inverse*(o.GetLastFramePosition()-p);if(Math.Abs(local.y)>3f)continue;float laneX=local.x+s.Lateral;
     Vector3 ov=inverse*o.GetLastFrameVelocity();float closing=speed-ov.z;
     for(int k=0;k<n;k++)if(!busy[k]&&LineRules.Busy(laneX,local.z,lines[k],closing))busy[k]=true;
     if(Math.Abs(laneX-s.Lateral)<LineRules.Clear&&local.z>2f&&local.z<PassRules.Ahead&&ov.z<me*.85f+.2f){if(local.z<nearest){nearest=local.z;blocker=current;}}
     if(Stats[current]!=null&&local.z>3f){if(local.z<64f&&Math.Abs(laneX)<6f)rivalAhead=true;if(local.z<NfsRules.DraftRange&&Math.Abs(laneX)<1.6f)draft=true;}}}
   // Slipstream behind a rival; nitro on a straight to catch a rival (or late in the race).
   s.Draft=draft;if(clock>=s.NitroUntil&&NfsRules.WantsNitro(s.Nitro,s.Rate,speed/Math.Max(.1f,s.Top),rivalAhead,clock-s.RaceStart,SimulationManager.instance.m_randomizer.Int32(1000u)/1000.0)){s.Nitro--;s.NitroUntil=clock+NfsRules.NitroSeconds;NitroShots++;}
   float home=LineRules.Home(s.LineBias,lo,hi),want=Math.Abs(s.Rate)>.25f?Mathf.Lerp(home,LineRules.Corner(s.Rate,speed,lo,hi,home),.5f):home; // the route, a little inside in bends
   int best=-1;float score=float.MaxValue;for(int k=0;k<n;k++){if(busy[k])continue;float sc=Math.Abs(lines[k]-want)+.5f*Math.Abs(lines[k]-s.LateralTarget);if(sc<score){score=sc;best=k;}}
   bool stuck=best<0;s.LateralTarget=stuck?Mathf.Clamp(s.Lateral,lo,hi):lines[best];s.Blocker=blocker;
   if(blocker!=0&&stuck&&speed<s.Top*.5f)s.SlowFor+=4f/60f;else s.SlowFor=Math.Max(0,s.SlowFor-4f/60f); // held up with no free line: detour
  }
  static void Contact(ushort id,ref Vehicle v,ref Vehicle.Frame f){
   VehicleManager vm=VehicleManager.instance;Vector3 p=f.m_position,size=v.Info.m_generatedInfo.m_size;Quaternion inverse=Quaternion.Inverse(f.m_rotation);
   int cx=Mathf.Clamp((int)(p.x/32+270),0,539),cz=Mathf.Clamp((int)(p.z/32+270),0,539);
   for(int z=Math.Max(0,cz-1);z<=Math.Min(539,cz+1);z++)for(int x=Math.Max(0,cx-1);x<=Math.Min(539,cx+1);x++){ushort other=vm.m_vehicleGrid[z*540+x];int guard=0;
    while(other!=0&&guard++<256){ref Vehicle o=ref vm.m_vehicles.m_buffer[other];ushort current=other;other=o.m_nextGridVehicle;
     if(current==id||current==v.m_leadingVehicle||current==v.m_trailingVehicle||o.Info==null||o.Info.m_generatedInfo==null||(o.m_flags&Vehicle.Flags.Spawned)==0||(o.Info.m_vehicleType&VehicleInfo.VehicleType.Car)==0)continue;
     Vector3 op=o.GetLastFramePosition(),local=inverse*(op-p);Vector3 os=o.Info.m_generatedInfo.m_size;
     if(!RacerRules.Overlap(local.x,local.z,local.y,(size.x+os.x)*.5f,(size.z+os.z)*.5f))continue;
     Vector3 closing=f.m_velocity-o.GetLastFrameVelocity();float c=closing.magnitude;
     if(c<RacerRules.CrashClosing||RoadDrama.CrashEngine.Owns(current)&&c<RacerRules.CrashClosing*1.5f){f.m_velocity*=.6f;return;} // scrape: lose speed
     RoadDrama.CrashEngine.Start(id,c>9f);Vector3 side=f.m_rotation*Vector3.right;side.y=0;float sign=local.x>0?-1:1;RoadDrama.CrashEngine.Kick(id,side*sign*2f,Vector3.up*sign*1.2f);
     if(!RoadDrama.CrashEngine.Owns(current)&&!Pursuits.PatrolOwned(current)){RoadDrama.CrashEngine.Start(current,false);RoadDrama.CrashEngine.Kick(current,Vector3.ClampMagnitude(closing*.5f,8f),Vector3.up*-sign*.8f);}
     TrafficCrashes++;Accidents.Report(current,false);StreetNews.Post(StreetNews.Witness,"A street racer just smashed into another car "+StreetNews.Place(id)+"! #streetracing",id);return;}}
  }
 }
}
