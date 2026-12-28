using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
namespace CitiesStreetRacing {
 // v21: racers who drive about in free roam (flash your lights at one and it is a race), and the ghost of the player's best run.
 public sealed partial class RacerMode {
  sealed partial class Ride {internal List<RmGraph.Edge> Way;internal float Cruise=15f;} // where a roamer goes, and how fast
  const int MostRoamers=3;const float RoamFar=650f,FlashReach=45f,Stretch=600f; /* metres laid at a time: 1400 took 4 ms of one frame */
  readonly List<Ride> roamers=new List<Ride>();readonly List<RmLine> strolls=new List<RmLine>();readonly System.Diagnostics.Stopwatch strollClock=new System.Diagnostics.Stopwatch();float roamAt,flashT;Ride hailed;

  // The lines of roamers and of whoever runs with the flag: a millisecond of a frame at the most.
  void Strolls(){if(strolls.Count==0)return;strollClock.Reset();strollClock.Start();while(strolls.Count>0){RmLine l=strolls[0];if(!l.Work())strolls.RemoveAt(0);if(strollClock.Elapsed.TotalMilliseconds>1.0)break;}}
  // Pointing along its street (not half way round a corner)?
  bool Straight_(Ride r){RmPilot p=r.Pilot;return p.L==null||Vector3.Dot(p.L.Mid(p.Along),r.C.Forward)>.9f&&Math.Abs(p.L.Get(p.L.KC,p.Along))<.01f;}
  // A new way from the street it is on, about so many metres of it.
  bool OnWay(Ride r,float metres){int from;RmGraph.Edge on;if(!RmRoam.On(graph,Street_,r.C.P,r.C.Forward,out from,out on))return false;return OnWay(r,from,on,metres);}
  bool OnWay(Ride r,int from,RmGraph.Edge on,float metres){if(r.Way==null)r.Way=new List<RmGraph.Edge>();r.Way.Clear();r.Way.Add(on);RmRoam.Walk(graph,from,r.Way,metres,rnd);return Lay_(r);}
  bool Lay_(Ride r){RmLine l=RmLine.Start(r.Way,city.Road,RmHooks.Side,null,null,RoadBed);if(l==null)return false;if(r.Pilot.L!=null)strolls.Remove(r.Pilot.L);strolls.Add(l);r.Pilot.Take(l);int h=0;float lat;r.Pilot.Along=l.Find(r.C.P,ref h,120,out lat);r.Pilot.Hint=h;return true;}

  // Before the cars move: in no hurry, unless the police are after them.
  void RoamRules(){for(int i=roamers.Count-1;i>=0;i--){Ride r=roamers[i];if(!rides.Contains(r)){roamers.RemoveAt(i);continue;}RmPilot p=r.Pilot;r.C.Meter=0f;p.Limit=r.Law.Chased?99f:r.Cruise;if(p.L!=null&&p.L.Length-p.Along<240f&&Straight_(r)||p.L!=null&&p.L.Length-p.Along<30f)if(!OnWay(r,Stretch))r.Gone=!Watched(r.C.P);}}
  void RoamFrame(float dt){Hail();if(roamStep>0){RoamStep();return;}if((roamAt-=dt)>0f)return;roamAt=1.7f;
   for(int i=roamers.Count-1;i>=0;i--){Ride r=roamers[i];if(!rides.Contains(r)){roamers.RemoveAt(i);continue;}float d=(r.C.P-me.C.P).magnitude;bool gone=!Roaming||d>RoamFar||r.Law.Caught&&d>40f;if(!gone||d<1100f&&InPicture(r.C.P))continue;roamers.RemoveAt(i);Drop(r);}
   if(Roaming&&roamers.Count<(FxQ.Level<1?2:MostRoamers)&&!me.Law.Chased)roamStep=1;}
  // (one that is gone already is not taken away twice)
  void Gone_(Ride r){if(r!=null&&rides.Contains(r))Drop(r);}
  // One more turns up, round some corner. A piece of it a frame, or the picture would stand still for it: 1 the place, 2 the spot there and the car,
  // 3 the car made, 4 its way. (roamAt: when nothing came of it, soon again)
  int roamStep,roamNode;RmGraph roamOn;RmGraph.Edge roamEdge;Vector3 roamPut;float roamYaw;VehicleInfo roamCar;Ride roamNew;
  void RoamStep(){int s=roamStep;roamStep=0;if(s>1&&roamOn!=graph){if(s==4&&roamNew!=null)Unroam(roamNew);roamNew=null;return;}roamAt=.5f;
   if(s==1){roamOn=graph;int here=graph.Nearest(me.C.P,400f);if(here<0){roamAt=1.7f;return;}graph.Spread(here,480f);List<int> l=graph.Reached;for(int k=0;k<8&&l.Count>0;k++){int n=l[rnd.Next(l.Count)];if(graph.Dist(n)<170f||!Unseen(graph.P[n]))continue;List<RmGraph.Edge> o=graph.Out[n];RmGraph.Edge e=o[rnd.Next(o.Count)];if(e.Shut||e.Against||e.Len<40f)continue;roamNode=n;roamEdge=e;roamStep=2;return;}return;}
   if(s==2){List<VehicleInfo> l=RoamCars();if(l.Count==0){roamAt=1.7f;return;}RmLine lane=RmLine.Start(new List<RmGraph.Edge>{roamEdge},city.Road,RmHooks.Side,null,null,RoadBed);if(lane==null)return;Vector3 dir;roamPut=lane.Beside(Mathf.Min(16f,lane.Length*.4f),0f,out dir);if(!Unseen(roamPut)||city.Nearest(roamPut,11f,Any)!=null)return;roamYaw=Mathf.Atan2(dir.x,dir.z);roamCar=l[rnd.Next(l.Count)];roamStep=3;return;}
   if(s==3){if(!Unseen(roamPut))return;VehicleInfo info=roamCar;string name=roamWant.Length>0?roamWant:null;for(int t=0;t<12&&name==null;t++){name=Names[rnd.Next(Names.Length)];foreach(Ride r in rides)if(r.Name==name)name=null;}
    RmBuild b=RmTune.Rival(rnd,me.B==null?0f:me.B.Mean(Shop.Free),Skill);Ride q=Make(info,b.Paint(Own(info),0f),roamPut+Vector3.up*.2f,roamYaw,name??"Somebody",null);q.B=b;q.C.S=RmTune.Apply(Level(info),b,true);q.C.Shots=q.C.S.Shots;q.Tag="roamer";q.Talent=Mathf.Clamp01(Skill*.9f+.24f*(float)rnd.NextDouble()-.07f);q.Cruise=13f+4f*(float)rnd.NextDouble();q.Pilot=new RmPilot(q.C,rnd.Next(),q.Talent);q.Pilot.Be(RmNature.Of(q.Name),q.Talent);q.Pilot.Brain.Level.Craft=0f;roamers.Add(q);roamNew=q;roamStep=4;return;}
   {Ride q=roamNew;roamNew=null;if(q==null||!rides.Contains(q))return;if(!OnWay(q,roamNode,roamEdge,Stretch)){Unroam(q);return;}q.C.V=q.C.Forward*q.Cruise*.8f;roamAt=1.7f;if(roamWant.Length>0&&q.Name==roamWant)GrudgeHere(q);}}
  void Unroam(Ride r){roamers.Remove(r);Gone_(r);}
  // The cars they come in: those of a race against the player's own. Found once, and again when that is another car or others may race.
  List<VehicleInfo> roamCars,roamFrom;VehicleInfo roamFor;
  List<VehicleInfo> RoamCars(){List<VehicleInfo> all=Fast();VehicleInfo own=MyOwn;if(roamCars==null||roamFrom!=all||roamFor!=own){roamFrom=all;roamFor=own;roamCars=Field(RmRules.None);}return roamCars;}
  // Their car against the player's, evened out a little (as on the grid: Begin).
  RmSpec Level(VehicleInfo v){RmSpec z=Stock(v,false),own=Stock(MyOwn,false);z.Top=Mathf.Lerp(z.Top,own.Top,.7f);z.Accel=Mathf.Lerp(z.Accel,own.Accel,.6f);return z;}

  // ---- flashing the lights ----
  Ride Beside_(float reach){if(GrudgeNear(reach))return grudge;Ride best=null;float b=reach*reach;for(int i=0;i<roamers.Count;i++){Ride r=roamers[i];Vector3 d=r.C.P-me.C.P;if(Math.Abs(d.y)>5f||r.Law.Chased||r.Law.Caught)continue;float s=d.sqrMagnitude;if(s<b){b=s;best=r;}}return best;}
  // Somebody to race near by: the first time it is said how.
  void Hail(){Ride r=me.Law.Chased||grudge!=null?null:Beside_(FlashReach-5f);if(r!=null&&r!=hailed&&hintT<=0f&&At()==null)HudSay((byPad&&Pads.Cross?"D-pad up":"L")+": flash your lights to race "+r.Name,0);else if(r!=null&&r!=hailed)return;if(r!=null||Beside_(90f)==null)hailed=r;}
  void Flash(){flashT=.62f;if(phase!=Phase.Roam)return;Ride r=Beside_(FlashReach);if(r==null)return;if(me.Law.Chased){Popup("LOSE THE POLICE FIRST",2f,new Color(.6f,.72f,1f));return;}if(Vector3.Dot(me.C.Forward,r.C.Forward)<.25f){Popup("DRIVE THE SAME WAY AS "+HudUpper(r.Name)+" FIRST",2f,Color.white);return;}
   RmEvent e=RmRoam.Spot(graph,Street_,r.C.P,r.C.Forward,2200f,rnd);if(e==null){Popup("NOWHERE TO RACE TO FROM HERE",2f,Color.white);return;}e.Name="Race with "+r.Name;e.R=new RmRules{Rolling=true,Foes=new[]{new RmFoe{Name=r.Name,Model=r.Info.name,B=r.B.Copy(),Talent=r.Talent}}};rollWith=r;rollFor=e;StartRace(e);}

  // ================================================================== ghosts and best times
  sealed class Course {internal string Path;internal RmGhost Head;internal DateTime At;}
  const int MostGhosts=60;readonly List<Course> courses=new List<Course>();readonly RmGhost run=new RmGhost();RmGhost ghost;bool recording;string runKey="";
  static string ghostFolder{get{return Plat.Data("RaceLabGhosts");}}
  static string CityId(){try{SimulationMetaData m=SimulationManager.instance.m_metaData;return m!=null?m.m_gameInstanceIdentifier??"":"";}catch(Exception){return "";}}
  // Courses that can be driven again: not a game of tag, a courier's drive or a race from the spot.
  static bool Timed(RmEvent e){return !e.Open&&e.Kind!=RmKind.Job&&(e.R==null||!e.R.Rolling);}
  void ReadGhosts(){courses.Clear();if(!Directory.Exists(ghostFolder))return;foreach(string f in Directory.GetFiles(ghostFolder,"*.rlg")){if(courses.Count>=MostGhosts*2)break;RmGhost g=Ghost_(f,true);if(g!=null)courses.Add(new Course{Path=f,Head=g,At=File.GetLastWriteTimeUtc(f)});}}
  static RmGhost Ghost_(string path,bool head){try{using(FileStream s=File.OpenRead(path))using(BinaryReader r=new BinaryReader(s))return RmGhost.Read(r,head);}catch(Exception){return null;}}
  Course Find_(string key){string c=CityId();foreach(Course q in courses)if(q.Head.Key==key&&q.Head.City==c)return q;return null;}
  // A course near here the player has a time on.
  RmEvent Known(){string c=CityId();List<Course> l=new List<Course>();foreach(Course q in courses){float d=(q.Head.E.Start-me.C.P).magnitude;if(q.Head.City!=c||q.Head.E.Kind==RmKind.Cross/* (v28: its track is not kept with it) */||d<140f||d>2600f)continue;bool close=false;foreach(RmEvent e in events)if((e.Start-q.Head.E.Start).sqrMagnitude<80f*80f)close=true;if(!close&&graph.Nearest(q.Head.E.Start,90f)>=0)l.Add(q);}if(l.Count==0)return null;RmEvent k=l[rnd.Next(l.Count)].Head.E;
   return new RmEvent{Name=k.Name,Kind=k.Kind,Cp=k.Cp,Laps=k.Laps,Start=k.Start,Facing=k.Facing,Length=k.Length};}
  void GhostSet(){ghost=null;run.Clear();recording=Timed(current)&&race.Time>=0f;runKey=recording?RmCourse.Key(current):"";if(!recording||!ShowGhost)return;try{Course c=Find_(runKey);if(c!=null){RmGhost g=Ghost_(c.Path,false);if(g!=null&&g.N>20)ghost=g;}ghostCar=ghost==null?null:PrefabCollection<VehicleInfo>.FindLoaded(ghost.Model)??me.Info;}catch(Exception ex){PlayBad("the ghost",ex);}}
  // Ten times a second where the player is.
  void Record(){if(!recording||race==null||phase!=Phase.Race)return;if(!me.C.Sane||!RmMath.Ok(me.C.P)||!RmMath.Ok(me.C.Yaw)){recording=false;return;}while(run.N*RmGhost.Every<=race.Time&&run.N<RmGhost.Longest)run.Add(me.C.P,me.C.Yaw);}
  void GhostOver(){if(runKey.Length==0||!Timed(current))return;float t=race.Who[0].Done,was=RmCourse.Best(Career,runKey);if(RmCourse.Set(Career,runKey,t))notes.Add(was>0f?"Best time on this course: "+RmDraw.Clock(t)+", before it was "+RmDraw.Clock(was):"Your first time on this course: "+RmDraw.Clock(t));else if(was>0f)notes.Add("Your best on this course is "+RmDraw.Clock(was));
   if(ghost!=null&&t<ghost.Time){notes.Add("You beat your ghost by "+(ghost.Time-t).ToString("0.00",System.Globalization.CultureInfo.InvariantCulture)+" s");Did(RmDeed.GhostBeaten,ghost.Time-t,runKey);}
   if(!recording||run.N<20)return;Course c=Find_(runKey);if(c!=null&&c.Head.Time<=t)return;run.City=CityId();run.Model=me.Info.name;run.Key=runKey;run.Time=t;run.E=new RmEvent{Name=current.Name,Kind=current.Kind,Cp=current.Cp,Laps=current.Laps,Start=current.Start,Facing=current.Facing,Length=current.Length};
   try{Directory.CreateDirectory(ghostFolder);if(c==null){uint h=2166136261;foreach(char x in run.City)h=(h^x)*16777619;c=new Course{Path=Path.Combine(ghostFolder,runKey+"-"+h.ToString("x8")+".rlg")};courses.Add(c);}SafeFile.Binary(c.Path,run.Write);c.At=DateTime.UtcNow;c.Head=new RmGhost{City=run.City,Model=run.Model,Key=run.Key,Time=t,E=run.E,P=new Vector3[0],Yaw=new float[0]};
    while(courses.Count>MostGhosts){Course old=null;foreach(Course q in courses)if(old==null||q.At<old.At)old=q;courses.Remove(old);File.Delete(old.Path);}}catch(Exception ex){courses.RemoveAll(q=>q.Head==null);PlayBad("keeping the ghost",ex);}}
  VehicleInfo ghostCar;
  void DrawGhost(RenderManager.CameraInfo info){if(ghost==null||ghostCar==null||race==null||phase!=Phase.Race||!ShowGhost)return;Vector3 p;float yaw,climb;if(!ghost.At(race.Time,out p,out yaw,out climb))return;float d=(p-me.C.P).magnitude;if(d<6.5f||d>900f)return; /* (it would only be in the way) */Quaternion q=RmMath.Axis(Vector3.up,yaw)*RmMath.Axis(Vector3.right,-climb);Color pale=new Color(.62f,.86f,1f,1f);
   RmHooks.Own=true;try{Vehicle.RenderInstance(info,ghostCar,p,q,Vector3.zero,new Vector4(5f,.5f,0f,0f),new Vector4(0f,race.Time*30f%6.28f,0f,0f),Vector3.zero,0f,pale,Vehicle.Flags.Created|Vehicle.Flags.Spawned,(Vehicle.Flags2)0,~1,InstanceID.Empty,tunnel&&d<200f,true);}finally{RmHooks.Own=false;}
   if(d<260f)FxDraw.Halo(p+Vector3.up*.9f,info.m_rotation,3.4f,pale,FxTune.HaloGlow*.6f,.28f);}
 }
}
