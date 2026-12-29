using System;
using System.Collections.Generic;
using System.IO;
using ColossalFramework.UI;
using UnityEngine;
namespace CitiesStreetRacing {
 // Racer mode (v19; user: "A game where you build your city and then you can race in a ... style race all over the
 // streets, avoiding traffic, drifting, nitro boosting, and so forth"). Switched on, the city builder is put away and the
 // player drives through the city they built: free roam, races from the beams of light on the map or from the menu, on
 // routes laid out on their own streets (or drawn by them in the Race maker), against other racers, with the police after
 // whoever wrecks the traffic. Switched off, the city is as it was: nothing of the mode is saved in it.
 //  Keyboard: W/S A/D or the arrows drive, Space handbrake, Shift nitro, F the car's own move, E + direction shift the
 //  car's weight (two wheels, a wheelie, turning over in the air), C view, Q look back, R back on the road, Enter start
 //  the race you are parked in, Esc the menu, M the city map, P the last seconds again.
 //  Controller: left stick, RT/LT, A nitro, B handbrake, X own move, LB + stick weight, Y view, RB look back, Back reset,
 //  Start menu.
 //  RacerModeCar.cs how the car drives; RacerModeCity.cs the solid city; RacerModeRace.cs the races and drivers.
 //  Its other parts: RacerModeRivals.cs, RacerModePolice.cs, RacerModeDraw.cs, RacerModeCamera.cs, RacerModeScreen.cs, RacerModeGarage.cs.
 public sealed partial class RacerMode:MonoBehaviour {
  readonly RmClock pace=new RmClock(()=>System.Diagnostics.Stopwatch.GetTimestamp()/(double)System.Diagnostics.Stopwatch.Frequency,()=>GC.GetTotalMemory(false),()=>GC.CollectionCount(0)); // (how smoothly it runs: RacerModeClock.cs)
  float paceAt=-9f;
  void Pace(){string line=pace.Frame(!me.C.Grounded);if(line!=null)CrashRecorder.Step(line);if(clock<paceAt||clock>=paceAt+2f){paceAt=clock;pace.About=rides.Count-1-cops.Count+" rivals, "+cops.Count+" police, "+folk.Count+" people on foot, "+city.Close.Count+" cars near, "+city.Built+" objects read, "+phase+(chased?", chased":"")+", "+Mathf.RoundToInt(me.C.Speed*3.6f)+" km/h, effects "+FxQ.Level+", "+FontQuiet.Kept+" font pictures";}}
  public static bool On;public static RacerMode Me;
  // the player's choices (kept in RaceLabRacer.cfg)
  public static string Model="";public static int Rivals=5;public static float Skill=.5f,Speed=1f;public static bool Police=true,Mph,Bars=true;
  public static int Wins,Races;static bool read;
  static readonly string[] Names={"Vince","Marisol","Deshawn","Yuki","Tasha","Marek","Renzo","Priya","Colt","Ingrid","Malik","Suki","Otis","Lena","Rafa","Nadia"};

  // One car on the road: how it drives and how it is drawn.
  sealed partial class Ride { // (its other fields are beside what uses them, in the mode's other files)
   internal RmCar C;internal VehicleInfo Info;internal Color Paint;internal CrumpleBody Body;internal RmDriver Ai;internal Light Glow;internal string Name="",Tag="";/* Tag: what else it is - "mate", "roamer", "undercover" ... */internal int Slot;internal Vector3 Drawn;internal Quaternion Turned;internal bool Cop,Gone;internal RmInput In;
   internal RmBuild B; /* its parts, set-up and colours (RacerModeTune.cs) */internal RmWanted Law=new RmWanted(); /* how the police see it (RacerModeLaw.cs) */}
  readonly List<Ride> rides=new List<Ride>();Ride me;RmCity city;RmGraph graph;RmSound sound;RmMap map;readonly System.Random rnd=new System.Random();
  enum Phase {Roam,Count,Race,Done}
  Phase phase;RmRace race;RmEvent current;float clock,endAt;int counted;readonly List<RmEvent> events=new List<RmEvent>();readonly List<GameObject> beams=new List<GameObject>();readonly List<Ride> field=new List<Ride>();Material beamMat;
  // the city builder's things as they were
  CameraController cc;float fov,near,shadow;bool wasPaused;int wasSpeed;InfoManager.InfoMode wasInfo;InfoManager.SubInfoMode wasSub;bool menu;

  public static string Why(){ // why it can't be switched on now (null: it can)
   if(!Street.Active)return "Load a city first.";if(PlayerDrive.Car!=0&&RaceEngine.IsPlayer(PlayerDrive.Car))return "You are driving in a Race maker race: finish or leave that one first.";if(UIView.HasModalInput())return "Close the open window first.";if(RaceEditor.Mode!=EditMode.None)return "Finish or cancel the route you are drawing in the Race maker first.";return null;}
  public static void Toggle(){if(Me==null)return;if(On){if(OnServer)Me.LeaveServer(); /* (v35: a guest of a racing server has no city to go back to) */else Me.Leave(false);}else Me.Enter();}

  void Awake(){Me=this;Read();ReadShop();ReadCareer();}
  void OnDestroy(){try{if(Loose)EndLoose();if(On)Leave();}finally{Loose=false;RmHooks.Reset(true);if(Me==this)Me=null;}}

  // ================================================================== in and out
  static string refused;static float refusedAt=-9f;
  void Say2(string t){refused=t;refusedAt=Time.realtimeSinceStartup;}
  void Enter(){string why=Why();if(why!=null){Say2(why);return;}if(!Mp.Guest&&!PlayerLife.MayEnter()){PlayerLife.Begin();return;} /* (v22: first somebody to be: PlayerStart.cs) */
   try{cc=ToolsModifierControl.cameraController;Camera cam=Camera.main;if(cc==null||cam==null){Say2("The game's camera isn't ready.");return;}
    if(Loose&&(me==null||city==null||looseCaught))EndLoose(); /* (caught: that is over, they start anew from where the car stands) */bool again=Loose;if(again&&(lent!=null||PlayerLife.placed)){Say2("The police are after your car: take the wheel, or wait until they lost it.");return;} /* (v23: RacerModeLoose.cs) */if(again)PlayerLife.placed=false;
    VehicleInfo info=again?me.Info:lent??Chosen();if(info==null){Say2("No car to drive: the city has no private cars loaded.");return;}
    RmGraph roads=RmGraph.Read();if(roads.P.Count<2){Say2("There are no roads to drive on yet: build some first.");return;}
    graph=roads;Vector3 pos;float yaw;bool had=false;ushort goes=0,parked=0;if(again){pos=me.C.P;yaw=me.C.Yaw;}else{
    city=new RmCity();Vector3 at=ServerSpot(cc.m_currentPosition),along=Vector3.forward,mine;float my;had=PlayerLife.CarSpot(info,out mine,out my,out goes,out parked)&&StartAtCar&&!PlayerLife.placed; /* (v22: from where the car is) */if(had){at=mine;along=new Vector3(Mathf.Sin(my),0f,Mathf.Cos(my));}if(had&&PlayerLife.Under&&city.Snap(at,40f,along,out pos,out yaw,true)){}else if(!city.Snap(at,160f,along,out pos,out yaw)){int n=graph.Nearest(at);if(n<0||!city.Snap(graph.P[n],160f,Vector3.forward,out pos,out yaw)){Say2("No open street found to start on.");city=null;return;}}if(had){Vector3 d=mine-pos;if(d.x*d.x+d.z*d.z<8f*8f&&Math.Abs(d.y)<2.5f){pos=mine;yaw=my;}else had=d.x*d.x+d.z*d.z<60f*60f;}}
    CrashRecorder.Step("racer mode on");
    // the city builder put away (first how things were: whatever goes wrong after this, Leave puts them back)
    SimulationManager sm=SimulationManager.instance;wasPaused=sm.SimulationPaused;wasSpeed=sm.SelectedSimulationSpeed;wasInfo=InfoManager.instance.CurrentMode;wasSub=InfoManager.instance.CurrentSubMode;fov=cam.fieldOfView;near=cam.nearClipPlane;shadow=QualitySettings.shadowDistance;errors=mended=0;windowUp=false;
    RmHooks.Drawing();RmCity.Now=city;city.OnCar=HitCar;city.OnThing=ThingHit;city.OnBreak=Broken;
    StreetControls.Open=false;try{WorldInfoPanel.HideAllWorldInfoPanels();}catch(Exception){}ToolsModifierControl.SetTool<DefaultTool>();if(wasInfo!=InfoManager.InfoMode.None)InfoManager.instance.SetCurrentMode(InfoManager.InfoMode.None,InfoManager.SubInfoMode.Default);
    ActionCamera.Enabled=false;try{cc.DisableFocusEffects();}catch(Exception){}cc.enabled=false;Show(false);if(!Mp.On){sm.SelectedSimulationSpeed=1;sm.SimulationPaused=false;}
    On=true;Loose=false;follow=false;menu=garage=false;phase=Phase.Roam;race=null;
    if(again)Resume(pos);else{heat=0f;me=Make(info,Own(info),pos,yaw,PlayerName,null,false,Shop.For(info.name));city.Player=me.C;city.Focus=pos;safe=pos;safeYaw=yaw;}camYaw=yaw;haveCam=false;view=0;
    ScreenOn();
    sound=new RmSound();sound.Start();map=new RmMap();NewEvents();if(again){Try(delegate{OnLeave_Bike();});if(me.Law.Chased)Popup("THEY ARE STILL BEHIND YOU",2.5f,PoliceBlue);}else{PlayerLife.Fetched(goes,parked);Popup("FREE ROAM",2.5f,Color.white);if(had)Popup("FROM WHERE YOUR CAR WAS",2.5f,Color.white);}tip=12f;HookEnter();}
   catch(Exception ex){Debug.LogError("[RaceLab] Racer mode: "+ex);Say2("Racer mode couldn't start: "+ex.Message);Loose=false;On=true;Leave();}}
  // all: whatever is going on. Else a chase goes on in the city (v23: RacerModeLoose.cs).
  void Leave(bool all=true){if(!On)return;if(!all&&GoesOn){GoLoose();return;}On=false;Time.timeScale=1f;Picture("before leaving");{string last=pace.Finish();if(last!=null)CrashRecorder.Step(last);}CrashRecorder.Step("racer mode off");Vector3 at=me!=null&&RmMath.Ok(me.C.P)?me.C.P:RmMath.Ok(safe)?safe:camPos;
   if(me!=null&&city!=null)HookLeave();try{Save();if(CareerDirty)SaveCareer();}catch(Exception){}
   Try(FreeCity);FreeScreen();Builder(at,me!=null?me.C.Yaw:0f);me=null;}
  // Everything of the mode that stands in the streets.
  void FreeCity(){Try(FolkEnd);
   Try(delegate{EndRace(false);});foreach(Ride r in rides)Try(delegate{Free(r);});rides.Clear();field.Clear();cops.Clear();Try(delegate{if(city!=null)city.Close_();});RmCity.Now=null;city=null;Try(delegate{ClearParted(true);RmHooks.Reset(false);});graph=null;Try(delegate{if(sound!=null)sound.Stop();});sound=null;}
  // ... and what only the driver sees and hears. (sound: silent from here on, but there, for what still asks for it)
  void FreeScreen(){Try(delegate{foreach(GameObject g in beams)if(g!=null)Destroy(g);if(beamMat!=null)Destroy(beamMat);});beams.Clear();beamMat=null;events.Clear();Try(LeaveGarage);Try(delegate{if(sound!=null)sound.Stop();if(map!=null)map.Free();});map=null;
   Try(ScreenOff);}
  // The city builder's screen, speed and camera, as they were.
  void Builder(Vector3 at,float yaw){Try(delegate{if(Mp.On)return;SimulationManager sm=SimulationManager.instance;sm.SelectedSimulationSpeed=Mathf.Max(1,wasSpeed);sm.SimulationPaused=wasPaused;}); /* (v35: with others here the clock isn't one player's) */
   Try(delegate{InfoManager.instance.SetCurrentMode(wasInfo,wasSub);});if(!Loose)tunnel=false;
   Try(delegate{Camera cam=Camera.main;if(cam!=null){if(RmMath.Ok(fov)&&fov>1f)cam.fieldOfView=fov;if(RmMath.Ok(near)&&near>0f)cam.nearClipPlane=near;}});Try(delegate{if(shadow>0f)QualitySettings.shadowDistance=shadow;});
   Try(delegate{if(cc!=null)Settle(cc,at,yaw*Mathf.Rad2Deg,220f);});Try(delegate{if(cc!=null)cc.enabled=true;});after=60;
   windowUp=false;Try(delegate{Show(true);});}
  int after;bool windowUp; // a window of the game's own is open (the city is broke, an error of some mod)
  // Away from the game (alt-tab): the menu, or the car drove on with nobody at the wheel - the game runs on in the background.
  void OnApplicationFocus(bool here){if(!here&&On&&me!=null&&!menu&&!garage&&!boardUp)menu=true;}
  // The city builder's camera, handed back whole: its height too, which never comes right again by itself once it is no
  // number (v20; user: "when I pause or go back to base building, its on a black screen").
  internal static bool CamOk(CameraController c){return RmMath.Ok(c.m_currentPosition)&&RmMath.Ok(c.m_targetPosition)&&RmMath.Ok(c.m_currentHeight)&&RmMath.Ok(c.m_targetHeight)&&RmMath.Ok(c.m_currentSize)&&RmMath.Ok(c.m_targetSize)&&RmMath.Ok(c.m_currentAngle.x+c.m_currentAngle.y)&&RmMath.Ok(c.m_targetAngle.x+c.m_targetAngle.y);}
  internal static void Settle(CameraController c,Vector3 at,float yawDeg,float size){if(!RmMath.Ok(at))at=Vector3.zero;if(!RmMath.Ok(yawDeg))yawDeg=0f;at.x=Mathf.Clamp(at.x,-8600f,8600f);at.z=Mathf.Clamp(at.z,-8600f,8600f);
   float h=TerrainManager.instance.SampleRawHeightSmoothWithWater(at,true,2f);if(!RmMath.Ok(h))h=60f;at.y=h+size*.05f+c.m_minDistance*.25f; /* (as CameraController works it out) */
   c.SetTarget(InstanceID.Empty,at,false);c.m_targetPosition=c.m_currentPosition=at;c.m_targetHeight=c.m_currentHeight=h;c.m_targetSize=c.m_currentSize=size;c.m_targetAngle=c.m_currentAngle=new Vector2(yawDeg,40f);}
  // Into the crash recorder's steps: what the camera is doing, should the picture ever go black again.
  static void Picture(string when){try{Camera k=Camera.main;CameraController c=ToolsModifierControl.cameraController;SimulationManager s=SimulationManager.instance;CrashRecorder.Step("picture "+when+": cam "+(k==null?"none":k.transform.position.ToString("F1")+" on "+k.enabled+" rect "+k.rect+" fov "+k.fieldOfView+" near "+k.nearClipPlane+" far "+k.farClipPlane+" mask "+k.cullingMask+" target "+(k.targetTexture!=null))+" cameras "+Camera.allCamerasCount+" cc "+(c==null?"none":c.enabled+" "+c.m_currentPosition.ToString("F1")+" h "+c.m_currentHeight+" size "+c.m_currentSize)+" scale "+Time.timeScale+" dt "+Time.deltaTime+" paused "+s.SimulationPaused+" info "+InfoManager.instance.CurrentMode);}catch(Exception){}}
  static void Try(Action a){try{a();}catch(Exception ex){Debug.LogWarning("[RaceLab] Racer mode, putting things back: "+ex);}}
  // The game's own panels, icons and names over the city, as its own free camera hides them.
  static void Show(bool on){UIView.Show(on);NotificationManager.instance.NotificationsVisible=on;GameAreaManager.instance.BordersVisible=on;DistrictManager.instance.NamesVisible=on;PropManager.instance.MarkersVisible=on;GuideManager.instance.TutorialDisabled=!on;DisasterManager.instance.MarkersVisible=on;NetManager.instance.RoadNamesVisible=on;}

  static VehicleInfo Chosen(){VehicleInfo v=MyCar();if(v!=null)return v; /* (v21: one of the player's own: RacerModeForecourt.cs) */if(!string.IsNullOrEmpty(Model))v=PrefabCollection<VehicleInfo>.FindLoaded(Model);if(v==null&&!string.IsNullOrEmpty(PlayerDrive.Model))v=PrefabCollection<VehicleInfo>.FindLoaded(PlayerDrive.Model);if(v!=null&&v.m_generatedInfo!=null&&(v.m_vehicleType&VehicleInfo.VehicleType.Car)!=0)return v;
   VehicleInfo[] all=Cars();int best=-1;VehicleInfo b=null;foreach(VehicleInfo q in all){int s=Garage.ClassOf(q.name)*2+(Assets.CanRace(q.name)?1:0);if(s>best){best=s;b=q;}}return b;}
  static VehicleInfo[] Cars(){if(Assets.Loaded.Length==0)Assets.Refresh();return Assets.Loaded;}
  // The factory numbers of a car (no build on it): its type, and its own (CarBook).
  static RmSpec Stock(VehicleInfo v,bool cop){return CarBook.Stock(cop?CarBook.Duty(v):CarBook.Of(v),TypeOf(v,cop),SizeOf(v),Speed);}
  // The player's name in the lists: their citizen's, when they have one (PlayerCitizen.cs).
  internal static string PlayerName="You";
  static Vector3 SizeOf(VehicleInfo v){return v.m_generatedInfo!=null?v.m_generatedInfo.m_size:new Vector3(1.8f,1.4f,4.4f);}
  // (what the player says a car is comes first, then the car book)
  static CarType TypeOf(VehicleInfo v,bool cop){if(cop)return CarBook.LooksBike(v)?CarType.Bike:CarTypes.Of(v.name,SizeOf(v),Garage.ClassOf(v.name),true);CarFacts f=CarBook.Of(v);if(f==null)return CarTypes.Of(v.name,SizeOf(v),Garage.ClassOf(v.name));
   if(f.Bike||f.Type==CarType.Truck||f.Type==CarType.Van||!Garage.Assigned(v.name))return f.Type;switch(Garage.ClassOf(v.name)){case 1:return CarType.Tuner;case 2:return CarType.Muscle;case 3:return CarType.Exotic;default:return f.Type==CarType.Compact?CarType.Compact:CarType.Street;}}
  static Color Own(VehicleInfo v){return v.m_color0;} /* (as VehicleInfo.GetColor: also for a model with one colour) */
  static VehicleInfo policeCar;
  static VehicleInfo PoliceCar(){if(policeCar!=null)return policeCar;for(uint i=0;i<PrefabCollection<VehicleInfo>.LoadedCount();i++){VehicleInfo v=PrefabCollection<VehicleInfo>.GetLoaded(i);if(v!=null&&v.m_vehicleAI is PoliceCarAI&&v.m_class!=null&&v.m_class.m_level<ItemClass.Level.Level4&&v.m_vehicleType==VehicleInfo.VehicleType.Car&&v.m_generatedInfo!=null&&v.m_generatedInfo.m_size.z<7f&&!CarBook.LooksBike(v)){policeCar=v;break;}}return policeCar;}
  // v27: all of them, with what they are rated (as the player's are). Looked up when the player comes in.
  static List<VehicleInfo> forceCars;static readonly List<int> forceRated=new List<int>();
  static void Force_(){forceCars=null;forceRated.Clear();List<VehicleInfo> l=new List<VehicleInfo>();foreach(VehicleInfo v in CarBook.ScanDuty())if(v.m_class!=null&&v.m_class.m_level<ItemClass.Level.Level4&&v.m_generatedInfo!=null&&v.m_generatedInfo.m_size.z<7f&&!CarBook.LooksBike(v)){l.Add(v);forceRated.Add(RmTune.Rating(Stock(v,true)));}forceCars=l;}
  // The one that is sent for somebody wanted this much (6: the best they have).
  static VehicleInfo PoliceCar(int level){if(forceCars==null||forceCars.Count==0||forceCars[0]==null)Force_();if(!RmMore.On(Mo.CopCars)||forceCars.Count==0)return PoliceCar();if(level>5){int b=0;for(int i=1;i<forceCars.Count;i++)if(forceRated[i]>forceRated[b])b=i;return forceCars[b];}int k=RmPatrol.Pick(forceRated,level,rnd_.NextDouble());VehicleInfo v=k<0?null:forceCars[k];return v!=null?v:PoliceCar();}
  static readonly System.Random rnd_=new System.Random();
  int slots;
  Ride Make(VehicleInfo info,Color paint,Vector3 at,float yaw,string name,RmDriver ai,bool cop=false,RmBuild b=null){Ride r=new Ride{Info=info,Paint=paint,Name=name,Cop=cop,Slot=slots++%2000,B=b};r.C=new RmCar(SpecOf(info,cop,b),at,yaw);if(cop&&!RmMore.On(Mo.CopCars))r.C.S.Top*=1.04f;
   try{r.Body=Crumple.OwnNew(info);}catch(Exception){}rides.Add(r);return r;}
  void Free(Ride r){HandBack(r);PanelsFree(r);if(r.Glow!=null)Destroy(r.Glow.gameObject);if(r.Body!=null)Crumple.OwnEnd(r.Body);r.Glow=null;}
  void Drop(Ride r){Free(r);rides.Remove(r);field.Remove(r);cops.Remove(r);}

  // ================================================================== every frame
  XPad pad;bool hasPad;ushort prev;float orbitYaw,orbitPitch;Vector3 lastMouse;int view;bool lookBack;Vector3 safe;float safeYaw,safeAt,wet,tip,nudge;int errors;
  readonly List<RmDriver.Block> blocks=new List<RmDriver.Block>();
  void Update(){if(Mp.On)try{MatesFrame(Mathf.Min(Time.deltaTime,.1f));}catch(Exception ex){MateBad("this picture",ex);}try{if(!Mp.Coming)HuntTick();}catch(Exception ex){RmChased.Pending=null;if(errors++<5)Debug.LogError("[RaceLab] The saved chase: "+ex);}if(!On){if(after>0&&--after==0)Picture("after leaving");
    // a city camera with no valid position never comes right by itself, and a city saved like that opens black: put back
    if(Street.Active&&Time.frameCount%30==0){CameraController c=ToolsModifierControl.cameraController;if(c!=null&&c.enabled&&!CamOk(c)){CrashRecorder.Step("the city camera had no valid position: put back");Settle(c,RmMath.Ok(c.m_targetPosition)?c.m_targetPosition:Vector3.zero,0f,400f);}}
   bool ctrl=Plat.Ctrl&&(Input.GetKey(KeyCode.LeftShift)||Input.GetKey(KeyCode.RightShift));if(Street.Active&&ctrl&&Input.GetKeyDown(KeyCode.D)&&!UIView.HasInputFocus())Enter();
   if(!On){if(Loose){try{if(guiTodo!=null){Action a=guiTodo;guiTodo=null;a();}if(Loose)LooseFrame();}catch(Exception ex){if(looseErrors++<5)Debug.LogError("[RaceLab] Racer mode, the chase in the city: "+ex);if(looseErrors>50)EndLoose();}}return;}}
   try{if(guiTodo!=null){Action a=guiTodo;guiTodo=null;a();}if(On)Frame();}catch(Exception ex){if(errors++<5)Debug.LogError("[RaceLab] Racer mode: "+ex);if(errors>200){errors=0;Leave();Say2("Racer mode stopped after repeated errors (see the log).");}}}
  void Frame(){PadSetup.Tick();Pads.Look();if(cc!=null){if(cc.enabled)cc.enabled=false;cc.DisableFocusEffects();} /* (each frame: after a tunnel the game switches its blur on again, still set for the height the city was seen from) */
   bool modal=UIView.HasModalInput();bool turned=modal!=windowUp;if(turned){windowUp=modal;Show(modal);UIComponent w=modal?UIView.GetModalComponent():null;if(w!=null)w.Focus();} /* (such a window doesn't show itself while the panels are hidden: everything waited for an answer nobody could give) */RmInput i=Hands(modal||turned); /* (the key that closed it does nothing else) */bool halt=menu||garage||modal,still=Mp.On?garage:halt; /* (v35: with others in the city nothing stops for a menu; the car brakes and the world goes on) */if(Mp.On&&halt&&!garage)i=Hold();if(still!=wasStill){wasStill=still;looked=2;}if(looked>0&&--looked==0)Picture(still?"stopped":"driving again");SimulationManager sm=SimulationManager.instance;if(!Mp.On){if(sm.SimulationPaused!=still)sm.SimulationPaused=still;if(sm.SelectedSimulationSpeed!=1)sm.SelectedSimulationSpeed=1;}
   /* (v20: Unity's own clock is never stopped. With it stopped the first frame after the menu had no length, the car's place became 0/0, and the camera went with it) */Time.timeScale=still||Mp.On?1f:Mathf.MoveTowards(Mathf.Clamp(Time.timeScale,.1f,1f),me.C.Focused?.42f:1f,Time.unscaledDeltaTime*2.2f);
   if(still){if(Mp.On)me.C.V=Vector3.zero;LampsStep(Time.unscaledDeltaTime);pace.Stop();city.Prepare(0f);if(garage)GarageCamera();else Camera_(0f);sound.Tick(me.C,1e9f,.2f,1e9f,true);RmHorns.Quiet();return;}
   float dt=Mathf.Min(Time.deltaTime,.1f);if(!(dt>1e-5f)){Camera_(0f);return;}Pace();city.Focus=WatchFocus;city.Player=me.C;city.Prepare(dt);clock+=dt;
   pace.Mark(RmWork.Traffic);Traffic();Rules(dt);HookRules(dt);
   FolkBlocks(blocks);
   bool go=phase!=Phase.Count;int steps=Mathf.Clamp(Mathf.CeilToInt(dt*120f),1,14);float h=dt/steps;if(!go){i.Hand=true;if(i.Throttle<.5f)i.Throttle=0f;i.Nitro=false;i.Lean=false;}
   pace.Mark(RmWork.Minds);foreach(Ride r in rides)if(r!=me)r.In=Mind(r,dt,go);
   me.In=i;me.C.Hands=true;pace.Mark(RmWork.Steps);
   for(int k=0;k<steps;k++){me.C.Step(i,city,h);if((k&1)==1||k==steps-1){float g=(k&1)==1?2f*h:h;foreach(Ride r in rides){if(r!=me)r.C.Step(r.In,city,g);if(!r.C.Sane)Mend(r);}Bump();MateBump();}city.Coast(h);}
   for(int k=rides.Count-1;k>=0;k--)if(rides[k].Gone)Drop(rides[k]);
   pace.Mark(RmWork.Show);foreach(Ride r in rides)Wake(r,dt);
   foreach(Ride r in rides)After(r,dt);
   pace.Mark(RmWork.Keep);Keep(dt);Publish();pace.Mark(RmWork.People);Folk(dt);pace.Mark(RmWork.Camera);Camera_(dt);pace.Mark(RmWork.Screen);Sounds();Tricks(dt);Garages(dt);HookFrame(dt);Map();pace.Mark(RmWork.Others);}
  // A car whose numbers went bad is put back where it was last well, before it can touch another.
  int mended,looked;bool wasStill;
  void Mend(Ride r){if(mended++<10)CrashRecorder.Step("racer mode: a car's numbers went bad ("+r.Name+", dt "+Time.deltaTime+", scale "+Time.timeScale+", "+phase+")");
   if(r==me){RmStrip.PutBack(r.C,safe+Vector3.up*.3f,safeYaw);haveCam=false;shake=0f;}else if(!r.Cop&&(r.Pilot!=null||r.Ai!=null&&r.Ai.Path!=null&&!r.Ai.Chase))BackOn(r);else{r.C.Put(safe-Vector3.up*250f,0f);r.Gone=r.Cop;}}

  bool byPad;internal int keysFrom=-1; // the frame a menu, the map or a replay was closed in: the key that did it does nothing else (whoever closes one sets it)
  RmInput Hands(bool modal){RmInput i=new RmInput();hasPad=Pads.Read(out pad);ushort b=hasPad?pad.Buttons:(ushort)0,press=(ushort)(b&~prev);prev=b;byPad=hasPad&&PadInHand(byPad,Input.anyKeyDown,pad);
   bool typing=UIView.HasInputFocus()||GUIUtility.keyboardControl!=0&&menu;
   if(!garage&&!modal&&(!typing&&Input.GetKeyDown(KeyCode.Escape)||(press&0x10)!=0)){menu=!menu;if(!menu){Save();keysFrom=Time.frameCount;}}
   if(menu&&!modal&&MenuKeys(press,typing)){menu=false;Save();keysFrom=Time.frameCount;}
   if(Time.frameCount<=keysFrom){mute=b;nudge=0f;navNew=true;return i;}
   if(menu||garage||modal||menuUp){mute=b;nudge=0f;return i;}
   if(ResultKeys(press,ref i)||WatchKeys(press,ref i)){mute=b;return i;}b=Unmute(b);
   if(Input.GetKey(KeyCode.A)||Input.GetKey(KeyCode.LeftArrow))i.Steer-=1f;if(Input.GetKey(KeyCode.D)||Input.GetKey(KeyCode.RightArrow))i.Steer+=1f;if(Input.GetKey(KeyCode.W)||Input.GetKey(KeyCode.UpArrow))i.Throttle=1f;if(Input.GetKey(KeyCode.S)||Input.GetKey(KeyCode.DownArrow))i.Brake=1f;
   i.Hand=Input.GetKey(KeyCode.Space);i.Nitro=Input.GetKey(KeyCode.LeftShift)||Input.GetKey(KeyCode.RightShift);i.Lean=Input.GetKey(KeyCode.E);if(i.Lean){i.LeanX=i.Steer;i.LeanY=i.Brake>0f?-1f:me!=null&&!me.C.Grounded&&i.Throttle>0f?1f:0f;}lookBack=Input.GetKey(KeyCode.Q);bool own=Input.GetKeyDown(KeyCode.F),start=Input.GetKeyDown(KeyCode.Return)||Input.GetKeyDown(KeyCode.KeypadEnter),reset=Input.GetKeyDown(KeyCode.R);if(Input.GetKeyDown(KeyCode.C))view=RmViews.Next(view);if(Input.GetKeyDown(KeyCode.H))HudStep();
   if(Input.GetMouseButton(1)){Vector3 d=Input.mousePosition-lastMouse;orbitYaw+=d.x*.25f;orbitPitch=Mathf.Clamp(orbitPitch-d.y*.15f,-15f,50f);}else{orbitYaw=Mathf.MoveTowards(orbitYaw,0f,200f*Time.unscaledDeltaTime);orbitPitch=Mathf.MoveTowards(orbitPitch,0f,70f*Time.unscaledDeltaTime);}lastMouse=Input.mousePosition;
   if(hasPad){float lx=Stick(pad.LX),ly=Stick(pad.LY);if(lx!=0f)i.Steer=Mathf.Sign(lx)*Mathf.Pow(Math.Abs(lx),1.35f);if(pad.RT>15)i.Throttle=Math.Max(i.Throttle,pad.RT/255f);if(pad.LT>15)i.Brake=Math.Max(i.Brake,pad.LT/255f);
    if((b&XPad.A)!=0)i.Nitro=true;if((b&XPad.B)!=0)i.Hand=true;if((b&XPad.LB)!=0){i.Lean=true;i.LeanX=lx;i.LeanY=ly;}if((b&XPad.RB)!=0)lookBack=true;if((press&XPad.X)!=0)own=true;if((press&XPad.Y)!=0)view=RmViews.Next(view);if((press&XPad.Back)!=0)reset=true;if((press&XPad.A)!=0&&me.C.Speed<4f&&(AtGarage||At()!=null)){start=true;i.Nitro=false;}
    float rx=Stick(pad.RX),ry=Stick(pad.RY);if(Math.Abs(rx)>.1f)orbitYaw=rx*120f;if(Math.Abs(ry)>.1f)orbitPitch=Mathf.Clamp(-ry*25f,-15f,50f);}
   if(own&&phase!=Phase.Count&&me.C.UsePower())Power(me);if(reset&&phase!=Phase.Count)Reset(me,true);if(start&&AtGarage)OpenGarage();else if(start&&phase==Phase.Roam){RmEvent e=At();if(e!=null)StartRace(e);}else if(start&&phase==Phase.Done)asked=true;
   HookKeys(press,ref i);return i;}
  // Which one the player has in their hands, for the words on the screen: a controller only plugged in doesn't count.
  internal static bool PadInHand(bool was,bool key,XPad p){return p.Buttons!=0||p.LT>60||p.RT>60||Math.Abs((int)p.LX)>12000||Math.Abs((int)p.LY)>12000||Math.Abs((int)p.RX)>12000||Math.Abs((int)p.RY)>12000||was&&!key;}
  static float Stick(short v){float x=v/32767f;return Math.Abs(x)<.14f?0f:Mathf.Sign(x)*Mathf.Clamp01((Math.Abs(x)-.14f)/.84f);}

  // Racers against racers.
  void Bump(){for(int a=0;a<rides.Count;a++)for(int b=a+1;b<rides.Count;b++){RmCar p=rides[a].C,q=rides[b].C;Vector3 d=p.P-q.P;if(d.x*d.x+d.z*d.z>49f||Math.Abs(d.y)>1.6f)continue;RmContact c;if(!p.Box.Box(q.Box,out c))continue;float mp=p.S.Mass*(p.Ramming?6f:1f),mq=q.S.Mass*(q.Ramming?6f:1f),sum=mp+mq;Vector3 n=new Vector3(c.N.x,0f,c.N.y);p.P+=n*(c.Depth*mq/sum);q.P-=n*(c.Depth*mp/sum);
     float vn=Vector3.Dot(p.V-q.V,n);if(vn>=0f)continue;float j=-1.25f*vn*mp*mq/sum;p.V+=n*(j/mp);q.V-=n*(j/mq);Vector2 rp=c.At-RmMath.Flat(p.P),rq=c.At-RmMath.Flat(q.P);p.YawRate=Mathf.Clamp(p.YawRate+(rp.y*n.x-rp.x*n.z)*j/(mp*9f),-2.6f,2.6f);q.YawRate=Mathf.Clamp(q.YawRate-(rq.y*n.x-rq.x*n.z)*j/(mq*9f),-2.6f,2.6f);
     float s=-vn;if(s<1.2f)continue;Vector3 at=new Vector3(c.At.x,p.P.y+.55f,c.At.y);p.Hits.Add(new RmHit{At=at,N=n,Speed=s,Kind=1});q.Hits.Add(new RmHit{At=at,N=-n,Speed=s,Kind=1});if(s>5f){if(p.S.Power==RmPower.Ram)p.Fill(.07f);if(!p.Ramming)p.Damage=Math.Min(1f,p.Damage+(s-5f)*.003f*p.S.Frail);if(!q.Ramming)q.Damage=Math.Min(1f,q.Damage+(s-5f)*.003f*q.S.Frail);}
     Rub(rides[a],rides[b],s,n);}} // (RacerModePolice.cs)
  void Wake(Ride r,float dt){float gap=-1f,side=9f;foreach(Ride o in rides){if(o==r||o.Cop||r.Cop)continue;Vector3 d=o.C.P-r.C.P;if(d.sqrMagnitude>900f||Math.Abs(o.C.Roll)>.3f||Vector3.Dot(o.C.Forward,r.C.Forward)<.8f)continue;Vector3 f=r.C.Forward,t=r.C.Right;float g=Vector3.Dot(d,f)-o.C.S.Size.z*.5f-r.C.S.Size.z*.5f,s=Vector3.Dot(d,t);if(g>0f&&(gap<0f||g<gap)){gap=g;side=s;}}
   float was=r.C.DraftLeft;r.C.Wake(gap,side,dt);if(r==me&&On&&was<=0f&&r.C.DraftLeft>0f)Popup("SLIPSTREAM READY - NITRO!",1.6f,new Color(.5f,.85f,1f));}

  // ---- the player's own move ----
  void Power(Ride r){string n=r.C.S.Power==RmPower.Focus?"FOCUS":r.C.S.Power==RmPower.Ram?"RAM":"SHOCKWAVE";Popup(n,1f,Hue(r.C.S.Power));if(r.C.S.Power!=RmPower.Shock)return;shake=1f;sound.Hit(26f,0);Vector3 f=r.C.Forward;
   Shocked(r,-4f,70f,4f,.35f); /* (RacerModePolice.cs: before they are thrown) */
   foreach(RmMover m in new List<RmMover>(city.Close)){Vector3 d=m.P-r.C.P;float a=d.x*f.x+d.z*f.z,s=d.x*f.z-d.z*f.x;if(a<-4f||a>70f||Math.Abs(s)>4f+a*.35f||m.Fixed||m.Mass>12000f||RmHooks.Taken(m))continue;float g=1f-a/90f;Vector3 way=(new Vector3(f.z,0f,-f.x)*(s>=0f?1f:-1f)*8f+f*5f+Vector3.up*5.5f)*g;city.Throw(m,m.V,m.P+Vector3.up*.3f,way*m.Mass);}
   foreach(Ride o in rides){if(o==r)continue;Vector3 d=o.C.P-r.C.P;float a=d.x*f.x+d.z*f.z,s=d.x*f.z-d.z*f.x;if(a<0f||a>55f||Math.Abs(s)>4f+a*.3f)continue;o.C.V*=.6f;o.C.V+=new Vector3(f.z,0f,-f.x)*((s>=0f?1f:-1f)*5f);o.C.YawRate+=s>=0f?1.6f:-1.6f;}
   if(RaceFx.Me!=null)for(int k=0;k<40;k++){float a=(k/39f-.5f)*1.5f;Vector3 w=RmMath.Axis(Vector3.up,a)*f;RaceFx.Me.RmSmoke(r.C.P+w*3f+Vector3.up*.6f,r.C.V+w*34f,1.8f,.7f,new Color(.9f,.95f,1f,.5f),1f,.3f);}}
  static Color Hue(RmPower p){return p==RmPower.Focus?new Color(.55f,.7f,1f):p==RmPower.Ram?new Color(1f,.4f,.3f):new Color(1f,.8f,.35f);}
  static readonly string[] PowerNames={"FOCUS","RAM","SHOCKWAVE"};

  // ---- being told what was hit ----
  bool HitCar(RmCar car,RmMover m,float speed,Vector3 push){if(me!=null&&car==me.C)Struck(car,speed);return HitBy(car,m,speed,push);} // (what the police make of it: RacerModePolice.cs)
  // (Struck, HitThing, Broken: RacerModeTricks.cs)

  // ---- keeping the player on the road ----
  void Keep(float dt){RmCar c=me.C;if(c.Grounded&&(c.Surface>.99f||Math.Abs(c.Surface-RmLine.Gravel)<.003f)&&(current==null||race==null||current.Own==null)&&(safeAt-=dt)<=0f){Vector3 p;float y;if(c.Up.y>.9f&&city.Snap(c.P,40f,c.V.sqrMagnitude>4f?c.V:c.Forward,out p,out y)&&(p-c.P).sqrMagnitude<20f*20f&&Math.Abs(p.y-c.P.y)<3f){safe=p;safeYaw=y;}safeAt=.7f;}
   float water=TerrainManager.instance.WaterLevel(RmMath.Flat(c.P));wet=water>c.P.y+1f&&water>TerrainManager.instance.SampleDetailHeightSmooth(c.P)+.4f?wet+dt:0f;if(wet>1.1f||c.P.y<-250f||c.AirTime>9f){Reset(me,false);Popup(wet>0f?"IN THE WATER":"BACK ON THE ROAD",1.6f,new Color(.6f,.8f,1f));wet=0f;}
   if(Math.Abs(c.P.x)>8500f||Math.Abs(c.P.z)>8500f)Reset(me,false);
   // a shot of nitro comes back with driving
   c.Refill(1f/20f,dt);
   // people step aside
   if((dodge-=dt)<=0f){dodge=.16f;foreach(Ride r in rides){if((r.C.P-c.P).sqrMagnitude>150f*150f||!r.C.Grounded)continue;Vector3 p=r.C.P,v=r.C.V;SimulationManager.instance.AddAction(delegate{RmHooks.Dodge(p,v);});}}
   ClearParted(false);
   float terr=TerrainManager.instance.SampleDetailHeightSmooth(c.P);bool under=terr>c.P.y+4.5f;tunnelFor=under==tunnel?0f:tunnelFor+dt;if(tunnelFor>.15f){tunnel=under;tunnelFor=0f;if(On)InfoManager.instance.SetCurrentMode(under?InfoManager.InfoMode.Underground:InfoManager.InfoMode.None,InfoManager.SubInfoMode.Default);}}
  float dodge,tunnelFor;bool tunnel;
  void Reset(Ride r,bool asked){Vector3 p=safe;float y=safeYaw;if(asked){Vector3 q;float z;if(OwnSpot(r.C.P,out q,out z)){p=q;y=z;}else if(city.Snap(r.C.P,60f,r.C.Forward,out q,out z,tunnel&&r==me)){p=q;y=z;}}RmStrip.PutBack(r.C,p+Vector3.up*.3f,y);haveCam=false;}
  void Publish(){RmHooks.Seen[] s=new RmHooks.Seen[rides.Count+MatesOut];MatesSeen(s,rides.Count);for(int k=0;k<rides.Count;k++){RmCar c=rides[k].C;s[k]=new RmHooks.Seen{P=c.P,V=c.V,F=c.Forward,W=c.YawRate,Half=c.S.Size.x*.5f,Long=c.S.Size.z*.5f};}RmHooks.Racers=s;Lying();}
  // v34: what the traffic may steer round: cars that were thrown and have come to rest, and racers that stand.
  float lyingAt;static readonly List<LaneThing> lying=new List<LaneThing>();
  void Lying(){if(Time.unscaledTime<lyingAt&&Time.unscaledTime>lyingAt-1f)return;lyingAt=Time.unscaledTime+.25f;lying.Clear();city.Down(lying);foreach(Ride r in rides)if(r.C.V.sqrMagnitude<.5f)lying.Add(new LaneThing{P=r.C.P,F=r.C.Forward,Half=r.C.S.Size.x*.5f,Long=r.C.S.Size.z*.5f});if(lying.Count>0||RoadRound.Mode.Length>0)RoadRound.Mode=lying.ToArray();}

  void Sounds(){float near=1e9f,rpm=.4f,cop=1e9f;Ride by=null,law=null;foreach(Ride r in rides){if(r==me)continue;float d=(r.C.P-me.C.P).magnitude;if(d<near){near=d;rpm=r.C.Rpm;by=r;}if(r.Siren&&d<cop){cop=d;law=r;}}NoiseBefore(by,law);sound.Voice(VoiceOf(me),by!=null?VoiceOf(by):EngineVoice.Four,Time.unscaledDeltaTime);sound.Off=me.Off;sound.Tick(me.C,near,rpm,cop,false);}
  static EngineVoice VoiceOf(Ride r){return RmMore.On(Mo.Voices)?EngineSwap.Voice(EngineOf(r),OwnVoice(r)):EngineVoice.Four;}
  static EngineVoice OwnVoice(Ride r){CarFacts f=CarBook.Of(r.Info);return EngineSound.Of(r.C.S.Type,f!=null?f.Kind:CarKind.Tuner,f!=null,SpotsOf(r).Electric);}

  // ---- the player's choices ----
  static string file{get{return Plat.Data("RaceLabRacer.cfg");}}
  internal static void Read(){if(read)return;read=true;try{if(!File.Exists(file))return;foreach(string l in File.ReadAllLines(file)){int e=l.IndexOf('=');if(e<1)continue;string k=l.Substring(0,e),v=l.Substring(e+1);float f;bool num=float.TryParse(v,System.Globalization.NumberStyles.Float,System.Globalization.CultureInfo.InvariantCulture,out f)&&RmMath.Ok(f);
     if(k=="people")People=v=="1";
     switch(k){case "car":Model=v;break;case "paint":if(num)oldPaint=(int)f;break;case "rivals":if(num)Rivals=Mathf.Clamp((int)f,0,7);break;case "skill":if(num)Skill=Mathf.Clamp01(f);break;case "speed":if(num)Speed=Mathf.Clamp(f,.7f,1.3f);break;case "police":Police=v=="1";break;case "mph":Mph=v=="1";break;case "skins":if(num)CarSkin.Mode=Mathf.Clamp((int)f,0,2);break;case "bars":Bars=v=="1";if(!Bars)HudMode=2;break;case "sound":if(num)RmSound.Volume=Mathf.Clamp01(f);break;case "wins":if(num)Wins=(int)f;break;case "races":if(num)Races=(int)f;break;case "fx":FxQ.Parse(v);break;default:if(num&&!BrainSetting(k,f)&&!RmMore.Read(k,f))ScreenSetting(k,f);break;}}}catch(Exception ex){Debug.LogWarning("[RaceLab] Racer mode settings: "+ex.Message);}}
  internal static void Save(){try{System.Globalization.CultureInfo c=System.Globalization.CultureInfo.InvariantCulture;List<string> l=new List<string>{"car="+Model,"rivals="+Rivals,"skill="+Skill.ToString(c),"speed="+Speed.ToString(c),"police="+(Police?1:0),"people="+(People?1:0),"mph="+(Mph?1:0),"bars="+(Bars?1:0),"sound="+RmSound.Volume.ToString(c),"wins="+Wins,"races="+Races,"skins="+CarSkin.Mode,"hud="+HudMode,"hudsize="+HudSize.ToString(c),"hudtone="+RmNeon.Which,"start="+(StartAtCar?1:0),"top="+StreetControls.TopHidden,"fx="+FxQ.Text,"cuts="+(CutsOn?1:0),"match="+(MatchOn?1:0),"brakeline="+(LineOn?1:0),"weave="+(RmPilot.WeaveOn?1:0),"alleys="+(AlleysOn?1:0),"tactics="+(RmPilot.TacticsOn?1:0)};RmMore.Write(l);SafeFile.Lines(file,l.ToArray());}catch(Exception ex){Debug.LogWarning("[RaceLab] Racer mode settings: "+ex.Message);}}
 }
}
