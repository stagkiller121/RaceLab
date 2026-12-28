using System;
using System.Text;
using ColossalFramework.Math;
using UnityEngine;
namespace CitiesStreetRacing {
 // What the Race maker's new things show (v22): the co-driver's line, who still has to take the joker lap, how long a handicap start still holds the
 // player, and the joker's way on the ground. Unity's thread; the words are made twice a second.
 static class MakerShow {
  static float next;static string joker="",wait="";static Color tint;static ushort of;static int errors;
  internal static void Paint(ushort car){try{CoDriver.Paint(PlayerDrive.Car);if(car==0){of=0;return;}if(car!=of||Time.unscaledTime>=next){of=car;next=Time.unscaledTime+.5f;Words(car);}float k=Hud.K;Rect h=RaceShow.HudRect(car);
    if(wait.Length>0)Line(new Vector2(h.center.x,Screen.height*.3f),wait,24f,Ui.Warn,k);if(joker.Length>0)Line(new Vector2(h.center.x,h.y-22f*k),joker,13f,tint,k);}
   catch(Exception ex){if(errors++<5)Debug.LogWarning("[RaceLab] Race maker's lines: "+ex);}}
  static void Line(Vector2 mid,string t,float size,Color c,float k){float w=Hud.Wide(t,size)+34f*k,h=size*1.9f*k;Rect r=new Rect(Mathf.Round(mid.x-w*.5f),Mathf.Round(mid.y-h*.5f),w,h);Hud.Panel(r,c);Hud.Text(new Rect(r.x+6f*k,r.y,r.width-6f*k,h),t,size,Color.white,TextAnchor.MiddleCenter);}
  static void Words(ushort car){joker=wait="";if(RaceEngine.IsPlayer(car)){float w=RaceEngine.Holds(car);if(w>1.5f)wait="YOU GO IN "+Mathf.CeilToInt(w)+" S";}
   RaceCourse k=RaceEngine.CourseOf(car);if(k==null||!k.JokerRace)return;if(JokerRules.Off(k)){joker="No joker lap: the shortcut is closed";tint=Ui.Dim;return;}
   bool mine=RaceEngine.IsPlayer(car);StringBuilder b=new StringBuilder();int left=0;foreach(Standing s in Street.Standings){if(s.Finished||RaceEngine.CourseOf(s.Car)!=k||RaceEngine.Jokers(s.Car)!=0)continue;left++;if(left<=3&&(!mine||s.Car!=car))b.Append(b.Length>0?", ":"").Append(League.NameOf(s.Car));}
   int own=RaceEngine.Jokers(car);tint=own==1?Ui.Good:own>1?Ui.Bad:Ui.Warn;joker=(own==1?"Joker taken":own>1?"Joker taken "+own+" times: +"+(int)JokerRules.Fine(own,false)+" s":"Joker still to take")+(b.Length==0?"":left>3?".  Still to go: "+b+" and more":".  Still to go: "+b);}
  // The marked shortcut: chevrons over the grass, for the race that is watched (RaceOverlay).
  internal static void Ground(RenderManager.CameraInfo info){if(RacerMode.On)return;ushort car=PlayerDrive.Car;if(car==0||!RaceEngine.IsPlayer(car))car=ActionCamera.Following;if(car==0)return;RaceCourse k=RaceEngine.CourseOf(car);if(k==null||!k.JokerRace||JokerRules.Off(k))return;RaceCourse[] c=k.Cuts;int at=k.JokerAt;if(c==null||at<0||at>=c.Length)return;RaceCourse w=c[at];
   int i=w.At(0,w.CutIn);float shift=Mathf.Repeat(Time.realtimeSinceStartup*8f,16f),s=w.CutIn+shift;for(int n=0;n<40&&s<w.CutOut;n++,s+=16f){i=w.At(i,s);Vector3 p=w.C[i],d=w.D[i];d.y=0f;if(d.sqrMagnitude<.01f)continue;d.Normalize();Vector3 r=new Vector3(d.z,0f,-d.x);
    RenderManager.instance.OverlayEffect.DrawQuad(info,new Color(1f,.55f,.1f,.7f),new Quad3(p-d*1.6f-r*2.4f,p+d*1.6f,p+d*1.6f,p-d*1.6f+r*2.4f),p.y-6f,p.y+6f,false,true);}}
 }
}
