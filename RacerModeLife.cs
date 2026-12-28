using System;
using System.Collections.Generic;
using ColossalFramework.UI;
using UnityEngine;
namespace CitiesStreetRacing {
 // v22, small things that make the citizen's life and the races one: work pays, a rest pays, a part of town becomes home
 // turf, a better home makes parts cheaper, and the car can be watched on its way home. The rules (no Unity objects: VerifyV22Life.cs):
 public static class LifeRules {
  public const float RestAfter=600f,RestPay=1.1f,TurfPay=1.1f,PayEvery=600f;public const int TurfWins=5; // RestAfter, PayEvery: seconds of play
  // What a prize is multiplied by.
  public static float Prize(bool rested,bool turf){return (rested?RestPay:1f)*(turf?TurfPay:1f);}
  // A day's work, by schooling (0-3).
  public static int Wage(int school){return 150+150*Mathf.Clamp(school,0,3);}
  // What a home takes off the parts bought there: 3 percent for each level (0-4); the house the city gave counts as the lowest.
  public static float HomeOff(bool own,bool given,int level){return !own?0f:.03f*(given?1:1+Mathf.Clamp(level,0,4));}
  public static string Turf(int wins,string place){return wins>=TurfWins?place.Length==0?"":char.ToUpperInvariant(place[0])+place.Substring(1)+" is your home turf now: races there pay 10 percent more":wins+" of "+TurfWins+" wins "+(place.StartsWith("the ",StringComparison.Ordinal)&&!place.StartsWith("the middle",StringComparison.Ordinal)?"on ":"in ")+place;}
 }

 public sealed partial class RacerMode {
  bool lifeRested,lifeTurf;string lifeKey="",lifeWhere="";readonly List<RmSpot> turfs=new List<RmSpot>();RmGraph turfsOf;static int lifeErrors,nightTold;
  void LifeTry(Action a){try{a();}catch(Exception ex){LifeBad(ex);}}
  static void LifeBad(Exception ex){if(lifeErrors++<5)Debug.LogWarning("[RaceLab] Racer mode, the racer's life: "+ex);}
  partial void OnEnter_Life(){LifeTry(delegate{lifeRested=lifeTurf=false;lifeKey="";TurfFind();if(RestNote)CaTell("RESTED: YOUR FIRST RACE PAYS 10% MORE",HudGold);if(nightKind>=0&&(nightKind==ownKind||nightTold!=LifeDay)){nightTold=LifeDay;string k=CarBook.Kinds[nightKind];if(nightKind==ownKind)CaTell("TONIGHT IS YOUR NIGHT: "+k.ToUpperInvariant()+" RACE FOR DOUBLE",HudGold);else CaWhisper("Tonight the best money is in races for "+k.ToLowerInvariant()+". Drive one to join them.");}});}
  partial void OnLeave_Life(){lay=layBad=0;layOwn=null;turfs.Clear();turfsOf=null;choiceCar=null;choiceOf=null;}
  partial void OnFrame_Life(float dt){if(layBad>4)return;try{LayTick();}catch(Exception ex){lay=0;layBad++;LifeBad(ex);}}int layBad;

  // ---- the prize ----
  static bool RestNote{get{return Career.Get("life.rest")=="1";}}
  static bool ForMoney(RmEvent e){return e!=null&&e.Kind!=RmKind.Job;} // (a courier is paid by the customer)
  partial void OnRace_Life(){LifeTry(delegate{lifeRested=lifeTurf=false;lifeKey="";if(!ForMoney(current))return;lifeRested=RestNote;RmQuarter q=TurfOf(current.Start);if(q!=null){lifeKey=TurfKey(q);lifeWhere=q.Name;lifeTurf=Career.Num(lifeKey)>=LifeRules.TurfWins;}if(lifeRested)Popup("RESTED: 10% MORE",2.6f,HudGold);if(lifeTurf)Popup("HOME TURF: 10% MORE",2.6f,HudGold);});}
  float LifePay{get{return LifeRules.Prize(lifeRested,lifeTurf);}} // (Worth_)
  partial void OnOver_Life(RmWhy why,int place){LifeTry(delegate{if(race==null||!ForMoney(current)||why!=RmWhy.Finished)return;if(lifeRested){Career.Set("life.rest",null);CareerDirty=true;if(won>0&&notes.Count<8)notes.Add("Rested: 10 percent more");}if(lifeTurf&&won>0&&notes.Count<8)notes.Add("Home turf: 10 percent more");
    if(place==1&&race.Who.Length>1&&lifeKey.Length>0&&!lifeTurf){int n=Career.Add(lifeKey,1);CareerDirty=true;notes.Add(LifeRules.Turf(n,lifeWhere));if(n>=LifeRules.TurfWins){CaTell(lifeWhere.ToUpperInvariant()+" IS YOUR HOME TURF",HudGold,3.2f);turfsOf=null;TurfFind();}}lifeRested=lifeTurf=false;lifeKey="";});}
  partial void OnAway_Life(){lifeRested=lifeTurf=false;lifeKey="";}

  // ---- home turf ----
  string TurfKey(RmQuarter q){return "turf."+caCity+"."+q.Key;}
  // The part of town a race starts in (as the hookmen's: RacerModeHookmen.cs).
  RmQuarter TurfOf(Vector3 at){CaQuarters();if(graph==null)return null;RmQuarter best=null;float bd=1e18f;foreach(RmQuarter q in caQuarters)foreach(int n in q.Nodes){float d=(graph.P[n]-at).sqrMagnitude;if(d<bd){bd=d;best=q;}}return best;}
  // Where the parts that are theirs lie, for the big map.
  void TurfFind(){if(turfsOf==graph&&graph!=null)return;turfs.Clear();CaQuarters();turfsOf=graph;foreach(RmQuarter q in caQuarters){if(q.Nodes.Count==0||Career.Num(TurfKey(q))<LifeRules.TurfWins)continue;Vector3 m=Vector3.zero;foreach(int n in q.Nodes)m+=graph.P[n];m/=q.Nodes.Count;Vector3 at=graph.P[q.Nodes[0]];foreach(int n in q.Nodes)if((graph.P[n]-m).sqrMagnitude<(at-m).sqrMagnitude)at=graph.P[n];turfs.Add(new RmSpot{At=at,Name="Your home turf: "+q.Name});}}
  partial void OnMap_Life(){if(map==null||map.Sink==null)return;try{TurfFind();for(int i=0;i<turfs.Count;i++){map.Kind="Your home turf";map.Named=turfs[i].Name;map.Dot(turfs[i].At,8f,HudGold,true);}}catch(Exception ex){LifeBad(ex);}} /* (the city map only: the street map is full enough) */

  // ---- in the menu ----
  partial void OnMenu_Life(){LifeTry(delegate{if(menuUi.Pages.Count==0||me==null)return;string s="";if(nightKind>=0)s="Tonight: "+CarBook.Kinds[nightKind].ToLowerInvariant()+". In a car like that, races for your class and category pay double. ";if(RestNote)s+="You are rested: the next race pays 10 percent more. ";TurfFind();if(turfs.Count>0){s+=turfs.Count==1?turfs[0].Name+". ":"You have "+turfs.Count+" home turfs. They are on the city map. ";}if(s.Length>0)menuUi.Pages[0].Items.Add(RmItem.Text(s.Trim()));});}

  // ---- a better home, a better garage ----
  static bool homeAsk;internal static float HomeOff; // HomeOff: what the home takes off in the garage that is open (0: another garage)
  void HomeGarage(){homeAsk=true;try{OpenGarage();}finally{homeAsk=false;}}
  internal static float HomeNow(){CimView v=PlayerLife.View;return v==null?0f:LifeRules.HomeOff(v.Owned&&v.Home!=0,v.Given,v.HomeLevel);}
  static int homeLineOf=-1;static string homeLine="";
  static string HomeLine(){int n=Mathf.RoundToInt(HomeNow()*100f);if(n!=homeLineOf){homeLineOf=n;homeLine=n>0?"Change cars, parts and paint. Your home takes "+n+"% off at car shops":"Change cars, parts and paint";}return homeLine;}
 }

 public sealed partial class PlayerLife {
  // ---- work and rest ---- (once a second, while the city runs)
  static float restFor,jobIn=LifeRules.PayEvery;
  static void LifeUnload(){restFor=0f;jobIn=LifeRules.PayEvery;}
  static void LifeSlow(CimView v){if(SimulationManager.instance.SimulationPaused)return;if(jobIn>0f)jobIn-=1f;if(RacerMode.Out){restFor=0f;return;}if(PlayerDrive.Car!=0)return; /* (files are written below: not while they drive) */if(v==null)return;
   if(Ready&&goCar==0&&restFor<LifeRules.RestAfter&&(restFor+=1f)>=LifeRules.RestAfter&&RacerMode.Career!=null&&RacerMode.Career.Get("life.rest")!="1"){RacerMode.Career.Set("life.rest","1");RacerMode.SaveCareer();}
   if(jobIn<=0f&&v.Job!=0&&v.Does!=CimDoes.Held){jobIn=LifeRules.PayEvery;RacerMode.ReadShop();if(RacerMode.Shop.Free)return;int n=LifeRules.Wage(v.School);RacerMode.Shop.Pay(n);RacerMode.SaveShop();string at=Called(v.Job);Say(v.Name+" was paid "+CimRules.Money(n)+" for the day at work"+(at.Length>0?": "+at:"")+".",Ui.Good,Ic.Cash);}}

  // ---- "Follow your car", while it drives home ----
  UIButton follow;ushort followCar;
  void FollowStep(){ushort v=goCar;bool on=v!=0&&!RacerMode.On;if(follow==null){if(!on)return;UIView w=UIView.GetAView();if(w==null)return;follow=w.AddUIComponent(typeof(UIButton)) as UIButton;if(follow==null)return;follow.name="RaceLabFollowHome";follow.text="Follow your car";follow.textScale=.85f;follow.size=new Vector2(160f,30f);follow.normalBgSprite="ButtonMenu";follow.hoveredBgSprite="ButtonMenuHovered";follow.pressedBgSprite="ButtonMenuPressed";follow.focusedBgSprite="ButtonMenu";follow.tooltip="Watch it drive home. The camera is yours again when it has parked.";follow.relativePosition=new Vector3(Mathf.Round(w.fixedWidth*.5f-80f),58f);follow.eventClick+=(c,p)=>{p.Use();if(followCar!=0)FollowEnd();else FollowGo();};}
   if(follow.isVisible!=on)follow.isVisible=on;if(followCar==0)return;CameraController k=ToolsModifierControl.cameraController;if(k==null||!on||v!=followCar||k.GetTarget().Vehicle!=followCar)FollowEnd();} /* (the player has clicked something else, or it is there) */
  void FollowGo(){ushort v=goCar;CameraController k=ToolsModifierControl.cameraController;if(v==0||k==null)return;InstanceID id=new InstanceID{Vehicle=v};if(!InstanceManager.IsValid(id))return;k.SetTarget(id,VehicleManager.instance.m_vehicles.m_buffer[v].GetLastFramePosition(),true);followCar=v;follow.text="Stop following";}
  void FollowEnd(){ushort v=followCar;followCar=0;if(follow!=null)follow.text="Follow your car";CameraController k=ToolsModifierControl.cameraController;if(v==0||k==null)return;InstanceID at=k.GetTarget();if(at.Vehicle==v||at.ParkedVehicle!=0&&at.ParkedVehicle==parkedNow)k.ClearTarget();} /* (the game hands the camera on to the car once it is parked) */
  void FollowGone(){followCar=0;if(follow!=null)Destroy(follow.gameObject);follow=null;}
 }
}
