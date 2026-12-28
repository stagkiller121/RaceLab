using System;
using System.Collections.Generic;
using UnityEngine;
namespace CitiesStreetRacing {
 // Two kinds of race of the Race maker's (v22). Simulation thread.
 // Handicap start: the slowest car stands in front and leaves first, the fastest last, so far apart that by the sums they should all reach the line together.
 public static class Handicap {
  public const float Most=90f; // s: nobody waits longer
  // How long this car needs from s0 to the finish by its driver's own plan: never faster than planned at any point, never gaining speed faster than its engine can.
  public static float Needs(RaceCourse k,DriverState d,CarSetup c,float s0){float v=0f,t=0f,end=k.FinishAt<1e8f?k.FinishAt:k.S[k.Count-1];int i=k.At(0,s0);for(;i+1<k.Count&&k.S[i]<end;i++){float ds=k.S[i+1]-k.S[i],a=CarPhysics.EngineForce(c,v,1f,1f)/c.Mass-.0004f*v*v-.15f,to=Mathf.Sqrt(Mathf.Max(.5f,v*v+2f*Mathf.Clamp(a,.05f,9f)*ds));to=Math.Min(Math.Min(to,c.Vtop),Math.Max(2f,d.Profile[i+1]));t+=ds*2f/Math.Max(1f,v+to);v=to;}return t;}
  // The seconds each waits: needs in the order of the grid. One further back never leaves before the one ahead of it is away.
  public static float[] Waits(float[] needs){int n=needs.Length;float slow=0f;foreach(float t in needs)slow=Math.Max(slow,t);float[] w=new float[n];for(int i=0;i<n;i++){w[i]=Mathf.Clamp(slow-needs[i],0f,Most);if(i>0)w[i]=Math.Max(w[i],w[i-1]+.35f);}float least=n>0?w[0]:0f;for(int i=0;i<n;i++)w[i]-=least;return w;}
  // How quick a car of this kind is, more is quicker (only to put the grid in order).
  public static float Pace(float top,float accel,float handling){return .45f*top/12f+.25f*accel+.3f*handling;}
  static float Pace(RacerStats s){return Pace(s.Top,s.Accel,s.Handling);}
  internal static float Pace(VehicleInfo v){int c=v!=null?Garage.ClassOf(v.name):0;RacerClass k=Garage.Classes[Mathf.Clamp(c,0,Garage.Classes.Length-1)];return Pace((k.TopMin+k.TopMax)*.5f,k.Accel,k.Handling);}
  // The models of a grid, slowest first; mine: the player's place in it (-1 none), where it is now comes back.
  internal static int Order(List<VehicleInfo> models,int mine){VehicleInfo own=null;if(mine>=0&&mine<models.Count){own=PlayerDrive.Info()??models[mine];models.RemoveAt(mine);}models.Sort((a,b)=>Pace(a).CompareTo(Pace(b)));if(own==null)return mine;
   float p=PlayerDrive.Custom?Pace(Mathf.Lerp(RacerRules.MinTop+3f,RacerRules.MaxTop-2f,PlayerDrive.Top),PlayerDrive.Accel,.3f+.68f*PlayerDrive.Handling):Pace(own);int at=0;while(at<models.Count&&Pace(models[at])<=p)at++;models.Insert(at,own);return at;}
  // The first n of a meet's cars, slowest first.
  internal static void Front<T>(List<T> l,int n,Func<T,ushort> prefab){n=Math.Min(n,l.Count);List<T> f=l.GetRange(0,n);f.Sort((a,b)=>Pace(PrefabCollection<VehicleInfo>.GetPrefab(prefab(a))).CompareTo(Pace(PrefabCollection<VehicleInfo>.GetPrefab(prefab(b)))));for(int i=0;i<n;i++)l[i]=f[i];}
  // Every car's own numbers are rolled as it joins; the rolls of one class are dealt out slowest first, front to back.
  static readonly Dictionary<int,List<RacerStats>> deck=new Dictionary<int,List<RacerStats>>();
  internal static void Shuffle(List<ushort> cars){deck.Clear();foreach(ushort id in cars){VehicleInfo v=VehicleManager.instance.m_vehicles.m_buffer[id].Info;if(v==null)continue;RacerStats s=Garage.Roll(v.name,ref SimulationManager.instance.m_randomizer);List<RacerStats> l;if(!deck.TryGetValue(s.Class,out l))deck[s.Class]=l=new List<RacerStats>();l.Add(s);}foreach(List<RacerStats> l in deck.Values)l.Sort((a,b)=>Pace(b).CompareTo(Pace(a)));}
  internal static void Deal(ushort id){RacerStats s=Street.Stats[id];List<RacerStats> l;if(s==null||!deck.TryGetValue(s.Class,out l)||l.Count==0)return;RacerStats r=l[l.Count-1];l.RemoveAt(l.Count-1);s.Top=r.Top;s.Accel=r.Accel;s.Handling=r.Handling;s.Aggression=r.Aggression;s.Grip=r.Grip;s.Drift=r.Drift;s.Brakes=r.Brakes;s.Suspension=r.Suspension;s.LineBias=r.LineBias;}
 }
 // Joker lap: a circuit with one marked shortcut that everybody must take exactly once, on the lap of his choice. Not taken, or taken again: 5 seconds on his time.
 public sealed partial class RaceCourse {public volatile bool Fenced; /* v24: barriers along both sides (RoadClosure.cs) */ public volatile bool JokerRace,Searched;public volatile int JokerAt=-1;} // JokerAt: which of its shortcuts (-1: not known yet, or none)
 public static class JokerRules {
  public const float Penalty=5f;
  // The one worth most that a lap has whole; ways the player taught them do not count. -1: none.
  public static int Pick(RaceCourse k){RaceCourse[] c=k.Cuts;int at=-1;float best=0f;if(c!=null)for(int i=0;i<c.Length;i++)if(c[i].Way.By==null&&!c[i].Way.Shut&&c[i].Way.Saves>best){best=c[i].Way.Saves;at=i;}return at;}
  // On which lap a racer means to go: the bold early, the careful late, a race of `laps` laps (0 the first).
  public static int Plan(int laps,float bold,float roll){return Mathf.Clamp((int)((roll*.75f+(1f-bold)*.25f)*laps),0,Math.Max(0,laps-1));}
  public static bool Goes(int lap,int laps,int plan,int taken){return taken==0&&(lap>=plan||lap>=laps-1);}
  public static float Fine(int taken,bool off){return off||taken==1?0f:taken==0?Penalty:Penalty*(taken-1);}
  // A race begins: every car on the race's own way round, its shortcuts looked for even with the switch off.
  internal static HeatFormat Begin(RaceCourse k,HeatFormat f){if(f!=HeatFormat.Joker)return f;if(k==null||!k.Closed||k.Laps<2||k.Searched&&Pick(k)<0){RaceNews.Add(0,0,NewsKind.Final,0f,k!=null&&k.Closed&&k.Laps>1?"No shortcut on this circuit: a race without a joker lap":"A joker lap needs a circuit of two laps or more: a plain race");return HeatFormat.Race;}
   k.JokerRace=true;k.Branches=null;if(!k.Searched)ShortcutWork.Want(k,true);else k.JokerAt=Pick(k);RaceNews.Add(0,0,NewsKind.Final,0f,"Joker lap: the marked shortcut once, on the lap you like. Forget it and it is 5 seconds");return f;}
  // The search of a course is over.
  internal static void Known(RaceCourse k){if(k.JokerRace&&k.JokerAt<0){k.JokerAt=Pick(k);if(k.JokerAt<0)RaceNews.Add(0,0,NewsKind.Final,0f,"No way over the grass on this circuit: nobody needs the joker lap");}k.Searched=true;}
  // Off: there is no way through any more (or there never was one).
  public static bool Off(RaceCourse k){if(!k.JokerRace)return true;int at=k.JokerAt;RaceCourse[] c=k.Cuts;return k.Searched&&(at<0||c==null||at>=c.Length||c[at].Way.Shut);}
  // Is this window (on any lap) the joker?
  public static bool Pick_(RaceCourse w){RaceCourse k=w.CutFrom;RaceCourse[] c=k.Cuts;int at=k.JokerAt;return c!=null&&at>=0&&at<c.Length&&c[at].Way==w.Way;}
  // Did a car that left at `left` and was back at `back` (metres of the whole race) go that way?
  public static bool Went(RaceCourse k,float left,float back){int at=k.JokerAt;RaceCourse[] c=k.Cuts;if(!k.JokerRace||c==null||at<0||at>=c.Length)return false;RaceCourse w=c[at];float lap=Mathf.Floor(left/k.LapLength)*k.LapLength,a=w.KnotMain[1]-w.LapOf*k.LapLength,b=w.KnotMain[2]-w.LapOf*k.LapLength;left-=lap;back-=lap;return Math.Abs(left-a)<45f&&Math.Abs(back-b)<45f;}
 }
 public static partial class RaceEngine {
  // How often it took the joker (-1: no joker race, or it is off); what that costs it at the line; how long it still waits at the start.
  public static int Jokers(ushort id){EngineCar e=cars[id];return e==null||e.Main==null||JokerRules.Off(e.Main)?-1:e.Jokers;}
  internal static float JokerFine(ushort id){EngineCar e=cars[id];return e==null||e.Main==null?0f:JokerRules.Fine(e.Jokers,JokerRules.Off(e.Main));}
  public static float Holds(ushort id){EngineCar e=cars[id];return e==null?0f:e.Driver.Launch;}
  static void Joked(EngineCar e){e.Jokers++;if(e.Jokers==1)Popups.Add(e.Id,"JOKER TAKEN",2);else Popups.Add(e.Id,"JOKER AGAIN: +"+(int)JokerRules.Penalty+" S",3);}
  // A joker race: only the marked one, and only once. True: go now.
  static bool JokerNow(EngineCar e,RaceCourse k,int lap,int cut){if(k.JokerAt<0)k.JokerAt=JokerRules.Pick(k);if(cut!=k.JokerAt)return false;if(e.JokerPlan<0)e.JokerPlan=JokerRules.Plan(k.Laps,ShortcutWork.Bold(e.Driver.Persona,RaceDriver.WildNow),SimulationManager.instance.m_randomizer.Int32(10000u)/10000f);return JokerRules.Goes(lap,k.Laps,e.JokerPlan,e.Jokers);}
  // Handicap: who waits how long (the cars in the order of the grid).
  internal static void HandicapStart(List<ushort> ids){List<EngineCar> on=new List<EngineCar>();foreach(ushort id in ids)if(cars[id]!=null)on.Add(cars[id]);float[] needs=new float[on.Count];for(int i=0;i<needs.Length;i++)needs[i]=Handicap.Needs(on[i].Course,on[i].Driver,on[i].Setup,on[i].Driver.S);float[] w=Handicap.Waits(needs);
   for(int i=0;i<w.Length;i++){Stagger(on[i].Id,w[i]);on[i].Driver.JumpStart=false;}if(w.Length>0)RaceNews.Add(0,0,NewsKind.Final,0f,"Handicap start: the slowest leaves first, the last car "+w[w.Length-1].ToString("0")+" s later");}
 }
}
