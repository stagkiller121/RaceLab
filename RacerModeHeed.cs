using System;
using UnityEngine;
namespace CitiesStreetRacing {
 // v23 (user: "Make it to where the traffic is more aware of the racers to avoid crashing into them and ramming into players
 // on the highway"): what a driver of the city makes of a racer. They look as far ahead as they need to stop, reckon where
 // both will be over the next seconds, and brake, wait or move over in good time. Plain maths, nothing of the engine is
 // asked (it runs in the simulation, on any thread): VerifyV23Heed.cs drives it offline. RmHooks.Mind uses it.
 public struct RmAhead {public Vector3 P0,P1,P2,P3,P4; // where the car is, and the points it steers for
  public RmAhead(Vector3 a,Vector3 b,Vector3 c,Vector3 d,Vector3 e){P0=a;P1=b;P2=c;P3=d;P4=e;}
  // The place `far` metres along it, and the way it goes there (level). Past its end it goes straight on; `f` where it has no length.
  public Vector3 At(float far,Vector3 f,out Vector3 dir){Vector3 a=P0;dir=f;for(int i=1;i<=4;i++){Vector3 b=i==1?P1:i==2?P2:i==3?P3:P4;float x=b.x-a.x,z=b.z-a.z,m=Mathf.Sqrt(x*x+z*z);if(m<.5f||i==1&&x*f.x+z*f.z<=0f)continue; /* (the point just passed) */dir=new Vector3(x/m,0f,z/m);if(far<=m){Vector3 p=a+dir*far;p.y=a.y+(b.y-a.y)*(far/m);return p;}far-=m;a=b;}return a+dir*far;}
 }
 public struct RmHeedWord {
  public float Most;  // m/s it should go at most (a very large number: as it likes)
  public float Ease;  // -1 to 1: move over to the left or right
  public bool Hard;   // it has to brake as hard as it can
 }
 public static class RmHeed {
  public const float Free=1e6f,Sure=2.4f,Farthest=230f,Over=1f; // Free: no limit. Sure: how many seconds ahead a car that moves can be reckoned. Over: metres it moves over at most
  static float Side(Vector3 d,Vector3 e){return d.x*e.z-d.z*e.x;} // to the right of the way e
  static float Along(Vector3 d,Vector3 e){return d.x*e.x+d.z*e.z;}
  // How long and wide the racer is along and across the way e (a car that stands across the road is a wide one).
  static void Foot(RmHooks.Seen s,Vector3 e,out float along,out float side){float c=s.F.x*e.x+s.F.z*e.z,x=s.F.x*e.z-s.F.z*e.x;if(c<0f)c=-c;if(x<0f)x=-x;if(c+x<.5f){along=side=Math.Max(s.Half,s.Long);return;}along=c*s.Long+x*s.Half;side=x*s.Long+c*s.Half;}
  // Where the racer will be in t seconds: on in the same bend.
  static Vector3 Then(RmHooks.Seen s,float t){float a=Mathf.Clamp(s.W,-1.2f,1.2f)*t*.5f,c=Mathf.Cos(a),n=Mathf.Sin(a);return new Vector3(s.P.x+(s.V.x*c+s.V.z*n)*t,s.P.y+s.V.y*t,s.P.z+(s.V.z*c-s.V.x*n)*t);}
  // How far apart they must be for nothing to happen: -1 they touch at t.
  static bool Meets(RmAhead way,Vector3 f,float v,float halfW,float halfL,RmHooks.Seen s,float t,out Vector3 e,out float side){Vector3 q=way.At(v*t,f,out e),r=Then(s,t)-q;side=Side(r,e);if(r.y>3f||r.y<-3f)return false;float al,sl;Foot(s,e,out al,out sl);float a=Along(r,e),x=Math.Abs(Side(s.V,e)),wide=x>3f&&x>Math.Abs(Along(s.V,e))?1f:0f; /* (one that crosses is given more room: a near miss is let past too) */return Math.Abs(a)<halfL+al+.5f+2.5f*wide&&Math.Abs(side)<halfW+sl+.3f+.12f*Math.Min(t,2.5f)+1.2f*wide;}
  // One in front in its own lane that goes the same way, or stands: the distance is kept, wanted sooner than it is needed; and
  // never so near and fast that it couldn't stop behind it should that one brake as hard as a racer can.
  const float RacerBrakes=9f,Wakes=.4f; // m/s2; seconds until it brakes
  static void Follow(ref RmHeedWord w,RmAhead way,Vector3 f,float v,float halfW,float halfL,float brake,RmHooks.Seen s,Vector3 d){Vector3 e,q=way.At(Mathf.Sqrt(d.x*d.x+d.z*d.z),f,out e),r=s.P-q;float al,sl;Foot(s,e,out al,out sl);if(Math.Abs(Side(r,e))>halfW+sl+.3f||Math.Abs(r.y)>3f)return;
   float vs=Math.Max(0f,Along(s.V,e)),x=Math.Abs(Side(s.V,e)),gap=Mathf.Sqrt(d.x*d.x+d.z*d.z)-halfL-al,need=2f+.7f*v;if(gap<need)w.Most=Math.Min(w.Most,Math.Max(0f,vs-(need-gap)*.3f));if(x>3f&&x>.5f*vs)return; /* (it only crosses) */
   need=2f+.7f*vs;if(vs>1f&&v>vs&&gap>=need)w.Most=Math.Min(w.Most,vs+Mathf.Sqrt(1.2f*brake*(gap-need)));
   float hard=1.9f*brake,room=Math.Max(0f,gap-1.5f)+vs*vs/(2f*RacerBrakes),most=hard*(Mathf.Sqrt(Wakes*Wakes+2f*room/hard)-Wakes);if(v>most){w.Most=Math.Min(w.Most,most);if(v>vs&&v>most+1.2f)w.Hard=true;}}
  // f: the way it points (level, 1 long). v: its speed, brake: what it brakes with (m/s, m/s2). keep: the side it drives on (+1 right).
  public static RmHeedWord Look(RmAhead way,Vector3 f,float v,float halfW,float halfL,float brake,RmHooks.Seen s,float keep){RmHeedWord w=new RmHeedWord{Most=Free};if(!(brake>.5f))brake=.5f;Vector3 d=s.P-way.P0;float rv=Mathf.Sqrt(s.V.x*s.V.x+s.V.z*s.V.z),reach=Math.Min(Farthest,25f+v*v/(1.2f*brake)+(v+rv)*Sure);if(d.x*d.x+d.z*d.z>reach*reach||d.y>12f||d.y<-12f)return w;
   float al0,sl0,a0=Along(d,f),b0=Side(d,f);Foot(s,f,out al0,out sl0);bool behind=a0+al0*.5f<-halfL*.5f; // (most of it is behind the middle of this car)
   // when do they meet?
   float end=Mathf.Clamp(v/(.6f*brake)+1.5f,Sure,7f),was=0f,hit=-1f;Vector3 e=f;float side=b0;for(float t=0f;t<=end;t+=.25f){if(t>Sure&&rv>3f&&Along(s.V,f)<.8f*rv)break; /* (where one that crosses will be by then nobody knows) */if(Meets(way,f,v,halfW,halfL,s,t,out e,out side)){hit=t;break;}was=t;}
   if(!behind&&a0>0f)Follow(ref w,way,f,v,halfW,halfL,brake,s,d);
   if(hit<0f)return w; /* (nothing will happen: only the distance to the one in front is kept) */
   if(hit>0f)for(int k=0;k<4;k++){float m=(was+hit)*.5f;Vector3 e2;float s2;if(Meets(way,f,v,halfW,halfL,s,m,out e2,out s2)){hit=m;e=e2;side=s2;}else was=m;}
   float going=Along(s.V,e),away=side>.35f?-1f:side<-.35f?1f:keep,off=v*hit;
   if(behind){if(going>v+.5f)w.Ease=away;else if(Math.Abs(b0)>halfW+sl0)w.Ease=b0>0f?-1f:1f; /* (beside it: not into it) */return w;} // it comes from behind: braking would only make it worse, so it holds its speed and makes room
   float on=Math.Max(0f,going),left=Math.Max(0f,off-1.2f);w.Most=Math.Min(w.Most,Mathf.Sqrt(on*on+1.2f*brake*left));
   bool late=v>on&&(v*v-on*on)>1.9f*brake*Math.Max(.4f,left);
   w.Hard|=late;if(going<-2f||late||on<v&&off<1.5f*v&&Math.Abs(side)>.5f||Math.Abs(b0)>halfW+sl0&&a0<halfL+al0)w.Ease=away; // head on, or too late to stop, or half beside it: also out of its way
   return w;}
  // Several of them: the slowest speed asked for, the first who wants room.
  public static RmHeedWord Both(RmHeedWord a,RmHeedWord b){return new RmHeedWord{Most=Math.Min(a.Most,b.Most),Hard=a.Hard||b.Hard,Ease=a.Ease==0f?b.Ease:b.Ease==0f||a.Ease==b.Ease?a.Ease:0f};} /* (one on each side: it stays where it is) */
 }
}
