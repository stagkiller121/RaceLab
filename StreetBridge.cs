using System;
using System.IO;
using System.Text;
using UnityEngine;
namespace CitiesStreetRacing {
 // Test bridge (2026-10-30): commands from a text file so tests do not depend on mouse input.
 // <the game's user folder, Plat.Data>/StreetRacing.command, one per line:
 //   city                      camera over the middle of the built-up area
 //   camera X Z [SIZE]         camera to a point (size = zoom distance)
 //   meet [TRACK]              start a race meet (on a route id, or near the camera)
 //   go                        camera to the first race, meet or chase
 //   route X1 Z1 X2 Z2 ...     save a circuit route: green flag at the first point, checkpoints after it
 //   speed N                   simulation speed 1-3 (0 pauses)
 //   panel [off] / tab N / director [off]   the Street Racing panel (and its tab), the TV director camera
 // StreetRacing.status is rewritten every second.
 public sealed class StreetBridge:MonoBehaviour {
  static readonly string dir=Path.GetDirectoryName(Plat.Data("x"));
  static readonly string commandFile=Path.Combine(dir,"StreetRacing.command"),statusFile=Path.Combine(dir,"StreetRacing.status");
  float nextPoll,nextStatus;
  void Update(){if(!Street.Active)return;float now=Time.realtimeSinceStartup;
   if(now>=nextPoll){nextPoll=now+.5f;try{if(File.Exists(commandFile)){string[] lines=File.ReadAllLines(commandFile);File.Delete(commandFile);foreach(string l in lines)Run(l.Trim());}}catch(Exception ex){Debug.LogWarning("[StreetRacing] Bridge: "+ex.Message);}}
   if(now>=nextStatus){nextStatus=now+1f;try{File.WriteAllText(statusFile,Status());}catch(Exception){}}}
  static float F(string s){return float.Parse(s,System.Globalization.CultureInfo.InvariantCulture);}
  static void Camera(Vector3 at,float size){CameraController c=ToolsModifierControl.cameraController;if(c==null)return;at.y=TerrainManager.instance.SampleRawHeightSmooth(at);c.m_targetPosition=at;c.m_currentPosition=at;c.m_targetSize=size;c.m_currentSize=size;c.m_targetAngle=new Vector2(c.m_targetAngle.x,55f);c.m_currentAngle=c.m_targetAngle;}
  void Run(string line){if(line.Length==0)return;string[] p=line.Split(' ');Debug.Log("[StreetRacing] Bridge command: "+line);
   switch(p[0]){
    case "city":{Building[] b=BuildingManager.instance.m_buildings.m_buffer;Vector3 sum=Vector3.zero;int n=0;for(int i=1;i<b.Length;i++)if((b[i].m_flags&Building.Flags.Created)!=0&&b[i].Info!=null&&b[i].Info.m_class.m_service==ItemClass.Service.Residential){sum+=b[i].m_position;n++;}if(n>0)Camera(sum/n,p.Length>1?F(p[1]):700f);break;}
    case "camera":Camera(new Vector3(F(p[1]),0,F(p[2])),p.Length>3?F(p[3]):500f);break;
    case "meet":if(p.Length>1){int id=int.Parse(p[1]);SimulationManager.instance.AddAction(delegate{Meetups.StartAt(id);});}else SimulationManager.instance.AddAction(Meetups.Demo);break;
    case "meetany":SimulationManager.instance.AddAction(Meetups.Anywhere);break;
    case "test":{Meetups.ChaseStart=false;int id=int.Parse(p[1]),n=p.Length>2?int.Parse(p[2]):4;bool any=p.Length>3&&p[3]=="random",pol=p.Length>4&&p[4]=="police";bool gen=!pol;SimulationManager.instance.AddAction(delegate{Meetups.StartTest(id,n,any,pol,gen);});break;}
    case "picker":GarageWindow.Open=p.Length<2||p[1]!="off";break;
    case "panel":StreetControls.Open=p.Length<2||p[1]!="off";break;
    case "tab":StreetControls.RequestTab=int.Parse(p[1]);StreetControls.Open=true;break;
    case "director":RaceShow.Director=p.Length<2||p[1]!="off";break;
    case "chase":{int id=int.Parse(p[1]),n=p.Length>2?int.Parse(p[2]):4,heat=p.Length>3?int.Parse(p[3]):2,units=p.Length>4?int.Parse(p[4]):2;bool gen=!(p.Length>5&&p[5]=="traffic"); // police on their tail from the start (v10): chase <route> <racers> <heat> <units> [traffic]
     Meetups.ChaseStart=true;Meetups.ChaseHeat=heat;Meetups.ChaseUnits=units;RaceEditor.PoliceView=true;SimulationManager.instance.AddAction(delegate{Meetups.StartTest(id,n,false,true,gen);});break;}
    case "editor":case "maker":RaceEditor.Open=p.Length<2||p[1]!="off";break; // the Race maker
    // (tab N: 0 Live, 1 Racing, 2 Style, 3 Police, 4 League)
    // autotest N [R]: a radius-race track around the middle of the city (made once), then a test race with N random cars
    case "autotest":{int n=p.Length>1?int.Parse(p[1]):5;float r=p.Length>2?F(p[2]):450f;Building[] b=BuildingManager.instance.m_buildings.m_buffer;Vector3 sum=Vector3.zero;int k=0;for(int i=1;i<b.Length;i++)if((b[i].m_flags&Building.Flags.Created)!=0&&b[i].Info!=null&&b[i].Info.m_class.m_service==ItemClass.Service.Residential){sum+=b[i].m_position;k++;}
     Vector3 c=k>0?sum/k:Vector3.zero;Track t=null;foreach(Track x in Tracks.All)if(x.Kind==TrackKind.Radius&&x.Name=="Bridge test"){t=x;break;}
     if(t==null){t=new Track{Kind=TrackKind.Radius,Center=c,Radius=r,Name="Bridge test",Laps=2};Tracks.Add(t);}
     Camera(t.Center,Mathf.Max(400f,t.Radius*1.3f));int id=t.Id;SimulationManager.instance.AddAction(delegate{Meetups.StartTest(id,n,true,false);});SimulationManager.instance.SimulationPaused=false;break;}
    case "go":SimulationManager.instance.AddAction(Street.FollowNext);break;
    // format <Race|Duel|...|off> [rolling]: the format of the next heats (test races too); stoplight: look for a stoplight drag now
    case "format":{if(p.Length<2||p[1]=="off"){Meetups.ForceFormat=-1;Meetups.ForceRolling=false;break;}try{Meetups.ForceFormat=(int)(HeatFormat)Enum.Parse(typeof(HeatFormat),p[1],true);Meetups.ForceRolling=p.Length>2&&p[2]=="rolling";}catch(Exception){Debug.LogWarning("[StreetRacing] Bridge: no format "+p[1]);}break;}
    case "run":SimulationManager.instance.AddAction(Street.RunNow);break; // a police chase run now (v16)
    // dent <vehicle|0 followed> <speed m/s> <front|rear|left|right|roof>: a hit on a car, to look at (v16)
    case "dent":{ushort id=(ushort)int.Parse(p[1]);if(id==0)id=ActionCamera.Following;float sp=p.Length>2?F(p[2]):12f;string side=p.Length>3?p[3]:"front";ref Vehicle dv=ref VehicleManager.instance.m_vehicles.m_buffer[id];if(id==0||dv.Info==null)break;Vector3 sz=dv.Info.m_generatedInfo.m_size;
     Vector3 at=side=="front"?new Vector3(.2f*sz.x,.5f,sz.z*.5f):side=="rear"?new Vector3(-.2f*sz.x,.5f,-sz.z*.5f):side=="left"?new Vector3(-sz.x*.5f,.5f,0f):side=="right"?new Vector3(sz.x*.5f,.5f,0f):new Vector3(0f,sz.y,0f);Vector3 n=side=="front"?Vector3.back:side=="rear"?Vector3.forward:side=="left"?Vector3.right:side=="right"?Vector3.left:Vector3.down;Crumple.Local(id,at,n,sp);break;}
    case "stoplight":SimulationManager.instance.AddAction(Street.StoplightNow);break;
    case "speed":{int s=int.Parse(p[1]);if(s<=0)SimulationManager.instance.SimulationPaused=true;else{SimulationManager.instance.SimulationPaused=false;SimulationManager.instance.SelectedSimulationSpeed=Math.Min(3,s);}break;}
    case "route":{Track t=new Track{Kind=TrackKind.Circuit};Vector3 at,dir;float half;ushort seg;
     for(int i=1;i+1<p.Length;i+=2){Vector3 raw=new Vector3(F(p[i]),0,F(p[i+1]));if(!Tracks.Snap(raw,200f,out at,out dir,out half,out seg))continue;if(t.Meet==Vector3.zero)t.Meet=at;else t.Points.Add(at);}
     if(t.Points.Count>=2){Tracks.Add(t);Debug.Log("[StreetRacing] Bridge route "+t.Id+" with "+t.Points.Count+" checkpoints");}break;}
   }}
  static string Status(){StringBuilder sb=new StringBuilder();CameraController c=ToolsModifierControl.cameraController;
   sb.Append(DateTime.Now.ToString("HH:mm:ss")).Append(" camera=").Append(c!=null?c.m_currentPosition.ToString("F0"):"?").Append(" paused=").Append(SimulationManager.instance.SimulationPaused).Append(" hour=").Append(SimulationManager.instance.m_currentDayTimeHour.ToString("F1")).Append('\n');
   sb.Append("meets=").Append(Meetups.Count).Append(" total=").Append(Meetups.Total).Append(" races=").Append(Street.Count).Append(" finished=").Append(Street.Finished).Append(" pursuits=").Append(Pursuits.Count).Append(" arrests=").Append(Pursuits.Arrests).Append(" escapes=").Append(Pursuits.Escapes).Append('\n');
   sb.Append("crashes traffic=").Append(Street.TrafficCrashes).Append(" solo=").Append(Street.SoloCrashes).Append(" drifts=").Append(Street.Drifts).Append(" nitro=").Append(Street.NitroShots).Append(" blocks=").Append(Pursuits.Blocks).Append(" dodged=").Append(Street.AvoidedBlocks).Append(" joined=").Append(Pursuits.Joined).Append(" shoves=").Append(Pursuits.Shoves).Append(" pits=").Append(Pursuits.Pits).Append(" chopperDrops=").Append(Pursuits.ChopperDrops).Append(" choppers=").Append(Pursuits.Choppers.Length).Append(" spikeHits=").Append(Pursuits.SpikeHits).Append('\n');
   sb.Append("engine driving=").Append(RaceEngine.Driving).Append(" steps=").Append(RaceEngine.Steps).Append(" jumps=").Append(RaceEngine.Jumps).Append(" landings=").Append(RaceEngine.Landings).Append(" bumps=").Append(RaceEngine.Bumps).Append(" kerbs=").Append(RaceEngine.WallHits).Append(" recoveries=").Append(RaceEngine.Recoveries).Append(" gaps=").Append(RaceEngine.Gaps).Append(" waits=").Append(RaceEngine.Waits).Append('\n');
   sb.Append("v7 stoplight=").Append(Street.StoplightDrags).Append(" cams=").Append(RaceEngine.CameraFlashes).Append(" handbrakes=").Append(RaceEngine.Handbrakes).Append(" air=").Append(RaceEngine.BigAirs).Append(" spiked=").Append(RaceEngine.SpikeFlats).Append(" worn=").Append(RaceEngine.RoadWorn).Append(" scattered=").Append(Meetups.Scattered).Append(" contests=").Append(Meetups.Contests).Append(" format=").Append(Meetups.ForceFormat).Append('\n');
   sb.Append("wrecks reported=").Append(Accidents.Reported).Append(" cleared=").Append(Accidents.Cleared).Append(" trucks=").Append(Accidents.TrucksSent).Append(" routes=").Append(Tracks.All.Length).Append('\n');
   foreach(Standing s in Street.Standings)sb.Append("standing car=").Append(s.Car).Append(" place=").Append(s.Place).Append(" lap=").Append(s.Lap).Append('/').Append(s.Laps).Append(s.Finished?" finished":"").Append(" at ").Append(RaceEngine.Progress(s.Car).ToString("F0")).Append(" m ").Append(RaceEngine.Describe(s.Car)).Append('\n');
   {RunView run=Street.RunView;if(run!=null){foreach(RunCar rc in run.Cars)sb.Append("run car=").Append(rc.Car).Append(rc.Hunted?" heat="+rc.Heat+" units="+rc.Units+(rc.Seen?" seen":rc.Inbound?" inbound":" searching="+rc.Searching.ToString("F1")+"/"+rc.Evade.ToString("F0")):" not hunted yet").Append(" ran=").Append(rc.Metres.ToString("F0")).Append(" m way=").Append(rc.Wing).Append('\n');
     foreach(RunCar rc in run.Out)sb.Append("run out car=").Append(rc.Car).Append(' ').Append(rc.Status).Append(" after=").Append(rc.Seconds.ToString("F0")).Append(" s heat=").Append(rc.Heat).Append(" rep=").Append(rc.Rep).Append(" cash=").Append(rc.Cash).Append('\n');}} // v17: a police chase run (its cars have no race standing)
   sb.Append(Meetups.Status).Append('\n').Append(Street.Status).Append('\n').Append(Pursuits.Status).Append('\n');foreach(string l in Pursuits.ChaseLines)sb.Append(l).Append('\n');
   return sb.ToString();}
 }
}
