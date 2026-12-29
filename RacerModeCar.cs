using System;
using System.Collections.Generic;
using UnityEngine;
namespace CitiesStreetRacing {
 // Racer mode (v19, 2026-12-24; user: "A feature the player can switch to being a racer and it completely changes the
 // way that the game engine plays to more of a Midnight Club video game style play. So the buildings and everything
 // convert to actually having collision ... the game will have similar mechanics ... including the physics").
 // This file: the car and how it hits things. Plain maths, no engine calls, so VerifyStreet.cs drives it offline.
 // An arcade car, not the racing engine's simulation (VehiclePhysics.cs): it turns as fast as its grip allows, slides on
 // the handbrake and holds the slide on the throttle, carries its speed through, and shrugs off kerbs.
 //  RacerModeCity.cs what there is to hit; RacerModeRace.cs the races and the other drivers; RacerMode.cs the mode itself.
 public struct RmInput {public float Steer,Throttle,Brake,LeanX,LeanY;public bool Hand,Nitro,Lean;}
 // What a car can do once its meter has filled, by the sort of car: small fast cars slow the world down to thread
 // through it, heavy ones plough through whatever is in the way, muscle cars throw the traffic aside.
 public enum RmPower {Focus,Ram,Shock}

 public static class RmMath {
  public static bool Ok(float f){return !float.IsNaN(f)&&!float.IsInfinity(f);}
  public static bool Ok(Vector3 v){return Ok(v.x)&&Ok(v.y)&&Ok(v.z);}
  public const float G=9.81f;
  public static float Wrap(float a){if(a>1000f||a<-1000f)a=Ok(a)?a-2f*Mathf.PI*Mathf.Floor(a/(2f*Mathf.PI)):float.NaN; /* (endless is never done) */while(a>Mathf.PI)a-=2f*Mathf.PI;while(a<-Mathf.PI)a+=2f*Mathf.PI;return a;}
  public static Vector2 Flat(Vector3 v){return new Vector2(v.x,v.z);}
  public static float Smooth(float rate,float dt){return 1f-Mathf.Exp(-rate*dt);}
  // One thing trailing another that went evenly from was to to in dt: the same path however long the frames are (v20.1: with
  // Smooth alone the picture bobbed on a slope whenever the frames were uneven).
  public static float Trail(float now,float was,float to,float rate,float dt){if(!(dt>1e-5f))return now;float s=(to-was)/(dt*rate);return to-s+(now-was+s)*Mathf.Exp(-rate*dt);}
  // (Unity's own Quaternion builders are engine calls: these run anywhere)
  public static Quaternion Axis(Vector3 axis,float rad){float s=Mathf.Sin(rad*.5f);return new Quaternion(axis.x*s,axis.y*s,axis.z*s,Mathf.Cos(rad*.5f));}
  public static Quaternion Norm(Quaternion q){float m=Mathf.Sqrt(q.x*q.x+q.y*q.y+q.z*q.z+q.w*q.w);return m<1e-6f?new Quaternion(0,0,0,1):new Quaternion(q.x/m,q.y/m,q.z/m,q.w/m);}
  // Facing yaw, standing on a surface whose upward direction is `up`.
  public static Quaternion Stand(float yaw,Vector3 up){Quaternion turn=Axis(Vector3.up,yaw);float c=Mathf.Clamp(up.y,-1f,1f);if(c>.99999f)return turn;Vector3 ax=new Vector3(up.z,0f,-up.x);float m=ax.magnitude;if(m<1e-6f)return turn;return Axis(ax/m,Mathf.Acos(c))*turn;}
  public static Quaternion Turn(Quaternion q,Vector3 w,float dt){float a=w.magnitude;return a<1e-6f?q:Norm(Axis(w/a,a*dt)*q);}
 }

 // The numbers of one car. Speeds m/s, accelerations m/s^2.
 public enum RmDrive {Front,Rear,All} // which wheels pull
 public sealed class RmSpec {
  public bool Bike{get{return Type==CarType.Bike;}}
  public CarType Type;public RmPower Power;public float Top,Accel,Grip,Slide,Brake,Mass,Radius;public int Shots;public Vector3 Size;
  public float Steer=1f,Shift=1f,Push=1f,Shot=1f,Frail=1f,Rough=1f,Landing=1f,Trail=.88f,Break=.38f,Scrub=1f,Sway=1f;
  // v22. Drive: which wheels pull. Hop, HopMost: how much of a climb it takes into the air with it, and the most (m/s). Angle: how far round it is held in a slide by a person at the wheel (radians). Down: grip and brakes it gains at 60 m/s (its wings). Loose: how readily its back steps out on the throttle
  public RmDrive Drive=RmDrive.Rear;public float Hop=.5f,HopMost=5.5f,Angle=.52f,Down,Loose=.4f;
  public float Rain=1f,Bite=1f,Lag,Low; // v22. Rain: how much of a wet road's loss its tyres feel. Bite: how well the wheels that pull put it down. Lag: seconds its turbo takes to wake. Low: how much lower than it came it stands (m; drawn only)
  public float Kick{get{return 1.8f+.34f*Accel;}} // what the nitro pushes (m/s^2)

  public static RmSpec For(CarType t,Vector3 size,float speed=1f){
   RmSpec s=new RmSpec{Type=t,Size=new Vector3(Mathf.Clamp(size.x,1.3f,3f),Mathf.Clamp(size.y,.9f,4f),Mathf.Clamp(size.z,2.6f,9f))};
   switch(t){ //                 top       pull        grip       slide     brakes     weight      turning circle   nitro    the car's own move
    case CarType.Compact:s.Set(  50f,      5.2f,       12f,       .46f,     12.5f,     1050f,      4.8f,            3,       RmPower.Focus);break;
    case CarType.Tuner:s.Set(    64f,      7.6f,       14.5f,     .5f,      15f,       1300f,      5f,              4,       RmPower.Focus);break;
    case CarType.Exotic:s.Set(   80f,      9.6f,       16f,       .5f,      16.5f,     1450f,      5.4f,            3,       RmPower.Focus);break;
    case CarType.Rally:s.Set(    60f,      8.2f,       14f,       .46f,     14.5f,     1280f,      4.8f,            3,       RmPower.Focus);break;
    case CarType.Muscle:s.Set(   68f,      8.6f,       12.6f,     .44f,     12.8f,     1700f,      5.8f,            3,       RmPower.Shock);break;
    case CarType.Truck:s.Set(    52f,      6.2f,       11.2f,     .42f,     11.5f,     2300f,      6.4f,            3,       RmPower.Ram);break;
    case CarType.Van:s.Set(      47f,      4.8f,       10.8f,     .42f,     11.2f,     2000f,      6.2f,            3,       RmPower.Ram);break;
    case CarType.Bike:s.Set(     68f,      10.5f,      13.5f,     .4f,      14f,       240f,       4f,              3,       RmPower.Focus);s.Size=new Vector3(Mathf.Clamp(size.x,.6f,.95f),Mathf.Clamp(size.y,1f,2.1f),Mathf.Clamp(size.z,1.6f,3f));break;
    case CarType.Police:s.Set(   66f,      8.6f,       14f,       .5f,      15f,       1850f,      5.4f,            0,       RmPower.Ram);break;
    default:s.Set(               60f,      6.6f,       13f,       .46f,     13.5f,     1550f,      5.2f,            3,       RmPower.Shock);break;}
   s.Nature();s.Top*=speed;s.Accel*=Mathf.Lerp(1f,speed,.6f);return s;}
  // How it behaves, by its sort: which wheels pull, how quickly it answers, how it rolls, leaves the ground and slides.
  void Nature(){switch(Type){ //              pulls         answers  rolls  hop   most  angle  wings loose
    case CarType.Compact:Be(RmDrive.Front,.92f, 1.1f, .52f, 5.5f, .40f, 0f,   .2f);break;
    case CarType.Tuner:Be(  RmDrive.Rear, 1.08f,.7f,  .56f, 6.5f, .66f, .04f, .8f);break;
    case CarType.Exotic:Be( RmDrive.Rear, 1.15f,.4f,  .60f, 7f,   .46f, .12f, .35f);break;
    case CarType.Rally:Be(  RmDrive.All,  1.04f,.95f, .66f, 7.5f, .62f, .03f, .6f);Rough=.5f;break; // (v28: loose ground costs it half of what it costs others)
    case CarType.Muscle:Be( RmDrive.Rear, .84f, 1.3f, .48f, 5.5f, .72f, 0f,   1f);break;
    case CarType.Truck:Be(  RmDrive.All,  .70f, 1.6f, .40f, 4.2f, .36f, 0f,   .2f);Rough=.55f;break;
    case CarType.Van:Be(    RmDrive.Front,.64f, 1.8f, .36f, 3.6f, .30f, 0f,   .1f);Rough=.85f;break;
    case CarType.Bike:Be(   RmDrive.Rear, 1f,   1f,   .70f, 8f,   .30f, 0f,   0f);break;
    case CarType.Police:Be( RmDrive.All,  1f,   .85f, .50f, 5.5f, .50f, .03f, .4f);break;
    default:Be(             RmDrive.Rear, .86f, 1.05f,.48f, 5f,   .52f, .02f, .4f);break;}}
  void Be(RmDrive d,float steer,float sway,float hop,float most,float angle,float down,float loose){Drive=d;Steer=steer;Sway=sway;Hop=hop;HopMost=most;Angle=angle;Down=down;Loose=loose;}
  void Set(float top,float accel,float grip,float slide,float brake,float mass,float radius,int shots,RmPower p){Top=top;Accel=accel;Grip=grip;Slide=slide;Brake=brake;Mass=mass;Radius=radius;Shots=shots;Power=p;}
 }

 // Something the car's outline has met. N points away from it; Mass 0: it doesn't budge; Break > 0: it gives way when hit
 // faster than this (m/s) and costs the car its share of the speed.
 public struct RmContact {public Vector2 N,At,Vel;public float Depth,Mass,Break,Y;public bool Face;public object What;}
 public struct RmHit {public Vector3 At,N;public float Speed;public byte Kind;} // Kind 0 wall, 1 a car, 2 something broken, 3 a landing
 // The city as a car feels it.
 public interface IRmWorld {
  // The surface to stand on at `at` (nothing higher than at.y+reach); grip 1 on tarmac.
  bool Ground(RmCar car,Vector3 at,float reach,out float y,out float grip);
  void Touch(RmCar car,RmBox box,float y0,float y1,List<RmContact> hits);
  // A contact was broken through or struck: the city throws it. push: the momentum it was given.
  void Struck(RmCar car,RmContact c,float closing,Vector2 push);
 }

 // The car's outline seen from above.
 public struct RmBox {
  public Vector2 C,F,R;public float W,L; // middle, forward, right; half width and half length
  public RmBox(Vector3 at,float yaw,float halfW,float halfL){C=new Vector2(at.x,at.z);float s=Mathf.Sin(yaw),c=Mathf.Cos(yaw);F=new Vector2(s,c);R=new Vector2(c,-s);W=halfW;L=halfL;}
  public float Reach{get{return Mathf.Sqrt(W*W+L*L);}}
  Vector2 In(Vector2 p){p-=C;return new Vector2(p.x*R.x+p.y*R.y,p.x*F.x+p.y*F.y);}
  Vector2 Dir(Vector2 l){return R*l.x+F*l.y;}

  // against a post
  public bool Post(Vector2 p,float r,out RmContact c){c=new RmContact();Vector2 q=In(p);Vector2 k=new Vector2(Mathf.Clamp(q.x,-W,W),Mathf.Clamp(q.y,-L,L)),d=k-q;float m2=d.sqrMagnitude;if(m2>=r*r)return false;
   if(m2>1e-8f){float m=Mathf.Sqrt(m2);c.N=Dir(d/m);c.Depth=r-m;c.At=C+Dir(k);return true;}
   float dx=W-Math.Abs(q.x),dz=L-Math.Abs(q.y);if(dx<dz){c.N=Dir(new Vector2(q.x>0f?-1f:1f,0f));c.Depth=dx+r;}else{c.N=Dir(new Vector2(0f,q.y>0f?-1f:1f));c.Depth=dz+r;}c.At=p;return true;}

  // against a stretch of wall (n: the wall's own direction, either side of it)
  public bool Wall(Vector2 a,Vector2 b,out RmContact c){c=new RmContact();Vector2 p=In(a),q=In(b),d=q-p;
   // the part of it inside the outline
   float t0=0f,t1=1f;if(!Clip(p.x,d.x,W,ref t0,ref t1)||!Clip(p.y,d.y,L,ref t0,ref t1))return false;
   Vector2 m=p+d*((t0+t1)*.5f);float len=d.magnitude;
   // out along the wall's face, or - at a wall's end - straight back off it
   float dx=W-Math.Abs(m.x),dz=L-Math.Abs(m.y);Vector2 bx=new Vector2(m.x>0f?-1f:1f,0f),bz=new Vector2(0f,m.y>0f?-1f:1f);
   float x0=Math.Min(p.x+d.x*t0,p.x+d.x*t1),x1=Math.Max(p.x+d.x*t0,p.x+d.x*t1),z0=Math.Min(p.y+d.y*t0,p.y+d.y*t1),z1=Math.Max(p.y+d.y*t0,p.y+d.y*t1);
   float px=m.x>0f?W-x0:x1+W,pz=m.y>0f?L-z0:z1+L; // how far to go sideways or lengthways to clear all of it
   if(len>.01f){Vector2 n=new Vector2(-d.y,d.x)/len;float s=-Vector2.Dot(p,n);if(s<0f){n=-n;s=-s;} /* (towards the car's middle) */
    float ext=W*Math.Abs(n.x)+L*Math.Abs(n.y),pen=ext-s;if(pen<=0f)return false;
    if(pen<=Math.Min(px,pz)*1.6f+.02f){c.N=Dir(n);c.Depth=pen;c.Face=true;c.At=C+Dir(Corner(n));
     // (the corner that is through the wall; when that corner is off the end of the wall, where they cross)
     Vector2 cr=Corner(n);float along=Vector2.Dot(cr-p,d)/(len*len);if(along<-.05f||along>1.05f)c.At=C+Dir(m);return true;}}
   if(px<pz){c.N=Dir(bx);c.Depth=px;}else{c.N=Dir(bz);c.Depth=pz;}c.At=C+Dir(m);return true;}
  Vector2 Corner(Vector2 n){return new Vector2(Math.Abs(n.x)<.02f?0f:n.x>0f?-W:W,Math.Abs(n.y)<.02f?0f:n.y>0f?-L:L);}
  static bool Clip(float p,float d,float h,ref float t0,ref float t1){if(Math.Abs(d)<1e-7f)return Math.Abs(p)<h;float a=(-h-p)/d,b=(h-p)/d;if(a>b){float s=a;a=b;b=s;}if(a>t0)t0=a;if(b<t1)t1=b;return t0<t1;}

  // against another box
  public bool Box(RmBox o,out RmContact c){c=new RmContact();Vector2 d=C-o.C;float best=1e9f;Vector2 n=Vector2.zero;
   for(int i=0;i<4;i++){Vector2 ax=i==0?R:i==1?F:i==2?o.R:o.F;float s=Vector2.Dot(d,ax),e=Span(ax)+o.Span(ax),pen=e-Math.Abs(s);if(pen<=0f)return false;if(pen<best-.001f){best=pen;n=s<0f?-ax:ax;}}
   c.N=n;c.Depth=best;
   // where: the middle of the corners of each that are inside the other
   Vector2 sum=Vector2.zero;int k=0;for(int i=0;i<4;i++){Vector2 a=At(i),b=o.At(i);if(o.Has(a,.05f)){sum+=a;k++;}if(Has(b,.05f)){sum+=b;k++;}}
   c.At=k>0?sum/k:C-n*Math.Max(0f,Span(n)-best*.5f);return true;}
  public float Span(Vector2 ax){return W*Math.Abs(Vector2.Dot(R,ax))+L*Math.Abs(Vector2.Dot(F,ax));}
  public Vector2 At(int i){return C+R*((i&1)==0?W:-W)+F*((i&2)==0?L:-L);}
  public bool Has(Vector2 p,float more){Vector2 q=In(p);return Math.Abs(q.x)<=W+more&&Math.Abs(q.y)<=L+more;}
 }

 public sealed partial class RmCar {
  public RmSpec S;public object Tag; // Tag: what the city keeps for this car (RacerModeCity.cs)
  public Vector3 P,V;public float Yaw,YawRate; // P: the middle of the car at the ground
  public Vector3 Up=Vector3.up;public float Pitch,Roll,AirPitch,AirRoll; // on top of the ground's own slope: two wheels, wheelies, turning over in the air
  public bool Grounded=true,Drifting,Reverse;public float AirTime,Surface=1f,SteerNow,DriftTime,DriftAngle,Wheel; // Wheel: how far the wheels have rolled
  public float LeanBody,DipBody,HeaveBody; // how the body sits on its springs (drawn only)
  // v22, the nitro is a tank: it burns while the button is held and stops when it is let go. Tank: seconds of it left. Boost: how hard it burns now (0-1; the flame, the sound, the screen: over 0). Shots: the same in bars, a full bar ShotTime*S.Shot seconds.
  public float Tank;public int Shots{get{return Mathf.CeilToInt(Tank/Bar-.02f);}set{Tank=Math.Max(0,value)*Bar;}}public float Bar{get{return ShotTime*Mathf.Max(.1f,S.Shot);}}public float Full{get{return S.Shots*Bar;}}
  public float Boost,Slip,Draft,DraftLeft,Meter,PowerLeft,Burn,Launch,Damage; // Boost, Slip: seconds of nitro and slipstream boost left
  public float Scale=1f,TopScale=1f; // the other drivers' help and hindrance (rubber band)
  public int Gear=1;public float Rpm=.2f,ShiftCut;public float Clean; // Clean: seconds since the last knock
  public readonly List<RmHit> Hits=new List<RmHit>();
  // v21. Bank: how far a motorcycle leans into its bend (radians, + to the right; only drawn). Fell: it has thrown its rider
  // (it lies there until whoever drives it puts it back). Wet: how wet the road is, 0-1. Blown: a tyre is gone (spike strips) until Mend.
  // FellV: how fast it was going as it fell. Safe: seconds left in which it can't fall (Put gives a fallen one two).
  // Steady: how much more than the player's a rider sits out before he is thrown (the other drivers: RmPilot.Be).
  public float Ease; // drawn only: how much of the slope it had in the air is still seen after a landing (radians): the body comes down onto the road in a tenth of a second, not in one picture
  public float Bank,Wet,Safe,Steady=1f;public bool Fell,Blown;public Vector3 FellV;float hold=1f,blow,sloped,layTo=1f;Vector3 kept;bool keeps; // hold: Hold, of this step; blow: which way the blown tyre pulls; layTo: the side it lies on; kept: how it went at the end of its last step
  public byte Bends; /* what the city says of the road just looked at: RmRoad.Bends */float lastLat,light,held; /* held: how far its nose, tail or floor holds it over its wheels */bool nitroHeld,dry;float stood,tailOn,hopTo=float.MaxValue,slipLeft,slipKeep,wantOver,flick,flickSide,hook;/* v22 */public bool Hands;/* a person drives it: slides are entered and held the way a person does (the other drivers have a law of their own: RmPilot) */public float Foot;/* the brake pedal, as far as the foot is down */public float Spin;/* 0-1: the wheels that pull are spinning */readonly List<RmContact> hits=new List<RmContact>();
  public RmCar(RmSpec s,Vector3 at,float yaw){S=s;P=at;Yaw=yaw;Shots=s.Shots;}
  public Vector3 Forward{get{return new Vector3(Mathf.Sin(Yaw),0f,Mathf.Cos(Yaw));}}
  public Vector3 Right{get{return new Vector3(Mathf.Cos(Yaw),0f,-Mathf.Sin(Yaw));}}
  public float Speed{get{return Mathf.Sqrt(V.x*V.x+V.z*V.z);}}
  public float U{get{return V.x*Mathf.Sin(Yaw)+V.z*Mathf.Cos(Yaw);}}
  public Quaternion Rot{get{Quaternion q=RmMath.Stand(Yaw,Up);float p=Pitch+AirPitch,r=Roll+AirRoll-Bank;return p==0f&&r==0f?q:q*RmMath.Axis(Vector3.right,-p)*RmMath.Axis(Vector3.forward,r);}}
  // Up on two wheels the car is narrower: it fits through gaps it otherwise wouldn't.
  public float HalfWidth{get{return S.Size.x*.5f*Mathf.Lerp(1f,.62f,Mathf.Clamp01(Math.Abs(Roll)/.6f));}}
  public RmBox Box{get{return new RmBox(P,Yaw,HalfWidth,S.Size.z*.5f);}}
  public bool Ramming{get{return PowerLeft>0f&&S.Power==RmPower.Ram;}}
  public bool Focused{get{return PowerLeft>0f&&S.Power==RmPower.Focus;}}

  public const float ShotTime=2.1f,SlipTime=2.4f,FocusTime=3.2f,RamTime=5f,MeterNeeds=.3f;
  // Start the car's own move (true: it started). The shock is one blow: the mode throws the traffic (Struck).
  public bool UsePower(){if(PowerLeft>0f||Meter<MeterNeeds||Fell)return false;if(S.Power==RmPower.Shock){if(Meter<.5f)return false;Meter-=.5f;PowerLeft=.6f;}else PowerLeft=Meter*(S.Power==RmPower.Focus?FocusTime:RamTime);return true;}
  public bool In_Lock(RmInput i){return i.Brake>.8f&&Speed>14f&&!Reverse;} // (braking hard enough to mark the road)
  public void Fill(float by){Meter=Mathf.Clamp01(Meter+by);}
  public void Stop(){V=Vector3.zero;YawRate=light=held=Bank=Ease=0f;keeps=false;Drifting=false;Boost=Slip=Launch=Burn=0f;Foot=Spin=slipLeft=wantOver=hook=0f;dry=false;Calm();AirPitch=AirRoll=Pitch=Roll=0f;SteerNow=0f;Reverse=false;}
  public void Put(Vector3 at,float yaw){Stop();if(Fell){Fell=false;Safe=Math.Max(Safe,2f);}P=at;Yaw=yaw;Up=Vector3.up;Grounded=true;AirTime=0f;lastLat=0f;Rpm=.2f;Gear=1;Wheel=0f;ShiftCut=0f;Surface=1f;DriftAngle=0f;LeanBody=DipBody=HeaveBody=0f;if(!RmMath.Ok(Damage))Damage=0f;if(!RmMath.Ok(Meter))Meter=0f;}
  // Repaired: no dents, all its tyres, on its wheels. (Being put back on the road is no repair: a blown tyre stays blown.)
  public void Mend(){Damage=0f;Blown=false;Fresh();if(Fell){Fell=false;Safe=Math.Max(Safe,2f);}}
  // What the weather and a blown tyre leave of the grip and the brakes; 1 on a dry road, exactly.
  public static float HoldOf(float wet,bool blown,float rain=1f){float h=wet>0f?1f-.22f*Mathf.Clamp01(wet)*rain:1f;return blown?h*.6f:h;}
  public float Hold{get{return HoldOf(Wet,Blown,S.Rain);}}public float Spool=.2f; // v22: how far a turbo has woken (0-1)
  // A motorcycle goes down (was: how it was going): from here on it only slides.
  public void Tip(Vector3 was){if(Fell||Safe>0f||!S.Bike)return;Fell=true;FellV=was;layTo=Math.Abs(Bank)>.1f?Mathf.Sign(Bank):YawRate<0f?-1f:1f;Boost=Slip=Launch=Burn=PowerLeft=0f;Drifting=Reverse=false;Clean=0f;Damage=Math.Min(1f,Damage+(.08f+.003f*was.magnitude)*S.Frail);YawRate=Mathf.Clamp(YawRate+layTo*1.2f,-3f,3f);}
  // Every number of it a number: what isn't spreads to the camera and from there to the whole picture (v20: the black screen).
  public bool Sane{get{return RmMath.Ok(P)&&RmMath.Ok(V)&&RmMath.Ok(Up)&&RmMath.Ok(Yaw)&&RmMath.Ok(YawRate)&&RmMath.Ok(Rpm)&&RmMath.Ok(Wheel)&&RmMath.Ok(LeanBody+DipBody+HeaveBody+Bank+Ease)&&RmMath.Ok(Damage+Meter);}}

  // One moment of driving. The caller keeps dt small (RacerMode: 1/120 s).
  public void Step(RmInput i,IRmWorld w,float dt){if(!(dt>1e-5f))return; /* no time has passed: below it is divided by */if(!RmMath.Ok(i.Steer)||!RmMath.Ok(i.Throttle)||!RmMath.Ok(i.Brake)||!RmMath.Ok(i.LeanX)||!RmMath.Ok(i.LeanY))i=new RmInput(); /* (a stick or a driver that gives no number: it would never leave the steering again) */if(!RmMath.Ok(SteerNow))SteerNow=0f;
   hold=Hold;Feel(ref i,dt);if(Safe>0f)Safe=Math.Max(0f,Safe-dt);if(Blown){if(blow==0f)blow=((int)(P.x*7f+P.z*3f)&1)==0?1f:-1f;}else blow=0f;
   if(S.Bike){ // knocked over by something outside its own step (another racer, a shock wave)?
    if(keeps&&!Fell){float x=V.x-kept.x,z=V.z-kept.z;if(x*x+z*z>49f*Steady*Steady)Tip(kept);}if(Fell)i=new RmInput();}
   Timers(i,dt);Drive(i,dt);
   float move=V.magnitude*dt;int n=Mathf.Clamp(Mathf.CeilToInt(move/.35f),1,6);float h=dt/n;
   for(int k=0;k<n;k++){P+=V*h;Yaw=RmMath.Wrap(Yaw+YawRate*h);Collide(w);}
   Land(i,w,dt);Body(i,dt);if(S.Bike){kept=V;keeps=true;}}

  void Timers(RmInput i,float dt){
   if(Ease!=0f){Ease*=Mathf.Exp(-20f*dt);if(Math.Abs(Ease)<1e-4f)Ease=0f;}
   Clean+=dt;
   bool press=i.Nitro&&!nitroHeld;nitroHeld=i.Nitro;
   Nitro(i.Nitro,press,dt);if(S.Lag>0f)Spool=Mathf.MoveTowards(Spool,i.Throttle>.6f&&!Reverse?1f:.2f,dt/S.Lag);
   hook=Math.Max(0f,hook-dt);Launch=Math.Max(0f,Launch-dt);ShiftCut=Math.Max(0f,ShiftCut-dt);
   if(DraftLeft>0f){DraftLeft-=dt;if(DraftLeft<=0f){DraftLeft=0f;Draft=0f;}}
   if(PowerLeft>0f){PowerLeft=Math.Max(0f,PowerLeft-dt);if(S.Power!=RmPower.Shock)Meter=Mathf.Clamp01(PowerLeft/(S.Power==RmPower.Focus?FocusTime:RamTime));}
   else if(S.Power==RmPower.Focus){if(Speed>13.4f&&Clean>1f)Fill(.07f*dt);}
   else if(S.Power==RmPower.Shock&&Drifting)Fill(.28f*dt);}

  // Held it burns, let go it stops, and what is left stays in the tank. A slipstream's push comes first and costs nothing.
  // Off the ground it gives no push, so it takes nothing out of the tank either. Run dry it wants a new press.
  void Nitro(bool held,bool press,float dt){
   if(press){dry=false;if(DraftLeft>0f){DraftLeft=0f;Draft=0f;slipLeft=SlipTime;}}if(!held)dry=false;
   bool on=held&&!dry&&!Reverse,free=on&&slipLeft>0f,own=on&&!free&&(Boost>0f?Tank>0f:Tank>.12f);
   if(slipLeft>0f){if(free){slipKeep=3f;if(Grounded)slipLeft-=dt;if(slipLeft<=0f){slipLeft=0f;dry=true;}}else if((slipKeep-=dt)<=0f)slipLeft=0f;}
   Slip=free?Math.Max(slipLeft,.001f):0f;
   if(own&&Grounded){Tank-=dt*(.35f+.65f*Boost);if(Tank<=0f){Tank=0f;dry=true;own=false;}}
   Boost=Mathf.MoveTowards(Boost,own?1f:0f,dt*(own?7f:5f));}
  // The tank fills again with driving, three times as fast in a slide, twice in a slipstream; not while it burns. rate: bars a second.
  public void Refill(float rate,float dt){if(S.Shots<=0||Boost>0f||Slip>0f||Fell||Tank>=Full||Speed<12f)return;Tank=Math.Min(Full,Tank+rate*Bar*dt*(Drifting?3f:Draft>.05f?2f:1f));}
  public void Pour(float bars){if(S.Shots>0&&bars>0f)Tank=Math.Min(Full,Tank+bars*Bar);}

  // Behind another racer, in its wake (gap m, side m): the meter fills, faster the closer.
  public void Wake(float gap,float side,float dt){if(DraftLeft>0f||Slip>0f||slipLeft>0f)return;
   if(gap>0f&&gap<28f&&Math.Abs(side)<2.4f&&Speed>15f){Draft+=dt*Mathf.Lerp(.55f,.18f,gap/28f);if(Draft>=1f){Draft=1f;DraftLeft=4f;}}else Draft=Math.Max(0f,Draft-dt*.12f);}

  float Top{get{float t=S.Top*TopScale;if(Boost>0f)t*=1f+.16f*Boost;if(Slip>0f)t*=1.14f;t*=1f-.18f*Mathf.Clamp01(Damage);return Blown?t*.5f:t;}}
  float Pull(float u){float top=Top,x=Mathf.Clamp01(Math.Max(0f,u)/Math.Max(1f,top)),a=S.Accel*Scale*(1f-x*x)*(1f-.25f*Mathf.Clamp01(Damage));if(S.Lag>0f)a*=1f-.22f*(1f-Spool);
   if(Boost>0f)a+=S.Kick*S.Push*Boost*(1f-x*x*x);if(Slip>0f)a+=.85f*S.Kick*(1f-x*x*x);if(Launch>0f)a+=1.5f+.55f*S.Accel;if(hook>0f)a+=.25f*S.Accel;if(ShiftCut>0f&&Boost<=0f)a*=.35f;if(Chill>0f&&Boost>0f)a+=.1f*S.Kick*S.Push*Boost*(1f-x*x*x);if(Manual)a*=Revs;return a;}
  // No more than the wheels that pull can put down: the rest spins them. (grip: of the road under it now)
  float Bite(float a,float grip){float most=grip*(S.Drive==RmDrive.All?.95f:S.Drive==RmDrive.Rear?.72f-.1f*S.Loose:.5f)*S.Bite;Spin=a>most?Mathf.Clamp01((a-most)/(.4f*most)):0f;return a>most?most+(a-most)*.35f:a;}

  // the grip of the ground as these tyres and springs feel it
  float Road{get{return Mathf.Clamp(1f-(1f-Surface)*S.Rough,.2f,1.2f);}}
  void Drive(RmInput i,float dt){
   float want=Mathf.Clamp(i.Steer,-1f,1f),rate=Math.Abs(want)<Math.Abs(SteerNow)||want*SteerNow<0f?9f:5.5f;SteerNow=Mathf.MoveTowards(SteerNow,want,rate*S.Steer*(S.Bike?1.35f:1f)*dt);
   Vector3 fw=Forward,rt=Right;float u=Vector3.Dot(new Vector3(V.x,0f,V.z),fw),v=Vector3.Dot(new Vector3(V.x,0f,V.z),rt),speed=Mathf.Sqrt(u*u+v*v);
   Foot=i.Brake<=Foot?Mathf.MoveTowards(Foot,i.Brake,14f*dt):Mathf.MoveTowards(Math.Max(Foot,.4f*i.Brake),i.Brake,6f*dt);Spin=0f; /* (a foot, not a switch: a good third at once, all of it in a tenth of a second) */
   if(!Grounded){Air(i,dt);return;}if(Fell){Down(speed,dt);return;}
   float quick=S.Bike?1.35f:1f;
   // --- on two wheels, a wheelie (the lean button and the stick; both need some speed)
   bool lean=i.Lean&&speed>7f;float roll=lean&&Math.Abs(i.LeanX)>.3f?-Mathf.Sign(i.LeanX)*.62f:0f,pitch=lean&&roll==0f&&i.LeanY<-.3f&&i.Throttle>.2f&&!Drifting?.24f:0f;if(S.Bike){roll=0f;pitch=Rear(i,u,pitch>0f);}
   Roll=Mathf.MoveTowards(Roll,roll,(roll!=0f?2.6f:3.4f)*dt);Pitch=Mathf.MoveTowards(Pitch,pitch,(pitch>0f?.9f:1.6f)*quick*dt);
   float tilt=Mathf.Clamp01(Math.Abs(Roll)/.6f),wheelie=S.Bike?Mathf.Clamp01((Pitch-.36f)/.2f):Mathf.Clamp01(Pitch/.24f);
   // --- burnout start: brake or handbrake and throttle at a standstill winds it up, let go and it launches
   bool wind=i.Throttle>.5f&&(i.Hand||i.Brake>.5f)&&speed<2.5f&&!Reverse;
   if(wind){Burn=Math.Min(1.5f,Burn+dt);V.x=V.z=0f;YawRate=SteerNow*1.6f;Rev(0f,true,dt);return;}
   if(Burn>.25f){if(i.Throttle>.3f)Launch=Burn>1.35f?.35f:.5f+.9f*Mathf.Clamp01(Burn);Burn=0f;}else Burn=0f; // (held too long: mostly smoke)
   float wing=1f+S.Down*Mathf.Clamp(u*u/3600f,0f,2f),road=Road,grip=S.Grip*road*hold*wing*(1f-.3f*tilt)*(Focused?1.3f:1f),sharp=(Focused?1.35f:1f)*(1f-.65f*wheelie);
   // --- reverse
   if(Reverse){if(i.Throttle>.1f&&u>-.8f)Reverse=false;}else if(i.Brake>.3f&&i.Throttle<.1f&&u<.8f&&speed<2f&&(!Hands||S.Bike||(stood+=dt)>.3f))Reverse=true;if(i.Brake<.1f||speed>2f)stood=0f; /* (a person who brakes to a stop stands a moment first) */
   if(Reverse&&Swung(i,speed,dt))return;
   if(Reverse){Drifting=false;float t=i.Brake>.1f?-15f:0f,a=i.Throttle>.1f?S.Brake*hold:i.Brake>.1f?8f:4f;u=Mathf.MoveTowards(u,t,a*dt);v=Mathf.MoveTowards(v,0f,grip*dt);
    float w=SteerNow*u/S.Radius;YawRate=Mathf.Lerp(YawRate,Mathf.Clamp(w,-1.9f,1.9f),RmMath.Smooth(10f,dt));Set(fw,rt,u,v);Rev(Math.Abs(u),false,dt);return;}
   if(Hands&&!S.Bike&&!Drifting&&Steps(i,u,speed,grip,tilt,dt)){Drifting=true;DriftTime=0f;}
   // --- into and out of a slide: the handbrake, or a car already pointing well away from where it is going
   float slip=speed>3f?RmMath.Wrap(Mathf.Atan2(V.x,V.z)-Yaw):0f;DriftAngle=slip; // + : it goes to the right of where it points
   if(!Drifting&&speed>8f&&u>0f&&(i.Hand&&tilt<.1f||Math.Abs(slip)>S.Break*hold)){Drifting=true;DriftTime=0f;}
   bool raw=Hands&&Help==Real&&!S.Bike; /* (nothing holds it: it may go right round) */if(Drifting&&((speed<5.5f||u<=0f)&&!(raw&&speed>2f&&Math.Abs(slip)>1.3f)||(!i.Hand&&Math.Abs(slip)<.1f&&DriftTime>.18f&&!(Hands&&!S.Bike&&(DriftTime<.4f||Math.Abs(SteerNow)>.55f)&&i.Throttle>.4f)))){Drifting=false;if(Hands&&DriftTime>.8f&&i.Throttle>.5f)hook=.5f;} /* (steered over to the other side it goes through the middle and slides on; let straighten, the tyres hook up) */
   if(Drifting){DriftTime+=dt;dt_=dt;float dir=Mathf.Atan2(V.x,V.z),off=RmMath.Wrap(Yaw-dir),ao=Math.Abs(off);
    // the tyres pull the car's way round towards where it points, and keep most of its speed while they do
    float slide=grip*S.Slide*(i.Hand?.55f:1f)*(1f+.5f*i.Throttle)*2f,turn=Mathf.Sign(off)*Math.Min(slide*Mathf.Clamp01(ao/.35f)/Math.Max(6f,speed),ao/dt*.5f);dir+=turn*dt;
    float push=i.Throttle*Pull(u)*.85f,drag=(i.Hand?6.5f:1.2f)*hold+Foot*S.Brake*.7f*hold+13f*S.Scrub*Mathf.Sin(ao)*Mathf.Sin(ao)*(1f-.4f*i.Throttle)*hold; /* (wet: it slides on longer) */
    speed=Mathf.Max(0f,speed+(push*Mathf.Max(raw&&ao>1.5f?0f:.25f,Mathf.Cos(ao))-drag-(raw&&ao>1.4f?.5f*speed:0f))*dt);if(speed>Top)speed=Mathf.MoveTowards(speed,Top,9f*dt);
    // the nose: steering winds the slide up or catches it; on the throttle it holds, off it straightens; never right round
    float hold2=Mathf.Lerp(3f,1.5f,i.Throttle),w=turn+SteerNow*(i.Hand?2.7f:2f)*Mathf.Clamp01(speed/9f)-off*hold2,far=S.Bike?.3f:.95f; // (a motorcycle's rear wheel steps out, no more)
    if(Hands&&!S.Bike)w=turn+Held(i,off,ao,speed);else
    if(ao>far&&Mathf.Sign(w-turn)==Mathf.Sign(off))w=turn-(ao-far)*Mathf.Sign(off)*(S.Bike?9f:4f);
    YawRate=Mathf.Lerp(YawRate,w,RmMath.Smooth(9f,dt));V.x=Mathf.Sin(dir)*speed;V.z=Mathf.Cos(dir)*speed;lastLat=turn*speed;Rev(speed,false,dt);return;}
   // --- driving
   float acc=0f;float side0=Mathf.Clamp01(Math.Abs(YawRate)*u/Math.Max(1f,grip));if(i.Throttle>0f)acc+=Bite(i.Throttle*Pull(u)*(1f+.1f*wheelie),grip);if(Foot>0f)acc-=Foot*S.Brake*road*hold*wing*Mathf.Sqrt(1f-.5f*side0*side0); /* (tyres that hold it in a bend have less left to stop it) */if(i.Throttle<.05f&&i.Brake<.05f)acc-=1.8f+u*.035f;
   if(road<.95f&&u>16f)acc-=(1f-road)*u*.5f; // (soft ground holds a fast car back)
   u=i.Brake>0f&&i.Throttle<.05f||acc<0f?Math.Max(0f,u+acc*dt):u+acc*dt;if(u>Top)u=Mathf.MoveTowards(u,Top,7f*dt);
   float most=u>.5f?Math.Min(u/S.Radius,grip*Mathf.Lerp(1f,S.Trail,Foot)*(1f+.3f*Foot*(1f-Foot))*(S.Drive==RmDrive.Front?1f-.08f*i.Throttle:1f)/u):0f,yaw=SteerNow*Math.Min(2.6f,most)*sharp;
   if(tilt>0f)yaw=yaw*Mathf.Lerp(1f,.75f,tilt)-Mathf.Sign(Roll)*tilt*.12f; // (it leans into a gentle turn of its own)
   if(Blown)yaw+=blow*.09f*Mathf.Clamp01(u/12f); /* (the bare rim drags that way) */
   YawRate=Mathf.Lerp(YawRate,yaw,RmMath.Smooth(11f*S.Steer*quick,dt));
   float side=Mathf.MoveTowards(v,0f,grip*1.35f*dt);lastLat=(side-v)/dt;u-=Math.Abs(lastLat)*.055f*dt;Set(fw,rt,Math.Max(u,0f),side);Rev(u,false,dt);}
  // A motorcycle's nose: up on the throttle, down on the brakes, more of both when upright; the lean button holds it up.
  float Rear(RmInput i,float u,bool asked){if(asked)return .5f;float up=1f-Math.Abs(Bank)/.5f;if(up<=0f||Drifting||Reverse||u<1f)return 0f;if(i.Brake>.7f)return u>6f?-.15f*up*Mathf.Clamp01(u/18f)*hold:0f;
   return i.Throttle>.8f?up*.18f*Mathf.Clamp((Pull(u)/S.Accel-.55f)/.45f,0f,1.8f):0f;}
  // Lying on its side it slides to a stop, turning as it goes.
  void Down(float speed,float dt){Drifting=false;float to=Mathf.MoveTowards(speed,0f,8f*hold*dt),k=speed>.01f?to/speed:0f;V.x*=k;V.z*=k;YawRate=Mathf.MoveTowards(YawRate,0f,(to<1f?9f:1.1f)*dt);Pitch=Mathf.MoveTowards(Pitch,0f,2f*dt);Roll=0f;SteerNow=0f;lastLat=0f;DriftAngle=0f;Rev(0f,false,dt);}
  void Set(Vector3 fw,Vector3 rt,float u,float v){V.x=fw.x*u+rt.x*v;V.z=fw.z*u+rt.z*v;}

  // In the air the car can be turned a little; with the lean button pitched and rolled.
  void Air(RmInput i,float dt){Drifting=false;YawRate=Mathf.Lerp(YawRate,SteerNow*(i.Lean?.3f:.8f),RmMath.Smooth(2.5f,dt));
   if(i.Lean){AirPitch+=-i.LeanY*2.2f*dt;AirRoll+=-i.LeanX*2.6f*dt;}else{AirPitch=Mathf.MoveTowards(AirPitch,0f,.5f*dt);AirRoll=Mathf.MoveTowards(AirRoll,0f,.5f*dt);}
   Rev(Speed,false,dt);} // (no push up there: the wheels are off the road)
  // What makes the back step out without the handbrake, with a person at the wheel: the brakes on into the bend, power on full lock (not a car that pulls at the front), a flick from the other side.
  bool Steps(RmInput i,float u,float speed,float grip,float tilt,float dt){if(Help==Easy)return false;float s=Math.Abs(SteerNow);if(s>.6f){float sd=Mathf.Sign(SteerNow);if(sd!=flickSide){flick=flickSide!=0f?.45f:0f;flickSide=sd;}}if(flick>0f)flick-=dt;
   if(speed<8f||u<=0f||tilt>.1f||s<.8f){wantOver=0f;return false;}bool brake=speed>14f&&Foot>.5f,power=S.Drive!=RmDrive.Front&&speed<26f&&i.Throttle>.85f&&Pull(u)>grip*(.78f-.36f*S.Loose),over=flick>0f&&speed>15f&&i.Throttle>.4f&&s>.85f;
   wantOver=brake||power||over?wantOver+dt:0f;if(wantOver<(over?.05f:brake?.16f:.28f))return false;wantOver=flick=0f;return true;}
  // A person holds a slide so: the throttle keeps it at a good half of what this car stands at, steering in opens it, steering out closes it, both let go it comes straight. Never right round.
  float Held(RmInput i,float off,float ao,float speed){if(Help==Real)return Free(i,off,ao,speed);float sg=ao>.12f||SteerNow==0f?Mathf.Sign(off):Mathf.Sign(SteerNow),into=SteerNow*sg,want=S.Angle*(into>=0f?Mathf.Lerp(.55f,1f,into):Mathf.Lerp(.55f,-.7f,-into))*Mathf.Lerp(.3f,1f,i.Hand?1f:i.Throttle)*(i.Hand?1.35f:1f)*(1f-.4f*Foot);
   if(DriftTime<.3f&&into>.3f&&(i.Hand||i.Throttle>.3f))want=Math.Max(want,S.Angle*.9f);if(!i.Hand)want*=Help==Easy?.12f:Letting(dt_);return Mathf.Clamp((want-(off*sg))*5.5f,-2.8f,2.6f)*S.Steer*Mathf.Clamp01(speed/9f)*sg;}

  static readonly float[] Gears={0f,.17f,.31f,.47f,.65f,.83f,1.3f};
  void Rev(float speed,bool spin,float dt){float x=speed/S.Top,want;if(spin||Launch>0f&&speed<8f){want=.75f+.25f*Mathf.Clamp01(Burn);Gear=1;}
   else{int g=Mathf.Clamp(Gear,1,6);if(Manual&&Hands&&!Reverse)g=Own(g,x);else if(g<6&&x>Gears[g]){g++;ShiftCut=.13f*S.Shift;}else if(g>1&&x<Gears[g-1]*.86f)g--;Gear=g;float lo=Gears[g-1]*.55f,hi=g==6?1.05f:Gears[g];want=Mathf.Clamp(.22f+.78f*(x-lo)/Math.Max(.05f,hi-lo),.18f,1f);if(Drifting)want=Mathf.Max(want,.72f);}
   Rpm=Mathf.Lerp(Rpm,want,RmMath.Smooth(ShiftCut>0f?16f:9f,dt));Wheel+=speed*(spin?0f:1f)*dt*(Reverse?-1f:1f)+(spin?14f*dt:0f);}

  // ---- the ground under it ----
  public const float Heavy=2.1f,Press=3.2f,Leave=3.6f,Shed=160f; // v22, weight: how fast it falls (times gravity), how hard it is kept on a brow, how much faster than that (m/s) the road must drop away before it is let go
  // How steeply the car stands along d (up in front: +).
  float Lie(Vector3 d){return -(Up.x*d.x+Up.z*d.z)/Math.Max(.2f,Up.y);}
  void Land(RmInput i,IRmWorld w,float dt){
   Vector3 fw=Forward,rt=Right;float lie=Lie(fw),level=1f/Mathf.Sqrt(1f+lie*lie),hw=S.Size.x*.4f,hl=S.Size.z*.36f*level,e=S.Size.z*.5f*level;/* (from above a car on a slope is shorter) */int look=Bends;Bends=0;float fl,fr,rl,rr,g,gs=0f;int n=0;float sum=0f,reach=Grounded?look!=0?.75f+Speed*.6f*dt:.75f:Math.Max(.75f,.75f+(Speed*.9f-V.y)*dt+.3f*hl*Mathf.Clamp01(Speed/30f-.5f)); /* (coming down fast on a road that climbs, one step would take it through) */ Vector3 df=fw*hl,db=-df;df.y=lie*hl;db.y=-df.y; /* (looked for from where the wheels are: at the car's own height a long one's front wheels missed a steep road) */
   bool a=w.Ground(this,P+df-rt*hw,reach,out fl,out g);if(a){gs+=g;sum+=fl;n++;}bool b=w.Ground(this,P+df+rt*hw,reach,out fr,out g);if(b){gs+=g;sum+=fr;n++;}
   bool c=w.Ground(this,P+db-rt*hw,reach,out rl,out g);if(c){gs+=g;sum+=rl;n++;}bool d=w.Ground(this,P+db+rt*hw,reach,out rr,out g);if(d){gs+=g;sum+=rr;n++;}
   if(n==0){V.y-=RmMath.G*Heavy*dt;Off(dt);Weigh(dt);return;}
   float dy=df.y,mean=(sum-dy*((a?1:0)+(b?1:0)-(c?1:0)-(d?1:0)))/n;if(!a)fl=mean+dy;if(!b)fr=mean+dy;if(!c)rl=mean-dy;if(!d)rr=mean-dy;Surface=gs/n;if(Grounded)Kerb(fl,fr,lie,look|Bends,dt);
   // a wheel over an edge doesn't pull the car down with it (measured from how the car stands: on a steep street the back wheels are far below the front ones, and that is no edge)
   float low=Math.Max(Math.Max(fl,fr)-dy,Math.Max(rl,rr)+dy)-1.1f;fl=Math.Max(fl,low+dy);fr=Math.Max(fr,low+dy);rl=Math.Max(rl,low-dy);rr=Math.Max(rr,low-dy);
   float gy=(fl+fr+rl+rr)*.25f,sf=(fl+fr-rl-rr)/(4f*hl),sr=(fr+rr-fl-rl)/(4f*hw),u=Vector3.Dot(V,fw),v=Vector3.Dot(V,rt),climb=sf*u+sr*v;
   Vector3 up=new Vector3(0f,1f,0f)-fw*sf-rt*(S.Bike?0f:sr);up.Normalize(); /* (a motorcycle stands upright across a slope) */
   look|=Bends;float fall=V.y-RmMath.G*(Heavy+.35f*Mathf.Clamp(P.y-gy-1f,0f,4f))*dt; // (v22: heavier than life, and more so the higher it is: a car hops, it does not fly)
   light=Grounded?Math.Max(0f,light+V.y-climb-RmMath.G*Press*dt):0f; /* (how much faster the road drops away under it than it can fall: over the brow of a hill too, not only over an edge) */
   bool first=false;if(!Grounded&&V.y<=climb&&Math.Abs(sf-lie)>.05f&&P.y-gy<1.5f){float s=sf>lie?e:-e,y;Vector3 at=P+fw*s;at.y+=lie*s;first=w.Ground(this,at,reach,out y,out g)&&y>=at.y;look|=1;}
   bool stay=Grounded?P.y-gy<.3f+held&&light<Leave:V.y<=climb&&(first||P.y<=gy||Math.Max(fl,fr)>=P.y+lie*hl||Math.Max(rl,rr)>=P.y-lie*hl); /* (whichever end is down first: into a steep slope its nose, onto one that drops its tail) */
   if(!stay){V.y=Grounded?Math.Max(fall,Math.Min(climb+light,14f)):fall;light=held=0f;Off(dt);Weigh(dt);if(look!=0)Over(w,fw,e);return;}
   bool down=!Grounded;if(down){
    float drop=climb-V.y;Grounded=true;P.y=Math.Min(P.y,gy+.25f+Math.Abs(sf-lie)*(first?e:hl));if(drop>5f)Hits.Add(new RmHit{At=P,N=up,Speed=drop,Kind=3});HeaveBody=-Mathf.Clamp(drop*.02f,0f,.22f);
    float bad=Math.Max(Math.Abs(RmMath.Wrap(AirPitch)),Math.Abs(RmMath.Wrap(AirRoll)));if(S.Bike&&(bad>.6f||drop>28f||Speed>12f&&Math.Abs(RmMath.Wrap(Mathf.Atan2(V.x,V.z)-Yaw))>.9f))Tip(V);if(bad>.8f){V.x*=.55f;V.z*=.55f;Damage=Math.Min(1f,Damage+.08f*S.Frail);Clean=0f;} // (landed on its nose or its side)
    AirPitch=AirRoll=0f;AirTime=0f;if(drop>5f&&S.Landing>1f){float keep=1f-Mathf.Min(.12f,.012f*(drop-5f)*(S.Landing-1f));V.x*=keep;V.z*=keep;}
    // it goes on the way it was going; straight when it landed nearly so
    if(Math.Abs(RmMath.Wrap(Mathf.Atan2(V.x,V.z)-Yaw))>S.Break&&Speed>8f&&U>0f){Drifting=true;DriftTime=0f;}}
   V.y=Mathf.Clamp(climb,-30f,30f);P.y=P.y<gy-.35f?gy-.35f:Mathf.Lerp(P.y,gy,RmMath.Smooth(28f,dt));Up=Vector3.Lerp(Up,up,RmMath.Smooth(16f,dt));Up.Normalize();{float side=Lie(rt)*hw,k=Math.Abs(sf-sloped);sloped=sf;if(k>.04f*Math.Max(.02f,Math.Abs(u)*dt)||Math.Abs(sf-lie)>.05f)look|=1;Lift(w,look,down?1f:Math.Abs(u)*dt,dt,fw,rt,hl,e,Math.Max(fl+side,fr-side),Math.Max(rl+side,rr-side));held=look!=0?Math.Max(0f,P.y-gy):Math.Min(held,Math.Max(0f,P.y-gy));}
   if(down)Ease=Mathf.Clamp(Mathf.Atan(lie)-Mathf.Atan(Lie(fw)),-.2f,.2f);
   // hills
   if(!(i.Brake>.1f&&Speed<1f)&&(Speed>1.5f||Math.Abs(sf)>.25f)){float pull=RmMath.G*dt*.75f;float s=Mathf.Clamp(sf,-.4f,.4f)*pull;V.x-=fw.x*s;V.z-=fw.z*s;}} /* (no street is too steep for it) */
  // The springs may be late, the road never comes through the floor: an end that is under it is put on it at once.
  // look: the road bends here. 1, upwards: its nose and tail are held out of it too, all but a hand's breadth (bodies clear the ground by about 15 cm);
  // 2, downwards: its floor. gone: how far it went in this step: no end comes up faster than the road could have.
  void Lift(IRmWorld w,int look,float gone,float dt,Vector3 fw,Vector3 rt,float hl,float e,float front,float back){float s=Lie(fw),a=P.y+s*hl,b=P.y-s*hl;
   if(look==0){a=Math.Max(a,front-.02f);b=Math.Max(b,back-.02f);}
   else{float reach=gone>.9f?2.2f:.75f,q=.5f*e/hl,A=a+.02f+gone,B=b+.02f+gone,keep=1f-RmMath.Smooth(28f,dt),y,g,n;Vector3 at;a=a>front?front+(a-front)*keep:Math.Max(a,front-.02f);b=b>back?back+(b-back)*keep:Math.Max(b,back-.02f);
    if((look&1)!=0){at=P+fw*e;at.y=n=(a+b)*.5f+(a-b)*q;if(w.Ground(this,at,reach,out y,out g)&&y-.06f>n)a+=(y-.06f-n)/(.5f+q);
     at=P-fw*e;at.y=n=(a+b)*.5f-(a-b)*q;if(w.Ground(this,at,reach,out y,out g)&&y-.06f>n)b+=(y-.06f-n)/(.5f+q);}
    if((look&2)!=0){at=P;at.y=n=(a+b)*.5f;if(w.Ground(this,at,reach,out y,out g)&&y-.12f>n){a+=y-.12f-n;b+=y-.12f-n;}}
    a=Math.Min(a,Math.Max(front,A));b=Math.Min(b,Math.Max(back,B));}
   float now=(a+b)*.5f,to=(a-b)/(2f*hl);if(Math.Abs(now-P.y)<=1e-4f&&Math.Abs(to-s)<1e-4f)return;float side=Lie(rt);P.y=now;Up=Vector3.up-fw*to-rt*side;Up.Normalize();}
  // Leaving a brow or coming down on one: in the air too neither end goes through the road.
  void Over(IRmWorld w,Vector3 fw,float e){float lie=Lie(fw),up=0f,y,g;for(int k=-1;k<2;k+=2){Vector3 at=P+fw*(e*k);at.y+=lie*e*k;if(w.Ground(this,at,.75f,out y,out g))up=Math.Max(up,y-.06f-at.y);}P.y+=up;}
  // Weight: it leaves a brow with the whole of its climb (its tail is still on the road), and once its tail is clear loses all but a part of it at once: a hop, by its sort, however fast it was. (v21 kept it whole: its cap of 14 m/s never held)
  void Weigh(float dt){if(tailOn>0f){tailOn-=Speed*dt;return;}if(V.y>hopTo)V.y=Mathf.MoveTowards(V.y,hopTo,Shed*dt);else hopTo=float.MaxValue;}
  void Off(float dt){if(Grounded){Grounded=false;tailOn=S.Size.z*.55f;hopTo=V.y>0f?Math.Min(V.y*S.Hop,S.HopMost):float.MaxValue;AirTime=0f;AirPitch+=Pitch;AirRoll+=Roll;Pitch=Roll=0f;}AirTime+=dt;Up=Vector3.Lerp(Up,Vector3.up,RmMath.Smooth(1.2f,dt));Up.Normalize();}

  // Into the bend as far as the turn takes: what it is thrown outwards by against its weight. Fallen it lies on its side.
  void Tilt(float dt){float to=Fell?layTo*1.15f:!Grounded?Bank*.6f:Mathf.Clamp(Mathf.Atan((Drifting?lastLat:U*YawRate)/RmMath.G),-.88f,.88f);Bank+=Mathf.Clamp((to-Bank)*9f,-5.5f,5.5f)*dt;}
  void Body(RmInput i,float dt){if(S.Bike)Tilt(dt);float u=U,lat=Grounded?Mathf.Clamp(lastLat/18f,-1f,1f):0f,lon=Grounded?(i.Throttle*Mathf.Clamp01(1f-u/S.Top)-i.Brake*Mathf.Clamp01(u/6f)+(Boost>0f?.5f:0f)):0f;
   LeanBody=Mathf.Lerp(LeanBody,S.Bike?0f:lat*.085f*S.Sway-blow*.03f,RmMath.Smooth(8f,dt));DipBody=Mathf.Lerp(DipBody,lon*.05f*S.Sway,RmMath.Smooth(7f,dt));HeaveBody=Mathf.Lerp(HeaveBody,0f,RmMath.Smooth(6f,dt));}

  // ---- hitting things ----
  void Collide(IRmWorld w){float reach=S.Size.y;
   for(int pass=0;pass<4;pass++){hits.Clear();RmBox box=Box;w.Touch(this,box,P.y+.45f,P.y+Math.Max(1.1f,reach*.9f),hits);if(hits.Count==0)return;
    // the faces of walls before their ends (or a car sliding along a wall would catch on each panel), the deepest first
    int best=-1;for(int k=0;k<hits.Count;k++)if(best<0||(hits[k].Face&&!hits[best].Face)||(hits[k].Face==hits[best].Face&&hits[k].Depth>hits[best].Depth))best=k;
    // what breaks breaks at once, whatever else is there
    bool broke=false;for(int k=0;k<hits.Count;k++)if(hits[k].Break>0f&&Breaks(w,hits[k]))broke=true;if(broke&&hits[best].Break>0f)continue;
    Solve(w,hits[best]);}}
  Vector2 VelAt(Vector2 r){return new Vector2(V.x+YawRate*r.y,V.z-YawRate*r.x);}
  bool Breaks(IRmWorld w,RmContact c){Vector2 r=c.At-RmMath.Flat(P);float vn=-Vector2.Dot(VelAt(r)-c.Vel,c.N);if(vn<c.Break&&!Ramming)return false;
   float share=c.Mass/(c.Mass+S.Mass*(Ramming?8f:1.6f));V.x+=c.N.x*vn*share;V.z+=c.N.y*vn*share;w.Struck(this,c,vn,-c.N*(vn*c.Mass));
   Hits.Add(new RmHit{At=new Vector3(c.At.x,P.y+.6f,c.At.y),N=new Vector3(c.N.x,0f,c.N.y),Speed=vn,Kind=2});return true;}
  void Solve(IRmWorld w,RmContact c){
   Vector2 r=c.At-RmMath.Flat(P);float m=S.Mass*(Ramming?8f:1f),inv=1f/m,inert=m*(S.Size.x*S.Size.x+S.Size.z*S.Size.z)/12f*2.2f,rn=r.y*c.N.x-r.x*c.N.y,io=c.Mass>0f?1f/c.Mass:0f;
   float give=inv/(inv+io);P.x+=c.N.x*(c.Depth*give+.002f);P.z+=c.N.y*(c.Depth*give+.002f);
   Vector2 rel=VelAt(r)-c.Vel;float vn=Vector2.Dot(rel,c.N);if(vn>=0f)return;if(S.Bike&&vn<(c.Mass>0f?-8f:-10f)*Steady&&(c.Mass<=0f||c.Mass>S.Mass*.4f))Tip(V); /* (a wall, a car) */
   float k=inv+io+rn*rn/inert,bounce=vn<-3f?.22f:0f,j=-(1f+bounce)*vn/k;
   // rubbing along a wall costs a little speed, no more
   Vector2 t=rel-c.N*vn;float tm=t.magnitude;Vector2 f=c.N*j;if(tm>.1f){Vector2 td=t/tm;f-=td*Math.Min(j*.1f,tm*.25f*m);}
   V.x+=f.x*inv;V.z+=f.y*inv;YawRate=Mathf.Clamp(YawRate+(r.y*f.x-r.x*f.y)/inert,-3.2f,3.2f);
   float speed=-vn;if(speed>1.2f)Hits.Add(new RmHit{At=new Vector3(c.At.x,P.y+.55f,c.At.y),N=new Vector3(c.N.x,0f,c.N.y),Speed=speed,Kind=(byte)(c.Mass>0f?1:0)});
   if(speed>10f)Bend(r,speed);
   if(speed>5f){if(!Ramming){Damage=Math.Min(1f,Damage+(speed-5f)*.0035f*S.Frail);if(speed>8f){Clean=0f;if(S.Power==RmPower.Focus&&PowerLeft<=0f)Fill(-.3f);}}
    if(speed>9f)Boost=Slip=0f;}
   if(c.Mass>0f)w.Struck(this,c,speed,-f);}
 }

 // Something thrown: a car that was hit, a lamp post, a bin. A box that flies, tumbles, bounces and comes to rest.
 // v34 (user: "some cars start flying in the air"): how high and how fast a car that was hit may go, and two of them meeting.
 public static class RmWhirl {
  public const float Up=6f; // m/s: the fastest anything thrown goes up (about 1.8 m high)
  public static float Lift(float closing,bool ram){return Mathf.Clamp(closing*.085f,.25f,2.4f)*(ram?1.6f:1f);} // m/s up: a car hit at 100 km/h leaves the ground by about 30 cm
  public static float Spin(Vector3 half){return Math.Min(14f,22f/Math.Max(1.5f,Math.Max(half.x,Math.Max(half.y,half.z))));} // rad/s: what is long can't whirl like a dustbin (its end hit the street at 80 m/s and threw it up)
  // Does it drive on? lay: seconds it has lain still.
  public static bool Drives(float lay,Quaternion q,bool dented){return lay>(dented?9f:3.5f)&&(q*Vector3.up).y>.85f;}
  // A body runs into something of mass m that moves at v (n: away from it). False: only a nudge, or it is as good as a wall; b is turned back. True: j is what the other gets.
  public static bool Meet(RmBody b,Vector2 n,float depth,Vector3 at,Vector3 v,float m,bool wall,out Vector3 j,out float closing){j=Vector3.zero;float vn=(b.V.x-v.x)*n.x+(b.V.z-v.z)*n.y;closing=-vn;float d=Math.Min(depth,.5f)*.5f;b.P.x+=n.x*d;b.P.z+=n.y*d;if(!(vn<0f))return false;bool still=wall||closing<3.2f||!(m>1f);float k=-1.15f*vn/(1f/b.Mass+(still?0f:1f/m));Vector3 f=new Vector3(n.x*k,0f,n.y*k);b.Push(at,f);if(still)return false;j=-f+Vector3.up*Math.Min(k*.04f,m*Lift(closing,false)*.5f);return true;}
 }
 public sealed class RmBody {
  public Vector3 P,V,W,Half;public Quaternion Q=new Quaternion(0,0,0,1);public float Mass=1f,Age,Still;public bool Rest;public object What; // P: its middle
  public delegate bool Floor(Vector3 at,out float y);
  Vector3 Inertia(Vector3 t){ // (turning force to turning, in the body's own axes)
   Quaternion inv=new Quaternion(-Q.x,-Q.y,-Q.z,Q.w);Vector3 l=inv*t;float x=Half.x*Half.x,y=Half.y*Half.y,z=Half.z*Half.z,k=3f/Mass;l.x*=k/(y+z);l.y*=k/(x+z);l.z*=k/(x+y);return Q*l;}
  public void Push(Vector3 at,Vector3 impulse){V+=impulse/Mass;W+=Inertia(Vector3.Cross(at-P,impulse));Rest=false;Still=0f;float w=W.magnitude,most=RmWhirl.Spin(Half);if(w>most)W*=most/w;}
  public void Step(float dt,Floor floor){if(!(dt>1e-5f))return;Age+=dt;if(Rest)return;V.y-=RmMath.G*dt;P+=V*dt;Q=RmMath.Turn(Q,W,dt);V*=1f-.05f*dt;W*=1f-.35f*dt;
   int down=0;float deep=0f;
   for(int k=0;k<8;k++){Vector3 r=Q*new Vector3((k&1)==0?Half.x:-Half.x,(k&2)==0?Half.y:-Half.y,(k&4)==0?Half.z:-Half.z),at=P+r;float y;if(!floor(new Vector3(at.x,Math.Max(at.y,P.y),at.z),out y)||at.y>=y)continue;
    down++;deep=Math.Max(deep,y-at.y);Vector3 v=V+Vector3.Cross(W,r);if(v.y>=0f)continue;
    Vector3 rn=Inertia(Vector3.Cross(r,Vector3.up));float kn=1f/Mass+Vector3.Dot(Vector3.Cross(rn,r),Vector3.up),j=-(v.y<-1.5f?1.25f:1f)*v.y/kn;Vector3 f=Vector3.up*j,slide=new Vector3(v.x,0f,v.z);float s=slide.magnitude;
    if(s>.01f)f-=slide/s*Math.Min(j*.6f,s*Mass*.25f);V+=f/Mass;W+=Inertia(Vector3.Cross(r,f));}
   if(deep>0f)P.y+=Math.Min(deep*.6f,.15f);if(V.y>RmWhirl.Up)V.y=RmWhirl.Up;float w=W.magnitude,most=RmWhirl.Spin(Half);if(w>most)W*=most/w;
   if(down>=2&&V.sqrMagnitude<.16f&&W.sqrMagnitude<.16f){Still+=dt;if(Still>.4f){Rest=true;V=W=Vector3.zero;}}else Still=down>=2&&V.sqrMagnitude<.16f?Math.Max(0f,Still-dt):0f;} /* (a post that lies there trembles on its edges now and then) */
 }
}
