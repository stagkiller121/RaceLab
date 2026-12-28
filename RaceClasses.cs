using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
namespace CitiesStreetRacing {
 // Car classes for the RaceWay (v12, 2026-10-31; user: "you can deside which cars can be used in the race, such as: Class
 // A, Class B, Class C, Class S, or Class Rally ... And for the car classes, you can decide which cars in that class").
 // v14 (2026-11-02; user: "when the player has the Raceway DLC, they can use custom cars from the assets list ... and put
 // custom chosen vehicles in their own leagues or classes that they can custom name"): the player's own classes - as many
 // as they like, each with its own name, numbers and cars; S, A, B, C and Rally are the starting set and can be renamed,
 // changed or deleted like any other.
 // Each class has its performance on the racing engine (top speed band before the Top speed scale, acceleration,
 // handling, aggression) and the car models the player put in it; Rally cars run gravel tyres (RaceCourse.RallyGrip on
 // dirt). A model is in one class at most. Kept in "RaceLab Classes 2.txt" next to the game's other settings (v12's
 // "RaceLab Classes.txt" - class|model - is read once into the starting set).
 public sealed class CarClass {public string Name="";public float TopMin,TopMax,Accel,Handling,Aggression;public bool Rally;public readonly List<string> Cars=new List<string>();
  public CarClass Copy(string name){CarClass k=new CarClass{Name=name,TopMin=TopMin,TopMax=TopMax,Accel=Accel,Handling=Handling,Aggression=Aggression,Rally=Rally};return k;}}
 public static class RaceClasses {
  public const int S=0,A=1,B=2,C=3,Rally=4,Open=-1,Most=40;
  static CarClass[] Starting(){return new[]{
   new CarClass{Name="Class S",TopMin=13.5f,TopMax=15.5f,Accel=.9f,Handling=.86f,Aggression=.6f},
   new CarClass{Name="Class A",TopMin=12.2f,TopMax=13.6f,Accel=.78f,Handling=.8f,Aggression=.6f},
   new CarClass{Name="Class B",TopMin=11f,TopMax=12.3f,Accel=.66f,Handling=.72f,Aggression=.55f},
   new CarClass{Name="Class C",TopMin=9.6f,TopMax=11.1f,Accel=.52f,Handling=.62f,Aggression=.5f},
   new CarClass{Name="Class Rally",TopMin=11f,TopMax=12.6f,Accel=.74f,Handling=.76f,Aggression=.65f,Rally=true}};}
  static readonly List<CarClass> list=new List<CarClass>(Starting());static readonly object gate=new object();
  static CarClass[] snapshot;
  // every class, in order (a copy of the list: indexing and Length as before)
  public static CarClass[] All{get{lock(gate){if(snapshot==null)snapshot=list.ToArray();return snapshot;}}}
  public static int Count{get{lock(gate)return list.Count;}}
  static void Changed(){snapshot=null;}
  public static string Name(int c){CarClass[] a=All;return c>=0&&c<a.Length?a[c].Name:"Open (any class)";}
  public static bool IsRally(int c){CarClass[] a=All;return c>=0&&c<a.Length&&a[c].Rally;}
  static readonly string file=Path.Combine(ColossalFramework.IO.DataLocation.localApplicationData,"RaceLab Classes 2.txt"),oldFile=Path.Combine(ColossalFramework.IO.DataLocation.localApplicationData,"RaceLab Classes.txt");
  // The class a car model was put in (-1: none).
  public static int ClassOf(string model){if(string.IsNullOrEmpty(model))return -1;lock(gate){int c=Placed(model);return c>=0||!found.Contains(model)||not.Contains(model)?c:FirstRally();}}
  static int Placed(string model){for(int c=0;c<list.Count;c++)if(list[c].Cars.Contains(model))return c;return -1;}
  // v28: the rally cars the car book finds are in the rally class by themselves (the first class with gravel tyres), until the player
  // puts one somewhere else or takes it out (not). And a car the player puts in a rally class is a rally car everywhere (CarBook.Look).
  static readonly HashSet<string> found=new HashSet<string>(),not=new HashSet<string>();
  static int FirstRally(){for(int c=0;c<list.Count;c++)if(list[c].Rally)return c;return -1;}
  internal static void Detected(IEnumerable<string> models){lock(gate){found.Clear();foreach(string m in models)found.Add(m);}}
  internal static bool OnlyFound(string model){lock(gate)return found.Contains(model)&&Placed(model)<0;}
  internal static bool ByHand(string model){lock(gate){int c=Placed(model??"");return c>=0&&list[c].Rally;}}
  static void Move(string model,int cls){foreach(CarClass k in list)k.Cars.Remove(model);if(cls>=0&&cls<list.Count){list[cls].Cars.Add(model);not.Remove(model);}else if(found.Contains(model))not.Add(model);}
  public static void Put(string model,int cls){lock(gate){Move(model,cls);Changed();}CarBook.Again(model);Save();}
  public static void PutAll(IEnumerable<string> models,int cls){List<string> all=new List<string>(models);lock(gate){foreach(string m in all)Move(m,cls);Changed();}foreach(string m in all)CarBook.Again(m);Save();}
  public static string[] CarsIn(int cls){lock(gate){if(cls<0||cls>=list.Count)return new string[0];List<string> l=new List<string>(list[cls].Cars);if(found.Count>0&&cls==FirstRally())foreach(string m in found)if(!not.Contains(m)&&Placed(m)<0)l.Add(m);return l.ToArray();}}
  // ---- the player's own classes ----
  // A new class, its numbers taken from another (or the middle of the range); returns its index.
  public static int Create(string name,int like){lock(gate){if(list.Count>=Most)return -1;CarClass from=like>=0&&like<list.Count?list[like]:list.Count>0?list[Math.Min(B,list.Count-1)]:Starting()[B];
    list.Add(from.Copy(Unique(string.IsNullOrEmpty(name)?"My class":name.Trim(),-1)));Changed();}Save();return Count-1;}
  public static void Rename(int c,string name){if(string.IsNullOrEmpty(name)||name.Trim().Length==0)return;lock(gate){if(c<0||c>=list.Count)return;list[c].Name=Unique(name.Trim(),c);Changed();}Save();}
  static string Unique(string name,int self){string n=name;int k=2;bool taken;do{taken=false;for(int i=0;i<list.Count;i++)if(i!=self&&string.Equals(list[i].Name,n,StringComparison.OrdinalIgnoreCase)){taken=true;n=name+" "+k++;break;}}while(taken);return n;}
  // Deleted: its cars belong to no class; leagues and races that used it race any class (Open), the ones after it move up.
  public static void Delete(int c){lock(gate){if(c<0||c>=list.Count)return;list.RemoveAt(c);Changed();}
   foreach(RaceLeague lg in RaceLeagues.All){if(lg.Class==c)lg.Class=Open;else if(lg.Class>c)lg.Class--;}
   int now=RaceWay.ClassFor;RaceWay.ClassFor=now==c?Open:now>c?now-1:now;Save();}
  // A class's numbers changed in the panel.
  public static void Edit(int c,float topMin,float topMax,float accel,float handling,float aggression,bool rally){lock(gate){if(c<0||c>=list.Count)return;CarClass k=list[c];
    k.TopMin=Mathf.Clamp(Math.Min(topMin,topMax),6f,20f);k.TopMax=Mathf.Clamp(Math.Max(topMin,topMax),6f,20f);k.Accel=Mathf.Clamp01(accel);k.Handling=Mathf.Clamp(handling,.3f,.98f);k.Aggression=Mathf.Clamp01(aggression);k.Rally=rally;Changed();}Save();}
  // Back to S, A, B, C and Rally (their cars kept; classes past those are gone, their leagues race any class).
  public static void Reset(){lock(gate){Dictionary<string,int> keep=new Dictionary<string,int>();for(int c=0;c<list.Count&&c<5;c++)foreach(string m in list[c].Cars)keep[m]=c;list.Clear();list.AddRange(Starting());foreach(KeyValuePair<string,int> kv in keep)list[kv.Value].Cars.Add(kv.Key);Changed();}
   foreach(RaceLeague lg in RaceLeagues.All)if(lg.Class>=5)lg.Class=Open;if(RaceWay.ClassFor>=5)RaceWay.ClassFor=Open;Save();}
  // The car tier on the racing engine (0 slowest .. 3 fastest), from the class's top speed band.
  public static int Tier(CarClass k){float top=(k.TopMin+k.TopMax)*.5f;return top>=14f?3:top>=12.6f?2:top>=11.3f?1:0;}
  // A car's numbers in a class: top speed anywhere in the band, the rest +-12% round the class's.
  public static RacerStats Roll(int cls,Func<float> u){CarClass[] a=All;CarClass k=a.Length>0?a[Mathf.Clamp(cls,0,a.Length-1)]:Starting()[A];
   RacerStats s=new RacerStats{Class=Tier(k),Top=Mathf.Lerp(k.TopMin,k.TopMax,u()),Accel=Mathf.Clamp01(k.Accel*(.88f+.24f*u())),Handling=Mathf.Clamp(k.Handling*(.88f+.24f*u()),.3f,.98f),Aggression=Mathf.Clamp01(k.Aggression*(.88f+.24f*u()))};
   RacerRules.Setup(s,u(),u(),u(),u());if(k.Rally)s.Suspension=Mathf.Clamp01(s.Suspension*.6f+.1f);return s;}
  // ---- saved ----
  // CLASS|name|topMin|topMax|accel|handling|aggression|rally, then CAR|class|model for each of its cars.
  static string F(float v){return v.ToString("0.###",System.Globalization.CultureInfo.InvariantCulture);}
  public static void Save(){try{lock(gate){SafeFile.Text(file,w=>{w.WriteLine("# RaceLab classes 2");for(int c=0;c<list.Count;c++){CarClass k=list[c];
       w.WriteLine("CLASS|"+k.Name.Replace('|','/')+"|"+F(k.TopMin)+"|"+F(k.TopMax)+"|"+F(k.Accel)+"|"+F(k.Handling)+"|"+F(k.Aggression)+"|"+(k.Rally?1:0));foreach(string m in k.Cars)w.WriteLine("CAR|"+c+"|"+m);}foreach(string m in not)w.WriteLine("NOT|"+m);});}}
   catch(Exception ex){Debug.LogWarning("[RaceLab] Classes save: "+ex.Message);}}
  static float P(string s,float d){float v;return float.TryParse(s,System.Globalization.NumberStyles.Float,System.Globalization.CultureInfo.InvariantCulture,out v)?v:d;}
  public static void Read(){try{lock(gate){
     not.Clear();if(File.Exists(file)){List<CarClass> read=new List<CarClass>();
      foreach(string line in File.ReadAllLines(file)){string[] p=line.Split('|');
       if(p[0]=="CLASS"&&p.Length>=8){CarClass k=new CarClass{Name=p[1],TopMin=P(p[2],11f),TopMax=P(p[3],12.3f),Accel=P(p[4],.66f),Handling=P(p[5],.72f),Aggression=P(p[6],.55f),Rally=p[7]=="1"};if(k.TopMax<6f){k.TopMin=11f;k.TopMax=12.3f;}read.Add(k);}
       else if(p[0]=="NOT"&&p.Length>=2)not.Add(line.Substring(4).Trim());
       else if(p[0]=="CAR"&&p.Length>=3){int c;if(int.TryParse(p[1],out c)&&c>=0&&c<read.Count){string m=line.Substring(p[0].Length+p[1].Length+2).Trim();if(m.Length>0&&!read[c].Cars.Contains(m))read[c].Cars.Add(m);}}}
      if(read.Count>0){list.Clear();list.AddRange(read);}}
     else if(File.Exists(oldFile)){list.Clear();list.AddRange(Starting());foreach(string line in File.ReadAllLines(oldFile)){int bar=line.IndexOf('|');int c;if(bar<1||!int.TryParse(line.Substring(0,bar),out c)||c<0||c>=list.Count)continue;string m=line.Substring(bar+1).Trim();if(m.Length>0&&!list[c].Cars.Contains(m))list[c].Cars.Add(m);}}
     Changed();}}
   catch(Exception ex){Debug.LogWarning("[RaceLab] Classes: "+ex.Message);}}
 }
 // The Race Day expansion (Steam app 4031130): the RaceWay, its venues, classes and leagues need it.
 public static class RaceDay {
  static int owned=-1;
  public static bool Owned{get{if(owned<0){try{owned=SteamHelper.IsDLCOwned(SteamHelper.DLC.RacesAndParadesDLC)?1:0;}catch(Exception){owned=1;}}return owned==1;}} // no answer from Steam: don't lock the player out
 }
}
