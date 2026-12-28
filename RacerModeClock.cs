using System;
using System.Globalization;
using System.Text;
namespace CitiesStreetRacing {
 // Racer mode: how smoothly it runs, written into the crash recorder's steps every 20 s of driving (v20.1; user: "the game
 // stutters any time I drive ... the moment I land, it goes back to stuttering"). Which part of a frame took the time, which
 // made the garbage, how often the memory was cleaned up (every clean-up stops the picture), on the ground and in the air.
 // Plain sums, nothing of its own is allocated between two lines: VerifyClock.cs drives it offline.
 // What a frame is made of, in this order: the mode's own work up to Screen; Others: what else runs before the picture is
 // drawn (the game, other mods); Cars: ours being drawn; Picture: the city being drawn; Paint: the instruments being drawn over it (v21: apart from
 // Screen, their numbers, the map and the sounds); After: the wait for the next frame. Not in that order, but taken out of what they are part of:
 // Roamers: the racers met on the road and ghosts; Crowd: the people at the start and the finish; Bikes: riders; Files: what was won or bought, written down.
 public enum RmWork {City,Traffic,Minds,Steps,Show,Keep,People,Camera,Screen,Others,Cars,Picture,Paint,After,Roamers,Crowd,Bikes,Files}
 public sealed class RmClock {
  public const int Parts=18;public const float Every=20f;public const double Long=.1;
  readonly Func<double> now;readonly Func<long> memory;readonly Func<int> cleaned;
  readonly double[] took=new double[Parts],most=new double[Parts];readonly long[] made=new long[Parts];
  double at,began,worst;readonly double[] sum=new double[2];readonly int[] frames=new int[2],cleans=new int[2],longs=new int[2],longCleans=new int[2]; // 0 on the ground, 1 in the air
  long mem;int gcBegan;RmWork part=RmWork.After;bool open;public string About=""; // About: what else was going on
  public RmClock(Func<double> clock,Func<long> used,Func<int> collections){now=clock;memory=used;cleaned=collections;}
  // The mode stopped driving (menu, garage, left): what lies between is nobody's frame. What was counted so far stays.
  public void Stop(){open=false;}
  void Clear(){for(int i=0;i<Parts;i++){took[i]=most[i]=0;made[i]=0;}for(int i=0;i<2;i++){sum[i]=0;frames[i]=cleans[i]=longs[i]=longCleans[i]=0;}worst=0;}
  // From here on it is this part's time. (Memory in use falls at a clean-up: then nothing is known of what was made.)
  public void Mark(RmWork p){if(!open)return;double t=now();long m=memory();int i=(int)part;double d=t-at;took[i]+=d;if(d>most[i])most[i]=d;if(m>mem)made[i]+=m-mem;at=t;mem=m;part=p;}
  // The same, for something inside another part: which one that was, to go back to it with Mark.
  public RmWork Turn(RmWork p){RmWork was=part;Mark(p);return was;}
  // A new frame begins (the last one ends). The line to write down, or null.
  public string Frame(bool air){string line=null;if(open){Mark(part);double d=at-began;int k=wasAir?1:0,g=cleaned(),c=g-gcBegan;frames[k]++;sum[k]+=d;cleans[k]+=c;if(d>worst)worst=d;if(d>Long){longs[k]++;if(c>0)longCleans[k]++;}gcBegan=g;if(sum[0]+sum[1]>=Every){line=Line();Clear();}}
   else{open=true;at=now();mem=memory();gcBegan=cleaned();}
   began=at;wasAir=air;part=RmWork.City;return line;}
  bool wasAir;
  // Racer mode is left: what is still to be written, or null (too little).
  public string Finish(){Stop();string line=sum[0]+sum[1]>=3?Line():null;Clear();return line;}
  static string N(double v,string f){return v.ToString(f,CultureInfo.InvariantCulture);}
  string Half(int k,string name){if(frames[k]==0)return "";return "; "+name+" "+N(sum[k],"0.0")+" s at "+N(frames[k]/Math.Max(.001,sum[k]),"0")+" fps, "+cleans[k]+" clean-ups, "+longs[k]+" frames over "+N(Long*1000,"0")+" ms ("+longCleans[k]+" with a clean-up)";}
  string Line(){int n=Math.Max(1,frames[0]+frames[1]);double s=Math.Max(.001,sum[0]+sum[1]);StringBuilder o=new StringBuilder("racer mode ran");o.Append(Half(0,"on the ground")).Append(Half(1,"in the air")).Append("; longest frame ").Append(N(worst*1000,"0")).Append(" ms; memory in use ").Append(memory()/1048576).Append(" MB; ").Append(About).Append("; each part, ms a frame (longest) and MB made a second:");
   for(int i=0;i<Parts;i++)o.Append(i==0?" ":", ").Append((RmWork)i).Append(' ').Append(N(took[i]*1000/n,"0.00")).Append(" (").Append(N(most[i]*1000,"0")).Append(") ").Append(N(made[i]/1048576.0/s,"0.0"));return o.ToString();}
 }
}
