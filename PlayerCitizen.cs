using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using ICities;
using UnityEngine;
namespace CitiesStreetRacing {
 // v21: the player's own citizen and their home (user: "Find a way that allows the player to buy his own home and have a
 // custom cim character that acts like any other cim, but from time to time may go to join a race").
 // It is a real resident of the city: the game moves them, finds them work and sends them shopping. The mod only keeps them:
 // they do not grow old, fall ill, die, marry or move away, and when the game loses them all the same they are made again
 // from what is written down (CimRecord). Nothing of the mod's goes into the game's own data: without the mod they are
 // one resident with a name.
 // Everything in this file runs on the simulation thread unless it says so. The windows (PlayerLifeUi.cs) read `View`, a
 // copy that never changes, and ask for changes with SimulationManager.AddAction (which also runs while the game is paused).
 public sealed class CimView {
  public uint Id;public string Name="",Story="";public CitizenInfo Look;public bool Woman,Owned,Given,Invites,Alone,Out;public ushort Home,Car,AtB,ToB,Job;public int School;public Vector3 At,HomeAt,Mark;public float High,LowDays;public int Paid,Net,Races,Wins,Arrests,Won,Lost,HomeLevel,HomeWorth;public bool HomeHouse;public CimDoes Does; // Look: the model the game draws them with (its name: main thread only); Out: off to a race meet, or about to be
  public bool Low{get{return LowDays>0f;}}}
 public sealed class HomeOffer {public ushort Id;public Vector3 At;public bool House;public int Level,Price;public string Name,Where;} // (Name and Where: put in on the main thread)
 // What the simulation has to say to the main thread, which has the money and the words. (Net: what the save says of the money for homes, once this is done)
 struct CimTold {internal CimNews What;internal bool Drove;internal int Level,Others,Cost,Net;internal double Roll,Roll2;internal Vector3 At;internal string Place;internal CimDeal Deal;internal string Why;}
 enum CimDeal {None,Bought,NotBought,Sold,NotSold,Made,NotMade,Refused,Settle,Housed,Car}

 public sealed class PlayerSave:SerializableDataExtensionBase {
  const string Key="StreetRacing.Player.v1";
  public override void OnSaveData(){if(TwoCopies.Down)return;try{byte[] b=PlayerLife.Kept();if(b!=null)serializableDataManager.SaveData(Key,b);} /* (none: what the save had, even something that can't be read, stays as it is) */catch(Exception ex){Debug.LogError("[RaceLab] The player's citizen, saving: "+ex);}}
  public override void OnLoadData(){PlayerLife.Pending=null;if(Mp.Coming)return; /* (v35: the citizen in it is the host's) */try{PlayerLife.Pending=serializableDataManager.LoadData(Key);}catch(Exception ex){PlayerLife.Pending=null;Debug.LogError("[RaceLab] The player's citizen, loading: "+ex);}}
 }

 public sealed partial class PlayerLife:MonoBehaviour {
  public static volatile uint Id;               // the citizen (0: none): the one test every patch below makes first
  public static volatile CimView View;          // null: there is no citizen
  public static volatile HomeOffer[] Offers;    // homes to buy, made when the window asks for them
  internal static volatile byte[] Pending;
  static volatile VehicleInfo ride;             // the racer's car, when the game can drive it (main thread puts it there)
  static volatile ushort rideNow,parkedNow;static Color ridePaint; // ... the ones of it in the streets, and its paint
  static CimRecord rec;static bool gone,held,noRoom;static float ensureIn;static uint lastFrame;static int errors;
  static readonly Queue<CimTold> told=new Queue<CimTold>(); // (under its own lock)
  static void Tell(CimTold t){lock(told){if(told.Count<40)told.Enqueue(t);}}
  static double Roll{get{return SimulationManager.instance.m_randomizer.Int32(100000u)/100000.0;}}

  // ---- in and out of a city ----
  public static void Restore(){ // after the city's own data
   byte[] b=Pending;Pending=null;trip=null;goCar=0;gone=held=noRoom=false;ensureIn=0f;lastFrame=SimulationManager.instance.m_currentFrameIndex;
   try{rec=CimRecord.Read(b);if(b!=null&&rec==null)Debug.LogWarning("[RaceLab] The player's citizen could not be read from this save");
    Tell(new CimTold{Deal=CimDeal.Settle,Net=rec!=null?rec.Net:0,Level=rec!=null&&rec.Owned?1:0}); /* (before anything else changes it) */if(rec!=null){if(!Same(rec.Citizen))rec.Citizen=0;Id=rec.Citizen;Ensure();}Look();}
   catch(Exception ex){Debug.LogError("[RaceLab] The player's citizen: "+ex);}}
  public static void Unload(){ // main thread, before the city goes
   try{CimAuto.Clear();Id=0;ride=null;rideNow=parkedNow=0;rec=null;trip=null;View=null;StartUnload();Offers=null;Pending=null;lock(told)told.Clear();RacerMode.PlayerName="You";if(RacerMode.Career!=null){RacerMode.Career.Set("cim.home",null);RacerMode.Career.Set("cim.look",null);}lookOf=null;lookName=null;}catch(Exception ex){Debug.LogWarning("[RaceLab] The player's citizen: "+ex.Message);}}
  internal static byte[] Kept(){return rec!=null?rec.Write():null;}

  // ---- twice a second (asked for by Update) ----
  static volatile bool stepping;static readonly Action step=Step;
  static void Step(){try{uint f=SimulationManager.instance.m_currentFrameIndex;float dt=Mathf.Min((f-lastFrame)/60f,30f);lastFrame=f; /* (the city's own seconds: none while it is paused) */
    if(rec!=null){ensureIn-=dt;if(ensureIn<=0f||gone){ensureIn=4f;Ensure();}if(rec.LowLeft>0f){rec.LowLeft=Mathf.Max(0f,rec.LowLeft-dt);if(rec.LowLeft<=0f||Now>=rec.LowTill){rec.LowLeft=0f;rec.LowTill=0;}}
     if(Alive(rec.Citizen)){bool h=CitizenManager.instance.m_citizens.m_buffer[rec.Citizen].Arrested;if(h&&!held)Arrest(2,Spot());held=h;}Trip(dt);GoStep(dt);}
    Look();}
   catch(Exception ex){if(errors++<5)Debug.LogWarning("[RaceLab] The player's citizen: "+ex);}finally{stepping=false;}}
  static long Now{get{return SimulationManager.instance.m_currentGameTime.Ticks;}}

  // Is that still our citizen? (A save played without the mod: the number may have gone to somebody else.)
  static bool Alive(uint id){if(id==0||id>=CitizenManager.instance.m_citizens.m_size)return false;ref Citizen c=ref CitizenManager.instance.m_citizens.m_buffer[id];return (c.m_flags&(Citizen.Flags.Created|Citizen.Flags.Dead|Citizen.Flags.Tourist|Citizen.Flags.DummyTraffic))==Citizen.Flags.Created;}
  static bool Same(uint id){return Alive(id)&&(CitizenManager.instance.m_citizens.m_buffer[id].m_flags&Citizen.Flags.CustomName)!=0&&(Citizen.GetGender(id)==Citizen.Gender.Female)==rec.Woman;}
  const Building.Flags Bad=Building.Flags.Created|Building.Flags.Deleted|Building.Flags.Abandoned|Building.Flags.Collapsed|Building.Flags.BurnedDown;
  internal static bool Home(ushort b){if(b==0||b>=BuildingManager.instance.m_buildings.m_buffer.Length)return false;ref Building d=ref BuildingManager.instance.m_buildings.m_buffer[b];if((d.m_flags&Bad)!=Building.Flags.Created)return false;BuildingInfo i=d.Info;return i!=null&&i.m_buildingAI is ResidentialBuildingAI;}

  // The citizen is there, has a home, and lives in it: put right whatever is not.
  static void Ensure(){
   if(gone||!Alive(rec.Citizen)){rec.Citizen=0;Id=0;gone=false;trip=null;}
   BuildingManager bm=BuildingManager.instance;bool stands=Home(rec.Home);if(stands){Vector3 p=bm.m_buildings.m_buffer[rec.Home].m_position;bool lives=Alive(rec.Citizen)&&CitizenManager.instance.m_citizens.m_buffer[rec.Citizen].m_homeBuilding==rec.Home;stands=CimRules.Stands(p,rec.HomeAt,lives);if(stands)rec.HomeAt=p;} /* (a house that was moved is still theirs; the game takes everybody out of one that is pulled down) */
   if(!stands){bool had=rec.Home!=0;Vector3 was=rec.HomeAt;int back=rec.Owned?CimRules.Insurance(rec.Paid):0;rec.Net-=back;rec.Owned=rec.Kept=rec.Given=false;rec.Paid=0;rec.Home=0;rec.HomeInfo="";
    bool full;ushort room=Lucky(0,out full);if(had&&room!=0)Tell(new CimTold{What=CimNews.Homeless,Cost=back,Net=rec.Net,At=was});else if(room==0&&!noRoom){noRoom=true;Tell(new CimTold{What=CimNews.NoRoom,Cost=back,Net=rec.Net,At=was});}
    if(room==0)return; /* (CimStep holds a citizen with nowhere to live as they are, until there is a room) */noRoom=false;Moved(room);rec.Owned=rec.Given=true;Hold(room);} /* (v22: another house, given) */
   if(rec.Citizen==0&&!Make()){if(rec.Owned||HasPlace(rec.Home))return;ushort room=Room(rec.HomeAt);if(room==0||room==rec.Home)return;Moved(room);if(!Make())return;} /* (a rented room that others have taken: another one) */
   uint id=rec.Citizen;ref Citizen c=ref CitizenManager.instance.m_citizens.m_buffer[id];
   if(c.m_homeBuilding!=rec.Home&&!Return(id)&&!rec.Owned){ushort room=Room(rec.HomeAt);if(room!=0&&Settle(id,room,false))Moved(room);}
   if((c.m_flags&Citizen.Flags.Student)!=0&&c.CurrentLocation==Citizen.Location.Home)c.SetWorkplace(id,0,0u); /* (a save from before CimOffer kept them out of university: lessons end with growing older, so they would never end) */
   // the name: what the player calls them in the game's own panel counts too
   string n=(c.m_flags&Citizen.Flags.CustomName)!=0?CimRules.Clean(InstanceManager.instance.GetName(new InstanceID{Citizen=id})):"";if(n.Length>0)rec.Name=n;else Name(id);
   ref Building h=ref bm.m_buildings.m_buffer[rec.Home];rec.HomeInfo=h.Info.name;if(!rec.Owned)GiveHome(true,0); /* (v22: who had a rented room gets a house; once) */else h.m_majorProblemTimer=0; /* (somebody looks after it: it is not left to fall down) */}
  static void Moved(ushort b){ref Building d=ref BuildingManager.instance.m_buildings.m_buffer[b];rec.Home=b;rec.HomeAt=d.m_position;rec.HomeInfo=d.Info.name;}
  static void Name(uint id){CitizenManager.instance.m_citizens.m_buffer[id].m_flags|=Citizen.Flags.CustomName;InstanceManager.instance.SetName(new InstanceID{Citizen=id},rec.Name);}
  // A grown-up with some schooling, to live where the record says.
  static bool Make(){CitizenManager cm=CitizenManager.instance;SimulationManager sm=SimulationManager.instance;uint id;if(!cm.CreateCitizen(out id,110,sm.m_randomizer.Int32(256u),ref sm.m_randomizer,rec.Woman?Citizen.Gender.Female:Citizen.Gender.Male))return false;
   ref Citizen c=ref cm.m_citizens.m_buffer[id];c.m_flags|=Citizen.Flags.Education1|Citizen.Flags.Education2;c.m_health=90;c.m_wellbeing=80;if(!Return(id)){cm.ReleaseCitizen(id);return false;}
   rec.Citizen=id;Name(id);Id=id;gone=false;return true;}
  // Back into the home on record, while they were away others may have filled it: a rented room is lost then, in a house of their own there is always a place.
  static bool Return(uint id){return Settle(id,rec.Home,false)||rec.Owned&&Settle(id,rec.Home,true);}
  static bool HasPlace(ushort b){return Home(b)&&BuildingManager.instance.m_buildings.m_buffer[b].GetNotFullCitizenUnit(CitizenUnit.Flags.Home)!=0;}
  // Into the building: an empty flat, else one with room in it, else (clear: it was bought) the first one, whose people move out.
  static bool Settle(uint id,ushort b,bool clear){if(!Home(b))return false;CitizenManager cm=CitizenManager.instance;ref Building d=ref BuildingManager.instance.m_buildings.m_buffer[b];uint unit=d.GetEmptyCitizenUnit(CitizenUnit.Flags.Home);
   if(unit==0&&clear){unit=First(ref d);if(unit!=0)for(int i=0;i<5;i++){uint who=cm.m_units.m_buffer[unit].GetCitizen(i);if(who!=0&&who!=id)cm.m_citizens.m_buffer[who].SetHome(who,0,0u);}} /* (those with work find another home, the others leave: the game sees to that) */
   if(unit==0)unit=d.GetNotFullCitizenUnit(CitizenUnit.Flags.Home);if(unit==0)return false;
   ref Citizen c=ref cm.m_citizens.m_buffer[id];c.SetHome(id,0,unit);c.m_flags&=~Citizen.Flags.MovingIn;return c.m_homeBuilding==b;}
  static uint First(ref Building d){uint u=d.m_citizenUnits;int guard=0;while(u!=0&&guard++<524288){ref CitizenUnit cu=ref CitizenManager.instance.m_units.m_buffer[u];if((cu.m_flags&CitizenUnit.Flags.Home)!=0)return u;u=cu.m_nextUnit;}return 0u;}
  // The nearest home with an empty flat (else with a place in one).
  static ushort Room(Vector3 near){Building[] all=BuildingManager.instance.m_buildings.m_buffer;ushort best=0,some=0;float bd=1e18f,sd=1e18f;
   for(int i=1;i<all.Length;i++){if((all[i].m_flags&Bad)!=Building.Flags.Created||(all[i].m_flags&Building.Flags.Evacuating)!=0||!Home((ushort)i))continue;Vector3 v=all[i].m_position-near;float d=v.x*v.x+v.z*v.z;if(d<bd&&all[i].GetEmptyCitizenUnit(CitizenUnit.Flags.Home)!=0){bd=d;best=(ushort)i;}else if(best==0&&d<sd&&all[i].GetNotFullCitizenUnit(CitizenUnit.Flags.Home)!=0){sd=d;some=(ushort)i;}}
   return best!=0?best:some;}

  // ---- what the player asks for (each one a job of its own; the answer comes back through Tell) ----
  // A new citizen, in a house the city gives them (v22; it was a rented room). b: a home somebody pointed at (0: any).
  static void Create(string name,bool woman,ushort b){if(rec!=null)return;bool full;ushort room=Home(b)?b:Lucky(0,out full); /* (full: one family makes room, as when a home is bought) */if(room==0){Tell(new CimTold{Deal=CimDeal.NotMade,Why=NoHouses});return;}
   rec=new CimRecord{Name=name,Woman=woman,Owned=true,Given=true};Moved(room);if(!Make()){rec=null;Id=0;Tell(new CimTold{Deal=CimDeal.NotMade,Why="The city has no place for one more citizen."});return;}Hold(room);Look();Tell(new CimTold{Deal=CimDeal.Made});}
  // cost: what the player has paid for it by now (less what their old home brought); price: what it is worth to them later.
  static void MoveIn(ushort b,int price,int cost){string why=null;if(rec==null||rec.Citizen==0||!Alive(rec.Citizen))why="Your citizen is not in the city.";else if(!Home(b))why="That house is gone.";else if(b==rec.Home&&rec.Owned)why="That is your home already.";else if(!Settle(rec.Citizen,b,true))why="There is no room in that house.";
   if(why!=null){Tell(new CimTold{Deal=CimDeal.NotBought,Cost=cost,Why=why});return;}
   Let();Moved(b);rec.Owned=true;rec.Given=false;rec.Paid=price;rec.Net+=cost;Hold(b);
   Go(rec.Citizen,b);Look();Tell(new CimTold{Deal=CimDeal.Bought,Cost=cost,Net=rec.Net});}
  // It keeps the look it was bought for (asked of the game, as the player can on its panel).
  static void Hold(ushort b){ref Building d=ref BuildingManager.instance.m_buildings.m_buffer[b];bool can;if(!d.Info.m_buildingAI.IsHistorical(b,ref d,out can)&&can){d.Info.m_buildingAI.SetHistorical(b,ref d,true);rec.Kept=true;}}
  // The old home is the game's again.
  static void Let(){if(rec.Owned&&rec.Kept&&Home(rec.Home)){ref Building o=ref BuildingManager.instance.m_buildings.m_buffer[rec.Home];o.Info.m_buildingAI.SetHistorical(rec.Home,ref o,false);}rec.Kept=false;}
  // Sold: they get a house from the city again (none to be had: they stay on as a tenant until there is one).
  static void Sell(int money){if(rec==null||!rec.Owned||rec.Given||!Home(rec.Home)){Tell(new CimTold{Deal=CimDeal.NotSold});return;}Let();rec.Owned=false;rec.Paid=0;rec.Net-=money;GiveHome(false,rec.Home);Look();Tell(new CimTold{Deal=CimDeal.Sold,Cost=money,Net=rec.Net});}
  static void Call(string name){if(rec==null||name.Length==0)return;rec.Name=name;if(Alive(rec.Citizen)){Name(rec.Citizen);Profile p=League.Get(rec.Citizen,0);if(p!=null)p.Name=name;}Look();}
  // Somebody else to look at: how a citizen looks goes by their number, so it takes a new one. The old one goes without being missed.
  static void Looks(bool woman){if(rec==null)return;if(trip!=null){Tell(new CimTold{Deal=CimDeal.Refused,Why=rec.Name+" is off to a race meet. Try again when they are back."});return;}uint old=rec.Citizen;bool was=rec.Woman;Id=0;rec.Woman=woman;rec.Citizen=0;if(Alive(old))CitizenManager.instance.ReleaseCitizen(old);if(!Make()){rec.Woman=was;gone=true;}Look();}
  static void Choose(bool invites,bool alone){if(rec==null)return;rec.Invites=invites;rec.Alone=alone;Look();}
  // To a building, as on any trip of their own. A visit where the place takes visitors; elsewhere they look in and go home.
  static bool Go(uint id,ushort b){if(!Alive(id)||b==0)return false;ref Citizen c=ref CitizenManager.instance.m_citizens.m_buffer[id];if(c.Arrested||c.Sick)return false;CitizenInfo info=c.GetCitizenInfo(id);ResidentAI ai=info!=null?info.m_citizenAI as ResidentAI:null;if(ai==null)return false;
   if(c.m_instance==0&&(c.m_vehicle!=0||c.GetBuildingByLocation()==0))return false;if(!ai.StartMoving(id,ref c,0,b))return false;if(b!=c.m_homeBuilding&&b!=c.m_workBuilding)c.SetVisitplace(id,b,0u);return true;}
  internal static void Visit(ushort b){if(rec!=null&&trip==null&&Alive(rec.Citizen)&&CitizenManager.instance.m_citizens.m_buffer[rec.Citizen].m_instance==0)Go(rec.Citizen,b);} // (only when they are not on the way somewhere)
  // Homes that can be bought: some thirty, from the cheapest to the dearest, all with an empty flat.
  static void Find(){List<HomeOffer> l=new List<HomeOffer>();Building[] all=BuildingManager.instance.m_buildings.m_buffer;ref ColossalFramework.Math.Randomizer rnd=ref SimulationManager.instance.m_randomizer;int seen=0;
   for(int i=1;i<all.Length;i++){if((all[i].m_flags&Bad)!=Building.Flags.Created||(all[i].m_flags&Building.Flags.Evacuating)!=0||!Home((ushort)i)||rec!=null&&rec.Home==i&&rec.Owned||all[i].GetEmptyCitizenUnit(CitizenUnit.Flags.Home)==0)continue;
    int at=l.Count;if(++seen>400){at=rnd.Int32((uint)seen);if(at>=400)continue;}HomeOffer o=Offer((ushort)i);if(at==l.Count)l.Add(o);else l[at]=o;} /* (400 of them picked evenly out of all) */
   l.Sort((a,b)=>a.Price!=b.Price?a.Price.CompareTo(b.Price):a.Id.CompareTo(b.Id));Offers=CimRules.Spread(l,30).ToArray();}
  // (either thread: it only reads)
  internal static HomeOffer Offer(ushort b){ref Building d=ref BuildingManager.instance.m_buildings.m_buffer[b];bool house=d.Info.m_class!=null&&d.Info.m_class.isResidentialLowAny;int land;ImmaterialResourceManager.instance.CheckLocalResource(ImmaterialResourceManager.Resource.LandValue,d.m_position,out land);return new HomeOffer{Id=b,At=d.m_position,House=house,Level=d.m_level,Price=CimRules.Price(house,d.m_level,land)};}

  // ---- where they are and what they do, for the windows ----
  static Vector3 Spot(){CitizenManager cm=CitizenManager.instance;ref Citizen c=ref cm.m_citizens.m_buffer[rec.Citizen];if(c.m_vehicle!=0)return VehicleManager.instance.m_vehicles.m_buffer[c.m_vehicle].GetLastFramePosition();if(c.m_instance!=0)return cm.m_instances.m_buffer[c.m_instance].GetLastFramePosition();ushort b=c.GetBuildingByLocation();return b!=0?BuildingManager.instance.m_buildings.m_buffer[b].m_position:rec.HomeAt;}
  static void Look(){if(rec==null){Ready=false;View=null;rideNow=parkedNow=0;return;}bool can=rec.Owned&&Home(rec.Home)&&Alive(rec.Citizen);
   CimView v=new CimView{Id=rec.Citizen,Name=rec.Name,Story=rec.Story,Woman=rec.Woman,Owned=rec.Owned,Given=rec.Given,Invites=rec.Invites,Alone=rec.Alone,Home=rec.Home,HomeAt=rec.HomeAt,Mark=rec.HomeAt,At=rec.HomeAt,Paid=rec.Paid,Net=rec.Net,Races=rec.Races,Wins=rec.Wins,Arrests=rec.Arrests,Won=rec.Won,Lost=rec.Lost,Out=trip!=null,Does=CimDoes.NoHome,High=12f};
   if(rec.LowLeft>0f&&rec.LowTill>Now)v.LowDays=Mathf.Max(1f,(float)((rec.LowTill-Now)/(double)TimeSpan.TicksPerDay));
   if(Home(rec.Home)){ref Building d=ref BuildingManager.instance.m_buildings.m_buffer[rec.Home];HomeOffer o=Offer(rec.Home);v.HomeHouse=o.House;v.HomeLevel=o.Level;v.HomeWorth=o.Price;Vector3 f=new Vector3(-Mathf.Sin(d.m_angle),0f,Mathf.Cos(d.m_angle));v.Mark=d.m_position+f*(d.Length*4f+4f);if(d.Info.m_generatedInfo!=null)v.High=Mathf.Clamp(d.Info.m_generatedInfo.m_size.y,4f,120f);}
   if(Alive(rec.Citizen)&&rec.Home!=0){CitizenManager cm=CitizenManager.instance;ref Citizen c=ref cm.m_citizens.m_buffer[rec.Citizen];v.At=Spot();v.Look=c.GetCitizenInfo(rec.Citizen);v.Car=c.m_vehicle;v.Job=(c.m_flags&Citizen.Flags.Student)==0?c.m_workBuilding:(ushort)0;v.School=(int)c.EducationLevel;v.Does=CimDoes.Other;VehicleInfo i=c.m_vehicle!=0?VehicleManager.instance.m_vehicles.m_buffer[c.m_vehicle].Info:null;bool own=i!=null&&i.m_vehicleAI is PassengerCarAI;
    if(c.m_instance!=0){ref CitizenInstance p=ref cm.m_instances.m_buffer[c.m_instance];if((p.m_flags&CitizenInstance.Flags.TargetIsNode)==0)v.ToB=p.m_targetBuilding;}
    if(c.Arrested)v.Does=CimDoes.Held;else if(own&&Street.IsRacer(c.m_vehicle))v.Does=CimDoes.Racing;else if(trip!=null&&trip.Stage>0)v.Does=trip.Stage==1||trip.Stage==2&&!Meetups.IsMeetCar(trip.Car)?CimDoes.ToMeet:CimDoes.AtMeet;
    else if(c.m_vehicle!=0)v.Does=own?CimDoes.Drive:CimDoes.Ride;else if(c.m_instance!=0)v.Does=CimDoes.Walk;else{v.AtB=c.GetBuildingByLocation();v.Does=c.CurrentLocation==Citizen.Location.Home?CimDoes.Home:c.CurrentLocation==Citizen.Location.Work?CimDoes.Work:c.CurrentLocation==Citizen.Location.Visit?CimDoes.Visit:CimDoes.Other;}
    rideNow=own?c.m_vehicle:(ushort)0;parkedNow=c.m_parkedVehicle;}
   else{rideNow=parkedNow=0;}
   if(RacerMode.Out&&v.Does==CimDoes.Home)v.Does=CimDoes.You; /* (v22: CimStep keeps them in while the player drives as them) */View=v;Ready=can;}

  // ---- the patches: every one asks for this one citizen first ----
  public static void Install(Harmony h){ // main thread, a city is loaded
   Type u=typeof(uint),c=typeof(Citizen).MakeByRefType(),r=typeof(ResidentAI),i=typeof(CitizenInstance).MakeByRefType();
   On(h,r,"UpdateAge","CimFalse",false,u,c);On(h,r,"UpdateHealth","CimFalse",false,u,c);On(h,r,"Die","CimNever",false,u,c);On(h,r,"TryFindPartner","CimNever",false,u,c);On(h,r,"TryMoveAwayFromHome","CimNever",false,u,c);On(h,r,"TryMoveFamily","CimNever",false,u,c,typeof(int));
   On(h,r,"StartTransfer","CimOffer",false,u,c,typeof(TransferManager.TransferReason),typeof(TransferManager.TransferOffer));On(h,r,"MoveFamily","CimFamily",false,u,typeof(CitizenUnit).MakeByRefType(),typeof(ushort));On(h,r,"SimulationStep","CimStep",false,u,c);
   On(h,r,"GetVehicleInfo","CimCar",true,typeof(ushort),i,typeof(bool),typeof(VehicleInfo).MakeByRefType());On(h,typeof(CitizenManager),"ReleaseCitizen","CimGone",false,u);
   On(h,typeof(PassengerCarAI),"GetColor","CimPaint",true,typeof(ushort),typeof(Vehicle).MakeByRefType(),typeof(InfoManager.InfoMode),typeof(InfoManager.SubInfoMode));On(h,typeof(PassengerCarAI),"GetColor","CimPaintParked",true,typeof(ushort),typeof(VehicleParked).MakeByRefType(),typeof(InfoManager.InfoMode),typeof(InfoManager.SubInfoMode));}
  // One that is not there (another version of the game) is left out: the citizen is then looked after by Ensure alone.
  static void On(Harmony h,Type type,string game,string mine,bool after,params Type[] sig){try{MethodInfo m=type.GetMethod(game,BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic|BindingFlags.DeclaredOnly,null,sig,null);if(m==null){Debug.LogWarning("[RaceLab] The player's citizen: "+type.Name+"."+game+" not found");return;}
    HarmonyMethod p=new HarmonyMethod(typeof(PlayerLife).GetMethod(mine)){priority=Priority.First};if(after)h.Patch(m,postfix:p);else h.Patch(m,prefix:p);}catch(Exception ex){Debug.LogWarning("[RaceLab] The player's citizen: "+type.Name+"."+game+": "+ex.Message);}}
  public static bool CimFalse(uint __0,ref bool __result){if(__0!=Id||__0==0)return true;__result=false;return false;}
  public static bool CimNever(uint __0){return __0!=Id||__0==0;}
  // Offers of another home or a partner, and a place at university (they would never leave it: that takes growing older); work, shops and visits go through.
  public static bool CimOffer(uint __0,TransferManager.TransferReason __2){return __0!=Id||__0==0||!Moves(__2)&&__2!=TransferManager.TransferReason.Student3;}
  internal static bool Moves(TransferManager.TransferReason r){switch(r){case TransferManager.TransferReason.Single0:case TransferManager.TransferReason.Single1:case TransferManager.TransferReason.Single2:case TransferManager.TransferReason.Single3:case TransferManager.TransferReason.Single0B:case TransferManager.TransferReason.Single1B:case TransferManager.TransferReason.Single2B:case TransferManager.TransferReason.Single3B:
     case TransferManager.TransferReason.Family0:case TransferManager.TransferReason.Family1:case TransferManager.TransferReason.Family2:case TransferManager.TransferReason.Family3:case TransferManager.TransferReason.PartnerYoung:case TransferManager.TransferReason.PartnerAdult:case TransferManager.TransferReason.LeaveCity0:case TransferManager.TransferReason.LeaveCity1:case TransferManager.TransferReason.LeaveCity2:return true;}return false;}
  // A family that shares the flat stays when it would take our citizen along.
  public static bool CimFamily(ref CitizenUnit __1){uint id=Id;return id==0||!__1.ContainsCitizen(id);}
  // Their own step: well, never a criminal by chance, out of the police's hands once those have let go.
  public static bool CimStep(uint __0,ref Citizen __1){if(__0!=Id||__0==0)return true;try{__1.m_health=90;__1.m_wellbeing=80;
    if(__1.m_vehicle==0){if(__1.Sick)__1.Sick=false;if(__1.Arrested)__1.Arrested=false;if(__1.Criminal&&__1.CurrentLocation!=Citizen.Location.Moving)__1.Criminal=false;}
    if(__1.m_homeBuilding==0)return false; /* (nowhere to live: the game would send them away; Ensure finds them a room) */
    return !(RacerMode.Out&&__1.CurrentLocation==Citizen.Location.Home&&__1.m_instance==0);} /* (out driving with the player: they do not leave the house as well) */
   catch(Exception){return true;}}
  // Their own car is the racer's, wherever the game would have them take a car or walk to one.
  public static void CimCar(ref CitizenInstance __1,ref VehicleInfo __result){uint id=Id;if(id==0||__1.m_citizen!=id)return;VehicleInfo v=ride;if(v!=null)__result=v;}
  public static void CimGone(uint __0){if(__0==Id&&__0!=0){gone=true;Id=0;}}
  public static void CimPaint(ushort __0,InfoManager.InfoMode __2,ref Color __result){if(__0==rideNow&&__0!=0&&__2==InfoManager.InfoMode.None&&ride!=null)__result=ridePaint;}
  public static void CimPaintParked(ushort __0,InfoManager.InfoMode __2,ref Color __result){if(__0==parkedNow&&__0!=0&&__2==InfoManager.InfoMode.None&&ride!=null)__result=ridePaint;}
 }
}
