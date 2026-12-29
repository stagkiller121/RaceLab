using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Reflection;
using ColossalFramework;
using HarmonyLib;
using ICities;
using UnityEngine;
using Debug=UnityEngine.Debug;
namespace CitiesStreetRacing {
 public sealed class Mod:IUserMod {
 // Every setting lives in the in-game panel (v9: one place per option); this page only points there.
 public void OnSettingsUI(UIHelperBase helper){UIHelperBase g=helper.AddGroup(Plat.Keys("All RaceLab settings are in its panel in a city: the RaceLab button at the top of the screen, Ctrl+Shift+X or Alt+X (Ctrl+Shift+R: the RaceWay Lab)"));
  g.AddButton("Open the RaceLab panel",delegate{if(Street.Active)StreetControls.Open=true;});try{StreetControls.TopOptions(helper);}catch(Exception ex){Debug.LogWarning("[RaceLab] Options page: "+ex.Message);}}
  public void OnEnabled(){Plat.Init();CrashRecorder.Start();try{JoinShow.Begin();MpShow.Begin();MpSetup.Begin();}catch(Exception ex){Debug.LogWarning("[RaceLab] Joining servers: "+ex.Message);} /* (v33) */} // the crash recorder ("black box", CrashRecorder.cs): records from the moment RaceLab is on
  public void OnDisabled(){try{MpSetup.End();MpShow.End();JoinShow.End();}catch(Exception ex){Debug.LogWarning("[RaceLab] Joining servers: "+ex.Message);}try{GaragePrefab.Unhook();}catch(Exception){} /* (no garage in the cities loaded from now on) */CrashRecorder.Stop("RaceLab disabled");}
  public string Name { get { return "RaceLab"; } }
  public string Description { get { return "Street racing and Race Day in one: illegal street racing (meets real people walk to, police pursuits), legal street racing (the Race maker, rally on dirt roads), racer mode, to drive through your own city yourself (Ctrl+Shift+D), and the RaceWay Lab for Race Day stadiums (the racing engine, the RaceLab Test, car classes, custom cars, leagues across stadiums, race director, drag and dirt racing). Ctrl+Shift+X (Mac: Cmd+Shift+X). Windows, macOS and Linux. Requires Harmony."; } }
 }
 public sealed class Loading:LoadingExtensionBase {
  static Harmony harmony; static GameObject host; /* (static: whenever a mod is added or updated while a city is open, the game makes a new one of these and drops the old) */ readonly CitiesRaceLab.Loading raceLab=new CitiesRaceLab.Loading(); // Race Lab's side: loaded after this one, unloaded before it
  // The garage building is made while the city loads, before its buildings are matched to their models (GaragePrefab.cs)
  public override void OnCreated(ILoading loading){base.OnCreated(loading);try{GaragePrefab.Hook();}catch(Exception ex){Debug.LogError("[RaceLab] Garage building: "+ex);}}
  public override void OnReleased(){try{GaragePrefab.Unhook();}catch(Exception){}base.OnReleased();}
  public override void OnLevelLoaded(LoadMode mode) {Plat.Init();TrackMemory.Folder=System.IO.Path.Combine(ColossalFramework.IO.DataLocation.localApplicationData,"RaceLab Track Memory");
   CrashRecorder.Step("city loaded ("+mode+")"); if(mode!=LoadMode.NewGame && mode!=LoadMode.LoadGame && mode!=LoadMode.NewGameFromScenario) return;
   if(TwoCopies.Check()){TwoCopies.Say();return;}
   try { CrashRecorder.Step("installing patches and panels"); SimGuard.Main();SimGuard.Still("hooks on");harmony=new Harmony("local.cities.streetracing");harmony.UnpatchAll("local.cities.streetracing"); Pursuits.Install(harmony); RoadDrama.CrashEngine.Install(harmony); host=new GameObject("CrimeLab controls"); host.AddComponent<StreetControls>();host.AddComponent<SpikeVisuals>();host.AddComponent<StreetNewsDesk>();host.AddComponent<MeetupVisuals>();host.AddComponent<RaceFx>();host.AddComponent<RaceShow>();host.AddComponent<GarageWindow>();host.AddComponent<RaceEditor>();host.AddComponent<PlayerSeat>();host.AddComponent<ChopperVisuals>();host.AddComponent<StreetBridge>();Part("race overlay",RaceOverlay.Install);RaceEngine.Shield();Part("mouse over panels",delegate{UiInput.Install(harmony);});RmHooks.Install(harmony);Part("closed roads",delegate{RoadClosure.Install(harmony);});host.AddComponent<ClosureShow>();host.AddComponent<RacerMode>();host.AddComponent<GarageButton>();host.AddComponent<GarageShop>();host.AddComponent<DealerShop>();host.AddComponent<CarShopButton>();CarShopCity.Install(harmony);host.AddComponent<PlayerLife>();PlayerLife.Install(harmony);RoadDrama.CrashEngine.SoftTouch=(id,closing)=>closing<RacerRules.WreckClosing&&(Street.IsRacer(id)||Pursuits.Chasing(id));Part("garage file",Garage.Read);Part("classes file",RaceClasses.Read);Part("RaceWay panel",RaceWayPanel.Install);ActionCamera.Enabled=false;/* the camera only follows on "Follow race" */Part("cars",delegate{Assets.Read();Assets.Refresh();});Part("car book",delegate{CarBook.Scan(Assets.Loaded);CarBook.ScanDuty();});Part("settings file",Street.Read);Street.Active=true; host.AddComponent<RoadDrama.CrashEffects>();host.AddComponent<CrumpleShop>();host.AddComponent<CityDrama.SceneVisuals>();CityDrama.Options.Reset();CityDrama.PedestrianRoutes.Reset(); Pursuits.Active=true;Pursuits.Automatic=false;Pursuits.Cautious=false;Part("race routes",Tracks.Restore); /* player race routes saved with the city (RaceTracks.cs) */SimulationManager.instance.AddAction(delegate{Part("closed roads",delegate{RoadClosure.Heal();});Part("chases",Pursuits.Restore);Part("street races",Street.Restore);Part("league",League.Restore);Part("citizen",PlayerLife.Restore);Part("car shops",CarShopCity.Restore);Pursuits.Automatic=false;Pursuits.Cautious=false;});Street.Install(harmony);CrashRecorder.Step("RaceLab ready in the city");Debug.Log("[StreetRacing] Pursuit v2 ready. Ctrl+Shift+X opens street racing controls."); }
   catch(Exception ex) {CrashRecorder.Step("LOAD FAILED: "+ex.Message);Street.Active=false;Pursuits.Active=false;RoadDrama.CrashEngine.Enabled=false;if(harmony!=null)harmony.UnpatchAll("local.cities.streetracing");if(host!=null)UnityEngine.Object.Destroy(host);Debug.LogError("[StreetRacing] Load failed "+ex); }
   CrashRecorder.Step("Race Day side loading");raceLab.OnLevelLoaded(mode);CrashRecorder.Step("Race Day side loaded");
  }
  // Each step for itself: whatever goes wrong in one, the hooks come off and the panels go.
  public override void OnLevelUnloading() { CrashRecorder.Step("city unloading");if(TwoCopies.Down)return;
   try{foreach(Action a in new Action[]{()=>{SimGuard.Still("city closing");},()=>{PlayerLife.Unload();},()=>{RacerMode.CityCloses();},()=>{TrackMemory.Clear();RoadRound.Clear();},()=>{raceLab.OnLevelUnloading();},()=>{MeetCrowd.Clear(true);},()=>{TrackDays.Clear();},()=>{RaceWay.Clear();},()=>{League.Clear();},()=>{RoutePreview.Clear();},()=>{ShortcutWork.Clear();},()=>{RacerKits.Clear();},()=>{RaceEditor.Open=false;if(RaceEditor.Mode!=EditMode.None)RaceEditor.Cancel();},()=>{Street.Clear();},()=>{Street.Active=false;Pursuits.Active=false;RoadDrama.CrashEngine.Enabled=false;RacerMode.CutsUnload();},()=>{Pursuits.Clear();},()=>{Pursuits.ResetCity();},()=>{Tracks.Clear();},()=>{RoadDrama.CrashEngine.Clear();}})Part("city closing",a);}
   finally{League.Pending=Tracks.Pending=Street.Pending=null;Street.Active=false;Pursuits.Active=false;RoadDrama.CrashEngine.Enabled=false;if(host!=null)UnityEngine.Object.Destroy(host);if(harmony!=null)harmony.UnpatchAll("local.cities.streetracing");} }
  // One that only makes things nicer: without it the rest still works.
  internal static void Part(string name,Action a){try{a();}catch(Exception ex){CrashRecorder.Step("left out, "+name+": "+ex.Message);Debug.LogError("[RaceLab] "+name+": "+ex);}}
 }
 public sealed class Thread:ThreadingExtensionBase {
  long last;
  public override void OnUpdate(float realTimeDelta,float simulationTimeDelta){TrackMemory.Flush(false);} // v14: the courses' memory to disk every 20 s when it changed
  public override void OnAfterSimulationFrame() { if(Street.Active){ RaceEngine.Frame(); RoutePreview.Tick(); ShortcutWork.Tick(); } } // every racer moves together, every frame
  public override void OnBeforeSimulationFrame() {
   SimGuard.Mine();long now=Stopwatch.GetTimestamp(); float dt=last==0 ? 0 : (float)((double)(now-last)/Stopwatch.Frequency); last=now;
   if(!Pursuits.Active || SimulationManager.instance.SimulationPaused) return;
   long timing=CityDrama.Metrics.Begin();try { Street.Tick(Math.Min(dt,.1f));Pursuits.Tick(Math.Min(dt,.1f));RoadRound.Look(Pursuits.Clock); } catch(Exception ex) { Debug.LogError("[StreetRacing] Tick "+ex); }finally {CityDrama.Metrics.End(timing);}
  }
 }
 public enum ChaseResult { Continue,Arrest,Escape }
 public static class ChaseRules {
  public static ChaseResult Resolve(float elapsed,float lost,float stopped,int nearby,int sectors) {
   if(stopped>=3 && nearby>=2 && sectors>=2) return ChaseResult.Arrest;
   if(lost>=15 || elapsed>=150) return ChaseResult.Escape;
   return ChaseResult.Continue;
  }
 }
 sealed class Patrol { internal float ShortAt; /* v17: next look for a shortcut */ internal float EngineAt,TurnAt; /* v13: next look for a racer going past the other way */ internal ushort ID,Prefab; internal int Role; internal float RouteAt; internal Vector3 Block; internal Quaternion Rotation; internal bool Blocked,OnFoot;internal Vector3 OfficerPosition;internal int Job=Pursuits.JobChase;internal Vector3 Aim; }
 sealed class Chase { internal float Still,Ringed;internal Vector3 StillAt; /* v13: how long it hasn't moved from StillAt, how long it's been surrounded */internal ushort Suspect,Prefab; internal uint Citizen; internal int Personality;internal ushort Foot;internal float FootStart,RecruitAt;internal float Start,Lost,Stopped,NextCrash; internal readonly Few<Patrol> Cars=new Few<Patrol>();
  // v2: sight / cooldown, heat, spike strips, crash arrest
  internal float Cooldown,NextSpike,BlownAt,ArrestWait,FleeAt;internal bool Seen=true,Blown,CrashChecked,BlockAnnounced;internal int Heat=1,Hits;internal Vector3 LastSeen,LastSeenVelocity,LastPosition,BlockAt,BlockAlong; internal float BlockHalf,AvoidAt,JoinAt; internal bool JoinAnnounced;internal int MinHeat;internal bool Test,Met;internal int UnitsLost; /* v17: units a run car put out of its chase */internal float Grace; /* v16 (Pursuits.OnRun) */internal float NewsAt,CopterAt;internal bool NoCopterNoted; }
 public static partial class Pursuits {
  static readonly Few<Chase> chases=new Few<Chase>(); // (v22: these lists may be looked into on any thread: SimGuard.cs)
  static readonly ById<Patrol> patrols=new ById<Patrol>();
  static readonly Shared<uint,float> cooldown=new Shared<uint,float>();
  static readonly ById<ushort> escorts=new ById<ushort>();
  static readonly MethodInfo path=typeof(CarAI).GetMethod("StartPathFind",BindingFlags.NonPublic|BindingFlags.Instance,null,new Type[]{typeof(ushort),typeof(Vehicle).MakeByRefType(),typeof(Vector3),typeof(Vector3),typeof(bool),typeof(bool),typeof(bool)},null);
  public static bool Active; public static volatile bool Automatic=true;
  public static float Clock; static float scan;
  public static volatile int Arrests,Escapes,Started,Count; public static volatile string Status="Ready. Automatic pursuits use actual criminal drivers.";
  static readonly Few<Func<ushort,bool>> externalOwners=new Few<Func<ushort,bool>>(); static bool bridgeResolved; static int scanCursor=1;
  public static bool IsSuspect(ushort id){if(!Active)return false;foreach(Chase c in chases)if(c.Foot==0&&c.Suspect==id)return true;return false;}
  public static bool Owns(ushort id) { return Active && (IsSuspect(id)||Street.IsRacer(id)||patrols.ContainsKey(id) || RoadDrama.CrashEngine.OwnsLocal(id)); }
  internal static bool OwnsOwn(ushort id){return Active&&(IsSuspect(id)||Street.IsRacer(id)||patrols.ContainsKey(id));} // (Race Lab's side asks this directly: one assembly now)
  static bool ZombieOwns(ushort id) {if(RmHooks.Hidden[id])return true; /* (racer mode has it: thrown, or a unit of its own) */
   if(!bridgeResolved) { bridgeResolved=true; string own=typeof(Pursuits).Assembly.GetName().Name; foreach(Assembly a in AppDomain.CurrentDomain.GetAssemblies()) if(a.GetName().Name!=own && (a.GetName().Name=="ZombieLab" || a.GetName().Name=="TrafficIncidents" || a.GetName().Name=="CrimeLab" || a.GetName().Name=="RaceLab")) { Type t=a.GetType(a.GetName().Name=="ZombieLab" ? "CitiesZombieLab.PoliceBridge" : a.GetName().Name=="CrimeLab" ? "CitiesCrimeLab.Pursuits" : a.GetName().Name=="RaceLab" ? "CitiesRaceLab.Incidents" : "CitiesTrafficIncidents.Incidents"); MethodInfo m=t==null ? null : t.GetMethod("Owns"); if(m!=null) externalOwners.Add((Func<ushort,bool>)Delegate.CreateDelegate(typeof(Func<ushort,bool>),m)); } }
   foreach(Func<ushort,bool> owns in externalOwners) if(owns(id)) return true;return CitiesRaceLab.Incidents.OwnsLeases(id);
  }
  public static void Install(Harmony h) {
   if(path==null) throw new Exception("Car path hook unavailable");
   Type[] sig={typeof(ushort),typeof(Vehicle).MakeByRefType(),typeof(Vehicle.Frame).MakeByRefType(),typeof(ushort),typeof(Vehicle).MakeByRefType(),typeof(int)};
   h.CreateReversePatcher(typeof(CarAI).GetMethod("SimulationStep",sig),new HarmonyMethod(typeof(Pursuits).GetMethod("BasePatrolStep"))).Patch();
   Type[] human={typeof(ushort),typeof(CitizenInstance).MakeByRefType(),typeof(CitizenInstance.Frame).MakeByRefType(),typeof(bool)};h.Patch(typeof(ResidentAI).GetMethod("SimulationStep",human),prefix:new HarmonyMethod(typeof(Pursuits).GetMethod("FootStep")));
   h.Patch(typeof(ResidentAI).GetMethod("SimulationStep",human),prefix:new HarmonyMethod(typeof(MeetCrowd).GetMethod("Walk"))); // v12: people walking to a race meet
   h.Patch(typeof(ResidentAI).GetMethod("SetRenderParameters",BindingFlags.Public|BindingFlags.Instance|BindingFlags.DeclaredOnly),prefix:new HarmonyMethod(typeof(MeetCrowd).GetMethod("Draw"))); // v32: the crowd of a professional race cheers
   h.Patch(typeof(PoliceCarAI).GetMethod("SimulationStep",sig),prefix:new HarmonyMethod(typeof(Pursuits).GetMethod("PoliceStep")));
   h.Patch(typeof(PoliceCopterAI).GetMethod("SimulationStep",sig),prefix:new HarmonyMethod(typeof(Pursuits).GetMethod("CopterStep"))); // v11: the pursuit flies a real police helicopter (PoliceV6.cs)
   h.Patch(typeof(RaceCarAI).GetMethod("SimulationStep",sig),prefix:new HarmonyMethod(typeof(RaceWay).GetMethod("CarStep"))); // v12: Race Day cars on the racing engine (RaceWay.cs)
   h.Patch(typeof(CarAI).GetMethod("FrameDataUpdated"),postfix:new HarmonyMethod(typeof(Pursuits).GetMethod("FrameUpdated")));
   h.Patch(typeof(VehicleManager).GetMethod("ReleaseVehicle",new Type[]{typeof(ushort)}),prefix:new HarmonyMethod(typeof(Pursuits).GetMethod("Released")));
   h.Patch(typeof(PoliceCarAI).GetMethod("ArriveAtDestination"),prefix:new HarmonyMethod(typeof(Pursuits).GetMethod("Destination")));
   h.Patch(typeof(PoliceCarAI).GetMethod("UpdateBuildingTargetPositions"),prefix:new HarmonyMethod(typeof(Pursuits).GetMethod("Collect")));
   h.Patch(typeof(PoliceCarAI).GetMethod("SetTarget"),prefix:new HarmonyMethod(typeof(Pursuits).GetMethod("Target")));
   h.Patch(typeof(PoliceCarAI).GetMethod("ShouldReturnToSource",BindingFlags.NonPublic|BindingFlags.Instance),prefix:new HarmonyMethod(typeof(Pursuits).GetMethod("ReturnToStation")));
   h.Patch(typeof(PoliceCarAI).GetMethod("TryCollectCrime",BindingFlags.NonPublic|BindingFlags.Instance,null,new Type[]{typeof(ushort),typeof(Vehicle).MakeByRefType(),typeof(Vehicle.Frame).MakeByRefType()},null),prefix:new HarmonyMethod(typeof(Pursuits).GetMethod("Collect")));
  }
  public static bool PatrolOwned(ushort id){return patrols.ContainsKey(id);}
  [HarmonyReversePatch]
  [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
  public static void BasePatrolStep(CarAI instance,ushort vehicleID,ref Vehicle vehicleData,ref Vehicle.Frame frameData,ushort leaderID,ref Vehicle leaderData,int lodPhysics){throw new NotImplementedException("Patrol reverse patch missing");}
  static ref Vehicle bForRam(ushort id){return ref VehicleManager.instance.m_vehicles.m_buffer[id];}
  static bool Live(ushort id,ushort prefab) {if(id==0||id>=VehicleManager.instance.m_vehicles.m_buffer.Length)return false; ref Vehicle v=ref VehicleManager.instance.m_vehicles.m_buffer[id]; return v.m_infoIndex==prefab && (v.m_flags & (Vehicle.Flags.Created|Vehicle.Flags.Spawned|Vehicle.Flags.Deleted))==(Vehicle.Flags.Created|Vehicle.Flags.Spawned); }
  // (v10, the Race maker's police test: the chase starts at that heat with that many units, past the pursuit limit; and a
  // racer made for the race - no driver - can be chased: caught, its car is impounded)
  public static bool BeginStreet(ushort id,int heat=0,int units=0){return Begin(id,true,heat,units);}
  static bool Begin(ushort id,bool demo,int heat=0,int units=0) {
   ref Vehicle v=ref VehicleManager.instance.m_vehicles.m_buffer[id]; if(v.Info==null || !(v.Info.m_vehicleAI is PassengerCarAI) || (v.m_flags & Vehicle.Flags.Spawned)==0 || !demo&&v.GetLastFrameVelocity().sqrMagnitude<.25f) return false;
   uint citizen=v.Info.m_vehicleAI.GetOwnerID(id,ref v).Citizen; if(citizen==0&&!Street.IsGenerated(id)) return false;
   if(citizen!=0){ref Citizen c=ref CitizenManager.instance.m_citizens.m_buffer[citizen]; if(c.Dead || c.Arrested || (!demo && !c.Criminal)) return false;}
   if(ZombieOwns(id) || RoadDrama.CrashEngine.Owns(id)) return false;
   float until; if(!demo && citizen!=0 && cooldown.TryGetValue(citizen,out until) && Clock<until) return false;
   foreach(Chase x in chases) if(x.Suspect==id) return false;
   if(chases.Count>=(units>0?10:MaxPursuits)) return false;
   Chase chase=new Chase { Suspect=id,Prefab=v.m_infoIndex,Citizen=citizen,Personality=SimulationManager.instance.m_randomizer.Int32(3u),Start=Clock,NextCrash=Clock+5,MinHeat=Mathf.Clamp(heat,0,5),Test=units>0 };
   int want=units>0?units:PursuitRules.Units(Math.Max(1,heat),PatrolLimit);ushort lead=Spotter!=0&&SpottedCar==id&&FreeUnit(Spotter,ref VehicleManager.instance.m_vehicles.m_buffer[Spotter])?Spotter:(ushort)0;
   if(lead!=0)Enlist(chase,lead); // (v13: the unit that saw it leads the chase)
   Recruit(chase,want); if(chase.Cars.Count==0) { Status="No available patrol cars nearby. Build a staffed police station."; return false; }
   if(lead!=0)Backup(chase,lead,want);
   if(citizen!=0)CitizenManager.instance.m_citizens.m_buffer[citizen].Criminal=true; chase.LastSeen=v.GetLastFramePosition(); chase.LastSeenVelocity=v.GetLastFrameVelocity(); chases.Add(chase);Note("Car "+id+": pursuit on, "+chase.Cars.Count+" unit"+(chase.Cars.Count>1?"s":"")+(heat>1?", heat "+heat:"")+(citizen==0?" (no driver: caught, it's impounded)":"")); Started++; Count=chases.Count; ActionCamera.Request(id,"Police pursuit started",2);if(!Quiet)StreetNews.Post(StreetNews.Police,"Units in pursuit of a speeding driver "+StreetNews.Place(id)+". Stay off the road! #pursuit",id);Status="Pursuit started: vehicle "+id; Debug.Log("[StreetRacing] "+Status); return true;
  }
  public static void Demo() {
   Vector3 center=SimulationManager.instance.m_simulationView.m_position; ushort best=0; float distance=float.MaxValue;
   Vehicle[] b=VehicleManager.instance.m_vehicles.m_buffer;
   for(int i=1;i<b.Length;i++) if((b[i].m_flags & Vehicle.Flags.Spawned)!=0 && b[i].Info!=null && b[i].Info.m_vehicleAI is PassengerCarAI && b[i].GetLastFrameVelocity().sqrMagnitude>.25f) {
    float d=(b[i].GetLastFramePosition()-center).sqrMagnitude; if(d<distance) { uint c=b[i].Info.m_vehicleAI.GetOwnerID((ushort)i,ref b[i]).Citizen; if(c!=0 && !CitizenManager.instance.m_citizens.m_buffer[c].Arrested) { best=(ushort)i; distance=d; } }
   }
   if(best==0) Status="No moving resident car near the camera."; else if(!Begin(best,true)) Status="Could not start pursuit. Need available patrol cars and a living driver.";
  }
  internal static bool Quiet; // set while a whole race is reported at once (one chirp for the race)
  // (v11: no free patrol car within 1.5 km - one straight out of the nearest station with one to spare, PoliceTest.cs;
  // not for a unit nearby joining in)
  // v13: the unit that spotted a racer (StreetRuntime.CopSees), set while its race is reported; whether a car is free to
  // chase (not in a chase, not answering a call, not carrying anyone, not a prison van)
  internal static ushort Spotter,SpottedCar;public static volatile int Backups;
  internal static bool FreeUnit(ushort id,ref Vehicle v){return !patrols.ContainsKey(id)&&(v.m_flags&(Vehicle.Flags.Spawned|Vehicle.Flags.Emergency2|Vehicle.Flags.Stopped))==Vehicle.Flags.Spawned&&v.Info!=null&&v.Info.m_vehicleAI is PoliceCarAI&&v.Info.m_class.m_level<ItemClass.Level.Level4&&v.m_transferSize==0&&!ZombieOwns(id);}
  internal static bool Clear(Vector3 from,Vector3 to){return ClearLine(from,to);}
  static void Enlist(Chase c,ushort id){Vehicle[] b=VehicleManager.instance.m_vehicles.m_buffer;Patrol p=new Patrol{ID=id,Prefab=b[id].m_infoIndex,Role=c.Cars.Count};c.Cars.Add(p);patrols[id]=p;
   b[id].m_flags&=~(Vehicle.Flags.GoingBack|Vehicle.Flags.WaitingTarget|Vehicle.Flags.Stopped|Vehicle.Flags.Arriving|Vehicle.Flags.Leaving);b[id].m_flags|=Vehicle.Flags.Emergency2;}
  // The unit that saw it calls it in: the patrols nearby are already on their way (Recruit), and the nearest station with
  // a car to spare sends one more on top; the call goes in the police log (the race's own news line says it was spotted).
  static void Backup(Chase c,ushort lead,int want){int before=c.Cars.Count;Vector3 pos=VehicleManager.instance.m_vehicles.m_buffer[c.Suspect].GetLastFramePosition();
   ushort st=Dispatch(pos,3000f);if(st!=0&&!patrols.ContainsKey(st))Enlist(c,st);Backups++;
   Note("Unit "+lead+" spotted car "+c.Suspect+" and called it in: "+(c.Cars.Count-1)+" more unit"+(c.Cars.Count==2?"":"s")+" responding"+(c.Cars.Count>before?", one from the nearest station":""));
   ActionCamera.Request(lead,"Police: racer spotted",2);}
  static void Recruit(Chase c,int limit,bool stations=true) {
   Vector3 pos=c.Foot!=0?CitizenManager.instance.m_instances.m_buffer[c.Foot].GetLastFramePosition():VehicleManager.instance.m_vehicles.m_buffer[c.Suspect].GetLastFramePosition(); Vehicle[] b=VehicleManager.instance.m_vehicles.m_buffer;
   while(c.Cars.Count<limit) {
    ushort chosen=0; float best=1500*1500;
    for(int i=1;i<b.Length;i++) {
     ref Vehicle v=ref b[i]; if(patrols.ContainsKey((ushort)i) || (v.m_flags & (Vehicle.Flags.Spawned|Vehicle.Flags.Emergency2|Vehicle.Flags.Stopped))!=Vehicle.Flags.Spawned || v.Info==null || !(v.Info.m_vehicleAI is PoliceCarAI) || v.Info.m_class.m_level>=ItemClass.Level.Level4 || v.m_transferSize>0 || ZombieOwns((ushort)i)) continue;
     float d=(v.GetLastFramePosition()-pos).sqrMagnitude; if(d<best) { chosen=(ushort)i; best=d; }
    }
    if(chosen==0&&stations)chosen=Dispatch(pos,3000f);
    if(chosen==0) break;
    Patrol p=new Patrol { ID=chosen,Prefab=b[chosen].m_infoIndex,Role=c.Cars.Count }; c.Cars.Add(p); patrols[chosen]=p;
    b[chosen].m_flags &= ~(Vehicle.Flags.GoingBack|Vehicle.Flags.WaitingTarget|Vehicle.Flags.Stopped|Vehicle.Flags.Arriving|Vehicle.Flags.Leaving);b[chosen].m_flags |= Vehicle.Flags.Emergency2;
   }
  }
  static bool Route(Patrol p,Vector3 target) {
   ref Vehicle v=ref VehicleManager.instance.m_vehicles.m_buffer[p.ID]; if((v.m_flags & Vehicle.Flags.WaitingPath)!=0) return false;
   object[] args={p.ID,v,v.GetLastFramePosition(),target,true,true,false}; bool ok=(bool)path.Invoke(v.Info.m_vehicleAI,args); v=(Vehicle)args[1]; return ok;
  }
  static bool BlockPoint(Vector3 predicted,out Vector3 position,out Quaternion rotation) {
   float best=90*90; ushort chosen=0; NetManager nm=NetManager.instance;
   int x0=Mathf.Clamp((int)((predicted.x-90)/64+135),0,269),x1=Mathf.Clamp((int)((predicted.x+90)/64+135),0,269),z0=Mathf.Clamp((int)((predicted.z-90)/64+135),0,269),z1=Mathf.Clamp((int)((predicted.z+90)/64+135),0,269);
   for(int z=z0;z<=z1;z++)for(int x=x0;x<=x1;x++){ushort i=nm.m_nodeGrid[z*270+x];int guard=0;while(i!=0&&guard++<32768){ref NetNode n=ref nm.m_nodes.m_buffer[i];ushort current=i;i=n.m_nextGridNode;if((n.m_flags&NetNode.Flags.Created)==0||n.Info==null||n.Info.m_class.m_service!=ItemClass.Service.Road||Math.Abs(n.m_position.y-predicted.y)>4)continue;float d=(n.m_position-predicted).sqrMagnitude;if(d<best){best=d;chosen=current;}}}
   position=predicted; rotation=Quaternion.identity; if(chosen==0) return false;
   ref NetNode node=ref nm.m_nodes.m_buffer[chosen]; position=node.m_position;
   ushort seg=node.GetSegment(0); if(seg!=0) { ref NetSegment s=ref nm.m_segments.m_buffer[seg]; Vector3 dir=s.m_startNode==chosen ? s.m_startDirection : s.m_endDirection; rotation=Quaternion.LookRotation(new Vector3(dir.z,0,-dir.x)); }
   return true;
  }
  public static void Tick(float dt) {
   Clock+=dt;CityDrama.Options.Poll(Clock); RoadDrama.CrashEngine.Now=Clock;ChopperStep(CarPhysics.StepSeconds/16f); /* the air unit flies every simulation frame (PoliceV6.cs) */
   WantedTick();if(Clock<scan) return; scan=Clock+.5f;ImpoundTick();RaceDriver.PolicePit=RaceDriver.PoliceShove=Pit&&!Cautious;
   if(Automatic && chases.Count<MaxPursuits) { Vehicle[] b=VehicleManager.instance.m_vehicles.m_buffer; for(int n=0;n<2048;n++) { int i=scanCursor++; if(scanCursor>=b.Length) scanCursor=1; if(Begin((ushort)i,false)) break; } }
   foreach(Chase c in new List<Chase>(chases)) {
    if(c.Foot==0 && (!Live(c.Suspect,c.Prefab) || c.Citizen!=0&&CitizenManager.instance.m_citizens.m_buffer[c.Citizen].m_vehicle!=c.Suspect)) { Finish(c,false,true); continue; }
    ref Vehicle suspect=ref VehicleManager.instance.m_vehicles.m_buffer[c.Suspect]; Vehicle.Frame f=suspect.GetLastFrameData();
    if(c.Foot!=0){if(!FootLive(c)){Finish(c,false);continue;}CitizenInstance.Frame cf=CitizenManager.instance.m_instances.m_buffer[c.Foot].GetLastFrameData();f.m_position=cf.m_position;f.m_velocity=cf.m_velocity;f.m_rotation=cf.m_rotation;}
    bool wrecked=c.Foot==0&&RoadDrama.CrashEngine.Owns(c.Suspect);float elapsed=Clock-c.Start;
    int heat=Math.Max(c.MinHeat,PursuitRules.Heat(elapsed,c.Hits));if(heat>c.Heat)Note("Car "+c.Suspect+": heat "+heat+(heat>=2&&c.Heat<2?" - roadblocks and spike strips from now on":""));if(heat>c.Heat&&heat>=3)StreetNews.Post(StreetNews.Police,"Pursuit "+StreetNews.Place(c.Suspect)+" escalating: more units and roadblocks deployed. #pursuit",c.Suspect);c.Heat=heat;
    int units=PursuitRules.Units(c.Heat,PatrolLimit);
    if(Clock>=c.RecruitAt){c.RecruitAt=Clock+8;if(c.Cars.Count<units)Recruit(c,units);}
    // Who can see the suspect: within sight distance, same level, nothing in between.
    bool seen=false;int nearby=0,sectors=0,ring=0,ringSides=0; float closest=float.MaxValue;
    foreach(Patrol p in new List<Patrol>(c.Cars)) {
     if(!Live(p.ID,p.Prefab)) { c.Cars.Remove(p); patrols.Remove(p.ID); continue; }
     if(RoadDrama.CrashEngine.Owns(p.ID)){c.Cars.Remove(p);patrols.Remove(p.ID);Note("Unit "+p.ID+" is wrecked: out of the chase of car "+c.Suspect);UnitDown(p.ID); /* v17: a run car's doing? (ChaseRuns.cs) */continue;} // (v11: it stayed on as a unit)
     ref Vehicle cop=ref VehicleManager.instance.m_vehicles.m_buffer[p.ID]; Vector3 copPos=cop.GetLastFramePosition(),delta=copPos-f.m_position;
     if(c.Foot!=0&&delta.sqrMagnitude<40*40){p.OnFoot=true;p.Blocked=true;p.OfficerPosition=Vector3.MoveTowards(p.OfficerPosition==Vector3.zero?copPos:p.OfficerPosition,f.m_position,1.6f);delta=p.OfficerPosition-f.m_position;}
     float d=delta.magnitude; closest=Math.Min(closest,d);
     if(d<18) { nearby++; Vector3 local=Quaternion.Inverse(f.m_rotation)*delta; sectors |= local.z>=0 ? 1 : 2; if(Math.Abs(local.x)>3) sectors |= local.x>0 ? 4 : 8; }
     if(d<PursuitRules.RingReach&&!p.OnFoot) { ring++; Vector3 local=Quaternion.Inverse(f.m_rotation)*delta; ringSides |= local.z>1.5f ? 1 : local.z< -1.5f ? 2 : 0; if(Math.Abs(local.x)>1.2f) ringSides |= local.x>0 ? 4 : 8; } // (v13: units right round it)
     if(!seen&&PursuitRules.InSight(d,delta.y,c.Foot!=0?PursuitRules.FootSight:SightDistance)&&(d<25||ClearLine(p.OnFoot?p.OfficerPosition:copPos,f.m_position)))seen=true;
    }
    if(!seen&&c.Foot==0&&ChopperSees(c,f.m_position,(suspect.m_flags&Vehicle.Flags.Underground)!=0))seen=true; // the helicopter overhead keeps its eyes on it (not in a tunnel)
    if(seen!=c.Seen&&c.Foot==0&&(seen||c.Met||elapsed>=c.Grace)){if(!seen)Note("Lost sight of car "+c.Suspect+": searching (gone after "+PursuitRules.EvadeTime(EvadeSeconds,c.Heat).ToString("0")+" s out of sight)");else Note(!c.Met&&c.Grace>0f?"A unit has eyes on car "+c.Suspect /* (a chase run's car, seen for the first time) */:"Spotted car "+c.Suspect+" again after "+c.Cooldown.ToString("0")+" s");}
    if(seen)c.Met=true;bool told=!seen&&!c.Met&&elapsed<c.Grace;if(seen||told){c.Cooldown=0;c.LastSeen=f.m_position;c.LastSeenVelocity=f.m_velocity;}else c.Cooldown+=.5f;c.Seen=seen;
    if(seen&&c.Foot==0&&!wrecked)JoinNearby(c,f.m_position); // free units close by join in (PoliceV6.cs)
    EngineChase(c,wrecked); // which units the racing engine drives (PoliceDrive.cs)
    // Units drive to where the suspect is (seen) or was last seen, spreading out to search (unseen).
    Vector3 known=seen?f.m_position:c.LastSeen+Vector3.ClampMagnitude(c.LastSeenVelocity*Math.Min(c.Cooldown,8f),120f);Vector3 knownVelocity=seen?f.m_velocity:c.LastSeenVelocity;
    foreach(Patrol p in c.Cars) {
     if(!Live(p.ID,p.Prefab)) continue; ref Vehicle cop=ref VehicleManager.instance.m_vehicles.m_buffer[p.ID];
     if(RaceEngine.Drives(p.ID)){p.Job=EngineJob(p);p.Aim=f.m_position;continue;} // on the racing engine: it finds its own way (PoliceDrive.cs)
     if(wrecked){p.Job=JobWreck;p.Aim=f.m_position;if(!p.OnFoot&&Clock>=p.RouteAt){p.Blocked=false;Route(p,f.m_position);p.RouteAt=Clock+3;}continue;}
     if(Clock>=p.RouteAt && !p.Blocked) {
      Vector3 heading=knownVelocity.sqrMagnitude>.1f?knownVelocity.normalized:f.m_rotation*Vector3.forward;Vector3 target;
      if(!seen)target=known+Quaternion.Euler(0,p.Role*72,0)*Vector3.forward*Math.Min(c.Cooldown*6,90);
      else target=known+heading*(p.Role==0?-2:p.Role==1?8:25)+Vector3.Cross(Vector3.up,heading)*(p.Role==0?-1.2f:p.Role%2==0?-3:3);
      p.Job=seen?(p.Role==0?JobLead:JobChase):JobSearch;
      // Heat 2+: units 3-5 park side by side across the road ahead (PoliceV6.cs); the lead and the second unit keep chasing.
      if(seen&&c.Foot==0&&Blocker(p)&&c.Heat>=2) {
       Vector3 block;Quaternion rot;
       if(!BlockadeSlot(c,p,f.m_position,knownVelocity,out block,out rot)&&!BlockPoint(f.m_position+Vector3.ClampMagnitude(knownVelocity*12,100),out block,out rot))block=Vector3.zero;
       if(block!=Vector3.zero){p.Block=block;p.Rotation=rot;target=block;p.Job=JobToBlock;if((cop.GetLastFramePosition()-block).sqrMagnitude<64){p.Blocked=true;p.Job=JobBlock;if(!c.BlockAnnounced){c.BlockAnnounced=true;Note("Roadblock up across the road ahead of car "+c.Suspect);StreetNews.Post(StreetNews.Police,"Roadblock set up ahead of a fleeing racer "+StreetNews.Place(c.Suspect)+". #pursuit",p.ID);}}}
      }
      p.Aim=target;Route(p,target); p.RouteAt=Clock+3;
     }
     if(p.Blocked && !p.OnFoot && (p.Block-f.m_position).sqrMagnitude>220*220) { p.Blocked=false; p.RouteAt=0; }
    }
    // Spike strip on the route ahead (heat >= SpikeHeat, one at a time, while the suspect is in sight).
    if(Spikes&&!UseChopper&&c.Foot==0&&!wrecked&&!c.Blown&&seen&&c.Heat>=SpikeHeat&&Clock>=c.NextSpike&&!StreetSpikes.HasActive(c)){ // with the helicopter on, it drops the strips
     c.NextSpike=Clock+20;Vector3 at,along;float half;
     if(AheadOnPath(c.Suspect,PursuitRules.SpikeAhead(f.m_velocity.magnitude),out at,out along,out half)){StreetSpikes.Lay(c,at,along,half,Clock);Status="Spike strip laid ahead of car "+c.Suspect;Note("Spike strip laid "+(int)(at-f.m_position).magnitude+" m ahead of car "+c.Suspect);StreetNews.Post(StreetNews.Police,"Spike strip deployed "+StreetNews.Place(c.Suspect)+". #pursuit",c.Suspect);}
    }
    if(c.Foot==0&&!wrecked&&!c.Blown&&StreetSpikes.Crossed(c,c.LastPosition,f.m_position)){c.Blown=true;c.BlownAt=Clock;c.Hits++;SpikeHits++;Status="Car "+c.Suspect+" hit the spike strip: tyres blown.";Note(Status);ActionCamera.Request(c.Suspect,"Spike strip hit",4);StreetNews.Post(StreetNews.Police,"Suspect vehicle hit our spike strip "+StreetNews.Place(c.Suspect)+". Tyres shredded! #pursuit",c.Suspect);}
    c.LastPosition=f.m_position;
    if(c.Blown&&!wrecked&&c.Foot==0&&f.m_velocity.magnitude>2.5f&&SimulationManager.instance.m_randomizer.Int32(100u)<PursuitRules.BlownLoseControl){Spin(c.Suspect,f,SimulationManager.instance.m_randomizer.Int32(2u)==0?-1:1);Note("Car "+c.Suspect+" lost control on its blown tyres");ActionCamera.Request(c.Suspect,"Lost control on blown tyres",4);}
    // Racers keep racing while chased; once their race is over (or for any other suspect) they flee away from the units.
    if(c.Foot==0&&!wrecked&&!Street.IsRacer(c.Suspect)&&Clock>=c.FleeAt){c.FleeAt=Clock+20;Flee(c,f);}
    if(!wrecked)AvoidBlock(c,f); // turns off before a roadblock (PoliceV6.cs)
    // Foot chase, surrender, bailing out.
    if(c.Foot!=0&&closest<2.2f&&nearby>0){Finish(c,true);continue;}
    if(!wrecked&&c.Foot==0&&c.Personality==0&&nearby>=2&&elapsed>8&&f.m_velocity.magnitude<1.5f){Note("Car "+c.Suspect+" pulled over and gave up");Finish(c,true);continue;}
    if(!wrecked&&c.Foot==0&&(c.Personality==1||c.Blown)&&nearby>0&&f.m_velocity.magnitude<.8f&&elapsed>8){if(Bail(c,f.m_position))continue;}
    if(wrecked&&!c.CrashChecked){c.CrashChecked=true;Accidents.Report(c.Suspect,false); /* road crew clears the wreck (Accidents.cs) */if(closest>15&&c.Personality!=0&&SimulationManager.instance.m_randomizer.Int32(100u)<35&&Bail(c,f.m_position)){StreetNews.Post(StreetNews.Police,"Driver crawled out of the wreck and is running "+StreetNews.Place(c.Suspect)+". Officers on foot. #pursuit",c.Suspect);continue;}}
    c.Stopped=f.m_velocity.magnitude<.7f && nearby>=2 ? c.Stopped+.5f : 0;
    int coverage=0; for(int mask=sectors;mask!=0;mask>>=1) coverage+=mask&1;
    if(c.Foot==0&&PursuitRules.Boxed(c.Stopped,nearby,coverage)){Note("Car "+c.Suspect+" boxed in by "+nearby+" units");Finish(c,true);continue;}
    // v13 (user: "if a racer is surrounded by police cars or hasn't moved from their current spot for more than 5 seconds
    // and there's a police car next to them then they are automatically arrested and put in the police car"):
    // surrounded - three units or more right round it on three sides, crawling - for a second; or not 2 m from where it
    // stood for more than 5 s with a unit beside it. The driver goes into the nearest unit (Finish).
    if(c.Foot==0&&!wrecked){int rs=0;for(int mask=ringSides;mask!=0;mask>>=1)rs+=mask&1;
     c.Ringed=PursuitRules.Surrounded(ring,rs,f.m_velocity.magnitude/CarPhysics.StepSeconds)?c.Ringed+.5f:0f;
     if((f.m_position-c.StillAt).sqrMagnitude>PursuitRules.StillReach*PursuitRules.StillReach){c.StillAt=f.m_position;c.Still=0f;}else c.Still+=.5f;
     if(c.Ringed>=PursuitRules.RingSeconds){Note("Car "+c.Suspect+" surrounded by "+ring+" units: arrested");Status="Car "+c.Suspect+" surrounded by police: arrested.";Finish(c,true);continue;}
     if(PursuitRules.StuckBeside(c.Still,closest)){Note("Car "+c.Suspect+" hasn't moved for "+c.Still.ToString("0")+" s with a unit beside it: arrested");Status="Car "+c.Suspect+" stuck beside a police car: arrested.";Finish(c,true);continue;}}
    // After a crash, the first unit to reach the wreck makes the arrest.
    if(wrecked){if(closest<PursuitRules.ArrestReach){c.ArrestWait+=.5f;if(c.ArrestWait>=PursuitRules.ArrestSeconds){Finish(c,true);continue;}}else c.ArrestWait=0;}
    // The chase only ends with an arrest or when the suspect stays out of sight long enough.
    if(PursuitRules.Escaped(c.Cooldown,EvadeSeconds,c.Heat)){Lost(c);Finish(c,false);continue;}
    // PIT manoeuvre: a unit in contact with the rear quarter of a moving suspect spins them out.
    if(Pit&&!Cautious&&c.Foot==0&&!wrecked&&seen&&Clock>c.NextCrash&&f.m_velocity.magnitude>3){foreach(Patrol p in c.Cars)if(Live(p.ID,p.Prefab)&&!p.Blocked&&!p.OnFoot&&!RaceEngine.Drives(p.ID)){ref Vehicle cop=ref bForRam(p.ID);Vector3 d=Quaternion.Inverse(f.m_rotation)*(cop.GetLastFramePosition()-f.m_position);if(Shove(c,p,ref suspect,f))break;if(StreetRules.RamContact(d.x,d.y,d.z,cop.Info.m_generatedInfo.m_size.z,suspect.Info.m_generatedInfo.m_size.z)){c.NextCrash=Clock+8;Spin(c.Suspect,f,d.x>0?-1:1,f.m_velocity.magnitude>9);c.Hits++;Pits++;Note("PIT manoeuvre: unit "+p.ID+" spun car "+c.Suspect);ActionCamera.Request(c.Suspect,"PIT manoeuvre",4);StreetNews.Post(StreetNews.Police,"PIT manoeuvre! Officers spun out a fleeing racer "+StreetNews.Place(c.Suspect)+". #pursuit",c.Suspect);break;}}}
   }
   Count=chases.Count;PublishCrews();StreetSpikes.Publish(chases,Clock);PublishChaseLines();PublishBlockades();PublishViews();
  }
  // (gone: the car left the map - the end of a Race maker race - not an escape, v10)
  static void Finish(Chase c,bool arrest,bool gone=false) {
   bool success=false;
   // a racer made for the race has no driver to arrest: caught, its car is impounded (v10)
   if(arrest&&c.Citizen==0&&c.Foot==0&&Live(c.Suspect,c.Prefab)){success=true;Impound(c.Suspect);}
   // (v13: the nearest unit first - the one beside it takes the driver)
   List<Patrol> byNear=new List<Patrol>(c.Cars);if(c.Foot==0&&Live(c.Suspect,c.Prefab)){Vector3 sp=VehicleManager.instance.m_vehicles.m_buffer[c.Suspect].GetLastFramePosition();byNear.Sort((a,b)=>(VehicleManager.instance.m_vehicles.m_buffer[a.ID].GetLastFramePosition()-sp).sqrMagnitude.CompareTo((VehicleManager.instance.m_vehicles.m_buffer[b.ID].GetLastFramePosition()-sp).sqrMagnitude));}
   if(arrest && c.Citizen!=0 && (c.Foot!=0?FootLive(c):Live(c.Suspect,c.Prefab))) foreach(Patrol p in byNear) if(Live(p.ID,p.Prefab)) {
    ref Vehicle cop=ref VehicleManager.instance.m_vehicles.m_buffer[p.ID]; PoliceCarAI ai=cop.Info.m_vehicleAI as PoliceCarAI;
    if(ai==null || cop.m_transferSize>=ai.m_criminalCapacity) continue;
    CitizenManager cm=CitizenManager.instance; ref Citizen citizen=ref cm.m_citizens.m_buffer[c.Citizen]; citizen.SetVehicle(c.Citizen,p.ID,0);
    if(citizen.m_vehicle!=p.ID) continue;
    citizen.Arrested=true; if(citizen.m_instance!=0) cm.ReleaseCitizenInstance(citizen.m_instance); citizen.CurrentLocation=Citizen.Location.Moving; cop.m_transferSize++; escorts[p.ID]=cop.m_infoIndex; success=true;ActionCamera.Request(p.ID,"Arrest: transport to station",3); break;
   }
   if(success&&c.Citizen!=0&&c.Foot==0&&RaceEngine.Drives(c.Suspect))Impound(c.Suspect); // its driver taken away: the racing engine lets go of the car
   if(success){StreetNews.Post(StreetNews.Police,"Street racer arrested "+(c.Foot!=0?"after a foot chase ":"")+StreetNews.Place(c.Foot==0?c.Suspect:(ushort)0)+". Heat level "+c.Heat+". #busted",c.Foot==0?c.Suspect:(ushort)0);}else if(c.Foot!=0||Live(c.Suspect,c.Prefab))StreetNews.Post(StreetNews.Desk,"A street racer got away from police "+StreetNews.Place(c.Foot==0?c.Suspect:(ushort)0)+". #escaped",0);
   if(success){Arrests++;wanted.Remove(c.Citizen);League.Busted(c.Suspect,c.Citizen);}else if(!gone){Escapes++;if(c.Citizen!=0){int attempts;wanted.TryGetValue(c.Citizen,out attempts);wanted[c.Citizen]=attempts+1;}}
   if(c.Citizen!=0)cooldown[c.Citizen]=Clock+90;CityDrama.PedestrianRoutes.Remove(c.Foot);if(c.Foot!=0&&!success&&FootLive(c)){ref CitizenInstance person=ref CitizenManager.instance.m_instances.m_buffer[c.Foot];person.m_flags&=~CitizenInstance.Flags.Panicking;CitizenManager.instance.ReleaseCitizenInstance(c.Foot);ref Citizen citizen=ref CitizenManager.instance.m_citizens.m_buffer[c.Citizen];citizen.CurrentLocation=Citizen.Location.Home;}
   foreach(Patrol p in c.Cars) Release(p);
   chases.Remove(c);Note(success?"Car "+c.Suspect+" caught"+(c.Citizen==0?": impounded":": driver arrested")+" at heat "+c.Heat:gone?"Car "+c.Suspect+": chase over (the car left the map)":"Car "+c.Suspect+" got away (out of sight "+c.Cooldown.ToString("0")+" s)");if(!success&&c.Foot==0&&c.Citizen!=0)Street.ResumeJourney(c.Suspect);Status=success ? "Criminal arrested and taken to the station." : "Criminal escaped; police lost the pursuit."; Debug.Log("[StreetRacing] "+Status);
  }
  static void Release(Patrol p) { patrols.Remove(p.ID); if(RaceEngine.IsPolice(p.ID))RaceEngine.Release(p.ID); if(!Live(p.ID,p.Prefab)) return; ref Vehicle v=ref VehicleManager.instance.m_vehicles.m_buffer[p.ID]; v.m_flags &= ~(Vehicle.Flags.Stopped|Vehicle.Flags.Emergency2); v.Info.m_vehicleAI.SetTarget(p.ID,ref v,0); }
  public static void Clear() { HandBackCopters(); foreach(Patrol p in new List<Patrol>(patrols.Values)) Release(p); foreach(Chase c in new List<Chase>(chases))if(c.Foot!=0&&FootLive(c)){CityDrama.PedestrianRoutes.Remove(c.Foot);CitizenManager.instance.ReleaseCitizenInstance(c.Foot);CitizenManager.instance.m_citizens.m_buffer[c.Citizen].CurrentLocation=Citizen.Location.Home;}DropChases();StreetSpikes.Clear();ChaseLines=new string[0];CityDrama.SceneVisuals.Published=new CityDrama.SceneView[0]; ClearTest(); Count=0; Status="Pursuits cancelled. Patrols resume ordinary service."; }
  public static bool PoliceStep(PoliceCarAI __instance,ushort vehicleID,ref Vehicle vehicleData,ref Vehicle.Frame frameData,ushort leaderID,ref Vehicle leaderData,int lodPhysics) {
   if(!Active) return true;
   if(RoadDrama.CrashEngine.Owns(vehicleID)) return RoadDrama.CrashEngine.Step(vehicleID,ref vehicleData,ref frameData);
   if(RaceEngine.Drives(vehicleID)&&RaceEngine.Step(vehicleID,ref vehicleData,ref frameData)){vehicleData.m_flags|=Vehicle.Flags.Emergency2;frameData.m_blinkState=10;return false;} // the racing engine drives this unit (PoliceDrive.cs)
   Patrol p; if(!patrols.TryGetValue(vehicleID,out p)) return true;
   vehicleData.m_flags |= Vehicle.Flags.Emergency2;
   if(!p.Blocked){vehicleData.m_blockCounter=0;vehicleData.m_flags&=~(Vehicle.Flags.GoingBack|Vehicle.Flags.WaitingTarget|Vehicle.Flags.Arriving|Vehicle.Flags.Leaving);BasePatrolStep(__instance,vehicleID,ref vehicleData,ref frameData,leaderID,ref leaderData,lodPhysics);if(p.Role==0)foreach(Chase chase in chases)if(chase.Foot==0&&chase.Cars.Contains(p)&&Live(chase.Suspect,chase.Prefab)&&!RoadDrama.CrashEngine.Owns(chase.Suspect)){Vehicle suspect=VehicleManager.instance.m_vehicles.m_buffer[chase.Suspect];Vehicle.Frame sf=suspect.GetLastFrameData();Vector3 delta=sf.m_position-frameData.m_position;if(delta.sqrMagnitude<15*15&&Math.Abs(delta.y)<1.5f&&sf.m_velocity.sqrMagnitude>1&&Vector3.Dot(sf.m_velocity.normalized,frameData.m_rotation*Vector3.forward)>.65f){Vector3 goal=sf.m_position+sf.m_rotation*new Vector3(-1.2f,0,-1.5f);Vector3 move=Vector3.ClampMagnitude(goal-frameData.m_position,.35f);move.y=0;frameData.m_position+=move;frameData.m_velocity+=move*.4f;}break;}return false;}
   if(!p.OnFoot&&p.Block!=Vector3.zero&&(frameData.m_position-p.Block).sqrMagnitude<20f*20f)frameData.m_position=Vector3.MoveTowards(frameData.m_position,p.Block,.35f); // into its blockade slot
   frameData.m_velocity=Vector3.zero; frameData.m_rotation=p.Rotation; frameData.m_blinkState=10; vehicleData.m_flags |= Vehicle.Flags.Stopped; vehicleData.m_blockCounter=0; return false;
  }
  public static bool Destination(ushort vehicleID,ref bool __result) { if(!patrols.ContainsKey(vehicleID)) return true; __result=false; return false; }
  public static void VehicleUnavailable(ushort vehicle){Released(vehicle);foreach(Chase c in chases)c.Cars.RemoveAll(delegate(Patrol p){return p.ID==vehicle;});}
  public static void Released(ushort vehicle) { patrols.Remove(vehicle); escorts.Remove(vehicle); ForgetPoliceStats(vehicle); }
  public static bool Target(ushort vehicleID) { return !patrols.ContainsKey(vehicleID); }
  public static bool Collect(ushort vehicleID) { return !patrols.ContainsKey(vehicleID); }
  public static bool ReturnToStation(ushort vehicleID,ref Vehicle data,ref bool __result) {
   if(patrols.ContainsKey(vehicleID)) { __result=false; return false; }
   ushort prefab; if(escorts.TryGetValue(vehicleID,out prefab)) { if(prefab==data.m_infoIndex && data.m_transferSize>0) { __result=true; return false; } escorts.Remove(vehicleID); }
   return true;
  }
  public static void FrameUpdated(ushort vehicleID,ref Vehicle vehicleData,ref Vehicle.Frame frameData) {
   if(!Active || RoadDrama.CrashEngine.Owns(vehicleID) || RaceEngine.Drives(vehicleID)) return; /* v11: an engine car's contacts are the engine's (this wrecked a racer a unit came within 6 m of) */
   foreach(Chase c in chases) if(c.Suspect==vehicleID && c.Prefab==vehicleData.m_infoIndex) {
    if(c.Foot!=0)return;float factor=c.Personality==0?1.03f:c.Personality==1?1.12f:1.22f; frameData.m_velocity=Vector3.ClampMagnitude(frameData.m_velocity*factor,c.Blown?PursuitRules.BlownCap:Cautious?6:8);
    if(c.Blown){Vector3 side=frameData.m_rotation*Vector3.right;side.y=0;frameData.m_position+=side*(Mathf.Sin((Clock-c.BlownAt)*9f)*.05f);} // shredded tyres: crawl and wobble
    foreach(Patrol p in c.Cars) if(Live(p.ID,p.Prefab)) {
     Vector3 delta=VehicleManager.instance.m_vehicles.m_buffer[p.ID].GetLastFramePosition()-frameData.m_position;
     if(delta.sqrMagnitude<36 && Math.Abs(delta.y)<3 && Vector3.Dot(frameData.m_velocity,delta)>0) { if(!Cautious && frameData.m_velocity.magnitude>3)RoadDrama.CrashEngine.Start(vehicleID,true);else frameData.m_velocity=Vector3.ClampMagnitude(frameData.m_velocity,.5f); }
    }
    break;
   }
  }
 }
}


