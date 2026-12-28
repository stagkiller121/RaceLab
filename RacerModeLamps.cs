using System;
using System.Collections.Generic;
using UnityEngine;
namespace CitiesStreetRacing {
 // Racer mode's lamps and pipes (v22): fire out of the real tail pipes, light from the real lamps (CarPorts.cs), for every car of the mode.
 public sealed partial class RacerMode {
  sealed partial class Ride {internal LampSpots At;internal VehicleInfo AtOf;internal float Lit,Blink,HotPipe;internal bool Big;} // Lit: seconds the nitro has burned; Blink: seconds of light flashing left; HotPipe: 0-1; Big: this pop shows fire
  internal static readonly string[] FlameSizes={"Off","Small","Normal","Large"};static int flame=-1;internal static int FlameSize{get{if(flame<0){flame=2;ReadCareer();flame=Mathf.Clamp(Career.Num("lamps.flame",2),0,3);}return flame;}set{flame=Mathf.Clamp(value,0,3);}} /* (read when first asked for: the race maker's fire goes by it too) */static float FlameScale{get{return FlameSize==1?.7f:FlameSize==3?1.6f:1f;}}
  const float BlinkOn=.19f,BlinkRound=.31f;
  static LampSpots SpotsOf(Ride r){if(r.At==null||!ReferenceEquals(r.AtOf,r.Info)){r.At=CarPorts.Of(r.Info);r.AtOf=r.Info;}return r.B==null?r.At:RacerKits.Piped(r.Info,r.At,r.B.Look);}
  // How the body stands on its springs this moment: as DrawCar gives it to the game (VehicleAI.CalculateBodyMatrix), so that fire and light stay on the car.
  static Vector3 SwayOf(RmCar c){return c.S.Bike?RmBikes.Sway(0f,c.DipBody*.5f,c.HeaveBody*.6f,c.S.Size):RmBikes.Sway(c.LeanBody,c.DipBody,c.HeaveBody,c.S.Size,c.S.Low);}
  static Quaternion BodyTurn(Quaternion q,Vector3 sway){return q*RmMath.Axis(Vector3.right,sway.z)*RmMath.Axis(Vector3.forward,-sway.x);}
  // How hard its nitro burns, 0-1 (the slipstream's push shows as a small flame).
  static float Fire(RmCar c){return Mathf.Clamp01(Math.Max(c.Boost,c.Slip>0f?.45f:0f));}
  Color FireOf(Ride r){return RmBikes.Fire(RmBikes.Hue(r.B,r.Paint,r.Slot,r==me));}
  // Fire out of the pipes, and the pipes themselves while they are hot.
  void Exhaust(RenderManager.CameraInfo info,Ride r,Vector3 p,Quaternion q,float d2){RmCar c=r.C;float level=Fire(c);if(level<=0f)r.Lit=0f;else r.Lit+=Time.deltaTime;if(FlameSize==0||level<=0f&&r.PopLeft<=0f&&r.HotPipe<.05f||d2>230f*230f)return;float see=FxQ.Far;if(level<=0f&&d2>see*see)return;LampSpots s=SpotsOf(r);Vector3 sway=SwayOf(c),b=p+Vector3.up*sway.y;Quaternion u=BodyTurn(q,sway);float d=Mathf.Sqrt(d2),far=JetForm.Far(d)*FlameScale,t=RaceFx.Clock;Color own=level>0f?FireOf(r):new Color(1f,.55f,.18f);
   if(s.Electric){if(level>0f)FxDraw.Halo(b+u*new Vector3(0f,.3f,s.Rear),info.m_rotation,(.35f+.1f*level)*far,own,FxTune.HaloGlow,.3f*level);return;} /* (no fire: a glow under the tail) */
   int n=d>70f?Math.Min(2,s.Pipe.Length):s.Pipe.Length,shown=s.Pipe.Length>2&&n==2?2:0; /* (of four pipes the outer pair is first; far off that is enough) */
   for(int i=0;i<n;i++){JetForm j=level>0f?JetForm.Nitro(level,s.Bore,s.Pipe.Length,r.Lit,t,r.Slot*1.7f+i*2.9f,FxQ.Calm):JetForm.Pop(r.PopLeft/.085f,s.Bore,r.Big,FxQ.Calm);Vector3 at=b+u*s.Pipe[i];if(j.Long>0f)FxDraw.Jet(at,u,info.m_rotation,j,own,far,level>0f&&d<120f);
    if(r.HotPipe>.05f&&d<60f&&s.Seen)FxDraw.Halo(at,info.m_rotation,s.Bore*1.5f,new Color(1f,.3f,.06f),FxTune.HaloGlow,.35f*r.HotPipe);}
   if(level>0f&&d2<see*see)RmLights.Point(b+u*(s.Pipe[0]+(n>1?s.Pipe[1]:s.Pipe[0]))*.5f-u*Vector3.forward*.35f,own,FxTune.NitroPower*level*(FxQ.Calm?.9f:.9f+.1f*Mathf.Sin(t*47f+r.Slot)),FxTune.NitroRange,false);}
  // ... and what hangs behind it: thin warm haze, gone within half a metre of travel.
  void ExhaustTrail(Ride r,RaceFx fx,Vector3 p,Quaternion q,float near,float dt){RmCar c=r.C;float level=Fire(c);r.HotPipe=Mathf.Clamp01(r.HotPipe+(level>.5f?dt*.22f:-dt*.12f));LampSpots s=SpotsOf(r);if(level<=0f||s.Electric||FlameSize==0){r.AccN=0f;return;}int n=FxQ.Due(ref r.AccN,12f*near*level,dt);if(n==0)return;Color k=Color.Lerp(FireOf(r),new Color(1f,.8f,.6f),.35f);k.a=.28f;Vector3 back=q*Vector3.back;for(int i=0;i<n;i++)fx.RmFlame(p+q*s.Pipe[(i+Time.frameCount)%s.Pipe.Length]+back*(.35f+.25f*UnityEngine.Random.value),c.V*.93f+back*1.5f+Vector3.up*.5f,.16f,.2f,k,1f);}
  // The headlights of a car, flashed: a beam and a bright lamp each, where they really are. Also for others (a rival answering, a salute).
  internal void FlashLights(ushort slot,int times){for(int k=0;k<rides.Count;k++)if(rides[k].Slot==slot)rides[k].Blink=Math.Max(rides[k].Blink,times*BlinkRound);}
  void DrawFlash(){if(flashT>0f){if(me.Blink<=0f)me.Blink=flashT;flashT=0f;}Camera cam=Camera.main;if(cam==null)return;Vector3 eye=cam.transform.position;Quaternion view=cam.transform.rotation;for(int k=0;k<rides.Count;k++){Ride r=rides[k];if(r.Blink<=0f)continue;bool on=Flashing(r);r.Blink-=Time.deltaTime;if(!on||!r.C.Sane)continue;Quaternion q;Vector3 p=Pose(r,out q);if((p-eye).sqrMagnitude>200f*200f)continue;Vector3 sway=SwayOf(r.C),b=p+Vector3.up*sway.y;Quaternion u=BodyTurn(q,sway);LampSpots s=SpotsOf(r);Vector3 f=u*Vector3.forward,way=f-Vector3.up*.03f;Color white=HeadOf(r,new Color(1f,.98f,.92f));float soft=FxQ.Calm?.45f:1f;
    for(int i=0;i<s.Head.Length;i++){if(r.Eyes==i+1&&s.Head.Length==2)continue;Vector3 at=b+u*s.Head[i];RmLights.Spot(at+f*.05f,way,white,FxTune.FarPower*1.6f*soft/s.Head.Length,FxTune.FarRange,FxTune.FarAngle,true);float face=Vector3.Dot(f,(eye-at).normalized);if(face>.1f&&(r!=me||view_()!=3))FxDraw.Halo(at+f*.04f,view,Mathf.Max(s.HeadWide*2.2f,(at-eye).magnitude*.012f),white,FxTune.HaloGlow,.8f*face*soft);}}}
  int view_(){return view;}
  static bool Flashing(Ride r){return r.Blink>0f&&Mathf.Repeat(r.Blink,BlinkRound)<BlinkOn;}
  // The lamps' own picture on the model (x: headlights, y: tail lamps, z and w: the blinkers): the game's shader lights exactly what the maker painted as lamp.
  static Vector4 LightOf(Ride r,bool brake){float side=Winks(r)?5f:0f;return new Vector4(Flashing(r)?FxTune.FlashShine:r.Dark?0f:r.Eyes!=0?1.4f:5f,brake?5f:r.Dark?0f:.5f,r.Side<0?side:0f,r.Side>0?side:0f);} /* (the shader knows no single headlight: with one broken both are dim, and only the whole one throws light) */
  // Red light behind the car, and a glow on each lamp that is near enough to be seen as one.
  void TailLight(RenderManager.CameraInfo info,Ride r,Vector3 p,Quaternion q,float d2,int own){if((own&4)!=0)return;bool brake=Brakes(r);float red=brake?FxTune.BrakePower*Mathf.Lerp(.45f,1f,dark):r.Dark?0f:FxTune.TailPower*dark;if(red<=.03f)return;LampSpots s=SpotsOf(r);Vector3 sway=SwayOf(r.C),b=p+Vector3.up*sway.y;Quaternion u=BodyTurn(q,sway);Vector3 back=u*Vector3.back;RmLights.Point(b+u*s.TailMid+back*.25f,new Color(1f,.08f,.05f),red,FxTune.RearRange);
   if(FxQ.Level==0||d2>90f*90f)return;for(int i=0;i<s.Tail.Length;i++){Vector3 at=b+u*s.Tail[i];float face=Vector3.Dot(back,(info.m_position-at).normalized);if(face>.15f)FxDraw.Halo(at+back*.03f,info.m_rotation,s.TailWide*1.7f,new Color(1f,.1f,.06f),FxTune.HaloGlow*.7f,(brake?.42f:.16f*dark)*face);}}
  partial void OnEnter_Lamps(){flame=-1;if(me!=null)CarPorts.First(me.Info);}
  partial void OnLeave_Lamps(){unlit.Clear();CarPorts.Save();}
  // (also called while the game stands still: the menu, the garage)
  void LampsStep(float dt){try{if(garage&&!dealing&&!halling)EngineLines();}catch(Exception ex){LightBad(ex);}CarPorts.Step(menu||garage||phase!=Phase.Race&&me.C.Speed<2f,dt);}
  partial void OnFrame_Lamps(float dt){engineCar=null;LampsStep(dt);try{LightsStep(dt);}catch(Exception ex){LightBad(ex);}}
  partial void OnMenu_Lamps(){if(menuUi.Pages.Count<4)return;menuUi.Pages[3].Items.Add(RmItem.Pick("Exhaust flames",FlameSizes,()=>FlameSize,v=>{FlameSize=Mathf.Clamp(v,0,3);Career.Set("lamps.flame",FlameSize);CareerDirty=true;},"How big the fire from the exhausts is, for nitro and for pops."));}
 }
}
