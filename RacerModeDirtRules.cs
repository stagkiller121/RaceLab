using System;
using System.Collections.Generic;
using CitiesRaceLab;
using UnityEngine;
namespace CitiesStreetRacing {
 // v28 racer mode: closed tracks (a dirt track, a stadium, a pop-up track) and rally stages. The plain part, no engine calls.
 // A closed track as racer mode drives it: made from the same course the city's races are on, so what is drawn, what the cars roll over and
 // where the others drive are one and the same.
 public sealed class RmLoop {
  public const int Piece=8,FirstId=40000;public const float Over=.07f; // Piece: points in a piece of it; FirstId: street numbers no street of the city has; Over: how high it lies on what is below (DirtShow)
  public string Name="";public Vector3[] P;public float[] Half;public bool[] Loose;public int Surface;public bool Whole;public object Of;public float Length;public RaceCourse Course;
  public RmRoad[] Ways;public RmRoad[] Laid; // Ways: all of it in pieces, for the drivers' line; Laid: what is there to be driven on (on tarmac: only the dirt and the jumps)
  public static RmLoop From(RaceCourse k,int surface,bool whole,object of){if(k==null||!k.Ready||!k.Closed||k.LapPoints<24||k.LapPoints>3000)return null;int n=k.LapPoints;RmLoop l=new RmLoop{Name=k.Name,Surface=surface,Whole=whole,Of=of,Course=k,Length=k.LapLength,P=new Vector3[n],Half=new float[n],Loose=new bool[n]};bool[] on=new bool[n];
   for(int i=0;i<n;i++){l.P[i]=k.C[i]+Vector3.up*Over;l.Half[i]=k.Pave[i];l.Loose[i]=k.Dirt[i];on[i]=whole||k.Dirt[i];}
   if(!whole)foreach(Vector3 p in k.Piled)for(int i=0;i<n;i++){float x=k.C[i].x-p.x,z=k.C[i].z-p.z;if(x*x+z*z<9.5f*9.5f)on[i]=true;}
   List<RmRoad> ways=new List<RmRoad>(),laid=new List<RmRoad>();for(int a=0;a<n;){int b=Math.Min(n,a+Piece);if(n-b<4)b=n;RmRoad r=l.Part(a,b);r.Seg=(ushort)(FirstId+ways.Count);r.Drive=true;ways.Add(r);if(whole)laid.Add(l.Part(a,b));a=b;}
   if(!whole)for(int i=0;i<n;){if(!on[i]){i++;continue;}int b=i+1;while(b<n&&b-i<Piece&&on[b]&&l.Loose[b]==l.Loose[i])b++;laid.Add(l.Part(i,b));i=b;}
   l.Ways=ways.ToArray();l.Laid=laid.ToArray();return l;}
  RmRoad Part(int a,int b){int n=P.Length;Vector3[] c=new Vector3[b-a+1];float w=99f;for(int i=a;i<=b;i++){c[i-a]=P[i%n];w=Math.Min(w,Half[i%n]);}RmRoad r=new RmRoad{Half=w,Kerb=w,C=c,Loose=Loose[a]};r.Bound();return r;}
  // The race on it.
  public RmEvent Event(int laps){List<Vector3> cp=new List<Vector3>();int w=Ways.Length;for(int k=2;k<w;k+=2)if(w-k>1||w%2==0)cp.Add(Ways[k].C[0]);cp.Add(P[0]);Vector3 f=P[1]-P[0];f.y=0f;return new RmEvent{Kind=RmKind.Cross,Name=Name,Start=P[0],Facing=f.normalized,Cp=cp.ToArray(),Laps=laps,Length=Length*laps,Own=this};}
  // The line round it, all laps in one, with a piece more to roll out on; each checkpoint where a piece ends.
  public RmLine Line(RmEvent e){List<RmGraph.Edge> way=new List<RmGraph.Edge>();List<int> legs=new List<int>();List<Vector3> gates=new List<Vector3>();int w=Ways.Length;for(int lap=0;lap<e.Laps;lap++){for(int i=0,cp=0;i<w;i++){Go(way,i);if(cp<e.Cp.Length-1&&i+1==2*(cp+1)||i==w-1){legs.Add(way.Count);gates.Add(e.Cp[i==w-1?e.Cp.Length-1:cp]);cp++;}}}
   for(int i=0;i<Math.Min(5,w);i++)Go(way,i);return RmLine.Start(way,s=>s>=FirstId&&s-FirstId<w?Ways[s-FirstId]:null,0f,gates,legs);}
  void Go(List<RmGraph.Edge> way,int i){way.Add(new RmGraph.Edge{Seg=(ushort)(FirstId+i),Len=Ways[i].Length,Half=Ways[i].Half,Against=true});} // (Against: no side of the road to keep to)
  // Where it goes on, for a car that is to be put back (false: it is nowhere near).
  public bool Near(Vector3 at,out Vector3 p,out float yaw){int b=-1;float bd=60f*60f;for(int i=0;i<P.Length;i++){float x=P[i].x-at.x,z=P[i].z-at.z,d=x*x+z*z;if(d<bd){bd=d;b=i;}}p=at;yaw=0f;if(b<0)return false;p=P[b];Vector3 f=P[(b+1)%P.Length]-P[b];yaw=Mathf.Atan2(f.x,f.z);return true;}
  public static int Laps(float length){return Mathf.Clamp(Mathf.RoundToInt(2200f/Math.Max(100f,length)),2,6);}
 }

 // What a co-driver reads out: the bends of a line, how sharp and which way, and where the road drops away.
 public struct RmNote {public float S,To;public int Side,Grade;public string Word;} // Side: -1 left, 1 right, 0 a crest or a jump; Grade: 0 a hairpin, 1 the tightest .. 6 nearly flat out
 public static class RmPace {
  static readonly float[] Radius={20f,32f,48f,72f,110f,170f};
  public static int Grade(float radius,float turn){if(turn>2.1f&&radius<26f)return 0;for(int i=0;i<Radius.Length;i++)if(radius<Radius[i])return i+1;return 7;}
  public static List<RmNote> Read(RmLine l){List<RmNote> o=new List<RmNote>();if(l==null)return o;int n=l.N;float[] k=new float[n];for(int i=0;i<n;i++){float s=0f;int m=0;for(int q=-1;q<=1;q++){int j=i+q;if(j<0||j>=n)continue;s+=l.KC[j];m++;}k[i]=s/m;}
   for(int i=0;i<n;){float a=Math.Abs(k[i]);if(a<.0055f){i++;continue;}int sg=k[i]>0f?1:-1,b=i;float turn=0f,most=0f;int at=i;while(b<n&&k[b]*sg>.0045f){turn+=k[b]*sg*RmLine.Step;if(k[b]*sg>most){most=k[b]*sg;at=b;}b++;}
    int g=Grade(1f/most,turn);if(turn>.22f&&g<=6){float len=l.S[Math.Min(n-1,b)]-l.S[i];string w=g==0?"HAIRPIN":"";if(g>0){float third=(b-i)/3f;float first=0f;for(int q=i;q<i+third;q++)first=Math.Max(first,k[q]*sg);if(len>30f&&at>i+2f*third&&most>1.7f*first)w="TIGHTENS";else if(len>75f)w="LONG";}o.Add(new RmNote{S=l.S[i],To=l.S[Math.Min(n-1,b)],Side=sg,Grade=g,Word=w});}i=Math.Max(b,i+1);}
   float last=-99f;for(int i=3;i<n-3;i++){float up=l.C[i].y-l.C[i-2].y,down=l.C[i+2].y-l.C[i].y,drop=up-down;if(drop<.62f||l.S[i]-last<28f)continue;last=l.S[i];o.Add(new RmNote{S=l.S[i],To=l.S[i]+4f,Word=drop>1.05f?"JUMP":"CREST"});}
   o.Sort((x,y)=>x.S.CompareTo(y.S));return o;}
  public static string Say(RmNote n){if(n.Side==0)return n.Word;string w=n.Side<0?"LEFT":"RIGHT";return n.Grade==0?"HAIRPIN "+w:w+" "+n.Grade+(n.Word.Length>0?" "+n.Word:"");}
  // Which of them comes next at s (-1: none any more).
  public static int Next(List<RmNote> l,float s){for(int i=0;i<l.Count;i++)if(l[i].S>s-6f)return i;return -1;}
 }
}
