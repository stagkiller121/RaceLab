using System;
using System.Collections.Generic;
using UnityEngine;
namespace CitiesStreetRacing {
 // v22: a city race with the player in it, once the player is in: it goes on for whoever watches the rest, and the player's word (or 45 s) ends it, the rest being
 // decided by RmSettle: how far each has to go, how fast it has been and is, how good it is. Simulation thread.
 public static partial class Street {
  static Sprint waitOf;static float waitFrom;
  static Racer Player(Sprint r){ushort car=PlayerDrive.Car;if(car==0)return null;foreach(Racer c in r.Cars)if(c.Car==car)return c;return null;}
  // Whether the player, who is in (or out), waits no longer.
  static bool Decided(Sprint r,Racer you){if(you==null||you.Place==0)return false;if(waitOf!=r){waitOf=r;waitFrom=clock;}
   if(!PlayerDrive.TakeSkip()&&!(clock-waitFrom>AfterWinner+(r.Format==HeatFormat.TimeAttack?r.StartCount*TimeAttackGap:0f)))return false;waitOf=null;try{Decide(r);}catch(Exception ex){Debug.LogError("[StreetRacing] The rest of a race: "+ex);}return true;}
  static void Decide(Sprint r){int n=r.Cars.Count;float now=clock-r.Start;float[] needs=new float[n],done=new float[n],ends=new float[n],gone=new float[n];
   for(int i=0;i<n;i++){Racer c=r.Cars[i];needs[i]=-1f;if(c.Place>0||c.Eliminated||c.Hunted||!RaceEngine.Drives(c.Car)||RaceEngine.Health(c.Car)<=0f)continue; /* (one that is wrecked, chased or lost comes in no more) */
    float along,end;Way(r,c,out along,out end);gone[i]=along;ends[i]=end;RacerStats st=Stats[c.Car];float talent=st!=null?.5f*st.Handling+.3f*st.Accel+.2f*st.Grip:.5f;needs[i]=RmSettle.Needs(end-along,along,now-c.Offset,RaceEngine.Speed(c.Car),talent,st!=null?st.Top:0f);
    if(r.Format==HeatFormat.TimeAttack)needs[i]+=Math.Max(0f,c.Offset-now);} /* (not sent off yet) */
   RmSettle.Times(needs,done,now);
   for(;;){int k=-1;for(int i=0;i<n;i++)if(needs[i]>=0f&&(k<0||done[i]<done[k]))k=i;if(k<0)break;needs[k]=-1f;Racer c=r.Cars[k];c.Place=++r.Finishers;c.Next=r.Seq.Count;c.Time=Math.Max(.1f,done[k]-c.Offset);
    if(r.Format==HeatFormat.Joker&&!(RaceEngine.Jokers(c.Car)==0&&r.Course!=null&&ends[k]-gone[k]>r.Course.LapLength*.6f))c.Time+=RaceEngine.JokerFine(c.Car); /* (with most of a lap to go it would still have taken it) */
    Capture(c);c.LapsDone=Math.Max(c.LapsDone,r.Laps);if(r.Format==HeatFormat.Drift)c.Drift*=Mathf.Clamp(ends[k]/Math.Max(1f,Math.Max(gone[k],ends[k]*.3f)),1f,2f); /* (what it would still have made) */
    if(c.Place==1){r.WinnerTime=c.Time;r.WinnerCar=c.Car;r.WinnerAt=clock;if(Ranked(r))RaceNews.Add(c.Car,0,NewsKind.Win,0f,"\""+r.Name+"\"");}else if(r.Format==HeatFormat.PinkSlip&&c.Place==2)RaceNews.Add(r.WinnerCar,c.Car,NewsKind.PinkSlip);}}
  // Metres done and metres in all: along the course, or from checkpoint to checkpoint without one.
  static void Way(Sprint r,Racer c,out float along,out float end){if(r.Course!=null){float[] cp=r.Course.Checkpoints;end=cp[Math.Min(cp.Length,r.Seq.Count)-1];along=RaceEngine.Progress(c.Car);if(along<0f)along=c.Next>0?cp[Math.Min(c.Next,cp.Length)-1]:0f;return;}
   end=along=0f;for(int i=1;i<r.Seq.Count;i++){float d=(r.Seq[i]-r.Seq[i-1]).magnitude;end+=d;if(i<=c.Next)along+=d;}Vector3 p=VehicleManager.instance.m_vehicles.m_buffer[c.Car].GetLastFramePosition();if(c.Next<r.Seq.Count)along=Math.Max(0f,along-(r.Seq[c.Next]-p).magnitude);end=Math.Max(end,along);}
 }
}
