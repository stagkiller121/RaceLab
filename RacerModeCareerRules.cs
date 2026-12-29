using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;
namespace CitiesStreetRacing {
 // v21, the career's other rules: the player's name on the street (REP) and what its levels give, the figures and trophies,
 // the day's challenges and the week's goal, sponsors, the crew, and the rivals who remember. All of it works on RmCareer's
 // notes alone, without engine calls (VerifyV21Career.cs); the city's side is RacerModeCareerCity.cs, the page in the
 // menu RacerModeCareerPage.cs.
 public struct RmReward {public string Text;public int Cash,Rep;} // something the player just got

 // ---- REP: a name on the street ----
 public static class RmRep {
  public static readonly int[] At={0,150,400,800,1400,2200,3300,4700,6500,9000,12000,16000};
  public static readonly string[] Titles={"New in town","Sunday driver","Street regular","Known face","Quick one","Corner name","Local hero","Talk of the town","Household name","First on the list","Living legend","The one to beat"};
  public static int Level(int rep){int l=1;while(l<At.Length&&rep>=At[l])l++;return l;} // from 1
  public static string Title(int level){return Titles[Math.Max(1,Math.Min(Titles.Length,level))-1];}
  public static int Next(int rep){int l=Level(rep);return l<At.Length?At[l]:-1;} // the REP of the next level (-1: there is none)
  public static int Cash(int level){return level<2?0:500*level;}
  public static void Gain(RmCareer c,int n){c.Rep=(int)Math.Max(0L,Math.Min(9999999L,(long)c.Rep+n));}
  // The levels reached since the last time, each paid for once (REP lost again takes none of it back).
  public static void Levels(RmCareer c,List<RmReward> got){int now=Level(c.Rep),was=Math.Max(1,c.Num("rep.paid",1));for(int l=was+1;l<=now;l++)got.Add(new RmReward{Text="LEVEL "+l+": "+Title(l).ToUpperInvariant(),Cash=Cash(l)});if(now>was)c.Set("rep.paid",now);}
  // What a race is worth to it. n: how many were in it.
  public static int Race(int place,int n,int cl){return n<2?3:place==1?45+15*Math.Max(0,cl)+5*(n-1):place<=3&&n>3?20:5;}
  public static int Escape(int stars){return 10+10*Math.Max(0,Math.Min(6,stars));}
  public static int Combo(float points){return points>=200f?(int)Math.Min(25f,1f+points/400f):0;}
  public const int Busted=-15;
  // A win right after a win pays more: a tenth of the prize for each, up to half.
  public static int Streak(int streak,int prize){return streak<2||prize<=0?0:(int)(prize*(long)Math.Min(5,streak-1)/10);}
 }

 // ---- the figures, and the trophies and milestones made of them ----
 public static class RmFigs {
  public static int Num(RmCareer c,string k){return c.Num("fig."+k);}public static float Real(RmCareer c,string k){return c.Real("fig."+k);}
  public static void Add(RmCareer c,string k,int n=1){if(n!=0)c.Set("fig."+k,(int)Math.Max(0L,Math.Min(int.MaxValue,(long)c.Num("fig."+k)+n)));}
  public static void Metres(RmCareer c,float m){if(m>0f&&m<1e7f)c.Set("fig.metres",Math.Min(1e9f,c.Real("fig.metres")+m));}
  // The best so far; true when this beats it.
  public static bool Best(RmCareer c,string k,float v){if(!(v>0f)||v>1e8f||v<=c.Real("fig."+k)+1e-4f)return false;c.Set("fig."+k,v);return true;}
 }
 public sealed class RmGoal {public string Id="",Name="",What="",Fig="";public float Target;public int Cash,Rep;public bool Mile;} // Mile: a milestone (money); else a trophy
 public static class RmGoals {
  static RmGoal T(string id,string name,string what,string fig,float target,int rep){return new RmGoal{Id=id,Name=name,What=what,Fig=fig,Target=target,Rep=rep};}
  static RmGoal M(string id,string name,string fig,float target,int cash){return new RmGoal{Id=id,Name=name,What=name+".",Fig=fig,Target=target,Cash=cash,Mile=true};}
  public static readonly RmGoal[] All={
   T("first","First one","Win a race.","wins",1,20),T("hat","Three in a row","Win three races one after the other.","best",3,40),T("ten","Unbeaten","Win ten races one after the other.","best",10,150),
   T("c","Class C","Beat enough class D hookmen to open class C.","open",1,60),T("b","Class B","Beat enough class C hookmen to open class B.","open",2,100),T("a","Class A","Beat enough class B hookmen to open class A.","open",3,150),T("list","The whole list","Beat all eighteen hookmen.","tours",1,500),
   T("away","Got away","Shake off the police once.","escapes",1,20),T("hot","Out of the fire","Shake them off with four stars or more.","escbest",4,80),T("guest","Regular guest","Get arrested five times.","busts",5,10),
   T("side","Sideways","A drift of 1,000 points.","drift",1000,40),T("fly","Off the ground","One second in the air in one jump.","jump",1,40),T("chain","One long chain","A chain of tricks worth 5,000 points.","combo",5000,60),T("fast","Two hundred","Drive 200 km/h.","top",55.56f,30),
   T("crew","Good company","Five races won by your crew.","mates",5,50),T("nem","Settled","Beat your worst rival in their rematch.","settled",1,80),T("paid","Paid to drive","Fulfil three sponsor contracts.","deals",3,60),
   T("day","Full day","All three challenges of a day.","fulldays",1,30),T("week","Four good weeks","Reach the goal of the week four times.","weeks",4,100),T("top","On the list","Get into the ten best of the city's own racers.","topten",1,80),T("cars","Full garage","Own five cars.","cars",5,50),
   M("r10","10 races","races",10,1000),M("r50","50 races","races",50,4000),M("r200","200 races","races",200,15000),M("w5","5 wins","wins",5,1500),M("w25","25 wins","wins",25,6000),M("w100","100 wins","wins",100,25000),
   M("k50","50 km driven","metres",50000,1000),M("k250","250 km driven","metres",250000,4000),M("k1000","1,000 km driven","metres",1000000,15000),M("e5","5 escapes","escapes",5,1500),M("e25","25 escapes","escapes",25,8000),M("m100","$100,000 earned racing","earned",100000,5000),M("m500","$500,000 earned racing","earned",500000,20000)};
  public static bool Has(RmCareer c,RmGoal g){return c.Num("goal.t."+g.Id)>0;}
  public static int Count(RmCareer c,bool mile,out int of){int n=0;of=0;foreach(RmGoal g in All)if(g.Mile==mile){of++;if(Has(c,g))n++;}return n;}
  // The ones just reached. (each once, for good; paid by whoever asks)
  public static void Check(RmCareer c,List<RmReward> got){foreach(RmGoal g in All){if(Has(c,g)||!(RmFigs.Real(c,g.Fig)>=g.Target))continue;c.Set("goal.t."+g.Id,1);got.Add(new RmReward{Text=(g.Mile?"MILESTONE: ":"TROPHY: ")+g.Name.ToUpperInvariant(),Cash=g.Cash,Rep=g.Rep});}}
 }

 // ---- the day's challenges (three a real day, the same for the whole day) and the goal of the week ----
 public enum RmTally {Sum,Most,Row,Days} // how a deed counts: added up, the best one, wins in a row, challenges done
 public sealed class RmDaily {public string Text="";public RmDeed What;public RmTally How;public float Target,Unit=1f;public int Cash,Rep;public bool Law;} // Unit: what the count is shown in; Law: only with the police switched on
 public static class RmDays {
  static RmDaily T(string text,RmDeed what,RmTally how,float target,int cash,int rep,float unit=1f,bool law=false){return new RmDaily{Text=text,What=what,How=how,Target=target,Cash=cash,Rep=rep,Unit=unit,Law=law};}
  // (the first four need nothing but races, the next five are tricks, the rest is the road: one of each a day)
  public static readonly RmDaily[] All={
   T("Win 2 races",RmDeed.RaceWon,RmTally.Sum,2,1200,30),T("Finish 4 races",RmDeed.RaceDone,RmTally.Sum,4,1000,25),T("Win 2 races in a row",RmDeed.RaceWon,RmTally.Row,2,1500,40),T("Finish 3 races",RmDeed.RaceDone,RmTally.Sum,3,800,20),
   T("Drift for 1,500 points in all",RmDeed.Drift,RmTally.Sum,1500,900,25),T("One drift of 350 points",RmDeed.Drift,RmTally.Most,350,900,25),T("12 close calls with the traffic",RmDeed.NearMiss,RmTally.Sum,12,900,25),T("0.7 seconds in the air in one jump",RmDeed.Jump,RmTally.Most,.7f,900,25),T("A chain of tricks worth 1,500 points",RmDeed.Combo,RmTally.Most,1500,1000,30),
   T("Drive 12 km",RmDeed.Metres,RmTally.Sum,12000,800,20,1000f),T("Reach 160 km/h",RmDeed.TopSpeed,RmTally.Most,44.5f,800,20,1f/3.6f),T("Knock down 20 lamp posts, signs or bins",RmDeed.Smash,RmTally.Sum,20,800,20),T("Shake off the police",RmDeed.Escape,RmTally.Sum,1,1200,35,1f,true),T("Keep the police busy for 90 seconds, then shake them off",RmDeed.Escape,RmTally.Most,90,1500,45,1f,true)};
  public static readonly RmDaily[] Weeks={T("Win 10 races",RmDeed.RaceWon,RmTally.Sum,10,6000,200),T("Finish 20 races",RmDeed.RaceDone,RmTally.Sum,20,6000,200),T("Do 8 of the daily challenges",RmDeed.Job,RmTally.Days,8,6000,200),T("Drive 80 km",RmDeed.Metres,RmTally.Sum,80000,6000,200,1000f)};
  public static int Date(DateTime t){return t.Year*10000+t.Month*100+t.Day;}public static int Week(DateTime t){return (int)((t.Date-new DateTime(2001,1,1)).TotalDays/7.0);} // (weeks begin on a Monday)
  static float Count(RmTally how,RmDeed what,float much){return how==RmTally.Sum&&(what==RmDeed.RaceWon||what==RmDeed.RaceDone||what==RmDeed.NearMiss||what==RmDeed.Smash||what==RmDeed.Escape)?1f:how==RmTally.Row?1f:much;}
  // A new day, a new week: true when there are new challenges.
  public static bool Begin(RmCareer c,DateTime now,bool police){int day=Date(now),week=Week(now);if(c.Num("goal.week",-1)!=week){c.Set("goal.week",week);c.Set("goal.k",new System.Random(week*7919+13).Next(Weeks.Length));c.Set("goal.p",(string)null);c.Set("goal.d",(string)null);}
   if(c.Num("day.date",-1)==day)return false;System.Random r=new System.Random(day*31+7);int[] k={r.Next(4),4+r.Next(5),9+r.Next(5)};if(!police&&All[k[2]].Law)k[2]=9+r.Next(3);c.Set("day.date",day);for(int i=0;i<3;i++){c.Set("day.k"+i,k[i]);c.Set("day.p"+i,(string)null);c.Set("day.d"+i,(string)null);}c.Set("day.all",(string)null);return true;}
  public static RmDaily Today(RmCareer c,int i){int k=c.Num("day.k"+i,-1);return k>=0&&k<All.Length?All[k]:null;}public static RmDaily ThisWeek(RmCareer c){int k=c.Num("goal.k",-1);return k>=0&&k<Weeks.Length?Weeks[k]:null;}
  public static bool Done(RmCareer c,int i){return c.Num("day.d"+i)>0;}public static bool WeekDone(RmCareer c){return c.Num("goal.d")>0;}
  public static string Shown(RmCareer c,RmDaily t,string key){float v=Math.Min(c.Real(key),t.Target);return Figure(v/t.Unit)+" / "+Figure(t.Target/t.Unit);}
  static string Figure(float v){v=(float)Math.Floor(v*10f+.05f)/10f;return v.ToString(v>=100f?"#,0":"0.#",CultureInfo.InvariantCulture);}
  // One step of a task; true: that was the last one. Written down only when it counts for something: some deeds come often.
  static bool Step(RmCareer c,RmDaily t,string key,RmTally days,RmDeed what,float much){if(t==null)return false;if(t.How==RmTally.Days?days!=RmTally.Days:days==RmTally.Days||t.What!=what)return false;if(!(much>=0f)||much>1e8f)return false;float was=c.Real(key),v=Count(t.How,what,much);v=t.How==RmTally.Most?v:was+v;if(v<=was)return false;c.Set(key,Math.Min(v,t.Target));return v>=t.Target-1e-3f;}
  // The player did something: what of today's (and this week's) that finished.
  public static void Did(RmCareer c,RmDeed what,float much,List<RmReward> got){int cl=Math.Max(0,Math.Min(3,c.Open));bool any=false;
   for(int i=0;i<3;i++){if(Done(c,i))continue;RmDaily t=Today(c,i);if(!Step(c,t,"day.p"+i,RmTally.Sum,what,much))continue;c.Set("day.d"+i,1);any=true;RmFigs.Add(c,"days");got.Add(new RmReward{Text="CHALLENGE DONE",Cash=t.Cash*(2+cl)/2,Rep=t.Rep});Weekly(c,RmTally.Days,what,1f,got);}
   if(any&&Done(c,0)&&Done(c,1)&&Done(c,2)&&c.Num("day.all")==0){c.Set("day.all",1);RmFigs.Add(c,"fulldays");got.Add(new RmReward{Text="ALL THREE CHALLENGES DONE",Cash=2000*(2+cl)/2,Rep=60});}
   Weekly(c,RmTally.Sum,what,much,got);}
  static void Weekly(RmCareer c,RmTally days,RmDeed what,float much,List<RmReward> got){if(WeekDone(c))return;RmDaily t=ThisWeek(c);if(!Step(c,t,"goal.p",days,what,much))return;c.Set("goal.d",1);RmFigs.Add(c,"weeks");got.Add(new RmReward{Text="GOAL OF THE WEEK REACHED",Cash=t.Cash,Rep=t.Rep});}
  // A race not won: what counts in a row begins again.
  public static void Broke(RmCareer c){for(int i=0;i<3;i++){RmDaily t=Today(c,i);if(t!=null&&t.How==RmTally.Row&&!Done(c,i))c.Set("day.p"+i,(string)null);}}
 }

 // ---- sponsors: so many good places within so many races, for money ----
 public sealed class RmContract {
  public int Who,Need=1,Place=1,Kind=-1,Race=-1,Within=3,Pay,Rep,Got,Ran; // Place: this one or better; Kind: only in cars of this category; Race: only races of this sort; Got, Ran: so far
  public static readonly string[] Sponsors={"Halloran Tyres","Bluebird Diner","Keystone Oil","Nine Lives Towing","Marlow Paint","Overnight Freight","Corner Pocket Arcade","Sparrow Radio","Two Forks Coffee","Lakeside Batteries"};
  public string Name{get{return Sponsors[Math.Max(0,Math.Min(Sponsors.Length-1,Who))];}}
  public string Text{get{return (Place==1?Need==1?"Win a ":"Win "+Need+" ":Need==1?"Finish in the first "+Place+" in a ":"Finish in the first "+Place+" in "+Need+" ")+(Race>=0&&Race<RmEvent.KindNames.Length?RmEvent.KindNames[Race].ToLowerInvariant()+" ":"")+(Need==1?"race":"races")+(Kind>=0&&Kind<CarBook.Kinds.Length?" in a car from \""+CarBook.Kinds[Kind]+"\"":"")+", within "+Within+(Race>=0||Kind>=0?" such races":" races")+".";}}
  public string Write(){return string.Join(",",Array.ConvertAll(new[]{Who,Need,Place,Kind,Race,Within,Pay,Rep,Got,Ran},x=>x.ToString(CultureInfo.InvariantCulture)));}
  public static RmContract Read(string s){if(string.IsNullOrEmpty(s))return null;string[] p=s.Split(',');int[] v=new int[10];if(p.Length!=10)return null;for(int i=0;i<10;i++)if(!int.TryParse(p[i],NumberStyles.Integer,CultureInfo.InvariantCulture,out v[i]))return null;if(v[1]<1||v[2]<1||v[5]<v[1]||v[6]<0||v[6]>1000000)return null;return new RmContract{Who=v[0],Need=v[1],Place=v[2],Kind=v[3],Race=v[4],Within=v[5],Pay=v[6],Rep=v[7],Got=v[8],Ran=v[9]};}
 }
 public static class RmContracts {
  public static RmContract On(RmCareer c){return RmContract.Read(c.Get("deal.on"));}
  // The three on offer; new ones after each contract and each day. car: the category the player drives (one of them is for that).
  public static RmContract[] Offers(RmCareer c,int car){RmContract[] d=new RmContract[3];if(c.Num("deal.day",-1)!=c.Num("day.date")){c.Set("deal.day",c.Num("day.date"));Shuffle(c);}
   for(int i=0;i<3;i++){d[i]=RmContract.Read(c.Get("deal.o"+i));if(d[i]==null){d[i]=Make(new System.Random(c.Num("deal.seed")*7919+i*104729+17),c.Open,i,car);c.Set("deal.o"+i,d[i].Write());}}return d;}
  static void Shuffle(RmCareer c){c.Add("deal.seed",1);for(int i=0;i<3;i++)c.Set("deal.o"+i,(string)null);}
  // i: 0 wins, 1 good places, 2 in the player's own sort of car or a sort of race.
  public static RmContract Make(System.Random r,int open,int i,int car){RmContract d=new RmContract{Who=r.Next(RmContract.Sponsors.Length),Need=1+r.Next(3),Place=i==1?2+r.Next(2):1};d.Within=d.Need+1+r.Next(3);if(i==1)d.Need++;if(i==2){if(car>=0&&r.Next(2)==0)d.Kind=car;else d.Race=r.Next(4);}if(d.Within<=d.Need)d.Within=d.Need+1;
   float tight=d.Need/(float)d.Within;d.Pay=Mathf.RoundToInt((900f+700f*d.Need*(d.Place==1?1.5f:.8f)*(.6f+tight))*(1f+.6f*Math.Max(0,Math.Min(3,open)))/50f)*50;d.Rep=20+15*d.Need;return d;}
  public static bool Take(RmCareer c,int i){if(On(c)!=null)return false;RmContract d=RmContract.Read(c.Get("deal.o"+i));if(d==null)return false;d.Got=d.Ran=0;c.Set("deal.on",d.Write());return true;}
  public static void Drop(RmCareer c){c.Set("deal.on",(string)null);Shuffle(c);}
  // A race was run (place 0: not finished). 0: nothing to do with the contract, 1: it goes on, 2: fulfilled (d.Pay is due), 3: it can't be done any more.
  public static int Ran(RmCareer c,int place,int car,int race,out RmContract d){d=On(c);if(d==null||d.Kind>=0&&d.Kind!=car||d.Race>=0&&d.Race!=race)return 0;d.Ran++;if(place>=1&&place<=d.Place)d.Got++;
   if(d.Got>=d.Need){Drop(c);RmFigs.Add(c,"deals");return 2;}if(d.Need-d.Got>d.Within-d.Ran){Drop(c);return 3;}c.Set("deal.on",d.Write());return 1;}
 }

 // ---- the crew: one of them at a time rides along ----
 public sealed class RmMate {public int N,Level,Fee,Wage;public string Name="",About="";public CarKind Kind;public float Hue,Talent;public RmNature Nature;}
 public static class RmCrew {
  static RmMate M(int n,int level,string name,CarKind kind,float hue,float talent,int fee,int wage,float bold,float drift,float aggro,float block,string about){return new RmMate{N=n,Level=level,Name=name,Kind=kind,Hue=hue,Talent=talent,Fee=fee,Wage=wage,About=about,Nature=new RmNature{Bold=bold,Drift=drift,Aggro=aggro,Block=block,Cool=.7f}};}
  public static readonly RmMate[] All={
   M(0,3,"Bea",CarKind.Tuner,.13f,.42f,1500,100,.2f,0f,.2f,.7f,"Delivers parcels by day. Knows every alley."),M(1,3,"Gus",CarKind.Suv,.3f,.45f,2000,120,-.3f,0f,.8f,.95f,"Big, calm, and very hard to get past."),
   M(2,5,"Wren",CarKind.Tuner,.52f,.55f,4000,200,.5f,.7f,.3f,.4f,"Takes every bend sideways, even the straight ones."),M(3,5,"Abel",CarKind.Classic,.05f,.58f,5000,240,.1f,.5f,.6f,.8f,"Built his own engine twice. The second one works."),
   M(4,7,"Juno",CarKind.Luxury,.78f,.66f,9000,350,.4f,0f,.3f,.7f,"Used to drive for a bank. Never says which side."),M(5,7,"Cass",CarKind.Exotic,.92f,.7f,12000,450,.8f,.5f,.5f,.6f,"Quick enough to win without you. Rides with you anyway.")};
  public const int From=3;public const float Share=.4f; // Share: of the winner's prize, when the mate wins
  public static bool Hired(RmCareer c,int n){return c.Num("crew.h"+n)>0;}
  public static RmMate On(RmCareer c){int n=c.Num("crew.on",-1);return n>=0&&n<All.Length&&Hired(c,n)?All[n]:null;}
  public static bool Open(RmCareer c,int n){return RmRep.Level(c.Rep)>=All[n].Level||Hired(c,n);}
  // Hired: their fee once (spend: false when there isn't enough). The first one hired rides along at once.
  public static bool Hire(RmCareer c,int n,Func<int,bool> spend){if(n<0||n>=All.Length||Hired(c,n)||!Open(c,n)||!spend(All[n].Fee))return false;c.Set("crew.h"+n,1);c.Set("crew.on",n);return true;}
  // How many others stand on the grid of a race of this kind (want: the player's setting), and whether the mate who would come along is one of them:
  // not where the player drives alone, nor in a duel; where it is full they take somebody's place.
  public static int Seats(RmKind k,int want,ref bool mate){int n=RmEvent.Others(k,want);if(n<1||k==RmKind.Duel)mate=false;return mate?Math.Min(k==RmKind.Tag?4:k==RmKind.Flag||k==RmKind.Paint?5:7,n+1):n;}
  public static void Ride(RmCareer c,int n){if(n<0)c.Set("crew.on",-1);else if(n<All.Length&&Hired(c,n))c.Set("crew.on",n);}
  // They learn with every race, more by winning.
  public static float Skill(RmCareer c,int n){return Mathf.Clamp(All[n].Talent+.008f*c.Num("crew.r"+n)+.012f*c.Num("crew.w"+n),.1f,Math.Min(.97f,All[n].Talent+.25f));}
  static readonly string[] grades={"New","Getting there","Good","Very good","As good as it gets"};
  public static string Grade(RmCareer c,int n){float g=(Skill(c,n)-All[n].Talent)/(Math.Min(.97f,All[n].Talent+.25f)-All[n].Talent);return grades[Mathf.Clamp((int)(g*4f+.01f),0,4)];}
  public static RmBuild Build(RmCareer c,int n){RmBuild b=RmTune.Rival(new System.Random(911+n*131),Math.Min(2.8f,All[n].Level*.2f+c.Num("crew.r"+n)*.05f),1f);b.Painted=true;b.Hue=All[n].Hue;b.Sat=.8f;b.Val=.8f;b.Finish=RmFinish.Gloss;b.Glow=1;b.GlowHue=All[n].Hue;RmTune.Based(b);b.Clean();return b;}
  // Rode along: what their win is worth to the player (0: they didn't win). prize: what the winner of that race gets.
  public static int Rode(RmCareer c,int n,int place,int prize){c.Add("crew.r"+n,1);if(place!=1)return 0;c.Add("crew.w"+n,1);RmFigs.Add(c,"mates");return Math.Max(0,(int)(prize*Share/10f)*10);}
 }

 // ---- the rivals, who remember ----
 public sealed class RmPast {public int Met,Ahead,Behind,Rams,Mood; // Ahead: how often they beat the player; Behind: how often the player beat them; Mood: -100 furious .. 100 a friend
  public string Write(){return string.Join(",",Array.ConvertAll(new[]{Met,Ahead,Behind,Rams,Mood},x=>x.ToString(CultureInfo.InvariantCulture)));}
  public static RmPast Read(string s){RmPast p=new RmPast();if(string.IsNullOrEmpty(s))return p;string[] v=s.Split(',');int[] n=new int[5];for(int i=0;i<5&&i<v.Length;i++)int.TryParse(v[i],NumberStyles.Integer,CultureInfo.InvariantCulture,out n[i]);p.Met=Math.Max(0,n[0]);p.Ahead=Math.Max(0,n[1]);p.Behind=Math.Max(0,n[2]);p.Rams=Math.Max(0,n[3]);p.Mood=Math.Max(-100,Math.Min(100,n[4]));return p;}}
 public static class RmMemory {
  public static RmPast Of(RmCareer c,string name){return RmPast.Read(c.Get("riv."+name));}
  static void Keep(RmCareer c,string name,RmPast p){p.Mood=Math.Max(-100,Math.Min(100,p.Mood));c.Set("riv."+name,p.Write());}
  public static string Nemesis(RmCareer c){return c.Get("riv.nem");}public static string Rematch(RmCareer c){return c.Get("riv.again");}
  static bool Known(string[] names,string name){return name.Length>0&&Array.IndexOf(names,name)>=0;}
  // How much it is between them and the player.
  // v31: everybody the player has raced, the most personal first: for the cards in the RaceLab window.
  public static string[] Met(RmCareer c,int most){List<string> l=new List<string>();foreach(string k in c.Notes.Keys)if(k.StartsWith("riv.",StringComparison.Ordinal)&&k!="riv.nem"&&k!="riv.again"&&RmPast.Read(c.Notes[k]).Met>0)l.Add(k.Substring(4));string nem=Nemesis(c);l.Sort((a,b)=>{if(a==b)return 0;if(a==nem)return -1;if(b==nem)return 1;RmPast p=Of(c,a),q=Of(c,b);int d=Weight(q).CompareTo(Weight(p));if(d==0)d=q.Met.CompareTo(p.Met);return d!=0?d:string.CompareOrdinal(a,b);});if(l.Count>most)l.RemoveRange(most,l.Count-most);return l.ToArray();}
  // How personal it is, 0-1 (at 12 they can become the one rival).
  public static float Heat(RmPast p){return Math.Min(1f,Weight(p)/24f);}
  public static int Weight(RmPast p){return p.Met<3?0:p.Rams*3+p.Ahead*2+p.Behind+Math.Max(0,-p.Mood)/10;}
  // Rammed (hard: thrown off the road). While the race runs.
  public static void Rammed(RmCareer c,string name,bool hard){RmPast p=Of(c,name);p.Rams++;p.Mood-=hard?25:10;Keep(c,name,p);}
  // Taken out by the player: worse than any bump. counted: the knock that did it is in the books already.
  public static void Downed(RmCareer c,string name,bool counted){RmPast p=Of(c,name);if(!counted){p.Rams++;p.Mood-=10;}p.Mood-=20;Keep(c,name,p);}
  // After a race with them: who was ahead; clean: the player never rammed them in it.
  public static void Raced(RmCareer c,string name,bool playerAhead,bool clean){RmPast p=Of(c,name);p.Met++;if(playerAhead){p.Behind++;p.Mood+=clean?6:-4;}else{p.Ahead++;p.Mood+=clean?3:0;}Keep(c,name,p);}
  // Who it has got personal with: found once there is enough between them, and it stays them until it is settled. Beaten or
  // not, after a race with them they ask for a rematch.
  public static string Pick(RmCareer c,string[] names){string now=Nemesis(c);if(Known(names,now))return now;string best="";int most=11;foreach(string n in names){int w=Weight(Of(c,n));if(w>most){most=w;best=n;}}if(best.Length>0)c.Set("riv.nem",best);return best;}
  public static void Ask(RmCareer c,string name){c.Set("riv.again",name);}
  // The rematch was run: won, it is settled and they respect the player for it; lost, they stay. (false too when there was nothing to settle: the same race driven again)
  public static bool Settle(RmCareer c,string name,bool won){c.Set("riv.again",(string)null);if(!won||name.Length==0||Nemesis(c)!=name)return false;RmPast p=Of(c,name);p.Mood=40;p.Rams=0;p.Met=Math.Min(p.Met,2);Keep(c,name,p);c.Set("riv.nem",(string)null);RmFigs.Add(c,"settled");return true;} // (Met: they have to meet again a few times before it can get personal again)
  // What they say on the grid ("" : nothing).
  public static string Line(RmCareer c,string name,bool rematch,int pick){RmPast p=Of(c,name);if(rematch)return One(pick,"You and me, the same streets. Let's settle it.","No excuses this time. Not for me either.");if(p.Met==0&&p.Rams==0)return "";
   if(Nemesis(c)==name)return p.Rams>1?One(pick,"I told them to put me next to you. You know why.","My insurance knows you by name."):One(pick,"I only came because you're here.","Every race I lose sleep over has you in it.");
   if(p.Mood<=-20&&p.Rams>0)return One(pick,"I still have your paint on my door.","Stay off my bumper this time.","Touch my car again and see what happens.");
   if(p.Mood>=20)return p.Behind>p.Ahead?One(pick,"I'll get you one of these days. Drive well.","Good to see you. Leave me a place on the podium."):One(pick,"Clean and quick, like last time?","Good to see you. Nice car.");
   if(p.Ahead>=p.Behind+2)return One(pick,"You again? I kept second place warm for you.","That's "+p.Ahead+" for me. Want to make it "+(p.Ahead+1)+"?");
   if(p.Behind>=p.Ahead+2)return One(pick,"I've been practising. You'll see.","It can't go your way every time.");
   return "";}
  static string One(int pick,params string[] l){return l[(pick&0x7fffffff)%l.Length];}
  public static string Mood(RmPast p){return p.Mood<=-50?"furious":p.Mood<=-20?"angry":p.Mood>=50?"a friend":p.Mood>=20?"respects you":"no hard feelings";}
  // Who is in the next race: the one it is personal with more often than not, the others as it falls. n of the names, all different.
  public static List<string> Field(RmCareer c,string[] names,int n,System.Random r){List<string> left=new List<string>(names),l=new List<string>();string nem=Pick(c,names);if(n>0&&nem.Length>0&&r.NextDouble()<.65){l.Add(nem);left.Remove(nem);}while(l.Count<n&&left.Count>0){int i=r.Next(left.Count);l.Add(left[i]);left.RemoveAt(i);}return l;}
  // How much better that makes them drive.
  public static float Edge(RmCareer c,string name){return name.Length>0&&Nemesis(c)==name?.12f:Of(c,name).Mood<=-30?.04f:0f;}
 }
}
