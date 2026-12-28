using System;
using System.Collections.Generic;
using UnityEngine;
using Pen=CitiesStreetRacing.Hud; // (RaceShow.Hud is the switch)
namespace CitiesStreetRacing {
 // The race on screen (2026-10-30, v6), Unity thread:
 // - HUD for the car the camera follows: place, lap, speed, nitro, health, tyres, engine heat, the gaps ahead and behind.
 //   Over it, for a car of a police chase run: the chase strip (v17; DrawChase and the rest of a run on screen: ChaseRuns.cs).
 // - The countdown: 3, 2, 1, GO! over a race meet near the camera.
 // - The ticker: overtakes, dives, crashes, records, eliminations, bets (RaceNews), fading out.
 // - The results after each race (times, gaps, best laps, top speeds, drift, overtakes, awards).
 // - The TV director: follows the race by itself, cutting to whatever just happened or the closest battle.
 // v20: all of it drawn with the overlay kit (UiHud.cs), in the paint pass only, at the size of the screen; a map of the
 // course for the car on screen.
 public sealed partial class RaceShow:MonoBehaviour {
  public static volatile bool Hud=true,Ticker=true,ShowResults=true,Director,PopupsOn=true,Markers=true;
  public static volatile bool CountdownOn; // v8: the big 3-2-1-GO (off: a street start - the flares drop, they go)
  // v7: pop-ups over the cars (Popups), a red "!" over wrecks ahead of the followed car, BATTLE over the closest fights;
  // camera keys [ ] (the car ahead, behind) and \ (the TV director)
  int popSeen;readonly List<Popup> pops=new List<Popup>();
  // (the ticker's words are made once, when the news comes; how high they stand when they are first drawn at a size)
  sealed class Told {internal string Text;internal double At;internal Color Tint;internal Ic Icon;internal float K,Room,Wide,High;}
  int seen;readonly List<NewsItem> feed=new List<NewsItem>();readonly List<Told> told=new List<Told>();
  UiWindow results;RaceResult shown,dismissed,latest;Vector2 scroll;float nextCut;ushort lastCut;static int errors;
  void Update(){if(!Street.Active)return;
   // new ticker items
   int head=RaceNews.Head;if(head-seen>60)seen=head-60;while(seen<head){NewsItem n=RaceNews.Get(seen++);feed.Add(n);if(feed.Count>8)feed.RemoveAt(0);string say=RaceNews.Line(n);if(!string.IsNullOrEmpty(say)){told.Add(new Told{Text=say,At=n.At,Tint=Tint(n.Kind),Icon=Sign(n.Kind)});if(told.Count>8)told.RemoveAt(0);}}
   double now=RaceNews.Now;for(int i=feed.Count-1;i>=0;i--)if(now-feed[i].At>9.0)feed.RemoveAt(i);for(int i=told.Count-1;i>=0;i--)if(now-told[i].At>9.0)told.RemoveAt(i);
   int ph=Popups.Head;if(ph-popSeen>30)popSeen=ph-30;for(;popSeen<ph;popSeen++){pops.Add(Popups.Get(popSeen));if(pops.Count>12)pops.RemoveAt(0);}for(int i=pops.Count-1;i>=0;i--)if(now-pops[i].At>1.8)pops.RemoveAt(i);
   if(RacerMode.On)return; // v19: the player is driving - camera and keys are theirs
   Street.followed=Watched; // (which car the danger signs and the course map are for: the panel only said so while it was open)
   // camera keys (not while typing in a text field)
   if(GUIUtility.keyboardControl==0){if(Input.GetKeyDown(KeyCode.LeftBracket)){Director=false;Cycle(-1);}else if(Input.GetKeyDown(KeyCode.RightBracket)){Director=false;Cycle(1);}else if(Input.GetKeyDown(KeyCode.Backslash))Director=!Director;}
   RunCamera(); // v17: a police chase run - the camera handed on when the followed car is out of it (ChaseRuns.cs)
   if(Director)Direct(now);}
  // The camera to the car one place ahead (-1) or behind (+1) the followed one in its race; the leader when it follows none.
  static void Cycle(int dir){if(RunCycle(dir))return; /* (v17: a car of a police chase run, or no race on and a run is) */ushort car=ActionCamera.Following;Standing[] all=Street.Standings;if(all.Length==0)return;Standing me=default(Standing);bool found=false;foreach(Standing s in all)if(s.Car==car){me=s;found=true;}
   if(!found){foreach(Standing s in all)if(s.Place==1){ActionCamera.Request(s.Car,"Camera: the leader",9,true);return;}return;}
   int want=me.Place+dir;foreach(Standing s in all)if(s.MeetId==me.MeetId&&s.Place==want&&s.Car!=car){ActionCamera.Request(s.Car,"Camera: P"+want+" "+League.NameOf(s.Car),9,true);return;}}
  // ---- the TV director ----
  void Direct(double now){if(Time.realtimeSinceStartup<nextCut)return;ushort pick=0;string why="";
   // something just happened: cut to it
   for(int i=feed.Count-1;i>=0&&pick==0;i--){NewsItem n=feed[i];if(now-n.At>3.0||n.Car==0||!Racing(n.Car))continue;
    if(n.Kind==NewsKind.Overtake||n.Kind==NewsKind.Divebomb||n.Kind==NewsKind.Wreck||n.Kind==NewsKind.PhotoFinish||n.Kind==NewsKind.Puncture||n.Kind==NewsKind.Revenge||n.Kind==NewsKind.BigDrift||n.Kind==NewsKind.BigAir||n.Kind==NewsKind.Spiked||n.Kind==NewsKind.Undercover||n.Kind==NewsKind.Outrun||n.Kind==NewsKind.Bounty){pick=n.Car;why=RaceNews.Line(n);}}
   if(pick==0)pick=RunNews(now,ref why); // v17: a police chase run's own news
   // else the closest battle: the chaser of the smallest gap
   if(pick==0){Standing[] all=Street.Standings;float best=float.MaxValue;foreach(Standing a in all){if(a.Finished||a.Place<2)continue;if(a.Gap>=0f&&a.Gap<best){best=a.Gap;pick=a.Car;}}if(pick!=0)why="the closest battle";}
   if(pick==0){foreach(Standing a in Street.Standings)if(a.Place==1&&!a.Finished){pick=a.Car;why="the leader";break;}}
   if(pick==0)pick=RunPick(ref why); // v17: no race to show - the chase run
   if(pick!=0&&pick!=lastCut){ActionCamera.Request(pick,"TV director: "+why,2,true);lastCut=pick;}nextCut=Time.realtimeSinceStartup+(pick==lastCut?7f:4f);}
  static bool Racing(ushort car){foreach(ushort c in Street.PublishedRacers)if(c==car)return true;return false;}

  // The car this is all about: the one the player drives in a Race maker race, else the one the camera follows.
  static ushort Watched{get{ushort p=PlayerDrive.Car;return p!=0&&RaceEngine.IsPlayer(p)?p:ActionCamera.Following;}}
  void OnGUI(){if(!Street.Active||RacerMode.On)return;EventType e=Event.current.type;
   if(e==EventType.Repaint){Color was=GUI.color;Matrix4x4 at=GUI.matrix;try{Paint();}catch(Exception ex){GUI.color=was;GUI.matrix=at;if(errors++<5)Debug.LogError("[StreetRacing] Race on screen: "+ex);}}
   if(e==EventType.Layout)latest=League.LastResult; // (taken at the layout pass: a window that turns up between it and the paint pass has nothing laid out)
   RaceResult r=latest;if(ShowResults&&r!=null&&r!=dismissed){if(r!=shown){shown=r;scroll=Vector2.zero;}
    if(results==null){float a=Mathf.Max(.1f,Ui.Auto);results=new UiWindow(984351,"Race results",new Rect((Screen.width/a-720f)*.5f,Screen.height/a*.16f,720f,520f),0f,560f,300f);}
    results.Icon=r.Run?Ic.Siren:Ic.Trophy;results.Tint=r.Run?Ui.Info:Ui.Gold;results.Title=r.Run?"Police chase":"Race results";if(!results.Draw(Results))dismissed=shown;}}
  // (what floats over the city first, the panels over it)
  void Paint(){Camera cam=Camera.main;if(cam!=null){if(Markers)DrawMarkers(cam);if(PopupsOn)DrawPops(cam);}if(Hud){DrawHud();DrawMap();DrawChase();}if(cam!=null)Countdown(cam);if(Ticker)DrawTicker();MakerShow.Paint(Watched);}

  // ---- HUD: the followed car (the player's own has its dash: PlayerSeat) ----
  internal static Rect HudRect(ushort car){if(car!=0&&car==PlayerDrive.Car)return PlayerSeat.Dash;float k=Pen.K,w=470f*k,h=122f*k;return new Rect(Mathf.Round((Screen.width-w)*.5f),Mathf.Round(Screen.height*.824f-h),w,h);} // above the game's toolbar
  // the words on it, made four times a second
  ushort hudCar;float hudNext,hudK;int hudPlace;string hudWho="",hudTag="",hudWarn="",hudPos="",hudOf="",hudLap="",hudAhead="",hudBehind="";
  void HudWords(ushort car,float k){hudCar=car;hudK=k;hudNext=Time.unscaledTime+.25f;Standing me=default(Standing);bool found=false;int field=0;Standing[] all=Street.Standings;
   foreach(Standing s in all)if(s.Car==car){me=s;found=true;}if(found)foreach(Standing s in all)if(s.MeetId==me.MeetId)field++;
   // the car's class and index, the driver's character, crew and tuning stage; warnings (hot brakes, flat tyres)
   int pi=RaceEngine.Index(car);Profile pr=League.ProfileOf(car);string style=RaceEngine.StyleOf(car);
   hudTag=Pen.Fit((pi>0?"Class "+CarSetup.ClassLetter(pi)+" "+pi+"  \u00b7  ":"")+RaceDriver.Name(RaceEngine.PersonaOf(car))+(style.Length>0?" ("+style+")":"")+(pr!=null&&pr.Stage>0?"  \u00b7  stage "+pr.Stage:"")+(pr!=null&&pr.Crew>0?"  \u00b7  "+League.CrewName(pr.Crew):""),11.5f,272f*k);
   hudWho=Pen.Fit(League.NameOf(car),16f,272f*k);int flats=RaceEngine.FlatTyres(car);bool hot=Street.FxBrake[car]>.7f;hudWarn=(hot?"Brakes too hot":"")+(hot&&flats>0?"  \u00b7  ":"")+(flats>1?flats+" flat tyres":flats>0?"Flat tyre":"");
   hudPlace=found?me.Place:0;hudPos=hudPlace>0?TrackRules.Ordinal(hudPlace):"";hudOf=hudPlace>0&&field>0?"of "+field:"";
   hudLap=!found?"":Pen.Fit((me.Laps>1?"Lap "+Math.Min(me.Lap,me.Laps)+" of "+me.Laps:"")+(me.LastLap>0f?(me.Laps>1?"  \u00b7  ":"")+"last "+RaceNews.Clock(me.LastLap):"")+(me.BestLap>0f?"  \u00b7  best "+RaceNews.Clock(me.BestLap):""),12f,272f*k);
   hudAhead=hudBehind="";if(found)Gaps(all,me,out hudAhead,out hudBehind);}
  // The cars before and behind in its race, in words ("": none, or not known).
  public static void Gaps(Standing[] all,Standing me,out string ahead,out string behind){ahead=behind="";foreach(Standing s in all){if(s.MeetId!=me.MeetId)continue;if(s.Place==me.Place-1&&me.Gap>=0f)ahead=TrackRules.Ordinal(s.Place)+" is "+me.Gap.ToString("0.0")+" s ahead";if(s.Place==me.Place+1&&s.Gap>=0f)behind=TrackRules.Ordinal(s.Place)+" is "+s.Gap.ToString("0.0")+" s behind";}}
  void DrawHud(){ushort car=Watched;if(car==0||car==PlayerDrive.Car||!RaceEngine.Drives(car))return;float k=Pen.K;if(car!=hudCar||k!=hudK||Time.unscaledTime>=hudNext)HudWords(car,k);
   Rect r=HudRect(car);Pen.Keep(0,r);Pen.Panel(r,hudPlace>0&&hudPlace<4?Ui.PlaceColour(hudPlace):Ui.Accent);float x=r.x+106f*k,y=r.y;
   Pen.Text(new Rect(r.x+14f*k,y+24f*k,84f*k,46f*k),Pen.Num(Math.Abs(RaceEngine.Speed(car))*3.6f),40f,Color.white,TextAnchor.MiddleCenter);Pen.Text(new Rect(r.x+14f*k,y+70f*k,84f*k,18f*k),"km/h",12f,Ui.Dim,TextAnchor.MiddleCenter);
   Rect p=new Rect(r.xMax-94f*k,y+28f*k,84f*k,40f*k);if(hudPos.Length>0){Pen.Text(p,hudPos,30f,hudPlace<4?Ui.PlaceColour(hudPlace):Color.white,TextAnchor.MiddleCenter);Pen.Text(new Rect(p.x,y+70f*k,p.width,18f*k),hudOf,12f,Ui.Dim,TextAnchor.MiddleCenter);}
   Pen.Text(new Rect(x,y+8f*k,272f*k,22f*k),hudWho,16f,Color.white);if(hudWarn.Length>0){Ui.Icon(new Rect(x,y+30f*k,15f*k,18f*k),Ic.Warn,Ui.Bad);Pen.Text(new Rect(x+20f*k,y+30f*k,252f*k,18f*k),hudWarn,12f,Ui.Bad);}else Pen.Text(new Rect(x,y+30f*k,272f*k,18f*k),hudTag,11.5f,Ui.Dim);
   bool boost;float tank=RaceEngine.Nitro(car,out boost),hp=RaceEngine.Health(car),heat=RaceEngine.Heat(car)/1.25f;
   Gauge(x,y+51f*k,"Nitro",tank,boost?Ui.AccentHot:Ui.Info,k);Gauge(x+140f*k,y+51f*k,"Health",hp/100f,hp>60f?Ui.Good:hp>30f?Ui.Warn:Ui.Bad,k);
   Gauge(x,y+68f*k,"Tyres",1f-RaceEngine.Tyres(car),Ui.Silver,k);Gauge(x+140f*k,y+68f*k,"Engine",heat,heat>.8f?Ui.Bad:Ui.Warn,k); /* (how hot it is; the police have the word "heat") */
   Pen.Text(new Rect(x,y+85f*k,272f*k,16f*k),hudLap,12f,Ui.Text);Pen.Text(new Rect(x,y+101f*k,136f*k,16f*k),hudAhead,11.5f,Ui.Dim);Pen.Text(new Rect(x+140f*k,y+101f*k,136f*k,16f*k),hudBehind,11.5f,Ui.Dim);}
  internal static void Gauge(float x,float y,string label,float v,Color c,float k,float width=84f){Pen.Text(new Rect(x,y,48f*k,16f*k),label,11.5f,Ui.Dim);Pen.Bar(new Rect(x+46f*k,y+4.5f*k,width*k,7f*k),v,c);}

  // ---- the course from above, bottom right, while the car on screen races on one ----
  readonly UiMap course=new UiMap();readonly Vector2[][] way=new Vector2[1][];
  void DrawMap(){ushort car=Watched;if(car==0)return;Vector2[] line=Street.MapLine;MapDot[] dots=Street.MapDots;if(line==null||dots==null||line.Length<2)return;int mine=-1;for(int i=0;i<dots.Length;i++)if(dots[i].Car==car)mine=i;if(mine<0)return;
   float k=Pen.K,s=Mathf.Round(184f*k);Rect r=new Rect(Screen.width-s-18f*k,Mathf.Round(Screen.height*.806f-s),s,s);way[0]=line;if(!course.Set(line,way,(int)s,(int)s,18f*k))return;Pen.Keep(2,r);Pen.Panel(r,Color.clear,.74f);course.Draw(r);course.Dot(r,line[0],6f*k,Color.white);
   for(int i=0;i<dots.Length;i++)if(i!=mine)course.Dot(r,dots[i].At,8f*k,dots[i].Place>0&&dots[i].Place<4?Ui.PlaceColour(dots[i].Place):Ui.Info);
   Vector2 me=dots[mine].At;ref Vehicle v=ref VehicleManager.instance.m_vehicles.m_buffer[car];if(v.Info!=null&&(v.m_flags&Vehicle.Flags.Spawned)!=0){Vector3 pos;Quaternion rot;v.GetSmoothPosition(car,out pos,out rot);me=new Vector2(pos.x,pos.z);}course.Dot(r,me,11f*k,Ui.Accent);}

  // ---- the countdown over a meet near the camera ----
  string countSaid;float countAt;
  void Countdown(Camera cam){if(!CountdownOn)return;Vector3 eye=cam.transform.position;
   foreach(MeetView m in Meetups.Published){if((eye-m.Spot).sqrMagnitude>500f*500f)continue;string text=null;Color c=Color.white;
    if(m.Phase==MeetPhase.Countdown){int n=Mathf.Clamp(Mathf.CeilToInt(MeetRules.CountdownSeconds-m.PhaseTime),1,3);text=Pen.Num(n);c=n==1?Ui.Gold:Ui.Bad;}
    else if(m.Phase==MeetPhase.Racing&&m.PhaseTime<1.3f){text="GO!";c=Ui.Good;}
    if(text==null)continue;if(text!=countSaid){countSaid=text;countAt=Time.unscaledTime;}float k=Pen.K;Rect r=new Rect(Screen.width*.5f-240f*k,Screen.height*.3f-80f*k,480f*k,160f*k);
    Matrix4x4 was=Pen.Grow(r.center,1f+.6f*Mathf.Exp(-(Time.unscaledTime-countAt)*7f));Pen.Text(r,text,92f,c,TextAnchor.MiddleCenter);GUI.matrix=was;return;}countSaid=null;}

  // ---- the ticker, bottom left (the newest at the bottom; a line too long for one row takes the rows it needs and pushes the older ones up) ----
  void DrawTicker(){if(told.Count==0)return;double now=RaceNews.Now;float k=Pen.K,x=18f*k,room=Mathf.Clamp(Screen.width*.5f-296f*k,200f*k,520f*k),y=Screen.height*.806f,top=y;Color was=GUI.color;
   for(int i=told.Count-1;i>=0;i--){Told n=told[i];float age=(float)(now-n.At),a=Mathf.Clamp01((9f-age)/2f)*Mathf.Clamp01(.2f+age*6f),slide=Mathf.Clamp01(1f-age*6f);
    if(n.K!=k||n.Room!=room){n.K=k;n.Room=room;n.Wide=Mathf.Min(room,Pen.Wide(n.Text,13.5f)+50f*k);n.High=Pen.High(n.Text,13.5f,room-46f*k);}
    float h=Mathf.Max(28f*k,n.High+10f*k);y-=h+3f*k;if(y<Screen.height*.35f)break;float at=x-30f*k*slide*slide;GUI.color=new Color(was.r,was.g,was.b,was.a*a);
    Pen.Panel(new Rect(at,y,n.Wide,h),n.Tint,.82f);Ui.Icon(new Rect(at+15f*k,y,15f*k,h),n.Icon,n.Tint);Pen.Block(new Rect(at+38f*k,y,room-46f*k,h),n.Text,13.5f,Color.white);top=y;}
   GUI.color=was;Pen.Keep(1,new Rect(x,top,room,Mathf.Max(0f,Screen.height*.806f-top)));}
  static Color Tint(NewsKind k){if(k==NewsKind.Chase)return new Color(1f,.4f,.15f);switch(k){case NewsKind.Win:case NewsKind.TrackRecord:case NewsKind.LapRecord:case NewsKind.Champion:case NewsKind.PhotoFinish:
    case NewsKind.BigAir:case NewsKind.Achievement:case NewsKind.Upgrade:case NewsKind.TeamWin:case NewsKind.DriftWin:case NewsKind.TimeAttack:case NewsKind.AllTime:case NewsKind.Bounty:case NewsKind.Challenge:return new Color(1f,.82f,.2f);
    case NewsKind.Wreck:case NewsKind.BlownEngine:case NewsKind.Eliminated:case NewsKind.Busted:case NewsKind.BetLost:case NewsKind.Spiked:case NewsKind.Undercover:case NewsKind.SpeedCamera:case NewsKind.Lookout:case NewsKind.Retired:return new Color(1f,.3f,.25f);
    case NewsKind.Overtake:case NewsKind.Divebomb:case NewsKind.Revenge:case NewsKind.Rivals:case NewsKind.Duel:case NewsKind.Outrun:case NewsKind.Burnout:case NewsKind.Stoplight:case NewsKind.Cannonball:case NewsKind.Theme:case NewsKind.GreenFlag:return new Color(1f,.56f,.25f);
    case NewsKind.BetWon:case NewsKind.PerfectLaunch:case NewsKind.Blacklist:case NewsKind.Comeback:return new Color(.3f,.9f,.45f);}
   return new Color(.35f,.65f,1f);}
  // The small picture in front of a ticker line.
  public static Ic Sign(NewsKind k){switch(k){case NewsKind.Win:case NewsKind.Champion:case NewsKind.TeamWin:case NewsKind.DriftWin:case NewsKind.Blacklist:return Ic.Trophy;
    case NewsKind.TrackRecord:case NewsKind.LapRecord:case NewsKind.AllTime:case NewsKind.Achievement:case NewsKind.Bounty:case NewsKind.PhotoFinish:return Ic.Star;case NewsKind.FastestLap:case NewsKind.TimeAttack:return Ic.Clock;
    case NewsKind.Chase:case NewsKind.Busted:case NewsKind.Undercover:case NewsKind.SpeedCamera:case NewsKind.Lookout:case NewsKind.Outrun:return Ic.Siren;case NewsKind.Wreck:case NewsKind.BlownEngine:case NewsKind.Overheat:case NewsKind.Eliminated:case NewsKind.Retired:case NewsKind.JumpStart:return Ic.Warn;
    case NewsKind.Puncture:case NewsKind.Spiked:case NewsKind.Burnout:case NewsKind.BigDrift:return Ic.Tyre;case NewsKind.BetWon:case NewsKind.BetLost:case NewsKind.PinkSlip:return Ic.Cash;case NewsKind.PerfectLaunch:case NewsKind.BoggedLaunch:case NewsKind.Drag:case NewsKind.Stoplight:return Ic.Gauge;
    case NewsKind.Overtake:case NewsKind.Divebomb:case NewsKind.Comeback:return Ic.Up;case NewsKind.Upgrade:return Ic.Gear;case NewsKind.Rivals:case NewsKind.Revenge:case NewsKind.Duel:case NewsKind.Challenge:return Ic.People;}
   return Ic.Flag;}

  // ---- pop-ups over the cars near the camera, rising and fading ----
  void DrawPops(Camera cam){if(pops.Count==0)return;double now=RaceNews.Now;VehicleManager vm=VehicleManager.instance;int done=0;float k=Pen.K;Vector3 eye=cam.transform.position;
   for(int i=pops.Count-1;i>=0&&done<8;i--){Popup p=pops[i];ref Vehicle v=ref vm.m_vehicles.m_buffer[p.Car];if(v.Info==null||(v.m_flags&Vehicle.Flags.Spawned)==0)continue;Vector3 pos;Quaternion rot;v.GetSmoothPosition(p.Car,out pos,out rot);
    Vector2 at;float far;if((eye-pos).sqrMagnitude>260f*260f||!Pen.Spot(cam,pos+Vector3.up*3f,400f,out at,out far))continue;float age=Mathf.Max(0f,(float)(now-p.At)),a=Mathf.Clamp01((1.8f-age)/.6f),w=Pen.Wide(p.Text,17f);
    Rect r=new Rect(at.x-w*.5f,at.y-(30f+age*26f)*k,w,24f*k);if(!Pen.Room(ref r))continue;Color c=PopColour(p.Kind);c.a=a;Matrix4x4 was=Pen.Grow(r.center,1f+.5f*Mathf.Exp(-age*9f));Pen.Text(r,p.Text,17f,c,TextAnchor.MiddleCenter,true);GUI.matrix=was;done++;}}
  static Color PopColour(byte k){switch(k){case 0:return new Color(.35f,.9f,1f);case 1:return new Color(1f,.6f,.2f);case 2:return new Color(1f,.85f,.2f);case 3:return new Color(1f,.3f,.25f);}return new Color(.4f,1f,.5f);}
  // ---- markers: a warning over wrecks on the road ahead of the car on screen, a sign over the closest fights ----
  static readonly string[] fights=new string[64];
  void DrawMarkers(Camera cam){Vector3 eye=cam.transform.position;VehicleManager vm=VehicleManager.instance;Vector2 at;float a;
   ushort f=Watched;if(f!=0&&RaceEngine.Drives(f)&&SimulationManager.instance.m_currentFrameIndex-RaceEngine.DangerFrame<160u){Vector3 me=vm.m_vehicles.m_buffer[f].GetLastFramePosition();float beat=.8f+.2f*Mathf.Sin(Time.unscaledTime*10f);
    foreach(Vector3 d in RaceEngine.Dangers)if(Pen.Spot(cam,d+Vector3.up*4f,1500f,out at,out a))Pen.Tag(at,Ic.Warn,Pen.Metres(Vector3.Distance(me,d)),Ui.Bad,a*beat);}
   Standing[] all=Street.Standings;int n=0;foreach(Standing s in all){if(n>=3||s.Finished||s.Place<2||s.Place>=fights.Length||s.Gap<0f||s.Gap>.45f)continue;ref Vehicle v=ref vm.m_vehicles.m_buffer[s.Car];if(v.Info==null||(v.m_flags&Vehicle.Flags.Spawned)==0)continue;
    Vector3 pos;Quaternion rot;v.GetSmoothPosition(s.Car,out pos,out rot);if((eye-pos).sqrMagnitude>300f*300f||!Pen.Spot(cam,pos+Vector3.up*4.5f,400f,out at,out a))continue;
    Pen.Tag(at,Ic.Flag,fights[s.Place]??(fights[s.Place]="Battle for "+TrackRules.Ordinal(s.Place-1)),Ui.AccentHot,a);n++;}}

  // ---- results ----
  // (w: what is left for a table's cells inside a row's frame and margins)
  static float Cells(float w){return w-Ui.Px(52);}
  static string Ended(string status){return status=="DNF"?"did not finish":status;}
  void Results(){RaceResult r=shown;if(r==null)return;float w=results.Inner;if(r.Run){RunResults(r,w);return;} // v17: a chase run has a card of its own (ChaseRuns.cs)
   GUILayout.Label(r.Name+(r.Format.Length>0&&r.Format!="Race"?"  ·  "+r.Format:"")+(r.Laps>1?"  ·  "+r.Laps+" laps":"")+"  ·  season "+r.Season,Ui.Muted);
   scroll=Ui.BeginScroll(scroll);float c=Cells(w);
   GUILayout.BeginHorizontal();GUILayout.Space(Ui.Px(12));Head("Place",.1f,c);Head("Driver",.34f,c);Head("Time",.14f,c);Head("Behind",.11f,c);Head("Best lap",.13f,c);Head("km/h",.08f,c);Head("Drift",.1f,c);GUILayout.EndHorizontal();
   foreach(ResultEntry e in r.Entries){GUILayout.BeginHorizontal(Ui.Chip);GUILayout.BeginHorizontal(GUILayout.Width(c*.1f));if(e.Place>0)Ui.Place(e.Place);else Ui.Pill("out",Ui.Quiet);GUILayout.EndHorizontal();
    GUILayout.BeginVertical(GUILayout.Width(c*.34f));GUILayout.Label(e.Name,Ui.Bold);GUILayout.Label(e.Model+(e.PI>0?"  ·  "+CarSetup.ClassLetter(e.PI)+" "+e.PI:"")+(e.Persona!=Persona.Racer?"  ·  "+RaceDriver.Name(e.Persona):"")+(e.Team>0&&r.Teams!=null&&e.Team<=r.Teams.Length?"  ·  "+r.Teams[e.Team-1]:"")+(e.Status!="finished"?"  ·  "+Ended(e.Status):"")+(e.Jump?"  ·  jump start +1 s":"")+(e.Overtakes>0?"  ·  "+e.Overtakes+(e.Overtakes==1?" overtake":" overtakes"):"")+(e.Air>=.7f?"  ·  "+e.Air.ToString("0.0")+" s air":""),Ui.Small);GUILayout.EndVertical();
    Cell(e.Time>0f?RaceNews.Clock(e.Time):"-",.14f,c,Ui.Text);Cell(e.Place==1||e.Time<=0f?"":"+"+e.Gap.ToString("0.00"),.11f,c,Ui.Dim);Cell(e.BestLap>0f?RaceNews.Clock(e.BestLap):"-",.13f,c,Ui.Text);
    Cell((Math.Max(e.Top,e.Trap)*3.6f).ToString("0"),.08f,c,Ui.Text);Cell(e.Drift>0f?((int)e.Drift).ToString("N0"):"-",.1f,c,Ui.Dim);GUILayout.EndHorizontal();}
   if(r.Awards.Count>0){Ui.Section("Awards",Ic.Star);foreach(string a in r.Awards)GUILayout.Label(a,Ui.Body);}
   LapChart(r,w);
   Ui.EndScroll();}
  // The lap chart: each racer's place and time on every lap.
  static void LapChart(RaceResult r,float w){int laps=0;foreach(ResultEntry e in r.Entries)laps=Math.Max(laps,e.LapPlaces.Length);if(laps<2)return;laps=Math.Min(laps,12);Ui.Section("Lap by lap",Ic.Chart);w=Cells(w)-Ui.Px(2)*laps;float cw=w*.72f/laps;
   GUILayout.BeginHorizontal();GUILayout.Space(Ui.Px(12));Head("Driver",.28f,w);for(int l=0;l<laps;l++)GUILayout.Label("Lap "+(l+1),Ui.Small,GUILayout.Width(cw));GUILayout.EndHorizontal();
   foreach(ResultEntry e in r.Entries){GUILayout.BeginHorizontal(Ui.Chip);GUILayout.Label(e.Name,Ui.Small,GUILayout.Width(w*.28f));
    for(int l=0;l<laps;l++){GUILayout.BeginVertical(GUILayout.Width(cw));if(l<e.LapPlaces.Length){Color old=GUI.contentColor;GUI.contentColor=e.LapPlaces[l]==1?Ui.Gold:Color.white;GUILayout.Label(e.LapPlaces[l]>0?TrackRules.Ordinal(e.LapPlaces[l]):"-",Ui.Body);GUI.contentColor=old;GUILayout.Label(l<e.LapTimes.Length&&e.LapTimes[l]>0f?RaceNews.Clock(e.LapTimes[l]):"",Ui.Small);}else GUILayout.Label("",Ui.Small);GUILayout.EndVertical();}
    GUILayout.EndHorizontal();}}
  static void Head(string t,float f,float w){GUILayout.Label(t,Ui.Small,GUILayout.Width(w*f));}
  static void Cell(string t,float f,float w,Color c){Color old=GUI.contentColor;GUI.contentColor=c;GUILayout.Label(t,Ui.Body,GUILayout.Width(w*f));GUI.contentColor=old;}
 }
}
