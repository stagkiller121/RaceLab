using System;
using ColossalFramework;
using ColossalFramework.Math;
using ColossalFramework.UI;
using HarmonyLib;
using UnityEngine;
namespace CitiesStreetRacing {
 // Where RaceLab's car shops come from: now and then the game builds one of them instead of an ordinary small shop, and a
 // city without any car shop gets one for certain. DealerCity counts (main thread), the simulation thread builds.
 public static class CarShopCity {
  static volatile int[] standing=new int[CarShopRules.All.Length];static int given;static volatile int shops,known;static volatile bool ready,on=true,asked,turning;static int errors,wrong;static float ran;
  internal static volatile bool Soon; // look through the city again at once
  internal static bool None{get{if(!ready)return false;int n=System.Threading.Interlocked.CompareExchange(ref given,0,0)+known;foreach(int s in standing)n+=s;return n==0;}}
  // Somebody looks for a car shop and there is none: the next one doesn't wait. (any thread)
  public static void Ask(){asked=true;Soon=true;}
  public static bool Growing{get{RacerMode.ReadCareer();return RacerMode.Career.Get("shop.grow","1")!="0";}set{RacerMode.Career.Set("shop.grow",value?"1":"0");RacerMode.SaveCareer();on=value;}}
  internal static void Clear(){standing=new int[CarShopRules.All.Length];given=shops=known=0;ready=asked=turning=Soon=false;ran=0f;}
  internal static void Install(Harmony h){try{h.Patch(typeof(BuildingManager).GetMethod("GetRandomBuildingInfo"),postfix:new HarmonyMethod(typeof(CarShopCity).GetMethod("Grown")){priority=Priority.Last});}catch(Exception ex){Debug.LogWarning("[RaceLab] Car shops can't grow: "+ex.Message);}}
  // Simulation thread, once the city is loaded. A district with a style of its own tears down what isn't in it: ours are in every style (its lists are made already, so the style doesn't choose them itself).
  internal static void Restore(){try{DistrictStyle[] all=DistrictManager.instance.m_Styles;if(all==null)return;foreach(DistrictStyle s in all)if(s!=null&&s.AffectsService(ItemClass.Service.Commercial,ItemClass.SubService.CommercialLow,ItemClass.Level.Level1))for(int k=0;k<CarShopRules.All.Length;k++){BuildingInfo b=CarShopPrefab.Info(k);if(b!=null&&!s.Contains(b))s.Add(b);}}catch(Exception ex){Debug.LogWarning("[RaceLab] Car shops and district styles: "+ex.Message);}}
  // BuildingManager.GetRandomBuildingInfo, after it: what is to be built on a lot. Simulation thread, some dozens of times a second at most; hardly ever past the first line. (Safe on several threads too, should a mod do that: it reads whole numbers and one array that is never changed, only swapped.)
  public static void Grown(ref Randomizer r,ItemClass.Service service,ItemClass.SubService subService,ItemClass.Level level,int width,int length,BuildingInfo.ZoningMode zoningMode,ref BuildingInfo __result){
   if(service!=ItemClass.Service.Commercial||subService!=ItemClass.SubService.CommercialLow||level!=ItemClass.Level.Level1||zoningMode!=BuildingInfo.ZoningMode.Straight||(object)__result==null||!ready||!on&&!asked)return;
   try{int k=CarShopRules.Grow(width,length,standing,given,shops,known,on,r.UInt32(1000000000u));if(k<0)return;BuildingInfo b=CarShopPrefab.Info(k);if((object)b==null)return;__result=b;System.Threading.Interlocked.Increment(ref given);}catch(Exception ex){if(errors++<3)Debug.LogWarning("[RaceLab] A car shop: "+ex.Message);}}

  // ---- from DealerCity, main thread ----
  internal static void Tick(){if(ready&&!SimulationManager.instance.SimulationPaused)ran+=Mathf.Min(.1f,Time.unscaledDeltaTime);}
  // A new count. found: a standing shop that could become one (0: none).
  internal static void Counted(int[] ours,int allShops,int others,ushort found){bool was=ready;standing=ours;given=0;shops=allShops;known=others;if(!was){on=Growing;ran=0f;}ready=true;if(turning){turning=false;return;}
   if(found!=0&&CarShopRules.Turn(None,asked,on?ran:0f)){turning=true;asked=false;SimulationManager.instance.AddAction(delegate{Turn(found);});}}
  // Can this one become a car shop? (either thread: numbers only)
  const Building.Flags Whole=Building.Flags.Created|Building.Flags.Completed,Never=Building.Flags.Deleted|Building.Flags.Collapsed|Building.Flags.BurnedDown|Building.Flags.Abandoned|Building.Flags.Demolishing|Building.Flags.Upgrading|Building.Flags.Historical|Building.Flags.CustomName|Building.Flags.RoadAccessFailed|Building.Flags.Evacuating|Building.Flags.Flooded|Building.Flags.Untouchable;
  internal static bool Fits(ref Building b){return (b.m_flags&Whole)==Whole&&(b.m_flags&Never)==0&&b.m_level==0&&b.m_fireIntensity==0&&b.m_accessSegment!=0&&b.m_parentBuilding==0&&CarShopRules.Fit(b.Width,b.Length,null,0)>=0;}
  internal static bool Plain(BuildingInfo b){return b!=null&&b.m_class!=null&&b.m_class.isCommercialLowGeneric&&b.m_placementStyle==ItemClass.Placement.Automatic&&b.m_zoningMode==BuildingInfo.ZoningMode.Straight&&b.m_buildingAI is CommercialBuildingAI&&!(b.m_buildingAI is CarShopAI);}
  // Simulation thread: it becomes one where it stands - the same number, people and goods, as when a building goes up a level.
  static void Turn(ushort id){try{if(!None)return;Building[] all=BuildingManager.instance.m_buildings.m_buffer;if(!Plain(all[id].Info)||!Fits(ref all[id]))return;int k=CarShopRules.Fit(all[id].Width,all[id].Length,standing,DealerBook.Lot(all[id].m_position.x,all[id].m_position.z));BuildingInfo b=CarShopPrefab.Info(k);if(b==null)return;
     BuildingManager.instance.UpdateBuildingInfo(id,b);SimulationManager.instance.m_currentBuildIndex++;System.Threading.Interlocked.Increment(ref given);Soon=true;}catch(Exception ex){if(wrong++<3)Debug.LogError("[RaceLab] Turning a shop into a car shop: "+ex);}}
  // One that wasn't there before. Main thread.
  internal static void Opened(DealerSpot s){try{RacerMode.ShopOpen(s);}catch(Exception ex){if(wrong++<3)Debug.LogWarning("[RaceLab] A car shop's opening day: "+ex.Message);}StreetNews.PostAt("City Business","A car shop has opened "+StreetNews.PlaceAt(s.P)+": "+s.Name+". "+DealerBook.TradeName(s.Mask)+", come and see. Everything is 10% off on the first day.",s.P);if(RacerMode.On&&RacerMode.Me!=null)RacerMode.Me.ShopOpened(s);}
  public const string NoneYet="No car shop in this city yet. One opens soon among your small shops.",NoRoom="No car shop in this city yet. Zone some small shops by a road, on lots two to four squares wide, and one opens there.";
  internal static bool CanCome; // is there a shop that could become one? (from the last count)
  // From a garage's window over the city: the shops, or what there is to know when there is none. Main thread.
  internal static void Way(){if(DealerCity.Spots.Length==0){Ask();Ui.Toast(Why,Ui.Warn);return;}DealerShop.OpenShop(null,true);}
  public static string Why{get{return CanCome?NoneYet:NoRoom;}}
 }
 // "Look at the cars" on the game's own panel of a shop. (as "Buy this home": PlayerLifeUi.cs)
 public sealed class CarShopButton:MonoBehaviour {
  UIButton b;ZonedBuildingWorldInfoPanel panel;float next;
  void Update(){if(b==null){if(Time.unscaledTime<next)return;next=Time.unscaledTime+1f;panel=UIView.library.Get<ZonedBuildingWorldInfoPanel>(typeof(ZonedBuildingWorldInfoPanel).Name);if(panel==null||panel.component==null)return;b=panel.component.AddUIComponent<UIButton>();b.name="RaceLabCarShop";b.text="Look at the cars";b.size=new Vector2(170f,32f);b.textScale=.9f;
    b.normalBgSprite="ButtonMenu";b.hoveredBgSprite="ButtonMenuHovered";b.pressedBgSprite="ButtonMenuPressed";b.disabledBgSprite="ButtonMenuDisabled";b.eventClick+=(k,e)=>{e.Use();DealerSpot s=DealerCity.At(WorldInfoPanel.GetCurrentInstanceID().Building);if(s==null)return;WorldInfoPanel.Hide<ZonedBuildingWorldInfoPanel>();DealerShop.OpenShop(s);};b.isVisible=false;}
   if(!panel.component.isVisible){if(b.isVisible)b.isVisible=false;return;}bool shop=DealerCity.Is(WorldInfoPanel.GetCurrentInstanceID().Building);if(b.isVisible!=shop)b.isVisible=shop;if(!shop)return;
   UIView v=UIView.GetAView();bool low=v!=null&&panel.component.absolutePosition.y+panel.component.height+b.height+8f>v.fixedHeight;b.relativePosition=new Vector3(panel.component.width-b.width-14f,panel.component.clipChildren?panel.component.height-b.height-6f:low?-b.height-4f:panel.component.height+4f);}
  void OnDestroy(){if(b!=null)Destroy(b.gameObject);}
 }
}
