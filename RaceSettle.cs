using System;
using System.Collections.Generic;
using UnityEngine;
namespace CitiesStreetRacing {
 // Who is where when nobody waits for the rest: from how far each has to go, how fast it has been and is, and how good it is. No luck in it. Both kinds of races use it.
 public static class RmSettle {
  // left: metres to go; gone: metres driven; time: seconds raced; speed: m/s now; talent 0-1; most: its top speed. How many seconds more it needs.
  public static float Needs(float left,float gone,float time,float speed,float talent,float most){
   left=Good(left)?Math.Max(0f,left):0f;speed=Good(speed)?Math.Max(0f,speed):0f;most=Good(most)&&most>5f?most:60f;talent=Good(talent)?Mathf.Clamp01(talent):.5f;
   float so=Good(gone)&&Good(time)&&time>3f&&gone>20f?gone/time:most*.45f; // what it has made of these streets so far
   so=Mathf.Clamp(so,8f,most*.95f)*(.97f+.06f*talent);
   float near=Mathf.Exp(-left/220f),now=Mathf.Clamp(speed,so*.6f,most),pace=Mathf.Lerp(so,now,near*.75f); // close to the line it is how fast it is going that counts
   float held=speed<so*.5f?(so*.5f-speed)/6f:0f; // (it stands or has just been hit: it has to get going first)
   return left/Math.Max(4f,pace)+held;}
  static bool Good(float v){return !float.IsNaN(v)&&!float.IsInfinity(v);}
  // needs[i] of those still driving (less than 0: not one of them) into finishing times after `now`, no two the same.
  public static void Times(float[] needs,float[] done,float now){for(int i=0;i<needs.Length;i++){if(needs[i]<0f)continue;float t=now+Math.Max(.05f,needs[i]);for(bool again=true;again;){again=false;for(int k=0;k<i;k++)if(needs[k]>=0f&&Math.Abs(done[k]-t)<.005f){t+=.01f;again=true;}}done[i]=t;}}
  // The end of a racer mode race whose rest nobody waits for: needs[i]>=0 for everybody still driving. They finish in that order, all behind who is in already;
  // in a knockout only as many as would have been left, the slowest dropping out one after the other as if at the checkpoints to come.
  public static void Race(RmRace r,float[] needs){int n=r.Who.Length;float[] done=new float[n];for(int i=0;i<n;i++){RmRunner w=r.Who[i];done[i]=w.Done;if(w.Done>=0f||w.Out)needs[i]=-1f;}Times(needs,done,r.Time);
   if(r.E.Kind==RmKind.Knock&&n>2){int run=0,home=0;for(int i=0;i<n;i++){if(r.Who[i].Out)continue;run++;if(needs[i]<0f)home++;}int stay=Math.Max(home,run-Math.Max(0,n-2-r.Round))-home,go=run-home-stay;r.Round=n-2;
    for(int k=0;k<go;k++){int last=-1;for(int i=0;i<n;i++)if(needs[i]>=0f&&(last<0||done[i]>done[last]))last=i;if(last<0)break;needs[last]=-1f;RmRunner w=r.Who[last];w.Out=true;w.Why=RmRace.Knocked;w.OutAt=r.Time+.01f*(k+1);}}
   for(int i=0;i<n;i++){if(needs[i]<0f)continue;RmRunner w=r.Who[i];w.Done=done[i]+w.Extra;w.Got=r.E.Gates;w.Near=-1f;for(int k=0;k<w.Had.Length;k++)w.Had[k]=true;}r.Rank();}
 }
}
