using System;
using UnityEngine;
namespace CitiesStreetRacing {
 // The panel's words and sums (v20), without the engine: the tests run them.
 public static class PanelText {
  // A window's place on another screen: as big for that screen as it was for the old one, at the same spot.
  public static Rect Refit(Rect r,Vector2 was,Vector2 now){if(was.x<1f||was.y<1f||now.x<1f||now.y<1f)return r;float k=Auto(now.x,now.y)/Auto(was.x,was.y),w=Mathf.Min(r.width*k,now.x),h=Mathf.Min(r.height*k,now.y);
   float fx=was.x-r.width>1f?Mathf.Clamp01(r.x/(was.x-r.width)):0f,fy=was.y-r.height>1f?Mathf.Clamp01(r.y/(was.y-r.height)):0f;return new Rect(Mathf.Round(fx*(now.x-w)),Mathf.Round(fy*(now.y-h)),Mathf.Round(w),Mathf.Round(h));}
  public static float Auto(float w,float h){return Mathf.Clamp(Mathf.Min(h/1080f,w/1760f),.8f,2.4f);}
  public static string Many(int n,string one,string many=null){return n+" "+(n==1?one:many??one+"s");}
  // A route in a line. (As the crow flies between its checkpoints, and a fifth more: the roads aren't worked out until it is raced.)
  public static string Route(Track t){if(t.Kind==TrackKind.Radius)return "A circle "+Length(t.Radius*2f)+" across: a new random route every race"+(t.Laps>1?", "+t.Laps+" laps when it is a circuit":"")+(t.Rally?", dirt roads first":"");
   float d=0f;Vector3 at=t.Meet;foreach(Vector3 p in t.Points){d+=(p-at).magnitude;at=p;}bool loop=t.Kind==TrackKind.Circuit;if(loop)d+=(t.Meet-at).magnitude;
   return Many(t.Points.Count,"checkpoint")+(loop?", "+Many(t.Laps,"lap")+" of about ":", about ")+Length(d*1.2f)+(t.Rally?", dirt roads first":"");}
  // The set-up of a race: police -1 not asked (a legal race), 0 none, 1 they may show up, 2 from the start.
  public static string Setup(int racers,string kind,int police,bool rolling){return racers+" racers, "+(kind??"").ToLowerInvariant()+(police==0?", no police":police==1?", police may show up":police==2?", police from the start":"")+(rolling?", rolling start":"");}
  public static string Cut(string s,int most){s=s??"";return s.Length<=most?s:s.Substring(0,Math.Max(1,most-1)).TrimEnd()+"\u2026";}
  public static string Length(float metres){return metres<=0f?"":metres<950f?(Mathf.RoundToInt(metres/10f)*10)+" m":(metres/1000f).ToString("0.0",System.Globalization.CultureInfo.InvariantCulture)+" km";}
 }
}
