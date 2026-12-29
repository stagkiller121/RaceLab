using System;
using System.Collections.Generic;
using UnityEngine;
namespace CitiesStreetRacing {
 // Racer mode: the races and the other drivers (v19). A race is a list of checkpoints on the city's streets - laid out
 // here on whatever street network the player has built, or taken from a route of their own from the Race maker. The
 // drivers use the same car (RacerModeCar.cs) as the player, with a head for traffic, corners and nitro. Plain maths:
 // only RmGraph.Read touches the game.
 public sealed class RmGraph {
  public readonly HashSet<ushort> Gravel=new HashSet<ushort>(); // v28: the streets that are gravel roads
  public struct Edge {public int To;public ushort Seg;public float Len,Half;public bool Back,Against,Shut;} // Back: along it the other way round; Against: against a one-way street; Shut: a tunnel (races stay out of them)
  public readonly List<Vector3> P=new List<Vector3>();public readonly List<List<Edge>> Out=new List<List<Edge>>();
  public int Add(Vector3 p){P.Add(p);Out.Add(new List<Edge>(4));return P.Count-1;}
  public void Join(int a,int b,ushort seg,float len,float half,int way=0,bool shut=false){Out[a].Add(new Edge{To=b,Seg=seg,Len=len,Half=half,Against=way<0,Shut=shut});Out[b].Add(new Edge{To=a,Seg=seg,Len=len,Half=half,Back=true,Against=way>0,Shut=shut});} // way: 0 both ways, 1 only a to b, -1 only b to a
  float[] dist;int[] from,via;int[] mark;int turn;readonly List<int> reached=new List<int>();float[] key=new float[256];int[] who=new int[256];int waiting; // (a heap in two plain arrays: in this engine several times as fast as a list of pairs)
  public float Dist(int n){return mark!=null&&n<mark.Length&&mark[n]==turn?dist[n]:float.MaxValue;}
  public List<int> Reached{get{return reached;}}
  // The ways out of `a`, as far as `most` metres (or until `goal` is reached).
  public void Spread(int a,float most,int goal=-1){if(dist==null||dist.Length<P.Count){dist=new float[P.Count];from=new int[P.Count];via=new int[P.Count];mark=new int[P.Count];turn=0;}turn++;reached.Clear();waiting=0;bool aim=goal>=0;float gx=0f,gy=0f,gz=0f;if(aim){Vector3 g=P[goal];gx=g.x;gy=g.y;gz=g.z;}
   mark[a]=turn;dist[a]=0f;from[a]=via[a]=-1;Push(aim?Fly(a,goal):0f,a);
   while(waiting>0){float top=key[0];int n=Pop();float d=dist[n],est=top;if(aim){Vector3 p=P[n];float x=p.x-gx,y=p.y-gy,z=p.z-gz;est=d+Mathf.Sqrt(x*x+y*y+z*z)*.98f;if(top>est+.01f)continue;}else if(top>d+.01f)continue;reached.Add(n);if(n==goal)return;if(est>most)continue;List<Edge> l=Out[n];
    for(int i=0;i<l.Count;i++){Edge e=l[i];if(e.Shut||banAt>=0&&Banned(n,e))continue;float c=e.Len;if(Dear!=null&&Dear.Contains(e.Seg))c*=2.6f;if(e.Against)c*=1.7f;if(e.Half<5f)c*=1.25f;c+=d;int to=e.To;if(mark[to]==turn&&c>=dist[to]-.01f)continue;mark[to]=turn;dist[to]=c;from[to]=n;via[to]=i;if(aim){Vector3 p=P[to];float x=p.x-gx,y=p.y-gy,z=p.z-gz;c+=Mathf.Sqrt(x*x+y*y+z*z)*.98f;}Push(c,to);}}}
  internal HashSet<ushort> Dear; // v29: streets to stay out of when there are others (RmStreets)
  // The streets of the way the last search found from a to b.
  internal bool Last(int a,int b,List<Edge> into){if(mark==null||mark[b]!=turn)return false;int at=into.Count,guard=0;for(int n=b;n!=a;n=from[n]){if(n<0||guard++>5000)return false;into.Insert(at,Out[from[n]][via[n]]);}return true;}
  float Fly(int a,int b){return (P[a]-P[b]).magnitude*.98f;}
  void Push(float v,int n){if(waiting==key.Length){Array.Resize(ref key,waiting*2);Array.Resize(ref who,waiting*2);}int i=waiting++;while(i>0){int p=(i-1)/2;if(key[p]<=v)break;key[i]=key[p];who[i]=who[p];i=p;}key[i]=v;who[i]=n;}
  int Pop(){int top=who[0],n=--waiting,i=0;if(n==0)return top;float v=key[n];int w=who[n];for(;;){int s=i*2+1;if(s>=n)break;if(s+1<n&&key[s+1]<key[s])s++;if(key[s]>=v)break;key[i]=key[s];who[i]=who[s];i=s;}key[i]=v;who[i]=w;return top;}
  // The streets from a to b (added to `into`); false: there is no way.
  public bool Way(int a,int b,List<Edge> into,float most=1e9f){if(a==b)return true;Spread(a,most,b);if(mark[b]!=turn)return false;int at=into.Count;for(int n=b;n!=a;n=from[n])into.Insert(at,Out[from[n]][via[n]]);return true;}
  // On from where `into` ends, without turning round on the spot: not back along the street it came by, nor by one that
  // doubles back beside it - unless there is no other way, or that is a detour of more than 900 m.
  int banAt=-1;ushort banSeg;Vector3 banDir;
  bool Banned(int n,Edge e){if(n!=banAt)return false;if(e.Seg==banSeg)return true;Vector3 d=P[e.To]-P[n];d.y=0f;return d.x*banDir.x+d.z*banDir.z<-.87f*d.magnitude;}
  void Ban(int a,Edge last){int o=-1;foreach(Edge e in Out[a])if(e.Seg==last.Seg&&e.Back!=last.Back)o=e.To;banDir=o>=0?P[a]-P[o]:Vector3.zero;banDir.y=0f;banDir.Normalize();banSeg=last.Seg;banAt=a;}
  // (as Spread, but not back where `last` came from)
  public void SpreadOn(int a,float most,Edge last,int goal=-1){Ban(a,last);try{Spread(a,most,goal);}finally{banAt=-1;}}
  // (never a search over the whole city for it: no further than the way that is allowed)
  public bool WayOn(int a,int b,List<Edge> into){if(a==b)return true;if(into.Count==0)return Way(a,b,into);Edge last=into[into.Count-1];float most=(P[b]-P[a]).magnitude+900f;SpreadOn(a,most,last,b);
   if(!(Dist(b)<=most)){Spread(a,1e9f,b);most=Dist(b);if(most>=float.MaxValue)return false;most+=900f;SpreadOn(a,most,last,b);if(!(Dist(b)<=most))Spread(a,1e9f,b);}
   int at=into.Count;for(int n=b;n!=a;n=from[n])into.Insert(at,Out[from[n]][via[n]]);return true;}
  // On from `a` to a place that may lie half way along a street (the Race maker puts checkpoints anywhere on a road): then
  // through that street, or the others would turn off before it. was: the place before it. The junction it ends at; -1: there is no way.
  public int Through(int a,Vector3 was,Vector3 to,Func<ushort,RmRoad> road,List<Edge> into){int b=Nearest(to),f;if(b<0)return -1;Edge on;if((P[b]-to).sqrMagnitude<144f||!Street(to,road,out f,out on))return WayOn(a,b,into)?b:-1;
   List<Edge> best=null;float least=float.MaxValue;int end=-1;for(int k=0;k<2;k++){int s=k==0?f:on.To,z=k==0?on.To:f;List<Edge> w=new List<Edge>();if(into.Count>0)w.Add(into[into.Count-1]);int had=w.Count;if(!WayOn(a,s,w))continue;
     if(w.Count>0&&w[w.Count-1].Seg==on.Seg&&(w.Count>had||(P[a]-was).sqrMagnitude>(P[a]-to).sqrMagnitude))z=s;else foreach(Edge e in Out[s])if(e.Seg==on.Seg&&e.To==z){w.Add(e);break;} /* (come by that street already: that was it) */
     float c=0f;for(int i=had;i<w.Count;i++)c+=w[i].Len*(w[i].Against?1.7f:1f);if(had>0&&w.Count>had&&w[had].Seg==w[0].Seg)c+=900f; /* (rather round the block than turned on the spot) */if(c<least){least=c;best=w;end=z;if(had>0)best.RemoveAt(0);}}
   if(best==null)return WayOn(a,b,into)?b:-1;into.AddRange(best);return end;}
  // The streets of a race: from its start (or on from where `way` ends) through the checkpoints in this order, and a little
  // way on past the finish, to slow down in. legs: how many streets lie before each. False: there is no way.
  public bool Lay(RmEvent e,List<int> order,Func<ushort,RmRoad> road,List<Edge> way,List<int> legs,List<Vector3> gates){int at=way.Count>0?way[way.Count-1].To:Nearest(e.Start),f;if(at<0)return false;
   // (a start half way along a street: off along that street, the way the grid was pointed)
   Edge on;if(way.Count==0&&(P[at]-e.Start).sqrMagnitude>144f&&Street(e.Start,road,out f,out on)){Vector3 d=P[on.To]-P[f];int s=d.x*e.Facing.x+d.z*e.Facing.z>=0f?f:on.To,z=s==f?on.To:f;foreach(Edge o in Out[s])if(o.Seg==on.Seg&&o.To==z){way.Add(o);at=z;break;}}
   Vector3 was=e.Start;int laps=e.Loop?e.Laps:1,node=at,had=way.Count,skip=-1,lapWay=0,lapLegs=0;for(int lap=0;lap<laps;lap++){
    // v32: round a track with barriers every lap goes the same way (skip: how much of the first lap lies before it closes; -1: not such a race)
    if(lap==1&&e.Pro&&way.Count>4){lapWay=way.Count;lapLegs=legs.Count;Edge a=way[0],z=way[lapWay-1];skip=z.Seg==a.Seg&&z.Back==a.Back?1:had==0&&z.To==node&&z.Seg!=a.Seg?0:-1;}
    if(lap>0&&skip>=0){for(int k=skip;k<lapWay;k++)way.Add(way[k]);for(int k=0;k<lapLegs;k++){legs.Add(legs[k]+lap*(lapWay-skip));gates.Add(gates[k]);}at=way[way.Count-1].To;continue;}
    foreach(int c in order){int to=Through(at,was,e.Cp[c],road,way);if(to<0)return false;at=to;was=e.Cp[c];legs.Add(way.Count);gates.Add(was);}}
   if(way.Count==0)return false;
   if(skip>=0){for(int k=0;k<4&&skip+k<lapWay;k++)way.Add(way[skip+k]);return true;} /* (and on round it to slow down) */
   for(int k=0;k<4;k++){Edge last=way[way.Count-1];int best=-1;float bs=-2f;List<Edge> o=Out[at];Vector3 from=P[at];foreach(Edge b in o)if(b.Seg==last.Seg)from=P[b.To];for(int q=0;q<o.Count;q++){if(o[q].Shut||o[q].Seg==last.Seg)continue;float s=Vector3.Dot((P[o[q].To]-P[at]).normalized,(P[at]-from).normalized);if(s>bs){bs=s;best=q;}}if(best<0)break;way.Add(o[best]);at=o[best].To;}
   return true;}
  // The street a place lies on, as the way out of one of its ends (false: on none).
  public bool Street(Vector3 at,Func<ushort,RmRoad> road,out int from,out Edge on){from=-1;on=default(Edge);float bd=14f;for(int i=0;i<P.Count;i++){float x=P[i].x-at.x,z=P[i].z-at.z;if(x*x+z*z>160f*160f)continue;
     foreach(Edge e in Out[i]){if(e.Back||e.Shut)continue;RmRoad r=road(e.Seg);int k;float t,lat;if(r==null||r.C==null||!r.Find(at.x,at.z,out k,out t,out lat))continue;float off=Math.Abs(lat)+4f*Math.Max(0f,Math.Abs(Mathf.Lerp(r.C[k].y,r.C[k+1].y,t)-at.y)-2f);if(off<bd){bd=off;on=e;from=i;}}}return from>=0;}
  // The last street of the way Spread found to n.
  public Edge Into(int n){return Out[from[n]][via[n]];}
  public int Nearest(Vector3 p,float most=1e9f,int ways=1){int best=-1;float b=most*most;for(int i=0;i<P.Count;i++){float d=(P[i]-p).sqrMagnitude;if(d<b&&Open(i)>=ways){b=d;best=i;}}return best;}
  public int Open(int n){int k=0;foreach(Edge e in Out[n])if(!e.Shut)k++;return k;}

  // The city's streets as they are now (Unity's thread; a few milliseconds).
  internal static RmGraph Read(){RmGraph g=new RmGraph();NetManager nm=NetManager.instance;Dictionary<ushort,int> at=new Dictionary<ushort,int>();NetSegment[] segs=nm.m_segments.m_buffer;bool left=SimulationManager.instance.m_metaData!=null&&SimulationManager.instance.m_metaData.m_invertTraffic==SimulationMetaData.MetaBool.True;RmHooks.Side=left?-1f:1f;
   for(int i=1;i<segs.Length;i++){if((segs[i].m_flags&(NetSegment.Flags.Created|NetSegment.Flags.Deleted))!=NetSegment.Flags.Created||(segs[i].m_flags&NetSegment.Flags.Collapsed)!=0)continue;NetInfo info=segs[i].Info;if(info==null||!(info.m_netAI is RoadBaseAI)||info.m_lanes==null)continue;
    int f=0,b=0;foreach(NetInfo.Lane l in info.m_lanes)if((l.m_vehicleType&VehicleInfo.VehicleType.Car)!=0&&(l.m_laneType&(NetInfo.LaneType.Vehicle|NetInfo.LaneType.TransportVehicle))!=0){if((l.m_finalDirection&NetInfo.Direction.Forward)!=0)f++;if((l.m_finalDirection&NetInfo.Direction.Backward)!=0)b++;}if(f+b==0)continue;
    int way=f>0&&b>0?0:f>0?1:-1;if((segs[i].m_flags&NetSegment.Flags.Invert)!=0)way=-way;int a=Node(g,at,segs[i].m_startNode),c=Node(g,at,segs[i].m_endNode);g.Join(a,c,(ushort)i,Mathf.Max(4f,segs[i].m_averageLength),info.m_halfWidth,way,info.m_netAI.IsUnderground());if((info.m_setVehicleFlags&Vehicle.Flags.OnGravel)!=0)g.Gravel.Add((ushort)i);}
   return g;}
  static int Node(RmGraph g,Dictionary<ushort,int> at,ushort id){int n;if(!at.TryGetValue(id,out n))at[id]=n=g.Add(NetManager.instance.m_nodes.m_buffer[id].m_position);return n;}
 }

 // The line a driver follows: along the right-hand side of each street, smoothed through the junctions.
 public sealed class RmPath {
  public Vector3[] P;public float[] S,Bend,Room;public float Length; // S metres along; Bend 1/radius; Room to either side
  public static RmPath Along(List<RmGraph.Edge> way,Func<ushort,RmRoad> road,float side){List<Vector3> p=new List<Vector3>();List<float> room=new List<float>();
   for(int i=0;i<way.Count;i++){RmRoad r=road(way[i].Seg);if(r==null||r.C==null)continue;float before=i>0?way[i-1].Half+2f:3f,after=i+1<way.Count?way[i+1].Half+2f:3f,len=r.Length;float cut=Math.Min(1f,len*.35f/Math.Max(before,after));before*=cut;after*=cut;float keep=way[i].Against?0f:Math.Min(r.Kerb*.42f,4f)*side;
    int n=Mathf.Max(1,Mathf.CeilToInt((len-before-after)/9f));for(int k=0;k<=n;k++){float s=Mathf.Lerp(before,len-after,k/(float)n);if(way[i].Back)s=len-s;int j=0;while(j<r.C.Length-2&&r.At[j+1]<s)j++;float t=Mathf.Clamp01((s-r.At[j])/Math.Max(.01f,r.At[j+1]-r.At[j]));Vector3 c=Vector3.Lerp(r.C[j],r.C[j+1],t),d=r.C[j+1]-r.C[j];d.y=0f;d.Normalize();if(way[i].Back)d=-d;p.Add(c+new Vector3(d.z,0f,-d.x)*keep-Vector3.up*r.Sink);room.Add(Math.Max(1f,r.Kerb-1.2f));}}
   return Make(p,room);}
  public static RmPath Make(List<Vector3> p,List<float> room){if(p.Count<2)return null;
   for(int pass=0;pass<2;pass++){List<Vector3> q=new List<Vector3>{p[0]};List<float> w=new List<float>{room[0]};for(int i=0;i+1<p.Count;i++){q.Add(Vector3.Lerp(p[i],p[i+1],.25f));w.Add(room[i]);q.Add(Vector3.Lerp(p[i],p[i+1],.75f));w.Add(room[i+1]);}q.Add(p[p.Count-1]);w.Add(room[p.Count-1]);p=q;room=w;}
   // evenly spaced, 5 m apart
   List<Vector3> e=new List<Vector3>{p[0]};List<float> er=new List<float>{room[0]};float left=5f;for(int i=0;i+1<p.Count;i++){Vector3 a=p[i],b=p[i+1];float l=(b-a).magnitude,at=0f;while(l-at>=left){at+=left;left=5f;e.Add(Vector3.Lerp(a,b,at/l));er.Add(room[i]);}left-=l-at;}if((e[e.Count-1]-p[p.Count-1]).magnitude>1f){e.Add(p[p.Count-1]);er.Add(room[room.Count-1]);}
   if(e.Count<2)return null;RmPath o=new RmPath{P=e.ToArray(),Room=er.ToArray()};int m=o.P.Length;o.S=new float[m];o.Bend=new float[m];for(int i=1;i<m;i++)o.S[i]=o.S[i-1]+(o.P[i]-o.P[i-1]).magnitude;o.Length=o.S[m-1];
   for(int i=0;i<m;i++){Vector2 a=RmMath.Flat(o.P[Math.Max(0,i-2)]),b=RmMath.Flat(o.P[i]),c=RmMath.Flat(o.P[Math.Min(m-1,i+2)]);Vector2 u=b-a,v=c-b;float lu=u.magnitude,lv=v.magnitude;if(lu<.1f||lv<.1f)continue;float ang=Mathf.Acos(Mathf.Clamp(Vector2.Dot(u,v)/(lu*lv),-1f,1f));o.Bend[i]=ang/((lu+lv)*.5f);}
   return o;}
  // How far along p is, looking on from piece `hint`; lat: right of the line.
  public float Find(Vector3 p,ref int hint,out float lat){int best=hint;float bd=1e9f;lat=0f;float s=0f;for(int i=Math.Max(0,hint-6);i<Math.Min(P.Length-1,hint+30);i++){float ax=P[i].x,az=P[i].z,dx=P[i+1].x-ax,dz=P[i+1].z-az,l2=dx*dx+dz*dz;if(l2<1e-5f)continue;float t=Mathf.Clamp01(((p.x-ax)*dx+(p.z-az)*dz)/l2),ex=p.x-ax-dx*t,ez=p.z-az-dz*t,d=ex*ex+ez*ez+Math.Abs(i-hint)*.02f;if(d<bd){bd=d;best=i;s=S[i]+(S[i+1]-S[i])*t;lat=(ex*dz-ez*dx)/Mathf.Sqrt(l2);}}hint=best;return s;}
  int Piece(float s){int a=0,b=P.Length-2;while(a<b){int m=(a+b+1)/2;if(S[m]<=s)a=m;else b=m-1;}return a;}
  public Vector3 At(float s,out Vector3 dir){s=Mathf.Clamp(s,0f,Length);int i=Piece(s);dir=P[i+1]-P[i];dir.y=0f;dir.Normalize();return Vector3.Lerp(P[i],P[i+1],(s-S[i])/Math.Max(.01f,S[i+1]-S[i]));}
  public float RoomAt(float s){return Room[Piece(Mathf.Clamp(s,0f,Length))];}
  // The most it can be doing now to take every bend ahead (grip, brakes m/s^2).
  public float Pace(float s,float grip,float brake,float most){int i=Piece(Mathf.Clamp(s,0f,Length));float v=most;for(int k=i;k<P.Length&&S[k]-s<220f;k++){float b=Bend[k];if(b<.004f)continue;float c=grip/b,d=Math.Max(0f,S[k]-s-4f),a=Mathf.Sqrt(c+2f*brake*d);if(a<v)v=a;}return v;}
 }

 // (v21: Cones a slalom alone against gold, silver and bronze times; Tag who carries the flag longest; Extend time that runs out, more of it at
 // every checkpoint; Knock the last one drops out, again and again; Duel one rival; Job a courier's drive. New ones at the end only.)
 public enum RmKind {Sprint,Circuit,Hunt,Dash,Cones,Tag,Extend,Knock,Duel,Job,Flag,Paint,Frenzy,Rally,Cross}
 // One race: where, and by which rules.
 public sealed class RmEvent {
  public string Name="";public RmKind Kind;public Vector3[] Cp=new Vector3[0];public int Laps=1;public Vector3 Start;public float Length;public Vector3 Facing;public TrackPlay Play; /* v28: the Race maker route it is (null: none) */public RmLoop Own; /* v28: the closed track it is on (null: the streets) */public bool Pro; /* v32: closed streets with curbs and barriers */public RmCup Offer; /* v32: the tournament that begins here (null: none) */public RmRules R; /* what it is run under (null: as the settings say) */
  public bool Loop{get{return Kind==RmKind.Circuit||Kind==RmKind.Tag||Kind==RmKind.Knock||Kind==RmKind.Cross;}} // it goes round, Laps times
  public bool Open{get{return Kind==RmKind.Tag||Arena;}} // no line: nobody has to be anywhere in particular
  public bool Arena{get{return Kind>=RmKind.Flag&&Kind<=RmKind.Frenzy;}} // v27: a few blocks and a clock (RacerModeArenaRules.cs)
  public int Gates{get{return Loop?Cp.Length*Laps:Cp.Length;}}
  // How many others there are in it, where the player's settings say `want`.
  public static int Others(RmKind k,int want){want=Mathf.Clamp(want,0,7);return k==RmKind.Cones||k==RmKind.Extend||k==RmKind.Job||k==RmKind.Frenzy?0:k==RmKind.Flag||k==RmKind.Paint?Mathf.Clamp(want,2,5):k==RmKind.Duel?1:k==RmKind.Knock?Math.Max(3,want):k==RmKind.Tag?Mathf.Clamp(want,2,4):want;}
  public static readonly string[] KindNames={"Sprint","Circuit","Checkpoint hunt","City dash","Cone course","Tag","Against time","Knockout","Duel","Courier job","Capture the flag","Paint the town","Frenzy","Rally stage","Track race"};
  public static readonly string[] KindHow={"Checkpoints in order, first across the last one wins.","Laps of a street circuit.","Every checkpoint, in any order you like.","One finish across town: take any way you want.",
   "Alone, between the cones: every cone you touch costs a second, every gate you miss three. Gold, silver and bronze times.","One car has the flag: touch it to take the flag. Whoever carries it longest wins.","Alone, and the time runs out: every checkpoint gives you a few seconds more.","The last one drops out, again and again, until two are left for the finish.","You and one other driver. First across the last checkpoint wins.","Bring it across town in time and in one piece: dents cost money.",
   "A flag stands somewhere in these blocks. Bring it home. Whoever rams the car that has it takes it. Three flags win.","Every checkpoint you drive through turns your color, and the others can take it back. The most when the time is up win.","Alone. Checkpoints pop up at random, and each one gives you time. Go on until the clock runs out.",
   "A long stage from one end to the other, on gravel roads where there are any. The co-driver's notes tell you which bend comes next: 1 is tight, 6 is nearly flat out.","Laps of a closed track: a stadium, one of your dirt tracks, or one laid out on open ground. Dirt is slippery, and the jumps are real."};
  // Lay one out from `start` over about `length` metres of street (null: the streets there don't allow it).
  public static RmEvent Make(RmGraph g,int start,RmKind kind,float length,System.Random r){if(start<0||kind==RmKind.Cross)return null; /* (that needs a track of its own: RmLoop) */RmEvent e=new RmEvent{Kind=kind,Start=g.P[start]};List<int> cp=new List<int>();float total=0f;
   if(e.Arena){ // places all around, not too near to each other; the nearer ones rather than far ones
    int n=kind==RmKind.Flag?7:kind==RmKind.Paint?12:16;float far=kind==RmKind.Flag?800f:kind==RmKind.Paint?850f:1300f;g.Spread(start,far);for(float gap=210f;gap>90f&&cp.Count<n;gap-=40f)for(int t=0;t<g.Reached.Count*2&&cp.Count<n;t++){int q=g.Reached[r.Next(g.Reached.Count)];if(q==start||g.Open(q)<2)continue;Vector3 p=g.P[q];if(Flat(p-g.P[start])<(kind==RmKind.Flag?260f:110f))continue;bool near=false;foreach(int o in cp)if(Flat(g.P[o]-p)<gap){near=true;break;}if(!near)cp.Add(q);}
    if(cp.Count<(kind==RmKind.Flag?3:kind==RmKind.Paint?6:6))return null;total=length;}
   else if(e.Loop){float lap=Mathf.Clamp(length*.5f,900f,3500f),rad=lap/6.8f;double a0=r.NextDouble()*Math.PI*2.0;
    for(int tries=0;tries<10&&cp.Count==0;tries++){double a=a0+tries*Math.PI*.2;Vector3 mid=g.P[start]+new Vector3((float)Math.Sin(a),0f,(float)Math.Cos(a))*rad;g.Spread(start,lap*1.1f);int n=6;List<int> pick=new List<int>();
     for(int k=1;k<n;k++){double b=a+Math.PI+k*2.0*Math.PI/n;Vector3 want=mid+new Vector3((float)Math.Sin(b),0f,(float)Math.Cos(b))*rad;int best=-1;float bd=rad*.75f;foreach(int q in g.Reached){float d=Flat(g.P[q]-want);if(d<bd&&!pick.Contains(q)&&q!=start&&g.Open(q)>1){bd=d;best=q;}}if(best>=0)pick.Add(best);}
     if(pick.Count<3)continue;pick.Add(start);int at=start;float sum=0f;bool ok=true;List<RmGraph.Edge> lapWay=new List<RmGraph.Edge>();foreach(int q in pick){if(!g.WayOn(at,q,lapWay)){ok=false;break;}at=q;}foreach(RmGraph.Edge w in lapWay)sum+=w.Len;if(!ok||sum>lap*2.6f)continue;cp=pick;total=sum;}
    if(cp.Count==0)return null;e.Laps=Mathf.Clamp(Mathf.RoundToInt(length/Math.Max(500f,total)),2,4);total*=e.Laps;}
   else if(kind==RmKind.Dash||kind==RmKind.Job){g.Spread(start,length*1.15f);int best=-1;float bs=-1e9f;foreach(int q in g.Reached){float d=g.Dist(q);if(d>length*1.15f||d<400f)continue;float s=-Math.Abs(d-length)+Flat(g.P[q]-g.P[start])*.5f+(float)r.NextDouble()*200f-(g.Open(q)>1?0f:600f); /* (no finish at the end of a blind alley when there is another) */if(s>bs){bs=s;best=q;}}if(best<0)return null;cp.Add(best);g.Spread(start,1e9f,best);total=g.Dist(best);}
   else{int n=Mathf.Clamp(Mathf.RoundToInt(length/(kind==RmKind.Hunt?480f:420f)),4,14),at=start;bool few=kind==RmKind.Cones;if(few)n=Mathf.Clamp(Mathf.RoundToInt(length/320f),2,3);Vector3 came=Vector3.zero;RmGraph.Edge last=new RmGraph.Edge();
    for(int k=0;k<n;k++){float lo=few?160f:230f,hi=few?420f:650f;if(k==0)g.Spread(at,hi);else g.SpreadOn(at,hi,last);int best=-1;float bs=-1e9f;foreach(int q in g.Reached){float d=g.Dist(q);if(d<lo||d>hi||g.Open(q)<2)continue;Vector3 go=g.P[q]-g.P[at];float s=(float)r.NextDouble()*1.2f+(g.Open(q)>2?.4f:0f)+(kind==RmKind.Rally&&g.Gravel.Contains(g.Into(q).Seg)?2.2f:0f);if(came!=Vector3.zero)s+=Vector3.Dot(go.normalized,came)*.8f;
       foreach(int o in cp){float near=Flat(g.P[o]-g.P[q]);if(near<260f)s-=2f*(1f-near/260f)+1f;}if(Flat(g.P[start]-g.P[q])<200f)s-=1.5f;if(s>bs){bs=s;best=q;}}
     if(best<0)break;total+=g.Dist(best);last=g.Into(best);came=(g.P[best]-g.P[at]).normalized;cp.Add(best);at=best;}
    if(cp.Count<(few?2:3))return null;}
   e.Length=total;e.Cp=new Vector3[cp.Count];for(int i=0;i<cp.Count;i++)e.Cp[i]=g.P[cp[i]];
   List<RmGraph.Edge> way=new List<RmGraph.Edge>();if(g.Way(start,cp[0],way)&&way.Count>0){Vector3 f=g.P[way[0].To]-g.P[start];f.y=0f;e.Facing=f.normalized;}else return null;return e;}
  static float Flat(Vector3 v){return Mathf.Sqrt(v.x*v.x+v.z*v.z);}
 }

 // Who has passed what, and who is where.
 public sealed class RmRunner {public string Name="";public int Got;public bool[] Had;public float Done=-1f;public int Place=1;public Vector3 At;public float Left,Near=-1f;public bool Out;public float OutAt;public string Why="busted";public float Extra;} // Extra: seconds added to its time (cones). Near: metres along the race's line to its next checkpoint (less than 0: not on the line)
 public sealed class RmRace {
  public readonly RmEvent E;public readonly RmRunner[] Who;public float Time;public const float Radius=17f;public RmGame Game;public bool Free{get{return Tag!=null||Game!=null;}} /* (v27: no order of checkpoints) */readonly float[] after; // after[i]: metres from checkpoint i to the last one of a lap
  public RmRace(RmEvent e,string[] names){E=e;Who=new RmRunner[names.Length];for(int i=0;i<names.Length;i++)Who[i]=new RmRunner{Name=names[i],Had=new bool[e.Cp.Length],At=e.Start,Place=i+1};after=new float[e.Cp.Length];for(int i=e.Cp.Length-2;i>=0;i--)after[i]=after[i+1]+(e.Cp[i+1]-e.Cp[i]).magnitude;}
  // The next checkpoint of runner i (-1: finished); in a hunt the nearest one still to get.
  public int Next(int i){RmRunner w=Who[i];if(Free||w.Got>=E.Gates)return -1;if(E.Kind!=RmKind.Hunt)return w.Got%E.Cp.Length;int best=-1;float bd=1e18f;for(int k=0;k<E.Cp.Length;k++)if(!w.Had[k]){float d=(E.Cp[k]-w.At).sqrMagnitude;if(d<bd){bd=d;best=k;}}return best;}
  public int Lap(int i){return Math.Min(E.Laps,Who[i].Got/Math.Max(1,E.Cp.Length)+1);}
  // It is at p now: true when that takes a checkpoint.
  public bool At(int i,Vector3 p){RmRunner w=Who[i];w.At=p;if(w.Done>=0f||w.Out||Free)return false;
   if(E.Kind==RmKind.Hunt){for(int k=0;k<E.Cp.Length;k++)if(!w.Had[k]&&In(p,E.Cp[k])){w.Had[k]=true;return Take(w);}return false;}
   return In(p,E.Cp[w.Got%E.Cp.Length])&&Take(w);}
  // A driver that keeps to a line passes a checkpoint where its line does, however far off the ring its middle is (cp: which, in a hunt).
  public bool Pass(int i,int cp){RmRunner w=Who[i];if(w.Done>=0f||w.Out||Free)return false;if(E.Kind==RmKind.Hunt){if(cp<0||cp>=w.Had.Length||w.Had[cp])return false;w.Had[cp]=true;}return Take(w);}
  // Where along the race's line each checkpoint lies, every lap's (null: not known): then who leads goes by metres of street, not as the crow flies.
  public float[] Gate;
  bool Take(RmRunner w){w.Near=-1f;w.Got++;if(w.Got>=E.Gates)w.Done=Time+w.Extra;return true;}
  // ---- v21 ----
  public RmTag Tag; // a game of tag: no checkpoints, places by who carried the flag longest
  // Knockout: with n cars the last one drops out after a (n-1)th of the race, then again and again; the last two race for the finish.
  public int Round;
  public int CutAt(int round){int n=Who.Length;return n<3||round<1||round>n-2?int.MaxValue:Math.Max(round,E.Gates*round/(n-1));}
  // Who has to go now (-1: nobody). After Rank.
  public int Cut(){if(E.Kind!=RmKind.Knock)return -1;int n=Who.Length;while(Round<n-2){int gate=CutAt(Round+1),alive=0,past=0,last=-1;for(int i=0;i<n;i++){if(Who[i].Out)continue;alive++;if(Who[i].Got>=gate)past++;if(last<0||Who[i].Place>Who[last].Place)last=i;}
    if(alive<=n-1-Round){Round++;continue;} /* (somebody was caught or left: that was this round's) */if(past<alive-1)return -1;Round++;return last;}return -1;}
  // The place a runner has for points and contracts: whoever was knocked out drove for it (third of six is third), anybody else who is out has none.
  public const string Knocked="knocked out";
  public static int Stood(RmRunner w){return w.Out&&w.Why!=Knocked?0:w.Place;}
  public int Running{get{int n=0;for(int i=0;i<Who.Length;i++)if(!Who[i].Out)n++;return n;}}
  static bool In(Vector3 p,Vector3 c){float x=p.x-c.x,z=p.z-c.z;return x*x+z*z<Radius*Radius&&Math.Abs(p.y-c.y)<9f;}
  public void Rank(){if(Free){for(int i=0;i<Who.Length;i++){int p=1;for(int k=0;k<Who.Length;k++)if(k!=i&&(Who[k].Out!=Who[i].Out?Who[i].Out:Who[k].Out?Who[k].OutAt>Who[i].OutAt||Who[k].OutAt==Who[i].OutAt&&k<i:Told(k)>Told(i)||Told(k)==Told(i)&&k<i))p++;Who[i].Place=p;}return;}
   for(int i=0;i<Who.Length;i++){RmRunner w=Who[i];int n=Next(i);if(n<0){w.Left=0f;continue;}if(E.Kind==RmKind.Hunt){w.Left=(E.Cp[n]-w.At).magnitude+(E.Gates-w.Got-1)*450f;continue;}
    if(Gate!=null&&w.Got<Gate.Length&&Gate.Length==E.Gates){Vector3 d=E.Cp[n]-w.At;d.y=0f;w.Left=Gate[Gate.Length-1]-Gate[w.Got]+(w.Near>=0f?w.Near:d.magnitude*1.15f);continue;}
    int lapsLeft=(E.Gates-1-w.Got)/E.Cp.Length;w.Left=(E.Cp[n]-w.At).magnitude+after[n]+lapsLeft*(after[0]+(E.Cp[0]-E.Cp[E.Cp.Length-1]).magnitude);}
   for(int i=0;i<Who.Length;i++){int p=1;for(int k=0;k<Who.Length;k++)if(k!=i&&Before(Who[k],Who[i],k<i))p++;Who[i].Place=p;}}
  float Told(int i){return Tag!=null?Tag.Held[i]:Game.Points(i);}
  static bool Before(RmRunner a,RmRunner b,bool tie){if(a.Out!=b.Out)return b.Out;if(a.Out&&a.OutAt!=b.OutAt)return a.OutAt>b.OutAt; /* (v21: who was out later is ahead) */if(a.Done>=0f||b.Done>=0f)return a.Done>=0f&&(b.Done<0f||a.Done<b.Done||a.Done==b.Done&&tie);if(E2(a)!=E2(b)&&a.Had.Length==0)return E2(a)>E2(b);return a.Left<b.Left||a.Left==b.Left&&tie;}
  static int E2(RmRunner r){return r.Got;}
  // The other drivers' pace, so that a race stays a race: ahead of the player (metres, + ahead) they ease off from 25 m,
  // most at 75 m; behind they push a little.
  public static float Rubber(float ahead,float skill){float k=Mathf.Clamp01(skill);if(ahead>25f)return Mathf.Lerp(1f,Mathf.Lerp(.62f,.93f,k),Mathf.Clamp01((ahead-25f)/Mathf.Lerp(50f,180f,k)));if(ahead<-10f)return Mathf.Lerp(1f,Mathf.Lerp(1.04f,1.2f,k),Mathf.Clamp01((-ahead-10f)/90f));return 1f;}
  // How hard a driver tries (-1 easing off .. 1 all it has) from how far ahead of the player it is and where in the pack
  // it belongs (Slot, metres ahead of the player: the best driver up front, the last one behind). left: metres the player has still to go: the finish is
  // everybody's own.
  public static float Effort(float ahead,float slot,float left){return Mathf.Clamp((slot-ahead)/120f,-1f,1f)*Mathf.Clamp01((left-150f)/300f);}
  public static float Slot(int rank,int of,float skill){return Mathf.Lerp(60f,-80f,of>1?rank/(float)(of-1):.4f)+Mathf.Lerp(-90f,45f,Mathf.Clamp01(skill));}
  // v29: every driver has a distance of his own (as in the city's street races, StreetBook): the best may get far away, the last one may fall far
  // back, and in between nobody waits and nobody is helped. So the pack strings out in order. rank: 0 the best of `of` rivals.
  public static float Space(float ahead,int rank,int of,float skill,float left){float k=Mathf.Clamp01(skill),a=ahead-StreetBook.AheadSlot(rank,Math.Max(1,of))*.6f-Mathf.Lerp(-60f,30f,k),b=-ahead-StreetBook.BehindSlot(rank,Math.Max(1,of))*.8f-Mathf.Lerp(55f,-5f,k);return (a>0f?-Mathf.Clamp01((a-15f)/60f):b>0f?Mathf.Clamp01((b-6f)/40f):0f)*Mathf.Clamp01((left-150f)/300f);}
  // What that does to the engine: at `easy` they wait for the player and hardly come back at them, at `ruthless` the other way round.
  public static float Drive(float effort,float skill){float k=Mathf.Clamp01(skill);return effort<0f?Mathf.Lerp(1f,Mathf.Lerp(.7f,.95f,k),-effort):Mathf.Lerp(1f,Mathf.Lerp(1.02f,1.1f,k),effort);}
 }

 // Another driver: follows its line, takes the bends as fast as the tyres allow, goes round traffic, spends its nitro on
 // the straights.
 public sealed class RmDriver {
  public readonly RmCar Car;public RmPath Path;public string Name="";public float Along,Skill=.6f,Lane;public int Hint;public bool Cop;public Vector3 Prey;public bool Chase,Turns;Vector3 markP; // Turns (v27): any move counts as getting on, not only along the way: turning round to it takes a while
 
  public struct Block {public Vector3 P,V,F;public float Half,Long;public bool Racer,Cop,Stop;public int Id,Sig;} // F: where its nose points (zero: not known); Id: which car of the mode's own (0: traffic); v29: Sig its blinker (-1 left, 1 right), Stop its brake lights
  float burn,laneTo,laneAt,mark,markT,back,shy,nosed;int stuck;readonly System.Random r;public bool Lost; // Lost: it needs putting back on the road
  public RmDriver(RmCar car,int seed){Car=car;r=new System.Random(seed);shy=(float)r.NextDouble()*4f;}
  public void Take(RmPath p){Path=p;Hint=0;Along=0f;Lane=laneTo=0f;mark=0f;markT=0f;stuck=0;Lost=false;}
  public RmInput Think(float dt,List<Block> blocks,bool go){RmInput i=new RmInput();RmCar c=Car;float u=Math.Max(0f,c.U);
   if(!go){i.Throttle=.7f;i.Hand=true;return i;} // (on the grid: revving)
   Vector3 aim;float pace=c.S.Top*1.3f;
   if(Chase){aim=Prey;Vector3 d=aim-c.P;float a0=Math.Abs(RmMath.Wrap(Mathf.Atan2(d.x,d.z)-c.Yaw));pace=a0>1.2f?9f:a0>.6f?18f:pace;Along+=u*dt;}
   else{if(Path==null)return i;float lat;Along=Path.Find(c.P,ref Hint,out lat);if(Math.Abs(lat)>45f||Along>=Path.Length-1f&&!Cop&&Math.Abs(lat)>30f)Lost=true;
    laneAt-=dt;if(laneAt<=0f){laneAt=.12f;laneTo=Choose(blocks,u,lat);}Lane=Mathf.MoveTowards(Lane,laneTo,(3f+u*.12f)*dt);
    float look=7f+u*.5f;Vector3 dir;aim=Path.At(Along+look,out dir);aim+=new Vector3(dir.z,0f,-dir.x)*Lane;
    float grip=c.S.Grip*c.Hold*Mathf.Lerp(.74f,.94f,Skill);pace=Path.Pace(Along,grip,c.S.Brake*c.Hold*Mathf.Lerp(.55f,.8f,Skill),pace);}
   Vector3 to=aim-c.P;to.y=0f;float dist=Math.Max(3f,to.magnitude),ang=RmMath.Wrap(Mathf.Atan2(to.x,to.z)-c.Yaw);
   // the turn that puts it on the arc through the point it looks at, as a share of the most this car can turn now
   float need=Math.Abs(ang)>1.3f?Mathf.Sign(ang)*3f:2f*Math.Max(u,4f)*Mathf.Sin(ang)/dist,most=Math.Max(.05f,Math.Min(Math.Max(u,2f)/c.S.Radius,c.S.Grip*c.Hold/Math.Max(u,2f)));i.Steer=Mathf.Clamp(need/most,-1f,1f);
   if(back>0f){back-=dt;i.Brake=1f;i.Steer=-Mathf.Sign(ang)*(Math.Abs(ang)>.1f?1f:0f);return i;}
   if(u<pace-1f)i.Throttle=1f;else if(u<pace)i.Throttle=.45f;else if(u>pace+1.2f)i.Brake=Mathf.Clamp01((u-pace)/5f);
   if(c.Reverse)i.Throttle=1f;if(Math.Abs(ang)>.75f&&u>9f&&u<26f)i.Hand=true;
   shy-=dt;if(shy<=0f&&u>18f&&pace>u+9f&&Math.Abs(ang)<.12f&&(c.Shots>0||c.DraftLeft>0f)&&c.Boost<=0f){burn=c.DraftLeft>0f?RmCar.SlipTime:c.Bar;shy=5f+(float)r.NextDouble()*Mathf.Lerp(16f,6f,Skill);}if(burn>0f){burn-=dt;if(i.Throttle>.8f&&i.Brake<=0f)i.Nitro=true;else burn=0f;}
   // no way forward: back off and try again; a second time it is put back on the road
   nosed=i.Throttle>.4f&&Math.Abs(c.U)<1.5f&&c.Grounded&&!c.Reverse?nosed+dt:0f;if(nosed>.9f){nosed=0f;markT=0f;mark=Along;if(++stuck>=3){Lost=true;stuck=0;}else back=1.1f;} /* (its nose against something: no use pushing on) */
   markT+=dt;if(markT>2.2f){float gone=Along-mark;if(Turns){gone=Math.Max(gone,Flat_(c.P-markP));markP=c.P;}mark=Along;markT=0f;if(gone<3.5f&&c.Grounded){if(++stuck>=3){Lost=true;stuck=0;}else back=1.1f;}else stuck=0;}
   return i;}
  static float Flat_(Vector3 v){return Mathf.Sqrt(v.x*v.x+v.z*v.z);}
  float Choose(List<Block> blocks,float u,float lat){if(blocks==null||blocks.Count==0)return 0f;float room=Path.RoomAt(Along+u*.8f);Vector3 dir;Path.At(Along+4f,out dir);Vector3 right=new Vector3(dir.z,0f,-dir.x);float best=laneTo,bs=1e9f;
   for(int k=-4;k<=4;k++){float o=k*1.6f;if(Math.Abs(o)>room+1f)continue;float s=Math.Abs(o)*.16f+Math.Abs(o-Lane)*.1f;
    for(int j=0;j<blocks.Count;j++){Block b=blocks[j];Vector3 d=b.P-Car.P;if(Math.Abs(d.y)>4f)continue;float along=d.x*dir.x+d.z*dir.z;if(along<-2f||along>14f+u*2f)continue;float close=u-(b.V.x*dir.x+b.V.z*dir.z);if(close<.5f&&along>8f)continue;float t=along/Math.Max(2f,close);if(t>3f)continue;
     Vector3 on=Path.At(Along+along,out Vector3 there);float side=(b.P.x+b.V.x*t-on.x)*there.z-(b.P.z+b.V.z*t-on.z)*there.x,gap=Math.Abs(side-o)-b.Half-Car.HalfWidth;if(gap<.9f)s+=(.9f-gap)*Mathf.Lerp(6f,1f,Mathf.Clamp01(t/3f));}
    if(s<bs-.02f){bs=s;best=o;}}
   return best;}
 }
}
