using System;
using System.Collections.Generic;
using UnityEngine;
namespace CitiesStreetRacing {
 // v29: what a driver is known for. Always the same for the same name, seen in how they drive and told in the lists.
 public enum RmStyle:byte {None,Alleys,Weaver,Drifter,Bruiser,Blocker,Sprinter,Smooth}
 public static class RmKnownFor {
  public static readonly string[] Names={"","Alley expert","Traffic weaver","Drifter","Bruiser","Blocker","Nitro sprinter","Smooth driver"};
  // From the character he has anyway: what stands out most, now and then something else.
  public static RmStyle Of(RmNature n,System.Random r){if(n.Drift>.72f)return RmStyle.Drifter;double x=r.NextDouble();if(n.Aggro>.74f&&x<.7)return RmStyle.Bruiser;if(n.Block>.76f&&x<.7)return RmStyle.Blocker;if(n.Cool>.72f&&n.Bold<.2f&&x<.6)return RmStyle.Smooth;x=r.NextDouble();return x<.34?RmStyle.Alleys:x<.68?RmStyle.Weaver:x<.86?RmStyle.Sprinter:RmStyle.None;}
 }
}
