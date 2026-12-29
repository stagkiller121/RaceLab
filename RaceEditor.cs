using System;
using System.Collections.Generic;
using ColossalFramework.Math;
using ColossalFramework.UI;
using UnityEngine;
namespace CitiesStreetRacing {
 // The Race maker (v9 2026-10-31: was the Street Race Editor; user: "call the editor "Race maker", because the mod can
 // also be used to make fun custom races for the player's enjoyment"). (v6 2026-10-30; redone the same day: user: "make the panel, text, and just the entire UI for it and
 // the editor better and more UI friendly and easier to read ... show how the racers stand at the beginning ... a
 // pointer ... which way the racers are facing along with the starting line ... a silhouette of cars ... a few
 // different ways that the cars can be positioned ... generate them and call them 'Racer' ... the editor checkpoints
 // ... a super cool look flare arrow").
 //  - New route, step by step: 1) click a road for the start, 2) aim the grid (the arrow follows the mouse along the
 //    road; click to keep it), pick how the racers line up (the silhouettes on the road show it), 3) click roads for
 //    checkpoints; "Finish" makes a sprint ending at the last one, clicking the start again closes a circuit.
 //  - Radius race: click and drag a circle over the roads; every race there gets a fresh random route.
 //  - Test race: generated racers named "Racer 1", "Racer 2" ... line up on the route's grid and race once (or drivers
 //    from traffic, the only ones police can chase).
 // Routes show on the roads (RaceOverlay.cs) and with flags, flares and numbers on screen; clicking a race meet's flag in
 // the city shows 1st / 2nd / 3rd over the cars racing from it.
 public enum EditMode {None,PlaceMeet,AimStart,PlaceCheckpoints,DragCircle}
 public sealed class RaceTool:ToolBase {
  internal static Vector3 Hover;internal static bool HoverHit;
  protected override void OnToolUpdate(){base.OnToolUpdate();Camera cam=Camera.main;HoverHit=false;if(cam==null||UIView.IsInsideUI()||RaceEditor.OverWindow)return;
   // v9 (user: "Make sure the race maker is also capable of adding checkpoints to bridges and underbridges"): roads are hit
   // too, so a click lands on the road under the mouse, a bridge deck or an elevated road included; with Shift held only
   // the ground is hit, for the road beneath a bridge
   RaycastInput input=new RaycastInput(cam.ScreenPointToRay(Input.mousePosition),10000f);
   if(!Input.GetKey(KeyCode.LeftShift)&&!Input.GetKey(KeyCode.RightShift)){input.m_netService=new RaycastService(ItemClass.Service.Road,ItemClass.SubService.None,ItemClass.Layer.Default);input.m_ignoreSegmentFlags=NetSegment.Flags.None;input.m_ignoreNodeFlags=NetNode.Flags.None;}
   RaycastOutput o;if(RayCast(input,out o)){Hover=o.m_hitPos;HoverHit=true;if(RaceEditor.Mode==EditMode.AimStart)RaceEditor.AimAt(Hover);}}
  protected override void OnToolGUI(Event e){
   if(e.type==EventType.KeyDown&&e.keyCode==KeyCode.Escape||e.type==EventType.MouseDown&&e.button==1){RaceEditor.Cancel();e.Use();return;}
   if(UIView.IsInsideUI()||RaceEditor.OverWindow||!HoverHit)return;
   if(e.type==EventType.MouseDown&&e.button==0){RaceEditor.Click(Hover);e.Use();}
   else if(e.type==EventType.MouseDrag&&e.button==0){RaceEditor.Drag(Hover);e.Use();}
   else if(e.type==EventType.MouseUp&&e.button==0){RaceEditor.Release(Hover);e.Use();}}
  protected override void OnDisable(){base.OnDisable();if(RaceEditor.Mode!=EditMode.None)RaceEditor.Cancel();}
 }

 public sealed class RaceEditor:MonoBehaviour {
  public static volatile int Arrows; // checkpoint arrows: 0 straight at the next checkpoint, 1 the racers' path there, 2 both (v9)
  public static volatile bool Open;public static int TestRacers=6;public static bool TestAnyCar,TestGenerated=true;public static int TestPoliceMode,TestChaseHeat=2,TestChaseUnits=2;public static volatile bool PoliceView=true;public static EditMode Mode;public static Track Draft;public static int Selected;public static bool ShowAll;
  public static GridFormation NewFormation=GridFormation.Staggered;
  public const int MaxRacers=100; // v13 (user: "Increase the amount of racers allowed in the race maker to 100"; was 10)
  // v13: which section the Race maker races for (0 illegal street racing: police, illegal formats; 1 legal: no police,
  // no speed cameras, legal formats); each section's format and the legal rolling start
  public static volatile int Section=1;public static int FormatIllegal,FormatLegal;public static bool Rolling;
  public static readonly HeatFormat[] IllegalFormats={HeatFormat.Race,HeatFormat.Duel,HeatFormat.PinkSlip,HeatFormat.Outrun,HeatFormat.Elimination,HeatFormat.Challenge,HeatFormat.Handicap};
  public static readonly string[] IllegalNames={"Race","Duel","Pink slips","Outrun","Elimination","Blacklist challenge","Handicap start"};
  public static readonly HeatFormat[] LegalFormats={HeatFormat.Race,HeatFormat.TimeAttack,HeatFormat.Drift,HeatFormat.Team,HeatFormat.Elimination,HeatFormat.Handicap,HeatFormat.Joker};
  public static readonly string[] LegalNames={"Race","Time attack","Drift battle","Team race","Elimination","Handicap start","Joker lap"};
  public static void OpenFor(int section){Section=Mathf.Clamp(section,0,1);Open=true;}
  const string HandicapHint="The slowest car leaves first, the fastest last, so that they all come to the finish together.";
  static HeatFormat FormatOf(int section){return section==0?IllegalFormats[Mathf.Clamp(FormatIllegal,0,IllegalFormats.Length-1)]:LegalFormats[Mathf.Clamp(FormatLegal,0,LegalFormats.Length-1)];}
  static bool TwoCars(HeatFormat f){return f==HeatFormat.Duel||f==HeatFormat.PinkSlip||f==HeatFormat.Outrun||f==HeatFormat.Challenge;}
  // A section's own options (the panel's Race maker tab and the window's Race tab): an illegal race's format and the
  // police; a legal race's format and a rolling start.
  // v13 the player in the race: a car (any model, or random), its numbers (as rolled, or the sliders), where on the grid
  static VehicleInfo[] carList;static readonly CarPicker picker=new CarPicker();
  // (the numbers' words only while the controls are shown)
  internal static string PlayerLine(){return PlayerDrive.Join&&PlayerLife.Ready?"on: "+(PlayerDrive.Model.Length>0?Nice(PlayerDrive.Model):"a random car"):"off";}
  internal static void Player(float w){if(!PlayerLife.Ready){Ui.Hint("To drive yourself you need a citizen with a home first.");if(Ui.Button(Ic.People,"Make or choose one",null,34f))PlayerLife.Begin();return;}PlayerDrive.Join=Ui.Switch(PlayerDrive.Join,"Drive one of the cars yourself","One place on the grid is yours. Keyboard: W/S/A/D, Shift nitro, E handbrake, C camera, Q look back, R reset; the mouse looks round (right button) and zooms. Or a controller ("+(Plat.Os==Plat.Windows?"an Xbox pad; a PS4/PS5 pad through Steam Input or DS4Windows":"an Xbox or PlayStation pad")+"). A racing game's chase camera follows you; the game's camera comes back after the race.");
   if(!PlayerDrive.Join)return;
   if(Pads.ByButtons){ // v18: a pad read through Unity's buttons (Mac): the player can press their own
    if(PadSetup.Running){GUILayout.BeginHorizontal();GUILayout.Label("Press the button for: "+PadSetup.Asking,Ui.Bold);if(GUILayout.Button("Cancel",Ui.Ghost,GUILayout.ExpandWidth(false)))PadSetup.Cancel();GUILayout.EndHorizontal();}
    else{GUILayout.Label("Controller: "+Pads.Help+". Wrong buttons? Set up your own.",Ui.Muted);GUILayout.BeginHorizontal();if(GUILayout.Button("Set up controller buttons",Ui.Ghost,GUILayout.ExpandWidth(false)))PadSetup.Begin();if(UnityPad.Custom&&GUILayout.Button("Back to the standard buttons",Ui.Ghost,GUILayout.ExpandWidth(false)))UnityPad.UseLayout();GUILayout.EndHorizontal();}}
   if(carList==null){List<VehicleInfo> l=new List<VehicleInfo>();for(uint i=0;i<PrefabCollection<VehicleInfo>.LoadedCount();i++){VehicleInfo v=PrefabCollection<VehicleInfo>.GetLoaded(i);if(v!=null&&v.m_vehicleType==VehicleInfo.VehicleType.Car&&v.m_vehicleAI is PassengerCarAI)l.Add(v);}l.Sort((a,b)=>string.Compare(Nice(a.name),Nice(b.name),StringComparison.OrdinalIgnoreCase));carList=l.ToArray();}
   GUILayout.BeginHorizontal();GUILayout.Label("Your car: "+(PlayerDrive.Model.Length>0?Nice(PlayerDrive.Model):"a random one"),Ui.Bold);GUILayout.FlexibleSpace();GUI.enabled=PlayerDrive.Model.Length>0;if(Ui.Button(Ic.Refresh,"Random",Ui.Ghost,26f,true))PlayerDrive.Model="";GUI.enabled=true;GUILayout.EndHorizontal();
   PlayerDrive.Model=picker.Draw(carList,PlayerDrive.Model,w);
   GUILayout.Label("How it drives",Ui.Bold);int own=Ui.Tabs(GarageDrive.On?2:PlayerDrive.Custom?1:0,new[]{"As any racer's","My own numbers","My garage build"});PlayerDrive.Custom=own==1;GarageDrive.On=own==2;
   if(PlayerDrive.Custom){PlayerDrive.Accel=Ui.Slider("Acceleration",PlayerDrive.Accel,0f,1f,Mathf.RoundToInt(PlayerDrive.Accel*100f)+"%");PlayerDrive.Top=Ui.Slider("Top speed",PlayerDrive.Top,0f,1f,Mathf.RoundToInt(Mathf.Lerp(RacerRules.MinTop+3f,RacerRules.MaxTop-2f,PlayerDrive.Top)/CarSetup.StepSecondsRef*3.6f*CarSetup.TopScale)+" km/h");
    PlayerDrive.Handling=Ui.Slider("Handling (grip)",PlayerDrive.Handling,0f,1f,Mathf.RoundToInt(PlayerDrive.Handling*100f)+"%","Low: a loose, drifty car; high: planted, grippy tyres.");PlayerDrive.Brakes=Ui.Slider("Braking",PlayerDrive.Brakes,0f,1f,Mathf.RoundToInt(PlayerDrive.Brakes*100f)+"%");
    PlayerDrive.Suspension=Ui.Slider("Suspension",PlayerDrive.Suspension,0f,1f,PlayerDrive.Suspension<.34f?"soft":PlayerDrive.Suspension<.67f?"medium":"stiff");PlayerDrive.Weight=Ui.Slider("Weight",PlayerDrive.Weight,0f,1f,Mathf.RoundToInt(Mathf.Lerp(75f,135f,PlayerDrive.Weight))+"% of the car's own","Heavier: the same engine and brakes pull and stop it slower.");}
   else if(GarageDrive.On)GarageShop.Choice();else Ui.Hint("Rolled like any racer's of your car's kind: every race a new set.");
   GUILayout.Label("Start from",Ui.Bold);PlayerDrive.Slot=Ui.Tabs(PlayerDrive.Slot,new[]{"Pole","Middle","Back"});
   if(!TestGenerated)Ui.Hint("While you race yourself, the other cars are made for the race too, not called from traffic.");}
  static string Nice(string model){return CarPicker.Nice(model);}
  // The set-up in a few words, for the folded heading.
  internal static string SetupLine(int section){HeatFormat f=FormatOf(section);return PanelText.Setup(TwoCars(f)?2:TestRacers,section==0?IllegalNames[Mathf.Clamp(FormatIllegal,0,IllegalNames.Length-1)]:LegalNames[Mathf.Clamp(FormatLegal,0,LegalNames.Length-1)],section==0?TestPoliceMode:-1,section==1&&Rolling);}
  // Who races, in what kind of race, and the police or the start: the same in the panel and in the window.
  internal static void Setup(int section,float w){bool two=Ui.BeginCols(w);float cw=Ui.ColWidth(w,two);Who(section,cw);Ui.NextCol(two);Options(section,cw,false);Ui.EndCols(two);}
  static void Who(int section,float w){Ui.Section("Who races",Ic.People);
   TestRacers=Ui.IntSlider("Racers",TestRacers,2,MaxRacers,TwoCars(FormatOf(section))?TestRacers+" (2 in this kind of race)":TestRacers.ToString(),"A big grid stretches far back from the start line: about 4 m a car when staggered. Side by side packs a wide road tightest. Drivers from traffic: as many as drive near the route.",6);
   TestGenerated=Ui.Tabs(TestGenerated?0:1,new[]{"Made for the race","Drivers from traffic"})==0;
   Ui.Hint(TestGenerated?"New cars, named Racer 1, Racer 2 ..., on the grid at once and gone after the race.":"The nearest cars in traffic drive to the grid. Caught by the police, their drivers are arrested.");
   Ui.Section("Their cars",Ic.Car);TestAnyCar=Ui.Tabs(TestAnyCar?1:0,new[]{"The ones I chose","Any car"})==1;
   if(TestAnyCar)Ui.Hint("Every private car model in the game can race.");else{GUILayout.Label("More racers than chosen models",Ui.Bold);Meetups.FillRandom=Ui.Tabs(Meetups.FillRandom?1:0,new[]{"Use mine again","Add random cars"})==1;if(Ui.Button(Ic.Car,"Choose the cars",null,30f))GarageWindow.Open=true;}}
  static void Options(int section,float w,bool inWindow){
   if(section==0){Ui.Section("Kind of race",Ic.Flag);FormatIllegal=Ui.Tabs(FormatIllegal,IllegalNames);HeatFormat f=FormatOf(0);
    Ui.Hint(f==HeatFormat.Race?"Everyone for themselves to the finish.":f==HeatFormat.Duel?"Two racers, one on one (the grid is cut to two).":f==HeatFormat.PinkSlip?"Two racers race for their cars: the loser's car is towed off.":f==HeatFormat.Outrun?"Two racers: whoever gets 250 m clear wins, or the first to the finish.":f==HeatFormat.Elimination?"On a circuit the last car is out at the end of each lap.":f==HeatFormat.Handicap?HandicapHint:"Two racers: a challenger takes on the highest Blacklist racer on the grid.");
    Ui.Section("How they race",Ic.Car);StreetBook.On=Ui.Switch(StreetBook.On,"Street racer rules","The race stays close around you: whoever gets too far ahead eases off, whoever falls too far behind gets full power, each by his own place in the pack. And every racer has habits: some block, ram, spin you round or slipstream you. Off: they drive like the racers in legal races.");
    if(StreetBook.On)StreetBook.Adapt=Ui.Switch(StreetBook.Adapt,"They learn how good you are","Harder after you win, easier after you lose twice. Racer mode uses this too.");
    Ui.Section("Police",Ic.Siren);TestPoliceMode=Ui.Tabs(TestPoliceMode,new[]{"No police","They may show up","On their tail"});
    Ui.Hint(TestPoliceMode==0?"Nobody calls them and no patrol notices.":TestPoliceMode==1?"As at any race: a patrol may spot it, or a witness may report it.":"They chase every racer from the start. The cars are patrols nearby, or come from the nearest police stations with one to spare: no station, no police.");
    if(TestPoliceMode==2){TestChaseHeat=Ui.IntSlider("Starting heat",TestChaseHeat,1,5,TestChaseHeat.ToString(),"Each level brings one more car. From 2: roadblocks, spike strips and the helicopter, if they are on in Police (the helicopter needs a police helicopter depot with one free).");TestChaseUnits=Ui.IntSlider("Police cars on each racer",TestChaseUnits,1,4,TestChaseUnits.ToString());}
    if(TestPoliceMode>0){if(TestGenerated)Ui.Hint("Racers made for the race have no driver to arrest: caught, their car is impounded.");
     PoliceView=Ui.Switch(PoliceView,"Show what the police are doing","Each unit's job over its car with a line to where it's going, roadblocks, and where a lost racer was last seen. Sight, escape time, spikes, the helicopter and PIT manoeuvres are on the Police page.");}}
   else{Ui.Section("Kind of race",Ic.Flag);FormatLegal=Ui.Tabs(FormatLegal,LegalNames);HeatFormat f=FormatOf(1);
    Ui.Hint(f==HeatFormat.Race?"A sanctioned race to the finish.":f==HeatFormat.TimeAttack?"They start 6 seconds apart: the fastest time wins.":f==HeatFormat.Drift?"Every car sideways: drift points decide it.":f==HeatFormat.Team?"Two teams: the team-mates cover for each other and never bump.":f==HeatFormat.Handicap?HandicapHint:f==HeatFormat.Joker?"A circuit of two laps or more with one marked shortcut over the grass: everybody takes it once, on the lap he likes. Forgotten, or taken again: 5 seconds.":"On a circuit the last car is out at the end of each lap.");
    Rolling=Ui.Switch(Rolling,"Rolling start (circuits)","Behind the pace speed until the green flag, then racing.");
    Ui.Section("Roads",Ic.Flag);RoadClosure.On=Ui.Switch(RoadClosure.On,"Close the roads","The whole course is closed from the line-up until the last car is in: barriers along both sides and across every side street, and traffic takes another way. Buses and trams wait at the barriers. Only fire engines, ambulances and police on a call may pass.");
    if(RoadClosure.On){ProTrack.On=Ui.Switch(ProTrack.On,"Curbs and barriers","Red and white curbs and a connected barrier along the whole course, so that nobody leaves it: from the Race Day expansion when you have it, else striped ones of our own. Parked cars are towed off the course.");
     ProTrack.Crowd=Ui.Switch(ProTrack.Crowd,"Spectators along the track","People who live near the course walk over, stand behind the barriers and cheer when the cars pass.");
     ProTrack.Auto=Ui.Switch(ProTrack.Auto,"Professional races in the city","About one in four of the city's own race meets is a professional one: closed roads, barriers and spectators, and no trouble with the police.");}
    }}
  // The last race's set-up, kept between games (at the end of the panel's own settings file).
  public static void Write(System.IO.BinaryWriter w){w.Write(TestRacers);w.Write(TestGenerated);w.Write(TestAnyCar);w.Write(TestPoliceMode);w.Write(TestChaseHeat);w.Write(TestChaseUnits);w.Write(PoliceView);w.Write((int)NewFormation);w.Write(ShowAll);
   w.Write(PlayerDrive.Model??"");w.Write(PlayerDrive.Custom);w.Write(PlayerDrive.Slot);foreach(float v in new[]{PlayerDrive.Accel,PlayerDrive.Top,PlayerDrive.Handling,PlayerDrive.Brakes,PlayerDrive.Suspension,PlayerDrive.Weight})w.Write(v);w.Write(GarageDrive.On);}
  public static void Read(System.IO.BinaryReader r){TestRacers=Mathf.Clamp(r.ReadInt32(),2,MaxRacers);TestGenerated=r.ReadBoolean();TestAnyCar=r.ReadBoolean();TestPoliceMode=Mathf.Clamp(r.ReadInt32(),0,2);TestChaseHeat=Mathf.Clamp(r.ReadInt32(),1,5);TestChaseUnits=Mathf.Clamp(r.ReadInt32(),1,4);PoliceView=r.ReadBoolean();NewFormation=(GridFormation)Mathf.Clamp(r.ReadInt32(),0,4);ShowAll=r.ReadBoolean();
   PlayerDrive.Model=r.ReadString();PlayerDrive.Custom=r.ReadBoolean();PlayerDrive.Slot=Mathf.Clamp(r.ReadInt32(),0,2);float[] v=new float[6];for(int i=0;i<6;i++)v[i]=CityDrama.Rules.Clamp(r.ReadSingle(),0f,1f,.6f);PlayerDrive.Accel=v[0];PlayerDrive.Top=v[1];PlayerDrive.Handling=v[2];PlayerDrive.Brakes=v[3];PlayerDrive.Suspension=v[4];PlayerDrive.Weight=v[5];if(r.BaseStream.Position<r.BaseStream.Length)GarageDrive.On=r.ReadBoolean();}
  // Race a route for a section (the panel's Race now, the window's).
  public static void RaceOn(Track t,int section){Section=Mathf.Clamp(section,0,1);int tid=t.Id;HeatFormat f=FormatOf(Section);int n=TwoCars(f)?2:TestRacers;bool any=TestAnyCar,pol=Section==0&&TestPoliceMode>0,gen=TestGenerated||PlayerDrive.Join; /* (the player's car is made for the race) */Arm(f);Selected=t.Id;
   SimulationManager.instance.AddAction(delegate{Meetups.StartTest(tid,n,any,pol,gen);});
   status=(Section==0?"Illegal":"Legal")+" race ("+(Section==0?IllegalNames[FormatIllegal]:LegalNames[FormatLegal]).ToLowerInvariant()+") on \""+t.Name+"\": "+n+(gen?" racers made for it":" drivers from traffic")+" to the grid.";Ui.Toast("Off to the grid on "+(t.Name.Length>0?t.Name:"the route"));GoTo(t,true);}
  // What the next Race maker race is: its format, a rolling start, legal or not, the police test.
  static void Arm(HeatFormat f){Meetups.ChaseStart=Section==0&&TestPoliceMode==2;Meetups.ChaseHeat=TestChaseHeat;Meetups.ChaseUnits=TestChaseUnits;Meetups.TestFormat=(int)f;Meetups.TestRolling=Section==1&&Rolling;Meetups.TestLegal=Section==1;}
  public static bool Dragging;public static Vector3 DragCenter;public static float DragRadius;
  // aiming the grid: where it stands and faces now, the road's direction there, a one-way street running the other way
  public static GridSpot Aim;static Vector3 aimRoad;static bool oneWay;
  static string status="";static ToolBase previousTool;static RaceEditor instance;
  UiWindow window;int tab;Vector2 scroll;float saveAt;
  static readonly HashSet<int> shownMeets=new HashSet<int>();
  Texture2D flare;
  readonly List<Light> lights=new List<Light>();
  public static bool OverWindow{get{return instance!=null&&Open&&instance.window!=null&&instance.window.Over;}}
  void Awake(){instance=this;}
  void OnDestroy(){if(instance==this)instance=null;if(saveAt>0f)Street.Save();carList=null;CarPicker.Forget();shownMeets.Clear();if(flare!=null)Destroy(flare); /* (another city has other cars) */foreach(Light l in lights)if(l!=null)Destroy(l.gameObject);lights.Clear();StopTool();}

  // ---- editing (Unity thread) ----
  public static void BeginRoute(){Draft=new Track{Kind=TrackKind.Sprint,Formation=NewFormation};Mode=EditMode.PlaceMeet;status="Step 1 of 3: click a road where the race starts (a bridge works too; hold Shift for the road under one).";Open=true;StartTool();}
  public static void BeginRadius(){Draft=null;Mode=EditMode.DragCircle;Dragging=false;status="Click and drag a circle over the roads to race on.";Open=true;StartTool();}
  public static void Cancel(){Mode=EditMode.None;Draft=null;Dragging=false;status="Cancelled.";StopTool();}
  internal static void Click(Vector3 at){
   switch(Mode){
    case EditMode.PlaceMeet:{Vector3 p,dir;float half;ushort seg;if(!Tracks.Snap(at,TrackRules.SnapRange,out p,out dir,out half,out seg)){status="No road there. Click closer to a road (dirt roads work too).";return;}
     Draft.Meet=p;aimRoad=dir;Aim=RaceArt.Spot(p,dir,p);CheckOneWay();Mode=EditMode.AimStart;
     status="Step 2 of 3: point the grid the way the racers go (the arrow follows your mouse along the road), then click to keep it.";return;}
    case EditMode.AimStart:ConfirmAim();return;
    case EditMode.PlaceCheckpoints:{
     Vector3 flat=at-Draft.Meet;flat.y=0;
     if(flat.magnitude<TrackRules.CloseLoop){if(Draft.Points.Count<2){status="A circuit needs at least two checkpoints before you close it at the start.";return;}Draft.Kind=TrackKind.Circuit;Save("Circuit saved: "+Draft.Points.Count+" checkpoints, "+Draft.Laps+" laps. Racers lap back through the start line.");return;}
     if(Draft.Points.Count>=TrackRules.MaxPoints){status="That is the most checkpoints a route can have. Press Finish.";return;}
     Vector3 p,dir;float half;ushort seg;if(!Tracks.Snap(at,TrackRules.SnapRange,out p,out dir,out half,out seg)){status="No road there. Click closer to a road.";return;}
     Draft.Points.Add(p);status="Checkpoint "+Draft.Points.Count+" set"+(p.y-TerrainManager.instance.SampleRawHeightSmooth(p)>4f?" on the bridge":"")+". Keep clicking (Shift: the road under a bridge), press Finish for a sprint, or click the start to close a circuit.";return;}
    case EditMode.DragCircle:Dragging=true;DragCenter=at;DragRadius=0;return;
   }}
  // The grid's arrow follows the mouse: along the road, towards the side the mouse is on.
  internal static void AimAt(Vector3 at){if(Draft==null)return;Vector3 to=at-Draft.Meet;to.y=0;if(to.sqrMagnitude<9f)return;Vector3 f=Vector3.Dot(to,aimRoad)>=0f?aimRoad:-aimRoad;if(Vector3.Dot(f,Aim.Along)<.5f){Aim.Along=f;CheckOneWay();}}
  public static void FlipAim(){Aim.Along=-Aim.Along;CheckOneWay();}
  static void CheckOneWay(){PathUnit.Position lane;Vector3 travel;oneWay=CourseBuilder.StartLane(Aim.Spot,Aim.Along,out lane,out travel)&&Vector3.Dot(travel,Aim.Along)<0f;}
  public static void ConfirmAim(){if(Mode!=EditMode.AimStart||Draft==null)return;Draft.Facing=Aim.Along;Mode=EditMode.PlaceCheckpoints;status="Step 3 of 3: click roads for checkpoint 1, 2, 3 ... Finish makes a sprint; click the start again for a circuit.";}
  internal static void Drag(Vector3 at){if(Mode!=EditMode.DragCircle||!Dragging)return;Vector3 d=at-DragCenter;d.y=0;DragRadius=Mathf.Min(d.magnitude,TrackRules.MaxRadius);status="Radius "+(int)DragRadius+" m. Let go to keep it.";}
  internal static void Release(Vector3 at){if(Mode!=EditMode.DragCircle||!Dragging)return;Dragging=false;Drag(at);
   if(DragRadius<TrackRules.MinRadius){status="Too small: drag a circle at least "+(int)TrackRules.MinRadius+" m across the roads.";DragRadius=0;return;}
   Draft=new Track{Kind=TrackKind.Radius,Center=DragCenter,Radius=DragRadius,Formation=NewFormation};Save("Radius race saved ("+(int)DragRadius+" m). Every race here gets a new random route; with a race start inside the circle it may be a circuit.");}
  public static void FinishSprint(){if(Mode!=EditMode.PlaceCheckpoints||Draft==null)return;if(Draft.Points.Count<1){status="Place at least one checkpoint first.";return;}Draft.Kind=TrackKind.Sprint;Save("Sprint saved: "+Draft.Points.Count+" checkpoints; the last one is the finish line.");}
  public static void Undo(){if(Draft!=null&&Draft.Points.Count>0){Draft.Points.RemoveAt(Draft.Points.Count-1);status="Removed the last checkpoint.";}}
  static void Save(string message){Tracks.Add(Draft);Selected=Draft.Id;Draft=null;Mode=EditMode.None;Dragging=false;status=message;StopTool();}
  static void StartTool(){ToolController tc=ToolsModifierControl.toolController;if(tc==null)return;RaceTool tool=tc.gameObject.GetComponent<RaceTool>()??tc.gameObject.AddComponent<RaceTool>();if(tc.CurrentTool!=tool){previousTool=tc.CurrentTool;tc.CurrentTool=tool;}}
  static void StopTool(){ToolController tc=ToolsModifierControl.toolController;if(tc==null)return;RaceTool tool=tc.gameObject.GetComponent<RaceTool>();if(tool!=null&&tc.CurrentTool==tool)tc.CurrentTool=previousTool!=null&&previousTool!=tool?previousTool:ToolsModifierControl.GetTool<DefaultTool>();}
  internal static IEnumerable<Track> Visible(){foreach(Track t in Tracks.All)if(Open||t.Id==Selected)yield return t;}
  static void Change(Track t,Action<Track> edit){Track c=t.Copy();edit(c);Tracks.Replace(c);RaceArt.Forget(c.Id);}

  // ---- the city: click a race meet's flag to show standings; flare lights at the shown route's checkpoints ----
  void Update(){
   if(drive!=0){Track go=Tracks.Find(drive);drive=0;string no=RacerMode.DriveRoute(go);if(no.Length>0)Ui.Toast(no,Ui.Warn);}Flares();
   if(!Street.Active||!Input.GetMouseButtonDown(0)||UIView.IsInsideUI()||OverWindow||Mode!=EditMode.None)return;Camera cam=Camera.main;if(cam==null)return;Vector2 mouse=Input.mousePosition;
   foreach(MeetView v in Meetups.Published){foreach(Vector3 at in new[]{v.Spot+Vector3.up*28f,v.Spot}){Vector3 s=cam.WorldToScreenPoint(at);if(s.z<=0)continue;
     if((new Vector2(s.x,s.y)-mouse).sqrMagnitude<45f*45f){if(!shownMeets.Remove(v.Id))shownMeets.Add(v.Id);return;}}}}
  void Flares(){Track t=Draft??(Open||Mode!=EditMode.None?Tracks.Find(Selected):null);int want=t==null||!Street.Active?0:Math.Min(12,t.Points.Count);float time=Time.realtimeSinceStartup;
   while(lights.Count<want){GameObject g=new GameObject("Street Racing checkpoint flare");Light l=g.AddComponent<Light>();l.type=LightType.Point;l.color=new Color(1f,.32f,.1f);l.range=22f;l.shadows=LightShadows.None;lights.Add(l);}
   for(int i=0;i<lights.Count;i++){Light l=lights[i];bool on=i<want;if(l.enabled!=on)l.enabled=on;if(!on)continue;l.transform.position=t.Points[i]+Vector3.up*2.5f;l.intensity=2.2f+.7f*Mathf.Sin(time*11f+i*1.3f)+.4f*Mathf.Sin(time*29f+i);}}

  // ---- drawing ----
  void Textures(){if(flare!=null)return;
   // a road flare's burst: white-hot centre, orange, a red glow with four sparks
   const int n=64;flare=new Texture2D(n,n,TextureFormat.RGBA32,false){hideFlags=HideFlags.HideAndDontSave};for(int y=0;y<n;y++)for(int x=0;x<n;x++){float dx=(x+.5f-n*.5f)/(n*.5f),dy=(y+.5f-n*.5f)/(n*.5f),d=Mathf.Sqrt(dx*dx+dy*dy);
    float glow=Mathf.Clamp01(1f-d)*Mathf.Clamp01(1f-d),spark=Mathf.Clamp01(1f-Math.Min(Math.Abs(dx),Math.Abs(dy))*14f)*Mathf.Clamp01(1f-d*1.1f),core=Mathf.Clamp01(1f-d*3.2f);
    Color c=Color.Lerp(new Color(1f,.2f,.05f,0f),new Color(1f,.45f,.1f,1f),glow);c.a=Mathf.Clamp01(glow*.95f+spark*.8f);c=Color.Lerp(c,new Color(1f,.97f,.85f,1f),core);flare.SetPixel(x,y,c);}flare.Apply();}
  void OnGUI(){if(saveAt>0f&&(!Open||Time.unscaledTime>saveAt)){saveAt=0f;Street.Save();}if(!Street.Active||RacerMode.On)return;Camera cam=Camera.main;
   if(cam!=null&&Event.current.type==EventType.Repaint){Textures();foreach(Track t in Visible())Icons(cam,t,t.Id==Selected);if(Draft!=null)Icons(cam,Draft,true);Labels(cam);if(PoliceView&&(Open||Pursuits.TestRunning))PoliceLabels(cam);}
   if(Open){if(window==null)window=new UiWindow(984337,"Race maker",new Rect(1250,90,480,700),470f,380f,320f){Icon=Ic.Route};window.Tint=Section==0?Ui.Accent:Ui.Good;if(!window.Draw(Body)){if(Mode!=EditMode.None)Cancel();Open=false;}if(window.Changed){window.Changed=false;saveAt=Time.unscaledTime+1.5f;}}}

  // A tag with a flag and the name over the start, flares with numbers over checkpoints, a gold tag over the finish, the
  // grid's slot numbers over the silhouettes of the route that is shown. (Repaint only, as everything of Hud's.)
  void Icons(Camera cam,Track t,bool strong){Vector2 at;float a;
   if(t.Kind==TrackKind.Radius){if(Hud.Spot(cam,t.Center+Vector3.up*6f,20000f,out at,out a))Hud.Tag(at,Ic.Route,t.Name,Ui.Info);return;}
   if(t.Meet==Vector3.zero)return;if(Hud.Spot(cam,t.Meet+Vector3.up*8f,20000f,out at,out a))Hud.Tag(at,Ic.Flag,t.Name.Length>0?t.Name:"START",Ui.Good);
   int count=t.Points.Count;float time=Time.realtimeSinceStartup;
   for(int i=0;i<count;i++){bool finish=t.Kind==TrackKind.Sprint&&i==count-1&&t!=Draft;if(!Hud.Spot(cam,t.Points[i]+Vector3.up*(finish?8f:5f),20000f,out at,out a))continue;if(finish){Hud.Tag(at,Ic.Flag,"FINISH",Ui.Gold);continue;}
    float size=(strong?44f:30f)*Hud.K*(.92f+.08f*Mathf.Sin(time*9f+i));GUI.DrawTexture(new Rect(at.x-size*.5f,at.y-size*.5f,size,size),flare);Hud.Text(new Rect(at.x-30f,at.y-15f,60f,30f),(i+1).ToString(),14f,Color.white,TextAnchor.MiddleCenter);}
   if(!strong||Mode==EditMode.PlaceMeet)return;
   GridSpot g=t==Draft&&Mode==EditMode.AimStart?Aim:RaceArt.Grid(t);int n=Mathf.Clamp(TestRacers,2,MaxRacers);
   for(int k=0;k<n;k++)if(Hud.Spot(cam,g.Slot(t.Formation,k,n)+Vector3.up*2f,700f,out at,out a))Hud.Text(new Rect(at.x-30f,at.y-15f,60f,30f),(k+1).ToString(),11.5f,new Color(1f,1f,1f,a),TextAnchor.MiddleCenter);}

  // The police test view (v10): each unit's job over its car; over each chased car its heat and whether it's in sight.
  string[] policeLines=new string[0],policeLog=new string[0];int policeUnits;static int followUnit;
  void PoliceLabels(Camera cam){UnitView[] units=Pursuits.UnitViews;SuspectView[] sus=Pursuits.SuspectViews;if(units.Length==0&&sus.Length==0)return;VehicleManager vm=VehicleManager.instance;Vector2 at;float a;
   foreach(UnitView u in units){ref Vehicle v=ref vm.m_vehicles.m_buffer[u.Id];if((v.m_flags&Vehicle.Flags.Spawned)==0)continue;Vector3 pos;Quaternion rot;v.GetSmoothPosition(u.Id,out pos,out rot);if(Hud.Spot(cam,pos+Vector3.up*4f,700f,out at,out a))Hud.Tag(at,Ic.Siren,Pursuits.Jobs[Mathf.Clamp(u.Job,0,Pursuits.Jobs.Length-1)],JobColor(u.Job),a);}
   foreach(SuspectView x in sus){if(x.Foot)continue;ref Vehicle v=ref vm.m_vehicles.m_buffer[x.Id];if((v.m_flags&Vehicle.Flags.Spawned)==0)continue;Vector3 pos;Quaternion rot;v.GetSmoothPosition(x.Id,out pos,out rot);if(!Hud.Spot(cam,pos+Vector3.up*7f,900f,out at,out a))continue;
    Hud.Tag(at,x.Seen?Ic.Eye:Ic.Search,"HEAT "+x.Heat+(x.Seen?"  IN SIGHT":"  LOST "+x.Searching.ToString("0")+" of "+x.EvadeTime.ToString("0")+" s")+(x.Blown?"  TYRES BLOWN":""),x.Seen?Ui.Bad:Ui.Warn,a);}}
  internal static Color JobColor(int job){switch(job){case Pursuits.JobLead:return new Color(1f,.3f,.3f);case Pursuits.JobChase:return new Color(.45f,.65f,1f);case Pursuits.JobToBlock:case Pursuits.JobBlock:return new Color(1f,.75f,.2f);case Pursuits.JobSearch:return new Color(.78f,.78f,.82f);
   case Pursuits.JobPit:return new Color(1f,.42f,.16f);case Pursuits.JobShove:return new Color(1f,.58f,.2f);case Pursuits.JobRolling:return new Color(1f,.86f,.3f);case Pursuits.JobBox:return new Color(.8f,.45f,1f);case Pursuits.JobIntercept:return new Color(.35f,.95f,.9f);default:return Color.white;}}
  // The camera on the next police car on the job.
  static void FollowPolice(){UnitView[] u=Pursuits.UnitViews;if(u.Length==0)return;followUnit=(followUnit+1)%u.Length;ushort id=u[followUnit].Id;string job=Pursuits.Jobs[Mathf.Clamp(u[followUnit].Job,0,Pursuits.Jobs.Length-1)].ToLowerInvariant();
   SimulationManager.instance.AddAction(delegate{ActionCamera.Request(id,"Police unit "+id+": "+job,3,true);});}
  // 1st / 2nd / 3rd over the cars racing from a clicked meet (or every race).
  void Labels(Camera cam){Standing[] list=Street.Standings;if(list.Length==0)return;Vector2 at;float a;
   foreach(Standing st in list){if(!ShowAll&&!shownMeets.Contains(st.MeetId)&&st.MeetId!=Meetups.TestMeetId)continue;ref Vehicle v=ref VehicleManager.instance.m_vehicles.m_buffer[st.Car];if((v.m_flags&Vehicle.Flags.Spawned)==0)continue;
    Vector3 pos;Quaternion rot;v.GetSmoothPosition(st.Car,out pos,out rot);if(Hud.Spot(cam,pos+Vector3.up*4.5f,900f,out at,out a))Hud.Tag(at,st.Finished?Ic.Flag:Ic.None,TrackRules.Ordinal(st.Place)+(st.Finished?"":st.Laps>1?"  lap "+st.Lap+"/"+st.Laps:""),st.Place<=3?Ui.PlaceColour(st.Place):Color.white,a);}}

  // ---- the window ----
  string meetSnap;
  void Body(){float w=window.Inner;
   string meet=Ui.Keep(ref meetSnap,()=>Meetups.Status??""); // set by the simulation: the same text for both passes
   if(status.Length>0){GUILayout.BeginVertical(Ui.Chip);GUILayout.Label(status,Ui.Body);if(Mode==EditMode.None&&meet.StartsWith("Race maker"))GUILayout.Label(meet,Ui.Small);GUILayout.EndVertical();}
   if(Mode==EditMode.None){Section=Ui.Pills(Section,new[]{"Illegal race","Legal race"},99,new[]{Ic.Siren,Ic.Flag});tab=Ui.Tabs(tab,new[]{"Routes ("+Tracks.All.Length+")","Set-up","Drive yourself"});}
   scroll=Ui.BeginScroll(scroll);
   switch(Mode){
    case EditMode.PlaceMeet:Steps(1);Ui.Hint("Click a road where the race starts. The start line goes up 15 m ahead of the spot, the grid behind it.");CancelButton();break;
    case EditMode.AimStart:Steps(2);AimPanel(w);break;
    case EditMode.PlaceCheckpoints:Steps(3);CheckpointPanel(w);break;
    case EditMode.DragCircle:Ui.Section("Radius race",Ic.Route);Ui.Hint("Click and drag a circle over the roads. Let go to keep it. Every race in it rolls a fresh random route.");CancelButton();break;
    default:if(tab==0)Routes(w);else if(tab==1)TestPanel(w);else Player(w);break;}
   Ui.EndScroll();}
  static void CancelButton(){GUILayout.Space(Ui.Px(6));if(Ui.Button(Ic.Close,"Cancel",Ui.Ghost))Cancel();}
  static void Steps(int step){GUILayout.BeginHorizontal();string[] names={"Start","Grid","Checkpoints"};for(int i=0;i<3;i++){Color c=GUI.backgroundColor;GUI.backgroundColor=i+1==step?Ui.Accent:i+1<step?new Color(.16f,.5f,.3f):Ui.Quiet;GUILayout.Label((i+1)+"  "+names[i],Ui.Badge,GUILayout.ExpandWidth(true));GUI.backgroundColor=c;}GUILayout.EndHorizontal();GUILayout.Space(Ui.Px(4));}

  void AimPanel(float w){Ui.Section("Which way the grid faces",Ic.Flip);
   Ui.Hint("Move the mouse along the road: the green arrow and the start line follow it. Click on the map (or Keep this way) when the racers face the way the race goes.");
   if(oneWay){Color c=GUI.contentColor;GUI.contentColor=Ui.Warn;GUILayout.Label("One-way street the other way: the racers will line up with the traffic instead.",Ui.Body);GUI.contentColor=c;}
   GUILayout.BeginHorizontal();if(Ui.Button(Ic.Flip,"Turn it round"))FlipAim();if(Ui.Button(Ic.Check,"Keep this way",Ui.Primary))ConfirmAim();GUILayout.EndHorizontal();
   Ui.Section("How the racers line up",Ic.Car);Draft.Formation=FormationPicker(Draft.Formation,TestRacers,w);NewFormation=Draft.Formation;
   TestRacers=Ui.IntSlider("Racers shown on the grid",TestRacers,2,MaxRacers,TestRacers.ToString(),"The silhouettes on the road show where each racer will stand (the pole sitter in gold).");
   CancelButton();}

  void CheckpointPanel(float w){Ui.Section("Checkpoints",Ic.Pin);
   GUILayout.BeginHorizontal();Ui.Stat(Draft.Points.Count.ToString(),"CHECKPOINTS",Ui.AccentHot,Ui.Px(120));GUILayout.BeginVertical();Ui.Hint("Click roads in race order. Each flare arrow points at the next checkpoint. Click the start (green arrow) to close a circuit.");GUILayout.EndVertical();GUILayout.EndHorizontal();
   Draft.Laps=Ui.IntSlider("Laps if you close a circuit",Draft.Laps,1,5,Draft.Laps.ToString());
   Draft.Rally=Ui.Switch(Draft.Rally,"Rally: dirt roads first","Between checkpoints the course takes gravel and dirt roads wherever it can. On dirt the cars slide more and throw up dust; back on tarmac the dust stops.");
   GUILayout.BeginHorizontal();GUI.enabled=Draft.Points.Count>0;if(Ui.Button(Ic.Flag,"Finish here (sprint)",Ui.Primary))FinishSprint();if(Ui.Button(Ic.Refresh,"Undo the last"))Undo();GUI.enabled=true;GUILayout.EndHorizontal();CancelButton();if(Draft==null)return;
   Ui.Section("How the racers line up",Ic.Car);Draft.Formation=FormationPicker(Draft.Formation,TestRacers,w);NewFormation=Draft.Formation;if(Ui.Button(Ic.Flip,"Turn the grid round"))Draft.Facing=-Draft.Facing;}

  void TestPanel(float w){
   // the police (v10; user: "Now let's focus on the police AI. Add a way to test it with the race maker"); v13: only for
   // an illegal race - with the format, in the section's own options
   if(Event.current.type==EventType.Layout){policeLines=Pursuits.ChaseLines??new string[0];policeLog=Pursuits.Log??new string[0];policeUnits=Pursuits.UnitViews.Length;}
   Track sel=Tracks.Find(Selected);if(sel!=null&&Ui.Button(Ic.Play,"Race on "+(sel.Name.Length>0?sel.Name:"the shown route"),Ui.Primary,40f))Test(sel);
   Setup(Section,w);
   if(Section==0&&(policeLines.Length>0||policeLog.Length>0)){Ui.Section("The police at work",Ic.Siren);foreach(string l in policeLines)GUILayout.Label(l,Ui.Small);
    if(policeUnits>0&&Ui.Button(Ic.Camera,"Follow a police car ("+policeUnits+" on the job)",null,30f))FollowPolice();
    if(Ui.Fold("Police log",Ic.Clock))for(int i=0;i<policeLog.Length&&i<10;i++)GUILayout.Label(policeLog[i],Ui.Small);}}

  // One route, in the panel (edit: false) and in the window.
  internal static void Card(Track t,int section,float w,bool edit){bool sel=Selected==t.Id;Ui.BeginCard();bool pic=!edit&&Ui.Neon&&w>Ui.Px(300);if(pic){GUILayout.BeginHorizontal();Picture(t);GUILayout.Space(Ui.Px(12));GUILayout.BeginVertical();}GUILayout.BeginHorizontal();
   Color kind=t.Kind==TrackKind.Sprint?Ui.Info:t.Kind==TrackKind.Circuit?Ui.Good:Ui.Violet;Ui.Pill(t.Kind.ToString().ToUpperInvariant(),kind);
   if(edit){string name=Ui.Field(t.Name,"Its name",32,GUILayout.MinWidth(Ui.Px(120)));if(name!=t.Name)Change(t,c=>c.Name=name);}else{GUILayout.Label(t.Name,Ui.One,GUILayout.MinWidth(Ui.Px(50)),GUILayout.Height(Ui.Px(30)));GUILayout.FlexibleSpace();}
   if(Ui.IconButton(Ic.Pin,"Take the camera there"))GoTo(t,false);if(edit){if(Ui.IconButton(sel?Ic.Up:Ic.Down,sel?"Done with this route":"Show it on the roads, and change it"))Selected=sel?0:t.Id;}
   else if(Ui.IconButton(Ic.Pencil,"Change it in the Race maker")){OpenFor(section);if(instance!=null)instance.tab=0;GoTo(t,false);}
   if(!edit&&Ui.Button(Ic.Play,"Race now",Ui.Primary,30f,true))RaceOn(t,section);GUILayout.EndHorizontal();
   GUILayout.Label(PanelText.Route(t),Ui.Small);
   if(edit){GUILayout.BeginHorizontal();if(Ui.Button(Ic.Play,"Race now",Ui.Primary,32f))RaceOn(t,section);if(section==0&&Ui.Button(Ic.People,"Hold a meet here",null,32f)){int tid=t.Id;SimulationManager.instance.AddAction(delegate{Meetups.StartAt(tid);});status="Race meet called at \""+t.Name+"\". Cars are on the way.";}if(Ui.Button(Ic.Wheel,"Drive it yourself",null,32f))drive=t.Id;Ui.Tip("Racer mode, straight onto the grid of this route: with damage, nitro, traffic, police and your own car.");GUILayout.EndHorizontal();
    if(sel){if(t.Kind!=TrackKind.Sprint){int laps=Ui.Count("Laps",t.Laps,1,5);if(laps!=t.Laps)Change(t,c=>c.Laps=laps);}
     if(t.Kind!=TrackKind.Radius){GUILayout.Label("How the racers line up",Ui.Bold);GridFormation f=FormationPicker(t.Formation,TestRacers,w-Ui.Px(24));if(f!=t.Formation)Change(t,c=>c.Formation=f);
      if(Ui.Button(Ic.Flip,"Turn the grid round",null,30f)){GridSpot g=RaceArt.Grid(t);Vector3 back=-g.Along;Change(t,c=>c.Facing=back);}}
     PlayOptions(t);
     GUILayout.Label("The race on it now",Ui.Bold);GUILayout.BeginHorizontal();
     if(Ui.Button(Ic.Refresh,"Start it again",Ui.Ghost,30f)){int tid=t.Id;HeatFormat hf=FormatOf(section);int n=TwoCars(hf)?2:TestRacers;bool any=TestAnyCar,pol=section==0&&TestPoliceMode>0,gen=TestGenerated||PlayerDrive.Join;Arm(hf);SimulationManager.instance.AddAction(delegate{Meetups.Restart(tid,n,any,pol,gen);});status="Restarting the race on \""+t.Name+"\".";}
     if(Ui.Button(Ic.Stop,"Call it off",Ui.Ghost,30f)){int tid=t.Id;SimulationManager.instance.AddAction(delegate{Meetups.Erase(tid);});status="The race on \""+t.Name+"\" is called off.";}GUILayout.EndHorizontal();
     if(Ui.Sure("Delete this route","Delete "+PanelText.Cut(t.Name,18)+"?",null,30f,Ic.Trash)){int gone=t.Id;SimulationManager.instance.AddAction(delegate{Meetups.Erase(gone);});Tracks.Remove(gone);RaceArt.Forget(gone);Selected=0;status="Route deleted.";}}}
   if(pic){GUILayout.EndVertical();GUILayout.EndHorizontal();}Ui.EndCard();if(Ui.Neon&&!edit&&Event.current.type==EventType.Repaint){Rect all=GUILayoutUtility.GetLastRect();UiNeon.Under(all,Ui.Hot(all)?.95f:.3f,Ui.S);}}
  // v31: the route from above as a line of light: start, checkpoints, and for a circle its edge. Kept until the route is changed (each change is a new Track).
  static readonly Dictionary<int,UiMap> pictures=new Dictionary<int,UiMap>();static readonly Dictionary<int,KeyValuePair<Track,Vector2[][]>> lines=new Dictionary<int,KeyValuePair<Track,Vector2[][]>>();
  static void Picture(Track t){Rect r=GUILayoutUtility.GetRect(Ui.Px(112),Ui.Px(74),GUILayout.Width(Ui.Px(112)),GUILayout.Height(Ui.Px(74)));if(Event.current.type!=EventType.Repaint)return;Ui.Fill(r,Ui.Px(8),new Color(.015f,.018f,.026f,.8f));KeyValuePair<Track,Vector2[][]> k;if(!lines.TryGetValue(t.Id,out k)||k.Key!=t)lines[t.Id]=k=new KeyValuePair<Track,Vector2[][]>(t,TrackRules.Lines(t));UiMap m;if(!pictures.TryGetValue(t.Id,out m)){if(pictures.Count>60){foreach(UiMap o in pictures.Values)o.Free();pictures.Clear();lines.Clear();lines[t.Id]=k;}pictures[t.Id]=m=new UiMap{Glow=true};}
   if(!m.Set(k.Value,k.Value,(int)r.width,(int)r.height,Ui.Px(13)))return;m.Draw(r,Ui.Accent);if(t.Kind==TrackKind.Radius)return;Vector2[] v=k.Value[0];float q=Ui.Px(3);for(int i=v.Length-1;i>=0;i--){Vector2 p=m.At(r,v[i],q);float d=i==0?q+Ui.Px(1):q;Ui.Fill(new Rect(p.x-d,p.y-d,2f*d,2f*d),d,i==0?Color.white:Ui.AccentHot);}}
  static int drive; // the route to drive (started between frames, not in the middle of drawing the panel)
  // v28: what the route is raced as in racer mode, who may race on it at all, and what is on it.
  static readonly string[] classNames={"Any class","D","C","B","A"};static string[] sortNames;
  static void PlayOptions(Track t){TrackPlay p=t.Play;if(sortNames==null){sortNames=new string[CarBook.Kinds.Length+1];sortNames[0]="Any car";Array.Copy(CarBook.Kinds,0,sortNames,1,CarBook.Kinds.Length);}
   GUILayout.Label("Who may race on it",Ui.Bold);int cl=Ui.Pills(p.Class+1,classNames,99,null,28f)-1,so=Ui.Pills(p.Kind+1,sortNames,99,null,28f)-1;if(cl!=p.Class||so!=p.Kind)Change(t,c=>{c.Play.Class=cl;c.Play.Kind=so;});Ui.Hint("In the city's races and in racer mode. You may always bring your own car.");
   bool rally=Ui.Switch(t.Rally,"Rally: dirt roads first","Between the checkpoints it takes gravel and dirt roads wherever it can.");if(rally!=t.Rally)Change(t,c=>c.Rally=rally);
   bool up=Ui.Switch(p.Jumps,"Earth jumps on the straights","Low jumps across the road, where it is straight and on the ground. In the city: in legal races with closed roads.");if(up!=p.Jumps)Change(t,c=>c.Play.Jumps=up);
   GUILayout.Label("When you drive it in racer mode",Ui.Bold);int k=Ui.Pills(p.Race,TrackPlay.Races,99,null,28f);if(k!=p.Race)Change(t,c=>c.Play.Race=k);RmKind kind=p.Of(t);
   Ui.Hint(TrackPlay.Races[Mathf.Clamp(p.Race,0,TrackPlay.Races.Length-1)]=="Knockout"&&t.Kind==TrackKind.Sprint?"A knockout goes round: close the route to a circuit for it. As it is, this is a sprint.":RmEvent.KindHow[(int)kind]);
   if(kind!=RmKind.Frenzy&&kind!=RmKind.Extend&&kind!=RmKind.Duel){int n=Ui.IntSlider("Rivals",p.Rivals,-1,7,p.Rivals<0?"as set in racer mode":p.Rivals.ToString(),null,-1);if(n!=p.Rivals)Change(t,c=>c.Play.Rivals=n);}
   if(TrackPlay.OneWay(kind)&&!p.Jumps){bool shut=Ui.Switch(p.Closed,"Close the roads","No traffic on the way: its streets are closed while you race.");if(shut!=p.Closed)Change(t,c=>c.Play.Closed=shut);}
   GUILayout.Label("The police",Ui.Bold);int law=Ui.Pills(p.Police,TrackPlay.PoliceNames,99,null,28f);if(law!=p.Police)Change(t,c=>c.Play.Police=law);}
  // The two ways to make a route.
  internal static void Create(int section){GUILayout.BeginHorizontal();if(Ui.Button(Ic.Plus,"New route",Ui.Primary,38f)){OpenFor(section);BeginRoute();}Ui.Tip("Three steps on the map: the start, which way the grid faces, then the checkpoints. It ends at the last one, or click the start again to make it a circuit.");
   if(Ui.Button(Ic.Route,"New radius race",null,38f)){OpenFor(section);BeginRadius();}Ui.Tip("Drag a circle over a part of the city: every race there gets a new random route through its roads.");GUILayout.EndHorizontal();}

  void Routes(float w){Create(Section);
   Track[] all=Tracks.All;if(all.Length==0){Ui.Empty(Ic.Route,"No routes yet","Press New route, then click roads on the map: the start first, then the checkpoints.");return;}
   foreach(Track t in all)Card(t,Section,w,true);
   // the checkpoint arrows: straight at the next checkpoint, the path the racers will drive there, or both (v9; user)
   Ui.Section("On the map",Ic.Eye);GUILayout.Label("The checkpoints' arrows show",Ui.Bold);Arrows=Ui.Tabs(Arrows,new[]{"Straight on","The racers' path","Both"});
   ShowAll=Ui.Switch(ShowAll,"Places over every racer","1st, 2nd, 3rd over every car in a race. Off: click a race meet's flag to show them for its race.");
   Tracks.UseForMeets=Ui.Switch(Tracks.UseForMeets,"Race meets may use these routes","Off: they make their own on quiet roads.");}

  static void Test(Track t){RaceOn(t,Section);}
  static void GoTo(Track t,bool close){Selected=t.Id;CameraController cc=ToolsModifierControl.cameraController;if(cc==null)return;cc.m_targetPosition=t.Kind==TrackKind.Radius?t.Center:t.Meet;cc.m_targetSize=t.Kind==TrackKind.Radius?Mathf.Max(400f,t.Radius*(close?1.2f:1.6f)):close?200f:300f;}

  // Formation buttons, each with a little top-down picture of the grid (front row at the top).
  static GridFormation FormationPicker(GridFormation current,int n,float width){GridFormation pick=current;GridFormation[] all={GridFormation.SideBySide,GridFormation.TwoByTwo,GridFormation.Staggered,GridFormation.SingleFile,GridFormation.Arrowhead};
   int cols=Ui.Columns(width,92f,5);for(int i=0;i<all.Length;i++){if(i%cols==0)GUILayout.BeginHorizontal();GridFormation f=all[i];
    Rect r=GUILayoutUtility.GetRect(Ui.Px(84),Ui.Px(96),GUILayout.ExpandWidth(true));if(GUI.Button(r,GUIContent.none,f==current?Ui.TabOn:Ui.Tab))pick=f;
    Diagram(new Rect(r.x+Ui.Px(6),r.y+Ui.Px(6),r.width-Ui.Px(12),r.height-Ui.Px(30)),f,n,f==current);GUI.Label(new Rect(r.x,r.yMax-Ui.Px(22),r.width,Ui.Px(20)),MeetRules.Name(f),Ui.Center);
    if(i%cols==cols-1||i==all.Length-1)GUILayout.EndHorizontal();}
   return pick;}
  static void Diagram(Rect area,GridFormation f,int n,bool on){const float half=5f;float depth=MeetRules.Depth(f,n,half)+5f,width=2f*half;
   float s=Math.Min(area.width/width,area.height/depth);float x0=area.center.x,y0=area.y+(area.height-depth*s)*.5f+2.4f*s;
   GUI.DrawTexture(new Rect(area.x,y0-2.6f*s,area.width,Math.Max(1f,.35f*s)),Ui.Solid(new Color(1f,1f,1f,.5f)));
   for(int k=0;k<n;k++){float across,back;MeetRules.Slot(f,k,n,half,out across,out back);Rect car=new Rect(x0+across*s-.95f*s,y0+back*s-2.2f*s,1.9f*s,4.4f*s);
    GUI.DrawTexture(car,Ui.Solid(k==0?Ui.Gold:on?Color.white:new Color(.75f,.78f,.85f)));GUI.DrawTexture(new Rect(car.x+.25f*s,car.y+1.2f*s,1.4f*s,1.3f*s),Ui.Solid(new Color(.15f,.17f,.22f)));}}
 }
}
