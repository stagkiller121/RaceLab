using System;
using System.Collections.Generic;
using UnityEngine;
namespace CitiesStreetRacing {
 // v34 (user: "find a way that will remove that part of the bumper from the actual car body and replaces it with the car part"): what a
 // part that was bolted on hides of the car's own body is cut out of the car's mesh, so that nothing of the old bumper, sill or wheel
 // comes through the new one. Plain arrays, no game calls: worked out on another thread, tested in VerifyV34.cs.
 public sealed class ShellMesh {
  public Vector3[] V,N;public Vector4[] T;public Vector2[] UV;public Color32[] C;public int[][] Tri;public bool[] Wheel;
  public int[] Solid; // of each list of triangles: how many numbers come before the closed edges
  public int Gone,Walls; // triangles taken out; pieces of edge closed
 }
 // A part as it lies on the car, and from which sides it is looked at.
 public sealed class ShellCover {public Vector3[] V;public int[] Tri;public bool Front,Rear,Flank;}
 public sealed class ShellCut {
  public const float Cell=.02f,Under=.03f,Ends=.26f,Sides=.15f,Fine=.055f,Coarse=.2f,Blind=.12f; // Blind: where the part itself hides the edge // Under: body this close beneath a part goes; Ends, Sides: how far it may stand out through one; Fine: how finely the edge is cut
  const float No=-1e9f;
  // The outermost surface of the parts, seen from one side: u across, v up.
  sealed class View {
   internal int NU,NV;internal float U0,V0;internal float[] D;internal float[] Hole; /* between the bars of an open part: how far out the bars are */internal bool[] Wide,Inner; /* near a part; well inside one */internal float Reach;
   internal View(float u0,float u1,float v0,float v1,float reach){U0=u0-Cell;V0=v0-Cell;NU=Math.Min(1200,(int)((u1-u0)/Cell)+4);NV=Math.Min(400,(int)((v1-v0)/Cell)+4);D=new float[NU*NV];for(int i=0;i<D.Length;i++)D[i]=No;Reach=reach;}
   internal float At(float u,float v){int i=(int)Math.Floor((u-U0)/Cell),j=(int)Math.Floor((v-V0)/Cell);return i<0||j<0||i>=NU||j>=NV?No:D[j*NU+i];}
   internal void Lay(Vector3 a,Vector3 b,Vector3 c){float d=(b.x-a.x)*(c.y-a.y)-(c.x-a.x)*(b.y-a.y);int i0=Math.Max(0,F((Math.Min(a.x,Math.Min(b.x,c.x))-U0)/Cell)),i1=Math.Min(NU-1,F((Math.Max(a.x,Math.Max(b.x,c.x))-U0)/Cell)),j0=Math.Max(0,F((Math.Min(a.y,Math.Min(b.y,c.y))-V0)/Cell)),j1=Math.Min(NV-1,F((Math.Max(a.y,Math.Max(b.y,c.y))-V0)/Cell));if(Math.Abs(d)<1e-9f)return;
    for(int j=j0;j<=j1;j++){float y=V0+(j+.5f)*Cell;for(int i=i0;i<=i1;i++){float x=U0+(i+.5f)*Cell,p=((x-a.x)*(c.y-a.y)-(c.x-a.x)*(y-a.y))/d,q=((b.x-a.x)*(y-a.y)-(x-a.x)*(b.y-a.y))/d;if(p<-.02f||q<-.02f||p+q>1.02f)continue;float w=a.z+(b.z-a.z)*p+(c.z-a.z)*q;int k=j*NU+i;if(w>D[k])D[k]=w;}}}
   // Where a part is within four cells: an edge there may cross it between its ends.
   // A gap of up to 24 cm with the part on both sides of it: the body shows through there, but nothing of it may stand out past the bars.
   void Holes(){const int r=12;Hole=new float[NU*NV];for(int i=0;i<Hole.Length;i++)Hole[i]=No;for(int way=0;way<2;way++){int rows=way==0?NV:NU,cols=way==0?NU:NV,step=way==0?1:NU,row=way==0?NU:1;for(int j=0;j<rows;j++){int last=-1;for(int i=0;i<cols;i++){float d=D[j*row+i*step];if(d<=No)continue;if(last>=0&&i-last>1&&i-last<=r){float a=D[j*row+last*step];for(int q=last+1;q<i;q++){int k=j*row+q*step;Hole[k]=Math.Max(Hole[k],Math.Max(a,d));}}last=i;}}}}
   internal bool Out(float u,float v,float d,out float over){over=0f;int i=(int)Math.Floor((u-U0)/Cell),j=(int)Math.Floor((v-V0)/Cell);if(i<0||j<0||i>=NU||j>=NV||Hole[j*NU+i]<=No)return false;over=d-Hole[j*NU+i];return over>0f&&over<Reach;}
   internal void Widen(){Holes();Wide=Round(4,true);Inner=Round(2,false);for(int i=0;i<Inner.Length;i++)Inner[i]=!Inner[i];}
   bool[] Round(int r,bool part){bool[] a=new bool[NU*NV],o=new bool[NU*NV];for(int j=0;j<NV;j++){int last=part?-99:-1;for(int i=0;i<NU+r;i++){if(i<NU?D[j*NU+i]>No==part:!part)last=i;if(i>=r&&i-r<NU&&last>=i-2*r)a[j*NU+i-r]=true;}}for(int i=0;i<NU;i++){int last=part?-99:-1;for(int j=0;j<NV+r;j++){if(j<NV?a[j*NU+i]:!part)last=j;if(j>=r&&j-r<NV&&last>=j-2*r)o[(j-r)*NU+i]=true;}}return o;}
   internal bool Deep(float u,float v){int i=(int)Math.Floor((u-U0)/Cell),j=(int)Math.Floor((v-V0)/Cell);return i>=0&&j>=0&&i<NU&&j<NV&&Inner[j*NU+i];}
   internal bool By(float u,float v){int i=(int)Math.Floor((u-U0)/Cell),j=(int)Math.Floor((v-V0)/Cell);return i>=0&&j>=0&&i<NU&&j<NV&&Wide[j*NU+i];}
   static int F(float f){return f<-1e6f?-1000000:f>1e6f?1000000:(int)Math.Floor(f);}
  }
  View front,rear,left,right;public Vector3 Lo=Vector3.one*1e6f,Hi=Vector3.one*-1e6f; // the room in which anything can go
  public bool Any{get{return Hi.x>=Lo.x;}}

  public ShellCut(IList<ShellCover> parts){for(int side=0;side<4;side++){Vector3 lo=Vector3.one*1e6f,hi=-lo;bool any=false;foreach(ShellCover c in parts){if(!On(c,side)||c.V==null||c.Tri==null)continue;foreach(int t in c.Tri){Vector3 p=c.V[t];if(!Fit(p,side))continue;lo=Vector3.Min(lo,p);hi=Vector3.Max(hi,p);any=true;}}if(!any||!(hi.x-lo.x<12f&&hi.y-lo.y<6f&&hi.z-lo.z<30f))continue;
     bool end=side<2;View w=end?new View(lo.x,hi.x,lo.y,hi.y,Ends):new View(lo.z,hi.z,lo.y,hi.y,Sides);foreach(ShellCover c in parts){if(!On(c,side)||c.V==null||c.Tri==null)continue;for(int i=0;i+2<c.Tri.Length;i+=3)w.Lay(Turn(c.V[c.Tri[i]],side),Turn(c.V[c.Tri[i+1]],side),Turn(c.V[c.Tri[i+2]],side));}
     w.Widen();float r=w.Reach+.02f;Vector3 out_=end?new Vector3(.03f,.03f,r):new Vector3(r,.03f,.03f);Lo=Vector3.Min(Lo,lo-out_);Hi=Vector3.Max(Hi,hi+out_);if(side==0)front=w;else if(side==1)rear=w;else if(side==2)right=w;else left=w;}}
  static bool On(ShellCover c,int side){return side==0?c.Front:side==1?c.Rear:c.Flank;}
  static bool Fit(Vector3 p,int side){return side==2?p.x>.05f:side==3?p.x<-.05f:true;}
  static Vector3 Turn(Vector3 p,int side){return side==0?new Vector3(p.x,p.y,p.z):side==1?new Vector3(p.x,p.y,-p.z):side==2?new Vector3(p.z,p.y,p.x):new Vector3(p.z,p.y,-p.x);}
  // Does the body at p lie in or just under a part? over: how far it stands out through it; way: the side it was seen from.
  public bool Hides(Vector3 p,out float over,out Vector3 way){over=0f;way=Vector3.zero;if(p.x<Lo.x||p.y<Lo.y||p.z<Lo.z||p.x>Hi.x||p.y>Hi.y||p.z>Hi.z)return false;float o;
   if(In(front,p.x,p.y,p.z,out o)){over=o;way=Vector3.forward;return true;}if(In(rear,p.x,p.y,-p.z,out o)){over=o;way=Vector3.back;return true;}if(p.x>.05f&&In(right,p.z,p.y,p.x,out o)){over=o;way=Vector3.right;return true;}if(p.x<-.05f&&In(left,p.z,p.y,-p.x,out o)){over=o;way=Vector3.left;return true;}return false;}
  public bool Hides(Vector3 p){float o;Vector3 w;return Hides(p,out o,out w);}
  static bool In(View w,float u,float v,float d,out float over){over=0f;if(w==null)return false;float at=w.At(u,v);if(at<=No)return w.Out(u,v,d,out over);over=d-at;return over>-Under&&over<w.Reach;}

  // The body without what the parts hide and, when it has wheels of another make, without its own wheels. walls: the cut edges are led in under the part.
  public ShellMesh Cut(ShellMesh m,bool wheels,bool walls,int most){int n=m.V.Length;bool hasN=m.N!=null&&m.N.Length==n,hasT=m.T!=null&&m.T.Length==n,hasU=m.UV!=null&&m.UV.Length==n,hasC=m.C!=null&&m.C.Length==n;
   List<Vector3> v=new List<Vector3>(m.V),nn=hasN?new List<Vector3>(m.N):null;List<Vector4> tt=hasT?new List<Vector4>(m.T):null;List<Vector2> uv=hasU?new List<Vector2>(m.UV):null;List<Color32> cc=hasC?new List<Color32>(m.C):null;List<bool> wh=new List<bool>(m.Wheel!=null&&m.Wheel.Length==n?m.Wheel:new bool[n]);
   List<int>[] tri=new List<int>[m.Tri.Length];for(int k=0;k<tri.Length;k++){tri[k]=new List<int>(m.Tri[k].Length);foreach(int t in m.Tri[k])tri[k].Add(t);}
   List<bool> hid=new List<bool>(n);if(Any)for(int i=0;i<n;i++)hid.Add(!wh[i]&&Hides(v[i]));
   // finer where the edge of a part runs over a panel: whether an edge is halved depends on the edge alone, so its neighbours do the same and no gaps open
   // (a triangle none of whose edges is halved is done with: only what was split is looked at again)
   List<int>[] done=new List<int>[tri.Length];for(int k=0;k<done.Length;k++)done[k]=new List<int>(tri[k].Count);
   if(Any)for(int pass=0;pass<7&&v.Count<most;pass++){Dictionary<long,int> mid=new Dictionary<long,int>();foreach(List<int> s in tri)for(int i=0;i+2<s.Count;i+=3){if(wh[s[i]])continue;for(int q=0;q<3;q++){int a=s[i+q],b=s[i+(q+1)%3];if(Halve(v[a],v[b],hid[a],hid[b]))mid[Key(a,b)]=-1;}}
     if(mid.Count==0||v.Count+mid.Count>most)break;
     foreach(long key in new List<long>(mid.Keys)){int a=(int)(key>>32),b=(int)(key&0xffffffffL);mid[key]=v.Count;Vector3 p=(v[a]+v[b])*.5f;v.Add(p);hid.Add(Hides(p));wh.Add(false);if(nn!=null){Vector3 q=nn[a]+nn[b];nn.Add(q.sqrMagnitude>1e-6f?q.normalized:nn[a]);}if(tt!=null){Vector4 q=(tt[a]+tt[b])*.5f;Vector3 q3=new Vector3(q.x,q.y,q.z);if(q3.sqrMagnitude>1e-6f)q3.Normalize();tt.Add(new Vector4(q3.x,q3.y,q3.z,tt[a].w));}if(uv!=null)uv.Add((uv[a]+uv[b])*.5f);if(cc!=null)cc.Add(cc[a]);}
     for(int k=0;k<tri.Length;k++)tri[k]=Split(tri[k],mid,done[k]);}
   for(int k=0;k<tri.Length;k++){done[k].AddRange(tri[k]);tri[k]=done[k];}
   // what goes
   ShellMesh o=new ShellMesh();List<int>[] keep=new List<int>[tri.Length];List<int> gone=new List<int>(),goneOf=new List<int>();for(int k=0;k<tri.Length;k++){List<int> s=tri[k],l=keep[k]=new List<int>(s.Count);for(int i=0;i+2<s.Count;i+=3){int a=s[i],b=s[i+1],c=s[i+2];bool wheel=wh[a]||wh[b]||wh[c];if(wheel){if(wheels){o.Gone++;continue;}}else if(Any&&Goes(v[a],v[b],v[c],hid[a],hid[b],hid[c])){o.Gone++;gone.Add(a);gone.Add(b);gone.Add(c);goneOf.Add(k);continue;}l.Add(a);l.Add(b);l.Add(c);}}
   int[] solid=new int[keep.Length];for(int k=0;k<keep.Length;k++)solid[k]=keep[k].Count;o.Solid=solid;
   if(walls&&gone.Count>0){Dictionary<Spot,int> at=new Dictionary<Spot,int>();int[] id=new int[v.Count];for(int i=0;i<id.Length;i++)id[i]=-1;Func<int,int> of=i=>{if(id[i]>=0)return id[i];Spot s=new Spot(v[i]);int g;if(!at.TryGetValue(s,out g))at[s]=g=at.Count;return id[i]=g;};
     HashSet<long> kept=new HashSet<long>();foreach(List<int> l in keep)for(int i=0;i+2<l.Count;i+=3){if(wh[l[i]]||Far(v[l[i]],v[l[i+1]],v[l[i+2]]))continue;for(int q=0;q<3;q++)kept.Add(Way(of(l[i+q]),of(l[i+(q+1)%3])));}
     for(int g=0;g<goneOf.Count;g++){List<int> l=keep[goneOf[g]];for(int q=0;q<3;q++){int a=gone[g*3+q],b=gone[g*3+(q+1)%3];if(v.Count>most+6000)break;if(Deep((v[a]+v[b])*.5f)||!kept.Contains(Way(of(b),of(a))))continue; /* (the neighbour that stays has the edge the other way round) */
       float over;Vector3 way;if(!Hides((v[gone[g*3]]+v[gone[g*3+1]]+v[gone[g*3+2]])*(1f/3f),out over,out way))continue;float deep=Mathf.Clamp(over+Under+.01f,.02f,Ends+.05f);Vector3 down=way*-deep,face=Vector3.Cross(v[b]-v[a],down);if(face.sqrMagnitude<1e-10f)continue;face.Normalize();
       {int i=v.Count;for(int w=0;w<4;w++){int from=w==0||w==3?a:b;v.Add(w<2?v[from]:v[from]+down);wh.Add(false);if(nn!=null)nn.Add(face);if(tt!=null)tt.Add(tt[from]);if(uv!=null)uv.Add(uv[from]);if(cc!=null)cc.Add(cc[from]);}foreach(int w in both)l.Add(i+w);}o.Walls++;}}}
   // only the points still in use
   int[] to=new int[v.Count];for(int i=0;i<to.Length;i++)to[i]=-1;int used=0;foreach(List<int> l in keep)foreach(int i in l)if(to[i]<0)to[i]=used++;o.V=new Vector3[used];o.N=nn!=null?new Vector3[used]:new Vector3[0];o.T=tt!=null?new Vector4[used]:new Vector4[0];o.UV=uv!=null?new Vector2[used]:new Vector2[0];o.C=cc!=null?new Color32[used]:new Color32[0];o.Wheel=new bool[used];
   for(int i=0;i<to.Length;i++){int q=to[i];if(q<0)continue;o.V[q]=v[i];o.Wheel[q]=wh[i];if(nn!=null)o.N[q]=nn[i];if(tt!=null)o.T[q]=tt[i];if(uv!=null)o.UV[q]=uv[i];if(cc!=null)o.C[q]=cc[i];}
   o.Tri=new int[keep.Length][];for(int k=0;k<keep.Length;k++){int[] l=keep[k].ToArray();for(int i=0;i<l.Length;i++)l[i]=to[l[i]];o.Tri[k]=l;}return o;}
  bool Halve(Vector3 a,Vector3 b,bool ha,bool hb){float l=(a-b).sqrMagnitude;if(l<=Fine*Fine)return false;if(ha!=hb)return l>Blind*Blind||!(Deep(a)&&Deep(b));if(Far(a,b,b))return false;Vector3 m=(a+b)*.5f;if(Hides(m)!=ha)return l>Blind*Blind||!Deep(m);return l>Coarse*Coarse&&!ha&&(Near(a)||Near(b)||Near(m)||l>.8f*.8f);}
  // Well behind a part, from the side it is looked at: what is cut there nobody sees.
  bool Deep(Vector3 p){return front!=null&&p.z>0f&&front.Deep(p.x,p.y)||rear!=null&&p.z<0f&&rear.Deep(p.x,p.y)||right!=null&&p.x>.05f&&right.Deep(p.z,p.y)||left!=null&&p.x<-.05f&&left.Deep(p.z,p.y);}
  bool Far(Vector3 a,Vector3 b,Vector3 c){return a.x<Lo.x&&b.x<Lo.x&&c.x<Lo.x||a.y<Lo.y&&b.y<Lo.y&&c.y<Lo.y||a.z<Lo.z&&b.z<Lo.z&&c.z<Lo.z||a.x>Hi.x&&b.x>Hi.x&&c.x>Hi.x||a.y>Hi.y&&b.y>Hi.y&&c.y>Hi.y||a.z>Hi.z&&b.z>Hi.z&&c.z>Hi.z;}
  // (a part begins within a hand's breadth)
  bool Near(Vector3 p){return front!=null&&front.By(p.x,p.y)||rear!=null&&rear.By(p.x,p.y)||right!=null&&p.x>0f&&right.By(p.z,p.y)||left!=null&&p.x<0f&&left.By(p.z,p.y);}
  bool Goes(Vector3 a,Vector3 b,Vector3 c,bool ha,bool hb,bool hc){if(ha&&hb&&hc)return true;if(!ha&&!hb&&!hc&&Far(a,b,c))return false;if(!Hides((a+b+c)*(1f/3f)))return false;return ha||hb||hc||Math.Max((a-b).sqrMagnitude,Math.Max((b-c).sqrMagnitude,(c-a).sqrMagnitude))<.011f;}
  static long Key(int a,int b){return a<b?((long)a<<32)|(uint)b:((long)b<<32)|(uint)a;}static long Way(int a,int b){return ((long)a<<32)|(uint)b;}
  struct Spot:IEquatable<Spot> {int x,y,z;internal Spot(Vector3 p){x=Mathf.RoundToInt(p.x*5000f);y=Mathf.RoundToInt(p.y*5000f);z=Mathf.RoundToInt(p.z*5000f);}public bool Equals(Spot o){return x==o.x&&y==o.y&&z==o.z;}public override bool Equals(object o){return o is Spot&&Equals((Spot)o);}public override int GetHashCode(){return unchecked((x*73856093)^(y*19349663)^(z*83492791));}}
  static readonly int[] both={0,1,2,0,2,3,0,2,1,0,3,2}; // (seen from either side)
  static List<int> Split(List<int> s,Dictionary<long,int> mid,List<int> done){List<int> o=new List<int>(s.Count*2);for(int i=0;i+2<s.Count;i+=3){int a=s[i],d=s[i+1],e=s[i+2],ad,de,ea;if(!mid.TryGetValue(Key(a,d),out ad))ad=-1;if(!mid.TryGetValue(Key(d,e),out de))de=-1;if(!mid.TryGetValue(Key(e,a),out ea))ea=-1;int m=(ad>=0?1:0)+(de>=0?1:0)+(ea>=0?1:0);if(m==0){Put(done,a,d,e);continue;}if(m==3){Put(o,a,ad,ea);Put(o,ad,d,de);Put(o,ea,de,e);Put(o,ad,de,ea);continue;}
     while(m==1?ad<0:ad>=0){int x=a;a=d;d=e;e=x;x=ad;ad=de;de=ea;ea=x;}if(m==1){Put(o,a,ad,e);Put(o,ad,d,e);}else{Put(o,de,e,ea);Put(o,a,d,de);Put(o,a,de,ea);}}return o;}
  static void Put(List<int> o,int a,int b,int c){o.Add(a);o.Add(b);o.Add(c);}
 }
 // What a car's bodywork looks like where it takes paint: the texel that is typical of it, by how much of the body shows it. A part painted
 // through the game's own shader with this under the paint comes out in the very same color as the panel beside it.
 public static class BodyTone {
  public struct Tone {public Color32 Main,XYS,ACI;public bool Ok;}
  public static Tone Of(Vector3[] v,Vector2[] uv,int[] tri,bool[] wheel,Color32[] main,Color32[] xys,Color32[] aci,int w,int h){Tone t=new Tone{Main=new Color32(210,210,210,255),XYS=new Color32(128,128,150,255),ACI=new Color32(0,0,128,255)};if(v==null||uv==null||uv.Length!=v.Length||tri==null||main==null||w<=0||h<=0||main.Length<w*h)return t;bool hasX=xys!=null&&xys.Length>=w*h,hasA=aci!=null&&aci.Length>=w*h;
   float[] by=new float[256];List<int> at=new List<int>();List<float> big=new List<float>();float all=0f;for(int i=0;i+2<tri.Length;i+=3){int a=tri[i],b=tri[i+1],c=tri[i+2];if(wheel!=null&&(wheel[a]||wheel[b]||wheel[c]))continue;Vector3 x=Vector3.Cross(v[b]-v[a],v[c]-v[a]);float area=x.magnitude*.5f;if(!(area>1e-6f))continue;if(x.y<-.6f*x.magnitude)continue; /* (from underneath nobody sees it) */area/=4f;
     for(int k=0;k<4;k++){float p=k==1?.6f:k==0?1f/3f:.2f,q=k==2?.6f:k==0?1f/3f:.2f;Vector2 u=uv[a]*(1f-p-q)+uv[b]*p+uv[c]*q;int px=Math.Min(w-1,(int)(Mathf.Repeat(u.x,1f)*w)),py=Math.Min(h-1,(int)(Mathf.Repeat(u.y,1f)*h)),o=py*w+px;if(hasA&&(aci[o].r>96||aci[o].g>110))continue;if(hasX&&xys[o].b<40)continue;Color32 m=main[o];int l=(m.r*77+m.g*150+m.b*29)>>8;if(l<28)continue;by[l]+=area;all+=area;at.Add(o);big.Add(area);}}
   if(!(all>.05f))return t;
   // the brightness most of it has (a window of 24 out of 256), then the mean of what lies in it
   float best=0f,sum=0f;int from=0;for(int l=0;l<256;l++){sum+=by[l];if(l>=24)sum-=by[l-24];if(sum>best){best=sum;from=l-23;}}float r=0f,g=0f,bl=0f,xr=0f,xg=0f,xb=0f,ag=0f,n=0f;for(int i=0;i<at.Count;i++){Color32 m=main[at[i]];int l=(m.r*77+m.g*150+m.b*29)>>8;if(l<from||l>from+23)continue;float a=big[i];n+=a;r+=m.r*a;g+=m.g*a;bl+=m.b*a;if(hasX){Color32 q=xys[at[i]];xr+=q.r*a;xg+=q.g*a;xb+=q.b*a;}if(hasA)ag+=aci[at[i]].g*a;}
   if(!(n>0f))return t;t.Main=new Color32(B(r/n),B(g/n),B(bl/n),255);if(hasX)t.XYS=new Color32(128,128,B(xb/n),255);if(hasA)t.ACI=new Color32(0,B(ag/n),128,255);t.Ok=true;return t;}
  // The same body under a wrap: its shade stays, the wrap's own finish is on it.
  public static Tone Wrapped(Tone t,byte dull){byte l=(byte)((t.Main.r*77+t.Main.g*150+t.Main.b*29)>>8);t.Main=new Color32(l,l,l,255);t.XYS=new Color32(128,128,dull,255);t.ACI=new Color32(0,0,128,255);return t;}
  static byte B(float f){return (byte)Mathf.Clamp(Mathf.RoundToInt(f),0,255);}
  // The same for a material that knows nothing of it: the paint darkened as the body darkens it.
  public static Color Flat(Tone t,Color paint){float k=(255-t.ACI.g)/255f;return new Color(t.Main.r/255f*Mathf.Lerp(1f,paint.r,k),t.Main.g/255f*Mathf.Lerp(1f,paint.g,k),t.Main.b/255f*Mathf.Lerp(1f,paint.b,k),1f);}
 }
}
