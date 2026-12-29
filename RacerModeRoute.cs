using System;
using System.Collections.Generic;
using UnityEngine;
namespace CitiesStreetRacing {
 // v28 racer mode: the Race maker's routes with all their options (TrackPlay.cs), and straight from the Race maker onto the grid of one.
 public sealed partial class RmCity {internal readonly List<RmRoad> Humps=new List<RmRoad>();}
 public sealed partial class RacerMode {
  const int RouteClosed=-28; // (the number its closed streets go by: no meet of the city has one below nought)
  static int routeWant;static float routeTill;float routeWait,routeKeep;int routeErrors;bool routeShut;readonly List<GameObject> routeShow=new List<GameObject>();
  void RouteBad(string what,Exception ex){if(routeErrors++<6)Debug.LogError("[RaceLab] Racer mode, a Race maker route ("+what+"): "+ex);}
  // The Race maker's "Drive it". "" : on the way.
  internal static string DriveRoute(Track t){if(t==null)return "That route is gone";if(On)return "You are driving already";string why=Why();if(why!=null)return why;if(Loose)return "The police are after your car: lose them first";
   Vector3 at=t.Kind==TrackKind.Radius?t.Center:t.Meet;float yaw=Mathf.Atan2(t.Facing.x,t.Facing.z);routeWant=t.Id;routeTill=Time.unscaledTime+60f;if(PlayerLife.DriveAt(at,yaw))return "";routeWant=0;return PlayerLife.Ready?"Racer mode couldn't start there":"First make or choose your citizen";}
  void RouteStart(){if(routeWant==0)return;if(Time.unscaledTime>routeTill){routeWant=0;return;}if(phase!=Phase.Roam||(routeWait+=Time.unscaledDeltaTime)<.8f)return;Track t=Tracks.Find(routeWant);routeWant=0;routeWait=0f;RmEvent e=t==null?null:Mine(t);if(e==null){Popup("THE STREETS THERE DON'T ALLOW THIS RACE",3.5f,HudGold);return;}StartRace(e);}
  // On the grid: its streets closed (the one the grid stands on too) and its jumps built.
  void RouteUp(){RouteDown();TrackPlay p=current==null?null:current.Play;if(p==null||raceLine==null||!TrackPlay.OneWay(current.Kind)||!(p.Closed||p.Jumps))return;List<ushort> segs=new List<ushort>();foreach(int k in raceLine.Key){ushort s=(ushort)(k>>8);if(segs.Count==0||segs[segs.Count-1]!=s)segs.Add(s);}
   List<RmRoad> near=new List<RmRoad>();foreach(Ride r in rides)if(r==me||r.Runner>0){near.Clear();city.Roads(r.C.P,20f,near);int j;float t,lat;foreach(RmRoad o in near)if(o.Drive&&o.Seg!=0&&o.Find(r.C.P.x,r.C.P.z,out j,out t,out lat)&&Math.Abs(lat)<o.Half&&!segs.Contains(o.Seg))segs.Add(o.Seg);}
   string name=current.Name;routeShut=true;routeKeep=0f;ProTrack track=ProUp();bool pro=current.Pro;SimulationManager.instance.AddAction(delegate{RoadClosure.CloseStreets(RouteClosed,segs,name,track);if(pro)RoadClosure.Clear(RouteClosed);});if(!p.Jumps)return;
   int lap=raceLine.N;if(current.Loop&&current.Laps>1&&raceLine.Gate!=null&&current.Cp.Length<=raceLine.Gate.Length)lap=Mathf.Min(lap,(int)(raceLine.Gate[current.Cp.Length-1]/RmLine.Step));else if(raceLine.Gate!=null&&raceLine.Gate.Length>0)lap=Mathf.Min(lap,(int)(raceLine.Gate[raceLine.Gate.Length-1]/RmLine.Step));
   Func<int,RmRoad> on=i=>city.Road((ushort)(raceLine.Key[i]>>8));foreach(int i in StreetHumps.On(raceLine.C,14,lap,q=>{RmRoad o=on(q);return o!=null&&o.Ground&&!o.Raised&&!o.Tunnel&&o.Half<15f;},Mathf.Clamp(lap/90,1,6))){RmRoad o=on(i);RaceCourse k=StreetHumps.Piece(raceLine.C,i,o.Kerb>2f?Mathf.Min(o.Kerb,o.Half):o.Half);RmRoad r=k==null?null:StreetHumps.Road(k);if(r==null)continue;city.Humps.Add(r);routeShow.Add(DirtShow.Build(k,false,"RaceLab jump"));}}
  void RouteDown(){if(city!=null)city.Humps.Clear();foreach(GameObject g in routeShow)if(g!=null)Destroy(g);routeShow.Clear();if(!routeShut)return;routeShut=false;SimulationManager.instance.AddAction(delegate{RoadClosure.Open(RouteClosed);});}
  partial void OnRace_Route(){try{RouteUp();}catch(Exception ex){RouteBad("closing its streets",ex);}}
  partial void OnFrame_Route(float dt){try{RouteStart();}catch(Exception ex){routeWant=0;RouteBad("starting it",ex);}}
  // The police when the flag drops, and the streets kept closed while it runs.
  partial void OnRules_Route(float dt){try{if(!routeShut||(routeKeep-=dt)>0f)return;routeKeep=.4f;bool racing=phase==Phase.Race;SimulationManager.instance.AddAction(delegate{RoadClosure.Keep(RouteClosed,racing);});}catch(Exception ex){RouteBad("keeping it closed",ex);}}
  void RouteGo(){TrackPlay p=current==null?null:current.Play;if(p==null||p.Police<=0||!Police||me.Duty||me.Law.Chased||PoliceCar()==null)return;me.Law.Down=0f;me.Law.Begin();me.Law.Level=Math.Max(me.Law.Level,p.Police>1?4:1);if(p.Police>1)me.Law.Heat=Math.Max(me.Law.Heat,90f);Begun(me,"THE POLICE WERE WAITING FOR YOU");}
  partial void OnAway_Route(){try{RouteDown();}catch(Exception ex){RouteBad("opening its streets",ex);}}
  partial void OnLeave_Route(){routeWant=0;RouteDown();}
 }
}
