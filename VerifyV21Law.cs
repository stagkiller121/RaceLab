using System;
using System.Collections.Generic;
using System.Reflection;
using CitiesStreetRacing;
using UnityEngine;
// Racer mode, the police of v21: money, bounties, who gets the units, spike strips, the helicopter's flight, hiding, the suspect.
public static partial class VerifyHarmony {
 static void V21_LawMoney(){
  bool up=true;for(int l=2;l<=5;l++)up&=RmStakes.Fine(l,0f)>RmStakes.Fine(l-1,0f)&&RmStakes.Escape(l,60f,true,0f)>RmStakes.Escape(l-1,60f,true,0f);Require(up&&RmStakes.Fine(1,0f)==150&&RmStakes.Fine(5,20000f)==4000,"law: the fine goes by the level and by what the car is wanted for");
  Require(RmStakes.Escape(3,120f,true,0f)>RmStakes.Escape(3,40f,true,0f)&&RmStakes.Escape(3,120f,true,15000f)>RmStakes.Escape(3,120f,true,0f)&&RmStakes.Escape(3,60f,false,0f)==0&&RmStakes.Escape(5,1e9f,true,1e9f)<=6000&&RmStakes.Escape(2,float.NaN,true,0f)==0,"law: a longer, hotter escape pays more, one nobody saw nothing");
  RmGarage g=new RmGarage{Cash=200};Require(g.Fine(RmStakes.Fine(4,0f))==200&&g.Cash==0&&g.Fine(500)==0&&g.Cash==0,"law: never fined more than there is");g=new RmGarage{Cash=5000};Require(g.Fine(700)==700&&g.Cash==4300,"law: else all of it");g.Free=true;Require(g.Fine(700)==0&&g.Cash==4300,"law: nothing while everything is free");
  Require(RmStakes.Impound(0)==500&&RmStakes.Impound(30000)==3500&&RmStakes.Impound(-5)==500&&RmStakes.Plates(0f)==0&&RmStakes.Plates(10000f)==1500&&RmStakes.Fine(9,float.NaN)==2000&&RmStakes.Fine(-3,float.NaN)==150,"law: the pound, the plates, and numbers that are none");}

 // Who has the car afterwards: the police, whoever they raced for it, or the customer it belongs to.
 static void V21_LawPound(){
  Func<RmGarage> two=()=>{RmGarage q=new RmGarage();q.Owned.Add("mine");q.Owned.Add("other");q.Bounty["mine"]=20000f;return q;};RmGarage g=two();float b=g.Wanted("mine");
  Require(RmStakes.Pound(g,"mine",b,true,false)&&!RmStakes.Pound(g,"mine",5000f,true,false)&&!RmStakes.Pound(g,"mine",float.NaN,true,false),"law: caught in a most wanted car it goes to the pound, in any other it doesn't");
  Require(!RmStakes.Pound(g,"mine",b,true,true)&&g.Sell("mine",0)&&!g.Owned.Contains("mine")&&g.Owned.Count==1&&g.Wanted("mine")==0f,"law: raced for and caught: not to the pound, the winner gets it, and what it was wanted for goes with it");
  g=two();Require(!RmStakes.Pound(g,"mine",b,false,false)&&!RmStakes.Pound(g,"somebody's",b,true,false)&&!RmStakes.Pound(g,null,b,true,false),"law: a customer's car of the same model leaves the player's own alone");
  g.Free=true;bool free=RmStakes.Pound(g,"mine",b,true,false);g.Free=false;g.AllCars=true;Require(!free&&!RmStakes.Pound(g,"mine",b,true,false),"law: no pound while every car is free");}

 // Spikes: R gives good tyres, and nothing else.
 static void V21_LawTyres(){RmWorld w=new RmWorld();RmCar c=RmNew(CarType.Tuner);c.Damage=.6f;c.Shots=1;c.Meter=.3f;c.Blown=true;RmRun(c,w,new RmInput{Throttle=1f},10f);float slow=c.Speed,hurt=c.Damage;int shots=c.Shots;RmStrip.PutBack(c,new Vector3(5f,.2f,7f),1f);
  Require(!c.Blown&&c.Damage==hurt&&hurt>=.6f&&c.Shots==shots&&c.Speed==0f&&c.P.x==5f,"law: put back on the road it has good tyres, and every dent it had");c.Put(Vector3.zero,0f);RmRun(c,w,new RmInput{Throttle=1f},10f);Require(c.Speed>slow*1.5f&&Finite(c),"law: and drives at full speed again ("+(slow*3.6f).ToString("0")+" -> "+(c.Speed*3.6f).ToString("0")+" km/h)");}

 // What the driving screen says of a wanted car: there, on every screen, and on nothing else.
 static void V21_LawTag(){Require(RmWantedTag.Words.Length==RmBounty.Names.Length&&RmWantedTag.Words[0].Length==0,"law: a word for every level, none for a cool car");
  V20Probe(()=>{Func<RmMark,Rect> ink=m=>{if(m.Kind!='T')return m.R;float w=(m.T??"").Length*m.Size*.55f,x=(int)m.A%3==0?m.R.x:(int)m.A%3==1?m.R.center.x-w*.5f:m.R.xMax-w;return new Rect(x,m.R.center.y-m.Size*.5f,w,m.Size);};int seen=0;
   foreach(int[] z in V20Sizes)foreach(float size in new[]{.7f,1f,1.4f})for(int k=0;k<4;k++){RmDraw.ProbeW=z[0];RmDraw.ProbeH=z[1];RmDraw.Zoom=size;RmHudView v=V20View();v.Race=k<2;v.Mode=k%2;v.Keys=v.Race?0f:1f;v.Lamps=-1;v.KeyCaps=new[]{"W A S D","Space","Shift","F","E + direction","C","Q","R","H","M","P","Esc"};v.KeyDo=new[]{"drive","handbrake","nitro","special move","two wheels, wheelie","view","look back","back on the road","instruments","city map","replay","menu"};
     RmDraw.Probe.Clear();new RmHud().Draw(v);int others=RmDraw.Probe.Count;RmWantedTag.Draw(3);V20Look("the wanted car's word",2f);if(RmDraw.Probe.Count<=others){Fail("law: the word is not drawn");return;}Rect t=ink(RmDraw.Probe[RmDraw.Probe.Count-1]);seen++;
     for(int i=0;i<others;i++){RmMark m=RmDraw.Probe[i];if(m.Kind!='T'&&m.Kind!='F'&&m.Kind!='I'&&m.Kind!='M')continue;if(ink(m).Overlaps(t)){Fail("law: the wanted car's word lies on "+m.Kind+" "+m.T+" on "+z[0]+"x"+z[1]+" x"+size);return;}}}
   RmDraw.Probe.Clear();RmWantedTag.Draw(0);RmWantedTag.Draw(-1);RmWantedTag.Draw(9);Require(RmDraw.Probe.Count==0&&seen==V20Sizes.Length*12,"law: under the dial, on nothing else; nothing for a cool car");});}

 static void V21_LawBounty(){
  Require(RmBounty.Name(0f)=="COOL"&&RmBounty.Name(1500f)=="KNOWN"&&RmBounty.Name(6000f)=="WANTED"&&RmBounty.Name(15000f)=="MOST WANTED"&&RmBounty.Name(float.NaN)=="COOL","law: what they call a car");
  // a chase of a minute and a half makes a car known, a bad evening makes it most wanted
  float b=0f;Func<float> chase=()=>{for(int s=0;s<90;s++)b=RmBounty.Add(b,RmBounty.Chase(PursuitRules.Heat(s,2)));b=RmBounty.Add(b,RmBounty.Strike+2f*RmBounty.Offence(11f));return b=RmBounty.Add(b,RmBounty.Escape(3));};chase();Require(RmBounty.Level(b)==1,"law: one chase and the police know the car ("+b.ToString("0")+")");int n=1;while(RmBounty.Level(b)<3&&n<40){chase();n++;}Require(n>=4&&n<=9,"law: "+n+" of them and it is most wanted");
  Require(RmBounty.Add(b,1e5f)==RmBounty.Most&&RmBounty.Add(b,float.NaN)==b&&RmBounty.Add(float.NaN,5f)==5f&&RmBounty.Add(b,-5f)==b,"law: it has a top, and bad numbers do nothing");
  // it cools while another car is driven, the longer it stands the faster, and never below nothing
  Func<float,float,float> after=(from,minutes)=>{float x=from,r=0f;for(int s=0;s<minutes*60f;s++){r+=1f;x=RmBounty.Cool(x,r,1f);}return x;};float t5=15000f-after(15000f,5f),t10=after(15000f,5f)-after(15000f,10f);Require(t10>t5*1.02f&&after(15000f,20f)<6000f&&after(15000f,20f)>500f&&after(1500f,30f)<1f&&RmBounty.Cool(5f,99999f,1000f)==0f,"law: cools in the garage ("+after(15000f,10f).ToString("0")+" after 10 minutes, "+after(15000f,20f).ToString("0")+" after 20)");
  Require(RmBounty.Days(1000f,1)==880f&&RmBounty.Days(1000f,-3)==1000f&&RmBounty.Days(1000f,400)==RmBounty.Days(1000f,14)&&RmBounty.Days(1000f,14)>100f,"law: a little each day");
  // on the street
  Require(RmBounty.Least(0f)==1&&RmBounty.Least(2000f)==1&&RmBounty.Least(7000f)==2&&RmBounty.Least(20000f)==3&&RmBounty.More(0f)==0&&RmBounty.More(20000f)==2&&RmBounty.Reach(0f)==90f&&RmBounty.Reach(20000f)==140f&&RmBounty.Call(20000f)==.5f&&RmBounty.Call(0f)==1f,"law: a wanted car: harder, more of them, from further off, sooner");
  Func<float,float,float> notice=(speed,worth)=>{RmNotice q=new RmNotice();for(float t=0f;t<60f;t+=.25f)if(q.See(.25f,true,RmBounty.Rate(RmNotice.Rate(speed,false,false,false),worth)))return t;return 99f;};
  Require(notice(15f,0f)==99f&&notice(15f,2000f)==99f&&notice(15f,7000f)<9f&&notice(15f,20000f)<3.2f&&notice(30f,5000f)<notice(30f,0f)+.01f,"law: driven calmly a known car is left alone, a wanted one isn't");
  for(int k=0;k<200;k++){float yaw=k*.1f,d=k*.7f;Vector3 at=new Vector3(Mathf.Sin(k),0f,Mathf.Cos(k))*d;if(RmBounty.InView(Vector3.zero,yaw,at,90f)!=RmNotice.InView(Vector3.zero,yaw,at)){Fail("law: sees as a patrol always did");break;}}
  RmWanted w=new RmWanted{Least=3};w.Begin();Require(w.Level==3&&RmWanted.Units(w.Level,true,true)==4,"law: a chase of a most wanted car starts at three stars");w.Clear(0f);w.Least=0;w.Begin();Require(w.Level==1,"law: and any other at one");
  // the file
  RmGarage g=new RmGarage();g.Bounty["a, b=c"]=1234.5f;g.Bounty["x"]=.4f;g.Owned.Add("a, b=c");RmGarage h=RmGarage.Read(g.Write());Require(Math.Abs(h.Wanted("a, b=c")-1234.5f)<.01f&&!h.Bounty.ContainsKey("x"),"law: kept in the garage's file");
  RmCareer c=new RmCareer();c.Set("law.imp.Some Car_Data",3500);c.Set("law.rest.Some Car_Data","75");RmCareer e=RmCareer.Read(c.Write());Require(e.Num("law.imp.Some Car_Data")==3500&&e.Real("law.rest.Some Car_Data")==75f,"law: and what else there is in the career's");}

 static void V21_LawForce(){
  // everything that can be asked for, given out one unit at a time: never more than eight, always some for the player
  System.Random r=new System.Random(4);bool ok=true,mine=true;for(int run=0;run<300;run++){int racers=r.Next(1,8),chased=Math.Min(racers,RmForce.Chases(racers));int[] has=new int[chased];int me=0;bool after=run%2==0;for(int k=0;k<200;k++){int rest=0;foreach(int h in has)rest+=h;int who=r.Next(chased+1);
     if(who==chased){if(after&&RmForce.Room(true,true,me,rest,0,me,5))me++;}else if(RmForce.Room(false,after,me,rest,0,has[who],3))has[who]++;}int all=me;foreach(int h in has)all+=h;ok&=all<=RmForce.All;mine&=!after||me>=5;ok&=after||all<=6;}
  Require(ok,"law: never more than eight units, and two kept back for the player");Require(mine,"law: chased, the player gets theirs however many others are");Require(RmForce.Chases(1)==1&&RmForce.Chases(3)==2&&RmForce.Chases(7)==3&&!RmForce.Room(true,true,1,1,6,1,5),"law: how many are chased at once");
  Require(RmForce.Stays(2f,10f)&&!RmForce.Stays(2f,80f)&&!RmForce.Stays(12f,10f)&&!RmForce.Towed(8f,false)&&RmForce.Towed(20f,false)&&!RmForce.Towed(20f,true)&&RmForce.Towed(90f,true),"law: they stand round the one they caught, then its car goes, unseen if it can");
  // one that is held where it is gets caught by the same rule as the player: a unit there for three seconds
  RmWanted w=new RmWanted();w.Begin();bool esc,called,got=false;float t=0f;while(!got&&t<30f){got=w.Tick(.05f,1.5f,7f,true,1,1,out esc,out called);t+=.05f;}Require(got&&t<4f,"law: held up beside a unit another racer is caught in "+t.ToString("0.0")+" s, before it would be put back on the road");}

 static void V21_LawStrip(){
  float mid,half;bool gap=true;for(float kerb=1f;kerb<16f;kerb+=.25f)for(int side=-1;side<=1;side+=2){if(!RmStrip.Place(kerb,side,out mid,out half))continue;float left=mid-half+kerb,right=kerb-mid-half;gap&=Math.Max(left,right)>=RmStrip.Gap-.01f&&left>-.01f&&right>-.01f&&half>=1.19f;}
  Require(gap&&!RmStrip.Place(2.5f,1,out mid,out half)&&RmStrip.Place(6f,1,out mid,out half),"law: a strip always leaves a way past it");
  Vector3 at=new Vector3(10f,2f,50f),rt=Vector3.right;Func<float,float,float,bool,bool> run=(x,speed,y,ground)=>{bool hit=false;for(float z=20f;z<80f;z+=speed/60f)hit|=RmStrip.Crossed(new Vector3(x,y,z),new Vector3(x,y,z+speed/60f),ground,.95f,at,rt,3f);return hit;};
  Require(run(10f,20f,2f,true)&&run(12.9f,80f,2f,true)&&run(6.4f,30f,2f,true)&&run(10f,30f,2f,true)&&RmStrip.Crossed(at-Vector3.forward,at,true,.95f,at,rt,3f)!=RmStrip.Crossed(at,at+Vector3.forward,true,.95f,at,rt,3f)&&!run(5.5f,30f,2f,true)&&!run(14.5f,30f,2f,true),"law: over it at any speed, or past its end");Require(!run(10f,30f,2f,false)&&!run(10f,30f,9f,true)&&!RmStrip.Crossed(new Vector3(10f,2f,30f),new Vector3(10f,2f,70f),true,.95f,at,rt,3f)&&!RmStrip.Crossed(at,at,true,.95f,at,rt,3f),"law: not by a jump, not on the bridge over it, not by being put back on the road");
  // the others steer round it when they see it: a street 14 m wide, the strip over one side of it
  RmGraph g;Dictionary<ushort,RmRoad> roads;LawStreet(out g,out roads);int over=0,bad=0;for(int seed=1;seed<=8;seed++){RmCar c=RmNew(CarType.Tuner);RmPilot p=new RmPilot(c,seed,.6f);List<RmGraph.Edge> way=new List<RmGraph.Edge>();g.Way(0,g.P.Count-1,way);RmLine l=RmLine.Along(way,q=>roads[q],1f,null);p.Take(l);c.Put(new Vector3(2f,0f,20f),0f);c.V=c.Forward*20f;RmStrip.Place(7f,seed%2==0?1:-1,out mid,out half);Vector3 s=new Vector3(mid,0f,330f);
    List<RmDriver.Block> bl=new List<RmDriver.Block>{new RmDriver.Block{P=s,F=Vector3.forward,Half=half,Long=.4f}};RmWorld w=new RmWorld();bool hit=false;for(int k=0;k<60*25&&c.P.z<420f;k++){RmInput i=p.Think(1f/60f,bl,true);Vector3 was=c.P;c.Step(i,w,1f/120f);c.Step(i,w,1f/120f);hit|=RmStrip.Crossed(was,c.P,c.Grounded,c.S.Size.x*.5f,s,Vector3.right,half);}if(hit)over++;if(!Finite(c)||c.P.z<420f)bad++;}
  Require(bad==0&&over<=2,"law: other racers go round a strip they can see ("+over+" of 8 over it)");}
 static void LawStreet(out RmGraph g,out Dictionary<ushort,RmRoad> roads){g=new RmGraph();roads=new Dictionary<ushort,RmRoad>();for(int i=0;i<=8;i++)g.Add(new Vector3(0f,0f,i*100f));for(int i=0;i<8;i++){RmRoad q=new RmRoad{Seg=(ushort)(i+1),Half=10f,Kerb=7f,Drive=true,C=new[]{g.P[i],g.P[i+1]}};q.Bound();roads[q.Seg]=q;g.Join(i,i+1,q.Seg,100f,10f);}}

 static void V21_LawHeli(){
  // it comes, stays over a car that turns and brakes, goes round a tower, and leaves
  Vector3 car=Vector3.zero,v=new Vector3(0f,0f,30f);RmHeliFlight h=RmHeliFlight.From(car,Vector3.forward);float t=0f,far=0f,came=-1f,low=1e9f;const float dt=1f/50f;for(;t<120f;t+=dt){float a=t<20f?0f:Mathf.Sin((t-20f)*.2f)*2.4f;float s=t>80f&&t<90f?0f:40f;v=new Vector3(Mathf.Sin(a),0f,Mathf.Cos(a))*s;car+=v*dt;h.Step(car,v,car.y,false,false,dt);Vector3 d=h.P-car;float f=Mathf.Sqrt(d.x*d.x+d.z*d.z);if(came<0f&&f<60f)came=t;if(came>=0f&&t>came+4f){far=Math.Max(far,f);low=Math.Min(low,h.P.y-car.y);}if(!h.Sane)break;}
  Require(h.Sane&&came>0f&&came<14f&&far<100f&&low>20f,"law: the helicopter is there after "+came.ToString("0")+" s and stays within "+far.ToString("0")+" m, "+low.ToString("0")+" m up or more");
  float y=h.P.y;for(int k=0;k<300;k++)h.Step(car,Vector3.zero,car.y,true,false,dt);Require(h.P.y>y+40f&&h.P.y<car.y+RmHeliFlight.Highest+3f,"law: over a tower in its way");for(int k=0;k<1500;k++)h.Step(car,Vector3.zero,car.y,false,false,dt);Require(h.P.y<car.y+RmHeliFlight.High+6f,"law: and down again");
  Vector3 from=h.P;for(int k=0;k<600;k++)h.Step(car,Vector3.zero,car.y,false,true,dt);Require((h.P-from).magnitude>220f&&h.P.y>from.y+20f&&h.Sane,"law: up and away when it is over");RmHeliFlight z=h;z.Step(car,v,0f,false,false,0f);Require(z.P==h.P,"law: no time, no move");
  h.P=new Vector3(0f,5f,0f);h.V=Vector3.zero;h.Step(Vector3.zero,Vector3.zero,30f,false,false,dt);Require(h.P.y>=44f,"law: never into a hill");}

 static void V21_LawHide(){
  RmHide h=new RmHide();float t=0f;bool got=false;while(!got&&t<10f){got=h.Tick(.05f,true,0f,3f,1e9f);t+=.05f;}Require(got&&t>1.4f&&t<1.9f,"law: hidden after "+t.ToString("0.0")+" s");Func<bool,float,float,float,bool> tried=(at,speed,unseen,near)=>{RmHide q=new RmHide();bool any=false;for(int k=0;k<200;k++)any|=q.Tick(.05f,at,speed,unseen,near);return any;};
  Require(!tried(false,0f,5f,1e9f)&&!tried(true,9f,5f,1e9f)&&!tried(true,0f,1f,1e9f)&&!tried(true,0f,5f,20f),"law: not anywhere, not while driving, not in their sight, not with one round the corner");
  Vector3 p;Require(RmHide.Place("12.5, 60,-300.25",out p)&&p==new Vector3(12.5f,60f,-300.25f)&&!RmHide.Place("",out p)&&!RmHide.Place(null,out p)&&!RmHide.Place("1,2",out p)&&!RmHide.Place("a,b,c",out p)&&!RmHide.Place("NaN,0,0",out p),"law: where home is");}

 static void V21_LawSuspect(){
  float worn=0f;int hits=0;while(worn<1f&&hits<50){worn=RmDuty.Hurt(worn,12f);hits++;}Require(hits>=4&&hits<=10&&RmDuty.Pace(1f)==0f&&RmDuty.Pace(0f)>50f&&RmDuty.Pace(.5f)<RmDuty.Pace(.2f)&&RmDuty.Hurt(.3f,1f)==.3f&&RmDuty.Hurt(.3f,float.NaN)==.3f,"law: a suspect takes "+hits+" good hits");
  Require(RmStakes.Duty(1,30f)>500&&RmStakes.Duty(5,60f)>RmStakes.Duty(1,60f),"law: stopping one pays");
  // it runs along streets that join up, doesn't turn back, and drives them until it can't go on
  RmGraph g=new RmGraph();Dictionary<ushort,RmRoad> roads=new Dictionary<ushort,RmRoad>();const int N=9;for(int z=0;z<N;z++)for(int x=0;x<N;x++)g.Add(new Vector3(x*140f,0f,z*140f));ushort id=1;Action<int,int> join=(a,b)=>{RmRoad q=new RmRoad{Seg=id,Half=9f,Kerb=6f,Drive=true,C=new[]{g.P[a],g.P[b]}};q.Bound();roads[id]=q;g.Join(a,b,id++,140f,9f);};for(int z=0;z<N;z++)for(int x=0;x<N;x++){if(x+1<N)join(z*N+x,z*N+x+1);if(z+1<N)join(z*N+x,(z+1)*N+x);}
  bool ok=true;float least=1e9f;for(int seed=1;seed<=20;seed++){System.Random r=new System.Random(seed);int from=r.Next(N*N);RmGraph.Edge first=g.Out[from][0];List<RmGraph.Edge> way=RmDuty.Away(g,first,5000f,r);float sum=0f;int at=from;ushort last=0;foreach(RmGraph.Edge e in way){bool there=false;foreach(RmGraph.Edge o in g.Out[at])there|=o.Seg==e.Seg&&o.To==e.To;ok&=there&&e.Seg!=last;last=e.Seg;at=e.To;sum+=e.Len;}least=Math.Min(least,sum);}Require(ok&&least>=5000f,"law: its way out is one way on ("+least.ToString("0")+" m)");
  {System.Random r=new System.Random(2);List<RmGraph.Edge> way=RmDuty.Away(g,g.Out[40][0],3000f,r);RmLine l=RmLine.Start(way,q=>roads[q],1f,null);Require(l!=null&&l.Gate==null,"law: which makes a line without checkpoints");RmCar c=RmNew(CarType.Compact);RmPilot p=new RmPilot(c,3,.55f);p.Take(l);Vector3 d;Vector3 on=l.At(20f,out d);c.Put(on,Mathf.Atan2(d.x,d.z));RmWorld w=new RmWorld();List<RmDriver.Block> none=new List<RmDriver.Block>();float far=0f;for(int k=0;k<60*40;k++){if(!l.Done)l.Work();p.Flee=true;p.Limit=RmDuty.Pace(k<60*25?0f:k<60*32?.7f:1f);RmInput i=p.Think(1f/60f,none,true);c.Step(i,w,1f/120f);c.Step(i,w,1f/120f);if(k==60*25)far=p.Along;}Require(Finite(c)&&far>350f&&c.Speed<2.5f,"law: it gets "+far.ToString("0")+" m in 25 s, and stands once it has had enough ("+c.Speed.ToString("0.0")+" m/s)");}
  {RmGraph e=new RmGraph();e.Add(Vector3.zero);e.Add(new Vector3(0f,0f,90f));e.Join(0,1,1,90f,8f);Require(RmDuty.Away(e,e.Out[0][0],5000f,new System.Random(1)).Count==1,"law: a blind alley is the end of it");}
  // up a blind road of three pieces: to its end, round, and out again, all in one way
  {RmGraph e=new RmGraph();for(int i=0;i<4;i++)e.Add(new Vector3(0f,0f,i*80f));e.Add(new Vector3(300f,0f,0f));e.Add(new Vector3(300f,0f,300f));e.Add(new Vector3(-300f,0f,0f));for(int i=0;i<3;i++)e.Join(i,i+1,(ushort)(i+1),80f,8f);e.Join(0,4,4,300f,8f);e.Join(4,5,5,300f,8f);e.Join(5,6,6,670f,8f);e.Join(6,0,7,300f,8f);
   bool out_=true;for(int seed=1;seed<=20;seed++){List<RmGraph.Edge> way=RmDuty.Away(e,e.Out[0][0],5000f,new System.Random(seed));float sum=0f;int at=0,turns=0;for(int k=0;k<way.Count;k++){bool there=false;foreach(RmGraph.Edge o in e.Out[at])there|=o.Seg==way[k].Seg&&o.To==way[k].To;out_&=there;if(k>0&&way[k].Seg==way[k-1].Seg){turns++;out_&=e.Open(at)==1;}at=way[k].To;sum+=way[k].Len;}out_&=turns>=1&&sum>=5000f;}Require(out_,"law: at the end of a blind road it turns round, there and nowhere else");}}

 // What of the game and of the mod's own insides this counts on is really there.
 static void V21_LawParts(){Assembly m=typeof(RacerMode).Assembly;const BindingFlags all=BindingFlags.Static|BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic;Type p=m.GetType("CitiesStreetRacing.Pursuits",true);Require(p.GetMethod("HandOver",all)!=null&&p.GetMethod("HandedOver",all)!=null&&p.GetField("SuspectViews",all)!=null,"law: a chase of the city can be handed over");
  Type mode=typeof(RacerMode);foreach(string n in new[]{"OnEnter_Law","OnLeave_Law","OnFrame_Law","OnRules_Law","OnRace_Law","OnBusted_Law","OnEscaped_Law","OnKeys_Law","OnMenu_Law","OnDraw_Law","OnMap_Law","OnOver_Law","NewPlates","PoundPay","OnGui_Law"})if(mode.GetMethod(n,all)==null)Fail("law: "+n+" is there");
  Require(mode.GetField("keysFrom",all)!=null&&mode.GetField("keysFrom",all).FieldType==typeof(int),"law: the key that closed the map does nothing else (keysFrom)");
  Require(typeof(PlayerBuildingAI).IsAssignableFrom(typeof(HelicopterDepotAI))&&typeof(BuildingManager).GetMethod("GetServiceBuildings",new[]{typeof(ItemClass.Service)})!=null&&typeof(BuildingInfo).GetField("m_buildingAI")!=null,"law: the city's helicopter depots can be found");
  Require(typeof(PoliceCopterAI).IsSubclassOf(typeof(HelicopterAI))&&typeof(Vehicle).GetMethod("RenderInstance",new[]{typeof(RenderManager.CameraInfo),typeof(VehicleInfo),typeof(Vector3),typeof(Quaternion),typeof(Vector3),typeof(Vector4),typeof(Vector4),typeof(Vector3),typeof(float),typeof(Color),typeof(Vehicle.Flags),typeof(Vehicle.Flags2),typeof(int),typeof(InstanceID),typeof(bool),typeof(bool)})!=null,"law: the game's police helicopter can be drawn");}
}
