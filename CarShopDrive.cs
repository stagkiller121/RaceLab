using System;
using System.Collections.Generic;
using UnityEngine;
namespace CitiesStreetRacing {
 // v22, at the car shops and petrol stations while driving: nitro at the pump, dents straightened, a shop's opening day, and
 // the race against its own driver. The rules are in CarShopDays.cs. (Called from RacerModeForecourt.cs.)
 public sealed partial class RacerMode {
  static readonly Color PumpBlue=new Color(.25f,.55f,1f,1f);
  sealed class PumpLot {internal DealerSpot At;internal Vector3 Mark;internal bool Ok,Tried;internal GameObject Light;internal float D;}
  readonly List<PumpLot> pumps=new List<PumpLot>();DealerSpot[] pumpsFrom;float pumpsAt=-9f,pumpRest;bool pumpTold,pumpIn;static readonly Comparison<PumpLot> ByPump=(a,b)=>a.D.CompareTo(b.D);
  Lot mendLot,doorLot;float daysAt=-99f,doorAt=-99f;float mendFor;bool lotMend;

  // Every frame driven, before the car shops' own lights.
  void ShopFrame(float dt){if(pumpRest>0f)pumpRest-=dt;bool live=phase==Phase.Roam||phase==Phase.Race;Vector3 here=me.C.P;
   if(Time.unscaledTime-pumpsAt>.7f){pumpsAt=Time.unscaledTime;DealerSpot[] now=DealerCity.Pumps;if(now!=pumpsFrom){pumpsFrom=now;for(int k=pumps.Count-1;k>=0;k--)if(Array.IndexOf(now,pumps[k].At)<0){PumpDark(pumps[k]);pumps.RemoveAt(k);}foreach(DealerSpot s in now){bool known=false;foreach(PumpLot l in pumps)if(l.At==s)known=true;if(!known)pumps.Add(new PumpLot{At=s});}}
    foreach(PumpLot l in pumps){Vector3 d=(l.Ok?l.Mark:l.At.Door)-here;l.D=l.Tried&&!l.Ok?1e18f:d.x*d.x+d.z*d.z;}pumps.Sort(ByPump);
    // (one place a time is looked for, the nearest one's)
    for(int k=0;k<pumps.Count&&pumps[k].D<700f*700f;k++)if(!pumps[k].Tried){PumpFind(pumps[k]);break;}
    for(int k=0;k<pumps.Count;k++){PumpLot l=pumps[k];bool lit=live&&l.Ok&&k<4&&l.D<450f*450f;if(lit&&l.Light==null){l.Light=Beam(new Color(PumpBlue.r,PumpBlue.g,PumpBlue.b,.3f),2.2f,14f);if(l.Light!=null)l.Light.transform.position=l.Mark+Vector3.up*6f;}else if(!lit)PumpDark(l);}
    if(phase==Phase.Roam)DoorFolk();}
   bool in_=false;if(live){float glow=GateGlow;for(int k=0;k<pumps.Count&&k<4;k++){PumpLot l=pumps[k];if(l.Light==null)continue;Vector3 d=l.Mark-here;float q=d.x*d.x+d.z*d.z;FxDraw.Tint(l.Light.GetComponent<Renderer>(),PumpBlue,pumpRest>0f?glow*.25f:glow,.6f*Inside(Mathf.Sqrt(q)));if(q<CarShopDays.PumpReach*CarShopDays.PumpReach&&Math.Abs(d.y)<4f)in_=true;}}
   if(in_)PumpIn(!pumpIn);pumpIn=in_;Mending(dt);}
  void PumpFind(PumpLot l){l.Tried=true;Vector3 p;float y;if(!city.Snap(l.At.Door,45f,Vector3.forward,out p,out y)||!RmMath.Ok(p)||Math.Abs(p.y-l.At.Door.y)>5f||(p-l.At.Door).sqrMagnitude>45f*45f)return;foreach(Lot o in lots)if(o.Ok&&(o.Mark-p).sqrMagnitude<20f*20f)return;foreach(PumpLot o in pumps)if(o!=l&&o.Ok&&(o.Mark-p).sqrMagnitude<25f*25f)return;l.Mark=p;l.Ok=true;}
  void PumpDark(PumpLot l){if(l.Light!=null)Destroy(l.Light);l.Light=null;}
  // In a pump's light (first: just come in).
  void PumpIn(bool first){RmCar c=me.C;if(me.Duty||At()!=null)return;switch(CarShopDays.Roll(c.Tank,c.Full,c.Speed,pumpRest,Shop.Cash,Shop.Free)){
     case CarShopDays.Pump.Yes:if(!Shop.Spend(CarShopDays.Nitro))return;c.Tank=c.Full;pumpRest=CarShopDays.NitroRest;pumpTold=true;cashDirty=true;if(sound!=null)sound.Gate();Popup(Shop.Free?"NITRO FULL":"NITRO FULL, "+GarageBench.Money(CarShopDays.Nitro),2f,PumpBlue);break;
     case CarShopDays.Pump.Fast:if(first&&!pumpTold){pumpTold=true;HudSay("Roll slowly past the blue flare and your nitro fills up for "+GarageBench.Money(CarShopDays.Nitro),0);}break;
     case CarShopDays.Pump.Poor:if(first)HudSay("Nitro costs "+GarageBench.Money(CarShopDays.Nitro)+" here",0);break;}}

  // ---- quick service ----
  bool CanMend(Lot l){return l!=null&&me!=null&&!me.Duty&&!Testing&&me.C.Damage>0f&&CarShopDays.Mends(l.At.Kind,l.At.Model);}
  string MendKey(){return (byPad?"RB":"G")+": mend it, "+(Shop.Free?"free":GarageBench.Money(CarShopDays.Mend));}
  void MendStart(){if(mendFor>0f||!CanMend(atLot))return;if(me.Law.Chased){Popup("LOSE THE POLICE FIRST",2f,new Color(.6f,.72f,1f));return;}if(Shop.Cash<CarShopDays.Mend&&!Shop.Free){Popup("THAT COSTS "+GarageBench.Money(CarShopDays.Mend),2f,new Color(1f,.75f,.3f));return;}mendLot=atLot;mendFor=CarShopDays.MendStand;Popup("MENDING: STAND STILL",CarShopDays.MendStand,DealerTeal);}
  void Mending(float dt){if(mendFor<=0f)return;if(phase!=Phase.Roam||atLot!=mendLot||me.C.Speed>1.5f||me.Law.Chased){mendFor=0f;mendLot=null;if(phase==Phase.Roam)Popup("NOT MENDED, NOTHING PAID",2f,new Color(1f,.75f,.3f));return;}
   if((mendFor-=dt)>0f)return;mendFor=0f;mendLot=null;if(!Shop.Spend(CarShopDays.Mend))return;Repair(me);cashDirty=true;if(sound!=null)sound.Gate();Popup("AS GOOD AS NEW",2.2f,DealerTeal);}

  // ---- the opening day ----
  internal static long ShopHours{get{return DateTime.UtcNow.Ticks/TimeSpan.TicksPerHour;}}
  internal static CarShopDays.Day ShopDay(DealerSpot s){ReadCareer();return CarShopDays.At(s,Career,DateTime.Now,ShopHours);}
  internal static void ShopOpen(DealerSpot s){ReadCareer();CarShopDays.Opened(Career,CarShopDays.Lot(s),ShopHours);if(On)CareerDirty=true;else SaveCareer();}
  static string DayLine(CarShopDays.Day d){return d.Open?"  Opening day: everything 10% off":d.Car.Length>0?"  Your "+CarPicker.Nice(d.Car)+" is 15% off today":"";}
  // Six people before a car shop on its opening day: the crowd's own figures (RacerModeShow.cs), put there while the player is still some way off. (once a second)
  void DoorFolk(){if(Time.unscaledTime-daysAt>20f){daysAt=Time.unscaledTime;foreach(Lot o in lots)o.Day=ShopDay(o.At);}if(!Crowds||fanBad>6)return;Lot l=null;bool any=false;for(int k=0;k<lots.Count&&k<8;k++)if(lots[k].Ok&&lots[k].Day!=null&&lots[k].Day.Open){any=true;if(lots[k].D<230f*230f){l=lots[k];break;}}if(!any)return;
   if(l==null){if(fanSpare.Count<6&&fans.Count==0&&RmHudShow.CrowdTime(false,me.C.Speed))FanBody();return;} /* (bodies are made while the player hardly moves) */
   if(doorLot==l&&(fans.Count+fanTodo.Count>0||Time.unscaledTime-doorAt<20f)||l.D<70f*70f)return;doorAt=Time.unscaledTime;FansRest();doorLot=l;Vector3 to=l.At.Door-l.Mark;to.y=0f;float far=to.magnitude;if(far<2f)return;to/=far;Vector3 side=new Vector3(to.z,0f,-to.x);
   for(int k=0;k<6;k++)fanTodo.Add(new FanSpot{From=l.Mark,At=l.At.Door+side*((k-2.5f)*1.5f)+to*(.4f*(k&1))});}

  // ---- the shop's own driver ----
  static VehicleInfo[] shopFrom;static List<CarFacts> shopFacts;
  internal static List<CarFacts> ShopFacts(){VehicleInfo[] all=Cars();if(all==shopFrom)return shopFacts;List<CarFacts> l=new List<CarFacts>();foreach(VehicleInfo v in all){CarFacts f=v!=null?CarBook.Of(v):null;if(f!=null)l.Add(f);}l.Sort((a,b)=>string.CompareOrdinal(a.Model,b.Model));shopFrom=all;return shopFacts=l;}
  partial void OnEvents_Deal(){try{RmEvent e=ShopEvent();if(e!=null)events.Add(e);}catch(Exception ex){if(lotErrors++<5)Debug.LogWarning("[RaceLab] A car shop's driver: "+ex);}}
  RmEvent ShopEvent(){if(me==null||graph==null||Shop.Free||Shop.AllCars||!CarShopDays.Waits(Career,RmDays.Date(DateTime.Now)))return null;CarFacts own=CarBook.Of(MyOwn);List<DealerSpot> l=new List<DealerSpot>();foreach(DealerSpot s in DealerCity.Spots)if(s.Kind!=DealerKind.Garage)l.Add(s);Vector3 here=me.C.P;l.Sort((a,b)=>RmMath.Flat(a.Door-here).sqrMagnitude.CompareTo(RmMath.Flat(b.Door-here).sqrMagnitude));
   for(int i=0;i<l.Count&&i<3;i++){DealerSpot s=l[i];List<CarFacts> all=ShopFacts();int k=CarShopDays.Driver(all,DealerBook.Stock(all,s.Mask,Career.Open,s.Seed,ShopHours),Career.Open,own!=null&&own.Bike,Shop.Has);if(k<0)continue;
    List<int> near=new List<int>();foreach(int n in starts){if(n>=graph.P.Count)continue;float d=RmMath.Flat(graph.P[n]-s.Door).sqrMagnitude;if(d>350f*350f)continue;bool close=NearGarage(graph.P[n],30f);foreach(RmEvent o in events)if((o.Start-graph.P[n]).sqrMagnitude<60f*60f)close=true;if(!close)near.Add(n);}
    Vector3 door=s.Door;near.Sort((a,b)=>(graph.P[a]-door).sqrMagnitude.CompareTo((graph.P[b]-door).sqrMagnitude));
    for(int t=0;t<near.Count&&t<5;t++){RmEvent e=RmEvent.Make(graph,near[t],RmKind.Duel,1300f,rnd);if(e==null)continue;uint h=DealerBook.Mix(s.Seed,(uint)RmDays.Date(DateTime.Now));float mean=me.B==null?0f:me.B.Mean(false);
     e.Name="Beat the shop: "+s.Name;e.R=new RmRules{Tag=CarShopDays.Tag(CarShopDays.Lot(s),all[k].Model),Foes=new[]{new RmFoe{Name=Names[(int)(h%(uint)Names.Length)],Model=all[k].Model,Talent=Mathf.Clamp01(Skill*.9f+.1f),B=RmTune.Rival(rnd,mean,Skill)}}};return e;}}
   return null;}
  void ShopOver(RmWhy why,int place){uint lot;string model;if(race==null||race.Who.Length<2||!CarShopDays.Read(rules.Tag,out lot,out model))return;if(why!=RmWhy.Finished||place!=1){notes.Add("Beat the shop's driver before midnight and the "+CarPicker.Nice(model)+" costs 15% less");return;}
   CarShopDays.Beat(Career,lot,model,RmDays.Date(DateTime.Now));CareerDirty=true;daysAt=-99f;string name="the shop";foreach(DealerSpot s in DealerCity.Spots)if(CarShopDays.Lot(s)==lot)name=s.Name;notes.Add("The "+CarPicker.Nice(model)+" costs 15% less at "+name+" until midnight");}

  // What the driver is at, for the crash recorder: one number a frame, put into words only when it changes. (-1: not driving)
  internal static int Doing{get{RacerMode m=Me;return !On||m==null?-1:(int)m.phase|(m.dealing||m.halling?8:m.garage?16:0)|(m.chased?32:0);}}
  internal static string DoingText(int d){return ((d&8)!=0?"in a car shop":(d&16)!=0?"in the garage":(d&7)==(int)Phase.Count?"race countdown":(d&7)==(int)Phase.Race?"racing":(d&7)==(int)Phase.Done?"race over":"driving about")+((d&32)!=0?", police after them":"");}

  void ShopMap(){if(phase!=Phase.Roam)return;foreach(PumpLot l in pumps)if(l.Ok){map.Named=map.Kind="Petrol station";map.Dot(l.Mark,3.4f,PumpBlue,false,2);}}
  void ShopLeave(){foreach(PumpLot l in pumps)PumpDark(l);pumps.Clear();pumpsFrom=null;pumpsAt=-9f;pumpRest=mendFor=0f;pumpIn=false;mendLot=doorLot=null;daysAt=doorAt=-99f;}
 }
}
