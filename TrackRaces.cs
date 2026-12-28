using System;
using System.Collections.Generic;
using UnityEngine;
namespace CitiesStreetRacing {
 // Races on player-made routes (RaceTracks.cs): racers drive from checkpoint to checkpoint (lap after lap on a
 // circuit), places are kept live for the standings labels, the race ends when everyone finishes or 45 s after the
 // winner.
 public struct Standing {public ushort Car;public int Place,Lap,Laps,MeetId,Next;public bool Finished;public float Gap,LastLap,BestLap;} // Gap: seconds behind the car ahead (-1 unknown)
 public struct MapDot {public Vector2 At;public int Place;public ushort Car;}
 public static partial class Street {
  public static volatile Standing[] Standings=new Standing[0];
  // The minimap: one race's course (first lap, from above) and its cars.
  public static volatile Vector2[] MapLine=new Vector2[0];public static volatile MapDot[] MapDots=new MapDot[0];static RaceCourse mapped;
  public const float TrackRaceLimit=900f,AfterWinner=45f;
  // A meet heat on a route: seq is the full checkpoint order (laps unrolled).
  // course: the race's shared course (RaceCourse.cs); the racing engine drives every racer along it. Without one (or with
  // the engine off) each racer follows its own game path from checkpoint to checkpoint.
  public const float OutrunGap=250f,TimeAttackGap=6f;
  internal static bool BeginTrackRace(List<ushort> cars,List<Vector3> seq,int meetId,int laps,string name,bool police=true,int trackId=0,RaceCourse course=null,HeatFormat format=HeatFormat.Race,bool rolling=false){
   if(seq==null||seq.Count==0)return false;format=JokerRules.Begin(RaceEngine.Enabled?course:null,format);if(format==HeatFormat.Handicap)Handicap.Shuffle(cars); /* (v22: RaceKinds) */Sprint s=new Sprint{Format=format,StartTime=RaceEngine.Now,TrackId=trackId,Goal=seq[seq.Count-1],Start=clock,Meet=true,Track=true,Seq=seq,MeetId=meetId,Laps=Math.Max(1,laps),Name=name,NoPolice=!police,Course=course!=null&&course.Ready&&RaceEngine.Enabled?course:null};
   foreach(ushort id in cars){ref Vehicle v=ref VehicleManager.instance.m_vehicles.m_buffer[id];if(v.Info==null)continue;uint c=v.Info.m_vehicleAI.GetOwnerID(id,ref v).Citizen;if(!Live(id,v.m_infoIndex,c))continue;
    if(s.Course==null&&!Route(id,seq[0]))continue;
    Racer r=new Racer{Car=id,Prefab=v.m_infoIndex,Citizen=c,Last=v.GetLastFramePosition()};s.Cars.Add(r);Join(r);if(format==HeatFormat.Handicap)Handicap.Deal(id);Stats[id].Goal=seq[0];
    if(s.Course!=null&&!RaceEngine.Begin(id,s.Course)&&!Route(id,seq[0])){s.Cars.Remove(r);Leave(r);}}
   if(s.Cars.Count<2){foreach(Racer r in s.Cars)Leave(r);return false;}
   if(s.Course!=null&&StreetBook.Fits(format))foreach(Racer r in s.Cars)RaceEngine.StreetSetup(r.Car,r.Name); // v24
   s.StartCount=s.Cars.Count;foreach(Racer r in s.Cars)r.LapStart=clock;
   // v7 formats: two teams, a rolling start behind the pace, a drift battle, a time attack (one at a time)
   if(format==HeatFormat.Team)Teams(s);
   if(rolling&&format!=HeatFormat.Handicap&&s.Course!=null&&s.Course.Closed){float until=Math.Min(400f,s.Course.LapLength*.5f);foreach(Racer r in s.Cars)RaceEngine.Rolling(r.Car,until);s.Rolling=true;RaceNews.Add(0,0,NewsKind.Final,0f,"Rolling start: \""+name+"\" follows the pace for "+(int)until+" m");}
   if(format==HeatFormat.Drift)foreach(Racer r in s.Cars)RaceEngine.DriftBattle(r.Car);
   if(format==HeatFormat.TimeAttack)for(int i=0;i<s.Cars.Count;i++){s.Cars[i].Offset=i*TimeAttackGap;RaceEngine.Stagger(s.Cars[i].Car,s.Cars[i].Offset);}
   if(format==HeatFormat.Handicap&&s.Course!=null)RaceEngine.HandicapStart(cars);
   if(format==HeatFormat.Challenge&&s.Cars.Count==2){Racer a=s.Cars[0],b=s.Cars[1];int ra=League.RankOf(a.Key),rb=League.RankOf(b.Key);if(rb>0&&(ra==0||rb<ra)){Racer t=a;a=b;b=t;}RaceNews.Add(b.Car,a.Car,NewsKind.Final,0f,b.Name+" calls out "+a.Name+" for the #"+Math.Max(1,League.RankOf(a.Key))+" spot on the Blacklist!");}
   // now and then one of the racers at a meet is an undercover cop: everyone is busted at the finish
   if(police&&meetId!=0&&Undercover&&format!=HeatFormat.Stoplight&&SimulationManager.instance.m_randomizer.Int32(100u)<6){Racer u=s.Cars[SimulationManager.instance.m_randomizer.Int32((uint)s.Cars.Count)];if(!IsGenerated(u.Car))s.Undercover=u.Car;}
   // rivals on the grid race each other harder; a duel is a grudge match
   for(int i=0;i<s.Cars.Count;i++)for(int j=i+1;j<s.Cars.Count;j++)if(League.RivalKeys(s.Cars[i].Key,s.Cars[j].Key)){RaceEngine.Rivals(s.Cars[i].Car,s.Cars[j].Car);RaceNews.Add(s.Cars[i].Car,s.Cars[j].Car,NewsKind.Rivals);}
   if((format==HeatFormat.Duel||format==HeatFormat.PinkSlip)&&s.Cars.Count==2)RaceNews.Add(s.Cars[0].Car,s.Cars[1].Car,NewsKind.Duel);
   int roll=SimulationManager.instance.m_randomizer.Int32(100u);s.ReportAt=police&&RaceRules.Reported(roll,CallChance(s))?clock+RaceRules.ReportDelay(SimulationManager.instance.m_randomizer.Int32(100u))+10:float.PositiveInfinity;
   // the Race maker's police test: on their tail from the flare (v10)
   {int ch,cu;if(police&&Meetups.ChaseFromStart(meetId,out ch,out cu)){s.ReportAt=clock+2.5f;s.ChaseHeat=ch;s.ChaseUnits=cu;}}
   races.Add(s);Count=races.Count;PublishRacers();
   StreetNews.Post(StreetNews.Witness,"The flare dropped! "+s.Cars.Count+" cars launched on \""+name+"\" "+StreetNews.Place(s.Cars[0].Car)+(s.Laps>1&&seq.Count>1?", "+s.Laps+" laps":"")+". #racemeet",s.Cars[0].Car);
   return true;}

  // Every 0.5 s for a route race: checkpoints reached, finishers, end. True when the race ended.
  static bool TrackStep(Sprint r){
   foreach(Racer c in r.Cars){if(c.Place>0)continue;Vector3 p=VehicleManager.instance.m_vehicles.m_buffer[c.Car].GetLastFramePosition();
    float along=r.Course!=null?RaceEngine.Progress(c.Car):-1f; // on the course: checkpoints by distance along it
    if(along>=0f){float[] cp=r.Course.Checkpoints;bool passed=false;while(c.Next<r.Seq.Count&&c.Next<cp.Length&&cp[c.Next]<=along){c.Next++;passed=true;}
     if(!passed)continue;Laps(r,c);if(c.Next>=r.Seq.Count)CrossLine(r,c,p);else{RacerStats st=Stats[c.Car];if(st!=null)st.Goal=r.Seq[c.Next];}continue;}
    Vector3 to=r.Seq[c.Next]-p;to.y=0;
    if(to.sqrMagnitude<TrackRules.CheckpointReach*TrackRules.CheckpointReach){c.Next++;
     Laps(r,c);if(c.Next>=r.Seq.Count)CrossLine(r,c,p);
     else{RacerStats st=Stats[c.Car];if(st!=null){st.Goal=r.Seq[c.Next];st.Detouring=false;}if(!RaceEngine.Drives(c.Car))Route(c.Car,r.Seq[c.Next]);}}} // the engine already has its route
   Eliminate(r);
   // an outrun: whoever gets 250 m clear wins (or the first to the finish)
   if(r.Format==HeatFormat.Outrun&&r.Finishers==0&&r.Cars.Count==2){Racer x=r.Cars[0],y=r.Cars[1];float a=RaceEngine.Progress(x.Car),b=RaceEngine.Progress(y.Car);
    if(a>=0f&&b>=0f&&Math.Abs(a-b)>=OutrunGap){Racer lead=a>b?x:y,trail=a>b?y:x;RaceNews.Add(lead.Car,trail.Car,NewsKind.Outrun);
     CrossLine(r,lead,VehicleManager.instance.m_vehicles.m_buffer[lead.Car].GetLastFramePosition());CrossLine(r,trail,VehicleManager.instance.m_vehicles.m_buffer[trail.Car].GetLastFramePosition());}}
   // a road blocked solid (a pile-up, emergency crews): nobody still racing gets anywhere for a minute - abandoned
   float most=0f;foreach(Racer c in r.Cars)if(c.Place==0)most=Math.Max(most,RaceEngine.Progress(c.Car)+c.Next*1000f);
   if(most>r.Furthest+5f){r.Furthest=most;r.MovedAt=clock;}else if(r.MovedAt>0f&&clock-r.MovedAt>60f){Debug.Log("[StreetRacing] Race \""+r.Name+"\" abandoned: the road is blocked");RaceNews.Add(0,0,NewsKind.Final,0f,"\""+r.Name+"\" is abandoned - the road is blocked");End(r);return true;}
   if(r.MovedAt<=0f)r.MovedAt=clock;
   Racer you=Player(r);if(you!=null&&you.Place==0&&RaceEngine.Health(you.Car)<=0f)you=null; /* (v22, RaceDecide.cs: the race waits for a player who still drives, and ends when the player who is in won't wait) */
   bool allDone=true;foreach(Racer c in r.Cars)if(c.Place==0){allDone=false;break;}
   if(!allDone&&Decided(r,you)){End(r);return true;}
   if(allDone||you==null&&r.WinnerAt>0&&clock-r.WinnerAt>AfterWinner+(r.Format==HeatFormat.TimeAttack?r.StartCount*TimeAttackGap:0f)||clock-r.Start>TrackRaceLimit){End(r);return true;}
   return false;}

  // Across the line: a place; an engine-driven car rolls on, pulls over and goes back to the game's AI once pulled up
  // (v9: handed back at the line it stopped just past it and blocked the racers behind).
  static void CrossLine(Sprint r,Racer c,Vector3 p){c.Place=++r.Finishers;if(r.Course!=null&&!r.Course.Legal&&StreetBook.Fits(r.Format)&&RaceEngine.IsPlayer(c.Car))StreetBook.Result(c.Place,r.StartCount); // v24
   // the time: when the engine saw it cross (exact), else now
   double mark=r.Course!=null?RaceEngine.Mark(c.Car,r.Course.Checkpoints.Length-1):-1;c.Time=mark>=0?(float)(mark-r.StartTime):clock-r.Start;c.Time=Math.Max(.1f,c.Time-c.Offset);if(r.Format==HeatFormat.Joker)c.Time+=RaceEngine.JokerFine(c.Car);Capture(c);
   if(c.Place==1){r.WinnerTime=c.Time;r.WinnerCar=c.Car;if(Ranked(r))RaceNews.Add(c.Car,0,NewsKind.Win,0f,"\""+r.Name+"\"");League.Bump(1f);}
   else if(c.Place==2&&Ranked(r)&&r.WinnerTime>0f&&c.Time-r.WinnerTime<.1f){RaceNews.Add(r.WinnerCar,c.Car,NewsKind.PhotoFinish,Math.Max(.001f,c.Time-r.WinnerTime));League.Bump(5f);}
   if(r.Format==HeatFormat.Drag)RaceNews.Add(c.Car,0,NewsKind.Drag,c.Time,(RaceEngine.Speed(c.Car)*3.6f).ToString("0")+" km/h");
   // pink slips: the loser pulls up and its car is towed off to the winner
   if(r.Format==HeatFormat.PinkSlip&&c.Place==2&&RaceEngine.Drives(c.Car)){RaceNews.Add(r.WinnerCar,c.Car,NewsKind.PinkSlip);if(!IsGenerated(c.Car)){RaceEngine.Finish(c.Car);towing.Add(new KeyValuePair<ushort,float>(c.Car,clock+6f));return;}}
   // the winner: donuts on the run-off
   if(c.Place==1&&RaceEngine.Drives(c.Car)&&!RaceEngine.IsPlayer(c.Car)){RaceEngine.Celebrate(c.Car,5f);if(!IsGenerated(c.Car)){celebrating.Add(new KeyValuePair<ushort,float>(c.Car,clock+20f));}}
   // the undercover cop crosses the line... and every racer is under arrest
   if(c.Place==1&&r.Undercover!=0&&!r.Chased){RaceNews.Add(r.Undercover,0,NewsKind.Undercover);StreetNews.Post(StreetNews.Police,"An undercover officer just finished a street race "+StreetNews.Place(r.Undercover)+". Every racer is under arrest! #pursuit",r.Undercover);Pursue(r,false);}
   if(c.Place==1){r.WinnerAt=clock;Status="Street race \""+r.Name+"\" won by car "+c.Car+".";StreetNews.Post(StreetNews.Witness,"\""+r.Name+"\" just ended "+StreetNews.Place(c.Car)+(r.Chased?". The cops are right behind them! #pursuit":". The winner didn't even slow down. #streetracing"),c.Car);}
   RacerStats st=Stats[c.Car];if(st!=null)st.Goal=p;
   if(IsGenerated(c.Car)){if(c.Place!=1||RaceEngine.IsPlayer(c.Car))RaceEngine.Finish(c.Car);return;} // a generated racer pulls up after the line and waits for the end
   if(c.Place==1&&RaceEngine.Drives(c.Car))return; // celebrating: released after its donuts (Towing)
   if(st!=null)st.Top=Math.Min(st.Top,6f);if(RaceEngine.Drives(c.Car)){RaceEngine.Finish(c.Car);celebrating.Add(new KeyValuePair<ushort,float>(c.Car,clock+12f));}}
  // The minimap: the race the camera follows (or the first with a course).
  static void Map(){Sprint pick=null;ushort f=followed;foreach(Sprint r in races){if(r.Course==null||r.Seq==null||r.Seq.Count==0)continue; /* (one with places: a chase run has a course but no places, so no dots) */if(pick==null)pick=r;foreach(Racer c in r.Cars)if(c.Car==f)pick=r;}
   if(pick==null){if(mapped!=null){mapped=null;MapLine=new Vector2[0];MapDots=new MapDot[0];}return;}
   RaceCourse k=pick.Course;if(k!=mapped){mapped=k;int end=k.Closed?k.LapPoints:k.Count,step=Math.Max(1,end/180);List<Vector2> pts=new List<Vector2>();for(int i=0;i<end;i+=step)pts.Add(new Vector2(k.C[i].x,k.C[i].z));MapLine=pts.ToArray();}
   List<MapDot> dots=new List<MapDot>();foreach(Standing st in Standings)foreach(Racer c in pick.Cars)if(c.Car==st.Car){Vector3 p=VehicleManager.instance.m_vehicles.m_buffer[c.Car].GetLastFramePosition();dots.Add(new MapDot{At=new Vector2(p.x,p.z),Place=st.Place,Car=c.Car});}
   MapDots=dots.ToArray();}
  internal static volatile ushort followed; // the car the camera follows (set by the panel, Unity thread)
  // Laps completed (circuits): each lap's time from the engine's checkpoint times (exact), the best, the race's fastest.
  static void Laps(Sprint r,Racer c){if(r.Laps<2)return;int per=Math.Max(1,r.Seq.Count/r.Laps),laps=Math.Min(r.Laps,c.Next/per);
   while(c.LapsDone<laps){int lap=++c.LapsDone;double end=r.Course!=null?RaceEngine.Mark(c.Car,lap*per-1):-1,start=lap==1?r.StartTime:r.Course!=null?RaceEngine.Mark(c.Car,(lap-1)*per-1):-1;
    float t=end>=0&&start>=0?(float)(end-start):clock-c.LapStart;c.LapStart=clock;c.LapTimes.Add(t>1f?t:0f);c.LapPlaces.Add(c.LivePlace);if(t<=1f)continue;c.LastLap=t;if(c.BestLap<=0f||t<c.BestLap)c.BestLap=t;
    if(r.BestLap<=0f||t<r.BestLap){bool news=r.BestLap>0f;r.BestLap=t;if(news)RaceNews.Add(c.Car,0,NewsKind.FastestLap,t);}}}
  // Elimination: as the leader completes each lap (but the last), the car in last place is out.
  static void Eliminate(Sprint r){if(r.Format!=HeatFormat.Elimination||r.Laps<2)return;int per=Math.Max(1,r.Seq.Count/r.Laps),lead=0,running=0;
   foreach(Racer c in r.Cars)if(c.Place==0){running++;lead=Math.Max(lead,c.Next/per);}
   while(r.Eliminated<lead&&r.Eliminated<r.Laps-1&&running>2){Racer last=null;float least=float.MaxValue;foreach(Racer c in r.Cars){if(c.Place!=0)continue;float along=RaceEngine.Progress(c.Car);if(along<0f)along=c.Next*100f;if(along<least){least=along;last=c;}}
    if(last==null)break;last.Eliminated=true;last.Place=r.StartCount-r.Eliminated;r.Eliminated++;running--;last.Status="eliminated";Capture(last);RaceNews.Add(last.Car,0,NewsKind.Eliminated);
    if(IsGenerated(last.Car))RaceEngine.Finish(last.Car);else if(RaceEngine.Drives(last.Car)){RaceEngine.Finish(last.Car);celebrating.Add(new KeyValuePair<ushort,float>(last.Car,clock+12f));}}}
  // The race's numbers off the engine while it still drives the car.
  static void Capture(Racer c){float top,trap,drift,hit;bool jump,punc;if(!RaceEngine.Numbers(c.Car,out top,out trap,out drift,out hit,out jump,out punc))return;c.Top=Math.Max(c.Top,top);c.Trap=Math.Max(c.Trap,trap);c.Drift=Math.Max(c.Drift,drift);c.Hit=Math.Max(c.Hit,hit);c.Jump|=jump;c.Punctured|=punc;
   c.Air=Math.Max(c.Air,RaceEngine.Air(c.Car));c.Hp=RaceEngine.Health(c.Car);c.Persona=RaceEngine.PersonaOf(c.Car);int pi=RaceEngine.Index(c.Car);if(pi>0)c.PI=pi;}
  // Winners done with their donuts go back to their trip; pink-slip losers, stopped, are towed away.
  static readonly List<KeyValuePair<ushort,float>> celebrating=new List<KeyValuePair<ushort,float>>(),towing=new List<KeyValuePair<ushort,float>>();
  static void Towing(){
   for(int i=celebrating.Count-1;i>=0;i--){if(clock<celebrating[i].Value&&!RaceEngine.Settled(celebrating[i].Key))continue;ushort car=celebrating[i].Key;celebrating.RemoveAt(i);if(RaceEngine.Drives(car)&&!IsGenerated(car)){RaceEngine.Release(car);ResumeJourney(car);}}
   for(int i=towing.Count-1;i>=0;i--){if(clock<towing[i].Value)continue;ushort car=towing[i].Key;towing.RemoveAt(i);RaceEngine.Release(car);
    ref Vehicle v=ref VehicleManager.instance.m_vehicles.m_buffer[car];if(v.Info==null||(v.m_flags&Vehicle.Flags.Spawned)==0)continue;RoadDrama.CrashEngine.Start(car,false);if(RoadDrama.CrashEngine.Owns(car))Accidents.Report(car,false);else ResumeJourney(car);}}
  static string FormatName(HeatFormat f){switch(f){case HeatFormat.Duel:return "Duel";case HeatFormat.PinkSlip:return "Pink slips";case HeatFormat.Elimination:return "Elimination";case HeatFormat.Drag:return "Drag race";
    case HeatFormat.Outrun:return "Outrun";case HeatFormat.Team:return "Team race";case HeatFormat.Drift:return "Drift battle";case HeatFormat.TimeAttack:return "Time attack";case HeatFormat.Cannonball:return "Cannonball run";case HeatFormat.Challenge:return "Blacklist challenge";case HeatFormat.Stoplight:return "Stoplight drag";case HeatFormat.Chase:return "Police chase";case HeatFormat.Handicap:return "Handicap start";case HeatFormat.Joker:return "Joker lap";}return "Race";}
  // Formats where the finishing order isn't the result: a drift battle (drift points), a time attack (times).
  static bool Ranked(Sprint r){return r.Format!=HeatFormat.Drift&&r.Format!=HeatFormat.TimeAttack&&r.Format!=HeatFormat.Joker;}
  static void Rerank(Sprint r,List<Racer> all){
   if(r.Format==HeatFormat.Drift){List<Racer> ok=all.FindAll(c=>c.Place>0||c.Drift>0f);ok.Sort((a,b)=>b.Drift.CompareTo(a.Drift));for(int i=0;i<ok.Count;i++)ok[i].Place=i+1;if(ok.Count>0)RaceNews.Add(ok[0].Car,0,NewsKind.DriftWin,ok[0].Drift);}
   else if(r.Format==HeatFormat.TimeAttack){List<Racer> ok=all.FindAll(c=>c.Place>0&&c.Time>0f);ok.Sort((a,b)=>a.Time.CompareTo(b.Time));for(int i=0;i<ok.Count;i++)ok[i].Place=i+1;if(ok.Count>0){r.WinnerTime=ok[0].Time;RaceNews.Add(ok[0].Car,0,NewsKind.TimeAttack,ok[0].Time);}}
   else if(r.Format==HeatFormat.Joker){List<Racer> ok=all.FindAll(c=>c.Place>0&&c.Time>0f);ok.Sort((a,b)=>a.Time.CompareTo(b.Time));for(int i=0;i<ok.Count;i++)ok[i].Place=i+1;if(ok.Count>0){r.WinnerTime=ok[0].Time;RaceNews.Add(ok[0].Car,0,NewsKind.Win,0f,"\""+r.Name+"\"");}} /* (5 s for a joker forgotten) */}
  // A team race: the two crews with the most racers on the grid; without two crews of two, the grid split in two
  // alternately (red and blue paint). The rest go to whichever side is short.
  static void Teams(Sprint s){Dictionary<int,int> count=new Dictionary<int,int>();foreach(Racer r in s.Cars){Profile p=League.ProfileOf(r.Car);int c=p!=null?p.Crew:0;if(c<=0)continue;int k;count.TryGetValue(c,out k);count[c]=k+1;}
   int a=0,b=0,ca=0,cb=0;foreach(KeyValuePair<int,int> kv in count){if(kv.Value<2)continue;if(kv.Value>ca){b=a;cb=ca;a=kv.Key;ca=kv.Value;}else if(kv.Value>cb){b=kv.Key;cb=kv.Value;}}
   bool crews=a!=0&&b!=0;
   if(crews){s.Teams=new[]{League.CrewName(a),League.CrewName(b)};foreach(Racer r in s.Cars){Profile p=League.ProfileOf(r.Car);int c=p!=null?p.Crew:0;r.Team=c==a?1:c==b?2:0;}}
   else{s.Teams=new[]{"Team Red","Team Blue"};for(int i=0;i<s.Cars.Count;i++)s.Cars[i].Team=i%2+1;}
   int na=0,nb=0;foreach(Racer r in s.Cars){if(r.Team==1)na++;else if(r.Team==2)nb++;}foreach(Racer r in s.Cars)if(r.Team==0){if(na<=nb){r.Team=1;na++;}else{r.Team=2;nb++;}}
   foreach(Racer r in s.Cars){RaceEngine.Team(r.Car,r.Team);if(!crews){Paint[r.Car]=r.Team==1?new Color(.85f,.12f,.1f):new Color(.12f,.3f,.9f);PaintOn[r.Car]=true;}}
   RaceNews.Add(0,0,NewsKind.Final,0f,"Team race: "+s.Teams[0]+" vs "+s.Teams[1]);}
  // The race's results for the league and the panel: everyone who started (finishers by place, then the rest).
  static void Results(Sprint r){if(clearing||r.Cars.Count+r.Gone.Count<2)return;
   try{RaceResult res=new RaceResult{Name=r.Name,Laps=r.Laps,Track=r.TrackId,Format=FormatName(r.Format),Teams=r.Teams};List<Racer> all=new List<Racer>(r.Cars);foreach(Racer g in r.Gone)if(!all.Contains(g))all.Add(g);
    foreach(Racer c in all)Capture(c);Rerank(r,all);
    foreach(Racer c in all){ResultEntry e=new ResultEntry{Air=c.Air,Hp=c.Hp,Team=c.Team,PI=c.PI,Persona=c.Persona,LapTimes=c.LapTimes.ToArray(),LapPlaces=c.LapPlaces.ToArray(),Car=c.Car,Key=c.Key,Name=c.Name,Model=Model(c.Prefab),Place=c.Place,Start=c.StartPlace,Overtakes=c.Overtakes,Laps=c.LapsDone,Time=c.Time,BestLap=c.BestLap,Top=c.Top,Trap=c.Trap,Drift=c.Drift,Hit=c.Hit,Jump=c.Jump,
      Status=c.Eliminated?"eliminated":c.Place>0?"finished":c.Status.Length>0?c.Status:"DNF"};if(e.Jump&&e.Time>0f)e.Time+=1f;e.Gap=r.WinnerTime>0f&&e.Time>0f?e.Time-r.WinnerTime:0f;res.Entries.Add(e);}
    League.Finish(res);foreach(Racer c in all)if(c.Place==1&&r.MeetId!=0)Meetups.HeatWon(r.MeetId,c.Name);}
   catch(Exception ex){Debug.LogError("[StreetRacing] Results: "+ex);}}
  static string Model(ushort prefab){VehicleInfo i=PrefabCollection<VehicleInfo>.GetPrefab(prefab);if(i==null)return "";string n=i.name;int dot=n.IndexOf('.');if(dot>=0&&dot<n.Length-1)n=n.Substring(dot+1);return n.Replace("_Data","").Trim();}
  // Live places for the labels: finished racers in finishing order, then by checkpoints passed and distance to the next.
  static void PublishStandings(){List<Standing> list=new List<Standing>();
   foreach(Sprint r in races){if(r.Seq==null||r.Seq.Count==0)continue;List<KeyValuePair<double,Racer>> order=new List<KeyValuePair<double,Racer>>();
    foreach(Racer c in r.Cars){Vector3 p=VehicleManager.instance.m_vehicles.m_buffer[c.Car].GetLastFramePosition();
     if(r.Course!=null){float along=RaceEngine.Progress(c.Car);float[] cp=r.Course.Checkpoints;if(along<0f)along=c.Next>0&&c.Next-1<cp.Length?cp[c.Next-1]:0f;order.Add(new KeyValuePair<double,Racer>(c.Place>0?1e9-c.Place:along,c));continue;} // by distance along the course
     float toNext=c.Place>0?0f:(r.Seq[Math.Min(c.Next,r.Seq.Count-1)]-p).magnitude;order.Add(new KeyValuePair<double,Racer>(TrackRules.Progress(c.Next,toNext,c.Place),c));}
    order.Sort((a,b)=>b.Key.CompareTo(a.Key));int per=Math.Max(1,r.Seq.Count/Math.Max(1,r.Laps));
    for(int i=0;i<order.Count;i++){Racer c=order[i].Value;int place=i+1;if(c.StartPlace==0)c.StartPlace=place;
     if(c.LivePlace>0&&place<c.LivePlace&&c.Place==0&&clock-r.Start>4f){c.Overtakes+=c.LivePlace-place;Popups.Add(c.Car,"OVERTAKE  P"+place,4);if(clock-r.LastNews>2f&&(place<=3||i+1<order.Count&&League.Rivals(c.Car,order[i+1].Value.Car))){r.LastNews=clock;RaceNews.Add(c.Car,i+1<order.Count?order[i+1].Value.Car:(ushort)0,NewsKind.Overtake,place);League.Bump(.3f);}}
     float gap=-1f;if(i>0&&r.Course!=null&&c.Place==0){float me=RaceEngine.Progress(c.Car),ahead=RaceEngine.Progress(order[i-1].Value.Car);if(me>=0f&&ahead>=me)gap=(ahead-me)/Math.Max(5f,RaceEngine.Speed(c.Car));}
     c.LivePlace=place;list.Add(new Standing{Car=c.Car,Place=i+1,Lap=Math.Min(r.Laps,c.Next/per+1),Laps=r.Laps,MeetId=r.MeetId,Next=c.Next,Finished=c.Place>0,Gap=gap,LastLap=c.LastLap,BestLap=c.BestLap});}}
   Map();
   Standings=list.ToArray();}
 }
}
