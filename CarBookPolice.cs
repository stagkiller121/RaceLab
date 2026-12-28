using System;
using System.Collections.Generic;
using UnityEngine;
namespace CitiesStreetRacing {
 // v27 (user: "a simple vanilla police car shouldn't be able to catch up so quickly. So give the mod the same detection mechanics for the
 // police vehicles when it comes to performance, brand of car, and deciding what class and type it is"): the police's cars are read as
 // everybody's are - by name, maker and size. What a patrol car can do is what its model can do, in racer mode and in the city's own chases.
 public static partial class CarBook {
  static volatile Dictionary<string,CarFacts> force=new Dictionary<string,CarFacts>();
  // Any thread; null: nobody has read it yet, or the player wants the police as they were (then they are all one good patrol car).
  public static CarFacts Duty(string model){CarFacts f;return model!=null&&RmMore.On(Mo.CopCars)&&force.TryGetValue(model,out f)?f:null;}
  // Main thread: read at once when it isn't in the book yet.
  public static CarFacts Duty(VehicleInfo v){if(v==null||!RmMore.On(Mo.CopCars))return null;string n=v.name;CarFacts f=Duty(n);if(f!=null)return f;f=LookDuty(v,n);Dictionary<string,CarFacts> d=new Dictionary<string,CarFacts>(force);d[n]=f;force=d;return f;}
  static CarFacts LookDuty(VehicleInfo v,string name){string title=name;Vector3 s=Usual;bool two=false;try{title=GarageWindow.Nice(v);if(v.m_generatedInfo!=null)s=v.m_generatedInfo.m_size;two=LooksBike(v);}catch(Exception){}return ReadDuty(title,name,s,two);}
  // Every police car of the city at once, when a city is opened: the city's chases ask from another thread.
  internal static List<VehicleInfo> ScanDuty(){List<VehicleInfo> l=new List<VehicleInfo>();Dictionary<string,CarFacts> d=new Dictionary<string,CarFacts>();int odd=0;for(uint i=0;i<PrefabCollection<VehicleInfo>.LoadedCount();i++){try{VehicleInfo v=PrefabCollection<VehicleInfo>.GetLoaded(i);if(v==null||!(v.m_vehicleAI is PoliceCarAI)||v.m_vehicleType!=VehicleInfo.VehicleType.Car)continue;string n=v.name;if(!d.ContainsKey(n)){d[n]=LookDuty(v,n);l.Add(v);}}catch(Exception ex){if(odd++<5)Debug.LogWarning("[RaceLab] Car book, police: "+ex.Message);}}force=d;return l;}

  // Words that say whose car it is and not which one ("Interceptor" is a car of its own only with another maker, "Patrol" only with its maker).
  static readonly string[] BadgeWords={"police","polizei","policia","polizia","politie","polis","polisen","policie","policja","politi","polisi","poliisi","gendarmerie","carabinieri","guardia","civil","mossos","cop","cops","sheriff","sheriffs","constabulary","constable","enforcement","marked","unmarked","undercover","swat","lspd","lapd","nypd","chp","fhp","dept","department","county","emergency","marshal"},
   FastWords={"pursuit","interceptor","highway","autobahn","motorway","rapid","chase"},LookWords={"supercar","hypercar","exotic","sportscar","sportcar","sports","roadster","racecar","racing","gt3","gt4","muscle","classic","vintage","oldtimer","tuner","drift","concept","futuristic","cyber"};
  // What a police car is: the model it is built on, told as any other car is, with what a police force does to one. Always an answer. (pure: no engine calls)
  public static CarFacts ReadDuty(string title,string model,Vector3 size,bool bike){title=title??"";model=model??"";if(!(size.x>.2f&&size.x<9f&&size.y>.2f&&size.y<9f&&size.z>.5f&&size.z<30f))size=Usual;
   string own=Asset(model);List<string> all=new List<string>();Cut(title,all);int first=all.Count;Cut(own,all);bool nissan=all.Contains("nissan"),jensen=all.Contains("jensen")||all.Contains("honda"),fast=Any(all,FastWords);string t="",m="";
   for(int i=0;i<all.Count;i++){string w=all[i];if(Array.IndexOf(BadgeWords,w)>=0||w=="patrol"&&!nissan||w=="interceptor"&&!jensen||w=="pursuit"||w=="highway")continue;if(i<first)t+=(t.Length>0?" ":"")+w;else m+=(m.Length>0?" ":"")+w;}
   CarFacts f=Read(t,m,size,bike);f.Model=model;f.Title=title;bool known=f.Brand.Length>0||f.Maker.Length>0;string seed=own.Length>0?own:title;
   if(!known&&!f.Bike&&!Any(all,LookWords)){ // a patrol car like any other: a plain saloon, a tall one, a van
    float tall=size.y/size.x;f.Kind=CarKind.Luxury;f.Type=CarType.Street;f.Class=1;if(size.y>=2.05f&&size.z>=4.4f){f.Kind=CarKind.Suv;f.Type=CarType.Van;f.Class=0;}else if(size.y>1.66f&&tall>.86f){f.Kind=CarKind.Suv;f.Type=CarType.Truck;}if(Any(all,VanWords)){f.Kind=CarKind.Suv;f.Type=CarType.Van;f.Class=0;}f.Drive=f.Type==CarType.Truck?RmDrive.All:RmDrive.Rear;}
   else if(f.Bike)f.Class=Mathf.Clamp(f.Class,1,3);
   else if(f.Class==0&&f.Type!=CarType.Van)f.Class=1; // (no police force buys the smallest engine)
   if(fast&&f.Class<2&&f.Type!=CarType.Van)f.Class=2;
   Numbers(f,seed,size,false);f.Brake*=1.03f;f.Mass*=1.06f; /* (bigger brakes; a bar in front, radios and a cage in the back) */return f;}
  // "a class B Ford", "a class C patrol car".
  public static string DutyWords(CarFacts f,string letter){return "a class "+letter+" "+(f==null||f.Brand.Length==0?f!=null&&f.Bike?"police bike":f!=null&&f.Kind==CarKind.Suv?f.Type==CarType.Van?"police van":"police SUV":"patrol car":f.Brand);}
 }

 // What the police send, and how they build it. Plain maths, no engine calls: VerifyV27.cs.
 public static class RmPatrol {
  // The harder they want somebody, the more has been done to the cars that come: stage 0 to 3.
  public static int Stage(int level){return Math.Max(0,Math.Min(3,level-2));}
  public static readonly string[] Stages={"as they left the factory","tuned for pursuit","with pursuit engines","built to catch racers"};
  static readonly float[] pull={1f,1.06f,1.12f,1.18f},top={1f,1.02f,1.045f,1.07f},hold={1f,1.02f,1.04f,1.06f};
  public static void Fit(RmSpec s,int level){if(s==null)return;int k=Stage(level);s.Accel*=pull[k];s.Top*=top[k];s.Grip*=hold[k];s.Brake*=hold[k];}
  // As a car of the player's is rated: D to S.
  public static string Letter(RmSpec s){return GarageBench.Class(RmTune.Rating(s));}
  // Which of the force's cars comes (their ratings; -1: there are none): for a small thing any patrol, for the most wanted the best they have. A little luck in it, so that they aren't all the same.
  public static int Pick(IList<int> rating,int level,double r){int n=rating==null?0:rating.Count;if(n==0)return -1;int lo=int.MaxValue,hi=int.MinValue;for(int i=0;i<n;i++){lo=Math.Min(lo,rating[i]);hi=Math.Max(hi,rating[i]);}float want=Mathf.Lerp(lo,hi,Mathf.Clamp01((level-1)/4f)*.95f+.05f),sum=0f;
   for(int i=0;i<n;i++)sum+=W(rating[i]-want);float at=Mathf.Clamp01((float)r)*sum;for(int i=0;i<n;i++)if((at-=W(rating[i]-want))<=0f)return i;return n-1;}
  static float W(float off){return Mathf.Exp(-off*off/(2f*90f*90f))+.004f;}
 }
}
