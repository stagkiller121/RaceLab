using System;
using UnityEngine;
namespace CitiesStreetRacing {
 // v22, the car book in the race maker: the same car is the same sort of car there as in racer mode - what it is by name (CarBook.Read)
 // gives its type, the wheels that pull, its weight, and by class and category how it pulls, holds, stops and answers. Cars that are not
 // in the book (the bench, a model nobody has looked at yet) stay exactly as they were rolled. Any thread: the book is only read.
 public static partial class CarBook {
  static CarFacts Four(string model,bool police){CarFacts f=police?Duty(model):Of(model);return f==null||f.Bike?null:f;} // (the racing engine has no two-wheelers)
  internal static CarType TypeOn(string model,CarType rolled,bool police){CarFacts f=Four(model,police);return f==null||police?rolled:f.Type;} // (a police car keeps its pursuit chassis)
  // Which wheels pull. A racer who lives for drifting keeps the rear-wheel drive the roll gave him.
  internal static Drivetrain DriveOn(string model,Drivetrain rolled,float drift,CarType type,bool police){CarFacts f=Four(model,police);if(f==null||drift>.65f&&type!=CarType.Van)return rolled;return f.Drive==RmDrive.Front?Drivetrain.Front:f.Drive==RmDrive.All?Drivetrain.All:Drivetrain.Rear;}
  // What the class and the category make of it, times what was rolled. pull: power to weight; hold: added to the tyres' grip; stop: brakes; top: top speed; hand: how quickly it answers; roll: how far it leans; kg: its weight
  public struct Suit {public float Pull,Hold,Stop,Top,Hand,Roll,Kg,Wing;}
  static readonly float[] sPull={.88f,.97f,1.06f,1.15f},sHold={-.035f,-.01f,.015f,.04f},sStop={.94f,.98f,1.02f,1.06f},sTop={.96f,.99f,1.01f,1.03f},sHand={.9f,.97f,1.03f,1.1f},sRoll={1.15f,1.05f,.95f,.85f};
  //                                    tuner  sedan   SUV    exotic classic rally (v28)
  static readonly float[] kHold={        .015f,-.005f,-.03f,  .02f, -.03f, .01f},kStop={1.02f,.99f,.95f,1.03f,.94f,1.01f},kHand={1.06f,.95f,.85f,1.06f,.92f,1.08f},kRoll={.92f,1.05f,1.2f,.85f,1.12f,1.04f},kKg={1.05f,1.12f,1.2f,1.3f,1.05f,1.04f};
  public static Suit SuitOf(CarFacts f){int c=Mathf.Clamp(f.Class,0,3),k=f.Kind==CarKind.Rally?5:Mathf.Clamp((int)f.Kind,0,4);return new Suit{Pull=sPull[c],Hold=sHold[c]+kHold[k],Stop=sStop[c]*kStop[k],Top=sTop[c],Hand=sHand[c]*kHand[k],Roll=sRoll[c]*kRoll[k],Kg=kKg[k],Wing=f.Kind==CarKind.Exotic?.12f*c:c==3?.1f:0f};}
  // Put on a car just rolled (CarSetup.Roll, before its fuel and its gears are worked out).
  internal static void Put(CarSetup c,string model,bool police){CarFacts f=Four(model,police);if(f==null)return;Suit s=SuitOf(f);
   float m=s.Kg;c.Mass*=m;c.Iz*=m;c.Ix*=m;c.Iy*=m;c.SpringF*=m;c.SpringR*=m;c.DampF*=m;c.DampR*=m;c.BarF*=m/s.Roll;c.BarR*=m/s.Roll;c.LowForce*=m*Mathf.Lerp(1f,s.Pull,.5f);c.Power*=m*s.Pull;c.BrakeForce*=m*s.Stop; /* (heavier, and as strong for its weight) */
   c.MuF+=s.Hold;c.MuR+=s.Hold;c.Vtop=Math.Max(8f,c.Vtop*s.Top);c.SteerRate*=s.Hand;c.ClA+=s.Wing;}
 }
}
