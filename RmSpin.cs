using System;
using System.Collections.Generic;
using UnityEngine;
namespace CitiesStreetRacing {
 // v34 (user: "Also make sure to add spinning rims customization"): blades on a bearing of their own in front of the rim. They are dragged
 // along as the car pulls away and go on turning after it has stopped. What there is, what it costs, how it turns: no engine calls.
 public static class RmSpin {
  public const int Most=12;
  public static readonly string[] Names={"None","Three blades","Four blades","Five blades","Daggers","Propeller","Swirl","Saw blade","Throwing star","Iron cross","Ringed trio","Cyclone","Crown"};
  static readonly int[] cost={0,650,700,780,900,600,950,1200,880,820,1050,1300,1400};
  public static int Price(int n){return n<1||n>Most?0:cost[n];}
  // blades; half their width at the hub and at the tip (of a wheel 1 high); how far the tip lags (degrees); a ring round them
  public struct Form {public int N;public float Root,Tip,Lag;public bool Ring;}
  static readonly Form[] forms={new Form{N=3},F(3,.07f,.17f,0f,false),F(4,.06f,.13f,0f,false),F(5,.05f,.11f,0f,false),F(6,.1f,.015f,0f,false),F(2,.09f,.2f,14f,false),F(5,.06f,.1f,50f,false),F(12,.065f,.02f,26f,true),F(4,.2f,.012f,0f,false),F(4,.075f,.075f,0f,true),F(3,.06f,.07f,0f,true),F(8,.045f,.06f,72f,false),F(6,.045f,.12f,-20f,true)};
  static Form F(int n,float root,float tip,float lag,bool ring){return new Form{N=n,Root=root,Tip=tip,Lag=lag,Ring=ring};}
  public static Form Of(int n){return forms[Mathf.Clamp(n,1,Most)];}
  // One moment on (dt s). at: how far round it is (radians), speed: radians a second, wheel: how fast the wheel under it turns. shop: nobody drives, it is shown off.
  public static void Step(ref float at,ref float speed,float wheel,float dt,bool shop){if(!(dt>0f)||float.IsNaN(wheel)||float.IsInfinity(wheel))return;dt=Math.Min(dt,.1f);if(float.IsNaN(speed)||float.IsNaN(at))at=speed=0f;float to=shop?2.6f:Mathf.Clamp(wheel,-90f,90f);bool faster=Math.Abs(to)>Math.Abs(speed)||to*speed<0f;float slow=shop?.8f:faster?.6f:5.5f;speed+=(to-speed)*(1f-(float)Math.Exp(-dt/slow));if(!shop&&Math.Abs(to)<.4f&&Math.Abs(speed)<1.2f)speed=Mathf.MoveTowards(speed,to,.45f*dt); /* (the bearing takes the last of it) */
   at+=speed*dt;at-=(float)Math.Floor(at/(2f*Mathf.PI))*2f*Mathf.PI;}
 }
 public static partial class RacerKits {
  static readonly Mesh[] spins=new Mesh[RmSpin.Most+1];
  // The blades (0) and the cap in their middle (1), on the x axis like a wheel of radius 1.
  internal static MeshMaker SpinShape(int n){RmSpin.Form f=RmSpin.Of(n);MeshMaker k=new MeshMaker(2);const float x=.56f,far=.585f;for(int i=0;i<f.N;i++){Vector3[] p=new Vector3[7];float[] s=new float[7];for(int j=0;j<7;j++){float t=j/6f,r=Mathf.Lerp(.09f,far,t),a=(i*360f/f.N-f.Lag*t*t)*Mathf.Deg2Rad;p[j]=new Vector3(x+.05f*(1f-t),Mathf.Cos(a)*r,Mathf.Sin(a)*r);s[j]=Mathf.Lerp(f.Root,f.Tip,t)/.1f;}k.Loft(0,Rounded(new Vector2(.1f,.03f),.02f,3),p,Vector3.right,true,Vector3.zero,Quaternion.identity,s);}
   k.Within(.6f);if(f.Ring)k.Lathe(0,new[]{new Vector2(.555f,x-.03f),new Vector2(.555f,x+.03f),new Vector2(.6f,x+.03f),new Vector2(.6f,x-.03f),new Vector2(.555f,x-.03f)},Vector3.right,48,false);
   k.Lathe(1,new[]{new Vector2(0f,x+.14f),new Vector2(.07f,x+.13f),new Vector2(.115f,x+.09f),new Vector2(.13f,x-.03f)},Vector3.right,28,false);return k;}
  static Mesh SpinMesh(int n){n=Mathf.Clamp(n,1,RmSpin.Most);if(spins[n]==null)spins[n]=SpinShape(n).Make();return spins[n];}
  sealed class Spun {internal float At,Speed,Wheel=float.NaN,Used;internal int Frame=-1;}
  static readonly Dictionary<RmBuild,Spun> spun=new Dictionary<RmBuild,Spun>();static readonly List<RmBuild> spunOld=new List<RmBuild>();
  // How far round this car's blades are now; moved on once a frame, by how far the wheels have rolled since.
  static float SpinAt(RmBuild b,float wheel,float radius,bool shop){Spun s;float now=Time.realtimeSinceStartup;if(!spun.TryGetValue(b,out s)){if(spun.Count>40){spunOld.Clear();foreach(KeyValuePair<RmBuild,Spun> p in spun)if(now-p.Value.Used>4f)spunOld.Add(p.Key);foreach(RmBuild k in spunOld)spun.Remove(k);if(spun.Count>200)spun.Clear();}spun[b]=s=new Spun();}
   s.Used=now;if(s.Frame==Time.frameCount)return s.At;s.Frame=Time.frameCount;float dt=shop?Time.unscaledDeltaTime:Time.deltaTime,by=wheel-s.Wheel;s.Wheel=wheel;if(float.IsNaN(by)||Math.Abs(by)>8f)by=0f;RmSpin.Step(ref s.At,ref s.Speed,dt>1e-4f?by/dt/Math.Max(.2f,radius):0f,dt,shop);return s.At;}
 }
}
