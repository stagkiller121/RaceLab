using System;
using System.Collections.Generic;
using UnityEngine;
namespace CitiesStreetRacing {
 // Racer mode's motorcycles, the part that is only sums (no engine calls: VerifyV21Bike.cs drives it offline): who is thrown
 // off and how, how the bike slides, which triangles of a model are its rider; the colours of nitro and of the markers.
 public static class RmBikes {
  public const float Down=3f,Safe=2f; // s: from the fall to being back on the road; how long after that it can't fall again
  // (which knock throws the rider: RmCar.Tip and who calls it, the one place for it)
  // Up on its back wheel because the rider wants it: the throttle and nitro alone lift the nose to .33.
  public static bool Wheelie(float pitch){return pitch>.36f;}
  // How the rider leaves: on the way the bike was going when it hit, a little up, head first over the bars.
  public static void Launch(Vector3 was,out Vector3 v,out Vector3 spin){Vector3 f=new Vector3(was.x,0f,was.z);float s=f.magnitude;f=s>.5f?f/s:Vector3.zero;Vector3 r=new Vector3(f.z,0f,-f.x);v=f*Math.Min(s*.8f,20f)+Vector3.up*Mathf.Clamp(1.6f+.06f*s,1.6f,4.2f);spin=r*Mathf.Clamp(.16f*s,.6f,4f);}

  // How far it leans as it is drawn (radians, + to the right): Bank, held within what a rider could do.
  public static float Lean(float bank){return RmMath.Ok(bank)?Mathf.Clamp(bank,-1f,1f):0f;}
  // Does RmCar.Rot lean with Bank by itself? (Then the drawing doesn't do it a second time.)
  public static readonly bool InRot=Rots();
  static bool Rots(){RmCar c=new RmCar(RmSpec.For(CarType.Bike,new Vector3(.8f,1.5f,2.2f)),Vector3.zero,0f){Bank=.4f};Vector3 u=c.Rot*Vector3.up;return Math.Abs(u.x)>.05f;}
  public static Quaternion Turned(Quaternion rot,float bank){float a=InRot?0f:Lean(bank);return a==0f?rot:rot*RmMath.Axis(Vector3.forward,-a);}
  // What the game's traffic should lean by: how fast it goes and turns.
  public static float Bend(float speed,float turn){return RmMath.Ok(speed)&&RmMath.Ok(turn)?Mathf.Clamp(Mathf.Atan(speed*turn/RmMath.G),-.65f,.65f):0f;}

  // The body on its springs, as Vehicle.RenderInstance takes it (x lean, z dip in radians, y up in metres): never so that a
  // corner of the floor goes further down than Low, which on a climb put it through the road.
  public const float Low=.12f;
  // v22 a car that stands lower than it came (or higher): the less it goes down on its springs, so that its floor is never nearer to the road than any other's.
  public static Vector3 Sway(float lean,float dip,float heave,Vector3 size,float low){if(low==0f)return Sway(lean,dip,heave,size);lean=Mathf.Clamp(lean,-.16f,.16f);dip=Mathf.Clamp(dip,-.13f,.13f);float most=Low-low,d=Math.Abs(dip)*size.z*.5f,drop=d+Math.Abs(lean)*size.x*.5f,y=Math.Max(heave,-most)+.35f*d;return new Vector3(-lean,Math.Max(y,drop-most)-low,-dip);}
  public static Vector3 Sway(float lean,float dip,float heave,Vector3 size){lean=Mathf.Clamp(lean,-.16f,.16f);dip=Mathf.Clamp(dip,-.13f,.13f);float d=Math.Abs(dip)*size.z*.5f,drop=d+Math.Abs(lean)*size.x*.5f,y=Math.Max(heave,-Low)+.35f*d;return new Vector3(-lean,Math.Max(y,drop-Low),-dip);}

  // ---- a bike sliding on its side ----
  // Its speed after dt on the ground: rubber, metal and road, a bit more than half its weight.
  public static Vector3 Slide(Vector3 v,float grip,float dt){v.y=0f;float s=v.magnitude,by=RmMath.G*.62f*Mathf.Clamp(grip,.4f,1f)*dt;return s<=by?Vector3.zero:v*((s-by)/s);}
  // Did the steps in between (they brake it as a car, and stop it at walls) meet something? before: what it had, after: what is left.
  public static bool Met(Vector3 before,Vector3 after,float dt){before.y=after.y=0f;return (before-after).magnitude>40f*dt+1.5f;}
  // Lying down: 0 upright - 1 flat, t seconds after the fall. How far up it goes with that, so that it lies on the road and not in it.
  public static float Flat(float t){return Mathf.SmoothStep(0f,1f,Mathf.Clamp01(t/.38f));}
  public const float Lying=1.42f; // rad
  public static float Lift(float flat,float half){return Mathf.Sin(flat*Lying)*half*.72f;}

  // ---- the rider in a model ----
  // Many bikes have their rider in the same mesh. Corners in the same place are one; what hangs together is one piece; a piece
  // that reaches higher than any motorcycle does is the rider or their helmet. True: this triangle is the rider's. Null: nobody
  // to be found, or not cleanly (then the bike is left whole). seat: about where their hips are.
  public const float Tall=1.55f;
  public static bool[] Rider(Vector3[] v,int[] t,out Vector3 seat){seat=new Vector3(0f,.85f,-.3f);int n=t.Length/3;if(n==0||v.Length==0)return null;
   Dictionary<long,int> at=new Dictionary<long,int>(v.Length);int[] one=new int[v.Length];int k=0;for(int i=0;i<v.Length;i++){long key=((long)Mathf.RoundToInt(v[i].x*1000f)&0xFFFFF)<<40|((long)Mathf.RoundToInt(v[i].y*1000f)&0xFFFFF)<<20|(long)Mathf.RoundToInt(v[i].z*1000f)&0xFFFFF;int id;if(!at.TryGetValue(key,out id))at[key]=id=k++;one[i]=id;}
   int[] up=new int[k];for(int i=0;i<k;i++)up[i]=i;for(int i=0;i<n*3;i+=3){Join(up,one[t[i]],one[t[i+1]]);Join(up,one[t[i]],one[t[i+2]]);}
   float[] lo=new float[k],hi=new float[k],back=new float[k];int[] many=new int[k];for(int i=0;i<k;i++){lo[i]=back[i]=1e9f;hi[i]=-1e9f;}
   for(int i=0;i<n*3;i++){int r=Root(up,one[t[i]]);Vector3 p=v[t[i]];if(p.y<lo[r])lo[r]=p.y;if(p.y>hi[r])hi[r]=p.y;if(p.z<back[r])back[r]=p.z;if(i%3==0)many[r]++;}
   int took=0,body=-1;for(int r=0;r<k;r++){if(many[r]==0||hi[r]<=Tall)continue;if(lo[r]<.12f)return null; /* (one piece with the wheels) */took+=many[r];if(hi[r]-lo[r]>.55f&&(body<0||many[r]>many[body]))body=r;}
   if(body<0||took<30||took>n*.7f)return null; /* (an aerial or a screen, not a person; or all of the bike) */
   seat=new Vector3(0f,Mathf.Clamp(lo[body]+.52f,.7f,.95f),Mathf.Clamp(back[body]+.16f,-.6f,.1f));bool[] his=new bool[n];for(int i=0;i<n;i++)his[i]=hi[Root(up,one[t[i*3]])]>Tall;return his;}
  // A model's parts without the rider's triangles (null: they can't be told apart).
  public static int[][] Bare(Vector3[] v,int[][] parts,out Vector3 seat){int n=0;foreach(int[] p in parts)n+=p.Length;int[] all=new int[n];n=0;foreach(int[] p in parts){Array.Copy(p,0,all,n,p.Length);n+=p.Length;}bool[] his=Rider(v,all,out seat);if(his==null)return null;int[][] o=new int[parts.Length][];n=0;for(int i=0;i<parts.Length;i++){o[i]=Left(parts[i],his,n);n+=parts[i].Length/3;}return o;}
  static int Root(int[] up,int i){while(up[i]!=i){up[i]=up[up[i]];i=up[i];}return i;}
  static void Join(int[] up,int a,int b){a=Root(up,a);b=Root(up,b);if(a!=b)up[b]=a;}
  // The triangles that aren't the rider's.
  public static int[] Left(int[] t,bool[] his,int from){int n=0;for(int i=0;i<t.Length/3;i++)if(!his[from+i])n++;int[] o=new int[n*3];n=0;for(int i=0;i<t.Length/3;i++)if(!his[from+i]){o[n++]=t[i*3];o[n++]=t[i*3+1];o[n++]=t[i*3+2];}return o;}

  // ---- nitro ----
  // The ready colours (the first is the one everybody starts with).
  public static readonly string[] FireNames={"Blue","Ice","Green","Lime","Gold","Orange","Red","Pink","Purple"};
  static readonly float[] fire={.59f,.51f,.36f,.25f,.13f,.065f,0f,.9f,.77f};
  public static float FireHue(int i){return fire[Mathf.Clamp(i,0,fire.Length-1)];}
  // Which ready colour a build has, or the nearest to it.
  public static int FireOf(RmBuild b){if(b==null||b.Flame!=1)return 0;int best=0;float d=9f;for(int i=0;i<fire.Length;i++){float e=Math.Abs(b.FlameHue-fire[i]);e=Math.Min(e,1f-e);if(e<d-1e-4f){d=e;best=i;}}return best;}
  public static void SetFire(RmBuild b,int i){i=Mathf.Clamp(i,0,fire.Length-1);b.Flame=i==0?0:1;if(i>0)b.FlameHue=fire[i];}
  // The hue somebody's nitro burns in: the build's own; the player's else is blue, a rival's goes with the paint, a colourless one gets one of its own.
  public static float Hue(RmBuild b,Color paint,int slot,bool player){if(b!=null&&b.Flame==1)return b.FlameHue;if(player)return fire[0];float h,s,v;Color.RGBToHSV(paint,out h,out s,out v);if(s>.35f&&v>.15f)return h;if(b!=null&&b.Glow==1)return b.GlowHue;return slot*.618034f%1f;}
  public static Color Fire(float hue){return Color.HSVToRGB(Mathf.Repeat(hue,1f),.96f,1f);}

  // ---- the markers over the racers ----
  public enum Mark {None,Own,Leader,Mate,Police}
  public static Mark Marks(bool cop,bool chasing,bool racing,bool outOf,bool done,bool mate,int place){if(!racing)return Mark.None;if(cop)return chasing?Mark.Police:Mark.None;if(outOf||done)return Mark.None;return mate?Mark.Mate:place==1?Mark.Leader:Mark.Own;}
  // Bright enough to be seen over a black car, never white.
  public static Color Bright(Color c){float h,s,v;Color.RGBToHSV(c,out h,out s,out v);c=Color.HSVToRGB(h,Mathf.Min(s,.88f),Mathf.Max(v,.92f));c.a=1f;return c;}
  // Half its width (m) at this distance: it shrinks more slowly than the car it is over.
  public static float Size(float far){return Mathf.Clamp(.17f+.0062f*far,.17f,2f);}
  public static float Shown(float far){return far<3.5f?0f:Mathf.Clamp01((650f-far)/200f)*Mathf.Clamp01((far-3.5f)/2f);}
  public static float Bob(float t,int slot,float size){return Mathf.Sin(t*3.1f+slot*1.7f)*(.07f+size*.12f);}
 }
}
