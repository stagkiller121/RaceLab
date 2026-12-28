using System;
using System.Collections.Generic;
using ColossalFramework.Math;
using UnityEngine;
namespace CitiesStreetRacing {
 // Racing engine v4 (2026-10-30). During a race the mod drives every racer itself instead of the game's car AI:
 // - Route: one shared course for the whole race (RaceCourse.cs), built while the cars line up; everyone starts on it
 //   facing the same way and drives the same roads (the earlier rounds gave each car its own path from wherever it
 //   stood, and racers set off in different directions).
 // - Car: a rolled setup per racer (weight, suspension, tyres, power, brakes, drivetrain, aids) and the vehicle
 //   dynamics in VehiclePhysics.cs, 32 sub-steps per game step.
 // - Driver: RaceDriver.cs (speed plan from the car's own limits, steering, pedals, traffic).
 // - Contacts: kerb lines (impulse at the corner that hits), other cars as boxes (impulses with spin). Every hit costs
 //   health (v5): smoke, then fire from the engine as it falls (MeetupVisuals), less power; at none the car is wrecked
 //   (crash physics). Traffic a racer hits harder than TrafficCrash crashes too, carried off with the racer's momentum.
 // - Frames are written in the game's units (metres per step), with the body's pitch and roll on its springs drawn
 //   through the model's own lean/nod settings.
 // Rounds 1-3 used half the game's speed scale by mistake (racers at half their top speed, and a velocity the game
 // drew with a surge every step); the units are now the game's own.
 // When a racer finishes (or the race ends) the car goes back to the game's AI and carries on with its trip.
 public static class EngineRules {
  public const float CarHalf=1.1f,CrashSpeed=8f,Restitution=.3f;
  public static float CornerSpeed(float radius,float grip){return Mathf.Sqrt(Math.Max(0f,radius)*Math.Max(0f,grip));}
  // Fastest speed now that can still brake to `target` within `distance`: v^2 = u^2 + 2 a d.
  public static float BrakeSpeed(float target,float distance,float brake){return Mathf.Sqrt(target*target+2f*brake*Math.Max(0f,distance));}
  // Radius of the circle through three points on the ground (a straight is very large).
  public static float Radius(Vector3 a,Vector3 b,Vector3 c){float ab=Flat(b-a),bc=Flat(c-b),ca=Flat(a-c);float cross=Math.Abs((b.x-a.x)*(c.z-a.z)-(b.z-a.z)*(c.x-a.x));return cross<1e-4f?1e5f:ab*bc*ca/(2f*cross);}
  static float Flat(Vector3 v){v.y=0;return v.magnitude;}
  // Signed curvature of the path through three points (1/radius; + = bending right).
  public static float Curvature(Vector3 a,Vector3 b,Vector3 c){float rad=Radius(a,b,c);if(rad>=1e5f)return 0f;return ((b.z-a.z)*(c.x-b.x)-(b.x-a.x)*(c.z-b.z)>0f?1f:-1f)/rad;}
  // Elastic racing line: every point (offset o across the road from centre c along r) moves to the middle of its
  // neighbours, kept inside [lo, hi]. Repeated, it straightens the line and hugs the inside of bends. Ends stay put.
  public static void Smooth(IList<Vector3> c,IList<Vector3> r,IList<float> lo,IList<float> hi,IList<float> o,int from,int to,int passes){
   from=Math.Max(1,from);to=Math.Min(c.Count-2,to);
   for(int k=0;k<passes;k++)for(int i=from;i<=to;i++){Vector3 a=c[i-1]+r[i-1]*o[i-1],b=c[i+1]+r[i+1]*o[i+1];float t=Vector3.Dot((a+b)*.5f-c[i],r[i]);o[i]=Mathf.Clamp(t,lo[i],hi[i]);}}
  // Minimum-curvature racing line: every point moves to where the line bends least through its two neighbours on each
  // side, (-p[i-2]+4p[i-1]+4p[i+1]-p[i+2])/6, kept `margin` inside [lo, hi], over-relaxed by w to settle in fewer passes.
  // Started from the taut line (Smooth), it opens every corner up (the taut line wraps round the inside kerb).
  public static void MinCurvature(IList<Vector3> c,IList<Vector3> r,IList<float> lo,IList<float> hi,IList<float> o,int from,int to,int passes,float margin,float w){
   from=Math.Max(1,from);to=Math.Min(c.Count-2,to);
   for(int k=0;k<passes;k++)for(int i=from;i<=to;i++){Vector3 t=i<2||i>c.Count-3?(P(c,r,o,i-1)+P(c,r,o,i+1))*.5f:(4f*(P(c,r,o,i-1)+P(c,r,o,i+1))-P(c,r,o,i-2)-P(c,r,o,i+2))/6f;
    float a=lo[i]+margin,b=hi[i]-margin;if(a>b)a=b=(lo[i]+hi[i])*.5f;o[i]=Mathf.Clamp(o[i]+w*(Vector3.Dot(t-c[i],r[i])-o[i]),a,b);}}
  static Vector3 P(IList<Vector3> c,IList<Vector3> r,IList<float> o,int i){return c[i]+r[i]*o[i];}
  // Something in a gap: anywhere between where it is across the road now and where it will be when I get there
  // (crossing cars sweep across), from just behind me to `reach` ahead.
  public static bool InGap(float latNow,float latLater,float obsS,float gap,float clear,float reach){float lo=Math.Min(latNow,latLater)-clear,hi=Math.Max(latNow,latLater)+clear;return gap>lo&&gap<hi&&obsS>-6f&&obsS<reach;}
  // Two cars as boxes on the ground (separating axes): do they overlap, the push-out direction for the first, how deep.
  public static bool Overlap(Vector3 c1,Vector3 f1,float hl1,float hw1,Vector3 c2,Vector3 f2,float hl2,float hw2,out Vector3 normal,out float depth){
   normal=Vector3.zero;depth=float.MaxValue;f1.y=0;f2.y=0;if(f1.sqrMagnitude<1e-6f||f2.sqrMagnitude<1e-6f)return false;f1.Normalize();f2.Normalize();
   Vector3 r1=new Vector3(f1.z,0,-f1.x),r2=new Vector3(f2.z,0,-f2.x),d=c1-c2;d.y=0;
   return Axis(f1,f1,r1,hl1,hw1,f2,r2,hl2,hw2,d,ref normal,ref depth)&&Axis(r1,f1,r1,hl1,hw1,f2,r2,hl2,hw2,d,ref normal,ref depth)&&Axis(f2,f1,r1,hl1,hw1,f2,r2,hl2,hw2,d,ref normal,ref depth)&&Axis(r2,f1,r1,hl1,hw1,f2,r2,hl2,hw2,d,ref normal,ref depth);}
  static bool Axis(Vector3 a,Vector3 f1,Vector3 r1,float hl1,float hw1,Vector3 f2,Vector3 r2,float hl2,float hw2,Vector3 d,ref Vector3 normal,ref float depth){
   float p1=hl1*Math.Abs(Vector3.Dot(f1,a))+hw1*Math.Abs(Vector3.Dot(r1,a)),p2=hl2*Math.Abs(Vector3.Dot(f2,a))+hw2*Math.Abs(Vector3.Dot(r2,a)),dist=Vector3.Dot(d,a),o=p1+p2-Math.Abs(dist);
   if(o<=0f){depth=0f;return false;}if(o<depth){depth=o;normal=dist>=0f?a:-a;}return true;}
 }
 sealed class EngineCar {public int Still;
  internal RaceCourse Course;internal CarSetup Setup;internal readonly CarState State=new CarState();internal readonly DriverState Driver=new DriverState();
  internal bool Logged,Drifting;internal Vector3 LastSway;internal float Skill=1f;internal string Text="";
  internal float Health=100f;internal bool Wrecked;internal int SeenMistakes,SeenBoosts,SeenLandings;internal readonly Dictionary<ushort,float> Missed=new Dictionary<ushort,float>();
  internal ushort Id;internal bool WasAir;internal string Cause="a clash";internal float LastThrottle;
  internal float WallHit,LandHit,WallHitWas; // the hardest kerb knock and landing (m/s) since its last step
  internal bool Civil;internal float CivilStill; // v15: a city car taken onto the engine near a race (TrafficEngine.cs)
  internal readonly float[] Crush=new float[5];internal readonly float[] FoldD=new float[5];internal readonly uint[] FoldAt=new uint[5];internal Vector3 WallIn; // v16 crumpling: how far each side has folded (m: CrumpleRules.Front...), the last hit there; the way in of the hardest wall knock
  internal bool Left; // v17: the game has released its vehicle while the engine still had it (Forgot) - its number may be another car's by the time the engine lets go: no damage line is kept under it
  internal Vector2 WallAt; // v13: where on the car that knock was (m forward of the CoG, m to the right)
  internal uint WallFrame; // v16: the frame of that knock - its dent shows when the game draws the car there, not a step later. (WallIn is kept in the car's own axes as it was at the knock, x right and z forward: it has spun on by the time its step reports it.)
  internal readonly List<ushort> Near=new List<ushort>(); // cars the game drives within 30 m at its last step (contacts every frame)
  internal readonly float[] Damage=new float[5];internal readonly int[] Hits=new int[5]; // by cause: barriers, landings, rivals, traffic, engine
  internal string DamageReport(){return "barriers "+Damage[0].ToString("0")+" HP ("+Hits[0]+"), landings "+Damage[1].ToString("0")+" ("+Hits[1]+"), rivals "+Damage[2].ToString("0")+" ("+Hits[2]+"), traffic "+Damage[3].ToString("0")+" ("+Hits[3]+"), engine "+Damage[4].ToString("0");}
  // v6: tyre wear, a punctured wheel (-1 none); the race's numbers (top speed, speed trap, drift points, the hardest
  // hit); when it passed each checkpoint (engine time, s)
  internal float Wear,TopSpeed,Trap,Drift,ChainScore,MaxHit,LastLapS=-1f;internal int DriftChain,NextMark;
  // v7: flat tyres (bitmask by wheel: spike strips, a hard hit), where the spike check last looked from, air time now
  // and the longest jump (s), what the effects have been told (nitro shockwave, headlight flashes), speed cameras that
  // flashed it, a time attack's start delay (s)
  internal int CutLap=-1,CutAsked,Jokers,JokerPlan=-1;internal float CutTime;internal int Flats,SeenShock,SeenFlash,Flashed;internal float AirTime,MaxAir,Offset;internal Vector3 SpikeFrom;internal Vector3 LastPos;internal bool BlownDone;internal double[] Marks=new double[0];
  // v11: a police unit in a pursuit (its own numbers, not a racer's), the car it chases on that car's course (Chased); the
  // two courses run together from the join (Course's S = Chased's S + KShift there, from JoinS on)
  internal bool Police;internal RacerStats Stats;internal ushort Suspect;internal RaceCourse Chased;internal float KShift,JoinS;
  internal bool Venue; // v12: a Race Day car at a venue (RaceWay), its numbers its class's (Stats)
  // v13 damage to the parts (0 whole - 1 gone): 0 engine, 1 radiator, 2 steering, 3 aero (wings, bodywork), 4-7 the
  // suspension at each corner (FL, FR, RL, RR); wheels run on their rims (bitmask: a flat that shredded), how far each
  // flat has gone (m)
  internal readonly float[] Part=new float[8];internal int Rims;internal readonly float[] FlatRun=new float[4];
  internal readonly float[] Leak=new float[4],AirLeft={1f,1f,1f,1f}; // v15: a slow puncture's rate (share of the air per second) and the air left
  // v13 branching routes (RaceBranches): the course this racer took is one of its race's; Main: the race's own course
  internal RaceCourse Main;internal int LapSeen;internal bool Player; // v13: the player drives it (PlayerDrive)
 }
 public static partial class RaceEngine {
  public static volatile bool Enabled=true;public static volatile int Driving,Steps,Gaps,Waits,Jumps,Bumps,WallHits,Landings,Recoveries,Mistakes,Boosts,NearMisses,TrafficWrecked,RacersWrecked;
  public const float TrafficCrash=2.5f; // closing speed (m/s) at which traffic a racer hits crashes too
  static float UnityVelocity{get{return CarPhysics.StepSeconds*RoadDrama.CrashRules.VelocityScale;}} // world m/s -> crash physics
  static readonly EngineCar[] cars=new EngineCar[65536];static readonly List<Obstacle> obstacles=new List<Obstacle>();
  static readonly Few<EngineCar> active=new Few<EngineCar>(); // every car the engine drives (RaceEngine.Frame moves them all together)
  public static bool Drives(ushort id){return cars[id]!=null;}
  // v11 police units: one the engine drives, its course, how its course lines up with its target's, its tactic now, still
  // on its way in to the target's road, course left ahead of it (m)
  public static bool IsPolice(ushort id){EngineCar e=cars[id];return e!=null&&e.Police;}
  internal static RaceCourse CourseOf(ushort id){EngineCar e=cars[id];return e==null||e.Wrecked?null:Road(e);}
  internal static float Shift(ushort id){EngineCar e=cars[id];return e==null?0f:e.KShift;}
  public static int Tactic(ushort id){EngineCar e=cars[id];return e==null?0:e.Driver.Tactic;}
  internal static bool Approaching(ushort id){EngineCar e=cars[id];return e!=null&&e.Police&&e.Course!=e.Chased&&e.Driver.S<e.JoinS;}
  internal static float Left(ushort id){EngineCar e=cars[id];return e==null?0f:Road(e).S[Road(e).Count-1]-RoadS(e);}
  // Across the line: the racer rolls on, pulls over to the kerb and stops (RaceDriver.Finishing; generated racers wait
  // there for the race to end, the others go back to the game once Settled).
  internal static void Finish(ushort id){EngineCar e=cars[id];if(e!=null)e.Driver.Finished=true;}
  // Pulled up after the line (and the winner's donuts done): TrackRaces hands a traffic racer back to the game then (v9).
  public static bool Settled(ushort id){EngineCar e=cars[id];if(e==null)return true;DriverState d=e.Driver;return d.Finished&&d.FinishS>=0f&&d.DonutFor<=0f&&d.DonutUntil<=d.Clock&&Math.Abs(e.State.U)<1.5f;}
  // Nobody still racing on this course within 80 m behind (the winner's donuts wait for them, v9).
  // (v13: racers on other ways round the same race count too, by where they are on the race's own course)
  static bool ClearBehind(EngineCar e){float me=Along(e);foreach(EngineCar o in active){if(o==e||o.Wrecked||o.Police||o.Main!=e.Main||o.Driver.Finished)continue;float back=me-Along(o);if(back>-5f&&back<80f)return false;}return true;}
  // How far along its race a racer is (m), -1 when the engine isn't driving it. v13: on the race's own course - a racer
  // that took another way round (RaceBranches) is mapped onto it, so places, checkpoints and gaps compare.
  public static float Progress(ushort id){EngineCar e=cars[id];return e==null?-1f:Along(e);}
  static float Along(EngineCar e){return Road(e).ToMain(RoadS(e));}
  // A racer moved onto another way round at the start of lap `lap` (the laps start at the same point on every way).
  // (review: not when the ways have already parted where the car is - it would be put off the new way's road)
  static bool Onto(EngineCar e,RaceCourse nk,int lap){CarState st=e.State;DriverState d=e.Driver;int h=Mathf.Clamp(lap*nk.LapPoints,0,nk.Count-2);float s,lat,frac;nk.Project(st.Pos,ref h,out s,out lat,out frac);
   if(Math.Abs(lat)>nk.WallAt(h,frac)-1f||Math.Abs(s-lap*nk.LapLength)>60f)return false;
   st.Hint=h;d.S=s;d.Lat=lat;d.ProgressS=s;d.Delta=d.DeltaTarget=lat-nk.LineAt(h,frac);e.Course=nk;RaceDriver.Replan(d,e.Setup,nk);return true;}
  static bool Chased(ushort id){foreach(EngineCar o in active)if(o.Police&&o.Suspect==id&&!o.Wrecked)return true;return false;}
  // How far along its own course (a police unit's chase works on the suspect's own way round).
  public static float OwnS(ushort id){EngineCar e=cars[id];return e==null?-1f:RoadS(e);}
  // A point `metres` ahead along a racer's course: where a pursuit's roadblocks and spike strips go (v10).
  public static bool AheadOnCourse(ushort id,float metres,out Vector3 position,out Vector3 direction,out float halfWidth){position=Vector3.zero;direction=Vector3.forward;halfWidth=4f;EngineCar e=cars[id];if(e==null||e.Wrecked)return false;
   RaceCourse k=Road(e);float s=RoadS(e)+metres;if(s>k.S[k.Count-1]-2f||!k.Closed&&s>k.FinishAt)return false; /* (past the finish line is only the run-off: no road there) */int j=k.At(k==e.Course?e.State.Hint:0,s);Vector3 d=k.D[j];d.y=0f;if(d.sqrMagnitude<.01f)return false;
   position=k.C[j];direction=d.normalized;halfWidth=Math.Max(3f,k.Pave[j]);return true;}
  // A shove from outside (a police PIT or shove, v10): a change of speed (world, m/s) and a spin (rad/s). False when the
  // engine isn't driving it.
  public static bool Kick(ushort id,Vector3 dv,float spin){EngineCar e=cars[id];if(e==null||e.Wrecked)return false;CarState st=e.State;st.U+=Vector3.Dot(dv,st.Fw);st.V+=Vector3.Dot(dv,st.Rt);st.R+=spin;return true;}
  // The racer's car in words (garage line for the panel and the log).
  public static string Describe(ushort id){EngineCar e=cars[id];return e==null?"":e.Text;}
  // The race's numbers for the results (false when the engine isn't driving it).
  public static bool Numbers(ushort id,out float top,out float trap,out float drift,out float hit,out bool jump,out bool punctured){EngineCar e=cars[id];top=trap=drift=hit=0f;jump=punctured=false;if(e==null)return false;
   top=e.TopSpeed;trap=e.Trap;drift=e.Drift;hit=e.MaxHit;jump=e.Driver.JumpStart;punctured=e.Flats!=0;return true;}
  // v7 numbers: the longest jump (s), health, the character, speed cameras that flashed it.
  public static float Air(ushort id){EngineCar e=cars[id];return e==null?0f:Math.Max(e.MaxAir,e.AirTime);}
  public static Persona PersonaOf(ushort id){EngineCar e=cars[id];return e==null?Persona.Racer:e.Driver.Persona;}
  public static int Flashes(ushort id){EngineCar e=cars[id];return e==null?0:e.Flashed;}
  public static int Index(ushort id){EngineCar e=cars[id];return e==null?0:e.Setup.Index();}
  public static int FlatTyres(ushort id){EngineCar e=cars[id];return e==null?0:Bits(e.Flats);}
  // Race formats (TrackRaces): teams, a rolling start, a drift battle, a time attack's staggered start.
  internal static void Team(ushort id,int team){EngineCar e=cars[id];if(e!=null)e.Driver.Team=team;}
  internal static void Rolling(ushort id,float paceUntil){EngineCar e=cars[id];if(e==null)return;e.Driver.PaceUntil=paceUntil;e.Driver.Launch=0f;e.Driver.JumpStart=false;}
  internal static void Cap(ushort id,float metresPerSecond){EngineCar e=cars[id];if(e!=null)e.Driver.Cap=metresPerSecond;} // a race flag's pace limit (RaceWay: Race Lab's yellow, safety car, red)
  internal static void DriftBattle(ushort id){EngineCar e=cars[id];if(e==null)return;e.Driver.DriftBattle=true;e.Setup.Traction=false;e.Setup.Diff=Math.Max(e.Setup.Diff,3f);RaceDriver.Slides(e.Driver,e.Setup);}
  public static string StyleOf(ushort id){EngineCar e=cars[id];return e==null||e.Driver.Style==0?"":RaceDriver.Styles[Mathf.Clamp(e.Driver.Style,0,RaceDriver.Styles.Length-1)];}
  internal static void Stagger(ushort id,float seconds){EngineCar e=cars[id];if(e==null)return;e.Driver.Launch+=seconds;e.Offset=seconds;}
  // panel switches: noise on the city's noise map, road wear from sliding tyres, speed cameras on the fastest straight
  public static volatile bool Noise=true,RoadWear=true,SpeedCameras=true;public static volatile int RoadWorn,CameraFlashes,Handbrakes,BigAirs,SpikeFlats;
  public const float CameraKmh=90f; // a speed camera flashes racers past this (v8: the racers are faster; was 60)
  // When the racer passed checkpoint i (engine time, s), -1 not yet (or not driven).
  public static double Mark(ushort id,int i){EngineCar e=cars[id];return e==null||i<0||i>=e.Marks.Length?-1:e.Marks[i];}
  public static float Speed(ushort id){EngineCar e=cars[id];return e==null?0f:e.State.U;}
  public static float Tyres(ushort id){EngineCar e=cars[id];return e==null?0f:Mathf.Clamp01(e.Wear);}
  public static float Heat(ushort id){EngineCar e=cars[id];return e==null?0f:e.Driver.Heat;}
  // The winner celebrates on the run-off: donuts, then pulls up (v9: once clear of the line, RaceDriver.Finishing).
  internal static void Celebrate(ushort id,float seconds){EngineCar e=cars[id];if(e==null)return;e.Driver.Finished=true;e.Driver.DonutFor=seconds;}
  internal static void Rivals(ushort a,ushort b){if(cars[a]!=null)cars[a].Driver.Rival=b;if(cars[b]!=null)cars[b].Driver.Rival=a;}
  // The tune each car model last raced with (car picker).
  static readonly Dictionary<string,string> tunes=new Dictionary<string,string>();
  public static string LastTune(string model){lock(tunes){string t;return model!=null&&tunes.TryGetValue(model,out t)?t:"";}}
  // For the panel: health (0-100, -1 not driven), nitro (tank 0-1, boosting), the last mistake and how long ago (s).
  public static float Health(ushort id){EngineCar e=cars[id];return e==null?-1f:e.Health;}
  public static float Nitro(ushort id,out bool on){EngineCar e=cars[id];on=e!=null&&e.Driver.NitroOn;return e==null?0f:e.Driver.NitroTank/Math.Max(.1f,e.Driver.NitroCapacity);}
  public static string LastMistake(ushort id,out float ago){EngineCar e=cars[id];ago=e==null?99f:e.Driver.Clock-e.Driver.LastErrorAt;return e==null?"":e.Driver.LastError;}

  // A racer starts on the course from where it stands (its grid slot).
  internal static bool Begin(ushort id,RaceCourse course){
   if(!Enabled||course==null||!course.Ready)return false;ref Vehicle v=ref VehicleManager.instance.m_vehicles.m_buffer[id];RacerStats s=Street.Stats[id];if(s==null||v.Info==null)return false;
   Vehicle.Frame f=v.GetLastFrameData();Randomizer rr=new Randomizer(SimulationManager.instance.m_randomizer.ULong64());Func<float> u=()=>rr.Int32(10000u)/10000f;
   VehicleInfoGen gen=v.Info.m_generatedInfo;Vector3 size=gen!=null?gen.m_size:new Vector3(1.9f,1.5f,4.5f);
   RmBuild built=GarageDrive.For(id,v.Info);if(built==null)League.Upgrade(id,s); // the racer's tuning stage (bought with prize money); v20: or the player's own garage build
   RaceCourse main=course;course=RaceBranches.Pick(course,rr.Int32(100000u)/100000f,s); // v13: one of the race's ways round (branching routes)
   bool player=PlayerDrive.Car==id;if(player)PlayerDrive.Shape(s);if(built!=null)RmTune.Shape(s,built,true); // (v13: the player's own numbers, when set)
   EngineCar e=new EngineCar{Course=course,Main=main,Setup=CarSetup.Roll(s,size,gen!=null?gen.m_wheelBase:0f,gen!=null?gen.m_wheelGauge:0f,u,v.Info.name),Skill=.9f+.1f*u()+League.SkillBonus(id),Player=player};if(player)PlayerDrive.Weigh(e.Setup);if(built!=null)RmTune.Fit(e.Setup,built,true);
   Vector3 fw=f.m_rotation*Vector3.forward;fw.y=0;if(fw.sqrMagnitude<1e-4f)fw=Vector3.forward;e.State.Hint=Nearest(course,f.m_position);
   CarPhysics.Place(e.Setup,e.State,course,f.m_position,Mathf.Atan2(fw.x,fw.z),Flat(f.m_velocity)/CarPhysics.StepSeconds,.45f); // (tyres warmed by the burnouts at the meet)
   RaceDriver.Prepare(e.Driver,e.Setup,course,s,e.Skill,(uint)rr.Int32(1,int.MaxValue));{float lat,frac,sAt;int h=e.State.Hint;course.Project(f.m_position,ref h,out sAt,out lat,out frac);e.State.Hint=h;e.Driver.S=sAt;e.Driver.Lat=lat;e.Driver.Delta=e.Driver.DeltaTarget=lat-course.LineAt(h,frac);}
   RaceDriver.Character(e.Driver,e.Setup,League.PersonaFor(id,s,e.Setup.Drive));if(built!=null){GarageDrive.Tank(e.Driver,built);if(player)GarageDrive.Dress(id,v.Info);}
   e.Driver.Launch=e.State.U>1f?0f:.2f+.45f*u(); // reaction at the flare
   e.Driver.Id=id;e.Driver.Human=e.Driver.Mine=e.Player;if(e.Player){e.Driver.Launch=0f;e.Driver.JumpStart=false;}if(e.Driver.JumpStart&&e.Driver.Launch>0f)e.Driver.Launch=.02f;if(League.Nervous(id))e.Driver.ComposureBase=e.Driver.Composure=Math.Max(.35f,e.Driver.Composure-.1f); // shaken from the last wreck
   e.LastPos=e.SpikeFrom=e.State.Pos;e.Marks=new double[course.Checkpoints.Length];for(int m=0;m<e.Marks.Length;m++)e.Marks[m]=-1;while(e.NextMark<course.Checkpoints.Length&&course.Checkpoints[e.NextMark]<=e.Driver.S)e.NextMark++;
   if(course.TrapS<0f){course.TrapS=Trap(course,e.Driver);int tj=course.At(0,course.TrapS);course.CameraAt=course.C[tj]+course.R[tj]*(course.Wall[tj]+1.2f);course.CameraFace=-course.D[tj];}
   if(cars[id]==null)Driving++;else active.Remove(cars[id]);for(int z=0;z<5;z++)e.Crush[z]=Crumple.Level(id,z);/* v16: dents it still has */e.Id=id;cars[id]=e;active.Add(e);e.Text=e.Setup.Describe();lock(tunes)tunes[v.Info.name]=e.Text;
   Debug.Log("[StreetRacing] Engine: racer "+id+" ("+v.Info.name+"): "+e.Text+", "+RaceDriver.Name(e.Driver.Persona));return true;}
  // A police unit in a pursuit (v11; user: "Make sure the police have the same physics and AI when they are in pursuit"):
  // driven like a racer - a car setup rolled from the police car's numbers (ABS, traction control and a limited-slip diff
  // fitted), the same driver (a veteran: steady, few mistakes) with the pursuit tactics on top (RaceDriver.Pursue) - on
  // `course`: the target's own (kShift 0), or its way in that carries on along the target's (CourseBuilder.Pursuit,
  // joining at joinS). near: the target's distance along its course when the unit is placed on that one (a circuit's
  // laps are unrolled: the same road again further on), -1 on its own way in (from its start).
  public const int PoliceTeam=99;
  internal static bool BeginPolice(ushort id,ushort suspect,int role,RaceCourse course,RaceCourse chased,float kShift,float joinS,float near,RacerStats s){
   if(!Enabled||course==null||!course.Ready||s==null)return false;ref Vehicle v=ref VehicleManager.instance.m_vehicles.m_buffer[id];if(v.Info==null)return false;
   Vehicle.Frame f=v.GetLastFrameData();Randomizer rr=new Randomizer(SimulationManager.instance.m_randomizer.ULong64());Func<float> u=()=>rr.Int32(10000u)/10000f;
   VehicleInfoGen gen=v.Info.m_generatedInfo;Vector3 size=gen!=null?gen.m_size:new Vector3(1.9f,1.5f,4.5f);
   EngineCar e=new EngineCar{Course=course,Main=chased,Setup=CarSetup.Roll(s,size,gen!=null?gen.m_wheelBase:0f,gen!=null?gen.m_wheelGauge:0f,u,v.Info.name,true),Skill=.97f+.03f*u(),Police=true,Stats=s,Suspect=suspect,Chased=chased,KShift=kShift,JoinS=joinS};
   e.Setup.Police(PoliceBudget()); // (v13: an interceptor's springs and push bar; the city's police budget, its engine)
   Vector3 fw=f.m_rotation*Vector3.forward;fw.y=0;if(fw.sqrMagnitude<1e-4f)fw=Vector3.forward;e.State.Hint=NearestFrom(course,f.m_position,near);
   CarPhysics.Place(e.Setup,e.State,course,f.m_position,Mathf.Atan2(fw.x,fw.z),Flat(f.m_velocity)/CarPhysics.StepSeconds,.5f);
   RaceDriver.Prepare(e.Driver,e.Setup,course,s,e.Skill,(uint)rr.Int32(1,int.MaxValue));{float lat,frac,sAt;int h=e.State.Hint;course.Project(f.m_position,ref h,out sAt,out lat,out frac);e.State.Hint=h;e.Driver.S=sAt;e.Driver.Lat=lat;e.Driver.Delta=e.Driver.DeltaTarget=lat-course.LineAt(h,frac);}
   RaceDriver.Character(e.Driver,e.Setup,Persona.Veteran);StopAtEnd(e.Driver,course);
   DriverState d=e.Driver;d.Id=id;d.Launch=0f;d.JumpStart=false;d.Police=true;d.Target=suspect;d.Role=role;d.Team=PoliceTeam;d.NitroCapacity=d.NitroTank=0f;d.ProgressS=d.S;
   e.LastPos=e.SpikeFrom=e.State.Pos;e.Marks=new double[0];
   if(cars[id]==null)Driving++;else active.Remove(cars[id]);for(int z=0;z<5;z++)e.Crush[z]=Crumple.Level(id,z);/* v16: dents it still has */e.Id=id;cars[id]=e;active.Add(e);e.Text=e.Setup.Describe();return true;}
  // A unit's plan brakes to a stop at the end of its course (a racer pulls over after the line instead: Finishing).
  static void StopAtEnd(DriverState d,RaceCourse k){float end=k.S[k.Count-1]-6f,a=Math.Max(3f,d.Brake*.6f);for(int i=k.Count-1;i>=0&&k.S[i]>end-160f;i--)d.Profile[i]=Math.Min(d.Profile[i],Mathf.Sqrt(2f*a*Math.Max(0f,end-k.S[i])));}
  // A Race Day car at a venue (v12, RaceWay): driven like a racer from where it stands on the grid - its class's numbers,
  // gravel tyres for a rally class, its team-mates its team (no rough stuff between them), a random character, a
  // driver's reaction at the lights.
  internal static bool BeginVenue(ushort id,RaceCourse course,RacerStats s,bool rally,int team,string model=null){ // (v28, model: a track day's car stays the car it is)
   if(!Enabled||course==null||!course.Ready||s==null)return false;ref Vehicle v=ref VehicleManager.instance.m_vehicles.m_buffer[id];if(v.Info==null)return false;
   Vehicle.Frame f=v.GetLastFrameData();Randomizer rr=new Randomizer(SimulationManager.instance.m_randomizer.ULong64());Func<float> u=()=>rr.Int32(10000u)/10000f;
   VehicleInfoGen gen=v.Info.m_generatedInfo;Vector3 size=gen!=null?gen.m_size:new Vector3(1.9f,1.5f,4.5f);
   EngineCar e=new EngineCar{Course=course,Main=course,Setup=CarSetup.Roll(s,size,gen!=null?gen.m_wheelBase:0f,gen!=null?gen.m_wheelGauge:0f,u,model??(rally?"rally":v.Info.name)),Skill=.92f+.08f*u(),Stats=s,Venue=true};
   e.Setup.DirtTyres=rally;Vector3 fw=f.m_rotation*Vector3.forward;fw.y=0;if(fw.sqrMagnitude<1e-4f)fw=Vector3.forward;e.State.Hint=NearestFrom(course,f.m_position,-1f);
   CarPhysics.Place(e.Setup,e.State,course,f.m_position,Mathf.Atan2(fw.x,fw.z),Flat(f.m_velocity)/CarPhysics.StepSeconds,.55f); // (warm-up laps' worth)
   RaceDriver.Prepare(e.Driver,e.Setup,course,s,e.Skill,(uint)rr.Int32(1,int.MaxValue));{float lat,frac,sAt;int h=e.State.Hint;course.Project(f.m_position,ref h,out sAt,out lat,out frac);e.State.Hint=h;e.Driver.S=sAt;e.Driver.Lat=lat;e.Driver.Delta=e.Driver.DeltaTarget=lat-course.LineAt(h,frac);}
   Persona[] who={Persona.Racer,Persona.Veteran,Persona.Hothead,Persona.Clean,Persona.Dirty,Persona.Racer};RaceDriver.Character(e.Driver,e.Setup,who[rr.Int32((uint)who.Length)]);
   DriverState d=e.Driver;d.Id=id;d.Team=team;d.Launch=e.State.U>1f?0f:.15f+.35f*u();d.JumpStart=false;d.ProgressS=d.S;d.Pro=true; // (v13: professionals - tap pushes rare)
   e.LastPos=e.SpikeFrom=e.State.Pos;e.Marks=new double[0];
   if(cars[id]==null)Driving++;else active.Remove(cars[id]);for(int z=0;z<5;z++)e.Crush[z]=Crumple.Level(id,z);/* v16: dents it still has */e.Id=id;cars[id]=e;active.Add(e);e.Text=e.Setup.Describe();return true;}
  public static bool IsVenue(ushort id){EngineCar e=cars[id];return e!=null&&e.Venue;}
  // v13 the player's car and its dash
  public static bool IsPlayer(ushort id){EngineCar e=cars[id];return e!=null&&e.Player;}
  public static void Gear(ushort id,out int gear,out int gears){EngineCar e=cars[id];gear=e==null?0:e.State.Gear+1;gears=e==null?0:e.Setup.Gears;}
  public static bool Reversing(ushort id){EngineCar e=cars[id];return e!=null&&e.State.Reverse;}
  // The point nearest p within 900 m either side of distance `near` along the course (the whole course for near < 0).
  static int NearestFrom(RaceCourse k,Vector3 p,float near){int best=0;float bd=float.MaxValue;int from=near<0f?0:k.At(0,near-900f),to=near<0f?k.Count-1:k.At(from,near+900f);
   for(int i=from;i<=to&&i<k.Count;i++){float d=Flat(k.C[i]-p)+Math.Abs(k.C[i].y-p.y)*3f;if(d<bd){bd=d;best=i;}}return Math.Min(best,Math.Max(0,k.Count-2));}
  // A unit's target on the unit's own course: where it is along it (the target's distance + KShift), across it, how fast.
  static void Aim(EngineCar e){DriverState d=e.Driver;EngineCar t=e.Suspect!=0?cars[e.Suspect]:null;d.TargetKnown=false;
   if(t==null||t.Wrecked||Road(t)!=e.Chased)return;d.TargetS=RoadS(t)+e.KShift;d.TargetLat=t.Driver.Lat;d.TargetV=Math.Max(0f,t.State.U);d.TargetKnown=true;}
  // The speed trap: where the plan is fastest on the course's first lap (the end of its longest straight).
  static float Trap(RaceCourse k,DriverState d){int best=0,end=k.Closed?k.LapPoints:k.Count;float v=-1f;for(int i=0;i<end&&i<d.Profile.Length;i++)if(d.Profile[i]>v&&d.Profile[i]<98f){v=d.Profile[i];best=i;}return k.S[best];}
  // The grid is at the start of the course: look there only (a circuit's last leg comes back past the grid, and
  // starting from that end would count a whole lap of checkpoints at once).
  static int Nearest(RaceCourse k,Vector3 p){int best=0;float bd=float.MaxValue,lim=k.At(0,Math.Min(250f,k.Closed?k.LapLength*.5f:k.S[k.Count-1]))+1;for(int i=0;i<lim&&i<k.Count;i++){float d=Flat(k.C[i]-p);if(d<bd){bd=d;best=i;}}return Math.Min(best,Math.Max(0,k.Count-2));}
  // Back to the game's AI: its targets reset to where it is, so it starts its trip from here.
  internal static void Release(ushort id){if(cars[id]==null)return;Remember(id,cars[id]);active.Remove(cars[id]);cars[id]=null;Driving--;ref Vehicle v=ref VehicleManager.instance.m_vehicles.m_buffer[id];Vector3 p=v.GetLastFramePosition();Vector4 t=new Vector4(p.x,p.y,p.z,2f);v.m_targetPos0=v.m_targetPos1=v.m_targetPos2=v.m_targetPos3=t;v.m_flags&=~Vehicle.Flags.Underground;}
  internal static void Clear(){Array.Clear(cars,0,cars.Length);active.Clear();Driving=0;Array.Clear(lines,0,lines.Length);Array.Clear(copHit,0,copHit.Length);}
  // The crash engines (this mod's and those of Zombie Lab, Crime Lab, Traffic Incidents, Race Lab) wreck any car that
  // drives into one of their wrecks hard enough. Engine racers handle wrecks as solid obstacles themselves.
  // Each sister mod's hook and the delegate we put there: a mod that loads after us sets its own (Traffic Incidents does,
  // 2026-10-30 live log), so the frame loop checks now and then and wraps it again.
  static readonly List<System.Reflection.FieldInfo> sisters=new List<System.Reflection.FieldInfo>();static readonly Dictionary<System.Reflection.FieldInfo,Func<ushort,bool>> mine=new Dictionary<System.Reflection.FieldInfo,Func<ushort,bool>>();static bool surveyed;
  static bool Shielded(ushort id){return Drives(id)||CitiesRaceLab.Incidents.IsResponder(id);} // v12: Race Lab's emergency crews never pile into a wreck either
  internal static void Shield(){RoadDrama.CrashEngine.ExcludeFromSecondary=Shielded;
   if(!surveyed){surveyed=true;string own=typeof(RaceEngine).Assembly.GetName().Name;
    foreach(System.Reflection.Assembly a in AppDomain.CurrentDomain.GetAssemblies()){if(a.GetName().Name==own)continue;Type t=null;try{t=a.GetType("RoadDrama.CrashEngine");}catch(Exception){}if(t==null)continue;
     System.Reflection.FieldInfo fi=t.GetField("ExcludeFromSecondary",System.Reflection.BindingFlags.Public|System.Reflection.BindingFlags.Static);if(fi!=null&&fi.FieldType==typeof(Func<ushort,bool>))sisters.Add(fi);}}
   foreach(System.Reflection.FieldInfo fi in sisters){Func<ushort,bool> cur=(Func<ushort,bool>)fi.GetValue(null),ours;if(mine.TryGetValue(fi,out ours)&&cur==ours)continue;
    Func<ushort,bool> wrapped=cur==null?(Func<ushort,bool>)Drives:id=>Drives(id)||cur(id);fi.SetValue(null,wrapped);mine[fi]=wrapped;
    Debug.Log("[StreetRacing] Racers kept out of "+fi.DeclaringType.Assembly.GetName().Name+"'s secondary crash checks"+(ours!=null?" (again: it had set its own)":"")+".");}}

  // ---- one vehicle step (simulation thread, in place of the game's car AI step) ----
  // The car has already moved: every racer moves together every frame (Frame, below). Its own step takes stock (the
  // hardest kerb knock and landing since the last one), looks around, plans the next 0.576 s and writes the frame the
  // game draws.
  // (v22: one car at a time. What it works with is shared, and some mods step the city's cars on several threads: SimGuard.cs)
  static readonly object Gate=new object();
  internal static bool Step(ushort id,ref Vehicle v,ref Vehicle.Frame f){if(cars[id]==null)return false;lock(Gate)return StepOne(id,ref v,ref f);}
  static bool StepOne(ushort id,ref Vehicle v,ref Vehicle.Frame f){
   EngineCar e=cars[id];if(e==null)return false;
   if(RoadDrama.CrashEngine.Owns(id)){Release(id);return false;} // a wreck: the crash physics has it
   RacerStats s=e.Stats??Street.Stats[id];if(s==null||v.Info==null||v.Info.m_generatedInfo==null){Release(id);return false;}
   Steps++;CarState st=e.State;CarSetup c=e.Setup;DriverState d=e.Driver;RaceCourse k=e.Course;Vector3 before=f.m_position;
   if(Bad(st))Recover(e,"bad numbers");
   if(e.WallHit>2f)WallHits++;if(st.Landings>e.SeenLandings){Landings+=st.Landings-e.SeenLandings;e.SeenLandings=st.Landings;}
   float wall=Tough(e,RaceDriver.WallDamage(e.WallHit)),land=Tough(e,RaceDriver.LandingDamage(e.LandHit));e.WallHitWas=e.WallHit;e.WallHit=e.LandHit=0f;
   if(e.WallIn!=Vector3.zero){float hard=Fold(e,st.Pos+st.Fw*e.WallAt.x+st.Rt*e.WallAt.y,st.Rt*e.WallIn.x+st.Fw*e.WallIn.z,e.WallHitWas,e.WallFrame);wall*=hard;e.WallIn=Vector3.zero;}
   if(wall>0f){e.Damage[0]+=wall;e.Hits[0]++;Wound(e,e.WallAt.x,e.WallAt.y,wall);}if(land>0f){e.Damage[1]+=land;e.Hits[1]++;}
   // v13: bottoming out and nose- or tail-first landings bend that axle's suspension; a rollover wrecks the car
   if(st.Bottom>3f){float b=(st.Bottom-3f)*.06f/Math.Max(.5f,c.Tough);int w0=st.BottomAxle==0?4:6;e.Part[w0]=Math.Min(1f,e.Part[w0]+b);e.Part[w0+1]=Math.Min(1f,e.Part[w0+1]+b);}st.Bottom=0f;
   if(st.RolledOver&&!e.Wrecked){RollOvers++;Crumple.Local(id,new Vector3(.35f*c.HalfWidth*st.TipSide,c.Height*2.4f,0f),new Vector3(-.35f*st.TipSide,-1f,0f),9f);Popups.Add(id,"ROLLED OVER!",3);float rate=Math.Max(3f,st.TipRate)*st.TipSide;if(Hurt(id,ref v,ref f,e,before,e.Health+1f,"rolling over",st.Rt*st.TipSide*3f,0f,st.Fw*-rate))return true;}
   if((wall+land>0f||e.Health<=0f)&&Hurt(id,ref v,ref f,e,before,wall+land,wall+land<=0f?e.Cause:wall>=land?"hitting a barrier":"a heavy landing",-st.Velocity.normalized*2f,1.2f))return true;
   if(st.Air)st.AirSteps++;else{if(e.WasAir&&st.AirSteps>=2)Jumps++;st.AirSteps=0;}e.WasAir=st.Air;
   // tyres: worn by the distance and by sliding; rain; a puncture (sparks from the rim)
   float moved=Flat(st.Pos-e.LastPos);e.LastPos=st.Pos;if(moved<40f){e.Wear+=moved/40000f+(Math.Abs(st.Slip)>.12f?moved*Math.Abs(st.Slip)/2500f:0f);float hot=Math.Max(0f,st.TyreT[0]+st.TyreT[1]+st.TyreT[2]+st.TyreT[3]-5.2f);e.Wear+=moved*hot/8000f;} // (v13: cooked tyres wear faster)
   uint frame=SimulationManager.instance.m_currentFrameIndex;
   // police spike strips: the wheels that roll over one go flat (the pursuit leaves an engine racer's tyres to us)
   if(!e.Police&&StreetSpikes.CrossedAny(e.SpikeFrom,st.Pos)){ /* (the police know where their strips are) */int was=e.Flats;e.Flats|=3;if(SimulationManager.instance.m_randomizer.Int32(10u)<7)e.Flats|=4;if(SimulationManager.instance.m_randomizer.Int32(10u)<7)e.Flats|=8;
    if(e.Flats!=was){SpikeFlats++;RaceNews.Add(id,0,NewsKind.Spiked);Popups.Add(id,"SPIKED!",3);}}
   e.SpikeFrom=st.Pos;
   // (v13: the wet is in each wheel's own grip now - CarPhysics.WaterGrip - with puddles and a drying line)
   float tyre=1f-.15f*Math.Min(1f,e.Wear);
   // v13 flats and rims: a flat tyre sags the corner, drags (its rolling resistance pulls the car to that side) and
   // heats up; after a few hundred metres, or cooked, it shreds and the wheel runs on its rim - sparks, almost no grip,
   // the corner low, the suspension bending, and the driver limps on
   for(int w=0;w<4;w++){bool flat=(e.Flats>>w&1)!=0,rim=(e.Rims>>w&1)!=0;
    if(flat&&!rim){e.FlatRun[w]+=Math.Min(40f,moved);if(e.FlatRun[w]>320f+400f*Mathf.Repeat(id*.618f+w*.37f,1f)||st.TyreT[w]>1.75f){e.Rims|=1<<w;rim=true;Popups.Add(id,"ON THE RIM!",3);}}
    if(rim)e.Part[4+w]=Math.Min(1f,e.Part[4+w]+Math.Min(40f,moved)*.0003f);
    st.Grip[w]=tyre*(rim?.3f:flat?.55f:1f);st.CrrMul[w]=rim?12f:flat?4f:1f;st.Sag[w]=(rim?.11f:flat?.04f:0f)+.06f*e.Part[4+w];
    c.SpringMul[w]=1f-.45f*e.Part[4+w];c.DampMul[w]=1f-.6f*e.Part[4+w];
    // v15 (user: damage that changes the driving): a slow puncture losing its air - the tyre squirms (less grip), drags
    // and sits lower until it is flat; a bent corner's wheel toes in or out (the car pulls and the wheel shimmies at
    // speed) and its brake is weaker (braking pulls the other way)
    if(Damage15){if(!flat&&e.Leak[w]>0f){float was=e.AirLeft[w];e.AirLeft[w]=Math.Max(0f,was-e.Leak[w]*CarPhysics.StepSeconds);if(was>=.6f&&e.AirLeft[w]<.6f)Popups.Add(id,"SLOW PUNCTURE",2);
      if(e.AirLeft[w]<=0f){e.Flats|=1<<w;e.Leak[w]=0f;Popups.Add(id,"FLAT TYRE!",3);}
      else{float soft=1f-e.AirLeft[w];st.Grip[w]*=1f-.35f*soft;st.CrrMul[w]*=1f+2.5f*soft;st.Sag[w]+=.035f*soft;}}
     float bend=Mathf.Clamp01((e.Part[4+w]-.08f)/.6f);st.Toe[w]=bend<=0f?0f:.018f*bend*(Mathf.Repeat(id*.381f+w*.733f,1f)<.5f?-1f:1f);st.BrakeMul[w]=1f-.3f*bend;}
    else{st.Toe[w]=0f;st.BrakeMul[w]=1f;}}
   d.Limp=e.Rims!=0?21f:float.MaxValue;
   if(e.Flats!=0&&st.U>5f&&SimulationManager.instance.m_randomizer.Int32(e.Rims!=0?1u:2u)==0){int fw=FlatWheel(e.Rims!=0?e.Rims:e.Flats,SimulationManager.instance.m_randomizer.Int32(4u));FxEvents.Add(st.Pos+st.Fw*c.Px(fw)+st.Rt*c.Py(fw)+Vector3.up*.15f,-st.Fw,e.Rims!=0?5f:3f,FxEvents.Sparks,frame);}
   // v13 the other parts: the engine's power and the steering's pull (the driver), a cracked radiator heats the engine
   // (the nitro heat: it overheats and loses power, a hard run can blow it), lost bodywork costs downforce and adds drag
   d.EngineDmg=e.Part[0];d.SteerDmg=e.Part[2]+.5f*Math.Max(e.Part[4],e.Part[5]);if(e.Part[1]>0f)d.Heat+=e.Part[1]*(.012f+.03f*st.Throttle);
   c.ClA=c.ClA0*(1f-.8f*e.Part[3]);c.CdA=c.CdA0*(1f+.18f*e.Part[3]);
   if(Crumple.On&&Crumple.Mechanics)Folded(e.Crush,e.Part[1],e.Part[3],d,c,st); // v17: and where the body is folded - a nose runs hot and drags, a side pulls, a tail loses its nitro and some power
   if(RaceDriver.Wet>.02f)k.Drying(st.Hint,d.Lat,RainNow);
   // the city: a racer is loud (the game's noise map, more on nitro); sliding tyres wear the road (the road crews come)
   if(Noise&&st.U>8f)ImmaterialResourceManager.instance.AddResource(ImmaterialResourceManager.Resource.NoisePollution,d.NitroOn?10:6,st.Pos,60f);
   if(RoadWear&&Math.Abs(st.Slip)>.15f&&st.U>6f&&k.Seg!=null){ushort seg=k.Seg[Mathf.Clamp(st.Hint,0,k.Seg.Length-1)];if(seg!=0&&SimulationManager.instance.m_randomizer.Int32(3u)==0){ref NetSegment ns=ref NetManager.instance.m_segments.m_buffer[seg];if((ns.m_flags&NetSegment.Flags.Created)!=0&&ns.m_condition>0){ns.m_condition--;RoadWorn++;}}}
   // the race's numbers: top speed, the speed trap, drift points (a long drift scores more and more)
   e.TopSpeed=Math.Max(e.TopSpeed,st.U);float lapS=k.Closed&&k.LapLength>1f?d.S%k.LapLength:d.S;if(!e.Police&&e.LastLapS>=0f&&e.LastLapS<k.TrapS&&lapS>=k.TrapS){e.Trap=Math.Max(e.Trap,st.U);
    // the speed camera on the fastest straight: a flash, a fine, and the police hear of the race sooner
    if(SpeedCameras&&!k.Venue&&!k.Legal&&st.U*3.6f>CameraKmh&&k.CameraAt!=Vector3.zero){e.Flashed++;CameraFlashes++;FxEvents.Add(k.CameraAt+Vector3.up*4.2f,st.Pos-k.CameraAt,st.U,FxEvents.CameraFlash,frame,id);Street.SpeedCamera(id,st.U);}}
   e.LastLapS=lapS;
   float slipDeg=Math.Abs(st.Slip)*Mathf.Rad2Deg;if(slipDeg>12f&&st.U>8f&&!e.Police){e.DriftChain++;float pts=slipDeg*st.U*CarPhysics.StepSeconds*.1f*(1f+Math.Min(10,e.DriftChain)*.1f);e.Drift+=pts;e.ChainScore+=pts;}
   else{if(e.ChainScore>=800f)RaceNews.Add(id,0,NewsKind.BigDrift,e.ChainScore);if(e.ChainScore>=300f)Popups.Add(id,"DRIFT +"+((int)e.ChainScore).ToString("N0"),1);e.DriftChain=0;e.ChainScore=0f;}
   // the plan for this step (traffic, mistakes, nitro); power from nitro, slipstream and the engine's health;
   // trailing drivers push a little harder
   d.Effort=Effort(id)*(1f-.1f*Bits(e.Flats));d.Health=e.Health/100f; // on flat tyres: gingerly
   if(d.Finished&&d.DonutFor>0f)d.ClearBehind=ClearBehind(e);
   // v13 branching routes: a circuit racer may take another way round at each new lap (not with the police on it)
   if(k.Closed&&k.LapLength>1f&&e.Main!=null&&e.Main.Branches!=null&&!e.Police&&!e.Venue&&!d.Finished){int lap=(int)(Math.Max(0f,d.S)/k.LapLength);
    if(lap>e.LapSeen){e.LapSeen=lap;if(d.S-lap*k.LapLength<40f&&!Chased(id)){RaceCourse nk=RaceBranches.Lap(k,e.Main,SimulationManager.instance.m_randomizer.Int32(100000u)/100000f,s);if(nk!=null&&nk!=k&&nk.Ready&&Onto(e,nk,lap))k=nk;}}}
   k=Cuts(id,e);Obstacles(id,ref v,e);Watched(id);if(e.Police)Aim(e);StreetStep(id,e);RaceDriver.Plan(d,c,st,k,obstacles);Gaps+=d.Gaps;Waits+=d.Waits;d.Gaps=d.Waits=0;Tally(e);
   if(e.Player){PlayerDrive.Plan(d,st);if(Crumple.On&&Crumple.Mechanics&&CrumpleRules.Effects(e.Crush).NoNitro){d.NitroTank=0f;d.NitroOn=false;} /* v17 a crushed tail: no bottle for the button either - the plan has put a little back since Folded emptied it */if(PlayerDrive.TakeReset())Recover(e,"put back by the player");} // (v13: the player's nitro and reset)
   RaceDriver.Boost(d,st);s.Draft=d.Draft;
   if(Crumple.On&&Crumple.Mechanics)FoldedTop(e.Crush,d,st); // v17: a nose in the wind takes a little off the top speed just set
   // nitro just fired: a shockwave off the exhaust; a flash of the headlights to pass; a rolling start's green flag
   if(d.Boosts>e.SeenShock){e.SeenShock=d.Boosts;FxEvents.Add(st.Pos-st.Fw*c.HalfLength+Vector3.up*.5f,-st.Fw,1f,FxEvents.Shockwave,frame,id);}
   if(d.Flashes>e.SeenFlash){e.SeenFlash=d.Flashes;FxEvents.Add(st.Pos+st.Fw*c.HalfLength+Vector3.up*.7f,st.Fw,1f,FxEvents.FlashPass,frame,id);}
   if(d.Handbrakes>0){Handbrakes+=d.Handbrakes;d.Handbrakes=0;}
   if(d.PaceUntil>0f&&!k.Green&&d.S>=d.PaceUntil){k.Green=true;RaceNews.Add(id,0,NewsKind.GreenFlag,0f,k.Name);}
   if(d.Blown&&!e.BlownDone){e.BlownDone=true;e.Part[0]=1f;float pts=45f*Math.Max(.6f,RaceDriver.DamageLevel);e.Damage[4]+=pts;e.Hits[4]++;if(Hurt(id,ref v,ref f,e,before,pts,"a blown engine",Vector3.zero,0f))return true;}
   // a backfire pop when the driver lifts off hard at speed
   if(!e.Police&&e.LastThrottle>.85f&&st.ThrottleCmd<.25f&&st.U>14f&&SimulationManager.instance.m_randomizer.Int32(100u)<(c.Turbo>0f?55:35))FxEvents.Add(st.Pos,-st.Fw,1f,FxEvents.Backfire,frame,id); // turbo cars: anti-lag
   e.LastThrottle=st.ThrottleCmd;
   if(e.Venue&&k.Mounds!=null&&Marshals(k,st,d,ref e.Still)){Recover(e,"helped back by the marshals",RunUp);e.Still=0;}
   if(OffRoad(e))Recover(e,"off the road");
   Write(id,ref v,ref f,e,before);Effects(id,e);
   return true;}

  // ---- every simulation frame: all racers move together ----
  // The game steps each car once every 16 frames, a different frame for each (by its id), so racers stepped one by
  // one were checked against rivals up to half a second apart: phantom overlaps, huge "closing speeds", racers wrecked
  // within seconds (2026-10-30 live log). Now every racer moves 1/16 of a step each frame (2 of the 32 sub-steps), and
  // cars touch where they really are at that moment. Each car's own step (Step) plans and writes its frame; every car
  // is drawn the same 32 frames behind its state (CrumpleRules.Behind), so the picture agrees too. Simulation thread (CrimeLab.Thread).
  static int frameErrors,mended;
  // Engine time (s): the simulation frame count at 1/16 of a step each.
  public static double Now{get{return SimulationManager.instance.m_currentFrameIndex*(double)(CarPhysics.StepSeconds/16f);}}
  static float Rain(){try{return Mathf.Clamp01(WeatherManager.instance.m_currentRain);}catch(Exception){return 0f;}}
  internal static void Frame(){
   if(active.Count==0)return;
   try{Traffic();}catch(Exception ex){if(trafficErrors++<5)Debug.LogWarning("[RaceLab] traffic: "+ex);} // v15: city cars near the race onto the engine and back
   try{
    VehicleManager vm=VehicleManager.instance;uint frame=SimulationManager.instance.m_currentFrameIndex;
    for(int i=active.Count-1;i>=0;i--){EngineCar e=active[i];ref Vehicle v=ref vm.m_vehicles.m_buffer[e.Id];
     if(cars[e.Id]!=e){active.RemoveAt(i);continue;}
     if(v.Info==null||(v.m_flags&(Vehicle.Flags.Created|Vehicle.Flags.Spawned))!=(Vehicle.Flags.Created|Vehicle.Flags.Spawned))Release(e.Id);}
    float dt=CarPhysics.StepSeconds/CarPhysics.SubSteps;int per=Math.Max(1,CarPhysics.SubSteps/16);
    // v13: the road gets wet over half a minute of rain and dries over five minutes after it (it used to be the rain
    // itself: dry the moment it stopped); the tyres' air colder in the wet
    if((frame&63u)==0u){float rain=Rain();RainNow=rain;float w=RaceDriver.Wet;RaceDriver.Wet=Mathf.MoveTowards(w,rain,rain>w?2.3f/30f:2.3f/300f);CarPhysics.Ambient=.25f-.1f*RaceDriver.Wet;bool night=false;try{night=SimulationManager.instance.m_isNightTime;}catch(Exception){}RaceDriver.Dark=Mathf.MoveTowards(RaceDriver.Dark,night?1f:0f,.05f);RaceMud.Tick(Now);}if((frame&1023u)==0u)Shield();double now=Now;
    for(int sub=0;sub<per;sub++){
     for(int i=0;i<active.Count;i++){EngineCar e=active[i];if(e.Wrecked)continue;CarState st=e.State;if(!st.Sound()){if(mended++<5)Debug.LogWarning("[RaceLab] A racing car's numbers went wrong and were set right (car "+e.Id+")");st.Mend();} /* (v21: it used to stop every race with it, 5 times in the log of 2026-12-24) */
      if(e.Player&&!e.Driver.Finished)PlayerDrive.Control(e.Driver,e.Setup,st,e.Course,dt);else RaceDriver.Control(e.Driver,e.Setup,st,e.Course,dt);if(e.Player)Street.FxNitro[e.Id]=e.Driver.NitroOn;float hit;if(!e.Player||!Astray(e,dt,out hit)){CarPhysics.Step(e.Setup,st,e.Course,dt);hit=RaceDriver.Walls(e.Setup,st,e.Course,e.Driver.Escape>0f?RaceDriver.EscapeRoom:0f);}
      if(hit>e.WallHit){e.WallHit=hit;Vector3 wc=RaceDriver.LastWallCorner;e.WallAt=new Vector2(Vector3.Dot(wc,st.Fw),Vector3.Dot(wc,st.Rt));Vector3 wn=RaceDriver.LastWallNormal;e.WallIn=new Vector3(Vector3.Dot(wn,st.Rt),0f,Vector3.Dot(wn,st.Fw));e.WallFrame=frame;}if(st.LandSpeed>e.LandHit)e.LandHit=st.LandSpeed;st.LandSpeed=0f;
      if(st.Air)e.AirTime+=dt;else if(e.AirTime>0f){if(e.AirTime>=.5f){BigAirs++;e.MaxAir=Math.Max(e.MaxAir,e.AirTime);RaceNews.Add(e.Id,0,NewsKind.BigAir,e.AirTime);Popups.Add(e.Id,"BIG AIR "+e.AirTime.ToString("0.0")+" s",2);}e.AirTime=0f;} // a jump
      float[] cps=e.Course.Checkpoints;while(e.NextMark<cps.Length&&e.NextMark<e.Marks.Length&&e.Driver.S>=cps[e.NextMark]){e.Marks[e.NextMark]=now+dt*(sub+1);e.NextMark++;} // when it passed each checkpoint
      if(hit>3f){Vector3 wn=RaceDriver.LastWallNormal,wc=RaceDriver.LastWallCorner,along=st.Velocity-wn*Vector3.Dot(st.Velocity,wn);wc.y=0f;along.y=0f; /* v17: the sparks fly from the corner that hit - where the dent goes - along the wall and off it */
       FxEvents.Add(st.Pos+wc+Vector3.up*.3f,along.sqrMagnitude>.01f?(along.normalized+wn*.5f).normalized:wn,hit,FxEvents.Sparks,frame);}}
     for(int i=0;i<active.Count;i++){EngineCar a=active[i];if(a.Wrecked)continue;
      for(int j=i+1;j<active.Count;j++){EngineCar b=active[j];if(!b.Wrecked)Touch(a,b,frame);}
      for(int j=0;j<a.Near.Count;j++)TouchTraffic(a,a.Near[j],frame);}
     // v13: a unit's PIT or shove under way pushes on with its own tyres' grip (RaceDriver.Pushing)
     for(int i=0;i<active.Count;i++){EngineCar p=active[i];if(p.Wrecked||p.Driver.PushKind==0)continue;EngineCar t=cars[p.Driver.PushOn!=0?p.Driver.PushOn:p.Suspect];if(t==null||t.Wrecked||t==p){p.Driver.PushKind=0;continue;}RaceDriver.Pushing(p.Driver,p.Setup,p.State,t.Setup,t.State,dt);}}
   }catch(Exception ex){if(frameErrors++<5)Debug.LogError("[StreetRacing] Engine frame: "+ex);}}
  // Two racers touching: racing contact (trading paint) costs nothing; a real smash costs both.
  static void Touch(EngineCar a,EngineCar b,uint frame){CarState sa=a.State,sb=b.State;if(Math.Abs(sa.Y-sb.Y)>2.5f)return;
   float reach=a.Setup.HalfLength+b.Setup.HalfLength+.3f;Vector3 dd=sa.Pos-sb.Pos;dd.y=0f;if(dd.sqrMagnitude>reach*reach)return;
   Vector3 n;float depth;if(!EngineRules.Overlap(sa.Pos,sa.Fw,a.Setup.HalfLength,a.Setup.HalfWidth,sb.Pos,sb.Fw,b.Setup.HalfLength,b.Setup.HalfWidth,out n,out depth))return;
   Vector3 cp=CarContact.Point(sa.Pos,sa.Fw,a.Setup.HalfLength,a.Setup.HalfWidth,sb.Pos,sb.Fw,b.Setup.HalfLength,b.Setup.HalfWidth);
   float slide,closing=CarContact.Resolve(a.Setup,sa,b.Setup,sb,n,depth,cp,out slide);
   if(closing>1.5f)Bumps++;
   float da=Tough(a,RaceDriver.ImpactDamage(closing,a.Setup.Mass,b.Setup.Mass)),db=Tough(b,RaceDriver.ImpactDamage(closing,b.Setup.Mass,a.Setup.Mass));
   float ma=a.Setup.Mass,mb=b.Setup.Mass,barA=a.Police&&Vector3.Dot(cp-sa.Pos,sa.Fw)>a.Setup.HalfLength*.4f?.6f:1f,barB=b.Police&&Vector3.Dot(cp-sb.Pos,sb.Fw)>b.Setup.HalfLength*.4f?.6f:1f;
   da*=Fold(a,cp,n,closing*CrumpleRules.Share(ma,mb)*barA,frame);db*=Fold(b,cp,-n,closing*CrumpleRules.Share(mb,ma)*barB,frame);
   if(da>0f){if(a.Police&&Vector3.Dot(cp-sa.Pos,sa.Fw)>a.Setup.HalfLength*.4f)da*=.6f; /* (a unit's push bar) */a.Health-=da;a.Damage[2]+=da;a.Hits[2]++;a.Cause="a clash with a rival";WoundAt(a,cp,da);}
   if(db>0f){if(b.Police&&Vector3.Dot(cp-sb.Pos,sb.Fw)>b.Setup.HalfLength*.4f)db*=.6f;b.Health-=db;b.Damage[2]+=db;b.Hits[2]++;b.Cause="a clash with a rival";WoundAt(b,cp,db);}
   if(closing>1.5f&&!a.Police&&!b.Police)RaceDriver.Contact(a.Driver,b.Driver,b.Id,a.Id,closing,Vector3.Dot(sb.Pos-sa.Pos,sa.Fw)>0f);
   // a unit on the car it chases (v11): a PIT on its rear quarter spins it, a lean from alongside shoves it off its line
   EngineCar cop=a.Police&&a.Suspect==b.Id?a:b.Police&&b.Suspect==a.Id?b:null;
   if(a.Police!=b.Police)CopTouch(a.Police?a:b,a.Police?b:a,frame); // v17: the racer last in contact with a unit (a chase run's "unit down": ChaseRuns.cs)
   if(cop!=null){EngineCar tg=cop==a?b:a;Vector3 dv;float spin;int hit=RaceDriver.PoliceContact(cop.Driver,cop.Setup,cop.State,tg.Setup,tg.State,cp,out dv,out spin);
    if(hit!=0){cop.Driver.PushOn=tg.Id;Pursuits.EngineHit(cop.Id,tg.Id,hit);if(hit==1)RaceMind.PitWorked(cop.Driver);}} // (v13: the push itself follows, sub-step by sub-step: Frame, RaceDriver.Pushing)
   // v13 a racer's tap push on the rival it battles (RaceDriver.Battle)
   else if(!a.Police&&!b.Police){EngineCar tp=a.Driver.TapOn==b.Id?a:b.Driver.TapOn==a.Id?b:null;
    if(tp!=null){EngineCar tg=tp==a?b:a;if(RaceDriver.TapContact(tp.Driver,tp.Setup,tp.State,tg.Setup,tg.State,cp,tg.Id)!=0){Popups.Add(tg.Id,"TAP PUSHED!",3);ActionCamera.Request(tg.Id,"Tap push",3);}}}
   a.MaxHit=Math.Max(a.MaxHit,closing);b.MaxHit=Math.Max(b.MaxHit,closing);if(closing>9f){Puncture(a,cp);Puncture(b,cp);}
   if(closing>2.5f||slide>4f)FxEvents.Add(cp+Vector3.up*.4f,n,closing+slide*.3f,FxEvents.Sparks,frame);
   if(closing>9f)FxEvents.Add(cp+Vector3.up*.5f,n,closing,FxEvents.Debris,frame);}
  // A racer against a car the game drives (or a wreck): where that car is now (its last step put it at the end of its
  // move, reached over the 16 frames after it), the racer gives; hit harder than TrafficCrash it crashes too.
  static void TouchTraffic(EngineCar e,ushort id,uint frame){VehicleManager vm=VehicleManager.instance;ref Vehicle o=ref vm.m_vehicles.m_buffer[id];
   if(cars[id]!=null||o.Info==null||o.Info.m_generatedInfo==null||(o.m_flags&Vehicle.Flags.Spawned)==0)return;
   CarState st=e.State;Vehicle.Frame of=o.GetLastFrameData();if(Math.Abs(of.m_position.y-st.Y)>2.5f)return;
   bool wreck=RoadDrama.CrashEngine.Owns(id),police=Pursuits.PatrolOwned(id);Vector3 ov=wreck?Vector3.zero:Flat3(of.m_velocity)/CarPhysics.StepSeconds;
   Vector3 oc=Present(id,ref o,frame);
   Vector3 sz=o.Info.m_generatedInfo.m_size,ofw=of.m_rotation*Vector3.forward;float ohl=sz.z*.5f,ohw=sz.x*.5f;
   float reach=e.Setup.HalfLength+ohl+.3f;Vector3 dd=st.Pos-oc;dd.y=0f;if(dd.sqrMagnitude>reach*reach)return;
   Vector3 n;float depth;if(!EngineRules.Overlap(st.Pos,st.Fw,e.Setup.HalfLength,e.Setup.HalfWidth,oc,ofw,ohl,ohw,out n,out depth))return;
   Vector3 cp=CarContact.Point(st.Pos,st.Fw,e.Setup.HalfLength,e.Setup.HalfWidth,oc,ofw,ohl,ohw),ra=cp-st.Pos;ra.y=0f;
   float approach=-Vector3.Dot(st.Velocity+new Vector3(ra.z,0f,-ra.x)*st.R-ov,n);bool knock=!wreck&&!police&&approach>(e.Police?6f:TrafficCrash); /* (a unit's nudges past traffic don't wreck it) */
   float mOther=wreck?4000f:police?2500f:TrafficMass(o.Info),slide,imp,closing=CarContact.Hit(e.Setup,st,ov,knock?mOther:0f,n,depth,cp,out slide,out imp);
   if(closing<=0f)return;if(closing>1.5f)Bumps++;
   if(knock){RoadDrama.CrashEngine.Start(id,closing>10f); // the traffic car crashes, carried off with what the racer gave it
    if(RoadDrama.CrashEngine.Owns(id)){float spin=Math.Sign(RaceDriver.Cross(ra,n));RoadDrama.CrashEngine.Kick(id,-n*(imp/mOther)*UnityVelocity,Vector3.up*-spin*Mathf.Clamp(closing*.15f,.4f,2.5f));
     if(Street.Stats[id]==null&&!(o.Info!=null&&o.Info.m_vehicleAI is RaceCarAI))Accidents.Report(id,false); /* (a Race Day car's wreck: Race Lab's crews, which retire it) */TrafficWrecked++;if(!e.Police)Street.TrafficCrashes++;RaceDriver.TrafficSmash(e.Driver);
     StreetNews.Post(StreetNews.Witness,e.Police?"A police car in a pursuit just smashed into another car "+StreetNews.Place(e.Id)+"! #pursuit":"A street racer just smashed into another car "+StreetNews.Place(e.Id)+"! #streetracing",e.Id);}}
   e.MaxHit=Math.Max(e.MaxHit,closing);if(closing>9f)Puncture(e,cp);
   float mo=TrafficMass(o.Info),theirs=closing*CrumpleRules.Share(mo,e.Setup.Mass); /* the car it hit is dented too - a wreck where it lies: on its side or roof, that is the side that is up now, half a metre over the road */
   if(wreck){Quaternion inv=Quaternion.Inverse(of.m_rotation);Crumple.Local(id,inv*(new Vector3(cp.x,st.Y+.5f,cp.z)-oc),inv*(-n),theirs,frame);}else Crumple.Strike(id,oc,ofw,cp,-n,theirs,frame);
   float dmg=Tough(e,RaceDriver.ImpactDamage(closing,e.Setup.Mass,mOther))*Fold(e,cp,n,closing*CrumpleRules.Share(e.Setup.Mass,mo),frame);if(dmg>0f){e.Health-=dmg;e.Damage[3]+=dmg;e.Hits[3]++;e.Cause=wreck?"ploughing into a wreck":police?"a police car":"hitting traffic";WoundAt(e,cp,dmg);}
   if(closing>2.5f||slide>4f)FxEvents.Add(cp+Vector3.up*.4f,n,closing+slide*.3f,FxEvents.Sparks,frame);
   if(closing>9f)FxEvents.Add(cp+Vector3.up*.5f,n,closing,FxEvents.Debris,frame);}
  // v13 damage to the parts: what the body takes (CarSetup.Tough: a truck shrugs off a third of it), and where a hit
  // lands. Front: radiator, engine, steering, the nose's bodywork and that front corner; rear: bodywork and that rear
  // corner; the side: that side's corners and a little steering. 60 points of a hit is a lot (a wrecked part at ~150).
  static float Tough(EngineCar e,float points){return points<=0f?0f:points/Math.Max(.5f,e.Setup.Tough);}
  // v16 crumpling: a hit folds that side of the car (what the player sees: Crumple; frame: when it happened). The tally
  // (Crush) is the fold at 1x, whatever depth the panel has dents drawn at - Crumple keeps its own by the same rule
  // (CrumpleRules.Tally; Crumple.Level), so damage, lost parts and lights agree. How much harder it hurts because
  // that side was folded already (not with the panel's "Dents cost performance" off: dents are looks only then); one
  // crash felt over several steps folds it once.
  static float Fold(EngineCar e,Vector3 at,Vector3 inward,float speed,uint frame){if(!Crumple.On||speed<=CrumpleRules.Free)return 1f;CarState st=e.State;Vector3 fw=st.Fw,rt=st.Rt;
   int z=CrumpleRules.Zone(new Vector3(Vector3.Dot(inward,rt),0f,Vector3.Dot(inward,fw)));float was=e.Crush[z];bool same=CrumpleRules.Tally(e.Crush,e.FoldD,e.FoldAt,z,CrumpleRules.Depth(speed,1f),frame);
   Crumple.Strike(e.Id,st.Pos,fw,at,inward,speed,frame);return same||!Crumple.Mechanics?1f:CrumpleRules.Harder(was);}
  // v17 where the car is folded costs it something (CrumpleRules.Effects) - never on top of a part that is hurt as
  // badly: the worse of the two counts. Once the parts have had their say for this step (Step: radiator, aero - those
  // parts' damage, 0-1). Public for the bench.
  public static void Folded(float[] crush,float radiator,float aero,DriverState d,CarSetup c,CarState st){CrumpleRules.Cost f=CrumpleRules.Effects(crush);if(!f.Any)return;
   if(f.Cooling>radiator)d.Heat+=(f.Cooling-radiator)*(.012f+.03f*st.Throttle);if(f.Drag>.18f*aero)c.CdA=c.CdA0*(1f+f.Drag);if(f.Power>d.EngineDmg)d.EngineDmg=f.Power;
   if(f.Pull!=0f){int w=f.Pull>0f?1:0;if(Math.Abs(f.Pull)>Math.Abs(st.Toe[w]))st.Toe[w]=f.Pull;} /* (the front wheel on the caved-in side - unless its own corner is bent further) */
   if(f.NoNitro){d.NitroTank=0f;d.NitroOn=false;}}
  // ... and its top speed, once the driver's power and top speed for the step are set (RaceDriver.Boost): the nose's
  // drag takes up to 6% off - unless the car's health has taken more off already (the worse of the two, again).
  public static void FoldedTop(float[] crush,DriverState d,CarState st){float slow=CrumpleRules.Effects(crush).Slow;if(!(slow>0f))return;float hurt=d.Health>=.4f?1f:Mathf.Lerp(.8f,1f,d.Health/.4f);if(1f-slow<hurt)st.TopFactor*=(1f-slow)/hurt;}
  // v17 a car's damage in a line (CrumpleRules.Line; "": none): for the standings, and for whoever tells how a race or
  // a chase run ended for it. A racer or a unit the engine has let go - wrecked, or back with the game - keeps the
  // line it left with for as long as its vehicle lives (Forgot: the game has released it). Any thread.
  static readonly string[] lines=new string[65536];
  internal static string DamageLine(ushort id){try{EngineCar e=cars[id];return e!=null?(e.Left?"":Line(id,e)):lines[id]??"";}catch(Exception){return "";}}
  internal static void Forgot(ushort id){lines[id]=null;copHit[id]=0u; /* (a unit's number handed on carries no touch over) */EngineCar e=cars[id];if(e!=null)e.Left=true;}
  static void Remember(ushort id,EngineCar e){try{lines[id]=!e.Civil&&!e.Left&&(VehicleManager.instance.m_vehicles.m_buffer[id].m_flags&Vehicle.Flags.Created)!=0?Line(id,e):null;}catch(Exception){lines[id]=null;}}
  static string Line(ushort id,EngineCar e){int kit=0;bool scoop=false; /* (a racer's body kit, as RaceFx draws it) */if(!e.Police&&!e.Civil&&!e.Venue&&RacerKits.On&&Crumple.On){kit=(int)RacerKits.PartsFor(id*31+VehicleManager.instance.m_vehicles.m_buffer[id].m_infoIndex,RacerKits.Chance);scoop=RacerKits.Scoop(id);}
   return CrumpleRules.Line(Crumple.On?e.Crush:null,CrumpleRules.Lost(kit,e.Crush[0],e.Crush[1],Math.Max(e.Crush[2],e.Crush[3])),scoop,Bits(e.Flats),Bits(e.Rims),e.Hits[0]+e.Hits[1]+e.Hits[2]+e.Hits[3]);}
  static void WoundAt(EngineCar e,Vector3 at,float points){Vector3 d=at-e.State.Pos;d.y=0f;Wound(e,Vector3.Dot(d,e.State.Fw),Vector3.Dot(d,e.State.Rt),points);}
  static void Wound(EngineCar e,float along,float across,float points){if(points<=0f)return;CarSetup c=e.Setup;float k=points/150f,z=along/Math.Max(.5f,c.HalfLength),x=across/Math.Max(.4f,c.HalfWidth);int right=x>=0f?1:0;
   if(z>.4f){Part(e,1,.45f*k);Part(e,0,.3f*k);Part(e,2,(.2f+.15f*Math.Abs(x))*k);Part(e,3,.25f*k);Part(e,4+right,.35f*k);}
   else if(z< -.4f){Part(e,3,.3f*k);Part(e,6+right,.35f*k);Part(e,0,.05f*k);}
   else{Part(e,2,(z>0f?.12f:.04f)*k);Part(e,4+right,(z>=0f?.3f:.15f)*k);Part(e,6+right,(z<0f?.3f:.15f)*k);}}
  static void Part(EngineCar e,int i,float v){e.Part[i]=Math.Min(1f,e.Part[i]+v);
   // v15: a knock on a wheel that doesn't burst the tyre can crack the rim's seal - a slow puncture (25 to 70 s to flat)
   if(Damage15&&i>=4&&v>.02f&&e.Leak[i-4]==0f&&(e.Flats>>(i-4)&1)==0&&SimulationManager.instance.m_randomizer.Int32(4u)==0)e.Leak[i-4]=1f/(25f+45f*SimulationManager.instance.m_randomizer.Int32(1000u)/1000f);}
  public static volatile bool Damage15=true; // panel/bench (SR_NODAMAGE15=1): bent wheels, slow punctures, damaged brakes
  // The parts in words for the panel (v13): gear, tyre temperature, fuel or battery, and what's damaged.
  public static string Condition(ushort id){EngineCar e=cars[id];if(e==null)return "";CarState st=e.State;CarSetup c=e.Setup;System.Text.StringBuilder sb=new System.Text.StringBuilder();
   if(c.Gears>1)sb.Append(Ord(st.Gear+1)).Append(" gear · ");float t=(st.TyreT[0]+st.TyreT[1]+st.TyreT[2]+st.TyreT[3])*.25f;sb.Append("tyres ").Append(Mathf.RoundToInt(20f+75f*t)).Append("°C").Append(t<.6f?" (cold)":t>1.3f?" (cooked)":"");
   if(c.Electric)sb.Append(" · battery ").Append(Mathf.RoundToInt(st.Battery*100f)).Append('%');else sb.Append(" · fuel ").Append(st.Fuel.ToString("0")).Append(" l");
   string[] names={"engine","radiator","steering","bodywork","front left","front right","rear left","rear right"};for(int i=0;i<8;i++)if(e.Part[i]>=.1f)sb.Append(" · ").Append(names[i]).Append(' ').Append(Mathf.RoundToInt(e.Part[i]*100f)).Append('%');
   string bent=Crumple.On?Crumple.Words(e.Crush):"";if(bent.Length>0){sb.Append(" · ").Append(bent);string why=Crumple.Mechanics?CrumpleRules.Why(CrumpleRules.Effects(e.Crush)):"";if(why.Length>0)sb.Append(" (").Append(why).Append(')');} /* v17: and what that costs it */if(e.Rims!=0)sb.Append(" · ON THE RIM");else if(e.Flats!=0)sb.Append(" · flat tyre");if(st.Tip>.05f)sb.Append(" · ON TWO WHEELS");return sb.ToString();}
  static string Ord(int n){return n==1?"1st":n==2?"2nd":n==3?"3rd":n+"th";}
  public static volatile int RollOvers;public static volatile float RainNow;
  static float PoliceBudget(){try{return EconomyManager.instance.GetBudget(ItemClass.Service.PoliceDepartment,ItemClass.SubService.None,SimulationManager.instance.m_isNightTime);}catch(Exception){return 100f;}}
  // A hard hit can puncture the tyre nearest it (one in five).
  static void Puncture(EngineCar e,Vector3 at){if(SimulationManager.instance.m_randomizer.Int32(5u)!=0)return;CarState st=e.State;CarSetup c=e.Setup;int best=0;float bd=float.MaxValue;
   for(int w=0;w<4;w++){float d=(st.Pos+st.Fw*c.Px(w)+st.Rt*c.Py(w)-at).sqrMagnitude;if(d<bd){bd=d;best=w;}}if((e.Flats>>best&1)!=0)return;e.Flats|=1<<best;RaceNews.Add(e.Id,0,NewsKind.Puncture);}
  // How many wheels are flat; one of them (from a random start).
  static int Bits(int m){int n=0;for(int w=0;w<4;w++)if((m>>w&1)!=0)n++;return n;}
  static int FlatWheel(int m,int from){for(int i=0;i<4;i++){int w=(from+i)&3;if((m>>w&1)!=0)return w;}return 0;}
  // Damage in health points. Out of health: wrecked (the crash physics takes the car; when it can't - too many wrecks
  // already - the car limps to a stop and retires). True when wrecked.
  // (v13 roll: a rollover hands the car to the crash physics rolling about its length)
  static bool Hurt(ushort id,ref Vehicle v,ref Vehicle.Frame f,EngineCar e,Vector3 before,float points,string how,Vector3 push,float spin,Vector3 roll=default(Vector3)){
   if(e.Wrecked)return false;e.Health-=points;if(e.Health>0f)return false;e.Health=0f;e.Wrecked=true;ShortcutWork.Shut(e.Course,"a wreck lies there");if(e.Civil)TrafficWrecked++;else RacersWrecked++;
   Debug.Log("[StreetRacing] Engine: "+(e.Police?"police unit ":e.Civil?"city car ":"racer ")+id+" wrecked ("+how+") "+e.Driver.Clock.ToString("0")+" s in; damage by cause: "+e.DamageReport());if(!e.Police&&!e.Civil)RaceNews.Add(id,0,NewsKind.Wreck,0f,how);
   Write(id,ref v,ref f,e,before);if(roll!=Vector3.zero)RoadDrama.CrashEngine.StartRoll(id,Vector3.Dot(roll,e.State.Fw)<0f?-1f:1f);else RoadDrama.CrashEngine.Start(id,e.State.U>12f); /* (a rollover: the wreck rolls on the way the car went over) */
   if(RoadDrama.CrashEngine.Owns(id)){f.m_lightIntensity.z=f.m_lightIntensity.w=0f; /* (the crash physics only moves a wreck: whatever its blinkers show in this frame they would show for good) */RoadDrama.CrashEngine.Kick(id,push*UnityVelocity,Vector3.up*spin+roll);if(!e.Venue)Street.Burn(id,v.Info,SimulationManager.instance.m_randomizer.Int32(100u)<(e.Civil?35:65));if(!e.Police&&!e.Venue&&!e.Civil)Street.SoloCrashes++;
    StreetNews.Post(StreetNews.Witness,e.Police?"A police car is wrecked in the pursuit "+StreetNews.Place(id)+" after "+how+"! #pursuit":e.Civil?"A driver caught up in a street race is wrecked "+StreetNews.Place(id)+" after "+how+"! #streetracing":e.Venue?"Big crash at the RaceWay "+StreetNews.Place(id)+": a car is out after "+how+"! #raceday":"A street racer's car is wrecked "+StreetNews.Place(id)+" after "+how+"! #streetracing",id);Release(id);return true;}
   e.Driver.Finished=true;return false;}
  // The drivers' own counts into the totals (mistakes, nitro boosts).
  static void Tally(EngineCar e){DriverState d=e.Driver;int m=d.Mistakes-e.SeenMistakes,b=d.Boosts-e.SeenBoosts;if(m>0){Mistakes+=m;e.SeenMistakes=d.Mistakes;}if(b>0){Boosts+=b;Street.NitroShots+=b;e.SeenBoosts=d.Boosts;}}

  // Effort: the leader drives a touch safer, the back of the field a touch closer to the limit (speed plan factor).
  static float Effort(ushort id){{EngineCar e=cars[id];if(e!=null&&e.Driver.Street!=null)return .92f+.08f*e.Driver.Street.Throttle;} /* v24: street racers go by the star (StreetRacers.cs) */Standing[] all=Street.Standings;int place=0,meet=-1,n=0;foreach(Standing st in all)if(st.Car==id){place=st.Place;meet=st.MeetId;break;}if(place==0)return 1f;
   foreach(Standing st in all)if(st.MeetId==meet)n++;if(n<2)return 1f;return place==1?.99f:1f+.025f*CatchUp*(place-1)/(float)(n-1);}
  public static volatile float CatchUp=1f; // panel: how much harder the back of the field pushes (0 off, 1 normal, 3 strong)

  // Cars, trucks and buses near the course ahead: where along it and across it, their speeds along and across (m/s).
  // A car the game drives is moved at its own step, once every 16 frames (which frame by its id): where it is now.
  static Vector3 Present(ushort id,ref Vehicle o,uint frame){Vehicle.Frame of=o.GetLastFrameData();if(RoadDrama.CrashEngine.Owns(id))return of.m_position;
   int group=Math.Max(1,VehicleManager.instance.m_vehicles.m_buffer.Length/16);uint since=(frame-(uint)((id/group)&15))&15u;return of.m_position+Flat3(of.m_velocity)*(since/16f);}
  // Wrecks on the road ahead of the car the camera follows (RaceShow draws a "!" over each), and when they were seen.
  public static volatile Vector3[] Dangers=new Vector3[0];public static volatile uint DangerFrame;static readonly List<Vector3> dangers=new List<Vector3>();
  static void Obstacles(ushort id,ref Vehicle self,EngineCar e){obstacles.Clear();e.Near.Clear();bool watch=id==Street.followed;if(watch)dangers.Clear();VehicleManager vm=VehicleManager.instance;CarState st=e.State;RaceCourse k=e.Course;Vector3 me=st.Pos;uint frame=SimulationManager.instance.m_currentFrameIndex;
   int cx=Mathf.Clamp((int)(me.x/32+270),0,539),cz=Mathf.Clamp((int)(me.z/32+270),0,539),from=Math.Max(0,st.Hint-3),to=Math.Min(k.Count-1,st.Hint+48);
   for(int z=Math.Max(0,cz-5);z<=Math.Min(539,cz+5);z++)for(int x=Math.Max(0,cx-5);x<=Math.Min(539,cx+5);x++){ushort other=vm.m_vehicleGrid[z*540+x];int guard=0;
    while(other!=0&&guard++<256){ref Vehicle o=ref vm.m_vehicles.m_buffer[other];ushort cur=other;other=o.m_nextGridVehicle;
     if(cur==id||cur==self.m_leadingVehicle||cur==self.m_trailingVehicle||o.Info==null||(o.m_flags&Vehicle.Flags.Spawned)==0||(o.Info.m_vehicleType&VehicleInfo.VehicleType.Car)==0)continue;
     // where it is now: an engine racer's state; a car the game drives moved at its own step (up to 15 frames ago)
     EngineCar oe=cars[cur];Vector3 op=oe!=null?oe.State.Pos:Present(cur,ref o,frame);if(Math.Abs(op.y-st.Y)>4f||Flat(op-me)>170f)continue; // (v15: RaceDriver.Sees trims to the driver's sight)
     if(oe==null&&Flat(op-me)<30f+st.U*.6f&&e.Near.Count<24)e.Near.Add(cur); // close enough to touch before its next step
     int best=-1;float bd=float.MaxValue;for(int i=from;i<=to;i++){float dd=Flat(k.C[i]-op);if(dd<bd){bd=dd;best=i;}}
     if(best<0||bd>k.Wall[best]+25f)continue;Vector3 dir=k.D[best];
     Vector3 ov=oe!=null?oe.State.Velocity:Flat3(o.GetLastFrameVelocity())/CarPhysics.StepSeconds;if(RoadDrama.CrashEngine.Owns(cur))ov=Vector3.zero;
     Vector3 sz=oe!=null?new Vector3(oe.Setup.HalfWidth*2f,0f,oe.Setup.HalfLength*2f):o.Info.m_generatedInfo!=null?o.Info.m_generatedInfo.m_size:new Vector3(2f,2f,4.5f);
     // its footprint on the course's axes (a car crossing a junction blocks its whole length across the road)
     Vector3 ofw=oe!=null?oe.State.Fw:o.GetLastFrameData().m_rotation*Vector3.forward;ofw.y=0;if(ofw.sqrMagnitude<1e-4f)ofw=dir;ofw.Normalize();Vector3 ort=new Vector3(ofw.z,0f,-ofw.x);
     float hl=sz.z*.5f,hw=sz.x*.5f,acrossHalf=Math.Abs(Vector3.Dot(ofw,k.R[best]))*hl+Math.Abs(Vector3.Dot(ort,k.R[best]))*hw,alongHalf=Math.Abs(Vector3.Dot(ofw,dir))*hl+Math.Abs(Vector3.Dot(ort,dir))*hw;
     Obstacle ob=new Obstacle{S=k.S[best]+Vector3.Dot(Flat3(op-k.C[best]),dir),Lat=Vector3.Dot(Flat3(op-k.C[best]),k.R[best]),Along=Vector3.Dot(ov,dir),LatVel=Vector3.Dot(ov,k.R[best]),Half=acrossHalf,HalfLen=alongHalf,Racer=oe!=null&&!oe.Civil,Delta=oe!=null&&oe.Course==k?oe.Driver.Delta:0f,Id=cur,Team=oe!=null?oe.Driver.Team:0,BattleOn=oe!=null?oe.Driver.BattleWith:(ushort)0,BattlePlan=(byte)(oe!=null?oe.Driver.BattlePlan:0),BattleLat=oe!=null?oe.Driver.BattleLat:0f};
     // off the road: a car facing it (waiting at a side street, coming up to the junction) might pull out - allowed for
     // as a car crossing at walking pace or more; one going away or along a parallel road is no concern
     float off=Math.Abs(ob.Lat)-k.Wall[best];if(off>1f){float towards=Vector3.Dot(ofw,-k.R[best]*Math.Sign(ob.Lat));if(oe!=null||towards<.4f){if(off>8f)continue;}else{ob.Maybe=true;ob.LatVel=-Math.Sign(ob.Lat)*Math.Max(Math.Abs(ob.LatVel),3.5f);}}
     obstacles.Add(ob);
     if(watch&&oe==null&&RoadDrama.CrashEngine.Owns(cur)){float ahead=ob.S-e.Driver.S;if(ahead>15f&&ahead<260f&&dangers.Count<8)dangers.Add(op);} // a wreck ahead of the followed car: the "!" marker
     // a near miss with traffic (alongside, within a metre or so, at a real speed difference): a little nitro
     if((oe==null||oe.Civil)&&!e.Civil&&!RoadDrama.CrashEngine.Owns(cur)){DriverState d=e.Driver;float side=Math.Abs(ob.Lat-d.Lat)-ob.Half-e.Setup.HalfWidth;
      if(Math.Abs(ob.S-d.S)<2.5f&&side>0f&&side<1.3f&&Math.Abs(st.U-ob.Along)>5f){float last;if(!e.Missed.TryGetValue(cur,out last)||d.Clock-last>4f){if(e.Missed.Count>64)e.Missed.Clear();e.Missed[cur]=d.Clock;RaceDriver.NearMiss(d);NearMisses++;Popups.Add(id,"NEAR MISS",0);}}}}}}

  static void Watched(ushort id){if(id!=Street.followed)return;Dangers=dangers.ToArray();DangerFrame=SimulationManager.instance.m_currentFrameIndex;}
  static float TrafficMass(VehicleInfo info){Vector3 s=info!=null&&info.m_generatedInfo!=null?info.m_generatedInfo.m_size:new Vector3(1.9f,1.5f,4.5f);return Mathf.Clamp(s.x*s.y*s.z*110f,900f,16000f);}

  // The frame the game draws and the rest of the game reads (its units: metres per step).
  static void Write(ushort id,ref Vehicle v,ref Vehicle.Frame f,EngineCar e,Vector3 before){
   CarState st=e.State;CarSetup c=e.Setup;RaceCourse k=e.Course;
   // (v15 drawn height: on the road as the game draws it - the crown, banking, drains and potholes the wheels feel are
   // added back, or the tyres sank into the tarmac by up to a hand's width, more on a banked bend's inside)
   float r0=st.Road[0]+st.Shape[0],r1=st.Road[1]+st.Shape[1],r2=st.Road[2]+st.Shape[2],r3=st.Road[3]+st.Shape[3],road=(r0+r1+r2+r3)*.25f,felt=(st.Road[0]+st.Road[1]+st.Road[2]+st.Road[3])*.25f;
   Vector3 p=new Vector3(st.Pos.x,st.Air?Math.Max(st.Y,road-(felt-st.Y)):road,st.Pos.z),fw=st.Fw;
   float front=(r0+r1)*.5f,rear=(r2+r3)*.5f,left=(r0+r2)*.5f,right=(r1+r3)*.5f;
   // (v13: in the air the body keeps the pitch it took off with - CarState.AirPitch, + nose down)
   Quaternion rot=Quaternion.LookRotation(fw*c.L+Vector3.up*(st.Air?-Mathf.Tan(st.AirPitch)*c.L:front-rear));
   // the body on its springs (pitch nose down +, roll right side down +), a little stronger than life so it shows
   // (v13: up on two wheels, the tip on top)
   VehicleInfo info=v.Info;VehicleInfoGen gen=info.m_generatedInfo;float roll=st.Roll*BodyGain+(st.Air?0f:Mathf.Atan2(right-left,c.Track))+st.Tip*st.TipSide,pitch=st.Pitch*BodyGain;
   Vector3 sway=new Vector3(info.m_leanMultiplier>.01f?roll*Math.Max(1f,gen.m_wheelGauge)/info.m_leanMultiplier:0f,st.Air?0f:Mathf.Clamp(st.Y-felt,-.3f,.3f),info.m_nodMultiplier>.01f?pitch*Math.Max(1f,gen.m_wheelBase)/info.m_nodMultiplier:0f);
   Vector3 vel=st.Velocity*CarPhysics.StepSeconds;vel.y=p.y-before.y;
   f.m_velocity=vel;f.m_position=p;f.m_rotation=rot;f.m_swayVelocity=sway-e.LastSway;f.m_swayPosition=sway;e.LastSway=sway;
   f.m_steerAngle=st.Steer;f.m_travelDistance+=Flat(p-before);f.m_lightIntensity=new Vector4(5f,st.Brake>.1f?5f:.5f,0f,0f);
   if(Crumple.On&&CrumpleRules.Limps(e.Health,e.Rims!=0,e.Wrecked)&&CrumpleRules.Blink(SimulationManager.instance.m_currentFrameIndex,id)){f.m_lightIntensity.z=5f;f.m_lightIntensity.w=5f;} // v17: a car that can only limp on has its hazard lights going (z, w: the left and right blinkers, as the game's own car AI lights them)
   bool under=k.Tunnel[Mathf.Clamp(st.Hint,0,k.Count-1)];f.m_underground=under;f.m_transition=false;if(under)v.m_flags|=Vehicle.Flags.Underground;else v.m_flags&=~Vehicle.Flags.Underground;
   v.m_blockCounter=0;v.m_waitCounter=0;v.m_flags&=~(Vehicle.Flags.Congestion|Vehicle.Flags.Stopped|Vehicle.Flags.Arriving|Vehicle.Flags.Parking);
   float w=Math.Max(1f,st.U*CarPhysics.StepSeconds);v.m_targetPos0=T(p,w);v.m_targetPos1=T(p+fw*4f,w);v.m_targetPos2=T(p+fw*8f,w);v.m_targetPos3=T(p+fw*16f,w);}
  public const float BodyGain=1.6f;
  static Vector4 T(Vector3 p,float w){return new Vector4(p.x,p.y,p.z,w);}
  // Tyre smoke when sliding, spinning or locked; the slip angle for the drift effects; drifts counted; nitro flames;
  // how damaged the car is (engine smoke and fire, MeetupVisuals).
  static void Effects(ushort id,EngineCar e){CarState st=e.State;float slip=st.Slip*Mathf.Rad2Deg;bool sliding=false;for(int w=0;w<4;w++)if(st.Slide[w])sliding=true;
   bool drifting=Math.Abs(slip)>=12f&&st.U>6f;if(drifting&&!e.Drifting)Street.Drifts++;e.Drifting=drifting;
   Street.FxSlip[id]=slip;Street.FxNitro[id]=e.Driver.NitroOn;Street.FxDamage[id]=1f-e.Health/100f;Street.FxBrake[id]=st.Brake>.2f?st.BrakeHeat:0f;Street.FxSmoke[id]=st.U>3f&&(sliding&&Math.Abs(slip)>6f||st.Spin||st.Lock);
   RaceCourse k=e.Course;int h=Mathf.Clamp(st.Hint,0,k.Count-1);Street.FxDirt[id]=st.U>3f&&(k.Dirt!=null&&k.Dirt[h]||k.Soft!=null&&k.Soft[h])&&Math.Abs(e.Driver.Lat)<k.Pave[h]+1.5f||e.Driver.Away&&st.OnLoose[2]&&st.U>3f;} // v12: on a dirt road (RaceFx: dust, not tyre smoke)

  // ---- safety ----
  static bool Bad(CarState st){return float.IsNaN(st.U)||float.IsNaN(st.V)||float.IsNaN(st.R)||float.IsNaN(st.Yaw)||float.IsNaN(st.Pos.x)||float.IsNaN(st.Pos.z)||float.IsNaN(st.Y)||float.IsInfinity(st.U)||Math.Abs(st.U)>120f;}
  // (v8: the height against the ground under the car, not the course's road height: a racer on the land below a stretch
  // of course that hangs over a dip is where it should be)
  // v28: on a track with earth jumps a car can come down beside it, or stop in front of one crossed up: after eight seconds at a standstill, or well
  // off the track, the marshals set it back on the line, some twenty meters before that place, for a run at the jump.
  public const int RunUp=6;
  public static bool Marshals(RaceCourse k,CarState st,DriverState d,ref int still){if(d.Finished||d.Launch>0f||st.Air){still=0;return false;}still=Math.Abs(st.U)<1f?still+1:0;int h=Mathf.Clamp(st.Hint,0,k.Count-1);float s,lat,frac;k.Project(st.Pos,ref h,out s,out lat,out frac);return still>=14||Math.Abs(lat)>k.WallAt(h,frac)+2.5f;}
  static bool OffRoad(EngineCar e){CarState st=e.State;RaceCourse k=e.Course;if(Bad(st))return true;if(e.Driver.Away)return st.AirSteps>12||open==null||open.Lost(st);int h=st.Hint;float s,lat,frac;k.Project(st.Pos,ref h,out s,out lat,out frac);
   float ground,grip;k.Surface(st.Pos,h,out ground,out grip);
   return Math.Abs(lat)>k.WallAt(h,frac)+8f||!st.Air&&Math.Abs(st.Y-ground)>15f||st.AirSteps>12;}
  // A car that ends up off its road (or with broken numbers) is put back on the racing line, slowly.
  static void Recover(EngineCar e,string why,int back=0){Recoveries++;ShortcutWork.Shut(e.Course,why);if(e.Driver.Away)Home(e);CarState st=e.State;RaceCourse k=e.Course;int h=Mathf.Clamp(st.Hint-back,0,k.Count-2);if(back>0)st.Hint=h;
   if(!e.Logged){e.Logged=true;Debug.Log("[StreetRacing] Engine: racer recovered ("+why+") at "+st.Pos+", course point "+h+"/"+k.Count+", speed "+st.U.ToString("F1")+", air "+st.Air+"/"+st.AirSteps);}
   Vector3 d=k.D[h];float speed=Bad(st)?0f:Mathf.Clamp(st.U,0f,6f);CarPhysics.Place(e.Setup,st,k,k.Line(h),Mathf.Atan2(d.x,d.z),speed);st.AirSteps=0;e.Driver.Delta=e.Driver.DeltaTarget=0f;}
  static float Flat(Vector3 v){v.y=0;return v.magnitude;}
  static Vector3 Flat3(Vector3 v){v.y=0;return v;}
 }
}
