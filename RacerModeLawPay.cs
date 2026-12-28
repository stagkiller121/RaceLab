using System;
using System.Collections.Generic;
using UnityEngine;
namespace CitiesStreetRacing {
 // v21: what the police mean for the player's money and cars: fines, what an escape pays, how much each car is wanted (it grows with
 // what is done in it and cools while another one is driven), the pound, new plates, and the menu's page about it all. The numbers
 // are in RacerModeLawRules.cs; the bounties are kept in the garage's file (RmGarage.Bounty), the rest in the career's notes: "law.day" the
 // last day played, "law.rest.<model>" how long a car has stood (s), "law.imp.<model>" what a car in the pound costs.
 public sealed partial class RacerMode {
  static int lawErrors;static void LawBad(string what,Exception ex){if(lawErrors++<5)Debug.LogWarning("[RaceLab] Racer mode, police, "+what+": "+ex);}
  const string Rest_="law.rest.",Pound="law.imp.";
  float bustFor,coolLeft=1f,wantedAt,quiet;int tagLevel; /* tagLevel: what the screen says of the car (RmWantedTag); quiet: how long the player has stood still */string fineNote,wantedOf;int wantedWas;VehicleInfo poundSwap;string poundFrom; // bustFor: seconds they still have hold of the player
  readonly Dictionary<string,float> rested=new Dictionary<string,float>();readonly List<string> coolKeys=new List<string>();

  partial void OnEnter_Law(){try{bustFor=0f;coolLeft=1f;wantedAt=2.8f;wantedOf=null;tagLevel=0;quiet=0f;fineNote=null;poundSwap=null;poundFrom=null;copterAsked=false;depotAt=-99f;plainAt=75f;suspect=null;offer=0;rested.Clear();DaysGone();PoundCheck();}catch(Exception ex){LawBad("coming in",ex);}}
  partial void OnLeave_Law(){try{HighOff();VoiceOff();if(stripDark!=null){Destroy(stripDark);Destroy(stripSteel);Destroy(stripTab);}stripDark=stripSteel=stripTab=null;offer=0;suspect=null;poundSwap=null; /* (Model says which car is the player's: never the police's, never one in the pound) */RestNotes();SaveShop();cashDirty=false;CareerDirty=true;}catch(Exception ex){LawBad("going out",ex);}}
  partial void OnFrame_Law(float dt){try{if(bustFor>0f)bustFor-=dt;AirTick(dt);LawStrips(dt);Cooling(dt);LawVoices();}catch(Exception ex){LawBad("a frame",ex);}}
  partial void OnRules_Law(float dt){try{for(int i=0;i<strips.Count;i++)blocks.Add(strips[i].Block);if(!Police){if(me.Duty)DutyEnd(null);HighOff();return;}PoundTake();LawHiding(dt);LawUnmarked(dt);CityChase(dt);}catch(Exception ex){LawBad("the rules",ex);if(me!=null&&me.Duty)Try(()=>DutyEnd(null));}}
  partial void OnDraw_Law(RenderManager.CameraInfo info){if(highErrors>8)return;try{AirDraw(info);StripDraw(info);PlainDraw(info);}catch(Exception ex){highErrors++;HighBad("drawing",ex);}}
  partial void OnRace_Law(){try{if(me.Duty)DutyEnd(null);PoundSwap();}catch(Exception ex){LawBad("a race",ex);}}
  partial void OnKeys_Law(ushort press,ref RmInput i){if(bustFor>0f&&phase!=Phase.Count){i=new RmInput{Brake=me.C.Speed>1.5f&&!me.C.Reverse?1f:0f,Hand=me.C.Speed<=1.5f||me.C.Reverse};return;}if((press&8)!=0||Input.GetKeyDown(KeyCode.J))joinAsked=true;}
  partial void OnMap_Law(){for(int i=0;i<strips.Count;i++){map.Named="Spike strip";map.Dot(strips[i].P,4.2f,new Color32(255,120,40,255),false);}Vector3 p;if(suspect!=null){map.Named="The suspect";map.Dot(suspect.C.P,6.5f,new Color32(255,60,50,255),true);}else if(offer!=0&&CarAt(offer,out p)){map.Named="A police chase";map.Dot(p,6f,new Color32(255,60,50,255),true);}}

  // ================================================================== caught, and away
  partial void OnBusted_Law(int level){try{bustFor=3.2f;bool own=!Theirs;string n=me.Info.name;float b=Worth;int want=RmStakes.Fine(level,b),took=Shop.Fine(want);
    fineNote=Shop.Free?null:took>=want?"Fine: "+GarageBench.Money(took):took>0?"Fine: "+GarageBench.Money(took)+", all you had":"Fine: nothing, you had no money left";if(fineNote!=null)Popup(HudUpper(fineNote),3.4f,PoliceBlue);
    if(b>0f)Shop.Bounty[n]=b*RmBounty.BustLeaves;wantedOf=null;wantedAt=5f; /* (paid for: they want it less) */
    // wanted by everybody: the car goes to the pound as well - unless it is the only one there is, or raced for: then whoever they raced gets it (SlipOver, a moment later)
    if(RmStakes.Pound(Shop,n,b,own,race!=null&&rules.Slip,RmMore.On(Mo.Impound))){int price;VehicleInfo next;int t=Seized(me.Info,out price,out next);
     if(t>0&&next!=null){poundSwap=next;poundFrom=n;fineNote+=t>=RmGarage.MostTaken?"; the police keep your car for good":"; your car is in the pound ("+t+" of "+RmGarage.MostTaken+")";Popup(t>=RmGarage.MostTaken?"THE THIRD TIME: THEY KEEP YOUR CAR FOR GOOD":t==2?"IMPOUNDED AGAIN: ONE MORE TIME AND IT IS GONE":"YOUR CAR IS IMPOUNDED: 1 OF 3",4.5f,new Color(1f,.6f,.35f));
      if(Shop.Loan.Length>0){Popup("A FRIEND LENDS YOU A CAR. BUY ONE AT A CAR SHOP",5f,Color.white);notes.Add("You have no car of your own left. A friend lends you one until you buy a car or pay the pound");}}}
    RestNotes();SaveShop();SaveCareer();Save();}catch(Exception ex){LawBad("the fine",ex);}}
  partial void OnOver_Law(RmWhy why,int place){if(why!=RmWhy.Forfeit)Want(RmBounty.Race);if(why==RmWhy.Busted&&fineNote!=null)notes.Add(fineNote);fineNote=null;}
  partial void OnEscaped_Law(int level,float time,bool met){try{if(!met)return;int pay=RmStakes.Escape(level,time,true,Worth);if(lawHid)pay=pay*6/100*10;if(pay>0){Shop.Pay(pay);Popup("+"+GarageBench.Money(pay)+" FOR GETTING AWAY",2.6f,new Color(1f,.85f,.35f));}Want(RmBounty.Escape(level)*(lawHid?.5f:1f));cashDirty=true; /* (at full speed: written when they stand still, KeepQuiet) */}catch(Exception ex){LawBad("an escape",ex);}}
  // They want the player's car this much more. (Also from inside the cars' steps: it only counts.)
  void Want(float by){if(!Police||!(by>0f)||Theirs)return;string n=OwnName;Shop.Bounty[n]=RmBounty.Add(Shop.Wanted(n),by);}

  // ================================================================== cooling down
  // Once a second of driving: every car but the one that is driven.
  void Cooling(float dt){if((wantedAt-=dt)<=0f){wantedAt=.5f;WantedSay();tagLevel=!Police||Theirs?0:RmBounty.Level(Worth);}KeepQuiet(dt);if((coolLeft-=dt)>0f)return;coolLeft+=1f;if(coolLeft<0f)coolLeft=1f;string mine=OwnName;coolKeys.Clear();foreach(KeyValuePair<string,float> p in Shop.Bounty)coolKeys.Add(p.Key);
   for(int i=0;i<coolKeys.Count;i++){string k=coolKeys[i];if(k==mine){rested[k]=0f;continue;}float r=Rested(k)+1f,had=Shop.Bounty[k],b=Math.Max(RmBounty.Cool(had,r,1f),Math.Min(had,KnownStays(k)));if(b<1f)Shop.Bounty.Remove(k);else Shop.Bounty[k]=b;rested[k]=r;}}
  // Files are written when nobody minds: standing still for a moment, nobody after them. (Else at the next race, the menu, the end: KeepCash.)
  void KeepQuiet(float dt){if(!cashDirty||me.C.Speed>1f||me.Law.Chased||bustFor>0f||phase==Phase.Count){quiet=0f;return;}if((quiet+=dt)<2f)return;quiet=0f;KeepCash();}
  float Rested(string n){float r;if(!rested.TryGetValue(n,out r))rested[n]=r=Mathf.Clamp(Career.Real(Rest_+n),0f,1e6f);return r;}
  void RestNotes(){foreach(KeyValuePair<string,float> p in rested)Career.Set(Rest_+p.Key,Shop.Bounty.ContainsKey(p.Key)&&p.Value>=1f?((int)p.Value).ToString(System.Globalization.CultureInfo.InvariantCulture):null);CareerDirty=true;}
  // The days since the last time: a little each.
  void DaysGone(){int today=(int)(DateTime.UtcNow-new DateTime(2000,1,1)).TotalDays,was=Career.Num("law.day",today);if(today>was){coolKeys.Clear();foreach(string k in Shop.Bounty.Keys)coolKeys.Add(k);foreach(string k in coolKeys){float b=RmBounty.Days(Shop.Bounty[k],today-was);if(b<1f)Shop.Bounty.Remove(k);else Shop.Bounty[k]=b;}}if(today!=was||Career.Get("law.day").Length==0){Career.Set("law.day",today);CareerDirty=true;}}
  // Said when it changes, and when the player gets into a car they know.
  static readonly string[] WantedUp={"","THE POLICE KNOW THIS CAR NOW","THIS CAR IS NOW WANTED","THIS CAR IS NOW MOST WANTED"},WantedIn={"","THE POLICE KNOW THIS CAR","THIS CAR IS WANTED BY THE POLICE","THIS CAR IS MOST WANTED"};
  void WantedSay(){if(Theirs||!Police)return;int l=RmBounty.Level(Worth);string n=OwnName;if(!string.Equals(n,wantedOf)){wantedOf=n;wantedWas=l;if(l>0)Popup(WantedIn[l],2.6f,new Color(1f,.6f,.35f));return;}if(l>wantedWas)Popup(WantedUp[l],2.6f,new Color(1f,.6f,.35f));wantedWas=l;}

  // On the driving screen for as long as they know it: a short word under the dial.
  partial void OnGui_Law(){if(tagLevel>0&&HudMode<2&&!boardUp)RmWantedTag.Draw(tagLevel);}

  // ================================================================== the pound
  static VehicleInfo Loaded(string n){VehicleInfo v=string.IsNullOrEmpty(n)?null:PrefabCollection<VehicleInfo>.FindLoaded(n);return v!=null&&v.m_generatedInfo!=null&&(v.m_vehicleType&VehicleInfo.VehicleType.Car)!=0?v:null;}
  // v25: the police take one of the player's cars: into the pound (price: what it costs to have it back) or, the third time, for good.
  // next: what they drive now. The how-manieth time it was; 0: nothing happened. (Also for the citizen on their own: CimAuto.cs)
  internal static int Seized(VehicleInfo v,out int price,out VehicleInfo next){price=0;next=null;ReadShop();ReadCareer();string n=v!=null?v.name:"";int t=Shop.Times(n)+1;if(Shop.Free||Shop.AllCars||!Shop.Owned.Contains(n))return 0;
   if(t<RmGarage.MostTaken){CarFacts f=CarBook.Of(v);price=RmStakes.Impound(f==null?0:f.Price,t);Career.Set(Pound+n,price);if(Career.Get(Pound+n).Length==0)return 0;} /* (a car that can't be written down isn't taken) */
   t=Shop.Seize(n);if(t>=RmGarage.MostTaken){Career.Add("law.lost",1);foreach(string k in CarNotes)Career.Set(CarNoteKey(k,n),null);}next=AnotherCar(n)??LoanCar(n);if(next!=null)Model=next.name;SaveShop();SaveCareer();Save();return t;}
  // The best other car the player has in this city (null: none).
  static VehicleInfo AnotherCar(string but){VehicleInfo b=null;int worth=-1;foreach(string n in Shop.Owned){if(n==but)continue;VehicleInfo v=Loaded(n);if(v==null)continue;CarFacts f=CarBook.Of(v);int p=f==null?0:f.Price;if(p>worth){worth=p;b=v;}}return b;}
  // In free roam, a moment after it was taken: on in another one.
  void PoundTake(){if(Shop.Loan.Length>0&&poundSwap==null&&phase==Phase.Roam&&bustFor<=0f&&!me.Law.Chased&&!me.Duty&&testOf==null&&jobBack==null){if(Shop.Owned.Contains(Shop.Loan)){Shop.Loan="";SaveShop();}else{VehicleInfo mine=AnotherCar("");if(mine!=null){Swap(mine);Shop.Loan="";SaveShop();Popup("YOUR FRIEND TAKES THE OLD CAR BACK",3f,Color.white);}}}
   if(poundSwap!=null&&phase==Phase.Roam&&bustFor<=0f&&!me.Duty)PoundSwap();}
  void PoundSwap(){VehicleInfo v=poundSwap;poundSwap=null;if(v==null)return;if(me.Info.name==poundFrom){Swap(v);if(Career.Get(Pound+poundFrom).Length>0)Popup("YOUR CAR IS IN THE POUND: MENU, POLICE",4f,new Color(1f,.6f,.35f));}poundFrom=null;Save();}
  // Whatever happened to the files or the list of cars: the player always has one to drive.
  void PoundCheck(){List<string> held=null;foreach(string k in Career.Notes.Keys)if(k.StartsWith(Pound,StringComparison.Ordinal)){if(held==null)held=new List<string>();held.Add(k.Substring(Pound.Length));}if(held==null)return;
   for(int i=held.Count-1;i>=0;i--)if(Shop.Owned.Contains(held[i])){Career.Set(Pound+held[i],null);held.RemoveAt(i);CareerDirty=true;} /* (bought again meanwhile) */if(Shop.AllCars||Shop.Free)return;
   if(AnotherCar("")==null&&LoanCar("")==null)foreach(string n in held)if(Loaded(n)!=null){Shop.Fine(Career.Num(Pound+n));Free_(n);Popup("YOUR CAR IS BACK FROM THE POUND",3f,HudGold);break;}
   if(!Shop.Owned.Contains(me.Info.name)&&held.Contains(me.Info.name)){VehicleInfo v=AnotherCar("")??LoanCar("");if(v!=null){poundSwap=v;poundFrom=me.Info.name;}}}
  void Free_(string n){Career.Set(Pound+n,null);Shop.Owned.Add(n);SaveShop();SaveCareer();}
  // Paid for: it is back in the garage. False: not enough money.
  internal bool PoundPay(string n){if(Career.Get(Pound+n).Length==0||!Shop.Spend(Career.Num(Pound+n)))return false;Free_(n);return true;}

  // ================================================================== new plates
  // For a race garage: what it costs to have the police know this car less (0: nothing to do), why it can't be done now (null: it can), and doing it.
  internal int PlatesPrice{get{return Theirs?0:RmStakes.Plates(Worth);}}
  internal string PlatesWhy(){if(me!=null&&Theirs)return "Not while you drive a car that isn't yours.";if(me==null||PlatesPrice<=0)return "Nobody is looking for this car.";if(me.Law.Chased)return "Lose the police first.";if(!garage&&!AtGarage)return "Drive to a race garage in your city for that.";if(!Shop.Free&&Shop.Cash<PlatesPrice)return "You haven't got the money.";return null;}
  internal bool NewPlates(){if(PlatesWhy()!=null||!Shop.Spend(PlatesPrice))return false;string n=OwnName;float b=Shop.Wanted(n)*RmBounty.PlatesLeave;if(b<1f)Shop.Bounty.Remove(n);else Shop.Bounty[n]=b;KnownPlates(n);me.Law.Clear(0f);tagLevel=wantedWas=RmBounty.Level(b);SaveShop();return true;}

  // ================================================================== the menu's page
  partial void OnMenu_Law(){try{RmPage p=new RmPage{Name="Police",Icon=Ic.Siren};menuUi.Pages.Add(p);LawRows(p);}catch(Exception ex){LawBad("the menu",ex);}}
  static string Stars(float b){int l=RmBounty.Level(b);return l==0?"":" ("+l+(l==1?" star)":" stars)");}
  static string CarSays(string n){VehicleInfo v=Loaded(n);return v!=null?GarageWindow.Nice(v):n;}
  // (v25: what RacerModeHunt.cs adds comes last)
  void LawRows(RmPage p){LawRows_(p);HuntRows(p);}
  static readonly string[] WantedHow={"Nobody is looking for it.","A patrol recognises it sooner and from further away.","A patrol that sees it comes after it, whatever you do. The chase starts harder and more units come.","Every patrol is after it at once and with everything they have. Get caught in it and it goes to the pound."};
  void LawRows_(RmPage p){p.Items.Clear();string mine=OwnName;float b=Shop.Wanted(mine);int l=RmBounty.Level(b);p.Items.Add(RmItem.Heading(Theirs?"Your own car":"The car you drive"));p.Items.Add(RmItem.Text(CarSays(mine)+": "+RmBounty.Names[l]+Stars(b)+", "+GarageBench.Money((int)b)+" on its head. "+WantedHow[l]+(Shop.Times(mine)>0?" Impounded "+Shop.Times(mine)+" of "+RmGarage.MostTaken+" times: the third time it is gone for good.":"")));if(Shop.Loan.Length>0)p.Items.Add(RmItem.Text("You have no car of your own: a friend lends you this one. Buy one at a car shop, or pay the pound."));
   RmItem i=RmItem.Do(Ic.Pencil,"New plates",()=>guiTodo=()=>{string why=PlatesWhy();if(why==null&&NewPlates()){menuUi.Cash=GarageBench.Money(Shop.Cash);LawRows(p);}},"At a race garage: other plates, and the police want this car a lot less.",()=>PlatesWhy()==null);int cost=PlatesPrice;i.Side=cost>0?Shop.Free?"free":GarageBench.Money(cost):"not needed";string no=PlatesWhy();i.Sub=no??"Cuts what they want you for to a quarter";p.Items.Add(i);
   bool head=false;foreach(KeyValuePair<string,string> q in Career.Notes){if(!q.Key.StartsWith(Pound,StringComparison.Ordinal))continue;string n=q.Key.Substring(Pound.Length);if(Shop.Owned.Contains(n))continue;if(!head){head=true;p.Items.Add(RmItem.Heading("In the pound"));}int price=Career.Num(q.Key);
    RmItem o=RmItem.Do(Ic.Lock,CarSays(n),()=>guiTodo=()=>{if(PoundPay(n)){menuUi.Cash=GarageBench.Money(Shop.Cash);LawRows(p);}},"Pay, and it is back in your garage.",()=>Shop.Free||Shop.Cash>=price);o.Side=GarageBench.Money(price);o.Sub=(Shop.Free||Shop.Cash>=price?"Pay to get it back":"You haven't got the money yet")+". Impounded "+Shop.Times(n)+" of "+RmGarage.MostTaken+" times";p.Items.Add(o);}
   head=false;foreach(KeyValuePair<string,float> q in Shop.Bounty){if(q.Key==mine||RmBounty.Level(q.Value)==0)continue;if(!head){head=true;p.Items.Add(RmItem.Heading("Your other cars"));}p.Items.Add(RmItem.Text(CarSays(q.Key)+": "+RmBounty.Name(q.Value)+Stars(q.Value)+", cooling down while you drive another car."));}
   p.Items.Add(RmItem.Heading("Good to know"));p.Items.Add(RmItem.Text("What you do in a car sticks to it: chases, crashes, races in the street. Drive another one and the police slowly forget it, the longer it stands the faster."));
   p.Items.Add(RmItem.Text("Getting away pays, more the longer and the hotter the chase was. Getting caught costs a fine, more with more stars and a wanted car, but never more than you have."));if(RmMore.On(Mo.Impound))p.Items.Add(RmItem.Text("They also take the car. The first two times you can pay to have it back. The third time it is gone for good, with everything that is on it."));
   p.Items.Add(RmItem.Text("From four stars on there is a helicopter, if your city has a depot for police helicopters, and there are spike strips. Bridges, tunnels and tall buildings hide you from above. Out of sight, stop on the forecourt of a race garage and they give up."));
   p.Items.Add(RmItem.Text("When the police of your city are after somebody near you, "+(byPad&&Pads.Cross?"right on the pad":"J")+" puts you in a police car to stop him. Your own car waits for you."));p.First();}
 }
}
