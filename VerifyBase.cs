// Offline tests: a frame of no length, the interface's drawings, the garage building's model. See VerifyStreet.cs.
using System;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;
using CitiesStreetRacing;
public static partial class VerifyHarmony {
 static void V20_NoTime(){RmInput gas=new RmInput{Throttle=1f};RmInput[] how={new RmInput(),gas,new RmInput{Throttle=1f,Steer=1f,Hand=true},new RmInput{Brake=1f},new RmInput{Throttle=1f,Nitro=true},new RmInput{Throttle=1f,Lean=true,LeanX=1f}};
  foreach(CarType t in Enum.GetValues(typeof(CarType)))for(int k=0;k<how.Length*2;k++){RmWorld w=new RmWorld();RmCar c=RmNew(t);if(k%how.Length!=0&&k%how.Length!=3)RmRun(c,w,gas,2f);RmRun(c,w,how[k%how.Length],1f);if(k>=how.Length){c.P.y+=3f;c.Step(gas,w,1f/120f);}Vector3 p=c.P;c.Step(how[k%how.Length],w,0f);
   if(!c.Sane||(c.P-p).sqrMagnitude>0f)Fail("racer mode: a frame of no length spoils a "+t+" ("+k+")");c.Step(gas,w,float.NaN);RmRun(c,w,gas,1f);if(!c.Sane)Fail("racer mode: not whole a second after a frame of no length: "+t+" ("+k+")");}
  Require(true,"racer mode: a frame of no length changes nothing, standing, driving, sliding, reversing or in the air");
  {RmWorld w=new RmWorld();RmCar c=RmNew();RmRun(c,w,gas,3f);float z=c.P.z;c.Step(gas,w,0f);RmRun(c,w,gas,1f);Require(c.Sane&&c.P.z>z+20f,"racer mode: and it drives on after one");
   c.P=c.V=new Vector3(float.NaN,0f,0f);c.Rpm=c.Wheel=c.Damage=c.Meter=float.NaN;Require(!c.Sane,"racer mode: a car gone bad is noticed");c.Put(Vector3.up*.3f,0f);RmRun(c,w,gas,1f);Require(c.Sane&&c.P.z>1f,"racer mode: put back it drives again");}}
 static void V20_Art(){Require(UiArt.Paths.Length==Enum.GetValues(typeof(Ic)).Length,"interface: a drawing for every icon");for(int k=1;k<UiArt.Paths.Length;k++){float ink=0f;foreach(Color c in UiArt.Icon(k,14))ink+=c.a;if(ink<6f)Fail("interface: icon "+(Ic)k+" is all but empty at 14 pixels");}
  Color[] p=UiArt.Plate(28,10f,Color.white,Color.white,Color.black,1f);Require(p[0].a<.05f&&p[14*28+14].a>.99f,"interface: a plate has round corners and a solid middle");bool more;string s=UiArt.Short(new string('a',30)+". "+new string('b',200),110,out more);Require(more&&s.Length<=112,"interface: a long text is cut short");
  Require(UiArt.DarkText(new Color(1f,.85f,.25f))&&!UiArt.DarkText(new Color(.85f,.15f,.1f)),"interface: dark words on gold, light ones on red");}
}
