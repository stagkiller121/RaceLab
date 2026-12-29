using System;
using System.Collections.Generic;
using UnityEngine;
namespace CitiesStreetRacing {
 // Racer mode: how the other drivers drive (v20; user: "Also improve the racers AI"). Plain maths, no engine calls.
 // What a street looks like inside its kerbs, as far as its lanes tell (RacerModeRivals.cs, Bed): Mid - half of what stands
 // in the middle of it (0 nothing); Kerb - to the first thing standing at the side (0: the road's own kerb).
 public struct RmBed {public float Mid,Kerb;public bool OneWay;}

 // The racing line of a way through the streets: a strip down the middle of the roads (a curve through every junction),
 // how far each side of it is still road, and the line of least bend inside it.
 // Start gives the strip with the lane as its line, good to drive on at once; each Work solves a small piece of the
 // line of least bend, from the start of the way on; Along does all of it at once (short ways only: it takes a while).
 public sealed class RmLine {
  public const float Step=4f,Car=1.35f; // Car: half a car and a little air, kept inside the kerb
  public Vector3[] C,R;public float[] S,Lo,Hi,O,K,KC,O2,K2,Keep,Crest,Verge,G;public RmLine CutFrom;public float CutIn,CutOut;public bool Walls; /* v29: between houses, no room for mistakes */public float[] KnotS,KnotMain;public float Length;public float[] Gate; // C middle, R right of it; Lo..Hi how far a car's middle may go; O the line; K its bend (1/m, + right); O2, K2 the same on the own side of the road; Keep: the lane; Gate: where each checkpoint is passed; Crest: how fast the road's humps let it go; Verge: how much further, over the kerb, it may go in a narrow street to get by somebody
  public int N{get{return C.Length;}}
  public int[] Nth,Key;public int Ready,Version,From;public bool Done{get{return Ready>=N;}} // Ready: points solved so far; Version goes up, and From says from where on, whenever the line has changed
  public const float Gravel=.9f; // v28: how much of its grip a car has on gravel and dirt (RmSpec.Rough: how much of the loss it feels)
  public const float Lane=.002f,P2=.02f,P1=.001f,Over=1.4f;
  public static RmLine Along(List<RmGraph.Edge> way,Func<ushort,RmRoad> road,float side,IList<Vector3> gates){RmLine l=Start(way,road,side,gates);if(l!=null)while(l.Work()){}return l;}
  // legs: how many of the way's streets lie before each checkpoint (null: looked for by distance).
  public static RmLine Start(List<RmGraph.Edge> way,Func<ushort,RmRoad> road,float side,IList<Vector3> gates,IList<int> legs=null,Func<ushort,RmBed> bed=null){
   List<Vector3> p=new List<Vector3>();List<int> of=new List<int>();List<bool> inner=new List<bool>();List<RmRoad> rs=new List<RmRoad>();List<int> nth=new List<int>();List<float> keep=new List<float>(),wide=new List<float>(),mid0=new List<float>();List<bool> back=new List<bool>(),one=new List<bool>(),open=new List<bool>();
   for(int i=0;i<way.Count;i++){RmRoad r=road(way[i].Seg);if(r==null||r.C==null||r.C.Length<2)continue;RmBed b=bed==null?default(RmBed):bed(way[i].Seg);float kerb=b.Kerb>0f?Math.Min(b.Kerb,r.Kerb):r.Kerb,md=side==0f||way[i].Against||kerb<b.Mid+3.2f?0f:b.Mid;
    rs.Add(r);nth.Add(i);back.Add(way[i].Back);wide.Add(kerb);mid0.Add(md);one.Add(b.OneWay);open.Add(md==0f&&kerb>=r.Kerb&&r.Half>r.Kerb+1.2f&&r.WallTop<=0f);keep.Add(way[i].Against?0f:b.OneWay?0f:Math.Max(md>0f?md+1.6f:0f,Math.Min(kerb*.42f,4f))*side);}
   if(rs.Count==0)return null;
   Vector3 d0,d1;for(int i=0;i<rs.Count;i++){RmRoad r=rs[i];float len=r.Length,a=0f,b=len;
    // each end gives up a stretch to the curve through its junction, longer the wider the other road and the sharper the turn
    if(i>0)a=Leg(rs[i-1],back[i-1],r,back[i],len);if(i+1<rs.Count)b=len-Leg(rs[i+1],back[i+1],r,back[i],len,true);if(b<a)a=b=(a+b)*.5f;
    if(i>0){Vector3 from=p[p.Count-1],to=On(r,back[i],a,out d1),node=On(r,back[i],0f,out d0);int n=Math.Max(2,Mathf.CeilToInt(((node-from).magnitude+(to-node).magnitude)/2f));for(int k=1;k<n;k++){float t=k/(float)n,u=1f-t;p.Add(from*(u*u)+node*(2f*u*t)+to*(t*t));of.Add(t<.5f?i-1:i);inner.Add(false);}}
    int m=Math.Max(1,Mathf.CeilToInt((b-a)/2f));for(int k=0;k<=m;k++){{float sp=Mathf.Lerp(a,b,k/(float)m);p.Add(On(r,back[i],sp,out d0));of.Add(i);inner.Add(sp>a+(i>0?rs[i-1].Kerb:0f)&&sp<b-(i+1<rs.Count?rs[i+1].Kerb:0f));}}}
   // evenly spaced
   List<Vector3> e=new List<Vector3>{p[0]};List<int> eo=new List<int>{of[0]};List<bool> mid=new List<bool>{true};float left=Step;for(int i=0;i+1<p.Count;i++){float l=(p[i+1]-p[i]).magnitude,at=0f;while(l-at>=left){at+=left;left=Step;e.Add(Vector3.Lerp(p[i],p[i+1],at/l));eo.Add(of[i]);mid.Add(inner[i]);}left-=l-at;}
   int c=e.Count;if(c<6)return null;RmLine o=new RmLine{C=e.ToArray(),R=new Vector3[c],S=new float[c],Lo=new float[c],Hi=new float[c],K=new float[c],KC=new float[c],K2=new float[c],Keep=new float[c],Crest=new float[c],Verge=new float[c]};
   o.Nth=new int[c];o.Key=new int[c];for(int i=0,at=0;i<c;i++){int w=o.Nth[i]=nth[eo[i]];if(i>0&&o.Nth[i-1]!=w)at=i;o.Key[i]=(way[w].Seg<<8)|(Math.Min(126,(int)((i-at)*Step/32f))<<1)|(way[w].Back?1:0);} /* (what a driver remembers it by) */Vector3 lastR=Vector3.right;for(int i=0;i<c;i++){Vector3 d=o.C[Math.Min(c-1,i+1)]-o.C[Math.Max(0,i-1)];float dm=Mathf.Sqrt(d.x*d.x+d.z*d.z);if(dm>.01f)lastR=new Vector3(d.z/dm,0f,-d.x/dm);o.R[i]=lastR;if(i>0)o.S[i]=o.S[i-1]+(o.C[i]-o.C[i-1]).magnitude;}
   o.Length=o.S[c-1];
   float[] near=new float[96];for(int i=0;i<c;i++){int w=eo[i];float bend=Bent(o.C[Math.Max(0,i-1)],o.C[i],o.C[Math.Min(c-1,i+1)]),tight=Math.Abs(bend)>.01f?.75f/Math.Abs(bend):99f;
    float plain=Math.Max(.3f,wide[w]-Car);bool simple=mid[i];int q=simple?0:Close(rs,wide,w,o.C[i],ref near);float hi=simple?plain:Room(near,q,o.C[i],o.R[i]),lo=simple?plain:Room(near,q,o.C[i],-o.R[i]);if(bend>0f)hi=Math.Min(hi,tight);else lo=Math.Min(lo,tight); /* (never past the middle of its own turning circle) */
    if(simple&&mid0[w]>0f){if(side>0f)lo=-Math.Min(mid0[w]+1.15f,hi-.4f);else hi=-Math.Min(mid0[w]+1.15f,lo-.4f);} /* (something stands in the middle: this side of it) */
    o.Hi[i]=hi;o.Lo[i]=-lo;o.Keep[i]=keep[w];}
   for(int i=1;i<c;i++){o.Hi[i]=Math.Min(o.Hi[i],o.Hi[i-1]+Step*.6f);o.Lo[i]=Math.Max(o.Lo[i],o.Lo[i-1]-Step*.6f);}
   for(int i=c-2;i>=0;i--){o.Hi[i]=Math.Min(o.Hi[i],o.Hi[i+1]+Step*.6f);o.Lo[i]=Math.Max(o.Lo[i],o.Lo[i+1]-Step*.6f);}
   {bool any=false;for(int i=0;i<rs.Count&&!any;i++)any=rs[i].Loose;if(any){o.G=new float[c];for(int i=0;i<c;i++)o.G[i]=rs[eo[i]].Loose?Gravel+.03f:1f;}} /* (v28: slower on the loose; most who race there feel less than all of it) */
   o.Gates(gates,legs,nth,eo);for(int i=0;i<c;i++)o.Verge[i]=open[eo[i]]&&o.Hi[i]-o.Lo[i]<8.4f?.7f:0f; /* (nothing parked there, no trees, no wall) */
   for(int i=0;i<c;i++){if(o.Lo[i]>o.Hi[i])o.Lo[i]=o.Hi[i]=(o.Lo[i]+o.Hi[i])*.5f;o.Keep[i]=Mathf.Clamp(o.Keep[i],o.Lo[i],o.Hi[i]);if(i>0)o.Keep[i]=Mathf.Clamp(Mathf.MoveTowards(o.Keep[i-1],o.Keep[i],Step*.12f),o.Lo[i],o.Hi[i]);}
   // a second line that stays on the own side of the road, for when something is coming
   o.l2=new float[c];o.h2=new float[c];for(int i=0;i<c;i++){bool any=side==0f||one[eo[i]];o.l2[i]=!any&&side>0f?Math.Max(o.Lo[i],Math.Min(o.Hi[i],.55f)):o.Lo[i];o.h2[i]=!any&&side<0f?Math.Min(o.Hi[i],Math.Max(o.Lo[i],-.55f)):o.Hi[i];}
   o.O=(float[])o.Keep.Clone();o.O2=(float[])o.Keep.Clone();o.Bends(o.O,o.K,0,c-1);Array.Copy(o.K,o.K2,c);o.Bends(null,o.KC,0,c-1);
   // over a hump the wheels leave the road: no faster than a short hop when there is a bend to be taken behind it
   for(int i=0;i<c;i++){o.Crest[i]=999f;if(i<2||i>c-3)continue;if(o.Folds(i)){o.Crest[i]=4.5f;continue;} /* (back the way it came, at the end of a blind alley: no bend that K could show) */float up=(2f*o.C[i].y-o.C[i-2].y-o.C[i+2].y)/(4f*Step*Step);if(up<.004f)continue;bool bend=false;for(int k=i;k<Math.Min(c,i+15)&&!bend;k++)bend=Math.Abs(o.KC[k])>.018f;if(bend)o.Crest[i]=Mathf.Sqrt(RmMath.G*1.5f/up)*1.3f;}
   return o;}
  static float Leg(RmRoad other,bool ob,RmRoad r,bool rb,float len,bool ahead=false){Vector3 a,b;if(ahead){On(r,rb,len,out a);On(other,ob,0f,out b);}else{On(other,ob,other.Length,out a);On(r,rb,0f,out b);}float turn=1f-Mathf.Clamp(Vector3.Dot(a,b),-1f,1f);return Math.Min(len*.45f,3f+Math.Min(1f,turn)*(Math.Max(r.Kerb,other.Kerb)*.7f+2f));}
  static Vector3 On(RmRoad r,bool back,float s,out Vector3 d){if(back)s=r.Length-s;int j=0;while(j<r.C.Length-2&&r.At[j+1]<s)j++;float t=Mathf.Clamp01((s-r.At[j])/Math.Max(.01f,r.At[j+1]-r.At[j]));d=r.C[j+1]-r.C[j];d.y=0f;d.Normalize();if(back)d=-d;return Vector3.Lerp(r.C[j],r.C[j+1],t)-Vector3.up*r.Sink;}
  // How far from p towards `way` is still carriageway of this street or the ones before and after it (their pieces within reach of p: Close).
  static float Room(float[] g,int n,Vector3 p,Vector3 way){float o=0f;for(;o<14f;o+=.5f){float x=p.x+way.x*(o+.5f),z=p.z+way.z*(o+.5f);bool on=false;for(int k=0;k<n&&!on;k+=6){float ax=g[k],az=g[k+1],dx=g[k+2],dz=g[k+3],s=Mathf.Clamp01(((x-ax)*dx+(z-az)*dz)*g[k+4]),ex=x-ax-dx*s,ez=z-az-dz*s;on=ex*ex+ez*ez<=g[k+5];}if(!on)break;}return o;}
  static int Close(List<RmRoad> rs,List<float> wide,int w,Vector3 p,ref float[] g){int n=0;for(int q=Math.Max(0,w-1);q<=Math.Min(rs.Count-1,w+1);q++){float far=wide[q]-Car,reach=far+14.5f;if(far<=0f)continue;Vector3[] c=rs[q].C;for(int i=0;i+1<c.Length;i++){float ax=c[i].x,az=c[i].z,dx=c[i+1].x-ax,dz=c[i+1].z-az,l2=dx*dx+dz*dz;if(l2<1e-6f)continue;float s=Mathf.Clamp01(((p.x-ax)*dx+(p.z-az)*dz)/l2),ex=p.x-ax-dx*s,ez=p.z-az-dz*s;if(ex*ex+ez*ez>reach*reach)continue;
     if(n+6>g.Length)Array.Resize(ref g,g.Length*2);g[n]=ax;g[n+1]=az;g[n+2]=dx;g[n+3]=dz;g[n+4]=1f/l2;g[n+5]=far*far;n+=6;}}return n;}
  static float Bent(Vector3 a,Vector3 b,Vector3 c){return Bent(a.x,a.z,b.x,b.z,c.x,c.z);} // 1/radius of the circle through three points, + turning right
  static float Bent(float ax,float az,float bx,float bz,float cx,float cz){float ux=bx-ax,uz=bz-az,vx=cx-bx,vz=cz-bz,l=(ux*ux+uz*uz)*(vx*vx+vz*vz);if(l<1e-5f)return 0f;float wx=cx-ax,wz=cz-az;return 2f*(uz*vx-ux*vz)/(Mathf.Sqrt(l*(wx*wx+wz*wz))+1e-4f);}
  // Where on the way each checkpoint is passed; the line goes by it well inside its ring (RmRace.Radius 17 m), however wide the road.
  void Gates(IList<Vector3> g,IList<int> legs,List<int> nth,List<int> eo){if(g==null)return;Gate=new float[g.Count];int from=0;for(int q=0;q<g.Count;q++){int best=from;float bd=1e18f;
    if(legs!=null){best=N-1;for(int i=from;i<N;i++)if(nth[eo[i]]>=legs[q]){best=i;break;}bd=Flat(best,g[q]);int first=Math.Max(from,best-8);while(first>from&&nth[eo[first-1]]>=legs[q]-1)first--; /* (a checkpoint may lie half way along the last street before it) */for(int i=first;i<=Math.Min(N-1,best+8);i++){float d=Flat(i,g[q]);if(d<bd){bd=d;best=i;}}}
    else for(int i=from;i<N;i++){float d=Flat(i,g[q]);if(d<bd){bd=d;best=i;}else if(bd<200f&&d>bd+3600f)break;}
    Gate[q]=S[best];from=best;if(bd>400f)continue; /* (a checkpoint beside the way: driven past, not through) */
    for(int i=Math.Max(0,best-1);i<=Math.Min(N-1,best+1);i++){Vector3 off=C[i]-g[q];float along=off.x*R[i].x+off.z*R[i].z,hi=11f-along,lo=-11f-along;if(hi>Lo[i])Hi[i]=Math.Min(Hi[i],hi);if(lo<Hi[i])Lo[i]=Math.Max(Lo[i],lo);}}}
  // v32: no further to either side than this (there are barriers); before it is solved.
  public void Within(float[] most){int c=N;for(int i=0;i<c;i++){float m=most[i];Hi[i]=Math.Min(Hi[i],m);Lo[i]=Math.Max(Lo[i],-m);if(Lo[i]>Hi[i])Lo[i]=Hi[i]=(Lo[i]+Hi[i])*.5f;Verge[i]=0f;if(l2!=null){l2[i]=Mathf.Clamp(l2[i],Lo[i],Hi[i]);h2[i]=Mathf.Clamp(h2[i],l2[i],Hi[i]);}Keep[i]=Mathf.Clamp(Keep[i],Lo[i],Hi[i]);O[i]=Mathf.Clamp(O[i],Lo[i],Hi[i]);O2[i]=Mathf.Clamp(O2[i],Lo[i],Hi[i]);}Bends(O,K,0,c-1);Array.Copy(K,K2,c);}
  public bool Folds(int i){return i>0&&i<N-1&&(C[i].x-C[i-1].x)*(C[i+1].x-C[i].x)+(C[i].z-C[i-1].z)*(C[i+1].z-C[i].z)<0f;}
  float Flat(int i,Vector3 p){float x=C[i].x-p.x,z=C[i].z-p.z;return x*x+z*z;}

  // ---- solving it: a window of the way at a time, coarse to fine: the long, lazy part of the line on every 4th point, the detail on all of them ----
  const int Win=168,Commit=116,Lead=8;float[] l2,h2; // Lead: points already solved that the next window hangs on to
  float[] cx,cz,rx,rz,x,z,o,lo_,hi_,kp,w,ca,cb,caa,cbb;bool[] live;int a0,n0,which,level,done;bool open;
  // A small piece more of it (a fraction of a millisecond); false: all done.
  public bool Work(){if(Done){Free_();return false;}
   if(!open){Open();return true;}
   int g=level==0?4:level==1?2:1,passes=level==0?40:level==1?60:80;float pull=Lane*(level==0?1f:level==1?P2:P1);
   if(done<passes){Weigh(g);Relax(g,Math.Min(10,passes-done),pull);done+=10;return true;}
   // down to the next level: the points between
   if(g>1){int m=(n0-1)/g+1,first=a0>0?Lead:0;for(int q=0;q+1<m;q++)for(int k=1;k<g;k++){int i=q*g+k;if(i<first)continue;o[i]=Mathf.Clamp(Mathf.Lerp(o[q*g],o[(q+1)*g],k/(float)g),lo_[i],hi_[i]);x[i]=cx[i]+rx[i]*o[i];z[i]=cz[i]+rz[i]*o[i];}level++;done=0;return true;}
   // this window's line: from here on it is driven
   float[] to=which==0?O2:O;for(int i=0;i<n0;i++)to[a0+i]=o[i];Bends(to,which==0?K2:K,a0-2,a0+n0+1);
   if(which==0){which=1;Load();return true;}
   which=0;open=false;From=a0;bool last=a0+n0>=N;Ready=last?N:a0+Commit;Version++;if(last)Free_();return !last;}
  void Free_(){cx=cz=rx=rz=x=z=o=lo_=hi_=kp=w=ca=cb=caa=cbb=null;live=null;}
  void Open(){a0=Ready==0?0:Ready-Lead;n0=Math.Min(Win,N-a0);if(N-a0-n0<24)n0=N-a0;int n=n0;
   if(cx==null||cx.Length<n){cx=new float[n];cz=new float[n];rx=new float[n];rz=new float[n];x=new float[n];z=new float[n];o=new float[n];lo_=new float[n];hi_=new float[n];kp=new float[n];w=new float[n];ca=new float[n];cb=new float[n];caa=new float[n];cbb=new float[n];live=new bool[n];}
   for(int i=0;i<n;i++){int j=a0+i;cx[i]=C[j].x;cz[i]=C[j].z;rx[i]=R[j].x;rz[i]=R[j].z;kp[i]=Keep[j];live[i]=false;}
   for(int i=0;i<n;i++)if(Math.Abs(KC[a0+i])>.0045f)for(int k=Math.Max(0,i-14);k<=Math.Min(n-1,i+14);k++)live[k]=true;
   open=true;which=0;Load();}
  void Load(){float[] lo=which==0?l2:Lo,hi=which==0?h2:Hi,was=which==0?O2:O;for(int i=0;i<n0;i++){int j=a0+i;lo_[i]=lo[j];hi_[i]=hi[j];o[i]=a0>0&&i<Lead?was[j]:kp[i];x[i]=cx[i]+rx[i]*o[i];z[i]=cz[i]+rz[i]*o[i];w[i]=1f;}level=0;done=0;}
  // (the sharpest part of a bend counts for more than the long way into it: the line opens up its apex, which is where the time is)
  void Weigh(int g){int m=(n0-1)/g+1;float f=1f/(16f*g*g);if(done>0)for(int q=1;q<m-1;q++){int i=q*g,a=i-g,b=i+g;float ux=x[a]-2f*x[i]+x[b],uz=z[a]-2f*z[i]+z[b];w[i]=Mathf.Sqrt(Mathf.Sqrt(ux*ux+uz*uz)*f+.004f);}
   for(int q=1;q<m-1;q++){int i=q*g;if(q<2||q>m-3){ca[i]=cb[i]=.5f;caa[i]=cbb[i]=0f;continue;}float wa=w[i-g],wi=w[i],wb=w[i+g],den=1f/(wa+4f*wi+wb);ca[i]=2f*(wa+wi)*den;cb[i]=2f*(wb+wi)*den;caa[i]=wa*den;cbb[i]=wb*den;}}
  void Relax(int g,int passes,float pull){int m=(n0-1)/g+1,from=a0>0?Math.Max(1,Lead/g):1;float under=1f/(1f+pull);if(m<6)return;float[] x=this.x,z=this.z,o=this.o;
   for(int k=0;k<passes;k++)for(int q=from;q<m-1;q++){int i=q*g;if(g==1&&!live[i])continue;int a=i-g,b=i+g,aa=a-g,bb=b+g;if(aa<0)aa=a;if(bb>=n0)bb=b;float A=ca[i],B=cb[i],AA=caa[i],BB=cbb[i],
      t=((A*x[a]+B*x[b]-AA*x[aa]-BB*x[bb]-cx[i])*rx[i]+(A*z[a]+B*z[b]-AA*z[aa]-BB*z[bb]-cz[i])*rz[i]+kp[i]*pull)*under,was=o[i],v=was+Over*(t-was);if(v<lo_[i])v=lo_[i];else if(v>hi_[i])v=hi_[i];o[i]=v;x[i]=cx[i]+rx[i]*v;z[i]=cz[i]+rz[i]*v;}}
  // The bend of the line `off` metres right of the middle (null: of the middle itself), smoothed a little.
  float[] raw;void Bends(float[] off,float[] into,int a,int b){a=Math.Max(1,a);b=Math.Min(N-2,b);if(raw==null)raw=new float[N];for(int i=Math.Max(1,a-1);i<=Math.Min(N-2,b+1);i++){float p=off==null?0f:off[i-1],q=off==null?0f:off[i],r=off==null?0f:off[i+1];raw[i]=Bent(C[i-1].x+R[i-1].x*p,C[i-1].z+R[i-1].z*p,C[i].x+R[i].x*q,C[i].z+R[i].z*q,C[i+1].x+R[i+1].x*r,C[i+1].z+R[i+1].z*r);}
   for(int i=a;i<=b;i++)into[i]=((i>1?raw[i-1]:0f)+2f*raw[i]+(i<N-2?raw[i+1]:0f))*.25f;}

  public Vector3 On(int i){return C[i]+R[i]*O[i];}
  public int Piece(float s){return Mathf.Clamp((int)(s/Step),0,N-2);} // (evenly spaced, near enough; put right by the two lines in At)
  int Fix(float s){int i=Piece(s);while(i<N-2&&S[i+1]<=s)i++;while(i>0&&S[i]>s)i--;return i;}
  public Vector3 At(float s,out Vector3 dir){s=Mathf.Clamp(s,0f,Length);int i=Fix(s);Vector3 a=On(i),b=On(i+1);dir=b-a;dir.y=0f;dir.Normalize();return Vector3.Lerp(a,b,(s-S[i])/Math.Max(.01f,S[i+1]-S[i]));}
  // A place `off` metres right of the lane (the grid).
  public Vector3 Beside(float s,float off,out Vector3 dir){s=Mathf.Clamp(s,0f,Length);int i=Fix(s);float t=(s-S[i])/Math.Max(.01f,S[i+1]-S[i]);dir=C[i+1]-C[i];dir.y=0f;dir.Normalize();return Vector3.Lerp(C[i],C[i+1],t)+R[i]*Mathf.Clamp(Mathf.Lerp(Keep[i],Keep[i+1],t)+off,Lo[i],Hi[i]);}
  // Place `slot` (0 the front) of n+1 cars on the grid: two and two up to where the race starts, in a lane too narrow for two one behind the other. s: metres along.
  public Vector3 Grid(Vector3 start,int slot,int n,out Vector3 dir,out float s){int h=0;float lat,at=Mathf.Min(Find(start,ref h,40,out lat),Gate!=null&&Gate.Length>0?Gate[0]-20f:Length),from=Mathf.Max(0f,at-n/2*8.5f-6f);bool thin=false;for(int i=Piece(from);i<N&&S[i]<=from+n/2*8.5f+6f;i++)if(Hi[i]-Lo[i]<2.6f)thin=true;
   if(thin){s=Mathf.Max(0f,at-n*6.5f-6f)+6f+(n-slot)*6.5f;return Beside(s,0f,out dir);}s=from+6f+(n/2-slot/2)*8.5f;float k=Get(Keep,s),l=Get(Lo,s),r=Get(Hi,s),m=r-l<3.8f?(l+r)*.5f:Mathf.Clamp(k,l+1.9f,r-1.9f);return Beside(s,m-k+(slot%2==0?-1.9f:1.9f),out dir);}
  public Vector3 Side(float s){int i=Fix(Mathf.Clamp(s,0f,Length));float t=Mathf.Clamp01((s-S[i])/Math.Max(.01f,S[i+1]-S[i]));Vector3 a=R[i],b=R[i+1];float x=a.x+(b.x-a.x)*t,z=a.z+(b.z-a.z)*t,m=Mathf.Sqrt(x*x+z*z);return m<.01f?a:new Vector3(x/m,0f,z/m);} // (to the right of the road, right there)
  public Vector3 Dir(float[] o,float s){int i=Fix(Mathf.Clamp(s,0f,Length));Vector3 d=C[i+1]+R[i+1]*o[i+1]-C[i]-R[i]*o[i];d.y=0f;return d.normalized;}
  public Vector3 Mid(float s){int i=Fix(Mathf.Clamp(s,0f,Length));Vector3 d=C[i+1]-C[i];d.y=0f;return d.normalized;}
  public float Get(float[] v,float s){s=Mathf.Clamp(s,0f,Length);int i=Fix(s);return Mathf.Lerp(v[i],v[i+1],(s-S[i])/Math.Max(.01f,S[i+1]-S[i]));}
  // Where p is: metres along, metres right of the middle; looking on from piece `hint`. Where the way turns back on itself
  // (a blind alley) the two halves lie on each other: not on the way back before the turn is reached, nor on the way in after.
  public float Find(Vector3 p,ref int hint,int ahead,out float lat){int best=hint;float bd=1e18f,s=S[Mathf.Clamp(hint,0,N-1)];lat=0f;int a=Math.Max(0,hint-6),z=Math.Min(N-1,hint+ahead);for(int i=Math.Min(hint,N-2);i>a;i--)if(Folds(i))a=i;for(int i=Math.Max(1,hint+1);i<z;i++)if(Folds(i))z=i;for(int i=a;i<z;i++){float ax=C[i].x,az=C[i].z,dx=C[i+1].x-ax,dz=C[i+1].z-az,l2=dx*dx+dz*dz;if(l2<1e-5f)continue;float t=Mathf.Clamp01(((p.x-ax)*dx+(p.z-az)*dz)/l2),ex=p.x-ax-dx*t,ez=p.z-az-dz*t,d=ex*ex+ez*ez+Math.Abs(i-hint)*.02f;if(d<bd){bd=d;best=i;s=S[i]+(S[i+1]-S[i])*t;lat=(ex*dz-ez*dx)/Mathf.Sqrt(l2);}}
   if(best==z-1&&z<N-1&&s>S[z]-5f&&bd<400f&&Folds(z)){best=z;float dx=C[z+1].x-C[z].x,dz=C[z+1].z-C[z].z,l=Math.Max(.01f,Mathf.Sqrt(dx*dx+dz*dz)),ex=p.x-C[z].x,ez=p.z-C[z].z;s=S[z]+Mathf.Clamp((ex*dx+ez*dz)/l,0f,l);lat=(ex*dz-ez*dx)/l;}
   hint=best;return s;}
 }

 // What sort of driver somebody is: always the same for the same name.
 public struct RmNature {
  public RmStyle Style; // v29: what he is known for
  public float Bold,Drift,Aggro,Block,Cool; // Bold -1..1: speed in bends, late braking; Drift 0 (never) or .5-1: slides through bends; Aggro 0-1: how much room others get; Block 0-1: defends its place; Cool 0-1: keeps its head
  public static RmNature Of(string name){uint h=2166136261;foreach(char c in name??"")h=(h^c)*16777619;System.Random r=new System.Random((int)(h>>1));r.NextDouble();RmNature n=new RmNature{Bold=(float)r.NextDouble()*2f-1f,Aggro=(float)r.NextDouble(),Block=(float)r.NextDouble(),Cool=(float)r.NextDouble()};n.Drift=r.NextDouble()<.4?.5f+.5f*(float)r.NextDouble():0f;n.Style=RmKnownFor.Of(n,r);return n;}
 }

 // Another driver: keeps to its line by the turn that takes an error out in a few metres, plans its speed for the whole
 // way ahead, and ten times a second tries out what it could do about the cars around it.
 public sealed partial class RmPilot {
  public readonly RmCar Car;public RmLine L;public float[] V,V2,VC;public bool[] Slide;public int Slides;float handFor;public float Along,Lat,Skill,Shift,Place;public int Mode;public int Hint;public bool Lost; // Mode 0 the line, 1 the own side's line, 2 a place of its own; Lost: it needs putting back on the road
  bool Own{get{return Mode==2;}}bool wall;readonly System.Random r;
  // what sort of driver
  public float Nerve=.9f,Brakes=.8f,Aggro=.5f,Drift=0f,Room=.35f,Guard,Cool=1f;
  // told by the race: seconds to the start; how hard to go (-1..1 as a factor on the speeds planned); over the line; the police are after it
  public float ToGo=-1f,Gain=1f;public bool Home,Flee;
  // v21. Rain: how wet the city's roads are (0-1): it plans for that, also while it drives through a dry tunnel. Mate: it is on the side of car Friend (its block's Id): it keeps
  // the others behind it, and lets that one by.
  public RmStyle Style;public float Rain;public bool Mate;public int Friend;float hold=1f,fellFor; // hold: the share of grip and brakes its speeds are planned for (RmCar.Hold)
  float Holds{get{return RmCar.HoldOf(Math.Max(Rain,Car.Wet),Car.Blown,Car.S.Rain);}}bool Changed{get{float d=Holds-hold;return d>.016f+.004f*late||d<-.016f-.004f*late;}} // (not all of them in the same picture)
  // state
  bool tap;public float Bold;float thinkAt,cap=99f,better,tow,stuckFor,back,backNose,progress,sinceProgress,urgent,off_,planAt;int backs,seenLine=-1;float[] Free,learn;Vector3 lastV;bool known;float now;
  public float VCap=99f,Limit=99f,FarCap=99f; /* FarCap (v29): what traffic would cost it where there is none to be seen */public int Fired,Moves,Slips;public bool UseNitro=true,UsePower,Avoiding=true;
  // tuning (measured: a contact cost of 300 dithers, a preview over .2 s cuts corners)
  public static bool SpinTurn=true;public int Spins;float spin,spinRest;
  const float ShiftA=4f,ShiftB=.15f,ShiftC=8f;public float Trail=.6f,SlideUse=.72f,Preview=.1f,Look0=1.6f,ErrSum,ErrMax;public int ErrN; // (Err..: how far off its line, for the tests)
  public readonly RaceBrain Brain;BrThing[] near{get{return Brain.Near;}}BrThing[] side{get{return Brain.Side;}}int count{get{return Brain.Count;}}int sides{get{return Brain.Sides;}}
  public RmPilot(RmCar c,int seed,float skill){Car=c;Brain=new RaceBrain(seed,skill);r=new System.Random(seed);Skill=Mathf.Clamp01(skill);Nerve=Mathf.Lerp(.8f,.96f,Skill);Brakes=Mathf.Lerp(.62f,.9f,Skill);thinkAt=(float)r.NextDouble()*.1f;late=(float)r.NextDouble()*2f-1f;}
  // A racer: the whole range from easily beaten to very quick, and a character.
  public void Be(RmNature n,float skill){Skill=Mathf.Clamp01(skill);Brain.Level=BrLevel.Of(Skill);Nerve=Mathf.Clamp(Skill<.5f?Mathf.Lerp(.62f,.88f,Skill*2f):Mathf.Lerp(.88f,.935f,Skill*2f-1f),.5f,1f)+.02f*n.Bold;Brakes=(Skill<.5f?Mathf.Lerp(.45f,.76f,Skill*2f):Mathf.Lerp(.76f,.86f,Skill*2f-1f))+.03f*n.Bold;Aggro=n.Aggro;Bold=n.Bold;Drift=Car.S.Bike?0f:n.Drift;SlideUse=n.Drift>.8f?.72f:.67f;Guard=n.Block;Cool=n.Cool;Style=n.Style;Room=Mathf.Lerp(.5f,.3f,n.Cool);Slips_=true;Brain.Level.Fuel=Mathf.Clamp01(Brain.Level.Fuel+(Brain.Level.Fuel>0f?.25f*(n.Cool-.5f):0f));if(Car.S.Bike){Car.Steady=1.6f;Room+=.3f;Aggro*=.5f;Brain.Level.Craft*=.4f;}} // (on a motorcycle: more room, and he doesn't lean on others)
  // Onto a shortcut's own short line, or back off it: the same driver, the same car, nothing forgotten.
  public void Swap(RmLine l,float along){float ds=along-Along;RmLine was=L;L=l;Hint=l.Piece(along);Along=l.Find(Car.P,ref Hint,24,out Lat);progress+=ds;guardAt=-999f;roundFor=0f;Mode=0;Place=0f;Brain.Moved();Shift=Mathf.Clamp(Lat-l.Get(l.O,Along),-3f,3f);inZone=false;apex=-1;
   // (each of the two lines keeps its own speeds: back on the long one there is nothing to work out again)
   {float[] a=V;V=V_;V_=a;a=V2;V2=V2_;V2_=a;a=VC;VC=VC_;VC_=a;a=Free;Free=Free_;Free_=a;a=learn;learn=learn_;learn_=a;bool[] b=Slide;Slide=Slide_;Slide_=b;int s=seenLine;seenLine=seen_==0?-1:seen_;seen_=s;RmLine o=on_;on_=was;float h=hold_;hold_=hold;if(o!=l||h!=hold||seenLine!=l.Version||V==null||V.Length<l.N){seenLine=-1;Plan();planAt=now+.5f;}}}
  float[] V_,V2_,VC_,Free_,learn_;bool[] Slide_;int seen_;float hold_;RmLine on_; // the other line's (Swap)
  public void Take(RmLine l){L=l;Brain.Moved();Hint=0;Along=0f;Shift=0f;Mode=0;Lost=false;stuckFor=back=0f;backs=0;progress=0f;sinceProgress=0f;Plan();}

  // How fast it can take every metre: the bends by its tyres, then back from each one by its brakes.
  public void Plan(){int n=L.N;if(V==null||V.Length<n){V=new float[n];V2=new float[n];VC=new float[n];Slide=new bool[n];Free=new float[n];learn=new float[n];seenLine=-1;}
   float held=Holds;bool all=held!=hold;hold=held;float g=Car.S.Grip*Nerve*hold,b=Car.S.Brake*Brakes*hold,most=Car.S.Top*1.3f,more=Mathf.Lerp(1f,Math.Max(1f,Car.S.Slide*3f*SlideUse),Drift);
   // the bends worth sliding through: sharp ones that go a good way round. (On the throttle the tyres of a sliding car pull it round harder than a gripping one's: RmCar.Drive.)
   if(Drift>0f&&more>1.02f){Array.Clear(Slide,0,n);for(int i=1;i<n;){if(Math.Abs(L.K[i])<.022f){i++;continue;}int a=i;float round=0f,top=0f,sg=Mathf.Sign(L.K[i]);while(i<n-1&&L.K[i]*sg>.018f){round+=L.K[i]*sg*(L.S[i+1]-L.S[i]);top=Math.Max(top,L.K[i]*sg);i++;}if(round>.75f&&round<2.6f&&top>.03f)for(int k=a;k<i;k++)Slide[k]=true;if(i==a)i++;}}
   {BrBook k=Brain.Book;float w=Brain.Level.Learn;bool any=L.Key!=null&&k.Used>0;for(int i=0;i<n;i++)learn[i]=any?1f+(k.Of(L.Key[i])-1f)*w:1f;relearn=false;} // (what the last time round taught him)
   Speeds(V,L.K,g,b,most,more,learn);Speeds(V2,L.K2,g,b,most,1f,null);if(seenLine<0||all)Speeds(VC,L.KC,g,b,most,1f,null);
   // from every metre, how far it can run flat out before a bend asks for less than a nitro's speed
   float fast=Car.S.Top*1.02f;Free[n-1]=0f;for(int i=n-2;i>=0;i--)Free[i]=V[i]<fast?0f:Free[i+1]+L.S[i+1]-L.S[i];seenLine=L.Version;}
  void Speeds(float[] v,float[] k,float g,float b,float most,float more,float[] know){int n=L.N;float[] S=L.S,cr=L.Crest;
   for(int i=n-1;i>=0;i--){float so=L.G!=null?L.G[i]:1f,kk=Math.Abs(k[i]),c=kk>1e-4f?Mathf.Sqrt(g*so*(more>1f&&Slide[i]?more:1f)/kk)*(know!=null?know[i]:1f):999f;if(c>most)c=most;if(cr[i]<c)c=cr[i];
    if(i<n-1){float q=v[i+1]*v[i+1],ay=q*kk/(g*so),s=1f-ay*ay;if(s<Trail)s=Trail;float m=q+2f*b*so*Mathf.Sqrt(s)*(S[i+1]-S[i]);if(m<c*c)c=Mathf.Sqrt(m);}v[i]=c;}}
  // Put back on the road a little further on, where there is room.
  public float Spot(){float s=Along+5f;for(int i=L.Piece(Along);i<L.N-1&&L.S[i]<Along+30f;i++)if(L.Folds(i))s=L.S[i]+10f; /* (where the way turns back: past that, facing out of the blind alley) */for(int q=0;q<8;q++,s+=6f){bool free=true;for(int k=0;k<count;k++)if(Math.Abs(near[k].S-s)<7f&&Math.Abs(near[k].Lat-L.Get(L.O,s))<2.6f)free=false;if(free)break;}return Math.Min(s,Math.Max(0f,L.Length-6f));}
  public void BackOn(){Lost=false;Vector3 d;float s=Spot();Hint=L.Piece(s); /* (where the way turns back on itself the place is on it twice) */Vector3 p=L.At(s,out d);Car.Put(p,Mathf.Atan2(d.x,d.z));Car.V=Car.Forward*8f;stuckFor=0f;back=0f;backs=0;sinceProgress=0f;progress=s;Shift=0f;Mode=0;known=false;Brain.Moved();}
  static float Wrap(float a){return RmMath.Wrap(a);}

  // ---- the start: the burnout is worth most after about a second; the better the driver, the closer to that and the quicker off the line ----
  float late;
  RmInput Grid(){float good=Mathf.Lerp(.5f,.06f,Skill)*late;return new RmInput{Hand=true,Throttle=ToGo<0f||ToGo<1.15f+good?1f:0f};} // (less than half throttle would creep off the grid)

  public RmInput Think(float dt,List<RmDriver.Block> bl,bool go){RmInput i=new RmInput();RmCar c=Car;if(!go){react=Mathf.Lerp(.45f,.04f,Skill)*(.6f+.4f*Math.Abs(late));return Grid();}
   if(react>0f){react-=dt;return new RmInput{Hand=true,Throttle=1f};}
   if(L==null||!c.Sane)return new RmInput{Brake=1f};
   now+=dt;if(roundFor>0f)roundFor-=dt;float u=Math.Max(0f,c.U),speed=c.Speed;Along=L.Find(c.P,ref Hint,24,out Lat);
   if((seenLine!=L.Version||Changed||relearn&&!Told)&&(now>planAt||L.From<Hint+40)){planAt=now+(Told?3f:.5f);Plan();}
   if(c.Fell){known=false;stuckFor=sinceProgress=back=0f;progress=Along;if((fellFor+=dt)>7f){fellFor=0f;Lost=true;}return new RmInput();}fellFor=0f; /* (off its motorcycle: whoever looks after the rider puts it back; should nobody, it asks to be) */
   if(known)Jolted(dt);lastV=c.V;known=true;
   if((thinkAt-=dt)<=0f&&(Quota>0||thinkAt<-.05f)){thinkAt+=.1f;if(thinkAt<0f)thinkAt=.1f;since=0f;looked=true;Look(Avoiding?bl:nobody,u);if(Brain.Count>0)Quota--;}else since+=dt; /* (not all of them in the same picture) */
   if(Slips_)Slip(dt,u);
   // ---- where it wants to be, and the turn that keeps it there
   {float most0=(ShiftA+u*ShiftB+ShiftC*urgent),soft=Mathf.Sqrt(2f*(LatA+4f*urgent)*Math.Abs(Shift))+.4f;shiftV=Math.Min(shiftV+(LatA+8f*urgent)*1.5f*dt,Math.Min(most0,soft));Shift=Mathf.MoveTowards(Shift,0f,shiftV*dt);if(Math.Abs(Shift)<.02f)shiftV=0f;}
   Vector3 dir;if(Own)dir=L.Mid(Along);else if(Mode==1)dir=L.Dir(L.O2,Along);else dir=L.Dir(L.O,Along);float lo=L.Get(L.Lo,Along),hi=L.Get(L.Hi,Along),line=L.Get(Mode==1?L.O2:L.O,Along),edge=Own?L.Verge[Hint]:0f,want=Mathf.Clamp((Own?Place:line)+Shift+off_,lo-edge,hi+edge);want=Elbows(want,lo,hi,dt);
   Lesson(want,u);float ey=Lat-want;ErrSum+=ey*ey;ErrN++;if(Math.Abs(ey)>ErrMax)ErrMax=Math.Abs(ey);float road=Mathf.Atan2(dir.x,dir.z);
   float head=speed>4f&&c.U>0f?Mathf.Atan2(c.V.x,c.V.z):c.Yaw,chi=Wrap(head-road),D=Mathf.Clamp(4.5f+.22f*u,5f,19f)*(1f-.35f*urgent);if(roundFor>2.7f&&u<8f)D=2.6f;
   {float e=Math.Abs(ey),most1=1.8f*D*Mathf.Sqrt(2f*LatB*e)/Math.Max(u,8f);if(e>most1)ey=Mathf.Sign(ey)*most1;} /* (no steeper across the road than it can straighten out of) */
   float kff=L.Get(Own?L.KC:Mode==1?L.K2:L.K,Along+u*Preview+1f);if(Own)kff/=Math.Max(.35f,1f-kff*(Place+Shift));float turn=u*kff-Math.Max(u,2f)*(ey/(D*D)+1.8f/D*Mathf.Sin(chi));
   float most=Math.Max(.05f,Math.Min(2.6f,Math.Min(Math.Max(u,1f)/c.S.Radius,c.S.Grip*c.Surface*c.Hold/Math.Max(u,1f))));
   i.Steer=Mathf.Clamp((turn+.25f*(turn-c.YawRate))/most,-1f,1f);
   float nose=Wrap(road-c.Yaw);if(Math.Abs(nose)>1.2f)i.Steer=Mathf.Sign(nose);
   // sliding: what bends its way now is how far the nose points inside it (full at .35 rad), so ask for the angle that gives the turn wanted
   bool zone=Drift>0f&&Mode==0&&u>9.5f&&Slide[L.Piece(Along+u*.22f)]&&Math.Abs(turn)*u>c.S.Grip*.45f*hold;
   if(zone&&!c.Drifting&&count<4){i.Hand=true;i.Steer=Mathf.Sign(turn);if(handFor<=0f)Slides++;handFor=.3f;}
   if(c.Drifting){float off=-c.DriftAngle,pull=c.S.Grip*c.Surface*c.Hold*c.S.Slide*2f*1.4f,wantOff=Mathf.Clamp(.35f*turn*speed/Math.Max(.5f,pull),-.55f,.55f);if(zone&&Math.Abs(wantOff)>.12f)wantOff+=Mathf.Sign(wantOff)*.06f;float hold=Mathf.Lerp(3f,1.5f,.9f);
    i.Steer=Mathf.Clamp(((wantOff-off)*6f+off*hold)/(2f*Mathf.Clamp(speed/9f,.3f,1f)),-1f,1f);handFor-=dt;if(zone&&handFor>0f&&Math.Abs(off)<.16f)i.Hand=true;}else if(!zone)handFor=0f;
   // ---- how fast
   float plan=Pace(Along+u*.05f)*(L.G!=null&&L.G[L.Piece(Along)]<1f?1f:Mathf.Sqrt(Mathf.Clamp(c.Surface,.6f,1f)))*Gain*slipPace,v=Math.Min(Math.Min(plan,cap),Math.Min(Limit,FarCap));if(ey*kff<0f&&Math.Abs(ey)>1f)v*=1f-.05f*Math.Min(3f,Math.Abs(ey)-1f); // (running wide: lift)
   if(Math.Abs(nose)>1.25f)v=Math.Min(v,8f);if(InsideW>0f){float w=Inside(u);if(w<v)v=w;}if(Along>L.Length-1.5f&&!Home)v=0f; /* (its line ends here) */VCap=v;
   float a=(v-u)/.12f;if(a>=0f)i.Throttle=a>4f?1f:Mathf.Clamp01(.35f+a*.16f);else if(a<(c.Drifting?-12f:-1.8f))i.Brake=Mathf.Clamp01(-a/(c.S.Brake*c.Hold));if(i.Hand&&u<v+2f)i.Throttle=1f;
   WeavePace(ref i,u,v);
   // ---- nitro, held: the brain says when (at each look); let go at once when it slides, turns or lifts
   bool calm=!c.Drifting&&c.Grounded&&i.Brake<=0f&&i.Throttle>.8f&&Math.Abs(chi)<.12f,may=UseNitro&&!Home&&Limit>90f&&FarCap>90f;
   if(looked){looked=false;float run=L.Get(Free,Along);if(!Brain.Burning)better=RaceBrain.Better(Free,L.Piece(Along+run)+1,L.N,run);burn=may&&WeaveNitro(cap,u)||may&&Brain.Burn(c.Tank,c.Full,run,L.Length-Along,better,attack,Flee||hunted,cap,calm);if(burn&&!wasBurn)Fired++;wasBurn=burn;
    /* (a saved slipstream costs nothing: used when there is road for it; a press lasts as long as its push) */if(may&&tow<=0f&&c.DraftLeft>0f&&Brain.Move!=BrMove.Tow&&calm&&u>14f&&cap>u+12f&&run>1.5f*u+30f){tow=RmCar.SlipTime;tap=c.Boost>0f;Fired++;}}
   if(tow>0f){tow-=dt;if(!calm||!may)tow=0f;}i.Nitro=calm&&may&&(burn||tow>0f)&&!tap;tap=false; /* (burning already: let go for one frame, or the free push never starts) */
   // ---- the car's own move: a tight spot with the grip of Focus, a hit that can't be helped with the weight of Ram (the shock is the race's to start: RacerModeRivals.cs)
   if(UsePower&&c.PowerLeft<=0f&&c.Meter>=RmCar.MeterNeeds&&(c.S.Power==RmPower.Focus?u>v+5f&&u>14f||urgent>.8f&&u>18f&&count>1:c.S.Power==RmPower.Ram&&u>12f&&(urgent>.55f||c.Meter>.5f&&Habits!=null&&TacticsOn&&(Habits.State==StreetState.Attack||Habits.State==StreetState.Fishtail))))c.UsePower();
   // ---- turned round (v29): and something in the way of driving round: backwards at once, the wheel hard over, until the nose comes round
   if(spin>0f){spin-=dt;if(Math.Abs(nose)<.95f||spin<=0f||!c.Grounded){spin=0f;}else{stuckFor=0f;i=new RmInput{Brake=1f,Steer=-Mathf.Sign(nose)};return i;}}
   else if(SpinTurn&&Slips_&&Math.Abs(nose)>1.3f&&speed<2f&&stuckFor>.12f&&back<=0f&&c.Grounded&&!Home&&now>spinRest&&!Behind(5f)){spin=2.2f;spinRest=now+6f;Spins++;}
   // ---- no way on: back off with the nose swinging the way it wants to go; soon put back on the road
   if(back>0f){back-=dt;i=new RmInput{Brake=1f,Steer=-Mathf.Clamp((backNose+nose)*3f,-1f,1f)};if(c.U<-5.5f)i.Brake=0f;return i;}
   if(c.Reverse){i.Throttle=1f;i.Brake=0f;}
   if(Home&&Limit<.5f){stuckFor=sinceProgress=0f;return i;}
   if(Along>progress+3f){progress=Along;sinceProgress=0f;if(u>6f)backs=0;}else if(c.Grounded)sinceProgress+=dt;
   stuckFor=u<1.6f&&(i.Throttle>.3f||wall||cap<.5f)?stuckFor+(i.Throttle>.3f||wall?dt:dt*.4f):Math.Max(0f,stuckFor-dt*.5f);
   if(stuckFor>.55f*Mathf.Max(1f,11f/Mathf.Max(3f,c.S.Accel))){stuckFor=0f;backs++;back=backs==1?1.3f:1.9f;float to=Math.Abs(nose)>.45f?nose:(Own?Place:line)-Lat;if(count>0&&Math.Abs(nose)<=.45f){float free=-1e9f;for(int q=0;q<=6;q++){float g=Mathf.Lerp(lo,hi,q/6f),m=9f;for(int k=0;k<count;k++)if(near[k].S>Along-1f&&near[k].S<Along+16f)m=Math.Min(m,Math.Abs(near[k].Lat-g));m-=Math.Abs(g-Lat)*.15f;if(m>free){free=m;to=g-Lat;}}}backNose=Math.Abs(nose)>.45f?0f:Mathf.Clamp(to*.35f,-.6f,.6f);}
   if(backs>=5||sinceProgress>6.5f&&cap>4f||sinceProgress>9f||Math.Abs(Lat)>40f){Lost=true;backs=0;sinceProgress=0f;progress=Along;}
   return i;}
  // (holding a place of its own: the inside of a bend is tighter than its middle; between two lines: no faster than the slower)
  public float Pace(float s){if(!Own){float v=L.Get(Mode==1?V2:V,s);if(Math.Abs(Shift+off_)>.8f)v=Math.Min(v,L.Get(VC,s)*1.08f);return v;}
   return Brain.HeldAt(s,Place+Shift);}
  // Coming at a bend from its inside (it had to go round somebody): the arc left is tighter than the line's, so slower in.
  const float LatA=10f,LatB=8f,InsideW=1.7f;float shiftV;
  float Inside(float u){float[] O=Mode==1?L.O2:L.O,K=Mode==1?L.K2:L.K,S=L.S;float g=Car.S.Grip*Nerve*hold,b=2f*Car.S.Brake*Brakes*.9f*hold,reach=u*u/b+12f,best=999f,rate=Mathf.Clamp(.08f*u,.5f,2f)/Math.Max(u,4f);bool own=Own;float free=own?Brain.HeldUntil:Along;
   for(int j=Hint+1;j<L.N;j++){float ds=S[j]-Along;if(ds>reach)break;float k=K[j];if(k<.012f&&k>-.012f)continue;float e=(own?Place:Lat)-O[j];if(k<0f){k=-k;e=-e;}e-=rate*Math.Max(0f,S[j]-Math.Max(Along,free));if(e<.6f)continue;
    float v2=g/k*Math.Max(.3f,1f-InsideW*k*e)+b*Math.Max(0f,ds-2f);if(v2<best*best)best=Mathf.Sqrt(v2);}return best;}
  // ---- side by side: each keeps to its half; the closer to the other's door, the more it gives ----
  float react;
  float Elbows(float want,float lo,float hi,float dt){float a=lo,b=hi;bool l=false,q=false;for(int k=0;k<sides;k++){BrThing o=side[k];float ds=o.S+o.VS*since-Along,len=o.Long+Car.S.Size.z*.5f;if(Math.Abs(ds)>len+1.2f)continue;float at=o.Lat+o.VL*since,d=at-Lat,room=Car.HalfWidth+o.Half+(o.Id!=0&&o.Id==grudge?-.35f:Mathf.Lerp(.75f,.3f,Aggro));
    if(d>0f){b=Math.Min(b,at-room);q=true;}else{a=Math.Max(a,at+room);l=true;}}
   if(!l&&!q)return want;if(a>b)return Mathf.Clamp((a+b)*.5f,lo,hi);return Mathf.Clamp(Mathf.Clamp(want,a,b),lo,hi);}

  // ---- being hit: a cool head drives on, another needs a moment; a hothead wants the other to know about it ----
  public int Hit;int grudge;float grudgeT;
  void Jolted(float dt){grudgeT-=dt;if(grudgeT<=0f)grudge=0;float x=Car.V.x-lastV.x,z=Car.V.z-lastV.z,m=3.4f+45f*dt;if(x*x+z*z<m*m)return;Hit++;if(!Slips_)return;slipFor=Math.Max(slipFor,Mathf.Lerp(1.6f,.3f,Cool));slipPace=.92f;
   if(Aggro>.6f)for(int k=0;k<sides;k++)if(side[k].Id!=0&&Math.Abs(side[k].S+side[k].VS*since-Along)<6f&&Math.Abs(side[k].Lat-Lat)<3.6f){grudge=side[k].Id;grudgeT=6f;}}

  // ---- mistakes: now and then a braking point missed, a bend turned into too early or too wide, more often with somebody on its bumper ----
  bool Slips_;float slipFor,slipPace=1f,slipOff,slipRest=4f;bool inZone;
  void Slip(float dt,float u){Pressed(dt);if(L.Walls&&Along<L.CutOut+20f){slipOff=0f;slipPace=1f;slipFor=0f;off_=Mathf.MoveTowards(off_,0f,3f*dt);inZone=false;return;}slipRest-=dt;if(slipFor>0f&&(slipFor-=dt)<=0f){slipPace=1f;slipOff=0f;}off_=Mathf.MoveTowards(off_,slipOff,1.6f*dt);
   bool zone=u>14f&&V[L.Piece(Along+u*1.3f)]<u-8f;if(zone&&!inZone&&slipRest<=0f&&slipFor<=0f){
     if(r.NextDouble()<Mathf.Lerp(.13f,.012f,Skill)*(rattled>0f?3f:1f)*(1.3f-.6f*Cool)){Slips++;slipRest=8f;int kind=r.Next(3);if(kind==0){slipPace=1.09f;slipFor=1.2f;}else if(kind==1){slipPace=.86f;slipFor=1.6f;}else{slipOff=r.Next(2)==0?1.1f:-1.1f;slipPace=.97f;slipFor=2f;}}}
   inZone=zone;}

  // ---- the cars around it: tries a dozen places across the road and three ways to drive there, a few seconds on; takes the cheapest ----
  public static int Quota=int.MaxValue; // looks with somebody about still to be had in this picture (racer mode sets it anew each time)
  float since,guardAt=-999f;static readonly List<RmDriver.Block> nobody=new List<RmDriver.Block>();
  void Look(List<RmDriver.Block> bl,float u){RmCar c=Car;cap=99f;urgent=0f;wall=false;Vector3 fwd=c.Forward,rt0=L.Side(Along);
   BrWay w=new BrWay{S=L.S,Lo=L.Lo,Hi=L.Hi,O=L.O,K=L.K,KC=L.KC,V=V,O2=L.O2,K2=L.K2,V2=V2,Verge=L.Verge,G=L.G,N=L.N};
   BrCar m=new BrCar{Trail=c.S.Trail,S=Along,Lat=Lat,U=u,VL=c.V.x*rt0.x+c.V.z*rt0.z,YawRate=c.YawRate,HalfW=c.HalfWidth,HalfL=c.S.Size.z*.5f,Mass=c.S.Mass,Grip=c.S.Grip*hold,Brake=c.S.Brake*hold,Accel=c.S.Accel,Top=c.S.Top,Hint=Hint,Tow=c.DraftLeft>0f};
   float reach=Brain.Begin(ref w,ref m,now,Look0),hz=Mathf.Clamp(Look0+u*.03f,1.4f,3.2f),wide=WeaveBegin(ref w,u,m.VL),all=Math.Max(reach,wide);int pieces=Mathf.CeilToInt(all/RmLine.Step)+3;if(wide>0f)hz=5f;
   for(int j=0;j<bl.Count;j++){RmDriver.Block b=bl[j];float dx=b.P.x-c.P.x,dz=b.P.z-c.P.z,dy=b.P.y-c.P.y,f=dx*fwd.x+dz*fwd.z;if(f<-18f||dy>4f||dy<-4f||dx*dx+dz*dz>all*all)continue;int h=Hint;float lat;int skip=0;if(f>40f){skip=(int)((Mathf.Sqrt(dx*dx+dz*dz)-16f)/RmLine.Step);h=Math.Min(L.N-2,Hint+Math.Max(0,skip));skip=h-Hint;} /* (the way there is never shorter than straight across) */float s=L.Find(b.P,ref h,f<20f?12:Math.Max(12,pieces-skip),out lat);
    if(s<Along-18f||s-Along>all||h>=L.N-2&&(b.P-L.C[L.N-1]).sqrMagnitude>49f)continue; /* (past the end of its line: not on its way) */Vector3 rt=L.Side(s);float vl=b.V.x*rt.x+b.V.z*rt.z,vs=-b.V.x*rt.z+b.V.z*rt.x,over=Math.Max(lat-L.Hi[h],L.Lo[h]-lat);if(over>3f+(lat*vl<0f?Math.Abs(vl)*hz:0f))continue;
    float gone=Mathf.Sqrt(b.V.x*b.V.x+b.V.z*b.V.z);bool racer=b.Racer&&(gone>4f||u<14f);BrThing n=new BrThing{Kind=racer?b.Cop?BrKind.Police:BrKind.Racer:BrKind.Traffic,Id=b.Id,S=s,Lat=lat,VS=vs,VL=Math.Abs(vl)<.6f?0f:vl,Half=b.Half,Long=b.Long,Mass=b.Half*b.Long*840f};float go=gone;bool nosed=b.F.x!=0f||b.F.z!=0f;if(nosed||go>2f){float x=nosed?Math.Abs(b.F.x*rt.x+b.F.z*rt.z):Math.Abs(vl)/go,y=nosed?Math.Abs(b.F.z*rt.x-b.F.x*rt.z):Math.Abs(vs)/go;n.Half=b.Half*y+b.Long*x;n.Long=b.Long*y+b.Half*x;}if(s-Along<=reach)Brain.Add(ref n);if(wide>0f)WeaveAdd(ref n,ref b);}
   float here=Mathf.Clamp((Own?Place:L.Get(Mode==1?L.O2:L.O,Along))+Shift,L.Get(L.Lo,Along),L.Get(L.Hi,Along)),at=Along+Mathf.Clamp(8f+u*.8f,8f,45f),lo=L.Get(L.Lo,at),hi=L.Get(L.Hi,at);
   if(Home){float p=Math.Abs(lo)>Math.Abs(hi)?lo:hi;Go(2,L.Get(L.Keep,at)*p>0f?p:-p,here);return;}
   BrAsk a=new BrAsk{Here=here,ShiftV=shiftV,Gain=Gain,Aggro=Aggro,Room=Room,Shift=Shift,Place=Place,Mode=Mode,Grudge=grudge,Backs=backs,Nerve=Nerve,Brakes=Brakes,Look=Look0,Guard=float.NaN,GuardW=Heed};Brain.Ask=a;
   if(u<6f&&count>0&&Round(u,here))return;
   a.Guard=Tactic(u,at);if(float.IsNaN(a.Guard))a.Guard=Defend(u,at);else a.GuardW=tactW;
   hunted=false;for(int k=0;k<sides;k++)if(side[k].Kind==BrKind.Racer&&side[k].S<Along-3f&&side[k].S>Along-20f&&side[k].VS>u+2f)hunted=true;
   Brain.FoeId=Foe;Brain.FoeEarly=FoeBrakes;attack=Brain.Craft(L.Get(Free,Along),Friend!=0?Friend:Ally);if(float.IsNaN(a.Guard)&&Brain.Move!=BrMove.None){a.Guard=Brain.Want;a.GuardW=Brain.WantW;}if(wide>0f&&WeaveFind(ref a,here))return;
   BrPlan z=Brain.Choose(ref a);Go(z.Mode,z.Place,here);cap=z.Cap;urgent=z.Urgent;wall=z.Wall;}
  bool attack,hunted,burn,wasBurn,looked;
  // ---- learning: how each bend went, told to his book 30 m past it; the next time he comes (Relearn: at each lap) it is that much slower, or quicker ----
  bool relearn;int apex=-1,apexHit;float apexOff,apexUsed;public int Lessons;public void Relearn(){relearn=true;}
  void Lesson(float want,float u){if(!Slips_||L.Key==null)return;
   if(apex>=0){if(apex>=L.N){apex=-1;return;}float past=Along-L.S[apex];if(past<12f&&!Own&&Mode==0){apexOff=Math.Max(apexOff,Math.Abs(Lat-want)*(Math.Abs(Shift)<.6f?1f:0f));apexUsed=Math.Max(apexUsed,Math.Min(.99f,Math.Abs(Car.YawRate)*u/Math.Max(1f,Car.S.Grip*hold)));}else if(past<12f)apexUsed=1f; /* (busy with somebody else: nothing to learn from but a hit) */
    if(past>30f||past<-60f){if(past>30f){float d=BrBook.Lesson(apexOff,Hit>apexHit,1f-apexUsed);if(d!=0f){Brain.Book.Tell(L.Key[apex],d);Lessons++;}}apex=-1;}return;}
   int j=L.Piece(Along+u*1.2f);if(u<9f||j<6||j>L.N-12||L.Key[j]==0||Math.Abs(L.K[j])<.012f)return;for(int q=1;q<=5;q++)if(V[j-q]<V[j]||V[j+q]<V[j])return;apex=j;apexHit=Hit;apexOff=0f;apexUsed=0f;}
  // The line has changed since it last worked out its speeds: the race has them do so one after the other (else each sees to it itself).
  public bool Told;public bool Stale{get{return L!=null&&(seenLine!=L.Version||Changed||relearn);}}
  // Somebody coming up from behind on one side: over in front of him, once, before he is alongside, and not on the brakes. A mate does it again and again, and
  // is over out of the way of the one it helps.
  float Guards{get{return Mate?Math.Max(Guard,.9f):Guard;}}float Heed{get{return Mate?12f:5f*Guard;}} // (what leaving that place alone costs it: a mate gives up its line for it)
  float Defend(float u,float at){if(Mate&&u>12f)for(int k=0;k<sides;k++){BrThing o=side[k];if(o.Id!=Friend||Friend==0)continue;float gap=Along-o.S-o.Long-Car.S.Size.z*.5f,x=o.Lat-Lat;if(gap<-4f||gap>25f||o.VS<u-1f||Math.Abs(x)>Car.HalfWidth+o.Half+1f)continue;
     float w=Car.HalfWidth+o.Half+1.1f,lo=L.Get(L.Lo,at),hi=L.Get(L.Hi,at),l=o.Lat-w,q=o.Lat+w;return l>=lo&&(x>=0f||q>hi)?l:Math.Min(q,hi);}
   if(Guards<.3f||Slips_==false||u<16f)return float.NaN;if(Along<guardAt+Math.Max(30f,u*1.4f)&&Along>guardAt)return guardTo;if(Along<guardAt+(Mate?90f:260f)&&Along>=guardAt)return float.NaN;if(V[L.Piece(at+u*.8f)]<u*.9f)return float.NaN;
   for(int k=0;k<sides;k++){BrThing o=side[k];float gap=Along-o.S-o.Long-Car.S.Size.z*.5f,x=o.Lat-Lat;if(o.Kind==BrKind.Police||Mate&&o.Id==Friend||gap<2.5f||o.VS<u+(Mate?-1f:.8f)||Math.Abs(x)>4.5f)continue;
    if(!Mate&&Habit!=0&&o.Id!=0&&o.Id==Foe&&gap<20f&&x*Habit>-1.5f){guardAt=Along;Knew++;Moves++;return guardTo=Mathf.Clamp(o.Lat+Habit*1.2f,L.Get(L.Lo,at),L.Get(L.Hi,at));} /* (he knows where that one always comes) */
    if(gap>(Mate?22f:15f)||Math.Abs(x)<.9f)continue;guardAt=Along;guardTo=o.Lat;Moves++;return guardTo;}return float.NaN;}
  float guardTo;public int Knew;
  // Nearly standing with something standing right in front: pick the side with room to get by; too close to swing out? back off first, nose turned that way.
  float roundFor,roundTo,roundS;
  bool Round(float u,float here){RmCar c=Car;int at=-1;float gap=0f;for(int k=0;k<count;k++){BrThing o=near[k];float g=o.S-Along-o.Long-c.S.Size.z*.5f;if(o.VS>1.5f||o.VS<-1.5f||Math.Abs(o.VL)>1.5f||o.S<Along||g>14f||Math.Abs(o.Lat-Lat)>o.Half+c.HalfWidth+.2f)continue;if(at<0||g<gap){at=k;gap=g;}}
   if(at<0){if(roundFor<=0f||Along>roundS)return false;}
   else{float s=near[at].S,lo=L.Get(L.Lo,s)-.25f,hi=L.Get(L.Hi,s)+.25f,best=1e9f,to=0f;for(int q=0;q<=16;q++){float g=Mathf.Lerp(lo,hi,q/16f),air=9f;for(int k=0;k<count;k++)if(Math.Abs(near[k].VS)<2.5f&&Math.Abs(near[k].S-s)<8f)air=Math.Min(air,Math.Abs(near[k].Lat-g)-near[k].Half-c.HalfWidth);if(air<.15f)continue;float x=Math.Abs(g-Lat)+(air<.5f?(.5f-air)*4f:0f)+(roundFor>0f&&Math.Abs(g-roundTo)>.9f?2f:0f);if(x<best){best=x;to=g;}}
    if(best>1e8f)return false;roundTo=to;roundFor=3f;roundS=s+near[at].Long+c.S.Size.z*.5f;
    float dl=Math.Max(.4f,Math.Abs(to-Lat)),turned=Wrap(c.Yaw-Mathf.Atan2(L.Mid(Along).x,L.Mid(Along).z))*Mathf.Sign(to-Lat),need=(Mathf.Sqrt(dl*Math.Max(1f,4f*c.S.Radius-dl))*.8f+.6f)*Mathf.Clamp(1f-turned*.9f,.5f,1f);
    if(back<=0f&&u<3.5f&&gap<need&&!Behind(need-gap)){back=.35f+Math.Min(need-gap,7f)/4f;backs++;backNose=.55f*Mathf.Sign(to-Lat);stuckFor=0f;}}
   // somebody moving comes through there first: wait
   Go(2,roundTo,here);Shift=0f;cap=7f;Brain.Hold(roundS);for(int k=0;k<count;k++){BrThing o=near[k];if(Math.Abs(o.VS)<1.5f&&Math.Abs(o.VL)<1.5f)continue;float t=(roundS+6f-Along)/6f+.5f,s1=o.S+o.VS*t;if(Math.Min(o.S,s1)<roundS+3f&&Math.Max(o.S,s1)>Along-(o.VS>0f?0f:4f)&&Math.Abs(o.Lat+o.VL*Math.Min(t,1.2f)-roundTo)<o.Half+c.HalfWidth+.2f){if(o.VS>2f&&o.S>Along+3f)continue;cap=0f;}}
   return true;}
  bool Behind(float room){for(int k=0;k<count;k++)if(near[k].S<Along-1f&&near[k].S>Along-room-6f&&Math.Abs(near[k].Lat-Lat)<2f)return true;for(int k=0;k<sides;k++)if(side[k].S<Along-1f&&side[k].S>Along-room-6f&&Math.Abs(side[k].Lat-Lat)<2f)return true;return false;}
  void Go(int mode,float place,float here){Mode=mode;Place=place;Shift=here-(mode==2?place:L.Get(mode==1?L.O2:L.O,Along));}
 }
}
