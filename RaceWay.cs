using System;
using System.Collections.Generic;
using UnityEngine;
namespace CitiesStreetRacing {
 // The RaceWay (the Race Day expansion) on the racing engine (v12, 2026-10-31; user: "give the mod the ability to add the
 // physics and AI logic to the raceway racers"). A motor race at a venue runs as the expansion runs it - teams, grid,
 // lights, flags, laps, positions, prizes - but from lights out every car is driven by the racing engine: the same car
 // physics and drivers as the street racers (RaceEngine.BeginVenue), each car its class's numbers (RaceClasses), on a
 // course made from the event's own track path (4 m points, as wide as the race roads, laps unrolled, starting on the
 // grid's segment). The event keeps the score: every step the car's place on the event's track path moves on to the
 // nearest point ahead of it (RacerData.m_pathIndex) and its laps with it, so the event's positions, laps and finish work
 // as before; once the event has a car done it pulls over (Finishing). A wrecked car is out - the event counts it done
 // (a DNF) so the race can still end. The track's surface: tarmac, dirt, or mixed (rallycross: every other stretch dirt).
 public struct VenueView {public ushort Building,Event;public string Name;public int Garages,Racers,Laps;public bool Valid,Busy;public float Length;public RaceState State;}
 public static class RaceWay {
  public static volatile bool Engine=true;public static volatile int Surface; // panel: Race Day cars on the racing engine; 0 tarmac, 1 dirt, 2 mixed
  public static volatile int ClassFor=RaceClasses.Open; // the class this venue race's cars race as (a league round or the test; Open: each car's own)
  public static volatile int Taken,Dnfs,LapsCounted,Finishes;public static volatile string Last="";
  static readonly string[] SurfaceNames={"tarmac","dirt","rallycross (tarmac and dirt)"};
  public static string SurfaceName(int s){return SurfaceNames[Mathf.Clamp(s,0,2)];}
  // Per venue: the class and surface its next race runs with (a league round, the test, "race now"); none set: the panel's.
  // Per race started here (StartRace), by its event, dropped when that event is over (Tick); any other race: the panel's.
  static readonly Dictionary<ushort,int[]> setups=new Dictionary<ushort,int[]>();static float sweep;
  static void SetupOf(ushort venue,out int cls,out int surface){ushort ev=BuildingManager.instance.m_buildings.m_buffer[venue].m_eventIndex;int[] s;
   lock(setups){if(ev!=0&&setups.TryGetValue(ev,out s)){cls=s[0];surface=s[1]>=0?s[1]:Surface;return;}}cls=ClassFor;surface=Surface;}
  // Simulation thread (Street.Tick), once a second: a setup goes with its race.
  internal static void Tick(float dt){sweep+=dt;if(sweep<1f)return;sweep=0f;EventManager em=EventManager.instance;List<ushort> gone=null;
   lock(setups){foreach(ushort ev in setups.Keys)if(ev>=em.m_events.m_size||(em.m_events.m_buffer[ev].m_flags&EventData.Flags.Created)==0||em.m_events.m_buffer[ev].IsComplete)(gone=gone??new List<ushort>()).Add(ev);if(gone!=null)foreach(ushort ev in gone)setups.Remove(ev);}try{LayDirt();}catch(Exception ex){laid.Clear();Debug.LogWarning("[RaceLab] Dirt of a race day: "+ex.Message);}}
  // The car model a race car was made from (Race Lab's race copies of ordinary cars carry their source's name).
  internal static string SourceName(VehicleInfo v){return v==null?"":v.name.StartsWith("RaceLab.")?v.name.Substring(8):v.name;}
  internal static int ClassAt(ushort venue){int cls,surface;SetupOf(venue,out cls,out surface);return cls;}

  // ---- the venues ----
  // Every motor-race venue in the city: its track (a valid route), pit garages (none: the expansion's race gets no cars),
  // whether an event is on there.
  public static List<VenueView> Venues(){List<VenueView> l=new List<VenueView>();BuildingManager bm=BuildingManager.instance;EventManager em=EventManager.instance;
   for(int i=1;i<bm.m_buildings.m_size;i++){ref Building b=ref bm.m_buildings.m_buffer[i];if((b.m_flags&(Building.Flags.Created|Building.Flags.Deleted))!=Building.Flags.Created||b.Info==null)continue;
    RaceStartBuildingAI rs=b.Info.m_buildingAI as RaceStartBuildingAI;if(rs==null||(rs.m_supportEvents&EventManager.EventType.MotorRace)==0)continue;
    VenueView v=new VenueView{Building=(ushort)i,Name=bm.GetBuildingName((ushort)i,InstanceID.Empty)??b.Info.name};ushort r=b.m_eventRouteIndex;
    if(r!=0&&r<em.m_eventRoutes.m_size){ref EventRouteData route=ref em.m_eventRoutes.m_buffer[r];v.Valid=(route.m_flags&EventRouteData.Flags.Valid)!=0;v.Garages=(int)route.m_pitGarageCount;v.Length=route.m_length/100f;}
    ushort ev=b.m_eventIndex;if(ev!=0&&ev<em.m_events.m_size){ref EventData e=ref em.m_events.m_buffer[ev];if((e.m_flags&EventData.Flags.Created)!=0&&!e.IsComplete){v.Busy=true;v.Event=ev;RaceEventData rd=e.m_raceEventData;if(rd!=null){v.State=rd.m_state;v.Racers=rd.m_racerCount;v.Laps=rd.m_lapCount;}}}
    l.Add(v);}
   return l;}

  // ---- a race at a venue, now (simulation thread) ----
  // The expansion's own calls (as its schedule makes them), starting next frame: a motor race of `laps`, at the cheapest
  // tier, no ticket price. False when the venue can't race now (no valid track, no pit garage, an event still on).
  static EventInfo motorRace;
  internal static EventInfo MotorRace(){if(motorRace!=null)return motorRace;for(uint i=0;i<PrefabCollection<EventInfo>.LoadedCount();i++){EventInfo e=PrefabCollection<EventInfo>.GetLoaded(i);if(e!=null&&e.m_eventAI is MotorRaceAI){motorRace=e;break;}}return motorRace;}
  // Busy: the last failure was the venue (or the game) being busy, worth waiting out.
  internal static bool Busy;
  internal static bool StartRace(ushort venue,int laps,string name,int cls,int surface,out string why){why="";Busy=false;BuildingManager bm=BuildingManager.instance;EventManager em=EventManager.instance;ref Building b=ref bm.m_buildings.m_buffer[venue];
   RaceStartBuildingAI rs=b.Info!=null?b.Info.m_buildingAI as RaceStartBuildingAI:null;if(rs==null){why="That isn't a race venue.";return false;}
   ushort r=b.m_eventRouteIndex;if(r==0||r>=em.m_eventRoutes.m_size||(em.m_eventRoutes.m_buffer[r].m_flags&EventRouteData.Flags.Valid)==0){why="The venue's track isn't finished (no closed, connected race route).";return false;}
   if(em.m_eventRoutes.m_buffer[r].m_pitGarageCount<=0){why="The venue has no pit garage on its track: the Race Day expansion sends no cars without one.";return false;}
   ushort cur=b.m_eventIndex;if(cur!=0&&cur<em.m_events.m_size&&(em.m_events.m_buffer[cur].m_flags&EventData.Flags.Created)!=0&&!em.m_events.m_buffer[cur].IsComplete){why="An event is still on at the venue (or clearing up after one).";Busy=true;return false;}
   EventInfo info=MotorRace();RaceEventAI ai=info!=null?info.m_eventAI as RaceEventAI:null;if(ai==null){why="No motor race event is loaded (the Race Day expansion).";return false;}
   if(Mp.On){why="Not while others are in the city: an event would only be on here.";return false;}
   ushort ev;if(!em.CreateEvent(out ev,venue,info)){why="The game couldn't create the event (too many events?).";Busy=true;return false;}
   ref EventData e=ref em.m_events.m_buffer[ev];e.m_startFrame=SimulationManager.instance.m_currentFrameIndex+2;e.m_ticketPrice=0;e.m_color=em.m_eventRoutes.m_buffer[r].m_color;
   e.m_raceEventData.m_scheduleID=0;e.m_raceEventData.m_lapCount=Mathf.Clamp(laps,1,10);e.m_raceEventData.m_tier=0;
   if(!ai.TryPopulateRaceEventData(ev,ref e)){em.ReleaseEvent(ev);why="The race couldn't be set up at that venue.";return false;}
   try{em.SetEventNameImpl(ev,name);}catch(Exception){}lock(setups)setups[ev]=new[]{cls,surface};
   Last=name+" at "+bm.GetBuildingName(venue,InstanceID.Empty);return true;}

  // ---- the event's track as a race course ----
  static readonly Shared<long,RaceCourse> courses=new Shared<long,RaceCourse>();
  // v28: earth jumps on the straights of a dirt or rallycross race day.
  public static bool Jumps=true;
  // The course along a venue's track (also the track nights', TrackDays.cs).
  internal static RaceCourse Lay(string name,Vector3[] path,int n,ushort[] segs,bool closed,ushort start,int surface,int laps){if(path==null||n<4)return null;
   int first=0;if(closed&&start!=0&&segs!=null)for(int i=0;i<n;i++)if(segs[i]==start){first=i;break;}
   RaceCourse k=new RaceCourse{Name=name,Venue=true};NetManager nm=NetManager.instance;TerrainManager tm=TerrainManager.instance;int ordinal=0;ushort last=0;List<Vector3> on=new List<Vector3>();
   for(int j=0;j<n;j++){int i=(first+j)%n,i1=(i+1)%n;if(!closed&&j==n-1)i1=i;Vector3 a=path[i],c=path[i1];ushort s=segs!=null&&i<segs.Length?segs[i]:(ushort)0;
    if(s!=last){ordinal++;last=s;}NetInfo ni=s!=0?nm.m_segments.m_buffer[s].Info:null;float half=ni!=null?Math.Max(4f,ni.m_halfWidth-ni.m_pavementWidth):6f;
    bool dirt=surface==1||surface==2&&ordinal%2==0||ni!=null&&(ni.m_setVehicleFlags&Vehicle.Flags.OnGravel)!=0;
    if(ni!=null&&ni.m_lanes!=null)foreach(NetInfo.Lane l in ni.m_lanes)if(l!=null&&(l.m_vehicleType&VehicleInfo.VehicleType.Car)!=0&&(l.m_laneType&(NetInfo.LaneType.Vehicle|NetInfo.LaneType.TransportVehicle))!=0){float low=Mathf.Clamp(l.m_verticalOffset,-1f,0f);a.y+=low;c.y+=low;break;} /* (v28: where the cars roll, below the pavement) */
    float gap=Vector3.Distance(a,c);int steps=Math.Max(1,Mathf.RoundToInt(gap/RaceCourse.Spacing));if(gap>60f)steps=1; // (the closing gap of an open track)
    for(int q=0;q<steps;q++){Vector3 p=Vector3.Lerp(a,c,q/(float)steps);bool raised=p.y-tm.SampleRawHeightSmooth(p)>2f;k.Add(p,p,half,half,false,raised,false,s,raised,dirt);on.Add(p);}}
   if(surface>0&&Jumps){List<Vector3> up=DirtPlan.JumpsOn(on,closed,Mathf.Clamp(on.Count/70,1,5));if(up.Count>0)k.Mounds=up;}
   k.Terrain=(x,z)=>TerrainManager.instance.SampleDetailHeightSmooth(new Vector3(x,0f,z));k.Finish(closed,laps+(closed?1:0));return k.Ready?k:null;}
  // The dirt of the race days that are on, to be drawn (DirtShow).
  static readonly Dictionary<ushort,RaceCourse> laid=new Dictionary<ushort,RaceCourse>();
  internal static List<DirtStrip> Laid(){List<DirtStrip> l=new List<DirtStrip>();foreach(RaceCourse k in laid.Values)l.Add(new DirtStrip{Of=k,Course=k});return l;}
  static void LayDirt(){EventManager em=EventManager.instance;Dictionary<ushort,RaceCourse> now=new Dictionary<ushort,RaceCourse>();if(Engine)for(int ev=1;ev<em.m_events.m_size;ev++){ref EventData e=ref em.m_events.m_buffer[ev];if((e.m_flags&EventData.Flags.Created)==0||e.IsComplete||e.Info==null||!(e.Info.m_eventAI is MotorRaceAI)||e.m_raceEventData==null||e.m_building==0)continue;int cls,surface;SetupOf(e.m_building,out cls,out surface);if(surface==0)continue;RaceCourse k=CourseFor(e.m_building,e.m_raceEventData,surface);if(k!=null)now[e.m_building]=k;}laid.Clear();foreach(KeyValuePair<ushort,RaceCourse> v in now)laid[v.Key]=v.Value;}
  // From the event's own track path (about 10 m apart), 4 m apart along it, the grid's segment first; as wide as the race
  // road under each point; the surface as set (a gravel road is dirt whatever).
  internal static RaceCourse CourseFor(ushort venue,RaceEventData rd,int surface){if(rd==null||rd.m_trackPath==null||rd.m_trackPathLength<4)return null;int n=rd.m_trackPathLength;
   long key=((long)venue<<20)^((long)n<<4)^(long)surface^((long)rd.m_lapCount<<12)^(long)(rd.m_trackPath[0].x*10f)^(Jumps?1L<<60:0L);RaceCourse k;if(courses.TryGetValue(key,out k))return k;
   ushort start=0;ref Building b=ref BuildingManager.instance.m_buildings.m_buffer[venue];if(b.m_eventRouteIndex!=0&&b.m_eventRouteIndex<EventManager.instance.m_eventRoutes.m_size)start=EventManager.instance.m_eventRoutes.m_buffer[b.m_eventRouteIndex].m_startSegment;
   k=Lay(BuildingManager.instance.GetBuildingName(venue,InstanceID.Empty)??"RaceWay",rd.m_trackPath,n,rd.m_trackPathSegments,rd.m_trackClosed,start,surface,Math.Max(1,rd.m_lapCount));if(k==null)return null;
   if(courses.Count>16)courses.Clear();courses[key]=k;return k;}

  // ---- each race car's step (RaceCarAI, prefix) ----
  // On the grid (the event holds it) or before lights out: the expansion's own step. From lights out: the engine's, and
  // the event's score kept up with where the car is.
  // The merged mod's one prefix on RaceCarAI.SimulationStep: the racing engine first, then Race Lab's director (a wreck, flags, pits, strategy) for the cars it doesn't drive.
  public static bool CarStep(ushort vehicleID,ref Vehicle vehicleData,ref Vehicle.Frame frameData){bool run;if(EngineStep(vehicleID,ref vehicleData,ref frameData,out run))return run;
   return CitiesRaceLab.RaceDirector.CarStep(vehicleID,ref vehicleData,ref frameData);}
  // True when the racing engine decided this car's step (run: whether the expansion's own step still runs).
  static bool EngineStep(ushort vehicleID,ref Vehicle vehicleData,ref Vehicle.Frame frameData,out bool run){run=true;if(!Street.Active)return false;
   RaceEventData rd;RacerData racer;ushort venue;bool racing=Racer(vehicleID,ref vehicleData,out rd,out racer,out venue);
   if(RaceEngine.Drives(vehicleID)){
    if(!racing){RaceEngine.Release(vehicleID);return false;} // its event is gone: back to the game
    RaceEngine.Cap(vehicleID,CitiesRaceLab.RaceDirector.FlagCap(vehicleID,frameData.m_position));
    bool ok=RaceEngine.Step(vehicleID,ref vehicleData,ref frameData);
    // out: the step failed, or the engine wrecked it (handed to the crash physics, or limping with no health when that was full)
    if(!ok||!RaceEngine.Drives(vehicleID)||RaceEngine.Health(vehicleID)<=0f){Dnf(rd,racer);if(RaceEngine.Drives(vehicleID))RaceEngine.Release(vehicleID);
     run=RoadDrama.CrashEngine.OwnsLocal(vehicleID)?RoadDrama.CrashEngine.Step(vehicleID,ref vehicleData,ref frameData):!ok;return true;}
    Score(vehicleID,rd,racer,frameData.m_position);run=false;return true;}
   if(!Engine||!racing||RoadDrama.CrashEngine.Owns(vehicleID))return false;
   if((vehicleData.m_flags&Vehicle.Flags.Stopped)!=0||rd.m_state!=RaceState.EventInProgress||racer.m_state==RacerState.Finished||racer.m_finishPosition!=0||CitiesRaceLab.RaceDirector.Busy(vehicleID))return false;
   // lights out: onto the engine
   int cls,surface;SetupOf(venue,out cls,out surface);RaceCourse k=CourseFor(venue,rd,surface);if(k==null)return false;
   if(cls<0)cls=RaceClasses.ClassOf(SourceName(vehicleData.Info));if(cls<0||cls>=RaceClasses.Count)cls=Math.Min(RaceClasses.A,RaceClasses.Count-1);if(cls<0)return false;
   ColossalFramework.Math.Randomizer rr=new ColossalFramework.Math.Randomizer(vehicleID*7919u+SimulationManager.instance.m_currentFrameIndex);Func<float> u=()=>rr.Int32(10000u)/10000f;
   RacerStats s=RaceClasses.Roll(cls,u);if(!RaceEngine.BeginVenue(vehicleID,k,s,RaceClasses.IsRally(cls),vehicleData.m_raceTeam+1))return false;
   Taken++;return true;}
  // The car's event and its record there.
  static bool Racer(ushort id,ref Vehicle v,out RaceEventData rd,out RacerData racer,out ushort venue){rd=null;racer=null;venue=v.m_sourceBuilding;if(venue==0)return false;
   ushort ev=BuildingManager.instance.m_buildings.m_buffer[venue].m_eventIndex;EventManager em=EventManager.instance;if(ev==0||ev>=em.m_events.m_size)return false;
   rd=em.m_events.m_buffer[ev].m_raceEventData;if(rd==null||rd.m_racerData==null||v.m_racerIndex>=rd.m_racerData.Length)return false;racer=rd.m_racerData[v.m_racerIndex];return racer!=null&&racer.m_racerID==id;}
  // Its place on the event's track path: on to the nearest point ahead of it (never back), its laps from that; done: it
  // pulls over.
  static void Score(ushort id,RaceEventData rd,RacerData racer,Vector3 pos){int n=rd.m_trackPathLength;if(n<2||rd.m_trackPath==null)return;int i=racer.m_pathIndex;
   for(int g=0;g<12;g++){Vector3 a=rd.m_trackPath[i%n]-pos,b=rd.m_trackPath[(i+1)%n]-pos;a.y=b.y=0f;if(b.sqrMagnitude>a.sqrMagnitude)break;if(!rd.m_trackClosed&&i+1>=n)break;i++;}
   if(i!=racer.m_pathIndex){int laps=i/n;if(laps>racer.m_completedLapCount)LapsCounted++;racer.m_pathIndex=i;racer.m_completedLapCount=(byte)Math.Min(255,laps);}
   if(racer.m_completedLapCount>=rd.m_lapCount&&racer.m_state!=RacerState.Finished){racer.SetState(RacerState.Finished);RaceEngine.Finish(id);Finishes++;}}
  // Out of the race (wrecked, or the engine let it go): done as far as the event is concerned, at the back.
  static void Dnf(RaceEventData rd,RacerData racer){if(racer.m_finishPosition!=0)return;CitiesRaceLab.RaceDirector.MarkOut(racer.m_racerID);racer.m_finishPosition=(ushort)(1000+Dnfs%1000);racer.m_completedLapCount=(byte)Math.Min(255,rd.m_lapCount);racer.SetState(RacerState.Finished);Dnfs++;}
  internal static void Clear(){courses.Clear();motorRace=null;lock(setups)setups.Clear();RaceLabTest.Clear();}
 }
}
