using System;
using System.Collections.Generic;
using System.IO;
using ColossalFramework.UI;
using UnityEngine;
namespace CitiesStreetRacing {
 // Racer mode: how the cars look on the road - smoke, sparks, flames, lights - and the gates and beams of light.
 public sealed partial class RacerMode {
  sealed partial class Ride {internal float AccS,AccW,AccD,AccF,AccX,Gas,ShiftWas,PopLeft,PopWait,Hot,ScrapeFor;internal int Pops;internal float Front;internal Vector3 ScrapeAt,ScrapeN;} /* its effects: what of a particle is still owed, the last throttle, pops of the exhaust to come, how hot the brakes are, where it rubs along something, how its front wheels are turned as drawn */
  // What a car did this frame: dents, sparks, sound, smoke, skid marks.
  float shake;RmKick kick;Phase wasPhase;
  void After(Ride r,float dt){if(ramFrame!=Time.frameCount){ramFrame=Time.frameCount;Rams();} /* (once a frame, while all the knocks are still there: RacerModeTricks.cs) */RmCar c=r.C;RaceFx fx=RaceFx.Me;bool mine=r==me;float far=(c.P-city.Focus).sqrMagnitude,see=FxQ.Far;bool shown=far<see*see;if(r.Bk!=null&&r.Bk.Down)BikeLies(r.Bk,dt);Quaternion q;Vector3 p=Pose(r,out q);r.Drawn=p;r.Turned=q;
   if(mine&&phase!=wasPhase){wasPhase=phase;if(phase==Phase.Done&&fx!=null&&race!=null&&race.Who[0].Done>=0f&&race.Who[0].Place==1)fx.RmCelebrate(c.P);}
   r.ScrapeFor-=dt;
   foreach(RmHit h in c.Hits){if(r.Bk!=null)BikeHit(r,h);EyeHit(r,h);WildHit(r,h);if(mine){sound.Hit(h.Speed,h.Kind);if(h.Kind!=2||h.Speed>10f){shake=Mathf.Max(shake,Mathf.Clamp01(h.Speed/28f));kick.Hit(-h.N,h.Speed);}}
    if(far<220f*220f&&h.Kind<2&&r.Body!=null&&!c.Ramming){Vector3 d=h.At-c.P,f=c.Forward,t=c.Right;Crumple.OwnHit(r.Body,new Vector3(Vector3.Dot(d,t),.55f,Vector3.Dot(d,f)),new Vector3(Vector3.Dot(h.N,t),0f,Vector3.Dot(h.N,f)),h.Speed*.6f);} /* (its dents stay, so they don't go by how much is drawn) */
    if(!shown)continue;if(h.Kind<2&&h.Speed<3.5f&&c.Speed>8f){r.ScrapeAt=h.At-p;r.ScrapeN=h.N;r.ScrapeFor=.14f;}
    if(fx!=null&&h.Speed>2.5f&&h.Kind<2){fx.RmSparks(h.At,h.N,h.Speed,c.V*.35f,mine);if(h.Speed>6f)RmLights.Flash(h.At+h.N*.4f,new Color(1f,.75f,.4f),FxTune.FlashPower*Mathf.Clamp01(h.Speed/20f),FxTune.FlashRange,.09f);}if(fx!=null&&h.Speed>9f&&h.Kind<2){fx.RmBits(h.At,h.N,h.Speed*.7f,new Color(.2f,.2f,.22f,1f));fx.RmGlass(h.At+Vector3.up*(c.S.Size.y*.35f),h.N,h.Speed,c.V*.4f);}
    if(h.Kind==3&&fx!=null&&h.Speed>5f)for(int k=0;k<4;k++)fx.RmDust(p+q*new Vector3((k&1)==0?-.8f:.8f,.15f,(k&2)==0?-1.4f:1.4f),c.V*.3f+Vector3.up*.6f+UnityEngine.Random.insideUnitSphere*1.5f,2.6f,.9f,new Color(.62f,.58f,.52f,.35f),2f);}
   c.Hits.Clear();if(r.Body!=null)Crumple.OwnTick(r.Body,r.Info);if(BikeAfter(r,dt)){r.Pops=0;r.PopLeft=0f;return;}
   // the exhaust: a pop on the way up the gears and when the throttle is let go at high revs
   bool shift=c.ShiftCut>0f&&r.ShiftWas<=0f&&c.Rpm>.6f&&r.In.Throttle>.5f,lift=r.In.Throttle<.1f&&r.Gas>.6f&&c.Rpm>.72f&&c.Speed>14f;r.ShiftWas=c.ShiftCut;r.Gas=lift?0f:Mathf.Max(r.In.Throttle,r.Gas-dt*5f);if(shift)r.Pops=Math.Max(r.Pops,1);else if(lift)r.Pops=Math.Max(r.Pops,1+rnd.Next(3));
   r.PopLeft=Mathf.Max(0f,r.PopLeft-dt);r.PopWait-=dt;Vector3 back=q*Vector3.back,up=q*Vector3.up,rt=q*Vector3.right;float hl=c.S.Size.z*.5f,hw=c.S.Bike?.17f:c.S.Size.x*.5f; /* (a motorcycle's wheels run in one line) */
   if(r.Pops>0&&r.PopWait<=0f){r.Pops--;LampSpots pipes=SpotsOf(r);if(pipes.Electric)r.Pops=0;else{r.PopLeft=.085f;r.PopWait=.1f+.1f*(float)rnd.NextDouble();r.Big=rnd.Next(3)==0;if(r.Big&&FlameSize>0&&far<90f*90f)RmLights.Flash(p+q*pipes.Pipe[0]+back*.25f,new Color(1f,.55f,.2f),FxTune.FlashPower*.3f,3.5f,.085f);if(mine&&phase!=Phase.Count)sound.Pop();}}
   r.Hot=Mathf.Clamp01(r.Hot+(r.In.Brake>.5f&&c.Speed>16f&&!c.Reverse?dt*1.1f:-dt*.55f));if(c.Hands)r.Hot=Mathf.Max(r.Hot,c.Hot);
   if(fx==null||!shown)return;ExhaustTrail(r,fx,p,q,Mathf.Clamp01(1.25f-Mathf.Sqrt(far)/see),dt);
   bool locked=c.In_Lock(r.In),slide=c.Grounded&&(c.Drifting||c.Burn>.05f||c.Launch>0f&&c.Speed<16f||locked),loose=c.Surface<.95f;float slip=Mathf.Clamp01(Math.Abs(c.DriftAngle)*1.6f+(c.Burn>.05f||c.Launch>0f?.8f:0f)+(r.In.Hand&&c.Speed>4f?.5f:0f)+(locked?.35f:0f)),near=Mathf.Clamp01(1.25f-Mathf.Sqrt(far)/see);
   if(slide&&!loose)for(int k=0;k<(locked?4:2);k++)fx.RmSkid(900000+r.Slot*4+k,p+back*(k<2?hl*.64f:-hl*.64f)+rt*((k&1)==0?.18f-hw:hw-.18f),up,.115f+.05f*Mathf.Clamp(c.S.Mass/1500f,.6f,2f),slip);
   // smoke off sliding tyres, dust off soft ground, spray off a wet road: so many a second, spread along the way the car
   // went since the last frame (or it would come in clumps at speed)
   float wet=tunnel?0f:fx.Wet,rate=0f;if(c.Grounded){if(slide&&!loose)rate=Mathf.Lerp(26f,80f,slip)*(1f+.6f*c.Cooked);else if(loose&&c.Speed>5f)rate=Mathf.Clamp(c.Speed*1.7f,0f,60f)*(slide?1.5f:1f);}
   int n=FxQ.Due(ref r.AccS,rate*near,dt);for(int k=0;k<n;k++){Vector3 w=p+back*(hl*.68f)+rt*((k&1)==0?.15f-hw:hw-.15f)+up*.18f-c.V*(UnityEngine.Random.value*dt);
    if(loose)fx.RmDust(w,c.V*.18f+Vector3.up*1.2f+UnityEngine.Random.insideUnitSphere,1.9f+c.Speed*.035f,1.7f,fx.Snow?new Color(.92f,.95f,1f,.42f):new Color(.56f,.48f,.37f,.42f),1f,mine);
    else{Color k2=r.B!=null?r.B.SmokeAt(c.Wheel):new Color(.92f,.92f,.94f);k2.a=Mathf.Lerp(.22f,.5f,slip)*(1f-wet*.6f);fx.RmPuff(w,c.V*.2f+(c.Burn>.05f?back*2.2f:Vector3.zero)+Vector3.up*.9f+UnityEngine.Random.insideUnitSphere*.7f,2.4f+c.Speed*.035f,1.7f+slip*.8f,k2,mine);}}
   if(wet>.12f&&c.Grounded&&!loose&&c.Speed>10f){n=FxQ.Due(ref r.AccW,c.Speed*1.6f*wet*near,dt);for(int k=0;k<n;k++)fx.RmDust(p+back*(hl*.85f)+rt*((UnityEngine.Random.value*2f-1f)*hw)+up*.2f-c.V*(UnityEngine.Random.value*dt),c.V*.35f+Vector3.up*(1f+c.Speed*.045f),1.4f+c.Speed*.025f,.6f,new Color(.78f,.82f,.88f,.22f),1f,mine);}
   // rubbing along a wall: a stream of sparks, thrown back
   if(r.ScrapeFor>0f&&c.Speed>8f){n=FxQ.Due(ref r.AccX,45f,dt);for(int k=0;k<n;k++)fx.RmSpark(p+r.ScrapeAt+UnityEngine.Random.insideUnitSphere*.12f,c.V*.45f+(r.ScrapeN*1.2f+Vector3.up*.8f+UnityEngine.Random.insideUnitSphere)*2f,mine);}
   // an engine giving up: grey smoke, then black, then fire
   if(c.Damage>.55f){float bad=Mathf.Clamp01((c.Damage-.55f)/.45f);Vector3 nose=p-back*(hl*.68f)+up*(c.S.Size.y*.62f);n=FxQ.Due(ref r.AccD,Mathf.Lerp(7f,26f,bad)*(mine?view>=2?.4f:.6f:1f)/* (it blows into the player's view of the road) */*near,dt);for(int k=0;k<n;k++)fx.RmPuff(nose+UnityEngine.Random.insideUnitSphere*.25f,c.V*.55f+Vector3.up*(1.5f+UnityEngine.Random.value),1.5f+1.3f*bad,1.6f+bad,Color.Lerp(new Color(.8f,.8f,.82f,.3f),new Color(.1f,.1f,.11f,.75f),bad),mine);
    if(c.Damage>.85f){n=FxQ.Due(ref r.AccF,34f,dt);for(int k=0;k<n;k++)fx.RmFlame(nose+UnityEngine.Random.insideUnitSphere*.3f,c.V*.93f+Vector3.up*(1.3f+UnityEngine.Random.value),.55f,.3f,new Color(1f,.75f,.45f,1f),1f);}}}
  // Where the body is drawn: on two wheels it stands on the ones still down, in the air it turns about its middle. A motorcycle leans about where its wheels touch the road, or lies on its side.
  Vector3 Pose(Ride r,out Quaternion q){return Replaying?Taped(r,out q):Stands(r,out q);} /* (RacerModeShow.cs) */
  Vector3 Stands(Ride r,out Quaternion q){RmCar c=r.C;q=c.Rot;Vector3 p=c.P;if(r.Bk!=null&&r.Bk.Down){float flat=RmBikes.Flat(r.Bk.T);q=RmMath.Stand(c.Yaw,c.Up)*RmMath.Axis(Vector3.forward,-r.Bk.Side*flat*RmBikes.Lying);return p+c.Up*RmBikes.Lift(flat,c.S.Size.x*.5f);}if(c.S.Bike)q=RmBikes.Turned(q,c.Bank);if(c.Ease!=0f){q=RmMath.Axis(c.Right,-c.Ease)*q;p.y+=Math.Abs(c.Ease)*c.S.Size.z*.575f;}if(c.Grounded)return p+Vector3.up*(c.S.Size.x*.42f*Math.Abs(Mathf.Sin(c.Roll))+c.S.Size.z*.34f*Mathf.Sin(Math.Abs(c.Pitch)));Vector3 mid=Vector3.up*(c.S.Size.y*.4f);return p+mid-q*mid;}

  // ---- races to join, the next checkpoints ---- (v22: road flares, RacerModeFlares.cs; arrow heads over a gate run
  // towards the one after it)
  readonly List<GameObject> gates=new List<GameObject>();
  sealed class Mark {internal GameObject G;internal Renderer R;internal Vector3 At,Dir;internal Color C;internal float Alpha,Size;internal int Arrow=-1;}
  readonly List<Mark> marks=new List<Mark>(),beamMarks=new List<Mark>();
  GameObject Solid(Mesh m,Color c,Vector3 size,string name){GameObject g=new GameObject(name);g.transform.localScale=size;g.AddComponent<MeshFilter>().sharedMesh=m;MeshRenderer r=g.AddComponent<MeshRenderer>();r.sharedMaterial=FxDraw.Cover;r.enabled=r.sharedMaterial!=null;r.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;r.receiveShadows=false;FxDraw.Tint(r,c,GateGlow,Mathf.Min(1f,c.a*2.6f));return g;}
  // (by day they have the sun against them)
  static float GateGlow{get{return Mathf.Lerp(FxTune.GateNight,FxTune.GateDay,FxShaders.Day);}}
  Mark Note(List<Mark> l,GameObject g,Vector3 at,Color c,float size){Mark m=new Mark{G=g,R=g.GetComponent<Renderer>(),At=at,C=c,Alpha=Mathf.Min(1f,c.a*2.6f),Size=size};l.Add(m);return m;}
  static readonly Color[] KindColours={new Color(1f,.55f,.1f,.22f),new Color(.2f,.7f,1f,.22f),new Color(.45f,1f,.35f,.22f),new Color(1f,.25f,.4f,.22f),new Color(1f,.4f,.05f,.22f),new Color(.95f,.9f,.2f,.22f),new Color(.3f,1f,.85f,.22f),new Color(.85f,.3f,1f,.22f),new Color(1f,.15f,.15f,.22f),new Color(.9f,.9f,.95f,.22f),new Color(.5f,.6f,1f,.22f),new Color(1f,.45f,.8f,.22f),new Color(.7f,1f,.1f,.22f),new Color(.8f,.55f,.25f,.22f),new Color(.75f,.4f,.15f,.22f)};
  void Beams(){foreach(GameObject g in beams)if(g!=null)Destroy(g);beams.Clear();beamMarks.Clear();foreach(RmEvent e in events){Color c=EventColour(e);GameObject g=Beam(c,5f,42f);g.transform.position=e.Start+Vector3.up*20f;beams.Add(g);Note(beamMarks,g,e.Start,c,5f);}}
  // In free roam, every frame: the smoke over the flares turns slowly, the chosen one's is brighter, and there is less of it close by.
  void Beacons(){StartFlares();if(tip>0f)tip-=Time.deltaTime;float glow=GateGlow,t=RaceFx.Clock;Quaternion q=RmMath.Axis(Vector3.up,Mathf.Repeat(t*.35f,Mathf.PI*2f));
   for(int k=0;k<beamMarks.Count;k++){Mark m=beamMarks[k];if(m.G==null)continue;Vector3 d=m.At-me.C.P;float far=Mathf.Sqrt(d.x*d.x+d.z*d.z);m.G.transform.rotation=q;bool chosen=aim!=null&&(aim.Start-m.At).sqrMagnitude<1f;FxDraw.Tint(m.R,m.C,chosen?glow*1.5f:glow,m.Alpha*(chosen?1.35f:1f)*Inside(far));}
   foreach(Forecourt f in forecourts){if(f.Light==null||!f.Light.activeSelf)continue;Vector3 d=f.At.Mark-me.C.P;FxDraw.Tint(f.Light.GetComponent<Renderer>(),GarageGold,glow,.68f*Inside(Mathf.Sqrt(d.x*d.x+d.z*d.z)));}} /* (the garages' too: the car stops in the middle of one) */
  // How much of a beam is left for somebody this far from its middle.
  internal static float Inside(float far){return Mathf.Lerp(.22f,1f,(far-6f)/30f);}
  void Racing(){StartOut();GatesNow();foreach(GameObject b in gates)if(b!=null)Destroy(b);gates.Clear();marks.Clear();if(race==null||race.Free||current.Kind==RmKind.Hunt)return;RmRunner w=race.Who[0];
   int at=w.Got;if(at>=current.Gates-1)return;Vector3 here=current.Cp[at%current.Cp.Length],to=current.Cp[(at+1)%current.Cp.Length]-here;to.y=0f;if(to.sqrMagnitude<=1f)return;to.Normalize(); /* (over the last one hangs the banner) */
   for(int a=0;a<3;a++){GameObject g=Solid(FxDraw.Chevron,Color.white,Vector3.one*1.7f,"RaceLab arrow");g.transform.rotation=RmMath.Axis(Vector3.up,Mathf.Atan2(to.x,to.z));gates.Add(g);Mark m=Note(marks,g,here,new Color(1f,.92f,.55f,.38f),0f);m.Arrow=a;m.Dir=to;}Markers();}
  // In a race, every frame: its arrows run.
  void Markers(){float glow=GateGlow,t=RaceFx.Clock;for(int k=0;k<marks.Count;k++){Mark m=marks[k];if(m.G==null||m.Arrow<0)continue;float f=Mathf.Repeat(t*.55f+m.Arrow/3f,1f);m.G.transform.position=m.At+Vector3.up*7.2f+m.Dir*((f-.5f)*11f);FxDraw.Tint(m.R,m.C,glow,m.Alpha*Mathf.Sin(f*Mathf.PI));}}

  // ---- the cars, drawn with the game's own (RmRender), or from here should that fail ----
  float dark;int litErrors; // (lights that keep failing are left out; the cars are still drawn)
  void LateUpdate(){if(!Out||me==null||city==null||!RmRender.Missing(Time.frameCount))return;RenderManager.CameraInfo info=RenderManager.instance.CurrentCameraInfo;if(info==null||info.m_camera==null||!RmRender.Once(Time.frameCount))return;
   RmLights.Begin();try{DrawCars(info);DrawMates(info);}catch(Exception ex){if(errors++<5)Debug.LogError("[RaceLab] Racer mode, drawing: "+ex);}}
  internal void DrawCars(RenderManager.CameraInfo info){if(!Out||me==null||city==null||info==null||info.m_camera==null)return;pace.Mark(RmWork.Cars);try{Draw(info);}finally{pace.Mark(RmWork.Picture);}}
  void Draw(RenderManager.CameraInfo info){dark=1f-FxShaders.Day;
   try{BikesBare();city.Draw(info);}catch(Exception ex){if(errors++<5)Debug.LogError("[RaceLab] Racer mode, drawing what was thrown: "+ex);}finally{BikesDressed();}
   for(int k=0;k<rides.Count;k++){Ride r=rides[k];if(!r.C.Sane)continue;Quaternion q;Vector3 p=Pose(r,out q);if(!RmMath.Ok(p)||!RmMath.Ok(q.x+q.y+q.z+q.w))continue;
    if(r!=me||!OwnHidden)try{DrawCar(info,r,p,q);}catch(Exception ex){if(errors++<5)Debug.LogError("[RaceLab] Racer mode, drawing "+(r.Info!=null?r.Info.name:"a car")+": "+ex);}
    if(litErrors<4)try{Lamps(info,r,p,q);}catch(Exception ex){if(litErrors++<4)Debug.LogWarning("[RaceLab] Racer mode, a car's lights: "+ex);}}
   if(Loose){OnDraw_Law(info);OnDraw_Bike(info);return;}HookDraw(info);if(litErrors<4)try{if(FxQ.Level>0&&!FxQ.Calm&&!menu&&!garage){RmCar c=me.C;FxDraw.Rush(info,RmFeel.Streaks(c.Speed,c.Boost>0f||c.Slip>0f,FeelK),RaceFx.Clock);}}catch(Exception ex){if(litErrors++<4)Debug.LogWarning("[RaceLab] Racer mode, effects: "+ex);}}
  void DrawCar(RenderManager.CameraInfo info,Ride r,Vector3 p,Quaternion q){RmCar c=r.C;bool siren=r.Siren,brake=Brakes(r);
   /* the front wheels come round into opposite lock: they don't jump there in one frame */float lock_=c.SteerNow*Mathf.Lerp(.5f,.16f,c.Speed/45f)*(c.Drifting?-.6f:1f);r.Front=RmMath.Ok(r.Front)?Mathf.MoveTowards(r.Front,lock_,5f*Time.deltaTime):0f;Vector4 light=LightOf(r,brake);if(c.Damage>.85f&&!r.Cop&&Mathf.Repeat(RaceFx.Clock,.9f)<.45f)light.z=light.w=5f; /* (hazard lights) */Vector3 sway=SwayOf(c); /* (never through the road on a climb; a motorcycle leans with Pose) */Vehicle.Flags f=Vehicle.Flags.Created|Vehicle.Flags.Spawned;if(siren&&!FxQ.Calm)f|=Vehicle.Flags.Emergency2;
   bool under=tunnel&&(p-me.C.P).sqrMagnitude<200f*200f;CrumpleBody body=r.Body;bool off=r.Bk!=null&&r.Bk.Down&&BikeStrip(r.Bk.Shape);if(off&&r.Bk.Bent!=null)body=r.Bk.Bent; /* (its rider has come off) */VehicleInfo.Effect[] lit=LampsOff(r);RmHooks.Own=true;Mesh model=null;try{if(!off&&r.B!=null&&!r.Cop){CarShell.Shell bare=CarShell.For(r.Info,r.B,body,r==me&&garage);Crumple.OwnShell(body,bare);if(bare!=null&&Crumple.OwnStamp(body)==0){model=r.Info.m_mesh;r.Info.m_mesh=bare.Mesh;}} /* v34: without what its parts replace */if(body!=null&&model==null)Crumple.OwnDraw(body,r.Info,true);Vehicle.RenderInstance(info,r.Info,p,q,sway,light,new Vector4(r.Front,c.Wheel,0f,0f),c.V,0f,RmHooks.Lit(PaintOf(r),siren&&!FxQ.Calm),f,(Vehicle.Flags2)0,~1,InstanceID.Empty,under,true);}finally{RmHooks.Own=false;if(lit!=null)r.Info.m_effects=lit;if((object)model!=null)r.Info.m_mesh=model;else if(body!=null)Crumple.OwnDraw(body,r.Info,false);if(off)BikeDress(r.Bk.Shape);}if(!r.Cop&&r.B!=null)Dressed(r,p,q,sway,f,body,(info.m_position-p).sqrMagnitude);if(On&&!off&&(r.Hung!=null||RmMore.On(Mo.Paint)))try{Vector3 one=Vector3.one;Matrix4x4 at=r.Info.m_vehicleAI.CalculateBodyMatrix(f,ref p,ref q,ref one,ref sway);if(r.Hung!=null)PanelDraw(r,at);Gleam_(info,r,at,body);}catch(Exception ex){WildBad("a car's shine",ex);}} /* (RacerModeCustom.cs) */
  float glowing=1f;
  static bool Brakes(Ride r){return (r.C.Reverse?r.In.Throttle>.1f:r.In.Brake>.1f)||r.In.Hand&&r.C.Speed>.5f;}
  // The light a car gives: lamps, neon, fire from the exhaust. (The player's is first in the list, so it never goes short.)
  void Lamps(RenderManager.CameraInfo info,Ride r,Vector3 p,Quaternion q){float d2=(p-info.m_position).sqrMagnitude,see=FxQ.Far;RmCar c=r.C;if(r.Bk!=null&&r.Bk.Down)return;Exhaust(info,r,p,q,d2);if(d2>see*see*1.5f)return;Vector3 fw=q*Vector3.forward,rt=q*Vector3.right,up=q*Vector3.up;float hl=c.S.Size.z*.5f,hw=c.S.Bike?0f:c.S.Size.x*.5f,h=c.S.Bike?Mathf.Min(c.S.Size.y,1.35f):c.S.Size.y,t=RaceFx.Clock;int own=RmLights.Own(r.Info);bool near=d2<90f*90f;
   if(dark>.05f)HeadBeams(r,p,q,fw,own); /* (RacerModeLights.cs) */
   if(near){TailLight(info,r,p,q,d2,own);SideGlow(info,r,p,q,d2);
    if(r.Hot>.25f&&FxQ.Level>1&&view<2)for(int s=-1;s<=1;s+=2)FxDraw.Halo(p+fw*(hl*.62f)+rt*(s*(hw+.02f))+up*.32f,info.m_rotation,.42f,new Color(1f,.4f,.08f),FxTune.HaloGlow,(r.Hot-.25f)*.6f*Mathf.Lerp(.5f,1f,dark));}
   if(RaceFx.Underglow&&!r.Cop&&(r.B==null||r.B.Glow!=2)){Color k=r.B!=null?r.B.GlowColour(r.Paint):r==me?Color.Lerp(r.Paint,Color.cyan,.5f):Color.HSVToRGB((r.Slot*.618f)%1f,.9f,1f);float power=Mathf.Lerp(FxTune.GlowDay,FxTune.GlowNight,dark);for(int s=near?-1:0;s<=(near?1:0);s+=2)RmLights.Spot(p+fw*(s*hl*.5f)+up*.75f,-up,r.B!=null?GlowOf(r,k,s,out glowing):k,power*glowing,FxTune.GlowRange,FxTune.GlowAngle,false);}
   if(r.Siren){float a,b;RmLights.Siren(t+r.Slot*.37f,FxQ.Calm,out a,out b);Vector3 roof=p+up*(h+.12f);Color red=new Color(1f,.06f,.04f),blue=new Color(.08f,.3f,1f);if((own&2)==0||FxQ.Calm){float power=FxTune.SirenPower*Mathf.Lerp(.7f,1f,dark)*(FxQ.Calm?.5f:1f);RmLights.Point(roof-rt*.6f+up*.4f,red,power*a,FxTune.SirenRange,true);RmLights.Point(roof+rt*.6f+up*.4f,blue,power*b,FxTune.SirenRange,true);}
    float size=Mathf.Lerp(.9f,2.4f,Mathf.Sqrt(d2)/140f),soft=FxQ.Calm?.4f:.8f;FxDraw.Halo(roof-rt*.42f,info.m_rotation,size,red,FxTune.HaloGlow,a*soft);FxDraw.Halo(roof+rt*.42f,info.m_rotation,size,blue,FxTune.HaloGlow*1.4f,b*soft);}
   if(c.Damage>.85f&&near)RmLights.Point(p+fw*(hl*.7f)+up*(h+.2f),new Color(1f,.5f,.15f),FxTune.NitroPower*.6f*(FxQ.Calm?1f:.7f+.5f*Mathf.PerlinNoise(t*9f,3.3f+r.Slot)),6f);}
 }
}
