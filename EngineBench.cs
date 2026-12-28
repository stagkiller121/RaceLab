using System;
using System.Collections.Generic;
using System.IO;
using CitiesStreetRacing;
using UnityEngine;
// Engine bench (not part of the mod): the racing engine's physics and driver on synthetic courses, no game needed.
//   bench.ps1            physics checks + every random car alone on the city sprint and the block circuit
//   bench.ps1 race       six-car races on the block circuit (contacts, overtakes, finishing order)
//   bench.ps1 trace N    step-by-step trace of car N on the city sprint
static class EngineBench {
 const float T=CarPhysics.StepSeconds;const int Sub=CarPhysics.SubSteps;
 static System.Random rng=new System.Random(Environment.GetEnvironmentVariable("SR_SEED")!=null?int.Parse(Environment.GetEnvironmentVariable("SR_SEED")):20261030); // SR_SEED: another set of cars and races
 static float U(){return (float)rng.NextDouble();}

 // ---- courses ----
 sealed class Gen {
  public readonly List<Vector3> C=new List<Vector3>();public readonly List<float> Pave=new List<float>(),Half=new List<float>();
  public Vector3 P;public float Yaw,H;float pave=5f,half=5f;
  public Gen(float pave,float half){this.pave=pave;this.half=half;P=Vector3.zero;Add();}
  Vector3 Fw(float y){return new Vector3(Mathf.Sin(y),0f,Mathf.Cos(y));}
  void Add(){C.Add(new Vector3(P.x,H,P.z));Pave.Add(pave);Half.Add(half);}
  public Gen Width(float p,float h){pave=p;half=h;return this;}
  public Gen Straight(float len,float grade=0f){int n=Math.Max(1,(int)(len/4f));for(int i=0;i<n;i++){P+=Fw(Yaw)*(len/n);H+=grade*len/n;Add();}return this;}
  // a junction turn: legs of `leg` metres either side of the node, quadratic corridor through it (like the game builder)
  public Gen Junction(float deg,float leg){Vector3 a=P,node=P+Fw(Yaw)*leg;float y2=Yaw+deg*Mathf.Deg2Rad;Vector3 b=node+Fw(y2)*leg;int n=Math.Max(2,Mathf.CeilToInt(2f*leg/4f));
   for(int i=1;i<=n;i++){float t=i/(float)n,u=1f-t;P=a*(u*u)+node*(2f*u*t)+b*(t*t);Add();}Yaw=y2;return this;}
  public Gen Arc(float deg,float radius){float total=deg*Mathf.Deg2Rad;int n=Math.Max(2,(int)(Math.Abs(total)*radius/4f));for(int i=0;i<n;i++){float y=Yaw+total/n*.5f;P+=Fw(y)*(Math.Abs(total)*radius/n);Yaw+=total/n;Add();}return this;}
  public static bool Dirt; // v12 rally: every point of the courses built now on a dirt road
  public bool Keep; // v15: a city car's course (the lane is the line)
  public RaceCourse Build(bool closed,int laps){RaceCourse k=new RaceCourse();k.KeepLane=Keep;for(int i=0;i<C.Count;i++)k.Add(C[i],C[i],Pave[i],Half[i],false,false,false,0,false,Dirt);k.Finish(closed,laps);return k;}
 }
 // a city sprint: blocks, junction turns both ways, an S, a hairpin, an avenue with sweepers, a hill with a crest
 static RaceCourse City(bool keep=false){Gen g=new Gen(5f,5f);g.Keep=keep;
  g.Straight(120).Junction(90,9).Straight(80).Junction(-90,9).Straight(60).Arc(-55,28).Arc(55,28).Straight(70).Junction(90,8)
   .Width(8f,8f).Straight(150).Arc(35,120).Straight(60).Arc(-40,90).Straight(100)
   .Width(5f,5f).Junction(-90,10).Straight(50,.09f).Straight(40,.09f).Straight(40,-.1f).Straight(50,-.08f).Straight(40)
   .Arc(180,13).Straight(90).Junction(90,9).Straight(60).Junction(90,9).Straight(140)
   .Width(3.5f,6.5f).Arc(-70,45).Straight(80).Arc(80,35).Straight(120);
  return g.Build(false,1);}
 // a block circuit: four right-hand junction turns round a 100 x 160 m block
 static RaceCourse Block(int laps){Gen g=new Gen(5f,5f);g.P=new Vector3(0,0,9);g.C.Clear();g.Pave.Clear();g.Half.Clear();g.Straight(0);
  g.Straight(142).Junction(90,9).Straight(82).Junction(90,9).Straight(142).Junction(90,9).Straight(82).Junction(90,9);return g.Build(true,laps);}
 static RaceCourse Line(float len){return new Gen(6f,6f).Straight(len).Build(false,1);}
 static RaceCourse Circle(float radius){Gen g=new Gen(6f,6f);g.Arc(360,radius);return g.Build(true,3);}

 // ---- cars ----
 static RacerStats Stats(int cls){RacerClass k=RacerRules.Defaults()[cls];RacerStats s=RacerRules.Roll(k,cls,U(),U(),U(),U());RacerRules.Setup(s,U(),U(),U(),U());return s;}
 static Vector3 Size(int cls){bool van=cls==0&&U()<.15f;return van?new Vector3(2f,2.1f,5.4f):new Vector3(1.75f+.25f*U(),1.3f+.25f*U()-(cls==3?.12f:0f),4.2f+.8f*U());}
 sealed class Car {public CarSetup C;public CarState St=new CarState();public DriverState D=new DriverState();public RacerStats Rs;public int Cls,Id;}
 static Car Make(int cls,int id){Car c=new Car{Cls=cls,Id=id,Rs=Stats(cls)};c.C=CarSetup.Roll(c.Rs,Size(cls),0f,0f,U);return c;}
 static void Start(Car c,RaceCourse k,int at,float lat){c.St.Hint=at;Vector3 d=k.D[at];Vector3 p=k.C[at]+k.R[at]*lat;CarPhysics.Place(c.C,c.St,k,p,Mathf.Atan2(d.x,d.z),0f);RaceDriver.Prepare(c.D,c.C,k,c.Rs,.9f+.1f*U());c.D.Id=(ushort)(c.Id+1);}

 sealed class Run {public float Time,MaxErr,MaxSlip,MaxLat,MaxBrake,Dist,Hits,HardHits,AirSteps,Worst;public bool Nan,Done;public string Why="";}
 static Run Drive(Car c,RaceCourse k,float until,int maxSteps,bool trace,Action<CarState> each=null){Run r=new Run();List<Obstacle> none=new List<Obstacle>();float dt=T/Sub;
  for(int step=0;step<maxSteps;step++){RaceDriver.Plan(c.D,c.C,c.St,k,none);RaceDriver.Boost(c.D,c.St);
   for(int i=0;i<Sub;i++){RaceDriver.Control(c.D,c.C,c.St,k,dt);CarPhysics.Step(c.C,c.St,k,dt);float hit=RaceDriver.Walls(c.C,c.St,k,Slack(c));if(hit>.5f){r.Hits++;if(hit>2f)r.HardHits++;r.Worst=Math.Max(r.Worst,hit);}
    if(float.IsNaN(c.St.U)||float.IsNaN(c.St.Pos.x)||float.IsNaN(c.St.Y)||float.IsNaN(c.St.R)){r.Nan=true;r.Why="NaN at step "+step;return r;}
    if(c.St.RolledOver){r.Why="ROLLED OVER at "+c.D.S.ToString("F0")+" m";Rolled++;r.Dist=c.D.S;return r;}
    r.MaxLat=Math.Max(r.MaxLat,Math.Abs(c.St.Ay));r.MaxBrake=Math.Max(r.MaxBrake,-c.St.Ax);r.MaxSlip=Math.Max(r.MaxSlip,Math.Abs(c.St.Slip)*Mathf.Rad2Deg);}
   if(c.St.Air)r.AirSteps++;if(each!=null)each(c.St);
   int h=c.St.Hint;float frac=Mathf.Clamp01((c.D.S-k.S[h])/Math.Max(.1f,k.S[Math.Min(k.Count-1,h+1)]-k.S[h]));float err=Math.Abs(c.D.Lat-(k.LineAt(h,frac)));if(c.St.U>3f)r.MaxErr=Math.Max(r.MaxErr,err);
   if(trace)Console.WriteLine(string.Format("{0,4} s={1,7:F1} v={2,5:F1} km/h={3,4:F0} lat={4,5:F2} line={5,5:F2} slip={6,5:F1} ay={7,5:F1} ax={8,5:F1} thr={9:F2} brk={10:F2} steer={11,5:F3} plan={12,5:F1} pitch={13,5:F2} roll={14,5:F2} y-road={15,5:F2}{16}",
     step,c.D.S,c.St.U,c.St.U*3.6f,c.D.Lat,k.LineAt(h,frac),c.St.Slip*Mathf.Rad2Deg,c.St.Ay/9.81f,c.St.Ax/9.81f,c.St.Throttle,c.St.Brake,c.St.Steer,c.D.Profile[k.At(h,c.D.S)],c.St.Pitch*Mathf.Rad2Deg,c.St.Roll*Mathf.Rad2Deg,c.St.Y-k.C[h].y,(c.St.Air?" AIR":"")+string.Format(" yaw={0:F0} rev={1:F1} fwd={2:F1} dir={3} esc={4:F1}",Mathf.Atan2(Vector3.Dot(c.St.Fw,k.R[h]),Vector3.Dot(c.St.Fw,k.D[h]))*57.3f,c.D.Reversing,c.D.TurnFwd,c.D.TurnDir,c.D.Escape)));
   if(c.D.S>=until){r.Done=true;r.Time=(step+1)*T;break;}}
  r.Dist=c.D.S;return r;}

 static void Physics(){
  Console.WriteLine("== physics checks ==");
  // straight line: 0 -> 90% top, then full braking
  RaceCourse line=Line(2400);
  foreach(int cls in new[]{0,1,2,3}){Car c=Make(cls,0);Start(c,line,2,0f);float dt=T/Sub,t=0f,t90=-1f;List<Obstacle> none=new List<Obstacle>();
   while(t<60f){RaceDriver.Control(c.D,c.C,c.St,line,dt);c.St.ThrottleCmd=1f;c.St.BrakeCmd=0f;CarPhysics.Step(c.C,c.St,line,dt);t+=dt;if(t90<0f&&c.St.U>=c.C.Vtop*.9f)t90=t;if(c.St.U>=c.C.Vtop*.995f||t90>0&&t>t90+20f)break;}
   float v0=c.St.U,s0=c.D.S;float tb=0f;while(c.St.U>.2f&&tb<20f){RaceDriver.Control(c.D,c.C,c.St,line,dt);c.St.ThrottleCmd=0f;c.St.BrakeCmd=1f;CarPhysics.Step(c.C,c.St,line,dt);tb+=dt;}
   float sb=c.D.S-s0;float decel=v0*v0/(2f*Math.Max(.1f,sb));
   Console.WriteLine(string.Format("{0,-7} {1}: top {2:F1} m/s ({3:F0} km/h), 0-90% {4:F1} s; braking from {5:F1} m/s in {6:F1} m = {7:F2} g (limit est {8:F2} g){9}",
    RacerRules.Defaults()[cls].Name,c.C.Describe(),c.C.Vtop,c.C.Vtop*3.6f,t90,v0,sb,decel/9.81f,CarPhysics.BrakeLimit(c.C)/9.81f,c.St.Lock?" (locked)":""));}
  // skidpad: how fast round a 30 m circle against the predicted limit
  foreach(int cls in new[]{0,1,2,3}){Car c=Make(cls,0);RaceCourse ring=Circle(30f);Start(c,ring,2,0f);Run r=Drive(c,ring,ring.LapLength*2.5f,400,false);
   Console.WriteLine(string.Format("skidpad {0,-7}: lap {1:F1} s, max lateral {2:F2} g (limit est {3:F2} g), max off-line {4:F2} m, slip {5:F1} deg, hits {6}{7}",
    RacerRules.Defaults()[cls].Name,r.Time/2.5f,r.MaxLat/9.81f,CarPhysics.LateralLimit(c.C,15f)/9.81f,r.MaxErr,r.MaxSlip,r.Hits,r.Nan?" NaN":""));}}

 static void Solo(string name,RaceCourse k,float until,int cars){
  Console.WriteLine("== "+name+": "+cars+" random cars alone, "+k.Count+" points, "+until.ToString("F0")+" m ==");
  float worstErr=0f;int hits=0,hard=0,nan=0,unfinished=0;float sumTime=0f;
  for(int i=0;i<cars;i++){int cls=i%4;Car c=Make(cls,i);Start(c,k,1,0f);Run r=Drive(c,k,until,2000,Environment.GetEnvironmentVariable("SR_TRACE")==name.Substring(0,4)+i); // SR_TRACE=city8: trace car 8 of the city sprint
   worstErr=Math.Max(worstErr,r.MaxErr);hits+=(int)r.Hits;hard+=(int)r.HardHits;if(r.Nan)nan++;if(!r.Done)unfinished++;else sumTime+=r.Time;
   Console.WriteLine(string.Format("{0,2} {1,-7} {2,-78} {3,6:F1} s avg {4,5:F1} km/h  off-line {5,4:F2} m  slip {6,4:F1}  lat {7:F2} g  brake {8:F2} g  hits {9}/{10} (worst {11:F1} m/s)  air {12}{13}",
    i,RacerRules.Defaults()[cls].Name,c.C.Describe(),r.Time,r.Done?until/r.Time*3.6f:0f,r.MaxErr,r.MaxSlip,r.MaxLat/9.81f,r.MaxBrake/9.81f,r.Hits,r.HardHits,r.Worst,r.AirSteps,(c.D.Style>0?"  style "+RaceDriver.Styles[c.D.Style]+" "+(c.D.SlideAngle*57.3f).ToString("0")+" deg feel "+c.D.SlideFeel.ToString("0.00")+" catch "+c.D.SlideCatch.ToString("0.00"):"")+(r.Nan?"  "+r.Why:r.Done?"":"  DNF at "+r.Dist.ToString("F0"))));}
  Console.WriteLine(string.Format("   => worst off-line {0:F2} m, kerb hits {1} (hard {2}), NaN {3}, unfinished {4}, mean time {5:F1} s, handbrake turns {6}, loose moments {7}, rolled over {8}",worstErr,hits,hard,nan,unfinished,sumTime/Math.Max(1,cars-unfinished),RaceDriver.HandbrakePulls,RaceDriver.Moments,Rolled));Rolled=0;RaceDriver.HandbrakePulls=0;RaceDriver.Moments=0;}

 // v14 track memory: the same cars alone on the same course, round after round - the course learns from every pass
 // (SR_NOLEARN=1 to compare). Per round: mean time, spins, hard knocks, the memory's knowledge and mean speed factor.
 static void Learn(int rounds,string which){RaceCourse k=which=="city"?City():Block(2);float until=which=="city"?k.FinishAt-2f:k.FinishAt;int cars=8,seed=Environment.GetEnvironmentVariable("SR_SEED")!=null?int.Parse(Environment.GetEnvironmentVariable("SR_SEED")):20261030;
  Console.WriteLine("== learn: "+cars+" cars alone on the "+which+", "+rounds+" rounds, memory "+(TrackMemory.Learning?"on":"off")+" ==");
  for(int round=1;round<=rounds;round++){rng=new System.Random(seed);float sum=0f;int done=0,spins=0,hard=0,drifting=0;float slid=0f;
   for(int i=0;i<cars;i++){Car c=Make(i%4,i);Start(c,k,1,0f);Run r=Drive(c,k,until,2400,false);if(r.Done){sum+=r.Time;done++;}spins+=c.D.Spins;hard+=(int)r.HardHits;if(c.D.Style>0)drifting++;}
   TrackMemory m=TrackMemory.For(k);float f=0f,dr=0f;int inc=0;if(m!=null){for(int b=0;b<m.Bins;b++){f+=m.Speed[b];dr+=m.Drift[b];inc+=m.Incidents[b];}f/=m.Bins;dr/=m.Bins;}
   Console.WriteLine(string.Format("round {0,2}: mean {1,6:F2} s  finished {2}/{3}  spins {4,2}  hard knocks {5,3}  | memory: knowledge {6:P0}  speed x{7:F3}  drift {8:+0.000;-0.000}  incidents {9}",round,sum/Math.Max(1,done),done,cars,spins,hard,m!=null?m.Knowledge:0f,f,dr,inc));}}

 // v14 drifting: rear-drive cars without traction control, all of them drifters, alone on the city sprint and the block
 // circuit - drift seconds, the longest single drift, spins, time
 static void DriftRuns(int cars){foreach(string which in new[]{"city","block"}){RaceCourse k=which=="city"?City():Block(2);float until=which=="city"?k.FinishAt-2f:k.FinishAt;
   float total=0f,longest=0f,sumLong=0f,time=0f;int spins=0,done=0,made=0,guard=0;
   while(made<cars&&guard++<2000){Car c=Make(2,made);if(c.C.Drive!=Drivetrain.Rear||c.C.Traction)continue;Start(c,k,1,0f);if(c.D.Style==0)RaceDriver.Slides(c.D,c.C);made++;
    Run r=Drive(c,k,until,2400,false);total+=c.D.DriftTotal;longest=Math.Max(longest,c.D.DriftLongest);sumLong+=c.D.DriftLongest;spins+=c.D.Spins;if(r.Done){done++;time+=r.Time;}}
   Console.WriteLine(string.Format("drift {0,-5}: {1} drifters  drifting {2,6:F1} s total ({3:F1} s each)  longest {4:F1} s (mean longest {5:F1} s)  spins {6}  finished {7}/{1}  mean {8:F1} s",which,made,total,total/Math.Max(1,made),longest,sumLong/Math.Max(1,made),spins,done,time/Math.Max(1,done)));}}

 // v15 damage that changes the driving: the same cars on the city sprint whole, with a bent front-left wheel (toe
 // 1.5 deg, its brake at half), a soft front-left (a slow puncture half down) and both - time, how far off the line,
 // kerb hits, the hardest stop
 static int BentOff=Environment.GetEnvironmentVariable("SR_BENTOFF")!=null?int.Parse(Environment.GetEnvironmentVariable("SR_BENTOFF")):0; // 1 toe, 2 brake, 4 the driver's steering damage
 static void BentRuns(int cars){RaceCourse k=City();float until=k.FinishAt-2f;string[] names={"whole","bent wheel","slow puncture","both"};
  foreach(int how in new[]{0,1,2,3}){int seed=Environment.GetEnvironmentVariable("SR_SEED")!=null?int.Parse(Environment.GetEnvironmentVariable("SR_SEED")):20261030;rng=new System.Random(seed);
   int hits=0,nan=0,dnf=0,done=0;float sum=0f,err=0f,brake=0f;
   for(int i=0;i<cars;i++){Car c=Make(i%4,i);Start(c,k,1,0f);
    Action<CarState> hurt=st=>{if((how&1)!=0){if((BentOff&1)==0)st.Toe[0]=.018f;if((BentOff&2)==0)st.BrakeMul[0]=.7f;}if((how&2)!=0){st.Grip[0]=1f-.35f*.5f;st.CrrMul[0]=1f+2.5f*.5f;st.Sag[0]=.035f*.5f;}};hurt(c.St);if((how&1)!=0&&(BentOff&4)==0)c.D.SteerDmg=.5f*.68f; /* (as RaceEngine: the driver knows the corner is hurt) */
    Run r=Drive(c,k,until,4000,false,hurt);hits+=(int)r.Hits;if(r.Nan)nan++;if(!r.Done)dnf++;else{sum+=r.Time;done++;}err=Math.Max(err,r.MaxErr);brake=Math.Max(brake,r.MaxBrake);}
   Console.WriteLine(string.Format("bent {0,-14}: {1} cars  mean {2:F1} s  off the line max {3:F2} m  kerb hits {4}  hardest stop {5:F1} m/s2  NaN {6}  unfinished {7}",names[how],cars,sum/Math.Max(1,done),err,hits,brake,nan,dnf));}}

 // v17 dents that cost performance (RaceEngine.Folded): the same cars whole, then with the nose folded, a side caved
 // in, the tail crushed, and all of it - the time, and what it costs against whole. On the city sprint (corners: grip
 // decides) and flat out down 2.5 km of straight (the most a fold can cost: power, drag and nitro decide)
 static void FoldedRuns(int cars){foreach(string which in new[]{"city","straight"}){RaceCourse k=which=="city"?City():Line(2500);float until=which=="city"?k.FinishAt-2f:2400f,whole=0f;string[] names={"whole","nose 0.3","nose 0.55","left side 0.24","tail 0.3","tail 0.55","all of it"};
  float[][] crush={new float[5],new[]{.3f,0f,0f,0f,0f},new[]{.55f,0f,0f,0f,0f},new[]{0f,0f,.24f,0f,0f},new[]{0f,.3f,0f,0f,0f},new[]{0f,.55f,0f,0f,0f},new[]{.55f,.55f,.24f,0f,0f}};
  for(int how=0;how<names.Length;how++){int seed=Environment.GetEnvironmentVariable("SR_SEED")!=null?int.Parse(Environment.GetEnvironmentVariable("SR_SEED")):20261030;rng=new System.Random(seed);
   int hits=0,nan=0,dnf=0,done=0,boosts=0;float sum=0f,hot=0f,fast=0f,dt=T/Sub;float[] cr=crush[how];List<Obstacle> none=new List<Obstacle>();
   for(int i=0;i<cars;i++){Car c=Make(i%4,i);Start(c,k,1,0f);bool ok=false,bad=false;float top=0f;
    // a step as RaceEngine.Step has it: the parts (whole here), the fold, the plan, power and top speed, the fold's cut of that
    for(int step=0;step<4000&&!ok&&!bad;step++){c.C.CdA=c.C.CdA0;c.D.EngineDmg=0f;c.St.Toe[0]=c.St.Toe[1]=0f;RaceEngine.Folded(cr,0f,0f,c.D,c.C,c.St);RaceDriver.Plan(c.D,c.C,c.St,k,none);RaceDriver.Boost(c.D,c.St);RaceEngine.FoldedTop(cr,c.D,c.St);
     for(int q=0;q<Sub&&!bad;q++){RaceDriver.Control(c.D,c.C,c.St,k,dt);CarPhysics.Step(c.C,c.St,k,dt);if(RaceDriver.Walls(c.C,c.St,k,Slack(c))>.5f)hits++;bad=float.IsNaN(c.St.U)||float.IsNaN(c.St.Pos.x)||c.St.RolledOver;}
     hot=Math.Max(hot,c.D.Heat);top=Math.Max(top,c.St.U);if(c.D.S>=until){ok=true;sum+=(step+1)*T;done++;}}
    boosts+=c.D.Boosts;fast+=top;if(bad)nan++;else if(!ok)dnf++;}
   float mean=sum/Math.Max(1,done);if(how==0)whole=mean;
   Console.WriteLine(string.Format("folded {9,-8} {0,-15}: {1} cars  mean {2:F1} s ({3:+0.0;-0.0}%)  top {10:F1} m/s  nitro boosts {4}  hottest {5:F2}  kerb hits {6}  NaN or rolled {7}  unfinished {8}",names[how],cars,mean,whole>0f?(mean/whole-1f)*100f:0f,boosts,hot,hits,nan,dnf,which,fast/Math.Max(1,cars)));}}}

 // v15 traffic on the engine: the same cars on the city sprint as racers, then as city cars (their lane kept, 50 km/h,
 // calm: no battles, rough stuff or mistakes) - how far from the lane, how fast, kerb hits
 static void CivilRuns(int cars){foreach(bool civil in new[]{false,true}){RaceCourse k=City(civil);float until=k.FinishAt-2f;int seed=Environment.GetEnvironmentVariable("SR_SEED")!=null?int.Parse(Environment.GetEnvironmentVariable("SR_SEED")):20261030;rng=new System.Random(seed);
   int hits=0,nan=0,dnf=0,done=0;float sum=0f,err=0f,top=0f,lat=0f;
   for(int i=0;i<cars;i++){Car c=Make(i%4,i);Start(c,k,1,0f);if(civil){c.D.Civil=true;c.D.Cap=13.9f;c.D.NitroCapacity=c.D.NitroTank=0f;RaceDriver.Character(c.D,c.C,Persona.Clean);}
    float fast=0f;Run r=Drive(c,k,until,4000,false,st=>fast=Math.Max(fast,st.U));hits+=(int)r.Hits;if(r.Nan)nan++;if(!r.Done)dnf++;else{sum+=r.Time;done++;}err=Math.Max(err,r.MaxErr);top=Math.Max(top,fast);lat=Math.Max(lat,r.MaxLat);}
   Console.WriteLine(string.Format("civil {0,-7}: {1} cars  off the line max {2:F2} m  top {3:F1} m/s  max sideways {4:F1} m/s2  kerb hits {5}  NaN {6}  unfinished {7}  mean {8:F1} s",civil?"city":"racers",cars,err,top,lat,hits,nan,dnf,sum/Math.Max(1,done)));}}

 // v15 road collision: the city sprint plain, then with lamp posts along both pavements every 20 m and parked cars in
 // the kerb lane on the straights - the same cars on both; hits (kerb, walls and things), posts snapped, time
 static RaceCourse StreetCourse;
 // v15 drawn height (user: "the tires seem to sink into the road"): a lap of the city sprint - how far below the game's
 // flat drawn road the felt surface (crown, drains, manholes) puts the wheels: what used to be drawn sunk (now added back
 // in RaceEngine.Write). The bench has no road types, so no banking (in the game: up to 6% of the way out on fast roads)
 static void Sink(){RaceCourse k=City();rng=new System.Random(9);Car c=Make(1,0);Start(c,k,1,0f);float sum=0f,most=0f,body=0f,bLo=9f,bHi=-9f;int n=0;
  Drive(c,k,k.FinishAt-2f,2400,false,st=>{if(st.Air)return;float sh=(st.Shape[0]+st.Shape[1]+st.Shape[2]+st.Shape[3])*.25f;sum+=sh;n++;most=Math.Max(most,sh);
   float felt=(st.Road[0]+st.Road[1]+st.Road[2]+st.Road[3])*.25f,b=st.Y-felt;body+=b;bLo=Math.Min(bLo,b);bHi=Math.Max(bHi,b);});
  Console.WriteLine(string.Format("sink city sprint: the felt road below the drawn road - mean {0:F3} m, worst {1:F3} m; body over the road (drawn sway) mean {2:F3} m, {3:F3} to {4:F3} m",sum/Math.Max(1,n),most,body/Math.Max(1,n),bLo,bHi));}
 // v15 elevated roads (user: "the racers not being able to go up the elevated highway, they all stop at a certain point
 // like there's something blocking their way"): a ramp up 16 m onto a deck, with what the game puts there - a pillar
 // (a building: NetNode.m_building) under the deck's middle every 40 m, from the ground up to under the deck, and city
 // blocks at ground level beside it, under the deck's edge - how many get to the end, how fast, the hits
 static void RampRuns(int cars){RaceCourse plain=new Gen(7f,7f).Straight(80).Straight(200,.08f).Straight(320).Build(false,1);RoadCollision.Extra.Clear();
  for(int i=0;i<plain.LapPoints;i++){Vector3 cp=plain.C[i],rr=plain.R[i],d=plain.D[i];if(cp.y<3f)continue;float yaw=Mathf.Atan2(d.x,d.z)*Mathf.Rad2Deg;
   if(i%10==0){RoadThing p=RoadCollision.MakeBox(cp,yaw,new Vector2(1.2f,1.2f),1e7f,float.MaxValue,RoadCollision.Building);p.Y0=0f;p.Y1=cp.y-1.2f;RoadCollision.Extra.Add(p);}
   if(i%25==5&&cp.y>9f){RoadThing b=RoadCollision.MakeBox(cp+rr*9f,yaw,new Vector2(5f,8f),1e7f,float.MaxValue,RoadCollision.Building);b.Y0=0f;b.Y1=cp.y-3f;RoadCollision.Extra.Add(b);}}
  int things=RoadCollision.Extra.Count;RaceCourse deck=new Gen(7f,7f).Straight(80).Straight(200,.08f).Straight(320).Build(false,1);RoadCollision.Extra.Clear();
  // and the control: a block standing across the deck at the deck's own height (still a wall: nobody gets past it)
  {int w=plain.LapPoints-30;Vector3 cp=plain.C[w],d=plain.D[w];RoadThing b=RoadCollision.MakeBox(cp,Mathf.Atan2(d.x,d.z)*Mathf.Rad2Deg,new Vector2(12f,3f),1e7f,float.MaxValue,RoadCollision.Building);b.Y0=cp.y-2f;b.Y1=cp.y+10f;RoadCollision.Extra.Add(b);}
  RaceCourse blocked=new Gen(7f,7f).Straight(80).Straight(200,.08f).Straight(320).Build(false,1);RoadCollision.Extra.Clear();
  foreach(int run in new[]{0,1,2}){bool on=run==1;RaceCourse k=run==0?plain:run==1?deck:blocked;float until=k.FinishAt-2f;rng=new System.Random(20261104);int hits=0,dnf=0,done=0,before=RoadCollision.Hits;float sum=0f,far=0f;
   for(int i=0;i<cars;i++){Car c=Make(i%4,i);Start(c,k,1,0f);Run r=Drive(c,k,until,1600,false);hits+=(int)r.Hits;if(!r.Done){dnf++;far=Math.Max(far,c.D.S);}else{sum+=r.Time;done++;}}
   Console.WriteLine(string.Format("ramp {0,-24}: {1} cars  wall/thing hits {2}  building contacts {3}  unfinished {4}{5}  mean {6:F1} s",run==2?"control: block on the deck":on?"with "+things+" pillars/blocks":"plain",cars,hits,RoadCollision.Hits-before,dnf,dnf>0?" (furthest "+far.ToString("F0")+" m of "+k.FinishAt.ToString("F0")+")":"",sum/Math.Max(1,done)));}}
 // v15 nav: lamp posts and trees in a road's median (on the centre line, a hair either side of it, as CS1's avenues
 // carry them) every 24 m - how long the racers sit still (under 2 m/s after the start), the room the planner gets
 static void MedianRuns(int cars){RaceCourse plain=City();RoadCollision.Extra.Clear();System.Random pr=new System.Random(7);
  for(int i=4;i<plain.LapPoints-4;i+=6){Vector3 cp=plain.C[i],rr=plain.R[i];RoadCollision.Extra.Add(RoadCollision.MakePost(cp+rr*((float)pr.NextDouble()*.1f-.05f),.2f,float.MaxValue,RoadCollision.Tree));}
  int things=RoadCollision.Extra.Count;RaceCourse withThings=City();RoadCollision.Extra.Clear();
  float minRoom=float.MaxValue;int pinched=0;for(int i=0;i<withThings.LapPoints;i++){float w=withThings.Hi[i]-withThings.Lo[i];minRoom=Math.Min(minRoom,w);if(w<2.5f)pinched++;}
  Console.WriteLine("median posts "+things+": planning room min "+minRoom.ToString("F2")+" m, "+pinched+"/"+withThings.LapPoints+" points under 2.5 m");
  foreach(bool on in new[]{false,true}){RaceCourse k=on?withThings:plain;float until=k.FinishAt-2f;rng=new System.Random(20261030);
   int hits=0,nan=0,dnf=0,done=0;float sum=0f,still=0f;int before=RoadCollision.Hits;
   for(int i=0;i<cars;i++){Car c=Make(i%4,i);Start(c,k,1,0f);float t=0f,dtS=T;int seen=RoadCollision.Hits,shown=0;Run r=Drive(c,k,until,3000,false,st=>{t+=dtS;if(t>4f&&st.U<2f){still+=dtS;if(Environment.GetEnvironmentVariable("SR_MTRACE")=="3")Console.WriteLine(string.Format("  still car {0} {1} s={2:F0} lat={3:F2} lo={4:F2} hi={5:F2} touch={6:F1} rev={7} stuck={8:F1} thr={9:F2} brk={10:F2}",i,on?"posts":"plain",c.D.S,c.D.Lat,k.Lo[st.Hint],k.Hi[st.Hint],st.ThingTouch,st.Reverse,c.D.Stuck,st.ThrottleCmd,st.BrakeCmd));}
    if(on&&i==int.Parse(Environment.GetEnvironmentVariable("SR_TCAR")??"0")&&Environment.GetEnvironmentVariable("SR_MTRACE")=="2"&&c.D.S>float.Parse(Environment.GetEnvironmentVariable("SR_TS0")??"360")&&c.D.S<float.Parse(Environment.GetEnvironmentVariable("SR_TS1")??"470")){int h=st.Hint;Console.WriteLine(string.Format("  t={0:F1} s={1:F1} lat={2:F2} lo={3:F2} hi={4:F2} line={5:F2} v={6:F1} yaw={7:F2} thr={8:F2} brk={9:F2} steer={10:F2} rev={11} touch={12:F1} stuck={13:F1} reversing={14:F1} esc={15:F1}",t,c.D.S,c.D.Lat,k.Lo[h],k.Hi[h],k.O[h],st.U,Mathf.Atan2(Vector3.Dot(st.Fw,k.R[h]),Vector3.Dot(st.Fw,k.D[h])),st.ThrottleCmd,st.BrakeCmd,st.SteerCmd,st.Reverse,st.ThingTouch,c.D.Stuck,c.D.Reversing,c.D.Escape));}
    if(on&&RoadCollision.Hits>seen&&shown<6&&Environment.GetEnvironmentVariable("SR_MTRACE")=="1"){shown++;int h=st.Hint;Console.WriteLine(string.Format("  car {0} contact at s={1:F0} lat={2:F2} lo={3:F2} hi={4:F2} line={5:F2} v={6:F1} k={7:F4} delta={8:F2} blocked={9:F1}",i,c.D.S,c.D.Lat,k.Lo[h],k.Hi[h],k.O[h],st.U,k.K[h],c.D.DeltaTarget,c.D.Blocked));}seen=RoadCollision.Hits;});hits+=(int)r.Hits;if(r.Nan)nan++;if(!r.Done)dnf++;else{sum+=r.Time;done++;}}
   Console.WriteLine(string.Format("median {0,-6}: {1} cars  hits {2}  thing contacts {3}  sat still {4:F1} s total  NaN {5}  unfinished {6}  mean {7:F1} s",on?"posts":"plain",cars,hits,RoadCollision.Hits-before,still,nan,dnf,sum/Math.Max(1,done)));}}
 static void StreetRuns(int cars){RaceCourse plain=City();RoadCollision.Extra.Clear();int parked=0;
  for(int i=4;i<plain.LapPoints-4;i+=5){Vector3 cp=plain.C[i],rr=plain.R[i];float half=plain.Wall[i]-RaceCourse.Kerb;
   RoadCollision.Extra.Add(RoadCollision.MakePost(cp+rr*(half-.5f),.15f,7f,RoadCollision.Post));RoadCollision.Extra.Add(RoadCollision.MakePost(cp-rr*(half-.5f),.15f,7f,RoadCollision.Post));
   if(i%35==4&&Math.Abs(plain.K[i])<1f/400f&&plain.Pave[i]>4f){Vector3 d=plain.D[i];RoadCollision.Extra.Add(RoadCollision.MakeBox(cp+rr*(plain.Pave[i]-1.1f),Mathf.Atan2(d.x,d.z)*Mathf.Rad2Deg,new Vector2(.9f,2.2f),1300f,float.MaxValue,RoadCollision.Parked));parked++;}}
  int things=RoadCollision.Extra.Count;RaceCourse withThings=City();RoadCollision.Extra.Clear();StreetCourse=withThings;
  foreach(bool on in new[]{false,true}){RaceCourse k=on?withThings:plain;float until=k.FinishAt-2f;int seed=Environment.GetEnvironmentVariable("SR_SEED")!=null?int.Parse(Environment.GetEnvironmentVariable("SR_SEED")):20261030;rng=new System.Random(seed);
   int hits=0,hard=0,nan=0,dnf=0;float sum=0f;int done=0,before=RoadCollision.Hits;
   for(int i=0;i<cars;i++){Car c=Make(i%4,i);Start(c,k,1,0f);Run r=Drive(c,k,until,2400,false);hits+=(int)r.Hits;hard+=(int)r.HardHits;if(r.Nan)nan++;if(!r.Done)dnf++;else{sum+=r.Time;done++;}}
   Console.WriteLine(string.Format("street {0,-28}: {1} cars  kerb/wall/thing hits {2} (hard {3})  thing contacts {4}  posts snapped {5}  NaN {6}  unfinished {7}  mean {8:F1} s",
    on?"with "+things+" things ("+parked+" parked)":"plain",cars,hits,hard,RoadCollision.Hits-before,k.Broken,nan,dnf,sum/Math.Max(1,done)));}}

 // v9: the spun car's room past the kerb (off: SR_NOESCAPE=1)
 static bool NoEscape;
 static float Slack(Car c){return !NoEscape&&c.D.Escape>0f?RaceDriver.EscapeRoom:0f;}
 // a hill run (v9): a long 8% climb, two bends over the top, a long 8% descent - what the hills do to each car
 static RaceCourse HillRun(){Gen g=new Gen(5f,5f);g.Straight(80).Straight(320,.08f).Arc(60,60).Straight(80).Arc(-60,60).Straight(320,-.08f).Straight(150);return g.Build(false,1);}
 static void HillRuns(){RaceCourse k=HillRun();float dt=T/Sub;List<Obstacle> none=new List<Obstacle>();
  Console.WriteLine("== hill run: 320 m at 8% up, bends, 320 m at 8% down ("+k.FinishAt.ToString("F0")+" m) ==");float sumUp=0f,sumDown=0f;int n=12;
  for(int i=0;i<n;i++){int cls=i%4;Car c=Make(cls,i);Start(c,k,1,0f);float t=0f,tUp0=-1f,tUp1=-1f,vTop=0f,tDn0=-1f,tDn1=-1f,vMaxDn=0f;
   for(int step=0;step<900&&c.D.S<k.FinishAt-2f;step++){RaceDriver.Plan(c.D,c.C,c.St,k,none);RaceDriver.Boost(c.D,c.St);
    for(int q=0;q<Sub;q++){RaceDriver.Control(c.D,c.C,c.St,k,dt);CarPhysics.Step(c.C,c.St,k,dt);RaceDriver.Walls(c.C,c.St,k,Slack(c));t+=dt;float sNow=c.D.S;
     if(tUp0<0f&&sNow>=80f)tUp0=t;if(tUp1<0f&&sNow>=400f){tUp1=t;vTop=c.St.U;}if(tDn0<0f&&sNow>=606f)tDn0=t;if(tDn1<0f&&sNow>=926f)tDn1=t;if(tDn0>=0f&&tDn1<0f)vMaxDn=Math.Max(vMaxDn,c.St.U);}}
   float up=tUp1-tUp0,dn=tDn1-tDn0;sumUp+=up;sumDown+=dn;
   Console.WriteLine(string.Format("{0,2} {1,-7} {2,4:F0} W/kg {3,5:F0} kg  top {4,4:F0} km/h  climb {5,5:F1} s (over the top {6,4:F0} km/h)  descent {7,5:F1} s (fastest {8,4:F0} km/h){9}",i,RacerRules.Defaults()[cls].Name,c.C.Power/c.C.Mass,c.C.Mass,c.C.Vtop*3.6f,up,vTop*3.6f,dn,vMaxDn*3.6f,c.C.Traction?"":c.C.Diff>1.01f?"  LSD":"  open diff"));}
  Console.WriteLine(string.Format("   => mean climb {0:F1} s, mean descent {1:F1} s",sumUp/n,sumDown/n));}
 // a police PIT (v10: RaceEngine.Kick, 6 m/s sideways and a 7 rad/s spin from the rear quarter) on each car at speed
 // on the city sprint's first straight: does it spin, how much time does it cost, does it go on
 static float PitV=Environment.GetEnvironmentVariable("SR_PITV")!=null?float.Parse(Environment.GetEnvironmentVariable("SR_PITV"),System.Globalization.CultureInfo.InvariantCulture):6f,PitR=Environment.GetEnvironmentVariable("SR_PITR")!=null?float.Parse(Environment.GetEnvironmentVariable("SR_PITR"),System.Globalization.CultureInfo.InvariantCulture):7f;
 static void Pit(){RaceCourse k=City();float dt=T/Sub;List<Obstacle> none=new List<Obstacle>();int n=12,spun=0,dnf=0;float lostSum=0f;
  Console.WriteLine("== a police PIT at speed (sideways "+PitV+" m/s, spin "+PitR+" rad/s) ==");
  for(int i=0;i<n;i++){float[] t=new float[2];float maxSlip=0f,speedAt=0f;int hits=0;bool done=true;
   for(int run=0;run<2;run++){rng=new System.Random(777+i);Car c=Make(i%4,i);Start(c,k,1,0f);float time=0f;bool kicked=run==0;
    for(int step=0;step<900&&c.D.S<k.FinishAt-2f;step++){RaceDriver.Plan(c.D,c.C,c.St,k,none);RaceDriver.Boost(c.D,c.St);
     if(!kicked&&c.D.S>70f){kicked=true;speedAt=c.St.U;float side=i%2==0?1f:-1f;c.St.V+=PitV*side;c.St.R+=PitR*side;}
     for(int q=0;q<Sub;q++){RaceDriver.Control(c.D,c.C,c.St,k,dt);CarPhysics.Step(c.C,c.St,k,dt);float h=RaceDriver.Walls(c.C,c.St,k,Slack(c));if(run==1&&h>2f)hits++;if(run==1&&c.D.S<200f)maxSlip=Math.Max(maxSlip,Math.Abs(c.St.Slip)*Mathf.Rad2Deg);}time+=T;
     if(run==1&&kicked&&Environment.GetEnvironmentVariable("SR_TRACE")=="pit"+i&&step<140){int hh=c.St.Hint;Console.WriteLine(string.Format("{0,4} s={1,6:F1} u={2,5:F1} v={3,5:F1} lat={4,5:F1} yaw={5,5:F0} slip={6,4:F0} thr={7:F2} brk={8:F2} steer={9,5:F2} turn={10} rev={11:F1} fwd={12:F1} wrong={13} esc={14:F1} vtr={15:F1} free={16} thrC={17:F2} plan={18:F1} wall={19:F1} lo={20:F1} hi={21:F1}",step,c.D.S,c.St.U,c.St.V,c.D.Lat,Mathf.Atan2(Vector3.Dot(c.St.Fw,k.R[hh]),Vector3.Dot(c.St.Fw,k.D[hh]))*57.3f,c.St.Slip*57.3f,c.St.Throttle,c.St.Brake,c.St.Steer,c.D.TurnDir,c.D.Reversing,c.D.TurnFwd,c.D.WrongWay?1:0,c.D.Escape,c.D.VTraffic,c.D.Free,c.St.ThrottleCmd,c.D.Profile[k.At(hh,c.D.S)],k.Wall[hh],k.Lo[hh],k.Hi[hh]));}}
    t[run]=time;if(run==1&&c.D.S<k.FinishAt-2f){done=false;int hh=c.St.Hint;Console.WriteLine(string.Format("   stuck: s {0:F0} lat {1:F1} yaw {2:F0} u {3:F1} turn {4} rev {5:F1} fwd {6:F1} escape {7:F1} stuckfor {8:F1} finished {9} tip {10:F2} rolled {11} air {12}",c.D.S,c.D.Lat,Mathf.Atan2(Vector3.Dot(c.St.Fw,k.R[hh]),Vector3.Dot(c.St.Fw,k.D[hh]))*57.3f,c.St.U,c.D.TurnDir,c.D.Reversing,c.D.TurnFwd,c.D.Escape,c.D.Stuck,c.D.Finished,c.St.Tip,c.St.RolledOver,c.St.Air));}}
   float lost=t[1]-t[0];if(maxSlip>45f)spun++;if(!done)dnf++;else lostSum+=lost;
   Console.WriteLine(string.Format("{0,2} {1,-7} at {2,4:F0} km/h: slip up to {3,4:F0} deg, {4}, kerb hits {5}",i,RacerRules.Defaults()[i%4].Name,speedAt*3.6f,maxSlip,done?"lost "+lost.ToString("F1")+" s":"DID NOT FINISH",hits));}
  Console.WriteLine(string.Format("   => spun round (over 45 deg) {0} of {1}, didn't finish {2}, mean time lost {3:F1} s",spun,n,dnf,lostSum/Math.Max(1,n-dnf)));}
 // ---- rally (v12): the city sprint on tarmac, all on dirt with road tyres, all on dirt with gravel tyres - the same 12
 // cars: times, hard kerb hits, cars that spun round (slip past 60 degrees), the worst slip, unfinished, broken numbers ----
 static void Rally(){Console.WriteLine("== rally: the city sprint on tarmac and on dirt ==");
  foreach(int mode in new[]{0,1,2}){Gen.Dirt=mode>0;RaceCourse k=City();Gen.Dirt=false;rng=new System.Random(77);int hits=0,nan=0,dnf=0,spun=0;float sum=0f,maxSlip=0f;
   for(int i=0;i<12;i++){Car c=Make(i%4,i);c.C.DirtTyres=mode==2;Start(c,k,1,0f);Run r=Drive(c,k,k.FinishAt-2f,2000,false);hits+=(int)r.HardHits;if(r.Nan)nan++;if(!r.Done)dnf++;else sum+=r.Time;maxSlip=Math.Max(maxSlip,r.MaxSlip);if(r.MaxSlip>60f)spun++;}
   Console.WriteLine(string.Format("{0,-20} mean {1,5:F1} s, hard kerb hits {2}, spun round {3}, worst slip {4:F0} deg, unfinished {5}, NaN {6}",mode==0?"tarmac":mode==1?"dirt, road tyres":"dirt, gravel tyres",sum/Math.Max(1,12-dnf),hits,spun,maxSlip,dnf,nan));}}
 // v28 dirt tracks: loops laid out by chance with earth jumps - every car alone (laps, jumps, how long in the air), then six at a time.
 static int DirtOn,Helps;static RaceCourse DirtCourse(int seed,int surface,int laps){Func<float,float,float> hills=(x,z)=>1.6f*Mathf.Sin(x*.021f)+1.2f*Mathf.Cos(z*.017f);for(int t=0;t<400;t++){DirtLoop l=DirtPlan.Lay(Vector3.zero,hills,(x,z)=>true,new System.Random(seed*1000+t));if(l!=null)return l.Course("dirt",surface,laps,hills);}return null;}
 static void Dirt(){Console.WriteLine("== dirt tracks ==");foreach(int surface in new[]{1,2}){int hits=0,dnf=0,nan=0,jumps=0,mounds=0;float sum=0f,most=0f,slip=0f,far=0f;for(int i=0;i<16;i++){RaceCourse k=DirtCourse(i,surface,2);if(k==null){Console.WriteLine("no track "+i);continue;}mounds+=k.Piled.Count*2;rng=new System.Random(77+i);Car c=Typed("rally",1+i%3,TypeSize(7),i);Start(c,k,1,0f);int air=0;Run r=Drive(c,k,k.FinishAt,3000,false,st=>{if(st.Air){if(air==0)jumps++;air++;most=Math.Max(most,air*T);far=Math.Max(far,st.Y-k.C[Mathf.Clamp(st.Hint,0,k.Count-1)].y);}else air=0;});hits+=(int)r.HardHits;if(r.Nan)nan++;if(!r.Done)dnf++;else sum+=r.Time/k.LapLength/2f*1000f;slip=Math.Max(slip,r.MaxSlip);}
   Console.WriteLine(string.Format("surface {0}: {1:F1} s a km, hard hits {2}, unfinished {3}, NaN {4}, worst slip {5:F0} deg, {6} jumps over {7} mounds, longest {8:F2} s, {9:F1} m high",surface,sum/Math.Max(1,16-dnf),hits,dnf,nan,slip,jumps,mounds,most,far));DirtOn=surface;Helps=0;Race(false,8,0f);DirtOn=0;Console.WriteLine("=> helped back by the marshals: "+Helps);}}
 // police in pursuit (v11): a racer on the city sprint chased by three units on its course - the lead goes for the PIT,
 // the flanker for the shove, the third gets past to block; contacts and the police's kicks as in the game (CarContact,
 // RaceDriver.PoliceContact), each unit told where its target is as the engine does (RaceEngine.Aim). Caught as in the
 // game (Pursuits.Tick): slower than 0.7 m a step for 3 s with two units within 18 m on two sides of it; gone: 150 m
 // clear for 15 s; or it finishes.
 static void Pursuit(){RaceCourse k=City();float dt=T/Sub;int trials=12,caught=0,gone=0,finished=0,pits=0,shoves=0,hard=0;float catchSum=0f;
  Console.WriteLine("== police in pursuit on the city sprint: a racer 100 m ahead of three units ==");
  for(int tr=0;tr<trials;tr++){rng=new System.Random(900+tr);Car r=Make(tr%4,0);Start(r,k,30,0f);
   List<Car> cops=new List<Car>();for(int u=0;u<3;u++){Car p=Police(u+1);Start(p,k,4+u*4,u==1?1.6f:u==2?-1.6f:0f);RaceDriver.Prepare(p.D,p.C,k,p.Rs,.97f+.03f*U());RaceDriver.Character(p.D,p.C,Persona.Veteran);p.D.NitroCapacity=p.D.NitroTank=0f;
    p.D.Police=true;p.D.Target=r.D.Id;p.D.Role=u;p.D.Team=99;cops.Add(p);}
   List<Car> all=new List<Car>{r};all.AddRange(cops);float stopped=0f,unseen=0f,t=0f,ringed=0f,still=0f;Vector3 stillAt=r.St.Pos;string outcome="";int myPits=0,myShoves=0,myHard=0;bool trace=Environment.GetEnvironmentVariable("SR_TRACE")=="pursuit"+tr;
   for(int step=0;step<520&&outcome=="";step++){
    foreach(Car p in cops){p.D.TargetS=r.D.S;p.D.TargetLat=r.D.Lat;p.D.TargetV=Math.Max(0f,r.St.U);p.D.TargetKnown=true;}
    foreach(Car c in all){List<Obstacle> obs=new List<Obstacle>();foreach(Car o in all){if(o==c)continue;int oh=o.St.Hint;obs.Add(new Obstacle{S=o.D.S,Lat=o.D.Lat,Along=Vector3.Dot(o.St.Velocity,k.D[oh]),LatVel=Vector3.Dot(o.St.Velocity,k.R[oh]),Half=o.C.HalfWidth,HalfLen=o.C.HalfLength,Racer=true,Delta=o.D.Delta,Id=o.D.Id,Team=o.D.Team});}
     RaceDriver.Plan(c.D,c.C,c.St,k,obs);RaceDriver.Boost(c.D,c.St);}
    for(int q=0;q<Sub;q++){foreach(Car c in all){RaceDriver.Control(c.D,c.C,c.St,k,dt);CarPhysics.Step(c.C,c.St,k,dt);float h=RaceDriver.Walls(c.C,c.St,k,Slack(c));if(h>3f&&c!=r)myHard++;}
     for(int i=0;i<all.Count;i++)for(int j=i+1;j<all.Count;j++){Car a=all[i],b=all[j];Vector3 n;float depth;if(!EngineRules.Overlap(a.St.Pos,a.St.Fw,a.C.HalfLength,a.C.HalfWidth,b.St.Pos,b.St.Fw,b.C.HalfLength,b.C.HalfWidth,out n,out depth))continue;
      Vector3 cp=CarContact.Point(a.St.Pos,a.St.Fw,a.C.HalfLength,a.C.HalfWidth,b.St.Pos,b.St.Fw,b.C.HalfLength,b.C.HalfWidth);float slide;CarContact.Resolve(a.C,a.St,b.C,b.St,n,depth,cp,out slide);
      Car cop=a.D.Police&&a.D.Target==b.D.Id?a:b.D.Police&&b.D.Target==a.D.Id?b:null;if(cop==null)continue;Car tgt=cop==a?b:a;Vector3 dv;float spin;
      int hit=RaceDriver.PoliceContact(cop.D,cop.C,cop.St,tgt.C,tgt.St,cp,out dv,out spin);if(hit==0)continue;if(hit==1)myPits++;else myShoves++;}
     foreach(Car p in cops)if(p.D.PushKind!=0)RaceDriver.Pushing(p.D,p.C,p.St,r.C,r.St,dt);}
    t+=T;float nearest=float.MaxValue;int close=0,sides=0;foreach(Car p in cops){Vector3 dl=p.St.Pos-r.St.Pos;float dd=dl.magnitude;nearest=Math.Min(nearest,dd);if(dd<18f){close++;float lz=Vector3.Dot(dl,r.St.Fw),lx=Vector3.Dot(dl,r.St.Rt);sides|=lz>=0f?1:2;if(Math.Abs(lx)>3f)sides|=lx>0f?4:8;}}
    int cover=0;for(int m=sides;m!=0;m>>=1)cover+=m&1;
    unseen=nearest<150f?0f:unseen+T;stopped=Math.Abs(r.St.U)<.7f/T&&close>=2?stopped+T:0f;if(cover<2&&stopped>=3f)stopped=2.9f;
    if(trace){Console.Write(string.Format("{0,4} racer s={1,6:F0} v={2,5:F1} slip={3,4:F0} |",step,r.D.S,r.St.U,r.St.Slip*57.3f));foreach(Car p in cops)Console.Write(string.Format(" {0} s={1,6:F0} v={2,5:F1} lat={3,5:F1} {4}",p.D.Role,p.D.S,p.St.U,p.D.Lat,RaceDriver.Tactics[p.D.Tactic]));Console.WriteLine(string.Format(" | racer lat {0:F1}",r.D.Lat));}
    {int ring=0,rs2=0;float near2=float.MaxValue;foreach(Car p in cops){Vector3 dl=p.St.Pos-r.St.Pos;float dd=dl.magnitude;near2=Math.Min(near2,dd);if(dd<PursuitRules.RingReach){ring++;float lz=Vector3.Dot(dl,r.St.Fw),lx=Vector3.Dot(dl,r.St.Rt);rs2|=lz>1.5f?1:lz< -1.5f?2:0;if(Math.Abs(lx)>1.2f)rs2|=lx>0f?4:8;}}int rsides=0;for(int m=rs2;m!=0;m>>=1)rsides+=m&1; // v13: the game's new arrests
     ringed=PursuitRules.Surrounded(ring,rsides,r.St.Speed)?ringed+T:0f;if((r.St.Pos-stillAt).magnitude>PursuitRules.StillReach){stillAt=r.St.Pos;still=0f;}else still+=T;if(ringed>=PursuitRules.RingSeconds||PursuitRules.StuckBeside(still,near2))stopped=3f;}
    if(stopped>=3f){outcome="caught";caught++;catchSum+=t;}else if(unseen>=15f){outcome="got away";gone++;}else if(r.D.S>=k.FinishAt-2f){outcome="made the finish";finished++;}}
   if(outcome=="")outcome="still going";pits+=myPits;shoves+=myShoves;hard+=myHard;
   Console.WriteLine(string.Format("{0,2} {1,-7} {2,-16} at {3,5:F0} s  PITs {4}  shoves {5}  police kerb hits {6}  racer {7:F0} m along",tr,RacerRules.Defaults()[tr%4].Name,outcome,t,myPits,myShoves,myHard,r.D.S));}
  Console.WriteLine(string.Format("   => caught {0} of {1} (mean {2:F0} s), got away {3}, made the finish {4}; PITs {5}, shoves {6}, police kerb hits {7}",caught,trials,catchSum/Math.Max(1,caught),gone,finished,pits,shoves,hard));}
 // a police unit's car: a tuner-class body with ABS, traction control and a limited-slip diff
 static Car Police(int id){Car c=new Car{Cls=1,Id=100+id,Rs=RacerRules.Police(U(),U(),U())};c.C=CarSetup.Roll(c.Rs,Size(1),0f,0f,U);c.C.Abs=true;c.C.Traction=true;c.C.Diff=Math.Max(c.C.Diff,3f);return c;}
 // a car spun round on a narrow road (v9): how long until it's going again (60 m on), for headings across the road
 static void Spin(){RaceCourse k=new Gen(3.2f,3.2f).Straight(500).Build(false,1);int at=25;float s0=k.S[at],total=0f;int stuck=0;
  Console.WriteLine("== spun round on a 7 m road (kerb to kerb): seconds to get 60 m on ==");
  foreach(float deg in new[]{70f,90f,110f,135f,160f,180f,-90f,-135f})for(int cls=0;cls<4;cls++){Car c=Make(cls,cls);Start(c,k,at,0f);float yaw=Mathf.Atan2(k.D[at].x,k.D[at].z)+deg*Mathf.Deg2Rad;
   CarPhysics.Place(c.C,c.St,k,k.C[at],yaw,0f);RaceDriver.Escapes=0;Run r=Drive(c,k,s0+60f,200,Environment.GetEnvironmentVariable("SR_TRACE")=="spin"+deg+"/"+cls);if(!r.Done)stuck++;else total+=r.Time;
   Console.WriteLine(string.Format("{0,5:F0} deg {1,-7} {2}  kerb hits {3} (worst {4:F1} m/s), turn-rounds {5}",deg,RacerRules.Defaults()[cls].Name,r.Done?r.Time.ToString("F1")+" s":"STUCK at "+(r.Dist-s0).ToString("F0")+" m",r.Hits,r.Worst,RaceDriver.Escapes));}
  Console.WriteLine(string.Format("   => stuck {0} of 32, mean {1:F1} s to get going",stuck,total/Math.Max(1,32-stuck)));}
 public static int Main(string[] args){
  string mode=args.Length>0?args[0]:"";if(Environment.GetEnvironmentVariable("SR_NOLEARN")=="1")TrackMemory.Learning=false;if(Environment.GetEnvironmentVariable("SR_NOREAL14")=="1")CarPhysics.Real14=false;if(Environment.GetEnvironmentVariable("SR_NOMIND")=="1")RaceMind.On=false;if(Environment.GetEnvironmentVariable("SR_NOROADS")=="1"){RaceCourse.SmoothRoads=false;RaceCourse.RoadRealism=false;}if(Environment.GetEnvironmentVariable("SR_NOTHINGS")=="1")RoadCollision.On=false;if(Environment.GetEnvironmentVariable("SR_NOCONTACT15")=="1")CarContact.Real15=false;if(Environment.GetEnvironmentVariable("SR_NODAMAGE15")=="1")RaceEngine.Damage15=false;if(Environment.GetEnvironmentVariable("SR_NOTOUCH15")=="1")RaceDriver.Touches15=false;if(Environment.GetEnvironmentVariable("SR_NIGHT")=="1")RaceDriver.Dark=1f;if(Environment.GetEnvironmentVariable("SR_TOUCHOFF15")!=null)RaceDriver.Touch15Off=int.Parse(Environment.GetEnvironmentVariable("SR_TOUCHOFF15"));if(Environment.GetEnvironmentVariable("SR_CONTACTOFF15")!=null)CarContact.Off15=int.Parse(Environment.GetEnvironmentVariable("SR_CONTACTOFF15"));AppDomain.CurrentDomain.ProcessExit+=(o,ev)=>{if(CarContact.Snags+CarContact.Locks>0)Console.WriteLine("contact v15: wheel snags "+CarContact.Snags+" sub-steps, bumper locks "+CarContact.Locks);if(RaceDriver.Late>0)Console.WriteLine("v15 reaction: cars noticed a step late "+RaceDriver.Late);};if(Environment.GetEnvironmentVariable("SR_REALOFF15")!=null){RaceCourse.RealOff=int.Parse(Environment.GetEnvironmentVariable("SR_REALOFF15"));if((RaceCourse.RealOff&64)!=0)RaceCourse.SmoothRoads=false;}if(Environment.GetEnvironmentVariable("SR_REALOFF")!=null)CarPhysics.Real14Off=int.Parse(Environment.GetEnvironmentVariable("SR_REALOFF"));if(Environment.GetEnvironmentVariable("SR_NOINSET")=="1")TrackMemory.UseInset=false;if(Environment.GetEnvironmentVariable("SR_NODRIFT2")=="1")RaceDriver.DriftPredict=false;if(Environment.GetEnvironmentVariable("SR_NOHB")=="1")RaceDriver.HandbrakeTurns=false;if(Environment.GetEnvironmentVariable("SR_NOFADE")=="1")CarPhysics.BrakeFade=false;if(Environment.GetEnvironmentVariable("SR_NOCATCH")=="1")RaceDriver.CatchAssist=false;if(Environment.GetEnvironmentVariable("SR_NOSTYLE")=="1")RaceDriver.DriftStyles=false;if(Environment.GetEnvironmentVariable("SR_NOPLANE")=="1")CarPhysics.PlaneBody=false;if(Environment.GetEnvironmentVariable("SR_NODIFF")=="1")CarPhysics.Diffs=false;NoEscape=Environment.GetEnvironmentVariable("SR_NOESCAPE")=="1";if(Environment.GetEnvironmentVariable("SR_NOTURN")=="1")RaceDriver.TurnRounds=false;
  if(Environment.GetEnvironmentVariable("SR_NOGEARS")=="1")CarPhysics.GearsOn=false;if(Environment.GetEnvironmentVariable("SR_NOWEIGHT")=="1")CarPhysics.AirUp=CarPhysics.AirDown=1f;if(Environment.GetEnvironmentVariable("SR_NOTEMP")=="1")CarPhysics.TyreTemps=false;if(Environment.GetEnvironmentVariable("SR_NOTIP")=="1")CarPhysics.Tipping=false;if(Environment.GetEnvironmentVariable("SR_NOEARLY")=="1")RaceDriver.ThinkAhead=false;
  {string pg=Environment.GetEnvironmentVariable("SR_PUSH");if(pg!=null)RaceDriver.PushGrip=float.Parse(pg,System.Globalization.CultureInfo.InvariantCulture);string tc=Environment.GetEnvironmentVariable("SR_TAP");if(tc!=null)RaceDriver.TapChance=float.Parse(tc,System.Globalization.CultureInfo.InvariantCulture);}
  {string rk=Environment.GetEnvironmentVariable("SR_RECKLESS"),ts=Environment.GetEnvironmentVariable("SR_TOPSCALE");if(rk!=null)RaceDriver.Reckless=float.Parse(rk,System.Globalization.CultureInfo.InvariantCulture);if(ts!=null)CarSetup.TopScale=float.Parse(ts,System.Globalization.CultureInfo.InvariantCulture);
   string fr=Environment.GetEnvironmentVariable("SR_FREEDOM"),hl=Environment.GetEnvironmentVariable("SR_HILLS");if(fr!=null)RaceDriver.Freedom=float.Parse(fr,System.Globalization.CultureInfo.InvariantCulture);if(hl!=null)CarPhysics.Hills=float.Parse(hl,System.Globalization.CultureInfo.InvariantCulture);
   Console.WriteLine("recklessness "+RaceDriver.Reckless+", top speed x"+CarSetup.TopScale+", freedom "+RaceDriver.Freedom+", hills "+CarPhysics.Hills+(CarPhysics.Diffs?"":", no diffs")+(NoEscape?", no escape room":""));}
  if(mode=="trace"){int n=args.Length>1?int.Parse(args[1]):0;RaceCourse k=args.Length>2&&args[2]=="block"?Block(2):City();Car c=null;for(int i=0;i<=n;i++)c=Make(i%4,i);Start(c,k,1,0f);Console.WriteLine(c.C.Describe());Drive(c,k,k.FinishAt-2f,args.Length>3?int.Parse(args[3]):900,true);return 0;}
  // trace the first rear-drive car without traction control (class 2 = muscle) on the block circuit
  if(mode=="rwd"){RaceCourse k=args.Length>2&&args[2]=="city"?City():Block(2);Car c=Make(2,0);int guard=0;while((c.C.Drive!=Drivetrain.Rear||c.C.Traction)&&guard++<200)c=Make(2,0);Start(c,k,1,0f);Console.WriteLine(c.C.Describe());Drive(c,k,k.FinishAt,args.Length>1?int.Parse(args[1]):60,true);return 0;}
  if(mode=="learn"){Learn(args.Length>1?int.Parse(args[1]):10,args.Length>2?args[2]:"block");return 0;}
  if(mode=="drift"){DriftRuns(args.Length>1?int.Parse(args[1]):8);return 0;}
  if(mode=="bent"){BentRuns(args.Length>1?int.Parse(args[1]):12);return 0;}
  if(mode=="folded"){FoldedRuns(args.Length>1?int.Parse(args[1]):12);return 0;}
  if(mode=="civil"){CivilRuns(args.Length>1?int.Parse(args[1]):12);return 0;}
  if(mode=="street"){StreetRuns(args.Length>1?int.Parse(args[1]):12);return 0;}
  if(mode=="sink"){Sink();return 0;}
  if(mode=="ramp"){RampRuns(args.Length>1?int.Parse(args[1]):6);return 0;}
  if(mode=="median"){MedianRuns(args.Length>1?int.Parse(args[1]):8);return 0;}
  if(mode=="hills"){HillRuns();return 0;}
  if(mode=="types"){Types();return 0;}
  // speeds [class]: ten cars of one class from a standstill, flat out on a straight - the sprinters ahead early, the
  // long-geared ones coming back (gearing character, time at 100 m and 400 m, speed at 1200 m)
  // duel [class]: the same car twice, as a sprinter (+0.8) and long-geared (-0.8), alone on the city sprint - who is ahead
  // at each twelfth of it
  if(mode=="duel"){int cls=args.Length>1?int.Parse(args[1]):1;RaceCourse k=City();float dt=T/Sub;List<Obstacle> none=new List<Obstacle>();
   for(int pair=0;pair<6;pair++){float[][] at=new float[2][];for(int w=0;w<2;w++){rng=new System.Random(600+pair);RacerStats rs=Stats(cls);rng=new System.Random(700+pair);CarSetup cs=CarSetup.Roll(rs,Size(cls),0f,0f,U);
     float sp=w==0?.8f:-.8f,s0=cs.Sprint; // the same car with only its character changed
     cs.Vtop*=(1f-.065f*sp)/(1f-.065f*s0);cs.LowForce*=(1f+.22f*sp)/(1f+.22f*s0);cs.Power*=(1f+.17f*sp)/(1f+.17f*s0);cs.MuF*=(1f+.04f*sp)/(1f+.04f*s0);cs.MuR*=(1f+.04f*sp)/(1f+.04f*s0);cs.CdA*=(1f+.06f*sp)/(1f+.06f*s0);cs.Sprint=sp;cs.Gearing();cs.Derive();
     Car c=new Car{Cls=cls,Id=w,Rs=rs,C=cs};Start(c,k,1,0f);at[w]=new float[12];float t=0f;int mark=0;
     for(int step=0;step<900&&c.D.S<k.FinishAt-2f;step++){RaceDriver.Plan(c.D,c.C,c.St,k,none);RaceDriver.Boost(c.D,c.St);for(int q=0;q<Sub;q++){RaceDriver.Control(c.D,c.C,c.St,k,dt);CarPhysics.Step(c.C,c.St,k,dt);RaceDriver.Walls(c.C,c.St,k);t+=dt;while(mark<12&&c.D.S>=(mark+1)*(k.FinishAt-2f)/12f){at[w][mark]=t;mark++;}}}}
    string line="";for(int m=0;m<12;m++)line+=at[0][m]<=at[1][m]?"S":"L";Console.WriteLine(string.Format("pair {0}: ahead at each twelfth (S sprinter, L long-geared): {1}   finish {2:F1} / {3:F1} s",pair,line,at[0][11],at[1][11]));}
   return 0;}
  // turnback: (1) a police unit facing back up a wide road (16 m) turns round (a U-turn) against a racer's three-point
  // turn; (2) a unit on the other carriageway (14 m across) crosses over onto the racer's side and chases a racer that
  // has just gone past it at 25 m/s
  if(mode=="turnback"){float dt=T/Sub;List<Obstacle> none=new List<Obstacle>();RaceCourse wide=new Gen(8f,8f).Straight(700).Build(false,1);
   foreach(bool police in new[]{true,false}){rng=new System.Random(31);Car c=police?Police(1):Make(1,0);Start(c,wide,40,0f);if(police){c.D.Police=true;c.D.Team=99;}
    Vector3 d0=wide.D[40];CarPhysics.Place(c.C,c.St,wide,wide.C[40]+wide.R[40]*-4f,Mathf.Atan2(-d0.x,-d0.z),12f);float t=0f,s0=wide.S[40];bool round=false;float tRound=0f;
    for(int step=0;step<60&&c.D.S<s0+60f;step++){RaceDriver.Plan(c.D,c.C,c.St,wide,none);RaceDriver.Boost(c.D,c.St);for(int q=0;q<Sub;q++){RaceDriver.Control(c.D,c.C,c.St,wide,dt);CarPhysics.Step(c.C,c.St,wide,dt);RaceDriver.Walls(c.C,c.St,wide,c.D.Escape>0f?RaceDriver.EscapeRoom:0f);t+=dt;
      if(!round&&Vector3.Dot(c.St.Fw,wide.D[c.St.Hint])>.8f){round=true;tRound=t;}}}
    Console.WriteLine(string.Format("{0}: facing back at 12 m/s on a 16 m road - round in {1:F1} s, 60 m on down the road in {2}",police?"police U-turn   ":"racer 3-point   ",round?tRound:-1f,c.D.S>=s0+60f?t.ToString("F1")+" s":"(not in 35 s)"));}
   {rng=new System.Random(41);RaceCourse k=new Gen(5f,5f).Straight(1200).Build(false,1);Car r=Make(1,0);Start(r,k,60,0f);r.St.U=25f;Car p=Police(1);
    Vector3 dk=k.D[50];Vector3 pos=k.C[50]+k.R[50]*14f;int fk,fa;RaceCourse way=CrossOvers.Build(pos,-dk,20f,k,k.At(50,k.S[50]+12f),900f,out fk,out fa);
    if(way==null){Console.WriteLine("crossing over: no way built");return 1;}float shift=way.S[fa]-k.S[fk];p.St.Hint=0;CarPhysics.Place(p.C,p.St,way,pos,Mathf.Atan2(-dk.x,-dk.z),20f);RaceDriver.Prepare(p.D,p.C,way,p.Rs,.98f);RaceDriver.Character(p.D,p.C,Persona.Veteran);
    p.D.Police=true;p.D.Team=99;p.D.Target=r.D.Id;p.D.Role=0;float t=0f,tJoin=-1f,worst=0f;
    for(int step=0;step<70;step++){p.D.TargetS=r.D.S+shift;p.D.TargetLat=r.D.Lat;p.D.TargetV=r.St.U;p.D.TargetKnown=true;
     RaceDriver.Plan(r.D,r.C,r.St,k,none);RaceDriver.Boost(r.D,r.St);RaceDriver.Plan(p.D,p.C,p.St,way,none);RaceDriver.Boost(p.D,p.St);
     for(int q=0;q<Sub;q++){RaceDriver.Control(r.D,r.C,r.St,k,dt);CarPhysics.Step(r.C,r.St,k,dt);RaceDriver.Walls(r.C,r.St,k);RaceDriver.Control(p.D,p.C,p.St,way,dt);CarPhysics.Step(p.C,p.St,way,dt);{float wk=RaceDriver.Walls(p.C,p.St,way);if(wk>worst){worst=wk;Console.WriteLine(string.Format("   knock {0:F1} m/s at s {1:F0} (join at {2:F0}) lat {3:F1} u {4:F1} slip {5:F0}",wk,p.D.S,way.S[fa],p.D.Lat,p.St.U,p.St.Slip*57.3f));}}t+=dt;if(tJoin<0f&&p.D.S>=way.S[fa])tJoin=t;}}
    Console.WriteLine(string.Format("crossing over: {0} m of way built, on the racer's road after {1:F1} s, then {2:F0} m behind it after {3:F0} s (unit {4:F0} km/h, racer {5:F0} km/h), hardest kerb knock {6:F1} m/s",(int)way.S[fa],tJoin,r.D.S+shift-p.D.S,t,p.St.U*3.6f,r.St.U*3.6f,worst));}
   return 0;}
  // wreck: 16 random cars alone on the city sprint with five wrecks standing on the racing line - touches, the worst
  // closing speed, how far over each car already was 20 m before a wreck, time (SR_NOEARLY=1: without the early look)
  if(mode=="wreck"){RaceCourse k=City();float dt=T/Sub;float[] at={180f,420f,700f,1000f,1350f};int touches=0,hard=0,unfinished=0;float worst=0f,sumTime=0f,sumOver=0f;int overN=0;
   for(int i=0;i<16;i++){Car c=Make(i%4,i);Start(c,k,1,0f);List<Obstacle> obs=new List<Obstacle>();bool[] hit=new bool[at.Length];float t=0f;
    for(int step=0;step<900&&c.D.S<k.FinishAt-2f;step++){obs.Clear();foreach(float s in at){int j=k.At(0,s);obs.Add(new Obstacle{S=s,Lat=k.O[j],Along=0f,LatVel=0f,Half=.95f,HalfLen=2.3f});}
     RaceDriver.Plan(c.D,c.C,c.St,k,obs);RaceDriver.Boost(c.D,c.St);
     if(i==0&&Environment.GetEnvironmentVariable("SR_WRECKLOG")=="2"&&c.D.S>100f&&c.D.S<200f){int hh=c.St.Hint;Console.WriteLine(string.Format("  s {0,6:F1} lat {1,5:F2} line {2,5:F2} dT {3,5:F2} d {4,5:F2} u {5,5:F1} vtr {6,5:F1} free {7} urg {8:F2} lo {9:F1} hi {10:F1} steer {11:F2}",c.D.S,c.D.Lat,k.LineAt(hh,0f),c.D.DeltaTarget,c.D.Delta,c.St.U,c.D.VTraffic,c.D.Free,c.D.Urgency,k.Lo[hh],k.Hi[hh],c.St.Steer));}
     for(int q=0;q<Sub;q++){RaceDriver.Control(c.D,c.C,c.St,k,dt);CarPhysics.Step(c.C,c.St,k,dt);RaceDriver.Walls(c.C,c.St,k,c.D.Escape>0f?RaceDriver.EscapeRoom:0f);t+=dt;
      for(int w=0;w<at.Length;w++){int j=k.At(c.St.Hint,at[w]);Vector3 p=k.C[j]+k.R[j]*k.O[j];Vector3 n;float depth;
       if(EngineRules.Overlap(c.St.Pos,c.St.Fw,c.C.HalfLength,c.C.HalfWidth,p,k.D[j],2.3f,.95f,out n,out depth)){Vector3 cp=CarContact.Point(c.St.Pos,c.St.Fw,c.C.HalfLength,c.C.HalfWidth,p,k.D[j],2.3f,.95f);float slide,imp;float cl=CarContact.Hit(c.C,c.St,Vector3.zero,0f,n,depth,cp,out slide,out imp);
        if(!hit[w]&&cl>.3f){hit[w]=true;touches++;if(cl>3f)hard++;worst=Math.Max(worst,cl);if(cl>3f&&Environment.GetEnvironmentVariable("SR_WRECKLOG")=="1")Console.WriteLine(string.Format("   car {0} hit wreck {1} at s {2:F0} closing "+cl.ToString("F1")+": car lat {3:F2} wreck lat {4:F2} lo {5:F1} hi {6:F1} u {7:F1} vtr {8:F1} delta {9:F2} free {10} near-urg {11:F2}",i,w,at[w],c.D.Lat,k.O[j],k.Lo[j],k.Hi[j],c.St.U,c.D.VTraffic,c.D.DeltaTarget,c.D.Free,c.D.Urgency));}}
       if(Math.Abs(c.D.S-(at[w]-20f))<c.St.U*dt*1.01f+.01f){sumOver+=Math.Abs(c.D.Lat-k.O[k.At(c.St.Hint,at[w])]);overN++;}}}}
    if(c.D.S<k.FinishAt-2f)unfinished++;else sumTime+=t;}
   Console.WriteLine(string.Format("== wrecks on the racing line ({0}): 16 cars, touches {1} (hard {2}, worst {3:F1} m/s), unfinished {4}, mean time {5:F1} s, off the line 20 m before a wreck {6:F2} m",RaceDriver.ThinkAhead?"thinking ahead":"look-ahead only",touches,hard,worst,unfinished,sumTime/Math.Max(1,16-unfinished),sumOver/Math.Max(1,overN)));
   return 0;}
  // player: the player's controls (PlayerDrive.Control) with a crude human - a steering hand following the road, throttle
  // flat except into the tight bends - on the city sprint; then the brake held at a standstill reverses
  if(mode=="player"){RaceCourse k=City();float dt=T/Sub;List<Obstacle> none=new List<Obstacle>();rng=new System.Random(5);Car c=Make(1,0);Start(c,k,1,0f);c.D.Human=true;float t=0f,worst=0f;int hits=0;
   for(int step=0;step<700&&c.D.S<k.FinishAt-2f;step++){RaceDriver.Plan(c.D,c.C,c.St,k,none);PlayerDrive.Plan(c.D,c.St);RaceDriver.Boost(c.D,c.St);
    for(int q=0;q<Sub;q++){int h=c.St.Hint;float aheadK=k.CurvatureAt(h,c.D.S+c.St.U*1.2f),yaw=Mathf.Atan2(Vector3.Dot(c.St.Fw,k.R[h]),Vector3.Dot(c.St.Fw,k.D[h]));float lineLat=k.LineAt(h,0f);
     PlayerDrive.Steer=Mathf.Clamp((aheadK*c.C.L*3f-(c.D.Lat-lineLat)*.12f-yaw*1.2f)/Math.Max(.1f,c.C.SteerMax*Mathf.Lerp(1f,.32f,Mathf.Clamp01((c.St.U-6f)/30f))),-1f,1f);
     bool slow=c.St.U>c.D.Profile[k.At(h,c.D.S+c.St.U*1.5f)]*1.02f;PlayerDrive.Throttle=slow?0f:1f;PlayerDrive.Brake=slow?.8f:0f;PlayerDrive.Nitro=false;PlayerDrive.Handbrake=false;
     PlayerDrive.Control(c.D,c.C,c.St,k,dt);CarPhysics.Step(c.C,c.St,k,dt);float wk=RaceDriver.Walls(c.C,c.St,k);if(wk>2f)hits++;worst=Math.Max(worst,wk);t+=dt;if(float.IsNaN(c.St.U)){Console.WriteLine("NaN");return 1;}}}
   Console.WriteLine(string.Format("player on the city sprint: {0} in {1:F1} s, hard kerb hits {2} (worst {3:F1} m/s)",c.D.S>=k.FinishAt-2f?"finished":"stopped at "+c.D.S.ToString("F0")+" m",t,hits,worst));
   Car r=Make(1,1);RaceCourse line=Line(400);Start(r,line,30,0f);r.D.Human=true;float s0=line.S[30];PlayerDrive.Throttle=0f;PlayerDrive.Brake=1f;PlayerDrive.Steer=0f;
   for(int q=0;q<Sub*6;q++){PlayerDrive.Control(r.D,r.C,r.St,line,dt);CarPhysics.Step(r.C,r.St,line,dt);}
   float back=s0-r.D.S;PlayerDrive.Brake=0f;PlayerDrive.Throttle=1f;for(int q=0;q<Sub*6;q++){PlayerDrive.Control(r.D,r.C,r.St,line,dt);CarPhysics.Step(r.C,r.St,line,dt);}
   Console.WriteLine(string.Format("reverse: brake held at a standstill backs it {0:F1} m in 3.5 s; then the throttle takes it {1:F1} m forward (reverse gear {2})",back,r.D.S-(s0-back),r.St.Reverse?"still on":"off"));PlayerDrive.Throttle=0f;
   return 0;}
  if(mode=="speeds"){int cls=args.Length>1?int.Parse(args[1]):1;RaceCourse line=Line(1500);float dt=T/Sub;Console.WriteLine("== "+RacerRules.Defaults()[cls].Name+": ten cars flat out from a standstill ==");
   for(int i=0;i<10;i++){Car c=Make(cls,i);Start(c,line,2,0f);float s0=c.D.S,t=0f,t100=-1f,t400=-1f,v1200=-1f;
    while(t<90f&&v1200<0f){RaceDriver.Control(c.D,c.C,c.St,line,dt);c.St.ThrottleCmd=1f;c.St.BrakeCmd=0f;c.St.SteerCmd=0f;CarPhysics.Step(c.C,c.St,line,dt);t+=dt;float s=c.D.S-s0;if(t100<0f&&s>=100f)t100=t;if(t400<0f&&s>=400f)t400=t;if(s>=1200f)v1200=c.St.U;}
    Console.WriteLine(string.Format("{0} sprint {1,5:F2}  100 m {2,5:F2} s  400 m {3,5:F2} s  at 1200 m {4,4:F0} km/h  (top {5,4:F0} km/h, pull {6:F2} g)",i,c.C.Sprint,t100,t400,v1200*3.6f,c.C.Vtop*3.6f,c.C.LowForce/(c.C.Mass*9.81f)));}
   return 0;}
  // tcity <type index> [car] [dirt]: one car of a type on the city sprint, traced
  if(mode=="tcity"){int t=args.Length>1?int.Parse(args[1]):3,i=args.Length>2?int.Parse(args[2]):0;Gen.Dirt=args.Length>3&&args[3]=="dirt";RaceCourse k=City();Gen.Dirt=false;rng=new System.Random(4000+t*31+i);Car a=Typed(TypeModels[t],TypeClass[t],TypeSize(t),i);
   Start(a,k,1,0f);Console.WriteLine(a.C.Describe()+" drift "+a.Rs.Drift.ToString("F2")+" style "+a.D.Style+" slide "+a.C.Slide.ToString("F2")+" drifter "+a.D.Drifter);
   if(args.Length>4){int from=int.Parse(args[4]);float dt=T/Sub;List<Obstacle> none=new List<Obstacle>();for(int step=0;step<from+6;step++){RaceDriver.Plan(a.D,a.C,a.St,k,none);RaceDriver.Boost(a.D,a.St);for(int q=0;q<Sub;q++){RaceDriver.Control(a.D,a.C,a.St,k,dt);CarPhysics.Step(a.C,a.St,k,dt);RaceDriver.Walls(a.C,a.St,k);
      if(step>=from&&q%4==0)Console.WriteLine(string.Format("{0}.{1,2} u {2,5:F1} v {3,5:F1} r {4,5:F2} slip {5,5:F1} thr {6:F2} brk {7:F2} st {8:F2} ws {9,5:F1} {10,5:F1} {11,5:F1} {12,5:F1} w {13}{14}{15}{16} fz {17,5:F0} {18,5:F0} {19,5:F0} {20,5:F0} fy {21,5:F0} {22,5:F0} {23,5:F0} {24,5:F0} gear {25} err {26} loose {27:F2}/{28:F2} hang {29:F2}",step,q,a.St.U,a.St.V,a.St.R,a.St.Slip*57.3f,a.St.Throttle,a.St.Brake,a.St.Steer,a.St.Ws[0],a.St.Ws[1],a.St.Ws[2],a.St.Ws[3],a.St.Wheel[0],a.St.Wheel[1],a.St.Wheel[2],a.St.Wheel[3],a.St.Fz[0],a.St.Fz[1],a.St.Fz[2],a.St.Fz[3],a.St.Fy[0],a.St.Fy[1],a.St.Fy[2],a.St.Fy[3],a.St.Gear+1,a.D.Error,a.St.LooseF,a.St.LooseR,a.D.Hang));}}return 0;}
   Drive(a,k,k.FinishAt-2f,400,true);return 0;}
  // climb <type index> [car]: one car of a type up the 15% climb from 5 m/s, traced every 0.29 s
  if(mode=="climb"){int t=args.Length>1?int.Parse(args[1]):5,i=args.Length>2?int.Parse(args[2]):0;RaceCourse climb=new Gen(5f,5f).Straight(40).Straight(220,.15f).Straight(40).Build(false,1);rng=new System.Random(4000+t*31+i);Car a=Typed(TypeModels[t],TypeClass[t],TypeSize(t),i);
   Console.WriteLine(a.C.Describe()+" gears "+string.Join(" ",Array.ConvertAll(a.C.GearTop,g=>g.ToString("F1")))+" low "+(a.C.LowForce/a.C.Mass/9.81f).ToString("F2")+" g");Start(a,climb,10,0f);a.St.U=5f;float dt=T/Sub;List<Obstacle> none=new List<Obstacle>();
   for(int step=0;step<120&&a.D.S<climb.S[climb.Count-12];step++){RaceDriver.Plan(a.D,a.C,a.St,climb,none);RaceDriver.Boost(a.D,a.St);for(int q=0;q<Sub;q++){RaceDriver.Control(a.D,a.C,a.St,climb,dt);CarPhysics.Step(a.C,a.St,climb,dt);RaceDriver.Walls(a.C,a.St,climb);
     if(q%16==0)Console.WriteLine(string.Format("s {0,6:F1} u {1,5:F1} gear {2} sh {3:F2} thr {4:F2}/{5:F2} brk {6:F2} ws {7,5:F1} {8,5:F1} {9,5:F1} {10,5:F1} st {11}{12}{13}{14} fz {15,5:F0} {16,5:F0} {17,5:F0} {18,5:F0} tip {19:F2} ax {20:F2} air {21} plan {22:F1} sx {23:F2}",a.D.S,a.St.U,a.St.Gear+1,a.St.ShiftT,a.St.Throttle,a.St.ThrottleCmd,a.St.Brake,a.St.Ws[0],a.St.Ws[1],a.St.Ws[2],a.St.Ws[3],a.St.Wheel[0],a.St.Wheel[1],a.St.Wheel[2],a.St.Wheel[3],a.St.Fz[0],a.St.Fz[1],a.St.Fz[2],a.St.Fz[3],a.St.Tip,a.St.Ax/9.81f,a.St.Air,a.D.Profile[climb.At(a.St.Hint,a.D.S)],a.St.Sx));}}
   return 0;}
  if(mode=="tip"){Tip();return 0;}
  if(mode=="pit2"){Pit2();return 0;}
  if(mode=="wet"){Wet();return 0;}
  if(mode=="branch"){BranchMap();return 0;}
  // v13: a full-throttle launch traced (gear, wheel speeds, what each wheel is doing): launch <class> [seed-skip]
  if(mode=="launch"){int cls=args.Length>1?int.Parse(args[1]):2;int skip=args.Length>2?int.Parse(args[2]):0;Car c=null;for(int i=0;i<=skip;i++)c=Make(cls,0);RaceCourse line=Line(2400);Start(c,line,2,0f);Console.WriteLine(c.C.Describe()+"  gears "+string.Join(" ",Array.ConvertAll(c.C.GearTop,g=>g.ToString("F1"))));float dt=T/Sub,t=0f;
   for(int q=0;q<Sub*40;q++){RaceDriver.Control(c.D,c.C,c.St,line,dt);c.St.ThrottleCmd=1f;c.St.BrakeCmd=0f;CarPhysics.Step(c.C,c.St,line,dt);t+=dt;
    if(q%8==0)Console.WriteLine(string.Format("t {0,5:F2} u {1,5:F1} gear {2} shift {3:F2} ws {4,5:F1} {5,5:F1} {6,5:F1} {7,5:F1} state {8}{9}{10}{11} thr {12:F2} ax {13:F2} g  slip {14,5:F1} tyre {15:F2}",t,c.St.U,c.St.Gear+1,c.St.ShiftT,c.St.Ws[0],c.St.Ws[1],c.St.Ws[2],c.St.Ws[3],c.St.Wheel[0],c.St.Wheel[1],c.St.Wheel[2],c.St.Wheel[3],c.St.Throttle,c.St.Ax/9.81f,c.St.Slip*57.3f,c.St.TyreT[2]));}
   return 0;}
  if(mode=="spin"){Spin();return 0;}
  if(mode=="pit"){Pit();return 0;}
  if(mode=="pursuit"){Pursuit();return 0;}
  if(mode=="rally"){Rally();return 0;}
  if(mode=="dirt"){Dirt();return 0;}
  if(mode=="race"){Race(false,3,0f);return 0;}
  if(mode=="traffic"){Race(true,args.Length>1?int.Parse(args[1]):3,args.Length>2?float.Parse(args[2],System.Globalization.CultureInfo.InvariantCulture):1f);return 0;}
  Physics();
  RaceCourse city=City();Solo("city sprint",city,city.FinishAt-2f,int.Parse(args.Length>1?args[1]:"16"));
  RaceCourse block=Block(2);Solo("block circuit, 2 laps",block,block.FinishAt,8);
  return 0;}

 // ---- races: several cars together, contacts between them (and traffic) ----
 // Traffic: cars in the racers' lane and the oncoming one (slowing for the bends, stopping behind wrecks), and cars
 // crossing at side streets halfway down each straight. A racer hitting one harder than RaceEngine.TrafficCrash wrecks
 // it (it stops where it is); every hit costs the racer health (RaceDriver.ImpactDamage); out of health = wrecked.
 static bool Verbose=Environment.GetEnvironmentVariable("SR_VERBOSE")=="1";static int Rolled;static bool BattleTrace=Environment.GetEnvironmentVariable("SR_BATTLE")=="1"; // v13: cars that rolled over (the game wrecks them)
 sealed class Traffic {public float S,Lat,V,LatV,Wait,Idle,Gone,S0,Lat0;public int Kind,Touch;public bool Wreck;public int Hint;} // Kind 0 with the race, 1 oncoming, 2 crossing; S0/Lat0: before this step
 // Like the game (RaceEngine v6): every step each racer takes stock (kerb knocks and landings since its last step) and
 // plans; then over 16 frames all racers move together, 2 sub-steps a frame, touching each other and the traffic where
 // they really are. The same contact solver (CarContact) and damage (RaceDriver) as the game.
 static readonly bool StreetOn=(Environment.GetEnvironmentVariable("SR_STREET")??"0")!="0";static readonly string StreetWhat=Environment.GetEnvironmentVariable("SR_STREET"); /* 1 all of it, 2 only the throttle, 3 only the habits */static float SpreadSum;static int SpreadN; // v24: the street racers' rules (StreetRacers.cs), round car 2
 static void Race(bool traffic,int rounds,float density){
  int totalHits=0,totalWrecked=0,totalMistakes=0,totalBoosts=0,totalDnf=0,totalBumps=0,totalHard=0;int[] kindHits=new int[3],kindHard=new int[3];
  bool keep=Environment.GetEnvironmentVariable("SR_KEEP")=="1",sprint=Environment.GetEnvironmentVariable("SR_SPRINT")=="1";int blockedTotal=0;
  for(int round=0;round<rounds;round++){RaceCourse k=DirtOn>0?DirtCourse(100+round,DirtOn,3):sprint?City():Block(3);if(Environment.GetEnvironmentVariable("SR_FENCE")=="1")RoadClosure.Fence(k,null);List<Car> field=new List<Car>();int n=6;int finishers=0;float lastDone=0f;
   for(int i=0;i<n;i++){Car c=DirtOn>0?Typed("rally",1+i%3,TypeSize(7),i):Make(Environment.GetEnvironmentVariable("SR_PACK")=="1"?1:i%4,i);int row=i/2,col=i%2;Start(c,k,Math.Max(1,8-row*2),col==0?-1.6f:1.6f);c.D.Launch=.15f+.3f*U();c.D.Pro=Environment.GetEnvironmentVariable("SR_PRO")=="1";
    RaceDriver.Character(c.D,c.C,(Persona)(i%7));field.Add(c);
    if(StreetOn){float st0=i/(float)(n-1);c.D.Street=StreetBook.Of((uint)(round*97+i*7919+13)*2654435761u,st0,c.D.Persona==Persona.Clean?0f:1f);c.D.Street.Rank=n-1-i;c.D.Street.Of=n;c.D.NitroCapacity*=.9f+.1f*c.D.Street.Shots;}} // (v13: every character on the grid - the battles depend on it)
   List<Traffic> cars=new List<Traffic>();
   if(traffic){int movers=(int)(10*density);
    for(int i=0;i<movers;i++){bool on=i%2==1;float at=90f+(k.LapLength-130f)*(i+U()*.6f)/movers;cars.Add(new Traffic{Kind=on?1:0,S=at,Lat=on?-2.6f:2.6f,V=9f+4f*U()});} // none near the grid
    // side streets crossing halfway down each straight
    float[] mids={k.LapLength*.13f,k.LapLength*.63f};foreach(float m in mids)cars.Add(new Traffic{Kind=2,S=m,Lat=-12f,LatV=0f,Wait=2f+4f*U()});} // waiting at the side street's stop line
   foreach(Traffic t in cars){t.S0=t.S;t.Lat0=t.Lat;}
   float dt=T/Sub;int bumps=0,hits=0,trafficHits=0,trafficWrecked=0,hard=0;int[] stall=new int[n],helped=new int[n];float[] done=new float[n],health=new float[n],wallHit=new float[n],landHit=new float[n];bool[] wrecked=new bool[n];bool[,] touching=new bool[n,n];for(int i=0;i<n;i++)health[i]=100f;
   List<Obstacle> obs=new List<Obstacle>();
   for(int step=0;step<3000;step++){bool all=true;
    // traffic moves (one step; it gets there over the next 16 frames)
    // like the game: the road crew clears a wreck after a while, traffic stuck too long gives up and goes
    foreach(Traffic t in cars){t.S0=t.S;t.Lat0=t.Lat;
     if(t.Wreck){t.Gone+=T;if(t.Gone>15f){t.Wreck=false;t.Gone=0f;if(t.Kind==2){t.Lat=-12f;t.LatV=0f;t.Wait=6f;}else t.S=Wrap(k,t.S+k.LapLength*.5f);}continue;}
     if(t.Kind!=2){t.Idle=t.LatV<.3f?t.Idle+T:0f;if(t.Idle>20f){t.Idle=0f;t.S=Wrap(k,t.S+k.LapLength*.5f);}}
     if(t.Kind==2){if(t.Wait>0f){t.Wait-=T;continue;}
      // like the game's junctions: at the stop line it waits for a gap (nothing arriving within 3 s); once going it goes
      if(t.LatV==0f){bool gap=true;foreach(Car r in field){float d=t.S-Near(k,r.D.S,t.S);if(d>-(r.C.HalfLength+3f)&&d/Math.Max(1f,r.St.U)<3f)gap=false;}if(!gap){t.Wait=.6f;continue;}}
      t.LatV=t.LatV==0f?8f:t.LatV;t.Lat+=t.LatV*T;if(t.Lat>14f){t.Lat=-12f;t.LatV=0f;t.Wait=4f+5f*U();}continue;}
     // smooth like the game's traffic: slows for bends, keeps a 1.2 s gap to whatever is ahead in its lane
     int j=k.At(t.Hint,Wrap(k,t.S));t.Hint=j;float limit=Math.Min(t.V,Mathf.Sqrt(3f*1f/Math.Max(1e-3f,Math.Abs(k.K[j]))));
     foreach(Traffic o in cars)if(o!=t&&o.Kind!=2&&(o.Kind==t.Kind||o.Wreck)&&Math.Abs(o.Lat-t.Lat)<2f){float gap=Dist(k,t,o);if(gap>0f&&gap<40f)limit=Math.Min(limit,Math.Max(0f,(gap-6f)/1.2f));}
     // a racer's whole width as it sits (sideways after a spin it blocks the lane), not just where its centre is
     foreach(Car r in field){float d=(Near(k,r.D.S,t.S)-t.S)*(t.Kind==1?-1f:1f);int rh=r.St.Hint;float side=r.C.HalfWidth*Math.Abs(Vector3.Dot(r.St.Fw,k.D[rh]))+r.C.HalfLength*Math.Abs(Vector3.Dot(r.St.Fw,k.R[rh]));
      if(d>0f&&d<40f&&Math.Abs(r.D.Lat-t.Lat)<side+1.3f){float rv=Math.Max(0f,Vector3.Dot(r.St.Velocity,k.D[r.St.Hint])*(t.Kind==1?-1f:1f));limit=Math.Min(limit,rv+Math.Max(0f,(d-6f)/1.2f));}}
     // brakes gently, or hard (0.75 g) when something is close
     float speed=Mathf.MoveTowards(t.LatV,limit,(limit>t.LatV?2.5f:limit<t.LatV-3f?7.4f:4.5f)*T);t.S+=(t.Kind==1?-1f:1f)*speed*T;if(t.S<0f)t.S+=k.LapLength;if(t.S>k.LapLength)t.S-=k.LapLength;t.LatV=speed;}
    // each racer's own step: kerb knocks and landings since the last one, what's around, the plan
    for(int i=0;i<n;i++){Car c=field[i];if(done[i]>0f&&!keep||wrecked[i])continue;
     if(wallHit[i]>1.5f)hits++;if(wallHit[i]>2.5f)hard++;health[i]-=RaceDriver.WallDamage(wallHit[i])+RaceDriver.LandingDamage(landHit[i]);wallHit[i]=landHit[i]=0f;
     if(health[i]<=0f||c.St.RolledOver){if(c.St.RolledOver&&!wrecked[i])Rolled++;wrecked[i]=true;continue;}
     if(done[i]<=0f&&c.D.S>=k.FinishAt){done[i]=step*T;lastDone=done[i];if(!keep)continue;c.D.Finished=true;if(++finishers==1)c.D.DonutFor=5f;}
     if(done[i]<=0f)all=false;obs.Clear();
     if(c.D.Finished&&c.D.DonutFor>0f){bool clear=true;for(int q=0;q<n;q++){if(q==i||done[q]>0f||wrecked[q])continue;float back=c.D.S-field[q].D.S;if(back>-5f&&back<80f)clear=false;}c.D.ClearBehind=clear;}
     foreach(Car o in field){int oi=field.IndexOf(o);if(o==c||done[oi]>0f&&!keep)continue;int h=o.St.Hint;Vector3 vel=wrecked[oi]?Vector3.zero:o.St.Velocity;/* finished cars have driven off */obs.Add(new Obstacle{S=k.Closed?Near(k,o.D.S,c.D.S):o.D.S,Lat=o.D.Lat,Along=Vector3.Dot(vel,k.D[h]),LatVel=Vector3.Dot(vel,k.R[h]),Half=o.C.HalfWidth,HalfLen=o.C.HalfLength,Racer=!wrecked[oi],Delta=o.D.Delta,Id=(ushort)(o.Id+1),BattleOn=o.D.BattleWith,BattlePlan=(byte)o.D.BattlePlan,BattleLat=o.D.BattleLat});} // a lapped car is where it is, not a lap away; a wreck stands still, as in the game (the crash physics has it: v8 bench fix, its frozen speed jammed the field)
     // traffic where it is now (the start of this step: it gets to its new place over the 16 frames)
     foreach(Traffic t in cars){float ts=Near(k,t.S0,c.D.S);if(ts-c.D.S>160f||ts-c.D.S<-20f)continue;
      if(t.Kind==2){if(t.Lat0>13f&&!t.Wreck)continue;obs.Add(new Obstacle{S=ts,Lat=t.Lat0,Along=0f,LatVel=t.Wreck?0f:t.Wait>0f?3.5f:t.LatV,Half=2.3f,HalfLen=.95f,Maybe=t.Wait>0f&&!t.Wreck});} // waiting at the side street: might pull out
      else obs.Add(new Obstacle{S=ts,Lat=t.Lat0,Along=t.Wreck?0f:(t.Kind==1?-t.LatV:t.LatV),LatVel=0f,Half=.95f,HalfLen=2.3f});}
     if(StreetOn){StreetRacer sr=c.D.Street;Car star=field[2];sr.Star=star.D.Id;sr.Anyone=Environment.GetEnvironmentVariable("SR_ANYONE")=="1";bool easing=false;float ahead=c.D.S-star.D.S,want=c==star||done[2]>0f||wrecked[2]?StreetBook.Limit(sr.Stage):StreetBook.Throttle(sr.Stage,sr.Rank,sr.Of,ahead,c.St.U,c.C.Vtop,Mathf.Clamp01((k.FinishAt-star.D.S-120f)/200f)*StreetBook.Pulls(star.St.U),1f,out easing);if(StreetWhat=="3")want=1f;sr.Throttle=Mathf.MoveTowards(sr.Throttle,want,.12f);sr.Easing=easing;c.D.Effort=.92f+.08f*sr.Throttle;if(StreetWhat!="2")RaceDriver.StreetAct(c.D,c.C,c.St,k,obs);}
     if(step%8==0&&step>80&&i==0){float lo=1e9f,hi=-1e9f;for(int q=0;q<n;q++)if(!wrecked[q]&&done[q]<=0f){lo=Math.Min(lo,field[q].D.S);hi=Math.Max(hi,field[q].D.S);}if(hi>lo){SpreadSum+=hi-lo;SpreadN++;}}
     c.D.Health=health[i]/100f;RaceDriver.Plan(c.D,c.C,c.St,k,obs);RaceDriver.Boost(c.D,c.St);
     if(BattleTrace&&c.D.BattleWith!=0&&round==0){Car tg=null;foreach(Car o in field)if(o.D.Id==c.D.BattleWith)tg=o;if(tg!=null)Console.WriteLine(string.Format("  B step {0,4} car {1} on {2}: plan {3} side {4} t {5:F1} gap {6,5:F1} lat {7,5:F1} want {8,5:F1} its lat {9,5:F1} v {10,4:F1}/{11,4:F1} vtr {12,4:F1} free {13} pers {14} its def {15:F1}",step,i,tg.Id,c.D.BattlePlan,c.D.BattleSide,c.D.BattleTime,tg.D.S-c.D.S,c.D.Lat,c.D.BattleLat,tg.D.Lat,c.St.U,tg.St.U,c.D.VTraffic,c.D.Free,c.D.Persona,tg.D.Clock<tg.D.DefendUntil?tg.D.DefendLat:99f));}
     if(k.Mounds!=null&&done[i]<=0f&&RaceEngine.Marshals(k,c.St,c.D,ref helped[i])){helped[i]=0;Helps++;int hb=Mathf.Clamp(c.St.Hint-RaceEngine.RunUp,0,k.Count-2);c.St.Hint=hb;CarPhysics.Place(c.C,c.St,k,k.Line(hb),Mathf.Atan2(k.D[hb].x,k.D[hb].z),Mathf.Clamp(c.St.U,0f,6f));c.St.AirSteps=0;c.D.Delta=c.D.DeltaTarget=0f;} // (as in the game)
     if(c.St.U<1f&&c.D.Launch<=0f&&step>10&&done[i]<=0f){stall[i]++;if(stall[i]==12){Console.Write(string.Format("   STALL car {0} s {1:F0} lat {2:F1} vtraffic {3:F1} urgency {4:F2} free {5} plan {6:F1} near:",i,c.D.S,c.D.Lat,c.D.VTraffic,c.D.Urgency,c.D.Free,c.D.Profile[k.At(c.St.Hint,c.D.S)]));if(k.Mounds!=null){int q=c.St.Hint;Console.Write(" (grade "+k.Grade[q].ToString("F2")+", yaw "+(57.3f*RmMath.Wrap(c.St.Yaw-Mathf.Atan2(k.D[q].x,k.D[q].z))).ToString("F0")+", dirt "+k.Dirt[q]+", thr "+c.St.ThrottleCmd.ToString("F1")+" brk "+c.St.BrakeCmd.ToString("F1")+(c.St.Reverse?" R":"")+")");}foreach(Obstacle o in obs)if(Math.Abs(o.S-c.D.S)<25f)Console.Write(string.Format(" [{0:F0}/{1:F1} v{2:F1}{3}]",o.S-c.D.S,o.Lat,o.Along,o.Racer?"R":"T"));Console.WriteLine();}}else stall[i]=0;}
    if(all&&(!keep||step*T>lastDone+15f))break;
    // 16 frames: everyone moves together (2 sub-steps a frame), then the contacts
    for(int fr=0;fr<16;fr++){float tf=(fr+1)/16f;
     for(int sub=0;sub<Sub/16;sub++){
      for(int i=0;i<n;i++){if(done[i]>0f&&!keep||wrecked[i])continue;Car c=field[i];RaceDriver.Control(c.D,c.C,c.St,k,dt);CarPhysics.Step(c.C,c.St,k,dt);float h=RaceDriver.Walls(c.C,c.St,k,Slack(c));if(h>wallHit[i])wallHit[i]=h;if(c.St.LandSpeed>landHit[i])landHit[i]=c.St.LandSpeed;c.St.LandSpeed=0f;}
      for(int i=0;i<n;i++){Car pc=field[i];if(pc.D.PushKind==0)continue;Car pt=null;foreach(Car o in field)if(o.D.Id==pc.D.PushOn)pt=o;if(pt==null){pc.D.PushKind=0;continue;}RaceDriver.Pushing(pc.D,pc.C,pc.St,pt.C,pt.St,dt);}
      for(int i=0;i<n;i++){if(done[i]>0f&&!keep||wrecked[i])continue;Car a=field[i];
       for(int j=i+1;j<n;j++){if(done[j]>0f&&!keep||wrecked[j])continue;Car b=field[j];float closing;Vector3 tcp;bool on=Touch(a,b,out closing,out tcp);
        if(on){Car tp=a.D.TapOn==b.D.Id?a:b.D.TapOn==a.D.Id?b:null;if(tp!=null){Car tg=tp==a?b:a;RaceDriver.TapContact(tp.D,tp.C,tp.St,tg.C,tg.St,tcp,tg.D.Id);}}
        if(on&&!touching[i,j]&&closing>.5f){bumps++;if(closing>3f&&Verbose)Console.WriteLine(string.Format("   racer hit step {0}: car {1} (s {2:F0} lat {3:F1} v {4:F1} {5}) - car {6} (s {7:F0} lat {8:F1} v {9:F1} {10}) closing {11:F1}",step,i,a.D.S,a.D.Lat,a.St.U,a.D.Error,j,b.D.S,b.D.Lat,b.St.U,b.D.Error,closing));}
        touching[i,j]=on;if(on&&closing>0f){health[i]-=RaceDriver.ImpactDamage(closing,a.C.Mass,b.C.Mass);health[j]-=RaceDriver.ImpactDamage(closing,b.C.Mass,a.C.Mass);}}
       foreach(Traffic t in cars){float closing;bool on=HitTraffic(k,a,t,tf,out closing),was=(t.Touch&(1<<i))!=0;t.Touch=on?t.Touch|(1<<i):t.Touch&~(1<<i);if(!on||closing<=0f)continue;
        health[i]-=RaceDriver.ImpactDamage(closing,a.C.Mass,1500f);
        if(closing>RaceEngine.TrafficCrash&&!t.Wreck){t.Wreck=true;trafficWrecked++;}
        if(was||closing<.5f)continue;trafficHits++;kindHits[t.Kind]++;if(closing>RaceEngine.TrafficCrash)kindHard[t.Kind]++;
        if(Verbose&&closing>RaceEngine.TrafficCrash){int hh=a.St.Hint;float yaw=Mathf.Atan2(Vector3.Dot(a.St.Fw,k.R[hh]),Vector3.Dot(a.St.Fw,k.D[hh]))*Mathf.Rad2Deg;
         Console.WriteLine(string.Format("   HARD {0} step {1}: car {2} s {3:F0} lat {4:F1} v {5:F1} yaw {6:F0} target {7:F1} vtraffic {8:F1} urg {9:F2} free {10} blocked {11:F1} err {12} | traffic ds {13:F1} lat {14:F1} v {15:F1}{16} closing {17:F1}",
          t.Kind==0?"same-way":t.Kind==1?"oncoming":"crossing",step,i,a.D.S,a.D.Lat,a.St.U,yaw,k.O[k.At(hh,a.D.S)]+a.D.DeltaTarget,a.D.VTraffic,a.D.Urgency,a.D.Free,a.D.Blocked,a.D.Error,Near(k,t.S,a.D.S)-a.D.S,t.Lat,t.LatV,t.Wreck?" wreck":"",closing));}}}}}}
   int mistakes=0,boosts=0,near=0,dnf=0,blocked=0;for(int i=0;i<n;i++){mistakes+=field[i].D.Mistakes;boosts+=field[i].D.Boosts;near+=field[i].D.NearMisses;if(done[i]<=0f){dnf++;if(!wrecked[i]&&k.FinishAt-field[i].D.S<40f)blocked++;}}blockedTotal+=blocked;
   Console.WriteLine("race "+round+(traffic?" with traffic":"")+": bumps (>0.5 m/s) "+bumps+", traffic hits "+trafficHits+" (crashed "+trafficWrecked+"), kerb hits "+hits+" (hard "+hard+"), mistakes "+mistakes+", nitro boosts "+boosts+", DNF "+dnf);
   for(int i=0;i<n;i++)Console.WriteLine(string.Format("   car {0} {1,-7} {2,6:F1} s  health {3,3:F0}  mistakes {4}  boosts {5}  {6}{7}",i,RacerRules.Defaults()[field[i].Cls].Name,done[i],Math.Max(0f,health[i]),field[i].D.Mistakes,field[i].D.Boosts,field[i].C.Describe(),wrecked[i]?"  WRECKED at "+field[i].D.S.ToString("F0")+" m":done[i]<=0f?"  DNF"+(k.FinishAt-field[i].D.S<40f?" HELD UP AT THE LINE":""):"")+(keep&&done[i]>0f?string.Format("  stopped {0:F0} m past the line, {1:F1} m off centre",field[i].D.S-k.FinishAt,field[i].D.Lat):""));
   totalHits+=trafficHits;totalWrecked+=trafficWrecked;totalMistakes+=mistakes;totalBoosts+=boosts;totalDnf+=dnf;totalBumps+=bumps;totalHard+=hard;}
  Console.WriteLine(string.Format("=> {0} races: traffic hits {1} (crashed {2}), racer bumps {3}, hard kerb hits {4}, mistakes {5}, boosts {6}, DNF {7}",rounds,totalHits,totalWrecked,totalBumps,totalHard,totalMistakes,totalBoosts,totalDnf));Console.WriteLine("   reckless moves: leans "+RaceDriver.Leans+", taps "+RaceDriver.Taps+", passes "+RaceDriver.Passes+"; loose moments "+RaceDriver.Moments+", turn-rounds "+RaceDriver.Escapes+", rolled over "+Rolled+"; battles "+RaceDriver.Battles+", overtakes "+RaceDriver.Overtakes+", defends "+RaceDriver.Defends+", tap pushes "+RaceDriver.TapPushes+" of "+RaceDriver.TapTries+" tries"+(keep?", held up at the line "+blockedTotal:""));
  Console.WriteLine("   field from first to last, on average "+(SpreadSum/Math.Max(1,SpreadN)).ToString("F0")+" m; street habits: blocks "+StreetBook.Blocked+", rams "+StreetBook.Rammed+", tail taps "+StreetBook.Tailed+", slipstream moves "+StreetBook.Towed);
  if(traffic)Console.WriteLine(string.Format("   traffic hits by kind: same way {0} (hard {1}), oncoming {2} (hard {3}), crossing {4} (hard {5})",kindHits[0],kindHard[0],kindHits[1],kindHard[1],kindHits[2],kindHard[2]));}
 static float Wrap(RaceCourse k,float s){return ((s%k.LapLength)+k.LapLength)%k.LapLength;}
 // A traffic car's place along the (unrolled) course nearest to a racer at s.
 static float Near(RaceCourse k,float ts,float s){float lap=k.LapLength;float x=ts+Mathf.Round((s-ts)/lap)*lap;return x;}
 static float Dist(RaceCourse k,Traffic a,Traffic b){float d=(b.S-a.S)*(a.Kind==1?-1f:1f);if(d<-k.LapLength*.5f)d+=k.LapLength;if(d>k.LapLength*.5f)d-=k.LapLength;return d;}
 // Where a traffic car is tf of the way through this step (it moves once a step; the game draws it there over 16
 // frames). A jump (a wreck cleared, a crossing car back at its stop line) isn't swept through.
 static bool HitTraffic(RaceCourse k,Car c,Traffic t,float tf,out float closing){closing=0f;
  float ds=t.S-t.S0;if(ds>k.LapLength*.5f)ds-=k.LapLength;if(ds<-k.LapLength*.5f)ds+=k.LapLength;float at=Math.Abs(ds)>30f?t.S:t.S0+ds*tf,lat=Math.Abs(t.Lat-t.Lat0)>6f?t.Lat:Mathf.Lerp(t.Lat0,t.Lat,tf);
  float ts=Near(k,at,c.D.S);if(Math.Abs(ts-c.D.S)>12f)return false;
  int j=k.At(c.St.Hint,ts);Vector3 p=k.C[j]+k.R[j]*lat,fw=t.Kind==2?k.R[j]:t.Kind==1?-k.D[j]:k.D[j];Vector3 v=t.Wreck?Vector3.zero:t.Kind==2?k.R[j]*(t.Wait>0f?0f:t.LatV):fw*t.LatV;
  Vector3 n;float depth;if(!EngineRules.Overlap(c.St.Pos,c.St.Fw,c.C.HalfLength,c.C.HalfWidth,p,fw,2.3f,.95f,out n,out depth))return false;
  Vector3 cp=CarContact.Point(c.St.Pos,c.St.Fw,c.C.HalfLength,c.C.HalfWidth,p,fw,2.3f,.95f),ra=cp-c.St.Pos;ra.y=0f;
  bool knock=!t.Wreck&&-Vector3.Dot(c.St.Velocity+new Vector3(ra.z,0f,-ra.x)*c.St.R-v,n)>RaceEngine.TrafficCrash;float slide,imp;
  closing=CarContact.Hit(c.C,c.St,v,knock?1500f:0f,n,depth,cp,out slide,out imp);return true;}
 // Two racers touching (the game's RaceEngine.Touch): the shared contact solver.
 static bool Touch(Car a,Car b,out float closing,out Vector3 cp){closing=0f;cp=Vector3.zero;Vector3 n;float depth;
  if(!EngineRules.Overlap(a.St.Pos,a.St.Fw,a.C.HalfLength,a.C.HalfWidth,b.St.Pos,b.St.Fw,b.C.HalfLength,b.C.HalfWidth,out n,out depth))return false;
  cp=CarContact.Point(a.St.Pos,a.St.Fw,a.C.HalfLength,a.C.HalfWidth,b.St.Pos,b.St.Fw,b.C.HalfLength,b.C.HalfWidth);float slide;
  closing=CarContact.Resolve(a.C,a.St,b.C,b.St,n,depth,cp,out slide);return true;}

 // ---- v13 checks ----
 // A car of a given type: the class's stats, a body of that type's usual size, rolled with the model name.
 static Car Typed(string model,int cls,Vector3 size,int id){Car c=new Car{Cls=cls,Id=id,Rs=Stats(cls)};c.C=CarSetup.Roll(c.Rs,size,0f,0f,U,model);if(model=="rally")c.C.DirtTyres=true;return c;}
 static readonly string[] TypeModels={"hatch","sedan","tuner","muscle","exotic","pickup","van","rally"};
 static readonly int[] TypeClass={0,0,1,2,3,0,0,1};
 static Vector3 TypeSize(int t){switch(t){case 0:return new Vector3(1.7f,1.45f,3.9f);case 5:return new Vector3(1.95f,1.9f,5.3f);case 6:return new Vector3(2f,2.2f,5.2f);case 4:return new Vector3(1.95f,1.2f,4.5f);default:return new Vector3(1.85f,1.42f,4.6f);}}
 // types: each type's cars, 6 of each - weight, power to weight, pull at low speed, dirt grip, stability (tip), gears -
 // and the steep climb (200 m at 15% from 5 m/s) and a dirt sprint against the city sprint on tarmac
 static void Types(){Console.WriteLine("== car types: 6 cars of each ==");RaceCourse climb=new Gen(5f,5f).Straight(40).Straight(220,.15f).Straight(40).Build(false,1);
  Gen.Dirt=true;RaceCourse dirt=City();Gen.Dirt=false;RaceCourse tar=City();
  for(int t=0;t<TypeModels.Length;t++){float m=0,pw=0,pull=0,dg=0,ssf=0,climbT=0,dirtT=0,tarT=0;int climbN=0,dirtN=0,tarN=0,ev=0,hyb=0,hyd=0,spun=0;string type="";
   for(int i=0;i<6;i++){rng=new System.Random(4000+t*31+i);Car c=Typed(TypeModels[t],TypeClass[t],TypeSize(t),i);type=CarTypes.Name(c.C.Type);
    m+=c.C.Mass;pw+=c.C.Power/c.C.Mass;pull+=c.C.LowForce/(c.C.Mass*9.81f);dg+=CarPhysics.LooseGrip(c.C,RaceCourse.DirtGrip,true);ssf+=c.C.Track*.5f/c.C.Height;if(c.C.Electric)ev++;if(c.C.Hybrid)hyb++;if(c.C.Hydro>0f)hyd++;
    Car a=Typed(TypeModels[t],TypeClass[t],TypeSize(t),i);rng=new System.Random(4000+t*31+i);a=Typed(TypeModels[t],TypeClass[t],TypeSize(t),i);Start(a,climb,10,0f);a.St.U=5f;Run r=Drive(a,climb,climb.S[climb.Count-12],400,false);if(r.Done){climbT+=r.Time;climbN++;}
    rng=new System.Random(4000+t*31+i);Car b=Typed(TypeModels[t],TypeClass[t],TypeSize(t),i);Start(b,dirt,1,0f);r=Drive(b,dirt,dirt.FinishAt-2f,2000,false);if(r.Done){dirtT+=r.Time;dirtN++;}if(r.MaxSlip>60f)spun++;
    rng=new System.Random(4000+t*31+i);Car q=Typed(TypeModels[t],TypeClass[t],TypeSize(t),i);Start(q,tar,1,0f);r=Drive(q,tar,tar.FinishAt-2f,2000,false);if(r.Done){tarT+=r.Time;tarN++;}if(r.MaxSlip>60f)spun++;}
   Console.WriteLine(string.Format("{0,-8} {1,5:F0} kg  {2,4:F0} W/kg  pull {3:F2} g  dirt grip {4:F2}  stability {5:F2} g  climb 15% {6,5:F1} s  city tarmac {7,5:F1} s  dirt {8,5:F1} s ({9:F2}x)  spun {10}  EV {11} hybrid {12} hydraulics {13}",
    type,m/6,pw/6,pull/6,dg/6,ssf/6,climbT/Math.Max(1,climbN),tarT/Math.Max(1,tarN),dirtT/Math.Max(1,dirtN),(dirtT/Math.Max(1,dirtN))/Math.Max(1f,tarT/Math.Max(1,tarN)),spun,ev,hyb,hyd));
   rng=new System.Random(4000+t*31);Console.WriteLine("         e.g. "+Typed(TypeModels[t],TypeClass[t],TypeSize(t),0).C.Describe());}}
 // tip: each type slid sideways into the kerb at 4, 6 and 8 m/s (a trip), and flat out round a tight ring (tipping in a
 // bend) - who goes up on two wheels, who rolls over
 static void Tip(){Console.WriteLine("== tipping: a sideways slide into the kerb, and a tight ring flat out ==");RaceCourse road=new Gen(4f,4f).Straight(400).Build(false,1);float dt=T/Sub;
  for(int t=0;t<TypeModels.Length;t++){string line="";foreach(float vs in new[]{4f,6f,8f}){rng=new System.Random(77+t);Car c=Typed(TypeModels[t],TypeClass[t],TypeSize(t),0);Start(c,road,40,2f);c.St.V=vs;c.St.U=2f;float maxTip=0f;bool rolled=false;
    for(int q=0;q<Sub*6;q++){c.St.ThrottleCmd=0f;c.St.BrakeCmd=0f;c.St.SteerCmd=0f;CarPhysics.Step(c.C,c.St,road,dt);RaceDriver.Walls(c.C,c.St,road);maxTip=Math.Max(maxTip,c.St.Tip);if(c.St.RolledOver){rolled=true;break;}}
    line+=string.Format("  {0} m/s: {1}",vs,rolled?"ROLLED":maxTip>.03f?"two wheels "+(maxTip*57.3f).ToString("0")+" deg":"stayed down");}
   rng=new System.Random(77+t);Car d=Typed(TypeModels[t],TypeClass[t],TypeSize(t),0);RaceCourse ring=Circle(25f);Start(d,ring,2,0f);float mt=0f;bool rr=false;
   for(int q=0;q<Sub*40&&!rr;q++){d.St.ThrottleCmd=1f;d.St.BrakeCmd=0f;d.St.SteerCmd=.35f;CarPhysics.Step(d.C,d.St,ring,dt);RaceDriver.Walls(d.C,d.St,ring);mt=Math.Max(mt,d.St.Tip);rr=d.St.RolledOver;}
   Console.WriteLine(string.Format("{0,-8} stability {1:F2} g{2}  | ring flat out: {3}",CarTypes.Name(d.C.Type),d.C.Track*.5f/d.C.Height,line,rr?"ROLLED":mt>.03f?"two wheels "+(mt*57.3f).ToString("0")+" deg":"stayed down"));}}
 // pit2: the police PIT as a push (RaceDriver.Pushing) from a standard interceptor on each type at 25 m/s on a straight:
 // the target's slide after it - does a light car spin, does a truck shrug it off
 static void Pit2(){Console.WriteLine("== PIT as a push ("+RaceDriver.PitPush+" s at "+RaceDriver.PushGrip+" of the unit's grip) on each type at 25 m/s ==");RaceCourse road=new Gen(8f,8f).Straight(900).Build(false,1);float dt=T/Sub;int spunAll=0,n=0;
  for(int t=0;t<TypeModels.Length;t++){int spun=0;float worst=0f;for(int i=0;i<4;i++){rng=new System.Random(300+t*7+i);Car c=Typed(TypeModels[t],TypeClass[t],TypeSize(t),i);Start(c,road,30,0f);c.St.U=25f;RaceDriver.Prepare(c.D,c.C,road,c.Rs,.95f);
    Car cop=Police(1);Start(cop,road,28,-1.5f);cop.St.U=26f;cop.D.Police=true;cop.D.PushKind=1;cop.D.PushSide=i%2==0?-1:1;cop.D.PushUntil=RaceDriver.PitPush;
    float maxSlip=0f;for(int q=0;q<Sub*8;q++){RaceDriver.Control(c.D,c.C,c.St,road,dt);CarPhysics.Step(c.C,c.St,road,dt);RaceDriver.Walls(c.C,c.St,road);
     if(cop.D.PushKind!=0){Vector3 at=c.St.Pos-c.St.Fw*c.C.HalfLength*.85f+c.St.Rt*cop.D.PushSide*c.C.HalfWidth;cop.St.Pos=at+c.St.Rt*cop.D.PushSide*.3f-c.St.Fw*cop.C.HalfLength*.9f;cop.St.Yaw=c.St.Yaw;RaceDriver.Pushing(cop.D,cop.C,cop.St,c.C,c.St,dt);} // (the unit kept on its rear corner while the push lasts)
     maxSlip=Math.Max(maxSlip,Math.Abs(c.St.Slip)*Mathf.Rad2Deg);}
    if(maxSlip>45f)spun++;worst=Math.Max(worst,maxSlip);n++;}
   spunAll+=spun;rng=new System.Random(300+t*7);Car e=Typed(TypeModels[t],TypeClass[t],TypeSize(t),0);
   Console.WriteLine(string.Format("{0,-8} {1,5:F0} kg: spun {2} of 4, worst slip {3,3:F0} deg",CarTypes.Name(e.C.Type),e.C.Mass,spun,worst));}
  Console.WriteLine("   => spun "+spunAll+" of "+n);}
 // wet: the city sprint dry, wet, and wet with puddles everywhere at the dips - times, hard hits, spins
 static void Wet(){foreach(float w in new[]{0f,.6f,1f}){RaceDriver.Wet=w;RaceCourse k=City();rng=new System.Random(55);int hits=0,spun=0,dnf=0;float sum=0f;
   for(int i=0;i<12;i++){Car c=Make(i%4,i);Start(c,k,1,0f);Run r=Drive(c,k,k.FinishAt-2f,2000,false);hits+=(int)r.HardHits;if(!r.Done)dnf++;else sum+=r.Time;if(r.MaxSlip>60f)spun++;}
   int dips=0;for(int i=0;i<k.Dip.Length;i++)if(k.Dip[i]>0f)dips++;
   Console.WriteLine(string.Format("wet {0:F1}: mean {1,5:F1} s, hard kerb hits {2}, spun {3}, unfinished {4} (puddle points on the course {5})",w,sum/Math.Max(1,12-dnf),hits,spun,dnf,dips));}RaceDriver.Wet=0f;}
 // branch: the map from a way round onto the main course (RaceCourse.ToMain) on two synthetic courses
 static void BranchMap(){RaceCourse main=new Gen(5f,5f).Straight(100).Straight(200).Straight(100).Build(false,1),alt=new Gen(5f,5f).Straight(100).Arc(90,40).Arc(-90,40).Straight(100).Build(false,1);
  int mEnd=main.At(0,300f),aEnd=alt.At(0,100f+Mathf.PI*40f);System.Collections.Generic.List<int> me=new System.Collections.Generic.List<int>{main.At(0,100f),mEnd},ae=new System.Collections.Generic.List<int>{alt.At(0,100f),aEnd};
  RaceBranches.Map(alt,main,ae,me);bool ok=true;
  foreach(float sv in new[]{0f,50f,100f,150f,alt.S[aEnd],alt.S[aEnd]+50f}){float sm=alt.ToMain(sv);Console.WriteLine(string.Format("way round at {0,6:F1} m -> main course {1,6:F1} m",sv,sm));}
  float a1=alt.ToMain(alt.S[aEnd]),b1=main.S[mEnd];if(Math.Abs(a1-b1)>1f)ok=false;if(alt.ToMain(50f)!=50f)ok=false;
  Console.WriteLine(ok?"   => PASS: the ways meet again at the same distance":"   => FAIL");}
}
