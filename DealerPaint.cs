using System;
using UnityEngine;
namespace CitiesStreetRacing {
 // v23: the colour of the car in the hall: the model's own ones, sixteen ready-mixed, and a wheel with every other. It comes
 // with a car that is bought; one they have already is painted for nothing.
 internal sealed partial class DealerDesk {
  int natives;Vector3 mix=new Vector3(.58f,.8f,.85f);bool pearl,bakedIn,bare;float pearlHue=.8f;VehicleInfo paintOf; // colour: which of `colours` (-1: the one of the wheel; 0: as it comes). natives: how many of them are the model's own. bakedIn: its paint is part of its picture, so a colour is a wrap; bare: nor can it be wrapped
  bool Wears{get{return !bare&&(colour!=0||pearl);}}
  void Plain(){colour=0;pearl=false;}
  // (from Tick: it asks the graphics card)
  void PaintLook(){if(pick==null||pick.E.V==paintOf)return;paintOf=pick.E.V;bakedIn=GarageDesk.MaskShare(paintOf)<.03f;bare=bakedIn&&!CarSkin.Can(paintOf);shown=null;}
  Vector3 Hsv(){if(colour<0)return mix;Color c=colour==0&&pick!=null&&pick.Has?Shop.For(pick.E.V.name).Paint(pick.E.V.m_color0,0f):colours.Count==0?Color.white:colours[Mathf.Clamp(colour,0,colours.Count-1)]; /* (theirs: the paint it has now) */Vector3 o;Color.RGBToHSV(c,out o.x,out o.y,out o.z);return o;}
  // The build with the colour looked at on it (`on` itself when nothing was chosen).
  RmBuild Worn(VehicleInfo v,RmBuild on){if(!Wears)return on;RmBuild b=on??new RmBuild{Model=v.name};Vector3 k=Hsv();b.Hue2=pearlHue;
   if(bakedIn||b.Look.At(Lk.Wrap)==1){b.Look[Lk.Wrap]=1f;b.Look[Lk.Coat]=pearl?3f:0f;b.Look[Lk.H0]=k.x;b.Look[Lk.S0]=k.y;b.Look[Lk.V0]=k.z;}else{b.Painted=true;b.Hue=k.x;b.Sat=k.y;b.Val=k.z;b.Finish=pearl?RmFinish.Pearl:RmFinish.Factory;}b.Clean();return b;}
  void NextColour(){if(pick!=null&&colours.Count>1&&!bare)colour=(Math.Max(colour,0)+1)%colours.Count;}
  void Repaint_(){Line l=pick;if(l==null||!l.Has||!Wears)return;RmBuild b=Worn(l.E.V,Shop.For(l.E.V.name));if(!Shop.Free&&Shop.Cost(b)>0||!Shop.Keep(b)){Ui.Toast("That didn't work: its paint is as it was",Ui.Warn);return;}Plain();shown=null;if(l.E.V==now)Bolted=true;RacerMode.SaveShop();if(l.E.V==now)RacerMode.Shine(now);Ui.Toast("Painted");}
  void Colours_(){if(pick==null)return;Ui.Section("Its colour",Ic.Paint);if(bare){Ui.Hint("The colour of this model is part of its picture and can't be changed.");return;}
   Vector3 k=Hsv();Rect r=GUILayoutUtility.GetRect(1f,Ui.Px(138),Full);float d=Ui.Px(128);Rect w=new Rect(r.x+Ui.Px(4),r.y+Ui.Px(4),d,d);float h=k.x,s=k.y,v=k.z;if(ColourWheel.Draw(w,ref h,ref s,k.z)){mix=new Vector3(h,s,Mathf.Max(v,.12f));colour=-1;}
   float x=w.xMax+Ui.Px(16),wide=r.xMax-x-Ui.Px(8);if(Painting){Ui.Write(new Rect(x,r.y+Ui.Px(2),wide,Ui.Px(22)),colour<0?"Mixed by you":colour==0?pick.Has?"As it is now":"As it comes":colour<natives?"One of its own colours":"Ready-mixed",Ui.One,Color.white);Ui.Write(new Rect(x,r.y+Ui.Px(26),wide,Ui.Px(20)),"How bright",Ui.One,Soft);}
   if(ColourWheel.Bar(new Rect(x,r.y+Ui.Px(50),wide,Ui.Px(14)),ref v,.03f,h,s)){mix=new Vector3(h,s,v);colour=-1;}
   if(Ui.Button(new Rect(x,r.y+Ui.Px(74),wide,Ui.Px(27)),pearl?Ic.Check:Ic.Star,pearl?"Pearl: runs into":"Pearl",pearl?GUI.skin.button:Ui.Ghost))pearl=!pearl; /* (over the colour it has) */
   if(pearl)ColourWheel.Bar(new Rect(x,r.y+Ui.Px(110),wide,Ui.Px(14)),ref pearlHue,0f,0f,0f,true);else if(Painting)Ui.Write(new Rect(x,r.y+Ui.Px(108),wide,Ui.Px(20)),bakedIn?"Goes on as a wrap.":"Every colour costs the same: nothing.",Ui.Num,Soft);
   if(!Wears)return;if(pick.Has){int n=Two(Ic.Paint,"Paint it so, free",Ic.Refresh,"Leave it",true,true);if(n==1)todo=Repaint_;else if(n==2)Plain();}else if(Ui.Button(Ic.Refresh,"As it comes",Ui.Ghost,28f))Plain();}
 }
}
