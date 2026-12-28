using System;
using System.Collections.Generic;
using UnityEngine;
namespace CitiesStreetRacing {
 // Racer mode (v22): blinkers, a broken headlight, driving without lights, and another engine's sound for a car. (The rules: RacerModeLightRules.cs.)
 public sealed partial class RacerMode {
  sealed partial class Ride {internal int Side,Eyes,Engine=-1;internal float SideFor;bool dark_;internal bool Dark{get{return dark_||Off;}set{dark_=value;}}} /* (v25: with the engine off, RacerModeHunt.cs) */ // Side: blinks, -1 left, 1 right; Eyes: its broken headlight, 1 left, 2 right; Dark: drives without lights; Engine: whose sound it has (EngineSwap; -1 not looked up yet)
  // What colour its headlights are, for whoever paints cars to fill in: hue 0-1, and how strong (0: the white they come with).
  static partial void HeadHue(Ride r,ref float hue,ref float sat);
  static bool Tinted(Ride r,out float h,out float s){h=.6f;s=0f;HeadHue(r,ref h,ref s);return s>.001f;}
  static Color HeadOf(Ride r,Color white){float h,s;return Tinted(r,out h,out s)?Color.Lerp(white,Color.HSVToRGB(Mathf.Repeat(h,1f),1f,1f),Mathf.Clamp01(s)*.6f):white;}

  // ---- the beams ----
  // A model's own headlights are the game's: always both, always white. A car with one broken, with none on or with coloured ones is drawn without them, and gets ours.
  struct Bare {internal VehicleInfo.Effect[] Of,Without;}
  static readonly Dictionary<VehicleInfo,Bare> unlit=new Dictionary<VehicleInfo,Bare>();
  static bool OwnBeams(Ride r){float h,s;return r.Dark||r.Eyes!=0||Tinted(r,out h,out s);}
  // Before it is drawn: what to put back after (null: nothing was changed). The list keeps its length, so whoever is going through it is not disturbed.
  static VehicleInfo.Effect[] LampsOff(Ride r){VehicleInfo v=r.Info;VehicleInfo.Effect[] all=v.m_effects;if(all==null||!OwnBeams(r)||(RmLights.Own(v)&1)==0)return null;Bare b;if(!unlit.TryGetValue(v,out b)||!ReferenceEquals(b.Of,all)){b.Of=all;b.Without=(VehicleInfo.Effect[])all.Clone();for(int i=0;i<all.Length;i++)if((all[i].m_vehicleFlagsRequired&(Vehicle.Flags.Emergency1|Vehicle.Flags.Emergency2))==0&&CarPorts.HasHead(all[i].m_effect,0))b.Without[i].m_effect=null;unlit[v]=b;}v.m_effects=b.Without;return all;}
  void HeadBeams(Ride r,Vector3 p,Quaternion q,Vector3 fw,int own){if(r.Dark)return;LampSpots s=SpotsOf(r);int n=s.Head.Length;bool one=r.Eyes!=0&&n==2;Vector3 mid=one?s.Head[r.Eyes==1?1:0]:s.HeadMid;
   if(r==me&&!garage)RmLights.Spot(p+q*mid+fw*.05f,fw-Vector3.up*.05f,HeadOf(r,new Color(1f,.97f,.9f)),FxTune.FarPower*dark*(one?.55f:1f),FxTune.FarRange,FxTune.FarAngle,false);
   if((own&1)!=0&&!OwnBeams(r))return;for(int i=0;i<n;i++)if(!one||i!=r.Eyes-1)RmLights.Spot(p+q*s.Head[i]+fw*.05f,fw-Vector3.up*.09f,HeadOf(r,new Color(1f,.96f,.88f)),FxTune.HeadPower*dark,FxTune.HeadRange,FxTune.HeadAngle,true);}

  // ---- one eye ----
  void EyeHit(Ride r,RmHit h){RmCar c=r.C;if(c.S.Bike||c.Ramming)return;Vector3 d=h.At-c.P;int e=LightRules.Breaks(Vector3.Dot(d,c.Forward),Vector3.Dot(d,c.Right),c.S.Size.z*.5f,c.S.Size.x*.5f,h.Speed,h.Kind,r.Eyes);if(e==0)return;r.Eyes=e;if(r==me&&dark>.35f)Popup(e==1?"LEFT HEADLIGHT BROKEN":"RIGHT HEADLIGHT BROKEN",1.8f,new Color(1f,.8f,.5f));}

  // ---- blinkers ----
  static readonly Color Amber=new Color(1f,.55f,.08f);
  void SideStep(Ride r,float dt){int want=0;RmCar c=r.C;if(r==me)want=LightRules.Asks(r.In.Steer,c.Speed,c.Reverse,c.Drifting||c.Burn>.05f||r.In.Hand);else if(!r.Cop&&r.Pilot!=null&&r.Pilot.L!=null&&c.Speed>1f&&c.Speed<22f)want=LightRules.Turning(LightRules.Bend(r.Pilot.L.KC,RmLine.Step,r.Pilot.Along,14f+c.Speed*1.6f),r.Side);r.Side=LightRules.Hold(r.Side,want,ref r.SideFor,dt);}
  static bool Winks(Ride r){return r.Side!=0&&LightRules.Blink(RaceFx.Clock+r.Slot*.13f);}
  // (many models have no blinkers painted on: a small amber glow at that side's lamps as well)
  void SideGlow(RenderManager.CameraInfo info,Ride r,Vector3 p,Quaternion q,float d2){if(d2>70f*70f||FxQ.Level==0||!Winks(r)||r==me&&view>=2)return;LampSpots s=SpotsOf(r);Vector3 b=p+Vector3.up*SwayOf(r.C).y,f=q*Vector3.forward;int k=r.Side>0?1:0;if(s.Head.Length==2)AmberAt(info,b+q*(s.Head[k]+new Vector3(r.Side*.09f,0f,0f)),f);if(s.Tail.Length==2)AmberAt(info,b+q*(s.Tail[k]+new Vector3(r.Side*.05f,0f,0f)),-f);}
  static void AmberAt(RenderManager.CameraInfo info,Vector3 at,Vector3 way){float face=Vector3.Dot(way,(info.m_position-at).normalized);if(face>.05f)FxDraw.Halo(at+way*.04f,info.m_rotation,.26f,Amber,FxTune.HaloGlow,.5f*Mathf.Clamp01(face*2f));}

  // ---- lights out ----
  float lightHeld;bool lightDone;
  float Unseen(){return LightRules.Reach(me.Dark||me.Off,dark)*HideReach;}
  // L, or up on the D-pad, held for half a second. (A short press flashes them: RacerModePlay.cs. In a race's beam the same key sets the stake.)
  partial void OnKeys_Lamps(ushort press,ref RmInput i){try{bool held=Input.GetKey(KeyCode.L)||hasPad&&(pad.Buttons&1)!=0;if(!held){lightHeld=0f;lightDone=false;return;}if(lightDone)return;if(phase==Phase.Roam&&At()!=null){lightDone=true;return;}lightHeld+=Time.unscaledDeltaTime;if(lightHeld<.5f)return;lightDone=true;me.Dark=!me.Dark;me.Blink=flashT=0f;Popup(me.Dark?"LIGHTS OUT":"LIGHTS ON",1.4f,me.Dark?new Color(.6f,.7f,1f):Color.white);if(me.Dark)HudSay(dark>.35f?"Without lights the police see you from half as far. Hold the key again to switch them on":"Without lights you are harder to see at night only. Hold the key again to switch them on",0);}catch(Exception ex){LightBad(ex);}}
  int lightErrors;void LightBad(Exception ex){if(lightErrors++<5)Debug.LogWarning("[RaceLab] Racer mode, lamps: "+ex);}

  // ---- another engine's sound ----
  BenchRow engineRow,enginePay;int engineTry,engineIs;string engineOf;VehicleInfo engineCar;bool engineFree;
  static int EngineOf(Ride r){if(r.Engine<0)r.Engine=Me!=null&&r==Me.me&&!r.Cop&&r.Info!=null?EngineSwap.At(Career,r.Info.name):0;return r.Engine;}
  // The garage is open: its page of parts has two more lines.
  void EngineLines(){if(desk==null||desk.Car==null||me==null)return;GarageBench b=desk.Bench;if(!ReferenceEquals(desk.Car,engineCar)){engineCar=desk.Car;engineOf=engineCar.name;engineTry=engineIs=EngineSwap.At(Career,engineOf);EngineWords();}if(engineFree!=Shop.Free)EngineWords();
   int page=-1;for(int i=0;i<b.Tabs.Length;i++){BenchRow[] t=b.Tabs[i];for(int k=0;k<t.Length;k++){if(engineRow!=null&&ReferenceEquals(t[k],engineRow))return;if(t[k].Kind==BenchKind.Part)page=i;}}if(page<0)return;
   engineRow=new BenchRow{Kind=BenchKind.Pick,Label="Engine sound",Names=EngineSwap.Names,Hint="How the engine sounds, not how strong it is. You hear each one as you choose it.",Get=()=>engineTry,Set=v=>{engineTry=Mathf.Clamp(Mathf.RoundToInt(v),0,EngineSwap.Voices.Length);b.Edits++;EngineWords();if(sound!=null)sound.Try(EngineSwap.Voice(engineTry,OwnVoice(me)));}};
   enginePay=new BenchRow{Kind=BenchKind.Do,Icon=Ic.Garage,Label="",When=()=>engineTry!=engineIs,Act=EngineBuy};EngineWords();
   BenchRow[] was=b.Tabs[page],now=new BenchRow[was.Length+2];was.CopyTo(now,0);now[was.Length]=engineRow;now[was.Length+1]=enginePay;b.Tabs[page]=now;}
  void EngineWords(){engineFree=Shop.Free;if(enginePay!=null)enginePay.Label=engineTry==0?"Put its own engine sound back: free":"Fit this engine sound: "+(Shop.Free?"free":GarageBench.Money(EngineSwap.Price));}
  void EngineBuy(){try{if(engineOf==null)return;if(!EngineSwap.Fit(Career,Shop,engineOf,engineTry)){Ui.Toast("Not enough money: win a race first",Ui.Warn);return;}engineIs=engineTry;SaveShop();SaveCareer();if(me.Info!=null&&me.Info.name==engineOf)me.Engine=-1;desk.Bench.Edits++;Ui.Toast(engineTry==0?"Its own sound is back":EngineSwap.Names[engineTry]+": fitted",Ui.Good);}catch(Exception ex){LightBad(ex);}}
  partial void OnDid_Lamps(RmDid d){if(d.What!=RmDeed.CarSold||string.IsNullOrEmpty(d.About))return;string k=EngineSwap.Key(d.About);if(Career.Get(k).Length>0){Career.Set(k,(string)null);CareerDirty=true;}}

  // Once a frame driven, after the cars moved.
  void LightsStep(float dt){for(int k=0;k<rides.Count;k++){Ride r=rides[k];if(r.Eyes!=0&&r.C.Damage<=0f)r.Eyes=0; /* (repaired) */SideStep(r,dt);}if(sound!=null)sound.Under(Echoes(dt),dt);}
 }
}
