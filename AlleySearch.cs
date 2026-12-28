using System;
using System.Collections.Generic;
using UnityEngine;
namespace CitiesStreetRacing {
 // v29: the ways a racer finds between the houses (user: "Like shortcuts through alleyways"). Where CutSearch (Shortcuts.cs) lays one
 // curve over open land, this one looks round corners: from every point of the race's line at once it spreads out over whatever a car
 // fits through (alleys down to about three metres, back yards, parking lots, forecourts, park paths, the sidewalk inside a corner), each place
 // reached at the earliest moment anybody could be there. Where that comes back to the line earlier than the line itself would have been
 // there, somebody has found a way. The best are drawn smooth, timed bend by bend and measured to the walls.
 // Pure: the land comes through ICutLand, exact here (no margin round what stands there; its own margins are below).
 public sealed class AlleySearch {
  public const float Cell=1.5f,Body=1.3f,Body2=2.5f,MinSave=.7f,Gate=16f,Apart=30f,Steep=.24f,Hump=.2f,Bendy=.15f,Longest=420f,Away=30f;public const int Most=10,MostCells=110000,Tries=36; // Body: half a car and some air; Body2: room to go faster; Bendy: no tighter than a car can turn (1/m)
  public readonly List<Cut> Found=new List<Cut>();public bool Done;public int Cells,Tried,Reached;public string Why=""; // (why the last ones drawn were no good, for the tests)
  readonly Vector3[] C,R;readonly float[] S,Lo,Hi,K,V,T,gates;readonly int n;readonly ICutLand land;readonly Func<int,bool> ok;readonly CutCar car;readonly IList<Cut> have;
  // the places: found by their square, everything about them in plain arrays
  readonly Dictionary<long,int> index=new Dictionary<long,int>();readonly List<int> cx=new List<int>(),cz=new List<int>(),from=new List<int>(),origin=new List<int>(),stamp=new List<int>(),main=new List<int>(),mainOf=new List<int>();readonly List<byte> kind=new List<byte>(),room=new List<byte>();readonly List<float> high=new List<float>(),cost=new List<float>();
  float[] key=new float[1024];int[] who=new int[1024];int waiting,turn;
  int section,at,stage;readonly List<Vector2> ends=new List<Vector2>();sealed class Way {public int A,B,Cell;public float Saves;public List<Vector2> P;}readonly List<Way> ways=new List<Way>();readonly Dictionary<int,Way> best=new Dictionary<int,Way>();int next;
  // have: the shortcuts there are already (nothing is looked for across them)
  public AlleySearch(Vector3[] c,Vector3[] r,float[] s,float[] lo,float[] hi,float[] k,int count,ICutLand l,float[] gates,Func<int,bool> ok,CutCar car,IList<Cut> have){C=c;R=r;S=s;Lo=lo;Hi=hi;K=k;n=count;land=l;this.gates=gates;this.ok=ok;this.car=car;this.have=have;V=new float[n];T=new float[n];
   for(int q=0;q<n;q++)V[q]=Math.Min(car.Top,(float)Math.Sqrt(car.Lat/Math.Max(1e-4f,Math.Abs(k[q]))));for(int q=n-2;q>=0;q--)V[q]=Math.Min(V[q],(float)Math.Sqrt(V[q+1]*V[q+1]+2f*car.Brk*(s[q+1]-s[q])));
   for(int q=1;q<n;q++){V[q]=Math.Min(V[q],(float)Math.Sqrt(V[q-1]*V[q-1]+2f*car.Acc*(s[q]-s[q-1])));T[q]=T[q-1]+(s[q]-s[q-1])*2f/Math.Max(1f,V[q]+V[q-1]);}
   // from checkpoint to checkpoint: nobody may miss one
   float a=0f;if(gates!=null)for(int q=0;q<gates.Length;q++){if(gates[q]-Gate>a+40f)ends.Add(new Vector2(a,gates[q]-Gate));a=gates[q]+Gate*.5f;}if(gates==null||gates.Length==0)ends.Add(new Vector2(0f,s[n-1]-30f));}
  public float TimeOf(int a,int b){return T[b]-T[a];}
  int Piece(float s){int a=0,b=n-1;while(b-a>1){int m=(a+b)/2;if(S[m]<=s)a=m;else b=m;}return a;}

  // ---- the places ----
  int Of(int x,int z){long k=((long)x<<32)^(uint)z;int i;if(index.TryGetValue(k,out i))return i;i=cx.Count;index[k]=i;cx.Add(x);cz.Add(z);from.Add(-1);origin.Add(-1);stamp.Add(0);main.Add(-1);mainOf.Add(0);room.Add(0);cost.Add(0f);Cells++;
   // may a car's middle be here? as wide as a car all round, and how much more
   float px=(x+.5f)*Cell,pz=(z+.5f)*Cell,y;byte w=land.At(px,pz,out y);sbyte off=0;if(w!=2&&!Fits(px,pz,Body,y)){byte v=2;for(sbyte q=1;q<=8&&v==2;q++){float h,ax=px+Rx[q-1]*.45f,az=pz+Rz[q-1]*.45f;if((v=land.At(ax,az,out h))!=2&&!Fits(ax,az,.98f,h))v=2;if(v!=2)off=q;}w=v;} /* (a narrow gap rarely lies right on the squares) */high.Add(y);kind.Add(w);shift.Add(off);if(w!=2&&Fits(px,pz,Body2,y))room[i]=1;return i;}
  readonly List<sbyte> shift=new List<sbyte>();Vector2 Spot(int c){int q=shift[c]-1;return new Vector2((cx[c]+.5f)*Cell+(q<0?0f:Rx[q]*.45f),(cz[c]+.5f)*Cell+(q<0?0f:Rz[q]*.45f));}
  static readonly float[] Rx={1f,-1f,0f,0f,.707f,.707f,-.707f,-.707f},Rz={0f,0f,1f,-1f,.707f,-.707f,.707f,-.707f};
  bool Fits(float x,float z,float r,float y){for(int q=0;q<8;q++){float h;if(land.At(x+Rx[q]*r,z+Rz[q]*r,out h)==2||Math.Abs(h-y)>.35f*r+.25f)return false;}return true;}
  void Push(float v,int c){if(waiting==key.Length){Array.Resize(ref key,waiting*2);Array.Resize(ref who,waiting*2);}int i=waiting++;while(i>0){int p=(i-1)/2;if(key[p]<=v)break;key[i]=key[p];who[i]=who[p];i=p;}key[i]=v;who[i]=c;}
  int Pop(out float top){int t=who[0],m=--waiting,i=0;top=key[0];if(m==0)return t;float v=key[m];int w=who[m];for(;;){int s=i*2+1;if(s>=m)break;if(s+1<m&&key[s+1]<key[s])s++;if(key[s]>=v)break;key[i]=key[s];who[i]=who[s];i=s;}key[i]=v;who[i]=w;return t;}

  // One small piece of it; false: done.
  public bool Work(){if(Done)return false;
   if(stage==0){if(section>=ends.Count||Cells>MostCells){Pick();stage=2;return true;}turn++;waiting=0;at=Math.Max(6,Piece(ends[section].x));best.Clear();stage=3;return true;}
   if(stage==3){int end=Math.Min(n-8,Piece(ends[section].y));for(int q=0;q<6&&at<end;q++,at++)Mark(at);if(at>=end){at=Math.Max(6,Piece(ends[section].x));stage=4;}return true;} /* (the road itself first, so that nobody mistakes it for a way off it) */
   if(stage==4){int end=Math.Min(n-8,Piece(ends[section].y));for(int q=0;q<3&&at<end;q++,at++)if(ok==null||ok(at))Seed(at);if(at>=end)stage=1;return true;}
   if(stage==1){for(int q=0;q<12;q++){if(waiting==0||Cells>MostCells){Keep();section++;stage=0;return true;}Step();}return true;}
   if(next>=ways.Count||Found.Count>=Most||Tried>=Tries){Done=true;return false;}Try(ways[next++]);return true;}
  // The squares of the carriageway at point i of the line.
  void Mark(int i){for(float o=Lo[i]-.9f;o<=Hi[i]+.9f;o+=.7f)for(int h=0;h<3;h++){Vector3 p=Vector3.Lerp(C[i],C[i+1],h/3f)+R[i]*o;int x=(int)Math.Floor(p.x/Cell),z=(int)Math.Floor(p.z/Cell);long k=((long)x<<32)^(uint)z;int c;if(!index.TryGetValue(k,out c)){c=cx.Count;index[k]=c;cx.Add(x);cz.Add(z);from.Add(-1);origin.Add(-1);stamp.Add(0);main.Add(-1);mainOf.Add(0);room.Add(1);cost.Add(0f);kind.Add(1);high.Add(p.y);shift.Add(0);} /* (nothing to look up there) */if(mainOf[c]!=turn||main[c]<i){mainOf[c]=turn;main[c]=i;}}}
  // Off the road here, to either side: at the time the line gets here, and a moment for the turn.
  void Seed(int i){for(int side=-1;side<=1;side+=2){float o=side<0?Lo[i]-1.6f:Hi[i]+1.6f;for(int q=0;q<2;q++,o+=side*1.2f){Vector3 p=C[i]+R[i]*o;int c=Of((int)Math.Floor(p.x/Cell),(int)Math.Floor(p.z/Cell));if(kind[c]==2||mainOf[c]==turn||Math.Abs(high[c]-C[i].y)>1.4f)continue;float t=T[i]+.25f;if(stamp[c]==turn&&cost[c]<=t)continue;stamp[c]=turn;cost[c]=t;from[c]=-1;origin[c]=i;Push(t,c);}}}
  // Is it any use to go on from here? The latest moment to be in this part of the land (squares of 12 m) and still be back on the line before those who stayed on it.
  readonly Dictionary<long,float> until=new Dictionary<long,float>();int untilOf=-1;
  float Until(int x,int z){if(untilOf!=turn){until.Clear();untilOf=turn;}int bx=x>>3,bz=z>>3;long k=((long)bx<<32)^(uint)bz;float t;if(until.TryGetValue(k,out t))return t;t=-1e9f;float px=(bx*8+4)*Cell,pz=(bz*8+4)*Cell;int a=Math.Max(6,Piece(ends[section].x)),b=Math.Min(n-8,Piece(ends[section].y));for(int q=a;q<b;q+=3){float dx=C[q].x-px,dz=C[q].z-pz,m=T[q]-Math.Max(0f,(float)Math.Sqrt(dx*dx+dz*dz)-14f)/22f;if(m>t)t=m;}return until[k]=t-MinSave;}
  void Step(){float t;int c=Pop(out t);if(t>cost[c]+.001f)return;int o=origin[c];int x=cx[c],z=cz[c];if(t-T[o]>Away||t>Until(x,z))return;float y=high[c];
   for(int q=0;q<8;q++){int dx=q<4?(q==0?1:q==1?-1:0):(q<6?1:-1),dz=q<4?(q==2?1:q==3?-1:0):(q%2==0?1:-1);int g=Of(x+dx,z+dz);if(kind[g]==2)continue;{float ox=(cx[g]+.5f)*Cell-C[o].x,oz=(cz[g]+.5f)*Cell-C[o].z;if(ox*ox+oz*oz<240f&&-ox*R[o].z+oz*R[o].x<-1.5f)continue;} /* (nobody leaves the road backwards) */float d=(q<4?1f:1.414f)*Cell;if(Math.Abs(high[g]-y)>d*Steep+.15f)continue;
    if(mainOf[g]==turn){int b=main[g];if(b<=o+3)continue;float s=T[b]-t-.2f;if(s<MinSave*.7f)continue;{int w0=c;for(int k=0;k<6&&from[w0]>=0;k++)w0=from[w0];float ox=C[b].x-(cx[w0]+.5f)*Cell,oz=C[b].z-(cz[w0]+.5f)*Cell;if(-ox*R[b].z+oz*R[b].x<-1f)continue;} /* (nor comes back onto it against the way) */Reached++;Way w;int slot=b/3;if(!best.TryGetValue(slot,out w)||w.Saves<s)best[slot]=new Way{A=o,B=b,Cell=c,Saves=s};continue;}
    float u=kind[g]==1?room[g]!=0?23f:17f:room[g]!=0?20f:16f,m=t+d/u;if(stamp[g]==turn&&cost[g]<=m+.001f)continue;stamp[g]=turn;cost[g]=m;from[g]=c;origin[g]=o;Push(m,g);}}
  // The best of this stretch, and how each came there: written down before the next stretch wipes it.
  void Keep(){List<Way> l=new List<Way>(best.Values);l.Sort((a,b)=>b.Saves.CompareTo(a.Saves));int had=ways.Count;for(int q=0;q<l.Count&&ways.Count<had+9;q++){Way w=l[q];bool same=false;for(int k=had;k<ways.Count&&!same;k++)same=Math.Abs(ways[k].A-w.A)<9&&Math.Abs(ways[k].B-w.B)<9;if(same)continue;w.P=new List<Vector2>();int guard=0;for(int c=w.Cell;c>=0&&guard++<2000;c=from[c])w.P.Add(Spot(c));w.P.Reverse();if(w.P.Count>1)ways.Add(w);}}
  void Pick(){ways.Sort((a,b)=>b.Saves.CompareTo(a.Saves));}
  bool Free_(int a,int b){for(int q=0;q<Found.Count;q++)if(S[a]<S[Found[q].To]+Apart&&S[b]>S[Found[q].From]-Apart)return false;if(have!=null)for(int q=0;q<have.Count;q++)if(!have[q].Street&&S[a]<S[have[q].To]+8f&&S[b]>S[have[q].From]-8f)return false;return true;}
  void Try(Way w){if(!Free_(w.A,w.B))return;Tried++;
   Cut good=null;for(int k=0;k<3;k++){Cut c=Draw(w.A,w.B,w.P,k==0?14f:k==1?24f:9f,MinSave);if(c!=null&&(good==null||c.Saves>good.Saves))good=c;}if(good==null)return;good.Id=Found.Count;Found.Add(good);}

  // ---- drawn smooth ----
  Vector2[] a_=new Vector2[0],b_=new Vector2[0];
  readonly Dictionary<long,bool> good=new Dictionary<long,bool>(); // (asked again and again while a way is drawn: by the third of a metre)
  bool Good(Vector2 p,float r){int x=(int)Math.Floor(p.x*3f+.5f),z=(int)Math.Floor(p.y*3f+.5f);long k=((long)x<<34)^((long)(uint)(z&0x3ffffff)<<8)^(long)(int)(r*50f);bool g;if(good.TryGetValue(k,out g))return g;float y,px=x/3f,pz=z/3f;g=land.At(px,pz,out y)!=2&&Fits(px,pz,r-.08f,y);if(good.Count>200000)good.Clear();return good[k]=g;}
  // From the line `lead` metres before a, through these places, back to it `lead` metres behind b. null: not for a car, or not worth it.
  Cut Draw(int a,int b,List<Vector2> way,float lead,float least,float body=Body){int f=a,t=b;while(f>5&&S[a]-S[f]<lead)f--;while(t<n-7&&S[t]-S[b]<lead)t++;float ga=-1f;if(gates!=null)for(int q=0;q<gates.Length;q++){if(gates[q]<S[a]+1f)ga=gates[q];else{while(t>b+1&&S[t]>gates[q]-4f)t--;break;}}while(f<a-1&&S[f]<ga+2f)f++;
   if(ok!=null&&(!ok(f)||!ok(t)))return null;List<Vector2> p=new List<Vector2>();p.Add(F(C[f]));p.Add(F(C[f]+Fwd(f)*3f));for(int q=0;q<way.Count;q++)p.Add(way[q]);p.Add(F(C[t]-Fwd(t)*3f));p.Add(F(C[t]));
   Even(p,2f);int m=a_.Length;if(m<6||m*2f>Longest+60f)return null;
   // pulled straight where there is room, never nearer to a wall than a car is wide
   for(int pass=0;pass<160;pass++){float moved=0f;for(int q=2;q<m-2;q++){Vector2 to=(a_[q-1]+a_[q+1])*.5f,wide=q>2&&q<m-3?(4f*(a_[q-1]+a_[q+1])-a_[q-2]-a_[q+2])/6f:to;to=Vector2.Lerp(to,wide,.35f);Vector2 d=(to-a_[q])*.7f;if(d.sqrMagnitude<1e-5f)continue;Vector2 v=a_[q]+d;if(!OnRoad(v,f,t)&&!Good(v,body)){v=a_[q]+d*.3f;if(!Good(v,body))continue;}moved+=(v-a_[q]).magnitude;a_[q]=v;}if(moved<.02f)break;}
   // in the middle of a narrow stretch
   for(int pass=0;pass<4;pass++)for(int q=2;q<m-2;q++){Vector2 d=(a_[q+1]-a_[q-1]);float l=d.magnitude;if(l<.01f)return null;d/=l;Vector2 s=new Vector2(d.y,-d.x);float r=Free(a_[q],s,3.2f),e=Free(a_[q],-s,3.2f);if(r+e<6f){Vector2 v=a_[q]+s*Mathf.Clamp((r-e)*.5f,-.4f,.4f);a_[q]=v;}}
   for(int pass=0;pass<8;pass++)for(int q=2;q<m-2;q++){Vector2 v=a_[q]*.5f+(a_[q-1]+a_[q+1])*.25f;if(OnRoad(v,f,t)||Good(v,body*.85f))a_[q]=v;}
   // and then the way a driver would take it: wide into a bend and out of it, as far as the walls allow
   for(int round=0;round<4;round++){m=a_.Length;Vector3[] c=new Vector3[m],r=new Vector3[m];float[] lo=new float[m],hi=new float[m],o=new float[m],xs=new float[m],es=new float[m],ns=new float[m];for(int q=0;q<m;q++){Vector2 d=(a_[Math.Min(m-1,q+1)]-a_[Math.Max(0,q-1)]).normalized;c[q]=new Vector3(a_[q].x,0f,a_[q].y);r[q]=new Vector3(d.y,0f,-d.x);if(q<2||q>m-3)continue;Vector2 s=new Vector2(d.y,-d.x);float k=Math.Abs(Bend(a_[Math.Max(0,q-3)],a_[q],a_[Math.Min(m-1,q+3)])),need=body*.88f+Math.Min(.5f,2.8f*k);bool road=OnRoad(a_[q],f,t);float most=road?6f:9f,x=Beside(a_[q],d,s,most),e=Beside(a_[q],d,-s,most);if(road){x=Math.Min(x,Side(a_[q],s,f,t));e=Math.Min(e,Side(a_[q],-s,f,t));}xs[q]=x;es[q]=e;ns[q]=need;}
    for(int q=2;q<m-2;q++){float x=Math.Min(xs[q],Math.Min(q>2?xs[q-1]:99f,q<m-3?xs[q+1]:99f)+.7f),e=Math.Min(es[q],Math.Min(q>2?es[q-1]:99f,q<m-3?es[q+1]:99f)+.7f);hi[q]=x-ns[q];lo[q]=ns[q]-e;if(hi[q]<lo[q])hi[q]=lo[q]=(x-e)*.5f;} /* (a car is long: what stands two metres on is beside it too) */
    for(int q=1;q<m;q++){hi[q]=Math.Min(hi[q],Math.Max(0f,hi[q-1])+1.6f);lo[q]=Math.Max(lo[q],Math.Min(0f,lo[q-1])-1.6f);}for(int q=m-2;q>=0;q--){hi[q]=Math.Min(hi[q],Math.Max(0f,hi[q+1])+1.6f);lo[q]=Math.Max(lo[q],Math.Min(0f,lo[q+1])-1.6f);}
    RaceCourse.MinCurvature(c,r,lo,hi,o,false,140,0f,1.5f);p.Clear();for(int q=0;q<m;q++)p.Add(a_[q]+new Vector2(r[q].x,r[q].z)*o[q]);Even(p,2f);}
   p.Clear();p.AddRange(a_);Even(p,4f);return Rate(f,t,a_,least,body);}
  // How far to this side the road's own surface goes.
  float Side(Vector2 p,Vector2 d,int f,int t){float o=.5f;for(;o<9f;o+=.5f)if(!OnRoad(p+d*o,f,t))return Math.Max(0f,o-.5f)+1f;return o;}
  static Vector2 F(Vector3 v){return new Vector2(v.x,v.z);}Vector3 Fwd(int i){return new Vector3(-R[i].z,0f,R[i].x);}
  bool OnRoad(Vector2 p,int f,int t){int c;return index.TryGetValue(((long)(int)Math.Floor(p.x/Cell)<<32)^(uint)(int)Math.Floor(p.y/Cell),out c)&&main[c]>=f&&main[c]<=t;}
  float Free(Vector2 p,Vector2 d,float most){float o=.5f,y,y0;land.At(p.x,p.y,out y0);float step=.1f;for(;o<most;o+=step){if(land.At(p.x+d.x*o,p.y+d.y*o,out y)==2||Math.Abs(y-y0)>.35f*o+.3f)return o-step;if(o>2f)step=.25f;}return most;}
  // The same for the whole length of a car that stands along d here: the corner of a house lies between two looks straight to the side.
  float Beside(Vector2 p,Vector2 d,Vector2 s,float most){float o=Free(p,s,most);for(int q=0;q<4;q++){Vector2 at=p+d*(q==0?-2.3f:q==1?-1.2f:q==2?1.2f:2.3f);float y;if(land.At(at.x,at.y,out y)==2)continue;o=Math.Min(o,Free(at,s,o));}return o;}
  void Even(List<Vector2> p,float step){float len=0f;for(int q=1;q<p.Count;q++)len+=(p[q]-p[q-1]).magnitude;int m=Math.Max(3,(int)Math.Ceiling(len/step));Vector2[] o=new Vector2[m+1];int i=0;float at=0f;for(int q=0;q<=m;q++){float want=len*q/m;while(i<p.Count-2&&at+(p[i+1]-p[i]).magnitude<want){at+=(p[i+1]-p[i]).magnitude;i++;}float l=(p[i+1]-p[i]).magnitude;o[q]=Vector2.Lerp(p[i],p[i+1],l<.001f?0f:(want-at)/l);}a_=o;}
  static float Bend(Vector2 a,Vector2 b,Vector2 c){Vector2 u=b-a,v=c-b,w=c-a;float l=u.sqrMagnitude*v.sqrMagnitude*w.sqrMagnitude;return l<1e-4f?0f:2f*(u.y*v.x-u.x*v.y)/(float)Math.Sqrt(l);}
  // How fast anybody goes between two walls this far apart.
  public static float Narrow(float width){return width>9f?99f:15f+Math.Max(0f,width-2.8f)*6f;}

  // ---- timed: from 100 m before it to 120 m behind it, against the road ----
  Cut Rate(int f,int t,Vector2[] p,float least,float body){int m=p.Length;Cut c=new Cut{From=f,To=t,P=new Vector3[m],What=new byte[m],L=new float[m],R=new float[m],WL=new float[m],WR=new float[m],Main=S[t]-S[f]};float tight=99f,off=0f,g0=0f;
   for(int q=0;q<m;q++){float y;byte w=land.At(p[q].x,p[q].y,out y);bool end=q<2||q>m-3;if(w==2){if(!end)return No("blocked");w=1;}if(q==0)y=C[f].y;else if(q==m-1)y=C[t].y;c.P[q]=new Vector3(p[q].x,y,p[q].y);c.What[q]=w==0?(byte)0:(byte)1;Vector2 d=(p[Math.Min(m-1,q+1)]-p[Math.Max(0,q-1)]).normalized,s=new Vector2(d.y,-d.x);
    c.WR[q]=Beside(p[q],d,s,14f);c.WL[q]=Beside(p[q],d,-s,14f);c.R[q]=Math.Min(8f,c.WR[q]);c.L[q]=Math.Min(8f,c.WL[q]);bool road=OnRoad(p[q],f,t);if(!road){off+=4f;if(!end){if(c.L[q]<body*.68f||c.R[q]<body*.68f||c.L[q]+c.R[q]<body*1.55f)return No("narrow "+(c.L[q]+c.R[q]).ToString("0.0"));tight=Math.Min(tight,c.L[q]+c.R[q]);}}
    if(q>0){float run=Math.Max(.5f,(p[q]-p[q-1]).magnitude),g=(c.P[q].y-c.P[q-1].y)/run;if(Math.Abs(g)>Steep||q>1&&Math.Abs(g-g0)>Hump)return No("steep");g0=g;c.Worst=Math.Max(c.Worst,Math.Abs(g));c.Length+=run;}}
   if(off<8f)return No("on the road");{int land_=0;for(int q=2;q<m-2;q++)if(c.What[q]==0)land_++;if(land_==0&&c.Length>90f&&tight>7f)return No("a street");} /* (that is for RmStreets to find) */c.Tight=tight;
   // a car is long: beside a corner it has less room than the corner leaves right there, and in a tight bend its nose and tail stand out
   {float[] l=(float[])c.L.Clone(),r=(float[])c.R.Clone();for(int q=1;q<m-1;q++){c.L[q]=Math.Min(l[q],Math.Min(l[q-1],l[q+1])+.8f);c.R[q]=Math.Min(r[q],Math.Min(r[q-1],r[q+1])+.8f);}}
   for(int q=1;q<m;q++){c.L[q]=Math.Min(c.L[q],c.L[q-1]+2.2f);c.R[q]=Math.Min(c.R[q],c.R[q-1]+2.2f);}for(int q=m-2;q>=0;q--){c.L[q]=Math.Min(c.L[q],c.L[q+1]+1.4f);c.R[q]=Math.Min(c.R[q],c.R[q+1]+1.4f);}
   int ia=Math.Max(0,f-25),ib=Math.Min(n-1,t+30),N=(f-ia)+m+(ib-t);float[] x=new float[N],kk=new float[N],v=new float[N],g_=new float[N];int z=0;float len=0f;for(int q=ia;q<f;q++){if(z>0)len+=S[q]-S[q-1];x[z]=len;kk[z]=Math.Abs(K[q]);g_[z++]=1f;}int c0=z;
   for(int q=0;q<m;q++){len+=q==0?(z>0?S[f]-S[f-1]:0f):(p[q]-p[q-1]).magnitude;x[z]=len;Vector2 a=q>0?p[q-1]:F(C[Math.Max(0,f-1)]),b=q<m-1?p[q+1]:F(C[Math.Min(n-1,t+1)]);float k=Math.Abs(Bend(a,p[q],b));if(k>Bendy)return No("tight "+k.ToString("0.00"));float w=c.L[q]+c.R[q];kk[z]=k*(w>7f?.85f:1f);g_[z++]=c.What[q]==0?car.Soft:1f;}
   for(int q=t+1;q<=ib;q++){len+=S[q]-S[q-1];x[z]=len;kk[z]=Math.Abs(K[q]);g_[z++]=1f;}
   int kerbs=0;for(int q=0;q<N;q++){v[q]=Math.Min(g_[q]<1f?car.SoftTop:car.Top,(float)Math.Sqrt(car.Lat*g_[q]/Math.Max(1e-4f,kk[q])));if(q>=c0&&q<c0+m)v[q]=Math.Min(v[q],Narrow(c.L[q-c0]+c.R[q-c0]));if(q>0&&g_[q]!=g_[q-1])kerbs++;}
   v[N-1]=Math.Min(v[N-1],V[ib]);for(int q=N-2;q>=0;q--)v[q]=Math.Min(v[q],(float)Math.Sqrt(v[q+1]*v[q+1]+2f*car.Brk*g_[q]*(x[q+1]-x[q])));v[0]=Math.Min(v[0],V[ia]);float time=kerbs*.12f;for(int q=1;q<N;q++){v[q]=Math.Min(v[q],(float)Math.Sqrt(v[q-1]*v[q-1]+2f*car.Acc*(.4f+.6f*g_[q])*(x[q]-x[q-1])));time+=(x[q]-x[q-1])*2f/Math.Max(1f,v[q]+v[q-1]);}
   c.Saves=T[ib]-T[ia]-time-(V[ib]-v[N-1])*.1f;c.Alley=true;return c.Saves<least?No("saves "+c.Saves.ToString("0.0")):c;}
  Cut No(string why){if(Why.Length<160)Why+=why+", ";return null;}

  // ---- a way somebody drove ----
  // From where they left the line to where they came back. body: a car went through there, so a little less air will do.
  public Cut Driven(IList<Vector3> way,float least){if(way==null||way.Count<3)return null;int a=Near(way[0],0,14f);if(a<0)return null;int b=Near(way[way.Count-1],a+4,14f);if(b<0||b-a<4||a<6||b>n-8)return null;if(gates!=null)for(int q=0;q<gates.Length;q++)if(gates[q]>S[a]-2f&&gates[q]<S[b]+2f)return null;List<Vector2> p=new List<Vector2>();for(int q=0;q<way.Count;q++)p.Add(F(way[q]));Cut good=null;for(int k=0;k<3;k++){Cut c=Draw(a,b,p,k==0?14f:k==1?24f:9f,least,1.1f);if(c!=null&&(good==null||c.Saves>good.Saves))good=c;}if(good!=null)good.By="you";return good;}
  // The line's point nearest to p from `from` on, not further than `most` from its middle (a street passed more than once: the first time). -1: none.
  int Near(Vector3 p,int from,float most){int i=-1;float bd=most*most;for(int q=from;q<n;q++){float x=C[q].x-p.x,z=C[q].z-p.z,d=x*x+z*z;if(d<bd){bd=d;i=q;}else if(i>=0&&d>bd+900f)break;}return i;}
 }
}
