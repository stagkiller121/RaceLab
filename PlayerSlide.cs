using System;
using UnityEngine;
namespace CitiesStreetRacing {
 // v22, the player's own car in a Race maker race: a slide that can be held. On the racing engine a pull at the handbrake swung every car
 // right round to a stop. With the driving help on Easy or Normal the front wheels follow the slide and the nose stands at an angle
 // the steering asks for: into the bend wider, against it out again; Real leaves it to the player. Never for the AI's cars.
 // Simulation thread (PlayerDrive.Control, every sub-step); plain maths.
 public static class PlayerSlide {
  public static volatile int Help=RmCar.Normal; // set on the Unity thread (PlayerSeat)
  public const float From=.14f; // radians of slide before it does anything
  // steer: what the player asks for (-1..1); lockNow: how far the wheels turn at this speed. Leaves the steering and a little of the turning changed.
  public static void Hold(CarSetup c,CarState st,float steer,float throttle,float lockNow,float dt){int help=Help;if(help==RmCar.Real||st.Air||st.Reverse||st.U<3f)return;float speed=Mathf.Sqrt(st.U*st.U+st.V*st.V),a=Math.Abs(st.Slip);if(speed<5f||a<From||!RmMath.Ok(st.R+st.Slip+steer))return;
   float sg=-Mathf.Sign(st.Slip),into=steer*sg,most=c.Type==CarType.Truck||c.Type==CarType.Van?.36f:c.Drive==Drivetrain.Front?.42f:c.Type==CarType.Tuner||c.Type==CarType.Muscle||c.Type==CarType.Rally?.64f:.52f,want=(into>=0f?Mathf.Lerp(.55f,1f,into):Mathf.Lerp(.55f,-.5f,-into))*most*Mathf.Lerp(.35f,1f,Mathf.Clamp01(throttle));if(help==RmCar.Easy)want=st.Handbrake?want*.6f:0f;
   float how=Mathf.Clamp01((a-From)/.12f),over=a-want,path=st.Ay/speed; /* (how fast its way turns) */
   st.SteerCmd=Mathf.Clamp(Mathf.Lerp(st.SteerCmd,st.Slip-sg*over*1.5f,how),-c.SteerMax,c.SteerMax);
   float to=path+Mathf.Clamp(-sg*over*5f,-2.4f,2.4f);st.R=Mathf.Lerp(st.R,to,(1f-Mathf.Exp(-7f*dt))*how);
   if(throttle>.4f&&!st.Handbrake){float push=Mathf.Min(2.2f,.35f*st.Throttle*c.Power/c.Mass/Mathf.Max(8f,speed))*how*dt/speed;st.U+=st.U*push;st.V+=st.V*push;} /* (its tyres turn more of the engine into speed than sliding ones would) */}
 }
}
