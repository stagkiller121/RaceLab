using System;
using ColossalFramework.UI;
using UnityEngine;
namespace CitiesStreetRacing {
 // v22: who the player is, before anything else (user: "when you start the game you should first have a cim with a random
 // house that already stands, and only then race; or choose somebody who lives in the city already"). A window of a few
 // steps, the house the city gives them, and the button on the game's own panels of a person or their car.
 public enum StartStep {Who,New,Pick,Home,Go}
 // The first minutes: what is still missing before the player can race. No Unity objects: VerifyV22Life.cs.
 public static class CimStart {
  // page: what they pressed last (Who, New or Pick). home: it has a house of its own; seen: they have looked at the house and gone on.
  public static StartStep At(StartStep page,bool cim,bool home,bool seen){if(page==StartStep.Pick)return page;if(!cim)return page==StartStep.New?page:StartStep.Who;return !home||!seen?StartStep.Home:StartStep.Go;} /* (Pick also with a citizen: somebody else is to take over) */
  // Null: they can race. Else what to do first.
  public static string Why(bool cim,bool home,string name){return !cim?"FIRST MAKE OR CHOOSE YOUR CITIZEN IN THE CITY":home?null:(string.IsNullOrEmpty(name)?"YOUR CITIZEN":name.ToUpperInvariant())+" NEEDS A HOME FIRST: BUILD SOME HOUSES";}
  // Can this one be the player's? Null: yes.
  public static string Not(bool there,bool tourist,bool dead,bool arrested,int age){return !there||dead?"They are not in the city any more.":tourist?"They are only visiting. Choose somebody who lives here.":age<45?"They are too young to drive.":arrested?"The police have them right now. Choose somebody else.":null;}
 }
 // One home drawn by lot out of all that stand, in one pass: a house with an empty flat, else any building with one, else any home at all (one family moves out).
 public sealed class HomeDraw {
  readonly int[] n=new int[3];readonly ushort[] got=new ushort[3];
  public static int Rank(bool house,bool empty){return !empty?2:house?0:1;}
  public uint Seen(int rank){return (uint)++n[rank];} // how many of these by now: the roll is from 0 to one less than this
  public void Put(int rank,ushort id,int roll){if(roll==0)got[rank]=id;}
  public ushort Best(out bool full){full=false;for(int r=0;r<3;r++)if(n[r]>0){full=r==2;return got[r];}return 0;}
 }

 public sealed partial class PlayerLife {
  public static volatile bool Ready; // there is a citizen with a home of their own (the simulation puts it there; any thread may ask)
  internal const string NoHouses="There are no homes in this city yet. Build some houses first.";
  // Main thread. no: why not, for the driving screen.
  public static bool CanRace(out string no){if(Mp.Guest){no="";return true;} /* (v35: whoever is a citizen of the host's city, it isn't the guest) */CimView v=View;no=CimStart.Why(v!=null,Ready,v!=null?v.Name:null)??"";return no.Length==0;}
  internal static void DriveAnyway(){justDrive=true;} /* (v34: a saved chase of somebody who drove for now: ChaseKept.cs) */
  public static bool MayEnter(){return View!=null||justDrive;} // (justDrive: the player said so, for this city)
  internal static void Begin(){Begin(0);}
  static bool justDrive,startUp,startSeen,noHomes;static StartStep startPage;static ushort startAt;static int others;static float homesAt;static UiWindow startWindow,pickWindow;static Action startBody,pickBody;
  // at: a house somebody pointed at.
  static void Begin(ushort at){if(!Street.Active||RacerMode.On)return;startUp=true;startSeen=false;startPage=at!=0?StartStep.New:StartStep.Who;startAt=at;others=0;homesAt=-9f;StreetControls.Open=false;open=false;}
  static void StartUnload(){Ready=false;justDrive=startUp=startSeen=false;startPage=StartStep.Who;startAt=0;GoUnload();LifeUnload();}
  void StartGone(){FollowGone();foreach(PickOn p in picks){if(p.B!=null)Destroy(p.B.gameObject);p.B=null;p.P=null;}startUp=false;startWindow=pickWindow=null;}

  // ---- the window ----
  void StartCard(){if(!startUp)return;StartStep at=CimStart.At(startPage,View!=null,Ready,startSeen);
   if(at==StartStep.Pick){if(pickWindow==null){float k=Mathf.Max(.5f,Screen.height/1080f);pickWindow=new UiWindow(984363,"Choose your racer",new Rect(Screen.width/k*.5f-230f,90f,460f,190f),0f,400f,170f){Icon=Ic.People};}if(pickBody==null)pickBody=PickBody;if(!pickWindow.Draw(pickBody))PickEnd();return;}
   if(startWindow==null)startWindow=new UiWindow(984362,"Your racer",new Rect(420f,210f,500f,430f),0f,430f,330f){Icon=Ic.People};if(startBody==null)startBody=StartBody;if(!startWindow.Draw(startBody)){startUp=false;GUIUtility.keyboardControl=0;}}
  static void PickEnd(){startPage=StartStep.Who;if(View!=null)startUp=false;} // (with a citizen already: everything stays as it was)
  void PickBody(){GUILayout.Label(busy?"One moment...":"Click a person or a car in the city, then press \"Make this my racer\" on its panel.",Ui.Body);GUILayout.Space(Ui.Px(6));if(Ui.Button(Ic.Close,"Cancel",Ui.Ghost,32f))PickEnd();}
  void StartBody(){if(Event.current.type==EventType.Layout){Facts();if(Time.unscaledTime>homesAt){homesAt=Time.unscaledTime+2f;noHomes=!Ready&&!AnyHome();}startDraw=CimStart.At(startPage,seen!=null,Ready,startSeen);startNone=noHomes;}
   switch(startDraw){
    case StartStep.Who:Ui.BeginCard("Who are you in this city?",Ic.People);if(startNone){GUILayout.Label("There are no homes in this city yet. Build some houses, then come back.",Ui.Body);GUILayout.Space(Ui.Px(8));JustDrive();Ui.EndCard();return;}
     GUILayout.Label("You race as one of its people. Make somebody new, or choose somebody who lives here. They get a house of their own, and it costs nothing.",Ui.Body);GUILayout.Space(Ui.Px(8));
     if(Ui.Button(Ic.Plus,"Make somebody new",Ui.Primary,42f))startPage=StartStep.New;if(Ui.Button(Ic.People,"Choose somebody in the city",null,42f))startPage=StartStep.Pick;Ui.Hint("You need a citizen with a home to race. To look around first, just drive.");JustDrive();Ui.EndCard();return;
    case StartStep.New:Ui.BeginCard("Somebody new",Ic.People);Naming();string n=CimRules.Clean(newName);GUI.enabled=n.Length>0&&!busy;if(Ui.Button(Ic.Check,"That's me",Ui.Primary,42f)){busy=true;bool f=woman;ushort at=startAt;GUIUtility.keyboardControl=0;SimulationManager.instance.AddAction(delegate{Create(n,f,at);});}GUI.enabled=true;
     if(Ui.Button(Ic.Left,"Back",Ui.Ghost,30f)){startPage=StartStep.Who;startAt=0;GUIUtility.keyboardControl=0;}Ui.EndCard();return;
    case StartStep.Home:if(seen==null)return;Ui.BeginCard(seen.Name+" lives here now",Ic.Home);if(!Ready){GUILayout.Label(startNone?"There is no house for "+seen.Name+" yet. Build some houses, then come back.":"Looking for a house...",Ui.Body);GUILayout.Space(Ui.Px(8));JustDrive();Ui.EndCard();return;}
     GUILayout.Label(homeName,Ui.H2);GUILayout.Label((seen.HomeHouse?"House":"Flat")+", level "+(seen.HomeLevel+1),Ui.Small);GUILayout.Space(Ui.Px(8));if(Ui.Button(Ic.Check,"This one is fine",Ui.Primary,42f)){startSeen=true;startPage=StartStep.Who;}
     GUILayout.BeginHorizontal();GUI.enabled=!busy&&others<5&&seen.Given;if(Ui.Button(Ic.Refresh,"Another house",null,34f)){busy=true;others++;SimulationManager.instance.AddAction(OtherHouse);}GUI.enabled=true;if(Ui.Button(Ic.Camera,"Show me",null,34f))todo=ShowHome;GUILayout.EndHorizontal();
     Ui.Hint(seen.Given?"The city gives them this house. It cannot be sold, but you can buy a better one later with money from races.":"The home you bought stays yours.");Ui.EndCard();return;
    default:if(seen==null)return;Ui.BeginCard("Ready, "+seen.Name,Ic.Wheel);GUILayout.Label("Stop at the green flare at your home to change cars. Races start at the other flares in the streets.",Ui.Body);GUILayout.Space(Ui.Px(8));if(Ui.Button(Ic.Wheel,"Start driving",Ui.Primary,42f))todo=()=>{startUp=false;DriveHome();};if(Ui.Button(Ic.Close,"Later",Ui.Ghost,32f))startUp=false;Ui.Hint(Plat.Keys("The button at the top of the screen or Ctrl+Shift+D starts it any time."));Ui.EndCard();return;}}
  StartStep startDraw;bool startNone;
  void JustDrive(){if(Ui.Button(Ic.Wheel,"Just drive for now",Ui.Ghost,34f)){justDrive=true;startUp=false;todo=RacerMode.Toggle;}}
  // The name and what they are, for the windows that make one.
  void Naming(){if(newName==null)newName=(woman?CimRules.Women:CimRules.Men)[suggest];GUILayout.Label("Name",Ui.Bold);newName=Ui.Field(newName,"Their name",CimRules.NameMost);if(Ui.Button(Ic.Refresh,"Another name",null,30f,true)){suggest=(suggest+1)%CimRules.Men.Length;newName=(woman?CimRules.Women:CimRules.Men)[suggest];GUIUtility.keyboardControl=0;}GUILayout.Space(Ui.Px(6));
   int s=Ui.Pills(woman?1:0,Sexes);if(s!=(woman?1:0)){woman=s==1;if(Array.IndexOf(woman?CimRules.Men:CimRules.Women,newName)>=0)newName=(woman?CimRules.Women:CimRules.Men)[suggest];}GUILayout.Space(Ui.Px(8));}
  // Does any home stand? (It only reads; asked every two seconds while the window is open and there is none for them.)
  static bool AnyHome(){int n=BuildingManager.instance.m_buildings.m_buffer.Length;for(int i=1;i<n;i++)if(Home((ushort)i))return true;return false;}
  // After the simulation has answered.
  static void StartHeard(CimTold t){bool ok=string.IsNullOrEmpty(t.Why);if(t.Deal==CimDeal.Made){startPage=StartStep.Who;startSeen=false;startAt=0;}
   if(startUp){if(!ok)Say(t.Why,Ui.Warn);else todo=ShowHome;return;}
   CimView v=View;Say(!ok?t.Why:v==null?"Your citizen has moved in.":t.Deal==CimDeal.Made?v.Name+" has moved in.":v.Name+" has a house now: "+Called(v.Home)+", "+StreetNews.PlaceAt(v.HomeAt)+". It is your base in racer mode.",ok?Ui.Good:Ui.Warn);}

  // ---- "Make this my racer" on the game's own panels ---- (as the garage's button: GaragePrefab.cs)
  sealed class PickOn {internal UIButton B;internal WorldInfoPanel P;internal float Next;internal Func<WorldInfoPanel> Find;internal Action Hide;}
  readonly PickOn[] picks={new PickOn{Find=()=>UIView.library.Get<CitizenWorldInfoPanel>(typeof(CitizenWorldInfoPanel).Name),Hide=()=>WorldInfoPanel.Hide<CitizenWorldInfoPanel>()},new PickOn{Find=()=>UIView.library.Get<CitizenVehicleWorldInfoPanel>(typeof(CitizenVehicleWorldInfoPanel).Name),Hide=()=>WorldInfoPanel.Hide<CitizenVehicleWorldInfoPanel>()}};
  void Picks(){for(int i=0;i<picks.Length;i++)PickButton(picks[i]);}
  void PickButton(PickOn p){if(p.B==null){if(Time.unscaledTime<p.Next)return;p.Next=Time.unscaledTime+1f;p.P=p.Find();if(p.P==null||p.P.component==null)return;UIButton b=p.P.component.AddUIComponent<UIButton>();p.B=b;b.name="RaceLabPick";b.text="Make this my racer";b.size=new Vector2(190f,32f);b.textScale=.9f;
     b.normalBgSprite="ButtonMenu";b.hoveredBgSprite="ButtonMenuHovered";b.pressedBgSprite="ButtonMenuPressed";b.disabledBgSprite="ButtonMenuDisabled";b.eventClick+=(k,e)=>{e.Use();uint id=Whose(WorldInfoPanel.GetCurrentInstanceID());if(id!=0)PickThis(id,p.Hide);};b.isVisible=false;}
   bool on=p.P.component.isVisible&&!RacerMode.On&&startUp&&startPage==StartStep.Pick&&Resident(Whose(WorldInfoPanel.GetCurrentInstanceID()));if(p.B.isVisible!=on)p.B.isVisible=on;if(!on)return;
   UIView v=UIView.GetAView();UIComponent c=p.P.component;bool low=v!=null&&c.absolutePosition.y+c.height+p.B.height+8f>v.fixedHeight;p.B.relativePosition=new Vector3(c.width-p.B.width-14f,c.clipChildren?c.height-p.B.height-6f:low?-p.B.height-4f:c.height+4f);}
  static void PickThis(uint id,Action hide){if(busy)return;string n=null;try{n=CimRules.Clean(CitizenManager.instance.GetCitizenName(id));}catch(Exception){}if(string.IsNullOrEmpty(n))n=CimRules.Men[0];hide();busy=true;if(!startUp){Begin(0);startPage=StartStep.Pick;}SimulationManager.instance.AddAction(delegate{Adopt(id,n);});}
  // Whose panel it is: the person themselves, or whoever drives or owns the car (0: nobody's).
  static uint Whose(InstanceID i){if(i.Citizen!=0)return i.Citizen;if(i.CitizenInstance!=0)return CitizenManager.instance.m_instances.m_buffer[i.CitizenInstance].m_citizen;VehicleManager vm=VehicleManager.instance;if(i.ParkedVehicle!=0)return vm.m_parkedVehicles.m_buffer[i.ParkedVehicle].m_ownerCitizen;
   if(i.Vehicle==0)return 0u;ushort v=vm.m_vehicles.m_buffer[i.Vehicle].GetFirstVehicle(i.Vehicle);VehicleInfo f=v!=0?vm.m_vehicles.m_buffer[v].Info:null;return f!=null&&f.m_vehicleAI!=null?f.m_vehicleAI.GetOwnerID(v,ref vm.m_vehicles.m_buffer[v]).Citizen:0u;}
  static bool Resident(uint id){return id!=0&&Alive(id)&&CitizenManager.instance.m_citizens.m_buffer[id].GetCitizenInfo(id)!=null;}

  // ================================================================== the simulation's side
  // One of the homes that stand, by lot, but not `but`. full: somebody has to move out for them. 0: there is none.
  static ushort Lucky(ushort but,out bool full){Building[] all=BuildingManager.instance.m_buildings.m_buffer;HomeDraw d=new HomeDraw();ref ColossalFramework.Math.Randomizer rnd=ref SimulationManager.instance.m_randomizer;
   for(int i=1;i<all.Length;i++){if((all[i].m_flags&Bad)!=Building.Flags.Created||(all[i].m_flags&Building.Flags.Evacuating)!=0||i==but||!Home((ushort)i))continue;bool empty=all[i].GetEmptyCitizenUnit(CitizenUnit.Flags.Home)!=0;if(!empty&&First(ref all[i])==0)continue;ItemClass c=all[i].Info.m_class;int rank=HomeDraw.Rank(c!=null&&c.isResidentialLowAny,empty);d.Put(rank,(ushort)i,rnd.Int32(d.Seen(rank)));}
   return d.Best(out full);}
  // A house of their own from the city: it cost nothing and brings nothing. say: tell the player (it was not the player who asked).
  static bool GiveHome(bool say,ushort but){if(rec==null||!Alive(rec.Citizen))return false;bool full;ushort b=Lucky(but,out full);if(b==0)return false;uint id=rec.Citizen;bool lives=b==rec.Home&&CitizenManager.instance.m_citizens.m_buffer[id].m_homeBuilding==b;if(!lives&&!Settle(id,b,full))return false;
   Let();Moved(b);rec.Owned=rec.Given=true;rec.Paid=0;noRoom=false;Hold(b);if(say){Look();Tell(new CimTold{Deal=CimDeal.Housed});}return true;}
  static void OtherHouse(){bool ok=rec!=null&&rec.Given&&GiveHome(false,rec.Home);if(ok)Go(rec.Citizen,rec.Home);Look();Tell(new CimTold{Deal=CimDeal.Housed,Why=ok?null:"This is the only home there is."});}
  // Somebody who lives here becomes the player's. Who it was before goes on living in the city; house, record and money are the player's and stay.
  static void Adopt(uint id,string name){string why;if(id==0||id>=CitizenManager.instance.m_citizens.m_size)why=CimStart.Not(false,false,false,false,0);else{ref Citizen q=ref CitizenManager.instance.m_citizens.m_buffer[id];why=trip!=null?rec.Name+" is off to a race meet. Try again when they are back.":rec!=null&&rec.Citizen==id?"That is your racer already.":CimStart.Not((q.m_flags&Citizen.Flags.Created)!=0&&(q.m_flags&Citizen.Flags.DummyTraffic)==0,(q.m_flags&Citizen.Flags.Tourist)!=0,q.Dead,q.Arrested,q.Age);}
   if(why!=null){Tell(new CimTold{Deal=CimDeal.NotMade,Why=why});return;}
   CimRecord was=rec;rec=was!=null?was.Copy():new CimRecord();rec.Citizen=id;rec.Name=name;rec.Woman=Citizen.GetGender(id)==Citizen.Gender.Female;Id=id;gone=held=false;goCar=0;Name(id);
   ref Citizen c=ref CitizenManager.instance.m_citizens.m_buffer[id];if((c.m_flags&Citizen.Flags.Student)!=0&&c.CurrentLocation==Citizen.Location.Home)c.SetWorkplace(id,0,0u);
   if(!(rec.Owned&&Home(rec.Home)&&Settle(id,rec.Home,true)))GiveHome(false,0);Look();Tell(new CimTold{Deal=CimDeal.Made});}
 }
}
