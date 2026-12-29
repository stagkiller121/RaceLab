using System;
using System.IO;
using ICities;
using UnityEngine;
namespace CitiesStreetRacing {
 public sealed class SprintSave:SerializableDataExtensionBase {
  public override void OnSaveData(){if(TwoCopies.Down)return;try{RmHooks.BeforeSave();}catch(Exception ex){Debug.LogError("[RaceLab] Racer mode, before saving: "+ex);}if(Street.Pending!=null)return;try{serializableDataManager.SaveData("StreetRacing.Sprints.v1",Street.Write());}catch(Exception ex){Debug.LogError("[StreetRacing] Sprint save: "+ex);}}
  public override void OnLoadData(){Street.Pending=null;if(Mp.Coming)return;Street.Pending=serializableDataManager.LoadData("StreetRacing.Sprints.v1");}
 }
 public static partial class Street {
  internal static byte[] Pending;
  // Version 2: any number of racers per race (version 1 saves held exactly two and are still read).
  internal static byte[] Write(){using(MemoryStream s=new MemoryStream())using(BinaryWriter w=new BinaryWriter(s)){w.Write(2);System.Collections.Generic.List<Sprint> keep=races.FindAll(x=>x.Format!=HeatFormat.Chase); /* (a chase run goes on as its pursuits, which are saved) */w.Write(keep.Count);foreach(Sprint r in keep){w.Write(clock-r.Start);CityDrama.SaveIO.Vector(w,r.Goal);w.Write(float.IsInfinity(r.ReportAt)?-1f:Math.Max(0,r.ReportAt-clock));w.Write(r.Cars.Count);foreach(Racer c in r.Cars){w.Write(c.Car);w.Write(c.Prefab);w.Write(c.Citizen);w.Write(c.Distance);}}return s.ToArray();}}
  internal static void Restore(){byte[] bytes=Pending;Pending=null;if(bytes==null)return;try{using(BinaryReader r=new BinaryReader(new MemoryStream(bytes))){int version=r.ReadInt32();int n=CityDrama.SaveIO.Count(r,6);
    for(int i=0;i<n;i++){Sprint s=new Sprint{ReportAt=float.PositiveInfinity};
     if(version==1){ushort a=r.ReadUInt16(),b=r.ReadUInt16(),pa=r.ReadUInt16(),pb=r.ReadUInt16();uint ca=r.ReadUInt32(),cb=r.ReadUInt32();s.Start=clock-CityDrama.Rules.Clamp(r.ReadSingle(),0,120,0);float da=CityDrama.Rules.Clamp(r.ReadSingle(),0,1500,0),db=CityDrama.Rules.Clamp(r.ReadSingle(),0,1500,0);s.Goal=CityDrama.SaveIO.Vector(r);
      s.Cars.Add(new Racer{Car=a,Prefab=pa,Citizen=ca,Distance=da});s.Cars.Add(new Racer{Car=b,Prefab=pb,Citizen=cb,Distance=db});}
     else if(version==2){s.Start=clock-CityDrama.Rules.Clamp(r.ReadSingle(),0,120,0);s.Goal=CityDrama.SaveIO.Vector(r);float report=r.ReadSingle();if(report>=0)s.ReportAt=clock+Math.Min(report,30);int m=CityDrama.SaveIO.Count(r,4);for(int k=0;k<m;k++)s.Cars.Add(new Racer{Car=r.ReadUInt16(),Prefab=r.ReadUInt16(),Citizen=r.ReadUInt32(),Distance=CityDrama.Rules.Clamp(r.ReadSingle(),0,1500,0)});}
     else throw new InvalidDataException("Sprint version");
     s.Cars.RemoveAll(delegate(Racer c){return !Live(c.Car,c.Prefab,c.Citizen);});
     foreach(Racer c in s.Cars)c.Last=VehicleManager.instance.m_vehicles.m_buffer[c.Car].GetLastFramePosition();if(s.Cars.Count>=2){foreach(Racer c in s.Cars)Join(c);races.Add(s);}}}
   Count=races.Count;PublishRacers();}catch(Exception ex){Debug.LogError("[StreetRacing] Sprint restore: "+ex);}}
 }
}
