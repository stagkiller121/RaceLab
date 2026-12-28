using System;
using System.Collections.Generic;
using UnityEngine;
namespace CitiesStreetRacing {
 // v25 (user: "Add all of the police features"): the numbers and words of the police's new habits. No engine calls but Vector3:
 // VerifyV25Hunt.cs runs all of it. What the mode does with them: RacerModeHunt.cs.

 // ---- 25: officers with a rank and a way of their own ---- The same people for as long as the career lasts.
 public enum RmOffWay {Steady,Careful,Reckless,Stubborn}
 public sealed class RmOfficer {
  public int N,Rank;public string Name="";public RmOffWay Habit; // Rank: 0 officer .. 3 captain: the more they want the player, the higher the ranks that come
  public static readonly string[] Ranks={"Officer","Sergeant","Lieutenant","Captain"},Short={"OFC.","SGT.","LT.","CPT."},Ways={"steady","careful","reckless","stubborn"};
  static readonly string[] last={"Rourke","Danvers","Okoye","Lindgren","Mercer","Tran","Bauer","Castillo","Whitby","Novak","Hughes","Sorensen","Pike","Delgado","Fenwick","Abara","Kessler","Moss","Yamada","Brandt","Osei","Quill","Harlan","Vasquez"};
  public static readonly RmOfficer[] All=Make();
  static RmOfficer[] Make(){RmOfficer[] a=new RmOfficer[last.Length];for(int i=0;i<a.Length;i++)a[i]=new RmOfficer{N=i,Name=last[i],Rank=i<11?0:i<17?1:i<21?2:3,Habit=(RmOffWay)((i*7+i/4)%4)};return a;}
  public string Called{get{return Ranks[Rank]+" "+Name;}}public string Tag{get{return Short[Rank]+" "+Name.ToUpperInvariant();}}
  // Who gets into the next car: not one who is out already; higher ranks from the third level on. pick: 0-1.
  public static RmOfficer For(int level,ICollection<int> busy,double pick){List<RmOfficer> l=new List<RmOfficer>();int most=level<=1?0:level==2?1:level==3?2:3,least=level>=4?1:0;for(int go=0;go<2&&l.Count==0;go++)foreach(RmOfficer o in All)if((busy==null||!busy.Contains(o.N))&&(go==1||o.Rank<=most&&o.Rank>=least))l.Add(o);return l.Count==0?All[0]:l[Math.Max(0,Math.Min(l.Count-1,(int)(pick*l.Count)))];}
  // How they drive: times its top speed and its pull; how many levels sooner (+) or later (-) they ram; how far they follow (m); how often they get stuck before they give up.
  public float Top{get{return Habit==RmOffWay.Careful?.975f:Habit==RmOffWay.Reckless?1.035f:1f;}}
  public float Pull{get{return Habit==RmOffWay.Careful?.97f:Habit==RmOffWay.Reckless?1.06f:1f;}}
  public int Nerve{get{return Habit==RmOffWay.Careful?-1:Habit==RmOffWay.Reckless?1:0;}}
  public float Far{get{return Habit==RmOffWay.Stubborn?680f:Habit==RmOffWay.Careful?380f:420f;}}
  public int Tries{get{return Habit==RmOffWay.Stubborn?7:3;}}
  // The time out of sight that shakes them off, times this: a stubborn one keeps the whole chase going.
  public static float Patience(IEnumerable<RmOfficer> after){float k=1f;foreach(RmOfficer o in after)if(o!=null)k=Math.Max(k,o.Habit==RmOffWay.Stubborn?1.25f+.05f*o.Rank:1f);return k;}
  // What they have to say (won: they have the player; seen: how often it went the other way before).
  public string Says(bool won,int lost,int got,int pick){string[] l=won?lost>1?new[]{"\"That's "+lost+" times you got away. Not today.\"","\"I told my wife I'd get you this week.\""}:new[]{"\"Keys, please.\"","\"Step out of the car. Slowly.\"","\"Nice car. It was yours.\""}:got>0&&lost>got?new[]{"\"You got lucky again.\"","\"One of these days.\""}:Habit==RmOffWay.Reckless?new[]{"\"Next time I won't lift.\"","\"I was this close!\""}:Habit==RmOffWay.Careful?new[]{"\"It wasn't worth somebody's life.\"","\"Let them go. We have the plates.\""}:Habit==RmOffWay.Stubborn?new[]{"\"I'm not going home yet.\"","\"I have all night. And all of tomorrow.\""}:new[]{"\"Lost visual. All units, stand down.\"","\"We'll see that car again.\""};return Called+": "+l[(pick&0x7fffffff)%l.Length];}
 }

 // ---- 26: they know the car until it looks different ----
 public static class RmKnownCar {
  public const float Leaves=.4f; // a new color leaves this much of what they want it for
  public static string Write(Color c){return ((int)(Mathf.Clamp01(c.r)*255f)).ToString("x2")+((int)(Mathf.Clamp01(c.g)*255f)).ToString("x2")+((int)(Mathf.Clamp01(c.b)*255f)).ToString("x2");}
  static bool Read(string s,out Color c){c=Color.white;int n;if(s==null||s.Length!=6||!int.TryParse(s,System.Globalization.NumberStyles.HexNumber,System.Globalization.CultureInfo.InvariantCulture,out n))return false;c=new Color((n>>16&255)/255f,(n>>8&255)/255f,(n&255)/255f);return true;}
  // Another color to somebody who looks at it across a street? (A shade lighter isn't.)
  public static bool Other(string noted,Color now){Color a;if(!Read(noted,out a))return false;float r=a.r-now.r,g=a.g-now.g,b=a.b-now.b;return r*r*.8f+g*g*1.3f+b*b*.6f>.09f;}
  // While nothing about it has changed, it is never quite forgotten: the least that stays of `b` once they had it as `top`.
  public static float Stays(float top){return top>=RmBounty.From(1)?RmBounty.From(1)+(top>=RmBounty.From(3)?1500f:0f):0f;}
 }

 // ---- 27: a rolling roadblock ----
 public static class RmRolling {
  public const float Wide=5.4f,Slow=9f,Long=18f;
  // May they try? kerb: half the carriageway (m); units: how many are close by, not standing in a roadblock.
  public static bool May(int level,float speed,float kerb,int units){return level>=2&&speed>17f&&speed<60f&&kerb>=Wide&&units>=3;}
  public static bool Over(float speed,int units,float left){return speed<Slow||units<2||left<=0f;}
  // Everybody a place: the one that is furthest ahead goes in front, one to each side, the rest behind. along, across: seen from the car.
  public static CopRole[] Places(float[] along,float[] across){int n=along.Length;CopRole[] r=new CopRole[n];for(int i=0;i<n;i++)r[i]=CopRole.Tail;int head=-1,left=-1,right=-1;for(int i=0;i<n;i++)if(head<0||along[i]>along[head])head=i;if(head<0)return r;r[head]=CopRole.Head;
   for(int i=0;i<n;i++)if(i!=head&&(left<0||across[i]<across[left]))left=i;if(left>=0)r[left]=CopRole.Left;for(int i=0;i<n;i++)if(i!=head&&i!=left&&(right<0||across[i]>across[right]))right=i;if(right>=0){r[right]=CopRole.Right;}
   if(left>=0&&right<0&&across[left]>0f)r[left]=CopRole.Right;return r;}
  // Where one of them wants to be, and how fast: along and across from the car (m), its speed. t: the car's.
  public static void Want(CopRole role,float along,float across,float t,int level,out float a,out float x,out float v){float side=role==CopRole.Left?-1f:role==CopRole.Right?1f:across<0f?-1f:1f;
   if(role==CopRole.Head){if(along<5.8f){a=Math.Max(along,-4f)+10f;x=side*3.1f;v=t+9f;}else{a=8.6f;x=0f;v=Math.Max(5f,t-1.6f-.5f*level)+Mathf.Clamp((8.6f-along)*.5f,-4f,3f);}return;} /* (past it on one side, then across its nose and slower) */
   if(role==CopRole.Tail){a=-6.4f;x=0f;v=t+Mathf.Clamp((-6.4f-along)*.7f,-6f,11f);return;}
   if(across*side<1.4f&&along>-6f&&along<5.5f){a=-6.5f;x=side*2.9f;v=t-3f;return;} /* (it is on the wrong side: round behind it) */
   a=.8f;x=side*2.75f;v=t+Mathf.Clamp((.8f-along)*.9f,-6f,11f);}
 }

 // ---- 28: they look for the player, street by street ----
 public sealed class RmSearch {
  public const float After=3f,Reach=26f,First=70f,Grows=8f; // After: seconds out of sight until it starts; Grows: how fast the circle they look in gets bigger (m/s)
  public readonly List<Vector3> P=new List<Vector3>();public readonly List<float> D=new List<float>();readonly List<bool> done=new List<bool>();
  public int Looked;public float T;
  public void Begin(){P.Clear();D.Clear();done.Clear();Looked=0;T=0f;}
  public void Add(Vector3 p,float d){P.Add(p);D.Add(d);done.Add(false);}
  public bool Done(int i){return i<0||i>=done.Count||done[i];}
  // A unit is at p: what it can look into from there is seen.
  public void See(Vector3 p){for(int i=0;i<P.Count;i++)if(!done[i]&&(P[i]-p).sqrMagnitude<Reach*Reach){done[i]=true;Looked++;}}
  public float Radius{get{return First+Grows*T;}}
  // The next corner for the one at p: near to it, inside the circle, away from where the others are going. -1: they have looked everywhere.
  public int Next(Vector3 p,ICollection<int> taken){int best=-1;float bs=1e9f;for(int i=0;i<P.Count;i++){if(done[i]||D[i]>Radius||taken!=null&&taken.Contains(i))continue;float s=(P[i]-p).magnitude+.35f*D[i];if(taken!=null)foreach(int k in taken)if(k>=0&&k<P.Count&&(P[k]-P[i]).sqrMagnitude<70f*70f)s+=70f;if(s<bs){bs=s;best=i;}}return best;}
 }

 // ---- 29: hiding places ----
 public static class RmHidden {
  public const float Eyes=6.5f,Reach=.16f,Quick=1.9f; // a unit has to come this near; a patrol sees this much of what it saw before; how much faster they give up
  public static readonly string[] Says={"","HIDDEN AMONG PARKED CARS","HIDDEN IN AN ALLEY","HIDDEN AT THE PARKING GARAGE"};
  // What sort of place this is (0: none). parked: cars standing within a few metres; walls: something high on both sides, close by; garage: a building where cars park.
  public static int Place(int parked,bool walls,bool garage){return garage?3:walls?2:parked>=2?1:0;}
  // Whoever saw them go in knows where they are. off: the engine; seen: seconds since anybody did.
  public static bool Hidden(int place,bool off,float speed,float unseen){return place>0&&off&&speed<.8f&&unseen>1.2f;}
  // A building made for parking, by its names. (The game has no kind of its own for them.)
  public static bool Parks(string name){if(string.IsNullOrEmpty(name))return false;string n=name.ToLowerInvariant();return n.Contains("parking")||n.Contains("car park")||n.Contains("carpark")||n.Contains("parkhaus")||n.Contains("parkade")||n.Contains("garage")&&!n.Contains("garbage");}
 }

 // ---- 30: the detective ---- Notes in the career file: det.seen (chases got away from), det.traps, det.beaten, det.won.
 public static class RmDetective {
  public const string Name="Detective Calloway";
  public static readonly string[] Stages={"does not know you yet","has opened a file on you","knows your car and your streets","has taken you on in person"};
  public static int Stage(RmCareer c){int n=c.Num("det.seen");return n<2?0:n<6?1:n<13?2:3;}
  // How likely this race is one she knew about, 0-1. Not twice running (since: races since the last trap).
  public static double Trap(int stage,int since){return stage<=0||since<2?0:.08+.07*stage;}
  // A chase the player got away from: true, she says something about it (a new stage).
  public static bool Escaped(RmCareer c,bool trap){int was=Stage(c);c.Add("det.seen",trap?2:1);if(trap)c.Add("det.beaten",1);return Stage(c)>was;}
  public static void Busted(RmCareer c,bool trap){c.Set("det.seen",Math.Max(0,c.Num("det.seen")-(trap?5:2)));if(trap)c.Add("det.won",1);}
  // Enough traps got out of: her case falls apart, and she starts again from nothing.
  public const int Gives=5;public static bool Closed(RmCareer c){if(c.Num("det.beaten")<Gives)return false;c.Set("det.beaten",(string)null);c.Set("det.seen",(string)null);c.Add("det.closed",1);return true;}
  public static string Says(int stage){return stage==1?Name+" has opened a file on you. Some races will be traps from now on":stage==2?Name+" knows your car and your streets now":stage==3?Name+" is after you in person. Watch who is waiting":"";}
 }

 // ---- 31: as strong as the city makes them ----
 public static class RmBudget {
  // budget: what the city pays the police, percent (50-150); stations: how many it has; people: who lives there. .55 to 1.6.
  public static float Strength(int budget,int stations,int people){if(stations<=0)return .55f;float need=Math.Max(1f,people/9000f),have=Mathf.Clamp(stations/need,.35f,1.6f);return Mathf.Clamp(Mathf.Clamp(budget,50,150)/100f*Mathf.Lerp(.75f,1.2f,(have-.35f)/1.25f),.55f,1.6f);}
  public static int Units(int n,float s){return n<=0?0:Math.Max(1,(int)Math.Round(n*s,MidpointRounding.AwayFromZero));}
  public static string Word(float s){return s<.75f?"short of people and money":s<.95f?"a little thin":s<1.15f?"as strong as they should be":s<1.35f?"well staffed":"everywhere";}
 }
}
