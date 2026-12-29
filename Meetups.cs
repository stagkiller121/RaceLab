using System;
using System.Collections.Generic;
using UnityEngine;
namespace CitiesStreetRacing {
 // Street race meet-ups (night time). Cars keep driving in while the meet runs and park at random spots along the
 // road; a parked car moves to a new spot when traffic needs to get past it. Whenever two or more are waiting, 2-4 are
 // called to the start line, line up side by side, a flare-holder counts down, and they race across town.
 // The meet lasts until a patrol car that happens to drive by spots it, the crowd decides to call it a night
 // (8-20 minutes in), or morning is near (4:30 am).
 // v12 (user: "make sure that the race meeting uses real people that walk to the radius of the meeting and if there are
 // over 20 people there, that's when the cars come and cars will be randomly chosen to race and the mod will make random
 // check points around the area away from big cities and occasionally neighborhoods"): a meet starts as a crowd of real
 // residents walking over (MeetCrowd); the cars are called when more than PeopleNeeded are there; a heat's route is
 // 3-5 random checkpoints round the meet where few people live (QuietRoute); the meet itself picks a quiet road.
 public enum MeetPhase {Gathering,Lineup,Countdown,Racing,Dispersing,Crowd}
 public struct MeetView {public bool Running; /* a race that began here is still being driven */public int Track;public int Id,Spectators,RealFinish;public uint Seed;public Vector3 Spot,Line,Along,Right;public float HalfWidth,PhaseTime;public MeetPhase Phase;public bool FlaresUp;public ushort[] Grid;public Vector3 Finish,FinishAlong;public int People,Needed;
  public ushort[] Burnout;public Vector3[] Gates;public int Theme;
  public ushort Segment;public bool Test,Legal;public string Place;public MeetRacer[] Racers;} // v21 (the player's citizen, racer mode): its road, whose race it is, "on Main Street in Old Town", the cars waiting there | v7: the cars in a burnout contest, the heat's checkpoints (crowds), the night's theme (a car class, -1 none)
 public sealed class MeetRacer {public ushort Car;public string Model="",Name="";public int Class;}
 public static class MeetRules {
  public const float LineupSeconds=4.5f,CountdownSeconds=4f,ArriveRadius=35f,ParkSlide=3f,DisperseSeconds=20f,RacingWait=12f,EmptyTimeout=120f,MinLife=480f,MaxLife=1200f,MoveAside=2.5f;
  public const int MinCars=3,MaxCars=6,MaxWaiting=10;
  public const float CrowdTimeout=300f,CallEvery=12f; // v12: a crowd that doesn't get big enough in 5 minutes goes home; more called every 12 s
  // Line up when two or more are waiting and nobody new pulled in for a few seconds (or after 40 s of waiting).
  // Grid slot k of n: rows of as many cars as fit across the road (up to 4), 7 m apart, the first row on the line.
  public static void Grid(int k,int n,float halfWidth,out float across,out float back){int per=Math.Max(1,Math.Min(4,(int)((halfWidth*2f-.6f)/3.2f)));per=Math.Min(per,Math.Max(1,n));int row=k/per,col=k%per,inRow=Math.Min(per,n-row*per);across=(col-(inRow-1)*.5f)*3.2f;back=row*7f;}
  // Slot k of n in a formation: across the road (m, + to the right of the race direction) and back from the front row.
  // Wide formations stay on the road (halfWidth: the road's half width).
  public static void Slot(GridFormation f,int k,int n,float halfWidth,out float across,out float back){
   float room=Math.Max(0f,halfWidth-1.1f);int fit=1+(int)(2f*room/2.4f); // cars that fit abreast, 2.4 m apart at least
   if(fit<2&&f!=GridFormation.SideBySide)f=GridFormation.SingleFile;
   switch(f){
    case GridFormation.TwoByTwo:{int row=k/2,inRow=Math.Min(2,n-row*2);across=(k%2-(inRow-1)*.5f)*Math.Min(3.4f,2f*room);back=row*7f;break;}
    case GridFormation.Staggered:{bool left=k%2==0;across=(left?-1f:1f)*Math.Min(1.75f,room);back=(k/2)*8f+(left?0f:4f);break;} // pole on the left, the other column half a row back
    case GridFormation.SingleFile:{across=0f;back=k*7.5f;break;}
    case GridFormation.Arrowhead:{int row=0,first=0,size=1;while(k>=first+size){first+=size;row++;size=Math.Min(row+1,fit);}int inRow=Math.Min(size,n-first);
     across=(k-first-(inRow-1)*.5f)*(inRow>1?Math.Min(3.3f,2f*room/(inRow-1)):0f);back=row*6.5f;break;}
    default:Grid(k,n,halfWidth,out across,out back);break;}
   across=Mathf.Clamp(across,-room,room);}
  public static float Depth(GridFormation f,int n,float halfWidth){float most=0f;for(int k=0;k<n;k++){float a,b;Slot(f,k,n,halfWidth,out a,out b);most=Math.Max(most,b);}return most;}
  public static string Name(GridFormation f){switch(f){case GridFormation.TwoByTwo:return "Two by two";case GridFormation.Staggered:return "Staggered";case GridFormation.SingleFile:return "Single file";case GridFormation.Arrowhead:return "Arrowhead";default:return "Side by side";}}
  public static bool ReadyToRace(int waiting,float sinceLastArrival,float gathering){return waiting>=2&&(sinceLastArrival>=3f||gathering>=40f);}
  // Grid slot k of n: side by side across the road, centred, 3.2 m apart.
  public static float SlotOffset(int k,int n){return (k-(n-1)*.5f)*3.2f;}
  // Random parking spot: 10-55 m behind or a little past the start line (never on the grid), lane edge or curb.
  public static bool ParkOffset(double u1,double u2,double u3,float halfWidth,out float back,out float side){back=(float)(-12+u1*67);side=(u2<.5?-1:1)*(u3<.5?Math.Max(1.5f,halfWidth-1.2f):halfWidth+.4f);return back<-8f||back>10f;}
  // Night: meets start 9 pm - 3 am (any time without day/night); morning (4:30 - 9 am) ends them.
  public static bool Night(bool dayNight,float hour){return !dayNight||hour>=21f||hour<3f;}
  public static bool Morning(bool dayNight,float hour){return dayNight&&hour>=4.5f&&hour<9f;}
  // A car on the road in line with a parked car and coming at it (or queued close behind it) needs it to move.
  public static bool InTheWay(float lateral,float distance,float closing,float speed){return Math.Abs(lateral)<2.6f&&distance<28f&&(closing>.2f||speed<.5f&&distance<12f);}
 }
 sealed class MeetCar {internal ushort Car,Prefab;internal uint Citizen;internal bool Arrived,Raced,Lined;internal Vector3 Park,From,To;internal Quaternion ParkRot,FromRot,ToRot;internal float MoveStart,MoveTime,NextMove;}
 sealed class Meet {internal bool Legal,Tested; /* v13: a legal Race maker race; its format set by the Race maker */internal Vector3 FinishAt,FinishDir;internal HeatFormat Format;internal readonly Dictionary<string,int> Kings=new Dictionary<string,int>();internal int Track;internal bool Called,Test,Police=true,Chase;internal int ChaseHeat,ChaseUnits;internal int Id;internal uint Seed;internal ushort Segment;internal Vector3 Spot,Along,Right;internal float HalfWidth,PhaseAt,Started,LastArrival,NextInvite,EndAt,EmptySince,NextTraffic;internal MeetPhase Phase;internal int Heats,Spectators;internal bool RealCalled,FinishCalled;internal int RealCount,FinishPeople; /* v14: real people at Race maker races, and at the finish */ internal readonly List<MeetCar> Cars=new List<MeetCar>();
  // this heat (engine v4): its checkpoints in race order, name and laps, the way the grid faces, the shared course
  // being built while the cars line up, how long the flare has been held for it
  internal List<Vector3> HeatSeq;internal string HeatName="Street race";internal int HeatLaps=1;internal Vector3 HeatAlong;internal CourseBuilder Builder;internal float GoWait;
  // the route's grid: its formation, and whether the player set the way it faces (else towards the first checkpoint)
  internal GridFormation Formation;internal bool FixedFacing;
  // v7: the night's theme (a car class, -1 open), this heat's rolling start, the lookouts' next look, a burnout contest
  internal int Theme=-1;internal bool Rolling;internal float NextLook,NextBurn,BurnUntil;internal ushort BurnA,BurnB;
  // v12: the real people there (MeetCrowd), when more are called and from how far, the cars wanted once the crowd is in
  internal int People,WantCars;internal float NextCall,CallRadius=600f;
  internal string Place;internal MeetRacer[] Racers;internal int RacersOf=-1; // v21: for MeetView, made again only when the cars there change
  internal List<Vector3> Gravel;} // v12: junctions of gravel roads round the meet (rally heats), looked up once
 public static class Meetups {
  static readonly List<Meet> meets=new List<Meet>();static readonly MeetCar[] held=new MeetCar[65536];static int nextId=1;static float clock,nextMeet=90,nextStep;
  public static volatile MeetView[] Published=new MeetView[0];public static volatile int Count,Total,Busted,Moved;
  public static volatile float PerTenMinutes=1f;public static volatile bool Enabled=true;public static volatile string Status="No race meet right now.";
  static float Hour{get{return SimulationManager.instance.m_currentDayTimeHour;}}
  public static bool NightTime{get{return MeetRules.Night(DayNight,Hour);}}
  public static volatile bool Lookouts=true,Tourism=true,Burnouts=true;public static volatile int Scattered,Contests; // panel switches; meets the lookouts saved, burnout contests
  // ---- the meet calendar: the next three meets, their themes rolled ahead (a theme night invites one car class) ----
  static readonly List<int> themes=new List<int>();public static volatile string[] Calendar=new string[0];static float nextPlan;
  static int RollTheme(){return SimulationManager.instance.m_randomizer.Int32(100u)<30?SimulationManager.instance.m_randomizer.Int32((uint)Math.Max(1,Garage.Classes.Length)):-1;}
  public static string ThemeName(int t){RacerClass[] c=Garage.Classes;return t>=0&&t<c.Length?c[t].Name+" night":"Open meet";}
  static void PlanAhead(){while(themes.Count<3)themes.Add(RollTheme());if(!Enabled||PerTenMinutes<=0f){Calendar=new[]{"Race meets are off (Races tab)."};return;}
   float first=Math.Max(0f,nextMeet-clock);List<string> lines=new List<string>();
   for(int i=0;i<3;i++)lines.Add((i==0?(meets.Count>0?"After this meet: ":"In about "+Math.Max(1,Mathf.RoundToInt(first/60f))+" min: "):"Then: ")+ThemeName(themes[i]));
   if(!NightTime)lines.Add("Meets gather at night (9 pm to 3 am).");Calendar=lines.ToArray();}
  static bool DayNight{get{return SimulationManager.instance.m_enableDayNight;}}
  // Simulation thread: pose of a held car (parked, moving to a spot, or waiting on the line).
  internal static bool Pose(ushort car,out Vector3 position,out Quaternion rotation,out Vector3 velocity){
   MeetCar m=held[car];position=Vector3.zero;rotation=Quaternion.identity;velocity=Vector3.zero;if(m==null)return false;
   float t=m.MoveTime<=0?1f:Mathf.Clamp01((clock-m.MoveStart)/m.MoveTime);float e=t*t*(3-2*t);position=Vector3.Lerp(m.From,m.To,e);rotation=Quaternion.Slerp(m.FromRot,m.ToRot,e);
   if(t<1f&&m.MoveTime>0)velocity=(m.To-m.From)/(m.MoveTime*60f);return true;
  }
  public static bool IsMeetCar(ushort car){return held[car]!=null;}
  static void Hold(MeetCar m,Vector3 to,Quaternion rot,float seconds){ref Vehicle v=ref VehicleManager.instance.m_vehicles.m_buffer[m.Car];Vehicle.Frame f=v.GetLastFrameData();bool was=held[m.Car]==m;m.From=was?Current(m):f.m_position;m.FromRot=was?m.ToRot:f.m_rotation;m.To=to;m.ToRot=rot;m.MoveStart=clock;m.MoveTime=seconds;held[m.Car]=m;}
  static Vector3 Current(MeetCar m){float t=m.MoveTime<=0?1f:Mathf.Clamp01((clock-m.MoveStart)/m.MoveTime);return Vector3.Lerp(m.From,m.To,t*t*(3-2*t));}
  static void Release(MeetCar m){if(held[m.Car]==m)held[m.Car]=null;}
  public static void Tick(float dt){
   clock+=dt;MeetCrowd.Tick(dt);
   foreach(Meet m in meets)if(m.Builder!=null)m.Builder.Step(dt); // race courses being built (RaceCourse.cs)
   if(Enabled&&PerTenMinutes>0&&meets.Count==0&&clock>=nextMeet&&MeetRules.Night(DayNight,Hour)){nextMeet=clock+StreetRules.Interval(PerTenMinutes/10f,SimulationManager.instance.m_randomizer.Int32(1,9999)/10000f);Begin(false);}
   if(clock>=nextPlan){nextPlan=clock+2f;PlanAhead();}
   RoadClosure.Tick(dt);if(clock<nextStep)return;nextStep=clock+.25f;
   foreach(Meet m in new List<Meet>(meets))Step(m);
   Count=meets.Count;Publish();
  }
  // Bridge: a meet on any quiet road in the city, run like one the player called.
  public static void Anywhere(){if(!Begin(false,0,true))Status="No quiet straight road found in the city.";}
  public static void Demo(){if(meets.Count>=2){Status="Two race meets are already running.";return;}if(!Begin(true))Status="No quiet straight road near the camera (needs a surface road 70 m+, away from police) or no allowed cars nearby.";}
  // v21, the player's citizen (PlayerMeet.cs). All on the simulation thread.
  // A meet for them to be asked to, at any time of the day; none when there is one already.
  internal static void Arrange(){if(Enabled&&meets.Count==0)Begin(false,0,true);}
  // Their own car becomes one of the meet's cars: it drives there, parks, lines up and races like the others.
  internal static bool Enlist(int meet,ushort car,uint citizen){if(car==0||held[car]!=null)return false;foreach(Meet m in meets){if(m.Id!=meet||m.Test||m.Phase==MeetPhase.Crowd||m.Phase==MeetPhase.Dispersing)continue;foreach(MeetCar c in m.Cars)if(c.Car==car)return true;
    if(Street.EligibleDriver(car,true)!=citizen||!Street.RouteTo(car,m.Spot-m.Along*(20f+SimulationManager.instance.m_randomizer.Int32(30u))))return false;m.Cars.Add(new MeetCar{Car=car,Prefab=VehicleManager.instance.m_vehicles.m_buffer[car].m_infoIndex,Citizen=citizen});Street.Reserve(car,true);return true;}return false;}
  // The player races these in racer mode: the cars at the kerb go their own way (made-up ones go altogether).
  internal static void Took(int meet,ushort[] cars){foreach(Meet m in meets)if(m.Id==meet)foreach(ushort id in cars){MeetCar c=m.Cars.Find(x=>x.Car==id);if(c==null||c.Raced||c.Lined||!Street.DriverLive(id,c.Prefab,c.Citizen))continue;c.Raced=true;Release(c);Street.Reserve(id,false);if(Street.IsGenerated(id))Street.Despawn(id);else Street.ResumeJourney(id);}}
  static MeetRacer[] Racers(Meet m){int s=17;foreach(MeetCar c in m.Cars)if(c.Arrived&&!c.Raced&&!c.Lined)s=s*31+c.Car;if(s==m.RacersOf&&m.Racers!=null)return m.Racers;m.RacersOf=s;List<MeetRacer> l=new List<MeetRacer>();
   foreach(MeetCar c in m.Cars){if(!c.Arrived||c.Raced||c.Lined||c.Citizen!=0&&c.Citizen==PlayerLife.Id)continue;VehicleInfo v=VehicleManager.instance.m_vehicles.m_buffer[c.Car].Info;if(v==null)continue;string n=null;try{n=c.Citizen!=0?CitizenManager.instance.GetCitizenName(c.Citizen):VehicleManager.instance.GetVehicleName(c.Car);}catch(Exception){}l.Add(new MeetRacer{Car=c.Car,Model=v.name,Name=n??"",Class=Garage.ClassOf(v.name)});}
   return m.Racers=l.ToArray();}
  static string Place(Meet m){if(m.Place!=null)return m.Place;string road=null,area=null;try{if(m.Segment!=0)road=NetManager.instance.GetSegmentName(m.Segment);byte d=DistrictManager.instance.GetDistrict(m.Spot);if(d!=0)area=DistrictManager.instance.GetDistrictName(d);}catch(Exception){}return m.Place=CimRules.Where(road,area);}
  static bool Begin(bool demo){return Begin(demo,0);}
  internal static bool Begin(bool demo,int track){return Begin(demo,track,demo);}
  // track: a route id (0 = any route when routes are used for meets, else a random quiet road).
  internal static bool Begin(bool demo,int track,bool called){
   Vector3 center=SimulationManager.instance.m_simulationView.m_position;ushort seg=0;Vector3 spot=Vector3.zero,along=Vector3.forward;float half=4;
   Track route=track!=0?Tracks.Find(track):Tracks.UseForMeets?PickTrack(demo?center:Vector3.zero,demo):null;
   if(route!=null){if(!RouteSpot(route,out seg,out spot,out along,out half))route=null;}
   if(route==null&&!Spot(demo?center:Vector3.zero,demo,out seg,out spot,out along,out half))return false;
   uint seed=SimulationManager.instance.m_randomizer.UInt32(uint.MaxValue);
   Meet m=new Meet{Track=route!=null?route.Id:0,Called=called,Id=nextId++,Seed=seed,Segment=seg,Spot=spot,Along=along,Right=Vector3.Cross(Vector3.up,along).normalized,HalfWidth=half,Started=clock,PhaseAt=clock,LastArrival=clock,Phase=MeetPhase.Gathering,NextInvite=clock+25,EmptySince=clock};
   m.EndAt=clock+MeetRules.MinLife+(seed%1000u)/1000f*(MeetRules.MaxLife-MeetRules.MinLife);m.Spectators=8+(int)(seed%7u)+League.Crowd();if(route!=null){m.Formation=route.Formation;m.FixedFacing=Faced(route);}
   if(!called&&ProTrack.Auto&&RoadClosure.On&&seed%4u==0u){m.Legal=true;m.Police=false;} /* (v32: now and then the city holds a professional race: closed roads, curbs, barriers, spectators) */
   if(!called){PlanAhead();m.Theme=themes[0];themes.RemoveAt(0);} // the calendar's next meet (a theme night invites one class)
   int want=MeetRules.MinCars+SimulationManager.instance.m_randomizer.Int32((uint)(MeetRules.MaxCars-MeetRules.MinCars+1));
   // v12: the people first - the cars come once enough are there (Step: Crowd)
   if(MeetCrowd.RealPeople){m.WantCars=want;m.Phase=MeetPhase.Crowd;m.NextCall=clock+MeetRules.CallEvery;int n=MeetCrowd.Call(m.Id,LinePoint(m),m.Along,m.HalfWidth,MeetCrowd.PeopleNeeded+8,m.CallRadius);
    if(n==0){m.CallRadius=1100f;n=MeetCrowd.Call(m.Id,LinePoint(m),m.Along,m.HalfWidth,MeetCrowd.PeopleNeeded+8,m.CallRadius);}if(n==0)return false;
    meets.Add(m);Total++;Count=meets.Count;Status="Race meet forming "+(route!=null?"at \""+route.Name+"\" ":"")+StreetNews.PlaceAt(spot)+": "+n+" people walking over (the cars come at "+(MeetCrowd.PeopleNeeded+1)+").";
    StreetNews.PostAt(StreetNews.Witness,"People are drifting towards a quiet road "+StreetNews.PlaceAt(spot)+"... smells like a street race meet tonight. #racemeet",spot);return true;}
   Invite(m,want);
   if(m.Theme>=0&&m.Cars.Count<2){m.Theme=-1;Invite(m,want-m.Cars.Count);} // not enough of that class about: an open meet
   if(m.Cars.Count==0)return false;
   if(m.Theme>=0){RaceNews.Add(0,0,NewsKind.Theme,0f,ThemeName(m.Theme)+" tonight "+StreetNews.PlaceAt(spot)+"!");StreetNews.PostAt(StreetNews.Witness,"It's "+ThemeName(m.Theme).ToLowerInvariant()+" at tonight's race meet "+StreetNews.PlaceAt(spot)+"! #racemeet",spot);}
   meets.Add(m);Total++;Count=meets.Count;Status="Race meet "+(route!=null?"at \""+route.Name+"\" ":"")+StreetNews.PlaceAt(spot)+": "+m.Cars.Count+" cars on the way.";
   StreetNews.PostAt(StreetNews.Witness,"Word is there's a street race meet tonight "+StreetNews.PlaceAt(spot)+". Cars are already rolling in. #racemeet",spot);
   return true;
  }
  // More cars head to the meet while it runs.
  static void Invite(Meet m,int count){int added=0;bool theme=m.Theme>=0;foreach(ushort id in Street.Candidates(m.Spot,theme?2500f:1500f,count*(theme?12:3))){if(added>=count)break;if(held[id]!=null)continue;ref Vehicle v=ref VehicleManager.instance.m_vehicles.m_buffer[id];
    if(theme&&(v.Info==null||Garage.ClassOf(v.Info.name)!=m.Theme))continue;uint c=Street.EligibleDriver(id);if(c==0)continue;
    Vector3 dest=m.Spot-m.Along*(20f+SimulationManager.instance.m_randomizer.Int32(30u));if(!Street.RouteTo(id,dest))continue;m.Cars.Add(new MeetCar{Car=id,Prefab=v.m_infoIndex,Citizen=c});Street.Reserve(id,true);added++;}}
  // A straight surface road (not highway, bridge or tunnel) 70 m+ long, far from police stations and patrols.
  static bool Spot(Vector3 near,bool demo,out ushort segment,out Vector3 spot,out Vector3 along,out float half){
   segment=0;spot=Vector3.zero;along=Vector3.forward;half=4;NetManager nm=NetManager.instance;NetSegment[] segs=nm.m_segments.m_buffer;
   // Near the camera: the roads around it from the segment grid (random picks from the whole city rarely land within
   // 600 m in a big city); otherwise random roads anywhere.
   List<ushort> local=null;if(demo){local=new List<ushort>();int x0=Mathf.Clamp((int)((near.x-600)/64+135),0,269),x1=Mathf.Clamp((int)((near.x+600)/64+135),0,269),z0=Mathf.Clamp((int)((near.z-600)/64+135),0,269),z1=Mathf.Clamp((int)((near.z+600)/64+135),0,269);
    for(int z=z0;z<=z1;z++)for(int x=x0;x<=x1;x++){ushort g=nm.m_segmentGrid[z*270+x];int guard=0;while(g!=0&&guard++<65536){if(local.Count<4000)local.Add(g);g=segs[g].m_nextGridSegment;}}if(local.Count==0)return false;}
   for(int attempt=0;attempt<(demo?Math.Min(local.Count*2,1200):400);attempt++){ushort id=demo?local[SimulationManager.instance.m_randomizer.Int32((uint)local.Count)]:(ushort)SimulationManager.instance.m_randomizer.Int32(1,segs.Length-1);ref NetSegment s=ref segs[id];
    if((s.m_flags&NetSegment.Flags.Created)==0||s.Info==null||s.Info.m_netAI==null||s.Info.m_netAI.GetType()!=typeof(RoadAI)||((RoadAI)s.Info.m_netAI).m_highwayRules||s.m_averageLength<70f)continue;
    if(demo&&(s.m_middlePosition-near).sqrMagnitude>600f*600f)continue;
    Vector3 a=nm.m_nodes.m_buffer[s.m_startNode].m_position,b=nm.m_nodes.m_buffer[s.m_endNode].m_position;Vector3 d=b-a;d.y=0;if(d.sqrMagnitude<1)continue;
    if(Vector3.Dot(s.m_startDirection.normalized,-s.m_endDirection.normalized)<.95f)continue; // straight
    if(PoliceNear(s.m_middlePosition,demo?250f:500f))continue;
    if(!demo&&attempt<300&&Street.PeopleNear(s.m_middlePosition,200f)>400f)continue; // v12: a quiet road away from the busy middle of town (any road after 300 tries)
    segment=id;spot=s.m_middlePosition;along=d.normalized;if(SimulationManager.instance.m_randomizer.Int32(2u)==0)along=-along;half=Math.Max(3f,s.Info.m_halfWidth-s.Info.m_pavementWidth);return true;}
   return false;
  }
  static bool PoliceNear(Vector3 p,float radius){
   Building[] b=BuildingManager.instance.m_buildings.m_buffer;for(int i=1;i<b.Length;i++){if((b[i].m_flags&Building.Flags.Created)==0||b[i].Info==null||!(b[i].Info.m_buildingAI is PoliceStationAI))continue;if((b[i].m_position-p).sqrMagnitude<radius*radius)return true;}
   foreach(ushort id in Street.NearbyVehicles(p,Math.Min(radius,300f))){Vehicle v=VehicleManager.instance.m_vehicles.m_buffer[id];if(v.Info!=null&&v.Info.m_vehicleAI is PoliceCarAI&&(v.m_flags&Vehicle.Flags.Spawned)!=0)return true;}
   return false;
  }
  static Vector3 HeatDir(Meet m){return m.HeatAlong.sqrMagnitude>.5f?m.HeatAlong:m.Along;}
  static Vector3 LinePoint(Meet m){return m.Spot+HeatDir(m)*15f;}
  static void End(Meet m,string why,string chirp,bool hurry=false){Disperse(m,hurry);Status=why;if(chirp!=null)StreetNews.PostAt(StreetNews.Witness,chirp,m.Spot);}
  // v24 the closed roads of a legal race (RoadClosure.cs): closed as soon as its course is known, until its last car is in.
  static void Roads(Meet m){if(!m.Legal||!RoadClosure.On)return;bool racing=m.Phase==MeetPhase.Racing;if(racing?clock-m.PhaseAt>=MeetRules.RacingWait&&!Street.MeetRuns(m.Id):m.Phase!=MeetPhase.Lineup&&m.Phase!=MeetPhase.Countdown)return;
   if(!racing&&m.Builder!=null&&m.Builder.Course.Ready&&!RoadClosure.Has(m.Id))RoadClosure.Close(m.Id,m.Builder.Course,m.Format!=HeatFormat.Joker);RoadClosure.Keep(m.Id,racing);if(!racing&&m.Builder!=null&&m.Builder.Course.Ready&&m.Builder.Course.Piled.Count>0&&!humps.ContainsKey(m.Id))humps[m.Id]=new DirtStrip{Of=m.Builder.Course,Course=m.Builder.Course,Jumps=true};}
  // v28: the jumps on the closed courses, to be drawn for as long as the streets are closed.
  static readonly Dictionary<int,DirtStrip> humps=new Dictionary<int,DirtStrip>();static readonly List<DirtStrip> humped=new List<DirtStrip>();
  internal static List<DirtStrip> Humped(){humped.Clear();if(humps.Count==0)return humped;foreach(int id in new List<int>(humps.Keys))if(RoadClosure.Has(id))humped.Add(humps[id]);else humps.Remove(id);return humped;}
  // The countdown waits until the course is clear: the traffic on it drives off, for so long; then what is left is taken off it.
  const float ClearFor=18f;
  static bool Clearing(Meet m,float inPhase){if(!m.Legal||!RoadClosure.On||m.Builder==null||inPhase>MeetRules.LineupSeconds+ClearFor)return false;if(!m.Builder.Done){Status="Race maker: laying the course.";return true;}int n=RoadClosure.Left(m.Id);if(n==0)return false;Status="Closing the roads: "+n+(n==1?" vehicle":" vehicles")+" still on the course.";return true;}
  static void Step(Meet m){
   Roads(m);
   m.Cars.RemoveAll(delegate(MeetCar c){if(Street.DriverLive(c.Car,c.Prefab,c.Citizen)&&!RoadDrama.CrashEngine.Owns(c.Car))return false;Release(c);Street.Reserve(c.Car,false);return true;});
   float inPhase=clock-m.PhaseAt;if(m.Phase==MeetPhase.Dispersing){if(inPhase>=MeetRules.DisperseSeconds)meets.Remove(m);return;}
   // A Race maker race: the meet waits for it, with its flares and its people at the finish (v22: they went home 12 s after the start).
   if(m.Test&&m.Phase==MeetPhase.Racing&&inPhase>=MeetRules.RacingWait){if(!Street.MeetRuns(m.Id)){End(m,"Race maker: race done.",null);return;}if(MeetCrowd.RealPeople)m.People=MeetCrowd.There(m.Id);return;}
   // A patrol car that happens to come by: everyone scatters, whoever is lined up is chased.
   if(m.Test&&m.Phase==MeetPhase.Gathering&&m.Heats>0){End(m,"Race maker: race done.",null);return;} // a Race maker race is one heat
   // lookouts down the road: a patrol coming (350 m) and most of the time the meet scatters before it gets there
   if(Lookouts&&m.Police&&m.Phase!=MeetPhase.Racing&&clock>=m.NextLook){m.NextLook=clock+2f;
    if(PatrolNear(m.Spot,350f)&&!Street.CopSees(m.Spot)){if(SimulationManager.instance.m_randomizer.Int32(100u)<70){Scattered++;RaceNews.Add(0,0,NewsKind.Lookout,0f,"Lookouts spot a patrol - the meet "+StreetNews.PlaceAt(m.Spot)+" scatters!");End(m,"Lookouts spotted a patrol: the meet scattered before it got there.","Cops coming! The race meet "+StreetNews.PlaceAt(m.Spot)+" just vanished into the night. #racemeet",true);return;}m.NextLook=clock+30f;}}
   // a crowd draws people: entertainment and a pull for tourists round the meet
   // v14 (user: "For the street racing, both illegal and legal races, real people will be in the crowd"): a Race maker race
   // (illegal or legal) calls real residents to its start line too - the race doesn't wait for them, the made-up fans
   // only fill the gap - and every race with a finish away from the start sends people to the finish line once the
   // cars line up, to watch them come in
   if(MeetCrowd.RealPeople){
    if(m.Test&&!m.RealCalled){m.RealCalled=true;m.RealCount=MeetCrowd.Call(m.Id,LinePoint(m),m.Along,m.HalfWidth,16,900f);}
    if(!m.FinishCalled&&(m.Phase==MeetPhase.Lineup||m.Phase==MeetPhase.Countdown||m.Phase==MeetPhase.Racing)&&m.FinishAt.sqrMagnitude>1f&&(m.FinishAt-m.Spot).sqrMagnitude>80f*80f){
     m.FinishCalled=true;m.FinishPeople=MeetCrowd.Call(m.Id,m.FinishAt,m.FinishDir.sqrMagnitude>.01f?m.FinishDir:m.Along,m.HalfWidth,12,800f);}}
   if(m.Phase==MeetPhase.Crowd||MeetCrowd.RealPeople)m.People=MeetCrowd.There(m.Id);
   if(Tourism){int crowd=(MeetCrowd.RealPeople?m.People+(m.Test?Math.Max(0,m.Spectators-m.RealCount):0):m.Spectators)+m.Cars.Count;ImmaterialResourceManager.instance.AddResource(ImmaterialResourceManager.Resource.Entertainment,crowd/2,m.Spot,300f);ImmaterialResourceManager.instance.AddResource(ImmaterialResourceManager.Resource.Attractiveness,crowd/4,m.Spot,300f);}
   if(m.Police&&m.Phase!=MeetPhase.Racing&&Street.CopSees(m.Spot)){Busted++;List<ushort> lined=new List<ushort>();foreach(MeetCar c in m.Cars)if(c.Lined&&!c.Raced)lined.Add(c.Car);
    Disperse(m,true);if(lined.Count>0)Street.PursueCars(lined,false);StreetNews.Post(StreetNews.Police,"A patrol rolled up on an illegal street race meet "+StreetNews.PlaceAt(m.Spot)+". Drivers scattering! #racemeet",lined.Count>0?lined[0]:(ushort)0);Status="A passing patrol broke up the race meet.";return;}
   // v12: the crowd gathering - more called in while it's short; more than PeopleNeeded there: the cars come
   if(m.Phase==MeetPhase.Crowd){int there=m.People,coming=MeetCrowd.Coming(m.Id),need=MeetCrowd.PeopleNeeded;
    if(there>need){m.Phase=MeetPhase.Gathering;m.PhaseAt=clock;m.LastArrival=clock;m.EmptySince=clock;Invite(m,m.WantCars);if(m.Theme>=0&&m.Cars.Count<2){m.Theme=-1;Invite(m,m.WantCars-m.Cars.Count);}
     Status="Race meet "+StreetNews.PlaceAt(m.Spot)+": "+there+" people there - "+m.Cars.Count+" cars on the way.";StreetNews.PostAt(StreetNews.Witness,"There's a real crowd at the race meet "+StreetNews.PlaceAt(m.Spot)+" now - here come the cars! #racemeet",m.Spot);return;}
    if(clock>=m.NextCall&&there+coming<need+8){m.NextCall=clock+MeetRules.CallEvery;m.CallRadius=Math.Min(MeetCrowd.CallMax,m.CallRadius+250f);MeetCrowd.Call(m.Id,LinePoint(m),m.Along,m.HalfWidth,Math.Min(12,need+8-there-coming),m.CallRadius);}
    if(inPhase>MeetRules.CrowdTimeout||there+coming==0&&inPhase>60f){End(m,"Race meet fizzled: only "+there+" people turned up.",null);return;}
    Status="Race meet forming "+StreetNews.PlaceAt(m.Spot)+": "+there+" there, "+coming+" on the way (the cars come at "+(need+1)+").";return;}
   bool idle=m.Phase==MeetPhase.Gathering;
   if(idle&&!m.Called&&MeetRules.Morning(DayNight,Hour)){End(m,"Race meet over: the sun is coming up.","Sun's coming up, the race meet "+StreetNews.PlaceAt(m.Spot)+" is breaking up. #racemeet");return;} // a meet you called runs any time of day
   if(idle&&clock>=m.EndAt){End(m,"Race meet over: they called it a night.","That's a wrap for tonight's race meet "+StreetNews.PlaceAt(m.Spot)+". #racemeet");return;}
   int waiting=0;foreach(MeetCar c in m.Cars)if(!c.Raced&&!c.Lined)waiting++;
   if(m.Cars.Count==0){if(clock-m.EmptySince>MeetRules.EmptyTimeout){End(m,"Race meet fizzled: nobody showed up.",null);return;}}else m.EmptySince=clock;
   if(clock>=m.NextInvite){m.NextInvite=clock+25f+SimulationManager.instance.m_randomizer.Int32(21u);if(waiting<MeetRules.MaxWaiting)Invite(m,1+SimulationManager.instance.m_randomizer.Int32(3u));}
   // Arrivals park at a random free spot; parked cars move aside for traffic.
   foreach(MeetCar c in m.Cars){if(c.Arrived||c.Raced)continue;Vector3 p=VehicleManager.instance.m_vehicles.m_buffer[c.Car].GetLastFramePosition();if((p-m.Spot).sqrMagnitude<MeetRules.ArriveRadius*MeetRules.ArriveRadius){c.Arrived=true;Park(m,c,false,Vector3.zero);m.LastArrival=clock;}}
   if(clock>=m.NextTraffic){m.NextTraffic=clock+1f;Traffic(m);}
   Burnout(m);
   switch(m.Phase){
    case MeetPhase.Gathering:{int ready=0;foreach(MeetCar c in m.Cars)if(c.Arrived&&!c.Raced&&!c.Lined)ready++;if(MeetRules.ReadyToRace(ready,clock-m.LastArrival,inPhase))StartLineup(m);break;}
    case MeetPhase.Lineup:if(inPhase>=MeetRules.LineupSeconds&&!Clearing(m,inPhase)){if(m.Legal)RoadClosure.Clear(m.Id);m.Phase=MeetPhase.Countdown;m.PhaseAt=clock;}break;
    case MeetPhase.Countdown:if(inPhase>=MeetRules.CountdownSeconds)Go(m);break;
    case MeetPhase.Racing:if(inPhase>=MeetRules.RacingWait){m.Phase=MeetPhase.Gathering;m.PhaseAt=clock;}break; // back to hanging out; next heat when ready
   }
  }
  static bool PatrolNear(Vector3 p,float radius){foreach(ushort id in Street.NearbyVehicles(p,radius)){ref Vehicle v=ref VehicleManager.instance.m_vehicles.m_buffer[id];if(v.Info!=null&&v.Info.m_vehicleAI is PoliceCarAI&&(v.m_flags&Vehicle.Flags.Spawned)!=0&&(v.GetLastFramePosition()-p).sqrMagnitude<radius*radius)return true;}return false;}
  // A burnout contest between heats: two parked cars light up their tyres for six seconds; the crowd picks the winner
  // (the bigger engine, more often).
  static void Burnout(Meet m){if(!Burnouts||m.Test)return;
   if(m.BurnUntil>0f){if(m.Phase!=MeetPhase.Gathering||clock<m.BurnUntil)return;m.BurnUntil=0f;MeetCar a=null,b=null;foreach(MeetCar c in m.Cars){if(c.Car==m.BurnA)a=c;if(c.Car==m.BurnB)b=c;}m.BurnA=m.BurnB=0;if(a==null||b==null)return;
    VehicleInfo ia=VehicleManager.instance.m_vehicles.m_buffer[a.Car].Info,ib=VehicleManager.instance.m_vehicles.m_buffer[b.Car].Info;int sa=1+(ia!=null?Garage.ClassOf(ia.name):0),sb=1+(ib!=null?Garage.ClassOf(ib.name):0);
    bool first=SimulationManager.instance.m_randomizer.Int32((uint)(sa+sb))<sa;MeetCar w=first?a:b,l=first?b:a;Contests++;League.Cheer(w.Car,w.Citizen,5);RaceNews.Add(w.Car,l.Car,NewsKind.Burnout);return;}
   if(m.Phase!=MeetPhase.Gathering||m.Heats==0||clock<m.NextBurn)return;m.NextBurn=clock+40f+SimulationManager.instance.m_randomizer.Int32(30u);if(SimulationManager.instance.m_randomizer.Int32(100u)>=45)return;
   List<MeetCar> parked=new List<MeetCar>();foreach(MeetCar c in m.Cars)if(c.Arrived&&!c.Raced&&!c.Lined&&(clock-c.MoveStart)>c.MoveTime)parked.Add(c);if(parked.Count<2)return;
   int i=SimulationManager.instance.m_randomizer.Int32((uint)parked.Count),j=(i+1+SimulationManager.instance.m_randomizer.Int32((uint)(parked.Count-1)))%parked.Count;m.BurnA=parked[i].Car;m.BurnB=parked[j].Car;m.BurnUntil=clock+6f;}
  // A random free parking spot (curb only when moving aside for traffic), at least 6.5 m from other parked cars.
  static void Park(Meet m,MeetCar c,bool curb,Vector3 avoid){
   Vector3 line=m.Spot+m.Along*15f;float y=VehicleManager.instance.m_vehicles.m_buffer[c.Car].GetLastFramePosition().y;Vector3 best=Vector3.zero;
   for(int t=0;t<24&&best==Vector3.zero;t++){float back,side;double u1=SimulationManager.instance.m_randomizer.Int32(1000u)/1000.0,u2=SimulationManager.instance.m_randomizer.Int32(1000u)/1000.0,u3=curb?.9:SimulationManager.instance.m_randomizer.Int32(1000u)/1000.0;if(!MeetRules.ParkOffset(u1,u2,u3,m.HalfWidth,out back,out side))continue;
    Vector3 p=line-m.Along*back+m.Right*side;p.y=y;if(avoid!=Vector3.zero&&(p-avoid).sqrMagnitude<15f*15f)continue;bool clash=false;foreach(MeetCar o in m.Cars)if(o!=c&&o.Arrived&&!o.Raced&&(o.Park-p).sqrMagnitude<6.5f*6.5f){clash=true;break;}if(!clash)best=p;}
   if(best==Vector3.zero){best=line-m.Along*(30f+m.Cars.IndexOf(c)*7f)+m.Right*(m.HalfWidth+.4f);best.y=y;}
   c.Park=best;c.ParkRot=Quaternion.LookRotation(SimulationManager.instance.m_randomizer.Int32(3u)==0?-m.Along:m.Along);c.NextMove=clock+6f;Hold(c,best,c.ParkRot,curb?MeetRules.MoveAside:MeetRules.ParkSlide);
  }
  // Traffic coming down the road at a parked car (or queued behind it): the parked car pulls out and re-parks on the curb.
  static void Traffic(Meet m){
   foreach(MeetCar c in m.Cars){if(!c.Arrived||c.Raced||c.Lined||clock<c.NextMove)continue;
    foreach(ushort id in Street.NearbyVehicles(c.Park,28f)){if(id==c.Car||held[id]!=null||Street.IsRacer(id))continue;ref Vehicle o=ref VehicleManager.instance.m_vehicles.m_buffer[id];if(o.Info==null||(o.m_flags&Vehicle.Flags.Spawned)==0||(o.Info.m_vehicleType&VehicleInfo.VehicleType.Car)==0)continue;
     Vector3 op=o.GetLastFramePosition(),toPark=c.Park-op;toPark.y=0;float lateral=Vector3.Dot(op-c.Park,m.Right),distance=toPark.magnitude;Vector3 vel=o.GetLastFrameVelocity();float closing=distance>.1f?Vector3.Dot(vel,toPark/distance):0f;
     if(MeetRules.InTheWay(lateral,distance,closing,vel.magnitude)){Park(m,c,true,op);Moved++;break;}}}
  }
  // Who races this heat: 2-4 of the parked cars that have not raced, picked at random.
  static void StartLineup(Meet m){
   List<MeetCar> pool=new List<MeetCar>();foreach(MeetCar c in m.Cars)if(c.Arrived&&!c.Raced&&!c.Lined)pool.Add(c);if(pool.Count<2)return;
   int n=RaceRules.GroupSize(SimulationManager.instance.m_randomizer.Int32(100u),pool.Count);for(int i=pool.Count-1;i>0;i--){int j=SimulationManager.instance.m_randomizer.Int32((uint)(i+1));MeetCar t=pool[i];pool[i]=pool[j];pool[j]=t;}
   // the heat's format: a drag race down the meet's road, a duel (rivals first; some for pink slips), an elimination
   // circuit - or a plain race (test races always)
   // v7: an outrun, a cannonball run across town, a Blacklist challenge, a crew-vs-crew team race, a drift battle, a
   // time attack; a circuit may start rolling behind the pace
   m.Format=HeatFormat.Race;m.BurnUntil=0f;m.BurnA=m.BurnB=0;ref ColossalFramework.Math.Randomizer rnd=ref SimulationManager.instance.m_randomizer;int roll=rnd.Int32(100u);bool open=m.Track==0;
   if(League.Formats&&!m.Test&&!m.Legal){
    if(open&&roll<12)m.Format=HeatFormat.Drag;
    else if(open&&roll<20){m.Format=HeatFormat.Outrun;n=2;RivalsFirst(pool);}
    else if(open&&roll<27)m.Format=HeatFormat.Cannonball;
    else if(roll<(open?50:28)){n=2;if(Listed(pool)&&rnd.Int32(100u)<40)m.Format=HeatFormat.Challenge;else{m.Format=rnd.Int32(100u)<25?HeatFormat.PinkSlip:HeatFormat.Duel;RivalsFirst(pool);}}
    else if(roll<(open?58:36)&&pool.Count>=4){m.Format=HeatFormat.Team;n=pool.Count>=6&&rnd.Int32(2u)==0?6:4;}
    else if(roll<(open?65:43))m.Format=HeatFormat.Drift;
    else if(roll<(open?72:51))m.Format=HeatFormat.TimeAttack;
    else if(open&&roll<80&&GravelAround(m).Count>=4)m.Format=HeatFormat.Rally;} // v12: a rally stage on the dirt roads round the meet
   if(ForceFormat>=0){m.Format=(HeatFormat)ForceFormat;if(m.Format==HeatFormat.Duel||m.Format==HeatFormat.PinkSlip||m.Format==HeatFormat.Outrun||m.Format==HeatFormat.Challenge)n=2;else if(m.Format==HeatFormat.Team)n=Math.Min(pool.Count,Math.Max(n,4));}
   Prepare(m,n);if(m.Format==HeatFormat.Race&&League.Formats&&!m.Test&&m.HeatLaps>=2&&n>=3&&roll>=51&&roll<71)m.Format=HeatFormat.Elimination;
   m.Rolling=League.Formats&&!m.Test&&m.HeatLaps>=2&&(m.Format==HeatFormat.Race||m.Format==HeatFormat.Team||m.Format==HeatFormat.Elimination)&&rnd.Int32(100u)<35;
   if(ForceFormat>=0)m.Rolling=ForceRolling&&m.HeatLaps>=2;
   if(m.HeatSeq!=null)m.HeatName=(m.Legal&&!m.Test?"Pro ":"")+Prefix(m.Format)+m.HeatName+(m.Theme>=0?" ("+ThemeName(m.Theme).ToLowerInvariant()+")":"");
   if(m.Format==HeatFormat.Handicap)Handicap.Front(pool,n,c=>c.Prefab); /* (v22) */
   LineUp(m,pool,n,MeetRules.LineupSeconds-.5f);
   m.Phase=MeetPhase.Lineup;m.PhaseAt=clock;m.Heats++;Status="Race meet: "+n+" racers lining up (heat "+m.Heats+").";
   StreetNews.PostAt(StreetNews.Witness,n+" cars just rolled up to the start line at the race meet "+StreetNews.PlaceAt(m.Spot)+". Flares are out! #racemeet",m.Spot);
  }
  static string Prefix(HeatFormat f){switch(f){case HeatFormat.Duel:return "Duel: ";case HeatFormat.PinkSlip:return "Pink slips: ";case HeatFormat.Elimination:return "Elimination: ";case HeatFormat.Outrun:return "Outrun: ";
    case HeatFormat.Team:return "Team race: ";case HeatFormat.Drift:return "Drift battle: ";case HeatFormat.TimeAttack:return "Time attack: ";case HeatFormat.Challenge:return "Blacklist challenge: ";case HeatFormat.Rally:return "Rally: ";case HeatFormat.Handicap:return "Handicap: ";case HeatFormat.Joker:return "Joker lap: ";}return "";}
  // A racer on the Blacklist in the pool: put first (a challenger takes them on).
  static bool Listed(List<MeetCar> pool){Profile[] bl=League.Blacklist;for(int i=0;i<pool.Count;i++){uint k=League.KeyOf(pool[i].Car,pool[i].Citizen);foreach(Profile p in bl)if(p.Key==k){MeetCar c=pool[i];pool.RemoveAt(i);pool.Insert(0,c);return pool.Count>=2;}}return false;}
  // Flare drops: racers go to a random finish across town.
  static void Go(Meet m){
   if(m.Builder!=null&&!m.Builder.Done&&m.GoWait<12f){m.GoWait+=.25f;return;} // the course is still being built: hold the flare
   if(m.Legal)RoadClosure.Clear(m.Id);
   List<ushort> racers=new List<ushort>();foreach(MeetCar c in m.Cars)if(c.Lined&&!c.Raced){c.Raced=true;c.Lined=false;Release(c);racers.Add(c.Car);}
   foreach(ushort id in racers)Street.Reserve(id,false);
   bool started=false;RaceCourse course=m.Builder!=null&&m.Builder.Course.Ready?m.Builder.Course:null;
   if(course!=null){course.Legal=m.Legal;if(course.Branches!=null)foreach(RaceCourse b in course.Branches)b.Legal=m.Legal;ShortcutWork.Same(course);} // (v13: a legal race - no speed cameras)
   if(m.Builder!=null&&!m.Builder.Done)m.Builder.Abort();m.Builder=null;m.GoWait=0f;
   if(m.HeatSeq!=null)started=Street.BeginTrackRace(racers,m.HeatSeq,m.Id,m.HeatLaps,m.HeatName,m.Police,m.Track,course,m.Format,m.Rolling);
   else{Vector3 goal;started=Street.FarFinish(LinePoint(m),m.Along,out goal)&&Street.BeginMeetRace(racers,goal,m.Along,m.Id);}
   if(course!=null)Debug.Log("[StreetRacing] Race course \""+course.Name+"\": "+course.Count+" points, "+course.LapLength.ToString("F0")+" m"+(course.Closed?" a lap, "+course.Laps+" laps":"")+(started?"":" (race did not start)"));
   else if(m.HeatSeq!=null)Debug.Log("[StreetRacing] No race course (path not found in time): racers use their own routes this heat.");
   if(!started){foreach(ushort id in racers){if(Street.IsGenerated(id))Street.Despawn(id);else Street.ResumeJourney(id);}}
   m.Phase=MeetPhase.Racing;m.PhaseAt=clock;Status="Race meet: heat "+m.Heats+" is off!";
  }
  // The meet's heat winners; at the end, the one with the most is its king.
  internal static void HeatWon(int meetId,string name){foreach(Meet m in meets)if(m.Id==meetId){int w;m.Kings.TryGetValue(name,out w);m.Kings[name]=w+1;}}
  static void RivalsFirst(List<MeetCar> pool){for(int i=0;i<pool.Count;i++)for(int j=i+1;j<pool.Count;j++)if(League.RivalKeys(League.KeyOf(pool[i].Car,pool[i].Citizen),League.KeyOf(pool[j].Car,pool[j].Citizen))){MeetCar a=pool[i],b=pool[j];pool.Remove(a);pool.Remove(b);pool.Insert(0,b);pool.Insert(0,a);return;}}
  static void Disperse(Meet m,bool hurry=false){RoadClosure.Open(m.Id);PlayerLife.MeetOver(m.Id,hurry);MeetCrowd.SendHome(m.Id,hurry);string king=null;int most=0,heats=0;foreach(KeyValuePair<string,int> k in m.Kings){heats+=k.Value;if(k.Value>most){most=k.Value;king=k.Key;}}
   if(king!=null&&heats>=2)RaceNews.Add(0,0,NewsKind.Final,0f,king+" is King of the meet ("+most+" of "+heats+" heats)");m.Kings.Clear();if(m.Builder!=null){m.Builder.Abort();m.Builder=null;}foreach(MeetCar c in m.Cars){Release(c);Street.Reserve(c.Car,false);if(c.Raced)continue;if(Street.IsGenerated(c.Car))Street.Despawn(c.Car);else Street.ResumeJourney(c.Car);}m.Cars.Clear();m.Phase=MeetPhase.Dispersing;m.PhaseAt=clock;}
  static void Publish(){MeetView[] views=new MeetView[meets.Count];for(int i=0;i<meets.Count;i++){Meet m=meets[i];Vector3 along=HeatDir(m);views[i]=new MeetView{Running=Street.MeetRuns(m.Id),Segment=m.Segment,Test=m.Test,Legal=m.Legal,Place=Place(m),Racers=Racers(m),Track=m.Track,Id=m.Id,Seed=m.Seed,Spot=m.Spot,Line=LinePoint(m),Along=along,Right=Vector3.Cross(Vector3.up,along).normalized,HalfWidth=m.HalfWidth,Phase=m.Phase,PhaseTime=clock-m.PhaseAt,Spectators=MeetCrowd.RealPeople?(m.Test?Math.Max(0,m.Spectators-m.RealCount):0):m.Spectators,RealFinish=m.FinishPeople,People=m.People,Needed=MeetCrowd.PeopleNeeded+1,FlaresUp=m.Phase==MeetPhase.Lineup||m.Phase==MeetPhase.Countdown,Grid=Lined(m),Finish=m.FinishAt,FinishAlong=m.FinishDir,
    Burnout=m.BurnUntil>clock?new[]{m.BurnA,m.BurnB}:null,Gates=m.HeatSeq!=null&&m.HeatSeq.Count>0?m.HeatSeq.ToArray():null,Theme=m.Theme};}Published=views;}
  static ushort[] Lined(Meet m){List<ushort> g=new List<ushort>();foreach(MeetCar c in m.Cars)if(c.Lined&&!c.Raced)g.Add(c.Car);return g.ToArray();}
  // ---- player routes (RaceTracks.cs) ----
  // A route for a meet: the nearest one to the camera for "Start race meet nearby", else a random one.
  static Track PickTrack(Vector3 near,bool demo){Track[] all=Tracks.All;if(all.Length==0)return null;
   if(demo){Track best=null;float bd=1500f*1500f;foreach(Track t in all){Vector3 at=t.Kind==TrackKind.Radius?t.Center:t.Meet;float d=(at-near).sqrMagnitude;if(d<bd){bd=d;best=t;}}return best;}
   return all[SimulationManager.instance.m_randomizer.Int32((uint)all.Length)];}
  // Where the cars gather: the route's green flag (a radius race: a meet flag in the circle, else a road near its centre).
  static bool RouteSpot(Track t,out ushort seg,out Vector3 spot,out Vector3 along,out float half){
   Vector3 at=t.Meet;if(t.Kind==TrackKind.Radius){at=t.Center;foreach(Track o in Tracks.All){if(o.Kind==TrackKind.Radius)continue;Vector3 d=o.Meet-t.Center;d.y=0;if(d.sqrMagnitude<=t.Radius*t.Radius){at=o.Meet;break;}}}
   if(!Tracks.Snap(at,TrackRules.SnapRange,out spot,out along,out half,out seg))return false;
   // the way the player set the grid to face, else towards the first checkpoint
   if(Faced(t)){if(Vector3.Dot(t.Facing,along)<0f)along=-along;}
   else if(t.Kind!=TrackKind.Radius&&t.Points.Count>0){Vector3 to=t.Points[0]-spot;to.y=0;if(Vector3.Dot(to,along)<0)along=-along;}
   return true;}
  static bool Faced(Track t){return t.Kind!=TrackKind.Radius&&t.Facing.sqrMagnitude>.5f;}
  // The checkpoint order for this heat; a radius race rolls a fresh random route every heat.
  static bool RouteSequence(Track t,out List<Vector3> seq,out string name){seq=null;name=t.Name;
   if(t.Kind==TrackKind.Radius){Vector3 meet;List<Vector3> points;bool circuit;ColossalFramework.Math.Randomizer rng=SimulationManager.instance.m_randomizer;
    if(!Tracks.RandomRoute(t,ref rng,out meet,out points,out circuit))return false;SimulationManager.instance.m_randomizer=rng;
    seq=TrackRules.Sequence(circuit?TrackKind.Circuit:TrackKind.Sprint,meet,points,t.Laps);name=t.Name+(circuit?" (circuit)":" (sprint)");LastRandom=points.ToArray();LastRandomCircuit=circuit;return seq.Count>0;}
   seq=TrackRules.Sequence(t.Kind,t.Meet,t.Points,t.Laps);return seq.Count>0;}
  // Lined up behind the start line in the meet's formation, facing the race direction.
  static void LineUp(Meet m,List<MeetCar> pool,int n,float seconds){for(int k=0;k<n;k++){MeetCar c=pool[k];c.Lined=true;Vector3 to;Quaternion rot;GridPose(m,k,n,out to,out rot);if(c.Park!=Vector3.zero)to.y=c.Park.y;Hold(c,to,rot,seconds);}}
  static void GridPose(Meet m,int k,int n,out Vector3 at,out Quaternion rot){Vector3 along=HeatDir(m),right=Vector3.Cross(Vector3.up,along).normalized;float across,back;MeetRules.Slot(m.Formation,k,n,m.HalfWidth,out across,out back);
   at=LinePoint(m)-along*(3f+back)+right*across;at.y=m.Spot.y;rot=Quaternion.LookRotation(along);}
  // A point kept on the meet's own road (so the course starts on the grid's road, not a cross street).
  static Vector3 OnRoad(Meet m,Vector3 p){if(m.Segment==0)return p;ref NetSegment seg=ref NetManager.instance.m_segments.m_buffer[m.Segment];if((seg.m_flags&NetSegment.Flags.Created)==0||seg.Info==null)return p;Vector3 c,d;seg.GetClosestPositionAndDirection(p,out c,out d);return c;}
  // This heat's route (a radius race rolls a fresh one), the way the grid faces (the player's choice, else towards the
  // first checkpoint; along a lane that runs that way: a one-way street decides) and the shared course, built while
  // the cars line up.
  static void Prepare(Meet m,int racers){
   if(m.Builder!=null)m.Builder.Abort();m.Builder=null;m.HeatSeq=null;m.GoWait=0f;m.HeatAlong=m.Along;
   Track route=m.Track!=0?Tracks.Find(m.Track):null;List<Vector3> stops;bool closed=false;int laps=1;string name="Street race";
   if(route!=null&&route.Kind==TrackKind.Radius){Vector3 meet;List<Vector3> points;bool circuit;ColossalFramework.Math.Randomizer rng=SimulationManager.instance.m_randomizer;
    if(!Tracks.RandomRoute(route,ref rng,out meet,out points,out circuit))return;SimulationManager.instance.m_randomizer=rng;LastRandom=points.ToArray();LastRandomCircuit=circuit;
    stops=points;closed=circuit;laps=circuit?route.Laps:1;name=route.Name+(circuit?" (circuit)":" (sprint)");m.HeatSeq=TrackRules.Sequence(circuit?TrackKind.Circuit:TrackKind.Sprint,meet,points,laps);}
   else if(route!=null){if(route.Points.Count==0)return;stops=new List<Vector3>(route.Points);closed=route.Kind==TrackKind.Circuit;laps=closed?route.Laps:1;name=route.Name;m.HeatSeq=TrackRules.Sequence(route.Kind,route.Meet,route.Points,laps);}
   else if(m.Format==HeatFormat.Rally&&RallyRoute(m,out stops,out closed)){laps=closed?2:1;name="Rally stage";m.HeatSeq=TrackRules.Sequence(closed?TrackKind.Circuit:TrackKind.Sprint,m.Spot+m.Along*15f,stops,laps);}
   else if(QuietRoutes&&m.Format!=HeatFormat.Drag&&m.Format!=HeatFormat.Cannonball&&!m.Test&&QuietRoute(m,out stops,out closed)){if(m.Format==HeatFormat.Rally)m.Format=HeatFormat.Race;laps=closed?2:1;name="Street race ("+(closed?"circuit":"sprint")+")";m.HeatSeq=TrackRules.Sequence(closed?TrackKind.Circuit:TrackKind.Sprint,m.Spot+m.Along*15f,stops,laps);}
   else{Vector3 goal=Vector3.zero;bool drag=m.Format==HeatFormat.Drag&&Street.DragPoint(m.Segment,m.Spot+m.Along*15f,m.Along,402f,out goal);if(!drag){if(m.Format==HeatFormat.Drag)m.Format=HeatFormat.Race;if(!Street.FarFinish(m.Spot+m.Along*15f,m.Along,out goal))return;}
    stops=new List<Vector3>{goal};m.HeatSeq=new List<Vector3>{goal};if(drag)name="Drag race (402 m)";
    // a cannonball run: on across town again from the first finish (two legs, 2.5-5 km)
    if(m.Format==HeatFormat.Cannonball){Vector3 on=goal-(m.Spot+m.Along*15f);on.y=0f;Vector3 far;
     if(on.sqrMagnitude>1f&&Street.FarFinish(goal,on.normalized,out far)&&(far-goal).sqrMagnitude>600f*600f){stops.Add(far);m.HeatSeq.Add(far);name="Cannonball run";float km=(Vector3.Distance(m.Spot,goal)+Vector3.Distance(goal,far))/1000f;RaceNews.Add(0,0,NewsKind.Cannonball,0f,"Cannonball run! "+km.ToString("0.0")+" km across town, through two checkpoints");}
     else m.Format=HeatFormat.Race;}}
   if(m.HeatSeq.Count==0){m.HeatSeq=null;return;}m.HeatName=name;m.HeatLaps=laps;
   // a sprint's finish line, across the road there (the arch)
   m.FinishAt=Vector3.zero;if(laps<=1){Vector3 fin=m.HeatSeq[m.HeatSeq.Count-1],prev=m.HeatSeq.Count>1?m.HeatSeq[m.HeatSeq.Count-2]:m.Spot;PathUnit.Position pa,pb;float da,db;
    if(PathManager.FindPathPosition(fin,ItemClass.Service.Road,NetInfo.LaneType.Vehicle,VehicleInfo.VehicleType.Car,VehicleInfo.VehicleCategory.PassengerCar,false,false,40f,false,false,out pa,out pb,out da,out db)){Vector3 pos,dir;NetManager.instance.m_segments.m_buffer[pa.m_segment].GetClosestPositionAndDirection(fin,out pos,out dir);dir.y=0f;
     Vector3 toward=fin-prev;toward.y=0f;if(Vector3.Dot(dir,toward)<0f)dir=-dir;if(dir.sqrMagnitude>.01f){m.FinishAt=pos;m.FinishDir=dir.normalized;}}}
   Vector3 to=stops[0]-m.Spot;to.y=0;if(!m.FixedFacing&&Vector3.Dot(to,m.Along)<0f)m.HeatAlong=-m.Along;
   float behind=3f+MeetRules.Depth(m.Formation,Math.Max(1,racers),m.HalfWidth)+10f;
   Vector3 p0=OnRoad(m,m.Spot+m.HeatAlong*15f-m.HeatAlong*behind);PathUnit.Position lane;Vector3 travel;
   if(!CourseBuilder.StartLane(p0,m.HeatAlong,out lane,out travel))return;
   if(Vector3.Dot(travel,m.HeatAlong)<0f){m.HeatAlong=-m.HeatAlong;p0=OnRoad(m,m.Spot+m.HeatAlong*15f-m.HeatAlong*behind);if(!CourseBuilder.StartLane(p0,m.HeatAlong,out lane,out travel)||Vector3.Dot(travel,m.HeatAlong)<=0f)return;}
   m.Builder=new CourseBuilder(p0,lane,stops,closed,laps,m.HeatSeq,name);m.Builder.Branching=!(m.Legal&&RoadClosure.On)||m.Format==HeatFormat.Joker; /* (v24: closed roads - one way round, the closed one) */m.Builder.Rally=m.Format==HeatFormat.Rally||route!=null&&route.Rally;if(route!=null&&route.Play.Jumps&&m.Legal&&RoadClosure.On&&m.Format!=HeatFormat.Joker)m.Builder.Jumps=behind+70f; /* (v28) */
   if(route!=null&&route.Rally&&!m.HeatName.StartsWith("Rally"))m.HeatName="Rally: "+m.HeatName;}

  // ---- a heat's own route (v12) ----
  // 3-5 checkpoints on junctions 250-1600 m round the meet, 220-650 m apart, not doubling back: where few people live and
  // work (under 150 within 150 m: industry, the edge of town, the countryside), now and then (a quarter of them) through a
  // neighbourhood (under 500), never the busy middle of town. A sprint, or a circuit (2 laps) when it ends near the start.
  public static volatile bool QuietRoutes=true;public const float QuietPeople=150f,Neighbourhood=500f;
  static bool QuietRoute(Meet m,out List<Vector3> points,out bool circuit){points=new List<Vector3>();circuit=false;Vector3 start=m.Spot+m.Along*15f;NetManager nm=NetManager.instance;const float R=1600f;
   List<Vector3> nodes=new List<Vector3>();int x0=Cell(start.x-R),x1=Cell(start.x+R),z0=Cell(start.z-R),z1=Cell(start.z+R);
   for(int z=z0;z<=z1;z++)for(int x=x0;x<=x1;x++){ushort id=nm.m_nodeGrid[z*270+x];int guard=0;
    while(id!=0&&guard++<65536){ref NetNode n=ref nm.m_nodes.m_buffer[id];id=n.m_nextGridNode;
     if((n.m_flags&NetNode.Flags.Created)==0||n.Info==null||n.Info.m_class==null||n.Info.m_class.m_service!=ItemClass.Service.Road||(n.Info.m_vehicleTypes&VehicleInfo.VehicleType.Car)==0)continue;
     RoadAI ai=n.Info.m_netAI as RoadAI;if(ai!=null&&ai.m_highwayRules)continue;Vector3 d=n.m_position-start;d.y=0f;float d2=d.sqrMagnitude;if(d2<250f*250f||d2>R*R||nodes.Count>=3000)continue;nodes.Add(n.m_position);}}
   if(nodes.Count<4)return false;ref ColossalFramework.Math.Randomizer rng=ref SimulationManager.instance.m_randomizer;Dictionary<int,float> people=new Dictionary<int,float>();
   int want=3+rng.Int32(3u);Vector3 at=start,heading=m.Along;const float step=420f;
   for(int k=0;k<want;k++){Vector3 pick=Vector3.zero;float best=float.MinValue;bool town=rng.Int32(4u)==0;
    for(int t=0;t<45;t++){int ni=rng.Int32((uint)nodes.Count);Vector3 n=nodes[ni];Vector3 d=n-at;d.y=0f;float dist=d.magnitude;if(dist<220f||dist>650f)continue;
     bool near=false;foreach(Vector3 p in points)if((p-n).sqrMagnitude<120f*120f){near=true;break;}if(near)continue;
     float folk;if(!people.TryGetValue(ni,out folk)){folk=Street.PeopleNear(n,150f);people[ni]=folk;}if(folk>Neighbourhood||folk>QuietPeople&&!town)continue;
     float turn=Vector3.Dot(heading,d/dist),score=-Math.Abs(dist-step)/step+(turn>-.3f?.5f:-1f)-folk/600f+rng.Int32(1000u)/2500f;if(score>best){best=score;pick=n;}}
    if(pick==Vector3.zero)break;heading=pick-at;heading.y=0f;heading.Normalize();points.Add(pick);at=pick;}
   if(points.Count<2)return false;Vector3 back=points[points.Count-1]-start;back.y=0f;circuit=back.sqrMagnitude<600f*600f&&rng.Int32(3u)==0;return true;}
  static int Cell(float v){return Mathf.Clamp((int)(v/64f+135f),0,269);}
  // ---- a rally stage (v12) ----
  // Junctions of gravel and dirt roads within 1600 m of the meet (looked up once a meet).
  static List<Vector3> GravelAround(Meet m){if(m.Gravel!=null)return m.Gravel;List<Vector3> l=new List<Vector3>();Vector3 c=m.Spot;NetManager nm=NetManager.instance;const float R=1600f;
   int x0=Cell(c.x-R),x1=Cell(c.x+R),z0=Cell(c.z-R),z1=Cell(c.z+R);
   for(int z=z0;z<=z1;z++)for(int x=x0;x<=x1;x++){ushort id=nm.m_nodeGrid[z*270+x];int guard=0;
    while(id!=0&&guard++<65536){ref NetNode n=ref nm.m_nodes.m_buffer[id];id=n.m_nextGridNode;if((n.m_flags&NetNode.Flags.Created)==0||l.Count>=1500)continue;Vector3 d=n.m_position-c;d.y=0f;if(d.sqrMagnitude>R*R)continue;
     bool gravel=false;for(int i=0;i<8&&!gravel;i++){ushort sg=n.GetSegment(i);if(sg!=0&&RoutePlanner.Gravel(sg)&&(nm.m_segments.m_buffer[sg].Info.m_vehicleTypes&VehicleInfo.VehicleType.Car)!=0)gravel=true;}if(gravel)l.Add(n.m_position);}}
   m.Gravel=l;return l;}
  // 3-5 checkpoints on those junctions, 180-650 m apart, not doubling back (the course between them takes the dirt
  // roads first: CourseBuilder.Rally); a 2-lap circuit when it ends near the start, a third of the time.
  static bool RallyRoute(Meet m,out List<Vector3> points,out bool circuit){points=new List<Vector3>();circuit=false;List<Vector3> nodes=GravelAround(m);if(nodes.Count<4)return false;
   ref ColossalFramework.Math.Randomizer rng=ref SimulationManager.instance.m_randomizer;Vector3 start=m.Spot+m.Along*15f,at=start,heading=m.Along;int want=3+rng.Int32(3u);
   for(int k=0;k<want;k++){Vector3 pick=Vector3.zero;float best=float.MinValue;
    for(int t=0;t<50;t++){Vector3 n=nodes[rng.Int32((uint)nodes.Count)];Vector3 d=n-at;d.y=0f;float dist=d.magnitude;if(dist<180f||dist>(k==0?1600f:650f))continue;
     bool near=false;foreach(Vector3 p in points)if((p-n).sqrMagnitude<120f*120f){near=true;break;}if(near)continue;
     float turn=Vector3.Dot(heading,d/dist),score=-Math.Abs(dist-380f)/380f+(turn>-.3f?.5f:-1f)+rng.Int32(1000u)/2500f;if(score>best){best=score;pick=n;}}
    if(pick==Vector3.zero)break;heading=pick-at;heading.y=0f;heading.Normalize();points.Add(pick);at=pick;}
   if(points.Count<2)return false;Vector3 back=points[points.Count-1]-start;back.y=0f;circuit=back.sqrMagnitude<600f*600f&&rng.Int32(3u)==0;return true;}

  // ---- races from the Race maker ----
  // (v9; user: "player has 3 cars that are allowed to spawn in the race, but they have 6 opponents they want spawned, so
  // they can either use the same racers to spawn or choose to have the other 3 slots be filled by random racers")
  public static volatile bool ChaseStart;public static volatile int ChaseHeat=2,ChaseUnits=2; // v10: the Race maker's police test (set before StartTest)
  public static volatile bool FillRandom; // the slots left once every chosen model has one: false again from the chosen ones, true any car model
  static List<VehicleInfo> Lineup(int want,bool anyCar){List<VehicleInfo> list=new List<VehicleInfo>();
   if(!anyCar){VehicleInfo[] all=Assets.Loaded;if(all.Length==0){Assets.Refresh();all=Assets.Loaded;}List<VehicleInfo> chosen=new List<VehicleInfo>();foreach(VehicleInfo v in all)if(Weight(v,false)>0)chosen.Add(v);
    ref ColossalFramework.Math.Randomizer r=ref SimulationManager.instance.m_randomizer;
    while(chosen.Count>0&&list.Count<want){int total=0;foreach(VehicleInfo v in chosen)total+=Weight(v,false);int roll=r.Int32((uint)Math.Max(1,total)),acc=0;VehicleInfo pick=chosen[0];foreach(VehicleInfo v in chosen){acc+=Weight(v,false);if(roll<acc){pick=v;break;}}list.Add(pick);chosen.Remove(pick);}}
   while(list.Count<want)list.Add(PickModel(anyCar||FillRandom));
   for(int i=list.Count-1;i>0;i--){int j=SimulationManager.instance.m_randomizer.Int32((uint)(i+1));VehicleInfo t=list[i];list[i]=list[j];list[j]=t;} // anyone can take pole
   return list;}
  // The cars nearest the route's start are put straight onto the grid and race once, right away. anyCar: random cars
  // from traffic; otherwise only the models picked in the car picker, the higher their chance the likelier.
  public static volatile int TestMeetId;
  // Testing (the bridge's "format" command): the next heats' format (-1: as usual) and a rolling start, test races too.
  public static volatile int ForceFormat=-1;public static volatile bool ForceRolling;
  static void Forced(Meet m){if(m.Test&&TestFormat>=0){m.Format=(HeatFormat)TestFormat;m.Rolling=TestRolling;m.Legal=TestLegal;m.Tested=true;TestFormat=-1;TestRolling=TestLegal=false;return;} /* (used once: the bridge's own tests do not inherit it) */if(ForceFormat<0)return;m.Format=(HeatFormat)ForceFormat;m.Rolling=ForceRolling;}
  static void Named(Meet m){if(ForceFormat<0&&!m.Tested||m.HeatSeq==null)return;m.HeatName=(m.Legal?"Legal ":"")+Prefix(m.Format)+m.HeatName;if(m.HeatLaps<2)m.Rolling=false;}
  // v13 the Race maker's next race (RaceEditor.Arm, set before StartTest): its format (-1 as usual), a rolling start,
  // and whether it is a legal race (no police, no speed cameras) - only for the Race maker's own races
  public static volatile int TestFormat=-1;public static volatile bool TestRolling,TestLegal;
  // Erase race: every race and meet on this route stops; the cars go back to their trips.
  public static List<ushort> Erase(int track){List<ushort> cars=new List<ushort>();foreach(Meet m in new List<Meet>(meets)){if(m.Track!=track)continue;cars.AddRange(Street.StopRoute(0,m.Id));Disperse(m);}cars.AddRange(Street.StopRoute(track,0));Status="Race erased.";return cars;}
  // Restart race: the same cars back on the grid (topped up with the nearest others) and off again.
  public static void Restart(int track,int racers,bool anyCar,bool police,bool generated=true){List<ushort> again=Erase(track);StartTest(track,Math.Max(racers,again.Count),anyCar,police,generated?null:again,generated);}
  public static void StartTest(int track,int racers,bool anyCar,bool police,bool generated=true){StartTest(track,racers,anyCar,police,null,generated);}
  // The Race maker's police test for a meet's race: on the racers' tail from the flare, at this heat, this many units each.
  internal static bool ChaseFromStart(int meetId,out int heat,out int units){heat=units=0;foreach(Meet m in meets)if(m.Id==meetId&&m.Test&&m.Chase){heat=Mathf.Clamp(m.ChaseHeat,1,5);units=Mathf.Clamp(m.ChaseUnits,1,4);return true;}return false;}
  // generated: new cars made for the test and named "Racer 1", "Racer 2" ... (the chosen models, or any car model),
  // put straight onto the grid and gone again after the race; otherwise the nearest drivers from traffic (police can
  // only chase those: a chase needs a driver to arrest).
  // v28: only cars of the class and the category the route is for (when the city has none of them, any).
  static TrackPlay only;
  static void StartTest(int track,int racers,bool anyCar,bool police,List<ushort> prefer,bool generated){Track t=Tracks.Find(track);only=t!=null&&t.Play.Filters?t.Play:null;bool none=false;if(only!=null){if(Assets.Loaded.Length==0)Assets.Refresh();none=true;foreach(VehicleInfo v in Assets.Loaded)if(only.Fits(CarBook.Of(v))){none=false;break;}if(none)only=null;}try{StartTest_(track,racers,anyCar,police,prefer,generated);if(none)Status+=" No car here is of the class and category this route is for: any car races.";}finally{only=null;}}
  static void StartTest_(int track,int racers,bool anyCar,bool police,List<ushort> prefer,bool generated){
   Track route=Tracks.Find(track);if(route==null){Status="That route is gone.";return;}
   foreach(Meet old in new List<Meet>(meets))if(old.Test)Disperse(old);
   ushort seg;Vector3 spot,along;float half;if(!RouteSpot(route,out seg,out spot,out along,out half)){Status="No road at the route's green flag.";return;}
   if(generated){int want=Mathf.Clamp(racers,2,RaceEditor.MaxRacers);uint seed0=SimulationManager.instance.m_randomizer.UInt32(uint.MaxValue);
    Meet g=new Meet{Track=route.Id,Called=true,Test=true,Police=police,Chase=police&&ChaseStart,ChaseHeat=Meetups.ChaseHeat,ChaseUnits=Meetups.ChaseUnits,Id=nextId++,Seed=seed0,Segment=seg,Spot=spot,Along=along,Right=Vector3.Cross(Vector3.up,along).normalized,HalfWidth=half,Started=clock,PhaseAt=clock,LastArrival=clock,Phase=MeetPhase.Gathering,NextInvite=float.MaxValue,EmptySince=clock,EndAt=float.MaxValue,Spectators=8+(int)(seed0%7u),Formation=route.Formation,FixedFacing=Faced(route)};
    meets.Add(g);Total++;TestMeetId=g.Id;Forced(g);Prepare(g,want);Named(g);
    List<VehicleInfo> models=Lineup(want,anyCar);PlayerDrive.Car=0;PlayerDrive.TakeSkip();int mine=PlayerDrive.Join&&PlayerLife.Ready?PlayerDrive.GridSlot(want):-1; // (v13: the player's slot on the grid)
    if(g.Format==HeatFormat.Handicap)mine=Handicap.Order(models,mine); /* (v22: the slowest in front) */
    for(int k=0;k<want;k++){Vector3 at;Quaternion rot;GridPose(g,k,want,out at,out rot);at.y=Ground(at);VehicleInfo info=models[k];if(k==mine){VehicleInfo own=PlayerDrive.Info();if(own!=null)info=own;}ushort id=Street.SpawnRacer(info,at,rot,k==mine?"You":"Racer "+(k+1));if(id==0)continue;if(k==mine){PlayerDrive.Car=id;GarageDrive.Dress(id,info);}
     MeetCar mc=new MeetCar{Car=id,Prefab=VehicleManager.instance.m_vehicles.m_buffer[id].m_infoIndex,Arrived=true,Lined=true};g.Cars.Add(mc);Street.Reserve(id,true);Hold(mc,at,rot,0f);}
    if(g.Cars.Count<2){Disperse(g);meets.Remove(g);Status="Race maker: could not make racers (no car models found).";Count=meets.Count;return;}
    g.Phase=MeetPhase.Lineup;g.PhaseAt=clock;g.Heats=1;Count=meets.Count;
    Status="Race maker: \""+route.Name+"\" - "+g.Cars.Count+" racers ("+(anyCar?"any car model":FillRandom?"your chosen models, then random ones":"your chosen models")+") on the grid, "+MeetRules.Name(g.Formation).ToLowerInvariant()+".";return;}
   List<ushort> cars=new List<ushort>();if(prefer!=null)foreach(ushort id in prefer){if(cars.Count>=RaceEditor.MaxRacers)break;if(!cars.Contains(id)&&held[id]==null&&Street.EligibleDriver(id,true)!=0)cars.Add(id);}
   if(cars.Count<Mathf.Clamp(racers,2,RaceEditor.MaxRacers))foreach(ushort id in Nearest(spot,Mathf.Clamp(racers,2,RaceEditor.MaxRacers)-cars.Count+cars.Count,anyCar)){if(cars.Count>=Mathf.Clamp(racers,2,RaceEditor.MaxRacers))break;if(!cars.Contains(id))cars.Add(id);}
   // too few of the chosen models near the route: the rest from any car in traffic (Fill with random cars)
   HashSet<ushort> extra=new HashSet<ushort>();if(!anyCar&&FillRandom&&cars.Count<Mathf.Clamp(racers,2,RaceEditor.MaxRacers))foreach(ushort id in Nearest(spot,Mathf.Clamp(racers,2,RaceEditor.MaxRacers),true)){if(cars.Count>=Mathf.Clamp(racers,2,RaceEditor.MaxRacers))break;if(!cars.Contains(id)){cars.Add(id);extra.Add(id);}}if(cars.Count<2){Status=anyCar?"Race maker: not enough cars driving near this route.":"Race maker: not enough of your chosen car models driving near this route. Try any car model, fill with random cars, or allow more models in the car picker.";return;}
   uint seed=SimulationManager.instance.m_randomizer.UInt32(uint.MaxValue);
   Meet m=new Meet{Track=route.Id,Called=true,Test=true,Police=police,Chase=police&&ChaseStart,ChaseHeat=Meetups.ChaseHeat,ChaseUnits=Meetups.ChaseUnits,Id=nextId++,Seed=seed,Segment=seg,Spot=spot,Along=along,Right=Vector3.Cross(Vector3.up,along).normalized,HalfWidth=half,Started=clock,PhaseAt=clock,LastArrival=clock,Phase=MeetPhase.Gathering,NextInvite=float.MaxValue,EmptySince=clock,EndAt=float.MaxValue,Spectators=8+(int)(seed%7u),Formation=route.Formation,FixedFacing=Faced(route)};
   List<MeetCar> pool=new List<MeetCar>();
   foreach(ushort id in cars){ref Vehicle v=ref VehicleManager.instance.m_vehicles.m_buffer[id];uint c=Street.EligibleDriver(id,anyCar||extra.Contains(id)||prefer!=null&&prefer.Contains(id));if(c==0)continue;MeetCar mc=new MeetCar{Car=id,Prefab=v.m_infoIndex,Citizen=c,Arrived=true};m.Cars.Add(mc);pool.Add(mc);Street.Reserve(id,true);}
   meets.Add(m);Total++;TestMeetId=m.Id;Forced(m);Prepare(m,pool.Count);Named(m);if(m.Format==HeatFormat.Handicap)Handicap.Front(pool,pool.Count,c=>c.Prefab);LineUp(m,pool,pool.Count,.4f);m.Phase=MeetPhase.Lineup;m.PhaseAt=clock;m.Heats=1;Count=meets.Count;
   Status="Race maker: \""+route.Name+"\" - "+pool.Count+" "+(anyCar?"random":"chosen")+" cars on the grid"+(police?"":", no police")+".";}
  // A model for a generated racer: one of the models chosen in the car picker (by their chance), or any car model.
  static VehicleInfo PickModel(bool anyCar){VehicleInfo[] all=Assets.Loaded;if(all.Length==0){Assets.Refresh();all=Assets.Loaded;}if(all.Length==0)return null;
   ref ColossalFramework.Math.Randomizer r=ref SimulationManager.instance.m_randomizer;int total=0;foreach(VehicleInfo v in all)total+=Weight(v,anyCar);if(total==0){anyCar=true;foreach(VehicleInfo v in all)total+=Weight(v,true);if(total==0)return all[r.Int32((uint)all.Length)];} /* (none of the chosen ones is of the route's class: any that is) */
   int roll=r.Int32((uint)total),acc=0;foreach(VehicleInfo v in all){acc+=Weight(v,anyCar);if(roll<acc)return v;}return all[all.Length-1];}
  static int Weight(VehicleInfo v,bool anyCar){return only!=null&&!only.Fits(CarBook.Of(v))?0:anyCar?1:Assets.Eligible(v)?Math.Max(1,Assets.Chance(v.name)):0;}
  static float Ground(Vector3 p){Vector3 c,d;ushort seg;float half;return Tracks.Snap(p,12f,out c,out d,out half,out seg)?c.y:TerrainManager.instance.SampleDetailHeightSmooth(p);}
  // The eligible cars nearest a point (within 2.5 km), shuffled among the closest so the field varies.
  static List<ushort> Nearest(Vector3 at,int want,bool anyCar){Vehicle[] b=VehicleManager.instance.m_vehicles.m_buffer;List<KeyValuePair<float,ushort>> found=new List<KeyValuePair<float,ushort>>();
   for(int i=1;i<b.Length;i++){if((b[i].m_flags&Vehicle.Flags.Spawned)==0||b[i].Info==null||held[i]!=null)continue;float d=(b[i].GetLastFramePosition()-at).sqrMagnitude;if(d>2500f*2500f)continue;if(Street.EligibleDriver((ushort)i,anyCar)==0||only!=null&&!only.Fits(CarBook.Of(b[i].Info)))continue;found.Add(new KeyValuePair<float,ushort>(d,(ushort)i));}
   found.Sort((x,y)=>x.Key.CompareTo(y.Key));int pool=Math.Min(found.Count,want*3);List<ushort> picks=new List<ushort>();
   ref ColossalFramework.Math.Randomizer r=ref SimulationManager.instance.m_randomizer;
   while(picks.Count<want&&pool>0){int total=0;for(int i=0;i<pool;i++)total+=anyCar?1:Math.Max(1,Assets.Chance(b[found[i].Value].Info.name));int roll=r.Int32((uint)Math.Max(1,total)),acc=0,pick=0;
    for(int i=0;i<pool;i++){acc+=anyCar?1:Math.Max(1,Assets.Chance(b[found[i].Value].Info.name));if(roll<acc){pick=i;break;}}
    picks.Add(found[pick].Value);found.RemoveAt(pick);pool--;}
   return picks;}
  public static volatile Vector3[] LastRandom=new Vector3[0];public static volatile bool LastRandomCircuit;
  public static void StartAt(int track){if(meets.Count>=2){Status="Two race meets are already running.";return;}if(!Begin(true,track))Status="Could not start a meet on that route (no road at its green flag, or no allowed cars within 1.5 km).";}
  internal static ushort FollowTarget(){foreach(Meet m in meets)foreach(MeetCar c in m.Cars)if(c.Arrived)return c.Car;return 0;}
  public static void Clear(){foreach(Meet m in new List<Meet>(meets))Disperse(m);RoadClosure.OpenAll();meets.Clear();Array.Clear(held,0,held.Length);Published=new MeetView[0];Count=0;clock=0;nextMeet=90;nextStep=0;nextPlan=0;themes.Clear();Calendar=new string[0];}
 }
}
