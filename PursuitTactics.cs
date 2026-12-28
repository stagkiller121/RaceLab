using System;
using System.Collections.Generic;
using UnityEngine;
namespace CitiesStreetRacing {
 // Pursuit v2 helpers: the suspect's real route ahead (roadblocks and spike strips go where they will actually drive),
 // line of sight for the "police can see you" rule, the PIT spin, and the settings that drive them.
 public static partial class Pursuits {
  public static volatile float SightDistance=PursuitRules.DefaultSight,EvadeSeconds=PursuitRules.DefaultEvade;
  public static volatile bool Spikes=true,Pit=true;public static volatile int SpikeHeat=2,Pits,SpikeHits;
  internal static volatile string[] ChaseLines=new string[0];
  // A point `metres` ahead along the vehicle's current path: lane position, travel direction, usable road half width.
  internal static bool AheadOnPath(ushort vehicle,float metres,out Vector3 position,out Vector3 direction,out float halfWidth){
   // an engine racer: a point along its race course (v10: its game path is stale - roadblocks and spike strips went where it wasn't going)
   if(RaceEngine.AheadOnCourse(vehicle,metres,out position,out direction,out halfWidth))return true;if(RaceEngine.Drives(vehicle))return false;
   position=Vector3.zero;direction=Vector3.forward;halfWidth=4;ref Vehicle v=ref VehicleManager.instance.m_vehicles.m_buffer[vehicle];uint unit=v.m_path;if(unit==0)return false;
   int index=v.m_pathPositionIndex==255?0:v.m_pathPositionIndex>>1;Vector3 previous=v.GetLastFramePosition();float travelled=0;int guard=0;
   PathUnit[] units=PathManager.instance.m_pathUnits.m_buffer;NetManager nm=NetManager.instance;
   while(unit!=0&&guard++<64){PathUnit u=units[unit];
    for(int i=index;i<u.m_positionCount;i++){PathUnit.Position p=u.GetPosition(i);if(p.m_segment==0)continue;ref NetSegment s=ref nm.m_segments.m_buffer[p.m_segment];if(s.Info==null||(s.m_flags&NetSegment.Flags.Created)==0)return false;
     uint lane=PathManager.GetLaneID(p);if(lane==0)continue;Vector3 point,dir;nm.m_lanes.m_buffer[lane].CalculatePositionAndDirection(p.m_offset/255f,out point,out dir);
     travelled+=(point-previous).magnitude;previous=point;
     if(travelled>=metres){dir.y=0;if(dir.sqrMagnitude<.01f)return false;direction=dir.normalized;position=s.GetClosestPosition(point);position.y=point.y;halfWidth=Math.Max(3f,s.Info.m_halfWidth-s.Info.m_pavementWidth);return true;}}
    unit=u.m_nextPathUnit;index=0;}
   return false;
  }
  // No building between the unit and the suspect (eye height).
  static bool ClearLine(Vector3 from,Vector3 to){Vector3 hit;ushort building;return !BuildingManager.instance.RayCast(new ColossalFramework.Math.Segment3(from+Vector3.up*1.5f,to+Vector3.up*1.2f),ItemClass.Service.None,ItemClass.SubService.None,ItemClass.Layer.Default,Building.Flags.Deleted|Building.Flags.Collapsed,out hit,out building);}
  // PIT / shove / lost control: an engine racer spins on its own physics and may catch it (v10: it used to become a wreck,
  // the end of its race; bench "pit": 6 m/s sideways and 7 rad/s spin it round every time, 9 s lost on average, none
  // stuck - 3.5 and 2.2 it shrugged off); any other car is handed to the crash physics with a sideways shove and a spin.
  static void Spin(ushort id,Vehicle.Frame f,float side,bool hard=false){Vector3 right=f.m_rotation*Vector3.right;right.y=0;if(right.sqrMagnitude>.01f)right.Normalize();
   if(RaceEngine.Kick(id,right*side*6f,side*7f))return;RoadDrama.CrashEngine.Start(id,hard);RoadDrama.CrashEngine.Kick(id,right*side*4f,Vector3.up*side*1.6f);}
  // Drive ~650 m away from the units (or straight on when none is near), to a road node; re-planned every 20 s.
  static void Flee(Chase c,Vehicle.Frame f){Vector3 away=Vector3.zero;foreach(Patrol p in c.Cars)if(Live(p.ID,p.Prefab)){Vector3 d=f.m_position-VehicleManager.instance.m_vehicles.m_buffer[p.ID].GetLastFramePosition();d.y=0;if(d.sqrMagnitude>1)away+=d.normalized/Math.Max(1f,d.magnitude/50f);}
   if(away.sqrMagnitude<.01f)away=f.m_velocity.sqrMagnitude>.1f?f.m_velocity:f.m_rotation*Vector3.forward;away.y=0;Vector3 goal;if(Street.FleePoint(f.m_position,away.normalized,out goal))Street.RouteTo(c.Suspect,goal);}
  internal static List<ushort> FollowTargets(){List<ushort> list=new List<ushort>();foreach(Chase c in chases)if(c.Foot==0)list.Add(c.Suspect);return list;}
  static void PublishChaseLines(){List<string> lines=new List<string>();foreach(Chase c in chases){int units=0;foreach(Patrol p in c.Cars)if(Live(p.ID,p.Prefab))units++;
    lines.Add("Car "+c.Suspect+(c.Foot!=0?" (on foot)":"")+" | heat "+c.Heat+" | units "+units+" | "+(c.Seen?"in sight":!c.Met&&Clock-c.Start<c.Grace?"units on their way":"searching "+c.Cooldown.ToString("0")+"/"+PursuitRules.EvadeTime(EvadeSeconds,c.Heat).ToString("0")+" s")+(c.Blown?" | tyres blown":""));}
   ChaseLines=lines.ToArray();}
 }
}
