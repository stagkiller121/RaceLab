using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;
namespace CitiesStreetRacing {
 // v21: the career's page in racer mode's menu: where the player stands, what comes next, and everything they can take on.
 // Built when the menu opens (the game is stopped) and again after something on it was used.
 public sealed partial class RacerMode {
  RmPage careerPage;
  partial void OnMenu_Career(){try{if(me==null)return;CareerCity();CaDrove();if(RmDays.Begin(Career,DateTime.Now,Police))CareerDirty=true;CaDues(false);careerPage=new RmPage{Name="Career",Icon=Ic.Trophy};menuUi.Pages.Add(careerPage);CareerRows();menuUi.Cash=GarageBench.Money(Shop.Cash);}catch(Exception ex){CareerFault(ex);}}
  // Something on the page was used: its rows anew, the same one still chosen.
  void CareerAgain(){if(careerPage==null)return;int at=careerPage.At;CareerRows();menuUi.Cash=GarageBench.Money(Shop.Cash);menuUi.Follow(careerPage,Mathf.Clamp(at,0,careerPage.Items.Count-1));SaveShop();SaveCareer();}
  void CareerDo(Action a){guiTodo=()=>{a();CareerAgain();};}
  static string CaNum(float v){return v.ToString("#,0",CultureInfo.InvariantCulture);}
  static RmItem CaRow(Ic icon,string label,string sub,string side,string hint="",Action press=null,Func<bool> on=null){RmItem i=RmItem.Do(icon,label,press,hint,on);i.Sub=sub??"";i.Side=side??"";return i;}
  static readonly Color CaDim=new Color(.5f,.55f,.62f),CaGood=new Color(.45f,.9f,.55f);
  // Off to a hookman, or to a rematch.
  void CaStart(RmEvent e){if(e==null){Popup("NO STREETS FOR THAT RACE HERE",2.5f,CareerRed);return;}if(!events.Contains(e))events.Add(e);ShutMenu();StartRace(e);}
  void CaWay(RmItem i,RmEvent e){if(phase!=Phase.Roam||e==null||!events.Contains(e))return;i.AltText="Show the way";i.Alt=()=>{aim=e;ShutMenu();};}
  void CareerRows(){RmCareer c=Career;List<RmItem> l=careerPage.Items;l.Clear();
   // where they stand, and what is next
   int level=RmRep.Level(c.Rep),next=RmRep.Next(c.Rep),at;l.Add(RmItem.Heading("Where you stand"));
   string more=next<0?"There is no level above this one.":"Level "+(level+1)+", "+RmRep.Title(level+1)+", at "+CaNum(next)+" REP: "+GarageBench.Money(RmRep.Cash(level+1))+CaOpens(level+1)+".";
   l.Add(Tinted(CaRow(Ic.Star,"Level "+level+": "+RmRep.Title(level),more,CaNum(c.Rep)+" REP","REP is your name on the street. Wins, hookmen, escapes, challenges and long chains of tricks add to it; an arrest costs a little."),CareerGold));
   string todo=RmHookmen.Next(c,HookWhere,out at,caClasses);RmItem step;if(at>=0){int n=at;step=CaRow(Ic.Flag,"Next",todo,"","Enter starts the race at once"+(phase==Phase.Roam?"; the button on the right shows you the way there instead.":" and ends the one you are in."),()=>guiTodo=()=>CaStart(HookEvent(n)));CaWay(step,hookEv[n]);}else step=CaRow(Ic.Flag,"Next",todo,"","Races are on the Races page, and wherever a flare burns in the city. Only races against others count: Settings has how many.",()=>menuUi.Go(1));l.Add(Tinted(step,CareerBlue));
   l.Add(CaRow(Ic.Car,"You can buy cars up to class "+CarBook.Classes[Mathf.Clamp(c.Open,0,3)],"Your car is class "+CarBook.Classes[Mathf.Clamp(CaClass(),0,3)]+". Ordinary races are against cars of the same class.","","A better car you already own can be driven at any time. Cars of a new class can be bought once it is open."));
   Profile[] list=League.Blacklist;int rank=League.RankOf(League.PlayerKey);if(list.Length>0)l.Add(CaRow(Ic.Chart,rank>0?"Number "+rank+" of this city's racers":"Not among this city's ten best yet",rank==1?"Nobody here has more REP than you.":"First is "+list[0].Full+" with "+CaNum(list[0].Rep)+" REP.",rank>0?"":CaNum(list[list.Length-1].Rep)+" REP to get in","The city's own racers earn REP at their meets. Some of them turn up in your races: beat them there. The table is in the RaceLab panel under Racing, Blacklist."));
   // today
   l.Add(RmItem.Heading("Today's challenges"));int today=0;for(int i=0;i<3;i++){RmDaily t=RmDays.Today(c,i);if(t==null)continue;bool ok=RmDays.Done(c,i);if(ok)today++;l.Add(CaTask(t,ok,"day.p"+i,t.Cash*(2+Mathf.Clamp(c.Open,0,3))/2));}
   if(l.Count>0)l[l.Count-1].Hint=today==3?"All three done: the bonus is yours. New ones tomorrow.":"All three in a day pay "+GarageBench.Money(2000*(2+Mathf.Clamp(c.Open,0,3))/2)+" more. New ones every day.";
   {RmDaily t=RmDays.ThisWeek(c);if(t!=null){RmItem i=CaTask(t,RmDays.WeekDone(c),"goal.p",t.Cash);i.Label="This week: "+t.Text.Substring(0,1).ToLowerInvariant()+t.Text.Substring(1);i.Hint="One goal a week. A new one comes on Monday.";l.Add(i);}}
   // sponsors
   l.Add(RmItem.Heading("Sponsors"));RmContract d=RmContracts.On(c);if(d!=null){RmItem i=CaRow(Ic.Cash,d.Name+": "+d.Got+" of "+d.Need+" so far, "+(d.Within-d.Ran)+(d.Within-d.Ran==1?" race":" races")+" left",d.Text,CaWorth(d.Pay,d.Rep),"Your contract. The button on the right gives it back; that costs nothing.");i.Tint=CareerGold;i.AltText="Give it back";i.Alt=()=>CareerDo(()=>RmContracts.Drop(Career));l.Add(i);}
   else{CarFacts f=CarBook.Of(MyOwn);RmContract[] o=RmContracts.Offers(c,f!=null?(int)f.Kind:-1);for(int i=0;i<o.Length;i++){int n=i;l.Add(CaRow(Ic.Cash,o[i].Name,o[i].Text,CaWorth(o[i].Pay,o[i].Rep),"Enter takes this contract. One at a time; new offers come every day and after each one.",()=>CareerDo(()=>RmContracts.Take(Career,n))));}}
   // the hookmen
   for(int cl=0;cl<4;cl++){int beaten=RmHookmen.BeatenIn(c,cl),need=RmHookmen.Needs[cl];l.Add(RmItem.Heading("Hookmen, class "+CarBook.Classes[cl]+": "+beaten+" of "+RmHookmen.Of(cl)+" beaten"+(cl<3&&c.Open<=cl?", "+need+" open class "+CarBook.Classes[cl+1]:"")));
    if(cl>c.Open){l.Add(RmItem.Text("They wait until class "+CarBook.Classes[cl]+" is open."));continue;}foreach(RmHookman h in RmHookmen.All)if(h.Class==cl)l.Add(CaHookman(h));}
   if(RmHookmen.Done(c))l.Add(CaRow(Ic.Refresh,"Start the tour again","All eighteen come back, a little quicker than before. The classes stay open.","Tour "+(RmHookmen.Tour(c)+1),"What you have won stays yours.",()=>CareerDo(()=>{if(RmHookmen.Again(Career)){Array.Clear(hookEv,0,hookEv.Length);Array.Clear(hookUp,0,hookUp.Length);}})));
   // the crew
   l.Add(RmItem.Heading("Crew"));if(level<RmCrew.From)l.Add(RmItem.Text("From level "+RmCrew.From+" others want to ride with you. One at a time comes along to your races, and shares the prize when they win."));RmMate on=RmCrew.On(c);
   if(on!=null)l.Add(CaRow(Ic.Close,"Ride alone","Nobody comes along until you ask them again.","","No wage, no share.",()=>CareerDo(()=>RmCrew.Ride(Career,-1))));foreach(RmMate m in RmCrew.All)if(level>=RmCrew.From||RmCrew.Hired(c,m.N))l.Add(CaMateRow(m,on));
   // the rivals
   l.Add(RmItem.Heading("Rivals"));List<string> met=new List<string>();foreach(string n in Names)if(RmMemory.Of(c,n).Met>0)met.Add(n);string nem=RmMemory.Nemesis(c),again=RmMemory.Rematch(c);met.Sort((a,b)=>CaBad(b,nem).CompareTo(CaBad(a,nem)));if(met.Count==0)l.Add(RmItem.Text("Race against the others and they will remember you: who beat whom, and who ran into whom."));
   for(int i=0;i<met.Count&&i<6;i++){string n=met[i];RmPast p=RmMemory.Of(c,n);bool re=n==again;RmItem r=CaRow(Ic.People,n+(n==nem?", your worst rival":""),"You beat "+n+" "+CaTimes(p.Behind)+", "+n+" beat you "+CaTimes(p.Ahead)+(p.Rams>0?", and you hit "+n+"'s car "+CaTimes(p.Rams):"")+".",RmMemory.Mood(p),re?"Wants a rematch, just the two of you: Enter starts it.":n==nem?"Turns up more often than the others, and drives harder.":"",re?(Action)(()=>guiTodo=()=>CaStart(caRematch??(caRematch=CaRematch(n)))):null);if(re){r.Label+=": rematch";CaWay(r,caRematch);}r.Tint=n==nem?CareerRed:CaDim;l.Add(r);}
   // trophies, milestones, figures
   int of,has=RmGoals.Count(c,false,out of);l.Add(RmItem.Heading("Trophies: "+has+" of "+of));foreach(RmGoal g in RmGoals.All)if(!g.Mile)l.Add(CaGoalRow(g));has=RmGoals.Count(c,true,out of);l.Add(RmItem.Heading("Milestones: "+has+" of "+of));foreach(RmGoal g in RmGoals.All)if(g.Mile)l.Add(CaGoalRow(g));
   l.Add(RmItem.Heading("Hall of figures"));CaFigures(l);}
  static RmItem Tinted(RmItem i,Color c){i.Tint=c;return i;}
  static string CaOpens(int level){int n=0;foreach(RmMate m in RmCrew.All)if(m.Level==level)n++;return n>0?", and "+n+" more drivers for your crew":"";}
  static string CaTimes(int n){return n==1?"once":n==2?"twice":n==0?"never":n+" times";}
  static int CaBad(string n,string nem){RmPast p=RmMemory.Of(Career,n);return (n==nem?100000:0)+Math.Abs(p.Mood)*10+p.Met;}
  RmItem CaTask(RmDaily t,bool ok,string key,int cash){RmItem i=CaRow(ok?Ic.Check:Ic.Clock,t.Text,CaWorth(cash,t.Rep),ok?"Done":RmDays.Shown(Career,t,key));i.Tint=ok?CaGood:CareerBlue;return i;}
  RmItem CaHookman(RmHookman h){int n=h.N;bool beaten=RmHookmen.Beaten(Career,n),up=RmHookmen.Shows(Career,n);string from=h.Home+(up||beaten?", now "+HookWhere(n):"")+". Drives "+CarBook.Kinds[(int)h.Kind].ToLowerInvariant()+".";
   if(!up){int miss=RmHookmen.Missing(Career,n);RmItem q=CaRow(beaten?Ic.Check:Ic.Lock,h.Full,from,beaten?"Beaten":miss>0?miss+(miss==1?" more win":" more wins"):"The last one",beaten?"\""+h.Lost+"\"":miss>0?"Win that many more races in a class "+CarBook.Classes[RmHookmen.Drive(h.Class,caClasses)]+" car.":"Comes when everybody else on the list is beaten.");q.Tint=beaten?CaGood:CaDim;return q;}
   RmEvent e=HookEvent(n);if(e!=null&&!events.Contains(e)&&phase==Phase.Roam){events.Add(e);hookUp[n]=true;Beams();}bool fits=RmHookmen.Fits(CaClass(),h.Class,caClasses);string side=e!=null?RmHudMath.Far((e.Start-me.C.P).magnitude)+" away":"";
   RmItem i=CaRow(Ic.Flag,h.Full,from,side,(fits?"\""+h.Before+"\"  "+(e!=null?Describe(e)+".  ":""):"Only races cars of class "+CarBook.Classes[h.Class]+" or below: take another car.  ")+"Winning pays "+CaWorth(RmHookmen.Cash(h.Class),RmHookmen.Rep(h.Class))+" on top of the prize.",()=>guiTodo=()=>CaStart(HookEvent(n)));i.Tint=RmHookmen.Colour(n);CaWay(i,e);return i;}
  RmItem CaMateRow(RmMate m,RmMate on){int n=m.N;bool hired=RmCrew.Hired(Career,n);string what=m.About+"  "+CarBook.Kinds[(int)m.Kind]+".";
   if(!hired){bool open=RmCrew.Open(Career,n);RmItem q=CaRow(open?Ic.Plus:Ic.Lock,m.Name,what,open?GarageBench.Money(m.Fee):"From level "+m.Level,open?"Hire them for "+GarageBench.Money(m.Fee)+". After that "+GarageBench.Money(m.Wage)+" for each race they come along; when they win, "+Mathf.RoundToInt(RmCrew.Share*100f)+"% of the winner's prize is yours.":"Not interested in you yet.",()=>CareerDo(()=>{if(!RmCrew.Hire(Career,n,Shop.Spend))Popup("NOT ENOUGH MONEY",2f,CareerRed);}),()=>RmCrew.Open(Career,n)&&(Shop.Free||Shop.Cash>=m.Fee));q.Tint=CaDim;return q;}
   int races=Career.Num("crew.r"+n),wins=Career.Num("crew.w"+n);RmItem i=CaRow(Ic.People,m.Name,m.About+"  "+RmCrew.Grade(Career,n)+", "+races+(races==1?" race":" races")+", "+wins+(wins==1?" win.":" wins."),GarageBench.Money(m.Wage)+" a race",on==m?"Rides along in ordinary races, not in duels. Better with every one of them.":"Enter: take "+m.Name+" along from the next race.",()=>CareerDo(()=>RmCrew.Ride(Career,n)));i.Tint=RmHookmen.HSV(m.Hue,.7f,1f);i.Here=()=>{RmMate now=RmCrew.On(Career);return now!=null&&now.N==n;};return i;}
  RmItem CaGoalRow(RmGoal g){bool has=RmGoals.Has(Career,g);RmItem i=CaRow(has?Ic.Trophy:Ic.Lock,g.Name,"",has?"Yours":CaWorth(g.Cash,g.Rep),g.Mile?"":g.What);if(!g.Mile)i.Sub=g.What;i.Tint=has?CareerGold:CaDim;return i;}
  void CaFigures(List<RmItem> l){RmCareer c=Career;int races=RmFigs.Num(c,"races"),wins=RmFigs.Num(c,"wins");Action<string,string> row=(a,b)=>l.Add(CaRow(Ic.Chart,a,"",b));
   row("Races run in the career",CaNum(races));row("Won",CaNum(wins)+(races>0?"  ("+Mathf.RoundToInt(100f*Math.Min(wins,races)/races)+"%)":""));row("Second or third",CaNum(RmFigs.Num(c,"podiums")));
   for(int k=0;k<4;k++)row("Class "+CarBook.Classes[k]+", won of run",RmFigs.Num(c,"w"+k)+" of "+RmFigs.Num(c,"r"+k));
   row("Wins in a row, now and most",RmFigs.Num(c,"streak")+" and "+RmFigs.Num(c,"best"));row("Hookmen beaten",RmFigs.Num(c,"hooks").ToString());row("Earned racing",GarageBench.Money(RmFigs.Num(c,"earned")));row("Driven",CaNum(RmFigs.Real(c,"metres")/1000f)+" km");
   row("Times arrested",RmFigs.Num(c,"busts").ToString());row("Times got away",RmFigs.Num(c,"escapes").ToString());row("Fastest",Mathf.RoundToInt(RmFigs.Real(c,"top")*(Mph?2.23694f:3.6f))+(Mph?" mph":" km/h"));row("Best drift",CaNum(RmFigs.Real(c,"drift")));row("Longest jump",RmFigs.Real(c,"jump").ToString("0.0",CultureInfo.InvariantCulture)+" s");row("Best chain of tricks",CaNum(RmFigs.Real(c,"combo")));
   row("Close calls",CaNum(RmFigs.Num(c,"near")));row("Knocked down: posts, signs, bins",CaNum(RmFigs.Num(c,"smash")));row("Taken out",CaNum(RmFigs.Num(c,"takedowns")));row("Won by the crew",RmFigs.Num(c,"mates").ToString());row("Challenges done",RmFigs.Num(c,"days").ToString());row("Contracts fulfilled",RmFigs.Num(c,"deals").ToString());row("Rivals settled with",RmFigs.Num(c,"settled").ToString());}
 }
}
