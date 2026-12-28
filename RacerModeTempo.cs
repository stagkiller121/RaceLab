using System;
using UnityEngine;
namespace CitiesStreetRacing {
 // v25.1: the city's clock and its traffic while the player races (user: "Make it to where the world space speed goes to the lowest
 // (normal) speed when the player is in Racer Mode, because when the speed is higher, all traffic cars end up being faster than
 // the actual racing cars").
 // The clock: racer mode has always put the city's speed on 1, but another mod can change what the game makes of that afterwards.
 // Here it is held where the game asks for it, after everybody else. In a chase that goes on in the city (Loose) the player builds
 // and picks the speed: their car follows it up to 4 times, so the city goes no faster than that either.
 // The traffic: even at speed 1 the game's cars do 30 m/s (108 km/h) where 50 is allowed and 60 m/s where 100 is. While the player
 // is at the wheel they keep to about what is allowed. What is slow already (a bend, a stop, a queue) stays as it was.
 public static class RmTempo {
  public const float Slow=2f,Part=.4f; // in the game's own measure: metres in one step of a car 
  public const float Step=16f/60f; // the real seconds of that at normal speed: 16 of the game's frames, 60 of them a second (CarPhysics.StepSeconds is the clock of the city's own races, on which 8 metres a step are the 50 km/h of the sign)
  public static float Cruise(float most){return most>Slow?Slow+(most-Slow)*Part:most;}
  public static int Clock(int speed,bool on,bool loose){return on?Math.Min(speed,1):loose?Math.Min(speed,4):speed;} // 0: paused, stays so
  // (the game's getter, any thread)
  public static void Final(ref int __result){if(__result>1)__result=Clock(__result,RacerMode.On,RacerMode.Loose);}
  // One car of the city is about to choose its speed (the simulation's thread, or several). Not: lights and siren, racers.
  public static bool Calm(ushort id,ref Vehicle v){return RacerMode.On&&RmMore.On(Mo.Calm)&&(v.m_flags&Vehicle.Flags.Emergency2)==0&&!Street.IsRacer(id);}
 }
}
