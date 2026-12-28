using System;
using System.Collections.Generic;
using UnityEngine;
namespace CitiesStreetRacing {
 // v25: "Auto Cim Progress" in the city. While the switch in the citizen's window is on, nobody is asked: the citizen goes to race
 // meets (or doesn't), races their own car as it stands in the garage, drives to the car shops for parts and cars, pays the
 // pound, makes enemies, and gets on in the career, all with the player's own money and garage. It rests while the player drives.
 // Main thread, but for Car, Who and Hunted, which the race engine reads. What they decide: CimAutoRules.cs.
 public static class CimAuto {
  // ---- for the races (any thread) ----
  public static volatile ushort Car;            // their own car, while it is one of a meet's
  static volatile int who=-1;static volatile bool hunted;static volatile ushort hunter;static volatile RmBuild build;static volatile string buildOf="";
  public static bool Drives(ushort car,out Persona p){int w=who;p=w<0?Persona.Racer:(Persona)w;return car!=0&&car==Car&&w>=0;}
  public static RmBuild Build(ushort car,string model){RmBuild b=build;return car!=0&&car==Car&&b!=null&&buildOf==model?b:null;}
  // Somebody with a grudge is in the race too: the first car that asks. Whoever it is goes for them whenever they are near.
  internal static void Hunt(ushort id,DriverState d,bool same){if(!hunted||Car==0||id==Car||!same)return;if(hunter==0)hunter=id;if(hunter!=id||d.Mind==null)return;d.Mind.Nemesis=Car;if(d.Mind.Anger<.6f)d.Mind.Anger=.6f;}

  // ---- the switch and what it keeps ---- (in the career file: the same citizen's life in every city)
  static RmCareer C{get{RacerMode.ReadCareer();return RacerMode.Career;}}
  public static bool On{get{return C.Num("auto.on")==1;}set{if(value==On)return;C.Set("auto.on",value?"1":null);RacerMode.SaveCareer();next=0f;errand=25f;Plan=value?"Looking around":"";}}
  public static AutoStyle Style{get{return (AutoStyle)Mathf.Clamp(C.Num("auto.style"),0,3);}set{if(value==Style)return;C.Set("auto.style",(int)value);RacerMode.SaveCareer();}}
  public static string Plan="";static string[] lines=new string[0];static string linesOf=null;
  public static string[] Log{get{string s=C.Get("auto.log");if(!ReferenceEquals(s,linesOf)){linesOf=s;lines=CimAutoRules.Read(s);}return lines;}}
  public static List<string> Foes(){List<string> l=new List<string>();foreach(string n in RacerMode.RivalNames){RmPast p=RmMemory.Of(C,n);if(p.Mood<=-20&&p.Rams>0)l.Add(n);}return l;}
  static readonly System.Random dice=new System.Random();static double Roll{get{return dice.NextDouble();}}
  static void Tell(string t,Color c,Ic i){C.Set("auto.log",CimAutoRules.Add(C.Get("auto.log"),t));PlayerLife.Say(t,c,i);RacerMode.SaveCareer();}

  static float next,errand=25f,trip;static ushort going;static AutoDo want;static int most;static bool home;
  internal static void Clear(){Car=hunter=0;hunted=false;who=-1;build=null;buildOf="";next=0f;errand=25f;trip=0f;going=0;want=AutoDo.None;Plan="";}
  // From the window's own clock: the city's seconds. Free: not on the way to a race, at one, or with the police.
  internal static void Step(float dt,CimView v){if(v==null||dt<=0f||RacerMode.Out||PlayerDrive.Car!=0)return;bool busy=v.Out||v.Does==CimDoes.Held||v.Does==CimDoes.ToMeet||v.Does==CimDoes.AtMeet||v.Does==CimDoes.Racing;
   if(going!=0){trip+=dt;DealerSpot s=DealerCity.At(going);if(busy||s==null){going=0;return;}bool there=v.AtB==going;if(!there&&trip<CimAutoRules.ShopTrip)return;going=0;Spend(v,s,there);return;}
   if(busy||(errand-=dt)>0f)return;errand=CimAutoRules.NextErrand(Roll);if(RacerMode.Shopping)return;Errand(v);}

  // ---- to the meets ---- yes or no, decided by themselves. Called when there is a meet they could go to.
  internal static bool Decide(CimView v,string place){string why;bool go=CimAutoRules.Go(Now(v),CimAutoRules.Real(Style,v.Name),Roll,Roll,out why);place=place??"across town";
   Plan=go?"On the way to a race meet "+place:"Stays away from the meet "+place+": "+v.Name+" "+why;if(go)Tell(v.Name+" "+why+" and drives to the race meet "+place+".",Ui.Info,Ic.Flag);return go;}
  internal static float NextMeet(){return CimAutoRules.NextMeet(Roll);}
  // Their car is in it from here on (main thread; the car's number comes from the simulation: Meetups.Enlist).
  internal static void Ready(CimView v){VehicleInfo c=RacerMode.TheCar();RacerMode.ReadShop();if(c!=null){RmBuild b=RacerMode.Shop.For(c.name);buildOf=c.name;build=b;}bool on=On;who=on?(int)CimAutoRules.Drives(CimAutoRules.Real(Style,v.Name),v.Races):-1;hunter=0;hunted=on&&Foes().Count>0&&Roll<.55;}

  static VehicleInfo carOf;static CarFacts factsOf;
  static CarFacts Facts(VehicleInfo c){if(c!=carOf){carOf=c;factsOf=c!=null?CarBook.Of(c):null;}return factsOf;}
  static AutoNow Now(CimView v){RacerMode.ReadShop();RmGarage g=RacerMode.Shop;VehicleInfo c=RacerMode.TheCar();CarFacts f=Facts(c);AutoNow n=new AutoNow{Cash=g.Cash,Open=C.Open,Worth=f!=null?f.Price:0,Class=f!=null?f.Class:0,OwnCar=c!=null&&g.Owned.Contains(c.name),Work=v.Does==CimDoes.Work,Hot=c!=null&&RmBounty.Level(g.Wanted(c.name))>=2,Row=C.Num("auto.row"),Foes=Foes().Count};
   string model;n.Pound=RacerMode.Cheapest(out model);if(model!=null){VehicleInfo p=PrefabCollection<VehicleInfo>.FindLoaded(model);CarFacts q=p!=null?CarBook.Of(p):null;n.PoundWorth=q!=null?q.Price:0;}return n;}

  // ---- what they do with their money ----
  static void Errand(CimView v){RacerMode.ReadShop();RmGarage g=RacerMode.Shop;List<string> foes=Foes();
   if(foes.Count>0&&!g.Free&&Roll<CimAutoRules.Trouble(foes.Count)){int cost=g.Fine(CimAutoRules.Damage(g.Cash,Roll));if(cost>0){RacerMode.SaveShop();Tell(CimAutoRules.TroubleSays(foes[dice.Next(foes.Count)],v.Name,cost,Roll),Ui.Bad,Ic.Warn);return;}}
   if(g.Free||g.AllCars){Plan="Everything is free: nothing to save up for";return;}
   AutoNow n=Now(v);want=CimAutoRules.Plan(n,Roll,out most);if(want==AutoDo.None){Plan=n.OwnCar?"Saving up":"Racing a friend's car until there is money for one";return;}
   if(want==AutoDo.Pound){string m;int price=RacerMode.Cheapest(out m);if(m!=null&&RacerMode.PayPound(m)){Plan="Glad to have the "+Nice(m)+" back";Tell(v.Name+" paid "+CimRules.Money(price)+" and has the "+Nice(m)+" back from the pound.",Ui.Good,Ic.Car);}return;}
   if(want==AutoDo.Better&&CarDeal(n,null)==null)want=AutoDo.Part; /* (no shop has one they would take for that) */if(want==AutoDo.Part){CimAutoRules.Plan(n,1.0,out most);}
   DealerSpot at=want==AutoDo.Part?PartShop(n):CarShop(n);if(at==null){Plan=want==AutoDo.Part?"Saving up for better parts":"Looking for a car they can pay";return;}
   going=at.Id;trip=0f;Plan=(want==AutoDo.Part?"Off to ":"Off to look at a car at ")+(at.Name.Length>0?at.Name:"a car shop")+(want==AutoDo.Part?" for a new part":"");ushort b=at.Id;SimulationManager.instance.AddAction(delegate{PlayerLife.Visit(b);});}
  static string Nice(string model){VehicleInfo v=PrefabCollection<VehicleInfo>.FindLoaded(model);return v!=null?GarageWindow.Nice(v):CarPicker.Nice(model);}
  static bool Sells(DealerSpot s,bool cars){return s.Kind!=DealerKind.Garage&&(s.Kind==DealerKind.Cars||s.Kind==DealerKind.Shop||!cars);}
  // Cars on sale: at one shop, or at all of them (null).
  sealed class Deal {internal DealerSpot At;internal AutoOffer O;}
  static Deal CarDeal(AutoNow n,DealerSpot only){List<CarFacts> all=RacerMode.ShopFacts();List<AutoOffer> l=new List<AutoOffer>();List<DealerSpot> at=new List<DealerSpot>();long h=RacerMode.ShopHours;RmGarage g=RacerMode.Shop;foreach(DealerSpot s in DealerCity.Spots){if(only!=null&&s!=only||!Sells(s,true))continue;List<int> k=DealerBook.Stock(all,s.Mask,C.Open,s.Seed,h);
     for(int i=0;i<k.Count;i++){CarFacts f=all[k[i]];if(g.Owned.Contains(f.Model)||C.Get("law.imp."+f.Model).Length>0||PrefabCollection<VehicleInfo>.FindLoaded(f.Model)==null)continue;l.Add(new AutoOffer{Shop=at.Count,Model=f.Model,Kind=f.Kind,Class=f.Class,Bike=f.Bike,Worth=f.Price,Price=DealerBook.Price(f.Price,i==0?DealerBook.WeekOff(s.Seed,h):0f,false,g.Off)});at.Add(s);}}
   int b=CimAutoRules.Car(l,n,most,want==AutoDo.Buy,CimAutoRules.Taste(PlayerLife.View!=null?PlayerLife.View.Name:""),()=>Roll);return b<0?null:new Deal{At=at[b],O=l[b]};}
  static DealerSpot CarShop(AutoNow n){Deal d=CarDeal(n,null);return d!=null?d.At:null;}
  static Deal PartDeal(AutoNow n,DealerSpot only){VehicleInfo c=RacerMode.TheCar();if(c==null)return null;RmGarage g=RacerMode.Shop;RmBuild b=g.For(c.name);List<AutoOffer> l=new List<AutoOffer>();List<DealerSpot> at=new List<DealerSpot>();long h=RacerMode.ShopHours;float off=Mathf.Min(.35f,g.Off+RacerMode.HomeNow());
   foreach(DealerSpot s in DealerCity.Spots){if(only!=null&&s!=only||!Sells(s,true))continue;int cheap=RmStock.Special(s.Seed,h);foreach(int id in RmStock.At(s.Seed,h)){RmUpgrade u=RmStock.Of(id);if(b.HasUp(id))continue;RmUpgrade now=RmStock.Of(b.Up(u.Slot,false));l.Add(new AutoOffer{Id=id,Slot=u.Slot,Tier=u.Tier,Has=Math.Max(now!=null?now.Tier:0,b.Level(u.Slot,false)),Price=RmStock.Price(s.Seed,id,off,id==cheap)});at.Add(s);}}
   int k=CimAutoRules.Part(l,most,CimAutoRules.Real(Style,PlayerLife.View!=null?PlayerLife.View.Name:""),()=>Roll);return k<0?null:new Deal{At=at[k],O=l[k]};}
  static DealerSpot PartShop(AutoNow n){Deal d=PartDeal(n,null);return d!=null?d.At:null;}
  // There (or nobody drove them, or the bus never came: then they call, and it is delivered). What they came for may be gone: whatever else they like.
  static void Spend(CimView v,DealerSpot s,bool there){if(RacerMode.Shopping||RacerMode.Shop.Free){errand=20f;return;}AutoNow n=Now(v);most=Math.Min(most,n.Cash);string at=(there?" at ":" from ")+(s.Name.Length>0?s.Name:"a car shop");
   if(want==AutoDo.Part){Deal d=PartDeal(n,s);VehicleInfo c=RacerMode.TheCar();if(d==null||c==null||!n.OwnCar||!RacerMode.Shop.BuyUp(c.name,d.O.Id,d.O.Price)){Plan="Found no part they liked";return;}RacerMode.SaveShop();C.Add("deal.parts",1);Plan="Trying out the new part";Tell(v.Name+" bought "+RmStock.Of(d.O.Id).Name+" for the "+GarageWindow.Nice(c)+at+": "+CimRules.Money(d.O.Price)+".",Ui.Good,Ic.Gear);return;}
   {Deal d=CarDeal(n,s);VehicleInfo c=d!=null?PrefabCollection<VehicleInfo>.FindLoaded(d.O.Model):null;if(c==null||!RacerMode.BuyCar(c,d.O.Price,s.Id)){Plan="Found no car they liked";return;}RacerMode.Drives(c);Plan="Can't stop looking at the new car";Tell(v.Name+" bought a "+GarageWindow.Nice(c)+at+" for "+CimRules.Money(d.O.Price)+(n.OwnCar?"":". A car of their own again")+".",Ui.Gold,Ic.Car);}}

  // ---- how a race went ---- won: the purse; what it is with everything that comes with it
  internal static int Purse(int won){return On?CimAutoRules.Purse(won,Now(PlayerLife.View).Class):won;}
  internal static void Raced(CimNews k,CimView v){if(k!=CimNews.Won&&k!=CimNews.LostRace&&k!=CimNews.Wrecked||!On)return;RmCareer c=C;CarFacts f=Facts(RacerMode.TheCar());int cl=f!=null?f.Class:0,row=c.Num("auto.row");bool won=k==CimNews.Won;c.Set("auto.row",won?Math.Max(0,row)+1:Math.Min(0,row)-1);RmRep.Gain(c,CimAutoRules.Rep(k,cl));RacerMode.Shop.Off=RmGarage.RepOff(c.Rep);Plan=won?"In a good mood after the win":"Thinking about what went wrong";
   if(won){bool[] there=RacerMode.Classes();int boss=c.Num("auto.boss",-1);
    if(boss>=0&&RmHookmen.Shows(c,boss)){RmHookman h=RmHookmen.At(boss);int cash=RmHookmen.Cash(h.Class);bool up=RmHookmen.Win(c,boss);RacerMode.Shop.Pay(cash);RacerMode.SaveShop();RmRep.Gain(c,RmHookmen.Rep(h.Class));c.Set("auto.boss",(string)null);Tell(v.Name+" beat "+h.Nick+" and took home "+CimRules.Money(cash)+" more."+(up?" Class "+CarBook.Classes[Mathf.Clamp(c.Open,0,3)]+" is open now.":""),Ui.Gold,Ic.Trophy);}
    else RmHookmen.Won(c,cl,there);
    if(c.Num("auto.boss",-1)<0)foreach(RmHookman h in RmHookmen.All)if(RmHookmen.Shows(c,h.N)){c.Set("auto.boss",h.N);Tell(h.Nick+" has heard of "+v.Name+" and will be at the next meet. Win there to beat "+h.Nick+".",Ui.Warn,Ic.Flag);break;}}
   AutoStyle s=CimAutoRules.Real(Style,v.Name);if(Roll<CimAutoRules.Foe(s,k==CimNews.Wrecked)){string[] all=RacerMode.RivalNames;string foe=all[dice.Next(all.Length)];RmMemory.Rammed(c,foe,true);Tell(CimAutoRules.FoeSays(foe,v.Name,Roll),Ui.Bad,Ic.Warn);}RacerMode.SaveCareer();}
  // Arrested in their car, whoever let them go: it goes to the pound, the third time for good.
  internal static void Arrested(CimView v,bool drove){C.Set("auto.row",Math.Min(0,C.Num("auto.row"))-1);if(!drove||!RmMore.On(Mo.Impound))return;VehicleInfo c=RacerMode.TheCar();if(c==null)return;string nice=GarageWindow.Nice(c);int price;VehicleInfo after;int t=RacerMode.Seized(c,out price,out after);if(t==0)return;Plan="Lying low";Tell(CimAutoRules.Impounded(v.Name,nice,t,price,RacerMode.Shop.Loan.Length>0),Ui.Bad,Ic.Siren);}

  // ---- the card in the citizen's window ----
  internal static void Card(CimView v){Ui.BeginCard("Auto Cim Progress",Ic.Mind);bool on=On,now=Ui.Switch(on,"They live their racing life on their own","They decide which races to go to, and buy cars and parts with your money while you build. They never sell a car of yours.");if(now!=on)On=now;
   if(now){int s=(int)Style,p=Ui.Pills(s,CimAutoRules.Styles);if(p!=s)Style=(AutoStyle)p;Ui.Hint(p==3?"Aggressive: they push others off the road. That wins races and makes enemies.":p==1?"Careful: clean races, few enemies, and no racing while the police look for the car.":p==2?"Normal: a fair fight, most of the time.":v.Name+" is "+CimAutoRules.Styles[(int)CimAutoRules.Real(AutoStyle.Own,v.Name)].ToLowerInvariant()+" by nature.");
    if(Plan.Length>0)GUILayout.Label("Now: "+Plan+".",Ui.Bold);if(v.Low)GUILayout.Label("No races until things have calmed down.",Ui.Small);if(foesAt!=Time.frameCount/60){foesAt=Time.frameCount/60;List<string> f=Foes();foesSay=f.Count==0?"":"Enemies: "+string.Join(", ",f.ToArray())+".";}if(foesSay.Length>0)GUILayout.Label(foesSay,Ui.Body);
    string[] l=Log;if(l.Length>0){GUILayout.Space(Ui.Px(4));for(int i=0;i<l.Length&&i<5;i++)GUILayout.Label(l[i],Ui.Small);}}Ui.EndCard();}
  static int foesAt=-1;static string foesSay="";
 }
 public sealed partial class RacerMode {
  internal static string[] RivalNames{get{return Names;}}
  internal static bool Shopping{get{return GarageShop.Open||DealerShop.Open;}} // a window in which the player works on the cars themselves
  // The cheapest car in the pound that this city has (0, null: none).
  internal static int Cheapest(out string model){model=null;int best=0;foreach(KeyValuePair<string,string> q in Career.Notes){if(!q.Key.StartsWith(Pound,StringComparison.Ordinal))continue;string n=q.Key.Substring(Pound.Length);int p=Career.Num(q.Key);if(Shop.Owned.Contains(n)||Loaded(n)==null||model!=null&&p>=best)continue;best=p;model=n;}return best;}
  internal static void Drives(VehicleInfo v){Model=v.name;if(Shop.Loan.Length>0&&Shop.Owned.Contains(v.name))Shop.Loan="";SaveShop();Save();}
  internal static bool PayPound(string n){if(Career.Get(Pound+n).Length==0||!Shop.Spend(Career.Num(Pound+n)))return false;Career.Set(Pound+n,null);Shop.Owned.Add(n);VehicleInfo v=Loaded(n);CarFacts a=v!=null?CarBook.Of(v):null;VehicleInfo now=Chosen();CarFacts b=now!=null?CarBook.Of(now):null;if(v!=null&&(Shop.Loan.Length>0||a!=null&&(b==null||a.Price>b.Price)))Model=n;if(Shop.Owned.Contains(Model))Shop.Loan="";SaveShop();SaveCareer();Save();return true;}
  internal static bool[] Classes(){bool[] c=new bool[4];foreach(CarFacts f in ShopFacts())if(f.Class>=0&&f.Class<4)c[f.Class]=true;return c;}
 }
}
