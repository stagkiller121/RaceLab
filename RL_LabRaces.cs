using System;
using System.Collections.Generic;
using System.IO;
using ColossalFramework.UI;
using ICities;
using UnityEngine;
using CitiesStreetRacing;using Hud=CitiesStreetRacing.Hud;using Ic=CitiesStreetRacing.Ic;using Ui=CitiesStreetRacing.Ui;

namespace CitiesRaceLab {
 // Drag races and dirt races (2026-10-18). Race Lab draws and drives these cars itself (Vehicle.RenderInstance with any
 // car from the race car pool, including Workshop cars), so they need no Race Day venue.
 //  - Drag strip: click the start and the end on any straight road (100-600 m). The strip is painted over the road
 //    (dark race surface, lane lines, burnout box, start line, finish line) with a "Christmas tree" at the start. A drag
 //    event is an 8-car elimination bracket: amber-amber-amber-green, reaction times (a jump start is a red light and
 //    loses), launch traction, then each car's own power curve; elapsed time and trap speed for every run.
 //  - Dirt track: click waypoints round a loop (on gravel / dirt roads or open ground), then add ramps. Six cars race
 //    three laps with a loose, drifting feel, launch off the ramps (gravity, pitch, landing; a bad landing rolls the car
 //    and costs it time), and finish by lap times.
 public static class DragRules {
  public const float MinLength=100f,MaxLength=600f,Amber=.5f,Lane=3.2f;
  // speed after dt: power falls off toward top speed; traction limits the first second
  public static float Accelerate(float v,float top,float accel,float traction,float t,float dt){float launch=t<1f?Mathf.Lerp(traction,1f,t):1f;float a=accel*launch*Mathf.Pow(Mathf.Clamp01(1f-v/Math.Max(1f,top)),1.2f);return Math.Min(top,v+a*dt);}
  public static bool JumpStart(float reaction){return reaction<0f;}
 }
 public static class DirtRules {
  public const float RampLength=6f,RampHeight=1.4f,Gravity=14f,HardLanding=9f,Laps=3f;
  public static float Launch(float speed,float rampHeight,float rampLength){float a=Mathf.Atan2(rampHeight,rampLength);return speed*Mathf.Sin(a)*1.1f;}
  public static bool Crash(float landingSpeed,float pitchDegrees){return landingSpeed>HardLanding||Math.Abs(pitchDegrees)>40f;}
 }
 public sealed class Strip {public Vector3 A,B;public string Name="Drag strip";}
 public sealed class DirtTrack {public readonly List<Vector3> Points=new List<Vector3>();public readonly List<float> Ramps=new List<float>();public string Name="Dirt track";public int Surface=1;} // (v28) Surface: 1 dirt, 2 rallycross // ramps: distance along the loop
 sealed class LabCar {internal VehicleInfo Info;internal Color Color;internal float[] Spec;internal string Name;internal Vector3 Pos;internal float Yaw,Pitch,Roll,Speed,Vy,Dist,Lateral,Travel,Reaction,Time,Finish,Trap,CrashUntil;internal bool Air,Done,RedLight;internal int Lap;}
 public static class LabRaces {
  public static readonly List<Strip> Strips=new List<Strip>();public static readonly List<DirtTrack> Tracks=new List<DirtTrack>();
  static readonly List<LabCar> cars=new List<LabCar>();static readonly List<string> log=new List<string>();public static volatile string Status="";
  internal static int Mode;internal static Strip ActiveStrip;internal static DirtTrack ActiveTrack;internal static float Clock,Start;static readonly List<LabCar> bracket=new List<LabCar>();static int heat;internal static int TreeStage;
  public static string[] Log{get{lock(log)return log.ToArray();}}
  static void Say(string s){Status=s;lock(log){log.Add(s);if(log.Count>40)log.RemoveAt(0);}Debug.Log("[RaceLab] "+s);}
  // ---- car pool ----
  static LabCar NewCar(System.Random r,int i){VehicleInfo[] pool=RaceAssets.Selected;VehicleInfo info=null;if(pool.Length>0)info=pool[r.Next(pool.Length)];if(info==null){List<VehicleInfo> any=new List<VehicleInfo>();foreach(VehicleInfo v in Assets.Loaded)if(v.m_vehicleAI is RaceCarAI||v.m_vehicleAI is PassengerCarAI)any.Add(v);if(any.Count>0)info=any[r.Next(any.Count)];}
   if(info==null)return null;float[] spec=SpecRules.Balanced(r.Next(),Math.Max(.05f,ExtraOptions.Spread));return new LabCar{Info=info,Color=Color.HSVToRGB((float)r.NextDouble(),.7f,.85f),Spec=spec,Name="#"+(i+1)+" "+Pretty(info.name)};}
  static string Pretty(string n){if(n.StartsWith("RaceLab."))n=n.Substring(8);int dot=n.IndexOf('.');if(dot>0){ulong id;if(ulong.TryParse(n.Substring(0,dot),out id))n=n.Substring(dot+1);}return n.Replace("_Data","").Replace('_',' ');}
  // ---- drag racing ----
  public static void StartDrag(Strip s){Stop();ActiveStrip=s;Mode=1;System.Random r=new System.Random(Environment.TickCount);bracket.Clear();for(int i=0;i<8;i++){LabCar c=NewCar(r,i);if(c!=null)bracket.Add(c);}if(bracket.Count<2){Say("No cars in the race pool: choose some in the car list.");Mode=0;return;}heat=0;Say("Drag racing at "+s.Name+": "+bracket.Count+"-car bracket.");NextHeat();}
  static void NextHeat(){cars.Clear();if(bracket.Count<2){if(bracket.Count==1)Say("The winner: "+bracket[0].Name+"!");Mode=0;return;}LabCar a=bracket[0],b=bracket[1];bracket.RemoveRange(0,2);heat++;
   Vector3 dir=(ActiveStrip.B-ActiveStrip.A);dir.y=0;dir.Normalize();Vector3 right=new Vector3(dir.z,0,-dir.x);System.Random r=new System.Random(Environment.TickCount+heat);
   foreach(LabCar c in new[]{a,b}){bool left=c==a;c.Pos=ActiveStrip.A+right*(left?-DragRules.Lane*.5f:DragRules.Lane*.5f);c.Pos.y=Height(c.Pos,c.Pos.y+50f);c.Yaw=Mathf.Atan2(dir.x,dir.z)*Mathf.Rad2Deg;c.Speed=0;c.Dist=0;c.Done=false;c.RedLight=false;c.Finish=0;c.Trap=0;c.Travel=0;c.Pitch=c.Roll=0;
    c.Reaction=(float)(.12+r.NextDouble()*.3)-(r.NextDouble()<.04?.2f:0f);cars.Add(c);}
   Start=Clock+2f;TreeStage=0;Say("Heat "+heat+": "+a.Name+" vs "+b.Name);}
  static void DragStep(float dt){float len=(ActiveStrip.B-ActiveStrip.A).magnitude;Vector3 dir=(ActiveStrip.B-ActiveStrip.A);dir.y=0;dir.Normalize();float t=Clock-Start;
   TreeStage=t<0?0:t<DragRules.Amber?1:t<DragRules.Amber*2?2:t<DragRules.Amber*3?3:4;float green=DragRules.Amber*3;
   bool allDone=true;foreach(LabCar c in cars){if(c.Done){c.Speed=Math.Max(0,c.Speed-12f*dt);c.Pos+=dir*c.Speed*dt;continue;}allDone=false;float go=green+c.Reaction;
    if(c.Reaction<0&&t>=green+c.Reaction&&!c.RedLight){c.RedLight=true;Say(c.Name+" jumped the start!");}
    if(t<go)continue;float top=60f*c.Spec[0],acc=11f*c.Spec[1],traction=.45f+.35f*c.Spec[3];c.Speed=DragRules.Accelerate(c.Speed,top,acc,traction,t-go,dt);c.Dist+=c.Speed*dt;c.Pos+=dir*c.Speed*dt;c.Pos.y=Height(c.Pos,c.Pos.y);c.Travel+=c.Speed*dt;c.Pitch=-Mathf.Clamp(acc*(1f-c.Speed/top),0,8f)*.6f;
    if(c.Dist>=len){c.Done=true;c.Finish=t-green;c.Trap=c.Speed*3.6f;}}
   if(allDone&&cars.Count==2){LabCar a=cars[0],b=cars[1];LabCar w=a.RedLight&&!b.RedLight?b:b.RedLight&&!a.RedLight?a:(a.Finish+a.Reaction<=b.Finish+b.Reaction?a:b);
    foreach(LabCar c in cars)Say(c.Name+": "+(c.RedLight?"out, jumped the start":(c.Finish-Math.Max(0,c.Reaction)).ToString("0.000")+" s, reaction "+Math.Max(0,c.Reaction).ToString("0.000")+" s, "+c.Trap.ToString("0")+" km/h at the line"));
    Say(w.Name+" goes through to the next round.");bracket.Add(w);Start=Clock+4f;cars.Clear();pendingHeat=Clock+4f;}}
  static float pendingHeat=-1;
  // ---- dirt tracks (v28: raced on the racing engine, TrackDays.cs; here only how far along the loop a click is) ----
  static readonly List<Vector3> path=new List<Vector3>();static readonly List<float> along=new List<float>();static float loopLength;
  static void Sample(DirtTrack tr){path.Clear();along.Clear();int n=tr.Points.Count;for(int i=0;i<n;i++){Vector3 p0=tr.Points[(i-1+n)%n],p1=tr.Points[i],p2=tr.Points[(i+1)%n],p3=tr.Points[(i+2)%n];for(int k=0;k<8;k++){float t=k/8f;path.Add(CatmullRom(p0,p1,p2,p3,t));}}
   loopLength=0;along.Add(0);for(int i=1;i<=path.Count;i++){loopLength+=(path[i%path.Count]-path[i-1]).magnitude;along.Add(loopLength);}}
  static Vector3 CatmullRom(Vector3 a,Vector3 b,Vector3 c,Vector3 d,float t){float t2=t*t,t3=t2*t;return .5f*((2*b)+(-a+c)*t+(2*a-5*b+4*c-d)*t2+(-a+3*b-3*c+d)*t3);}
  internal static void Drop(DirtTrack t){lock(Tracks)Tracks.Remove(t);}
  internal static bool Has(object t){lock(Tracks)return Tracks.Contains(t as DirtTrack);}
  // ---- shared ----
  public static void Stop(){cars.Clear();bracket.Clear();Mode=0;ActiveStrip=null;ActiveTrack=null;pendingHeat=-1;}
  public static void Tick(float dt){Clock+=dt;if(Mode==1){if(pendingHeat>0&&Clock>=pendingHeat){pendingHeat=-1;NextHeat();}else if(cars.Count>0)DragStep(dt);}}
  static float Height(Vector3 p,float reference){float h=TerrainManager.instance.SampleDetailHeight(p);NetManager nm=NetManager.instance;int x=Mathf.Clamp((int)(p.x/64+135),0,269),z=Mathf.Clamp((int)(p.z/64+135),0,269);
   for(int dz=-1;dz<=1;dz++)for(int dx=-1;dx<=1;dx++){int a=x+dx,b=z+dz;if(a<0||b<0||a>269||b>269)continue;ushort id=nm.m_segmentGrid[b*270+a];int guard=0;while(id!=0&&guard++<4096){ushort here=id;NetSegment s=nm.m_segments.m_buffer[id];id=s.m_nextGridSegment;if(s.Info==null||(s.m_flags&NetSegment.Flags.Created)==0)continue;
     Vector3 c=nm.m_segments.m_buffer[here].GetClosestPosition(p);Vector3 d=c-p;d.y=0;if(d.sqrMagnitude<(s.Info.m_halfWidth+.5f)*(s.Info.m_halfWidth+.5f)&&Math.Abs(c.y-reference)<Math.Abs(h-reference)&&Math.Abs(c.y-reference)<6f)h=c.y;}}
   return h;}
  internal static void Render(RenderManager.CameraInfo cam){bool night=SimulationManager.instance.m_isNightTime;foreach(LabCar c in cars){if(c.Info==null||c.Info.m_vehicleAI==null)continue;Quaternion rot=Quaternion.Euler(c.Pitch,c.Yaw,c.Roll);
    try{Vehicle.RenderInstance(cam,c.Info,c.Pos,rot,Vector3.zero,new Vector4(night?1:0,night?1:0,0,0),new Vector4(0,c.Travel,0,0),rot*Vector3.forward*c.Speed,0,CitiesStreetRacing.RmHooks.Lit(c.Color,false),Vehicle.Flags.Created|Vehicle.Flags.Spawned,(Vehicle.Flags2)0,0,InstanceID.Empty,false,true);}catch(Exception){}}}
  internal static string[] Board(){List<string> l=new List<string>();List<LabCar> order=new List<LabCar>(cars);if(Mode==2)order.Sort((a,b)=>b.Dist.CompareTo(a.Dist));int i=1;foreach(LabCar c in order)l.Add((i++)+". "+c.Name+"  "+(int)(c.Speed*3.6f)+" km/h"+(Mode==2?"  lap "+Math.Min((int)DirtRules.Laps,c.Lap+1):"")+(c.Air?"  in the air":"")+(c.Done?"  finished":"")+"  \u00b7  "+SpecRules.Describe(c.Spec));return l.ToArray();}
  // ---- saving ----
  internal static byte[] Write(){using(MemoryStream ms=new MemoryStream())using(BinaryWriter w=new BinaryWriter(ms)){w.Write(1);w.Write(Strips.Count);foreach(Strip s in Strips){V(w,s.A);V(w,s.B);w.Write(s.Name);}w.Write(Tracks.Count);foreach(DirtTrack t in Tracks){w.Write(t.Name);w.Write(t.Points.Count);foreach(Vector3 p in t.Points)V(w,p);w.Write(t.Ramps.Count);foreach(float r in t.Ramps)w.Write(r);}w.Write(28);foreach(DirtTrack t in Tracks)w.Write(t.Surface);w.Flush();return ms.ToArray();}}
  internal static void Read(byte[] data){Strips.Clear();Tracks.Clear();Stop();if(data==null||data.Length<8)return;try{using(BinaryReader r=new BinaryReader(new MemoryStream(data))){if(r.ReadInt32()!=1)return;int n=r.ReadInt32();for(int i=0;i<n&&i<64;i++)Strips.Add(new Strip{A=V(r),B=V(r),Name=r.ReadString()});
    int m=r.ReadInt32();for(int i=0;i<m&&i<64;i++){DirtTrack t=new DirtTrack{Name=r.ReadString()};int k=r.ReadInt32();for(int j=0;j<k&&j<256;j++)t.Points.Add(V(r));int q=r.ReadInt32();for(int j=0;j<q&&j<64;j++)t.Ramps.Add(r.ReadSingle());Tracks.Add(t);}if(r.BaseStream.Position+4<=r.BaseStream.Length&&r.ReadInt32()==28)foreach(DirtTrack t in Tracks)t.Surface=Mathf.Clamp(r.ReadInt32(),1,2);}}catch(Exception ex){Debug.LogWarning("[RaceLab] Tracks load: "+ex.Message);}}
  static void V(BinaryWriter w,Vector3 v){w.Write(v.x);w.Write(v.y);w.Write(v.z);}static Vector3 V(BinaryReader r){return new Vector3(r.ReadSingle(),r.ReadSingle(),r.ReadSingle());}
  internal static float RampDistance(DirtTrack t,Vector3 click){Sample(t);float best=float.MaxValue,at=0;for(int i=0;i<path.Count;i++){float d=(path[i]-click).sqrMagnitude;if(d<best){best=d;at=along[i];}}return at;}
 }
 public sealed class TrackSave:SerializableDataExtensionBase {
  public override void OnSaveData(){if(CitiesStreetRacing.TwoCopies.Down)return;try{serializableDataManager.SaveData("RaceLab.Tracks.v1",LabRaces.Write());}catch(Exception ex){Debug.LogError("[RaceLab] Tracks save: "+ex);}}
  public override void OnLoadData(){try{LabRaces.Read(serializableDataManager.LoadData("RaceLab.Tracks.v1"));}catch(Exception ex){Debug.LogError("[RaceLab] Tracks load: "+ex);}}
 }
 // Click tools: drag strip (start, end), dirt track (waypoints; Enter or right-click to close), ramp (on a dirt track).
 public sealed class TrackTool:ToolBase {
  internal static int Kind;internal static ToolBase Previous;static Vector3 first;static bool haveFirst;static DirtTrack building;internal static DirtTrack RampTarget;
  public static void Begin(int kind){Kind=kind;haveFirst=false;building=kind==2?new DirtTrack{Name="Dirt track "+(LabRaces.Tracks.Count+1)}:null;ToolController c=ToolsModifierControl.toolController;TrackTool t=c.gameObject.GetComponent<TrackTool>()??c.gameObject.AddComponent<TrackTool>();if(!(c.CurrentTool is TrackTool||c.CurrentTool is CitiesStreetRacing.RaceTool))Previous=c.CurrentTool; /* (never itself or the Race maker's: it could not be left again, and Esc is its own) */c.CurrentTool=t;LabRaces.Status=kind==1?"Click the start of the drag strip (Esc: stop).":kind==2?"Click your way round the loop, one point after the other (Enter or right-click: done).":"Click the track where the ramp goes (Enter or right-click: done).";}
  void Finish(){if(Kind==2&&building!=null&&building.Points.Count>=3){LabRaces.Tracks.Add(building);DirtTrack b=building;LabRaces.Status="Dirt track saved ("+b.Points.Count+" points). Add ramps, then start a race.";}else if(Kind==2)LabRaces.Status="Not saved: a dirt track needs 3 points or more.";building=null;ToolsModifierControl.toolController.CurrentTool=Previous!=null?Previous:ToolsModifierControl.GetTool<DefaultTool>();}
  protected override void OnToolGUI(Event e){if(e.type==EventType.KeyDown&&(e.keyCode==KeyCode.Escape||e.keyCode==KeyCode.Return)||e.type==EventType.MouseDown&&e.button==1){LabRaces.Status="";Finish();e.Use();return;}
   if(e.type!=EventType.MouseDown||e.button!=0||UIView.IsInsideUI())return;Camera cam=Camera.main;if(cam==null)return;RaycastInput input=new RaycastInput(cam.ScreenPointToRay(Input.mousePosition),10000f);RaycastOutput o;if(!RayCast(input,out o))return;Vector3 p=o.m_hitPos;e.Use();
   if(Kind==1){if(!haveFirst){first=p;haveFirst=true;LabRaces.Status="Now click the finish end of the strip.";return;}float len=Vector3.Distance(first,p);if(len<DragRules.MinLength||len>DragRules.MaxLength){LabRaces.Status="A drag strip must be "+DragRules.MinLength+"-"+DragRules.MaxLength+" m long (this one: "+(int)len+" m).";haveFirst=false;return;}
    Strip s=new Strip{A=first,B=p,Name="Drag strip "+(LabRaces.Strips.Count+1)+" ("+(int)len+" m)"};LabRaces.Strips.Add(s);LabRaces.Status="Drag strip saved.";Finish();return;}
   if(Kind==2){building.Points.Add(p);LabRaces.Status=building.Points.Count+(building.Points.Count==1?" point":" points")+" so far (Enter or right-click closes the loop).";return;}
   if(Kind==3&&RampTarget!=null){DirtTrack t=RampTarget;float d=LabRaces.RampDistance(t,p);t.Ramps.Add(d);LabRaces.Status="Ramp placed: "+t.Ramps.Count+" on this track (Enter or right-click: done).";}}
 }
 // Main thread: drives the lab races, draws the cars, strips, tracks and ramps, and the drag/dirt window.
 public sealed class LabRaceVisuals:MonoBehaviour {
  public static bool Open;internal static LabRaceVisuals Live;Strip[] strips=new Strip[0];DirtTrack[] tracks=new DirtTrack[0];string[] board=new string[0],logLines=new string[0];string status="";int mode;readonly Dictionary<object,GameObject> built=new Dictionary<object,GameObject>();Material asphalt,line,dirt,wood,light;readonly List<Light> tree=new List<Light>();
  void Start(){Shader s=Shader.Find("Diffuse")??Shader.Find("Standard");asphalt=new Material(s){color=new Color(.09f,.09f,.1f)};line=new Material(s){color=new Color(.95f,.95f,.95f)};dirt=new Material(s){color=new Color(.42f,.31f,.2f)};wood=new Material(s){color=new Color(.5f,.36f,.22f)};light=new Material(s){color=new Color(.2f,.2f,.2f)};}
  void Update(){float dt=SimulationManager.instance.SimulationPaused?0:Math.Min(Time.deltaTime,.1f);if(dt>0)LabRaces.Tick(dt);Scenery();} // main thread: these cars are not in the game's simulation
  void LateUpdate(){try{LabRaces.Render(RenderManager.instance.CurrentCameraInfo);}catch(Exception){}TreeLights();}
  void Scenery(){HashSet<object> keep=new HashSet<object>();foreach(Strip s in LabRaces.Strips.ToArray()){keep.Add(s);if(!built.ContainsKey(s))built[s]=BuildStrip(s);}
   foreach(DirtTrack t in LabRaces.Tracks.ToArray()){keep.Add(t);GameObject g;int key=t.Points.Count*1000+t.Ramps.Count*10+t.Surface;if(built.TryGetValue(t,out g)&&g!=null&&g.name.EndsWith("#"+key))continue;if(g!=null)Destroy(g);built[t]=BuildTrack(t,key);}
   foreach(DirtStrip d in TrackDays.Shown){keep.Add(d.Of);if(!built.ContainsKey(d.Of))built[d.Of]=DirtShow.Build(d.Course,d.Whole,"Race Lab dirt",d.Jumps);}
   foreach(object k in new List<object>(built.Keys))if(!keep.Contains(k)){Destroy(built[k]);built.Remove(k);}}
  GameObject Quad(Transform p,Vector3 a,Vector3 b,float width,float y,Material m){Vector3 d=b-a;d.y=0;float len=d.magnitude;GameObject o=GameObject.CreatePrimitive(PrimitiveType.Cube);Destroy(o.GetComponent<Collider>());o.transform.SetParent(p,false);o.transform.position=(a+b)*.5f+Vector3.up*y;o.transform.rotation=Quaternion.LookRotation(d.normalized);o.transform.localScale=new Vector3(width,.02f,len);o.GetComponent<Renderer>().sharedMaterial=m;return o;}
  GameObject BuildStrip(Strip s){GameObject root=new GameObject("Race Lab drag strip");Vector3 a=s.A,b=s.B;float y=.06f;Vector3 dir=(b-a);dir.y=0;dir.Normalize();Vector3 right=new Vector3(dir.z,0,-dir.x);
   Quad(root.transform,a,b,DragRules.Lane*2+2f,y,asphalt);Quad(root.transform,a,b,.15f,y+.01f,line);Quad(root.transform,a+right*(DragRules.Lane+.8f),b+right*(DragRules.Lane+.8f),.15f,y+.01f,line);Quad(root.transform,a-right*(DragRules.Lane+.8f),b-right*(DragRules.Lane+.8f),.15f,y+.01f,line);
   Quad(root.transform,a-right*(DragRules.Lane+.8f),a+right*(DragRules.Lane+.8f),.6f,y+.015f,line).transform.rotation=Quaternion.LookRotation(right);Quad(root.transform,b-right*(DragRules.Lane+.8f),b+right*(DragRules.Lane+.8f),1.2f,y+.015f,line).transform.rotation=Quaternion.LookRotation(right);
   // the tree: a pole between the lanes with three ambers and a green per lane
   GameObject pole=GameObject.CreatePrimitive(PrimitiveType.Cube);Destroy(pole.GetComponent<Collider>());pole.transform.SetParent(root.transform,false);pole.transform.position=a-dir*1.5f+Vector3.up*1.6f;pole.transform.localScale=new Vector3(.25f,3.2f,.25f);pole.GetComponent<Renderer>().sharedMaterial=light;
   for(int lane=-1;lane<=1;lane+=2)for(int k=0;k<4;k++){GameObject bulb=GameObject.CreatePrimitive(PrimitiveType.Sphere);Destroy(bulb.GetComponent<Collider>());bulb.transform.SetParent(root.transform,false);bulb.transform.position=a-dir*1.5f+right*lane*.35f+Vector3.up*(2.8f-k*.45f);bulb.transform.localScale=Vector3.one*.28f;bulb.GetComponent<Renderer>().sharedMaterial=light;Light l=bulb.AddComponent<Light>();l.type=LightType.Point;l.range=4f;l.intensity=0;l.color=k<3?new Color(1,.7f,.1f):new Color(.2f,1,.3f);tree.Add(l);}
   return root;}
  static GameObject BuildTrack(DirtTrack t,int key){RaceCourse k=null;try{k=TrackDays.CourseOf(t,1);}catch(Exception ex){Debug.LogWarning("[RaceLab] "+t.Name+": "+ex.Message);}return DirtShow.Build(k,true,"Race Lab dirt track #"+key);}
  void TreeLights(){tree.RemoveAll(l=>l==null);int stage=LabRaces.Mode==1?LabRaces.TreeStage:0;for(int i=0;i<tree.Count;i++){int k=i%4;bool on=k<3?stage==k+1:stage==4;tree[i].intensity=on?3f:0f;}}
  // the RaceWay Lab section's Drag & dirt tab (inside the panel's scroll view); lists snapshot at Layout
  void Awake(){Live=this;useGUILayout=false;}
  // what to click, on the screen while a strip or a track is being laid out (the panel may be out of the way)
  void OnGUI(){if(Event.current.type!=EventType.Repaint||CitiesStreetRacing.RacerMode.On)return;ToolController tc=ToolsModifierControl.toolController;string t=LabRaces.Status;if(tc==null||!(tc.CurrentTool is TrackTool)||string.IsNullOrEmpty(t))return;float k=Hud.K,w=Hud.Wide(t,14f)+56f*k;Rect r=new Rect((Screen.width-w)*.5f,84f*k,w,36f*k);Hud.Panel(r,Ui.Accent);Ui.Icon(new Rect(r.x+16f*k,r.y,18f*k,r.height),Ic.Pin,Ui.Accent);Hud.Text(new Rect(r.x+42f*k,r.y,w,r.height),t,14f,Color.white);}
  static readonly string[] dirtNames={"Dirt all round","Rallycross (dirt and tarmac)"};static DayRow[] dayRows=new DayRow[0];static string dayTitle="",dayStatus="";static string[] dayLog=new string[0];static int dayFor;
  // Races off the streets: the one that is on, pop-up tracks, and what starts by itself (also on the stadium page).
  internal static void DayBoard(){if(Event.current.type==EventType.Layout){dayRows=TrackDays.Board;dayTitle=TrackDays.Title;dayStatus=TrackDays.Status;dayLog=TrackDays.Log;}
   if(dayRows.Length==0)return;Ui.BeginCard(dayTitle,Ic.Live);for(int i=0;i<dayRows.Length;i++){DayRow r=dayRows[i];GUILayout.BeginHorizontal();Ui.Pill((i+1).ToString(),r.Out?Ui.Bad:r.Done?Ui.Good:Ui.Quiet);GUILayout.Label(r.Name,Ui.Bold,GUILayout.Width(Ui.Px(130)));GUILayout.Label(r.Text,Ui.Small);GUILayout.EndHorizontal();}
   GUILayout.BeginHorizontal();if(Ui.Button(Ic.Pin,"Go there",null,32f)){CameraController cc=ToolsModifierControl.cameraController;if(cc!=null){cc.ClearTarget();cc.m_targetPosition=TrackDays.Where;cc.m_targetSize=Mathf.Min(cc.m_targetSize,220f);}}if(Ui.Button(Ic.Stop,"Stop the races",Ui.Danger,32f))SimulationManager.instance.AddAction(delegate{TrackDays.StopAll();});GUILayout.EndHorizontal();Ui.EndCard();}
  static void DayCards(){DayBoard();
   Ui.BeginCard("Pop-up track",Ic.Flag);TrackDays.Surface=Ui.Tabs(TrackDays.Surface-1,dirtNames)+1;Ui.Hint("A track with jumps is laid out on open ground somewhere in your city, raced on, and gone again. It needs about 150 by 150 meters without trees.");
   if(Ui.Button(Ic.Play,"Race on a pop-up track",Ui.Primary,36f)){int s=TrackDays.Surface,l=TrackDays.Laps,c=TrackDays.Cars;SimulationManager.instance.AddAction(delegate{TrackDays.PopUp(s,l,c,false);});}Ui.EndCard();Chances();
   if(dayLog.Length>0)Ui.Section("From the tracks",Ic.Clock);for(int i=dayLog.Length-1;i>=0&&i>=dayLog.Length-10;i--)GUILayout.Label(dayLog[i],Ui.Body);}
  internal static void Chances(){Ui.BeginCard("By themselves",Ic.Clock);TrackDays.Random=Ui.Switch(TrackDays.Random,"Random dirt, rallycross and stadium races","Every few minutes one starts by itself: on your dirt tracks, at a stadium that is free, or on a pop-up track. They cost the city nothing.");
   if(TrackDays.Random){TrackDays.Every=Ui.Slider("About every",TrackDays.Every,2f,30f,TrackDays.Every.ToString("0")+" minutes",null,8f);TrackDays.PopUps=Ui.Switch(TrackDays.PopUps,"Also on pop-up tracks","Tracks laid out by chance on open ground.");}
   TrackDays.RaceDays=Ui.Switch(TrackDays.RaceDays,"Random official race days","The expansion's own events, about every half an hour, each on tarmac, dirt or both. The city pays the prize money of each one, as for any race day.");Ui.EndCard();}
  internal static void Tab(){if(Live!=null)Live.Body();else Ui.Empty(Ic.Road,"Drag and dirt racing starts with a city","Load a city first.");}
  void Body(){if(Event.current.type==EventType.Layout){strips=LabRaces.Strips.ToArray();tracks=LabRaces.Tracks.ToArray();board=LabRaces.Board();logLines=LabRaces.Log;mode=LabRaces.Mode;status=LabRaces.Status;}
   if(mode!=0){Ui.Section("Racing now",Ic.Live);foreach(string l in board)GUILayout.Label(l,Ui.Body);if(Ui.Button(Ic.Stop,"Stop the race",Ui.Danger))LabRaces.Stop();}
   Ui.Section("Drag strips",Ic.Gauge);if(strips.Length==0)Ui.Empty(Ic.Gauge,"No drag strip yet","It goes over any straight road, 100 to 600 m long: click its start, then its finish.");
   foreach(Strip s in strips){Strip k=s;GUILayout.BeginHorizontal(Ui.Chip);GUILayout.Label(s.Name,Ui.Bold);GUILayout.FlexibleSpace();if(Ui.Button(Ic.Play,"Race 8 cars",Ui.Ghost,30f,true))LabRaces.StartDrag(k);if(Ui.IconButton(Ic.Trash,"Delete this strip",30f,true))LabRaces.Strips.Remove(k);GUILayout.EndHorizontal();}
   if(Ui.Button(Ic.Plus,"New drag strip",Ui.Primary))TrackTool.Begin(1);
   Ui.Section("Dirt tracks",Ic.Route);if(tracks.Length==0)Ui.Empty(Ic.Route,"No dirt track yet","A loop over open ground or gravel roads: click points round it, then Enter.");
   if(tracks.Length>0){TrackDays.Laps=Ui.IntSlider("Laps",TrackDays.Laps,1,10,TrackDays.Laps.ToString(),null,3);TrackDays.Cars=Ui.IntSlider("Cars",TrackDays.Cars,2,TrackDays.Grid,TrackDays.Cars.ToString(),null,6);}
   foreach(DirtTrack t in tracks){DirtTrack k=t;GUILayout.BeginVertical(Ui.Chip);GUILayout.BeginHorizontal();GUILayout.BeginVertical();GUILayout.Label(t.Name,Ui.Bold);GUILayout.Label(t.Ramps.Count==0?"no jumps":t.Ramps.Count==1?"1 jump":t.Ramps.Count+" jumps",Ui.Small);GUILayout.EndVertical();GUILayout.FlexibleSpace();
    if(Ui.Button(Ic.Play,"Race",Ui.Ghost,30f,true)){int laps=TrackDays.Laps,cars=TrackDays.Cars;SimulationManager.instance.AddAction(delegate{TrackDays.OnTrack(k,laps,cars,false);});}if(Ui.Button(Ic.Plus,"Jumps",Ui.Ghost,30f,true)){TrackTool.RampTarget=k;TrackTool.Begin(3);}if(Ui.IconButton(Ic.Trash,"Delete this track",30f,true))LabRaces.Drop(k);GUILayout.EndHorizontal();
    k.Surface=Ui.Tabs(k.Surface-1,dirtNames)+1;GUILayout.EndVertical();}
   if(Ui.Button(Ic.Plus,"New dirt track",Ui.Primary))TrackTool.Begin(2);
   Ui.Hint("Dirt races run on the racing engine: the same physics, drivers, damage and nitro as the street racers. Rally cars turn up first.");
   DayCards();
   string[] log=logLines;if(log.Length>0)Ui.Section("What happened",Ic.Clock);for(int i=log.Length-1;i>=0&&i>=log.Length-14;i--)GUILayout.Label(log[i],Ui.Body);if(!string.IsNullOrEmpty(status))Ui.Hint(status);
   }
  void OnDestroy(){foreach(GameObject g in built.Values)if(g!=null)Destroy(g);built.Clear();DirtShow.Free();foreach(Material m in new[]{asphalt,line,dirt,wood,light})if(m!=null)Destroy(m);if(Live==this)Live=null;}
 }
}
