using System;
using System.Collections.Generic;
using System.Reflection;
using CitiesStreetRacing;
using ColossalFramework.UI;
using HarmonyLib;
using UnityEngine;

public static partial class VerifyHarmony {
 // Which buttons the screen names: those of what the player holds, not of whatever is plugged in.
 static void V20_PadInHand(){MethodInfo m=typeof(RacerMode).GetMethod("PadInHand",BindingFlags.Static|BindingFlags.NonPublic);Func<bool,bool,XPad,bool> f=(was,key,p)=>(bool)m.Invoke(null,new object[]{was,key,p});XPad none=new XPad(),drift=new XPad{LX=-5200,RY=4100,LT=12};
  Require(!f(false,false,none)&&!f(false,false,drift)&&!f(false,true,drift),"a controller only plugged in, or with loose sticks, is not in use");
  Require(f(false,false,new XPad{Buttons=XPad.A})&&f(false,false,new XPad{LX=short.MinValue})&&f(false,false,new XPad{RT=255})&&f(false,true,new XPad{Buttons=1}),"a button, a stick (also all the way left) or a trigger puts it in use");
  Require(f(true,false,none)&&!f(true,true,none),"it stays in use until a key or the mouse is pressed");}
 // The game's own keys, also those of a controller that Steam looks after, do nothing in racer mode; a window of the game can be shown over it.
 static void V20_GameKeys(){const BindingFlags any=BindingFlags.Instance|BindingFlags.Static|BindingFlags.Public|BindingFlags.NonPublic;MethodInfo keys=typeof(RacerMode).Assembly.GetType("CitiesStreetRacing.RmHooks",true).GetMethod("Keys",any);Harmony h=new Harmony("verify.screen.keys");
  foreach(string n in new[]{"OnProcessKeyEvent","Update"}){MethodInfo g=typeof(GameKeyShortcuts).GetMethod(n,any);bool ok=g!=null;if(ok){h.Patch(g,prefix:new HarmonyMethod(keys));ok=Harmony.GetPatchInfo(g)!=null;h.Unpatch(g,keys);}Require(ok,"the game's shortcuts: "+n+" can be held back");}
  MethodInfo frame=typeof(RacerMode).GetMethod("Frame",any),show=typeof(RacerMode).GetMethod("Show",any),view=typeof(UIView).GetMethod("Show",new[]{typeof(bool)}),gui=typeof(RacerMode).GetMethod("OnGUI",any),has=typeof(UIView).GetMethod("HasModalInput",any);bool stops=false;foreach(CodeInstruction i in PatchProcessor.GetOriginalInstructions(gui)){FieldInfo f=i.operand as FieldInfo;if(f!=null&&f.Name=="windowUp")stops=true;}
  Require(V20Calls(frame,has)&&V20Calls(frame,show)&&V20Calls(show,view)&&stops,"a window of the game's own is shown, and nothing is painted over it");}
 // Does this method's code call that one? (its bytes: call or callvirt, then the token)
 static bool V20Calls(MethodInfo m,MethodInfo what){byte[] il=m.GetMethodBody().GetILAsByteArray();for(int i=0;i+4<il.Length;i++)if(il[i]==0x28||il[i]==0x6F)try{if(m.Module.ResolveMethod(BitConverter.ToInt32(il,i+1))==what)return true;}catch(Exception){}return false;}
}
