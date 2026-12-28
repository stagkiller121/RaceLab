using System;
using System.Collections.Generic;
using UnityEngine;
namespace CitiesStreetRacing {
 // v20 Saving a moment after the last change: a slider that is
 // being pulled does not write its file at every step, and one left alone is not forgotten. And the words of the signs. Unity thread only.
 public static class UiExtras {
  static readonly List<Action> due=new List<Action>();static float at;
  // `save` runs once, .6 s after the last change (or as the city is left).
  public static void Soon(Action save){if(!due.Contains(save))due.Add(save);at=Time.unscaledTime+.6f;}
  // (every frame: RaceControls and SceneVisuals; now: they are taken away with the city)
  internal static void Flush(bool now){if(due.Count==0||!now&&Time.unscaledTime<at)return;Action[] all=due.ToArray();due.Clear();foreach(Action a in all)try{a();}catch(Exception ex){Debug.LogWarning("[StreetRacing] Saving a setting: "+ex.Message);}}


  // ---- the words of the signs over the city (no engine calls: VerifyOverlay) ----
  // A crash being cleared: its number and who is there (roles: bit 0 police, 1 medics, 2 fire crew, 3 tow truck, 4 its driver, hurt).
  static readonly string[] there={"police","medics","fire crew","tow truck","driver hurt"};
  public static string Crash(int number,int roles){string s="";for(int i=0;i<there.Length;i++)if((roles&1<<i)!=0)s+=(s.Length>0?", ":"  \u00b7  ")+there[i];return "Crash "+number+s;}
  // A street race meet (count: seconds to the start; 0: the countdown is not shown).
  public static string Meet(MeetPhase p,int people,int needed,int count){switch(p){case MeetPhase.Crowd:return "Street race meet: "+people+" of "+needed+" here";case MeetPhase.Gathering:return "Street race meet";case MeetPhase.Lineup:return "Racers to the line";
    case MeetPhase.Countdown:return count>0?"Get ready... "+count:"Flares up";case MeetPhase.Racing:return "Race on";}return "";}
 }
}
