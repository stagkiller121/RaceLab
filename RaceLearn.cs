using System;
using System.Collections.Generic;
using UnityEngine;
namespace CitiesStreetRacing {
 // They learn from you (v22). In a Race maker race the player leaves the road and comes back ahead of where the road would have him: that way is
 // looked over by the rules of every other shortcut (nothing in it, not too steep, wide enough, really quicker) and, if it passes, it is one of the
 // course's from then on. Only the bold go there, and they say so. Kept until the city is left: the next race over the same roads has it too.
 // Simulation thread; On is the settings page's switch.
 public sealed class LearnedWay {public float From,To;public Vector3[] P;public Vector3 A,B;} // From, To: metres along the course (its first lap); P the way; A, B its ends, to find it again on another race's course
 public static class RaceLearn {
  public static volatile bool On=true;public const float Least=.4f,BoldEnough=.5f;const int Most=24;
  static readonly List<LearnedWay> kept=new List<LearnedWay>();public static int Kept{get{return kept.Count;}}
  internal static void Clear(){kept.Clear();}
  internal static void Came(RaceCourse k,RaceCourse main,float left,float back,List<Vector3> trail,float time){if(!On||!ShortcutWork.On||trail.Count<4||time<1f)return;LearnedWay w=Way(k,left,back,trail);ShortcutWork.Want(k,w);
   if(main==null)return;if(main!=k)Also(main,w);if(main.Branches!=null)foreach(RaceCourse b in main.Branches)if(b!=k)Also(b,w);} /* (the others may be on another of the race's ways) */
  static void Also(RaceCourse k,LearnedWay w){if(k==null||!k.Ready)return;LearnedWay here=On_(k,w);if(here!=null)ShortcutWork.Want(k,here);}
  // The way as the course's first lap has it.
  public static LearnedWay Way(RaceCourse k,float left,float back,List<Vector3> trail){float lap=k.Closed&&k.LapLength>1f?Mathf.Floor(left/k.LapLength)*k.LapLength:0f;return new LearnedWay{From=left-lap,To=back-lap,P=trail.ToArray(),A=trail[0],B=trail[trail.Count-1]};}
  // It passed: remembered for the next race.
  internal static void Keep(LearnedWay w,float saves){foreach(LearnedWay o in kept)if((o.A-w.A).sqrMagnitude<400f&&(o.B-w.B).sqrMagnitude<400f)return;if(kept.Count>=Most)kept.RemoveAt(0);kept.Add(w);ushort car=PlayerDrive.Car;if(car!=0)Popups.Add(car,"YOUR SHORTCUT IS KNOWN NOW",2);Debug.Log("[RaceLab] A shortcut learned from the player, worth "+saves.ToString("0.0")+" s");}
  // Another race's course has been searched: does it pass both ends of a way learned before?
  internal static void Again(RaceCourse k){if(On)foreach(LearnedWay w in kept){LearnedWay here=On_(k,w);if(here!=null)ShortcutWork.Want(k,here);}}
  // (public for the tests) Where a way is on a course: its ends beside the road, in that order, not two checkpoints apart; null: not on it.
  public static LearnedWay On_(RaceCourse k,LearnedWay w){int n=k.Closed?k.LapPoints:k.Count,a=Near(k,w.A,0,n,16f);if(a<0)return null;int b=Near(k,w.B,a+2,Math.Min(n,k.At(a,k.S[a]+900f)),12f);if(b<0)return null;return new LearnedWay{From=k.S[a],To=k.S[b],P=w.P,A=w.A,B=w.B};}
  static int Near(RaceCourse k,Vector3 p,int from,int to,float reach){int at=-1;float best=reach*reach;for(int i=from;i<to;i++){float dx=k.C[i].x-p.x,dz=k.C[i].z-p.z,d=dx*dx+dz*dz;if(d<best&&Math.Abs(k.C[i].y-p.y)<4f){best=d;at=i;}}return at;}
  // A rival goes the player's way: once for each shortcut and race it is said.
  static Cut said;internal static void TookIt(ushort id,Cut c){if(said==c)return;said=c;string who=League.NameOf(id);RaceNews.Add(id,PlayerDrive.Car,NewsKind.Final,0f,who+" took your shortcut");ushort me=PlayerDrive.Car;if(me!=0)Popups.Add(me,who.ToUpperInvariant()+" TOOK YOUR SHORTCUT",3);}
 }
}
