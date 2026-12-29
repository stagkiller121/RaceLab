using System;
using System.Collections.Generic;
using UnityEngine;
namespace CitiesStreetRacing {
 // v32 professional races (user: "if it's a professional race, then have it generate those red and white curbs from the Race Day
 // assets. Also add those track barriers and make it connect through the entire track of where the racers are going so the racers
 // know where to go and don't go off track"). Here: where curbs, barriers and spectators stand along a course through the city.
 // Plain maths, no engine calls (VerifyV32.cs). ProShow.cs draws it, RoadClosure.cs closes the streets for it.

 // One connected run of barrier. P: the side that faces the track, on the road's own height, in the order that has the crowd on
 // the right hand; Out: level, away from the track; S: meters along it; Kind: which barrier (Rail, Block, Tires).
 public sealed class ProEdge {
  public const byte Rail=0,Block=1,Tires=2;
  public Vector3[] P,Out;public float[] S;public byte[] Kind;public bool Round,Left;public float Length;
  public int Piece(float s){int a=0,b=P.Length-2;while(a<b){int m=(a+b+1)/2;if(S[m]<=s)a=m;else b=m-1;}return a;}
  public Vector3 At(float s,out Vector3 way,out Vector3 away){s=Mathf.Clamp(s,0f,Length);int i=Piece(s);float t=(s-S[i])/Math.Max(.001f,S[i+1]-S[i]);way=P[i+1]-P[i];way.y=0f;way=ProTrack.Unit(way);away=ProTrack.Unit(Vector3.Lerp(Out[i],Out[i+1],t));return Vector3.Lerp(P[i],P[i+1],t);}
  // The stretches of one kind of barrier each: from, to (meters), kind.
  public List<float[]> Stretches(){List<float[]> l=new List<float[]>();for(int i=0;i+1<P.Length;i++){if(l.Count>0&&(int)l[l.Count-1][2]==Kind[i])l[l.Count-1][1]=S[i+1];else l.Add(new[]{S[i],S[i+1],Kind[i]});}return l;}
 }
 // A place where people stand and watch: At just behind the barrier, In towards the track, Along beside it.
 public struct ProSpot {public Vector3 At,In,Along;public int Point;public bool Grand;} // Grand: at the start or the finish

 public sealed class ProTrack {
  public static volatile bool On=true,Crowd=true,Auto=true; // "Curbs and barriers", "Spectators", "Professional races in the city"
  public static volatile Vector3[] Cars=new Vector3[0]; // where the cars of the races are now: the crowd cheers as they pass
  public const float Stand=.6f,Deep=.45f,Wall=2.6f; // the barrier's face: so far past the curb; how thick it is to a car, and how high
  public Vector3[] C,R;public float[] Half;public bool Closed;public ProEdge[] Edges=new ProEdge[0];public ProSpot[] Spots=new ProSpot[0];public bool[][] Has={new bool[0],new bool[0]}; // Has[0] left, [1] right: there is a barrier at this point
  public float Metres; // of barrier, all of it
  public int N{get{return C.Length;}}
  public static Vector3 Unit(Vector3 v){float m=Mathf.Sqrt(v.x*v.x+v.y*v.y+v.z*v.z);return m<1e-5f?Vector3.forward:v/m;}
  static float Flat(Vector3 a,Vector3 b){float x=a.x-b.x,z=a.z-b.z;return Mathf.Sqrt(x*x+z*z);}
  // How wide the course is at each point, eased: from a wide street into a narrow one the barrier closes in at 1 m in 4.
  public static float[] Ease(float[] half,bool closed){int n=half.Length;float[] w=(float[])half.Clone();for(int pass=0;pass<(closed?2:1);pass++){for(int i=closed?0:1;i<n;i++)w[i]=Math.Min(w[i],w[(i-1+n)%n]+1f);for(int i=closed?n-1:n-2;i>=0;i--)w[i]=Math.Min(w[i],w[(i+1)%n]+1f);}return w;}

  // c, r: the middle of the course every 4 m or so and the way to its right; half: from there to the curb; open: no barrier here (a
  // tunnel has walls); ground: people can stand beside it; from, to: the points of the start and the finish.
  public static ProTrack Make(Vector3[] c,Vector3[] r,float[] half,bool[] open,bool[] ground,bool closed,int from,int to){int n=c.Length;ProTrack t=new ProTrack{C=c,R=r,Closed=closed};if(n<4)return t;t.Half=Ease(half,closed);
   List<ProEdge> l=new List<ProEdge>();byte[][] kind={new byte[n],new byte[n]};t.Kinds(kind,from,to);t.Has=new[]{new bool[n],new bool[n]};Vector3[][] at=new Vector3[2][];
   for(int side=0;side<2;side++){at[side]=new Vector3[n];float g=side==0?-1f:1f;for(int i=0;i<n;i++){Vector3 q=at[side][i]=c[i]+r[i]*(g*(t.Half[i]+Stand));t.Has[side][i]=(open==null||!open[i])&&t.Free(q,i,.12f,true);}}
   t.Watch(at,kind,ground,from,to);
   for(int side=0;side<2;side++)t.Join(at[side],t.Has[side],open,kind[side],side==0,l);
   t.Edges=l.ToArray();foreach(ProEdge e in l)t.Metres+=e.Length;
   // (nobody stands where the barrier turned out to have a hole)
   List<ProSpot> s=new List<ProSpot>();foreach(ProSpot p in t.Spots)if(t.Behind(p.At,3.2f))s.Add(p);t.Spots=s.ToArray();return t;}
  bool Behind(Vector3 p,float far){foreach(ProEdge e in Edges)for(int i=0;i+1<e.P.Length;i++)if(Near(p,e.P[i],e.P[i+1])<far)return true;return false;}
  static float Near(Vector3 p,Vector3 a,Vector3 b){float dx=b.x-a.x,dz=b.z-a.z,l=dx*dx+dz*dz,t=l<1e-6f?0f:Mathf.Clamp01(((p.x-a.x)*dx+(p.z-a.z)*dz)/l),x=p.x-a.x-dx*t,z=p.z-a.z-dz*t;return Mathf.Sqrt(x*x+z*z);}

  // Is q clear of the whole course (a course may come by the same place twice)? slack: how far inside its edge still counts as clear.
  // own: q belongs to point `i`; along a street the course has been on before, the barrier that stands there already is enough.
  bool Free(Vector3 q,int i,float slack,bool own){int n=N;for(int j=0;j<n;){Vector3 a=C[j];float d=Flat(q,a),need=Half[j]+Stand;if(d>need+9f){j+=Math.Max(1,(int)((d-need-5f)/5f));continue;}
    if(Math.Abs(a.y-q.y)>4.5f){j++;continue;}int k=j+1<n?j+1:Closed?0:-1;if(k>=0){Vector3 b=C[k];if(Flat(a,b)<12f){float t=Along(q,a,b);d=Near(q,a,b);need=Mathf.Lerp(Half[j],Half[k],t)+Stand;}}
    if(d<need-slack)return false;if(own&&d<need+slack){int gap=Math.Abs(i-j);if(Closed)gap=Math.Min(gap,n-gap);if(gap>12&&j<i)return false;}j++;}
   return true;}
  static float Along(Vector3 p,Vector3 a,Vector3 b){float dx=b.x-a.x,dz=b.z-a.z,l=dx*dx+dz*dz;return l<1e-6f?0f:Mathf.Clamp01(((p.x-a.x)*dx+(p.z-a.z)*dz)/l);}
  // Straight from one of its points to the next that is left: not across the course.
  bool Clear(Vector3 a,Vector3 b){float d=Flat(a,b);int n=Mathf.CeilToInt(d);for(int k=1;k<n;k++)if(!Free(Vector3.Lerp(a,b,k/(float)n),0,.5f,false))return false;return true;}
  // Round the outside of a corner between two points of the course: the places in between (null: it isn't one, or something is in the way).
  List<Vector3> Round(Vector3[] at,int a,int b){Vector3 x=at[a]-C[a],y=at[b]-C[b];x.y=y.y=0f;float g=Vector3.Dot(Unit(x),Unit(y));if(g>.985f)return null;float d=Flat(at[a],at[b]),o=(float)Math.Acos(Mathf.Clamp(g,-1f,1f));if(d<2.5f||Flat(C[a],C[b])>9f)return null;int n=Math.Max(2,Mathf.CeilToInt(o*x.magnitude/3f));List<Vector3> l=new List<Vector3>();float turn=(x.z*y.x-x.x*y.z)>0f?1f:-1f,lx=x.magnitude,ly=y.magnitude;for(int k=1;k<n;k++){float t=k/(float)n,w=o*t*turn,s=Mathf.Sin(w),c=Mathf.Cos(w);Vector3 u=Unit(x);Vector3 p=Vector3.Lerp(C[a],C[b],t)+new Vector3(u.x*c+u.z*s,0f,u.z*c-u.x*s)*Mathf.Lerp(lx,ly,t);if(!Free(p,0,.5f,false))return null;l.Add(p);}return l;}
  void Join(Vector3[] at,bool[] has,bool[] open,byte[] kind,bool left,List<ProEdge> l){int n=N;List<int> on=new List<int>();for(int i=0;i<n;i++)if(has[i])on.Add(i);if(on.Count<2)return;int m=on.Count;bool[] link=new bool[m]; // link[k]: from on[k] to the next one
   for(int k=0;k<m;k++){int a=on[k],b=on[(k+1)%m];if(k==m-1&&!Closed)continue;bool ok=true;if(open!=null)for(int j=a;ok&&j!=b;j=(j+1)%n)ok=!open[j];link[k]=ok&&Flat(at[a],at[b])<60f&&(b==(a+1)%n&&(Flat(at[a],at[b])<5f||Round(at,a,b)!=null)||Clear(at[a],at[b]));}
   int first=-1;for(int k=0;k<m;k++)if(!link[k]){first=(k+1)%m;break;}bool round=first<0;if(round)first=0;
   List<int> run=new List<int>();for(int k=0;k<m;k++){int j=(first+k)%m;run.Add(on[j]);if(!link[j]||round&&k==m-1){if(round)run.Add(on[first]);Run(run,at,kind,left,round,l);run.Clear();}}}
  void Run(List<int> run,Vector3[] at,byte[] kind,bool left,bool round,List<ProEdge> l){List<Vector3> p=new List<Vector3>();List<byte> q=new List<byte>();int was=-1;foreach(int i in run){if(was>=0&&i==(was+1)%N){List<Vector3> o=Round(at,was,i);if(o!=null)foreach(Vector3 v in o){p.Add(v);q.Add(kind[was]);}}was=i;if(p.Count>0&&Flat(p[p.Count-1],at[i])<.35f)continue;p.Add(at[i]);q.Add(kind[i]);}if(round&&p.Count>1&&Flat(p[0],p[p.Count-1])<.35f)p[p.Count-1]=p[0];else if(round&&p.Count>1)p.Add(p[0]);while(q.Count<p.Count)q.Add(q[q.Count-1]);
   if(p.Count<2)return;if(left){p.Reverse();q.Reverse();for(int i=0;i+1<q.Count;i++)q[i]=q[i+1];} /* (the kind belongs to the piece after a point) */int n=p.Count;ProEdge e=new ProEdge{P=p.ToArray(),Kind=q.ToArray(),Out=new Vector3[n],S=new float[n],Round=round,Left=left};for(int i=1;i<n;i++)e.S[i]=e.S[i-1]+(p[i]-p[i-1]).magnitude;e.Length=e.S[n-1];if(e.Length<3f)return;
   for(int i=0;i<n;i++){Vector3 a=i>0?p[i]-p[i-1]:round?p[0]-p[n-2]:Vector3.zero,b=i+1<n?p[i+1]-p[i]:round?p[1]-p[0]:Vector3.zero;a.y=b.y=0f;Vector3 d=(a.sqrMagnitude<1e-6f?Vector3.zero:Unit(a))+(b.sqrMagnitude<1e-6f?Vector3.zero:Unit(b));if(d.sqrMagnitude<1e-4f)d=b.sqrMagnitude>1e-6f?b:a;d=Unit(d);e.Out[i]=new Vector3(d.z,0f,-d.x);}
   Tidy(e);l.Add(e);}
  // No kind of barrier for less than 14 m: it takes on the one before it.
  static void Tidy(ProEdge e){for(int pass=0;pass<3;pass++){List<float[]> s=e.Stretches();if(s.Count<2)return;bool any=false;for(int k=0;k<s.Count&&!any;k++)if(s[k][1]-s[k][0]<14f){byte to=(byte)s[k>0?k-1:k+1][2];for(int i=0;i<e.P.Length;i++)if(e.S[i]>=s[k][0]-.01f&&e.S[i]<s[k][1]-.01f)e.Kind[i]=to;any=true;}if(!any)return;pass--;if(s.Count>400)return;}}

  // Tires on the outside of tight bends, concrete at the start and the finish, a rail with a fence everywhere else.
  void Kinds(byte[][] kind,int from,int to){int n=N;for(int i=0;i<n;i++){float k=Bend(i);if(Math.Abs(k)<1f/42f)continue;int side=k>0f?0:1;for(int q=-2;q<=4;q++){int j=i+q;if(Closed)j=(j+n)%n;else if(j<0||j>=n)continue;kind[side][j]=ProEdge.Tires;}}
   foreach(int m in new[]{from,to})for(int q=-10;q<=14;q++){int j=m+q;if(Closed)j=((j%n)+n)%n;else if(j<0||j>=n)continue;for(int s=0;s<2;s++)if(kind[s][j]==ProEdge.Rail)kind[s][j]=ProEdge.Block;}}
  // 1/radius over 24 m, + to the right.
  public float Bend(int i){int n=N,a=i-3,b=i+3;if(Closed){a=(a+n)%n;b%=n;}else{a=Math.Max(0,a);b=Math.Min(n-1,b);}if(a==i||b==i)return 0f;return EngineRules.Curvature(C[a],C[i],C[b]);}

  // Where people watch from: both sides at the start and the finish, then every 170 m or so, best on the outside of a bend.
  void Watch(Vector3[][] at,byte[][] kind,bool[] ground,int from,int to){List<ProSpot> l=new List<ProSpot>();int n=N;foreach(int m in from==to?new[]{from}:new[]{from,to})for(int s=0;s<2;s++)for(int q=2;q<12;q++)if(Spot(at,ground,m+q,s,true,l)){Fence(kind,m+q,s);break;}
   const int every=42;for(int a=every/2;a+4<n;a+=every){int best=-1,bs=0;float top=-1f;for(int q=-14;q<=14;q++)for(int s=0;s<2;s++){int i=a+q;if(i<2||i>=n-2)continue;float k=Bend(i),v=Mathf.Clamp01(Math.Abs(k)*50f)*(k>0f==(s==0)?1f:.25f)+(s==(a/every&1)?.2f:0f)-Math.Abs(q)*.008f;if(v>top&&Stands(at,ground,i,s)){top=v;best=i;bs=s;}}
     if(best>=0&&Spot(at,ground,best,bs,false,l))Fence(kind,best,bs);}
   Spots=l.ToArray();}
  bool Stands(Vector3[][] at,bool[] ground,int i,int s){int n=N;for(int q=-2;q<=2;q++){int j=i+q;if(Closed)j=((j%n)+n)%n;else if(j<0||j>=n)return false;if(!Has[s][j]||ground!=null&&!ground[j])return false;if((q&1)==0&&!Free(at[s][j]+R[j]*((s==0?-1f:1f)*3.4f),j,0f,false))return false;}i=((i%n)+n)%n;Vector3 o=R[i]*(s==0?-1f:1f),w=new Vector3(o.z,0f,-o.x)*8.7f;return Free(at[s][i]+o*1.2f+w,i,0f,false)&&Free(at[s][i]+o*1.2f-w,i,0f,false);}
  bool Spot(Vector3[][] at,bool[] ground,int i,int s,bool grand,List<ProSpot> l){if(!Stands(at,ground,i,s))return false;i=((i%N)+N)%N;Vector3 out_=R[i]*(s==0?-1f:1f),p=at[s][i]+out_*1.5f;foreach(ProSpot o in l)if(Flat(o.At,p)<(grand?14f:45f)&&Math.Abs(o.At.y-p.y)<4f)return false;l.Add(new ProSpot{At=p,In=-out_,Along=new Vector3(out_.z,0f,-out_.x),Point=i,Grand=grand});return true;}
  // (tires are too deep to look over: concrete with a fence where people stand)
  void Fence(byte[][] kind,int i,int s){for(int q=-3;q<=3;q++){int j=i+q;if(Closed)j=((j%N)+N)%N;else if(j<0||j>=N)continue;kind[s][j]=ProEdge.Block;}}
  // Where somebody of the crowd at a spot stands (u: along it -1 to 1, v: how far back 0 to 1).
  public static Vector3 Place(ProSpot s,float u,float v){return s.At+s.Along*(u*8.5f)-s.In*(v*1.1f);}

  // ---- the course of a race in the city, and of one in racer mode ----
  public static ProTrack Of(RaceCourse k){if(k==null||!k.Ready)return null;int n=k.LapPoints;Vector3[] c=new Vector3[n],r=new Vector3[n];float[] h=new float[n];bool[] open=new bool[n],ground=new bool[n];int end=0;for(int i=0;i<n;i++){c[i]=k.C[i];r[i]=k.R[i];h[i]=k.Pave[i];open[i]=k.Tunnel[i];ground[i]=!k.Raised[i]&&!(k.Deck!=null&&k.Deck[i])&&!k.Tunnel[i];if(k.S[i]<=k.FinishAt)end=i;}return Make(c,r,h,open,ground,k.Closed,0,k.Closed?0:end);}
  // The course gets solid sides where its barriers stand.
  public void Walls(RaceCourse k){int n=k.LapPoints;if(n!=N)return;for(int j=0;j<k.Count;j++){int i=j%n;float w=Half[i]+Stand;if(Has[0][i]){k.WallL[j]=Math.Min(k.WallL[j],w);k.Lo[j]=Math.Min(k.O[j],Math.Max(k.Lo[j],-(w-.15f-RaceCourse.CarHalf)));}if(Has[1][i]){k.WallR[j]=Math.Min(k.WallR[j],w);k.Hi[j]=Math.Max(k.O[j],Math.Min(k.Hi[j],w-.15f-RaceCourse.CarHalf));}if(Has[0][i]&&Has[1][i])k.Wall[j]=Math.Min(k.Wall[j],w);}k.Fenced=true;}
  // half: from the middle to the curb at each point of the line. first..: which part of it is the course (a lap, or all of it).
  public static ProTrack Of(RmLine l,float[] half,bool[] tunnel,bool[] ground,int first,int count,bool closed,int finish){count=Math.Min(count,l.N-first);if(count<4)return null;Vector3[] c=new Vector3[count],r=new Vector3[count];float[] h=new float[count];bool[] o=new bool[count],g=new bool[count];Array.Copy(l.C,first,c,0,count);Array.Copy(l.R,first,r,0,count);Array.Copy(half,first,h,0,count);Array.Copy(tunnel,first,o,0,count);Array.Copy(ground,first,g,0,count);return Make(c,r,h,o,g,closed,0,closed?0:Mathf.Clamp(finish-first,0,count-1));}
  // One lap of a line that goes round: from where to where (the point after the last one lies on the first). null: it doesn't close.
  public static int[] Lap(RmLine l,float lap){int a=Math.Min(l.N-1,12),z=a+Mathf.RoundToInt(lap/RmLine.Step),best=-1;float bd=9f;for(int i=Math.Max(a+20,z-25);i<=Math.Min(l.N-1,z+25);i++){float d=Flat(l.C[i],l.C[a]);if(d<bd&&Math.Abs(l.C[i].y-l.C[a].y)<4f){bd=d;best=i;}}return best<0?null:new[]{a,best-a};}
  // Racer mode's solid walls: pieces of a few points each, so that a car only looks at those beside it.
  public List<RmRoad> Roads(){List<RmRoad> l=new List<RmRoad>();foreach(ProEdge e in Edges)for(int i=0;i+1<e.P.Length;i+=8){int n=Math.Min(9,e.P.Length-i);Vector3[] c=new Vector3[n];for(int k=0;k<n;k++)c[k]=e.P[i+k]+e.Out[i+k]*(Deep*.5f);RmRoad r=new RmRoad{Half=Deep*.5f,Kerb=Deep*.5f,WallTop=Wall,C=c,RailL=new bool[n],RailR=new bool[n]};for(int k=0;k<n;k++)r.RailL[k]=r.RailR[k]=true;r.Bound();l.Add(r);}return l;}

  // ---- the settings, at the end of the panel's file ----
  public static void Write(System.IO.BinaryWriter w){w.Write((byte)((On?1:0)|(Crowd?2:0)|(Auto?4:0)));}
  public static void Read(System.IO.BinaryReader r){int b=r.ReadByte();On=(b&1)!=0;Crowd=(b&2)!=0;Auto=(b&4)!=0;}
 }

 // The shape of a barrier as the game has it (64 m long, along z), laid along an edge. The game's own have their front at +x: Turn puts the crowd there.
 public sealed class ProShape {
  public const float Long=64f;public Vector3[] V,N;public Vector2[] U;public int[] T;public float Shift; // Shift: moved outwards by this, so that nothing of it stands on the track
  public bool Fits{get{if(V==null||N==null||U==null||T==null||V.Length<4||N.Length!=V.Length||U.Length!=V.Length||T.Length<3)return false;float lo=1e9f,hi=-1e9f,x=0f,y=0f;foreach(Vector3 p in V){lo=Math.Min(lo,p.z);hi=Math.Max(hi,p.z);x=Math.Max(x,Math.Abs(p.x));y=Math.Max(y,Math.Abs(p.y));}return Math.Abs(lo+Long*.5f)<1f&&Math.Abs(hi-Long*.5f)<1f&&x<4f&&y<8f;}}
  public void Turn(){for(int i=0;i<V.Length;i++){V[i]=new Vector3(-V[i].x,V[i].y,-V[i].z);N[i]=new Vector3(-N[i].x,N[i].y,-N[i].z);}}
  // Its foot (what is lower than a car) stands behind the face of the barrier; a fence may lean in over it.
  public void Settle(){float lo=0f;foreach(Vector3 p in V)if(p.y<1.4f)lo=Math.Min(lo,p.x);Shift=-lo;}
  public void Lay(ProEdge e,float from,float to,List<Vector3> p,List<Vector3> n,List<Vector2> u,List<int> t){float len=Math.Min(Long,to-from);if(len<.5f)return;int at=p.Count;Dictionary<float,Vector3[]> rows=new Dictionary<float,Vector3[]>();
   for(int i=0;i<V.Length;i++){float z=Mathf.Clamp(V[i].z+Long*.5f,0f,len);Vector3[] f;if(!rows.TryGetValue(z,out f)){Vector3 way,away,q=e.At(from+z,out way,out away);rows[z]=f=new[]{q,new Vector3(-away.z,0f,away.x),away};}p.Add(f[0]+f[2]*(V[i].x+Shift)+Vector3.up*V[i].y);n.Add(f[2]*N[i].x+Vector3.up*N[i].y+f[1]*N[i].z);u.Add(U[i]);}
   for(int k=0;k+2<T.Length;k+=3){int a=T[k],b=T[k+1],c=T[k+2];if(len<Long-.01f&&V[a].z+Long*.5f>=len-.01f&&V[b].z+Long*.5f>=len-.01f&&V[c].z+Long*.5f>=len-.01f)continue; /* (cut off at the end of the stretch) */t.Add(at+a);t.Add(at+b);t.Add(at+c);}}
 }
}
