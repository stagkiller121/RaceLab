using System;
using System.Collections.Generic;
using ColossalFramework.Math;
using UnityEngine;
namespace CitiesStreetRacing {
 // Race legs on the shortest roads (2026-10-30, v6). The game's pathfinder minimises travel time, so between two
 // checkpoints it happily detours onto a faster road or the highway, and racers seemed to wander away from their
 // checkpoints. Here: A* over directed road segments, in metres, the straight line to the checkpoint as the estimate;
 // one-way streets respected, no turning round on the spot, a little cost for sharp turns so the route flows. When it
 // finds nothing (a dead end, a disconnected road) the course builder falls back to the game's pathfinder.
 static class RoutePlanner {
  public static volatile bool Shortest=true; // panel: shortest roads (off: the game's fastest routes)
  static int[] parent=new int[0],stamp=new int[0];static float[] cost=new float[0];static int search;
  // Which ways passenger cars may drive a segment (bit 0 start->end, bit 1 end->start) and the lane for each way: the
  // one nearest the middle of the road.
  internal static byte Ways(ushort seg,out int laneFwd,out int laneBack){laneFwd=laneBack=-1;NetManager nm=NetManager.instance;ref NetSegment s=ref nm.m_segments.m_buffer[seg];NetInfo info=s.Info;
   if(info==null||info.m_lanes==null||(s.m_flags&(NetSegment.Flags.Created|NetSegment.Flags.Deleted|NetSegment.Flags.Collapsed))!=NetSegment.Flags.Created||info.m_class.m_service!=ItemClass.Service.Road)return 0;
   Vector3 ab=nm.m_nodes.m_buffer[s.m_endNode].m_position-nm.m_nodes.m_buffer[s.m_startNode].m_position;ab.y=0f;
   byte ways=0;float bestF=float.MaxValue,bestB=float.MaxValue;uint lane=s.m_lanes;
   for(int i=0;i<info.m_lanes.Length&&lane!=0;i++){NetInfo.Lane l=info.m_lanes[i];
    if((l.m_laneType&NetInfo.LaneType.Vehicle)!=0&&(l.m_vehicleType&VehicleInfo.VehicleType.Car)!=0&&(l.vehicleCategory&VehicleInfo.VehicleCategory.PassengerCar)!=0){
     NetInfo.Direction d=l.m_finalDirection;if((s.m_flags&NetSegment.Flags.Invert)!=0)d=NetInfo.InvertDirection(d);d&=NetInfo.Direction.Both;
     Bezier3 bz=nm.m_lanes.m_buffer[lane].m_bezier;Vector3 tan=bz.d-bz.a;tan.y=0f;float mid=Math.Abs(l.m_position);
     bool fwd,back;if(d==NetInfo.Direction.Both){fwd=back=true;}else{Vector3 travel=d==NetInfo.Direction.Forward?tan:-tan;fwd=Vector3.Dot(travel,ab)>0f;back=!fwd;}
     if(fwd){ways|=1;if(mid<bestF){bestF=mid;laneFwd=i;}}if(back){ways|=2;if(mid<bestB){bestB=mid;laneBack=i;}}}
    lane=nm.m_lanes.m_buffer[lane].m_nextLane;}
   return ways;}
  // The way a lane runs on its segment (0 start->end, 1 end->start); for a two-way lane, the way towards `towards`.
  internal static int Dir(PathUnit.Position p,Vector3 towards){NetManager nm=NetManager.instance;ref NetSegment s=ref nm.m_segments.m_buffer[p.m_segment];NetInfo info=s.Info;
   Vector3 ab=nm.m_nodes.m_buffer[s.m_endNode].m_position-nm.m_nodes.m_buffer[s.m_startNode].m_position;ab.y=0f;
   if(info==null||p.m_lane>=info.m_lanes.Length)return 0;uint lane=PathManager.GetLaneID(p);if(lane==0)return 0;
   NetInfo.Direction d=info.m_lanes[p.m_lane].m_finalDirection;if((s.m_flags&NetSegment.Flags.Invert)!=0)d=NetInfo.InvertDirection(d);d&=NetInfo.Direction.Both;
   Bezier3 bz=nm.m_lanes.m_buffer[lane].m_bezier;Vector3 tan=bz.d-bz.a;tan.y=0f;
   if(d==NetInfo.Direction.Both){Vector3 to=towards-bz.Position(p.m_offset/255f);to.y=0f;return Vector3.Dot(to,ab)>=0f?0:1;}
   return Vector3.Dot(d==NetInfo.Direction.Forward?tan:-tan,ab)>0f?0:1;}
  internal static ushort Exit(ushort seg,int dir){NetSegment s=NetManager.instance.m_segments.m_buffer[seg];return dir==0?s.m_endNode:s.m_startNode;}
  // Heading arriving at the far node of (seg, dir), and leaving a node along (seg, dir).
  internal static Vector3 Arrive(ushort seg,int dir){NetSegment s=NetManager.instance.m_segments.m_buffer[seg];Vector3 h=dir==0?-s.m_endDirection:-s.m_startDirection;h.y=0f;return h.normalized;}
  internal static Vector3 Leave(ushort seg,int dir){NetSegment s=NetManager.instance.m_segments.m_buffer[seg];Vector3 h=dir==0?s.m_startDirection:s.m_endDirection;h.y=0f;return h.normalized;}
  static float Turn(Vector3 a,Vector3 b){float ang=Vector3.Angle(a,b);return ang<25f?0f:ang<70f?8f:ang<115f?20f:60f;} // metres a turn is worth

  // From the lane `from` to the road nearest `target` (or exactly onto `goal`, the way it runs, when it's set - the
  // circuit's last leg back to the grid's lane). lanes: one per road, `from` first.
  // (v12 rally: a paved road counts RallyPave times its length, so the leg takes gravel roads wherever they serve)
  // (maxCost: no route longer than that is wanted - roads further off than that are not looked at; a chase run's legs)
  public const float RallyPave=2.2f;
  internal static bool Gravel(ushort seg){NetInfo i=NetManager.instance.m_segments.m_buffer[seg].Info;return i!=null&&(i.m_setVehicleFlags&Vehicle.Flags.OnGravel)!=0;}
  internal static bool Plan(PathUnit.Position from,PathUnit.Position goal,Vector3 target,out List<PathUnit.Position> lanes,out float length,out int roads,bool rally=false,Dictionary<ushort,float> penalty=null,float maxCost=float.MaxValue){
   lanes=null;length=0f;roads=0;NetManager nm=NetManager.instance;if(from.m_segment==0)return false;
   int n=nm.m_segments.m_buffer.Length*2;if(cost.Length!=n){cost=new float[n];parent=new int[n];stamp=new int[n];search=0;}if(++search==int.MaxValue){Array.Clear(stamp,0,stamp.Length);search=1;}
   ushort goalSeg=goal.m_segment;int goalDir=-1;
   if(goalSeg!=0)goalDir=Dir(goal,target);
   else{PathUnit.Position a,b;float da,db;if(!PathManager.FindPathPosition(target,ItemClass.Service.Road,NetInfo.LaneType.Vehicle,VehicleInfo.VehicleType.Car,VehicleInfo.VehicleCategory.PassengerCar,false,false,64f,false,false,out a,out b,out da,out db))return false;goalSeg=a.m_segment;}
   int dir0=Dir(from,target),startState=from.m_segment*2+dir0;
   // the checkpoint further along the road we're on: no search
   if(from.m_segment==goalSeg&&(goalDir<0||goalDir==dir0)){uint lane=PathManager.GetLaneID(from);if(lane!=0){Bezier3 bz=nm.m_lanes.m_buffer[lane].m_bezier;Vector3 here=bz.Position(from.m_offset/255f),ab=nm.m_nodes.m_buffer[Exit(from.m_segment,dir0)].m_position-here,to=target-here;ab.y=to.y=0f;
     if(Vector3.Dot(to,ab)>0f){lanes=new List<PathUnit.Position>{from};length=to.magnitude;roads=1;return true;}}}
   List<KeyValuePair<float,int>> heap=new List<KeyValuePair<float,int>>();
   stamp[startState]=search;cost[startState]=0f;parent[startState]=-1;Push(heap,H(from.m_segment,dir0,target),startState);int expanded=0,found=-1;
   while(heap.Count>0&&expanded<80000){int state=Pop(heap);ushort seg=(ushort)(state>>1);int dir=state&1;expanded++;
    if(state!=startState&&seg==goalSeg&&(goalDir<0||goalDir==dir)){found=state;break;}
    ushort node=Exit(seg,dir);ref NetNode nd=ref nm.m_nodes.m_buffer[node];Vector3 arrive=Arrive(seg,dir);float here=cost[state];if(here>maxCost)continue;
    for(int i=0;i<8;i++){ushort s2=nd.GetSegment(i);if(s2==0||s2==seg||RoadClosure.Any&&RoadClosure.Closed(s2)&&!RoadClosure.Closed(from.m_segment))continue; /* (v24: closed for a legal race) */int lf,lb;byte ways=Ways(s2,out lf,out lb);int d2=nm.m_segments.m_buffer[s2].m_startNode==node?0:1;if((ways&(1<<d2))==0)continue;
     int next=s2*2+d2;float pen;if(penalty==null||!penalty.TryGetValue(s2,out pen))pen=1f;float c=here+nm.m_segments.m_buffer[s2].m_averageLength*(rally&&!Gravel(s2)?RallyPave:1f)*pen+Turn(arrive,Leave(s2,d2));
     if(stamp[next]==search&&cost[next]<=c)continue;stamp[next]=search;cost[next]=c;parent[next]=state;Push(heap,c+H(s2,d2,target),next);}}
   if(found<0)return false;
   List<int> chain=new List<int>();for(int s=found;s>=0;s=parent[s])chain.Add(s);chain.Reverse();
   lanes=new List<PathUnit.Position>{from};
   for(int i=1;i<chain.Count;i++){ushort seg=(ushort)(chain[i]>>1);int dir=chain[i]&1,lf,lb;Ways(seg,out lf,out lb);int li=dir==0?lf:lb;if(li<0)return false;
    lanes.Add(new PathUnit.Position{m_segment=seg,m_lane=(byte)li,m_offset=(byte)(dir==0?255:0)});length+=nm.m_segments.m_buffer[seg].m_averageLength;}
   roads=lanes.Count;return true;}
  static float H(ushort seg,int dir,Vector3 target){Vector3 d=NetManager.instance.m_nodes.m_buffer[Exit(seg,dir)].m_position-target;d.y=0f;return d.magnitude;}
  // a binary heap of (estimate, state)
  static void Push(List<KeyValuePair<float,int>> h,float key,int v){h.Add(new KeyValuePair<float,int>(key,v));int i=h.Count-1;while(i>0){int p=(i-1)/2;if(h[p].Key<=h[i].Key)break;KeyValuePair<float,int> t=h[p];h[p]=h[i];h[i]=t;i=p;}}
  static int Pop(List<KeyValuePair<float,int>> h){int top=h[0].Value;int last=h.Count-1;h[0]=h[last];h.RemoveAt(last);int i=0;
   while(true){int l=i*2+1,r=l+1,m=i;if(l<h.Count&&h[l].Key<h[m].Key)m=l;if(r<h.Count&&h[r].Key<h[m].Key)m=r;if(m==i)break;KeyValuePair<float,int> t=h[m];h[m]=h[i];h[i]=t;i=m;}return top;}
 }
 public static partial class Street {
  // A drag strip: `distance` on from `from` along the road (segment `seg`) the way `along` points, straight on at every
  // junction (no turn sharper than 35 degrees). False when the road doesn't run on that far.
  internal static bool DragPoint(ushort seg,Vector3 from,Vector3 along,float distance,out Vector3 goal){goal=from;NetManager nm=NetManager.instance;if(seg==0)return false;
   NetSegment s=nm.m_segments.m_buffer[seg];Vector3 a=nm.m_nodes.m_buffer[s.m_startNode].m_position,b=nm.m_nodes.m_buffer[s.m_endNode].m_position,ab=b-a;ab.y=0f;int dir=Vector3.Dot(ab,along)>=0f?0:1;
   Vector3 at=nm.m_nodes.m_buffer[RoutePlanner.Exit(seg,dir)].m_position,d0=at-from;d0.y=0f;float left=distance-d0.magnitude;ushort cur=seg;
   for(int guard=0;guard<64&&left>0f;guard++){ushort node=RoutePlanner.Exit(cur,dir);Vector3 heading=RoutePlanner.Arrive(cur,dir);ushort best=0;int bestDir=0;float bestAng=35f;ref NetNode nd=ref nm.m_nodes.m_buffer[node];
    for(int i=0;i<8;i++){ushort s2=nd.GetSegment(i);if(s2==0||s2==cur)continue;int lf,lb;byte ways=RoutePlanner.Ways(s2,out lf,out lb);int d2=nm.m_segments.m_buffer[s2].m_startNode==node?0:1;if((ways&(1<<d2))==0)continue;float ang=Vector3.Angle(heading,RoutePlanner.Leave(s2,d2));if(ang<bestAng){bestAng=ang;best=s2;bestDir=d2;}}
    if(best==0)break;Vector3 p0=nm.m_nodes.m_buffer[node].m_position,p1=nm.m_nodes.m_buffer[RoutePlanner.Exit(best,bestDir)].m_position;float len=Math.Max(1f,nm.m_segments.m_buffer[best].m_averageLength);
    if(left<=len){goal=Vector3.Lerp(p0,p1,left/len);return true;}left-=len;cur=best;dir=bestDir;at=p1;}
   goal=at;return distance-left>=300f;} // most of a quarter mile will do
 }
}
