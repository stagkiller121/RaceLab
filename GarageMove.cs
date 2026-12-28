using System;
using UnityEngine;
namespace CitiesStreetRacing {
 // v26: the garage's body page with "Move it on the car" on: the part is pulled about in the picture itself, or nudged a centimetre at a time.
 //  Mouse: drag a part to move it (with Shift: up and down), click another to take that one, drag beside them to turn the car, the wheel makes the part bigger with Ctrl.
 //  Keyboard: arrows move it as they point (Shift: five times as far), Page Up and Page Down its height, [ and ] its size, , and . its tilt, Home fits it anew, Enter or Esc ends.
 //  Controller: stick or cross, LB and RB its height, X and Y its size, right stick turns the car, A or B ends.
 internal sealed partial class GarageDesk {
  internal RmView View; /* set by whoever shows the car, each time it does */bool held;int heldSide;RmDrag.Box boxes;
  bool Moves{get{return Bench.Moving&&page==2&&!Bench.NoKit;}}
  int Kind_{get{return Mathf.Clamp(Bench.Working_,0,RmKitBook.Kinds-1);}}
  void Glow_(){bool on=Moves&&!leaving&&!Done;RacerKits.glowKind=on?Kind_:-1;RacerKits.glow=on?held?.55f:.24f+.16f*Mathf.Sin(Time.unscaledTime*4.5f):0f;}
  bool BoxOf(int k,out Vector3 mid,out Vector3 half){return RacerKits.PartBox(Car,Bench.Draft.Look,k,out mid,out half);}
  void Shove(Vector3 a){if(a==Vector3.zero)return;if(RmKitBook.Push(Bench.Draft.Look,Kind_,a.z,a.y,a.x))Bench.Edits++;}
  void Sized(float by){if(RmKitBook.Turn(Bench.Draft.Look,Kind_,RmKitBook.Big,by))Bench.Edits++;}
  // Which side of a pair the player looks at (a single part: 0).
  int SideOf(int k){return RmKitBook.Paired(k)?View.Eye.x<0f?-1:1:0;}
  Vector3 Hold_(int k,int side){Vector3 mid,half;if(!BoxOf(k,out mid,out half))return new Vector3(0f,.6f,0f);if(side!=0&&half.x>.3f)mid.x=side*half.x;return mid;}
  // The mouse, before it turns the car. True: a part has it.
  bool MoveMouse(Vector2 at,Vector2 move,bool open){if(!View.Ok||!Moves){held=false;return false;}if(boxes==null)boxes=BoxOf;if(Input.GetMouseButtonDown(0)&&open&&GUIUtility.hotControl==0){int side,k=RmDrag.Hit(View,boxes,at,Ui.Px(14),out side);if(k>=0){GUIUtility.keyboardControl=0;if(k!=Bench.Working_){Bench.Working_=k;Bench.Edits++;}held=true;heldSide=side;}}if(!Input.GetMouseButton(0))held=false;
   if(!held)return false;idle=0f;bool lift=Input.GetKey(KeyCode.LeftShift)||Input.GetKey(KeyCode.RightShift);if(move.sqrMagnitude>0f)Shove(RmDrag.Pull(View,Hold_(Kind_,heldSide),RmDrag.Ways(Kind_,lift),heldSide,new Vector2(move.x,-move.y)));return true;}
  // The keys and the controller. h, v: a step to the right, a step down. True: they were for the part.
  bool MoveKeys(int h,int v,ushort press,bool typing){if(!Moves)return false;idle=0f;int k=Kind_,side=SideOf(k);bool fast=Input.GetKey(KeyCode.LeftShift)||Input.GetKey(KeyCode.RightShift);float step=fast?.05f:.01f;int up=((press&XPad.RB)!=0?1:0)-((press&XPad.LB)!=0?1:0),big=((press&XPad.Y)!=0?1:0)-((press&XPad.X)!=0?1:0),tilt=0;
   if(!typing){if(Input.GetKeyDown(KeyCode.PageUp))up++;if(Input.GetKeyDown(KeyCode.PageDown))up--;if(Input.GetKeyDown(KeyCode.RightBracket))big++;if(Input.GetKeyDown(KeyCode.LeftBracket))big--;if(Input.GetKeyDown(KeyCode.Period))tilt++;if(Input.GetKeyDown(KeyCode.Comma))tilt--;if(Input.GetKeyDown(KeyCode.Home)){RmKitBook.Home(Bench.Draft.Look,k);Bench.Edits++;}}
   if((h!=0||v!=0)&&View.Ok)Shove(RmDrag.Step(View,Hold_(k,side),RmDrag.Ways(k,false),side,h,v,step));if(up!=0)Shove(new Vector3(0f,up*step,0f));if(big!=0)Sized(big*.04f);if(tilt!=0&&RmKitBook.Turn(Bench.Draft.Look,k,RmKitBook.Tilt,tilt*.04f))Bench.Edits++;
   bool end=(press&(XPad.A|XPad.B))!=0||!typing&&(Input.GetKeyDown(KeyCode.Return)||Input.GetKeyDown(KeyCode.KeypadEnter)||Input.GetKeyDown(KeyCode.Escape));if(end){Bench.Moving=false;held=false;Bench.Edits++;}return true;}
  internal string StageHint{get{return Moves?"Drag a part to move it, with Shift up and down. Drag beside it to turn the car.":"Drag to turn it, the wheel to come closer.";}}
 }
}
