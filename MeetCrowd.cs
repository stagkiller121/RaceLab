using System;
using System.Collections.Generic;
using UnityEngine;
namespace CitiesStreetRacing {
 // Real people at an illegal race meet (v12, 2026-10-31; user: "make sure that the race meeting uses real people that walk
 // to the radius of the meeting and if there are over 20 people there, that's when the cars come and cars will be
 // randomly chosen to race"). A meet starts with nobody there. Residents of the homes round it - young adults and adults,
 // at home, not arrested - step out of their own front doors (ResidentAI.SetSource) and walk over on the game's footpaths
 // (PedestrianRoutes: the citizen's own path-finding) to a place by the road round the start line, where they stand and
 // watch. More are called in, from further out, while the crowd is short. Once more than PeopleNeeded are there the cars
 // are called (Meetups). When the meet ends the game walks them home (ResidentAI.SetTarget: their home); broken up by a
 // patrol, they hurry. Someone who can't get there in two minutes goes home instead and doesn't count.
 sealed class Goer {internal uint Citizen;internal ushort Instance,Home;internal int Meet;internal Vector3 Stand,Face;internal bool There;internal float Called,Patience=MeetCrowd.GiveUp;internal ushort From;internal bool Fan,Put;} // From: the building they came out of, when it is not their home
 public static class MeetCrowd {
  public static volatile bool RealPeople=true;public static volatile int PeopleNeeded=20,Calls,Arrivals,Homeward,GaveUp; // panel; counts
  public const float CallMin=120f,CallMax=1600f,GiveUp=120f,WalkStep=.9f,HurryStep=1.6f;
  static readonly ById<Goer> goers=new ById<Goer>(); // by citizen instance (simulation thread)
  static float clock;
  internal static void Tick(float dt){clock+=dt;}
  // Who is there for this meet, and who is on the way.
  internal static int There(int meet){int n=0;foreach(Goer g in goers.Values)if(g.Meet==meet&&g.There)n++;return n;}
  internal static int Coming(int meet){int n=0;foreach(Goer g in goers.Values)if(g.Meet==meet&&!g.There)n++;return n;}
  // Up to `want` people from the homes between CallMin and `radius` from the meet, called to a place by its road (the
  // start line at `line`, the road running `along`, `half` its half width).
  internal static int Call(int meet,Vector3 line,Vector3 along,float half,int want,float radius){if(want<=0)return 0;
   List<KeyValuePair<uint,ushort>> found=new List<KeyValuePair<uint,ushort>>();BuildingManager bm=BuildingManager.instance;CitizenManager cm=CitizenManager.instance;
   int x0=Cell(line.x-radius),x1=Cell(line.x+radius),z0=Cell(line.z-radius),z1=Cell(line.z+radius);float r2=radius*radius,min2=CallMin*CallMin;
   for(int z=z0;z<=z1&&found.Count<want*6;z++)for(int x=x0;x<=x1&&found.Count<want*6;x++){ushort b=bm.m_buildingGrid[z*270+x];int guard=0;
    while(b!=0&&guard++<49152){ref Building bd=ref bm.m_buildings.m_buffer[b];ushort here=b;b=bd.m_nextGridBuilding;
     if((bd.m_flags&(Building.Flags.Created|Building.Flags.Deleted|Building.Flags.Abandoned|Building.Flags.Collapsed|Building.Flags.BurnedDown|Building.Flags.Evacuating))!=Building.Flags.Created||bd.Info==null||!(bd.Info.m_buildingAI is ResidentialBuildingAI))continue;
     Vector3 d=bd.m_position-line;d.y=0f;float d2=d.sqrMagnitude;if(d2>r2||d2<min2)continue;
     uint u=bd.m_citizenUnits;int ug=0;while(u!=0&&ug++<524288){ref CitizenUnit cu=ref cm.m_units.m_buffer[u];if((cu.m_flags&CitizenUnit.Flags.Home)!=0)for(int i=0;i<5;i++){uint c=cu.GetCitizen(i);if(c!=0&&Free(c,here))found.Add(new KeyValuePair<uint,ushort>(c,here));}u=cu.m_nextUnit;}}}
   ref ColossalFramework.Math.Randomizer rnd=ref SimulationManager.instance.m_randomizer;for(int i=found.Count-1;i>0;i--){int j=rnd.Int32((uint)(i+1));KeyValuePair<uint,ushort> t=found[i];found[i]=found[j];found[j]=t;}
   Vector3 right=Vector3.Cross(Vector3.up,along).normalized;int called=0;
   foreach(KeyValuePair<uint,ushort> f in found){if(called>=want)break;
    float side=rnd.Int32(2u)==0?-1f:1f,alongOff=-30f+rnd.Int32(5000u)/100f,out_=half+1.6f+rnd.Int32(450u)/100f;Vector3 stand=line+along*alongOff+right*side*out_;stand.y=CityDrama.PedestrianRoutes.Ground(stand,line.y);
    if(Leave(f.Key,f.Value,meet,stand,-right*side))called++;}
   Calls+=called;return called;}
  // ---- v32: along the track of a professional race (user: "give the citizens the behavior to come by around different parts of the track and
  // cheering as the race goes on") ---- They live near that place, walk over, stand behind the barrier and cheer when cars pass. quick: every
  // second one is there at once (the race begins in seconds and nobody sees it), the others come by while it runs.
  static readonly bool[] cheer=new bool[65536];
  internal static int Fans(int meet){int n=0;foreach(Goer g in goers.Values)if(g.Fan&&g.Meet==meet)n++;return n;}
  internal static int CallSpot(int meet,ProSpot s,int want,bool quick){if(want<=0)return 0;List<KeyValuePair<uint,ushort>> found=new List<KeyValuePair<uint,ushort>>();for(float r=350f;r<=1400f&&found.Count<want*2;r*=2f){found.Clear();Near(s.At,r,want*4,found);}
   ref ColossalFramework.Math.Randomizer rnd=ref SimulationManager.instance.m_randomizer;int called=0;while(found.Count>0&&called<want){int i=rnd.Int32((uint)found.Count);KeyValuePair<uint,ushort> f=found[i];found[i]=found[found.Count-1];found.RemoveAt(found.Count-1);
    Vector3 stand=ProTrack.Place(s,rnd.Int32(2001u)/1000f-1f,rnd.Int32(1001u)/1000f);stand.y=CityDrama.PedestrianRoutes.Ground(stand,s.At.y);if(!Leave(f.Key,f.Value,meet,stand,s.In))continue;Goer g=Last(f.Key);if(g!=null){g.Fan=true;g.Patience=420f;g.Put=quick&&(called&1)==0;}called++;}
   Calls+=called;return called;}
  static Goer Last(uint citizen){Goer g;return goers.TryGetValue(CitizenManager.instance.m_citizens.m_buffer[citizen].m_instance,out g)&&g.Citizen==citizen?g:null;}
  static void Near(Vector3 at,float radius,int most,List<KeyValuePair<uint,ushort>> found){BuildingManager bm=BuildingManager.instance;CitizenManager cm=CitizenManager.instance;int x0=Cell(at.x-radius),x1=Cell(at.x+radius),z0=Cell(at.z-radius),z1=Cell(at.z+radius);
   for(int z=z0;z<=z1&&found.Count<most;z++)for(int x=x0;x<=x1&&found.Count<most;x++){ushort b=bm.m_buildingGrid[z*270+x];int guard=0;while(b!=0&&guard++<49152&&found.Count<most){ref Building bd=ref bm.m_buildings.m_buffer[b];ushort here=b;b=bd.m_nextGridBuilding;
      if((bd.m_flags&(Building.Flags.Created|Building.Flags.Deleted|Building.Flags.Abandoned|Building.Flags.Collapsed|Building.Flags.BurnedDown|Building.Flags.Evacuating))!=Building.Flags.Created||bd.Info==null||!(bd.Info.m_buildingAI is ResidentialBuildingAI))continue;Vector3 d=bd.m_position-at;d.y=0f;if(d.sqrMagnitude>radius*radius)continue;
      uint u=bd.m_citizenUnits;int ug=0,from=0;while(u!=0&&ug++<524288&&from<6){ref CitizenUnit cu=ref cm.m_units.m_buffer[u];if((cu.m_flags&CitizenUnit.Flags.Home)!=0)for(int i=0;i<5&&from<6;i++){uint c=cu.GetCitizen(i);if(c!=0&&Free(c,here)){found.Add(new KeyValuePair<uint,ushort>(c,here));from++;}}u=cu.m_nextUnit;}}}}
  // The race is over: they walk home.
  internal static void SendFans(int meet){List<ushort> mine=new List<ushort>();foreach(KeyValuePair<ushort,Goer> g in goers)if(g.Value.Fan&&g.Value.Meet==meet)mine.Add(g.Key);foreach(ushort i in mine)Home(i,false);}
  // Does somebody at `at` cheer now? Loudly when a car is near; now and then in between. (who: another rhythm for everybody)
  public static bool Cheers(Vector3 at,Vector3[] cars,float now,int who){foreach(Vector3 c in cars){float x=c.x-at.x,z=c.z-at.z;if(x*x+z*z<85f*85f)return true;}return Mathf.Repeat(now*.13f+who*.37f,1f)<.2f;}
  // How the game draws a resident (ResidentAI.SetRenderParameters, prefix): arms up, as at a concert. Nothing about the citizen changes.
  public static bool Draw(ResidentAI __instance,ushort instanceID,Vector3 position,Quaternion rotation,Color color,bool underground){if(!cheer[instanceID])return true;__instance.m_info.SetRenderParameters(position,rotation,Vector3.zero,color,CitizenInfo.AnimationState.Concert,underground);return false;}
  static int Cell(float v){return Mathf.Clamp((int)(v/64f+135f),0,269);}
  // At home and free to go out: a resident's own home here, alive, well, not arrested or a criminal, a young adult or an
  // adult, no car of theirs out, not already going to a meet.
  static bool Free(uint id,ushort home){if(id==PlayerLife.Id)return false; /* (the player's own goes when the player says so) */ref Citizen c=ref CitizenManager.instance.m_citizens.m_buffer[id];
   if((c.m_flags&Citizen.Flags.Created)==0||c.Dead||c.Arrested||c.Criminal||c.Sick||c.m_homeBuilding!=home||c.m_instance!=0||c.m_vehicle!=0||c.CurrentLocation!=Citizen.Location.Home)return false;
   Citizen.AgeGroup age=Citizen.GetAgeGroup(c.Age);return age==Citizen.AgeGroup.Young||age==Citizen.AgeGroup.Adult;}
  // Out of the front door (the building's own spawn point) and on the way.
  static bool Leave(uint id,ushort home,int meet,Vector3 stand,Vector3 face){CitizenManager cm=CitizenManager.instance;ref Citizen c=ref cm.m_citizens.m_buffer[id];CitizenInfo info=c.GetCitizenInfo(id);if(info==null||!(info.m_citizenAI is ResidentAI))return false;
   ushort inst;if(!cm.CreateCitizenInstance(out inst,ref SimulationManager.instance.m_randomizer,info,id))return false;ref CitizenInstance d=ref cm.m_instances.m_buffer[inst];
   info.m_citizenAI.SetSource(inst,ref d,home);c.CurrentLocation=Citizen.Location.Moving;d.Spawn(inst);
   goers[inst]=new Goer{Citizen=id,Instance=inst,Home=home,Meet=meet,Stand=stand,Face=face,Called=clock};return true;}
  // v21: the player's citizen, by themselves: out of building `from`, or (0) as they walk past; to the start line, with more
  // patience than the others. False: they are in a car, or can't come out.
  internal static bool CallOne(MeetView m,uint id,ushort from){CitizenManager cm=CitizenManager.instance;ref Citizen c=ref cm.m_citizens.m_buffer[id];if(c.m_vehicle!=0||c.m_homeBuilding==0)return false;ref ColossalFramework.Math.Randomizer rnd=ref SimulationManager.instance.m_randomizer;
   Vector3 right=Vector3.Cross(Vector3.up,m.Along).normalized;float side=rnd.Int32(2u)==0?-1f:1f;Vector3 stand=m.Line+m.Along*(-8f+rnd.Int32(1600u)/100f)+right*side*(m.HalfWidth+1.8f);stand.y=CityDrama.PedestrianRoutes.Ground(stand,m.Line.y);
   ushort inst=c.m_instance;if(inst!=0){if((cm.m_instances.m_buffer[inst].m_flags&CitizenInstance.Flags.Character)==0)return false;}
   else{if(from==0)return false;CitizenInfo info=c.GetCitizenInfo(id);if(info==null||!(info.m_citizenAI is ResidentAI)||!cm.CreateCitizenInstance(out inst,ref rnd,info,id))return false;ref CitizenInstance d=ref cm.m_instances.m_buffer[inst];info.m_citizenAI.SetSource(inst,ref d,from);d.Spawn(inst);}
   if(c.m_visitBuilding!=0)c.SetVisitplace(id,0,0u);c.CurrentLocation=Citizen.Location.Moving;CityDrama.PedestrianRoutes.Remove(inst);
   goers[inst]=new Goer{Citizen=id,Instance=inst,Home=c.m_homeBuilding,From=from,Meet=m.Id,Stand=stand,Face=-right*side,Called=clock,Patience=400f};return true;}
  // On the way or there; there.
  internal static bool Has(uint citizen){foreach(Goer g in goers.Values)if(g.Citizen==citizen)return true;return false;}
  internal static bool At(uint citizen){foreach(Goer g in goers.Values)if(g.Citizen==citizen&&g.There)return true;return false;}
  // The people at a meet on their way home (the game takes them: their home is their target); hurry: scattered by police.
  internal static void SendHome(int meet,bool hurry){List<ushort> mine=new List<ushort>();foreach(KeyValuePair<ushort,Goer> g in goers)if(g.Value.Meet==meet)mine.Add(g.Key);foreach(ushort i in mine)Home(i,hurry);}
  static void Home(ushort inst,bool hurry){Goer g;if(!goers.TryGetValue(inst,out g))return;goers.Remove(inst);cheer[inst]=false;CityDrama.PedestrianRoutes.Remove(inst);CitizenManager cm=CitizenManager.instance;ref CitizenInstance d=ref cm.m_instances.m_buffer[inst];
   if((d.m_flags&CitizenInstance.Flags.Created)==0||d.m_citizen!=g.Citizen||d.Info==null)return;Homeward++;
   try{if(hurry)d.m_flags|=CitizenInstance.Flags.Panicking;d.Info.m_citizenAI.SetTarget(inst,ref d,g.Home,false);}
   catch(Exception ex){Debug.LogWarning("[StreetRacing] Meet crowd: home "+ex.Message);cm.ReleaseCitizenInstance(inst);cm.m_citizens.m_buffer[g.Citizen].CurrentLocation=Citizen.Location.Home;}}
  // Everyone at every meet home (the meets are over: level unloading, Clear).
  internal static void Clear(bool unloading){if(unloading){goers.Clear();Array.Clear(cheer,0,cheer.Length);return;}foreach(ushort i in new List<ushort>(goers.Keys))Home(i,false);}
  // Each walker's step (ResidentAI.SimulationStep, prefix): on its way, along its path, to its place; there, standing
  // still turned to the road. Not there in two minutes: home it goes (the game walks it).
  public static bool Walk(ushort instanceID,ref CitizenInstance citizenData,ref CitizenInstance.Frame frameData){Goer g;if(goers.Count==0||!goers.TryGetValue(instanceID,out g))return true;
   if(citizenData.m_citizen!=g.Citizen){goers.Remove(instanceID);cheer[instanceID]=false;return true;}
   if(g.Put){g.Put=false;frameData.m_position=g.Stand;frameData.m_velocity=Vector3.zero;}
   Vector3 to=g.Stand-frameData.m_position;to.y=0f;if(!g.There&&to.sqrMagnitude<1.6f*1.6f){g.There=true;Arrivals++;}
   if(g.There){if(g.Fan)cheer[instanceID]=Cheers(g.Stand,ProTrack.Cars,clock,instanceID);frameData.m_velocity=Vector3.zero;if(g.Face.sqrMagnitude>.01f)frameData.m_rotation=Quaternion.LookRotation(g.Face);citizenData.m_waitCounter=0;return false;}
   if(clock-g.Called>g.Patience){GaveUp++;Home(instanceID,false);return true;}
   Vector3 point;CityDrama.PedestrianRoutes.Waypoint(instanceID,ref citizenData,frameData.m_position,g.Stand,clock,out point);Vector3 move=point-frameData.m_position;move.y=0f;
   Vector3 next=frameData.m_position+Vector3.ClampMagnitude(move,WalkStep);Vector3 hit;ushort building;
   if(BuildingManager.instance.RayCast(new ColossalFramework.Math.Segment3(frameData.m_position+Vector3.up,next+Vector3.up),ItemClass.Service.None,ItemClass.SubService.None,ItemClass.Layer.Default,Building.Flags.Deleted|Building.Flags.Collapsed,out hit,out building)&&building!=g.Home&&(g.From==0||building!=g.From))next=frameData.m_position;
   next.y=CityDrama.PedestrianRoutes.Ground(next,frameData.m_position.y);frameData.m_velocity=next-frameData.m_position;frameData.m_position=next;
   Vector3 facing=new Vector3(frameData.m_velocity.x,0f,frameData.m_velocity.z);if(facing.sqrMagnitude>.01f)frameData.m_rotation=Quaternion.LookRotation(facing);citizenData.m_waitCounter=0;return false;}
  // For the panel: the people at the meets now and on their way.
  public static int Total{get{return goers.Count;}}
 }
}
