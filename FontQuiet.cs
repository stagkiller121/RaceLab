using System;
using System.Reflection;
using HarmonyLib;
using UnityEngine;
namespace CitiesStreetRacing {
 // v21, the stutter: Unity tells everybody when any font's picture was made again, and in this game every label of the
 // whole interface listens - and works itself out again whichever font it was (UITextComponent.OnFontTextureRebuilt doesn't
 // look). Racer mode's large figures made its own font's picture grow again and again, above all in a race. Nobody but us
 // uses that font, and IMGUI needs no telling: its rebuilds stay between Unity and us.
 public static class FontQuiet {
  public static int Kept;static Font ours; // Kept: rebuilds nobody heard of (in the record, RacerMode.Pace)
  public static void Install(Harmony h){MethodInfo m=typeof(Font).GetMethod("InvokeTextureRebuilt_Internal",BindingFlags.NonPublic|BindingFlags.Static,null,new Type[]{typeof(Font)},null);if(m==null){Debug.LogWarning("[RaceLab] Font rebuilds can't be kept quiet here");return;}h.Patch(m,prefix:new HarmonyMethod(typeof(FontQuiet).GetMethod("Rebuilt")));}
  public static void Ours(Font f){ours=f;}
  public static bool Rebuilt(Font font){if((object)ours==null||font!=ours)return true;Kept++;return false;}
 }
}
