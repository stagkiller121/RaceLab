using System;
using UnityEngine;
namespace CitiesStreetRacing {
 // Mud on the road (v22): a car coming back from the grass leaves dirt where its wheels meet the tarmac. For 25 m there is up to 12 % less grip; it wears off in a minute.
 // The patches are few and lie in the city's own measures, so every course over that spot feels the same one. Simulation thread; the marks its tyres leave are drawn by RaceFx.
 public struct MudPatch {public Vector3 At,Dir;public float Level;public double Made;}
 public static class RaceMud {
  public static volatile bool On=true;public const float Worst=.12f,Length=25f,Half=5f,Dries=60f,Each=.3f;const int Most=12;
  static MudPatch[] lies=new MudPatch[Most];static int n;static double now;public static bool Any{get{return n>0;}}
  static readonly double[] dirty=new double[65536]; // until when a car's tyres still drop it
  public static bool Drops(ushort car){return dirty[car]>RaceNews.Now;}
  internal static void Clear(){n=0;Array.Clear(dirty,0,dirty.Length);}
  static float Left(ref MudPatch p,double t){return p.Level*Mathf.Clamp01(1f-(float)(t-p.Made)/Dries);}
  // A car came off the grass here, going this way. (t: the engine's clock)
  public static void Leave(ushort car,Vector3 at,Vector3 dir,double t){if(!On)return;dirty[car]=RaceNews.Now+1.6;dir.y=0f;if(dir.sqrMagnitude<.01f)return;dir.Normalize();now=t;int put=-1;float least=9f;
   for(int i=0;i<n;i++){float left=Left(ref lies[i],t);Vector3 d=lies[i].At-at;d.y=0f;if(d.sqrMagnitude<144f&&Vector3.Dot(lies[i].Dir,dir)>.4f){lies[i].Level=Mathf.Min(1f,left+Each);lies[i].Made=t;return;}if(left<least){least=left;put=i;}}
   if(n<Most)put=n++;lies[put]=new MudPatch{At=at,Dir=dir,Level=Each*1.5f,Made=t};}
  // Now and then (RaceEngine.Frame): what has dried is gone.
  internal static void Tick(double t){now=t;if(!On)n=0;for(int i=n-1;i>=0;i--)if(t<lies[i].Made-1.0||Left(ref lies[i],t)<.02f)lies[i]=lies[--n];}
  // What a wheel at p has left of its grip.
  public static float Grip(Vector3 p){float g=1f;for(int i=0;i<n;i++){float x=p.x-lies[i].At.x,z=p.z-lies[i].At.z,along=x*lies[i].Dir.x+z*lies[i].Dir.z;if(along<-3f||along>Length||Math.Abs(p.y-lies[i].At.y)>4f)continue;float side=x*lies[i].Dir.z-z*lies[i].Dir.x;if(Math.Abs(side)>Half)continue;g=Math.Min(g,1f-Worst*Left(ref lies[i],now)*Mathf.Clamp01(1.4f-along/Length));}return g;}
 }
}
