using System;
using System.Collections.Generic;
using UnityEngine;
using Pen=CitiesStreetRacing.Hud; // (RaceShow.Hud is the switch)
namespace CitiesStreetRacing {
 // v16 police chase runs (2026-12-21; user: "add a police chase only mechanic for random street races"). Now and then a
 // few cars driving the same way in ordinary traffic are caught street racing on the spot: no meet, no route, no
 // finish line and no winner - the police are on them from the start and each driver just tries to get away.
 // - It starts under a patrol car's nose where it can: a free patrol car that sees two or more allowed cars driving
 //   together leads the chase from the first second (after about 20 s of looking for that, any group will do; a patrol
 //   car that happens to see such a group leads too). More of them at night.
 // - The way out is made up as they go: a few random junctions ahead (CourseBuilder.Getaway); before it runs out it is
 //   laid on further and its cars and their units move over to the longer course as they drive (RaceEngine.Reroute).
 // - They split up: where a way out is laid on, some of its cars may be given another way from the junction there, each
 //   lot with its own police behind it (a "wing" of the run: its course and the cars on it). Crew mates stay together.
 // - The drivers know they are hunted (RaceEngine.Hunted, RaceMind): no easing off, nitro to break away from a unit
 //   close behind, the side a unit comes up on covered, a hothead leans on a unit alongside.
 // - A car is out of the run when it escapes (out of sight long enough: back to its trip), is busted, wrecks or its
 //   driver runs for it on foot. The last one still running gets the units the others freed and a step of heat; one
 //   that puts a police car out of the chase gets more heat too. The run is over when none is left.
 // - Something to run for: getting away pays REP and money by how long the run lasted and how hot it was (RunRules.Rep,
 //   Cash), a wreck costs REP and nerve as in a race, and the run ends with a card of its own (League.RunFinish). It is
 //   no race: no season points, no entry fee, no records.
 // - On screen (Street.RunView, published every half second): a strip over the HUD of the followed car (time, heat,
 //   units, the escape bar, who is left), the run on the Live tab with its ways out from above, the [ ] keys and the TV
 //   director, the camera handed on when the followed car is out, and the chase told on the ticker and over the cars.
 // The rules of a run that need no city (tested offline: VerifyStreet.V17ChaseTests, V17RunTests, V17ShowTests).
 public static class RunRules {
  public const string Away="got away",Busted="busted",Wrecked="wrecked",OnFoot="ran for it on foot",LetGo="let go",Slipped="slipped away",NotChased="not chased",Running="still running",Gone="gone";
  // every way a car leaves a run, in the order the result line gives them
  public static readonly string[] Ends={Away,Busted,Wrecked,OnFoot,LetGo,Slipped,NotChased,Running,Gone};
  // How a car still driving left the run once nobody is after it. "Got away" only when the police were on it, had seen
  // it and lost it (out of sight long enough): one whose chase was called off was let go, one no unit ever came for was
  // not chased, and one the units sent after it never once saw slipped away (no REP and no money for that).
  public static string Outcome(bool hunted,bool lost){return Outcome(hunted,lost,true);}
  public static string Outcome(bool hunted,bool lost,bool met){return !hunted?NotChased:!lost?LetGo:met?Away:Slipped;}
  // A junction is somewhere to make for when a car can drive out of it again whichever road it came in by: two roads
  // out, or one that is one-way out (`both`: the roads out that can be driven in by as well).
  public static bool WayOut(int exits,int both){return exits>=2||exits==1&&both==0;}
  // The result line: every car of the run, by how it ended (one that ended some other way counts as gone).
  public static string Tally(IEnumerable<string> ends){int[] n=new int[Ends.Length];foreach(string e in ends){int i=Array.IndexOf(Ends,e);n[i<0?Ends.Length-1:i]++;}
   string t="";for(int i=0;i<n.Length;i++)if(n[i]>0)t+=(t.Length>0?", ":" ")+n[i]+" "+Ends[i];return t.Length>0?t+".":"";}

  // ---- v17: where a run starts ----
  // A patrol car sees a car: on its level, within `radius`, in front of it (cosFov: the cosine of half its field of
  // view) or right beside it (within `aware`, any side). What Street.Spot asks of a unit, but for the buildings in between.
  public static bool Sees(Vector3 cop,Vector3 facing,Vector3 car,float radius,float cosFov,float aware){Vector3 d=car-cop;if(Math.Abs(d.y)>3f)return false;d.y=0f;facing.y=0f;float dist=d.magnitude;
   return dist<=radius&&(dist<aware||facing.sqrMagnitude>.01f&&Vector3.Dot(facing.normalized,d/Math.Max(.1f,dist))>=cosFov);}
  // The looks for a run (one every half second once one is due): first for cars in front of a patrol car; after about
  // 20 s of those with nothing found, any group will do (a city with few patrol cars still gets its runs).
  public const int PatrolLooks=40;
  public static bool PatrolLook(int looks){return looks<PatrolLooks;}
  // How fast the wait for the next run passes: half as fast again at night, three quarters by day; in a city with no
  // day and night, as the panel's number says.
  public static float Pace(bool dayNight,bool night){return !dayNight?1f:night?1.5f:.75f;}

  // ---- v17: the last one running, a unit down ----
  public static bool LastCar(int left,int started,bool called){return left==1&&started>1&&!called;}
  // What is said then: only what was really sent after it (sent: units that joined its chase just now; units: on it now).
  public static string LastLine(string name,int sent,int units){return "Only "+name+" is still running"+(sent>0?" - "+sent+" more unit"+(sent==1?"":"s")+" sent after it, "+units+" on it now!":units>0?" - no more units to send, "+units+" on it.":".");}
  // A wrecked unit is a racer's doing when that racer was in contact with it this many simulation frames before or
  // less (about 5 s: 16 frames are 0.576 s).
  public const uint DownFrames=140u;
  public static bool DownBy(uint now,uint touched,uint within){return touched!=0u&&now-touched<=within;}

  // ---- v17: driving like one who is hunted (RaceMind) ----
  // What breaking away is worth to a hunted driver: a unit within 40 m behind (or alongside), more the more frightened.
  public static float FleeWorth(bool unit,float behind,float fear){return unit&&behind<40f?.7f+.3f*Mathf.Clamp01(fear):0f;}
  // Who leans on a unit alongside: a hothead; a dirty driver once that unit has hit it and it is angry.
  public static bool Leans(Persona who,float anger,bool hitByIt){return who==Persona.Hothead||who==Persona.Dirty&&anger>.3f&&hitByIt;}

  // ---- v17: splitting up ----
  // Who takes the other way where a way out forks (true), by each car's crew (0: rides alone). Crew mates stay
  // together; one crew, or one car, is picked to peel off (u: a random number 0-1 - one time in four nobody does), and
  // the bigger lot keeps the first way. All false: they stay together.
  public const float StayTogether=.25f;
  public static bool[] Split(int[] crews,float u){int n=crews.Length;bool[] other=new bool[n];if(n<2)return other;int[] lot=new int[n];int lots=0;
   for(int i=0;i<n;i++){lot[i]=-1;if(crews[i]>0)for(int j=0;j<i;j++)if(crews[j]==crews[i]){lot[i]=lot[j];break;}if(lot[i]<0)lot[i]=lots++;}
   if(lots<2||u<StayTogether)return other;int pick=Math.Min(lots-1,Math.Max(0,(int)((u-StayTogether)/(1f-StayTogether)*lots))),size=0;
   for(int i=0;i<n;i++)if(lot[i]==pick){other[i]=true;size++;}if(size*2>n)for(int i=0;i<n;i++)other[i]=!other[i];return other;}
  // The second way is laid with the first way's new roads counted this many times their length, so it takes others
  // where there are any.
  public const float ForkPenalty=3f;
  // Two ways out laid on from the same road really part: each has 400 m of road of its own or more, no more than two
  // fifths of the shorter one's new road is the other's too (shared: metres), and they end 200 m apart or more.
  public static bool Parted(float shared,float freshA,float freshB,float endsApart){float least=Math.Min(freshA,freshB);return least>=400f&&shared<=.4f*least&&endsApart>=200f;}
  public static string SplitLine(IList<string> names){string who="";for(int i=0;i<names.Count;i++)who+=(i==0?"":i==names.Count-1?" and ":", ")+names[i];return names.Count==0?"":"They split up: "+who+(names.Count==1?" takes":" take")+" another way - the police have to divide.";}

  // ---- v17: what the screen says of a run (the HUD strip, the Live tab, the camera, the ticker) ----
  public static string Mins(float s){int t=Math.Max(0,(int)s);return t/60+":"+(t%60).ToString("00");}
  const string Dot="   \u00b7   ",Mid="  \u00b7  ";
  // The strip's first line for the car the camera follows (seconds < 0: it is out of its run and still hunted - no
  // clock; heat 0: no unit is after it yet).
  public static string HudLine(float seconds,int heat,int units){return "Police chase"+(seconds>=0f?"  "+Mins(seconds):"")+Dot+(heat>0?"heat "+heat+Dot+units+(units==1?" police car":" police cars"):"nobody after them yet");}
  // Its last line: how many are still at it, and how the others ended.
  public static string HudLeft(int left,int started,int away,int busted,int wrecked){return left+" of "+started+" still running"+(away>0?Mid+away+" got away":"")+(busted>0?Mid+busted+" busted":"")+(wrecked>0?Mid+wrecked+" wrecked":"");}
  // The escape bar between them. 0: the police have been called, no unit is after the car yet; 1: a unit has it in
  // sight; 2: its units are on their way and none has seen it yet; 3: out of their sight - `searching` of the `evade`
  // seconds gone, then it is away. fill: how much of the bar is filled.
  public static int EscapeBar(bool hunted,bool seen,bool inbound,float searching,float evade,out string label,out float fill){fill=1f;
   if(!hunted){label="Police called";fill=0f;return 0;}if(seen){label="In sight";return 1;}if(inbound){label="Units on the way";return 2;}
   evade=Math.Max(1f,evade);searching=Mathf.Clamp(searching,0f,evade);fill=searching/evade;label="Losing them "+(int)searching+" / "+(int)Math.Ceiling(evade)+" s";return 3;}
  // The Live tab lists the car that has run furthest first, and the [ ] keys go through them in that order (cars level
  // on metres: as they started).
  public static int[] Order(IList<float> metres){int[] o=new int[metres.Count];for(int i=0;i<o.Length;i++)o[i]=i;Array.Sort(o,(a,b)=>metres[a]!=metres[b]?metres[b].CompareTo(metres[a]):a.CompareTo(b));return o;}
  // [ and ]: from the followed car (at; -1: none of the run's) to the one ahead (-1) or behind (+1), round and round.
  public static int Step(int at,int dir,int n){return n<=0?-1:at<0?0:((at+dir)%n+n)%n;}
  // The camera stays this long on a followed car that is out of the run, then goes to the nearest one still running -
  // only while it is still on that car (target: what the game's camera follows now), or on nothing because the car is
  // gone from the map. The player picked something else or let the camera go: it is left alone.
  public const float Linger=3f;
  public static bool HandOver(ushort watched,ushort target,bool watchedThere){return watched!=0&&(target==watched||target==0&&!watchedThere);}
  public static int NextCar(Vector2 from,IList<Vector2> at){int best=-1;float bd=float.MaxValue;for(int i=0;i<at.Count;i++){float d=(at[i]-from).sqrMagnitude;if(d<bd){bd=d;best=i;}}return best;}
  // The ticker: one car's chase says something every CarGap seconds at most and the whole run every RunGap (four cars
  // with sixteen units would fill it); a step of heat and an air unit are always said. LostAfter: out of sight this long
  // before "out of sight" is said (a unit at the edge of its view sees the car on and off).
  public const float CarGap=6f,RunGap=2.5f,LostAfter=3f;
  public static bool Say(float now,float carLast,float runLast,bool always){return always||now-carLast>=CarGap&&now-runLast>=RunGap;}
  public static string HeatLine(string name,int heat){return "Heat "+heat+" on "+name+(heat==2?" - roadblocks and spike strips from now on":heat>=5?" - everything they have":" - more units on the way");}
  public static string AwayLine(string name,float seconds,int heat,int rep,int cash){return name+" shook off the police after "+Mins(seconds)+(heat>0?" at heat "+heat:"")+": +"+rep+" REP, "+RaceNews.Money(cash*100);}

  // ---- v17: what a run is worth to a driver ----
  // Getting away pays by how long the run lasted (up to five minutes count) and by the heat on the car when the police
  // lost it, with more for every police car it put out of the chase and for being the last one running. One still
  // running when it leaves the run (the run called off after 15 minutes, no road left) gets half of that. Slipping off
  // unseen, being let go or never chased pays nothing. A wreck costs REP as it does in a race. A bust costs what the
  // league takes for one - taken when the driver was arrested (League.Busted, with the fine): here it is only shown.
  public const int WreckRep=-30;
  public static int Rep(string how,float seconds,int heat,int unitsLost,bool last){if(how==Wrecked)return WreckRep;if(how==Busted)return -League.BustRep;if(how!=Away&&how!=Running)return 0;
   float t=Mathf.Clamp(seconds,0f,300f);int h=Mathf.Clamp(heat,1,5);float rep=(30f+.4f*t)*(h+2)/3f+25f*Math.Max(0,unitsLost)+(last?50f:0f);return (int)Math.Round(how==Away?rep:rep*.5f);}
  public static int Cash(string how,float seconds,int heat,int unitsLost,bool last){if(how!=Away&&how!=Running)return 0;
   float t=Mathf.Clamp(seconds,0f,300f);int h=Mathf.Clamp(heat,1,5);float cash=500f+8f*t*(h+1)/2f+400f*Math.Max(0,unitsLost)+(last?1000f:0f);return (int)Math.Round(how==Away?cash:cash*.5f);}
 }
 // v17: the run as the screen shows it - the HUD strip, the Live tab and its map, the camera keys and the hand-over.
 // The simulation publishes a new one every half second (Street.RunView) and never changes one it has published: the
 // Unity thread reads it. Cars: still running, the one that has run furthest first; Out: as they left.
 public sealed class RunCar {public ushort Car;public string Name="",Took="" /* what the car took on the way (v17 dents; ""): shown once it is out */,Status=""; /* how it left the run ("": still in it) */public bool Hunted,Seen,Inbound;public int Heat,Units,UnitsLost,Wing,Rep,Cash;public float Searching,Evade,Metres,Seconds;public Vector2 At;}
 public sealed class RunView {public float Seconds;public int Started,Away,Busted,Wrecked;public bool Over;public RunCar[] Cars=new RunCar[0],Out=new RunCar[0];public Vector2[][] Ways=new Vector2[0][];
  public RunCar Car(ushort id){foreach(RunCar c in Cars)if(c.Car==id)return c;return null;}
  public RunCar Gone(ushort id){RunCar r=null;foreach(RunCar c in Out)if(c.Car==id)r=c;return r;}}
 // What a run keeps of each of its cars (simulation thread): the police's view of it at the last look, what has been
 // said of it, and what it left with.
 sealed class RunMark {internal SuspectView Look;internal string Took="";internal bool Chased,SaidLost,Settled,Last;internal float SaidAt=-99f;internal int Rep,Cash;internal Vector2 At;}
 // v17: a run's own state. Its cars may part: each wing is one way out and the cars on it. Fork: a wing's longer way is
 // laid (First) and some of its cars (Other) are to get another one, laid at the next look.
 sealed class RunWing {internal RaceCourse Course;internal PathUnit.Position Tail; /* its way out ends in this lane */internal readonly List<Racer> Cars=new List<Racer>();internal float MovedAt,PartS=-1f; /* where on its course it leaves the others' way (said when its first car gets there) */internal RunFork Fork;internal RaceCourse Lined;internal Vector2[] Line; /* its way out as the map draws it (Street.WayLine) */}
 sealed class RunFork {internal RaceCourse Old,First;internal PathUnit.Position FirstTail;internal int At;internal List<Racer> Other;internal List<Vector3> Went;}
 sealed class RunState {internal readonly List<RunWing> Wings=new List<RunWing>();internal ushort Spotter,SpottedCar; /* the patrol car that saw them and the car it leads the chase of */internal bool LastCalled;internal int Parted;
  internal readonly Dictionary<Racer,RunMark> Marks=new Dictionary<Racer,RunMark>();internal float SaidAt=-99f;internal Racer Sole; /* the only car left at the end of the last look: when it goes, it was the last one running */
  internal RunMark Mark(Racer c){RunMark m;if(!Marks.TryGetValue(c,out m))Marks[c]=m=new RunMark();return m;}
  internal RunWing Of(Racer c){foreach(RunWing w in Wings)if(w.Cars.Contains(c))return w;return null;}}
 public static partial class Street {
  public static volatile float ChaseRate=1f;public static volatile int ChaseHeat=2; // panel: per 10 minutes (0 off), the heat they start at
  public static volatile bool ChaseSplit=true; // panel: the cars of a run may take different ways out at a junction
  public static volatile int ChaseRuns,RunAway,RunCaught,RunWrecked;public static volatile string ChaseStatus="No police chase run yet.";
  // What the screen shows of the run going now, or of the last one (Over): the HUD strip, the Live tab, the camera.
  public static volatile RunView RunView;
  static bool runAsked; // a run asked for from the panel: the camera goes to its first car (BeginRun)
  // (RunFirst: the first way out is short, so the first fork comes after half a minute or so; RunFork: a way laid on for
  // two cars or more, the next fork sooner than a lone car's RunLay)
  static float nextRun=45f;const float RunLay=2600f,RunFirst=1100f,RunFork=1500f,RunAhead=750f,RunLongest=900f,RunGrace=75f;
  static int runLooks,copCursor=1;
  // Every half second (Tick): when one is due, look through the traffic for cars to run - in front of a patrol car
  // first (RunRules.PatrolLook). The wait passes faster at night (RunRules.Pace).
  static void Runs(){if(ChaseRate<=0f||!RaceEngine.Enabled)return;if(clock<nextRun)nextRun-=.5f*(RunRules.Pace(SimulationManager.instance.m_enableDayNight,SimulationManager.instance.m_isNightTime)-1f);
   if(clock<nextRun||races.Count>=MaxRaces)return;foreach(Sprint r in races)if(r.Format==HeatFormat.Chase)return;
   runTried=runSaid=false;runTries=0;runMost=2;bool ok=RunRules.PatrolLook(runLooks++)?FindRunNearPatrol(3000):FindGroup(false,true);if(ok)nextRun=clock+StreetRules.Interval(ChaseRate/10f,SimulationManager.instance.m_randomizer.Int32(1,9999)/10000f);else if(runTried)nextRun=Math.Max(nextRun,clock+8f);}
  // Panel and bridge: one now - near the camera if it can, else in front of a patrol car anywhere in the city, else
  // anywhere - and the camera on its first car. One run at a time, and every press says what came of it.
  internal static void RunNow(){runAsked=true;try{RunAsked();}finally{runAsked=false;}}
  static void RunAsked(){if(!RaceEngine.Enabled){ChaseStatus="The racing engine is off (Driving).";return;}if(races.Count>=MaxRaces){ChaseStatus="Too many races running already (Meets: races at once).";return;}
   foreach(Sprint r in races)if(r.Format==HeatFormat.Chase){ChaseStatus="A police chase run is already going.";return;}
   runTried=runSaid=false;runTries=0;runMost=4;if(FindGroup(true,true)||!runTried&&FindRunNearPatrol(VehicleManager.instance.m_vehicles.m_buffer.Length)||!runTried&&FindGroup(false,true))return;
   if(!runTried)ChaseStatus="No two allowed cars driving close together the same way right now. Try again in busier traffic, or allow more car models.";
   else if(!runSaid)ChaseStatus="Couldn't start a chase run with the cars found (not on one road). Try again.";}
  // (a look goes through up to `runMost` groups: two when it looks by itself, four when asked for one now)
  static bool runTried,runSaid;static int runTries,runMost=2;
  static bool NoRun(string why){ChaseStatus=why;runSaid=true;return false;}

  // A free patrol car with allowed cars in its view (as it spots a race: Spot), two or more of them driving the same
  // way: the run starts with that unit on them. `budget` of the city's cars a look (a big city takes a few looks to go
  // round), one group for each patrol car.
  static bool FindRunNearPatrol(int budget){Vehicle[] b=VehicleManager.instance.m_vehicles.m_buffer;float cos=Mathf.Cos(FovHalf*Mathf.Deg2Rad);
   for(int n=0;n<budget;n++){ushort cop=(ushort)copCursor++;if(copCursor>=b.Length)copCursor=1;
    if((b[cop].m_flags&(Vehicle.Flags.Created|Vehicle.Flags.Spawned|Vehicle.Flags.Emergency2))!=(Vehicle.Flags.Created|Vehicle.Flags.Spawned)||!Pursuits.FreeUnit(cop,ref b[cop]))continue;
    Vehicle.Frame cf=b[cop].GetLastFrameData();Vector3 fw=cf.m_rotation*Vector3.forward;
    foreach(ushort id in Nearby(cf.m_position,DetectionRadius)){if(id==cop||Eligible(id)==0)continue;Vector3 p=b[id].GetLastFramePosition(),d=p-cf.m_position;d.y=0f;
     if(!RunRules.Sees(cf.m_position,fw,p,DetectionRadius,cos,Aware)||d.sqrMagnitude>25f*25f&&!Pursuits.Clear(cf.m_position,p))continue;
     int chance=Assets.Chance(b[id].Info.name);if(chance==0||SimulationManager.instance.m_randomizer.Int32(100u)>=chance)continue;
     List<ushort> group=RunGroup(id);if(group.Count<2)continue;
     if(BeginRun(group,cop))return true;if(runTries>=runMost)return false;break;}}
   return false;}
  // The cars to run with a seed car: allowed cars within 120 m driving the same way on its level, the nearest first, two
  // to four in all (as a street race's group: FindGroup).
  static List<ushort> RunGroup(ushort id){Vehicle[] b=VehicleManager.instance.m_vehicles.m_buffer;List<ushort> others=new List<ushort>();List<float> distances=new List<float>();Vector3 p=b[id].GetLastFramePosition(),vel=b[id].GetLastFrameVelocity();
   foreach(ushort other in Nearby(p,120)){if(other==id||others.Contains(other)||Eligible(other)==0)continue;if(!StreetRules.Pair(p-b[other].GetLastFramePosition(),vel,b[other].GetLastFrameVelocity()))continue;int oc=Assets.Chance(b[other].Info.name);if(oc==0||SimulationManager.instance.m_randomizer.Int32(100u)>=oc)continue;
    float d=(b[other].GetLastFramePosition()-p).sqrMagnitude;int at=0;while(at<distances.Count&&distances[at]<d)at++;others.Insert(at,other);distances.Insert(at,d);}
   List<ushort> group=new List<ushort>{id};if(others.Count==0)return group;int size=RaceRules.GroupSize(SimulationManager.instance.m_randomizer.Int32(100u),others.Count+1);for(int k=0;k<others.Count&&group.Count<size;k++)group.Add(others[k]);return group;}

  // spotter: the free patrol car that saw the group's first car (FindRunNearPatrol); 0: any group in traffic.
  static bool BeginRun(List<ushort> group,ushort spotter=0){runTried=true;runTries++;if(group.Count<2)return false;VehicleManager vm=VehicleManager.instance;
   Vector3 p=vm.m_vehicles.m_buffer[group[0]].GetLastFramePosition(),fw=vm.m_vehicles.m_buffer[group[0]].GetLastFrameVelocity();fw.y=0f;if(fw.sqrMagnitude<.01f)return false;fw.Normalize();
   Vector3 back=p;foreach(ushort id in group){Vector3 q=vm.m_vehicles.m_buffer[id].GetLastFramePosition();if(Vector3.Dot(q-p,fw)<Vector3.Dot(back-p,fw))back=q;}
   if(spotter==0&&Pursuits.EnsureUnits(p,fw,group.Count,false)<1){nextRun=Math.Max(nextRun,clock+60f);runTries=99;runLooks=0;return NoRun("No patrol car free near those cars (a police station with cars to spare within 3 km): no chase run.");}
   PathUnit.Position lane,tail;Vector3 travel,from=back-fw*6f;if(!CourseBuilder.StartLane(from,fw,out lane,out travel)||Vector3.Dot(travel,fw)<.5f)return false;
   // the cars are looked at on the first stretch of road, before the rest of the way out is laid and its line worked
   // out (the slow part): two of them on that road, or no run - cars side by side on two streets are no group
   bool apart=false;RaceCourse k=CourseBuilder.Getaway(from,lane,null,0,ChaseSplit?RunFirst:RunLay,out tail,road=>{int on=0;foreach(ushort id in group){Vehicle.Frame f=vm.m_vehicles.m_buffer[id].GetLastFrameData();if(road.OnLaid(f.m_position,f.m_rotation*Vector3.forward,250f))on++;}apart=on<2;return !apart;});
   if(k==null)return NoRun(apart?"Those cars weren't on the same road: no chase run.":"No way out from there (too few roads ahead): no chase run.");
   // who is in, before anything is done to a car: a look that comes to nothing leaves the traffic as it was
   List<Racer> fit=new List<Racer>();foreach(ushort id in group){uint c=Eligible(id);if(c==0)continue;Vehicle.Frame f=vm.m_vehicles.m_buffer[id].GetLastFrameData();if(!RaceEngine.Fits(k,f.m_position,f.m_rotation*Vector3.forward))continue;
    fit.Add(new Racer{Car=id,Prefab=vm.m_vehicles.m_buffer[id].m_infoIndex,Citizen=c,Last=f.m_position,LapStart=clock});}
   if(fit.Count<2)return NoRun("Those cars weren't on the same road: no chase run.");
   // the car the patrol car saw (the group's first); with no spotter, a free patrol car that happens to see one of them
   ushort seen=spotter!=0?group[0]:(ushort)0;if(spotter==0)foreach(Racer r in fit){ushort sees=Spot(r.Last);if(sees!=0){spotter=sees;seen=r.Car;break;}}
   Sprint s=new Sprint{Format=HeatFormat.Chase,StartTime=RaceEngine.Now,Start=clock,Track=true,Name="Police chase",Course=k,Tail=tail,Goal=k.C[k.Count-1],DetectAt=float.PositiveInfinity,ReportAt=clock+(spotter!=0?.5f:2f),ChaseHeat=Mathf.Clamp(ChaseHeat,1,5)};
   foreach(Racer r in fit){Join(r);if(RaceEngine.Begin(r.Car,k))s.Cars.Add(r);else{Leave(r);League.Leave(r.Car);}}
   if(s.Cars.Count<2){foreach(Racer r in s.Cars){Leave(r);League.Leave(r.Car);ResumeJourney(r.Car);}return NoRun("The racing engine couldn't take those cars: no chase run.");}
   // (the unit leads the chase of the car it saw, which is hunted first; that one not in the run: of the first that is)
   if(spotter!=0){int at=0;for(int i=0;i<s.Cars.Count;i++)if(s.Cars[i].Car==seen)at=i;Racer first=s.Cars[at];s.Cars.RemoveAt(at);s.Cars.Insert(0,first);Spotted++;}
   RunState run=s.Run=new RunState{Spotter=spotter,SpottedCar=spotter!=0?s.Cars[0].Car:(ushort)0};RunWing w=new RunWing{Course=k,Tail=tail,MovedAt=clock};run.Wings.Add(w);foreach(Racer r in s.Cars){w.Cars.Add(r);RaceEngine.Hunted(r.Car,true);}
   s.StartCount=s.Cars.Count;races.Add(s);Count=races.Count;PublishRacers();ChaseRuns++;runSaid=true;runLooks=0;
   ChaseStatus=Status="Police chase run: "+s.StartCount+" cars"+(spotter!=0?", spotted by a patrol car.":".");RaceNews.Add(s.Cars[0].Car,0,NewsKind.Chase,0f,spotter!=0?"A patrol car has spotted "+s.StartCount+" street racers - they are making a run for it!":s.StartCount+" street racers are making a run for it - police inbound!");ActionCamera.Request(s.Cars[0].Car,"Police chase",runAsked?9:3,runAsked);Show(s,false);
   Debug.Log("[StreetRacing] Chase run: "+s.StartCount+" cars, heat "+s.ChaseHeat+", "+(int)k.FinishAt+" m laid"+(spotter!=0?", spotted by unit "+spotter:""));return true;}

  // Every half second for a run, once the wrecked and vanished cars are out. False: over.
  static bool RunStep(Sprint r){RunState run=r.Run;if(run==null){run=r.Run=new RunState();RunWing all=new RunWing{Course=r.Course,Tail=r.Tail,MovedAt=clock};all.Cars.AddRange(r.Cars);run.Wings.Add(all);} // (a run always has its state: BeginRun)
   foreach(Racer c in r.Gone)Settle(r,c); // (the wrecked, the busted and the vanished are out by now: Tick)
   foreach(Racer c in r.Cars){Vector3 p=VehicleManager.instance.m_vehicles.m_buffer[c.Car].GetLastFramePosition();c.Distance+=Math.Min(600f,(p-c.Last).magnitude);c.Last=p;} // (a look is up to about 6 s of driving at game speed 3: the cap only keeps a jump out)
   if(clock>=r.ReportAt)foreach(Racer c in r.Cars){if(c.Hunted||clock<c.TryAt)continue;c.TryAt=clock+4f;Hunt(r,c);}
   Beats(r);
   // nobody is after it any more: the police lost it (it got away - or slipped away, never seen by any of them), its
   // chase was called off (let go), or no unit ever came for it (not chased) - back to its trip either way (what it
   // earned and what is said of it: Settle)
   for(int i=r.Cars.Count-1;i>=0;i--){Racer c=r.Cars[i];if(c.Hunted?Pursuits.IsSuspect(c.Car):clock-r.Start<35f)continue;
    bool met=false,lost=c.Hunted&&Pursuits.TookEscape(c.Car,out met);c.Status=RunRules.Outcome(c.Hunted,lost,met);Out(r,c);ResumeJourney(c.Car);}
   if(r.Cars.Count==0)return false;
   if(clock-r.Start>RunLongest){for(int i=r.Cars.Count-1;i>=0;i--)Drop(r,r.Cars[i],RunRules.Running);return false;} // long enough: the ones still at it are in the result too
   // the last one still running: a step of heat and the units the others freed (only what was sent is said)
   if(RunRules.LastCar(r.Cars.Count,r.StartCount,run.LastCalled)&&r.Cars[0].Hunted){run.LastCalled=true;Racer c=r.Cars[0];int units,sent=Pursuits.AllOn(c.Car,out units);
    if(sent>=0){RaceNews.Add(c.Car,0,NewsKind.Chase,0f,RunRules.LastLine(c.Name,sent,units));Popups.Add(c.Car,"LAST ONE RUNNING",3);ActionCamera.Request(c.Car,"Police chase: the last one running",3);
     SuspectView now;if(Pursuits.Look(c.Car,out now))run.Mark(c).Look=now;}} // (its step of heat is said with it, not again at the next look)
   Further(r);if(r.Cars.Count==0)return false;
   ChaseStatus="Police chase run: "+r.Cars.Count+" of "+r.StartCount+" still running"+(run.Wings.Count>1?", "+run.Wings.Count+" ways out":"")+", "+(clock-r.Start).ToString("0")+" s."+Tally(r);run.Sole=r.Cars.Count==1?r.Cars[0]:null;Show(r,false);return true;}
  // (the car's Status says how it left: set before this)
  static void Out(Sprint r,Racer c){r.Cars.Remove(c);if(r.Run!=null)foreach(RunWing w in r.Run.Wings)w.Cars.Remove(c);r.Gone.Add(c);Leave(c);cooldown[c.Citizen]=clock+180;Settle(r,c);}
  // Out of the run while the police may still be on it: it flees as any suspect does (or goes back to its trip).
  static void Drop(Sprint r,Racer c,string how){c.Status=how;Out(r,c);if(!Pursuits.IsSuspect(c.Car))ResumeJourney(c.Car);}
  // The police after one car of the run (two units each to begin with: more come as the heat goes up). The patrol car
  // that saw the run start leads the chase of the car it saw, and calls it in (Pursuits.Begin, Backup).
  static void Hunt(Sprint r,Racer c){bool ok;RunState run=r.Run;bool lead=run.Spotter!=0&&c.Car==run.SpottedCar;Pursuits.TookEscape(c.Car); /* (an older chase of this car is not this one's escape) */Pursuits.Quiet=true;
   try{if(lead){Pursuits.Spotter=run.Spotter;Pursuits.SpottedCar=c.Car;}ok=Pursuits.BeginStreet(c.Car,r.ChaseHeat,2);}finally{Pursuits.Quiet=false;if(lead){Pursuits.Spotter=0;Pursuits.SpottedCar=0;}}
   if(lead&&(ok||clock-r.Start>10f)){run.Spotter=0;if(!ok)run.SpottedCar=0;} // (its chase could not start: the unit that saw it leads the next tries, for 10 s - after that it has driven on, and the first unit to see the car is said as for any other)
   if(!ok)return;c.Hunted=true;Pursuits.OnRun(c.Car,RunGrace);
   if(r.Chased)return;r.Chased=true;Detected++;Status="Police are after a group of street racers.";StreetNews.Post(StreetNews.Police,r.Cars.Count+" street racers failed to stop "+StreetNews.Place(c.Car)+" and are running. All units, pursue! #pursuit",c.Car);}
  // Each wing's way out laid on before its first car gets to the end of it (by the cars still driving it) - one course
  // a look: laying one holds the simulation up for a moment. Where a wing of two cars or more is laid on, some of them
  // may be given another way (RunRules.Split): that one is laid at the next look (Part), and nobody moves until then.
  static void Further(Sprint r){RunState run=r.Run;bool laid=false;
   foreach(RunWing w in run.Wings)w.Cars.RemoveAll(c=>!r.Cars.Contains(c));run.Wings.RemoveAll(w=>w.Cars.Count==0);
   foreach(RunWing w in run.Wings.ToArray())if(w.Fork!=null&&!laid){laid=true;Part(r,w);} // (a fork waiting for its second way comes first)
   foreach(RunWing w in run.Wings.ToArray()){if(w.Fork!=null||laid)continue;
    float left=float.MaxValue,first=float.MaxValue;foreach(Racer c in w.Cars){if(RaceEngine.CourseOf(c.Car)!=w.Course)continue;left=Math.Min(left,RaceEngine.Left(c.Car));first=Math.Min(first,RaceEngine.OwnS(c.Car));}
    if(left>=RunAhead*Math.Max(1,SimulationManager.instance.FinalSimulationSpeed)||clock<w.MovedAt)continue; /* (a look is half a second of real time: at game speed 3 the cars drive four times as far between two looks) */laid=true;w.MovedAt=clock+2f;RaceCourse old=w.Course;int at=old.At(0,Math.Max(0f,first-500f));PathUnit.Position tail;List<Vector3> went=new List<Vector3>();
    RaceCourse k=CourseBuilder.Getaway(old.C[at],w.Tail,old,at,ChaseSplit&&w.Cars.Count>1?RunFork:RunLay,out tail,null,null,null,went);if(k==null)continue;
    List<Racer> other=ChaseSplit?Parting(w):null;if(other!=null)w.Fork=new RunFork{Old=old,At=at,First=k,FirstTail=tail,Went=went,Other=other};else Move(w,old,k,tail,old.S[at],null);}
   if(run.Wings.Count>0){r.Course=run.Wings[0].Course;r.Tail=run.Wings[0].Tail;r.Goal=r.Course.C[r.Course.Count-1];}
   // nowhere further to go, or off the engine, or wrecked with the crash physics full (the engine still holds it): out
   // of the run - the police stay on it and it flees as any suspect does
   for(int i=r.Cars.Count-1;i>=0;i--){Racer c=r.Cars[i];RunWing w=run.Of(c);if(w!=null&&RaceEngine.Drives(c.Car)&&RaceEngine.CourseOf(c.Car)==w.Course&&RaceEngine.Left(c.Car)>220f)continue;Drop(r,c,RaceEngine.Drives(c.Car)&&RaceEngine.Health(c.Car)<=0f?RunRules.Wrecked:RunRules.Running);}
   // a wing's first car gets to where its way leaves the others': now they are seen to split up
   foreach(RunWing w in run.Wings){if(w.PartS<0f)continue;bool there=false;foreach(Racer c in w.Cars)if(RaceEngine.CourseOf(c.Car)==w.Course&&RaceEngine.OwnS(c.Car)>=w.PartS)there=true;if(!there)continue;
    w.PartS=-1f;List<string> names=new List<string>();foreach(Racer c in w.Cars){names.Add(c.Name);Popups.Add(c.Car,"SPLIT UP",1);}RaceNews.Add(w.Cars[0].Car,0,NewsKind.Chase,0f,RunRules.SplitLine(names));ActionCamera.Request(w.Cars[0].Car,"Police chase: they split up",3);}}
  // Who of a wing takes another way where it is laid on (null: nobody - they stay together).
  static List<Racer> Parting(RunWing w){if(w.Cars.Count<2)return null;int[] crews=new int[w.Cars.Count];for(int i=0;i<crews.Length;i++){Profile p=League.ProfileOf(w.Cars[i].Car);crews[i]=p!=null?p.Crew:0;}
   bool[] other=RunRules.Split(crews,SimulationManager.instance.m_randomizer.Int32(10000u)/10000f);List<Racer> list=new List<Racer>();for(int i=0;i<other.Length;i++)if(other[i])list.Add(w.Cars[i]);return list.Count>0?list:null;}
  // A wing moved over to its longer way (only: just these cars and the units after them; null: everyone on the old one).
  static void Move(RunWing w,RaceCourse old,RaceCourse k,PathUnit.Position tail,float cut,HashSet<ushort> only){int moved=RaceEngine.Reroute(old,k,cut,only);w.Course=k;w.Tail=tail;Debug.Log("[StreetRacing] Chase run: a way out laid on to "+(int)k.FinishAt+" m, "+moved+" cars moved over");}
  // The fork: a second way out from the end of the wing's old course - the first way's new roads counted three times
  // their length and its junctions not made for - for the cars picked to part. Only when it really parts from the first
  // (RunRules.Parted) do they get it, as a wing of their own, their units moving over with them; else they all take the
  // first way, as one wing.
  static void Part(Sprint r,RunWing w){RunState run=r.Run;RunFork f=w.Fork;w.Fork=null;RaceCourse old=f.Old,k=f.First;float cut=old.S[f.At];if(w.Course!=old)return;
   List<Racer> a=new List<Racer>(),b=new List<Racer>();foreach(Racer c in w.Cars)(f.Other.Contains(c)?b:a).Add(c);
   RaceCourse k2=null;PathUnit.Position tail2=default(PathUnit.Position);float partS=-1f;
   if(a.Count>0&&b.Count>0){Dictionary<ushort,float> roads=new Dictionary<ushort,float>();for(int i=k.Fresh;i<k.Count;i++)if(k.Seg[i]!=0&&k.Seg[i]!=w.Tail.m_segment)roads[k.Seg[i]]=RunRules.ForkPenalty;
    k2=CourseBuilder.Getaway(old.C[f.At],w.Tail,old,f.At,RunFork,out tail2,null,roads,f.Went,null);if(k2!=null&&!Parts(k,k2,roads,w.Tail.m_segment,out partS))k2=null;}
   if(k2==null){Move(w,old,k,f.FirstTail,cut,null);return;}
   // the parting cars and their units first, then everyone else still on the old course (as when nobody parts)
   HashSet<ushort> ib=new HashSet<ushort>();foreach(Racer c in b)ib.Add(c.Car);
   RunWing w2=new RunWing{Course=k2,Tail=tail2,MovedAt=clock+2f,PartS=partS};foreach(Racer c in b){w.Cars.Remove(c);w2.Cars.Add(c);}run.Wings.Add(w2);run.Parted++;
   int mb=RaceEngine.Reroute(old,k2,cut,ib),ma=RaceEngine.Reroute(old,k,cut,null);w.Course=k;w.Tail=f.FirstTail;
   foreach(Racer c in b)if(RaceEngine.CourseOf(c.Car)==k){w2.Cars.Remove(c);w.Cars.Add(c);} // (one that could not be put on the other way went with the rest)
   if(w2.Cars.Count==0){run.Wings.Remove(w2);run.Parted--;return;}
   Debug.Log("[StreetRacing] Chase run: the way out forks "+(int)(partS-k2.S[Math.Min(k2.Fresh,k2.Count-1)])+" m past the old end - "+a.Count+" cars one way ("+(int)k.FinishAt+" m, "+ma+" moved over), "+b.Count+" the other ("+(int)k2.FinishAt+" m, "+mb+" moved over)");}
  // Whether the second way really parts from the first (roadsA: the first way's new roads): partS is where on the second
  // way its first road of its own begins.
  static bool Parts(RaceCourse a,RaceCourse b,Dictionary<ushort,float> roadsA,ushort tailRoad,out float partS){partS=-1f;float shared=0f;int enda=a.At(0,a.FinishAt),endb=b.At(0,b.FinishAt);
   for(int i=b.Fresh;i<endb;i++){ushort sg=b.Seg[i];if(sg==0||sg==tailRoad)continue;if(roadsA.ContainsKey(sg))shared+=b.S[i+1]-b.S[i];else if(partS<0f)partS=b.S[i];}
   Vector3 apart=a.C[enda]-b.C[endb];apart.y=0f;return partS>=0f&&RunRules.Parted(shared,a.FinishAt-a.S[Math.Min(a.Fresh,enda)],b.FinishAt-b.S[Math.Min(b.Fresh,endb)],apart.magnitude);}
  // The ways out of a run now (one for each wing), for whoever draws or lists them (simulation thread).
  internal static List<RaceCourse> RunWays(){List<RaceCourse> ways=new List<RaceCourse>();foreach(Sprint r in races)if(r.Format==HeatFormat.Chase&&r.Run!=null)foreach(RunWing w in r.Run.Wings)ways.Add(w.Course);return ways;}
  // Why a car vanished from a run.
  static string Vanished(Racer c){ref Citizen z=ref CitizenManager.instance.m_citizens.m_buffer[c.Citizen];return z.Arrested?RunRules.Busted:Pursuits.OnFoot(c.Citizen)?RunRules.OnFoot:RunRules.Gone;}
  static string Tally(Sprint r){List<string> ends=new List<string>();foreach(Racer c in r.Gone)ends.Add(c.Status);return RunRules.Tally(ends);}
  static void RunOver(Sprint r){if(!clearing)foreach(Racer c in r.Gone)Settle(r,c); // (the last ones out, when Tick took them and no look followed)
   foreach(Racer c in r.Gone){if(c.Status==RunRules.Away)RunAway++;else if(c.Status==RunRules.Busted)RunCaught++;else if(c.Status==RunRules.Wrecked)RunWrecked++;}
   if(clearing){ChaseStatus="Police chase run stopped.";RunView=null;return;} // (every race stopped from the panel, or the city closing: no card)
   string t=Tally(r).Trim();ChaseStatus="Last police chase run: "+r.StartCount+" cars, "+(clock-r.Start).ToString("0")+" s - "+(t.Length>0?t:"over.");Status=ChaseStatus;RaceNews.Add(0,0,NewsKind.Chase,0f,"Police chase over: "+(t.Length>0?t:r.StartCount+" cars."));Debug.Log("[StreetRacing] "+ChaseStatus);
   if(r.Run!=null){Show(r,true);Card(r);}else RunView=null;}
  // A city closed (Pursuits.ResetCity): the next one starts its own count.
  internal static void RunsReset(){ChaseStatus="No police chase run yet.";ChaseRuns=0;RunAway=0;RunCaught=0;RunWrecked=0;nextRun=45f;runLooks=0;copCursor=1;RunView=null;runFollowed=0;showBad=false;}

  // ---- v17: the run's stakes and its story ----
  // A car is out of the run, however it went (once for each): how long it lasted, what that was worth (RunRules.Rep,
  // Cash - the league keeps it there and then: what the ticker says is what the driver has), and what is said of it.
  // (What a run pays, says and shows must never stop the run itself or the police: an error in it is logged and that
  // part left out - Settle for that car, the ticker and the view from then on.)
  static void Settle(Sprint r,Racer c){RunState run=r.Run;if(run==null)return;RunMark m=run.Mark(c);if(m.Settled)return;m.Settled=true;
   try{Settled(r,run,c,m);}catch(Exception ex){Debug.LogError("[StreetRacing] Chase run, car "+c.Car+" out: "+ex);}}
  static void Settled(Sprint r,RunState run,Racer c,RunMark m){
   c.Time=Math.Max(0f,clock-r.Start);m.At=new Vector2(c.Last.x,c.Last.z);m.Last=c==run.Sole&&r.StartCount>1;int heat=m.Chased?m.Look.Heat:0,down=m.Chased?m.Look.UnitsLost:0;
   m.Rep=RunRules.Rep(c.Status,c.Time,heat,down,m.Last);m.Cash=RunRules.Cash(c.Status,c.Time,heat,down,m.Last);m.Took=RaceEngine.DamageLine(c.Car); /* (the engine keeps a car's line after letting it go, until the game releases the vehicle) */
   League.RunOut(c.Car,c.Key,c.Status==RunRules.Wrecked,c.Status==RunRules.Busted?0:m.Rep /* (a bust: taken already) */,m.Cash,Math.Max(c.Top,c.Trap));
   if(c.Status==RunRules.Away){Popups.Add(c.Car,"GOT AWAY!  +"+m.Rep+" REP",1);RaceNews.Add(c.Car,0,NewsKind.Chase,0f,RunRules.AwayLine(c.Name,c.Time,heat,m.Rep,m.Cash)+(m.Took.Length>0?" - the car: "+m.Took:""));}
   else if(c.Status==RunRules.Slipped)RaceNews.Add(c.Car,0,NewsKind.Chase,0f,c.Name+" slipped away - no unit ever laid eyes on the car");
   else if(c.Status==RunRules.Busted){Popups.Add(c.Car,"BUSTED",3);if(!League.Fines)RaceNews.Add(c.Car,0,NewsKind.Chase,0f,c.Name+" is busted after "+RunRules.Mins(c.Time));} // (with fines on, the league's own line says it, with the fine)
   else if(c.Status==RunRules.OnFoot)RaceNews.Add(c.Car,0,NewsKind.Chase,0f,c.Name+" bails out and runs for it on foot!");}
  // Every half second: the police's view of each hunted car against the look before - a step of heat, an air unit, a
  // roadblock ahead, the first unit to see it, out of their sight (for 3 s) and seen again - over the car and on the
  // ticker (RunRules.Say keeps the ticker from filling).
  static bool showBad;
  static void Beats(Sprint r){if(showBad)return;try{Looks(r);}catch(Exception ex){showBad=true;Debug.LogError("[StreetRacing] Chase run ticker: "+ex);}}
  static void Looks(Sprint r){RunState run=r.Run;foreach(Racer c in r.Cars){SuspectView now;if(!c.Hunted||!Pursuits.Look(c.Car,out now))continue;RunMark m=run.Mark(c);SuspectView was=m.Look;m.Look=now;if(!m.Chased){m.Chased=true;continue;} // (its first look: nothing to set it against)
    if(now.Heat>was.Heat)Beat(r,c,"HEAT "+now.Heat,3,RunRules.HeatLine(c.Name,now.Heat),true);
    if(now.Air&&!was.Air)Beat(r,c,"AIR UNIT",3,"Air unit up over "+c.Name+On(c.Car),true);
    if(now.Block&&!was.Block)Beat(r,c,"ROADBLOCK AHEAD",3,"Roadblock up ahead of "+c.Name+On(c.Car),false);
    if(now.Met&&!was.Met){if(c.Car!=run.SpottedCar)Beat(r,c,"SPOTTED",3,"A unit has eyes on "+c.Name+On(c.Car),false);} // (not the car the run began with a patrol car seeing: that was said)
    else if(now.Seen&&m.SaidLost){m.SaidLost=false;Beat(r,c,"SPOTTED",3,c.Name+" is spotted again"+On(c.Car)+"!",false);}
    else if(!now.Seen&&!m.SaidLost&&now.Met&&now.Searching>=RunRules.LostAfter){m.SaidLost=true;Beat(r,c,"LOST THEM?",4,c.Name+" is out of sight"+On(c.Car)+"...",false);}}}
  static void Beat(Sprint r,Racer c,string pop,byte kind,string line,bool always){RunState run=r.Run;RunMark m=run.Mark(c);Popups.Add(c.Car,pop,kind);if(!RunRules.Say(clock,m.SaidAt,run.SaidAt,always))return;m.SaidAt=run.SaidAt=clock;RaceNews.Add(c.Car,0,NewsKind.Chase,0f,line);}
  // A unit's PIT or shove landed on a car of the run (Pursuits.EngineHit, from the engine's contacts).
  internal static void RunHit(ushort car,int kind){if(showBad)return;
   try{foreach(Sprint r in races)if(r.Format==HeatFormat.Chase&&r.Run!=null)foreach(Racer c in r.Cars)if(c.Car==car){Beat(r,c,kind==1?"PIT!":"SHOVED",3,kind==1?"PIT! A unit spins "+c.Name+" round":"A unit shoves "+c.Name+" off the line",false);return;}}
   catch(Exception ex){showBad=true;Debug.LogError("[StreetRacing] Chase run ticker: "+ex);}}
  // " on Main Street": the road a car is on (StreetNews.Road: under an engine car, the road of its course).
  static string On(ushort car){string road=StreetNews.Road(car);return road.Length>0?" on "+road:"";}
  // The run for the screen (RunView): its cars still running, the one that has run furthest first, with the police's
  // view of each at the last look; the ones out, with what they left with; each wing's way out from above.
  static void Show(Sprint r,bool over){if(showBad){RunView=null;return;}try{RunView=Shown(r,over);}catch(Exception ex){showBad=true;RunView=null;Debug.LogError("[StreetRacing] Chase run view: "+ex);}}
  static RunView Shown(Sprint r,bool over){RunState run=r.Run;RunView v=new RunView{Seconds=clock-r.Start,Started=r.StartCount,Over=over};
   List<float> metres=new List<float>();foreach(Racer c in r.Cars)metres.Add(c.Distance);int[] order=RunRules.Order(metres);v.Cars=new RunCar[order.Length];
   for(int i=0;i<order.Length;i++){Racer c=r.Cars[order[i]];RunMark m=run.Mark(c);SuspectView k=m.Look;RunWing w=run.Of(c);
    v.Cars[i]=new RunCar{Car=c.Car,Name=c.Name,Hunted=c.Hunted&&m.Chased,Seen=k.Seen&&k.Met,Inbound=k.Inbound,Heat=k.Heat,Units=k.Units,UnitsLost=k.UnitsLost,Searching=k.Searching,Evade=k.EvadeTime,Metres=c.Distance,Seconds=v.Seconds,Wing=w!=null?Math.Max(0,run.Wings.IndexOf(w)):0,At=new Vector2(c.Last.x,c.Last.z)};}
   v.Out=new RunCar[r.Gone.Count];for(int i=0;i<v.Out.Length;i++){Racer c=r.Gone[i];RunMark m=run.Mark(c);if(c.Status==RunRules.Away)v.Away++;else if(c.Status==RunRules.Busted)v.Busted++;else if(c.Status==RunRules.Wrecked)v.Wrecked++;
    v.Out[i]=new RunCar{Car=c.Car,Name=c.Name,Status=c.Status,Heat=m.Chased?m.Look.Heat:0,UnitsLost=m.Chased?m.Look.UnitsLost:0,Metres=c.Distance,Seconds=Math.Max(0f,c.Time),Rep=m.Rep,Cash=m.Cash,Took=m.Took,At=m.Settled?m.At:new Vector2(c.Last.x,c.Last.z)};}
   v.Ways=new Vector2[run.Wings.Count][];for(int i=0;i<v.Ways.Length;i++)v.Ways[i]=WayLine(run.Wings[i]);return v;}
  // A wing's way out from above, to its finish line (120 points or so; made again only when the way is laid on).
  static Vector2[] WayLine(RunWing w){RaceCourse k=w.Course;if(w.Lined==k&&w.Line!=null)return w.Line;w.Lined=k;int end=k.At(0,k.FinishAt)+1,step=Math.Max(1,end/120);List<Vector2> pts=new List<Vector2>();
   for(int i=0;i<end&&i<k.Count;i+=step)pts.Add(new Vector2(k.C[i].x,k.C[i].z));return w.Line=pts.ToArray();}
  // The run's card (RaceShow), once the police were after any of them: every car with how it ended, how long it ran,
  // the heat on it, its top speed and what it earned. Through League.RunFinish - not a race's Finish.
  static void Card(Sprint r){if(!r.Chased||r.Gone.Count==0)return;
   try{RaceResult res=new RaceResult{Name="Police chase run",Format=FormatName(HeatFormat.Chase),Laps=1,Run=true,Seconds=clock-r.Start};
    foreach(Racer c in r.Gone){RunMark m=r.Run.Mark(c);res.Entries.Add(new ResultEntry{Car=c.Car,Key=c.Key,Name=c.Name,Model=Model(c.Prefab),Status=c.Status,Time=Math.Max(0f,c.Time),Top=c.Top,Trap=c.Trap,Hit=c.Hit,Hp=c.Hp,Air=c.Air,Drift=c.Drift,PI=c.PI,Persona=c.Persona,
      Heat=m.Chased?m.Look.Heat:0,UnitsLost=m.Chased?m.Look.UnitsLost:0,Rep=m.Rep,Cash=m.Cash,Last=m.Last});}
    League.RunFinish(res);}
   catch(Exception ex){Debug.LogError("[StreetRacing] Chase run card: "+ex);}}
  // Panel, "Follow the chase": the camera on the run's first car, at each press the next one.
  static ushort runFollowed;
  public static void FollowRun(){foreach(Sprint r in races){if(r.Format!=HeatFormat.Chase||r.Cars.Count==0)continue;int at=-1;for(int i=0;i<r.Cars.Count;i++)if(r.Cars[i].Car==runFollowed)at=i;
     Racer c=r.Cars[(at+1)%r.Cars.Count];runFollowed=c.Car;ActionCamera.Request(c.Car,"Police chase: "+c.Name,9,true);return;}
   ActionCamera.Status="No police chase run to follow right now.";}

  // A junction to make for: `near` to `far` metres off, no more than so far off the way it is heading (cosine), not
  // close to one it has just been to, and with a way out of it again by car (RunRules.WayOut: footpaths, and roads that
  // only lead in, are no way out). One at random of those that will do.
  internal static bool JunctionAhead(Vector3 p,Vector3 head,float near,float far,float minDot,List<Vector3> been,out Vector3 to){to=Vector3.zero;NetManager nm=NetManager.instance;head.y=0f;head.Normalize();List<ushort> found=new List<ushort>();
   int x0=Mathf.Clamp((int)((p.x-far)/64f+135f),0,269),x1=Mathf.Clamp((int)((p.x+far)/64f+135f),0,269),z0=Mathf.Clamp((int)((p.z-far)/64f+135f),0,269),z1=Mathf.Clamp((int)((p.z+far)/64f+135f),0,269);
   for(int z=z0;z<=z1;z++)for(int x=x0;x<=x1;x++){ushort id=nm.m_nodeGrid[z*270+x];int guard=0;while(id!=0&&guard++<32768){ushort cur=id;ref NetNode n=ref nm.m_nodes.m_buffer[cur];id=n.m_nextGridNode;
     if((n.m_flags&(NetNode.Flags.Created|NetNode.Flags.Deleted|NetNode.Flags.Junction))!=(NetNode.Flags.Created|NetNode.Flags.Junction)||n.Info==null||n.Info.m_class==null||n.Info.m_class.m_service!=ItemClass.Service.Road)continue;
     Vector3 d=n.m_position-p;d.y=0f;float m=d.magnitude;if(m<near||m>far||Vector3.Dot(d,head)<m*minDot)continue;
     bool again=false;foreach(Vector3 b in been)if((b-n.m_position).sqrMagnitude<250f*250f){again=true;break;}if(!again)found.Add(cur);}}
   // (the roads at a junction are only looked at for the ones drawn)
   while(found.Count>0){int pick=SimulationManager.instance.m_randomizer.Int32((uint)found.Count);ushort cur=found[pick];found[pick]=found[found.Count-1];found.RemoveAt(found.Count-1);ref NetNode n=ref nm.m_nodes.m_buffer[cur];int exits=0,both=0;
    for(int i=0;i<8;i++){ushort sg=n.GetSegment(i);if(sg==0)continue;int lf,lb;byte w=RoutePlanner.Ways(sg,out lf,out lb);if((w&(1<<(nm.m_segments.m_buffer[sg].m_startNode==cur?0:1)))==0)continue;exits++;if(w==3)both++;}
    if(RunRules.WayOut(exits,both)){to=n.m_position;return true;}}
   return false;}
 }
 public sealed partial class RaceCourse {
  // v17: the first point that is not carried over from an older course (a chase run's way out laid on: its new road
  // begins here; 0 for a course laid from scratch).
  public int Fresh;
  // v17: the road under point `at` - on a junction's curve or the run-off (no road of their own), the nearest point
  // with one, looking ahead first, 40 points either way (0: none).
  public ushort SegNear(int at){if(Seg==null||Seg.Length==0)return 0;at=Mathf.Clamp(at,0,Seg.Length-1);for(int d=0;d<=40;d++){if(at+d<Seg.Length&&Seg[at+d]!=0)return Seg[at+d];if(at-d>=0&&Seg[at-d]!=0)return Seg[at-d];}return 0;}
  // While building: an older course's points from index `at` to its finish line put on this one - the same road, each
  // point as it was laid: its width, surface and side, and whether traffic runs both ways there (twoWay, by the road
  // under it; a junction's points as the road before it, the first ones as the road after), so the line keeps to its
  // own side on the stretch carried over as it did before. Returns the last index put on (-1: none).
  public int Carry(RaceCourse old,int at,Func<ushort,bool> twoWay){int last=-1;bool two=false;ushort was=0;at=Math.Max(0,at);
   if(old.Seg!=null&&twoWay!=null)for(int i=at;i<old.Count&&old.S[i]<=old.FinishAt+.01f;i++)if(old.Seg[i]!=0){was=old.Seg[i];two=twoWay(was);break;}
   for(int i=at;i<old.Count&&old.S[i]<=old.FinishAt+.01f;i++){ushort sg=old.Seg!=null?old.Seg[i]:(ushort)0;if(sg!=0&&sg!=was){was=sg;two=twoWay!=null&&twoWay(sg);}
    Add(old.C[i]+old.R[i]*old.O[i],old.C[i],old.Pave[i],old.Hi[i]+CarHalf,old.Tunnel[i],old.Raised[i],two,sg,old.Deck!=null&&old.Deck[i],old.Dirt!=null&&old.Dirt[i],old.Side!=null?old.Side[i]:SideUnknown,old.SegDir!=null?old.SegDir[i]:(sbyte)0);last=i;
    float[] pa;if(sg!=0&&old.Paint!=null&&old.Paint.TryGetValue(sg,out pa)){if(Paint==null){Paint=new Dictionary<ushort,float[]>();Rails=new Dictionary<ushort,float[]>();}if(!Paint.ContainsKey(sg)){Paint[sg]=pa;float[] ra;Rails[sg]=old.Rails!=null&&old.Rails.TryGetValue(sg,out ra)?ra:new float[0];}}}
   return last;}
  // While building: whether a car at p facing fw is on the strip laid so far, within its first `within` metres - inside
  // its width, at its level, facing along it. (A chase run looks at its cars on the first stretch before the rest is laid
  // and the line worked out; a little wider than RaceEngine.Fits, which has the last word on the finished course.)
  public bool OnLaid(Vector3 p,Vector3 fw,float within){int best=-1;float bd=float.MaxValue,run=0f;
   for(int i=0;i<bc.Count;i++){if(i>0)run+=Flat(bc[i]-bc[i-1]);if(run>within)break;float d=Flat3(bc[i]-p).sqrMagnitude;if(d<bd){bd=d;best=i;}}
   if(best<0||bc.Count<2)return false;Vector3 dir=Flat3(bc[Math.Min(bc.Count-1,best+1)]-bc[Math.Max(0,best-1)]),off=Flat3(p-bc[best]);fw.y=0f;if(dir.sqrMagnitude<1e-4f||fw.sqrMagnitude<1e-4f)return false;dir.Normalize();
   return Math.Abs(Vector3.Dot(off,new Vector3(dir.z,0f,-dir.x)))<bhalf[best]+Kerb&&Math.Abs(p.y-bc[best].y)<3.5f&&Vector3.Dot(fw.normalized,dir)>.5f;}
 }
 sealed partial class CourseBuilder {
  // A way out through the city: from a lane (or carrying on an older one: its points from index `at`, `lane` where it
  // ended) by the shortest roads to one random junction after another, straight ahead first, until `metres` are laid.
  // Where there is no junction to make for (a long road, a highway) it looks further off, then simply follows the road
  // it is on. early: asked once the first stretch is laid (a new way out only) - false: nothing more is laid, no course.
  // No speed camera on it, nothing learned about it, and its line worked out in fewer passes than a race's (it is laid
  // while the cars drive: a long stall of the simulation shows as a stutter).
  // v17, for a second way out from the same place: shun - roads to keep off where others serve (each counted that many
  // times its length); avoid - junctions not to make for (nor any within 250 m of them); went - the junctions this way
  // made for are added to it.
  internal static RaceCourse Getaway(Vector3 from,PathUnit.Position lane,RaceCourse old,int at,float metres,out PathUnit.Position tail,Func<RaceCourse,bool> early=null,Dictionary<ushort,float> shun=null,List<Vector3> avoid=null,List<Vector3> went=null){
   CourseBuilder b=new CourseBuilder(from,lane,new List<Vector3>(),false,1,new List<Vector3>(),"Police chase"){Quiet=true,shunRoads=shun};RaceCourse c=b.Course;tail=lane;bool first=true;Vector3 here=from,head=Travel(lane);
   if(old!=null){int last=c.Carry(old,at,TwoWay);if(last<0||c.Points<8)return null;c.Fresh=c.Points;here=old.C[last];head=old.D[last];b.lastPave=old.Pave[last];b.lastDeck=old.Deck!=null&&old.Deck[last];b.lastDirt=old.Dirt!=null&&old.Dirt[last];first=false;}
   float laid=0f;List<Vector3> been=new List<Vector3>{here};if(avoid!=null)been.AddRange(avoid);
   for(int leg=0;leg<9&&laid<metres;leg++){bool ok=false,start=old==null&&leg==0;Vector3 to=here;
    for(int t=0;t<6&&!ok;t++)ok=Street.JunctionAhead(here,head,start?250f:300f,(start?700f:950f)*(t<4?1f:2.6f) /* (the last two looks: 2 km and more) */,t<3?.4f:t<5?-.1f:-1f,been,out to)&&b.Way(ref tail,here,to,ref first,2,ref laid);
    if(!ok)ok=Street.DragPoint(tail.m_segment,here,head,900f,out to)&&b.Way(ref tail,here,to,ref first,1,ref laid); // no junction: 900 m on along the road it is on
    if(!ok)break;here=to;been.Add(to);if(went!=null)went.Add(to);Vector3 h=Travel(tail);if(h.sqrMagnitude>.01f)head=h;
    if(start&&early!=null&&!early(c))return null;}
   if(laid<500f||c.Points<8)return null;
   c.Terrain=(x,z)=>TerrainManager.instance.SampleDetailHeightSmooth(new Vector3(x,0f,z));c.Wear=SegWear;c.LeftHand=SimulationManager.instance.m_metaData!=null&&SimulationManager.instance.m_metaData.m_invertTraffic==SimulationMetaData.MetaBool.True;
   c.NoMemory=true;c.TrapS=float.MaxValue;c.LinePasses=120;c.Name="Police chase";c.Finish(false,1);return c.Ready?c:null;}
  // One leg of a way out laid on: the shortest roads from the lane it ended in to `to` - at least `least` roads, not a
  // long way round (the search gives up past that too; with roads to shun it may count half as much again before it
  // does), not more than 3.6 km in one go.
  Dictionary<ushort,float> shunRoads;
  bool Way(ref PathUnit.Position tail,Vector3 here,Vector3 to,ref bool first,int least,ref float laid){List<PathUnit.Position> lanes;float length,most=Math.Min(Flat(to-here)*2.2f+250f,3600f);int roads;PathUnit.Position last;
   if(!RoutePlanner.Plan(tail,default(PathUnit.Position),to,out lanes,out length,out roads,false,shunRoads,(shunRoads!=null?most*1.5f:most)+150f)||lanes.Count<least||length>most||!Lay(lanes,first,to,out last))return false;
   first=false;laid+=length;tail=last;return true;}
  static bool TwoWay(ushort seg){int lf,lb;return RoutePlanner.Ways(seg,out lf,out lb)==3;}
 }
 public static partial class RaceEngine {
  // A car in traffic that is on this course's first stretch, facing along it.
  internal static bool Fits(RaceCourse k,Vector3 p,Vector3 fw){int h=Nearest(k,p);float s,lat,frac;k.Project(p,ref h,out s,out lat,out frac);fw.y=0f;return s<240f&&Math.Abs(p.y-k.C[h].y)<3f&&Math.Abs(lat)<k.WallAt(h,frac)-.6f&&Vector3.Dot(fw.normalized,k.D[h])>.6f;}
  // Everyone on `old` moved over to a course that carries on further along the same roads (it starts `cut` metres into
  // the old one), as they drive: the car, its damage and its driver stay as they are, only the plan is made again (a
  // unit's with its stop at the end of the course, as when it was taken on). A unit too far back for it is let go (the
  // chase takes it back on by the quickest way); one still on its own way in stays on that, its target's distances changed.
  // only (v17, a run splitting up): just these racers and the units after them - everyone else stays as they are.
  internal static int Reroute(RaceCourse old,RaceCourse nk,float cut,HashSet<ushort> only=null){int n=0;
   foreach(EngineCar e in active.ToArray()){if(e.Wrecked||only!=null&&!only.Contains(e.Police?e.Suspect:e.Id))continue;if(e.Course!=old){if(e.Police&&e.Chased==old){e.Chased=e.Main=nk;e.KShift+=cut;}continue;}
    CarState st=e.State;DriverState d=e.Driver;float want=d.S-cut;int h=nk.At(0,Math.Max(0f,want-30f));float s,lat,frac;nk.Project(st.Pos,ref h,out s,out lat,out frac);
    if(want<0f||Math.Abs(s-want)>60f){if(e.Police)Release(e.Id);continue;} // (a racer: Street.Further lets it go)
    float ds=s-d.S;st.Hint=h;d.S=s;d.Lat=lat;d.ProgressS+=ds;if(d.FinishS>=0f)d.FinishS+=ds;d.Delta=d.DeltaTarget=lat-nk.LineAt(h,frac);d.MemBin=-1;e.LastLapS=-1f;e.JoinS+=ds;e.Course=e.Main=nk;if(e.Police)e.Chased=nk;RaceDriver.Replan(d,e.Setup,nk);if(e.Police)StopAtEnd(d,nk);n++;}
   return n;}
  // v17: a racer of a police chase run - its driver knows it is hunted (RaceMind). Only Street.BeginRun sets it.
  internal static void Hunted(ushort id,bool on){EngineCar e=cars[id];if(e!=null&&!e.Police&&!e.Civil)e.Driver.Hunted=on;}
  // v17: the road an engine car is on, by its course (its own game path is stale while the engine drives it; 0: none).
  internal static ushort SegmentOf(ushort id){EngineCar e=cars[id];return e==null||e.Course==null?(ushort)0:e.Course.SegNear(e.State.Hint);}
  // v17: the racer last in contact with each police unit and when (Touch, by the unit's id; simulation thread): a unit
  // wrecked soon after is that racer's doing (Pursuits.UnitDown). 0: no racer within `within` frames.
  static readonly uint[] copHit=new uint[65536];static readonly ushort[] copHitBy=new ushort[65536];
  static void CopTouch(EngineCar unit,EngineCar by,uint frame){if(by.Civil)return;copHit[unit.Id]=Math.Max(1u,frame);copHitBy[unit.Id]=by.Id;}
  internal static ushort TouchedBy(ushort unit,uint within){return RunRules.DownBy(SimulationManager.instance.m_currentFrameIndex,copHit[unit],within)?copHitBy[unit]:(ushort)0;}
 }
 public static partial class Pursuits {
  // A car of a chase run: its units may still be a long way off, so it can't "escape" before one of them has seen it (up
  // to `grace` seconds; callers keep telling the police where it is until then).
  internal static void OnRun(ushort id,float grace){foreach(Chase c in chases)if(c.Suspect==id){c.Grace=grace;c.Test=false;}}
  internal static bool OnFoot(uint citizen){foreach(Chase c in chases)if(c.Foot!=0&&c.Citizen==citizen)return true;return false;}
  // The run cars the police lost: stayed out of sight long enough (Tick; not a chase called off, nor one that ended with
  // no room for the driver in any unit), and whether any unit had ever seen the car (met; never: it only slipped away).
  // The run asks once for each car (Street.RunStep).
  static readonly Dictionary<ushort,bool> escaped=new Dictionary<ushort,bool>();
  static void Lost(Chase c){if(c.Foot==0&&c.Grace>0f)escaped[c.Suspect]=c.Met;}
  internal static bool TookEscape(ushort id){bool met;return TookEscape(id,out met);}
  internal static bool TookEscape(ushort id,out bool met){if(!escaped.TryGetValue(id,out met))return false;escaped.Remove(id);return true;}
  // Every chase dropped (Clear): a suspect still driving goes back to its own trip - but for one still in a race, which
  // its race sends on when it is over.
  static void DropChases(){List<ushort> free=new List<ushort>();if(Active)foreach(Chase c in chases)if(c.Foot==0&&c.Citizen!=0&&Live(c.Suspect,c.Prefab)&&CitizenManager.instance.m_citizens.m_buffer[c.Citizen].m_vehicle==c.Suspect)free.Add(c.Suspect);
   chases.Clear();escaped.Clear();foreach(ushort id in free){if(Street.IsRacer(id)||RaceEngine.Drives(id))continue;try{Street.ResumeJourney(id);}catch(Exception ex){Debug.LogWarning("[StreetRacing] Chase dropped, car "+id+" back to its trip: "+ex.Message);}}}
  // v17 the last car of a run still running: its heat up a step, and up to three more units on it - the free patrol
  // cars nearest it (the ones the other cars' chases let go) and cars sent out of the stations, at most 8 in all.
  // Returns how many joined just now (-1: nobody is chasing that car); units: on it now.
  internal static int AllOn(ushort id,out int units){units=0;foreach(Chase c in chases)if(c.Suspect==id&&c.Foot==0){int before=c.Cars.Count;c.MinHeat=Math.Min(5,Math.Max(c.Heat,c.MinHeat)+1);
     if(before<8)Recruit(c,Math.Min(8,before+3));c.RecruitAt=Clock+8f;units=c.Cars.Count;Note("Car "+id+" is the last one running: heat "+c.MinHeat+", "+(units-before)+" more unit"+(units-before==1?"":"s")+" sent, "+units+" on it");return units-before;}
   return -1;}
  // v17 a unit wrecked in a chase (Tick). When a racer of a chase run was in contact with it in the 5 s before (the
  // racing engine's contacts: RaceEngine.TouchedBy), that racer put it out: its heat jumps a level (two incidents),
  // "Police car out" over the wreck and a line on the ticker. A unit that wrecked by itself, or in any other chase: nothing more.
  static void UnitDown(ushort unit){ushort by=RaceEngine.TouchedBy(unit,RunRules.DownFrames);if(by==0)return;
   foreach(Chase x in chases)if(x.Suspect==by&&x.Foot==0&&x.Grace>0f){x.Hits+=2;x.UnitsLost++;Note("Unit down: car "+by+" put unit "+unit+" out of the chase - its heat goes up");
     Popups.Add(unit,"Police car out",3);RaceNews.Add(by,0,NewsKind.Chase,0f,League.NameOf(by)+" put a police car out of the chase - the heat is up");ActionCamera.Request(unit,"Police chase: unit down",4);return;}}
 }
 // v17: a police chase run on screen (Unity thread; all of it from Street.RunView and the police's published views).
 public sealed partial class RaceShow {
  bool chaseBad,camBad; // an error in the strip or in the hand-over: that part is left out from then on, the rest goes on
  // The strip over the HUD for the car the camera follows - a car of the run, or one that left it with the police still
  // after it (by the police's own view of it): the time, the heat and the units on it; the escape bar - in sight, units
  // on their way, or how long it has been out of their sight of what it takes to be away; and who is left.
  // (the words are made five times a second)
  string runLine="",runLeft="",runBar="";float runFill,runNext,runK;int runKind,runHeat;ushort runCar;
  void DrawChase(){if(chaseBad)return;
   try{ushort car=ActionCamera.Following;RunView v=Street.RunView;if(v!=null&&v.Over)v=null;if(v!=null&&v.Car(car)==null&&camCar!=0&&v.Car(camCar)!=null)car=camCar; // (a car of the run the player follows by the game's own button)
    if(car==0)return;RunCar rc=v!=null?v.Car(car):null;
    bool hunted=true,seen=false,inbound=false;int heat=0,units=0;float searching=0f,evade=0f;
    if(rc!=null){hunted=rc.Hunted;seen=rc.Seen;inbound=rc.Inbound;heat=rc.Heat;units=rc.Units;searching=rc.Searching;evade=rc.Evade;}
    else{bool found=false;foreach(SuspectView s in Pursuits.SuspectViews)if(s.Id==car&&s.Run&&!s.Foot){found=true;seen=s.Seen&&s.Met;inbound=s.Inbound;heat=s.Heat;units=s.Units;searching=s.Searching;evade=s.EvadeTime;}if(!found)return;}
    float k=Pen.K,now=Time.unscaledTime;if(car!=runCar||k!=runK||now>=runNext){runCar=car;runK=k;runNext=now+.2f;runHeat=hunted?heat:0;runLine=RunRules.HudLine(rc!=null?v.Seconds:-1f,runHeat,units);
     runKind=RunRules.EscapeBar(hunted,seen,inbound,searching,evade,out runBar,out runFill);runLeft=v!=null?RunRules.HudLeft(v.Cars.Length,v.Started,v.Away,v.Busted,v.Wrecked):"";}
    Rect hud=HudRect(car);float w=hud.width,h=(runLeft.Length>0?68f:50f)*k,x=hud.x,y=(RaceEngine.Drives(car)||car==PlayerDrive.Car?hud.y-5f*k:hud.yMax)-h;Rect r=new Rect(x,y,w,h);Color c=EscapeColour(runKind,runFill); // on top of the HUD (DrawHud, or the player's dash)
    Pen.Keep(3,r);Pen.Panel(r,c);Ui.Icon(new Rect(x+15f*k,y+6f*k,18f*k,20f*k),Ic.Siren,c);Pen.Text(new Rect(x+40f*k,y+6f*k,w-140f*k,20f*k),runLine,14f,Color.white);
    for(int i=0;i<5;i++)Ui.Fill(new Rect(r.xMax-(92f-i*16f)*k,y+12f*k,12f*k,8f*k),4f*k,i<runHeat?Ui.Bad:new Color(1f,1f,1f,.14f)); // how hot it is, of five
    Pen.Text(new Rect(x+15f*k,y+27f*k,160f*k,18f*k),runBar,12f,c);Pen.Bar(new Rect(x+180f*k,y+32f*k,w-194f*k,8f*k),runFill,c);Pen.Text(new Rect(x+15f*k,y+46f*k,w-30f*k,18f*k),runLeft,12f,Ui.Dim);}
   catch(Exception ex){chaseBad=true;Debug.LogError("[StreetRacing] Chase HUD: "+ex);}}
  // Red in sight, amber while the units are on their way, amber to green as the police lose it, grey before any unit is
  // sent.
  internal static Color EscapeColour(int kind,float fill){return kind==1?Ui.Bad:kind==2?Ui.Warn:kind==0?new Color(.6f,.63f,.69f):fill<.5f?Ui.Warn:fill<.8f?new Color(.75f,.85f,.3f):Ui.Good;}
  // [ and ] for a run: the camera to the car ahead of (-1) or behind (+1) the followed one by how far they have run,
  // round and round; the one furthest on when it follows none of them (and no race is on: a race's places come first).
  static bool RunCycle(int dir){RunView v=Street.RunView;if(v==null||v.Over||v.Cars.Length==0)return false;ushort car=ActionCamera.Following;int at=-1;for(int i=0;i<v.Cars.Length;i++)if(v.Cars[i].Car==car)at=i;
   if(at<0&&Street.Standings.Length>0)return false;RunCar to=v.Cars[RunRules.Step(at,dir,v.Cars.Length)];if(to.Car!=car)ActionCamera.Request(to.Car,"Camera: "+to.Name,9,true);return true;}
  // The TV director: something of the run just happened (a step of heat, a PIT, a roadblock, out of sight, spotted) -
  // cut to that car while it is still in the run.
  ushort RunNews(double now,ref string why){for(int i=feed.Count-1;i>=0;i--){NewsItem n=feed[i];if(n.Kind!=NewsKind.Chase||now-n.At>3.0||n.Car==0||!Racing(n.Car))continue;why=RaceNews.Line(n);return n.Car;}return 0;}
  // The TV director with nothing just happened and no race to show: the run's car the police have in sight with the
  // most heat on it, else the one that has run furthest.
  static ushort RunPick(ref string why){RunView v=Street.RunView;if(v==null||v.Over||v.Cars.Length==0)return 0;RunCar best=null;foreach(RunCar c in v.Cars)if(c.Hunted&&c.Seen&&(best==null||c.Heat>best.Heat))best=c;
   why=best!=null?"the police on "+best.Name:"the chase";return (best??v.Cars[0]).Car;}
  // The camera handed on (RunRules.HandOver): the game's camera was on a car of the run and that car is out - busted,
  // wrecked, away. It stays on it for 3 s (the arrest, the wreck), then goes to the nearest car still running. Not when
  // the player has the camera on something else by then, or has let it go.
  ushort watched,camCar;float cutAt;Vector2 watchedAt;
  void RunCamera(){if(camBad)return;
   try{RunView v=Street.RunView;CameraController cam=v!=null&&!v.Over?ToolsModifierControl.cameraController:null;if(cam==null){watched=camCar=0;cutAt=0f;return;}
    InstanceID tg=cam.GetTarget();ushort on=camCar=tg.Vehicle;bool other=on==0&&!tg.IsEmpty /* (on a building or a person: not "on nothing") */,there=false;if(Director){watched=0;cutAt=0f;return;} // (the TV director cuts by itself)
    if(watched!=0){Vehicle.Flags fl=VehicleManager.instance.m_vehicles.m_buffer[watched].m_flags;there=(fl&(Vehicle.Flags.Created|Vehicle.Flags.Spawned))==(Vehicle.Flags.Created|Vehicle.Flags.Spawned);}
    if(cutAt<=0f){if(on!=0&&v.Car(on)!=null){watched=on==ActionCamera.Following?on:(ushort)0;return;} // on a car of the run the mod's camera was sent to: the one to hand on from (a follow by the game's own button is the player's - left alone)
     RunCar gone=watched!=0?v.Gone(watched):null;if(gone==null&&on==0&&!other&&!there&&v.Car(watched)!=null)return; /* (gone from the map before the run's view says so: wait for the next view) */if(other||gone==null||!RunRules.HandOver(watched,on,there)){watched=0;return;}
     watchedAt=gone.At;cutAt=Time.realtimeSinceStartup+RunRules.Linger;return;}
    if(other||!RunRules.HandOver(watched,on,there)){watched=0;cutAt=0f;return;}if(Time.realtimeSinceStartup<cutAt)return;cutAt=0f;
    if(there){Vector3 p=VehicleManager.instance.m_vehicles.m_buffer[watched].GetLastFramePosition();watchedAt=new Vector2(p.x,p.z);}
    Vector2[] at=new Vector2[v.Cars.Length];for(int i=0;i<at.Length;i++)at[i]=v.Cars[i].At;int next=RunRules.NextCar(watchedAt,at);if(next<0){watched=0;return;}
    RunCar to=v.Cars[next];watched=to.Car;ActionCamera.Request(to.Car,"Police chase: on to "+to.Name,9,true);}
   catch(Exception ex){camBad=true;Debug.LogError("[StreetRacing] Chase camera: "+ex);}}
  // A run's card: every car with how it ended, how long it ran, the heat on it, its top speed and what it earned.
  void RunResults(RaceResult r,float w){GUILayout.Label(r.Name+"  \u00b7  "+r.Entries.Count+" cars  \u00b7  "+RunRules.Mins(r.Seconds),Ui.Bold);
   scroll=Ui.BeginScroll(scroll);w=Cells(w);
   GUILayout.BeginHorizontal();GUILayout.Space(Ui.Px(12));Head("Driver",.32f,w);Head("Ended",.2f,w);Head("Ran for",.11f,w);Head("Heat",.08f,w);Head("km/h",.09f,w);Head("REP",.08f,w);Head("Cash",.12f,w);GUILayout.EndHorizontal();
   foreach(ResultEntry e in r.Entries){GUILayout.BeginHorizontal(Ui.Chip);
    GUILayout.BeginVertical(GUILayout.Width(w*.32f));GUILayout.Label(e.Name,Ui.Bold);GUILayout.Label(e.Model+(e.PI>0?"  \u00b7  "+CarSetup.ClassLetter(e.PI)+" "+e.PI:"")+(e.Persona!=Persona.Racer?"  \u00b7  "+RaceDriver.Name(e.Persona):"")+(e.Last?"  \u00b7  the last one running":"")+(e.UnitsLost>0?"  \u00b7  put "+e.UnitsLost+(e.UnitsLost==1?" police car":" police cars")+" out":"")+(e.Hit>=6f?"  \u00b7  hardest hit "+(e.Hit*3.6f).ToString("0")+" km/h":""),Ui.Small);GUILayout.EndVertical();
    Cell(e.Status,.2f,w,e.Status==RunRules.Away?Ui.Good:e.Status==RunRules.Busted||e.Status==RunRules.Wrecked?Ui.Bad:Ui.Dim);Cell(RunRules.Mins(e.Time),.11f,w,Ui.Text);Cell(e.Heat>0?e.Heat.ToString():"-",.08f,w,Ui.Text);
    Cell((Math.Max(e.Top,e.Trap)*3.6f).ToString("0"),.09f,w,Ui.Text);Cell(e.Rep!=0?(e.Rep>0?"+":"")+e.Rep:"-",.08f,w,e.Rep>0?Ui.Good:e.Rep<0?Ui.Bad:Ui.Dim);Cell(e.Cash>0?RaceNews.Money(e.Cash*100):"-",.12f,w,e.Cash>0?Ui.Good:Ui.Dim);GUILayout.EndHorizontal();}
   if(r.Awards.Count>0){Ui.Section("Awards",Ic.Star);foreach(string a in r.Awards)GUILayout.Label(a,Ui.Body);}
   Ui.EndScroll();}
 }
 public sealed partial class StreetControls {
  // ---- v17: the run on the Live tab. Taken at the layout pass like the rest of the panel (a new RunView comes every
  // half second); an error taking it: no run on the tab from then on, the rest of the panel goes on. ----
  sealed class RunRow {internal string Name="",Pill="",Text="",Side="";internal Color Tint;internal float Hp=-1f,Tank;internal bool Boosting,Out;internal Vector2 At;}
  RunRow[] runRows;string runHead="";Vector2[][] runWays=new Vector2[0][];Vector2[] runCops=new Vector2[0];bool runBad,runNitro;
  void RunSnap(){if(runRows!=null&&Event.current.type!=EventType.Layout)return;List<RunRow> list=new List<RunRow>();List<Vector2> cops=new List<Vector2>();runWays=new Vector2[0][];runHead="";runNitro=RaceDriver.NitroEnabled;
   try{RunView v=runBad?null:Street.RunView;if(v!=null&&!v.Over){
     runHead=RunRules.Mins(v.Seconds)+"  \u00b7  "+RunRules.HudLeft(v.Cars.Length,v.Started,v.Away,v.Busted,v.Wrecked)+(v.Ways.Length>1?"  \u00b7  "+v.Ways.Length+" ways out":"");runWays=v.Ways;
     foreach(RunCar c in v.Cars){string label;float fill;int kind=RunRules.EscapeBar(c.Hunted,c.Seen,c.Inbound,c.Searching,c.Evade,out label,out fill);bool boosting;
      RunRow row=new RunRow{Name=c.Name,Pill=label,Tint=RaceShow.EscapeColour(kind,fill),Hp=RaceEngine.Health(c.Car),Tank=RaceEngine.Nitro(c.Car,out boosting),Side=c.Metres.ToString("0")+" m",At=c.At,
       Text=(c.Hunted?"heat "+c.Heat+"  \u00b7  "+c.Units+(c.Units==1?" police car":" police cars"):"nobody after them yet")+(c.UnitsLost>0?"  \u00b7  put "+c.UnitsLost+" out of the chase":"")+(v.Ways.Length>1?"  \u00b7  way "+(c.Wing+1):"")};row.Boosting=boosting;list.Add(row);}
     foreach(RunCar c in v.Out)list.Add(new RunRow{Out=true,Name=c.Name,Pill=c.Status,Tint=c.Status==RunRules.Away?Ui.Good:c.Status==RunRules.Busted||c.Status==RunRules.Wrecked?Ui.Bad:Ui.Quiet,Side=c.Metres.ToString("0")+" m",At=c.At,
       Text="after "+RunRules.Mins(c.Seconds)+(c.Heat>0?"  \u00b7  heat "+c.Heat:"")+(c.Rep!=0?"  \u00b7  "+(c.Rep>0?"+":"")+c.Rep+" REP":"")+(c.Cash>0?"  \u00b7  "+RaceNews.Money(c.Cash*100):"")+(c.Took.Length>0?"  \u00b7  "+c.Took:"")});
     VehicleManager vm=VehicleManager.instance;foreach(UnitView u in Pursuits.UnitViews){if(v.Car(u.Suspect)==null)continue;ref Vehicle pv=ref vm.m_vehicles.m_buffer[u.Id];if((pv.m_flags&Vehicle.Flags.Spawned)==0)continue;Vector3 p=pv.GetLastFramePosition();cops.Add(new Vector2(p.x,p.z));}}}
   catch(Exception ex){runBad=true;list.Clear();cops.Clear();runWays=new Vector2[0][];Debug.LogError("[StreetRacing] Chase run on the Live tab: "+ex);}
   runRows=list.ToArray();runCops=cops.ToArray();}
  // The cars still running (the one furthest on first): what the police have on each, its health and nitro, the metres
  // it has run; then the ones out, with how they ended and what they earned; then the map.
  void RunBoard(float w){RunSnap();if(runRows.Length==0)return;Ui.Section("Police chase",Ic.Siren);
   GUILayout.BeginHorizontal();GUILayout.Label(runHead,Ui.Body);GUILayout.FlexibleSpace();if(Ui.Button(Ic.Camera,"Follow the chase",Ui.Ghost,30f,true))SimulationManager.instance.AddAction(Street.FollowRun);GUILayout.EndHorizontal();
   foreach(RunRow st in runRows){GUILayout.BeginHorizontal(Ui.Chip);Ui.Pill(st.Pill,st.Tint);GUILayout.BeginVertical();GUILayout.Label(st.Name,Ui.Bold);GUILayout.Label(st.Text,Ui.Small);
    if(!st.Out&&st.Hp>=0f){GUILayout.BeginHorizontal();Ui.Meter(st.Hp<=0f?"wrecked":"health "+st.Hp.ToString("0"),st.Hp/100f,st.Hp>60f?Ui.Good:st.Hp>30f?Ui.Warn:Ui.Bad,64f);GUILayout.Space(Ui.Px(10));
     if(runNitro){Ui.Meter(st.Boosting?"nitro!":"nitro",st.Tank,st.Boosting?Ui.AccentHot:Ui.Info,44f);GUILayout.Space(Ui.Px(10));}GUILayout.EndHorizontal();}
    GUILayout.EndVertical();GUILayout.FlexibleSpace();GUILayout.Label(st.Side,Ui.Muted,GUILayout.ExpandWidth(false));GUILayout.EndHorizontal();}
   RunMap(w);}
  // The run from above: each way out, the police units after its cars (blue), the cars in the colour of their pill,
  // numbered as they are listed, and the ones out of it small and grey where they left.
  // (the ways are drawn once into a texture: the view's list is a new one every half second, the ways in it are not)
  readonly UiMap runMap=new UiMap();Vector2[][] runDrawn=new Vector2[0][];
  void RunMap(float w){int n=0;foreach(Vector2[] way in runWays)n+=way.Length;if(n<2)return;Rect r=GUILayoutUtility.GetRect(w,Ui.Px(190),GUILayout.ExpandWidth(true),GUILayout.Height(Ui.Px(190)));if(Event.current.type!=EventType.Repaint)return;
   Ui.Fill(r,Ui.Px(8),Ui.Sunk);bool same=runDrawn.Length==runWays.Length;for(int i=0;same&&i<runWays.Length;i++)same=runDrawn[i]==runWays[i];if(!same)runDrawn=runWays;if(!runMap.Set(runDrawn,runDrawn,(int)r.width,(int)r.height,Ui.Px(18)))return;runMap.Draw(r);
   foreach(Vector2 p in runCops)if(runMap.Shows(r,p))runMap.Dot(r,p,Ui.Px(7),Ui.Info);foreach(RunRow c in runRows)if(c.Out&&runMap.Shows(r,c.At))runMap.Dot(r,c.At,Ui.Px(6),Ui.Quiet);
   int place=0;foreach(RunRow c in runRows){if(c.Out)continue;place++;runMap.Dot(r,c.At,Ui.Px(12),c.Tint);Vector2 q=runMap.At(r,c.At,Ui.Px(12));Ui.Write(new Rect(q.x+Ui.Px(9),q.y-Ui.Px(10),Ui.Px(30),Ui.Px(20)),Hud.Num(place),Ui.Small,Ui.Text);}}
 }
}
