using System;
using System.Collections.Generic;
using UnityEngine;
namespace CitiesStreetRacing {
 // v21: the car dealers as the racer finds them - a light on the street before each of them, a mark on the map, and their
 // window over the stopped game - and whose car is whose: what the player owns, buys and sells, their first car, and what each car has done.
 // The beacon over a car shop, in numbers: how big it is seen from far off, how it breathes and goes round. (id: so that two don't do it together)
 public static class LotLight {
  public const float Tall=34f;
  public static float Size(float far){return Mathf.Clamp(4.5f+far*.02f,4.5f,22f);}
  public static float Beat(float t,int id){return .5f+.5f*Mathf.Sin(t*2.1f+id*.7f);}
  public static float Turn(float t,int id){return Mathf.Repeat(t*1.7f+id*.9f,2f*Mathf.PI);}
 }
 public sealed partial class RacerMode {
  // ================================================================== the player's cars
  // What the player's REP takes off cars and parts; asked for whenever a garage or a dealer opens.
  internal static float Discount(){ReadShop();ReadCareer();HomeOff=homeAsk||On&&Me!=null&&Me.shopAsk?HomeNow():0f;Shop.Off=RmGarage.RepOff(Career.Rep)+HomeOff;return Shop.Off;}
  static VehicleInfo LoadedCar(string model){if(string.IsNullOrEmpty(model)||!PrefabCollection<VehicleInfo>.LoadedExists(model))return null;VehicleInfo v=PrefabCollection<VehicleInfo>.FindLoaded(model);return v!=null&&v.m_generatedInfo!=null&&(v.m_vehicleType&VehicleInfo.VehicleType.Car)!=0?v:null;}
  // The car they drive, else the best they own that this city has; nobody goes without: with none at all the first one is a present.
  // (Null: every car is free or theirs, and any will do.)
  static VehicleInfo MyCar(){ReadShop();if(Shop.Loan.Length>0&&AnotherCar("")!=null)Shop.Loan=""; /* (they have one of their own again: PoundPay, the dealer) */VehicleInfo v=LoadedCar(Model);if(v!=null&&Shop.Has(v.name))return v;if(Shop.AllCars||Shop.Free)return null;v=null;int best=-1;foreach(string n in Shop.Owned){VehicleInfo o=LoadedCar(n);if(o==null)continue;CarFacts f=CarBook.Of(o);int p=f!=null?f.Price:0;if(p>best){best=p;v=o;}}return v??(Shop.Owned.Count==0&&(Shop.Taken.Count>0||Career.Num("law.lost")>0||Shop.Loan.Length>0)?LoanCar(""):null)??FirstCar();}
  // v25: the police have every car they had. A friend lends them the plainest one there is (not one like those in the pound), until they buy one.
  static VehicleInfo LoanCar(string but){VehicleInfo[] all=Cars();for(int go=0;go<2;go++){List<CarFacts> facts=new List<CarFacts>();foreach(VehicleInfo q in all)facts.Add(q==null||go==0&&(q.name==but||Career.Get(Pound+q.name).Length>0)?null:CarBook.Of(q));int k=RmGarage.First(facts);if(k<0)continue;Shop.Loan=all[k].name;SaveShop();CrashRecorder.Step("a lent car: "+Shop.Loan);return all[k];}return null;}
  static VehicleInfo FirstCar(){VehicleInfo[] all=Cars();List<CarFacts> facts=new List<CarFacts>();foreach(VehicleInfo q in all)facts.Add(q!=null?CarBook.Of(q):null);int k=RmGarage.First(facts);if(k<0)return null;VehicleInfo v=all[k];Shop.Owned.Add(v.name);Model=v.name;dealGift=v.name;SaveShop();Save();CrashRecorder.Step("a first car: "+v.name);return v;}
  internal static string dealGift=""; // the car just given, until the player has been told
  static VehicleInfo[] myCars=new VehicleInfo[0],myFrom;static int myTurn=-1,myCount=-1;
  // (the same array until something changed: the page's list is made from it)
  static VehicleInfo[] MyCars(){VehicleInfo[] all=Cars();if(Shop.AllCars||Shop.Free)return all;if(all==myFrom&&myTurn==ShopTurn&&myCount==Shop.Owned.Count)return myCars;myFrom=all;myTurn=ShopTurn;myCount=Shop.Owned.Count;List<VehicleInfo> l=new List<VehicleInfo>();foreach(VehicleInfo v in all)if(v!=null&&Shop.Owned.Contains(v.name))l.Add(v);return myCars=l.ToArray();}
  // The car being driven: on the road, or the one the next drive starts with.
  internal static VehicleInfo Driven(){return On&&Me!=null&&Me.me!=null?Me.me.Info:Chosen();}

  internal static bool BuyCar(VehicleInfo v,int price,int building){if(v==null||!Shop.Buy(v.name,price))return false;SaveShop();if(building>0)Career.Set("deal.last",building);Career.Add("deal.bought",1);Done_(RmDeed.CarBought,price,v.name);SaveCareer();return true;}
  // What it would bring now. (0: it isn't theirs to sell)
  internal static int WorthOf(VehicleInfo v){if(v==null||!Shop.Owned.Contains(v.name))return 0;CarFacts f=CarBook.Of(v);return Shop.Worth(v.name,f!=null?f.Price:0,Career.Real(CarNoteKey("m",v.name)));}
  internal static bool SellCar(VehicleInfo v,int price){if(v==null||v==Driven()||!Shop.Sell(v.name,price))return false;foreach(string n in CarNotes)Career.Set(CarNoteKey(n,v.name),null);SaveShop();Career.Add("deal.sold",1);Done_(RmDeed.CarSold,price,v.name);SaveCareer();return true;}

  // ---- what a car has done ---- (Career.Notes: car.races / car.wins / car.m (metres) / car.top (km/h) . <model>)
  static readonly string[] CarNotes={"races","wins","m","top"};
  internal static string CarNoteKey(string what,string model){return "car."+what+"."+(model??"").Replace('=','~');}
  internal static string CarRecord(string model){int races=Career.Num(CarNoteKey("races",model)),wins=Career.Num(CarNoteKey("wins",model)),top=Career.Num(CarNoteKey("top",model));float m=Career.Real(CarNoteKey("m",model)),b=Shop.Wanted(model);string s="";
   if(races>0)s=wins+" of "+races+(races==1?" race won":" races won");if(m>=1f)s+=(s.Length>0?",  ":"")+GarageBench.Way(m)+" driven";if(top>0)s+=(s.Length>0?",  ":"")+"best "+(Mph?Mathf.RoundToInt(top*.62137f)+" mph":top+" km/h");if(b>=1f)s+=(s.Length>0?",  ":"")+"wanted for "+GarageBench.Money(Mathf.RoundToInt(b));return s;}
  // A line about it: "Import tuners, class C,  3 of 5 races won".
  internal static string CarLine(VehicleInfo v){CarFacts f=CarBook.Of(v);string r=CarRecord(v.name);return (f!=null?CarBook.Kinds[(int)f.Kind]+", class "+CarBook.Classes[Mathf.Clamp(f.Class,0,3)]:CarTypes.Name(TypeFor(v)))+(r.Length>0?",  "+r:"");}
  VehicleInfo logOf;float logM,logTop,logT;
  void DealLog(float dt){if(Testing)return;if(me.Info!=logOf){DealLogged();logOf=me.Info;}float v=me.C.Speed;if(!me.C.Grounded||!(v>.5f)||v>250f)return;logM+=v*dt;if(v>logTop)logTop=v;if((logT+=dt)>45f)DealLogged();}
  // Into the career (now and then: it makes a few words).
  void DealLogged(){logT=0f;if(logOf!=null&&logM>=1f){string n=logOf.name;Career.Add(CarNoteKey("m",n),Mathf.RoundToInt(logM));int top=Mathf.RoundToInt(logTop*3.6f);if(top>Career.Num(CarNoteKey("top",n)))Career.Set(CarNoteKey("top",n),top);CareerDirty=true;}logM=logTop=0f;}
  partial void OnDid_Deal(RmDid d){if(me==null||me.Info==null)return;if(d.What==RmDeed.RaceDone)Career.Add(CarNoteKey("races",me.Info.name),1);else if(d.What==RmDeed.RaceWon)Career.Add(CarNoteKey("wins",me.Info.name),1);else return;CareerDirty=true;}
  partial void OnOver_Deal(RmWhy why,int place){DealLogged();ShopOver(why,place);}

  // ================================================================== the lights before the dealers
  static readonly Color DealerTeal=new Color(.16f,.9f,.74f,1f);const float LotReach=9f;
  sealed class Lot {internal DealerSpot At;internal Vector3 Mark;internal bool Ok,Tried,Lit;internal float D;internal CarShopDays.Day Day;}
  readonly List<Lot> lots=new List<Lot>();DealerSpot[] lotsFrom;float lotsAt=-9f;Lot atLot,nearLot;string lotTitle="",lotLine="",lotKey="";bool lotPad;static int lotErrors;
  // The city's dealers, and for each a place on the street before it - one a second, all of them (`all`) when the races are laid out, which keep off them.
  void LookForDealers(bool all){DealerSpot[] now=DealerCity.Spots;if(now!=lotsFrom){lotsFrom=now;for(int k=lots.Count-1;k>=0;k--)if(Array.IndexOf(now,lots[k].At)<0){LotDark(lots[k]);if(atLot==lots[k])atLot=null;if(nearLot==lots[k])nearLot=null;lots.RemoveAt(k);}
     foreach(DealerSpot s in now){if(s.Kind==DealerKind.Garage)continue; /* (its own gold light: the garage's window leads on to the dealer's) */bool known=false;foreach(Lot l in lots)if(l.At==s)known=true;if(!known)lots.Add(new Lot{At=s});}}
   foreach(Lot l in lots){if(l.Tried)continue;l.Tried=true;Vector3 p;float y;if(city.Snap(l.At.Door,45f,Vector3.forward,out p,out y)&&RmMath.Ok(p)&&Math.Abs(p.y-l.At.Door.y)<5f){Vector3 d=p-l.At.Door;bool close=d.x*d.x+d.z*d.z>45f*45f;foreach(Lot o in lots)if(o!=l&&o.Ok&&(o.Mark-p).sqrMagnitude<15f*15f)close=true;if(!close){l.Mark=p;l.Ok=true;}}if(!all)break;}}
  bool NearDealer(Vector3 at,float r){try{if(city==null)return false;LookForDealers(true);foreach(Lot l in lots){if(!l.Ok)continue;Vector3 d=l.Mark-at;if(d.x*d.x+d.z*d.z<r*r)return true;}}catch(Exception ex){if(lotErrors++<5)Debug.LogWarning("[RaceLab] Dealers: "+ex.Message);}return false;}
  void LotDark(Lot l){l.Lit=false;}
  // v23 (user: "don't give the auto shops flares, give them a glowing beacon above their building, but it only shows up in the racer mode"):
  // a light over the roof that breathes, two beams that go round in it, a soft shaft above it to be seen over other roofs; on the street only a faint lit spot, where to stop.
  partial void OnDraw_Deal(RenderManager.CameraInfo info){if(phase!=Phase.Roam||garage||lotErrors>=5)return;try{float t=RaceFx.Clock,day=FxShaders.Day,glow=GateGlow*1.25f;for(int k=0;k<lots.Count;k++){Lot l=lots[k];if(!l.Lit)continue;Vector3 at=l.At.Top+Vector3.up*3f;float far=(at-info.m_position).magnitude,big=LotLight.Size(far),beat=LotLight.Beat(t,l.At.Id);Quaternion view=info.m_rotation;if(!RmMath.Ok(at))continue;
     FxDraw.Shaft(at+Vector3.up*(LotLight.Tall*.5f),info.m_position,big*.5f,LotLight.Tall,DealerTeal,glow,.3f+.12f*beat);FxDraw.Halo(at,view,big*(1.9f+.5f*beat),DealerTeal,glow,.34f+.16f*beat);FxDraw.Halo(at,view,big*.62f,Color.Lerp(DealerTeal,Color.white,.7f),glow*1.3f,.95f);
     for(int s=0;s<2;s++)FxDraw.Put(FxDraw.Beamlet,FxDraw.Shine,at,RmMath.Axis(Vector3.up,LotLight.Turn(t,l.At.Id)+s*Mathf.PI),new Vector3(big*.55f,big*.55f,big*2.6f+9f),DealerTeal,glow,.42f);
     if(l.D<130f*130f)FxDraw.Put(FxDraw.Spot,FxDraw.Shine,l.Mark+Vector3.up*.14f,new Quaternion(.70711f,0f,0f,.70711f),Vector3.one*(LotReach*.8f),DealerTeal,glow*.6f,.3f*Mathf.Clamp01(2f-Mathf.Sqrt(l.D)/65f));
     if(far<260f)RmLights.Point(at,DealerTeal,(1.2f+.5f*beat)*(1.15f-day),26f);if(l.D<90f*90f)RmLights.Point(l.Mark+Vector3.up*2f,DealerTeal,.8f*(1.1f-day),12f);}}
   catch(Exception ex){if(lotErrors++<5)Debug.LogWarning("[RaceLab] Car shop beacons: "+ex.Message);}}
  static readonly Comparison<Lot> ByWay=(a,b)=>a.D.CompareTo(b.D);
  partial void OnEnter_Deal(){Discount();logOf=null;logM=logTop=logT=0f;lotsAt=-9f;if(dealGift.Length>0){Popup("YOUR FIRST CAR IS A PRESENT - CAR SHOPS IN THE CITY SELL MORE",5f,DealerTeal);dealGift="";}}
  partial void OnFrame_Deal(float dt){try{ShopFrame(dt);DealLog(dt);Vector3 me_=me.C.P;bool roam=phase==Phase.Roam;
    if(Time.unscaledTime-lotsAt>1f){lotsAt=Time.unscaledTime;LookForDealers(false);foreach(Lot l in lots){Vector3 d=l.Mark-me_;l.D=l.Ok?d.x*d.x+d.z*d.z:1e18f;}lots.Sort(ByWay);nearLot=lots.Count>0&&lots[0].Ok?lots[0]:null;
     for(int k=0;k<lots.Count;k++){Lot l=lots[k];l.Lit=roam&&l.Ok&&k<12&&l.D<1500f*1500f;}}
    if(!roam){for(int k=0;k<lots.Count;k++)LotDark(lots[k]);atLot=null;return;}
    Lot here=null;for(int k=0;k<lots.Count&&k<8;k++){Lot l=lots[k];if(!l.Ok)continue;Vector3 d=l.Mark-me_;float q=d.x*d.x+d.z*d.z;if(q<LotReach*LotReach&&Math.Abs(d.y)<4f)here=l;}
    if(here!=null&&(me.C.Speed>4f||AtGarage||AtHome||At()!=null))here=null;
    if(here!=atLot||here!=null&&(lotPad!=byPad||lotMend!=CanMend(here))){atLot=here;lotPad=byPad;lotMend=CanMend(here);if(here!=null){lotTitle=here.At.Name.ToUpperInvariant();lotLine="Car shop.  "+DealerBook.TradeName(here.At.Mask)+DayLine(ShopDay(here.At));lotKey=(byPad?"Enter or A: look at the cars":"Enter: look at the cars")+(lotMend?"     "+MendKey():"");}}}
   catch(Exception ex){if(lotErrors++<5)Debug.LogWarning("[RaceLab] Dealers: "+ex);}}
  partial void OnKeys_Deal(ushort press,ref RmInput i){if(atLot==null||garage||phase!=Phase.Roam||me.C.Speed>4f)return;bool a=(press&XPad.A)!=0;if(a)i.Nitro=false;if(a||Input.GetKeyDown(KeyCode.Return)||Input.GetKeyDown(KeyCode.KeypadEnter))OpenDealerAt(atLot.At);else if((press&XPad.RB)!=0||Input.GetKeyDown(KeyCode.G))MendStart();}
  // (as the instruments ask at a race's start: RacerModeDash.cs)
  partial void OnGui_Deal(){if(atLot==null||menu||garage||phase!=Phase.Roam||lotTitle.Length==0)return;float S=RmDraw.K,w=Mathf.Max(470f*S,Mathf.Max(Mathf.Max(RmDraw.Wide(lotTitle,31f),RmDraw.Wide(lotLine,18f)),RmDraw.Wide(lotKey,20f))+130f*S);Rect r=new Rect((RmDraw.W-w)*.5f,RmDraw.H*.6f,w,122f*S);RmDraw.Plate(r,DealerTeal);RmDraw.Icon(new Rect(r.x+24f*S,r.y+20f*S,46f*S,46f*S),Ic.Car,DealerTeal);
   RmDraw.Plain(new Rect(r.x+90f*S,r.y+10f*S,w,42f*S),lotTitle,31f,Color.white);RmDraw.Plain(new Rect(r.x+90f*S,r.y+51f*S,w,26f*S),lotLine,18f,HudFade);RmDraw.Plain(new Rect(r.x+90f*S,r.y+82f*S,w,28f*S),lotKey,20f,DealerTeal);}
  partial void OnMap_Deal(){if(phase!=Phase.Roam)return;ShopMap();foreach(Lot l in lots)if(l.Ok){map.Named=l.At.Name;map.Kind="Car shop";map.Dot(l.Mark,4.6f,DealerTeal,l==nearLot,2);}}
  partial void OnMenu_Deal(){if(menuUi.Pages.Count==0)return;RmItem d=RmItem.Do(Ic.Cash,"Way to a car shop",()=>guiTodo=()=>{ShutMenu();FindShop();},"Lights up the way to the nearest car shop. Cars and new parts are sold there. A beacon of light turns over its roof: stop on the lit spot in front of it.",()=>phase==Phase.Roam);d.Tint=DealerTeal;menuUi.Pages[0].Items.Add(d);}
  partial void OnLeave_Deal(){DealLogged();ShopLeave();foreach(Lot l in lots)LotDark(l);lots.Clear();lotsFrom=null;atLot=nearLot=null;}

  // ================================================================== their window, over the stopped game
  DealerDesk dealer;DealerSpot dealerAt;bool dealing; // (dealing: `garage` is on too - the game stands still and the keys are the window's)
  partial void OpenDealer(){FindShop();}
  // The way to the nearest car shop, or what there is to know when the city has none.
  void FindShop(){if(me==null)return;DealerSpot s=DealerCity.Near(me.C.P);if(s==null){CarShopCity.Ask();Popup(CarShopCity.Why,6f,DealerTeal);return;}if(phase!=Phase.Roam){Popup("FINISH OR LEAVE THE RACE FIRST",2f,new Color(1f,.75f,.3f));return;}if(!AwayFrom(s)){OpenDealerAt(s);return;}WayToDealer(s);Popup("THE WAY TO "+s.Name.ToUpperInvariant()+" IS LIT",3f,DealerTeal);}
  internal void ShopOpened(DealerSpot s){if(phase==Phase.Roam)Popup("A CAR SHOP HAS OPENED: "+s.Name.ToUpperInvariant(),4f,DealerTeal);}
  void OpenDealerAt(DealerSpot at){if(!On||me==null||city==null||garage)return;if(phase!=Phase.Roam){Popup("FINISH OR LEAVE THE RACE FIRST",2f,new Color(1f,.75f,.3f));return;}if(me.Law.Chased){Popup("LOSE THE POLICE FIRST",2f,new Color(.6f,.72f,1f));return;}
   TestDone(false);DealLogged();menu=false;me.Law.Clear(0f);me.In=new RmInput();Rest();if(dealer==null)dealer=new DealerDesk{Drive=v=>{Swap(v);Save();Rest();Shine(v);},Test=TestDrive};dealer.Open(at);dealer.Start(testLast);testLast=null;dealer.Look=at==null||AwayFrom(at);dealerAt=at;garage=dealing=true;}
  // The way to a dealer, lit up as to a race.
  void WayToDealer(DealerSpot s){if(s==null||phase!=Phase.Roam)return;Vector3 to=s.Door;foreach(Lot l in lots)if(l.At==s&&l.Ok)to=l.Mark;aim=pin=new RmEvent{Name=s.Name,Start=to,Kind=RmKind.Dash};}
  bool AwayFrom(DealerSpot s){if(s==null)return false;Vector3 d=s.Door-me.C.P;return d.x*d.x+d.z*d.z>60f*60f;}
  // The nearest ones, on the menu's page of cars.
  void DealerRows(RmPage p){DealerSpot[] all=DealerCity.Spots;p.Items.Add(RmItem.Heading("Car shops near you"));if(all.Length==0){CarShopCity.Ask();p.Items.Add(RmItem.Text(CarShopCity.Why));}Vector3 here=me.C.P;List<DealerSpot> l=new List<DealerSpot>(all);l.Sort((a,b)=>RmMath.Flat(a.Door-here).sqrMagnitude.CompareTo(RmMath.Flat(b.Door-here).sqrMagnitude));
   for(int k=0;k<l.Count&&k<4;k++){DealerSpot s=l[k];RmItem i=RmItem.Do(Ic.Car,s.Name,()=>guiTodo=()=>{ShutMenu();WayToDealer(s);},"Lights up the way there. Cars and new parts are bought at the shop.");i.Tint=DealerTeal;i.Sub=DealerBook.TradeName(s.Mask)+DayLine(ShopDay(s));i.Side=RmHudMath.Far(RmMath.Flat(s.Door-here).magnitude)+" away";p.Items.Add(i);}
   p.Items.Add(RmItem.Heading("Your cars"));}
  internal void DealerAsked(DealerSpot at){guiTodo=()=>OpenDealerAt(at);}
  void DealerTick(){if(dealer==null){garage=dealing=false;return;}if(!ColossalFramework.UI.UIView.HasModalInput())dealer.Tick();else dealer.Hush();Camera_(0f);if(!dealer.Done)return;garage=dealing=false;dealer.Free();GUIUtility.keyboardControl=0;SaveShop();if(dealer.Bolted)Bolted();if(dealer.ToWay)WayToDealer(dealerAt);if(dealer.ToGarage){shopAsk=dealer.AtShop;try{OpenGarage();}finally{shopAsk=false;}}}
  void LeaveDealer(){if(dealing){garage=dealing=false;GUIUtility.keyboardControl=0;SaveShop();}if(dealer!=null)dealer.Free();}
 }
}
