using System;
using UnityEngine;
namespace CitiesStreetRacing {
 // v26 (user: "another option to reposition the parts manually so the player has better control"): taking hold of a part in the picture of the car. All in
 // the car's own axes: the eye, how it looks, and how many pixels a metre is at one metre. No engine calls: VerifyV26Drag.cs.
 public struct RmView {
  public Vector3 Eye;public Quaternion Rot;public float K;public Vector2 Mid;public bool Ok; // K: half the picture's height in pixels through the tangent of half its angle; Mid: its middle on the screen, y down
  public static Quaternion Back(Quaternion q){return new Quaternion(-q.x,-q.y,-q.z,q.w);}
  public bool At(Vector3 p,out Vector2 s){Vector3 c=Back(Rot)*(p-Eye);s=Mid;if(c.z<.05f)return false;s=new Vector2(Mid.x+K*c.x/c.z,Mid.y-K*c.y/c.z);return true;}
 }
 public static class RmDrag {
  // How readily a kind goes each way when it is pulled (across - for a pair: out -, up, along): what lies on the car slides over it, what is round its ends goes up and down and in and out.
  public static Vector3 Ways(int kind,bool lift){switch(kind){case RmKitBook.Wing:case RmKitBook.Hood:case RmKitBook.Roof:return lift?new Vector3(0f,1f,0f):new Vector3(1f,0f,1f);case RmKitBook.Wheels:return new Vector3(1f,0f,0f);case RmKitBook.Sides:case RmKitBook.Arches:return lift?new Vector3(0f,1f,0f):new Vector3(.45f,1f,1f);default:return lift?new Vector3(0f,1f,0f):new Vector3(.5f,1f,1f);}}
  // The move (m; across, up, along) that takes the point p of the car as far over the screen as d says (pixels, y down); side: which of a pair is held (-1, 1; 0 for a single part).
  // Damped: a way that points at the eye hardly shows, and is left alone.
  public static Vector3 Pull(RmView v,Vector3 p,Vector3 ways,int side,Vector2 d){Vector2 o,a;if(!v.At(p,out o))return Vector3.zero;Vector3 jx=Vector3.zero,jy=Vector3.zero;const float e=.01f;float far=Math.Max(.5f,(p-v.Eye).magnitude);for(int i=0;i<3;i++){Vector3 q=p;q[i]+=i==0&&side<0?-e:e;if(!v.At(q,out a))return Vector3.zero;jx[i]=(a.x-o.x)/e;jy[i]=(a.y-o.y)/e;}
   Vector3 ray=(p-v.Eye)/far;for(int i=0;i<3;i++){float s=1f-Mathf.Min(1f,ray[i]*ray[i]);ways[i]*=s*s;} /* (seen nearly end on it would drift that way with every pull) */
   float damp=.14f*v.K/far;damp*=damp;float m=damp,n=0f,k=damp;for(int i=0;i<3;i++){m+=jx[i]*jx[i]*ways[i];n+=jx[i]*jy[i]*ways[i];k+=jy[i]*jy[i]*ways[i];}float det=m*k-n*n;if(!(det>1e-6f))return Vector3.zero;float x=(k*d.x-n*d.y)/det,y=(m*d.y-n*d.x)/det;Vector3 r=Vector3.zero;for(int i=0;i<3;i++)r[i]=Mathf.Clamp(ways[i]*(jx[i]*x+jy[i]*y),-.5f,.5f);return r;}
  // One step of a key: along the car's axis that goes most nearly that way on the screen (h to the right, v down), `step` metres.
  public static Vector3 Step(RmView view,Vector3 p,Vector3 ways,int side,int h,int v,float step){Vector2 o,a;if(!view.At(p,out o))return Vector3.zero;Vector2 d=new Vector2(h,v).normalized;int best=-1;float most=.12f,sign=1f;for(int i=0;i<3;i++){if(ways[i]<=0f)continue;Vector3 q=p;q[i]+=i==0&&side<0?-.01f:.01f;if(!view.At(q,out a))continue;Vector2 g=(a-o)*(100f*(p-view.Eye).magnitude/view.K);float c=Vector2.Dot(g,d);if(Math.Abs(c)>most){most=Math.Abs(c);best=i;sign=Math.Sign(c);}}Vector3 r=Vector3.zero;if(best>=0)r[best]=sign*step;return r;}
  // How near the mouse is to a box of the car: less than 0, inside its outline (the smaller the outline the lower), else how many pixels away.
  public static float Near(RmView v,Vector3 mid,Vector3 half,Vector2 m){Vector2 lo=new Vector2(1e9f,1e9f),hi=-lo,s;for(int i=0;i<8;i++){if(!v.At(mid+new Vector3((i&1)==0?-half.x:half.x,(i&2)==0?-half.y:half.y,(i&4)==0?-half.z:half.z),out s))return 1e9f;lo=Vector2.Min(lo,s);hi=Vector2.Max(hi,s);}
   float x=Math.Max(0f,Math.Max(lo.x-m.x,m.x-hi.x)),y=Math.Max(0f,Math.Max(lo.y-m.y,m.y-hi.y));if(x>0f||y>0f)return Mathf.Sqrt(x*x+y*y);return -1e6f/(1f+(hi.x-lo.x)*(hi.y-lo.y)*.001f);}
  // Which part is under the mouse (-1: none), and which of a pair. has: whether there is one of a kind, and its box.
  public delegate bool Box(int kind,out Vector3 mid,out Vector3 half);
  public static int Hit(RmView v,Box has,Vector2 m,float reach,out int side){int best=-1;float least=reach;side=0;for(int k=0;k<RmKitBook.Kinds;k++){Vector3 mid,half;if(!has(k,out mid,out half))continue;bool two=RmKitBook.Paired(k)&&half.x>.3f;for(int s=two?-1:0;s<=(two?1:0);s+=2){if(two&&(v.Eye.x*s<0f))continue; /* (the one behind the car isn't meant) */Vector3 c=mid,h=half;if(two){h.x=.09f;c.x=s*(half.x-.09f);}for(int e=k==RmKitBook.Wheels?-1:0;e<=(k==RmKitBook.Wheels?1:0);e+=2){Vector3 c2=c,h2=h;if(e!=0){h2.z=half.y;c2.z=e*(half.z-half.y);}float q=Near(v,c2,h2,m);if(q<least){least=q;best=k;side=s;}}}}return best;}
 }
}
