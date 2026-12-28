using System;
using System.IO;
using System.Collections.Generic;
using ICities;
using UnityEngine;
using Ic=CitiesStreetRacing.Ic;using Ui=CitiesStreetRacing.Ui;using UiExtras=CitiesStreetRacing.UiExtras;
namespace CitiesRaceLab {
 public sealed class AssetChoice {public string Name;public int Chance;}
 public static class Assets {
  static readonly Dictionary<string,int> weights=new Dictionary<string,int>();static readonly object gate=new object();
  public static volatile AssetChoice[] Choices=new AssetChoice[0];public static volatile VehicleInfo[] Loaded=new VehicleInfo[0];
  static string search="",searchBox="";static Vector2 scroll;static Action pending; // (a click's change waits for the next Layout: the controls match between Layout and the event)
  static readonly string file=CitiesStreetRacing.Plat.Data("RaceLab.assets");
  public static void Read(){lock(gate){weights.Clear();try{if(File.Exists(file))using(BinaryReader r=new BinaryReader(File.OpenRead(file))){if(r.ReadInt32()!=1)return;int n=r.ReadInt32();if(n<0||n>4096)throw new InvalidDataException("Asset count");for(int i=0;i<n;i++){string name=r.ReadString();int chance=r.ReadInt32();weights[name]=Math.Max(0,Math.Min(100,chance));}}}catch(Exception ex){Debug.LogWarning("[RaceLab] Asset settings: "+ex.Message);}Publish();}}
  static void Publish(){List<AssetChoice> a=new List<AssetChoice>();foreach(KeyValuePair<string,int> p in weights)a.Add(new AssetChoice{Name=p.Key,Chance=p.Value});Choices=a.ToArray();}
  public static int Chance(string name){foreach(AssetChoice c in Choices)if(c.Name==name)return c.Chance;return 0;}
  public static void Set(string name,int chance){lock(gate){weights[name]=Math.Max(0,Math.Min(100,chance));Publish();}}
  public static void Save(){lock(gate)try{CitiesStreetRacing.SafeFile.Binary(file,w=>{w.Write(1);w.Write(weights.Count);foreach(KeyValuePair<string,int> p in weights){w.Write(p.Key);w.Write(p.Value);}});}catch(Exception ex){Debug.LogWarning("[RaceLab] Asset save: "+ex.Message);}}
  public static bool Eligible(VehicleInfo v){return v!=null&&v.m_generatedInfo!=null&&(v.m_vehicleType&VehicleInfo.VehicleType.Car)!=0&&(v.m_trailers==null||v.m_trailers.Length==0)&&(v.m_vehicleAI is PassengerCarAI||v.m_vehicleAI is RaceCarAI);}
  public static void Refresh(){List<VehicleInfo> list=new List<VehicleInfo>();for(uint i=0;i<PrefabCollection<VehicleInfo>.LoadedCount();i++){VehicleInfo v=PrefabCollection<VehicleInfo>.GetLoaded(i);if(Eligible(v)&&!v.name.StartsWith("RaceLab."))list.Add(v);}list.Sort(delegate(VehicleInfo a,VehicleInfo b){return string.Compare(a.name,b.name,StringComparison.OrdinalIgnoreCase);});Loaded=list.ToArray();}
  public static void Options(UIHelperBase helper){UIHelperBase g=helper.AddGroup("Custom vehicle assets (load a city to list assets)");VehicleInfo[] a=Loaded;if(a.Length==0){g.AddButton("Refresh loaded vehicle list",Refresh);return;}string[] names=new string[a.Length];for(int i=0;i<a.Length;i++)names[i]=a[i].name;int selected=0;g.AddDropdown("Vehicle asset",names,0,delegate(int value){selected=value;});g.AddSlider("Participation chance / selection weight (%)",0,100,1,20,delegate(float value){Set(a[selected].name,(int)value);Save();});g.AddButton("Apply/save vehicle choices",delegate{Save();RaceAssets.Build();});}
  static bool onlyChosen;
  // 2026-10-18: pick the race cars from every stock and Workshop car: in or out with one click, everything shown at once, a filter for the chosen ones.
  // v20: the panel's own controls; saved by itself a moment after the last change. The rows are made again when something changed, at the layout pass.
  sealed class Row {internal string Id,Name;internal int Chance;}
  static Row[] rows=new Row[0];static AssetChoice[] rowsOf;static VehicleInfo[] rowsFrom;static string rowsFor="";static bool rowsOnly;static int pool;
  static void Rows(){if(rowsOf==Choices&&rowsFrom==Loaded&&rowsFor==search&&rowsOnly==onlyChosen)return;rowsOf=Choices;rowsFrom=Loaded;rowsFor=search;rowsOnly=onlyChosen;List<Row> l=new List<Row>();pool=0;
   lock(gate){foreach(int c in weights.Values)if(c>0)pool++;foreach(VehicleInfo v in rowsFrom){if(v==null)continue;string name=Pretty(v);if(search.Length>0&&v.name.IndexOf(search,StringComparison.OrdinalIgnoreCase)<0&&name.IndexOf(search,StringComparison.OrdinalIgnoreCase)<0)continue;int c;weights.TryGetValue(v.name,out c);if(onlyChosen&&c==0)continue;l.Add(new Row{Id=v.name,Name=name+(v.m_vehicleAI is RaceCarAI?"  (race car)":""),Chance=c});}}rows=l.ToArray();}
  static void Many(bool on){lock(gate){foreach(Row r in rows)if(!on)weights[r.Id]=0;else if(r.Chance==0)weights[r.Id]=50;Publish();}UiExtras.Soon(Keep);}
  static void Keep(){Save();if(RaceControls.Live!=null)RaceAssets.Republish();} // (not while the city is left)
  public static void Draw(){if(Event.current.type==EventType.Layout){search=searchBox.Trim();if(pending!=null){Action a=pending;pending=null;a();}Rows();}
   GUILayout.Label(pool==0?"None chosen: the Race Day cars race.":pool+(pool==1?" car":" cars")+" chosen, of "+Loaded.Length+" in the city.",Ui.Bold);
   searchBox=Ui.Field(searchBox,"Search by name",60);onlyChosen=Ui.Switch(onlyChosen,"Only the chosen ones");
   GUILayout.BeginHorizontal();if(Ui.Button(Ic.Plus,"Add all shown ("+rows.Length+")",Ui.Ghost))pending=delegate{Many(true);};if(Ui.Button(Ic.Minus,"Take out all shown",Ui.Ghost))pending=delegate{Many(false);};GUILayout.EndHorizontal();
   if(rows.Length==0)Ui.Empty(Ic.Car,Loaded.Length==0?"No cars yet":"No car like that",Loaded.Length==0?"They are listed when a city is loaded.":"Try another word, or show more than the chosen ones.");else{
    scroll=Ui.BeginScroll(scroll,GUILayout.Height(Ui.Px(420)));for(int i=0;i<rows.Length&&i<80;i++){Row r=rows[i];bool on=Ui.Switch(r.Chance>0,r.Name);if(on!=(r.Chance>0)){int want=on?50:0;pending=delegate{Set(r.Id,want);UiExtras.Soon(Keep);};}
     if(r.Chance>0){int to=Ui.IntSlider("How often it is picked",r.Chance,1,100,r.Chance.ToString(),null,50f);if(to!=r.Chance)pending=delegate{Set(r.Id,to);UiExtras.Soon(Keep);};}}
    if(rows.Length>80)Ui.Hint("The first 80 of "+rows.Length+" are listed: search to find the others.");Ui.EndScroll();}
   if(RaceAssets.Waiting>0)Ui.Hint(RaceAssets.Waiting+(RaceAssets.Waiting==1?" chosen car races":" chosen cars race")+" once you load the city again: the copies for the tracks are made while it loads.");}
  static string Pretty(VehicleInfo v){string n=v.name;int dot=n.IndexOf('.');if(dot>0){ulong id;if(ulong.TryParse(n.Substring(0,dot),out id))n=n.Substring(dot+1)+" (Workshop)";}return n.Replace("_Data","").Replace('_',' ');}
 }
}
