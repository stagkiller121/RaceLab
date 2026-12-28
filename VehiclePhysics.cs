using System;
using UnityEngine;
namespace CitiesStreetRacing {
 // Vehicle dynamics (racing engine v4, 2026-10-30; user: "create your own super advanced version ... your own physics
 // engine ... the racers ... with their random suspension, weight, speed, and braking").
 //
 // Every racer is a sprung body on four tyres:
 // - The body: mass, wheelbase, track, centre of gravity height and weight distribution, yaw/pitch/roll inertia.
 // - Suspension, one spring and damper per wheel, plus anti-roll bars, roll centres and anti-dive/anti-squat geometry.
 //   The body heaves, pitches and rolls on it, and that moves the weight between the wheels (with the springs' own lag).
 // - Tyres: grip falls off as the load grows (so load transfer matters), a Pacejka-style side force against slip angle,
 //   and a friction ellipse that shares grip between braking/driving and turning. Wheels without ABS lock and slide;
 //   driven wheels without traction control spin up and let the tail go.
 // - Engine power against speed (traction limited at low speed, rev limiter at the racer's top speed), drag and
 //   downforce, rolling resistance, brakes with a front/rear bias, gravity along hills, and wheels that leave the road
 //   over crests when the road falls away faster than gravity.
 // v13 (2026-11-01; user: "Let's do the physics list first"):
 // - Car types (CarTypes.cs): each rolls its own ranges - trucks heavy, torquey, tall and good on dirt; exotics light,
 //   low, stiff and poor off the tarmac; hydraulics on some (adjustable ride height, stiffer roll).
 // - A gearbox: 1-7 gears, an engine with its own torque curve (peaking low in a truck, high in an exotic), shift times
 //   with the drive cut, kickdown; an electric car has one gear and its full pull from standstill; a hybrid a boost.
 // - Each wheel spins at its own speed: a wheel that locked stays locked until the brake eases below what the sliding
 //   tyre gives back, a spun-up wheel keeps spinning until the throttle comes down (the tyre slides at less than its
 //   peak, so it takes less to keep it sliding than to break it loose); a spinning wheel revs the engine to the limiter.
 // - Tyre temperature per wheel: cold at the start, at their best warm, greasy when cooked by sliding (a long drift).
 // - Brakes heat per axle (hot fronts move the braking to the rear, cooked rears the other way).
 // - Fuel (its weight burns off, a car can run dry) or a battery (an electric car or a hybrid; braking charges it).
 // - The road under each wheel: dirt, grass, gravel shoulders, kerbs, paint lines and tram rails in the wet, potholes
 //   on worn roads, puddles and the gutter (aquaplaning) - RaceCourse.Ground.
 // - Tipping onto two wheels and rolling over (tall cars: high centre of gravity on a narrow track; a kerb strike
 //   sideways trips them), take-offs that keep their pitch in the air, nose- or tail-first landings, bottoming out.
 // Nothing here touches the game: it runs the same in the bench (bench.ps1) as in Cities: Skylines.
 //
 // Units: SI, in the game's world time. A vehicle step is 16 simulation frames; in it a car on a 50 km/h road covers
 // 8 m (the game's speed units are metres per step), so a step is 0.576 s of world time. Game speeds convert with
 // StepSeconds. Each step is integrated in SubSteps sub-steps.
 public enum Drivetrain {Front,Rear,All}
 public sealed class CarSetup {
  // body: kg; CoG to front axle A and rear axle B, track, CoG height (m); yaw, roll, pitch inertia (kg m^2); half size
  public float Mass,A,B,Track,Height,Iz,Ix,Iy,HalfLength,HalfWidth;
  // suspension: per wheel spring (N/m) and damper (N s/m) front/rear; anti-roll bars (N/m on the left-right
  // compression difference); roll centre heights (m); anti-dive / anti-squat share; bump travel past static (m)
  public float SpringF,SpringR,DampF,DampR,BarF,BarR,RollCentreF,RollCentreR,AntiDive,AntiSquat,Travel;
  // tyres: peak friction front/rear, cornering stiffness per unit load (1/rad), Pacejka shape, load sensitivity
  public float MuF,MuR,Stiffness,Shape,LoadSens;
  // engine: peak power (W), wheel force cap in first gear (N), rev-limited top speed (m/s); drivetrain
  public float Power,LowForce,Vtop;public Drivetrain Drive;
  // brakes: total force (N), front share; driver aids
  public float BrakeForce,BrakeFront;public bool Abs,Traction;
  // aero: drag area, downforce area (m^2), front share of the downforce
  public float CdA,ClA,AeroFront;
  // steering: road-wheel lock (rad), rate (rad/s)
  public float SteerMax,SteerRate;
  // v7: turbo lag (s for the boost to build after the throttle goes down; 0 = no turbo)
  public float Turbo;
  // v9: the differential on the driven axle(s) of a car without traction control: how many times the inside wheel's
  // drive the loaded one can take. 1 an open diff: out of a tight bend the unloaded inside wheel spins up and the
  // outside one pushes no harder (a one-wheel peel); 2-4 a limited-slip diff puts the power down.
  public float Diff=1f;
  // v12 rally: gravel tyres. v13: the car's Loose (below) is at least 1 with them.
  bool dirt;public bool DirtTyres{get{return dirt;}set{dirt=value;if(value)Loose=Math.Max(Loose,1f);}}
  // v13: the car's type; how much of the grip a loose surface (dirt, grass, gravel) leaves its tyres (LooseGrip);
  // hydraulics (0 none, .5-1 their strength): stiffer roll and a ride height the car sets itself
  public CarType Type=CarType.Street;public float Loose,Hydro,Ride;
  public float Sprint; // v13: the gearing character, -1 top speed .. +1 sprinter (Roll)
  // v13 gearbox: gears, each gear's top speed at the rev limiter (m/s), where the engine makes its peak power (share of
  // the rev range), first gear's share of top speed, the time a shift cuts the drive (s); torque curve constants
  public int Gears=1;public float[] GearTop=new float[0];public float Xp=.72f,First=.26f,ShiftTime=.3f;float tqA,tqXt,tqNorm=1f;
  // v13 energy: electric (one gear, a battery) or a hybrid (a battery boost); the fuel tank and what it starts with (l),
  // the battery's size (kWh)
  public bool Electric,Hybrid;public float FuelCap=60f,FuelStart=30f,BatteryKWh=0f;
  // v13 the body: how much damage it takes (1/Tough of it), its weight without fuel, the clean drag and downforce,
  // damage per corner: spring and damper left (RaceEngine sets these as the corners are hit)
  public float Tough=1f,DryMass,CdA0,ClA0;public readonly float[] SpringMul={1f,1f,1f,1f},DampMul={1f,1f,1f,1f};
  // derived: wheelbase, static load per wheel front/rear (N), static spring compression front/rear (m)
  public float L,StaticF,StaticR,CompF,CompR;
  public void Derive(){L=A+B;StaticF=Mass*CarPhysics.G*B/L*.5f;StaticR=Mass*CarPhysics.G*A/L*.5f;CompF=StaticF/SpringF;CompR=StaticR/SpringR;}
  public float Spring(int w){return (w<2?SpringF:SpringR)*SpringMul[w];}
  public float Damper(int w){return (w<2?DampF:DampR)*DampMul[w];}
  public float StaticLoad(int w){return w<2?StaticF:StaticR;}
  public float StaticComp(int w){return (w<2?StaticF:StaticR)/Math.Max(1f,Spring(w));} // (v13: with the corner's own spring - a damaged one sags by CarState.Sag only, not twice)
  public float Px(int w){return w<2?A:-B;}            // wheel position: forward of the CoG
  public float Py(int w){return (w&1)==0?-Track*.5f:Track*.5f;} // to the right of the CoG (0 FL, 1 FR, 2 RL, 3 RR)
  public bool Driven(int w){return Drive==Drivetrain.All||(Drive==Drivetrain.Front)==(w<2);}
  public float DriveShare(int w){if(Drive==Drivetrain.All)return w<2?.2f:.3f;return Driven(w)?.5f:0f;}
  public float Slide{get{return Mathf.Sin(Shape*Mathf.PI*.5f);}} // sliding friction / peak friction
  // The gears' top speeds (first gear First of the top speed, the rest spaced evenly in ratio) and the torque curve.
  public void Gearing(){int n=Math.Max(1,Gears);GearTop=new float[n];float top=Vtop*1.004f;
   for(int g=0;g<n;g++)GearTop[g]=n==1?top:top*Mathf.Pow(Mathf.Clamp(First,.12f,.6f),(n-1-g)/(float)(n-1));
   tqXt=.6f*Xp;tqA=1f/(.96f*Xp*Xp);tqHold=0f;float d0=Xp-tqXt;tqHold=.82f*Xp*(1f-tqA*d0*d0);tqNorm=Electric?.3f:Xp*Torque(Xp);}
  float tqHold;
  // Engine torque against engine speed (share of the rev range, 0-1, past 1 in top gear on nitro or in a tow): an
  // engine's hump peaking at 0.6 of the power peak, and past the power peak at least 82% of that power held to the
  // limiter (bench: a truck's low-revving engine fell to nothing at the top of each gear and its gearbox hunted up a
  // hill); an electric motor's flat pull to 30%, then constant power.
  public float Torque(float x){if(Electric)return x<.3f?1f:.3f/Math.Max(.3f,x);float d=x-tqXt,t=Math.Max(.3f,1f-tqA*d*d);if(x>Xp&&tqHold>0f)t=Math.Max(t,tqHold/x);return t;}
  public float TorqueNorm{get{return tqNorm;}}
  public string Describe(){int pi=Index();return ClassLetter(pi)+" "+pi+" · "+CarTypes.Name(Type)+", "+Mathf.RoundToInt(Mass)+" kg, "+Mathf.RoundToInt(Power/745.7f)+" hp"+(Electric?" electric":Hybrid?" hybrid":"")+(Turbo>0f?" turbo":"")+", "+(Drive==Drivetrain.Front?"FWD":Drive==Drivetrain.Rear?"RWD":"AWD")+(Gears>1?" "+Gears+"-speed":"")+(Sprint>.35f?" sprinter":Sprint< -.35f?" long-geared":"")+", top "+Mathf.RoundToInt(Vtop*3.6f)+" km/h, "
   +(Mathf.Sqrt(SpringF/(Mass*B/L*.5f))/(2f*Mathf.PI)).ToString("F1")+" Hz springs"+(Hydro>0f?" hydraulics":"")+", grip "+MuF.ToString("F2")+", brakes "+(BrakeForce/(Mass*CarPhysics.G)).ToString("F2")+" g "+Mathf.RoundToInt(BrakeFront*100f)+"% front"+(Abs?" ABS":"")+(Traction?" TC":Diff>1.01f?" LSD":" open diff");}

  // Performance index (100-999) and its class (D, C, B, A, S), from power to weight, grip, top speed, brakes, downforce.
  public int Index(){float pw=Mathf.Clamp01((Power/Mass-50f)/230f),grip=Mathf.Clamp01(((MuF+MuR)*.5f-.85f)/.55f),top=Mathf.Clamp01((Vtop-13f)/10f),brk=Mathf.Clamp01((BrakeForce/(Mass*CarPhysics.G)-1.05f)/.55f),aero=Mathf.Clamp01(ClA);
   return Mathf.Clamp(100+(int)(899f*(.34f*pw+.26f*grip+.24f*top+.1f*brk+.06f*aero)),100,999);}
  public static string ClassLetter(int pi){return pi>=850?"S":pi>=700?"A":pi>=550?"B":pi>=400?"C":"D";}
  // A racer's car: its body from the model's size, its type (CarTypes: from the model's name, its size and the racer's
  // class) and its rolled stats (RacerStats), each with its own random spread inside the type's ranges. u() returns
  // uniform random numbers in [0,1). model: the car model's name (null: by size and class only); police: a pursuit car.
  public static CarSetup Roll(RacerStats s,Vector3 size,float wheelBase,float gauge,Func<float> u,string model=null,bool police=false){
   int k=Mathf.Clamp(s.Class,0,3);CarSetup c=new CarSetup();
   float len=Mathf.Clamp(size.z,3.2f,8f),wid=Mathf.Clamp(size.x,1.4f,2.6f),hei=Mathf.Clamp(size.y,1.1f,3.2f);
   c.Type=CarBook.TypeOn(model,CarTypes.Of(model,new Vector3(wid,hei,len),k,police),police);CarSpec p=CarTypes.Spec(c.Type);
   // weight: the body's volume at the type's density, +-10% random
   c.Mass=Mathf.Clamp(len*wid*hei*p.Density*(.9f+.22f*u()),700f,4200f);
   // drivetrain by type (drift-happy racers rear-wheel drive, but not in a van) and the weight distribution that goes with it
   float r=u();c.Drive=r<p.Fwd?Drivetrain.Front:r<p.Fwd+p.Rwd?Drivetrain.Rear:Drivetrain.All;
   if(s.Drift>.65f&&c.Type!=CarType.Van)c.Drive=Drivetrain.Rear;
   c.Drive=CarBook.DriveOn(model,c.Drive,s.Drift,c.Type,police);
   float front=c.Drive==Drivetrain.Front?.6f+.05f*u():c.Drive==Drivetrain.All?p.FrontAwd+.05f*u():p.FrontRwd+.06f*u();
   float L=Mathf.Clamp(wheelBase>1.5f?wheelBase:len*.6f,2.1f,4.2f);c.Track=Mathf.Clamp(gauge>1f?gauge:wid*.84f,1.3f,2.1f);
   c.A=L*(1f-front);c.B=L*front;
   // ride height (trucks up on their springs, exotics low) into the centre of gravity
   c.Ride=p.Ride*(.7f+.6f*u());c.Height=Mathf.Clamp(hei*.36f*p.Cog*(.95f+.1f*u())+c.Ride,.34f,1.3f);
   c.Iz=c.Mass*c.A*c.B*(.95f+.1f*u());c.Iy=c.Mass*c.A*c.B*.85f;c.Ix=c.Mass*(.1f*c.Track*c.Track+.15f*c.Height*c.Height);
   c.HalfLength=len*.5f;c.HalfWidth=wid*.5f;
   // suspension: Suspension 0 = soft (low ride frequency, light damping, big roll), 1 = stiff, inside the type's range
   float S=Mathf.Clamp01(s.Suspension);float ff=Mathf.Lerp(p.HzLo,p.HzHi,S)+.3f*(u()-.5f),fr=ff*(1.04f+.12f*u());
   float mf=c.Mass*front*.5f,mr=c.Mass*(1f-front)*.5f,wf=2f*Mathf.PI*ff,wr=2f*Mathf.PI*fr;
   c.SpringF=mf*wf*wf;c.SpringR=mr*wr*wr;float zeta=Mathf.Lerp(p.ZetaLo,p.ZetaHi,S)+.08f*(u()-.5f);c.DampF=2f*zeta*mf*wf;c.DampR=2f*zeta*mr*wr;
   c.RollCentreF=.03f+.06f*u();c.RollCentreR=.08f+.1f*u();c.AntiDive=.12f+.22f*u();c.AntiSquat=.08f+.25f*u();c.Travel=(.08f+.07f*(1f-S))*p.Travel;
   // hydraulics on some (lowriders, air ride): stiffer roll and anti-dive, and a ride height it sets (Tick)
   if(u()<p.Hydro){c.Hydro=.5f+.5f*u();c.AntiDive=Math.Min(.6f,c.AntiDive+.2f*c.Hydro);c.AntiSquat=Math.Min(.6f,c.AntiSquat+.2f*c.Hydro);}
   // anti-roll bars: total roll stiffness for the type's soft..stiff body roll (deg/g), split front/rear (the balance)
   float arm=Math.Max(.15f,c.Height-(c.RollCentreF+c.RollCentreR)*.5f),grad=Mathf.Max(.8f,(p.RollSoft-(p.RollSoft-p.RollStiff)*S)*(1f-.3f*c.Hydro))*Mathf.Deg2Rad;
   float total=c.Mass*G*arm/grad,share=.5f+.14f*u()+(c.Drive==Drivetrain.Front?.04f:0f),t2=c.Track*c.Track;
   float rollF=Math.Max(c.SpringF*t2*.5f,total*share),rollR=Math.Max(c.SpringR*t2*.5f,total*(1f-share));
   c.BarF=(rollF-c.SpringF*t2*.5f)/t2;c.BarR=(rollR-c.SpringR*t2*.5f)/t2;
   // tyres
   float mu=.88f+.38f*Mathf.Clamp01(s.Grip)+p.Mu+.04f*(u()-.5f);
   c.MuF=mu;c.MuR=mu*(1f-.12f*Mathf.Clamp01((s.Drift-.4f)/.6f));c.Stiffness=Math.Max(10f,17f+9f*Mathf.Clamp01(s.Handling)+p.Stiff);
   c.Shape=1.36f+.24f*(1f-Mathf.Clamp01(s.Drift));c.LoadSens=.07f+.07f*(1f-Mathf.Clamp01(s.Grip))+p.LoadSens;c.Loose=p.Loose+.1f*(u()-.5f);
   // engine: power to weight (W/kg) from acceleration; first-gear pull (the type's torque: a truck pulls hard low down
   // and up a hill); top speed from the racer's top speed
   float acc=Mathf.Clamp01(s.Accel);c.Power=c.Mass*(50f+230f*acc*acc)*p.Power*(.95f+.1f*u());c.LowForce=c.Mass*G*(.5f+.5f*acc)*p.Torque;
   c.Vtop=Math.Max(8f,s.Top/StepSecondsRef*p.Top)*Mathf.Clamp(TopScale,.5f,2.5f);
   // brakes and aids
   c.BrakeForce=c.Mass*G*(1.05f+.55f*Mathf.Clamp01(s.Brakes))*p.Brake;c.BrakeFront=.6f+.12f*u()+(c.Drive==Drivetrain.Front?.03f:0f);
   c.Abs=u()<p.Abs;c.Traction=s.Drift<.55f&&u()<p.Tc;
   // aero
   c.CdA=wid*hei*.82f*(.3f+.08f*u())*p.Drag;c.ClA=Mathf.Lerp(p.ClLo,p.ClHi,u());c.AeroFront=.42f+.1f*u();
   c.SteerMax=.58f;c.SteerRate=(1.6f+1.6f*Mathf.Clamp01(s.Handling))*p.SteerRate;
   // a turbo on the type's share of the cars: more power, but half a second to a second before it comes on boost (picked
   // from the car's own numbers, so the random rolls of everything else stay as they were)
   float tr=Mathf.Repeat(c.Mass*.7319f+c.CdA*97.3f+c.BrakeFront*31.7f,1f);if(tr<p.Turbo){c.Turbo=.5f+.6f*(tr/Math.Max(.01f,p.Turbo));c.Power*=1.08f;}
   // the differential, also from the car's own numbers: street cars mostly open, sports and drift cars limited-slip
   float dr=Mathf.Repeat(c.Mass*.5113f+c.CdA*41.9f+c.SpringF*.00731f,1f);c.Diff=s.Drift>.65f||dr<p.Lsd?2.5f+1.5f*Mathf.Repeat(dr*7.31f,1f):1f;
   // gearbox and energy: an electric car (one gear, its full pull from standstill, no turbo), a hybrid, fuel
   c.Gears=p.Gears;c.Xp=Mathf.Clamp(p.Xp+.06f*(u()-.5f),.4f,.92f);c.First=p.First*(.92f+.16f*u());c.ShiftTime=p.Shift*(.8f+.4f*u());
   float ev=Mathf.Repeat(c.Mass*.3371f+c.SpringR*.00517f+c.MuF*13.7f,1f);
   if(ev<p.Ev){c.Electric=true;c.Gears=c.Type==CarType.Exotic?2:1;c.Turbo=0f;c.LowForce*=1.15f;c.ShiftTime=.05f;c.BatteryKWh=55f+45f*u();c.Mass+=180f;}
   else if(ev<p.Ev+p.Hybrid){c.Hybrid=true;c.BatteryKWh=1.5f+u();c.Mass+=60f;}
   c.FuelCap=c.Electric?0f:p.Fuel*(.85f+.3f*u());float fuel=u();c.FuelStart=c.FuelCap*(fuel<.05f?.06f+.06f*u():.35f+.45f*fuel); // now and then one comes to the race on fumes
   // v13 (user: "each car should have their own individual randomized max high speed and different acceleration speeds
   // ... a car might have faster acceleration so they will be able to get ahead at first from the start or when making
   // turns, but when they are going on a straight road, their max speed will be lower"): a gearing character from sprinter
   // (+1: short gears, up to 22% more pull off the line and out of the turns, 9% less top speed, a little more drag) to
   // top speed (-1: long gears, the other way round), on top of the class's own spread of top speed and acceleration
   c.Sprint=2f*u()-1f;c.Vtop*=1f-.065f*c.Sprint;c.LowForce*=1f+.22f*c.Sprint;c.Power*=1f+.17f*c.Sprint;c.MuF*=1f+.04f*c.Sprint;c.MuR*=1f+.04f*c.Sprint; /* (the power to pull through the gears, and stickier tyres for the launch and out of the turns: a sprinter more, a long-geared car less) */c.First=Mathf.Clamp(c.First*(1f-.18f*c.Sprint),.12f,.6f);c.CdA*=1f+.06f*c.Sprint;
   CarBook.Put(c,model,police);
   c.Tough=p.Tough;c.DryMass=c.Mass;c.CdA0=c.CdA;c.ClA0=c.ClA;
   c.Mass=c.DryMass+c.FuelStart*CarPhysics.FuelKg;c.Gearing();c.Derive();return c;}
  // A police pursuit car (v13): an interceptor's stiffer springs and dampers, a push bar (Tough), ABS, traction control and
  // a limited-slip diff; the city's police budget decides how strong its engine is (50% budget 0.9, 150% 1.1).
  public void Police(float budget){SpringF*=1.2f;SpringR*=1.2f;DampF*=1.25f;DampR*=1.25f;BarF*=1.2f;BarR*=1.2f;Abs=true;Traction=true;Diff=Math.Max(Diff,3f);
   Tough=Math.Max(Tough,1.15f);DryMass+=45f;Mass+=45f;float b=Mathf.Clamp(.9f+.2f*(budget-50f)/100f,.85f,1.12f);Power*=b;LowForce*=b;Derive();}
  public const float StepSecondsRef=.576f,G=9.81f;
  public static volatile float TopScale=1.25f; // panel (v8): the racers' top speeds, 1 = their class's
 }

 // Everything that moves (sim thread). Plan: the ground point under the CoG, heading (atan2(x,z), like the game's
 // rotations), forward and rightward speed (m/s), yaw rate (rad/s, + turning right). Body: chassis height and its rate;
 // pitch (+ nose down) and roll (+ right side down) on the springs, and their rates.
 public sealed class CarState {
  // v21: are the numbers numbers? Once one isn't, all of them follow within a step. Mend: back to the last place that was sound, standing.
  Vector3 soundAt;float soundYaw,soundY;bool hasSound;static bool Ok(float f){return !float.IsNaN(f)&&!float.IsInfinity(f);}
  public bool Sound(){if(!Ok(Pos.x+Pos.y+Pos.z+Yaw+U+V+R)||!Ok(Y+Vy+Pitch+PitchRate+Roll+RollRate+Steer+Throttle+Brake+SteerCmd+ThrottleCmd+BrakeCmd)||!Ok(PowerFactor+TopFactor+Slipstream+Spool+Kick))return false;for(int w=0;w<4;w++)if(!Ok(Fz[w]+Fx[w]+Fy[w]+Comp[w]+Road[w]+Mu[w]+Grip[w]))return false;soundAt=Pos;soundYaw=Yaw;soundY=Y;hasSound=true;return true;}
  public void Mend(){if(hasSound){Pos=soundAt;Yaw=soundYaw;Y=soundY;}else{if(!Ok(Pos.x+Pos.y+Pos.z))Pos=Vector3.zero;if(!Ok(Yaw))Yaw=0f;if(!Ok(Y))Y=Pos.y;}U=V=R=Vy=Pitch=PitchRate=Roll=RollRate=Steer=Throttle=Brake=SteerCmd=ThrottleCmd=BrakeCmd=Slipstream=Spool=Kick=Ax=Ay=Slip=Sx=Sy=LandSpeed=Knock=Tip=TipRate=TipKick=FxF=FxR=FyF=FyR=0f;PowerFactor=TopFactor=LooseF=LooseR=TempGrip=1f;if(!Ok(BrakeF))BrakeF=0f;if(!Ok(BrakeR))BrakeR=0f;for(int w=0;w<4;w++){Fz[w]=Fx[w]=Fy[w]=Comp[w]=Shape[w]=Ws[w]=0f;Road[w]=Pos.y;if(!Ok(Mu[w]))Mu[w]=1f;if(!Ok(Grip[w]))Grip[w]=1f;if(!Ok(TyreT[w]))TyreT[w]=.4f;}if(!Ok(Distance))Distance=0f;}
  public Vector3 Pos;public float Yaw,U,V,R;
  public float ThingTouch,ThingAlong;public int ThingSide; // v15 nav: touching a post/tree/parked car lately (s left), on which side (+1 right), where along (+1 the nose, -1 the tail)
  public readonly float[] Shape=new float[4]; // v15 drawn height: how far below the game's drawn road each wheel's surface is (crown, banking, drains, potholes)
  public float Knock; // v14: the hardest knock on the kerb or a wall since TrackMemory last looked (m/s)
  public float Y,Vy,Pitch,PitchRate,Roll,RollRate;
  public float Steer,Throttle,Brake,SteerCmd,ThrottleCmd,BrakeCmd;
  public float PowerFactor=1f,TopFactor=1f,Slipstream; // nitro power, nitro/slipstream top speed, slipstream drag cut 0-1
  public readonly float[] Fz=new float[4],Fx=new float[4],Fy=new float[4],Comp=new float[4],Road=new float[4],Mu=new float[4];
  public readonly float[] Grip={1f,1f,1f,1f}; // tyre condition per wheel: wear, a puncture (RaceEngine)
  public readonly bool[] Slide=new bool[4];public bool Air,Spin,Lock,Started,Reverse; // Reverse: in reverse gear (getting unstuck)
  public float Ax,Ay,Slip,Distance;public int Hint,AirSteps,Landings;
  public float Spool;public bool Handbrake; // v7: turbo boost built (0-1), rear wheels locked by the handbrake
  public float Kick; // v8: a clutch kick - this much extra drive for a moment (the driver sets it)
  public float Sx,Sy; // v8: the slope of the ground plane under the wheels (forward, + uphill; right, + right side higher)
  public float LooseF=1f,LooseR=1f; // v9: a loose moment - the grip at the front and the rear axle right now (RaceDriver.Loose)
  public float LandSpeed; // the hardest touchdown since the engine last looked (m/s down)
  public float FxF,FxR,FyF,FyR; // last tyre forces per axle (body frame), for the geometric load transfer
  // v13: brake temperature per axle (fades past .55); the hotter one for the glow and older readers
  public float BrakeF,BrakeR;public float BrakeHeat{get{return Math.Max(BrakeF,BrakeR);}set{BrakeF=BrakeR=value;}}
  // v13 gearbox: the gear (0 = first) and the time left of a shift; each wheel's surface speed (m/s) and what it is doing
  // (0 rolling, 1 spinning, -1 locked or locking); tyre temperature per wheel (0 cold, 0.65-1.25 at its best, past that
  // cooked); the share of grip the temperatures leave on average (the driver goes by it)
  public int Gear;public float ShiftT;public readonly float[] Ws=new float[4],TyreT={.4f,.4f,.4f,.4f};public readonly sbyte[] Wheel=new sbyte[4];public float TempGrip=1f;
  // v13 energy: fuel (litres, -1 = not filled yet: Place fills it), battery (0-1)
  public float Fuel=-1f,Battery=.8f;
  // v13 the wheels: how much lower each corner sits (a flat, a rim, a bent corner, m), rolling resistance per wheel
  // (a flat drags, a rim more), water under each wheel and the most of it (puddles, the gutter: Ground)
  public readonly float[] Sag=new float[4],CrrMul={1f,1f,1f,1f},Water=new float[4];
  public readonly float[] Toe=new float[4],BrakeMul={1f,1f,1f,1f}; /* v15 damage: a bent wheel's toe (rad), each corner's brake left (RaceEngine) */public readonly bool[] OnLoose=new bool[4];
  // v13 tipping: how far the car has tipped onto two wheels (rad, >= 0), how fast, to which side (+1 right, -1 left);
  // rolled right over (the engine wrecks it); a trip waiting to be applied (rad/s, signed like the roll)
  public float Tip,TipRate,TipKick;public int TipSide;public bool RolledOver;
  // v13 in the air: the body's own pitch (+ nose down, absolute) and its rate; the hardest bottoming out since the engine
  // last looked (m/s), and on which axle (0 front, 1 rear); the ride height the hydraulics have set (m); dirty air from a
  // car just ahead (0-1: less downforce)
  public float AirPitch,AirRate,Bottom,SxRate,RideNow,DirtyAir;public int BottomAxle;
  // v14 realism: each tyre's slip angle as its carcass has taken it up (relaxation), how long it has been locked and its
  // flat spot (0-1); the engine's temperature (.6 warm, past 1 too hot) and an electric car's battery temperature; the rev
  // limiter's cut
  public readonly float[] AlphaLag=new float[4],LockT=new float[4],Flat=new float[4];public float EngineT=.6f,BattT=.5f,LimitT;public bool LimitCut;
  public Vector3 Fw{get{return new Vector3(Mathf.Sin(Yaw),0f,Mathf.Cos(Yaw));}}
  public Vector3 Rt{get{return new Vector3(Mathf.Cos(Yaw),0f,-Mathf.Sin(Yaw));}}
  public Vector3 Velocity{get{return Fw*U+Rt*V;}}
  public float Speed{get{return Mathf.Sqrt(U*U+V*V);}}
 }

 // The surface under a point: road height (m) and grip factor (1 paved, less on verges and grass); v13 (Ground): water
 // there (0 dry, 1 a wet road, more in puddles and the gutter) and whether it is loose ground (dirt, gravel, grass: a
 // car's tyres matter there, CarSetup.Loose).
 public interface IRoad {void Surface(Vector3 p,int hint,out float height,out float grip);void Ground(Vector3 p,int hint,out float height,out float grip,out float water,out bool loose);float GradeAlong(int hint,Vector3 fw);}

 public static class CarPhysics {
  public static float AirUp=2.5f,AirDown=1.2f;public const float G=9.81f,StepSeconds=.576f,Air=.6f; // Air: half the air density (kg/m^3)
  public const int SubSteps=32;
  public const float Crr=.013f,LowSpeed=3f,FuelKg=.745f;
  // panel (v9; user: "make slopes affect their speed, so some cars have more of an advantage"): how hard a hill pulls,
  // 1 = real gravity along the slope. Up a hill the cars with power to spare hold their speed and the weak ones fade;
  // down one nobody brakes for top speed any more (RaceDriver.Control), and the heavy, slippery cars run away.
  public static volatile float Hills=1f;
  public static volatile bool Diffs=true; // the bench can turn the differentials off (SR_NODIFF=1)
  // v13 switches for the bench (SR_NOGEARS=1, SR_NOTEMP=1, SR_NOTIP=1)
  public static volatile bool GearsOn=true,TyreTemps=true,Tipping=true;

  // Settle the car on its springs, standing on the road. The first time: the tank filled to the race's start and the
  // tyres at `tyres` (0 cold .. 1 warm).
  public static void Place(CarSetup c,CarState st,IRoad road,Vector3 pos,float yaw,float speed,float tyres=-1f){
   st.Pos=pos;st.Yaw=yaw;st.U=Math.Max(0f,speed);st.V=0f;st.R=0f;float h,g,wa;bool lo;road.Surface(pos,st.Hint,out h,out g);st.Y=h;st.Vy=0f;st.Pitch=st.PitchRate=st.Roll=st.RollRate=0f;
   Vector3 fw=st.Fw,rt=st.Rt;for(int w=0;w<4;w++){road.Ground(pos+fw*c.Px(w)+rt*c.Py(w),st.Hint,out h,out g,out wa,out lo);st.Road[w]=h;st.Shape[w]=RaceCourse.LastShape;st.Comp[w]=c.StaticComp(w);st.Fz[w]=c.StaticLoad(w);st.Mu[w]=LooseGrip(c,g,lo);st.OnLoose[w]=lo;st.Water[w]=wa;st.Ws[w]=st.U;st.Wheel[w]=0;}
   Plane(c,st,out st.Sx,out st.Sy);st.Tip=st.TipRate=st.TipKick=0f;st.RolledOver=false;
   if(st.Fuel<0f){st.Fuel=c.FuelStart;st.Battery=c.Electric?.55f+.4f*Mathf.Repeat(c.Mass*.177f,1f):.7f;float t=tyres>=0f?tyres:.4f;for(int w=0;w<4;w++)st.TyreT[w]=t;}
   st.Gear=Best(c,st.U,1f);st.ShiftT=0f;
   st.Air=false;st.Steer=0f;st.Throttle=st.Brake=0f;}

  // ---- the engine and gearbox ----
  // Drive force at the wheels (N) in gear g at wheel speed u, throttle flat: the torque curve at that engine speed,
  // traction-limited from standstill (the clutch slips up to 30% of the revs), cut at the limiter (in top gear the
  // limiter moves with nitro and a tow: topFactor).
  public static float GearForce(CarSetup c,int g,float u,float powerFactor,float topFactor){if(c.GearTop.Length==0)c.Gearing();g=Mathf.Clamp(g,0,c.GearTop.Length-1);
   float vg=c.GearTop[g],lim=g==c.GearTop.Length-1?Math.Max(1f,topFactor):1f,x=Math.Max(0f,u)/vg;if(x>=lim)return 0f;
   float xe=Math.Max(x,c.Electric?0f:.3f),f=c.Power*powerFactor*c.Torque(xe)/(c.TorqueNorm*vg);
   if(x>lim-.015f)f*=(lim-x)/.015f;return Math.Min(c.LowForce*powerFactor,f);}
  // The best the engine can do at speed u in its best gear (what the driver plans with).
  public static float EngineForce(CarSetup c,float u,float powerFactor,float topFactor){
   if(!GearsOn){float top=c.Vtop*topFactor*1.004f;if(u>=top)return 0f;float x=Math.Max(0f,u)/top,x2=x*x,x4=x2*x2;return Math.Min(c.LowForce*powerFactor,c.Power*powerFactor/Math.Max(u,1f))*(1f-x4*x4);} // the v12 engine (bench A/B)
   if(c.GearTop.Length==0)c.Gearing();float best=0f;for(int g=0;g<c.GearTop.Length;g++)best=Math.Max(best,GearForce(c,g,u,powerFactor,topFactor));return best;}
  // The gear to be in at speed u: the highest one that pulls within 3% of the most any gear does there (short of the
  // limiter) - where several gears all reach the clutch's traction limit, the taller one, with revs to spare.
  public static int Best(CarSetup c,float u,float topFactor){if(c.GearTop.Length==0)c.Gearing();int n=c.GearTop.Length;float most=0f;
   // (the lowest such gear with revs to spare - under 85% of its limiter: bench/verify - picking the highest put a car
   // pulling away in top gear, every gear being at the clutch's limit from standstill)
   for(int g=0;g<n;g++){if(u>c.GearTop[g]*.85f&&g<n-1)continue;most=Math.Max(most,GearForce(c,g,u,1f,topFactor));}
   for(int g=0;g<n;g++){if(u>c.GearTop[g]*.85f&&g<n-1)continue;if(GearForce(c,g,u,1f,topFactor)>=most*.97f)return g;}return n-1;}
  // The gearbox: off the throttle it drops straight into the right gear; on it, an upshift near the limiter or when the
  // next gear pulls as hard (the drive cut for the shift time), a kickdown one gear at a time when the lower one pulls
  // 15% harder (bench: shifting on every small difference, with the drive cut each time, hunted up a hill).
  static void Shift(CarSetup c,CarState st,float u){if(c.GearTop.Length<=1){st.Gear=0;return;}if(st.ShiftT>0f)return;
   int n=c.GearTop.Length,g=Mathf.Clamp(st.Gear,0,n-1);
   if(st.Throttle<.2f||st.Reverse){st.Gear=Best(c,u,st.TopFactor);return;}
   float now=GearForce(c,g,u,1f,st.TopFactor);
   if(g<n-1&&(u>=c.GearTop[g]*.97f||GearForce(c,g+1,u,1f,st.TopFactor)>=now*.99f&&now<c.LowForce*.999f)){st.Gear=g+1;st.ShiftT=c.ShiftTime;return;}
   if(g>0&&u<c.GearTop[g-1]*.85f&&GearForce(c,g-1,u,1f,st.TopFactor)>now*1.15f){st.Gear=g-1;st.ShiftT=c.ShiftTime*.7f;}}
  // A sputter when the tank is nearly dry (no Unity noise here: the bench runs without the engine).
  static float Sputter(CarState st){float t=st.Distance*.37f;return .5f+.5f*Mathf.Sin(t)*Mathf.Sin(t*2.3f+1f);}
  // The engine's drive at the wheels now (N, throttle flat): the gear it is in, revved by the driven wheels (a spinning
  // wheel takes the revs up to the limiter), the turbo's boost, fuel or battery left, a hybrid's boost.
  public static float Drive(CarSetup c,CarState st,float u,float dt){
   if(!GearsOn)return EngineForce(c,u,st.PowerFactor,st.TopFactor)*Boost(c,st);
   Shift(c,st,u);if(st.ShiftT>0f){st.ShiftT-=dt;return 0f;}
   float vw=u;int n=0;float sum=0f;for(int w=0;w<4;w++)if(c.Driven(w)){sum+=st.Ws[w];n++;}if(n>0)vw=Math.Max(u,sum/n);
   float f=GearForce(c,st.Gear,vw,st.PowerFactor,st.TopFactor)*Boost(c,st);
   if(c.Electric){if(st.Battery<.03f)f*=.3f;} // an empty battery: limp mode
   else if(st.Fuel<=0f)return 0f;else if(st.Fuel<.6f)f*=.25f+.75f*Sputter(st);
   if(c.Hybrid&&st.Battery>.1f&&st.Throttle>.8f)f*=1.15f;
   return f;}

  // Pacejka-style side force magnitude for slip angle a (rad, >= 0) at peak force fmax.
  public static float SideForce(CarSetup c,float a,float fmax,float mu){float b=c.Stiffness/(c.Shape*Math.Max(mu,.05f));return fmax*Mathf.Sin(c.Shape*Mathf.Atan(b*a));}
  // Tyre friction for this load: falls as the load grows past the static load (load sensitivity).
  public static float Friction(CarSetup c,int w,float fz,float surface){float mu=(w<2?c.MuF:c.MuR)*surface;float f0=c.StaticLoad(w);return mu*Mathf.Clamp(1f-c.LoadSens*(fz/Math.Max(1f,f0)-1f),.55f,1.25f);}
  // v13: what a loose surface (grip g below 1: dirt, gravel, grass) leaves this car - its tyres and ride height
  // (CarSetup.Loose: road tyres 0.1, truck tyres 0.6, gravel tyres 1: dirt 0.70 -> 0.73 / 0.83 / 0.86; low exotics on
  // slicks below 0.70). Paint, rails and the wet aren't loose: the tyres don't help there.
  public static float LooseGrip(CarSetup c,float g,bool loose){if(!loose||g>=1f)return g;return Mathf.Clamp(g+(1f-g)*c.Loose*.55f,.3f,1f);}
  // v13 tyre temperature: grip at temperature t (6% down cold, full from 0.65 to 1.25, 14% down at 1.9 and past)
  public static float TempGrip(float t){if(!TyreTemps)return 1f;if(t<.65f)return .94f+.06f*Mathf.Clamp01(t/.65f);if(t>1.25f)return 1f-.14f*Mathf.Clamp01((t-1.25f)/.65f);return 1f;}
  // v13 water: a wet road takes up to 22% of the grip (as the whole-car rain grip did before); standing water (over 0.6:
  // a puddle, the gutter) floats the tyre the faster it goes - at full depth from about 55 km/h
  public static float WaterGrip(float water,float speed){if(water<=0f)return 1f;float g=1f-.22f*Math.Min(1f,water);float d=Mathf.Clamp01(water-.6f);if(d>0f){float va=60f*(1f-.75f*d),q=Math.Abs(speed)/va,q2=q*q,q6=q2*q2*q2;g*=Math.Max(.25f,1f/(1f+q6));}return g;}

  // Once per car step (before the plan): the fuel's weight, the hydraulics' ride height.
  public static void Tick(CarSetup c,CarState st){
   if(!c.Electric&&st.Fuel>=0f){float m=c.DryMass+Math.Max(0f,st.Fuel)*FuelKg;if(Math.Abs(m-c.Mass)>.5f){c.Mass=m;c.Derive();}}
   if(c.Hydro>0f){bool loose=false;for(int w=0;w<4;w++)if(st.Mu[w]<.95f)loose=true;float want=st.U>22f?-.035f*c.Hydro:loose||st.U<6f?.05f*c.Hydro:0f;st.RideNow=Mathf.MoveTowards(st.RideNow,want,.03f);}}

  // One sub-step of dt seconds.
  static bool Flies(IRoad road){RaceCourse k=road as RaceCourse;return k!=null&&k.Mounds!=null;}
  public static void Step(CarSetup c,CarState st,IRoad road,float dt){
   // actuators: the steering wheel and pedals move at their own rates (an electric car's pull comes at once)
   st.Steer=Mathf.MoveTowards(st.Steer,Mathf.Clamp(st.SteerCmd,-c.SteerMax,c.SteerMax),c.SteerRate*dt);
   st.Throttle=Mathf.MoveTowards(st.Throttle,Mathf.Clamp01(st.ThrottleCmd),(c.Electric?12f:5f)*dt);st.Brake=Mathf.MoveTowards(st.Brake,Mathf.Clamp01(st.BrakeCmd),8f*dt);
   if(c.Turbo>0f){float want=st.Throttle;st.Spool=st.Spool<want?Math.Min(want,st.Spool+dt/c.Turbo):Math.Max(want,st.Spool-3f*dt);} // boost builds with the throttle, gone at once off it
   float sy=Mathf.Sin(st.Yaw),cy=Mathf.Cos(st.Yaw);Vector3 fw=new Vector3(sy,0f,cy),rt=new Vector3(cy,0f,-sy);
   float m=c.Mass,half=c.Track*.5f,u=st.U,v=st.V,r=st.R,hEff=c.Height+st.RideNow;
   float dens=Real14?Mathf.Clamp(Mathf.Exp(-st.Pos.y/8500f),.75f,1.02f):1f; // v14 A6/P6: the air thins with height (a mountain pass: ~10% less)
   // ---- suspension: compression at each wheel from the body's height, pitch and roll over the road under it ----
   // the ground under each wheel, looked up now (RaceCourse.Ground: the road, or the land itself), and the plane through
   // them: the body's pitch and roll on its springs are measured from that plane, so on a hillside or a bank the car lies
   // along the land and only dives, squats and rolls on top of it (v8: the angles used to be absolute and capped at
   // 11-14 deg, and on steeper land the body hung off its uphill wheels - floating)
   float[] spring=tmpSpring,rateOf=tmpRate;bool any=false,wasAir=st.Air;
   for(int w=0;w<4;w++){float h,grip,wa;bool lo;Vector3 wp=st.Pos+fw*c.Px(w)+rt*c.Py(w);road.Ground(wp,st.Hint,out h,out grip,out wa,out lo);if(!lo&&RaceMud.Any){wp.y=h;grip*=RaceMud.Grip(wp);} /* (v22: dirt others brought from the grass) */rateOf[w]=(h-st.Road[w])/dt;st.Road[w]=h;st.Shape[w]=RaceCourse.LastShape;st.Mu[w]=LooseGrip(c,grip,lo);st.OnLoose[w]=lo;st.Water[w]=wa;}
   // (the plane eases over ~0.08 s: a kerb under one wheel is that wheel's bump, not the whole car's frame jumping)
   // (flying off a crest at speed the plane stays as it was at take-off - the body keeps its attitude, and landings stay
   // straight; rolling slowly down a bank it keeps following the land, or every hop would land on one axle and bounce)
   float gsx,gsy;Plane(c,st,out gsx,out gsy);if(!PlaneBody){gsx=gsy=0f;}float rawSx=gsx; // (v13: the ground's own slope now, for a landing)float ease=st.Air&&Math.Abs(u)>15f?0f:Math.Min(1f,dt/.08f);gsx=st.Sx+(gsx-st.Sx)*ease;gsy=st.Sy+(gsy-st.Sy)*ease;st.SxRate=(gsx-st.Sx)/dt;st.Sx=gsx;st.Sy=gsy;
   for(int w=0;w<4;w++){float px=c.Px(w),py=c.Py(w),h=st.Road[w];
    float body=st.Y+(gsx-st.Pitch)*px+(gsy-st.Roll)*py,comp=c.StaticComp(w)+h-body-st.Sag[w]+st.RideNow,rate=rateOf[w]-(st.Vy-st.PitchRate*px-st.RollRate*py);
    st.Comp[w]=comp;float f=0f;if(comp>0f){f=c.Spring(w)*comp+c.Damper(w)*rate;if(f<0f)f=0f;any=true;}spring[w]=f;}
   // bump stops: the body can't sink through the wheels (hard landings). v13: bottoming out scrubs speed (the floor on
   // the road) and the engine counts it against that axle's suspension
   float over=0f;int bottomW=0;for(int w=0;w<4;w++){float o=st.Comp[w]-c.StaticComp(w)-c.Travel;if(o>over){over=o;bottomW=w;}}
   if(over>0f){st.Y+=over;for(int w=0;w<4;w++)st.Comp[w]-=over;if(st.Vy<-1f){if(st.Vy<-2.5f){st.Landings++;float scrub=(-st.Vy-2.5f)*.3f;st.U=Math.Max(0f,st.U-scrub);if(-st.Vy>st.Bottom){st.Bottom=-st.Vy;st.BottomAxle=bottomW<2?0:1;}}st.LandSpeed=Math.Max(st.LandSpeed,-st.Vy);st.Vy=Math.Max(st.Vy,-.5f);}}
   // anti-roll bars move load from the less to the more compressed side of each axle (hydraulics stiffen them)
   float bars=1f+.8f*c.Hydro,barF=c.BarF*bars*(Math.Max(0f,st.Comp[0])-Math.Max(0f,st.Comp[1])),barR=c.BarR*bars*(Math.Max(0f,st.Comp[2])-Math.Max(0f,st.Comp[3]));
   spring[0]+=barF;spring[1]-=barF;spring[2]+=barR;spring[3]-=barR;
   // wheel loads: the springs, plus the share that goes straight through the links (roll centres, anti-dive/squat)
   float fxTotal=st.FxF+st.FxR,geoLong=fxTotal<0f?-fxTotal*hEff*c.AntiDive/c.L*.5f:-fxTotal*hEff*c.AntiSquat/c.L*.5f;
   float geoF=st.FyF*c.RollCentreF/c.Track,geoR=st.FyR*c.RollCentreR/c.Track;
   for(int w=0;w<4;w++){if(st.Comp[w]<=0f){st.Fz[w]=0f;continue;}float f=spring[w]+(w<2?geoLong:-geoLong)+((w&1)==0?1f:-1f)*(w<2?geoF:geoR);st.Fz[w]=Math.Max(0f,f);}
   st.Air=!any;
   // ---- tipping onto two wheels (v13) ----
   // The car pivots on its outside wheels when the tyres' sideways pull times the centre of gravity's height beats its
   // weight times half the track (the static stability factor: a sports car slides long before, a tall truck or van can
   // go over), or when a kerb strike sideways trips it (TipKick, from RaceDriver.Walls). Up on two wheels the lifted
   // side carries nothing; past the tipping point it rolls over (RolledOver: the engine wrecks it); back down, a landing.
   if(Tipping&&!st.Air&&!st.RolledOver){float ip=c.Ix+m*(hEff*hEff+half*half);
    if(st.TipKick!=0f){if(st.Tip<=0f){st.TipSide=st.TipKick>0f?1:-1;st.TipRate=Math.Abs(st.TipKick);}else if(Math.Sign(st.TipKick)==st.TipSide)st.TipRate+=Math.Abs(st.TipKick);st.TipKick=0f;}
    float aOut=st.Ay; // tyres pulling right roll the body to the left (onto its left wheels)
    if(st.Tip<=0f&&st.TipRate<=0f){if(Math.Abs(aOut)*hEff>G*half*1.01f){st.TipSide=aOut>0f?-1:1;st.TipRate=.05f;}}
    if(st.Tip>0f||st.TipRate>0f){float phi=st.Tip,cs=Mathf.Cos(phi),sn=Mathf.Sin(phi),push=Math.Max(0f,-aOut*st.TipSide);
     float torque=m*(push*(hEff*cs+half*sn)-G*(half*cs-hEff*sn));st.TipRate+=torque/ip*dt;st.Tip+=st.TipRate*dt;
     if(st.Tip<=0f){if(st.TipRate<-.4f)st.LandSpeed=Math.Max(st.LandSpeed,-st.TipRate*c.Track*.5f);st.Tip=0f;st.TipRate=0f;}
     else if(st.Tip>Mathf.Atan2(half,hEff)+.05f)st.RolledOver=true;
     if(st.Tip>.02f){int lift=st.TipSide>0?0:1;st.Fz[1-lift]+=st.Fz[lift];st.Fz[3-lift]+=st.Fz[lift+2];st.Fz[lift]=st.Fz[lift+2]=0f;}}}
   else{st.TipKick=0f;}
   // ---- tyres ----
   float drive=st.Reverse?(u>-3f?-st.Throttle*c.LowForce*.35f:0f):st.Throttle>.01f?st.Throttle*Drive(c,st,u,dt)*(1f+st.Kick):(u>1f?-m*(c.Electric?1.5f:.9f)*Math.Min(1f,u/4f):0f);bool idle=st.Throttle<=.01f;
   if(st.Throttle<=.01f&&!st.Reverse&&GearsOn){st.ShiftT=0f;Shift(c,st,u);}
   if(On(64)){int g=c.GearTop.Length>0?Mathf.Clamp(st.Gear,0,c.GearTop.Length-1):0;
    if(drive>0f&&!st.Reverse){float pf=c.Turbo>0f?.5f+.5f*dens:dens; // P6 thin air: an engine breathing on its own loses it all, a turbo half
     pf*=1f-.18f*Mathf.Clamp01((st.EngineT-1f)/.35f); // P2 too hot: the engine pulls back
     if(c.Electric)pf*=1f-.25f*Mathf.Clamp01((st.BattT-1f)/.4f); // P8 a hot battery is held back
     else if(u<4f)pf*=.62f+.38f*Mathf.Clamp01(u/4f); // P5 the clutch slips the first few metres (an electric car has none)
     if(GearsOn&&c.GearTop.Length>0&&u>c.GearTop[g]*.995f){st.LimitT+=dt;if(st.LimitT>.045f){st.LimitT=0f;st.LimitCut=!st.LimitCut;}if(st.LimitCut)pf*=.25f;} // P4 bouncing off the limiter
     drive*=pf;}
    else if(drive<0f&&!st.Reverse&&st.Throttle<=.01f&&c.GearTop.Length>0)drive*=Mathf.Clamp(.7f+.3f*c.Vtop/Math.Max(1f,c.GearTop[g]),.7f,1.8f); // P7 engine braking: stronger in the low gears
    // P1 the engine's temperature: heat from the load it pulls (P3: more on nitro), cooled by the air through the radiator -
    // less of it in a slipstream; an electric car's battery heats with the current it gives
    if(!c.Electric){float load=st.Throttle*(1f+st.Kick)*(st.PowerFactor>1.01f?1.6f:1f),cool=(.25f+Math.Abs(u)/28f)*(1f-.45f*Mathf.Clamp01(st.Slipstream));st.EngineT+=(load*.022f-cool*.03f*(st.EngineT-.6f))*dt;if(st.EngineT<.6f)st.EngineT+=(.6f-st.EngineT)*.2f*dt;}
    else st.BattT+=(st.Throttle*.03f-(st.BattT-.5f)*.02f*(1f+Math.Abs(u)/30f))*dt;}
   float fadeF=Fade(st.BrakeF),fadeR=Fade(st.BrakeR),brake=st.Brake*c.BrakeForce,sumX=0f,sumY=0f,mz=0f,fxF=0f,fxR=0f,fyF=0f,fyR=0f;bool spin=false,locked=false;float quarter=m*.25f,slipPower=0f,tempSum=0f;
   // the differential (v9): the loaded driven wheel of an axle pushes at most Diff times what the inside one can still
   // take after cornering (the tyre forces of the last sub-step); the inside one spins up past it
   float capF=float.MaxValue,capR=float.MaxValue;int lowF=-1,lowR=-1;
   if(Diffs&&!c.Traction&&drive>0f)for(int w=0;w<4;w++){if(!c.Driven(w))continue;float fz=st.Fz[w],g=fz>0f?Friction(c,w,fz,st.Mu[w]*st.Grip[w]*(w<2?st.LooseF:st.LooseR))*fz:0f,room=Mathf.Sqrt(Math.Max(0f,g*g-st.Fy[w]*st.Fy[w]));
    if(w<2){if(room<capF){capF=room;lowF=w;}}else if(room<capR){capR=room;lowR=w;}}
   // the wheels' own inertia as felt at the tyre (kg): a driven one carries the engine's, more in the low gears
   float gearIn=c.GearTop.Length>0?c.Vtop/Math.Max(1f,c.GearTop[Mathf.Clamp(st.Gear,0,c.GearTop.Length-1)]):1f;
   for(int w=0;w<4;w++){st.Fx[w]=st.Fy[w]=0f;st.Slide[w]=false;float fz=st.Fz[w];
    float px=c.Px(w),py=c.Py(w),vx=u-r*py,vy=v+r*px,d=WheelSteer(c,st,w),cd=Mathf.Cos(d),sd=Mathf.Sin(d);
    float vl=vx*cd+vy*sd,vt=-vx*sd+vy*cd;
    float temp=TempGrip(st.TyreT[w]);tempSum+=temp;
    if(fz<=0f){st.Ws[w]=Mathf.MoveTowards(st.Ws[w],vl,20f*dt);st.Wheel[w]=0;continue;} // in the air: it spins down towards the road speed
    float mu=Friction(c,w,fz,st.Mu[w]*st.Grip[w]*(w<2?st.LooseF:st.LooseR)*temp*WaterGrip(st.Water[w],vl)*(On(4)?(1f-Math.Min(.03f,.25f*Math.Abs(st.Roll)))*(1f-.03f*st.Flat[w]):1f)),fmax=mu*fz; // v14 T5 camber lost to body roll, T9 a flat spot
    float alpha=Mathf.Atan2(vt,Math.Max(Math.Abs(vl),LowSpeed));
    // v14 T4 a hot tyre is stiffer (its pressure up), T3 a worn one softer, T10 the sidewall gives under a big load; T1 the
    // carcass takes the slip up over its relaxation length (a taller tyre longer) - the side force builds as it rolls
    if(Real14){float stiff=On(2)?(.96f+.05f*Mathf.Clamp(st.TyreT[w],0f,1.3f))*(.9f+.1f*st.Grip[w])/(1f+.12f*Math.Max(0f,fz/Math.Max(1f,w<2?c.StaticF:c.StaticR)-1f)):1f,sigma=.4f+.25f*Mathf.Clamp01(c.Height-1.2f);
     if(On(1)){st.AlphaLag[w]+=(alpha*stiff-st.AlphaLag[w])*Math.Min(1f,Math.Abs(vl)*dt/sigma+dt*6f);alpha=st.AlphaLag[w];}else alpha*=stiff;}
    float fy=-Math.Sign(alpha)*SideForce(c,Math.Abs(alpha),fmax,mu);
    float dir=vl>=0f?1f:-1f,share=c.DriveShare(w);
    bool pulled=st.Handbrake&&w>=2; // the handbrake locks the rear wheels (past the ABS) and the clutch is in
    float fb=brake*(w<2?c.BrakeFront*fadeF:(1f-c.BrakeFront)*fadeR)*.5f*st.BrakeMul[w];if(pulled)fb=Math.Max(fb,c.BrakeForce*.45f);fb=Math.Min(fb,quarter*Math.Abs(vl)/dt);if(On(128)&&c.Abs&&fz<.55f*(w<2?c.StaticF:c.StaticR))fb*=.88f; // brakes stop the wheel, never reverse it (v14 B1: ABS lets go on a light, bouncing wheel - longer stops on bumps)
    float push=pulled?0f:drive*share;int low=w<2?lowF:lowR;if(push>0f&&low>=0&&w!=low)push=Math.Min(push,(w<2?capF:capR)*c.Diff);
    float roll=Crr*fz*(st.OnLoose[w]?4f:1f)*st.CrrMul[w]*(On(128)?(1f+Math.Abs(u)/70f)*(1f+.35f*Math.Max(0f,.5f-st.TyreT[w]))*(1f+.6f*st.Flat[w]):1f),fx=push-fb*dir-roll*dir; // v14 T7 more with speed, T8 a cold tyre, T9 a flat spot
    if(Math.Abs(vl)<.3f&&idle)fx=-vl*quarter/dt; // standing still (no throttle)
    // (in reverse gear the drive pushes backwards: no lock or wheelspin states there - bench: read as braking, the driven
    // wheels locked, the drive was cut, and a spun car on the verge couldn't back out)
    bool aided=st.Reverse||(fx<0f?c.Abs&&!pulled:c.Traction);
    // (a locked wheel turns on its own: the drivetrain lets go of it - bench: carrying the engine's inertia, a rear wheel
    // locked under braking took half a second to spin back up and spun the car at every junction)
    float slide=fmax*c.Slide,mw=14f+(c.Driven(w)&&!pulled&&st.ShiftT<=0f&&st.Wheel[w]>=0?share*18f*gearIn*gearIn:0f);
    // v13: a wheel breaks loose past the tyre's peak, and stays loose till it has spun back to the road's speed
    if(st.Wheel[w]==0&&Math.Abs(fx)>fmax&&!aided){bool against=fx*(vl>=0f?1f:-1f)<0f;st.Wheel[w]=(sbyte)(against?-1:1); // (against the way it rolls: locking; with it: spinning up)
     st.Ws[w]=against?(vl>=0f?Math.Max(0f,vl-.6f):Math.Min(0f,vl+.6f)):vl+.6f*Math.Sign(fx);}
    if(st.Wheel[w]!=0&&(aided||Math.Abs(vl)<.3f&&idle)){st.Wheel[w]=0;st.Ws[w]=vl;}
    if(st.Wheel[w]!=0){
     // sliding: the tyre's force against its slip - the wheel's speed against the road's, and sideways
     st.Slide[w]=true;float sx=st.Ws[w]-vl,sp=Mathf.Sqrt(sx*sx+vt*vt);
     if(sp>.2f){fx=slide*sx/sp;fy=-slide*vt/sp;}else{fx=st.Wheel[w]>0?slide*Math.Sign(sx+1e-4f):Mathf.Clamp(-vl*quarter/dt,-slide,slide);fy=0f;}
     if(st.Wheel[w]<0)locked=true;else spin=true;
     // the wheel itself: the drive and the road's pull spin it, the brake holds it; back to the road's speed: it grips
     // (no engine braking on a locked wheel: bench - on a light inside rear wheel it held it locked a second after the
     // brakes came off, the road couldn't spin it back up, and the car spun at every junction)
     float before=st.Ws[w]-vl,pw=st.Wheel[w]<0?Math.Max(0f,push):push;st.Ws[w]+=dt*(pw-Math.Sign(st.Ws[w]+1e-3f)*fb-fx)/mw;if(st.Wheel[w]<0&&(vl>=0f?st.Ws[w]<0f:st.Ws[w]>0f))st.Ws[w]=0f; // (a locked wheel stops, never turns backwards)
     float after=st.Ws[w]-vl;if(before*after<=0f||Math.Abs(after)<.15f){st.Wheel[w]=0;st.Ws[w]=vl;}
     slipPower+=Math.Abs(fx*sx)+Math.Abs(fy*vt);}
    else{
     // traction control keeps the drive inside what the tyre has left after cornering; ABS keeps most of the steering
     if(aided){float side=fx>0f?fy:fy*.7f,room=Mathf.Sqrt(Math.Max(.09f*fmax*fmax,.94f*fmax*fmax-side*side));if(Math.Abs(fx)>room)fx=Math.Sign(fx)*room;}
     float n2=(fx*fx+fy*fy)/(fmax*fmax);if(n2>1f){float k=1f/Mathf.Sqrt(n2);fx*=k;fy*=k;st.Slide[w]=true;}
     st.Ws[w]=vl+.08f*fx/Math.Max(1f,fmax)*Math.Max(1f,Math.Abs(vl))*.1f;slipPower+=Math.Abs(fy*vt)*.6f+Math.Abs(fx*vl)*.008f*Math.Abs(fx)/Math.Max(1f,fmax);}
    // no overshoot: a tyre can at most stop its own sideways sliding within the sub-step (low speeds)
    float stopY=quarter*Math.Abs(vt)/dt;if(Math.Abs(fy)>stopY)fy=Math.Sign(fy)*stopY;
    if(Math.Abs(alpha)>PeakSlip(c,mu))st.Slide[w]=true;
    if(Real14){if(st.Wheel[w]<0&&Math.Abs(vl)>8f){st.LockT[w]+=dt;if(st.LockT[w]>.45f)st.Flat[w]=Math.Min(1f,st.Flat[w]+.5f*dt);}else st.LockT[w]=0f;} // v14 T9 locked at speed: a flat spot
    st.Fx[w]=fx;st.Fy[w]=fy;
    // v13 tyre temperature: the work of its slip heats it, rolling a little (a flat or a rim much more), the air cools it
    if(TyreTemps){float heat=(st.Wheel[w]!=0?Math.Abs(fx*(st.Ws[w]-vl)):0f)+Math.Abs(fy*vt)+fz*Math.Abs(vl)*.0015f*(st.CrrMul[w]>1f?6f:1f),cool=(2500f+200f*Math.Abs(u))*(1f+1.5f*Math.Min(1f,st.Water[w]));
     if(Real14)heat*=1f+.5f*(1f-st.Grip[w]); // v14 T2 a worn tyre heats faster
     st.TyreT[w]=Math.Max(0f,st.TyreT[w]+(heat-cool*(st.TyreT[w]-Ambient))/(2.6e5f*Math.Max(.6f,c.Mass/1400f))*dt);
     if(Real14){float bt=w<2?st.BrakeF:st.BrakeR;if(bt>.4f)st.TyreT[w]+=(bt-.4f)*.03f*dt;}} // v14 T6 hot brakes soak heat into the tyres beside them
    float bx=fx*cd-fy*sd,by=fx*sd+fy*cd;sumX+=bx;sumY+=by;mz+=px*by-py*bx;
    if(w<2){fxF+=bx;fyF+=by;}else{fxR+=bx;fyR+=by;}}
   st.FxF=fxF;st.FxR=fxR;st.FyF=fyF;st.FyR=fyR;st.Spin=spin;st.Lock=locked;st.TempGrip=tempSum*.25f;
   // ---- air and gravity ----
   // (v13: the hydraulics set low at speed cut the drag a little; dirty air from a car just ahead takes front downforce)
   float drag=Air*c.CdA*(1f-.4f*Mathf.Clamp01(st.Slipstream))*(1f+.6f*Math.Min(0f,st.RideNow))*u*Math.Abs(u),down=Air*c.ClA*u*u,downF=down*c.AeroFront*(1f-.35f*Mathf.Clamp01(st.DirtyAir)),downR=down*(1f-c.AeroFront);down=downF+downR;
   if(On(16)){float beta=Mathf.Atan2(Math.Abs(v),Math.Max(1f,Math.Abs(u))),sb=Mathf.Sin(beta),cb=Mathf.Cos(beta),rake=Mathf.Clamp(st.Pitch,-.05f,.05f);
    drag*=dens*(1f+1.2f*sb*sb); // A6 thin air; A3 sideways in a slide the car pushes far more air
    downF*=dens*cb*cb*(1f+1.2f*rake);downR*=dens*cb*cb*(1f-.6f*rake); // A2 the downforce stalls in a slide; A1 nose down (braking) more on the front
    if(c.ClA<.15f){float lift=Air*.1f*u*u*dens;downF-=lift*.5f;downR-=lift*.5f;} // A4 a street car's body lifts at speed: lighter near its top speed
    down=downF+downR;}
   if(On(32)){
    // A5 the wind: gusts that come and go along the road (noise over the map), from WindFrom; across the car they push it
    // sideways and, acting ahead of its middle, turn it a little
    if(Wind>0f&&!st.Air){float n=Noise(st.Pos.x*.012f+.37f,st.Pos.z*.012f+.71f),across=Wind*(.4f+1.2f*n)*Mathf.Sin(WindFrom-st.Yaw),area=c.HalfLength*2f*c.Height*.75f,fw2=Air*dens*area*across*Math.Abs(across);sumY+=fw2;mz+=fw2*.3f*c.HalfLength;}}
   // gravity along the ground under the car's own wheels: off the road, down a bank, it rolls with the land (v8; it used
   // to take the course's grade). Not across it: the tyres here can't hold a car still sideways, and a verge's 5 cm step
   // read as a slope crept stopped cars into the kerb and each other (jams in the traffic bench).
   float gx=-G*gsx/Mathf.Sqrt(1f+gsx*gsx)*Hills;
   float ax=(sumX-drag)/m+(st.Air?0f:gx),ay=sumY/m;if(RaceCourse.RoadRealism&&(RaceCourse.RealOff&32)==0&&!st.Air&&Math.Abs(u)>5f)ay-=G*Mathf.Clamp(gsy,-.06f,.06f)*Hills; // v15: across a crowned or banked road, down its slope (not on steeper ground: kerbs, verges)
   st.Ax=ax;st.Ay=ay;
   // ---- integrate: plan (semi-implicit Euler) ----
   st.U+=(ax+r*v)*dt;st.V+=(ay-r*u)*dt;st.R+=mz/c.Iz*dt;
   if(st.U<0f&&!st.Reverse)st.U=Math.Max(st.U,-.5f); // no reversing (except in reverse gear)
   Vector3 vel=fw*st.U+rt*st.V;st.Pos+=vel*dt;st.Yaw+=st.R*dt;st.Distance+=Mathf.Sqrt(st.U*st.U+st.V*st.V)*dt;
   if(Real14&&st.Air&&st.Brake>.3f)st.AirRate+=st.Brake*1.2f*dt; // v14 B2 braking in the air: the wheels' spin tips the nose down
   // ---- integrate: body on its springs ----
   float sumZ=spring[0]+spring[1]+spring[2]+spring[3];
   st.Vy+=((sumZ-down)/m-(st.Air?G*(Flies(road)?1.1f:st.Vy>0f?AirUp:AirDown):G))*dt;st.Y+=st.Vy*dt; /* (v28: over an earth jump it flies as far as it would) */
   float anti=fxTotal<0f?c.AntiDive:c.AntiSquat;
   float pitchM=-(spring[0]+spring[1])*c.A+(spring[2]+spring[3])*c.B-fxTotal*(1f-anti)*hEff+downF*c.A-downR*c.B;
   float rollM=(spring[0]+spring[2]-spring[1]-spring[3])*half-(st.FyF*(hEff-c.RollCentreF)+st.FyR*(hEff-c.RollCentreR));
   st.PitchRate+=pitchM/c.Iy*dt;st.Pitch+=st.PitchRate*dt;st.RollRate+=rollM/c.Ix*dt;st.Roll+=st.RollRate*dt;
   // in the air (v9): the body levels out and its spin dies down, so a car that leaves a crest a little crossed up comes
   // down on its wheels, not on one corner (bench: one landing 60 deg sideways on one side spun a car into the kerb at
   // 39 m/s; the courses' crests are sharper than real roads', 4 m between points)
   // v13: the body keeps the pitch it took off with (a crest: nose down; a kicker: nose up) and lands on it - nose or
   // tail first lands harder and scrubs speed
   if(st.Air){if(!wasAir){st.AirPitch=st.Pitch-Mathf.Atan(gsx);st.AirRate=Mathf.Clamp(st.PitchRate-st.SxRate,-1.5f,1.5f);}st.AirPitch=Mathf.Clamp(st.AirPitch+st.AirRate*dt,-.7f,.7f);st.AirRate*=1f-.3f*dt;
    float air=Math.Min(1f,2.5f*dt);st.R*=1f-.6f*air;st.RollRate*=1f-air;st.Roll*=1f-air;}
   else if(wasAir){float miss=st.AirPitch+Mathf.Atan(rawSx);if(Math.Abs(miss)>.08f){float hard=Math.Abs(miss)-.08f;st.LandSpeed*=1f+2.5f*hard;st.U=Math.Max(0f,st.U-st.U*Math.Min(.25f,hard*.4f));st.PitchRate+=miss*2f;if(st.LandSpeed>2.5f&&st.LandSpeed>st.Bottom){st.Bottom=st.LandSpeed;st.BottomAxle=miss>0f?0:1;}}st.AirPitch=0f;st.AirRate=0f;}
   st.Pitch=Mathf.Clamp(st.Pitch,-.2f,.2f);st.Roll=Mathf.Clamp(st.Roll,-.25f,.25f);
   st.Slip=Mathf.Atan2(st.V,Math.Max(Math.Abs(st.U),1f));
   // brake temperature per axle (v13): heated by its share of the braking at speed (the handbrake heats the rears),
   // cooled by the air going past - the fronts in the cooler air
   float spd=Math.Abs(st.U),wf=c.BrakeFront/.66f,wr=(1f-c.BrakeFront)/.34f,hb=st.Handbrake?.6f:0f;
   st.BrakeF=Math.Max(0f,st.BrakeF+(st.Brake*spd*.0043f*wf-(.034f+.0034f*spd)*st.BrakeF)*dt);
   st.BrakeR=Math.Max(0f,st.BrakeR+((st.Brake*wr+hb)*spd*.0043f-(.026f+.0026f*spd)*st.BrakeR)*dt);
   // fuel burnt by the work the engine does; a battery drained by it (an electric car), charged by braking
   float work=Math.Max(0f,drive)*Math.Max(0f,st.U);
   if(c.Electric){if(c.BatteryKWh>0f)st.Battery=Mathf.Clamp01(st.Battery+(-work/.9f+Math.Min(60000f,st.Brake*c.BrakeForce*spd*.3f))/(c.BatteryKWh*3.6e6f)*dt);}
   else{if(st.Fuel>0f)st.Fuel=Math.Max(0f,st.Fuel-(work/(.28f*34.2e6f)+.0004f)*dt);
    if(c.Hybrid&&c.BatteryKWh>0f)st.Battery=Mathf.Clamp01(st.Battery+((st.Throttle>.8f&&st.Battery>.1f?-work*.15f:0f)+Math.Min(30000f,st.Brake*c.BrakeForce*spd*.25f))/(c.BatteryKWh*3.6e6f)*dt);}}
  static readonly float[] tmpSpring=new float[4],tmpRate=new float[4];
  // v14 each wheel's own steering angle: G1 Ackermann (the inside front wheel turns more - 60% of the true geometry), G2 bump
  // steer (a front wheel toes out as it compresses: kerbs and bumps tug the steering), G3 roll steer (the rears steer a
  // touch with the body's roll, the way that steadies the car)
  // smooth value noise 0-1 (managed: Mathf.PerlinNoise is Unity native code, missing in the bench's Mono)
  static float Hash(int x,int y){uint h=(uint)(x*374761393+y*668265263);h=(h^(h>>13))*1274126177u;return (h^(h>>16))/4294967295f;}
  internal static float Noise(float x,float y){int x0=Mathf.FloorToInt(x),y0=Mathf.FloorToInt(y);float fx=x-x0,fy=y-y0;fx=fx*fx*(3f-2f*fx);fy=fy*fy*(3f-2f*fy);
   return Mathf.Lerp(Mathf.Lerp(Hash(x0,y0),Hash(x0+1,y0),fx),Mathf.Lerp(Hash(x0,y0+1),Hash(x0+1,y0+1),fx),fy);}
  // v15: a bent wheel points off by its toe and shimmies with it as the car goes faster (the rim out of true)
  static float Bent(CarState st,int w){float t=st.Toe[w];return t==0f?0f:t*(1f+.35f*Mathf.Sin(st.Distance*.9f+w*1.7f)*Mathf.Clamp01(Math.Abs(st.U)/25f));}
  static float WheelSteer(CarSetup c,CarState st,int w){if(!On(8))return (w<2?st.Steer:0f)+Bent(st,w);
   if(w>=2)return -.05f*st.Roll+Bent(st,w);
   float d=st.Steer;if(Math.Abs(d)>1e-4f){float exact=Mathf.Atan(c.L/(c.L/Mathf.Tan(d)-c.Py(w)));d+=.6f*(exact-d);}
   return d+.03f*(st.Comp[w]-c.StaticComp(w))*((w&1)==0?1f:-1f)+Bent(st,w);}
  public static volatile float Ambient=.25f; // tyre temperature of the air (RaceEngine: colder in the rain)
  // The plane through the ground under the four wheels: its slope forward (front axle against rear, + uphill) and to
  // the right (+ right side higher).
  public static void Plane(CarSetup c,CarState st,out float sx,out float sy){sx=Mathf.Clamp((st.Road[0]+st.Road[1]-st.Road[2]-st.Road[3])*.5f/c.L,-1.2f,1.2f);sy=Mathf.Clamp((st.Road[1]+st.Road[3]-st.Road[0]-st.Road[2])*.5f/c.Track,-1.2f,1.2f);}
  // The turbo's share of the engine's force (no turbo: all of it); hot brakes fade (up to 40% less bite).
  public static float Boost(CarSetup c,CarState st){return c.Turbo>0f?.62f+.38f*st.Spool:1f;}
  public static volatile bool BrakeFade=true;
  // v14 (user: "30 more ways to make the custom racing physics engine incredibly realistic"): the realism list (Real14, in Step:
  // tyres T1-T9, geometry G1-G3, air A1-A6, power P1-P8, brakes B1-B2); the bench can turn it off (SR_NOREAL14=1). Wind: the
  // wind's strength (m/s, its gusts up to 1.6x), blowing from WindFrom (rad).
  public static volatile bool Real14=true;public static int Real14Off; // bench SR_REALOFF: groups off (1 relaxation, 2 tyre stiffness, 4 camber/flat spots, 8 steering geometry, 16 aero, 32 wind, 64 power, 128 brakes/rolling)
  static bool On(int g){return Real14&&(Real14Off&g)==0;}public static volatile float Wind=3f,WindFrom=.8f; // the bench can turn it off (SR_NOFADE=1)
  public static volatile bool PlaneBody=true; // the bench can turn the ground-plane body off (SR_NOPLANE=1)
  public static float Fade(CarState st){return Fade(st.BrakeHeat);}
  public static float Fade(float heat){return BrakeFade?1f-.4f*Mathf.Clamp01((heat-.55f)/.45f):1f;}
  // Slip angle of the peak side force.
  public static float PeakSlip(CarSetup c,float mu){float b=c.Stiffness/(c.Shape*Math.Max(mu,.05f));return Mathf.Tan(Mathf.PI*.5f/c.Shape)/b;}

  // ---- what this car can do (steady state), for the driver's speed plan ----
  // Load on each wheel of one axle when the car corners at ay (m/s^2): static, plus the lateral load transfer through
  // the roll centre and the springs/bars (the axle's share of the roll stiffness).
  public static float LateralLimit(CarSetup c,float speed){
   float t2=c.Track*c.Track,bars=1f+.8f*c.Hydro,rollF=c.SpringF*t2*.5f+c.BarF*bars*t2,rollR=c.SpringR*t2*.5f+c.BarR*bars*t2,lf=rollF/(rollF+rollR),arm=c.Height-(c.RollCentreF+c.RollCentreR)*.5f;
   float down=Air*c.ClA*speed*speed,lo=0f,hi=25f;if(On(16)&&c.ClA<.15f)down-=Air*.1f*speed*speed; // v14: a street car's lift at speed
   for(int it=0;it<24;it++){float ay=(lo+hi)*.5f;float m=c.Mass;
    float fyF=m*ay*c.B/c.L,fyR=m*ay*c.A/c.L,elastic=m*ay*arm/c.Track;
    float dF=fyF*c.RollCentreF/c.Track+elastic*lf,dR=fyR*c.RollCentreR/c.Track+elastic*(1f-lf);
    float zf=c.StaticF+down*c.AeroFront*.5f,zr=c.StaticR+down*(1f-c.AeroFront)*.5f;
    float capF=Cap(c,0,zf+dF)+Cap(c,1,zf-dF),capR=Cap(c,2,zr+dR)+Cap(c,3,zr-dR);
    if(On(4)){float roll=m*ay*arm/Math.Max(1f,rollF+rollR),keep=1f-Math.Min(.03f,.25f*roll);capF*=keep;capR*=keep;} // v14: the camber the body's roll takes away (the driver plans for it)
    if(fyF<=capF*.97f&&fyR<=capR*.97f)lo=ay;else hi=ay;}
   // (v13: a tall car can't corner past where it would tip: the driver keeps under its stability factor)
   return Math.Min(lo,G*c.Track*.5f/Math.Max(.3f,c.Height)*.92f);}
  static float Cap(CarSetup c,int w,float fz){return fz<=0f?0f:Friction(c,w,fz,1f)*fz;}
  // Straight-line braking (m/s^2): weight moves forward, the brake bias decides which axle runs out of grip first.
  public static float BrakeLimit(CarSetup c){float m=c.Mass;
   if(c.Abs){float a=G;for(int it=0;it<12;it++){float dz=m*a*c.Height/c.L*.5f;float f=Math.Min(c.BrakeForce*c.BrakeFront,2f*Cap(c,0,c.StaticF+dz)*.94f)+Math.Min(c.BrakeForce*(1f-c.BrakeFront),2f*Cap(c,2,Math.Max(0f,c.StaticR-dz))*.94f);a=Mathf.Lerp(a,f/m,.6f);}return a;}
   float lo=0f,hi=20f; // no ABS: the driver can't brake past the axle that locks first
   for(int it=0;it<24;it++){float ax=(lo+hi)*.5f,dz=m*ax*c.Height/c.L*.5f,need=m*ax;
    bool ok=need<=c.BrakeForce&&need*c.BrakeFront<=2f*Cap(c,0,c.StaticF+dz)*.97f&&need*(1f-c.BrakeFront)<=2f*Cap(c,2,c.StaticR-dz)*.97f;if(ok)lo=ax;else hi=ax;}
   return lo;}
  // Steady-state understeer gradient (rad per m/s^2 of lateral acceleration, as s^2/m in delta = (L + K u^2) r / u).
  public static float Understeer(CarSetup c){float cf=2f*c.Stiffness*c.StaticF,cr=2f*c.Stiffness*c.StaticR;return c.Mass/c.L*(c.B/cf-c.A/cr);}
 }
 // Car against car the way racing games do it: pushed apart by weight, a small bounce, and friction along the contact
 // (door to door they drag each other along; a nudge on the rear quarter turns a car round). The racing engine moves
 // every racer at the same moment (RaceEngine.Frame), so two boxes are where they really are when they touch.
 // v13: a slow, leaning contact doesn't bounce (it stays in touch, so the pressure passes through and one car steers the
 // other); the bounce grows with the closing speed (none under 1 m/s, the full 0.2 from 4 m/s).
 public static class CarContact {
  public const float Bounce=.2f,Friction=.35f,Slop=.02f;
  public static volatile bool Real15=true;public static int Off15; // v15 contact (bench SR_NOCONTACT15=1; SR_CONTACTOFF15 bits 1 bounce, 2 grip, 4 lean)
  static float BounceAt(float vn){float v=Math.Abs(vn);if(!Real15||(Off15&1)!=0)return Bounce*Mathf.Clamp01((v-1f)/3f);
   // v15: bumpers spring back from a parking-speed knock; from there the crumple zones take the energy - a real smash
   // hardly bounces at all (0.3 at 3 m/s down to 0.05 at 15 m/s)
   return v<3f?.3f*Mathf.Clamp01((v-1f)/2f):Mathf.Lerp(.3f,.05f,(v-3f)/12f);}
  // ---- v15 (user: physical car-to-car collisions) ----
  // How much grip the touching surfaces have on each other: painted metal sliding 0.35; two wheels side by side, tyre
  // on tyre, 0.65 (the wheels snag: the slower car's front is dragged round); nose to tail with the bumpers square, they
  // lock (0.7): the car pushing steers the car pushed.
  static bool AtWheel(CarSetup c,CarState s,Vector3 cp){Vector3 d=cp-s.Pos;float al=Vector3.Dot(d,s.Fw),ac=Math.Abs(Vector3.Dot(d,s.Rt));return ac>c.HalfWidth-.4f&&(Math.Abs(al-c.A)<.45f||Math.Abs(al+c.B)<.45f);}
  public static int Snags,Locks;
  static float Grip(CarSetup ca,CarState a,CarSetup cb,CarState b,Vector3 n,Vector3 cp){if(!Real15||(Off15&2)!=0)return Friction;
   Vector3 fa=a.Fw,fb=b.Fw;fa.y=0f;fb.y=0f;
   if(Math.Abs(Vector3.Dot(n,fa))>.8f&&Math.Abs(Vector3.Dot(n,fb))>.8f&&Vector3.Dot(fa,fb)>.8f){Locks++;return .7f;}
   if(Math.Abs(Vector3.Dot(n,a.Rt))>.7f&&Math.Abs(Vector3.Dot(n,b.Rt))>.7f&&AtWheel(ca,a,cp)&&AtWheel(cb,b,cp)){Snags++;return .65f;}
   return Friction;}
  // the body's top (m above the ground), from its centre of gravity
  static float Top(CarSetup c){return Mathf.Clamp(c.Height*2.4f,.9f,3.5f);}
  // The blow lands where the two bodies overlap in height (halfway up the lower one): above a car's centre of gravity it
  // leans the body away and pitches it; a low sports car under a tall one is tipped more than the tall one is
  static void Lean(CarSetup c,CarState s,Vector3 imp,float hc){if(!Real15||(Off15&4)!=0)return;float lever=hc-c.Height;
   s.RollRate+=Mathf.Clamp(Vector3.Dot(imp,s.Rt)*lever/Math.Max(1f,c.Ix),-.8f,.8f);s.PitchRate+=Mathf.Clamp(Vector3.Dot(imp,s.Fw)*lever/Math.Max(1f,c.Iy),-.5f,.5f);}
  static float HitHeight(CarSetup ca,CarSetup cb){return .5f*(.25f+Math.Min(Top(ca),Top(cb)));}
  // Where two boxes touch: the corners of each that are inside the other, averaged (halfway between them if none are).
  public static Vector3 Point(Vector3 c1,Vector3 f1,float hl1,float hw1,Vector3 c2,Vector3 f2,float hl2,float hw2){
   f1.y=0f;f2.y=0f;if(f1.sqrMagnitude<1e-6f||f2.sqrMagnitude<1e-6f)return (c1+c2)*.5f;f1.Normalize();f2.Normalize();
   Vector3 r1=new Vector3(f1.z,0f,-f1.x),r2=new Vector3(f2.z,0f,-f2.x),sum=Vector3.zero;int n=0;
   for(int q=0;q<4;q++){float sx=(q&1)==0?1f:-1f,sz=(q&2)==0?1f:-1f;
    Vector3 a=c1+f1*(hl1*sz)+r1*(hw1*sx),d=a-c2;if(Math.Abs(Vector3.Dot(d,f2))<=hl2&&Math.Abs(Vector3.Dot(d,r2))<=hw2){sum+=a;n++;}
    Vector3 b=c2+f2*(hl2*sz)+r2*(hw2*sx);d=b-c1;if(Math.Abs(Vector3.Dot(d,f1))<=hl1&&Math.Abs(Vector3.Dot(d,r1))<=hw1){sum+=b;n++;}}
   Vector3 p=n>0?sum/n:(c1+c2)*.5f;p.y=(c1.y+c2.y)*.5f;return p;}
  // Two racers: n points from b to a, depth how far they overlap. Returns the closing speed (m/s, 0 when already
  // parting); slide: how fast they rub along each other.
  public static float Resolve(CarSetup ca,CarState a,CarSetup cb,CarState b,Vector3 n,float depth,Vector3 cp,out float slide){
   float ma=ca.Mass,mb=cb.Mass,push=Math.Max(0f,depth-Slop);a.Pos+=n*(push*mb/(ma+mb));b.Pos-=n*(push*ma/(ma+mb));slide=0f;
   Vector3 ra=cp-a.Pos,rb=cp-b.Pos;ra.y=0f;rb.y=0f;
   Vector3 rel=a.Velocity+new Vector3(ra.z,0f,-ra.x)*a.R-(b.Velocity+new Vector3(rb.z,0f,-rb.x)*b.R);float vn=Vector3.Dot(rel,n);
   if(vn>=0f)return 0f;
   float na=RaceDriver.Cross(ra,n),nb=RaceDriver.Cross(rb,n),k=1f/ma+na*na/ca.Iz+1f/mb+nb*nb/cb.Iz,j=-(1f+BounceAt(vn))*vn/k;
   RaceDriver.Apply(ca,a,ra,n*j);RaceDriver.Apply(cb,b,rb,-n*j);float hc=HitHeight(ca,cb);Lean(ca,a,n*j,hc);Lean(cb,b,-n*j,hc);
   Vector3 tan=rel-n*vn;float vt=tan.magnitude;slide=vt;
   if(vt>.05f){tan/=vt;float ta=RaceDriver.Cross(ra,tan),tb=RaceDriver.Cross(rb,tan),kt=1f/ma+ta*ta/ca.Iz+1f/mb+tb*tb/cb.Iz,jt=Math.Min(Grip(ca,a,cb,b,n,cp)*j,vt/kt);
    RaceDriver.Apply(ca,a,ra,-tan*jt);RaceDriver.Apply(cb,b,rb,tan*jt);}
   return -vn;}
  // A racer against a car the game drives (or a wreck): only the racer moves here. otherMass 0: it doesn't give at
  // all; else it takes its share of the impulse (it is being knocked into a crash). impulse: what the racer got.
  public static float Hit(CarSetup ca,CarState a,Vector3 otherVel,float otherMass,Vector3 n,float depth,Vector3 cp,out float slide,out float impulse){
   a.Pos+=n*Math.Max(0f,depth-Slop);slide=0f;impulse=0f;Vector3 ra=cp-a.Pos;ra.y=0f;
   Vector3 rel=a.Velocity+new Vector3(ra.z,0f,-ra.x)*a.R-otherVel;float vn=Vector3.Dot(rel,n);if(vn>=0f)return 0f;
   float na=RaceDriver.Cross(ra,n),k=1f/ca.Mass+na*na/ca.Iz+(otherMass>0f?1f/otherMass:0f),j=-(1f+BounceAt(vn))*vn/k;impulse=j;RaceDriver.Apply(ca,a,ra,n*j);Lean(ca,a,n*j,.5f*(.25f+Math.Min(Top(ca),1.5f)));
   Vector3 tan=rel-n*vn;float vt=tan.magnitude;slide=vt;
   if(vt>.05f){tan/=vt;float ta=RaceDriver.Cross(ra,tan),kt=1f/ca.Mass+ta*ta/ca.Iz,jt=Math.Min(Friction*j,vt/kt);RaceDriver.Apply(ca,a,ra,-tan*jt);}
   return -vn;}
 }
 // What the simulation leaves for the renderer: sparks where metal meets metal or a barrier, debris from a real smash,
 // backfire pops. A small ring the Unity thread drains every frame (one writer: the simulation thread).
 public static class FxEvents {
  public const byte Sparks=0,Debris=1,Backfire=2,FlashPass=3,CameraFlash=4,Confetti=5,Shockwave=6;
  public struct Item {public Vector3 Pos,Dir;public float Power;public byte Kind;public ushort Car;public uint Frame;}
  static readonly Item[] ring=new Item[256];static volatile int head;
  public static void Add(Vector3 pos,Vector3 dir,float power,byte kind,uint frame,ushort car=0){int i=head;ring[i&255]=new Item{Pos=pos,Dir=dir,Power=power,Kind=kind,Frame=frame,Car=car};head=i+1;}
  public static int Head{get{return head;}}
  public static Item Get(int i){return ring[i&255];}
 }
}
