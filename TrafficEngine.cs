using System;
using System.Collections.Generic;
using ColossalFramework.Math;
using UnityEngine;
namespace CitiesStreetRacing {
 // Traffic near a race on the racing engine (v15, 2026-11-02; user: the cars on the roads more realistic - "nearby
 // traffic on the engine"). The city's own cars never skid, lean or slide and stop dead; next to a race that showed. Now
 // an ordinary car (PassengerCarAI, no trailer) driving within 110 m of a racer is taken onto the racing engine for the
 // stretch of road it is on (to the next junction - the game still does the junctions and their lights): its own car
 // setup rolled from its model, a calm driver in its own lane at the road's speed limit (no battles, no rough stuff, no
 // nitro, no racing mind), seeing racers and everything else as the racers do. So it brakes with real braking distances,
 // swerves round a spun racer, gets punted and spins, is pushed and crashes with the same physics (RaceEngine.Touch: the
 // contact point, both cars' weights). It goes back to the game's own driving 25 m before the junction, when no racer is
 // within 170 m any more, or when it has been standing for 6 s; a wreck goes to the crash physics like a racer's.
 // At most Most at a time (the nearest first).
 public static partial class RaceEngine {
  public static volatile bool TrafficOn=true;public static volatile int TrafficMost=16; // panel (Settings > Driving)
  public static int TrafficTaken,TrafficReleased,TrafficNow;
  static uint trafficTick;
  // simulation thread, from Frame
  static void Traffic(){if(!TrafficOn){if(TrafficNow>0)ReleaseTraffic(true);return;}
   if(++trafficTick%30u!=0u)return;
   List<EngineCar> racers=new List<EngineCar>();int civil=0;foreach(EngineCar e in active){if(e.Wrecked)continue;if(e.Civil)civil++;else racers.Add(e);}
   TrafficNow=civil;if(racers.Count==0){if(civil>0)ReleaseTraffic(true);return;}
   // back to the game: near the junction, no racer near, or standing
   for(int i=active.Count-1;i>=0;i--){EngineCar e=active[i];if(!e.Civil)continue;RaceCourse k=e.Course;float near=float.MaxValue;foreach(EngineCar r in racers)near=Math.Min(near,Flat(r.State.Pos-e.State.Pos));
    if(Math.Abs(e.State.U)<.5f)e.CivilStill+=30f*SimulationManager.instance.m_simulationTimeDelta;else e.CivilStill=0f;
    if(near>170f||e.Driver.S>k.S[k.Count-1]-25f||e.CivilStill>6f||e.Wrecked&&near>60f){Release(e.Id);TrafficReleased++;if(!e.Wrecked)civil--;}}
   if(civil>=TrafficMost)return;
   // onto the engine: the nearest ordinary cars round the racers
   VehicleManager vm=VehicleManager.instance;List<KeyValuePair<float,ushort>> want=new List<KeyValuePair<float,ushort>>();HashSet<ushort> seen=new HashSet<ushort>();
   foreach(EngineCar r in racers){Vector3 p=r.State.Pos;int x0=Mathf.Clamp((int)((p.x-110f)/32f+270f),0,539),x1=Mathf.Clamp((int)((p.x+110f)/32f+270f),0,539),z0=Mathf.Clamp((int)((p.z-110f)/32f+270f),0,539),z1=Mathf.Clamp((int)((p.z+110f)/32f+270f),0,539);
    for(int z=z0;z<=z1;z++)for(int x=x0;x<=x1;x++){ushort id=vm.m_vehicleGrid[z*540+x];int guard=0;while(id!=0&&guard++<16384){ushort here=id;ref Vehicle v=ref vm.m_vehicles.m_buffer[id];id=v.m_nextGridVehicle;if(!seen.Add(here))continue;
     float d=Flat(v.GetLastFramePosition()-p);if(d<110f&&Takeable(here,ref v))want.Add(new KeyValuePair<float,ushort>(d,here));}}}
   want.Sort((a,b)=>a.Key.CompareTo(b.Key));foreach(KeyValuePair<float,ushort> w in want){if(civil>=TrafficMost)break;if(BeginCivil(w.Value)){civil++;TrafficTaken++;}}
   TrafficNow=civil;}
  // an ordinary car on its way (not parking, waiting or stopped; no trailer; not ours or anyone else's)
  static bool Takeable(ushort id,ref Vehicle v){const Vehicle.Flags must=Vehicle.Flags.Created|Vehicle.Flags.Spawned;
   if((v.m_flags&must)!=must||(v.m_flags&(Vehicle.Flags.Parking|Vehicle.Flags.Stopped|Vehicle.Flags.WaitingPath|Vehicle.Flags.Arriving|Vehicle.Flags.Deleted|Vehicle.Flags.Emergency2))!=0)return false;
   if(v.Info==null||v.Info.m_vehicleAI==null||v.Info.m_vehicleAI.GetType()!=typeof(PassengerCarAI)||v.Info.m_generatedInfo==null||v.m_leadingVehicle!=0||v.m_trailingVehicle!=0||v.m_path==0)return false;
   if(cars[id]!=null||Street.Stats[id]!=null||RoadDrama.CrashEngine.Owns(id))return false;
   return Flat(v.GetLastFrameData().m_velocity)/CarPhysics.StepSeconds>3f;}
  internal static bool BeginCivil(ushort id){if(!Enabled||RoadClosure.Any)return false; /* (v24: closed roads - it has to stop at the barrier) */
   try{ref Vehicle v=ref VehicleManager.instance.m_vehicles.m_buffer[id];Vehicle.Frame f=v.GetLastFrameData();PathUnit.Position pos;
    if(!PathManager.instance.m_pathUnits.m_buffer[v.m_path].GetPosition(v.m_pathPositionIndex>>1,out pos))return false;
    ref NetSegment sg=ref NetManager.instance.m_segments.m_buffer[pos.m_segment];if((sg.m_flags&NetSegment.Flags.Created)==0||sg.Info==null)return false;
    Vector3 heading=f.m_rotation*Vector3.forward,a=NetManager.instance.m_nodes.m_buffer[sg.m_startNode].m_position,b=NetManager.instance.m_nodes.m_buffer[sg.m_endNode].m_position,end=Vector3.Dot(b-a,heading)>=0f?b:a;
    if(Flat(end-f.m_position)<60f)return false;
    RaceCourse k=CourseBuilder.Traffic(f.m_position,pos,end);if(k==null)return false;
    float limit=sg.Info.m_lanes!=null&&pos.m_lane<sg.Info.m_lanes.Length?sg.Info.m_lanes[pos.m_lane].m_speedLimit:1f,cap=Mathf.Clamp(limit*13.9f,6f,36f);
    Randomizer rr=new Randomizer(SimulationManager.instance.m_randomizer.ULong64());Func<float> u=()=>rr.Int32(10000u)/10000f;
    RacerStats s=new RacerStats{Class=0,Top=cap*1.15f*CarSetup.StepSecondsRef/Math.Max(.5f,CarSetup.TopScale),Accel=.3f+.15f*u(),Handling=.5f+.15f*u(),Aggression=.05f+.1f*u()};RacerRules.Setup(s,u(),u(),u(),u());
    VehicleInfoGen gen=v.Info.m_generatedInfo;Vector3 size=gen.m_size;
    EngineCar e=new EngineCar{Course=k,Main=k,Setup=CarSetup.Roll(s,size,gen.m_wheelBase,gen.m_wheelGauge,u,v.Info.name),Skill=.9f+.06f*u(),Stats=s,Civil=true};
    Vector3 fw=heading;fw.y=0f;if(fw.sqrMagnitude<1e-4f)fw=Vector3.forward;e.State.Hint=NearestFrom(k,f.m_position,-1f);
    CarPhysics.Place(e.Setup,e.State,k,f.m_position,Mathf.Atan2(fw.x,fw.z),Flat(f.m_velocity)/CarPhysics.StepSeconds,.5f);
    RaceDriver.Prepare(e.Driver,e.Setup,k,s,e.Skill,(uint)rr.Int32(1,int.MaxValue));{float lat,frac,sAt;int h=e.State.Hint;k.Project(f.m_position,ref h,out sAt,out lat,out frac);e.State.Hint=h;e.Driver.S=sAt;e.Driver.Lat=lat;e.Driver.Delta=e.Driver.DeltaTarget=lat-k.LineAt(h,frac);}
    RaceDriver.Character(e.Driver,e.Setup,Persona.Clean);StopAtEnd(e.Driver,k);
    DriverState d=e.Driver;d.Id=id;d.Civil=true;d.Launch=0f;d.JumpStart=false;d.NitroCapacity=d.NitroTank=0f;d.Cap=cap;d.Team=98;d.ProgressS=d.S;d.ComposureBase=d.Composure=1f;
    e.LastPos=e.SpikeFrom=e.State.Pos;e.Marks=new double[0];
    for(int z=0;z<5;z++)e.Crush[z]=Crumple.Level(id,z); // v16: the dents it has already (as for racers and police units)
    if(cars[id]==null)Driving++;else active.Remove(cars[id]);e.Id=id;cars[id]=e;active.Add(e);e.Text=e.Setup.Describe();return true;}
   catch(Exception ex){if(trafficErrors++<5)Debug.LogWarning("[RaceLab] traffic onto the engine: "+ex.Message);return false;}}
  static int trafficErrors;
  static void ReleaseTraffic(bool all){for(int i=active.Count-1;i>=0;i--){EngineCar e=active[i];if(e.Civil){Release(e.Id);TrafficReleased++;}}TrafficNow=0;}
  public static bool IsCivil(ushort id){EngineCar e=cars[id];return e!=null&&e.Civil;}
 }
}
