using System;
using System.Collections.Generic;
using System.IO;
using ColossalFramework;
using ICities;
using UnityEngine;
namespace CitiesStreetRacing {
 // ---- the RaceLab Test (v12, 2026-10-31; user: "when the player has a raceway stadium, add an extra option for a 'RaceLab
 // Test' so we can tell immediately if the mod's physics and features are working for it") ----
 // A two-lap race at the venue, started now with the expansion's own calls, watched point by point: the track, the
 // event, the grid, every car on the racing engine at lights out, the cars moving under their own physics, the event
 // counting laps, the racing (passes and contact), dust on dirt (when the surface has dirt), the finish with positions,
 // and the class's own cars (when the test runs a class that has cars). Each check goes green when seen, red when it
 // isn't in time; the results go to the log too ("[RaceLab] Test").
 public sealed class TestCheck {public string What="";public int State;public string Note="";} // State: 0 waiting, 1 passed, 2 failed
 public static class RaceLabTest {
  public static volatile TestCheck[] Checks=new TestCheck[0];public static volatile bool Running;public static volatile string Title="";
  static ushort venue,ev;static float clock,lightsAt=-1f;static int baseLaps,baseBumps,basePasses,racers,cls;static bool dirtSeen;static readonly List<TestCheck> list=new List<TestCheck>();
  static TestCheck Add(string what){TestCheck c=new TestCheck{What=what};list.Add(c);return c;}
  static TestCheck track,eventOn,grid,engine,moving,laps,racing,dirt,finish,classCars;
  internal static void Clear(){Running=false;list.Clear();Checks=new TestCheck[0];Title="";}
  internal static void Start(ushort at,int surface,int carClass){list.Clear();venue=at;ev=0;clock=0f;lightsAt=-1f;racers=0;dirtSeen=false;cls=carClass;
   track=Add("The venue's track and pit garages");eventOn=Add("The Race Day event starts");grid=Add("Cars on the grid");engine=Add("Lights out: every car on the racing engine");
   moving=Add("Car physics: the cars drive under their own power");laps=Add("The event counts the laps");racing=Add("Racing: passes and contact between cars");
   dirt=surface>0?Add("Dirt: dust off the cars on the dirt stretches"):null;finish=Add("The finish: every car given a place");classCars=carClass>=0&&RaceClasses.CarsIn(carClass).Length>0?Add(RaceClasses.Name(carClass)+": the field is the class's cars"):null;
   Title="RaceLab Test at "+BuildingManager.instance.GetBuildingName(at,InstanceID.Empty);Running=true;Checks=list.ToArray();
   foreach(VenueView v in RaceWay.Venues())if(v.Building==at){Pass(track,v.Valid&&v.Garages>0,v.Valid?v.Garages+" pit garage"+(v.Garages==1?"":"s")+", "+(v.Length/1000f).ToString("0.00")+" km":"the track isn't a finished, closed race route");break;}
   if(track.State!=1){Stop("the venue can't race");return;}
   string why;if(!RaceWay.StartRace(at,2,"RaceLab Test",carClass,surface,out why)){Pass(eventOn,false,why);Stop(why);return;}
   ev=BuildingManager.instance.m_buildings.m_buffer[at].m_eventIndex;Pass(eventOn,true,"two laps, "+RaceWay.SurfaceName(surface)+(carClass>=0?", "+RaceClasses.Name(carClass):""));
   baseLaps=RaceWay.LapsCounted;baseBumps=RaceEngine.Bumps;basePasses=RaceDriver.Passes+RaceDriver.Leans+RaceDriver.Taps;Log(eventOn);}
  static void Pass(TestCheck c,bool ok,string note){if(c==null||c.State!=0)return;c.State=ok?1:2;c.Note=note;Log(c);}
  static void Log(TestCheck c){Debug.Log("[RaceLab] Test: "+(c.State==1?"PASS ":c.State==2?"FAIL ":"... ")+c.What+(c.Note.Length>0?" - "+c.Note:""));}
  static void Stop(string why){foreach(TestCheck c in list)if(c.State==0){c.State=2;if(c.Note.Length==0)c.Note="not reached ("+why+")";}Running=false;Checks=list.ToArray();Debug.Log("[RaceLab] Test over: "+why);}
  // Simulation thread, every frame.
  internal static void Tick(float dt){if(!Running)return;clock+=dt;EventManager em=EventManager.instance;
   if(ev==0||ev>=em.m_events.m_size){Stop("no event");return;}ref EventData e=ref em.m_events.m_buffer[ev];RaceEventData rd=e.m_raceEventData;if((e.m_flags&EventData.Flags.Created)==0||rd==null){Stop("the event ended");return;}
   if(rd.m_state==RaceState.Cancelled||rd.m_state==RaceState.Invalid){Stop("the event was cancelled");return;}
   int spawned=0,driven=0,fast=0,placed=0;List<ushort> mine=new List<ushort>();
   if(rd.m_racerData!=null)for(int i=0;i<rd.m_racerCount&&i<rd.m_racerData.Length;i++){RacerData r=rd.m_racerData[i];if(r==null)continue;if(r.m_finishPosition!=0)placed++;if(r.m_racerID==0)continue;spawned++;mine.Add(r.m_racerID);
    if(RaceEngine.IsVenue(r.m_racerID)){driven++;if(RaceEngine.Speed(r.m_racerID)>5f)fast++;if(Street.FxDirt[r.m_racerID])dirtSeen=true;}}
   racers=Math.Max(racers,spawned);
   if(grid.State==0){if(rd.m_state>=RaceState.LightsCountdown&&spawned>0)Pass(grid,true,spawned+" cars");else if(clock>90f)Pass(grid,false,"no cars spawned in 90 s ("+rd.m_state+")");}
   if(rd.m_state>=RaceState.EventInProgress&&lightsAt<0f)lightsAt=clock;
   if(lightsAt>=0f){float since=clock-lightsAt;
    if(engine.State==0){if(spawned>0&&driven>=spawned)Pass(engine,true,driven+" of "+spawned);else if(since>12f)Pass(engine,false,driven+" of "+spawned+" taken (racing engine "+(RaceEngine.Enabled&&RaceWay.Engine?"on":"off")+")");}
    if(moving.State==0){if(fast>=Math.Max(1,spawned*2/3))Pass(moving,true,fast+" cars past 18 km/h");else if(since>25f)Pass(moving,false,"only "+fast+" moving");}
    if(laps.State==0){if(RaceWay.LapsCounted>baseLaps)Pass(laps,true,"lap "+(RaceWay.LapsCounted-baseLaps)+" counted "+(int)since+" s after the start");else if(since>240f)Pass(laps,false,"no lap counted in 4 minutes");}
    if(racing.State==0){int b=RaceEngine.Bumps-baseBumps,p=RaceDriver.Passes+RaceDriver.Leans+RaceDriver.Taps-basePasses;if(b+p>=2)Pass(racing,true,b+" contacts, "+p+" passes and door-to-door moments");else if(since>200f)Pass(racing,b+p>0,b+" contacts, "+p+" passes");}
    if(dirt!=null&&dirt.State==0){if(dirtSeen)Pass(dirt,true,"dust seen");else if(since>120f)Pass(dirt,false,"no car on dirt in 2 minutes");}
    if(classCars!=null&&classCars.State==0&&spawned>0){string[] want=RaceClasses.CarsIn(cls);int hits=0;foreach(ushort id in mine){VehicleInfo info=VehicleManager.instance.m_vehicles.m_buffer[id].Info;if(info!=null&&Array.IndexOf(want,RaceWay.SourceName(info))>=0)hits++;}
     Pass(classCars,hits==spawned,hits+" of "+spawned+" cars from the class"+(CitiesRaceLab.RaceAssets.Waiting>0?" ("+CitiesRaceLab.RaceAssets.Waiting+" chosen cars race after a city reload)":""));}}
   if(finish.State==0){if(rd.m_state>=RaceState.AllRacersCompleted||racers>0&&placed>=racers)Pass(finish,true,placed+" placed"+(RaceWay.Dnfs>0?" (DNFs count as done)":""));else if(clock>480f)Pass(finish,false,placed+" of "+racers+" placed in 8 minutes");}
   bool open=false;foreach(TestCheck c in list)if(c.State==0)open=true;Checks=list.ToArray();if(!open){Running=false;int ok=0;foreach(TestCheck c in list)if(c.State==1)ok++;Debug.Log("[RaceLab] Test done: "+ok+" of "+list.Count+" passed.");}}
 }

 // ---- leagues (v12; user: "Custom leagues (Like a race could start at that stadium then a second race at another stadium or
 // the same stadium depending on if the player has another stadium or not) also with the custom league, you can deside
 // which cars can be used in the race") ----
 // A league: its class (the cars that may race), laps per race, surface, and its rounds - one race at a venue each, the
 // venues taken in turn (another stadium for the next round when there is one, else the same). Run, it starts round 1 at
 // its venue, waits for it to finish, scores it (25-18-15-12-10-8-6-4-2-1 to the teams and to each team's seats), then
 // the next round when that venue is free. Saved with the city.
 public sealed class RaceLeague {public string Name="";public int Class=-1,Laps=3,Surface;public readonly List<ushort> Rounds=new List<ushort>();public int Round;public bool Running,Done;
  public readonly Dictionary<string,int> Teams=new Dictionary<string,int>(),Seats=new Dictionary<string,int>();public readonly Dictionary<string,string> SeatName=new Dictionary<string,string>();public readonly List<string> Results=new List<string>();
  internal ushort Event;internal bool Scored,Loaded;internal int Fails;internal float Wait;public string Status="Not started";}
 public static class RaceLeagues {
  public static volatile List<RaceLeague> All=new List<RaceLeague>();static readonly int[] Points={25,18,15,12,10,8,6,4,2,1};
  public static RaceLeague Create(string name,int cls,int laps,int rounds,int surface){List<ushort> venues=new List<ushort>();foreach(VenueView v in RaceWay.Venues())if(v.Valid&&v.Garages>0)venues.Add(v.Building);
   RaceLeague l=new RaceLeague{Name=name.Length>0?name:"League "+(All.Count+1),Class=cls,Laps=Mathf.Clamp(laps,1,10),Surface=surface};for(int i=0;i<Mathf.Clamp(rounds,1,12)&&venues.Count>0;i++)l.Rounds.Add(venues[i%venues.Count]);
   if(l.Rounds.Count==0)l.Status="No venue can race: a Race Day venue needs a finished track and a pit garage.";List<RaceLeague> all=new List<RaceLeague>(All);all.Add(l);All=all;return l;}
  public static void Remove(RaceLeague l){List<RaceLeague> all=new List<RaceLeague>(All);all.Remove(l);All=all;}
  // Simulation thread, every frame.
  internal static void Tick(float dt){foreach(RaceLeague l in All){if(!l.Running||l.Done)continue;l.Wait+=dt;EventManager em=EventManager.instance;
    if(l.Loaded){l.Loaded=false;if(l.Event!=0&&l.Round<l.Rounds.Count){bool same=l.Event<em.m_events.m_size&&(em.m_events.m_buffer[l.Event].m_flags&EventData.Flags.Created)!=0&&em.m_events.m_buffer[l.Event].m_building==l.Rounds[l.Round];
      if(!same){if(l.Scored){l.Round++;if(l.Round>=l.Rounds.Count){l.Done=true;l.Running=false;l.Status="Done - champion: "+Leader(l.Teams);continue;}}l.Event=0;}}} // a round saved mid-race: go on with it, or start it again when its race is gone
    if(l.Round>=l.Rounds.Count){l.Done=true;l.Running=false;l.Status=l.Rounds.Count==0?"No venue could race when it was made: delete it and make it again.":"Done";continue;}
    if(l.Event==0){if(l.Wait<2f)continue;l.Wait=0f;ushort venue=l.Rounds[l.Round];string why;
     if(RaceWay.StartRace(venue,l.Laps,l.Name+" - round "+(l.Round+1),l.Class,l.Surface,out why)){l.Event=BuildingManager.instance.m_buildings.m_buffer[venue].m_eventIndex;l.Scored=false;l.Fails=0;l.Status="Round "+(l.Round+1)+" of "+l.Rounds.Count+" on at "+BuildingManager.instance.GetBuildingName(venue,InstanceID.Empty);}
     else if(!RaceWay.Busy&&++l.Fails>=15){l.Results.Add("Round "+(l.Round+1)+" skipped: "+why);l.Fails=0;l.Round++;l.Status="Round "+l.Round+" skipped (its venue can't race)";} // 30 s of a venue that can't race (demolished, no track or pit garage): the next round
     else l.Status="Round "+(l.Round+1)+" waiting: "+why;continue;}
    if(l.Event>=em.m_events.m_size){l.Event=0;continue;}ref EventData e=ref em.m_events.m_buffer[l.Event];RaceEventData rd=e.m_raceEventData;
    if(rd!=null&&!l.Scored&&(rd.m_state>=RaceState.AllRacersCompleted&&rd.m_state<RaceState.Cancelled)){Score(l,rd);l.Scored=true;}
    if((e.m_flags&EventData.Flags.Created)==0||e.IsComplete||rd!=null&&rd.m_state>=RaceState.Cancelled){if(!l.Scored&&rd!=null&&rd.m_state!=RaceState.Cancelled)Score(l,rd);
     l.Event=0;l.Round++;l.Wait=0f;if(l.Round>=l.Rounds.Count){l.Done=true;l.Running=false;l.Status="Done - champion: "+Leader(l.Teams);StreetNews.Post(StreetNews.Desk,l.Name+" is over: "+Leader(l.Teams)+" are the champions! #raceday",0);}else l.Status="Round "+(l.Round+1)+" next";}}}
  static string Leader(Dictionary<string,int> d){string best="nobody";int most=-1;foreach(KeyValuePair<string,int> k in d)if(k.Value>most){most=k.Value;best=k.Key;}return best;}
  static void Score(RaceLeague l,RaceEventData rd){if(rd.m_racerData==null)return;lock(l){Dictionary<string,int> seat=new Dictionary<string,int>();List<KeyValuePair<int,string>> order=new List<KeyValuePair<int,string>>();
   for(int i=0;i<rd.m_racerCount&&i<rd.m_racerData.Length;i++){RacerData r=rd.m_racerData[i];if(r==null)continue;string team=r.RaceTeamInfo!=null?r.RaceTeamInfo.GetLocalizedTitle():"Team";int n;seat.TryGetValue(team,out n);seat[team]=n+1;string key=team+" #"+(n+1);
    l.SeatName[key]=r.GetName()??key;int pos=r.m_finishPosition;if(pos>=1&&pos<=Points.Length){int p=Points[pos-1];int t;l.Teams.TryGetValue(team,out t);l.Teams[team]=t+p;int s;l.Seats.TryGetValue(key,out s);l.Seats[key]=s+p;}
    if(pos>=1&&pos<1000)order.Add(new KeyValuePair<int,string>(pos,(r.GetName()??key)+" ("+team+")"));}
   order.Sort((a,b)=>a.Key.CompareTo(b.Key));l.Results.Add("Round "+(l.Round+1)+": "+(order.Count>0?order[0].Value+" won"+(order.Count>1?", "+order[1].Value+" 2nd":"")+(order.Count>2?", "+order[2].Value+" 3rd":""):"no finishers"));}}
  // ---- saved with the city ----
  internal static byte[] Write(){using(MemoryStream m=new MemoryStream())using(BinaryWriter w=new BinaryWriter(m)){List<RaceLeague> all=All;w.Write(2);w.Write(all.Count);
    foreach(RaceLeague l in all){w.Write(l.Name);w.Write(l.Class);w.Write(l.Laps);w.Write(l.Surface);w.Write(l.Round);w.Write(l.Done);w.Write(l.Rounds.Count);foreach(ushort r in l.Rounds)w.Write(r);
     w.Write(l.Teams.Count);foreach(KeyValuePair<string,int> k in l.Teams){w.Write(k.Key);w.Write(k.Value);}w.Write(l.Seats.Count);foreach(KeyValuePair<string,int> k in l.Seats){w.Write(k.Key);w.Write(k.Value);string n;w.Write(l.SeatName.TryGetValue(k.Key,out n)?n:k.Key);}
     w.Write(l.Results.Count);foreach(string s in l.Results)w.Write(s);w.Write(l.Event);w.Write(l.Scored);}return m.ToArray();}}
  internal static void Read(byte[] data){List<RaceLeague> all=new List<RaceLeague>();try{using(BinaryReader r=new BinaryReader(new MemoryStream(data))){int version=r.ReadInt32();if(version!=1&&version!=2)return;int n=r.ReadInt32();
    for(int i=0;i<n&&i<64;i++){RaceLeague l=new RaceLeague{Name=r.ReadString(),Class=r.ReadInt32(),Laps=r.ReadInt32(),Surface=r.ReadInt32(),Round=r.ReadInt32(),Done=r.ReadBoolean()};int rc=r.ReadInt32();for(int k=0;k<rc;k++)l.Rounds.Add(r.ReadUInt16());
     int tc=r.ReadInt32();for(int k=0;k<tc;k++)l.Teams[r.ReadString()]=r.ReadInt32();int sc=r.ReadInt32();for(int k=0;k<sc;k++){string key=r.ReadString();l.Seats[key]=r.ReadInt32();l.SeatName[key]=r.ReadString();}
     int res=r.ReadInt32();for(int k=0;k<res;k++)l.Results.Add(r.ReadString());if(version>=2){l.Event=r.ReadUInt16();l.Scored=r.ReadBoolean();l.Loaded=true;}l.Status=l.Done?"Done":"Paused (saved): press Run to go on";all.Add(l);}}}catch(Exception ex){Debug.LogWarning("[RaceLab] Leagues: "+ex.Message);}All=all;}
 }
 public sealed class RaceDayLeagueSave:SerializableDataExtensionBase {
  const string Key="RaceLab.Leagues.v1";
  public override void OnSaveData(){if(TwoCopies.Down)return;try{serializableDataManager.SaveData(Key,RaceLeagues.Write());}catch(Exception ex){Debug.LogError("[RaceLab] Leagues save: "+ex);}}
  public override void OnLoadData(){if(Mp.Coming){RaceLeagues.All=new List<RaceLeague>();return;}try{byte[] d=serializableDataManager.LoadData(Key);RaceLeagues.All=new List<RaceLeague>();if(d!=null&&d.Length>0)RaceLeagues.Read(d);}catch(Exception ex){Debug.LogError("[RaceLab] Leagues load: "+ex);}}
 }

 // ---- the RaceWay Lab section of the panel (StreetControls.RaceWayTab) ----
 public static class RaceWayPanel {
  static int classTab=-1,leagueClass=-1,leagueLaps=3,leagueRounds=4,leagueSurface;static string leagueName="";static bool rebuild;static TestCheck[] checks=new TestCheck[0];static string last="",title="";static bool running;
  sealed class LeagueRow{internal RaceLeague L;internal string Info,Status;internal bool Done,Running;internal int Rounds;internal KeyValuePair<string,int>[] Table;internal string[] Results;}
  static List<LeagueRow> leagueRows=new List<LeagueRow>();static List<VenueView> venues=new List<VenueView>();static float nextLook;
  internal static void Install(){StreetControls.RaceWayTab=Draw;}
  static void Draw(int tab,float w){if(tab<4&&!RaceDay.Owned){Ui.Empty(Ic.Stadium,"This needs the Race Day expansion","Its venues, car classes and leagues are here once you have it. Street races, legal races and racer mode work without it.");return;}
   if(Event.current.type==EventType.Layout){
    // everything the simulation thread changes is read once per frame, at Layout, so the controls match between Layout and Repaint
    if(Time.realtimeSinceStartup>=nextLook){nextLook=Time.realtimeSinceStartup+1f;venues=RaceWay.Venues();}
    checks=RaceLabTest.Checks;title=RaceLabTest.Title;running=RaceLabTest.Running;last=RaceWay.Last??"";Rows();
    if(rebuild){rebuild=false;CitiesRaceLab.RaceAssets.Republish();}} // class cars changed: the pools again (their race-car copies are made at the next city load)
   switch(tab){case 0:Maker(w);break;case 1:Venues(w);break;case 2:Classes(w);break;case 3:Leagues(w);break;case 4:CitiesRaceLab.RaceControls.Tab();break;default:CitiesRaceLab.LabRaceVisuals.Tab();break;}}
  // ---- the RaceWay's Race maker (v13; user: a Race maker in each section "with their unique and specific options"):
  // a race at a Race Day venue - which venue, how many laps, which class of cars, the track's surface - started now, or
  // the RaceLab Test there. No police and no routes: the stadium is the course. ----
  public static int MakerLaps=3;static int makerVenue;
  static readonly string[] Surfaces={"Tarmac","Dirt","Rallycross"};
  static string About(VenueView v){return (v.Valid?"Track of "+(v.Length/1000f).ToString("0.00")+" km, "+PanelText.Many(v.Garages,"pit garage"):"The track isn't finished")+(v.Busy?". An event is on: "+v.State+(v.Racers>0?", "+PanelText.Many(v.Racers,"car"):""):". Free now")+".";}
  static bool Free(VenueView v){return v.Valid&&v.Garages>0&&!v.Busy&&!RaceLabTest.Running;}
  static void NoVenue(){Ui.Empty(Ic.Stadium,"No Race Day venue in this city","Build a race start building from the expansion, with a closed track and a pit garage, then come back.");}
  static void Maker(float w){if(venues.Count==0){NoVenue();return;}
   string[] names=new string[venues.Count];for(int i=0;i<venues.Count;i++)names[i]=venues[i].Name;makerVenue=Mathf.Clamp(makerVenue,0,venues.Count-1);
   bool two=Ui.BeginCols(w);
   Ui.BeginCard("Where",Ic.Pin);if(venues.Count>4)makerVenue=Ui.Stepper(null,makerVenue,names);else if(venues.Count>1)makerVenue=Ui.Tabs(makerVenue,names);else GUILayout.Label(names[0],Ui.Bold);VenueView v=venues[makerVenue];
   GUILayout.Label(About(v),Ui.Small);GUILayout.Label("The track is",Ui.Bold);RaceWay.Surface=Ui.Tabs(RaceWay.Surface,Surfaces);
   Ui.Hint(RaceWay.Surface==0?"As it was built.":RaceWay.Surface==1?"Dirt all the way round: the cars slide more and throw up dust.":"Every other stretch is dirt.");Ui.EndCard();
   Ui.NextCol(two);
   Ui.BeginCard("Who and how long",Ic.Car);int k=Ui.Stepper("Cars",RaceWay.ClassFor+1,ClassChoices())-1;RaceWay.ClassFor=k;
   Ui.Hint(k<0?"Any car: the open pool on the Classes page.":PanelText.Many(RaceClasses.CarsIn(k).Length,"car")+" in "+RaceClasses.Name(k)+", all on its numbers"+(RaceClasses.IsRally(k)?" and gravel tyres.":"."));
   MakerLaps=Ui.IntSlider("Laps",MakerLaps,1,10,MakerLaps.ToString(),null,3);Ui.EndCard();Ui.EndCols(two);
   GUI.enabled=Free(v);ushort at=v.Building;int s0=RaceWay.Surface,c0=RaceWay.ClassFor,laps=MakerLaps;
   if(Ui.Button(Ic.Play,"Race now at "+v.Name,Ui.Primary,42f)){SimulationManager.instance.AddAction(delegate{string why;if(!RaceWay.StartRace(at,laps,"RaceLab race",c0,s0,out why))RaceWay.Last=why;});Ui.Toast("Calling the race");}GUI.enabled=true;
   if(last.Length>0)GUILayout.Label(last,Ui.Small);Night(v);}
  // v28: a track night - the stadium's track between its events, on the racing engine, without an event (so without its costs).
  static void Night(VenueView v){Ui.BeginCard("Track night",Ic.Flag);Ui.Hint("Racers meet at the stadium between its race days. Same physics, damage and drivers as a race day, but no event: it costs the city nothing and needs no pit garage.");TrackDays.NightSurface=Ui.Tabs(TrackDays.NightSurface,Surfaces);TrackDays.NightLaps=Ui.IntSlider("Laps",TrackDays.NightLaps,1,10,TrackDays.NightLaps.ToString(),null,3);TrackDays.NightCars=Ui.IntSlider("Cars",TrackDays.NightCars,2,TrackDays.Grid,TrackDays.NightCars.ToString(),null,8);
   GUI.enabled=v.Valid&&!v.Busy;ushort at=v.Building;int s=TrackDays.NightSurface,l=TrackDays.NightLaps,n=TrackDays.NightCars,c=RaceWay.ClassFor;if(Ui.Button(Ic.Play,"Track night at "+v.Name,Ui.Primary,36f)){SimulationManager.instance.AddAction(delegate{TrackDays.Night(at,s,l,n,c,false);});Ui.Toast("Calling the racers");}GUI.enabled=true;
   RaceWay.Jumps=Ui.Switch(RaceWay.Jumps,"Earth jumps on dirt and rallycross","Mounds across the straights, up to five on a long track. Also on official race days.");if(!string.IsNullOrEmpty(TrackDays.Status))GUILayout.Label(TrackDays.Status,Ui.Small);Ui.EndCard();CitiesRaceLab.LabRaceVisuals.DayBoard();CitiesRaceLab.LabRaceVisuals.Chances();}
  static void Rows(){List<LeagueRow> rows=new List<LeagueRow>();foreach(RaceLeague lg in RaceLeagues.All){LeagueRow r=new LeagueRow{L=lg,Done=lg.Done,Running=lg.Running,Status=lg.Status,Rounds=lg.Rounds.Count,
    Info=RaceClasses.Name(lg.Class)+"  \u00b7  "+lg.Laps+" laps  \u00b7  "+RaceWay.SurfaceName(lg.Surface)+"  \u00b7  round "+Math.Min(lg.Round+1,lg.Rounds.Count)+" of "+lg.Rounds.Count};
    lock(lg){List<KeyValuePair<string,int>> t=new List<KeyValuePair<string,int>>(lg.Teams);t.Sort((a,b)=>b.Value.CompareTo(a.Value));r.Table=t.ToArray();r.Results=lg.Results.ToArray();}rows.Add(r);}leagueRows=rows;}
  // ---- venues: the test, a race now, the engine and the surface ----
  static void Venues(float w){if(venues.Count==0)NoVenue();
   for(int i=0;i<venues.Count;i++){VenueView v=venues[i];Ui.BeginCard(v.Name,Ic.Stadium);GUILayout.Label(About(v),Ui.Small);ushort at=v.Building;int s=RaceWay.Surface,c=RaceWay.ClassFor;
    GUILayout.BeginHorizontal();if(Ui.Button(Ic.Flag,"Race here",Ui.Primary,32f)){makerVenue=i;StreetControls.RequestSub=0;}
    GUI.enabled=Free(v);if(Ui.Button(Ic.Check,"Test the mod here",null,32f))SimulationManager.instance.AddAction(delegate{RaceLabTest.Start(at,s,c);});Ui.Tip("A two-lap race that checks each part of the mod as it goes: the track, the grid, the cars, the laps, the finish.");GUI.enabled=true;GUILayout.EndHorizontal();Ui.EndCard();}
   if(checks.Length>0){Ui.BeginCard(title,Ic.Check,running?"running":null);
    foreach(TestCheck c in checks){GUILayout.BeginHorizontal();Ui.Pill(c.State==1?"PASS":c.State==2?"FAIL":"...",c.State==1?Ui.Good:c.State==2?Ui.Bad:Ui.Quiet);GUILayout.BeginVertical();GUILayout.Label(c.What,Ui.Body);GUILayout.Label(c.Note,Ui.Small);GUILayout.EndVertical();GUILayout.EndHorizontal();}Ui.EndCard();}
   Ui.BeginCard("Every Race Day race",Ic.Wheel);
   RaceWay.Engine=Ui.Switch(RaceWay.Engine,"Race Day cars on the racing engine","From the start every car has the same physics and drivers as the street racers, while the event counts the laps and the places. Off: the expansion drives them.");
   if(last.Length>0)GUILayout.Label(last,Ui.Small);Ui.EndCard();
   if(Ui.Fold("Counters",Ic.Chart))GUILayout.Label("Cars on the engine: "+RaceWay.Taken+".  Laps counted: "+RaceWay.LapsCounted+".  Finishes: "+RaceWay.Finishes+".  Cars that gave up: "+RaceWay.Dnfs+".",Ui.Small);}
  // ---- classes (v14: the player's own - any number, named, with their own numbers and cars; the car browser adds cars) ----
  static string[] ClassChoices(){CarClass[] a=RaceClasses.All;string[] n=new string[a.Length+1];n[0]="Any car";for(int i=0;i<a.Length;i++)n[i+1]=a[i].Name;return n;}
  static string renameBox="",newClassBox="";static int renaming=-2;
  static float Kmh(float top){return top/CarSetup.StepSecondsRef*3.6f*CarSetup.TopScale;}
  static float FromKmh(float kmh){return kmh*CarSetup.StepSecondsRef/3.6f/Math.Max(.01f,CarSetup.TopScale);}
  static void Classes(float w){CarClass[] all=RaceClasses.All;
   Ui.Hint("A class is a group of cars that race each other on the same numbers. Make as many as you like and fill them with any car, Workshop cars too.");
   string[] names=new string[all.Length+1];names[0]="Any car";for(int i=0;i<all.Length;i++)names[i+1]=all[i].Name+" ("+all[i].Cars.Count+")";
   classTab=Ui.Grid(Mathf.Clamp(classTab+1,0,all.Length),names,Math.Max(2,(int)(w/Ui.Px(130))))-1;
   GUILayout.BeginHorizontal();newClassBox=Ui.Field(newClassBox,"A name for a new class",28,GUILayout.Width(Ui.Px(230)));
   GUI.enabled=all.Length<RaceClasses.Most;if(Ui.Button(Ic.Plus,"Make a class",null,32f,true)){int made=RaceClasses.Create(newClassBox,classTab);if(made>=0){classTab=made;Ui.Toast("Class made: "+RaceClasses.Name(made));}newClassBox="";}GUI.enabled=true;GUILayout.EndHorizontal();
   if(classTab<0){Ui.Section("Races for any car",Ic.Car);Ui.Hint("Races with no class pick from these cars, the likelier ones more often, as Race Day cars in their team colours. With none chosen, the expansion's own race cars drive. A race for a class uses only that class's cars.");CitiesRaceLab.Assets.Draw();}
   else One(w,all[classTab],classTab);
   if(Ui.Fold("Start again",Ic.Refresh)){Ui.Hint("The classes S, A, B, C and Rally with their first numbers. Their cars stay in them; your other classes go.");if(Ui.Sure("Back to S, A, B, C and Rally","Replace your classes?",null,30f,Ic.Refresh)){RaceClasses.Reset();classTab=-1;rebuild=true;}}}
  static void One(float w,CarClass k,int me){bool two=Ui.BeginCols(w);
   Ui.BeginCard(k.Name,Ic.Trophy,PanelText.Many(k.Cars.Count,"car"));
   if(renaming==me){GUILayout.BeginHorizontal();renameBox=Ui.Field(renameBox,"Its name",28);if(Ui.Button(Ic.Check,"Save",Ui.Primary,30f,true)){RaceClasses.Rename(me,renameBox);renaming=-2;}if(Ui.IconButton(Ic.Close,"Keep the old name"))renaming=-2;GUILayout.EndHorizontal();}
   else{GUILayout.BeginHorizontal();if(Ui.Button(Ic.Pencil,"Rename",Ui.Ghost,30f)){renaming=me;renameBox=k.Name;}if(Ui.Button(Ic.Plus,"Copy",Ui.Ghost,30f)){int made=RaceClasses.Create(k.Name+" copy",me);if(made>=0)classTab=made;}
    if(Ui.Sure("Delete","Delete "+PanelText.Cut(k.Name,12)+"?",null,30f,Ic.Trash)){RaceClasses.Delete(me);classTab=-1;renaming=-2;rebuild=true;}GUILayout.EndHorizontal();}
   float lo=Kmh(k.TopMin),hi=Kmh(k.TopMax);
   float nlo=Ui.Slider("Slowest top speed",lo,80f,320f,lo.ToString("0")+" km/h"),nhi=Ui.Slider("Fastest top speed",hi,80f,320f,hi.ToString("0")+" km/h");
   float acc=Ui.Slider("Acceleration",k.Accel,.2f,1f,(k.Accel*100f).ToString("0")+"%"),hand=Ui.Slider("Handling",k.Handling,.3f,.98f,(k.Handling*100f).ToString("0")+"%"),agg=Ui.Slider("Aggression",k.Aggression,0f,1f,(k.Aggression*100f).ToString("0")+"%","How hard its drivers fight for a place.");
   bool rally=Ui.Switch(k.Rally,"Gravel tyres (rally)","Dirt costs these cars less grip, and the suspension is softer.");
   if(classTab==me&&(Math.Abs(nlo-lo)>.5f||Math.Abs(nhi-hi)>.5f||acc!=k.Accel||hand!=k.Handling||agg!=k.Aggression||rally!=k.Rally))RaceClasses.Edit(me,FromKmh(nlo),FromKmh(nhi),acc,hand,agg,rally);
   Ui.Hint("Each car gets a top speed somewhere between the two, and its other numbers within 12% of these: no two are alike.");Ui.EndCard();
   Ui.NextCol(two);
   Ui.BeginCard("Its cars",Ic.Car);if(Ui.Button(Ic.Search,"Choose its cars",Ui.Primary,36f))GarageWindow.OpenForClass(me);
   string[] cars=RaceClasses.CarsIn(me);if(cars.Length==0)Ui.Hint("None yet: races for this class use the expansion's own race cars until you add some.");
   if(CitiesRaceLab.RaceAssets.Waiting>0)Ui.Hint("Cars marked \"after a reload\" race once the city is loaded again: their race-car copies are made while it loads.");
   float h=Ui.Px(44);foreach(string m in cars){Rect r=GUILayoutUtility.GetRect(1f,h,GUILayout.ExpandWidth(true));VehicleInfo v=PrefabCollection<VehicleInfo>.FindLoaded(m);if(Event.current.type==EventType.Repaint){if(v!=null)GarageWindow.Picture(new Rect(r.x+Ui.Px(2),r.y+2f,Ui.Px(68),h-4f),v);float x=r.x+Ui.Px(78);string n=CarPicker.Nice(m);bool ready=CitiesRaceLab.RaceAssets.Ready(m);Ui.Write(new Rect(x,r.y+(ready?0f:-Ui.Px(8)),r.xMax-x-h,h),n,Ui.One,Color.white);if(!ready)Ui.Write(new Rect(x,r.y+Ui.Px(23),r.xMax-x-h,Ui.Px(16)),"after a reload",Ui.Caption,Color.white);}
    float b=Ui.Px(30);if(Ui.IconButton(new Rect(r.xMax-b-2f,r.y+(h-b)*.5f,b,b),Ic.Close,"Take it out of the class")){RaceClasses.Put(m,-1);rebuild=true;}}
   Ui.EndCard();Ui.EndCols(two);}
  internal static void ClassCarsChanged(){rebuild=true;}
  // ---- leagues ----
  static RaceLeague renamingLeague;static string leagueRename="";
  static void Leagues(float w){int usable=0;foreach(VenueView v in venues)if(v.Valid&&v.Garages>0)usable++;
   if(leagueRows.Count==0)Ui.Empty(Ic.Trophy,"No leagues yet","A league is a season of races: one class of cars, a number of rounds at your venues in turn, points to the teams.");
   foreach(LeagueRow row in leagueRows){RaceLeague it=row.L;Ui.BeginCard(it.Name,Ic.Trophy,row.Done?"done":row.Running?"running":null);GUILayout.Label(row.Info,Ui.Small);GUILayout.Label(row.Status,Ui.Muted);
    GUILayout.BeginHorizontal();if(!row.Done&&row.Rounds>0&&Ui.Button(row.Running?Ic.Stop:Ic.Play,row.Running?"Pause":"Run it",row.Running?null:Ui.Primary,32f))SimulationManager.instance.AddAction(delegate{it.Running=!it.Running;it.Wait=0f;});
    if(renamingLeague==it){leagueRename=Ui.Field(leagueRename,"Its name",32,GUILayout.Width(Ui.Px(180)));if(Ui.Button(Ic.Check,"Save",Ui.Primary,32f,true)){string nn=leagueRename.Trim();if(nn.Length>0)it.Name=nn;renamingLeague=null;}}
    else if(Ui.Button(Ic.Pencil,"Rename",Ui.Ghost,32f)){renamingLeague=it;leagueRename=it.Name;}
    if(Ui.Sure("Delete","Delete "+PanelText.Cut(it.Name,14)+"?",null,32f,Ic.Trash))SimulationManager.instance.AddAction(delegate{RaceLeagues.Remove(it);});GUILayout.EndHorizontal();
    KeyValuePair<string,int>[] teams=row.Table;
    for(int i=0;i<teams.Length&&i<8;i++){GUILayout.BeginHorizontal();Ui.Place(i+1);GUILayout.Label(teams[i].Key,Ui.Bold);GUILayout.FlexibleSpace();GUILayout.Label(teams[i].Value+" pts",Ui.Body,GUILayout.ExpandWidth(false));GUILayout.EndHorizontal();}
    foreach(string res in row.Results)GUILayout.Label(res,Ui.Small);Ui.EndCard();}
   if(!Ui.Fold("New league",Ic.Plus,leagueRows.Count==0))return;Ui.BeginCard();
   leagueName=Ui.Field(leagueName,"Its name",32);
   leagueClass=Ui.Stepper("Cars",Mathf.Clamp(leagueClass,-1,RaceClasses.Count-1)+1,ClassChoices())-1;
   leagueRounds=Ui.IntSlider("Rounds",leagueRounds,1,12,leagueRounds.ToString(),usable==0?null:usable==1?"You have one venue that can race: every round is held there.":"They go round your "+usable+" venues in turn.",4);leagueLaps=Ui.IntSlider("Laps in a race",leagueLaps,1,10,leagueLaps.ToString(),null,3);
   GUILayout.Label("The tracks are",Ui.Bold);leagueSurface=Ui.Tabs(leagueSurface,Surfaces);
   if(usable==0)Ui.Hint("No venue can race yet: one needs a finished track and a pit garage.");
   GUI.enabled=usable>0;if(Ui.Button(Ic.Check,"Make the league",Ui.Primary,38f)){string n=leagueName.Trim().Length>0?leagueName.Trim():(leagueClass<0?"Open":RaceClasses.Name(leagueClass))+" league";int c=leagueClass,l=leagueLaps,r=leagueRounds,s=leagueSurface;SimulationManager.instance.AddAction(delegate{RaceLeagues.Create(n,c,l,r,s);});leagueName="";Ui.Toast("League made: "+n);}GUI.enabled=true;Ui.EndCard();}
 }
}
