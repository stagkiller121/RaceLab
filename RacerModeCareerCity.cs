using System;
using System.Collections.Generic;
using UnityEngine;
namespace CitiesStreetRacing {
 // v21: the career in the city (its rules: RacerModeHookmen.cs, RacerModeCareerRules.cs; its page: RacerModeCareerPage.cs).
 // Its twenty features: 1 the hookmen's tour, 2 classes opened by beating them, 3 REP with levels and titles that pay, 4 the
 // player in the city's own league, 5 racers of that league in the player's races, 6 a crew for hire, 7 who get better, 8 and
 // share what they win, 9 rivals who remember, 10 and say so on the grid, 11 a nemesis, 12 their rematch, 13 three challenges
 // a day, 14 a bonus for all three, 15 a goal of the week, 16 milestones, 17 trophies, 18 a bonus for wins in a row,
 // 19 sponsor contracts, 20 the hall of figures.
 // Notes in the career file: hook. (tour, wins by class, beaten, where they live), rep. (levels paid), crew., riv., day.,
 // goal. (the week, trophies), deal., fig. (figures).
 public sealed partial class RacerMode {
  static int careerErrors;static void CareerFault(Exception ex){if(careerErrors++<5)Debug.LogWarning("[RaceLab] Career: "+ex);}
  static readonly Color CareerGold=new Color(1f,.83f,.28f),CareerRed=new Color(1f,.45f,.3f),CareerBlue=new Color(.55f,.8f,1f);
  // ---- things to say, one after the other, and not behind the results ----
  struct CaWord {internal string T;internal float For;internal Color C;internal bool Hint;}
  readonly Queue<CaWord> caWords=new Queue<CaWord>();float caWordAt;
  void CaTell(string t,Color c,float seconds=2.6f){if(On&&caWords.Count<9)caWords.Enqueue(new CaWord{T=t,For=seconds,C=c});}
  void CaWhisper(string t){if(On&&caWords.Count<9)caWords.Enqueue(new CaWord{T=t,Hint=true});}
  void CaWords(){float now=Time.realtimeSinceStartup;if(now<caWordAt||hud.Panel||phase==Phase.Count)return;CaWord w=caWords.Dequeue();if(w.Hint){if(hintT>.5f&&caWords.Count<8){caWords.Enqueue(w);caWordAt=now+1f;return;}HudSay(w.T,0);caWordAt=now+2.5f;}else{Popup(w.T,w.For,w.C);caWordAt=now+1.5f;}}

  // ---- what was earned: paid, told, noted ----
  readonly List<RmReward> caOver=new List<RmReward>(),caDid=new List<RmReward>(),caSet=new List<RmReward>();int caRep=-1;
  static string CaWorth(int cash,int rep){return (cash>0?GarageBench.Money(cash):"")+(cash>0&&rep>0?" and ":"")+(rep>0?rep+" REP":"");}
  void CaGive(List<RmReward> got,bool note){for(int i=0;i<got.Count;i++){RmReward r=got[i];if(r.Cash>0){Shop.Pay(r.Cash);cashDirty=true;RmFigs.Add(Career,"earned",r.Cash);}if(r.Rep!=0)RmRep.Gain(Career,r.Rep);string w=CaWorth(r.Cash,r.Rep);CaTell(r.Text+(w.Length>0?"  +"+w:""),CareerGold);if(note)notes.Add(r.Text+(w.Length>0?": "+w:""));}if(got.Count>0)CareerDirty=true;}
  // Levels, trophies and milestones that are due now. (a level may bring the money for a milestone: hence more than once)
  void CaDues(bool note){if(RmFigs.Num(Career,"open")!=Career.Open)Career.Set("fig.open",Career.Open);if(Shop.Owned.Count>RmFigs.Num(Career,"cars"))Career.Set("fig.cars",Shop.Owned.Count);
   for(int k=0;k<4;k++){caSet.Clear();RmRep.Levels(Career,caSet);RmGoals.Check(Career,caSet);if(caSet.Count==0)break;CaGive(caSet,note);}caSet.Clear();caRep=Career.Rep;caDue=false;}

  // ---- the city: its parts, who lives where, their cars and races ----
  RmCity caOf;string caCity="";bool[] caClasses=new bool[4];RmGraph caQuartersOf;List<RmQuarter> caQuarters=new List<RmQuarter>();
  readonly RmEvent[] hookEv=new RmEvent[RmHookmen.All.Length];readonly int[] hookTry=new int[RmHookmen.All.Length];readonly string[] hookIn=new string[RmHookmen.All.Length];readonly bool[] hookUp=new bool[RmHookmen.All.Length];Color32[] hookHue;int hookTried=-1;RmEvent caRematch;
  void CareerCity(){if(caOf==city)return;caOf=city;SimulationMetaData m=SimulationManager.instance.m_metaData;caCity=RmQuarters.City(m!=null?m.m_gameInstanceIdentifier:"");Array.Clear(hookEv,0,hookEv.Length);Array.Clear(hookTry,0,hookTry.Length);Array.Clear(hookIn,0,hookIn.Length);Array.Clear(hookUp,0,hookUp.Length);caQuartersOf=null;caQuarters.Clear();hookTried=-1;caRematch=null;caRep=-1;
   caClasses=new bool[4];foreach(VehicleInfo v in Cars()){CarFacts f=CarBook.Of(v);if(f!=null&&f.Class>=0&&f.Class<4)caClasses[f.Class]=true;}
   hookHue=new Color32[hookEv.Length];for(int i=0;i<hookHue.Length;i++)hookHue[i]=RmHookmen.Colour(i);
   if(RmDays.Begin(Career,DateTime.Now,Police))CareerDirty=true;}
  // The streets that can be driven to from here, sorted by the part of town they are in. (once for each reading of the streets)
  void CaQuarters(){if(caQuartersOf==graph||graph==null)return;caQuartersOf=graph;caQuarters.Clear();int here=graph.Nearest(me.C.P);if(here<0)return;graph.Spread(here,1e9f);List<int> l=new List<int>();foreach(int n in graph.Reached)if(graph.Open(n)>2)l.Add(n);if(l.Count<4){l.Clear();l.AddRange(graph.Reached);}
   DistrictManager dm=DistrictManager.instance;caQuarters=RmQuarters.Of(graph.P,l,p=>dm.GetDistrict(p),d=>dm.GetDistrictName(d));}
  RmQuarter HookHome(int n){CaQuarters();CareerDirty=true;return RmQuarters.Home(Career,caCity,n,caQuarters);}
  // "in Old Harbour", "on the north side"
  string HookWhere(int n){if(n<0||n>=hookIn.Length)return "";if(hookIn[n]==null){RmQuarter q=HookHome(n);hookIn[n]=q==null?"in town":(q.Key.Length>1&&q.Key[0]=='c'&&q.Key!="c8"?"on ":"in ")+q.Name;}return hookIn[n];}
  // A car of the city by class and category, always the same one for the same seed; the nearest there is when there is none.
  static VehicleInfo CaPick(int cl,int kind,int seed){List<VehicleInfo> best=new List<VehicleInfo>();int least=int.MaxValue;bool bike=kind==(int)CarKind.SportBike||kind==(int)CarKind.Chopper;
   List<VehicleInfo> fast=Fast();for(int i=0;i<fast.Count;i++){VehicleInfo v=fast[i];CarFacts f=fastFacts[i];if(f==null)continue;int far=Math.Abs(f.Class-cl)*10+(kind>=0&&(int)f.Kind!=kind?3:0)+(f.Bike&&!bike?100:0);if(far<least){least=far;best.Clear();}if(far==least)best.Add(v);}
   if(best.Count==0)return null;best.Sort((a,b)=>string.CompareOrdinal(a.name,b.name));return best[(seed&0x7fffffff)%best.Count];}
  RmRules HookRules(int n){RmHookman h=RmHookmen.At(n);VehicleInfo v=CaPick(h.Class,(int)h.Kind,4099+n*31);RmFoe[] f=new RmFoe[1+h.Others];f[0]=new RmFoe{Name=h.Nick,Model=v!=null?v.name:"",B=RmHookmen.Build(n),Talent=RmHookmen.Talent(Career,n,Skill),Boss=true};for(int i=1;i<f.Length;i++)f[i]=new RmFoe();return new RmRules{Tag="boss:"+n,Class=h.Class,Foes=f,Pay=1.5f};}
  // Their race: in the part of town they live in, by the same streets for as long as those are there.
  RmEvent HookEvent(int n){if(hookEv[n]!=null)return hookEv[n];RmHookman h=RmHookmen.At(n);RmQuarter q=HookHome(n);RmEvent e=null;
   if(q!=null&&q.Nodes.Count>0){System.Random r=new System.Random(RmQuarters.Seed(caCity)/2+n*101+hookTry[n]*7);for(int t=0;t<18&&e==null;t++){int at=q.Nodes[r.Next(q.Nodes.Count)];if(NearGarage(graph.P[at],30f)||t<12&&CaTaken(graph.P[at],70f))continue;e=RmEvent.Make(graph,at,t<9?h.Race:t<14?RmKind.Sprint:RmKind.Dash,h.Length*(t<9?1f:.7f),r);}}
   if(e==null)foreach(RmEvent o in events)if(o.Own==null&&Anybody(o.R??RmRules.None)){e=new RmEvent{Kind=o.Kind,Cp=o.Cp,Laps=o.Laps,Start=o.Start,Length=o.Length,Facing=o.Facing};break;} /* (a town too small for a race of its own: one that is there) */
   if(e==null)return null;e.Name=h.Nick+(h.Nick.EndsWith("s",StringComparison.Ordinal)?"' ":"'s ")+RmEvent.KindNames[(int)e.Kind].ToLowerInvariant();e.R=HookRules(n);return hookEv[n]=e;}
  bool CaTaken(Vector3 p,float r){foreach(RmEvent o in events)if((o.Start-p).sqrMagnitude<r*r)return true;return false;}
  RmEvent CaRematch(string name){if(graph==null)return null;int here=graph.Nearest(me.C.P);if(here<0)return null;graph.Spread(here,1800f);List<int> l=new List<int>();foreach(int k in graph.Reached)if(graph.Open(k)>2&&graph.Dist(k)>220f)l.Add(k);RmEvent e=null;
   for(int t=0;t<12&&e==null&&l.Count>0;t++){int at=l[rnd.Next(l.Count)];if(NearGarage(graph.P[at],30f)||t<8&&CaTaken(graph.P[at],70f))continue;e=RmEvent.Make(graph,at,t<6?RmKind.Sprint:RmKind.Dash,3000f,rnd);}
   if(e==null)return null;e.Name="Rematch: "+name;e.R=new RmRules{Tag="rival:"+name,Foes=new[]{new RmFoe{Name=name,Talent=.6f}},Pay=1.3f};return e;}
  partial void OnEvents_Career(){try{CareerCity();if(RmDays.Begin(Career,DateTime.Now,Police))CareerDirty=true;if(hookTried>=0){hookEv[hookTried]=null;hookTry[hookTried]++;hookTried=-1;} /* (its streets were gone: others) */
    int up=0;for(int n=0;n<hookEv.Length;n++){hookUp[n]=up<6&&RmHookmen.Shows(Career,n);if(!hookUp[n])continue;RmEvent e=HookEvent(n);if(e==null){hookUp[n]=false;continue;}up++;events.Add(e);}
    string name=RmMemory.Rematch(Career);caRematch=name.Length>0?CaRematch(name):null;if(caRematch!=null)events.Add(caRematch);
    int rank=League.RankOf(League.PlayerKey);if(rank>0&&RmFigs.Num(Career,"topten")==0){Career.Set("fig.topten",1);CareerDirty=true;}}catch(Exception ex){CareerFault(ex);}}
  // (the beams are coloured by the sort of race: on the map a hookman is a bigger dot in their own colour)
  partial void OnMap_Career(){if(phase!=Phase.Roam||hookHue==null)return;for(int n=0;n<hookUp.Length;n++)if(hookUp[n]&&hookEv[n]!=null)map.Dot(hookEv[n].Start,7f,hookHue[n],true);if(caRematch!=null)map.Dot(caRematch.Start,6.5f,new Color32(255,70,50,255),true);}

  partial void OnEnter_Career(){try{CareerCity();caWords.Clear();caWordAt=Time.realtimeSinceStartup+3f;caDrove=0f;caTop=caTopKept=0f;caHook=caMate=-1;caKeys=null;caRival="";CaDues(false);CaLeague();int n;CaWhisper(RmHookmen.Next(Career,HookWhere,out n,caClasses));}catch(Exception ex){CareerFault(ex);}}
  partial void OnLeave_Career(){CaDrove();CaLeague();SaveShop();CareerDirty=true;caWords.Clear();caOf=null;caQuartersOf=null;caQuarters.Clear();Array.Clear(hookEv,0,hookEv.Length);caRematch=null;careerPage=null;caDressed=null;caDressedKeys=caKeys=null;}

  // ---- the player in the city's league ----
  League.PlayerCard CaCard(){return new League.PlayerCard{Name=PlayerName,Car=me!=null?GarageWindow.Nice(MyOwn):"",Rep=Career.Rep,Races=RmFigs.Num(Career,"races"),Wins=RmFigs.Num(Career,"wins"),Podiums=RmFigs.Num(Career,"podiums"),Busts=RmFigs.Num(Career,"busts"),Streak=RmFigs.Num(Career,"streak"),Cash=Shop.Cash,Top=RmFigs.Real(Career,"top"),Drift=RmFigs.Real(Career,"drift"),Air=RmFigs.Real(Career,"jump")};}
  void CaLeague(){if(RmFigs.Num(Career,"races")<1&&Career.Rep<1)return;League.PlayerCard c=CaCard();SimulationManager.instance.AddAction(delegate{League.Player(c);});}
  static string CaShort(string s){s=(s??"").Trim();if(s.Length>14){int i=s.IndexOf(' ');if(i>0)s=s.Substring(0,i);if(s.Length>14)s=s.Substring(0,14);}return s;}

  // ---- who is in a race: before it is set up (StartRace) ----
  partial void Dress_Career(RmEvent e,ref RmRules q,ref bool go);
  RmRules caDressed;uint[] caDressedKeys;int caDressedMate=-1;string caDressedWord="";
  int CaClass(){CarFacts f=CarBook.Of(MyOwn);return f!=null?f.Class:0;}
  // What a crew mate can be paid from: the wage of a race that has hardly begun comes back when another one is started.
  int CaPurse(){return Shop.Cash+(CaUnbegun?caPaid:0);}
  bool CaUnbegun{get{return race!=null&&(phase==Phase.Count||phase==Phase.Race&&race.Time<6f);}}
  // How many others an ordinary race has, and which mate rides along (null: none, no room, or no money for them).
  int CaGrid(RmKind k,RmRules q,out RmMate mate){mate=RmCrew.On(Career);bool with=mate!=null&&(Shop.Free||CaPurse()>=mate.Wage);int n=RmCrew.Seats(k,q.Rivals>=0?q.Rivals:Rivals,ref with);if(!with)mate=null;return n;}
  partial void Dress_Career(RmEvent e,ref RmRules q,ref bool go){caDressed=null;caDressedKeys=null;caDressedMate=-1;caDressedWord="";try{CareerCity();
    int hook=RmHookmen.In(q.Tag);if(hook>=0){RmHookman h=RmHookmen.At(hook);if(!RmHookmen.Fits(CaClass(),h.Class,caClasses)){go=false;if(phase==Phase.Done)ToRoam();Popup(h.Nick.ToUpperInvariant()+" ONLY RACES CLASS "+CarBook.Classes[h.Class]+(h.Class>0?" OR BELOW":"")+": TAKE ANOTHER CAR",3.5f,CareerRed);return;}q=HookRules(hook);hookTried=hook;return;}
    float sk=Mathf.Clamp01(q.Skill>=0f?q.Skill:Skill);
    if(q.Tag.StartsWith("rival:",StringComparison.Ordinal)){RmRules own=q.Copy();string name=q.Tag.Substring(6);own.Foes=new[]{new RmFoe{Name=name,Talent=Mathf.Clamp01(sk*.9f+.05f+RmMemory.Edge(Career,name))}};q=own;return;}
    if(!Anybody(q))return; /* (somebody else's race: they know who is in it) */
    RmMate mate,on=RmCrew.On(Career);int all=CaGrid(e.Kind,q,out mate);if(all<1)return; /* (alone, by its kind or by the settings) */
    if(on!=null&&mate==null&&e.Kind!=RmKind.Duel)CaTell(on.Name.ToUpperInvariant()+" STAYS HOME: NO MONEY FOR THE WAGE",CareerRed);
    int others=mate!=null?all-1:all;List<string> names=RmMemory.Field(Career,Names,others,rnd);RmFoe[] f=new RmFoe[all];uint[] keys=new uint[all];
    for(int i=0;i<others;i++)f[i]=new RmFoe{Name=names[i],Talent=Mathf.Clamp01(sk*.9f+.24f*(float)rnd.NextDouble()-.07f+RmMemory.Edge(Career,names[i]))};
    // now and then one of the city's own ten best is there
    Profile[] list=League.Blacklist;if(others>1&&list.Length>0&&rnd.NextDouble()<.45){int k=rnd.Next(list.Length);Profile p=list[k];string s=CaShort(p.Name);if(p.Key!=League.PlayerKey&&s.Length>0&&!names.Contains(s)&&s!=PlayerName&&Array.IndexOf(Names,s)<0){f[others-1]=new RmFoe{Name=s,Talent=Mathf.Clamp01(sk*.9f+.06f+.012f*(10-k)+p.Skill)};keys[others-1]=p.Key;caDressedWord=s+", number "+(k+1)+" of the city's own racers, is in this one.";}}
    if(mate!=null){VehicleInfo v=CaPick(q.Class>=0?q.Class:CaClass(),CaBike()?(int)CarBook.Of(MyOwn).Kind:(int)mate.Kind,911+mate.N*131);f[all-1]=new RmFoe{Name=mate.Name,Model=v!=null?v.name:"",B=RmCrew.Build(Career,mate.N),Talent=RmCrew.Skill(Career,mate.N),Mate=true};caDressedMate=mate.N;}
    RmRules mine=q.Copy();mine.Foes=f;q=mine;caDressed=mine;caDressedKeys=keys;}catch(Exception ex){CareerFault(ex);}}
  bool CaBike(){CarFacts f=CarBook.Of(MyOwn);return f!=null&&f.Bike;}

  // ---- a race: on the grid ----
  // caTag: what each runner of the race is, by their number: a caught one may be towed away long before it is over. caHurt and the rest of them go by that number too. caPaid: the wage that was taken.
  int caHook=-1,caMate=-1,caClass,caKind,caPaid;uint[] caKeys;string caRival="";readonly string[] caTag=new string[8];readonly float[] caHurt=new float[8],caRest=new float[8];readonly Vector3[] caGoWas=new Vector3[8];readonly bool[] caRammed=new bool[8];Vector3 caGo;
  partial void OnRace_Career(){try{hookTried=-1;caHook=RmHookmen.In(rules.Tag);caRival=rules.Tag.StartsWith("rival:",StringComparison.Ordinal)?rules.Tag.Substring(6):"";caMate=-1;caKeys=null;Array.Clear(caTag,0,8);string word="";caPaid=0;if(caDressed!=null&&caDressed.Foes!=null&&ReferenceEquals(caDressed.Foes,rules.Foes)){ /* (the rules themselves are a copy by now: Staked) */caMate=caDressedMate;caKeys=caDressedKeys;word=caDressedWord;}
    CarFacts mine=CarBook.Of(MyOwn);caClass=RmChoice.Counted(mine!=null?mine.Class:0,rules.Class);caKind=mine!=null?(int)mine.Kind:-1;
    if(caMate>=0){int was=Shop.Cash;Shop.Spend(RmCrew.All[caMate].Wage);caPaid=was-Shop.Cash;CareerDirty=true;}
    for(int i=0;i<field.Count;i++)if(field[i].Runner>0&&field[i].Runner<8)caTag[field[i].Runner]=field[i].Tag;
    for(int k=0;k<8;k++){caHurt[k]=0f;caRest[k]=0f;caRammed[k]=false;caGoWas[k]=Vector3.zero;}caGo=Vector3.zero;
    string nem=RmMemory.Nemesis(Career),said="";int from=rnd.Next(Math.Max(1,field.Count));
    for(int i=0;i<field.Count;i++){Ride r=field[(from+i)%field.Count];if(r.Pilot==null)continue;if(r.Tag=="boss"&&caHook>=0)r.Pilot.Be(RmHookmen.At(caHook).Nature,r.Talent);else if(r.Tag=="mate"&&caMate>=0)r.Pilot.Be(RmCrew.All[caMate].Nature,r.Talent);
     else if(Array.IndexOf(Names,r.Name)>=0){if(RmMemory.Of(Career,r.Name).Mood<=-30)r.Pilot.Aggro=Mathf.Clamp01(r.Pilot.Aggro+.35f);if(said.Length==0||r.Name==nem){string s=RmMemory.Line(Career,r.Name,r.Name==caRival,rnd.Next(1000));if(s.Length>0)said=r.Name+": \""+s+"\"";}}}
    if(caHook>=0){RmHookman h=RmHookmen.At(caHook);said=h.Nick+": \""+h.Before+"\"";}else if(word.Length>0&&(said.Length==0||nem.Length==0))said=word;
    if(said.Length>0)HudSay(said,0);}catch(Exception ex){CareerFault(ex);}}

  // ---- while driving ----
  bool caDue;float caDrove,caTop,caTopKept,caTopRest;
  void CaDrove(){if(caDrove<1f)return;float m=caDrove;caDrove=0f;RmFigs.Metres(Career,m);caDid.Clear();RmDays.Did(Career,RmDeed.Metres,m,caDid);CaGive(caDid,false);CareerDirty=true;}
  partial void OnFrame_Career(float dt){try{float v=me.C.Speed;if(v<200f&&phase!=Phase.Count)caDrove+=v*dt;if(caDrove>=1000f)CaDrove();
    if(me.C.Grounded&&v>caTop&&v<200f)caTop=v;caTopRest-=dt;if(caTopRest<=0f&&caTop>caTopKept+.3f&&caTop>30f){caTopRest=2f;caTopKept=caTop;if(RmFigs.Best(Career,"top",caTop))CareerDirty=caDue=true;caDid.Clear();RmDays.Did(Career,RmDeed.TopSpeed,caTop,caDid);CaGive(caDid,false);}
    if(caDue||Career.Rep!=caRep)CaDues(false); /* (whoever gave it) */
    if(phase==Phase.Race)CaRams(dt);if(caWords.Count>0)CaWords();}catch(Exception ex){CareerFault(ex);}}
  // Who the player runs into: a rival who is suddenly dented, right beside the player, who was the one driving at them. (by how both went the frame before: the knock itself changes that)
  void CaRams(float dt){for(int i=0;i<field.Count;i++){Ride r=field[i];int k=r.Runner;if(k<1||k>7)continue;float hurt=r.C.Damage;caRest[k]-=dt;if(hurt>caHurt[k]+.002f&&caRest[k]<=0f&&r.Tag!="mate"){Vector3 d=r.C.P-me.C.P;d.y=0f;float far=d.magnitude;if(far>.5f&&far<(r.C.S.Size.z+me.C.S.Size.z)*.5f+1.2f){d/=far;float mine=Vector3.Dot(caGo,d),theirs=-Vector3.Dot(caGoWas[k],d);if(mine+theirs>4f&&mine>theirs)CaRammed(r,k,mine+theirs>13f);}}caHurt[k]=hurt;caGoWas[k]=r.C.V;}caGo=me.C.V;}
  void CaRammed(Ride r,int k,bool hard){caRest[k]=2.5f;bool first=!caRammed[k];caRammed[k]=true;if(Array.IndexOf(Names,r.Name)<0)return;RmMemory.Rammed(Career,r.Name,hard);CareerDirty=true;if(first)Popup(r.Name.ToUpperInvariant()+" WILL REMEMBER THAT",1.6f,CareerRed);}
  // One of them was taken out by the player (in a race or about town). The knock that did it may be counted already, or is about to be: it is one and the same.
  void CaTook(string name){if(Array.IndexOf(Names,name)<0)return;int k=-1;if(race!=null)for(int i=1;i<race.Who.Length&&i<8;i++)if(race.Who[i].Name==name)k=i;RmMemory.Downed(Career,name,k>0&&caRest[k]>0f);if(k<0)return;caRest[k]=2.5f;bool first=!caRammed[k];caRammed[k]=true;if(first)Popup(HudUpper(name)+" WILL REMEMBER THAT",1.6f,CareerRed);}
  static bool CaCrew(string name){foreach(RmMate m in RmCrew.All)if(m.Name==name)return true;return false;}

  // ---- it is over ----
  partial void OnOver_Career(RmWhy why,int place){try{
    if(why==RmWhy.Forfeit&&CaUnbegun){Shop.Cash=Math.Min(RmGarage.MostCash,Shop.Cash+caPaid);caPaid=0;caMate=-1;return;} /* (it never really began) */
    CaDrove();RmCareer c=Career;int n=race.Who.Length,won2=0;bool done=why==RmWhy.Finished,ran=done||why==RmWhy.KnockedOut,win=done&&place==1&&n>1;RmFigs.Add(c,"races");RmFigs.Add(c,"r"+caClass);if(won>0)RmFigs.Add(c,"earned",won);caOver.Clear();
    bool[] shown=new bool[hookEv.Length];for(int i=0;i<shown.Length;i++)shown[i]=RmHookmen.Shows(c,i);
    if(win){RmFigs.Add(c,"wins");RmFigs.Add(c,"w"+caClass);RmFigs.Add(c,"streak");int s=RmFigs.Num(c,"streak");RmFigs.Best(c,"best",s);won2=RmRep.Streak(s,won);if(won2>0)caOver.Add(new RmReward{Text=s+" WINS IN A ROW",Cash=won2});}
    else if(n>1){c.Set("fig.streak",0);RmDays.Broke(c);if(ran&&place<=3&&n>3)RmFigs.Add(c,"podiums");} /* (ran: knocked out as the third of six is third) */
    if(ran){int rep=RmRep.Race(place,n,caClass);RmRep.Gain(c,rep);notes.Add("+"+rep+" REP");}
    if(caHook>=0)CaHookOver(win,why,caOver);else if(win)RmHookmen.Won(c,caClass,caClasses);
    if(why!=RmWhy.Forfeit){CaRivals(ran,place);CaMateOver(n,why);CaContract(ran?place:0,n);}
    CaGive(caOver,true);
    for(int i=0;i<shown.Length;i++)if(!shown[i]&&RmHookmen.Shows(c,i)){RmHookman h=RmHookmen.At(i);CaTell("A HOOKMAN IN TOWN: "+h.Nick.ToUpperInvariant()+", "+HookWhere(i).ToUpperInvariant(),CareerBlue,3.2f);notes.Add("New hookman: "+h.Nick+", "+HookWhere(i));}
    CaMet(ran?place:0,why!=RmWhy.Forfeit);CaDues(true);
    if(caHook<0&&why!=RmWhy.Forfeit&&notes.Count<8){int at;notes.Add(RmHookmen.Next(c,HookWhere,out at,caClasses));}}catch(Exception ex){CareerFault(ex);}}
  void CaHookOver(bool win,RmWhy why,List<RmReward> got){RmHookman h=RmHookmen.At(caHook);if(!win){if(why!=RmWhy.Forfeit){HudSay(h.Nick+": \""+h.Beat+"\"",0);notes.Add(h.Nick+": \""+h.Beat+"\"");}return;}if(RmHookmen.Beaten(Career,h.N))return;
   bool opened=RmHookmen.Win(Career,h.N);hookUp[h.N]=false;RmFigs.Add(Career,"hooks");if(RmHookmen.Done(Career))RmFigs.Add(Career,"tours");HudSay(h.Nick+": \""+h.Lost+"\"",0);notes.Add(h.Nick+": \""+h.Lost+"\"");got.Add(new RmReward{Text=h.Nick.ToUpperInvariant()+" BEATEN",Cash=RmHookmen.Cash(h.Class),Rep=RmHookmen.Rep(h.Class)});
   if(opened){string s="CLASS "+CarBook.Classes[Career.Open]+" IS OPEN";Popup(s,4f,CareerGold,true);if(caClasses[Career.Open]){CaTell(s+": FASTER CARS AT THE CAR SHOPS",CareerGold,3.5f);notes.Add("Class "+CarBook.Classes[Career.Open]+" is open: faster cars at the car shops");}else notes.Add("Class "+CarBook.Classes[Career.Open]+" is open. This city has no such cars: its hookmen race against yours");}
   Did(RmDeed.BossBeaten,h.Class+1,h.Nick);}
  // (everybody who was on the grid, also who has been towed away since: by the race's own list, not by the cars. ran: the player got as far as `place`)
  void CaRivals(bool ran,int place){string nem=RmMemory.Nemesis(Career);bool there=false;
   for(int k=1;k<race.Who.Length&&k<8;k++){RmRunner w=race.Who[k];if(caTag[k]=="boss"||caTag[k]=="mate"||Array.IndexOf(Names,w.Name)<0)continue;bool ahead=ran&&place<w.Place;RmMemory.Raced(Career,w.Name,ahead,!caRammed[k]);if(w.Name==nem)there=true;
    if(w.Name!=caRival||w.Name!=nem)continue; /* (settled long ago: the same two for the fun of it) */
    if(RmMemory.Settle(Career,w.Name,ahead)){caOver.Add(new RmReward{Text="SETTLED WITH "+w.Name.ToUpperInvariant(),Cash=1500,Rep=60});there=false;Untag(current);}else notes.Add(w.Out?"Nobody won the rematch with "+w.Name+". It isn't over.":w.Name+" won the rematch. It isn't over.");}
   if(caRival.Length>0)return;string now=RmMemory.Pick(Career,Names);if(now!=nem&&now.Length>0){CaTell("IT HAS GOT PERSONAL: "+now.ToUpperInvariant(),CareerRed,3f);notes.Add("It has got personal with "+now);there=false;}
   if(there&&RmMemory.Rematch(Career).Length==0){RmMemory.Ask(Career,nem);CaTell(nem.ToUpperInvariant()+" WANTS A REMATCH",CareerRed,3f);notes.Add(nem+" wants a rematch: just the two of you");}}
  void CaMateOver(int n,RmWhy why){if(caMate<0)return;RmMate m=RmCrew.All[caMate];RmRunner w=null;for(int k=1;k<race.Who.Length&&k<8;k++)if(caTag[k]=="mate")w=race.Who[k];if(w==null)return;int place=w.Done>=0f&&!w.Out?w.Place:0,pay=RmCrew.Rode(Career,m.N,place,Mathf.RoundToInt(RmTune.Prize(current.Length,n-1,rules.Skill>=0f?rules.Skill:Skill,1)*rules.Pay));
   if(pay>0){caOver.Add(new RmReward{Text=m.Name.ToUpperInvariant()+" WON FOR THE CREW",Cash=pay});Did(RmDeed.MateWon,1f,m.Name);}}
  void CaContract(int place,int n){if(n<2)return;RmContract d;int k=RmContracts.Ran(Career,place,caKind,(int)current.Kind,out d);if(k==2)caOver.Add(new RmReward{Text=d.Name.ToUpperInvariant()+" PAYS UP",Cash=d.Pay,Rep=d.Rep});else if(k==3){CaTell("CONTRACT LOST: "+d.Name.ToUpperInvariant(),CareerRed);notes.Add("The contract with "+d.Name+" is lost");}else if(k==1)notes.Add(d.Name+": "+d.Got+" of "+d.Need+", "+(d.Within-d.Ran)+(d.Within-d.Ran==1?" race":" races")+" left");}
  // Both sides of it go into the city's own table.
  void CaMet(int place,bool ran){if(!ran||caKeys==null){CaLeague();return;}List<League.Met> met=new List<League.Met>();Profile[] list=League.Blacklist;for(int k=0;k<caKeys.Length&&k+1<race.Who.Length;k++){if(caKeys[k]==0u)continue;RmRunner w=race.Who[k+1];met.Add(new League.Met{Key=caKeys[k],Place=RmRace.Stood(w)});
     if(place>0&&place<w.Place)foreach(Profile p in list)if(p.Key==caKeys[k]&&p.Rep>Career.Rep){RmRep.Gain(Career,30);notes.Add(w.Name+", one of the city's ten best, beaten: +30 REP");}}
   if(met.Count==0){CaLeague();return;}League.PlayerCard c=CaCard();League.Met[] m=met.ToArray();SimulationManager.instance.AddAction(delegate{League.PlayerRan(c,place,m);});}

  // ---- the police, and everything else that counts ----
  // (met: they had seen the player at all. A call nobody came to is no escape: not here, nor for the day's challenges, which hear of it right after this)
  bool caMet;
  partial void OnEscaped_Career(int level,float time,bool met){try{caMet=met;if(!met)return;RmFigs.Add(Career,"escapes");RmFigs.Best(Career,"escbest",level);RmRep.Gain(Career,RmRep.Escape(level));CareerDirty=true;}catch(Exception ex){CareerFault(ex);}}
  partial void OnBusted_Career(int level){try{RmFigs.Add(Career,"busts");RmRep.Gain(Career,RmRep.Busted);CareerDirty=true;}catch(Exception ex){CareerFault(ex);}}
  // (also called inside the cars' steps, and with the mode off: only counts and pays. Metres and top speed are measured here, in OnFrame: nobody else's count)
  partial void OnDid_Career(RmDid d){try{RmCareer c=Career;switch(d.What){
     case RmDeed.Metres:case RmDeed.TopSpeed:return;case RmDeed.Escape:if(!caMet)return;break;
     case RmDeed.Drift:caDue|=RmFigs.Best(c,"drift",d.Much);break;case RmDeed.Jump:caDue|=RmFigs.Best(c,"jump",d.Much);break;case RmDeed.Combo:caDue|=RmFigs.Best(c,"combo",d.Much);RmRep.Gain(c,RmRep.Combo(d.Much));break;
     case RmDeed.NearMiss:RmFigs.Add(c,"near");break;case RmDeed.Smash:RmFigs.Add(c,"smash");break;
     case RmDeed.Takedown:if(CaCrew(d.About))return; /* (nothing to be proud of) */RmFigs.Add(c,"takedowns");RmRep.Gain(c,4);CaTook(d.About);break;
     case RmDeed.CupWon:RmFigs.Add(c,"cups");RmRep.Gain(c,150);break;case RmDeed.PinkWon:RmFigs.Add(c,"pinks");RmRep.Gain(c,80);break;case RmDeed.GhostBeaten:RmRep.Gain(c,15);break;case RmDeed.Found:RmRep.Gain(c,8);break;case RmDeed.CityChase:RmRep.Gain(c,20);break;case RmDeed.Meet:RmRep.Gain(c,8);break;case RmDeed.SpeedTrap:RmRep.Gain(c,4);break;}
    caDid.Clear();RmDays.Did(c,d.What,d.Much,caDid);CaGive(caDid,phase==Phase.Done);CareerDirty=true;}catch(Exception ex){CareerFault(ex);}}
 }
}
