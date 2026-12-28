using System;
using System.Collections.Generic;
using System.IO;
using ColossalFramework.Math;
using UnityEngine;
using CitiesRaceLab;
namespace CitiesStreetRacing {
 // v28 (user: "Also find new ways to implement the Race Way DLC, like giving them the physics and mechanics ... at the stadiums. Also improve the dirty and
 // Rallycross races and give them the same mechanics and physics too. Also add random races for those as well"): races away from the streets, on the same
 // racing engine as the street racers - drivers, tires, damage, nitro and wrecks -
 //  - on the player's dirt tracks,
 //  - at a Race Day stadium between its events: a track night on tarmac, dirt or both. No event of the expansion, so it costs the city nothing,
 //  - on a pop-up track laid out on open ground, gone again after the race.
 // The cars are made for the race and leave after it. Everything here runs in the simulation; the panel and the drawing read Shown and Board.
 public sealed class DayCar {public ushort Id;public ushort Prefab;public string Name,Car;public RacerStats Stats;public bool Rally;public Vector3 Pos;public Quaternion Rot;public int Place;public float Time;public bool Done,Out;public float OutAt=-1f;}
 public sealed class TrackDay {public string Name;public RaceCourse Course;public int Surface,Laps,Phase;public ushort Venue;public object Track;public bool Popup,Random;public readonly List<DayCar> Cars=new List<DayCar>();public float At;public int Placed;} // Phase: 0 on the grid, 1 racing, 2 over
 public sealed class DayRow {public string Name,Text;public bool Out,Done;}
 // A strip of dirt to draw (DirtShow): the course it lies on.
 public sealed class DirtStrip {public object Of;public RaceCourse Course;public bool Whole,Jumps;} // Whole: every point of it; else only where it is dirt

 public static class TrackDays {
  public const int Most=2,Grid=8;
  public static bool Random=true,PopUps=true,RaceDays;public static float Every=8f; // minutes
  public static int Cars=6,Laps=3,Surface=1,NightSurface=2,NightCars=8,NightLaps=3;
  public static volatile string Status="";public static volatile DayRow[] Board=new DayRow[0];public static volatile string Title="";public static volatile DirtStrip[] Shown=new DirtStrip[0];public static volatile bool Running;public static Vector3 Where;
  static readonly List<TrackDay> days=new List<TrackDay>();static readonly DayCar[] held=new DayCar[65536];static float clock,next=150f,nextOfficial=900f,sweep;static readonly List<string> log=new List<string>();
  public static string[] Log{get{lock(log)return log.ToArray();}}
  static void Say(string s){Status=s;lock(log){log.Add(s);if(log.Count>40)log.RemoveAt(0);}}
  static Randomizer Dice(){return new Randomizer(SimulationManager.instance.m_randomizer.ULong64());}

  // ---- the ground ----
  // The land there, or the road on it (a dirt track may follow gravel roads).
  internal static float Land(float x,float z){Vector3 p=new Vector3(x,0f,z);float h=TerrainManager.instance.SampleDetailHeightSmooth(p);NetManager nm=NetManager.instance;int gx=Mathf.Clamp((int)(x/64f+135f),0,269),gz=Mathf.Clamp((int)(z/64f+135f),0,269);p.y=h;float best=h;
   for(int dz=-1;dz<=1;dz++)for(int dx=-1;dx<=1;dx++){int a=gx+dx,b=gz+dz;if(a<0||b<0||a>269||b>269)continue;ushort id=nm.m_segmentGrid[b*270+a];int guard=0;while(id!=0&&guard++<36864){ref NetSegment s=ref nm.m_segments.m_buffer[id];ushort here=id;id=s.m_nextGridSegment;if((s.m_flags&NetSegment.Flags.Created)==0||s.Info==null||!(s.Info.m_netAI is RoadBaseAI))continue;
     Vector3 c=nm.m_segments.m_buffer[here].GetClosestPosition(p);float ex=c.x-x,ez=c.z-z,w=s.Info.m_halfWidth+.5f;if(ex*ex+ez*ez<w*w&&Math.Abs(c.y-h)<3f)best=Math.Max(best,c.y);}}
   return best;}
  static float Bare(float x,float z){return TerrainManager.instance.SampleDetailHeightSmooth(new Vector3(x,0f,z));}
  // What stands near a place, gathered once for a pop-up track.
  internal sealed class Site {readonly List<Vector3> round=new List<Vector3>();readonly List<Bezier3> nets=new List<Bezier3>();readonly List<float> wide=new List<float>();
   internal Site(Vector3 at,float r){BuildingManager bm=BuildingManager.instance;NetManager nm=NetManager.instance;TreeManager tm=TreeManager.instance;int x0=Mathf.Clamp((int)((at.x-r)/64f+134f),0,269),x1=Mathf.Clamp((int)((at.x+r)/64f+136f),0,269),z0=Mathf.Clamp((int)((at.z-r)/64f+134f),0,269),z1=Mathf.Clamp((int)((at.z+r)/64f+136f),0,269);
    for(int z=z0;z<=z1;z++)for(int x=x0;x<=x1;x++){ushort b=bm.m_buildingGrid[z*270+x];int guard=0;while(b!=0&&guard++<49152){ref Building d=ref bm.m_buildings.m_buffer[b];b=d.m_nextGridBuilding;if((d.m_flags&Building.Flags.Created)!=0)round.Add(new Vector3(d.m_position.x,Mathf.Sqrt(d.Width*d.Width+d.Length*d.Length)*4f+3f,d.m_position.z));}
     ushort s=nm.m_segmentGrid[z*270+x];guard=0;while(s!=0&&guard++<36864){ref NetSegment n=ref nm.m_segments.m_buffer[s];ushort here=s;s=n.m_nextGridSegment;if((n.m_flags&NetSegment.Flags.Created)==0||n.Info==null)continue;Bezier3 bz;bz.a=nm.m_nodes.m_buffer[n.m_startNode].m_position;bz.d=nm.m_nodes.m_buffer[n.m_endNode].m_position;NetSegment.CalculateMiddlePoints(bz.a,n.m_startDirection,bz.d,n.m_endDirection,true,true,out bz.b,out bz.c);nets.Add(bz);wide.Add(n.Info.m_halfWidth+3f);}}
    int tx0=Mathf.Clamp((int)((at.x-r)/32f+269f),0,539),tx1=Mathf.Clamp((int)((at.x+r)/32f+271f),0,539),tz0=Mathf.Clamp((int)((at.z-r)/32f+269f),0,539),tz1=Mathf.Clamp((int)((at.z+r)/32f+271f),0,539);
    for(int z=tz0;z<=tz1;z++)for(int x=tx0;x<=tx1;x++){uint t=tm.m_treeGrid[z*540+x];int guard=0;while(t!=0&&guard++<200000){ref TreeInstance p=ref tm.m_trees.m_buffer[t];t=p.m_nextGridTree;if((p.m_flags&1)==0||p.Hidden||p.GrowState==0)continue;Vector3 q=p.Position;round.Add(new Vector3(q.x,2.5f,q.z));}}}
   internal bool Free(float x,float z){if(GameAreaManager.instance.PointOutOfArea(new Vector3(x,0f,z)))return false;foreach(Vector3 r in round){float a=r.x-x,b=r.z-z;if(a*a+b*b<r.y*r.y)return false;}
    for(int i=0;i<nets.Count;i++){Segment2 s;Vector2 p=new Vector2(x,z);float w=wide[i],u;Bezier3 q=nets[i];Vector3 mid=q.Position(.5f);s.a=new Vector2(q.a.x,q.a.z);s.b=new Vector2(mid.x,mid.z);if(s.DistanceSqr(p,out u)<w*w)return false;s.a=s.b;s.b=new Vector2(q.d.x,q.d.z);if(s.DistanceSqr(p,out u)<w*w)return false;}
    return TerrainManager.instance.WaterLevel(new Vector2(x,z))<Bare(x,z)-.2f;}}

  // ---- the tracks ----
  // The loop of a track the player clicked, its ramps as earth jumps at the nearest place they can be taken.
  internal static DirtLoop LoopOf(DirtTrack t){DirtLoop l=DirtLoop.Through(t.Points.ToArray(),Land);if(l==null)return null;List<Vector3> at=new List<Vector3>();foreach(float r in t.Ramps)at.Add(l.P[Mathf.Clamp((int)(Mathf.Repeat(r,l.Length)/l.Length*l.N),0,l.N-1)]);l.StartOnStraight();
   foreach(Vector3 p in at){int best=0;float bd=float.MaxValue;for(int i=0;i<l.N;i++){float d=(l.P[i]-p).sqrMagnitude;if(d<bd){bd=d;best=i;}}int k=l.Nearest(l.Length*best/l.N);if(k>=0)l.Jumps.Add(k);}return l;}
  internal static RaceCourse CourseOf(DirtTrack t,int laps){DirtLoop l=LoopOf(t);return l==null?null:l.Course(t.Name,t.Surface,laps,Bare);}
  // The stadium's own track, read off its route (the way the expansion's MotorRace walks it, but without starting anything).
  internal static RaceCourse Stadium(ushort venue,int surface,int laps,out string why){why="";BuildingManager bm=BuildingManager.instance;EventManager em=EventManager.instance;NetManager nm=NetManager.instance;ref Building b=ref bm.m_buildings.m_buffer[venue];RaceStartBuildingAI rs=b.Info!=null?b.Info.m_buildingAI as RaceStartBuildingAI:null;ushort r=b.m_eventRouteIndex;
   if(rs==null||r==0||r>=em.m_eventRoutes.m_size||(em.m_eventRoutes.m_buffer[r].m_flags&EventRouteData.Flags.Valid)==0){why="The track isn't finished.";return null;}
   ref EventRouteData e=ref em.m_eventRoutes.m_buffer[r];bool loop=rs.m_loopEventRoute;NetSegment[] sg=nm.m_segments.m_buffer;NetNode[] nd=nm.m_nodes.m_buffer;ushort node,seg,end;
   if(loop){node=sg[e.m_startSegment].m_startNode!=e.m_startNode?sg[e.m_startSegment].m_startNode:sg[e.m_startSegment].m_endNode;seg=sg[e.m_startSegment].m_nextEventRouteSegment;end=node;}else{node=e.m_startNode;seg=e.m_startSegment;end=e.m_endNode;}
   List<Vector3> path=new List<Vector3>();List<ushort> of=new List<ushort>();int guard=0;while(seg!=0&&guard++<4096){Walk(sg[seg].GenerateBezier(seg,node),seg,path,of);ushort nx=sg[seg].m_nextEventRouteSegment,other=sg[seg].m_startNode!=node?sg[seg].m_startNode:sg[seg].m_endNode;
    if((nd[other].m_flags&(NetNode.Flags.Bend|NetNode.Flags.Junction))!=0&&nx!=0)Walk(NetSegment.GenerateIntersectionBezier(seg,nx,other),seg,path,of);seg=nx;node=other;if(node==end)break;}
   RaceCourse k=RaceWay.Lay(bm.GetBuildingName(venue,InstanceID.Empty)??"Race track",path.ToArray(),path.Count,of.ToArray(),loop,loop?e.m_startSegment:(ushort)0,surface,laps);if(k==null)why="The track is too short to race on.";else if(k.Closed)k.FinishAt=laps*k.LapLength;return k;}
  static void Walk(Bezier3 z,ushort seg,List<Vector3> path,List<ushort> of){float len=(z.b-z.a).magnitude+(z.c-z.b).magnitude+(z.d-z.c).magnitude;int n=Math.Max(1,Mathf.RoundToInt(len/10f));for(int i=0;i<n;i++){path.Add(z.Position(i/(float)n));of.Add(seg);}}

  // ---- a race ----
  static VehicleInfo[] poolOf;static readonly List<VehicleInfo> pool=new List<VehicleInfo>();static readonly List<int> weight=new List<int>();static int poolKey=-9;
  // Which cars turn up: rally cars first on dirt, then what else can take it; at a tarmac track night the quick ones; or one class of the player's.
  static VehicleInfo Pick(int surface,int cls,ref Randomizer r){VehicleInfo[] all=Assets.Loaded;if(all.Length==0){Assets.Refresh();all=Assets.Loaded;}int key=surface*100+cls+RaceClasses.All.Length*1000;if(all!=poolOf||key!=poolKey){poolOf=all;poolKey=key;pool.Clear();weight.Clear();HashSet<string> only=cls>=0?new HashSet<string>(RaceClasses.CarsIn(cls)):null;
     for(int pass=0;pass<2&&pool.Count==0;pass++){foreach(VehicleInfo v in all){if(v==null||v.m_vehicleAI is RaceCarAI||!(v.m_vehicleAI is PassengerCarAI)||v.m_generatedInfo==null)continue;CarFacts f=CarBook.Of(v);if(f==null||f.Bike)continue;int w;if(pass==0&&only!=null)w=only.Contains(v.name)?1:0;else w=Share(f.Kind,f.Class,surface);if(w>0){pool.Add(v);weight.Add(w);}}}}
   if(pool.Count==0)return null;int sum=0;foreach(int w in weight)sum+=w;int roll=r.Int32((uint)sum);for(int i=0;i<pool.Count;i++){roll-=weight[i];if(roll<0)return pool[i];}return pool[pool.Count-1];}
  public static int Share(CarKind k,int cls,int surface){if(surface==0)return cls>=3?6:cls==2?4:k==CarKind.Rally?3:cls==1&&k==CarKind.Tuner?1:0;return k==CarKind.Rally?40:k==CarKind.Tuner?4:k==CarKind.Suv?3:k==CarKind.Classic?1:0;}
  static readonly string[] first={"Aino","Bruno","Celia","Dario","Edda","Felix","Greta","Hugo","Iris","Jonas","Karin","Lasse","Mira","Nils","Olga","Pavel","Rosa","Sven","Tilda","Viktor"},last={"Aalto","Berg","Costa","Dahl","Ekman","Falk","Garnier","Hakala","Ivers","Jansen","Kovac","Lind","Moreau","Novak","Ostrom","Pires","Rask","Salo","Torres","Vance"};
  static string NewName(ref Randomizer r){return first[r.Int32((uint)first.Length)]+" "+last[r.Int32((uint)last.Length)];}

  // Simulation thread. The field on its grid, held there until the start.
  static bool Begin(TrackDay d,int cars,int cls,out string why){why="";if(!RaceEngine.Enabled){why="The racing engine is switched off (Race rules).";return false;}if(days.Count>=Most){why="Two races are on already.";return false;}RaceCourse k=d.Course;if(k==null||!k.Ready){why=why.Length>0?why:"The track can't be raced on.";return false;}
   float room=k.LapLength*.5f;int n=Mathf.Clamp(cars,2,Grid);while(n>2&&DirtLoop.GridAt(0,n)>room)n--;Randomizer r=Dice();HashSet<string> names=new HashSet<string>();
   for(int i=0;i<n;i++){VehicleInfo v=Pick(d.Surface,cls,ref r);if(v==null){why="There is no car for it: subscribe to a few, or choose another class.";break;}float s=DirtLoop.GridAt(i,n);int h=k.At(1,s);float lat=Mathf.Clamp(DirtLoop.GridSide(i),-k.Pave[h]+1.2f,k.Pave[h]-1.2f);Vector3 at=k.C[h]+k.D[h]*(s-k.S[h])+k.R[h]*lat;Quaternion rot=Quaternion.LookRotation(k.D[h]);string name;int tries=0;do name=NewName(ref r);while(!names.Add(name)&&tries++<40);
    ushort id=Street.SpawnRacer(v,at,rot,name);if(id==0){why="The game has no room for more vehicles.";break;}DayCar c=new DayCar{Id=id,Prefab=(ushort)v.m_prefabDataIndex,Name=name,Car=GarageWindow.Nice(v),Pos=at,Rot=rot,Rally=d.Surface>0};c.Stats=cls>=0?RaceClasses.Roll(cls,()=>SimulationManager.instance.m_randomizer.Int32(10000u)/10000f):Street.RollStats(v.name);if(cls>=0)c.Stats.Nitro=NfsRules.Charges(c.Stats.Class);held[id]=c;d.Cars.Add(c);}
   if(d.Cars.Count<2){foreach(DayCar c in d.Cars){held[c.Id]=null;Street.Despawn(c.Id);}return false;}
   why="";d.At=clock+7f;days.Add(d);Publish();string what=d.Surface==0?"A track night":d.Surface==1?"A dirt race":"A rallycross race";Say(what+" at "+d.Name+": "+d.Cars.Count+" cars, "+(d.Laps==1?"1 lap":d.Laps+" laps")+".");StreetNews.PostAt(StreetNews.Desk,what+" is about to start at "+d.Name+": "+d.Cars[0].Name+" has the front of the grid. "+(d.Surface==0?"#tracknight":d.Surface==1?"#dirttrack":"#rallycross"),k.C[0]);return true;}
  public static bool OnTrack(DirtTrack t,int laps,int cars,bool random){string why;foreach(TrackDay o in days)if(o.Track==t){Say("They are racing there already.");return false;}TrackDay d=new TrackDay{Name=t.Name,Course=CourseOf(t,laps),Surface=t.Surface,Laps=laps,Track=t,Random=random};if(d.Course==null){Say("That track is too short, or too tight, to race on.");return false;}if(Begin(d,cars,-1,out why))return true;Say(why);return false;}
  public static bool Night(ushort venue,int surface,int laps,int cars,int cls,bool random){string why;foreach(TrackDay o in days)if(o.Venue==venue){Say("They are racing there already.");return false;}if(Taken(venue)){Say("A race day is on there. The track night waits until it is over.");return false;}RaceCourse k=Stadium(venue,surface,laps,out why);if(k==null){Say(why);return false;}
   TrackDay d=new TrackDay{Name=k.Name,Course=k,Surface=surface,Laps=laps,Venue=venue,Random=random};if(Begin(d,cars,cls,out why))return true;Say(why);return false;}
  static bool Taken(ushort venue){EventManager em=EventManager.instance;ref Building b=ref BuildingManager.instance.m_buildings.m_buffer[venue];if((b.m_flags&Building.Flags.Created)==0)return true;ushort ev=b.m_eventIndex;return ev!=0&&ev<em.m_events.m_size&&(em.m_events.m_buffer[ev].m_flags&EventData.Flags.Created)!=0&&!em.m_events.m_buffer[ev].IsComplete;}
  // A pop-up track: a look at a few places every tick until one has room for it.
  static int looks;static int popSurface,popLaps,popCars;static bool popRandom;
  public static void PopUp(int surface,int laps,int cars,bool random){if(looks>0)return;looks=240;popSurface=surface<1?1:surface;popLaps=laps;popCars=cars;popRandom=random;if(!random)Say("Looking for open ground...");}
  static void Look(){looks--;Randomizer r=Dice();Vector3 at=Vector3.zero;bool ok=false;for(int i=0;i<30&&!ok;i++){at=new Vector3(r.Int32(-4700,4700),0f,r.Int32(-4700,4700));ok=!GameAreaManager.instance.PointOutOfArea(at,90f)&&TerrainManager.instance.WaterLevel(new Vector2(at.x,at.z))<Bare(at.x,at.z)-.2f;}
   if(ok){Site s=new Site(at,130f);System.Random dice=new System.Random((int)(r.ULong64()&0x7fffffff));for(int i=0;i<4;i++){DirtLoop l=DirtPlan.Lay(at,Bare,s.Free,dice);if(l==null)continue;string where=StreetNews.PlaceAt(at);TrackDay d=new TrackDay{Name="the pop-up track "+where,Surface=popSurface,Laps=popLaps,Popup=true,Random=popRandom};d.Course=l.Course(d.Name,popSurface,popLaps,Bare);string why;looks=0;if(!Begin(d,popCars,-1,out why))Say(why);return;}}
   if(looks==0&&!popRandom)Say("No open ground big enough for a track was found. It needs about 150 by 150 meters, fairly level, with no trees.");}

  // ---- every tick ----
  internal static bool Pose(ushort id,out Vector3 position,out Quaternion rotation){DayCar c=held[id];position=Vector3.zero;rotation=Quaternion.identity;if(c==null)return false;position=c.Pos;rotation=c.Rot;return true;}
  static bool Live(DayCar c){ref Vehicle v=ref VehicleManager.instance.m_vehicles.m_buffer[c.Id];return Street.IsGenerated(c.Id)&&(v.m_flags&Vehicle.Flags.Created)!=0&&v.m_infoIndex==c.Prefab;}
  internal static void Tick(float dt){clock+=dt;if(looks>0)Look();for(int i=days.Count-1;i>=0;i--){TrackDay d=days[i];try{Step(d);}catch(Exception ex){Debug.LogError("[RaceLab] Track day at "+d.Name+" stopped: "+ex);End(d);}}
   sweep+=dt;if(sweep<.5f)return;sweep=0f;if(days.Count>0||Running)Publish();Plan();}
  static void Step(TrackDay d){RaceCourse k=d.Course;
   if(d.Venue!=0&&Taken(d.Venue)){Say(d.Name+": the track night is over, a race day is on.");End(d);return;}if(d.Track!=null&&!LabRaces.Has(d.Track)){Say("The track is gone: the race is off.");End(d);return;}
   if(d.Phase==0){if(clock<d.At)return;d.Phase=1;d.At=clock;foreach(DayCar c in d.Cars){if(!Live(c)){c.Out=true;continue;}held[c.Id]=null;if(!RaceEngine.BeginVenue(c.Id,k,c.Stats,c.Rally,-1,VehicleManager.instance.m_vehicles.m_buffer[c.Id].Info.name)){Stop(c);c.Out=true;}}return;}
   float gone=clock-d.At;if(d.Phase==1){int on=0;foreach(DayCar c in d.Cars){if(c.Done||c.Out)continue;if(!Live(c)||RoadDrama.CrashEngine.Owns(c.Id)){Drop(d,c,"wrecked");continue;}if(!RaceEngine.Drives(c.Id)||RaceEngine.Health(c.Id)<=0f){if(RaceEngine.Drives(c.Id))RaceEngine.Release(c.Id);Stop(c);Drop(d,c,"out with a broken car");continue;}
     if(RaceEngine.Progress(c.Id)>=k.FinishAt){c.Done=true;c.Place=++d.Placed;c.Time=gone;RaceEngine.Finish(c.Id);if(c.Place==1)Won(d,c);continue;}on++;}
    float limit=60f+d.Laps*k.LapLength/6f;if(on==0||gone>limit){foreach(DayCar c in d.Cars)if(!c.Done&&!c.Out)Drop(d,c,"out of time");d.Phase=2;d.At=clock;}
    foreach(DayCar c in d.Cars)if(c.Out&&c.OutAt>=0f&&clock-c.OutAt>12f){c.OutAt=-1f;Go(c);}return;}
   if(gone>14f)End(d);}
  static void Drop(TrackDay d,DayCar c,string how){c.Out=true;c.OutAt=clock;Say(c.Name+" is "+how+" at "+d.Name+".");}
  static void Stop(DayCar c){ref Vehicle v=ref VehicleManager.instance.m_vehicles.m_buffer[c.Id];if(!Live(c))return;Vehicle.Frame f=v.GetLastFrameData();c.Pos=f.m_position;c.Rot=f.m_rotation;held[c.Id]=c;}
  static void Go(DayCar c){if(held[c.Id]==c)held[c.Id]=null;if(Live(c))Street.Despawn(c.Id);}
  static void Won(TrackDay d,DayCar c){string t=RmText(c.Time);Say(c.Name+" wins at "+d.Name+" in "+t+".");StreetNews.Post(StreetNews.Desk,c.Name+" wins at "+d.Name+" in a "+c.Car+": "+(d.Laps==1?"one lap":d.Laps+" laps")+" in "+t+".",c.Id);}
  public static string RmText(float s){int m=(int)(s/60f);float r=s-m*60f;return m+":"+r.ToString("00.0",System.Globalization.CultureInfo.InvariantCulture);}
  static void End(TrackDay d){foreach(DayCar c in d.Cars)Go(c);days.Remove(d);Publish();}
  public static void StopAll(){looks=0;foreach(TrackDay d in days.ToArray())End(d);Say("The races are stopped.");}
  internal static void Clear(){days.Clear();Array.Clear(held,0,held.Length);looks=0;Shown=new DirtStrip[0];Board=new DayRow[0];Running=false;Status="";next=clock+150f;nextOfficial=clock+900f;lock(log)log.Clear();poolOf=null;}
  static void Publish(){List<DirtStrip> s=new List<DirtStrip>();List<DayRow> rows=new List<DayRow>();string title="";foreach(TrackDay d in days){if(d.Popup||d.Venue!=0)s.Add(new DirtStrip{Of=d,Course=d.Course,Whole=d.Popup});if(d!=days[days.Count-1])continue;Where=d.Course.C[0];title=d.Name+(d.Phase==0?" · on the grid":d.Phase==2?" · finished":"");
     List<DayCar> o=new List<DayCar>(d.Cars);o.Sort((a,b)=>a.Done!=b.Done?(a.Done?-1:1):a.Done?a.Place.CompareTo(b.Place):a.Out!=b.Out?(a.Out?1:-1):RaceEngine.Progress(b.Id).CompareTo(RaceEngine.Progress(a.Id)));
     foreach(DayCar c in o)rows.Add(new DayRow{Name=c.Name,Out=c.Out,Done=c.Done,Text=c.Car+"  ·  "+(c.Done?RmText(c.Time):c.Out?"out":d.Phase==0?"ready":"lap "+Mathf.Clamp((int)(RaceEngine.Progress(c.Id)/Math.Max(1f,d.Course.LapLength))+1,1,d.Laps)+" of "+d.Laps+", "+(int)(RaceEngine.Speed(c.Id)*3.6f)+" km/h")});}
   foreach(DirtStrip v in RaceWay.Laid())s.Add(v);foreach(DirtStrip v in Meetups.Humped())s.Add(v);Shown=s.ToArray();Board=rows.ToArray();Title=title;Running=days.Count>0;}

  // ---- by chance ----
  static void Plan(){if(RacerMode.On||false)return;Randomizer r=Dice();
   if(Random&&Every>0f&&clock>=next){next=clock+Every*60f*(.7f+.6f*r.Int32(1000u)/1000f);if(days.Count==0&&looks==0)Any(ref r);}
   if(RaceDays&&clock>=nextOfficial){nextOfficial=clock+1500f+r.Int32(900u);foreach(VenueView v in RaceWay.Venues())if(v.Valid&&v.Garages>0&&!v.Busy){string why;int surface=r.Int32(3u);if(RaceWay.StartRace(v.Building,3+r.Int32(3u),surface==0?"Race day":surface==1?"Dirt race day":"Rallycross race day",RaceClasses.Open,surface,out why))Say("A race day at "+v.Name+" starts by itself.");break;}}}
  static void Any(ref Randomizer r){List<int> k=new List<int>();DirtTrack[] t=LabRaces.Tracks.ToArray();List<VenueView> v=RaceWay.Venues();v.RemoveAll(x=>!x.Valid||x.Busy);for(int i=0;i<t.Length;i++)k.Add(i);for(int i=0;i<v.Count;i++){k.Add(1000+i);k.Add(1000+i);}if(PopUps){k.Add(5000);k.Add(5000);}if(k.Count==0)return;int c=k[r.Int32((uint)k.Count)],n=5+r.Int32(4u),laps=2+r.Int32(3u);
   if(c<1000)OnTrack(t[c],laps,n,true);else if(c<5000)Night(v[c-1000].Building,r.Int32(3u),laps,n,-1,true);else PopUp(1+r.Int32(2u),laps,n,true);}

  // ---- saved with the mod's settings ----
  internal static void Write(BinaryWriter w){w.Write(Random);w.Write(PopUps);w.Write(RaceDays);w.Write(Every);w.Write(Cars);w.Write(Laps);w.Write(Surface);w.Write(NightSurface);w.Write(NightCars);w.Write(NightLaps);w.Write(RaceWay.Jumps);}
  internal static void Read(BinaryReader r){if(r.BaseStream.Position>=r.BaseStream.Length)return;Random=r.ReadBoolean();PopUps=r.ReadBoolean();RaceDays=r.ReadBoolean();Every=CityDrama.Rules.Clamp(r.ReadSingle(),2f,30f,8f);Cars=Mathf.Clamp(r.ReadInt32(),2,Grid);Laps=Mathf.Clamp(r.ReadInt32(),1,10);Surface=Mathf.Clamp(r.ReadInt32(),1,2);NightSurface=Mathf.Clamp(r.ReadInt32(),0,2);NightCars=Mathf.Clamp(r.ReadInt32(),2,Grid);NightLaps=Mathf.Clamp(r.ReadInt32(),1,10);RaceWay.Jumps=r.ReadBoolean();}
 }
}
