using System;
using System.IO;
using System.Globalization;
using System.Diagnostics;
using UnityEngine;
namespace CityDrama {
 public static class Rules {
  public static float Risk(float speed,float rain,float bend,float pursuit) {return Math.Max(.15f,Math.Min(5,.35f+speed*.1f+rain*.8f+bend*.7f+pursuit));}
  public static bool SameLevel(Vector3 a,Vector3 b) {return Math.Abs(a.y-b.y)<4;}
  public static bool Valid(float v) {return !float.IsNaN(v)&&!float.IsInfinity(v);}
  public static float Clamp(float v,float min,float max,float fallback) {return Valid(v)?Math.Max(min,Math.Min(max,v)):fallback;}
 }
 // Compiled into each independent mod. File synchronization avoids a fourth runtime dependency.
 public static class Options {
  public static volatile float Difficulty=1,VisualDistance=350,ResponseScale=1,PhysicsLimit=24;
  public static volatile bool Markers=true,Crews=true;
  static float poll;static bool dirty;
  static readonly string file=CitiesStreetRacing.Plat.Data("CityDrama.settings");
  public static void Read() {try {if(!File.Exists(file)) return;string[] a=File.ReadAllLines(file);if(a.Length!=6) return;float v;if(float.TryParse(a[0],NumberStyles.Float,CultureInfo.InvariantCulture,out v)) Difficulty=Rules.Clamp(v,.25f,2,1);if(float.TryParse(a[1],NumberStyles.Float,CultureInfo.InvariantCulture,out v)) VisualDistance=Rules.Clamp(v,100,800,350);if(float.TryParse(a[2],NumberStyles.Float,CultureInfo.InvariantCulture,out v)) ResponseScale=Rules.Clamp(v,.5f,2,1);if(float.TryParse(a[3],NumberStyles.Float,CultureInfo.InvariantCulture,out v)) PhysicsLimit=Rules.Clamp(v,8,32,24);Markers=a[4]=="True";Crews=a[5]=="True";}catch(Exception ex){UnityEngine.Debug.LogWarning("[CityDrama] Settings: "+ex.Message);}}
  public static void Poll(float clock) {if(clock<poll)return;poll=clock+5;Read();}
  public static void Reset() {poll=0;Read();}
  public static void Save() {try {CitiesStreetRacing.SafeFile.Lines(file,new string[]{Difficulty.ToString(CultureInfo.InvariantCulture),VisualDistance.ToString(CultureInfo.InvariantCulture),ResponseScale.ToString(CultureInfo.InvariantCulture),PhysicsLimit.ToString(CultureInfo.InvariantCulture),Markers.ToString(),Crews.ToString()});}catch(Exception ex){UnityEngine.Debug.LogWarning("[CityDrama] Settings save: "+ex.Message);}}
  public static void Draw() {
   float d=Difficulty,v=VisualDistance,r=ResponseScale,p=PhysicsLimit;bool m=Markers,c=Crews;
   GUILayout.Label("Shared difficulty: "+Difficulty.ToString("0.00"));Difficulty=GUILayout.HorizontalSlider(Difficulty,.25f,2);
   GUILayout.Label("Response time multiplier: "+ResponseScale.ToString("0.00"));ResponseScale=GUILayout.HorizontalSlider(ResponseScale,.5f,2);
   GUILayout.Label("Visual distance: "+(int)VisualDistance+" m; physics limit: "+(int)PhysicsLimit);VisualDistance=GUILayout.HorizontalSlider(VisualDistance,100,800);PhysicsLimit=(int)GUILayout.HorizontalSlider(PhysicsLimit,8,32);
   Markers=GUILayout.Toggle(Markers,"Show incident markers");Crews=GUILayout.Toggle(Crews,"Show scene crews and safety cones");
   if(d!=Difficulty||v!=VisualDistance||r!=ResponseScale||p!=PhysicsLimit||m!=Markers||c!=Crews)dirty=true;if(dirty&&(Input.GetMouseButtonUp(0)||m!=Markers||c!=Crews)){Save();dirty=false;}
  }
 }
 public static class Metrics {
  public static volatile float TickMs,FrameMs,PeakMs;static float next;static int frames;static float sum;
  public static long Begin() {return Stopwatch.GetTimestamp();}
  public static void End(long stamp) {float ms=(float)((Stopwatch.GetTimestamp()-stamp)*1000.0/Stopwatch.Frequency);TickMs=TickMs*.9f+ms*.1f;PeakMs=Math.Max(PeakMs,ms);}
  public static void Frame() {sum+=Time.unscaledDeltaTime*1000;frames++;if(Time.realtimeSinceStartup>=next){FrameMs=frames>0?sum/frames:0;sum=0;frames=0;next=Time.realtimeSinceStartup+1;}}
  public static void Draw() {GUILayout.Label("Frame avg: "+FrameMs.ToString("0.0")+" ms | mod tick avg/peak: "+TickMs.ToString("0.00")+" / "+PeakMs.ToString("0.00")+" ms");}
 }
 public static class SaveIO {
  public static void Vector(BinaryWriter w,Vector3 v){w.Write(v.x);w.Write(v.y);w.Write(v.z);}
  public static Vector3 Vector(BinaryReader r){Vector3 v=new Vector3(r.ReadSingle(),r.ReadSingle(),r.ReadSingle());if(!Rules.Valid(v.x)||!Rules.Valid(v.y)||!Rules.Valid(v.z)||Math.Abs(v.x)>20000||Math.Abs(v.z)>20000)throw new InvalidDataException("Invalid scene position");return v;}
  public static int Count(BinaryReader r,int limit){int n=r.ReadInt32();if(n<0||n>limit)throw new InvalidDataException("Invalid scene count");return n;}
 }
}
