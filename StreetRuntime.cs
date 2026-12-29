using System;
using System.IO;
using System.Collections.Generic;
using System.Reflection;
using ICities;
using HarmonyLib;
using UnityEngine;
namespace CitiesStreetRacing {
 public static class StreetRules {
  public static bool Pair(Vector3 separation,Vector3 a,Vector3 b){return separation.sqrMagnitude<120*120&&Math.Abs(separation.y)<2&&a.sqrMagnitude>1&&b.sqrMagnitude>1&&Vector3.Dot(a.normalized,b.normalized)>.7f;}
  public static bool RamContact(float x,float y,float z,float policeLength,float carLength){return Math.Abs(y)<1.5f&&Math.Abs(x)<1.9f&&Math.Abs(z)<(policeLength+carLength)*.45f;}
  public static float Interval(float rate,float u){return rate<=0?float.PositiveInfinity:(float)(-Math.Log(Math.Max(.00001,Math.Min(.99999,u)))*60/rate);}
 }
 // A street race of 2-4 cars that started within 120 m of each other, same direction, same road level.
 sealed class Racer {internal ushort Car,Prefab;internal uint Citizen;internal float Distance;internal Vector3 Last;internal int Next,Place;
  // v6: who (league key and name), laps and times (s), the race's numbers, places at the start and now, overtakes, how it ended
  internal uint Key;internal string Name="",Status="";internal float LapStart,BestLap,LastLap,Time=-1f,Top,Trap,Drift,Hit;internal int LapsDone,Overtakes,StartPlace,LivePlace;internal bool Jump,Punctured,Eliminated;
  // v7: a time attack's start delay (s, taken off its time), the longest jump (s), health at the end (-1 unknown), team
  // (0 none), the car's index, the character, lap times and the place after each lap (the lap chart)
  internal bool Hunted;internal float TryAt;internal float Offset,Air,Hp=-1f;internal int Team,PI;internal Persona Persona;internal readonly List<float> LapTimes=new List<float>();internal readonly List<int> LapPlaces=new List<int>();}
 // v7 formats: Outrun (the leader wins 250 m clear), Team (two crews, points for every place), Drift (ranked by drift
 // points), TimeAttack (one at a time, fastest time wins), Cannonball (across town and on again), Challenge (for a
 // Blacklist spot), Stoplight (two cars from the lights)
 public enum HeatFormat {Race,Duel,PinkSlip,Elimination,Drag,Outrun,Team,Drift,TimeAttack,Cannonball,Challenge,Stoplight,Rally,Chase,Handicap,Joker}
 // Track/Seq: a race on a player-made route (TrackRaces.cs); Seq is also set for ordinary meet heats (the finish only).
 sealed class Sprint {internal readonly List<Racer> Cars=new List<Racer>();internal float Start,DetectAt,ReportAt,WinnerAt;internal Vector3 Goal;internal bool Chased,Meet,Track,NoPolice;internal int ChaseHeat,ChaseUnits;internal int TrackId;internal List<Vector3> Seq;internal int MeetId,Laps=1,Finishers;internal string Name="";internal RaceCourse Course;
  internal readonly List<Racer> Gone=new List<Racer>();internal HeatFormat Format;internal float BestLap,WinnerTime,Furthest,MovedAt;internal ushort WinnerCar;internal int Eliminated,StartCount;internal double StartTime;internal float LastNews;
  internal RunState Run; // v17: a police chase run's own state - its ways out and who is on which (ChaseRuns.cs)
  internal PathUnit.Position Tail; /* v16: a chase run's way out ends in this lane */internal ushort Undercover;internal bool Rolling;internal string[] Teams;} // v7: an undercover cop on the grid, a rolling start, the two teams
 public static partial class Street {
  public static bool Active;public static volatile float Frequency=.5f,DetectionRadius=80;public static volatile int MaxRaces=3,ReportChance=60;public static volatile bool Automatic=true;
  public static volatile string Status="Waiting for eligible cars travelling in the same direction.";public static volatile int Count,Finished,Detected,Reports;
  static readonly Few<Func<ushort,bool>> owners=new Few<Func<ushort,bool>>();static bool ownersReady;
  static readonly List<Sprint> races=new List<Sprint>();internal static bool MeetRuns(int meet){if(meet!=0)foreach(Sprint r in races)if(r.MeetId==meet)return true;return false;}static readonly Dictionary<uint,float> cooldown=new Dictionary<uint,float>();static float clock,nextRace,nextTick;static int cursor=1;
  static readonly string file=CitiesStreetRacing.Plat.Data("StreetRacing.settings");
  // A car is racing while it has racer stats (set when it joins a race, cleared when it leaves).
  public static bool IsRacer(ushort id){return Active&&Stats[id]!=null;}
  static readonly bool[] reserved=new bool[65536]; // meet-up cars (driving to, parked at or lined up at a meet)
  internal static void Reserve(ushort id,bool on){reserved[id]=on;}internal static bool IsReserved(ushort id){return reserved[id];}
  // Generated racers (test races): cars made for the race, with no driver, named "Racer 1" ...; removed afterwards.
  static readonly bool[] generated=new bool[65536];
  public static bool IsGenerated(ushort id){return generated[id];}
  internal static ushort SpawnRacer(VehicleInfo info,Vector3 at,Quaternion rot,string name){VehicleManager vm=VehicleManager.instance;ushort id;
   if(info==null||!vm.CreateVehicle(out id,ref SimulationManager.instance.m_randomizer,info,at,TransferManager.TransferReason.None,false,false))return 0;
   ref Vehicle v=ref vm.m_vehicles.m_buffer[id];Vehicle.Frame f=new Vehicle.Frame(at,rot);v.m_frame0=v.m_frame1=v.m_frame2=v.m_frame3=f;Vector4 t=new Vector4(at.x,at.y,at.z,0f);v.m_targetPos0=v.m_targetPos1=v.m_targetPos2=v.m_targetPos3=t;
   v.Spawn(id);generated[id]=true;v.m_flags|=Vehicle.Flags.CustomName;InstanceID iid=InstanceID.Empty;iid.Vehicle=id;InstanceManager.instance.SetName(iid,name);return id;}
  internal static void Despawn(ushort id){if(!generated[id])return;generated[id]=false;RaceEngine.Release(id);ref Vehicle v=ref VehicleManager.instance.m_vehicles.m_buffer[id];if((v.m_flags&Vehicle.Flags.Created)==0)return;
   InstanceID iid=InstanceID.Empty;iid.Vehicle=id;InstanceManager.instance.SetName(iid,null);v.m_flags&=~Vehicle.Flags.CustomName;VehicleManager.instance.ReleaseVehicle(id);}
  // Racer stats for a car (its class from the car picker, rolled), as a street racer gets at the start.
  internal static RacerStats RollStats(string model){RacerStats s=Garage.Roll(model,ref SimulationManager.instance.m_randomizer);s.Nitro=NfsRules.Charges(s.Class);s.RaceStart=clock;s.LaunchUntil=clock+NfsRules.LaunchSeconds;s.LastYaw=float.NaN;return s;}
  static void Join(Racer c){League.Enter(c.Car,c.Citizen);c.Key=League.KeyOf(c.Car,c.Citizen);c.Name=League.NameOf(c.Car);Wear(c);RacerStats s=Garage.Roll(VehicleManager.instance.m_vehicles.m_buffer[c.Car].Info.name,ref SimulationManager.instance.m_randomizer);s.Nitro=NfsRules.Charges(s.Class);s.RaceStart=clock;s.LaunchUntil=clock+NfsRules.LaunchSeconds;s.LastYaw=float.NaN;Stats[c.Car]=s;}
  static void Leave(Racer c){Capture(c);RaceEngine.Release(c.Car);Stats[c.Car]=null;FxSlip[c.Car]=0;FxNitro[c.Car]=false;FxSmoke[c.Car]=false;FxDirt[c.Car]=false;FxDamage[c.Car]=0f;FxBrake[c.Car]=0f;PaintOn[c.Car]=false;}
  public static void Install(Harmony h){InstallDriving(h);Rules(h);Loading.Part("dents",delegate{Crumple.Install(h);});Loading.Part("wraps",delegate{CarSkin.Install(h);});Loading.Part("names and paint",delegate{Looks(h);});}
  static void Looks(Harmony h){
   h.Patch(typeof(PassengerCarAI).GetMethod("GetLocalizedStatus",new Type[]{typeof(ushort),typeof(Vehicle).MakeByRefType(),typeof(InstanceID).MakeByRefType()}),postfix:new HarmonyMethod(typeof(Street).GetMethod("RacerStatus")));
   h.Patch(typeof(PoliceCarAI).GetMethod("GetLocalizedStatus",new Type[]{typeof(ushort),typeof(Vehicle).MakeByRefType(),typeof(InstanceID).MakeByRefType()}),postfix:new HarmonyMethod(typeof(Street).GetMethod("PoliceStatus")));
   h.Patch(typeof(PassengerCarAI).GetMethod("GetColor",new Type[]{typeof(ushort),typeof(Vehicle).MakeByRefType(),typeof(InfoManager.InfoMode),typeof(InfoManager.SubInfoMode)}),postfix:new HarmonyMethod(typeof(Street).GetMethod("PaintColor")));} // signature paint
  // What racing itself needs: how fast they go, and that a car on its way to a meet doesn't arrive and park like any other.
  static void Rules(Harmony h){
   h.Patch(typeof(PoliceCarAI).GetMethod("CalculateTargetSpeed",BindingFlags.NonPublic|BindingFlags.Instance,null,new Type[]{typeof(ushort),typeof(Vehicle).MakeByRefType(),typeof(float),typeof(float)},null),postfix:new HarmonyMethod(typeof(Street).GetMethod("PoliceSpeed")));h.Patch(typeof(PassengerCarAI).GetMethod("ArriveAtDestination"),prefix:new HarmonyMethod(typeof(Street).GetMethod("Arrival")));h.Patch(typeof(PassengerCarAI).GetMethod("ParkVehicle",BindingFlags.NonPublic|BindingFlags.Instance),prefix:new HarmonyMethod(typeof(Street).GetMethod("Parking")));h.Patch(typeof(PassengerCarAI).GetMethod("CalculateTargetSpeed",BindingFlags.NonPublic|BindingFlags.Instance,null,new Type[]{typeof(ushort),typeof(Vehicle).MakeByRefType(),typeof(float),typeof(float)},null),postfix:new HarmonyMethod(typeof(Street).GetMethod("Speed")));}
  // The info panel's status line (v9; user: "remove the "Confused" for the racers and the police and change to either
  // "Racing" for racers and "In pursuit" for police when they are chasing a racer"): the game says Confused for a car
  // with no path of its own, which is every car the racing engine drives.
  public static void RacerStatus(ushort vehicleID,ref string __result){if(!Active)return;
   if(IsRacer(vehicleID)||RaceEngine.Drives(vehicleID))__result=Pursuits.IsSuspect(vehicleID)?"Racing from the police":"Racing";else if(Pursuits.IsSuspect(vehicleID))__result="Fleeing the police";
   else if(reserved[vehicleID])__result=Meetups.IsMeetCar(vehicleID)?"At a race meet":"Heading to a race meet";}
  public static void PoliceStatus(ushort vehicleID,ref string __result){if(!Active)return;if(Pursuits.Chasing(vehicleID)||Pursuits.PatrolOwned(vehicleID))__result="In pursuit";}
  public static bool Arrival(ushort vehicleID,ref bool __result){if(IsRacer(vehicleID)||reserved[vehicleID]||Pursuits.IsSuspect(vehicleID)){__result=false;return false;}return true;}
  public static bool Parking(ushort vehicleID,ref byte segmentOffset,ref bool __result){if(IsRacer(vehicleID)||reserved[vehicleID]||Pursuits.IsSuspect(vehicleID)){segmentOffset=0;__result=false;return false;}return true;}
  static readonly MethodInfo route=typeof(CarAI).GetMethod("StartPathFind",BindingFlags.NonPublic|BindingFlags.Instance,null,new Type[]{typeof(ushort),typeof(Vehicle).MakeByRefType(),typeof(Vector3),typeof(Vector3),typeof(bool),typeof(bool),typeof(bool)},null);
  static readonly MethodInfo journey=typeof(PassengerCarAI).GetMethod("StartPathFind",BindingFlags.NonPublic|BindingFlags.Instance,null,new Type[]{typeof(ushort),typeof(Vehicle).MakeByRefType()},null);
  internal static float Now{get{return clock;}}
  // A path from a given point (the racing engine asks for the next leg from the checkpoint it is heading to).
  // startBoth=false: the path must start in the lane direction nearest `from` (the way the car is already going).
  internal static bool RouteFrom(ushort id,Vector3 from,Vector3 goal,bool startBoth=true){try{ref Vehicle v=ref VehicleManager.instance.m_vehicles.m_buffer[id];object[] args={id,v,from,goal,startBoth,true,false};bool ok=(bool)route.Invoke(v.Info.m_vehicleAI,args);v=(Vehicle)args[1];return ok;}catch(Exception){return false;}}
  static bool Route(ushort id,Vector3 goal){ref Vehicle v=ref VehicleManager.instance.m_vehicles.m_buffer[id];object[] args={id,v,v.GetLastFramePosition(),goal,true,true,false};bool ok=(bool)route.Invoke(v.Info.m_vehicleAI,args);v=(Vehicle)args[1];return ok;}
  internal static void ResumeJourney(ushort id){if(id==0||RoadDrama.CrashEngine.Owns(id)||Pursuits.IsSuspect(id))return;ref Vehicle v=ref VehicleManager.instance.m_vehicles.m_buffer[id];if(v.Info==null||!(v.Info.m_vehicleAI is PassengerCarAI)||(v.m_flags&Vehicle.Flags.Created)==0)return;v.m_flags&=~(Vehicle.Flags.Stopped|Vehicle.Flags.Arriving|Vehicle.Flags.Parking);if(RoadClosure.Any)v.m_flags2|=Vehicle.Flags2.EventRoadPass; /* (v24: off the closed roads) */v.m_targetPos3=v.GetLastFramePosition();object[] args={id,v};journey.Invoke(v.Info.m_vehicleAI,args);v=(Vehicle)args[1];}
  static bool FinishPoint(Vector3 start,Vector3 heading,out Vector3 point){Vector3 predicted=start+heading.normalized*650;float best=220*220;point=Vector3.zero;NetManager nm=NetManager.instance;int x0=Mathf.Clamp((int)((predicted.x-220)/64+135),0,269),x1=Mathf.Clamp((int)((predicted.x+220)/64+135),0,269),z0=Mathf.Clamp((int)((predicted.z-220)/64+135),0,269),z1=Mathf.Clamp((int)((predicted.z+220)/64+135),0,269);for(int z=z0;z<=z1;z++)for(int x=x0;x<=x1;x++){ushort id=nm.m_nodeGrid[z*270+x];int guard=0;while(id!=0&&guard++<32768){NetNode n=nm.m_nodes.m_buffer[id];id=n.m_nextGridNode;if((n.m_flags&NetNode.Flags.Created)==0||n.Info==null||n.Info.m_class.m_service!=ItemClass.Service.Road||Math.Abs(n.m_position.y-start.y)>4)continue;float dist=(n.m_position-predicted).sqrMagnitude;if(dist<best){best=dist;point=n.m_position;}}}return point!=Vector3.zero;}
  // Units in a pursuit drive like racers (their own top speed and cornering, PoliceV6.cs).
  public static void PoliceSpeed(ushort vehicleID,float curve,ref float __result){if(!Active)return;if(Pursuits.Chasing(vehicleID)){__result=Math.Max(__result,RacerRules.Target(Pursuits.PoliceStats(vehicleID),curve));return;}if(Pursuits.PatrolOwned(vehicleID))__result=Math.Min(9,__result*(curve>.08f?1.05f:1.5f));}
  // Racers ignore speed limits and drive at their own stats; other pursuit suspects just speed.
  public static void Speed(ushort vehicleID,float curve,ref float __result){if(!Active)return;RacerStats s=Stats[vehicleID];if(s!=null){__result=RacerRules.Target(s,curve)*NfsRules.SpeedFactor(s.NitroUntil>clock,s.Draft);return;}if(Pursuits.IsSuspect(vehicleID))__result=Math.Min(8,__result*(curve>.08f?1.12f:1.55f));}
  // Settings file: version 1 fields, then (older files may stop early) camera, report chance, sight, evade, spikes, PIT, chirps.
  public static void Read(){try{if(!File.Exists(file))return;using(BinaryReader r=new BinaryReader(File.OpenRead(file))){if(r.ReadInt32()!=1)return;Frequency=CityDrama.Rules.Clamp(r.ReadSingle(),0,10,.5f);DetectionRadius=CityDrama.Rules.Clamp(r.ReadSingle(),20,250,80);MaxRaces=Math.Max(1,Math.Min(6,r.ReadInt32()));Automatic=r.ReadBoolean();
   if(More(r))r.ReadBoolean(); /* old auto-camera setting: the camera now only follows on "Follow race" */if(More(r))ReportChance=Math.Max(0,Math.Min(100,r.ReadInt32()));if(More(r))Pursuits.SightDistance=CityDrama.Rules.Clamp(r.ReadSingle(),40,400,PursuitRules.DefaultSight);if(More(r))Pursuits.EvadeSeconds=CityDrama.Rules.Clamp(r.ReadSingle(),5,60,PursuitRules.DefaultEvade);
   if(More(r))Pursuits.Spikes=r.ReadBoolean();if(More(r))Pursuits.Pit=r.ReadBoolean();if(More(r))StreetNews.Enabled=r.ReadBoolean();if(More(r))SelfCrash=CityDrama.Rules.Clamp(r.ReadSingle(),0,30,2);if(More(r))Meetups.PerTenMinutes=CityDrama.Rules.Clamp(r.ReadSingle(),0,10,1);if(More(r))StrictRoute=r.ReadBoolean();if(More(r))RaceEngine.Enabled=r.ReadBoolean();if(More(r)){r.ReadSingle();RaceDriver.MistakeLevel=1f;} /* (v13: no mistakes slider - each racer's car and driver decide) */if(More(r))RaceDriver.NitroEnabled=r.ReadBoolean();
    if(More(r))RaceDriver.DamageLevel=CityDrama.Rules.Clamp(r.ReadSingle(),0,2,1);if(More(r))RaceEngine.CatchUp=CityDrama.Rules.Clamp(r.ReadSingle(),0,3,1);if(More(r))League.Formats=r.ReadBoolean();if(More(r))RoutePlanner.Shortest=r.ReadBoolean();if(More(r))RaceCourse.Discipline=CityDrama.Rules.Clamp(r.ReadSingle(),0,1,.35f);
    if(More(r))League.Betting=r.ReadBoolean();if(More(r))League.Fines=r.ReadBoolean();if(More(r))RaceFx.Underglow=r.ReadBoolean();if(More(r))RaceFx.Skids=r.ReadBoolean();if(More(r))RaceShow.Hud=r.ReadBoolean();if(More(r))RaceShow.Ticker=r.ReadBoolean();if(More(r))RaceShow.ShowResults=r.ReadBoolean();if(More(r))RaceShow.Director=r.ReadBoolean();
    // v7
    if(More(r))StoplightRate=CityDrama.Rules.Clamp(r.ReadSingle(),0,10,1);if(More(r))Undercover=r.ReadBoolean();if(More(r))RaceEngine.Noise=r.ReadBoolean();if(More(r))RaceEngine.RoadWear=r.ReadBoolean();if(More(r))RaceEngine.SpeedCameras=r.ReadBoolean();
    if(More(r))Meetups.Lookouts=r.ReadBoolean();if(More(r))Meetups.Tourism=r.ReadBoolean();if(More(r))Meetups.Burnouts=r.ReadBoolean();if(More(r))SignaturePaint=r.ReadBoolean();if(More(r))RaceFx.ColorSmoke=r.ReadBoolean();if(More(r))RaceFx.Trails=r.ReadBoolean();if(More(r))RaceShow.PopupsOn=r.ReadBoolean();if(More(r))RaceShow.Markers=r.ReadBoolean();if(More(r))RaceDriver.HandbrakeTurns=r.ReadBoolean();
    // v8
    if(More(r))RaceShow.CountdownOn=r.ReadBoolean();if(More(r))MeetupVisuals.StartLights=r.ReadBoolean();if(More(r))MeetupVisuals.FinishArch=r.ReadBoolean();if(More(r))RaceFx.Celebrate=r.ReadBoolean();
    if(More(r))RaceDriver.Reckless=CityDrama.Rules.Clamp(r.ReadSingle(),0,2,1.5f);if(More(r))CarSetup.TopScale=CityDrama.Rules.Clamp(r.ReadSingle(),.8f,2f,1.25f);
    // v9
    if(More(r))Meetups.FillRandom=r.ReadBoolean();if(More(r))RaceEditor.Arrows=Mathf.Clamp(r.ReadInt32(),0,2);if(More(r))RaceDriver.Freedom=CityDrama.Rules.Clamp(r.ReadSingle(),0,2,1f);if(More(r))CarPhysics.Hills=CityDrama.Rules.Clamp(r.ReadSingle(),0,2,1f);if(More(r))RacerKits.On=r.ReadBoolean();if(More(r))RacerKits.Chance=Mathf.Clamp(r.ReadInt32(),0,100);if(More(r))r.ReadBoolean(); /* v9: photo cars race (the picture loader, removed in v12) */
    // v11
    if(More(r))ReportMode=Mathf.Clamp(r.ReadInt32(),0,1);if(More(r))Pursuits.EngineUnits=r.ReadBoolean();
    // v12
    if(More(r))MeetCrowd.RealPeople=r.ReadBoolean();if(More(r))MeetCrowd.PeopleNeeded=Mathf.Clamp(r.ReadInt32(),5,60);if(More(r))Meetups.QuietRoutes=r.ReadBoolean();
    if(More(r))RaceWay.Engine=r.ReadBoolean();if(More(r))RaceWay.Surface=Mathf.Clamp(r.ReadInt32(),0,2);if(More(r))RaceWay.ClassFor=Mathf.Clamp(r.ReadInt32(),-1,RaceClasses.All.Length-1);if(More(r))RaceBranches.Enabled=r.ReadBoolean();if(More(r))RaceEditor.FormatIllegal=Mathf.Clamp(r.ReadInt32(),0,RaceEditor.IllegalFormats.Length-1);if(More(r))RaceEditor.FormatLegal=Mathf.Clamp(r.ReadInt32(),0,RaceEditor.LegalFormats.Length-1);if(More(r))RaceEditor.Rolling=r.ReadBoolean();if(More(r))RaceWayPanel.MakerLaps=Mathf.Clamp(r.ReadInt32(),1,10);if(More(r))Pursuits.TurnBacks=r.ReadBoolean(); /* v13 */if(More(r))TrackMemory.Learning=r.ReadBoolean();if(More(r))RaceDriver.DriftPredict=r.ReadBoolean();if(More(r))CarPhysics.Real14=r.ReadBoolean();if(More(r))CarPhysics.Wind=CityDrama.Rules.Clamp(r.ReadSingle(),0,12,3f);if(More(r))RaceMind.On=r.ReadBoolean();if(More(r))RaceMind.FreeWill=CityDrama.Rules.Clamp(r.ReadSingle(),0,1,.35f); /* v14 */if(More(r))Crumple.On=r.ReadBoolean();if(More(r))Crumple.Strength=CityDrama.Rules.Clamp(r.ReadSingle(),.25f,2f,1f);if(More(r))ChaseRate=CityDrama.Rules.Clamp(r.ReadSingle(),0,10,1f);if(More(r))ChaseHeat=Mathf.Clamp(r.ReadInt32(),1,5); /* v16 */if(More(r))Crumple.Mechanics=r.ReadBoolean(); /* v17 dents */if(More(r))ChaseSplit=r.ReadBoolean(); /* v17 chase */
    if(More(r))RaceEngine.TrafficOn=r.ReadBoolean();if(More(r))RaceCourse.SmoothRoads=RaceCourse.RoadRealism=r.ReadBoolean();if(More(r))CarContact.Real15=r.ReadBoolean();if(More(r))RaceEngine.Damage15=r.ReadBoolean();if(More(r))RaceDriver.Touches15=r.ReadBoolean();if(More(r))RoadCollision.On=r.ReadBoolean();if(More(r))Pursuits.PatrolLimit=Mathf.Clamp(r.ReadInt32(),2,4);if(More(r))Pursuits.UseChopper=r.ReadBoolean();if(More(r))RaceEditor.Read(r); /* v20 */if(More(r))ShortcutWork.Read(r); /* v22 */if(More(r))TrackDays.Read(r);if(More(r))ProTrack.Read(r); /* v28 */}}catch(Exception ex){Debug.LogWarning("[StreetRacing] Settings: "+ex.Message);}}
  static bool More(BinaryReader r){return r.BaseStream.Position<r.BaseStream.Length;}
  public static void Save(){try{SafeFile.Binary(file,w=>{w.Write(1);w.Write(Frequency);w.Write(DetectionRadius);w.Write(MaxRaces);w.Write(Automatic);w.Write(false);w.Write(ReportChance);w.Write(Pursuits.SightDistance);w.Write(Pursuits.EvadeSeconds);w.Write(Pursuits.Spikes);w.Write(Pursuits.Pit);w.Write(StreetNews.Enabled);w.Write(SelfCrash);w.Write(Meetups.PerTenMinutes);w.Write(StrictRoute);w.Write(RaceEngine.Enabled);w.Write(RaceDriver.MistakeLevel);w.Write(RaceDriver.NitroEnabled);
   w.Write(RaceDriver.DamageLevel);w.Write(RaceEngine.CatchUp);w.Write(League.Formats);w.Write(RoutePlanner.Shortest);w.Write(RaceCourse.Discipline);w.Write(League.Betting);w.Write(League.Fines);w.Write(RaceFx.Underglow);w.Write(RaceFx.Skids);w.Write(RaceShow.Hud);w.Write(RaceShow.Ticker);w.Write(RaceShow.ShowResults);w.Write(RaceShow.Director);
   w.Write(StoplightRate);w.Write(Undercover);w.Write(RaceEngine.Noise);w.Write(RaceEngine.RoadWear);w.Write(RaceEngine.SpeedCameras);w.Write(Meetups.Lookouts);w.Write(Meetups.Tourism);w.Write(Meetups.Burnouts);w.Write(SignaturePaint);w.Write(RaceFx.ColorSmoke);w.Write(RaceFx.Trails);w.Write(RaceShow.PopupsOn);w.Write(RaceShow.Markers);w.Write(RaceDriver.HandbrakeTurns);
   w.Write(RaceShow.CountdownOn);w.Write(MeetupVisuals.StartLights);w.Write(MeetupVisuals.FinishArch);w.Write(RaceFx.Celebrate);w.Write(RaceDriver.Reckless);w.Write(CarSetup.TopScale);w.Write(Meetups.FillRandom);w.Write(RaceEditor.Arrows);w.Write(RaceDriver.Freedom);w.Write(CarPhysics.Hills);w.Write(RacerKits.On);w.Write(RacerKits.Chance);w.Write(false); /* (was: photo cars race - the picture loader, removed in v12) */w.Write(ReportMode);w.Write(Pursuits.EngineUnits);w.Write(MeetCrowd.RealPeople);w.Write(MeetCrowd.PeopleNeeded);w.Write(Meetups.QuietRoutes);w.Write(RaceWay.Engine);w.Write(RaceWay.Surface);w.Write(RaceWay.ClassFor);w.Write(RaceBranches.Enabled);w.Write(RaceEditor.FormatIllegal);w.Write(RaceEditor.FormatLegal);w.Write(RaceEditor.Rolling);w.Write(RaceWayPanel.MakerLaps);w.Write(Pursuits.TurnBacks);w.Write(TrackMemory.Learning);w.Write(RaceDriver.DriftPredict);w.Write(CarPhysics.Real14);w.Write(CarPhysics.Wind);w.Write(RaceMind.On);w.Write(RaceMind.FreeWill);w.Write(Crumple.On);w.Write(Crumple.Strength);w.Write(ChaseRate);w.Write(ChaseHeat);w.Write(Crumple.Mechanics);w.Write(ChaseSplit);
   /* v20: switches that used to go back to on with every city */ w.Write(RaceEngine.TrafficOn);w.Write(RaceCourse.RoadRealism);w.Write(CarContact.Real15);w.Write(RaceEngine.Damage15);w.Write(RaceDriver.Touches15);w.Write(RoadCollision.On);w.Write(Pursuits.PatrolLimit);w.Write(Pursuits.UseChopper);RaceEditor.Write(w);ShortcutWork.Write(w);TrackDays.Write(w);ProTrack.Write(w);});}catch(Exception ex){Debug.LogWarning("[StreetRacing] Settings save: "+ex.Message);}}
  internal static bool DriverLive(ushort id,ushort prefab,uint citizen){return Live(id,prefab,citizen);}
  static bool Live(ushort id,ushort prefab,uint citizen){if(id==0)return false;ref Vehicle v=ref VehicleManager.instance.m_vehicles.m_buffer[id];
   if(generated[id])return v.Info!=null&&v.m_infoIndex==prefab&&(v.m_flags&(Vehicle.Flags.Created|Vehicle.Flags.Spawned))==(Vehicle.Flags.Created|Vehicle.Flags.Spawned);return v.Info!=null&&v.m_infoIndex==prefab&&(v.m_flags&(Vehicle.Flags.Created|Vehicle.Flags.Spawned))==(Vehicle.Flags.Created|Vehicle.Flags.Spawned)&&citizen>0&&CitizenManager.instance.m_citizens.m_buffer[citizen].m_vehicle==id&&!CitizenManager.instance.m_citizens.m_buffer[citizen].Dead&&!CitizenManager.instance.m_citizens.m_buffer[citizen].Arrested;}
  static uint Eligible(ushort id){return Eligible(id,false);}
  // anyCar: every passenger car counts (test races with random cars), not only the models picked in the car picker.
  static uint Eligible(ushort id,bool anyCar){ref Vehicle v=ref VehicleManager.instance.m_vehicles.m_buffer[id];if(!(anyCar?Assets.Model(v.Info):Assets.Eligible(v.Info))||(v.m_flags&(Vehicle.Flags.Created|Vehicle.Flags.Spawned|Vehicle.Flags.Stopped))!=(Vehicle.Flags.Created|Vehicle.Flags.Spawned)||v.GetLastFrameVelocity().sqrMagnitude<1||IsRacer(id)||Pursuits.IsSuspect(id)||RoadDrama.CrashEngine.Owns(id)||reserved[id]||Reserved(id)||PlayerLife.IsHomeCar(id))return 0;uint c=v.Info.m_vehicleAI.GetOwnerID(id,ref v).Citizen;if(c==0||CitizenManager.instance.m_citizens.m_buffer[c].Dead||CitizenManager.instance.m_citizens.m_buffer[c].Arrested)return 0;float until;if(cooldown.TryGetValue(c,out until)&&until>clock)return 0;return c;}
  static bool Reserved(ushort id){if(!ownersReady){ownersReady=true;foreach(Assembly a in AppDomain.CurrentDomain.GetAssemblies()){string name=a.GetName().Name;if(name==typeof(Street).Assembly.GetName().Name)continue;Type t=name=="CrimeLab"?a.GetType("CitiesCrimeLab.Pursuits"):name=="ZombieLab"?a.GetType("CitiesZombieLab.PoliceBridge"):name=="RaceLab"?a.GetType("CitiesRaceLab.Incidents"):name=="TrafficIncidents"?a.GetType("CitiesTrafficIncidents.Incidents"):null;if(t!=null){MethodInfo m=t.GetMethod("Owns");if(m!=null)owners.Add((Func<ushort,bool>)Delegate.CreateDelegate(typeof(Func<ushort,bool>),m));}}}foreach(Func<ushort,bool> owns in owners)if(owns(id))return true;return CitiesRaceLab.Incidents.OwnsLeases(id);}
  static IEnumerable<ushort> Nearby(Vector3 p,float radius){VehicleManager vm=VehicleManager.instance;int x0=Mathf.Clamp((int)((p.x-radius)/32+270),0,539),x1=Mathf.Clamp((int)((p.x+radius)/32+270),0,539),z0=Mathf.Clamp((int)((p.z-radius)/32+270),0,539),z1=Mathf.Clamp((int)((p.z+radius)/32+270),0,539);int visited=0;for(int z=z0;z<=z1;z++)for(int x=x0;x<=x1;x++){ushort id=vm.m_vehicleGrid[z*540+x];int guard=0;while(id!=0&&guard++<65536&&visited++<4096){ushort current=id;id=vm.m_vehicles.m_buffer[id].m_nextGridVehicle;yield return current;}}}

  // Start a race with the seed car and the chosen others: one shared finish ~650 m ahead; a car whose route fails drops out.
  static bool Begin(List<ushort> group){
   if(group.Count<2)return false;ushort lead=group[0];ref Vehicle va=ref VehicleManager.instance.m_vehicles.m_buffer[lead];Vector3 goal;if(!FinishPoint(va.GetLastFramePosition(),va.GetLastFrameVelocity(),out goal))return false;
   Sprint s=new Sprint{Goal=goal,Start=clock};
   foreach(ushort id in group){uint c=Eligible(id);if(c==0)continue;ref Vehicle v=ref VehicleManager.instance.m_vehicles.m_buffer[id];if(!Route(id,goal))continue;s.Cars.Add(new Racer{Car=id,Prefab=v.m_infoIndex,Citizen=c,Last=v.GetLastFramePosition()});}
   if(s.Cars.Count<2){foreach(Racer r in s.Cars)ResumeJourney(r.Car);return false;}
   int roll=SimulationManager.instance.m_randomizer.Int32(100u);s.ReportAt=RaceRules.Reported(roll,CallChance(s))?clock+RaceRules.ReportDelay(SimulationManager.instance.m_randomizer.Int32(100u)):float.PositiveInfinity;
   foreach(Racer r in s.Cars)Join(r);races.Add(s);Count=races.Count;
   Status="Illegal street race: "+s.Cars.Count+" cars. Nearby police or witnesses can report it.";
   StreetNews.Post(StreetNews.Witness,s.Cars.Count+" cars are drag racing "+StreetNews.Place(s.Cars[0].Car)+"! Engines screaming, someone is going to get hurt. #streetracing",s.Cars[0].Car);
   return true;
  }
  // Seed: an eligible moving car (by its asset chance); others: eligible cars within 120 m, same direction and level.
  static bool FindGroup(bool demo,bool run=false){Vehicle[] buffer=VehicleManager.instance.m_vehicles.m_buffer;Vector3 center=SimulationManager.instance.m_simulationView.m_position;int budget=demo?Math.Min(buffer.Length-1,8192):1024;
   for(int i=0;i<budget;i++){ushort id=(ushort)cursor++;if(cursor>=buffer.Length)cursor=1;uint c=Eligible(id);if(c==0)continue;ref Vehicle v=ref buffer[id];if(demo&&(v.GetLastFramePosition()-center).sqrMagnitude>600*600)continue;int chance=Assets.Chance(v.Info.name);if(chance==0||(!demo&&SimulationManager.instance.m_randomizer.Int32(100u)>=chance))continue;
    List<ushort> others=new List<ushort>();List<float> distances=new List<float>();Vector3 p=v.GetLastFramePosition(),vel=v.GetLastFrameVelocity();
    foreach(ushort other in Nearby(p,120)){if(other==id||others.Contains(other)||Eligible(other)==0)continue;ref Vehicle o=ref buffer[other];if(!StreetRules.Pair(p-o.GetLastFramePosition(),vel,o.GetLastFrameVelocity()))continue;int oc=Assets.Chance(o.Info.name);if(oc==0||(!demo&&SimulationManager.instance.m_randomizer.Int32(100u)>=oc))continue;
     float d=(o.GetLastFramePosition()-p).sqrMagnitude;int at=0;while(at<distances.Count&&distances[at]<d)at++;others.Insert(at,other);distances.Insert(at,d);}
    if(others.Count==0)continue;int size=RaceRules.GroupSize(SimulationManager.instance.m_randomizer.Int32(100u),others.Count+1);List<ushort> group=new List<ushort>{id};for(int k=0;k<others.Count&&group.Count<size;k++)group.Add(others[k]);
    if(run){if(BeginRun(group))return true;if(runTries>=runMost)return false;continue;}if(Begin(group))return true;}
   return false;}
  public static void Demo(){if(races.Count>=MaxRaces){Status="Street race limit reached.";return;}if(!FindGroup(true))Status="Need at least two moving allowed cars within 120 m, on the same level and heading the same way. Allow some car models below.";}
  // v13 (user: "if there's a police car driving nearby and it sees the racers within its field of vision, it starts a chase
  // and reports nearby police and the nearest police stations"): a free patrol car that sees a racer - in front of it
  // (FovHalf degrees either side of straight ahead) within the spotting distance, nothing in between (buildings), on its
  // level; or one right beside it (Aware m, any side: mirrors, the noise). The one that saw it leads the chase and calls it
  // in (Pursuits.Begin with the spotter, Backup).
  public const float FovHalf=65f,Aware=15f;public static volatile int Spotted;
  static ushort Spot(Vector3 p){Vehicle[] a=VehicleManager.instance.m_vehicles.m_buffer;float cos=Mathf.Cos(FovHalf*Mathf.Deg2Rad);
   foreach(ushort id in Nearby(p,DetectionRadius)){ref Vehicle v=ref a[id];if(v.Info==null||!(v.Info.m_vehicleAI is PoliceCarAI)||!Pursuits.FreeUnit(id,ref v))continue;
    Vehicle.Frame f=v.GetLastFrameData();Vector3 d=p-f.m_position;if(Math.Abs(d.y)>3f)continue;d.y=0f;float dist=d.magnitude;if(dist>DetectionRadius)continue;
    Vector3 fw=f.m_rotation*Vector3.forward;fw.y=0f;bool view=dist<Aware||fw.sqrMagnitude>.01f&&Vector3.Dot(fw.normalized,d/Math.Max(.1f,dist))>=cos;if(!view)continue;
    if(dist>25f&&!Pursuits.Clear(f.m_position,p))continue;return id;}
   return 0;}
  static bool CopNearby(Vector3 p){Vehicle[] a=VehicleManager.instance.m_vehicles.m_buffer;foreach(ushort id in Nearby(p,DetectionRadius)){Vehicle v=a[id];if(v.Info==null||!(v.Info.m_vehicleAI is PoliceCarAI)||(v.m_flags&Vehicle.Flags.Spawned)==0)continue;Vector3 d=v.GetLastFramePosition()-p;if(d.sqrMagnitude<DetectionRadius*DetectionRadius&&Math.Abs(d.y)<3)return true;}return false;}
  // Police take over: every racer still driving becomes a pursuit suspect (one chirp for the race).
  // (v10, the Race maker's police test: units short near the start are made behind it first; each racer's chase starts
  // at the test's heat with its units)
  static bool Pursue(Sprint r,bool witnesses){if(r.Chased)return false;bool any=false,test=r.ChaseUnits>0;Pursuits.Quiet=true;
   try{if(test){Vector3 at,along;StartOf(r,out at,out along);Pursuits.EnsureUnits(at,along,r.ChaseUnits*r.Cars.Count);}foreach(Racer c in r.Cars)if(c.Car!=r.Undercover)any=Pursuits.BeginStreet(c.Car,r.ChaseHeat,r.ChaseUnits)||any;}finally{Pursuits.Quiet=false;}
   if(!any){if(test)Pursuits.Note("The police couldn't take up the chase: no patrol car free near the race.");return false;}r.Chased=true;Detected++;if(witnesses)Reports++;Status=test?"Race maker: the police are on the racers' tail.":witnesses?"Witnesses reported the race: police are chasing the racers.":"Police spotted the race and are chasing the racers.";
   StreetNews.Post(StreetNews.Police,(test?"Officers were waiting at the start of an illegal street race ":witnesses?"Responding to calls about an illegal street race ":Pursuits.Spotter!=0?"A patrol car spotted an illegal street race and called it in ":"Officers spotted an illegal street race ")+StreetNews.Place(r.Cars[0].Car)+". All units, pursue! #pursuit",r.Cars[0].Car);return true;}
  // Where a race starts and which way it goes: its course, else its first car.
  static void StartOf(Sprint r,out Vector3 at,out Vector3 along){if(r.Course!=null&&r.Course.Count>2){at=r.Course.C[2];along=r.Course.D[2];return;}
   ref Vehicle v=ref VehicleManager.instance.m_vehicles.m_buffer[r.Cars[0].Car];at=v.GetLastFramePosition();along=v.GetLastFrameVelocity();if(along.sqrMagnitude<.01f)along=v.GetLastFrameData().m_rotation*Vector3.forward;}
  static int heedAt;
  // Where the racers of the city's own races are, for the traffic (RmHooks.Mind): every fourth frame of the simulation.
  static void Heeded(){if((++heedAt&3)!=0)return;ushort[] all=PublishedRacers;if(all==null||all.Length==0){if(RmHooks.Cities.Length>0)RmHooks.Cities=new RmHooks.Seen[0];return;}List<RmHooks.Seen> l=new List<RmHooks.Seen>(all.Length);Vehicle[] v=VehicleManager.instance.m_vehicles.m_buffer;foreach(ushort id in all){if((v[id].m_flags&(Vehicle.Flags.Created|Vehicle.Flags.Spawned))!=(Vehicle.Flags.Created|Vehicle.Flags.Spawned)||v[id].Info==null||v[id].Info.m_generatedInfo==null||RmHooks.Hidden[id])continue;Vehicle.Frame f=v[id].GetLastFrameData();Vector3 s=v[id].Info.m_generatedInfo.m_size,w=f.m_rotation*Vector3.forward;w.y=0f;float m=Mathf.Sqrt(w.x*w.x+w.z*w.z);l.Add(new RmHooks.Seen{P=f.m_position,V=f.m_velocity/CarPhysics.StepSeconds,F=m>.1f?w/m:Vector3.forward,Half=s.x*.5f,Long=s.z*.5f});}RmHooks.Cities=l.ToArray();}
  public static void Tick(float dt){clock+=dt;try{Heeded();}catch(Exception){} /* (a car that went away meanwhile) */Meetups.Tick(dt);RaceLabTest.Tick(dt);RaceLeagues.Tick(dt);RaceWay.Tick(dt);TrackDays.Tick(dt);if(clock<nextTick)return;nextTick=clock+.5f;Accidents.Tick(.5f);League.Tick(.5f);Towing();Stoplights();try{Runs();}catch(Exception ex){nextRun=clock+120f;Debug.LogError("[StreetRacing] Chase run, looking for one: "+ex);} /* (a look that fails must not hold up the races below) */
   // Races only start from race meet-ups (Meetups.cs).
   foreach(Sprint r in new List<Sprint>(races)){
    // Cars that crashed, vanished or are already chased drop out; the race goes on while two remain.
    // Cars that crashed or vanished drop out (chased racers keep racing); the race goes on while two remain.
    r.Cars.RemoveAll(delegate(Racer c){bool crashed=RoadDrama.CrashEngine.Owns(c.Car);bool gone=!Live(c.Car,c.Prefab,c.Citizen)||crashed;if(gone){Debug.Log("[StreetRacing] Racer "+c.Car+" out: "+Why(c.Car,c.Prefab,c.Citizen,crashed));c.Status=crashed?"wrecked":r.Format==HeatFormat.Chase?Vanished(c):"out";r.Gone.Add(c);Leave(c);if(generated[c.Car]){if(crashed){generated[c.Car]=false;Accidents.Report(c.Car,true);}else Despawn(c.Car);}else{cooldown[c.Citizen]=clock+180;if(crashed)Accidents.Report(c.Car,true);else ResumeJourney(c.Car);}}return gone;}); // a wreck: police and a road crew (Accidents.cs)
    if(r.Format==HeatFormat.Chase){bool on=false;try{on=r.Cars.Count>0&&RunStep(r);}catch(Exception ex){Debug.LogError("[StreetRacing] Chase run stopped after an error: "+ex);}if(!on)End(r);continue;} // a police chase run (ChaseRuns.cs)
    if(r.Cars.Count<2||!r.Track&&clock-r.Start>120){Debug.Log("[StreetRacing] Race ended: "+(r.Cars.Count<2?"fewer than two racers left":"time limit")+" after "+(clock-r.Start).ToString("0")+" s");End(r);continue;}
    Vector3 lead=VehicleManager.instance.m_vehicles.m_buffer[r.Cars[0].Car].GetLastFramePosition();bool cop=false;ushort spotter=0,spottedCar=0;Racer winner=null;float far=0;
    foreach(Racer c in r.Cars){Vector3 p=VehicleManager.instance.m_vehicles.m_buffer[c.Car].GetLastFramePosition();c.Distance+=Math.Min(30,(p-c.Last).magnitude);c.Last=p;far=Math.Max(far,c.Distance);
     if(!cop&&!r.Chased&&!r.NoPolice&&clock>=r.DetectAt){ushort sees=Spot(p);if(sees!=0){cop=true;spotter=sees;spottedCar=c.Car;}}if(!r.Track&&winner==null&&(p-r.Goal).sqrMagnitude<32*32)winner=c;
     if(!StrictRoute&&!RaceEngine.Drives(c.Car)){Detours(c,p);AvoidBlockade(c,p);} // racers stick to the route unless shortcuts are allowed
     RacerStats st=Stats[c.Car];if(st!=null&&!RaceEngine.Drives(c.Car)&&RacerRules.SelfCrash(RacerRules.LossRate(st),VehicleManager.instance.m_vehicles.m_buffer[c.Car].GetLastFrameVelocity().magnitude,st.Top,.5f,SimulationManager.instance.m_randomizer.Int32(100000u)/100000.0)){Vehicle.Frame f=VehicleManager.instance.m_vehicles.m_buffer[c.Car].GetLastFrameData();RoadDrama.CrashEngine.Start(c.Car,f.m_velocity.magnitude>8);Vector3 side=f.m_rotation*Vector3.right;side.y=0;float sign=SimulationManager.instance.m_randomizer.Int32(2u)==0?-1:1;RoadDrama.CrashEngine.Kick(c.Car,side*sign*3f,Vector3.up*sign*1.5f);SoloCrashes++;StreetNews.Post(StreetNews.Witness,"A street racer lost control and wrecked "+StreetNews.Place(c.Car)+"! #streetracing",c.Car);}}
    if(cop){r.DetectAt=clock+2;Spotted++;Pursuits.Spotter=spotter;Pursuits.SpottedCar=spottedCar;try{Pursue(r,false);}finally{Pursuits.Spotter=0;Pursuits.SpottedCar=0;}}
    if(clock>=r.ReportAt){r.ReportAt=float.PositiveInfinity;Pursue(r,r.ChaseUnits==0);}
    if(r.Track){if(r.Cars.Count<2&&r.Finishers==0){End(r);continue;}TrackStep(r);continue;} // checkpoints, places, laps (TrackRaces.cs)
    if(winner!=null){Debug.Log("[StreetRacing] Race ended: winner "+winner.Car+" after "+(clock-r.Start).ToString("0")+" s");Status="Street race winner: car "+winner.Car+(r.Chased?". Police are still chasing the racers.":". Drivers resume their journeys.");StreetNews.Post(StreetNews.Witness,"Street race just ended "+StreetNews.Place(winner.Car)+(r.Chased?". The cops are still right behind them! #pursuit":". The winner didn't even slow down. #streetracing"),winner.Car);End(r);continue;}
    if(far>=1500){Debug.Log("[StreetRacing] Race ended: 1500 m driven");End(r);continue;}
    r.Cars.RemoveAll(delegate(Racer c){bool lost=(c.Last-lead).sqrMagnitude>600*600;if(lost){c.Status="lost";r.Gone.Add(c);Debug.Log("[StreetRacing] Racer "+c.Car+" out: "+(int)(c.Last-lead).magnitude+" m from the lead car "+r.Cars[0].Car+" at "+lead+" (racer at "+c.Last+")");Leave(c);cooldown[c.Citizen]=clock+180;ResumeJourney(c.Car);}return lost;});if(r.Cars.Count<2)End(r);
   }
   Count=races.Count;PublishRacers();PublishStandings();PublishCameras();}
  public static volatile bool Undercover=true; // panel: now and then a racer at a meet is an undercover cop
  // Why a racer dropped out (log): the checks Live() makes, one by one.
  static string Why(ushort id,ushort prefab,uint citizen,bool crashed){if(crashed)return "crashed";ref Vehicle v=ref VehicleManager.instance.m_vehicles.m_buffer[id];if(generated[id])return "generated racer gone";if(v.Info==null)return "no vehicle";if(v.m_infoIndex!=prefab)return "vehicle replaced";if((v.m_flags&Vehicle.Flags.Created)==0)return "released";if((v.m_flags&Vehicle.Flags.Spawned)==0)return "unspawned (flags "+v.m_flags+", path "+v.m_path+")";ref Citizen c=ref CitizenManager.instance.m_citizens.m_buffer[citizen];if(c.m_vehicle!=id)return "driver left the car (citizen vehicle "+c.m_vehicle+")";if(c.Dead)return "driver dead";if(c.Arrested)return "driver arrested";return "?";}
  // Editor: stop every race on this route; returns the cars that were racing (free to race again at once).
  internal static List<ushort> StopRoute(int track,int meetId){List<ushort> cars=new List<ushort>();foreach(Sprint r in new List<Sprint>(races)){if(!(r.TrackId==track&&track!=0||meetId!=0&&r.MeetId==meetId))continue;foreach(Racer c in r.Cars)cars.Add(c.Car);End(r);foreach(Racer c in r.Cars)cooldown.Remove(c.Citizen);}return cars;}
  static void End(Sprint r){if(!races.Remove(r))return;if(r.Format==HeatFormat.Chase)RunOver(r);else Results(r);foreach(Racer c in r.Cars){Leave(c);if(generated[c.Car]){Despawn(c.Car);continue;}ResumeJourney(c.Car);cooldown[c.Citizen]=clock+180;}Finished++;foreach(Racer c in r.Cars)League.Leave(c.Car);foreach(Racer c in r.Gone)if(!IsRacer(c.Car))League.Leave(c.Car); /* (not one that is in another race by now) */Count=races.Count;PublishRacers();PublishStandings();}
  static void PublishRacers(){List<ushort> list=new List<ushort>();foreach(Sprint r in races)foreach(Racer c in r.Cars)list.Add(c.Car);PublishedRacers=list.ToArray();}
  // Racers keep to the race route (no shortcuts or side streets); off: the v4 shortcuts and roadblock dodging.
  public static volatile bool StrictRoute=true;
  static bool clearing;
  public static void Clear(){clearing=true;RaceEngine.Clear();Standings=new Standing[0];Accidents.Clear();ActionCamera.Clear();StreetNews.Clear();Meetups.Clear();foreach(Sprint r in new List<Sprint>(races))End(r);races.Clear();cooldown.Clear();Array.Clear(Stats,0,Stats.Length);Array.Clear(reserved,0,reserved.Length);Array.Clear(BurnCar,0,BurnCar.Length);Array.Clear(PaintOn,0,PaintOn.Length);PublishedRacers=new ushort[0];Cameras=new Vector3[0];CameraFaces=new Vector3[0];nextStoplight=60f;nextRun=45f;Count=0;clock=nextTick=nextRace=0;cursor=1;clearing=false;towing.Clear();followIndex=0;}
 }
 public static partial class Street {
  // "Follow race": the camera follows only when asked; each press moves to the next race, chase or meet.
  static int followIndex;
  public static void FollowNext(){List<ushort> targets=new List<ushort>();foreach(Sprint r in races)if(r.Cars.Count>0)targets.Add(r.Cars[0].Car);foreach(ushort id in Pursuits.FollowTargets())if(!targets.Contains(id))targets.Add(id);ushort meet=Meetups.FollowTarget();if(meet!=0&&!targets.Contains(meet))targets.Add(meet);
   if(targets.Count==0){ActionCamera.Status="Nothing to follow: no race, chase or race meet right now.";return;}followIndex=(followIndex+1)%targets.Count;ActionCamera.Request(targets[followIndex],IsRacer(targets[followIndex])?"Following race":Pursuits.IsSuspect(targets[followIndex])?"Following pursuit":"Following race meet",9,true);}
  // Meet-up helpers.
  internal static uint EligibleDriver(ushort id){return Eligible(id);}
  internal static uint EligibleDriver(ushort id,bool anyCar){return Eligible(id,anyCar);}
  // Shortcuts: held up for 4 s -> drive through another junction 150-350 m away that is closer to the finish, then
  // head for the finish again (on arrival there or after 25 s).
  static void Detours(Racer c,Vector3 p){RacerStats s=Stats[c.Car];if(s==null)return;
   if(s.Detouring){if((p-s.Detour).sqrMagnitude<30f*30f||clock>=s.DetourUntil){s.Detouring=false;Route(c.Car,s.Goal);}return;}
   if(s.SlowFor>=PassRules.HeldUp){s.SlowFor=0;Vector3 heading=VehicleManager.instance.m_vehicles.m_buffer[c.Car].GetLastFrameVelocity();if(heading.sqrMagnitude<.1f)heading=s.Goal-p;Detour(c,p,heading);}}
  // A roadblock on my route: turn off through a junction well away from it.
  static void AvoidBlockade(Racer c,Vector3 p){RacerStats s=Stats[c.Car];if(s==null||s.Detouring||clock<s.AvoidAt)return;Vector3 block;if(!Pursuits.BlockadeAhead(c.Car,out block))return;s.AvoidAt=clock+4f;
   Vector3 heading=VehicleManager.instance.m_vehicles.m_buffer[c.Car].GetLastFrameVelocity();if(heading.sqrMagnitude<.1f)heading=block-p;if(Detour(c,p,heading,block)){AvoidedBlocks++;StreetNews.Post(StreetNews.Witness,"A racer just dodged a police roadblock "+StreetNews.Place(c.Car)+" by cutting down a side street! #streetracing",c.Car);}}
  public static volatile int AvoidedBlocks;
  static bool Detour(Racer c,Vector3 p,Vector3 heading,Vector3 avoid=default(Vector3)){RacerStats s=Stats[c.Car];if(s==null)return false;heading.y=0;if(heading.sqrMagnitude<.01f)return false;heading.Normalize();
   NetManager nm=NetManager.instance;float meToGoal=(s.Goal-p).magnitude;List<Vector3> options=new List<Vector3>();
   int x0=Mathf.Clamp((int)((p.x-PassRules.DetourMax)/64+135),0,269),x1=Mathf.Clamp((int)((p.x+PassRules.DetourMax)/64+135),0,269),z0=Mathf.Clamp((int)((p.z-PassRules.DetourMax)/64+135),0,269),z1=Mathf.Clamp((int)((p.z+PassRules.DetourMax)/64+135),0,269);
   for(int z=z0;z<=z1;z++)for(int x=x0;x<=x1;x++){ushort id=nm.m_nodeGrid[z*270+x];int guard=0;while(id!=0&&guard++<32768){NetNode n=nm.m_nodes.m_buffer[id];id=n.m_nextGridNode;
    if((n.m_flags&NetNode.Flags.Created)==0||n.Info==null||n.Info.m_class.m_service!=ItemClass.Service.Road||Math.Abs(n.m_position.y-p.y)>6)continue;Vector3 d=n.m_position-p;d.y=0;float to=d.magnitude;if(to<1)continue;
    if(avoid!=Vector3.zero&&(n.m_position-avoid).sqrMagnitude<120f*120f)continue;
    if(PassRules.GoodDetour(to,(s.Goal-n.m_position).magnitude,meToGoal,avoid!=Vector3.zero?Math.Max(.3f,Vector3.Dot(d/to,heading)):Vector3.Dot(d/to,heading))&&options.Count<64)options.Add(n.m_position);}}
   if(options.Count==0)return false;Vector3 pick=options[SimulationManager.instance.m_randomizer.Int32((uint)options.Count)];
   if(!Route(c.Car,pick))return false;s.Detouring=true;s.Detour=pick;s.DetourUntil=clock+PassRules.DetourSeconds;return true;}
  internal static bool FleePoint(Vector3 from,Vector3 away,out Vector3 goal){return FinishPoint(from,away,out goal);}
  internal static bool RouteTo(ushort id,Vector3 goal){try{return Route(id,goal);}catch(Exception){return false;}}
  internal static IEnumerable<ushort> NearbyVehicles(Vector3 p,float radius){return Nearby(p,radius);}
  internal static bool CopSees(Vector3 p){return Spot(p)!=0;} // (v13: a meet is busted when a patrol sees it too)
  // Eligible moving cars (by their asset chance) within radius, up to `want`, scanning from a random start.
  internal static List<ushort> Candidates(Vector3 at,float radius,int want){List<ushort> list=new List<ushort>();Vehicle[] b=VehicleManager.instance.m_vehicles.m_buffer;int start=SimulationManager.instance.m_randomizer.Int32((uint)b.Length);
   for(int n=0;n<b.Length&&list.Count<want;n++){int i=(start+n)%b.Length;if(i==0)continue;if((b[i].m_flags&Vehicle.Flags.Spawned)==0||b[i].Info==null)continue;if((b[i].GetLastFramePosition()-at).sqrMagnitude>radius*radius)continue;if(Eligible((ushort)i)==0||Assets.Chance(b[i].Info.name)==0)continue;list.Add((ushort)i);}return list;}
  // A finish 1.2-2.5 km away, roughly ahead, on a road node at a similar height.
  internal static bool FarFinish(Vector3 start,Vector3 along,out Vector3 goal){goal=Vector3.zero;NetNode[] nodes=NetManager.instance.m_nodes.m_buffer;float best=-1;
   for(int t=0;t<500;t++){int i=SimulationManager.instance.m_randomizer.Int32(1,nodes.Length-1);NetNode n=nodes[i];if((n.m_flags&NetNode.Flags.Created)==0||n.Info==null||n.Info.m_class.m_service!=ItemClass.Service.Road||Math.Abs(n.m_position.y-start.y)>12)continue;
    Vector3 d=n.m_position-start;d.y=0;float dist=d.magnitude;if(dist<1200||dist>2500)continue;float score=Vector3.Dot(d/dist,along);if(score>best){best=score;goal=n.m_position;}}
   return best>-.2f&&goal!=Vector3.zero||FinishPoint(start,along,out goal);}
  // A meet heat: the lined-up cars race from a standstill (no speed check), with their own stats.
  internal static bool BeginMeetRace(List<ushort> cars,Vector3 goal,Vector3 along,int meetId=0){Sprint s=new Sprint{Goal=goal,Start=clock,Meet=true,MeetId=meetId,Seq=new List<Vector3>{goal},Name="Street race"};
   foreach(ushort id in cars){ref Vehicle v=ref VehicleManager.instance.m_vehicles.m_buffer[id];if(v.Info==null)continue;uint c=v.Info.m_vehicleAI.GetOwnerID(id,ref v).Citizen;if(!Live(id,v.m_infoIndex,c)||!Route(id,goal))continue;Racer r=new Racer{Car=id,Prefab=v.m_infoIndex,Citizen=c,Last=v.GetLastFramePosition()};s.Cars.Add(r);Join(r);Stats[id].Goal=goal;
    // Independent lines: about half the field takes its own way through another junction from the start.
    if(!StrictRoute&&!RaceEngine.Drives(id)&&SimulationManager.instance.m_randomizer.Int32(2u)==0)Detour(r,v.GetLastFramePosition(),along);}
   if(s.Cars.Count<2){foreach(Racer r in s.Cars)Leave(r);return false;}
   int roll=SimulationManager.instance.m_randomizer.Int32(100u);s.ReportAt=RaceRules.Reported(roll,CallChance(s))?clock+RaceRules.ReportDelay(SimulationManager.instance.m_randomizer.Int32(100u))+10:float.PositiveInfinity;
   {System.Text.StringBuilder sb=new System.Text.StringBuilder("[StreetRacing] Meet race: goal "+goal);foreach(Racer r in s.Cars)sb.Append(" | car "+r.Car+" at "+r.Last+" flags "+VehicleManager.instance.m_vehicles.m_buffer[r.Car].m_flags);Debug.Log(sb.ToString());}
   races.Add(s);Count=races.Count;PublishRacers();StreetNews.Post(StreetNews.Witness,"The flare dropped! "+s.Cars.Count+" cars just launched from the race meet "+StreetNews.Place(s.Cars[0].Car)+" heading across town. #racemeet",s.Cars[0].Car);return true;}
  // Police chase these cars (e.g. lined up when a patrol broke up a meet).
  internal static void PursueCars(List<ushort> cars,bool witnesses){Pursuits.Quiet=true;try{foreach(ushort id in cars)Pursuits.BeginStreet(id);}finally{Pursuits.Quiet=false;}}
 }
 // The Street Racing panel (the "Street Racing" button at the top of the screen, Ctrl+Shift+X or Alt+X). Redone
 // 2026-10-30 with the UI kit (StreetUI.cs): tabs, big readable numbers, switches and sliders that show their values, a
 // live race board with every racer's car; drag the corner to resize it (text and layout follow its size).
 public sealed partial class StreetControls:MonoBehaviour {
  public static bool Open;public static volatile int RequestTab=-1,RequestSection=-1,RequestSub=-1;ColossalFramework.UI.UIButton button;Vector2 scroll;UiWindow window;
  // v12 (user: "we'll need to organize the mod panels severely. Try first making a panel that says to choose a section and
  // the section tabs will show: Illegal Street Racing, Legal Street Racing, or RaceWay Lab which will have the appropriate
  // settings and editors for the player to use"): a section, then that section's own tabs (each remembered)
  // v14 (user: "make the UI even more organized and easier for new players to use with easy patterns, similar layout
  // sections, and easier to navigation"): four sections, every race section starting the same way (Start a race, Live,
  // then its own tabs); what applies to every race (driving, style, learning) has its own section with Help; a
  // breadcrumb and one line on what the tab is for at the top of every tab.
  int section;readonly int[] sub=new int[6];
  public static readonly string[] Sections={"Illegal street racing","Legal street racing","RaceWay Lab (Race Day)","Settings","Racer mode","Help"};
  static readonly string[][] Subs={new[]{"Start a race","Live","Meets","Police","Blacklist"},new[]{"Start a race","Live"},new[]{"Start a race","Venues","Classes","Leagues","Director","Drag & dirt"},new[]{"Driving","Looks","AI learning","Interface"},new[]{"Be a racer"},new[]{"Help"}};
  static readonly string[][] Purpose={
   new[]{"Illegal races on your own routes, with or without the police.","The races and chases running now.","Races that form on their own around the city.","How the police notice, chase and catch racers.","The city's racers: the most wanted, the season, crews and records."},
   new[]{"Legal races on your own routes: closed roads, no police, nobody arrested.","The races and chases running now."},
   new[]{"A race at one of your Race Day venues.","Your Race Day venues, and a test that checks the mod works there.","Your own car classes, and the cars in each.","Seasons of races across your venues, with points and a champion.","The TV director and race-day incidents.","Drag strips and dirt tracks."},
   new[]{"How the cars and drivers behave, in every race.","What the races look like.","What the racers learn about every track, and how they think.","Text size, descriptions, and the city's crash scenes."},
   new[]{""},new[]{"Getting started, and every key."}};
  // RaceWay Lab's tabs are drawn by the Race Day side (RaceWayPanel)
  public static Action<int,float> RaceWayTab;
  // what the panel shows, taken at the layout pass (Ui.Keep): the simulation changes it while Unity draws
  sealed class Row {internal ushort Car;internal int Place,Lap,Laps;internal bool Finished,Boosting,Slipped;internal string Name,Text,Slip,Who="",Cond="";internal float Hp,Tank,Along,Gap,LastLap;internal VehicleInfo Model;}
  // v7: the meet calendar, crews, the Hall of Fame, all-time records; a racer's profile card (opened at the next layout)
  string[] calendar=new string[0];CrewRow[] crews=new CrewRow[0];Legend[] legends=new Legend[0];Feat[] alltime=new Feat[0];uint card,wantCard;
  Row[] rows;string[] chases;string meetStatus,streetStatus,camStatus,pursuitStatus;
  // league, bets, the minimap (also taken at layout)
  Profile[] black,season;TrackRecord[] recs;Board[][] tops=new Board[0][];int[] recShows=new int[0];string lastArea="",cameraArea="",makerStatus="";bool raceNitro;Bet bet;int betMeet;ushort[] grid=new ushort[0];float[] odds=new float[0];string[] gridNames=new string[0];Vector2[] mapLine=new Vector2[0];MapDot[] mapDots=new MapDot[0];
  void Snapshot(){meetStatus=Meetups.Status??"";streetStatus=Street.Status??"";camStatus=ActionCamera.Status??"";pursuitStatus=Pursuits.Status??"";chases=Pursuits.ChaseLines??new string[0];
   Standing[] board=Street.Standings;Row[] r=new Row[board.Length];
   for(int i=0;i<board.Length;i++){Standing st=board[i];bool boosting;float ago;string slip=RaceEngine.LastMistake(st.Car,out ago);
    r[i]=new Row{Gap=st.Gap,LastLap=st.LastLap,Car=st.Car,Place=st.Place,Lap=st.Lap,Laps=st.Laps,Finished=st.Finished,Name=League.NameOf(st.Car),Text=RaceEngine.Describe(st.Car),Hp=RaceEngine.Health(st.Car),Tank=RaceEngine.Nitro(st.Car,out boosting),Along=RaceEngine.Progress(st.Car),Slip=slip,Cond=RaceEngine.Condition(st.Car),Model=st.Car!=0?VehicleManager.instance.m_vehicles.m_buffer[st.Car].Info:null};
    r[i].Boosting=boosting;r[i].Slipped=slip.Length>0&&ago<8f;if(RaceEngine.Drives(st.Car))r[i].Who=RaceDriver.Name(RaceEngine.PersonaOf(st.Car));
    if(st.Finished||r[i].Cond.Length==0){string took=RaceEngine.DamageLine(st.Car);if(took.Length>0)r[i].Cond=took;}} // v17 dents: a car that is done racing - what it took on the way, not its gear and tyres
   rows=r;black=League.Blacklist;season=League.Season;recs=League.Records;bet=League.Wager;calendar=Meetups.Calendar??new string[0];crews=League.CrewTable;legends=League.Hall;alltime=League.AllTime;card=wantCard;recShows=new int[recs.Length];for(int i=0;i<recs.Length;i++)recShows[i]=(recs[i].Race>0f?1:0)|(recs[i].Lap>0f?2:0);tops=new Board[recs.Length][];for(int i=0;i<tops.Length;i++)tops[i]=recs[i].TopView??new Board[0];lastArea=Street.LastArea??"";cameraArea=Street.CameraArea??"";makerStatus=meetStatus.StartsWith("Race maker")?meetStatus:"";raceNitro=RaceDriver.NitroEnabled;mapLine=Street.MapLine;mapDots=Street.MapDots;Street.followed=ActionCamera.Following;
   // the bet slip: the meet lining up nearest the camera
   grid=new ushort[0];betMeet=0;Camera cam=Camera.main;if(cam!=null&&League.Betting){float bd=400f*400f;foreach(MeetView m in Meetups.Published){if(m.Grid==null||m.Grid.Length<2||(m.Phase!=MeetPhase.Lineup&&m.Phase!=MeetPhase.Countdown))continue;float d=(cam.transform.position-m.Spot).sqrMagnitude;if(d<bd){bd=d;grid=m.Grid;betMeet=m.Id;}}}
   odds=new float[grid.Length];gridNames=new string[grid.Length];for(int i=0;i<grid.Length;i++){odds[i]=League.Odds(grid[i],grid);gridNames[i]=League.NameOf(grid[i]);}}
  // Opening the panel: the "Street Racing" button at the top of the screen (always works), Ctrl+Shift+X or Alt+X
  // (Ctrl+Shift alone switches the keyboard language on many Windows setups, which can swallow the shortcut).
  // They can be moved and hidden, each for itself: TopButtons.cs (v22).
  void Start(){try{ColossalFramework.UI.UIView view=ColossalFramework.UI.UIView.GetAView();if(view==null)return;
    button=Top(view,"StreetRacingButton","RaceLab",Ic.Flag,Plat.Keys("RaceLab: street racing, legal racing and the RaceWay Lab (Ctrl+Shift+X or Alt+X; Ctrl+Shift+R for the RaceWay Lab). Drag to move it, right click to hide it."));button.eventClick+=(c,p)=>{if(drag.Moved)return;if(p.buttons!=ColossalFramework.UI.UIMouseButton.Right)Open=!Open;};
    racer=Top(view,"RacerModeButton","Be a racer",Ic.Wheel,Plat.Keys("Drive through your own city: races, drifting, nitro, traffic, police (Ctrl+Shift+D). Drag to move it, right click to hide it."));racer.eventClick+=(c,p)=>{if(drag.Moved)return;if(p.buttons!=ColossalFramework.UI.UIMouseButton.Right)RacerMode.Toggle();};
    TopStart(view);}catch(Exception ex){Debug.LogWarning("[StreetRacing] Panel button: "+ex.Message);}}
  ColossalFramework.UI.UIButton racer;readonly List<UnityEngine.Object> topThings=new List<UnityEngine.Object>();
  ColossalFramework.UI.UIButton Top(ColossalFramework.UI.UIView view,string name,string text,Ic icon,string tip){ColossalFramework.UI.UIButton b=(ColossalFramework.UI.UIButton)view.AddUIComponent(typeof(ColossalFramework.UI.UIButton));b.name=name;b.text=text;b.textScale=.8f;b.size=new Vector2(118,30);b.normalBgSprite="ButtonMenu";b.hoveredBgSprite="ButtonMenuHovered";b.pressedBgSprite="ButtonMenuPressed";b.focusedBgSprite="ButtonMenu";b.tooltip=tip;
   try{if(view.defaultAtlas!=null&&view.defaultAtlas.material!=null){const int n=48;Texture2D t=new Texture2D(n,n,TextureFormat.RGBA32,false){wrapMode=TextureWrapMode.Clamp,hideFlags=HideFlags.HideAndDontSave};t.SetPixels(UiArt.Icon((int)icon,n));t.Apply(false,true);Material m=new Material(view.defaultAtlas.material){hideFlags=HideFlags.HideAndDontSave};topThings.Add(t);topThings.Add(m);
     ColossalFramework.UI.UITextureSprite s=b.AddUIComponent<ColossalFramework.UI.UITextureSprite>();s.material=m;s.texture=t;s.size=new Vector2(18f,18f);s.relativePosition=new Vector3(8f,6f);s.isInteractive=false;b.textPadding=new RectOffset(24,2,0,0);}}catch(Exception ex){Debug.LogWarning("[RaceLab] Button icon: "+ex.Message);}return b;}
  void OnDestroy(){byRead=false;byName.Clear();TopGone();if(saveAt>0f)Save();Open=false; /* (or it opens by itself in the next city) */Ui.SaveNow();if(map!=null)map.Free();RacerMode.PageForget();Ui.Free();foreach(UnityEngine.Object o in topThings)if(o!=null)Destroy(o);topThings.Clear();if(button!=null)Destroy(button.gameObject);if(racer!=null)Destroy(racer.gameObject);}
  // every change is saved a moment after it is made, and when the panel closes or the city is left
  void Save(){saveAt=0f;Street.Save();if(cityChanged){cityChanged=false;CityDrama.Options.Save();}if(racerPage){RacerMode.Save();RacerMode.SaveShop();}}
  bool racerPage,cityChanged;
  void Update(){Ui.Watch();TopMove();if(racer!=null){string t=RacerMode.Loose?"Drive again":"Be a racer";if(racer.text!=t)racer.text=t;}ActionCamera.Tick();if(RacerMode.On)return; /* (the keys are the driver's) */TopKey();bool ctrl=Plat.Ctrl,shift=Input.GetKey(KeyCode.LeftShift)||Input.GetKey(KeyCode.RightShift),alt=Input.GetKey(KeyCode.LeftAlt)||Input.GetKey(KeyCode.RightAlt);
   if(Input.GetKeyDown(KeyCode.X)&&(ctrl&&shift||alt&&!ctrl))Open=!Open;
   if(Input.GetKeyDown(KeyCode.R)&&ctrl&&shift){Open=true;RequestSection=2;}} // (Race Lab's old director key: the RaceWay section)
  void OnGUI(){if(saveAt>0f&&(!Open||RacerMode.On))Save();if(!Open||!Street.Active||RacerMode.On)return;if(window==null)window=new UiWindow(984325,"RaceLab",new Rect(290,90,950,740),0f,560f,400f);
   bool open=window.Draw(Body);if(window.Changed){window.Changed=false;saveAt=Time.unscaledTime+1.5f;}
   if(saveAt>0f&&(!open||Time.unscaledTime>saveAt))Save();if(!open)Open=false;}
  float saveAt;string find="";bool look;
  // The side: "-" starts a group; which section each row is (-1: a heading)
  static readonly string[] NavNames={"-RACES","Street racing","Legal racing","RaceWay Lab","-DRIVE","Racer mode","-THE MOD","Settings","Help"};static readonly int[] NavSection={-1,0,1,2,-1,4,-1,3,5};
  static readonly Ic[] NavIcons={Ic.None,Ic.Road,Ic.Flag,Ic.Stadium,Ic.None,Ic.Wheel,Ic.None,Ic.Gear,Ic.Help};static readonly Color[] Tints={Ui.Orange,Ui.Good,Ui.Info,Ui.Dim,Ui.Violet,Ui.Dim};
  static readonly Color[] NavTints={Ui.Dim,Ui.Orange,Ui.Good,Ui.Info,Ui.Dim,Ui.Violet,Ui.Dim,Ui.Text,Ui.Text};readonly int[] badges=new int[9];
  static readonly Ic[][] SubIcons={new[]{Ic.Flag,Ic.Live,Ic.People,Ic.Siren,Ic.Trophy},new[]{Ic.Flag,Ic.Live},new[]{Ic.Flag,Ic.Pin,Ic.Car,Ic.Trophy,Ic.Camera,Ic.Road},new[]{Ic.Wheel,Ic.Eye,Ic.Mind,Ic.Gear},new[]{Ic.Wheel},new[]{Ic.Help}};
  void Body(){if(rows==null||Event.current.type==EventType.Layout){Snapshot();
    // the bridge's "tab N" (the old five tabs) and a section asked for (RaceWay Lab's hotkey)
    if(RequestTab>=0){int[,] map={{0,1},{3,0},{3,1},{0,3},{0,4}};int t=Mathf.Clamp(RequestTab,0,4);section=map[t,0];sub[section]=map[t,1];RequestTab=-1;}
    if(RequestSection>=0){section=Mathf.Clamp(RequestSection,0,5);RequestSection=-1;}if(RequestSub>=0){sub[section]=Mathf.Clamp(RequestSub,0,Subs[section].Length-1);RequestSub=-1;scroll=Vector2.zero;}badges[1]=chases.Length;look=section==3&&find.Trim().Length>1;}
   bool slim=window.Rect.width<Ui.Px(760);float side=Ui.Px(slim?44:176),w=window.Inner-side-Ui.Px(16);
   GUILayout.BeginHorizontal();GUILayout.BeginVertical(GUILayout.Width(side));int row=Array.IndexOf(NavSection,section),to=Ui.Nav(row,NavNames,NavIcons,NavTints,badges,slim);if(to!=row){section=NavSection[to];scroll=Vector2.zero;find="";GUIUtility.keyboardControl=0;}GUILayout.FlexibleSpace();GUILayout.EndVertical();GUILayout.Space(Ui.Px(16));
   GUILayout.BeginVertical();window.Tint=section==0&&sub[0]==3?Ui.Bad:Tints[section];window.Sub=NavNames[Mathf.Max(0,row)];
   if(Subs[section].Length>1){int st=Ui.Pills(sub[section],Subs[section],99,w>Ui.Px(560)?SubIcons[section]:null);if(st!=sub[section]){sub[section]=st;scroll=Vector2.zero;find="";GUIUtility.keyboardControl=0;}}
   if(Purpose[section][sub[section]].Length>0)GUILayout.Label(Purpose[section][sub[section]],Ui.Muted);
   if(section==3)find=Ui.Field(find,"Find a setting...",30);
   scroll=Ui.BeginScroll(scroll);
   if(look){Ui.BeginFind(find);try{Racing(w);Style(w);}finally{Ui.EndFind();}if(Ui.Found==0)Ui.Empty(Ic.Search,"Nothing called that","Try one word, such as traffic, smoke or nitro. How the police behave is under Street racing, Police.");}
   else switch(section*10+sub[section]){
    case 0:RaceMaker(w,0);break;case 1:Overview(w);break;case 2:Meets(w);break;case 3:Police(w);break;case 4:LeagueTab(w);break;
    case 10:RaceMaker(w,1);break;case 11:Overview(w);break;
    case 30:Racing(w);break;case 31:Style(w);break;case 32:Learning(w);break;case 33:Interface(w);break;case 40:RacerMode.Page(w);racerPage=true;break;case 50:Help(w);break;
    default:if(RaceWayTab!=null)RaceWayTab(sub[2],w);else Ui.Empty(Ic.Stadium,"RaceWay Lab needs the Race Day expansion","Street races, legal races and racer mode work without it.");break;}
   Ui.EndScroll();GUILayout.EndVertical();GUILayout.EndHorizontal();}
  int textStep=-1;static readonly string[] TextNames={"Smaller","Small","Normal","Large","Larger","Largest"};static readonly float[] TextSizes={.8f,.9f,1f,1.15f,1.3f,1.5f};
  void Interface(float w){if(textStep<0){textStep=2;for(int i=0;i<TextSizes.Length;i++)if(Mathf.Abs(TextSizes[i]-Ui.TextScale)<Mathf.Abs(TextSizes[textStep]-Ui.TextScale))textStep=i;}
   Ui.BeginCard("Reading",Ic.Eye);GUILayout.Label("Text size",Ui.Bold);int t=Ui.Pills(textStep,TextNames);if(t!=textStep){textStep=t;Ui.TextSize(TextSizes[t]);}Ui.Hint("For every RaceLab window, and for what is shown over the city while you race. It already follows your screen's size.");
   Ui.Hints(Ui.Switch(Ui.FullHints,"Full descriptions","Off: one short line under each setting, and the rest when you hold the mouse on it."));
   Ui.Garage(Ui.Switch(UiNeon.Want,"Garage look","Metal frames, neon and paint for every RaceLab window, with a color for each section. Off: the plain dark windows."));Ui.EndCard();
   // the city's own crash scenes (CityDrama.Options: they had no controls left since the panels were merged)
   TopCard();
   Ui.BeginCard("Crash scenes in the city",Ic.Warn);bool marks=CityDrama.Options.Markers,crews=CityDrama.Options.Crews;float far=CityDrama.Options.VisualDistance,most=CityDrama.Options.PhysicsLimit;
   CityDrama.Options.Markers=Ui.Switch(marks,"Signs over crash scenes");CityDrama.Options.Crews=Ui.Switch(crews,"Crews and cones at the scene");
   CityDrama.Options.VisualDistance=Mathf.Round(Ui.Slider("Shown up to",far,100f,800f,far.ToString("0")+" m",null,350f)/10f)*10f;CityDrama.Options.PhysicsLimit=Ui.IntSlider("Crashed cars at once",Mathf.RoundToInt(most),8,32,Mathf.RoundToInt(most).ToString(),"How many wrecks can tumble and slide at the same time. Fewer is lighter on the computer.",24);
   if(marks!=CityDrama.Options.Markers||crews!=CityDrama.Options.Crews||far!=CityDrama.Options.VisualDistance||most!=CityDrama.Options.PhysicsLimit)cityChanged=true;
   if(cityChanged&&GUIUtility.hotControl==0){cityChanged=false;CityDrama.Options.Save();} // (at once: the city reads that file again every few seconds)
   Ui.EndCard();}

  // ---- AI learning (v14): the track memory and the drift brain, and what they know ----
  // (the list reads the saved courses' files: asked for every two seconds, not for every event)
  TrackMemory.View[] known=new TrackMemory.View[0];float knownAt=-1f;
  void Learning(float w){if(Event.current.type==EventType.Layout&&(knownAt<0f||Time.unscaledTime>=knownAt)){knownAt=Time.unscaledTime+2f;known=TrackMemory.Views();}
   bool two=Ui.BeginCols(w);
   Ui.BeginCard("What they learn",Ic.Mind);
   TrackMemory.Learning=Ui.Switch(TrackMemory.Learning,"Racers learn every track","Where cars spun or hit the kerb, the next racers brake earlier and keep off it. Drifters learn how far they can hang the tail out in each bend. Every street route and Race Day track is remembered between games.");
   RaceDriver.DriftPredict=Ui.Switch(RaceDriver.DriftPredict,"Smarter drifting","Drifters steer and use the throttle for where the slide is going, hold their angle through the bend and link drifts through S-bends.");
   Ui.EndCard();Ui.NextCol(two);
   Ui.BeginCard("How they think",Ic.People);
   RaceMind.On=Ui.Switch(RaceMind.On,"Racers and police think for themselves","Each driver chooses its own moves every second or two. Confidence, frustration, fear, anger and tiredness make them attack, defend, wait, save their tyres and nitro, take revenge or shield a teammate. Officers choose too: no PIT at high speed, in a bend, on a narrow road or in heavy traffic; hanging back until help comes; learning which moves a racer dodges.");
   if(RaceMind.On)RaceMind.FreeWill=Ui.Slider("Free will",RaceMind.FreeWill,0f,1f,RaceMind.FreeWill<.05f?"always the best move":(RaceMind.FreeWill*100f).ToString("0")+"%","How much of each choice is the driver's own whim: more surprises, less predictable racing.",.35f);
   Ui.EndCard();Ui.EndCols(two);
   if(Ui.Fold("What they have decided so far",Ic.Chart))Stats(w,new[]{RaceMind.Decisions.ToString(),RaceMind.Dives.ToString(),RaceMind.Revenges.ToString(),RaceMind.Escorts.ToString(),RaceMind.BrakeChecks.ToString(),RaceMind.CopShadows.ToString(),RaceMind.CopGiveUps.ToString()},
    new[]{"DECISIONS","ANGRY DIVES","REVENGE HUNTS","TEAMMATES HELPED","BRAKE CHECKS","POLICE HUNG BACK","POLICE GAVE UP"},new[]{Ui.Text,Ui.AccentHot,Ui.Bad,Ui.Good,Ui.Warn,Ui.Info,Ui.Dim});
   Ui.Section("Tracks the racers know ("+known.Length+")",Ic.Route);
   if(known.Length==0)Ui.Empty(Ic.Route,"None yet","Race a route or a Race Day track, then come back.");
   foreach(TrackMemory.View v in known){Ui.BeginCard();GUILayout.BeginHorizontal();GUILayout.BeginVertical();GUILayout.Label(v.Title,Ui.Bold);
    GUILayout.Label("Learned from "+PanelText.Many(v.Passes,"pass","passes")+", "+(v.Trouble==0?"no trouble spots":PanelText.Many(v.Trouble,"trouble spot")+" ("+v.Incidents+" spins and knocks)")+(v.Drift>0?", longer drifts in "+PanelText.Many(v.Drift,"bend"):""),Ui.Small);GUILayout.EndVertical();
    Ui.Meter((v.Knowledge*100f).ToString("0")+"% known",v.Knowledge,v.Knowledge>.6f?Ui.Good:Ui.Info,60f);if(Ui.Sure("Forget","Forget "+PanelText.Cut(v.Title,20)+"?",null,28f,Ic.Trash,true)){TrackMemory.Forget(v.Key);knownAt=-1f;}GUILayout.EndHorizontal();Ui.EndCard();}
   if(known.Length>1&&Ui.Sure("Forget every track","Forget all "+known.Length+" tracks?",null,30f,Ic.Trash)){TrackMemory.ForgetAll();knownAt=-1f;}}
  // ---- help (v14) ----
  void Help(float w){bool two=Ui.BeginCols(w);Ui.BeginCard("Getting started",Ic.Flag);
   string[] steps={"Street racing, Start a race: press New route and click roads on the map. Then press Race now.","Live shows the race: places, gaps, damage and nitro. [ and ] move the camera to the next racer.","Race meets form on their own at night. People walk over, and once enough are there the cars arrive. Turn them up or down on Meets.","Legal racing is the same with closed roads and no police.","RaceWay Lab races at your Race Day venues, with your own car classes and leagues.","Racer mode puts you behind the wheel in your own city."};
   for(int i=0;i<steps.Length;i++){GUILayout.BeginHorizontal();Ui.Pill((i+1).ToString(),Ui.Accent);GUILayout.Label(steps[i],Ui.Body);GUILayout.EndHorizontal();}Ui.EndCard();
   Ui.BeginCard("Finding things",Ic.Search);GUILayout.Label("Settings has a search field: type a word, such as smoke or traffic. Hold the mouse on a short line of text to read all of it. A slider's small mark is its usual value; a right click goes back to it. Everything saves itself.",Ui.Body);Ui.EndCard();
   Ui.NextCol(two);
   Ui.BeginCard("Anywhere in the city",Ic.Help);KeyRows(new[]{"Ctrl+Shift+X","Open or close this panel (Alt+X works too)","Esc","Close the RaceLab window in front, or stop drawing a route","Ctrl+Shift+D","Racer mode: drive through your city","Ctrl+Shift+R","RaceWay Lab","[   ]","Camera on the racer ahead, the racer behind","\\","The TV director camera on or off"});Ui.EndCard();
   Ui.BeginCard("Driving in a race from the Race maker",Ic.Wheel);KeyRows(new[]{"W S A D / arrows","Drive","Shift","Nitro","E","Handbrake","C","Camera view","Q","Look back","R","Back on the road"});Ui.Hint("Controller: "+Pads.Help+".");Ui.Hint("Open grass beside the road can be crossed: houses, trees and water stop you. Come back before the next checkpoint, or press R.");Ui.EndCard();
   Ui.Hint("Racer mode has its own keys: see How to drive on its page.");Ui.EndCols(two);}
  static void KeyRows(string[] k){for(int i=0;i+1<k.Length;i+=2){GUILayout.BeginHorizontal();GUILayout.Label(Plat.Keys(k[i]),Ui.Bold,GUILayout.Width(Ui.Px(140)));GUILayout.Label(k[i+1],Ui.Body);GUILayout.EndHorizontal();}}
  // ---- Live ----
  void Overview(float w){ChaseSnap();bool quiet=rows.Length==0&&!chaseOn;
   GUILayout.BeginHorizontal();if(Ui.Button(Ic.People,"Start a meet nearby",quiet?Ui.Primary:null,36f)){SimulationManager.instance.AddAction(Meetups.Demo);Ui.Toast("Calling a race meet");}
   if(Ui.Button(Ic.Camera,"Follow a race",quiet?null:Ui.Primary,36f))SimulationManager.instance.AddAction(Street.FollowNext);if(camStatus.Length>0&&Ui.Button(Ic.Close,"Stop following",Ui.Ghost,36f))ActionCamera.Clear();GUILayout.EndHorizontal();
   Stats(w,new[]{Street.Count.ToString(),Meetups.Count.ToString(),Pursuits.Count.ToString(),Math.Max(0,RaceEngine.Driving-RaceEngine.TrafficNow).ToString()},new[]{"RACES","RACE MEETS","CHASES","RACERS"},new[]{Ui.AccentHot,Ui.Info,Ui.Bad,Ui.Good});
   GUILayout.Label(meetStatus,Ui.Body);if(streetStatus.Length>0)GUILayout.Label(streetStatus,Ui.Small);if(camStatus.Length>0)GUILayout.Label("Camera: "+camStatus,Ui.Small);
   if(rows.Length>0){bool two=Ui.BeginCols(w,640f);float cw=Ui.ColWidth(w,two);Ui.Section("The race",Ic.Live);foreach(Row st in rows)Racer(st);Ui.NextCol(two);Ui.Section("The course",Ic.Route);MiniMap(cw);BetSlip(cw);Ui.EndCols(two);}
   else if(quiet)Ui.Empty(Ic.Flag,"No race on right now","Meets form on their own at night. Or press Race now on a route in Start a race.");
   RunBoard(w); // v17: a police chase run going now - its cars, its ways out from above (ChaseRuns.cs)
   if(rows.Length==0)BetSlip(w);
   if(calendar.Length>0||chases.Length>0){bool two=calendar.Length>0&&chases.Length>0&&Ui.BeginCols(w);if(chases.Length>0){Ui.BeginCard("Chases",Ic.Siren);foreach(string line in chases)GUILayout.Label(line,Ui.Body);Ui.EndCard();}Ui.NextCol(two);if(calendar.Length>0){Ui.BeginCard("Coming up",Ic.Clock);foreach(string l in calendar)GUILayout.Label(l,Ui.Body);Ui.EndCard();}Ui.EndCols(two);}
   if(Ui.Fold("Since the city loaded",Ic.Chart))
    Stats(w,new[]{Street.Finished.ToString(),Meetups.Total.ToString(),(Street.TrafficCrashes+Street.SoloCrashes).ToString(),Pursuits.Arrests.ToString(),Pursuits.Escapes.ToString(),Meetups.Busted.ToString(),Street.NitroShots.ToString(),Street.Drifts.ToString()},
     new[]{"RACES RUN","RACE MEETS","CRASHES","ARRESTS","ESCAPES","MEETS BUSTED","NITRO","DRIFTS"},new[]{Ui.Text,Ui.Info,Ui.Bad,Ui.Good,Ui.Warn,Ui.Bad,Ui.Info,Ui.AccentHot});
   GUILayout.Space(Ui.Px(8));if(Ui.Sure("Stop every race and call the police off","Stop them all?",null,32f,Ic.Stop))SimulationManager.instance.AddAction(delegate{Street.Clear();Pursuits.Clear();});}
  // v31: the car of a driver's card.
  static void Face(VehicleInfo v,float w,float h){Rect r=GUILayoutUtility.GetRect(Ui.Px(w),Ui.Px(h),GUILayout.Width(Ui.Px(w)),GUILayout.Height(Ui.Px(h)));if(Event.current.type!=EventType.Repaint)return;UiNeon.Portrait(r,Ui.S);Rect q=new Rect(r.x+Ui.Px(4),r.y+Ui.Px(2),r.width-Ui.Px(6),r.height-Ui.Px(4));if(v!=null)GarageWindow.Picture(q,v);else Ui.Icon(q,Ic.Car,Ui.Quiet);}
  // The model of a car a profile knows only by its short name (null: not loaded any more). Looked for once.
  static readonly Dictionary<string,VehicleInfo> byName=new Dictionary<string,VehicleInfo>();static bool byRead;
  static VehicleInfo ByName(string n){if(string.IsNullOrEmpty(n))return null;if(!byRead){byRead=true;byName.Clear();for(uint i=0;i<PrefabCollection<VehicleInfo>.LoadedCount();i++){VehicleInfo v=PrefabCollection<VehicleInfo>.GetLoaded(i);if(v!=null&&v.name!=null)byName[League.ShortName(v.name)]=v;}}VehicleInfo o;return byName.TryGetValue(n,out o)?o:null;}
  // One car of a race: its place, name and numbers, its health and nitro.
  void Racer(Row st){GUILayout.BeginHorizontal(Ui.Chip);if(Ui.Neon){Face(st.Model,78f,46f);GUILayout.Space(Ui.Px(8));}Ui.Place(st.Place);GUILayout.BeginVertical();
   GUILayout.Label(st.Name+(st.Who.Length>0?"  ·  "+st.Who:"")+(st.Finished?"  ·  finished":st.Laps>1?"  ·  lap "+st.Lap+" of "+st.Laps:""),Ui.Bold);if(st.Text.Length>0)GUILayout.Label(st.Text,Ui.Small);if(st.Cond.Length>0)GUILayout.Label(st.Cond,Ui.Small);
   if(st.Hp>=0f){GUILayout.BeginHorizontal();Ui.Meter(st.Hp<=0f?"WRECKED":"HP "+st.Hp.ToString("0"),st.Hp/100f,st.Hp>60f?Ui.Good:st.Hp>30f?Ui.Warn:Ui.Bad,64f);GUILayout.Space(Ui.Px(10));
    if(raceNitro){Ui.Meter(st.Boosting?"NITRO!":"NOS",st.Tank,st.Boosting?Ui.AccentHot:Ui.Info,44f);GUILayout.Space(Ui.Px(10));}
    if(st.Slipped){Color was=GUI.contentColor;GUI.contentColor=Ui.Warn;GUILayout.Label(st.Slip,Ui.Small,GUILayout.ExpandWidth(false));GUI.contentColor=was;}
    GUILayout.EndHorizontal();}
   GUILayout.EndVertical();GUILayout.FlexibleSpace();GUILayout.BeginVertical(GUILayout.ExpandWidth(false));GUILayout.Label(st.Along>=0f?st.Along.ToString("0")+" m":"",Ui.Muted);GUILayout.Label(st.Gap>=0f&&!st.Finished?"+"+st.Gap.ToString("0.0")+" s":st.LastLap>0f?"lap "+RaceNews.Clock(st.LastLap):"",Ui.Small);GUILayout.EndVertical();GUILayout.EndHorizontal();}

  // ---- settings: one tab per subject, every setting in one place only (v9; user: "make the UI way more organized ...
  // There shouldn't be any other panels that have the same options as another panel"). Routes, custom races and their
  // racers: the Race maker; which cars can race: the car picker. ----
  // the chase runs' line and numbers as the panel shows them, taken at the layout pass (the simulation changes them)
  string chaseStatus;int chaseRuns,runAway,runCaught,runWrecked;bool chaseOn; // (chaseOn: a run is going)
  void ChaseSnap(){if(chaseStatus!=null&&Event.current.type!=EventType.Layout)return;RunView going=Street.RunView;chaseOn=going!=null&&!going.Over;chaseStatus=Street.ChaseStatus??"";chaseRuns=Street.ChaseRuns;runAway=Street.RunAway;runCaught=Street.RunCaught;runWrecked=Street.RunWrecked;}
  // ---- Illegal Street Racing: the meets (v12: their own tab) ----
  void Meets(float w){ChaseSnap();bool two=Ui.BeginCols(w);
   Ui.BeginCard("Race meets",Ic.People);
   Meetups.PerTenMinutes=Ui.Slider("Meets in 10 minutes",Meetups.PerTenMinutes,0f,10f,Meetups.PerTenMinutes<=0f?"none":Meetups.PerTenMinutes.ToString("0.0"),"They gather at night, or at any time with day and night switched off.",1f);
   MeetCrowd.RealPeople=Ui.Switch(MeetCrowd.RealPeople,"Real people walk to the meet","People who live near it walk over and stand by the road, and the cars come once enough are there. Off: the cars come straight away and the crowd is only for show.");
   if(MeetCrowd.RealPeople)MeetCrowd.PeopleNeeded=Ui.IntSlider("The cars wait for",MeetCrowd.PeopleNeeded,5,60,"more than "+MeetCrowd.PeopleNeeded+" people","If fewer turn up in 5 minutes, the meet is off and they walk home.");
   Meetups.QuietRoutes=Ui.Switch(Meetups.QuietRoutes,"Race on quiet roads","A new route of 3 to 5 checkpoints near the meet where few people live: the edge of town, industry, the country. Off: a race to a far point across town.");
   Tracks.UseForMeets=Ui.Switch(Tracks.UseForMeets,"Use my routes too","Meets may also race on the routes you drew.");
   League.Formats=Ui.Switch(League.Formats,"Different kinds of races","Drag races down the meet's road, duels between rivals, pink slips (the loser's car is towed off), elimination circuits, and rally stages where there are dirt roads.");
   Meetups.Burnouts=Ui.Switch(Meetups.Burnouts,"Burnout contests between races");
   Meetups.Tourism=Ui.Switch(Meetups.Tourism,"Meets are an attraction","They add entertainment and draw tourists round them.");
   League.Betting=Ui.Switch(League.Betting,"Betting","Bet the city's money on a racer at the start line, on Live.");
   Ui.EndCard();Ui.NextCol(two);
   Ui.BeginCard("Races from the traffic lights",Ic.Road);
   Street.StoplightRate=Ui.Slider("Races in 10 minutes",Street.StoplightRate,0f,10f,Street.StoplightRate<=0f?"none":Street.StoplightRate.ToString("0.0"),"Two cars side by side at a red light race to a point 250 to 300 m on. Half as many by day. Needs the racing engine and the shortest roads switched on (Settings, Driving).",1f);
   Ui.EndCard();
   Ui.BeginCard("Police chases",Ic.Siren,chaseOn?"one is on now":null);
   Street.ChaseRate=Ui.Slider("Chases in 10 minutes",Street.ChaseRate,0f,10f,Street.ChaseRate<=0f?"none":Street.ChaseRate.ToString("0.0"),"Two to four cars in ordinary traffic run for it with the police behind them: no meet, no route, no finish line. Each drives until it gets away, is caught or wrecks. Getting away pays money and REP, more the longer it took. Needs a police station with cars to spare.",1f);
   Street.ChaseHeat=Ui.IntSlider("They start at heat",Street.ChaseHeat,1,5,Street.ChaseHeat.ToString(),"More police, and roadblocks and spike strips from heat 2.");
   Street.ChaseSplit=Ui.Switch(Street.ChaseSplit,"They split up at junctions","Each group has its own police behind it, and crew mates stay together. Off: they all go the same way.");
   GUILayout.BeginHorizontal();if(Ui.Button(Ic.Play,"Start a chase now",null,32f))SimulationManager.instance.AddAction(Street.RunNow);if(chaseOn&&Ui.Button(Ic.Camera,"Follow it",Ui.Primary,32f))SimulationManager.instance.AddAction(Street.FollowRun);GUILayout.EndHorizontal();if(chaseStatus.Length>0)GUILayout.Label(chaseStatus,Ui.Small);if(chaseRuns>0)GUILayout.Label("So far: "+PanelText.Many(chaseRuns,"chase")+", "+runAway+" got away, "+runCaught+" caught, "+runWrecked+" wrecked.",Ui.Small);
   Ui.EndCard();
   Ui.BeginCard("Right now",Ic.Clock);GUILayout.Label(meetStatus,Ui.Body);foreach(string l in calendar)GUILayout.Label(l,Ui.Small);if(Ui.Button(Ic.People,"Start a meet nearby",null,32f))SimulationManager.instance.AddAction(Meetups.Demo);Ui.EndCard();
   Ui.EndCols(two);}
  // ---- the Race maker, one for each street section (v13; user: "add the "Race Maker" option to each of the tabs for
  // Illegal street racing and RaceWay Lab with their unique and specific options for those sections. For example, the
  // race maker for Illegal street racing would have the police settings, but not the Legal Street racing, because it's
  // a LEGAL race, so police wouldn't even need to be involved"). The routes are shared; what a race on them is depends on
  // the section it's raced from (RaceEditor.Section). The RaceWay Lab's own is RaceWayLab's (venues).
  // v20: the routes first, each with its Race now; how the race is set up is folded under them, in a line. ----
  bool allRoutes;const int FewRoutes=6;
  void RaceMaker(float w,int section){RaceEditor.Create(section);
   Track[] all=Tracks.All;if(all.Length==0)Ui.Empty(Ic.Route,"No routes yet","Press New route, then click roads on the map: the start first, then the checkpoints.");
   int n=allRoutes?all.Length:Math.Min(all.Length,FewRoutes+1);if(n==FewRoutes+1&&all.Length>n)n=FewRoutes;bool two=n>1&&Ui.BeginCols(w,660f);float cw=Ui.ColWidth(w,two);
   for(int i=0;i<n;i+=two?2:1)RaceEditor.Card(all[i],section,cw,false);if(two){Ui.NextCol(true);for(int i=1;i<n;i+=2)RaceEditor.Card(all[i],section,cw,false);}Ui.EndCols(two);
   if(n<all.Length){if(Ui.Button(Ic.Down,"Show all "+all.Length+" routes",Ui.Ghost,30f))allRoutes=true;}
   if(makerStatus.Length>0)GUILayout.Label(makerStatus,Ui.Small);
   if(Ui.Fold("Race set-up",Ic.Gear,false,RaceEditor.SetupLine(section))){Ui.BeginCard();RaceEditor.Setup(section,w-Ui.Px(28));Ui.EndCard();}
   if(Ui.Fold("Drive one of the cars yourself",Ic.Wheel,false,RaceEditor.PlayerLine())){Ui.BeginCard();RaceEditor.Player(w-Ui.Px(28));Ui.EndCard();}
   GUILayout.BeginHorizontal();bool mine=RaceEditor.Open&&RaceEditor.Section==section;if(Ui.Button(Ic.PopOut,mine?"Close the Race maker window":"Race maker window",null,34f)){if(mine)RaceEditor.Open=false;else RaceEditor.OpenFor(section);}Ui.Tip("The same in a small window of its own, to keep open beside the city: change routes, watch the police at work.");
   if(Ui.Button(Ic.Car,GarageWindow.Open?"Close the car list":"Choose the cars",null,34f)){GarageWindow.ClassMode=-1;GarageWindow.Open=!GarageWindow.Open;}Ui.Tip("Which cars can race, with pictures.");GUILayout.EndHorizontal();}
  // ---- how every race drives (street, the Race maker's and the RaceWay's) ----
  void Racing(float w){
   if(Ui.Fold("Drivers and cars",Ic.Wheel,true)){bool two=Ui.BeginCols(w);
    Ui.BeginCard("The drivers",Ic.People);
    RaceDriver.Reckless=Mathf.Round(Ui.Slider("Recklessness",RaceDriver.Reckless,0f,2f,RaceDriver.Reckless<=0f?"clean":RaceDriver.Reckless.ToString("0.0")+"x","How rough they are: they lean on rivals door to door, tap the car ahead, squeeze through closer, brake later and carry more speed through the bends.",1.5f)*10f)/10f;
    RaceDriver.Freedom=Mathf.Round(Ui.Slider("How loose the cars are",RaceDriver.Freedom,0f,2f,RaceDriver.Freedom<=0f?"planted":RaceDriver.Freedom.ToString("0.0")+"x","Handling freedom: the faster into a bend, the more they slide, push wide or snap loose, and drift it through. 0 keeps them planted.",1f)*10f)/10f;
    RaceEngine.CatchUp=Mathf.Round(Ui.Slider("Catch-up",RaceEngine.CatchUp,0f,3f,RaceEngine.CatchUp<=0f?"off":RaceEngine.CatchUp.ToString("0.0")+"x","How much harder the back of the field pushes to close the gaps.",1f)*10f)/10f;
    RaceDriver.NitroEnabled=Ui.Switch(RaceDriver.NitroEnabled,"Nitro","Racers fill a tank by drifting, slipstreaming and near misses, and fire it on the straights. Fired too close to a bend, they can't brake in time.");
    RaceDriver.HandbrakeTurns=Ui.Switch(RaceDriver.HandbrakeTurns,"Handbrake turns","Drifters swing round hairpins on the handbrake when no other car is close.");
    RaceDriver.Touches15=Ui.Switch(RaceDriver.Touches15,"Human reactions","They notice a car that has just come into view a moment late, steer a little off, and at night see only as far as their headlights reach (90 m, less in the spray of a wet road).");
    Ui.EndCard();Ui.NextCol(two);
    Ui.BeginCard("The cars",Ic.Car);
    CarSetup.TopScale=Mathf.Round(Ui.Slider("Top speed",CarSetup.TopScale,.8f,2f,CarSetup.TopScale.ToString("0.00")+"x","Every racer's top speed, times this. From the next race.",1.25f)*20f)/20f;
    RaceDriver.DamageLevel=Mathf.Round(Ui.Slider("Car damage",RaceDriver.DamageLevel,0f,2f,RaceDriver.DamageLevel<=0f?"off":RaceDriver.DamageLevel.ToString("0.0")+"x","Rubbing and kerb scrapes are free. Real smashes cost health: smoke at 30%, thick smoke at 60%, fire at 75%, wrecked at 100%.",1f)*10f)/10f;
    CarPhysics.Hills=Mathf.Round(Ui.Slider("Hills",CarPhysics.Hills,0f,2f,CarPhysics.Hills<=0f?"flat":CarPhysics.Hills.ToString("0.0")+"x","How hard a hill pulls: weak cars slow down going up, heavy ones run past their top speed going down. 1 is real gravity.",1f)*10f)/10f;
    if(CarPhysics.Real14)CarPhysics.Wind=Ui.Slider("Wind",CarPhysics.Wind,0f,12f,CarPhysics.Wind<.5f?"calm":(CarPhysics.Wind*3.6f).ToString("0")+" km/h","Gusts push the cars sideways, more on open roads.",3f);
    Ui.EndCard();Ui.EndCols(two);}
   if(Ui.Fold("Crashes and dents",Ic.Bolt)){bool two=Ui.BeginCols(w);Ui.BeginCard();
    Crumple.On=Ui.Switch(Crumple.On,"Dents and crumpling","Hits push the bodywork in where they land: dented doors, folded noses, crushed roofs. Wings and exhausts come off, a crushed nose loses its headlights. For racers, police cars, the traffic they hit and the city's own crashes.");
    if(Crumple.On){Crumple.Strength=Ui.Slider("Dent depth",Crumple.Strength,.25f,2f,Crumple.Strength.ToString("0.0")+"x","How deep the dents look. The damage and the parts that come off go by the hit itself.",1f);
     Crumple.Mechanics=Ui.Switch(Crumple.Mechanics,"Dents cost performance","A crushed nose runs hot and drags, a caved-in side pulls the car that way, a crushed tail loses its nitro. A few percent of a lap at the worst. Off: dents are only looks.");}
    Ui.EndCard();Ui.NextCol(two);Ui.BeginCard();
    CarContact.Real15=Ui.Switch(CarContact.Real15,"Real car-to-car contact","A big smash hardly bounces, a low car tips a tall one, wheels snag side by side and bumpers lock nose to tail.");
    RaceEngine.Damage15=Ui.Switch(RaceEngine.Damage15,"Bent wheels and slow punctures","A hurt corner bends its wheel, so the car pulls and shakes. A knock on a wheel can start a slow puncture.");
    RoadCollision.On=Ui.Switch(RoadCollision.On,"Solid buildings","Racers can hit the buildings along the road. Lamp posts, signs, trees and parked cars are never solid. From the next race.");
    Ui.EndCard();Ui.EndCols(two);}
   if(Ui.Fold("Realism",Ic.Gauge)){bool two=Ui.BeginCols(w);Ui.BeginCard();
    CarPhysics.Real14=Ui.Switch(CarPhysics.Real14,"Extra realism","Tyres that take a moment to grip and get flat spots after a lock-up, steering geometry, downforce, thinner air up high, engines that run hot, clutch slip at the start, the rev limiter, and the wind.");
    RaceCourse.SmoothRoads=RaceCourse.RoadRealism=Ui.Switch(RaceCourse.RoadRealism,"Realistic roads","Smoothed road shapes, banked highway bends, grip by road type, polished braking zones, drains and manholes.");
    Ui.EndCard();Ui.NextCol(two);Ui.BeginCard();
    RaceEngine.TrafficOn=Ui.Switch(RaceEngine.TrafficOn,"Traffic near a race drives for real","City cars within 110 m of a racer use the same physics: real braking distances, swerves, spins and crashes. The game takes them back at the junction or when the race has gone.");
    RaceEngine.Noise=Ui.Switch(RaceEngine.Noise,"Racers make noise","They show on the city's noise map.");
    RaceEngine.RoadWear=Ui.Switch(RaceEngine.RoadWear,"Sliding tyres wear the roads","Road crews come out to fix them.");
    Ui.EndCard();Ui.EndCols(two);}
   if(Ui.Fold("The racing engine and its routes",Ic.Route)){Ui.BeginCard();
    RaceEngine.Enabled=Ui.Switch(RaceEngine.Enabled,"Racing engine","The racers drive with car physics: weight, suspension, tyres, power and brakes. Off: the game's own car AI drives them.");
    Street.StrictRoute=Ui.Switch(Street.StrictRoute,"Racers keep to the route","Only for races without the racing engine, which always keeps to the course. Off: they may leave it.");
    RoutePlanner.Shortest=Ui.Switch(RoutePlanner.Shortest,"Shortest roads between checkpoints","Off: the game's fastest routes, which may go round by faster roads.");
    RaceBranches.Enabled=Ui.Switch(RaceBranches.Enabled,"Different ways between checkpoints","Where the road splits and the ways meet again before the next checkpoint, each racer picks its own, again on every lap. Places and gaps still go by the main course.");
    ShortcutWork.Page();
    RaceCourse.Discipline=Mathf.Round(Ui.Slider("Lane discipline",RaceCourse.Discipline,0f,1f,(int)(RaceCourse.Discipline*100)+"%","0% uses the whole road; 100% keeps to its own side of two-way roads, except to overtake.",.35f)*20f)/20f;
    Ui.EndCard();}
   if(!Ui.Finding&&Ui.Fold("Counters",Ic.Chart)){Stats(w,new[]{RaceEngine.Bumps.ToString(),RaceEngine.WallHits.ToString(),RaceEngine.Recoveries.ToString(),RaceEngine.Gaps.ToString(),RaceEngine.Waits.ToString(),RaceEngine.Jumps.ToString(),
     RaceEngine.Mistakes.ToString(),RaceEngine.Boosts.ToString(),RaceEngine.NearMisses.ToString(),RaceEngine.TrafficWrecked.ToString(),RaceEngine.RacersWrecked.ToString(),
     Street.StoplightDrags.ToString(),RaceEngine.CameraFlashes.ToString(),RaceEngine.Handbrakes.ToString(),RaceEngine.BigAirs.ToString(),RaceEngine.SpikeFlats.ToString(),RaceEngine.RoadWorn.ToString(),Meetups.Scattered.ToString(),Meetups.Contests.ToString(),RaceDriver.Leans.ToString(),RaceDriver.Taps.ToString(),RaceDriver.Passes.ToString(),RaceDriver.Moments.ToString(),RaceDriver.Escapes.ToString(),
     RaceEngine.TrafficNow.ToString(),RaceEngine.TrafficTaken.ToString(),RaceBranches.Built.ToString(),RaceBranches.Taken.ToString(),Crumple.Cars.ToString(),Crumple.Unreadable.ToString()},
    new[]{"BUMPS","KERB HITS","PUT BACK","GAP MOVES","WAITS","JUMPS","MISTAKES","NITRO BOOSTS","NEAR MISSES","TRAFFIC WRECKED","RACERS WRECKED","STOPLIGHT DRAGS","CAMERA FLASHES","HANDBRAKE TURNS","BIG AIR","SPIKED","ROAD WEAR","LOOKOUTS","BURNOUTS","DOOR TO DOOR","BUMPER TAPS","FORCED PASSES","LOOSE MOMENTS","TURNED ROUND","TRAFFIC ON IT NOW","TRAFFIC SO FAR","OTHER WAYS LAID","OTHER WAYS TAKEN","CARS WITH DENTS","PARTS WITHOUT DENTS"},
    new[]{Ui.Warn,Ui.Warn,Ui.Bad,Ui.Info,Ui.Dim,Ui.Good,Ui.Warn,Ui.Info,Ui.AccentHot,Ui.Bad,Ui.Bad,Ui.AccentHot,Ui.Bad,Ui.Info,Ui.Good,Ui.Bad,Ui.Dim,Ui.Warn,Ui.AccentHot,Ui.Warn,Ui.Warn,Ui.AccentHot,Ui.Warn,Ui.Info,Ui.Info,Ui.Dim,Ui.Dim,Ui.Dim,Ui.Warn,Ui.Dim});
    Ui.Hint("Since the city loaded. Mistakes and crashes come from each racer's car and driver: a car that handles badly, an aggressive or nervous driver, a rival close by, the wet.");}}
  // Drawn at the top of Looks: effect quality, less flashing (Ui controls only: the search looks through them too).
  public static Action EffectOptions=FxQ.Options;
  void Style(float w){
   if(EffectOptions!=null){Ui.BeginCard("Effects",Ic.Star);EffectOptions();Ui.EndCard();}
   bool two=Ui.BeginCols(w);
   Ui.BeginCard("The cars",Ic.Car);
   RaceFx.Underglow=Ui.Switch(RaceFx.Underglow,"Neon underglow");
   RaceFx.Skids=Ui.Switch(RaceFx.Skids,"Skid marks");
   RaceFx.ColorSmoke=Ui.Switch(RaceFx.ColorSmoke,"Tyre smoke in the racer's colours");
   RaceFx.Trails=Ui.Switch(RaceFx.Trails,"Light trails at night","Red streaks off the tail lights of the car the camera follows.");
   Street.SignaturePaint=Ui.Switch(Street.SignaturePaint,"Racers wear their own colours","Their crew's colours, while they race.");
   RacerKits.On=Ui.Switch(RacerKits.On,"Body kits","Racers' cars wear their own mix: a rear wing, a supercharger through the bonnet, big wheels, a splitter and diffuser, side skirts.");
   if(RacerKits.On)RacerKits.Chance=Ui.IntSlider("Racers with a body kit",RacerKits.Chance,10,100,RacerKits.Chance+"%");
   Ui.EndCard();
   Ui.BeginCard("At the start and the finish",Ic.Flag);
   RaceShow.CountdownOn=Ui.Switch(RaceShow.CountdownOn,"Countdown numbers","Off: no 3-2-1-GO, only the flares going up and down.");
   MeetupVisuals.StartLights=Ui.Switch(MeetupVisuals.StartLights,"Start lights","The red and green lights over the start line.");
   MeetupVisuals.FinishArch=Ui.Switch(MeetupVisuals.FinishArch,"Finish arch","The checkered arch with red flares over a sprint's finish.");
   RaceFx.Celebrate=Ui.Switch(RaceFx.Celebrate,"Fireworks and confetti for the winner");
   Ui.EndCard();Ui.NextCol(two);
   Ui.BeginCard("On screen",Ic.Eye);
   RaceShow.Hud=Ui.Switch(RaceShow.Hud,"Dashboard for the followed car","Speed, place, laps and the car's state, with a map of the course.");
   RaceShow.Ticker=Ui.Switch(RaceShow.Ticker,"Race ticker","The line of news along the screen.");
   RaceShow.ShowResults=Ui.Switch(RaceShow.ShowResults,"Results after each race");
   RaceShow.PopupsOn=Ui.Switch(RaceShow.PopupsOn,"Words over the cars","Near misses, drifts, big jumps, overtakes.");
   RacerMode.CityMarks=Ui.Switch(RacerMode.CityMarks,"Arrows over the racers","Over every car in a race, in the racer's colour; the leader's is gold.");
   RaceShow.Markers=Ui.Switch(RaceShow.Markers,"Danger and battle marks","A warning with the distance over wrecks ahead of the car on screen, and a sign over the closest fights.");
   RaceShow.Director=Ui.Switch(RaceShow.Director,"TV director camera","Follows the races by itself: overtakes, dives, crashes and the closest battle. Keys: \\ turns it on or off, [ and ] go to the car ahead and behind.");
   Ui.EndCard();
   Ui.BeginCard("News",Ic.Info);StreetNews.Enabled=Ui.Switch(StreetNews.Enabled,"Chirper posts about races and chases");Ui.EndCard();
   Ui.EndCols(two);}
  void Police(float w){bool two=Ui.BeginCols(w);
   Ui.BeginCard("How a race gets noticed",Ic.Eye);
   GUILayout.Label("Chance that someone calls the police",Ui.Bold);Street.ReportMode=Ui.Tabs(Street.ReportMode,new[]{"I choose it","By how busy the area is"});
   if(Street.ReportMode==0)Street.ReportChance=Ui.IntSlider("Chance",Street.ReportChance,0,100,Street.ReportChance+"%",null,60);
   else{Ui.Hint("Busier places get more calls. The people living, working and visiting along the course add up to 45%, the noise up to 25%, full roads up to 25%. A fifth less at night; always between 2% and 95%.");
    if(lastArea.Length>0)GUILayout.Label("Last race: "+lastArea,Ui.Small);if(Ui.Button(Ic.Search,"Check the area under the camera",null,30f))Street.CheckCamera();if(cameraArea.Length>0)GUILayout.Label(cameraArea,Ui.Small);}
   Street.DetectionRadius=Ui.Slider("Patrols spot racers within",Street.DetectionRadius,20f,250f,(int)Street.DetectionRadius+" m","A patrol car sees a racer in front of it this far off with nothing in between, or one right beside it. It gives chase and calls the nearby cars and stations.",80f);
   RaceEngine.SpeedCameras=Ui.Switch(RaceEngine.SpeedCameras,"Speed cameras","On each race's fastest straight. Racers past "+(int)RaceEngine.CameraKmh+" km/h are fined, and the police may hear of the race sooner.");
   Street.Undercover=Ui.Switch(Street.Undercover,"Undercover officers","Now and then a racer at a meet is one: everyone is caught at the finish.");
   Meetups.Lookouts=Ui.Switch(Meetups.Lookouts,"Lookouts at meets","When a patrol comes within 350 m, the meet mostly scatters before it gets there.");
   League.Fines=Ui.Switch(League.Fines,"Fines for caught racers","Arrested racers pay into the city budget.");
   Ui.EndCard();Ui.NextCol(two);
   Ui.BeginCard("In a chase",Ic.Siren,chases.Length>0?PanelText.Many(chases.Length,"chase")+" now":null);
   Ui.Hint("A chase ends with an arrest, or when the racer stays out of sight for long enough.");
   Pursuits.PatrolLimit=Ui.IntSlider("Police cars at heat 1",Pursuits.PatrolLimit,2,4,Pursuits.PatrolLimit.ToString(),"One more for every heat level, up to 8.");
   Pursuits.SightDistance=Ui.Slider("They see this far",Pursuits.SightDistance,40f,400f,(int)Pursuits.SightDistance+" m",null,PursuitRules.DefaultSight);
   Pursuits.EvadeSeconds=Ui.Slider("Out of sight this long to escape",Pursuits.EvadeSeconds,5f,60f,(int)Pursuits.EvadeSeconds+" s","2 seconds more for every heat level.",PursuitRules.DefaultEvade);
   Ui.EndCard();
   Ui.BeginCard("What they may do",Ic.Bolt);
   Pursuits.EngineUnits=Ui.Switch(Pursuits.EngineUnits,"Drive like the racers","The same car physics and driving: they cut through to get ahead, shove, box in and block. Off: the game drives them.");
   Pursuits.Pit=Ui.Switch(Pursuits.Pit,"PIT moves and shoves","A tap on the rear corner spins a racer round, a lean from alongside pushes it off its line.");
   Pursuits.TurnBacks=Ui.Switch(Pursuits.TurnBacks,"Turn round after a racer","A police car that a racer has just passed the other way turns there and then, across a wide road or an open median, instead of at the next junction.");
   Pursuits.Spikes=Ui.Switch(Pursuits.Spikes,"Spike strips","From heat 2.");
   Pursuits.UseChopper=Ui.Switch(Pursuits.UseChopper,"Police helicopter","From heat 2, from your nearest police helicopter depot with one free. It keeps the racer in sight from above, except in tunnels, and drops spike strips ahead of it.");
   Ui.EndCard();Ui.EndCols(two);
   if(pursuitStatus.Length>0)GUILayout.Label(pursuitStatus,Ui.Small);
   if(Ui.Fold("Counters",Ic.Chart))Stats(w,new[]{Pursuits.Arrests.ToString(),Pursuits.Escapes.ToString(),Street.Reports.ToString(),Street.Spotted.ToString(),Pursuits.Blocks.ToString(),Street.AvoidedBlocks.ToString(),Pursuits.Joined.ToString(),Pursuits.Shoves.ToString(),Pursuits.Pits.ToString(),StreetSpikes.Laid.ToString(),Pursuits.SpikeHits.ToString(),Pursuits.ChopperDrops.ToString(),Pursuits.TurnedBack.ToString(),Pursuits.CrossedOver.ToString(),Accidents.Cleared+"/"+Accidents.Reported},
    new[]{"ARRESTS","ESCAPES","REPORTS","RACES SPOTTED","ROADBLOCKS","DODGED","CARS JOINED","SHOVES","PITS","SPIKES LAID","SPIKE HITS","CHOPPER DROPS","TURNED ROUND","CROSSED OVER","WRECKS CLEARED"},new[]{Ui.Good,Ui.Warn,Ui.Info,Ui.Info,Ui.Bad,Ui.Warn,Ui.Info,Ui.Warn,Ui.Bad,Ui.Info,Ui.Bad,Ui.Info,Ui.Info,Ui.Info,Ui.Good});}
  // ---- the league: the season, the Blacklist, records, bets ----
  void LeagueTab(float w){bool two=Ui.BeginCols(w);float cw=Ui.ColWidth(w,two);
   Ui.BeginCard("The Blacklist",Ic.Trophy);if(black.Length==0)Ui.Hint("The city's most wanted racers. They earn REP for wins, podiums, overtakes and drifting; crashes and arrests cost it.");
   for(int i=0;i<black.Length;i++){Profile p=black[i];uint key=p.Key;GUILayout.BeginHorizontal();if(Ui.Neon){Face(ByName(p.Car),78f,46f);GUILayout.Space(Ui.Px(8));}Ui.Pill("#"+(i+1),i==0?Ui.Bad:Ui.Quiet);GUILayout.BeginVertical();GUILayout.Label(p.Full,Ui.Bold);if(Ui.Neon)Ui.Meter("REP",p.Rep/(float)Math.Max(1,black[0].Rep),Ui.Accent,Ui.TextScale>1.2f?60f:90f);
    GUILayout.Label(PanelText.Many(p.Wins,"win")+" in "+PanelText.Many(p.Races,"race")+(p.Crew>0?", "+League.CrewName(p.Crew):"")+(p.Car.Length>0?", "+p.Car:""),Ui.Small);GUILayout.EndVertical();GUILayout.FlexibleSpace();GUILayout.Label(p.Rep+" REP",Ui.Body,GUILayout.ExpandWidth(false));
    if(Ui.IconButton(card==key?Ic.Up:Ic.Down,card==key?"Close":"More about "+p.Full,28f))wantCard=card==key?0u:key;GUILayout.EndHorizontal();if(card==key)Card(p);}
   Ui.EndCard();
   Ui.BeginCard("Season "+League.SeasonNo,Ic.Star,"race "+League.SeasonRace+" of "+League.SeasonLength);
   if(season.Length==0)Ui.Hint("No points yet this season. The first ten of every race score 25, 18, 15, 12, 10, 8, 6, 4, 2 and 1.");
   for(int i=0;i<season.Length&&i<10;i++)Line(i+1,season[i].Full,null,season[i].Points+" pts");Ui.EndCard();
   Ui.BeginCard("Crews",Ic.People);if(crews.Length==0)Ui.Hint("Most racers ride with a crew, and crews race each other at the meets.");
   for(int i=0;i<crews.Length;i++)Line(i+1,crews[i].Name,PanelText.Many(crews[i].Members,"racer")+", "+PanelText.Many(crews[i].Wins,"win")+", "+crews[i].Rep+" REP",crews[i].Points+" pts");Ui.EndCard();
   Ui.NextCol(two);
   Ui.BeginCard("The scene",Ic.Bolt);Stats(cw-Ui.Px(28),new[]{League.Races.ToString(),((int)League.Hype)+"%",RaceNews.Money(League.Winnings),RaceNews.Money(League.FinesTaken)},new[]{"RACES","HYPE","YOUR BETS","FINES"},new[]{Ui.Text,Ui.AccentHot,League.Winnings>=0?Ui.Good:Ui.Bad,Ui.Info},2);
   Ui.Hint("Close finishes, overtakes, records and crashes raise the hype, and hype brings bigger crowds to the meets.");Ui.EndCard();
   Ui.BeginCard("Track records",Ic.Clock);if(recs.Length==0)Ui.Hint("Race a route to set its first records.");
   for(int k=0;k<recs.Length;k++){TrackRecord t=recs[k];GUILayout.Label(t.Route,Ui.Bold);int has=k<recShows.Length?recShows[k]:0; /* (a first time set while the page is drawn waits for the next layout) */if((has&1)!=0)GUILayout.Label("Race over "+PanelText.Many(t.Laps,"lap")+": "+RaceNews.Clock(t.Race)+", "+t.RaceHolder,Ui.Small);if((has&2)!=0)GUILayout.Label("Lap: "+RaceNews.Clock(t.Lap)+", "+t.LapHolder,Ui.Small);
    Board[] top=k<tops.Length?tops[k]:new Board[0];if(top.Length>0&&Ui.Fold(t.Route+": fastest laps"))for(int i=0;i<top.Length;i++)GUILayout.Label((i+1)+". "+RaceNews.Clock(top[i].Time)+"  "+top[i].Name+(top[i].Car.Length>0?" ("+top[i].Car+")":""),Ui.Small);}Ui.EndCard();
   Ui.BeginCard("All-time records",Ic.Gauge);if(alltime.Length==0)Ui.Hint("The fastest, the biggest drift, the longest jump, the hardest hit, the quickest drag, the longest winning streak.");
   foreach(Feat f in alltime)Line(0,f.Title,f.Name+(f.Car.Length>0?", "+f.Car:""),League.Show(f));Ui.EndCard();
   Ui.BeginCard("Hall of Fame",Ic.Star);if(legends.Length==0)Ui.Hint("Retired greats, with five wins or a title, are remembered here.");
   foreach(Legend l in legends)Line(0,l.Name+(l.Crew.Length>0?", "+l.Crew:""),PanelText.Many(l.Wins,"win")+(l.Titles>0?", "+PanelText.Many(l.Titles,"title"):"")+" in "+PanelText.Many(l.Races,"race")+(l.Car.Length>0?", "+l.Car:""),l.Rep+" REP");Ui.EndCard();
   Ui.EndCols(two);}
  // A line of a table: the place (0: none), a name with small words under it, a number on the right.
  static void Line(int place,string name,string small,string right){GUILayout.BeginHorizontal();if(place>0)Ui.Place(place);GUILayout.BeginVertical();GUILayout.Label(name,Ui.Bold);if(small!=null)GUILayout.Label(small,Ui.Small);GUILayout.EndVertical();GUILayout.FlexibleSpace();GUILayout.Label(right,Ui.Body,GUILayout.ExpandWidth(false));GUILayout.EndHorizontal();}
  // A racer's profile card.
  static void Card(Profile p){GUILayout.BeginVertical(Ui.Chip);
   GUILayout.Label(p.Full+(p.Crew>0?"  ·  "+League.CrewName(p.Crew):"  ·  no crew")+(p.Races<3?"  ·  rookie":p.Races>=25?"  ·  veteran":""),Ui.Bold);
   GUILayout.Label((p.Car.Length>0?p.Car+"  ·  ":"")+(p.Stage>0?"Stage "+p.Stage+" tune":"stock")+"  ·  ₡"+p.Cash.ToString("N0")+" in the bank",Ui.Small);
   GUILayout.Label(p.Races+" races: "+p.Wins+" wins, "+p.Podiums+" podiums, "+p.Dnfs+" DNFs ("+p.Crashes+" crashes), "+p.Busts+" busts"+(p.Titles>0?", "+p.Titles+" titles":"")+(p.Streak>1?"  ·  "+p.Streak+" wins in a row":""),Ui.Small);
   GUILayout.Label("Best: "+(p.TopSpeed*3.6f).ToString("0")+" km/h, "+((int)p.BestDrift).ToString("N0")+" drift points"+(p.LongestAir>0f?", "+p.LongestAir.ToString("0.0")+" s in the air":""),Ui.Small);
   string got="";for(int i=0;i<League.Feats.Length;i++)if((p.Achieve>>i&1)!=0)got+=(got.Length>0?", ":"")+League.Feats[i];GUILayout.Label(got.Length>0?"Achievements: "+got:"No achievements yet",Ui.Small);
   GUILayout.EndVertical();}
  // The bet slip: the meet lining up nearest the camera.
  void BetSlip(float w){if(bet!=null){Ui.Section("Your bet",Ic.Cash);GUILayout.BeginHorizontal(Ui.Chip);GUILayout.Label(RaceNews.Money(bet.Amount)+" on "+bet.Name+" at "+bet.Odds.ToString("0.0")+" to 1",Ui.Body);GUILayout.FlexibleSpace();
    if(Ui.Sure("Cancel","Cancel the bet?",null,28f,Ic.Close,true))SimulationManager.instance.AddAction(League.Cancel);GUILayout.EndHorizontal();return;}
   if(grid.Length<2)return;Ui.Section("Place a bet",Ic.Cash);Ui.Hint("With the city's money. It pays the odds if your racer wins.");
   for(int i=0;i<grid.Length;i++){ushort car=grid[i];float o=odds[i];int meet=betMeet;GUILayout.BeginHorizontal(Ui.Chip);GUILayout.Label(gridNames[i],Ui.Bold);GUILayout.FlexibleSpace();GUILayout.Label(o.ToString("0.0")+" to 1",Ui.Muted,GUILayout.ExpandWidth(false));
    if(GUILayout.Button("₡1,000",GUILayout.ExpandWidth(false)))SimulationManager.instance.AddAction(delegate{League.Place(car,100000,o,meet);});
    if(GUILayout.Button("₡10,000",GUILayout.ExpandWidth(false)))SimulationManager.instance.AddAction(delegate{League.Place(car,1000000,o,meet);});GUILayout.EndHorizontal();}}
  // The minimap: the course from above and the cars on it.
  UiMap map;Vector2[][] mapWays;object mapFrom;
  void MiniMap(float w){if(mapLine.Length<2){Ui.Hint("The course is shown here once the race has one.");return;}float h=Ui.Px(230);Rect r=GUILayoutUtility.GetRect(w,h,GUILayout.ExpandWidth(true),GUILayout.Height(h));if(Event.current.type!=EventType.Repaint)return;
   Ui.Fill(r,Ui.Px(8),Ui.Sunk);if(mapFrom!=(object)mapLine){mapFrom=mapLine;List<Vector2> l=new List<Vector2>(mapLine);if((l[0]-l[l.Count-1]).sqrMagnitude<3600f)l.Add(l[0]);mapWays=new[]{l.ToArray()};} /* (a circuit: joined up) */
   if(map!=null&&map.Glow!=Ui.Neon){map.Free();map=null;}if(map==null)map=new UiMap{Glow=Ui.Neon};if(!map.Set(mapLine,mapWays,(int)r.width,(int)r.height,Ui.Px(16)))return;if(map.Glow)map.Draw(r,Ui.AccentHot);else map.Draw(r);float q=Ui.Px(5);Vector2 s=map.At(r,mapLine[0],q);Ui.Fill(new Rect(s.x-q,s.y-q,2f*q,2f*q),q,Color.white);
   for(int i=mapDots.Length-1;i>=0;i--){MapDot d=mapDots[i];Vector2 p=map.At(r,d.At,q);float k=Ui.Px(8);Color c=d.Place<=3?Ui.PlaceColour(d.Place):Ui.Info;Ui.Fill(new Rect(p.x-k-1f,p.y-k-1f,2f*k+2f,2f*k+2f),k+1f,Ui.Sunk);Ui.Fill(new Rect(p.x-k,p.y-k,2f*k,2f*k),k,c);Ui.Write(new Rect(p.x-k,p.y-k,2f*k,2f*k),d.Place.ToString(),Ui.Num,UiArt.DarkText(c)?Ui.Sunk:Color.white);}}

  // Stats in as many columns as fit.
  static void Stats(float w,string[] values,string[] captions,Color[] colours,int most=4){int cols=Ui.Columns(w,118f,most);float cw=(w-Ui.Px(10)*cols)/cols;
   for(int i=0;i<values.Length;i++){if(i%cols==0)GUILayout.BeginHorizontal();Ui.Stat(values[i],captions[i],colours[i],cw);if(i%cols==cols-1||i==values.Length-1)GUILayout.EndHorizontal();}}
  static string Name(ushort car){string n=VehicleManager.instance.GetVehicleName(car);return string.IsNullOrEmpty(n)?"Car "+car:n;}
 }
}
