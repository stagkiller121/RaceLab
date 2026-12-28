using System;
using System.Collections.Generic;
using UnityEngine;
namespace CitiesStreetRacing {
 // v22: what the player's own things do on the road: what is drawn on the cars, light bars, horns, crowds round a car they like,
 // limit nights, a hookman's look won. (What can be bought and set: RmParts.cs, RmLook.cs; its pages: GaragePages.cs.)
 public sealed partial class RacerMode {
  // the colour of their headlights, for the beams and the flash (RacerModeLights.cs)
  static partial void HeadHue(Ride r,ref float hue,ref float sat){if(r==null||r.B==null||r.B.Look==null)return;hue=r.B.Look[Lk.Head];sat=r.B.Look[Lk.HeadSat];}
  static int customErrors;static void Custom_(string what,Exception ex){if(customErrors++<5)Debug.LogWarning("[RaceLab] Racer mode, "+what+": "+ex);}
  void Dressed(Ride r,Vector3 p,Quaternion q,Vector3 sway,Vehicle.Flags f,CrumpleBody body,float d2){if(r.C.S.Bike)return;RmLook l=r.B.Look;if(!l.Skin&&!l.Kit)return;Vector3 one=Vector3.one;Matrix4x4 at=r.Info.m_vehicleAI.CalculateBodyMatrix(f,ref p,ref q,ref one,ref sway);
   CarSkin.Dress(r.Info,r.B,PaintOf(r),body,at,Matrix4x4.TRS(p,q,one),r.C.Wheel,r.Front,r.Info.m_prefabDataLayer,null,d2,r==me);}
  // The light under a car that moves. end: -1 under the tail, 1 under the nose, 0 the only one.
  Color GlowOf(Ride r,Color k,int end,out float power){RmLook l=r.B.Look;int kind=l.At(Lk.Glow);power=1f;if(kind==0)return k;return GlowRules.At(kind,RaceFx.Clock+r.Slot*1.7f,l[Lk.GlowRate],r.C.Speed,Brakes(r),r.C.Boost>0f,k,Color.HSVToRGB(l[Lk.GlowHue],.92f,1f),end<0?1:0,FxQ.Calm,out power);}
  // Whether some milliseconds for a new picture are nobody's trouble: in the garage, the menu, the countdown or (nearly) standing.
  internal bool SkinTime{get{return garage||menu||phase==Phase.Count||me!=null&&me.C.Speed<5f;}}

  // ================================================================== when what happens
  partial void OnEnter_Custom(){customErrors=0;askedAside.Clear();styleOf=null;honkTill=0f;RmHorns.Warm();RacerKits.Warm();}
  partial void OnLeave_Custom(){RmHorns.Stop();askedAside.Clear();}
  partial void OnFrame_Custom(float dt){try{RmHorns.Late();float gas=me.In.Throttle;RmHorns.Turbo(me.C.S.Lag,me.C.Spool,gas,dt);if(sound!=null&&me.B!=null){bool mid;int p=RmKitBook.PipeSort(me.B.Look.At(Lk.Pipes),out mid),x=me.B.Level(RmPart.Exhaust,Shop.Free);sound.Loud=1f+.08f*x+(p==0?0f:p==4?.3f:.05f+.06f*p);sound.Deep=p==0?1f:p==4?.92f:.96f;}}catch(Exception ex){Custom_("its sounds",ex);}}
  // The horn: traffic just ahead pulls over a little, people by the road look round.
  float honkTill;readonly Dictionary<ushort,float> askedAside=new Dictionary<ushort,float>();
  partial void OnKeys_Custom(ushort press,ref RmInput i){try{if(me==null)return;bool g=Input.GetKeyDown(KeyCode.G)&&!(atLot!=null&&lotMend&&phase==Phase.Roam&&me.C.Speed<=4f); /* (there it is the repair: RacerModeForecourt.cs) */if(!g&&((press&0x40)==0||OwnGears&&!me.C.S.Bike))return; /* (changing gear by hand, that stick shifts down) */if(!RmHorns.Honk(me.B!=null?me.B.Look.At(Lk.Horn):0))return;honkTill=Time.unscaledTime+2.5f;if(city==null)return;Vector3 f=me.C.Forward;if(askedAside.Count>200)askedAside.Clear();float now=Time.time;int told=0;
    foreach(RmMover m in city.Close){if(told>=6||m.Parked||m.Fixed||m.Bike||m.Info==null||!RmHorns.Hears(me.C.P,f,m.P,m.V))continue;float t;if(askedAside.TryGetValue(m.Id,out t)&&now-t<3f&&now>=t)continue;askedAside[m.Id]=now;told++;ushort id=m.Id;VehicleInfo v=m.Info;float side=RmHooks.Side;SimulationManager.instance.AddAction(delegate{RmHorns.Aside(id,v,side);});}}catch(Exception ex){Custom_("the horn",ex);}}
  // A light bar on the roof lights the road.
  partial void OnDraw_Custom(RenderManager.CameraInfo info){if(dark<=.05f||litErrors>=4)return;for(int k=0;k<rides.Count;k++){Ride r=rides[k];if(r.B==null||r.Cop||r.C.S.Bike||!RmKitBook.Lamps(r.B.Look.At(Lk.Roof))||!r.C.Sane||(r.Drawn-info.m_position).sqrMagnitude>120f*120f)continue;try{Vector3 at=RacerKits.BarAt(r.Info,r.B.Look),f=r.Turned*Vector3.forward;RmLights.Spot(r.Drawn+r.Turned*at,f-Vector3.up*.12f,r.B.Look.HeadColour,FxTune.FarPower*.7f*dark,FxTune.FarRange*.8f,FxTune.FarAngle*1.3f,false);}catch(Exception ex){Custom_("a light bar",ex);return;}}}

  // ---- the crowd ---- how much of it jumps while nothing is going on (.45 as ever): more for a car of 70 style points and up, and after a horn
  RmBuild styleOf;float likes;float Cheers{get{if(me!=null&&!ReferenceEquals(styleOf,me.B)){styleOf=me.B;likes=RmTune.Style(me.B)>=70?.4f:0f;}return .45f+Mathf.Max(likes,Time.unscaledTime<honkTill?.35f:0f);}}

  // ---- a night with a limit ---- after about every third race; which it is goes by how many were driven, so the garage can say it beforehand
  internal static bool LimitOn{get{return Races>1&&RmTune.LimitDay((uint)Math.Max(0,Races));}}
  static int LimitFor(VehicleInfo v,int night){return RmTune.Limit(RmTune.Rating(Stock(v,false)),(uint)Math.Max(0,night));}
  internal static string LimitLine(VehicleInfo v,RmBuild b){try{if(v==null||b==null||!LimitOn)return null;int most=LimitFor(v,Races),is_=RmTune.Rating(SpecOf(v,false,b));if(is_<=most)return "Limit night: this car may race up to "+most+" tonight, for 60% more. It is at "+is_+".";string off=RmTune.TakeOff(b,most,Shop.Free,()=>Stock(v,false));return "Limit night: this car may race up to "+most+" tonight, for 60% more. It is at "+is_+": "+(off!=null?off+".":"take off more than one part.");}catch(Exception ex){Custom_("the limit",ex);return null;}}
  // An ordinary race for the own class (they have rules of their own since the races go by class); one without any is a way of the player's, unless the car's class isn't known.
  internal static bool MayLimit(RmRules q,bool byClass,int own){return q==null?!byClass:Anybody(q)&&!q.Limited&&(q.Class<0||q.Class==own);}
  partial void OnEvents_Custom(){try{if(!LimitOn||me==null)return;foreach(RmEvent e in events)if(e.R!=null&&e.R.Limited)return;foreach(RmEvent e in events){if(!MayLimit(e.R,classOf!=null,ownClass)||e.Kind!=RmKind.Sprint&&e.Kind!=RmKind.Circuit&&e.Kind!=RmKind.Dash)continue;RmRules q=e.R!=null?e.R.Copy():new RmRules();q.Limited=true;q.Night=Races;q.Pay*=1.6f;e.R=q;e.Name="Limit night, "+e.Name;return;}}catch(Exception ex){Custom_("the limit night",ex);}}
  // (asked before a race is set up: RacerModePlay.cs)
  bool Limited(RmRules q){if(q==null||!q.Limited||me==null)return true;try{VehicleInfo v=MyOwn;RmBuild b=v==me.Info?me.B:Shop.For(v.name); /* (their own car: it is the one that will race, whatever they sit in now) */int most=LimitFor(v,q.Night>=0?q.Night:Races),is_=RmTune.Rating(SpecOf(v,false,b));if(is_<=most)return true;if(phase==Phase.Done)ToRoam(); /* (asked for from the results: not back to them) */string off=RmTune.TakeOff(b??new RmBuild(),most,Shop.Free,()=>Stock(v,false));Popup("TONIGHT UP TO "+most+": YOUR CAR IS AT "+is_,3.5f,HudGold);Popup(off!=null?"IN THE GARAGE: "+off.ToUpperInvariant():"TAKE SOME PARTS OFF IN THE GARAGE",3.5f,Color.white);return false;}catch(Exception ex){Custom_("the limit",ex);return true;}}

  // ---- the others' tyres ---- they look at the sky as well
  void Shod(RmBuild b){try{RaceFx fx=RaceFx.Me;float wet=fx!=null?fx.Wet:0f;if(b!=null&&wet>.35f&&b.Tyre!=RmTyre.Dirt){b.Tyre=RmTyre.Rain;b.Own_();}}catch(Exception ex){Custom_("the others' tyres",ex);}}

  // ---- a sleeper, a look won ----
  partial void OnRace_Custom(){styleOf=null;try{if(betPays>0&&rules.Bet>0&&me.B!=null&&RmTune.Sleeper(me.B,Shop.Free))betPays=rules.Bet+(int)((betPays-rules.Bet)*1.25f);}catch(Exception ex){Custom_("a sleeper's bets",ex);}}
  partial void OnOver_Custom(RmWhy why,int place){try{if(why!=RmWhy.Finished||place!=1||race==null||race.Who.Length<2||me.B==null||!RmTune.Sleeper(me.B,Shop.Free))return;int more=Mathf.Max(1,Mathf.RoundToInt(RmRep.Race(1,race.Who.Length,caClass)*.25f));RmRep.Gain(Career,more);CareerDirty=true;notes.Add("Nobody expected that from this car: +"+more+" REP");}catch(Exception ex){Custom_("a sleeper",ex);}}
  partial void OnDid_Custom(RmDid d){if(d.What!=RmDeed.BossBeaten)return;try{foreach(Ride r in field)if(r.Tag=="boss"&&r.B!=null){string name=(d.About.Length>0?d.About:r.Name)+"'s look";if(!RmGarage.Put(Shop.Styles,name,RmStyles.Pack(r.B)))return;SaveShop();notes.Add(name+" is yours: in the garage, under Saved");return;}}catch(Exception ex){Custom_("a look won",ex);}}

  // ---- settings ----
  static void CustomSettings(List<RmItem> l){l.Add(RmItem.Pick("Wraps and designs on cars",new[]{"off","mine only","everybody's"},()=>CarSkin.Mode,v=>{CarSkin.Mode=Mathf.Clamp(v,0,2);},"What is drawn on cars: wraps, stripes, numbers, plates, tinted windows. Less of it for a slower computer, or off if it flickers on yours."));}
 }
}
