using System;
using ColossalFramework.UI;
using ICities;
using UnityEngine;
namespace CitiesStreetRacing {
 // A button at the top of the screen under the mouse: a click, or a drag once it has gone 6 pixels. No engine calls: VerifyV22Life.cs.
 public sealed class TopDrag {
  public const float Start=6f;public bool Down,Moved;Vector2 from,last;
  public void Press(Vector2 m){Down=true;Moved=false;from=last=m;}
  // How far to move it now (screen pixels, y up). False: nothing to do.
  public bool Go(Vector2 m,out Vector2 by){by=Vector2.zero;if(!Down)return false;if(!Moved&&(m-from).sqrMagnitude<Start*Start)return false;by=m-last;Moved=true;last=m;return by.sqrMagnitude>0f;}
  public bool Up(){bool moved=Down&&Moved;Down=false;return moved;} // (Moved stays until the next press: the click that comes with letting go is no click then)
  public static Vector2 Inside(Vector2 p,Vector2 size,Vector2 screen){return new Vector2(Mathf.Clamp(p.x,0f,Mathf.Max(0f,screen.x-size.x)),Mathf.Clamp(p.y,0f,Mathf.Max(0f,screen.y-size.y)));}
  // What the key does: any hidden, both come back; none, both go.
  public static int Key(int hidden){return (hidden&3)!=0?0:3;}
 }
 // v22: the two buttons at the top of the screen (user: "the RaceLab and Be a racer button should be movable and hideable").
 // Each is dragged with either mouse button and stays where it is let go; a right click hides it; Ctrl+Shift+B, the panel's
 // settings and the game's own options page bring them back.
 public sealed partial class StreetControls {
  const int TopId=984399,TopId2=984398;static readonly Vector2 TopSize=new Vector2(118f,30f);
  public static int TopHidden; // 1: RaceLab, 2: Be a racer (RaceLabRacer.cfg)
  static StreetControls topMe;readonly TopDrag drag=new TopDrag();readonly Vector2[] topAt=new Vector2[2];int dragged;bool dragRight;Vector2 topView;
  UIButton TopOf(int i){return i==0?button:racer;}
  void TopStart(UIView view){topMe=this;RacerMode.Read();for(int i=0;i<2;i++){int n=i;UIButton b=TopOf(i);if(b!=null)b.eventMouseDown+=(c,p)=>{if(p.buttons!=UIMouseButton.Left&&p.buttons!=UIMouseButton.Right)return;dragged=n;dragRight=p.buttons==UIMouseButton.Right;drag.Press((Vector2)Input.mousePosition);};}TopPlaces(view);TopApply();}
  // Where they were left; without that the one under the other near the middle, as ever.
  void TopPlaces(UIView view){float k=view.fixedHeight/(float)Screen.height;Rect r;topAt[0]=Ui.Recall(TopId,out r)?new Vector2(r.x*k,r.y*k):TopDefault(view);topAt[1]=Ui.Recall(TopId2,out r)?new Vector2(r.x*k,r.y*k):topAt[0]+new Vector2(0f,32f);TopPut(view);}
  static Vector2 TopDefault(UIView view){return new Vector2(view.fixedWidth*.5f-330f,12f);}
  void TopPut(UIView view){topView=new Vector2(view.fixedWidth,view.fixedHeight);for(int i=0;i<2;i++){topAt[i]=TopDrag.Inside(topAt[i],TopSize,topView);UIButton b=TopOf(i);if(b!=null)b.relativePosition=new Vector3(Mathf.Round(topAt[i].x),Mathf.Round(topAt[i].y));}}
  void TopNote(UIView view){float k=view.fixedHeight/(float)Screen.height;for(int i=0;i<2;i++)Ui.Note(i==0?TopId:TopId2,new Rect(topAt[i].x/k,topAt[i].y/k,TopSize.x/k,TopSize.y/k));}
  void TopApply(){for(int i=0;i<2;i++){UIButton b=TopOf(i);bool on=(TopHidden&1<<i)==0;if(b!=null&&b.isVisible!=on)b.isVisible=on;}}
  // Every frame: the one that is held goes with the mouse.
  void TopMove(){if(!drag.Down){if(Time.frameCount%30!=0||button==null)return;UIView w=UIView.GetAView();if(w!=null&&(w.fixedWidth!=topView.x||w.fixedHeight!=topView.y))TopPlaces(w);return;}
   UIView view=UIView.GetAView();if(view==null||TopOf(dragged)==null){drag.Up();return;}Vector2 by;if(Input.GetMouseButton(dragRight?1:0)){if(drag.Go((Vector2)Input.mousePosition,out by)){float k=view.fixedHeight/(float)Screen.height;topAt[dragged]+=new Vector2(by.x*k,-by.y*k);TopPut(view);}return;}
   if(drag.Up())TopNote(view);else if(dragRight){TopShow(TopHidden|1<<dragged);PlayerLife.Say(Plat.Keys("Hidden. Ctrl+Shift+B brings it back."),Ui.Info,Ic.Eye);}}
  void TopKey(){if(Input.GetKeyDown(KeyCode.B)&&Plat.Ctrl&&(Input.GetKey(KeyCode.LeftShift)||Input.GetKey(KeyCode.RightShift))&&!UIView.HasInputFocus())TopShow(TopDrag.Key(TopHidden));}
  // Sets which are hidden, for good. Works from the main menu too: the buttons are touched only when they are there.
  internal static void TopShow(int hidden){RacerMode.Read();TopHidden=hidden&3;RacerMode.Save();if(topMe!=null)topMe.TopApply();}
  internal static void TopBack(){TopShow(0);UIView v=UIView.GetAView();if(v==null)return;float k=v.fixedHeight/(float)Screen.height;Vector2 p=TopDefault(v);if(topMe!=null){topMe.topAt[0]=p;topMe.topAt[1]=p+new Vector2(0f,32f);topMe.TopPut(v);topMe.TopNote(v);}else for(int i=0;i<2;i++)Ui.Note(i==0?TopId:TopId2,new Rect(p.x/k,(p.y+32f*i)/k,TopSize.x/k,TopSize.y/k));Ui.SaveNow();}
  void TopGone(){if(topMe==this)topMe=null;}
  const string TopHow="Drag them with the mouse. Right click hides one. Ctrl+Shift+B shows them again.";
  // Settings, Interface.
  static void TopCard(){Ui.BeginCard("Buttons on the screen",Ic.Eye);bool a=(TopHidden&1)==0,b=(TopHidden&2)==0,c=Ui.Switch(a,"RaceLab button"),d=Ui.Switch(b,"Be a racer button");if(a!=c||b!=d)TopShow((c?0:1)|(d?0:2));if(Ui.Button(Ic.Refresh,"Put both back",null,32f,true))TopBack();Ui.Hint(Plat.Keys(TopHow));Ui.EndCard();}
  // The game's options page (Mod.OnSettingsUI).
  internal static void TopOptions(UIHelperBase helper){RacerMode.Read();UIHelperBase g=helper.AddGroup("Buttons on the screen");UICheckBox a=null,b=null;bool still=false;
   a=g.AddCheckbox("RaceLab button",(TopHidden&1)==0,on=>{if(!still)TopShow(TopHidden&2|(on?0:1));}) as UICheckBox;b=g.AddCheckbox("Be a racer button",(TopHidden&2)==0,on=>{if(!still)TopShow(TopHidden&1|(on?0:2));}) as UICheckBox;
   g.AddButton("Put both back",delegate{TopBack();still=true;try{if(a!=null)a.isChecked=true;if(b!=null)b.isChecked=true;}finally{still=false;}});}
 }
}
