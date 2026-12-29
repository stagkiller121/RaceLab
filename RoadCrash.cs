using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using UnityEngine;
namespace RoadDrama {
 public static class CrashRules {
  public const float VelocityScale=3;
  public static float Risk(int riders,float speed,float exposure) { return riders<=0 || speed<1 ? 0 : Math.Min(1,(riders*.035f+speed*.009f)*Math.Max(0,exposure-2)); }
  public static float StopDistance(float speed,float braking) { return speed<=0 ? 0 : speed*.35f+speed*speed/(2*Math.Max(.1f,braking)); }
  public static bool HardContact(float closingNative,float gap,float braking) { return closingNative>=2 && gap<StopDistance(closingNative*VelocityScale,braking); }
  public static bool Sweep(float x0,float z0,float x1,float z1,float halfX,float halfZ,float height) {
   if(Math.Abs(height)>2.5f) return false; float t0=0,t1=1;
   return Slab(x0,x1-x0,halfX,ref t0,ref t1) && Slab(z0,z1-z0,halfZ,ref t0,ref t1);
  }
  // The floor through three heights: here, 3 m on along dir and 2 m to its right (a step of more than half of that is a wall, or another level: level there).
  public static Quaternion Slope(float here,float on,float right,Vector3 dir){float a=on-here,b=right-here;if(!(Math.Abs(a)<1.5f))a=0f;if(!(Math.Abs(b)<1f))b=0f;Vector3 f=new Vector3(dir.x*3f,a,dir.z*3f),r=new Vector3(dir.z*2f,b,-dir.x*2f);return Quaternion.LookRotation(f,Vector3.Cross(f,r));}
  static bool Slab(float p,float d,float half,ref float t0,ref float t1) {
   if(Math.Abs(d)<.00001f) return Math.Abs(p)<=half;
   float a=(-half-p)/d,b=(half-p)/d; if(a>b) { float swap=a;a=b;b=swap; }
   t0=Math.Max(t0,a);t1=Math.Min(t1,b);return t0<=t1;
  }
 }
 internal sealed class CrashPose { internal Vector3 Position,Velocity; internal Quaternion Rotation; }
 internal sealed class Wreck {
  internal ushort ID,Prefab; internal float Start,Ground,Mass; internal Vector3 Initial,Size,Velocity,Angular; internal Quaternion Rotation; internal bool WasStopped;
  internal volatile CrashPose Pose;
 }
 public static partial class CrashEngine {
  const int Limit=24;
  static readonly CitiesStreetRacing.ById<Wreck> wrecks=new CitiesStreetRacing.ById<Wreck>();
  internal static volatile Wreck[] Published=new Wreck[0];
  static readonly float[] collisionCooldown=new float[65536];
  static readonly CitiesStreetRacing.Few<Func<ushort,bool>> remoteOwners=new CitiesStreetRacing.Few<Func<ushort,bool>>(); static bool remoteResolved;
  static Func<ushort,bool,bool> incidentBridge;static bool incidentBridgeReady;
  // v12 merge (the assembly is "RaceLab" now): street crashes still go to Traffic Incidents' crews when it's installed; Race Lab's own (race cars, its random crashes: StartLocal) stay here.
  [ThreadStatic] static bool local;
  static bool RaceCar(ushort id){VehicleInfo info=VehicleManager.instance.m_vehicles.m_buffer[id].Info;return info!=null&&info.m_vehicleAI is RaceCarAI;}
  public static void StartLocal(ushort id,bool flip){local=true;try{StartInternal(id,flip,false);}finally{local=false;}}
  static bool DelegateCrash(ushort id,bool flip){if(local||typeof(CrashEngine).Assembly.GetName().Name=="TrafficIncidents"||RaceCar(id))return false;if(!incidentBridgeReady){incidentBridgeReady=true;foreach(Assembly a in AppDomain.CurrentDomain.GetAssemblies())if(a.GetName().Name=="TrafficIncidents"){Type t=a.GetType("CitiesTrafficIncidents.Incidents");MethodInfo m=t==null?null:t.GetMethod("AcceptCrash");if(m!=null)incidentBridge=(Func<ushort,bool,bool>)Delegate.CreateDelegate(typeof(Func<ushort,bool,bool>),m);}}return incidentBridge!=null&&incidentBridge(id,flip);}
  public static bool Persistent;
  public static Func<ushort,bool> KeepWreck; // a wreck someone still needs (Race Lab: until its crews clear it); the rest are handed back after 18 s
  public static Func<ushort,bool> ExcludeFromSecondary;
  // (vehicle, closing speed) -> true when touching a wreck at that speed is only a nudge (racers rolling into a queue).
  public static Func<ushort,float,bool> SoftTouch;
  public static float Now; public static int Total,Secondary; public static volatile bool Enabled;
  internal static void RebindPrefab(ushort id,ushort prefab){Wreck w;if(wrecks.TryGetValue(id,out w))w.Prefab=prefab;} // (RaceLab: a race car's saved wreck back on its custom prefab)
  public static bool OwnsLocal(ushort id) { return Enabled && wrecks.ContainsKey(id); }
  static bool RemoteOwns(ushort id) {
   if(!remoteResolved) { remoteResolved=true; string own=typeof(CrashEngine).Assembly.GetName().Name;
    foreach(Assembly a in AppDomain.CurrentDomain.GetAssemblies()) if(a.GetName().Name!=own && (a.GetName().Name=="ZombieLab" || a.GetName().Name=="CrimeLab" || a.GetName().Name=="TrafficIncidents" || a.GetName().Name=="RaceLab" || a.GetName().Name=="StreetRacing")) {
     Type t=a.GetType("RoadDrama.CrashEngine"); MethodInfo m=t==null ? null : t.GetMethod("OwnsLocal"); if(m!=null) remoteOwners.Add((Func<ushort,bool>)Delegate.CreateDelegate(typeof(Func<ushort,bool>),m));
    }
   }
   foreach(Func<ushort,bool> owns in remoteOwners) if(owns(id)) return true;return false;
  }
  public static bool Owns(ushort id) { return OwnsLocal(id) || RemoteOwns(id); }
  public static void Install(Harmony h) {
   Enabled=true;
   h.Patch(typeof(CarAI).GetMethod("SimulationStep",new Type[]{typeof(ushort),typeof(Vehicle).MakeByRefType(),typeof(Vehicle.Frame).MakeByRefType(),typeof(ushort),typeof(Vehicle).MakeByRefType(),typeof(int)}),prefix:new HarmonyMethod(typeof(CrashEngine).GetMethod("Step")));
   h.Patch(typeof(CarAI).GetMethod("FrameDataUpdated"),postfix:new HarmonyMethod(typeof(CrashEngine).GetMethod("TrafficFrame")));
   h.Patch(typeof(VehicleManager).GetMethod("ReleaseVehicle",new Type[]{typeof(ushort)}),prefix:new HarmonyMethod(typeof(CrashEngine).GetMethod("Released")));
  }
  static void Publish() { lock(wrecks)Published=wrecks.Values; } // (one at a time: an older list must not come after a newer one, or a wreck never moves)
  public static void Released(ushort vehicle) { if(wrecks.Remove(vehicle)) Publish(); collisionCooldown[vehicle]=0; }
  public static void Start(ushort id,bool flip) { StartInternal(id,flip,false); }
  // A car that has rolled over: the wreck rolls on the way it went (side +1: onto its left, -1: onto its right; about its length, +forward lifts the right side).
  public static void StartRoll(ushort id,float side) { StartInternal(id,true,false,side<0?-1:1); }
  // Extra launch velocity/spin for a wreck that just started (PIT manoeuvre, blown tyres).
  internal static void Kick(ushort id,Vector3 velocity,Vector3 angular){Wreck w;if(wrecks.TryGetValue(id,out w)){w.Velocity+=velocity;w.Angular+=angular;}}
  static bool StartInternal(ushort id,bool flip,bool secondary,float rollSide=1) {
   if(!Enabled || Owns(id) || wrecks.Count>=(int)CityDrama.Options.PhysicsLimit) return false;
   if(DelegateCrash(id,flip)){CitiesStreetRacing.ActionCamera.Request(id,"Street racing crash",4);return true;}
   ref Vehicle v=ref VehicleManager.instance.m_vehicles.m_buffer[id];
   if((v.m_flags & Vehicle.Flags.Spawned)==0 || v.Info==null || v.Info.m_generatedInfo==null) return false;
   Vehicle.Frame f=v.GetLastFrameData(); Vector3 size=v.Info.m_generatedInfo.m_size;
   size=new Vector3(Math.Max(1.3f,size.x),Math.Max(1,size.y),Math.Max(2.5f,size.z));
   Vector3 velocity=Vector3.ClampMagnitude(f.m_velocity*CrashRules.VelocityScale,35);
   float roll=flip ? Math.Min(6,velocity.magnitude*.22f) : .6f;
   Wreck w=new Wreck { ID=id,Prefab=v.m_infoIndex,Start=Now,Ground=f.m_position.y,Initial=f.m_position,Rotation=f.m_rotation,Size=size,Mass=Mathf.Clamp(size.x*size.z*120,900,4500),Velocity=velocity+(!secondary && flip ? Vector3.up*1.5f : Vector3.zero),Angular=secondary ? Vector3.zero : f.m_rotation*new Vector3(0,.45f,roll*rollSide),WasStopped=(v.m_flags & Vehicle.Flags.Stopped)!=0 };
   w.Pose=new CrashPose { Position=f.m_position,Rotation=f.m_rotation,Velocity=f.m_velocity }; if(!wrecks.TryAdd(id,w))return false;Publish(); Total++;CitiesStreetRacing.ActionCamera.Request(id,"Street racing crash",4);
   Debug.Log("[RoadDrama] Physics crash car="+id+" rollImpulse="+flip);
   return true;
  }
  public static bool Step(ushort vehicleID,ref Vehicle vehicleData,ref Vehicle.Frame frameData) {
   Wreck w; if(!wrecks.TryGetValue(vehicleID,out w)) return true;
   if(w.Prefab!=vehicleData.m_infoIndex) { Released(vehicleID); return true; }
   if(!Persistent && Now-w.Start>18 && (KeepWreck==null || !KeepWreck(vehicleID))) { Restore(vehicleID,w); frameData=vehicleData.GetLastFrameData(); Released(vehicleID); return true; }
   CrashPose p=w.Pose; frameData.m_position=p.Position; frameData.m_rotation=p.Rotation; frameData.m_velocity=p.Velocity;
   vehicleData.m_flags |= Vehicle.Flags.Stopped; vehicleData.m_blockCounter=0; return false;
  }
  public static void TrafficFrame(ushort vehicleID,ref Vehicle vehicleData,ref Vehicle.Frame frameData) {
   if(ExcludeFromSecondary!=null && ExcludeFromSecondary(vehicleID)) return;
   if(!Enabled || Published.Length==0 || Owns(vehicleID) || Now<collisionCooldown[vehicleID] || vehicleData.Info==null || (vehicleData.Info.m_vehicleType & VehicleInfo.VehicleType.Car)==0 || vehicleData.Info.m_generatedInfo==null || (vehicleData.m_flags & (Vehicle.Flags.Spawned|Vehicle.Flags.Underground|Vehicle.Flags.Flying))!=Vehicle.Flags.Spawned) return;
   Vector3 previous=vehicleData.GetLastFramePosition(),velocity=vehicleData.GetLastFrameVelocity();
   if(velocity.sqrMagnitude<4) return;
   Vector3 direction=velocity.normalized,size=vehicleData.Info.m_generatedInfo.m_size;
   foreach(Wreck w in Published) {
    if(w.ID==vehicleID) continue; CrashPose p=w.Pose; Vector3 delta=p.Position-previous;
    if(delta.sqrMagnitude>40*40 || Vector3.Dot(direction,delta)<0) continue;
    Vector3 relative=velocity-p.Velocity; float closing=Vector3.Dot(relative,direction);
    float gap=Math.Max(0,delta.magnitude-(size.z+w.Size.z)*.5f);
    if(!CrashRules.HardContact(closing,gap,7)) continue;
    if(SoftTouch!=null&&SoftTouch(vehicleID,closing)) continue;
    Quaternion inverse=Quaternion.Inverse(p.Rotation);
    Vector3 local0=inverse*(previous-p.Position),local1=inverse*(previous+velocity*.5f-p.Position);
    Quaternion relativeRotation=inverse*frameData.m_rotation; Vector3 side=relativeRotation*Vector3.right,forward=relativeRotation*Vector3.forward;
    float halfX=w.Size.x*.5f+Math.Abs(side.x)*size.x*.5f+Math.Abs(forward.x)*size.z*.5f;
    float halfZ=w.Size.z*.5f+Math.Abs(side.z)*size.x*.5f+Math.Abs(forward.z)*size.z*.5f;
    if(!CrashRules.Sweep(local0.x,local0.z,local1.x,local1.z,halfX,halfZ,previous.y-p.Position.y)) continue;
    if(wrecks.Count>=(int)CityDrama.Options.PhysicsLimit) return;
    collisionCooldown[vehicleID]=Now+2;
    if(StartInternal(vehicleID,false,true)) {
     // The two rigid bodies exchange momentum through their actual collider contact.
     // Do not apply a second synthetic impulse on top of the physics collision.
     Secondary++;
     Debug.Log("[RoadDrama] Secondary collision car="+vehicleID+" wreck="+w.ID+" closingNative="+closing);
    }
    return;
   }
  }
  static void Restore(ushort id,Wreck w) {
   ref Vehicle v=ref VehicleManager.instance.m_vehicles.m_buffer[id]; if(v.m_infoIndex!=w.Prefab || (v.m_flags & Vehicle.Flags.Created)==0) return;
   if(!w.WasStopped) v.m_flags &= ~Vehicle.Flags.Stopped;
   Vehicle.Frame f=v.GetLastFrameData(); Vector3 forward=w.Pose.Rotation*Vector3.forward; forward.y=0; f.m_rotation=forward.sqrMagnitude>.01f ? Quaternion.LookRotation(forward) : w.Rotation;
   f.m_position.y=w.Ground; f.m_velocity=Vector3.zero; v.m_frame0=v.m_frame1=v.m_frame2=v.m_frame3=f;
  }
  public static void Clear() { foreach(var p in wrecks) Restore(p.Key,p.Value); wrecks.Clear(); Published=new Wreck[0]; Total=Secondary=0; Array.Clear(collisionCooldown,0,collisionCooldown.Length); }
  public static void Finish(ushort id) {Wreck w;if(wrecks.TryGetValue(id,out w)) Restore(id,w);Released(id);}
 }
 // Physics stays on the Unity thread; immutable poses cross into native simulation.
 public sealed class CrashEffects:MonoBehaviour {
  sealed class Proxy { internal Wreck Wreck; internal GameObject Root,Floor; internal Rigidbody Body; internal PhysicMaterial Material; internal bool Paused; internal Vector3 Velocity,Angular; internal float LookAt; }
  readonly Dictionary<ushort,Proxy> proxies=new Dictionary<ushort,Proxy>();
  void FixedUpdate() {
   Wreck[] snapshot=CrashEngine.Published; HashSet<ushort> present=new HashSet<ushort>();
   bool paused=SimulationManager.instance.SimulationPaused;
   foreach(Wreck w in snapshot) {
    present.Add(w.ID); Proxy p;
    if(proxies.TryGetValue(w.ID,out p) && p.Wreck!=w) { Dispose(p); proxies.Remove(w.ID); p=null; }
    if(p==null) {
     p=new Proxy { Wreck=w,Root=new GameObject("RoadDrama physics car "+w.ID),Floor=new GameObject("RoadDrama local road") };
     p.Root.transform.position=w.Initial; p.Root.transform.rotation=w.Rotation;
     BoxCollider box=p.Root.AddComponent<BoxCollider>(); box.size=w.Size; box.center=Vector3.up*w.Size.y*.5f;
     p.Material=new PhysicMaterial("RoadDrama road friction"); p.Material.dynamicFriction=.55f; p.Material.staticFriction=.75f; p.Material.bounciness=.08f; box.material=p.Material;
     p.Root.AddComponent<CitiesStreetRacing.CrumpleProbe>().Car=w.ID;p.Body=p.Root.AddComponent<Rigidbody>(); p.Body.mass=w.Mass; p.Body.centerOfMass=Vector3.up*w.Size.y*.42f; p.Body.drag=.08f; p.Body.angularDrag=.25f; p.Body.solverIterations=8; p.Body.collisionDetectionMode=CollisionDetectionMode.ContinuousDynamic; p.Body.maxAngularVelocity=10; p.Body.maxDepenetrationVelocity=1.5f; /* v34: two that overlap when the second becomes a wreck are eased apart, not shot into the air */
     p.Body.velocity=w.Velocity; p.Body.angularVelocity=w.Angular;
     { CitiesStreetRacing.CrumpleProbe probe=p.Root.GetComponent<CitiesStreetRacing.CrumpleProbe>(); if(probe!=null) probe.Prime(p.Body); } // v17 dents: how it moves into its first step - a car that becomes a wreck against another meets it in that one
     p.Floor.transform.position=w.Initial-Vector3.up*.15f; p.Floor.transform.rotation=w.Rotation;
     BoxCollider ground=p.Floor.AddComponent<BoxCollider>(); ground.size=new Vector3(256,.25f,256); ground.sharedMaterial=p.Material;
     // Separate local support planes must not become invisible ledges for another wreck.
     foreach(Proxy other in proxies.Values) { Physics.IgnoreCollision(box,other.Floor.GetComponent<Collider>()); Physics.IgnoreCollision(other.Root.GetComponent<Collider>(),ground); }
     proxies[w.ID]=p;
    }
    if(paused!=p.Paused) { p.Paused=paused; if(paused) { p.Velocity=p.Body.velocity;p.Angular=p.Body.angularVelocity;p.Body.isKinematic=true; } else { p.Body.isKinematic=false;p.Body.velocity=p.Velocity;p.Body.angularVelocity=p.Angular; } }
    if(!paused){Vector3 up=p.Body.velocity;if(up.y>4.5f){up.y=4.5f;p.Body.velocity=up;}if((p.LookAt-=Time.fixedDeltaTime)<=0f&&up.sqrMagnitude>.04f){p.LookAt=.1f;Lay(p,up);}}
    w.Pose=new CrashPose { Position=p.Body.position,Rotation=p.Body.rotation,Velocity=p.Body.velocity/CrashRules.VelocityScale };
   }
   foreach(ushort id in new List<ushort>(proxies.Keys)) if(!present.Contains(id)) { Dispose(proxies[id]); proxies.Remove(id); }
  }
  // v34: the road under it, as it is where the car has got to. (The floor lay as the car had stood: from a car going uphill, or with its nose up, it led on
  // into the air, and the wreck slid up it.)
  static void Lay(Proxy p,Vector3 v){Vector3 at=p.Body.position;float ground=CityDrama.PedestrianRoutes.Ground(at,at.y);Vector3 dir=new Vector3(v.x,0f,v.z);dir=dir.sqrMagnitude>.04f?dir.normalized:Vector3.forward;Vector3 side=new Vector3(dir.z,0f,-dir.x);
   Quaternion q=CrashRules.Slope(ground,CityDrama.PedestrianRoutes.Ground(at+dir*3f,ground),CityDrama.PedestrianRoutes.Ground(at+side*2f,ground),dir);Vector3 to=new Vector3(at.x,ground,at.z);if((p.Floor.transform.position+Vector3.up*.15f-to).sqrMagnitude<.0001f&&Quaternion.Angle(q,p.Floor.transform.rotation)<.3f)return;p.Floor.transform.position=to-Vector3.up*.15f;p.Floor.transform.rotation=q;}
  static void Dispose(Proxy p) { UnityEngine.Object.Destroy(p.Root); UnityEngine.Object.Destroy(p.Floor); UnityEngine.Object.Destroy(p.Material); }
  void OnDestroy() { foreach(Proxy p in proxies.Values) Dispose(p); proxies.Clear(); }
 }
}

