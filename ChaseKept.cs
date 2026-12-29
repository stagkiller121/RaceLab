using System;
using System.Collections.Generic;
using System.IO;
using ColossalFramework.UI;
using ICities;
using UnityEngine;
namespace CitiesStreetRacing {
 // v34 (user: "when a player saves while their Cim is being chased by police, when they reload the save later on, the police and Cim are
 // in the same place when they were chasing"). While the police are after the player's car (racer mode, or the chase in the city:
 // RacerModeLoose.cs) what it takes to put it all back is written down ten times a second; a save, whoever asks for it, takes the last
 // of these. A loaded city goes on with it as a chase in the city: the camera is on the car, "Take the wheel" is on the plate.

 // One car of it.
 public struct RmHuntCar {public string Model;public Vector3 P,V;public float Yaw,Damage,Tank,Posted;public ushort City;public bool Plain;} // City: the city's own patrol it was; Posted: seconds it still stands at a roadblock
 public sealed class RmChased {
  public const int Version=1,Most=24;
  public RmHuntCar Me;public readonly List<RmHuntCar> Cops=new List<RmHuntCar>();
  public float Heat,Since,Unseen,Held;public int Incidents,Level,Least=1;public bool Met,NoCim,Air;public Vector3 AirP,AirV;public float AirYaw;
  static void Put(BinaryWriter w,Vector3 p){w.Write(p.x);w.Write(p.y);w.Write(p.z);}
  static void Put(BinaryWriter w,RmHuntCar c){w.Write(c.Model??"");Put(w,c.P);Put(w,c.V);w.Write(c.Yaw);w.Write(c.Damage);w.Write(c.Tank);w.Write(c.Posted);w.Write(c.City);w.Write(c.Plain);}
  public byte[] Write(){using(MemoryStream s=new MemoryStream(1024))using(BinaryWriter w=new BinaryWriter(s)){w.Write(Version);Put(w,Me);w.Write(Heat);w.Write(Since);w.Write(Unseen);w.Write(Held);w.Write(Incidents);w.Write(Level);w.Write(Least);w.Write(Met);w.Write(NoCim);w.Write(Air);Put(w,AirP);Put(w,AirV);w.Write(AirYaw);int n=Math.Min(Most,Cops.Count);w.Write(n);for(int i=0;i<n;i++)Put(w,Cops[i]);w.Flush();return s.ToArray();}}
  static bool Fine(Vector3 p,float most){return RmMath.Ok(p)&&Math.Abs(p.x)<most&&Math.Abs(p.y)<most&&Math.Abs(p.z)<most;}
  static Vector3 Vec(BinaryReader r){return new Vector3(r.ReadSingle(),r.ReadSingle(),r.ReadSingle());}
  static float In(BinaryReader r,float lo,float hi){float f=r.ReadSingle();return RmMath.Ok(f)?Math.Max(lo,Math.Min(hi,f)):lo;}
  static bool Car(BinaryReader r,out RmHuntCar c){c=new RmHuntCar{Model=r.ReadString(),P=Vec(r),V=Vec(r)};c.Yaw=In(r,-10f,10f);c.Damage=In(r,0f,.95f);c.Tank=In(r,0f,120f);c.Posted=In(r,0f,120f);c.City=r.ReadUInt16();c.Plain=r.ReadBoolean();if(!Fine(c.V,130f))c.V=Vector3.zero;return c.Model.Length>0&&Fine(c.P,9000f);}
  // Null: none, or not one that can be read (nothing is put back then; the city is as it was).
  public static RmChased Read(byte[] b){if(b==null||b.Length<8)return null;try{using(BinaryReader r=new BinaryReader(new MemoryStream(b))){if(r.ReadInt32()!=Version)return null;RmChased h=new RmChased();if(!Car(r,out h.Me))return null;h.Heat=In(r,RmWanted.Start,120f);h.Since=In(r,0f,36000f);h.Unseen=In(r,0f,600f);h.Held=In(r,0f,RmWanted.Bust*.5f);h.Incidents=Math.Max(0,Math.Min(999,r.ReadInt32()));h.Level=Math.Max(1,Math.Min(5,r.ReadInt32()));h.Least=Math.Max(1,Math.Min(5,r.ReadInt32()));
     h.Met=r.ReadBoolean();h.NoCim=r.ReadBoolean();h.Air=r.ReadBoolean();h.AirP=Vec(r);h.AirV=Vec(r);h.AirYaw=In(r,-10f,10f);if(!Fine(h.AirP,9000f)||!Fine(h.AirV,130f))h.Air=false;int n=r.ReadInt32();if(n<0||n>Most)return null;for(int i=0;i<n;i++){RmHuntCar c;if(Car(r,out c)&&(c.P-h.Me.P).sqrMagnitude<3000f*3000f)h.Cops.Add(c);}return h;}}catch(Exception){return null;}}
  // The chase as it stood, put into this racer's record.
  public void Into(RmWanted w){w.Clear(0f);w.Least=Least;w.Heat=Heat;w.Begin();w.Heat=Heat;w.Since=Since;w.Unseen=Math.Min(Unseen,w.Evade*.7f);w.Held=Held;w.Incidents=Incidents;w.Level=Level;w.Met=Met;} /* (nobody got away, or was caught, while the city was loading) */

  // ---- between the threads ----
  public static volatile byte[] Now;     // the chase going on (null: none), written by the main thread
  public static volatile byte[] Pending; // out of the save, until it is put back
  public static byte[] ToSave{get{byte[] p=Pending;return p??Now;}} // (saved again before it was put back: it stays)
 }

 public sealed class HuntSave:SerializableDataExtensionBase {
  const string Key="RaceLab.Hunt.v1";
  public override void OnSaveData(){if(TwoCopies.Down)return;try{byte[] b=RmChased.ToSave;if(b!=null)serializableDataManager.SaveData(Key,b);else if(serializableDataManager.LoadData(Key)!=null)serializableDataManager.EraseData(Key);}catch(Exception ex){Debug.LogError("[RaceLab] The police chase, saving: "+ex);}}
  public override void OnLoadData(){RmChased.Now=RmChased.Pending=null;if(Mp.Coming)return; /* (v35: somebody else's city: their chase) */try{RmChased.Pending=serializableDataManager.LoadData(Key);}catch(Exception ex){RmChased.Pending=null;Debug.LogError("[RaceLab] The police chase, loading: "+ex);}}
 }

 public sealed partial class RacerMode {
  float keptAt,huntTry,huntFor;
  // Once a frame, from Update, whether racer mode is on or not.
  void HuntTick(){if(RmChased.Pending!=null&&!Out){TakeUp();return;}if(Time.unscaledTime<keptAt&&Time.unscaledTime>keptAt-1f)return;keptAt=Time.unscaledTime+.1f;
   if(!Out||me==null||city==null||!Police||!me.Law.Chased||bustFor>0f||looseCaught&&Loose||Theirs||!me.C.Sane){RmChased.Now=null;return;}try{RmChased.Now=HuntNow().Write();}catch(Exception){RmChased.Now=null;}}
  static RmHuntCar HuntCar(Ride r){return new RmHuntCar{Model=r.Info.name,P=r.C.P,V=r.C.V,Yaw=r.C.Yaw,Damage=r.C.Damage,Tank=r.C.Tank,Posted=r.Posted,City=r.City,Plain=r.Plain};}
  RmChased HuntNow(){RmWanted w=me.Law;RmChased h=new RmChased{Me=HuntCar(me),Heat=w.Heat,Since=w.Since,Unseen=w.Unseen,Held=w.Held,Incidents=w.Incidents,Level=w.Level,Least=w.Least,Met=w.Met,NoCim=PlayerLife.View==null,Air=airOn&&!airOff,AirP=lawAir.P,AirV=lawAir.V,AirYaw=lawAir.Yaw};
   foreach(Ride c in cops)if(c.Quarry==me&&c.C.Sane&&!c.C.Blown&&h.Cops.Count<RmChased.Most)h.Cops.Add(HuntCar(c));return h;}

  // The city has been loaded: the chase goes on where it was. Tried until the city is ready for it (a window may still be open), then given up.
  void TakeUp(){if(Time.unscaledTime<huntTry&&Time.unscaledTime>huntTry-5f)return;huntTry=Time.unscaledTime+.5f;if(!Street.Active||!LoadingManager.exists||!LoadingManager.instance.m_loadingComplete){huntFor=0f;return;}
   RmChased h=RmChased.Read(RmChased.Pending);if(h==null||!Police||PoliceCar()==null){RmChased.Pending=null;return;}VehicleInfo v=PrefabCollection<VehicleInfo>.FindLoaded(h.Me.Model);if(v==null||v.m_generatedInfo==null){RmChased.Pending=null;CrashRecorder.Step("the saved chase: its car isn't here any more");return;}
   bool ready=Why()==null&&ToolsModifierControl.cameraController!=null&&Camera.main!=null;if(ready&&!PlayerLife.MayEnter()){if(h.NoCim)PlayerLife.DriveAnyway();else ready=false;}if(!ready){if((huntFor+=.5f)>90f){RmChased.Pending=null;CrashRecorder.Step("the saved chase: the city wasn't ready for it");}return;}
   RmChased.Pending=null;huntFor=0f;CrashRecorder.Step("the saved chase goes on");CameraController c=ToolsModifierControl.cameraController;bool still=SimulationManager.instance.SimulationPaused;string model=Model;
   Settle(c,h.Me.P,h.Me.Yaw*Mathf.Rad2Deg,220f);lent=v;PlayerLife.placed=true;try{Enter();}finally{lent=null;PlayerLife.placed=false;}if(!On)return;
   try{Put(me,h.Me);me.C.Yaw=h.Me.Yaw;safe=h.Me.P;safeYaw=h.Me.Yaw;city.Focus=h.Me.P;h.Into(me.Law);int n=0;foreach(RmHuntCar k in h.Cops)if(cops.Count<MostUnits&&Unit_(k))n++;if(h.Air&&Copter()!=null){lawAir=new RmHeliFlight{P=h.AirP,V=h.AirV,Yaw=h.AirYaw};airOn=true;airOff=false;airGone=0f;}CrashRecorder.Step(n+" police cars behind it, as saved");}
   catch(Exception ex){Debug.LogError("[RaceLab] The saved chase: "+ex);}
   Leave(false);if(Loose){follow=true;followAt=Vector3.zero;}else CrashRecorder.Step("the saved chase could not go on");Model=model;Try(delegate{SimulationManager.instance.SimulationPaused=still;});}
  static void Put(Ride r,RmHuntCar k){r.C.P=k.P+Vector3.up*.05f;r.C.V=k.V;r.C.Yaw=k.Yaw;r.C.Damage=k.Damage;r.C.Tank=Math.Min(k.Tank,r.C.Full);r.Drawn=r.C.P;r.Turned=r.C.Rot;}
  // A police car of it: the city's own patrol when that one is still about, else one of ours of the same model.
  bool Unit_(RmHuntCar k){Ride r=null;if(k.City!=0&&k.City<VehicleManager.MAX_VEHICLE_COUNT&&!k.Plain){VehicleInfo own=VehicleManager.instance.m_vehicles.m_buffer[k.City].Info;if(own!=null&&own.name==k.Model&&Free(k.City))r=Enlist(new RmMover{Id=k.City,Info=own,P=k.P,Was=k.P,V=k.V,Yaw=k.Yaw,Size=SizeOf(own)},me);}
   if(r==null){VehicleInfo v=PrefabCollection<VehicleInfo>.FindLoaded(k.Model);if(v==null||v.m_generatedInfo==null)v=PoliceCar(me.Law.Level);if(v==null)return false;r=Make(v,k.Plain?PlainPaints[rnd.Next(PlainPaints.Length)]:Own(v),k.P,k.Yaw,"Police",null,true);r.Plain=k.Plain;cops.Add(r);r.Well=k.P;r.WellYaw=k.Yaw;Arm(r,me,false);}
   Put(r,k);r.Posted=k.Posted;return true;}
 }
}
