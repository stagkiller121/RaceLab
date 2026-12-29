using System;
using UnityEngine;
namespace CitiesStreetRacing {
 // v34: the three cameras while driving: close behind the car, far behind it, and from its bumper. (Until v33 there were a view
 // over the hood and one from the driver's seat with modelled gauges as well; the player asked for both to go.)
 public static class RmViews {
  public const int Near=0,Far=1,Bumper=2,Count=3;public static readonly string[] Names={"chase","far chase","bumper"};
  public static int Next(int view){return view<0||view>=Count-1?Near:view+1;}
  // From the car's middle at the road to the camera in its bumper.
  public static Vector3 Eye(Vector3 size){return new Vector3(0f,size.y*.5f,size.z*.5f+.1f);}
 }
 public sealed partial class RacerMode {
  bool inside; // the picture is taken from the car itself (RacerModeCamera.cs)
  bool OwnHidden{get{return inside&&!lookBack&&!garage&&!BikeFallen;}}
  static readonly Quaternion none=new Quaternion(0f,0f,0f,1f);
  partial void OnLeave_Dash(){inside=false;HallLeave();}
  partial void HallLeave(); // (RacerModeHall.cs)
 }
}
