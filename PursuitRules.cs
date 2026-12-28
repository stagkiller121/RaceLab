using System;
using UnityEngine;
namespace CitiesStreetRacing {
 // Pursuit v2 rules (GTA / Need for Speed style), pure so they are tested offline.
 // - Police only know where the suspect is while a unit sees them: within the sight distance, same level, clear line.
 // - Out of sight, a cooldown runs (search phase); being seen again resets it. The suspect escapes when it completes.
 //   Higher heat makes it longer. There is no time limit: a chase ends with an escape or an arrest.
 // - Heat rises with time and with incidents (spike hits, PIT manoeuvres): more units, then roadblocks, then spikes.
 // Who calls the police on a race, from the area (v11, Street.CallChance): people, noise and traffic, each 0-1 (more is
 // clipped) - 5% plus up to 45%, 25% and 25%, a fifth less at night (fewer about to see it), 2-95%.
 public static class PoliceCallRules {
  public static int Chance(float people,float noise,float traffic,bool night){float c=5f+45f*Clip(people)+25f*Clip(noise)+25f*Clip(traffic);if(night)c*=.8f;return Math.Max(2,Math.Min(95,(int)Math.Round(c)));}
  static float Clip(float v){return Math.Max(0f,Math.Min(1f,v));}
 }
 public static class PursuitRules {
  public const float DefaultSight=150f,FootSight=60f,DefaultEvade=15f,EvadePerHeat=2f,ArrestReach=20f,ArrestSeconds=2f;
  public static bool InSight(float distance,float dy,float sight){return distance<=sight&&Math.Abs(dy)<6f;}
  // Seconds out of sight before the suspect is gone: base evade time plus 2 s per heat level above 1.
  public static float EvadeTime(float evade,int heat){return Math.Max(3f,evade)+EvadePerHeat*Math.Max(0,heat-1);}
  public static bool Escaped(float unseen,float evade,int heat){return unseen>=EvadeTime(evade,heat);}
  // Heat 1-5: time in pursuit (30 / 75 / 120 / 180 s) plus one level per two incidents.
  public static int Heat(float elapsed,int incidents){int h=elapsed<30?1:elapsed<75?2:elapsed<120?3:elapsed<180?4:5;return Math.Min(5,h+Math.Max(0,incidents)/2);}
  // Units allowed: the patrol slider at heat 1, one more per heat level, at most 8.
  public static int Units(int heat,int baseUnits){return Math.Max(1,Math.Min(8,baseUnits+Math.Max(0,heat-1)));}
  // Boxed in: stopped 3 s with two units close on two sides.
  public static bool Boxed(float stopped,int nearby,int sides){return stopped>=3&&nearby>=2&&sides>=2;}
  // v13 surrounded: three units or more within RingReach on three sides or more, the suspect under 3 m/s (RingSeconds of it);
  // stuck beside a unit: not StillReach from where it stood for more than StillSeconds, a unit within BesideReach
  public const float RingReach=10f,RingSeconds=1f,StillReach=2f,StillSeconds=5f,BesideReach=7f;
  public static bool Surrounded(int units,int sides,float speed){return units>=3&&sides>=3&&speed<3f;}
  public static bool StuckBeside(float still,float closest){return still>StillSeconds&&closest<BesideReach;}
  // Where to put a roadblock / spike strip on the suspect's route: further ahead the faster they go.
  public static float BlockAhead(float speed){return Mathf.Clamp(120f+speed*14f,140f,320f);}
  public static float SpikeAhead(float speed){return Mathf.Clamp(80f+speed*10f,90f,220f);}
  // 2D segment crossing: did the suspect's move a->b cross the strip s0-s1 (XZ plane)?
  public static bool Crosses(Vector3 a,Vector3 b,Vector3 s0,Vector3 s1){
   float d1=Side(s0,s1,a),d2=Side(s0,s1,b),d3=Side(a,b,s0),d4=Side(a,b,s1);
   return (d1>0&&d2<0||d1<0&&d2>0)&&(d3>0&&d4<0||d3<0&&d4>0);
  }
  static float Side(Vector3 p,Vector3 q,Vector3 r){return (q.x-p.x)*(r.z-p.z)-(q.z-p.z)*(r.x-p.x);}
  // Blown tyres: speed cap (m per frame step) and the per-tick chance (of 100) to lose control at speed.
  public const float BlownCap=3.5f;public const int BlownLoseControl=6;
 }
 public static class RaceRules {
  // 2-4 cars: 40% two, 35% three, 25% four (roll 0..99), limited by the cars available.
  public static int GroupSize(int roll100,int available){int want=roll100<40?2:roll100<75?3:4;return Math.Max(0,Math.Min(want,available));}
  // Witness report: chance (0-100) and delay 5-15 s.
  public static bool Reported(int roll100,int chance){return roll100<Math.Max(0,Math.Min(100,chance));}
  public static float ReportDelay(int roll100){return 5f+roll100%11;}
 }
}
