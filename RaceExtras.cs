using System;
using System.Collections.Generic;
using UnityEngine;
namespace CitiesStreetRacing {
 // v7 (2026-10-31; user: "Now add another 50 cool ideas to the street racing mod that you can think of"): the pieces
 // that belong to no older file.
 // - Pop-ups: NEAR MISS, DRIFT +1,234, BIG AIR, OVERTAKE, FLASH! floating up over the cars near the camera (RaceShow).
 // - Stoplight drags: two cars stopped side by side at a red light, the same way... and they race to a point 250-300 m
 //   on, through the junction.
 // - Speed cameras on each race's fastest straight (RaceEngine flashes them): a fine, and the police may hear sooner.
 // - Signature paint: a racer's car wears its colours while it races (its crew's colour, a shade of its own).
 public struct Popup {public ushort Car;public string Text;public byte Kind;public double At;} // Kind: 0 near miss, 1 drift, 2 air, 3 warning, 4 overtake
 public static class Popups {
  static readonly Popup[] ring=new Popup[32];static int head;
  public static void Add(ushort car,string text,byte kind){if(car==0||RaceEngine.IsCivil(car))return; /* (v15: not over city cars) */lock(ring){ring[head&31]=new Popup{Car=car,Text=text,Kind=kind,At=RaceNews.Now};head++;}}
  public static int Head{get{lock(ring)return head;}}
  public static Popup Get(int i){lock(ring)return ring[i&31];}
 }
 public static partial class Street {
  // ---- stoplight drags ----
  public static volatile float StoplightRate=1f;public static volatile int StoplightDrags; // panel: per 10 minutes (0 off); how many so far
  static float nextStoplight=60f;static int lightCursor=1;
  // Every half second (Tick): when one is due, look through a slice of the city's cars for two waiting side by side at
  // a traffic light, facing the same way (a few thousand a look, so a big city takes a few seconds to go round).
  static void Stoplights(){if(StoplightRate<=0f||!RaceEngine.Enabled||clock<nextStoplight||races.Count>=MaxRaces)return;
   Vehicle[] b=VehicleManager.instance.m_vehicles.m_buffer;
   for(int n=0;n<3000;n++){ushort id=(ushort)lightCursor++;if(lightCursor>=b.Length)lightCursor=1;if(!Waiting(id))continue;
    Vehicle.Frame f=b[id].GetLastFrameData();Vector3 p=f.m_position,fw=f.m_rotation*Vector3.forward;fw.y=0f;if(fw.sqrMagnitude<.01f)continue;fw.Normalize();Vector3 rt=new Vector3(fw.z,0f,-fw.x);
    if(!AtLights(p,fw))continue;
    foreach(ushort o in Nearby(p,8f)){if(o==id||!Waiting(o))continue;Vehicle.Frame g=b[o].GetLastFrameData();Vector3 d=g.m_position-p,ofw=g.m_rotation*Vector3.forward;ofw.y=0f;
     if(Math.Abs(d.y)>1.5f||ofw.sqrMagnitude<.01f||Vector3.Dot(ofw.normalized,fw)<.95f)continue;float side=Math.Abs(Vector3.Dot(d,rt)),along=Math.Abs(Vector3.Dot(d,fw));if(side<2.4f||side>5f||along>3.5f)continue;
     nextStoplight=clock+StreetRules.Interval(StoplightRate/10f*(Meetups.NightTime?1f:.5f),SimulationManager.instance.m_randomizer.Int32(1,9999)/10000f); // half as often by day
     if(!StoplightDrag(id,o,p,g.m_position,fw))nextStoplight=clock+20f;return;}}}
  // Bridge: look for a stoplight drag at once.
  internal static void StoplightNow(){nextStoplight=0f;}
  // A car the player allows, standing still in traffic (not parked, not racing, not chased, no one else's).
  static bool Waiting(ushort id){ref Vehicle v=ref VehicleManager.instance.m_vehicles.m_buffer[id];
   if(v.Info==null||(v.m_flags&(Vehicle.Flags.Created|Vehicle.Flags.Spawned|Vehicle.Flags.Stopped|Vehicle.Flags.Parking))!=(Vehicle.Flags.Created|Vehicle.Flags.Spawned))return false;
   if(!Assets.Eligible(v.Info)||Assets.Chance(v.Info.name)==0||v.GetLastFrameVelocity().sqrMagnitude>.04f||IsRacer(id)||Pursuits.IsSuspect(id)||RoadDrama.CrashEngine.Owns(id)||reserved[id]||Reserved(id)||PlayerLife.IsHomeCar(id))return false;
   uint c=v.Info.m_vehicleAI.GetOwnerID(id,ref v).Citizen;if(c==0||CitizenManager.instance.m_citizens.m_buffer[c].Dead)return false;float until;return !(cooldown.TryGetValue(c,out until)&&until>clock);}
  // A junction with traffic lights just ahead (within 30 m, roughly in line with the car).
  static bool AtLights(Vector3 p,Vector3 fw){NetManager nm=NetManager.instance;Vector3 c=p+fw*12f,rt=new Vector3(fw.z,0f,-fw.x);int x=Mathf.Clamp((int)(c.x/64f+135f),0,269),z=Mathf.Clamp((int)(c.z/64f+135f),0,269);
   for(int gz=Math.Max(0,z-1);gz<=Math.Min(269,z+1);gz++)for(int gx=Math.Max(0,x-1);gx<=Math.Min(269,x+1);gx++){ushort n=nm.m_nodeGrid[gz*270+gx];int guard=0;
    while(n!=0&&guard++<4096){ref NetNode nd=ref nm.m_nodes.m_buffer[n];if((nd.m_flags&NetNode.Flags.TrafficLights)!=0){Vector3 d=nd.m_position-p;d.y=0f;float a=Vector3.Dot(d,fw);if(a>0f&&a<30f&&Math.Abs(Vector3.Dot(d,rt))<14f)return true;}n=nd.m_nextGridNode;}}
   return false;}
  // The two race to a point 250-300 m on along the road ahead. The course is laid at once on the shortest roads (no
  // waiting on the pathfinder: the light is about to change).
  static bool StoplightDrag(ushort a,ushort b,Vector3 pa,Vector3 pb,Vector3 fw){Vector3 mid=(pa+pb)*.5f,p0=mid-fw*12f;PathUnit.Position lane;Vector3 travel;
   if(!CourseBuilder.StartLane(p0,fw,out lane,out travel)||Vector3.Dot(travel,fw)<.5f)return false;
   Vector3 goal;if(!DragPoint(lane.m_segment,mid,fw,250f+SimulationManager.instance.m_randomizer.Int32(51u),out goal))return false;
   List<Vector3> seq=new List<Vector3>{goal};CourseBuilder cb=new CourseBuilder(p0,lane,new List<Vector3>{goal},false,1,seq,"Stoplight drag");
   for(int i=0;i<6&&!cb.Done;i++)cb.Step(0f);if(!cb.Done||!cb.Course.Ready){cb.Abort();return false;}
   if(!BeginTrackRace(new List<ushort>{a,b},seq,0,1,"Stoplight drag",true,0,cb.Course,HeatFormat.Stoplight))return false;
   StoplightDrags++;RaceNews.Add(a,b,NewsKind.Stoplight);StreetNews.Post(StreetNews.Witness,"Two cars just took off from the lights "+StreetNews.Place(a)+" like it's a drag strip! #streetracing",a);return true;}

  // ---- speed cameras ----
  static Sprint RaceOf(ushort car){foreach(Sprint r in races)foreach(Racer c in r.Cars)if(c.Car==car)return r;return null;}
  // The camera on the fastest straight caught a racer: a fine; half the time the police are told of the race sooner.
  internal static void SpeedCamera(ushort car,float speed){Sprint r=RaceOf(car);if(r==null)return;int kmh=(int)(speed*3.6f);RaceNews.Add(car,0,NewsKind.SpeedCamera,kmh);Popups.Add(car,"FLASH! "+kmh+" km/h",3);League.Fine(car,250);
   if(!r.NoPolice&&!r.Chased&&SimulationManager.instance.m_randomizer.Int32(2u)==0&&r.ReportAt>clock+8f)r.ReportAt=clock+8f;}
  // Where the speed cameras of the races now running stand (and the way they face), for the visuals.
  public static volatile Vector3[] Cameras=new Vector3[0],CameraFaces=new Vector3[0];
  static void PublishCameras(){List<Vector3> at=new List<Vector3>(),face=new List<Vector3>();foreach(Sprint r in races)if(r.Course!=null&&r.Course.CameraAt!=Vector3.zero&&RaceEngine.SpeedCameras){at.Add(r.Course.CameraAt);face.Add(r.Course.CameraFace);}Cameras=at.ToArray();CameraFaces=face.ToArray();}

  // ---- signature paint ----
  public static volatile bool SignaturePaint=true; // panel switch
  public static readonly Color[] Paint=new Color[65536];public static readonly bool[] PaintOn=new bool[65536];
  static void Wear(Racer c){Profile p=League.ProfileOf(c.Car);if(p==null)return;Paint[c.Car]=League.Colour(p);PaintOn[c.Car]=true;}
  // Harmony postfix on PassengerCarAI.GetColor (the normal view only: info views keep their colours).
  public static void PaintColor(ushort vehicleID,InfoManager.InfoMode infoMode,ref Color __result){if(infoMode==InfoManager.InfoMode.None&&PaintOn[vehicleID]&&(SignaturePaint||GarageDrive.On&&GarageDrive.Painted&&PlayerDrive.Car==vehicleID))__result=Paint[vehicleID];}
 }
}
