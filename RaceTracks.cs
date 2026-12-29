using System;
using System.Collections.Generic;
using System.IO;
using ColossalFramework.Math;
using ICities;
using UnityEngine;
namespace CitiesStreetRacing {
 // Player-made race routes (v6, 2026-10-30, user: "an editor to the panel to allow players to choose where the car
 // meets can be and what path or routes for their races they can choose").
 //  - Route: a race meet (green flag) and checkpoints. "Finish" makes it a sprint ending at the last checkpoint;
 //    clicking the green flag again makes it a circuit (laps back through the meet's start line).
 //  - Radius race: a circle on the map. Each race through it gets a fresh random route on its roads; when a race
 //    meet (any route's green flag) is inside the circle it may be a circuit.
 // Points snap to the nearest drivable road (dirt roads included). Saved with the city.
 public enum TrackKind {Sprint,Circuit,Radius}
 // How the racers stand on the grid (MeetRules.Slot): rows across the road, pairs, an F1-style staggered grid, one
 // behind the other, or an arrowhead (1, 2, 3 ...).
 public enum GridFormation {SideBySide,TwoByTwo,Staggered,SingleFile,Arrowhead}
 public sealed class Track {
  public int Id;public string Name="";public TrackKind Kind;public int Laps=2;public Vector3 Meet;public readonly List<Vector3> Points=new List<Vector3>();public Vector3 Center;public float Radius;
  // the way the grid faces (along the road at the green flag; zero: towards the first checkpoint) and its formation
  public Vector3 Facing;public GridFormation Formation=GridFormation.Staggered;
  public TrackPlay Play=new TrackPlay(); // v28: what it is raced as, and by whom
  public bool Rally; // v12: a rally - the course takes dirt roads first between its checkpoints
  internal Track Copy(){Track t=new Track{Id=Id,Name=Name,Kind=Kind,Laps=Laps,Meet=Meet,Center=Center,Radius=Radius,Facing=Facing,Formation=Formation,Rally=Rally,Play=Play.Copy()};t.Points.AddRange(Points);return t;}
 }
 public static class TrackRules {
  // v31: a route as lines from above, for its picture on a card.
  public static Vector2[][] Lines(Track t){List<Vector2> l=new List<Vector2>();if(t.Kind==TrackKind.Radius){for(int i=0;i<=40;i++){float a=i*Mathf.PI/20f;l.Add(new Vector2(t.Center.x+Mathf.Sin(a)*t.Radius,t.Center.z+Mathf.Cos(a)*t.Radius));}}else{l.Add(new Vector2(t.Meet.x,t.Meet.z));foreach(Vector3 p in t.Points)l.Add(new Vector2(p.x,p.z));if(t.Kind==TrackKind.Circuit)l.Add(l[0]);}return new[]{l.ToArray()};}
  public const float CheckpointReach=32f,SnapRange=60f,MinRadius=150f,MaxRadius=2500f,CloseLoop=30f,CircuitChance=.5f;
  public const int MinPoints=1,MaxPoints=40,RandomMin=4,RandomMax=7;
  // The order racers drive through: the checkpoints, and for a circuit the start line again, lap after lap.
  public static List<Vector3> Sequence(TrackKind kind,Vector3 meet,IList<Vector3> points,int laps){
   List<Vector3> seq=new List<Vector3>();if(points.Count==0)return seq;
   if(kind==TrackKind.Circuit){for(int l=0;l<Math.Max(1,laps);l++){seq.AddRange(points);seq.Add(meet);}}else seq.AddRange(points);
   return seq;}
  // Progress for standings: finished racers by finishing order first, then by checkpoints passed, then closest to the next one.
  public static double Progress(int next,float toNext,int finishOrder){return finishOrder>0?1e12-finishOrder:next*1e5-Math.Min(toNext,99999f);} // double: finishing places must stay apart
  public static string Ordinal(int n){int t=n%100;if(t>=11&&t<=13)return n+"th";switch(n%10){case 1:return n+"st";case 2:return n+"nd";case 3:return n+"rd";default:return n+"th";}}
 }
 public static class Tracks {
  static volatile Track[] all=new Track[0];static int nextId=1;
  public static volatile bool UseForMeets=true;
  public static Track[] All{get{return all;}}
  public static Track Find(int id){foreach(Track t in all)if(t.Id==id)return t;return null;}
  // Changes replace the whole array (the simulation thread reads it without locks).
  public static void Add(Track t){t.Id=nextId++;if(t.Name.Length==0)t.Name=(t.Kind==TrackKind.Radius?"Radius race ":t.Kind==TrackKind.Circuit?"Circuit ":"Sprint ")+t.Id;List<Track> l=new List<Track>(all);l.Add(t);all=l.ToArray();}
  public static void Remove(int id){List<Track> l=new List<Track>(all);l.RemoveAll(t=>t.Id==id);all=l.ToArray();}
  public static void Replace(Track t){List<Track> l=new List<Track>(all);int i=l.FindIndex(x=>x.Id==t.Id);if(i>=0)l[i]=t;all=l.ToArray();}
  public static void Clear(){all=new Track[0];nextId=1;}

  // ---- roads ----
  // Nearest drivable road (car lanes) to p within range: position on the road centre line, travel direction, half width.
  public static bool Snap(Vector3 p,float range,out Vector3 at,out Vector3 dir,out float half,out ushort segment){
   at=p;dir=Vector3.forward;half=4;segment=0;NetManager nm=NetManager.instance;float best=range*range;
   int x0=Mathf.Clamp((int)((p.x-range)/64+135),0,269),x1=Mathf.Clamp((int)((p.x+range)/64+135),0,269),z0=Mathf.Clamp((int)((p.z-range)/64+135),0,269),z1=Mathf.Clamp((int)((p.z+range)/64+135),0,269);
   for(int z=z0;z<=z1;z++)for(int x=x0;x<=x1;x++){ushort id=nm.m_segmentGrid[z*270+x];int guard=0;
    while(id!=0&&guard++<65536){ref NetSegment s=ref nm.m_segments.m_buffer[id];ushort current=id;id=s.m_nextGridSegment;
     if(!Drivable(ref s))continue;Vector3 pos,d;s.GetClosestPositionAndDirection(p,out pos,out d);float dist=(pos-p).sqrMagnitude;
     if(dist<best){best=dist;at=pos;dir=d;half=Math.Max(3f,s.Info.m_halfWidth-s.Info.m_pavementWidth);segment=current;}}}
   dir.y=0;if(dir.sqrMagnitude>.0001f)dir.Normalize();else dir=Vector3.forward;
   return segment!=0;}
  internal static bool Drivable(ref NetSegment s){return (s.m_flags&NetSegment.Flags.Created)!=0&&s.Info!=null&&s.Info.m_class!=null&&s.Info.m_class.m_service==ItemClass.Service.Road&&(s.Info.m_vehicleTypes&VehicleInfo.VehicleType.Car)!=0;}

  // ---- radius races ----
  // A fresh random route inside the circle: 4-7 checkpoints on road nodes 120-450 m apart, spread out, not doubling back
  // onto earlier ones. Start: a race meet inside the circle, else a road near the centre.
  internal static bool RandomRoute(Track area,ref Randomizer rng,out Vector3 meet,out List<Vector3> points,out bool circuit){
   points=new List<Vector3>();circuit=false;meet=Vector3.zero;
   List<Vector3> nodes=new List<Vector3>();NetManager nm=NetManager.instance;float r=area.Radius;Vector3 c=area.Center;
   int x0=Mathf.Clamp((int)((c.x-r)/64+135),0,269),x1=Mathf.Clamp((int)((c.x+r)/64+135),0,269),z0=Mathf.Clamp((int)((c.z-r)/64+135),0,269),z1=Mathf.Clamp((int)((c.z+r)/64+135),0,269);
   for(int z=z0;z<=z1;z++)for(int x=x0;x<=x1;x++){ushort id=nm.m_nodeGrid[z*270+x];int guard=0;
    while(id!=0&&guard++<65536){ref NetNode n=ref nm.m_nodes.m_buffer[id];id=n.m_nextGridNode;
     if((n.m_flags&NetNode.Flags.Created)==0||n.Info==null||n.Info.m_class==null||n.Info.m_class.m_service!=ItemClass.Service.Road||(n.Info.m_vehicleTypes&VehicleInfo.VehicleType.Car)==0)continue;
     Vector3 d=n.m_position-c;d.y=0;if(d.sqrMagnitude<=r*r&&nodes.Count<4000)nodes.Add(n.m_position);}}
   if(nodes.Count<3)return false;
   // the start: a meet flag inside the circle, else the road node nearest the centre
   bool meetInside=false;foreach(Track t in All){if(t.Kind==TrackKind.Radius)continue;Vector3 d=t.Meet-c;d.y=0;if(d.sqrMagnitude<=r*r){meet=t.Meet;meetInside=true;break;}}
   if(!meetInside){float best=float.MaxValue;foreach(Vector3 n in nodes){Vector3 d=n-c;d.y=0;if(d.sqrMagnitude<best){best=d.sqrMagnitude;meet=n;}}}
   int want=TrackRules.RandomMin+rng.Int32((uint)(TrackRules.RandomMax-TrackRules.RandomMin+1));Vector3 at=meet,heading=Vector3.zero;
   float step=Mathf.Clamp(r*.45f,120f,450f);
   for(int k=0;k<want;k++){Vector3 pick=Vector3.zero;float bestScore=float.MinValue;
    for(int tries=0;tries<40;tries++){Vector3 n=nodes[rng.Int32((uint)nodes.Count)];Vector3 d=n-at;d.y=0;float dist=d.magnitude;if(dist<step*.5f||dist>step*1.8f)continue;
     bool crowded=(n-meet).sqrMagnitude<80f*80f&&k<want-1;foreach(Vector3 p in points)if((p-n).sqrMagnitude<90f*90f){crowded=true;break;}if(crowded)continue;
     float turn=heading==Vector3.zero?0f:Vector3.Dot(heading,d/dist);float score=-Math.Abs(dist-step)/step+(turn>-.3f?.5f:-1f)+rng.Int32(1000u)/2000f;
     if(score>bestScore){bestScore=score;pick=n;}}
    if(pick==Vector3.zero)break;heading=pick-at;heading.y=0;heading.Normalize();points.Add(pick);at=pick;}
   if(points.Count<2)return false;
   circuit=meetInside&&rng.Int32(1000u)<TrackRules.CircuitChance*1000f;
   return true;}

  // ---- save with the city ----
  internal static byte[] Write(){using(MemoryStream s=new MemoryStream())using(BinaryWriter w=new BinaryWriter(s)){Track[] list=all;w.Write(3);w.Write(UseForMeets);w.Write(list.Length);
    foreach(Track t in list){w.Write(t.Id);w.Write(t.Name??"");w.Write((int)t.Kind);w.Write(t.Laps);V(w,t.Meet);V(w,t.Center);w.Write(t.Radius);w.Write(t.Points.Count);foreach(Vector3 p in t.Points)V(w,p);w.Write(t.Facing.x);w.Write(t.Facing.z);w.Write((int)t.Formation);w.Write(t.Rally);}TrackPlay.Write(w,list);
    return s.ToArray();}}
  internal static byte[] Pending;
  internal static void Restore(){byte[] bytes=Pending;Pending=null;Clear();if(bytes==null||bytes.Length==0)return;
   try{using(BinaryReader r=new BinaryReader(new MemoryStream(bytes))){int version=r.ReadInt32();if(version<1||version>3)return;UseForMeets=r.ReadBoolean();int n=r.ReadInt32();if(n<0||n>500)throw new InvalidDataException("track count");List<Track> l=new List<Track>();
     for(int i=0;i<n;i++){Track t=new Track{Id=r.ReadInt32(),Name=r.ReadString(),Kind=(TrackKind)Mathf.Clamp(r.ReadInt32(),0,2),Laps=Mathf.Clamp(r.ReadInt32(),1,10)};t.Meet=V(r);t.Center=V(r);t.Radius=Mathf.Clamp(r.ReadSingle(),0,TrackRules.MaxRadius);int m=r.ReadInt32();if(m<0||m>TrackRules.MaxPoints)throw new InvalidDataException("checkpoints");for(int k=0;k<m;k++)t.Points.Add(V(r));
      if(version>=2){Vector3 f=new Vector3(r.ReadSingle(),0f,r.ReadSingle());t.Facing=f.sqrMagnitude>.25f&&f.sqrMagnitude<4f?f.normalized:Vector3.zero;t.Formation=(GridFormation)Mathf.Clamp(r.ReadInt32(),0,4);}else t.Formation=GridFormation.SideBySide; // routes from before: as they always lined up
      if(version>=3)t.Rally=r.ReadBoolean(); // v12
      l.Add(t);nextId=Math.Max(nextId,t.Id+1);}
     Track[] got=l.ToArray();TrackPlay.Read(r,got);all=got;}}
   catch(Exception ex){Debug.LogError("[StreetRacing] Race routes restore: "+ex.Message);Clear();}}
  static void V(BinaryWriter w,Vector3 v){w.Write(v.x);w.Write(v.y);w.Write(v.z);}
  static Vector3 V(BinaryReader r){Vector3 v=new Vector3(r.ReadSingle(),r.ReadSingle(),r.ReadSingle());if(float.IsNaN(v.x)||float.IsNaN(v.y)||float.IsNaN(v.z)||float.IsInfinity(v.x)||float.IsInfinity(v.z))throw new InvalidDataException("point");return v;}
 }
 public sealed class TrackSave:SerializableDataExtensionBase {
  public override void OnSaveData(){if(TwoCopies.Down||Tracks.Pending!=null)return;try{serializableDataManager.SaveData("StreetRacing.Tracks.v1",Tracks.Write());}catch(Exception ex){Debug.LogError("[StreetRacing] Race routes save: "+ex);}}
  public override void OnLoadData(){Tracks.Pending=serializableDataManager.LoadData("StreetRacing.Tracks.v1");}
 }
}
