using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using UnityEngine;
namespace CitiesStreetRacing {
 // Racer mode: the city made solid (v19; user: "the buildings and everything convert to actually having collision and so
 // will every single object when the player switches to being a racer"). Everything here runs on Unity's thread and only
 // while the mode is on; nothing of it is kept in the city.
 //  - Buildings: their own models (RmShape), with the parts bolted on to them; bridge pillars are buildings too.
 //  - Lamp posts, signs, bins, benches, trees, hedges, fences, whatever stands on a plot, along a road or on its own: the
 //    game says where each one is as it draws it (Prop, Tree below), so nothing it shows is missed, whichever mod put it
 //    there. Small ones break off and fly; heavy ones and grown trees don't.
 //  - Traffic and parked cars: solid, and thrown when hit hard. A thrown car is drawn by this mode and its vehicle held
 //    where it lies; after a while, out of sight, it drives on.
 //  - Roads and bridges carry the car, with rails where a bridge has an edge and walls in a tunnel.
 public sealed class RmSolid {
  internal Vector3 P;internal float Sin,Cos,Angle,Scale=1f,Reach,Y0,Y1,R,Mass,Break,Seen;internal RmShape Shape;internal Vector2 Mid,Half;internal PropInfo Prop;internal TreeInfo Tree;internal Color Paint;internal bool Broken;internal float BrokenAt;internal long Key; // Key: what it is filed under
  internal void Turn(float angle){Angle=angle;Sin=Mathf.Sin(-angle);Cos=Mathf.Cos(angle);} // (the game's angles run the other way round from a heading)
  internal Vector2 In(Vector2 w){w-=new Vector2(P.x,P.z);return new Vector2(w.x*Cos-w.y*Sin,w.x*Sin+w.y*Cos);}
  internal Vector2 Dir(Vector2 l){return new Vector2(l.x*Cos+l.y*Sin,-l.x*Sin+l.y*Cos);}
  internal Vector2 Out(Vector2 l){return new Vector2(P.x,P.z)+Dir(l);}
 }
 // Traffic or a parked car near the player.
 public sealed class RmMover {internal ushort Id;internal bool Parked,Fixed,Bike;internal VehicleInfo Info;internal Vector3 P,Was,V,Size;internal float Yaw,Mass,Seen;internal bool Fresh,Stop;internal int Sig;internal float SigT;} // v29: Stop: its brake lights; Sig: its blinker (-1 left, 1 right), SigT when it was last seen lit
 sealed class RmThrown {internal RmBody B;internal ushort Id;internal bool Parked,Held,Reroute;internal CrumpleBody Body; /* Reroute: it needs a way of its own from where it lies (a patrol). Body: its dents */internal float Lay;/* v34: seconds it has lain still */internal VehicleInfo Info;internal Mesh Part;internal VehicleInfo PartOf; /* v25: a piece of a car's body, and whose */internal PropInfo Prop;internal Color Paint;internal float Scale;internal Vector3 Mid;internal readonly RmNear Near=new RmNear();}
 sealed class RmNear {internal Vector3 At;internal float When=-9f;internal readonly List<RmRoad> Roads=new List<RmRoad>();internal readonly List<RmSolid> Solids=new List<RmSolid>();}
 sealed class RmFoot {internal bool Skip;internal RmShape Shape;internal Vector2 Mid,Half;internal float Top,Mass,Break;internal Vector3 Size,Centre;}

 public sealed partial class RmCity:IRmWorld {
  internal static RmCity Now; // the mode is on
  internal Vector3 Focus;     // the player
  internal RmCar Player;
  readonly Dictionary<ushort,RmRoad> roads=new Dictionary<ushort,RmRoad>();readonly Dictionary<ushort,uint> roadBuilt=new Dictionary<ushort,uint>();
  readonly Dictionary<UnityEngine.Object,RmShape> shapes=new Dictionary<UnityEngine.Object,RmShape>();readonly Dictionary<PropInfo,RmFoot> feet=new Dictionary<PropInfo,RmFoot>();
  readonly Dictionary<long,RmSolid> things=new Dictionary<long,RmSolid>();readonly Dictionary<int,List<RmSolid>> cells=new Dictionary<int,List<RmSolid>>();
  internal readonly Dictionary<int,RmMover> Movers=new Dictionary<int,RmMover>();readonly List<int> goneMovers=new List<int>();readonly List<RmMover> close=new List<RmMover>();
  internal readonly List<RmThrown> Thrown=new List<RmThrown>();
  internal Func<RmCar,RmMover,float,Vector3,bool> OnCar; /* (true: dealt with, it isn't thrown) */internal Action<RmCar,RmSolid,float> OnThing;internal Action<Vector3,Vector3,float,bool> OnBreak;internal Func<RmSolid,float,Vector3,Vector3,bool> OnBend; /* (true: it stays there, bent) */internal Dictionary<long,float> Stay; /* what is broken, and until when: RacerModeWild.cs */
  internal int Built,Broke,Threw;int budget;float lastPurge,lastParked;readonly RmBody.Floor floor;RmNear under;

  internal RmCity(){floor=Under;rowsOf.Clear();}

  // ================================================================== what is near
  RmNear Near(RmCar c){RmNear n=c.Tag as RmNear;if(n==null)c.Tag=n=new RmNear();return Fresh(n,c.P,.35f);}
  RmNear Fresh(RmNear n,Vector3 p,float old){float t=Time.realtimeSinceStartup,dx=p.x-n.At.x,dz=p.z-n.At.z;if(dx*dx+dz*dz>64f||t-n.When>old){missed=false;Gather(n,p,t);if(missed&&old>.1f)n.When=t+.1f-old;}return n;}
  bool missed; // (a building near there whose shape had to wait: looked again a tenth of a second later)
  void Gather(RmNear n,Vector3 at,float t){n.At=at;n.When=t;n.Roads.Clear();n.Solids.Clear();
   Roads(at,100f,n.Roads);for(int i=n.Roads.Count-1;i>=0;i--){RmRoad r=n.Roads[i];if((r.Raised||r.Tunnel)&&r.RailL==null)Rails(r,n.Roads);}
   for(int i=n.Roads.Count-1;i>=0;i--){RmRoad r=n.Roads[i];if(at.x<r.Lo.x-24f||at.x>r.Hi.x+24f||at.z<r.Lo.y-24f||at.z>r.Hi.y+24f)n.Roads.RemoveAt(i);}RampsNear(at,n.Roads);LaidNear(at,n.Roads);
   Buildings(at,n.Solids);
   int cx=Mathf.FloorToInt(at.x/16f),cz=Mathf.FloorToInt(at.z/16f);for(int z=cz-2;z<=cz+2;z++)for(int x=cx-2;x<=cx+2;x++){List<RmSolid> l;if(cells.TryGetValue(z*4096+x,out l))for(int i=0;i<l.Count;i++)if(!l[i].Broken)n.Solids.Add(l[i]);}}
  internal void Prepare(float dt){budget=3;Now=this;MoveTraffic(dt);Flying(dt);Purge(Time.realtimeSinceStartup);}

  // ---- roads ----
  internal void Roads(Vector3 at,float reach,List<RmRoad> into){NetManager nm=NetManager.instance;int x0=Mathf.Clamp((int)((at.x-reach)/64f+135f),0,269),x1=Mathf.Clamp((int)((at.x+reach)/64f+135f),0,269),z0=Mathf.Clamp((int)((at.z-reach)/64f+135f),0,269),z1=Mathf.Clamp((int)((at.z+reach)/64f+135f),0,269);
   for(int z=z0;z<=z1;z++)for(int x=x0;x<=x1;x++){ushort id=nm.m_segmentGrid[z*270+x];int guard=0;while(id!=0&&guard++<36864){RmRoad r=Road(id);if(r!=null)into.Add(r);id=nm.m_segments.m_buffer[id].m_nextGridSegment;}}}
  internal RmRoad Road(ushort id){NetManager nm=NetManager.instance;ref NetSegment s=ref nm.m_segments.m_buffer[id];if((s.m_flags&(NetSegment.Flags.Created|NetSegment.Flags.Deleted))!=NetSegment.Flags.Created)return null;
   uint built;RmRoad r;if(roadBuilt.TryGetValue(id,out built)&&built==s.m_buildIndex){roads.TryGetValue(id,out r);return r;}
   roadBuilt[id]=s.m_buildIndex;roads.Remove(id);r=Survey(id,ref s);if(r!=null){roads[id]=r;Built++;}return r;}
  static RmRoad Survey(ushort id,ref NetSegment s){NetInfo info=s.Info;if(info==null||info.m_netAI==null||(s.m_flags&NetSegment.Flags.Collapsed)!=0)return null;NetAI ai=info.m_netAI;bool road=ai is RoadBaseAI,over=ai.IsOverground(),under=ai.IsUnderground();
   bool wall=ai is DecorationWallAI||ai is FloodWallAI;if(!road&&!wall&&!(over&&(ai is TrainTrackBaseAI||ai is MetroTrackBaseAI||ai is PedestrianBridgeAI)))return null;
   NetManager nm=NetManager.instance;ref NetNode a=ref nm.m_nodes.m_buffer[s.m_startNode];ref NetNode b=ref nm.m_nodes.m_buffer[s.m_endNode];Vector3 p=a.m_position,q=b.m_position;p.y+=a.m_heightOffset/64f;q.y+=b.m_heightOffset/64f;Vector3 m1,m2;NetSegment.CalculateMiddlePoints(p,s.m_startDirection,q,s.m_endDirection,true,true,out m1,out m2);
   RmRoad r=new RmRoad{Seg=id,Half=Mathf.Max(.15f,info.m_halfWidth),Raised=over,Tunnel=under,Ground=!over&&!under,Loose=road&&(info.m_setVehicleFlags&Vehicle.Flags.OnGravel)!=0,C=RmRoad.Curve(p,m1,m2,q,6f)};
   if(wall){r.Half=Mathf.Clamp(info.m_halfWidth,.1f,3f);r.WallTop=Mathf.Clamp(info.m_maxHeight,.6f,12f);r.Bound();r.RailL=new bool[r.C.Length];r.RailR=new bool[r.C.Length];for(int i=0;i<r.C.Length;i++)r.RailL[i]=r.RailR[i]=true;return r;}
   r.Kerb=Mathf.Max(1.5f,r.Half-Mathf.Max(0f,info.m_pavementWidth));if(info.m_lanes!=null)foreach(NetInfo.Lane l in info.m_lanes)if((l.m_vehicleType&VehicleInfo.VehicleType.Car)!=0&&(l.m_laneType&(NetInfo.LaneType.Vehicle|NetInfo.LaneType.TransportVehicle))!=0){r.Drive=road;r.Sink=Mathf.Clamp(-l.m_verticalOffset,0f,1f);break;}
   // (v21: its height as the game draws it - level across each junction, all of the climb between them)
   Vector3 al,ar,bl,br,dal,dar,dbl,dbr,l1,l2,r1,r2;bool sa,sb;s.CalculateCorner(id,true,true,true,out al,out dal,out sa);s.CalculateCorner(id,true,true,false,out ar,out dar,out sa);s.CalculateCorner(id,true,false,true,out br,out dbr,out sb);s.CalculateCorner(id,true,false,false,out bl,out dbl,out sb);
   NetSegment.CalculateMiddlePoints(al,dal,bl,dbl,sa,sb,out l1,out l2);NetSegment.CalculateMiddlePoints(ar,dar,br,dbr,sa,sb,out r1,out r2);if(RmMath.Ok(al)&&RmMath.Ok(ar)&&RmMath.Ok(bl)&&RmMath.Ok(br))r.C=RmRoad.Deck(p,q,new[]{al,l1,l2,bl},new[]{ar,r1,r2,br},RowsOf(info),out r.Bank,out r.Sag);
   r.Bound();return r;}
  // Where this kind of road's model has its cross-rows (looked up once for each kind; null: its mesh can't be read).
  static readonly Dictionary<NetInfo,float[]> rowsOf=new Dictionary<NetInfo,float[]>();
  static float[] RowsOf(NetInfo info){float[] t;if(rowsOf.TryGetValue(info,out t))return t;
   try{float wide=0f;if(info.m_segments!=null)foreach(NetInfo.Segment g in info.m_segments){Mesh m=g==null?null:g.m_segmentMesh;if(m==null||!m.isReadable||m.vertexCount<6||m.vertexCount>9000)continue;Vector3[] v=m.vertices;float w=0f;for(int i=0;i<v.Length;i++)w=Math.Max(w,Math.Abs(v[i].x)); /* (the widest of them is the road itself. Not from its bounds: the game makes those huge) */if(w<=wide+.1f)continue;float[] q=RmRoad.Rows(v,info.m_halfWidth,info.m_segmentLength);if(q!=null){t=q;wide=w;}}}
   catch(Exception ex){Debug.LogWarning("[RaceLab] Racer mode: the model of "+info.name+": "+ex.Message);}
   rowsOf[info]=t;return t;}
  // A bridge has a rail along its edges and a tunnel a wall, except where another road joins it there.
  static void Rails(RmRoad r,List<RmRoad> near){int n=r.C.Length;bool[] openL=new bool[n],openR=new bool[n];
   for(int i=0;i<n;i++){Vector3 side=r.Side(i)*(r.Half-.15f);openL[i]=Joined(r,r.C[i]-side,near);openR[i]=Joined(r,r.C[i]+side,near);}
   bool[] L=new bool[n],R=new bool[n];for(int i=0;i+1<n;i++){L[i]=!openL[i]&&!openL[i+1];R[i]=!openR[i]&&!openR[i+1];}r.RailL=L;r.RailR=R;}
  static bool Joined(RmRoad r,Vector3 p,List<RmRoad> near){int k;float t,lat;bool lane;for(int i=0;i<near.Count;i++){RmRoad o=near[i];if(o==r||o.WallTop>0f||!o.Find(p.x,p.z,out k,out t,out lat)||Math.Abs(lat)>o.Half-.3f)continue;if(Math.Abs(o.Height(k,t,lat,out lane)-p.y)<2.2f)return true;}return false;}

  // ---- buildings ----
  void Buildings(Vector3 at,List<RmSolid> into){BuildingManager bm=BuildingManager.instance;const float reach=130f;int x0=Mathf.Clamp((int)((at.x-reach)/64f+135f),0,269),x1=Mathf.Clamp((int)((at.x+reach)/64f+135f),0,269),z0=Mathf.Clamp((int)((at.z-reach)/64f+135f),0,269),z1=Mathf.Clamp((int)((at.z+reach)/64f+135f),0,269);
   for(int z=z0;z<=z1;z++)for(int x=x0;x<=x1;x++){ushort id=bm.m_buildingGrid[z*270+x];int guard=0;
    while(id!=0&&guard++<49152){ref Building b=ref bm.m_buildings.m_buffer[id];ushort next=b.m_nextGridBuilding;
     if((b.m_flags&(Building.Flags.Created|Building.Flags.Deleted|Building.Flags.Hidden|Building.Flags.Collapsed))==Building.Flags.Created){BuildingInfo info=b.Info;if(info!=null&&!info.m_isFloating){
       float off=Building.CalculateLocalMeshOffset(info,b.Length);Vector3 p=b.m_position+new Vector3(Mathf.Sin(b.m_angle),0f,-Mathf.Cos(b.m_angle))*off;float dx=p.x-at.x,dz=p.z-at.z,d2=dx*dx+dz*dz;
       if(d2<220f*220f){Add(info,p,b.m_angle,at,into);
        if(info.m_subMeshes!=null&&d2<160f*160f)foreach(BuildingInfo.MeshInfo m in info.m_subMeshes)if(m!=null&&m.m_subInfo!=null&&((m.m_flagsRequired|m.m_flagsForbidden)&b.m_flags)==m.m_flagsRequired){RmSolid s=new RmSolid{P=p};s.Turn(b.m_angle);Vector2 o=s.Out(new Vector2(m.m_position.x,m.m_position.z));Add(m.m_subInfo,new Vector3(o.x,p.y+m.m_position.y,o.y),b.m_angle+m.m_angle*Mathf.Deg2Rad,at,into);}}}}
     id=next;}}}
  void Add(BuildingInfoBase info,Vector3 p,float angle,Vector3 at,List<RmSolid> into){RmShape s=Shape(info);if(s==null||s.Walls+s.Floors==0)return;float dx=p.x-at.x,dz=p.z-at.z,reach=s.Radius+26f;if(dx*dx+dz*dz>reach*reach)return;
   RmSolid o=new RmSolid{P=p,Shape=s,Y0=s.Min.y,Y1=s.Max.y,Reach=s.Radius};o.Turn(angle);into.Add(o);}
  // A model's shape: from its full mesh when the game lets us read it and it isn't huge, otherwise the one the game shows
  // from afar (which is what the game itself uses to tell what you click on). A few a frame, so driving into a new part of
  // town doesn't stutter; one that isn't ready yet is asked for again a moment later.
  RmShape Shape(BuildingInfoBase info){RmShape s;if(shapes.TryGetValue(info,out s))return s;if(budget<=0){missed=true;return null;}budget--;if(lookedCost==0)lookedCost=1+(info.m_mesh!=null?info.m_mesh.vertexCount:0);
   try{Mesh m=info.m_mesh;if(m!=null&&m.isReadable&&m.vertexCount>0&&m.vertexCount<9000){if(m.vertexCount>2000)budget=0; /* (a big one: no other in this frame) */s=new RmShape(m.vertices,m.triangles);}else if(info.m_lodMeshData!=null&&info.m_lodMeshData.m_vertices!=null&&info.m_lodMeshData.m_triangles!=null)s=new RmShape(info.m_lodMeshData.m_vertices,info.m_lodMeshData.m_triangles);}
   catch(Exception ex){Debug.LogWarning("[RaceLab] Racer mode: the shape of "+info.name+": "+ex.Message);}
   shapes[info]=s;return s;}

  // ---- props and trees, as the game draws them (from the patches below; true: draw it) ----
  static long Key(float x,float z,int prefab){return ((long)((int)(x*8f)+131072)<<38)|((long)((int)(z*8f)+131072)<<18)|(long)(prefab&0x3ffff);}
  internal bool Prop(PropInfo info,Vector3 p,float scale,float angle,Color paint){float dx=p.x-Focus.x,dz=p.z-Focus.z;if(dx*dx+dz*dz>170f*170f||info==null)return true;
   long key=Key(p.x,p.z,info.m_prefabDataIndex);RmSolid s;if(things.TryGetValue(key,out s)){if(s==null)return true;s.Seen=Time.realtimeSinceStartup;return !s.Broken;}
   RmFoot f=Foot(info);if(f==null)return true;if(f.Skip){things[key]=null;return true;}
   s=new RmSolid{P=p,Scale=scale,Prop=info,Paint=paint,Shape=f.Shape,Mid=f.Mid*scale,Half=f.Half*scale,Y0=0f,Y1=f.Top*scale,Mass=f.Mass,Break=f.Break,Reach=f.Shape!=null?f.Shape.Radius*scale:(f.Mid.magnitude+f.Half.magnitude)*scale,Seen=Time.realtimeSinceStartup};s.Turn(angle);Keep(key,s);return !Still_(key,s);}
  // Was it broken before, and has nobody mended it since?
  bool Still_(long key,RmSolid s){float until;if(Stay==null||Stay.Count==0||!Stay.TryGetValue(key,out until))return false;float t=Time.realtimeSinceStartup;if(t>until){Stay.Remove(key);return false;}s.Broken=true;s.BrokenAt=t;return true;}
  float Due(RmSolid s){float until;return Stay!=null&&Stay.TryGetValue(s.Key,out until)?until:s.BrokenAt+90f;}
  internal bool Tree(TreeInfo info,Vector3 p,float scale){float dx=p.x-Focus.x,dz=p.z-Focus.z;if(dx*dx+dz*dz>170f*170f||info==null)return true;
   long key=Key(p.x,p.z,info.m_prefabDataIndex+0x20000);RmSolid s;if(things.TryGetValue(key,out s)){if(s==null)return true;s.Seen=Time.realtimeSinceStartup;return !s.Broken;}
   float h=(info.m_generatedInfo!=null?info.m_generatedInfo.m_size.y:6f)*scale;if(h<.5f){things[key]=null;return true;}
   s=new RmSolid{P=p,Scale=scale,Tree=info,R=h<3.5f?.2f:Mathf.Clamp(h*.022f,.2f,.5f),Y1=Math.Max(h,.8f),Seen=Time.realtimeSinceStartup};s.Reach=s.R;if(h<1.6f){s.Mass=12f;s.Break=1f;}else if(h<4f){s.Mass=70f;s.Break=6f;}s.Turn(0f);Keep(key,s);return true;}
  void Keep(long key,RmSolid s){s.Key=key;things[key]=s;int c=Mathf.FloorToInt(s.P.z/16f)*4096+Mathf.FloorToInt(s.P.x/16f);List<RmSolid> l;if(!cells.TryGetValue(c,out l))cells[c]=l=new List<RmSolid>();l.Add(s);Built++;}
  // Far behind: forgotten (what was broken stands again by the time the player is back). A few cells a frame (v20.1: all of
  // them in one frame every two seconds was a hitch of up to 12 ms where there are many props).
  readonly List<int> round=new List<int>();int roundAt;
  void Purge(float t){if(roundAt>=round.Count){if(t-lastPurge<2f)return;lastPurge=t;round.Clear();round.AddRange(cells.Keys);roundAt=0;if(things.Count>60000){things.Clear();cells.Clear();round.Clear();}if(roads.Count>6000){roads.Clear();roadBuilt.Clear();}}
   int to=Math.Min(round.Count,roundAt+Math.Max(8,round.Count/40));for(;roundAt<to;roundAt++){List<RmSolid> l;if(!cells.TryGetValue(round[roundAt],out l))continue;
    for(int i=l.Count-1;i>=0;i--){RmSolid s=l[i];float dx=s.P.x-Focus.x,dz=s.P.z-Focus.z,d2=dx*dx+dz*dz;if(s.Broken?d2>300f*300f||t>Due(s)&&d2>90f*90f:d2>260f*260f||t-s.Seen>30f){things.Remove(s.Key);l.RemoveAt(i);}}
    if(l.Count==0)cells.Remove(round[roundAt]);}}
  RmFoot Foot(PropInfo info){RmFoot f;if(feet.TryGetValue(info,out f))return f;if(budget<=-12)return null;budget--;f=new RmFoot();feet[info]=f;
   if(info.m_isDecal||info.m_isMarker||info.m_mesh==null){f.Skip=true;return f;}
   try{Bounds b=info.m_mesh.bounds;f.Size=b.size;f.Centre=b.center;f.Top=b.max.y;if(f.Top<.3f||b.min.y>1.5f){f.Skip=true;return f;}
    Mesh m=info.m_mesh.isReadable?info.m_mesh:info.m_lodMesh!=null&&info.m_lodMesh.isReadable?info.m_lodMesh:null;Vector2 lo,hi;
    if(m!=null&&m.vertexCount>0&&m.vertexCount<20000){Vector3[] v=m.vertices;int[] tri=m.triangles;if(!RmShape.Foot(v,tri,.12f,1.4f,out lo,out hi)){f.Skip=true;return f;}
     Vector2 d=hi-lo;if(Math.Max(d.x,d.y)>4.5f&&Math.Min(d.x,d.y)>.7f){f.Shape=new RmShape(v,tri);f.Mass=0f;f.Break=0f;return f;}
     f.Mid=(lo+hi)*.5f;f.Half=d*.5f;}
    else{ /* (its mesh can't be read: something tall and thin is a post) */f.Mid=RmMath.Flat(b.center);f.Half=RmMath.Flat(b.extents);if(b.size.y>3f*Math.Min(b.size.x,b.size.z)){f.Mid=Vector2.zero;f.Half=Vector2.one*.16f;}}
    f.Half=Vector2.Max(f.Half,Vector2.one*.06f);Weigh(f.Half*2f,f.Top,out f.Mass,out f.Break);}
   catch(Exception){f.Skip=true;}
   return f;}
  // How heavy an object is and how hard it must be hit to break off (0: it never does), from what it covers and its height.
  internal static void Weigh(Vector2 foot,float top,out float mass,out float brk){float small=Math.Min(foot.x,foot.y),area=foot.x*foot.y;mass=Mathf.Clamp(area*Math.Min(top,3f)*90f+Math.Min(top,12f)*14f,12f,20000f);
   if(small>1.1f&&mass>420f||mass>1200f){brk=0f;mass=0f;}else brk=Mathf.Clamp(1.2f+mass/55f,1.5f,10f);}

  // ================================================================== traffic
  void MoveTraffic(float dt){VehicleManager vm=VehicleManager.instance;float t=Time.realtimeSinceStartup;close.Clear();const float reach=150f;if(dt>1e-4f)dt=Mathf.Max(dt,Time.deltaTime); /* (v20.1: a long frame is cut to a tenth of a second for the player, not for the traffic - measured by that it would seem to go many times as fast) */
   int x0=Mathf.Clamp((int)((Focus.x-reach)/32f+270f),0,539),x1=Mathf.Clamp((int)((Focus.x+reach)/32f+270f),0,539),z0=Mathf.Clamp((int)((Focus.z-reach)/32f+270f),0,539),z1=Mathf.Clamp((int)((Focus.z+reach)/32f+270f),0,539);
   for(int z=z0;z<=z1;z++)for(int x=x0;x<=x1;x++){ushort id=vm.m_vehicleGrid[z*540+x];int guard=0;while(id!=0&&guard++<16384){ref Vehicle v=ref vm.m_vehicles.m_buffer[id];ushort next=v.m_nextGridVehicle;
     if((v.m_flags&(Vehicle.Flags.Created|Vehicle.Flags.Spawned|Vehicle.Flags.Deleted))==(Vehicle.Flags.Created|Vehicle.Flags.Spawned)&&!RmHooks.Hidden[id]&&v.Info!=null&&v.Info.m_generatedInfo!=null){Vector3 p;Quaternion q;v.GetSmoothPosition(id,out p,out q);Track(id,false,v.Info,p,q,dt,t,v.m_leadingVehicle!=0||v.m_trailingVehicle!=0||(v.Info.m_vehicleType&VehicleInfo.VehicleType.Car)==0);Lamps(id,v.GetLastFrameData().m_lightIntensity,t);}
     id=next;}}
   if(t-lastParked>.4f){lastParked=t;const float pr=100f;x0=Mathf.Clamp((int)((Focus.x-pr)/32f+270f),0,539);x1=Mathf.Clamp((int)((Focus.x+pr)/32f+270f),0,539);z0=Mathf.Clamp((int)((Focus.z-pr)/32f+270f),0,539);z1=Mathf.Clamp((int)((Focus.z+pr)/32f+270f),0,539);
    for(int z=z0;z<=z1;z++)for(int x=x0;x<=x1;x++){ushort id=vm.m_parkedGrid[z*540+x];int guard=0;while(id!=0&&guard++<32768){ref VehicleParked v=ref vm.m_parkedVehicles.m_buffer[id];ushort next=v.m_nextGridParked;
      if((v.m_flags&1)!=0&&(v.m_flags&2)==0&&!RmHooks.HiddenParked[id]&&v.Info!=null&&v.Info.m_generatedInfo!=null)Track(id,true,v.Info,v.m_position,v.m_rotation,dt,t+.45f,false);id=next;}}}
   goneMovers.Clear();foreach(KeyValuePair<int,RmMover> p in Movers)if(p.Value.Seen<t-.05f)goneMovers.Add(p.Key);else close.Add(p.Value);foreach(int k in goneMovers)Movers.Remove(k);}
  void Track(ushort id,bool parked,VehicleInfo info,Vector3 p,Quaternion q,float dt,float seen,bool fix){if(RmPeople.Skip(info))return;int key=parked?id+65536:id;RmMover m;Vector3 f=q*Vector3.forward;float yaw=Mathf.Atan2(f.x,f.z);
   if(!Movers.TryGetValue(key,out m)||m.Info!=info){Vector3 s=info.m_generatedInfo.m_size;Movers[key]=m=new RmMover{Id=id,Parked=parked,Info=info,Size=new Vector3(Math.Max(.6f,s.x),Math.Max(.8f,s.y),Math.Max(1f,s.z)),Fresh=true,P=p,Was=p};m.Bike=CarBook.LooksBike(info);m.Mass=m.Bike?BikeMass:Weight(m.Size);if((info.m_vehicleType&(VehicleInfo.VehicleType.Car|VehicleInfo.VehicleType.Bicycle))==0)m.Mass=60000f;}
   m.Fixed=fix;if(!parked&&dt>1e-4f){Vector3 v=m.Fresh?Vector3.zero:(p-m.Was)/dt; /* (from where the game last had it, not from where Coast has moved it to) */if(v.sqrMagnitude>80f*80f)v=Vector3.zero;m.V=m.Fresh?Vector3.zero:Vector3.Lerp(m.V,v,.35f);m.Fresh=false;m.Was=p;}m.P=p;m.Yaw=yaw;m.Seen=seen;}
  // What its lamps say (as the game's own cars set them: brakes, left, right; a blinker is dark half of the time).
  void Lamps(ushort id,Vector4 l,float t){RmMover m;if(!Movers.TryGetValue(id,out m))return;m.Stop=l.y>2f;if(l.z>1f&&l.w<=1f){m.Sig=-1;m.SigT=t;}else if(l.w>1f&&l.z<=1f){m.Sig=1;m.SigT=t;}else if(t-m.SigT>.9f)m.Sig=0;}
  // What a traffic car weighs, from its size (v20: a third heavier than before; user: "make the weight from the traffic cars
  // a little heavier"): a family car about 1.7 t, a bus 12 t and more.
  internal const float BikeMass=230f;
  internal static float Weight(Vector3 size){return Mathf.Clamp(size.x*size.y*size.z*152f,190f,60000f);}
  // Between two pictures they go on the way they were going.
  internal void Coast(float dt){for(int i=0;i<close.Count;i++){RmMover m=close[i];if(!m.Parked)m.P+=m.V*dt;}}
  internal List<RmMover> Close{get{return close;}}
  internal void Forget(RmMover m){Movers.Remove(m.Parked?m.Id+65536:m.Id);close.Remove(m);}

  // ---- a car that has been hit: ours to throw, its vehicle held where it is ----
  internal void Throw(RmMover m,Vector3 velocity,Vector3 at,Vector3 impulse){Forget(m);VehicleManager vm=VehicleManager.instance;Color paint=m.Info.m_color0;
   try{paint=m.Parked?m.Info.m_vehicleAI.GetColor(m.Id,ref vm.m_parkedVehicles.m_buffer[m.Id],InfoManager.InfoMode.None,InfoManager.SubInfoMode.Default):m.Info.m_vehicleAI.GetColor(m.Id,ref vm.m_vehicles.m_buffer[m.Id],InfoManager.InfoMode.None,InfoManager.SubInfoMode.Default);}catch(Exception){}
   Vector3 half=Lump(m.Size,m.Bike);RmBody b=new RmBody{P=m.P+Vector3.up*half.y,V=velocity,Q=RmMath.Axis(Vector3.up,m.Yaw),Half=new Vector3(half.x*.92f,half.y*.92f,half.z*.95f),Mass=m.Mass};if(m.Bike)Tumble(b,at,impulse);else b.Push(at,impulse);
   RmThrown w=new RmThrown{B=b,Id=m.Id,Parked=m.Parked,Info=m.Info,Paint=paint,Scale=1f,Mid=new Vector3(0f,half.y,0f)};Thrown.Add(w);Threw++;
   if(m.Parked)RmHooks.HiddenParked[m.Id]=true;else{RmHooks.Hidden[m.Id]=true;w.Held=RmHooks.Hold(m.Id,m.Info,b.P-Vector3.up*half.y,b.Q);}
   while(Thrown.Count>60)Finish(0);}

  // Half of what tumbles: of a motorcycle not the rider's height (it would stand on its side like a plank).
  internal static Vector3 Lump(Vector3 size,bool bike){return bike?new Vector3(Mathf.Clamp(size.x,.5f,.9f)*.5f,Mathf.Clamp(size.y*.62f,.8f,1.15f)*.5f,size.z*.5f):size*.5f;}
  // A motorcycle that is hit: no faster than what hit it, a little up, and over - it never slides on upright.
  internal static void Tumble(RmBody b,Vector3 at,Vector3 impulse){Vector3 v=impulse/b.Mass;v=Vector3.ClampMagnitude(v,34f);b.Push(new Vector3(Mathf.Lerp(b.P.x,at.x,.5f),b.P.y,Mathf.Lerp(b.P.z,at.z,.5f)),v*b.Mass);Vector3 f=b.Q*Vector3.forward,r=b.Q*Vector3.right;float s=v.x*r.x+v.z*r.z;b.W+=f*((s>0f?-1f:1f)*Mathf.Clamp(2.5f+v.magnitude*.12f,2.5f,6f));}

  // ---- the city's patrols, borrowed for a chase (RacerModePolice.cs) ----
  // Ours to drive: not drawn by the game, held where the racer mode's own car is.
  internal void Take(RmMover m){Forget(m);RmHooks.Hidden[m.Id]=true;RmHooks.Hold(m.Id,m.Info,m.P,RmMath.Axis(Vector3.up,m.Yaw));}
  // A unit that is done for: a wreck like any car that was thrown (id 0: it never was one of the city's).
  internal void Wreck(RmCar c,VehicleInfo info,ushort id,Color paint,CrumpleBody body){Vector3 half=Lump(c.S.Size,c.S.Bike);RmBody b=new RmBody{P=c.P+Vector3.up*(half.y+.1f),V=c.V,Q=c.Rot,Half=new Vector3(half.x*.92f,half.y*.92f,half.z*.95f),Mass=c.S.Bike?BikeMass:Weight(c.S.Size),W=new Vector3(0f,c.YawRate,0f)};
   Thrown.Add(new RmThrown{B=b,Id=id,Held=id!=0,Reroute=true,Info=info,Paint=paint,Scale=1f,Mid=new Vector3(0f,half.y,0f),Body=body});Threw++;while(Thrown.Count>60)Finish(0);}
  // The nearest of the city's vehicles near a place that `ok` accepts (the game's own grid; a few hundred cells: not every frame).
  internal RmMover Nearest(Vector3 at,float reach,Predicate<ushort> ok){VehicleManager vm=VehicleManager.instance;ushort best=0;float bd=reach*reach;int x0=Mathf.Clamp((int)((at.x-reach)/32f+270f),0,539),x1=Mathf.Clamp((int)((at.x+reach)/32f+270f),0,539),z0=Mathf.Clamp((int)((at.z-reach)/32f+270f),0,539),z1=Mathf.Clamp((int)((at.z+reach)/32f+270f),0,539);
   for(int z=z0;z<=z1;z++)for(int x=x0;x<=x1;x++){ushort id=vm.m_vehicleGrid[z*540+x];int guard=0;while(id!=0&&guard++<16384){float d=(vm.m_vehicles.m_buffer[id].GetLastFramePosition()-at).sqrMagnitude;if(d<bd&&ok(id)){bd=d;best=id;}id=vm.m_vehicles.m_buffer[id].m_nextGridVehicle;}}
   if(best==0)return null;RmMover m;if(Movers.TryGetValue(best,out m))return m;ref Vehicle v=ref vm.m_vehicles.m_buffer[best];VehicleInfo info=v.Info;if(info==null||info.m_generatedInfo==null)return null;Vector3 p;Quaternion q;v.GetSmoothPosition(best,out p,out q);Vector3 f=q*Vector3.forward;if(!RmMath.Ok(p)||!RmMath.Ok(f))return null;
   return new RmMover{Id=best,Info=info,Size=info.m_generatedInfo.m_size,P=p,Was=p,Yaw=Mathf.Atan2(f.x,f.z),V=Vector3.ClampMagnitude(v.GetSmoothVelocity(best),40f)};}

  // ---- who can see what ----
  // A clear line between two places: hills and buildings hide a car, trees, posts and traffic don't. (Clear, below, is for
  // the few metres of the camera's arm; the buildings of a car's own RmNear end 30 m from it.)
  readonly List<RmContact> looked=new List<RmContact>();
  internal bool Sees(Vector3 a,Vector3 b){Vector3 d=b-a;float l=Mathf.Sqrt(d.x*d.x+d.z*d.z);if(!(l<2000f))return false;if(l<3f)return true;TerrainManager tm=TerrainManager.instance;
   bool ua=tm.SampleDetailHeightSmooth(a)>a.y+2.5f,ub=tm.SampleDetailHeightSmooth(b)>b.y+2.5f;if(ua!=ub)return false;if(ua)return true; /* (both in a tunnel) */
   int n=Mathf.CeilToInt(l/12f);for(int i=1;i<n;i++){Vector3 p=a+d*(i/(float)n);if(tm.SampleDetailHeightSmooth(p)>p.y+.8f)return false;}
   BuildingManager bm=BuildingManager.instance;const float more=72f;int x0=Mathf.Clamp((int)((Math.Min(a.x,b.x)-more)/64f+135f),0,269),x1=Mathf.Clamp((int)((Math.Max(a.x,b.x)+more)/64f+135f),0,269),z0=Mathf.Clamp((int)((Math.Min(a.z,b.z)-more)/64f+135f),0,269),z1=Mathf.Clamp((int)((Math.Max(a.z,b.z)+more)/64f+135f),0,269);
   for(int z=z0;z<=z1;z++)for(int x=x0;x<=x1;x++){ushort id=bm.m_buildingGrid[z*270+x];int guard=0;
    while(id!=0&&guard++<49152){ref Building o=ref bm.m_buildings.m_buffer[id];if((o.m_flags&(Building.Flags.Created|Building.Flags.Deleted|Building.Flags.Hidden|Building.Flags.Collapsed))==Building.Flags.Created){BuildingInfo info=o.Info;if(info!=null&&!info.m_isFloating){
       float off=Building.CalculateLocalMeshOffset(info,o.Length);Vector3 p=o.m_position+new Vector3(Mathf.Sin(o.m_angle),0f,-Mathf.Cos(o.m_angle))*off;if(Hides(info,p,o.m_angle,a,d,l))return false;}}
     id=o.m_nextGridBuilding;}}
   return true;}
  bool Hides(BuildingInfoBase info,Vector3 p,float angle,Vector3 a,Vector3 d,float l){RmShape s;if(!shapes.TryGetValue(info,out s)&&budget>1)s=Shape(info);if(s==null||s.Walls==0)return false;float from,to;if(!RmSight.Part(a,d,l,p,s.Radius,out from,out to))return false;
   return RmSight.Meets(s,p,Mathf.Sin(-angle),Mathf.Cos(angle),a,d,l,from,to,looked);}

  // Thrown cars lying about (x, y, z, how wide).
  internal IEnumerable<Vector4> Lying(){for(int i=0;i<Thrown.Count;i++)if(Thrown[i].Info!=null){RmBody b=Thrown[i].B;yield return new Vector4(b.P.x,b.P.y-b.Half.y,b.P.z,Math.Max(b.Half.x,b.Half.z*.6f));}}
  // The traffic and parked cars around a place that may not have been looked at yet (the grid of a race across town).
  internal List<RmMover> Around(Vector3 at,float r){Vector3 was=Focus;Focus=at;lastParked=-9f;MoveTraffic(0f);List<RmMover> l=new List<RmMover>();foreach(RmMover m in close)if((m.P-at).sqrMagnitude<(r+m.Size.z*.5f)*(r+m.Size.z*.5f))l.Add(m);Focus=was;return l;}
  // How much of the camera's arm is free of walls (0-1).
  readonly List<RmContact> seen=new List<RmContact>();
  internal float Clear(RmCar car,Vector3 head,Vector3 arm){RmNear n=Near(car);float l=arm.magnitude;int k=Mathf.Clamp(Mathf.CeilToInt(l/.4f),3,24);for(int i=1;i<=k;i++){Vector3 p=head+arm*(i/(float)k);seen.Clear();Still(n,new RmBox(p,0f,.22f,.22f),p.y-.2f,p.y+.2f,seen);for(int j=0;j<seen.Count;j++)if(seen[j].Break<=0f)return Math.Max(.12f,(i-1.2f)/k);}return 1f;}
  void Finish(int i){RmThrown w=Thrown[i];Thrown.RemoveAt(i);if(w.Part!=null){UnityEngine.Object.Destroy(w.Part);w.Part=null;}if(w.Body!=null)Crumple.OwnEnd(w.Body);if(w.Info==null)return;if(w.Parked){RmHooks.HiddenParked[w.Id]=false;return;}if(w.Id!=0)RmHooks.Let(w.Id,w.Reroute);}
  // Wrecks and bits lying within r of a place are taken away; a city car among them is handed on as it is, hidden and held.
  internal void Sweep(Vector3 at,float r,Action<RmThrown> keep){for(int i=Thrown.Count-1;i>=0;i--){RmThrown w=Thrown[i];float x=w.B.P.x-at.x,z=w.B.P.z-at.z,far=r+Math.Max(w.B.Half.x,w.B.Half.z);if(x*x+z*z>far*far)continue;if(w.Info==null||!w.Parked&&!w.Held){Finish(i);continue;}Thrown.RemoveAt(i);if(w.Body!=null)Crumple.OwnEnd(w.Body);keep(w);}}
  void Flying(float dt){rammed.Clear();Fly(dt);for(int k=0;k<rammed.Count;k++){Hit_ h=rammed[k];if(close.Contains(h.M))Throw(h.M,h.M.V,h.At,h.J);}}
  void Fly(float dt){for(int i=Thrown.Count-1;i>=0;i--){RmThrown w=Thrown[i];float dx=w.B.P.x-Focus.x,dz=w.B.P.z-Focus.z,d2=dx*dx+dz*dz;
    // cars: driven on once out of the way (or, lying in view, after a good while); bits and pieces: cleared away
    if(w.Info!=null?(w.B.Age>9f&&d2>110f*110f)||w.B.Age>26f||w.B.P.y<-300f:(w.B.Age>12f&&d2>50f*50f)||w.B.Age>40f){Finish(i);continue;}
    // v34: on its wheels and at rest it drives on after a moment, or the street behind it fills up (a dented one a little later: its dents go with that)
    if(w.Info!=null&&!w.Parked&&w.B.Rest&&RmWhirl.Drives(w.Lay,w.B.Q,w.Body!=null)){Finish(i);continue;}
    if(w.B.Rest){w.B.Age+=dt;w.Lay+=dt;} /* (lying still it gets older too: else it was never cleared away) */else{under=Fresh(w.Near,w.B.P,1.5f);int n=Mathf.Clamp(Mathf.CeilToInt(dt/.012f),1,6);for(int k=0;k<n;k++){w.B.Step(dt/n,floor);if(w.Info!=null)Bounce(w.B,under);}if(w.Info!=null)Ram(w);}
    if(w.Held&&!RmHooks.Move(w.Id,w.B.P-w.B.Q*w.Mid,w.B.Q)){w.Held=false;w.Id=0;}}} // (the city took the vehicle away meanwhile: its number may be another car's now)
  // v34: a thrown car doesn't go through the others: what stands or drives in its way is hit by it in turn.
  sealed class Hit_ {internal RmMover M;internal Vector3 At,J;}readonly List<Hit_> rammed=new List<Hit_>();
  void Ram(RmThrown w){RmBody b=w.B;if(b.V.x*b.V.x+b.V.z*b.V.z<2.5f)return;Vector3 f=b.Q*Vector3.forward;RmBox box=new RmBox(b.P,Mathf.Atan2(f.x,f.z),b.Half.x,b.Half.z*Mathf.Clamp(Mathf.Sqrt(f.x*f.x+f.z*f.z),.4f,1f));float reach=box.Reach;RmContact c;
   for(int k=0;k<close.Count;k++){RmMover m=close[k];float dx=m.P.x-b.P.x,dz=m.P.z-b.P.z,far=reach+m.Size.z*.5f+m.Size.x*.5f;if(dx*dx+dz*dz>far*far||m.P.y>b.P.y+b.Half.y||m.P.y+m.Size.y<b.P.y-b.Half.y||!box.Box(new RmBox(m.P,m.Yaw,m.Size.x*.48f,m.Size.z*.49f),out c))continue;
     Vector3 j;float closing;bool solid=m.Fixed||m.Mass>=60000f||rammed.Count>1||RmHooks.Taken(m);bool goes=RmWhirl.Meet(b,c.N,c.Depth,new Vector3(c.At.x,b.P.y-b.Half.y*.2f,c.At.y),m.V,m.Mass,solid,out j,out closing);if(goes)rammed.Add(new Hit_{M=m,At=new Vector3(c.At.x,m.P.y+m.Size.y*.4f,c.At.y),J=j});}
   for(int k=0;k<Thrown.Count;k++){RmThrown o=Thrown[k];if(o==w||o.Info==null)continue;float dx=o.B.P.x-b.P.x,dz=o.B.P.z-b.P.z,far=reach+o.B.Half.z+o.B.Half.x;if(dx*dx+dz*dz>far*far||Math.Abs(o.B.P.y-b.P.y)>o.B.Half.y+b.Half.y)continue;Vector3 g=o.B.Q*Vector3.forward;if(!box.Box(new RmBox(o.B.P,Mathf.Atan2(g.x,g.z),o.B.Half.x,o.B.Half.z*Mathf.Clamp(Mathf.Sqrt(g.x*g.x+g.z*g.z),.4f,1f)),out c))continue;Vector3 j;float closing;Vector3 at=new Vector3(c.At.x,b.P.y,c.At.y);if(RmWhirl.Meet(b,c.N,c.Depth,at,o.B.V,o.B.Mass,false,out j,out closing))o.B.Push(at,j);}}
  // What lies there and doesn't move (RacerMode.Lying).
  internal void Down(List<LaneThing> into){for(int i=0;i<Thrown.Count;i++){RmThrown w=Thrown[i];if(w.Info!=null&&w.B.V.sqrMagnitude<.5f)into.Add(RoadRound.Of(w.B.P-Vector3.up*w.B.Half.y,w.B.Q,w.B.Half*2f));}}
  bool Under(Vector3 at,out float y){float g;return Ground(under,at,.3f,out y,out g);}
  // Thrown cars stop at walls too.
  readonly List<RmContact> bounced=new List<RmContact>();
  void Bounce(RmBody b,RmNear n){if(b.V.x*b.V.x+b.V.z*b.V.z<1f)return;bounced.Clear();Vector3 f=b.Q*Vector3.forward;Still(n,new RmBox(b.P,Mathf.Atan2(f.x,f.z),b.Half.x,b.Half.z),b.P.y-.2f,b.P.y+.5f,bounced);
   for(int i=0;i<bounced.Count;i++){RmContact c=bounced[i];if(c.Break>0f)continue;b.P.x+=c.N.x*c.Depth*.5f;b.P.z+=c.N.y*c.Depth*.5f;float vn=b.V.x*c.N.x+b.V.z*c.N.y;if(vn<0f){b.V.x-=c.N.x*vn*1.3f;b.V.z-=c.N.y*vn*1.3f;b.W*=.8f;}}}

  // ================================================================== what a car feels
  public bool Ground(RmCar car,Vector3 at,float reach,out float y,out float grip){bool got=Ground(Near(car),at,reach,out y,out grip);car.Bends|=RmRoad.Bent;return got;}
  bool Ground(RmNear n,Vector3 at,float reach,out float y,out float grip){float terr=TerrainManager.instance.SampleDetailHeightSmooth(at),top=at.y+reach;grip=1f;bool tun,got=RmRoad.Under(n.Roads,at,top,out y,out tun);if(got&&RmRoad.Soft)grip=RmLine.Gravel; /* v28 */
   if(terr<=top){if(!got){y=terr;got=true;grip=.88f;}else if(terr>y){float up=terr-y,off=Math.Abs(at.y-y);if(up>1.5f&&off>Math.Abs(at.y-terr)+.5f||tun&&at.y-y>1.4f){y=terr;grip=.88f;}}}
   else if(!got&&terr-at.y<6f){y=terr;got=true;grip=.88f;} // (fallen through: up again)
   for(int i=0;i<n.Solids.Count;i++){RmSolid s=n.Solids[i];if(s.Shape==null||s.Broken||s.Shape.Floors==0)continue;float dx=at.x-s.P.x,dz=at.z-s.P.z;if(dx*dx+dz*dz>s.Reach*s.Reach)continue;Vector2 l=s.In(new Vector2(at.x,at.z))/s.Scale;float f=s.Shape.Floor(l.x,l.y,(at.y+Math.Min(reach,.55f)-s.P.y)/s.Scale);if(float.IsNaN(f))continue;f=f*s.Scale+s.P.y;if(!got||f>y){y=f;got=true;grip=1f;RmRoad.Bent=1;}} /* (up a ramp or a kerb of a building's own: nose first) */
   return got;}
  public void Touch(RmCar car,RmBox box,float y0,float y1,List<RmContact> hits){Still(Near(car),box,y0,y1,hits);
   if(close.Count==0||(car.P-Focus).sqrMagnitude>200f*200f)return;float reach=box.Reach;
   for(int i=0;i<close.Count;i++){RmMover m=close[i];float dx=m.P.x-box.C.x,dz=m.P.z-box.C.y,far=reach+m.Size.z*.5f+m.Size.x*.5f;if(dx*dx+dz*dz>far*far||m.P.y>y1||m.P.y+m.Size.y<y0)continue;RmContact c;if(!box.Box(new RmBox(m.P,m.Yaw,m.Size.x*.48f,m.Size.z*.49f),out c))continue;c.Mass=m.Mass;c.Vel=RmMath.Flat(m.V);c.What=m;c.Y=m.P.y+m.Size.y*.4f;hits.Add(c);}
   for(int i=0;i<Thrown.Count;i++){RmThrown w=Thrown[i];if(w.Info==null)continue;Vector3 p=w.B.P;float dx=p.x-box.C.x,dz=p.z-box.C.y,far=reach+w.B.Half.z+w.B.Half.x;if(dx*dx+dz*dz>far*far||p.y-w.B.Half.y>y1||p.y+w.B.Half.y<y0)continue;Vector3 f=w.B.Q*Vector3.forward;RmContact c;if(!box.Box(new RmBox(p,Mathf.Atan2(f.x,f.z),w.B.Half.x,w.B.Half.z*Mathf.Clamp(Mathf.Sqrt(f.x*f.x+f.z*f.z),.4f,1f)),out c))continue;c.Mass=w.B.Mass;c.Vel=RmMath.Flat(w.B.V);c.What=w;c.Y=p.y;hits.Add(c);}}
  void Still(RmNear n,RmBox box,float y0,float y1,List<RmContact> hits){float reach=box.Reach;RmContact c;
   for(int i=0;i<n.Roads.Count;i++)n.Roads[i].Touch(box,y0,y1,hits,null);
   for(int i=0;i<n.Solids.Count;i++){RmSolid s=n.Solids[i];if(s.Broken||y0>s.P.y+s.Y1||y1<s.P.y+s.Y0)continue;float dx=s.P.x-box.C.x,dz=s.P.z-box.C.y,far=reach+s.Reach;if(dx*dx+dz*dz>far*far)continue;
    if(s.Shape!=null){int from=hits.Count;Vector2 m=s.In(box.C)/s.Scale;RmBox b=new RmBox{C=m,F=s.In(box.F+new Vector2(s.P.x,s.P.z)),R=s.In(box.R+new Vector2(s.P.x,s.P.z)),W=box.W/s.Scale,L=box.L/s.Scale};s.Shape.Touch(b,(y0-s.P.y)/s.Scale,(y1-s.P.y)/s.Scale,hits);
     for(int k=from;k<hits.Count;k++){c=hits[k];c.N=s.Dir(c.N);c.At=s.Out(c.At*s.Scale);c.Depth*=s.Scale;c.What=s;c.Y=y0;hits[k]=c;}continue;}
    if(s.Tree!=null){if(!box.Post(new Vector2(s.P.x,s.P.z),s.R,out c))continue;}
    else{RmBox b=new RmBox{C=s.Out(s.Mid),F=s.Dir(new Vector2(0f,1f)),R=s.Dir(new Vector2(1f,0f)),W=s.Half.x,L=s.Half.y};if(!box.Box(b,out c))continue;}
    c.Mass=s.Break>0f?s.Mass:0f;c.Break=s.Break;c.What=s;c.Y=y0;hits.Add(c);}}

  public void Struck(RmCar car,RmContact c,float closing,Vector2 push){
   RmSolid s=c.What as RmSolid;if(s!=null){if(s.Broken||s.Break<=0f)return;s.Broken=true;s.BrokenAt=Time.realtimeSinceStartup;Broke++;Vector3 at=new Vector3(c.At.x,car.P.y+.5f,c.At.y);
    if(OnBend!=null&&OnBend(s,closing,new Vector3(push.x,0f,push.y),at)){if(OnBreak!=null)OnBreak(at,new Vector3(push.x,0f,push.y).normalized,closing*.6f,false);if(OnThing!=null)OnThing(car,s,closing);return;}
    if(s.Prop!=null){RmFoot f;feet.TryGetValue(s.Prop,out f);Vector3 size=(f!=null?f.Size:Vector3.one)*s.Scale,mid=(f!=null?f.Centre:Vector3.up*.5f)*s.Scale;Quaternion q=RmMath.Axis(Vector3.up,-s.Angle);
     RmBody b=new RmBody{P=s.P+q*mid,Q=q,Half=Vector3.Max(size*.5f,Vector3.one*.05f),Mass=Math.Max(8f,s.Mass)};Vector3 imp=new Vector3(push.x,0f,push.y);imp=Vector3.ClampMagnitude(imp/b.Mass,car.Speed*1.15f+2f)*b.Mass;
     b.Push(new Vector3(b.P.x,Mathf.Lerp(b.P.y,at.y,.35f),b.P.z),imp+Vector3.up*(b.Mass*(1.5f+closing*.12f)));Thrown.Add(new RmThrown{B=b,Prop=s.Prop,Paint=s.Paint,Scale=s.Scale,Mid=mid});}
    if(OnBreak!=null)OnBreak(at,new Vector3(push.x,0f,push.y).normalized,closing,s.Tree!=null);if(OnThing!=null)OnThing(car,s,closing);return;}
   Vector3 p3=new Vector3(push.x,0f,push.y);RmThrown w=c.What as RmThrown;if(w!=null){w.B.Push(new Vector3(c.At.x,w.B.P.y-w.B.Half.y*.2f,c.At.y),p3+Vector3.up*(w.B.V.y>.4f?0f:Math.Min(p3.magnitude*.05f,w.B.Mass*.5f)));return;} /* v34: (every touch lifted it a little more: pushed along, a car climbed into the air) */
   RmMover m=c.What as RmMover;if(m==null)return;if(OnCar!=null&&closing>2.5f&&OnCar(car,m,closing,p3))return;
   bool heavy=m.Mass>5000f;if(m.Fixed||m.Mass>=60000f||closing<(heavy?15f:m.Bike?3.5f:5.5f)&&!car.Ramming||RmHooks.Taken(m))return;
   float lift=Mathf.Clamp(closing*.036f,.04f,.85f)*(car.Ramming?1.6f:1f);if(car.Ramming)p3*=1.6f;Throw(m,m.V,new Vector3(c.At.x,m.P.y+m.Size.y*.3f,c.At.y),p3+Vector3.up*Math.Min(p3.magnitude*lift*.45f,m.Mass*RmWhirl.Lift(closing,car.Ramming)));}

  // ---- a place on the road near a point: where, which way it goes there; the car keeps to its side ----
  // (below: only in a tunnel, else only outside; height counts three times: under a bridge it is the street below)
  internal bool Snap(Vector3 at,float reach,Vector3 along,out Vector3 pos,out float yaw,bool below=false){List<RmRoad> l=new List<RmRoad>();Roads(at,reach,l);pos=at;yaw=0f;float best=1e9f;foreach(RmRoad r in l){if(!r.Drive||r.Tunnel!=below)continue;for(int i=0;i+1<r.C.Length;i++){Vector3 m=(r.C[i]+r.C[i+1])*.5f;Vector3 e=r.C[i+1]-r.C[i];e=r.C[i]+e*Mathf.Clamp01(Vector3.Dot(at-r.C[i],e)/Math.Max(.01f,e.sqrMagnitude))-at;e.y*=3f;float d=e.sqrMagnitude;if(d>=best)continue;best=d;Vector3 dir=r.C[i+1]-r.C[i];dir.y=0f;if(Vector3.Dot(dir,along)<0f)dir=-dir;dir.Normalize();pos=m+new Vector3(dir.z,0f,-dir.x)*Math.Min(r.Kerb*.4f,3f)*RmHooks.Side-Vector3.up*r.Sink;yaw=Mathf.Atan2(dir.x,dir.z);}}
   return best<1e9f;}

  // ---- drawing what was thrown ----
  internal void Draw(RenderManager.CameraInfo info){RmHooks.Own=true;try{for(int i=0;i<Thrown.Count;i++){RmThrown w=Thrown[i];RmBody b=w.B;
     if(w.Info!=null){if(w.Body!=null)Crumple.OwnDraw(w.Body,w.Info,true);try{Vehicle.RenderInstance(info,w.Info,b.P-b.Q*w.Mid,b.Q,Vector3.zero,Vector4.zero,Vector4.zero,Vector3.zero,0f,RmHooks.Lit(w.Paint,false),Vehicle.Flags.Created|Vehicle.Flags.Spawned,(Vehicle.Flags2)0,~1,InstanceID.Empty,false,true);}finally{if(w.Body!=null)Crumple.OwnDraw(w.Body,w.Info,false);}}
     else if(w.Part!=null)RacerMode.Sheet(w.PartOf,w.Part,Matrix4x4.TRS(b.P-b.Q*w.Mid,b.Q,Vector3.one),w.Paint,ref ink);
     else if(w.Prop!=null){Matrix4x4 m=Matrix4x4.TRS(b.P-b.Q*w.Mid,b.Q,Vector3.one*w.Scale);PropInstance.RenderInstance(info,w.Prop,InstanceID.Empty,m,b.P,w.Scale,0f,w.Paint,RenderManager.DefaultColorLocation,false);}}}finally{RmHooks.Own=false;}}

  // A piece of a car's body that has come off: it flies and lies there like anything else that was knocked over.
  internal void Shed(RmBody b,Mesh part,VehicleInfo of,Color paint,Vector3 mid){int n=0;for(int i=0;i<Thrown.Count;i++)if(Thrown[i].Part!=null)n++;if(n>=14)for(int i=0;i<Thrown.Count;i++)if(Thrown[i].Part!=null){Finish(i);break;}Thrown.Add(new RmThrown{B=b,Part=part,PartOf=of,Paint=paint,Scale=1f,Mid=mid});}
  static MaterialPropertyBlock ink;

  internal void Close_(){for(int i=Thrown.Count-1;i>=0;i--)Finish(i);Thrown.Clear();Movers.Clear();close.Clear();things.Clear();cells.Clear();if(Now==this)Now=null;}
 }

 // The game's side: what it draws is noted (and what was knocked down isn't drawn), its traffic brakes for the racers, a
 // thrown car is held, its keys are the driver's while the mode is on.
 public static class RmHooks {
  public static bool[] Hidden=new bool[65536],HiddenParked=new bool[65536];public static bool Own; // Own: drawing our own things
  public static float Side=1f; // which side of the road traffic keeps to (+1 right)
  static bool drawing;static Harmony harmony;
  // The two that run in the simulation go on when the city loads; the drawing ones when the mode is first used (no cost
  // before that).
  public static void Install(Harmony h){harmony=h;drawing=false;Type me=typeof(RmHooks);
   h.Patch(typeof(CarAI).GetMethod("CheckOtherVehicles",BindingFlags.Public|BindingFlags.Static),postfix:new HarmonyMethod(me.GetMethod("Mind")));
   h.Patch(typeof(CarAI).GetMethod("SimulationStep",new Type[]{typeof(ushort),typeof(Vehicle).MakeByRefType(),typeof(Vehicle.Frame).MakeByRefType(),typeof(ushort),typeof(Vehicle).MakeByRefType(),typeof(int)}),prefix:new HarmonyMethod(me.GetMethod("Held")));
   h.Patch(typeof(VehicleManager).GetMethod("ReleaseVehicle",new Type[]{typeof(ushort)}),prefix:new HarmonyMethod(me.GetMethod("Released")));
   MethodInfo clock=typeof(SimulationManager).GetProperty("FinalSimulationSpeed").GetGetMethod();h.Patch(clock,postfix:new HarmonyMethod(typeof(RmTempo).GetMethod("Final")){priority=Priority.Last}); /* (after other mods: they may raise it) */
   RmPeople.Install(h);
   MethodInfo keys=typeof(GameKeyShortcuts).GetMethod("OnProcessKeyEvent",BindingFlags.Instance|BindingFlags.NonPublic|BindingFlags.Public);if(keys!=null)h.Patch(keys,prefix:new HarmonyMethod(me.GetMethod("Keys")));
   /* (the same keys on a controller that Steam looks after) */keys=typeof(GameKeyShortcuts).GetMethod("Update",BindingFlags.Instance|BindingFlags.NonPublic|BindingFlags.Public);if(keys!=null)h.Patch(keys,prefix:new HarmonyMethod(me.GetMethod("Keys")));}
  public static void Drawing(){if(drawing||harmony==null)return;drawing=true;SimGuard.Still("racer mode");Type me=typeof(RmHooks);
   foreach(MethodInfo m in typeof(PropInstance).GetMethods(BindingFlags.Public|BindingFlags.Static)){if(m.Name!="RenderInstance")continue;ParameterInfo[] p=m.GetParameters();
    // (the short forms only pass on to the one with a rotation)
    bool full=false;foreach(ParameterInfo q in p)if(q.ParameterType==typeof(Quaternion)||q.ParameterType==typeof(Matrix4x4)||q.ParameterType==typeof(Texture))full=true;if(full)harmony.Patch(m,prefix:new HarmonyMethod(me.GetMethod("Prop")));}
   foreach(MethodInfo m in typeof(TreeInstance).GetMethods(BindingFlags.Public|BindingFlags.Static))if(m.Name=="RenderInstance")harmony.Patch(m,prefix:new HarmonyMethod(me.GetMethod("Tree")));
   RmPeople.Drawing(harmony);
   MethodInfo draw=null;foreach(MethodInfo m in typeof(Vehicle).GetMethods(BindingFlags.Public|BindingFlags.Static))if(m.Name=="RenderInstance"&&m.GetParameters().Length>=12)draw=m;if(draw!=null)harmony.Patch(draw,prefix:new HarmonyMethod(me.GetMethod("Car")));RmBikeDraw.Drawing(harmony,draw);
   MethodInfo parked=typeof(VehicleParked).GetMethod("RenderInstance",new Type[]{typeof(RenderManager.CameraInfo),typeof(ushort)});if(parked!=null)harmony.Patch(parked,prefix:new HarmonyMethod(me.GetMethod("Parked")));}
  // ---- drawing (Unity's thread) ----
  public static bool Prop(PropInfo info,Vector3 position,float scale,float angle,Color color){RmCity c=RmCity.Now;return c==null||Own||c.Prop(info,position,scale,angle,color);}
  public static bool Tree(TreeInfo info,Vector3 position,float scale){RmCity c=RmCity.Now;return c==null||c.Tree(info,position,scale);}
  public static bool Car(InstanceID id){return RmCity.Now==null||Own||!Hidden[id.Vehicle];}
  public static bool Parked(ushort parkedVehicleID,ref bool __result){if(RmCity.Now==null||!HiddenParked[parkedVehicleID])return true;__result=false;return false;}
  public static bool Keys(){return !RacerMode.On;}
  // A car's colour as the game's vehicle shader wants it: its alpha is how fast the emergency lights blink (0 on every
  // ordinary car, 10 with the siren on), not how solid the paint is. With 1 the whole car flashed, one side then the other.
  internal static Color Lit(Color c,bool siren){c.a=siren?10f:0f;return c;}

  // ---- the simulation's thread ----
  // The racers as the traffic sees them (published by the mode, replaced whole).
  public sealed class Seen {public Vector3 P,V,F;public float Half,Long,W;} // F: the way it points (level; none: a person lying there), W: how fast it turns (rad/s)
  public static volatile Seen[] Racers=new Seen[0],Cities=new Seen[0]; // Cities: the racers of the city's own races and the Race maker's (Street.Heeded)
  // City cars mind the racers (the game only knows its own vehicles): RacerModeHeed.cs says what to do, here it is done. They
  // brake in good time and, when it has to be, harder than the game lets them; they move over a little for one that comes from
  // behind or towards them. (The simulation's own thread, or several of them: nothing is kept but when one last moved over.)
  static readonly uint[] eased=new uint[65536];
  public static void Mind(ushort vehicleID,ref Vehicle vehicleData,ref Vehicle.Frame frameData,ref float maxSpeed,ref bool blocked,ref Vector3 collisionPush,float maxBraking){if(maxSpeed>RmTempo.Slow&&RmTempo.Calm(vehicleID,ref vehicleData))maxSpeed=RmTempo.Cruise(maxSpeed);if(vehicleData.m_blockCounter>=RoadRound.Wait&&RoadRound.Any){Vector3 a=frameData.m_rotation*Vector3.forward;a.y=0f;if(a.sqrMagnitude>.1f)RoadRound.Try(vehicleID,ref vehicleData,frameData.m_position,a.normalized,vehicleData.Info.m_generatedInfo.m_size,Side);}Seen[] all=Racers,own=Cities;if(all.Length+own.Length==0)return;if(own.Length>0&&Street.IsRacer(vehicleID)){own=None;if(all.Length==0)return;}
   Vector3 f=frameData.m_rotation*Vector3.forward,p=frameData.m_position;f.y=0f;float m=Mathf.Sqrt(f.x*f.x+f.z*f.z);if(!(m>.1f))return;f=new Vector3(f.x/m,0f,f.z/m);Vector3 size=vehicleData.Info.m_generatedInfo.m_size;float speed=frameData.m_velocity.magnitude;
   RmAhead way=new RmAhead(p,vehicleData.m_targetPos0,vehicleData.m_targetPos1,vehicleData.m_targetPos2,vehicleData.m_targetPos3);RmHeedWord w=new RmHeedWord{Most=RmHeed.Free},c=w;
   /* (v25.1: racer mode drives in real seconds, the city's own races on a clock of their own: each with its measure of this car. With one for both, traffic took itself for half as fast as it was beside the player) */const float real=RmTempo.Step,race=CarPhysics.StepSeconds;float v=speed/real,brake=Math.Max(1f,maxBraking/(real*real)),v2=speed/race,brake2=Math.Max(1f,maxBraking/(race*race));
   for(int i=0;i<all.Length;i++)w=RmHeed.Both(w,RmHeed.Look(way,f,v,size.x*.5f,size.z*.5f,brake,all[i],Side));for(int i=0;i<own.Length;i++){Vector3 d=own[i].P-p;if(d.x*d.x+d.z*d.z>1f)c=RmHeed.Both(c,RmHeed.Look(way,f,v2,size.x*.5f,size.z*.5f,brake2,own[i],Side));}
   float most=Math.Min(w.Most*real,c.Most*race);w=RmHeed.Both(w,c);if(most<maxSpeed)maxSpeed=most;if(most<.05f&&speed<.2f)blocked=true;
   if(w.Hard&&speed>.3f){float more=Math.Min(maxBraking*1.1f,speed-maxBraking-most);if(more>0f)collisionPush-=f*more;} /* (the game takes off its own braking at most: the rest here, as it does for a push) */
   if(w.Ease!=0f&&speed>.86f&&vehicleData.m_leadingVehicle==0){uint now=SimulationManager.instance.m_currentFrameIndex;if(now-eased[vehicleID]>200u){eased[vehicleID]=now;float o=w.Ease*RmHeed.Over;Vector4 to=new Vector4(f.z*o,0f,-f.x*o,0f);vehicleData.m_targetPos0+=to;vehicleData.m_targetPos1+=to;vehicleData.m_targetPos2+=to;vehicleData.m_targetPos3+=to;}}}
  static readonly Seen[] None=new Seen[0];
  sealed class Pose {internal VehicleInfo Info;internal Vector3 P;internal Quaternion Q;internal bool Done,Reroute;internal Vector3 At;internal Quaternion Turn;} // At, Turn: where the city had it
  static readonly Dictionary<ushort,Pose> held=new Dictionary<ushort,Pose>();static volatile int holding;
  // (a bicycle is only hidden: its rider moves it, not the step below. True: it is held.)
  internal static bool Hold(ushort id,VehicleInfo info,Vector3 p,Quaternion q){if(RmPeople.Bike(id,info)||!RmMath.Ok(p)||!Whole(q))return false;lock(held){Pose h;if(!held.TryGetValue(id,out h)||h.Info!=info)held[id]=h=new Pose{Info=info,At=p,Turn=Flat(q)};else if(h.Done){h.Done=false;Hidden[id]=true;} /* (taken again before it was given back) */h.P=p;h.Q=q;h.Reroute=false;holding=held.Count;return true;}}
  // The place of one that is held (false: it isn't, the city has taken it away).
  internal static bool Move(ushort id,Vector3 p,Quaternion q){lock(held){Pose h;if(!held.TryGetValue(id,out h)||h.Done)return false;if(RmMath.Ok(p)&&Whole(q)){h.P=p;h.Q=q;}return true;}}
  static bool Whole(Quaternion q){return RmMath.Ok(q.x)&&RmMath.Ok(q.y)&&RmMath.Ok(q.z)&&RmMath.Ok(q.w);}
  // Handed back: it is stood on its wheels where it lies and drives on; `reroute`: with a new way from there (a patrol that
  // has been across town: on its old way it would drive back through the houses).
  internal static void Let(ushort id,bool reroute=false){lock(held){Pose h;if(!held.TryGetValue(id,out h)){Hidden[id]=false;return;}h.Reroute=reroute;h.Done=true;}}
  public static bool Held(ushort vehicleID,ref Vehicle vehicleData,ref Vehicle.Frame frameData){SimGuard.Look(vehicleID);if(holding==0)return true;Vehicle.Frame n;
   lock(held){Pose h;if(!held.TryGetValue(vehicleID,out h))return true;if(vehicleData.Info!=h.Info){Drop(vehicleID);return true;}
    if(h.Done&&Cell(vehicleData.GetLastFramePosition())==Cell(h.P)){Drop(vehicleID);vehicleData.m_flags&=~(Vehicle.Flags.Stopped|Vehicle.Flags.Leaving);Vector3 f=h.Q*Vector3.forward;f.y=0f;if(f.sqrMagnitude<.01f)f=Vector3.forward;Vehicle.Frame g=vehicleData.GetLastFrameData();g.m_position=h.P;g.m_rotation=Quaternion.LookRotation(f);g.m_velocity=Vector3.zero;g.m_swayPosition=g.m_swayVelocity=Vector3.zero;n=g;if(h.Reroute)goto fresh;vehicleData.m_frame0=vehicleData.m_frame1=vehicleData.m_frame2=vehicleData.m_frame3=g;frameData=g;return true;}
    frameData.m_position=h.P;frameData.m_rotation=h.Q;frameData.m_velocity=Vector3.zero;vehicleData.m_flags|=Vehicle.Flags.Stopped;vehicleData.m_blockCounter=0;return false;}
   // (outside the lock: it calls the game. The old way is let go, or it would be followed until there is work; asked for work,
   // and off to its station if none comes in a few seconds. The frames after that: the game takes a car off its map by them)
   fresh:Vector4 at=n.m_position;at.w=0f;vehicleData.m_targetPos0=vehicleData.m_targetPos1=vehicleData.m_targetPos2=vehicleData.m_targetPos3=at;vehicleData.m_flags&=~(Vehicle.Flags.WaitingPath|Vehicle.Flags.Arriving|Vehicle.Flags.GoingBack|Vehicle.Flags.Emergency2|Vehicle.Flags.Underground|Vehicle.Flags.Transition|Vehicle.Flags.InsideBuilding|Vehicle.Flags.OnGravel);n.m_underground=n.m_transition=n.m_insideBuilding=false; /* (taken in a tunnel: it is stood on a street, and would only be drawn below ground) */if(vehicleData.m_path!=0){PathManager.instance.ReleasePath(vehicleData.m_path);vehicleData.m_path=0;}
   vehicleData.Info.m_vehicleAI.SetTarget(vehicleID,ref vehicleData,0);vehicleData.m_waitCounter=10;if((vehicleData.m_flags&Vehicle.Flags.Spawned)!=0){vehicleData.m_frame0=vehicleData.m_frame1=vehicleData.m_frame2=vehicleData.m_frame3=n;frameData=n;}return false;}
  static Quaternion Flat(Quaternion q){Vector3 f=q*Vector3.forward;return RmMath.Axis(Vector3.up,f.x*f.x+f.z*f.z<.01f?0f:Mathf.Atan2(f.x,f.z));}
  // The city is about to be saved (perhaps by itself, while the player drives): what is held goes into the save where the
  // city had it, free to drive. Saved as held, a lorry stood across the road for good once that city was loaded: only this
  // mode ends that. The step after puts it back into our hands.
  internal static void BeforeSave(){if(holding==0)return;VehicleManager vm=VehicleManager.instance;KeyValuePair<ushort,Pose>[] all;lock(held){all=new KeyValuePair<ushort,Pose>[held.Count];int i=0;foreach(KeyValuePair<ushort,Pose> p in held)all[i++]=p;} /* (the game is called outside the lock) */foreach(KeyValuePair<ushort,Pose> p in all){ref Vehicle v=ref vm.m_vehicles.m_buffer[p.Key];VehicleInfo info=p.Value.Info;if((v.m_flags&Vehicle.Flags.Created)==0||!ReferenceEquals(v.Info,info))continue;
    bool there=(v.m_flags&Vehicle.Flags.Spawned)!=0;if(there)vm.RemoveFromGrid(p.Key,ref v,info.m_isLargeVehicle);Whole(ref v,p.Value.At,p.Value.Turn);if(there)vm.AddToGrid(p.Key,ref v,info.m_isLargeVehicle);}}
  internal static void Whole(ref Vehicle v,Vector3 at,Quaternion turn){Vehicle.Frame g=v.GetLastFrameData();g.m_position=at;g.m_rotation=turn;g.m_velocity=g.m_swayPosition=g.m_swayVelocity=Vector3.zero;v.m_frame0=v.m_frame1=v.m_frame2=v.m_frame3=g;v.m_flags&=~Vehicle.Flags.Stopped;}
  // The square of the game's vehicle map a place is in. A car handed back is first moved to its own square like any other step
  // of it: the game takes a car off that map by its last frames, and one left in the wrong square breaks the list there.
  static int Cell(Vector3 p){return (int)(p.x/32f+270f)*1000+(int)(p.z/32f+270f);}
  static void Drop(ushort id){held.Remove(id);Hidden[id]=false;holding=held.Count;}
  public static void Released(ushort vehicle){if(holding!=0)lock(held)if(held.ContainsKey(vehicle))Drop(vehicle);if(Hidden[vehicle])Hidden[vehicle]=false;}
  // Vehicles something else is moving already: a wreck, one of the mod's own racers or police in a chase.
  internal static bool Taken(RmMover m){return !m.Parked&&Taken(m.Id);}
  internal static bool Taken(ushort id){foreach(RoadDrama.Wreck w in RoadDrama.CrashEngine.Published)if(w.ID==id)return true;return Street.IsRacer(id)||RaceEngine.Drives(id)||(VehicleManager.instance.m_vehicles.m_buffer[id].m_flags&Vehicle.Flags.Emergency2)!=0;}
  // Everything back as it was (the mode is left, or the city closes).
  internal static void Reset(bool unload){Racers=new Seen[0];RoadRound.Mode=new LaneThing[0];if(unload)Cities=new Seen[0];RmPeople.Reset(unload);lock(held){if(unload){held.Clear();holding=0;}else foreach(Pose p in held.Values){p.Done=true;if(p.Info.m_vehicleAI is PoliceCarAI)p.Reroute=true;}}Array.Clear(HiddenParked,0,HiddenParked.Length);if(unload){Array.Clear(Hidden,0,Hidden.Length);harmony=null;drawing=false;}}
  // People see it coming: most of those in its way step aside (the game thread moves them).
  internal static void Dodge(Vector3 p,Vector3 v){RmPeople.Dodge(p,v);} /* (RacerModePeople.cs) */
 }
}
