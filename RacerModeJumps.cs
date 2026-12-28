using System;
using System.Collections.Generic;
using UnityEngine;
namespace CitiesStreetRacing {
 // v29: over a ramp. The ramps that stand about the city (the hidden signs' ones, RmSigns) as ways off the race's line: straight up it, through the
 // air, and on to the next place of the line. Whether there is room to land is seen as for any way between houses (AlleySearch.Driven, by the exact land).
 public static class RmJumps {
  // foot, yaw, high: of the ramp. Comes back with its way from the line and back to it, or null: it leads nowhere they want to go.
  public static Vector3[] Way(RmLine k,Vector3 foot,float yaw,float high,float before=70f,float after=190f){Vector3 d=new Vector3(Mathf.Sin(yaw),0f,Mathf.Cos(yaw));float up=high*RmSigns.Slope,land=up+Mathf.Lerp(16f,34f,Mathf.Clamp01((high-1f)/3f));int a=-1,b=-1;float from=0f,to=0f,lat;
   for(float x=-6f;x>=-before&&a<0;x-=4f){int i=On(k,foot+d*x,0,out lat);if(i>=0&&Vector3.Dot(Dir(k,i),d)>.55f){a=i;from=x;}}if(a<0)return null;
   for(float x=land;x<=after&&b<0;x+=4f){int i=On(k,foot+d*x,a+6,out lat);if(i>=0&&Vector3.Dot(Dir(k,i),d)>.1f){b=i;to=x;}}if(b<0)return null;
   List<Vector3> w=new List<Vector3>{k.C[a]};for(float x=Math.Min(from+8f,-3f);x<to-4f;x+=6f){Vector3 p=foot+d*x;p.y=Mathf.Lerp(k.C[a].y,k.C[b].y,Mathf.Clamp01((x-from)/Math.Max(1f,to-from)));w.Add(p);}w.Add(k.C[b]);return w.Count<4?null:w.ToArray();}
  static Vector3 Dir(RmLine k,int i){return new Vector3(-k.R[i].z,0f,k.R[i].x);}
  // The point of the line whose street p is on (-1: on none of it).
  static int On(RmLine k,Vector3 p,int from,out float lat){int best=-1;float bd=26f*26f;lat=0f;for(int i=from;i<k.N;i++){float x=p.x-k.C[i].x,z=p.z-k.C[i].z,q=x*x+z*z;if(q>=bd||Math.Abs(p.y-k.C[i].y)>5f)continue;float l=x*k.R[i].x+z*k.R[i].z,al=-x*k.R[i].z+z*k.R[i].x;if(Math.Abs(al)>3f||l<k.Lo[i]-1f||l>k.Hi[i]+1f)continue;bd=q;best=i;lat=l;}return best;}
 }
 public sealed partial class RacerMode {
  void JumpsBegin(RmLine l){for(int i=0;i<signs.Count;i++){RmSign s=signs[i];if(!s.Ramp||s.Shut||s.High>4f)continue;Vector3[] w=RmJumps.Way(l,s.Foot,s.Yaw,s.High);if(w!=null)cuts.Learn(w,"jump");}}
 }
}
