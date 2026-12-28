using System;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;
namespace CityDrama {
 public static class PedestrianRoutes {
  sealed class Route {internal Vector3 Target;internal float Refresh;internal uint Path;internal int Index;internal readonly List<Vector3> Points=new List<Vector3>();}
  static readonly CitiesStreetRacing.ById<Route> routes=new CitiesStreetRacing.ById<Route>();
  static readonly MethodInfo start=typeof(CitizenAI).GetMethod("StartPathFind",BindingFlags.Instance|BindingFlags.NonPublic,null,new Type[]{typeof(ushort),typeof(CitizenInstance).MakeByRefType(),typeof(Vector3),typeof(Vector3),typeof(VehicleInfo),typeof(bool),typeof(bool)},null);
  public static void Reset(){routes.Clear();}
  public static void Remove(ushort id){routes.Remove(id);}
  public static bool Waypoint(ushort id,ref CitizenInstance d,Vector3 position,Vector3 target,float clock,out Vector3 point){point=target;if(start==null||d.Info==null)return false;Route r;if(!routes.TryGetValue(id,out r)){r=new Route();routes[id]=r;}
   if(clock>=r.Refresh&&(r.Points.Count==0||(target-r.Target).sqrMagnitude>225||r.Index>=r.Points.Count)){r.Refresh=clock+4+(id%7)*.1f;r.Target=target;r.Points.Clear();r.Index=0;object[] args={id,d,position,target,null,false,false};bool ok=(bool)start.Invoke(d.Info.m_citizenAI,args);d=(CitizenInstance)args[1];r.Path=ok?d.m_path:0;d.m_flags&=~CitizenInstance.Flags.WaitingPath;}
   if(r.Path!=0&&r.Points.Count==0){ref PathUnit unit=ref PathManager.instance.m_pathUnits.m_buffer[r.Path];if((unit.m_pathFindFlags&8)!=0){d.m_flags&=~CitizenInstance.Flags.WaitingPath;r.Path=0;return false;}if((unit.m_pathFindFlags&4)==0)return false;uint path=r.Path;int guard=0;while(path!=0&&guard++<1024){ref PathUnit u=ref PathManager.instance.m_pathUnits.m_buffer[path];for(int i=0;i<u.m_positionCount;i++){PathUnit.Position p;if(u.GetPosition(i,out p))r.Points.Add(PathManager.CalculatePosition(p));}path=u.m_nextPathUnit;}d.m_flags&=~CitizenInstance.Flags.WaitingPath;}
   while(r.Index<r.Points.Count&&(r.Points[r.Index]-position).sqrMagnitude<9)r.Index++;if(r.Index<r.Points.Count){point=r.Points[r.Index];return true;}return false;}
  public static float Ground(Vector3 p,float reference){float height=TerrainManager.instance.SampleDetailHeight(p);NetManager nm=NetManager.instance;int x=Mathf.Clamp((int)(p.x/64+135),0,269),z=Mathf.Clamp((int)(p.z/64+135),0,269);for(int dz=-1;dz<=1;dz++)for(int dx=-1;dx<=1;dx++){int a=x+dx,b=z+dz;if(a<0||b<0||a>269||b>269)continue;ushort id=nm.m_segmentGrid[b*270+a];int guard=0;while(id!=0&&guard++<32768){ref NetSegment s=ref nm.m_segments.m_buffer[id];id=s.m_nextGridSegment;if(s.Info==null||(s.m_flags&NetSegment.Flags.Created)==0)continue;Vector3 c=s.GetClosestPosition(p);Vector3 delta=c-p;delta.y=0;if(delta.sqrMagnitude<(s.Info.m_halfWidth+2)*(s.Info.m_halfWidth+2)&&Math.Abs(c.y-reference)<Math.Abs(height-reference)&&Math.Abs(c.y-reference)<5)height=c.y;}}return height;}
 }
}
