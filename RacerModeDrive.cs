using System;
using System.Collections.Generic;
using UnityEngine;
namespace CitiesStreetRacing {
 // v22, driving: what the mode has to do with how the car feels (RacerModeFeel.cs) - its settings and keys, the white cloud of a
 // purge, sparks under a low car, the few words told once, and the small signs at the dial.
 public sealed partial class RacerMode {
  // ---- the player's choices, kept in the career file ("drive.") ----
  static RmCareer feelOf;static int helpIs=RmCar.Normal;static bool ownGears;
  static void FeelRead(){if(ReferenceEquals(feelOf,Career))return;feelOf=Career;helpIs=Mathf.Clamp(Career.Num("drive.help",RmCar.Normal),0,2);ownGears=Career.Num("drive.gears",0)!=0;}
  static void FeelSet(string k,int v){Career.Set(k,v);if(On||!readCareer)CareerDirty=true;else SaveCareer();}
  public static int DriveHelp{get{FeelRead();return helpIs;}set{FeelRead();value=Mathf.Clamp(value,0,2);if(value==helpIs)return;helpIs=value;FeelSet("drive.help",value);}}
  public static bool OwnGears{get{FeelRead();return ownGears;}set{FeelRead();if(value==ownGears)return;ownGears=value;FeelSet("drive.gears",value?1:0);}}
  // (for the player's car in a Race maker race: asked when its driver sits down)
  internal static int HelpNow(){try{ReadCareer();return DriveHelp;}catch(Exception){return RmCar.Normal;}}
  // A race driven on Real from start to finish pays more.
  public const float RealMore=1.15f;int helpLow=RmCar.Normal;
  float RealPay{get{return Math.Min(helpLow,DriveHelp)>=RmCar.Real?RealMore:1f;}}

  // ---- the hooks (called from RacerModeRoad.cs) ----
  RmCar feelCar;bool purgeDown,toldHot,toldTyres,gearTold;float plume,plumeDue,scrapeDue,limitFor;int feelErrors,bentTold;
  void FeelOops(Exception ex){if(feelErrors++<5)Debug.LogWarning("[RaceLab] Racer mode, how the car feels: "+ex);}
  void FeelIn(){feelErrors=0;feelCar=null;purgeDown=toldHot=toldTyres=gearTold=false;plume=limitFor=0f;bentTold=0;helpLow=DriveHelp;}
  void FeelRace(){helpLow=DriveHelp;if(me!=null)me.C.Warm=Mathf.Min(me.C.Warm,.35f);bentTold=0;} /* (they stood about for the race) */
  void FeelFrame(float dt){if(me==null)return;try{RmCar c=me.C;c.Help=DriveHelp;c.Manual=OwnGears&&!c.S.Bike;if(!ReferenceEquals(c,feelCar)){c.Warm=feelCar==null?0f:.5f;feelCar=c;plume=0f;}
    if(race!=null&&(phase==Phase.Race||phase==Phase.Count))helpLow=Math.Min(helpLow,c.Help);if(c.Nice){c.Nice=false;me.Pops=Math.Max(me.Pops,1);}
    if(plume>0f){plume-=dt;Plume(dt);}if(c.Scraped>0f)ScrapeSparks(c,dt);
    if(c.Hot>.7f&&!toldHot){toldHot=true;Popup("BRAKES TOO HOT: BRAKE EARLIER",3f,new Color(1f,.6f,.3f));}
    if(c.Warm>1.6f&&!toldTyres){toldTyres=true;Popup("TYRES TOO HOT: LET THEM COOL",3f,new Color(1f,.6f,.3f));}
    int bent=c.Bent>.2f?1:c.Bent< -.2f?-1:0;if(bent!=0&&bent!=bentTold)Popup(bent>0?"STEERING BENT: IT PULLS TO THE RIGHT":"STEERING BENT: IT PULLS TO THE LEFT",3f,new Color(1f,.55f,.35f));bentTold=bent;
    limitFor=c.ShiftNow&&me.In.Throttle>.5f&&phase!=Phase.Count?limitFor+dt:0f;if(limitFor>1.5f&&!gearTold){gearTold=true;HudSay(byPad?"Click the right stick: next gear, the left stick: back":"Page Up: next gear, Page Down: back",0);}
   }catch(Exception ex){FeelOops(ex);}}
  // Page Up and Page Down (a click of the right and the left stick) change gear; nitro tapped while it stands is a purge.
  partial void OnKeys_Road(ushort press,ref RmInput i){if(me==null)return;try{RmCar c=me.C;bool down=i.Nitro,tap=down&&!purgeDown;purgeDown=down;
    if(OwnGears){if(Input.GetKeyDown(KeyCode.PageUp)||(press&0x80)!=0)c.Change(1);else if(Input.GetKeyDown(KeyCode.PageDown)||(press&0x40)!=0)c.Change(-1);}
    if(c.Speed<2.5f&&(phase==Phase.Count||i.Hand)){if(tap&&c.Purge()){plume=.5f;sound.Hiss();}i.Nitro=false;}}catch(Exception ex){FeelOops(ex);}}
  // White out of the pipes, up and back.
  void Plume(float dt){RaceFx fx=RaceFx.Me;if(fx==null)return;int n=FxQ.Due(ref plumeDue,70f,dt);if(n<=0)return;Vector3[] pipe=SpotsOf(me).Pipe;if(pipe.Length==0)return;Vector3 back=me.Turned*Vector3.back;
   for(int k=0;k<n;k++)fx.RmDust(me.Drawn+me.Turned*pipe[(k+Time.frameCount)%pipe.Length],back*2.6f+Vector3.up*(1.4f+UnityEngine.Random.value)+UnityEngine.Random.insideUnitSphere*.6f,.9f,1.1f,new Color(.95f,.97f,1f,.5f),1f,true);}
  void ScrapeSparks(RmCar c,float dt){RaceFx fx=RaceFx.Me;if(fx==null)return;int n=FxQ.Due(ref scrapeDue,60f,dt);Vector3 nose=me.Drawn+me.Turned*new Vector3(0f,.12f,c.S.Size.z*.3f),rt=me.Turned*Vector3.right;
   for(int k=0;k<n;k++)fx.RmSpark(nose+rt*((UnityEngine.Random.value-.5f)*c.S.Size.x*.7f),c.V*.5f+(Vector3.up*.7f+UnityEngine.Random.insideUnitSphere)*2f,true);}

  // ---- the menu ----
  static readonly string[] HelpNames={"Easy","Normal","Real"};
  partial void OnMenu_Road(){try{if(menuUi.Pages.Count<=HowPage)return;List<RmItem> l=menuUi.Pages[3].Items;l.Add(RmItem.Heading("Driving"));
    l.Add(RmItem.Pick("Driving help",HelpNames,()=>DriveHelp,v=>DriveHelp=v,"Easy: the car catches slides, brakes a little in fast bends, and nothing gets too hot. Real: only you catch a slide, and races pay 15% more. It counts for slides in Race maker races too."));
    l.Add(RmItem.Flag("Change gear yourself",()=>OwnGears,v=>OwnGears=v,"Page Up and Page Down, or a click of the right and the left stick. Change when the gear turns green and the engine keeps its pull. Not for motorcycles."));
    l=menuUi.Pages[HowPage].Items;for(int k=0;k<FeelText.Length;k+=2){l.Add(RmItem.Heading(FeelText[k]));l.Add(RmItem.Text(FeelText[k+1]));}}catch(Exception ex){FeelOops(ex);}}
  // heading, text, heading, text ..
  internal static readonly string[] FeelText={
   "Ways into a slide","Tap the handbrake as you turn in. Or brake, turn in, and get on the throttle. Or steer one way and then hard the other. A strong car with drive at the back also slides on full throttle. Then keep the throttle down: steer into the bend for a wider angle, against it to close it, all the way over to slide the other way. Let go of the throttle and it straightens.",
   "Driving help and gears","In the settings. Easy catches slides for you and brakes a little in fast bends. Real leaves it all to you and pays 15% more. You can also change gear yourself: Page Up and Page Down, or a click of the right and the left stick. Change when the gear on the dial is green and no pull is lost.",
   "Tyres and brakes","Cold tyres hold a little less for the first half kilometre. A burnout at the start warms them at once. Slide for longer than six seconds and they get too hot, until you let them cool. Hard stops one after the other wear the brakes down too, most of all in a heavy car. Small signs beside the dial show it: blue is cold, orange and red are too hot.",
   "A purge at the start","While you wait at the start, tap the nitro: a white cloud, and your first burn pushes harder. It costs a little of the tank. It also works anywhere you stand with the handbrake on.",
   "Turning on the spot","Back up fast, then steer all the way and pull the handbrake: the car swings round and drives on forward. Get on the throttle as it comes round.",
   "Kerbs and bent steering","A low car scrapes over a kerb at speed and loses a little. An SUV or a truck just rolls over it. A hard knock on a front corner can bend the steering, and the car pulls to that side until you visit a garage or start the next race."};

  // Jumps are shorter since v22: the record starts anew, the old one is kept beside it. (Once.)
  static void OldJump(){if(Career.Num("drive.v",0)>=22)return;string was=Career.Get("best.jump");if(was.Length>0){Career.Set("drive.oldjump",was);Career.Set("best.jump",(string)null);}List<string> old=new List<string>();foreach(string k in Career.Notes.Keys)if(k.StartsWith("time.",StringComparison.Ordinal))old.Add(k);foreach(string k in old){Career.Set("old"+k,Career.Get(k));Career.Set(k,(string)null);} /* (best times too: the cars were lighter and quicker) */Career.Set("drive.v",22);CareerDirty=true;}
 }

 // The small signs beside the dial: tyres that are cold or too hot, brakes that are too hot, a bent steering. Nothing while all is well.
 public sealed partial class RmHud {
  static readonly Color ColdC=new Color(.45f,.75f,1f),HotC=new Color(1f,.62f,.2f);
  void Signs(Vector2 mid,RmCar c){if(!c.Hands)return;if(c.Warm<.97f)Sign(mid,157f,Ic.Tyre,A(ColdC,.45f+.55f*Mathf.Clamp01(1f-c.Warm)));else if(c.Warm>1.4f)Sign(mid,157f,Ic.Tyre,Color.Lerp(HotC,Bad,c.Cooked));
   if(c.Hot>.4f)Sign(mid,132f,Ic.Stop,Color.Lerp(HotC,Bad,(c.Hot-.4f)*2f));if(Math.Abs(c.Bent)>.15f)Sign(mid,107f,Ic.Wheel,Color.Lerp(HotC,Bad,Math.Abs(c.Bent)));}
  void Sign(Vector2 mid,float r,Ic i,Color c){const float a=146f*Mathf.Deg2Rad;float s=19f*S;RmDraw.Icon(new Rect(mid.x+r*S*Mathf.Sin(a)-s*.5f,mid.y-r*S*Mathf.Cos(a)-s*.5f,s,s),i,c);}
 }
}
