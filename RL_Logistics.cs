using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using UnityEngine;
namespace CitiesRaceLab {
 public static class EventLogistics {
  sealed class Departure {internal ushort Building;internal float Until;}
  static readonly CitiesStreetRacing.Shared<uint,Departure> departures=new CitiesStreetRacing.Shared<uint,Departure>();public static volatile int Waiting;
  public static void Install(Harmony h){h.Patch(typeof(RaceEventAI).GetMethod("EndEvent",BindingFlags.Instance|BindingFlags.NonPublic),prefix:new HarmonyMethod(typeof(EventLogistics).GetMethod("EndEvent")));foreach(Type ai in new Type[]{typeof(ResidentAI),typeof(TouristAI)})h.Patch(ai.GetMethod("SimulationStep",new Type[]{typeof(uint),typeof(Citizen).MakeByRefType()}),prefix:new HarmonyMethod(typeof(EventLogistics).GetMethod("CitizenStep")));h.Patch(typeof(CitizenManager).GetMethod("ReleaseCitizen",new Type[]{typeof(uint)}),prefix:new HarmonyMethod(typeof(EventLogistics).GetMethod("Released")));}
  public static void EndEvent(ushort eventID,ref EventData data){if(!RaceOptions.Crowds||data.Info==null||!(data.Info.m_eventAI is MotorRaceAI)||data.m_raceEventData==null||data.m_raceEventData.m_state!=RaceState.Finished)return;ushort routeID=BuildingManager.instance.m_buildings.m_buffer[data.m_building].m_eventRouteIndex;if(routeID==0)return;EventRouteData route=EventManager.instance.m_eventRoutes.m_buffer[routeID];if(route.m_stands==null)return;int count=0;foreach(ushort building in route.m_stands){uint unit=BuildingManager.instance.m_buildings.m_buffer[building].m_citizenUnits;int guard=0;while(unit!=0&&guard++<1024&&count<2048){CitizenUnit u=CitizenManager.instance.m_units.m_buffer[unit];unit=u.m_nextUnit;if((u.m_flags&CitizenUnit.Flags.Visit)==0)continue;for(int i=0;i<5;i++){uint id=u.GetCitizen(i);if(id==0)continue;ref Citizen c=ref CitizenManager.instance.m_citizens.m_buffer[id];if(c.m_visitBuilding!=building||c.CurrentLocation!=Citizen.Location.Visit||c.m_instance!=0||c.m_vehicle!=0||c.Dead||c.Sick)continue;departures[id]=new Departure{Building=building,Until=RaceDirector.Clock+2+(count++%16)*2};}}}Waiting=departures.Count;}
  public static bool CitizenStep(uint __0,ref Citizen __1){CitiesStreetRacing.SimGuard.Look(__0);Departure d;if(!departures.TryGetValue(__0,out d))return true;bool hold=RaceOptions.Crowds&&RaceDirector.Clock<d.Until&&__1.m_visitBuilding==d.Building&&__1.CurrentLocation==Citizen.Location.Visit&&__1.m_vehicle==0&&__1.m_instance==0&&!__1.Dead&&!__1.Sick&&BuildingManager.instance.m_buildings.m_buffer[d.Building].m_fireIntensity==0&&(BuildingManager.instance.m_buildings.m_buffer[d.Building].m_flags&Building.Flags.Collapsed)==0;if(!hold)Released(__0);return !hold;}
  public static void Released(uint __0){departures.Remove(__0);Waiting=departures.Count;}
  internal static void Clear(){departures.Clear();Waiting=0;}
 }
}
