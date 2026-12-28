using System;
using System.Collections.Generic;
using UnityEngine;
namespace CitiesStreetRacing {
 // The police under test (v10 2026-10-31; user: "Now let's focus on the police AI. Add a way to test it with the race
 // maker"). The Race maker can put the police on a race from the moment the flare drops - at a chosen heat, with a
 // chosen number of units on each racer - and racers made for the race can be chased too (no driver to arrest: caught,
 // the car is impounded). Units short in the area are made on the road behind the start, belonging to the nearest
 // police station. What every unit is doing (its job, where it is heading) and every suspect's state are published for
 // the test view (RaceOverlay, RaceEditor), with a log of what happened.
 public struct UnitView {public ushort Id,Suspect;public int Job,Role;public Vector3 Aim;}
 public struct SuspectView {public ushort Id;public int Heat;public bool Seen,Foot,Blown;public float Searching,EvadeTime;public Vector3 LastSeen,BlockAt;
  // v17 (a chase run's HUD strip and its ticker): a car of a chase run; a unit has seen it at some time; its units are
  // still on their way (none has seen it yet, and it is not searched for); a roadblock stands ahead of it; an air unit
  // is over it; its units now, and how many of them it has put out of the chase.
  public bool Run,Met,Inbound,Block,Air;public int Units,UnitsLost;}
 public static partial class Pursuits {
  public const int JobLead=0,JobChase=1,JobToBlock=2,JobBlock=3,JobSearch=4,JobFoot=5,JobWreck=6;
  public static readonly string[] Jobs={"LEAD","CHASING","TO ROADBLOCK","ROADBLOCK","SEARCHING","ON FOOT","TO THE WRECK","GOING FOR THE PIT","ALONGSIDE TO SHOVE","ROLLING ROADBLOCK","BOXING IN","CUTTING THROUGH"}; // (7-11: units on the racing engine, PoliceDrive.cs)
  public static volatile UnitView[] UnitViews=new UnitView[0];public static volatile SuspectView[] SuspectViews=new SuspectView[0];
  public static volatile bool TestRunning; // a Race maker police test is on (the test view shows then, or with the Race maker open)

  // ---- the police log (newest first) ----
  static readonly string[] log=new string[40];static int logHead;public static volatile string[] Log=new string[0];
  internal static void Note(string what){lock(log){log[logHead%log.Length]=((int)Clock/60)+":"+((int)Clock%60).ToString("00")+"  "+what;logHead++;int n=Math.Min(logHead,log.Length);string[] o=new string[n];for(int i=0;i<n;i++)o[i]=log[(logHead-1-i)%log.Length];Log=o;}}
  internal static void ClearLog(){lock(log){logHead=0;Array.Clear(log,0,log.Length);Log=new string[0];}}

  // ---- units for the test ----
  // A patrol car free to join a chase (as Recruit takes them).
  static bool Free(ushort i,ref Vehicle v){return !patrols.ContainsKey(i)&&(v.m_flags&(Vehicle.Flags.Spawned|Vehicle.Flags.Emergency2|Vehicle.Flags.Stopped))==Vehicle.Flags.Spawned&&v.Info!=null&&v.Info.m_vehicleAI is PoliceCarAI&&v.Info.m_class.m_level<ItemClass.Level.Level4&&v.m_transferSize==0&&!ZombieOwns(i);}
  // (v11; user: "when testing, make sure the police car comes from either a police officer on patrol or straight out of
  // the station") No more cars made on the road behind the start: a chase takes the nearest free patrol cars (Recruit,
  // within 1.5 km), then cars sent straight out of the nearest police stations with one to spare (Dispatch, within 3 km),
  // leaving from the station's own spawn point as the game sends them. Here only what the test will get, for the log.
  internal static int EnsureUnits(Vector3 start,Vector3 along,int want,bool test=true){Vehicle[] b=VehicleManager.instance.m_vehicles.m_buffer;int free=0,spare=0,stations=0;
   for(int i=1;i<b.Length;i++)if(Free((ushort)i,ref b[i])&&(b[i].GetLastFramePosition()-start).sqrMagnitude<1500f*1500f)free++;
   Building[] bb=BuildingManager.instance.m_buildings.m_buffer;for(int i=1;i<bb.Length;i++){PoliceStationAI ai;if(!Sends((ushort)i,ref bb[i],out ai)||(bb[i].m_position-start).sqrMagnitude>3000f*3000f)continue;int n=Spare((ushort)i,ref bb[i],ai);if(n>0){spare+=n;stations++;}}
   if(test)Note("Police for the test: "+free+" free on patrol within 1.5 km"+(stations>0?", "+spare+" to spare at "+stations+" station"+(stations>1?"s":"")+" within 3 km":", no station within 3 km with a car to spare")+(free+spare<want?" - fewer than the "+want+" asked for":""));return free+spare;}
  // A police station that can send cars out now (not a prison; standing, not burning or evacuated).
  static bool Sends(ushort id,ref Building s,out PoliceStationAI ai){ai=null;if((s.m_flags&(Building.Flags.Created|Building.Flags.Abandoned|Building.Flags.Collapsed|Building.Flags.BurnedDown|Building.Flags.Evacuating))!=Building.Flags.Created||s.Info==null||s.m_fireIntensity!=0)return false;
   ai=s.Info.m_buildingAI as PoliceStationAI;return ai!=null&&s.Info.m_class.m_level<ItemClass.Level.Level4;}
  // Cars it may still send: its car count at its budget, less the cars it has out (as the station itself counts them).
  static int Spare(ushort id,ref Building s,PoliceStationAI ai){int count=0,cargo=0,capacity=0,outside=0;ai.CalculateOwnVehicles(id,ref s,TransferManager.TransferReason.Crime,ref count,ref cargo,ref capacity,ref outside);
   int rate=PlayerBuildingAI.GetProductionRate(s.m_productionRate,EconomyManager.instance.GetBudget(s.Info.m_class));return (rate*ai.PoliceCarCount+99)/100-count;}
  // A police car sent out of the nearest station within `range` with one to spare: one of the station's own car models,
  // made at the station and placed at its spawn point by the car's own AI (SetSource: the station's car from then on).
  public static volatile int Dispatched;
  static ushort Dispatch(Vector3 near,float range){Building[] b=BuildingManager.instance.m_buildings.m_buffer;ushort best=0;float bd=range*range;
   for(int i=1;i<b.Length;i++){PoliceStationAI ai;if(!Sends((ushort)i,ref b[i],out ai))continue;float d=(b[i].m_position-near).sqrMagnitude;if(d>=bd||Spare((ushort)i,ref b[i],ai)<=0)continue;bd=d;best=(ushort)i;}
   if(best==0)return 0;ref Building st=ref b[best];VehicleInfo info=VehicleManager.instance.GetRandomVehicleInfo(ref SimulationManager.instance.m_randomizer,st.Info.m_class.m_service,st.Info.m_class.m_subService,st.Info.m_class.m_level);
   if(info==null||!(info.m_vehicleAI is PoliceCarAI))info=PoliceModel();if(info==null)return 0;
   ushort id;if(!VehicleManager.instance.CreateVehicle(out id,ref SimulationManager.instance.m_randomizer,info,st.m_position,TransferManager.TransferReason.Crime,true,false))return 0;
   ref Vehicle v=ref VehicleManager.instance.m_vehicles.m_buffer[id];info.m_vehicleAI.SetSource(id,ref v,best);v.Spawn(id);Dispatched++;
   Note("Unit "+id+" sent straight out of police station "+best+", "+(int)Mathf.Sqrt(bd)+" m away");return id;}
  static VehicleInfo policeModel;
  static VehicleInfo PoliceModel(){if(policeModel!=null)return policeModel;for(uint i=0;i<PrefabCollection<VehicleInfo>.LoadedCount();i++){VehicleInfo v=PrefabCollection<VehicleInfo>.GetLoaded(i);if(v!=null&&v.m_vehicleAI is PoliceCarAI&&v.m_class!=null&&v.m_class.m_service==ItemClass.Service.PoliceDepartment&&v.m_class.m_level<ItemClass.Level.Level4){policeModel=v;break;}}return policeModel;}

  // ---- caught cars that go: the racers made for the race (no driver to arrest) and engine-driven cars whose driver was
  // taken away - stopped where they are, then towed off ----
  static readonly List<KeyValuePair<ushort,float>> impound=new List<KeyValuePair<ushort,float>>();
  static void Impound(ushort id){RaceEngine.Release(id);ref Vehicle v=ref VehicleManager.instance.m_vehicles.m_buffer[id];if((v.m_flags&Vehicle.Flags.Spawned)!=0){Vehicle.Frame f=v.GetLastFrameData();f.m_velocity=Vector3.zero;v.m_frame0=v.m_frame1=v.m_frame2=v.m_frame3=f;v.m_flags|=Vehicle.Flags.Stopped;}impound.Add(new KeyValuePair<ushort,float>(id,Clock+8f));}
  static void ImpoundTick(){for(int i=impound.Count-1;i>=0;i--){if(Clock<impound[i].Value)continue;ushort id=impound[i].Key;impound.RemoveAt(i);
    if(Street.IsGenerated(id)){Street.Despawn(id);continue;}ref Vehicle v=ref VehicleManager.instance.m_vehicles.m_buffer[id];if((v.m_flags&Vehicle.Flags.Created)!=0&&!RoadDrama.CrashEngine.Owns(id)&&!patrols.ContainsKey(id))VehicleManager.instance.ReleaseVehicle(id);}}

  // ---- for the test view ----
  static void PublishViews(){List<UnitView> u=new List<UnitView>();List<SuspectView> s=new List<SuspectView>();bool test=false;
   foreach(Chase c in chases){test|=c.Test;s.Add(View(c));
    foreach(Patrol p in c.Cars)if(Live(p.ID,p.Prefab))u.Add(new UnitView{Id=p.ID,Suspect=c.Suspect,Job=p.OnFoot?JobFoot:p.Job,Role=p.Role,Aim=p.OnFoot?p.OfficerPosition:p.Aim});}
   UnitViews=u.ToArray();SuspectViews=s.ToArray();TestRunning=test;}
  // (Heat: as the next half second will have it - a run that starts hot, or its last car, is at that heat at once)
  static SuspectView View(Chase c){int units=0;bool block=false,air=false;foreach(Patrol p in c.Cars){if(!Live(p.ID,p.Prefab))continue;units++;if(p.Blocked&&!p.OnFoot)block=true;}foreach(Chopper h in choppers)if(h.C==c&&!h.Leaving)air=true;
   int heat=Math.Max(c.Heat,c.MinHeat);return new SuspectView{Id=c.Suspect,Heat=heat,Seen=c.Seen,Foot=c.Foot!=0,Blown=c.Blown,Searching=c.Cooldown,EvadeTime=PursuitRules.EvadeTime(EvadeSeconds,heat),LastSeen=c.LastSeen,BlockAt=c.BlockAt,
    Run=c.Grace>0f,Met=c.Met,Inbound=!c.Met&&Clock-c.Start<c.Grace,Block=block&&c.BlockAt!=Vector3.zero,Air=air,Units=units,UnitsLost=c.UnitsLost};}
  // The police's view of a car they are after, now (simulation thread; false: nobody is after it in a car).
  internal static bool Look(ushort id,out SuspectView v){foreach(Chase c in chases)if(c.Suspect==id&&c.Foot==0){v=View(c);return true;}v=default(SuspectView);return false;}
  internal static void ClearTest(){impound.Clear();UnitViews=new UnitView[0];SuspectViews=new SuspectView[0];TestRunning=false;}
 }
}
