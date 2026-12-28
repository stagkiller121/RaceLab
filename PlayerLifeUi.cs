using System;
using System.Collections.Generic;
using ColossalFramework.UI;
using UnityEngine;
namespace CitiesStreetRacing {
 // v21: the player's citizen, what the player sees of them (all on Unity's main thread): a window, "Buy this home" on the
 // game's own panel of a house, the sign over their home, short messages. The citizen: PlayerCitizen.cs; race meets: PlayerMeet.cs.
 public sealed partial class PlayerLife {
  static PlayerLife me;static bool open;static int uiErrors;static Action todo; // todo: run at the next Update (never from inside a window)
  float stepAt,slowAt;
  void Awake(){me=this;open=false;todo=null;busy=false;asking=0;notes.Clear();window=askWindow=null;signFor=null;ask=new CimAsk(180f);want=0;page=0;}
  void OnDestroy(){if(me==this)me=null;open=false;todo=null;notes.Clear();if(buy!=null)Destroy(buy.gameObject);buy=null;StartGone();}
  void Update(){if(!Street.Active)return;try{float now=Time.unscaledTime;
    if(now>=stepAt&&!stepping){stepAt=now+(RacerMode.On?1f:.5f);stepping=true;SimulationManager.instance.AddAction(step);}
    Hear();if(now>=slowAt){slowAt=now+1f;Slow();}WearStep();FollowStep();Button();Picks();Asking(Time.unscaledDeltaTime);if(todo!=null){Action a=todo;todo=null;a();}}
   catch(Exception ex){if(uiErrors++<5)Debug.LogWarning("[RaceLab] The player's citizen: "+ex);}}
  // Once a second: the car they drive, the name in the race lists, where the police (and the garage light) find their home, how they look on a motorcycle.
  static CitizenInfo lookOf;static string lookName;
  void Slow(){CimView v=View;LifeSlow(v);if(!RacerMode.Out){VehicleInfo c=v!=null?RacerMode.TheCar():null;bool ok=c!=null&&c.m_vehicleAI is PassengerCarAI&&c.m_vehicleType==VehicleInfo.VehicleType.Car;if(ok)ridePaint=RacerMode.Shop.For(c.name).Paint(RacerMode.Factory(c),0f);ride=ok?c:null;}
   RacerMode.PlayerName=v!=null&&v.Name.Length>0?v.Name:"You";RacerMode.ReadCareer();RmCareer k=RacerMode.Career;if(k==null)return; /* (read first: the notes in the file are of the last city) */bool own=v!=null&&v.Owned&&v.Home!=0;string h=own?CimRules.Place(v.Mark):null;if(k.Get("cim.home",null)!=h)k.Set("cim.home",h);
   if(v==null){lookOf=null;lookName=null;}else if(v.Look!=null&&!ReferenceEquals(v.Look,lookOf)){lookOf=v.Look;lookName=v.Look.name;} /* (being made again just now: they look as before) */if(k.Get("cim.look",null)!=lookName)k.Set("cim.look",lookName);}

  // ---- money ---- (the racer's own, the same in every city; what homes in this one have cost is noted beside it)
  static bool busy;
  static string City(){SimulationMetaData m=SimulationManager.instance.m_metaData;return CimRules.Key(m!=null?m.m_gameInstanceIdentifier:null);}
  static void Note(int by){string k=City();if(k==null)return;RacerMode.ReadCareer();RacerMode.Career.Add(k,by);RacerMode.SaveCareer();}
  static void Give(int n){RacerMode.ReadShop();if(n>0)RacerMode.Shop.Cash=Math.Min(RmGarage.MostCash,RacerMode.Shop.Cash+n);RacerMode.SaveShop();}
  // The note and the save put right with each other, as far as the money goes. net: what the save says. What changed hands; d: what should have.
  static int Square(int net,out int d){d=0;string k=City();if(k==null)return 0;RacerMode.ReadCareer();RacerMode.ReadShop();string noted=RacerMode.Career.Get(k,"");if(noted.Length==0&&net==0)return 0;d=CimRules.Settle(noted,net);int by=CimRules.Square(d,RacerMode.Shop.Cash);RacerMode.Career.Set(k,net+d-by);
   if(by>0)Give(by);else if(by<0){RacerMode.Shop.Cash+=by;RacerMode.SaveShop();}if(by!=0||noted.Length==0)RacerMode.SaveCareer();return by;}
  // After a deal: what is still owed for homes here goes off first (else one that was never paid for could be sold for money).
  static void Owed(int net){int d,by=Square(net,out d);if(by<0)Say(CimRules.Money(by)+" went to what you still owed for homes in this city.",Ui.Warn);}
  static int Worth(CimView v){return v.Owned?CimRules.Sale(v.Paid,v.HomeWorth):0;}
  static void Buy(HomeOffer o){CimView v=View;if(v==null||busy)return;RacerMode.ReadShop();RmGarage s=RacerMode.Shop;int price=s.Free?0:o.Price,cost=price-Worth(v); /* (with everything free the old one still brings what it is worth) */
   if(cost>0){if(!s.Spend(cost)){Ui.Toast("Not enough money",Ui.Bad);return;}RacerMode.SaveShop();}else Give(-cost);
   busy=true;ushort b=o.Id;SimulationManager.instance.AddAction(delegate{MoveIn(b,price,cost);});}

  // What the simulation had to say.
  static void Hear(){for(int n=0;n<8;n++){CimTold t;lock(told){if(told.Count==0)return;t=told.Dequeue();}if(t.Deal!=CimDeal.None)Dealt(t);else News(t);}}
  static void Dealt(CimTold t){switch(t.Deal){
    case CimDeal.Made:case CimDeal.Housed:busy=false;StartHeard(t);break;
    case CimDeal.NotMade:busy=false;Say(t.Why,Ui.Warn);break;
    case CimDeal.Bought:busy=false;if(t.Cost!=0)Note(t.Cost);asking=0;page=0;Offers=null;Say("The home is yours. Save the city to keep it.",Ui.Good);Owed(t.Net);break;
    case CimDeal.NotBought:busy=false;if(t.Cost>0)Give(t.Cost);else if(t.Cost<0){RacerMode.Shop.Cash=Math.Max(0,RacerMode.Shop.Cash+t.Cost);RacerMode.SaveShop();}Say(t.Why+" Your money is back.",Ui.Warn);break;
    case CimDeal.Sold:busy=false;Give(t.Cost);if(t.Cost!=0)Note(-t.Cost);Say("Sold for "+CimRules.Money(t.Cost)+". They moved to a small house.",Ui.Good);Owed(t.Net);break;
    case CimDeal.NotSold:busy=false;break;
    case CimDeal.Refused:Say(t.Why,Ui.Warn);break;case CimDeal.Car:GoHeard(t);break;
    case CimDeal.Settle:{int d,by=Square(t.Net,out d);if(by>0)Say("This save does not have the home you bought. "+CimRules.Money(by)+" came back to you.",Ui.Warn);
      else if(by<0)Say((t.Level>0?"The home in this save was paid for again: ":"The homes bought and sold in this save were paid for again: ")+CimRules.Money(by)+".",Ui.Warn);if(by>d)Say("You still owe "+CimRules.Money(by-d)+" for "+(t.Level>0?"the home":"homes")+" in this save. It goes off when you load it again or sell.",Ui.Warn);break;}}}

  // ---- short messages ---- (one after the other, while the city is seen)
  sealed class CimLine {internal Ic Icon;internal string Text;internal Color C;internal float Left=9f;internal float High=-1f;}
  static readonly List<CimLine> notes=new List<CimLine>();
  internal static void Say(string t,Color c,Ic icon=Ic.Home){if(string.IsNullOrEmpty(t))return;if(notes.Count>=6)notes.RemoveAt(0);notes.Add(new CimLine{Icon=icon,Text=t,C=c});}
  static void Lines(){if(notes.Count==0)return;CimLine l=notes[0];l.Left-=Mathf.Min(Time.unscaledDeltaTime,.1f);if(l.Left<=0f){notes.RemoveAt(0);return;}float k=Hud.K,w=380f*k;if(l.High<0f)l.High=Hud.High(l.Text,16f,w-54f*k);float h=l.High+28f*k;Rect r=new Rect(Screen.width-w-24f*k,Screen.height*.22f,w,h);Color was=GUI.color;float a=Mathf.Clamp01(Mathf.Min(l.Left*2f,(9f-l.Left)*5f));GUI.color=new Color(1f,1f,1f,a);
   Hud.Panel(r,l.C);Ui.Icon(new Rect(r.x+14f*k,r.y+(h-20f*k)*.5f,20f*k,20f*k),l.Icon,l.C);Hud.Block(new Rect(r.x+44f*k,r.y+14f*k,w-54f*k,l.High),l.Text,16f,Color.white);GUI.color=was;}

  // ---- over the city ----
  static string signFor,sign;
  void OnGUI(){if(!Street.Active||RacerMode.On)return;try{if(Event.current.type==EventType.Repaint){Sign();Lines();}AskCard();StartCard();if(open){if(window==null)window=new UiWindow(984361,"Your citizen",new Rect(330,130,560,720),0f,440f,360f){Icon=Ic.Home};if(body==null)body=Body;if(!window.Draw(body)){open=false;asking=0;}}}
   catch(Exception ex){if(uiErrors++<5)Debug.LogWarning("[RaceLab] The player's citizen: "+ex);}}
  static void Sign(){CimView v=View;Camera cam=Camera.main;if(v==null||v.Home==0||cam==null||InfoManager.instance.CurrentMode!=InfoManager.InfoMode.None)return;Vector2 at;float a;if(!Hud.Spot(cam,v.HomeAt+Vector3.up*(v.High+7f),1600f,out at,out a))return;if(signFor!=v.Name){signFor=v.Name;sign=v.Name+"'s home";}Hud.Tag(at,Ic.Home,sign,v.Owned?Ui.Gold:Ui.Info,a);}

  // ---- "Buy this home" on the game's own panel of a house ---- (as the garage's button: GaragePrefab.cs)
  UIButton buy;ZonedBuildingWorldInfoPanel panel;float buyNext;ushort buyFor;float buyAt;
  void Button(){if(buy==null){if(Time.unscaledTime<buyNext)return;buyNext=Time.unscaledTime+1f;panel=UIView.library.Get<ZonedBuildingWorldInfoPanel>(typeof(ZonedBuildingWorldInfoPanel).Name);if(panel==null||panel.component==null)return;buy=panel.component.AddUIComponent<UIButton>();buy.name="RaceLabBuyHome";buy.size=new Vector2(250f,32f);buy.textScale=.9f;
     buy.normalBgSprite="ButtonMenu";buy.hoveredBgSprite="ButtonMenuHovered";buy.pressedBgSprite="ButtonMenuPressed";buy.disabledBgSprite="ButtonMenuDisabled";buy.eventClick+=(k,e)=>{e.Use();ushort id=WorldInfoPanel.GetCurrentInstanceID().Building;if(!Home(id))return;WorldInfoPanel.Hide<ZonedBuildingWorldInfoPanel>();CimView v=View;if(v==null){Begin(id);return;}asking=v!=null&&v.Home==id&&v.Owned?(ushort)0:id;page=0;open=true;};buy.isVisible=false;}
   if(!panel.component.isVisible){if(buy.isVisible)buy.isVisible=false;buyFor=0;return;}ushort b=WorldInfoPanel.GetCurrentInstanceID().Building;bool home=Home(b);if(buy.isVisible!=home)buy.isVisible=home;if(!home)return;
   if(b!=buyFor||Time.unscaledTime>buyAt){buyFor=b;buyAt=Time.unscaledTime+1f;CimView v=View;buy.text=v==null?"Make a citizen of your own here":v.Home==b&&v.Owned?v.Name+"'s home":"Buy this home - "+CimRules.Money(Offer(b).Price);}
   UIView view=UIView.GetAView();bool low=view!=null&&panel.component.absolutePosition.y+panel.component.height+buy.height+8f>view.fixedHeight;buy.relativePosition=new Vector3(panel.component.width-buy.width-14f,panel.component.clipChildren?panel.component.height-buy.height-6f:low?-buy.height-4f:panel.component.height+4f);}

  // ---- the window ----
  public static void Open(){if(View==null){Begin();return;}open=true;asking=0;page=0;}
  internal static string Label{get{CimView v=View;return v==null?"Your own citizen":v.Name;}} // (the button on the racer mode page)
  static UiWindow window;static Action body;static ushort asking;static int page;Vector2 scroll;string typed="",newName;bool woman;int suggest;float factsAt;
  CimView seen;int cash;string where="",homeName="",does="",lowLine="";HomeOffer[] offers;HomeOffer offer;CimView factsOf;bool free;
  void Facts(){seen=View;offers=Offers;RacerMode.ReadShop();cash=RacerMode.Shop.Cash;free=RacerMode.Shop.Free;offer=asking!=0&&Home(asking)?Offer(asking):null;if(asking!=0&&offer==null)asking=0;if(seen==null)return;float now=Time.unscaledTime;if(factsOf!=null&&factsOf.Id==seen.Id&&factsOf.Home==seen.Home&&factsOf.Does==seen.Does&&now<factsAt&&factsAt-now<2f)return;factsAt=now+1f;factsOf=seen;
   does=CimRules.Doing(seen.Does,Called(seen.AtB),seen.ToB!=0&&seen.ToB==seen.Home?"home":Called(seen.ToB));where=StreetNews.PlaceAt(seen.At);homeName=seen.Home!=0?Called(seen.Home)+", "+StreetNews.PlaceAt(seen.HomeAt):"No home yet";int d=Mathf.CeilToInt(seen.LowDays);lowLine=d>0?"Lying low after the arrest: no race meets for "+d+(d==1?" more day.":" more days."):"";}
  static string Called(ushort b){if(b==0||b>=BuildingManager.instance.m_buildings.m_buffer.Length||(BuildingManager.instance.m_buildings.m_buffer[b].m_flags&Building.Flags.Created)==0)return "";try{return BuildingManager.instance.GetBuildingName(b,InstanceID.Empty)??"";}catch(Exception){return "";}}
  void Body(){if(Event.current.type==EventType.Layout||factsOf==null&&View!=null)Facts();float w=window.Inner;scroll=Ui.BeginScroll(scroll);if(seen==null)NewOne(w);else if(offer!=null)Question(w);else if(page==1)Homes(w);else Life(w);Ui.EndScroll();}
  void NewOne(float w){
   Ui.BeginCard("A citizen of your own",Ic.People);GUILayout.Label("They live in this city like anybody else: they work, shop and go out. From time to time they want to go to a race meet, and you can drive for them.",Ui.Body);GUILayout.Space(Ui.Px(6));
   Naming();
   string n=CimRules.Clean(newName);GUI.enabled=n.Length>0&&!busy;if(Ui.Button(Ic.Home,"Move in",Ui.Primary,42f)){busy=true;bool f=woman;ushort at=asking;asking=0;SimulationManager.instance.AddAction(delegate{Create(n,f,at);});}GUI.enabled=true;
   Ui.Hint(asking!=0?"They live in the house you picked. It costs you nothing. You can buy a better home later with money from races.":"The city gives them a house, which costs you nothing. You can buy them a better home later with money from races.");Ui.EndCard();}
  static readonly string[] Sexes={"Man","Woman"},Pages={"Life","Homes for sale"};
  void Life(float w){CimView v=seen;Tabs();
   Ui.BeginCard(v.Name,Ic.People);GUILayout.Label(does,Ui.H2);GUILayout.Label("Somewhere "+where,Ui.Small);if(lowLine.Length>0)GUILayout.Label(lowLine,Ui.Body);GUILayout.Space(Ui.Px(4));
   GUILayout.BeginHorizontal();if(Ui.Button(Ic.Eye,"Follow",null,34f))todo=Follow;if(Ui.Button(Ic.Wheel,"Call to the car",Ui.Primary,34f))todo=Drive;GUILayout.EndHorizontal();Ui.Hint("Call to the car: you drive, starting where they are now.");Ui.EndCard();
   Ui.BeginCard("Home",Ic.Home);GUILayout.Label(homeName,Ui.Body);GUILayout.Label(v.Home==0?"":v.Given?"The city gave them this house. It cannot be sold.":v.Owned?"Bought for "+CimRules.Money(v.Paid)+". It would bring "+CimRules.Money(Worth(v))+" now.":"A rented room. It costs you nothing.",Ui.Small);
   GUILayout.BeginHorizontal();if(v.Home!=0&&Ui.Button(Ic.Camera,"Show me",null,32f))todo=ShowHome;if(v.Owned){if(Ui.Button(Ic.Car,"Drive from here",null,32f))todo=DriveHome;if(!v.Given&&!busy&&Ui.Sure("Sell",height:32f,icon:Ic.Cash)){busy=true;int m=Worth(v);SimulationManager.instance.AddAction(delegate{Sell(m);});}}if((!v.Owned||v.Given)&&Ui.Button(Ic.Cash,v.Given?"Buy a better one":"Buy a home",null,32f))Shopping();GUILayout.EndHorizontal();
   Ui.Hint(v.Owned?"In racer mode a green flare marks it. Stop there to change cars and work on them. Parts at the car shops cost you less, 3 percent for each level of a home you bought.":"A home of your own is a base in racer mode: stop there to change cars and work on them.");Ui.EndCard();
   Ui.BeginCard("Money and races",Ic.Trophy);float third=(w-Ui.Px(40))/3f;GUILayout.BeginHorizontal();Ui.Stat(free?"No limit":GarageBench.Money(cash),"YOUR MONEY",Ui.Gold,third);Ui.Stat(v.Races==0?"-":v.Wins+" of "+v.Races,"MEET RACES WON",Ui.AccentHot,third);Ui.Stat(Hud.Num(v.Arrests),"ARRESTS",v.Arrests>0?Ui.Bad:Ui.Quiet,third);GUILayout.EndHorizontal();if(v.Story.Length>0)GUILayout.Label(v.Story,Ui.Body);Ui.EndCard();
   CimAuto.Card(v);
   if(!CimAuto.On){Ui.BeginCard("Race meets",Ic.Flag);bool a=Ui.Switch(v.Invites,"Ask me when they want to go to a race meet"),b=Ui.Switch(v.Alone,"They may go to one without me","They can win or lose some of your money there, or be arrested.");if(a!=v.Invites||b!=v.Alone)SimulationManager.instance.AddAction(delegate{Choose(a,b);});Ui.EndCard();}
   if(Ui.Fold("Name and looks",Ic.Pencil)){Ui.BeginCard();GUILayout.BeginHorizontal();typed=Ui.Field(typed,v.Name,CimRules.NameMost);string n=CimRules.Clean(typed);GUI.enabled=n.Length>0&&n!=v.Name;if(Ui.Button(Ic.Check,"Rename",null,32f,true)){typed="";GUIUtility.keyboardControl=0;SimulationManager.instance.AddAction(delegate{Call(n);});}GUI.enabled=true;GUILayout.EndHorizontal();
    GUILayout.BeginHorizontal();bool f=v.Woman;GUI.enabled=!v.Out;if(Ui.Button(Ic.Refresh,"Other looks",null,32f))SimulationManager.instance.AddAction(delegate{Looks(f);});if(Ui.Button(Ic.People,v.Woman?"Make them a man":"Make them a woman",null,32f))SimulationManager.instance.AddAction(delegate{Looks(!f);});GUI.enabled=true;GUILayout.EndHorizontal();Ui.Hint(v.Out?"Not while they are off to a race meet. Wait until they are back.":"The game has a number of people to choose from. Each click picks another one. They have to find a new job after it.");if(!v.Out&&Ui.Button(Ic.People,"Be somebody else",null,32f)){Begin(0);startPage=StartStep.Pick;}Ui.Hint("Be somebody else: choose another person of the city as your racer. The house, the cars and the money stay yours.");Ui.EndCard();}}
  void Tabs(){int p=Ui.Pills(page,Pages);if(p!=page){page=p;scroll=Vector2.zero;if(p==1&&Offers==null)Shopping();}}
  static void Shopping(){page=1;Offers=null;SimulationManager.instance.AddAction(Find);}
  void Homes(float w){Tabs();Ui.BeginCard("Homes for sale",Ic.Home,free?null:GarageBench.Money(cash));if(offers==null)Ui.Hint("Looking around the city...");else if(offers.Length==0)Ui.Empty(Ic.Home,"No free homes","Every home in the city is full. Build some more, or click a house and buy that one: the people in it move out.");
   else for(int i=0;i<offers.Length;i++){HomeOffer o=offers[i];if(o.Name==null){o.Name=Called(o.Id);o.Where=StreetNews.PlaceAt(o.At);}GUILayout.BeginHorizontal(Ui.Chip);GUILayout.BeginVertical();GUILayout.Label(o.Name,Ui.Bold);GUILayout.Label((o.House?"House ":"Flat ")+o.Where+", level "+(o.Level+1),Ui.Small);GUILayout.EndVertical();GUILayout.FlexibleSpace();GUILayout.Label(CimRules.Money(o.Price),Ui.Bold,GUILayout.ExpandWidth(false));if(Ui.IconButton(Ic.Eye,"Show me")){Vector3 at=o.At;todo=()=>Fly(at);}if(Ui.Button(Ic.None,"Buy",null,30f,true)){asking=o.Id;scroll=Vector2.zero;}GUILayout.EndHorizontal();}
   GUILayout.BeginHorizontal();if(Ui.Button(Ic.Refresh,"Look again",null,30f,true))Shopping();GUILayout.EndHorizontal();Ui.Hint("You can also click any house in the city and buy it there.");Ui.EndCard();}
  void Question(float w){HomeOffer o=offer;CimView v=seen;int back=Worth(v),cost=(free?0:o.Price)-back;if(offerName!=o.Id){offerName=o.Id;offerText=Called(o.Id)+", "+StreetNews.PlaceAt(o.At);}
   Ui.BeginCard("Buy this home?",Ic.Home);GUILayout.Label(offerText,Ui.H2);GUILayout.Label((o.House?"A house":"A flat")+", level "+(o.Level+1)+".",Ui.Small);GUILayout.Space(Ui.Px(4));
   GUILayout.Label("Price: "+(free?"nothing (everything is free)":CimRules.Money(o.Price)),Ui.Body);if(back>0)GUILayout.Label("Your old home brings "+CimRules.Money(back)+".",Ui.Body);GUILayout.Label(cost>0?"You pay "+CimRules.Money(cost)+" of your "+CimRules.Money(cash)+".":cost<0?"You get "+CimRules.Money(cost)+".":"You pay nothing.",Ui.Bold);
   bool can=free||cost<=cash;GUI.enabled=can&&!busy;if(Ui.Button(Ic.Check,"Buy and move in",Ui.Primary,42f))Buy(o);GUI.enabled=true;if(!can)GUILayout.Label("You need "+CimRules.Money(cost-cash)+" more. Win some races.",Ui.Body);if(Ui.Button(Ic.Left,"Not now",Ui.Ghost,32f)){asking=0;scroll=Vector2.zero;}
   Ui.Hint("If the house is full, one family moves out. Your money is the same in every city, the home belongs to this save: save the city after you buy.");Ui.EndCard();}
  ushort offerName;string offerText="";

  // ---- the camera and the car ----
  static void Fly(Vector3 at){CameraController c=ToolsModifierControl.cameraController;if(c==null)return;c.ClearTarget();c.m_targetPosition=at;c.m_targetSize=Mathf.Min(c.m_targetSize,220f);}
  static void ShowHome(){CimView v=View;if(v!=null)Fly(v.HomeAt);}
  static void Follow(){CimView v=View;CameraController c=ToolsModifierControl.cameraController;if(v==null||v.Id==0||c==null)return;InstanceID id=new InstanceID{Citizen=v.Id};if(InstanceManager.IsValid(id))c.SetTarget(id,v.At,true);}
  static void Drive(){CimView v=View;if(v!=null)DriveAt(v.At,0f);}
  static void DriveHome(){CimView v=View;if(v!=null)DriveAt(v.Mark,0f);}
  // Racer mode, from the street nearest to there. False: not now (why is said).
  internal static bool DriveAt(Vector3 at,float yaw){if(RacerMode.On||RacerMode.Me==null)return false;if(RacerMode.Loose){open=false;RacerMode.Toggle();return RacerMode.On;} /* (v23: the police are after the car: to where it is) */string why=RacerMode.Why();if(why!=null){Say(why,Ui.Warn);return false;}CameraController c=ToolsModifierControl.cameraController;if(c==null)return false;open=false;RacerMode.Settle(c,at,yaw,220f);placed=true;try{RacerMode.Toggle();}finally{placed=false;}return RacerMode.On;}
 }
}
