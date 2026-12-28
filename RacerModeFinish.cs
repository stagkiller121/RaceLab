using System;
using System.Collections.Generic;
using UnityEngine;
namespace CitiesStreetRacing {
 // v22: behind the finishing line. The player's car brakes by itself and pulls to the side; the camera is the player's and goes from racer to racer as long as
 // somebody still drives; Enter has the rest decided at once (RaceSettle.cs). The prize is long paid by then: Over does it at the line.
 public sealed partial class RacerMode {
  sealed partial class Ride {internal float WhooshRest;internal bool ToldIn;}
  bool watching,rolling,quick,chasedWas,cupOwed,cupHome,watchCut;float watchFrom,stopV,stopAge,watchYaw,watchPitch=10f,watchDist=7f,watchIdle,watchFov=58f,watchFree=1f,shotLeft,shotDone,allInAt,photoLeft,watchRest;Vector3 shotAt;RmPilot stopper;Ride watchRide;int stillOut=-1,watchWords;string watchText="",watchSub="",photoText="";
  bool Watching{get{return watching&&phase==Phase.Done&&race!=null;}}
  bool Parking{get{return rolling&&phase==Phase.Done&&race!=null&&!me.Law.Chased;}} // the car stops, or has stopped, by itself (the police leave it alone meanwhile)
  Vector3 WatchFocus{get{return Watching&&!me.Law.Chased&&watchRide!=null&&RmMath.Ok(watchRide.C.P)?watchRide.C.P:me.C.P;}} // whose surroundings are loaded
  static bool Out_(RmRunner w){return w.Done<0f&&!w.Out;}
  int StillOut(){int n=0;for(int k=1;k<race.Who.Length;k++)if(Out_(race.Who[k]))n++;return n;}
  Ride RideOf(int k){for(int i=0;i<field.Count;i++)if(field[i].Runner==k)return field[i];return null;}
  void WatchReset(){watching=rolling=quick=chasedWas=watchCut=false;stopper=null;watchRide=null;shotLeft=shotDone=photoLeft=allInAt=0f;stillOut=-1;watchText=watchSub=photoText="";watchWords=-1;}

  // The race has just ended for the player (OnOver_Show).
  void WatchStart(RmWhy why){WatchReset();if(why==RmWhy.Busted||why==RmWhy.Forfeit||race==null||race.Free||me==null)return;rolling=true;chasedWas=me.Law.Chased;StopBegin();
   if(why==RmWhy.Finished)FinishGlow();for(int k=0;k<field.Count;k++)field[k].ToldIn=false;for(int k=1;k<race.Who.Length;k++)if(!Out_(race.Who[k])){Ride r=RideOf(k);if(r!=null)r.ToldIn=true;}
   if(StillOut()==0)return;watching=true;quick=!WatchOn;watchFrom=clock;watchIdle=99f;watchYaw=camYaw;Vector3 z=me.C.S.Size;watchDist=(view==1?7.6f:4.9f)+z.z*.32f-1.45f+RmFeel.Fast(me.C.Speed)*.7f;watchPitch=view==1?16f:11f;watchFree=1f;watchFov=camFov;watchRest=0f;
   if(!quick&&why==RmWhy.Finished)ShotBegin();}
  // The flares of the finish answer.
  void FinishGlow(){for(int k=0;k<gateSets.Count;k++){GateSet s=gateSets[k];if(!s.Last)continue;for(int i=0;i<s.N;i++){RmFlares.Up(s.H[i],1f);if(RaceFx.Me!=null)RaceFx.Me.RmSparks(s.P[i]+Vector3.up*.7f,Vector3.up,8f,Vector3.zero,true);}RmLights.Flash(s.Mid+Vector3.up*2f,GateRed,FxTune.GatePower*2f,FxTune.GateRange*1.5f,.35f);}}

  // ---- the car ----
  void StopBegin(){stopV=me.C.Speed;stopAge=0f;stopper=null;if(raceLine==null||BikeFallen||current.Kind==RmKind.Hunt)return;int h=Mathf.Clamp(meHint,0,raceLine.N-2);float lat;raceLine.Find(me.C.P,ref h,60,out lat);if(Math.Abs(lat)>12f)return;
   float st=me.C.Steady;RmPilot p=new RmPilot(me.C,1,.8f){Told=true,UseNitro=false,UsePower=false,Home=true,Rain=me.C.Wet};p.Be(RmNature.Of(PlayerName),.8f);me.C.Steady=st;p.Drift=0f;p.Take(raceLine);p.Hint=h;stopper=p;}
  // Fills in what the car does: along the race's road to a stop at its side, or straight on where there is none.
  void StopDrive(ref RmInput i){float dt=Mathf.Clamp(Time.deltaTime,0f,.1f);stopAge+=dt;RmCar c=me.C;i=new RmInput();if(BikeFallen)return;if(c.Speed<1.5f||c.Reverse){i.Hand=true;return;}
   if(stopper!=null&&(stopper.Lost||stopper.L==null||stopper.L.Length-stopper.Along<4f&&c.Speed>3f))stopper=null;
   if(stopper!=null&&c.Grounded){stopper.Limit=RmStop.Limit(stopV,stopAge,stopper.L.Length-8f-stopper.Along);Around(me);i=stopper.Think(dt,seen,true);i.Nitro=i.Hand=i.Lean=false;return;}
   float v=c.Speed;if(v<3f){i.Hand=true;return;}i.Brake=.75f;i.Steer=Mathf.Clamp(RmMath.Wrap(Mathf.Atan2(c.V.x,c.V.z)-c.Yaw)*2f,-.5f,.5f);}

  // ---- keys ---- (from Hands, after the results' own; true: that is all they do)
  bool WatchKeys(ushort press,ref RmInput i){if(!rolling||phase!=Phase.Done||race==null)return false;bool go=Input.GetKeyDown(KeyCode.Return)||Input.GetKeyDown(KeyCode.KeypadEnter)||(press&XPad.A)!=0;
   if(me.Law.Chased){chasedWas=true;if(go&&(press&XPad.A)==0&&Watching&&clock-watchFrom>.6f){asked=true;DecideRest();WatchEnd();}return false;} /* (A is their nitro now) */ /* (they drive on until they are rid of them) */
   if(chasedWas){chasedWas=false;StopBegin();watchYaw=camYaw;watchIdle=99f;}
   lookBack=false;Vector3 mouse=Input.mousePosition,d=mouse-lastMouse;lastMouse=mouse;StopDrive(ref i);if(Input.GetKeyDown(KeyCode.H))HudStep();OnKeys_Show((ushort)(press&2),ref i);if(!Watching||menu){orbitYaw=Mathf.MoveTowards(orbitYaw,0f,200f*Time.unscaledDeltaTime);orbitPitch=Mathf.MoveTowards(orbitPitch,0f,70f*Time.unscaledDeltaTime);return true;}
   if((me.C.P-city.Focus).sqrMagnitude>150f*150f&&me.C.Speed<2f)i=new RmInput{Hand=true};
   if(go&&clock-watchFrom>.6f){keysFrom=Time.frameCount;DecideRest();WatchEnd();return true;}
   int by=Input.GetKeyDown(KeyCode.LeftArrow)||Input.GetKeyDown(KeyCode.A)||(press&XPad.LB)!=0?-1:Input.GetKeyDown(KeyCode.RightArrow)||Input.GetKeyDown(KeyCode.D)||(press&XPad.RB)!=0?1:0;if(by!=0){shotLeft=0f;WatchNext(by,true);}
   // the camera: right mouse button or right stick turn it, wheel or triggers bring it nearer; it stays where it is put
   float ut=Mathf.Clamp(Time.unscaledDeltaTime,0f,.1f);bool hand=false;if(Input.GetMouseButton(1)){if(d.sqrMagnitude>0f&&d.sqrMagnitude<9e4f){watchYaw+=d.x*.25f*Mathf.Deg2Rad;watchPitch-=d.y*.15f;}hand=true;}float w=Input.mouseScrollDelta.y;if(w!=0f&&RmMath.Ok(w)){watchDist*=w>0f?.9f:1.1f;hand=true;}
   if(hasPad){float rx=Stick(pad.RX),ry=Stick(pad.RY);if(rx!=0f||ry!=0f){watchYaw+=rx*120f*Mathf.Deg2Rad*ut;watchPitch-=ry*60f*ut;hand=true;}int z=(pad.LT>40?1:0)-(pad.RT>40?1:0);if(z!=0){watchDist*=1f+z*1.1f*ut;hand=true;}}
   watchYaw=RmMath.Wrap(watchYaw);watchPitch=Mathf.Clamp(watchPitch,-5f,70f);watchDist=Mathf.Clamp(watchDist,3.5f,30f);if(hand){watchIdle=0f;shotLeft=0f;}else watchIdle+=ut;return true;}
  // On to the next one still driving, in the order of the places; the player's own car is one of them.
  void WatchNext(int by,bool own){int n=race.Who.Length,at=(watchRide!=null&&watchRide.Runner>0&&watchRide.Runner<n?race.Who[watchRide.Runner]:race.Who[0]).Place;for(int s=1;s<=n;s++){int p=(at-1+by*s%n+2*n)%n+1;for(int k=0;k<n;k++){if(race.Who[k].Place!=p)continue;if(k==0){if(!own)break;WatchSee(null);return;}Ride r=Out_(race.Who[k])?RideOf(k):null;if(r!=null){WatchSee(r);return;}}}}
  void WatchSee(Ride r){if(r==watchRide)return;watchRide=r;watchCut=true;watchFree=1f;watchRest=0f;RmCar c=r!=null?r.C:me.C;watchYaw=c.Speed>3f?Mathf.Atan2(c.V.x,c.V.z):c.Yaw;watchDist=Mathf.Max(6.5f,c.S.Size.z*1.5f);watchPitch=12f;watchIdle=99f;}

  // ---- the camera ---- (from Camera_; true: it has the picture)
  bool WatchCamera(Camera cam,float dt){if(!Watching||quick||me.Law.Chased)return false;float ut=dt>0f?Mathf.Clamp(Time.unscaledDeltaTime,0f,.1f):0f;if(watchRide!=null&&!rides.Contains(watchRide))WatchSee(null);Ride r=watchRide??me;Vector3 z=r.C.S.Size,at,look,p=RmMath.Ok(r.Drawn)?r.Drawn:r.C.P;QualitySettings.shadowDistance=Mathf.Min(shadow>1f?shadow:400f,420f);
   if(shotLeft>0f){if(photoLeft<=0f)shotLeft-=ut;at=shotAt;look=p+Vector3.up*.7f;if((look-at).sqrMagnitude>70f*70f)shotLeft=0f;float f=RmShots.Fov((look-at).magnitude);watchFov=shotDone<=0f?f:Mathf.Lerp(watchFov,f,RmMath.Smooth(6f,ut));shotDone=1f;if(shotLeft<=0f){watchCut=true;watchYaw=r.C.Speed>3f?Mathf.Atan2(r.C.V.x,r.C.V.z):r.C.Yaw;watchDist=7f;watchPitch=12f;}return WatchPut(cam,at,look);}
   if(watchIdle>4f&&r.C.Speed>5f){float to=Mathf.Atan2(r.C.V.x,r.C.V.z);watchYaw=RmMath.Wrap(watchYaw+RmMath.Wrap(to-watchYaw)*RmMath.Smooth(watchIdle>90f?3f:1.2f,ut));}
   Vector3 head=p+Vector3.up*(z.y*.72f+.15f);float a=watchPitch*Mathf.Deg2Rad;Vector3 arm=new Vector3(-Mathf.Sin(watchYaw)*Mathf.Cos(a),Mathf.Sin(a),-Mathf.Cos(watchYaw)*Mathf.Cos(a))*watchDist;float free=city.Clear(r.C,head,arm);watchFree=watchCut||free<watchFree?free:Mathf.MoveTowards(watchFree,free,ut*6f/Mathf.Max(1f,watchDist));
   at=head+arm*watchFree;float y,g;if(city.Ground(r.C,at+Vector3.up*.6f,1.2f,out y,out g)&&at.y<y+.4f)at.y=y+.4f;look=head+Vector3.up*.2f;watchFov=watchCut?58f:Mathf.Lerp(watchFov,58f,RmMath.Smooth(3.5f,ut));watchCut=false;return WatchPut(cam,at,look);}
  bool WatchPut(Camera cam,Vector3 at,Vector3 look){if(!RmMath.Ok(at)||!RmMath.Ok(look)||!RmMath.Ok(watchFov)||(look-at).sqrMagnitude<1e-4f){watchCut=true;watchFov=58f;if(!RmMath.Ok(watchYaw+watchPitch+watchDist)){watchYaw=0f;watchPitch=12f;watchDist=7f;}return false;}
   cam.nearClipPlane=.25f;cam.rect=CameraController.kFullScreenRect;cam.fieldOfView=watchFov;cam.transform.position=at;cam.transform.rotation=Quaternion.LookRotation(look-at);camPos=at;camYaw=watchYaw;camFov=watchFov;camUp=upWas=at.y;camDist=watchFree;haveCam=true;return true;}
  // Places 1 to 3: a second and a half from beside the road, the finish behind the car.
  void ShotBegin(){if(race.Who[0].Place>3||FeelK<=0f||me.Law.Chased||stopper==null||raceLine==null)return;int h=Mathf.Clamp(meHint,0,raceLine.N-2);float lat,s=raceLine.Find(me.C.P,ref h,60,out lat)+stopV*.9f+10f;if(s>raceLine.Length-2f)return;Vector3 l,r;RmFlareMath.Kerbs(raceLine,s,out l,out r);Vector3 side=(r-l).normalized;Vector3 at=r+side*.8f+Vector3.up*1.1f,head=me.C.P+Vector3.up*1.2f;
   if(eyeCar==null)eyeCar=new RmCar(me.C.S,at,0f);eyeCar.P=at-Vector3.up*1.1f;float y,g;if(city.Ground(eyeCar,at,1.2f,out y,out g))at.y=y+1.1f;Vector3 arm=head-at;if(!RmMath.Ok(at)||arm.sqrMagnitude>65f*65f||city.Clear(eyeCar,at,arm*Mathf.Min(1f,22f/Mathf.Max(1f,arm.magnitude)))<.9f)return;shotAt=at;shotLeft=1.5f;shotDone=0f;}

  // ---- the rest of the race ----
  // Everybody still driving gets the time they would have needed, or is out. No luck in it, and nobody waits.
  void DecideRest(){if(race==null)return;int n=race.Who.Length;float[] needs=new float[n];float all=race.Gate!=null&&race.Gate.Length>0?race.Gate[race.Gate.Length-1]:current.Length;race.Rank();for(int k=0;k<n;k++){needs[k]=-1f;if(k==0||!Out_(race.Who[k]))continue;Ride r=RideOf(k);if(r==null||r.Law.Caught||r.Gone){OutOf(race.Who[k],r==null||r.Law.Caught?"busted":"left");continue;}float left=race.Who[k].Left;needs[k]=RmSettle.Needs(left,all-left,race.Time,r.C.Speed,r.Talent,r.C.S.Top);}
   RmSettle.Race(race,needs);for(int k=0;k<field.Count;k++){Ride r=field[k];if(r.Runner>0&&r.Runner<n){r.NextGate=int.MaxValue/2;r.ToldIn=true;}}}
  void WatchEnd(){bool was=watching;watching=quick=false;watchRide=null;shotLeft=0f;endAt=clock-1.5f;keysFrom=Mathf.Max(keysFrom,Time.frameCount);navNew=true;orbitYaw=orbitPitch=0f;if(was){Decided();GatesNow();}}
  // Everybody has their place for good: what is reckoned by places.
  void Decided(){if(!cupOwed)return;cupOwed=false;try{CupOver(cupHome,race.Who[0].Place);SaveShop();SaveCareer();}catch(Exception ex){PlayBad("the cup",ex);}}
  // Whether the cup's points wait until the others are in (OnOver_Play): only when this race is watched to its end.
  bool CupWaits(RmWhy why,bool home){if(why==RmWhy.Busted||why==RmWhy.Forfeit||race.Free||StillOut()==0)return false;cupOwed=true;cupHome=home;return true;}
  // The race is left before that (the garage, the menu, the city): decided now, or its points would be lost.
  void WatchLeave(){try{if(cupOwed&&race!=null){DecideRest();Decided();}}finally{cupOwed=false;WatchReset();GatesOut();StartOut();}}

  partial void OnBusted_Show(int level){if(Watching){DecideRest();WatchEnd();}rolling=false;}
  partial void OnRules_Show(float dt){try{if(race!=null)GatesTick();if(phase==Phase.Count||phase==Phase.Race)RaceMoments(dt);if(!Watching)return;if(quick){DecideRest();WatchEnd();endAt=watchFrom;return;}WatchRules(dt);}catch(Exception ex){if(showErrors++<5)Debug.LogWarning("[RaceLab] Racer mode, behind the finish: "+ex);if(Watching){watching=false;endAt=clock-1.5f;}}}
  void WatchRules(float dt){for(int k=1;k<race.Who.Length;k++){RmRunner w=race.Who[k];if(Out_(w))continue;Ride r=RideOf(k);if(r==null||r.ToldIn)continue;r.ToldIn=true;if(w.Done>=0f){float gap=w.Done-(race.Who[0].Done>=0f?race.Who[0].Done:w.Done);Popup(HudUpper(w.Name)+"  "+RmDraw.Place(w.Place)+(gap>0f?"  +"+gap.ToString("0.0",System.Globalization.CultureInfo.InvariantCulture)+" s":""),1.8f,Color.white);}}
   if(watchRide!=null){RmRunner w=race.Who[watchRide.Runner];if(Out_(w))watchRest=0f;else if((watchRest+=dt)>2f){watchRest=0f;int still=StillOut();if(still>0)WatchNext(1,false);else if(allInAt<=0f)WatchSee(null);}}
   int n=StillOut();if(n==0){if(allInAt<=0f)allInAt=clock;if(clock-allInAt>1.2f)WatchEnd();return;}allInAt=0f;if(clock-watchFrom>75f){DecideRest();WatchEnd();return;}
   int words=(byPad?1:0)+n*2+(me.Law.Chased?1000:0)+(watchRide!=null?(watchRide.Runner*10+race.Who[watchRide.Runner].Place)*2000:0);if(words==watchWords)return;watchWords=words;stillOut=n;watchText=watchRide!=null?"WATCHING "+HudUpper(watchRide.Name)+", "+HudUpper(RmDraw.Place(race.Who[watchRide.Runner].Place)):n==1?"ONE STILL DRIVING":n+" STILL DRIVING";
   watchSub=me.Law.Chased?(byPad?"Lose the police     Start: menu, results":"Lose the police     Enter: results now"):byPad?"LB / RB: watch them     Right stick: look round     A: results now":"Left / Right: watch them     Right mouse button: look round     Enter: results now";}

  partial void OnDraw_Show(RenderManager.CameraInfo info){try{if(race!=null)DrawBanner(info);DrawNames(info);if(phase==Phase.Roam&&!garage)CardDraw(info);}catch(Exception ex){if(showErrors++<5)Debug.LogWarning("[RaceLab] Racer mode, flares and cards: "+ex);}}
  partial void OnGui_Show(){float K=RmDraw.K,W=RmDraw.W,H=RmDraw.H;if(photoLeft>0f&&photoText.Length>0)RmDraw.Big(new Rect(0f,H*.36f,W,90f*K),photoText,62f,HudGold,TextAnchor.MiddleCenter);IntroWords();
   if(!Watching||boardUp||HudMode==2||watchText.Length==0)return;float w=Mathf.Max(RmDraw.Wide(watchText,24f),RmDraw.Wide(watchSub,18f))+60f*K,h=78f*K;Rect r=new Rect((W-w)*.5f,H*.86f-h*.5f,w,h);RmDraw.Plate(r,HudGold);RmDraw.Plain(new Rect(r.x,r.y+7f*K,w,34f*K),watchText,24f,Color.white,TextAnchor.MiddleCenter);RmDraw.Plain(new Rect(r.x,r.y+41f*K,w,28f*K),watchSub,18f,HudFade,TextAnchor.MiddleCenter);}
 }
}
