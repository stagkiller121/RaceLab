using System;
using System.Collections.Generic;
using System.IO;
using HarmonyLib;
using UnityEngine;
using Ui=CitiesStreetRacing.Ui;using UiExtras=CitiesStreetRacing.UiExtras;

namespace CitiesRaceLab {
 // 2026-10-18 (user): randomized but balanced car specs, racing lines that use the whole track, more control over which
 // cars race, drag races and dirt races (LabRaces.cs).
 public static class SpecRules {
  // Four stats around 1.0 that sum to zero deviation: a car that is faster in a straight line pays for it elsewhere,
  // so no car is predictably quicker. spread: the largest deviation (0..0.2).
  public static float[] Balanced(int seed,float spread){System.Random r=new System.Random(seed);float[] d=new float[4];float mean=0;for(int i=0;i<4;i++){d[i]=(float)(r.NextDouble()*2-1);mean+=d[i];}mean/=4;float max=0;
   for(int i=0;i<4;i++){d[i]-=mean;max=Math.Max(max,Math.Abs(d[i]));}float k=max>1e-4f?spread/max:0;float[] m=new float[4];for(int i=0;i<4;i++)m[i]=1+d[i]*k;return m;} // speed, acceleration, braking, cornering
  public static string Describe(float[] m){if(m==null)return "";return "speed "+Pct(m[0])+", launch "+Pct(m[1])+", brakes "+Pct(m[2])+", corners "+Pct(m[3]);}
  static string Pct(float v){int p=(int)Math.Round((v-1)*100);return (p>=0?"+":"")+p+"%";}
 }
 public static class LineRules {
  public const float Margin=.6f,MaxStep=.35f;
  // Lateral target (metres from the centre, + = right of travel) for the racing line: inside of the coming bend,
  // scaled by how sharp it is; turn: signed bend (+ = right turn, radians over the look-ahead).
  public static float Racing(float turn,float room){float k=Mathf.Clamp(Mathf.Abs(turn)/.6f,0,1);return Mathf.Sign(turn)*room*k*.85f;}
  // Overtaking: pass on the side with more room, beside the car ahead.
  public static float Pass(float aheadOffset,float room,float carWidth){float right=aheadOffset+carWidth+Margin,left=aheadOffset-carWidth-Margin;bool rightOk=right<=room,leftOk=left>=-room;if(rightOk&&(!leftOk||room-aheadOffset>=aheadOffset+room))return right;if(leftOk)return left;return Mathf.Clamp(right,-room,room);}
  public static float Step(float desired,float current){return Mathf.Clamp((desired-current)*.35f,-MaxStep,MaxStep);}
 }
 public static class ExtraOptions {
  public static volatile bool Specs=true,Lines=true;public static volatile float Spread=.08f;
  static readonly string file=CitiesStreetRacing.Plat.Data("RaceLab.extras");
  public static void Read(){try{if(!File.Exists(file))return;using(BinaryReader r=new BinaryReader(File.OpenRead(file))){if(r.ReadInt32()!=1)return;Specs=r.ReadBoolean();Lines=r.ReadBoolean();Spread=Mathf.Clamp(r.ReadSingle(),0,.2f);}}catch(Exception ex){Debug.LogWarning("[RaceLab] Extras: "+ex.Message);}}
  public static void Save(){try{CitiesStreetRacing.SafeFile.Binary(file,w=>{w.Write(1);w.Write(Specs);w.Write(Lines);w.Write(Spread);});}catch(Exception ex){Debug.LogWarning("[RaceLab] Extras save: "+ex.Message);}}
  public static void Draw(){bool s=Specs,l=Lines;float sp=Spread;Specs=Ui.Switch(Specs,"Every car is built a little differently","New each race and always fair: a car that is faster on the straight pays for it somewhere else.");
   if(Specs||Ui.Finding)Spread=Ui.Slider("How different",Spread,0f,.2f,"\u00b1"+(int)(Spread*100f+.5f)+"%",null,.08f);Lines=Ui.Switch(Lines,"Racing lines","Cars use the whole width of the track: the inside of bends, passing on either side, defending.");
   if(s!=Specs||l!=Lines||sp!=Spread)UiExtras.Soon(Save);}
 }
 public static partial class RaceDirector {
  // per-car specs for this race (set when the driver is first tracked)
  internal static void ApplySpecs(object driver){Driver d=(Driver)driver;if(!ExtraOptions.Specs||d.Spec!=null)return;int seed=(int)(EventManager.instance.m_events.m_buffer[d.Event].m_createdFrame*2654435761u)^(d.Car*40503)^d.Key.GetHashCode();
   d.Spec=SpecRules.Balanced(seed,ExtraOptions.Spread);} // applied live in CarStep (Base* stay the game's values, restored after the race)
  internal static float Sp(object driver,int i){Driver d=(Driver)driver;return d.Spec==null?1f:d.Spec[i];}
  // ---- racing lines (RaceCarAI.SimulationStep postfix) ----
  static readonly CitiesStreetRacing.ById<float> room=new CitiesStreetRacing.ById<float>(),roomAt=new CitiesStreetRacing.ById<float>();
  public static void LinePostfix(ushort vehicleID,ref Vehicle vehicleData,ref Vehicle.Frame frameData){if(!ExtraOptions.Lines)return;try{Line(vehicleID,ref vehicleData,ref frameData);}catch(Exception){}}
  static void Line(ushort id,ref Vehicle v,ref Vehicle.Frame f){Driver d;if(!drivers.TryGetValue(id,out d)||d.Retired||d.PitStage!=0||RoadDrama.CrashEngine.OwnsLocal(id)||CitiesStreetRacing.RaceEngine.Drives(id))return;Meeting m;if(meetings.TryGetValue(d.Event,out m)&&Current(m)!=Flag.Green)return;
   RaceEventData race=EventManager.instance.m_events.m_buffer[d.Event].m_raceEventData;if(race==null||race.m_trackPath==null||race.m_trackPathLength<8||race.m_state!=RaceState.EventInProgress)return;
   Vector3 vel=f.m_velocity;vel.y=0;if(vel.sqrMagnitude<4f)return;int n=race.m_trackPathLength,i=d.Racer.m_pathIndex%n;Vector3 p0=race.m_trackPath[i],p1=race.m_trackPath[(i+2)%n],p2=race.m_trackPath[(i+8)%n];
   Vector3 dir=p1-p0;dir.y=0;if(dir.sqrMagnitude<.01f)return;dir.Normalize();Vector3 ahead=p2-p1;ahead.y=0;if(ahead.sqrMagnitude<.01f)ahead=dir;ahead.Normalize();
   float turn=Mathf.Asin(Mathf.Clamp(dir.x*ahead.z-dir.z*ahead.x,-1,1))*-1f; // + = right turn
   Vector3 right=new Vector3(dir.z,0,-dir.x);float half=Room(id,f.m_position);float carW=v.Info!=null&&v.Info.m_generatedInfo!=null?v.Info.m_generatedInfo.m_size.x*.5f:1f;float space=Math.Max(0,half-carW-LineRules.Margin);if(space<.3f)return;
   Vector3 centre=CentreAt(f.m_position,p0,dir);float current=Vector3.Dot(f.m_position-centre,right);float desired=LineRules.Racing(turn,space);
   // the car ahead (same event, within 18 m in front, overlapping): pass it on the open side
   foreach(Driver o in drivers.Values){if(o==d||o.Event!=d.Event||o.Retired)continue;ref Vehicle ov=ref VehicleManager.instance.m_vehicles.m_buffer[o.Car];Vector3 rel=ov.GetLastFramePosition()-f.m_position;rel.y=0;float fwd=Vector3.Dot(rel,dir);
    if(fwd>1f&&fwd<18f){float lat=Vector3.Dot(ov.GetLastFramePosition()-centre,right);if(Math.Abs(lat-current)<carW*2.2f){desired=LineRules.Pass(lat,space,carW*2f);break;}}
    if(fwd<-1f&&fwd>-10f&&d.Aggression>.6f){float lat=Vector3.Dot(ov.GetLastFramePosition()-centre,right);desired=Mathf.Clamp(Mathf.Lerp(desired,lat,.5f),-space,space);}} // defend
   float step=LineRules.Step(desired,current);if(Math.Abs(step)<.01f)return;f.m_position+=right*step;}
  static Vector3 CentreAt(Vector3 p,Vector3 pathPoint,Vector3 dir){NetManager nm=NetManager.instance;int x=Mathf.Clamp((int)(p.x/64+135),0,269),z=Mathf.Clamp((int)(p.z/64+135),0,269);float best=144f;Vector3 c=pathPoint+dir*Vector3.Dot(p-pathPoint,dir);bool found=false;
   for(int dz=-1;dz<=1;dz++)for(int dx=-1;dx<=1;dx++){int a=x+dx,b=z+dz;if(a<0||b<0||a>269||b>269)continue;ushort id=nm.m_segmentGrid[b*270+a];int guard=0;while(id!=0&&guard++<4096){ushort here=id;NetSegment s=nm.m_segments.m_buffer[id];id=s.m_nextGridSegment;if(s.Info==null||(s.m_flags&NetSegment.Flags.Created)==0)continue;
     Vector3 q=nm.m_segments.m_buffer[here].GetClosestPosition(p);float d=(q-p).sqrMagnitude;if(d<best&&Math.Abs(q.y-p.y)<3f){best=d;c=q;found=true;}}}
   return c;}
  static float Room(ushort id,Vector3 p){float r,at;if(room.TryGetValue(id,out r)&&roomAt.TryGetValue(id,out at)&&Clock-at<1f)return r;NetManager nm=NetManager.instance;int x=Mathf.Clamp((int)(p.x/64+135),0,269),z=Mathf.Clamp((int)(p.z/64+135),0,269);float best=144f;r=0;
   for(int dz=-1;dz<=1;dz++)for(int dx=-1;dx<=1;dx++){int a=x+dx,b=z+dz;if(a<0||b<0||a>269||b>269)continue;ushort sid=nm.m_segmentGrid[b*270+a];int guard=0;while(sid!=0&&guard++<4096){ushort here=sid;NetSegment s=nm.m_segments.m_buffer[sid];sid=s.m_nextGridSegment;if(s.Info==null||(s.m_flags&NetSegment.Flags.Created)==0)continue;
     Vector3 q=nm.m_segments.m_buffer[here].GetClosestPosition(p);float d=(q-p).sqrMagnitude;if(d<best&&Math.Abs(q.y-p.y)<3f){best=d;r=s.Info.m_pavementWidth>0?s.Info.m_halfWidth-s.Info.m_pavementWidth:s.Info.m_halfWidth;}}}
   room[id]=r;roomAt[id]=Clock;return r;}
  internal static void InstallExtras(Harmony h){Type[] sig={typeof(ushort),typeof(Vehicle).MakeByRefType(),typeof(Vehicle.Frame).MakeByRefType(),typeof(ushort),typeof(Vehicle).MakeByRefType(),typeof(int)};
   h.Patch(typeof(RaceCarAI).GetMethod("SimulationStep",sig),postfix:new HarmonyMethod(typeof(RaceDirector).GetMethod("LinePostfix")));}
 }
}
