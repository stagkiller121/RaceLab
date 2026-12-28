using System;
using System.Reflection;
using ColossalFramework.Plugins;
using ColossalFramework.UI;
using UnityEngine;
namespace CitiesStreetRacing {
 // RaceLab from the Workshop and one in the Mods folder, both switched on: everything would run twice in the same city (two police, two sets of patches, two
 // saves over each other). One of them stands down: it loads nothing, saves nothing and says so.
 public static class TwoCopies {
  public static bool Down{get;private set;}
  // other: another RaceLab is switched on. knows: it has this check too. running: one of them has already started in this city.
  public static bool Yield(bool other,bool knows,bool running){return other&&(!knows||running);}
  internal static bool Check(){Down=false;try{bool other=false,knows=true;Assembly own=typeof(TwoCopies).Assembly;
    foreach(PluginManager.PluginInfo p in PluginManager.instance.GetPluginsInfo()){if(p==null||!p.isEnabled||p.ContainsAssembly(own))continue;
     foreach(Assembly a in p.GetAssemblies())if(a!=null&&a!=own&&a.GetName().Name=="RaceLab"){other=true;if(a.GetType("CitiesStreetRacing.TwoCopies")==null)knows=false;}}
    Down=Yield(other,knows,other&&GameObject.Find("CrimeLab controls")!=null);}catch(Exception ex){Debug.LogError("[RaceLab] Looking for a second copy: "+ex);}return Down;}
  internal static void Say(){CrashRecorder.Step("two copies of RaceLab are on: this one stands down");
   try{UIView.library.ShowModal<ExceptionPanel>("ExceptionPanel").SetMessage("Two copies of RaceLab are on","RaceLab is switched on twice: the one from the Workshop and the one in your Mods folder. Only one of them is running now, and it may be the older one.\n\nGo to the main menu, open Content Manager, then Mods, switch one of the two off and load the city again.",false);}catch(Exception ex){Debug.LogError("[RaceLab] "+ex);}}
 }
}
