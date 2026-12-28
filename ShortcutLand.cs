using System;
using System.Collections.Generic;
using ColossalFramework.Math;
using UnityEngine;
namespace CitiesStreetRacing {
 // What the city has standing on the land between the roads, for the search for shortcuts (Shortcuts.cs). Only reads, so
 // either thread may have one of its own: the race maker's on the simulation thread, racer mode's on Unity's.
 // The city is gathered in squares of 64 m, each once, the first time a way across it is looked at.
 // cars: parked cars too. They come and go, so the search leaves them out and the last look before a car turns off takes them in.
 public sealed class ShortcutLand:ICutLand {
  public const float Wide=2.1f,Level=.7f,Under=5.5f; // half a square of the search (3 m) from corner to corner; how far a road's height may be from the land's; how high a deck must be to drive under it
  struct Box {public float X,Z,A,Hx,Hz;}struct Post {public float X,Z,R;}struct Piece {public float X,Z,DX,DZ,L2,Y,DY,Half;public bool Stop;}
  sealed class Tile {public float W=Wide;public readonly List<Solid> H=new List<Solid>();public readonly List<Box> B=new List<Box>();public readonly List<Post> P=new List<Post>();public readonly List<Piece> N=new List<Piece>();}
  readonly Dictionary<int,Tile> tiles=new Dictionary<int,Tile>();readonly bool cars;public int Tiles{get{return tiles.Count;}}
  readonly bool exact; // v29: no margin round anything, and buildings as they really stand (AlleySearch has its own margins)
  public ShortcutLand(bool cars=false,bool exact=false){this.cars=cars;this.exact=exact;}
  // A building as it stands: how high it is above its own ground, on a net of 16 by 16 (the game's own, from its model). A flat one (a parking lot, a square, a forecourt) can be driven over.
  sealed class Solid {public Vector3 P;public float C,S,X0,X1,Z0,Z1;public float[] Y;}
  const float Low=.5f; // higher than this above the ground: in the way
  static bool Hit(Solid b,float x,float z,float y){float dx=x-b.P.x,dz=z-b.P.z,lx=dx*b.C+dz*b.S,lz=dz*b.C-dx*b.S;if(lx<b.X0-.25f||lx>b.X1+.25f||lz<b.Z0-.25f||lz>b.Z1+.25f)return false;if(b.Y==null)return true;
   float u=Mathf.Clamp((lx-b.X0)/Math.Max(.01f,b.X1-b.X0)*16f,0f,15.99f),v=Mathf.Clamp((lz-b.Z0)/Math.Max(.01f,b.Z1-b.Z0)*16f,0f,15.99f);int i=(int)v*17+(int)u;float top=Math.Max(Math.Max(b.Y[i],b.Y[i+1]),Math.Max(b.Y[i+17],b.Y[i+18]));return b.P.y+top-y>Low;}
  static void Stand(Tile t,BuildingInfoBase i,Vector3 p,float angle,Vector2 mid){if(i==null||i.m_generatedInfo==null)return;BuildingInfoGen g=i.m_generatedInfo;Vector3 a=g.m_min,b=g.m_max;if(b.x-a.x<.2f||b.z-a.z<.2f||b.y<Low)return;float r=34f+Mathf.Sqrt(Math.Max(a.x*a.x,b.x*b.x)+Math.Max(a.z*a.z,b.z*b.z));if(Math.Abs(p.x-mid.x)>r||Math.Abs(p.z-mid.y)>r)return;
   t.H.Add(new Solid{P=p,C=Mathf.Cos(angle),S=Mathf.Sin(angle),X0=a.x,X1=b.x,Z0=a.z,Z1=b.z,Y=g.m_heights!=null&&g.m_heights.Length>=289?g.m_heights:null});}
  // One building: its model, what is attached to it, and what stands in its yard (fences, containers, trees; every one that could be there).
  static void House(Tile t,ref global::Building b,Vector2 mid){BuildingInfo i=b.Info;if(i.m_isFloating)return;float s=Mathf.Sin(b.m_angle),c=Mathf.Cos(b.m_angle),off=global::Building.CalculateLocalMeshOffset(i,b.Length);Vector3 p=b.m_position+new Vector3(s*off,0f,-c*off);Stand(t,i,p,b.m_angle,mid);
   if(i.m_subMeshes!=null)foreach(BuildingInfo.MeshInfo m in i.m_subMeshes)if(m!=null&&m.m_subInfo!=null&&((m.m_flagsRequired|m.m_flagsForbidden)&b.m_flags)==m.m_flagsRequired){Vector3 q=m.m_position;Stand(t,m.m_subInfo,new Vector3(p.x+q.x*c-q.z*s,p.y+q.y,p.z+q.x*s+q.z*c),b.m_angle+m.m_angle*Mathf.Deg2Rad,mid);}
   if(i.m_props!=null)foreach(BuildingInfo.Prop q in i.m_props){if(q==null||q.m_probability<=0||b.Length<q.m_requiredLength||q.m_position.y>1.6f)continue;float r=0f;if(q.m_finalTree!=null)r=Tall(q.m_finalTree)<2.5f?0f:.4f;else if(q.m_finalProp!=null)r=Reach(q.m_finalProp);if(r<=0f)continue;float x=p.x+q.m_position.x*c-q.m_position.z*s,z=p.z+q.m_position.x*s+q.m_position.z*c;if(Math.Abs(x-mid.x)<36f+r&&Math.Abs(z-mid.y)<36f+r)t.P.Add(new Post{X=x,Z=z,R=r+t.W});}}
  static int C64(float v){return Mathf.Clamp((int)(v/64f+135f),0,269);}
  // Is a point (dx, dz from the middle) in a box turned as the game turns a building by m_angle? A building's own x runs along (cos, sin), its z along (-sin, cos).
  public static bool InBox(float dx,float dz,float angle,float hx,float hz){float c=(float)Math.Cos(angle),s=(float)Math.Sin(angle);return Math.Abs(dx*c+dz*s)<hx&&Math.Abs(dz*c-dx*s)<hz;}
  public byte At(float x,float z,out float y){TerrainManager tm=TerrainManager.instance;y=tm.SampleDetailHeightSmooth(new Vector3(x,0f,z));if(Math.Abs(x)>8600f||Math.Abs(z)>8600f||tm.HasWater(new Vector2(x,z)))return 2;
   int key=C64(z)*270+C64(x);Tile t;if(!tiles.TryGetValue(key,out t))tiles[key]=t=Gather(C64(x),C64(z));
   for(int i=0;i<t.B.Count;i++){Box b=t.B[i];float dx=x-b.X,dz=z-b.Z,far=b.Hx+b.Hz;if(Math.Abs(dx)<far&&Math.Abs(dz)<far&&InBox(dx,dz,b.A,b.Hx,b.Hz))return 2;}
   for(int i=0;i<t.P.Count;i++){Post p=t.P[i];float dx=x-p.X,dz=z-p.Z;if(dx*dx+dz*dz<p.R*p.R)return 2;}
   for(int i=0;i<t.H.Count;i++)if(Hit(t.H[i],x,z,y))return 2;
   byte what=0;for(int i=0;i<t.N.Count;i++){Piece n=t.N[i];float s=Mathf.Clamp01(((x-n.X)*n.DX+(z-n.Z)*n.DZ)/n.L2),ex=x-n.X-n.DX*s,ez=z-n.Z-n.DZ*s;if(ex*ex+ez*ez>n.Half*n.Half)continue;float h=n.Y+n.DY*s;if(n.Stop||Math.Abs(h-y)>Level)return 2;what=1;y=h;}
   return what;}
  Tile Gather(int cx,int cz){Tile t=new Tile();if(exact)t.W=.15f;Vector2 mid=new Vector2((cx-135)*64f+32f,(cz-135)*64f+32f);
   for(int z=Math.Max(0,cz-2);z<=Math.Min(269,cz+2);z++)for(int x=Math.Max(0,cx-2);x<=Math.Min(269,cx+2);x++){int g=z*270+x;Buildings(t,g,mid);if(Math.Abs(x-cx)>1||Math.Abs(z-cz)>1)continue;Roads(t,g,mid);Props(t,g,mid);} /* (a big plot reaches a square further than a street) */
   int tx=(cx*2),tz=(cz*2);for(int z=Math.Max(0,tz-1);z<=Math.Min(539,tz+2);z++)for(int x=Math.Max(0,tx-1);x<=Math.Min(539,tx+2);x++){Trees(t,z*540+x);if(cars)Parked(t,z*540+x);}
   return t;}
  static void Put(Tile t,float x,float z,float angle,float hx,float hz,Vector2 mid){hx+=t.W;hz+=t.W;float r=32f+Mathf.Sqrt(hx*hx+hz*hz);if(Math.Abs(x-mid.x)<r&&Math.Abs(z-mid.y)<r)t.B.Add(new Box{X=x,Z=z,A=angle,Hx=hx,Hz=hz});}
  // Buildings by their models' outlines (as the race maker's road collision has them), and the pillars under raised roads.
  static void Buildings(Tile t,int g,Vector2 mid){BuildingManager m=BuildingManager.instance;ushort id=m.m_buildingGrid[g];int guard=0;while(id!=0&&guard++<49152){ref global::Building b=ref m.m_buildings.m_buffer[id];id=b.m_nextGridBuilding;
    if((b.m_flags&(global::Building.Flags.Created|global::Building.Flags.Deleted|global::Building.Flags.Hidden))!=global::Building.Flags.Created||b.Info==null||b.Info.m_generatedInfo==null)continue;if(t.W<1f){House(t,ref b,mid);continue;}
    BuildingInfoGen i=b.Info.m_generatedInfo;float hx=Math.Max(b.Width*4f,Math.Max(-i.m_min.x,i.m_max.x)),hz=Math.Max(b.Length*4f,Math.Max(-i.m_min.z,i.m_max.z)); /* (its plot as well: fences, walls and what stands in its yard) */
    Put(t,b.m_position.x,b.m_position.z,b.m_angle,hx,hz,mid);}}
  // Cars parked there now (32 m squares).
  static void Parked(Tile t,int g){VehicleManager m=VehicleManager.instance;ushort id=m.m_parkedGrid[g];int guard=0;while(id!=0&&guard++<32768){ref VehicleParked p=ref m.m_parkedVehicles.m_buffer[id];id=p.m_nextGridParked;if((p.m_flags&3)!=1||p.Info==null||p.Info.m_generatedInfo==null)continue;Vector3 f=p.m_rotation*Vector3.forward,s=p.Info.m_generatedInfo.m_size;t.B.Add(new Box{X=p.m_position.x,Z=p.m_position.z,A=-Mathf.Atan2(f.x,f.z),Hx=s.x*.5f+t.W,Hz=s.z*.5f+t.W});}}
  // What a network is to a car on the land. Pass: nothing of it is there (lines, pipes, wires, a path in the grass); Road: drive on it; Stop: anything else, other mods' networks too.
  public enum Net:byte {Pass,Road,Stop}
  static readonly Dictionary<NetInfo,Net> nets=new Dictionary<NetInfo,Net>();
  static readonly string[] fences={"barrier","wall","guardrail","guard rail","fence","railing","hedge","bollard","jersey"};
  public static bool Fence(string name){if(string.IsNullOrEmpty(name))return false;string n=name.ToLowerInvariant();foreach(string f in fences)if(n.Contains(f))return true;return false;}
  static Net Of(NetInfo info){Net w;lock(nets)if(nets.TryGetValue(info,out w))return w;NetAI ai=info.m_netAI;w=Kind(ai);
   if(w==Net.Pass&&(ai is PedestrianPathAI||ai is PedestrianWayAI)&&Fence(info.name))w=Net.Stop; /* (many a workshop fence is a path) */
   if(w==Net.Road&&(Fence(info.name)||Rails(info)))w=Net.Stop;lock(nets)nets[info]=w;return w;}
  public static Net Kind(NetAI ai){if(ai is RoadBaseAI)return Net.Road;return ai is PedestrianPathAI||ai is PedestrianWayAI||ai is TransportLineAI||ai is TourLineAI||ai is TransportPathAI||ai is CargoPathAI||ai is ShipPathAI||ai is FishingPathAI||ai is FlightPathAI||ai is PowerLineAI||ai is WaterPipeAI||ai is CableCarPathAI||ai is SupportCableAI?Net.Pass:Net.Stop;}
  // A road with a barrier along it, by the names of its own props.
  static bool Rails(NetInfo info){if(info.m_lanes!=null)foreach(NetInfo.Lane l in info.m_lanes){if(l==null||l.m_laneProps==null||l.m_laneProps.m_props==null)continue;foreach(NetLaneProps.Prop p in l.m_laneProps.m_props){if(p==null)continue;PropInfo i=p.m_finalProp??p.m_prop;if(i!=null&&Fence(i.name))return true;}}return false;}
  // A deck or a tunnel this far above (+) or below (-) the land: is it in the way? A car passes under a high deck (its pillars are buildings) and over a deep tunnel, not a ramp or a tunnel's mouth.
  public static bool Clear(float over){return over>Under||over<-Under;}
  static void Roads(Tile t,int g,Vector2 mid){NetManager m=NetManager.instance;TerrainManager tm=TerrainManager.instance;ushort id=m.m_segmentGrid[g];int guard=0;while(id!=0&&guard++<36864){ushort here=id;ref NetSegment s=ref m.m_segments.m_buffer[id];id=s.m_nextGridSegment;
    if((s.m_flags&(NetSegment.Flags.Created|NetSegment.Flags.Deleted))!=NetSegment.Flags.Created||s.Info==null||s.Info.m_netAI==null)continue;NetInfo info=s.Info;NetAI ai=info.m_netAI;Net what=Of(info);bool under=ai.IsUnderground(),over=ai.IsOverground();
    if(what==Net.Pass||under&&!(ai is RoadBaseAI)&&!(ai is TrainTrackBaseAI)&&!(ai is MetroTrackBaseAI)){if(!under&&!over&&(ai is PedestrianPathAI||ai is PedestrianWayAI))Beside(t,ref s,info,mid);continue;} /* (a path in the grass is no obstacle, its lamps are) */
    if(!under&&!over)Beside(t,ref s,info,mid);bool stop=what==Net.Stop||over||under;Vector3 a=m.m_nodes.m_buffer[s.m_startNode].m_position,b=m.m_nodes.m_buffer[s.m_endNode].m_position,p1,p2;NetSegment.CalculateMiddlePoints(a,s.m_startDirection,b,s.m_endDirection,true,true,out p1,out p2);
    Bezier3 z=new Bezier3(a,p1,p2,b);int n=Mathf.Clamp(Mathf.CeilToInt((b-a).magnitude/12f),1,12);Vector3 q=a;for(int k=1;k<=n;k++){Vector3 r=z.Position(k/(float)n);float dx=r.x-q.x,dz=r.z-q.z,l2=dx*dx+dz*dz;
     if(l2>.01f&&!(stop&&Clear(q.y-tm.SampleDetailHeightSmooth(q))&&Clear(r.y-tm.SampleDetailHeightSmooth(r))))t.N.Add(new Piece{X=q.x,Z=q.z,DX=dx,DZ=dz,L2=l2,Y=q.y,DY=r.y-q.y,Half=info.m_halfWidth+(stop?t.W:.3f),Stop=stop});q=r;}}}
  // Trees and heavy posts beside and between the lanes, where NetLane.RenderInstance draws them.
  static void Beside(Tile t,ref NetSegment s,NetInfo info,Vector2 mid){if(info.m_lanes==null)return;NetManager m=NetManager.instance;uint lane=s.m_lanes;bool inv=(s.m_flags&NetSegment.Flags.Invert)!=0;
   for(int li=0;li<info.m_lanes.Length&&lane!=0;li++){ref NetLane nl=ref m.m_lanes.m_buffer[lane];lane=nl.m_nextLane;NetInfo.Lane l=info.m_lanes[li];if(l==null||l.m_laneProps==null||l.m_laneProps.m_props==null)continue;
    bool back=((l.m_finalDirection&NetInfo.Direction.Both)==NetInfo.Direction.Backward||(l.m_finalDirection&NetInfo.Direction.AvoidBoth)==NetInfo.Direction.AvoidForward)!=inv;NetLaneProps.Prop[] ps=l.m_laneProps.m_props;float len=nl.m_length;
    for(int i=0;i<ps.Length;i++){NetLaneProps.Prop p=ps[i];if(p==null||len<p.m_minLength||len<=0f||p.m_position.y>1.5f)continue;bool tree=p.m_finalTree!=null;if(!tree&&Reach(p.m_finalProp)<=0f)continue;
     int n=2;if(p.m_repeatDistance>1f)n*=Mathf.Max(1,Mathf.RoundToInt(len/p.m_repeatDistance));float off=Mathf.Clamp(p.m_segmentOffset*.5f+p.m_position.z/len,-.5f,.5f);if(back)off=-off;
     for(int j=1;j<=n;j+=2){float at=off+j/(float)n;Vector3 q=nl.m_bezier.Position(at),d=nl.m_bezier.Tangent(at);d.y=0f;d.Normalize();if(back)d=-d;q.x+=d.z*p.m_position.x;q.z-=d.x*p.m_position.x;if(Math.Abs(q.x-mid.x)>38f||Math.Abs(q.z-mid.y)>38f)continue;t.P.Add(new Post{X=q.x,Z=q.z,R=(tree?.4f:.5f)+t.W});}}}} /* (every one that could stand there: the chance each has is not looked at) */
  // How far a prop that would stop a car reaches from its middle; 0: it falls over, or there is nothing of it. One that is drawn as one of several: the worst of them.
  static readonly Dictionary<PropInfo,float> reach=new Dictionary<PropInfo,float>();
  static float Reach(PropInfo i){if(i==null)return 0f;float r;lock(reach)if(reach.TryGetValue(i,out r))return r;r=One(i);if(i.m_variations!=null)foreach(PropInfo.Variation v in i.m_variations)if(v.m_finalProp!=null)r=Math.Max(r,One(v.m_finalProp));lock(reach)reach[i]=r;return r;}
  static float One(PropInfo i){if(i.m_isDecal||i.m_isMarker||i.m_generatedInfo==null)return 0f;Vector3 s=i.m_generatedInfo.m_size*Mathf.Clamp(i.m_maxScale,1f,3f);if(s.y<.5f)return 0f;bool thin=s.y>3f*Math.Min(s.x,s.z);float mass,brk;RmCity.Weigh(new Vector2(thin?.35f:s.x,thin?.35f:s.z),s.y,out mass,out brk);return brk==0f||brk>4f?thin?.35f:Mathf.Max(.35f,Mathf.Sqrt(s.x*s.x+s.z*s.z)*.5f):0f;}
  static void Props(Tile t,int g,Vector2 mid){PropManager m=PropManager.instance;ushort id=m.m_propGrid[g];int guard=0;while(id!=0&&guard++<65536){ref PropInstance p=ref m.m_props.m_buffer[id];id=p.m_nextGridProp;if((p.m_flags&1)==0||p.Hidden||p.Blocked)continue;float r=Reach(p.Info);if(r<=0f)continue;Vector3 q=p.Position;if(Math.Abs(q.x-mid.x)>36f+r||Math.Abs(q.z-mid.y)>36f+r)continue;t.P.Add(new Post{X=q.x,Z=q.z,R=r+t.W*.8f});}}
  static float Tall(TreeInfo i){float h=i.m_generatedInfo!=null?i.m_generatedInfo.m_size.y:0f;if(i.m_variations!=null)foreach(TreeInfo.Variation v in i.m_variations)if(v!=null&&v.m_finalTree!=null&&v.m_finalTree.m_generatedInfo!=null)h=Math.Max(h,v.m_finalTree.m_generatedInfo.m_size.y);return h>0f?h:6f;}
  static void Trees(Tile t,int g){TreeManager m=TreeManager.instance;uint id=m.m_treeGrid[g];int guard=0;while(id!=0&&guard++<1000000){ref TreeInstance p=ref m.m_trees.m_buffer[id];id=p.m_nextGridTree;if((p.m_flags&1)==0||p.Hidden||p.GrowState==0)continue;TreeInfo i=p.Info;if(i==null||Tall(i)<2.5f)continue;Vector3 q=p.Position;t.P.Add(new Post{X=q.x,Z=q.z,R=.4f+t.W*.8f});}} /* (over a bush or a flower it drives) */
 }
}
