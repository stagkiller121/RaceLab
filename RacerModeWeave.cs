using System;using UnityEngine;
namespace CitiesStreetRacing {
 // v29. The driver at the wheel and the long look through the traffic (RaceWeave.cs): what he sees goes in, a place on the road and
 // how hard to push comes out. He eases off instead of braking, burns nitro for a gap that is about to close.
 public sealed partial class RmPilot {
  public static bool WeaveOn=true; // RaceLabRacer.cfg: weave
  public readonly RaceWeave Weave=new RaceWeave();public WvPlan Gap=new WvPlan{Pace=1f,Clear=99f};float gapAt=-9f;
  public float Tightness=float.NaN,Contra=1f; // how tight a gap he goes for (NaN: by how good he is), what he thinks of the other side of the road
  float WeaveBegin(ref BrWay w,float u,float vl){if(!WeaveOn||Home||u<6f||L.N<8){Gap.Any=false;Gap.Pace=1f;Gap.Boost=false;Weave.Forget();return 0f;}
   WvAsk q=new WvAsk{S=Along,Lat=Lat,U=u,VL=vl,HalfW=Car.HalfWidth,HalfL=Car.S.Size.z*.5f,Accel=Car.S.Accel,Top=Car.S.Top*Car.TopScale,Brake=Car.S.Brake*hold,Grip=Car.S.Grip*hold,Room=Room,Skill=Mathf.Clamp01(Skill*1.15f),Nerve=float.IsNaN(Tightness)?Mathf.Clamp01(Skill*(.85f+.15f*Aggro)):Tightness,Bias=Contra,Tank=UseNitro?Car.Tank:0f,Hint=Hint,Bike=Car.S.Bike};
   return Weave.Begin(ref w,ref q,now);}
  float U_{get{return Math.Max(4f,Car.U);}}
  void WeaveAdd(ref BrThing n,ref RmDriver.Block b){WvCar c=new WvCar{S=n.S,Lat=n.Lat,VS=n.VS,VL=n.VL,Half=n.Half,Long=n.Long,Id=n.Id,Sig=b.Sig,Stop=b.Stop,Racer=n.Kind!=BrKind.Traffic&&n.VS>.4f*U_};if(n.Kind!=BrKind.Traffic&&!c.Racer)c.Half+=.7f; /* (one that spins or stands goes no line any more, and takes more road) */Weave.Add(ref c);}
  // (somebody to keep behind, or a move on the one in front, goes first; the way through the traffic is where it would be otherwise)
  bool WeaveFind(ref BrAsk a,float here){float keep=L.Get(L.Keep,Along);Gap=Weave.Find(keep>.4f?1f:keep<-.4f?-1f:0f,Gain);gapAt=now;holdAt=Car.U;Led=false;if(!Gap.Any||!float.IsNaN(a.Guard)&&Gap.Clear>90f&&Gap.Cars<2)return false;float to=Mathf.Clamp(Gap.Place,L.Get(L.Lo,Along),L.Get(L.Hi,Along)),hit;
   if(RaceWeave.Lead>0f&&Gap.Clear>90f&&(Brain.Clear(to,Gap.Pace,ref a,out hit)||hit>RaceWeave.Lead)){Go(2,to,here);cap=99f;urgent=Mathf.Clamp01(1.3f-Gap.Block*.5f)*.6f;wall=false;Led=true;return true;}
   a.Guard=to;a.GuardW=Gap.Weight;return false;}
  public bool Led;float holdAt; // Led: the long look's way is the one it drives
  void WeavePace(ref RmInput i,float u,float v){if(!Gap.Any||now-gapAt>.35f||Gap.Pace>=1f||u<6f||i.Hand)return;if(Gap.Pace>.93f){if(u>holdAt)i.Throttle=Math.Min(i.Throttle,.25f);return;}i.Throttle=0f;if(Gap.Pace<.8f)i.Brake=Math.Max(i.Brake,.42f);}
  bool WeaveNitro(float cap,float u){return Gap.Any&&Gap.Boost&&cap>u+4f&&Car.Tank>.2f;}
 }
}
