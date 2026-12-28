using System;
using System.Collections.Generic;
using UnityEngine;
namespace CitiesStreetRacing {
 // Branching routes (v13, 2026-11-01; user: "add an improvement to the AI where they can take multiple routes depending
 // on the path. For instance: I place a checkpoint just before there's a road that splits 3 different ways and they all
 // lead back to the original street, so they can all take random ways to it").
 // While a race's course is built (CourseBuilder), each leg between two checkpoints is planned on the shortest roads
 // (RoutePlanner) and then planned again with the roads already taken made dearer (Penalty): a leg where another way
 // round is about as short and comes back to the same road (the same lane, the same way, at the checkpoint) gets it as
 // an alternative - up to three for each leg. The race's course stays the main one; each alternative is laid as a course
 // of its own (the main course with that leg swapped), and every racer picks one of them at the flare (Pick: at random,
 // the shorter ways a little likelier). On a circuit a racer picks again at every lap (Lap).
 // Where a racer is on its way round is mapped onto the main course (RaceCourse.ToMain: piecewise by the legs), so the
 // places, the checkpoints, the gaps and the finish all compare (RaceEngine.Progress).
 public static class RaceBranches {
  public static volatile bool Enabled=true;public static volatile int Built,Taken; // panel; numbers for the panel and the log
  public const int MaxAlternatives=3,MaxVariants=8;
  public const float Penalty=2.2f,LongerBy=1.3f,LongerPlus=60f,Shared=.75f;
  // A racer's way round at the flare: the main course or one of its alternatives (u: a random number 0-1).
  internal static RaceCourse Pick(RaceCourse main,float u,RacerStats s){RaceCourse[] b=main!=null?main.Branches:null;if(!Enabled||b==null||b.Length==0)return main;
   float total=1f;float[] w=new float[b.Length];for(int i=0;i<b.Length;i++){float r=main.LapLength/Math.Max(1f,b[i].LapLength);w[i]=Mathf.Clamp(r*r,.35f,1.2f);total+=w[i];}
   float x=u*total;if(x<1f)return main;x-=1f;for(int i=0;i<b.Length;i++){if(x<w[i]){Taken++;return b[i];}x-=w[i];}return b[b.Length-1];}
  // The alternatives for one leg: planned again with the roads of every way found so far made Penalty times dearer
  // (the first and the last road stay as they are: every way starts and ends there). A way counts when it ends on the
  // same lane as the main one, isn't more than 30% (+60 m) longer, and shares no more than 75% of its length with any
  // way already found.
  internal static List<List<PathUnit.Position>> Alternatives(PathUnit.Position from,Vector3 target,List<PathUnit.Position> main,float mainLength,bool rally){
   List<List<PathUnit.Position>> found=new List<List<PathUnit.Position>>();if(main==null||main.Count<3)return found;
   PathUnit.Position goal=main[main.Count-1];Dictionary<ushort,float> pen=new Dictionary<ushort,float>();List<List<PathUnit.Position>> all=new List<List<PathUnit.Position>>{main};
   Mark(pen,main);
   for(int attempt=0;attempt<MaxAlternatives+1&&found.Count<MaxAlternatives;attempt++){List<PathUnit.Position> lanes;float len;int roads;
    if(!RoutePlanner.Plan(from,goal,target,out lanes,out len,out roads,rally,pen)||lanes==null||lanes.Count<2)break;
    PathUnit.Position last=lanes[lanes.Count-1];Mark(pen,lanes);
    if(last.m_segment!=goal.m_segment||last.m_offset!=goal.m_offset)continue; // not back on the same road the same way
    if(len>mainLength*LongerBy+LongerPlus)break; // (the rest only get longer)
    bool same=false;foreach(List<PathUnit.Position> o in all)if(Overlap(lanes,o)>Shared){same=true;break;}if(same)continue;
    found.Add(lanes);all.Add(lanes);}
   return found;}
  static void Mark(Dictionary<ushort,float> pen,List<PathUnit.Position> lanes){for(int i=1;i<lanes.Count-1;i++){ushort s=lanes[i].m_segment;float p;pen[s]=(pen.TryGetValue(s,out p)?p:1f)*Penalty;}}
  // The share of a's length (by road length) on roads b also uses.
  static float Overlap(List<PathUnit.Position> a,List<PathUnit.Position> b){HashSet<ushort> bs=new HashSet<ushort>();foreach(PathUnit.Position p in b)bs.Add(p.m_segment);NetSegment[] segs=NetManager.instance.m_segments.m_buffer;float tot=0f,sh=0f;
   for(int i=1;i<a.Count-1;i++){float l=segs[a[i].m_segment].m_averageLength;tot+=l;if(bs.Contains(a[i].m_segment))sh+=l;}return tot<=1f?1f:sh/tot;}
  // Which combinations of the legs' ways to lay as courses: every single swap first (one leg on another way), then
  // mixes of two or more, up to MaxVariants in all (picked at random past that). choice[leg] = -1 the main way, else
  // the alternative's index.
  internal static List<int[]> Combos(int[] counts,System.Random rng){List<int[]> list=new List<int[]>();int legs=counts.Length;
   for(int l=0;l<legs;l++)for(int a=0;a<counts[l]&&list.Count<MaxVariants;a++){int[] c=new int[legs];for(int q=0;q<legs;q++)c[q]=-1;c[l]=a;list.Add(c);}
   int with=0;for(int l=0;l<legs;l++)if(counts[l]>0)with++;
   for(int guard=0;guard<40&&with>=2&&list.Count<MaxVariants;guard++){int[] c=new int[legs];int n=0;for(int l=0;l<legs;l++){c[l]=counts[l]>0&&rng.Next(2)==0?rng.Next(counts[l]):-1;if(c[l]>=0)n++;}
    if(n<2)continue;bool dup=false;foreach(int[] o in list){bool eq=true;for(int l=0;l<legs;l++)if(o[l]!=c[l]){eq=false;break;}if(eq){dup=true;break;}}if(!dup)list.Add(c);}
   return list;}
  // The map from a way round onto the main course: the distance at each leg's end on both (knots), and the laps' lengths.
  public static void Map(RaceCourse variant,RaceCourse main,List<int> vEnds,List<int> mEnds){
   int n=Math.Min(vEnds.Count,mEnds.Count);List<float> vs=new List<float>{0f},ms=new List<float>{0f};
   for(int i=0;i<n;i++){int vi=Mathf.Clamp(vEnds[i],0,variant.LapPoints-1),mi=Mathf.Clamp(mEnds[i],0,main.LapPoints-1);float a=variant.S[vi],b=main.S[mi];if(a>vs[vs.Count-1]+1f&&b>ms[ms.Count-1]+1f){vs.Add(a);ms.Add(b);}}
   if(variant.Closed&&main.Closed){vs.Add(variant.LapLength);ms.Add(main.LapLength);}
   variant.KnotS=vs.ToArray();variant.KnotMain=ms.ToArray();variant.MainLap=main.LapLength;}
  // A circuit racer at the start of a new lap may take another way round this lap (not with the police on it: their
  // chase runs on its course). True when it changed: the caller moves it onto the new course.
  internal static RaceCourse Lap(RaceCourse now,RaceCourse main,float u,RacerStats s){if(!Enabled||main==null||main.Branches==null||main.Branches.Length==0||!main.Closed)return now;return Pick(main,u,s);}
 }
 public sealed partial class RaceCourse {
  // v13 branching routes: a race's other ways round (on its main course), and for a way round, its map onto the main
  // course (knots: distance on this one, on the main one; the main course's lap)
  public RaceCourse[] Branches;public float[] KnotS,KnotMain;public float MainLap;
  // Distance along this course as distance along the race's main course (the same on the main course itself).
  public float ToMain(float s){if(KnotS==null||KnotS.Length<2)return s;float lapOff=0f;
   if(Closed&&LapLength>1f){float l=Mathf.Floor(Math.Max(0f,s)/LapLength);lapOff=l*MainLap;s-=l*LapLength;}
   int last=KnotS.Length-1;if(s>=KnotS[last])return lapOff+KnotMain[last]+(s-KnotS[last]);
   for(int i=0;i<last;i++)if(s<KnotS[i+1]){float t=(s-KnotS[i])/Math.Max(.01f,KnotS[i+1]-KnotS[i]);return lapOff+Mathf.Lerp(KnotMain[i],KnotMain[i+1],t);}
   return lapOff+s;}
 }
 // The bench's way to a police unit's crossing-over course (CourseBuilder.CrossOver is internal to the mod).
 public static class CrossOvers {public static RaceCourse Build(Vector3 from,Vector3 fw,float speed,RaceCourse k,int join,float tail,out int firstK,out int firstAt){return CourseBuilder.CrossOver(from,fw,speed,k,join,tail,out firstK,out firstAt);}}
}
