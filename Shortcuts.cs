using System;
using System.Collections.Generic;
using UnityEngine;
namespace CitiesStreetRacing {
 // What the land is like at a place, for the search for shortcuts (the game's managers in the mod, made up in the tests).
 public interface ICutLand {
  // 0 open land a car can cross, 1 a road at the land's height (tarmac), 2 nothing gets through here; y: the height of the ground
  byte At(float x,float z,out float y);
 }
 // The car a search reckons with: m/s2 round a bend, on the brakes and on the throttle; its speed, on grass too; what of its grip grass leaves.
 public struct CutCar {public float Lat,Brk,Acc,Top,Soft,SoftTop;
  public static CutCar Maker{get{return new CutCar{Lat=8.4f,Brk=8f,Acc=4.6f,Top=33f,Soft=.6f,SoftTop=25f};}}
  public static CutCar Mode{get{return new CutCar{Lat=12.8f,Brk=11.7f,Acc=5.7f,Top=53f,Soft=.8f,SoftTop=36f};}}}
 public sealed class Cut {public int From,To;public Vector3[] P;public byte[] What;public float[] L,R,WL,WR;public float Length,Main,Saves,Worst,Hand;public int Id;public volatile bool Shut;public float LookedAt=-99f;public bool WasOpen;public string By;public bool Alley,Street;public float Tight=99f,Odds; /* v29: between houses (AlleySearch); another street (RmStreets); its narrowest, metres from wall to wall */ // From, To: the points of the way where it leaves and comes back; P its middle, What the ground there (0 land, 1 road); L, R how far a car may go to each side, WL, WR where the open ground ends; Shut: a car came to grief there, nobody else goes; By: who found it (null: the search)
  public float Grass{get{int n=0;for(int q=0;q<What.Length;q++)if(What[q]==0)n++;return Length*n/Math.Max(1,What.Length);}}}
 // Does this driver take it? One look, once, before it would brake for the bend.
 public static class CutRules {
  public static float Look(float u){return 30f+2.2f*Math.Max(0f,u);} // so many metres before it leaves the road it is decided
  public static float Late(float u){return 12f+1.4f*Math.Max(0f,u);} // nearer than this it is too late
  // What it saves this car: grip is what grass leaves of its grip (the search reckoned with `soft`).
  public static float Worth(Cut c,float grip,float soft){float t=c.Grass/22f,d=(grip-soft)/Math.Max(.2f,soft);return c.Saves+t*(d<0f?1.3f*d:.6f*Math.Min(d,.5f));}
  // bold 0-1: the driver's nature; behind 0 (first) - 1 (last); wet 0-1; damage 0-1; roll 0-1: luck
  public static bool Take(float worth,float bold,float behind,float wet,float damage,float roll){float needs=Mathf.Lerp(2f,.5f,Mathf.Clamp01(bold+.2f*behind))+1.2f*wet+1.5f*damage;return worth>.15f&&roll<Mathf.Clamp01((worth-needs)/1.5f+.5f);}
 }
 // Finds them: a pure search over a way's points, a piece at a time. Rough first (every 4th point in and out, its time by the
 // fewest sums that tell), then the best few put right point by point.
 public sealed class CutSearch {
  public const float Cell=3f,MinSave=.8f,Room=3f,Free=8f,MaxGrass=260f,MaxRoad=640f,Steep=.24f,Hump=.16f,Across=.24f,Gate=22f,Apart=40f;public const int Most=8,MostCells=60000;
  readonly float Lat,Brk,Acc,Top,Soft,SoftTop;const float Kerb=.15f; // the car it reckons with
  public readonly List<Cut> Found=new List<Cut>();public int Looked,Cells,Timed;public bool Done;
  readonly float[] X,Y,Z,DX,DZ,S,K,V,T,gates;readonly int n;readonly ICutLand land;readonly Func<int,bool> ok;
  readonly Dictionary<long,int> index=new Dictionary<long,int>();readonly List<byte> what=new List<byte>();readonly List<float> high=new List<float>();
  readonly List<Cut> all=new List<Cut>();int i=6,b_=0,stage,fine;Cut trying;float gate;
  readonly float[] px=new float[80],pz=new float[80],py=new float[80];readonly byte[] pw=new byte[80];readonly float[] s_=new float[160],k_=new float[160],g_=new float[160],v_=new float[160],ax=new float[160],az=new float[160];
  public CutSearch(Vector3[] c,Vector3[] d,float[] s,float[] k,int count,ICutLand l,float[] gates,Func<int,bool> ok,CutCar car){Lat=car.Lat;Brk=car.Brk;Acc=car.Acc;Top=car.Top;Soft=car.Soft;SoftTop=car.SoftTop;n=count;S=s;K=k;land=l;this.gates=gates;this.ok=ok;X=new float[n];Y=new float[n];Z=new float[n];DX=new float[n];DZ=new float[n];V=new float[n];T=new float[n];
   for(int q=0;q<n;q++){X[q]=c[q].x;Y[q]=c[q].y;Z[q]=c[q].z;DX[q]=d[q].x;DZ[q]=d[q].z;V[q]=Math.Min(Top,(float)Math.Sqrt(Lat/Math.Max(1e-4f,Math.Abs(k[q]))));}
   for(int q=n-2;q>=0;q--)V[q]=Math.Min(V[q],(float)Math.Sqrt(V[q+1]*V[q+1]+2f*Brk*(s[q+1]-s[q])));
   for(int q=1;q<n;q++){V[q]=Math.Min(V[q],(float)Math.Sqrt(V[q-1]*V[q-1]+2f*Acc*(s[q]-s[q-1])));T[q]=T[q-1]+(s[q]-s[q-1])*2f/Math.Max(1f,V[q]+V[q-1]);}}
  byte Look(float x,float z,out float y){int cx=(int)Math.Floor(x/Cell),cz=(int)Math.Floor(z/Cell);long key=((long)cx<<32)^(uint)cz;int at;if(!index.TryGetValue(key,out at)){Cells++;float h;byte b=land.At((cx+.5f)*Cell,(cz+.5f)*Cell,out h);at=what.Count;index[key]=at;what.Add(b);high.Add(h);}y=high[at];return what[at];}
  // A small piece more of it (at most one way across tried); false: done.
  public bool Work(){if(Done)return false;
   if(stage==0){
    if(b_==0){if(i>=n-12||Cells>MostCells){all.Sort((x,y)=>y.Saves.CompareTo(x.Saves));stage=1;return true;}if(ok!=null&&!ok(i)){i+=4;return true;}gate=1e9f;if(gates!=null)for(int q=0;q<gates.Length;q++)if(gates[q]>S[i]-8f){gate=gates[q];break;}b_=i+8;} /* (never past a checkpoint) */
    for(int tries=0;tries<24;tries++){int b=b_;if(b>=n-6||S[b]-S[i]>MaxRoad||S[b]>gate-Gate){i+=4;b_=0;return true;}b_+=4;if(!Worth(i,b))continue;Cut c=Try(i,b,.36f,false);if(c!=null)all.Add(c);return true;}
    return true;}
   // the best of what does not overlap, put right: its two ends moved a point or two, other shapes
   if(trying==null){while(all.Count>0&&!Free_(all[0]))all.RemoveAt(0);if(all.Count==0||Found.Count>=Most){Done=true;return false;}trying=all[0];all.RemoveAt(0);fine=0;return true;}
   if(fine<27){int da=fine%3-1,db=fine/3%3-1;float hand=fine/9==0?.28f:fine/9==1?.36f:.46f;fine++;int a=trying.From+da*2,b=trying.To+db*2;if(a>4&&b<n-6&&b>a+6&&S[b]<GateAfter(S[a])-Gate&&(ok==null||ok(a)&&ok(b))){Cut c=Try(a,b,hand,false);if(c!=null&&c.Saves>trying.Saves)better=better==null||c.Saves>better.Saves?c:better;}return true;}
   Cut best=better??trying;better=null;trying=null;if(!Free_(best))return true;best=Try(best.From,best.To,best.Hand,true);if(best!=null&&best.Saves>=MinSave){best.Id=Found.Count;Widths(best);Found.Add(best);}return true;}
  Cut better;float GateAfter(float s){if(gates!=null)for(int q=0;q<gates.Length;q++)if(gates[q]>s-8f)return gates[q];return 1e9f;}
  bool Free_(Cut c){for(int q=0;q<Found.Count;q++)if(S[c.From]<S[Found[q].To]+Apart&&S[c.To]>S[Found[q].From]-Apart)return false;return true;}
  bool Worth(int a,int b){float arc=S[b]-S[a],dx=X[b]-X[a],dz=Z[b]-Z[a],ch=(float)Math.Sqrt(dx*dx+dz*dz);if(ch>arc*.92f||ch<14f||arc-ch<8f||ch>MaxGrass||T[b]-T[a]-ch/(SoftTop+2f)<MinSave)return false;
   if(ok!=null&&!ok(b))return false;float ca=(dx*DX[a]+dz*DZ[a])/ch,cb=(dx*DX[b]+dz*DZ[b])/ch;if(ca<.25f||cb<.25f)return false; /* (no sharper off the road, or onto it, than 75 degrees) */
   float y;Looked++;for(float q=.25f;q<.8f;q+=.25f)if(ch>50f&&Look(X[a]+dx*q,Z[a]+dz*q,out y)==2)return false;return true;}
  Cut Try(int a,int b,float hand,bool keep){float dx=X[b]-X[a],dz=Z[b]-Z[a],ch=(float)Math.Sqrt(dx*dx+dz*dz),h=ch*hand,x1=X[a]+DX[a]*h,z1=Z[a]+DZ[a]*h,x2=X[b]-DX[b]*h,z2=Z[b]-DZ[b]*h;int m=Math.Min(78,Math.Max(4,(int)Math.Ceiling(ch*1.06f/4f)));
   // (from the middle outwards: that is where the buildings are)
   for(int q=0;q<=m;q++){float t=q/(float)m,u=1f-t,A=u*u*u,B=3f*u*u*t,C=3f*u*t*t,D=t*t*t;px[q]=X[a]*A+x1*B+x2*C+X[b]*D;pz[q]=Z[a]*A+z1*B+z2*C+Z[b]*D;}return Rate(a,b,m,hand,keep);}
  // The way in px, pz (m pieces) from point a of the course to point b: may a car go there, and what does it save? (null: no)
  Cut Rate(int a,int b,int m,float hand,bool keep){
   float worst=0f,len=0f;int soft=0;for(int e=0;e<=m;e++){int q=(e*7)%(m+1);if((m+1)%7==0)q=e;float ex=px[Math.Min(m,q+1)]-px[Math.Max(0,q-1)],ez=pz[Math.Min(m,q+1)]-pz[Math.Max(0,q-1)],l=(float)Math.Sqrt(ex*ex+ez*ez);if(l<.01f)return null;ex/=l;ez/=l;float y,yl,yr;byte o=Look(px[q],pz[q],out y);if(o==2||Look(px[q]-ez*Room,pz[q]+ex*Room,out yl)==2||Look(px[q]+ez*Room,pz[q]-ex*Room,out yr)==2)return null;if(Math.Abs(yl-yr)>Across*2f*Room)return null;pw[q]=o;py[q]=y;if(o==0)soft++;}
   if(soft<2)return null;py[0]=Y[a];py[m]=Y[b];float g0=0f;for(int q=1;q<=m;q++){float ex=px[q]-px[q-1],ez=pz[q]-pz[q-1],run=(float)Math.Sqrt(ex*ex+ez*ez),g=(py[q]-py[q-1])/Math.Max(.5f,run);if(Math.Abs(g)>Steep||q>1&&Math.Abs(g-g0)>Hump)return null;g0=g;worst=Math.Max(worst,Math.Abs(g));len+=run;}
   // its time against the road's, from 100 m before it to 120 m after
   Timed++;int ia=Math.Max(0,a-25),ib=Math.Min(n-1,b+30),N=0;for(int q=ia;q<a;q++){ax[N]=X[q];az[N]=Z[q];g_[N]=1f;k_[N]=Math.Abs(K[q]);N++;}int c0=N;for(int q=0;q<=m;q++){ax[N]=px[q];az[N]=pz[q];g_[N]=pw[q]==1?1f:Soft;N++;}int c1=N-1;for(int q=b+1;q<=ib;q++){ax[N]=X[q];az[N]=Z[q];g_[N]=1f;k_[N]=Math.Abs(K[q]);N++;}
   int kerbs=0;s_[0]=0f;for(int q=1;q<N;q++){float ex=ax[q]-ax[q-1],ez=az[q]-az[q-1];s_[q]=s_[q-1]+(float)Math.Sqrt(ex*ex+ez*ez);if(g_[q]!=g_[q-1])kerbs++;}
   for(int q=Math.Max(1,c0-1);q<=Math.Min(N-2,c1+1);q++)k_[q]=Math.Abs(Bend(Math.Max(0,q-2),q,Math.Min(N-1,q+2)))*.7f; /* (the line inside is about a third gentler than the middle of it) */
   for(int q=0;q<N;q++)v_[q]=Math.Min(g_[q]<1f?SoftTop:Top,(float)Math.Sqrt(Lat*g_[q]/Math.Max(1e-4f,k_[q])));v_[N-1]=Math.Min(v_[N-1],V[ib]);for(int q=N-2;q>=0;q--)v_[q]=Math.Min(v_[q],(float)Math.Sqrt(v_[q+1]*v_[q+1]+2f*Brk*g_[q]*(s_[q+1]-s_[q])));
   v_[0]=Math.Min(v_[0],V[ia]);float time=kerbs*Kerb;for(int q=1;q<N;q++){v_[q]=Math.Min(v_[q],(float)Math.Sqrt(v_[q-1]*v_[q-1]+2f*Acc*(.4f+.6f*g_[q])*(s_[q]-s_[q-1])));time+=(s_[q]-s_[q-1])*2f/Math.Max(1f,v_[q]+v_[q-1]);}
   float save=T[ib]-T[ia]-time-(V[ib]-v_[N-1])*.1f;if(save<MinSave*.6f)return null;Cut r=new Cut{From=a,To=b,Hand=hand,Length=len,Main=S[b]-S[a],Saves=save,Worst=worst};
   if(keep){r.P=new Vector3[m+1];r.What=new byte[m+1];for(int q=0;q<=m;q++){r.P[q]=new Vector3(px[q],py[q],pz[q]);r.What[q]=pw[q];}}return r;}
  float Aside(int i,Vector3 p){float x=p.x-X[i],z=p.z-Z[i];return Math.Abs(x*DZ[i]-z*DX[i]);}
  // A way somebody drove (RaceLearn): from where he left the course to where he came back, checked by the same rules. null: not for others.
  public Cut Driven(float sFrom,float sTo,Vector3[] way){if(way==null||way.Length<3)return null;int a=0,b=0;while(a<n-1&&S[a+1]<=sFrom)a++;b=a;while(b<n-1&&S[b]<sTo)b++;
   float off=Aside(a,way[0]),on=Aside(b,way[way.Length-1]);while(a>0&&S[a]>sFrom-8f-off*2.2f)a--;while(b<n-1&&S[b]<sTo+8f+on*2.2f)b++; /* (he turned off, and is straight again, some way before and after) */
   if(a<5||b>=n-6||b-a<4||S[b]-S[a]>MaxRoad*1.5f||S[b]>GateAfter(S[a])-6f||ok!=null&&(!ok(a)||!ok(b)))return null;
   List<Vector3> p=new List<Vector3>{new Vector3(X[a],0f,Z[a])};foreach(Vector3 v in way)p.Add(new Vector3(v.x,0f,v.z));p.Add(new Vector3(X[b],0f,Z[b]));
   for(int pass=0;pass<6;pass++)for(int q=1;q<p.Count-1;q++)p[q]=(p[q-1]+p[q]*2f+p[q+1])*.25f; /* (the wobbles of a hand on the wheel) */
   float len=0f;for(int q=1;q<p.Count;q++)len+=(p[q]-p[q-1]).magnitude;int m=(int)Math.Ceiling(len/4f);if(m<4||m>78)return null;float at=0f;int i=0;for(int q=0;q<=m;q++){float want=len*q/m;while(i<p.Count-2&&at+(p[i+1]-p[i]).magnitude<want){at+=(p[i+1]-p[i]).magnitude;i++;}Vector3 v=Vector3.Lerp(p[i],p[i+1],(want-at)/Math.Max(.01f,(p[i+1]-p[i]).magnitude));px[q]=v.x;pz[q]=v.z;}
   float ax_=px[1]-px[0],az_=pz[1]-pz[0],bx=px[m]-px[m-1],bz=pz[m]-pz[m-1];if(ax_*DX[a]+az_*DZ[a]<.2f*Math.Sqrt(ax_*ax_+az_*az_)||bx*DX[b]+bz*DZ[b]<.2f*Math.Sqrt(bx*bx+bz*bz))return null;
   Cut c=Rate(a,b,m,0f,true);if(c!=null)Widths(c);return c;}
  float Bend(int a,int b,int c){float ux=ax[b]-ax[a],uz=az[b]-az[a],vx=ax[c]-ax[b],vz=az[c]-az[b],wx=ax[c]-ax[a],wz=az[c]-az[a],l=(ux*ux+uz*uz)*(vx*vx+vz*vz)*(wx*wx+wz*wz);return l<1e-4f?0f:2f*(uz*vx-ux*vz)/(float)Math.Sqrt(l);}
  void Widths(Cut c){int m=c.P.Length;c.L=new float[m];c.R=new float[m];c.WL=new float[m];c.WR=new float[m];for(int q=0;q<m;q++){Vector3 d=c.P[Math.Min(m-1,q+1)]-c.P[Math.Max(0,q-1)];d.y=0f;d.Normalize();for(int side=-1;side<=1;side+=2){float o=Room,y;for(;o<14f;o+=1.5f){if(Look(c.P[q].x+side*d.z*(o+1.5f),c.P[q].z-side*d.x*(o+1.5f),out y)==2||Math.Abs(y-c.P[q].y)>.3f*(o+1.5f))break;}if(side<0){c.WL[q]=o;c.L[q]=Math.Min(o,Free);}else{c.WR[q]=o;c.R[q]=Math.Min(o,Free);}}}}
 }
 // Racer mode: the same shortcut as a short line of its own (RmLine), every 4 m a point, solved here.
 public static class CutLine {
  public const float Before=130f,After=240f;
  public static RmLine Window(RmLine k,Cut c,float softGrip){Job j=Start(k,c,softGrip);if(j==null)return null;while(j.Work()){}return j.L;}
  public sealed class Job {public RmLine L;internal float[] Lo,Hi;int done; // a small piece at a time (about half a millisecond); false: ready
   public bool Work(){if(L.Ready>=L.N)return false;if(done<120){RaceCourse.MinCurvature(L.C,L.R,Lo,Hi,L.O,false,6,.1f,1.7f);done+=6;return true;}Bends(L,L.O,L.K);Bends(L,null,L.KC);Array.Copy(L.O,L.O2,L.N);Array.Copy(L.K,L.K2,L.N);L.Ready=L.N;L.Version=1;return false;}}
  public static Job Start(RmLine k,Cut c,float softGrip){int ia=k.Piece(Math.Max(0f,k.S[c.From]-Before)),ib=Math.Min(k.N-1,k.Piece(k.S[c.To]+After)+1);
   List<Vector3> p=new List<Vector3>();List<int> of=new List<int>();List<float> cu=new List<float>();for(int i=ia;i<c.From;i++){p.Add(k.C[i]);of.Add(i);cu.Add(-1f);}for(int q=0;q<c.P.Length;q++){p.Add(c.P[q]);of.Add(q==0?c.From:c.To);cu.Add(q);}for(int i=c.To+1;i<=ib;i++){p.Add(k.C[i]);of.Add(i);cu.Add(-1f);}
   // evenly spaced
   List<Vector3> e=new List<Vector3>{p[0]};List<int> eo=new List<int>{of[0]};List<float> ec=new List<float>{cu[0]};float left=RmLine.Step,cin=0f,cout=0f,run=0f;for(int i=0;i+1<p.Count;i++){float l=(p[i+1]-p[i]).magnitude,at=0f;if(cu[i]==0f)cin=run;if(cu[i]==c.P.Length-1)cout=run;run+=l;
     while(l-at>=left){at+=left;left=RmLine.Step;float t=at/Math.Max(.01f,l);e.Add(Vector3.Lerp(p[i],p[i+1],t));eo.Add(t<.5f?of[i]:of[i+1]);ec.Add(cu[i]>=0f&&cu[i+1]>=0f?cu[i]+t:-1f);}left-=l-at;}
   int n=e.Count;if(n<12)return null;RmLine o=new RmLine{C=e.ToArray(),R=new Vector3[n],S=new float[n],Lo=new float[n],Hi=new float[n],O=new float[n],K=new float[n],KC=new float[n],O2=new float[n],K2=new float[n],Keep=new float[n],Crest=new float[n],Verge=new float[n],G=new float[n],CutFrom=k};
   Vector3 lr=Vector3.right;for(int i=0;i<n;i++){Vector3 d=o.C[Math.Min(n-1,i+1)]-o.C[Math.Max(0,i-1)];float m=Mathf.Sqrt(d.x*d.x+d.z*d.z);if(m>.01f)lr=new Vector3(d.z/m,0f,-d.x/m);o.R[i]=lr;if(i>0)o.S[i]=o.S[i-1]+(o.C[i]-o.C[i-1]).magnitude;}o.Length=o.S[n-1];o.CutIn=cin;o.CutOut=cout;
   float[] lo=new float[n],hi=new float[n];for(int i=0;i<n;i++){int j=eo[i];if(ec[i]>=0f){int q=Math.Min(c.P.Length-1,(int)(ec[i]+.5f));o.Lo[i]=-(c.L[q]-RmLine.Car);o.Hi[i]=c.R[q]-RmLine.Car;o.G[i]=c.What[q]==0?softGrip:1f;o.Crest[i]=Hump(o.C,i);lo[i]=o.Lo[i];hi[i]=o.Hi[i];o.O[i]=0f;}
     else{o.Lo[i]=k.Lo[j];o.Hi[i]=k.Hi[j];o.G[i]=1f;o.Crest[i]=k.Crest[j];o.Verge[i]=k.Verge[j];o.O[i]=k.O[j];float away=o.S[i]<cin?cin-o.S[i]:o.S[i]-cout,room=12f*Mathf.Clamp01(1f-(away-20f)/70f);lo[i]=Math.Max(k.Lo[j],k.O[j]-room);hi[i]=Math.Min(k.Hi[j],k.O[j]+room);}
     if(lo[i]>hi[i])lo[i]=hi[i]=o.O[i];o.Keep[i]=ec[i]>=0f?0f:k.Keep[j];}
   o.KnotS=new[]{0f,cin,cout,o.Length};o.KnotMain=new[]{k.S[ia],k.S[c.From],k.S[c.To],k.S[ib]};if(k.Gate!=null){o.Gate=new float[k.Gate.Length];for(int q=0;q<o.Gate.Length;q++)o.Gate[q]=Map(o.KnotMain,o.KnotS,k.Gate[q]);}return new Job{L=o,Lo=lo,Hi=hi};}
  static float Hump(Vector3[] c,int i){if(i<2||i>c.Length-3)return 999f;float up=(2f*c[i].y-c[i-2].y-c[i+2].y)/(4f*RmLine.Step*RmLine.Step);return up<.004f?999f:Mathf.Sqrt(RmMath.G*1.5f/up)*1.1f;}
  // From one measure to the other by the knots; outside them metre for metre.
  public static float Map(float[] a,float[] b,float s){int l=a.Length-1;if(s<=a[0])return b[0]+s-a[0];if(s>=a[l])return b[l]+s-a[l];for(int i=0;i<l;i++)if(s<a[i+1])return Mathf.Lerp(b[i],b[i+1],(s-a[i])/Math.Max(.01f,a[i+1]-a[i]));return s;}
  static void Bends(RmLine l,float[] off,float[] into){int n=l.N;float[] raw=new float[n];for(int i=1;i<n-1;i++)raw[i]=RaceCourse.Curvature(At(l,off,i-1),At(l,off,i),At(l,off,i+1));for(int i=1;i<n-1;i++)into[i]=((i>1?raw[i-1]:0f)+2f*raw[i]+(i<n-2?raw[i+1]:0f))*.25f;}
  static Vector3 At(RmLine l,float[] off,int i){return off==null?l.C[i]:l.C[i]+l.R[i]*off[i];}
 }
 public sealed partial class RaceCourse {
  public bool[] Soft;public RaceCourse CutFrom;public float CutIn,CutOut;public Cut Way;public int LapOf; // CutFrom: the course this is a shortcut of (null: a course); CutIn..CutOut: where on this window the shortcut starts and ends
  public const float CutBefore=130f,CutAfter=240f;
  float[] cutLo,cutHi;int cutDone; // while its line is being worked out
  public static RaceCourse Window(RaceCourse k,Cut c,Func<float,float,float> terrain){RaceCourse w=WindowStart(k,c,terrain);while(w.WindowWork()){}return w;}
  // A small piece more of its line (about half a millisecond); false: it is ready to be driven.
  public bool WindowWork(){if(Ready)return false;if(cutDone<120){MinCurvature(C,R,cutLo,cutHi,O,false,6,.2f,1.7f);cutDone+=6;return true;}cutLo=cutHi=null;int N=Count;float[] K=new float[N];
   for(int q=0;q<N;q++)K[q]=Curvature(P_(C,R,O,Math.Max(0,q-2)),P_(C,R,O,q),P_(C,R,O,Math.Min(N-1,q+2)));float[] k2=new float[N];for(int q=0;q<N;q++)k2[q]=(K[Math.Max(0,q-1)]+K[q]+K[Math.Min(N-1,q+1)])/3f;this.K=k2;Ready=true;return false;}
  public static RaceCourse WindowStart(RaceCourse k,Cut c,Func<float,float,float> terrain){
   int up=k.Closed&&k.S[c.From]<CutBefore+100f&&k.Count>=2*k.LapPoints?k.LapPoints:0,from=c.From+up,to=c.To+up; /* (near the start line: measured a lap further on, where there is road before it) */
   int ia=k.At(0,k.S[from]-CutBefore),ib=Math.Min(k.Count-1,k.At(to,k.S[to]+CutAfter)),m=c.P.Length,N=(from-ia)+m+(ib-to);RaceCourse w=new RaceCourse();w.Way=c;w.LapOf=up>0?1:0;w.Name=k.Name;w.NoMemory=true;w.CutFrom=k;w.LeftHand=k.LeftHand;w.Paint=k.Paint;w.Rails=k.Rails;w.Wear=k.Wear;w.Terrain=terrain??k.Terrain;w.Legal=k.Legal;w.TrapS=float.MaxValue;
   Vector3[] C=new Vector3[N],D=new Vector3[N],R=new Vector3[N];float[] S=new float[N],Lo=new float[N],Hi=new float[N],P=new float[N],W=new float[N],WL=new float[N],WR=new float[N],O=new float[N],K=new float[N],G=new float[N];int[] of=new int[N];int z=0;
   for(int q=ia;q<from;q++)of[z++]=q;int c0=z;for(int q=0;q<m;q++)of[z++]=-1-q;int c1=z-1;for(int q=to+1;q<=ib;q++)of[z++]=q;
   w.Tunnel=new bool[N];w.Raised=new bool[N];w.Deck=new bool[N];w.Dirt=new bool[N];w.Soft=new bool[N];w.Seg=new ushort[N];w.Side=new byte[N];w.SegDir=new sbyte[N];w.Polish=new float[N];float[] llo=new float[N],lhi=new float[N];
   for(int q=0;q<N;q++){int i=of[q];if(i>=0){C[q]=k.C[i];Lo[q]=k.Lo[i];Hi[q]=k.Hi[i];P[q]=k.Pave[i];W[q]=k.Wall[i];WL[q]=k.WallL[i];WR[q]=k.WallR[i];O[q]=k.O[i];w.Tunnel[q]=k.Tunnel[i];w.Raised[q]=k.Raised[i];w.Deck[q]=k.Deck[i];w.Dirt[q]=k.Dirt[i];w.Seg[q]=k.Seg[i];w.Side[q]=k.Side[i];w.SegDir[q]=k.SegDir[i];w.Polish[q]=k.Polish[i];}
    else{int e=-1-i;C[q]=c.P[e];float t=e/(float)(m-1);P[q]=Math.Min(c.L[e],c.R[e]);Lo[q]=-(c.L[e]-CarHalf);Hi[q]=c.R[e]-CarHalf;W[q]=P[q]+Kerb;WL[q]=c.WL[e]+.6f;WR[q]=c.WR[e]+.6f;O[q]=Mathf.Clamp(Mathf.Lerp(k.O[c.From],0f,e/6f),Lo[q],Hi[q]);w.Soft[q]=c.What[e]==0;w.Side[q]=SideVerge;if(e==0||e==m-1){int r=e==0?c.From:c.To;P[q]=k.Pave[r];Lo[q]=k.Lo[r];Hi[q]=k.Hi[r];W[q]=k.Wall[r];WL[q]=k.WallL[r];WR[q]=k.WallR[r];O[q]=k.O[r];w.Soft[q]=false;}}}
   for(int q=0;q<N;q++){Vector3 d=C[Math.Min(N-1,q+1)]-C[Math.Max(0,q-1)];d.y=0f;D[q]=d.sqrMagnitude>.01f?d.normalized:q>0?D[q-1]:Vector3.forward;R[q]=new Vector3(D[q].z,0f,-D[q].x);if(q>0)S[q]=S[q-1]+Flat(C[q]-C[q-1]);}
   for(int q=0;q<N;q++){float away=q<c0?S[c0]-S[q]:q>c1?S[q]-S[c1]:0f,h=Math.Max(.2f,P[q]-CarHalf),room=away<=0f?99f:12f*Mathf.Clamp01(1f-(away-20f)/70f);llo[q]=Math.Max(Math.Max(Lo[q],away<=0f?Lo[q]:-h),O[q]-room);lhi[q]=Math.Min(Math.Min(Hi[q],away<=0f?Hi[q]:h),O[q]+room);if(llo[q]>lhi[q])llo[q]=lhi[q]=O[q];}
   llo[1]=lhi[1]=O[1];llo[N-2]=lhi[N-2]=O[N-2];w.cutLo=llo;w.cutHi=lhi;
   for(int q=0;q<N;q++){int a=Math.Max(0,q-1),b=Math.Min(N-1,q+1);float run=S[b]-S[a];G[q]=run>.5f?Mathf.Clamp((C[b].y-C[a].y)/run,-MaxGrade,MaxGrade):0f;}
   w.C=C;w.D=D;w.R=R;w.S=S;w.Lo=Lo;w.Hi=Hi;w.Pave=P;w.Wall=W;w.WallL=WL;w.WallR=WR;w.O=O;w.K=K;w.Grade=G;w.Count=w.LapPoints=N;w.LapLength=S[N-1];w.Dip=new float[N];w.Dry=new float[N];w.CutIn=S[c0];w.CutOut=S[c1];
   w.KnotS=new[]{0f,S[c0],S[c1],S[N-1]};w.KnotMain=new[]{k.S[ia],k.S[from],k.S[to],k.S[ib]};w.Checkpoints=new float[k.Checkpoints.Length];for(int q=0;q<k.Checkpoints.Length;q++)w.Checkpoints[q]=w.FromMain(k.Checkpoints[q]);if(k.FinishAt<1e8f)w.FinishAt=w.FromMain(k.FinishAt);w.Laps=k.Laps;return w;}
  // The same window on another lap (0 the first): only its measures differ.
  public RaceCourse OnLap(int lap){if(CutFrom==null||lap==LapOf)return this;RaceCourse w=(RaceCourse)MemberwiseClone();float d=(lap-LapOf)*CutFrom.LapLength;w.LapOf=lap;w.KnotMain=(float[])KnotMain.Clone();for(int q=0;q<w.KnotMain.Length;q++)w.KnotMain[q]+=d;
   w.Checkpoints=new float[CutFrom.Checkpoints.Length];for(int q=0;q<w.Checkpoints.Length;q++)w.Checkpoints[q]=w.FromMain(CutFrom.Checkpoints[q]);w.FinishAt=CutFrom.FinishAt<1e8f?w.FromMain(CutFrom.FinishAt):CutFrom.FinishAt;return w;}
  static Vector3 P_(Vector3[] c,Vector3[] r,float[] o,int i){return c[i]+r[i]*o[i];}
  public float FromMain(float s){int l=KnotMain.Length-1;if(s<=KnotMain[0])return s-KnotMain[0];if(s>=KnotMain[l])return KnotS[l]+s-KnotMain[l];for(int i=0;i<l;i++)if(s<KnotMain[i+1])return Mathf.Lerp(KnotS[i],KnotS[i+1],(s-KnotMain[i])/Math.Max(.01f,KnotMain[i+1]-KnotMain[i]));return s;}
 }
}
