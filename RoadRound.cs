using System;
using System.Collections.Generic;
using UnityEngine;
namespace CitiesStreetRacing {
 // v34 (user: "some traffic vehicles and ambulances causes a jam and some cars start flying in the air"). The game's cars know no way
 // round something that stands in their lane: behind a wreck, a car that was hit, a crew at work or a racer that has stopped they wait for
 // good. A car that has stood for five seconds because of such a thing now steers round it: the points it drives for are moved to the side.
 public struct LaneThing {public Vector3 P,F;public float Half,Long;} // F: the way it points (level), Half, Long: half its width and length
 public static class RoadRound {
  public const float Room=.55f,Most=5.4f,Ahead=9f;public const int Wait=19; // steps of a car that can't go on (16 frames each)
  // Published whole by the two sides: what lies about in the city, and what racer mode has thrown or stands there itself.
  public static volatile LaneThing[] City=new LaneThing[0],Mode=new LaneThing[0];
  public static bool Any{get{return City.Length+Mode.Length>0;}}
  static bool Meets(Vector3 p,Vector3 f,float halfW,float halfL,LaneThing o,float shift,float far,out float side,out float wide){float x=o.P.x-p.x,z=o.P.z-p.z,along=x*f.x+z*f.z;side=x*f.z-z*f.x;float c=Math.Abs(o.F.x*f.x+o.F.z*f.z),n=Math.Abs(o.F.x*f.z-o.F.z*f.x);if(c+n<.5f){c=1f;n=0f;}wide=n*o.Long+c*o.Half;float al=c*o.Long+n*o.Half;
   if(Math.Abs(o.P.y-p.y)>3f||along<0f||along-al-halfL>far)return false;return Math.Abs(side-shift)<halfW+wide+.2f;}
  // The car at p that points along f (level, 1 long) stands: how far to the side (+ right) it has to steer to get by. False: nothing is
  // in its way, or there is no room. keep: the side of the road it drives on (+1 right): of two equal ways the one towards the middle.
  public static bool Way(Vector3 p,Vector3 f,float halfW,float halfL,IList<LaneThing> a,IList<LaneThing> b,float keep,out float shift){shift=0f;float side,wide;bool hit=false;float best=1e9f;int na=a.Count,n=na+b.Count;
   for(int i=0;i<n&&!hit;i++)hit=Meets(p,f,halfW,halfL,i<na?a[i]:b[i-na],0f,Ahead,out side,out wide);if(!hit)return false;
   for(int i=0;i<n;i++){LaneThing o=i<na?a[i]:b[i-na];if(!Meets(p,f,halfW,halfL,o,0f,16f,out side,out wide)&&Math.Abs(side)>9f)continue;for(int w=-1;w<=1;w+=2){float to=side+w*(halfW+wide+Room);if(Math.Abs(to)>Most)continue;float cost=Math.Abs(to)+(to*keep>0f?.8f:0f);if(cost>=best)continue;bool free=true;for(int k=0;k<n&&free;k++){float s2,w2;free=!Meets(p,f,halfW,halfL,k<na?a[k]:b[k-na],to,16f,out s2,out w2);}if(free){best=cost;shift=to;}}}
   return best<1e8f;}
  static readonly uint[] went=new uint[65536];
  // From the game's own look round (RmHooks.Mind; the simulation's thread): a car that has been standing too long.
  internal static void Try(ushort id,ref Vehicle v,Vector3 p,Vector3 f,Vector3 size,float keep){if(v.m_blockCounter<Wait||v.m_leadingVehicle!=0||(v.m_flags&Vehicle.Flags.Stopped)!=0)return;uint now=SimulationManager.instance.m_currentFrameIndex;if(now-went[id]<160u)return;went[id]=now;
   float s;if(!Way(p,f,size.x*.5f,size.z*.5f,City,Mode,keep,out s))return;Vector4 to=new Vector4(f.z*s,0f,-f.x*s,0f);v.m_targetPos0+=to;v.m_targetPos1+=to;v.m_targetPos2+=to;v.m_targetPos3+=to;}

  // What the city's own crashes have left lying, and the crews that stand by them (simulation thread, a few times a second).
  static float next;static readonly List<LaneThing> l=new List<LaneThing>();
  internal static void Look(float clock){if(clock<next&&clock>next-2f)return;next=clock+.25f;RoadDrama.Wreck[] w=RoadDrama.CrashEngine.Published;l.Clear();
   for(int i=0;i<w.Length;i++){RoadDrama.CrashPose q=w[i].Pose;if(q==null||q.Velocity.sqrMagnitude>.3f)continue;l.Add(Of(q.Position,q.Rotation,w[i].Size));}CitiesRaceLab.Incidents.Standing(l);if(l.Count>0||City.Length>0)City=l.ToArray();}
  internal static LaneThing Of(Vector3 p,Quaternion q,Vector3 size){Vector3 f=q*Vector3.forward;float m=Mathf.Sqrt(f.x*f.x+f.z*f.z);return new LaneThing{P=p,F=m>.1f?new Vector3(f.x/m,0f,f.z/m):Vector3.forward,Half=size.x*.5f,Long=size.z*.5f*Mathf.Clamp(m,.4f,1f)};}
  internal static void Clear(){City=new LaneThing[0];Mode=new LaneThing[0];next=0f;}
 }
}
