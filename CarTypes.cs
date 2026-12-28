using System;
using UnityEngine;
namespace CitiesStreetRacing {
 // Car types (v13, 2026-11-01; user: "each class of cars get their own unique randomization of the suspension,
 // hydraulics, weight, speed, and acceleration. Like for trucks, they would have more weight, but more power going up a
 // hill or more traction going through dirt compared to something like an exotic class car").
 // A racer's car is one of these types, from its model (name, then size) and its racer class. Each type rolls its car
 // inside its own ranges (CarSetup.Roll): body weight and centre of gravity, ride height, spring and damper ranges,
 // suspension travel and roll stiffness, a chance of hydraulics, tyres (grip on tarmac, Loose: how much of the grip a
 // dirt road or grass takes away), drivetrain odds, power to weight, torque (the pull at low speed and up a hill), where
 // the engine makes its power, the gearbox, aero, driver aids, how much damage the body takes, the fuel tank and the odds
 // of an electric or hybrid car. The racer's own rolled stats (top speed, acceleration, grip, ...) still set the level;
 // the type sets the character.
 public enum CarType {Compact,Street,Tuner,Muscle,Exotic,Truck,Van,Rally,Police,Bike}
 public sealed class CarSpec {
  public string Name;
  // body: weight per cubic metre of the model's box (kg/m^3), centre of gravity height factor, ride height (m)
  public float Density,Cog,Ride;
  // suspension: ride frequency soft..stiff (Hz), damping ratio soft..stiff, travel factor, body roll soft..stiff
  // (degrees per g), chance of hydraulics
  public float HzLo,HzHi,ZetaLo,ZetaHi,Travel,RollSoft,RollStiff,Hydro;
  // tyres: grip added, load sensitivity added, cornering stiffness added, Loose (0 road tyres, 1 gravel tyres, below 0
  // low slicks that hate dirt)
  public float Mu,LoadSens,Stiff,Loose;
  // drivetrain odds (front, rear; the rest four-wheel drive) and the weight on the front axle for rear and all-wheel drive
  public float Fwd,Rwd,FrontRwd,FrontAwd;
  // engine: power to weight factor, low-speed pull factor, where the power peaks (share of the rev range), first gear's
  // top speed (share of the car's top speed), shift time (s), gears, top speed factor
  public float Power,Torque,Xp,First,Shift,Top;public int Gears;
  // drag factor, downforce range (m^2), odds of ABS, traction control, a limited-slip diff, brake factor, turbo odds,
  // steering speed factor
  public float Drag,ClLo,ClHi,Abs,Tc,Lsd,Brake,Turbo,SteerRate;
  // damage resistance (1 = as before; 1.4 takes 1/1.4 of the damage), fuel tank (litres), odds of electric, hybrid
  public float Tough,Fuel,Ev,Hybrid;
 }
 public static class CarTypes {
  static CarSpec S(string name,float density,float cog,float ride,float hzLo,float hzHi,float zLo,float zHi,float travel,float rollSoft,float rollStiff,float hydro,
   float mu,float loadSens,float stiff,float loose,float fwd,float rwd,float frontRwd,float frontAwd,float power,float torque,float xp,float first,float shift,int gears,float top,
   float drag,float clLo,float clHi,float abs,float tc,float lsd,float brake,float turbo,float steer,float tough,float fuel,float ev,float hybrid){
   return new CarSpec{Name=name,Density=density,Cog=cog,Ride=ride,HzLo=hzLo,HzHi=hzHi,ZetaLo=zLo,ZetaHi=zHi,Travel=travel,RollSoft=rollSoft,RollStiff=rollStiff,Hydro=hydro,
    Mu=mu,LoadSens=loadSens,Stiff=stiff,Loose=loose,Fwd=fwd,Rwd=rwd,FrontRwd=frontRwd,FrontAwd=frontAwd,Power=power,Torque=torque,Xp=xp,First=first,Shift=shift,Gears=gears,Top=top,
    Drag=drag,ClLo=clLo,ClHi=clHi,Abs=abs,Tc=tc,Lsd=lsd,Brake=brake,Turbo=turbo,SteerRate=steer,Tough=tough,Fuel=fuel,Ev=ev,Hybrid=hybrid};}
  // (the Street, Tuner, Muscle and Exotic rows keep the v12 numbers for those classes where there were any)
  public static readonly CarSpec[] Specs={
   //  name       dens  cog  ride   Hz lo/hi    zeta lo/hi  trav roll s/s  hydro  mu   ls   stf  loose  fwd  rwd  fR   fA   pow  torq xp   1st  shift g  top  drag clLo clHi abs  tc   lsd  brk  turbo steer tough fuel ev   hyb
   S("compact", 120f,1f,  0f,    1.3f,2.5f, .22f,.48f, 1f, 5.5f,2f, .04f, 0f,  0f,  0f,  .05f, .8f, .12f,.52f,.54f,.85f,.9f, .78f,.27f,.28f,5,.97f,1f,  0f, 0f,  .7f, .9f, .2f, 1f,  .35f,1f,  .9f, 45f,.14f,.1f),
   S("street",  118f,1f,  0f,    1.1f,2.6f, .2f, .52f, 1f, 5.5f,1.6f,.1f, 0f,  0f,  0f,  .1f,  .65f,.35f,.5f, .54f,1f,  1f,  .72f,.26f,.3f, 6,1f,  1f,  0f, 0f,  .65f,.85f,.3f, 1f,  .3f, 1f,  1f,  60f,.1f, .12f),
   S("tuner",   108f,.96f,-.015f,1.7f,3f,   .3f, .6f,  .85f,4f,1.3f, .06f, .04f,0f,  1f,  .05f, .35f,.35f,.5f, .54f,1.03f,.92f,.86f,.24f,.18f,6,1f, .95f,0f, .2f, 1f,  .85f,.55f,1.03f,.55f,1.05f,.95f,55f,.04f,.06f),
   S("muscle",  128f,1f,  0f,    1.1f,2.3f, .18f,.45f, 1f, 6f,2.2f,  .22f, 0f,  0f,  -1f, .1f,  0f,  1f,  .54f,.54f,1.05f,1.22f,.6f,.3f, .32f,6,1f,  1.05f,0f,.05f,.6f, .6f, .55f,.97f,.15f,.95f,1.15f,75f,.03f,.02f),
   S("exotic",  96f, .85f,-.03f, 1.9f,3.2f, .32f,.62f, .75f,3.5f,1.1f,.08f, .08f,0f,  2f,  -.25f,0f,  .55f,.42f,.44f,1.12f,1.05f,.84f,.22f,.09f,7,1.04f,.9f,.4f, 1f,  1f,  .9f, 1f,  1.06f,.4f,1.1f, .85f,80f,.1f, .25f),
   S("truck",   112f,1.08f,.1f,   1f,1.8f,   .22f,.42f, 1.7f,7.5f,3.5f,.12f, -.07f,.02f,-3f, .6f,  0f,  .25f,.55f,.56f,.95f,1.5f,.48f,.2f, .38f,6,.88f,1.3f, 0f, 0f,  .9f, .8f, .7f, .92f,.45f,.85f,1.4f, 95f,.1f, .08f),
   S("van",     92f, 1.18f,.04f,  1.1f,1.7f, .22f,.4f,  1.3f,7f,3.5f,  .05f, -.08f,.03f,-3f, .3f,  .5f, .45f,.52f,.54f,.72f,1.2f, .55f,.25f,.36f,5,.84f,1.35f,0f, 0f,  .9f, .9f, .15f,.88f,.35f,.85f,1.25f,85f,.14f,.05f),
   S("rally",   110f,1f,  .03f,  1.4f,2.3f, .28f,.5f,  1.6f,5f,2.2f,  0f,   .02f,0f,  -1f, 1f,   .1f, .1f, .52f,.54f,1f,  1.1f, .76f,.22f,.14f,6,.98f,1.05f,.05f,.25f,.5f,.4f, 1f,  1f,  .6f, 1.05f,1.1f,65f,0f,  .05f),
   S("police",  118f,1f,  0f,    1.6f,2.8f, .3f, .6f,  1f, 4.5f,1.6f,0f,   .03f,0f,  1f,  .15f, .2f, .6f, .52f,.54f,1f,  1.05f,.7f, .25f,.22f,6,1f,  1.02f,0f,.05f,1f,  1f,  .8f, 1.05f,.3f, 1f,  1.15f,70f,.05f,.1f),
   // (v21: racer mode only - Of never gives it, the racing engine has no two-wheelers)
   S("motorcycle",118f,1f,0f,    1.6f,2.8f, .3f, .6f,  1f, 4.5f,1.6f,0f,   .03f,0f,  0f,  0f,   0f,  1f,  .5f, .5f, 1.1f,1f,   .8f, .24f,.14f,6,1f,  .8f, 0f,.05f,.9f, .7f, 0f, 1f,   .05f,1.1f,.8f, 18f,.05f,0f)};
  public static CarSpec Spec(CarType t){return Specs[Mathf.Clamp((int)t,0,Specs.Length-1)];}
  public static string Name(CarType t){return Spec(t).Name;}
  // The type of a car: from its model's name first (a pickup, an SUV, a van, a rally car), then its size (tall and wide:
  // a truck or SUV; taller and long: a van), else from its racer class (Street: a compact when short, Tuner, Muscle,
  // Exotic). A police car is a pursuit saloon unless it is an SUV or a van.
  public static CarType Of(string model,Vector3 size,int cls,bool police=false){
   string n=(model??"").ToLowerInvariant();
   CarType t;
   if(Word(n,"rally","wrc","dakar","baja"))t=CarType.Rally;
   else if(Word(n,"van","bus","minibus","minivan","transit","sprinter","camper"))t=CarType.Van;
   else if(Word(n,"truck","pickup","suv","jeep","4x4","offroad","hummer","landcruiser","raptor","f150","silverado","bronco","wrangler","tundra","tacoma"))t=CarType.Truck;
   else if(size.y>=2.05f&&size.z>=4.4f)t=CarType.Van;
   else if(size.y>=1.68f&&size.x>=1.75f)t=CarType.Truck;
   else if(police)t=CarType.Police;
   else switch(Mathf.Clamp(cls,0,3)){case 0:t=size.z<4.05f?CarType.Compact:CarType.Street;break;case 1:t=CarType.Tuner;break;case 2:t=CarType.Muscle;break;default:t=CarType.Exotic;break;}
   return t;}
  // a word of the name: the whole word, or the word with a number after it ("pickup01", "van2")
  static bool Word(string n,params string[] words){
   int i=0;while(i<n.Length){while(i<n.Length&&!char.IsLetterOrDigit(n[i]))i++;int j=i;while(j<n.Length&&char.IsLetterOrDigit(n[j]))j++;
    if(j>i){string tok=n.Substring(i,j-i);foreach(string w in words){if(tok==w)return true;if(tok.Length>w.Length&&tok.StartsWith(w,StringComparison.Ordinal)){bool digits=true;for(int q=w.Length;q<tok.Length;q++)if(!char.IsDigit(tok[q])){digits=false;break;}if(digits)return true;}}}
    i=j;}
   return false;}
 }
}
