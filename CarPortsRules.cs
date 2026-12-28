using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;
namespace CitiesStreetRacing {
 // Where a car's lamps and tail pipes are, in the model's own metres (+z the nose, y up from the road). Never null, never empty where Lit: until a model has been looked at, a good guess by its size.
 public sealed class LampSpots {
  public Vector3[] Head=new Vector3[0],Tail=new Vector3[0],Pipe=new Vector3[0];public float HeadWide=.24f,TailWide=.2f,Bore=.09f,Rear=-2.2f,Front=2.2f;
  public bool Seen,Electric; // Seen: the pipes are really there to be seen on the model; else they are under the bumper. Electric: no fire, no smoke, no pops
  public byte By;            // 0 a guess by size, 1 looked at now, 2 from the file
  public Vector3 HeadMid{get{return Mid(Head);}}public Vector3 TailMid{get{return Mid(Tail);}}
  static Vector3 Mid(Vector3[] v){Vector3 s=Vector3.zero;for(int i=0;i<v.Length;i++)s+=v[i];return v.Length>0?s/v.Length:s;}
 }
 // The rules: no Unity calls.
 public static class LampRules {
  public const int Version=1;
  // By size alone (medians of 738 workshop cars). kind: 0 car, 1 van or truck, 2 motorcycle.
  public static LampSpots Guess(Vector3 size,int kind,bool two){LampSpots s=new LampSpots();if(!(size.x>.2f)||!(size.y>.2f)||!(size.z>.5f)||float.IsInfinity(size.x+size.y+size.z))size=kind==2?new Vector3(.8f,1.2f,2.1f):new Vector3(1.8f,1.45f,4.5f);float w=size.x*.5f,h=Mathf.Min(size.y,kind==1?2.6f:1.9f),l=size.z*.5f;s.Rear=-l;s.Front=l;
   if(kind==2){h=Mathf.Min(size.y,1.35f);s.Head=new[]{new Vector3(0f,h*.68f,l-.25f)};s.Tail=new[]{new Vector3(0f,h*.55f,-l+.12f)};s.Pipe=new[]{new Vector3(Mathf.Min(.2f,w*.5f),.36f,-l+.3f)};s.HeadWide=.16f;s.TailWide=.12f;s.Bore=.07f;return s;}
   float y=kind==1?Mathf.Min(h*.42f,1f):h*.48f;s.Head=Two(w*.64f,y,l-.13f);s.Tail=Two(w*.65f,kind==1?Mathf.Min(h*.5f,1.1f):h*.57f,-l+.08f);s.Pipe=two?Two(w*.54f,h*.24f,-l+.05f):new[]{new Vector3(w*.54f,h*.24f,-l+.05f)};return s;}
  static Vector3[] Two(float x,float y,float z){return new[]{new Vector3(-x,y,z),new Vector3(x,y,z)};}
  // The author's own headlights: a mirrored pair at a height where lamps are. (Others hold police lights, or are at -9000.) A single one in the middle is a motorcycle's.
  public static Vector3[] Authors(Vector3[] p,float halfW,float tall,float nose,bool bike){if(p==null)return null;float h=Math.Max(tall,1f);for(int i=0;i<p.Length;i++){Vector3 a=p[i];float in_=a.z-nose;if(!(a.y>.25f)||!(a.y<(bike?1.4f:.8f*h))||!(in_>-1.2f)||!(in_<.3f))continue;if(bike&&Mathf.Abs(a.x)<.1f)return new[]{a};if(!(a.x>.12f)||a.x>halfW+.05f)continue;
     for(int j=0;j<p.Length;j++)if(Mathf.Abs(p[j].x+a.x)<.18f&&Mathf.Abs(p[j].y-a.y)<.08f)return Two((a.x-p[j].x)*.5f,(a.y+p[j].y)*.5f,Math.Min(a.z,nose+.02f));}return null;}
  // What was seen, put over the guess.
  public static LampSpots Join(LampSpots guess,PortsOut o,Vector3[] authors,bool electric){LampSpots s=guess;s.By=1;s.Electric=electric;s.Rear=o.Rear;s.Front=o.Front;
   bool two=o.Head.Length==2;if(authors!=null&&!(two&&authors.Length==2&&Mathf.Abs(o.Head[1].At.x-authors[1].x)<.2f&&Mathf.Abs(o.Head[1].At.y-authors[1].y)<.2f))s.Head=authors;else if(two)s.Head=new[]{o.Head[0].At,o.Head[1].At}; /* (where both agree, what is seen: it lies on the glass; the maker's often lie in the car, where a glow is hidden) */if(o.Head.Length==2)s.HeadWide=Mathf.Clamp(o.Head[0].Wide,.1f,.4f);
   if(o.Tail.Length==2){s.Tail=new[]{o.Tail[0].At,o.Tail[1].At};s.TailWide=Mathf.Clamp(o.Tail[0].Wide,.08f,.4f);}
   s.Seen=o.Pipes.Length>0;if(s.Seen){s.Pipe=new Vector3[o.Pipes.Length];float b=0f;for(int i=0;i<s.Pipe.Length;i++){s.Pipe[i]=o.Pipes[i].At;b+=Mathf.Sqrt(o.Pipes[i].Wide*o.Pipes[i].High);}s.Bore=Mathf.Clamp(b/s.Pipe.Length,.05f,.16f);}
   else for(int i=0;i<s.Pipe.Length;i++)s.Pipe[i]=new Vector3(s.Pipe[i].x,Mathf.Clamp(o.Edge-.02f,.14f,.5f),o.Rear+.12f); // out of sight under the bumper
   return s;}
  // One line of the file: name, stamp, then the numbers.
  public static string Write(string name,string stamp,LampSpots s){System.Text.StringBuilder b=new System.Text.StringBuilder();b.Append(Version).Append('\t').Append(name.Replace('\t',' ').Replace('\n',' ')).Append('\t').Append(stamp).Append('\t').Append(s.Seen?1:0).Append(s.Electric?1:0);foreach(float f in new[]{s.HeadWide,s.TailWide,s.Bore,s.Rear,s.Front})b.Append('\t').Append(f.ToString("0.###",CultureInfo.InvariantCulture));foreach(Vector3[] v in new[]{s.Head,s.Tail,s.Pipe}){b.Append('\t');for(int i=0;i<v.Length;i++)b.Append(i>0?";":"").Append(v[i].x.ToString("0.###",CultureInfo.InvariantCulture)).Append(',').Append(v[i].y.ToString("0.###",CultureInfo.InvariantCulture)).Append(',').Append(v[i].z.ToString("0.###",CultureInfo.InvariantCulture));}return b.ToString();}
  public static bool Read(string line,out string name,out string stamp,out LampSpots s){name=stamp="";s=null;if(string.IsNullOrEmpty(line))return false;string[] p=line.Split('\t');if(p.Length!=12||p[0]!=Version.ToString()||p[3].Length!=2)return false;LampSpots o=new LampSpots{By=2,Seen=p[3][0]=='1',Electric=p[3][1]=='1'};float[] f=new float[5];for(int i=0;i<5;i++)if(!Num(p[4+i],out f[i]))return false;o.HeadWide=f[0];o.TailWide=f[1];o.Bore=f[2];o.Rear=f[3];o.Front=f[4];if(!Spots(p[9],4,out o.Head)||!Spots(p[10],4,out o.Tail)||!Spots(p[11],4,out o.Pipe))return false;name=p[1];stamp=p[2];s=o;return true;}
  static bool Num(string t,out float f){return float.TryParse(t,NumberStyles.Float,CultureInfo.InvariantCulture,out f)&&f>-30f&&f<30f;}
  static bool Spots(string t,int most,out Vector3[] v){v=null;string[] p=t.Split(';');if(t.Length==0||p.Length>most)return false;v=new Vector3[p.Length];for(int i=0;i<p.Length;i++){string[] q=p[i].Split(',');float x,y,z;if(q.Length!=3||!Num(q[0],out x)||!Num(q[1],out y)||!Num(q[2],out z))return false;v[i]=new Vector3(x,y,z);}return true;}
 }
 // The fire of one pipe at one moment. No Unity calls (noise from sines).
 public struct JetForm {public float Long,Wide,Alpha,CoreLong,CoreAlpha,Glow;
  // level: how hard the nitro burns, 0-1. bore: the pipe's width. pipes: how many share it. since: seconds since it was lit. n: a number of its own.
  public static JetForm Nitro(float level,float bore,int pipes,float since,float t,float n,bool calm){JetForm j=new JetForm();level=Mathf.Clamp01(level);if(!(level>0f))return j;bore=Mathf.Clamp(bore,.05f,.16f);float f=calm?0f:Mathf.Sin(t*71f+n*5.1f)*.5f+Mathf.Sin(t*113f+n*2.3f)*.3f+Mathf.Sin(t*37f+n*9.7f)*.2f,few=pipes>2?.82f:pipes==1?1.12f:1f,kick=calm?0f:Mathf.Clamp01(1f-since/.14f);
   j.Long=(.2f+.36f*level)*few*(1f+.13f*f+.35f*kick);j.Wide=bore*(1.3f+.06f*f+.25f*kick);j.Alpha=(.16f+.3f*level)*(1f+.12f*f);j.CoreLong=j.Long*(.42f-.04f*f);j.CoreAlpha=.35f+.4f*level;j.Glow=(.12f+.2f*level)*(1f+.1f*f);return j;}
  // A pop: left goes from 1 to 0. big: one in three shows more than a spark.
  public static JetForm Pop(float left,float bore,bool big,bool calm){JetForm j=new JetForm();left=Mathf.Clamp01(left);if(!(left>0f))return j;float k=(big?1f:.55f)*(calm?.4f:1f);j.Long=(.1f+.2f*left)*(big?1.25f:.8f);j.Wide=Mathf.Clamp(bore,.05f,.16f)*(1.15f-.25f*left);j.Alpha=.6f*left*k;j.CoreLong=j.Long*.4f;j.CoreAlpha=.5f*left*k;j.Glow=.3f*left*k;return j;}
  // Seen from far off a little bigger, so that it is not lost: 1 up to 40 m, 1.5 at 230 m.
  public static float Far(float d){return 1f+.5f*Mathf.Clamp01((d-40f)/190f);}
 }
 // How an engine sounds: when its cylinders fire, how rough, how bright. One second of it, 60 firings, a loop.
 public enum EngineVoice {Four,Six,Eight,Twin,Bike,Diesel,Electric}
 public static class EngineSound {
  public const int Rate=22050;
  static readonly float[][] gaps={new[]{1f,1f,1f,1f},new[]{1f,1f,1f,1f,1f,1f},new[]{.75f,1.25f,1f,1f,1.25f,.75f,1f,1f,.75f,1.25f,1f,1f},new[]{1.35f,2.65f},new[]{1f,1f,1f,1f},new[]{1f,1f,1f,1f},new[]{1f}};
  static readonly float[] rough={.2f,.08f,.26f,.32f,.06f,.32f,0f},damp={5f,4f,3.2f,3f,7f,9f,0f},rasp={.45f,.6f,.25f,.3f,.8f,.9f,0f},low={.2f,.12f,.45f,.6f,.05f,.35f,0f};
  public static readonly float[] LowPitch={.55f,.55f,.42f,.36f,.7f,.42f,.4f},HighPitch={2.5f,2.4f,1.9f,1.5f,3.1f,1.6f,3f};
  public static float[] Make(EngineVoice v){int n=Rate,k=(int)v;float[] d=new float[n];if(v==EngineVoice.Electric){for(int i=0;i<n;i++){float t=i/(float)n;d[i]=.24f*Mathf.Sin(2f*Mathf.PI*240f*t)+.13f*Mathf.Sin(2f*Mathf.PI*480f*t+.7f*Mathf.Sin(2f*Mathf.PI*9f*t))+.07f*Mathf.Sin(2f*Mathf.PI*1200f*t);}return d;}
   float[] g=gaps[k];float sum=0f;foreach(float x in g)sum+=x;System.Random r=new System.Random(5+k);int fires=0;float at=0f;double all=0;float most=.001f;
   while(at<59.99f){float gap=g[fires%g.Length]*g.Length/sum,w=1f-rough[k]+2f*rough[k]*(float)r.NextDouble();int a=(int)(at/60f*n),z=a+n*3/60;for(int i=a;i<z;i++){float p=(i-a)/(float)n*60f;d[i%n]+=w*(Mathf.Exp(-damp[k]*p)*Mathf.Sin(2f*Mathf.PI*2f*p)+rasp[k]*Mathf.Exp(-3f*p)*Mathf.Sin(2f*Mathf.PI*5f*p))*Mathf.Clamp01((3f-p)*2f);}at+=gap;fires++;}
   for(int i=0;i<n;i++){d[i]+=low[k]*Mathf.Sin(2f*Mathf.PI*(60f/g.Length)*i/n);all+=d[i]*d[i];}float even=.25f/Mathf.Sqrt((float)(all/n));for(int i=0;i<n;i++)most=Math.Max(most,Math.Abs(d[i])*even);if(most>.98f)even*=.98f/most;for(int i=0;i<n;i++)d[i]*=even;return d;}
  public static EngineVoice Of(CarType type,CarKind kind,bool known,bool electric){if(electric)return EngineVoice.Electric;if(known){if(kind==CarKind.Chopper)return EngineVoice.Twin;if(kind==CarKind.SportBike)return EngineVoice.Bike;if(kind==CarKind.Luxury&&type!=CarType.Muscle)return EngineVoice.Six;if(kind==CarKind.Classic&&type!=CarType.Compact)return EngineVoice.Eight;}
   switch(type){case CarType.Muscle:return EngineVoice.Eight;case CarType.Exotic:case CarType.Police:return EngineVoice.Six;case CarType.Truck:case CarType.Van:return EngineVoice.Diesel;case CarType.Bike:return EngineVoice.Bike;default:return EngineVoice.Four;}}
 }
}
