using System;
using System.Collections.Generic;
using UnityEngine;
namespace CitiesStreetRacing {
 // Racer mode: the solid shape of a building or a big object, from its own model (its triangles): the steep ones are
 // walls, the flat ones can be driven on (a ramp, a car park's deck, a roof after a jump). No engine calls.
 public sealed class RmShape {
  public const float Cell=4f,Step=.45f;
  readonly Vector3[] v;readonly int[] walls,floors;readonly Vector2[] wallN; // triangles as triples; the walls' directions
  readonly List<int>[] wallAt,floorAt;readonly int nx,nz;public readonly Vector3 Min,Max;int stamp;readonly int[] seen;
  public int Walls{get{return walls.Length/3;}}public int Floors{get{return floors.Length/3;}}
  public float Radius{get{float x=Math.Max(Math.Abs(Min.x),Math.Abs(Max.x)),z=Math.Max(Math.Abs(Min.z),Math.Abs(Max.z));return Mathf.Sqrt(x*x+z*z);}}
  public RmShape(Vector3[] verts,int[] tris){v=verts;List<int> w=new List<int>(),f=new List<int>();List<Vector2> wn=new List<Vector2>();Vector3 lo=Vector3.one*1e6f,hi=-lo;
   for(int i=0;i+2<tris.Length;i+=3){int a=tris[i],b=tris[i+1],c=tris[i+2];if(a<0||b<0||c<0||a>=v.Length||b>=v.Length||c>=v.Length)continue;Vector3 n=Vector3.Cross(v[b]-v[a],v[c]-v[a]);float m=n.magnitude;if(!(m>1e-5f))continue;n/=m;
    if(Math.Abs(n.y)>.72f){if(n.y>0f){f.Add(a);f.Add(b);f.Add(c);}else{f.Add(a);f.Add(c);f.Add(b);}}else{w.Add(a);w.Add(b);w.Add(c);Vector2 h=new Vector2(n.x,n.z);wn.Add(h/h.magnitude);}
    lo=Vector3.Min(lo,Vector3.Min(v[a],Vector3.Min(v[b],v[c])));hi=Vector3.Max(hi,Vector3.Max(v[a],Vector3.Max(v[b],v[c])));}
   if(lo.x>hi.x)lo=hi=Vector3.zero;Min=lo;Max=hi;walls=w.ToArray();floors=f.ToArray();wallN=wn.ToArray();seen=new int[Math.Max(1,walls.Length/3)];
   nx=Mathf.Clamp(Mathf.CeilToInt((hi.x-lo.x)/Cell),1,128);nz=Mathf.Clamp(Mathf.CeilToInt((hi.z-lo.z)/Cell),1,128);wallAt=new List<int>[nx*nz];floorAt=new List<int>[nx*nz];
   Bin(walls,wallAt);Bin(floors,floorAt);}
  int X(float x){return Mathf.Clamp((int)((x-Min.x)/Math.Max(.01f,Max.x-Min.x)*nx),0,nx-1);}
  int Z(float z){return Mathf.Clamp((int)((z-Min.z)/Math.Max(.01f,Max.z-Min.z)*nz),0,nz-1);}
  void Bin(int[] t,List<int>[] at){for(int i=0;i<t.Length;i+=3){Vector3 a=v[t[i]],b=v[t[i+1]],c=v[t[i+2]];int x0=X(Math.Min(a.x,Math.Min(b.x,c.x))),x1=X(Math.Max(a.x,Math.Max(b.x,c.x))),z0=Z(Math.Min(a.z,Math.Min(b.z,c.z))),z1=Z(Math.Max(a.z,Math.Max(b.z,c.z)));
    for(int z=z0;z<=z1;z++)for(int x=x0;x<=x1;x++){int k=z*nx+x;if(at[k]==null)at[k]=new List<int>();at[k].Add(i);}}}
  bool Off(float x0,float x1,float z0,float z1){return x1<Min.x||x0>Max.x||z1<Min.z||z0>Max.z;}

  // Every stretch of wall between the heights y0 and y1 that the box meets (all in the model's own space).
  public void Touch(RmBox box,float y0,float y1,List<RmContact> hits){if(walls.Length==0||y0>Max.y||y1<Min.y)return;float ex=box.Span(Vector2.right),ez=box.Span(Vector2.up),bx0=box.C.x-ex,bx1=box.C.x+ex,bz0=box.C.y-ez,bz1=box.C.y+ez;if(Off(bx0,bx1,bz0,bz1))return;
   if(++stamp==0)stamp=1;float mid=(y0+y1)*.5f;
   for(int z=Z(bz0);z<=Z(bz1);z++)for(int x=X(bx0);x<=X(bx1);x++){List<int> l=wallAt[z*nx+x];if(l==null)continue;
    for(int q=0;q<l.Count;q++){int i=l[q],id=i/3;if(seen[id]==stamp)continue;seen[id]=stamp;Vector3 a=v[walls[i]],b=v[walls[i+1]],c=v[walls[i+2]];float lo=Math.Min(a.y,Math.Min(b.y,c.y)),hi=Math.Max(a.y,Math.Max(b.y,c.y));if(hi<=y0||lo>=y1)continue;
     if(Math.Max(a.x,Math.Max(b.x,c.x))<bx0||Math.Min(a.x,Math.Min(b.x,c.x))>bx1||Math.Max(a.z,Math.Max(b.z,c.z))<bz0||Math.Min(a.z,Math.Min(b.z,c.z))>bz1)continue;
     Vector2 p,r;RmContact h;bool cut=false;if(Slice(a,b,c,Math.Max(y0,lo+.01f),out p,out r)){cut=true;if(box.Wall(p,r,out h)){hits.Add(h);continue;}}
     if(Slice(a,b,c,Mathf.Clamp(mid,lo+.01f,hi-.01f),out p,out r)){cut=true;if(box.Wall(p,r,out h)){hits.Add(h);continue;}}
     if(!cut){Longest(a,b,c,out p,out r);if(box.Wall(p,r,out h))hits.Add(h);}}}}
  static bool Slice(Vector3 a,Vector3 b,Vector3 c,float y,out Vector2 p,out Vector2 q){p=q=Vector2.zero;int n=0;Edge(a,b,y,ref p,ref q,ref n);Edge(b,c,y,ref p,ref q,ref n);Edge(c,a,y,ref p,ref q,ref n);return n>=2&&(p-q).sqrMagnitude>1e-6f;}
  static void Edge(Vector3 a,Vector3 b,float y,ref Vector2 p,ref Vector2 q,ref int n){if((a.y<y)==(b.y<y))return;float t=(y-a.y)/(b.y-a.y);Vector2 m=new Vector2(a.x+(b.x-a.x)*t,a.z+(b.z-a.z)*t);if(n==0)p=m;else q=m;n++;}
  static void Longest(Vector3 a,Vector3 b,Vector3 c,out Vector2 p,out Vector2 q){Vector2 x=RmMath.Flat(a),y=RmMath.Flat(b),z=RmMath.Flat(c);float d=(x-y).sqrMagnitude,e=(y-z).sqrMagnitude,f=(z-x).sqrMagnitude;if(d>=e&&d>=f){p=x;q=y;}else if(e>=f){p=y;q=z;}else{p=z;q=x;}}

  // The highest surface at (x,z) that is no higher than yMax (NaN: none).
  public float Floor(float x,float z,float yMax){float best=float.NaN;if(floors.Length==0||x<Min.x||x>Max.x||z<Min.z||z>Max.z)return best;List<int> l=floorAt[Z(z)*nx+X(x)];if(l==null)return best;
   for(int q=0;q<l.Count;q++){int i=l[q];Vector3 a=v[floors[i]],b=v[floors[i+1]],c=v[floors[i+2]];float d=(b.z-c.z)*(a.x-c.x)+(c.x-b.x)*(a.z-c.z);if(Math.Abs(d)<1e-7f)continue;float s=((b.z-c.z)*(x-c.x)+(c.x-b.x)*(z-c.z))/d,t=((c.z-a.z)*(x-c.x)+(a.x-c.x)*(z-c.z))/d,u=1f-s-t;if(s<-.001f||t<-.001f||u<-.001f)continue;
    float y=a.y*s+b.y*t+c.y*u;if(y<=yMax&&(float.IsNaN(best)||y>best))best=y;}
   return best;}

  // What an object covers near the ground, in its own space (a street lamp's post, not the arm over the road).
  public static bool Foot(Vector3[] v,int[] tris,float y0,float y1,out Vector2 lo,out Vector2 hi){lo=Vector2.one*1e6f;hi=-lo;
   for(int i=0;i+2<tris.Length;i+=3){Vector3 a=v[tris[i]],b=v[tris[i+1]],c=v[tris[i+2]];if(Math.Max(a.y,Math.Max(b.y,c.y))<y0||Math.Min(a.y,Math.Min(b.y,c.y))>y1)continue;Side(a,b,y0,y1,ref lo,ref hi);Side(b,c,y0,y1,ref lo,ref hi);Side(c,a,y0,y1,ref lo,ref hi);}
   return lo.x<=hi.x;}
  static void Side(Vector3 a,Vector3 b,float y0,float y1,ref Vector2 lo,ref Vector2 hi){float t0=0f,t1=1f,d=b.y-a.y;if(Math.Abs(d)<1e-6f){if(a.y<y0||a.y>y1)return;}else{float s=(y0-a.y)/d,t=(y1-a.y)/d;if(s>t){float k=s;s=t;t=k;}t0=Math.Max(t0,s);t1=Math.Min(t1,t);if(t0>t1)return;}
   Vector2 p=RmMath.Flat(a+(b-a)*t0),q=RmMath.Flat(a+(b-a)*t1);lo=Vector2.Min(lo,Vector2.Min(p,q));hi=Vector2.Max(hi,Vector2.Max(p,q));}
 }

 // A stretch of road (one of the game's segments): its middle line, how wide, where the kerbs are, its rails.
 public sealed class RmRoad {
  public ushort Seg;public Vector3[] C;public float[] At,Bank,Sag;public float Half,Kerb,Sink;public bool Raised,Tunnel,Drive,Ground,Loose; /* (v28) Loose: gravel or dirt */ public static bool Soft; /* the same, of the place Under looked at last */ // Kerb: from the middle to the kerb; Sink: how far the carriageway lies below the pavement
  public bool[] RailL,RailR;public Vector2 Lo,Hi;public float Length;public float WallTop; // WallTop > 0: not a road but a wall this high
  public byte[] Bends; /* of each piece: 1 the road comes up sharply near there (a dip), 2 it drops away sharply (a brow) */public static byte Bent; /* the same, of the place Under looked at last */
  public bool Straight; // (v20.1: from above it is one line, and the map draws it as one)
  public void Bound(){Straight=true;{Vector2 a=RmMath.Flat(C[0]),d=RmMath.Flat(C[C.Length-1])-a;float l=d.magnitude;for(int i=1;i+1<C.Length&&Straight;i++){Vector2 q=RmMath.Flat(C[i])-a;Straight=l>.01f&&Math.Abs(q.x*d.y-q.y*d.x)<.6f*l;}}
   At=new float[C.Length];Lo=Vector2.one*1e9f;Hi=-Lo;for(int i=0;i<C.Length;i++){if(i>0)At[i]=At[i-1]+(C[i]-C[i-1]).magnitude;Vector2 p=RmMath.Flat(C[i]);Lo=Vector2.Min(Lo,p);Hi=Vector2.Max(Hi,p);}Length=At[C.Length-1];Vector2 m=Vector2.one*(Half+1f);Lo-=m;Hi+=m;Bending();
   flat=new float[(C.Length-1)*5];for(int i=0,j=0;i+1<C.Length;i++,j+=5){float dx=C[i+1].x-C[i].x,dz=C[i+1].z-C[i].z;flat[j]=C[i].x;flat[j+1]=C[i].z;flat[j+2]=dx;flat[j+3]=dz;flat[j+4]=dx*dx+dz*dz;}}
  float[] flat; /* its pieces seen from above, five numbers each, for Find: every wheel asks it in every step */
  // Where a car's nose, tail or floor could touch: within two metres of a sharp bend up or down. (Elsewhere its wheels are enough.)
  void Bending(){int n=C.Length-1;Bends=null;float[] len=new float[n],at=new float[n+1];byte[] own=new byte[n];bool any=false;for(int i=0;i<n;i++){len[i]=Math.Max(.05f,RmMath.Flat(C[i+1]-C[i]).magnitude);at[i+1]=at[i]+len[i];}
   for(int i=0;i<n;i++){float g=Sag!=null?Sag[i]:0f,k=2f*g/(len[i]*len[i]);if(len[i]>.2f){if(k<-.03f)own[i]|=1;if(k>.05f)own[i]|=2;} /* (how sharply it curves) */
    if(i+1<n){float turn=(C[i+2].y-C[i+1].y+(Sag!=null?Sag[i+1]:0f))/len[i+1]-(C[i+1].y-C[i].y-g)/len[i];byte b=(byte)(turn>.05f?1:turn<-.05f?2:0);own[i]|=b;own[i+1]|=b;}any|=own[i]!=0;}
   if(!any)return;Bends=new byte[n];for(int i=0;i<n;i++)for(int j=0;j<n;j++)if(at[j]<at[i+1]+2f&&at[j+1]>at[i]-2f)Bends[i]|=own[j];}
  // Where (x,z) is on it: how far along (0-1 of piece k), how far right of the middle.
  public bool Find(float x,float z,out int k,out float t,out float lat){k=0;t=0f;lat=0f;if(x<Lo.x||x>Hi.x||z<Lo.y||z>Hi.y)return false;float best=1e9f;
   float turn=0f;float[] q=flat;for(int i=0,j=0;j<q.Length;i++,j+=5){float l2=q[j+4];if(l2<1e-6f)continue;float ax=q[j],az=q[j+1],dx=q[j+2],dz=q[j+3],s=Mathf.Clamp01(((x-ax)*dx+(z-az)*dz)/l2),ex=x-ax-dx*s,ez=z-az-dz*s,d2=ex*ex+ez*ez;if(d2<best){best=d2;k=i;t=s;turn=ex*dz-ez*dx;}}
   if(best>Half*Half)return false;lat=Mathf.Sign(turn)*Mathf.Sqrt(best);return true;}
  public float Height(int k,float t,float lat,out bool lane){float y=Mathf.Lerp(C[k].y,C[k+1].y,t),a=Math.Abs(lat);if(Bank!=null)y+=lat*Mathf.Lerp(Bank[k],Bank[k+1],t);if(Sag!=null)y+=Sag[k]*t*(1f-t);lane=a<=Kerb;
   if(Sink==0f)return y;if(a<=Kerb-.15f)return y-Sink;return y-Sink*Mathf.Clamp01((Kerb+.15f-a)/.3f);}
  public Vector3 Side(int i){Vector3 d=i==0?C[1]-C[0]:i==C.Length-1?C[i]-C[i-1]:C[i+1]-C[i-1];d.y=0f;float m=d.magnitude;return m<1e-4f?Vector3.right:new Vector3(d.z/m,0f,-d.x/m);}
  // The rails (or tunnel walls, or a wall): the box against them, for a car at the road's height.
  public void Touch(RmBox box,float y0,float y1,List<RmContact> hits,object what){if(RailL==null)return;float ex=box.Reach;if(box.C.x+ex<Lo.x||box.C.x-ex>Hi.x||box.C.y+ex<Lo.y||box.C.y-ex>Hi.y)return;
   for(int i=0;i+1<C.Length;i++){if(!RailL[i]&&!RailR[i])continue;Vector3 a=C[i],b=C[i+1];float far=Half+ex+1f,mx=(a.x+b.x)*.5f-box.C.x,mz=(a.z+b.z)*.5f-box.C.y,l=(b-a).magnitude*.5f+far;if(mx*mx+mz*mz>l*l)continue;
    float y=(a.y+b.y)*.5f,top=WallTop>0f?WallTop:1.15f;if(y0>y+top||y1<y-.3f)continue;Vector3 sa=Side(i)*Half,sb=Side(i+1)*Half;RmContact c;
    if(RailL[i]&&box.Wall(RmMath.Flat(a-sa),RmMath.Flat(b-sb),out c)){c.What=what;c.Y=y+.6f;hits.Add(c);}
    if(RailR[i]&&box.Wall(RmMath.Flat(a+sa),RmMath.Flat(b+sb),out c)){c.What=what;c.Y=y+.6f;hits.Add(c);}}}

  // As the game draws it: between the corners of its ends (l: its left edge, r: its right edge, as Beziers), level from there to the nodes.
  // rows: where along it (0-1) the road's own model has its cross-rows: only those lie on the curve, and between two of them the drawn road is
  // straight: on a steep street up to a hand's breadth off the curve. (null: as most of the game's roads have them.) A straight stretch needs few points,
  // and sag: how far it bulges above or hangs below the straight piece between two of them (four times as much: Height).
  public static Vector3[] Deck(Vector3 from,Vector3 to,Vector3[] l,Vector3[] r,float[] rows,out float[] bank,out float[] sag){
   Vector3 a=(l[0]+r[0])*.5f,b=(l[1]+r[1])*.5f,c=(l[2]+r[2])*.5f,d=(l[3]+r[3])*.5f;bool plain=Bow(a,b,c,d)<.05f;Vector3[] m;if(plain)m=Curve(a,b,c,d,4f);else{if(rows==null)rows=Even((r[0]-l[0]).sqrMagnitude>18f*18f?13:21);rows=Thin(a,b,c,d,l,r,rows);m=new Vector3[rows.Length];for(int i=0;i<m.Length;i++)m[i]=On(a,b,c,d,rows[i]);}
   int n=m.Length;float[] k=new float[n],u=new float[n];if(plain)for(int i=0;i+1<n;i++){float t=(i+.5f)/(n-1),y=On(a,b,c,d,t).y-(m[i].y+m[i+1].y)*.5f;u[i]=Math.Abs(y)<.002f?0f:4f*y;}
   for(int i=0;i<n;i++){float t=plain?i/(float)(n-1):rows[i];Vector3 q=On(r[0]-l[0],r[1]-l[1],r[2]-l[2],r[3]-l[3],t);k[i]=q.y/Math.Max(1f,Mathf.Sqrt(q.x*q.x+q.z*q.z));}
   bool f=RmMath.Flat(from-a).sqrMagnitude>.25f,e=RmMath.Flat(to-d).sqrMagnitude>.25f;if(!f)m[0]=from;if(!e)m[n-1]=to;if(!f&&!e){bank=k;sag=u;return m;}
   List<Vector3> p=new List<Vector3>(n+2);List<float> g=new List<float>(n+2),v=new List<float>(n+2);if(f){p.Add(from);g.Add(k[0]);v.Add(0f);}p.AddRange(m);g.AddRange(k);v.AddRange(u);if(e){p.Add(to);g.Add(k[n-1]);v.Add(0f);}bank=g.ToArray();sag=v.ToArray();return p.ToArray();}
  // Without the rows that make no difference (two centimetres): the fewer points, the sooner a car has found its place on it.
  static float[] Thin(Vector3 a,Vector3 b,Vector3 c,Vector3 d,Vector3[] l,Vector3[] r,float[] rows){int n=rows.Length;Vector3[] m=new Vector3[n],w=new Vector3[n];for(int i=0;i<n;i++){m[i]=On(a,b,c,d,rows[i]);w[i]=On(r[0],r[1],r[2],r[3],rows[i]);}
   List<float> keep=new List<float>{rows[0]};int from=0;for(int to=2;to<n;to++){bool ok=RmMath.Flat(m[to]-m[from]).sqrMagnitude<8.5f*8.5f;for(int i=from+1;i<to&&ok;i++)ok=Near(m[from],m[to],m[i])&&Near(w[from],w[to],w[i]);if(!ok){from=to-1;keep.Add(rows[from]);}}keep.Add(rows[n-1]);return keep.ToArray();}
  static bool Near(Vector3 a,Vector3 b,Vector3 p){Vector3 h=b-a;float l=h.x*h.x+h.z*h.z;if(l<1e-6f)return false;Vector3 q=a+h*(((p.x-a.x)*h.x+(p.z-a.z)*h.z)/l)-p;return Math.Abs(q.y)<.02f&&q.x*q.x+q.z*q.z<.0025f;}
  static Vector3 On(Vector3 a,Vector3 b,Vector3 c,Vector3 d,float t){float s=1f-t;return a*(s*s*s)+b*(3f*s*s*t)+c*(3f*s*t*t)+d*(t*t*t);}
  public static float[] Even(int pieces){float[] t=new float[pieces+1];for(int i=0;i<=pieces;i++)t[i]=i/(float)pieces;return t;}
  // The cross-rows of a road's model (v: its corners, long: its length, along z), as Deck takes them; null: none that make sense.
  public static float[] Rows(Vector3[] v,float half,float length){if(v==null||!(length>1f))return null;List<float> z=new List<float>();for(int i=0;i<v.Length;i++)if(Math.Abs(v[i].x)<half*.6f&&v[i].y>-1.2f&&v[i].y<.45f)z.Add(Mathf.Clamp01(v[i].z/length+.5f));
   z.Sort();List<float> t=new List<float>();for(int i=0;i<z.Count;i++)if(t.Count==0||z[i]-t[t.Count-1]>.012f)t.Add(z[i]);if(t.Count<3||t.Count>70||t[0]>.02f||t[t.Count-1]<.98f)return null;t[0]=0f;t[t.Count-1]=1f;return t.ToArray();}

  // How far beyond the end of the road the place Find gave lies (0: alongside it).
  public float Past(float x,float z,int k,float t){bool a=k==0&&t<=0f,b=k==C.Length-2&&t>=1f;if(!a&&!b)return 0f;Vector3 e=a?C[0]:C[C.Length-1],d=a?C[0]-C[1]:C[C.Length-1]-C[C.Length-2];float m=Mathf.Sqrt(d.x*d.x+d.z*d.z);return m<1e-4f?0f:Math.Max(0f,((x-e.x)*d.x+(z-e.z)*d.z)/m);}
  // The roads as a car feels them: which of them carries it at `at` (none higher than top), and how high it is there.
  public static bool Under(List<RmRoad> roads,Vector3 at,float top,out float y,out bool tunnel){y=float.NaN;tunnel=false;Bent=0;Soft=false;bool got=false,lane=false,over=false;
   for(int i=0;i<roads.Count;i++){RmRoad r=roads[i];int k;float t,lat;bool l;if(r.WallTop>0f||!r.Find(at.x,at.z,out k,out t,out lat))continue;float h=r.Height(k,t,lat,out l);if(h>top)continue;
    // at a junction the carriageway of one road runs through the pavement of the other
    // past the end of a road only where no other runs alongside: on a climb the next one's end would stand up out of this one
    bool past=r.Past(at.x,at.z,k,t)>.02f;if(!got||(past==over?Math.Abs(h-y)<1f?l&&(!lane||h>y):h>y:Math.Abs(h-y)>1.2f?Math.Abs(h-at.y)<Math.Abs(y-at.y):over)){y=h;got=true;lane=l;tunnel=r.Tunnel;over=past;Bent=r.Bends!=null?r.Bends[k]:(byte)0;Soft=r.Loose;}}
   return got;}
  static float Bow(Vector3 a,Vector3 b,Vector3 c,Vector3 d){Vector3 ch=d-a;return (Vector3.Cross(b-a,ch).magnitude+Vector3.Cross(c-a,ch).magnitude)/Math.Max(1f,ch.magnitude);}
  // Points of the curve between two ends (the game's own: a Bezier with these middles).
  public static Vector3[] Curve(Vector3 a,Vector3 b,Vector3 c,Vector3 d,float step){float len=((b-a).magnitude+(c-b).magnitude+(d-c).magnitude+(d-a).magnitude)*.5f;float bend=Bow(a,b,c,d);
   int n=bend<.05f?Mathf.Clamp(Mathf.CeilToInt(len/16f),1,16):Mathf.Clamp(Mathf.CeilToInt(len/step),2,32);Vector3[] p=new Vector3[n+1];for(int i=0;i<=n;i++){float t=i/(float)n,s=1f-t;p[i]=a*(s*s*s)+b*(3f*s*s*t)+c*(3f*s*t*t)+d*(t*t*t);}return p;}
 }
}
