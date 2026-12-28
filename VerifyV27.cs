using System;
using System.Collections.Generic;
using CitiesStreetRacing;
using UnityEngine;
// v27: police cars read by the car book.
static partial class VerifyHarmony {
 static RmSpec PSpec(CarFacts f,Vector3 size){return CarBook.Stock(f,f.Bike?CarType.Bike:CarTypes.Of(f.Model,size,0,true),size,1f);}
 static void V27_PoliceRead(){Vector3 saloon=new Vector3(1.95f,1.5f,4.9f),suv=new Vector3(2f,1.85f,5f),low=new Vector3(1.98f,1.2f,4.5f),van=new Vector3(2f,2.3f,5.5f);string told="";
  foreach(string[] q in new[]{ //  title, asset, brand, class, kind
   new[]{"Police Car","Police Car","","1","Luxury"},new[]{"Polizei","123456789.Polizei_Data","","1","Luxury"},new[]{"Sheriff patrol","2233445566.Sheriff_Data","","1","Luxury"},
   new[]{"Ford Crown Victoria Police Interceptor","1111111.CVPI_Data","Ford","2","Luxury"},new[]{"Dodge Charger Hellcat Police","2222222.Hellcat Police_Data","Dodge","3","Classic"},new[]{"Lamborghini Huracan Polizia","3333333.Huracan Polizia_Data","Lamborghini","3","Exotic"},
   new[]{"Opel Astra Polizei","4444444.Astra Polizei_Data","Opel","1",""},new[]{"BMW M5 Police","5555555.M5 Police_Data","BMW","3",""},new[]{"Nissan Patrol Police","6666666.Nissan Patrol Police_Data","Nissan","",""}}){
   Vector3 s=q[4]=="Exotic"?low:saloon;CarFacts f=CarBook.ReadDuty(q[0],q[1],s,false);RmSpec z=PSpec(f,s);told+="\n   "+q[0]+": "+CarBook.DutyWords(f,RmPatrol.Letter(z))+", "+f.Kind+", rated "+RmTune.Rating(z)+", "+(z.Top*3.6f).ToString("0")+" km/h";
   Require(f.Brand==q[2],"v27 police: "+q[0]+" is a "+f.Brand);if(q[3].Length>0)Require(f.Class==int.Parse(q[3]),"v27 police: "+q[0]+" is in class "+CarBook.Letter(f.Class));if(q[4].Length>0)Require(f.Kind.ToString()==q[4],"v27 police: "+q[0]+" is a "+f.Kind);
   Require(f.Model==q[1]&&f.Title==q[0]&&z.Power==RmPower.Ram&&z.Shots==0,"v27 police: "+q[0]+" stays a police car");CarFacts g=CarBook.ReadDuty(q[0],q[1],s,false);Require(g.Top==f.Top&&g.Accel==f.Accel&&g.Class==f.Class,"v27 police: read twice, the same car");}
  CarFacts u=CarBook.ReadDuty("Police SUV","a.Police SUV_Data",suv,false),v=CarBook.ReadDuty("Police Van","b.Police Van_Data",van,false),k=CarBook.ReadDuty("Police Motorcycle","c.Police bike_Data",new Vector3(.8f,1.4f,2.3f),true);
  Require(u.Kind==CarKind.Suv&&u.Class==1&&v.Type==CarType.Van&&v.Class==0&&k.Bike&&k.Class>=1,"v27 police: an SUV, a van and a bike are told by how they are built");Require(RmTune.Rating(PSpec(v,van))<RmTune.Rating(PSpec(u,suv)),"v27 police: the van is the slowest");
  foreach(string odd in new[]{"","   ","\u8b66\u5bdf","Police","police police police",null}){CarFacts f=CarBook.ReadDuty(odd,odd,new Vector3(float.NaN,0f,-3f),false);Require(RmMath.Ok(f.Top)&&f.Top>0f&&f.Accel>0f&&f.Price>0,"v27 police: an odd name is still a car");}
  Pass("police cars are read by name, maker and size:"+told);}

 // On a straight and through its gears: how far behind a police car is after so many seconds, both flat out from the same place.
 static float PGap(RmSpec me,RmSpec cop,float secs){RmWorld w=new RmWorld();RmCar a=new RmCar(me,Vector3.zero,0f),b=new RmCar(cop,new Vector3(6f,0f,-12f),0f);a.V=b.V=new Vector3(0f,0f,14f);RmInput go=new RmInput{Throttle=1f};RmRun(a,w,go,secs);RmRun(b,w,go,secs);return a.P.z-b.P.z;}
 static void V27_PoliceChase(){Vector3 saloon=new Vector3(1.95f,1.5f,4.9f),low=new Vector3(1.98f,1.2f,4.5f);CarFacts plain=CarBook.ReadDuty("Police Car","Police Car",saloon,false),fast=CarBook.ReadDuty("Lamborghini Huracan Polizia","3.Huracan Polizia_Data",low,false);
  RmSpec[] mine=new RmSpec[5];string told="";System.Random r=new System.Random(3);foreach(string n in new[]{"Ferrari 458","Lamborghini Aventador","BMW M5","Ford Mustang GT","Honda Civic","Volkswagen Golf","Fiat Panda","Toyota Supra","Bugatti Chiron","Dacia Logan"})foreach(float parts in new[]{0f,1.5f,3f}){Vector3 s=n.StartsWith("F")||n.StartsWith("L")||n.StartsWith("Bu")?low:saloon;CarFacts f=CarBook.Read(n,n,s,false);RmSpec z=RmTune.Apply(CarBook.Stock(f,f.Type,s,1f),RmTune.Rival(r,parts,.5f),true);int k=Array.IndexOf(GarageBench.Classes,RmPatrol.Letter(z));if(mine[k]==null||k==4&&RmTune.Rating(z)<RmTune.Rating(mine[k]))mine[k]=z;}
  float was=-1e9f;for(int k=0;k<5;k++){if(mine[k]==null)continue;RmSpec cop=PSpec(plain,saloon),old=PSpec(null_(),saloon);RmPatrol.Fit(cop,1);float gap=PGap(mine[k],cop,20f);RmTune.Match(old,mine[k],1);float before=PGap(mine[k],old,20f);told+="\n   class "+GarageBench.Classes[k]+" ("+RmTune.Rating(mine[k])+") from a plain patrol ("+RmPatrol.Letter(cop)+" "+RmTune.Rating(cop)+"): "+gap.ToString("0")+" m ahead after 20 s, before v27 "+before.ToString("0")+" m";if(k==0)continue;Require(gap>was-25f,"v27 chase: a better car gets further away");was=gap;}
  Require(mine[4]!=null,"v27 chase: there is a class S car");RmSpec p5=PSpec(plain,saloon);RmPatrol.Fit(p5,5);Require(PGap(mine[4],PSpec(plain,saloon),20f)>200f,"v27 chase: a class S car leaves a plain patrol far behind");Require(PGap(mine[4],p5,20f)>90f,"v27 chase: also one built to catch racers");
  RmSpec hot=PSpec(fast,low);RmPatrol.Fit(hot,5);float h=PGap(mine[4],hot,20f);Require(h<110f,"v27 chase: a police supercar stays with it ("+h.ToString("0")+" m)");Require(PGap(mine[1]??mine[0],PSpec(fast,low),20f)<0f,"v27 chase: and runs down a slow car");
  Pass("a chase is decided by the cars:"+told+"\n   class S from a police supercar at five stars: "+h.ToString("0")+" m");}
 static CarFacts null_(){return new CarFacts{Model="Police Car",Type=CarType.Police};}

 static void V27_PoliceSent(){List<int> all=new List<int>{380,395,520,690};int[] low=new int[4],top=new int[4];System.Random r=new System.Random(1);for(int i=0;i<4000;i++){low[RmPatrol.Pick(all,1,r.NextDouble())]++;top[RmPatrol.Pick(all,5,r.NextDouble())]++;}
  Require(low[0]+low[1]>3200&&low[3]<200,"v27 police: for a small thing the plain ones come");Require(top[3]>3000&&top[0]<250,"v27 police: for the most wanted the best");Require(RmPatrol.Pick(new List<int>(),3,.5)==-1&&RmPatrol.Pick(null,3,.5)==-1&&RmPatrol.Pick(new List<int>{400},5,.99)==0,"v27 police: one model or none");
  for(int l=1;l<=5;l++)Require(RmPatrol.Pick(all,l,0)>=0&&RmPatrol.Pick(all,l,1)<4,"v27 police: always one of them");Require(RmPatrol.Stage(1)==0&&RmPatrol.Stage(2)==0&&RmPatrol.Stage(3)==1&&RmPatrol.Stage(5)==3&&RmPatrol.Stage(9)==3&&RmPatrol.Stage(0)==0,"v27 police: what is done to them");
  // the city's own chases
  RacerStats was=null;for(int c=0;c<4;c++){RacerStats a=RacerRules.Police(0f,0f,0f,new CarFacts{Class=c}),b=RacerRules.Police(1f,1f,1f,new CarFacts{Class=c});Require(a.Top>=RacerRules.MinTop&&b.Top<=RacerRules.MaxTop&&b.Handling<.98f&&b.Accel<1f,"v27 city police: sane");if(was!=null)Require(a.Top>was.Top&&a.Accel>was.Accel&&a.Grip>was.Grip&&a.Brakes>was.Brakes,"v27 city police: a better class is better at everything");was=a;}
  RacerStats o=RacerRules.Police(.5f,.5f,.5f),n=RacerRules.Police(.5f,.5f,.5f,null);Require(o.Top==n.Top&&o.Accel==n.Accel,"v27 city police: one nobody has read is as before");Pass("the police send plain cars for small things and their best for the most wanted");}
}
