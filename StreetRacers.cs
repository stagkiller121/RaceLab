using System;
using System.Collections.Generic;
using UnityEngine;
namespace CitiesStreetRacing {
 // v24 how street racers race (user: "use Midnight Club 3 ISO that you analyzed earlier and copy the entire AI racing behavior
 // ... into the AI illegal street racing part of the races"). What that game's own race settings say its drivers do, written
 // anew for this mod's cars and roads (none of its code or files are in here, and the numbers are this mod's own):
 // - nobody but the best uses all of the throttle: a limit that rises with how good a driver is;
 // - everything turns round one car, the star (the player; without one, the car the camera follows, or the middle of the field):
 //   whoever is too far ahead of it eases off, over a few dozen metres, and whoever is too far behind gets the whole
 //   throttle. Too far is not the same for all: each place in the field has its own distances, so the pack strings out in
 //   order instead of driving in a bunch;
 // - every driver has habits: blocks the star, rams it, turns it round by its tail, keeps out of others' slipstream or looks
 //   for one, goes for the police, does a burnout on the grid, is off the line early; nitro shots by how good he is;
 // - and the field learns how good the player is: harder after a win, easier after losing twice.
 // Legal races and Race Day keep the sporting drivers they had.
 public enum StreetState:byte {Race,Block,Attack,Fishtail,LeaveTow,UseTow}
 public sealed class StreetRacer {
  public bool Blocks,Rams,Fishtails,AvoidTow,UsesTow,HitsPolice,Burnout,Early;public int Shots=1,Rank,Of=1; // Rank: 0 the best of the field
  public float Stage,Throttle=1f,Until,Rest,Side;public bool Easing;public StreetState State;public ushort Star;public bool Anyone; // Anyone: nobody plays in this race, so its habits go for whoever is nearest
  public string Habits(){List<string> l=new List<string>();if(Blocks)l.Add("blocks");if(Rams)l.Add("rams");if(Fishtails)l.Add("spins others round");if(AvoidTow)l.Add("shakes off slipstreamers");if(UsesTow)l.Add("slipstreams");if(HitsPolice)l.Add("goes for the police");return l.Count==0?"just races":string.Join(", ",l.ToArray());}}
 // What it sees of one other car: Gap metres it is ahead of us (bumper to bumper less; + ahead), Side metres to our right, Faster m/s it is faster.
 public struct StreetSight {public bool Any;public float Gap,Side,Faster,Reach,Wide;} // Reach: half lengths together, Wide: half widths together
 public static class StreetBook {
  public static volatile bool On=true,Adapt=true; // Race maker, Illegal race, Set-up
  // ---- how good, how far ----
  static readonly float[] steps={0f,14f,40f,75f,115f,160f,210f,265f}; // metres, by place counted from whoever has the least room
  static float Step(float[] a,int i){return a[Mathf.Clamp(i,0,a.Length-1)];}
  public static float Limit(float stage){return Mathf.Lerp(.8f,.97f,Mathf.Clamp01(stage));}
  public static float AheadSlot(int rank,int of){return Step(steps,of-1-rank);} // the best may be the furthest ahead
  public static float BehindSlot(int rank,int of){return Step(steps,rank)*.7f;} // the last is left behind the furthest before he gets help
  // How much the field goes by the star at that speed: when it stands or crawls (a wreck, a jam) nobody waits for it there, nor hurries into it.
  public static float Pulls(float starSpeed){return Mathf.Clamp01((starSpeed-4f)/8f);}
  public const float EaseFrom=20f,EaseTo=65f,HelpFrom=6f,HelpTo=24f,SlowFloor=14f,Bubble=260f;
  // How much of the throttle he uses: `ahead` metres in front of the star (-: behind), at u m/s of at most top. strength: the Catch-up
  // setting (0 none .. 3), grade: how good the player has turned out to be (1 as a rule).
  public static float Throttle(float stage,int rank,int of,float ahead,float u,float top,float strength,float grade,out bool easing){easing=false;if(strength<=0f)return 1f;float limit=Limit(stage*Mathf.Clamp(grade,.7f,1.35f)),want=limit,s=Mathf.Clamp01(strength),least=Mathf.Clamp(Mathf.Lerp(.66f,.5f,(strength-1f)*.5f)+.35f*(grade-1f),.45f,.85f);
   float a=ahead-AheadSlot(rank,of),b=-ahead-BehindSlot(rank,of);
   if(a>0f&&u>SlowFloor){want=Mathf.Lerp(limit,least,Mathf.Clamp01((a-EaseFrom)/(EaseTo-EaseFrom)));easing=a>EaseFrom;if(ahead>Bubble&&u>.75f*top)want=Math.Min(want,least+.08f);}
   else if(b>0f)want=Mathf.Lerp(limit,1f,Mathf.Clamp01((b-HelpFrom)/(HelpTo-HelpFrom)));
   return Mathf.Lerp(1f,want,s);}

  // ---- who he is ----
  // The same driver always races the same way (seed: from his name). rough: 0 a clean one .. 2 a dirty one.
  public static StreetRacer Of(uint seed,float stage,float rough){System.Random r=new System.Random((int)(seed>>1));r.NextDouble();Func<float,bool> p=x=>r.NextDouble()<x;stage=Mathf.Clamp01(stage);
   StreetRacer s=new StreetRacer{Stage=stage};s.Blocks=p(.25f+.3f*stage);s.Rams=p((.14f+.2f*stage)*rough);s.Fishtails=p((.1f+.22f*stage)*rough);s.AvoidTow=p(.12f+.35f*stage);s.UsesTow=p(.3f+.5f*stage);s.HitsPolice=p((.15f+.3f*stage)*rough);s.Burnout=p(.5f);s.Early=p(.1f+.2f*stage);
   s.Shots=p(.45f+.55f*stage)?1+Mathf.RoundToInt(3f*stage):1;return s;}

  // ---- what he does now ----
  // Behind him, beside him or in front of him is the star (or a police car): one thing at a time, for a few seconds, then
  // racing again for a while. straight: no bend for the next moments.
  public static StreetState Choose(StreetRacer r,StreetSight star,StreetSight police,float u,bool straight,float now,Func<float> rand){
   if(now<r.Until&&Still(r,star,police,straight))return r.State;if(r.State!=StreetState.Race){r.State=StreetState.Race;r.Rest=now+2.5f+4f*rand();return r.State;}
   if(now<r.Rest||u<12f)return r.State;
   if(r.HitsPolice&&police.Any&&Beside(police))return Go(r,StreetState.Attack,police.Side,now,1.6f);
   if(!star.Any)return r.State;
   if(r.Rams&&Beside(star))return Go(r,StreetState.Attack,star.Side,now,1.4f);
   if(r.Fishtails&&Tail(star)&&u<36f)return Go(r,StreetState.Fishtail,star.Side,now,2.6f);
   if(r.Blocks&&star.Gap<-(star.Reach+1.5f)&&star.Gap>-26f&&star.Faster>-.5f)return Go(r,StreetState.Block,star.Side,now,2.2f+1.5f*rand());
   if(r.AvoidTow&&straight&&star.Gap<-(star.Reach+3f)&&star.Gap>-32f&&Math.Abs(star.Side)<1.1f)return Go(r,StreetState.LeaveTow,star.Side<=0f?1f:-1f,now,2.4f);
   if(r.UsesTow&&straight&&u>17f&&star.Gap>star.Reach+5f&&star.Gap<38f&&Math.Abs(star.Side)<5f)return Go(r,StreetState.UseTow,0f,now,2.5f);
   return r.State;}
  static bool Beside(StreetSight o){return Math.Abs(o.Gap)<o.Reach*.8f&&Math.Abs(o.Side)<o.Wide+1.6f;}
  static bool Tail(StreetSight o){return o.Gap>o.Reach*.55f&&o.Gap<o.Reach+7f&&Math.Abs(o.Side)<o.Wide+.9f&&o.Faster<3f;}
  static bool Still(StreetRacer r,StreetSight s,StreetSight p,bool straight){switch(r.State){case StreetState.Race:return false;case StreetState.Attack:return s.Any&&Math.Abs(s.Gap)<s.Reach+1.5f||p.Any&&Math.Abs(p.Gap)<p.Reach+1.5f;case StreetState.Fishtail:return s.Any&&s.Gap>0f&&s.Gap<s.Reach+11f;case StreetState.Block:return s.Any&&s.Gap<-s.Reach&&s.Gap>-32f;case StreetState.LeaveTow:return straight&&s.Any&&s.Gap<0f;default:return straight&&s.Any&&s.Gap>s.Reach+1f;}}
  static StreetState Go(StreetRacer r,StreetState s,float side,float now,float time){r.Side=side;r.Until=now+time;if(s==StreetState.Block)Blocked++;else if(s==StreetState.Attack)Rammed++;else if(s==StreetState.Fishtail)Tailed++;else Towed++;return r.State=s;}
  public static volatile int Blocked,Rammed,Tailed,Towed; // (the bench and the tests)

  // The kinds of race it is for: those where it matters who is in front of whom on the road.
  public static bool Fits(HeatFormat f){return f==HeatFormat.Race||f==HeatFormat.Duel||f==HeatFormat.PinkSlip||f==HeatFormat.Elimination||f==HeatFormat.Cannonball||f==HeatFormat.Challenge;}

  // ---- how good the player is ----
  public static volatile float Grade=1f;static int lost;
  public static void Result(int place,int of){if(!Adapt||place<1||of<2)return;if(place==1){lost=0;Grade=Math.Min(1.35f,Grade+.1f);return;}float down=.03f+.05f*(place-1)/(of-1f);if(++lost>=2)down+=.06f; /* (twice in a row: a hand up) */Grade=Math.Max(.75f,Grade-down);}
  public static void Forget(){lost=0;}
  // The same for racer mode's rivals (their skill, 0-1).
  public static float Skill(float k){return On&&Adapt?Mathf.Clamp01(k+(Grade-1f)*.45f):k;}
 }

 public static partial class RaceEngine {
  // Is this one of the city's street races (not a legal one, not Race Day)?
  static bool StreetRace(EngineCar e){return StreetBook.On&&!e.Police&&!e.Venue&&!e.Civil&&!e.Course.Legal&&!e.Course.Venue&&!e.Driver.Pro;}
  // Set up on the grid: called for each car once it is on the course.
  internal static void StreetSetup(ushort id,string name){EngineCar e=cars[id];if(e==null||e.Player||!StreetRace(e)){if(e!=null)e.Driver.Street=null;return;}DriverState d=e.Driver;uint h=2166136261;foreach(char c in name??"")h=(h^c)*16777619;
   float rough=d.Persona==Persona.Clean?0f:d.Persona==Persona.Dirty?2f:d.Persona==Persona.Hothead?1.7f:d.Persona==Persona.Veteran?.6f:d.Persona==Persona.Rookie?.7f:1f;StreetRacer s=StreetBook.Of(h,Mathf.Clamp01((d.Skill-.9f)/.1f),rough*Mathf.Clamp01(RaceDriver.Reckless));
   d.Street=s;d.NitroCapacity*=.9f+.1f*s.Shots; /* (the tank itself as for everybody: less in it had more of them stuck in traffic) */if(d.Launch>0f&&!d.JumpStart){if(s.Early)d.Launch*=.3f;if(s.Burnout){d.LaunchPower=1.12f;d.LaunchUntil=d.Clock+d.Launch+1.3f;}}}
  // Which car a race turns round, and each driver's place in the field by how good he is (looked up once a second or so).
  static ushort Star(Standing[] all,int meet,ushort self){ushort mid=0;int n=0,least=99;foreach(Standing s in all)if(s.MeetId==meet&&!s.Finished){if(s.Car==PlayerDrive.Car)return s.Car;n++;}foreach(Standing s in all)if(s.MeetId==meet&&!s.Finished){if(s.Car==Street.followed)return s.Car;int off=Math.Abs(s.Place-(n+1)/2);if(off<least){least=off;mid=s.Car;}}return mid;}
  static void StreetStep(ushort id,EngineCar e){DriverState d=e.Driver;StreetRacer r=d.Street;if(r==null)return;CarState st=e.State;if(d.Finished||!StreetBook.On){r.Throttle=1f;r.Easing=false;return;}
   Standing[] all=Street.Standings;int meet=-1;foreach(Standing s in all)if(s.Car==id){meet=s.MeetId;break;}if(meet<0){r.Throttle=1f;return;}
   if(CimAuto.Car!=0){bool same=false;foreach(Standing s in all)if(s.Car==CimAuto.Car&&s.MeetId==meet)same=true;CimAuto.Hunt(id,d,same);}
   r.Star=Star(all,meet,id);r.Anyone=r.Star!=PlayerDrive.Car||r.Star==0;int rank=0,of=0;foreach(Standing s in all)if(s.MeetId==meet&&s.Car!=PlayerDrive.Car){EngineCar o=cars[s.Car];if(o==null)continue;of++;if(o!=e&&(o.Skill>e.Skill||o.Skill==e.Skill&&s.Car<id))rank++;}r.Rank=rank;r.Of=Math.Max(1,of);
   float ahead=0f,left=e.Course.FinishAt;if(r.Star!=0&&r.Star!=id&&cars[r.Star]!=null){float mine=Progress(id),its=Progress(r.Star);if(mine>=0f&&its>=0f){ahead=mine-its;left-=its;}}
   // (in the last few hundred metres everybody has all he has got)
   bool easing=false;float want=r.Star==id?StreetBook.Limit(r.Stage):StreetBook.Throttle(r.Stage,r.Rank,r.Of,ahead,st.U,e.Setup.Vtop,CatchUp*Mathf.Clamp01((left-120f)/200f)*(cars[r.Star]!=null?StreetBook.Pulls(cars[r.Star].State.U):1f),StreetBook.Adapt&&r.Star==PlayerDrive.Car&&r.Star!=0?StreetBook.Grade:1f,out easing);r.Throttle=Mathf.MoveTowards(r.Throttle,want,.12f);r.Easing=easing;
   RaceDriver.StreetAct(d,e.Setup,st,e.Course,obstacles);}
 }
 public static partial class RaceDriver {
  // The habits, as places on the road and contacts the planner knows how to drive (RaceDriver.Plan).
  public static void StreetAct(DriverState d,CarSetup c,CarState st,RaceCourse k,List<Obstacle> obs){StreetRacer r=d.Street;if(r==null||d.Finished||d.Launch>0f||d.Error!=Mistake.None||d.Reversing>0f||d.TurnDir!=0||d.Clock<d.PaceUntil&&!k.Green)return;
   StreetSight star=default(StreetSight),police=default(StreetSight);ushort cop=0;Obstacle s=default(Obstacle);foreach(Obstacle o in obs){if(!o.Racer||o.Id==0)continue;bool law=o.Team==RaceEngine.PoliceTeam;if(o.Id!=r.Star&&!law&&!r.Anyone||Mate(d,o)||!law&&star.Any&&Math.Abs(o.S-d.S)>=Math.Abs(star.Gap))continue;StreetSight x=new StreetSight{Any=true,Gap=o.S-d.S,Side=o.Lat-d.Lat,Faster=o.Along-st.U,Reach=c.HalfLength+o.HalfLen,Wide=c.HalfWidth+o.Half};if(!law){star=x;s=o;}else if(!police.Any||Math.Abs(x.Gap)<Math.Abs(police.Gap)){police=x;cop=o.Id;}}
   // with traffic about there is enough to do without them (bench: in heavy traffic they had it all jam up)
   bool busy=false;float seen=30f+st.U*2.5f;foreach(Obstacle o in obs)if(!o.Racer&&o.S>d.S-8f&&o.S<d.S+seen){busy=true;break;}if(busy){if(r.State!=StreetState.Race){r.State=StreetState.Race;r.Rest=d.Clock+2f;if(d.BattlePlan==3&&d.PushKind==0)d.BattlePlan=0;d.LeanUntil=0f;}return;}
   int j=k.At(st.Hint,d.S+st.U*1.6f+10f);bool straight=Math.Abs(k.K[j])<1f/160f&&Math.Abs(k.K[st.Hint])<1f/160f&&d.Profile[j]>st.U*.95f;StreetState was=r.State;
   switch(StreetBook.Choose(r,star,police,st.U,straight,d.Clock,d.Rand)){
    case StreetState.Block:d.DefendLat=s.Lat;d.DefendUntil=d.Clock+.7f;break; // in front of it, wherever it goes
    case StreetState.LeaveTow:d.DefendLat=s.Lat+r.Side*2.6f;d.DefendUntil=d.Clock+.7f;break;
    case StreetState.UseTow:if(d.BattlePlan==0){d.DefendLat=s.Lat;d.DefendUntil=d.Clock+.7f;}break;
    case StreetState.Attack:d.LeanOn=police.Any&&(!star.Any||Math.Abs(police.Gap)<Math.Abs(star.Gap))?cop:s.Id;d.LeanUntil=d.Clock+.8f;if(was!=StreetState.Attack){Leans++;Popups.Add(d.Id,"DOOR TO DOOR",3);}break;
    case StreetState.Fishtail:if(was!=StreetState.Fishtail){d.BattleWith=s.Id;d.BattleTime=Math.Max(d.BattleTime,1f);d.BattlePlan=3;d.BattleSide=star.Side<=0f?1:-1;d.BattleUntil=d.Clock+2.6f;TapTries++;}break;}}
 }
}
