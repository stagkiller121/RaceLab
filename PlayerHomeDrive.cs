using System;
using UnityEngine;
namespace CitiesStreetRacing {
 // v22: the player gets out and the car is still there (user: "when I leave, let the car stay where it is and drive to the
 // player's home by itself like any other car; when I enter, let me drive from where it is right now"). It is one of the
 // game's own cars with the player's citizen at the wheel, made as ResidentAI makes one: the game drives it, parks it at the
 // home and lets them walk in, also with TM:PE and its parking (which looks for a place itself and gives up cleanly).
 // Whatever goes wrong, both are at home: the car is then put by the kerb there.
 // Never Street.Reserve it: reserved cars are kept from parking and arriving (StreetRuntime.cs).
 public sealed partial class PlayerLife {
  enum GoHow {NoWay,Sent,Parked,Near,Home,None}
  const float GoMost=900f;                       // so many seconds of the city's time for the way, then it is brought home (a jam that never clears)
  static volatile ushort goCar;static float goFor;static VehicleInfo goInfo; // the car on its way home
  public static bool IsHomeCar(ushort id){return id!=0&&id==goCar;} // (any thread)
  static void GoUnload(){goCar=0;goInfo=null;goFor=0f;placed=false;ushort w=wornCar;wornCar=0;wornBuild=null;if(w!=0)CarSkin.Wear(w,null,ridePaint);}

  // ================================================================== the main thread
  internal static bool placed;                   // the next start of racer mode has a place of its own
  internal static bool Under;                    // (of the last CarSpot: it is in a tunnel)
  static ushort wornCar;static RmBuild wornBuild;
  // Racer mode ends: the car stays where the player left it and drives home.
  internal static void Left(Vector3 at,float yaw,bool below,VehicleInfo car,RmBuild build,Color paint){if(View==null)return;if(!Drives(car)){Say("Your car is at home.",Ui.Info);return;}
   ride=car;ridePaint=paint;wornBuild=build;Quaternion q=RmMath.Axis(Vector3.up,yaw);SimulationManager.instance.AddAction(delegate{SendHome(at,q,below,car);});}
  // Nowhere to put it.
  internal static void LeftNowhere(){if(View==null)return;Say("There is no way home by road from there. Your car was brought home.",Ui.Info);VehicleInfo car=ride;SimulationManager.instance.AddAction(delegate{if(rec!=null&&Alive(rec.Citizen)&&car!=null)Kerb(rec.Citizen,car);});}
  static bool Drives(VehicleInfo v){return v!=null&&v.m_vehicleAI is PassengerCarAI&&v.m_vehicleType==VehicleInfo.VehicleType.Car;}
  // Where the player's car is in the city just now, on the way or parked. False: another car than `want`, or nowhere. car, parked: theirs, whichever it is.
  internal static bool CarSpot(VehicleInfo want,out Vector3 at,out float yaw,out ushort car,out ushort parked){at=Vector3.zero;yaw=0f;car=parked=0;Under=false;CimView w=View;if(w==null||w.Id==0||!Alive(w.Id))return false;ref Citizen c=ref CitizenManager.instance.m_citizens.m_buffer[w.Id];VehicleManager vm=VehicleManager.instance;ushort v=c.m_vehicle,p=c.m_parkedVehicle;bool found=false;Quaternion q=Quaternion.identity;
   if(v!=0){ref Vehicle d=ref vm.m_vehicles.m_buffer[v];VehicleInfo i=d.Info;if(i!=null&&i.m_vehicleAI is PassengerCarAI&&i.m_vehicleAI.GetOwnerID(v,ref d).Citizen==w.Id){car=v;if(i==want){Vehicle.Frame f=d.GetLastFrameData();at=f.m_position;q=f.m_rotation;Under=(d.m_flags&Vehicle.Flags.Underground)!=0;found=true;}}}
   if(p!=0){parked=p;if(!found&&vm.m_parkedVehicles.m_buffer[p].Info==want){at=vm.m_parkedVehicles.m_buffer[p].m_position;q=vm.m_parkedVehicles.m_buffer[p].m_rotation;found=true;}}
   if(!found)return false;Vector3 a=q*Vector3.forward;yaw=Mathf.Atan2(a.x,a.z);return RmMath.Ok(at)&&RmMath.Ok(yaw);}
  // Racer mode has it now: there is never a second one of it in the streets.
  internal static void Fetched(ushort car,ushort parked){startUp=false;if(car!=0)RmHooks.Hidden[car]=true;if(parked!=0)RmHooks.HiddenParked[parked]=true;SimulationManager.instance.AddAction(delegate{try{if(rec!=null&&Alive(rec.Citizen))Board0(rec.Citizen);}finally{if(car!=0)RmHooks.Hidden[car]=false;if(parked!=0)RmHooks.HiddenParked[parked]=false;}});}
  // Every frame: its wrap and numbers go with it (CarSkin draws them).
  static void WearStep(){ushort now=goCar;if(now==wornCar)return;ushort was=wornCar;wornCar=now;if(was!=0)CarSkin.Wear(was,null,ridePaint);if(now!=0&&wornBuild!=null)CarSkin.Wear(now,wornBuild,ridePaint);}
  static void GoHeard(CimTold t){string n=View!=null?View.Name:"Your citizen";switch((GoHow)t.Level){case GoHow.Sent:Say(n+" drives the car home.",Ui.Info);break;case GoHow.Parked:Say("Your car is parked at home.",Ui.Good);break;case GoHow.Near:Say("Your car is parked near home.",Ui.Good);break;case GoHow.Home:Say("Your car is at home.",Ui.Info);break;case GoHow.NoWay:Say("There is no way home by road from there. Your car was brought home.",Ui.Info);break;}}

  // ================================================================== the simulation's thread
  static void Tell(GoHow h){if(h!=GoHow.None)Tell(new CimTold{Deal=CimDeal.Car,Level=(int)h});}
  // At home, without a car or anything else on the way.
  static void Board0(uint id){CitizenManager cm=CitizenManager.instance;VehicleManager vm=VehicleManager.instance;ref Citizen c=ref cm.m_citizens.m_buffer[id];ushort v=c.m_vehicle;trip=null; /* (they are with the player: a meet they were at counts them out by itself) */
   if(v!=0){VehicleInfo i=vm.m_vehicles.m_buffer[v].Info;bool own=i!=null&&i.m_vehicleAI is PassengerCarAI&&i.m_vehicleAI.GetOwnerID(v,ref vm.m_vehicles.m_buffer[v]).Citizen==id;c.SetVehicle(id,0,0u);if(own)vm.ReleaseVehicle(v);}
   if(c.m_instance!=0)cm.ReleaseCitizenInstance(c.m_instance);if(c.m_parkedVehicle!=0)c.SetParkedVehicle(id,0);if(c.m_visitBuilding!=0)c.SetVisitplace(id,0,0u);if(!c.Arrested)c.CurrentLocation=Citizen.Location.Home;goCar=0;}
  static void SendHome(Vector3 at,Quaternion rot,bool below,VehicleInfo car){if(rec==null||!Alive(rec.Citizen))return;
   uint id=rec.Citizen;CitizenManager cm=CitizenManager.instance;VehicleManager vm=VehicleManager.instance;SimulationManager sm=SimulationManager.instance;Board0(id);goInfo=car;goFor=0f;ref Citizen c=ref cm.m_citizens.m_buffer[id];if(c.Arrested||!Home(rec.Home)||c.m_homeBuilding!=rec.Home){Tell(GoHow.Home);return;}
   CitizenInfo look=c.GetCitizenInfo(id);ushort v,inst;if(look==null||!vm.CreateVehicle(out v,ref sm.m_randomizer,car,at,TransferManager.TransferReason.None,false,false)){Kerb(id,car);Tell(GoHow.Home);return;}
   ref Vehicle q=ref vm.m_vehicles.m_buffer[v];Vehicle.Frame f=new Vehicle.Frame(at,rot);f.m_underground=below;q.m_frame0=q.m_frame1=q.m_frame2=q.m_frame3=f;car.m_vehicleAI.FrameDataUpdated(v,ref q,ref f);
   q.m_targetPos0=q.m_targetPos1=q.m_targetPos2=q.m_targetPos3=new Vector4(at.x,at.y,at.z,2f);q.m_transferSize=(ushort)(id&0xFFFF);if(below)q.m_flags|=Vehicle.Flags.Underground; /* (the way is looked for in tunnels only with this) */
   if(!cm.CreateCitizenInstance(out inst,ref sm.m_randomizer,look,id)){vm.ReleaseVehicle(v);Kerb(id,car);Tell(GoHow.Home);return;}
   c.SetVehicle(id,v,0u);c.CurrentLocation=Citizen.Location.Moving;look.m_citizenAI.SetTarget(inst,ref cm.m_instances.m_buffer[inst],rec.Home,false); /* (the driver first: the car asks them where to) */
   if((q.m_flags&Vehicle.Flags.WaitingPath)==0||c.m_vehicle!=v){Board0(id);if((q.m_flags&Vehicle.Flags.Created)!=0&&q.Info==car&&(q.m_flags&Vehicle.Flags.Spawned)==0)vm.ReleaseVehicle(v);Kerb(id,car);Tell(GoHow.NoWay);return;}
   q.Spawn(v);goCar=v;rideNow=v;Tell(GoHow.Sent);}
  // Twice a second: is it there yet?
  static void GoStep(float dt){ushort v=goCar;if(v==0)return;if(rec==null||!Alive(rec.Citizen)){goCar=0;return;}uint id=rec.Citizen;ref Citizen c=ref CitizenManager.instance.m_citizens.m_buffer[id];
   if(c.m_vehicle==v){goFor+=dt;if(goFor<GoMost||Pursuits.IsSuspect(v))return;Board0(id);Kerb(id,goInfo);Tell(GoHow.Home);return;}
   goCar=0;if(c.m_parkedVehicle!=0){Vector3 d=VehicleManager.instance.m_parkedVehicles.m_buffer[c.m_parkedVehicle].m_position-rec.HomeAt;Tell(d.x*d.x+d.z*d.z<150f*150f?GoHow.Parked:GoHow.Near);return;}
   if(c.m_vehicle==0)Kerb(id,goInfo);Tell(GoHow.Home);}
  // Without the drive: by the kerb before the home, where the game finds a place for it (none within 16 m: it is only not seen).
  static void Kerb(uint id,VehicleInfo car){try{ref Citizen c=ref CitizenManager.instance.m_citizens.m_buffer[id];if(!Drives(car)||!Home(rec.Home)||c.m_parkedVehicle!=0||c.m_vehicle!=0)return;VehicleManager vm=VehicleManager.instance;ref Building b=ref BuildingManager.instance.m_buildings.m_buffer[rec.Home];ushort p;
    if(!vm.CreateParkedVehicle(out p,ref SimulationManager.instance.m_randomizer,car,b.CalculateSidewalkPosition(),RmMath.Axis(Vector3.up,b.m_angle),id))return;c.SetParkedVehicle(id,p);vm.m_parkedVehicles.m_buffer[p].m_flags&=65527; /* (no longer "being parked": it isn't drawn while it is) */car.m_vehicleAI.UpdateParkedVehicle(p,ref vm.m_parkedVehicles.m_buffer[p]);parkedNow=c.m_parkedVehicle;}
   catch(Exception ex){if(errors++<5)Debug.LogWarning("[RaceLab] The player's car at home: "+ex.Message);}}
 }

 public sealed partial class RacerMode {
  // v22: starts where the player's car is in the city (off: where the city is being looked at, as before).
  public static bool StartAtCar=true;
  static VehicleInfo lent; // the car the next start is in, when it is not the player's own choice (a test drive)
  // Starts racer mode at a place with this car. False: it can't.
  internal static bool EnterAt(Vector3 door,string model){if(Out||Me==null||Why()!=null)return false;if(!PlayerLife.MayEnter()){PlayerLife.Begin();return false;}VehicleInfo v=string.IsNullOrEmpty(model)?null:PrefabCollection<VehicleInfo>.FindLoaded(model);CameraController c=ToolsModifierControl.cameraController;if(c==null||v==null||v.m_generatedInfo==null)return false;
   Settle(c,door,0f,220f);lent=v;if(Shop.Has(v.name))Model=v.name;PlayerLife.placed=true;try{Toggle();}finally{lent=null;PlayerLife.placed=false;}return On;}
  // The end of the drive: the car stays and drives home (OnLeave_Cim, the city model is still there).
  void LeaveCar(){if(PlayerLife.View==null||me==null||city==null)return;VehicleInfo car=MyOwn;if(car==null||!Shop.Has(car.name)){VehicleInfo own=MyCar();if(own!=null)car=own;} /* (a test drive ends with the player's own car) */if(car!=null&&rules.Slip&&(phase==Phase.Race||phase==Phase.Count)){VehicleInfo left=Spare(car.name);if(left!=null)car=left;} /* (leaving a race for the car loses it: they drive home in another) */if(car==null)return;
   RmBuild b=Shop.For(car.name);Color paint=car==me.Info?PaintOf(me):b.Paint(Own(car),0f);Vector3 p=RmMath.Ok(me.C.P)?me.C.P:safe,at;float yaw;bool below=tunnel;
   if(!city.Snap(p,30f,me.C.Forward,out at,out yaw,below)){below=false;if(!city.Snap(p,30f,me.C.Forward,out at,out yaw)&&!city.Snap(safe,30f,me.C.Forward,out at,out yaw)){PlayerLife.LeftNowhere();return;}}
   Vector3 d=p-at;if(d.x*d.x+d.z*d.z<6f*6f&&Math.Abs(d.y)<2.5f&&me.C.Grounded&&RmMath.Ok(me.C.Yaw)){at=p;yaw=me.C.Yaw;}PlayerLife.Left(at,yaw,below,car,b,paint);}
 }
}
