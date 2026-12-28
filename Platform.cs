using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using UnityEngine;
namespace CitiesStreetRacing {
 // Windows, macOS and Linux (v18). What differs between them is kept here: the folder the settings live in, the
 // Ctrl/Cmd key, and how a controller is read.
 public static class Plat {
  public const int Windows=0,Mac=1,Linux=2;
  public static volatile int Os; // set by Init; Windows until then (the offline tests)
  static volatile string folder;
  // Main thread, when the mod is switched on and again when a city loads (Application.platform and the game's folder
  // are asked for once, so the simulation thread never has to).
  public static void Init(){if(folder!=null)return;
   try{RuntimePlatform p=Application.platform;Os=p==RuntimePlatform.OSXPlayer||p==RuntimePlatform.OSXEditor?Mac:p==RuntimePlatform.LinuxPlayer?Linux:Windows;}catch(Exception){}
   try{folder=ColossalFramework.IO.DataLocation.localApplicationData;}catch(Exception ex){Debug.LogWarning("[RaceLab] game folder: "+ex.Message);}SafeFile.Recover(folder);}
  // A settings file in the game's own user folder:
  //  Windows %LOCALAPPDATA%\Colossal Order\Cities_Skylines, Linux ~/.local/share/Colossal Order/Cities_Skylines,
  //  macOS ~/Library/Application Support/Colossal Order/Cities_Skylines.
  // (Before v18 this was Mono's LocalApplicationData on every system. On a Mac that is ~/.local/share, where the game
  //  has no folder, so nothing could be saved there.)
  public static string Data(string name){return Path.Combine(folder??Path.Combine(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"Colossal Order"),"Cities_Skylines"),name);}
  // Ctrl, and on a Mac Cmd as well
  public static bool Ctrl{get{return Input.GetKey(KeyCode.LeftControl)||Input.GetKey(KeyCode.RightControl)||Os==Mac&&(Input.GetKey(KeyCode.LeftCommand)||Input.GetKey(KeyCode.RightCommand));}}
  // a shortcut as the player's keyboard names it
  public static string Keys(string text){return KeysOn(Os,text);}
  public static string KeysOn(int os,string text){return os==Mac?text.Replace("Ctrl+","Cmd+").Replace("Alt+","Option+"):text;}
 }

 // A controller's state, in XInput's terms on every system (PlayerSeat reads only this).
 [StructLayout(LayoutKind.Sequential)] public struct XPad{public ushort Buttons;public byte LT,RT;public short LX,LY,RX,RY;
  public const ushort Up=1,Down=2,Left=4,Right=8,Start=0x10,Back=0x20,LB=0x100,RB=0x200,A=0x1000,B=0x2000,X=0x4000,Y=0x8000;}

 // Reads the player's controller (Unity thread). Windows: XInput. Linux: the kernel's joystick devices, else Unity's
 // buttons. macOS: Unity's buttons.
 public static class Pads {
  [StructLayout(LayoutKind.Sequential)] struct XState{public uint Packet;public XPad Pad;}
  [DllImport("xinput1_4.dll",EntryPoint="XInputGetState")] static extern uint Get14(uint i,out XState s);
  [DllImport("xinput9_1_0.dll",EntryPoint="XInputGetState")] static extern uint Get910(uint i,out XState s);
  static int xinput; // 0 untried, 1 xinput1_4, 2 xinput9_1_0, -1 none
  public static bool Read(out XPad p){
   if(Plat.Os==Plat.Windows)return ReadX(out p);
   if(Plat.Os==Plat.Linux&&LinuxPad.Read(out p))return true;
   return UnityPad.Read(out p);}
  // (xinput1_4 on Windows 8 and later, else the older xinput9_1_0; neither: no controller)
  static bool ReadX(out XPad p){p=default(XPad);XState s;if(xinput<0)return false;
   if(xinput<=1){try{uint r=Get14(0,out s);xinput=1;if(r==0){p=s.Pad;return true;}return false;}catch(Exception){xinput=2;}}
   try{uint r=Get910(0,out s);xinput=2;if(r==0){p=s.Pad;return true;}return false;}catch(Exception){xinput=-1;return false;}}
  // which pads there are, for the help and the set-up (every frame while a panel is open; it looks every 2-3 s)
  internal static void Look(){if(Plat.Os==Plat.Linux)LinuxPad.Look();if(Plat.Os!=Plat.Windows)UnityPad.Look();}
  // whether the pad is read as plain buttons, which the player can choose (PadSetup)
  public static bool ByButtons{get{return Plat.Os==Plat.Mac||Plat.Os==Plat.Linux&&LinuxPad.Count==0;}}
  // v21: whether the D-pad of the pad in use can be read (if not, the words on the screen name the keys instead)
  public static bool Cross{get{return Plat.Os==Plat.Windows||(Plat.Os==Plat.Linux&&LinuxPad.Count>0?LinuxPad.Cross:UnityPad.Cross);}}
  // the controls in one line, for the HUD and the help
  public static string Help{get{return HelpFor(ByButtons,UnityPad.Sony,UnityPad.Custom);}}
  public static string HelpFor(bool byButtons,bool sony,bool custom){
   return !byButtons?"Left stick steer, RT/LT throttle and brake, A nitro, B/X handbrake, Y view, RB look back, Back reset":
    custom?"Left stick steer, the buttons you chose for the rest":
    sony?"Left stick steer, R2/L2 throttle and brake, Cross nitro, Circle/Square handbrake, Triangle view, R1 look back, Share reset":
    "Left stick steer, RB/LB throttle and brake, A nitro, B handbrake, Y view, X look back, Back reset";}
 }

 // ---- Linux: /dev/input/js* ----
 // Unity's joystick axes can't be used for the triggers: an axis has to be in the game's own axis table, which stops at
 // the fifth, and the right trigger is the sixth. The kernel's joystick device gives every axis and button as 8-byte
 // events, and sysfs says which code each number stands for, so any pad with a gamepad layout works: Xbox (cable,
 // dongle, Bluetooth), PlayStation, Switch Pro, Steam's virtual pad. One background thread per pad waits for events.
 public sealed class LinuxPad {
  // input-event codes (linux/input-event-codes.h)
  const int AbsX=0,AbsY=1,AbsZ=2,AbsRX=3,AbsRY=4,AbsRZ=5,AbsGas=9,AbsBrake=10,South=0x130,East=0x131,North=0x133,West=0x134,TL=0x136,TR=0x137,TL2=0x138,TR2=0x139,Select=0x13a,StartKey=0x13b,HatX=16,HatY=17,PadUp=0x220,PadDown=0x221,PadLeft=0x222,PadRight=0x223;
  readonly int[] axisCode,buttonCode;readonly bool positional; // positional: North is the top button (Sony, Nintendo); the Xbox driver calls X North and Y West
  readonly bool gas,sticks;readonly int[] abs=new int[64];readonly bool[] key=new bool[0x300];volatile int moved;volatile bool gone;string path;
  // which input codes a sysfs capability line has: hexadecimal machine words, the highest first
  public static bool[] Bits(string caps,int count,int word){bool[] b=new bool[count];string[] w=caps.Trim().Split(new[]{' '},StringSplitOptions.RemoveEmptyEntries);
   for(int k=0;k<w.Length;k++){ulong v=ulong.Parse(w[w.Length-1-k],System.Globalization.NumberStyles.HexNumber,System.Globalization.CultureInfo.InvariantCulture);
    for(int i=0;i<word;i++)if((v>>i&1UL)!=0&&k*word+i<count)b[k*word+i]=true;}return b;}
  // The kernel (joydev.c) numbers the axes in code order, and the buttons from 0x120 up first, then 0x100-0x11f.
  // Null: not a gamepad (a wheel, a flight stick, a pad's motion sensors).
  public static LinuxPad From(string absCaps,string keyCaps,string vendor,int word){
   bool[] a=Bits(absCaps,64,word),k=Bits(keyCaps,0x300,word);if(!k[South]||!a[AbsX])return null;
   List<int> ax=new List<int>(),bt=new List<int>();for(int i=0;i<64;i++)if(a[i])ax.Add(i);for(int i=0x120;i<0x300;i++)if(k[i])bt.Add(i);for(int i=0x100;i<0x120;i++)if(k[i])bt.Add(i);
   vendor=(vendor??"").Trim().ToLowerInvariant();return new LinuxPad(ax.ToArray(),bt.ToArray(),vendor=="054c"||vendor=="057e",a){HasCross=a[HatX]&&a[HatY]||k[PadUp]&&k[PadDown]};}
  public bool HasCross{get;private set;}
  LinuxPad(int[] ax,int[] bt,bool pos,bool[] has){axisCode=ax;buttonCode=bt;positional=pos;gas=has[AbsGas]&&has[AbsBrake];sticks=has[AbsRX]&&has[AbsRY];
   triggers=gas||sticks&&has[AbsZ]&&has[AbsRZ];if(triggers){abs[gas?AbsGas:AbsRZ]=abs[gas?AbsBrake:AbsZ]=-32767;}}
  readonly bool triggers;
  // one event: time (4 bytes), value (2), type (1 button, 2 axis, +0x80 the state when it was opened), number
  public void Event(byte[] e){short v=(short)(e[4]|e[5]<<8);int type=e[6],n=e[7];
   if((type&0x7f)==2){if(n<axisCode.Length)abs[axisCode[n]]=v;}else if((type&0x7f)==1){if(n<buttonCode.Length)key[buttonCode[n]]=v!=0;}
   if((type&0x80)==0)moved=Environment.TickCount;}
  static byte Trigger(int v){return (byte)Math.Max(0,Math.Min(255,(v+32767)*255/65534));}
  static short Axis(int v){return (short)Math.Max(-32767,Math.Min(32767,v));}
  public XPad State(){XPad p=default(XPad);p.LX=Axis(abs[AbsX]);p.LY=Axis(-abs[AbsY]);
   // (over Bluetooth an Xbox pad has the right stick on Z/RZ and the triggers on gas and brake)
   if(sticks){p.RX=Axis(abs[AbsRX]);p.RY=Axis(-abs[AbsRY]);}else{p.RX=Axis(abs[AbsZ]);p.RY=Axis(-abs[AbsRZ]);}
   if(triggers){p.RT=Trigger(abs[gas?AbsGas:AbsRZ]);p.LT=Trigger(abs[gas?AbsBrake:AbsZ]);}else{p.RT=key[TR2]?(byte)255:(byte)0;p.LT=key[TL2]?(byte)255:(byte)0;}
   int b=0;if(key[South])b|=XPad.A;if(key[East])b|=XPad.B;if(key[positional?West:North])b|=XPad.X;if(key[positional?North:West])b|=XPad.Y;
   if(key[TL])b|=XPad.LB;if(key[TR])b|=XPad.RB;if(key[Select])b|=XPad.Back;if(key[StartKey])b|=XPad.Start;
   // (the D-pad is a pair of axes on most pads, four buttons on some)
   if(key[PadUp]||abs[HatY]<-16000)b|=XPad.Up;if(key[PadDown]||abs[HatY]>16000)b|=XPad.Down;if(key[PadLeft]||abs[HatX]<-16000)b|=XPad.Left;if(key[PadRight]||abs[HatX]>16000)b|=XPad.Right;p.Buttons=(ushort)b;return p;}

  static readonly List<LinuxPad> open=new List<LinuxPad>();static float nextLook=-1f;
  public static int Count{get{return open.Count;}} // (Unity thread)
  public static bool Cross{get;private set;} // (the pad read last)
  // the pad touched last (Steam can show one pad twice: the real one and its own)
  internal static bool Read(out XPad p){p=default(XPad);Look();LinuxPad best=null;int now=Environment.TickCount;
   foreach(LinuxPad d in open)if(!d.gone&&(best==null||d.moved!=0&&(best.moved==0||now-d.moved<now-best.moved)))best=d;
   if(best==null)return false;Cross=best.HasCross;p=best.State();return true;}
  // plugged in or taken out: looked for every 3 seconds while someone is driving or setting up
  internal static void Look(){if(Time.realtimeSinceStartup<nextLook)return;nextLook=Time.realtimeSinceStartup+3f;
   for(int i=open.Count-1;i>=0;i--)if(open[i].gone)open.RemoveAt(i);
   for(int i=0;i<8;i++){string at="/dev/input/js"+i;bool have=false;foreach(LinuxPad d in open)if(d.path==at)have=true;if(have)continue;
    try{if(!File.Exists(at))continue;string sys="/sys/class/input/js"+i+"/device/";
     LinuxPad d=From(File.ReadAllText(sys+"capabilities/abs"),File.ReadAllText(sys+"capabilities/key"),Text(sys+"id/vendor"),IntPtr.Size*8);if(d==null)continue;
     d.path=at;FileStream f=new FileStream(at,FileMode.Open,FileAccess.Read,FileShare.ReadWrite,512);open.Add(d);
     System.Threading.Thread t=new System.Threading.Thread(delegate(){d.Listen(f);}){IsBackground=true,Name="RaceLab controller"};t.Start();}
    catch(Exception){}}} // (no rights to it, or it went away: the buttons through Unity are used instead)
  static string Text(string f){try{return File.ReadAllText(f);}catch(Exception){return "";}}
  void Listen(FileStream f){byte[] e=new byte[8];try{using(f)while(true){int n=0;while(n<8){int r=f.Read(e,n,8-n);if(r<=0)return;n+=r;}Event(e);}}catch(Exception){}finally{gone=true;}}
 }

 // ---- macOS (and Linux without a joystick device): Unity's own joystick input ----
 // The stick is axis 1 of the game's axis table ("Horizontal"), the right stick on a Mac axis 3 ("ZoomCamera"). The
 // triggers aren't in that table, so throttle and brake are buttons: R2/L2 on a PlayStation pad, RB/LB on an Xbox one.
 // The numbers differ between pads and macOS drivers; PadSetup lets the player press their own.
 public static class UnityPad {
  public const int Throttle=0,Brake=1,Nitro=2,Handbrake=3,View=4,LookBack=5,Reset=6,Actions=7;
  public static readonly string[] Names={"Throttle","Brake","Nitro","Handbrake","Camera view","Look back","Back on the road"};
  // the buttons of each action, per pad (Unity's joystick button numbers)
  static readonly int[][] SonyPad={new[]{7},new[]{6},new[]{1},new[]{2,0},new[]{3},new[]{5},new[]{8}},
   MacXbox={new[]{7,14},new[]{6,13},new[]{0,16},new[]{1,17},new[]{4,19},new[]{3,18},new[]{10}}, // macOS's own driver, or the 360Controller driver (13 and up)
   MacXboxDriver={new[]{14},new[]{13},new[]{16},new[]{17},new[]{19},new[]{18},new[]{10}},
   LinuxXbox={new[]{5},new[]{4},new[]{0},new[]{1},new[]{3},new[]{2},new[]{6}};
  // v21: Start and the D-pad (up, down, left, right), and L1 where it isn't the brake, as far as each kind gives them as buttons (on the others the
  // D-pad is an axis the game doesn't know). Not for the player to choose: a pad with buttons of their own has none of these.
  static readonly int[][] SonyMore={new[]{9},null,null,null,null,new[]{4}},MacXboxMore={new[]{11,9},null,null,null,null,null},MacXboxDriverMore={new[]{9},new[]{5},new[]{6},new[]{7},new[]{8},null},LinuxXboxMore={new[]{7},new[]{13},new[]{14},new[]{11},new[]{12},null};
  static readonly int[] MoreBits={XPad.Start,XPad.Up,XPad.Down,XPad.Left,XPad.Right,XPad.LB};public const int Mores=6;
  public static int[] More(int os,bool sony,bool driver,int which){return (sony?SonyMore:os!=Plat.Mac?LinuxXboxMore:driver?MacXboxDriverMore:MacXboxMore)[which];}
  public static bool CrossOf(int os,bool sony,bool driver,bool custom){return !custom&&More(os,sony,driver,1)!=null;}
  public static bool Cross{get{return CrossOf(Plat.Os,Sony,driver,Custom);}}
  static bool present,driver;static float nextLook=-1f;static int[] binds;
  public static bool Sony{get;private set;}
  public static bool IsSony(string name){string n=(name??"").ToLowerInvariant();return n.Contains("sony")||n.Contains("dualshock")||n.Contains("dualsense")||n.Contains("playstation")||n.Contains("wireless controller")&&!n.Contains("xbox");}
  public static bool Custom{get{foreach(int b in Binds)if(b>=0)return true;return false;}}
  static int[] Binds{get{if(binds==null)binds=Load();return binds;}}
  public static int[] Layout(int os,bool sony,bool driver,int action){return (sony?SonyPad:os!=Plat.Mac?LinuxXbox:driver?MacXboxDriver:MacXbox)[action];}
  // The pad from which buttons are down, the left stick and the right stick (pure; the tests call it). bind: the
  // player's own button for each action, -1 the layout's.
  public static XPad Make(bool[] down,float x,float look,int os,bool sony,bool driver,int[] bind){XPad p=default(XPad);
   p.LX=(short)(Mathf.Clamp(x,-1f,1f)*32767f);p.RX=(short)(Mathf.Clamp(look,-1f,1f)*32767f);
   if(On(down,Throttle,os,sony,driver,bind))p.RT=255;if(On(down,Brake,os,sony,driver,bind))p.LT=255;int b=0;
   if(On(down,Nitro,os,sony,driver,bind))b|=XPad.A;if(On(down,Handbrake,os,sony,driver,bind))b|=XPad.B;if(On(down,View,os,sony,driver,bind))b|=XPad.Y;
   if(On(down,LookBack,os,sony,driver,bind))b|=XPad.RB;if(On(down,Reset,os,sony,driver,bind))b|=XPad.Back;
   bool own=false;if(bind!=null)for(int i=0;i<bind.Length;i++)if(bind[i]>=0)own=true;if(!own)for(int k=0;k<Mores;k++){int[] m=More(os,sony,driver,k);if(m!=null)foreach(int i in m)if(i<down.Length&&down[i])b|=MoreBits[k];}p.Buttons=(ushort)b;return p;}
  static bool On(bool[] down,int action,int os,bool sony,bool driver,int[] bind){if(bind!=null&&bind[action]>=0)return bind[action]<down.Length&&down[bind[action]];
   foreach(int i in Layout(os,sony,driver,action))if(i<down.Length&&down[i])return true;return false;}
  static readonly bool[] now=new bool[20];
  internal static void Look(){if(Time.realtimeSinceStartup<nextLook)return;nextLook=Time.realtimeSinceStartup+2f;present=false;foreach(string n in Input.GetJoystickNames())if(!string.IsNullOrEmpty(n)){present=true;Sony=IsSony(n);break;}}
  internal static bool Read(out XPad p){p=default(XPad);Look();
   if(!present)return false;for(int i=0;i<20;i++){now[i]=Input.GetKey((KeyCode)((int)KeyCode.JoystickButton0+i));if(i>=16&&now[i])driver=true;}
   p=Make(now,Axis("Horizontal"),Plat.Os==Plat.Mac?Axis("ZoomCamera"):0f,Plat.Os,Sony,driver,Binds);return true;}
  static float Axis(string name){try{return Input.GetAxisRaw(name);}catch(Exception){return 0f;}} // (an axis the game's table hasn't got throws)
  // the player's own buttons, in RaceLab.pad: seven numbers, -1 the layout's
  static int[] Load(){int[] b=new int[Actions];for(int i=0;i<b.Length;i++)b[i]=-1;try{string f=Plat.Data("RaceLab.pad");if(File.Exists(f)){string[] p=File.ReadAllText(f).Trim().Split(' ');int v;for(int i=0;i<b.Length&&i<p.Length;i++)if(int.TryParse(p[i],out v)&&v>=-1&&v<20)b[i]=v;}}
   catch(Exception ex){Debug.LogWarning("[RaceLab] controller buttons: "+ex.Message);}return b;}
  internal static void Use(int[] b){binds=b;try{string[] p=new string[b.Length];for(int i=0;i<b.Length;i++)p[i]=b[i].ToString();SafeFile.Lines(Plat.Data("RaceLab.pad"),string.Join(" ",p));}catch(Exception ex){Debug.LogWarning("[RaceLab] controller buttons: "+ex.Message);}}
  internal static void UseLayout(){int[] b=new int[Actions];for(int i=0;i<b.Length;i++)b[i]=-1;Use(b);}
 }

 // "Press the button for ..." (Race maker, You race too): for a pad whose numbers no layout knows.
 public static class PadSetup {
  static int step=-1;static int[] chosen;
  public static bool Running{get{return step>=0;}}
  public static string Asking{get{return step>=0?UnityPad.Names[step]:"";}}
  public static void Begin(){step=0;chosen=new int[UnityPad.Actions];}
  public static void Cancel(){step=-1;}
  // every frame (PlayerSeat.Update)
  internal static void Tick(){if(step<0)return;for(int i=0;i<20;i++)if(Input.GetKeyDown((KeyCode)((int)KeyCode.JoystickButton0+i))){chosen[step]=i;if(++step>=UnityPad.Actions){step=-1;UnityPad.Use(chosen);}return;}}
 }
}
