using System;
using System.Collections.Generic;
using UnityEngine;
namespace CitiesStreetRacing {
 // The player races too (v13, 2026-11-01; user: "would it be possible for the player to race as well? Using their Xbox One
 // or PS4/PS5 controller or keyboard and mouse in a race. Perhaps add another option where the player can participate and
 // choose any car and have the specs either randomized or use the scroller for their own preferred acceleration,
 // suspension, high speed, braking, weight, and handling. And they can use a classic third person camera").
 // In a Race maker race (racers made for the race) one grid slot is the player's: the chosen model (or a random one),
 // its numbers rolled like any racer's or set with the sliders. The racing engine drives it like every other car - the
 // same physics - but the steering wheel and pedals are the player's (Control, on the simulation thread, from what
 // PlayerSeat reads on the Unity thread); the AI plans around it as a rival. Across the line the AI pulls it over.
 //  Keyboard: W/S or Up/Down throttle and brake (held at a standstill: reverse), A/D or Left/Right steer, Left Shift
 //  nitro, E handbrake, C camera view, Q look back, R back onto the road. Mouse: right button held looks round, the
 //  wheel zooms. Controller (Platform.cs: XInput on Windows, the joystick device on Linux, buttons on a Mac): left stick
 //  steer, RT throttle, LT brake/reverse, A nitro, B handbrake, Y camera view, RB look back, Back reset, right stick looks.
 public static class PlayerDrive {
  // the Race maker's settings (Unity thread; read when a race is made and the car starts)
  public static bool Join;public static string Model="";public static bool Custom;public static int Slot=2; // 0 pole, 1 middle, 2 back
  public static float Accel=.6f,Top=.6f,Handling=.6f,Brakes=.6f,Suspension=.5f,Weight=.5f;
  public static volatile ushort Car; // the player's car in the race (0 none)
  // what the player is doing (written by PlayerSeat on the Unity thread, read on the simulation thread)
  public static volatile float Steer,Throttle,Brake;public static volatile bool Nitro,Handbrake,Pad;static volatile bool reset;
  public static void AskReset(){reset=true;}
  // (v22: over the line, and the player won't wait for the rest: RaceDecide.cs)
  static volatile bool skip;public static void AskSkip(){skip=true;}public static bool TakeSkip(){if(!skip)return false;skip=false;return true;}
  internal static bool TakeReset(){if(!reset)return false;reset=false;return true;}
  public static int GridSlot(int n){return Slot==0?0:Slot==1?n/2:Math.Max(0,n-1);}
  // the chosen model (simulation thread, when the grid is made); none chosen or not found: the car the grid gave it
  internal static VehicleInfo Info(){if(string.IsNullOrEmpty(Model))return null;VehicleInfo v=PrefabCollection<VehicleInfo>.FindLoaded(Model);return v!=null&&v.m_vehicleType==VehicleInfo.VehicleType.Car?v:null;}
  // The player's numbers: rolled like any racer's of the model's class, or the sliders (0-1 each)
  internal static void Shape(RacerStats s){if(!Custom||s==null)return;s.Accel=Mathf.Clamp01(Accel);s.Handling=Mathf.Clamp(.3f+.68f*Handling,.3f,.98f);s.Grip=Mathf.Clamp01(.1f+.85f*Handling);s.Drift=Mathf.Clamp01(1.1f-s.Grip);
   s.Brakes=Mathf.Clamp01(Brakes);s.Suspension=Mathf.Clamp01(Suspension);s.Top=Mathf.Lerp(RacerRules.MinTop+3f,RacerRules.MaxTop-2f,Mathf.Clamp01(Top));}
  // weight: 0.75x-1.35x the car's own; the same engine and brakes (a heavy car pulls and stops slower), the springs
  // scaled so it rides the same
  internal static void Weigh(CarSetup c){if(!Custom)return;float k=Mathf.Lerp(.75f,1.35f,Mathf.Clamp01(Weight));c.Mass*=k;c.DryMass*=k;c.Iz*=k;c.Ix*=k;c.Iy*=k;c.SpringF*=k;c.SpringR*=k;c.DampF*=k;c.DampR*=k;c.BarF*=k;c.BarR*=k;c.Derive();}
  // Every sub-step (simulation thread, RaceEngine.Frame): the player's hands. Steering eases off with speed, as racing
  // games do; the brake held at a standstill selects reverse, the throttle back to drive.
  public static void Control(DriverState d,CarSetup c,CarState st,RaceCourse k,float dt){Hold(d,st,dt);
   if(!d.Away){int h=st.Hint;float s,lat,frac;k.Project(st.Pos,ref h,out s,out lat,out frac);st.Hint=h;d.S=s;d.Lat=lat;} /* (v22: off over the grass his place on the course waits: OpenLand) */
   if(d.Launch>0f){d.Launch-=dt;st.ThrottleCmd=0f;st.BrakeCmd=1f;st.SteerCmd=0f;return;} /* (v22: a start by turns waits for him as for anybody) */
   float u=Math.Abs(st.U),lockNow=c.SteerMax*Mathf.Lerp(1f,.32f,Mathf.Clamp01((u-6f)/30f));st.SteerCmd=Mathf.Clamp(Steer,-1f,1f)*lockNow;
   float thr=Mathf.Clamp01(Throttle),brk=Mathf.Clamp01(Brake);st.Handbrake=Handbrake;
   if(st.Reverse){if(thr>.05f&&st.U>-.5f)st.Reverse=false;else{st.ThrottleCmd=brk;st.BrakeCmd=thr;return;}}
   else if(brk>.3f&&thr<.05f&&u<.6f){st.Reverse=true;st.ThrottleCmd=brk;st.BrakeCmd=0f;return;}
   st.ThrottleCmd=thr;st.BrakeCmd=brk;PlayerSlide.Hold(c,st,Mathf.Clamp(Steer,-1f,1f),thr,lockNow,dt);}
  // Every car step after the plan: nitro from the button (the AI's own choice overridden).
  public static void Plan(DriverState d,CarState st){if(d.Finished||!RaceDriver.NitroEnabled)d.NitroOn=false;}
  // Nitro burns only while the button is held, from one sub-step (18 ms) to the next (v22): let go and the rest stays.
  static void Hold(DriverState d,CarState st,float dt){bool on=Nitro&&Throttle>.05f&&!st.Reverse&&!d.Overheated&&!d.Finished&&RaceDriver.NitroEnabled&&d.NitroTank>(d.NitroOn?0f:.15f);
   if(on){d.NitroTank=Math.Max(0f,d.NitroTank-dt);d.Burnt+=dt;}if(on!=d.NitroOn){d.NitroOn=on;RaceDriver.Kick(st,on);}}
 }

 // The player's seat on the Unity thread: reads the keyboard, mouse and controller, flies a racing game's chase camera
 // behind the car (the game's own camera controller is switched off meanwhile and given back after), and shows the
 // speed, gear, place and the car's state.
 public sealed partial class PlayerSeat:MonoBehaviour {
  CameraController cc;bool owned;int view;float orbitYaw,orbitPitch,zoom=1f,camYaw;Vector3 camPos;bool havePos;Vector3 lastMouse;float fov;
  const int Views=3; // chase, far chase, bumper
  ushort prevButtons;
  void Update(){PadSetup.Tick();if(StreetControls.Open||RaceEditor.Open)Pads.Look();ushort car=PlayerDrive.Car;bool on=car!=0&&RaceEngine.IsPlayer(car);
   if(!on){if(owned)Give();PlayerDrive.Steer=PlayerDrive.Throttle=PlayerDrive.Brake=0f;PlayerDrive.Nitro=PlayerDrive.Handbrake=false;return;}
   if(!owned)Take();bool ends=Watch(car),typed=ends&&Typing; /* (v22, PlayerWatch.cs: over the line the keys hop from car to car) */
   // keyboard
   float steer=0f,thr=0f,brk=0f;bool nitro=false,hand=false,back=false;
   if(Input.GetKey(KeyCode.A)||Input.GetKey(KeyCode.LeftArrow))steer-=1f;if(Input.GetKey(KeyCode.D)||Input.GetKey(KeyCode.RightArrow))steer+=1f;
   if(Input.GetKey(KeyCode.W)||Input.GetKey(KeyCode.UpArrow))thr=1f;if(Input.GetKey(KeyCode.S)||Input.GetKey(KeyCode.DownArrow))brk=1f;
   nitro=Input.GetKey(KeyCode.LeftShift);hand=Input.GetKey(KeyCode.E);back=Input.GetKey(KeyCode.Q);
   if(Input.GetKeyDown(KeyCode.C))view=(view+1)%Views;if(Input.GetKeyDown(KeyCode.R)&&!ends)PlayerDrive.AskReset();
   if(ends&&!typed)WatchHands(car,Input.GetKeyDown(KeyCode.D)||Input.GetKeyDown(KeyCode.RightArrow)?1:Input.GetKeyDown(KeyCode.A)||Input.GetKeyDown(KeyCode.LeftArrow)?-1:0,Input.GetKeyDown(KeyCode.Return)||Input.GetKeyDown(KeyCode.KeypadEnter));
   // mouse: right button looks round, the wheel zooms
   if(Input.GetMouseButton(1)){Vector3 d=Input.mousePosition-lastMouse;orbitYaw+=d.x*.25f;orbitPitch=Mathf.Clamp(orbitPitch-d.y*.15f,-20f,45f);}else if(!ends){orbitYaw=Mathf.MoveTowards(orbitYaw,0f,180f*Time.deltaTime);orbitPitch=Mathf.MoveTowards(orbitPitch,0f,60f*Time.deltaTime);}
   lastMouse=Input.mousePosition;float wheel=Input.mouseScrollDelta.y;if(wheel!=0f)zoom=Mathf.Clamp(zoom*(wheel>0f?.9f:1.1f),.5f,2.5f);
   // controller
   XPad p;bool pad=Pads.Read(out p);PlayerDrive.Pad=pad;
   if(pad){float lx=p.LX/32767f;if(Math.Abs(lx)>.12f)steer=Mathf.Sign(lx)*Mathf.Pow((Math.Abs(lx)-.12f)/.88f,1.4f);
    float rt=p.RT/255f,lt=p.LT/255f;if(rt>.06f)thr=Math.Max(thr,rt);if(lt>.06f)brk=Math.Max(brk,lt);
    ushort b=p.Buttons,pressed=(ushort)(b&~prevButtons);prevButtons=b;
    if((b&0x1000)!=0)nitro=true;if((b&0x2000)!=0||(b&0x4000)!=0)hand=true;if((b&0x200)!=0)back=true;
    if((pressed&0x8000)!=0)view=(view+1)%Views;if((pressed&0x20)!=0&&!ends)PlayerDrive.AskReset();if(ends)WatchHands(car,(pressed&0x200)!=0?1:(pressed&0x100)!=0?-1:0,(pressed&0x1000)!=0);
    float rx=p.RX/32767f,ry=p.RY/32767f;if(ends){float ut=Mathf.Min(Time.unscaledDeltaTime,.1f);if(Math.Abs(rx)>.2f)orbitYaw+=rx*120f*ut;if(Math.Abs(ry)>.2f)orbitPitch=Mathf.Clamp(orbitPitch-ry*50f*ut,-20f,45f);rx=ry=0f;}if(Math.Abs(rx)>.2f)orbitYaw=rx*120f;if(Math.Abs(ry)>.2f)orbitPitch=Mathf.Clamp(-ry*25f,-20f,45f);}
   if(ends){steer=thr=brk=0f;nitro=hand=back=false;}
   PlayerDrive.Steer=Mathf.Clamp(steer,-1f,1f);PlayerDrive.Throttle=thr;PlayerDrive.Brake=brk;PlayerDrive.Nitro=nitro;PlayerDrive.Handbrake=hand;lookBack=back;}
  bool lookBack;
  void Take(){PlayerSlide.Help=RacerMode.HelpNow();cc=ToolsModifierControl.cameraController;Camera cam=Camera.main;if(cam!=null)fov=cam.fieldOfView;if(cc!=null)cc.enabled=false;owned=true;havePos=false;view=0;since=Time.unscaledTime;orbitYaw=orbitPitch=0f;zoom=1f;fovNow=60f;WatchOff();}
  void Give(){owned=false;WatchOff();Camera cam=Camera.main;if(cam!=null&&fov>1f)cam.fieldOfView=fov;
   if(cc!=null){cc.enabled=true;if(havePos)RacerMode.Settle(cc,camPos,cc.m_currentAngle.x,60f);}}
  void OnDestroy(){if(owned)Give();}
  // a racing game's chase camera: behind and above the car, looking a little ahead of it, trailing its heading
  void LateUpdate(){if(!owned)return;Camera cam=Camera.main;ushort car=Seen!=0?Seen:PlayerDrive.Car;if(cam==null||car==0)return;
   ref Vehicle v=ref VehicleManager.instance.m_vehicles.m_buffer[car];if(v.Info==null)return;Vector3 pos;Quaternion rot;v.GetSmoothPosition(car,out pos,out rot);
   Vector3 fw=rot*Vector3.forward;fw.y=0f;if(fw.sqrMagnitude<.01f)fw=Vector3.forward;fw.Normalize();float carYaw=Mathf.Atan2(fw.x,fw.z)*Mathf.Rad2Deg;
   float dt=Mathf.Clamp(Time.deltaTime,0f,.1f);camYaw=Mathf.LerpAngle(camYaw,carYaw,1f-Mathf.Exp(-dt*(view==2?30f:6f)));if(!havePos)camYaw=carYaw;
   float yaw=camYaw+orbitYaw+(lookBack?180f:0f);float off=Feel(car,dt);Quaternion q=Quaternion.Euler(0f,yaw,0f);Vector3 cf=q*Vector3.forward;
   Vector3 size=v.Info.m_generatedInfo!=null?v.Info.m_generatedInfo.m_size:new Vector3(2f,1.5f,4.5f);float len=Math.Max(3.5f,size.z),hei=Math.Max(1.2f,size.y);
   Vector3 want,look;
   if(view==2){want=pos+fw*(len*.5f+.2f)+Vector3.up*(hei*.55f);look=want+cf*20f;cam.fieldOfView=70f;}
   else{float dist=(view==0?len*1.45f+2.2f:len*2.3f+3.5f)*zoom+off,up=(view==0?hei*1.15f+.6f:hei*1.6f+1.4f)*zoom;Quaternion pitch=Quaternion.AngleAxis(orbitPitch,Vector3.Cross(Vector3.up,cf));
    want=pos-pitch*cf*dist+Vector3.up*up;look=pos+cf*3f+Vector3.up*(hei*.6f);cam.fieldOfView=fovNow;
    // never under the ground
    float ground=TerrainManager.instance.SampleDetailHeightSmooth(want);if(want.y<ground+.6f)want.y=ground+.6f;}
   camPos=havePos&&view!=2?Vector3.Lerp(camPos,want,1f-Mathf.Exp(-dt*10f)):want;havePos=true;
   cam.transform.position=camPos;cam.transform.rotation=Quaternion.LookRotation(look-camPos,Vector3.up);}
  // ---- the dash (v20: the overlay kit's): speed, gear, place and lap, the cars before and behind, nitro, health, the
  // car's state; the controls under it at first and whenever the car stands ----
  internal static Rect Dash{get{float k=Hud.K,w=540f*k,h=118f*k;return new Rect(Mathf.Round((Screen.width-w)*.5f),Mathf.Round(Screen.height*.876f-h),w,h);}}
  void Awake(){useGUILayout=false;}
  float since,next,sizeWas;ushort carWas;string gear="",pos="",lap="",ahead="",behind="",state="",padHelp="";int placed;static int errors;
  static readonly string[] keys={"W A S D","Shift","E","C","Q","R"},does={"drive","nitro","handbrake","","look back","back on the road"},viewed={"view: chase","view: far","view: bumper"};
  // the words, four times a second
  void Words(ushort car,float k){carWas=car;sizeWas=k;next=Time.unscaledTime+.25f;int g,gears;RaceEngine.Gear(car,out g,out gears);gear=RaceEngine.Reversing(car)?"R":gears>1?Hud.Num(g):"D";
   placed=0;pos=lap=ahead=behind="";Standing[] all=Street.Standings;foreach(Standing s in all)if(s.Car==car){placed=s.Place;pos=placed>0?TrackRules.Ordinal(placed):"-";lap=s.Laps>1?"lap "+Math.Min(s.Lap,s.Laps)+" of "+s.Laps:"place";RaceShow.Gaps(all,s,out ahead,out behind);break;}
   state=Hud.Fit(RaceEngine.Condition(car),11.5f,512f*k);padHelp=PlayerDrive.Pad?Pads.Help:"";}
  void OnGUI(){if(!owned||RacerMode.On||Event.current.type!=EventType.Repaint)return;Color was=GUI.color;try{Draw(Seen!=0?Seen:PlayerDrive.Car);}catch(Exception ex){GUI.color=was;if(errors++<5)Debug.LogError("[StreetRacing] The driver's dash: "+ex);}}
  void Draw(ushort car){if(car==0)return;float k=Hud.K,now=Time.unscaledTime;if(car!=carWas||k!=sizeWas||now>=next)Words(car,k);bool boost;float tank=RaceEngine.Nitro(car,out boost),hp=RaceEngine.Health(car),kmh=Math.Abs(RaceEngine.Speed(car))*3.6f;
   Rect r=Dash;Hud.Keep(0,r);Hud.Panel(r,boost?Ui.Info:placed>0&&placed<4?Ui.PlaceColour(placed):Ui.Accent);float x=r.x,y=r.y;
   Hud.Text(new Rect(x+14f*k,y+6f*k,116f*k,50f*k),Hud.Num(kmh),46f,boost?Ui.Info:Color.white,TextAnchor.MiddleCenter);Hud.Text(new Rect(x+14f*k,y+54f*k,116f*k,16f*k),"km/h",12f,Ui.Dim,TextAnchor.MiddleCenter);
   Rect box=new Rect(x+142f*k,y+12f*k,46f*k,42f*k);Ui.Fill(box,8f*k,new Color(1f,1f,1f,.08f));Hud.Text(box,gear,28f,Color.white,TextAnchor.MiddleCenter);Hud.Text(new Rect(box.x,y+54f*k,box.width,16f*k),"gear",12f,Ui.Dim,TextAnchor.MiddleCenter);
   Hud.Text(new Rect(x+204f*k,y+14f*k,204f*k,18f*k),ahead,13f,Ui.Text);Hud.Text(new Rect(x+204f*k,y+34f*k,204f*k,18f*k),behind,13f,Ui.Dim);
   if(pos.Length>0){Rect p=new Rect(r.xMax-122f*k,y+10f*k,110f*k,44f*k);Hud.Text(p,pos,36f,placed>0&&placed<4?Ui.PlaceColour(placed):Color.white,TextAnchor.MiddleCenter);Hud.Text(new Rect(p.x,y+54f*k,p.width,16f*k),lap,12f,Ui.Dim,TextAnchor.MiddleCenter);}
   RaceShow.Gauge(x+20f*k,y+76f*k,"Nitro",tank,boost?Ui.AccentHot:Ui.Info,k,194f);RaceShow.Gauge(x+280f*k,y+76f*k,"Health",hp/100f,hp>60f?Ui.Good:hp>30f?Ui.Warn:Ui.Bad,k,194f);Hud.Text(new Rect(x+14f*k,y+95f*k,r.width-28f*k,17f*k),state,11.5f,Ui.Dim,TextAnchor.MiddleCenter);
   if(watch){Prompt(r,k);return;}
   if(kmh<3f)since=Math.Max(since,now-14f);if(now-since<18f)Keys(r,k,Mathf.Clamp01(18f-(now-since)));}
  void Keys(Rect dash,float k,float a){float h=24f*k,y=dash.yMax+5f*k;Color was=GUI.color;GUI.color=new Color(was.r,was.g,was.b,was.a*a);
   if(padHelp.Length>0){float w=Hud.Wide(padHelp,12f)+24f*k;Rect r=new Rect((Screen.width-w)*.5f,y,w,h);Hud.Panel(r,Color.clear);Hud.Text(r,padHelp,12f,Ui.Text,TextAnchor.MiddleCenter);}
   else{float w=12f*k;for(int i=0;i<keys.Length;i++)w+=Hud.Wide(keys[i],11.5f)+Hud.Wide(i==3?viewed[view]:does[i],12f)+34f*k;Rect r=new Rect((Screen.width-w)*.5f,y,w,h);Hud.Panel(r,Color.clear);float x=r.x+10f*k;
    for(int i=0;i<keys.Length;i++){string d=i==3?viewed[view]:does[i];x+=Hud.Chip(x,y+3f*k,keys[i],Ui.Quiet);Hud.Text(new Rect(x,y,400f*k,h),d,12f,Ui.Text);x+=Hud.Wide(d,12f)+14f*k;}}
   GUI.color=was;}
 }
}
