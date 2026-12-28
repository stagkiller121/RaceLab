using System;
using System.Collections.Generic;
using UnityEngine;
namespace CitiesStreetRacing {
 // Shortcuts in the race maker's races (v22): the search spread over the frames, and each racer's choice.
 // Everything here belongs to the simulation thread; On is the settings page's switch.
 public sealed partial class RaceCourse {public volatile RaceCourse[] Cuts;} // its shortcuts, in the order they come (null: none, or not looked for yet)
 public static class ShortcutWork {
  public static volatile bool On=true;public static volatile int Found,Taken,Waiting;
  sealed class Job {public RaceCourse K;public CutSearch S;public int At;public RaceCourse W;public readonly List<RaceCourse> Done=new List<RaceCourse>();public LearnedWay Way;}
  static readonly List<Job> jobs=new List<Job>();static ShortcutLand land;static readonly System.Diagnostics.Stopwatch clock=new System.Diagnostics.Stopwatch();static int errors;
  public const double Budget=.8; // ms of a simulation frame
  // A race's course has been laid: look for its shortcuts, and those of its other ways round.
  internal static void Want(RaceCourse k,bool must=false){if(!On&&!must||k==null||!k.Ready)return;Add(k);if(k.Branches!=null)foreach(RaceCourse b in k.Branches)Add(b);}
  static void Add(RaceCourse k){if(k==null||!k.Ready||k.CutFrom!=null||k.Cuts!=null)return;foreach(Job j in jobs)if(j.K==k)return;jobs.Add(new Job{K=k});Waiting=jobs.Count;}
  internal static void Clear(){jobs.Clear();land=null;Waiting=0;RaceEngine.OpenClear();RaceLearn.Clear();RaceMud.Clear();}
  // Every simulation frame (CrimeLab.Thread).
  internal static void Tick(){if(jobs.Count==0)return;clock.Reset();clock.Start();
   while(jobs.Count>0&&clock.Elapsed.TotalMilliseconds<Budget){Job j=jobs[0];bool more=false;try{more=Step(j);}catch(Exception ex){if(errors++<5)Debug.LogWarning("[RaceLab] Shortcuts: "+ex);}
    if(!more){if(j.Way==null)JokerRules.Known(j.K);jobs.RemoveAt(0);if(jobs.Count==0)land=null;}} /* (the city is read afresh for the next race) */
   Waiting=jobs.Count;}
  static CutSearch Search(RaceCourse k){if(land==null)land=new ShortcutLand();return new CutSearch(k.C,k.D,k.S,k.K,k.Closed?k.LapPoints:k.At(0,k.FinishAt),land,k.Checkpoints,i=>!k.Tunnel[i]&&!k.Raised[i]&&!k.Deck[i],CutCar.Maker);}
  static bool Step(Job j){RaceCourse k=j.K;if(j.Way!=null)return Learn(j);
   if(j.S==null){j.S=Search(k);return true;}
   if(j.S.Work())return true;
   if(j.W!=null){if(j.W.WindowWork())return true;j.Done.Add(j.W);j.W=null;return true;}
   if(j.At==0)j.S.Found.Sort((a,b)=>a.From.CompareTo(b.From));
   if(j.At<j.S.Found.Count){j.W=RaceCourse.WindowStart(k,j.S.Found[j.At++],k.Terrain);j.W.Legal=k.Legal;return true;}
   if(j.Done.Count>0){k.Cuts=j.Done.ToArray();Found+=j.Done.Count;float s=0f,g=0f;foreach(RaceCourse w in j.Done){s+=w.Way.Saves;g+=w.Way.Grass;}Debug.Log("[RaceLab] \""+k.Name+"\": "+j.Done.Count+" shortcuts over grass, "+g.ToString("0")+" m, worth "+s.ToString("0.0")+" s");}
   if(On)RaceLearn.Again(k);return false;}
  // A way the player found: looked over, and made ready to be driven.
  internal static void Want(RaceCourse k,LearnedWay way){if(!On||k==null||way==null||jobs.Count>40)return;jobs.Add(new Job{K=k,Way=way});Waiting=jobs.Count;}
  static bool Learn(Job j){RaceCourse k=j.K;if(j.W==null){Cut c=Taken_(k,j.Way.From,j.Way.To)?null:Search(k).Driven(j.Way.From,j.Way.To,j.Way.P);if(c==null||c.Saves<RaceLearn.Least)return false;c.By="you";c.Id=100;j.W=RaceCourse.WindowStart(k,c,k.Terrain);j.W.Legal=k.Legal;return true;}
   if(j.W.WindowWork())return true;RaceCourse[] was=k.Cuts;int n=was==null?0:was.Length;if(n>=24)return false;RaceCourse[] all=new RaceCourse[n+1];if(n>0)Array.Copy(was,all,n);all[n]=j.W;k.Cuts=all;RaceLearn.Keep(j.Way,j.W.Way.Saves);return false;}
  // Is there one there already?
  static bool Taken_(RaceCourse k,float from,float to){RaceCourse[] c=k.Cuts;if(c!=null)foreach(RaceCourse w in c){float lap=k.Closed?w.LapOf*k.LapLength:0f;if(from<w.KnotMain[2]-lap+10f&&to>w.KnotMain[1]-lap-10f)return true;}return false;}
  // Is it still open (a house may have been built there since)? The way's middle, read afresh.
  internal static bool Open(Cut c){float t=(float)RaceNews.Now;if(t-c.LookedAt<8f&&t>=c.LookedAt)return c.WasOpen; /* (a field comes by in a few seconds: one look for all of them) */
   c.LookedAt=t;c.WasOpen=false;ShortcutLand now=new ShortcutLand(true);float y;for(int i=1;i<c.P.Length-1;i++)if(now.At(c.P[i].x,c.P[i].z,out y)==2)return false;c.WasOpen=true;return true;}
  // A car had to be put back on a shortcut, or never got through: nobody else goes there in this race.
  internal static void Shut(RaceCourse k,string why){if(k==null||k.CutFrom==null||k.Way==null||k.Way.Shut)return;k.Way.Shut=true;if(told++<20)Debug.Log("[RaceLab] \""+k.Name+"\": a shortcut is closed ("+why+")");}
  static int told;
  // The course's shortcuts and those of its other ways are of the same race (Meetups.Go).
  public static void Same(RaceCourse k){Same(k,k.Legal);if(k.Branches!=null)foreach(RaceCourse b in k.Branches)Same(b,k.Legal);}
  static void Same(RaceCourse k,bool legal){RaceCourse[] c=k.Cuts;if(c!=null)foreach(RaceCourse w in c)w.Legal=legal;}
  // ---- the switches: kept with the street races' settings, at their very end (StreetRuntime) ----
  internal static void Read(System.IO.BinaryReader r){long end=r.BaseStream.Length;if(r.BaseStream.Position<end)On=r.ReadBoolean();if(r.BaseStream.Position<end)RaceLearn.On=r.ReadBoolean();if(r.BaseStream.Position<end)CoDriver.On=r.ReadBoolean();if(r.BaseStream.Position<end)RaceMud.On=r.ReadBoolean();if(r.BaseStream.Position<end)RoadClosure.On=r.ReadBoolean(); /* v24 */if(r.BaseStream.Position<end)StreetBook.On=r.ReadBoolean();if(r.BaseStream.Position<end)StreetBook.Adapt=r.ReadBoolean();if(r.BaseStream.Position<end)StreetBook.Grade=CityDrama.Rules.Clamp(r.ReadSingle(),.75f,1.35f,1f);}
  internal static void Write(System.IO.BinaryWriter w){w.Write(On);w.Write(RaceLearn.On);w.Write(CoDriver.On);w.Write(RaceMud.On);w.Write(RoadClosure.On);w.Write(StreetBook.On);w.Write(StreetBook.Adapt);w.Write(StreetBook.Grade);}
  internal static void Page(){On=Ui.Switch(On,"Shortcuts over grass","Racers leave the road and cross open land where that is quicker and nothing stands in the way. You can too. Every checkpoint still counts.");
   if(On){RaceLearn.On=Ui.Switch(RaceLearn.On,"They learn from you","A quicker way you find over the grass is theirs too from then on, for the bold ones.");RaceMud.On=Ui.Switch(RaceMud.On,"Mud on the road","Cars coming off the grass leave dirt behind: less grip there for up to a minute.");}
   CoDriver.On=Ui.Switch(CoDriver.On,"Co-driver","In a rally or on a route of over 2.5 km the bends are read to you while you drive: 1 is the tightest, 6 is nearly flat out.");}
  // How bold a driver is about leaving the road.
  public static float Bold(Persona p,float wild){float b;switch(p){case Persona.Rookie:b=.2f;break;case Persona.Clean:b=.3f;break;case Persona.Veteran:b=.55f;break;case Persona.Drifter:b=.65f;break;case Persona.Dirty:b=.8f;break;case Persona.Hothead:b=.95f;break;default:b=.5f;break;}return Mathf.Clamp01(b+.15f*wild);}
 }
 public static partial class RaceEngine {
  // The race's road a car is on, and how far along it: on a shortcut, the course it is a shortcut of.
  static RaceCourse Road(EngineCar e){return e.Course.CutFrom??e.Course;}
  static float RoadS(EngineCar e){return e.Course.CutFrom!=null?e.Course.ToMain(e.Driver.S):e.Driver.S;}
  // Every car step before the plan: onto a shortcut, or back off it. The course to plan on comes back.
  static RaceCourse Cuts(ushort id,EngineCar e){RaceCourse k=e.Course;DriverState d=e.Driver;CarState st=e.State;
   if(k.CutFrom!=null){e.CutTime+=CarPhysics.StepSeconds;if(e.CutTime>12f+(k.CutOut+130f)/6f)ShortcutWork.Shut(k,"a car got stuck there");if(d.S<k.CutOut+8f)return k;if(e.CutTime>=0f){e.CutTime=-999f;int m=k.At(0,k.CutOut);if(k.CutFrom.JokerRace&&JokerRules.Pick_(k))Joked(e);RaceMud.Leave(id,k.C[m]+k.R[m]*d.Lat,k.D[m],Now);}RaceCourse back=k.CutFrom;if(Switch(e,back,k.ToMain(d.S)))return back;
    if(d.S<k.LapLength-30f)return k;ShortcutWork.Shut(k,"no way back from it");d.S=d.ProgressS=k.ToMain(d.S);e.Course=back;st.Hint=back.At(0,d.S);e.LastLapS=-1f;d.MemBin=-1;Recover(e,"lost after a shortcut");RaceDriver.Replan(d,e.Setup,back);return back;} /* (its window ends here: back on the road whatever happened) */
   RaceCourse[] cuts=k.Cuts;if(cuts==null||!ShortcutWork.On&&!k.JokerRace||e.Player||e.Police||e.Civil||e.Venue||d.Finished||d.DriftBattle||d.Launch>0f||d.PaceUntil>0f&&!k.Green||d.Reversing>0f||st.Reverse||st.Air||e.Flats!=0||d.Tactic!=0||st.U<6f)return k;
   int lap=k.Closed&&k.LapLength>1f?(int)(Math.Max(0f,d.S)/k.LapLength):0;if(lap!=e.CutLap){e.CutLap=lap;e.CutAsked=0;}
   for(int i=0;i<cuts.Length;i++){if((e.CutAsked&1<<i)!=0)continue;RaceCourse w=cuts[i];bool joker=k.JokerRace;if(w.Way.Shut||joker&&!JokerNow(e,k,lap,i))continue;float at=w.KnotMain[1]+(lap-w.LapOf)*(k.Closed?k.LapLength:0f),to=at-d.S;
    if(to<CutRules.Late(st.U)){if(to<0f)e.CutAsked|=1<<i;continue;}if(to>CutRules.Look(st.U)||d.S<at-w.KnotS[1])continue;if(!joker)e.CutAsked|=1<<i; /* (asked once a lap; the joker as long as it can be reached) */
    if(w.Way.By!=null&&(!RaceLearn.On||ShortcutWork.Bold(d.Persona,RaceDriver.WildNow)<RaceLearn.BoldEnough))continue;
    if(!joker){if(Chased(id)||k.Closed&&at+300f>k.FinishAt&&w.KnotMain[2]>k.FinishAt)return k;
    float r=SimulationManager.instance.m_randomizer.Int32(10000u)/10000f,soft=RaceCourse.GrassGrip*(1f-.2f*RaceDriver.Wet),worth=CutRules.Worth(w.Way,.9f*CarPhysics.LooseGrip(e.Setup,soft,true),CutCar.Maker.Soft);
    if(!CutRules.Take(worth,ShortcutWork.Bold(d.Persona,RaceDriver.WildNow),Behind(e),RaceDriver.Wet,1f-e.Health/100f,r)||!ShortcutWork.Open(w.Way))return k;}
    else if(!ShortcutWork.Open(w.Way)){if(lap>=k.Laps-1)ShortcutWork.Shut(w,"something stands in the joker lap's way");return k;}
    RaceCourse on=w.OnLap(k.Closed?lap:0);if(!Switch(e,on,on.FromMain(d.S)))return k;e.CutTime=0f;ShortcutWork.Taken++;if(w.Way.By!=null)RaceLearn.TookIt(id,w.Way);return on;}
   return k;}
  // The share of the others that are ahead of it (0 leading, 1 last).
  static float Behind(EngineCar e){float me=Along(e);int n=0,ahead=0;foreach(EngineCar o in active){if(o==e||o.Wrecked||o.Police||o.Civil||o.Main!=e.Main)continue;n++;if(o.Driver.Finished||Along(o)>me)ahead++;}return n==0?0f:ahead/(float)n;}
  // The same car and driver on another course of the same road: only its measures change.
  static bool Switch(EngineCar e,RaceCourse nk,float want){CarState st=e.State;DriverState d=e.Driver;int h=nk.At(0,Math.Max(0f,want-25f));float s,lat,frac;nk.Project(st.Pos,ref h,out s,out lat,out frac);
   if(Math.Abs(s-want)>30f||Math.Abs(lat)>nk.WallAt(h,frac)+2f)return false; /* (it isn't where it should be: stay) */
   float ds=s-d.S;st.Hint=h;d.S=s;d.Lat=lat;d.ProgressS+=ds;if(d.FinishS>=0f)d.FinishS+=ds;d.Delta=d.DeltaTarget=lat-nk.LineAt(h,frac);d.MemBin=-1;e.LastLapS=-1f;e.Course=nk;RaceDriver.Replan(d,e.Setup,nk);return true;}
 }
}
