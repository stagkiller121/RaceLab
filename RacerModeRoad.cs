using System;
using System.Collections.Generic;
using UnityEngine;
namespace CitiesStreetRacing {
 // v21, how it drives: the city's weather on its roads, and the crew mate's part in a race. The driving itself is in
 // RacerModeCar.cs (RmCar.Wet, Blown, Bank, Fell), the other drivers' share in RacerModePilot.cs (Rain, Mate).
 public static class RmRain {
  // How wet the roads are (0-1) from the game's rain and what still lies on the ground; as the spray is drawn (RaceFx.Weather). Where it snows: only while it falls.
  public static float Of(float rain,float ground,bool snow){float w=snow?rain*.8f:Math.Max(rain,ground*.7f);if(!RmMath.Ok(w)||w<.03f)return 0f;return Mathf.Clamp01(w);}
  // From one to the other in a second or so (out of a tunnel): no step in the grip.
  public static float Ease(float now,float to,float dt){return RmMath.Ok(now)?Mathf.MoveTowards(now,to,dt*1.2f):to;}
 }
 public sealed partial class RacerMode {
  sealed partial class Ride {internal bool Roofed;} // under ground: dry there
  float rain,rainAt,roofAt;bool rainTold;int roadErrors;
  partial void OnEnter_Road(){FeelIn();rainAt=roofAt=0f;rainTold=false;rain=0f;}
  partial void OnRace_Road(){FeelRace();try{Weather_();Roofs();Mates();for(int k=0;k<rides.Count;k++){Ride r=rides[k];r.C.Wet=r.Roofed?0f:rain;}}catch(Exception ex){RoadError(ex);}}
  partial void OnFrame_Road(float dt){FeelFrame(dt);try{
    if((rainAt-=dt)<=0f){rainAt=1f;Weather_();Mates();}if((roofAt-=dt)<=0f){roofAt=.25f;Roofs();}
    for(int k=0;k<rides.Count;k++){Ride r=rides[k];float to=r.Roofed?0f:rain;if(springs.Count>0)to=Math.Max(to,Puddle(r.C.P));if(r.C.Wet!=to)r.C.Wet=RmRain.Ease(r.C.Wet,to,dt);}
    if(!rainTold&&me.C.Wet>.25f&&me.C.Speed>9f&&phase!=Phase.Count){rainTold=true;Popup("WET ROAD: BRAKE EARLIER",3.5f,new Color(.6f,.8f,1f));}}catch(Exception ex){RoadError(ex);}}
  void RoadError(Exception ex){if(roadErrors++<5)Debug.LogWarning("[RaceLab] Racer mode, the weather on the road: "+ex);}
  void Weather_(){WeatherManager m=WeatherManager.instance;rain=RmRain.Of(m.m_currentRain,m.m_groundWetness,m.m_properties!=null&&m.m_properties.m_rainIsSnow);}
  void Roofs(){TerrainManager t=TerrainManager.instance;for(int k=0;k<rides.Count;k++){Ride r=rides[k];if(!RmMath.Ok(r.C.P))continue;r.Roofed=t.SampleDetailHeightSmooth(r.C.P)>r.C.P.y+4.5f;}}
  // What the drivers have to know: the weather, and whose side they are on.
  void Mates(){for(int k=0;k<rides.Count;k++){Ride r=rides[k];if(r.Pilot==null)continue;r.Pilot.Rain=rain;r.Pilot.Mate=r.Tag=="mate";r.Pilot.Friend=me.Slot+1;}}
 }
}
