using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using UnityEngine;
namespace CitiesStreetRacing {
 // v24 closed roads (user: "Make the professional legal street racing mode more "Legal" by adding blockade areas to keep for
 // the entire route/track that the vehicles are going on. And no cars can go the way that the racing route is"). From the
 // moment the grid of a legal race forms until its last car is in, every street of its course is closed: the game's own
 // mark for streets closed for an event keeps new routes off it and across it, traffic already under way gets another
 // route, whoever would still drive in (a bus on its line, a tram) is held at the barrier, and what is left on the course at
 // the start is taken off it. Fire engines, ambulances and police with their lights on may pass. ClosureShow.cs draws it.

 // A barrier across the mouth of a street: its ends, and the way out of the closed road (level).
 public sealed class ClosedMouth {public ushort Seg,Node;public Vector3 A,B,Out;public float Back;} // Back: how far from the middle of the junction it stands
 // The streets of one race. Through: the junctions the course runs through (nobody crosses there).
 public sealed class ClosedPlan {
  public int Meet;public ushort[] Segs=new ushort[0],Through=new ushort[0],Ends=new ushort[0];public ClosedMouth[] Mouths=new ClosedMouth[0];public ClosedFence[] Fence=new ClosedFence[0];public ProTrack Pro; // v32: its curbs and barriers all the way round (null: the plain ones)
  // Which streets and junctions: `segs` the course's streets in any order; `ends` a street's two junctions; `at` the streets
  // of a junction; `drives` whether cars use a street at all. Mouths come without their places yet (Seg and Node only): on
  // every other street of a junction it runs through, and on its own first and last street where traffic goes on past it.
  public static ClosedPlan Make(IEnumerable<ushort> segs,Func<ushort,KeyValuePair<ushort,ushort>> ends,Func<ushort,IEnumerable<ushort>> at,Func<ushort,bool> drives){
   List<ushort> l=new List<ushort>();HashSet<ushort> on=new HashSet<ushort>();foreach(ushort s in segs)if(s!=0&&on.Add(s))l.Add(s);
   Dictionary<ushort,int> n=new Dictionary<ushort,int>();List<ushort> order=new List<ushort>();foreach(ushort s in l){KeyValuePair<ushort,ushort> e=ends(s);foreach(ushort k in new[]{e.Key,e.Value}){if(k==0)continue;int c;if(!n.TryGetValue(k,out c))order.Add(k);n[k]=c+1;}}
   List<ushort> through=new List<ushort>(),last=new List<ushort>();List<ClosedMouth> m=new List<ClosedMouth>();
   foreach(ushort k in order){if(n[k]>1){through.Add(k);foreach(ushort s in at(k))if(s!=0&&!on.Contains(s)&&drives(s))m.Add(new ClosedMouth{Seg=s,Node=k});continue;}
    last.Add(k);ushort own=0;bool others=false;foreach(ushort s in at(k)){if(s==0)continue;if(on.Contains(s))own=s;else if(drives(s))others=true;}if(own!=0&&others)m.Add(new ClosedMouth{Seg=own,Node=k});}
   return new ClosedPlan{Segs=l.ToArray(),Through=through.ToArray(),Ends=last.ToArray(),Mouths=m.ToArray()};}
 }
 public struct ClosedFence {public Vector3 A,B;public float Along;} // one piece of the barrier along the road (4 m), Along: metres from the start (for its stripes)

 public static class RoadClosure {
  public static volatile bool On=true; // Race maker, Legal race, Set-up: "Close the roads"
  public static volatile ClosedPlan[] Published=new ClosedPlan[0];public static volatile bool Any;public static volatile int Sent,Taken; // Sent: vehicles given another route, Taken: taken off the course
  sealed class Closing {internal ClosedPlan Plan;internal float Seen,From,CrowdAt,TowAt;internal bool Racing;internal int Spot;}
  static readonly List<Closing> all=new List<Closing>();static readonly object gate=new object();static float clock;
  static bool[] closed=new bool[0],through=new bool[0];static float[] back=new float[0]; // by street, by junction; back: where vehicles stop, from the middle of the junction
  static HashSet<ushort> mineS=new HashSet<ushort>(),mineN=new HashSet<ushort>(); // whose marks in the game are ours
  public static bool Closed(ushort seg){bool[] c=closed;return Any&&seg<c.Length&&c[seg];}

  // ---- the barrier along the course (plain maths) ----
  public const float Stand=.6f,Thick=.5f; // where it stands: past the kerb; how thick it is at its foot
  // The course gets walls just behind its kerbs, both sides, and what stands there comes back. Not in tunnels (they have
  // walls), and open where the course runs through a junction with side streets (`mouths`: their places): those have barriers of
  // their own.
  public static ClosedFence[] Fence(RaceCourse k,IList<Vector3> mouths){List<ClosedFence> l=new List<ClosedFence>();if(k==null||!k.Ready||k.WallL==null||k.WallR==null)return l.ToArray();int n=k.LapPoints;bool[] open=new bool[n];
   for(int i=0;i<n;i++){if(k.Tunnel[i]){open[i]=true;continue;}if(k.Seg[i]!=0)continue;int a=i;while(i+1<n&&k.Seg[i+1]==0)i++;if(!k.Closed&&i==n-1&&k.S[a]>=k.FinishAt-RaceCourse.Spacing*2f)break; /* (the run-off behind the finish has no junctions) */
     Vector3 mid=k.C[(a+i)/2];bool side=false;float reach=(i-a+1)*RaceCourse.Spacing*.5f+14f;if(mouths!=null)foreach(Vector3 m in mouths){float dx=m.x-mid.x,dz=m.z-mid.z;if(dx*dx+dz*dz<reach*reach&&Math.Abs(m.y-mid.y)<6f){side=true;break;}}
     if(side)for(int j=a;j<=i;j++)open[j]=true;}
   for(int j=0;j<k.Count;j++){if(open[j%n])continue;float w=k.Pave[j]+Stand-Thick*.5f;k.WallL[j]=Math.Min(k.WallL[j],w);k.WallR[j]=Math.Min(k.WallR[j],w);k.Wall[j]=Math.Min(k.Wall[j],w);k.Hi[j]=Math.Max(k.O[j],Math.Min(k.Hi[j],w-.15f-RaceCourse.CarHalf));k.Lo[j]=Math.Min(k.O[j],Math.Max(k.Lo[j],-(w-.15f-RaceCourse.CarHalf)));}
   int last=k.Closed?n:n-1;for(int side=-1;side<=1;side+=2)for(int i=0;i<last;i++){int j=(i+1)%n;if(open[i]||open[j])continue;Vector3 a=Edge(k,i,side),b=Edge(k,j,side);if((b-a).sqrMagnitude<.04f||Vector3.Dot(b-a,k.D[i])<0f)continue; /* (inside a tight bend it would fold back) */l.Add(new ClosedFence{A=a,B=b,Along=k.S[i]});}
   return l.ToArray();}
  static Vector3 Edge(RaceCourse k,int i,int side){float w=(side>0?k.WallR[i]:k.WallL[i])+Thick*.5f;return k.C[i]+k.R[i]*(side*w);}

  // How fast a vehicle may be `d` metres before the line it has to stop at (m/s; brake in m/s2).
  public static float Approach(float d,float brake){return d<=.3f?0f:Mathf.Sqrt(2f*Math.Max(.5f,brake)*.7f*(d-.3f));}

  // ---- opening and closing (the simulation's thread) ----
  // The course of a legal race that is lining up: closed from now. False: it can't be (no course).
  internal static bool Close(int meet,RaceCourse k,bool fence=true){if(k==null||!k.Ready)return false;foreach(Closing c in all)if(c.Plan.Meet==meet){c.Seen=clock;return true;}
   NetManager nm=NetManager.instance;List<ushort> segs=new List<ushort>();for(int i=0;i<k.LapPoints;i++){ushort s=k.Seg[i];if(s==0&&!k.Closed&&k.S[i]>k.FinishAt){Vector3 at,dir;float half;if(!Tracks.Snap(k.C[i],10f,out at,out dir,out half,out s)||Math.Abs(at.y-k.C[i].y)>5f||Math.Abs(Vector3.Dot(dir,k.D[i]))<.7f)s=0;}if(s!=0&&(segs.Count==0||segs[segs.Count-1]!=s)&&(nm.m_segments.m_buffer[s].m_flags&NetSegment.Flags.Created)!=0)segs.Add(s);}
   return Shut(meet,k,segs,fence,k.Name);}
  // v28: a race in racer mode, which knows its streets but has no course.
  internal static bool CloseStreets(int id,List<ushort> segs,string name,ProTrack pro=null){if(!On_Map())return false;Open(id);NetManager nm=NetManager.instance;segs=segs.FindAll(s=>s!=0&&s<nm.m_segments.m_buffer.Length&&(nm.m_segments.m_buffer[s].m_flags&NetSegment.Flags.Created)!=0);return segs.Count>0&&Shut(id,null,segs,false,name,pro);}
  static bool On_Map(){return NetManager.exists&&VehicleManager.exists;}
  static bool Shut(int meet,RaceCourse k,List<ushort> segs,bool fence,string name,ProTrack pro=null){NetManager nm=NetManager.instance;
   ClosedPlan p=ClosedPlan.Make(segs,s=>new KeyValuePair<ushort,ushort>(nm.m_segments.m_buffer[s].m_startNode,nm.m_segments.m_buffer[s].m_endNode),At,Drives);p.Meet=meet;if(p.Segs.Length==0)return false;
   List<Vector3> places=new List<Vector3>();foreach(ClosedMouth m in p.Mouths){Place(m);places.Add((m.A+m.B)*.5f);}if(fence&&ProTrack.On&&k!=null){try{p.Pro=ProTrack.Of(k);}catch(Exception ex){p.Pro=null;if(errors++<5)Debug.LogWarning("[RaceLab] Professional track: "+ex.Message);}if(p.Pro!=null&&p.Pro.Edges.Length>0)p.Pro.Walls(k);else p.Pro=null;}else p.Pro=pro;
   if(fence&&p.Pro==null){p.Fence=Fence(k,places);k.Fenced=true;} /* (not for a joker lap: its shortcut goes off over the grass) */
   all.Add(new Closing{Plan=p,Seen=clock,From=clock});Marks();
   Debug.Log("[RaceLab] Closed roads for \""+name+"\": "+p.Segs.Length+" streets, "+p.Mouths.Length+" barriers across side streets, "+(p.Pro!=null?Mathf.RoundToInt(p.Pro.Metres)+" m of curbs and barriers along the course, "+p.Pro.Spots.Length+" places for spectators":p.Fence.Length*4+" m of barrier along the course"));return true;}
  // Still wanted (every step of its meet); racing: the flag has dropped.
  internal static void Keep(int meet,bool racing){foreach(Closing c in all)if(c.Plan.Meet==meet){c.Seen=clock;c.Racing|=racing;}}
  internal static bool Has(int meet){foreach(Closing c in all)if(c.Plan.Meet==meet)return true;return false;}
  internal static void Open(int meet){bool any=false;for(int i=all.Count-1;i>=0;i--)if(all[i].Plan.Meet==meet){Ends(all[i]);all.RemoveAt(i);any=true;}if(any)Marks();}
  internal static void OpenAll(){if(all.Count>0){all.Clear();Marks();}since.Clear();Sent=Taken=0;clock=0f;scan=0;}
  // How many vehicles are still on this race's streets (its racers aside).
  internal static int Left(int meet){foreach(Closing c in all)if(c.Plan.Meet==meet){int n=0;foreach(ushort s in c.Plan.Segs)foreach(ushort id in On_(s))n++;return n;}return 0;}
  static IEnumerable<ushort> On_(ushort seg){NetManager nm=NetManager.instance;Vehicle[] v=VehicleManager.instance.m_vehicles.m_buffer;Bounds b=nm.m_segments.m_buffer[seg].m_bounds;ushort[] grid=VehicleManager.instance.m_vehicleGrid;
   int x0=Mathf.Clamp((int)(b.min.x/32f+270f),0,539),x1=Mathf.Clamp((int)(b.max.x/32f+270f),0,539),z0=Mathf.Clamp((int)(b.min.z/32f+270f),0,539),z1=Mathf.Clamp((int)(b.max.z/32f+270f),0,539);
   for(int z=z0;z<=z1;z++)for(int x=x0;x<=x1;x++){ushort id=grid[z*540+x];int guard=0;while(id!=0&&guard++<v.Length){ushort next=v[id].m_nextGridVehicle;if(Ordinary(id,ref v[id])&&Here(ref v[id])==seg)yield return id;id=next;}}}

  static IEnumerable<ushort> At(ushort node){for(int i=0;i<8;i++)yield return NetManager.instance.m_nodes.m_buffer[node].GetSegment(i);}
  static bool Drives(ushort s){NetInfo i=NetManager.instance.m_segments.m_buffer[s].Info;return i!=null&&i.m_lanes!=null&&i.m_hasForwardVehicleLanes|i.m_hasBackwardVehicleLanes&&(i.m_vehicleTypes&(VehicleInfo.VehicleType.Car|VehicleInfo.VehicleType.Tram))!=0;}
  static void Place(ClosedMouth m){ref NetSegment s=ref NetManager.instance.m_segments.m_buffer[m.Seg];Vector3 at=NetManager.instance.m_nodes.m_buffer[m.Node].m_position,a,b,d;bool start=s.m_startNode==m.Node,smooth;
   s.CalculateCorner(m.Seg,true,start,true,out a,out d,out smooth);s.CalculateCorner(m.Seg,true,start,false,out b,out d,out smooth);Vector3 o=start?s.m_startDirection:s.m_endDirection;o.y=0f;if(o.sqrMagnitude<.01f)o=(a+b)*.5f-at;o.y=0f;o.Normalize();float len=(NetManager.instance.m_nodes.m_buffer[start?s.m_endNode:s.m_startNode].m_position-at).magnitude,more=Math.Min(1.5f,len*.1f);
   m.A=a+o*more;m.B=b+o*more;m.Out=o;m.Back=Mathf.Max(3f,Vector3.Dot((m.A+m.B)*.5f-at,o));}
  // The game's marks and our own tables, from what is closed now.
  static void Marks(){lock(gate){NetManager nm=NetManager.instance;bool[] c=new bool[nm.m_segments.m_buffer.Length],t=new bool[nm.m_nodes.m_buffer.Length];float[] bk=new float[t.Length];ClosedPlan[] pub=new ClosedPlan[all.Count];
    HashSet<ushort> s2=new HashSet<ushort>(),n2=new HashSet<ushort>();for(int i=0;i<pub.Length;i++){ClosedPlan p=pub[i]=all[i].Plan;foreach(ushort s in p.Segs){c[s]=true;if(nm.m_segments.m_buffer[s].m_eventRoute==0)s2.Add(s);}foreach(ushort n in p.Through){t[n]=true;n2.Add(n);}foreach(ClosedMouth m in p.Mouths)bk[m.Node]=Math.Max(bk[m.Node],m.Back);}
    Mark(false);mineS=s2;mineN=n2;closed=c;through=t;back=bk;Any=pub.Length>0;Mark(true);Published=pub;}}
  static void Mark(bool on){NetManager nm=NetManager.instance;foreach(ushort s in mineS){ref NetSegment g=ref nm.m_segments.m_buffer[s];if(g.m_eventRoute!=0)continue; /* (one of the game's own events has it) */if(on&&(g.m_flags&NetSegment.Flags.Created)!=0)g.m_flags2|=NetSegment.Flags2.EventClosed;else if(!on)g.m_flags2&=~NetSegment.Flags2.EventClosed;}
   foreach(ushort n in mineN){ref NetNode g=ref nm.m_nodes.m_buffer[n];if(!on&&Theirs(n))continue;if(on&&(g.m_flags&NetNode.Flags.Created)!=0)g.m_flags2|=NetNode.Flags2.EventClosed;else if(!on)g.m_flags2&=~NetNode.Flags2.EventClosed;}}
  // A junction one of the game's own events has closed.
  static bool Theirs(ushort n){foreach(ushort s in At(n))if(s!=0&&NetManager.instance.m_segments.m_buffer[s].m_eventRoute!=0&&(NetManager.instance.m_segments.m_buffer[s].m_flags2&NetSegment.Flags2.EventClosed)!=0)return true;return false;}
  // The marks are saved with the city: they are taken off while it is written, or a street would stay closed for good in a
  // game loaded without the mod. And a city saved with some left on it is put right.
  public static void Saving(){lock(gate)if(Any)Mark(false);}
  public static Exception Saved(Exception __exception){lock(gate)if(Any)Mark(true);return __exception;}
  internal static int Heal(){int n=0;NetManager nm=NetManager.instance;for(int i=1;i<nm.m_segments.m_buffer.Length;i++){ref NetSegment s=ref nm.m_segments.m_buffer[i];if((s.m_flags&NetSegment.Flags.Created)!=0&&s.m_eventRoute==0&&(s.m_flags2&NetSegment.Flags2.EventClosed)!=0&&!Closed((ushort)i)){s.m_flags2&=~NetSegment.Flags2.EventClosed;n++;foreach(ushort k in new[]{s.m_startNode,s.m_endNode})if(k!=0&&!Theirs(k))nm.m_nodes.m_buffer[k].m_flags2&=~NetNode.Flags2.EventClosed;}}if(n>0)Debug.Log("[RaceLab] "+n+" streets left closed by a race in an older save were opened");return n;}

  // ---- the traffic ----
  static int scan;static float nextScan;static readonly Dictionary<ushort,float> since=new Dictionary<ushort,float>();static readonly List<ushort> old=new List<ushort>();
  const float Grace=14f; // seconds a vehicle has to get off the course once racing
  internal static void Tick(float dt){clock+=dt;if(all.Count==0){if(since.Count>0)since.Clear();return;}bool gone=false;for(int i=all.Count-1;i>=0;i--)if(clock-all[i].Seen>1.5f){Ends(all[i]);all.RemoveAt(i);gone=true;} /* (its meet has gone, whichever way) */if(gone)Marks();if(all.Count==0||clock<nextScan)return;nextScan=clock+.25f;foreach(Closing c in all)if(c.Plan.Pro!=null)try{Track(c);}catch(Exception ex){if(errors++<5)Debug.LogWarning("[RaceLab] Professional track, its crowd: "+ex.Message);}
   // everybody whose way leads over a closed street gets another one: a quarter of all vehicles at a time
   Vehicle[] v=VehicleManager.instance.m_vehicles.m_buffer;int part=v.Length/4+1,from=scan*part,to=Math.Min(v.Length,from+part);scan=(scan+1)%4;
   for(int i=Math.Max(1,from);i<to;i++){if((v[i].m_flags&Vehicle.Flags.Created)==0||v[i].m_leadingVehicle!=0||v[i].m_path==0)continue;ushort id=(ushort)i;if(v[i].Info==null||v[i].m_transportLine!=0||(v[i].Info.m_vehicleType&VehicleInfo.VehicleType.Car)==0||(v[i].m_flags&Vehicle.Flags.WaitingPath)!=0||!Ordinary(id,ref v[i])||Closed(Here(ref v[i]))||!Leads(ref v[i]))continue;
     try{v[i].Info.m_vehicleAI.InvalidatePath(id,ref v[i],id,ref v[i]);Sent++;}catch(Exception ex){if(errors++<5)Debug.LogWarning("[RaceLab] Closed roads, another way for a car: "+ex.Message);}}
   // on the course: they drive on until they are off it; once the race runs, whoever is still there is taken off
   foreach(Closing c in all)foreach(ushort s in c.Plan.Segs){old.Clear();old.AddRange(On_(s));foreach(ushort id in old){float t;if(!since.TryGetValue(id,out t)){since[id]=c.Racing&&clock-c.From>Grace?clock:c.From;continue;}if(!c.Racing||clock-t<Grace)continue;since.Remove(id);Taken++;try{VehicleManager.instance.ReleaseVehicle(id);}catch(Exception ex){if(errors++<5)Debug.LogWarning("[RaceLab] Closed roads, a car off the course: "+ex.Message);}}}
   if(since.Count>0){old.Clear();foreach(KeyValuePair<ushort,float> k in since)if((v[k.Key].m_flags&Vehicle.Flags.Spawned)==0||!Closed(Here(ref v[k.Key])))old.Add(k.Key);foreach(ushort id in old)since.Remove(id);}}
  static int errors;
  // ---- v32: the track of a professional race while its streets are closed ----
  public const int CrowdMost=84,CrowdEach=7; // real people along one course; at one place
  static void Ends(Closing c){if(c.Plan.Pro!=null)MeetCrowd.SendFans(c.Plan.Meet);}
  // Parked cars are towed off it (again and again: people go on parking), and people are called to one place after the other.
  static void Track(Closing c){ProTrack t=c.Plan.Pro;if(clock>=c.TowAt){c.TowAt=clock+3f;Tow(t);}ushort[] on=Street.PublishedRacers;if(on!=null&&on.Length>0&&c.Plan.Meet>=0){Vector3[] at=new Vector3[on.Length];for(int i=0;i<at.Length;i++)at[i]=VehicleManager.instance.m_vehicles.m_buffer[on[i]].GetLastFramePosition();ProTrack.Cars=at;}
   if(!ProTrack.Crowd||!MeetCrowd.RealPeople||clock<c.CrowdAt||t.Spots.Length==0)return;c.CrowdAt=clock+.5f;int have=MeetCrowd.Fans(c.Plan.Meet);if(have>=CrowdMost)return;bool quick=c.Plan.Meet<0&&clock-c.From<6f; /* (racer mode: the race begins in seconds, and the camera looks at the grid) */if(quick)c.CrowdAt=clock;
   for(int n=0;n<(quick?3:1);n++){int k=c.Spot++;if(k>=t.Spots.Length*2){if(c.Spot>t.Spots.Length*2+40)c.Spot=t.Spots.Length;return;}int s=(k*5)%t.Spots.Length;if(Gcd(5,t.Spots.Length)>1)s=k%t.Spots.Length;MeetCrowd.CallSpot(c.Plan.Meet,t.Spots[s],Math.Min(k<t.Spots.Length?CrowdEach:3,CrowdMost-have),quick);}}
  static int Gcd(int a,int b){while(b!=0){int c=a%b;a=b;b=c;}return a;}
  static readonly HashSet<ushort> towed=new HashSet<ushort>();
  static void Tow(ProTrack t){VehicleManager vm=VehicleManager.instance;towed.Clear();for(int i=0;i<t.N;i+=3){Vector3 p=t.C[i];float r=t.Half[i]+ProTrack.Stand+9f;int x0=Mathf.Clamp((int)((p.x-r)/32f+270f),0,539),x1=Mathf.Clamp((int)((p.x+r)/32f+270f),0,539),z0=Mathf.Clamp((int)((p.z-r)/32f+270f),0,539),z1=Mathf.Clamp((int)((p.z+r)/32f+270f),0,539);
     for(int z=z0;z<=z1;z++)for(int x=x0;x<=x1;x++){ushort id=vm.m_parkedGrid[z*540+x];int guard=0;while(id!=0&&guard++<32768){ref VehicleParked v=ref vm.m_parkedVehicles.m_buffer[id];if((v.m_flags&3)==1&&(v.m_ownerCitizen==0||v.m_ownerCitizen!=PlayerLife.Id)&&OnTrack(t,i,v.m_position))towed.Add(id);id=v.m_nextGridParked;}}}
   foreach(ushort id in towed){Taken++;vm.ReleaseParkedVehicle(id);}towed.Clear();}
  // Is a parked car at p on the track near its point i?
  public static bool OnTrack(ProTrack t,int i,Vector3 p){for(int q=-3;q<=3;q++){int j=i+q;if(t.Closed)j=((j%t.N)+t.N)%t.N;else if(j<0||j>=t.N)continue;Vector3 d=p-t.C[j];if(Math.Abs(d.y)<4f&&d.x*d.x+d.z*d.z<(t.Half[j]+ProTrack.Stand+1f)*(t.Half[j]+ProTrack.Stand+1f))return true;}return false;}
  // The start: nobody waits for a car that won't leave.
  internal static void Clear(int meet){foreach(Closing c in all)if(c.Plan.Meet==meet)foreach(ushort s in c.Plan.Segs){old.Clear();old.AddRange(On_(s));foreach(ushort id in old){since.Remove(id);Taken++;try{VehicleManager.instance.ReleaseVehicle(id);}catch(Exception ex){if(errors++<5)Debug.LogWarning("[RaceLab] Closed roads, clearing the course: "+ex.Message);}}}}
  // Somebody going about their own business (not ours, no wreck, no lights and siren).
  static bool Ordinary(ushort id,ref Vehicle v){return (v.m_flags&(Vehicle.Flags.Created|Vehicle.Flags.Deleted))==Vehicle.Flags.Created&&(v.m_flags&Vehicle.Flags.Emergency2)==0&&v.m_leadingVehicle==0&&v.m_cargoParent==0&&v.Info!=null&&(v.Info.m_vehicleType&(VehicleInfo.VehicleType.Car|VehicleInfo.VehicleType.Tram|VehicleInfo.VehicleType.Trolleybus))!=0&&!Ours(id);}
  static bool Ours(ushort id){return Street.IsRacer(id)||Street.IsReserved(id)||Street.IsGenerated(id)||Meetups.IsMeetCar(id)||RaceEngine.Drives(id)||PlayerDrive.Car==id||Pursuits.Chasing(id)||RoadDrama.CrashEngine.Owns(id);}
  // The street it is on, by its route (0: none).
  static ushort Here(ref Vehicle v){PathUnit.Position p;if(v.m_path==0)return 0;byte at=v.m_pathPositionIndex;return PathManager.instance.m_pathUnits.m_buffer[v.m_path].GetPosition(at==255?0:at>>1,out p)?p.m_segment:(ushort)0;}
  // Does the rest of its route lead over a closed street?
  static bool Leads(ref Vehicle v){PathUnit[] u=PathManager.instance.m_pathUnits.m_buffer;uint path=v.m_path;int i=v.m_pathPositionIndex==255?0:v.m_pathPositionIndex>>1;for(int guard=0;path!=0&&guard<400;guard++){int n=u[path].m_positionCount;for(;i<n;i++)if(Closed(u[path].GetPosition(i).m_segment))return true;i=0;path=u[path].m_nextPathUnit;}return false;}

  // ---- the hooks ----
  public static void Install(Harmony h){Type me=typeof(RoadClosure);const BindingFlags any=BindingFlags.Static|BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic;
   h.Patch(typeof(CarAI).GetMethod("CheckOtherVehicles",BindingFlags.Public|BindingFlags.Static),postfix:new HarmonyMethod(me.GetMethod("Stop")));
   h.Patch(typeof(NetManager.Data).GetMethod("Serialize",any),prefix:new HarmonyMethod(me.GetMethod("Saving")),finalizer:new HarmonyMethod(me.GetMethod("Saved")));
   Type[] way={typeof(ushort),typeof(Vehicle).MakeByRefType(),typeof(Vector3),typeof(Vector3),typeof(bool),typeof(bool),typeof(bool)};
   foreach(Type t in new[]{typeof(FireTruckAI),typeof(AmbulanceAI),typeof(PoliceCarAI)})h.Patch(t.GetMethod("StartPathFind",any|BindingFlags.DeclaredOnly,null,way,null),prefix:new HarmonyMethod(me.GetMethod("Lights")));
   h.Patch(typeof(TransportLineAI).GetMethod("StartPathFind",BindingFlags.Public|BindingFlags.Static),prefix:new HarmonyMethod(me.GetMethod("LineStays")));}
  // Lights and siren on: the barrier is moved aside for them.
  public static void Lights(ref Vehicle vehicleData){if(Any&&(vehicleData.m_flags&Vehicle.Flags.Emergency2)!=0)vehicleData.m_flags2|=Vehicle.Flags2.EventRoadPass;}
  // A bus or tram line keeps its route for as long as the race lasts (looked for again now it would find none, and the line would be cut).
  public static bool LineStays(ref NetSegment data,ref bool __result){if(!Any||data.m_path==0||(data.m_flags&NetSegment.Flags.PathFailed)!=0)return true;__result=true;return false;}
  // A vehicle whose next street is closed stops at the barrier. (Buses and trams on their line, and a car the moment before it has another route.)
  public static void Stop(ushort vehicleID,ref Vehicle vehicleData,ref Vehicle.Frame frameData,ref float maxSpeed,float maxBraking){if(!Any||vehicleData.m_leadingVehicle!=0||vehicleData.m_path==0||(vehicleData.m_flags&Vehicle.Flags.Emergency2)!=0||(vehicleData.m_flags2&Vehicle.Flags2.EventRoadPass)!=0)return;
   uint unit=vehicleData.m_path;int i=vehicleData.m_pathPositionIndex==255?0:vehicleData.m_pathPositionIndex>>1;PathUnit.Position p,q;PathUnit[] u=PathManager.instance.m_pathUnits.m_buffer;if(!u[unit].GetPosition(i,out p)||Closed(p.m_segment)||!u[unit].GetNextPosition(i,out q)||!Closed(q.m_segment)||q.m_segment==p.m_segment||Ours(vehicleID))return;
   NetManager nm=NetManager.instance;ref NetSegment a=ref nm.m_segments.m_buffer[p.m_segment],b=ref nm.m_segments.m_buffer[q.m_segment];ushort n=a.m_startNode==b.m_startNode||a.m_startNode==b.m_endNode?a.m_startNode:a.m_endNode;
   Vector3 d=nm.m_nodes.m_buffer[n].m_position-frameData.m_position;float far=Mathf.Sqrt(d.x*d.x+d.z*d.z)-Math.Max(6f,back[n])-2f-vehicleData.Info.m_generatedInfo.m_size.z*.5f;const float step=CarPhysics.StepSeconds;
   float most=Approach(far,Math.Max(1f,maxBraking/(step*step)))*step;if(most<maxSpeed)maxSpeed=most;if(most<.1f)vehicleData.m_blockCounter=0;} /* (it waits: not in the way of anything, and not to be taken off for it) */
 }
}
