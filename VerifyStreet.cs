// Offline oracle for Harmony patches: runs in the game's own Mono 2.0 (Cities_Skylines/Mono/bin/mono.exe).
// 1) Really applies every ZombieLab patch through Hooks.Install with the game's Harmony 2.x.
// 2) Independently re-checks every applied patch's parameter binding with Harmony's injection rules,
//    so a mismatch that Harmony would only reject at load time in game is reported here.
using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using PR = CitiesStreetRacing.PursuitRules;
using RR = CitiesStreetRacing.RaceRules;
using Plat = CitiesStreetRacing.Plat;
using LinuxPad = CitiesStreetRacing.LinuxPad;
using UnityPad = CitiesStreetRacing.UnityPad;
using XPad = CitiesStreetRacing.XPad;
using CrashRecorder = CitiesStreetRacing.CrashRecorder;
using RmInput = CitiesStreetRacing.RmInput;
using RmMath = CitiesStreetRacing.RmMath;
using RmSpec = CitiesStreetRacing.RmSpec;
using RmContact = CitiesStreetRacing.RmContact;
using RmBox = CitiesStreetRacing.RmBox;
using RmCar = CitiesStreetRacing.RmCar;
using RmBody = CitiesStreetRacing.RmBody;
using RmShape = CitiesStreetRacing.RmShape;
using RmRoad = CitiesStreetRacing.RmRoad;
using RmGraph = CitiesStreetRacing.RmGraph;
using RmPath = CitiesStreetRacing.RmPath;
using RmKind = CitiesStreetRacing.RmKind;
using RmEvent = CitiesStreetRacing.RmEvent;
using RmRace = CitiesStreetRacing.RmRace;
using RmDriver = CitiesStreetRacing.RmDriver;
using IRmWorld = CitiesStreetRacing.IRmWorld;
using RmHooks = CitiesStreetRacing.RmHooks;
using CarType = CitiesStreetRacing.CarType;
using Vector2 = UnityEngine.Vector2;
using Vector3 = UnityEngine.Vector3;
using Mathf = UnityEngine.Mathf;

public static partial class VerifyHarmony { // (more of it in the other Verify*.cs files: every static method there named V20_... is run too)
 static void Require(bool ok,string what){if(ok)Console.WriteLine("pass "+what);else Fail("rule: "+what);}
 static object Call(Assembly mod,string type,string name,params object[] args){Type[] sig=Array.ConvertAll(args,a=>a.GetType());return mod.GetType(type,true).GetMethod(name,sig).Invoke(null,args);}
 static void Rules(Assembly mod){
  // Sight / escape: seen within the sight distance on the same level; escape after the evade time, longer with heat.
  Require(PR.InSight(149,1,150)&&!PR.InSight(151,0,150)&&!PR.InSight(50,8,150),"sight distance and level");
  Require(PR.EvadeTime(15,1)==15&&PR.EvadeTime(15,3)==19&&PR.EvadeTime(1,1)==3,"evade time 15 s, +2 s per heat");
  Require(!PR.Escaped(14.5f,15,1)&&PR.Escaped(15,15,1)&&!PR.Escaped(18,15,3)&&PR.Escaped(19,15,3),"escape only after staying out of sight");
  // Heat and units: no time limit, heat grows; units grow with heat up to 8.
  Require(PR.Heat(0,0)==1&&PR.Heat(31,0)==2&&PR.Heat(80,0)==3&&PR.Heat(130,0)==4&&PR.Heat(500,0)==5&&PR.Heat(10,4)==3&&PR.Heat(500,10)==5,"heat by time and incidents");
  Require(PR.Units(1,3)==3&&PR.Units(3,3)==5&&PR.Units(5,4)==8&&PR.Units(5,2)==6,"units per heat, max 8");
  // v11: who calls the police from the area - 5% floor, people +45, noise +25, traffic +25 (clipped), a fifth less at night, 2-95%
  {Func<float,float,float,bool,int> ch=CitiesStreetRacing.PoliceCallRules.Chance;Require(ch(0,0,0,false)==5&&ch(1,1,1,false)==95&&ch(.5f,.4f,.3f,false)==45&&ch(.5f,.4f,.3f,true)==36&&ch(0,0,0,true)==4&&ch(3,-1,0,false)==50,"police call chance from the area");}
  // v11: one police car for every use - top speed 10.8-12.6 before the scale, tuned, planted
  {CitiesStreetRacing.RacerStats p0=CitiesStreetRacing.RacerRules.Police(0,0,0),p1=CitiesStreetRacing.RacerRules.Police(1,1,1);Require(Math.Abs(p0.Top-10.8f)<.001f&&Math.Abs(p1.Top-12.6f)<.001f&&p0.Accel>=.65f&&p1.Handling<=.871f&&p0.Class==1,"police car numbers");}
  Require(PR.Boxed(3,2,2)&&!PR.Boxed(2.5f,2,2)&&!PR.Boxed(3,1,2)&&!PR.Boxed(3,2,1),"boxed in arrest");
  Require(PR.Surrounded(3,3,1f)&&!PR.Surrounded(2,4,0f)&&!PR.Surrounded(3,2,0f)&&!PR.Surrounded(4,4,5f)&&PR.StuckBeside(5.5f,4f)&&!PR.StuckBeside(5f,4f)&&!PR.StuckBeside(8f,12f),"v13 arrest: surrounded by 3 units on 3 sides, or stopped 5 s+ with a unit beside it");
  Require(PR.BlockAhead(0)==140&&PR.BlockAhead(8)>200&&PR.BlockAhead(100)==320&&PR.SpikeAhead(8)>150&&PR.SpikeAhead(8)<PR.BlockAhead(8),"spikes before roadblocks, further when faster");
  // Spike crossing (XZ): a car driving across the strip crosses it; parallel or short of it does not.
  UnityEngine.Vector3 s0=new UnityEngine.Vector3(-4,0,10),s1=new UnityEngine.Vector3(4,0,10);
  Require(PR.Crosses(new UnityEngine.Vector3(0,0,6),new UnityEngine.Vector3(0,0,14),s0,s1),"car crosses the strip");
  Require(!PR.Crosses(new UnityEngine.Vector3(0,0,2),new UnityEngine.Vector3(0,0,9),s0,s1)&&!PR.Crosses(new UnityEngine.Vector3(6,0,6),new UnityEngine.Vector3(6,0,14),s0,s1),"short of it or beside it");
  // Races: 2-4 cars, limited by availability; report chance and delay.
  int[] sizes=new int[5];for(int r=0;r<100;r++)sizes[RR.GroupSize(r,4)]++;Require(sizes[2]==40&&sizes[3]==35&&sizes[4]==25,"2 cars 40%, 3 cars 35%, 4 cars 25%");
  Require(RR.GroupSize(99,2)==2&&RR.GroupSize(99,3)==3&&RR.GroupSize(0,1)==1,"limited by the cars nearby");
  Require(RR.Reported(59,60)&&!RR.Reported(60,60)&&!RR.Reported(0,0)&&RR.Reported(99,100),"report chance");
  Require(RR.ReportDelay(0)==5&&RR.ReportDelay(10)==15&&RR.ReportDelay(11)==5,"report after 5-15 s");
  // Racer classes and stats: rolled inside the class, all different; corners slow by handling; aggression.
  CitiesStreetRacing.RacerClass[] classes=CitiesStreetRacing.RacerRules.Defaults();Require(classes.Length==4&&classes[0].Name=="Street"&&classes[3].Name=="Exotic","four default classes");
  CitiesStreetRacing.RacerStats a=CitiesStreetRacing.RacerRules.Roll(classes[2],2,0,0,0,0),b=CitiesStreetRacing.RacerRules.Roll(classes[2],2,1,1,1,1);
  Require(a.Top==classes[2].TopMin&&b.Top==classes[2].TopMax&&a.Accel<b.Accel&&a.Handling<b.Handling&&a.Class==2,"stats rolled inside the class range");
  Require(CitiesStreetRacing.RacerRules.Target(b,0)==b.Top&&CitiesStreetRacing.RacerRules.Target(b,.5f)<b.Top&&CitiesStreetRacing.RacerRules.Target(b,.5f)>=b.Top*.45f,"full speed on straights, slower in bends");
  CitiesStreetRacing.RacerStats grip=new CitiesStreetRacing.RacerStats{Top=10,Handling=.95f},loose=new CitiesStreetRacing.RacerStats{Top=10,Handling=.35f};Require(CitiesStreetRacing.RacerRules.Target(grip,.4f)>CitiesStreetRacing.RacerRules.Target(loose,.4f),"better handling corners faster");
  Require(CitiesStreetRacing.RacerRules.Braking(1,new CitiesStreetRacing.RacerStats{Aggression=1,Brakes=.5f})==2&&CitiesStreetRacing.RacerRules.Gap(10,new CitiesStreetRacing.RacerStats{Aggression=1})==6,"aggressive racers brake later and tailgate");
  Require(CitiesStreetRacing.RacerRules.Boost(new CitiesStreetRacing.RacerStats{Accel=1})>CitiesStreetRacing.RacerRules.Boost(new CitiesStreetRacing.RacerStats{Accel=0}),"acceleration stat");
  Require(!CitiesStreetRacing.RacerRules.SelfCrash(0,10,10,.5f,0)&&CitiesStreetRacing.RacerRules.SelfCrash(60,10,10,60,.5)&&!CitiesStreetRacing.RacerRules.SelfCrash(2,10,10,.5f,.001),"self crash chance per minute (0 off)");
  Require(CitiesStreetRacing.RacerRules.Overlap(.5f,1,0,2,4)&&!CitiesStreetRacing.RacerRules.Overlap(3,1,0,2,4)&&!CitiesStreetRacing.RacerRules.Overlap(.5f,1,3,2,4),"contact boxes");
  Require(CitiesStreetRacing.Garage.Guess("Supercar Sport")==3&&CitiesStreetRacing.Garage.Guess("Sedan")==0,"class guess for unassigned models");
  // Meet-ups: start racing when enough cars arrived; grid slots centred; parking alternates sides.
  Require(CitiesStreetRacing.MeetRules.SlotOffset(0,2)==-1.6f&&CitiesStreetRacing.MeetRules.SlotOffset(1,2)==1.6f&&CitiesStreetRacing.MeetRules.SlotOffset(1,3)==0,"grid slots side by side");
  // Overtaking and shortcuts.
  Require(CitiesStreetRacing.PassRules.Blocking(.5f,15,9,4)&&!CitiesStreetRacing.PassRules.Blocking(3.3f,15,9,4)&&!CitiesStreetRacing.PassRules.Blocking(.5f,15,9,9)&&!CitiesStreetRacing.PassRules.Blocking(.5f,-5,9,2)&&!CitiesStreetRacing.PassRules.Blocking(.5f,40,9,2),"slower car ahead in my lane blocks me");
  Require(CitiesStreetRacing.PassRules.InGap(-3,10,-3.3f)&&!CitiesStreetRacing.PassRules.InGap(0,10,-3.3f)&&CitiesStreetRacing.PassRules.InGap(-3.3f,-5,-3.3f)&&!CitiesStreetRacing.PassRules.InGap(-3.3f,-9,-3.3f),"gap occupied ahead or alongside");
  Require(CitiesStreetRacing.PassRules.Passed(-8)&&!CitiesStreetRacing.PassRules.Passed(-5),"back in once the car is behind");
  float lat=0;for(int k=0;k<100;k++)lat=CitiesStreetRacing.PassRules.Step(lat,-3.3f);Require(lat==-3.3f&&CitiesStreetRacing.PassRules.Step(-3.3f,0)>-3.3f,"smooth swing out and back");
  Require(CitiesStreetRacing.PassRules.GoodDetour(200,900,1000,.5f)&&!CitiesStreetRacing.PassRules.GoodDetour(100,900,1000,.5f)&&!CitiesStreetRacing.PassRules.GoodDetour(200,980,1000,.5f)&&!CitiesStreetRacing.PassRules.GoodDetour(200,900,1000,-.5f),"detour: 150-350 m, gains on the finish, not backwards");
  // Meet v2: random parking off the grid, night start, morning end, moving for traffic.
  float bk,sd;Require(!CitiesStreetRacing.MeetRules.ParkOffset(.15,.2,.2,5,out bk,out sd)&&CitiesStreetRacing.MeetRules.ParkOffset(.9,.2,.2,5,out bk,out sd)&&sd<0&&CitiesStreetRacing.MeetRules.ParkOffset(.9,.8,.8,5,out bk,out sd)&&sd==5.4f,"random parking: never on the grid, lane edge or curb, both sides");
  Require(CitiesStreetRacing.MeetRules.Night(true,22)&&CitiesStreetRacing.MeetRules.Night(true,1)&&!CitiesStreetRacing.MeetRules.Night(true,12)&&CitiesStreetRacing.MeetRules.Night(false,12),"meets start at night");
  Require(CitiesStreetRacing.MeetRules.Morning(true,5)&&!CitiesStreetRacing.MeetRules.Morning(true,2)&&!CitiesStreetRacing.MeetRules.Morning(false,5),"morning ends the meet");
  Require(CitiesStreetRacing.MeetRules.InTheWay(1,20,3,3)&&CitiesStreetRacing.MeetRules.InTheWay(1,8,0,0)&&!CitiesStreetRacing.MeetRules.InTheWay(4,10,3,3)&&!CitiesStreetRacing.MeetRules.InTheWay(1,20,-3,3),"traffic coming at a parked car");
  Require(CitiesStreetRacing.MeetRules.ReadyToRace(2,3,5)&&!CitiesStreetRacing.MeetRules.ReadyToRace(2,1,5)&&CitiesStreetRacing.MeetRules.ReadyToRace(2,1,45)&&!CitiesStreetRacing.MeetRules.ReadyToRace(1,9,99),"heats while two or more wait");
  // Need for Speed behaviours.
  Require(CitiesStreetRacing.NfsRules.Slip(0,10,.5f)==0&&CitiesStreetRacing.NfsRules.Slip(1,2,.5f)==0&&CitiesStreetRacing.NfsRules.Slip(1,10,.4f)>CitiesStreetRacing.NfsRules.Slip(1,10,.9f)&&CitiesStreetRacing.NfsRules.Slip(-5,12,.3f)==-35f,"drift slip from turn rate and speed, poorer handling slides more");
  Require(CitiesStreetRacing.NfsRules.Charges(0)==1&&CitiesStreetRacing.NfsRules.Charges(1)==2&&CitiesStreetRacing.NfsRules.Charges(3)==3,"nitro charges by class");
  Require(CitiesStreetRacing.NfsRules.WantsNitro(1,0,.9f,true,5,.1)&&!CitiesStreetRacing.NfsRules.WantsNitro(0,0,.9f,true,5,.1)&&!CitiesStreetRacing.NfsRules.WantsNitro(1,1,.9f,true,5,.1)&&!CitiesStreetRacing.NfsRules.WantsNitro(1,0,.9f,false,10,.01)&&CitiesStreetRacing.NfsRules.WantsNitro(1,0,.9f,false,30,.01),"nitro on straights to catch a rival or late in the race");
  Require(Math.Abs(CitiesStreetRacing.NfsRules.SpeedFactor(true,true)-1.458f)<.001f&&CitiesStreetRacing.NfsRules.SpeedFactor(false,false)==1,"nitro and slipstream speed");
  // v6
  {var pts=new System.Collections.Generic.List<UnityEngine.Vector3>{new UnityEngine.Vector3(1,0,0),new UnityEngine.Vector3(2,0,0)};UnityEngine.Vector3 meet=new UnityEngine.Vector3(0,0,0);
   var sprint=CitiesStreetRacing.TrackRules.Sequence(CitiesStreetRacing.TrackKind.Sprint,meet,pts,3);var circuit=CitiesStreetRacing.TrackRules.Sequence(CitiesStreetRacing.TrackKind.Circuit,meet,pts,2);
   Require(sprint.Count==2&&sprint[1].x==2&&circuit.Count==6&&circuit[2]==meet&&circuit[5]==meet&&circuit[3].x==1,"route order: sprint to the last checkpoint, circuit laps through the start line");}
  Require(CitiesStreetRacing.TrackRules.Progress(3,10,0)>CitiesStreetRacing.TrackRules.Progress(3,50,0)&&CitiesStreetRacing.TrackRules.Progress(4,500,0)>CitiesStreetRacing.TrackRules.Progress(3,1,0)&&CitiesStreetRacing.TrackRules.Progress(0,0,1)>CitiesStreetRacing.TrackRules.Progress(99,0,0)&&CitiesStreetRacing.TrackRules.Progress(0,0,1)>CitiesStreetRacing.TrackRules.Progress(0,0,2),"standings: finishers first in finishing order, then checkpoints, then distance");
  Require(CitiesStreetRacing.TrackRules.Ordinal(1)=="1st"&&CitiesStreetRacing.TrackRules.Ordinal(2)=="2nd"&&CitiesStreetRacing.TrackRules.Ordinal(3)=="3rd"&&CitiesStreetRacing.TrackRules.Ordinal(4)=="4th"&&CitiesStreetRacing.TrackRules.Ordinal(11)=="11th"&&CitiesStreetRacing.TrackRules.Ordinal(22)=="22nd","place names");
  Require(CitiesStreetRacing.BlockRules.Slot(1,3,6)==0&&CitiesStreetRacing.BlockRules.Slot(0,3,6)<0&&CitiesStreetRacing.BlockRules.Slot(2,3,6)>0&&Math.Abs(CitiesStreetRacing.BlockRules.Slot(0,3,6)+CitiesStreetRacing.BlockRules.Slot(2,3,6))<.001f&&CitiesStreetRacing.BlockRules.Slot(0,1,6)==0,"roadblock: three cars side by side across the road");
  Require(CitiesStreetRacing.BlockRules.Side(2.2f,0,0,4.5f)&&!CitiesStreetRacing.BlockRules.Side(.5f,0,0,4.5f)&&!CitiesStreetRacing.BlockRules.Side(2.2f,0,6,4.5f)&&!CitiesStreetRacing.BlockRules.Side(4f,0,0,4.5f),"shove: side by side only");
  Require(Math.Abs(CitiesStreetRacing.NfsRules.Slip(2,10,.6f,.2f,.9f))>Math.Abs(CitiesStreetRacing.NfsRules.Slip(2,10,.6f,.9f,.1f))&&CitiesStreetRacing.NfsRules.Lean(2,10,0,.2f).magnitude>CitiesStreetRacing.NfsRules.Lean(2,10,0,.9f).magnitude&&CitiesStreetRacing.NfsRules.Lean(50,50,50,0).magnitude<=.6001f,"setup: loose drifty cars slide more, soft suspension leans more, lean is capped");
  {float a0,b0,a3,b3,a7,b7,g0,t0;CitiesStreetRacing.MeetRules.Grid(0,8,7f,out a0,out b0);CitiesStreetRacing.MeetRules.Grid(3,8,7f,out a3,out b3);CitiesStreetRacing.MeetRules.Grid(7,8,7f,out a7,out b7);CitiesStreetRacing.MeetRules.Grid(0,2,7f,out g0,out t0);
   Require(b0==0&&b3==0&&b7==7&&a0<0&&a3>0&&Math.Abs(a0+a3)<.001f&&Math.Abs(g0+1.6f)<.001f&&t0==0,"test race grid: rows of four, 7 m apart, centred");}
  {float mn,mx;CitiesStreetRacing.LineRules.Bounds(1.8f,7f,out mn,out mx);float cr=CitiesStreetRacing.LineRules.Cruise(0,mn,mx);
   Require(Math.Abs(mn+7.7f)<.001f&&Math.Abs(mx-4.1f)<.001f&&Math.Abs(CitiesStreetRacing.LineRules.Cruise(-1,mn,mx)-mn)<.001f&&Math.Abs(cr+1.8f)<.001f&&CitiesStreetRacing.LineRules.Corner(2,10,mn,mx,cr)>cr&&CitiesStreetRacing.LineRules.Corner(-2,10,mn,mx,cr)<cr,"full road: kerb to kerb from any lane, own line on straights, inside in bends");
   Require(CitiesStreetRacing.LineRules.Busy(3.5f,40f,3f,10f)&&!CitiesStreetRacing.LineRules.Busy(3.5f,40f,3f,0f)&&!CitiesStreetRacing.LineRules.Busy(6f,10f,3f,0f)&&!CitiesStreetRacing.LineRules.Busy(3f,-10f,3f,0f),"lines: oncoming cars seen further ahead");}
  {float vn,vx;CitiesStreetRacing.LineRules.Bounds(1.8f,7f,3f,out vn,out vx);UnityEngine.Vector3 flat=CitiesStreetRacing.LineRules.Contact(10,10,10,10,10,2,1,0),nose=CitiesStreetRacing.LineRules.Contact(9,10,10,10,10,2,1,0),side=CitiesStreetRacing.LineRules.Contact(10,10,10,10.5f,10,2,1,0),dip=CitiesStreetRacing.LineRules.Contact(9.5f,9.5f,9.5f,9.5f,10,2,1,0);
   Require(Math.Abs(vn+10.7f)<.001f&&Math.Abs(vx-7.1f)<.001f&&CitiesStreetRacing.LineRules.Home(0,-3,3)==0&&CitiesStreetRacing.LineRules.Home(1,-3,3)==.8f&&CitiesStreetRacing.LineRules.Home(1,-3,.5f)==.5f,"open road: verge on rural roads, racers stay on the route line and move over only for room");
   Require(flat.magnitude<.0001f&&nose.z>0&&side.x<0&&Math.Abs(dip.y+.5f)<.001f,"ground contact: nose dips down a drop, body rolls on a side slope, sinks into a dip");}
  Require(CitiesStreetRacing.RacerRules.Accelerating(5,5,10)&&CitiesStreetRacing.RacerRules.Accelerating(5,4,10)&&!CitiesStreetRacing.RacerRules.Accelerating(5,6,10)&&!CitiesStreetRacing.RacerRules.Accelerating(10,9,10),"no boost while the game brakes the car");
  {
   Require(Math.Abs(CitiesStreetRacing.EngineRules.Radius(new UnityEngine.Vector3(10,0,0),new UnityEngine.Vector3(0,0,10),new UnityEngine.Vector3(-10,0,0))-10f)<.01f&&CitiesStreetRacing.EngineRules.Radius(new UnityEngine.Vector3(0,0,0),new UnityEngine.Vector3(0,0,5),new UnityEngine.Vector3(0,0,10))>1e4f,"engine: bend radius");
   Require(CitiesStreetRacing.EngineRules.CornerSpeed(40,.5f)>CitiesStreetRacing.EngineRules.CornerSpeed(10,.5f)&&CitiesStreetRacing.EngineRules.CornerSpeed(10,.6f)>CitiesStreetRacing.EngineRules.CornerSpeed(10,.3f)&&CitiesStreetRacing.EngineRules.BrakeSpeed(3,0,2)==3&&CitiesStreetRacing.EngineRules.BrakeSpeed(3,50,2)>CitiesStreetRacing.EngineRules.BrakeSpeed(3,10,2),"engine: faster through wider bends with more grip, brakes later from further away");
   var c=new System.Collections.Generic.List<UnityEngine.Vector3>();var r=new System.Collections.Generic.List<UnityEngine.Vector3>();var lo=new System.Collections.Generic.List<float>();var hi=new System.Collections.Generic.List<float>();var o=new System.Collections.Generic.List<float>();
   for(int i=0;i<=20;i++){float ang=i/20f*UnityEngine.Mathf.PI;c.Add(new UnityEngine.Vector3(UnityEngine.Mathf.Cos(ang)*30,0,UnityEngine.Mathf.Sin(ang)*30));r.Add(new UnityEngine.Vector3(UnityEngine.Mathf.Cos(ang),0,UnityEngine.Mathf.Sin(ang)));lo.Add(-4);hi.Add(4);o.Add(0);}
   CitiesStreetRacing.EngineRules.Smooth(c,r,lo,hi,o,1,19,50);Require(o[10]<-3.5f&&o[0]==0,"engine: racing line takes the inside of a bend, ends stay");
   {var cc=new System.Collections.Generic.List<UnityEngine.Vector3>();var rr=new System.Collections.Generic.List<UnityEngine.Vector3>();var l2=new System.Collections.Generic.List<float>();var h2=new System.Collections.Generic.List<float>();var o1=new System.Collections.Generic.List<float>();var o2=new System.Collections.Generic.List<float>();
    // a 90-degree junction turn: 60 m straight, a quarter circle of 8 m, 60 m straight, road 4 m each side of centre
    for(int i=0;i<15;i++){cc.Add(new UnityEngine.Vector3(0,0,-60+i*4));rr.Add(new UnityEngine.Vector3(1,0,0));}
    for(int i=0;i<=6;i++){float qa=i/6f*UnityEngine.Mathf.PI*.5f;cc.Add(new UnityEngine.Vector3(8-8*UnityEngine.Mathf.Cos(qa),0,8*UnityEngine.Mathf.Sin(qa)));rr.Add(new UnityEngine.Vector3(UnityEngine.Mathf.Cos(qa),0,-UnityEngine.Mathf.Sin(qa)));}
    for(int i=1;i<=15;i++){cc.Add(new UnityEngine.Vector3(8+i*4,0,8));rr.Add(new UnityEngine.Vector3(0,0,-1));}
    for(int i=0;i<cc.Count;i++){l2.Add(-4);h2.Add(4);o1.Add(0);o2.Add(0);}
    CitiesStreetRacing.EngineRules.Smooth(cc,rr,l2,h2,o1,1,cc.Count-2,60);for(int i=0;i<cc.Count;i++)o2[i]=o1[i];CitiesStreetRacing.EngineRules.MinCurvature(cc,rr,l2,h2,o2,1,cc.Count-2,600,.4f,1.7f);
    float t1=1e9f,t2=1e9f;bool inside=true;for(int i=2;i<cc.Count-2;i++){t1=Math.Min(t1,CitiesStreetRacing.EngineRules.Radius(cc[i-2]+rr[i-2]*o1[i-2],cc[i]+rr[i]*o1[i],cc[i+2]+rr[i+2]*o1[i+2]));t2=Math.Min(t2,CitiesStreetRacing.EngineRules.Radius(cc[i-2]+rr[i-2]*o2[i-2],cc[i]+rr[i]*o2[i],cc[i+2]+rr[i+2]*o2[i+2]));if(Math.Abs(o2[i])>3.6f+1e-4f)inside=false;}
    Require(t2>t1*1.5f&&t2>10f&&inside,"engine: racing line opens the corner up (taut "+t1.ToString("F1")+" m, min-curvature "+t2.ToString("F1")+" m), off the kerbs");}
   Require(CitiesStreetRacing.EngineRules.Curvature(new UnityEngine.Vector3(0,0,0),new UnityEngine.Vector3(0,0,5),new UnityEngine.Vector3(5,0,10))>0&&CitiesStreetRacing.EngineRules.Curvature(new UnityEngine.Vector3(0,0,0),new UnityEngine.Vector3(0,0,5),new UnityEngine.Vector3(-5,0,10))<0&&CitiesStreetRacing.EngineRules.Curvature(new UnityEngine.Vector3(0,0,0),new UnityEngine.Vector3(0,0,5),new UnityEngine.Vector3(0,0,10))==0,"engine: bends right are +, left -, straight 0");
   Require(CitiesStreetRacing.EngineRules.InGap(0,0,20,0,2,40)&&!CitiesStreetRacing.EngineRules.InGap(3,3,20,0,2,40)&&CitiesStreetRacing.EngineRules.InGap(5,-5,20,0,2,40)&&!CitiesStreetRacing.EngineRules.InGap(0,0,60,0,2,40),"engine: gaps, crossing cars sweep across, reach");
   UnityEngine.Vector3 nrm;float dep;Require(CitiesStreetRacing.EngineRules.Overlap(new UnityEngine.Vector3(0,0,0),new UnityEngine.Vector3(0,0,1),2.2f,1f,new UnityEngine.Vector3(0,0,3),new UnityEngine.Vector3(0,0,1),2.2f,1f,out nrm,out dep)&&nrm.z<0&&Math.Abs(dep-1.4f)<.01f
    &&!CitiesStreetRacing.EngineRules.Overlap(new UnityEngine.Vector3(0,0,0),new UnityEngine.Vector3(0,0,1),2.2f,1f,new UnityEngine.Vector3(0,0,5),new UnityEngine.Vector3(0,0,1),2.2f,1f,out nrm,out dep)
    &&CitiesStreetRacing.EngineRules.Overlap(new UnityEngine.Vector3(0,0,0),new UnityEngine.Vector3(0,0,1),2.2f,1f,new UnityEngine.Vector3(2.5f,0,0),new UnityEngine.Vector3(1,0,0),2.2f,1f,out nrm,out dep)&&nrm.x<0,"collision: boxes touching, apart, side on");
   EngineV4Tests();GridTests();AiV5Tests();}
  Require(CitiesStreetRacing.RacerRules.Braking(1,new CitiesStreetRacing.RacerStats{Aggression=1,Brakes=1})>CitiesStreetRacing.RacerRules.Braking(1,new CitiesStreetRacing.RacerStats{Aggression=1,Brakes=0}),"better brakes brake later and harder");
 }

 // Racing engine v4 (2026-10-30): the car physics, the shared course and the driver, without the game.
 static void EngineV4Tests(){
  var rnd=new System.Random(7);Func<float> u=()=>(float)rnd.NextDouble();
  Func<int,CitiesStreetRacing.CarSetup> car=cls=>{var k=CitiesStreetRacing.RacerRules.Defaults()[cls];var s=CitiesStreetRacing.RacerRules.Roll(k,cls,u(),u(),u(),u());CitiesStreetRacing.RacerRules.Setup(s,u(),u(),u(),u());return CitiesStreetRacing.CarSetup.Roll(s,new UnityEngine.Vector3(1.85f,1.45f,4.6f),0f,0f,u);};
  float dt=CitiesStreetRacing.CarPhysics.StepSeconds/CitiesStreetRacing.CarPhysics.SubSteps;
  Require(Math.Abs(CitiesStreetRacing.CarPhysics.StepSeconds*50f/3.6f-8f)<.01f,"units: a step is the time a car at 50 km/h needs for the game's 8 m");
  // on a straight: settle on the springs, accelerate (nose up), brake (nose down) at the car's own limit
  var straight=new List<UnityEngine.Vector3>();var halves=new List<float>();for(int i=0;i<400;i++){straight.Add(new UnityEngine.Vector3(0,0,i*4f));halves.Add(6f);}
  var line=CitiesStreetRacing.RaceCourse.FromCentre(straight,halves,false,1);
  {var c=car(1);var st=new CitiesStreetRacing.CarState();st.Hint=2;CitiesStreetRacing.CarPhysics.Place(c,st,line,line.C[2],0f,0f);st.BrakeCmd=1f;
   for(int i=0;i<64;i++)CitiesStreetRacing.CarPhysics.Step(c,st,line,dt);float sum=st.Fz[0]+st.Fz[1]+st.Fz[2]+st.Fz[3];
   Require(Math.Abs(sum-c.Mass*9.81f)<.03f*c.Mass*9.81f&&Math.Abs(st.Pitch)<.005f&&Math.Abs(st.Roll)<.005f,"suspension: the car settles on its springs, level, carrying its weight");
   st.BrakeCmd=0f;st.ThrottleCmd=1f;float squat=0f;for(int i=0;i<(int)(3f/dt);i++){CitiesStreetRacing.CarPhysics.Step(c,st,line,dt);squat=Math.Min(squat,st.Pitch);}
   float v0=st.U,z0=st.Pos.z,dive=0f;st.ThrottleCmd=0f;st.BrakeCmd=1f;while(st.U>.3f){CitiesStreetRacing.CarPhysics.Step(c,st,line,dt);dive=Math.Max(dive,st.Pitch);}
   float decel=v0*v0/(2f*Math.Max(.1f,st.Pos.z-z0)),est=CitiesStreetRacing.CarPhysics.BrakeLimit(c);
   Require(squat<-.002f&&dive>.004f,"suspension: the nose lifts accelerating and dives braking");
   Require(v0>8f&&Math.Abs(decel-est)<.15f*est&&decel>6f,"brakes: stops at the limit the driver plans with ("+(decel/9.81f).ToString("F2")+" g, planned "+(est/9.81f).ToString("F2")+" g)");}
  // a corner: the body rolls to the outside, the tyres carry about what the driver plans with
  {var ring=new List<UnityEngine.Vector3>();var rh=new List<float>();for(int i=0;i<64;i++){float a=i/64f*2f*(float)Math.PI;ring.Add(new UnityEngine.Vector3(40f-40f*(float)Math.Cos(a),0,40f*(float)Math.Sin(a)));rh.Add(6f);}
   var k=CitiesStreetRacing.RaceCourse.FromCentre(ring,rh,true,3);var c=car(0);var st=new CitiesStreetRacing.CarState();var d=new CitiesStreetRacing.DriverState();st.Hint=1;var dir=k.D[1];
   CitiesStreetRacing.CarPhysics.Place(c,st,k,k.Line(1),(float)Math.Atan2(dir.x,dir.z),0f);CitiesStreetRacing.RaceDriver.Prepare(d,c,k,null,.95f);var none=new List<CitiesStreetRacing.Obstacle>();float roll=0f,ay=0f;int n=0;
   for(int step=0;step<60;step++){CitiesStreetRacing.RaceDriver.Plan(d,c,st,k,none);for(int i=0;i<CitiesStreetRacing.CarPhysics.SubSteps;i++){CitiesStreetRacing.RaceDriver.Control(d,c,st,k,dt);CitiesStreetRacing.CarPhysics.Step(c,st,k,dt);CitiesStreetRacing.RaceDriver.Walls(c,st,k);if(step>20){roll+=st.Roll;ay+=st.Ay;n++;}}}
   roll/=Math.Max(1,n);ay/=Math.Max(1,n);float lim=CitiesStreetRacing.CarPhysics.LateralLimit(c,st.U);
   Require(ay>3f&&roll<-.003f&&ay<lim,"suspension: in a right-hand bend the body rolls to the outside ("+(roll*57.3f).ToString("F1")+" deg at "+(ay/9.81f).ToString("F2")+" g, limit "+(lim/9.81f).ToString("F2")+" g)");}
  // a city block, two laps: every class gets round its junction turns without hitting the kerbs
  {var k=BlockCourse(2);Require(k.Ready&&k.Count==k.LapPoints*3&&Math.Abs(k.FinishAt-2f*k.LapLength)<.01f&&k.S[k.LapPoints]>k.S[k.LapPoints-1],"course: a circuit's laps unroll (one extra past the finish)");
   var cps=new List<UnityEngine.Vector3>{new UnityEngine.Vector3(100,0,160),new UnityEngine.Vector3(0,0,0),new UnityEngine.Vector3(100,0,160)};k.SetCheckpoints(cps,48f);
   Require(k.Checkpoints.Length==3&&k.Checkpoints[0]<k.Checkpoints[1]&&k.Checkpoints[1]<k.Checkpoints[2]&&k.Checkpoints[2]>k.LapLength,"course: checkpoints in race order along the course, lap after lap");
   bool all=true;string why="";for(int cls=0;cls<4;cls++){var c=car(cls);float time,worst;bool ok=DriveLap(c,k,out time,out worst);if(!ok||worst>2f){all=false;why+=" class "+cls+(ok?" hit a kerb at "+worst.ToString("F1")+" m/s":" did not finish");}}
   Require(all,"driver: street, tuner, muscle and exotic cars lap a city block cleanly"+why);}
 }
 // Grids: every formation, 2-10 racers, narrow / normal / wide roads.
 static void GridTests(){bool ok=true;string why="";foreach(CitiesStreetRacing.GridFormation f in Enum.GetValues(typeof(CitiesStreetRacing.GridFormation)))foreach(float half in new[]{3f,5f,8f})for(int n=2;n<=10;n++){
   float[] a=new float[n],b=new float[n];for(int k=0;k<n;k++)CitiesStreetRacing.MeetRules.Slot(f,k,n,half,out a[k],out b[k]);
   for(int k=0;k<n;k++){if(Math.Abs(a[k])>half-1.1f+1e-3f){ok=false;why=f+" off the road";}if(b[k]<b[0]-1e-3f){ok=false;why=f+" pole not in front";}
    for(int j=0;j<k;j++)if(Math.Abs(a[k]-a[j])<2.2f&&Math.Abs(b[k]-b[j])<4.8f){ok=false;why=f+" cars "+j+" and "+k+" overlap ("+n+" racers, road "+(2*half)+" m)";}}}
  Require(ok,"grid: every formation keeps 2-10 racers on the road and apart, the pole sitter in front"+(ok?"":": "+why));
  var pts=new List<UnityEngine.Vector3>();var hs=new List<float>();for(int i=0;i<40;i++){pts.Add(new UnityEngine.Vector3(0,0,i*4f));hs.Add(5f);}var sprint=CitiesStreetRacing.RaceCourse.FromCentre(pts,hs,false,1);
  Require(sprint.S[sprint.Count-1]-sprint.FinishAt>55f&&Math.Abs(sprint.FinishAt-156f)<.5f,"course: a sprint has 60 m of run-off past its finish line");}
 // AI v5: damage, nitro, the look-ahead's geometry, going round a stopped car, recovering from a spin
 static void AiV5Tests(){
  var rnd=new System.Random(11);Func<float> u=()=>(float)rnd.NextDouble();
  Func<int,CitiesStreetRacing.CarSetup> car=cls=>{var k=CitiesStreetRacing.RacerRules.Defaults()[cls];var s=CitiesStreetRacing.RacerRules.Roll(k,cls,u(),u(),u(),u());CitiesStreetRacing.RacerRules.Setup(s,u(),u(),u(),u());return CitiesStreetRacing.CarSetup.Roll(s,new UnityEngine.Vector3(1.85f,1.45f,4.6f),0f,0f,u);};
  float dt=CitiesStreetRacing.CarPhysics.StepSeconds/CitiesStreetRacing.CarPhysics.SubSteps;
  // damage: racing contact is free, a real smash costs, one knock isn't the end of a car
  {float rub=CitiesStreetRacing.RaceDriver.ImpactDamage(3.5f,1300f,1300f),knock=CitiesStreetRacing.RaceDriver.ImpactDamage(9f,1300f,1300f),truck=CitiesStreetRacing.RaceDriver.ImpactDamage(9f,1300f,12000f),smash=CitiesStreetRacing.RaceDriver.ImpactDamage(18f,1300f,1300f);
   float scrape=CitiesStreetRacing.RaceDriver.WallDamage(3f),barrier=CitiesStreetRacing.RaceDriver.WallDamage(12f),kerbDrop=CitiesStreetRacing.RaceDriver.LandingDamage(3f),jump=CitiesStreetRacing.RaceDriver.LandingDamage(8f);
   Require(rub==0f&&knock>8f&&knock<25f&&truck>knock&&smash>=100f&&scrape==0f&&barrier>20f&&barrier<60f&&kerbDrop==0f&&jump>10f&&jump<30f,
    "damage: rubbing and kerb scrapes are free, a 9 m/s knock costs "+knock.ToString("0")+" HP (a truck "+truck.ToString("0")+"), an 18 m/s smash wrecks ("+smash.ToString("0")+"), a 12 m/s barrier hit "+barrier.ToString("0")+", small drops free, a jump landing "+jump.ToString("0"));}
  // contact like a racing game: a racer nudged in the rear quarter turns; side by side they push apart without bouncing away
  {var ca=car(1);var cb=car(1);var sa=new CitiesStreetRacing.CarState{Pos=new UnityEngine.Vector3(0,0,0),U=20f};var sb=new CitiesStreetRacing.CarState{Pos=new UnityEngine.Vector3(.6f,0,-ca.HalfLength-cb.HalfLength+.3f),U=24f};
   UnityEngine.Vector3 n;float depth;bool on=CitiesStreetRacing.EngineRules.Overlap(sa.Pos,sa.Fw,ca.HalfLength,ca.HalfWidth,sb.Pos,sb.Fw,cb.HalfLength,cb.HalfWidth,out n,out depth);
   UnityEngine.Vector3 cp=CitiesStreetRacing.CarContact.Point(sa.Pos,sa.Fw,ca.HalfLength,ca.HalfWidth,sb.Pos,sb.Fw,cb.HalfLength,cb.HalfWidth);float slide,closing=on?CitiesStreetRacing.CarContact.Resolve(ca,sa,cb,sb,n,depth,cp,out slide):0f;
   var sc=new CitiesStreetRacing.CarState{Pos=new UnityEngine.Vector3(0,0,0),U=20f,V=0f};var sd=new CitiesStreetRacing.CarState{Pos=new UnityEngine.Vector3(ca.HalfWidth+cb.HalfWidth-.1f,0,0),U=20f,V=-1.5f};
   bool on2=CitiesStreetRacing.EngineRules.Overlap(sc.Pos,sc.Fw,ca.HalfLength,ca.HalfWidth,sd.Pos,sd.Fw,cb.HalfLength,cb.HalfWidth,out n,out depth);float closing2=0f;
   if(on2){UnityEngine.Vector3 cp2=CitiesStreetRacing.CarContact.Point(sc.Pos,sc.Fw,ca.HalfLength,ca.HalfWidth,sd.Pos,sd.Fw,cb.HalfLength,cb.HalfWidth);closing2=CitiesStreetRacing.CarContact.Resolve(ca,sc,cb,sd,n,depth,cp2,out slide);}
   Require(on&&closing>3f&&Math.Abs(sa.R)>.05f&&sa.U>20f&&on2&&closing2>1f&&sd.V-sc.V>0f&&sd.V-sc.V<.6f,"contact: a rear-quarter nudge turns the car ahead and pushes it on; door to door they stop closing without bouncing apart");}
  // nitro and a hurt engine
  {var bd=new CitiesStreetRacing.DriverState();var bs=new CitiesStreetRacing.CarState();bd.Health=1f;bd.NitroOn=true;CitiesStreetRacing.RaceDriver.Boost(bd,bs);float power=bs.PowerFactor,top=bs.TopFactor;
   bd.NitroOn=false;bd.Health=.2f;CitiesStreetRacing.RaceDriver.Boost(bd,bs);
   Require(Math.Abs(power-1.6f)<1e-3f&&Math.Abs(top-1.25f)<1e-3f&&bs.PowerFactor<.85f&&bs.TopFactor<1f,"nitro: 60% more power and 25% more top speed; a badly damaged engine loses power and speed ("+bs.PowerFactor.ToString("F2")+", "+bs.TopFactor.ToString("F2")+")");}
  // the look-ahead's geometry: an angled car takes more width; in a right-hand bend the inside (right) lane spans more course
  {float straight=CitiesStreetRacing.RaceDriver.Width(.9f,2.2f,10f,0f),angled=CitiesStreetRacing.RaceDriver.Width(.9f,2.2f,10f,3f);var bk=BlockCourse(1);float most=0f;int at=0;
   for(int j=1;j<bk.LapPoints;j++){float b=CitiesStreetRacing.RaceDriver.Bend(bk,j);if(Math.Abs(b)>Math.Abs(most)){most=b;at=j;}}
   Require(Math.Abs(straight-.9f)<1e-3f&&angled>1.3f&&most>.05f&&most<.3f&&CitiesStreetRacing.RaceDriver.Stretch(most,2.6f)>1.15f&&CitiesStreetRacing.RaceDriver.Stretch(most,-2.6f)<1f,
    "look-ahead: a car moving across the road is wider to it ("+angled.ToString("F2")+" m), a junction turn bends right ("+(1f/Math.Max(1e-3f,most)).ToString("F1")+" m radius) and its inside lane is the longer stretch of course");}
  // traffic: a car stopped on the racing line down the straight; the racer goes round it, never into it
  {var bk=BlockCourse(1);var bc=car(1);var bst=new CitiesStreetRacing.CarState();var bd=new CitiesStreetRacing.DriverState();bst.Hint=1;var bdir=bk.D[1];
   CitiesStreetRacing.CarPhysics.Place(bc,bst,bk,bk.C[1],(float)Math.Atan2(bdir.x,bdir.z),0f);CitiesStreetRacing.RaceDriver.Prepare(bd,bc,bk,null,.95f);
   float ws=bk.S[1]+70f;int wj=bk.At(1,ws);UnityEngine.Vector3 wp=bk.C[wj]+bk.R[wj]*bk.O[wj],wf=bk.D[wj];
   var obs=new List<CitiesStreetRacing.Obstacle>{new CitiesStreetRacing.Obstacle{S=ws,Lat=bk.O[wj],Along=0f,LatVel=0f,Half=.95f,HalfLen=2.3f}};
   bool touched=false,past=false;for(int step=0;step<60&&!touched&&!past;step++){CitiesStreetRacing.RaceDriver.Plan(bd,bc,bst,bk,obs);
    for(int i=0;i<CitiesStreetRacing.CarPhysics.SubSteps;i++){CitiesStreetRacing.RaceDriver.Control(bd,bc,bst,bk,dt);CitiesStreetRacing.CarPhysics.Step(bc,bst,bk,dt);CitiesStreetRacing.RaceDriver.Walls(bc,bst,bk);
     UnityEngine.Vector3 n;float depth;if(CitiesStreetRacing.EngineRules.Overlap(bst.Pos,bst.Fw,bc.HalfLength,bc.HalfWidth,wp,wf,2.3f,.95f,out n,out depth)){touched=true;break;}}
    if(bd.S>ws+10f)past=true;}
   Require(!touched&&past,"driver: goes round a car stopped on its line down the straight"+(touched?" (hit it)":past?"":" (didn't get past)"));}
  // spun round across the road: backs out and gets going again
  {var bk=BlockCourse(1);var bc=car(0);var bst=new CitiesStreetRacing.CarState();var bd=new CitiesStreetRacing.DriverState();int j0=bk.At(1,bk.S[1]+40f);bst.Hint=j0;var bdir=bk.R[j0];
   CitiesStreetRacing.CarPhysics.Place(bc,bst,bk,bk.C[j0]+bk.R[j0]*3.4f,(float)Math.Atan2(bdir.x,bdir.z),0f);CitiesStreetRacing.RaceDriver.Prepare(bd,bc,bk,null,.95f);bd.Launch=0f;
   var none=new List<CitiesStreetRacing.Obstacle>();float s0=bk.S[j0];bool away=false;
   for(int step=0;step<40&&!away;step++){CitiesStreetRacing.RaceDriver.Plan(bd,bc,bst,bk,none);for(int i=0;i<CitiesStreetRacing.CarPhysics.SubSteps;i++){CitiesStreetRacing.RaceDriver.Control(bd,bc,bst,bk,dt);CitiesStreetRacing.CarPhysics.Step(bc,bst,bk,dt);CitiesStreetRacing.RaceDriver.Walls(bc,bst,bk);}
    if(bd.S>s0+30f)away=true;}
   Require(away,"driver: a car left facing the kerb across the road turns round and drives on");}}
 // Round a 100 x 160 m block, right-hand junction turns (corridors 9 m either side of each node), road 5 m each side.
 static CitiesStreetRacing.RaceCourse BlockCourse(int laps){var pts=new List<UnityEngine.Vector3>();var half=new List<float>();
  UnityEngine.Vector3[] nodes={new UnityEngine.Vector3(0,0,160),new UnityEngine.Vector3(100,0,160),new UnityEngine.Vector3(100,0,0),new UnityEngine.Vector3(0,0,0)};UnityEngine.Vector3 at=new UnityEngine.Vector3(0,0,9);
  for(int c=0;c<4;c++){UnityEngine.Vector3 node=nodes[c],next=nodes[(c+1)%4],dirIn=(node-at).normalized,dirOut=(next-node).normalized,a=node-dirIn*9f,b=node+dirOut*9f;
   int n=Math.Max(1,(int)((a-at).magnitude/4f));for(int i=0;i<n;i++)pts.Add(at+(a-at)*(i/(float)n));for(int i=0;i<5;i++){float t=i/5f,v=1f-t;pts.Add(a*(v*v)+node*(2f*v*t)+b*(t*t));}at=b;}
  foreach(var p in pts)half.Add(5f);return CitiesStreetRacing.RaceCourse.FromCentre(pts,half,true,laps);}
 static bool DriveLap(CitiesStreetRacing.CarSetup c,CitiesStreetRacing.RaceCourse k,out float time,out float worst){var st=new CitiesStreetRacing.CarState();var d=new CitiesStreetRacing.DriverState();st.Hint=1;var dir=k.D[1];
  CitiesStreetRacing.CarPhysics.Place(c,st,k,k.C[1],(float)Math.Atan2(dir.x,dir.z),0f);CitiesStreetRacing.RaceDriver.Prepare(d,c,k,null,.95f);
  var none=new List<CitiesStreetRacing.Obstacle>();float dt=CitiesStreetRacing.CarPhysics.StepSeconds/CitiesStreetRacing.CarPhysics.SubSteps;time=0f;worst=0f;
  for(int step=0;step<400;step++){CitiesStreetRacing.RaceDriver.Plan(d,c,st,k,none);
   for(int i=0;i<CitiesStreetRacing.CarPhysics.SubSteps;i++){CitiesStreetRacing.RaceDriver.Control(d,c,st,k,dt);CitiesStreetRacing.CarPhysics.Step(c,st,k,dt);worst=Math.Max(worst,CitiesStreetRacing.RaceDriver.Walls(c,st,k));if(float.IsNaN(st.U)||float.IsNaN(st.Pos.x))return false;}
   time+=CitiesStreetRacing.CarPhysics.StepSeconds;if(d.S>=k.FinishAt)return true;}
  return false;}
 static int failures;
 public static bool NoLog() { return false; }
 static void Fail(string m) { failures++; Console.WriteLine("FAIL " + m); }
 static Type Strip(Type t) { return t.IsByRef ? t.GetElementType() : t; }
 // v8 (2026-10-31; user: racers "stay on that exact height and don't move down where the actual land is"): the ground
 // under every wheel is looked up as the car moves - off the road the land itself; a stretch with no road under it gives
 // way to the land; a bridge deck holds to its barrier; a car rolling off the road follows the land down.
 static void GroundTests(){
  var rnd=new System.Random(5);Func<float> u=()=>(float)rnd.NextDouble();
  Func<int,CitiesStreetRacing.CarSetup> car=cls=>{var kc=CitiesStreetRacing.RacerRules.Defaults()[cls];var rs=CitiesStreetRacing.RacerRules.Roll(kc,cls,u(),u(),u(),u());CitiesStreetRacing.RacerRules.Setup(rs,u(),u(),u(),u());return CitiesStreetRacing.CarSetup.Roll(rs,new UnityEngine.Vector3(1.85f,1.45f,4.6f),0f,0f,u);};
  var line=new List<UnityEngine.Vector3>();var halves=new List<float>();for(int i=0;i<200;i++){line.Add(new UnityEngine.Vector3(0,0,i*4f));halves.Add(6f);}
  Func<float,float,float> bank=(x,z)=>Math.Abs(x)<7f?0f:-(Math.Abs(x)-7f)*.5f; // the road on the level, the land falling away beside it
  var k=CitiesStreetRacing.RaceCourse.FromCentre(line,halves,false,1);for(int i=0;i<k.Count;i++)k.Seg[i]=1;k.Terrain=bank;
  float h,g;k.Surface(new UnityEngine.Vector3(0,0,200),50,out h,out g);float onRoad=h;k.Surface(new UnityEngine.Vector3(17,0,200),50,out h,out g);float field=h;
  Require(Math.Abs(onRoad)<.01f&&Math.Abs(field+5f)<.05f,"ground: off the road a wheel stands on the land itself ("+field.ToString("0.0")+" m; the land -5, the road 0; it used to be held at -0.6)");
  {var c=car(1);var st=new CitiesStreetRacing.CarState();st.Hint=50;CitiesStreetRacing.CarPhysics.Place(c,st,k,new UnityEngine.Vector3(2,0,200),(float)Math.PI*.5f,8f);float dt=CitiesStreetRacing.CarPhysics.StepSeconds/CitiesStreetRacing.CarPhysics.SubSteps;
   // (what the game draws: on the ground, the wheels' average ground height; in the air, the body; over the last second
   // of a 3 s run down the bank - it bounces as it lands on a 27 degree slope)
   int steps=(int)(3f/dt),last=(int)(1f/dt),air=0;float gap=0f;
   for(int i=0;i<steps;i++){CitiesStreetRacing.CarPhysics.Step(c,st,k,dt);if(i<steps-last)continue;float drawn=st.Air?st.Y:(st.Road[0]+st.Road[1]+st.Road[2]+st.Road[3])*.25f;gap+=Math.Abs(drawn-bank(st.Pos.x,st.Pos.z));if(st.Air)air++;}
   gap/=last;float land=bank(st.Pos.x,st.Pos.z);
   Require(st.Pos.x>12f&&land<-2f&&air<last/2&&gap<.5f,"ground: a car running off the road follows the land down the bank ("+st.Pos.x.ToString("0")+" m out, the land "+land.ToString("0.0")+" m: drawn "+gap.ToString("0.00")+" m off it on average over the last second, in the air "+(100*air/last)+"% of it)");}
  var hang=new List<UnityEngine.Vector3>();for(int i=0;i<200;i++)hang.Add(new UnityEngine.Vector3(0,6f,i*4f));
  var k2=CitiesStreetRacing.RaceCourse.FromCentre(hang,halves,false,1);k2.Terrain=(x,z)=>0f;
  k2.Surface(new UnityEngine.Vector3(0,6,200),50,out h,out g);float corridor=h;
  for(int i=0;i<k2.Count;i++)k2.Deck[i]=true;k2.Surface(new UnityEngine.Vector3(0,6,200),50,out h,out g);float deck=h;k2.Surface(new UnityEngine.Vector3(6.3f,6,200),50,out h,out g);float edge=h;k2.Surface(new UnityEngine.Vector3(9f,6,200),50,out h,out g);float over=h;
  for(int i=0;i<k2.Count;i++){k2.Deck[i]=false;k2.Seg[i]=1;}k2.Surface(new UnityEngine.Vector3(0,6,200),50,out h,out g);float lane=h;
  Require(Math.Abs(corridor)<.01f&&Math.Abs(deck-6f)<.01f&&Math.Abs(edge-6f)<.01f&&Math.Abs(over)<.01f&&Math.Abs(lane-6f)<.01f,"ground: a stretch hanging over a dip with no road under it gives way to the land; a bridge deck holds to its barrier, then the drop; a real lane is the road");
 }
 // v9 (2026-10-31): checkpoints at their own level (bridges), finishers clear the line, spun cars turn round, hills,
 // differentials, handling freedom.
 // v16 dents and crumpling: the rules, and the mesh work on a coarse box car (12 triangles and a wheel).
 static void V16Tests(){
  Require(CitiesStreetRacing.CrumpleRules.Depth(1.5f,1f)==0f&&CitiesStreetRacing.CrumpleRules.Depth(6f,1f)<CitiesStreetRacing.CrumpleRules.Depth(12f,1f)&&CitiesStreetRacing.CrumpleRules.Depth(99f,2f)==CitiesStreetRacing.CrumpleRules.Deepest,"v16 dent depth: none for a touch, deeper with speed, capped");
  Require(CitiesStreetRacing.CrumpleRules.Zone(new UnityEngine.Vector3(.2f,0,-1))==0&&CitiesStreetRacing.CrumpleRules.Zone(new UnityEngine.Vector3(0,0,1))==1&&CitiesStreetRacing.CrumpleRules.Zone(new UnityEngine.Vector3(1,0,.1f))==2&&CitiesStreetRacing.CrumpleRules.Zone(new UnityEngine.Vector3(-1,0,0))==3&&CitiesStreetRacing.CrumpleRules.Zone(new UnityEngine.Vector3(.1f,-1,0))==4,"v16 which side was hit");
  Require(CitiesStreetRacing.CrumpleRules.Share(1000,2500)>CitiesStreetRacing.CrumpleRules.Share(2500,1000)&&CitiesStreetRacing.CrumpleRules.Harder(0)==1f&&CitiesStreetRacing.CrumpleRules.Harder(.4f)==1.6f,"v16 the lighter car folds more; a folded end hurts more");
  {float has=0f;for(int i=0;i<40;i++)has+=CitiesStreetRacing.CrumpleRules.More(has,.45f,0);Require(has>.5f&&has<=CitiesStreetRacing.CrumpleRules.MaxEnd+1e-4f,"v16 an end folds up to its limit and no further ("+has+")");}
  // the box: 1.9 x 1.3 x 4.4 m, a corner per side (hard edges), and a wheel's triangle in the wheels' colour
  var v=new List<UnityEngine.Vector3>();var n=new List<UnityEngine.Vector3>();var c=new List<UnityEngine.Color32>();var t=new List<int>();var body=new UnityEngine.Color32(0,0,255,255);
  Action<UnityEngine.Vector3,UnityEngine.Vector3,UnityEngine.Vector3> side=(o,a,b)=>{int k=v.Count;UnityEngine.Vector3 nn=UnityEngine.Vector3.Cross(b,a).normalized;foreach(UnityEngine.Vector3 q in new[]{o,o+a,o+a+b,o+b}){v.Add(q);n.Add(nn);c.Add(body);}t.AddRange(new[]{k,k+1,k+2,k,k+2,k+3});};
  UnityEngine.Vector3 X=new UnityEngine.Vector3(1.9f,0,0),Y=new UnityEngine.Vector3(0,1.1f,0),Z=new UnityEngine.Vector3(0,0,4.4f),O=new UnityEngine.Vector3(-.95f,.2f,-2.2f);
  side(O,X,Y);side(O+Z,Y,X);side(O,Y,Z);side(O+X,Z,Y);side(O+Y,X,Z);side(O,Z,X);
  int wheel=v.Count;foreach(var q in new[]{new UnityEngine.Vector3(-.95f,0,1.4f),new UnityEngine.Vector3(-.95f,.6f,1.4f),new UnityEngine.Vector3(-.95f,.3f,2.1f)}){v.Add(q);n.Add(UnityEngine.Vector3.left);c.Add(new UnityEngine.Color32(255,0,255,255));}t.AddRange(new[]{wheel,wheel+1,wheel+2});
  var s=CitiesStreetRacing.BodyShape.Make(v.ToArray(),n.ToArray(),null,null,c.ToArray(),new[]{t.ToArray()},null,.2f,11000);
  // watertight: every edge of the body (by place) belongs to exactly two triangles
  Func<UnityEngine.Vector3[],int> gaps=p=>{var edges=new Dictionary<string,int>();Func<UnityEngine.Vector3,string> key=q=>Math.Round(q.x*2000)+","+Math.Round(q.y*2000)+","+Math.Round(q.z*2000);
   for(int i=0;i<s.Tri[0].Length;i+=3){if(s.Wheel[s.Tri[0][i]])continue;for(int e=0;e<3;e++){string a=key(p[s.Tri[0][i+e]]),b=key(p[s.Tri[0][i+(e+1)%3]]);string k=string.CompareOrdinal(a,b)<0?a+"|"+b:b+"|"+a;int had;edges.TryGetValue(k,out had);edges[k]=had+1;}}int bad=0;foreach(int m in edges.Values)if(m!=2)bad++;return bad;};
  Require(s.V.Length>1000&&s.V.Length<=11000&&gaps(s.V)==0,"v16 a coarse panel is divided finer without gaps ("+s.V.Length+" points)");
  var small=CitiesStreetRacing.BodyShape.Make(v.ToArray(),n.ToArray(),null,null,c.ToArray(),new[]{t.ToArray()},null,.05f,2000);Require(small.V.Length<=2000,"v16 the point limit holds ("+small.V.Length+")");
  Func<CitiesStreetRacing.Dent[],UnityEngine.Vector3[]> hit=ds=>{var moved=new UnityEngine.Vector3[s.V.Length];var normals=(UnityEngine.Vector3[])s.N.Clone();foreach(var d in ds)s.Press(d,moved,normals);var at=new UnityEngine.Vector3[moved.Length];bool ok=true;for(int i=0;i<at.Length;i++){at[i]=s.V[i]+moved[i];ok&=Math.Abs(normals[i].magnitude-1f)<.01f&&!float.IsNaN(at[i].x+at[i].y+at[i].z);}Require(ok,"v16 dents: sound points and normals");return at;};
  var nose=new CitiesStreetRacing.Dent{P=new UnityEngine.Vector3(.3f,.5f,2.2f),N=UnityEngine.Vector3.back,D=.35f,Seed=1f};var door=new CitiesStreetRacing.Dent{P=new UnityEngine.Vector3(-.95f,.6f,-.2f),N=UnityEngine.Vector3.right,D=.15f,Seed=2f};
  {var up=new UnityEngine.Vector3(-.95f,s.Min.y+.78f*(s.Max.y-s.Min.y),-.2f);float own=s.Move(up,door).magnitude,same=s.Move(up,door,s.Min.y,s.Max.y).magnitude,tall=s.Move(up,door,s.Min.y,s.Min.y+2f*(s.Max.y-s.Min.y)).magnitude;
   Require(own>0f&&own==same&&tall>own*1.5f,"v17 a dent goes by the height of the whole car, not of the piece it bends: the same point high on a low piece ("+own.ToString("0.000")+" m) moves as the body beside it on a car twice as tall ("+tall.ToString("0.000")+" m)");}
  var one=hit(new[]{nose,door});float front=0f,into=0f,tail=0f,turn=0f;for(int i=0;i<one.Length;i++){if(s.Wheel[i]){turn=Math.Max(turn,(one[i]-s.V[i]).magnitude);continue;}if((s.V[i]-nose.P).magnitude<.2f)front=Math.Max(front,s.V[i].z-one[i].z);if((s.V[i]-door.P).magnitude<.2f)into=Math.Max(into,one[i].x-s.V[i].x);if(s.V[i].z<-1.9f)tail=Math.Max(tail,(one[i]-s.V[i]).magnitude);}
  Require(front>.25f&&front<.5f&&into>.1f&&into<.22f&&tail<.001f&&turn==0f,"v16 the nose goes back "+front.ToString("0.00")+" m, the door in "+into.ToString("0.00")+" m, tail and wheels whole");
  Require(gaps(one)==0,"v16 no gaps in the dented body");
  var many=new List<CitiesStreetRacing.Dent>();for(int i=0;i<28;i++)many.Add(nose);var all=hit(many.ToArray());float far=0f;for(int i=0;i<all.Length;i++)far=Math.Max(far,Math.Abs(all[i].z-s.V[i].z));Require(far<=CitiesStreetRacing.CrumpleRules.MaxEnd+.001f&&gaps(all)==0,"v16 hit after hit stays within the limit ("+far.ToString("0.00")+" m)");
 }
 // v17 dents (the review's fixes): the fold tally the engine and the drawing share, headlights, a full list of dents,
 // big models, models without wheel marks, the dent's point onto the skin, the fade, parts that ride the dent.
 static void V17DentTests(){
  Func<float,float,float,UnityEngine.Vector3> P=(x,y,z)=>new UnityEngine.Vector3(x,y,z);UnityEngine.Vector3 back=P(0,0,-1),fwd=P(0,0,1),fromLeft=P(1,0,0),fromRight=P(-1,0,0);float deepest=CitiesStreetRacing.CrumpleRules.Deepest;
  {float[] fold=new float[5],last=new float[5];uint[] at=new uint[5];float d6=CitiesStreetRacing.CrumpleRules.Depth(6f,1f),d12=CitiesStreetRacing.CrumpleRules.Depth(12f,1f);
   bool s1=CitiesStreetRacing.CrumpleRules.Tally(fold,last,at,0,d6,1000u);float f1=fold[0];bool s2=CitiesStreetRacing.CrumpleRules.Tally(fold,last,at,0,d6,1008u);float f2=fold[0];bool s3=CitiesStreetRacing.CrumpleRules.Tally(fold,last,at,0,d12,1016u);float f3=fold[0];
   bool s4=CitiesStreetRacing.CrumpleRules.Tally(fold,last,at,0,d6,1040u);float f4=fold[0];bool s5=CitiesStreetRacing.CrumpleRules.Tally(fold,last,at,0,d6,1035u);
   Require(!s1&&Math.Abs(f1-d6)<1e-6f&&s2&&f2==f1&&s3&&Math.Abs(f3-d12)<1e-6f&&!s4&&Math.Abs(f4-f3-d6)<1e-6f&&s5&&fold[0]==f4&&fold[1]==0f,"v17 the fold tally: a crash felt over several steps counts once, for its hardest knock; a later crash adds; a knock told late is still the same crash ("+f1.ToString("0.000")+" "+f3.ToString("0.000")+" "+f4.ToString("0.000")+" m)");
   float[] half=new float[5],twice=new float[5];CitiesStreetRacing.CrumpleRules.Tally(half,new float[5],new uint[5],1,CitiesStreetRacing.CrumpleRules.Depth(9f,1f),50u);CitiesStreetRacing.CrumpleRules.Tally(twice,new float[5],new uint[5],1,CitiesStreetRacing.CrumpleRules.Depth(9f,1f),50u);
   Require(half[1]==twice[1]&&half[1]>0f&&CitiesStreetRacing.CrumpleRules.Depth(9f,.25f)<half[1]&&CitiesStreetRacing.CrumpleRules.Depth(9f,2f)>half[1],"v17 the fold is tallied at 1x: the dent depth slider only changes what is drawn");}
  {int dim=0,lit=0;for(int i=0;i<200;i++){float l=CitiesStreetRacing.CrumpleRules.Lamp(.25f,i*.05f,7);if(l==1f)lit++;else if(l==.15f)dim++;}
   Require(CitiesStreetRacing.CrumpleRules.Lamp(.1f,3f,7)==1f&&CitiesStreetRacing.CrumpleRules.Lamp(.2f,3f,7)==1f&&CitiesStreetRacing.CrumpleRules.Lamp(.4f,3f,7)==0f&&lit>0&&dim>0&&lit+dim==200,"v17 a folded nose's headlights: whole to 20 cm, flickering ("+dim+" of 200 moments dim), out past 34 cm");}
  // a car with all the dents it can have (28): 20 on the nose, 5 on the left side, 3 on the tail, none on the right
  {var list=new List<CitiesStreetRacing.Dent>();float[] zone=new float[5];Action<UnityEngine.Vector3,UnityEngine.Vector3,float> add=(p,n,d)=>{list.Add(new CitiesStreetRacing.Dent{P=p,N=n,D=d});zone[CitiesStreetRacing.CrumpleRules.Zone(n)]+=d;};
   for(int i=0;i<20;i++)add(P(-.9f+.09f*i,.5f,2.2f),back,.012f);for(int i=0;i<5;i++)add(P(-.95f,.5f,-1f+.4f*i),fromLeft,.02f);for(int i=0;i<3;i++)add(P(-.3f+.3f*i,.5f,-2.2f),fwd,.03f+.01f*i);
   Func<int,float> sum=z=>{float t=0f;foreach(var d in list)if(CitiesStreetRacing.CrumpleRules.Zone(d.N)==z)t+=d.D;return t;};Func<bool> sound=()=>{bool ok=list.Count==28;for(int z=0;z<5;z++)ok&=Math.Abs(sum(z)-zone[z])<1e-4f;foreach(var d in list)ok&=d.D<=deepest+1e-5f&&d.D>0f;return ok;};
   float in1=CitiesStreetRacing.CrumpleRules.Merge(list,P(.27f,.5f,2.2f),back,.1f,1f);zone[0]+=in1;bool ok1=in1==.1f&&Math.Abs(list[13].D-.112f)<1e-5f&&sound();
   float in2=CitiesStreetRacing.CrumpleRules.Merge(list,P(.27f,.5f,2.2f),back,.4f,1f);zone[0]+=in2;bool ok2=in2==.4f&&Math.Abs(list[13].D-deepest)<1e-5f&&sound();
   Require(ok1&&ok2,"v17 a full list of dents: a new knock deepens the nearest dent on that side, the next ones when that is as deep as a dent goes; the side's tally and what is drawn stay in step ("+sum(0).ToString("0.000")+" m of "+zone[0].ToString("0.000")+")");
   float nose=sum(0),left=sum(2),tail=sum(1),in3=CitiesStreetRacing.CrumpleRules.Merge(list,P(.95f,.5f,0f),fromRight,.05f,2f);zone[3]+=in3;
   Require(in3==.05f&&sound()&&Math.Abs(sum(3)-.05f)<1e-5f&&Math.Abs(sum(0)-nose)<1e-4f&&Math.Abs(sum(2)-left)<1e-5f&&Math.Abs(sum(1)-tail)<1e-5f,"v17 a full list of dents: a side without one gets a place - the shallowest dent elsewhere goes into its neighbours, no side loses depth");
   var full=new List<CitiesStreetRacing.Dent>{new CitiesStreetRacing.Dent{P=P(0,.5f,2.2f),N=back,D=deepest},new CitiesStreetRacing.Dent{P=P(.5f,.5f,2.2f),N=back,D=deepest}};
   Require(CitiesStreetRacing.CrumpleRules.Merge(full,P(.2f,.5f,2.2f),back,.1f,1f)==0f&&full[0].D==deepest&&full[1].D==deepest,"v17 a full list of dents with no room anywhere takes nothing in (and says so)");}
  // a big model: a patch of 12100 points (fine already) and one 12 x 2.5 m panel of two triangles, like a bus's side
  {Require(CitiesStreetRacing.BodyShape.Room(3000)==11000&&CitiesStreetRacing.BodyShape.Room(8000)==12000&&CitiesStreetRacing.BodyShape.Room(11000)==16500&&CitiesStreetRacing.BodyShape.Room(30000)==45000&&CitiesStreetRacing.BodyShape.Room(64000)==65000,"v17 room to divide a model: 11000 points for a car, at least 4000 more than it has, half as many again for a big one, never more than a mesh holds");
   var v=new List<UnityEngine.Vector3>();var t=new List<int>();const int g=110;for(int y=0;y<g;y++)for(int x=0;x<g;x++)v.Add(P(x*.01f,3f+y*.01f,0f));
   for(int y=0;y+1<g;y++)for(int x=0;x+1<g;x++){int a=y*g+x;t.AddRange(new[]{a,a+g,a+1,a+1,a+g,a+g+1});}
   int k=v.Count;v.Add(P(0,0,0));v.Add(P(0,2.5f,0));v.Add(P(0,2.5f,12f));v.Add(P(0,0,12f));t.AddRange(new[]{k,k+1,k+2,k,k+2,k+3});
   var big=CitiesStreetRacing.BodyShape.Make(v.ToArray(),null,null,null,null,new[]{t.ToArray()},null,.2f,CitiesStreetRacing.BodyShape.Room(v.Count));float longest=0f;int[] bt=big.Tri[0];
   for(int i=0;i<bt.Length;i+=3){if(big.V[bt[i]].y>2.6f)continue;for(int e=0;e<3;e++)longest=Math.Max(longest,(big.V[bt[i+e]]-big.V[bt[i+(e+1)%3]]).magnitude);}
   var same=CitiesStreetRacing.BodyShape.Make(v.ToArray(),null,null,null,null,new[]{t.ToArray()},null,.2f,v.Count);
   Require(big.V.Length>v.Count+500&&big.V.Length<=CitiesStreetRacing.BodyShape.Room(v.Count)&&longest<=.2001f&&same.V.Length==v.Count,"v17 a big model's long flat panel is divided fine enough to dent ("+v.Count+" points to "+big.V.Length+", its longest edge "+longest.ToString("0.00")+" m)");}
  // a model without wheel marks: its tyres say where the wheels are - the game's stand-in for "no tyres" isn't one
  {var pts=new[]{P(0,.3f,.2f),P(.1f,.5f,-.3f),P(-.1f,.2f,.6f),P(.8f,.35f,1.3f),P(.8f,.5f,1.4f),P(.8f,.2f,1.2f)};var tri=new[]{new[]{0,1,2,3,4,5}};
   var none=CitiesStreetRacing.BodyShape.Make(pts,null,null,null,null,tri,new[]{new UnityEngine.Vector4(0,0,0,1)},5f,100);var real=CitiesStreetRacing.BodyShape.Make(pts,null,null,null,null,tri,new[]{new UnityEngine.Vector4(.8f,.35f,1.3f,.35f)},5f,100);
   bool free=true;foreach(bool w in none.Wheel)free&=!w;Require(free&&real.Wheel[3]&&real.Wheel[4]&&real.Wheel[5]&&!real.Wheel[0]&&!real.Wheel[1]&&!real.Wheel[2],"v17 a model with no tyres has no wheels: the middle of its floor bends like the rest; real tyres still mark their wheels");}
  // the box car of the v16 tests: 1.9 x 1.3 x 4.4 m
  var bv=new List<UnityEngine.Vector3>();var bn=new List<UnityEngine.Vector3>();var bc=new List<UnityEngine.Color32>();var bi=new List<int>();var paint=new UnityEngine.Color32(0,0,255,255);
  Action<UnityEngine.Vector3,UnityEngine.Vector3,UnityEngine.Vector3> side=(o,a,b)=>{int k=bv.Count;UnityEngine.Vector3 nn=UnityEngine.Vector3.Cross(b,a).normalized;foreach(UnityEngine.Vector3 q in new[]{o,o+a,o+a+b,o+b}){bv.Add(q);bn.Add(nn);bc.Add(paint);}bi.AddRange(new[]{k,k+1,k+2,k,k+2,k+3});};
  UnityEngine.Vector3 X=P(1.9f,0,0),Y=P(0,1.1f,0),Z=P(0,0,4.4f),O=P(-.95f,.2f,-2.2f);side(O,X,Y);side(O+Z,Y,X);side(O,Y,Z);side(O+X,Z,Y);side(O+Y,X,Z);side(O,Z,X);
  var s=CitiesStreetRacing.BodyShape.Make(bv.ToArray(),bn.ToArray(),null,null,bc.ToArray(),new[]{bi.ToArray()},null,.2f,11000);var coarse=CitiesStreetRacing.BodyShape.Make(bv.ToArray(),bn.ToArray(),null,null,bc.ToArray(),new[]{bi.ToArray()},null,50f,11000);
  // the fade: metal standing proud of a dent's point goes with it less and less - no step at the edge of its reach
  {var d=new CitiesStreetRacing.Dent{P=P(-.95f,.6f,-.2f),N=fromLeft,D=.15f,Seed=-9f/1.7f};Func<float,float> mx=o=>s.Move(d.P+d.N*o,d).x; // (this seed: no crease on this line)
   Require(Math.Abs(mx(-.2f)-.15f)<.002f&&Math.Abs(mx(-.4f)-.15f)<.002f&&Math.Abs(mx(-.6f)-.075f)<.004f&&mx(-.79f)>0f&&mx(-.79f)<.002f&&mx(-.85f)==0f&&mx(-.5f)>mx(-.6f)&&mx(-.6f)>mx(-.7f),"v17 a dent fades out over the metal standing proud of it ("+mx(-.4f).ToString("0.000")+" "+mx(-.6f).ToString("0.000")+" "+mx(-.79f).ToString("0.0000")+" m at 40, 60 and 79 cm out)");}
  // a knock reported on the car's outline lands on the panel behind it, one reported inside the car on the panel in front
  {var shapes=new[]{s};var mirror=new CitiesStreetRacing.Dent{P=P(-1.15f,.6f,-.2f),N=fromLeft,D=.15f,Seed=2f};var inside=new CitiesStreetRacing.Dent{P=P(-.6f,.6f,-.2f),N=fromLeft,D=.15f,Seed=2f};
   var m1=CitiesStreetRacing.BodyShape.Land(mirror,shapes);var m2=CitiesStreetRacing.BodyShape.Land(inside,shapes);var m3=CitiesStreetRacing.BodyShape.Land(m2,shapes);var m4=CitiesStreetRacing.BodyShape.Land(mirror,new[]{coarse});var m5=CitiesStreetRacing.BodyShape.Land(mirror,new[]{null,s});
   // (a load some cars of the model carry, standing 60 cm out of the side: the body is what the dent lands on)
   var load=CitiesStreetRacing.BodyShape.Make(new[]{P(-1.55f,.2f,-1f),P(-1.55f,1.2f,-1f),P(-1.55f,1.2f,1f),P(-1.55f,.2f,1f)},new[]{fromRight,fromRight,fromRight,fromRight},null,null,null,new[]{new[]{0,1,2,0,2,3}},null,.2f,4000);var m6=CitiesStreetRacing.BodyShape.Land(mirror,new[]{s,load});
   Func<CitiesStreetRacing.Dent,float> deep=d=>{var moved=new UnityEngine.Vector3[s.V.Length];var normals=(UnityEngine.Vector3[])s.N.Clone();s.Press(d,moved,normals);float into=0f;for(int i=0;i<moved.Length;i++)if(Math.Abs(s.V[i].x+.95f)<.001f)into=Math.Max(into,moved[i].x);return into;};
   float off=deep(mirror),on=deep(m1);
   Require(Math.Abs(m1.P.x+.95f)<.002f&&Math.Abs(m2.P.x+.95f)<.002f&&Math.Abs(m3.P.x-m2.P.x)<1e-5f&&m1.P.y==.6f&&m1.P.z==-.2f&&Math.Abs(m4.P.x+.95f)<.002f&&Math.Abs(m5.P.x+.95f)<.002f&&Math.Abs(m6.P.x+.95f)<.002f&&on>off*1.3f&&on>.12f,"v17 a dent's point goes onto the skin: from the mirror line and from inside the car to the door, there to stay; the door goes in "+on.ToString("0.00")+" m (it was "+off.ToString("0.00")+" m)");
   // only a panel that faces the hit counts: seen from the left, the far door (1.2 m on, facing away) isn't the skin
   Func<UnityEngine.Vector3,CitiesStreetRacing.BodyShape> wall=face=>{var wv=new[]{P(.6f,0,-1f),P(.6f,1.2f,-1f),P(.6f,1.2f,1f),P(.6f,0,1f)};return CitiesStreetRacing.BodyShape.Make(wv,new[]{face,face,face,face},null,null,null,new[]{new[]{0,1,2,0,2,3}},null,.2f,4000);};
   var from=new CitiesStreetRacing.Dent{P=P(-.6f,.6f,0f),N=fromLeft,D=.1f};float away=wall(P(1,0,0)).Skin(from),towards=wall(P(-1,0,0)).Skin(from);
   Require(away==float.MaxValue&&Math.Abs(towards-1.2f)<.001f,"v17 a dent's point never lands on the far side of the car");}
  // what is bolted on rides the dent: the body's move at a place is the move of the mesh's point there
  {var ds=new List<CitiesStreetRacing.Dent>{new CitiesStreetRacing.Dent{P=P(.3f,.5f,2.2f),N=back,D=.35f,Seed=1f},new CitiesStreetRacing.Dent{P=P(-.95f,.6f,-.2f),N=fromLeft,D=.15f,Seed=2f},new CitiesStreetRacing.Dent{P=P(.1f,.5f,2.2f),N=back,D=.3f,Seed=3f}};
   var moved=new UnityEngine.Vector3[s.V.Length];var normals=(UnityEngine.Vector3[])s.N.Clone();foreach(var d in ds)s.Press(d,moved,normals);float worst=0f,most=0f;
   for(int i=0;i<moved.Length;i++){worst=Math.Max(worst,(s.Shift(s.V[i],ds,ds.Count)-moved[i]).magnitude);most=Math.Max(most,moved[i].magnitude);}
   Require(worst<1e-5f&&most>.3f&&s.Shift(P(0,.5f,-2.2f),ds,ds.Count)==UnityEngine.Vector3.zero&&s.Shift(P(.3f,.5f,2.2f),ds,0)==UnityEngine.Vector3.zero,"v17 a part bolted to a dented panel moves exactly as the panel does (to "+most.ToString("0.00")+" m), and not at all on a whole one");}
  {var all=CitiesStreetRacing.RacerKits.Part.Wing|CitiesStreetRacing.RacerKits.Part.Blower|CitiesStreetRacing.RacerKits.Part.Splitter|CitiesStreetRacing.RacerKits.Part.Skirts|CitiesStreetRacing.RacerKits.Part.Exhaust|CitiesStreetRacing.RacerKits.Part.Wheels;var no=CitiesStreetRacing.RacerKits.Part.None;
   Require(CitiesStreetRacing.RacerKits.Lost(all,.15f,.15f,.1f)==no&&CitiesStreetRacing.RacerKits.Lost(all,0f,.21f,0f)==CitiesStreetRacing.RacerKits.Part.Wing&&CitiesStreetRacing.RacerKits.Lost(all,0f,.27f,0f)==(CitiesStreetRacing.RacerKits.Part.Wing|CitiesStreetRacing.RacerKits.Part.Exhaust)&&CitiesStreetRacing.RacerKits.Lost(all,.31f,0f,0f)==CitiesStreetRacing.RacerKits.Part.Blower
    &&CitiesStreetRacing.RacerKits.Lost(all,0f,0f,.13f)==CitiesStreetRacing.RacerKits.Part.Skirts&&CitiesStreetRacing.RacerKits.Lost(all,.17f,.17f,0f)==CitiesStreetRacing.RacerKits.Part.Splitter&&CitiesStreetRacing.RacerKits.Lost(CitiesStreetRacing.RacerKits.Part.Wheels,.5f,.5f,.2f)==no,"v17 kit parts come off a crushed end: the wing, the exhaust tips, the blower, the skirts, the splitter - and only parts the car has");}
 }
 // v17 dents, stage 2: the rules behind what is seen of the damage.
 static void V17DentLookTests(){
  // the game's drawing, as Vehicle.RenderInstance has it: a car is stepped every 16 frames, each step's frame goes into slot (frame>>4)&3, and at frame R it is drawn between slots (T-32) and (T-16), T=R-its step's phase, (T&15)/16 of the way
  {bool ok=true;for(uint phase=0;phase<16u&&ok;phase+=5u){float[] slot=new float[4];for(uint r=64u;r<400u;r++){if((r&15u)==phase)slot[(r>>4)&3u]=r; /* its step writes where it is now */if(r<160u)continue;
     uint t=r-phase;float a=slot[((t-32u)>>4)&3u],b=slot[((t-16u)>>4)&3u],drawn=a+(b-a)*((t&15u)/16f);ok&=Math.Abs(drawn-(r-CitiesStreetRacing.CrumpleRules.Behind))<1e-3f;}}
   Require(ok&&CitiesStreetRacing.CrumpleRules.Behind==32u,"v17 the picture is 32 frames behind what a car's steps write: sparks and dents both wait that long, so they land together where the car is seen");}
  {int all=CitiesStreetRacing.CrumpleRules.Wing|CitiesStreetRacing.CrumpleRules.Blower|CitiesStreetRacing.CrumpleRules.Splitter|CitiesStreetRacing.CrumpleRules.Skirts|CitiesStreetRacing.CrumpleRules.Exhaust|4;int split=CitiesStreetRacing.CrumpleRules.SplitFront|CitiesStreetRacing.CrumpleRules.SplitRear;
   bool at=CitiesStreetRacing.CrumpleRules.Lost(all,0f,.16f,0f)==0&&CitiesStreetRacing.CrumpleRules.Lost(all,0f,.2f,0f)==CitiesStreetRacing.CrumpleRules.SplitRear&&CitiesStreetRacing.CrumpleRules.Lost(all,0f,.21f,0f)==(CitiesStreetRacing.CrumpleRules.Wing|CitiesStreetRacing.CrumpleRules.SplitRear)&&CitiesStreetRacing.CrumpleRules.Lost(all,0f,.26f,0f)==(CitiesStreetRacing.CrumpleRules.Wing|CitiesStreetRacing.CrumpleRules.SplitRear)&&CitiesStreetRacing.CrumpleRules.Lost(all,0f,.27f,0f)==(CitiesStreetRacing.CrumpleRules.Wing|CitiesStreetRacing.CrumpleRules.Exhaust|CitiesStreetRacing.CrumpleRules.SplitRear)
    &&CitiesStreetRacing.CrumpleRules.Lost(all,.3f,0f,0f)==CitiesStreetRacing.CrumpleRules.SplitFront&&CitiesStreetRacing.CrumpleRules.Lost(all,.31f,0f,0f)==(CitiesStreetRacing.CrumpleRules.Blower|CitiesStreetRacing.CrumpleRules.SplitFront)&&CitiesStreetRacing.CrumpleRules.Lost(all,0f,0f,.12f)==0&&CitiesStreetRacing.CrumpleRules.Lost(all,0f,0f,.13f)==CitiesStreetRacing.CrumpleRules.Skirts&&CitiesStreetRacing.CrumpleRules.Lost(all,.17f,.17f,0f)==(CitiesStreetRacing.CrumpleRules.Splitter|split)&&CitiesStreetRacing.CrumpleRules.Lost(all,.17f,0f,0f)==CitiesStreetRacing.CrumpleRules.SplitFront&&CitiesStreetRacing.CrumpleRules.Lost(all,0f,.17f,0f)==CitiesStreetRacing.CrumpleRules.SplitRear;
   bool own=CitiesStreetRacing.CrumpleRules.Lost(4,.5f,.5f,.2f)==0&&CitiesStreetRacing.CrumpleRules.Lost(CitiesStreetRacing.CrumpleRules.Wing,.5f,.5f,.2f)==CitiesStreetRacing.CrumpleRules.Wing&&CitiesStreetRacing.CrumpleRules.Lost(CitiesStreetRacing.CrumpleRules.Splitter,.5f,0f,0f)==CitiesStreetRacing.CrumpleRules.SplitFront&&CitiesStreetRacing.CrumpleRules.Lost(all,.5f,.5f,.2f)==(all&~4|split);
   // a fold only grows, and a part that is gone stays gone: more fold never gives a part back
   bool stays=true;float[] steps={0f,.1f,.13f,.17f,.21f,.27f,.31f,.5f};foreach(float n in steps)foreach(float t in steps)foreach(float s in steps){int has=CitiesStreetRacing.CrumpleRules.Lost(all,n,t,s);foreach(float more in steps){stays&=(CitiesStreetRacing.CrumpleRules.Lost(all,Math.Max(n,more),t,s)&has)==has&&(CitiesStreetRacing.CrumpleRules.Lost(all,n,Math.Max(t,more),s)&has)==has&&(CitiesStreetRacing.CrumpleRules.Lost(all,n,t,Math.Max(s,more))&has)==has;}
     stays&=(int)CitiesStreetRacing.RacerKits.Lost((CitiesStreetRacing.RacerKits.Part)all,n,t,s)==(has&63);}
   Require(at&&own&&stays,"v17 the one rule for lost kit parts: the wing goes past 20 cm of tail, the exhaust past 26, the blower past 30 cm of nose, the skirts past 12 cm of side, each half of the splitter past 16 - only parts the car has, and none comes back");
   Require(CitiesStreetRacing.RacerKits.Gone(CitiesStreetRacing.CrumpleRules.Wing|CitiesStreetRacing.CrumpleRules.Exhaust,false)=="WING GONE!"&&CitiesStreetRacing.RacerKits.Gone(CitiesStreetRacing.CrumpleRules.Blower,false)=="BLOWER GONE!"&&CitiesStreetRacing.RacerKits.Gone(CitiesStreetRacing.CrumpleRules.Blower,true)=="SCOOP GONE!"&&CitiesStreetRacing.RacerKits.Gone(CitiesStreetRacing.CrumpleRules.SplitFront,false)=="SPLITTER GONE!"&&CitiesStreetRacing.RacerKits.Gone(CitiesStreetRacing.CrumpleRules.SplitRear|CitiesStreetRacing.CrumpleRules.Splitter,false)=="DIFFUSER GONE!"&&CitiesStreetRacing.RacerKits.Gone(CitiesStreetRacing.CrumpleRules.Exhaust|CitiesStreetRacing.CrumpleRules.Skirts,false)=="EXHAUST GONE!"&&CitiesStreetRacing.RacerKits.Gone(CitiesStreetRacing.CrumpleRules.Skirts,false)=="SKIRTS GONE!"&&CitiesStreetRacing.RacerKits.Gone(0,false)==""&&CitiesStreetRacing.RacerKits.Gone(CitiesStreetRacing.CrumpleRules.Splitter,false)=="","v17 the popup names the part that went (one popup, the biggest part first)");}
  {UnityEngine.Color[] paints={new UnityEngine.Color(1f,1f,1f,.5f),new UnityEngine.Color(.9f,.1f,.05f,10f),new UnityEngine.Color(.02f,.03f,.01f,0f),new UnityEngine.Color(.07f,.5f,.07f,1f)};bool ok=true;float white=1f;
   foreach(UnityEngine.Color p in paints){UnityEngine.Color last=p;for(int i=0;i<=20;i++){UnityEngine.Color c=CitiesStreetRacing.CrumpleRules.Soot(p,i/20f);ok&=c.a==p.a&&c.r<=last.r&&c.g<=last.g&&c.b<=last.b&&c.r<=p.r&&c.g<=p.g&&c.b<=p.b&&c.r>=0f&&c.g>=0f&&c.b>=0f;last=c;}
    UnityEngine.Color none=CitiesStreetRacing.CrumpleRules.Soot(p,0f),nan=CitiesStreetRacing.CrumpleRules.Soot(p,float.NaN),over=CitiesStreetRacing.CrumpleRules.Soot(p,7f),under=CitiesStreetRacing.CrumpleRules.Soot(p,-1f);ok&=none==p&&nan.r==p.r&&nan.a==p.a&&under==p&&over==CitiesStreetRacing.CrumpleRules.Soot(p,1f);}
   white=CitiesStreetRacing.CrumpleRules.Soot(paints[0],1f).r;float half=CitiesStreetRacing.CrumpleRules.Soot(paints[0],.5f).r;
   Require(ok&&white<.16f&&white>.05f&&half<.6f&&half>.45f&&CitiesStreetRacing.CrumpleRules.Soot(paints[2],1f).r==.02f,"v17 soot: a burnt car's paint goes towards black the longer it burnt (white to "+half.ToString("0.00")+" half burnt, "+white.ToString("0.00")+" burnt out), never lighter (a black car stays as it is), its alpha - the blinkers' state - untouched");}
  {bool ok=CitiesStreetRacing.CrumpleRules.Steam(0f)==0f&&CitiesStreetRacing.CrumpleRules.Steam(.2f)==0f&&CitiesStreetRacing.CrumpleRules.Steam(.21f)>0f&&CitiesStreetRacing.CrumpleRules.Steam(.45f)>=.999f&&CitiesStreetRacing.CrumpleRules.Steam(.9f)==1f&&CitiesStreetRacing.CrumpleRules.Steam(float.NaN)==0f;float last=0f;for(int i=0;i<=60;i++){float s=CitiesStreetRacing.CrumpleRules.Steam(i*.01f);ok&=s>=last&&s<=1f;last=s;}
   bool drag=CitiesStreetRacing.CrumpleRules.Drag(.28f,30f)==0f&&CitiesStreetRacing.CrumpleRules.Drag(.5f,5f)==0f&&CitiesStreetRacing.CrumpleRules.Drag(.29f,5.1f)>0f&&CitiesStreetRacing.CrumpleRules.Drag(.5f,200f)==1f&&CitiesStreetRacing.CrumpleRules.Drag(float.NaN,30f)==0f&&CitiesStreetRacing.CrumpleRules.Drag(.5f,float.NaN)==0f;last=0f;for(int i=0;i<=80;i++){float s=CitiesStreetRacing.CrumpleRules.Drag(.4f,i*.5f);drag&=s>=last&&s<=1f;last=s;}
   Require(ok&&drag,"v17 a crushed nose steams from 20 cm of fold (all of it from 45), an end folded 28 cm drags and sparks at over 5 m/s - more the faster, never more than all");
   bool glass=CitiesStreetRacing.CrumpleRules.Glass(CitiesStreetRacing.CrumpleRules.Front,.4f)==0&&CitiesStreetRacing.CrumpleRules.Glass(CitiesStreetRacing.CrumpleRules.Rear,.4f)==0&&CitiesStreetRacing.CrumpleRules.Glass(CitiesStreetRacing.CrumpleRules.Left,.08f)==0&&CitiesStreetRacing.CrumpleRules.Glass(CitiesStreetRacing.CrumpleRules.Left,.09f)>=10&&CitiesStreetRacing.CrumpleRules.Glass(CitiesStreetRacing.CrumpleRules.Right,.2f)>=CitiesStreetRacing.CrumpleRules.Glass(CitiesStreetRacing.CrumpleRules.Right,.1f)&&CitiesStreetRacing.CrumpleRules.Glass(CitiesStreetRacing.CrumpleRules.Roof,.45f)<=24&&CitiesStreetRacing.CrumpleRules.Glass(CitiesStreetRacing.CrumpleRules.Roof,.45f)>CitiesStreetRacing.CrumpleRules.Glass(CitiesStreetRacing.CrumpleRules.Roof,.1f)&&CitiesStreetRacing.CrumpleRules.Glass(CitiesStreetRacing.CrumpleRules.Left,float.NaN)==0&&CitiesStreetRacing.CrumpleRules.Glass(7,.4f)==0;
   Require(glass,"v17 glass flies from a door or the roof pushed in more than 8 cm (10 to 24 chips), not from the nose or the tail");
   Require(CitiesStreetRacing.CrumpleRules.Reach(160f)==CitiesStreetRacing.CrumpleRules.Detail&&CitiesStreetRacing.CrumpleRules.Reach(40f)==CitiesStreetRacing.CrumpleRules.Detail&&CitiesStreetRacing.CrumpleRules.Reach(CitiesStreetRacing.CrumpleRules.Detail)==CitiesStreetRacing.CrumpleRules.Detail&&CitiesStreetRacing.CrumpleRules.Reach(900f)==900f&&CitiesStreetRacing.CrumpleRules.Reach(0f)==0f&&CitiesStreetRacing.CrumpleRules.Reach(-5f)==-5f&&float.IsNaN(CitiesStreetRacing.CrumpleRules.Reach(float.NaN))&&CitiesStreetRacing.CrumpleRules.Detail==320f,"v17 a dented car is drawn in full out to 320 m, further only if its model's own full-detail distance is");}
  // a part torn off: thrown up and on at 12 m/s, spinning, over a road at 0.1 m
  {UnityEngine.Vector3 pos=new UnityEngine.Vector3(0f,1.3f,0f),vel=new UnityEngine.Vector3(11f,3.5f,-4f),spin=new UnityEngine.Vector3(5f,2f,8f);const float floor=.1f,dt=1f/60f;bool sound=true,still=false,bounced=false,landed=false;float rest=-1f,top=0f;int moves=0;UnityEngine.Vector3 at=pos;
   for(int i=0;i<1800;i++){bool was=still;UnityEngine.Vector3 p0=pos;still=CitiesStreetRacing.CrumpleRules.Loose(ref pos,ref vel,ref spin,floor,dt);sound&=pos.y>=floor&&!float.IsNaN(pos.x+pos.y+pos.z+vel.x+vel.y+vel.z+spin.x+spin.y+spin.z)&&(!was||still);
    if(pos.y==floor)landed=true;else if(landed){bounced=true;top=Math.Max(top,pos.y-floor);}if(still&&rest<0f){rest=i*dt;at=pos;}if(rest>=0f&&pos!=at)moves++;}
   UnityEngine.Vector3 p1=new UnityEngine.Vector3(1f,5f,1f),v1=new UnityEngine.Vector3(1f,0f,0f),s1=UnityEngine.Vector3.zero;bool none=!CitiesStreetRacing.CrumpleRules.Loose(ref p1,ref v1,ref s1,0f,0f)&&p1==new UnityEngine.Vector3(1f,5f,1f)&&v1==new UnityEngine.Vector3(1f,0f,0f)&&!CitiesStreetRacing.CrumpleRules.Loose(ref p1,ref v1,ref s1,0f,-1f)&&!CitiesStreetRacing.CrumpleRules.Loose(ref p1,ref v1,ref s1,0f,float.NaN)&&p1.y==5f;
   CitiesStreetRacing.CrumpleRules.Loose(ref p1,ref v1,ref s1,0f,9f);bool capped=p1.y>4.9f&&p1.y<5f; // (a long frame counts for a twentieth of a second: it doesn't fall through the road)
   UnityEngine.Vector3 p2=new UnityEngine.Vector3(0f,.5f,0f),v2=new UnityEngine.Vector3(float.NaN,0f,0f),s2=new UnityEngine.Vector3(1f,1f,1f);bool bad=true;for(int i=0;i<200;i++)bad=CitiesStreetRacing.CrumpleRules.Loose(ref p2,ref v2,ref s2,0f,dt);bad=bad&&v2==UnityEngine.Vector3.zero&&s2==UnityEngine.Vector3.zero; // (bad numbers: it stops - whoever draws it takes it away)
   float went=(float)Math.Sqrt(at.x*at.x+at.z*at.z);
   Require(sound&&still&&bounced&&top>.02f&&top<1.3f&&rest>1f&&rest<8f&&moves==0&&at.y==floor&&vel==UnityEngine.Vector3.zero&&spin==UnityEngine.Vector3.zero&&went>4f&&went<25f&&none&&capped&&bad,"v17 a part torn off a car flies, bounces (to "+top.ToString("0.00")+" m), slides and lies still on the road after "+rest.ToString("0.0")+" s, "+went.ToString("0.0")+" m on - never under the road, no bad numbers, and still for good");}
 }
 // v17 chase runs (the review's fixes): how a car's run ended, which junctions are a way out, the result line; the
 // stretch of road carried over to a longer way out keeps its two-way roads; the cars are looked at on the first stretch
 // laid; a unit's way in ends at the finish line.
 static void V17ChaseTests(){
  Require(CitiesStreetRacing.RunRules.Outcome(true,true)=="got away"&&CitiesStreetRacing.RunRules.Outcome(true,false)=="let go"&&CitiesStreetRacing.RunRules.Outcome(false,false)=="not chased"&&CitiesStreetRacing.RunRules.Outcome(false,true)=="not chased","v17 chase run: only a car the police were after and lost got away; a chase called off is let go, a car no unit came for was not chased");
  Require(CitiesStreetRacing.RunRules.WayOut(3,3)&&CitiesStreetRacing.RunRules.WayOut(2,0)&&CitiesStreetRacing.RunRules.WayOut(1,0)&&!CitiesStreetRacing.RunRules.WayOut(1,1)&&!CitiesStreetRacing.RunRules.WayOut(0,0),"v17 chase run: a junction with two roads out, or one that is one-way out, is a way out; a road's end with footpaths is not");
  {string t=CitiesStreetRacing.RunRules.Tally(new[]{"got away","busted","got away","let go","not chased","still running","wrecked","ran for it on foot","out"});
   Require(t==" 2 got away, 1 busted, 1 wrecked, 1 ran for it on foot, 1 let go, 1 not chased, 1 still running, 1 gone."&&CitiesStreetRacing.RunRules.Tally(new string[0])=="","v17 chase run: every car is in the result line ("+t.Trim()+")");}
  // a road swinging left and right, 14 m wide; old: laid as one course - road 7, a junction, then road 9 (two-way)
  var p=new List<UnityEngine.Vector3>();var h=new List<float>();for(int i=0;i<300;i++){float z=i*4f;p.Add(new UnityEngine.Vector3(12f*(float)Math.Sin(z/25f),0f,z));h.Add(7f);}
  var old=CitiesStreetRacing.RaceCourse.FromCentre(p,h,false,1);for(int i=0;i<300;i++)old.Seg[i]=(ushort)(i<100?7:i<110?0:9);
  Func<Func<ushort,bool>,int,CitiesStreetRacing.RaceCourse> carried=(two,passes)=>{var c=new CitiesStreetRacing.RaceCourse();int last=c.Carry(old,10,two);Require(last==299&&c.Points>=280&&c.Points<=290,"v17 carried over: from where the cars are to the finish line, not the run-off ("+c.Points+" points, to "+last+")");c.LinePasses=passes;c.Finish(false,1);return c;};
  var own=carried(sg=>sg==9,400);var all=carried(null,400);var quick=carried(sg=>sg==9,120);
  // (two of the left-hand bends' apexes: old point 49 on road 7, old point 167 on road 9 - 39 and 157 on the new course)
  Func<CitiesStreetRacing.RaceCourse,int,float> left=(c,at)=>{float m=0f;for(int i=at-12;i<=at+12;i++)m=Math.Min(m,c.O[i]);return m;};
  Require(all.Ready&&own.Ready&&left(all,157)< -4.6f&&left(own,157)> -4f&&left(own,39)< -4.6f&&own.Seg[157]==9&&own.Seg[39]==7,"v17 carried over: the line keeps to its own side on the two-way road ("+left(own,157).ToString("0.0")+" m; "+left(all,157).ToString("0.0")+" m with the flag lost) and uses all of the one-way road ("+left(own,39).ToString("0.0")+" m)");
  {bool inside=quick.Ready&&quick.Count==own.Count;float rough=0f,fine=0f;for(int i=0;inside&&i<quick.Count;i++){inside&=quick.O[i]>=quick.Lo[i]-.01f&&quick.O[i]<=quick.Hi[i]+.01f;rough=Math.Max(rough,Math.Abs(quick.K[i]));fine=Math.Max(fine,Math.Abs(own.K[i]));}
   Require(new CitiesStreetRacing.RaceCourse().LinePasses==400&&inside&&rough<fine*1.5f+.002f&&left(quick,157)> -4f,"v17 a way out's line worked out in 120 passes: on the road, on its own side, about as smooth (tightest bend 1/"+(1f/Math.Max(1e-4f,rough)).ToString("0")+" m, 1/"+(1f/Math.Max(1e-4f,fine)).ToString("0")+" m in a race's 400)");}
  // the first stretch laid (no line yet): a bend of 100 m radius to the right, 10 m wide, 10 m up
  {var k=new CitiesStreetRacing.RaceCourse();Func<float,UnityEngine.Vector3> on=a=>new UnityEngine.Vector3(100f-100f*(float)Math.Cos(a),10f,100f*(float)Math.Sin(a));for(int i=0;i<=70;i++)k.Add(on(i*.04f),on(i*.04f),5f,5f,false,false);
   Func<float,UnityEngine.Vector3> along=a=>new UnityEngine.Vector3((float)Math.Sin(a),0f,(float)Math.Cos(a));UnityEngine.Vector3 far=on(1.5f),aside=far+new UnityEngine.Vector3(-(float)Math.Cos(1.5f),0f,(float)Math.Sin(1.5f))*30f;
   Require(k.OnLaid(on(.02f)+new UnityEngine.Vector3(2f,0f,0f),along(.02f),250f)&&k.OnLaid(far,along(1.5f),250f)&&!k.OnLaid(aside,along(1.5f),250f)&&!k.OnLaid(far,-along(1.5f),250f)&&!k.OnLaid(far+UnityEngine.Vector3.up*6f,along(1.5f),250f)&&!k.OnLaid(far,along(1.5f),60f),
    "v17 chase run: cars 150 m apart round a bend are on the one road; one on the street 30 m over, one coming the other way, one on a bridge over it are not");}
  // a unit's way in copies its target's course to the finish line, not on down the run-off (a circuit: as far as asked)
  {MethodInfo end=typeof(CitiesStreetRacing.RaceCourse).Assembly.GetType("CitiesStreetRacing.CourseBuilder",true).GetMethod("StripEnd",BindingFlags.Static|BindingFlags.NonPublic|BindingFlags.Public);
   var ring=new List<UnityEngine.Vector3>();var rh=new List<float>();for(int i=0;i<120;i++){float a=i*(float)Math.PI/60f;ring.Add(new UnityEngine.Vector3(80f*(float)Math.Cos(a),0f,80f*(float)Math.Sin(a)));rh.Add(6f);}var loop=CitiesStreetRacing.RaceCourse.FromCentre(ring,rh,true,2);
   float near=(float)end.Invoke(null,new object[]{old,10,300f}),late=(float)end.Invoke(null,new object[]{old,200,1500f}),round=(float)end.Invoke(null,new object[]{loop,100,1500f});
   Require(Math.Abs(near-(old.S[10]+300f))<.01f&&Math.Abs(late-old.FinishAt)<.02f&&old.S[old.Count-1]>old.FinishAt+90f&&Math.Abs(round-(loop.S[100]+1500f))<.01f,"v17 a unit's way in ends at the target's finish line ("+late.ToString("0")+" m; the run-off goes on to "+old.S[old.Count-1].ToString("0")+" m)");}
 }
 // v17 chase runs, the run itself: where it starts, the last one running, a unit down, hunted driving, splitting up.
 static void V17RunTests(){
  Require(CitiesStreetRacing.RunRules.Outcome(true,true,true)=="got away"&&CitiesStreetRacing.RunRules.Outcome(true,true,false)=="slipped away"&&CitiesStreetRacing.RunRules.Outcome(true,false,false)=="let go"&&CitiesStreetRacing.RunRules.Outcome(false,true,true)=="not chased"&&CitiesStreetRacing.RunRules.Tally(new[]{"slipped away","got away"})==" 1 got away, 1 slipped away.","v17 run: a car the units sent after it never saw slipped away - it did not get away");
  {UnityEngine.Vector3 cop=new UnityEngine.Vector3(0,0,0),fw=new UnityEngine.Vector3(0,0,1);float cos=(float)Math.Cos(65*Math.PI/180),s64=(float)Math.Sin(64*Math.PI/180),c64=(float)Math.Cos(64*Math.PI/180),s70=(float)Math.Sin(70*Math.PI/180),c70=(float)Math.Cos(70*Math.PI/180);
   Require(CitiesStreetRacing.RunRules.Sees(cop,fw,new UnityEngine.Vector3(0,0,60),80,cos,15)&&!CitiesStreetRacing.RunRules.Sees(cop,fw,new UnityEngine.Vector3(0,0,-60),80,cos,15)&&CitiesStreetRacing.RunRules.Sees(cop,fw,new UnityEngine.Vector3(3,0,-10),80,cos,15)&&!CitiesStreetRacing.RunRules.Sees(cop,fw,new UnityEngine.Vector3(0,0,90),80,cos,15)&&!CitiesStreetRacing.RunRules.Sees(cop,fw,new UnityEngine.Vector3(0,5,40),80,cos,15)&&CitiesStreetRacing.RunRules.Sees(cop,fw,new UnityEngine.Vector3(50*s64,0,50*c64),80,cos,15)&&!CitiesStreetRacing.RunRules.Sees(cop,fw,new UnityEngine.Vector3(50*s70,0,50*c70),80,cos,15),
    "v17 run: a patrol car sees a car in front of it within its distance (65 degrees either side) or right beside it - not one behind, further off or on another level");}
  Require(CitiesStreetRacing.RunRules.PatrolLook(0)&&CitiesStreetRacing.RunRules.PatrolLook(39)&&!CitiesStreetRacing.RunRules.PatrolLook(40)&&CitiesStreetRacing.RunRules.Pace(false,true)==1f&&CitiesStreetRacing.RunRules.Pace(false,false)==1f&&CitiesStreetRacing.RunRules.Pace(true,true)==1.5f&&CitiesStreetRacing.RunRules.Pace(true,false)==.75f,"v17 run: 20 s of looks for cars in front of a patrol car, then any group; the wait passes faster at night");
  Require(CitiesStreetRacing.RunRules.LastCar(1,3,false)&&!CitiesStreetRacing.RunRules.LastCar(1,3,true)&&!CitiesStreetRacing.RunRules.LastCar(2,3,false)&&!CitiesStreetRacing.RunRules.LastCar(1,1,false)&&CitiesStreetRacing.RunRules.LastLine("Viper",2,5)=="Only Viper is still running - 2 more units sent after it, 5 on it now!"&&CitiesStreetRacing.RunRules.LastLine("Viper",1,3)=="Only Viper is still running - 1 more unit sent after it, 3 on it now!"&&CitiesStreetRacing.RunRules.LastLine("Viper",0,3)=="Only Viper is still running - no more units to send, 3 on it."&&CitiesStreetRacing.RunRules.LastLine("Viper",0,0)=="Only Viper is still running.",
   "v17 run: the last one running is called once, and the line promises only the units that were sent");
  Require(CitiesStreetRacing.RunRules.DownBy(1000u,900u,140u)&&!CitiesStreetRacing.RunRules.DownBy(1000u,800u,140u)&&!CitiesStreetRacing.RunRules.DownBy(1000u,0u,140u)&&CitiesStreetRacing.RunRules.DownBy(5u,4294967290u,140u)&&PR.Heat(10,0)==1&&PR.Heat(10,2)==2&&PR.Heat(200,2)==5,"v17 run: a unit wrecked within 5 s of a racer's contact is that racer's doing - a level of heat");
  Require(CitiesStreetRacing.RunRules.FleeWorth(true,10f,0f)==.7f&&CitiesStreetRacing.RunRules.FleeWorth(true,10f,1f)==1f&&CitiesStreetRacing.RunRules.FleeWorth(true,50f,1f)==0f&&CitiesStreetRacing.RunRules.FleeWorth(false,5f,1f)==0f&&CitiesStreetRacing.RunRules.Leans(CitiesStreetRacing.Persona.Hothead,0f,false)&&CitiesStreetRacing.RunRules.Leans(CitiesStreetRacing.Persona.Dirty,.5f,true)&&!CitiesStreetRacing.RunRules.Leans(CitiesStreetRacing.Persona.Dirty,.5f,false)&&!CitiesStreetRacing.RunRules.Leans(CitiesStreetRacing.Persona.Dirty,.2f,true)&&!CitiesStreetRacing.RunRules.Leans(CitiesStreetRacing.Persona.Clean,1f,true),
   "v17 hunted: breaking away is worth it with a unit within 40 m behind; a hothead leans on a unit alongside, a dirty driver once it has hit him");
  // who takes the other way: crew mates together, the bigger lot on the first way, one time in four nobody
  {bool ok=true;int splits=0;Func<bool[],int> count=o=>{int n=0;foreach(bool x in o)if(x)n++;return n;};
   for(int i=0;i<100;i++){float u=i/100f;bool[] a=CitiesStreetRacing.RunRules.Split(new[]{3,3,0},u),b=CitiesStreetRacing.RunRules.Split(new[]{5,5},u),c=CitiesStreetRacing.RunRules.Split(new[]{0,0,0,0},u),d=CitiesStreetRacing.RunRules.Split(new[]{2,2,7,7},u),e=CitiesStreetRacing.RunRules.Split(new[]{1,1,1,0},u),f=CitiesStreetRacing.RunRules.Split(new[]{0,0},u),g=CitiesStreetRacing.RunRules.Split(new[]{4},u);
    ok&=a[0]==a[1]&&count(a)<=1&&count(b)==0&&count(c)<=1&&d[0]==d[1]&&d[2]==d[3]&&(count(d)==0||count(d)==2)&&e[0]==e[1]&&e[1]==e[2]&&count(e)<=1&&count(f)<=1&&count(g)==0;
    if(u<CitiesStreetRacing.RunRules.StayTogether)ok&=count(a)+count(c)+count(d)+count(e)+count(f)==0;else{ok&=count(a)==1&&a[2]&&count(c)==1&&count(d)==2&&count(e)==1&&e[3]&&count(f)==1;splits++;}}
   Require(ok&&splits==75&&CitiesStreetRacing.RunRules.Split(new[]{0,0,0},.3f)[0]&&CitiesStreetRacing.RunRules.Split(new[]{0,0,0},.99f)[2],"v17 split: crew mates stay together, a loner or the smaller lot peels off, one crew never parts, one time in four they all stay");}
  Require(CitiesStreetRacing.RunRules.Parted(0f,1500f,1500f,800f)&&CitiesStreetRacing.RunRules.Parted(590f,1500f,1500f,800f)&&!CitiesStreetRacing.RunRules.Parted(700f,1500f,1500f,800f)&&!CitiesStreetRacing.RunRules.Parted(0f,1500f,300f,800f)&&!CitiesStreetRacing.RunRules.Parted(0f,1500f,1500f,100f)&&CitiesStreetRacing.RunRules.ForkPenalty>1f
   &&CitiesStreetRacing.RunRules.SplitLine(new[]{"Viper"})=="They split up: Viper takes another way - the police have to divide."&&CitiesStreetRacing.RunRules.SplitLine(new[]{"Ace","Bo","Cy"})=="They split up: Ace, Bo and Cy take another way - the police have to divide."&&CitiesStreetRacing.RunRules.SplitLine(new string[0])=="",
   "v17 split: two ways out part when each has road of its own, they share little and end apart");
  // the hunted driver on a straight (2.8 km, 14 m wide): a unit kept 10 m behind and 2 m to its left; then nobody near
  {var p=new List<UnityEngine.Vector3>();var h=new List<float>();for(int i=0;i<700;i++){p.Add(new UnityEngine.Vector3(0f,0f,i*4f));h.Add(7f);}var k=CitiesStreetRacing.RaceCourse.FromCentre(p,h,false,1);
   var kc=CitiesStreetRacing.RacerRules.Defaults()[1];var rs=CitiesStreetRacing.RacerRules.Roll(kc,1,.5f,.5f,.5f,.5f);CitiesStreetRacing.RacerRules.Setup(rs,.5f,.5f,.5f,.5f);var setup=CitiesStreetRacing.CarSetup.Roll(rs,new UnityEngine.Vector3(1.85f,1.45f,4.6f),0f,0f,()=>.5f);float dt=CitiesStreetRacing.CarPhysics.StepSeconds/CitiesStreetRacing.CarPhysics.SubSteps;
   // counts: flee, ease, charge, covers to the unit's side, boosts, the most nitro wanted x10, pushing on
   Func<bool,bool,int[]> drive=(hunted,chased)=>{var st=new CitiesStreetRacing.CarState();var d=new CitiesStreetRacing.DriverState();st.Hint=25;CitiesStreetRacing.CarPhysics.Place(setup,st,k,k.C[25],0f,28f,.5f);CitiesStreetRacing.RaceDriver.Prepare(d,setup,k,rs,.95f,7u);d.Id=5;d.Hunted=hunted;d.NitroTank=d.NitroCapacity;
    var obs=new List<CitiesStreetRacing.Obstacle>();int flee=0,ease=0,charge=0,cover=0,want=0,evade=0;float defend=d.DefendUntil;
    for(int step=0;step<60;step++){obs.Clear();if(chased)obs.Add(new CitiesStreetRacing.Obstacle{S=d.S-10f,Lat=d.Lat-2f,Along=st.U+.5f,Half=.95f,HalfLen=2.3f,Racer=true,Team=CitiesStreetRacing.RaceEngine.PoliceTeam,Id=900});
     float lat0=d.Lat;CitiesStreetRacing.RaceDriver.Plan(d,setup,st,k,obs);if(d.Mind!=null){if(d.Mind.Now==CitiesStreetRacing.RaceMind.Intent.Flee)flee++;if(d.Mind.Now==CitiesStreetRacing.RaceMind.Intent.Ease)ease++;if(d.Mind.Now==CitiesStreetRacing.RaceMind.Intent.Charge)charge++;}
     if(d.DefendUntil>defend){defend=d.DefendUntil;if(d.DefendLat<lat0-.5f)cover++;}want=Math.Max(want,(int)(d.NitroWant*10f));if(d.EvadeUntil>d.Clock)evade++;
     for(int i=0;i<CitiesStreetRacing.CarPhysics.SubSteps;i++){CitiesStreetRacing.RaceDriver.Control(d,setup,st,k,dt);CitiesStreetRacing.CarPhysics.Step(setup,st,k,dt);CitiesStreetRacing.RaceDriver.Walls(setup,st,k);}}
    return new[]{flee,ease,charge,cover,d.Boosts,want,evade};};
   int[] hu=drive(true,true),no=drive(false,true),alone=drive(true,false),easy=drive(false,false);
   Require(hu[0]>0&&hu[5]>=30&&hu[6]>0&&no[0]==0&&no[5]<30&&alone[0]==0&&easy[0]==0,"v17 hunted: a unit 10 m behind - it breaks away (flee "+hu[0]+" of 60 steps, nitro wanted x"+(hu[5]/10f).ToString("0.0")+", "+hu[4]+" boosts; a racer in a race: flee "+no[0]+", x"+(no[5]/10f).ToString("0.0")+", "+no[4]+" boosts)");
   Require(hu[3]>0&&no[3]==0,"v17 hunted: the side the unit comes up on is covered ("+hu[3]+" times; a racer in a race "+no[3]+")");
   Require(alone[1]==0&&alone[2]==0&&hu[1]==0&&easy[1]>0,"v17 hunted: no easing off when alone (0 steps; a racer alone in a race eases off for "+easy[1]+" of 60)");}
 }
 // v17 dents, stage 3: what a fold costs the car, the lights, the damage line, crashes with no racer in them.
 static void V17DentCostTests(){
  const int F=CitiesStreetRacing.CrumpleRules.Front,B=CitiesStreetRacing.CrumpleRules.Rear,L=CitiesStreetRacing.CrumpleRules.Left,R=CitiesStreetRacing.CrumpleRules.Right;
  Func<float,float,float,float,float[]> C=(n,t,l,r)=>{float[] c=new float[5];c[F]=n;c[B]=t;c[L]=l;c[R]=r;return c;};
  // where the car is folded: nothing for a whole car, never less for more fold, never past its limits, left and right alike
  {CitiesStreetRacing.CrumpleRules.Cost none=CitiesStreetRacing.CrumpleRules.Effects(new float[5]),light=CitiesStreetRacing.CrumpleRules.Effects(C(.14f,.19f,.07f,.07f));
   bool zero=!none.Any&&!light.Any&&none.Slow==0f&&light.Slow==0f&&CitiesStreetRacing.CrumpleRules.Why(none)==""&&CitiesStreetRacing.CrumpleRules.Why(light)=="";
   bool grows=true,bounded=true;CitiesStreetRacing.CrumpleRules.Cost last=none;for(int i=0;i<=70;i++){float x=i*.01f;CitiesStreetRacing.CrumpleRules.Cost c=CitiesStreetRacing.CrumpleRules.Effects(C(x,x,0f,x));
    grows&=c.Cooling>=last.Cooling&&c.Drag>=last.Drag&&c.Slow>=last.Slow&&c.Power>=last.Power&&c.Pull>=last.Pull&&(c.NoNitro||!last.NoNitro);bounded&=c.Cooling<=.7f&&c.Drag<=.2f&&c.Slow<=.06f&&c.Power<=.2f&&c.Pull<=.01f&&c.Pull>=0f;last=c;}
   CitiesStreetRacing.CrumpleRules.Cost most=CitiesStreetRacing.CrumpleRules.Effects(C(.55f,.55f,0f,.24f));bool full=Math.Abs(most.Cooling-.7f)<1e-5f&&Math.Abs(most.Drag-.2f)<1e-5f&&Math.Abs(most.Slow-.06f)<1e-5f&&Math.Abs(most.Power-.2f)<1e-5f&&Math.Abs(most.Pull-.01f)<1e-5f&&most.NoNitro;
   bool sides=true;foreach(float s in new[]{.09f,.12f,.2f,.24f}){float l=CitiesStreetRacing.CrumpleRules.Effects(C(0f,0f,s,0f)).Pull,r=CitiesStreetRacing.CrumpleRules.Effects(C(0f,0f,0f,s)).Pull;sides&=l<0f&&r>0f&&Math.Abs(l+r)<1e-7f&&CitiesStreetRacing.CrumpleRules.Effects(C(0f,0f,s,s)).Pull==0f;}
   bool nitro=!CitiesStreetRacing.CrumpleRules.Effects(C(0f,.29f,0f,0f)).NoNitro&&CitiesStreetRacing.CrumpleRules.Effects(C(0f,.3f,0f,0f)).NoNitro&&!CitiesStreetRacing.CrumpleRules.Effects(C(.55f,0f,.24f,.24f)).NoNitro;
   // (a folded nose alone never boils the engine: at full throttle it still loses more heat a step than the fold adds - RaceDriver.Boost cools .035 a step)
   bool cool=most.Cooling*(.012f+.03f)<.035f;
   Require(zero&&grows&&bounded&&full&&sides&&nitro&&cool,"v17 where a car is folded costs it: nothing for a whole or lightly dented car, never less for more fold, never more than 0.7 of a cracked radiator's heat, a fifth more drag, 6% of the top speed, 0.2 of an engine's damage and 0.01 rad of pull - left and right alike, the other way; the nitro goes at 30 cm of tail");
   Require(CitiesStreetRacing.CrumpleRules.Why(CitiesStreetRacing.CrumpleRules.Effects(C(.3f,0f,0f,0f)))=="running hot, dragging"&&CitiesStreetRacing.CrumpleRules.Why(CitiesStreetRacing.CrumpleRules.Effects(C(0f,0f,.24f,0f)))=="pulling left"&&CitiesStreetRacing.CrumpleRules.Why(CitiesStreetRacing.CrumpleRules.Effects(C(0f,0f,0f,.2f)))=="pulling right"&&CitiesStreetRacing.CrumpleRules.Why(CitiesStreetRacing.CrumpleRules.Effects(C(0f,.5f,0f,0f)))=="nitro gone, down on power"&&CitiesStreetRacing.CrumpleRules.Why(most)=="running hot, dragging, pulling right, nitro gone, down on power",
    "v17 the panel says what a fold costs: a nose 'running hot, dragging', a side 'pulling left', a tail 'nitro gone, down on power'");}
  // ... put on the car: the worse of the fold and the part, never both
  {CitiesStreetRacing.CarSetup c=new CitiesStreetRacing.CarSetup();CitiesStreetRacing.CarState st=new CitiesStreetRacing.CarState();CitiesStreetRacing.DriverState d=new CitiesStreetRacing.DriverState();c.CdA0=1f;
   Action<float> fresh=aero=>{c.CdA=c.CdA0*(1f+.18f*aero);d.Heat=0f;d.EngineDmg=0f;d.NitroTank=3f;d.NitroOn=true;st.Toe[0]=st.Toe[1]=0f;st.Throttle=1f;st.TopFactor=1f;d.Health=1f;};
   fresh(0f);CitiesStreetRacing.RaceEngine.Folded(new float[5],0f,0f,d,c,st);CitiesStreetRacing.RaceEngine.FoldedTop(new float[5],d,st);bool whole=d.Heat==0f&&c.CdA==1f&&d.EngineDmg==0f&&d.NitroTank==3f&&d.NitroOn&&st.Toe[0]==0f&&st.Toe[1]==0f&&st.TopFactor==1f;
   float[] all=C(.55f,.55f,0f,.24f);fresh(0f);CitiesStreetRacing.RaceEngine.Folded(all,0f,0f,d,c,st);CitiesStreetRacing.RaceEngine.FoldedTop(all,d,st);
   bool put=Math.Abs(d.Heat-.7f*.042f)<1e-5f&&Math.Abs(c.CdA-1.2f)<1e-5f&&Math.Abs(d.EngineDmg-.2f)<1e-5f&&d.NitroTank==0f&&!d.NitroOn&&st.Toe[0]==0f&&Math.Abs(st.Toe[1]-.01f)<1e-6f&&Math.Abs(st.TopFactor-.94f)<1e-5f;
   // parts hurt worse than the fold: nothing is added to them (radiator 0.9, aero all gone - not quite: its 18% is under the fold's 20%, an engine at half, that wheel bent the other way already, health that has cut the top speed more)
   fresh(1f);d.EngineDmg=.5f;st.Toe[1]=-.018f;d.Health=.1f;CitiesStreetRacing.RaceEngine.Folded(all,.9f,1f,d,c,st);st.TopFactor=.85f;CitiesStreetRacing.RaceEngine.FoldedTop(all,d,st);
   bool worse=d.Heat==0f&&Math.Abs(c.CdA-1.2f)<1e-5f&&d.EngineDmg==.5f&&st.Toe[1]==-.018f&&st.TopFactor==.85f;
   // between: a radiator at 0.3 under a fold worth 0.7 - 0.7 in all, not 1; health that has cut the top speed by 2.5% - 6% in all
   fresh(0f);d.Health=.35f;CitiesStreetRacing.RaceEngine.Folded(all,.3f,0f,d,c,st);float added=d.Heat;st.TopFactor=.975f;CitiesStreetRacing.RaceEngine.FoldedTop(all,d,st);
   bool between=Math.Abs(added-.4f*.042f)<1e-5f&&Math.Abs(st.TopFactor-.94f)<1e-5f;
   fresh(0f);float[] left=C(0f,0f,.24f,0f);CitiesStreetRacing.RaceEngine.Folded(left,0f,0f,d,c,st);bool pullsLeft=Math.Abs(st.Toe[0]+.01f)<1e-6f&&st.Toe[1]==0f&&d.NitroTank==3f;
   Require(whole&&put&&worse&&between&&pullsLeft,"v17 a fold's costs on the car: a whole car untouched; all folded - heat "+(.7f*.042f).ToString("0.000")+" a step at full throttle, drag x1.2, top speed x0.94, engine 0.2, the nitro gone, the front wheel on the caved-in side toed that way; a part hurt worse than the fold counts alone, never both");}
  {bool limp=!CitiesStreetRacing.CrumpleRules.Limps(100f,false,false)&&!CitiesStreetRacing.CrumpleRules.Limps(30f,false,false)&&CitiesStreetRacing.CrumpleRules.Limps(29f,false,false)&&CitiesStreetRacing.CrumpleRules.Limps(100f,true,false)&&CitiesStreetRacing.CrumpleRules.Limps(100f,false,true);
   bool blink=true;for(uint f=5u;f<400u;f+=16u)foreach(ushort id in new ushort[]{5,21,40005}){bool on=CitiesStreetRacing.CrumpleRules.Blink(f,id);blink&=on!=CitiesStreetRacing.CrumpleRules.Blink(f+16u,id)&&on==CitiesStreetRacing.CrumpleRules.Blink(f+32u,id);}
   Require(limp&&blink,"v17 hazard lights: a car on a rim, under 30 health or retired limps - its blinkers go on one step and off the next, as the game's own do");}
  // the one place speeds are turned into m/s for a dent: the game's frames (m a step) and the crash physics (3 times that)
  {float step=CitiesStreetRacing.CarPhysics.StepSeconds,inF=CitiesStreetRacing.CrumpleRules.InFrames,inC=CitiesStreetRacing.CrumpleRules.InCrash;
   bool units=inF==step&&Math.Abs(inC-1.728f)<1e-6f&&Math.Abs(CitiesStreetRacing.CrumpleRules.Met(.576f,inF)-1f)<1e-6f&&Math.Abs(CitiesStreetRacing.CrumpleRules.Met(1.728f,inC)-1f)<1e-6f&&Math.Abs(CitiesStreetRacing.CrumpleRules.Met(4.2f,inF)-CitiesStreetRacing.CrumpleRules.Met(12.6f,inC))<1e-5f;
   // a car at 36 km/h (10 m/s: 5.76 m a step, 17.28 in the crash physics) into one as heavy: 7 m/s each, a dent of 13.5 cm; into the road or a wall: all of it
   float even=CitiesStreetRacing.CrumpleRules.Met(5.76f,inF,1500f,1500f),crash=CitiesStreetRacing.CrumpleRules.Met(17.28f,inC,1500f,1500f),wall=CitiesStreetRacing.CrumpleRules.Met(17.28f,inC,1500f,0f),small=CitiesStreetRacing.CrumpleRules.Met(17.28f,inC,1000f,3000f),big=CitiesStreetRacing.CrumpleRules.Met(17.28f,inC,3000f,1000f);
   bool share=Math.Abs(even-7f)<1e-4f&&Math.Abs(crash-7f)<1e-4f&&Math.Abs(wall-10f)<1e-4f&&Math.Abs(CitiesStreetRacing.CrumpleRules.Depth(even,1f)-.1352f)<1e-4f&&small>even&&even>big&&Math.Abs(small-10.5f)<1e-4f&&Math.Abs(big-3.5f)<1e-4f&&CitiesStreetRacing.CrumpleRules.Met(0f,inC,1500f,1500f)==0f;
   Require(units&&share,"v17 how fast two cars met, in m/s for the dent: 0.576 m a step and 1.728 in the crash physics are both 1 m/s; two cars as heavy at 36 km/h take 7 m/s each (a "+(CitiesStreetRacing.CrumpleRules.Depth(even,1f)*100f).ToString("0.0")+" cm dent), a light one against a heavy one "+small.ToString("0.0")+" against "+big.ToString("0.0")+", the road all 10");}
  {bool grit=CitiesStreetRacing.CrumpleRules.Grit(0f)==0&&CitiesStreetRacing.CrumpleRules.Grit(3f)==0&&CitiesStreetRacing.CrumpleRules.Grit(3.1f)==3&&CitiesStreetRacing.CrumpleRules.Grit(12f)==8&&CitiesStreetRacing.CrumpleRules.Grit(500f)==10&&CitiesStreetRacing.CrumpleRules.Grit(float.NaN)==0&&CitiesStreetRacing.CrumpleRules.Grit(-9f)==0;
   bool ground=CitiesStreetRacing.CrumpleRules.Ground(3f)==0f&&CitiesStreetRacing.CrumpleRules.Ground(float.NaN)==0f;float lastG=0f,lastD=0f;int lastS=0;for(int i=31;i<=400;i++){float s=i*.1f,g=CitiesStreetRacing.CrumpleRules.Ground(s),dep=CitiesStreetRacing.CrumpleRules.Depth(g,1f);int n=CitiesStreetRacing.CrumpleRules.Grit(s);
    ground&=g>CitiesStreetRacing.CrumpleRules.Free&&g>=lastG&&dep>=lastD&&dep>.0099f&&dep<.0391f&&n>=lastS&&n>=3&&n<=10;lastG=g;lastD=dep;lastS=n;}
   Require(grit&&ground,"v17 a wreck sliding on its roof or side: sparks from 3 m/s (3 to 10 a burst, more the faster), the panel ground in 1 to 4 cm a rub ("+(CitiesStreetRacing.CrumpleRules.Depth(CitiesStreetRacing.CrumpleRules.Ground(3.1f),1f)*100f).ToString("0.0")+" to "+(lastD*100f).ToString("0.0")+" cm) - nothing slower, nothing from bad numbers");}
  // the damage in a line
  {int W=CitiesStreetRacing.CrumpleRules.Wing,BL=CitiesStreetRacing.CrumpleRules.Blower,SF=CitiesStreetRacing.CrumpleRules.SplitFront,SR=CitiesStreetRacing.CrumpleRules.SplitRear,SK=CitiesStreetRacing.CrumpleRules.Skirts,EX=CitiesStreetRacing.CrumpleRules.Exhaust,SP=CitiesStreetRacing.CrumpleRules.Splitter;
   bool none=CitiesStreetRacing.CrumpleRules.Line(new float[5],0,false,0,0,0)==""&&CitiesStreetRacing.CrumpleRules.Line(null,0,false,0,0,0)==""&&CitiesStreetRacing.CrumpleRules.Line(C(.03f,.03f,.03f,.03f),0,true,0,0,0)=="";
   bool nose=CitiesStreetRacing.CrumpleRules.Line(C(.3f,0f,0f,0f),0,false,0,0,0)=="nose crumpled";
   string whole=CitiesStreetRacing.CrumpleRules.Line(C(.3f,0f,.08f,0f),W|SF,false,2,0,5),rim=CitiesStreetRacing.CrumpleRules.Line(new float[5],0,false,2,1,1),three=CitiesStreetRacing.CrumpleRules.Line(null,W|BL|EX,true,0,0,0),every=CitiesStreetRacing.CrumpleRules.Line(C(.3f,.3f,.2f,.2f),W|BL|SP|SF|SR|SK|EX,false,4,4,0);
   Require(none&&nose&&whole=="nose crumpled, left side dented, lost wing and splitter, 2 flat tyres, 5 hits"&&rim=="a wheel on its rim, 1 flat tyre, 1 hit"&&three=="lost wing, scoop and exhaust"&&every=="nose, tail, left side, right side crumpled, lost wing, blower, splitter, diffuser, skirts and exhaust, 4 wheels on their rims"&&CitiesStreetRacing.CrumpleRules.Line(null,0,false,0,0,3)=="3 hits",
    "v17 a car's damage in a line: nothing for a car without a mark; '"+whole+"'; '"+rim+"'");}
 }
 // v16 a chase run's way out laid on while the cars drive: the car keeps its place, its state and a sound plan.
 static void V16Reroute(){
  var asm=typeof(CitiesStreetRacing.RaceCourse).Assembly;Type ec=asm.GetType("CitiesStreetRacing.EngineCar",true),re=asm.GetType("CitiesStreetRacing.RaceEngine",true);var any=BindingFlags.Instance|BindingFlags.Static|BindingFlags.Public|BindingFlags.NonPublic;
  Func<int,int,CitiesStreetRacing.RaceCourse> road=(a,b)=>{var p=new List<UnityEngine.Vector3>();var h=new List<float>();for(int i=a;i<b;i++){float z=i*4f;p.Add(new UnityEngine.Vector3(60f*(float)Math.Sin(z/140f),0f,z));h.Add(6f);}return CitiesStreetRacing.RaceCourse.FromCentre(p,h,false,1);};
  var old=road(0,600);var nk=road(150,1200);float cut=old.S[150];
  var kc=CitiesStreetRacing.RacerRules.Defaults()[1];var rs=CitiesStreetRacing.RacerRules.Roll(kc,1,.5f,.5f,.5f,.5f);CitiesStreetRacing.RacerRules.Setup(rs,.5f,.5f,.5f,.5f);var setup=CitiesStreetRacing.CarSetup.Roll(rs,new UnityEngine.Vector3(1.85f,1.45f,4.6f),0f,0f,()=>.5f);
  Func<int,bool,object> make=(at,police)=>{object e=Activator.CreateInstance(ec,true);ec.GetField("Course",any).SetValue(e,old);ec.GetField("Main",any).SetValue(e,old);ec.GetField("Setup",any).SetValue(e,setup);var st=(CitiesStreetRacing.CarState)ec.GetField("State",any).GetValue(e);var d=(CitiesStreetRacing.DriverState)ec.GetField("Driver",any).GetValue(e);
   st.Hint=at;CitiesStreetRacing.CarPhysics.Place(setup,st,old,old.C[at]+old.R[at]*1.5f,(float)Math.Atan2(old.D[at].x,old.D[at].z),30f,.5f);CitiesStreetRacing.RaceDriver.Prepare(d,setup,old,rs,.95f,5u);float s,lat,frac;int h=at;old.Project(st.Pos,ref h,out s,out lat,out frac);d.S=d.ProgressS=s;d.Lat=lat;ec.GetField("Health",any).SetValue(e,61f);ec.GetField("Police",any).SetValue(e,police);if(police)ec.GetField("Chased",any).SetValue(e,old);return e;};
  object racer=make(500,false),unit=make(480,true),way=make(20,true);var own=road(0,300);ec.GetField("Course",any).SetValue(way,own);ec.GetField("KShift",any).SetValue(way,-900f);
  var list=new AnyFew(re.GetField("active",any).GetValue(null));list.Add(racer);list.Add(unit);list.Add(way);
  try{var d=(CitiesStreetRacing.DriverState)ec.GetField("Driver",any).GetValue(racer);var st=(CitiesStreetRacing.CarState)ec.GetField("State",any).GetValue(racer);UnityEngine.Vector3 was=st.Pos;float s0=d.S,l0=d.Lat,left0=old.S[old.Count-1]-s0;
   int n=(int)re.GetMethod("Reroute",any).Invoke(null,new object[]{old,nk,cut,null});float left1=nk.S[nk.Count-1]-d.S;
   Require(n==2&&ec.GetField("Course",any).GetValue(racer)==(object)nk&&ec.GetField("Chased",any).GetValue(unit)==(object)nk,"v16 reroute: racer and unit moved to the longer course");
   Require(Math.Abs(d.S-(s0-cut))<3f&&Math.Abs(d.Lat-l0)<.3f&&(st.Pos-was).magnitude<1e-4f&&Math.Abs(st.U-30f)<1e-4f&&(float)ec.GetField("Health",any).GetValue(racer)==61f,"v16 reroute: same place, speed and damage (off by "+(d.S-(s0-cut)).ToString("0.00")+" m along, "+(d.Lat-l0).ToString("0.00")+" m across)");
   Require(left1>left0+2000f&&d.Profile.Length==nk.Count&&d.Profile[st.Hint]>10f,"v16 reroute: "+left0.ToString("0")+" m left before, "+left1.ToString("0")+" m after, a plan for all of it");
   Require(ec.GetField("Course",any).GetValue(way)==(object)own&&Math.Abs((float)ec.GetField("KShift",any).GetValue(way)-(-900f+cut))<.01f,"v16 reroute: a unit on its own way in keeps it, its target's distance changed");
   // (v17) the unit's new plan brakes to a stop at the end of the longer course, as the plan it was taken on with did
   {var du=(CitiesStreetRacing.DriverState)ec.GetField("Driver",any).GetValue(unit);int z=nk.Count-1;Require(du.Profile.Length==nk.Count&&du.Profile[z]<.01f&&du.Profile[z-8]<d.Profile[z-8]-5f&&d.Profile[z]>10f,"v17 reroute: the unit's plan stops at the end of the longer course ("+du.Profile[z-8].ToString("0")+" m/s 32 m before it, the racer's "+d.Profile[z-8].ToString("0")+")");}
   // (v17) a run splitting up: two racers and the units after them on the one course, each lot moved to its own way out
   // with `only` - whoever is not named stays exactly as it was
   {var pb=new List<UnityEngine.Vector3>();var hb=new List<float>();for(int i=150;i<650;i++){float z=i*4f;pb.Add(new UnityEngine.Vector3(60f*(float)Math.Sin(z/140f),0f,z));hb.Add(6f);}
    {UnityEngine.Vector3 at=pb[pb.Count-1],dir=(at-pb[pb.Count-2]).normalized;float a0=(float)Math.Atan2(dir.x,dir.z);for(int j=1;j<=400;j++){float a=a0+Math.Min(1.2f,j*.012f);at+=new UnityEngine.Vector3((float)Math.Sin(a),0f,(float)Math.Cos(a))*4f;pb.Add(at);hb.Add(6f);}}
    var other=CitiesStreetRacing.RaceCourse.FromCentre(pb,hb,false,1);
    Func<int,bool,int,int,object> car=(at,police,id,suspect)=>{object e=make(at,police);ec.GetField("Id",any).SetValue(e,(ushort)id);ec.GetField("Suspect",any).SetValue(e,(ushort)suspect);list.Add(e);return e;};
    object r1=car(500,false,101,0),r2=car(470,false,102,0),u1=car(480,true,201,101),u2=car(450,true,202,102),w2=car(20,true,203,102);ec.GetField("Course",any).SetValue(w2,own);ec.GetField("KShift",any).SetValue(w2,-900f);
    Func<object,string,object> get=(e,f)=>ec.GetField(f,any).GetValue(e);Func<object,CitiesStreetRacing.DriverState> drv=e=>(CitiesStreetRacing.DriverState)get(e,"Driver");Func<object,CitiesStreetRacing.CarState> sta=e=>(CitiesStreetRacing.CarState)get(e,"State");
    float s2=drv(r2).S,su2=drv(u2).S;UnityEngine.Vector3 was2=sta(r2).Pos;
    int n1=(int)re.GetMethod("Reroute",any).Invoke(null,new object[]{old,nk,cut,new HashSet<ushort>{101}});
    Require(n1==2&&get(r1,"Course")==(object)nk&&get(u1,"Course")==(object)nk&&get(u1,"Chased")==(object)nk&&get(r2,"Course")==(object)old&&get(u2,"Course")==(object)old&&get(u2,"Chased")==(object)old&&get(w2,"Chased")==(object)old&&(float)get(w2,"KShift")==-900f&&drv(r2).S==s2&&drv(u2).S==su2&&drv(r2).Profile.Length==old.Count,
     "v17 reroute with only: the first racer and its unit on the first way, the second racer and its units untouched");
    int n2=(int)re.GetMethod("Reroute",any).Invoke(null,new object[]{old,other,cut,new HashSet<ushort>{102}});
    Require(n2==2&&get(r2,"Course")==(object)other&&get(u2,"Course")==(object)other&&get(u2,"Chased")==(object)other&&get(w2,"Chased")==(object)other&&get(w2,"Course")==(object)own&&Math.Abs((float)get(w2,"KShift")-(-900f+cut))<.01f&&get(r1,"Course")==(object)nk&&get(u1,"Chased")==(object)nk,
     "v17 reroute with only: the second racer and its units on the other way (the one on its own way in: its target's course and distances), the first lot still on theirs");
    Require(Math.Abs(drv(r2).S-(s2-cut))<3f&&(sta(r2).Pos-was2).magnitude<1e-4f&&Math.Abs(sta(r2).U-30f)<1e-4f&&(float)get(r2,"Health")==61f&&drv(r2).Profile.Length==other.Count&&drv(u2).Profile[other.Count-1]<.01f&&other.S[other.Count-1]-drv(r2).S>1500f,
     "v17 reroute with only: same place, speed and damage on the other way, a plan for all of it ("+(other.S[other.Count-1]-drv(r2).S).ToString("0")+" m left)");}
  }finally{list.Clear();}
 }
 static void V9Tests(){
  var rnd=new System.Random(23);Func<float> u=()=>(float)rnd.NextDouble();
  Func<int,CitiesStreetRacing.CarSetup> car=cls=>{var kc=CitiesStreetRacing.RacerRules.Defaults()[cls];var rs=CitiesStreetRacing.RacerRules.Roll(kc,cls,u(),u(),u(),u());CitiesStreetRacing.RacerRules.Setup(rs,u(),u(),u(),u());return CitiesStreetRacing.CarSetup.Roll(rs,new UnityEngine.Vector3(1.85f,1.45f,4.6f),0f,0f,u);};
  float dt=CitiesStreetRacing.CarPhysics.StepSeconds/CitiesStreetRacing.CarPhysics.SubSteps;var none=new List<CitiesStreetRacing.Obstacle>();
  Func<IList<UnityEngine.Vector3>,float,CitiesStreetRacing.RaceCourse> build=(pts,half)=>{var hs=new List<float>();for(int i=0;i<pts.Count;i++)hs.Add(half);return CitiesStreetRacing.RaceCourse.FromCentre(pts,hs,false,1);};
  // a course that passes under its own bridge: north along the ground through (0,0), round and up, then west 10 m up over it
  {var p=new List<UnityEngine.Vector3>();for(int i=0;i<=50;i++)p.Add(new UnityEngine.Vector3(0,0,-100+i*4f));
   for(int i=1;i<=47;i++){float a=(float)Math.PI*(1f-i/47f);p.Add(new UnityEngine.Vector3(60f+60f*(float)Math.Cos(a),5f*i/47f,100f+60f*(float)Math.Sin(a)));}
   for(int i=1;i<=15;i++)p.Add(new UnityEngine.Vector3(120f,5f+2f*i/15f,100f-i*4f));
   for(int i=1;i<=16;i++){float a=-(float)Math.PI*.5f*i/16f;p.Add(new UnityEngine.Vector3(80f+40f*(float)Math.Cos(a),7f+3f*i/16f,40f+40f*(float)Math.Sin(a)));}
   for(int i=1;i<=45;i++)p.Add(new UnityEngine.Vector3(80f-i*4f,10f,0f));
   var k=build(p,5f);k.SetCheckpoints(new List<UnityEngine.Vector3>{new UnityEngine.Vector3(0,10,0)},40f);float onBridge=k.Checkpoints[0];k.SetCheckpoints(new List<UnityEngine.Vector3>{new UnityEngine.Vector3(0,0,0)},40f);float under=k.Checkpoints[0];
   Require(onBridge>300f&&under<120f,"checkpoints: one on a bridge counts on the bridge ("+onBridge.ToString("0")+" m along), one under it on the road below ("+under.ToString("0")+" m) - the course crosses both");}
  // across the line: rolls on, pulls over to the kerb, stops before the run-off ends
  {var p=new List<UnityEngine.Vector3>();for(int i=0;i<150;i++)p.Add(new UnityEngine.Vector3(0,0,i*4f));var k=build(p,6f);var c=car(1);var st=new CitiesStreetRacing.CarState();var d=new CitiesStreetRacing.DriverState();st.Hint=25;
   CitiesStreetRacing.CarPhysics.Place(c,st,k,k.C[25],0f,25f);CitiesStreetRacing.RaceDriver.Prepare(d,c,k,null,.95f);d.Finished=true;
   for(int step=0;step<40;step++){CitiesStreetRacing.RaceDriver.Plan(d,c,st,k,none);for(int i=0;i<CitiesStreetRacing.CarPhysics.SubSteps;i++){CitiesStreetRacing.RaceDriver.Control(d,c,st,k,dt);CitiesStreetRacing.CarPhysics.Step(c,st,k,dt);CitiesStreetRacing.RaceDriver.Walls(c,st,k);}}
   float past=d.S-d.FinishS;Require(past>=CitiesStreetRacing.RaceDriver.RunOut&&st.U<.5f&&d.Lat>2f&&d.S<k.S[k.Count-1],"finish: a finisher rolls on past the line ("+past.ToString("0")+" m), pulls over to the kerb ("+d.Lat.ToString("0.0")+" m off the centre) and stops on the road");}
  // spun round to face back up a 7 m road: it turns round (over the verge) and drives on
  {var p=new List<UnityEngine.Vector3>();for(int i=0;i<150;i++)p.Add(new UnityEngine.Vector3(0,0,i*4f));var k=build(p,3.2f);var c=car(2);var st=new CitiesStreetRacing.CarState();var d=new CitiesStreetRacing.DriverState();st.Hint=25;
   CitiesStreetRacing.CarPhysics.Place(c,st,k,k.C[25],(float)Math.PI,0f);CitiesStreetRacing.RaceDriver.Prepare(d,c,k,null,.95f);float t=0f;
   for(int step=0;step<70&&d.S<k.S[25]+40f;step++){CitiesStreetRacing.RaceDriver.Plan(d,c,st,k,none);if(Environment.GetEnvironmentVariable("SR_VTRACE")=="1")Console.WriteLine(string.Format("  turn {0,3} s {1,6:F1} lat {2,5:F2} u {3,5:F2} yaw {4,5:F0} dir {5} rev {6:F1} fwd {7:F1} esc {8:F1} wheels {9}{10}{11}{12} thr {13:F2} brk {14:F2} gear {15} rv {16} stuck {17:F1} {18}",step,d.S,d.Lat,st.U,UnityEngine.Mathf.Atan2(UnityEngine.Vector3.Dot(st.Fw,k.R[st.Hint]),UnityEngine.Vector3.Dot(st.Fw,k.D[st.Hint]))*57.3f,d.TurnDir,d.Reversing,d.TurnFwd,d.Escape,st.Wheel[0],st.Wheel[1],st.Wheel[2],st.Wheel[3],st.Throttle,st.Brake,st.Gear,st.Reverse,d.Stuck,c.Describe()));for(int i=0;i<CitiesStreetRacing.CarPhysics.SubSteps;i++){CitiesStreetRacing.RaceDriver.Control(d,c,st,k,dt);CitiesStreetRacing.CarPhysics.Step(c,st,k,dt);CitiesStreetRacing.RaceDriver.Walls(c,st,k,d.Escape>0f?CitiesStreetRacing.RaceDriver.EscapeRoom:0f);}t+=CitiesStreetRacing.CarPhysics.StepSeconds;}
   Require(d.S>=k.S[25]+40f&&t<25f,"turning round: a car facing back up a 7 m road turns round and is 40 m on in "+t.ToString("0.0")+" s");}
  // down an 8% hill the car runs past its top speed (no brakes for that); hills off, it holds it
  {var p=new List<UnityEngine.Vector3>();for(int i=0;i<300;i++)p.Add(new UnityEngine.Vector3(0,-.08f*i*4f,i*4f));var k=build(p,6f);float[] top=new float[2],v=new float[2];
   for(int run=0;run<2;run++){CitiesStreetRacing.CarPhysics.Hills=run==0?1f:0f;var c=car(0);var st=new CitiesStreetRacing.CarState();var d=new CitiesStreetRacing.DriverState();st.Hint=5;CitiesStreetRacing.CarPhysics.Place(c,st,k,k.C[5],0f,c.Vtop*.98f);CitiesStreetRacing.RaceDriver.Prepare(d,c,k,null,.95f);
    for(int step=0;step<26;step++){CitiesStreetRacing.RaceDriver.Plan(d,c,st,k,none);CitiesStreetRacing.RaceDriver.Boost(d,st);for(int i=0;i<CitiesStreetRacing.CarPhysics.SubSteps;i++){CitiesStreetRacing.RaceDriver.Control(d,c,st,k,dt);CitiesStreetRacing.CarPhysics.Step(c,st,k,dt);}}
    top[run]=c.Vtop;v[run]=st.U;}
   CitiesStreetRacing.CarPhysics.Hills=1f;
   Require(v[0]>top[0]*1.08f&&v[1]<top[1]*1.02f,"hills: down an 8% hill a car runs past its top speed ("+(v[0]*3.6f).ToString("0")+" km/h, top "+(top[0]*3.6f).ToString("0")+"); with hills off it holds it ("+(v[1]*3.6f).ToString("0")+" km/h)");}
  // handling freedom: loose moments at speed in a long fast bend, none with it off
  {var p=new List<UnityEngine.Vector3>();for(int i=0;i<160;i++){float a=i*4f/100f;p.Add(new UnityEngine.Vector3(100f*(float)Math.Sin(a),0,100f*(1f-(float)Math.Cos(a))));}var k=build(p,7f);int[] m=new int[2];
   for(int run=0;run<12;run++){CitiesStreetRacing.RaceDriver.Freedom=run%2==0?0f:2f;var c=car(run/2%4);var st=new CitiesStreetRacing.CarState();var d=new CitiesStreetRacing.DriverState();st.Hint=1;CitiesStreetRacing.CarPhysics.Place(c,st,k,k.C[1],(float)Math.Atan2(k.D[1].x,k.D[1].z),20f);CitiesStreetRacing.RaceDriver.Prepare(d,c,k,null,.95f,77u+(uint)run);
    for(int step=0;step<60&&d.S<k.S[k.Count-30];step++){CitiesStreetRacing.RaceDriver.Plan(d,c,st,k,none);CitiesStreetRacing.RaceDriver.Boost(d,st);for(int i=0;i<CitiesStreetRacing.CarPhysics.SubSteps;i++){CitiesStreetRacing.RaceDriver.Control(d,c,st,k,dt);CitiesStreetRacing.CarPhysics.Step(c,st,k,dt);CitiesStreetRacing.RaceDriver.Walls(c,st,k);}}
    m[run%2]+=d.Moments;}
   CitiesStreetRacing.RaceDriver.Freedom=1f;
   Require(m[0]==0&&m[1]>0,"handling freedom: six cars in a fast bend: loose moments at freedom 2 ("+m[1]+"), none at 0");}
  // body kits: about the share asked for have one, every part turns up, the same car always gets the same kit
  {int kitted=0,wings=0,blowers=0,wheels=0,splitters=0,skirts=0;for(int i=0;i<2000;i++){var p=CitiesStreetRacing.RacerKits.PartsFor(i*31+7,60);if(p==CitiesStreetRacing.RacerKits.Part.None)continue;kitted++;
    if((p&CitiesStreetRacing.RacerKits.Part.Wing)!=0)wings++;if((p&CitiesStreetRacing.RacerKits.Part.Blower)!=0)blowers++;if((p&CitiesStreetRacing.RacerKits.Part.Wheels)!=0)wheels++;if((p&CitiesStreetRacing.RacerKits.Part.Splitter)!=0)splitters++;if((p&CitiesStreetRacing.RacerKits.Part.Skirts)!=0)skirts++;}
   bool same=CitiesStreetRacing.RacerKits.PartsFor(4242,60)==CitiesStreetRacing.RacerKits.PartsFor(4242,60);
   Require(kitted>1050&&kitted<1350&&wings>kitted/2&&blowers>kitted/12&&blowers<kitted/3&&wheels>kitted/5&&splitters>kitted/3&&skirts>kitted/3&&same&&CitiesStreetRacing.RacerKits.PartsFor(9,0)==CitiesStreetRacing.RacerKits.Part.None,
    "body kits: "+kitted+" of 2000 racers at 60% (wings "+wings+", superchargers "+blowers+", big wheels "+wheels+", splitters "+splitters+", skirts "+skirts+"), the same car the same kit");}
  // differentials: street cars mostly open, exotics limited-slip, a drifter always gets one
  {int open=0,lsd=0;for(int i=0;i<40;i++){var a=car(0);var b=car(3);if(a.Diff<=1.01f)open++;if(b.Diff>2f)lsd++;}var dr=car(1);dr.Drive=CitiesStreetRacing.Drivetrain.Rear;CitiesStreetRacing.RaceDriver.Character(new CitiesStreetRacing.DriverState(),dr,CitiesStreetRacing.Persona.Drifter);
   Require(open>15&&lsd==40&&dr.Diff>=3f&&!dr.Traction,"differentials: street cars mostly open ("+open+" of 40), exotics limited-slip ("+lsd+" of 40), a drifter fits one");}
 }
 // v7 (2026-10-31): the ticker, the performance index, turbo lag, the handbrake, brake fade.
 static void V7Tests(){
  var rnd=new System.Random(11);Func<float> u=()=>(float)rnd.NextDouble();
  Func<int,CitiesStreetRacing.CarSetup> car=cls=>{var k=CitiesStreetRacing.RacerRules.Defaults()[cls];var s=CitiesStreetRacing.RacerRules.Roll(k,cls,u(),u(),u(),u());CitiesStreetRacing.RacerRules.Setup(s,u(),u(),u(),u());return CitiesStreetRacing.CarSetup.Roll(s,new UnityEngine.Vector3(1.85f,1.45f,4.6f),0f,0f,u);};
  bool lines=true;foreach(CitiesStreetRacing.NewsKind k in Enum.GetValues(typeof(CitiesStreetRacing.NewsKind))){string l=CitiesStreetRacing.RaceNews.Line(new CitiesStreetRacing.NewsItem{Kind=k,Value=3f,Text="x"});if(string.IsNullOrEmpty(l))lines=false;}
  Require(lines,"news: every kind has a ticker line");
  float street=0f,exotic=0f;int turbos=0;for(int i=0;i<40;i++){var a=car(0);var b=car(3);street+=a.Index();exotic+=b.Index();if(a.Turbo>0f)turbos++;if(b.Turbo>0f)turbos++;}street/=40f;exotic/=40f;
  Require(exotic>street+150f&&CitiesStreetRacing.CarSetup.ClassLetter(300)=="D"&&CitiesStreetRacing.CarSetup.ClassLetter(900)=="S"&&CitiesStreetRacing.CarSetup.ClassLetter(600)=="B","index: exotics rate well above street cars ("+street.ToString("0")+" vs "+exotic.ToString("0")+"), classes D to S");
  Require(turbos>8&&turbos<50,"turbo: on about a third of the cars ("+turbos+" of 80)");
  {var c=car(1);c.Turbo=.8f;var st=new CitiesStreetRacing.CarState();float b0=CitiesStreetRacing.CarPhysics.Boost(c,st);st.Spool=1f;float b1=CitiesStreetRacing.CarPhysics.Boost(c,st);c.Turbo=0f;float b2=CitiesStreetRacing.CarPhysics.Boost(c,st);
   Require(Math.Abs(b0-.62f)<.01f&&b1==1f&&b2==1f,"turbo: 62% of the power off boost, all of it on boost (and without a turbo)");}
  var straight=new List<UnityEngine.Vector3>();var halves=new List<float>();for(int i=0;i<400;i++){straight.Add(new UnityEngine.Vector3(0,0,i*4f));halves.Add(12f);}
  var road=CitiesStreetRacing.RaceCourse.FromCentre(straight,halves,false,1);float dt=CitiesStreetRacing.CarPhysics.StepSeconds/CitiesStreetRacing.CarPhysics.SubSteps;
  // the handbrake: turning in at 12 m/s, the rear wheels lock and the car swings round faster
  Func<bool,float[]> turn=pull=>{var c=car(2);c.Abs=true;var st=new CitiesStreetRacing.CarState();st.Hint=5;CitiesStreetRacing.CarPhysics.Place(c,st,road,road.C[5],0f,12f);
   for(int i=0;i<16;i++)CitiesStreetRacing.CarPhysics.Step(c,st,road,dt);float y0=st.Yaw;st.SteerCmd=.2f;st.Handbrake=pull;bool locked=false;
   for(int i=0;i<24;i++){CitiesStreetRacing.CarPhysics.Step(c,st,road,dt);if(st.Slide[2]&&st.Slide[3])locked=true;}return new[]{st.Yaw-y0,locked?1f:0f,st.U};};
  float[] plain=turn(false),pulled=turn(true);
  Require(pulled[0]>plain[0]*1.2f&&pulled[1]>0f /* (v13: 1.2 - the locked tyre now slides against its slip; was 1.25) */&&plain[1]==0f&&pulled[2]<plain[2],"handbrake: the rear wheels lock past the ABS and the car swings round faster ("+(pulled[0]*57.3f).ToString("0")+" vs "+(plain[0]*57.3f).ToString("0")+" deg in 0.4 s)");
  // brake fade: hot brakes stop a car in a longer distance
  Func<float,float> stop=heat=>{var c=car(1);var st=new CitiesStreetRacing.CarState();st.Hint=5;CitiesStreetRacing.CarPhysics.Place(c,st,road,road.C[5],0f,20f);st.BrakeHeat=heat;st.BrakeCmd=1f;float z0=st.Pos.z;int n=0;
   while(st.U>.5f&&n++<5000){CitiesStreetRacing.CarPhysics.Step(c,st,road,dt);st.BrakeHeat=Math.Max(st.BrakeHeat,heat);}return st.Pos.z-z0;};
  float cold=stop(0f),hot=stop(1f);
  Require(hot>cold*1.12f&&cold>5f,"brake fade: glowing brakes stop in a longer distance ("+cold.ToString("0.0")+" m cold, "+hot.ToString("0.0")+" m hot)");
 }
 // v7: the league's save (v2) comes back as it was written: crews, prize money, stages, achievements, streaks,
 // retirements, a route's top five, the Hall of Fame, all-time records.
 static void LeagueSave() {
  Type L = typeof(CitiesStreetRacing.League); BindingFlags any = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static;
  MethodInfo get = L.GetMethod("Get", any), write = L.GetMethod("Write", any), restore = L.GetMethod("Restore", any), clear = L.GetMethod("Clear", any);
  FieldInfo pending = L.GetField("Pending", any), records = L.GetField("records", any), hall = L.GetField("hall", any), feats = L.GetField("feats", any);
  clear.Invoke(null, null);
  var a = (CitiesStreetRacing.Profile)get.Invoke(null, new object[] { 1234u, (ushort)0 }); a.Rep = 900; a.Wins = 7; a.Crew = 3; a.Cash = 12345; a.Stage = 2; a.Achieve = 5; a.Streak = 2; a.LongestAir = 1.25f; a.Titles = 1;
  var b = (CitiesStreetRacing.Profile)get.Invoke(null, new object[] { 5678u, (ushort)0 }); b.Rep = 300; b.Retired = true; b.Crew = 0;
  var recs = (System.Collections.IDictionary)records.GetValue(null); var t = new CitiesStreetRacing.TrackRecord { Track = 9, Route = "Loop", Race = 61.5f, Laps = 2, TopLaps = 2 };
  t.Top.Add(new CitiesStreetRacing.Board { Name = "A", Car = "Car A", Time = 61.5f }); t.Top.Add(new CitiesStreetRacing.Board { Name = "B", Car = "Car B", Time = 63f }); recs[9] = t;
  ((System.Collections.IList)hall.GetValue(null)).Add(new CitiesStreetRacing.Legend { Name = "Old Legend", Wins = 12, Titles = 2, Races = 40, Rep = 2000, Crew = "Neon Kings" });
  var f = (CitiesStreetRacing.Feat[])feats.GetValue(null); f[0].Value = 91f; f[0].Name = "A"; f[4].Value = 9.87f; f[4].Name = "B";
  byte[] bytes = (byte[])write.Invoke(null, null); clear.Invoke(null, null); pending.SetValue(null, bytes); restore.Invoke(null, null);
  CitiesStreetRacing.Profile[] list = CitiesStreetRacing.League.Blacklist; CitiesStreetRacing.Profile ra = list.Length > 0 ? list[0] : null;
  Require(ra != null && ra.Key == 1234u && ra.Crew == 3 && ra.Cash == 12345 && ra.Stage == 2 && ra.Achieve == 5 && ra.Streak == 2 && Math.Abs(ra.LongestAir - 1.25f) < 1e-4f && ra.Titles == 1, "league save v2: crew, money, stage, achievements, streak, longest jump");
  Require(list.Length == 1, "league save v2: a retired racer stays off the Blacklist");
  CitiesStreetRacing.TrackRecord[] tr = CitiesStreetRacing.League.Records; Require(tr.Length == 1 && tr[0].TopView.Length == 2 && tr[0].TopView[0].Name == "A" && tr[0].TopView[1].Time == 63f && tr[0].TopLaps == 2, "league save v2: a route's top five");
  Require(CitiesStreetRacing.League.Hall.Length == 1 && CitiesStreetRacing.League.Hall[0].Wins == 12 && CitiesStreetRacing.League.Hall[0].Crew == "Neon Kings", "league save v2: the Hall of Fame");
  CitiesStreetRacing.Feat[] at = CitiesStreetRacing.League.AllTime; Require(at.Length == 2 && at[0].Value == 91f && at[1].Name == "B", "league save v2: all-time records");
  clear.Invoke(null, null);
 }
 // v17 chase runs on screen and their stakes: the HUD strip's words, the camera keys and the hand-over, the ticker's
 // limiter, what a run is worth, and the league's side of it (no race counted, the save as it was).
 delegate int Worth(string how,float seconds,int heat,int unitsLost,bool last);
 // v18: Windows, macOS and Linux (Platform.cs)
 static byte[] Js(int value,int type,int number){return new byte[]{0,0,0,0,(byte)(value&255),(byte)(value>>8&255),(byte)type,(byte)number};}
 static void V18PlatformTests(){
  string old=System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"Colossal Order/Cities_Skylines/StreetRacing.settings");
  Require(System.IO.Path.GetFullPath(Plat.Data("StreetRacing.settings"))==System.IO.Path.GetFullPath(old),"v18 the settings stay where they were on Windows");
  Require(Plat.KeysOn(Plat.Mac,"Ctrl+Shift+X or Alt+X")=="Cmd+Shift+X or Option+X"&&Plat.KeysOn(Plat.Linux,"Ctrl+Shift+X")=="Ctrl+Shift+X","v18 shortcuts are named as the keyboard names them");
  Require(CrashRecorder.CrashFile(Plat.Mac,"cities-2026-12-24-101500.ips")&&CrashRecorder.CrashFile(Plat.Mac,"cities_2026-12-24-101500_mac.crash")&&!CrashRecorder.CrashFile(Plat.Mac,"finder.crash")&&CrashRecorder.CrashFile(Plat.Windows,"crash.dmp"),"v18 the crash recorder knows each system's crash files");
  // an Xbox 360/One pad by cable or dongle (the kernel's xpad driver): axes X Y LT RX RY RT, buttons A B X Y LB RB Back
  const string xkeys="7cdb000000000000 0 0 0 0";LinuxPad x=LinuxPad.From("3003f",xkeys,"045e",64);Require(x!=null,"v18 Linux: an Xbox pad is a gamepad");
  XPad s=x.State();Require(s.LT==0&&s.RT==0&&s.LX==0&&s.Buttons==0,"v18 Linux: a pad at rest does nothing (triggers rest at -32767)");
  x.Event(Js(32767,2,5));x.Event(Js(0,2,2));x.Event(Js(-32767,2,0));x.Event(Js(-32767,2,4));s=x.State();
  Require(s.RT==255&&s.LT>=126&&s.LT<=128&&s.LX==-32767&&s.RY==32767,"v18 Linux: triggers are analog, the stick steers, up is up");
  int[] want={XPad.A,XPad.B,XPad.X,XPad.Y,XPad.LB,XPad.RB,XPad.Back};bool all=true;
  for(int i=0;i<want.Length;i++){x.Event(Js(1,1,i));if(x.State().Buttons!=want[i])all=false;x.Event(Js(0,1,i));}Require(all&&x.State().Buttons==0,"v18 Linux: an Xbox pad's buttons");
  // over Bluetooth: right stick on Z/RZ, triggers on gas (axis 4) and brake (axis 5)
  LinuxPad bt=LinuxPad.From("30627",xkeys,"045e",64);bt.Event(Js(32767,2,4));bt.Event(Js(16000,2,2));s=bt.State();Require(s.RT==255&&s.LT==0&&s.RX==16000,"v18 Linux: an Xbox pad over Bluetooth");
  // PlayStation: Cross, Circle, Triangle, Square, L1, R1, L2, R2, Share
  LinuxPad ps=LinuxPad.From("3003f","7fdb000000000000 0 0 0 0","054c",64);int[] sony={XPad.A,XPad.B,XPad.Y,XPad.X,XPad.LB,XPad.RB,0,0,XPad.Back};all=true;
  for(int i=0;i<sony.Length;i++){ps.Event(Js(1,1,i));if(ps.State().Buttons!=sony[i])all=false;ps.Event(Js(0,1,i));}Require(all,"v18 Linux: a PlayStation pad's buttons (Triangle is the view)");
  // a pad with no analog triggers (Switch Pro): the shoulder buttons are full throttle and brake
  LinuxPad sw=LinuxPad.From("3001b","7fdb000000000000 0 0 0 0","057e",64);Require(sw.State().RT==0,"v18 Linux: no trigger axes, no throttle at rest");sw.Event(Js(1,1,7));Require(sw.State().RT==255&&sw.State().LT==0,"v18 Linux: a pad with trigger buttons");
  Require(LinuxPad.From("3f","0","054c",64)==null&&LinuxPad.From("7","ffff00000000 0 0 0 0","046d",64)==null,"v18 Linux: motion sensors and flight sticks are left alone");
  Require(LinuxPad.From("3003f","7cdb0000 0 0 0 0 0 0 0 0 0","045e",32)!=null,"v18 Linux: 32-bit capability words");
  // macOS: buttons
  bool[] d=new bool[20];int[] none={-1,-1,-1,-1,-1,-1,-1};Require(UnityPad.IsSony("Sony Interactive Entertainment Wireless Controller")&&UnityPad.IsSony("DualSense Wireless Controller")&&!UnityPad.IsSony("Xbox Wireless Controller"),"v18 Mac: PlayStation and Xbox pads told apart");
  d[7]=true;s=UnityPad.Make(d,-1f,0f,Plat.Mac,true,false,none);Require(s.RT==255&&s.LT==0&&s.LX==-32767&&s.Buttons==0,"v18 Mac: R2 is the throttle on a PlayStation pad");
  s=UnityPad.Make(d,0f,0f,Plat.Mac,false,false,none);Require(s.RT==255&&s.Buttons==0,"v18 Mac: RB is the throttle on an Xbox pad");
  s=UnityPad.Make(d,0f,0f,Plat.Mac,false,true,none);Require(s.RT==0&&s.Buttons==XPad.Left,"v18 Mac: with the 360Controller driver button 7 is the D-pad (v21: and works as that)");
  int[] own={3,2,7,-1,-1,-1,-1};s=UnityPad.Make(d,0f,0f,Plat.Mac,true,false,own);Require(s.RT==0&&s.Buttons==XPad.A,"v18 Mac: the player's own buttons come first");
  all=true;foreach(bool son in new[]{false,true})foreach(int os in new[]{Plat.Mac,Plat.Linux})foreach(bool drv in new[]{false,true}){HashSet<int> used=new HashSet<int>();for(int a=0;a<UnityPad.Actions;a++)foreach(int b in UnityPad.Layout(os,son,drv,a))if(!used.Add(b)||b<0||b>19)all=false;for(int k=0;k<UnityPad.Mores;k++){int[] m=UnityPad.More(os,son,drv,k);if(m!=null)foreach(int b in m)if(!used.Add(b)||b<0||b>19)all=false;}}
  Require(all,"v18 no controller button does two things");}
 static void V17ShowTests(){
  const string D="   \u00b7   ",M="  \u00b7  ";
  Require(CitiesStreetRacing.RunRules.Mins(0f)=="0:00"&&CitiesStreetRacing.RunRules.Mins(75.9f)=="1:15"&&CitiesStreetRacing.RunRules.Mins(-3f)=="0:00"&&CitiesStreetRacing.RunRules.Mins(600f)=="10:00","v17 show: a run's time as minutes and seconds");
  Require(CitiesStreetRacing.RunRules.HudLine(83f,3,4)=="Police chase  1:23"+D+"heat 3"+D+"4 police cars"&&CitiesStreetRacing.RunRules.HudLine(-1f,2,1)=="Police chase"+D+"heat 2"+D+"1 police car"&&CitiesStreetRacing.RunRules.HudLine(10f,0,0)=="Police chase  0:10"+D+"nobody after them yet",
   "v17 show: the strip's first line - the time, the heat, the units (no clock for a car out of its run, no heat before a unit is sent)");
  Require(CitiesStreetRacing.RunRules.HudLeft(2,4,1,1,0)=="2 of 4 still running"+M+"1 got away"+M+"1 busted"&&CitiesStreetRacing.RunRules.HudLeft(3,3,0,0,0)=="3 of 3 still running"&&CitiesStreetRacing.RunRules.HudLeft(1,3,0,0,2)=="1 of 3 still running"+M+"2 wrecked","v17 show: who is left, and how the others ended");
  {string l0,l1,l2,l3,l4,l5;float f0,f1,f2,f3,f4,f5;int k0=CitiesStreetRacing.RunRules.EscapeBar(false,true,true,9f,20f,out l0,out f0),k1=CitiesStreetRacing.RunRules.EscapeBar(true,true,true,9f,20f,out l1,out f1),k2=CitiesStreetRacing.RunRules.EscapeBar(true,false,true,0f,20f,out l2,out f2),
    k3=CitiesStreetRacing.RunRules.EscapeBar(true,false,false,5f,20f,out l3,out f3),k4=CitiesStreetRacing.RunRules.EscapeBar(true,false,false,31f,20f,out l4,out f4),k5=CitiesStreetRacing.RunRules.EscapeBar(true,false,false,0f,0f,out l5,out f5);
   Require(k0==0&&l0=="Police called"&&f0==0f&&k1==1&&l1=="In sight"&&f1==1f&&k2==2&&l2=="Units on the way"&&f2==1f,"v17 show: the escape bar - police called, in sight, units inbound");
   Require(k3==3&&l3=="Losing them 5 / 20 s"&&Math.Abs(f3-.25f)<1e-5f&&k4==3&&l4=="Losing them 20 / 20 s"&&f4==1f&&k5==3&&f5==0f&&!float.IsNaN(f5),"v17 show: the escape bar fills as the police lose the car ("+l3+"; never past full, no evade time is no divide by zero)");}
  {int[] o=CitiesStreetRacing.RunRules.Order(new List<float>{100f,300f,300f,50f});Require(o.Length==4&&o[0]==1&&o[1]==2&&o[2]==0&&o[3]==3&&CitiesStreetRacing.RunRules.Order(new List<float>()).Length==0,"v17 show: the car that has run furthest is listed first (level: as they started)");}
  Require(CitiesStreetRacing.RunRules.Step(-1,1,3)==0&&CitiesStreetRacing.RunRules.Step(-1,-1,3)==0&&CitiesStreetRacing.RunRules.Step(0,-1,3)==2&&CitiesStreetRacing.RunRules.Step(2,1,3)==0&&CitiesStreetRacing.RunRules.Step(1,1,3)==2&&CitiesStreetRacing.RunRules.Step(0,1,1)==0&&CitiesStreetRacing.RunRules.Step(0,1,0)==-1,
   "v17 show: [ and ] go round the run's cars; following none of them, to the one furthest on");
  Require(!CitiesStreetRacing.RunRules.HandOver(0,5,true)&&CitiesStreetRacing.RunRules.HandOver(7,7,true)&&!CitiesStreetRacing.RunRules.HandOver(7,9,true)&&!CitiesStreetRacing.RunRules.HandOver(7,0,true)&&CitiesStreetRacing.RunRules.HandOver(7,0,false)&&!CitiesStreetRacing.RunRules.HandOver(7,9,false)&&CitiesStreetRacing.RunRules.Linger==3f,
   "v17 show: the camera is handed on only while it is still on the car that is out (or on nothing because that car is gone) - not when the player picked something else or let it go");
  {var at=new List<UnityEngine.Vector2>{new UnityEngine.Vector2(500f,0f),new UnityEngine.Vector2(40f,30f),new UnityEngine.Vector2(-200f,0f)};
   Require(CitiesStreetRacing.RunRules.NextCar(new UnityEngine.Vector2(0f,0f),at)==1&&CitiesStreetRacing.RunRules.NextCar(new UnityEngine.Vector2(-150f,0f),at)==2&&CitiesStreetRacing.RunRules.NextCar(new UnityEngine.Vector2(0f,0f),new List<UnityEngine.Vector2>())==-1,"v17 show: the camera goes on to the nearest car still running (none: nowhere)");}
  Require(CitiesStreetRacing.RunRules.Say(10f,-99f,-99f,false)&&!CitiesStreetRacing.RunRules.Say(10f,6f,0f,false)&&!CitiesStreetRacing.RunRules.Say(10f,3f,8f,false)&&CitiesStreetRacing.RunRules.Say(10f,4f,7.5f,false)&&CitiesStreetRacing.RunRules.Say(10f,9.9f,9.9f,true),
   "v17 show: the ticker - one car's chase every 6 s at most, the whole run every 2.5 s; a step of heat is always said");
  Require(CitiesStreetRacing.RunRules.HeatLine("Viper",2)=="Heat 2 on Viper - roadblocks and spike strips from now on"&&CitiesStreetRacing.RunRules.HeatLine("Viper",3)=="Heat 3 on Viper - more units on the way"&&CitiesStreetRacing.RunRules.HeatLine("Viper",5)=="Heat 5 on Viper - everything they have","v17 show: a step of heat in words");
  // the stakes
  {string A=CitiesStreetRacing.RunRules.Away,R=CitiesStreetRacing.RunRules.Running,W=CitiesStreetRacing.RunRules.Wrecked,B=CitiesStreetRacing.RunRules.Busted;
   Worth rep=CitiesStreetRacing.RunRules.Rep,cash=CitiesStreetRacing.RunRules.Cash;
   Require(rep(A,60f,1,0,false)==54&&rep(A,60f,3,0,false)==90&&rep(A,300f,3,0,false)==250&&rep(A,900f,3,0,false)==250&&rep(A,60f,3,2,true)==190&&rep(R,60f,3,0,false)==45&&rep(A,60f,0,0,false)==54&&rep(A,60f,9,0,false)==rep(A,60f,5,0,false),
    "v17 stakes: getting away pays REP by how long and how hot (54 at heat 1 after a minute, 90 at heat 3, 250 after five minutes and no more), more for each police car put out and for the last one running; still running when leaving the run: half");
   Require(cash(A,60f,1,0,false)==980&&cash(A,60f,3,0,false)==1460&&cash(A,60f,3,1,true)==2860&&cash(R,60f,3,0,false)==730&&cash(A,900f,5,0,false)==cash(A,300f,5,0,false)&&cash(A,300f,5,0,false)==7700,"v17 stakes: and money the same way (980 at heat 1 after a minute, 1,460 at heat 3, 7,700 at heat 5 after five)");
   bool nothing=true;foreach(string how in new[]{CitiesStreetRacing.RunRules.Slipped,CitiesStreetRacing.RunRules.LetGo,CitiesStreetRacing.RunRules.NotChased,CitiesStreetRacing.RunRules.OnFoot,CitiesStreetRacing.RunRules.Gone})if(rep(how,200f,4,2,true)!=0||cash(how,200f,4,2,true)!=0)nothing=false;
   Require(nothing&&rep(W,200f,4,2,true)==-30&&cash(W,200f,4,2,true)==0&&rep(B,200f,4,2,true)==-CitiesStreetRacing.League.BustRep&&CitiesStreetRacing.League.BustRep==80&&cash(B,200f,4,2,true)==0,"v17 stakes: slipping off unseen, being let go or never chased pays nothing; a wreck costs 30 REP as in a race, a bust the league's 80");
   Require(CitiesStreetRacing.RunRules.AwayLine("Viper",75f,3,90,1460)=="Viper shook off the police after 1:15 at heat 3: +90 REP, "+CitiesStreetRacing.RaceNews.Money(146000),"v17 stakes: the ticker says what getting away was worth");}
  // the ticker's kind, the road under a point of a course, the run's view
  {Array kinds=Enum.GetValues(typeof(CitiesStreetRacing.NewsKind));Require((int)CitiesStreetRacing.NewsKind.Chase==kinds.Length-1&&(int)CitiesStreetRacing.NewsKind.AllTime==kinds.Length-2&&CitiesStreetRacing.RaceNews.Line(new CitiesStreetRacing.NewsItem{Kind=CitiesStreetRacing.NewsKind.Chase,Text="Heat 3 on Viper"})=="Heat 3 on Viper",
    "v17 show: the chase's news kind is the last one (the others keep their numbers) and reads as written");}
  {var pts=new List<UnityEngine.Vector3>();var hs=new List<float>();for(int i=0;i<60;i++){pts.Add(new UnityEngine.Vector3(0f,0f,i*4f));hs.Add(6f);}var k=CitiesStreetRacing.RaceCourse.FromCentre(pts,hs,false,1);
   bool none=k.SegNear(3)==0||k.Seg!=null;ushort[] seg=new ushort[k.Count];for(int i=10;i<20;i++)seg[i]=7;for(int i=24;i<30;i++)seg[i]=9;ushort[] old=k.Seg;k.Seg=null;none&=k.SegNear(3)==0;k.Seg=seg;
   Require(none&&k.SegNear(12)==7&&k.SegNear(0)==7&&k.SegNear(21)==7&&k.SegNear(22)==9&&k.SegNear(26)==9&&k.SegNear(k.Count-1)==0&&k.SegNear(-5)==7&&k.SegNear(9999)==0&&k.SegNear(45)==9,"v17 show: the road under a point of a course - on a junction's curve the nearest road, ahead first (40 points either way; no roads: none)");k.Seg=old;}
  {var v=new CitiesStreetRacing.RunView{Cars=new[]{new CitiesStreetRacing.RunCar{Car=5},new CitiesStreetRacing.RunCar{Car=8}},Out=new[]{new CitiesStreetRacing.RunCar{Car=9,Status="busted"},new CitiesStreetRacing.RunCar{Car=9,Status="wrecked"}}};
   Require(v.Car(8)!=null&&v.Car(9)==null&&v.Gone(9).Status=="wrecked"&&v.Gone(5)==null&&new CitiesStreetRacing.RunView().Car(1)==null,"v17 show: the run's view finds a car still running, and one that is out (the last time it left)");}
  // the league: a run moves REP, money, top speed and nerve - no race, no points, the save as it was
  {Type L=typeof(CitiesStreetRacing.League);BindingFlags any=BindingFlags.Public|BindingFlags.NonPublic|BindingFlags.Static;MethodInfo get=L.GetMethod("Get",any),write=L.GetMethod("Write",any),clear=L.GetMethod("Clear",any),runOut=L.GetMethod("RunOut",any),runFinish=L.GetMethod("RunFinish",any);
   clear.Invoke(null,null);
   var a=(CitiesStreetRacing.Profile)get.Invoke(null,new object[]{1234u,(ushort)0});a.Rep=100;a.Cash=1000;var b=(CitiesStreetRacing.Profile)get.Invoke(null,new object[]{5678u,(ushort)0});b.Rep=10;b.Cash=200;
   var c=(CitiesStreetRacing.Profile)get.Invoke(null,new object[]{4321u,(ushort)0});c.Rep=50;c.Cash=5900;var d=(CitiesStreetRacing.Profile)get.Invoke(null,new object[]{8765u,(ushort)0});d.Rep=500;d.Cash=40;
   runOut.Invoke(null,new object[]{(ushort)0,1234u,false,90,1460,50f});runOut.Invoke(null,new object[]{(ushort)0,5678u,true,-30,0,20f});runOut.Invoke(null,new object[]{(ushort)0,4321u,false,45,730,30f});runOut.Invoke(null,new object[]{(ushort)0,8765u,false,0,0,61f});
   Require(a.Rep==190&&a.Cash==2460&&a.TopSpeed==50f&&a.Crashes==0&&a.Nerves==0&&a.Races==0&&a.Points==0&&a.Dnfs==0,"v17 stakes: getting away is the driver's at once - REP, money, top speed (REP "+a.Rep+", cash "+a.Cash+")");
   Require(b.Rep==0&&b.Cash==200&&b.Crashes==1&&b.Nerves==2&&b.Races==0&&b.Dnfs==0,"v17 stakes: a wreck in a run costs REP (never below none) and nerve, as in a race - and is no race lost");
   Require(c.Stage==1&&c.Cash==630&&c.Rep==95&&d.Rep==500&&d.Cash==40&&d.TopSpeed==61f,"v17 stakes: the money of a run buys the next tuning stage when it is enough; a bust takes nothing more here");
   var res=new CitiesStreetRacing.RaceResult{Name="Police chase run",Format="Police chase",Seconds=100f};
   res.Entries.Add(new CitiesStreetRacing.ResultEntry{Car=3,Key=5678u,Name="W",Status=CitiesStreetRacing.RunRules.Wrecked,Time=90f,Rep=-30,Top=20f});res.Entries.Add(new CitiesStreetRacing.ResultEntry{Car=4,Key=8765u,Name="B",Status=CitiesStreetRacing.RunRules.Busted,Time=40f,Rep=-80,Top=61f});
   res.Entries.Add(new CitiesStreetRacing.ResultEntry{Car=2,Key=4321u,Name="R",Status=CitiesStreetRacing.RunRules.Running,Time=100f,Rep=45,Cash=730,Last=true,UnitsLost=2,Top=30f});res.Entries.Add(new CitiesStreetRacing.ResultEntry{Car=1,Key=1234u,Name="A",Status=CitiesStreetRacing.RunRules.Away,Time=75f,Rep=90,Cash=1460,Heat=3,Top=50f});
   int racesBefore=CitiesStreetRacing.League.Races,seasonBefore=CitiesStreetRacing.League.SeasonRace;float hypeBefore=CitiesStreetRacing.League.Hype;runFinish.Invoke(null,new object[]{res});
   Require(CitiesStreetRacing.League.LastResult==res&&res.Run&&res.Entries[0].Name=="A"&&res.Entries[1].Name=="R"&&res.Entries[2].Name=="B"&&res.Entries[3].Name=="W","v17 stakes: the run's card lists the ones that got away first, then the ones still running, the busted, the wrecked");
   Require(CitiesStreetRacing.League.Races==racesBefore&&CitiesStreetRacing.League.SeasonRace==seasonBefore&&CitiesStreetRacing.League.Hype==hypeBefore&&a.Races==0&&a.Points==0&&a.Wins==0&&a.Cash==2460&&a.Rep==190&&CitiesStreetRacing.League.Records.Length==0,"v17 stakes: a run is no race - none counted, no season points, no entry fee, no records, nothing paid twice");
   bool lastOne=false,longest=false,breaker=false,payday=false,speed=false;foreach(string s in res.Awards){lastOne|=s=="Last one running: R (still running)";longest|=s=="Longest run: R (1:40)";breaker|=s=="Unit breaker: R put 2 police cars out of the chase";payday|=s.StartsWith("Biggest payday: A (")&&s.EndsWith(", +90 REP)");speed|=s=="Top Speed: B (220 km/h)";}
   Require(lastOne&&longest&&breaker&&payday&&speed,"v17 stakes: the card's awards - the last one running, the longest run, the top speed, police cars put out, the biggest payday");
   CitiesStreetRacing.Profile[] list=CitiesStreetRacing.League.Blacklist;Require(list.Length==4&&list[0].Key==8765u&&list[1].Key==1234u,"v17 stakes: the Blacklist is made anew after a run");
   byte[] bytes=(byte[])write.Invoke(null,null);Require(BitConverter.ToInt32(bytes,0)==2,"v17 stakes: the league's save is still version 2");
   var empty=new CitiesStreetRacing.RaceResult();runFinish.Invoke(null,new object[]{empty});runFinish.Invoke(null,new object[]{null});Require(CitiesStreetRacing.League.LastResult==res,"v17 stakes: a run with nobody in it makes no card");
   clear.Invoke(null,null);}
 }
 // ---- v19 racer mode: the car, what it hits, the roads, the races and the other drivers (RacerMode*.cs) ----
 sealed class RmWorld:IRmWorld {
  public Func<float,float,float> High=(x,z)=>0f;public float Grip=1f;public readonly List<Vector2[]> Walls=new List<Vector2[]>();public readonly List<Vector3> Posts=new List<Vector3>();public float PostBreak;public RmShape Shape;public int Struck_;public RmBox[] Cars=new RmBox[0];public float CarMass=1500f;public Vector2 Pushed;
  public bool Ground(RmCar c,Vector3 at,float reach,out float y,out float g){y=High(at.x,at.z);g=Grip;return !float.IsNaN(y)&&y<=at.y+reach;}
  public void Touch(RmCar car,RmBox box,float y0,float y1,List<RmContact> hits){RmContact c;foreach(Vector2[] w in Walls)if(box.Wall(w[0],w[1],out c))hits.Add(c);if(Shape!=null)Shape.Touch(box,y0,y1,hits);
   for(int i=0;i<Posts.Count;i++)if(box.Post(new Vector2(Posts[i].x,Posts[i].z),.12f,out c)){c.Break=PostBreak;c.Mass=PostBreak>0f?60f:0f;c.What=i;hits.Add(c);}
   foreach(RmBox b in Cars)if(box.Box(b,out c)){c.Mass=CarMass;hits.Add(c);}}
  public void Struck(RmCar car,RmContact c,float closing,Vector2 push){Struck_++;Pushed+=push;if(c.What is int)Posts[(int)c.What]=new Vector3(9999f,0f,9999f);}
 }
 static RmCar RmNew(CarType t=CarType.Tuner){return new RmCar(RmSpec.For(t,new Vector3(1.9f,1.35f,4.5f)),Vector3.zero,0f);}
 static void RmRun(RmCar c,RmWorld w,RmInput i,float seconds,Action each=null){int n=Mathf.RoundToInt(seconds*120f);for(int k=0;k<n;k++){c.Step(i,w,1f/120f);if(each!=null)each();}}
 static bool Finite(RmCar c){float s=c.P.x+c.P.y+c.P.z+c.V.x+c.V.y+c.V.z+c.Yaw+c.YawRate;return !float.IsNaN(s)&&!float.IsInfinity(s);}
 static void RacerModeRules(){
  RmInput gas=new RmInput{Throttle=1f},brake=new RmInput{Brake=1f},none=new RmInput();
  {RmWorld w=new RmWorld();foreach(CarType t in Enum.GetValues(typeof(CarType))){RmCar c=RmNew(t);float t100=-1f,time=0f;RmRun(c,w,gas,30f,()=>{time+=1f/120f;if(t100<0f&&c.Speed>27.78f)t100=time;});
    Require(Finite(c)&&c.Speed>c.S.Top*.93f&&c.Speed<=c.S.Top*1.001f&&t100>1.5f&&t100<9f&&Math.Abs(c.P.x)<.01f,"racer mode "+t+": 0-100 km/h in "+t100.ToString("0.0")+" s, "+(c.Speed*3.6f).ToString("0")+" km/h, straight");}}
  {RmWorld w=new RmWorld();RmCar c=RmNew();RmRun(c,w,gas,8f);float v=c.Speed,z=c.P.z;float time=0f;while(c.Speed>1f&&time<20f){c.Step(brake,w,1f/120f);time+=1f/120f;}Require(time<6f&&c.P.z-z<v*v/18f,"racer mode: brakes from "+(v*3.6f).ToString("0")+" km/h in "+(c.P.z-z).ToString("0")+" m");
   RmRun(c,w,brake,2f);Require(c.Reverse&&c.U<-5f&&c.U>=-15.1f,"racer mode: then reverses");RmRun(c,w,gas,2f);Require(!c.Reverse&&c.U>5f,"racer mode: and drives on forwards");RmRun(c,w,none,60f);Require(c.Speed<.1f,"racer mode: rolls to a stop with no pedal");}
  // turning: within the tyres' grip, tighter when slow
  {RmWorld w=new RmWorld();RmCar c=RmNew();RmRun(c,w,gas,2f);RmInput t=new RmInput{Throttle=.35f,Steer=1f};float worst=0f,yaw=0f,last=c.Yaw;RmRun(c,w,t,4f,()=>{worst=Math.Max(worst,Math.Abs(c.YawRate)*c.Speed);yaw+=RmMath.Wrap(c.Yaw-last);last=c.Yaw;});Require(yaw>2.5f&&worst<c.S.Grip*1.4f&&!c.Drifting,"racer mode: a bend is taken to the right within the grip ("+yaw.ToString("0.0")+" rad, "+worst.ToString("0")+" m/s2)");
   RmCar s=RmNew();s.V=new Vector3(0,0,8f);float r=0f;RmRun(s,w,new RmInput{Throttle=.12f,Steer=1f},1.5f,()=>r=s.Speed/Math.Max(.01f,Math.Abs(s.YawRate)));Require(r<9f,"racer mode: a street corner at a crawl fits (radius "+r.ToString("0.0")+" m)");}
  // a slide: the handbrake starts it, throttle and steering hold it, letting go ends it, and speed is carried through
  {RmWorld w=new RmWorld();RmCar c=RmNew();RmRun(c,w,gas,4f);float v=c.Speed;RmRun(c,w,new RmInput{Throttle=1f,Steer=1f,Hand=true},.5f);bool began=c.Drifting;float a=0f,most=0f;RmRun(c,w,new RmInput{Throttle=1f,Steer=.7f},1.5f,()=>{a=Math.Abs(c.DriftAngle);most=Math.Max(most,a);});bool holds=c.Drifting&&a>.15f;float after=c.Speed;RmRun(c,w,gas,2f);
   Require(began&&holds&&most<1.25f&&after>v*.55f&&after<v*1.02f&&!c.Drifting&&c.Speed>after*.9f,"racer mode: drifts on the handbrake, holds it on the throttle ("+(a*57.3f).ToString("0")+" deg, widest "+(most*57.3f).ToString("0")+"), keeps "+(after/v*100f).ToString("0")+"% speed, straightens out");
   Require(Math.Abs(RmNewSpin(w))<2.2f,"racer mode: full handbrake and lock doesn't spin it like a top");}
  // walls: nothing gets through at any speed or angle, a glancing one costs little, panels joined end to end don't catch
  {int through=0,bad=0;System.Random r=new System.Random(3);for(int k=0;k<120;k++){RmWorld w=new RmWorld();w.Walls.Add(new[]{new Vector2(-200,40),new Vector2(200,40)});RmCar c=RmNew((CarType)(k%8));c.Yaw=(float)(r.NextDouble()*2.4-1.2);float v=20f+(float)r.NextDouble()*70f;c.V=c.Forward*v;c.Shots=3;RmRun(c,w,new RmInput{Throttle=1f,Steer=(float)(r.NextDouble()*2-1),Nitro=true,Hand=k%3==0},3f,()=>{if(c.P.z>40f)through++;if(!Finite(c)||c.Speed>v+45f)bad++;});}
   Require(through==0&&bad==0,"racer mode: 120 cars at up to 320 km/h into a wall: none through it");
   RmWorld q=new RmWorld();for(int k=0;k<150;k++)q.Walls.Add(new[]{new Vector2(3,k*4f),new Vector2(3,k*4f+4f)});RmCar s=RmNew();s.V=new Vector3(2.5f,0,40f);s.Yaw=.06f;float low=99f;RmRun(s,q,new RmInput{Throttle=1f,Steer=.12f},4f,()=>low=Math.Min(low,s.Speed));Require(low>30f&&s.P.x<3f,"racer mode: slides along a wall of panels without catching (slowest "+low.ToString("0")+" m/s)");
   RmWorld h=new RmWorld();h.Walls.Add(new[]{new Vector2(-50,30),new Vector2(50,30)});RmCar f=RmNew();f.V=new Vector3(0,0,30);RmRun(f,h,none,1.5f);Require(f.Speed<9f&&f.Damage>.02f&&f.Damage<.3f&&f.Hits.Count>0&&f.Hits[0].Kind==0,"racer mode: head on into a building stops it, dented");}
  // posts: break when hit hard, hold when nudged; on two wheels a gap is wider
  {RmWorld w=new RmWorld{PostBreak=4f};w.Posts.Add(new Vector3(.4f,0,25));RmCar c=RmNew();c.V=new Vector3(0,0,25);RmRun(c,w,none,1.5f);Require(w.Struck_==1&&c.P.z>25f&&c.Speed>18f,"racer mode: a lamp post goes over and the car goes on");
   RmWorld n=new RmWorld{PostBreak=4f};n.Posts.Add(new Vector3(0f,0,6));RmCar d=RmNew();d.V=new Vector3(0,0,2.5f);RmRun(d,n,none,2f);Require(n.Struck_==0&&d.P.z<4f,"racer mode: nudged, it holds");
   RmCar t=RmNew();t.V=new Vector3(0,0,20);float wide=t.HalfWidth;RmRun(t,new RmWorld(),new RmInput{Throttle=.6f,Lean=true,LeanX=1f},1f);Require(t.HalfWidth<wide*.7f&&Math.Abs(t.Roll)>.5f,"racer mode: on two wheels it is narrower");RmRun(t,new RmWorld(),gas,1f);Require(Math.Abs(t.Roll)<.01f,"racer mode: and comes down again");
   RmCar y=RmNew();y.V=new Vector3(0,0,20);RmRun(y,new RmWorld(),new RmInput{Throttle=1f,Lean=true,LeanY=-1f},1f);Require(y.Pitch>.2f&&y.Rot*Vector3.forward is Vector3 up&&up.y>.15f,"racer mode: the nose comes up in a wheelie");}
  // cars: pushed with the right momentum, a heavy one hardly moves us back... and ramming goes through
  {RmWorld w=new RmWorld();w.Cars=new[]{new RmBox(new Vector3(0,0,20),0f,.9f,2.2f)};RmCar c=RmNew();c.V=new Vector3(0,0,25);RmRun(c,w,none,.8f);Require(w.Struck_>0&&w.Pushed.y>5000f&&c.Speed<20f,"racer mode: a car that is hit takes the momentum the racer loses");
   RmCar m=new RmCar(RmSpec.For(CarType.Truck,new Vector3(2.2f,2,5.4f)),Vector3.zero,0f){Meter=1f};Require(m.UsePower()&&m.Ramming,"racer mode: a truck's own move is the ram");m.V=new Vector3(0,0,25);RmContact k=new RmContact();RmRun(m,w,none,.1f);Require(m.Meter<1f&&m.PowerLeft<RmCar.RamTime&&k.Mass==0f,"racer mode: which runs down");}
  // nitro, slipstream, the meters
  {RmWorld w=new RmWorld();RmCar a=RmNew(),b=RmNew();RmRun(a,w,gas,15f);RmRun(b,w,gas,15f);RmRun(a,w,new RmInput{Throttle=1f,Nitro=true},2f);RmRun(b,w,gas,2f);Require(Math.Abs(a.Tank-(a.Full-1.9f))<.15f&&a.Speed>b.Speed*1.08f,"racer mode: two seconds of the button, two seconds of nitro: "+(b.Speed*3.6f).ToString("0")+" to "+(a.Speed*3.6f).ToString("0")+" km/h");RmRun(a,w,gas,14f);Require(a.Speed<a.S.Top*1.03f,"racer mode: and back to its own top speed after it");
   for(int i=0;i<360;i++)b.Wake(6f,.5f,1f/120f);Require(b.DraftLeft>0f,"racer mode: three seconds in a slipstream fill it");int shots=b.Shots;RmRun(b,w,new RmInput{Throttle=1f,Nitro=true},.5f);Require(b.Slip>0f&&b.Shots==shots,"racer mode: the slipstream boost costs no nitro");
   RmCar f=RmNew();RmRun(f,w,gas,16f);Require(f.Meter>.7f&&f.UsePower()&&f.Focused,"racer mode: clean fast driving fills Focus");RmCar g=RmNew(CarType.Muscle);Require(!g.UsePower(),"racer mode: an empty meter does nothing");}
  // a burnout start beats just driving off; held too long it doesn't
  {RmWorld w=new RmWorld();Func<float,float> run=hold=>{RmCar c=RmNew();RmRun(c,w,new RmInput{Throttle=1f,Hand=true},hold);RmRun(c,w,gas,2f);return c.P.z;};float plain=run(0f),good=run(1f),late=run(3f);Require(good>plain*1.2f&&late<good*.95f,"racer mode: a launch ("+good.ToString("0")+" m in 2 s) beats driving off ("+plain.ToString("0")+") and a late one ("+late.ToString("0")+")");}
  // over a ramp: it flies, lands on its wheels and drives on; up and down hills it stays on the road
  {RmWorld w=new RmWorld{High=(x,z)=>z>40f&&z<60f?(z-40f)*.25f:0f};RmCar c=RmNew();c.V=new Vector3(0,0,35);float top=0f,air=0f;RmRun(c,w,gas,4f,()=>{top=Math.Max(top,c.P.y);air=Math.Max(air,c.AirTime);});Require(top>5.5f&&air>.8f&&c.Grounded&&Math.Abs(c.P.y)<.1f&&c.Speed>30f,"racer mode: a jump: "+top.ToString("0.0")+" m up, "+air.ToString("0.0")+" s, lands and goes on");
   RmWorld h=new RmWorld{High=(x,z)=>6f*Mathf.Sin(z*.03f)};RmCar d=RmNew();float off=0f;RmRun(d,h,new RmInput{Throttle=.5f},10f,()=>off=Math.Max(off,Math.Abs(d.P.y-6f*Mathf.Sin(d.P.z*.03f))));Require(d.P.z>110f&&Finite(d),"racer mode: over hills");
   RmWorld kerb=new RmWorld{High=(x,z)=>z>20f?.3f:0f};RmCar e=RmNew();e.V=new Vector3(0,0,15);RmRun(e,kerb,none,2f);Require(e.P.z>24f&&Math.Abs(e.P.y-.3f)<.05f,"racer mode: a kerb doesn't stop it");
   RmWorld cliff=new RmWorld{High=(x,z)=>z>20f?-12f:0f};RmCar g=RmNew();g.V=new Vector3(0,0,20);RmRun(g,cliff,none,5f);Require(g.Grounded&&Math.Abs(g.P.y+12f)<.1f,"racer mode: off an edge it falls to the ground below");}
  // thrown things come to rest on the ground
  {bool ok=true;string s="";foreach(Vector3 half in new[]{new Vector3(.9f,.7f,2.2f),new Vector3(.1f,3f,.1f),new Vector3(.3f,.45f,.3f)}){RmBody b=new RmBody{P=new Vector3(0,half.y,0),Half=half,Mass=half.x*half.y*half.z*1000f};b.Push(b.P+new Vector3(.2f,-half.y*.4f,-half.z),new Vector3(3f,6f,18f)*b.Mass);RmBody.Floor floor=(Vector3 at,out float y)=>{y=0f;return true;};float t=0f;while(!b.Rest&&t<20f){b.Step(.01f,floor);t+=.01f;}s+=" "+t.ToString("0.0")+" s";if(!b.Rest||b.P.y<-.05f||b.P.y>half.magnitude+.1f||b.P.z<2f)ok=false;}Require(ok,"racer mode: thrown cars, posts and bins come to rest:"+s);}
  // a building from its triangles: a 10 x 8 m house 6 m high with a flat roof
  {Vector3[] v=new Vector3[8];for(int i=0;i<8;i++)v[i]=new Vector3((i&1)==0?-5:5,(i&2)==0?0:6,(i&4)==0?-4:4);int[] tri={0,2,3,0,3,1,4,5,7,4,7,6,0,4,6,0,6,2,1,3,7,1,7,5,2,6,7,2,7,3};RmShape s=new RmShape(v,tri);Require(s.Walls==8&&s.Floors==2&&Math.Abs(s.Floor(1,1,20)-6f)<.001f&&float.IsNaN(s.Floor(1,1,5))&&float.IsNaN(s.Floor(6,1,20)),"racer mode: a building's walls and roof");
   int inside=0;System.Random r=new System.Random(5);for(int k=0;k<80;k++){double a=r.NextDouble()*Math.PI*2;RmWorld w=new RmWorld{Shape=s};RmCar c=RmNew();c.P=new Vector3((float)Math.Sin(a),0,(float)Math.Cos(a))*30f;c.Yaw=RmMath.Wrap((float)a+Mathf.PI+(float)(r.NextDouble()-.5)*.3f);c.V=c.Forward*(15f+(float)r.NextDouble()*55f);RmRun(c,w,gas,2.5f,()=>{if(Math.Abs(c.P.x)<4.9f&&Math.Abs(c.P.z)<3.9f)inside++;});}Require(inside==0,"racer mode: 80 cars from every side: none gets into the building ("+inside+")");
   Vector2 lo,hi;Vector3[] lamp={new Vector3(-.1f,0,0),new Vector3(.1f,0,0),new Vector3(.1f,6,0),new Vector3(0,6,0),new Vector3(0,6,3f),new Vector3(0,6.2f,3f)};Require(RmShape.Foot(lamp,new[]{0,1,2,3,4,5},.1f,1.4f,out lo,out hi)&&hi.x-lo.x<.25f&&hi.y-lo.y<.01f,"racer mode: a street lamp is only its post near the ground");}
  // roads
  {RmRoad o=new RmRoad{Half=8,Kerb=5,Sink=.3f,C=RmRoad.Curve(new Vector3(0,10,0),new Vector3(0,10,30),new Vector3(0,20,70),new Vector3(0,20,100),6f)};o.Bound();int k;float t,lat;bool lane;Require(o.Find(3,50,out k,out t,out lat)&&Math.Abs(lat-3f)<.05f&&Math.Abs(o.Height(k,t,lat,out lane)-14.7f)<.1f&&lane,"racer mode: a sloping road's height and side");Require(o.Find(-7,50,out k,out t,out lat)&&lat<-6f&&Math.Abs(o.Height(k,t,lat,out lane)-15f)<.1f&&!lane&&!o.Find(9,50,out k,out t,out lat),"racer mode: the pavement lies above the carriageway");
   RmRoad b=new RmRoad{Half=6,Kerb=6,C=new[]{new Vector3(0,0,0),new Vector3(0,0,200)}};b.Bound();b.RailL=new[]{true,true};b.RailR=new[]{true,true};List<RmContact> hits=new List<RmContact>();b.Touch(new RmBox(new Vector3(5.6f,0,100),0f,.9f,2.2f),.5f,1.2f,hits,null);int at=hits.Count;hits.Clear();b.Touch(new RmBox(new Vector3(5.6f,-8,100),0f,.9f,2.2f),-7.5f,-6.8f,hits,null);Require(at==1&&hits.Count==0,"racer mode: a bridge's rail holds the car on it, not one driving underneath");}
  // a made-up city: 9 x 9 streets, 120 m blocks; every kind of race can be laid out and driven to the end
  {const int N=9;const float D=120f;RmGraph g=new RmGraph();Dictionary<ushort,RmRoad> roads=new Dictionary<ushort,RmRoad>();for(int z=0;z<N;z++)for(int x=0;x<N;x++)g.Add(new Vector3(x*D,0,z*D));ushort id=1;Action<int,int> street=(a,b)=>{RmRoad r=new RmRoad{Seg=id,Half=8,Kerb=6,Drive=true,C=new[]{g.P[a],g.P[b]}};r.Bound();roads[id]=r;g.Join(a,b,id++,D,8f);};for(int z=0;z<N;z++)for(int x=0;x<N;x++){if(x+1<N)street(z*N+x,z*N+x+1);if(z+1<N)street(z*N+x,(z+1)*N+x);}
   List<RmGraph.Edge> way=new List<RmGraph.Edge>();Require(g.Way(0,N*N-1,way)&&way.Count==16&&g.Nearest(new Vector3(130,0,-20))==1,"racer mode: the shortest way across town");
   RmGraph.Edge shut=new RmGraph.Edge{Shut=true};Require(shut.Shut&&!Cut(),"racer mode: tunnels are left out of races");
   int made=0,home=0,runs=0;float slow=99f,fast=0f,widest=0f,turned=0f;string why="",wide="";foreach(RmKind kind in Enum.GetValues(typeof(RmKind)))if(kind!=RmKind.Cross)for(int seed=1;seed<=4;seed++){System.Random r=new System.Random(seed*31);RmEvent e=RmEvent.Make(g,40,kind,2600f,r);if(e==null){why+=" no "+kind;continue;}made++;float before=widest;widest=0f;
     way.Clear();int at=g.Nearest(e.Start);for(int lap=0;lap<e.Laps;lap++)foreach(Vector3 c in e.Cp){int to=g.Nearest(c);g.Way(at,to,way);at=to;}RmPath path=RmPath.Along(way,s=>roads[s],1f);Vector3 dir;Vector3 p0=path.At(6f,out dir);RmCar car=RmNew();car.Put(p0,Mathf.Atan2(dir.x,dir.z));RmDriver ai=new RmDriver(car,seed){Skill=.3f+.2f*seed};ai.Take(path);RmRace race=new RmRace(e,new[]{"a"});RmWorld w=new RmWorld();List<RmDriver.Block> none2=new List<RmDriver.Block>();runs++;float t=0f;int lost=0;
     while(t<600f&&race.Who[0].Done<0f){car.Step(ai.Think(1f/60f,none2,true),w,1f/60f);t+=1f/60f;race.Time=t;race.At(0,car.P);if(ai.Lost){lost++;ai.Lost=false;}float x=car.P.x/D,z=car.P.z/D;widest=Math.Max(widest,Math.Min(Math.Abs(x-Mathf.Round(x)),Math.Abs(z-Mathf.Round(z)))*D);}if(widest>8f)wide+=" "+kind+" "+seed+": "+widest.ToString("0.0");if(e.Arena){turned=Math.Max(turned,widest);widest=before;} /* (v27: places without an order, driven one after another here: turning right round on a street 16 m wide goes over its edge. In the game each driver finds a way of their own: V27_Arena) */else widest=Math.Max(widest,before);
     if(race.Who[0].Done>0f&&lost==0){home++;float mean=e.Length/t;slow=Math.Min(slow,mean);fast=Math.Max(fast,mean);}else why+=" "+kind+seed+" got "+race.Who[0].Got+"/"+e.Gates+" lost "+lost;}
   {int all=4*(Enum.GetValues(typeof(RmKind)).Length-1); /* (a closed track is no race on streets: V28_LoopDrive) */ Require(made==all&&home==all,"racer mode: "+made+" races laid out, "+home+" driven to the end, "+(slow*3.6f).ToString("0")+"-"+(fast*3.6f).ToString("0")+" km/h on average"+why);}Require(turned<16f,"racer mode: turning round between scattered places stays near the street ("+turned.ToString("0.0")+" m)");Require(widest<8.5f,"racer mode: the drivers stay on the street (at most "+widest.ToString("0.0")+" m from its middle, 8 m is its edge;"+wide+")");
   // round a stopped car in its lane, and off a wall it has got stuck on
   way.Clear();g.Way(0,8,way);RmPath line=RmPath.Along(way,s=>roads[s],1f);{Vector3 dir;RmCar car=RmNew();Vector3 p0=line.At(4f,out dir);car.Put(p0,Mathf.Atan2(dir.x,dir.z));RmDriver ai=new RmDriver(car,4);ai.Take(line);Vector3 q=line.At(260f,out dir);RmWorld w=new RmWorld();float yaw=Mathf.Atan2(dir.x,dir.z);w.Cars=new[]{new RmBox(q,yaw,.9f,2.2f)};List<RmDriver.Block> bl=new List<RmDriver.Block>{new RmDriver.Block{P=q,Half=.9f,Long=2.2f}};for(int k=0;k<60*25&&ai.Along<500f;k++)car.Step(ai.Think(1f/60f,bl,true),w,1f/60f);Require(ai.Along>=500f&&w.Struck_==0,"racer mode: a driver goes round a stopped car");}
   // standings
   {RmEvent e=new RmEvent{Kind=RmKind.Circuit,Laps=2,Cp=new[]{new Vector3(0,0,100),new Vector3(100,0,100),new Vector3(0,0,0)}};RmRace q=new RmRace(e,new[]{"a","b","c"});q.At(0,new Vector3(0,0,95));q.At(1,new Vector3(0,0,50));q.At(2,new Vector3(100,0,100));q.Rank();Require(q.Who[0].Place==1&&q.Who[1].Place==2&&q.Who[2].Got==0&&q.Lap(0)==1&&e.Gates==6,"racer mode: places by what is left to drive; a checkpoint out of order doesn't count");
    q.Time=50f;Vector3[] lap={new Vector3(100,0,100),Vector3.zero,new Vector3(0,0,100),new Vector3(100,0,100),Vector3.zero};foreach(Vector3 p in lap)q.At(0,p);q.Rank();Require(q.Who[0].Done==50f&&q.Next(0)==-1&&q.Who[0].Place==1,"racer mode: finished after the last lap's last checkpoint");
    RmRace h=new RmRace(new RmEvent{Kind=RmKind.Hunt,Cp=e.Cp},new[]{"a"});h.Time=9f;Require(h.At(0,Vector3.zero)&&!h.At(0,Vector3.zero)&&h.At(0,new Vector3(0,0,100))&&h.At(0,new Vector3(100,0,100))&&h.Who[0].Done==9f,"racer mode: a hunt takes them in any order, each once");
    Require(RmRace.Rubber(0,.5f)==1f&&RmRace.Rubber(200,0f)<.65f&&RmRace.Rubber(200,1f)>.9f&&RmRace.Rubber(-100,.5f)>1.05f,"racer mode: rivals ease off ahead and push behind");}}
 }
 static bool Cut(){RmGraph g=new RmGraph();g.Add(Vector3.zero);g.Add(new Vector3(100,0,0));g.Join(0,1,1,100f,8f,0,true);return g.Way(0,1,new List<RmGraph.Edge>());}
 static float RmNewSpin(RmWorld w){RmCar c=RmNew();RmRun(c,w,new RmInput{Throttle=1f},5f);float worst=0f;RmRun(c,w,new RmInput{Hand=true,Steer=1f},2.5f,()=>{if(c.Speed>8f)worst=Math.Max(worst,Math.Abs(RmMath.Wrap(Mathf.Atan2(c.V.x,c.V.z)-c.Yaw)));});return worst;}
 // ---- v19.1: nothing that runs on a background thread may ask Unity's engine for anything (it crashes the game, no exception) ----
 // Follows every call from a method through the mod's own code (Harmony reads the bodies) and lists the engine calls it can reach.
 static List<string> EngineCalls(Assembly mod,params MethodBase[] roots){List<string> found=new List<string>();HashSet<MethodBase> seen=new HashSet<MethodBase>();Queue<KeyValuePair<MethodBase,string>> todo=new Queue<KeyValuePair<MethodBase,string>>();foreach(MethodBase r in roots)todo.Enqueue(new KeyValuePair<MethodBase,string>(r,r.DeclaringType.Name+"."+r.Name));
  while(todo.Count>0){KeyValuePair<MethodBase,string> q=todo.Dequeue();MethodBase m=q.Key;if(m==null||!seen.Add(m))continue;string space=m.DeclaringType==null?"":m.DeclaringType.FullName;bool engine=m.DeclaringType!=null&&m.DeclaringType.Assembly.GetName().Name=="UnityEngine";
   if(engine&&(m.GetMethodImplementationFlags()&MethodImplAttributes.InternalCall)!=0){string n=m.DeclaringType.Name;if(n!="Mathf"&&n!="Quaternion"&&n!="Vector3"&&n!="Matrix4x4"&&n!="Debug"&&n!="DebugLogHandler")found.Add(q.Value);continue;} /* (the maths and the log are safe anywhere) */
   if(!engine&&(m.DeclaringType==null||m.DeclaringType.Assembly!=mod)||m.IsAbstract||m.ContainsGenericParameters||m.GetMethodBody()==null)continue;
   foreach(CodeInstruction i in PatchProcessor.GetOriginalInstructions(m)){MethodBase to=i.operand as MethodBase;if(to!=null)todo.Enqueue(new KeyValuePair<MethodBase,string>(to,q.Value+" > "+to.DeclaringType.Name+"."+to.Name));}}
  return found;}
 static void ThreadTests(Assembly mod){BindingFlags any=BindingFlags.Static|BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic|BindingFlags.DeclaredOnly;Func<string,string,MethodBase> f=(type,name)=>{MethodBase m=mod.GetType("CitiesStreetRacing."+type,true).GetMethod(name,any);if(m==null)throw new Exception("no "+type+"."+name);return m;};
  Require(EngineCalls(mod,f("CrashRecorder","Describe")).Count>3,"background threads: the check sees the engine calls where there are some");
  foreach(string[] r in new[]{new[]{"CrashRecorder","Watch"},new[]{"CrashRecorder","OnLog"},new[]{"CrashRecorder","Step"},new[]{"Crumple","Divide"},new[]{"Crumple","Bend"},new[]{"RmHooks","Mind"},new[]{"RmTempo","Final"},new[]{"RmTempo","Calm"},new[]{"RmHooks","Held"},new[]{"RmHooks","Released"},new[]{"RmHooks","Dodge"}}){List<string> bad=EngineCalls(mod,f(r[0],r[1]));Require(bad.Count==0,"background threads: "+r[0]+"."+r[1]+" asks Unity for nothing"+(bad.Count>0?": "+string.Join("; ",bad.ToArray()):""));}
  foreach(string n in new[]{"PersonHeld","PersonGone","PersonUp","PersonAside","Dodge","BikeGone"}){List<string> bad=EngineCalls(mod,f("RmPeople",n));Require(bad.Count==0,"background threads: RmPeople."+n+" asks Unity for nothing"+(bad.Count>0?": "+string.Join("; ",bad.ToArray()):""));}
  // the session file really is written from another thread
  string dir=System.IO.Path.Combine(System.IO.Path.GetTempPath(),"sr-verify-session");System.IO.Directory.CreateDirectory(dir);string file=System.IO.Path.Combine(dir,"session.txt");if(System.IO.File.Exists(file))System.IO.File.Delete(file);FieldInfo folder=typeof(CrashRecorder).GetField("folder",any);object was=folder.GetValue(null);folder.SetValue(null,dir);Exception err=null;
  System.Threading.Thread t=new System.Threading.Thread(()=>{try{((MethodInfo)f("CrashRecorder","WriteSession")).Invoke(null,null);}catch(Exception ex){err=ex;}});t.Start();t.Join(10000);folder.SetValue(null,was);Require(err==null&&System.IO.File.Exists(file)&&System.IO.File.ReadAllText(file).Contains("system "),"background threads: the crash recorder writes its session file from its own thread"+(err!=null?": "+err:""));}
 public static int Main(string[] args) {
  string modPath = args[0];
  Harmony quiet = new Harmony("verify.quiet");
  foreach (string n in new[] { "Log", "LogError", "LogWarning" })
   quiet.Patch(typeof(UnityEngine.Debug).GetMethod(n, new[] { typeof(object) }), prefix: new HarmonyMethod(typeof(VerifyHarmony).GetMethod("NoLog")));
  Assembly mod = typeof(CitiesStreetRacing.PursuitRules).Assembly;
  // verify.ps1 runs the parts side by side: "new k n" - every n-th of the V20_ and V21_ tests from the k-th, "only x" - those with x in their name, "rules" - the racer mode
  // and rule tests, "patches" - the rest. With no part named: all of it, one after the other.
  string part = args.Length > 1 ? args[1] : "";
  if (part == "" || part == "new" || part == "only") { List<MethodInfo> all = new List<MethodInfo>(); foreach (MethodInfo t in typeof(VerifyHarmony).GetMethods(BindingFlags.Static|BindingFlags.NonPublic|BindingFlags.Public)) if ((t.Name.StartsWith("V20_") || t.Name.StartsWith("V25_") || t.Name.StartsWith("V26_") || t.Name.StartsWith("V27_") || t.Name.StartsWith("V28_") || t.Name.StartsWith("V29_") || t.Name.StartsWith("V30_") || t.Name.StartsWith("V31_") || t.Name.StartsWith("V32_") || t.Name.StartsWith("V33_") || t.Name.StartsWith("V34_") || t.Name.StartsWith("V35_") || t.Name.StartsWith("V36_") || t.Name.StartsWith("V23_") || t.Name.StartsWith("V24_") || t.Name.StartsWith("V21_") || t.Name.StartsWith("V22_")) && (part != "only" || t.Name.IndexOf(args[2], StringComparison.Ordinal) >= 0)) all.Add(t); all.Sort((x, y) => string.CompareOrdinal(x.Name, y.Name));
   int from = part == "new" ? int.Parse(args[2]) : 0, step = part == "new" ? int.Parse(args[3]) : 1;
   for (int i = from; i < all.Count; i += step) { DateTime began = DateTime.UtcNow; try { all[i].Invoke(null, null); } catch (Exception ex) { Fail(all[i].Name + " threw: " + (ex.InnerException ?? ex)); } Console.WriteLine("time " + all[i].Name + " " + (DateTime.UtcNow - began).TotalSeconds.ToString("0.0") + " s"); }
   if (part == "new" || part == "only") { Console.WriteLine(failures == 0 ? "PASS" : "FAILED"); return failures == 0 ? 0 : 1; } }
  if (part == "rules") { foreach (Action t in new Action[] { RacerModeRules, () => Rules(mod) }) try { t(); } catch (Exception ex) { Fail("tests threw: " + ex); } Console.WriteLine(failures == 0 ? "PASS" : "FAILED"); return failures == 0 ? 0 : 1; }
  Harmony h = new Harmony("local.cities.streetracing");
  foreach (string t in new[] { "CitiesStreetRacing.Pursuits", "RoadDrama.CrashEngine", "CitiesStreetRacing.Street" }) {
   try { mod.GetType(t, true).GetMethod("Install", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static).Invoke(null, new object[] { h }); Console.WriteLine("OK   " + t + ".Install completed"); }
   catch (TargetInvocationException ex) { Fail(t + ".Install threw (the mod would log 'Load failed'): " + ex.InnerException); }
  }
  // v12: one mod entry and one loader in the merged assembly (two IUserMods: the game won't load the mod; two loaders run
  // in type order, which put Race Lab's before the crash engine and the classes were ready).
  int entries = 0, loaders = 0;
  foreach (Type t in mod.GetTypes()) { if (t.IsAbstract || t.IsInterface) continue; if (typeof(ICities.IUserMod).IsAssignableFrom(t)) entries++; if (typeof(ICities.ILoadingExtension).IsAssignableFrom(t)) loaders++; }
  Require(entries == 1 && loaders == 1, "merged assembly: " + entries + " IUserMod, " + loaders + " ILoadingExtension (one each)");
  // v12: Race Lab is in the same assembly now; its patches go on with its own Harmony id, as in the game.
  Harmony rl = new Harmony("local.cities.racelab");
  foreach (string t in new[] { "CitiesRaceLab.RaceDirector", "CitiesRaceLab.Incidents" }) {
   try { mod.GetType(t, true).GetMethod("Install", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static).Invoke(null, new object[] { rl }); Console.WriteLine("OK   " + t + ".Install completed"); }
   catch (TargetInvocationException ex) { Fail(t + ".Install threw (Race Lab would log 'Load failed'): " + ex.InnerException); }
  }
  foreach (string[] t in new[] { new[] { "CitiesStreetRacing.UiInput", "Install" }, new[] { "CitiesStreetRacing.CarShopCity", "Install" } }) {
   try { mod.GetType(t[0], true).GetMethod(t[1], BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static).Invoke(null, new object[] { h }); Console.WriteLine("OK   " + t[0] + "." + t[1] + " completed"); }
   catch (TargetInvocationException ex) { Fail(t[0] + "." + t[1] + " threw: " + ex.InnerException); }
  }
  // v19 racer mode: its patches, the drawing ones too (they go on when the mode is first used)
  try { RmHooks.Install(h); RmHooks.Drawing(); Console.WriteLine("OK   RmHooks.Install and Drawing completed"); Require(CitiesStreetRacing.RmPeople.Works, "racer mode: the hooks for people who are knocked over go on"); } catch (Exception ex) { Fail("RmHooks threw: " + ex); }
  if (part != "patches") try { RacerModeRules(); } catch (Exception ex) { Fail("racer mode tests threw: " + ex); }
  try { ThreadTests(mod); } catch (Exception ex) { Fail("thread tests threw: " + ex); }
  if (part != "patches") Rules(mod);
  try { LeagueSave(); } catch (Exception ex) { Fail("league save round trip threw: " + ex); }
  try { V7Tests(); } catch (Exception ex) { Fail("v7 tests threw: " + ex); }
  try { GroundTests(); } catch (Exception ex) { Fail("ground tests threw: " + ex); }
  try { V16Tests(); } catch (Exception ex) { Fail("v16 tests threw: " + ex); }
  try { V17DentTests(); } catch (Exception ex) { Fail("v17 dent tests threw: " + ex); }
  try { V17DentLookTests(); } catch (Exception ex) { Fail("v17 dent look tests threw: " + ex); }
  try { V17DentCostTests(); } catch (Exception ex) { Fail("v17 dent cost tests threw: " + ex); }
  try { V17ChaseTests(); } catch (Exception ex) { Fail("v17 chase tests threw: " + ex); }
  try { V17RunTests(); } catch (Exception ex) { Fail("v17 run tests threw: " + ex); }
  try { V18PlatformTests(); } catch (Exception ex) { Fail("v18 platform tests threw: " + ex); }
  try { V17ShowTests(); } catch (Exception ex) { Fail("v17 show tests threw: " + ex); }
  try { V16Reroute(); } catch (Exception ex) { Fail("v16 reroute threw: " + ex); }
  try { V9Tests(); } catch (Exception ex) { Fail("v9 tests threw: " + ex); }
  int pairs = 0;
  foreach (MethodBase original in Harmony.GetAllPatchedMethods()) {
   Patches info = Harmony.GetPatchInfo(original);
   foreach (Patch p in info.Prefixes) { if (p.owner == "verify.quiet") continue; pairs++; Check(original, p.PatchMethod, "prefix"); }
   foreach (Patch p in info.Postfixes) { pairs++; Check(original, p.PatchMethod, "postfix"); }
   foreach (Patch p in info.Finalizers) { pairs++; Check(original, p.PatchMethod, "finalizer"); }
   foreach (Patch p in info.Transpilers) { pairs++; Console.WriteLine("NOTE transpiler " + p.PatchMethod); }
  }
  Console.WriteLine("Checked " + pairs + " patch bindings; failures=" + failures);
  h.UnpatchAll("local.cities.streetracing"); rl.UnpatchAll("local.cities.racelab"); Console.WriteLine("OK   UnpatchAll completed");
  Console.WriteLine(failures == 0 ? "PASS" : "FAILED");
  return failures == 0 ? 0 : 1;
 }
 static void Check(MethodBase original, MethodInfo patch, string kind) {
  string where = kind + " " + patch.DeclaringType.Name + "." + patch.Name + " -> " + original.DeclaringType.Name + "." + original.Name;
  // Mono shares one body for every reference-type instantiation of a generic type, so a patch on
  // PrefabCollection<VehicleInfo>.Serialize also runs for NetInfo, BuildingInfo, ... (RaceLab save NRE).
  if (original.DeclaringType.IsGenericType) foreach (Type a in original.DeclaringType.GetGenericArguments()) if (!a.IsValueType) { Fail(where + ": original is on shared generic code (" + original.DeclaringType + ")"); break; }
  if (!patch.IsStatic) Fail(where + ": patch is not static");
  Type ret = original is MethodInfo ? ((MethodInfo)original).ReturnType : typeof(void);
  if (kind == "prefix" && patch.ReturnType != typeof(void) && patch.ReturnType != typeof(bool)) Fail(where + ": prefix returns " + patch.ReturnType);
  if (kind == "postfix" && patch.ReturnType != typeof(void) && patch.ReturnType != ret) Fail(where + ": postfix returns " + patch.ReturnType);
  ParameterInfo[] op = original.GetParameters();
  foreach (ParameterInfo p in patch.GetParameters()) {
   string n = p.Name; Type pt = Strip(p.ParameterType);
   if (n == "__instance") {
    if (original.IsStatic) Fail(where + ": __instance on static original");
    else if (!pt.IsAssignableFrom(original.DeclaringType) && !(original.DeclaringType.IsValueType && pt == original.DeclaringType)) Fail(where + ": __instance type " + pt + " vs " + original.DeclaringType);
    if (original.DeclaringType.IsValueType && !p.ParameterType.IsByRef) Console.WriteLine("WARN " + where + ": __instance of struct taken by value (copy; writes lost)");
    continue;
   }
   if (n == "__result") {
    if (ret == typeof(void)) Fail(where + ": __result on void original");
    else if (pt != ret && !pt.IsAssignableFrom(ret)) Fail(where + ": __result type " + pt + " vs " + ret);
    if (kind == "prefix" && !p.ParameterType.IsByRef) Console.WriteLine("WARN " + where + ": prefix __result not by ref (cannot set result)");
    continue;
   }
   if (n == "__state" || n == "__originalMethod" || n == "__args" || n == "__runOriginal") continue;
   if (n.StartsWith("___")) {
    string field = n.Substring(3);
    if (AccessTools.Field(original.DeclaringType, field) == null) Fail(where + ": no field " + field);
    continue;
   }
   if (n.StartsWith("__")) {
    int index;
    if (!int.TryParse(n.Substring(2), out index) || index < 0 || index >= op.Length) { Fail(where + ": bad positional " + n); continue; }
    if (Strip(op[index].ParameterType) != pt) Fail(where + ": " + n + " type " + pt + " vs " + op[index].ParameterType);
    continue;
   }
   ParameterInfo match = Array.Find(op, o => o.Name == n);
   if (match == null) { Fail(where + ": parameter '" + n + "' not found (original has: " + string.Join(",", Array.ConvertAll(op, o => o.ParameterType.Name + " " + o.Name)) + ")"); continue; }
   if (Strip(match.ParameterType) != pt) Fail(where + ": '" + n + "' type " + p.ParameterType + " vs " + match.ParameterType);
   if (match.ParameterType.IsByRef && !p.ParameterType.IsByRef && Strip(match.ParameterType).IsValueType && Strip(match.ParameterType).IsLayoutSequential && !Strip(match.ParameterType).IsPrimitive)
    Console.WriteLine("NOTE " + where + ": '" + n + "' original is ref, patch takes a copy (writes lost)");
   if (!match.ParameterType.IsByRef && p.ParameterType.IsByRef) Console.WriteLine("NOTE " + where + ": '" + n + "' patch is ref but original by value (writes change the argument)");
  }
  Console.WriteLine("ok   " + where);
 }
}
