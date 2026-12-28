using System;
using System.Collections.Generic;
using System.IO;
using ColossalFramework.UI;
using UnityEngine;
namespace CitiesStreetRacing {
 // Racer mode: the camera.
 public sealed partial class RacerMode {
  // ================================================================== camera, sound, drawing
  Vector3 camPos;float camYaw,camDist=5f,camFov=60f,camUp,upWas,soft;bool haveCam;
  static readonly string[] Views={"chase","far chase","bonnet","bumper","driver's seat"};
  void Camera_(float dt){inside=false;Camera cam=Camera.main;if(cam==null||me==null)return;if(Replaying){ReplayCamera(cam);return;} /* (RacerModeShow.cs) */Feel_(dt>0f?Mathf.Clamp(dt,0f,.1f):0f);if(WatchCamera(cam,dt)||IntroCamera(cam)||CrashCamera(cam))return; /* (RacerModeFinish.cs, RacerModeMoments.cs) */float feel=FeelK;RmCar c=me.C;float ut=Mathf.Clamp(Time.unscaledDeltaTime,0f,.1f);if(dt<=0f)ut=0f;cam.nearClipPlane=.25f;cam.rect=CameraController.kFullScreenRect;/* (the strip the toolbar covers too) */QualitySettings.shadowDistance=Mathf.Min(shadow>1f?shadow:400f,420f);
   Quaternion q;Vector3 p=Pose(me,out q);float spd=c.Speed,to=60f;Vector3 size=c.S.Size;
   // it trails the way the car is going rather than where it points, so a drift is seen from the side
   float yaw=c.Yaw;if(spd>6f&&c.U>0f)yaw=c.Yaw+Mathf.Clamp(RmMath.Wrap(Mathf.Atan2(c.V.x,c.V.z)-c.Yaw),-1.1f,1.1f)*.72f;if(BikeFallen)yaw=haveCam?camYaw:me.Bk.Way; /* (it doesn't turn with a bike that slides) */if(!haveCam)camYaw=yaw;camYaw=RmMath.Wrap(camYaw+RmMath.Wrap(yaw-camYaw)*RmMath.Smooth(5.5f,ut));
   float fast=Mathf.Clamp01((spd-15f)/40f);to=RmFeel.Fov(spd,c.Boost>0f||c.Slip>0f,feel)+(c.PowerLeft>0f?c.S.Power==RmPower.Focus?-10f:6f:0f);
   float round=sweepNow>0f?Round(ut):0f;Vector3 at,look;Vector3 up=Vector3.up; /* round: at the start it comes round from ahead of the car (RacerModeShow.cs) */
   if(view>=2&&!lookBack&&!BikeFallen&&round<=.01f){inside=true;Vector3 f=q*Vector3.forward;at=p+q*EyeAt(size,c.S.Bike);look=at+RmMath.Axis(Vector3.up,orbitYaw*Mathf.Deg2Rad)*f*20f;up=Vector3.Slerp(Vector3.up,q*Vector3.up,c.S.Bike?.38f:.8f);to+=4f;}
   else{float a=camYaw+orbitYaw*Mathf.Deg2Rad+(lookBack?Mathf.PI:0f)+round*2.7f;Vector3 f=new Vector3(Mathf.Sin(a),0f,Mathf.Cos(a));float dist=(view==1?7.6f:4.9f)+size.z*.32f-1.45f+(c.Boost>0f?.4f:0f)+fast*.7f+RmFeel.Pull(pull,feel)+round*4.5f,high=(view==1?2.7f:1.65f)+Math.Max(0f,size.y-1.5f)*.8f+RmFeel.Low(fast,feel);Vector3 head=BikeFollow(c.P+Vector3.up*(Math.Abs(c.Ease)*c.S.Size.z*.575f))+Vector3.up*(size.y*.72f+.15f);
    float pit=orbitPitch*Mathf.Deg2Rad;Vector3 arm=-f*(dist*Mathf.Cos(pit))+Vector3.up*(high-size.y*.5f+dist*Mathf.Sin(pit));float free=city.Clear(c,head,arm);camDist=free<camDist?free:Mathf.MoveTowards(camDist,free,ut*(round>0f?9f:1.6f));if(!haveCam)camDist=free;
    at=head+arm*camDist;float y,g;if(city.Ground(c,at+Vector3.up*.6f,1.2f,out y,out g)&&at.y<y+.45f)at.y=y+.45f;look=head+f*(lookBack?6f:7f)+Vector3.up*(.35f-dist*.03f)+new Vector3(f.z,0f,-f.x)*(lookBack?0f:RmFeel.Into(feelTurn,feel));
    // over bumps the picture stays calm
    camUp=haveCam?RmMath.Trail(camUp,upWas,at.y,c.Grounded?14f:20f,ut):at.y;upWas=at.y;at.y=Mathf.Max(camUp,at.y-.6f);}
   // nitro hits at once and lets go slowly
   bool rush=c.Boost>0f||c.Slip>0f;if(ut>0f){shake=Mathf.MoveTowards(shake,0f,ut*2.4f);kick.Step(ut);camFov=haveCam?Mathf.Lerp(camFov,to,RmMath.Smooth(to>camFov&&rush?9f:3.5f,ut)):to;}
   // knocks push it and it swings back; speed, nitro and rough ground make it rumble, smoothly and the same at any frame rate
   float hold=FxQ.Shaking;if(!FxQ.Calm){Vector3 f=(look-at).normalized;if(RmMath.Ok(f)&&(view<2||lookBack))up=RmMath.Axis(f,Mathf.Clamp(-c.LeanBody*.25f,-.035f,.035f)+RmFeel.Lean(feelSide,feel))*up;}
   soft=Mathf.MoveTowards(soft,c.Grounded&&c.Surface<.95f?1f:0f,ut*4f);
   if(dt>0f&&hold>0f){float s=shake*shake*.16f+(rush?.014f:0f)+fast*.012f+.012f*soft*Mathf.Clamp01(spd/18f),t=RaceFx.Clock*11f;Vector3 push=kick.P+new Vector3(Mathf.PerlinNoise(t,1.5f)-.5f,Mathf.PerlinNoise(t,7.5f)-.5f,Mathf.PerlinNoise(t,13.5f)-.5f)*(2f*s);if(view>=2&&!lookBack)push*=.4f;if(RmMath.Ok(push)){at+=push*hold;look+=push*(hold*.55f);}}
   if(!RmMath.Ok(at)||!RmMath.Ok(look)||!RmMath.Ok(camFov)||(look-at).sqrMagnitude<1e-6f){haveCam=false;shake=0f;kick=new RmKick();return;} /* (never handed to the engine) */camPos=at;haveCam=true;cam.fieldOfView=camFov;cam.transform.position=at;cam.transform.rotation=Quaternion.LookRotation(look-at,up);}
 }
}
