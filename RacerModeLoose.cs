using System;
using System.Collections.Generic;
using ColossalFramework.UI;
using UnityEngine;
namespace CitiesStreetRacing {
 // v23: back to the city in the middle of a police chase (user: "you can go back to City Builder mode, but if you're chased by
 // police, the player's Cim will have to outrun the police itself and there will be little markers above the Cim and police to keep
 // track of them ... the Cim car and police cars will keep the same physics from Racer Mode until the police chase is over and if
 // the Cim is still being chased and the player goes back to racer mode, they will continue on with getting away").
 // `Loose`: racer mode is off (On is false: the builder's screen, camera and keys are the player's), but its car, the police behind it
 // and everything solid round them go on as they were, with the car's citizen at the wheel. It ends when they got away or are caught:
 // the car is then one of the city's own again and drives home. Taking the wheel before that: Resume, with the same cars.
 // The city's speed is the chase's speed; while the city is paused it stands still.

 // The numbers and words of it (no engine calls).
 public static class RmLoose {
  public const float Part=.05f,Most=.2f,CalmLeast=2f,CalmMost=12f; // Part: the drivers think again after so much of the city's time; Calm: seconds after a chase before the cars go back to the city
  // How much of the city's time a picture shows: the city can be made to run faster (4 times at the most here).
  public static float Time_(float real,int speed){return speed<=0||!(real>1e-5f)?0f:Math.Min(Most,Math.Min(real,.1f)*Math.Min(4,speed));}
  public static int Parts(float dt){return Mathf.Clamp(Mathf.CeilToInt(dt/Part-.001f),1,4);}
  // It is over, and nobody would see the cars change (looked: a police car is still in the picture).
  public static bool Over(float calm,bool looked){return calm>CalmMost||calm>CalmLeast&&!looked;}
  // A way for them: the one that keeps furthest from the police (at: its corners, police: where they are), over the first few hundred metres.
  public static float Danger(List<Vector3> at,List<Vector3> police){float d=0f,gone=0f;for(int i=1;i<at.Count&&gone<450f;i++){Vector3 p=at[i],w=p-at[i-1];w.y=0f;gone+=w.magnitude;for(int k=0;k<police.Count;k++){float x=police[k].x-p.x,z=police[k].z-p.z,m=x*x+z*z;if(m<130f*130f)d+=(1f-Mathf.Sqrt(m)/130f)*(1.2f-gone/900f);}}return d;}
  // Where on the edge of the screen the marker of something outside it goes. s: WorldToScreenPoint (y up, z<0: behind). False: it is inside.
  public static bool Edge(Vector3 s,float w,float h,float rim,out Vector2 at,out Vector2 way){at=new Vector2(s.x,h-s.y);way=Vector2.zero;if(s.z>0f&&at.x>=rim&&at.x<=w-rim&&at.y>=rim&&at.y<=h-rim)return false;
   Vector2 mid=new Vector2(w*.5f,h*.5f),d=at-mid;if(s.z<=0f)d=-d;if(!(d.sqrMagnitude>1e-4f)||!RmMath.Ok(d.x+d.y))d=new Vector2(0f,1f);float kx=(w*.5f-rim)/Math.Max(1e-3f,Math.Abs(d.x)),ky=(h*.5f-rim)/Math.Max(1e-3f,Math.Abs(d.y));at=mid+d*Math.Min(kx,ky);way=d.normalized;return true;}
  public enum Is {Seen,Losing,Held,Away,Caught,Still}
  public static Is Of(bool chased,bool caught,bool paused,float held,float unseen){return paused?Is.Still:caught?Is.Caught:!chased?Is.Away:held>.4f?Is.Held:unseen>.3f?Is.Losing:Is.Seen;}
  public static readonly string[] Words={"The police see the car","Shaking them off","They have the car boxed in","Got away","Caught by the police","The city is paused, and so is the chase"};
 }

 public sealed partial class RacerMode {
  public static volatile bool Loose;             // the chase goes on in the city, without the player
  public static bool Out{get{return On||Loose;}} // the player's car is out in the streets with racer mode's physics (any thread)
  float looseCalm,looseNoWay,looseWayIn;bool looseCaught,follow;Vector3 followAt;int looseErrors;string looseTitle,looseName;
  readonly List<Vector3> loosePolice=new List<Vector3>(),looseWay=new List<Vector3>();readonly List<RmGraph.Edge> looseBest=new List<RmGraph.Edge>();

  // Leaving now: does the chase go on without the player? (Not a car that isn't theirs, not in the seconds they are being arrested.)
  bool GoesOn{get{return Police&&me!=null&&city!=null&&graph!=null&&me.Law.Chased&&!Theirs&&bustFor<=0f&&me.C.Sane&&!(rules.Slip&&(phase==Phase.Race||phase==Phase.Count));}}

  // ================================================================== out of racer mode, the chase goes on
  void GoLoose(){CrashRecorder.Step("racer mode off, the chase goes on in the city");Vector3 at=me.C.P;float yaw=me.C.Yaw;
   try{Try(delegate{if(race!=null||phase!=Phase.Roam)EndRace(false);});
    Try(delegate{OnLeave_Career();});Try(delegate{OnLeave_Play();});Try(delegate{OnLeave_Deal();});Try(CimAway);Try(delegate{OnLeave_Show();});Try(delegate{OnLeave_Road();});Try(delegate{OnLeave_Tricks();});Try(delegate{OnLeave_Lamps();});Try(delegate{OnLeave_Custom();});Try(delegate{OnLeave_Room();});Try(delegate{OnLeave_Cuts();});Try(delegate{OnLeave_Life();});Try(LensAway);Try(delegate{haze.Clear();});Try(delegate{OnLeave_Dash();});
    Try(delegate{VoiceOff();RestNotes();SaveShop();cashDirty=false;Save();SaveCareer();});
    for(int k=rides.Count-1;k>=0;k--){Ride r=rides[k];if(r!=me&&!r.Cop)Drop(r);}
    Loose=true;On=false;Time.timeScale=1f;{string last=pace.Finish();if(last!=null)CrashRecorder.Step(last);}
    FreeScreen();rules=RmRules.None;view=0;lookBack=false;follow=false;looseCalm=looseNoWay=looseWayIn=0f;looseCaught=false;looseErrors=0;looseName=null;
    me.Pilot=new RmPilot(me.C,rnd.Next(),.82f);me.Pilot.Be(RmNature.Of(PlayerName),.82f);me.Way=null;me.LostFor=0f;me.C.Hands=false;me.Talent=.82f;
    Builder(at,yaw);Try(delegate{SimulationManager.instance.SimulationPaused=false;}); /* (they are not going to wait) */Popup("THE POLICE ARE STILL BEHIND THE CAR",4f,PoliceBlue);}
   catch(Exception ex){Debug.LogError("[RaceLab] Racer mode, the chase in the city: "+ex);On=false;Loose=true;EndLoose();Try(delegate{Builder(at,yaw);});}}

  // Back at the wheel: everything is where it was. (From Enter, once the city builder is put away.)
  void Resume(Vector3 at){me.Pilot=null;me.Way=null;strolls.Clear();me.LostFor=0f;me.In=new RmInput();me.C.Hands=true;me.C.Scale=me.C.TopScale=1f;shake=0f;kick=new RmKick();safe=RmMath.Ok(safe)?safe:at;city.Player=me.C;city.Focus=at;camYaw=me.C.Yaw;}

  // It is over, or can't go on: the car goes back to the city with its citizen, the police to their rounds.
  void EndLoose(){if(!Loose)return;string end=looseCaught?" was caught by the police.":me!=null&&me.Law.Chased?null:" got away from the police.";CrashRecorder.Step("the chase in the city is over");
   if(me!=null&&city!=null){Try(LeaveCar);Try(delegate{OnLeave_Law();});Try(delegate{OnLeave_Bike();});}Loose=false;follow=false;Try(delegate{SaveShop();Save();if(CareerDirty)SaveCareer();});
   Try(FreeCity);Try(FreeScreen);tunnel=false;me=null;if(end!=null)PlayerLife.Say(WhoDrives+end,looseCaught?Ui.Warn:Ui.Good,Ic.Siren);}
  // The city is being closed, or the mode's own object goes: nothing of it stays, whichever way it was on.
  internal static void CityCloses(){RmChased.Now=RmChased.Pending=null;BentsForget();if(Me==null)return;if(Loose)Me.EndLoose();if(On)Me.Leave();}
  static string WhoDrives{get{return string.IsNullOrEmpty(PlayerName)||PlayerName=="You"?"Your driver":PlayerName;}}

  // ================================================================== every frame of it
  void LooseFrame(){if(me==null||city==null||graph==null||!Street.Active){EndLoose();return;}Camera eye=Camera.main;if(eye!=null){camPos=eye.transform.position;Vector3 f=eye.transform.forward;camYaw=Mathf.Atan2(f.x,f.z);}
   FollowCar();city.Focus=me.C.P;city.Player=me.C;float dt=RmLoose.Time_(Time.deltaTime,SimulationManager.instance.FinalSimulationSpeed);if(dt<=0f){city.Prepare(0f);return;}
   city.Prepare(dt);clock+=dt;Traffic();for(int i=0;i<strips.Count;i++)blocks.Add(strips[i].Block);FolkBlocks(blocks);Cops(dt);OnRules_Bike(dt);Strolls();
   int parts=RmLoose.Parts(dt);float part=dt/parts;for(int j=0;j<parts;j++){foreach(Ride r in rides)r.In=r==me?AtTheWheel(part):Mind(r,part,true);
    int steps=Mathf.Clamp(Mathf.CeilToInt(part*120f),1,14);float h=part/steps;for(int k=0;k<steps;k++){me.C.Step(me.In,city,h);if((k&1)==1||k==steps-1){float g=(k&1)==1?2f*h:h;foreach(Ride r in rides){if(r!=me)r.C.Step(r.In,city,g);if(!r.C.Sane)Mend(r);}Bump();}city.Coast(h);}}
   for(int k=rides.Count-1;k>=0;k--)if(rides[k].Gone&&rides[k]!=me)Drop(rides[k]);
   foreach(Ride r in rides)Wake(r,dt);foreach(Ride r in rides)After(r,dt);Vector3 was=me.C.P;Keep(dt);if((me.C.P-was).sqrMagnitude>9f)looseWayIn=0f; /* (put back on the road: a new way from there) */Publish();Folk(dt);
   if(bustFor>0f){bustFor-=dt;looseCaught=true;}try{AirTick(dt);LawStrips(dt);Cooling(dt);}catch(Exception ex){LawBad("a chase in the city",ex);}OnFrame_Bike(dt);
   if(me.Law.Chased){looseCalm=0f;looseCaught=false;if(looseNoWay>12f)EndLoose();return;}
   if(bustFor>0f)return;looseCalm+=dt;bool looked=false;for(int i=0;i<cops.Count&&!looked;i++)looked=OnScreen(cops[i].C.P);if(airOn)looked|=OnScreen(lawAir.P);if(RmLoose.Over(looseCalm,looked))EndLoose();}

  // The citizen drives: for all they are worth while they are chased, like anybody afterwards. Caught, they stand.
  RmInput AtTheWheel(float dt){RmCar c=me.C;RmPilot p=me.Pilot;if(p==null||looseCaught||bustFor>0f)return new RmInput{Brake=c.Speed>1.5f&&!c.Reverse?1f:0f,Hand=c.Speed<=1.5f||c.Reverse};
   if((looseWayIn-=dt)<=0f){looseWayIn=.25f;if(p.L==null||p.L.Length-p.Along<240f&&Straight_(me)||p.L.Length-p.Along<30f||(c.P-p.L.On(p.L.Piece(p.Along))).sqrMagnitude>70f*70f){if(NewWay())looseNoWay=0f;else{looseWayIn=.5f;looseNoWay+=.5f;if(looseNoWay==4f)graph=RmGraph.Read();} /* (the streets may have been changed meanwhile) */}}
   if(p.L==null)return new RmInput{Brake=c.Speed>12f?.4f:0f,Throttle=c.Speed<6f?.4f:0f};
   bool run=me.Law.Chased;c.Scale=1f;c.TopScale=run?Mathf.Lerp(.9f,1.03f,me.Talent):1f;p.Gain=1f;p.Limit=run?99f:13f;p.Flee=run;p.UseNitro=run;p.UsePower=run;if(run)Fleeing(me,p);
   Around(me);RmInput i=p.Think(dt,seen,true);if(run)RivalShock(me);
   bool fell=c.P.y<-200f;if(p.Lost&&!fell&&c.Speed>8f&&Math.Abs(p.Lat)<8f)p.Lost=false;
   if(fell||p.Lost){me.LostFor+=dt;if(fell||!Cornered(me)&&(me.LostFor>3f||!OnScreen(c.P)))BackOn(me);}else me.LostFor=0f;return i;}
  // Three ways from here are thought of; they take the one with the fewest police on it.
  bool NewWay(){int from;RmGraph.Edge on;if(!RmRoam.On(graph,Street_,me.C.P,me.C.Forward,out from,out on))return false;loosePolice.Clear();for(int i=0;i<cops.Count;i++)if(cops[i].Quarry==me)loosePolice.Add(cops[i].C.P);
   looseBest.Clear();float least=1e9f;if(me.Way==null)me.Way=new List<RmGraph.Edge>();for(int t=0;t<(loosePolice.Count==0?1:3);t++){me.Way.Clear();me.Way.Add(on);RmRoam.Walk(graph,from,me.Way,Stretch,rnd);looseWay.Clear();looseWay.Add(me.C.P);for(int i=0;i<me.Way.Count;i++)looseWay.Add(graph.P[me.Way[i].To]);float d=RmLoose.Danger(looseWay,loosePolice);if(d<least){least=d;looseBest.Clear();looseBest.AddRange(me.Way);}}
   me.Way.Clear();me.Way.AddRange(looseBest);return Lay_(me);}

  // Does the player see this place? (From above: anywhere in the picture and not too far off to make out.)
  bool OnScreen(Vector3 p){Camera k=Camera.main;if(k==null)return false;Vector3 s=k.WorldToViewportPoint(p);return s.z>0f&&s.z<900f&&s.x>-.04f&&s.x<1.04f&&s.y>-.04f&&s.y<1.04f;}

  // ---- the camera goes along, until the player moves it ----
  void FollowCar(){if(!follow)return;CameraController c=ToolsModifierControl.cameraController;if(c==null||!c.enabled){follow=false;return;}Vector3 d=c.m_targetPosition-followAt;if(followAt!=Vector3.zero&&d.x*d.x+d.z*d.z>36f){follow=false;return;} /* (moved by hand) */
   Vector3 p=me.C.P;p.x=Mathf.Clamp(p.x,-8600f,8600f);p.z=Mathf.Clamp(p.z,-8600f,8600f);p.y=c.m_targetPosition.y;c.m_targetPosition=p;followAt=p;}
  void Follow_(){if(follow){follow=false;return;}CameraController c=ToolsModifierControl.cameraController;if(c==null||me==null)return;ActionCamera.Enabled=false;c.ClearTarget();c.m_targetSize=Mathf.Clamp(c.m_targetSize,60f,260f);followAt=Vector3.zero;follow=true;}

  // ================================================================== on the city's screen
  Rect loosePlate;int looseAt=-9;
  internal static bool LooseHit(){RacerMode m=Me;if(!Loose||m==null||Time.frameCount-m.looseAt>2)return false;Vector3 p=Input.mousePosition;return m.loosePlate.Contains(new Vector2(p.x,Screen.height-p.y));}
  void LooseGui(){if(!Loose||me==null||UIView.library==null)return;Event e=Event.current;bool paint=e.type==EventType.Repaint;if(!paint&&e.type!=EventType.MouseDown&&e.type!=EventType.MouseUp)return;float K=Hud.K,w=Mathf.Min(560f*K,Screen.width*.7f),h=70f*K;Rect r=new Rect(Mathf.Round((Screen.width-w)*.5f),Mathf.Round(Screen.height*.085f),w,h),a=new Rect(r.xMax-250f*K,r.y+17f*K,112f*K,36f*K),b=new Rect(r.xMax-130f*K,r.y+17f*K,118f*K,36f*K);
   loosePlate=r;looseAt=Time.frameCount;
   if(!paint){if(!r.Contains(e.mousePosition))return;if(e.type==EventType.MouseDown&&e.button==0&&guiTodo==null){if(a.Contains(e.mousePosition))guiTodo=Follow_;else if(b.Contains(e.mousePosition))guiTodo=Toggle;}e.Use();return;}
   Marks();RmWanted w_=me.Law;RmLoose.Is i=RmLoose.Of(w_.Chased,looseCaught,SimulationManager.instance.SimulationPaused,w_.Held,w_.Unseen);Color c=i==RmLoose.Is.Held||i==RmLoose.Is.Caught?Ui.Warn:i==RmLoose.Is.Losing||i==RmLoose.Is.Away?Ui.Good:PoliceBlue;
   Hud.Keep(3,r);Hud.Panel(r,c,.92f);if(looseName!=PlayerName){looseName=PlayerName;looseTitle=Hud.Fit(WhoDrives+" is running from the police",15f,w-280f*K);}
   Hud.Text(new Rect(r.x+18f*K,r.y+7f*K,w,20f*K),looseTitle,15f,Color.white);Hud.Text(new Rect(r.x+18f*K,r.y+27f*K,w,18f*K),RmLoose.Words[(int)i],12.5f,c);
   for(int s=0;s<5;s++)Ui.Icon(new Rect(r.x+17f*K+s*15f*K,r.y+48f*K,13f*K,13f*K),Ic.Star,s<w_.Level?Ui.Gold:new Color(1f,1f,1f,.18f));
   float part=i==RmLoose.Is.Held?w_.Held/RmWanted.Bust:i==RmLoose.Is.Losing?w_.Unseen/Math.Max(1f,w_.Evade):i==RmLoose.Is.Away||i==RmLoose.Is.Caught?1f:0f;Hud.Bar(new Rect(r.x+98f*K,r.y+51f*K,w-98f*K-268f*K,7f*K),part,c);
   Vector2 m=e.mousePosition;Knob(a,follow?"Stop following":"Follow",a.Contains(m),false);Knob(b,"Take the wheel",b.Contains(m),true);
   RmPop said=null;float now=Time.realtimeSinceStartup;for(int k=0;k<hud.Pops.Count;k++)if(hud.Pops[k].Until>now)said=hud.Pops[k];if(said!=null)Hud.Text(new Rect(r.x,r.yMax+6f*K,r.width,24f*K),said.T,15f,said.C,TextAnchor.MiddleCenter);}
  static void Knob(Rect r,string t,bool over,bool main){float K=Hud.K;Color c=main?Ui.Accent:new Color(1f,1f,1f,.16f);if(over)c=Color.Lerp(c,Color.white,.18f);Ui.Fill(r,8f*K,c);Hud.Text(r,t,12.5f,main&&UiArt.DarkText(Ui.Accent)?Ui.Sunk:Color.white,TextAnchor.MiddleCenter);}

  // The little markers: the citizen's car by name (at the edge of the screen when it is outside), the police with a siren: red while they see it.
  void Marks(){Camera cam=Camera.main;if(cam==null)return;float K=Hud.K;Vector2 at,way;
   for(int i=0;i<cops.Count;i++){Ride u=cops[i];if(u.Plain&&u.Quarry==null)continue;Vector3 s=cam.WorldToScreenPoint(u.Drawn+Vector3.up*(u.C.S.Size.y+1.2f));if(RmLoose.Edge(s,Screen.width,Screen.height,0f,out at,out way)||s.z>4000f)continue;Dot(at,Ic.Siren,u.Quarry==null?new Color(.42f,.46f,.54f):u.SeesIt?new Color(.93f,.22f,.18f):new Color(.16f,.4f,.95f),s.z>1200f?17f*K:22f*K);}
   if(airOn&&!airOff){Vector3 s=cam.WorldToScreenPoint(lawAir.P+Vector3.up*3f);if(!RmLoose.Edge(s,Screen.width,Screen.height,0f,out at,out way)&&s.z<4000f)Dot(at,Ic.Siren,airSees?new Color(.93f,.22f,.18f):new Color(.16f,.4f,.95f),26f*K);}
   Vector3 q=cam.WorldToScreenPoint(me.Drawn+Vector3.up*(me.C.S.Size.y+1.4f));if(!RmLoose.Edge(q,Screen.width,Screen.height,46f*K,out at,out way))Hud.Tag(at,Ic.Car,WhoDrives,Ui.Gold);
   else{float z=34f*K;Ui.Fill(new Rect(at.x-z*.5f,at.y-z*.5f,z,z),z*.5f,new Color(.05f,.062f,.082f,.9f));Ui.Icon(new Rect(at.x-z*.3f,at.y-z*.3f,z*.6f,z*.6f),Ic.Car,Ui.Gold);Ic to=Math.Abs(way.x)>Math.Abs(way.y)?way.x>0f?Ic.Right:Ic.Left:way.y>0f?Ic.Down:Ic.Up;Vector2 o=at+way*z*.78f;Ui.Icon(new Rect(o.x-z*.24f,o.y-z*.24f,z*.48f,z*.48f),to,Ui.Gold);}}
  static void Dot(Vector2 at,Ic i,Color c,float z){Rect r=new Rect(Mathf.Round(at.x-z*.5f),Mathf.Round(at.y-z-5f),z,z);Ui.Fill(new Rect(at.x-1f,r.yMax-1f,2f,6f),1f,c);Ui.Fill(r,z*.5f,c);Ui.Icon(new Rect(r.x+z*.2f,r.y+z*.2f,z*.6f,z*.6f),i,Color.white);}
 }
}
