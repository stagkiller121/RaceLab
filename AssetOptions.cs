using System;
using System.IO;
using System.Collections.Generic;
using ColossalFramework.UI;
using ICities;
using UnityEngine;
namespace CitiesStreetRacing {
 public sealed class AssetChoice {public string Name;public int Chance;}
 // Which car models may street race. Each loaded passenger-car model has a chance (0 = never races, 100 = always
 // eligible); models you have not set use the default chance. "Can race" is simply chance > 0.
 public static class Assets {
  static readonly Dictionary<string,int> weights=new Dictionary<string,int>();static readonly object gate=new object();
  public static volatile AssetChoice[] Choices=new AssetChoice[0];public static volatile VehicleInfo[] Loaded=new VehicleInfo[0];public static volatile int DefaultChance=20;
  static readonly string file=CitiesStreetRacing.Plat.Data("StreetRacing.assets");
  // File: version 1 = count + (name, chance); version 2 = default chance, then the same list.
  public static void Read(){lock(gate){weights.Clear();try{if(File.Exists(file))using(BinaryReader r=new BinaryReader(File.OpenRead(file))){int version=r.ReadInt32();if(version!=1&&version!=2)return;if(version==2)DefaultChance=Math.Max(0,Math.Min(100,r.ReadInt32()));int n=r.ReadInt32();if(n<0||n>4096)throw new InvalidDataException("Asset count");for(int i=0;i<n;i++){string name=r.ReadString();int chance=r.ReadInt32();weights[name]=Math.Max(0,Math.Min(100,chance));}}}catch(Exception ex){Debug.LogWarning("[StreetRacing] Asset settings: "+ex.Message);}Publish();}}
  static void Publish(){List<AssetChoice> a=new List<AssetChoice>();foreach(KeyValuePair<string,int> p in weights)a.Add(new AssetChoice{Name=p.Key,Chance=p.Value});Choices=a.ToArray();}
  public static int Chance(string name){foreach(AssetChoice c in Choices)if(c.Name==name)return c.Chance;return DefaultChance;}
  public static bool CanRace(string name){return Chance(name)>0;}
  public static void Set(string name,int chance){lock(gate){weights[name]=Math.Max(0,Math.Min(100,chance));Publish();}}
  static void SetAll(int chance){lock(gate){foreach(VehicleInfo v in Loaded)weights[v.name]=chance;Publish();}}
  static void ResetAll(){lock(gate){weights.Clear();Publish();}}
  public static void Save(){lock(gate)try{SafeFile.Binary(file,w=>{w.Write(2);w.Write(DefaultChance);w.Write(weights.Count);foreach(KeyValuePair<string,int> p in weights){w.Write(p.Key);w.Write(p.Value);}});}catch(Exception ex){Debug.LogWarning("[StreetRacing] Asset save: "+ex.Message);}}
  public static bool Eligible(VehicleInfo v){return v!=null&&v.m_generatedInfo!=null&&(v.m_vehicleType&VehicleInfo.VehicleType.Car)!=0&&(v.m_trailers==null||v.m_trailers.Length==0)&&(v.m_vehicleAI is PassengerCarAI||false)&&CanRace(v.name);}
  internal static bool Model(VehicleInfo v){return v!=null&&v.m_generatedInfo!=null&&(v.m_vehicleType&VehicleInfo.VehicleType.Car)!=0&&(v.m_trailers==null||v.m_trailers.Length==0)&&v.m_vehicleAI is PassengerCarAI;}
  public static void Refresh(){List<VehicleInfo> list=new List<VehicleInfo>();for(uint i=0;i<PrefabCollection<VehicleInfo>.LoadedCount();i++){VehicleInfo v=PrefabCollection<VehicleInfo>.GetLoaded(i);if(Model(v)&&!v.name.StartsWith("RaceLab."))list.Add(v);}list.Sort(delegate(VehicleInfo a,VehicleInfo b){return string.Compare(a.name,b.name,StringComparison.OrdinalIgnoreCase);});Loaded=list.ToArray();}
  static int Allowed(){int n=0;foreach(VehicleInfo v in Loaded)if(CanRace(v.name))n++;return n;}
 }
}
