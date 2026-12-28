using System;
using System.Collections.Generic;
using ColossalFramework.UI;
using UnityEngine;
namespace CitiesStreetRacing {
 // The icons over the city, and the dealer's window while racer mode is off.
 public sealed class DealerShop:MonoBehaviour {
  public static volatile bool Open;static DealerShop me;static int errors; // Open: the game's own keys wait meanwhile (UiInput)
  DealerDesk desk;DealerSpot deskAt;
  void Awake(){me=this;Open=false;shownN=0;DealerCity.Clear();useGUILayout=false;}
  void OnDestroy(){Open=false;shownN=0;if(desk!=null)desk.Free();desk=null;DealerCity.Clear();if(me==this)me=null;}
  // The one way in from anywhere: a car shop; null: look at the cars of the first one there is. look: only looking, the player isn't there. In racer mode it is the screen over the stopped game.
  internal static void OpenShop(DealerSpot at,bool look=false){try{if(RacerMode.On){if(RacerMode.Me!=null)RacerMode.Me.DealerAsked(at);return;}if(me==null||!Street.Active||GarageShop.Racing)return;GarageShop.Close();RacerMode.Read();RacerMode.Discount();if(me.desk==null)me.desk=new DealerDesk{Drive=me.Pick,Test=RacerMode.CityTest};look|=at==null;me.desk.Open(me.deskAt=at??FirstOf());me.desk.Look=look;Open=true;}catch(Exception ex){Debug.LogError("[RaceLab] Dealer: "+ex);}}
  static DealerSpot FirstOf(){DealerSpot[] l=DealerCity.Spots;return l.Length>0?l[0]:null;}
  internal static void Close(){if(me!=null&&Open)me.Shut();}
  void Pick(VehicleInfo v){if(v==null||!RacerMode.Shop.Has(v.name))return;RacerMode.Model=v.name;RacerMode.Save();RacerMode.PageForget();RacerMode.Shine(v);}
  void Shut(){Open=false;if(desk!=null)desk.Free();GUIUtility.keyboardControl=0;RacerMode.SaveShop();RacerMode.PageForget();}
  void Update(){try{if(!Street.Active)return;DealerCity.Step();RacerMode.WishStep();RacerMode.OrderStep();if(!Open)return;if(RacerMode.On||GarageShop.Racing){Shut();return;}Pads.Look();if(!UIView.HasModalInput())desk.Tick();else desk.Hush();if(desk.Done){bool garage=desk.ToGarage,sells=garage&&desk.AtShop,way=desk.ToWay,out_=desk.Out;Shut();if(garage)GarageShop.OpenShop(null,sells);else if(way)Fly(deskAt);else if(out_&&deskAt!=null&&!RacerMode.On)RacerMode.EnterAt(deskAt.Door,RacerMode.Model);}} /* (out of the shop in the car just bought: into racer mode, where that can be done; else it is their car from now on) */catch(Exception ex){if(errors++<5)Debug.LogError("[RaceLab] Dealers: "+ex);}}
  void OnGUI(){if(RacerMode.On||!Street.Active)return;try{if(!Open)Icons();}catch(Exception ex){if(errors++<5)Debug.LogWarning("[RaceLab] Dealer icons: "+ex);}
   bool open=Open&&desk!=null;if(useGUILayout!=open){useGUILayout=open;return;}if(open&&!desk.Show())desk.Esc();}
  // The city's camera goes to the shop.
  static void Fly(DealerSpot s){if(s==null||!DealerCity.Is(s.Id))return;CameraController c=ToolsModifierControl.cameraController;if(c!=null)c.SetTarget(new InstanceID{Building=s.Id},s.P,true);}

  // ---- the icons ----
  internal static bool IconsOn{get{RacerMode.ReadCareer();return RacerMode.Career.Get("deal.icons","1")!="0";}set{RacerMode.Career.Set("deal.icons",value?"1":"0");RacerMode.SaveCareer();}}
  static readonly Rect[] shown=new Rect[24];static readonly DealerSpot[] whose=new DealerSpot[24];static int shownN,shownAt=-9;static readonly Color Teal=new Color(.16f,.9f,.74f,1f);bool iconsNow;int iconsAt=-1;
  static bool Free{get{if(!UIView.isVisible||UIView.HasModalInput()||InfoManager.instance.CurrentMode!=InfoManager.InfoMode.None||RaceEditor.Mode!=EditMode.None)return false;ToolController t=ToolsModifierControl.toolController;return t!=null&&t.CurrentTool is DefaultTool;}} // (nothing over somebody who builds, looks at an info view or has the panels hidden)
  void Icons(){Event e=Event.current;if(e.type==EventType.MouseDown&&e.button==0){int k=Over();if(k>=0){DealerSpot s=whose[k];e.Use();OpenShop(s);}return;}if(e.type!=EventType.Repaint)return;
   if(iconsAt!=Time.frameCount){iconsAt=Time.frameCount;iconsNow=IconsOn&&Free;}shownN=0;if(!iconsNow)return;Camera cam=Camera.main;if(cam==null)return;shownAt=Time.frameCount;ushort panel=WorldInfoPanel.AnyWorldInfoPanelOpen()?WorldInfoPanel.GetCurrentInstanceID().Building:(ushort)0;float K=Hud.K,floor=Screen.height*.9f;DealerSpot[] l=DealerCity.Spots;
   for(int i=0;i<l.Length&&shownN<shown.Length;i++){DealerSpot s=l[i];if(s.Id==panel)continue; /* (its own panel stands there) */Vector2 at;float a;if(!Hud.Spot(cam,s.Top,9000f,out at,out a)||a<.05f)continue;float way=(cam.transform.position-s.Top).magnitude,z=Mathf.Round((way<700f?38f:way<2200f?32f:26f)*K);Rect r=new Rect(Mathf.Round(at.x-z*.5f),Mathf.Round(at.y-z-8f*K),z,z);if(r.yMax>floor)continue;if(!Hud.Room(ref r))continue;shown[shownN]=r;whose[shownN++]=s;}
   int over=Over();Color was=GUI.color;for(int i=0;i<shownN;i++){Rect r=shown[i];bool hot=i==over;GUI.color=new Color(1f,1f,1f,hot?1f:.92f);float b=Mathf.Max(2f,2.4f*K);Ui.Fill(new Rect(r.center.x-1.5f,r.yMax-2f,3f,9f*K),1f,Teal);Ui.Fill(r,r.height*.5f,hot?Color.white:Teal);Ui.Fill(new Rect(r.x+b,r.y+b,r.width-2f*b,r.height-2f*b),r.height*.5f,new Color(.05f,.062f,.082f,1f));float q=Mathf.Round(r.width*.58f);Ui.Icon(new Rect(r.x+(r.width-q)*.5f,r.y+(r.height-q)*.5f,q,q),Ic.Car,hot?Color.white:Teal);}
   GUI.color=was;if(over>=0)Hud.Tag(new Vector2(shown[over].center.x,shown[over].y-1f),Ic.None,whose[over].Say,Color.white);}
  static int Over(){if(shownN==0||Time.frameCount-shownAt>2)return -1;Vector3 m=Input.mousePosition;Vector2 p=new Vector2(m.x,Screen.height-m.y);int k=-1;for(int i=0;i<shownN;i++)if(shown[i].Contains(p))k=i;if(k<0||UiWindow.MouseOverAny()||UIInput.hoveredComponent!=null&&UIInput.hoveredComponent.isInteractive)return -1;return k;}
  // Is the mouse on one of them? (UiInput.Inside: the tool under it and the camera's wheel leave this click alone.)
  internal static bool Hit(){return !RacerMode.On&&Over()>=0;}
 }
}
