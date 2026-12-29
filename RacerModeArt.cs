using System;
using System.Collections.Generic;
using UnityEngine;
namespace CitiesStreetRacing {
 // Racer mode's screen, the parts that are only numbers (v20): sizes and places, when the wrong way is the wrong way, how
 // a held key repeats, the streets back to a checkpoint - and its pictures, made in code. No engine calls but in RmArt.Tick
 // and Free: VerifyScreen.cs drives the rest offline.
 public static class RmHudMath {
  // sized by the height, but never wider than the screen allows (4:3, 1280 x 720)
  public static float Scale(float w,float h){float s=Math.Min(h/1080f,w/1600f);return s>.45f?Math.Min(s,4f):.45f;}
  // the instruments stay within 21:9 in the middle of a wider screen
  public static Rect Safe(float w,float h){float m=Math.Min(w,h*21f/9f);return new Rect((w-m)*.5f,0f,m,h);}
  public static float Needle(float rpm){return rpm>0f?-135f+270f*Mathf.Clamp01(rpm):-135f;}
  // an arc of three quarters, in 96 steps: how many whole quarters, and how much of the next one (0: nothing of it)
  public const int Fine=32;
  public static void Arc(float f,out int whole,out int part){int n=f>0f?Math.Min(3*Fine,(int)Math.Ceiling(Math.Min(f,1f)*3f*Fine-.001f)):0;whole=n/Fine;part=n%Fine;}
  // popping in and out: how big its words are drawn
  public static float Pop(float age,float left,bool calm){float s=calm?1f:1f+.35f*Mathf.Clamp01(1f-age*6f);return s*(left<.15f?Mathf.Lerp(.92f,1f,Mathf.Clamp01(left/.15f)):1f);}
  public static int Step(int at,int by,int n){return n<=0?0:((at+by)%n+n)%n;}
  // the lamps before the start: how many are lit (3-1 to go), 4 all green, -1 none are shown
  public static int Lamps(bool count,int left,float since){return count?left>3?0:Mathf.Clamp(4-left,1,3):since>=0f&&since<1.1f?4:-1;}
  // ---- words made once: nothing new from frame to frame ----
  static readonly string[] num=new string[1000],met=new string[1000],km=new string[400];
  public static string Num(int v){v=v<0?0:v>999?999:v;return num[v]??(num[v]=v.ToString());}
  public static string Far(float metres){if(!(metres>=0f))return "";if(metres<999.5f){int m=(int)(metres+.5f);return met[m]??(met[m]=m+" m");}int k=metres>39900f?399:(int)(metres/100f+.5f);return km[k]??(km[k]=(k/10f).ToString("0.0",System.Globalization.CultureInfo.InvariantCulture)+" km");}
  public static string Money(int v){return v.ToString("#,0",System.Globalization.CultureInfo.InvariantCulture);}
 }

 // Driving away from the next checkpoint: when the way there by street has grown for 1.2 s and is 35 m more than it was
 // at its shortest. It goes again as soon as the player turns round. (left: metres by street; no number: not known)
 public struct RmWrong {float t,best,last;bool any;public bool On;
  public bool Tick(float left,float speed,float dt){if(!(dt>0f))return On;if(float.IsNaN(left)||left>1e8f){t=Math.Max(0f,t-dt*3f);any=false;}
   else{if(!any){any=true;best=last=left;}float grown=left-last;last=left;if(left<best)best=left;t=speed>8f&&grown>speed*dt*.3f&&left>best+35f?Math.Min(t+dt,2f):Math.Max(0f,t-dt*3f);}
   On=On?t>.3f:t>1.2f;return On;}
  public void Clear(){t=0f;any=false;On=false;}}
 // A held stick or key: first at once, again after .35 s, then every .11 s.
 public struct RmRepeat {int dir;float wait;
  public void Hold(int d){dir=d;wait=1e9f;} // (already held when the menu came: it counts once it was let go)
  public int Tick(int d,float dt){if(d==0){dir=0;return 0;}if(d!=dir){dir=d;wait=.35f;return d;}wait-=dt;if(wait>0f)return 0;wait+=.11f;if(wait<0f)wait=.11f;return d;}}

 // How far it is to one place, by street and the way the traffic runs, from every junction round it: the streets to take
 // (lit up on the map) and whether the player is driving away from it. (RmGraph.Spread looks the other way: out from a place.)
 public sealed class RmFar {
  RmGraph g;public int Goal=-1;float[] far=new float[0];int[] on,mark;ushort[] by;int turn;readonly List<int> known=new List<int>();float[] key=new float[256];int[] who=new int[256];int waiting;
  public void Clear(){g=null;Goal=-1;known.Clear();}
  // False: that place isn't on a street. (x, z: where they are who want to go there: worked out as far as that and `more` metres on, not through the whole city)
  public bool Set(RmGraph graph,Vector3 to,float most,float x=float.NaN,float z=float.NaN,float more=500f){known.Clear();waiting=0;g=graph;Goal=-1;if(graph==null||graph.P.Count==0)return false;int n=graph.P.Count;if(far.Length<n){far=new float[n];on=new int[n];mark=new int[n];by=new ushort[n];turn=0;}turn++;Goal=graph.Nearest(to);if(Goal<0)return false;
   mark[Goal]=turn;far[Goal]=0f;on[Goal]=-1;by[Goal]=0;Push(0f,Goal);bool there=false;
   while(waiting>0){float top=key[0];int a=Pop();if(top>far[a]+.01f)continue;known.Add(a);if(!there){Vector3 p=g.P[a];float dx=p.x-x,dz=p.z-z;if(dx*dx+dz*dz<120f*120f){there=true;most=Math.Min(most,top+more);}}if(top>most)break;List<RmGraph.Edge> l=g.Out[a];
    for(int i=0;i<l.Count;i++){RmGraph.Edge e=l[i];if(e.Shut)continue;bool against=false;List<RmGraph.Edge> r=g.Out[e.To];for(int k=0;k<r.Count;k++)if(r[k].To==a&&r[k].Seg==e.Seg){against=r[k].Against;break;} /* (we come from there to here) */
     float c=top+e.Len*(against?1.7f:1f)*(e.Half<5f?1.25f:1f);if(mark[e.To]!=turn||c<far[e.To]-.01f){mark[e.To]=turn;far[e.To]=c;on[e.To]=a;by[e.To]=e.Seg;Push(c,e.To);}}}
   return true;}
  void Push(float v,int n){if(waiting==key.Length){Array.Resize(ref key,waiting*2);Array.Resize(ref who,waiting*2);}int i=waiting++;while(i>0){int p=(i-1)/2;if(key[p]<=v)break;key[i]=key[p];who[i]=who[p];i=p;}key[i]=v;who[i]=n;}
  int Pop(){int top=who[0],n=--waiting,i=0;if(n==0)return top;float v=key[n];int w=who[n];for(;;){int s=i*2+1;if(s>=n)break;if(s+1<n&&key[s+1]<key[s])s++;if(key[s]>=v)break;key[i]=key[s];who[i]=who[s];i=s;}key[i]=v;who[i]=w;return top;}
  // From p, by the best junction within 130 m of it; no number when there is none that leads there.
  public float Left(Vector3 p,out int first){first=-1;float best=float.NaN;if(g==null||Goal<0)return best;for(int i=0;i<known.Count;i++){int n=known[i];Vector3 d=g.P[n]-p;float q=d.x*d.x+d.z*d.z;if(q>130f*130f||Math.Abs(d.y)>14f)continue;float l=far[n]+Mathf.Sqrt(q);if(!(l>=best)){best=l;first=n;}}return best;}
  // The next junction on the way from n, and the street to it; -1 there, or not known.
  public int Next(int n,out ushort street){street=0;if(g==null||n<0||n>=far.Length||mark[n]!=turn)return -1;street=by[n];return on[n];}
 }

 public enum RmPic {Dial,Arc,Needle,Edge,Arrow,Ring,Lamp,Wreck,Streaks}
 // The instruments' pictures: numbers first (Px), textures from the moment racer mode opens (a picture that
 // isn't there yet isn't drawn). All destroyed when the mode ends (RacerMode.ScreenOff).
 public static class RmArt {
  const int Kinds=9;static readonly Texture2D[] made=new Texture2D[Kinds];static readonly Color32[][] ready=new Color32[Kinds][];static readonly int[] wide=new int[Kinds],high=new int[Kinds];static readonly object gate=new object();static int turn;static bool asked;static volatile string trouble;
  public static Texture2D Get(RmPic p){return made[(int)p];}
  // The numbers take a second or so to work out, on a thread of their own (nothing in Work and Px asks Unity for anything); what is ready becomes a texture here.
  internal static void Tick(){RmNeon.Tick();if(!asked){asked=true;int mine;lock(gate)mine=++turn;new System.Threading.Thread(()=>Work(mine)){IsBackground=true,Priority=System.Threading.ThreadPriority.BelowNormal,Name="RaceLab pictures"}.Start();return;}if(trouble!=null){Debug.LogWarning("[RaceLab] Racer mode's pictures: "+trouble);trouble=null;}
   for(int k=0;k<Kinds;k++){Color32[] px;lock(gate){px=ready[k];ready[k]=null;}if(px==null)continue;bool mips=(RmPic)k==RmPic.Dial||(RmPic)k==RmPic.Ring;Texture2D t=new Texture2D(wide[k],high[k],TextureFormat.RGBA32,mips){wrapMode=TextureWrapMode.Clamp,filterMode=mips?FilterMode.Trilinear:FilterMode.Bilinear,hideFlags=HideFlags.HideAndDontSave};made[k]=t;t.SetPixels32(px);t.Apply(mips,true);return;}}
  static void Work(int mine){try{for(int k=0;k<Kinds;k++){int w,h;Color32[] px=Px((RmPic)k,out w,out h);lock(gate){if(mine!=turn)return;ready[k]=px;wide[k]=w;high[k]=h;}}}catch(Exception ex){trouble=ex.Message;}}
  internal static void Free(){RmNeon.Free();lock(gate){turn++;for(int i=0;i<Kinds;i++)ready[i]=null;}asked=false;for(int i=0;i<Kinds;i++){if(made[i]!=null)UnityEngine.Object.Destroy(made[i]);made[i]=null;}}
  static byte B(float v){return (byte)(Mathf.Clamp01(v)*255f+.5f);}static Color32 White(float a){return new Color32(255,255,255,B(a));}
  static float Ang(float x,float y){return Mathf.Atan2(x,y)*Mathf.Rad2Deg;} // 0 up, clockwise
  public static Color32[] Px(RmPic p,out int w,out int h){Color32[] o;switch(p){
   case RmPic.Dial:{w=h=512;o=new Color32[w*h];for(int y=0;y<h;y++)for(int x=0;x<w;x++)o[y*w+x]=Dial(x+.5f-256f,y+.5f-256f);return o;}
   // a quarter of a ring filling up in 32 steps, 8 across, 4 up, 128 px each; the ring's middle is the cell's corner
   case RmPic.Arc:{const int n=128;w=8*n;h=4*n;o=new Color32[w*h];for(int j=0;j<n;j++)for(int i=0;i<n;i++){float u=i+.5f,v=j+.5f,r=Mathf.Sqrt(u*u+v*v),band=Mathf.Clamp01(r-110f)*Mathf.Clamp01(124f-r);if(band<=0f)continue;float a=Ang(u,v)/90f*RmHudMath.Fine;
     for(int k=0;k<RmHudMath.Fine;k++)o[((k>>3)*n+j)*w+(k&7)*n+i]=White(band*Mathf.Clamp01((k+1-a)*r*.049f+(k==RmHudMath.Fine-1?1f:.5f)));}return o;}
   case RmPic.Needle:{w=16;h=128;o=new Color32[w*h];for(int y=0;y<h;y++)for(int x=0;x<w;x++)o[y*w+x]=White(Mathf.Lerp(5.4f,1.8f,y/(float)h)-Math.Abs(x+.5f-8f)+.5f);return o;}
   // the edge of the screen, soft
   case RmPic.Edge:{w=h=128;o=new Color32[w*h];for(int y=0;y<h;y++)for(int x=0;x<w;x++){float u=(x+.5f)/64f-1f,v=(y+.5f)/64f-1f,d=Mathf.Sqrt(Mathf.Sqrt(u*u*u*u+v*v*v*v)),a=Mathf.Clamp01((d-.74f)/.36f);o[y*w+x]=White(a*a);}return o;}
   case RmPic.Arrow:{w=h=96;o=new Color32[w*h];float[] q={0f,.93f,.74f,-.8f,0f,-.42f,-.74f,-.8f};for(int y=0;y<h;y++)for(int x=0;x<w;x++){int c=0;for(int k=0;k<16;k++)if(In(q,(x+(k%4+.5f)/4f)/48f-1f,(y+(k/4+.5f)/4f)/48f-1f))c++;o[y*w+x]=White(c/16f);}return o;}
   // the map's frame: a dark rim with a light line in it
   case RmPic.Ring:{w=h=256;o=new Color32[w*h];for(int y=0;y<h;y++)for(int x=0;x<w;x++){float u=x+.5f-128f,v=y+.5f-128f,r=Mathf.Sqrt(u*u+v*v),rim=Mathf.Clamp01(r-116f)*Mathf.Clamp01(127f-r),line=Mathf.Clamp01(1.9f-Math.Abs(r-121.5f)),shade=r<117f?.4f*Mathf.Clamp01((r-96f)/21f)*Mathf.Clamp01((r-96f)/21f):0f;byte c=B(Mathf.Lerp(.06f,.72f,line));o[y*w+x]=new Color32(c,(byte)Math.Min(255,c+3),(byte)Math.Min(255,c+9),B(Math.Max(rim*.92f,shade)));}return o;}
   // a round lamp and its glow
   case RmPic.Lamp:{w=h=64;o=new Color32[w*h];for(int y=0;y<h;y++)for(int x=0;x<w;x++){float u=(x+.5f)/32f-1f,v=(y+.5f)/32f-1f,r=Mathf.Sqrt(u*u+v*v),g=Mathf.Clamp01(1f-r);o[y*w+x]=White(Math.Max(Mathf.Clamp01((.56f-r)*18f),g*g*.9f));}return o;}
   // the car from above, for the damage: body, windows cut out
   case RmPic.Wreck:{w=64;h=128;o=new Color32[w*h];for(int y=0;y<h;y++)for(int x=0;x<w;x++){float u=x+.5f,v=y+.5f,body=Mathf.Clamp01(.5f-UiArt.Box(u-8f,v-5f,48f,118f,15f)),front=Mathf.Clamp01(.5f-UiArt.Box(u-15f,v-76f,34f,15f,5f)),back=Mathf.Clamp01(.5f-UiArt.Box(u-16f,v-22f,32f,11f,4f)),wheels=0f;for(int k=0;k<4;k++)wheels=Math.Max(wheels,Mathf.Clamp01(.5f-UiArt.Box(u-(k%2==0?3f:53f),v-(k<2?18f:84f),8f,22f,3f)));o[y*w+x]=White(Math.Max(body*(1f-.75f*Math.Max(front,back)),wheels));}return o;}
   // lines rushing past from the middle, for speed
   default:{w=h=512;o=new Color32[w*h];const int n=150;float[] at=new float[n],wide=new float[n],from=new float[n],lit=new float[n];System.Random r=new System.Random(20);for(int i=0;i<n;i++){at[i]=(i+(float)r.NextDouble()*.8f)/n*360f;wide[i]=.16f+.4f*(float)r.NextDouble();from[i]=.62f+.42f*(float)r.NextDouble();lit[i]=.35f+.65f*(float)r.NextDouble();}
     for(int y=0;y<h;y++)for(int x=0;x<w;x++){float u=(x+.5f)/256f-1f,v=(y+.5f)/256f-1f,q=Mathf.Sqrt(u*u+v*v);if(q<.6f)continue;float a=Ang(u,v)+180f;int k=(int)(a/360f*n);float s=0f;for(int d=-1;d<=1;d++){int m=((k+d)%n+n)%n;float off=Math.Abs(Mathf.Repeat(a-at[m]+180f,360f)-180f);s=Math.Max(s,Mathf.Clamp01((wide[m]-off)*3.4f)*lit[m]*Mathf.Clamp01((q-from[m])*3f));}o[y*w+x]=White(s);}return o;}}}
  static bool In(float[] v,float x,float y){bool i=false;int n=v.Length/2;for(int a=0,b=n-1;a<n;b=a++)if(v[a*2+1]>y!=v[b*2+1]>y&&x<(v[b*2]-v[a*2])*(y-v[a*2+1])/(v[b*2+1]-v[a*2+1])+v[a*2])i=!i;return i;}
  // The rev counter's face: dark glass, a rim, marks from -135 to 135 degrees, red from 88% on.
  static Color32 Dial(float x,float y){float r=Mathf.Sqrt(x*x+y*y),face=Mathf.Clamp01(252f-r);if(face<=0f)return new Color32(0,0,0,0);float a=Ang(x,y);
   Color c=Color.Lerp(new Color(.075f,.09f,.12f,1f),new Color(.022f,.027f,.038f,1f),Mathf.Clamp01(r/215f)*Mathf.Clamp01(.65f-y/700f));c.a=.86f;
   float rim=Mathf.Clamp01(2.4f-Math.Abs(r-248.5f));c=Color.Lerp(c,new Color(.62f,.68f,.78f,.95f),rim*(.45f+.4f*Mathf.Clamp01(y/250f)));
   if(a>=-136.5f&&a<=136.5f){float f=(a+135f)/270f;const float step=270f/40f;float near=Math.Abs(Mathf.Repeat(a+135f+step*.5f,step)-step*.5f)*Mathf.Deg2Rad*r;bool big=Mathf.RoundToInt((a+135f)/step)%5==0,red=f>=.873f;
    float mark=Mathf.Clamp01((big?2.6f:1.2f)-near+.5f)*Mathf.Clamp01(238f-r)*Mathf.Clamp01(r-(big?208f:223f));c=Color.Lerp(c,red?new Color(1f,.3f,.24f,1f):new Color(.9f,.93f,.98f,1f),mark*(big?1f:.75f));
    if(red&&f<=1f)c=Color.Lerp(c,new Color(1f,.2f,.15f,1f),Mathf.Clamp01(r-239.5f)*Mathf.Clamp01(245f-r)*.95f);}
   c.a*=face;return new Color32(B(c.r),B(c.g),B(c.b),B(c.a));}
 }
}
