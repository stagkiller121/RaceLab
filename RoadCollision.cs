using System;
using System.Collections.Generic;
using UnityEngine;
namespace CitiesStreetRacing {
 // Road collision (v15, 2026-11-02; user: "give the roads a more accurate collision"). Until v14 a racer met one invisible
 // wall the same distance from the middle of the road on both sides, just past the kerb. Now, as a course is finished
 // (RaceCourse.Finish -> Narrow), the buildings along it are gathered from the city (BuildingManager: their mesh's
 // footprint, BuildingInfoGen bounds turned with the building), and each side of the road gets its own wall: at the first
 // building face out from the kerb, or - open land at road height, off bridges and tunnels - 4 m out past the old wall
 // (verges, grass, plazas to slide onto). The car itself hits the buildings (Hit, from RaceDriver.Walls): its whole
 // outline against their boxes, a contact impulse with friction like the walls'. Race Day venues keep their own track.
 // v15 nav (2026-11-02; user: "get rid of the physics for the objects on the road"): lamp posts, signs, bollards, trees
 // and parked cars are no longer solid - not gathered, no planning room round them, nothing to hit (racers stalled on
 // them: "they may move forward for a moment, but then immediately are confused and start sitting around"). Only
 // buildings stand in the way; anything else handed in (the bench's Extra) is ignored.
 // v15 elevated roads (2026-11-04; user: "the racers not being able to go up the elevated highway, they all stop at a
 // certain point like there's something blocking their way"): the pillars under an elevated road are buildings too
 // (NetNode.m_building, one per node, standing on the road's middle under the deck) and a building was solid at any
 // height - the first pillar up the ramp was a wall across it. Now the road's own pillars aren't gathered, and every
 // building is solid only where it stands at the car's height (Y0..Y1 against the road surface, then the car): an
 // elevated road over or beside low buildings, a tunnel under them, are clear.
 public struct RoadThing {public Vector2 P,Ax,Half;public float R,Mass,Break,Y0,Y1;public byte Kind;public bool Box,Broken; // (Y0..Y1: how high it stands - none given when equal)
  public bool AtHeight(float y0,float y1){return Y1<=Y0||Y1>y0&&Y0<y1;}}
 public sealed partial class RaceCourse {public RoadThing[] Things;public int[][] ThingsAt;public float[] WallL,WallR;public int Broken;
  // the wall on this side (lat > 0: right) at k
  public float WallSideAt(int k,float frac,float lat){float[] a=lat>=0f?WallR:WallL;if(a==null)return WallAt(k,frac);return Mathf.Lerp(a[k],a[Math.Min(Count-1,k+1)],frac);}}
 public static class RoadCollision {
  public const byte Post=0,Tree=1,Building=2,Parked=3,Small=4,Shelter=5;
  public static volatile bool On=true;public static int Hits,Snapped,Courses,LastThings;public static string LastBuild="";
  public static readonly List<RoadThing> Extra=new List<RoadThing>(); // the bench's own (none in the game)
  public static RoadThing MakePost(Vector3 p,float r,float brk,byte kind){return new RoadThing{P=new Vector2(p.x,p.z),R=r,Break=brk,Kind=kind};}
  public static RoadThing MakeBox(Vector3 p,float yawDeg,Vector2 half,float mass,float brk,byte kind){float a=yawDeg*Mathf.Deg2Rad;return new RoadThing{P=new Vector2(p.x,p.z),Ax=new Vector2(Mathf.Cos(a),-Mathf.Sin(a)),Half=half,Box=true,Mass=mass,Break=brk,Kind=kind};}

  // ---- as the course is finished (simulation thread / the bench) ----
  internal static void Narrow(RaceCourse k,Vector3[] c,Vector3[] r,int n,bool closed,float[] lo,float[] hi,float[] llo,float[] lhi,float[] wl,float[] wr,float[] pave,float[] wall,bool[] tun,bool[] raised,bool[] deck){
   if(!On)return;List<RoadThing> found=new List<RoadThing>(Extra);
   if(!k.Venue)try{Gather(c,n,wall,found);}catch(Exception ex){Debug.LogWarning("[RaceLab] road collision: gathering "+ex.Message);}
   // the course's points on a 16 m grid, for the nearest point to each thing
   Dictionary<long,List<int>> cells=new Dictionary<long,List<int>>();for(int i=0;i<n;i++){long key=Key(c[i].x,c[i].z,16f);List<int> l;if(!cells.TryGetValue(key,out l))cells[key]=l=new List<int>();l.Add(i);}
   List<int>[] at=new List<int>[n];List<RoadThing> kept=new List<RoadThing>();
   foreach(RoadThing t in found){if(t.Kind!=Building||!t.Box)continue;int best=-1;float bd=24f*24f;int cx=Mathf.FloorToInt(t.P.x/16f),cz=Mathf.FloorToInt(t.P.y/16f);
    for(int dz=-1;dz<=1;dz++)for(int dx=-1;dx<=1;dx++){List<int> l;if(!cells.TryGetValue(((long)(cx+dx)<<32)^(uint)(cz+dz),out l))continue;foreach(int i in l){float ex=c[i].x-t.P.x,ez=c[i].z-t.P.y,d2=ex*ex+ez*ez;if(d2<bd){bd=d2;best=i;}}}
    float size=Math.Max(t.Half.x,t.Half.y);
    if(best<0){if(size<12f)continue;best=NearestFar(c,n,t.P);if(best<0)continue;} // a big building can stand further than 24 m from its nearest point
    Vector2 rr=new Vector2(r[best].x,r[best].z),cc=new Vector2(c[best].x,c[best].z);float lat=Vector2.Dot(t.P-cc,rr);
    if(Math.Abs(lat)-size>wall[best]+6f)continue;
    if(!t.AtHeight(c[best].y+RoadLow-3f,c[best].y+RoadHigh+3f))continue; // (well above or below the road here: a deck over it, a tunnel under it)
    int idx=kept.Count;kept.Add(t);
    int span=Mathf.CeilToInt((size+6f)/RaceCourse.Spacing);for(int q=-span;q<=span;q++){int j=closed?((best+q)%n+n)%n:best+q;if(j<0||j>=n)continue;if(at[j]==null)at[j]=new List<int>();at[j].Add(idx);}}
   // each side's wall: the first building face out from the kerb, or open land a few metres out
   for(int i=0;i<n;i++)for(int side=-1;side<=1;side+=2){float best=float.MaxValue;Vector2 o2=new Vector2(c[i].x,c[i].z),dir=new Vector2(r[i].x,r[i].z)*side;
    if(at[i]!=null)foreach(int ti in at[i]){if(!kept[ti].AtHeight(c[i].y+RoadLow,c[i].y+RoadHigh))continue;float h=RayBox(o2,dir,kept[ti]);if(h>pave[i]+.3f&&h<best)best=h;}
    float w=wall[i];
    if(best<float.MaxValue)w=Math.Max(pave[i]+.3f,Math.Min(wall[i]+4f,best-.1f));
    else if(!tun[i]&&!raised[i]&&!deck[i]&&k.Terrain!=null){Vector3 probe=c[i]+r[i]*side*(wall[i]+3f);float land=k.Terrain(probe.x,probe.z);if(Math.Abs(land-c[i].y)<1.2f)w=wall[i]+4f;}
    if(side>0)wr[i]=w;else wl[i]=w;}
   k.Things=kept.ToArray();k.ThingsAt=new int[n][];for(int i=0;i<n;i++)k.ThingsAt[i]=at[i]!=null?at[i].ToArray():null;
   Courses++;LastThings=kept.Count;LastBuild=(k.Name.Length>0?"\""+k.Name+"\": ":"")+kept.Count+" buildings (posts, trees and parked cars not solid; "+Pillars+" road pillars left out)";
   if(!k.Venue&&kept.Count>0&&Extra.Count==0)Debug.Log("[RaceLab] road collision "+LastBuild);}
  // what a car on the road meets: from just over the road surface to a car's height over it (m)
  public const float RoadLow=.3f,RoadHigh=2.2f;public static int Pillars;
  static long Key(float x,float z,float cell){return ((long)Mathf.FloorToInt(x/cell)<<32)^(uint)Mathf.FloorToInt(z/cell);}
  static int NearestFar(Vector3[] c,int n,Vector2 p){int best=-1;float bd=60f*60f;for(int i=0;i<n;i+=2){float ex=c[i].x-p.x,ez=c[i].z-p.y,d2=ex*ex+ez*ez;if(d2<bd){bd=d2;best=i;}}return best;}
  // a ray from o along dir: where it enters the box (no hit: MaxValue)
  static float RayBox(Vector2 o,Vector2 dir,RoadThing t){Vector2 ay=new Vector2(-t.Ax.y,t.Ax.x),d=o-t.P;float lo=0f,hi=200f;
   for(int a=0;a<2;a++){Vector2 ax=a==0?t.Ax:ay;float h=a==0?t.Half.x:t.Half.y,po=Vector2.Dot(d,ax),pd=Vector2.Dot(dir,ax);
    if(Math.Abs(pd)<1e-5f){if(Math.Abs(po)>h)return float.MaxValue;continue;}float t1=(-h-po)/pd,t2=(h-po)/pd;if(t1>t2){float s=t1;t1=t2;t2=s;}lo=Math.Max(lo,t1);hi=Math.Min(hi,t2);if(lo>hi)return float.MaxValue;}
   return lo;}

  // ---- what stands along the course (the game's managers) ----
  static void Gather(Vector3[] c,int n,float[] wall,List<RoadThing> found){
   if(!ColossalFramework.Singleton<BuildingManager>.exists)return;
   HashSet<int> b64=new HashSet<int>();for(int i=0;i<n;i+=2)Cells(c[i],wall[i]+48f,64f,270,b64);
   // the roads' own buildings - the pillars under elevated roads and bridges (NetNode.m_building)
   HashSet<ushort> pillars=new HashSet<ushort>();{NetNode[] nodes=NetManager.instance.m_nodes.m_buffer;for(int i=1;i<nodes.Length;i++)if(nodes[i].m_building!=0&&(nodes[i].m_flags&NetNode.Flags.Created)!=0)pillars.Add(nodes[i].m_building);}int skipped=0;
   BuildingManager bm=BuildingManager.instance;foreach(int cell in b64){ushort id=bm.m_buildingGrid[cell];int guard=0;while(id!=0&&guard++<49152){ref global::Building b=ref bm.m_buildings.m_buffer[id];ushort here=id;id=b.m_nextGridBuilding;if(pillars.Contains(here)){skipped++;continue;}
     if((b.m_flags&(global::Building.Flags.Created|global::Building.Flags.Deleted|global::Building.Flags.Collapsed|global::Building.Flags.Hidden))!=global::Building.Flags.Created||b.Info==null||b.Info.m_generatedInfo==null)continue;
     BuildingInfoGen g=b.Info.m_generatedInfo;if(g.m_max.y<1.5f||g.m_max.x-g.m_min.x<1f)continue; // flat things (car parks, plazas, decals)
     Quaternion q=Quaternion.AngleAxis(b.m_angle*Mathf.Rad2Deg,Vector3.down);Vector3 mid=b.m_position+q*new Vector3((g.m_min.x+g.m_max.x)*.5f,0f,(g.m_min.z+g.m_max.z)*.5f),ax=q*Vector3.right;
     found.Add(new RoadThing{P=new Vector2(mid.x,mid.z),Ax=new Vector2(ax.x,ax.z).normalized,Half=new Vector2(Math.Max(.5f,(g.m_max.x-g.m_min.x)*.5f-.2f),Math.Max(.5f,(g.m_max.z-g.m_min.z)*.5f-.2f)),Box=true,Mass=1e7f,Kind=Building,Y0=b.m_position.y+Math.Min(0f,g.m_min.y),Y1=b.m_position.y+g.m_max.y});}}Pillars=skipped;}
  static void Cells(Vector3 p,float reach,float size,int res,HashSet<int> set){int x0=Mathf.Clamp((int)((p.x-reach)/size+res*.5f),0,res-1),x1=Mathf.Clamp((int)((p.x+reach)/size+res*.5f),0,res-1),z0=Mathf.Clamp((int)((p.z-reach)/size+res*.5f),0,res-1),z1=Mathf.Clamp((int)((p.z+reach)/size+res*.5f),0,res-1);
   for(int z=z0;z<=z1;z++)for(int x=x0;x<=x1;x++)set.Add(z*res+x);}

  // ---- every sub-step (RaceDriver.Walls): the car against what stands near it ----
  [ThreadStatic] internal static Vector3 LastAt,LastIn; // the hardest hit of the last call: where on the car, the way in
  internal static float Hit(CarSetup c,CarState st,RaceCourse k){if(!On||k.Things==null||k.ThingsAt==null||k.Things.Length==0)return 0f;
   int lap=k.LapPoints>0?k.LapPoints:k.Count,i=k.Closed?st.Hint%lap:Math.Min(st.Hint,lap-1);if(i<0||i>=k.ThingsAt.Length)return 0f;int[] near=k.ThingsAt[i];if(near==null)return 0f;
   float worst=0f;Vector3 fw=st.Fw,rt=st.Rt;Vector2 cp=new Vector2(st.Pos.x,st.Pos.z),cf=new Vector2(fw.x,fw.z),cr=new Vector2(rt.x,rt.z);float hl=c.HalfLength,hw=c.HalfWidth;
   foreach(int ti in near){RoadThing t=k.Things[ti];if(t.Broken)continue;Vector2 n2;float depth;Vector2 at2;
    if(!t.Box){// a post against the car's outline: the closest point of the car's rectangle to it
     Vector2 d=t.P-cp;float lx=Vector2.Dot(d,cr),lz=Vector2.Dot(d,cf),qx=Mathf.Clamp(lx,-hw,hw),qz=Mathf.Clamp(lz,-hl,hl);Vector2 q=cp+cr*qx+cf*qz,sep=q-t.P;float dist=sep.magnitude;
     if(dist>=t.R)continue;if(dist>1e-4f){n2=sep/dist;depth=t.R-dist;}else{bool sideHit=hw-Math.Abs(lx)<hl-Math.Abs(lz);n2=sideHit?cr*-Math.Sign(lx):cf*-Math.Sign(lz);depth=t.R+(sideHit?hw-Math.Abs(lx):hl-Math.Abs(lz));}at2=q;}
    else if(!BoxContact(t,cp,cf,cr,hl,hw,out n2,out depth,out at2))continue;
    if(!t.AtHeight(st.Y+RoadLow,st.Y+RoadHigh))continue; /* (st.Y: the car's height - Pos stays flat) */ // (v15 elevated roads: over it or under it - not in the way)
    Vector3 n=new Vector3(n2.x,0f,n2.y),off=new Vector3(at2.x-cp.x,0f,at2.y-cp.y);st.Pos+=n*depth;
    st.ThingTouch=.6f;st.ThingSide=Vector3.Dot(off,rt)>=0f?1:-1;st.ThingAlong=Mathf.Clamp(Vector3.Dot(off,fw)/Math.Max(.5f,hl),-1f,1f); /* (v15 nav: for the driver backing off it) */
    Vector3 vc=st.Velocity+new Vector3(off.z,0f,-off.x)*st.R;float vn=Vector3.Dot(vc,n);if(vn>=0f)continue;
    float rn=RaceDriver.CrossY(off,n),kk=1f/c.Mass+rn*rn/c.Iz+(t.Mass>0f&&t.Mass<1e6f?1f/t.Mass:0f),jn=-(1f+.15f)*vn/kk;
    Vector3 imp=n*jn,tan=vc-n*vn;float vt=tan.magnitude;if(vt>.01f){tan/=vt;float rt2=RaceDriver.CrossY(off,tan),kt=1f/c.Mass+rt2*rt2/c.Iz,jt=Math.Min(.4f*jn,vt/kt);imp-=tan*jt;}
    RaceDriver.Push(c,st,off,imp);if(-vn>worst){worst=-vn;LastAt=off;LastIn=n;}Hits++;}
   if(worst>0f)st.Knock=Math.Max(st.Knock,worst);
   return worst;}
  static float CourseY(RaceCourse k,int h){return k.C[Mathf.Clamp(h,0,k.Count-1)].y;}
  // the car's corners in the box, and the box's corners in the car: the deepest
  static bool BoxContact(RoadThing t,Vector2 cp,Vector2 cf,Vector2 cr,float hl,float hw,out Vector2 n,out float depth,out Vector2 at){n=Vector2.zero;depth=0f;at=cp;bool hit=false;Vector2 ay=new Vector2(-t.Ax.y,t.Ax.x);
   for(int q=0;q<4;q++){Vector2 corner=cp+cf*((q<2?1f:-1f)*hl)+cr*(((q&1)==0?-1f:1f)*hw),d=corner-t.P;float px=Vector2.Dot(d,t.Ax),pz=Vector2.Dot(d,ay),ox=t.Half.x-Math.Abs(px),oz=t.Half.y-Math.Abs(pz);if(ox<=0f||oz<=0f)continue;
    float dep=Math.Min(ox,oz);if(dep>depth){depth=dep;n=ox<oz?t.Ax*Math.Sign(px):ay*Math.Sign(pz);at=corner;hit=true;}}
   for(int q=0;q<4;q++){Vector2 corner=t.P+t.Ax*((q<2?1f:-1f)*t.Half.x)+ay*(((q&1)==0?-1f:1f)*t.Half.y),d=corner-cp;float px=Vector2.Dot(d,cr),pz=Vector2.Dot(d,cf),ox=hw-Math.Abs(px),oz=hl-Math.Abs(pz);if(ox<=0f||oz<=0f)continue;
    float dep=Math.Min(ox,oz);if(dep>depth){depth=dep;n=-(ox<oz?cr*Math.Sign(px):cf*Math.Sign(pz));at=corner;hit=true;}}
   return hit;}
 }
}
