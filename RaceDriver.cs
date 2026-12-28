using System;
using System.Collections.Generic;
using UnityEngine;
namespace CitiesStreetRacing {
 // The racing driver (engine v4; v5 2026-10-30, user: "they can make mistakes, like braking too late, or turning less,
 // bumping into each other from time to time ... nitro ... if they aren't careful, they can boost their speed at the
 // wrong time ... make the racers INCREDIBLY smart for avoiding cars, if they need to slow down, swerve, or drift/turn a
 // certain way to avoid cars while coming around a corner"). Drives the car (VehiclePhysics.cs) with the steering
 // wheel and pedals only.
 // - Knows its car: how hard it can corner and brake; plans a speed for every metre of the course (corner speeds from
 //   the racing line, braking points back from each corner, grip shared between braking and turning).
 // - Steering follows the racing line (moved across for traffic) by its curvature a moment ahead; counter-steers slides.
 // - Traffic: every step it tries ~15 places across the road with 4 ways to drive there (on the plan, hold the speed,
 //   ease off, brake hard), rolls each forward 2.6-4 s against where every car will be (racers along the racing line,
 //   traffic along its own way, crossing cars sweeping across) and takes the cheapest: no contact first, then speed,
 //   then staying near the line. A hit that still looks close makes it urgent: harder braking, a sharper swerve (the car
 //   may slide into it, a drifter will).
 // - Mistakes, more for the less skilled, the aggressive, under pressure, when damaged and after an earlier mistake:
 //   braking too late, turning in too little or too early, too much throttle out of a bend, misjudging a gap, banging
 //   doors with a rival, a moment's lost focus, nitro fired too close to a corner. The physics decides what happens.
 // - Nitro: seconds of boost in a tank, refilled by drifting, slipstreaming and near misses; fired on a straight long
 //   enough to boost and still brake, let go before the braking point (unless it is a mistake).
 public enum Mistake {None,LateBraking,Understeer,EarlyTurnIn,ExitOversteer,GapMisjudge,Bump,Distracted,NitroMisuse}
 // v7: the driver's character (League.PersonaFor): rookies are nervy and slower, veterans steady, hotheads push and
 // hold grudges, clean racers never lean on anyone, dirty ones do it on purpose, drifters hang the tail out.
 public enum Persona {Racer,Rookie,Veteran,Hothead,Clean,Dirty,Drifter}
 public struct Obstacle {public float S,Lat,LatVel,Along,Half,HalfLen,Delta;public bool Racer,Maybe;public ushort Id;public int Team;public ushort BattleOn;public byte BattlePlan;public float BattleLat;} // v13: a racer's battle (whom it's fighting, its plan, the line it wants) - the one ahead sees it coming // Delta: a racer's offset from the racing line; Maybe: a car waiting to pull out (it might)
 public sealed class DriverState {
  public float[] Profile;public float Brake,Us,MarginLat=.93f,MarginBrake=.9f,Effort=1f,Skill=1f,Aggression=.5f;public bool Drifter;
  public float S,Lat,Delta,DeltaTarget,VTraffic=99f,Blocked,Launch;public int Think;public bool Free=true,Finished,Away,Mine; /* (Mine: the player's own, it stops soon behind the line) */
  // controller gains (tuned in the bench)
  public float Preview=.15f,D0=5f,D1=.45f,Zeta=.85f,Kr=.1f,Kb=.7f,SlipDead=.08f,Tau=.3f,Anticipate=.25f,ShiftRate=3f;
  public int Gaps,Waits;
  // race state: seconds since the flare; the car's health (0..1, RaceEngine); how close an unavoidable-looking hit is
  // (0..1); sideways speed on the course; in a slipstream
  public float Clock,Health=1f,Urgency,LatVel;public bool Draft;
  // a race flag's pace limit, m/s (Race Day venues under Race Lab's yellow, safety car or red flag: RaceWay.EngineStep)
  public float Cap=float.MaxValue;
  // the driver's head: steadiness (drops after a mistake, comes back), what's going on around
  public float Composure=.8f,ComposureBase=.8f,Pressure;public uint Seed=2463534242u;
  public Mistake Error;public float ErrorUntil,ErrorStrength;public int Mistakes;public string LastError="";public float LastErrorAt=-99f;
  // nitro: seconds of boost in the tank
  public float NitroTank,NitroCapacity=4f,Burnt;public bool NitroOn;public int Boosts,NearMisses;
  // for the look-ahead: sideways grip and acceleration this car has (m/s^2)
  public float LatGrip=8f,AccEst=4f;
  // stuck (no headway): how long, the furthest it got, and backing out (seconds left, which way the wheel is turned)
  public float Stuck,ProgressS,Reversing,EscapeSteer;
  // a grudge: the racer who last punted this one (and until when this driver wants them back)
  public ushort Grudge;public float GrudgeUntil;
  // v6 race craft: a launch (boost or bog, until), the slipstream slingshot, a dive up the inside (which side), nitro
  // heat (over 1 overheated, past 1.25 blown), the pull of bent steering, the winner's donuts, aggression right now
  // (revenge, a rival close), this car's id and its rival in the race
  public float LaunchUntil,LaunchPower=1f,SlingUntil,DraftTime,AttackUntil,Heat,Pull,DonutUntil,AggressionNow=.5f;public int AttackSide=1,DonutDir=1;
  public bool Overheated,Blown,JumpStart,Avenging;public ushort Id,Rival;
  // v7: a handbrake pull (seconds left) and its cooldown, the character and its pace, track knowledge (laps learnt), a
  // team (0 none: teammates don't attack, cover or bump each other), a rolling start (pace speed until this far along),
  // a drift battle, headlight flashes to pass (when, how many), handbrake turns made
  // v8: how this driver drifts (Styles: 0 grip, 1 power-over, 2 feint, 3 clutch kick, 4 handbrake, 5 lift-off), the
  // slide it holds (rad, where it lifts), how hard it powers the slide, how sharply it catches it; a feint, a kick or a
  // lift under way (s left) and the cooldown between tricks
  public int Style;public float SlideAngle=.3f,SlideFeel=1.12f,SlideCatch=1f,Flick,FlickDir,Kick,Lift,TrickCool;
  // v8 reckless racing: leaning on a rival door to door, tapping the car ahead, a committed pass (until when, who, side)
  public float LeanUntil,TapUntil,PassUntil,PassCool;public ushort LeanOn,TapOn;public int PassSide=1;
  public bool Alone,Spinning;public int Spins;public float Landing,Catch,Handbrake,HandbrakeCool,Pace=1f,Risk=1f,Knowledge=1f,PaceUntil=-1f,FlashAt=-99f;public Persona Persona;public int Team,Flashes,Handbrakes;public bool DriftBattle;
  // v9: where it crossed the line, the winner's donuts still to come (s); a loose moment (grip front/rear at its peak, s
  // left of it, its length, a twitch to give, shown); moments had; the kerb and verge open to turn round after a spin (s
  // left), turn-rounds made; nobody still racing close behind (the winner's donuts); the slide held right now (rad)
  public float FinishS=-1f,DonutFor,LooseF=1f,LooseR=1f,LooseFor,LooseLen=1f,LooseKick,Escape,Hang;public int Moments,Escapes;public bool ClearBehind=true,LoosePopped;
  // v9 turning round (a three-point turn): which way round (-1 left, +1 right, 0 not turning), the forward leg (s left)
  public int TurnDir;public float TurnFwd,TurnTime;public bool BackBlocked,FrontBlocked,WrongWay; // something within 6 m of the tail / the nose (turning round)
  // v11 police in pursuit: a unit (Police), the car it chases (Target), its part in the chase (Role: 0 lead, 1 flank,
  // 2+ interceptor), its tactic this step, which side it works (PIT, shove), where it means to be and how fast, the
  // cool-down after a PIT or shove
  public bool Police,AttackOn;public ushort Target;public int Role,Tactic,PitSide,ShoveSide;public float AttackLat,AttackSpeed,PitCool;
  // where the target is on the unit's own course (RaceEngine.Aim: past what the planner sees, and while the unit is
  // still on its way to the target's road), across it, its speed; a unit past a stopped target backs up to its nose
  public float TargetS,TargetLat,TargetV;public bool TargetKnown,BackUp;
  // v13: the car's handling (its rolled stat, 0-1: mistakes come easier in a car that handles badly); the slipstream
  // (0-1: how deep in the tow, by distance and how square behind) and the dirty air it brings; damage the engine sets
  // (engine and steering, 0-1: less power, a pull); a limp speed (a wheel on its rim, m/s); a PIT or shove under way
  // (1 PIT, 2 shove: pushing until when, on which side of the target); a trail of brake into a bend (until when)
  public float Handling=.6f,DraftStrength,DirtyAir,EngineDmg,SteerDmg,Limp=float.MaxValue,PushUntil,TrailUntil;public int MemBin=-1,MemSteps,MemBend;public float MemSlip,MemKnock,MemPush,MemSlide,MemShort;public bool MemSpun;public float CloseUntil=-1f;public HashSet<ushort> SeenNow,SeenBefore;public List<Obstacle> SeesList;public bool Civil; /* v15: a city car on the engine: no battles, rough stuff or mistakes */public Mind Mind;public float MindPace=1f,MindLat,MindCap=float.MaxValue,NitroWant=1f; /* v14 RaceMind: its feelings and choices, and what they ask of the driving */public float SlipPrev,SlipRate,DriftHold,DriftNow,DriftLongest,DriftTotal; /* v14 drifting: the slide's rate, held through an S, how long */ /* v14 TrackMemory: the stretch I'm in and what happened in it */ public int PushKind,PushSide;
  // v13 battles for a position: the rival just ahead this driver fights (0 none), for how long, the plan (1 pass, 2
  // switchback, 3 tap push), until when, which side, the line it wants; defending: the line to hold and until when, the
  // last move (one per straight for a pro), pushing on to stay in front of a tap push (until when); a professional (Race
  // Day: tap pushes rare); a push under way on whom, and how hard (a racer's tap is lighter than a police PIT)
  public StreetRacer Street; /* v24: a street racer's habits and what it may use of the throttle (StreetRacers.cs); null: a sporting driver */
  public ushort BattleWith,PushOn;public float BattleTime,BattleUntil,BattleLat,DefendLat,DefendUntil,LastDefend=-99f,EvadeUntil,PushScale=1f;public int BattlePlan,BattleSide;public bool Pro,Human; /* (Human: the player drives - no battle plans of its own) */public float HuntUntil; // (closing up on it: a touch more pace)
  public bool Hunted; // v17: a racer of a police chase run - it drives like one who is hunted (RaceMind; only RaceEngine.Hunted sets it)
  public float Rand(){uint x=Seed;x^=x<<13;x^=x>>17;x^=x<<5;Seed=x==0?1u:x;return (Seed&0xFFFFFF)/16777216f;}
 }
 public static partial class RaceDriver {
  public const float Margin=.45f,Squeeze=.12f;
  public static volatile float MistakeLevel=1f;public static volatile bool NitroEnabled=true; // panel settings
  public static volatile float Wet; // rain 0-1 (RaceEngine): less grip, longer braking, more mistakes
  // ---- v15 smaller touches (user: "the 5 improvements": the driver's reaction time and imprecision, the night) ----
  public static volatile float Dark; // night 0-1 (RaceEngine, from the game's day and night; bench SR_NIGHT=1)
  public static volatile bool Touches15=true;public static int Touch15Off; // panel/bench (SR_NOTOUCH15=1; SR_TOUCHOFF15 bits 1 sight and reaction, 2 imprecision)
  // How far ahead a driver sees the road's traffic: 170 m by day, the headlights' 90 m at night, less again on a wet
  // road (the spray)
  public static float Sight(){return Mathf.Lerp(170f,90f,Dark)*(1f-.25f*Wet);}
  // What the driver has seen: what is past its sight isn't there for it yet; and a car that has just come into view is
  // noticed a step late now and then - by the driver's reaction time (0.2 s for the best racers to 0.55 s for the
  // slowest, 0.3 s more for an ordinary driver), the part of it past the half step the plan itself already waits. Once
  // noticed it stays noticed (a missed car is seen at the next step for sure).
  static List<Obstacle> Sees(DriverState d,List<Obstacle> obs){if(!Touches15||(Touch15Off&1)!=0||obs.Count==0)return obs;
   float sight=Sight(),sn=Mathf.Clamp01((d.Skill-.9f)/.1f),react=.2f+.35f*(1f-sn)+(d.Civil?.3f:0f),p=Mathf.Clamp01((react-.29f)/CarPhysics.StepSeconds);
   if(d.SeenNow==null){d.SeenNow=new HashSet<ushort>();d.SeenBefore=new HashSet<ushort>();d.SeesList=new List<Obstacle>();}
   HashSet<ushort> t=d.SeenBefore;d.SeenBefore=d.SeenNow;d.SeenNow=t;t.Clear();List<Obstacle> o=d.SeesList;o.Clear();
   foreach(Obstacle ob in obs){float ahead=ob.S-d.S;if(ahead>sight)continue;if(ahead>-5f&&ahead<25f&&Math.Abs(ob.Lat-d.Lat)<3.5f)d.CloseUntil=d.Clock+1.4f; /* (a car close by: all attention, no wobble) */
    if(ob.Id!=0){bool fresh=!d.SeenBefore.Contains(ob.Id);d.SeenNow.Add(ob.Id);if(fresh&&ahead>6f&&p>0f&&d.Rand()<p){Late++;continue;}}
    o.Add(ob);}
   return o;}
  public static int Late; // cars noticed a step late (bench)
  public static volatile bool HandbrakeTurns=true; // panel: drifters swing into hairpins on the handbrake
  // panel (v8): 0 clean racing, 1 the v7 drivers, 2 wild - leaning on rivals, tapping the car ahead, forcing passes,
  // closer passes, later braking, faster in the bends
  public static volatile float Reckless=1.5f;
  public static volatile int Leans,Taps,Passes; // reckless moves made (the bench and the panel)
  public static volatile bool CatchAssist=true; // the bench can turn the early catch off (SR_NOCATCH=1)
  // panel (v9; user: "Give the racer physics more freedom, like being able to have handling issues or drift hard around a
  // corner depending on the racers speed"): 0 planted (as v8), 1 the default, 2 wild
  public static volatile float Freedom=1f;public static volatile int Moments,Escapes;
  public const float EscapeRoom=4.5f; // past the kerb a car turning round after a spin may use (m)
  public static volatile bool TurnRounds=true; // the bench can turn the three-point turns off (SR_NOTURN=1)
  public const float RunOut=30f; // past the line a finisher rolls on before it pulls up (m)
  public static readonly string[] Styles={"grip","power-over","feint","clutch kick","handbrake","lift-off"};
  internal static float WildNow{get{return Wild;}}static float Wild{get{return Mathf.Clamp(Reckless,0f,2f)-1f;}}
  // A drift style, a slide angle and a feel of its own: the drifters don't all drift alike.
  public static volatile bool DriftPredict=true; // v14 drifting: the predicted slide, the throttle holding the angle, linked drifts (bench SR_NODRIFT2=1: off)
  public static volatile bool DriftStyles=true; // the bench can turn them off (SR_NOSTYLE=1)
  // (the feint only on a car that can carry it: ABS and decent rear grip - a loose car without ABS spun every time)
  public static void Slides(DriverState d,CarSetup c){if(d.Style!=0||!DriftStyles)return;d.Style=1+Math.Min(4,(int)(d.Rand()*5f));if(d.Style==2&&(c==null||!c.Abs||c.MuR<1.05f))d.Style=1;d.SlideAngle=.3f+.22f*d.Rand();d.SlideFeel=1.06f+.16f*d.Rand();d.SlideCatch=.95f+.4f*d.Rand();}
  public static volatile int HandbrakePulls; // all of them (the bench prints it)
  // Plan this car's speed over the course (m/s per point, no top-speed cap: the controller caps it live).
  public static void Prepare(DriverState d,CarSetup c,RaceCourse k,RacerStats rs,float skill,uint seed=0){
   d.Skill=skill;d.Aggression=rs!=null?rs.Aggression:.5f;d.Handling=rs!=null?Mathf.Clamp01(rs.Handling):.6f;d.Drifter=rs!=null&&rs.Drift>.65f&&c.Drive==Drivetrain.Rear&&!c.Traction;
   d.Seed=seed!=0?seed:(uint)(skill*1e6f)^(uint)(d.Aggression*7919f)^2463534242u;d.Rand();
   float sn=Mathf.Clamp01((skill-.9f)/.1f);d.MarginLat=.84f+.07f*sn+.04f*d.Aggression;d.MarginBrake=.84f+.07f*sn+.05f*(rs!=null?rs.Brakes:.5f);
   float wet=Mathf.Clamp01(Wet);d.MarginLat*=1f-.2f*wet;d.MarginBrake*=1f-.22f*wet;d.AggressionNow=d.Aggression; // in the wet the plan backs off
   float wild=Wild;d.MarginLat*=1f+.025f*wild;d.MarginBrake*=1f+.04f*wild; // reckless: closer to the limit in the bends, later on the brakes
   if(!c.Abs)d.MarginBrake*=.9f; // no ABS: brakes earlier and softer (a locked rear in a bend spins the car)
   d.ComposureBase=d.Composure=Mathf.Clamp(.5f+.3f*sn+.15f*(1f-d.Aggression)+.1f*d.Rand(),.4f,1f);
   d.Pull=(d.Rand()<.5f?-1f:1f)*(.015f+.02f*d.Rand());d.DonutDir=d.Rand()<.5f?-1:1;d.JumpStart=d.Rand()<.025f*(.5f+d.Aggression);
   int cls=rs!=null?Mathf.Clamp(rs.Class,0,3):0;d.NitroCapacity=new[]{3f,5f,4f,6f}[cls]*(.85f+.3f*d.Rand());d.NitroTank=d.NitroCapacity*.6f;
   if(d.Drifter)Slides(d,c);
   Replan(d,c,k);}
  // The speed plan for a course (v13: on its own, for a racer that takes another way round at a new lap).
  public static void Replan(DriverState d,CarSetup c,RaceCourse k){float wet=Mathf.Clamp01(Wet);
   d.Brake=CarPhysics.BrakeLimit(c);d.Us=CarPhysics.Understeer(c);
   float[] lat=new float[9];for(int i=0;i<lat.Length;i++)lat[i]=CarPhysics.LateralLimit(c,i*5f);
   d.LatGrip=Lat(lat,15f)*.9f*(1f-.2f*wet);d.AccEst=Math.Min(c.LowForce,c.Power/12f)/c.Mass*.85f;
   int n=k.Count;float[] v=new float[n];TrackMemory mem=TrackMemory.Learning?TrackMemory.For(k):null; /* v14: what the racers learned about this course */
   // (v12: on dirt the plan counts the grip the surface leaves - DirtGrip, gravel tyres RallyGrip)
   for(int i=0;i<n;i++){float kap=Math.Abs(k.K[i]);if(kap<1e-4f){v[i]=99f;continue;}float sg=SurfaceGrip(k,i,c),g=Lat(lat,20f);float vi=Mathf.Sqrt(g*d.MarginLat*sg/kap);vi=Mathf.Sqrt(Lat(lat,vi)*d.MarginLat*Fast(vi)*sg/kap);if(mem!=null)vi*=mem.SpeedAt(k.S[i]);v[i]=Math.Min(99f,vi);}
   if(k.Soft!=null)for(int i=0;i<n;i++)if(k.Soft[i])v[i]=Math.Min(v[i],SoftTop(SurfaceGrip(k,i,c)));
   for(int i=n-2;i>=0;i--){float sg=SurfaceGrip(k,i,c),ds=Math.Max(0f,k.S[i+1]-k.S[i]),ay=v[i+1]*v[i+1]*Math.Abs(k.K[i]),cap=Math.Max(1f,Lat(lat,v[i+1])*d.MarginLat*sg),share=Mathf.Sqrt(Math.Max(.15f,1f-(ay/cap)*(ay/cap)));
    float g=k.Grade[i],avail=Math.Max(1f,d.Brake*d.MarginBrake*share*sg+CarPhysics.G*g/Mathf.Sqrt(1f+g*g)*CarPhysics.Hills);v[i]=Math.Min(v[i],Mathf.Sqrt(v[i+1]*v[i+1]+2f*avail*ds));}
   d.Profile=v;}
  // The grip the surface at course point i leaves this car (1 on tarmac).
  public static float SoftTop(float grip){return Mathf.Clamp(25f+30f*(grip-.6f),17f,30f);}
  internal static float SurfaceGrip(RaceCourse k,int i,CarSetup c){return k.Soft!=null&&i<k.Soft.Length&&k.Soft[i]?.9f*CarPhysics.LooseGrip(c,RaceCourse.GrassGrip*(1f-.2f*Mathf.Clamp01(Wet)),true):k.Dirt!=null&&i<k.Dirt.Length&&k.Dirt[i]?CarPhysics.LooseGrip(c,RaceCourse.DirtGrip,true):1f;} // (v13: the car's own tyres on dirt: CarSetup.Loose)
  // The driver's character, once the plan is made (League.PersonaFor picks it).
  public static void Character(DriverState d,CarSetup c,Persona p){d.Persona=p;
   switch(p){
    case Persona.Rookie:d.Pace=.97f;d.Risk=1.5f;d.ComposureBase=d.Composure=Math.Max(.3f,d.Composure-.12f);break;
    case Persona.Veteran:d.Pace=1f;d.Risk=.6f;d.ComposureBase=d.Composure=Math.Min(1f,d.Composure+.1f);break;
    case Persona.Hothead:d.Pace=1.01f;d.Risk=1.3f;d.Aggression=Math.Min(1f,d.Aggression+.2f);break;
    case Persona.Clean:d.Pace=.99f;d.Risk=.8f;d.Aggression=Math.Max(0f,d.Aggression-.15f);break;
    case Persona.Dirty:d.Risk=1.1f;d.Aggression=Math.Min(1f,d.Aggression+.15f);break;
    case Persona.Drifter:if(c.Drive!=Drivetrain.Front){d.Drifter=true;c.Traction=false;c.Diff=Math.Max(c.Diff,3f);Slides(d,c);}break;}
   d.AggressionNow=d.Aggression;}
  public static string Name(Persona p){switch(p){case Persona.Rookie:return "rookie";case Persona.Veteran:return "veteran";case Persona.Hothead:return "hothead";case Persona.Clean:return "clean racer";case Persona.Dirty:return "dirty racer";case Persona.Drifter:return "drifter";}return "racer";}
  public const float PaceSpeed=10f; // a rolling start's pace speed (m/s)
  static bool Mate(DriverState d,Obstacle o){return d.Team!=0&&o.Team==d.Team;}
  // Where across the road something will be in t seconds: a racer keeps to its offset from the racing line (round the
  // bends with it), anything else carries on sideways as it goes.
  static float Later(RaceCourse k,int h,Obstacle o,float t){if(!o.Racer)return o.Lat+o.LatVel*t;int j=k.At(h,o.S+Math.Max(0f,o.Along)*t);return Mathf.Lerp(o.Lat,Mathf.Clamp(k.O[j]+o.Delta,k.Lo[j],k.Hi[j]),Mathf.Clamp01(t/1.5f));} // from where it is, onto its line
  // In a fast bend a driver keeps more in hand (up to 12% of the grip from 28 m/s): at the v8 speeds the tail snapped
  // round on the way into the quick bends. v9: with more freedom they keep less back (Freedom 1: 6%, 2: none) and the
  // car moves around under them (Loose, the slides they hold).
  static float Fast(float v){float x=Mathf.Clamp01((v-14f)/14f);return 1f-.12f*x+.06f*Mathf.Clamp(Freedom,0f,2f)*x;}
  static float Lat(float[] t,float v){float x=Mathf.Clamp(v/5f,0f,t.Length-1.001f);int i=(int)x;return Mathf.Lerp(t[i],t[i+1],x-i);}
  // Power and top speed for this step: nitro, slipstream, and a damaged engine (RaceEngine sets Health).
  // (v13: on top of the car's health as before, the engine's own damage - RaceEngine's parts - takes up to 30% more
  // of the power; the tow by how deep the car is in it)
  public static void Boost(DriverState d,CarState st){float hp=d.Health,engine=(hp>=.6f?1f:hp>=.3f?Mathf.Lerp(.82f,1f,(hp-.3f)/.3f):Mathf.Lerp(.55f,.82f,hp/.3f))*(1f-.3f*Mathf.Clamp01(d.EngineDmg));
   st.PowerFactor=(d.NitroOn?1.6f:1f)*engine;st.TopFactor=(d.NitroOn?1.25f:1f)*(1f+(NfsRules.DraftBoost-1f)*d.DraftStrength)*(hp>=.4f?1f:Mathf.Lerp(.8f,1f,hp/.4f));st.Slipstream=d.DraftStrength;st.DirtyAir=d.DirtyAir;
   if(d.Street!=null){float t=d.Street.Throttle;st.PowerFactor*=t;st.TopFactor*=Mathf.Pow(t,1f/3f);} // v24 (what the air leaves of the top speed at that power)
   if(d.Clock<d.LaunchUntil)st.PowerFactor*=d.LaunchPower;
   if(d.Clock<d.SlingUntil){st.PowerFactor*=1.12f;st.TopFactor*=1.05f;}
   // nitro heats the engine (misused, faster): overheated it loses power and can't boost until it cools; past 1.25 it blows
   d.Heat=Math.Max(0f,d.Heat+(d.Human?Mathf.Lerp(-.035f,.075f,d.Burnt/CarPhysics.StepSeconds):d.NitroOn?(d.Error==Mistake.NitroMisuse?.11f:.075f):-.035f));d.Burnt=0f;
   if(d.Heat>1f&&!d.Overheated){d.Overheated=true;if(d.NitroOn)Kick(st,false);d.NitroOn=false;RaceNews.Add(d.Id,0,NewsKind.Overheat);}
   if(d.Overheated){st.PowerFactor*=.75f;if(d.Heat<.5f)d.Overheated=false;}
   if(d.Heat>1.25f&&!d.Blown){d.Blown=true;RaceNews.Add(d.Id,0,NewsKind.BlownEngine);}}

  // ---- once per step ----
  public static void Plan(DriverState d,CarSetup c,CarState st,RaceCourse k,List<Obstacle> obs){
   float dt=CarPhysics.StepSeconds,me=d.S;d.Clock+=dt;CarPhysics.Tick(c,st); // (v13: the fuel's weight, the hydraulics)
   obs=Sees(d,obs); // v15: what the driver has seen (sight, reaction)
   d.Knowledge=k.Closed&&k.LapLength>1f?1f+.008f*Math.Min(3f,(float)Math.Floor(Math.Max(0f,d.S)/k.LapLength)):1f; // a lap learnt: a touch quicker (3 laps at most)
   // rivals close by (pressure), a slipstream. v13: the tow is a cone behind each car - deepest close and square behind,
   // widening and fading out to 30 m (DraftStrength: less drag); within 15 m in a bend its dirty air costs front downforce
   d.Pressure=1f-d.Health;d.Draft=false;d.DraftStrength=0f;d.DirtyAir=0f;
   foreach(Obstacle o in obs){float ahead=o.S-me;if(o.Racer&&ahead>-12f&&ahead<12f)d.Pressure=Math.Max(d.Pressure,1f-Math.Abs(ahead)/12f);
    if(o.Racer&&ahead>2f&&ahead<30f&&o.Along>8f){float cone=o.Half*.7f+.045f*ahead,off=Math.Abs(o.Lat-d.Lat);if(off<cone){float s=(1f-off/cone)*(ahead<6f?1f:1f-(ahead-6f)/24f);if(s>d.DraftStrength)d.DraftStrength=s;if(ahead<15f&&Math.Abs(k.K[Mathf.Clamp(st.Hint,0,k.Count-1)])>1f/120f)d.DirtyAir=Math.Max(d.DirtyAir,s);}}}
   d.Draft=d.DraftStrength>.2f; // (racers only, as before: in traffic a tow off every car had them tailgating)
   d.Composure=Math.Min(d.ComposureBase,d.Composure+.015f*dt);
   // the slipstream slingshot: out of a long tow with the car still just ahead, a burst
   if(d.Draft)d.DraftTime+=dt;else{if(d.DraftTime>1.1f&&RivalAhead(obs,me,3f,18f))d.SlingUntil=d.Clock+1.6f;d.DraftTime=0f;}
   // revenge on the driver who punted this one; a rival close by: harder
   float wild=Wild;d.AggressionNow=Mathf.Clamp01(d.Aggression+.2f*wild);if(d.Clock>=d.GrudgeUntil)d.Avenging=false;
   foreach(Obstacle o in obs){if(!o.Racer||o.Id==0||Mate(d,o))continue;float ahead=o.S-me;if(ahead<-6f||ahead>30f)continue;
    if(o.Id==d.Grudge&&d.Clock<d.GrudgeUntil){d.AggressionNow=Math.Min(1f,d.AggressionNow+.35f);if(!d.Avenging){d.Avenging=true;RaceNews.Add(d.Id,o.Id,NewsKind.Revenge);}}
    else if(o.Id==d.Rival)d.AggressionNow=Math.Min(1f,d.AggressionNow+.15f);}
   RaceMind.Think(d,c,st,k,obs); // v14: what it feels and what it chooses to do now
   // a dive up the inside: an aggressive driver right behind a rival with a braking zone coming
   if(d.AggressionNow>.6f-.15f*wild&&d.Clock>=d.AttackUntil+4f-1.5f*Math.Max(0f,wild)&&st.U>8f){float uu=st.U;int bj=k.At(st.Hint,me+uu*1.6f+20f);
    if(d.Profile[bj]<uu*.8f)foreach(Obstacle o in obs){if(!o.Racer||Mate(d,o))continue;float ahead=o.S-me;if(ahead>3f&&ahead<11f&&Math.Abs(o.Lat-d.Lat)<2.4f&&o.Along<uu+1f){d.AttackUntil=d.Clock+2.2f;d.AttackSide=k.K[bj]>=0f?1:-1;RaceNews.Add(d.Id,o.Id,NewsKind.Divebomb);break;}}}
   if(!d.Police&&!d.Civil)Rough(d,c,st,k,obs,wild); // (a unit has its own ways with the car it chases: Pursue)
   if(!d.Police&&!d.Human&&!d.Civil)Battle(d,c,st,k,obs);
   if(d.Error!=Mistake.None&&d.Clock>=d.ErrorUntil)d.Error=Mistake.None;
   if(!d.Civil)Mistakes(d,c,st,k,obs);
   Loose(d,c,st,k);
   List<Obstacle> around=obs;if(d.Police){Pursue(d,c,st,k,obs);around=policeObs;} // a unit doesn't steer round the car it chases
   if(d.Error!=Mistake.Distracted)Avoid(d,c,st,k,around); // lost focus: the old plan, a moment too long
   if(d.Police)Attack(d,c,st,k);
   // stuck, getting nowhere for a few seconds (nose to nose with something with no way round, or spun round and facing
   // across the road against the kerb): back out, the wheel turned so the nose swings to the open side, or back round
   // to face down the road (longer the further round it is). Sideways, "behind" is across the road: no check.
   // v9 (user: on a tight road a spun racer seems "stuck trying to back up and forward to get unstuck ... letting them
   // back up or go forward over the road on to the curb or in the grass so they can get back on the road ... will keep
   // them from blocking the race road"): turning round, the kerb and the verge past it are open to them (Walls: EscapeRoom
   // more) - backing out and driving back onto the road both; and to any car sitting across the road, slow
   if(d.Escape>0f)d.Escape-=dt;if(st.ThingTouch>0f)st.ThingTouch=Math.Max(0f,st.ThingTouch-dt);
   {int eh=Mathf.Clamp(st.Hint,0,k.Count-1);float eyaw=Mathf.Atan2(Vector3.Dot(st.Fw,k.R[eh]),Vector3.Dot(st.Fw,k.D[eh]));if(Math.Abs(eyaw)>.9f&&st.U<5f&&!d.Finished&&d.Launch<=0f)d.Escape=Math.Max(d.Escape,1.2f);
    // facing more than 100 degrees the wrong way and slow: turn round now (it used to drive off the wrong way first)
    d.WrongWay=Math.Abs(eyaw)>1.75f&&!d.Finished&&d.Launch<=0f; // facing more than 100 degrees back up the road (v10)
    if(TurnRounds&&d.TurnDir==0&&Math.Abs(eyaw)>1.75f&&st.U<8f&&!d.Finished&&d.Launch<=0f&&d.Reversing<=0f){d.TurnDir=TurnWay(eyaw,d.Lat);d.Reversing=1.6f;d.TurnTime=0f;d.Escape=Math.Max(d.Escape,5f);d.Escapes++;Escapes++;
     // v13: a police unit turning back after a racer, with the room for it - one sweep round, forward (a U-turn), not
     // a three-point turn: towards the side with more road (facing back, steering left sweeps it to the right)
     if(d.Police&&UTurnRoom(c,k,eh)){float lo2=k.Lo[eh],hi2=k.Hi[eh];d.TurnDir=hi2-d.Lat>=d.Lat-lo2?-1:1;if(Mathf.Cos(eyaw)>0f)d.TurnDir=-d.TurnDir;d.Reversing=0f;d.TurnFwd=4f;}}
    // going down the road at a pace is progress, wherever it got to before (a car that slid back and drove on was
    // taken for stuck and backed up again)
    if(Vector3.Dot(st.Velocity,k.D[eh])>3f){d.ProgressS=d.S;d.Stuck=0f;}
    // turning round: anything right behind the tail or in front of the nose, in the car's own frame (it may face any way)
    d.BackBlocked=d.FrontBlocked=false;if(d.TurnDir!=0)foreach(Obstacle o in obs){if(Math.Abs(o.S-d.S)>16f)continue;int oj=k.At(eh,o.S);Vector3 op=k.C[oj]+k.R[oj]*o.Lat-st.Pos;op.y=0f;
     float ax=Vector3.Dot(op,st.Fw),ay=Vector3.Dot(op,st.Rt),reach=c.HalfLength+6f+o.HalfLen;if(Math.Abs(ay)>c.HalfWidth+o.Half+.6f)continue;if(ax<0f&&ax>-reach)d.BackBlocked=true;else if(ax>0f&&ax<reach)d.FrontBlocked=true;}}
   if(d.S>d.ProgressS+2f||d.Finished||d.Launch>0f||d.Reversing>0f||d.TurnFwd>0f){d.ProgressS=Math.Max(d.ProgressS,d.S);d.Stuck=0f;}
   else{d.Stuck+=dt;int hh=st.Hint;float yaw=Mathf.Atan2(Vector3.Dot(st.Fw,k.R[hh]),Vector3.Dot(st.Fw,k.D[hh]));bool across=Math.Abs(yaw)>.8f;
    // v15 nav: nose against a post, a tree or a parked car - back off it within a second, the nose swinging away from it
    // (it waited 3 s, backed out whichever way, drove into the same post again: "move forward for a moment ... then
    // sitting around")
    bool pinned=st.ThingTouch>0f&&st.ThingAlong>.5f&&st.U<1.5f&&!across;
    bool behind=false;if(!across)foreach(Obstacle o in obs){float back=me-o.S;if(back>0f&&back<8f+o.HalfLen&&Math.Abs(o.Lat-d.Lat)<c.HalfWidth+o.Half+.5f){behind=true;break;}} // only with room behind
    // facing across or back up the road: a three-point turn, one way round all through it (v9: the way round picked again
    // at each try flipped near 180 degrees, and driving forward out of it the line's correction - the sine of the angle -
    // was about nothing when facing straight back: they shuffled back and forth for half a minute)
    if(d.Stuck>(across?1.2f:pinned?.8f:3f)&&!behind){d.Stuck=0f;d.Reversing=1.4f+Math.Min(1.2f,.8f*Math.Abs(yaw));
     if(across&&TurnRounds){if(d.TurnDir==0){d.TurnDir=TurnWay(yaw,d.Lat);d.TurnTime=0f;}d.EscapeSteer=-d.TurnDir*c.SteerMax;}else d.EscapeSteer=pinned?-Math.Sign(Mathf.Clamp(k.O[hh]+d.DeltaTarget,k.Lo[hh],k.Hi[hh])-d.Lat+.001f)*c.SteerMax:(Math.Abs(yaw)>.5f?Math.Sign(yaw):-Math.Sign(d.DeltaTarget+.001f))*c.SteerMax; /* (pinned: backed out with the nose swinging toward where it wants to go - away from the post, or round it when the way on is past it - not straight back into it) */
     if(pinned)d.Reversing=Math.Max(d.Reversing,2f);d.Escape=d.Reversing+3.5f;d.Escapes++;Escapes++;}}
   if(!d.Police)Nitro(d,c,st,k,obs);}

  // ---- reckless racing (v8; user: "more reckless behavior with how they drive when they are near each other, like
  // bumping, trying to pass by the other car") ----
  // Door to door with a rival: lean on them for a second or so (the contact is free under 4 m/s). Right behind one on a
  // straight: tap their bumper (bump drafting). Stuck behind a slower one: pick a side and go for it.
  static void Rough(DriverState d,CarSetup c,CarState st,RaceCourse k,List<Obstacle> obs,float wild){
   if(wild<=0f||d.Finished||d.Launch>0f||st.U<8f||d.Error!=Mistake.None)return;float me=d.S,u=st.U,a=d.AggressionNow;
   foreach(Obstacle o in obs){if(!o.Racer||o.Id==0||Mate(d,o))continue;float ahead=o.S-me,side=Math.Abs(o.Lat-d.Lat)-c.HalfWidth-o.Half;
    if(d.Clock>=d.LeanUntil+3f&&Math.Abs(ahead)<3.5f&&side<1.4f&&d.Rand()<.35f*wild*a){d.LeanUntil=d.Clock+1.1f+.6f*d.Rand();d.LeanOn=o.Id;Leans++;Popups.Add(d.Id,"DOOR TO DOOR",3);return;}
    if(d.Clock>=d.PassCool&&ahead>4f&&ahead<16f&&Math.Abs(o.Lat-d.Lat)<1.6f&&o.Along<u+.5f&&d.Rand()<.15f*(1f+wild)){int j=k.At(st.Hint,me+ahead);float lo=k.Lo[j],hi=k.Hi[j];
     d.PassSide=hi-o.Lat>o.Lat-lo?1:-1;d.PassUntil=d.Clock+2.2f;d.PassCool=d.Clock+5f;Passes++;return;}}}
  static bool RivalAhead(List<Obstacle> obs,float me,float from,float to){foreach(Obstacle o in obs){if(!o.Racer)continue;float a=o.S-me;if(a>from&&a<to)return true;}return false;}

  // ---- mistakes ----
  static void Mistakes(DriverState d,CarSetup c,CarState st,RaceCourse k,List<Obstacle> obs){
   float u=Math.Max(0f,st.U);if(d.Error!=Mistake.None||MistakeLevel<=0f||u<6f||d.Launch>0f||d.Finished)return;
   // (v13; user: "make the physics good to where the AI can make mistakes depending on their handling and their
   // recklessness rather than a slider to decide"): a car that handles badly (its handling stat; no ABS, no traction
   // control, a nervous tail, tyres off their best temperature, damage) and a reckless driver (the Recklessness setting,
   // their aggression right now) slip more; a planted car and a careful driver less
   float handling=Mathf.Lerp(1.45f,.7f,d.Handling)*(c.Abs?1f:1.12f)*(c.Traction?.92f:1.1f)*(c.MuR<c.MuF*.95f?1.1f:1f)*(1f+2f*(1f-st.TempGrip))*(1f+.6f*Mathf.Clamp01(d.SteerDmg+d.EngineDmg*.3f));
   float reckless=.55f+.45f*Mathf.Clamp(Reckless,0f,2f);
   float sn=Mathf.Clamp01((d.Skill-.9f)/.1f),risk=MistakeLevel*(.008f+.035f*(1f-sn))*(.6f+.8f*d.AggressionNow)*(1f+1.5f*d.Pressure)*(1.5f-d.Composure)*(1f+Wet)*(d.Clock<d.AttackUntil?1.6f:1f)*d.Risk*handling*reckless/1.35f; // (/1.35: the average car and driver at the v12 rate)
   int h=st.Hint;float me=d.S;bool braking=d.Profile[k.At(h,me+u*1.6f)]<u*.88f;
   float kNow=Math.Abs(k.K[h]),kAhead=Math.Abs(k.K[k.At(h,me+u*.8f)]);bool exiting=kNow>1f/60f&&kAhead<kNow*.7f&&!braking;
   bool alongside=false,mate=false;foreach(Obstacle o in obs)if(o.Racer&&Math.Abs(o.S-me)<4.5f&&Math.Abs(o.Lat-d.Lat)<c.HalfWidth+o.Half+1.6f){alongside=true;mate=Mate(d,o);break;}
   float roll=d.Rand();
   if(braking&&roll<risk){float r=d.Rand();if(r<.5f)Err(d,Mistake.LateBraking,.08f+.12f*d.Rand(),2.4f,"braked too late");else if(r<.8f)Err(d,Mistake.Understeer,.5f+.5f*d.Rand(),2.6f,"turned in too little");else Err(d,Mistake.EarlyTurnIn,.5f+.5f*d.Rand(),2.2f,"turned in too early");return;}
   if(exiting&&roll<risk*(c.Drive==Drivetrain.Front?.3f:1f)){Err(d,Mistake.ExitOversteer,.5f+.5f*d.Rand(),1.4f,"too much throttle out of the bend");return;}
   if(alongside&&roll<risk*1.4f){if(!mate&&d.Persona!=Persona.Clean&&(d.Persona==Persona.Dirty||d.Aggression>.55f)&&d.Rand()<(d.Persona==Persona.Dirty?.8f:.5f))Err(d,Mistake.Bump,.6f+.4f*d.Rand(),1.6f,"banged doors with a rival");else Err(d,Mistake.GapMisjudge,.5f+.5f*d.Rand(),2.4f,"misjudged a gap");return;}
   if(roll<risk*.06f)Err(d,Mistake.Distracted,1f,.6f+.6f*d.Rand(),"lost focus for a moment");}
  static void Err(DriverState d,Mistake m,float strength,float seconds,string what){d.Error=m;d.ErrorStrength=strength;d.ErrorUntil=d.Clock+seconds;d.Mistakes++;d.LastError=what;d.LastErrorAt=d.Clock;d.Composure=Math.Max(.25f,d.Composure-.08f);}

  // ---- traffic: roll the options forward, take the cheapest ----
  static readonly List<Obstacle> near=new List<Obstacle>(); // sim thread only
  const int MaxNear=24;static float nearMe;static readonly Comparison<Obstacle> ByDistance=(a,b)=>Math.Abs(a.S-nearMe).CompareTo(Math.Abs(b.S-nearMe));
  static void Avoid(DriverState d,CarSetup c,CarState st,RaceCourse k,List<Obstacle> obs){
   float u=Math.Max(0f,st.U),me=d.S;int h=st.Hint;
   float ld=Mathf.Clamp(8f+u*1.3f,12f,48f);int ai=k.At(h,me+ld);float line=k.O[ai],lo=k.Lo[ai],hi=k.Hi[ai];
   float pref=d.Finished?(k.LeftHand?lo+.2f:hi-.2f):line; // across the line (v9): over to the kerb, off the racing line
   float horizon=Mathf.Clamp(2.4f+u*.06f,2.6f,4f),top=c.Vtop*st.TopFactor;
   d.VTraffic=99f;d.Urgency=0f;d.LatVel=Vector3.Dot(st.Velocity,k.R[h]);
   near.Clear();foreach(Obstacle o in obs){float ahead=o.S-me;if(ahead<-9f)continue;if(ahead>(u+Math.Max(0f,-o.Along))*horizon+15f)continue;near.Add(o);}
   if(near.Count>MaxNear){nearMe=me;near.Sort(ByDistance);near.RemoveRange(MaxNear,near.Count-MaxNear);} // (v13: up to 100 racers - the 24 nearest are what a driver can weigh up)
   float prevG=line+d.DeltaTarget;
   d.Alone=near.Count==0; // no car anywhere in the look-ahead (handbrake turns)
   if(near.Count==0&&!(ThinkAhead&&Ahead(d,c,k,h,me,u,obs))){d.DeltaTarget=Mathf.MoveTowards(d.DeltaTarget,pref-line,1.5f);d.Free=true;d.Blocked=Math.Max(0f,d.Blocked-2f*CarPhysics.StepSeconds);return;} // (v13: unless something stands on the line further on)
   float wild=Wild,clear=c.HalfWidth+(d.Blocked>3f?Squeeze:Margin*(1f-.35f*Math.Max(0f,wild)))-(d.Error==Mistake.GapMisjudge?.8f*d.ErrorStrength:0f);
   // a rival alongside to bang doors with (a mistake), a rival close behind to cover (the aggressive leader defends)
   float bumpLat=float.NaN,coverLat=float.NaN;
   // defending: a rival close behind with a braking zone coming - cover the inside (the aggressive also cover the side
   // they come up); attacking: dive to the inside; revenge: lean on them alongside
   int bend=k.At(h,me+u*1.4f+25f);float kb=k.K[bend];bool braking=d.Profile[bend]<u*.85f;
   foreach(Obstacle o in near){if(!o.Racer||Mate(d,o))continue;float ahead=o.S-me;if((d.Error==Mistake.Bump||d.Avenging&&o.Id==d.Grudge||d.Clock<d.LeanUntil&&o.Id==d.LeanOn)&&Math.Abs(ahead)<5f||d.Clock<d.TapUntil&&o.Id==d.TapOn&&ahead>0f&&ahead<14f)bumpLat=d.BattlePlan==3?d.BattleLat:o.Lat; // (v13 a tap push: the nose onto its rear corner)
    if(ahead<-1.5f&&ahead>-12f){if(braking&&d.AggressionNow>.35f&&Math.Abs(kb)>1f/80f)coverLat=kb>0f?hi*.6f:lo*.6f;else if(d.AggressionNow>.6f&&Math.Abs(o.Lat-d.Lat)>1.2f)coverLat=o.Lat;}}
   if(d.Clock<d.AttackUntil)coverLat=d.AttackSide>0?hi*.7f:lo*.7f;else if(d.Clock<d.PassUntil)coverLat=d.PassSide>0?hi*.75f:lo*.75f;
   // v13 a battle: going round the rival (its side, just clear of it); else holding a line against one behind
   bool going=(d.BattlePlan==1||d.BattlePlan==2)&&d.Clock<d.BattleUntil;if(going)coverLat=Mathf.Clamp(d.BattleLat,lo,hi);else if(d.BattlePlan==0&&d.Clock<d.DefendUntil)coverLat=Mathf.Clamp(d.DefendLat,lo,hi);
   // v13 thinking ahead (user: "make the racers smarter with getting around cars sooner and smoother ... when there's a car
   // crashed on the road, the racers should be able to think ahead and find a way around the car"): something standing
   // or crawling on my line further on than the look-ahead reaches (a wreck, a stalled car, one waiting to turn) - up to
   // 6 s or 220 m - picks a side with room (the one nearer my own line first) and pulls the plan over to it, more the nearer
   // it gets: by the time I'm there I'm already beside it, not swerving at the last moment
   float early=float.NaN,earlyW=0f;if(ThinkAhead){float reachE=Mathf.Clamp(u*6f+30f,40f,220f),bestA=float.MaxValue;
    foreach(Obstacle o in obs){if(Math.Abs(o.Along)>Math.Min(4f,u*.3f)||o.Racer&&o.Along>=2f)continue; /* (standing or crawling only: oncoming traffic has its own lane) */float ahead=o.S-me;if(ahead<6f||ahead>reachE||ahead>=bestA)continue;
     // (in my way on the racing line I'll be back on by then, or where I'm heading now: bench - judged only by the swing
     // out of a junction, a wreck 50 m on looked clear, then the car came back onto its line and met it)
     int oj=k.At(h,o.S);float onLine=k.O[oj],myLat=Mathf.Clamp(k.O[oj]+d.DeltaTarget,k.Lo[oj],k.Hi[oj]),gapNeed=o.Half+c.HalfWidth+.25f;if(Math.Abs(o.Lat-myLat)>gapNeed+.4f&&Math.Abs(o.Lat-onLine)>gapNeed+.4f)continue; // not in my way
     float clear2=o.Half+c.HalfWidth+.7f,right=o.Lat+clear2,left=o.Lat-clear2;bool okR=right<=k.Hi[oj]+.2f,okL=left>=k.Lo[oj]-.2f;if(!okR&&!okL)continue; // no way round: the planner brakes for it
     float side=okR&&okL?(Math.Abs(right-myLat)<=Math.Abs(left-myLat)?right:left):okR?right:left;bestA=ahead;early=Mathf.Clamp(side,k.Lo[oj],k.Hi[oj]);earlyW=Mathf.Clamp01(1.25f-ahead/reachE);}
    if(!float.IsNaN(early)){EarlyMoves++;pref=Mathf.Lerp(pref,early,Mathf.Clamp01(earlyW*1.6f));}} // (the line itself moves over, more the nearer it gets)
   Predict(d,k,h,horizon);bodyYaw=Mathf.Atan2(Vector3.Dot(st.Fw,k.R[h]),Vector3.Dot(st.Fw,k.D[h]));
   int lanes=Math.Max(1,(int)((hi-lo)/.6f));float best=float.MaxValue,bestG=prevG,bestHit=99f;int bestPolicy=0;
   for(int p=0;p<4;p++)for(int q=-2;q<=lanes;q++){
    float g=q==-2?pref:q==-1?Mathf.Clamp(prevG,lo,hi):Mathf.Lerp(lo,hi,q/(float)lanes),hit;
    float cost=Rollout(d,c,k,h,me,u,d.Lat,d.LatVel,g,p,horizon,top,clear,out hit)+PolicyCost[p]*(p==1?1f+Math.Max(0f,wild):1f)+(5f-2f*Math.Max(0f,wild))*Math.Abs(g-pref)+4f*Math.Abs(g-prevG); // reckless: less patience behind
    if(!float.IsNaN(coverLat))cost-=(going?10f:6f)*Math.Max(0f,1f-Math.Abs(g-coverLat)/3f);
    if(!float.IsNaN(early))cost-=8f*earlyW*Math.Max(0f,1f-Math.Abs(g-early)/2.5f); // (v13: round what stands ahead, early)
    if(!float.IsNaN(bumpLat))cost+=(d.Clock<d.LeanUntil||d.Clock<d.TapUntil?12f:4f)*Math.Abs(g-bumpLat);
    if(cost<best){best=cost;bestG=g;bestPolicy=p;bestHit=hit;}}
   if(!float.IsNaN(bumpLat))bestG=Mathf.Lerp(bestG,bumpLat,.5f*Math.Max(d.ErrorStrength,d.Clock<d.LeanUntil||d.Clock<d.TapUntil?.7f:0f)); // leaning on the rival
   if(d.BattlePlan==3&&d.Clock<d.TapUntil&&!float.IsNaN(bumpLat)){bestG=bumpLat;bestPolicy=0;bestHit=99f;} // (v13 a tap push: committed - the nose onto its rear corner)
   d.DeltaTarget=Mathf.Clamp(bestG-line,lo-line,hi-line);if(Math.Abs(d.DeltaTarget)>.3f)d.Gaps++;
   // pulling out to pass a racer 8-25 m ahead: a flash of the headlights first
   if(d.Clock-d.FlashAt>6f&&Math.Abs(bestG-prevG)>.8f)foreach(Obstacle o in near){if(!o.Racer)continue;float ahead=o.S-me;if(ahead>8f&&ahead<25f&&Math.Abs(o.Lat-d.Lat)<1.6f&&Math.Abs(o.Lat-bestG)>1.8f&&u>o.Along+1.5f){d.FlashAt=d.Clock;d.Flashes++;break;}}
   switch(bestPolicy){case 1:d.VTraffic=u;break;case 2:d.VTraffic=Math.Max(0f,u-.4f*d.Brake);break;case 3:d.VTraffic=0f;break;}
   // and whatever is ahead in the way of that path: the speed to stop behind it even if it brakes as hard as I can,
   // with a time gap (the look-ahead can't know when a car in front will brake)
   foreach(Obstacle o in near){float ahead=o.S-me;if(ahead<=0f)continue;float expect=Mathf.Lerp(d.Lat,bestG,Mathf.Clamp01(ahead/ld));
    if(Math.Abs(o.Lat-expect)<clear+o.Half-.2f){if(d.Clock<d.TapUntil&&o.Id==d.TapOn&&o.Racer){d.VTraffic=Math.Min(d.VTraffic,Math.Max(0f,o.Along)+2.5f);continue;} // a tap on the bumper: close at 2.5 m/s
     float vo=Math.Max(0f,o.Along*.95f);if(!o.Racer)vo=Math.Min(vo,BendSpeed(k,k.At(h,o.S+6f)));bool fight=o.Racer&&o.Id==d.BattleWith;float room=ahead-o.HalfLen-c.HalfLength-(fight?1f+.1f*u:3f+.3f*u), /* (v13: in a battle, right on its tail - in the tow) */safe=Mathf.Sqrt(Math.Max(0f,(fight?1f:.8f)*vo*vo+2f*d.Brake*(fight?.9f:.75f)*Math.Max(0f,room)));
     // going round it (the chosen line clears it) and not touching yet: creep on while steering out
     if(Math.Abs(o.Lat-bestG)>=c.HalfWidth+o.Half+.3f&&ahead>o.HalfLen+c.HalfLength+.5f)safe=Math.Max(safe,1.5f);d.VTraffic=Math.Min(d.VTraffic,safe);}}
   if(bestPolicy>=2)d.Waits++;
   // a hit still coming: swerve as sharply as the car turns (braking only when braking was the best way out)
   if(bestHit<99f)d.Urgency=Mathf.Clamp01(1.6f-bestHit);else if(bestPolicy==3)d.Urgency=.5f;
   d.Free=bestPolicy<=1&&bestHit>=99f;if(!d.Free)d.Blocked+=CarPhysics.StepSeconds;else d.Blocked=Math.Max(0f,d.Blocked-2f*CarPhysics.StepSeconds);}
  static readonly float[] PolicyCost={0f,10f,35f,90f};
  // Anything standing or crawling on my line further on (the early look, above) - the planner runs even with nothing in
  // its own look-ahead.
  static bool Ahead(DriverState d,CarSetup c,RaceCourse k,int h,float me,float u,List<Obstacle> obs){float reachE=Mathf.Clamp(u*6f+30f,40f,220f);
   foreach(Obstacle o in obs){if(Math.Abs(o.Along)>Math.Min(4f,u*.3f)||o.Racer&&o.Along>=2f)continue;float ahead=o.S-me;if(ahead<6f||ahead>reachE)continue;int oj=k.At(h,o.S);float myLat=Mathf.Clamp(k.O[oj]+d.DeltaTarget,k.Lo[oj],k.Hi[oj]);if(Math.Abs(o.Lat-myLat)<=o.Half+c.HalfWidth+.65f||Math.Abs(o.Lat-k.O[oj])<=o.Half+c.HalfWidth+.65f)return true;}return false;}
  static float bodyYaw; // sim thread only: the car's angle to the road now (drifting, it's more than where it's going)
  // Where each nearby car will be at every 0.2 s of the look-ahead: a racer slows where the bends make it (this
  // driver's own plan, scaled to how fast the rival goes now) and moves from where it is onto its line; traffic carries
  // on as it goes (crossing cars sweep across and are gone once off the road).
  const int MaxSteps=21;static float[,] futS=new float[16,MaxSteps],futL=new float[16,MaxSteps];
  static void Predict(DriverState d,RaceCourse k,int h,float horizon){int steps=Math.Min(MaxSteps-1,(int)(horizon/.2f+.5f));if(futS.GetLength(0)<near.Count){futS=new float[near.Count*2,MaxSteps];futL=new float[near.Count*2,MaxSteps];}
   // the worst case for each: traffic ahead slows for the bend (I could run into it), traffic beside or behind keeps
   // its speed (cutting in front of it, I'd be hit)
   for(int i=0;i<near.Count;i++){Obstacle o=near[i];float so=o.S,v=Math.Max(0f,o.Along),tv=Math.Abs(o.Along);int j=k.At(h,so);float ratio=o.Racer?Mathf.Clamp(v/Math.Max(1f,d.Profile[j]),.3f,1.3f):1f;bool ahead=o.S-d.S>o.HalfLen+4f;
    for(int n=1;n<=steps;n++){float t=n*.2f;if(o.Racer&&o.Along>0f){while(j<k.Count-1&&k.S[j]<so)j++;float want=d.Profile[j]*ratio;v=Mathf.MoveTowards(v,Math.Min(want,v+.5f),d.Brake*.2f);so+=v*.2f;}
     else if(!o.Racer&&tv>.5f&&ahead){j=k.At(j,so);tv=Mathf.MoveTowards(tv,Math.Min(Math.Abs(o.Along),BendSpeed(k,j)),.9f);so+=Math.Sign(o.Along)*tv*.2f;} // traffic ahead slows for the bends
     else so=o.S+o.Along*t;
     futS[i,n]=so;futL[i,n]=o.Racer?Mathf.Lerp(o.Lat,Mathf.Clamp(k.O[Math.Min(j,k.Count-1)]+o.Delta,k.Lo[Math.Min(j,k.Count-1)],k.Hi[Math.Min(j,k.Count-1)]),Mathf.Clamp01(t/1.5f)):Mathf.Clamp(o.Lat+o.LatVel*t,-40f,40f);}}}
  // One option rolled forward in 0.2 s steps: speed by policy (0 the plan, 1 hold, 2 ease off, 3 brake hard), across the
  // road towards g as fast as the grip left over allows. Cost: boxes touching (deeper and sooner is worse), cutting
  // into the room another car needs, speed lost. Graded, not all-or-nothing: with two cars already close, the option
  // that opens the gap wins (all-or-nothing left both braking to a stop beside each other).
  static float Rollout(DriverState d,CarSetup c,RaceCourse k,int h,float s0,float v0,float lat0,float vl0,float g,int policy,float horizon,float top,float clear,out float hit){
   float s=s0,v=v0,lat=lat0,vl=vl0,t=0f,cost=0f;int j=h;hit=99f;const float dt=.2f;
   int step=0;while(t<horizon-1e-3f&&step<MaxSteps-1){t+=dt;step++;while(j<k.Count-1&&k.S[j]<s)j++;float plan=Math.Min(d.Profile[j],top),a;
    switch(policy){case 0:a=Mathf.Clamp((plan-v)/.5f,-d.Brake,d.AccEst);break;case 1:a=Mathf.Clamp(Math.Min(v0,plan)-v,-d.Brake,d.AccEst);break;case 2:a=-.4f*d.Brake;break;default:a=-.95f*d.Brake;break;}
    // grip left for moving across the road: going round the bend takes its share (tightening the line is hard at the
    // limit, running wide is easy); the driver keeps a fifth in hand
    float bend=Bend(k,j),need=v*v*bend*Stretch(bend,lat),cap=Mathf.Sqrt(Math.Max(.5f,d.LatGrip*d.LatGrip-a*a)),up=cap-need,down=-cap-need;
    float al=Mathf.Clamp(4f*(g-lat)-4f*vl,down<0f?.8f*down:down,up>0f?.8f*up:up);
    vl=Mathf.Clamp(vl+al*dt,-(.45f*v+.3f),.45f*v+.3f); // a car only moves across the road as it moves along it
    lat=Mathf.Clamp(lat+vl*dt,k.Lo[j]-.3f,k.Hi[j]+.3f);v=Math.Max(0f,v+a*dt);s+=v*dt;
    // a car angled to the road (moving across it, or sliding) takes more of its width: corners stick out
    float ang=Mathf.Lerp(bodyYaw,Mathf.Atan2(vl,Math.Max(.5f,v)),Mathf.Clamp01(t/.8f)),mine=c.HalfWidth*Mathf.Cos(ang)+c.HalfLength*Math.Abs(Mathf.Sin(ang));
    // in a bend the inside lane is shorter than the centre line: a car there spans more of the course's length
    for(int i=0;i<near.Count;i++){Obstacle o=near[i];float ds=Math.Abs(s-futS[i,step])-(c.HalfLength*Stretch(bend,lat)+o.HalfLen*Stretch(bend,futL[i,step]));if(ds>5f)continue;
     float dl=Math.Abs(lat-futL[i,step])-(mine+(o.Racer?Width(o.Half,o.HalfLen,o.Along,o.LatVel):o.Half));
     float weight=o.Maybe?.3f:1f; // a car that might pull out: a risk to allow for, not a certainty
     if(o.Racer&&o.Id!=0&&(d.Clock<d.LeanUntil&&o.Id==d.LeanOn||d.Clock<d.TapUntil&&o.Id==d.TapOn))weight=.1f; // leaning on it or tapping it: the contact is the point
     // (v13: something standing still gets a wider berth - the car follows its line less sharply than this plan
     // assumes, and clipped wrecks by a few centimetres at speed: wreck bench)
     bool still=!o.Racer&&Math.Abs(o.Along)<2f;float touch=still?.4f:.15f;
     if(ds<.3f&&dl<touch){if(!o.Maybe&&t<hit)hit=t;cost+=weight*3000f*(1f+Math.Min(.3f-ds,touch-dl))/(t+.3f);} // the boxes touch
     else{float room=(clear-c.HalfWidth)*(1f+Math.Min(.8f,Math.Abs(v-o.Along)/30f));if(still)room=Math.Max(room,.9f);if(dl<room)cost+=weight*(room-dl)*(5f-Math.Max(0f,ds))*10f;}}} // inside its room (more of it passing fast)
   return cost+Math.Max(0f,Math.Min(d.Profile[j],top)-v)*20f;}

  // The centre line's bend at strip point j (1/radius, + turning right) and how much course length a metre of road at
  // offset lat covers there (more on the inside of the bend, less on the outside).
  public static float Bend(RaceCourse k,int j){int a=Math.Max(0,j-1),b=Math.Min(k.Count-1,j+1);float ds=k.S[b]-k.S[a];if(ds<.1f)return 0f;Vector3 da=k.D[a],db=k.D[b];return Mathf.Asin(Mathf.Clamp(da.z*db.x-da.x*db.z,-1f,1f))/ds;}
  public static float Stretch(float bend,float lat){return 1f/Math.Max(.4f,1f-bend*lat);}
  // How fast traffic takes the bend at j (gently: about 3 m/s^2 across).
  public static float BendSpeed(RaceCourse k,int j){return Mathf.Sqrt(3f/Math.Max(1e-3f,Math.Abs(Bend(k,j))));}
  // Half the width a car takes across the road when it's angled to it (moving across at vl while going along at v).
  public static float Width(float half,float halfLen,float v,float vl){float a=Math.Abs(v),b=Math.Abs(vl),m=Mathf.Sqrt(a*a+b*b);if(m<.5f)return half;return half*a/m+halfLen*b/m;}

  // ---- contact (RaceEngine.Frame) ----
  // Two racers touched at `closing` m/s: the one hit from behind (or in the side) remembers who did it for a while (a
  // grudge: see Plan), and being hit costs a little composure. bAhead: b was in front of a.
  public static void Contact(DriverState a,DriverState b,ushort bId,ushort aId,float closing,bool bAhead){
   DriverState victim=bAhead?b:a;ushort culprit=bAhead?aId:bId;if(closing>2.5f){victim.Grudge=culprit;victim.GrudgeUntil=victim.Clock+20f+closing*2f;}
   float knock=Math.Min(.12f,.015f*closing);a.Composure=Math.Max(.25f,a.Composure-knock*.5f);b.Composure=Math.Max(.25f,b.Composure-knock);}
  // Smashed a traffic car: shaken.
  public static void TrafficSmash(DriverState d){d.Composure=Math.Max(.25f,d.Composure-.1f);}

  // ---- battles for a position (v13; user: "when they are battle for a position, the person behind tries to overtake, go
  // around, speed up in front of them, or push them out of the way using the Tap Push where they tap the corner of the car
  // in front of them to have them spin out of control and the car in front will try to stay in front of them and evade
  // getting tap pushed ... RaceWay racing AI do the tip push strategy less since it's more professional") ----
  // Before: the car behind had nothing but the planner's gaps and a bump-draft tap, and mostly sat on the bumper.
  // Now, a rival just ahead on its line (within 22 m) is a battle. After a moment settling in behind it, the attacker picks
  // a plan and gives it 2.4-3 s: up the inside on the brakes before a bend; round it on the side with more room; a
  // switchback when it covers that side (the other side); a tap push - its nose onto the rival's rear corner, then a push
  // through the contact (TapContact, Pushing) that turns the rival's tail round. Alongside, it puts its foot down to clear
  // the rival's nose (SlingUntil) and cuts back in front. The rival sees the plan (Obstacle.BattlePlan) and defends: covers
  // the side the attacker comes up (once a straight for a pro), and against a tap push keeps the attacker square behind it
  // and pushes on (EvadeUntil). Tap pushes: the dirty, hotheads, the aggressive and reckless, the frustrated; never a clean
  // racer, a fifth as often from a pro (RaceWay), and lighter.
  public static volatile float TapChance=1f; // (bench: SR_TAP)
  public static volatile int Battles,Overtakes,TapPushes,Defends,TapTries,EarlyMoves;public static volatile bool ThinkAhead=true; // (bench: SR_NOEARLY=1)
  static void EndBattle(DriverState d){d.BattleWith=0;d.BattlePlan=0;d.BattleTime=0f;if(d.TapOn!=0&&d.PushKind==0){d.TapOn=0;d.TapUntil=0f;}}
  static void Battle(DriverState d,CarSetup c,CarState st,RaceCourse k,List<Obstacle> obs){
   float me=d.S,u=st.U,dt=CarPhysics.StepSeconds;
   Defend(d,c,st,obs);
   if(d.Finished||d.Launch>0f||u<6f||d.Error!=Mistake.None&&d.Error!=Mistake.Bump){EndBattle(d);return;}
   Obstacle t=default(Obstacle);bool found=false;float bd=float.MaxValue;
   foreach(Obstacle o in obs){if(!o.Racer||o.Id==0||Mate(d,o)||o.Team==RaceEngine.PoliceTeam||o.Along<3f)continue;float ahead=o.S-me;bool cur=o.Id==d.BattleWith; /* (a battle on goes on while it pulls out to pass, up to 7 m across and 30 m back) */if(cur?(ahead< -(c.HalfLength+o.HalfLen+2f)||ahead>30f||Math.Abs(o.Lat-d.Lat)>7f):(ahead< -(c.HalfLength+o.HalfLen)||ahead>22f||Math.Abs(o.Lat-d.Lat)>3.4f))continue;
    if(o.Id==d.BattleWith){t=o;found=true;break;}if(ahead>0f&&ahead<bd){bd=ahead;t=o;found=true;}}
   if(!found){EndBattle(d);return;}
   if(t.Id!=d.BattleWith){EndBattle(d);d.BattleWith=t.Id;Battles++;}
   d.BattleTime+=dt;float gap=t.S-me,reach=c.HalfLength+t.HalfLen;
   if(gap< -reach*.6f){if(d.BattleTime>=.8f){Overtakes++;Passes++;Popups.Add(d.Id,"OVERTAKE!",1);}EndBattle(d);return;} // by: the place is taken, back onto the line in front
   if(d.BattleTime<.8f)return; // settling in behind it first
   if(gap>9f&&d.BattlePlan!=3){d.BattlePlan=0;d.HuntUntil=d.Clock+.8f;return;} // too far back to try anything yet: in its tow, pushing harder to close up
   int j=k.At(st.Hint,me+Math.Max(15f,u*1.2f));float lo=k.Lo[j],hi=k.Hi[j],roomR=hi-t.Lat,roomL=t.Lat-lo,need=c.HalfWidth+t.Half+.5f;
   int bend=k.At(st.Hint,me+u*1.4f+25f);float kb=k.K[bend];bool brakeZone=d.Profile[bend]<u*.85f;
   if(d.BattlePlan==0||d.Clock>=d.BattleUntil){int was=d.BattlePlan,wasSide=d.BattleSide;d.BattlePlan=0;
    float persona=d.Persona==Persona.Clean?0f:d.Persona==Persona.Dirty?2.2f:d.Persona==Persona.Hothead?1.6f:d.Persona==Persona.Veteran?.4f:d.Persona==Persona.Rookie?.7f:1f;
    bool boxed=roomR<need&&roomL<need; // no room either side: more likely to move it out of the way
    float p=.3f*TapChance*persona*d.AggressionNow*(.4f+.4f*Mathf.Clamp(Reckless,0f,2f))*(d.Pro?.2f:1f)*(d.BattleTime>4f?1.6f:1f)*(boxed?1.8f:1f);
    if(u>8f&&u<32f&&!brakeZone&&gap<14f&&d.Rand()<p){TapTries++;d.BattlePlan=3;d.BattleSide=Math.Abs(d.Lat-t.Lat)>.4f?(d.Lat>t.Lat?1:-1):(roomR>=roomL?1:-1);d.BattleUntil=d.Clock+3f;}
    else if(brakeZone&&Math.Abs(kb)>1f/90f&&(kb>0f?roomR:roomL)>need-.3f){d.BattlePlan=1;d.BattleSide=kb>0f?1:-1;d.BattleUntil=d.Clock+2.4f;d.AttackUntil=d.Clock+2.2f;} // up the inside, braking later
    else{int side=roomR>=roomL?1:-1;
     if(was>=1&&was<=2&&wasSide==side&&(side>0?roomR:roomL)<need&&(side>0?roomL:roomR)>=need-.4f){side=-side;d.BattlePlan=2;} // it covered that side: the switchback
     else d.BattlePlan=1;
     d.BattleSide=side;d.BattleUntil=d.Clock+2.8f;}}
   if(d.BattlePlan==3){d.BattleLat=t.Lat+d.BattleSide*(c.HalfWidth+t.Half-.55f);d.TapOn=t.Id;d.TapUntil=d.BattleUntil;}
   else{d.BattleLat=t.Lat+d.BattleSide*(c.HalfWidth+t.Half+.45f);if(d.TapOn==t.Id&&d.PushKind==0){d.TapOn=0;d.TapUntil=0f;}
    if(Math.Abs(gap)<reach+1f)d.SlingUntil=Math.Max(d.SlingUntil,d.Clock+.7f);}} // alongside: foot down to clear its nose
  // The one ahead: a rival close behind fighting for this place - cover the side it's coming up (before it's alongside;
  // a pro once a straight, a clean racer half the time), and against a tap push keep it square behind and push on.
  static void Defend(DriverState d,CarSetup c,CarState st,List<Obstacle> obs){if(d.Finished)return;float me=d.S;
   foreach(Obstacle o in obs){if(!o.Racer||o.BattleOn!=d.Id||o.BattlePlan==0)continue;float back=me-o.S;if(back<1f||back>16f)continue;
    if(o.BattlePlan==3){d.DefendLat=o.Lat;d.DefendUntil=d.Clock+.8f;d.EvadeUntil=d.Clock+1.2f;if(d.Clock-d.LastDefend>3f){d.LastDefend=d.Clock;Defends++;}return;}
    if(back<c.HalfLength+o.HalfLen+.5f)return; // already alongside: no chopping across it
    if(d.Clock>=d.DefendUntil){if(d.Clock-d.LastDefend<(d.Pro?4f:2f))return;if(d.Persona==Persona.Clean&&d.Rand()<.5f)return;d.LastDefend=d.Clock;Defends++;}
    d.DefendLat=Mathf.Lerp(d.Lat,o.BattleLat,.7f);d.DefendUntil=Math.Max(d.DefendUntil,d.Clock+1.4f);return;}}
  // A racer in a tap push touching its rival: its nose on the rival's rear corner at speed starts the push (Pushing, as a
  // police PIT, lighter: 0.8 of it, a pro 0.6). 1 when it landed.
  public static int TapContact(DriverState pd,CarSetup pc,CarState ps,CarSetup tc,CarState ts,Vector3 cp,ushort target){
   if(pd.Police||pd.BattlePlan!=3||pd.TapOn!=target||pd.Clock<pd.PitCool||pd.PushKind!=0||ts.U<5f)return 0;
   Vector3 tl=cp-ts.Pos,pl=cp-ps.Pos;tl.y=pl.y=0f;float tz=Vector3.Dot(tl,ts.Fw),tx=Vector3.Dot(tl,ts.Rt),pz=Vector3.Dot(pl,ps.Fw);
   if(!(tz< -tc.HalfLength*.35f&&Math.Abs(tx)>tc.HalfWidth*.3f&&pz>pc.HalfLength*.4f))return 0;
   pd.PitCool=pd.Clock+5f;pd.PushKind=1;pd.PushSide=tx>=0f?1:-1;pd.PushUntil=.4f;pd.PushOn=target;pd.PushScale=pd.Pro?.6f:.8f;pd.BattleUntil=pd.Clock+.6f;TapPushes++;Taps++;return 1;}

  // ---- nitro ----
  // Nitro coming on or going off between two plans: the push follows at once.
  internal static void Kick(CarState st,bool on){st.PowerFactor*=on?1.6f:1f/1.6f;st.TopFactor*=on?1.25f:1f/1.25f;}
  // Every sub-step: it drains while it burns; a sensible driver lets go right before the braking point, one making a mistake keeps it pinned.
  static void Burning(DriverState d,CarState st,RaceCourse k,float dt){if(!d.NitroOn||d.Human)return;d.NitroTank=Math.Max(0f,d.NitroTank-dt);float u=st.U;if(d.NitroTank<=0f||u<4f||!NitroEnabled||d.Error!=Mistake.NitroMisuse&&d.Profile[k.At(st.Hint,d.S+u*1.3f+8f)]<u*.95f){d.NitroOn=false;Kick(st,false);}}
  static void Nitro(DriverState d,CarSetup c,CarState st,RaceCourse k,List<Obstacle> obs){
   float dt=CarPhysics.StepSeconds,u=Math.Max(0f,st.U);int h=st.Hint;
   // the tank fills from drifting and slipstreaming (near misses are counted by the engine)
   if(Math.Abs(st.Slip)>.2f&&u>8f)d.NitroTank+=.35f*dt;if(d.Draft)d.NitroTank+=.2f*dt;d.NitroTank=Math.Min(d.NitroTank,d.NitroCapacity);if(d.Human)return; // (the player's own button: PlayerDrive.Hold)
   if(d.NitroOn)return; // (Burning lets go)
   if(!NitroEnabled||d.Overheated||d.NitroTank<.6f||u<.45f*c.Vtop||d.Launch>0f||d.Finished||st.Air)return;
   // the straight ahead: long enough to boost and still brake in time?
   float boost=Math.Min(d.NitroTank,2.5f),fast=Math.Min(c.Vtop*1.25f,u+4f),need=fast*(boost+1f)+(fast*fast)/(2f*Math.Max(1f,d.Brake))*.5f;
   bool clear=true;for(int j=h;j<k.Count&&k.S[j]<d.S+need;j++)if(d.Profile[j]<fast*.92f){clear=false;break;}
   bool rivalAhead=false,rivalBehind=false;foreach(Obstacle o in obs){if(!o.Racer)continue;float ahead=o.S-d.S;if(ahead>3f&&ahead<80f)rivalAhead=true;if(ahead<-2f&&ahead>-20f)rivalBehind=true;}
   float want=(rivalAhead?.35f:rivalBehind?.2f:.06f)*(1f+.6f*Math.Max(0f,Wild))+(d.Clock<d.PassUntil?.4f:0f); // reckless: more often; going for a pass: now
   if(d.Street!=null&&d.Street.Easing)want=0f; // v24: far ahead of the star: it keeps its shots
   want*=d.NitroWant; // v14: what the mind wants of it now (kept for a pass, the last part, or burnt in a charge)
   if(clear){if(d.Rand()<want){d.NitroOn=true;d.Boosts++;}return;}
   // the mistake: fired with a bend coming up (the less disciplined, the more under pressure)
   float sn=Mathf.Clamp01((d.Skill-.9f)/.1f);if(MistakeLevel>0f&&d.Error==Mistake.None&&rivalAhead&&d.Rand()<MistakeLevel*.04f*(1.2f-sn)*(.5f+d.Aggression)*(1f+d.Pressure)){d.NitroOn=true;d.Boosts++;Err(d,Mistake.NitroMisuse,.06f+.06f*d.Rand(),2.6f,"hit the nitro too close to a bend");}}
  // A near miss with traffic (the engine spots them): a little nitro.
  public static void NearMiss(DriverState d){d.NearMisses++;d.NitroTank=Math.Min(d.NitroCapacity,d.NitroTank+.6f);}

  // ---- one control update (every physics sub-step): steering, throttle, brake ----
  public static void Control(DriverState d,CarSetup c,CarState st,RaceCourse k,float dt){Burning(d,st,k,dt);
   int h=st.Hint;float s,lat,frac;k.Project(st.Pos,ref h,out s,out lat,out frac);st.Hint=h;d.S=s;d.Lat=lat;
   TrackMemory.Observe(d,st,k,dt,d.Style>0?d.SlideAngle:.3f); /* v14: the course learns from this pass */
   if(d.DonutUntil>d.Clock){Donut(d,c,st);return;} // the winner celebrates
   float u=Math.Max(0f,st.U),kff=k.CurvatureAt(h,s+u*d.Preview);
   // a handbrake turn in a hairpin (drifters, drift battles): already turned in at corner speed (6-15 m/s) but the car
   // isn't rotating enough - a short pull swings the tail round, let go at 17 degrees of slide, then gently back on the
   // power to catch it; only with no other car in the look-ahead (a pull while still braking hard, or held too long, spun
   // them; in traffic: 60% more traffic hits: bench 2026-10-31)
   if(d.Handbrake>0f){d.Handbrake-=dt;if(Math.Abs(st.Slip)>.22f)d.Handbrake=0f;st.Handbrake=d.Handbrake>0f;if(!st.Handbrake)d.Catch=.9f;}
   else{st.Handbrake=false;if(d.HandbrakeCool>0f)d.HandbrakeCool-=dt;
    else if(HandbrakeTurns&&(d.Style==4||d.DriftBattle)&&d.Alone&&u>6f&&u<15f&&!d.Finished&&d.Launch<=0f&&d.Reversing<=0f&&Math.Abs(st.Slip)<.1f){float kNow=k.CurvatureAt(h,s+u*.1f);
     if(Math.Abs(kNow)>1f/14f&&Math.Sign(st.Steer)==Math.Sign(kNow)&&Math.Abs(st.R)<u*Math.Abs(kNow)*.85f&&u<d.Profile[k.At(h,s)]*1.3f){d.Handbrake=.3f;d.HandbrakeCool=3f;d.Handbrakes++;HandbrakePulls++;st.Handbrake=true;}}}
   Tricks(d,c,st,k,h,s,u,kff,dt);
   // a loose moment (v9): the grip at one end eases away and back over its length (Loose sets it off)
   if(d.LooseFor>0f){d.LooseFor-=dt;float env=Mathf.Sin(Mathf.PI*Mathf.Clamp01(1f-d.LooseFor/d.LooseLen));st.LooseF=1f-(1f-d.LooseF)*env;st.LooseR=1f-(1f-d.LooseR)*env;if(d.LooseKick!=0f){st.R+=d.LooseKick;d.LooseKick=0f;}}
   else{st.LooseF=st.LooseR=1f;}
   d.Delta=Mathf.MoveTowards(d.Delta,d.DeltaTarget,(d.ShiftRate+7f*d.Urgency)*dt);
   // a mistake moves the line: running wide (turned in too little) or clipping the inside (too early)
   float bias=d.Error==Mistake.Understeer?-Math.Sign(kff)*1.4f*d.ErrorStrength:d.Error==Mistake.EarlyTurnIn?Math.Sign(kff)*1.1f*d.ErrorStrength:0f;
   float line=k.LineAt(h,frac);if(k.Memory!=null&&TrackMemory.Learning){float ins=k.Memory.InsetAt(s);if(ins>0f)line=Mathf.MoveTowards(line,(k.Lo[h]+k.Hi[h])*.5f,ins);} /* v14: kept in from where cars knocked the kerb */
   float want=Mathf.Clamp(line+d.Delta+bias+(Math.Abs(d.Delta)<.2f&&bias==0f?d.MindLat:0f),k.Lo[h]-(bias!=0f?.6f:0f),k.Hi[h]+(bias!=0f?.6f:0f)),ey=lat-want;
   Vector3 fw=st.Fw,vel=st.Velocity;Vector3 ldir=k.LineDir(h);float chi=Signed(ldir,u>1.5f?vel:fw);
   if(d.LooseFor>0f&&!d.LoosePopped&&(Math.Abs(st.Slip)>.16f||Math.Abs(ey)>1.6f)){d.LoosePopped=true;Popups.Add(d.Id,d.LooseF>.99f?"LOOSE!":d.LooseR>.99f?"PUSHING WIDE":"TWITCH!",2);}
   float D=Mathf.Clamp(d.D0+d.D1*u,6f,24f)*(1f-.45f*d.Urgency); // urgent: a sharper swerve
   float rdes=u*kff-u*(ey/(D*D)+2f*d.Zeta/D*Mathf.Sin(chi));
   // a grip driver catches a slide early: the yaw correction grows up to 3x as the slide builds (v8)
   // (both at speed only: crawling in a jam, being shoved sideways reads as a slide)
   // v14 (user: "better predict how to do more longer and perfect drifts"): the slide's rate, and where it will be in
   // 0.18 s - the counter-steer and the throttle work on that, not on where the slide is now (catching it before it
   // gets there, not after: fewer spins, so the drift can be held on longer)
   {float rate=(st.Slip-d.SlipPrev)/Math.Max(1e-3f,dt);d.SlipPrev=st.Slip;d.SlipRate+=(Mathf.Clamp(rate,-6f,6f)-d.SlipRate)*Mathf.Clamp01(dt*14f);}
   float sp=DriftPredict?st.Slip+Mathf.Clamp(d.SlipRate*.18f,-.25f,.25f):st.Slip;
   // the drift window: slower bends (under 80 km/h), longer where this course's memory says drifts held there before
   float memDrift=DriftPredict&&k.Memory!=null&&TrackMemory.Learning?k.Memory.DriftAt(s):0f,driftTop=22f+30f*Math.Max(0f,memDrift);
   bool sliding=d.Style>0&&st.Brake<.1f&&u>8f&&u<driftTop;
   // linked drifts: a drift on through the little straight of an S-bend, when the next bend comes within a second
   if(Math.Abs(st.Slip)>.15f&&sliding&&DriftPredict)d.DriftHold=.7f;else if(d.DriftHold>0f)d.DriftHold-=dt;
   if(!sliding&&d.Style>0&&d.DriftHold>0f&&st.Brake<.1f&&u>8f&&u<driftTop+3f){float kNext=k.CurvatureAt(h,s+Math.Max(8f,u*1f));if(Math.Abs(kNext)>1f/60f)sliding=true;}
   if(sliding&&Math.Abs(st.Slip)>.15f){d.DriftNow+=dt;d.DriftTotal+=dt;if(d.DriftNow>d.DriftLongest)d.DriftLongest=d.DriftNow;}else if(Math.Abs(st.Slip)<.08f)d.DriftNow=0f; // a drifter drifts on the power, in the slower bends (under 80 km/h); braking, or faster, it drives like anyone else
   // v9: any rear-drive car (four-wheel drive past Freedom 1) already sliding in a bend at speed is let go with it - a drift, held the wider
   // the faster it is going (Freedom): the driver steers into it and keeps the power on instead of killing the slide
   float fr=Mathf.Clamp(Freedom,0f,2f);d.Hang=0f;
   if(!sliding&&fr>0f&&(c.Drive==Drivetrain.Rear||c.Drive==Drivetrain.All&&fr>1f)&&st.Brake<.1f&&u>10f&&u<22f+6f*fr&&Math.Abs(kff)>1f/90f&&Math.Abs(st.Slip)>.05f&&!d.Finished){sliding=true;d.Hang=Math.Min(.45f,.1f+.05f*fr+.12f*fr*Mathf.Clamp01((u-12f)/16f));}
   float catchUp=!sliding&&CatchAssist&&u>8f?1f+2f*(1f-.25f*Math.Min(1f,fr))*Mathf.Clamp01((Math.Abs(st.Slip)-.05f)/.15f):1f;
   float ue=Math.Max(u,2f),delta=(c.L+d.Us*ue*ue)*rdes/ue+d.Kr*catchUp*(rdes-st.R);if(d.Error==Mistake.Understeer)delta*=1f-.3f*d.ErrorStrength;
   // counter-steer a slide past what this driver allows (drifters let it hang out further)
   float dead=sliding?(d.Hang>0f?Math.Max(d.SlipDead+.04f,d.Hang-.1f):Math.Max(d.SlipDead+.08f,d.SlideAngle-.16f)+(d.DriftBattle?.06f:0f)):d.SlipDead,ex=(sliding?Math.Max(Math.Abs(st.Slip),Math.Abs(sp)*(Math.Sign(sp)==Math.Sign(st.Slip)?1f:0f)):Math.Abs(st.Slip))-dead;if(ex>0f)delta+=d.Kb*(d.Style>0?d.SlideCatch:1f)*(d.Catch>0f?1.4f:1f)*Math.Sign(st.Slip)*ex; /* v14: a drifting driver catches the slide where it's going */
   if(d.Flick>0f)delta+=d.FlickDir*.07f; // a feint: a flick away from the bend before turning in
   st.SteerCmd=Mathf.Clamp(delta,-c.SteerMax,c.SteerMax);
   if(Touches15&&(Touch15Off&2)==0&&!d.Human&&d.Clock>d.CloseUntil){float sn=Mathf.Clamp01((d.Skill-.9f)/.1f),wob=(.0008f+.002f*(1f-sn)+(d.Civil?.002f:0f))*(1f+.5f*Dark);st.SteerCmd=Mathf.Clamp(st.SteerCmd+wob*(2f*CarPhysics.Noise(st.Distance*.06f,d.Id*.37f)-1f),-c.SteerMax,c.SteerMax);} // v15: no hands are exact
   {float bent=Math.Max(0f,(.6f-d.Health)/.6f)+2f*Mathf.Clamp01(d.SteerDmg);if(bent>0f)st.SteerCmd=Mathf.Clamp(st.SteerCmd+d.Pull*bent,-c.SteerMax,c.SteerMax);}
   // v15 nav: rubbing a post, a tree or a parked car with the front or the side, slow - not steering into it (with its line
   // on the far side it scraped along it at full throttle and stalled): eased off it, on past it, then back to the line
   if(st.ThingTouch>0f&&st.U<8f&&st.ThingAlong>-.5f&&Math.Sign(st.SteerCmd)==st.ThingSide)st.SteerCmd=-st.ThingSide*.2f*c.SteerMax; // bent steering pulls to one side (v13: the steering's own damage too)
   // over a crest: in the air and just after landing, the wheel kept nearly straight (v8: landing at 100 km/h with the
   // wheel turned spun them)
   if(st.Air)d.Landing=.35f;else if(d.Landing>0f)d.Landing-=dt;if(d.Landing>0f)st.SteerCmd*=.3f;
   // ---- pedals ----
   // facing back up the road and still going (a spin at speed, a police PIT): brakes on, then it turns round (v10: it drove
   // on the wrong way - the bench's PIT ran two cars back to the start of the course)
   if(d.WrongWay&&d.TurnDir==0&&d.Reversing<=0f&&TurnRounds&&st.U>.5f){st.Reverse=false;st.ThrottleCmd=0f;st.BrakeCmd=1f;return;}
   // turning round (v9): back on full lock one way, forward on full lock the other, each leg till the car stops against
   // the verge's edge or has come round, then the next - till it faces down the road
   if(d.TurnDir!=0&&(d.Reversing>0f||d.TurnFwd>0f)){float yawNow=Mathf.Atan2(Vector3.Dot(st.Fw,k.R[h]),Vector3.Dot(st.Fw,k.D[h]));
    d.TurnTime+=dt;
    if(Math.Abs(yawNow)<.6f||d.TurnTime>25f){d.Reversing=d.TurnFwd=d.TurnTime=0f;d.TurnDir=0;st.Reverse=false;} // round (or given up on: the stuck backing-out takes over)
    else{d.Escape=Math.Max(d.Escape,2f);
     if(d.BackBlocked&&d.FrontBlocked){st.Reverse=false;st.ThrottleCmd=0f;st.BrakeCmd=1f;return;} // boxed in: wait for the traffic
     // (v15 nav: each leg runs till the car stops against something or 4 s - they used to end on a 2.6/1.6 s clock with
     // open ground left, a third of a metre at a time on grass: a quarter of a minute shuffling, "sitting around trying
     // to figure out what to do")
     if(d.Reversing>0f&&d.BackBlocked){d.Reversing=0f;d.TurnFwd=TurnLeg;}else if(d.TurnFwd>0f&&d.FrontBlocked){d.TurnFwd=0f;d.Reversing=TurnLeg;} // a car there: the other way
     if(d.Reversing>0f){if(st.U>.5f){st.Reverse=false;st.ThrottleCmd=0f;st.BrakeCmd=1f;st.SteerCmd=-d.TurnDir*c.SteerMax;return;} // still rolling forward: stop first
      d.Reversing-=dt;st.Reverse=true;st.ThrottleCmd=st.Spin?.4f:.6f;st.BrakeCmd=0f;st.SteerCmd=-d.TurnDir*c.SteerMax; /* (v13: easing off a spinning wheel) */
      if(d.Reversing<=0f||d.Reversing<TurnLeg-.7f&&Math.Abs(st.U)<.25f){d.Reversing=0f;d.TurnFwd=TurnLeg;}return;}
     st.Reverse=false;st.SteerCmd=d.TurnDir*c.SteerMax;if(st.U<-.2f){st.ThrottleCmd=0f;st.BrakeCmd=1f;return;} // still rolling back: stop first (the leg's clock waits)
     d.TurnFwd-=dt;st.ThrottleCmd=st.Spin?.4f:.55f;st.BrakeCmd=0f;
     if(d.TurnFwd<=0f||d.TurnFwd<TurnLeg-.7f&&Math.Abs(st.U)<.25f){d.TurnFwd=0f;d.Reversing=TurnLeg;}return;}}
   if(d.Reversing>0f){d.Reversing-=dt;st.Reverse=true;st.ThrottleCmd=st.Spin?.3f:.6f;st.BrakeCmd=0f;st.SteerCmd=d.EscapeSteer;return;}
   if(st.Reverse){st.Reverse=false;st.ThrottleCmd=0f;st.BrakeCmd=1f;if(st.U<-.2f)return;} // out of reverse: stop first
   if(d.Launch>0f){d.Launch-=dt;if(d.Launch<=0f)Launched(d);st.ThrottleCmd=0f;st.BrakeCmd=1f;return;} // waiting for the flare (reaction time)
   if(d.Finished){Finishing(d,c,st,k,u);return;} // across the line: pull up
   int j=k.At(h,s+u*d.Anticipate);float late=d.Error==Mistake.LateBraking||d.Error==Mistake.NitroMisuse?1f+d.ErrorStrength:1f;if(d.Clock<d.AttackUntil)late*=1.08f; // diving up the inside: on the brakes later
   // (v13: the plan was made for warm tyres - cold or cooked ones leave less grip, and the whole plan scales with the
   // square root of it: corner speeds and the braking for them alike; a wheel on its rim: limping)
   float course=d.Profile[j]*(Touches15?1f-.015f*Dark:1f)*d.Effort*d.Pace*d.MindPace*d.Knowledge*late*Mathf.Sqrt(Mathf.Clamp(st.TempGrip,.5f,1f))*(d.Clock<d.EvadeUntil?1.03f:d.Clock<d.HuntUntil?1.06f:1f),top=c.Vtop*st.TopFactor,plan=Math.Min(course,top),target=Math.Min(Math.Min(Math.Min(plan,d.VTraffic),Math.Min(d.Cap,d.MindCap)),d.Limp);
   if(d.S<d.PaceUntil)target=Math.Min(target,PaceSpeed); // a rolling start: behind the pace until the green flag
   if(ey*kff<0f&&Math.Abs(ey)>1f&&bias==0f)target*=1f-.06f*Math.Min(3f,Math.Abs(ey)-1f); // running wide in a bend: lift
   float a=(target-u)/d.Tau;
   // past its top speed down a hill (v9): no brakes for that - the hill carries the car on (the heavy, slippery ones the
   // furthest); only a bend coming, traffic, the pace car or running wide in a bend brake it
   if(a<0f&&CarPhysics.Hills>0f&&u>top*.98f&&u<Math.Min(course,d.VTraffic)-.5f&&d.S>=d.PaceUntil&&!(ey*kff<0f&&Math.Abs(ey)>1f&&bias==0f))a=0f;
   // the hill under the car (+ pulling it back): more throttle going up, more brake coming down (v9)
   float hill=CarPhysics.G*st.Sx/Mathf.Sqrt(1f+st.Sx*st.Sx)*CarPhysics.Hills;
   if(a>=0f){float avail=CarPhysics.EngineForce(c,u,st.PowerFactor,st.TopFactor)*CarPhysics.Boost(c,st)/c.Mass;st.ThrottleCmd=avail>.05f?Mathf.Clamp01((a+Math.Max(0f,hill))/avail+.05f):1f;st.BrakeCmd=0f;}
   else{st.ThrottleCmd=0f;st.BrakeCmd=Mathf.Clamp01((-a+Math.Max(0f,-hill))/Math.Max(1f,d.Brake));}
   if(d.NitroOn&&st.BrakeCmd<=0f)st.ThrottleCmd=1f; // boosting: foot down
   // trail braking (v13): a skilled driver turning into a bend with the car pushing wide (turning less than it should)
   // keeps a touch of brake on into it - the weight on the nose gives the front tyres the grip to turn it (ABS cars, or a
   // light touch without); the physics does the rest
   if(d.TrailUntil>d.Clock){if(st.ThrottleCmd<.6f&&st.BrakeCmd<.25f){st.ThrottleCmd=0f;st.BrakeCmd=Math.Max(st.BrakeCmd,c.Abs?.22f:.12f);}}
   else if(u>9f&&!d.Police&&Math.Abs(kff)>1f/70f&&st.BrakeCmd<.1f&&st.ThrottleCmd<.5f&&Math.Abs(st.Slip)<.08f&&d.Skill>.94f&&Math.Abs(st.R)<u*Math.Abs(kff)*.8f&&Math.Sign(st.Steer)==Math.Sign(kff)&&d.Rand()<.04f*Mathf.Clamp01((d.Skill-.94f)/.06f))d.TrailUntil=d.Clock+.35f;
   // feel: wheelspin without traction control, locked wheels without ABS -> ease off; a big slide -> lift (drifters
   // keep their foot in to hold the slide; too much throttle out of a bend is a mistake)
   bool greedy=d.Error==Mistake.ExitOversteer;
   if(!c.Traction&&st.ThrottleCmd>0f){float feel=greedy?1.3f+.3f*d.ErrorStrength:d.Style>0&&sliding&&Math.Abs(kff)>1f/45f?d.SlideFeel*(DriftPredict?Mathf.Clamp(1f+1.1f*((d.SlideAngle+memDrift)-Math.Abs(sp))/Math.Max(.15f,d.SlideAngle+memDrift),.75f,1.3f):1f):d.Hang>0f?1f+.05f*fr:.88f+.08f*Mathf.Clamp01((d.Skill-.9f)/.1f),most=float.MaxValue;
    // the side force this corner needs from each driven tyre (its axle's share of m u r, split by load), not what
    // the tyre happens to give: once it slides that falls, and judging by it would only ask for more throttle
    float ay=Math.Abs(u*st.R),needF=c.Mass*ay*c.B/c.L,needR=c.Mass*ay*c.A/c.L,zf=Math.Max(1f,st.Fz[0]+st.Fz[1]),zr=Math.Max(1f,st.Fz[2]+st.Fz[3]);
    float[] room=tmpRoom;for(int w=0;w<4;w++){float grip=CarPhysics.Friction(c,w,st.Fz[w],st.Mu[w])*st.Fz[w],need=w<2?needF*st.Fz[w]/zf:needR*st.Fz[w]/zr;room[w]=Mathf.Sqrt(Math.Max(0f,grip*grip-need*need));}
    // per driven axle (v9): an open diff gives both wheels what the inside one can take; a limited-slip one lets the
    // loaded wheel take more - out of a bend it puts the power down sooner
    for(int ax=0;ax<2;ax++){int a0=ax*2;float share=c.DriveShare(a0);if(share<=0f)continue;float lo=Math.Min(room[a0],room[a0+1]),hi=Math.Max(room[a0],room[a0+1]),each=CarPhysics.Diffs&&c.Diff>1.01f?(lo+Math.Min(hi,c.Diff*lo))*.5f:lo;most=Math.Min(most,each/share);}
    // (v13: a wheel already spinning grips again only once the drive drops below what the sliding tyre gives - the
    // driver feels it and eases off to that; a drifter holding a slide keeps it right there, without spinning it up more)
    float eng=CarPhysics.EngineForce(c,u,st.PowerFactor,st.TopFactor);if(eng>1f&&most<float.MaxValue){float lim=most*feel;if(st.Spin&&!greedy)lim=Math.Min(lim,most*c.Slide*(d.Style>0&&sliding&&Math.Abs(kff)>1f/45f?1f:.85f));st.ThrottleCmd=Math.Min(st.ThrottleCmd,lim/eng);}}
   if(st.Spin&&!c.Traction&&d.Style==0&&!greedy)st.ThrottleCmd*=.7f;
   if(d.Kick>0f){st.ThrottleCmd=1f;st.BrakeCmd=0f;} // a clutch kick: foot flat
   if(d.Lift>0f){st.ThrottleCmd=0f;st.BrakeCmd=Math.Max(st.BrakeCmd,.3f);} // a lift-off: weight onto the nose, the tail goes light
   if(st.Lock&&!c.Abs)st.BrakeCmd*=.45f; // (v13: a locked wheel stays locked till the brake comes well off - the driver lets it go and squeezes again)
   if(d.Landing>0f)st.ThrottleCmd=Math.Min(st.ThrottleCmd,.5f); // and easy on the throttle till it's settled
   if(d.Catch>0f){d.Catch-=dt;st.ThrottleCmd=Math.Min(st.ThrottleCmd,.45f);} // catching a handbrake slide
   // spinning, past saving: both feet in. Two spins in a race and a drifter gives up drifting and drives tidy (a loose car
   // without ABS spun every lap at the v8 speeds)
   if(Math.Abs(st.Slip)>1f&&st.U>4f){st.ThrottleCmd=0f;st.BrakeCmd=Math.Max(st.BrakeCmd,.5f);d.NitroOn=false;if(!d.Spinning){d.Spinning=true;d.Spins++;Popups.Add(d.Id,"SPIN!",3);if(d.Spins>=2&&d.Style>0){d.Style=0;d.Drifter=false;}}return;}
   if(d.Spinning&&Math.Abs(st.Slip)<.3f)d.Spinning=false;
   float slideMax=d.Style>0&&sliding?d.SlideAngle+memDrift:d.Hang>0f?Math.Max(.3f,d.Hang+.08f):greedy?.38f:.3f;
   float slideSeen=d.Style>0&&sliding?Math.Max(Math.Abs(st.Slip),Math.Abs(sp)):Math.Abs(st.Slip);if(slideSeen>slideMax){st.ThrottleCmd*=slideSeen>Math.Max(.45f,slideMax+.1f)?0f:.4f;d.NitroOn=false;d.Kick=0f;st.Kick=0f;} // a slide past the driver's angle: lift; a spin: off the throttle
   }
  // Drift tricks (drifters, every car in a drift battle; only with no other car in the look-ahead, or in a drift battle):
  // a feint (style 2) flicks away from a bend coming up, then turns in - the weight swings and the tail follows; a
  // clutch kick (3) in the bend: a moment of extra drive breaks the rear loose; a lift-off (5) on the way in: off the
  // throttle with a dab of brake, the tail goes light. The handbrake (4) is above. Power-over (1): the throttle alone.
  static void Tricks(DriverState d,CarSetup c,CarState st,RaceCourse k,int h,float s,float u,float kff,float dt){
   // (after each trick a catch: the throttle held back and a sharper counter-steer while the slide settles - the first
   // tricks spun the drifters round: bench 2026-10-31)
   if(d.Flick>0f){d.Flick-=dt;if(d.Flick<=0f)d.Catch=.9f;}if(d.Lift>0f){d.Lift-=dt;if(d.Lift<=0f)d.Catch=.6f;}
   if(d.Kick>0f){d.Kick-=dt;st.Kick=d.Kick>0f?.6f:0f;if(d.Kick<=0f)d.Catch=.7f;}else st.Kick=0f;if(d.TrickCool>0f){d.TrickCool-=dt;return;}
   if(d.Style<2||d.Style==4||!(d.Alone||d.DriftBattle)||d.Finished||d.Launch>0f||d.Reversing>0f||Math.Abs(st.Slip)>.12f)return;
   if(d.Style==2&&u>10f&&u<18f){float kAhead=k.CurvatureAt(h,s+u*.9f);if(Math.Abs(kAhead)>1f/30f&&Math.Abs(kAhead)<1f/12f&&Math.Abs(kff)<1f/80f){d.Flick=.22f;d.FlickDir=-Math.Sign(kAhead);d.TrickCool=3f;}}
   else if(d.Style==3&&c.Drive!=Drivetrain.Front&&u>8f&&u<22f&&Math.Abs(kff)>1f/35f){d.Kick=.25f;st.Kick=.6f;d.TrickCool=3f;}
   else if(d.Style==5&&u>12f&&Math.Abs(kff)>1f/35f&&st.Throttle>.5f){d.Lift=.3f;d.TrickCool=3f;}}
  // Off the line at the flare: now and then a perfect launch (a burst) or a bogged one (wheelspin, slow), more perfect
  // ones the better the driver; a jump start goes early and costs a second at the end.
  static void Launched(DriverState d){float sn=Mathf.Clamp01((d.Skill-.9f)/.1f),r=d.Rand();
   if(d.JumpStart){d.LaunchPower=1.1f;d.LaunchUntil=d.Clock+1f;RaceNews.Add(d.Id,0,NewsKind.JumpStart);return;}
   if(r<.06f+.12f*sn){d.LaunchPower=1.2f;d.LaunchUntil=d.Clock+1.4f;RaceNews.Add(d.Id,0,NewsKind.PerfectLaunch);}
   else if(r>.93f-.04f*(1f-sn)){d.LaunchPower=.55f;d.LaunchUntil=d.Clock+1.1f;RaceNews.Add(d.Id,0,NewsKind.BoggedLaunch);}}
  // The winner's celebration on the run-off: slow to a crawl, then full lock and the throttle pinned.
  public static float TurnLeg=4f; // v15 nav: the longest leg of a turn round (s)
  static void Donut(DriverState d,CarSetup c,CarState st){st.Reverse=false;if(st.U>9f){st.ThrottleCmd=0f;st.BrakeCmd=.7f;st.SteerCmd=0f;return;}
   st.SteerCmd=c.SteerMax*d.DonutDir;st.BrakeCmd=0f;st.ThrottleCmd=c.Drive==Drivetrain.Front?.5f:1f;}
  // Across the line (v9; user: one or two racers "go through slightly, then it causes the other racers to stop before the
  // finish line due to finished racers blocking it off"): roll on past it - off the throttle, a touch of brake - pulling
  // over to the kerb (Avoid), then pull up there, always before the run-off runs out. The winner's donuts once well past
  // the line with nobody still racing close behind.
  static void Finishing(DriverState d,CarSetup c,CarState st,RaceCourse k,float u){
   if(d.FinishS<0f)d.FinishS=d.S;float past=d.S-d.FinishS,left=k.S[k.Count-1]-d.S;st.Reverse=false;
   if(d.DonutFor>0f){if(past>=RunOut&&d.ClearBehind&&u<14f){d.DonutUntil=d.Clock+d.DonutFor;d.DonutFor=0f;}else if(past>RunOut+80f)d.DonutFor=0f;}
   float need=u*u/(2f*Math.Max(3f,left-10f)),decel=Math.Max(d.Mine?5.5f:past<RunOut?1.2f:3.5f,need);
   st.ThrottleCmd=0f;st.BrakeCmd=u>.3f?Mathf.Clamp01(decel/Math.Max(1f,d.Brake)):1f;}
  // A loose moment (v9 handling on the edge): now and then the car moves around under the driver - the faster and the
  // more bent the road, the likelier and the bigger: the tail steps out (most of all on a rear-drive car), the nose
  // washes wide (front-drive), or a bump lifts both ends with a twitch. Soft, loose-tailed setups, the wet and a rattled
  // driver make it likelier. The physics does the rest: a wiggle and a catch, a slide, now and then a spin.
  static void Loose(DriverState d,CarSetup c,CarState st,RaceCourse k){float f=Mathf.Clamp(Freedom,0f,2f);
   if(k.Soft!=null&&k.Soft[Mathf.Clamp(st.Hint,0,k.Count-1)])return;if(f<=0f||d.LooseFor>0f||d.Finished||d.Launch>0f||d.Reversing>0f||st.Air||d.Landing>0f)return;float u=st.U,fast=Mathf.Clamp01((u-14f)/18f);if(fast<=0f)return;
   int here=Mathf.Clamp(st.Hint,0,k.Count-1);if(Math.Abs(k.Grade[k.At(here,d.S+40f)]-k.Grade[here])>.06f)return; // not with a crest or a dip coming: it takes off crossed up
   float bend=Math.Abs(k.K[Mathf.Clamp(st.Hint,0,k.Count-1)])>1f/150f?1.6f:.5f,soft=1.25f-.25f*Mathf.Clamp01((c.Stiffness-17f)/9f),tail=c.MuR<c.MuF*.95f?1.25f:1f;
   float p=.02f*f*fast*fast*bend*soft*tail*(1f+Mathf.Clamp01(Wet))*(1.25f-.5f*d.Composure)*Mathf.Clamp(MistakeLevel,.3f,2f);
   if(d.Rand()>=p)return;float r=d.Rand(),size=Mathf.Clamp((.12f+.12f*fast)*(.7f+.3f*f),.05f,.4f);
   if(r<(c.Drive==Drivetrain.Front?.25f:.6f)){d.LooseF=1f;d.LooseR=1f-size;} // the tail steps out
   else if(r<.85f){d.LooseF=1f-size;d.LooseR=1f;} // the nose washes wide
   else{d.LooseF=d.LooseR=1f-.6f*size;float side=d.Rand()<.5f?-1f:1f;d.LooseKick=bend>1f?side*(.06f+.1f*fast):0f;} // a bump: both ends light (in a bend a twitch)
   d.LooseLen=d.LooseFor=.35f+.35f*d.Rand();d.LoosePopped=false;d.Moments++;Moments++;}
  // Which way round to turn (+1 right, -1 left): across the road, the shorter way; facing nearly straight back (past 137
  // degrees), the way that swings the nose towards the open road, away from the side the car sits on (v10: at 180 degrees
  // the sign of the angle was a coin toss - a car pushed out to the verge's edge by a PIT turned into it, slid along it
  // and crept back down the course)
  // Room for a U-turn here: the road kerb to kerb, the verges past it (not on a bridge or in a tunnel), against the
  // car's turning circle.
  static bool UTurnRoom(CarSetup c,RaceCourse k,int i){float w=k.Hi[i]-k.Lo[i]+2f*RaceCourse.CarHalf+(k.Tunnel[i]||k.Raised[i]?0f:2f*EscapeRoom);return w>=2f*c.L/Mathf.Tan(c.SteerMax)+2f*c.HalfWidth+.5f;}
  static int TurnWay(float yaw,float lat){if(Math.Abs(yaw)>2.4f){int open=lat>.3f?-1:1;return (Mathf.Cos(yaw)>=0f?1:-1)*open;}return yaw>0f?-1:1;}
  // ---- the police in pursuit (v11; user: "make it to where they will take the quickest way to get to the racer and try to
  // bump, push, or corner bumper tip them off of the road ... make the police in pursuit indescribably smart") ----
  // A unit drives the car it chases' own course (RaceEngine joins it there by the quickest roads) with the same physics and
  // the same driving as the racers; on top, a tactic every step against its target:
  //  - out of reach (60 m+): flat out along the course - the course goes where the target goes;
  //  - the lead closing from behind: its nose to the target's rear quarter, then in - the PIT (PoliceContact spins it);
  //  - a flanker: alongside on the side with more road, then leaning in, to push it toward the kerb;
  //  - a unit that got ahead (an interceptor): slows in its path, covering its line - a rolling roadblock;
  //  - a target crawling or stopped: boxed in - the lead behind, the flanker beside, the third across its nose.
  // Every other car (traffic, other racers, fellow units) it avoids as any racer would.
  public static volatile bool PolicePit=true,PoliceShove=true;
  public const int TChase=0,TPit=1,TShove=2,TBlock=3,TBox=4;
  public static readonly string[] Tactics={"CHASING","GOING FOR THE PIT","ALONGSIDE TO SHOVE","BLOCKING AHEAD","BOXING IN"};
  static readonly List<Obstacle> policeObs=new List<Obstacle>(); // sim thread only
  static void Pursue(DriverState d,CarSetup c,CarState st,RaceCourse k,List<Obstacle> obs){
   policeObs.Clear();d.AttackOn=false;d.BackUp=false;Obstacle t=default(Obstacle);bool found=false;
   foreach(Obstacle o in obs){if(!found&&d.Target!=0&&o.Id==d.Target){t=o;found=true;}else policeObs.Add(o);}
   // the engine's word on where it is wins when the planner's look (only what's near this course) disagrees: on the way
   // in, the target's road isn't this one yet
   if(d.TargetKnown&&(!found||Math.Abs(t.S-d.TargetS)>12f)){if(!found){t.Half=1f;t.HalfLen=2.3f;}t.S=d.TargetS;t.Lat=d.TargetLat;t.Along=d.TargetV;t.Id=d.Target;found=true;}
   if(!found){d.Tactic=TChase;return;}
   float ahead=t.S-d.S,tv=Math.Max(0f,t.Along),reach=c.HalfLength+t.HalfLen;int j=k.At(st.Hint,t.S);float lo=k.Lo[j],hi=k.Hi[j],roomR=hi-t.Lat,roomL=t.Lat-lo;
   // (crawling or stopped close by: boxed in, whichever side of it the unit is - bench: units that had gone past a
   // racer stuck on the verge sat 15-30 m up the road "blocking" and it drove off between them)
   int tactic=tv<4f&&Math.Abs(ahead)<30f?TBox:ahead< -reach-1.5f?TBlock:ahead>60f?TChase:d.Role==1&&PoliceShove?TShove:PolicePit?TPit:PoliceShove?TShove:TChase;
   tactic=RaceMind.Tactic(d,c,st,k,t,ahead,tv,tactic,policeObs,PoliceShove); // v14: the officer's own choice
   d.Tactic=tactic;if(tactic==TChase)return;d.AttackOn=true;
   switch(tactic){
    case TPit:{if(d.PitSide==0||Math.Abs(t.Lat-d.Lat)>1.8f)d.PitSide=Math.Abs(t.Lat-d.Lat)>.3f?(d.Lat>t.Lat?1:-1):roomR>=roomL?1:-1; // the side it's on (straight behind: the side with more road)
     float onto=ahead<reach+.8f?c.HalfWidth+t.Half-.55f:t.Half+c.HalfWidth*.3f; // the nose on the rear corner, then leaning in
     d.AttackLat=t.Lat+d.PitSide*onto;d.AttackSpeed=ahead>16f?99f:tv+(ahead>reach+1f?3.2f:1.8f);break;}
    case TShove:{if(d.ShoveSide==0)d.ShoveSide=roomR>=roomL?1:-1; // the open side: pushed from there it goes toward the near kerb
     bool along=Math.Abs(ahead)<reach*.6f;d.AttackLat=t.Lat+d.ShoveSide*(c.HalfWidth+t.Half+(along?-.45f:.35f));
     d.AttackSpeed=ahead>reach*.4f?(ahead>20f?99f:tv+3f):ahead< -reach*.4f?Math.Max(0f,tv-2.5f):tv+(along?.6f:0f);break;}
    case TBlock:{ // ahead of it (an interceptor that got there first, or a unit it passed): in its path, letting it come up -
     // the further ahead, the slower - then on its nose, braking (gap: its nose to the unit's tail)
     float gap=-ahead-reach;d.AttackLat=t.Lat;d.AttackSpeed=gap>120f?Math.Min(tv*.4f,6f):gap>40f?tv*.7f:gap>12f?tv*.9f:Math.Max(0f,tv-3f);break;}
    default:{ // boxing it in: one tight on its tail, one beside it, one across its nose
     if(ahead< -reach*.5f){d.AttackLat=t.Lat;d.AttackSpeed=0f;d.BackUp=-ahead-reach>3f&&tv<1.5f;} // past it: stop in its way (backing up to it)
     else if(ahead<=reach*.5f){if(d.ShoveSide==0)d.ShoveSide=roomR>=roomL?1:-1;d.AttackLat=t.Lat+d.ShoveSide*(c.HalfWidth+t.Half+.4f);d.AttackSpeed=tv<1f?0f:tv;} // beside it: stay there
     else if(d.Role==0){float gap=ahead-reach;d.AttackLat=t.Lat;d.AttackSpeed=gap>1.2f?Math.Min(10f,(gap-1f)*.8f+.5f):0f;} // the lead: nose to its tail
     else if(d.Role==1){if(d.ShoveSide==0)d.ShoveSide=roomR>=roomL?1:-1;d.AttackLat=t.Lat+d.ShoveSide*(c.HalfWidth+t.Half+.4f);d.AttackSpeed=Math.Min(10f,ahead*.8f+2f);} // up alongside
     else{int side=roomR>=roomL?1:-1;d.AttackLat=t.Lat+side*(c.HalfWidth+t.Half+.6f);d.AttackSpeed=Math.Min(12f,6f+ahead);} // round it on the open side, then across its nose
     break;}}
   d.AttackLat=Mathf.Clamp(d.AttackLat,lo,hi);}
  // After the planner's pass (it went round everything else): the tactic's line and speed - the planner's line when it had
  // to dodge something on the way.
  static void Attack(DriverState d,CarSetup c,CarState st,RaceCourse k){if(!d.AttackOn)return;
   int h=st.Hint;float s,lat,frac;k.Project(st.Pos,ref h,out s,out lat,out frac);float want=d.AttackLat-k.LineAt(h,frac);
   d.DeltaTarget=d.Free?want:Mathf.Lerp(d.DeltaTarget,want,.35f);d.VTraffic=Math.Min(d.VTraffic,d.AttackSpeed);
   if(d.BackUp&&st.U<.6f&&d.TurnDir==0){d.Reversing=Math.Max(d.Reversing,.7f);d.EscapeSteer=0f;}} // straight back to its nose
  // A unit touching the car it chases (both the engine's, RaceEngine.Touch, and the bench's): a PIT when its nose meets the
  // target's rear quarter at speed - the tail pushed away, the car spun round; a shove when it leans in from alongside -
  // pushed sideways toward the kerb. 1 PIT, 2 shove, 0 neither (or cooling down); dv (world, m/s) and spin (rad/s, + to
  // the right) for the target.
  // v13 (the physics list: "PIT as real contact"): no set kick any more. A PIT or shove that lands starts a push: for the
  // next half second (a shove: 0.7 s) the unit keeps driving its nose into the target's rear corner (or its door into
  // the target's side) and the contact carries the force its tyres can give - its grip times its weight (Pushing).
  // Where that force lands on the target and how heavy and long the target is decide what it does: a light car's tail
  // goes round, a heavy truck shrugs it off. dv and spin stay zero (kept for the bench's old callers).
  public static int PoliceContact(DriverState pd,CarSetup pc,CarState ps,CarSetup tc,CarState ts,Vector3 cp,out Vector3 dv,out float spin){
   dv=Vector3.zero;spin=0f;if(!pd.Police||pd.Clock<pd.PitCool||ts.U<5f)return 0;
   Vector3 tl=cp-ts.Pos,pl=cp-ps.Pos;tl.y=pl.y=0f;float tz=Vector3.Dot(tl,ts.Fw),tx=Vector3.Dot(tl,ts.Rt),pz=Vector3.Dot(pl,ps.Fw);int side=tx>=0f?1:-1;
   if(PolicePit&&tz< -tc.HalfLength*.35f&&Math.Abs(tx)>tc.HalfWidth*.3f&&pz>pc.HalfLength*.4f){pd.PitCool=pd.Clock+6f;pd.PushKind=1;pd.PushSide=side;pd.PushUntil=PitPush;return 1;}
   if(PoliceShove&&Math.Abs(tz)<tc.HalfLength*.6f&&Math.Abs(tx)>tc.HalfWidth*.7f&&Math.Abs(Vector3.Dot(ps.Fw,ts.Fw))>.85f){pd.PitCool=pd.Clock+5f;pd.PushKind=2;pd.PushSide=side;pd.PushUntil=ShovePush;return 2;}
   return 0;}
  public const float PitPush=.5f,ShovePush=.7f;
  public static volatile float PushGrip=.6f; // the share of its own grip a unit puts through the contact (the bench: SR_PUSH)
  // A push under way, every sub-step (RaceEngine.Frame, the bench): while the unit is still on the target (its nose within
  // 0.9 m of the rear corner, or alongside within 0.7 m) the force goes into the target at that point, sideways across
  // it, and the same back into the unit. Clock: the unit's driver's clock (it moves once a step; the sub-step's own time
  // is passed in). False when the push is over.
  public static bool Pushing(DriverState pd,CarSetup pc,CarState ps,CarSetup tc,CarState ts,float dt){
   if(pd.PushKind==0)return false;pd.PushUntil-=dt;if(pd.PushUntil<=0f){pd.PushKind=0;return false;} // (PushUntil: seconds of it left)
   Vector3 at,from;float side=pd.PushSide;
   if(pd.PushKind==1){at=ts.Pos-ts.Fw*tc.HalfLength*.85f+ts.Rt*side*tc.HalfWidth;from=ps.Pos+ps.Fw*pc.HalfLength-ps.Rt*side*pc.HalfWidth*.6f;if(Flat(at-from)>.9f){pd.PushKind=0;return false;}}
   else{at=ts.Pos+ts.Rt*side*tc.HalfWidth;from=ps.Pos-ps.Rt*side*pc.HalfWidth;float along=Vector3.Dot(ps.Pos-ts.Pos,ts.Fw);if(Math.Abs(along)>tc.HalfLength+.5f||Math.Abs(Vector3.Dot(from-at,ts.Rt))>.7f){pd.PushKind=0;return false;}}
   float f=PushGrip*pc.MuF*pc.Mass*CarPhysics.G*(pd.PushKind==1?1f:.7f)*pd.PushScale;Vector3 j=-ts.Rt*side*f*dt;
   Vector3 offT=at-ts.Pos,offP=from-ps.Pos;offT.y=offP.y=0f;Apply(tc,ts,offT,j);Apply(pc,ps,offP,-j*.6f); // (the unit's own tyres take some of its reaction)
   return true;}
  static float Flat(Vector3 v){v.y=0f;return v.magnitude;}
  static readonly float[] tmpRoom=new float[4]; // sim thread only
  static float Signed(Vector3 from,Vector3 to){return Mathf.DeltaAngle(Mathf.Atan2(from.x,from.z)*Mathf.Rad2Deg,Mathf.Atan2(to.x,to.z)*Mathf.Rad2Deg)*Mathf.Deg2Rad;}

  // Walls (kerbs, barriers at the edge of the open road): each corner of the car against the course's kerb line;
  // a corner over it is pushed back and the car gets the impulse of the hit (bounce, scrape, spin). Returns the impact
  // speed of the hardest hit (m/s, 0 = none).
  // (v9: slack - metres past the kerb open to a car turning round after a spin; never on a bridge, an elevated road or
  // in a tunnel)
  public static float Walls(CarSetup c,CarState st,RaceCourse k,float slack=0f){Vector3 fw=st.Fw,rt=st.Rt;float worst=0f;
   for(int q=0;q<4;q++){float px=(q<2?1f:-1f)*c.HalfLength*.95f,py=((q&1)==0?-1f:1f)*c.HalfWidth*.95f;Vector3 off=fw*px+rt*py,p=st.Pos+off;
    int h=st.Hint;float s,lat,frac;k.Project(p,ref h,out s,out lat,out frac);float wall=k.WallSideAt(h,frac,lat)+(slack>0f&&!k.Tunnel[h]&&!k.Raised[h]&&(k.Deck==null||!k.Deck[h])?slack:0f),over=Math.Abs(lat)-wall;if(over<=0f)continue;
    Vector3 across=Vector3.Lerp(k.R[h],k.R[Math.Min(k.Count-1,h+1)],frac);across.y=0;across.Normalize();Vector3 n=-across*Math.Sign(lat);
    st.Pos+=n*over;
    Vector3 vc=st.Velocity+new Vector3(off.z,0f,-off.x)*st.R;float vn=Vector3.Dot(vc,n);if(vn>=0f)continue;
    float rn=Cross(off,n),kk=1f/c.Mass+rn*rn/c.Iz,jn=-(1f+.15f)*vn/kk;Vector3 imp=n*jn;
    Vector3 tan=vc-n*vn;float vt=tan.magnitude;if(vt>.01f){tan/=vt;float rt2=Cross(off,tan),kt=1f/c.Mass+rt2*rt2/c.Iz,jt=Math.Min(.35f*jn,vt/kt);imp-=tan*jt;}
    Apply(c,st,off,imp);if(-vn>worst){worst=-vn;LastWallCorner=off;LastWallNormal=n;}st.Knock=Math.Max(st.Knock,-vn);
    // v13 a trip: the kerb catches the car low down as it slides into it sideways - a roll about the wheels on that side
    // (the higher the centre of gravity, the harder; CarPhysics.Step decides whether it tips over or drops back)
    float sideways=Math.Abs(Vector3.Dot(n,rt));if(sideways>.6f&&jn>0f){float lever=Math.Max(0f,c.Height-.3f),ip=c.Ix+c.Mass*(c.Height*c.Height+c.Track*c.Track*.25f);st.TipKick+=-Math.Sign(Vector3.Dot(n,rt))*jn*sideways*lever/ip;}}
   float thing=RoadCollision.Hit(c,st,k);if(thing>worst){worst=thing;LastWallCorner=RoadCollision.LastAt;LastWallNormal=RoadCollision.LastIn;}return worst;} // v15: and the buildings along the road (v15 nav: only those - posts, trees, parked cars aren't solid)
  [ThreadStatic] public static Vector3 LastWallNormal; // v16: the way it pushed the car (into the bodywork)
  [ThreadStatic] public static Vector3 LastWallCorner; // where the hardest knock of the last Walls call was (from the CoG, world axes)
  // An impulse (N s, world) at offset off from the CoG: speed along and across, and spin.
  public static void Apply(CarSetup c,CarState st,Vector3 off,Vector3 imp){Vector3 dv=imp/c.Mass;st.U+=Vector3.Dot(dv,st.Fw);st.V+=Vector3.Dot(dv,st.Rt);st.R+=Cross(off,imp)/c.Iz;}
  // 2D cross product for this yaw sense (+ = turning right): torque of force f at offset r.
  public static float Cross(Vector3 r,Vector3 f){return r.z*f.x-r.x*f.z;}
  internal static float CrossY(Vector3 r,Vector3 f){return Cross(r,f);}internal static void Push(CarSetup c,CarState st,Vector3 off,Vector3 imp){Apply(c,st,off,imp);} // (RoadCollision)
  // Damage to a car from an impact (closing speed m/s) against something of mass `other` (kg; 0 = a wall): health
  // points (0..100); a 3 m/s knock ~4, 8 m/s ~29, 14 m/s ~88 between equal cars.
  // Damage in health points (100 = the whole car). Racing contact is free: bumps and kerb knocks below 4 m/s and drops
  // under 5 m/s (a 1.3 m fall) cost nothing; past that it climbs with the square of the speed (and in a bump with the
  // other car's weight). DamageLevel: the panel's car damage (0 none, 1 normal, 2 brutal).
  public static volatile float DamageLevel=1f;
  public static float ImpactDamage(float closing,float mass,float other){if(closing<=4f)return 0f;float share=other<=0f?.8f:Mathf.Clamp(2f*other/(mass+other),.3f,1.8f),v=closing-4f;return DamageLevel*.55f*v*v*share;}
  public static float WallDamage(float impact){if(impact<=4f)return 0f;float v=impact-4f;return DamageLevel*.6f*v*v;}
  public static float LandingDamage(float down){if(down<=5f)return 0f;float v=down-5f;return DamageLevel*2f*v*v;}
 }
}
