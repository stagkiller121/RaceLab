using System;
using System.Collections.Generic;
using UnityEngine;
namespace CitiesStreetRacing {
 // v21: more ways to race. Here: money on a race, pink slips, cups, courier jobs, what comes of a race, the menu's page.
 //  RacerModePlayRules.cs  the rules themselves, plain maths (tested offline)
 //  RacerModePlayRace.cs   time that runs out, cones, tag, knockout, a rolling start
 //  RacerModePlayRoam.cs   racers driving about, flashing the lights at them, ghosts
 // In the career's notes: "play." settings and counters, "cup." the cup that is on, "time." best times.
 public sealed partial class RacerMode {
  static int playErrors;static void PlayBad(string where,Exception ex){if(playErrors++<5)Debug.LogWarning("[RaceLab] Racer mode, "+where+": "+ex);}
  static bool ShowGhost{get{return Career.Num("play.ghost",1)!=0;}}static bool Roaming{get{return Career.Num("play.roam",1)!=0;}}

  partial void OnEnter_Play(){try{PlayClean();cup=RmCup.Read(Career);ReadGhosts();NewCourses();RoamCars();}catch(Exception ex){PlayBad("coming in",ex);}}
  partial void OnLeave_Play(){PlayClean();foreach(Ride r in new List<Ride>(roamers))Gone_(r);roamers.Clear();Gone_(slipCar);slipCar=null;strolls.Clear();}
  partial void OnAway_Play(){Cleared();}
  void PlayClean(){Cleared();roamStep=0;roamNew=null;slipAsked=null;cupJust=false;rollWith=null;rollFor=null;roamAt=3f;flashT=0f;}
  // (the list of races is first made before the ghosts are read)
  void NewCourses(){RmEvent e=Known();if(e==null&&cup==null)return;events.RemoveAll(q=>q.R!=null&&q.R.Tag.StartsWith("cup:",StringComparison.Ordinal));if(e!=null)events.Add(e);if(cup!=null){e=CupEvent();if(e!=null)events.Add(e);}Beams();}
  partial void OnEvents_Play(){try{slipAsked=null;Gone_(slipCar);slipCar=null;RmEvent e=cup!=null?CupEvent():null;if(e!=null)events.Add(e);e=Known();if(e!=null)events.Add(e);if(rnd.Next(3)==0){e=SlipEvent();if(e!=null)events.Add(e);}}catch(Exception ex){PlayBad("the list of races",ex);}}

  // ---- who and what a race is, in a line ----
  // (mate: whoever of the player's crew is one of them)
  int RivalsOf(RmEvent e,out RmMate mate){RmRules q=e.R??RmRules.None;mate=null;return q.Foes!=null?q.Foes.Length:Anybody(q)?CaGrid(e.Kind,q,out mate):RmEvent.Others(e.Kind,q.Rivals>=0?q.Rivals:Rivals);}
  int RivalsOf(RmEvent e){RmMate m;return RivalsOf(e,out m);}
  // An ordinary race: nobody has said who is in it, so the career may.
  static bool Anybody(RmRules q){return q.Tag.Length==0&&q.Foes==null&&!q.Slip&&!q.Rolling;}
  // The player's own car, also while they sit in the police's or a customer's.
  VehicleInfo MyOwn{get{return jobBack!=null?jobBack:me==null?null:me.Duty&&dutyInfo!=null?dutyInfo:slipLost!=null&&slipSpare!=null?slipSpare:testMine!=null?testMine:me.Info;}} // (their next one already, once theirs was lost)
  string PlayLine(RmEvent e){RmRules q=e.R??RmRules.None;RmMate mate;int n=RivalsOf(e,out mate),o=mate!=null?n-1:n;string s=RmEvent.KindNames[(int)e.Kind]+"  -  "+(e.Arena?GameLine(e,n)+(mate!=null?", "+mate.Name+" one of them":""):"");if(e.Arena)return s;s+=(e.Kind==RmKind.Circuit||e.Kind==RmKind.Knock||e.Kind==RmKind.Cross?e.Laps+" laps, ":e.Kind==RmKind.Dash||e.Kind==RmKind.Job||e.Kind==RmKind.Tag?"":e.Cp.Length+" checkpoints, ");
   if(e.Kind!=RmKind.Tag)s+=(e.Length/1000f).ToString("0.0",System.Globalization.CultureInfo.InvariantCulture)+" km";
   if(e.Kind==RmKind.Tag)s+="first to carry the flag for "+RmTag.ToWin(n+1)+" s, "+n+" others";else if(e.Kind==RmKind.Cones)s+="  -  gold, silver, bronze";else if(e.Kind==RmKind.Extend)s+="  -  alone, the time runs out";else if(e.Kind==RmKind.Job)s+="  -  "+Mathf.RoundToInt(q.Limit)+" s, pays up to "+GarageBench.Money(RmJob.Pay(e.Length,0f,q.Limit*.35f,q.Limit,q.Tag.StartsWith("job:car:",StringComparison.Ordinal)));
   else s+=q.Slip&&q.Foes!=null&&q.Foes.Length>0?"  -  "+q.Foes[0].Name+"'s "+CarPicker.Nice(q.Foes[0].Model)+" against your car":o>1?"  -  "+o+" rivals":o==1?"  -  1 rival":"  -  against the clock";if(mate!=null&&e.Kind!=RmKind.Tag)s+=" and "+mate.Name;
   if(IsLeg(e))s+="  -  race "+(cup.Leg+1)+" of "+cup.Legs;float best=Timed(e)?RmCourse.Best(Career,RmCourse.Key(e)):-1f;return best>0f?s+"  -  best "+RmDraw.Clock(best):s;}

  // ---- a stake on yourself ---- (chosen in a race's beam with L, or on the menu's page; gone at once, paid back with the winnings)
  static int StakeLevel{get{return Mathf.Clamp(Career.Num("play.stake"),0,RmOdds.Share.Length-1);}set{Career.Set("play.stake",value);CareerDirty=true;}}
  static readonly string[] StakeNames={"nothing","10% of your cash","25% of your cash","half of your cash"};int betPays;
  static bool CanBet(RmEvent e,RmRules q,int rivals){return !Shop.Free&&rivals>0&&!q.Slip&&!q.Rolling&&q.Tag.Length==0;}
  string AskMore(RmEvent e){RmRules q=e.R??RmRules.None;RmMate mate;int n=RivalsOf(e,out mate);if(q.Slip)return "     Win their car or lose yours";if(q.Tag.StartsWith("shop:",StringComparison.Ordinal))return "     "+CarShopDays.Stake(q.Tag);if(!CanBet(e,q,n))return "";int bet=RmOdds.Stake(Shop.Cash,StakeLevel,mate!=null?mate.Wage:0);return (byPad&&Pads.Cross?"     D-pad up: ":"     L: ")+(bet<=0?"no stake":"stake "+GarageBench.Money(bet)+" to win "+GarageBench.Money(RmOdds.Paid(bet,n,q.Skill>=0f?q.Skill:Skill)));}
  // The rules this race is really run under (never the event's own, which "Race again" starts from), the stake taken. A copy, but with the same Foes: by them the career knows it again (OnRace_Career).
  RmRules Staked(RmEvent e,RmRules q,int rivals,float skill){int want=q.Bet;q=q.Copy();q.Bet=0;betPays=0;if(!CanBet(e,q,rivals))return q;int owed=0;if(q.Foes!=null)foreach(RmFoe f in q.Foes)if(f.Mate){RmMate m=RmCrew.On(Career);owed=m!=null?m.Wage:0;}int n=want>0?Math.Min(want,Math.Max(0,Shop.Cash-owed)):RmOdds.Stake(Shop.Cash,StakeLevel,owed);if(n<=0||!Shop.Spend(n))return q;q.Bet=n;betPays=RmOdds.Paid(n,rivals,skill);SaveShop();return q;}

  // ---- may this race start? ----
  RmEvent slipAsked;float slipAskedAt;int slipFrame;
  bool No(string why,Color c){if(phase==Phase.Done)ToRoam();Popup(why,3.5f,c);return false;} /* (asked for from the results: not back to them) */
  // In the middle of a race for the player's car no other one begins, nor the same one from the grid: that would be to leave it, and the car would be gone.
  bool SlipOn(){if(phase!=Phase.Race&&phase!=Phase.Count||!rules.Slip)return false;Popup("THIS RACE IS FOR YOUR CAR: DRIVE IT TO THE END",3f,new Color(1f,.5f,.3f));return true;}
  bool Allowed(RmEvent e,RmRules q){{string no;if(!PlayerLife.CanRace(out no))return No(no,HudGold);} /* (v22: a citizen with a home comes first) */
if(!Limited(q))return false; /* (RacerModeCustom.cs) */
   if(IsLeg(e)){CarFacts f=CarBook.Of(MyOwn);if(f!=null&&(f.Class!=cup.Class||cup.Kind>=0&&(int)f.Kind!=cup.Kind))return No("THIS CUP IS FOR "+CupCars(cup).ToUpperInvariant(),HudGold);}
   if(!q.Slip)return true;string own=MyOwn.name;Color warn=new Color(1f,.5f,.3f);
   if(q.Foes==null||q.Foes.Length!=1||Shop.AllCars||Shop.Free||!Shop.Owned.Contains(own))return No("ONLY A CAR YOU OWN CAN BE STAKED",warn);if(Spare(own)==null)return No("THIS IS YOUR LAST CAR: YOU KEEP IT",warn);
   float t=Time.realtimeSinceStartup;if(slipAsked==e&&t-slipAskedAt<10f){if(Time.frameCount<slipFrame+8)return false;slipAsked=null;return true;}
   if(phase!=Phase.Roam){EndRace(false);Beams();}slipAsked=e;slipAskedAt=t;slipFrame=Time.frameCount;Popup("LOSE AND YOUR "+GarageWindow.Nice(MyOwn).ToUpperInvariant()+" IS GONE",9f,warn);Popup(byPad?"PRESS A AGAIN TO RACE FOR IT":"PRESS ENTER AGAIN TO RACE FOR IT",9f,Color.white);return false;}

  // ---- pink slips: the winner takes the other's car ----
  Ride slipCar;string slipLost;VehicleInfo slipSpare;float slipLook;
  // The best other car the player owns (null: there is none in this city).
  VehicleInfo Spare(string but){VehicleInfo best=null;int bc=-1;foreach(string n in Shop.Owned){if(n==but)continue;VehicleInfo v=PrefabCollection<VehicleInfo>.FindLoaded(n);if(v==null||v.m_generatedInfo==null)continue;int c=RmTune.Rating(SpecOf(v,false,Shop.For(n)));if(c>bc){bc=c;best=v;}}return best;}
  RmEvent SlipEvent(){if(me==null||Shop.AllCars||Shop.Free||Races<3||!Shop.Owned.Contains(MyOwn.name)||Spare(MyOwn.name)==null)return null;string model=Prize_(MyOwn,1);if(model==null)return null;RmEvent e=Place(RmKind.Duel,3000f);if(e==null)return null;string who=Names[rnd.Next(Names.Length)];float mean=me.B==null?0f:me.B.Mean(false);
   e.R=new RmRules{Slip=true,Skill=Mathf.Max(Skill,.6f),Foes=new[]{new RmFoe{Name=who,Model=model,Talent=.75f+.2f*(float)rnd.NextDouble(),B=RmTune.Rival(rnd,mean+.4f,1f)}}};e.Name="Pink slip: "+who;return e;}
  // A car the player hasn't got: of the class of theirs, or up to `up` better (not one that isn't open yet).
  string Prize_(VehicleInfo like,int up){CarFacts m=CarBook.Of(like);if(m==null)return null;List<string> l=new List<string>();Fast();foreach(CarFacts f in fastFacts){if(f==null||f.Bike!=m.Bike||f.Class<m.Class||f.Class>Math.Max(m.Class,Math.Min(m.Class+up,Career.Open))||Shop.Owned.Contains(f.Model))continue;l.Add(f.Model);}return l.Count==0?null:l[rnd.Next(l.Count)];}
  void GiveCar(string model,RmBuild b){Shop.Owned.Add(model);if(b==null)return;b=b.Copy();b.Model=model;b.Own_();Shop.Builds[model]=b;}
  // The car they race for stands by the beam: put there while nobody looks.
  void SlipCar(){if(phase!=Phase.Roam||(slipLook-=Time.deltaTime)>0f)return;slipLook=.5f;RmEvent e=null;for(int i=0;i<events.Count;i++)if(events[i].R!=null&&events[i].R.Slip)e=events[i];float d=e==null?1e9f:(e.Start-me.C.P).magnitude;
   if(slipCar!=null){if(d>500f||!rides.Contains(slipCar)){Gone_(slipCar);slipCar=null;}return;}if(d>300f)return;RmFoe f=e.R.Foes[0];VehicleInfo v=PrefabCollection<VehicleInfo>.FindLoaded(f.Model);int n=graph.Nearest(e.Start,60f);if(v==null||n<0)return;
   int best=-1;float bs=-2f;List<RmGraph.Edge> o=graph.Out[n];for(int i=0;i<o.Count;i++){if(o[i].Shut||o[i].Len<40f)continue;float s=Vector3.Dot((graph.P[o[i].To]-graph.P[n]).normalized,e.Facing);if(s>bs){bs=s;best=i;}}if(best<0)return;
   RmLine l=RmLine.Start(new List<RmGraph.Edge>{o[best]},city.Road,RmHooks.Side,null,null,RoadBed);if(l==null)return;Vector3 dir,at=l.Beside(Mathf.Min(24f,l.Length*.6f),30f*RmHooks.Side,out dir);if(!Unseen(at))return;
   slipCar=Make(v,f.B.Paint(Own(v),0f),at+Vector3.up*.2f,Mathf.Atan2(dir.x,dir.z),f.Name,null,false,f.B.Copy());slipCar.Tag="slip";}

  // ---- courier jobs ----
  VehicleInfo jobBack; // the player's own car, while they drive somebody else's
  void Suit(RmEvent e){if(e.Kind!=RmKind.Job)return;string car=null;if(rnd.Next(2)==0){VehicleInfo mine=MyOwn;CarFacts m=CarBook.Of(mine);List<string> l=new List<string>();foreach(VehicleInfo v in Cars()){CarFacts f=CarBook.Of(v);if(f!=null&&v!=mine&&!f.Bike&&f.Class>=(m==null?1:Math.Min(2,m.Class)))l.Add(v.name);}if(l.Count>0)car=l[rnd.Next(l.Count)];}
   e.Name=car!=null?"Bring a "+CarPicker.Nice(car):"Parcel, to be there soon";e.R=new RmRules{Rivals=0,Limit=RmLimit.Job(e.Length),Tag=car!=null?"job:car:"+car:"job:parcel"};}
  void JobCar(RmEvent e,RmRules q){if(e.Kind!=RmKind.Job||!q.Tag.StartsWith("job:car:",StringComparison.Ordinal))return;VehicleInfo v=PrefabCollection<VehicleInfo>.FindLoaded(q.Tag.Substring(8));if(v==null||v.m_generatedInfo==null||v==me.Info)return;jobBack=me.Info;Seat(v,new RmBuild{Model=v.name});}
  // Into another car on the spot, without it becoming the player's choice.
  void Seat(VehicleInfo v,RmBuild b){Vector3 p=me.C.P;float y=me.C.Yaw;Ride old=me;me=Make(v,Own(v),p+Vector3.up*.2f,y,PlayerName,null,false,b);me.Law=old.Law;Drop(old);rides.Remove(me);rides.Insert(0,me);city.Player=me.C;}
  // The race and its cars are gone: back into their own car, or into another one when that was lost. (On is off while the mode ends: then only the choice.)
  void Settle_(){VehicleInfo v=jobBack;jobBack=null;if(v!=null&&On&&me!=null)Seat(v,Shop.For(v.name));if(slipLost==null)return;string lost=slipLost;v=slipSpare;slipLost=null;slipSpare=null;if(v==null)return;if(On&&me!=null&&me.Info.name==lost)Swap(v);Model=v.name;Save();}

  // ================================================================== what comes of a race
  // The prize, from the usual one for this race.
  int Worth_(float usual){if(current.Kind==RmKind.Job)return RmJob.Pay(current.Length,me.C.Damage,left,rules.Limit,rules.Tag.StartsWith("job:car:",StringComparison.Ordinal));{RmFrenzy z=race.Game as RmFrenzy;if(z!=null)return Mathf.RoundToInt(RmFrenzy.Pay(z.Got,runSkill)*LifePay);}if(current.Kind==RmKind.Extend)usual*=1.6f;else if(cones!=null)usual*=RmCones.Worth(cones.Medal(race.Who[0].Done));return Mathf.RoundToInt(usual*LifePay);}
  // What is called out over the finishing line of a race alone (null: the time).
  string Alone_(){return race.Game!=null?ScoreWords(0,false).ToUpperInvariant():current.Kind==RmKind.Job?"DELIVERED  "+GarageBench.Money(won):cones!=null?RmCones.Medals[cones.Medal(race.Who[0].Done)]+"  "+RmDraw.Clock(race.Who[0].Done):null;}
  partial void OnOver_Play(RmWhy why,int place){bool home=why==RmWhy.Finished,first=home&&place==1&&race.Who.Length>1;
   try{if(rules.Bet>0){if(first){Shop.Pay(betPays);notes.Add("Your stake of "+GarageBench.Money(rules.Bet)+" paid "+GarageBench.Money(betPays));}else notes.Add("Your stake of "+GarageBench.Money(rules.Bet)+" is lost");rules.Bet=0;}}catch(Exception ex){PlayBad("the stake",ex);}
   try{if(rules.Slip)SlipOver(first);}catch(Exception ex){PlayBad("the pink slip",ex);}
   try{if(IsLeg(current)){if(!CupWaits(why,home))CupOver(home,place);}else cupJust=false;}catch(Exception ex){PlayBad("the cup",ex);}
   try{if(home&&cones!=null){int m=cones.Medal(race.Who[0].Done);notes.Add((cones.Hits+cones.Missed==0?"Not a cone touched":cones.Hits+" cones touched, "+cones.Missed+" gates missed: "+RmDraw.Clock(cones.Lost)+" added")+(m<3?".  "+(m==2?"Gold: ":m==1?"Silver: ":"Bronze: ")+RmDraw.Clock(m==2?cones.Gold:m==1?cones.Silver:cones.Bronze):""));}
    if(current.Kind==RmKind.Job){if(home){notes.Add("Damage "+Mathf.RoundToInt(me.C.Damage*100f)+"%, "+Mathf.RoundToInt(left)+" s to spare");if(won>0)Did(RmDeed.Job,won,rules.Tag);}else notes.Add("The customer pays nothing");}}catch(Exception ex){PlayBad("the results",ex);}
   try{if(home)GhostOver();}catch(Exception ex){PlayBad("the best times",ex);}}
  void SlipOver(bool first){RmEvent e=current;RmFoe f=rules.Foes[0];rules.Slip=false;if(e.R!=null){RmRules q=e.R.Copy();q.Slip=false;e.R=q;}/* ("Race again" is for the fun of it) */
   if(first){if(Shop.Owned.Contains(f.Model)){CarFacts g=CarBook.Of(f.Model);int pay=g!=null?g.Price/2:0;Shop.Pay(pay);notes.Add("You have that car already: "+f.Name+" pays you "+GarageBench.Money(pay)+" instead");}/* (bought since: their own build of it stays) */else{GiveCar(f.Model,f.B);notes.Add(f.Name+"'s "+CarPicker.Nice(f.Model)+" is yours now");}Popup("YOU WON THEIR CAR",4f,HudGold);Did(RmDeed.PinkWon,1f,f.Model);return;}
   string own=me.Info.name;
   if(!Shop.Owned.Contains(own)){notes.Add((Career.Get(Pound+own).Length>0?"The police have your ":"You no longer own the ")+GarageWindow.Nice(me.Info)+": "+f.Name+" gets nothing");return;}
   VehicleInfo spare=Spare(own);if(spare==null||!Shop.Sell(own,0)){notes.Add("You have no other car to drive here: you keep your "+GarageWindow.Nice(me.Info));return;}slipLost=own;slipSpare=spare;Model=spare.name;notes.Add("Your "+GarageWindow.Nice(me.Info)+" is "+f.Name+"'s now. You drive on in your "+GarageWindow.Nice(spare));Did(RmDeed.PinkLost,1f,own);}

  // ---- cups ----
  RmCup cup;bool cupJust;
  bool IsLeg(RmEvent e){return cup!=null&&e.R!=null&&e.R.Tag=="cup:"+cup.Leg;}
  static string CupCars(RmCup c){return c.Kind>=0&&c.Kind<CarBook.Kinds.Length?"class "+CarBook.Classes[c.Class]+", "+CarBook.Kinds[c.Kind].ToLowerInvariant():"class "+CarBook.Classes[c.Class]+" cars";}
  // Two cups the player's car can enter: one for its class, one for its category as well. (The same two until one of them was driven.)
  RmCup CupOffer(int k){CarFacts f=CarBook.Of(MyOwn);if(f==null)return null;RmCup c=RmCup.Offer(Career.Num("cup.count")*97+f.Class*13+k*5+11,f.Class,k==0?-1:(int)f.Kind);if((c.Seed+c.Legs)%3==0&&!Shop.AllCars&&!Shop.Free){List<string> l=new List<string>();Fast();foreach(CarFacts g in fastFacts)if(g!=null&&g.Class==c.Class&&g.Bike==f.Bike&&!Shop.Owned.Contains(g.Model))l.Add(g.Model);l.Sort(StringComparer.Ordinal);if(l.Count>0)c.Car=l[(c.Seed&0x7fffffff)%l.Count];}return c;}
  void EnterCup(RmCup c){if(cup!=null||c==null)return;if(!Shop.Spend(c.Fee)){Popup("THE CUP COSTS "+GarageBench.Money(c.Fee)+" TO ENTER",3f,new Color(1f,.6f,.35f));return;}System.Random r=new System.Random(c.Seed*31+Career.Num("cup.count"));List<string> pool=new List<string>(Names);List<VehicleInfo> all=Field(new RmRules{Class=c.Class,Kind=c.Kind});
   int n=Mathf.Clamp(Rivals,3,7);for(int k=0;k<n;k++){int w=r.Next(pool.Count);c.Foes.Add(new RmCupFoe{Name=pool[w],Model=all[r.Next(all.Count)].name,Seed=r.Next(100000),Talent=Mathf.Clamp01(Skill*.9f+.24f*(float)r.NextDouble()-.07f)});pool.RemoveAt(w);}
   cup=c;cup.Save(Career);SaveShop();SaveCareer();Popup(c.Name.ToUpperInvariant()+": "+c.Legs+" RACES",2.5f,HudGold);}
  RmEvent CupEvent(){if(cup==null||cup.Done)return null;RmEvent e=Place(cup.Way(cup.Leg),cup.Metres(cup.Leg))??Place(RmKind.Sprint,cup.Metres(cup.Leg));if(e==null)return null;float mean=me!=null&&me.B!=null?me.B.Mean(Shop.Free):0f;RmFoe[] f=new RmFoe[cup.Foes.Count];for(int i=0;i<f.Length;i++){RmCupFoe q=cup.Foes[i];f[i]=new RmFoe{Name=q.Name,Model=q.Model,Talent=q.Talent,B=RmTune.Rival(new System.Random(q.Seed),mean,Skill)};}
   e.Name=cup.Name+", race "+(cup.Leg+1);e.R=new RmRules{Foes=f,Class=cup.Class,Kind=cup.Kind,Tag="cup:"+cup.Leg,Round=cup.Leg+1};return e;}
  void CupStart(){RmEvent e=null;foreach(RmEvent q in events)if(IsLeg(q))e=q;if(e==null){e=CupEvent();if(e!=null)events.Add(e);}if(e==null){Popup("NO ROOM FOR THE CUP'S RACE HERE: DRIVE TO ANOTHER PART OF TOWN",3f,Color.white);return;}StartRace(e);}
  // Once what a race was for is settled, "Race again" is for the fun of it.
  static void Untag(RmEvent e){if(e.R==null)return;RmRules q=e.R.Copy();q.Tag="";e.R=q;}
  void CupOver(bool home,int place){int[] p=RmCup.Places(race,home);Untag(current);cupJust=true;bool last=cup.Over(p);notes.Add(cup.Name+", after race "+cup.Leg+" of "+cup.Legs+": you have "+cup.Mine+" points");string t=cup.Table("you");if(t.Length<110)notes.Add(t);else notes.Add(t.Substring(0,t.LastIndexOf("     ",110,StringComparison.Ordinal)));
   if(!last){cup.Save(Career);return;}int at=cup.Place(),pay=cup.Pays(at);Shop.Pay(pay);notes.Add("The cup is over: "+RmDraw.Place(at)+(pay>0?", "+GarageBench.Money(pay)+" for you":", no prize"));RmCup c=cup;cup=null;cupJust=false;RmCup.Forget(Career);Career.Add("cup.count",1);if(at!=1)return;Career.Add("cup.won",1);Popup("THE "+c.Name.ToUpperInvariant()+" IS YOURS",4.5f,HudGold);
   if(c.Car.Length>0&&!Shop.Owned.Contains(c.Car)&&PrefabCollection<VehicleInfo>.FindLoaded(c.Car)!=null){GiveCar(c.Car,null);notes.Add("And the car with it: "+CarPicker.Nice(c.Car));}Did(RmDeed.CupWon,c.Legs,c.Name);}
  // "Next race" after a race of a cup: the cup's next one.
  bool NextLeg(){if(!cupJust||cup==null)return false;cupJust=false;RmEvent e=CupEvent();if(e==null)return false;events.Add(e);StartRace(e);return true;}
  void CupLeave(){if(cup==null)return;string id="cup:"+cup.Leg;events.RemoveAll(e=>e.R!=null&&e.R.Tag==id);cup=null;cupJust=false;RmCup.Forget(Career);Career.Add("cup.count",1);SaveCareer();if(phase==Phase.Roam)Beams();}

  // ================================================================== every frame, keys, menu
  // What the prompt in a beam says goes by the money and by what is set in the menu (a stake, how many rivals, who rides along): made anew when either may have changed.
  int askCash=-1,askFrame;void AskFresh(){int f=Time.frameCount;if(f!=askFrame+1||Shop.Cash!=askCash){hud.AskTitle="";slowAt=0f;}askFrame=f;askCash=Shop.Cash;}
  partial void OnFrame_Play(float dt){try{if(phase==Phase.Roam)AskFresh();FrameRace(dt);Record();if(phase==Phase.Roam){SlipCar();RoamFrame(dt);}}catch(Exception ex){PlayBad("driving",ex);}}
  partial void OnRules_Play(float dt){try{Strolls();RoamRules();}catch(Exception ex){PlayBad("the racers about",ex);}}
  partial void OnKeys_Play(ushort press,ref RmInput i){try{bool light=Input.GetKeyDown(KeyCode.L)||(press&1)!=0;
    if(light){RmEvent e=phase==Phase.Roam?At():null;if(e!=null&&CanBet(e,e.R??RmRules.None,RivalsOf(e))){StakeLevel=(StakeLevel+1)%RmOdds.Share.Length;hud.AskTitle="";slowAt=0f;}else Flash();}
    // the second Enter for a pink slip chosen from the menu (in its beam Hands sees to it)
    if(slipAsked!=null&&phase==Phase.Roam&&Time.frameCount>slipFrame+8){if(Time.realtimeSinceStartup-slipAskedAt>10f)slipAsked=null;else if((Input.GetKeyDown(KeyCode.Return)||Input.GetKeyDown(KeyCode.KeypadEnter)||(press&XPad.A)!=0&&me.C.Speed<9f)&&At()==null&&!AtGarage){i.Nitro=false;StartRace(slipAsked);}}}catch(Exception ex){PlayBad("a key",ex);}}
  partial void OnMenu_Play(){try{RmPage p=new RmPage{Name="Cups",Icon=Ic.Trophy};menuUi.Pages.Add(p);CupRows(p);}catch(Exception ex){PlayBad("the menu",ex);}}
  void CupRows(RmPage p){p.Items.Clear();bool roam=phase==Phase.Roam;p.Items.Add(RmItem.Heading("Cups"));
   if(cup!=null){p.Items.Add(RmItem.Text(cup.Name+", for "+CupCars(cup)+". Race "+(cup.Leg+1)+" of "+cup.Legs+". The winner gets "+GarageBench.Money(cup.Prize)+(cup.Car.Length>0?" and a "+CarPicker.Nice(cup.Car):"")+".\n"+cup.Table("You")));
    p.Items.Add(RmItem.Do(Ic.Play,"Drive the next race",()=>guiTodo=()=>{ShutMenu();CupStart();},"It has a flare of its own in the city too.",()=>phase==Phase.Roam));p.Items.Add(RmItem.Do(Ic.Close,"Give the cup up",()=>guiTodo=()=>{CupLeave();CupRows(p);},"The entry fee is gone, and another cup can be entered.",()=>phase==Phase.Roam));}
   else if(roam){for(int k=0;k<2;k++){RmCup c=CupOffer(k);if(c==null)continue;RmItem i=RmItem.Do(Ic.Trophy,c.Name,()=>guiTodo=()=>{EnterCup(c);if(cup!=null){ShutMenu();CupStart();}},"Points for every race: 10, 8, 6, 5, 4, 3, 2, 1. Whoever has most after the last one wins the cup. It is kept between your drives.",()=>phase==Phase.Roam&&(Shop.Free||Shop.Cash>=c.Fee));i.Sub=c.Legs+" races for "+CupCars(c)+"  -  first prize "+GarageBench.Money(c.Prize)+(c.Car.Length>0?" and a "+CarPicker.Nice(c.Car):"");i.Side="Entry "+GarageBench.Money(c.Fee);p.Items.Add(i);}p.Items.Add(RmItem.Text("The cups on offer go by your own car: its class, and its category."));}
   else p.Items.Add(RmItem.Text("Cups are entered in free roam: finish or leave the race first."));
   p.Items.Add(RmItem.Heading("Your races"));p.Items.Add(RmItem.Pick("Money on yourself",StakeNames,()=>StakeLevel,v=>StakeLevel=v,"Before every race with rivals. Win it and the stake comes back with more, the more rivals and the better they are. Come second, leave or get caught and it is gone. At most "+GarageBench.Money(RmOdds.Most)+". Not in cups or for pink slips."));
   p.Items.Add(RmItem.Flag("Your ghost",()=>ShowGhost,v=>{Career.Set("play.ghost",v?1:0);CareerDirty=true;},"Your best run on a course drives along, pale, and touches nobody."));p.Items.Add(RmItem.Flag("Racers about town",()=>Roaming,v=>{Career.Set("play.roam",v?1:0);CareerDirty=true;},"A few racers cruise the streets near you. Come up to one and flash your lights (L, or D-pad up) to race on the spot."));
   int n=0;foreach(RmEvent e in events){float t=Timed(e)?RmCourse.Best(Career,RmCourse.Key(e)):-1f;if(t<=0f)continue;if(n++==0)p.Items.Add(RmItem.Heading("Your best times near here"));RmEvent q=e;RmItem i=RmItem.Do(Ic.Clock,e.Name,()=>guiTodo=()=>{ShutMenu();StartRace(q);},"Race it again.",()=>phase==Phase.Roam);i.Side=RmDraw.Clock(t);i.Sub=RmEvent.KindNames[(int)e.Kind];p.Items.Add(i);if(n>8)break;}p.First();}
  partial void OnMap_Play(){Vector3 to;if(Flag(out to)){map.Named="The flag";map.Dot(to,6f,new Color32(255,232,60,255),true);}}
  partial void OnDraw_Play(RenderManager.CameraInfo info){if(playErrors>40)return;try{DrawRace(info);DrawGhost(info);DrawFlash();}catch(Exception ex){PlayBad("drawing",ex);playErrors++;}}
 }
}
