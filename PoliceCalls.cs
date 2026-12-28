using System;
using System.Collections.Generic;
using UnityEngine;
namespace CitiesStreetRacing {
 // Who calls the police on a race (v11, 2026-10-31; user: "add an option where you either make the chances of the cops
 // being called on a race be either custom by the player or it could be based on how high the population is in that
 // area, noise, and amount of traffic for that factor"). The player's own chance, or the area's - sampled at eight points
 // along the race's course (at its cars and its goal for a street race):
 //  - people: everyone living, working and visiting in the buildings within 200 m (1200 people counts as all of it);
 //  - noise: the city's noise map within 100 m (100 is as loud as it gets) - the racers' own noise adds to it;
 //  - traffic: how full the roads within 60 m are (the game's traffic density, 0-100%).
 // PoliceCallRules.Chance turns them into the chance (5% floor, up to +45/+25/+25, a fifth less at night, 2-95%).
 public static partial class Street {
  public static volatile int ReportMode; // panel: 0 the player's chance (ReportChance), 1 from the area
  public static volatile string LastArea="",CameraArea=""; // the last race's area chance and why; the camera spot's (panel)
  public const float AreaRadius=200f,AreaPeople=1200f,AreaNoise=100f,AreaRoads=60f;
  // A race's chance of a call: the player's, or the area's along it.
  internal static int CallChance(Sprint s){if(ReportMode==0)return ReportChance;List<Vector3> pts=new List<Vector3>();
   RaceCourse k=s.Course;if(k!=null&&k.Ready&&k.Count>8){float len=Math.Min(k.FinishAt,k.S[k.Count-1]);for(int i=0;i<8;i++)pts.Add(k.C[k.At(0,len*(i+.5f)/8f)]);}
   else{foreach(Racer r in s.Cars)if(pts.Count<5)pts.Add(r.Last);if(s.Goal!=Vector3.zero)pts.Add(s.Goal);}
   float people,noise,traffic;int chance=AreaChance(pts,out people,out noise,out traffic);LastArea=Describe(chance,people,noise,traffic);Debug.Log("[StreetRacing] Police call chance from the area: "+LastArea);return chance;}
  // The area's chance over these points (the averages of each, for the panel).
  internal static int AreaChance(List<Vector3> pts,out float people,out float noise,out float traffic){people=noise=traffic=0f;if(pts.Count==0)return ReportChance;
   foreach(Vector3 p in pts){people+=PeopleNear(p,AreaRadius);int n;ImmaterialResourceManager.instance.CheckLocalResource(ImmaterialResourceManager.Resource.NoisePollution,p,100f,out n);noise+=n;traffic+=TrafficNear(p,AreaRoads);}
   people/=pts.Count;noise/=pts.Count;traffic/=pts.Count;
   return PoliceCallRules.Chance(people/AreaPeople,noise/AreaNoise,traffic/100f,SimulationManager.instance.m_isNightTime);}
  static string Describe(int chance,float people,float noise,float traffic){return chance+"% ("+(int)people+" people about, noise "+(int)noise+", roads "+(int)traffic+"% full"+(SimulationManager.instance.m_isNightTime?", night":"")+")";}
  // Everyone in the buildings within `radius` (their own count: residents at home buildings, workers and visitors at the rest).
  internal static float PeopleNear(Vector3 p,float radius){BuildingManager bm=BuildingManager.instance;float n=0f,r2=radius*radius;int x0=Cell(p.x-radius),x1=Cell(p.x+radius),z0=Cell(p.z-radius),z1=Cell(p.z+radius);
   for(int z=z0;z<=z1;z++)for(int x=x0;x<=x1;x++){ushort i=bm.m_buildingGrid[z*270+x];int guard=0;
    while(i!=0&&guard++<49152){ref Building b=ref bm.m_buildings.m_buffer[i];if((b.m_flags&(Building.Flags.Created|Building.Flags.Deleted))==Building.Flags.Created){Vector3 d=b.m_position-p;d.y=0f;if(d.sqrMagnitude<r2)n+=b.m_citizenCount;}i=b.m_nextGridBuilding;}}
   return n;}
  // How full the roads within `radius` are (their traffic density, 0-100, averaged).
  static float TrafficNear(Vector3 p,float radius){NetManager nm=NetManager.instance;float sum=0f;int n=0,x0=Cell(p.x-radius-100f),x1=Cell(p.x+radius+100f),z0=Cell(p.z-radius-100f),z1=Cell(p.z+radius+100f);
   for(int z=z0;z<=z1;z++)for(int x=x0;x<=x1;x++){ushort i=nm.m_segmentGrid[z*270+x];int guard=0;
    while(i!=0&&guard++<36864){ref NetSegment s=ref nm.m_segments.m_buffer[i];i=s.m_nextGridSegment;if((s.m_flags&NetSegment.Flags.Created)==0||s.Info==null||!(s.Info.m_netAI is RoadBaseAI))continue;
     Vector3 d=s.m_middlePosition-p;d.y=0f;float reach=radius+s.m_averageLength*.5f;if(d.sqrMagnitude>reach*reach)continue;sum+=s.m_trafficDensity;n++;}}
   return n>0?sum/n:0f;}
  static int Cell(float v){return Mathf.Clamp((int)(v/64f+135f),0,269);}
  // The panel's "check the area under the camera" (the simulation thread reads the city).
  internal static void CheckCamera(){SimulationManager.instance.AddAction(delegate{Vector3 p=SimulationManager.instance.m_simulationView.m_position;float a,b,c;int ch=AreaChance(new List<Vector3>{p},out a,out b,out c);CameraArea="Under the camera: "+Describe(ch,a,b,c);});}
 }
}
