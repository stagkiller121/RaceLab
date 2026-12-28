// Offline tests of v25's sounds.
using System;
using System.Linq;
using UnityEngine;
using CitiesStreetRacing;
public static partial class VerifyHarmony {
 static void V25_NoiseMade(){System.Diagnostics.Stopwatch w=System.Diagnostics.Stopwatch.StartNew();Action<string,float[],bool> ok=(n,d,loop)=>{float top=d.Max(x=>Math.Abs(x)),mean=d.Average(),step=0f;double sum=0;for(int i=0;i<d.Length;i++){sum+=d[i]*d[i];if(i>0)step=Math.Max(step,Math.Abs(d[i]-d[i-1]));}Require(d.Length>2000&&top<=1f&&top>.3f&&Math.Abs(mean)<.05f&&Math.Sqrt(sum/d.Length)>.02,"sounds: "+n+" ("+d.Length/22050f+" s, peak "+top.ToString("0.00")+")");if(loop)Require(Math.Abs(d[0]-d[d.Length-1])<=step+.02f,"sounds: "+n+" goes round without a click");};
  ok("the blower",RmNoises.Whine(),true);ok("water",RmNoises.Water(),true);ok("the crowd",RmNoises.Murmur(),true);ok("a groan",RmNoises.Groan(),false);for(int i=41;i<44;i++)ok("cheer "+i,RmNoises.Cheer(i),false);Console.WriteLine("  sounds made in "+w.ElapsedMilliseconds+" ms");Require(w.ElapsedMilliseconds<15000,"sounds: made in good time");}
 static void V25_NoiseHeard(){Vector3 z=Vector3.zero;Require(RmNoises.Bend(z,z,new Vector3(0,0,50),new Vector3(0,0,-40))>1.1f&&RmNoises.Bend(z,z,new Vector3(0,0,-50),new Vector3(0,0,-40))<.93f&&Math.Abs(RmNoises.Bend(z,new Vector3(0,0,40),new Vector3(0,0,50),new Vector3(0,0,40))-1f)<.001f&&RmNoises.Bend(z,z,z,Vector3.one)==1f,"pitch: higher as it comes, lower as it goes, the same beside it");Require(RmNoises.Side(z,Vector3.right,new Vector3(30,0,1))>.7f&&RmNoises.Side(z,Vector3.right,new Vector3(-30,0,1))<-.7f&&RmNoises.Side(z,Vector3.right,new Vector3(0,0,30))==0f,"sides: left and right");
  Require(RmNoises.Walls(true,false,false,false)==1f&&RmNoises.Walls(false,true,false,false)>.5f&&RmNoises.Walls(false,false,true,true)>RmNoises.Walls(false,false,true,false)&&RmNoises.Walls(false,false,false,false)==0f,"echo: tunnels most, open streets none");
  float l;Require(RmNoises.Of(RmDeed.Drift,900f,20f,out l)==RmNoises.Mood.Cheer&&l>.4f&&RmNoises.Of(RmDeed.Drift,900f,300f,out l)==RmNoises.Mood.None&&RmNoises.Of(RmDeed.Crash,20f,20f,out l)==RmNoises.Mood.Groan&&RmNoises.Of(RmDeed.CarBought,20f,2f,out l)==RmNoises.Mood.None,"crowd: what it cheers for");}
}
