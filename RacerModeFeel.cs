using System;
using UnityEngine;
namespace CitiesStreetRacing {
 // v22, how a car feels to the person who drives it: warm tyres and hot brakes, own gears, a purge, turning on the spot, a kerb
 // under a low car, a bent steering, and how much the car helps. All of it only where a person drives (Hands): the other drivers'
 // cars never come in here. Plain maths like the rest of RmCar (RacerModeCar.cs), so VerifyV22Drive.cs drives it offline.
 public sealed partial class RmCar {
  public const int Easy=0,Normal=1,Real=2;
  public int Help=Normal;public bool Manual;                  // Help: how much the car helps; Manual: the driver changes gear
  public float Warm=1f;                                       // tyres: 0 cold, 1 warm, 2 cooked
  public float Hot,Bent,Chill;                                // brakes 0-1; steering, + pulls to the right; Chill 1: purged, the next burn pushes harder
  public float Scraped;public bool Nice;                      // for the mode's sparks and pops: just scraped over a kerb (seconds left), just changed gear at the right moment
  float grace,dt_,letGo,turnLeft,turnV,fullFor,scrapeRest,kl=float.NaN,kr,hl_,hr_,both;int ask;bool chilled;

  // ---- what is left of grip and brakes ----
  public float TyreHold{get{return Warm<1f?1f-.05f*(1f-Mathf.Max(0f,Warm)):1f-.07f*Mathf.Clamp01((Warm-1.55f)/.35f);}}
  public float Cooked{get{return Mathf.Clamp01((Warm-1.4f)/.5f);}} // (its smoke)
  float Weighty{get{return Mathf.Clamp(S.Mass/1500f,.6f,1.7f);}}
  public float Fade{get{return 1f-(.13f+.04f*Weighty)*Mathf.Clamp01((Hot-.45f)/.5f);}} // up to a fifth further, a heavy car a little more

  // Before anything else in a step: what the car makes of the driver's hands.
  void Feel(ref RmInput i,float dt){if(!Hands)return;if(!RmMath.Ok(Warm+Hot+Bent+Chill)){Warm=1f;Hot=Bent=Chill=0f;}float v=Speed;bool up=!Grounded||Fell;
   if(Scraped>0f)Scraped-=dt;if(scrapeRest>0f)scrapeRest-=dt;if(up){turnLeft=0f;fullFor=0f;kl=float.NaN;}
   if(Chill>0f){if(Boost>0f)chilled=true;else if(chilled){chilled=false;Chill=0f;}} /* (one burn, as long as it is held) */
   if(Help==Easy){Warm=1f;Hot=0f;Bent=0f;}else if(!up){
    if(Warm<1f)Warm=v<2f&&Burn<=0f?Math.Max(0f,Warm-dt/120f):Math.Min(1f,Warm+(v/500f+(Burn>0f?.9f:0f)+(Drifting?.12f:0f))*dt);
    else if(Drifting&&v>9f)Warm=Math.Min(2f,Warm+.092f*dt);else if(Warm>1f)Warm=Math.Max(1f,Warm-.13f*dt);
    if(i.Brake>.1f&&!Reverse&&v>3f)Hot=Math.Min(1f,Hot+i.Brake*v*.0043f*Weighty*dt);else Hot=Math.Max(0f,Hot-(.02f+.0007f*v)*dt);}
   hold*=TyreHold;i.Brake*=Fade;
   if(grace>0f){grace-=dt;i.Hand=false;if(i.Throttle<.1f)i.Brake=0f;} /* (just swung round: the keys that did it are still down) */
   if(Bent!=0f&&v>3f&&!S.Bike)i.Steer=Mathf.Clamp(i.Steer+.05f*Bent,-1f,1f);
   // Easy: a bend taken on full lock too fast for its tyres is slowed for, gently
   if(Help==Easy&&!up&&!Drifting&&!Reverse&&!S.Bike&&v>16f&&!i.Hand&&!i.Nitro&&Math.Abs(SteerNow)>.85f){fullFor+=dt;if(fullFor>.35f){float k=Mathf.Clamp01((v-16f)/12f);i.Throttle=Math.Min(i.Throttle,1f-k);if(i.Throttle<.05f)i.Throttle=0f;i.Brake=Math.Max(i.Brake,.45f*k);}}else fullFor=0f;}
  void Calm(){grace=turnLeft=fullFor=Scraped=Chill=0f;chilled=Nice=false;ask=0;kl=float.NaN;} // (stood still or put somewhere else)
  void Fresh(){Bent=Hot=0f;} // repaired

  // ---- own gears ----
  // Asked for once per press (the mode), done in the next step.
  public void Change(int by){if(Manual&&Hands&&by!=0)ask=by>0?1:-1;}
  float Turning(int g){return Speed/Math.Max(1f,S.Top)/(g>=6?1.05f:Gears[g]);} // 0-1: how far up the revs in gear g
  public bool ShiftNow{get{return Manual&&Hands&&!Reverse&&Gear<6&&Turning(Gear)>=.9f;}}
  int Own(int g,float x){if(ask!=0){int to=g+ask;ask=0;if(to>g&&to<=6){bool good=Turning(g)>=.9f;ShiftCut=good?0f:.25f*S.Shift;Nice=good;g=to;}else if(to>=1&&to<g&&x<Gears[to]*1.02f)g=to;} /* (never down past the red) */
   while(g>1&&x<Gears[g-1]*.34f)g--; /* (never left standing in a high gear) */return g;}
  // What the engine gives at these revs: nothing more at the limiter, little far below them. (The gearbox's own shifts have none of this.)
  float Revs{get{if(!Manual||!Hands||Reverse)return 1f;int g=Mathf.Clamp(Gear,1,6);float x=Speed/Math.Max(1f,S.Top);if(g<6&&x>Gears[g]*.985f)return Mathf.Clamp01((Gears[g]*1.005f-x)/(Gears[g]*.02f));float lo=Gears[g-1]*.86f;return g>1&&x<lo?Mathf.Lerp(.4f,1f,x/lo):1f;}}

  // ---- the purge: a breath of nitro let out while it stands. True: it was let out.
  public bool Purge(){if(!Hands||S.Shots<=0||Tank<.6f||Speed>2.5f||Fell)return false;Tank=Math.Max(0f,Tank-.2f);Chill=1f;chilled=false;return true;}

  // ---- turning on the spot: backing up fast, full lock and the handbrake swing it round, and it drives on forward ----
  bool Swung(RmInput i,float speed,float dt){if(turnLeft==0f){if(!Hands||S.Bike||!Reverse||!i.Hand||U>-8f||Math.Abs(SteerNow)<.75f)return false;float way=-Mathf.Sign(SteerNow),off=RmMath.Wrap(Mathf.Atan2(V.x,V.z)-Yaw);if(off*way<0f)off+=way*2f*Mathf.PI;turnLeft=off;turnV=speed;}
   if(speed<turnV*.55f){turnLeft=0f;Drifting=false;return false;} /* (it ran into something) */
   float left=Math.Abs(turnLeft),k=turnV*(.8f+.2f*Mathf.Clamp01(left/Mathf.PI))/Math.Max(.1f,speed);if(k<1f){V.x*=k;V.z*=k;}
   YawRate=Mathf.Lerp(YawRate,Mathf.Sign(turnLeft)*Mathf.Min(4.6f,1.2f+left*4.5f),RmMath.Smooth(14f,dt));float was=turnLeft;turnLeft-=YawRate*dt;Drifting=true;DriftTime=0f;DriftAngle=RmMath.Wrap(Mathf.Atan2(V.x,V.z)-Yaw);lastLat=0f;Rev(speed,false,dt);
   if(turnLeft*was<=0f||Math.Abs(turnLeft)<.06f){turnLeft=0f;Reverse=Drifting=false;grace=.45f;YawRate*=.2f;Gear=2;}return true;}
  public bool Swinging{get{return turnLeft!=0f;}}

  // Nobody steers any more: the slide closes by itself in a second and a half. (On the throttle it would stand for ever.)
  float Letting(float dt){letGo=DriftTime<=dt||Math.Abs(SteerNow)>.12f?0f:letGo+dt;return 1f-Mathf.Clamp01((letGo-.4f)/1.1f);}

  // ---- Real: nothing holds the nose. The throttle pushes it round, only steering against it (or lifting) catches it. ----
  float Free(RmInput i,float off,float ao,float speed){float k=Mathf.Clamp01(speed/9f),sg=Mathf.Sign(off),w=SteerNow*(i.Hand?2.9f:2.3f)-off*Mathf.Lerp(2.4f,.85f,i.Throttle)+(S.Drive==RmDrive.Front?0f:sg*i.Throttle*(.3f+.45f*S.Loose));if(ao>1.2f&&ao<2.6f)w+=sg*(ao-1.2f)*3.5f;
   return Mathf.Clamp(w,-3.3f,3.3f)*Mathf.Lerp(1f,S.Steer,.5f)*k;}

  // ---- a kerb under the front wheels (Land gives their heights): a low car scrapes over it ----
  public float Belly{get{float b=S.Type==CarType.Exotic?.24f:S.Type==CarType.Tuner?.29f:S.Type==CarType.Compact?.33f:S.Type==CarType.Rally?.4f:S.Type==CarType.Truck?.5f:S.Type==CarType.Van?.38f:.315f;return b-.2f*(S.Landing-1f)-S.Low;}} // what is under its floor (m); sports springs set it lower
  void Kerb(float fl,float fr,float slope,int look,float dt){if(!Hands||S.Bike)return;if(float.IsNaN(kl)||Speed<18f){kl=fl;kr=fr;hl_=hr_=both=0f;return;}float go=slope*Speed*dt,a=fl-kl-go,b=fr-kr-go,m=(a+b)*.5f;kl=fl;kr=fr;float f=Mathf.Exp(-10f*dt);hl_=hl_*f+a;hr_=hr_*f+b;both=both*Mathf.Exp(-35f*dt)+(m>.08f?m:0f);
   if(!(Math.Abs(hl_-hr_)>.15f&&Math.Max(hl_,hr_)>.14f||both>.17f&&look==0)||scrapeRest>0f||Speed<22.2f)return;scrapeRest=.8f;hl_=hr_=both=0f;if(Belly>=.3f)return;V.x*=.98f;V.z*=.98f;Scraped=.3f;}

  // ---- a hard knock on a front corner bends the steering to that side (r: from its middle to where it was hit) ----
  void Bend(Vector2 r,float speed){if(!Hands||S.Bike||Help==Easy||speed<11f||Ramming)return;float s=Mathf.Sin(Yaw),c=Mathf.Cos(Yaw),fwd=r.x*s+r.y*c,side=r.x*c-r.y*s;if(fwd<S.Size.z*.28f||Math.Abs(side)<S.Size.x*.2f)return;Bent=Mathf.Clamp(Bent+Mathf.Sign(side)*(speed-8f)*.05f,-1f,1f);}
 }
}
