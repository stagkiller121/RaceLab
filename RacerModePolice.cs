using System;
using System.Collections.Generic;
using UnityEngine;
namespace CitiesStreetRacing {
 // Racer mode: the police (v20; user: "when the police are nearby, they begin using their police chasing mechanics and if
 // the player or racers hit a police car, it also triggers it").
 //  - The city's own patrols look about (RmNotice). One that sees a racer speeding, sliding or racing joins in from where it
 //    is: its vehicle is held and hidden (RmCity.Take) and one of ours drives on from there. Afterwards it is handed back
 //    with a new way (HandBack), whatever ends it: the chase, the switch, a new race, leaving the mode or an exception.
 //  - Every racer has its own RmWanted (RacerModeLaw.cs), every unit one racer it is after (Quarry). How they drive is in
 //    RacerModeChase.cs.
 //  - Nobody near: somebody calls, and the nearest patrol comes, or cars that turn up out of sight.
 // All of it on Unity's thread. Units are never added while the cars are being stepped (joining waits for the next frame).
 public sealed partial class RacerMode {
  sealed partial class Ride {
   internal Ride Quarry;      // the racer this unit is after (null: it is driving off)
   internal ushort City;      // the city's own patrol this unit was, held while we drive it (0: it never was one)
   internal CopMind Hunter;internal readonly RmTrail Trail=new RmTrail();internal Vector3 SeenAt,SeenV,Well;internal float LookAt,SendAt,Rest,StruckAt=-9f,IdleFor,Posted,BlockAt=12f,WellYaw;internal int StruckId,Sent,Stuck,Wet;internal bool SeesIt;internal float SpikeAt=8f;
   internal float CaughtFor;        // seconds since it was caught (another racer: it is taken away after a while)
   internal bool Plain,Duty;        // Plain: an unmarked car (its lights: RacerModeHeli.cs). Duty: the player in a police car (RacerModeLawCity.cs)
   internal bool Siren{get{return Cop&&Quarry!=null&&!Plain||Duty;}}}
  sealed class Joiner {internal RmMover M;internal Ride R;internal Vector3 V;}
  const int MostUnits=RmForce.All;
  readonly List<Ride> cops=new List<Ride>();readonly List<Joiner> joining=new List<Joiner>();readonly Dictionary<int,RmNotice> notices=new Dictionary<int,RmNotice>();readonly List<RmDriver.Block> inWay=new List<RmDriver.Block>();readonly List<CopMind> team=new List<CopMind>();
  RmRace judged;float shareAt,stationAt=-99f;bool station;int lookFrom;
  // The player's own standing, as the rest of the mode reads it. heat=0f: everything called off.
  bool chased{get{return me!=null&&me.Law.Chased;}}float held{get{return me==null?0f:me.Law.Held;}}float unseen{get{return me==null?0f:me.Law.Unseen;}}
  float heat{get{return me==null?0f:me.Law.Heat;}set{if(value<=0f)CallOff();}}
  internal int Units{get{int n=0;for(int i=0;i<cops.Count;i++)if(cops[i].Quarry!=null&&cops[i].Quarry==me)n++;return n;}} // units after the player
  float Worth{get{return Theirs?0f:Shop.Wanted(OwnName);}} // how much they want the player's car (RacerModeLawPay.cs)
  // In a car that isn't the player's own: the police's, a customer's, or one just lost in a race. What they do in it sticks to none of theirs.
  bool Theirs{get{return me==null||me.Info==null||me.Duty||jobBack!=null||slipLost!=null||testOf!=null||Shop.Loan.Length>0&&OwnName==Shop.Loan&&!Shop.Owned.Contains(Shop.Loan);}}
  VehicleInfo OwnCar{get{return me.Duty?dutyInfo:jobBack!=null?jobBack:slipLost!=null&&slipSpare!=null?slipSpare:testMine!=null?testMine:me.Info;}}
  VehicleInfo nameOf;string nameIs="";string OwnName{get{VehicleInfo v=OwnCar;if(!ReferenceEquals(v,nameOf)){nameOf=v;nameIs=v!=null?v.name:"";}return nameIs;}} // (the engine makes a new string each time it is asked: asked once a car)
  void Heat(float by){if(me!=null)Crime(me,by,me.C.P,false);}

  void CallOff(){joining.Clear();notices.Clear();for(int k=cops.Count-1;k>=0;k--)Drop(cops[k]);foreach(Ride r in rides){r.Law.Clear(0f);r.SendAt=0f;r.BlockAt=12f;r.SpikeAt=8f;}HighOff();}

  // ================================================================== once a frame
  void Cops(float dt){if(me==null||city==null||graph==null)return;
   if(!Police||PoliceCar()==null){if(cops.Count>0||joining.Count>0||me.Law.Chased||me.Law.Heat>0f)CallOff();foreach(Ride r in rides)if(r.Law.Chased)r.Law.Clear(0f);return;}
   if(race!=null&&race!=judged){judged=race;CallOff();}
   foreach(Joiner j in joining)if(rides.Contains(j.R)&&Free(j.M.Id)&&cops.Count<MostUnits){Ride c=Enlist(j.M,j.R);if(c!=null)c.C.V=Vector3.ClampMagnitude(j.V,25f);}joining.Clear();
   for(int k=cops.Count-1;k>=0;k--)Unit(cops[k],dt);
   if((shareAt-=dt)<=0f){shareAt=.5f;foreach(Ride r in rides){if(r.Cop||!r.Law.Chased)continue;team.Clear();foreach(Ride c in cops)if(c.Quarry==r&&c.Posted<=0f&&c.Hunter!=null)team.Add(c.Hunter);if(team.Count>0&&!(r==me&&boxLeft>0f))CopMind.Share(team,r.C);}}
   for(int k=rides.Count-1;k>=0;k--)if(!rides[k].Cop)Judge(rides[k],dt); /* (units it sends go to the end of the list) */
   Notice();FarNotice(dt);}

  // ---- one unit ----
  void Unit(Ride c,float dt){RmCar u=c.C;if(!u.Sane)return; // (Mend sees to it)
   if(c.City!=0&&!RmHooks.Move(c.City,u.P,u.Rot))c.City=0; // (the city has taken its vehicle away: it goes on as one of ours)
   if(c.Quarry!=null&&!rides.Contains(c.Quarry))c.Quarry=me.Law==c.Quarry.Law?me:null; // (the player has changed cars)
   if(c.Quarry!=null&&(!c.Quarry.Law.Chased&&!Scene(c)||(c.Quarry.C.P-u.P).sqrMagnitude>HuntFar(c))){c.Quarry=null;c.IdleFor=0f;c.Posted=0f;c.SeesIt=false;}
   if(c.Plain&&c.Quarry!=null&&c.Tag.Length>0){c.Tag="";Popup("UNDERCOVER POLICE!",2f,PoliceBlue);}
   if(u.Damage>=1f){Ride q=c.Quarry;ushort id=c.City;c.City=0;CrumpleBody b=c.Body;c.Body=null;city.Wreck(u,c.Info,id,c.Paint,b);if((u.P-me.C.P).sqrMagnitude<200f*200f)Popup("UNIT DOWN",1.2f,Color.white);if(q!=null)q.Law.Offence(8f,true,0f);Drop(c);return;}
   Vector3 to=u.P-me.C.P;float far=to.magnitude;bool look=(c.LookAt-=dt)<=0f;
   if(look){c.LookAt=.3f;if(u.Grounded&&u.Surface>.99f){c.Well=u.P;c.WellYaw=u.Yaw;}
    if(TerrainManager.instance.WaterLevel(RmMath.Flat(u.P))>u.P.y+1.2f){if(++c.Wet>9){Drop(c);return;}}else c.Wet=0;}
   if(c.Quarry!=null){c.IdleFor=0f;if(look){Vector3 q=c.Quarry.C.P;float d=(q-u.P).magnitude;c.SeesIt=d<(c.Quarry==me&&hiddenNow?RmHidden.Eyes:15f)||d<(c.Quarry==me?125f*Unseen():125f)&&city.Sees(u.P+Vector3.up*1.25f,q+Vector3.up)&&!Hazed(u.P+Vector3.up*1.25f,q+Vector3.up);}
    if(c.Posted>0f){c.Posted-=dt;Vector3 d=c.Quarry.C.P-u.P;float v=c.Quarry.C.Speed;if(d.magnitude>30f&&v>4f&&Vector3.Dot(d,c.Quarry.C.V)>0f)c.Posted=Math.Min(c.Posted,1.5f);if(c.Posted<=0f&&c.Hunter!=null){c.Posted=0f;c.Hunter.Reset();}} // (past the roadblock: a moment later they are after it)
    return;}
   // nobody to chase: another racer near by, or off it goes, and is handed back where nobody sees it
   if(!look)return;c.IdleFor+=.3f;Ride near=null;float nd=250f;if(!u.Blown)foreach(Ride r in rides){if(r.Cop||!r.Law.Chased)continue;float d=(r.C.P-u.P).magnitude;if(d<nd&&Room(r,true)){nd=d;near=r;}}
   if(near==null&&!u.Blown&&(near=IdleSees(c))!=null){near.Law.Begin();near.SendAt=2.5f;Begun(near,"SPOTTED!");}
   if(near!=null){c.Quarry=near;if(c.Hunter!=null)c.Hunter.Reset();c.Stuck=0;return;}
   if(c.Plain&&c.Tag.Length>0){if(far>420f||c.IdleFor>150f&&far>90f&&!InPicture(u.P))Drop(c);return;} // (nobody knows it is one: it drives about for a while)
   if(c.IdleFor>1.5f&&(far>160f||far>60f&&!InPicture(u.P))||c.IdleFor>(c.City!=0?45f:90f))Drop(c);}
  // They stand round the one they have caught for a moment, with their lights on.
  bool Scene(Ride c){Ride q=c.Quarry;return q==me?bustFor>0f&&(q.C.P-c.C.P).sqrMagnitude<45f*45f:q.Law.Caught&&RmForce.Stays(q.CaughtFor,(q.C.P-c.C.P).magnitude);}
  // It still has eyes on its way home, like any patrol: whoever races past it is a new chase (each look is .3 s).
  Ride IdleSees(Ride c){for(int k=0;k<rides.Count;k++){Ride r=rides[k];if(r.Cop||!r.C.Sane||(r.C.P-c.C.P).sqrMagnitude>150f*150f)continue;if(Looks((65536+c.Slot)*2048+r.Slot,c.C.P,c.C.Yaw,r,.3f))return r;}return null;}
  // Somebody who looks (key: who at whom) has watched this racer for dt: true, that is enough, a chase begins.
  RmNotice Eyes(int key){RmNotice n;if(!notices.TryGetValue(key,out n))notices[key]=n=new RmNotice{When=Time.realtimeSinceStartup-.25f+.2f*(float)rnd.NextDouble()};return n;}
  bool Looks(int key,Vector3 at,float yaw,Ride r,float dt){RmNotice n=Eyes(key);if(!Open(r)){n.Suspicion=0f;return false;} /* (peace: what it does now doesn't count when that is over) */
   bool sees=RmBounty.InView(at,yaw,r.C.P,r==me?RmBounty.Reach(Worth)*Unseen():90f)&&city.Sees(at+Vector3.up*1.25f,r.C.P+Vector3.up);float rate=RmNotice.Rate(r.C.Speed,r.C.Drifting,race!=null&&phase==Phase.Race&&(r==me||r.Runner>0),r.C.Boost>0f);if(!n.See(dt,sees,r==me?RmBounty.Rate(rate,Worth):rate))return false;n.Suspicion=0f;return true;}
  // Could a chase of this one begin now? (Of the others never too many at once.)
  bool Open(Ride r){RmWanted w=r.Law;return lesson==null&&!ProPeace&&r!=grudge&&!w.Chased&&!w.Caught&&w.Down<=0f&&r.C.Sane&&!Home(r)&&(r==me||MoreChases());}
  bool MoreChases(){int racers=0,after=0;for(int i=0;i<rides.Count;i++){Ride r=rides[i];if(r.Cop||r==me)continue;racers++;if(r.Law.Chased)after++;}return after<RmForce.Chases(racers);}
  int After(Ride r){int n=0;for(int i=0;i<cops.Count;i++)if(cops[i].Quarry==r)n++;return n;}
  int Wanted(Ride r){int n=RmBudget.Units(RmWanted.Units(r.Law.Level,Station(),r==me),Strength());if(r==me&&n>0)n=Math.Min(MostUnits-1,n+Math.Min(RmBounty.More(Worth),Station()?2:1));return n;}
  // May this racer have another unit? idleOne: it is there already, with nothing to do. (Shared out: RmForce.)
  bool Room(Ride r,bool idleOne){int mine=0,rest=0,idle=idleOne?-1:0,has=0;for(int i=0;i<cops.Count;i++){Ride q=cops[i].Quarry;if(q==null)idle++;else{if(q==me)mine++;else rest++;if(q==r)has++;}}return RmForce.Room(r==me,me.Law.Chased,mine,rest,idle,has,Wanted(r));}
  // All out, and the player has fewer than they should: one that is after somebody else near by comes over.
  bool Lend(){if(cops.Count<MostUnits||After(me)>=Math.Min(Wanted(me),RmForce.KeepForMe))return false;Ride b=null;float bd=300f;for(int i=0;i<cops.Count;i++){Ride c=cops[i];if(c.Quarry==null||c.Quarry==me||c.Posted>0f)continue;float d=(c.C.P-me.C.P).magnitude;if(d<bd){bd=d;b=c;}}if(b==null)return false;b.Quarry=me;b.SeesIt=false;if(b.Hunter!=null)b.Hunter.Reset();return true;}
  // Can the player see this place now?
  bool InPicture(Vector3 p){if(Loose)return OnScreen(p);Vector3 d=p-camPos;float l=Mathf.Sqrt(d.x*d.x+d.z*d.z),y=camYaw+(lookBack?Mathf.PI:0f);if(l<1f)return true;if((d.x*Mathf.Sin(y)+d.z*Mathf.Cos(y))/l<.35f)return false;return city.Sees(camPos,p+Vector3.up*1.3f);}
  // A police helicopter depot in the city? (Looked for as Station does.)
  bool depot;float depotAt=-99f;
  bool Depot(){float t=Time.realtimeSinceStartup;if(t-depotAt<15f)return depot;depotAt=t;depot=false;try{BuildingManager bm=BuildingManager.instance;FastList<ushort> l=bm.GetServiceBuildings(ItemClass.Service.PoliceDepartment);for(int i=0;i<l.m_size&&!depot;i++){ushort id=l.m_buffer[i];if((bm.m_buildings.m_buffer[id].m_flags&(Building.Flags.Created|Building.Flags.Completed|Building.Flags.Deleted))!=(Building.Flags.Created|Building.Flags.Completed))continue;BuildingInfo b=bm.m_buildings.m_buffer[id].Info;depot=b!=null&&b.m_buildingAI is HelicopterDepotAI;}}catch(Exception){}return depot;}
  bool Station(){float t=Time.realtimeSinceStartup;if(t-stationAt<15f)return station;stationAt=t;station=false;try{BuildingManager bm=BuildingManager.instance;FastList<ushort> l=bm.GetServiceBuildings(ItemClass.Service.PoliceDepartment);for(int i=0;i<l.m_size&&!station;i++)station=(bm.m_buildings.m_buffer[l.m_buffer[i]].m_flags&(Building.Flags.Created|Building.Flags.Completed|Building.Flags.Deleted))==(Building.Flags.Created|Building.Flags.Completed);}catch(Exception){}return station;}

  // ---- one racer: how its chase stands ----
  int Runner(Ride r){return race==null?-1:r==me?0:r.Runner>0&&r.Runner<race.Who.Length&&field.Contains(r)?r.Runner:-1;}
  bool Home(Ride r){if(r==me)return r.Duty;int k=Runner(r);return k>0&&k<race.Who.Length&&race.Who[k].Done>=0f&&!r.Law.Chased;} // over the finishing line: nobody starts on it any more (but who was after it goes on). The player in a police car: neither
  void Judge(Ride r,float dt){RmWanted w=r.Law;RmCar c=r.C;if(!c.Sane)return;r.Rest-=dt;
   if(w.Caught&&r!=me){r.CaughtFor+=dt;if(r.CaughtFor>RmForce.Tow&&!(phase==Phase.Race&&Runner(r)>0) /* (while the race runs it stays in the lists, and at the kerb: its result still counts) */&&RmForce.Towed(r.CaughtFor,Watched(c.P)))r.Gone=true;return;} /* (its car is taken away) */r.CaughtFor=0f;if(r==me)w.Least=RmBounty.Least(Worth);if(Home(r)){if(w.Chased||w.Heat>0f)w.Clear(0f);return;}
   if(w.Unseen<2.5f){r.Trail.Put(c.P,c.Speed);r.SeenAt=c.P;r.SeenV=c.V;}
   int units=0,close=0,sides=0;float near=1e9f;bool seen=false;foreach(Ride u in cops){if(u.Quarry!=r)continue;units++;Vector3 d=u.C.P-c.P;float m=d.magnitude;near=Math.Min(near,m);seen|=u.SeesIt;if(m<PursuitRules.RingReach&&Math.Abs(d.y)<3f){close++;sides|=SideOf(d,c);}}
   if(r==me)seen|=airSees&&!hiddenNow;else if(r==suspect&&me.Duty){Vector3 d=me.C.P-c.P;float m=d.magnitude;units++;near=Math.Min(near,m);seen|=dutySees;if(m<PursuitRules.RingReach&&Math.Abs(d.y)<3f){close++;sides|=SideOf(d,c);}} /* (the player is one of them) */
   int side=(sides&1)+(sides>>1&1)+(sides>>2&1)+(sides>>3&1),level=w.Level;
   if(!w.Chased&&c.Speed>38f&&(r==me||w.CallIn>=0f||MoreChases())){float was=w.CallIn;w.Offence(1.5f*dt,false,Respond(r));if(was<0f&&w.CallIn>=0f)Called(r);}
   int was2=w.Level;float ran=w.Since;bool met=w.Met;bool away,called;if(w.Tick(dt,r==me&&(boardUp||Parking)?99f:c.Speed /* (the results hold the car: nobody is caught by them) */,near,seen,close,side,out away,out called)){Bust(r);return;}
   if(away){if(r==me){Popup("ESCAPED",2.5f,new Color(.5f,1f,.5f));HookEscaped(was2,ran,met);if(met)Did(RmDeed.Escape,ran);}return;}
   if(called){r.SendAt=0f;Begun(r,"POLICE!");}
   if(!w.Chased)return;if(r==me)Want(RmBounty.Chase(w.Level)*dt);
   if(r==me&&w.Level>level&&level>0)Popup("THEY ARE SENDING MORE UNITS",1.6f,new Color(.45f,.6f,1f));
   bool trace=w.Unseen<3f;r.SendAt-=dt;if(r.SendAt<=0f&&trace){if(Room(r,false))r.SendAt=Send(r)?3.5f:1f;else r.SendAt=r==me&&Lend()?3.5f:1f;}
   if(!trace||!w.Met||c.Speed<14f||r==suspect||r!=me&&(c.P-me.C.P).sqrMagnitude>400f*400f){r.BlockAt-=dt;r.SpikeAt-=dt;return;}
   r.BlockAt-=dt;if(r.BlockAt<=0f&&w.Level>=3)r.BlockAt=Station()&&Block(r)?25f:2f;
   r.SpikeAt-=dt;if(r.SpikeAt<=0f&&w.Level>=4)r.SpikeAt=Lay(r)?32f:3f;}
  static int SideOf(Vector3 d,RmCar c){float a=Vector3.Dot(d,c.Forward),x=Vector3.Dot(d,c.Right);return Math.Abs(a)>Math.Abs(x)?a>0f?1:2:x>0f?4:8;}
  static readonly Color PoliceBlue=new Color(.45f,.6f,1f);
  void Bust(Ride r){Color blue=new Color(.45f,.6f,1f);if(r!=me){r.CaughtFor=0f;int k=Runner(r);if(k>0&&k<race.Who.Length)OutOf(race.Who[k],"busted");Popup(r.Name.ToUpperInvariant()+" BUSTED",2.2f,blue);return;}
   int level=me.Law.Level;me.Law.Clear(20f);Popup("BUSTED",3.5f,blue,true);HookBusted(level);Did(RmDeed.Busted,level);if(race!=null&&phase==Phase.Race)Over(RmWhy.Busted);}
  void Begun(Ride r,string mine){if(r==me)Popup(mine,2f,new Color(.45f,.6f,1f));else if((r.C.P-me.C.P).sqrMagnitude<300f*300f&&(me.Law.Chased||rides.Exists(x=>x!=me&&x!=r&&!x.Cop&&x.Law.Chased)))/* (else the screen has it already: HudWords) */Popup("POLICE ARE AFTER "+r.Name.ToUpperInvariant(),1.8f,new Color(.45f,.6f,1f));}
  void Called(Ride r){} // (the screen says so, and counts down: HudRefresh)
  float Respond(Ride r){return (Station()?6f+4f*(float)rnd.NextDouble():12f+3f*(float)rnd.NextDouble())*(r==me?RmBounty.Call(Worth):1f)/Strength();}
  // Into a police car, whoever it was.
  void Strike(Ride r){bool was=r.Law.Chased;r.Law.Strike();if(r==me)Want(RmBounty.Strike);if(!was)Begun(r,"YOU HIT A POLICE CAR!");}

  // ================================================================== what they come for
  // A racer did something the police would come for (a crash, a person hit): `by` how bad (0-120, somebody calls at 45),
  // where, and whether somebody always calls it in. Seen by a patrol, the chase is on at once. (Safe while cars are stepped.)
  void Crime(Ride who,float by,Vector3 at,bool always){if(!Police||me==null||city==null||who==null||who.Cop||!(by>0f)||phase==Phase.Count||who.Law.Caught||PoliceCar()==null||!rides.Contains(who)||Home(who))return;
   RmWanted w=who.Law;if(who!=me&&!w.Chased&&w.CallIn<0f&&!MoreChases())return;if(always){w.Down=0f;if(!w.Chased)by=Math.Max(by,RmWanted.Start+.1f-w.Heat);}
   bool was=w.Chased,seen=!was&&w.Down<=0f&&by>=2.5f&&Witness(at);float call=w.CallIn;if(who==me)Want(RmBounty.Offence(by)*(was||seen?1f:.5f));w.Offence(by,seen,Respond(who));
   if(!was&&w.Chased){who.SendAt=1.5f;Begun(who,"THEY SAW THAT!");}else if(call<0f&&w.CallIn>=0f)Called(who);}
  // Something in the street is broken: whoever did it (the player: HitThing, RacerModeTricks.cs).
  void ThingHit(RmCar car,RmSolid s,float speed){if(me!=null&&car!=me.C)for(int i=0;i<rides.Count;i++)if(rides[i].C==car){Crime(rides[i],1f,car.P,false);break;}HitThing(car,s,speed);}
  // A patrol, or a unit after somebody else, with a clear view of the place.
  bool Witness(Vector3 at){Vector3 up=Vector3.up;foreach(Ride c in cops)if(c.C.Sane&&RmNotice.InView(c.C.P,c.C.Yaw,at)&&city.Sees(c.C.P+up*1.25f,at+up))return true;
   List<RmMover> l=city.Close;for(int i=0;i<l.Count;i++){RmMover m=l[i];if(Patrol(m)&&Free(m.Id)&&RmNotice.InView(m.P,m.Yaw,at)&&city.Sees(m.P+up*1.25f,at+up))return true;}return false;}
  static bool Patrol(RmMover m){return !m.Parked&&IsPolice(m.Info);}
  static bool IsPolice(VehicleInfo v){return v!=null&&v.m_vehicleAI is PoliceCarAI&&v.m_vehicleType==VehicleInfo.VehicleType.Car&&v.m_class!=null&&v.m_class.m_level<ItemClass.Level.Level4;} // (level 4: a prison van)
  // A patrol of the city's that has nothing to do and nobody aboard.
  static bool Free(ushort id){try{ref Vehicle v=ref VehicleManager.instance.m_vehicles.m_buffer[id];const Vehicle.Flags want=Vehicle.Flags.Created|Vehicle.Flags.Spawned,not=Vehicle.Flags.Deleted|Vehicle.Flags.Emergency1|Vehicle.Flags.Emergency2|Vehicle.Flags.Stopped|Vehicle.Flags.WaitingPath;
    return id!=0&&!RmHooks.Hidden[id]&&(v.m_flags&(want|not))==want&&IsPolice(v.Info)&&v.m_transferSize==0&&v.m_leadingVehicle==0&&v.m_trailingVehicle==0&&!Pursuits.PatrolOwned(id)&&!CitiesRaceLab.Incidents.OwnsLeases(id)&&!RmHooks.Taken(id);}catch(Exception){return false;}} // (those lists are the simulation's: should one change under us, it is "no" this time)

  // Hit a car of the city's (RmCity.Struck, in the middle of a step). True: it is dealt with here and isn't thrown.
  bool HitBy(RmCar car,RmMover m,float speed,Vector3 push){if(!Police||phase==Phase.Count||me==null||PoliceCar()==null)return false;Ride r=null;for(int i=0;i<rides.Count;i++)if(rides[i].C==car){r=rides[i];break;}
   if(r==null||r.Cop||r.Law.Caught||Home(r))return false;for(int i=0;i<joining.Count;i++)if(joining[i].M==m)return true;
   if(RmBlame.Own(car.V,push,car.S.Mass*(car.Ramming?8f:1f))<2f)return false; // (it drove into them)
   int id=m.Parked?m.Id+65536:m.Id;float t=Time.realtimeSinceStartup;bool again=id==r.StruckId&&t-r.StruckAt<1.5f;r.StruckId=id;if(!again)r.StruckAt=t;
   if(!Patrol(m)){if(speed>8f&&!again)Crime(r,m.Parked?5f:(VehicleManager.instance.m_vehicles.m_buffer[m.Id].m_flags&Vehicle.Flags.Emergency1)!=0?21f:11f,m.P,false);return false;}
   if(!again){Strike(r);r.SendAt=Math.Min(r.SendAt,.5f);}
   // a knock, and the very car that was hit gives chase; harder, and it flies like any other and its colleagues come
   if(speed<14f&&!car.Ramming&&cops.Count+joining.Count<MostUnits&&Free(m.Id)){joining.Add(new Joiner{M=m,R=r,V=m.V+push/Math.Max(500f,m.Mass)});return true;}return false;}
  // A racer's shock wave goes out, over what is up to `to` m in front of it: a police car thrown by it is a police car hit.
  void Shocked(Ride r,float from,float to,float wide,float spread){if(!Police||phase==Phase.Count||me==null||city==null||PoliceCar()==null||r.Cop||r.Law.Caught||Home(r))return;Vector3 f=r.C.Forward;bool hit=false;
   Predicate<Vector3> In=p=>{Vector3 d=p-r.C.P;float a=d.x*f.x+d.z*f.z,s=d.x*f.z-d.z*f.x;return a>=from&&a<=to&&Math.Abs(s)<=wide+a*spread&&Math.Abs(d.y)<12f;};
   List<RmMover> l=city.Close;for(int i=0;i<l.Count&&!hit;i++)hit=Patrol(l[i])&&!l[i].Fixed&&!RmHooks.Taken(l[i])&&In(l[i].P);for(int i=0;i<cops.Count&&!hit;i++)hit=cops[i].Quarry!=r&&In(cops[i].C.P);
   if(!hit)return;Strike(r);r.SendAt=Math.Min(r.SendAt,.5f);}
  // Two of our own cars touched (Bump): s how hard, n from b to a; their speeds are already those of after it.
  void Rub(Ride a,Ride b,float s,Vector3 n){if(suspect!=null&&me!=null&&me.Duty&&(a==me&&b==suspect||a==suspect&&b==me))suspect.Worn=RmDuty.Hurt(suspect.Worn,s);
   if(!Police||phase==Phase.Count||a.Cop==b.Cop)return;Ride u=a.Cop?a:b,q=a.Cop?b:a;if(q.Law.Caught||Home(q))return;Vector3 to=a.Cop?n:-n;
   float mq=q.C.S.Mass*(q.C.Ramming?6f:1f),mu=u.C.S.Mass*(u.C.Ramming?6f:1f),own=Vector3.Dot(q.C.V,to)+1.25f*s*mu/(mq+mu),t=Time.realtimeSinceStartup;
   if(own>2f&&s>4f&&t-q.StruckAt>1.5f){q.StruckAt=t;if(!q.Law.Chased){Strike(q);q.SendAt=1f;if(u.Quarry==null){u.Quarry=q;if(u.Hunter!=null)u.Hunter.Reset();}}else q.Law.Offence(6f,true,0f);}
   if(u.Quarry!=q||q.Law.Level<2||q.Rest>0f||u.Posted>0f||!q.C.Grounded||!u.C.Grounded)return;Vector3 d=u.C.P-q.C.P;float kick=RmBlame.Kick(Vector3.Dot(d,q.C.Forward),Vector3.Dot(d,q.C.Right),s*Math.Abs(Vector3.Dot(n,q.C.Right)),q.C.Speed,q.C.Drifting||q.C.Ramming);
   if(kick!=0f&&own<s*.7f){q.Rest=q.Law.Level>=4?5f:7f;q.C.YawRate=Mathf.Clamp(q.C.YawRate+kick,-2.6f,2.6f);q.C.Drifting=true;q.C.DriftTime=0f;}}

  // The city's patrols look about: each about four times a second, three a frame at most.
  void Notice(){if(phase==Phase.Count)return;List<RmMover> l=city.Close;if(l.Count==0)return;float t=Time.realtimeSinceStartup;int looks=3;
   if(notices.Count>300)notices.Clear();int from=lookFrom;
   for(int i=0;i<l.Count&&looks>0;i++){RmMover m=l[(from+i)%l.Count];if(!Patrol(m))continue;bool looked=false;
    for(int k=0;k<rides.Count;k++){Ride r=rides[k];if(r.Cop||r.Law.Caught||!r.C.Sane||(r.C.P-m.P).sqrMagnitude>(r==me?145f*145f:95f*95f))continue;int key=m.Id*2048+r.Slot;RmNotice n=Eyes(key);
     float dt=t-n.When;if(dt<.25f)continue;n.When=t;if(Home(r)||!Free(m.Id))continue;looked=true;
     if(r.Law.Chased){if(cops.Count<MostUnits&&Room(r,false)&&RmNotice.InView(m.P,m.Yaw,r.C.P)&&city.Sees(m.P+Vector3.up*1.25f,r.C.P+Vector3.up)){Enlist(m,r);lookFrom=0;return;}continue;}
     if(!Looks(key,m.P,m.Yaw,r,Math.Min(dt,.5f))||cops.Count>=MostUnits)continue;
     r.Law.Begin();Begun(r,"SPOTTED!");r.SendAt=2.5f;Enlist(m,r);lookFrom=0;return;}
    if(looked){looks--;lookFrom=(from+i+1)%l.Count;}}}

  // The racers far from the player pass patrols too: one of them a second, against the patrol nearest to it.
  float fadeAt;int farOf;
  void FarNotice(float dt){if((fadeAt-=dt)>0f||phase==Phase.Count)return;fadeAt=1f;if(cops.Count>=MostUnits)return;for(int k=0;k<rides.Count;k++){Ride r=rides[(farOf+k)%rides.Count];if(r==me||r.Cop||r.C.Speed<15f||(r.C.P-me.C.P).sqrMagnitude<140f*140f||!Open(r))continue;farOf=(farOf+k+1)%rides.Count;
    RmMover m=city.Nearest(r.C.P,85f,Free);if(m==null||!Looks(m.Id*2048+r.Slot,m.P,m.Yaw,r,.8f))return;r.Law.Begin();Begun(r,"SPOTTED!");r.SendAt=2.5f;Enlist(m,r);return;}}

  // ================================================================== who comes
  // One of the city's own patrols joins in from where it is.
  Ride Enlist(RmMover m,Ride quarry){Color paint=m.Info.m_color0;try{paint=m.Info.m_vehicleAI.GetColor(m.Id,ref VehicleManager.instance.m_vehicles.m_buffer[m.Id],InfoManager.InfoMode.None,InfoManager.SubInfoMode.Default);}catch(Exception){}
   if(!RmMath.Ok(m.P)||!RmMath.Ok(m.Yaw))return null;Ride r=Make(m.Info,paint,m.P+Vector3.up*.05f,m.Yaw,"Police",null,true);r.City=m.Id;cops.Add(r); /* (known to HandBack before the vehicle is held) */city.Take(m);
   r.C.V=RmMath.Ok(m.V)?Vector3.ClampMagnitude(m.V,40f):Vector3.zero;r.Well=m.P;r.WellYaw=m.Yaw;Arm(r,quarry,false);return r;}
  // (v27: a patrol is as fast as its model, whatever it is after. More is done to the cars that come for somebody the police want badly.)
  static void Ready(Ride r,Ride quarry,int level){if(RmMore.On(Mo.CopCars)){RmPatrol.Fit(r.C.S,level);return;}r.C.S.Top=Mathf.Max(r.C.S.Top,Mathf.Max(Stock(quarry.Info,false).Top*1.02f,quarry.C.S.Top*.97f));RmTune.Match(r.C.S,quarry.C.S,level);}
  void Arm(Ride r,Ride quarry,bool ahead){Ready(r,quarry,(int)Mathf.Clamp(quarry.Law.Heat,1f,5f));r.Ai=new RmDriver(r.C,rnd.Next()){Skill=.85f,Cop=true};r.Hunter=new CopMind(r.C,r.Ai,rnd.Next(),()=>graph,Street_){Lead=ahead};OfficerFor(r,quarry);r.Task=-1;r.Quarry=quarry;r.LookAt=.1f*(cops.Count%3);quarry.Sent++;}
  RmRoad Street_(ushort seg){return city==null?null:city.Road(seg);}
  Ride Conjure(Vector3 at,float yaw,Ride quarry,bool ahead){VehicleInfo info=PoliceCar(Math.Max(1,Math.Min(5,quarry.Law.Level)));Ride r=Make(info,Own(info),at+Vector3.up*.3f,yaw,"Police",null,true);cops.Add(r);r.Well=at;r.WellYaw=yaw;Arm(r,quarry,ahead);return r;}
  // Another unit for this racer: a patrol within 400 m, else a car that turns up where the player can't see it - two of
  // three of them further on, in the street it is likely to come down.
  readonly List<KeyValuePair<float,int>> spots=new List<KeyValuePair<float,int>>();readonly List<RmGraph.Edge> coming=new List<RmGraph.Edge>();
  // In a race they know where it is going: the streets to its next checkpoint.
  void Coming(Ride q){coming.Clear();int k=Runner(q);if(race==null||phase!=Phase.Race||k<0||k>=race.Who.Length)return;int to=race.Who[k].Done>=0f?-1:race.Next(k);
   if(to<0)return;int a=graph.Nearest(q.C.P+q.C.Forward*18f),z=graph.Nearest(race.E.Cp[to]);if(a>=0&&z>=0&&a!=z&&!graph.Way(a,z,coming))coming.Clear();}
  bool OnWay(int node){for(int i=0;i<coming.Count;i++)if(coming[i].To==node)return true;return false;}
  bool Send(Ride q){RmMover m=city.Nearest(q.C.P,400f,Free);if(m!=null)return Enlist(m,q)!=null;
   bool ahead=q.Sent%3!=2;if(ahead)Coming(q);else coming.Clear();int n=graph.Nearest(q.C.P);if(n<0)return false;graph.Spread(n,420f);Vector3 f=q.C.Speed>4f?q.C.V.normalized:q.C.Forward;spots.Clear();
   foreach(int k in graph.Reached){float d=graph.Dist(k);if(d<130f||d>420f||graph.Open(k)<2)continue;Vector3 g=graph.P[k]-q.C.P;if(g.sqrMagnitude<110f*110f)continue;float dot=Vector3.Dot(g.normalized,f);spots.Add(new KeyValuePair<float,int>((float)rnd.NextDouble()+(ahead?dot*2f:dot<.2f?.7f:0f)+(OnWay(k)?4f:0f)-Math.Max(0f,d-150f)*.008f,k));}
   spots.Sort((a,b)=>b.Key.CompareTo(a.Key));
   for(int i=0;i<spots.Count&&i<8;i++){Vector3 at=graph.P[spots[i].Value],p;float y;if(!city.Snap(at,70f,ahead?f:q.C.P-at,out p,out y)||!Unseen(p)||city.Nearest(p,7f,Any)!=null)continue;Ride r=Conjure(p,y,q,ahead);r.C.V=r.C.Forward*8f;return true;}
   return false;}
  static readonly Predicate<ushort> Any=id=>!RmHooks.Hidden[id];
  // Nobody would see a car appear there.
  bool Unseen(Vector3 p){Vector3 d=p-me.C.P;d.y=0f;float l=d.magnitude;if(l<95f)return false;foreach(Ride r in rides)if((r.C.P-p).sqrMagnitude<225f)return false;return l>320f||!InPicture(p);}

  // ---- a roadblock: cars across the street it is coming down, always with a way through ----
  // Where it is going to be, `ahead` metres on: the middle of the carriageway there, the way it runs, and from there to the kerb.
  RmPath blockPath;RmLine blockLine;float blockFrom;
  bool Going(Ride q){blockPath=null;blockLine=null;RmPilot p=q.Pilot;if(p!=null&&p.L!=null){blockLine=p.L;blockFrom=p.Along;return true;}
   if(q==me&&race!=null&&phase==Phase.Race&&race.Gate!=null&&raceLine!=null){float off,at=raceLine.Find(q.C.P,ref meHint,60,out off);Vector3 d=raceLine.Mid(at);if(Math.Abs(off)<14f&&Vector3.Dot(d,q.C.V)>0f){blockLine=raceLine;blockFrom=at;return true;}}
   blockPath=CopMind.Straight(graph,Street_,q.C,0f);if(blockPath==null)return false;int hint=0;float lat;blockFrom=blockPath.Find(q.C.P,ref hint,out lat);return true;}
  bool Ahead(float ahead,out Vector3 at,out Vector3 dir,out float kerb){float s=blockFrom+ahead;at=dir=Vector3.zero;kerb=0f;if(blockLine!=null){RmLine l=blockLine;if(s>l.Length-15f)return false;int i=l.Piece(s);dir=l.Mid(s);float lo=l.Get(l.Lo,s),hi=l.Get(l.Hi,s);at=Vector3.Lerp(l.C[i],l.C[i+1],Mathf.Clamp01((s-l.S[i])/Math.Max(.01f,l.S[i+1]-l.S[i])))+l.R[i]*((lo+hi)*.5f);kerb=(hi-lo)*.5f+RmLine.Car;}
   else{if(s>blockPath.Length-15f)return false;at=blockPath.At(s,out dir);dir.y=0f;kerb=blockPath.RoomAt(s)+1.2f;}
   if(!(dir.sqrMagnitude>.01f))return false;dir.Normalize();return RmMath.Ok(at);}
  bool Block(Ride q){int rest=0;for(int i=0;i<cops.Count;i++)if(cops[i].Quarry!=null&&cops[i].Quarry!=me)rest++;int free=MostUnits-cops.Count;if(q!=me)free=Math.Min(free,Math.Min(2,(me.Law.Chased?MostUnits-RmForce.KeepForMe:MostUnits-2)-rest));if(free<1||!Going(q))return false;float ahead=PursuitRules.BlockAhead(q.C.Speed);
   for(int k=0;k<5;k++){Vector3 at,dir;float kerb;if(!Ahead(ahead+k*14f,out at,out dir,out kerb))return false;int n=graph.Nearest(at);if(n<0||(graph.P[n]-at).sqrMagnitude<24f*24f||!Unseen(at))continue;
    List<float> slots=RmBlame.Slots(kerb,Math.Min(free,3),rnd.Next(4));if(slots.Count==0)continue;Vector3 right=new Vector3(dir.z,0f,-dir.x);if(city.Nearest(at,14f,Any)!=null)continue;
    float yaw=Mathf.Atan2(dir.x,dir.z);foreach(float x in slots){Ride r=Conjure(at+right*x,yaw+(x<0f?1f:-1f)*Mathf.PI*.5f,q,false);r.Posted=20f;}if(q==me||(at-me.C.P).sqrMagnitude<260f*260f)Popup("ROADBLOCK AHEAD",1.8f,new Color(1f,.75f,.3f));return true;}
   return false;}

  // ================================================================== at the wheel
  // A unit at the wheel - or a racer they have caught, who stays where it is (called from Mind, once a frame).
  RmInput CopDrive(Ride r,float dt){RmCar c=r.C;if(!r.Cop||r.Hunter==null||r.Posted>0f)return new RmInput{Brake=c.Speed>3f?.7f:0f,Hand=c.Speed<=3f};if(c.P.y<-250f){r.Gone=true;return new RmInput();}
   Ride q=r.Quarry;inWay.Clear();if((c.P-me.C.P).sqrMagnitude<170f*170f)inWay.AddRange(blocks);foreach(Ride o in rides)if(o!=r&&o!=q&&(o.C.P-c.P).sqrMagnitude<4900f)inWay.Add(new RmDriver.Block{Racer=true,P=o.C.P,V=o.C.V,Half=o.C.S.Size.x*.5f,Long=o.C.S.Size.z*.5f});
   if(q!=null&&!q.Law.Chased&&(q.C.P-c.P).sqrMagnitude<13f*13f)return new RmInput{Brake=c.Speed>1f?.8f:0f,Hand=c.Speed<=1f}; /* (they have it: they stand there) */
   RmInput i;if(q==null){c.TopScale=.6f;c.Scale=1f;i=r.Hunter.Idle(dt,inWay,13f);}
   else{RmWanted w=q.Law;float d=(q.C.P-c.P).magnitude;bool far=d>35f,known=w.Unseen<2.5f;if(RmMore.On(Mo.CopCars))c.TopScale=c.Scale=1f; /* (v27: nothing helps it along) */else{c.TopScale=far?1.04f+.02f*w.Level:1.02f;c.Scale=far?1.1f+.03f*w.Level:1.05f;}if(r.Hunter.Box&&d<60f&&!RmMore.On(Mo.CopCars)){c.TopScale=1.14f;c.Scale=1.2f;}if(r.Officer!=null){c.TopScale*=r.Officer.Top;c.Scale*=r.Officer.Pull;}
    i=r.Hunter.Think(dt,q.C,q.Trail,Math.Max(1,w.Level),known,known?q.C.P+q.C.V*Mathf.Clamp(d/60f,.8f,4f):Look_(r,q.SeenAt+Vector3.ClampMagnitude(q.SeenV*Math.Min(w.Unseen,6f),90f)),inWay);}
   // stuck for good: put back on its street where nobody sees it, otherwise it tries again; the third time it gives up
   if(r.Hunter.Lost){r.Hunter.Reset();Vector3 p;float y;if((c.P-me.C.P).sqrMagnitude>50f*50f&&!InPicture(c.P)&&city.Snap(c.P,60f,c.Forward,out p,out y)){c.Put(p+Vector3.up*.2f,y);c.V=c.Forward*6f;}else if(++r.Stuck>=HuntTries(r)){r.Quarry=null;r.IdleFor=0f;r.Stuck=0;}}
   return i;}

  // ---- the other racers with the police behind them (called from Mind, RacerModeRivals.cs) ----
  // Held up with a unit right there: that is how one is caught. It isn't put back on the road for a while.
  bool Cornered(Ride r){if(!r.Law.Chased||r.LostFor>10f)return false;if(r==suspect&&me.Duty&&(me.C.P-r.C.P).sqrMagnitude<1600f)return true;for(int i=0;i<cops.Count;i++)if(cops[i].Quarry==r&&(cops[i].C.P-r.C.P).sqrMagnitude<1600f)return true;return false;}
  // Chased, it goes for all it is worth, and a heavy car runs down what stands in its way.
  void Fleeing(Ride r,RmPilot p){RmCar c=r.C;p.Gain*=1.03f;c.TopScale*=1.03f;if(r==suspect)p.Limit=RmDuty.Pace(r.Worn);if(!p.UsePower||c.S.Power!=RmPower.Ram||c.PowerLeft>0f||c.Meter<RmCar.MeterNeeds||c.Speed<12f)return;
   for(int i=0;i<cops.Count;i++){Vector3 d=cops[i].C.P-c.P;float a=Vector3.Dot(d,c.Forward);if(a>2f&&a<20f&&Math.Abs(Vector3.Dot(d,c.Right))<2.4f&&Math.Abs(d.y)<3f){c.UsePower();return;}}}
  // Caught: it creeps to the kerb if it can, and stands.
  RmInput Pulled(Ride r){RmCar c=r.C;RmPilot p=r.Pilot;RmInput stop=new RmInput{Brake=c.Speed>1f&&!c.Reverse?1f:0f,Hand=c.Speed<=1f||c.Reverse};if(r.CaughtFor>3.5f||c.Speed>3.5f||c.Reverse||p==null||p.L==null)return stop;float side=RmHooks.Side,edge=p.L.Get(side>0f?p.L.Hi:p.L.Lo,p.Along);if((edge-p.Lat)*side<1f||Vector3.Dot(c.Forward,p.L.Mid(p.Along))<.8f)return stop;
   for(int i=0;i<rides.Count;i++){Ride o=rides[i];if(o==r)continue;Vector3 d=o.C.P-c.P;float a=Vector3.Dot(d,c.Forward),x=Vector3.Dot(d,c.Right)*side;if(a>-3f&&a<8f&&x>-1.6f&&x<4.5f)return stop;}return new RmInput{Throttle=c.Speed<2.2f?.35f:0f,Steer=side*.45f};}

  // ---- the borrowed patrol goes back to the city, from its lane, with a new way (called from Free: whatever ends a unit) ----
  void HandBack(Ride r){if(r.City==0)return;ushort id=r.City;r.City=0;
   try{Vector3 p=!r.Gone&&RmMath.Ok(r.C.P)&&r.Wet==0?r.C.P:r.Well;float y=!r.Gone&&RmMath.Ok(r.C.Yaw)?r.C.Yaw:r.WellYaw;Vector3 q;float z;if(city!=null&&city.Snap(p,60f,new Vector3(Mathf.Sin(y),0f,Mathf.Cos(y)),out q,out z)){p=q;y=z;}RmHooks.Move(id,p,RmMath.Axis(Vector3.up,y));}
   catch(Exception ex){Debug.LogWarning("[RaceLab] Racer mode, handing a patrol back: "+ex.Message);}finally{RmHooks.Let(id,true);}}
 }
}
