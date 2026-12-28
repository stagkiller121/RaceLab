using System;
using System.Collections.Generic;
using ColossalFramework.UI;
using UnityEngine;
namespace CitiesStreetRacing {
 // v21: the player's citizen and the race meets (user: "'<Player's Cim name> wants to go to a race meet at <Location>. Go to
 // race meet? Yes or No'. If the player's cim races and gets arrested then the cim loses money to buy new vehicles and goes
 // back living normally"). The question and what follows from it: Yes takes the player there in racer mode (RacerModeCim.cs
 // lines them up with the cars of the meet); after No they sometimes go alone, in their own car, like anybody at a meet:
 // the meet has them park, line up and race (Meetups.Enlist), and how that went is told when it is over.
 public sealed partial class PlayerLife {
  // ================================================================== the question (main thread)
  static CimAsk ask=new CimAsk(180f);static string askText="";static UiWindow askWindow;static Action askBody;static Vector3 askAt;static readonly System.Random dice=new System.Random();
  float calmAt,arrangeAt;bool calm;
  internal static int want;internal static float wantTill; // the meet the player said yes to, until racer mode has lined them up
  static bool Going(MeetView m){return !m.Test&&!m.Legal&&m.Phase!=MeetPhase.Dispersing;}
  internal static bool Meeting(int id,out MeetView m){MeetView[] all=Meetups.Published;for(int i=0;all!=null&&i<all.Length;i++)if(all[i].Id==id&&Going(all[i])){m=all[i];return true;}m=new MeetView();return false;}
  // One that can be asked about: people or cars are gathering, nobody has been asked about it yet, the nearest to their home.
  static int Pick(CimView v){MeetView[] all=Meetups.Published;int best=0;float bd=1e18f;for(int i=0;all!=null&&i<all.Length;i++){if(!Going(all[i])||all[i].Phase!=MeetPhase.Crowd&&all[i].Phase!=MeetPhase.Gathering||ask.Asked(all[i].Id))continue;float d=(all[i].Line-v.HomeAt).sqrMagnitude;if(d<bd){bd=d;best=all[i].Id;}}return best;}
  // Nothing else wants the player: no window or question is up, nobody types, no disaster, no race of theirs.
  static bool Free(){if(RacerMode.Why()!=null||UIView.HasInputFocus()||UiWindow.AnyOpen||GarageShop.Open||WorldInfoPanel.AnyWorldInfoPanelOpen())return false;return !Disaster();}
  static bool Disaster(){DisasterManager d=DisasterManager.instance;FastList<DisasterData> l=d.m_disasters;if(l!=null&&d.m_disasterCount>0){DisasterData[] a=l.m_buffer;for(int i=0;i<l.m_size&&i<a.Length;i++)if((a[i].m_flags&DisasterData.Flags.Created)!=0&&(a[i].m_flags&(DisasterData.Flags.Emerging|DisasterData.Flags.Active))!=0)return true;}return false;}
  // v25: on their own (CimAuto.cs) nobody is asked: they think of a race more often, and say yes or no themselves.
  bool wasAuto;
  void Auto(float dt,CimView v,float now){MeetView m;if(ask.Meet!=0)ask.Done(0.0);if(!wasAuto){wasAuto=true;ask.Next(20f);}CimAuto.Step(dt,v);bool may=v!=null&&v.Id!=0&&!v.Low&&!v.Out&&!RacerMode.Out&&v.Does!=CimDoes.Held&&v.Does!=CimDoes.You;
   if(may&&now>=calmAt){calmAt=now+.5f;calm=!Disaster();}may=may&&calm;
   if(ask.Step(dt,may,may?Pick(v):0)){int meet=ask.Meet;ask.Done(0.0);ask.Next(CimAuto.NextMeet());if(Meeting(meet,out m)&&CimAuto.Decide(v,m.Place))SimulationManager.instance.AddAction(delegate{SetOut(meet);});}
   else if(may&&ask.Ready&&Meetups.Enabled&&now>=arrangeAt){arrangeAt=now+60f;SimulationManager.instance.AddAction(Meetups.Arrange);}}
  void Asking(float dt){CimView v=View;MeetView m;float now=Time.unscaledTime;if(SimulationManager.instance.SimulationPaused)dt=0f; /* (it is the city's time that passes, also while a question is up) */
   if(enlisted){enlisted=false;if(v!=null)CimAuto.Ready(v);}if(CimAuto.On){Auto(dt,v,now);return;}wasAuto=false;
   if(ask.Meet!=0){if(v==null||RacerMode.Out)ask.Done(dice.NextDouble());else if(ask.Late(dt,Meeting(ask.Meet,out m)))Answer(false);return;}
   bool may=v!=null&&v.Id!=0&&v.Invites&&!v.Low&&!RacerMode.Out&&v.Does!=CimDoes.Held&&v.Does!=CimDoes.ToMeet&&v.Does!=CimDoes.AtMeet&&v.Does!=CimDoes.Racing;if(may&&now>=calmAt){calmAt=now+.5f;calm=Free();}may=may&&calm;
   if(ask.Step(dt,may,may?Pick(v):0)){if(Meeting(ask.Meet,out m)){askAt=m.Line;askText=CimRules.Ask(v.Name,m.Place??"across town");}else ask.Done(dice.NextDouble());}
   else if(may&&ask.Ready&&Meetups.Enabled&&now>=arrangeAt){arrangeAt=now+90f;SimulationManager.instance.AddAction(Meetups.Arrange);}} /* (there is none to go to: one is arranged, and asked about once people are on their way) */
  static void AskCard(){if(ask.Meet==0||View==null)return;if(askWindow==null){float k=Mathf.Max(.5f,Screen.height/1080f);askWindow=new UiWindow(984360,"A race meet",new Rect(Screen.width/k-460f,240f,430f,250f),0f,380f,215f){Icon=Ic.Flag};}if(askBody==null)askBody=AskBody;askWindow.Title=View.Name;if(!askWindow.Draw(askBody))Answer(false);}
  static void AskBody(){GUILayout.Label(askText,Ui.H2);GUILayout.Space(Ui.Px(6));GUILayout.BeginHorizontal();if(Ui.Button(Ic.Check,"Yes",Ui.Primary,40f))Answer(true);if(Ui.Button(Ic.Close,"No",null,40f))Answer(false);if(Ui.IconButton(Ic.Eye,"Show me the place",40f)){Vector3 at=askAt;todo=()=>Fly(at);}GUILayout.EndHorizontal();
   GUILayout.Label("No answer means no: "+Hud.Num(Mathf.CeilToInt(Mathf.Max(0f,ask.Left)))+" s. You can switch these questions off in "+(View!=null?View.Name:"the citizen")+"'s window.",Ui.Small);}
  static void Answer(bool yes){int meet=ask.Meet;if(meet==0)return;ask.Done(dice.NextDouble());if(yes){todo=()=>GoTo(meet);return;}CimView v=View;MeetView m;if(v!=null&&v.Alone&&!v.Low&&Meeting(meet,out m)&&dice.NextDouble()<.5)SimulationManager.instance.AddAction(delegate{SetOut(meet);});}
  static void GoTo(int meet){MeetView m;if(!Meeting(meet,out m)){Say("The race meet is over already.",Ui.Warn);return;}want=meet;wantTill=Time.unscaledTime+12f;if(!DriveAt(m.Line,Mathf.Atan2(m.Along.x,m.Along.z)*Mathf.Rad2Deg))want=0;}

  // ================================================================== how it went (main thread: the money is here)
  static void News(CimTold t){CimView v=View;if(v==null)return;RacerMode.ReadShop();RmGarage s=RacerMode.Shop;int won=0,lost=0,much=0;
   switch(t.What){case CimNews.Won:won=CimAuto.Purse(CimRules.Purse(t.Others,t.Roll));break;case CimNews.BetWon:won=50+Mathf.RoundToInt((float)t.Roll*15f)*10;break;case CimNews.LostRace:lost=CimRules.Stake(t.Roll,s.Cash);break;case CimNews.Wrecked:lost=Mathf.Min(s.Cash/3,CimRules.Stake(t.Roll,s.Cash)*2);break;case CimNews.BetLost:lost=CimRules.Stake(t.Roll,s.Cash)/2;break;
    case CimNews.Arrested:if(t.Cost>=0)lost=CimRules.Fine(t.Level,s.Cash);break;case CimNews.Homeless:case CimNews.NoRoom:if(t.Cost>0){Give(t.Cost);Note(-t.Cost);Owed(t.Net);much=t.Cost;}break;}
   if(won>0){s.Pay(won);much=won;RacerMode.SaveShop();}if(lost>0){lost=s.Fine(lost);much=lost;RacerMode.SaveShop();}
   string text=CimRules.Story(t.What,v.Name,t.Place??"across town",much,(int)(t.Roll2*1000.0));if(text.Length==0)return;bool good=t.What==CimNews.Won||t.What==CimNews.BetWon||t.What==CimNews.MeetWon||t.What==CimNews.Quiet;Say(text,good?Ui.Good:t.What==CimNews.Arrested||t.What==CimNews.MeetBusted||t.What==CimNews.NoRoom?Ui.Bad:Ui.Warn);
   if(t.What!=CimNews.NoRoom)StreetNews.PostAt(StreetNews.Desk,text,t.At);CimNews k=t.What;int w=won,l=lost;SimulationManager.instance.AddAction(delegate{Tally(k,w,l,text);});
   if(k==CimNews.Arrested&&t.Cost>=0)CimAuto.Arrested(v,t.Drove);else CimAuto.Raced(k,v);}
  // From racer mode: a race at a meet is over, or the police have the player (who has paid already: the police's own part of the mod sees to that).
  internal static void Raced(bool first,string place,Vector3 at){if(View!=null)News(new CimTold{What=first?CimNews.MeetWon:CimNews.MeetLost,Place=place,At=at,Roll2=dice.NextDouble()});}
  internal static void Caught(int level,string meet,Vector3 at){if(View==null)return;News(new CimTold{What=meet!=null?CimNews.MeetBusted:CimNews.Arrested,Cost=-1,Level=level,Place=meet??StreetNews.PlaceAt(at),At=at});SimulationManager.instance.AddAction(delegate{LieLow(level);});}

  // ================================================================== the simulation's side
  static void Tally(CimNews k,int won,int lost,string text){if(rec==null)return;rec.Story=text;rec.Won=Math.Min(9999999,rec.Won+won);rec.Lost=Math.Min(9999999,rec.Lost+lost);switch(k){case CimNews.Won:case CimNews.MeetWon:rec.Races++;rec.Wins++;break;case CimNews.LostRace:case CimNews.Wrecked:case CimNews.MeetLost:rec.Races++;break;case CimNews.Arrested:rec.Arrests++;break;case CimNews.MeetBusted:rec.Races++;rec.Arrests++;break;}Look();}
  static void LieLow(int level){if(rec==null)return;rec.LowTill=Math.Min(DateTime.MaxValue.Ticks,Now+CimRules.LowDays(level)*TimeSpan.TicksPerDay);rec.LowLeft=CimRules.LowSeconds(level);Look();}
  static void Arrest(int level,Vector3 at){string place=trip!=null?trip.Place:StreetNews.PlaceAt(at);bool drove=rideNow!=0||trip!=null&&trip.Stage==2;trip=null;LieLow(level);Tell(new CimTold{What=CimNews.Arrested,Drove=drove,Level=level,Place=place,At=at,Roll2=Roll});}

  // ---- alone to a meet ----
  // Stage 0: waiting for the cars to be called and for them to be free to go. 1: on the way. 2: their car is one of the
  // meet's (it parks, lines up and races there). 3: there on foot, among the people who watch.
  sealed class Outing {internal int Meet,Stage,Races,Wins,Crashes,Others;internal Vector3 At;internal string Place;internal float T,In;internal ushort Car,Near;internal bool Over,Police,There;}
  static Outing trip;static volatile bool enlisted; /* (their car has become one of a meet's: the main thread has its parts looked up) */
  static void SetOut(int meet){if(rec==null||trip!=null||rec.LowLeft>0f||RacerMode.Out)return;MeetView m;if(!Meeting(meet,out m))return;trip=new Outing{Meet=meet,At=m.Line,Place=m.Place??StreetNews.PlaceAt(m.Line)};}
  internal static void MeetOver(int meet,bool police){Outing o=trip;if(o!=null&&o.Meet==meet){o.Over=true;o.Police=police;}} // (from Meetups: it breaks up)
  static void Step(Outing o,int stage){o.Stage=stage;o.In=0f;}
  static void End(CimNews k){Outing o=trip;trip=null;if(o!=null&&k!=CimNews.None)Tell(new CimTold{What=k,Place=o.Place,At=o.At,Others=o.Others,Roll=Roll,Roll2=Roll});}
  static void Trip(float dt){Outing o=trip;if(o==null||o.Stage!=2)CimAuto.Car=0;if(o==null)return;if(!Alive(rec.Citizen)){trip=null;return;}o.T+=dt;o.In+=dt;CitizenManager cm=CitizenManager.instance;uint id=rec.Citizen;ref Citizen c=ref cm.m_citizens.m_buffer[id];MeetView m;bool on=Meeting(o.Meet,out m);
   switch(o.Stage){
    case 0:if(!on||o.In>400f){End(CimNews.None);return;}if(m.Phase==MeetPhase.Crowd||c.m_instance!=0||c.m_vehicle!=0||c.Arrested)return;{ushort from=c.GetBuildingByLocation();if(from==0)return;
      Vector3 d=BuildingManager.instance.m_buildings.m_buffer[from].m_position-m.Line;d.y=0f;ushort near=d.sqrMagnitude>220f*220f?Beside(m.Line):(ushort)0;
      if(near!=0&&Go(id,near)){o.Near=near;Step(o,1);}else if(d.sqrMagnitude<450f*450f&&MeetCrowd.CallOne(m,id,from))Step(o,3);else End(CimNews.None);return;}
    case 1:if(!on){End(CimNews.None);return;} /* (over before they got there: the trip goes on as any other) */if(o.In>700f){End(CimNews.None);return;}
     if(c.m_vehicle!=0){if(Meetups.Enlist(o.Meet,c.m_vehicle,id)){o.Car=c.m_vehicle;Profile p=League.Get(id,o.Car);p.Name=rec.Name;CimAuto.Car=o.Car;enlisted=true;o.Races=p.Races;o.Wins=p.Wins;o.Crashes=p.Crashes;Step(o,2);}return;}
     if(c.m_instance!=0){if(o.In>8f&&(cm.m_instances.m_buffer[c.m_instance].GetLastFramePosition()-m.Line).sqrMagnitude<150f*150f&&MeetCrowd.CallOne(m,id,0))Step(o,3);return;}
     if(c.CurrentLocation!=Citizen.Location.Moving){Vector3 d=BuildingManager.instance.m_buildings.m_buffer[o.Near].m_position-m.Line;d.y=0f;if(o.In>8f&&d.sqrMagnitude<450f*450f&&MeetCrowd.CallOne(m,id,o.Near))Step(o,3);else End(CimNews.None);}return;
    case 2:{Profile p=League.Get(id,o.Car);if(on)o.Others=Math.Max(o.Others,Math.Min(5,m.Racers!=null?m.Racers.Length-1:1));if(p.Races>o.Races){End(p.Wins>o.Wins?CimNews.Won:p.Crashes>o.Crashes?CimNews.Wrecked:CimNews.LostRace);return;}
      bool busy=c.m_vehicle!=0&&(Street.IsRacer(c.m_vehicle)||Pursuits.IsSuspect(c.m_vehicle));if(busy){o.There=true;if(o.In<1500f)return;}
      if(c.m_vehicle!=o.Car&&!busy){if(o.In<25f)return;End(o.There?CimNews.Wrecked:CimNews.Quiet);return;} /* (the car is gone: a crash, or they left it) */if(!on||o.Over||o.In>=1500f){if(!busy)End(CimNews.Quiet);else if(o.In>=1800f)End(CimNews.None);}return;}
    default:{bool here=MeetCrowd.At(id);if(here)o.There=true;if(on&&!o.Over&&MeetCrowd.Has(id)&&o.In<1500f)return;if(!o.There){End(CimNews.None);return;}if(o.Police&&Roll<.35)Arrest(1,o.At);else End(o.In<60f?CimNews.None:Roll<.45?CimNews.BetWon:CimNews.BetLost);return;}}}
  // The nearest building at a meet that a trip can go to.
  static ushort Beside(Vector3 at){BuildingManager bm=BuildingManager.instance;ushort best=0;float bd=260f*260f;int x0=Cell(at.x-260f),x1=Cell(at.x+260f),z0=Cell(at.z-260f),z1=Cell(at.z+260f);
   for(int z=z0;z<=z1;z++)for(int x=x0;x<=x1;x++){ushort b=bm.m_buildingGrid[z*270+x];int guard=0;while(b!=0&&guard++<49152){ref Building d=ref bm.m_buildings.m_buffer[b];ushort here=b;b=d.m_nextGridBuilding;if((d.m_flags&(Bad|Building.Flags.Active|Building.Flags.Evacuating))!=(Building.Flags.Created|Building.Flags.Active)||d.Info==null||here==rec.Home||!(d.Info.m_buildingAI is PrivateBuildingAI||d.Info.m_buildingAI is ParkAI))continue;Vector3 v=d.m_position-at;v.y=0f;float q=v.sqrMagnitude;if(q<bd){bd=q;best=here;}}}
   return best;}
  static int Cell(float v){return Mathf.Clamp((int)(v/64f+135f),0,269);}
 }
}
