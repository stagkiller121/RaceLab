using System;
using System.Collections.Generic;
using ColossalFramework.Math;
using UnityEngine;
namespace CitiesStreetRacing {
 // The race course (engine v4, 2026-10-30; user: the racers "seem to go in other directions at the beginning of the
 // race"). One course per race, shared by every racer: built while the cars line up, leg by leg from the start line
 // in the direction the grid faces, each leg carrying on in the lane the last one arrived in (no U-turns), a circuit's
 // last leg back to the start line in the starting direction, laps unrolled. Before this, every racer asked the
 // pathfinder for its own route from wherever it stood, in either direction, and the field split up at the flare.
 //
 // The strip: points every 4 m along the roads' centres (bezier corridors through junctions), the width kerb to kerb
 // across both directions (the verge too on roads without a sidewalk), road heights from the lanes (bridges, tunnels,
 // hills), and a minimum-curvature racing line through it.
 public sealed partial class RaceCourse:IRoad {
  public const float Spacing=4f,CarHalf=1.1f,LineMargin=.4f,Kerb=.35f,Verge=3f,MaxGrade=.35f;
  // building
  readonly List<Vector3> bc=new List<Vector3>(),bl=new List<Vector3>();readonly List<float> bpave=new List<float>(),bhalf=new List<float>();readonly List<bool> btun=new List<bool>(),braise=new List<bool>(),btwo=new List<bool>();readonly List<ushort> bseg=new List<ushort>();readonly List<bool> bdeck=new List<bool>(),bdirt=new List<bool>();
  readonly List<byte> bside=new List<byte>();readonly List<sbyte> bsdir=new List<sbyte>();
  // finished (laps unrolled): centre (y = road height), direction and right across the road; distance along; limits
  // for the car's centre (Lo..Hi), the paved half width, the kerb line; racing line offset, its curvature, the grade
  public Vector3[] C,D,R;public float[] S,Lo,Hi,Pave,Wall,O,K,Grade;public bool[] Tunnel,Raised;public int Count;
  public bool Closed;public int Laps=1,LapPoints;public float LapLength,FinishAt=float.MaxValue,TrapS=-1f;public float[] Checkpoints=new float[0];
  // v7: the road segment under each point (0 in junctions), the speed camera at the speed trap (beside the road, facing
  // the traffic), a rolling start's green flag shown
  public ushort[] Seg;public Vector3 CameraAt,CameraFace;public volatile bool Green;public bool Venue;
  // v8: a bridge or elevated road deck under each point (the land below it is not the ground; null: none)
  public bool[] Deck; // Venue: a race track (Race Day), no speed cameras
  public bool Legal; // v13: a legal race (the Race maker's Legal section): no speed cameras either
  // v12 rally (user: "rally races where they can race on the dirt roads and the drifting and dirt particles will appear
  // more when on dirt, but when the racers go on the road as part of their race, the dirt particles disappear"): a gravel
  // or dirt road under each point (the game marks them: NetInfo.m_setVehicleFlags has OnGravel). On it the tyres grip
  // less (DirtGrip; gravel tyres RallyGrip), so the cars slide more and the drivers brake earlier (RaceDriver.Prepare).
  public bool[] Dirt;public const float DirtGrip=.7f,RallyGrip=.86f;
  // v13 the road's edges and surface (user: the physics list - surfaces, the wet, kerbs and potholes): what is past the
  // tarmac at each point (0 unknown: the old verge, 1 a sidewalk behind a kerb, 2 a verge: a gravel shoulder, then grass),
  // which way the point runs along its road segment (+1 / -1, for the segment's paint lines and tram rails), puddles in
  // the dips (0-1 deep, per lap point), how far the racing line has been dried by the cars (0-1, per lap point); the
  // paint lines and rails of each segment (metres to the right of the segment's own direction); how worn a segment is
  // (0 new - 1 wrecked: potholes past 0.35; the game: its condition)
  public const byte SideUnknown=0,SideWalk=1,SideVerge=2;
  public byte[] Side;public sbyte[] SegDir;public float[] Dip,Dry;public Dictionary<ushort,float[]> Paint,Rails;public Func<ushort,float> Wear;
  public const float KerbLip=.12f,ShoulderGrip=.72f,GrassGrip=.58f,WalkGrip=.85f,Shoulder=1.2f;
  public volatile bool Ready,Failed;public string Name="";
  public Func<float,float,float> Terrain; // ground height beside the road (game: the terrain); null: a little below the road
  public int Points{get{return bc.Count;}}
  public Vector3 LastPoint{get{return bc.Count>0?bc[bc.Count-1]:Vector3.zero;}}
  public Vector3 LastLane{get{return bl.Count>0?bl[bl.Count-1]:Vector3.zero;}}

  // A point of the strip while building: where the lane runs, the road's centre there, paved half width, half width the
  // racers may use (with the verge), in a tunnel, raised (bridge, elevated).
  // twoWay: traffic both ways on this road (lane discipline keeps the racing line to its own side there).
  public void Add(Vector3 lane,Vector3 centre,float pave,float half,bool tunnel,bool raised,bool twoWay=false,ushort segment=0,bool deck=false,bool dirt=false,byte side=SideUnknown,sbyte segDir=0){
   if(bc.Count>0&&Flat(centre-bc[bc.Count-1])<Spacing*.5f)return;
   if(bc.Count>0)built+=Flat(centre-bc[bc.Count-1]);bc.Add(centre);bl.Add(lane);bpave.Add(pave);bhalf.Add(Math.Max(pave,half));btun.Add(tunnel);braise.Add(raised);btwo.Add(twoWay);bseg.Add(segment);bdeck.Add(deck);bdirt.Add(dirt);bside.Add(side);bsdir.Add(segDir);}
  float built;public float Length{get{return built;}} // how long the strip is so far (while building)
  // Checkpoints the racing line must pass close to (set before Finish); left-hand traffic (the own side is the left).
  public bool NoMemory; // v16: a one-off course (a chase run, a unit's way in, a city car's stretch) - nothing learned or saved about it
  public int LinePasses=400; // how long the racing line is worked on (a chase run's way out, laid while the cars drive: fewer)
  // v28: earth jumps across the whole width, each at the place nearest to it (set before Finish): eight metres up to a lip, four down behind it.
  public List<Vector3> Mounds;public const float MoundHigh=1.3f;static readonly float[] mound={0f,.5f,1f,.1f};
  // Where a mound is asked for in a bend or at the start it is left out: they are taken straight or not at all.
  void Pile(Vector3[] c,int n,bool closed){foreach(Vector3 m in Mounds){int best=-1;float bd=30f*30f;for(int i=0;i<n;i++){float d=Flat3(c[i]-m).sqrMagnitude;if(d<bd){bd=d;best=i;}}if(best<5||best>n-5)continue;Vector3 a=Flat3(c[best]-c[best-3]),b=Flat3(c[best+3]-c[best]);if(Vector3.Dot(a.normalized,b.normalized)<.96f)continue;for(int q=0;q<4;q++)c[best-2+q].y+=High*mound[q];Piled.Add(c[best]);}}
  public readonly List<Vector3> Piled=new List<Vector3>(); // the ones that are there
  public List<Vector3> Gates;public bool LeftHand;public const float GateHalf=2.5f;
  // Lane discipline (panel): 0 the racing line uses the whole road, 1 it keeps to its own side of two-way roads
  // (crossing the middle by a metre at most); overtaking and getting round traffic always may use the whole road.
  public static volatile float Discipline=.35f;

  // Done building: directions, distances, limits, the racing line, curvature and grades, then the laps unrolled
  // (closed: one extra lap past the finish line).
  public void Finish(bool closed,int laps){
   int n=bc.Count;if(closed&&n>4&&Flat(bc[n-1]-bc[0])<Spacing*.75f)n--;
   if(n<4){Failed=true;return;}
   // a sprint ends at its finish line: 100 m of run-off straight on past it, to roll on and pull up in (v9: was 60 m)
   int finish=n-1;if(!closed){Vector3 dir=Flat3(bc[n-1]-bc[n-2]);if(dir.sqrMagnitude>.01f){dir.Normalize();for(int q=1;q<=25;q++){bc.Add(bc[n-1]+dir*(Spacing*q));bl.Add(bl[n-1]+dir*(Spacing*q));bpave.Add(bpave[n-1]);bhalf.Add(bhalf[n-1]);btun.Add(btun[n-1]);braise.Add(braise[n-1]);btwo.Add(btwo[n-1]);bseg.Add(0);bdeck.Add(false);bdirt.Add(n-1<bdirt.Count&&bdirt[n-1]);bside.Add(n-1<bside.Count?bside[n-1]:SideUnknown);bsdir.Add(0);}n=bc.Count;}} // run-off: laid straight on, no road under it
   Vector3[] c=new Vector3[n],d=new Vector3[n],r=new Vector3[n];float[] s=new float[n],lo=new float[n],hi=new float[n],pave=new float[n],wall=new float[n],o=new float[n],k=new float[n],grade=new float[n];bool[] tun=new bool[n],rais=new bool[n];
   for(int i=0;i<n;i++){c[i]=bc[i];pave[i]=bpave[i];tun[i]=btun[i];rais[i]=braise[i];}
   // v15 (user: realistic roads): the road's centre eased - the game's 4 m points kink at junctions and step over crests,
   // which jolted the cars and threw them at the kerbs; two passes in plan, one in height
   if(SmoothRoads&&n>6){Vector3[] t2=new Vector3[n];for(int pass=0;pass<2;pass++){for(int i=0;i<n;i++){if(!closed&&(i==0||i==n-1)){t2[i]=c[i];continue;}Vector3 a=c[Wrap(i-1,n,closed)],b=c[Wrap(i+1,n,closed)];
     t2[i]=new Vector3(.25f*a.x+.5f*c[i].x+.25f*b.x,pass==0?.25f*a.y+.5f*c[i].y+.25f*b.y:c[i].y,.25f*a.z+.5f*c[i].z+.25f*b.z);}Array.Copy(t2,c,n);}}
   if(Mounds!=null)Pile(c,n,closed);
   for(int i=0;i<n;i++){Vector3 dd=Flat3(c[Next(i,n,closed)]-c[Prev(i,n,closed)]);d[i]=dd.sqrMagnitude>.01f?dd.normalized:(i>0?d[i-1]:Vector3.forward);r[i]=new Vector3(d[i].z,0f,-d[i].x);}
   for(int i=1;i<n;i++)s[i]=s[i-1]+Flat(c[i]-c[i-1]);float lap=closed?s[n-1]+Flat(c[0]-c[n-1]):s[n-1];
   for(int i=0;i<n;i++){float h=Math.Max(0f,bhalf[i]-CarHalf);lo[i]=-h;hi[i]=h;wall[i]=bhalf[i]+Kerb;o[i]=Mathf.Clamp(Vector3.Dot(Flat3(bl[i]-c[i]),r[i]),-h,h);}
   // the racing line keeps to the tarmac (verges are only for getting round traffic)
   float[] llo=new float[n],lhi=new float[n];for(int i=0;i<n;i++){float h=Math.Min(hi[i],Math.Max(0f,pave[i]-CarHalf));llo[i]=-h;lhi[i]=h;o[i]=Mathf.Clamp(o[i],-h,h);}
   // lane discipline: on two-way roads the line keeps mostly to its own side
   float disc=Mathf.Clamp01(Discipline);if(disc>0f)for(int i=0;i<n&&i<btwo.Count;i++){if(!btwo[i])continue;if(LeftHand)lhi[i]=Mathf.Lerp(lhi[i],Math.Min(lhi[i],1f),disc);else llo[i]=Mathf.Lerp(llo[i],Math.Max(llo[i],-1f),disc);o[i]=Mathf.Clamp(o[i],llo[i],lhi[i]);}
   // checkpoint gates: within 12 m of each checkpoint the line passes within GateHalf of where it was put
   if(Gates!=null)foreach(Vector3 g in Gates){int gi=-1;float gd=40f*40f;for(int i=0;i<n;i++){float dd=Flat3(c[i]-g).sqrMagnitude;if(dd<gd){gd=dd;gi=i;}}if(gi<0)continue;
    float lat=Mathf.Clamp(Vector3.Dot(Flat3(g-c[gi]),r[gi]),llo[gi],lhi[gi]);
    for(int j=0;j<n;j++){float ds=Math.Abs(s[j]-s[gi]);if(closed)ds=Math.Min(ds,lap-ds);if(ds>12f)continue;float a=Math.Max(llo[j],lat-GateHalf),b=Math.Min(lhi[j],lat+GateHalf);if(a>b)a=b=Mathf.Clamp(lat,llo[j],lhi[j]);llo[j]=a;lhi[j]=b;o[j]=Mathf.Clamp(o[j],a,b);}}
   // v15: what stands along the road (RoadCollision): the room round it narrowed, each side's own wall
   float[] wl=(float[])wall.Clone(),wr=(float[])wall.Clone();{bool[] dk=new bool[n];for(int i=0;i<n&&i<bdeck.Count;i++)dk[i]=bdeck[i];RoadCollision.Narrow(this,c,r,n,closed,lo,hi,llo,lhi,wl,wr,pave,wall,tun,rais,dk);for(int i=0;i<n;i++)o[i]=Mathf.Clamp(o[i],llo[i],lhi[i]);}
   if(!KeepLane){Smooth(c,r,llo,lhi,o,closed,20);MinCurvature(c,r,llo,lhi,o,closed,LinePasses,LineMargin,1.7f);} // (v15: a city car keeps to its lane)
   for(int i=0;i<n;i++)k[i]=Curvature(P(c,r,o,Wrap(i-2,n,closed)),P(c,r,o,i),P(c,r,o,Wrap(i+2,n,closed)));
   float[] k2=new float[n];for(int i=0;i<n;i++)k2[i]=(k[Wrap(i-1,n,closed)]+k[i]+k[Wrap(i+1,n,closed)])/3f;k=k2;
   for(int i=0;i<n;i++){int a=Prev(i,n,closed),b=Next(i,n,closed);float run=Flat(c[b]-c[a]);grade[i]=run>.5f?Mathf.Clamp((c[b].y-c[a].y)/run,-MaxGrade,MaxGrade):0f;}
   // v15 braking zones: where the cars brake hard for a bend, the surface is polished - slippery in the wet
   float[] polish=new float[n];for(int i=0;i<n;i++){if(Math.Abs(k[i])>1f/150f)continue;float most=0f;for(int q=1;q<=10;q++)most=Math.Max(most,Math.Abs(k[Wrap(i+q,n,closed)]));if(most>1f/40f)polish[i]=Mathf.Clamp01((most-1f/40f)*40f);}
   int copies=closed?Math.Max(1,laps)+1:1,N=n*copies;
   C=new Vector3[N];D=new Vector3[N];R=new Vector3[N];S=new float[N];Lo=new float[N];Hi=new float[N];Pave=new float[N];Wall=new float[N];WallL=new float[N];WallR=new float[N];Polish=new float[N];O=new float[N];K=new float[N];Grade=new float[N];Tunnel=new bool[N];Raised=new bool[N];Seg=new ushort[N];Deck=new bool[N];Dirt=new bool[N];Side=new byte[N];SegDir=new sbyte[N];
   for(int l=0;l<copies;l++)for(int i=0;i<n;i++){int j=l*n+i;Seg[j]=i<bseg.Count?bseg[i]:(ushort)0;Deck[j]=i<bdeck.Count&&bdeck[i];Dirt[j]=i<bdirt.Count&&bdirt[i];Side[j]=i<bside.Count?bside[i]:SideUnknown;SegDir[j]=i<bsdir.Count?bsdir[i]:(sbyte)0;C[j]=c[i];D[j]=d[i];R[j]=r[i];S[j]=l*lap+s[i];Lo[j]=lo[i];Hi[j]=hi[i];Pave[j]=pave[i];Wall[j]=wall[i];WallL[j]=wl[i];WallR[j]=wr[i];Polish[j]=polish[i];O[j]=o[i];K[j]=k[i];Grade[j]=grade[i];Tunnel[j]=tun[i];Raised[j]=rais[i];}
   // v13 puddles: where the road dips (lower than the road both sides within 40 m by 25 cm or more), water stands in the wet
   Dip=new float[n];Dry=new float[n];
   for(int i=0;i<n;i++){if(tun[i]||i<bdeck.Count&&bdeck[i])continue;float y=c[i].y,upA=0f,upB=0f;bool low=true;
    for(int q=1;q<=10&&low;q++){int a=Wrap(i-q,n,closed),b=Wrap(i+q,n,closed);if(c[a].y<y-.02f||c[b].y<y-.02f)low=false;upA=Math.Max(upA,c[a].y-y);upB=Math.Max(upB,c[b].y-y);}
    if(low){float depth=Math.Min(upA,upB);if(depth>.25f)for(int q=-2;q<=2;q++){int j=Wrap(i+q,n,closed);Dip[j]=Math.Max(Dip[j],Mathf.Clamp01((depth-.15f)/.8f)*(1f-.3f*Math.Abs(q)));}}}
   Count=N;LapPoints=n;LapLength=lap;Closed=closed;Laps=Math.Max(1,laps);FinishAt=closed?Laps*lap:S[finish];
   bc.Clear();bl.Clear();bpave.Clear();bhalf.Clear();btun.Clear();braise.Clear();btwo.Clear();bseg.Clear();bdeck.Clear();bdirt.Clear();bside.Clear();bsdir.Clear();Ready=true;}
  static int Prev(int i,int n,bool closed){return closed?(i-1+n)%n:Math.Max(0,i-1);}
  static int Next(int i,int n,bool closed){return closed?(i+1)%n:Math.Min(n-1,i+1);}
  static int Wrap(int i,int n,bool closed){return closed?((i%n)+n)%n:Mathf.Clamp(i,0,n-1);}
  static Vector3 P(Vector3[] c,Vector3[] r,float[] o,int i){return c[i]+r[i]*o[i];}

  // Taut line: every point moves to the middle of its neighbours (a string pulled tight), inside [lo, hi].
  public static void Smooth(Vector3[] c,Vector3[] r,float[] lo,float[] hi,float[] o,bool closed,int passes){int n=c.Length;
   for(int k=0;k<passes;k++)for(int i=closed?0:1;i<(closed?n:n-1);i++){Vector3 m=(P(c,r,o,Wrap(i-1,n,closed))+P(c,r,o,Wrap(i+1,n,closed)))*.5f;o[i]=Mathf.Clamp(Vector3.Dot(Flat3(m-c[i]),r[i]),lo[i],hi[i]);}}
  // Minimum-curvature line (see EngineRules.MinCurvature), closed courses wrapping round.
  public static void MinCurvature(Vector3[] c,Vector3[] r,float[] lo,float[] hi,float[] o,bool closed,int passes,float margin,float w){int n=c.Length;
   for(int k=0;k<passes;k++)for(int i=closed?0:1;i<(closed?n:n-1);i++){Vector3 t;
    if(!closed&&(i<2||i>n-3))t=(P(c,r,o,i-1)+P(c,r,o,i+1))*.5f;else t=(4f*(P(c,r,o,Wrap(i-1,n,closed))+P(c,r,o,Wrap(i+1,n,closed)))-P(c,r,o,Wrap(i-2,n,closed))-P(c,r,o,Wrap(i+2,n,closed)))/6f;
    float a=lo[i]+margin,b=hi[i]-margin;if(a>b)a=b=(lo[i]+hi[i])*.5f;o[i]=Mathf.Clamp(o[i]+w*(Vector3.Dot(Flat3(t-c[i]),r[i])-o[i]),a,b);}}
  public static float Curvature(Vector3 a,Vector3 b,Vector3 c){return EngineRules.Curvature(a,b,c);}

  // ---- queries ----
  public Vector3 Line(int i){return C[i]+R[i]*O[i];}
  // Where p is: the strip point before it (hint, kept for next time), distance along, offset across (+ right).
  public void Project(Vector3 p,ref int hint,out float s,out float lat,out float frac){
   int k=Mathf.Clamp(hint,0,Count-2);
   for(int g=0;g<64;g++){if(k<Count-2&&Vector3.Dot(Flat3(p-C[k+1]),D[k+1])>=0f)k++;else if(k>0&&Vector3.Dot(Flat3(p-C[k]),D[k])<0f)k--;else break;}
   hint=k;Vector3 seg=Flat3(C[k+1]-C[k]);float len2=seg.sqrMagnitude;frac=len2>1e-4f?Mathf.Clamp01(Vector3.Dot(Flat3(p-C[k]),seg)/len2):0f;
   s=S[k]+frac*(S[k+1]-S[k]);Vector3 rr=Vector3.Lerp(R[k],R[k+1],frac);if(rr.sqrMagnitude>1e-4f)rr.Normalize();lat=Vector3.Dot(Flat3(p-Vector3.Lerp(C[k],C[k+1],frac)),rr);}
  public float LineAt(int k,float frac){return Mathf.Lerp(O[k],O[Math.Min(Count-1,k+1)],frac);}
  public float WallAt(int k,float frac){return Mathf.Lerp(Wall[k],Wall[Math.Min(Count-1,k+1)],frac);}
  public Vector3 LineDir(int k){Vector3 d=Flat3(Line(Math.Min(Count-1,k+1))-Line(k));return d.sqrMagnitude>.01f?d.normalized:D[k];}
  // Index of the first point at or past distance s, searching forward from k.
  public int At(int k,float s){k=Mathf.Clamp(k,0,Count-1);while(k<Count-1&&S[k]<s)k++;while(k>0&&S[k-1]>=s)k--;return k;}
  public float CurvatureAt(int k,float s){int j=At(k,s);if(j==0)return K[0];float f=Mathf.Clamp01((s-S[j-1])/Math.Max(.1f,S[j]-S[j-1]));return Mathf.Lerp(K[j-1],K[j],f);}
  // IRoad: the road's own height on the paved strip, bridges and tunnels; the ground beside it on verges.
  // The ground under a point, looked up every time a wheel asks (v8, 2026-10-31; user: racers "stay on that exact height
  // and don't move down where the actual land is ... scan the land in real time"). On the course's road: the road's own
  // surface where a real lane runs (and always on a bridge deck or in a tunnel). Everywhere else - the verge, the grass,
  // a junction or run-off stretch that hangs over a dip - the land itself (Terrain: the game's ground under that very
  // point, as the game itself places things), eased in over the first 1.5 m past the tarmac. Before, the land beside the
  // road was held to within 0.6 m of the road's height, and racers off the road floated at it.
  public const float Hang=2f; // a stretch with no road under it more than this above the land gives way to the land
  public void Surface(Vector3 p,int hint,out float height,out float grip){float w;bool l;Ground(p,hint,out height,out grip,out w,out l);}
  // v13: and the water there (0 dry, 1 a wet road, past 0.6 standing water: puddles in the dips, the gutter by the kerb;
  // the racing line dries as the cars run it, Dry), whether it is loose ground (dirt, gravel, grass), the kerb's lip up
  // to a sidewalk, a gravel shoulder then grass on a verge, potholes on a worn road, and in the wet the paint lines and
  // tram rails are slippery
  // ---- v15 the road itself (user: "make the physics more realistic for the cars on the roads") ----
  public static volatile bool SmoothRoads=true,RoadRealism=true;public static int RealOff; // bench SR_REALOFF15 bits: 1 crown, 2 banking, 4 cobbles, 8 drains, 16 manholes, 32 sideways gravity // panel (Settings > Driving: realistic roads); bench SR_NOROADS=1
  public float[] Polish;public bool KeepLane; // v15: a city car's course: the line is its lane
  public struct RoadKind {public float Grip;public bool Fast,Cobbles;}
  static readonly Dictionary<ushort,KeyValuePair<NetInfo,RoadKind>> kinds=new Dictionary<ushort,KeyValuePair<NetInfo,RoadKind>>();
  // a road's surface by its type (the game's road name): highways smooth and grippy and banked in their bends, cobbled
  // and brick streets slippery and rough, the rest ordinary town tarmac
  public static RoadKind KindOf(ushort seg){RoadKind d=new RoadKind{Grip=.98f};if(seg==0)return d;
   try{NetInfo info=NetManager.instance.m_segments.m_buffer[seg].Info;if(info==null)return d;KeyValuePair<NetInfo,RoadKind> kv;lock(kinds){if(kinds.TryGetValue(seg,out kv)&&kv.Key==info)return kv.Value;}
    string n=info.name??"";RoadKind r=n.IndexOf("Highway",StringComparison.OrdinalIgnoreCase)>=0||n.IndexOf("Expressway",StringComparison.OrdinalIgnoreCase)>=0?new RoadKind{Grip=1.02f,Fast=true}:
     n.IndexOf("Cobble",StringComparison.OrdinalIgnoreCase)>=0||n.IndexOf("Brick",StringComparison.OrdinalIgnoreCase)>=0||n.IndexOf("Stone",StringComparison.OrdinalIgnoreCase)>=0?new RoadKind{Grip=.9f,Cobbles=true}:
     info.m_halfWidth>=11f?new RoadKind{Grip=1f,Fast=true}:d;
    lock(kinds)kinds[seg]=new KeyValuePair<NetInfo,RoadKind>(info,r);return r;}catch(Exception){return d;}}
  // the road's shape and surface under a wheel on the tarmac: a 2% crown to each kerb; a fast road banked up to 6% in its
  // bends (the inside lower); the road type's grip, cobbles' rattle; the polished braking zones in the wet; the gutter's
  // drains every 30 m by the kerb and a manhole in each lane every 55 m, a couple of centimetres down - each a kick at the
  // wheel that finds it
  // v15 drawn height (2026-11-04; user: "Fix the car's physics a little bit. The tires seem to sink into the road"): the
  // game's road is drawn flat at its lane height; the crown, the banking, drains, manholes and potholes are felt by the
  // car's springs and tyres, but the car is drawn on the road as the game draws it - LastShape: how far the last Ground
  // call put the surface below the game's road (the physics keeps it per wheel: CarState.Shape; RaceEngine.Write adds it
  // back)
  [ThreadStatic] public static float LastShape;
  void Real(int k,float s,float lat,float pave,ushort seg,float water,ref float height,ref float grip){float h0=height;try{RealShape(k,s,lat,pave,seg,water,ref height,ref grip);}finally{LastShape+=h0-height;}}
  void RealShape(int k,float s,float lat,float pave,ushort seg,float water,ref float height,ref float grip){RoadKind rk=KindOf(seg);
   if((RealOff&1)==0)height-=.02f*Math.Min(Math.Abs(lat),pave);
   if(rk.Fast&&(RealOff&2)==0){float slope=Mathf.Clamp(Math.Abs(K[k])*90f,0f,.06f)*Math.Sign(K[k]);height-=slope*lat;}
   grip*=rk.Grip;if(rk.Cobbles&&(RealOff&4)==0)height+=.006f*Mathf.Sin(s*12f)*Mathf.Sin(lat*9f);
   if(Polish!=null&&water>0f)grip*=1f-.05f*Polish[k]*Math.Min(1f,water);
   float a=Math.Abs(lat);if((RealOff&8)==0&&a>pave-.6f&&a<pave-.1f&&Frac(s/30f)<.03f)height-=.025f; // a drain grate in the gutter
   float lane=pave*.5f;if((RealOff&16)==0&&Math.Abs(a-lane)<.35f&&Frac((s+17f)/55f)<.012f)height-=.015f;} // a manhole cover
  static float Frac(float x){return x-Mathf.Floor(x);}
  public void Ground(Vector3 p,int hint,out float height,out float grip,out float water,out bool loose){LastShape=0f;float s,lat,frac;Project(p,ref hint,out s,out lat,out frac);int k=hint,k1=Math.Min(Count-1,k+1);
   float road=Mathf.Lerp(C[k].y,C[k1].y,frac),pave=Mathf.Lerp(Pave[k],Pave[k1],frac),off=Math.Abs(lat)-pave-.2f;height=road;bool dirt=Dirt!=null&&(Dirt[k]||Dirt[k1]);grip=dirt?DirtGrip:1f;loose=dirt;
   bool tunnel=Tunnel[k]||Tunnel[k1],deck=Deck!=null&&(Deck[k]||Deck[k1]);byte side=Side!=null?Side[k]:SideUnknown;
   water=Water(k,lat,pave,tunnel);
   if(Soft!=null&&(Soft[k]||Soft[k1])){float sf=Mathf.Lerp(Soft[k]?1f:0f,Soft[k1]?1f:0f,frac),ld=Terrain!=null?Terrain(p.x,p.z):road;height=Mathf.Lerp(road,ld,sf);grip=sf>.5f?GrassGrip*(1f-.2f*Math.Min(1f,water)):1f;loose=sf>.5f;return;}
   if(Terrain==null){if(off>0f&&!tunnel&&!Raised[k]){grip=.62f;height=road-.05f;loose=true;}else if(off<=0f&&RoadRealism)Real(k,s,lat,pave,0,water,ref height,ref grip);return;} // no land to look at (the bench, Race Day tracks): the road's own height
   if(tunnel){if(off>0f)grip=.62f;return;} // underground: the tunnel's floor
   bool lane=Seg!=null&&(Seg[k]!=0||Seg[k1]!=0); // a real road under it (junction corridors and the run-off have none)
   float land=deck&&off<=0f||lane&&off<=0f?road:Terrain(p.x,p.z),surface=road; // (the land is looked up only where it counts)
   if(!deck&&!lane&&road-land>Hang)surface=Mathf.Lerp(road,land,Mathf.Clamp01((road-land-Hang)/1.5f));
   if(off<=0f){height=surface;if(lane){float hole=Pothole(p,Seg[k]!=0?Seg[k]:Seg[k1]);height-=hole;LastShape+=hole;grip*=Lines(k,lat,water);}if(RoadRealism)Real(k,s,lat,pave,lane?(Seg[k]!=0?Seg[k]:Seg[k1]):(ushort)0,water,ref height,ref grip);if(deck&&water>0f)grip*=1f-.08f*Math.Min(1f,water);return;}
   if(deck){grip=.62f;if(off>Mathf.Lerp(Wall[k],Wall[k1],frac)-pave-.2f)height=land;else height=surface;return;} // beside a bridge: its deck up to the barrier, then the drop
   if(side==SideWalk&&!Raised[k]){grip=WalkGrip;loose=false;height=surface+KerbLip*Mathf.Clamp01(off/.06f);return;} // up the kerb onto the sidewalk
   loose=true;grip=side==SideVerge?(off<Shoulder?ShoulderGrip:GrassGrip*(1f-.2f*Math.Min(1f,water))):.62f; // a gravel shoulder, then the grass (muddy in the wet)
   height=Mathf.Lerp(surface,land,Mathf.Clamp01(off/1.5f));}
  // The water at a point: none dry; on a wet road (RaceDriver.Wet) the racing line dries as cars run it (Dry); the
  // gutter by the kerb holds water, and so do the dips (Dip) - more than the tyres can push away at speed (CarPhysics.WaterGrip).
  public float Water(int k,float lat,float pave,bool tunnel){float wet=RaceDriver.Wet;if(wet<=.01f||tunnel)return 0f;int i=LapPoints>0?k%LapPoints:k;
   float w=wet;if(Dry!=null&&i<Dry.Length&&Dry[i]>0f){float d=(lat-O[k])/1.4f;w*=1f-.75f*Dry[i]*Mathf.Exp(-d*d);}
   if(Math.Abs(lat)>pave-.7f)w=Math.Max(w,wet*(.6f+.5f*wet)); // the gutter
   if(Dip!=null&&i<Dip.Length&&Dip[i]>0f)w=Math.Max(w,wet*(.7f+.9f*Dip[i])); // a puddle
   return w;}
  // A car ran point k on the line (RaceEngine, every car step): its tyres squeeze the water off - unless it still rains.
  public void Drying(int k,float lat,float rain){if(Dry==null||LapPoints<=0)return;int i=k%LapPoints;if(i>=Dry.Length||Math.Abs(lat-O[k])>2.5f)return;Dry[i]=Mathf.Clamp01(Dry[i]*(1f-.3f*rain)+.025f*(1f-rain));}
  // Potholes on a worn road (Wear past 0.35): a hole now and then in each 2.5 m square, up to 5 cm deep in the middle.
  float Pothole(Vector3 p,ushort seg){if(Wear==null||seg==0)return 0f;float wv=Wear(seg);if(wv<=.35f)return 0f;float x=p.x/2.5f,z=p.z/2.5f;int ix=Mathf.FloorToInt(x),iz=Mathf.FloorToInt(z);
   uint h=(uint)(ix*73856093)^(uint)(iz*19349663)^2654435761u;h^=h<<13;h^=h>>17;h^=h<<5;float u1=(h&1023)/1024f,u2=(h>>10&1023)/1024f,u3=(h>>20&1023)/1024f;if(u1>(wv-.35f)/.65f*.35f)return 0f;
   float dx=(x-ix-(.2f+.6f*u2))*2.5f,dz=(z-iz-(.2f+.6f*u3))*2.5f,r=.45f+.4f*u1,d2=(dx*dx+dz*dz)/(r*r);return d2>=1f?0f:.05f*(wv-.35f)/.65f*(1f-d2);}
  // Paint lines and tram rails under a tyre (its 20 cm patch over them): rails always a little, both much more in the wet.
  float Lines(int k,float lat,float water){if(SegDir==null||Seg==null||Seg[k]==0||SegDir[k]==0)return 1f;float ls=lat*SegDir[k],g=1f;float[] a;
   if(water>0f&&Paint!=null&&Paint.TryGetValue(Seg[k],out a))foreach(float m in a){float d=Math.Abs(ls-m);if(d<.18f)g=Math.Min(g,1f-.35f*Math.Min(1f,water)*(1f-d/.18f));}
   if(Rails!=null&&Rails.TryGetValue(Seg[k],out a))foreach(float m in a){float d=Math.Abs(ls-m);if(d<.15f)g=Math.Min(g,1f-(.12f+.33f*Math.Min(1f,water))*(1f-d/.15f));}
   return g;}
  public float GradeAlong(int hint,Vector3 fw){int k=Mathf.Clamp(hint,0,Count-1);return Grade[k]*Vector3.Dot(fw,D[k]);}

  // Checkpoints along the course (in race order, laps unrolled): each is passed where the course comes closest to it
  // after the one before. The finish is the last one.
  // (v9: at the checkpoint's own level - a course passing under a bridge with a checkpoint on it doesn't count it there,
  // nor one on a bridge over a checkpoint; a checkpoint at no road's level, from an older save, as before)
  public const float Level=5f;
  public void SetCheckpoints(IList<Vector3> seq,float reach){float[] at=new float[seq.Count];int from=0;
   for(int q=0;q<seq.Count;q++){int best=-1;float bd=reach*reach;
    for(int pass=0;pass<2&&best<0;pass++)for(int i=from;i<Count;i++){if(pass==0&&Math.Abs(C[i].y-seq[q].y)>Level)continue;float d=Flat3(C[i]-seq[q]).sqrMagnitude;if(d<bd){bd=d;best=i;}else if(best>=0&&d>bd+400f)break;}
    if(best<0){at[q]=q>0?at[q-1]:0f;continue;}at[q]=S[best];from=best+1;}
   Checkpoints=at;if(seq.Count>0)FinishAt=Math.Max(at[seq.Count-1],Math.Min(FinishAt,at[seq.Count-1]));}

  // A course from a centre line (bench, tests): half widths as given, flat verge-less road.
  public static RaceCourse FromCentre(IList<Vector3> centre,IList<float> half,bool closed,int laps){RaceCourse c=new RaceCourse();
   for(int i=0;i<centre.Count;i++)c.Add(centre[i],centre[i],half[i],half[i],false,false);c.Finish(closed,laps);return c;}

  static float Flat(Vector3 v){v.y=0;return v.magnitude;}
  static Vector3 Flat3(Vector3 v){v.y=0;return v;}
 }

 // Builds a race course with the game's pathfinder while the cars line up (simulation thread). Legs are asked for one
 // after the other: each starts in the lane (and direction) the last one arrived in.
 sealed partial class CourseBuilder {
  internal readonly RaceCourse Course=new RaceCourse();
  readonly List<Vector3> stops,seq;readonly bool closed;readonly int laps;readonly Vector3 p0;
  PathUnit.Position start,from;int leg,legs,ok;uint unit;float since;bool waiting;
  internal bool Done{get{return Course.Ready||Course.Failed;}}
  internal void Abort(){if(waiting){PathManager.instance.ReleasePath(unit);waiting=false;}if(!Course.Ready)Course.Failed=true;}
  // p0: behind the grid; startLane: the lane there running the way the grid faces; stops: one lap's checkpoints (or
  // the sprint's); seq: every checkpoint in race order (laps unrolled), for progress and the finish.
  internal CourseBuilder(Vector3 p0,PathUnit.Position startLane,List<Vector3> stops,bool closed,int laps,List<Vector3> seq,string name){
   this.p0=p0;start=from=startLane;this.stops=stops;this.closed=closed;this.laps=laps;this.seq=seq;legs=stops.Count+(closed?1:0);Course.Name=name??"";legStart=p0;}
  internal void Step(float dt){
   if(Done)return;since+=dt;
   if(!waiting){if(leg>=legs){Complete();return;}
    // the shortest roads to the checkpoint (RoutePlanner); the game's pathfinder (fastest, may detour) if that fails
    bool home=closed&&leg==legs-1;Vector3 target=home?p0:stops[leg];List<PathUnit.Position> lanes;float length;int roads;
    if(RoutePlanner.Shortest&&RoutePlanner.Plan(from,home?start:default(PathUnit.Position),target,out lanes,out length,out roads,Rally)){PathUnit.Position last;
     PathUnit.Position was=from;if(Lay(lanes,leg==0,target,out last)){from=last;ok++;Leg("shortest roads",length,roads,target);Record(lanes,leg==0,target,Branching&&RaceBranches.Enabled?RaceBranches.Alternatives(was,target,lanes,length,Rally):null);}leg++;return;}
    if(!Request()){leg++;return;}waiting=true;since=0f;return;}
   byte flags=PathManager.instance.m_pathUnits.m_buffer[unit].m_pathFindFlags;
   if((flags&PathUnit.FLAG_READY)!=0){PathUnit.Position last;Vector3 target=closed&&leg==legs-1?p0:stops[leg];float before=Course.Points>0?Course.Length:0f;List<PathUnit.Position> got;if(Append(unit,leg==0,target,out last,out got)){from=last;ok++;Leg("the game's route",Course.Length-before,0,target);Record(got,leg==0,target,null);}PathManager.instance.ReleasePath(unit);waiting=false;leg++;}
   else if((flags&PathUnit.FLAG_FAILED)!=0||since>8f){PathManager.instance.ReleasePath(unit);waiting=false;leg++;}} // unreachable checkpoint: skipped
  bool Request(){PathUnit.Position endA,endB=default(PathUnit.Position);
   if(closed&&leg==legs-1)endA=start; // back to the start line, the way the grid faces
   else{float da,db;if(!PathManager.FindPathPosition(stops[leg],ItemClass.Service.Road,NetInfo.LaneType.Vehicle,VehicleInfo.VehicleType.Car,VehicleInfo.VehicleCategory.PassengerCar,false,false,64f,false,false,out endA,out endB,out da,out db))return false;}
   return PathManager.instance.CreatePath(out unit,ref SimulationManager.instance.m_randomizer,SimulationManager.instance.m_currentBuildIndex,from,default(PathUnit.Position),endA,endB,NetInfo.LaneType.Vehicle,VehicleInfo.VehicleType.Car,VehicleInfo.VehicleCategory.PassengerCar,20000f,false,false,false,true);}
  // The log line for a leg: how far the checkpoint was in a straight line and how long the route there is.
  internal float Jumps; // v28: earth jumps, from so many metres on (0: none)
  internal bool Quiet; // no log lines (the Race maker's path preview)
  internal bool Rally; // v12: legs on the shortest roads counting gravel roads cheaper (RoutePlanner.Plan rally)
  void Leg(string how,float length,int roads,Vector3 target){Vector3 here=legStart;legStart=target;if(Quiet)return;float straight=Flat(target-here);
   Debug.Log("[StreetRacing] Course \""+Course.Name+"\" leg "+(leg+1)+"/"+legs+" on "+how+": "+length.ToString("0")+" m"+(roads>0?" over "+roads+" roads":"")+" for "+straight.ToString("0")+" m in a straight line"+(straight>50f&&length>straight*2.2f?" (a detour)":""));}
  Vector3 legStart;
  void Complete(){
   if(ok==0||Course.Points<8){Course.Failed=true;return;}
   Course.Terrain=(x,z)=>TerrainManager.instance.SampleDetailHeightSmooth(new Vector3(x,0f,z));Course.Wear=SegWear;
   // a circuit whose last leg found no way back to the start line is raced once, as a sprint
   bool loop=closed&&Flat(Course.LastPoint-p0)<40f;Course.Gates=stops;Course.LeftHand=SimulationManager.instance.m_metaData!=null&&SimulationManager.instance.m_metaData.m_invertTraffic==SimulationMetaData.MetaBool.True;if(Jumps>0f)Course.Humps(Jumps,Mathf.Clamp((int)(Course.Length/360f),1,6));Course.Finish(loop,loop?laps:1);if(Course.Ready){Course.SetCheckpoints(seq,TrackRules.CheckpointReach*1.5f);Branch(loop);if(Branching)ShortcutWork.Want(Course);}}
  // ---- v13 branching routes (RaceBranches) ----
  internal bool Branching; // a race's course (the meets, the Race maker): look for other ways round each leg
  readonly List<List<PathUnit.Position>> legLanes=new List<List<PathUnit.Position>>();readonly List<List<List<PathUnit.Position>>> legAlts=new List<List<List<PathUnit.Position>>>();
  readonly List<Vector3> legTargets=new List<Vector3>();readonly List<bool> legFirst=new List<bool>();readonly List<int> legEnds=new List<int>();
  void Record(List<PathUnit.Position> lanes,bool first,Vector3 target,List<List<PathUnit.Position>> alts){legLanes.Add(lanes);legFirst.Add(first);legTargets.Add(target);legAlts.Add(alts??new List<List<PathUnit.Position>>());legEnds.Add(Course.Points-1);}
  // Every combination worth laying (RaceBranches.Combos) as a course of its own, mapped onto this one.
  void Branch(bool loop){if(!Branching||!RaceBranches.Enabled||legLanes.Count==0)return;int[] counts=new int[legLanes.Count];int any=0;for(int i=0;i<counts.Length;i++){counts[i]=legAlts[i].Count;any+=counts[i];}if(any==0)return;
   List<RaceCourse> ways=new List<RaceCourse>();System.Random rng=new System.Random((int)(SimulationManager.instance.m_currentFrameIndex&0x7fffffff));
   foreach(int[] pick in RaceBranches.Combos(counts,rng)){CourseBuilder b=new CourseBuilder(p0,start,stops,closed,laps,seq,Course.Name){Quiet=true,Rally=Rally};List<int> ends=new List<int>();bool ok2=true;
    for(int l=0;l<legLanes.Count&&ok2;l++){PathUnit.Position last;ok2=b.Lay(pick[l]<0?legLanes[l]:legAlts[l][pick[l]],legFirst[l],legTargets[l],out last);ends.Add(b.Course.Points-1);}
    if(!ok2||b.Course.Points<8)continue;RaceCourse k=b.Course;k.Terrain=Course.Terrain;k.Wear=Course.Wear;k.Gates=stops;k.LeftHand=Course.LeftHand;k.Finish(loop,loop?laps:1);if(!k.Ready)continue;k.SetCheckpoints(seq,TrackRules.CheckpointReach*1.5f);
    RaceBranches.Map(k,Course,ends,legEnds);ways.Add(k);}
   if(ways.Count==0)return;Course.Branches=ways.ToArray();RaceBranches.Built+=ways.Count;
   string legsWith="";for(int i=0;i<counts.Length;i++)if(counts[i]>0)legsWith+=(legsWith.Length>0?", ":"")+"leg "+(i+1)+" ("+(counts[i]+1)+" ways)";
   Debug.Log("[StreetRacing] Course \""+Course.Name+"\": "+ways.Count+" other ways round - "+legsWith+"; lengths "+Course.LapLength.ToString("0")+" m and "+string.Join(", ",ways.ConvertAll(w=>w.LapLength.ToString("0")+" m").ToArray()));}

  // The lane the grid's road runs in the race direction near p (the travel direction comes back for the grid).
  internal static bool StartLane(Vector3 p,Vector3 along,out PathUnit.Position pos,out Vector3 travel){
   PathUnit.Position a,b;float da,db;pos=default(PathUnit.Position);travel=Vector3.zero;
   if(!PathManager.FindPathPosition(p,ItemClass.Service.Road,NetInfo.LaneType.Vehicle,VehicleInfo.VehicleType.Car,VehicleInfo.VehicleCategory.PassengerCar,false,false,48f,false,false,out a,out b,out da,out db))return false;
   Vector3 ta=Travel(a),tb=b.m_segment!=0?Travel(b):Vector3.zero;
   if(b.m_segment!=0&&Vector3.Dot(tb,along)>Vector3.Dot(ta,along)){pos=b;travel=tb;}else{pos=a;travel=ta;}
   return travel!=Vector3.zero;}
  // A police unit's way into a pursuit (v11): the shortest roads from where it is (its lane) onto the target's course at
  // point `join` (the lane there running the way the course goes: goal), then the target's course itself from there,
  // `tail` metres of it - one strip, so the engine drives the unit to the target's road and on along it after the
  // target. firstK/firstAt: the first point of the target's course on the strip, and its index on the strip.
  // v15 a city car's stretch of road on the engine (TrafficEngine): its lane from where it is to the junction ahead
  internal static RaceCourse Traffic(Vector3 from,PathUnit.Position lane,Vector3 end){CourseBuilder b=new CourseBuilder(from,lane,new List<Vector3>{end},false,1,new List<Vector3>(),"traffic");b.Quiet=true;RaceCourse c=b.Course;c.KeepLane=true;PathUnit.Position last;
   if(!b.Lay(new List<PathUnit.Position>{lane},true,end,out last)||c.Points<6)return null;
   c.Terrain=(x,z)=>TerrainManager.instance.SampleDetailHeightSmooth(new Vector3(x,0f,z));c.Wear=SegWear;c.LeftHand=SimulationManager.instance.m_metaData!=null&&SimulationManager.instance.m_metaData.m_invertTraffic==SimulationMetaData.MetaBool.True;c.Name="traffic";c.NoMemory=true;c.Finish(false,1);return c.Ready?c:null;}
  internal static RaceCourse Pursuit(Vector3 from,PathUnit.Position lane,PathUnit.Position goal,RaceCourse k,int join,float tail,out int firstK,out int firstAt){firstK=firstAt=-1;
   CourseBuilder b=new CourseBuilder(from,lane,new List<Vector3>{k.C[join]},false,1,new List<Vector3>(),"pursuit");b.Quiet=true;RaceCourse c=b.Course;
   List<PathUnit.Position> lanes;float length;int roads;PathUnit.Position last;
   if(!RoutePlanner.Plan(lane,goal,k.C[join],out lanes,out length,out roads)||!b.Lay(lanes,true,k.C[join],out last))return null;
   float end=StripEnd(k,join,tail);for(int i=join;i<k.Count&&k.S[i]<=end;i++){int before=c.Points;ushort sg=k.Seg!=null?k.Seg[i]:(ushort)0;c.Add(k.C[i]+k.R[i]*k.O[i],k.C[i],k.Pave[i],k.Hi[i]+RaceCourse.CarHalf,k.Tunnel[i],k.Raised[i],false,sg,k.Deck!=null&&k.Deck[i],k.Dirt!=null&&k.Dirt[i],k.Side!=null?k.Side[i]:RaceCourse.SideUnknown,k.SegDir!=null?k.SegDir[i]:(sbyte)0);if(firstK<0&&c.Points>before){firstK=i;firstAt=c.Points-1;}
    float[] pa;if(sg!=0&&k.Paint!=null&&c.Paint!=null&&!c.Paint.ContainsKey(sg)&&k.Paint.TryGetValue(sg,out pa)){c.Paint[sg]=pa;float[] ra;c.Rails[sg]=k.Rails!=null&&k.Rails.TryGetValue(sg,out ra)?ra:new float[0];}}
   if(firstK<0||c.Points<8)return null;
   c.Terrain=(x,z)=>TerrainManager.instance.SampleDetailHeightSmooth(new Vector3(x,0f,z));c.Wear=SegWear;c.LeftHand=k.LeftHand;c.Name="pursuit";c.NoMemory=true;c.Finish(false,1);return c.Ready?c:null;}
  // v13 turning back: a unit's way across to the racer's side of the road - a U from where it is (going on the way it
  // faces, braking, swinging round across the median) onto the racer's course at `join`, then `tail` metres of that course
  // (as Pursuit). The caller sets Terrain and Wear (the game's).
  internal static RaceCourse CrossOver(Vector3 from,Vector3 fw,float speed,RaceCourse k,int join,float tail,out int firstK,out int firstAt){firstK=firstAt=-1;
   RaceCourse c=new RaceCourse();Vector3 pj=k.C[join]+k.R[join]*k.O[join],dj=k.D[join];dj.y=0f;fw.y=0f;if(dj.sqrMagnitude<1e-4f||fw.sqrMagnitude<1e-4f)return null;dj.Normalize();fw.Normalize();
   float sep=Flat(pj-from),l1=Mathf.Clamp(speed*1.3f,10f,40f),l2=Mathf.Clamp(Math.Max(sep*.9f,Mathf.Clamp(speed*1.3f,10f,40f)*.6f),8f,30f); /* (room to brake before it swings round; the handles balanced: a round U, not a hairpin) */Vector3 p1=from+fw*l1,p2=pj-dj*l2;int n=Math.Max(8,Mathf.CeilToInt((l1+sep+l2)*1.3f/RaceCourse.Spacing));
   for(int i=0;i<n;i++){float t=i/(float)n,u=1f-t;Vector3 q=from*(u*u*u)+p1*(3f*u*u*t)+p2*(3f*u*t*t)+pj*(t*t*t);q.y=Mathf.Lerp(from.y,pj.y,t);c.Add(q,q,6f,6f,false,false);} /* (the carriageway, the median and the far side: room to swing round) */
   float end=StripEnd(k,join,tail);for(int i=join;i<k.Count&&k.S[i]<=end;i++){int before=c.Points;c.Add(k.C[i]+k.R[i]*k.O[i],k.C[i],k.Pave[i],k.Hi[i]+RaceCourse.CarHalf,k.Tunnel[i],k.Raised[i],false,k.Seg!=null?k.Seg[i]:(ushort)0,k.Deck!=null&&k.Deck[i],k.Dirt!=null&&k.Dirt[i],k.Side!=null?k.Side[i]:RaceCourse.SideUnknown,k.SegDir!=null?k.SegDir[i]:(sbyte)0);if(firstK<0&&c.Points>before){firstK=i;firstAt=c.Points-1;}}
   if(firstK<0||c.Points<8)return null;c.LeftHand=k.LeftHand;c.Paint=k.Paint;c.Rails=k.Rails;c.Name="pursuit (turning back)";c.NoMemory=true;c.Finish(false,1);return c.Ready?c:null;}
  // How far along the target's course a unit's way in copies it: `tail` metres on from where it joins, but on a course
  // with an end not past its finish line - past it is only the run-off, laid straight on with no road under it, and the
  // strip's own run-off on top of that took a unit straight on at the junction there.
  internal static float StripEnd(RaceCourse k,int join,float tail){float end=k.S[join]+tail;return k.Closed?end:Math.Min(end,k.FinishAt+.01f);}
  // Which way traffic runs in this lane at its offset (zero for lanes both ways).
  static Vector3 Travel(PathUnit.Position p){ref NetSegment seg=ref NetManager.instance.m_segments.m_buffer[p.m_segment];NetInfo info=seg.Info;if(info==null||p.m_lane>=info.m_lanes.Length)return Vector3.zero;
   uint lane=PathManager.GetLaneID(p);if(lane==0)return Vector3.zero;NetInfo.Direction d=info.m_lanes[p.m_lane].m_finalDirection;if((seg.m_flags&NetSegment.Flags.Invert)!=0)d=NetInfo.InvertDirection(d);
   Vector3 t=NetManager.instance.m_lanes.m_buffer[lane].m_bezier.Tangent(p.m_offset/255f);t.y=0;if(t.sqrMagnitude<1e-4f)return Vector3.zero;t.Normalize();
   NetInfo.Direction both=d&NetInfo.Direction.Both;return both==NetInfo.Direction.Forward?t:both==NetInfo.Direction.Backward?-t:Vector3.zero;}

  // One leg's path onto the strip: every lane from where the car comes in to where it leaves (towards the next road),
  // curved corridors through the junctions between them.
  bool Append(uint path,bool first,Vector3 target,out PathUnit.Position last,out List<PathUnit.Position> got){
   PathManager pm=PathManager.instance;NetManager nm=NetManager.instance;TerrainManager tm=TerrainManager.instance;last=default(PathUnit.Position);
   List<PathUnit.Position> list=new List<PathUnit.Position>();uint u=path;int guard=0;
   while(u!=0&&guard++<512){PathUnit pu=pm.m_pathUnits.m_buffer[u];for(int i=0;i<pu.m_positionCount;i++){PathUnit.Position pos=pu.GetPosition(i);if(pos.m_segment!=0&&PathManager.GetLaneID(pos)!=0)list.Add(pos);}u=pu.m_nextPathUnit;}
   got=list;return Lay(list,first,target,out last);}
  // One leg (a lane per road) onto the strip.
  bool Lay(List<PathUnit.Position> list,bool first,Vector3 target,out PathUnit.Position last){
   NetManager nm=NetManager.instance;TerrainManager tm=TerrainManager.instance;last=default(PathUnit.Position);
   if(list.Count==0)return false;last=list[list.Count-1];
   for(int i=0;i<list.Count;i++){PathUnit.Position pos=list[i];ref NetSegment seg=ref nm.m_segments.m_buffer[pos.m_segment];if(seg.Info==null)continue;uint lane=PathManager.GetLaneID(pos);int lf,lb;bool two=RoutePlanner.Ways(pos.m_segment,out lf,out lb)==3;
    Bezier3 b=nm.m_lanes.m_buffer[lane].m_bezier;float len=Math.Max(1f,nm.m_lanes.m_buffer[lane].m_length);
    // entry: where this lane is joined from the last road (on the first lane: where the course has got to, or behind
    // the grid); exit: towards the next road (on the last lane: nearest the checkpoint)
    float t0=i==0?Closest(b,Course.Points>0?Course.LastLane:p0):End(Shared(list[i-1].m_segment,pos.m_segment),b,Course.LastLane);
    float t1=i==list.Count-1?Closest(b,target):End(Shared(pos.m_segment,list[i+1].m_segment),b,b.Position(1f-t0));
    if(i==0&&!first&&list.Count>1&&Math.Abs(t1-t0)<.02f)continue;
    Vector3 entry=b.Position(t0),entryC,dd;seg.GetClosestPositionAndDirection(entry,out entryC,out dd);entryC.y=entry.y;
    float pave=Math.Max(2f,seg.Info.m_halfWidth-seg.Info.m_pavementWidth);bool tunnel=seg.Info.m_netAI is RoadTunnelAI,bridge=seg.Info.m_netAI is RoadBridgeAI,gravel=(seg.Info.m_setVehicleFlags&Vehicle.Flags.OnGravel)!=0;
    // the junction from the last road: a curved corridor round the shared node, as wide as the roads either side
    if(Course.Points>0){Vector3 prevL=Course.LastLane,prevC=Course.LastPoint;float gap=Flat(entry-prevL);
     if(gap>RaceCourse.Spacing*1.5f){Vector3 ctrl=(prevC+entryC)*.5f;ushort node=i>0?Shared(list[i-1].m_segment,pos.m_segment):(ushort)0;if(node!=0)ctrl=nm.m_nodes.m_buffer[node].m_position;
      int n=Mathf.CeilToInt(gap/RaceCourse.Spacing);Vector3 laneCtrl=ctrl+((prevL-prevC)+(entry-entryC))*.5f;bool up=bridge||entryC.y-tm.SampleRawHeightSmooth(entryC)>2f,deckJ=bridge||lastDeck;
      for(int k=1;k<n;k++){float t=k/(float)n;Vector3 cc=Quad(prevC,ctrl,entryC,t),ll=Quad(prevL,laneCtrl,entry,t);cc.y=ll.y=Mathf.Lerp(prevL.y,entry.y,t);float jh=Mathf.Lerp(lastPave,pave,t);
       Course.Add(ll,cc,jh,jh,tunnel,up||cc.y-tm.SampleRawHeightSmooth(cc)>2f,two,0,deckJ,gravel&&lastDirt);}}}
    int steps=Math.Max(1,(int)(len*Math.Abs(t1-t0)/RaceCourse.Spacing));Lines(pos.m_segment);
    for(int k=0;k<=steps;k++){float t=Mathf.Lerp(t0,t1,k/(float)steps);Vector3 p=b.Position(t),c,d;seg.GetClosestPositionAndDirection(p,out c,out d);c.y=p.y;
     bool raised=bridge||c.y-tm.SampleRawHeightSmooth(c)>2f;bool verge=!tunnel&&!raised&&seg.Info.m_pavementWidth<1f;float half=pave+(verge?RaceCourse.Verge:0f);
     byte side=tunnel||raised?RaceCourse.SideUnknown:verge?RaceCourse.SideVerge:RaceCourse.SideWalk;Vector3 tan=b.Tangent(t)*(t1>=t0?1f:-1f);tan.y=0f;d.y=0f;sbyte sdir=(sbyte)(Vector3.Dot(tan,d)>=0f?1:-1);
     Course.Add(p,c,pave,half,tunnel,raised,two,pos.m_segment,bridge,gravel,side,sdir);}
    lastPave=pave;lastDeck=bridge;lastDirt=gravel;}
   return true;}
  float lastPave=4f;bool lastDeck,lastDirt;
  // v13: a segment's paint lines (between its car lanes and at their outer edges) and tram rails (each tram lane's two,
  // 0.72 m either side of it), in metres to the right of the segment's own direction at its middle
  void Lines(ushort segment){if(Course.Paint==null){Course.Paint=new Dictionary<ushort,float[]>();Course.Rails=new Dictionary<ushort,float[]>();}if(Course.Paint.ContainsKey(segment))return;
   NetManager nm=NetManager.instance;ref NetSegment seg=ref nm.m_segments.m_buffer[segment];NetInfo info=seg.Info;List<float> cars=new List<float>(),widths=new List<float>(),rails=new List<float>();
   if(info!=null&&info.m_lanes!=null){uint lane=seg.m_lanes;for(int i=0;i<info.m_lanes.Length&&lane!=0;i++){NetInfo.Lane l=info.m_lanes[i];Vector3 mid=nm.m_lanes.m_buffer[lane].m_bezier.Position(.5f),cp,cd;seg.GetClosestPositionAndDirection(mid,out cp,out cd);cd.y=0f;
     if(cd.sqrMagnitude>1e-4f){cd.Normalize();Vector3 right=new Vector3(cd.z,0f,-cd.x),dm=mid-cp;dm.y=0f;float off=Vector3.Dot(dm,right);
      if((l.m_laneType&NetInfo.LaneType.Vehicle)!=0&&(l.m_vehicleType&VehicleInfo.VehicleType.Car)!=0){cars.Add(off);widths.Add(Math.Max(2f,l.m_width));}
      if((l.m_vehicleType&VehicleInfo.VehicleType.Tram)!=0){rails.Add(off-.72f);rails.Add(off+.72f);}}
     lane=nm.m_lanes.m_buffer[lane].m_nextLane;}}
   List<float> paint=new List<float>();if(cars.Count>0){int[] order=new int[cars.Count];for(int i=0;i<order.Length;i++)order[i]=i;Array.Sort(order,(a,b)=>cars[a].CompareTo(cars[b]));
    paint.Add(cars[order[0]]-widths[order[0]]*.5f);for(int i=1;i<order.Length;i++)paint.Add((cars[order[i-1]]+cars[order[i]])*.5f);paint.Add(cars[order[order.Length-1]]+widths[order[order.Length-1]]*.5f);}
   Course.Paint[segment]=paint.ToArray();Course.Rails[segment]=rails.ToArray();}
  internal static float SegWear(ushort seg){ref NetSegment s=ref NetManager.instance.m_segments.m_buffer[seg];return (s.m_flags&NetSegment.Flags.Created)==0?0f:1f-s.m_condition/255f;}
  // The lane end (bezier t 0 or 1) at the node shared with the neighbouring road (the end nearest that node); without
  // one, the end nearest `near`.
  static float End(ushort node,Bezier3 b,Vector3 near){if(node!=0)near=NetManager.instance.m_nodes.m_buffer[node].m_position;return Flat(near-b.a)<=Flat(near-b.d)?0f:1f;}
  // Where along a lane (bezier t) it passes closest to p.
  static float Closest(Bezier3 b,Vector3 p){float best=0f,bd=float.MaxValue;for(int k=0;k<=32;k++){float t=k/32f;float d=Flat(b.Position(t)-p);if(d<bd){bd=d;best=t;}}
   float lo=Math.Max(0f,best-1f/32f),hi=Math.Min(1f,best+1f/32f);for(int k=0;k<=16;k++){float t=Mathf.Lerp(lo,hi,k/16f);float d=Flat(b.Position(t)-p);if(d<bd){bd=d;best=t;}}return best;}
  static ushort Shared(ushort a,ushort b){if(a==0||b==0||a==b)return 0;NetSegment[] s=NetManager.instance.m_segments.m_buffer;ushort a1=s[a].m_startNode,a2=s[a].m_endNode,b1=s[b].m_startNode,b2=s[b].m_endNode;return a1==b1||a1==b2?a1:a2==b1||a2==b2?a2:(ushort)0;}
  static Vector3 Quad(Vector3 a,Vector3 b,Vector3 c,float t){float u=1f-t;return a*(u*u)+b*(2f*u*t)+c*(t*t);}
  static float Flat(Vector3 v){v.y=0;return v.magnitude;}
 }
}
