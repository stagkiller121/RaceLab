using System;
using System.Collections.Generic;
using UnityEngine;
namespace CitiesStreetRacing {
 // v22: race feel in plain numbers, no engine calls: how the car stops behind the finish, what the camera does with speed, the introduction of a race.
 // The player's car behind the finish.
 public static class RmStop {public const float Hard=8.5f; // m/s2
  // The most it may go, `age` seconds behind the line, with `left` metres of the line to come.
  public static float Limit(float v0,float age,float left){float v=v0-Hard*Math.Max(0f,age-.35f);return Math.Max(0f,Math.Min(v,Mathf.Sqrt(14f*Math.Max(0f,left))));}
  public static float Way(float v0){return v0*.35f+v0*v0/(2f*Hard);}
 }
 // What the camera and the picture do with speed. k: how much of it the player wants (0, .5, 1).
 public static class RmFeel {
  public static float Fast(float v){return Mathf.Clamp01((v-15f)/40f);}
  public static float Pull(float a,float k){return Mathf.Clamp(a*.045f,-.6f,.9f)*k;} // metres further off (pulling away) or nearer (braking)
  public static float Low(float fast,float k){return -.35f*fast*k;}
  public static float Fov(float v,bool nitro,float k){float f=Fast(v);return Mathf.Lerp(54f,72f,f)+(nitro?6f:0f)+2f*k*f;} // (v21: nitro 9)
  public static float Lean(float side,float k){return Mathf.Clamp(-side*.0011f,-.022f,.022f)*k;} // radians; side: m/s2 to the right
  public static float Into(float yawRate,float k){return Mathf.Clamp(yawRate*.9f,-1.1f,1.1f)*k;}  // metres the look goes into the bend
  public static float Streaks(float v,bool nitro,float k){float f=Mathf.Clamp01((v-32f)/45f);return Mathf.Clamp01(f*Mathf.Sqrt(f)*.6f+(nitro?.4f:0f))*k;} // (v21: from 45 m/s on, nitro .8)
  public static float Edge(float v,float k){return .2f*Mathf.Clamp01((v-30f)/40f)*k;}
  public static float Whoosh(float rel,float gap){return Mathf.Clamp01((rel-6f)/20f)*Mathf.Clamp01((4.5f-gap)/2.5f);}
 }
 // The introduction within the 3.8 s of the countdown. 0 at the flare, 1 along the grid, 2 round to behind the player's car, 3 over. f: how far through it (0-1).
 public static class RmIntro {
  public static int Shot(float t,int rivals,out float f){float a=1.15f,b=rivals>=2?2.35f:1.15f,c=3.5f;if(t<a){f=Mathf.Clamp01(t/a);return 0;}if(t<b){f=(t-a)/(b-a);return 1;}if(t<c){f=(t-b)/(c-b);return 2;}f=1f;return 3;}
  public static float Round(float f){float k=1f-Mathf.Clamp01(f);return k*k*(3f-2f*k)*.55f;} // for the camera's `round`
 }
}
