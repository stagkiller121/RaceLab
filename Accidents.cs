using System;
using System.Collections.Generic;
using UnityEngine;
namespace CitiesStreetRacing {
 // Racer accidents (v6, 2026-10-30, user: "if they come in contact with a car in traffic, have that turn into an
 // accident in which the police come to take care of it and it despawns after the road maintenance comes by"):
 // a wrecked racer is out of its race and its meet; police are sent (the driver is arrested at the wreck), and a
 // road maintenance truck drives out from the nearest depot. When the truck reaches the wreck it clears it (the
 // wreck is removed) and drives back. With no depot in the city the wreck is cleared after 3 minutes.
 sealed class Accident {internal ushort Car,Truck;internal Vector3 At;internal float Since,TruckAt,ArrivedAt;}
 public static class AccidentRules {public const float TruckReach=22f,ClearSeconds=6f,NoTruckSeconds=180f,RetryTruck=20f;}
 public static class Accidents {
  static readonly Few<Accident> jobs=new Few<Accident>();static float clock;
  public static volatile int Reported,Cleared,TrucksSent;
  // A car that just became a wreck (racer, suspect, or traffic it hit); police are called for racers.
  internal static void Report(ushort car,bool callPolice){if(car==0||!RoadDrama.CrashEngine.Owns(car))return;foreach(Accident a in jobs)if(a.Car==car)return;
   Vector3 at=VehicleManager.instance.m_vehicles.m_buffer[car].GetLastFramePosition();jobs.Add(new Accident{Car=car,At=at,Since=clock});Reported++;
   if(callPolice&&!Pursuits.IsSuspect(car)){Pursuits.Quiet=true;try{Pursuits.BeginStreet(car);}finally{Pursuits.Quiet=false;}StreetNews.Post(StreetNews.Police,"Officers responding to a street racing crash "+StreetNews.Place(car)+". Road crews on the way. #crash",car);}}
  internal static bool Clearing(ushort truck){foreach(Accident a in jobs)if(a.Truck==truck)return true;return false;}
  // Every 0.5 s: send trucks, clear wrecks they reach.
  internal static void Tick(float dt){clock+=dt;
   for(int i=jobs.Count-1;i>=0;i--){Accident a=jobs[i];ref Vehicle w=ref VehicleManager.instance.m_vehicles.m_buffer[a.Car];
    if((w.m_flags&Vehicle.Flags.Created)==0||!RoadDrama.CrashEngine.Owns(a.Car)){Done(a);jobs.RemoveAt(i);continue;} // gone already
    if(a.Truck==0&&clock>=a.TruckAt){a.TruckAt=clock+AccidentRules.RetryTruck;a.Truck=SendTruck(a.At);if(a.Truck!=0)TrucksSent++;}
    bool clear=false;
    if(a.Truck!=0){ref Vehicle t=ref VehicleManager.instance.m_vehicles.m_buffer[a.Truck];if((t.m_flags&Vehicle.Flags.Created)==0){a.Truck=0;}
     else{Vector3 d=t.GetLastFramePosition()-a.At;d.y=0;if(a.ArrivedAt==0&&(t.m_flags&Vehicle.Flags.Spawned)!=0&&d.sqrMagnitude<AccidentRules.TruckReach*AccidentRules.TruckReach)a.ArrivedAt=clock;if(a.ArrivedAt>0&&clock-a.ArrivedAt>=AccidentRules.ClearSeconds)clear=true;}}
    if(a.Truck==0&&clock-a.Since>=AccidentRules.NoTruckSeconds)clear=true;
    if(clear){if(Pursuits.IsSuspect(a.Car)&&clock-a.Since<45f)continue; // police are still at it: give the arrest time
     try{VehicleManager.instance.ReleaseVehicle(a.Car);}catch(Exception ex){Debug.LogWarning("[StreetRacing] Clear wreck: "+ex.Message);}Cleared++;Done(a);jobs.RemoveAt(i);}}}
  static void Done(Accident a){if(a.Truck==0)return;ref Vehicle t=ref VehicleManager.instance.m_vehicles.m_buffer[a.Truck];if((t.m_flags&Vehicle.Flags.Created)!=0&&t.Info!=null){try{t.Info.m_vehicleAI.SetTarget(a.Truck,ref t,0);}catch(Exception){}}a.Truck=0;}
  // A maintenance truck from the nearest road maintenance depot, routed to the wreck.
  static ushort SendTruck(Vector3 at){Building[] b=BuildingManager.instance.m_buildings.m_buffer;ushort depot=0;float best=float.MaxValue;
   for(int i=1;i<b.Length;i++){if((b[i].m_flags&(Building.Flags.Created|Building.Flags.Completed))!=(Building.Flags.Created|Building.Flags.Completed)||b[i].Info==null||!(b[i].Info.m_buildingAI is MaintenanceDepotAI))continue;float d=(b[i].m_position-at).sqrMagnitude;if(d<best){best=d;depot=(ushort)i;}}
   if(depot==0)return 0;BuildingInfo info=b[depot].Info;VehicleInfo truck=VehicleManager.instance.GetRandomVehicleInfo(ref SimulationManager.instance.m_randomizer,info.m_class.m_service,info.m_class.m_subService,info.m_class.m_level);if(truck==null)return 0;
   ushort id;if(!VehicleManager.instance.CreateVehicle(out id,ref SimulationManager.instance.m_randomizer,truck,b[depot].m_position,TransferManager.TransferReason.RoadMaintenance,true,false))return 0;
   ref Vehicle v=ref VehicleManager.instance.m_vehicles.m_buffer[id];try{truck.m_vehicleAI.SetSource(id,ref v,depot);v.m_flags&=~Vehicle.Flags.GoingBack;if(!Street.RouteTo(id,at)){VehicleManager.instance.ReleaseVehicle(id);return 0;}}catch(Exception ex){Debug.LogWarning("[StreetRacing] Maintenance truck: "+ex.Message);try{VehicleManager.instance.ReleaseVehicle(id);}catch(Exception){}return 0;}
   return id;}
  internal static void Clear(){jobs.Clear();clock=0;}
 }
}
