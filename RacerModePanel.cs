using System;
using System.Collections.Generic;
using UnityEngine;
namespace CitiesStreetRacing {
 // Racer mode's page in the RaceLab panel (v20): start driving, the player's car as the garage has built it, the money, the
 // garage building, and the choices (RacerModeScreen.cs draws those: the same ones as in its own menu).
 public sealed partial class RacerMode {
  // what the page shows, taken at the layout pass; the car is measured (a short drive in the car's own physics) once a second at most
  static float pageNext;static VehicleInfo pageCar;static RmBuild pageBuild;static RmSpec pageSpec;static RmFigures pageRun;static int pageRating;static string pageWhy;static readonly CarPicker pagePick=new CarPicker();
  static void Snap(){Read();ReadShop();pageWhy=Why();float now=Time.unscaledTime;if(pageSpec!=null&&now<pageNext&&pageNext-now<2f)return;pageNext=now+1f;pageCar=Chosen();if(pageCar==null){pageSpec=null;return;}pageBuild=Shop.For(pageCar.name);pageSpec=SpecOf(pageCar,false,pageBuild);pageRun=RmTune.Measure(pageSpec);pageRating=RmTune.Rating(pageSpec);}
  internal static void PageForget(){pageCar=null;pageSpec=null;pageBuild=null;pageNext=0f;}
  internal static void Page(float w){if(Event.current.type==EventType.Layout)Snap();
   Ui.BeginCard("Drive through your own city",Ic.Wheel);GUILayout.Label("Race on its streets, drift, use nitro, dodge the traffic and get away from the police. Everything you can see is solid. When you leave, your car stays where it is and drives home by itself.",Ui.Body);GUILayout.Space(Ui.Px(4));
   GUI.enabled=pageWhy==null&&pageCar!=null;if(Ui.Button(Ic.Play,"Start driving",Ui.Primary,46f)&&Why()==null){StreetControls.Open=false;Toggle();}GUI.enabled=true;
   Ui.Hint(pageWhy??(pageCar==null?"No car to drive: the city has no private cars loaded.":Plat.Keys("Shortcut: Ctrl+Shift+D. Esc opens the menu while you drive; leave from there.")));if(Ui.Button(Ic.Home,PlayerLife.Label,null,34f)){StreetControls.Open=false;PlayerLife.Open();}Ui.EndCard();
   bool two=Ui.BeginCols(w);float cw=Ui.ColWidth(w,two);
   Ui.BeginCard("Your car",Ic.Car);if(pageCar!=null&&pageSpec!=null)Mine(cw-Ui.Px(28));else Ui.Hint("None yet.");Ui.EndCard();
   Ui.NextCol(two);
   Ui.BeginCard("Garage",Ic.Garage);GUILayout.BeginHorizontal();Ui.Stat(Money(Shop.Cash),"YOUR MONEY",Ui.Gold,(cw-Ui.Px(32))*.5f);Ui.Stat(Races==0?"-":Wins+" of "+Races,"RACES WON",Ui.AccentHot,(cw-Ui.Px(32))*.5f);GUILayout.EndHorizontal();
   GUILayout.Label("Races pay money, and the car shops sell cars and new parts for it. Build a Race garage (it is in the Roads menu) and click it, or drive up to its doors, to paint your car and change its parts. It opens from here too.",Ui.Body);if(Ui.Button(Ic.Garage,"Open the garage",Ui.Primary,34f)){StreetControls.Open=false;GarageShop.OpenShop(null);}Ui.Hint("It also opens from the menu (Esc) while you drive around freely.");Ui.EndCard();
   Ui.EndCols(two);
   if(Ui.Fold("Change your car",Ic.Car,false,pageCar!=null?CarPicker.Nice(pageCar.name):null)){string pick=pagePick.Draw(MyCars(),pageCar!=null?pageCar.name:"",w);if(pageCar==null||pick!=pageCar.name){Model=pick;pageNext=0f;}}
   Known(w);
   if(Ui.Fold("Rivals, police and sound",Ic.Gear,true)){Ui.BeginCard();Options(w-Ui.Px(28),false);Ui.EndCard();}
   if(Ui.Fold("How to drive",Ic.Help)){bool full=Ui.FullHints;Ui.FullHints=true;try{HowTo();}finally{Ui.FullHints=full;}}} // (read here, so never cut short)
  // v31: whom the player has raced: how each is known to drive, how it went, and how personal it has become.
  static string[] metNames=new string[0];static RmPast[] metPast=new RmPast[0];static string metNem="";static float metNext;
  static void Known(float w){if(Event.current.type==EventType.Layout&&(Time.unscaledTime>=metNext||metNext>Time.unscaledTime+5f)){metNext=Time.unscaledTime+2f;ReadCareer();metNem=RmMemory.Nemesis(Career);metNames=RmMemory.Met(Career,8);metPast=new RmPast[metNames.Length];for(int i=0;i<metNames.Length;i++)metPast[i]=RmMemory.Of(Career,metNames[i]);}
   if(metNames.Length==0||!Ui.Fold("Your rivals",Ic.People,true,PanelText.Many(metNames.Length,"driver")))return;bool two=Ui.BeginCols(w,560f);for(int i=0;i<metNames.Length;i+=two?2:1)Rival(i);if(two){Ui.NextCol(true);for(int i=1;i<metNames.Length;i+=2)Rival(i);}Ui.EndCols(two);}
  static void Rival(int i){string n=metNames[i];RmPast p=metPast[i];int k=KnownFor(n);bool nem=n==metNem;GUILayout.BeginHorizontal(Ui.Chip);Rect r=GUILayoutUtility.GetRect(Ui.Px(44),Ui.Px(44),GUILayout.Width(Ui.Px(44)),GUILayout.Height(Ui.Px(44)));if(Event.current.type==EventType.Repaint){Ui.Fill(r,Ui.Px(8),new Color(.015f,.018f,.026f,.8f));Rect q=new Rect(r.x+Ui.Px(7),r.y+Ui.Px(7),Ui.Px(30),Ui.Px(30));if(Ui.Neon&&k>=0)UiNeon.Style(q,k,nem?Ui.Bad:Ui.AccentHot);else Ui.Icon(q,Ic.Wheel,nem?Ui.Bad:Ui.Dim);}
   GUILayout.Space(Ui.Px(8));GUILayout.BeginVertical();GUILayout.Label(n+(nem?"  ·  your nemesis":""),Ui.Bold);string style=RmKnownFor.Names[Mathf.Clamp(k+1,0,RmKnownFor.Names.Length-1)];GUILayout.Label((style.Length>0?style+". ":"")+PanelText.Many(p.Met,"race")+": you were ahead in "+p.Behind+", behind in "+p.Ahead+".",Ui.Small);Ui.Meter("Rivalry",RmMemory.Heat(p),nem?Ui.Bad:Ui.Accent,110f);GUILayout.EndVertical();GUILayout.EndHorizontal();}
  static string Money(int cash){return GarageBench.Money(cash);}
  // The car: its picture in its own paint, its kind, what it can do, and what is fitted.
  static void Mine(float w){Rect r=GUILayoutUtility.GetRect(w,Ui.Px(150),GUILayout.ExpandWidth(true));Color paint=pageBuild.Paint(Own(pageCar),0f);if(Event.current.type==EventType.Repaint){Ui.Fill(r,Ui.Px(8),new Color(.13f,.14f,.16f));GarageWindow.Picture(new Rect(r.x+3f,r.y+3f,r.width-6f,r.height-6f),pageCar,paint);
     string rate=pageRating.ToString();float bw=Ui.Wide(rate,Ui.Value)+Ui.Px(20);Rect b=new Rect(r.xMax-bw-Ui.Px(8),r.y+Ui.Px(8),bw,Ui.Px(34));Ui.Fill(b,Ui.Px(8),new Color(.04f,.05f,.066f,.85f));Ui.Write(new Rect(b.x+Ui.Px(10),b.y,b.width,b.height),rate,Ui.Value,Ui.Gold);Ui.Tip(b,"The car's rating, from 100 to 999: how fast it pulls, turns, stops and goes.");}
   GUILayout.Label(CarPicker.Nice(pageCar.name),Ui.H2);GUILayout.Label(CarTypes.Name(pageSpec.Type)+". Special move: "+(pageSpec.Power==RmPower.Focus?"Focus, slows the world down.":pageSpec.Power==RmPower.Ram?"Ram, ploughs through traffic.":"Shockwave, throws the traffic aside."),Ui.Small);
   float kmh=pageRun.Kmh;GUILayout.Label((pageRun.T100>0f?"0 to "+(Mph?"62 mph":"100 km/h")+" in "+pageRun.T100.ToString("0.0")+" s,  ":"")+"top speed "+(Mph?Mathf.RoundToInt(kmh*.621371f)+" mph":Mathf.RoundToInt(kmh)+" km/h"),Ui.Body);
   // the parts: a name and three marks each, two in a row
   int rows=(RmBuild.Parts+1)/2;Rect p=GUILayoutUtility.GetRect(w,rows*Ui.Px(22),GUILayout.ExpandWidth(true));if(Event.current.type==EventType.Repaint)for(int i=0;i<RmBuild.Parts;i++){float half=p.width*.5f;Rect q=new Rect(p.x+i%2*half,p.y+i/2*Ui.Px(22),half,Ui.Px(22));int level=pageBuild.Level((RmPart)i,Shop.Free);Ui.Write(new Rect(q.x+Ui.Px(2),q.y,half-Ui.Px(60),q.height),RmTune.Names[i],Ui.Small,Color.white);
     for(int n=1;n<=RmBuild.Most;n++)Ui.Fill(new Rect(q.x+half-Ui.Px(62)+n*Ui.Px(14),q.y+Ui.Px(8),Ui.Px(11),Ui.Px(6)),Ui.Px(3),level>=n?Ui.AccentHot:Ui.Quiet);Ui.Tip(q,RmTune.Names[i]+": "+RmTune.Levels[Mathf.Clamp(level,0,RmTune.Levels.Length-1)]+". "+RmTune.How[i]);}}
 }
}
