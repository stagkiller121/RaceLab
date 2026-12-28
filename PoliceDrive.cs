using System;
using System.Collections.Generic;
using UnityEngine;
namespace CitiesStreetRacing {
 // Police in pursuit on the racing engine (v11, 2026-10-31; user: "Make sure the police have the same physics and AI when
 // they are in pursuit. Also make it to where they will take the quickest way to get to the racer and try to bump, push,
 // or corner bumper tip them off of the road ... Also make the police in pursuit indescribably smart").
 // A racer the engine drives runs a known course, so the units chasing it go on the engine too (all but the roadblock
 // units and officers on foot): the same car physics and the same driver as the racers, with the pursuit tactics on top
 // (RaceDriver.Pursue: PIT from behind, shove from alongside, rolling roadblock from ahead, boxing in a slow one).
 // Its way in (Meet): the shortest roads to the racer's course - joining it at the nearest point where the unit gets
 // there 4 s before the racer (it waits in the racer's path), or, when it can't get ahead anywhere, where it gets there
 // soonest after the racer. A unit that falls 150 m behind looks for a way to get ahead again (every 12 s). When the
 // racer leaves the engine (its race over, wrecked) the units go back to the game's driving and routing.
 public static partial class Pursuits {
  public static volatile bool EngineUnits=true; // panel: units chasing a racer drive on the racing engine
  public static volatile int Intercepts,EnginePits,EngineShoves,EngineTaken;
  public const int JobPit=7,JobShove=8,JobRolling=9,JobBox=10,JobIntercept=11;
  // The roadblock units (heat 2+): units 3-5. The lead and the second car always chase.
  internal static bool Blocker(Patrol p){return p.Role>=2&&p.Role<=BlockRules.Units+1;}
  static float nextPlan; // one way-in planned per half second (each is up to 9 route searches)

  // Every half second for each chase (Tick): which units the engine drives.
  static void EngineChase(Chase c,bool wrecked){
   RaceCourse k=c.Foot==0&&!wrecked&&!RaceEngine.IsPolice(c.Suspect)?RaceEngine.CourseOf(c.Suspect):null;bool on=EngineUnits&&k!=null;
   foreach(Patrol p in c.Cars){if(!Live(p.ID,p.Prefab)||RoadDrama.CrashEngine.Owns(p.ID))continue;bool drives=RaceEngine.Drives(p.ID),want=on&&!p.OnFoot&&!(c.Heat>=2&&Blocker(p));
    if(drives&&!want){RaceEngine.Release(p.ID);p.RouteAt=0f;p.Blocked=false;continue;} // back to the game's driving (routed this tick)
    if(!drives){if(want&&Clock>=p.TurnAt&&TurnBack(c,p,k)){p.EngineAt=Clock+4f;continue;}if(want&&Clock>=p.EngineAt){p.EngineAt=Clock+4f;Take(c,p,k,false);}continue;}
    if(RaceEngine.Approaching(p.ID)&&Clock>=p.TurnAt&&TurnBack(c,p,k)){p.EngineAt=Clock+4f;continue;} // (on its way in, the racer comes past the other way: after it now)
    // fallen far behind: a way to get ahead (only taken if there is one); its way in about to run out: onto the course
    float behind=RaceEngine.OwnS(c.Suspect)+RaceEngine.Shift(p.ID)-RaceEngine.OwnS(p.ID); // (v13: on the suspect's own way round)
    if(RaceEngine.Left(p.ID)<250f&&Clock>=p.EngineAt){p.EngineAt=Clock+4f;Take(c,p,k,false);}
    else if(behind>150f&&Clock>=p.EngineAt&&Clock>=p.ShortAt){p.ShortAt=Clock+12f;Take(c,p,k,true);}}} // (its own 12 s: a look for a shortcut doesn't hold up the move onto the course when its way in runs out)

  // A unit onto the engine: straight onto the racer's course when it is on it already (on its road, facing along it,
  // behind the racer or not far ahead), else by the quickest way in. shortcutOnly: only a way that gets it ahead.
  static void Take(Chase c,Patrol p,RaceCourse k,bool shortcutOnly){
   ref Vehicle v=ref VehicleManager.instance.m_vehicles.m_buffer[p.ID];Vehicle.Frame f=v.GetLastFrameData();float rs=RaceEngine.OwnS(c.Suspect);if(rs<0f)return;
   RacerStats st=EngineStats(p.ID);Vector3 fw=f.m_rotation*Vector3.forward;fw.y=0f;
   if(!shortcutOnly&&OnCourse(k,f.m_position,fw,rs)){if(RaceEngine.BeginPolice(p.ID,c.Suspect,p.Role,k,k,0f,0f,rs,st)){EngineTaken++;Note("Unit "+p.ID+" on the racing engine, on car "+c.Suspect+"'s road");}return;}
   if(Clock<nextPlan)return;nextPlan=Clock+.5f;
   RaceCourse way;float shift,joinS;bool ahead;if(!Meet(c,k,f,fw,rs,st,shortcutOnly,out way,out shift,out joinS,out ahead))return;
   if(RaceEngine.BeginPolice(p.ID,c.Suspect,p.Role,way,k,shift,joinS,-1f,st)){EngineTaken++;if(ahead)Intercepts++;
    Note("Unit "+p.ID+(ahead?" cutting through to get ahead of car ":" taking the quickest way after car ")+c.Suspect+" ("+(int)joinS+" m of roads to its route)");}}
  // ---- turning back (v13; user: "give the police the ability to turn around when they are trying to catch the racer. For
  // example: When they are on the highway (With no highway wall) and they see the racer passing by them the opposite
  // direction ... they switch off of it to go on the side of the road immediately to chase them as soon as they pass by") ----
  // A unit facing back up the racer's way that the racer has just gone past (up to 150 m on, the same level): on the
  // racer's own road, straight onto its course - the driver turns round there (a U-turn where the road is wide enough,
  // RaceDriver); on the other carriageway of a road with no barrier between them (no wall, guard rail, fence or barrier
  // props on either road, no building in between, no drop), across the median onto the racer's side (CourseBuilder.
  // CrossOver) and after it. Looked at every half second per unit (at most every 3 s once it tried).
  public static volatile bool TurnBacks=true;public static volatile int TurnedBack,CrossedOver; // panel; numbers
  static bool TurnBack(Chase c,Patrol p,RaceCourse k){if(!TurnBacks)return false;
   ref Vehicle v=ref VehicleManager.instance.m_vehicles.m_buffer[p.ID];Vehicle.Frame f=v.GetLastFrameData();float rs=RaceEngine.OwnS(c.Suspect);if(rs<0f)return false;
   Vector3 pos=f.m_position,fw=f.m_rotation*Vector3.forward;fw.y=0f;if(fw.sqrMagnitude<.01f)return false;fw.Normalize();
   int h=k.At(0,rs-160f);float s,lat,frac;k.Project(pos,ref h,out s,out lat,out frac);int j=Mathf.Clamp(h,0,k.Count-2);
   if(s>rs-3f||s<rs-150f||Vector3.Dot(fw,k.D[j])>-.5f)return false; // the racer has just gone past it, the other way
   if(Math.Abs(pos.y-k.C[j].y)>2.5f||k.Tunnel[j])return false;
   p.TurnAt=Clock+3f;RacerStats st=EngineStats(p.ID);float wall=k.WallAt(j,frac),speed=f.m_velocity.magnitude/CarPhysics.StepSeconds;
   if(Math.Abs(lat)<=wall){if(!RaceEngine.BeginPolice(p.ID,c.Suspect,p.Role,k,k,0f,0f,s,st))return false;TurnedBack++;EngineTaken++;Note("Unit "+p.ID+" turns round on the road after car "+c.Suspect);return true;}
   if(Math.Abs(lat)>wall+22f||k.Raised[j])return false;
   PathUnit.Position lane;Vector3 tr;ushort mine=CourseBuilder.StartLane(pos,fw,out lane,out tr)?lane.m_segment:(ushort)0;
   if(mine==0||Walled(mine)||k.Seg!=null&&Walled(k.Seg[j]))return false;
   int join=k.At(j,s+12f);Vector3 to=k.C[join]+k.R[join]*k.O[join];if(!Open(pos,to))return false;
   int firstK,firstAt;RaceCourse way=CourseBuilder.CrossOver(pos,fw,speed,k,join,1500f,out firstK,out firstAt);if(way==null)return false;
   way.Terrain=(x,z)=>TerrainManager.instance.SampleDetailHeightSmooth(new Vector3(x,0f,z));way.Wear=CourseBuilder.SegWear;
   if(!RaceEngine.BeginPolice(p.ID,c.Suspect,p.Role,way,k,way.S[firstAt]-k.S[firstK],way.S[firstAt],-1f,st))return false;
   CrossedOver++;EngineTaken++;Note("Unit "+p.ID+" crosses over to the other side of the road after car "+c.Suspect);ActionCamera.Request(p.ID,"Police turning back",2);return true;}
  // A road with a wall, a guard rail, a fence or a barrier along it (its lane props).
  static bool Walled(ushort seg){if(seg==0)return false;NetInfo info=NetManager.instance.m_segments.m_buffer[seg].Info;if(info==null||info.m_lanes==null)return false;
   foreach(NetInfo.Lane l in info.m_lanes){if(l==null||l.m_laneProps==null||l.m_laneProps.m_props==null)continue;foreach(NetLaneProps.Prop pr in l.m_laneProps.m_props){PropInfo pi=pr.m_finalProp??pr.m_prop;if(pi==null)continue;string n=pi.name.ToLowerInvariant();
    if(n.Contains("barrier")||n.Contains("wall")||n.Contains("guardrail")||n.Contains("guard rail")||n.Contains("fence")||n.Contains("railing"))return true;}}return false;}
  // Open ground between two points: no building within 5 m of the line, the land never 1.5 m below or above the line.
  static bool Open(Vector3 a,Vector3 b){BuildingManager bm=BuildingManager.instance;TerrainManager tm=TerrainManager.instance;
   for(int i=1;i<8;i++){float t=i/8f;Vector3 q=Vector3.Lerp(a,b,t);if(bm.FindBuilding(q,5f,ItemClass.Service.None,ItemClass.SubService.None,Building.Flags.Created,Building.Flags.Deleted)!=0)return false;
    float land=tm.SampleDetailHeightSmooth(q);if(Math.Abs(land-q.y)>1.5f)return false;}return true;}
  // On the racer's course: within its road, at its level, facing along it, from 700 m behind the racer to 250 m ahead.
  static bool OnCourse(RaceCourse k,Vector3 p,Vector3 fw,float rs){int from=k.At(0,rs-700f),to=k.At(from,rs+250f),best=-1;float bd=float.MaxValue;
   for(int i=from;i<=to&&i<k.Count;i++){Vector3 d=k.C[i]-p;d.y=0f;float dd=d.sqrMagnitude;if(dd<bd){bd=dd;best=i;}}
   return best>=0&&Mathf.Sqrt(bd)<=k.Wall[best]+3f&&Math.Abs(k.C[best].y-p.y)<4f&&(fw.sqrMagnitude<.01f||Vector3.Dot(fw.normalized,k.D[best])>.2f);}
  // The quickest way in: points on the racer's course 0-720 m ahead of it, each timed - the unit over the shortest roads
  // there at about two thirds of its top speed, the racer along its course at its speed now. The nearest point the unit
  // reaches 4 s first wins (it waits in the racer's path); none: the one it reaches soonest after the racer.
  static readonly float[] meetAhead={0f,60f,130f,210f,300f,420f,560f,720f};
  static bool Meet(Chase c,RaceCourse k,Vehicle.Frame f,Vector3 fw,float rs,RacerStats st,bool shortcutOnly,out RaceCourse way,out float shift,out float joinS,out bool ahead){
   way=null;shift=joinS=0f;ahead=false;PathUnit.Position lane;Vector3 travel;if(!CourseBuilder.StartLane(f.m_position,fw.sqrMagnitude>.01f?fw.normalized:Vector3.forward,out lane,out travel))return false;
   float vu=Math.Max(9f,st.Top/CarSetup.StepSecondsRef*Mathf.Clamp(CarSetup.TopScale,.5f,2.5f)*.68f),vr=Math.Max(10f,RaceEngine.Speed(c.Suspect)*.85f);
   int best=-1;float bestLag=float.MaxValue;PathUnit.Position bestGoal=default(PathUnit.Position);
   foreach(float a in meetAhead){int j=Joinable(k,k.At(0,rs+a));if(j<0||k.S[j]>k.FinishAt-40f)break;
    PathUnit.Position goal;Vector3 tr;if(!CourseBuilder.StartLane(k.C[j],k.D[j],out goal,out tr)||Vector3.Dot(tr,k.D[j])<.5f)continue;
    List<PathUnit.Position> lanes;float len;int roads;if(!RoutePlanner.Plan(lane,goal,k.C[j],out lanes,out len,out roads))continue;
    float lag=len/vu-(k.S[j]-rs)/vr;if(lag< -4f){best=j;bestGoal=goal;ahead=true;break;}
    if(lag<bestLag){bestLag=lag;best=j;bestGoal=goal;}}
   if(best<0||shortcutOnly&&!ahead)return false;
   int firstK,firstAt;way=CourseBuilder.Pursuit(f.m_position,lane,bestGoal,k,best,1500f,out firstK,out firstAt);if(way==null)return false;
   shift=way.S[firstAt]-k.S[firstK];joinS=way.S[firstAt];return true;}
  // The first course point from j on (within 40 m) on a real road (not a junction's curve, not the run-off).
  static int Joinable(RaceCourse k,int j){if(k.Seg==null)return -1;float s0=k.S[j];for(int i=j;i<k.Count&&k.S[i]<s0+40f;i++)if(k.Seg[i]!=0)return i;return -1;}

  // What an engine unit is doing, for the test view.
  static int EngineJob(Patrol p){if(RaceEngine.Approaching(p.ID))return JobIntercept;
   switch(RaceEngine.Tactic(p.ID)){case RaceDriver.TPit:return JobPit;case RaceDriver.TShove:return JobShove;case RaceDriver.TBlock:return JobRolling;case RaceDriver.TBox:return JobBox;}return p.Role==0?JobLead:JobChase;}

  // A unit's PIT or shove landed (RaceEngine.Touch, simulation thread): counted, logged, on camera; one chirp in 10 s.
  internal static void EngineHit(ushort cop,ushort suspect,int kind){Chase c=null;foreach(Chase x in chases)if(x.Suspect==suspect&&x.Foot==0){c=x;break;}if(c==null)return;c.Hits++;bool post=Clock>=c.NewsAt;if(post)c.NewsAt=Clock+10f;
   if(kind==1){Pits++;EnginePits++;Note("PIT: unit "+cop+" spun car "+suspect+" round");ActionCamera.Request(suspect,"PIT manoeuvre",4);if(post)StreetNews.Post(StreetNews.Police,"PIT manoeuvre! Officers spun out a fleeing racer "+StreetNews.Place(suspect)+". #pursuit",suspect);}
   else{Shoves++;EngineShoves++;Note("Shove: unit "+cop+" leaned car "+suspect+" off its line");ActionCamera.Request(suspect,"Shoved off the road",4);if(post)StreetNews.Post(StreetNews.Police,"Officers shoved a street racer off the road "+StreetNews.Place(suspect)+"! #pursuit",suspect);}
   if(c.Grace>0f)Street.RunHit(suspect,kind);} // (v17: a car of a chase run - over the car and on the ticker)
 }
}
