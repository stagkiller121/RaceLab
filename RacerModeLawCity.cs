using System;
using System.Collections.Generic;
using UnityEngine;
namespace CitiesStreetRacing {
 // v21: the player helps the police with a chase the city is running. Near one of its suspects J puts them in a police car; the
 // suspect becomes one of the mode's own cars in the place of the city's (which is taken out of traffic as a caught one is), and
 // they and the units that come stop it the way the police stop a racer: held up, or hit until it can't go on. Afterwards, however it
 // ends, they sit in their own car again: which one that is (Model, the garage) is never touched.
 public static partial class Pursuits {
  // On the simulation thread: this chase isn't the city's any more. Its patrols go back to work, its car leaves the road as an impounded one does.
  internal static void HandOver(ushort id){Chase c=null;foreach(Chase x in chases)if(x.Suspect==id&&x.Foot==0){c=x;break;}if(c==null||!Live(c.Suspect,c.Prefab)||RoadDrama.CrashEngine.Owns(id))return;foreach(Patrol p in new List<Patrol>(c.Cars))Release(p);chases.Remove(c);if(c.Citizen!=0)cooldown[c.Citizen]=Clock+90f;
   Note("Car "+id+": the player took over the chase");RaceEngine.Release(id);if(Street.IsGenerated(id))Street.Despawn(id);else VehicleManager.instance.ReleaseVehicle(id);}
  internal static void HandedOver(bool caught){if(caught)Arrests++;else Escapes++;}
 }
 public sealed partial class RacerMode {
  sealed partial class Ride {internal float Worn;} // the suspect: how much it has taken (1: it can't go on)
  Ride suspect;ushort offer;int offerHeat;bool joinAsked,dutySees,dutyDone;float fleeAt,offerAt,offerSay,dutyFor,dutyLook,dutyOver,dutyRest;int dutyHeat;
  VehicleInfo dutyInfo;float dutyHurt,dutyMeter;float dutyTank;bool dutyBlown;readonly System.Diagnostics.Stopwatch dutyClock=new System.Diagnostics.Stopwatch();
  static bool CarAt(ushort id,out Vector3 p){Quaternion q;return CarAt(id,out p,out q);}
  static bool CarAt(ushort id,out Vector3 p,out Quaternion q){p=Vector3.zero;q=new Quaternion(0f,0f,0f,1f);ref Vehicle v=ref VehicleManager.instance.m_vehicles.m_buffer[id];if(id==0||(v.m_flags&(Vehicle.Flags.Created|Vehicle.Flags.Spawned|Vehicle.Flags.Deleted))!=(Vehicle.Flags.Created|Vehicle.Flags.Spawned))return false;v.GetSmoothPosition(id,out p,out q);return RmMath.Ok(p)&&RmMath.Ok(q.x+q.y+q.z+q.w);}
  // One of the city's suspects the player could take over: in a car, on the road, nobody's run and not a wreck.
  bool CanJoin(SuspectView s,out Vector3 p){p=Vector3.zero;if(s.Foot||s.Run||s.Id==0||s.Id==PlayerDrive.Car||RmHooks.Hidden[s.Id]||RaceEngine.IsPlayer(s.Id))return false;foreach(RoadDrama.Wreck w in RoadDrama.CrashEngine.Published)if(w.ID==s.Id)return false;
   VehicleInfo v=VehicleManager.instance.m_vehicles.m_buffer[s.Id].Info;if(v==null||v.m_generatedInfo==null||v.m_vehicleType!=VehicleInfo.VehicleType.Car||v.m_generatedInfo.m_size.z>7f)return false;return CarAt(s.Id,out p)&&(p-me.C.P).sqrMagnitude<160f*160f;}
  // From the rules, before the cars move.
  void CityChase(float dt){bool ask=joinAsked;joinAsked=false;if(me.Duty||suspect!=null){Duty(dt,ask);return;}
   dutyRest-=dt;if((offerAt-=dt)<=0f){offerAt=.5f;ushort was=offer;offer=0;if(phase==Phase.Roam&&!me.Law.Chased&&me.Law.CallIn<0f&&bustFor<=0f&&dutyRest<=0f&&poundSwap==null&&PoliceCar()!=null){float bd=1e9f;SuspectView[] all=Pursuits.SuspectViews;for(int i=0;i<all.Length;i++){Vector3 p;if(!CanJoin(all[i],out p))continue;float d=(p-me.C.P).sqrMagnitude;if(d<bd){bd=d;offer=all[i].Id;offerHeat=all[i].Heat;}}}
    if(offer!=0&&was==0)offerSay=0f;}
   if(offer==0)return;if((offerSay-=dt)<=0f){offerSay=9f;HudSay(byPad&&Pads.Cross?"A police chase right here. Right on the pad: join it":"A police chase right here. J: join the chase",0);}if(ask){ushort id=offer;offer=0;Join(id,offerHeat);}}

  void Join(ushort id,int heat){Vector3 p;Quaternion q;VehicleInfo cop=PoliceCar(6);if(cop==null||me.Duty||!CarAt(id,out p,out q))return;ref Vehicle v=ref VehicleManager.instance.m_vehicles.m_buffer[id];VehicleInfo info=v.Info;if(info==null||info.m_generatedInfo==null)return;Color paint=info.m_color0;try{paint=info.m_vehicleAI.GetColor(id,ref v,InfoManager.InfoMode.None,InfoManager.SubInfoMode.Default);}catch(Exception){}
   Vector3 f=q*Vector3.forward,speed=Vector3.ClampMagnitude(v.GetSmoothVelocity(id),40f);f.y=0f;if(!(f.sqrMagnitude>.01f)||!RmMath.Ok(speed))return;f.Normalize();float at;RmLine way=FleeWay(p,f,out at);if(way==null){Popup("TOO LATE",1.2f,HudPlain);return;}
   // the player's own car is remembered, and out they come in one of the police's
   dutyInfo=me.Info;dutyHurt=me.C.Damage;dutyMeter=me.C.Meter;dutyTank=me.C.Tank;dutyBlown=me.C.Blown;Seat(cop,new RmBuild{Model=cop.name,Glow=2},true);RmSpec z=SpecOf(cop,true,null);z.Top=RmMore.On(Mo.CopCars)?z.Top*1.06f:Mathf.Max(z.Top*1.06f,Stock(dutyInfo,false).Top);z.Accel*=1.12f;z.Shots=3;z.Trail=me.C.S.Trail;me.C.S=z;me.C.Shots=3;
   RmHooks.Hidden[id]=true; /* (at once: the other one stands in its place; let go with the vehicle, RmHooks.Released) */SimulationManager.instance.AddAction(delegate{try{Pursuits.HandOver(id);}catch(Exception ex){Debug.LogWarning("[RaceLab] Racer mode, taking over a chase: "+ex);}finally{if((VehicleManager.instance.m_vehicles.m_buffer[id].m_flags&Vehicle.Flags.Created)!=0)RmHooks.Hidden[id]=false;}});
   Ride r=Make(info,paint,p+Vector3.up*.1f,Mathf.Atan2(f.x,f.z),"The suspect",null);r.Tag="suspect";r.B=new RmBuild{Model=info.name,Glow=2};r.C.S.Top=Mathf.Min(r.C.S.Top,z.Top*.93f);r.C.V=speed;r.Talent=.55f;r.Pilot=new RmPilot(r.C,rnd.Next(),.55f);r.Pilot.Be(RmNature.Of("suspect "+id),.55f);r.Pilot.Take(way);r.Pilot.Hint=way.Piece(at);suspect=r;
   r.Law.Least=2;r.Law.Begin();r.Law.Met=true;r.SendAt=5f;dutyHeat=Math.Max(1,heat);dutyFor=dutyLook=dutyOver=fleeAt=0f;dutyDone=false;dutySees=true;Popup("STOP THE SUSPECT!",2.6f,PoliceBlue,true);HudSay(byPad&&Pads.Cross?"Ram him or box him in until he stops. Right on the pad: back to your own car":"Ram him or box him in until he stops. J: back to your own car",0);}

  // Another car under the player, at the same place and speed.
  void Seat(VehicleInfo v,RmBuild b,bool duty){Ride old=me;Vector3 vel=old.C.V;Ride r=Make(v,Own(v),old.C.P+Vector3.up*.1f,old.C.Yaw,PlayerName,null,false,b);r.Duty=duty;r.C.V=RmMath.Ok(vel)?vel:Vector3.zero;r.Law=old.Law;r.Drawn=old.Drawn;r.Turned=old.Turned;me=r;Drop(old);rides.Remove(r);rides.Insert(0,r);city.Player=r.C;}

  // Streets to run away by, from where a car is and the way it goes; at: how far along the first one it is.
  RmLine FleeWay(Vector3 p,Vector3 f,out float at){at=0f;int from;RmGraph.Edge on;if(!graph.Street(p,city.Road,out from,out on))return null;Vector3 d=graph.P[on.To]-graph.P[from];if(d.x*f.x+d.z*f.z<0f){int to=on.To;bool got=false;foreach(RmGraph.Edge e in graph.Out[to])if(e.Seg==on.Seg&&e.To==from){on=e;got=true;break;}if(!got)return null;from=to;}
   RmLine l=RmLine.Start(RmDuty.Away(graph,on,5000f,rnd),city.Road,RmHooks.Side,null,null,RoadBed);if(l==null)return null;int b=0;float bd=1e18f;for(int i=0;i<l.N&&l.S[i]<on.Len+60f;i++){float x=(l.C[i]-p).sqrMagnitude;if(x<bd){bd=x;b=i;}}at=l.S[b];return l;}

  void Duty(float dt,bool ask){Ride r=suspect;if(!me.Duty){ /* (another car was chosen in the garage: they are out of it) */if(r!=null&&!r.Law.Caught)r.Gone=true;suspect=null;dutyRest=20f;return;}
   if(ask||r==null||!rides.Contains(r)){DutyEnd("BACK IN YOUR OWN CAR");return;}
   dutyFor+=dt;RmPilot p=r.Pilot;if(p!=null&&p.L!=null){dutyClock.Reset();dutyClock.Start();while(p.L.Work()&&dutyClock.Elapsed.TotalMilliseconds<.8){}if((fleeAt-=dt)<=0f&&p.Along>p.L.Length-170f&&!r.Law.Caught){fleeAt=1f;float at;Vector3 f=r.C.Speed>3f?r.C.V:r.C.Forward;RmLine l=FleeWay(r.C.P,f,out at);if(l!=null&&l.Length-at>p.L.Length-p.Along+20f){p.Take(l);p.Hint=l.Piece(at);}}} /* (each one is work, and starts him anew: not more often than it must, and only for a longer way) */
   float far=(r.C.P-me.C.P).magnitude;if((dutyLook-=dt)<=0f){dutyLook=.3f;dutySees=far<15f||far<125f&&city.Sees(me.C.P+Vector3.up*1.25f,r.C.P+Vector3.up);}
   if(r.Law.Caught){if(!dutyDone){dutyDone=true;dutyOver=5f;int pay=RmStakes.Duty(dutyHeat,dutyFor);Shop.Pay(pay);cashDirty=true;Popup("SUSPECT CAUGHT",3f,new Color(.5f,1f,.5f),true);Popup("+"+GarageBench.Money(pay)+" FROM THE POLICE",3f,HudGold);SimulationManager.instance.AddAction(delegate{Pursuits.HandedOver(true);});Did(RmDeed.CityChase,pay);}if((dutyOver-=dt)<=0f)DutyEnd("BACK IN YOUR OWN CAR");return;}
   if(!r.Law.Chased||dutyFor>RmDuty.Longest||far>RmDuty.Lost){SimulationManager.instance.AddAction(delegate{Pursuits.HandedOver(false);});DutyEnd("THE SUSPECT GOT AWAY");}}
  // Whatever ended it: back into the player's own car, as it was. Never throws them out of a car they can't get back.
  void DutyEnd(string say){Ride r=suspect;suspect=null;dutyRest=20f;if(r!=null&&!r.Law.Caught){r.Law.Clear(0f);r.Gone=true;}if(me==null||!me.Duty)return;VehicleInfo v=dutyInfo!=null?dutyInfo:Chosen();if(v==null){me.Duty=false;return;}Seat(v,Shop.For(v.name),false);me.C.Damage=dutyHurt;me.C.Meter=dutyMeter;me.C.Tank=Mathf.Min(dutyTank,me.C.Full);me.C.Blown=dutyBlown;if(say!=null)Popup(say,2f,HudPlain);}
  // A race can't begin with the police behind the player (that would be a way out without paying); it does begin in their own car.
  bool NoRaceNow(){if(me==null)return false;if(me.Duty)DutyEnd(null);if(me.Law.Chased){if(phase==Phase.Done){ToRoam();HudSay("Get out of their sight first. Then start the race at its flare or from the menu",0);} /* (from the results: they would hold the car while the police close in) */Popup("LOSE THE POLICE FIRST",2f,PoliceBlue);return true;}PoundSwap();return false;}
 }
}
