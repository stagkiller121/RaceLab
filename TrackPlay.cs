using System;
using System.Collections.Generic;
using UnityEngine;
namespace CitiesStreetRacing {
 // v28: what a route of the Race maker is raced as. Which of racer mode's races runs on it, who may drive there (in the city's own races too),
 // the police on the player from the start, streets closed for it, earth jumps on its straights. No engine calls (VerifyV28.cs).
 public sealed class TrackPlay {
  public static readonly string[] Races={"As drawn","Knockout","Duel","Against time","Checkpoint hunt","City dash","Tag","Capture the flag","Paint the town","Frenzy","Rally stage"};
  static readonly RmKind[] kinds={RmKind.Sprint,RmKind.Knock,RmKind.Duel,RmKind.Extend,RmKind.Hunt,RmKind.Dash,RmKind.Tag,RmKind.Flag,RmKind.Paint,RmKind.Frenzy,RmKind.Rally};
  public static readonly string[] PoliceNames={"Only if they see it","On you from the start","A big chase from the start"};
  public int Race,Class=-1,Kind=-1,Rivals=-1,Police;public bool Jumps,Closed; // Class, Kind, Rivals: -1 any, any, as set in racer mode
  public TrackPlay Copy(){return (TrackPlay)MemberwiseClone();}
  public bool Filters{get{return Class>=0||Kind>=0;}}
  public bool Fits(CarFacts f){return f!=null&&(Class<0||f.Class==Class)&&(Kind<0||(int)f.Kind==Kind);}
  // Which race it is on this route (a knockout goes round: on a sprint it is raced as drawn).
  public RmKind Of(Track t){int k=Mathf.Clamp(Race,0,kinds.Length-1);if(k==0||kinds[k]==RmKind.Knock&&t.Kind==TrackKind.Sprint)return t.Kind==TrackKind.Circuit?RmKind.Circuit:t.Rally?RmKind.Rally:RmKind.Sprint;return kinds[k];}
  // One way for everybody: only there can streets be closed and jumps be built.
  public static bool OneWay(RmKind k){return k==RmKind.Sprint||k==RmKind.Circuit||k==RmKind.Knock||k==RmKind.Duel||k==RmKind.Extend||k==RmKind.Rally;}
  RmRules Rules(){return !Filters&&Rivals<0?null:new RmRules{Class=Class,Kind=Kind,Rivals=Rivals};}
  static float Flat(Vector3 a,Vector3 b){float x=a.x-b.x,z=a.z-b.z;return Mathf.Sqrt(x*x+z*z);}
  // The race on it (null: the streets there don't allow it).
  public static RmEvent Event(Track t,RmGraph g,System.Random r){TrackPlay p=t.Play;RmKind k=p.Of(t);RmEvent e;if(t.Kind==TrackKind.Radius)e=Inside(t,g,k,p.Race==0,r);else{if(t.Points.Count<TrackRules.MinPoints)return null;e=Drawn(t,g,k,r);}if(e==null)return null;e.Name=t.Name;e.R=p.Rules();e.Play=p;return e;}
  // A game of the kind that needs places all around: the player's own checkpoints when there are enough of them, else around the start.
  static bool Enough(RmKind k,List<Vector3> cp,Vector3 start){if(cp.Count<(k==RmKind.Flag?3:6))return false;if(k==RmKind.Flag)foreach(Vector3 c in cp)if(Flat(c,start)<150f)return false;return true;}
  static float Usual(RmKind k){int i=Array.IndexOf(RmMix.Kinds,k);return i<0?3000f:RmMix.Lengths[i];}
  static RmEvent Drawn(Track t,RmGraph g,RmKind k,System.Random r){Vector3 start=t.Meet!=Vector3.zero?t.Meet:t.Points[0];RmEvent e=new RmEvent{Start=start,Kind=k};List<Vector3> one=new List<Vector3>(),cp=new List<Vector3>();
   foreach(Vector3 p in t.Points)if((p-start).sqrMagnitude>40f*40f&&(one.Count==0||(one[one.Count-1]-p).sqrMagnitude>40f*40f))one.Add(p);if(one.Count==0)return null;bool round=t.Kind==TrackKind.Circuit;int laps=round?Mathf.Clamp(t.Laps,1,10):1;
   if(e.Arena){if(!Enough(k,one,start)){int n=g==null?-1:g.Nearest(start,400f,2);RmEvent m=n<0?null:RmEvent.Make(g,n,k,Usual(k),r);return m;}cp.AddRange(one);e.Length=Usual(k);}
   else if(e.Loop){cp.AddRange(one);cp.Add(start);e.Laps=k==RmKind.Tag?1:laps;}
   else if(k==RmKind.Dash){Vector3 far=one[one.Count-1];if(round)foreach(Vector3 p in one)if(Flat(p,start)>Flat(far,start))far=p;cp.Add(far);}
   else if(k==RmKind.Hunt||!round)cp.AddRange(one);
   else for(int l=0;l<laps;l++){cp.AddRange(one);cp.Add(start);} /* (a race with one end on a circuit: its laps in a row) */
   e.Cp=cp.ToArray();Vector3 f=t.Facing;f.y=0f;e.Facing=f.sqrMagnitude>.01f?f.normalized:(cp[0]-start).normalized;if(!e.Arena){Vector3 last=start;foreach(Vector3 p in cp){e.Length+=(p-last).magnitude;last=p;}e.Length*=e.Laps*(k==RmKind.Extend?1.25f:1f);} /* (streets are longer than the crow flies: against the clock that counts) */return e;}
  // Somewhere in the circle, new every time; as good as all of it inside.
  static RmEvent Inside(Track t,RmGraph g,RmKind k,bool any,System.Random r){if(g==null)return null;RmEvent best=null;int most=-1;for(int n=0;n<8;n++){Vector3 at=t.Center+new Vector3((float)r.NextDouble()-.5f,0f,(float)r.NextDouble()-.5f)*t.Radius;int s=g.Nearest(at,t.Radius,2);if(s<0)continue;RmKind q=any&&!t.Rally&&r.Next(5)<2?RmKind.Circuit:any&&t.Rally?RmKind.Rally:k;RmEvent e=RmEvent.Make(g,s,q,q>=RmKind.Flag&&q<=RmKind.Frenzy?Usual(q):Mathf.Clamp(t.Radius*2.6f,900f,6500f),r);if(e==null)continue;
    int inside=0;foreach(Vector3 c in e.Cp)if(Flat(c,t.Center)<t.Radius*1.1f)inside++;int score=inside*100/e.Cp.Length;if(score>most){most=score;best=e;}if(inside==e.Cp.Length)break;}
   if(best!=null&&best.Loop&&best.Kind!=RmKind.Tag){best.Length=best.Length/best.Laps*Mathf.Clamp(t.Laps,1,10);best.Laps=Mathf.Clamp(t.Laps,1,10);}return best;}
  // ---- in the save: after all the routes, so that older versions still read those ----
  const int Mark=28;
  internal static void Write(System.IO.BinaryWriter w,Track[] l){w.Write(Mark);foreach(Track t in l){TrackPlay p=t.Play;foreach(int v in new[]{p.Race,p.Class,p.Kind,p.Rivals,p.Police})w.Write((sbyte)v);w.Write((byte)((p.Jumps?1:0)|(p.Closed?2:0)));}}
  internal static void Read(System.IO.BinaryReader r,Track[] l){System.IO.Stream s=r.BaseStream;if(s.Length-s.Position<4+6*l.Length||r.ReadInt32()!=Mark)return;foreach(Track t in l){TrackPlay p=new TrackPlay{Race=Mathf.Clamp(r.ReadSByte(),0,kinds.Length-1),Class=Mathf.Clamp(r.ReadSByte(),-1,3),Kind=Mathf.Clamp(r.ReadSByte(),-1,CarBook.Kinds.Length-1),Rivals=Mathf.Clamp(r.ReadSByte(),-1,7),Police=Mathf.Clamp(r.ReadSByte(),0,2)};int b=r.ReadByte();p.Jumps=(b&1)!=0;p.Closed=(b&2)!=0;t.Play=p;}}
 }
 // Earth jumps on closed streets: low ones, on long straights at ground level.
 public static class StreetHumps {
  public const float High=.7f;public const int Before=9,After=17; // points of 4 m that have to be straight
  public static List<int> On(IList<Vector3> p,int from,int to,Func<int,bool> may,int most){List<int> ok=new List<int>(),o=new List<int>();for(int i=Math.Max(from,Before+2);i<to-After-2&&i<p.Count-After-2;i++){bool fits=true;for(int k=-Before;k<=After&&fits;k++){int q=i+k;Vector3 a=p[q-2],b=p[q],c=p[q+2];if(Math.Abs(EngineRules.Curvature(a,b,c))>.007f||Math.Abs(a.y-2f*b.y+c.y)>.5f||!may(q))fits=false;}if(fits)ok.Add(i);}
   int last=-9999;float every=ok.Count/(float)Math.Max(1,most);for(int k=0;k<most&&ok.Count>0;k++){int i=ok[Mathf.Min(ok.Count-1,(int)((k+.5f)*every))];if(i-last<45)continue;o.Add(i);last=i;}return o;}
  // One of them on a line of points, as a small course of its own (what is drawn and what is driven on come from it).
  public static RaceCourse Piece(IList<Vector3> p,int at,float half){RaceCourse k=new RaceCourse{Name="jump",Venue=true,NoMemory=true,LinePasses=1,High=High};for(int i=at-8;i<=at+8;i++)if(i>=0&&i<p.Count)k.Add(p[i],p[i],half,half,false,false,false,0,false,false);k.Mounds=new List<Vector3>{p[at]};k.Finish(false,1);return k.Ready&&k.Piled.Count>0?k:null;}
  public static RmRoad Road(RaceCourse k){int a=-1,b=-1;Vector3 m=k.Piled[0];for(int i=0;i<k.LapPoints;i++){float x=k.C[i].x-m.x,z=k.C[i].z-m.z;if(x*x+z*z<9.5f*9.5f){if(a<0)a=i;b=i;}}if(a<0)return null;a=Math.Max(0,a-1);b=Math.Min(k.LapPoints-1,b+1);Vector3[] c=new Vector3[b-a+1];for(int i=a;i<=b;i++)c[i-a]=k.C[i]+Vector3.up*(i==a||i==b?0f:RmLoop.Over);RmRoad r=new RmRoad{Half=k.Pave[a],Kerb=k.Pave[a],C=c,Loose=true};r.Bound();return r;}
 }
 public sealed partial class RaceCourse {
  public float High=MoundHigh; // how high its jumps are
  // Jumps on a street course that nobody else is on (before Finish): nothing before `from` metres, where the grid stands.
  internal void Humps(float from,int most){List<int> l=StreetHumps.On(bc,(int)(from/Spacing),bc.Count,i=>!btun[i]&&!braise[i]&&!bdeck[i]&&bpave[i]<15f,most);if(l.Count==0)return;High=StreetHumps.High;Mounds=new List<Vector3>();foreach(int i in l)Mounds.Add(bc[i]);}
 }
}
