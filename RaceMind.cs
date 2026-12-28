using System;
using System.Collections.Generic;
using UnityEngine;
namespace CitiesStreetRacing {
 // The racers' and police officers' minds (v14, 2026-11-02; user: "add 60 new ways to improve the AI for the police and
 // racers to make them smarter and more spontaneous, free willed to choose their own decisions").
 // Each driver has feelings that rise and fade with what happens to them (confidence, frustration, fear, anger, fatigue,
 // morale) and, every second or two at a moment of its own, weighs what it could do next - each option's worth from the
 // race in front of it and its personality, plus a random part whose size is its own temperament times the panel's
 // Free will - then commits to the best for a few seconds (no dithering). The choice steers the driving it already has:
 // the pace of its speed plan (MindPace), where it sits on the road (MindLat), a speed it holds to (MindCap), how keen it
 // is on nitro (NitroWant), and the attack, defend, hunt and slingshot moves of RaceDriver.
 //  Racers (R1-R30)                                      Police (P1-P30)
 //  R1 confidence up with each car passed                P1 a temperament each: cautious, steady or hard
 //  R2 passed: confidence down, temper up                P2 morale: up early in a chase, wearing down in a long one
 //  R3 fear after a spin or a hit, fading over 15 s      P3 tactics chosen by their worth, with free will
 //  R4 anger at whoever hit them: a nemesis             P4 committed to a tactic for a while (no flip-flopping)
 //  R5 frustration stuck behind a slower car             P5 no PIT over 38 m/s - too dangerous
 //  R6 fatigue in long races (focus slips)               P6 no PIT in a bend - a rolling block before it instead
 //  R7 veterans keep their focus                         P7 no PIT on a narrow road - wait for room
 //  R8 options weighed with free will, commit 1.5-5 s    P8 no PIT in heavy traffic - shadow it
 //  R9 push: closing in (harder, nitro)                   P9 shadowing early in a chase, waiting for back-up
 //  R10 attack: alongside or just behind and faster      P10 learns: PITs dodged twice - shove or block instead
 //  R11 defend: a faster car right behind                P11 hard officers PIT from further out
 //  R12 hunt a slipstream on the straights              P12 cautious ones keep a bigger gap
 //  R13 spare hot or worn tyres                         P13 hunting: the racer pulling away - more pace, more risk
 //  R14 out of the slipstream when the engine runs hot  P14 drafting the racer on a straight to close in
 //  R15 nitro saved for a pass or the last part         P15 taking the inside of a bend to cut the racer off
 //  R16 the final charge                                P16 spacing: not nose to tail with another car
 //  R17 a comfortable lead: ease off, save the car      P17 a careful approach in a box, then the squeeze
 //  R18 damaged: nurse it home                          P18 a quiet approach, then the burst to close
 //  R19 patience: wait for the straight to pass         P19 fear after its own crash: less aggression
 //  R20 frustration boils over: a dive anywhere         P20 anger at a racer who rammed it
 //  R21 a brake-check on a tailgating nemesis (dirty)   P21 morale up after a PIT that worked
 //  R22 showing off: drifters alone hang the tail out   P22 fatigue: slower reactions late in a long chase
 //  R23 revenge: hunting its nemesis                    P23 careful in the wet
 //  R24 escort: shielding a teammate from a rival      P24 careful at the course's trouble spots
 //  R25 careful at the course's trouble spots           P25 retiring a wrecked car from the chase
 //  R26 the wet: cautious drivers lift, hotheads don't  P26 giving up a hopeless chase (far, long, losing)
 //  R27 a line of its own, wandering a little           P27 boxing: holding the squeeze on a crawling racer
 //  R28 confidence in its pace                          P28 block chosen when ahead of the racer
 //  R29 room for a car alongside (clean drivers)        P29 surprise: a sudden change of tactic now and then
 //  R30 learns a rival's defending side, passes the     P30 the chase's rhythm: a breather after a failed move
 //      other way
 // v17 a racer hunted in a police chase run (DriverState.Hunted; never in a race or an ordinary pursuit): H1 no easing
 // off when alone and no last part to save the nitro or a charge for; H2 flee - a unit within 40 m behind: the nitro on
 // the next straight and pushing on; H3 the side a unit comes up on is covered; H4 a hothead leans on a unit alongside
 public sealed class Mind {
  public float Confidence=.5f,Frustration,Fear,Anger,Fatigue,Focus=1f,Morale=.7f,Temper,Wander,Clock,NextThink,Until,ChaseTime,LastGap=-1f,LastHealth=1f,BreatherUntil,Shoot;
  public RaceMind.Intent Now;public int CopTactic=-1;public ushort Nemesis,LastAhead;public int Passed,PassedBy,Dodged,InsideDefends,OutsideDefends,PitTries;public bool WasAlongside;
 }
 public static class RaceMind {
  public enum Intent:byte{Cruise,Push,Attack,Defend,Draft,Conserve,Cool,Charge,Ease,Nurse,Patience,Dive,ShowOff,Revenge,Escort,Flee}
  public static volatile bool On=true;public static volatile float FreeWill=.35f; // panel: the minds on/off, how much of a choice is their own whim
  public static int Decisions,Dives,BrakeChecks,Escorts,Revenges,CopShadows,CopSwitches,CopGiveUps; // counts (the bench, the panel)
  const int TChase=0,TPit=1,TShove=2,TBlock=3,TBox=4;
  static float Gumbel(DriverState d){float u=Mathf.Clamp(d.Rand(),1e-4f,.9999f);return -Mathf.Log(-Mathf.Log(u));}

  // ---- every step (RaceDriver.Plan, after the aggression of the moment) ----
  internal static void Think(DriverState d,CarSetup c,CarState st,RaceCourse k,List<Obstacle> obs){
   if(!On||d.Human||d.Civil){Reset(d);return;}
   Mind m=d.Mind;if(m==null){m=d.Mind=new Mind{Temper=d.Rand(),Wander=d.Rand()*6.28f,NextThink=d.Rand()*1.5f};
    if(d.Police){float r=d.Rand();m.Temper=r<.3f?0f:r<.8f?.5f:1f;}} // P1 cautious, steady or hard
   float dt=CarPhysics.StepSeconds,u=Math.Max(0f,st.U),me=d.S;m.Clock+=dt;
   // ---- what's round it ----
   Obstacle ahead=default(Obstacle),behind=default(Obstacle),mateAhead=default(Obstacle);bool hasAhead=false,hasBehind=false,hasMate=false,alongside=false;float gapA=999f,gapB=999f;int traffic=0;
   foreach(Obstacle o in obs){float s=o.S-me;if(!o.Racer){if(Math.Abs(s)<30f)traffic++;continue;}
    if(d.Team>0&&o.Team==d.Team){if(s>3f&&s<25f&&(!hasMate||s<mateAhead.S-me)){mateAhead=o;hasMate=true;}continue;}
    if(s>0f&&s<gapA){gapA=s;ahead=o;hasAhead=true;}if(s<0f&&-s<gapB){gapB=-s;behind=o;hasBehind=true;}if(Math.Abs(s)<4f&&Math.Abs(o.Lat-d.Lat)<2.6f)alongside=true;}
   // v17 hunted: the unit nearest behind it or alongside (unitGap: metres behind; under 4.5 it is alongside)
   Obstacle unit=default(Obstacle);bool hasUnit=false;float unitGap=999f;
   if(d.Hunted)foreach(Obstacle o in obs){if(!o.Racer||o.Team!=RaceEngine.PoliceTeam)continue;float back=me-o.S;if(back>-4.5f&&back<unitGap){unitGap=back;unit=o;hasUnit=true;}}
   // R1/R2 places changed hands nearby: the car that was just ahead is now behind (passed it) or the other way
   if(hasAhead&&m.LastAhead!=0&&ahead.Id!=m.LastAhead){bool passedIt=false;foreach(Obstacle o in obs)if(o.Racer&&o.Id==m.LastAhead&&o.S<me){passedIt=true;break;}
    if(passedIt){m.Passed++;m.Confidence=Math.Min(1f,m.Confidence+.08f);m.Frustration=Math.Max(0f,m.Frustration-.3f);}}
   if(hasBehind&&gapB<3f&&behind.Along>u+.5f&&!m.WasAlongside){m.PassedBy++;m.Confidence=Math.Max(0f,m.Confidence-.05f);m.Temper=Math.Min(1f,m.Temper+.02f);}m.WasAlongside=alongside;
   m.LastAhead=hasAhead?ahead.Id:(ushort)0;
   // R3/R4/P19/P20 a hit: fear, and anger at whoever was there
   if(d.Health<m.LastHealth-.03f){m.Fear=Math.Min(1f,m.Fear+.5f);ushort who=hasAhead&&gapA<6f?ahead.Id:hasBehind&&gapB<6f?behind.Id:(ushort)0;if(who!=0&&(d.Police?who==d.Target:true)){m.Nemesis=who;m.Anger=Math.Min(1f,m.Anger+.5f);}}
   if(d.Spinning)m.Fear=Math.Min(1f,m.Fear+.3f*dt);m.LastHealth=d.Health;
   m.Fear=Math.Max(0f,m.Fear-dt/15f);m.Anger=Math.Max(0f,m.Anger-dt/40f);
   // R5 stuck behind something slower
   bool stuck=hasAhead&&gapA<14f&&ahead.Along<u+.5f&&Math.Abs(ahead.Lat-d.Lat)<2f&&u>6f;m.Frustration=Mathf.Clamp01(m.Frustration+(stuck?.05f:-.03f)*dt*(.6f+m.Temper));
   // R6/R7/P22 fatigue: long races wear on the less experienced (a veteran keeps its focus)
   float sn=Mathf.Clamp01((d.Skill-.9f)/.1f);m.Fatigue=Mathf.Clamp01((m.Clock-180f)/600f)*(d.Persona==Persona.Veteran?.3f:1f-.6f*sn);m.Focus=1f-.4f*m.Fatigue;d.Composure=Math.Min(d.Composure,d.ComposureBase*(.85f+.15f*m.Focus));
   if(d.Police){Cop(d,c,st,k,m,u,traffic,dt);return;}
   // ---- the racer's choice ----
   float progress=k.FinishAt<1e8f&&k.FinishAt>1f?Mathf.Clamp01(me/k.FinishAt):0f;
   bool straight=Math.Abs(k.CurvatureAt(st.Hint,me+u*1.5f+20f))<1f/250f&&Math.Abs(k.CurvatureAt(st.Hint,me+u*3f+40f))<1f/200f;
   bool bendSoon=Math.Abs(k.CurvatureAt(st.Hint,me+u*1.2f+15f))>1f/90f;
   bool brakeZone=d.Profile!=null&&u>8f&&d.Profile[Mathf.Clamp(k.At(st.Hint,me+u*1.6f+20f),0,d.Profile.Length-1)]<u*.8f;
   if(m.Clock>=m.NextThink||m.Clock>=m.Until&&m.Now!=Intent.Cruise){Decisions++;float noise=FreeWill*(.5f+m.Temper);
    float[] w=worth??(worth=new float[16]);Array.Clear(w,0,16);
    w[(int)Intent.Cruise]=.3f;
    w[(int)Intent.Push]=hasAhead&&gapA<60f&&ahead.Along<u+1f?.5f+.3f*m.Confidence:0f; // R9
    w[(int)Intent.Attack]=hasAhead&&gapA>3f&&gapA<12f&&ahead.Along<u+1f&&brakeZone?.6f+.4f*d.AggressionNow+.3f*m.Confidence:0f; // R10
    w[(int)Intent.Defend]=hasBehind&&gapB<12f&&behind.Along>u-.5f?.55f+.3f*(1f-m.Confidence)+(d.Persona==Persona.Dirty?.2f:0f):0f; // R11
    w[(int)Intent.Draft]=hasAhead&&gapA>8f&&gapA<35f&&straight?.6f:0f; // R12
    w[(int)Intent.Conserve]=(st.TempGrip<.93f||st.Grip[0]+st.Grip[1]+st.Grip[2]+st.Grip[3]<3.7f)&&progress<.75f?.55f:0f; // R13
    w[(int)Intent.Cool]=st.EngineT>.95f?.5f+(st.EngineT-.95f)*4f:0f; // R14
    w[(int)Intent.Charge]=progress>.8f&&hasAhead&&gapA<45f?.8f+.4f*m.Confidence:0f; // R16
    w[(int)Intent.Ease]=!hasAhead&&(!hasBehind||gapB>120f)&&progress>.2f&&progress<.92f?.45f*(1f-d.AggressionNow):0f; // R17
    w[(int)Intent.Nurse]=d.Health<.5f?.7f:0f; // R18
    w[(int)Intent.Patience]=stuck&&bendSoon&&m.Frustration<.7f?.55f+.3f*sn:0f; // R19
    w[(int)Intent.Dive]=stuck&&m.Frustration>.7f?.5f+.6f*m.Temper:0f; // R20
    w[(int)Intent.ShowOff]=d.Drifter&&d.Style>0&&!hasAhead&&(!hasBehind||gapB>40f)&&progress<.95f?.4f+.3f*m.Confidence:0f; // R22
    w[(int)Intent.Revenge]=m.Nemesis!=0&&m.Anger>.3f&&NemesisAhead(obs,me,m.Nemesis,60f)?.6f+.6f*m.Anger:0f; // R23
    w[(int)Intent.Escort]=hasMate&&hasBehind&&gapB<20f?.55f:0f; // R24
    if(d.Drifter&&d.Style>0){w[(int)Intent.Conserve]=0f;w[(int)Intent.Ease]*=.3f;if(w[(int)Intent.ShowOff]>0f)w[(int)Intent.ShowOff]+=.35f;} // a drifter is out to drift: cooked tyres are part of it
    if(d.Hunted){w[(int)Intent.Ease]=0f;w[(int)Intent.Charge]=0f;w[(int)Intent.Conserve]*=.4f;w[(int)Intent.Flee]=RunRules.FleeWorth(hasUnit,unitGap,m.Fear);} // H1 H2: no easing off, no last part to charge in, the tyres matter less; breaking away from a unit close behind
    int best=0;float top=float.MinValue;for(int i=0;i<w.Length;i++){if(w[i]<=0f&&i!=0)continue;float v=w[i]+noise*Gumbel(d)*.35f;if(v>top){top=v;best=i;}}
    Intent was=m.Now;m.Now=(Intent)best;m.Until=m.Clock+1.5f+3.5f*d.Rand();m.NextThink=m.Clock+.8f+1.2f*d.Rand();
    if(m.Now==Intent.Dive&&was!=Intent.Dive)Dives++;if(m.Now==Intent.Revenge&&was!=Intent.Revenge)Revenges++;if(m.Now==Intent.Escort&&was!=Intent.Escort)Escorts++;}
   // ---- what it means for the driving ----
   float pace=1f,lat=0f,cap=float.MaxValue,nitro=1f;
   switch(m.Now){
    case Intent.Push:nitro=1.3f;break;
    case Intent.Attack:if(hasAhead&&gapA>3f&&gapA<12f&&brakeZone&&d.Clock>=d.AttackUntil){d.AttackUntil=d.Clock+1.8f;d.AttackSide=PassSide(m,ahead,d,k,st);}nitro=1.6f;break; // R10 + R30
    case Intent.Defend:if(hasBehind&&gapB>2.5f&&d.Clock>=d.DefendUntil){int hj=Mathf.Clamp(k.At(st.Hint,me+u*1.2f+15f),0,k.Count-1);float kb=k.CurvatureAt(st.Hint,me+u*1.2f+15f);d.DefendUntil=d.Clock+1.6f;d.DefendLat=kb>=0f?k.Hi[hj]-1.2f:k.Lo[hj]+1.2f;}break; // R11: cover the inside of the next bend before the attacker gets there (not alongside it)
    case Intent.Draft:if(hasAhead)lat=Mathf.Clamp(ahead.Lat-d.Lat,-1.2f,1.2f);if(hasAhead&&gapA<10f&&bendSoon&&d.Clock>=d.SlingUntil)d.SlingUntil=d.Clock+1.4f;nitro=.3f;break; // R12: into its tow, out at the end
    case Intent.Conserve:pace=.97f;d.TrickCool=Math.Max(d.TrickCool,1f);nitro=.5f;break; // R13
    case Intent.Cool:pace=.99f;if(d.Draft)lat=1.5f;nitro=0f;break; // R14
    case Intent.Charge:d.AggressionNow=Math.Min(1f,d.AggressionNow+.12f);nitro=3f;break; // R16
    case Intent.Ease:pace=.985f;nitro=.3f;break; // R17
    case Intent.Nurse:pace=.95f;nitro=0f;break; // R18
    case Intent.Patience:if(hasAhead)cap=Math.Max(4f,ahead.Along+.5f);nitro=.2f;break; // R19
    case Intent.Dive:if(hasAhead&&gapA>3f&&gapA<12f&&brakeZone&&d.Clock>=d.AttackUntil){d.AttackUntil=d.Clock+2.2f;d.AttackSide=PassSide(m,ahead,d,k,st);}d.AggressionNow=Math.Min(1f,d.AggressionNow+.25f);nitro=2f;break; // R20
    case Intent.ShowOff:d.TrickCool=Math.Min(d.TrickCool,.5f);break; // R22: tricks on cue
    case Intent.Revenge:d.AggressionNow=Math.Min(1f,d.AggressionNow+.3f);if(NemesisAhead(obs,me,m.Nemesis,20f)&&d.Clock>=d.AttackUntil){d.AttackUntil=d.Clock+2f;d.Grudge=m.Nemesis;d.GrudgeUntil=d.Clock+6f;}break; // R23
    case Intent.Flee:nitro=straight?3f:1.5f;d.EvadeUntil=Math.Max(d.EvadeUntil,d.Clock+1.2f);break; // H2: break away - the nitro on the next straight, and pushing on
    case Intent.Escort:if(hasBehind){lat=Mathf.Clamp(behind.Lat-d.Lat,-1.5f,1.5f);cap=Math.Max(u-1f,behind.Along-.5f);}break;} // R24: in the rival's way, a touch slower
   // R15 nitro: kept for a pass or the last part of the race, unless the mind wants it now
   if(m.Now!=Intent.Charge&&!d.Hunted&&progress>0f&&progress<.7f)nitro*=.55f; // (H1: one who is hunted has no last part to keep it for)
   // R21 a brake-check: a dirty driver with its nemesis right on its bumper
   if(d.Persona==Persona.Dirty&&hasBehind&&gapB<6f&&behind.Id==m.Nemesis&&d.Rand()<.04f&&!bendSoon){cap=Math.Min(cap,u*.82f);BrakeChecks++;}
   // R25 the course's trouble spots coming up: a touch more careful (the more frightened, the more)
   if(k.Memory!=null&&TrackMemory.Learning){int b=k.Memory.Bin(me+u*1.5f+15f);if(k.Memory.Incidents[b]>0)pace*=1f-Math.Min(.04f,.01f*k.Memory.Incidents[b])*(1f+m.Fear);}
   // R26 the wet: the careful lift, a hothead doesn't
   if(RaceDriver.Wet>.1f&&d.Persona!=Persona.Hothead)pace*=1f-.03f*RaceDriver.Wet*(1f-m.Temper);
   // R3 frightened: a little slower; R28 confident: a little quicker
   pace*=(1f-.05f*m.Fear)*(1f-.02f*Math.Max(0f,.5f-m.Confidence)); // (never past the plan: it's at the tyres' limit already)
   // H3 a unit coming up behind on one side is covered: over in front of it before it gets alongside for the PIT
   // (RaceDriver.Avoid holds that line); one further back on a straight: a drift towards its side. H4 a hothead (or a
   // dirty driver that unit has hit) leans on a unit alongside, door to door
   if(d.Hunted&&hasUnit){float side=unit.Lat-d.Lat;
    if(unitGap>=4.5f&&unitGap<16f&&Math.Abs(side)>.8f&&unit.Along>u-2f&&d.Clock>=d.DefendUntil){d.DefendLat=Mathf.Lerp(d.Lat,unit.Lat,.7f);d.DefendUntil=d.Clock+1.2f;}
    else if(unitGap>=16f&&unitGap<40f&&straight&&lat==0f)lat=Mathf.Clamp(side,-1.2f,1.2f);
    if(Math.Abs(unitGap)<3.5f&&Math.Abs(side)-c.HalfWidth-unit.Half<1.4f&&u>8f&&d.Clock>=d.LeanUntil+3f&&RunRules.Leans(d.Persona,m.Anger,m.Nemesis==unit.Id)){d.LeanUntil=d.Clock+1.1f+.6f*d.Rand();d.LeanOn=unit.Id;RaceDriver.Leans++;Popups.Add(d.Id,"DOOR TO DOOR",3);}}
   // R27 a line of its own: wandering slowly by up to 0.3 m when nothing is near; R29 room for a car alongside (clean drivers)
   m.Wander+=dt*(.2f+.2f*m.Temper);if(!alongside&&lat==0f&&straight)lat=.15f*Mathf.Sin(m.Wander);
   if(alongside&&(d.Persona==Persona.Clean||d.Persona==Persona.Veteran)){foreach(Obstacle o in obs)if(o.Racer&&Math.Abs(o.S-me)<4f&&Math.Abs(o.Lat-d.Lat)<2.6f){lat=Mathf.Clamp(lat-Math.Sign(o.Lat-d.Lat)*.5f,-1.5f,1.5f);break;}}
   // in traffic the line is the avoidance's alone: the mind's moves and holds there only put racers into cars
   if(traffic>=3){lat=0f;if(m.Now==Intent.Escort||m.Now==Intent.Defend)cap=float.MaxValue;}
   d.MindPace=Mathf.Clamp(pace,.9f,1f);d.MindLat=lat;d.MindCap=cap;d.NitroWant=nitro;}

  // (kept from one decision to the next, a set for each thread: nothing for the garbage collector)
  [ThreadStatic] static float[] worth,tacticWorth;
  // R30 which side to pass a rival on: the side it defends less (counted as it defends), else the inside of the next bend
  static int PassSide(Mind m,Obstacle o,DriverState d,RaceCourse k,CarState st){if(o.Id==m.Nemesis||o.Id==d.Rival){if(o.Lat<d.Lat-1f)m.InsideDefends++;else if(o.Lat>d.Lat+1f)m.OutsideDefends++;}
   float kb=k.CurvatureAt(st.Hint,d.S+20f);int inside=kb>=0f?1:-1;return m.InsideDefends>m.OutsideDefends+1?-inside:inside;}
  static bool NemesisAhead(List<Obstacle> obs,float me,ushort id,float within){foreach(Obstacle o in obs)if(o.Racer&&o.Id==id){float a=o.S-me;return a>-4f&&a<within;}return false;}
  static void Reset(DriverState d){d.MindPace=1f;d.MindLat=0f;d.MindCap=float.MaxValue;d.NitroWant=1f;}

  // ---- a police officer's mind: its mood; the tactic is chosen in Tactic (RaceDriver.Pursue) ----
  static void Cop(DriverState d,CarSetup c,CarState st,RaceCourse k,Mind m,float u,int traffic,float dt){
   m.ChaseTime+=dt;
   m.Morale=Mathf.Clamp01(m.Morale+(m.ChaseTime<30f?.01f:-.002f)*dt*10f); // P2
   float pace=1f,cap=float.MaxValue,lat=0f;
   float gap=d.TargetKnown?d.TargetS-d.S:999f,closing=m.LastGap>=0f?(m.LastGap-gap)/dt:0f;m.LastGap=gap;
   if(d.TargetKnown&&gap>30f&&closing<-.5f){d.AggressionNow=Math.Min(1f,d.AggressionNow+.15f);} // P13 it's getting away: hunt
   if(m.Temper<.25f&&d.TargetKnown&&gap>0f&&gap<10f)cap=Math.Max(4f,d.TargetV); // P12 a cautious officer keeps its distance
   if(d.TargetKnown&&gap>5f&&gap<25f&&Math.Abs(k.CurvatureAt(st.Hint,d.S+30f))<1f/250f)lat=Mathf.Clamp(d.TargetLat-d.Lat,-1.2f,1.2f); // P14 into its tow on a straight
   else if(d.TargetKnown&&gap>-3f&&gap<12f){float kb=k.CurvatureAt(st.Hint,d.S+15f);if(Math.Abs(kb)>1f/80f)lat=Mathf.Clamp(Math.Sign(kb)*1.2f-(d.Lat-d.TargetLat)*.3f,-1.5f,1.5f);} // P15 the inside of the bend: cut it off
   if(m.Now==Intent.Cruise&&m.Clock<8f)pace*=.97f; // P18 a quiet approach first
   if(RaceDriver.Wet>.1f)pace*=1f-.04f*RaceDriver.Wet*(1f-m.Temper); // P23
   if(k.Memory!=null&&TrackMemory.Learning){int b=k.Memory.Bin(d.S+u*1.5f+15f);if(k.Memory.Incidents[b]>0)pace*=.97f;} // P24
   pace*=(1f-.06f*m.Fear)*(.95f+.06f*m.Morale);d.AggressionNow=Mathf.Clamp01(d.AggressionNow+.25f*m.Anger-.2f*m.Fear+.1f*(m.Temper-.5f)); // P19 P20 P1
   d.MindPace=Mathf.Clamp(pace,.85f,1f);d.MindCap=cap;d.MindLat=lat;d.NitroWant=1f;}
  // P3-P11 P16 P17 P21 P25-P30: the tactic, chosen from the rules' one (RaceDriver.Pursue) by its worth now
  internal static int Tactic(DriverState d,CarSetup c,CarState st,RaceCourse k,Obstacle t,float ahead,float tv,int rules,List<Obstacle> others,bool shoveOk){
   Mind m=d.Mind;if(!On||m==null)return rules;
   if(d.Health<.35f||m.ChaseTime>300f&&ahead>150f&&m.Morale<.3f){if(m.CopTactic!=-2){m.CopTactic=-2;CopGiveUps++;}d.MindPace=.8f;return TChase;} // P25 P26 out of it
   if(m.Clock<m.BreatherUntil)return TChase; // P30 a breather after a move that failed
   int j=Mathf.Clamp(k.At(st.Hint,t.S),0,k.Count-1);float width=k.Hi[j]-k.Lo[j],kb=Math.Abs(k.CurvatureAt(st.Hint,t.S+20f));int traffic=0;foreach(Obstacle o in others)if(!o.Racer&&Math.Abs(o.S-d.S)<35f)traffic++;
   bool canPit=rules==TPit||rules==TShove;
   // P16 spacing: another car right ahead of the unit (a colleague, traffic): a lane over
   foreach(Obstacle o in others){float a=o.S-d.S;if(a>2f&&a<8f&&Math.Abs(o.Lat-d.Lat)<1.8f&&o.Along<st.U+1f){d.MindLat=Mathf.Clamp(d.MindLat+(o.Lat>d.Lat?-1.2f:1.2f),-1.8f,1.8f);break;}}
   if(m.Clock<m.Until&&m.CopTactic>=0&&!(m.CopTactic==TPit&&!canPit))return m.CopTactic; // P4 committed
   if(m.Clock<m.Until&&m.CopTactic>=0&&m.CopTactic!=rules)CopSwitches++;
   float noise=FreeWill*(.5f+m.Temper);float[] w=tacticWorth??(tacticWorth=new float[5]);Array.Clear(w,0,5);
   w[TChase]=.3f+(m.ChaseTime<6f&&ahead>15f?.5f:0f); // P9 waiting for back-up early on
   w[TPit]=rules==TPit?.6f+.4f*m.Temper+.2f*m.Morale:0f;w[TShove]=canPit&&shoveOk?.4f+.3f*m.Temper:0f;
   w[TBlock]=rules==TBlock||ahead<-3f?.7f:0f; // P28 ahead of it: block
   w[TBox]=rules==TBox?.9f:0f; // P27 a crawling racer: the squeeze
   if(tv>38f){w[TPit]=0f;w[TShove]*=.4f;} // P5 too fast to PIT
   if(kb>1f/90f&&ahead<-1f)w[TBlock]+=.5f;else if(kb>1f/90f){w[TPit]*=.2f;w[TShove]*=.4f;} // P6 a bend: block before it, no PIT in it
   if(width<7f){w[TPit]*=.2f;} // P7 narrow
   if(traffic>=4){w[TPit]=0f;w[TShove]*=.3f;w[TChase]+=.6f;if(m.CopTactic!=TChase)CopShadows++;} // P8 heavy traffic: shadow
   if(m.Dodged>=2){w[TPit]*=.3f;w[TShove]+=.3f;w[TBlock]+=.2f;} // P10 learned: its PITs don't work on this one
   if(m.Temper>.75f&&ahead>-reachOf(c)&&ahead<8f)w[TPit]*=1.4f; // P11 hard officers go for it
   int best=TChase;float top=float.MinValue;for(int i=0;i<5;i++){if(w[i]<=0f&&i!=TChase)continue;float v=w[i]+noise*Gumbel(d)*.3f;if(v>top){top=v;best=i;}}
   if(d.Rand()<.03f*FreeWill&&best!=TBox){best=w[TBlock]>0f?TBlock:best;} // P29 a surprise now and then
   if(m.CopTactic==TPit&&best!=TPit&&m.PitTries>0){m.Dodged++;m.BreatherUntil=m.Clock+2f;} // P10 P30 the last PIT didn't do it
   if(best==TPit)m.PitTries++;m.CopTactic=best;m.Until=m.Clock+2f+2f*d.Rand();
   if(best==TBox)d.MindCap=Math.Max(2f,tv+1.5f); // P17 into the box carefully
   return best;}
  static float reachOf(CarSetup c){return c.HalfLength+2.3f;}
  // P21 a PIT that spun the racer: morale up (the engine tells the unit)
  public static void PitWorked(DriverState d){if(d.Mind!=null){d.Mind.Morale=Math.Min(1f,d.Mind.Morale+.2f);d.Mind.Dodged=0;}}
 }
}
