using System;
using System.Collections.Generic;
using UnityEngine;
namespace CitiesStreetRacing {
 // The path the racers will drive between a route's checkpoints, for the Race maker's arrows (v9 2026-10-31; user: "it
 // would be easier to make the arrows pointing to the checkpoint have an option to show DIRECTLY where the other
 // checkpoint is or show the PATH of where the racers will go to get to the next checkpoint, or show both").
 // Laid like a race's own course (CourseBuilder: the shortest roads, the game's pathfinder where those fail) on the
 // simulation thread, then kept as a thinned-out line with each checkpoint's distance along it. A route that changes
 // (its start, facing or a checkpoint) is laid again.
 public sealed class RoutePath {public Vector3[] P;public float[] S,Cp;}
 public static class RoutePreview {
  static readonly Dictionary<long,RoutePath> done=new Dictionary<long,RoutePath>();static readonly HashSet<long> asked=new HashSet<long>();
  static readonly object gate=new object(); // done/asked: the overlay (Unity thread) reads, the simulation thread writes
  static readonly List<KeyValuePair<long,CourseBuilder>> building=new List<KeyValuePair<long,CourseBuilder>>(); // sim thread only
  static volatile bool reset;
  static readonly RoutePath none=new RoutePath{P=new Vector3[0],S=new float[0],Cp=new float[0]};
  // The route's path once it's laid (null meanwhile: it's asked for). Unity thread.
  public static RoutePath Get(Track t){long key=Key(t);RoutePath p;
   lock(gate){if(done.TryGetValue(key,out p))return p;if(asked.Contains(key)||asked.Count>16)return null;asked.Add(key);}
   Track copy=t.Copy();GridSpot g=RaceArt.Grid(t);SimulationManager.instance.AddAction(()=>Begin(key,copy,g));return null;}
  public static void Clear(){lock(gate){done.Clear();asked.Clear();}reset=true;}
  static long Key(Track t){unchecked{long h=t.Id*1000003L+(long)t.Kind*7919L+(t.Rally?17L:0L);h=h*31+Hash(t.Meet);h=h*31+Hash(t.Facing);foreach(Vector3 p in t.Points)h=h*31+Hash(p);return h;}}
  static long Hash(Vector3 v){unchecked{return Mathf.RoundToInt(v.x*4f)*73856093L^Mathf.RoundToInt(v.y*4f)*19349663L^Mathf.RoundToInt(v.z*4f)*83492791L;}}

  // ---- simulation thread ----
  static void Begin(long key,Track t,GridSpot g){
   try{if(t.Points.Count==0||!g.Ok){Store(key,none);return;}
    Vector3 p0=g.Line-g.Along*20f;PathUnit.Position lane;Vector3 travel;if(!CourseBuilder.StartLane(p0,g.Along,out lane,out travel)){Store(key,none);return;}
    bool closed=t.Kind==TrackKind.Circuit;List<Vector3> stops=new List<Vector3>(t.Points),seq=new List<Vector3>(t.Points);if(closed)seq.Add(g.Line);
    CourseBuilder cb=new CourseBuilder(p0,lane,stops,closed,1,seq,"Race maker preview");cb.Quiet=true;cb.Rally=t.Rally;building.Add(new KeyValuePair<long,CourseBuilder>(key,cb));Tick();}
   catch(Exception ex){Debug.LogError("[StreetRacing] Route preview: "+ex);Store(key,none);}}
  // Every simulation frame (CrimeLab): the routes being laid, a few legs a frame.
  internal static void Tick(){
   if(reset){foreach(KeyValuePair<long,CourseBuilder> b in building)b.Value.Abort();building.Clear();reset=false;}
   for(int i=building.Count-1;i>=0;i--){CourseBuilder cb=building[i].Value;
    try{for(int n=0;n<4&&!cb.Done;n++)cb.Step(CarPhysics.StepSeconds/16f);}catch(Exception ex){Debug.LogError("[StreetRacing] Route preview: "+ex);cb.Abort();}
    if(!cb.Done)continue;long key=building[i].Key;building.RemoveAt(i);Store(key,cb.Course.Ready?Thin(cb.Course):none);}}
  // The course's centre line from the start to the finish (a circuit: one lap), keeping a point where the road turns
  // more than 4 degrees, climbs or falls 1.5 m, or every 60 m.
  static RoutePath Thin(RaceCourse k){int end=k.Closed?Math.Min(k.Count,k.LapPoints+1):k.Count;float[] cp=k.Checkpoints;float stop=cp.Length>0?cp[cp.Length-1]:k.S[end-1];
   List<Vector3> p=new List<Vector3>();List<float> s=new List<float>();int kept=-1;
   for(int i=0;i<end&&p.Count<300;i++){bool keep=kept<0||k.S[i]>=stop||i==end-1;
    if(!keep){Vector3 a=k.D[i],b=k.D[kept];a.y=b.y=0f;keep=Vector3.Angle(a,b)>4f||k.S[i]-k.S[kept]>60f||Math.Abs(k.C[i].y-k.C[kept].y)>1.5f;}
    if(keep){p.Add(k.C[i]);s.Add(k.S[i]);kept=i;}if(k.S[i]>=stop)break;}
   return p.Count<2?none:new RoutePath{P=p.ToArray(),S=s.ToArray(),Cp=(float[])cp.Clone()};}
  static void Store(long key,RoutePath p){lock(gate){if(done.Count>64)done.Clear();done[key]=p;asked.Remove(key);}}
 }
}
