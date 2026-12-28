using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;
namespace CitiesStreetRacing {
 // v21: driving pays. One chain of tricks (RmCombo): slides, jumps, two wheels, passing by a hair, slipstreams and smashed street
 // furniture add points, each different one raises what they count for, and when nothing has happened for a moment the chain is paid
 // out. A real crash ends it for nothing. The player's own records. And two things to look for in the city: speed traps on its fast
 // straights and hidden tags in its quiet corners (RmSpots chooses them, the same for the same city).
 public enum RmTrick {Drift,Jump,Wheels,Wheelie,Near,Draft,Smash,Takedown}

 // The chain. Plain numbers, no engine calls.
 public sealed class RmCombo {
  public const float Hold=2.5f,MostPoints=50000f;public const int MostTimes=5;const int Kinds=8; // Hold: s without a trick until it is paid out
  readonly int[] did=new int[Kinds];readonly float[] on=new float[Kinds],near=new float[Kinds];
  public float Points,Left;public int Links;public RmTrick Last;
  public bool Live{get{return Points>0f;}}
  public int Times{get{return Math.Min(MostTimes,1+Links/2);}} // what the points count for: two tricks a step
  public int Score{get{return (int)(Points*Times);}}
  static float In(float v,float hi){return v>0f?v<hi?v:hi:0f;} // (a number that isn't one is nothing)
  // The same thing over and over is worth less and less, and soon raises nothing.
  float Worth(int k){int n=did[k];return n<=2?1f:1f/(1f+.4f*(n-2));}
  void Link(int k){did[k]++;if(did[k]<=4)Links++;}
  // Something done once.
  public void One(RmTrick what,float points){points=In(points,1000f);if(points<=0f)return;int k=(int)what;Link(k);Points=Math.Min(MostPoints,Points+points*Worth(k));Left=Hold;Last=what;}
  // Something that goes on: every frame it does, `rate` points a second. It counts as one trick, and as another for every four seconds.
  public void Run(RmTrick what,float rate,float dt){rate=In(rate,400f);dt=In(dt,.25f);if(rate<=0f||dt<=0f)return;int k=(int)what;float was=on[k];on[k]+=dt;if(near[k]<=0f||(int)(was/4f)!=(int)(on[k]/4f))Link(k);near[k]=.45f;
   float tired=on[k]<6f?1f:Math.Max(.1f,1f-(on[k]-6f)*.12f);Points=Math.Min(MostPoints,Points+rate*dt*Worth(k)*tired);Left=Hold;Last=what;}
  // A moment on. up: the car is in the air, the chain waits for it to land. True: nothing more came, it is to be paid out (End).
  public bool Tick(float dt,bool up){dt=In(dt,1f);for(int k=0;k<Kinds;k++)if(near[k]>0f){near[k]-=dt;if(near[k]<=0f)on[k]=0f;}if(!Live||up)return false;Left-=dt;return Left<=0f;}
  // Over, one way or the other: what it had come to.
  public int End(){int s=Score;Points=Left=0f;Links=0;for(int k=0;k<Kinds;k++){did[k]=0;on[k]=near[k]=0f;}return s;}
 }
 // What a chain is worth in money. The purse fills up by itself and holds only so much, so an hour of sliding round one square
 // never pays like racing: at most 540 in the first minute and 240 in each one after it, where a won race pays 1,500 and more.
 public sealed class RmPurse {
  public const float Holds=300f,Fills=4f,Most=250f;public float Room=Holds;
  public void Tick(float dt){if(dt>0f&&dt<10f)Room=Math.Min(Holds,Room+Fills*dt);}
  public static int Worth(int score){return score<100?0:(int)(Most*(1.0-Math.Exp(-score/2400.0))/5.0)*5;}
  public int Take(int score){int n=Math.Min(Worth(score),(int)(Room/5f)*5);Room-=n;return n;}
 }

 // Whose doing is it when another racer goes down? The player's, when they ran into them hard, or a moment before it.
 public sealed class RmRams {
  public const float Touch=3f,Crash=12f,Hard=13f,Since=2f,Again=8f; // m/s: a knock that counts, a crash that ends it, a ram that does so by itself; s: how long a knock is to blame, how long until the same one counts again
  struct One {internal float At,Speed,Told;}
  readonly Dictionary<int,One> who=new Dictionary<int,One>();
  // Two cars met at `closing`: was it (more than half of it) this one's doing? own: how fast it still goes that way, from which it was slowed by its share.
  public static bool Mine(float own,float closing,float mass,float other){return closing>0f&&own+1.25f*closing*other/Math.Max(1f,mass+other)>=closing*.5f;}
  public void Hit(int slot,float closing,float now){if(!(closing>=Touch)||closing>200f)return;One o;if(!who.TryGetValue(slot,out o))o.Told=-99f;o.Speed=now-o.At<Since?Math.Max(o.Speed,closing):closing;o.At=now;who[slot]=o;}
  // It has gone down now. How hard the player had hit it; 0: not theirs, or counted already.
  public float Down(int slot,float now){One o;if(!who.TryGetValue(slot,out o)||now-o.At>Since||now-o.Told<Again)return 0f;o.Told=now;who[slot]=o;return o.Speed;}
  // Did what happened to it this frame end it for the moment? fell: off its motorcycle; hit: by the player; crash: into anything else; was, now: its damage.
  public static bool Ends(bool fell,float hit,float crash,float was,float now){return fell||hit>=Hard||crash>=Crash||was<.85f&&now>=.85f;}
  public void Clear(){who.Clear();}
 }

 // A place in the city worth finding. Dir, Half, Fast: a speed trap's street and what three stars take (m/s); Stars, Best: what the player did there.
 public sealed class RmFind {public Vector3 P,Dir;public float Half,Fast,Best;public int Stars;public bool Got;}
 // Which places those are. By the city's own number and the place itself, never by the order of the lists: building on moves nothing. No engine calls.
 public static class RmSpots {
  public const int Traps=10,Tags=30;
  public static uint Hash(uint seed,float x,float z){unchecked{uint h=seed*2654435761u^(uint)Mathf.FloorToInt(x/8f+.5f)*73856093u^(uint)Mathf.FloorToInt(z/8f+.5f)*19349663u;h^=h>>16;h*=0x85ebca6bu;h^=h>>13;h*=0xc2b2ae35u;return h^h>>16;}}
  public static uint City(string id){unchecked{uint h=2166136261u;foreach(char c in id??"")h=(h^c)*16777619u;return h;}}
  static float Dice(uint seed,Vector3 p){return (Hash(seed,p.x,p.z)>>8)/16777216f;}
  struct Try_ {internal int A;internal RmGraph.Edge E;internal float Run;}
  // Best first (two plain arrays: this engine takes ten times as long to sort a list of structs).
  static int[] Order(List<float> score){float[] k=new float[score.Count];int[] o=new int[k.Length];for(int i=0;i<k.Length;i++){k[i]=-score[i];o[i]=i;}Array.Sort(k,o);return o;}
  // Every street from where the most of the city can be reached.
  static bool[] Main(RmGraph g){int n=g.P.Count,best=0,most=0,part=0;int[] of=new int[n];Stack<int> todo=new Stack<int>();for(int i=0;i<n;i++){if(of[i]!=0)continue;part++;int size=0;of[i]=part;todo.Push(i);while(todo.Count>0){int a=todo.Pop();size++;List<RmGraph.Edge> l=g.Out[a];for(int k=0;k<l.Count;k++)if(!l[k].Shut&&of[l[k].To]==0){of[l[k].To]=part;todo.Push(l[k].To);}}if(size>most){most=size;best=part;}}
   bool[] on=new bool[n];for(int i=0;i<n;i++)on[i]=of[i]==best;return on;}
  static Vector3 Along(RmGraph g,int a,RmGraph.Edge e){Vector3 d=g.P[e.To]-g.P[a];d.y=0f;float m=d.magnitude;return m>.01f?d/m:Vector3.forward;}
  // How long the straight line is that every street lies on (by segment). Each line is walked once, both ways from the first of its streets.
  static float[] Lines(RmGraph g,bool[] on){float[] run=new float[65536];List<int> of=new List<int>(64);for(int a=0;a<g.P.Count;a++){if(!on[a])continue;List<RmGraph.Edge> l=g.Out[a];for(int i=0;i<l.Count;i++){RmGraph.Edge e=l[i];if(e.Shut||run[e.Seg]!=0f)continue;of.Clear();of.Add(e.Seg);run[e.Seg]=1f;Vector3 d=Along(g,a,e);float m=e.Len+Walk(g,e.To,e.Seg,d.x,d.z,run,of)+Walk(g,a,e.Seg,-d.x,-d.z,run,of);for(int k=0;k<of.Count;k++)run[of[k]]=m;}}return run;}
  static float Walk(RmGraph g,int at,int seg,float fx,float fz,float[] run,List<int> of){float m=0f,dx=fx,dz=fz;for(int n=0;n<200;n++){List<RmGraph.Edge> l=g.Out[at];Vector3 p=g.P[at];int next=-1;float best=.995f,nx=0f,nz=0f;for(int i=0;i<l.Count;i++){RmGraph.Edge e=l[i];if(e.Shut||e.Seg==seg||run[e.Seg]!=0f)continue;Vector3 q=g.P[e.To];float x=q.x-p.x,z=q.z-p.z,w=(float)Math.Sqrt(x*x+z*z);if(w<.01f)continue;x/=w;z/=w;float s=x*dx+z*dz;if(s>best&&x*fx+z*fz>.975f){best=s;next=i;nx=x;nz=z;}}if(next<0)return m;RmGraph.Edge to=l[next];run[to.Seg]=1f;of.Add(to.Seg);m+=to.Len;at=to.To;seg=to.Seg;dx=nx;dz=nz;}return m;}
  // Speed traps: on long straight streets, the wide ones first. had: those there are already (they keep their places). road: the street's own shape (null: as straight as the map says).
  public static void FindTraps(RmGraph g,uint seed,List<RmFind> had,Func<ushort,RmRoad> road){bool[] on=Main(g);float[] line=Lines(g,on);List<Try_> l=new List<Try_>();List<float> score=new List<float>();for(int a=0;a<g.P.Count;a++)if(on[a])foreach(RmGraph.Edge e in g.Out[a]){if(e.Back||e.Shut||e.Len<48f||e.Half<4.5f||Math.Abs(g.P[e.To].y-g.P[a].y)>e.Len*.12f)continue;Vector3 p=g.P[a],q=g.P[e.To];float run=line[e.Seg];if(run<150f)continue;l.Add(new Try_{A=a,E=e,Run=run});score.Add(Math.Min(run,700f)/700f+Math.Min(e.Half,16f)/32f+.4f*Dice(seed,(p+q)*.5f));}
   int[] order=Order(score);
   for(float apart=700f;apart>=250f&&had.Count<Traps;apart-=150f){if(apart<500f&&had.Count>=6)break;int looks=0;foreach(int o in order){if(had.Count>=Traps||looks>400)break;Try_ t=l[o];Vector3 p=(g.P[t.A]+g.P[t.E.To])*.5f;if(!Free(had,p,apart))continue;looks++;Vector3 d=Along(g,t.A,t.E);
      if(road!=null){RmRoad r=road(t.E.Seg);if(r==null||r.C==null||r.C.Length<2||!r.Drive||r.Tunnel||!r.Straight)continue;int m=(r.C.Length-1)/2;p=r.C.Length%2==1?r.C[m]:(r.C[m]+r.C[m+1])*.5f;p.y-=r.Sink;}
      had.Add(new RmFind{P=p,Dir=d,Half=t.E.Half,Fast=Mathf.Lerp(42f,64f,(t.Run-150f)/550f)});}}}
  static bool Free(List<RmFind> l,Vector3 p,float apart){foreach(RmFind s in l){float x=s.P.x-p.x,z=s.P.z-p.z;if(x*x+z*z<apart*apart)return false;}return true;}
  // Hidden tags: at the ends of blind alleys and on the pavements of quiet streets.
  public static void FindTags(RmGraph g,uint seed,List<RmFind> had,Func<ushort,RmRoad> road){seed^=0x5bd1e995u;bool[] on=Main(g);List<Try_> l=new List<Try_>();List<float> score=new List<float>();for(int a=0;a<g.P.Count;a++)if(on[a])foreach(RmGraph.Edge e in g.Out[a]){if(e.Shut||e.Len<20f)continue;bool end=g.Open(a)==1;if(!end&&(e.Back||e.Half>9.5f||e.Len<32f))continue; /* (a blind alley's street runs either way) */
      l.Add(new Try_{A=a,E=e,Run=end?1f:0f});score.Add(Dice(seed,(g.P[a]+g.P[e.To]*3f)*.25f)+(end?.35f:0f)-(e.Half>8.5f?.1f:0f));}
   int[] order=Order(score);
   for(float apart=420f;apart>=60f&&had.Count<Tags;apart*=.6f){int looks=0;foreach(int o in order){if(had.Count>=Tags||looks>600)break;Try_ t=l[o];Vector3 a=g.P[t.A],b=g.P[t.E.To];if(!Free(had,(a+b)*.5f,apart))continue;looks++;float f=t.Run>0f?Mathf.Clamp(9f/Math.Max(20f,t.E.Len),.05f,.4f):.3f+.4f*Dice(seed+7u,a+b),side=(Hash(seed+3u,a.x,a.z)&1)==0?1f:-1f;Vector3 d=Along(g,t.A,t.E),p=Vector3.Lerp(a,b,f);float half=t.E.Half;
      if(road!=null){RmRoad r=road(t.E.Seg);if(r==null||r.C==null||r.C.Length<2||!r.Drive||r.Tunnel||r.Raised)continue;float s=(t.E.Back?1f-f:f)*r.Length;int k=0;while(k<r.C.Length-2&&r.At[k+1]<s)k++;Vector3 u=r.C[k+1]-r.C[k];p=r.C[k]+u*Mathf.Clamp01((s-r.At[k])/Math.Max(.01f,r.At[k+1]-r.At[k]));u.y=0f;if(u.sqrMagnitude>.001f)d=u.normalized;half=r.Half;}
      p+=new Vector3(d.z,0f,-d.x)*(side*Math.Max(1.5f,half-1.6f));if(!Free(had,p,apart*.8f))continue;had.Add(new RmFind{P=p,Dir=d,Half=half});}}}

  // Stars for going past at v: 3 for the trap's own mark, 2 for four fifths of it, 1 for three fifths.
  public static int Stars(float v,float fast){return !(v>0f)||!(fast>0f)?0:v>=fast?3:v>=fast*.8f?2:v>=fast*.6f?1:0;}
  static readonly int[] StarPay={0,150,300,600};
  public static int Pay(int had,int now){int n=0;for(int i=had+1;i<=now&&i<=3;i++)n+=StarPay[i];return n;}
  // The tag's own money, more for each ten, and for the last of them.
  public static int TagPay(int found,int of){return 100+(found%10==0?1000:0)+(found>=of&&of>=10?2500:0);}
  // Has it driven past the trap between two moments?
  public static bool Past(RmFind s,Vector3 was,Vector3 now){Vector3 a=was-s.P,b=now-s.P,m=now-was;if(m.x*m.x+m.z*m.z>25f*25f||Math.Abs(b.y)>5f)return false;float x=a.x*s.Dir.x+a.z*s.Dir.z,y=b.x*s.Dir.x+b.z*s.Dir.z;if(x>0f==y>0f)return false;float t=x/(x-y),lat=Mathf.Lerp(a.x*s.Dir.z-a.z*s.Dir.x,b.x*s.Dir.z-b.z*s.Dir.x,t);return Math.Abs(lat)<s.Half+3f;}

  // ---- kept as one line for each city ----
  static string N(float v){return v.ToString("0.##",CultureInfo.InvariantCulture);}
  public static string Write(List<RmFind> l,bool traps){System.Text.StringBuilder b=new System.Text.StringBuilder();foreach(RmFind s in l){if(b.Length>0)b.Append(';');b.Append(N(s.P.x)).Append(',').Append(N(s.P.y)).Append(',').Append(N(s.P.z)).Append(',');if(traps)b.Append(N(s.Dir.x)).Append(',').Append(N(s.Dir.z)).Append(',').Append(N(s.Half)).Append(',').Append(N(s.Fast)).Append(',').Append(s.Stars).Append(',').Append(N(s.Best));else b.Append(s.Got?'1':'0');}return b.ToString();}
  // Whatever is spoilt is left out; nothing throws.
  public static List<RmFind> Read(string t,bool traps){List<RmFind> l=new List<RmFind>();if(string.IsNullOrEmpty(t))return l;foreach(string p in t.Split(';')){string[] w=p.Split(',');if(w.Length<(traps?9:4)||l.Count>=(traps?Traps:Tags))continue;float[] f=new float[w.Length];bool ok=true;for(int i=0;i<w.Length;i++)if(!float.TryParse(w[i],NumberStyles.Float,CultureInfo.InvariantCulture,out f[i])||!RmMath.Ok(f[i])||Math.Abs(f[i])>20000f)ok=false;if(!ok)continue;
    RmFind s=new RmFind{P=new Vector3(f[0],f[1],f[2])};if(traps){Vector3 d=new Vector3(f[3],0f,f[4]);if(!(d.magnitude>.5f))continue;s.Dir=d.normalized;s.Half=Mathf.Clamp(f[5],2f,40f);s.Fast=Mathf.Clamp(f[6],20f,120f);s.Stars=Mathf.Clamp((int)f[7],0,3);s.Best=Mathf.Clamp(f[8],0f,300f);}else s.Got=f[3]>.5f;l.Add(s);}return l;}

  // ---- what they look like: plain corners, before Unity makes a mesh of them ----
  static int V(FxShape s,float x,float y,float z,float a,float w){s.V.Add(new Vector3(x,y,z));s.C.Add(new Color(w,w,w,a));return s.V.Count-1;}
  static void T(FxShape s,int a,int b,int c){s.T.Add(a);s.T.Add(b);s.T.Add(c);}
  // A star 2 across with a raised middle on both sides, so that it glints as it turns.
  public static FxShape Star(){FxShape s=new FxShape();int f=V(s,0f,0f,.3f,1f,1f),b=V(s,0f,0f,-.3f,1f,1f),first=s.V.Count;for(int i=0;i<10;i++){float g=i*Mathf.PI/5f,r=i%2==0?1f:.45f;V(s,Mathf.Sin(g)*r,Mathf.Cos(g)*r,0f,.9f,i%2==0?1f:.55f);}for(int i=0;i<10;i++){int p=first+i,q=first+(i+1)%10;T(s,f,p,q);T(s,b,q,p);}return s;}
  // A speedometer: a ring open at the bottom, its marks, and a needle well over to the right. 2 across, facing along z.
  public static FxShape Dial(){FxShape s=new FxShape();const int n=30;const float a0=-2.35f,a1=2.35f;for(int i=0;i<=n;i++){float g=Mathf.Lerp(a0,a1,i/(float)n),x=Mathf.Sin(g),y=Mathf.Cos(g);V(s,x*.82f,y*.82f,0f,.95f,1f);V(s,x,y,0f,.95f,1f);}for(int i=0;i<n;i++){int k=i*2;T(s,k,k+1,k+3);T(s,k,k+3,k+2);}
   for(int i=0;i<7;i++){float g=Mathf.Lerp(a0,a1,i/6f),x=Mathf.Sin(g),y=Mathf.Cos(g);int p=V(s,x*.6f-y*.035f,y*.6f+x*.035f,0f,.9f,1f);V(s,x*.6f+y*.035f,y*.6f-x*.035f,0f,.9f,1f);V(s,x*.76f+y*.035f,y*.76f-x*.035f,0f,.9f,1f);V(s,x*.76f-y*.035f,y*.76f+x*.035f,0f,.9f,1f);T(s,p,p+1,p+2);T(s,p,p+2,p+3);}
   {float x=Mathf.Sin(1.25f),y=Mathf.Cos(1.25f);int p=V(s,-y*.1f-x*.15f,x*.1f-y*.15f,0f,1f,1f);V(s,y*.1f-x*.15f,-x*.1f-y*.15f,0f,1f,1f);V(s,x*.72f,y*.72f,0f,1f,1f);T(s,p,p+1,p+2);}return s;}
 }

 public sealed partial class RacerMode {
  // ================================================================== driving well
  float combo,comboT,nearT;string comboText="";readonly Dictionary<int,float> passed=new Dictionary<int,float>(); // combo, comboT, comboText: what the screen shows of the chain (RacerModeScreen.cs)
  static readonly string[] TrickNames={"DRIFT  ","AIR  ","TWO WHEELS  ","WHEELIE  ","CLOSE CALL  ","SLIPSTREAM  ","SMASH  ","TAKEDOWN  "},TrickTimes={"","","  x2","  x3","  x4","  x5"};
  readonly RmCombo chain=new RmCombo();readonly RmPurse purse=new RmPurse();
  float cleanWas,hard,draftWas,slideM,slideP,airS,peak,nitroRest,comboSaid,crashRest;bool wasUp,fellWas,tricksIn;int shownScore=-1,shownWhat;Vector3 trickP,upFrom;bool cashDirty;int trickErrors;
  float bestSlide,bestJump,bestCombo,bestSpeed; // (as kept in the career file: "best.*")
  static readonly Color TrickGold=new Color(1f,.8f,.3f),TrickSky=new Color(.6f,.9f,1f),TrickRed=new Color(1f,.45f,.35f);
  void TrickOops(Exception ex){if(trickErrors++<5)Debug.LogWarning("[RaceLab] Racer mode, tricks: "+ex);}
  static string SpeedText(float v){return Mathf.RoundToInt(v*(Mph?2.23694f:3.6f)).ToString(CultureInfo.InvariantCulture)+(Mph?" mph":" km/h");}
  static string FarText(float m){return Mph?Mathf.RoundToInt(m*3.28084f).ToString(CultureInfo.InvariantCulture)+" ft":Mathf.RoundToInt(m).ToString(CultureInfo.InvariantCulture)+" m";}
  void Tricks(float dt){try{TricksNow(dt);}catch(Exception ex){TrickOops(ex);}}
  void TricksNow(float dt){RmCar c=me.C;if(!RmMath.Ok(c.P)||!c.Sane)return;purse.Tick(dt);if(nitroRest>0f)nitroRest-=dt;
   if(!tricksIn){tricksIn=true;trickP=c.P;cleanWas=c.Clean;draftWas=c.Draft;wasUp=false;hard=0f;}
   Vector3 went=c.P-trickP;Vector3 from=trickP;trickP=c.P;bool put=went.sqrMagnitude>Mathf.Pow(Math.Max(c.Speed,20f)*dt*1.6f+6f,2f); /* (put back on the road, or on a grid) */if(put){slideM=slideP=0f;wasUp=false;airS=0f;draftWas=c.Draft;peak=0f;}
   bool play=phase==Phase.Roam||phase==Phase.Race,crash=c.Fell&&!fellWas||c.Clean<cleanWas-.05f&&c.Clean<.12f||hard>8f;fellWas=c.Fell;if(crashRest>0f)crashRest-=dt;
   // (somebody else ends the chain by setting what is shown to 0: a person knocked over)
   if(crash&&crashRest<=0f&&play){crashRest=1f;Did(RmDeed.Crash,Math.Max(8f,hard));}if(chain.Live&&(crash||combo==0f&&shownScore>0))TrickLost();hard=0f;cleanWas=c.Clean;if(crash){slideM=slideP=0f;wasUp=false;airS=0f;}
   if(!play){if(chain.Live)TrickPaid();TrickShow();return;}
   // slides: by how fast and how far round
   if(c.Drifting&&c.Grounded&&c.Speed>9f&&Math.Abs(c.DriftAngle)>.18f){float rate=c.Speed*Math.Min(1f,Math.Abs(c.DriftAngle))*6f;chain.Run(RmTrick.Drift,rate,dt);slideM+=c.Speed*dt;slideP+=rate*dt;}
   else if(slideM>0f&&c.Grounded){if(slideP>60f)Did(RmDeed.Drift,slideP);Record(ref bestSlide,"best.drift",slideM,40f,1f,"LONGEST DRIFT  ",false);slideM=slideP=0f;}
   // jumps: paid once it is down again and still going
   if(!c.Grounded){if(!wasUp){wasUp=true;upFrom=from;}airS=Math.Max(airS,c.AirTime);}
   else if(wasUp){wasUp=false;float a=airS,far=RmMath.Flat(c.P-upFrom).magnitude;airS=0f;if(a>.5f&&far>8f){chain.One(RmTrick.Jump,60f+140f*Math.Min(a,5f));Did(RmDeed.Jump,a);if(!Record(ref bestJump,"best.jump",far,15f,1f,"LONGEST JUMP  ",false)&&a>.7f)Popup("AIR "+a.ToString("0.0",CultureInfo.InvariantCulture)+" s  "+FarText(far),1.4f,TrickSky);}}
   if(c.Grounded&&c.Speed>12f){if(Math.Abs(c.Roll)>.4f)chain.Run(RmTrick.Wheels,45f,dt);else if(c.S.Bike?RmBikes.Wheelie(c.Pitch):c.Pitch>.15f)chain.Run(RmTrick.Wheelie,c.S.Bike?22f:35f,dt);}
   // close behind another racer
   if(c.Speed>20f&&c.Draft>draftWas+1e-5f){chain.Run(RmTrick.Draft,28f,dt);if(c.Draft>=1f&&draftWas<1f)chain.One(RmTrick.Draft,60f);}draftWas=c.Draft;
   // past oncoming or slower traffic by a hair
   nearT-=dt;if(c.Speed>20f){List<RmMover> close=city.Close;Vector3 f=c.Forward,t=c.Right;for(int i=0;i<close.Count;i++){RmMover m=close[i];if(m.Parked)continue;Vector3 d=m.P-c.P;float a=Vector3.Dot(d,f),s=Math.Abs(Vector3.Dot(d,t))-m.Size.x*.5f-c.HalfWidth;if(Math.Abs(a)>2.5f||s>1.1f||s<0f||Math.Abs(d.y)>2f||(c.V-m.V).magnitude<14f)continue;float last;if(passed.TryGetValue(m.Id,out last)&&clock-last<4f)continue;passed[m.Id]=clock;c.Fill(.06f);if(nearT<=0f){nearT=.6f;closeCalls++;chain.One(RmTrick.Near,70f+30f*Mathf.Clamp01(1f-s));Did(RmDeed.NearMiss);}}}
   if(passed.Count>400)passed.Clear();
   // a police car that gave up beside the player (Unit takes it away with its next look)
   for(int i=0;i<cops.Count;i++){RmCar u=cops[i].C;if(u.Damage>=1f&&!downed.Contains(cops[i])){downed.Add(cops[i]);if((u.P-c.P).sqrMagnitude<12f*12f){chain.One(RmTrick.Takedown,200f);Did(RmDeed.Takedown,1f,"police");}}}if(cops.Count==0&&downed.Count>0)downed.Clear();
   // the fastest: told once it is over, not at every step of the way up
   if(c.Speed>peak&&c.Speed<200f)peak=c.Speed;else if(peak>bestSpeed+.4f&&peak>40f&&c.Speed<peak-2.5f){float v=peak;peak=0f;Record(ref bestSpeed,"best.speed",v,40f,.4f,"TOP SPEED  ",true);Did(RmDeed.TopSpeed,v);}else if(c.Speed<30f)peak=0f;
   if(chain.Tick(dt,!c.Grounded))TrickPaid();TrickShow();}
  readonly List<Ride> downed=new List<Ride>();
  // ---- the other racers taken down ---- (from After, once a frame, before anybody's knocks are cleared)
  sealed partial class Ride {internal float RamWas;} // its damage a frame ago
  readonly RmRams rams=new RmRams();int ramFrame=-1;string ramBy="";float ramByAt=-9f; // ramBy: who ran into the player last
  void Rams(){try{if(me==null)return;bool play=(phase==Phase.Roam||phase==Phase.Race)&&!me.Duty;float now=Time.time;List<RmHit> mine=me.C.Hits;
    for(int k=0;k<rides.Count;k++){Ride r=rides[k];if(r==me)continue;RmCar c=r.C;float was=r.RamWas,hit=0f,crash=0f;r.RamWas=c.Damage;
     for(int i=0;i<c.Hits.Count;i++){RmHit h=c.Hits[i];if(h.Kind>1)continue;bool both=false;if(h.Kind==1)for(int j=0;j<mine.Count&&!both;j++)both=mine[j].Kind==1&&mine[j].At==h.At; /* (Bump gives both the same) */
      if(!both)crash=Math.Max(crash,h.Speed);else if(RmRams.Mine(Vector3.Dot(me.C.V,h.N),h.Speed,me.C.S.Mass*(me.C.Ramming?6f:1f),c.S.Mass*(c.Ramming?6f:1f))){hit=Math.Max(hit,h.Speed);rams.Hit(r.Slot,h.Speed,now);}else if(h.Speed>=RmRams.Touch){ramBy=r.Cop?"police":r.Name;ramByAt=now;}}
     if(!play||r.Cop||r.Tag=="mate"||r.Law.Caught||!c.Sane)continue;bool fell=c.Fell&&(r.Bk==null||!r.Bk.Down);
     if(fell&&me.C.S.Power==RmPower.Shock&&me.C.PowerLeft>0f&&Vector3.Dot(c.P-me.C.P,me.C.Forward)>0f&&(c.P-me.C.P).sqrMagnitude<55f*55f)rams.Hit(r.Slot,8f,now); /* (blown off by the player's shock wave) */
     if(!RmRams.Ends(fell,hit,crash,was,c.Damage))continue;float hard=rams.Down(r.Slot,now);if(hard<=0f)continue;chain.One(RmTrick.Takedown,200f);Popup(r.Name.ToUpperInvariant()+" TAKEN DOWN",1.6f,TrickGold);Did(RmDeed.Takedown,hard,r.Name);}
   }catch(Exception ex){TrickOops(ex);}}
  // For the screen: the words only when the number changes, five times a second at most.
  void TrickShow(){combo=chain.Score;comboT=chain.Left;if(!chain.Live){shownScore=-1;comboText="";combo=0f;return;}int s=chain.Score/10*10,w=(int)chain.Last*8+chain.Times;float now=Time.unscaledTime;if(s==shownScore&&w==shownWhat||shownScore>=0&&now-comboSaid<.2f)return;shownScore=s;shownWhat=w;comboSaid=now;comboText=TrickNames[(int)chain.Last]+RmHudMath.Money(s)+TrickTimes[chain.Times];}
  void TrickLost(){int s=chain.End();shownScore=-1;combo=comboT=0f;comboText="";if(s>=250)Popup("COMBO LOST  "+RmHudMath.Money(s),1.5f,TrickRed);}
  void TrickPaid(){int t=chain.Times,s=chain.End(),cash=purse.Take(s);shownScore=-1;combo=comboT=0f;comboText="";if(s<100)return;if(cash>0){Shop.Pay(cash);cashDirty=true;}
   RmCar c=me.C;bool shot=s>=1200&&nitroRest<=0f&&c.Tank<c.Full-.05f&&phase!=Phase.Done;if(shot){nitroRest=15f;c.Pour(1f);}
   bool best=Record(ref bestCombo,"best.combo",s,400f,1f,null,false);if(cash>0||best)Popup((best?"BEST COMBO  ":"COMBO  ")+RmHudMath.Money(s)+(cash>0?"  +"+GarageBench.Money(cash):"")+(shot?"  + NITRO":""),best?2.4f:1.6f,TrickGold);Did(RmDeed.Combo,s,TrickTimes[t].Trim());}
  // A best of the player's own: kept when beaten, and told unless it is the first there is. True: told (label null: whoever asked tells it).
  bool Record(ref float best,string key,float now,float least,float more,string label,bool speed){if(!RmMath.Ok(now)||now<least||now<best+more)return false;bool had=best>0f;best=now;Career.Set(key,now);CareerDirty=true;if(!had)return false;if(label!=null)Popup("NEW BEST - "+label+(speed?SpeedText(now):FarText(now)),2.4f,TrickGold);return true;}

  // ---- being told what was hit ---- (in the middle of a step: only counted here)
  void Struck(RmCar car,float speed){if(car.S.Power==RmPower.Ram)car.Fill(speed>8f?.35f:.1f);else if(car.S.Power==RmPower.Shock&&speed>8f)car.Fill(.12f);if(speed>8f&&!car.Ramming)hard=Math.Max(hard,speed);}
  void HitThing(RmCar car,RmSolid s,float speed){if(me==null||car!=me.C)return;if(car.S.Power==RmPower.Ram)car.Fill(.08f);Heat(1f);if(phase!=Phase.Roam&&phase!=Phase.Race)return;chain.One(RmTrick.Smash,s!=null&&s.Tree!=null?20f:35f);Did(RmDeed.Smash);}
  void Broken(Vector3 at,Vector3 dir,float speed,bool tree){if(RaceFx.Me!=null){RaceFx.Me.RmBits(at,dir,speed+4f,tree?new Color(.2f,.42f,.14f,1f):new Color(.45f,.45f,.47f,1f));if(!tree)RaceFx.Me.RmSparks(at,dir,speed*.6f);}}

  // ================================================================== speed traps and hidden tags
  readonly List<RmFind> traps=new List<RmFind>(),tags=new List<RmFind>();string spotCity="";Vector3 spotP;float trapRest;bool trapTold,tagTold;Mesh starMesh,dialMesh;
  static readonly Color TagBlue=new Color(.25f,.85f,1f);static readonly Color[] TrapColours={new Color(.92f,.95f,1f),new Color(1f,.62f,.32f),new Color(.82f,.88f,1f),new Color(1f,.83f,.28f)};
  static string CityKey(){SimulationMetaData m=SimulationManager.instance.m_metaData;string id=m!=null&&!string.IsNullOrEmpty(m.m_gameInstanceIdentifier)?m.m_gameInstanceIdentifier:m!=null?m.m_CityName:"";return RmSpots.City(id).ToString("x8");}
  partial void OnEnter_Tricks(){try{trickErrors=0;tricksIn=false;rams.Clear();ramByAt=-9f;chain.End();downed.Clear();combo=comboT=peak=slideM=slideP=0f;comboText="";shownScore=-1;OldJump();bestSlide=Career.Real("best.drift");bestJump=Career.Real("best.jump");bestCombo=Career.Real("best.combo");bestSpeed=Career.Real("best.speed");Spots();}catch(Exception ex){TrickOops(ex);}}
  // The places of this city: as they were kept, less those whose street is gone, and new ones for these.
  void Spots(){spotCity=CityKey();traps.Clear();tags.Clear();spotP=me.C.P;uint seed=RmSpots.City(spotCity);string a=Career.Get("tricks.traps."+spotCity),b=Career.Get("tricks.tags."+spotCity);foreach(RmFind s in RmSpots.Read(a,true))if(OnStreet(s.P,s.Half))traps.Add(s);foreach(RmFind s in RmSpots.Read(b,false))if(s.Got||OnStreet(s.P,24f))tags.Add(s);
   if(traps.Count<6)RmSpots.FindTraps(graph,seed,traps,city.Road);if(tags.Count<RmSpots.Tags)RmSpots.FindTags(graph,seed,tags,city.Road);KeepSpots();}
  readonly List<RmRoad> spotRoads=new List<RmRoad>();
  bool OnStreet(Vector3 p,float near){spotRoads.Clear();city.Roads(p,near,spotRoads);foreach(RmRoad r in spotRoads){int k;float t,lat;if(r.Drive&&r.Find(p.x,p.z,out k,out t,out lat)&&Math.Abs(Mathf.Lerp(r.C[k].y,r.C[k+1].y,t)-p.y)<8f)return true;}return false;}
  void KeepSpots(){if(spotCity.Length==0)return;string a=RmSpots.Write(traps,true),b=RmSpots.Write(tags,false);if(a!=Career.Get("tricks.traps."+spotCity)){Career.Set("tricks.traps."+spotCity,a);CareerDirty=true;}if(b!=Career.Get("tricks.tags."+spotCity)){Career.Set("tricks.tags."+spotCity,b);CareerDirty=true;}}
  int TrapStars(){int n=0;foreach(RmFind s in traps)n+=s.Stars;return n;}int TagsGot(){int n=0;foreach(RmFind s in tags)if(s.Got)n++;return n;}
  void Earn(int cash){Shop.Pay(cash);cashDirty=true;CareerDirty=true;}
  partial void OnFrame_Tricks(float dt){if(me==null)return;Vector3 was=spotP,now=me.C.P;spotP=now;if(trapRest>0f)trapRest-=dt;if(phase!=Phase.Roam||!RmMath.Ok(now))return;try{
    for(int i=0;i<traps.Count;i++){RmFind s=traps[i];float x=s.P.x-now.x,z=s.P.z-now.z,d=x*x+z*z;if(d>300f*300f)continue;if(!trapTold&&me.C.Speed>15f){trapTold=true;HudSay("A speed trap is near: go through the lit signs as fast as you can",0);}if(trapRest>0f||!RmSpots.Past(s,was,now)||me.C.Speed<12f)continue;trapRest=4f;Trapped(s,me.C.Speed);break;}
    for(int i=0;i<tags.Count;i++){RmFind s=tags[i];if(s.Got)continue;float x=s.P.x-now.x,z=s.P.z-now.z,d=x*x+z*z;if(d<70f*70f&&!tagTold){tagTold=true;HudSay("A hidden tag is close by: drive through the blue star",0);}if(d>4.2f*4.2f||Math.Abs(s.P.y-now.y)>5f)continue;s.Got=true;int n=TagsGot(),cash=RmSpots.TagPay(n,tags.Count);Earn(cash);Career.Add("tricks.found",1);Popup("TAG "+n+" OF "+tags.Count+"  +"+GarageBench.Money(cash),2.4f,TagBlue);if(sound!=null)sound.Gate();RmLights.Flash(s.P+Vector3.up*1.5f,TagBlue,FxTune.GatePower*1.5f,FxTune.GateRange,.35f);KeepSpots();Did(RmDeed.Found,1f,"tag");break;}
   }catch(Exception ex){TrickOops(ex);}}
  void Trapped(RmFind s,float v){int stars=RmSpots.Stars(v,s.Fast),cash=RmSpots.Pay(s.Stars,stars);bool best=v>s.Best+.3f,had=s.Best>0f;if(best)s.Best=v;string say="SPEED TRAP  "+SpeedText(v)+(stars==0?"":stars==1?"  -  1 STAR":"  -  "+stars+" STARS")+(cash>0?"  +"+GarageBench.Money(cash):best&&had?"  -  YOUR BEST HERE":"");if(stars>s.Stars)s.Stars=stars;if(cash>0)Earn(cash);
   Popup(say,2.8f,TrapColours[stars]);if(stars<3)HudSay((stars==2?"Three stars here: ":stars==1?"Two stars here: ":"One star here: ")+SpeedText(s.Fast*(stars==2?1f:stars==1?.8f:.6f)+.14f),0);RmLights.Flash(s.P+Vector3.up*4f,Color.white,FxTune.GatePower*2f,FxTune.GateRange*1.5f,.12f);if(best||cash>0)KeepSpots();Did(RmDeed.SpeedTrap,v,TrapStarText[stars]);}
  static readonly string[] TrapStarText={"0","1","2","3"};
  static Mesh MeshOf(FxShape s,string name){Mesh m=new Mesh{name=name,hideFlags=HideFlags.HideAndDontSave};m.SetVertices(s.V);m.SetColors(s.C);m.SetTriangles(s.T,0);m.RecalculateBounds();return m;}
  // Drawn, not made: nothing of them stands in the city, and only what is near is drawn at all.
  partial void OnDraw_Tricks(RenderManager.CameraInfo info){if(phase!=Phase.Roam||garage||trickErrors>=5)return;try{Vector3 at=me.C.P;float glow=GateGlow,t=RaceFx.Clock;
    for(int i=0;i<traps.Count;i++){RmFind s=traps[i];float x=s.P.x-at.x,z=s.P.z-at.z,d=x*x+z*z;if(d>420f*420f)continue;if(dialMesh==null)dialMesh=MeshOf(RmSpots.Dial(),"RaceLab dial");if(starMesh==null)starMesh=MeshOf(RmSpots.Star(),"RaceLab star");float a=Mathf.Clamp01((420f-Mathf.Sqrt(d))/80f);Color c=TrapColours[s.Stars];Vector3 side=new Vector3(s.Dir.z,0f,-s.Dir.x);
     for(int k=-1;k<=1;k+=2){ /* a sign at either kerb, turned to whoever comes along the street from its own side */Vector3 p=s.P+side*(k*RmHooks.Side*(s.Half-.6f))+Vector3.up*3.4f;Quaternion q=RmMath.Axis(Vector3.up,Mathf.Atan2(s.Dir.x*k,s.Dir.z*k));FxDraw.Put(dialMesh,FxDraw.Cover,p,q,new Vector3(1f,1f,1f),c,glow*1.2f,a);FxDraw.Halo(p,info.m_rotation,3.2f,c,FxTune.HaloGlow*.6f,a*.35f*Mathf.Lerp(.5f,1f,dark));
      for(int n=0;n<3;n++){bool on=n<s.Stars;FxDraw.Put(starMesh,FxDraw.Cover,p+side*((n-1)*.62f)+Vector3.up*(1.45f+(n==1?.14f:0f)),q,new Vector3(.27f,.27f,.27f),on?TrapColours[3]:TrapColours[0],on?glow*1.5f:glow*.6f,on?a:a*.28f);}}}
    for(int i=0;i<tags.Count;i++){RmFind s=tags[i];if(s.Got)continue;float x=s.P.x-at.x,z=s.P.z-at.z,d=x*x+z*z;if(d>240f*240f)continue;if(starMesh==null)starMesh=MeshOf(RmSpots.Star(),"RaceLab star");float a=Mathf.Clamp01((240f-Mathf.Sqrt(d))/60f);Vector3 p=s.P+Vector3.up*(1.45f+.16f*Mathf.Sin(t*2.1f+i));FxDraw.Put(starMesh,FxDraw.Cover,p,RmMath.Axis(Vector3.up,Mathf.Repeat(t*1.7f+i,Mathf.PI*2f)),new Vector3(.7f,.7f,.7f),TagBlue,glow*1.4f,a);FxDraw.Halo(p,info.m_rotation,2.6f,TagBlue,FxTune.HaloGlow*.7f,a*.45f);}
   }catch(Exception ex){TrickOops(ex);}}
  // On the map: every trap (gold once it has all its stars), a tag only from close by - they are meant to be found.
  partial void OnMap_Tricks(){if(phase!=Phase.Roam||map==null)return;Vector3 at=me.C.P;for(int i=0;i<traps.Count;i++){map.Named="Speed trap";map.Dot(traps[i].P,4.6f,traps[i].Stars>=3?TrapColours[3]:TrapColours[0],false,2);}for(int i=0;i<tags.Count;i++){RmFind s=tags[i];if(s.Got)continue;float x=s.P.x-at.x,z=s.P.z-at.z;if(x*x+z*z<130f*130f){map.Named="Hidden tag";map.Dot(s.P,3.6f,TagBlue,false,2);}}}
  partial void OnRace_Tricks(){rams.Clear();ramByAt=-9f;chain.End();combo=comboT=0f;comboText="";shownScore=-1;tricksIn=false;KeepCash();}
  // The money of the chains and finds goes into the file where the game stops anyway: at a race, the menu, the end. Never while driving.
  void KeepCash(){try{if(cashDirty){cashDirty=false;SaveShop();}if(CareerDirty)SaveCareer();}catch(Exception ex){TrickOops(ex);}}
  partial void OnLeave_Tricks(){try{if(chain.Live&&me!=null)TrickPaid();}catch(Exception){}KeepCash();if(starMesh!=null)Destroy(starMesh);if(dialMesh!=null)Destroy(dialMesh);starMesh=dialMesh=null;traps.Clear();tags.Clear();downed.Clear();tricksIn=false;}
  const int HowPage=4;
  partial void OnMenu_Tricks(){KeepCash();if(menuUi.Pages.Count<=HowPage)return;List<RmItem> l=menuUi.Pages[HowPage].Items;
   l.Add(RmItem.Heading("Driving that pays"));l.Add(RmItem.Text("Slides, jumps, two wheels, passing traffic by a hair, slipstreams and broken street furniture make a chain. Every other trick raises what it counts for, up to five times. When nothing has happened for two and a half seconds it is paid out, and a good one fills up a bar of nitro. Crash hard and it is lost. A race still pays far more."));
   l.Add(RmItem.Heading("Speed traps and hidden tags"));l.Add(RmItem.Text("Lit signs stand on the fast straights of your city: go through as fast as you can for one, two or three stars, each paid once. White diamonds on the map show them, gold when you have all three. In quiet streets and blind alleys float blue stars: drive through one to take it. Each pays, and every tenth pays more. You have "+TrapStars()+" of "+traps.Count*3+" stars and "+TagsGot()+" of "+tags.Count+" tags in this city."));
   l.Add(RmItem.Heading("Your bests"));l.Add(RmItem.Text("Longest drift: "+(bestSlide>0f?FarText(bestSlide):"none yet")+". Longest jump: "+(bestJump>0f?FarText(bestJump):"none yet")+". Best combo: "+(bestCombo>0f?RmHudMath.Money(Mathf.RoundToInt(bestCombo)):"none yet")+". Top speed: "+(bestSpeed>0f?SpeedText(bestSpeed):"none yet")+"."));}
 }
}
