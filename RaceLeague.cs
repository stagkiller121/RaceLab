using System;
using System.Collections.Generic;
using System.IO;
using ICities;
using UnityEngine;
namespace CitiesStreetRacing {
 // The street racing scene (2026-10-30, v6): who the racers are and what they've done, kept with the city.
 // - Racers: a street name and nickname each, reputation (REP), wins, podiums, crashes, busts; skill that grows with
 //   races (and nerves after a big crash). The Blacklist: the ten with the most REP.
 // - Rivalries: head-to-head records; rivals race each other harder (RaceDriver) and duel more often (Meetups).
 // - A championship season: F1 points every race, a champion every ten races.
 // - Track records per route: best race time and best lap, with the holder.
 // - Betting at the start line, paid out of (and into) the city's money; police fines for busted racers.
 // - Hype: close finishes, overtakes, crashes and records draw bigger crowds to the next meets.
 // - Race results with awards (Driver of the Day, Drift King, Top Speed, Most Overtakes, Hardest Hit).
 // Simulation thread changes it; the panel reads the published copies.

 // ---- race news (the ticker) ----
 public enum NewsKind {Overtake,FastestLap,TrackRecord,LapRecord,PhotoFinish,Win,Wreck,Puncture,BlownEngine,Overheat,PerfectLaunch,BoggedLaunch,JumpStart,Divebomb,Revenge,Eliminated,PinkSlip,Duel,Drag,BetWon,BetLost,Champion,Blacklist,BigDrift,Rivals,Busted,Final,
  BigAir,Spiked,GreenFlag,SpeedCamera,Undercover,Bounty,Challenge,Retired,Comeback,Achievement,Upgrade,TeamWin,DriftWin,TimeAttack,Outrun,Burnout,Lookout,Stoplight,Cannonball,Theme,AllTime,
  Chase} // (v17: a police chase run, in its own words - always the last: new kinds go at the end)
 public struct NewsItem {public NewsKind Kind;public ushort Car,Other;public float Value;public double At;public string Text;}
 public static class RaceNews {
  static readonly NewsItem[] ring=new NewsItem[64];static int head;static readonly System.Diagnostics.Stopwatch watch=System.Diagnostics.Stopwatch.StartNew();
  public static double Now{get{return watch.Elapsed.TotalSeconds;}}
  public static void Add(ushort car,ushort other,NewsKind kind,float value=0f,string text=null){lock(ring){ring[head&63]=new NewsItem{Kind=kind,Car=car,Other=other,Value=value,At=Now,Text=text};head++;}}
  public static int Head{get{lock(ring)return head;}}
  public static NewsItem Get(int i){lock(ring)return ring[i&63];}
  // The ticker line for an item (names looked up now); the common ones are said a few different ways (v7), picked by
  // the item so a line doesn't change while it's shown.
  public static string Line(NewsItem n){string a=League.NameOf(n.Car),b=League.NameOf(n.Other);int v=(int)((((uint)n.Car*2654435761u)^((uint)n.Other*40503u)^(uint)(n.At*7.0))>>7&0xFFFF);string p=((int)n.Value).ToString();
   switch(n.Kind){
    case NewsKind.Overtake:switch(v%4){case 0:return a+" passes "+b+" for P"+p;case 1:return a+" gets by "+b+" - P"+p+"!";case 2:return a+" squeezes past "+b+" into P"+p;default:return "Move of the night? "+a+" on "+b+" for P"+p;}
    case NewsKind.FastestLap:return "Fastest lap: "+a+", "+Clock(n.Value);
    case NewsKind.TrackRecord:return "NEW TRACK RECORD! "+a+", "+Clock(n.Value);
    case NewsKind.LapRecord:return "NEW LAP RECORD! "+a+", "+Clock(n.Value);
    case NewsKind.PhotoFinish:return v%2==0?"PHOTO FINISH! "+a+" beats "+b+" by "+(n.Value*1000f).ToString("0")+" ms":"Too close to call... "+a+" by "+(n.Value*1000f).ToString("0")+" ms over "+b+"!";
    case NewsKind.Win:switch(v%3){case 0:return a+" wins"+(n.Text!=null?" "+n.Text:"")+"!";case 1:return "Checkered flag: "+a+(n.Text!=null?" takes "+n.Text:" takes it")+"!";default:return a+" is first across the line"+(n.Text!=null?" at "+n.Text:"")+"!";}
    case NewsKind.Wreck:switch(v%3){case 0:return a+" is wrecked"+(n.Text!=null?" ("+n.Text+")":"")+"!";case 1:return "Big crash! "+a+" is out"+(n.Text!=null?" - "+n.Text:"");default:return "Disaster for "+a+(n.Text!=null?": "+n.Text:"")+"!";}
    case NewsKind.Puncture:return v%2==0?a+" has a puncture!":a+" is on three wheels - puncture!";
    case NewsKind.BlownEngine:return a+" has blown the engine!";
    case NewsKind.Overheat:return a+"'s engine is overheating - too much nitro";
    case NewsKind.PerfectLaunch:return v%2==0?"Perfect launch by "+a+"!":a+" nails the start!";
    case NewsKind.BoggedLaunch:return a+" bogs down off the line";
    case NewsKind.JumpStart:return a+" jumped the start! +1 s";
    case NewsKind.Divebomb:switch(v%3){case 0:return a+" dives up the inside of "+b+"!";case 1:return "Lunge! "+a+" throws it up the inside of "+b;default:return a+" sends it down the inside of "+b+"!";}
    case NewsKind.Revenge:return v%2==0?a+" is out for revenge on "+b+"!":a+" hasn't forgotten what "+b+" did...";
    case NewsKind.Eliminated:return a+" is eliminated";
    case NewsKind.PinkSlip:return a+" wins "+b+"'s car in a pink slip race!";
    case NewsKind.Duel:return "Grudge match: "+a+" vs "+b;
    case NewsKind.Drag:return a+": "+n.Value.ToString("0.000")+" s"+(n.Text!=null?" at "+n.Text:"");
    case NewsKind.BetWon:return "Your bet on "+a+" pays "+Money((int)n.Value)+"!";
    case NewsKind.BetLost:return "Your bet on "+a+" is lost";
    case NewsKind.Champion:return (a.Length>0?a:n.Text??"")+" is the season "+p+" champion!";
    case NewsKind.Blacklist:return a+" climbs to #"+p+" on the Blacklist";
    case NewsKind.BigDrift:switch(v%3){case 0:return a+": "+((int)n.Value).ToString("N0")+" drift points";case 1:return "Sideways! "+a+" links "+((int)n.Value).ToString("N0")+" points";default:return "Smoke show from "+a+": "+((int)n.Value).ToString("N0")+" points";}
    case NewsKind.Rivals:return "Rivals on the grid: "+a+" and "+b;
    case NewsKind.Busted:return a+" is busted - fined "+Money((int)n.Value);
    case NewsKind.BigAir:return v%2==0?a+" flies! "+n.Value.ToString("0.0")+" s in the air":"Big air from "+a+" - "+n.Value.ToString("0.0")+" s!";
    case NewsKind.Spiked:return a+" runs over a police spike strip!";
    case NewsKind.GreenFlag:return "Green flag! \""+(n.Text??"")+"\" is on";
    case NewsKind.SpeedCamera:return "Flash! "+a+" caught by the speed camera at "+p+" km/h";
    case NewsKind.Undercover:return "BUSTED! "+a+" was an undercover cop all along!";
    case NewsKind.Bounty:return a+" beats Blacklist #1 "+b+" and claims the bounty!";
    case NewsKind.Challenge:return a+" takes "+b+"'s spot on the Blacklist (#"+p+")!";
    case NewsKind.Retired:return a+" retires from street racing ("+(n.Text??"")+")";
    case NewsKind.Comeback:return a+" is back - out of retirement!";
    case NewsKind.Achievement:return a+" unlocks \""+(n.Text??"")+"\"";
    case NewsKind.Upgrade:return a+" bolts on a Stage "+p+" kit";
    case NewsKind.DriftWin:return a+" wins the drift battle with "+((int)n.Value).ToString("N0")+" points!";
    case NewsKind.TimeAttack:return a+" sets the fastest time: "+Clock(n.Value);
    case NewsKind.Outrun:return a+" outruns "+b+"!";
    case NewsKind.Burnout:return a+" wins the burnout contest against "+b+"!";
    case NewsKind.Stoplight:return a+" and "+b+" race from the lights!";
    case NewsKind.TeamWin:case NewsKind.Lookout:case NewsKind.Cannonball:case NewsKind.Theme:case NewsKind.AllTime:case NewsKind.Final:return n.Text??"";}
   return n.Text??"";}
  public static string Clock(float s){if(s<=0f||float.IsNaN(s))return "-";int m=(int)(s/60f);return m>0?m+":"+(s-m*60f).ToString("00.00"):s.ToString("0.00")+" s";}
  public static string Money(int cents){return "₡"+(cents/100).ToString("N0");}
 }

 public sealed class Profile {public uint Key;public string Name="",Nick="",Car="";public int Rep,Races,Wins,Podiums,Dnfs,Crashes,Busts,Points,Titles;public float BestDrift,TopSpeed,Skill;public int Nerves;
  // v7: crew (0 none), prize money (whole credits), tuning stage (0-3), achievements (bits, League.Feats), wins in a
  // row, retired, the longest jump (s)
  public int Crew,Cash=1500,Stage,Achieve,Streak;public bool Retired;public float LongestAir;
  public string Full{get{return Nick.Length>0?Name+" \""+Nick+"\"":Name;}}
  public string Handle{get{return Nick.Length>0?Nick:Name;}}}
 public sealed class Board {public string Name="",Car="";public float Time;} // a route's top five
 public sealed class TrackRecord {public int Track;public string Route="",RaceHolder="",LapHolder="";public float Race,Lap;public int Laps,TopLaps;public readonly List<Board> Top=new List<Board>();public Board[] TopView=new Board[0];}
 // v7 entry numbers: the longest jump (s), health at the end (-1 unknown), team (0 none), the car's index, the
 // character, lap times and the place after each lap (the lap chart)
 public sealed class ResultEntry {public ushort Car;public uint Key;public string Name="",Model="",Status="";public int Place,Start,Overtakes,Laps;public float Time,Gap,BestLap,Top,Trap,Drift,Hit;public bool Jump;
  public float Air,Hp=-1f;public int Team,PI;public Persona Persona;public float[] LapTimes=new float[0];public int[] LapPlaces=new int[0];
  public int Heat,UnitsLost,Rep,Cash;public bool Last;} // (v17, a police chase run: the heat on the car at the end, police cars it put out, what it earned, the last one running)
 public sealed class RaceResult {public string Name="",Format="";public int Laps,Track,Season;public readonly List<ResultEntry> Entries=new List<ResultEntry>();public readonly List<string> Awards=new List<string>();public double At;public string[] Teams;
  public bool Run;public float Seconds;} // (v17: a police chase run's card - Status says how each car ended - and how long the run lasted)
 public sealed class Legend {public string Name="",Car="",Crew="";public int Wins,Titles,Races,Rep;} // the Hall of Fame
 public sealed class Feat {public string Title="",Name="",Car="",Unit="";public float Value;public bool Lower;} // an all-time record
 public sealed class CrewRow {public string Name="";public int Points,Members,Wins,Rep;}
 public sealed class Bet {public ushort Car;public string Name="";public int Amount;public float Odds;public int Meet;}

 public static class League {
  static readonly Dictionary<uint,Profile> profiles=new Dictionary<uint,Profile>();static readonly Dictionary<ulong,int[]> h2h=new Dictionary<ulong,int[]>();static readonly Dictionary<int,TrackRecord> records=new Dictionary<int,TrackRecord>();
  static readonly Dictionary<ushort,uint> drivers=new Dictionary<ushort,uint>(); // car -> racer while racing
  public static volatile RaceResult LastResult;public static volatile Profile[] Blacklist=new Profile[0],Season=new Profile[0];public static volatile TrackRecord[] Records=new TrackRecord[0];
  public static volatile float Hype;public static volatile int SeasonRace,SeasonNo=1,Races;public const int SeasonLength=10;
  public static volatile Bet Wager;public static volatile int Winnings,FinesTaken; // the player's bet, its total result; fines into the city budget (cents)
  public static volatile bool Betting=true,Fines=true,Formats=true; // panel switches (Formats: duels, pink slips, elimination, drag races at meets)
  static readonly int[] points={25,18,15,12,10,8,6,4,2,1};
  static readonly string[] nicks={"Ghost","Nitro","Viper","Blaze","Bullet","Shadow","Razor","Turbo","Maverick","Phantom","Rocket","Cobra","Torque","Slick","Hammer","Comet","Apex","Burnout","Redline","Wraith","Fury","Chrome","Lightning","Diesel","Spark","Bandit","Rogue","Saint","Jackal","Neon","Havoc","Static","Rally","Duke","Cyclone","Banshee","Hurricane","Gearbox","Ace","Kid","Smoke","Ice","Sideways","Lucky","Doc","Boost","Outlaw","Night Owl","Zero","Blitz"};
  // ---- v7: crews, characters, prize money and tuning, the Hall of Fame, all-time records ----
  public static readonly string[] Crews={"","Night Shift","Neon Kings","Asphalt Saints","Redline Syndicate","Chrome Wolves","Static Union","Boulevard Bandits","Smoke & Mirrors"};
  static readonly float[] crewHue={0f,.62f,.83f,.08f,0f,.55f,.33f,.13f,.75f};
  public static string CrewName(int c){return c>0&&c<Crews.Length?Crews[c]:"";}
  public static string CrewTag(int c){return c>0&&c<Crews.Length?"#"+Crews[c].Replace(" ","").Replace("&",""):"";}
  static int CrewFor(uint key){int c=(int)(((key*2246822519u)>>9)%11u);return c<3?0:c-2;} // about a quarter ride alone
  // The racer's colours: their crew's hue (a shade of their own), else their own.
  public static Color Colour(Profile p){uint h=p.Key*2654435761u;float hue=p.Crew>0?(crewHue[p.Crew]+((h>>8)%100u)/100f*.06f+.97f)%1f:((h>>8)%1000u)/1000f;return Color.HSVToRGB(hue,.65f+((h>>18)%30u)/100f,.75f+((h>>4)%25u)/100f);}
  public static volatile CrewRow[] CrewTable=new CrewRow[0];public static volatile Legend[] Hall=new Legend[0];public static volatile Feat[] AllTime=new Feat[0];
  static readonly List<Legend> hall=new List<Legend>();
  static Feat[] feats=NewFeats();
  static Feat[] NewFeats(){return new[]{new Feat{Title="Top speed",Unit="km/h"},new Feat{Title="Biggest drift",Unit="pts"},new Feat{Title="Longest jump",Unit="s"},new Feat{Title="Hardest hit",Unit="km/h"},new Feat{Title="Fastest drag (402 m)",Unit="s",Lower=true},new Feat{Title="Longest win streak",Unit="wins"}};}
  public static readonly string[] Feats={"First win","Hat-trick","Podium regular","Drift king","Frequent flyer","Untouchable","Comeback kid","Survivor","Speed demon","Legend"};
  public const int EntryFee=300;static readonly int[] StageCost={6000,15000,32000};
  // The driver's character for this race: rookies (under three races), veterans (25+), drifters (a sliding car),
  // hotheads and dirty racers (aggressive), clean racers; one racer keeps the same one race to race.
  internal static Persona PersonaFor(ushort car,RacerStats s,Drivetrain drive){Persona own;if(CimAuto.Drives(car,out own))return own;Profile p=ProfileOf(car);uint key=p!=null?p.Key:(uint)car*2654435761u;int races=p!=null?p.Races:5;
   if(p!=null&&races<3)return Persona.Rookie;if(races>=25&&((key>>3)&1u)==0u)return Persona.Veteran;
   if(s!=null&&s.Drift>.65f&&drive!=Drivetrain.Front)return Persona.Drifter;
   float ag=s!=null?s.Aggression:.5f;uint r=(key>>11)%100u;
   if(ag>.68f)return r<50u?Persona.Hothead:Persona.Dirty;if(ag<.42f&&r<60u)return Persona.Clean;if(r<10u)return Persona.Dirty;if(r<22u)return Persona.Clean;return Persona.Racer;}
  // The racer's tuning stage on this race's car: more power, grip, brakes and top speed.
  internal static void Upgrade(ushort car,RacerStats s){Profile p=ProfileOf(car);if(p==null||s==null||p.Stage<=0)return;int n=Math.Min(3,p.Stage);
   s.Accel=Mathf.Clamp01(s.Accel+.06f*n);s.Grip=Mathf.Clamp01(s.Grip+.04f*n);s.Brakes=Mathf.Clamp01(s.Brakes+.05f*n);s.Top=Math.Min(RacerRules.MaxTop,s.Top*(1f+.02f*n));s.Handling=Math.Min(.98f,s.Handling+.02f*n);}
  // A fine (speed camera): off the racer's money, into the city budget.
  internal static void Fine(ushort car,int credits){Profile p=ProfileOf(car);if(p!=null)p.Cash=Math.Max(0,p.Cash-credits);if(Fines){Money(credits*100);FinesTaken+=credits*100;}}
  // A burnout contest won at a meet: a little REP.
  internal static void Cheer(ushort car,uint citizen,int rep){Get(KeyOf(car,citizen),car).Rep+=rep;}
  public static int RankOf(uint key){Profile[] b=Blacklist;for(int i=0;i<b.Length;i++)if(b[i].Key==key)return i+1;return 0;}
  static int Rank(Profile[] list,uint key){for(int i=0;i<list.Length;i++)if(list[i].Key==key)return i+1;return 0;}
  // The racer posts on Chirper (nickname, crew hashtag).
  static void Post(Profile p,ushort car,string text){StreetNews.Post(p.Handle,text+(p.Crew>0?" "+CrewTag(p.Crew):"")+" #streetracing",car);}
  static readonly string[] boasts={"Too easy.","Who's next?","Another one for the wall.","Smoked 'em.","Did anyone get the plate number? No? Good.","They never stood a chance."};
  static readonly string[] brags={"First win on the streets. Won't be the last.","Three in a row. Somebody stop me.","Ten podiums and counting.","5,000 drift points in one race. Tyres: gone.","Did you SEE that jump?","Won it without a scratch.","Last on the grid, first at the flag.","Held together with tape and spite, but I finished.","Ever seen a car go THAT fast through this town?","Season champion. Bow down."};
  static void Achievements(Profile p,ResultEntry e,RaceResult r){
   for(int i=0;i<Feats.Length;i++){if((p.Achieve>>i&1)!=0)continue;bool got=false;
    switch(i){case 0:got=e.Place==1;break;case 1:got=p.Streak>=3;break;case 2:got=p.Wins+p.Podiums>=10;break;case 3:got=e.Drift>=5000f;break;case 4:got=e.Air>=1.5f;break;
     case 5:got=e.Place==1&&e.Hp>=99f;break;case 6:got=e.Place==1&&r.Entries.Count>=4&&e.Start>=r.Entries.Count;break;case 7:got=e.Place>0&&e.Hp>0f&&e.Hp<=15f;break;case 8:got=Math.Max(e.Top,e.Trap)>=25f;break;case 9:got=p.Titles>0;break;}
    if(!got)continue;p.Achieve|=1<<i;RaceNews.Add(e.Car,0,NewsKind.Achievement,0f,Feats[i]);Post(p,e.Car,brags[i]);}}
  // All-time records: true when this beats the old one (a new record is news).
  static void Record(int i,float value,string name,string car){Feat f=feats[i];if(value<=0f)return;bool better=f.Value<=0f||(f.Lower?value<f.Value:value>f.Value);if(!better)return;bool news=f.Value>0f;f.Value=value;f.Name=name;f.Car=car;
   if(news){RaceNews.Add(0,0,NewsKind.AllTime,0f,"ALL-TIME RECORD! "+f.Title+": "+name+", "+Show(f));Hype+=2f;}}
  public static string Show(Feat f){return f.Unit=="s"?f.Value.ToString("0.00")+" s":f.Unit=="wins"?((int)f.Value)+" wins":((int)f.Value).ToString("N0")+" "+f.Unit;}
  // A route's top five race times (one per racer; reset when the route's lap count changes).
  static void Boards(TrackRecord t,RaceResult r){if(r.Format=="Drift battle"||r.Format=="Outrun")return;if(t.TopLaps!=r.Laps){t.Top.Clear();t.TopLaps=r.Laps;}
   foreach(ResultEntry e in r.Entries){if(e.Place<=0||e.Time<=0f)continue;Board mine=t.Top.Find(x=>x.Name==e.Name);if(mine!=null){if(e.Time<mine.Time){mine.Time=e.Time;mine.Car=e.Model;}}else t.Top.Add(new Board{Name=e.Name,Car=e.Model,Time=e.Time});}
   t.Top.Sort((x,y)=>x.Time.CompareTo(y.Time));if(t.Top.Count>5)t.Top.RemoveRange(5,t.Top.Count-5);}
  static uint Hash(string s){uint h=2166136261u;foreach(char c in s){h^=c;h*=16777619u;}return h;}
  // The racer behind the wheel: the driver (citizen), or a generated test racer by its name.
  internal static uint KeyOf(ushort car,uint citizen){if(citizen!=0)return citizen;string n=VehicleName(car);return 0x80000000u|(Hash(n)&0x7FFFFFFFu);}
  static string VehicleName(ushort car){try{string n=VehicleManager.instance.GetVehicleName(car);return string.IsNullOrEmpty(n)?"Car "+car:n;}catch(Exception){return "Car "+car;}}
  // (profiles are read by the panel and the ticker on the Unity thread: changes to the set go under the drivers lock)
  internal static Profile Get(uint key,ushort car){Profile p;lock(drivers)if(profiles.TryGetValue(key,out p))return p;
   string name=(key&0x80000000u)==0?SafeCitizen(key):VehicleName(car);p=new Profile{Key=key,Name=name,Nick=nicks[(int)((key*2654435761u)>>8)%nicks.Length],Crew=CrewFor(key)};lock(drivers)profiles[key]=p;return p;}
  static string SafeCitizen(uint c){try{string n=CitizenManager.instance.GetCitizenName(c);return string.IsNullOrEmpty(n)?"Driver "+c:n;}catch(Exception){return "Driver "+c;}}
  // A race starts: who drives what (for names, rivalries, the ticker).
  internal static void Enter(ushort car,uint citizen){uint k=KeyOf(car,citizen);lock(drivers)drivers[car]=k;Profile p=Get(k,car);if(p.Retired){p.Retired=false;RaceNews.Add(car,0,NewsKind.Comeback);}try{VehicleInfo i=VehicleManager.instance.m_vehicles.m_buffer[car].Info;if(i!=null)p.Car=Nice(i.name);}catch(Exception){}}
  internal static void Leave(ushort car){lock(drivers)drivers.Remove(car);}
  internal static string ShortName(string asset){return Nice(asset);}
  static string Nice(string asset){int dot=asset.IndexOf('.');string s=dot>=0&&dot<asset.Length-1?asset.Substring(dot+1):asset;return s.Replace("_Data","").Trim();}
  public static string NameOf(ushort car){if(car==0)return "";Profile p=ProfileOf(car);return p!=null?p.Full:VehicleName(car);}
  public static Profile ProfileOf(ushort car){lock(drivers){uint k;Profile p;return drivers.TryGetValue(car,out k)&&profiles.TryGetValue(k,out p)?p:null;}}
  // Skill earned (races and wins, up to +0.05) and nerves after a wreck (composure, for two races).
  public static float SkillBonus(ushort car){Profile p=ProfileOf(car);return p==null?0f:Mathf.Clamp(p.Skill,0f,.05f);}
  public static bool Nervous(ushort car){Profile p=ProfileOf(car);return p!=null&&p.Nerves>0;}
  static ulong Pair(uint a,uint b){return a<b?((ulong)a<<32)|b:((ulong)b<<32)|a;}
  // Rivals: three races or more together and close on wins.
  public static bool Rivals(ushort a,ushort b){uint ka,kb;lock(drivers){if(!drivers.TryGetValue(a,out ka)||!drivers.TryGetValue(b,out kb))return false;}int[] r;if(!h2h.TryGetValue(Pair(ka,kb),out r))return false;return r[0]+r[1]>=3&&Math.Abs(r[0]-r[1])<=2;}
  internal static bool RivalKeys(uint a,uint b){int[] r;return h2h.TryGetValue(Pair(a,b),out r)&&r[0]+r[1]>=3&&Math.Abs(r[0]-r[1])<=2;}
  public static string HeadToHead(uint a,uint b){int[] r;if(!h2h.TryGetValue(Pair(a,b),out r))return "";bool first=a<b;return (first?r[0]:r[1])+"-"+(first?r[1]:r[0]);}

  // ---- a race ended: points, REP, records, rivalries, bets, hype; the results for the panel ----
  internal static void Finish(RaceResult r){if(r==null||r.Entries.Count<2)return;r.At=RaceNews.Now;Races++;
   r.Entries.Sort((x,y)=>{int px=x.Place>0?x.Place:999,py=y.Place>0?y.Place:999;return px.CompareTo(py);});
   ResultEntry win=r.Entries[0].Place>0?r.Entries[0]:null;Profile[] listed=Blacklist;
   // awards
   ResultEntry dotd=null,drift=null,top=null,over=null,hit=null;foreach(ResultEntry e in r.Entries){int gain=e.Start-e.Place;
    if(e.Place>0&&(dotd==null||gain+e.Overtakes>dotd.Start-dotd.Place+dotd.Overtakes))dotd=e;if(drift==null||e.Drift>drift.Drift)drift=e;if(top==null||Math.Max(e.Trap,e.Top)>Math.Max(top.Trap,top.Top))top=e;if(over==null||e.Overtakes>over.Overtakes)over=e;if(hit==null||e.Hit>hit.Hit)hit=e;}
   if(dotd!=null)r.Awards.Add("Driver of the Day: "+dotd.Name+(dotd.Start>dotd.Place?" (P"+dotd.Start+" to P"+dotd.Place+")":""));
   if(drift!=null&&drift.Drift>=500f)r.Awards.Add("Drift King: "+drift.Name+" ("+((int)drift.Drift).ToString("N0")+" pts)");
   if(top!=null)r.Awards.Add("Top Speed: "+top.Name+" ("+(Math.Max(top.Trap,top.Top)*3.6f).ToString("0")+" km/h)");
   if(over!=null&&over.Overtakes>0)r.Awards.Add("Most Overtakes: "+over.Name+" ("+over.Overtakes+")");
   if(hit!=null&&hit.Hit>=6f)r.Awards.Add("Hardest Hit: "+hit.Name+" ("+(hit.Hit*3.6f).ToString("0")+" km/h)");
   // the season, REP, progression
   int n=0;foreach(ResultEntry e in r.Entries){Profile p=Get(e.Key,e.Car);p.Races++;p.Skill=Math.Min(.05f,p.Skill+.002f);if(p.Nerves>0)p.Nerves--;p.TopSpeed=Math.Max(p.TopSpeed,Math.Max(e.Top,e.Trap));p.BestDrift=Math.Max(p.BestDrift,e.Drift);
    if(e.Place>0){if(e.Place<=points.Length)p.Points+=points[e.Place-1];if(e.Place==1){p.Wins++;p.Skill=Math.Min(.05f,p.Skill+.004f);p.Rep+=100;}else if(e.Place<=3){p.Podiums++;p.Rep+=40;}else p.Rep+=10;}
    else{p.Dnfs++;if(e.Status.Contains("wreck")||e.Status.Contains("crash")){p.Crashes++;p.Nerves=2;p.Rep=Math.Max(0,p.Rep-30);}}
    p.Rep+=e.Overtakes*3+(int)(e.Drift/1000f);n++;
    // prize money (the entry fee in, the purse out to the top three) and the next tuning stage when it's affordable
    p.Cash=Math.Max(0,p.Cash-EntryFee+(e.Place==1?4000+600*r.Entries.Count:e.Place==2?1500:e.Place==3?800:0));if(e.Place==1)p.Streak++;else p.Streak=0;p.LongestAir=Math.Max(p.LongestAir,e.Air);
    if(p.Stage<3&&p.Cash>=StageCost[p.Stage]){p.Cash-=StageCost[p.Stage];p.Stage++;RaceNews.Add(e.Car,0,NewsKind.Upgrade,p.Stage);}}
   // the bounty on the Blacklist's number one: whoever beats them gets a fat purse and a lot of REP
   if(listed.Length>0){ResultEntry boss=null;foreach(ResultEntry e in r.Entries)if(e.Key==listed[0].Key)boss=e;
    if(boss!=null){ResultEntry hunter=null;foreach(ResultEntry e in r.Entries)if(e!=boss&&e.Key!=boss.Key&&e.Place>0&&(boss.Place<=0||e.Place<boss.Place)&&(hunter==null||e.Place<hunter.Place))hunter=e;
     if(hunter!=null){Profile ph=Get(hunter.Key,hunter.Car);ph.Rep+=200;ph.Cash+=5000;RaceNews.Add(hunter.Car,boss.Car,NewsKind.Bounty);r.Awards.Add("Bounty: "+hunter.Name+" beat Blacklist #1 "+boss.Name);Hype+=3f;}}}
   // a Blacklist challenge: the challenger who wins takes the spot
   if(r.Format=="Blacklist challenge"&&win!=null&&r.Entries.Count==2){ResultEntry lose=r.Entries[1];int rank=Rank(listed,lose.Key),mine=Rank(listed,win.Key);
    if(rank>0&&(mine==0||mine>rank)){Profile pw=Get(win.Key,win.Car),pl=Get(lose.Key,lose.Car);pw.Rep=Math.Max(pw.Rep,pl.Rep+10);pl.Rep=(int)(pl.Rep*.85f);RaceNews.Add(win.Car,lose.Car,NewsKind.Challenge,rank);Hype+=2f;}}
   // a team race: every place scores, the team with more points wins (and its racers get REP)
   if(r.Teams!=null&&r.Teams.Length==2){int ta=0,tb=0;foreach(ResultEntry e in r.Entries){int pts=e.Place>0&&e.Place<=points.Length?points[e.Place-1]:0;if(e.Team==1)ta+=pts;else if(e.Team==2)tb+=pts;}
    if(ta!=tb){int wt=ta>tb?1:2;string line=r.Teams[wt-1]+" win the team race "+Math.Max(ta,tb)+"-"+Math.Min(ta,tb);foreach(ResultEntry e in r.Entries)if(e.Team==wt)Get(e.Key,e.Car).Rep+=25;RaceNews.Add(0,0,NewsKind.TeamWin,0f,line);r.Awards.Add("Team: "+line);}}
   // rivalries: every pair, who finished ahead
   for(int i=0;i<r.Entries.Count;i++)for(int j=i+1;j<r.Entries.Count;j++){ResultEntry a=r.Entries[i],b=r.Entries[j];if(a.Key==b.Key)continue;ulong key=Pair(a.Key,b.Key);int[] h;if(!h2h.TryGetValue(key,out h))h2h[key]=h=new int[2];bool aWins=a.Place>0&&(b.Place<=0||a.Place<b.Place);if(a.Place<=0&&b.Place<=0)continue;h[(a.Key<b.Key)==aWins?0:1]++;}
   // records (per route: the whole race at this many laps, and a lap)
   if(r.Track!=0&&win!=null){TrackRecord t;if(!records.TryGetValue(r.Track,out t))records[r.Track]=t=new TrackRecord{Track=r.Track,Route=r.Name};
    if(win.Time>0f&&(t.Race<=0f||t.Laps==r.Laps&&win.Time<t.Race)){bool beat=t.Race>0f;t.Race=win.Time;t.Laps=r.Laps;t.RaceHolder=win.Name;if(beat){RaceNews.Add(win.Car,0,NewsKind.TrackRecord,win.Time);Hype+=4f;}}
    foreach(ResultEntry e in r.Entries)if(e.BestLap>0f&&(t.Lap<=0f||e.BestLap<t.Lap)){bool beat=t.Lap>0f;t.Lap=e.BestLap;t.LapHolder=e.Name;if(beat){RaceNews.Add(e.Car,0,NewsKind.LapRecord,e.BestLap);Hype+=2f;}}
    Boards(t,r);}
   // all-time records
   foreach(ResultEntry e in r.Entries){Profile p=Get(e.Key,e.Car);Record(0,Math.Max(e.Top,e.Trap)*3.6f,e.Name,e.Model);Record(1,e.Drift,e.Name,e.Model);Record(2,e.Air,e.Name,e.Model);if(e.Hit>=6f)Record(3,e.Hit*3.6f,e.Name,e.Model);
    if(r.Format=="Drag race"&&e.Place>0&&e.Time>0f)Record(4,e.Time,e.Name,e.Model);Record(5,p.Streak,e.Name,e.Model);}
   // the player's bet
   Bet bet=Wager;if(bet!=null){bool mine=false;foreach(ResultEntry e in r.Entries)if(e.Car==bet.Car)mine=true;
    if(mine){Wager=null;if(win!=null&&win.Car==bet.Car){int pay=(int)(bet.Amount*bet.Odds);Money(pay);Winnings+=pay-bet.Amount;RaceNews.Add(bet.Car,0,NewsKind.BetWon,pay);}else{Winnings-=bet.Amount;RaceNews.Add(bet.Car,0,NewsKind.BetLost);}}}
   // hype from a close finish and a full field
   if(r.Entries.Count>=2&&r.Entries[1].Place==2&&r.Entries[1].Gap<.5f)Hype+=3f;Hype=Math.Min(100f,Hype+r.Entries.Count*.5f);
   // the season
   SeasonRace++;r.Season=SeasonNo;if(SeasonRace>=SeasonLength){Profile champ=null;foreach(Profile p in profiles.Values)if(p.Points>0&&(champ==null||p.Points>champ.Points))champ=p;
    if(champ!=null){champ.Titles++;champ.Rep+=300;ushort car=0;foreach(ResultEntry e in r.Entries)if(e.Key==champ.Key)car=e.Car;RaceNews.Add(car,0,NewsKind.Champion,SeasonNo,champ.Full);}
    foreach(Profile p in profiles.Values)p.Points=0;SeasonRace=0;SeasonNo++;}
   // achievements, retirements (the greats go to the Hall of Fame), the winner's post
   foreach(ResultEntry e in r.Entries){Profile p=Get(e.Key,e.Car);Achievements(p,e,r);
    if(!p.Retired&&p.Races>=25&&SimulationManager.instance.m_randomizer.Int32(1000u)<20+10*Math.Min(8,p.Crashes)){p.Retired=true;RaceNews.Add(e.Car,0,NewsKind.Retired,0f,p.Wins+" wins in "+p.Races+" races");Post(p,e.Car,"That's it for me. Thanks for the races.");
     if(p.Wins>=5||p.Titles>0)lock(drivers){hall.Add(new Legend{Name=p.Full,Car=p.Car,Crew=CrewName(p.Crew),Wins=p.Wins,Titles=p.Titles,Races=p.Races,Rep=p.Rep});}}}
   if(win!=null&&SimulationManager.instance.m_randomizer.Int32(2u)==0){Profile pw=Get(win.Key,win.Car);Post(pw,win.Car,boasts[SimulationManager.instance.m_randomizer.Int32((uint)boasts.Length)]);}
   // Blacklist climbers
   Profile[] before=Blacklist;Publish();for(int i=0;i<Blacklist.Length;i++){bool was=false;for(int j=0;j<before.Length&&j<=i;j++)if(before[j].Key==Blacklist[i].Key)was=true;if(!was)foreach(ResultEntry e in r.Entries)if(e.Key==Blacklist[i].Key)RaceNews.Add(e.Car,0,NewsKind.Blacklist,i+1);}
   LastResult=r;}
  // ---- v17: a police chase run. It is no race: no race counted, no season points, no entry fee, no head-to-head, no
  // records, no bet, no hype - a run moves a driver's REP, money and top speed, and a wreck their nerve. Nothing more
  // is saved than was. ----
  // A car is out of its run (Street.Settle): what the run was worth to its driver, there and then (RunRules.Rep, Cash;
  // rep < 0: a wreck). The next tuning stage is bought when the money is there, as after a race.
  internal static void RunOut(ushort car,uint key,bool wreck,int rep,int cash,float top){Profile p=Get(key,car);p.Rep=Math.Max(0,p.Rep+rep);p.Cash=Math.Max(0,p.Cash+Math.Max(0,cash));p.TopSpeed=Math.Max(p.TopSpeed,top);
   if(wreck){p.Crashes++;p.Nerves=2;}
   if(p.Stage<3&&p.Cash>=StageCost[p.Stage]){p.Cash-=StageCost[p.Stage];p.Stage++;RaceNews.Add(car,0,NewsKind.Upgrade,p.Stage);}}
  // The run is over (Street.Card): its card - the ones that got away first, then the ones still running when they left
  // it, the ones let go, the busted and the wrecked; the longest run first among each - and its awards. What each
  // driver earned is theirs already (RunOut); here the Blacklist is made anew and its climbers named.
  internal static void RunFinish(RaceResult r){if(r==null||r.Entries.Count==0)return;r.At=RaceNews.Now;r.Run=true;r.Season=SeasonNo;
   r.Entries.Sort((x,y)=>{int a=RunRank(x.Status),b=RunRank(y.Status);return a!=b?a.CompareTo(b):x.Time!=y.Time?y.Time.CompareTo(x.Time):x.Car.CompareTo(y.Car);});
   ResultEntry last=null,longest=null,top=null,downs=null,paid=null;foreach(ResultEntry e in r.Entries){if(e.Last)last=e;if(longest==null||e.Time>longest.Time)longest=e;if(top==null||Math.Max(e.Trap,e.Top)>Math.Max(top.Trap,top.Top))top=e;
    if(e.UnitsLost>0&&(downs==null||e.UnitsLost>downs.UnitsLost))downs=e;if(e.Cash>0&&(paid==null||e.Cash>paid.Cash))paid=e;}
   if(last!=null)r.Awards.Add("Last one running: "+last.Name+" ("+last.Status+")");
   if(longest!=null&&r.Entries.Count>1)r.Awards.Add("Longest run: "+longest.Name+" ("+RunRules.Mins(longest.Time)+")");
   if(top!=null&&Math.Max(top.Trap,top.Top)>0f)r.Awards.Add("Top Speed: "+top.Name+" ("+(Math.Max(top.Trap,top.Top)*3.6f).ToString("0")+" km/h)");
   if(downs!=null)r.Awards.Add("Unit breaker: "+downs.Name+" put "+downs.UnitsLost+(downs.UnitsLost==1?" police car":" police cars")+" out of the chase");
   if(paid!=null)r.Awards.Add("Biggest payday: "+paid.Name+" ("+RaceNews.Money(paid.Cash*100)+", +"+paid.Rep+" REP)");
   Profile[] before=Blacklist;Publish();for(int i=0;i<Blacklist.Length;i++){bool was=false;for(int j=0;j<before.Length&&j<=i;j++)if(before[j].Key==Blacklist[i].Key)was=true;if(!was)foreach(ResultEntry e in r.Entries)if(e.Key==Blacklist[i].Key&&e.Rep>0)RaceNews.Add(e.Car,0,NewsKind.Blacklist,i+1);}
   LastResult=r;}
  // ---- v21: the player of racer mode, one of the city's racers under a key of their own. Their REP is the career's (it goes
  // with them from city to city), written over here; races with others of the league count for both, in the season and head to
  // head. No race of the league's own (Finish): no retiring, no results window, no season race used up. Simulation thread. ----
  public const uint PlayerKey=0xC17E5001u;
  public struct Met {public uint Key;public int Place;} // Place: 0 out of the race
  public sealed class PlayerCard {public string Name="",Car="";public int Rep,Races,Wins,Podiums,Busts,Streak,Cash;public float Top,Drift,Air;}
  static Profile PlayerProfile(){Profile p;lock(drivers){if(!profiles.TryGetValue(PlayerKey,out p))profiles[PlayerKey]=p=new Profile{Key=PlayerKey};}p.Retired=false;return p;}
  internal static void Player(PlayerCard c){if(c==null)return;Profile p=PlayerProfile();p.Name=string.IsNullOrEmpty(c.Name)?"You":c.Name;p.Nick="";p.Car=c.Car??"";p.Rep=Math.Max(0,c.Rep);p.Races=c.Races;p.Wins=c.Wins;p.Podiums=c.Podiums;p.Busts=c.Busts;p.Streak=c.Streak;p.Cash=c.Cash;p.TopSpeed=c.Top;p.BestDrift=c.Drift;p.LongestAir=c.Air;Publish();}
  // A race of the player's that others of the league were in. place: the player's own (0: out).
  internal static void PlayerRan(PlayerCard c,int place,Met[] met){if(c==null)return;int was=RankOf(PlayerKey);Player(c);Profile p=PlayerProfile();if(place>0&&place<=points.Length)p.Points+=points[place-1];
   if(met!=null)foreach(Met m in met){Profile q;lock(drivers)if(!profiles.TryGetValue(m.Key,out q))continue;if(m.Key==PlayerKey)continue;q.Races++;if(m.Place>0){if(m.Place<=points.Length)q.Points+=points[m.Place-1];if(m.Place==1){q.Wins++;q.Streak++;q.Rep+=100;}else{q.Streak=0;if(m.Place<=3){q.Podiums++;q.Rep+=40;}else q.Rep+=10;}}else{q.Dnfs++;q.Streak=0;}
     if(place<=0&&m.Place<=0)continue;bool ahead=place>0&&(m.Place<=0||place<m.Place);ulong k=Pair(PlayerKey,m.Key);int[] h;if(!h2h.TryGetValue(k,out h))h2h[k]=h=new int[2];h[(PlayerKey<m.Key)==ahead?0:1]++;
     RaceNews.Add(0,0,NewsKind.Final,0f,ahead?p.Name+" beats "+q.Full+" on the streets":q.Full+" beats "+p.Name+" on the streets");}
   Publish();int now=RankOf(PlayerKey);if(now>0&&(was==0||now<was))RaceNews.Add(0,0,NewsKind.Final,0f,p.Name+" climbs to #"+now+" on the Blacklist");}
  static int RunRank(string how){return how==RunRules.Away?0:how==RunRules.Running?1:how==RunRules.Slipped||how==RunRules.LetGo||how==RunRules.NotChased?2:how==RunRules.Busted||how==RunRules.OnFoot?3:4;}
  internal static void Publish(){List<Profile> all;lock(drivers){all=new List<Profile>(profiles.Values);Hall=hall.ToArray();}all.RemoveAll(p=>p.Retired);all.Sort((a,b)=>b.Rep.CompareTo(a.Rep));Blacklist=all.GetRange(0,Math.Min(10,all.Count)).ToArray();
   Dictionary<int,CrewRow> crews=new Dictionary<int,CrewRow>();foreach(Profile p in all){if(p.Crew<=0)continue;CrewRow c;if(!crews.TryGetValue(p.Crew,out c))crews[p.Crew]=c=new CrewRow{Name=CrewName(p.Crew)};c.Members++;c.Points+=p.Points;c.Wins+=p.Wins;c.Rep+=p.Rep;}
   List<CrewRow> table=new List<CrewRow>(crews.Values);table.Sort((a,b)=>a.Points!=b.Points?b.Points.CompareTo(a.Points):b.Rep.CompareTo(a.Rep));CrewTable=table.ToArray();
   List<Feat> shown=new List<Feat>();foreach(Feat f in feats)if(f.Value>0f)shown.Add(new Feat{Title=f.Title,Name=f.Name,Car=f.Car,Unit=f.Unit,Value=f.Value,Lower=f.Lower});AllTime=shown.ToArray();
   List<Profile> season=new List<Profile>();foreach(Profile p in all)if(p.Points>0)season.Add(p);season.Sort((a,b)=>b.Points.CompareTo(a.Points));Season=season.ToArray();
   List<TrackRecord> rec=new List<TrackRecord>(records.Values);foreach(TrackRecord t in rec)t.TopView=t.Top.ToArray();Records=rec.ToArray();}
  // Hype fades (2% a minute); a crowd follows it.
  internal static void Tick(float dt){Hype=Math.Max(0f,Hype-Hype*.02f*dt/60f);}
  public static int Crowd(){return Mathf.Clamp((int)(Hype/8f),0,12);}
  internal static void Bump(float amount){Hype=Math.Min(100f,Hype+amount);}

  // ---- money: bets and fines go through the city's budget (simulation thread) ----
  static void Money(int cents){if(Mp.Guest)return; /* (the city's money is the host's) */try{EconomyManager.instance.AddResource(EconomyManager.Resource.RewardAmount,cents,ItemClass.Service.None,ItemClass.SubService.None,ItemClass.Level.None);}catch(Exception ex){Debug.LogWarning("[StreetRacing] Money: "+ex.Message);}}
  static bool Pay(int cents){if(Mp.Guest)return false;try{return EconomyManager.instance.FetchResource(EconomyManager.Resource.Construction,cents,ItemClass.Service.None,ItemClass.SubService.None,ItemClass.Level.None)==cents;}catch(Exception){return false;}}
  // The player bets on a car lined up at a meet (odds from its class and its driver's REP).
  public static float Odds(ushort car,ushort[] field){float mine=Rating(car),total=0f;foreach(ushort c in field)total+=Rating(c);float share=total>0f?mine/total:.5f;return Mathf.Clamp(.92f/Math.Max(.05f,share),1.15f,12f);}
  static float Rating(ushort car){VehicleInfo i=VehicleManager.instance.m_vehicles.m_buffer[car].Info;float cls=i!=null?Garage.ClassOf(i.name):0;Profile p=ProfileOf(car);return 1f+cls*.35f+(p!=null?Mathf.Min(1.5f,p.Rep/600f):0f);}
  internal static void Place(ushort car,int cents,float odds,int meet){if(Wager!=null||!Betting)return;if(!Pay(cents)){RaceNews.Add(car,0,NewsKind.Final,0f,"Not enough money in the city budget for that bet");return;}Wager=new Bet{Car=car,Name=NameOf(car),Amount=cents,Odds=odds,Meet=meet};}
  public static void Cancel(){Bet b=Wager;if(b==null)return;Wager=null;Money(b.Amount);}
  // A busted racer's fine (the city keeps it) and lost REP.
  public const int BustRep=80;
  internal static void Busted(ushort car,uint citizen){Profile p=Get(KeyOf(car,citizen),car);p.Busts++;p.Rep=Math.Max(0,p.Rep-BustRep);if(Fines){int fine=150000+p.Rep*200;Money(fine);FinesTaken+=fine;RaceNews.Add(car,0,NewsKind.Busted,fine);}}

  // ---- with the city ----
  internal static byte[] Pending;
  internal static byte[] Write(){using(MemoryStream s=new MemoryStream())using(BinaryWriter w=new BinaryWriter(s)){w.Write(2);w.Write(SeasonNo);w.Write(SeasonRace);w.Write(Races);w.Write(Hype);w.Write(Winnings);w.Write(FinesTaken);
    w.Write(profiles.Count);foreach(Profile p in profiles.Values){w.Write(p.Key);w.Write(p.Name);w.Write(p.Nick);w.Write(p.Car);w.Write(p.Rep);w.Write(p.Races);w.Write(p.Wins);w.Write(p.Podiums);w.Write(p.Dnfs);w.Write(p.Crashes);w.Write(p.Busts);w.Write(p.Points);w.Write(p.Titles);w.Write(p.BestDrift);w.Write(p.TopSpeed);w.Write(p.Skill);w.Write(p.Nerves);
     w.Write(p.Crew);w.Write(p.Cash);w.Write(p.Stage);w.Write(p.Achieve);w.Write(p.Streak);w.Write(p.Retired);w.Write(p.LongestAir);}
    w.Write(h2h.Count);foreach(KeyValuePair<ulong,int[]> h in h2h){w.Write(h.Key);w.Write(h.Value[0]);w.Write(h.Value[1]);}
    w.Write(records.Count);foreach(TrackRecord t in records.Values){w.Write(t.Track);w.Write(t.Route);w.Write(t.RaceHolder);w.Write(t.LapHolder);w.Write(t.Race);w.Write(t.Lap);w.Write(t.Laps);w.Write(t.TopLaps);w.Write(t.Top.Count);foreach(Board b in t.Top){w.Write(b.Name);w.Write(b.Car);w.Write(b.Time);}}
    lock(drivers){w.Write(hall.Count);foreach(Legend h in hall){w.Write(h.Name);w.Write(h.Car);w.Write(h.Crew);w.Write(h.Wins);w.Write(h.Titles);w.Write(h.Races);w.Write(h.Rep);}}
    w.Write(feats.Length);foreach(Feat f in feats){w.Write(f.Name);w.Write(f.Car);w.Write(f.Value);}
    return s.ToArray();}}
  internal static void Restore(){byte[] bytes=Pending;Pending=null;Clear();if(bytes==null){Publish();return;}
   try{using(BinaryReader r=new BinaryReader(new MemoryStream(bytes))){int ver=r.ReadInt32();if(ver<1||ver>2)throw new InvalidDataException("League version "+ver);SeasonNo=Math.Max(1,r.ReadInt32());SeasonRace=Mathf.Clamp(r.ReadInt32(),0,SeasonLength);Races=Math.Max(0,r.ReadInt32());Hype=Mathf.Clamp(r.ReadSingle(),0f,100f);Winnings=r.ReadInt32();FinesTaken=r.ReadInt32();
     int n=Math.Min(r.ReadInt32(),20000);for(int i=0;i<n;i++){Profile p=new Profile{Key=r.ReadUInt32(),Name=r.ReadString(),Nick=r.ReadString(),Car=r.ReadString(),Rep=r.ReadInt32(),Races=r.ReadInt32(),Wins=r.ReadInt32(),Podiums=r.ReadInt32(),Dnfs=r.ReadInt32(),Crashes=r.ReadInt32(),Busts=r.ReadInt32(),Points=r.ReadInt32(),Titles=r.ReadInt32(),BestDrift=r.ReadSingle(),TopSpeed=r.ReadSingle(),Skill=r.ReadSingle(),Nerves=r.ReadInt32()};
      if(ver>=2){p.Crew=r.ReadInt32();p.Cash=r.ReadInt32();p.Stage=Mathf.Clamp(r.ReadInt32(),0,3);p.Achieve=r.ReadInt32();p.Streak=r.ReadInt32();p.Retired=r.ReadBoolean();p.LongestAir=r.ReadSingle();}else p.Crew=CrewFor(p.Key);
      lock(drivers)profiles[p.Key]=p;}
     n=Math.Min(r.ReadInt32(),200000);for(int i=0;i<n;i++){ulong k=r.ReadUInt64();h2h[k]=new[]{r.ReadInt32(),r.ReadInt32()};}
     n=Math.Min(r.ReadInt32(),10000);for(int i=0;i<n;i++){TrackRecord t=new TrackRecord{Track=r.ReadInt32(),Route=r.ReadString(),RaceHolder=r.ReadString(),LapHolder=r.ReadString(),Race=r.ReadSingle(),Lap=r.ReadSingle(),Laps=r.ReadInt32()};
      if(ver>=2){t.TopLaps=r.ReadInt32();int nb=Math.Min(r.ReadInt32(),5);for(int b=0;b<nb;b++)t.Top.Add(new Board{Name=r.ReadString(),Car=r.ReadString(),Time=r.ReadSingle()});}records[t.Track]=t;}
     if(ver>=2){n=Math.Min(r.ReadInt32(),1000);for(int i=0;i<n;i++){Legend h=new Legend{Name=r.ReadString(),Car=r.ReadString(),Crew=r.ReadString(),Wins=r.ReadInt32(),Titles=r.ReadInt32(),Races=r.ReadInt32(),Rep=r.ReadInt32()};lock(drivers)hall.Add(h);}
      n=r.ReadInt32();for(int i=0;i<n;i++){string nm=r.ReadString(),car=r.ReadString();float val=r.ReadSingle();if(i<feats.Length){feats[i].Name=nm;feats[i].Car=car;feats[i].Value=val;}}}}
    Debug.Log("[StreetRacing] League: "+profiles.Count+" racers, season "+SeasonNo+" (race "+SeasonRace+"/"+SeasonLength+"), "+records.Count+" track records");}
   catch(Exception ex){Debug.LogError("[StreetRacing] League restore: "+ex);Clear();}
   Publish();}
  internal static void Clear(){lock(drivers){profiles.Clear();drivers.Clear();hall.Clear();}feats=NewFeats();CrewTable=new CrewRow[0];Hall=new Legend[0];AllTime=new Feat[0];h2h.Clear();records.Clear();Wager=null;LastResult=null;Hype=0f;SeasonRace=0;SeasonNo=1;Races=0;Winnings=0;FinesTaken=0;Blacklist=new Profile[0];Season=new Profile[0];Records=new TrackRecord[0];}
 }
 public sealed class LeagueSave:SerializableDataExtensionBase {
  public override void OnSaveData(){if(TwoCopies.Down||League.Pending!=null)return; /* (still pending: it was never put back, the city couldn't be loaded: what the save has stays) */try{serializableDataManager.SaveData("StreetRacing.League.v1",League.Write());}catch(Exception ex){Debug.LogError("[StreetRacing] League save: "+ex);}}
  public override void OnLoadData(){League.Pending=null;if(Mp.Coming)return;League.Pending=serializableDataManager.LoadData("StreetRacing.League.v1");}
 }
}
