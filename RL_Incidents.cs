using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Runtime.CompilerServices;
using ColossalFramework;
using HarmonyLib;
using ICities;
using UnityEngine;
using Debug=UnityEngine.Debug;
namespace CitiesRaceLab {
 public static class IncidentRules {
  public static float Interval(float rate,float uniform) {return rate<=0 ? float.PositiveInfinity : (float)(-Math.Log(Math.Max(.00001,Math.Min(.99999,uniform)))*60/rate);}
  public static bool Ready(bool police,bool medical,bool fire) {return police && medical && fire;}
  public static bool Walks(float distance,float height) {return distance<=80 && Math.Abs(height)<8;}
  public static bool Arrived(float distance,float height) {return distance<=32 && Math.Abs(height)<4;}
 }
 public static class Settings {
  public static volatile float Frequency=0,FireChance=.4f;public static volatile int MaxScenes=6;
  static readonly string file=CitiesStreetRacing.Plat.Data("RaceLab.response-settings");
  static Settings() {try {float rate;if(File.Exists(file) && float.TryParse(File.ReadAllLines(file)[0],NumberStyles.Float,CultureInfo.InvariantCulture,out rate) && !float.IsNaN(rate) && !float.IsInfinity(rate)) Frequency=Math.Max(0,Math.Min(10,rate));string[] lines=File.Exists(file)?File.ReadAllLines(file):new string[0];if(lines.Length>=3){float fire;int limit;if(float.TryParse(lines[1],NumberStyles.Float,CultureInfo.InvariantCulture,out fire))FireChance=CityDrama.Rules.Clamp(fire,0,1,.4f);if(int.TryParse(lines[2],out limit))MaxScenes=Math.Max(1,Math.Min(12,limit));}}catch(Exception ex) {Debug.LogWarning("[RaceLab] Settings read: "+ex.Message);}}
  public static void Save() {try {CitiesStreetRacing.SafeFile.Lines(file,new string[]{Frequency.ToString(CultureInfo.InvariantCulture),FireChance.ToString(CultureInfo.InvariantCulture),MaxScenes.ToString()});}catch(Exception ex) {Debug.LogWarning("[RaceLab] Settings write: "+ex.Message);}}
 }
 // v12: merged into RaceLab; CitiesStreetRacing.Mod is the mod's one IUserMod and every Race Lab setting is in the panel's RaceWay Lab section.
 // v12 merge: not a LoadingExtension of its own. CitiesStreetRacing.Loading runs it after its own load (the crash engine and
 // the classes are ready then) and before its own unload: two loaders in one assembly run in type order, which put this one first.
 public sealed class Loading {
  static Harmony harmony;static GameObject host;
  public void OnLevelLoaded(LoadMode mode) {
   if(mode!=LoadMode.NewGame && mode!=LoadMode.LoadGame && mode!=LoadMode.NewGameFromScenario) return;
   try {
    // v12 merge: one crash engine, installed by the street side (CitiesStreetRacing.Loading); a wreck this side adopts stays until its crews clear it
    harmony=new Harmony("local.cities.racelab");Assets.Read();Assets.Refresh();RaceOptions.Read();ExtraOptions.Read();RaceAssets.Build();RaceDirector.Install(harmony);Settings.Frequency=0;RoadDrama.CrashEngine.KeepWreck=Incidents.Adopted;Incidents.Install(harmony);
    host=new GameObject("RaceLab race director and effects");host.AddComponent<RaceControls>();host.AddComponent<RaceVisuals>();host.AddComponent<LabRaceVisuals>();host.AddComponent<IncidentEffects>();
    Incidents.Active=true;SimulationManager.instance.AddAction(delegate{Incidents.Restore();RaceDirector.Restore();});Incidents.Status="Ready. Random crashes: "+Settings.Frequency.ToString("0.0")+" per unpaused minute.";Debug.Log("[RaceLab] Race director ready: the RaceWay Lab section of the RaceLab panel (Ctrl+Shift+R).");
   }catch(Exception ex) {Incidents.Active=false;RoadDrama.CrashEngine.KeepWreck=null;if(harmony!=null) harmony.UnpatchAll("local.cities.racelab");if(host!=null)UnityEngine.Object.Destroy(host);Debug.LogError("[RaceLab] Load failed: "+ex);}
  }
  public void OnLevelUnloading() {RaceDirector.Pending=null;RaceDirector.Clear();RaceAssets.Clear();Incidents.Active=false;Incidents.Clear();Incidents.ResetCity();RoadDrama.CrashEngine.KeepWreck=null;if(host!=null) UnityEngine.Object.Destroy(host);if(harmony!=null) harmony.UnpatchAll("local.cities.racelab");}
 }
 public sealed class Tick:ThreadingExtensionBase {
  long last;
  public override void OnBeforeSimulationFrame() {
   long now=Stopwatch.GetTimestamp();float dt=last==0 ? 0 : (float)((double)(now-last)/Stopwatch.Frequency);last=now;
   if(!Incidents.Active || SimulationManager.instance.SimulationPaused) return;
   long timing=CityDrama.Metrics.Begin();try {RaceDirector.Tick(Math.Min(dt,.1f));Incidents.Tick(Math.Min(dt,.1f));}catch(Exception ex) {Debug.LogError("[RaceLab] Tick failed: "+ex);}finally {CityDrama.Metrics.End(timing);}
  }
 }
 internal enum Service {Police,Medical,Fire,Tow}
 internal sealed class Response {internal ushort Vehicle,Prefab;internal Service Role;internal Incident Incident;internal Vector3 Goal;internal float Arrived,NextRoute,Assigned,Work;internal bool Done,Near;internal int Stuck;} // v34: Stuck: steps it can't go on; Near: it got no closer and does its work from there
 internal sealed class Incident {internal int ID;internal ushort Car,Prefab;internal float Start,CatchAt,CleanupAt;internal uint Patient;internal int Severity;internal bool TowDone;internal volatile bool Gone;internal bool Burning,PoliceDone,MedicalDone,FireDone;internal Vector3 Position;internal readonly Response[] Responses=new Response[4];internal readonly float[] NextDispatch=new float[4];}
 internal sealed class IncidentView {internal int ID;internal ushort Car;internal Vector3 Position;internal bool Burning,FireDone;internal string Summary;}
 public static partial class Incidents {
  static readonly CitiesStreetRacing.Few<Incident> incidents=new CitiesStreetRacing.Few<Incident>(); // (these may be looked into on any thread: SimGuard.cs)
  static readonly CitiesStreetRacing.ById<Incident> byCar=new CitiesStreetRacing.ById<Incident>();
  static readonly CitiesStreetRacing.ById<Response> leases=new CitiesStreetRacing.ById<Response>();
  static readonly CitiesStreetRacing.ById<ushort> returns=new CitiesStreetRacing.ById<ushort>();
  static readonly CitiesStreetRacing.Few<Func<ushort,bool>> otherOwners=new CitiesStreetRacing.Few<Func<ushort,bool>>();static bool bridgesReady;
  static readonly MethodInfo route=typeof(CarAI).GetMethod("StartPathFind",BindingFlags.Instance|BindingFlags.NonPublic,null,new Type[]{typeof(ushort),typeof(Vehicle).MakeByRefType(),typeof(Vector3),typeof(Vector3),typeof(bool),typeof(bool),typeof(bool)},null);
  internal static volatile IncidentView[] Views=new IncidentView[0];
  public static volatile bool Active;public static float Clock;
  public static volatile int Count,Cleared;public static volatile string Status="Ready. Random crashes: 0.5 per unpaused minute.";
  static float nextTick,nextCrash,lastRate=-1;static int nextID;
  // Sibling mods (ZombieLab, CrimeLab, TrafficIncidents) find the merged mod as "RaceLab" and ask here: its street racers, pursuits and patrols count too.
  public static bool Owns(ushort id) {return OwnsLeases(id) || RoadDrama.CrashEngine.OwnsLocal(id) || CitiesStreetRacing.Pursuits.OwnsOwn(id);}
  internal static bool OwnsLeases(ushort id) {return Active && leases.ContainsKey(id);}
  internal static bool Adopted(ushort id) {return Active && byCar.ContainsKey(id);}
  static bool RaceCar(ushort id) {VehicleInfo info=VehicleManager.instance.m_vehicles.m_buffer[id].Info;return info!=null && info.m_vehicleAI is RaceCarAI;}
  static bool OtherOwns(ushort id) {
   if(!bridgesReady) {bridgesReady=true;foreach(Assembly a in AppDomain.CurrentDomain.GetAssemblies()) {string name=a.GetName().Name;if(name!="ZombieLab" && name!="CrimeLab" && name!="StreetRacing" && name!="TrafficIncidents") continue;Type t=a.GetType(name=="ZombieLab" ? "CitiesZombieLab.PoliceBridge" : name=="StreetRacing" ? "CitiesStreetRacing.Pursuits" : name=="TrafficIncidents" ? "CitiesTrafficIncidents.Incidents" : "CitiesCrimeLab.Pursuits");MethodInfo m=t==null ? null : t.GetMethod("Owns");if(m!=null) otherOwners.Add((Func<ushort,bool>)Delegate.CreateDelegate(typeof(Func<ushort,bool>),m));}}
   foreach(Func<ushort,bool> owns in otherOwners) if(owns(id)) return true;return CitiesStreetRacing.Pursuits.OwnsOwn(id);
  }
  public static void Install(Harmony h) {
   if(route==null) throw new Exception("Native road path API missing");
   Type[] sig={typeof(ushort),typeof(Vehicle).MakeByRefType(),typeof(Vehicle.Frame).MakeByRefType(),typeof(ushort),typeof(Vehicle).MakeByRefType(),typeof(int)};
   h.CreateReversePatcher(typeof(CarAI).GetMethod("SimulationStep",sig),new HarmonyMethod(typeof(Incidents).GetMethod("BaseCarStep"))).Patch();
   foreach(Type t in new Type[]{typeof(PoliceCarAI),typeof(AmbulanceAI),typeof(FireTruckAI),typeof(GarbageTruckAI)}) {
    h.Patch(t.GetMethod("SimulationStep",sig),prefix:new HarmonyMethod(typeof(Incidents).GetMethod("ServiceStep")));
    h.Patch(t.GetMethod("SetTarget"),prefix:new HarmonyMethod(typeof(Incidents).GetMethod("Guard")));
    h.Patch(t.GetMethod("UpdateBuildingTargetPositions"),prefix:new HarmonyMethod(typeof(Incidents).GetMethod("Guard")));
    h.Patch(t.GetMethod("ArriveAtDestination"),prefix:new HarmonyMethod(typeof(Incidents).GetMethod("Destination")));
    h.Patch(t.GetMethod("ShouldReturnToSource",BindingFlags.Instance|BindingFlags.NonPublic),prefix:new HarmonyMethod(typeof(Incidents).GetMethod("ReturnHome")));
   }
   h.Patch(typeof(CarAI).GetMethod("FrameDataUpdated"),postfix:new HarmonyMethod(typeof(Incidents).GetMethod("Caution")));
   h.Patch(typeof(VehicleManager).GetMethod("ReleaseVehicle",new Type[]{typeof(ushort)}),prefix:new HarmonyMethod(typeof(Incidents).GetMethod("Released")));
  }
  [HarmonyReversePatch]
  [MethodImpl(MethodImplOptions.NoInlining)]
  public static void BaseCarStep(CarAI instance,ushort vehicleID,ref Vehicle vehicleData,ref Vehicle.Frame frameData,ushort leaderID,ref Vehicle leaderData,int lodPhysics) {throw new NotImplementedException("Harmony reverse patch was not installed");}
  public static bool Guard(ushort vehicleID) {return !leases.ContainsKey(vehicleID);}
  public static bool Destination(ushort vehicleID,ref bool __result) {if(!leases.ContainsKey(vehicleID)) return true;__result=false;return false;}
  public static bool ReturnHome(ushort vehicleID,ref Vehicle data,ref bool __result) {
   if(leases.ContainsKey(vehicleID)) {__result=false;return false;}
   ushort prefab;if(returns.TryGetValue(vehicleID,out prefab) && prefab==data.m_infoIndex) {__result=true;return false;}return true;
  }
  public static void VehicleUnavailable(ushort vehicle){Released(vehicle);}
  public static void Released(ushort vehicle) {Response r;if(leases.TryGetValue(vehicle,out r)) {r.Incident.Responses[(int)r.Role]=null;leases.Remove(vehicle);}returns.Remove(vehicle);Incident scene;if(byCar.TryGetValue(vehicle,out scene)){if(!CitiesStreetRacing.SimGuard.Seen)Finish(scene,false,true);else{scene.Gone=true;byCar.Remove(vehicle);}}} // (steps on several threads: Tick ends the scene, it sends its cars home and others may be stepping them)
  public static bool IsResponder(ushort id) {return leases.ContainsKey(id);}
  static bool Live(ushort id,ushort prefab) {if(id==0||id>=VehicleManager.instance.m_vehicles.m_buffer.Length)return false;ref Vehicle v=ref VehicleManager.instance.m_vehicles.m_buffer[id];return v.m_infoIndex==prefab && (v.m_flags & (Vehicle.Flags.Created|Vehicle.Flags.Deleted))==Vehicle.Flags.Created;}
  static bool Eligible(ushort id,ref Vehicle v) {return (v.m_flags & (Vehicle.Flags.Created|Vehicle.Flags.Spawned|Vehicle.Flags.Deleted|Vehicle.Flags.Underground|Vehicle.Flags.Flying))==(Vehicle.Flags.Created|Vehicle.Flags.Spawned) && v.Info!=null && v.Info.m_vehicleAI is PassengerCarAI && v.GetLastFrameVelocity().sqrMagnitude>=4 && !RoadDrama.CrashEngine.Owns(id) && !OtherOwns(id) && !CitiesStreetRacing.PlayerLife.IsHomeCar(id);}
  static bool Crash(ushort id) {
   ref Vehicle v=ref VehicleManager.instance.m_vehicles.m_buffer[id];if(incidents.Count>=Settings.MaxScenes || !Eligible(id,ref v)) return false;
   RoadDrama.CrashEngine.StartLocal(id,SimulationManager.instance.m_randomizer.Int32(100u)<35);if(!RoadDrama.CrashEngine.OwnsLocal(id)) return false;
   Adopt(id,v.m_infoIndex);return true;
  }
  static void Adopt(ushort id,ushort prefab) {
   foreach(Incident i in incidents) if(i.Car==id) return;
   float catchAt=SimulationManager.instance.m_randomizer.Int32(10000u)<Settings.FireChance*10000 ? Clock+8+SimulationManager.instance.m_randomizer.Int32(18u) : float.PositiveInfinity;
   uint patient=VehicleManager.instance.m_vehicles.m_buffer[id].Info.m_vehicleAI.GetOwnerID(id,ref VehicleManager.instance.m_vehicles.m_buffer[id]).Citizen;
   Incident scene=new Incident {Patient=0,Severity=VehicleManager.instance.m_vehicles.m_buffer[id].GetLastFrameVelocity().magnitude>5?2:1,ID=++nextID,Car=id,Prefab=prefab,Start=Clock,CatchAt=catchAt,Position=VehicleManager.instance.m_vehicles.m_buffer[id].GetLastFramePosition()};incidents.Add(scene);byCar[id]=scene;Count=incidents.Count;
   Status="Crash #"+scene.ID+": waiting for police, ambulance and fire service.";Debug.Log("[RaceLab] "+Status+" car="+id);
  }
  public static void Demo(Vector3 camera) {
   ushort chosen=0;float best=400*400;Vehicle[] b=VehicleManager.instance.m_vehicles.m_buffer;
   for(int i=1;i<b.Length;i++) if(Eligible((ushort)i,ref b[i])) {float d=(b[i].GetLastFramePosition()-camera).sqrMagnitude;if(d<best) {best=d;chosen=(ushort)i;}}
   if(chosen==0 || !Crash(chosen)) Status="No available moving civilian car near the camera, or incident limit reached.";
  }
  static void RandomCrash() {
   Vehicle[] b=VehicleManager.instance.m_vehicles.m_buffer;ushort chosen=0;uint count=0;
   for(int i=1;i<b.Length;i++) if(Eligible((ushort)i,ref b[i])) {uint weight=(uint)Math.Max(1,(int)(Risk((ushort)i,ref b[i])*10));count+=weight;if(SimulationManager.instance.m_randomizer.Int32(count)<weight)chosen=(ushort)i;}
   if(chosen!=0) Crash(chosen);
  }
  static bool Matches(VehicleAI ai,Service role) {return role==Service.Police ? ai is PoliceCarAI : role==Service.Medical ? ai is AmbulanceAI : role==Service.Fire ? ai is FireTruckAI : ai is GarbageTruckAI;}
  static int Capacity(BuildingAI ai,Service role) {return role==Service.Police && ai is PoliceStationAI ? ((PoliceStationAI)ai).PoliceCarCount : role==Service.Medical && ai is HospitalAI ? ((HospitalAI)ai).m_ambulanceCount : role==Service.Fire && ai is FireStationAI ? ((FireStationAI)ai).m_fireTruckCount : 0;}
  static int Fleet(ref Building station,Service role) {
   int count=0,guard=0;ushort id=station.m_ownVehicles;while(id!=0 && guard++<65536) {ref Vehicle v=ref VehicleManager.instance.m_vehicles.m_buffer[id];id=v.m_nextOwnVehicle;if(v.Info!=null && Matches(v.Info.m_vehicleAI,role)) count++;}return count;
  }
  static ushort Dispatch(Incident scene,Service role) {
   Vehicle[] vehicles=VehicleManager.instance.m_vehicles.m_buffer;ushort chosen=0;float best=3000*3000;
   for(int i=1;i<vehicles.Length;i++) {
    ref Vehicle v=ref vehicles[i];if((v.m_flags & (Vehicle.Flags.Created|Vehicle.Flags.Spawned|Vehicle.Flags.Emergency1|Vehicle.Flags.Emergency2|Vehicle.Flags.Stopped))!=(Vehicle.Flags.Created|Vehicle.Flags.Spawned) || v.Info==null || !Matches(v.Info.m_vehicleAI,role) || leases.ContainsKey((ushort)i) || v.m_transferSize!=0 || (v.m_flags & (Vehicle.Flags.GoingBack|Vehicle.Flags.WaitingTarget))==0 || (role==Service.Police && v.Info.m_class.m_level>=ItemClass.Level.Level4) || OtherOwns((ushort)i) || RoadDrama.CrashEngine.Owns((ushort)i)) continue;
    float d=(v.GetLastFramePosition()-scene.Position).sqrMagnitude;if(d<best) {best=d;chosen=(ushort)i;}
   }
   if(chosen!=0) return chosen;
   if(role==Service.Tow) return CityDrama.Fleet.Garbage(scene.Position,Owns);
   ushort source=0;best=float.MaxValue;Building[] buildings=BuildingManager.instance.m_buildings.m_buffer;
   for(int i=1;i<buildings.Length;i++) {
    ref Building station=ref buildings[i];if((station.m_flags & (Building.Flags.Created|Building.Flags.Active|Building.Flags.Deleted|Building.Flags.Collapsed|Building.Flags.Evacuating))!=(Building.Flags.Created|Building.Flags.Active) || station.Info==null || station.m_fireIntensity!=0) continue;
    int capacity=Capacity(station.Info.m_buildingAI,role);if(capacity==0) continue;
    int production=PlayerBuildingAI.GetProductionRate(station.m_productionRate,EconomyManager.instance.GetBudget(station.Info.m_class));capacity=(capacity*production+99)/100;
    if(Fleet(ref station,role)>=capacity) continue;float d=(station.m_position-scene.Position).sqrMagnitude;if(d<best) {best=d;source=(ushort)i;}
   }
   if(source==0) return 0;
   ref Building b=ref buildings[source];VehicleInfo info=VehicleManager.instance.GetRandomVehicleInfo(ref SimulationManager.instance.m_randomizer,b.Info.m_class.m_service,b.Info.m_class.m_subService,b.Info.m_class.m_level,VehicleInfo.VehicleType.Car);
   if(info==null || !Matches(info.m_vehicleAI,role) || (role==Service.Police && info.m_class.m_level>=ItemClass.Level.Level4)) return 0;
   TransferManager.TransferReason reason=role==Service.Police ? TransferManager.TransferReason.Crime : role==Service.Medical ? TransferManager.TransferReason.Sick : TransferManager.TransferReason.Fire;
   if(!VehicleManager.instance.CreateVehicle(out chosen,ref SimulationManager.instance.m_randomizer,info,b.m_position,reason,true,false)) return 0;
   info.m_vehicleAI.SetSource(chosen,ref vehicles[chosen],source);return chosen;
  }
  static bool Route(Response response) {
   ref Vehicle v=ref VehicleManager.instance.m_vehicles.m_buffer[response.Vehicle];if((v.m_flags & Vehicle.Flags.WaitingPath)!=0) return true;
   if(response.Goal==Vector3.zero){Vector3 direction=(response.Incident.Position-v.GetLastFramePosition()).normalized;response.Goal=response.Incident.Position-direction*18+Vector3.Cross(Vector3.up,direction)*((int)response.Role-1)*3;}
   Vector3 target=response.Goal;
   object[] args={response.Vehicle,v,v.GetLastFramePosition(),target,true,true,false};bool ok=(bool)route.Invoke(v.Info.m_vehicleAI,args);v=(Vehicle)args[1];response.NextRoute=Clock+5;return ok;
  }
  static void Claim(Incident scene,Service role,ushort id) {
   ref Vehicle v=ref VehicleManager.instance.m_vehicles.m_buffer[id];
   MethodInfo remove=v.Info.m_vehicleAI.GetType().GetMethod("RemoveOffers",BindingFlags.Instance|BindingFlags.NonPublic);
   if(remove!=null) {object[] args={id,v};remove.Invoke(v.Info.m_vehicleAI,args);v=(Vehicle)args[1];}
   v.m_flags &= ~(Vehicle.Flags.WaitingTarget|Vehicle.Flags.GoingBack|Vehicle.Flags.Stopped|Vehicle.Flags.Arriving|Vehicle.Flags.Leaving);v.m_flags |= Vehicle.Flags.Emergency2;v.m_waitCounter=0;
   Response r=new Response {Vehicle=id,Prefab=v.m_infoIndex,Role=role,Incident=scene,Assigned=Clock};leases[id]=r;scene.Responses[(int)role]=r;
   if(!Route(r)) {scene.Responses[(int)role]=null;Release(r);Status="A responder could not find a road route; retrying.";}
  }
  public static bool ServiceStep(CarAI __instance,ushort vehicleID,ref Vehicle vehicleData,ref Vehicle.Frame frameData,ushort leaderID,ref Vehicle leaderData,int lodPhysics) {
   Response r;if(!Active || !leases.TryGetValue(vehicleID,out r)) return true;
   if(RoadDrama.CrashEngine.Owns(vehicleID)) return RoadDrama.CrashEngine.OwnsLocal(vehicleID) ? RoadDrama.CrashEngine.Step(vehicleID,ref vehicleData,ref frameData) : true;
   r.Stuck=vehicleData.m_blockCounter>0&&frameData.m_velocity.sqrMagnitude<.04f?Math.Min(r.Stuck+1,900):Math.Max(0,r.Stuck-2);vehicleData.m_flags |= Vehicle.Flags.Emergency2;vehicleData.m_waitCounter=0;vehicleData.m_blockCounter=(byte)Math.Min(r.Stuck,60); /* (the game takes a car away at 100; at 19 it steers round what it stands behind: RoadRound.cs) */
   Vector3 delta=frameData.m_position-r.Incident.Position;
   if(!r.Near&&r.Stuck>30&&IncidentRules.Walks(delta.magnitude,delta.y))r.Near=true; /* v34: in the queue behind the crash: they get out and walk the rest, as real crews do */
   if(r.Near || IncidentRules.Arrived(delta.magnitude,delta.y) && (r.Goal==Vector3.zero || (frameData.m_position-r.Goal).sqrMagnitude<12*12)) {
    if(r.Arrived==0) {r.Arrived=Clock;Debug.Log("[RaceLab] "+r.Role+" arrived incident="+r.Incident.ID+" vehicle="+vehicleID);}
    vehicleData.m_flags |= Vehicle.Flags.Stopped;frameData.m_velocity=Vector3.zero;frameData.m_blinkState=10;return false;
   }
   vehicleData.m_flags &= ~Vehicle.Flags.Stopped;
   BaseCarStep(__instance,vehicleID,ref vehicleData,ref frameData,leaderID,ref leaderData,lodPhysics);return false;
  }
  // The crews that stand in the road at their work (RoadRound: the traffic steers round them).
  internal static void Standing(List<CitiesStreetRacing.LaneThing> into){if(!Active)return;foreach(Response r in leases.Values){if(r.Arrived<=0||!Live(r.Vehicle,r.Prefab))continue;ref Vehicle v=ref VehicleManager.instance.m_vehicles.m_buffer[r.Vehicle];Vehicle.Frame f=v.GetLastFrameData();into.Add(CitiesStreetRacing.RoadRound.Of(f.m_position,f.m_rotation,v.Info.m_generatedInfo.m_size));}}
  static void Release(Response r) {
   leases.Remove(r.Vehicle);if(!Live(r.Vehicle,r.Prefab)) return;
   ref Vehicle v=ref VehicleManager.instance.m_vehicles.m_buffer[r.Vehicle];returns[r.Vehicle]=r.Prefab;
   v.m_flags &= ~(Vehicle.Flags.Stopped|Vehicle.Flags.Emergency1|Vehicle.Flags.Emergency2|Vehicle.Flags.WaitingTarget);v.Info.m_vehicleAI.SetTarget(r.Vehicle,ref v,0);
  }
  static string Job(Incident scene,Service role) {Response r=scene.Responses[(int)role];return r==null ? (role==Service.Tow&&!IncidentRules.Ready(scene.PoliceDone,scene.MedicalDone,scene.FireDone)?"comes last":"none free or no way there yet") : r.Done ? "done" : r.Arrived>0 ? "at work" : "on the way";}
  static void Publish() {
   IncidentView[] views=new IncidentView[incidents.Count];for(int i=0;i<views.Length;i++) {Incident s=incidents[i];views[i]=new IncidentView {ID=s.ID,Car=s.Car,Position=s.Position,Burning=s.Burning,FireDone=s.FireDone,Summary="Crash "+s.ID+": "+(s.Burning ? "on fire" : s.FireDone ? "fire out" : "smoking")+"  \u00b7  police "+Job(s,Service.Police)+"  \u00b7  ambulance "+Job(s,Service.Medical)+"  \u00b7  fire crew "+Job(s,Service.Fire)+"  \u00b7  tow truck "+Job(s,Service.Tow)+(s.Severity>1?"  \u00b7  a bad one":"")};}Views=views;Count=incidents.Count;
  }
  static void Finish(Incident scene,bool completed,bool removedExternally=false) {
   foreach(Response r in scene.Responses) if(r!=null) Release(r);
   incidents.Remove(scene);byCar.Remove(scene.Car);
   if(!removedExternally && Live(scene.Car,scene.Prefab)){RaceDirector.Retire(scene.Car);VehicleManager.instance.ReleaseVehicle(scene.Car);}else{RaceDirector.Retire(scene.Car);RoadDrama.CrashEngine.Finish(scene.Car);}
   if(completed) Cleared++;
   Status=completed ? "Crash #"+scene.ID+" cleared by all three services; traffic can resume." : "Crash #"+scene.ID+" cancelled.";Debug.Log("[RaceLab] "+Status);
  }
  public static void Tick(float dt) {
   Clock+=dt; // (the crash engine's clock and the shared options are the street side's: Pursuits.Tick)
   if(lastRate!=Settings.Frequency*CityDrama.Options.Difficulty) {lastRate=Settings.Frequency*CityDrama.Options.Difficulty;nextCrash=Clock+IncidentRules.Interval(lastRate,(SimulationManager.instance.m_randomizer.Int32(1000000u)+1)/1000001f);}
   if(Clock<nextTick) return;nextTick=Clock+.5f;
   if(Clock>=nextCrash && lastRate>0) {if(incidents.Count<Settings.MaxScenes) RandomCrash();nextCrash=Clock+IncidentRules.Interval(lastRate,(SimulationManager.instance.m_randomizer.Int32(1000000u)+1)/1000001f);}
   foreach(RoadDrama.Wreck w in RoadDrama.CrashEngine.Published) if(RaceCar(w.ID)) Adopt(w.ID,w.Prefab); // (one crash engine: street wrecks stay the street side's)
   int dispatches=0;foreach(Incident scene in new List<Incident>(incidents)) {
    if(scene.Gone) {Finish(scene,false,true);continue;}
    if(!Live(scene.Car,scene.Prefab)) {Finish(scene,false);continue;}
    scene.Position=VehicleManager.instance.m_vehicles.m_buffer[scene.Car].GetLastFramePosition();
    if(!scene.FireDone && Clock>=scene.CatchAt) scene.Burning=true;
    if(scene.Burning)foreach(Incident other in incidents)if(other!=scene&&!other.FireDone&&!other.Burning&&(other.Position-scene.Position).sqrMagnitude<12*12&&Math.Abs(other.Position.y-scene.Position.y)<4)other.CatchAt=Math.Min(other.CatchAt,Clock+8);
    for(int order=0;order<4;order++) {int role=order==0?2:order==1?1:order==2?0:3;
     if(role==3 && !IncidentRules.Ready(scene.PoliceDone,scene.MedicalDone,scene.FireDone))continue;
     if(role==0 && scene.PoliceDone || role==1 && scene.MedicalDone || role==2 && scene.FireDone || role==3 && scene.TowDone) continue;
     Response r=scene.Responses[role];
     if(r!=null && (!Live(r.Vehicle,r.Prefab) || RoadDrama.CrashEngine.Owns(r.Vehicle))) {Release(r);scene.Responses[role]=null;r=null;}
     if(r==null) {if(dispatches<2&&Clock>=scene.NextDispatch[role]) {dispatches++;scene.NextDispatch[role]=Clock+5+(scene.ID%5)*.2f;ushort chosen=Dispatch(scene,(Service)role);if(chosen!=0) Claim(scene,(Service)role,chosen);}continue;}
     if(r.Arrived==0 && Clock>=r.NextRoute && !Route(r)) {Release(r);scene.Responses[role]=null;continue;}
     if(r.Arrived==0 && Clock-r.Assigned>240) {Release(r);scene.Responses[role]=null;continue;}
     float duration=(role==0?6:role==1?10:role==2?14:12)*CityDrama.Options.ResponseScale*(scene.Severity==2?1.4f:1);
     if(r.Arrived>0) {
      Vector3 separation=VehicleManager.instance.m_vehicles.m_buffer[r.Vehicle].GetLastFramePosition()-scene.Position;
      if(IncidentRules.Arrived(separation.magnitude,separation.y)||r.Near&&IncidentRules.Walks(separation.magnitude,separation.y)) r.Work+=.5f;else {r.Near=false;r.Stuck=0;r.Arrived=0;r.Work=0;r.NextRoute=0;r.Goal=Vector3.zero;}
     }
     if(!r.Done && r.Work>=duration) {r.Done=true;if(role==0) scene.PoliceDone=true;else if(role==1) {scene.MedicalDone=true;Treat(scene,r);}else if(role==2) {scene.FireDone=true;scene.Burning=false;}else scene.TowDone=true;Debug.Log("[RaceLab] "+r.Role+" completed incident="+scene.ID);}
    }
    if(IncidentRules.Ready(scene.PoliceDone,scene.MedicalDone,scene.FireDone)&&scene.TowDone) {if(scene.CleanupAt==0) scene.CleanupAt=Clock+5;if(Clock>=scene.CleanupAt) Finish(scene,true);}
   }
   Publish();PublishCrews();
  }
  public static void Clear() {foreach(Incident scene in new List<Incident>(incidents)) Finish(scene,false);Views=new IncidentView[0];CityDrama.SceneVisuals.Published2=new CityDrama.SceneView[0];Count=0;nextTick=0;lastRate=-1;Status="Incidents cleared; responders return to their stations.";}
  public static void ResetCity() {returns.Clear();Clock=0;Cleared=0;nextID=0;nextTick=0;lastRate=-1;}
 }
 public sealed class IncidentEffects:MonoBehaviour {
  EffectInfo fire,smoke;bool ready;
  EffectInfo FindSmoke(EffectInfo effect,int depth) {if(effect==null || depth>8) return null;if(effect is ParticleEffect && effect.name.ToLowerInvariant().Contains("smoke")) return effect;MultiEffect multi=effect as MultiEffect;if(multi!=null && multi.m_effects!=null) foreach(MultiEffect.SubEffect e in multi.m_effects) {EffectInfo found=FindSmoke(e.m_effect,depth+1);if(found!=null) return found;}return null;}
  void Start() {
   fire=BuildingManager.instance.m_properties.m_fireEffect;smoke=FindSmoke(fire,0);
   if(smoke==null) foreach(EffectInfo e in EffectCollection.Effects) if(e is ParticleEffect && e.name.ToLowerInvariant().Contains("smoke")) {smoke=e;break;}
   if(fire!=null) fire.InitializeEffect();if(smoke!=null) smoke.InitializeEffect();ready=true;
   Debug.Log("[RaceLab] Native effects: fire="+(fire!=null ? fire.name : "missing")+" smoke="+(smoke!=null ? smoke.name : "missing"));
  }
  void LateUpdate() {
   if(!ready || SimulationManager.instance.SimulationPaused) return;RenderManager.CameraInfo camera=RenderManager.instance.CurrentCameraInfo;if(camera==null) return;
   foreach(IncidentView scene in Incidents.Views) {
    ref Vehicle v=ref VehicleManager.instance.m_vehicles.m_buffer[scene.Car];if(v.Info==null || (v.m_flags & Vehicle.Flags.Created)==0) continue;
    Vector3 position;Quaternion rotation;v.GetSmoothPosition(scene.Car,out position,out rotation);
    InstanceID id=new InstanceID {Vehicle=scene.Car};EffectInfo.SpawnArea area=new EffectInfo.SpawnArea(Matrix4x4.TRS(position,rotation,Vector3.one),v.Info.m_vehicleAI.GetEffectMeshData());
    area.m_halfWidth=.6f;area.m_halfHeight=.3f;
    float delta=Math.Min(Time.deltaTime,.05f);
    if(!scene.FireDone && smoke!=null) smoke.RenderEffect(id,area,Vector3.up*.2f,0,12,-1,delta,camera);
    if(scene.Burning && fire!=null) fire.RenderEffect(id,area,Vector3.zero,0,8,-1,delta,camera);
   }
  }
  void OnDestroy() {if(ready) {if(fire!=null) fire.ReleaseEffect();if(smoke!=null) smoke.ReleaseEffect();}}
 }
}
