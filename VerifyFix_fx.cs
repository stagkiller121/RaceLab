// Offline tests: found while reviewing the drawing and the effects (RacerModeDraw.cs, RacerModeFx.cs). See VerifyStreet.cs.
using System;
using System.Reflection;
using UnityEngine;
using CitiesStreetRacing;
public static partial class VerifyHarmony {
 // A beam is no wall of light to stop in: the garages stand in the middle of theirs, the races' starts in theirs.
 static void V20_FxInside(){Func<float,float> f=(Func<float,float>)Delegate.CreateDelegate(typeof(Func<float,float>),typeof(RacerMode).GetMethod("Inside",BindingFlags.Static|BindingFlags.NonPublic));float was=f(0f);Require(was>.1f&&was<.3f&&f(5f)==was,"beams: thin for a car standing in one ("+was+")");
  bool up=true;for(float d=0f;d<200f;d+=1f){float a=f(d);up&=a>=was&&a<=1f;was=a;}Require(up,"beams: brighter the further off");Require(f(36f)>.999f,"beams: in full from 36 m");}
 // When the game's drawing calls the mode's every frame, the mode never draws by itself, whichever of the two comes first in a frame; three frames without a call and it does.
 static void V20_FxOnce(){Type r=typeof(RmRender);BindingFlags any=BindingFlags.Static|BindingFlags.NonPublic|BindingFlags.Public;FieldInfo seen=r.GetField("seenAt",any),drew=r.GetField("drewAt",any),err=r.GetField("errors",any);Func<int,bool> missing=(Func<int,bool>)Delegate.CreateDelegate(typeof(Func<int,bool>),r.GetMethod("Missing",any)),once=(Func<int,bool>)Delegate.CreateDelegate(typeof(Func<int,bool>),r.GetMethod("Once",any));object s0=seen.GetValue(null),d0=drew.GetValue(null),e0=err.GetValue(null);
  try{bool right=true;err.SetValue(null,0);foreach(bool modeFirst in new[]{true,false}){seen.SetValue(null,99);for(int n=100;n<160;n++){int drawn=0;Action mode=()=>{if(missing(n)&&once(n))drawn+=100;},game=()=>{seen.SetValue(null,n);if(once(n))drawn++;};if(modeFirst){mode();game();}else{game();mode();}right&=drawn==1;}}
   Require(right,"drawing: the cars once a frame, by the game's drawing, whichever comes first");
   int own=0;for(int n=160;n<170;n++)if(missing(n)&&once(n))own++;Require(own>=7,"drawing: without the game's call the mode draws by itself ("+own+" of 10)");seen.SetValue(null,170);err.SetValue(null,6);Require(missing(170),"drawing: and when the call keeps failing");}
  finally{seen.SetValue(null,s0);drew.SetValue(null,d0);err.SetValue(null,e0);}}
}
