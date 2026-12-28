using System;
using System.Collections.Generic;
using UnityEngine;
using CitiesStreetRacing;
public static partial class VerifyHarmony {
 // The body eased onto the road after a landing: only in the picture, gone within a quarter of a second, never on a level road.
 static void V21_LastTwoCopies(){if(TwoCopies.Down)Fail("stands down without a second copy");if(TwoCopies.Yield(false,true,false)||TwoCopies.Yield(false,true,true))Fail("one copy alone stands down");if(!TwoCopies.Yield(true,false,false)||!TwoCopies.Yield(true,false,true))Fail("runs beside an older copy");if(TwoCopies.Yield(true,true,false))Fail("neither of two new copies starts");if(!TwoCopies.Yield(true,true,true))Fail("both of two new copies start");Require(true,"two copies: exactly one runs");}
 static void V21_LastEase(){RmInput gas=new RmInput{Throttle=1f};RmWorld w=new RmWorld();foreach(CarType t in Enum.GetValues(typeof(CarType))){RmCar c=RmNew(t);RmRun(c,w,gas,2f);if(c.Ease!=0f)Fail("easing on a level road: "+t);c.Ease=.2f;Vector3 p=c.P;RmCar d=RmNew(t);RmRun(d,w,gas,2f);RmRun(c,w,gas,.25f);RmRun(d,w,gas,.25f);if((c.P-d.P).sqrMagnitude>0f||c.Yaw!=d.Yaw)Fail("easing changes how a "+t+" drives");if(Math.Abs(c.Ease)>.002f)Fail("easing lasts too long: "+t+" "+c.Ease);RmRun(c,w,gas,1f);if(c.Ease!=0f)Fail("easing never ends: "+t);c.Ease=.1f;c.Put(Vector3.zero,0f);if(c.Ease!=0f)Fail("easing after being put back: "+t);c.Ease=float.NaN;if(c.Sane)Fail("easing that is no number goes unseen");}
  Require(true,"landing: the picture is eased, the driving is not");}
}
