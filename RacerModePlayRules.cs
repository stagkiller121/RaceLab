using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using UnityEngine;
namespace CitiesStreetRacing {
 // v21: the rules of the newer ways to race - tag, knockout (RmRace.Cut), time that runs out, the cone course, stakes,
 // courier jobs, cups, ghosts and best times, a race on the spot. Plain maths and text, no engine calls: VerifyV21Play.cs.

 // Tag: one car carries the flag. Its seconds count for as long as it does; touch it and the flag is yours. Most seconds when
 // the time is up wins, or whoever has `Goal` of them first.
 public sealed class RmTag {
  public const float Peace=2.5f; // nobody can take it back at once
  public int It=-1,Taken;public readonly float[] Held;public float Rest,Left;public readonly float Goal;public bool Over;
  public RmTag(int cars,float seconds,float goal){Held=new float[Math.Max(1,cars)];Left=seconds;Goal=goal;}
  public static float Seconds(int cars){return 90f+10f*Mathf.Clamp(cars,2,8);}
  public static float ToWin(int cars){return Mathf.Round(Seconds(cars)*.4f);}
  public void Give(int who,float rest){if(Over||who>=Held.Length)return;It=who;Rest=rest;}
  public bool Touch(int by){if(Over||It<0||by<0||by==It||by>=Held.Length||Rest>0f)return false;It=by;Rest=Peace;Taken++;return true;}
  public bool Tick(float dt){if(Over||!(dt>0f))return Over;Rest=Math.Max(0f,Rest-dt);if(It>=0)Held[It]+=Math.Min(dt,Math.Max(0f,Left));Left=Math.Max(0f,Left-dt);if(Left<=0f||It>=0&&Held[It]>=Goal)Over=true;return Over;}
  // Metres between two cars seen from above (less than 0: they touch). f: which way each points; h: half as long, w: half as wide.
  public static float Gap(Vector3 a,Vector3 fa,float ha,float wa,Vector3 b,Vector3 fb,float hb,float wb){float x=b.x-a.x,z=b.z-a.z,c=Math.Abs(fa.x*fb.x+fa.z*fb.z),s=Math.Abs(fa.x*fb.z-fa.z*fb.x);float p=Math.Abs(x*fa.x+z*fa.z)-ha-(c*hb+s*wb),q=Math.Abs(x*fa.z-z*fa.x)-wa-(s*hb+c*wb),t=Math.Abs(x*fb.x+z*fb.z)-hb-(c*ha+s*wa),u=Math.Abs(x*fb.z-z*fb.x)-wb-(s*ha+c*wa);return Math.Max(Math.Max(p,q),Math.Max(t,u));}
  // Near enough to take it (gap: metres between the two cars' sides; a car that has all but stopped is easier).
  public static bool Near(float gap,float speed){return gap<(speed<9f?1.6f:.45f);}
 }

 // Time that runs out: so much to begin with, and some more at every checkpoint, a little less each time.
 public static class RmLimit {
  // Seconds a kilometre (skill 0-1: how hard; top: how fast the car can go).
  public static float Pace(float skill,float top){return Mathf.Lerp(52f,34f,Mathf.Clamp01(skill))/Mathf.Sqrt(Mathf.Clamp(top/62f,.75f,1.35f));}
  // Metres of street before checkpoint i: its share of the whole race.
  public static float Leg(RmEvent e,int i){float all=0f,own=0f;Vector3 was=e.Start;for(int k=0;k<e.Cp.Length;k++){float d=(e.Cp[k]-was).magnitude;all+=d;if(k==i)own=d;was=e.Cp[k];}return all>1f?e.Length*own/all:0f;}
  public static float Gain(RmEvent e,int leg,float skill,float top){if(leg<0||leg>=e.Cp.Length)return 0f;float ease=Mathf.Lerp(1.12f,.92f,e.Cp.Length>1?leg/(float)(e.Cp.Length-1):0f);return Mathf.Max(6f,Mathf.Round(Leg(e,leg)/1000f*Pace(skill,top)*ease));}
  public static float First(RmEvent e,float skill,float top){return 8f+Gain(e,0,skill,top);}
  // A courier's: drive with care and it is enough.
  public static float Job(float metres){return Mathf.Round(20f+metres/1000f*58f);}
 }

 // A stake on yourself.
 public static class RmOdds {
  public static readonly float[] Share={0f,.1f,.25f,.5f};public const int Most=25000,Least=50;
  // (owed: what the race costs besides - a mate's wage - is not there to be staked)
  public static int Stake(int cash,int level,int owed=0){cash-=Math.Max(0,owed);if(level<=0||cash<Least)return 0;int n=Mathf.RoundToInt(Mathf.Min(Most,Mathf.Max(Least,cash*Share[Mathf.Clamp(level,0,Share.Length-1)]))/10f)*10;return Math.Min(n,cash);}
  // What a won stake is worth, the stake itself in it: more against more and better drivers.
  public static float Times(int rivals,float skill){return rivals<1?1f:Mathf.Round((1f+Mathf.Clamp(.25f+.35f*Math.Min(rivals,7)*(.5f+Mathf.Clamp01(skill)),.3f,4f))*10f)/10f;}
  public static int Paid(int stake,int rivals,float skill){return stake<=0?0:Mathf.RoundToInt(stake*Times(rivals,skill));}
 }

 // Courier jobs: what is brought, and what it pays: less for every dent, a little more for time to spare. Too bent to hand over: nothing.
 public static class RmJob {
  public const float Wreck=.95f;
  public static int Pay(float metres,float damage,float left,float limit,bool car){damage=RmMath.Ok(damage)?Mathf.Clamp01(damage):1f;if(damage>=Wreck||left<0f)return 0;float all=(350f+420f*Mathf.Clamp(metres/1000f,0f,8f))*(car?1.5f:1f);return Mathf.RoundToInt(all*(1f-.85f*damage)*(1f+.4f*Mathf.Clamp01(limit>1f?left/limit:0f))/10f)*10;}
 }

 // The cone course: pairs of cones down a street, now left now right, to drive between.
 public sealed class RmCones {
  public struct Cone {public Vector3 P,V;public bool Down;public float Floor,Turn;} // V: how it flies once it is hit
  public const float Touch=1f,Miss=3f,Size=.2f,Step=28f; // seconds for a cone touched, for a gate driven past
  public Cone[] C;public float[] S,Lat;public float Half;public int Next,Hits,Missed;public float Gold,Silver,Bronze;
  public int Gates{get{return S.Length;}}public float Lost{get{return Hits*Touch+Missed*Miss;}}
  // Along `l` between from and to (metres of it), for a car like `car` (null: it doesn't fit there).
  public static RmCones Lay(RmLine l,float from,float to,RmSpec car,System.Random r){if(l==null||car==null)return null;List<float> s=new List<float>(),x=new List<float>();float half=Mathf.Max(2f,car.Size.x*.5f+1.2f),side=r.Next(2)==0?1f:-1f;
   for(float at=from;at<=to;at+=Step+6f*(float)r.NextDouble()){if(Math.Abs(l.Get(l.KC,at))>.012f||Math.Abs(l.Get(l.KC,at-7f))>.012f||Math.Abs(l.Get(l.KC,at-14f))>.012f||Math.Abs(l.Get(l.KC,at+7f))>.012f)continue; /* (a bend is enough by itself, and nobody sees one right behind it) */float lo=l.Get(l.Lo,at),hi=l.Get(l.Hi,at),mid=(lo+hi)*.5f,reach=Mathf.Clamp((hi-lo)*.5f-.6f,0f,2.2f);s.Add(at);x.Add(mid+side*reach*(.65f+.35f*(float)r.NextDouble()));side=-side;}
   if(s.Count<4)return null;RmCones c=new RmCones{S=s.ToArray(),Lat=x.ToArray(),Half=half,C=new Cone[s.Count*2]};for(int k=0;k<c.S.Length;k++)for(int q=0;q<2;q++){Vector3 p=c.Place(l,c.S[k],c.Lat[k]+(q==0?-half:half));c.C[k*2+q]=new Cone{P=p,Floor=p.y,Turn=(float)r.NextDouble()*6f};}
   float par=c.Par(l,car);c.Gold=Mathf.Round(par*11.8f)/10f;c.Silver=Mathf.Round(par*14.2f)/10f;c.Bronze=Mathf.Round(par*18.5f)/10f;return c;}
  Vector3 Place(RmLine l,float s,float lat){int i=l.Piece(s);while(i<l.N-2&&l.S[i+1]<=s)i++;while(i>0&&l.S[i]>s)i--;float t=Mathf.Clamp01((s-l.S[i])/Math.Max(.01f,l.S[i+1]-l.S[i]));return Vector3.Lerp(l.C[i],l.C[i+1],t)+Vector3.Lerp(l.R[i],l.R[i+1],t)*lat;}
  // Where the way through them runs at s: from gate to gate in an easy swing.
  public float Way(float s){if(s<=S[0])return Lat[0];int n=S.Length;if(s>=S[n-1])return Lat[n-1];int i=0;while(S[i+1]<s)i++;float t=(s-S[i])/(S[i+1]-S[i]);return Mathf.Lerp(Lat[i],Lat[i+1],t*t*(3f-2f*t));}
  // About how long a car like this takes for the whole line, driven well.
  public float Par(RmLine l,RmSpec car){int n=l.N;float[] v=new float[n];Vector2[] p=new Vector2[n];for(int i=0;i<n;i++){float x=Way(l.S[i]);p[i]=new Vector2(l.C[i].x+l.R[i].x*x,l.C[i].z+l.R[i].z*x);}
   for(int i=0;i<n;i++){v[i]=car.Top;if(i<1||i>n-2)continue;Vector2 a=p[i]-p[i-1],b=p[i+1]-p[i];float la=a.magnitude,lb=b.magnitude;if(la<.1f||lb<.1f)continue;float k=Math.Abs(a.x*b.y-a.y*b.x)/(la*lb)*2f/(la+lb);if(k>1e-3f)v[i]=Math.Min(car.Top,Mathf.Sqrt(car.Grip*.8f/k));}
   for(int i=n-2;i>=0;i--)v[i]=Math.Min(v[i],Mathf.Sqrt(v[i+1]*v[i+1]+2f*car.Brake*.7f*(l.S[i+1]-l.S[i])));float u=4f,t=0f,end=l.Gate!=null&&l.Gate.Length>0?l.Gate[l.Gate.Length-1]:l.Length;
   for(int i=1;i<n&&l.S[i]<=end;i++){float d=l.S[i]-l.S[i-1],x=u/car.Top;u=Math.Min(v[i],Mathf.Sqrt(u*u+2f*Math.Max(.2f,car.Accel*.75f*(1f-x*x))*d));t+=d/Math.Max(2f,u);}return t;}
  // The car is `s` metres along, `lat` right of the middle (off: on some other street). What it touched and missed since the last time.
  public void Drive(RmBox car,Vector3 v,float s,float lat,bool off,out int touched,out int missed){touched=missed=0;if(!off)while(Next<S.Length&&s>=S[Next]){if(Math.Abs(lat-Lat[Next])>Half+.35f){Missed++;missed++;}Next++;}
   int a=Math.Max(0,(Next-2)*2),z=Math.Min(C.Length,(Next+2)*2);RmContact c;for(int i=a;i<z;i++){if(C[i].Down||!car.Post(new Vector2(C[i].P.x,C[i].P.z),Size,out c))continue;C[i].Down=true;C[i].V=new Vector3(v.x*.75f-c.N.x*2.5f,2f+Math.Min(5f,v.magnitude*.12f),v.z*.75f-c.N.y*2.5f);Hits++;touched++;}}
  // Over the line: gates never reached were missed.
  public int Finish(){int n=S.Length-Next;if(n>0){Missed+=n;Next=S.Length;return n;}return 0;}
  // The ones knocked away roll to a stop.
  public void Roll(float dt){for(int i=0;i<C.Length;i++){if(!C[i].Down||C[i].V==Vector3.zero)continue;Vector3 v=C[i].V,p=C[i].P;v.y-=9.81f*dt;p+=v*dt;if(p.y<=C[i].Floor){p.y=C[i].Floor;v=new Vector3(v.x*.55f,v.y<-1.2f?-v.y*.3f:0f,v.z*.55f);if(v.sqrMagnitude<.2f)v=Vector3.zero;}C[i].P=p;C[i].V=v;}}
  public int Medal(float time){return time<0f?0:time<=Gold?3:time<=Silver?2:time<=Bronze?1:0;}
  public static readonly string[] Medals={"FINISHED","BRONZE","SILVER","GOLD"};
  public static float Worth(int medal){return medal==3?2.4f:medal==2?1.6f:medal==1?1f:.3f;} // times the usual prize for a race alone
 }

 // Which races are laid out, and how many of each: always the same list, in this order.
 public static class RmMix {
  public static readonly RmKind[] Kinds={RmKind.Sprint,RmKind.Circuit,RmKind.Flag,RmKind.Knock,RmKind.Paint,RmKind.Dash,RmKind.Frenzy,RmKind.Duel,RmKind.Cones,RmKind.Extend,RmKind.Hunt,RmKind.Tag,RmKind.Job,RmKind.Rally,RmKind.Cross};
  public static readonly float[] Lengths={3200f,4500f,3200f,4200f,3200f,3200f,2600f,2600f,900f,3200f,3200f,3000f,2400f,4600f,2200f};
  public const int Most=19,Others=4; // Others: room left for a cup's race, a pink slip, a course driven before, somebody's own
  // How many of them when the player has `own` routes of their own (those are all in the list).
  public static int Count(int own){return Mathf.Clamp(Most-Others-Math.Max(0,own),7,Kinds.Length);}
 }

 // Driving about, and a race from where two cars happen to be.
 public static class RmRoam {
  // On from `from` for about `metres`: no hurry to be anywhere; along the traffic, seldom into a blind alley. The streets it already has stay in front.
  public static void Walk(RmGraph g,int from,List<RmGraph.Edge> way,float metres,System.Random r){int at=way.Count>0?way[way.Count-1].To:from;float gone=0f;for(int k=0;k<80&&gone<metres;k++){List<RmGraph.Edge> o=g.Out[at];int best=-1,back=-1;float bs=-1e9f;Vector3 came=Vector3.zero;if(way.Count>0)foreach(RmGraph.Edge e in o)if(e.Seg==way[way.Count-1].Seg)came=(g.P[at]-g.P[e.To]).normalized;
    for(int i=0;i<o.Count;i++){RmGraph.Edge e=o[i];if(e.Shut)continue;if(way.Count>0&&e.Seg==way[way.Count-1].Seg){back=i;continue;}Vector3 d=(g.P[e.To]-g.P[at]).normalized;float s=(float)r.NextDouble()*1.6f+d.x*came.x+d.z*came.z+Math.Min(e.Half,16f)*.04f-(e.Against?6f:0f)-(g.Open(e.To)<2?4f:0f);if(way.Count>0&&d.x*came.x+d.z*came.z<-.87f)s-=3f;if(s>bs){bs=s;best=i;}}
    if(best<0)best=back;if(best<0)return;way.Add(o[best]);gone+=o[best].Len;at=o[best].To;}}
  // The street `p` is on, the way `facing` points along it (false: on none).
  public static bool On(RmGraph g,Func<ushort,RmRoad> road,Vector3 p,Vector3 facing,out int from,out RmGraph.Edge on){if(!g.Street(p,road,out from,out on))return false;Vector3 d=g.P[on.To]-g.P[from];if(d.x*facing.x+d.z*facing.z>=0f)return true;int to=on.To;foreach(RmGraph.Edge e in g.Out[to])if(e.Seg==on.Seg&&e.To==from){on=e;from=to;return true;}return false;}
  // One finish, some `length` metres on from here and never back the way they came (null: there is nowhere to go).
  public static RmEvent Spot(RmGraph g,Func<ushort,RmRoad> road,Vector3 p,Vector3 facing,float length,System.Random r){int from;RmGraph.Edge on;if(!On(g,road,p,facing,out from,out on)||g.Open(on.To)<2)return null;g.SpreadOn(on.To,length*1.2f,on);int best=-1;float bs=-1e9f;foreach(int q in g.Reached){float d=g.Dist(q);if(d<length*.5f||d>length*1.2f||g.Open(q)<2)continue;Vector3 w=g.P[q]-p;w.y=0f;float s=-Math.Abs(d-length)+w.magnitude*.6f+(float)r.NextDouble()*250f;if(s>bs){bs=s;best=q;}}
   if(best<0)return null;Vector3 a=g.P[from],b=g.P[on.To],f=b-a;f.y=0f;RmEvent e=new RmEvent{Kind=RmKind.Dash,Start=p,Facing=f.normalized,Cp=new[]{g.P[best]},Length=g.Dist(best)+(b-p).magnitude};RmRoad s0=road(on.Seg);
   // (the way is laid from the street they are on, not from a corner that happens to be near)
   if(s0!=null&&s0.C!=null){int n=s0.C.Length/2;e.Start=n>0&&s0.C.Length%2==0?(s0.C[n-1]+s0.C[n])*.5f:s0.C[n];}return e;}
 }

 // A course has a number of its own: what kind, how many laps, where its checkpoints lie (to 4 m).
 public static class RmCourse {
  public static string Key(RmEvent e){if(e==null)return "";ulong h=14695981039346656037UL;Action<int> add=v=>{for(int k=0;k<4;k++){h=(h^(uint)(v>>(k*8)&255))*1099511628211UL;}};add((int)e.Kind);add(e.Laps);add(R(e.Start.x));add(R(e.Start.z));add(e.Cp.Length);foreach(Vector3 c in e.Cp){add(R(c.x));add(R(c.z));}return h.ToString("x16",CultureInfo.InvariantCulture);}
  static int R(float v){return RmMath.Ok(v)?Mathf.RoundToInt(v/4f):0;}
  // Best times, in the career's notes: "seconds|when it was set" (a running number: the oldest go first).
  public const int Keep=250;
  public static float Best(RmCareer c,string key){float t;string v=c.Get("time."+key);int b=v.IndexOf('|');return float.TryParse(b>0?v.Substring(0,b):v,NumberStyles.Float,CultureInfo.InvariantCulture,out t)&&t>0f&&t<1e5f?t:-1f;}
  public static bool Set(RmCareer c,string key,float time){if(key.Length==0||!(time>0f)||!(time<1e5f))return false;float was=Best(c,key);if(was>0f&&was<=time)return false;int n=c.Add("play.count",1);c.Set("time."+key,time.ToString("0.00",CultureInfo.InvariantCulture)+"|"+n.ToString(CultureInfo.InvariantCulture));Prune(c);return true;}
  static void Prune(RmCareer c){List<KeyValuePair<int,string>> l=new List<KeyValuePair<int,string>>();foreach(KeyValuePair<string,string> p in c.Notes)if(p.Key.StartsWith("time.",StringComparison.Ordinal)){int b=p.Value.IndexOf('|'),n=0;if(b>0)int.TryParse(p.Value.Substring(b+1),NumberStyles.Integer,CultureInfo.InvariantCulture,out n);l.Add(new KeyValuePair<int,string>(n,p.Key));}if(l.Count<=Keep)return;l.Sort((x,y)=>x.Key.CompareTo(y.Key));for(int i=0;i<l.Count-Keep;i++)c.Set(l[i].Value,null);}
 }

 // The best run round a course, ten places a second: 8 bytes each, a small file for each course, the course itself with it.
 public sealed class RmGhost {
  const int Magic=0x32474c52,Light=0x31474c52; /* Light: driven before v22, when cars weighed less: the course is still known, the time doesn't count */public const float Every=.1f,Unit=.02f;public const int Longest=9000; // (a quarter of an hour)
  public string City="",Model="",Key="";public float Time;public RmEvent E;public Vector3[] P=new Vector3[600];public float[] Yaw=new float[600];public int N;
  public void Clear(){N=0;}
  public void Add(Vector3 p,float yaw){if(N>=Longest||!RmMath.Ok(p)||!RmMath.Ok(yaw))return;if(N==P.Length){Array.Resize(ref P,Math.Min(Longest,N*2));Array.Resize(ref Yaw,P.Length);}P[N]=p;Yaw[N++]=yaw;}
  // Where it was t seconds into the race (false: not yet, or home already).
  public bool At(float t,out Vector3 p,out float yaw,out float climb){p=Vector3.zero;yaw=climb=0f;if(N<2||!(t>=0f))return false;float f=t/Every;int i=(int)f;if(i>=N-1)return false;f-=i;p=Vector3.Lerp(P[i],P[i+1],f);yaw=RmMath.Wrap(Yaw[i]+RmMath.Wrap(Yaw[i+1]-Yaw[i])*f);int a=Math.Max(0,i-2),b=Math.Min(N-1,i+3);Vector3 d=P[b]-P[a];float run=Mathf.Sqrt(d.x*d.x+d.z*d.z);climb=run>2f?Mathf.Clamp(Mathf.Atan2(d.y,run),-.6f,.6f):0f;return true;}
  static void V(BinaryWriter w,Vector3 v){w.Write(v.x);w.Write(v.y);w.Write(v.z);}static Vector3 V(BinaryReader r){return new Vector3(r.ReadSingle(),r.ReadSingle(),r.ReadSingle());}
  public void Write(BinaryWriter w){w.Write(Magic);w.Write(City);w.Write(Model);w.Write(Key);w.Write(Time);w.Write(E.Name??"");w.Write((byte)E.Kind);w.Write(E.Laps);w.Write(E.Length);V(w,E.Start);V(w,E.Facing);w.Write((byte)Math.Min(255,E.Cp.Length));for(int i=0;i<Math.Min(255,E.Cp.Length);i++)V(w,E.Cp[i]);
   w.Write(N);if(N==0)return;V(w,P[0]);Vector3 at=P[0];for(int i=0;i<N;i++){int x=S(P[i].x-at.x),y=S(P[i].y-at.y),z=S(P[i].z-at.z);w.Write((short)x);w.Write((short)y);w.Write((short)z);w.Write((ushort)((int)(Mathf.Repeat(Yaw[i],Mathf.PI*2f)/(Mathf.PI*2f)*65536f)&65535));at+=new Vector3(x*Unit,y*Unit,z*Unit);}} /* (from where the reader will be: nothing adds up) */
  static int S(float d){return Mathf.Clamp(Mathf.RoundToInt(d/Unit),-32767,32767);}
  // head: the course and its time only. Null: not one of ours, or spoilt.
  public static RmGhost Read(BinaryReader r,bool head){try{int is_=r.ReadInt32();if(is_!=Magic&&is_!=Light)return null;RmGhost g=new RmGhost{City=r.ReadString(),Model=r.ReadString(),Key=r.ReadString(),Time=r.ReadSingle()};RmEvent e=g.E=new RmEvent{Name=r.ReadString(),Kind=(RmKind)r.ReadByte(),Laps=Mathf.Clamp(r.ReadInt32(),1,20),Length=r.ReadSingle(),Start=V(r),Facing=V(r)};if((int)e.Kind>=RmEvent.KindNames.Length)return null;int n=r.ReadByte();if(n<1)return null;e.Cp=new Vector3[n];for(int i=0;i<n;i++){e.Cp[i]=V(r);if(!RmMath.Ok(e.Cp[i]))return null;}
    if(!RmMath.Ok(e.Start)||!RmMath.Ok(e.Facing)||!RmMath.Ok(e.Length)||!(g.Time>0f)||g.Key!=RmCourse.Key(e))return null;int m=r.ReadInt32();if(m<0||m>Longest)return null;if(is_==Light)g.Time=99999f;if(head||is_==Light){g.P=new Vector3[0];g.Yaw=new float[0];return g;}
    if(m==0)return g;Vector3 at=V(r);if(!RmMath.Ok(at))return null;g.P=new Vector3[m];g.Yaw=new float[m];for(int i=0;i<m;i++){int x=r.ReadInt16(),y=r.ReadInt16(),z=r.ReadInt16();at+=new Vector3(x*Unit,y*Unit,z*Unit);g.P[i]=at;g.Yaw[i]=RmMath.Wrap(r.ReadUInt16()/65536f*Mathf.PI*2f);}g.N=m;return g;}catch(IOException){return null;}catch(ArgumentException){return null;}}
 }

 // A cup: a few races with points, the same drivers in all of them. Kept in the career's notes until it is over ("cup.").
 public sealed class RmCupFoe {public string Name="",Model="";public int Seed,Points;public float Talent=.5f;}
 public sealed partial class RmCup {
  public static readonly int[] Points={10,8,6,5,4,3,2,1};
  static readonly string[] Names={"Harbour Lights Cup","Night Shift Cup","Iron Bridge Cup","Back Street Cup","Four Bridges Cup","Late Tram Cup","Ring Road Cup","Old Town Trophy","Riverside Trophy","Last Exit Cup"};
  static readonly RmKind[] Ways={RmKind.Sprint,RmKind.Circuit,RmKind.Knock,RmKind.Dash,RmKind.Hunt};static readonly int[] Fees={300,1200,3500,9000};
  public string Name="",Car="";public int Seed,Class=-1,Kind=-1,Legs,Leg,Fee,Prize,Mine;public readonly List<RmCupFoe> Foes=new List<RmCupFoe>(); // Car: a car for the winner; Mine: the player's points
  public bool Done{get{return Leg>=Legs;}}
  public static RmCup Offer(int seed,int cls,int kind){System.Random r=new System.Random(seed);cls=Mathf.Clamp(cls,0,3);RmCup c=new RmCup{Seed=seed,Class=cls,Kind=kind,Name=Names[r.Next(Names.Length)],Legs=3+r.Next(3)};c.Fee=Fees[cls];c.Prize=Mathf.RoundToInt(c.Fee*(3f+1.5f*c.Legs)/100f)*100;return c;}
  // What sort of race number `leg` is, and about how long.
  public RmKind Way(int leg){if(Pro)return ProWays[(int)((uint)(Seed*31+leg*7)%(uint)ProWays.Length)];return Ways[(int)((uint)(Seed*31+leg*7)%(uint)Ways.Length)];}
  public float Metres(int leg){return (Pro?3200f:2600f)+400f*leg;}
  // A race is over: places[0] the player's, then the others' in their order (0: out). True: that was the last one.
  public bool Over(int[] places){if(Done)return true;for(int i=0;i<=Foes.Count&&i<places.Length;i++){int p=places[i],n=p<1||p>Points.Length?0:Points[p-1]*(Pro&&Leg==Legs-1?2:1);if(i==0)Mine+=n;else Foes[i-1].Points+=n;}Leg++;return Done;}
  // The places a race brings, for Over (home: the player crossed the line). Whoever was knocked out has the place they got to, the player too.
  public static int[] Places(RmRace r,bool home){int[] p=new int[r.Who.Length];for(int i=0;i<p.Length;i++)p[i]=RmRace.Stood(r.Who[i]);if(!home&&!r.Who[0].Out)p[0]=0;return p;}
  // The player's place: who has as many points as they is behind them.
  public int Place(){int p=1;foreach(RmCupFoe f in Foes)if(f.Points>Mine)p++;return p;}
  public int Pays(int place){return place==1?Prize:place==2?Mathf.RoundToInt(Prize*.04f)*10:place==3?Mathf.RoundToInt(Prize*.02f)*10:0;}
  public string Table(string me){List<KeyValuePair<int,string>> l=new List<KeyValuePair<int,string>>{new KeyValuePair<int,string>(Mine*2+1,me)};foreach(RmCupFoe f in Foes)l.Add(new KeyValuePair<int,string>(f.Points*2,f.Name));l.Sort((a,b)=>b.Key.CompareTo(a.Key));string s="";for(int i=0;i<l.Count;i++)s+=(i>0?"     ":"")+(i+1)+". "+l[i].Value+" "+l[i].Key/2;return s;}
  static string I(int n){return n.ToString(CultureInfo.InvariantCulture);}
  static string T(string s){return (s??"").Replace("\t"," ");}
  public void Save(RmCareer c){Forget(c);c.Set("cup.now",string.Join("\t",new[]{T(Name),I(Seed),I(Class),I(Kind),I(Legs),I(Leg),I(Fee),I(Prize),I(Mine),T(Car)})+Extra());for(int i=0;i<Foes.Count;i++)c.Set("cup.foe"+I(i),string.Join("\t",new[]{T(Foes[i].Name),T(Foes[i].Model),I(Foes[i].Seed),I(Foes[i].Points),Foes[i].Talent.ToString("0.###",CultureInfo.InvariantCulture)}));}
  public static void Forget(RmCareer c){c.Set("cup.now",(string)null);for(int i=0;i<8;i++)c.Set("cup.foe"+I(i),(string)null);}
  // Null: none is on (or its lines are spoilt).
  public static RmCup Read(RmCareer c){string[] a=c.Get("cup.now").Split('\t');if(a.Length<10)return null;int[] n=new int[8];for(int i=0;i<8;i++)if(!int.TryParse(a[i+1],NumberStyles.Integer,CultureInfo.InvariantCulture,out n[i]))return null;RmCup q=new RmCup{Name=a[0],Seed=n[0],Class=Mathf.Clamp(n[1],0,3),Kind=Mathf.Clamp(n[2],-1,6),Legs=Mathf.Clamp(n[3],1,9),Leg=Math.Max(0,n[4]),Fee=Math.Max(0,n[5]),Prize=Mathf.Clamp(n[6],0,1000000),Mine=Math.Max(0,n[7]),Car=a[9]};Extra(q,a);
   for(int i=0;i<7;i++){string[] f=c.Get("cup.foe"+I(i)).Split('\t');int seed,pts;float t;if(f.Length<5||!int.TryParse(f[2],NumberStyles.Integer,CultureInfo.InvariantCulture,out seed)||!int.TryParse(f[3],NumberStyles.Integer,CultureInfo.InvariantCulture,out pts))break;if(!float.TryParse(f[4],NumberStyles.Float,CultureInfo.InvariantCulture,out t)||!RmMath.Ok(t))t=.5f;q.Foes.Add(new RmCupFoe{Name=f[0],Model=f[1],Seed=seed,Points=Math.Max(0,pts),Talent=Mathf.Clamp01(t)});}
   return q.Foes.Count==0||q.Done?null:q;}
 }
}
