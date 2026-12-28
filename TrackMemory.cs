using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEngine;
namespace CitiesStreetRacing {
 // Track memory (v14, 2026-11-02; user: "a system in the race mod where it can learn more over time on its own for the AI to
 // adapt to race track and improve behavior autonomously"). Every course - a street route, a Race Day venue's track - keeps
 // what its racers learned about it, stretch by stretch (10 m bins over one lap):
 //  - Speed: how much slower (down to -20%) than the physics plan each stretch should be taken - the trouble spots. A spin
 //    or a hard knock on the kerb or a wall pulls it down there and a little on the two stretches before (braking earlier
 //    for it); clean passes at the plan's pace bring it back up to the plan. (The bench, 2026-11-02: pushing past the plan,
 //    or down for every lift, only moved lap times about at random - the plan is already at the cars' limit. Learning the
 //    trouble spots: hard knocks on the city sprint 6 -> 1-3 over eight rounds; a clean circuit runs exactly as before.)
 //  - Drift: how much more (or less) slide angle the drifters can hold there: held through cleanly - more; spun - less.
 //  - Inset: how far (up to 1.2 m) the racing line keeps in from the kerb or wall there - a knock on it moves the line in,
 //    clean passes let it drift back.
 //  - Runs and incidents per stretch (the panel's "track knowledge").
 // The speed plan (RaceDriver.Replan) multiplies each point's corner speed by its stretch's Speed before the braking pass,
 // so the braking points move with it; the drift controller reads Drift. Racers learn as they drive (simulation thread);
 // the memory is saved per course in "RaceLab Track Memory" next to the game's settings (main thread, every 20 s when
 // changed, and when the city closes). Police don't teach it (a chase is no lap of the course).
 public sealed class TrackMemory {
  public const float BinLen=10f,SpeedMax=1f,SpeedMin=.8f,DriftMax=.15f,DriftMin=-.2f,InsetMax=1.2f;
  public static volatile bool Learning=true; // panel: Track memory on/off (off: neither used nor taught); bench SR_NOLEARN=1
  public static volatile bool UseInset=true; // bench SR_NOINSET=1
  public static string Folder; // null: kept in memory only (the bench)
  public readonly string Key;public readonly float Lap;public readonly bool Closed;public readonly float[] Speed,Drift,Inset;public readonly int[] Runs,Incidents;
  public int Laps;public volatile bool Dirty;internal readonly object Gate=new object();
  TrackMemory(string key,float lap,bool closed){Key=key;Lap=Math.Max(BinLen,lap);Closed=closed;int n=Math.Max(1,Mathf.CeilToInt(Lap/BinLen));Speed=new float[n];Drift=new float[n];Inset=new float[n];Runs=new int[n];Incidents=new int[n];for(int i=0;i<n;i++)Speed[i]=1f;}
  public int Bins{get{return Speed.Length;}}
  public int Bin(float s){if(Closed&&Lap>0f){s%=Lap;if(s<0f)s+=Lap;}return Mathf.Clamp((int)(s/BinLen),0,Speed.Length-1);}
  // the learned factor at s, eased between bins (no step in the plan at a bin's edge)
  public float SpeedAt(float s){float x=(Closed?((s%Lap)+Lap)%Lap:s)/BinLen-.5f;int a=Mathf.Clamp(Mathf.FloorToInt(x),0,Speed.Length-1),b=Closed?(a+1)%Speed.Length:Math.Min(a+1,Speed.Length-1);float t=Mathf.Clamp01(x-Mathf.Floor(x));return Mathf.Lerp(Speed[a],Speed[b],t);}
  public float DriftAt(float s){return Drift[Bin(s)];}
  public float InsetAt(float s){return UseInset?Eased(Inset,s):0f;} // eased between bins: no kink in the line at a bin's edge
  float Eased(float[] a,float s){float x=(Closed?((s%Lap)+Lap)%Lap:s)/BinLen-.5f;int i=Mathf.Clamp(Mathf.FloorToInt(x),0,a.Length-1),j=Closed?(i+1)%a.Length:Math.Min(i+1,a.Length-1);return Mathf.Lerp(a[i],a[j],Mathf.Clamp01(x-Mathf.Floor(x)));}
  public int TotalRuns{get{int n=0;foreach(int r in Runs)n+=r;return n;}}
  // how well this course is known: 0 new .. 1 every stretch driven 20+ times
  public float Knowledge{get{float k=0f;foreach(int r in Runs)k+=Math.Min(1f,r/20f);return k/Speed.Length;}}

  // ---- learning (simulation thread) ----
  // One car's pass through bin b: the worst slide (rad), spun in it, the hardest knock (m/s), the share of the pass at the
  // plan's pace, the share spent sliding, and the slide angle this driver allows there.
  internal void Learn(int b,float slip,bool spun,float knock,float push,float slide,float allow,float shortfall){
   lock(Gate){Runs[b]++;
    if(knock>3f){Inset[b]=Math.Min(InsetMax,Inset[b]+.12f);for(int q=-1;q<=1;q+=2){int p=b+q;if(Closed)p=(p+Inset.Length)%Inset.Length;if(p>=0&&p<Inset.Length)Inset[p]=Math.Min(InsetMax,Inset[p]+.06f);}} // knocked the kerb or a wall here: keep the line in from it
    else if(knock<.5f)Inset[b]=Math.Max(0f,Inset[b]-.01f);
    if(spun||knock>3f){Incidents[b]++;Speed[b]=Math.Max(SpeedMin,Speed[b]-.015f); /* small steps: one car's bad luck barely moves it, a corner where they keep going off is fixed over a few races */
     for(int i=1;i<=2;i++){int p=b-i;if(p<0){if(!Closed)break;p+=Speed.Length;}Speed[p]=Math.Max(SpeedMin,Speed[p]-(i==1?.008f:.004f));}
     if(slide>.2f||spun)Drift[b]=Math.Max(DriftMin,Drift[b]-.04f);}
    else if(push>.5f&&knock<.8f){
     // at the limit, not past it: a grip driver's tyres under ~6 deg of slip is room to go faster, over ~9 deg it is
     // scrubbing speed (time lost) - back off a touch; a drifter is judged against its own angle
     bool drifter=allow>.25f&&slide>.2f;float under=drifter?allow+.04f:.1f,over=drifter?allow+.1f:.16f;
     // and the speed actually carried: well short of the plan through this bend (running wide, a lift, a slide) - the plan
     // is too hopeful here, take it down; on it - room to go faster
     if(slip<under&&shortfall<.015f){float room=(SpeedMax-Speed[b])/(SpeedMax-1f+1e-3f);Speed[b]=Math.Min(SpeedMax,Speed[b]+(Speed[b]<1f?.006f:.0015f*Mathf.Clamp(room,.25f,1f)));} /* back up to the plan quickly once it runs clean there; past the plan only slowly (the bench: past +2% it bought no time) */ // a little at a time, slower near the top
     else if(slip>over)Speed[b]=Math.Max(SpeedMin,Speed[b]-.008f);
     if(drifter&&slip<allow+.06f)Drift[b]=Math.Min(DriftMax,Drift[b]+.008f);}
    Dirty=true;}}
  // Every sub-step of a racer (RaceDriver.Control): which bin it is in, and what happened in the last one when it leaves it.
  public static void Observe(DriverState d,CarState st,RaceCourse k,float dt,float allow){
   TrackMemory m=k.Memory;float knock=st.Knock;st.Knock=0f;
   if(m==null||!Learning||d.Police||d.Finished){d.MemBin=-1;return;}
   int b=m.Bin(d.S);
   if(b!=d.MemBin){if(d.MemBin>=0&&d.MemSteps>4)m.Learn(d.MemBin,d.MemSlip,d.MemSpun,d.MemKnock,d.MemPush/d.MemSteps,d.MemSlide/d.MemSteps,allow,d.MemBend>0?d.MemShort/d.MemBend:0f);
    d.MemBin=b;d.MemSteps=0;d.MemSlip=d.MemKnock=d.MemPush=d.MemSlide=d.MemShort=0f;d.MemBend=0;d.MemSpun=false;}
   float slip=Math.Abs(st.Slip);d.MemSteps++;d.MemSlip=Math.Max(d.MemSlip,slip);d.MemKnock=Math.Max(d.MemKnock,knock);if(d.Spinning)d.MemSpun=true;if(slip>.15f)d.MemSlide++;
   // at the plan's pace: the plan (not traffic, the pace car or a limp) is what holds it back, and it is close to it
   if(d.Profile!=null){int j=k.At(st.Hint,d.S);if(j>=0&&j<d.Profile.Length){float plan=d.Profile[j];if(d.VTraffic>=plan*.98f&&d.Limp>=plan*.98f&&st.U>plan*.9f)d.MemPush++;
    float want=plan*d.Effort*d.Pace*d.Knowledge; // what the driver means to carry here
    if(want<55f&&Math.Abs(k.K[j])>1f/150f&&d.VTraffic>=want&&d.Limp>=want&&st.ThrottleCmd<.95f&&st.BrakeCmd<.1f){ /* below the plan with the foot off the floor and not braking: lifting to stay on the road (flat out it's only the acceleration) */ d.MemBend++;d.MemShort+=Math.Max(0f,want-st.U)/Math.Max(1f,want);}}}}

  // ---- the memory of a course ----
  static readonly Dictionary<string,TrackMemory> known=new Dictionary<string,TrackMemory>();
  public static TrackMemory For(RaceCourse k){if(k==null||k.Count<4||k.NoMemory)return null;if(k.Memory!=null)return k.Memory;
   string key=KeyOf(k);TrackMemory m;
   lock(known){if(!known.TryGetValue(key,out m)){m=new TrackMemory(key,k.Closed?k.LapLength:k.Length,k.Closed);Load(m);known[key]=m;}}
   k.Memory=m;return m;}
  // the same streets give the same key: the course's shape (points rounded to 2 m) and length over one lap
  static string KeyOf(RaceCourse k){int end=k.Closed&&k.LapPoints>1?Math.Min(k.Count,k.LapPoints):k.Count;uint h=2166136261u;
   for(int i=0;i<end;i+=4){Vector3 p=k.C[i];h=(h^(uint)Mathf.RoundToInt(p.x/2f))*16777619u;h=(h^(uint)Mathf.RoundToInt(p.z/2f))*16777619u;}
   return (k.Venue?"venue-":k.Closed?"circuit-":"sprint-")+Mathf.RoundToInt(k.Closed?k.LapLength:k.Length)+"m-"+h.ToString("x8");}
  public static int Count{get{lock(known)return known.Count;}}
  // For the panel (v14): every course known this game or saved before.
  public struct View{public string Key,Title;public float Knowledge;public int Passes,Trouble,Incidents,Drift;}
  public static View[] Views(){List<TrackMemory> all;lock(known)all=new List<TrackMemory>(known.Values);
   try{if(Folder!=null&&Directory.Exists(Folder))foreach(string f in Directory.GetFiles(Folder,"*.txt")){string key=Path.GetFileNameWithoutExtension(f);bool have=false;foreach(TrackMemory m in all)if(m.Key==key){have=true;break;}
     if(!have){string[] parts=key.Split('-');float len;if(parts.Length>=3&&float.TryParse(parts[1].TrimEnd('m'),out len)){TrackMemory m=new TrackMemory(key,len,parts[0]!="sprint");Load(m);all.Add(m);}}}}catch(Exception){}
   List<View> v=new List<View>();foreach(TrackMemory m in all){View x=new View{Key=m.Key,Knowledge=m.Knowledge,Passes=m.TotalRuns};
    for(int b=0;b<m.Bins;b++){if(m.Incidents[b]>0){x.Trouble++;x.Incidents+=m.Incidents[b];}if(m.Drift[b]>.02f)x.Drift++;}
    string kind=m.Key.StartsWith("venue")?"Race Day track":m.Closed?"Circuit":"Sprint";x.Title=kind+", "+(m.Lap/1000f).ToString("0.0")+" km  ("+m.Key.Substring(m.Key.LastIndexOf('-')+1)+")";if(x.Passes>0)v.Add(x);}
   v.Sort((a,b)=>b.Passes.CompareTo(a.Passes));return v.ToArray();}
  public static void Forget(string key){TrackMemory m;lock(known)known.TryGetValue(key,out m);if(m!=null){lock(m.Gate){for(int i=0;i<m.Bins;i++){m.Speed[i]=1f;m.Drift[i]=m.Inset[i]=0f;m.Runs[i]=m.Incidents[i]=0;}m.Laps=0;m.Dirty=false;}}
   try{if(Folder!=null){string f=Path.Combine(Folder,key+".txt");if(File.Exists(f))File.Delete(f);}}catch(Exception ex){Debug.LogWarning("[RaceLab] track memory: "+ex.Message);}}
  public static void Forget(RaceCourse k){TrackMemory m=For(k);if(m==null)return;lock(m.Gate){for(int i=0;i<m.Bins;i++){m.Speed[i]=1f;m.Drift[i]=m.Inset[i]=0f;m.Runs[i]=m.Incidents[i]=0;}m.Laps=0;m.Dirty=true;}}
  public static void ForgetAll(){lock(known){foreach(TrackMemory m in known.Values)lock(m.Gate){for(int i=0;i<m.Bins;i++){m.Speed[i]=1f;m.Drift[i]=m.Inset[i]=0f;m.Runs[i]=m.Incidents[i]=0;}m.Laps=0;m.Dirty=true;}}
   try{if(Folder!=null&&Directory.Exists(Folder))foreach(string f in Directory.GetFiles(Folder,"*.txt"))File.Delete(f);}catch(Exception ex){Debug.LogWarning("[RaceLab] track memory: "+ex.Message);}}

  // ---- saved per course (main thread) ----
  static float nextFlush;
  public static void Flush(bool now){if(Folder==null)return;if(!now&&Time.realtimeSinceStartup<nextFlush)return;nextFlush=Time.realtimeSinceStartup+20f;
   List<TrackMemory> all;lock(known)all=new List<TrackMemory>(known.Values);foreach(TrackMemory m in all)if(m.Dirty)Save(m);}
  static string FileOf(TrackMemory m){return Path.Combine(Folder,m.Key+".txt");}
  static void Save(TrackMemory m){try{Directory.CreateDirectory(Folder);StringBuilder sb=new StringBuilder();
    lock(m.Gate){m.Dirty=false;sb.Append("RaceLab track memory 1|").Append(m.Key).Append('|').Append(m.Bins).Append('|').Append(m.Laps).Append('\n');
     for(int i=0;i<m.Bins;i++)sb.Append(m.Speed[i].ToString("0.0000",System.Globalization.CultureInfo.InvariantCulture)).Append(' ').Append(m.Drift[i].ToString("0.0000",System.Globalization.CultureInfo.InvariantCulture)).Append(' ').Append(m.Runs[i]).Append(' ').Append(m.Incidents[i]).Append(' ').Append(m.Inset[i].ToString("0.000",System.Globalization.CultureInfo.InvariantCulture)).Append('\n');}
    string tmp=FileOf(m)+".tmp";File.WriteAllText(tmp,sb.ToString());if(File.Exists(FileOf(m)))File.Delete(FileOf(m));File.Move(tmp,FileOf(m));}
   catch(Exception ex){Debug.LogWarning("[RaceLab] track memory not saved ("+m.Key+"): "+ex.Message);}}
  static void Load(TrackMemory m){if(Folder==null)return;try{string f=FileOf(m);if(!File.Exists(f))return;string[] lines=File.ReadAllLines(f);if(lines.Length<1)return;
    string[] head=lines[0].Split('|');if(head.Length<4||head[2]!=m.Bins.ToString())return; // the course changed length: start again
    int.TryParse(head[3],out m.Laps);
    for(int i=0;i<m.Bins&&i+1<lines.Length;i++){string[] p=lines[i+1].Split(' ');if(p.Length<4)continue;float v;int n;
     if(float.TryParse(p[0],System.Globalization.NumberStyles.Float,System.Globalization.CultureInfo.InvariantCulture,out v))m.Speed[i]=Mathf.Clamp(v,SpeedMin,SpeedMax);
     if(float.TryParse(p[1],System.Globalization.NumberStyles.Float,System.Globalization.CultureInfo.InvariantCulture,out v))m.Drift[i]=Mathf.Clamp(v,DriftMin,DriftMax);
     if(int.TryParse(p[2],out n))m.Runs[i]=n;if(int.TryParse(p[3],out n))m.Incidents[i]=n;
     if(p.Length>4&&float.TryParse(p[4],System.Globalization.NumberStyles.Float,System.Globalization.CultureInfo.InvariantCulture,out v))m.Inset[i]=Mathf.Clamp(v,0f,InsetMax);}}
   catch(Exception ex){Debug.LogWarning("[RaceLab] track memory not read ("+m.Key+"): "+ex.Message);}}
  public static void Clear(){Flush(true);lock(known)known.Clear();}
 }
 public sealed partial class RaceCourse {public TrackMemory Memory;} // this course's track memory (TrackMemory.For)
}
