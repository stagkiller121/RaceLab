using System;
using System.Collections.Generic;
using UnityEngine;
namespace CitiesStreetRacing {
 // v25: the police with new habits (their numbers: RacerModeHuntRules.cs): 25 officers with ranks and ways of their own, 26 a car
 // they know until it looks different, 27 rolling roadblocks, 28 a search street by street, 29 hiding places (engine and lights
 // off: N), 30 a detective who sets traps, 31 a force as strong as the city's budget and stations. Each has its switch (RmMore).
 public sealed partial class RacerMode {
  sealed partial class Ride {internal RmOfficer Officer;internal int Task=-1;internal bool Off;} // Task: the corner it is looking at (RmSearch); Off: its engine
  int huntErrors;void HuntBad(string what,Exception ex){if(huntErrors++<6)Debug.LogWarning("[RaceLab] Racer mode, police ("+what+"): "+ex);}
  readonly HashSet<int> officersOut=new HashSet<int>();readonly HashSet<int> tasks=new HashSet<int>();readonly RmSearch search=new RmSearch();bool searching,searchSaid;float huntAt,boxLeft,boxWait=12f;Ride boss;
  partial void OnEnter_Hunt(){forceCars=null;carSaid=false;boxLeft=0f;boxWait=12f;searching=false;trapIn=-1f;trapOn=false;hideKind=0;hiddenNow=false;strengthAt=-99f;boss=null;}
  partial void OnLeave_Hunt(){if(me!=null)me.Off=false;searching=false;}

  // ---- 25 ----
  void OfficerFor(Ride r,Ride quarry){if(!RmMore.On(Mo.Officers)){r.Officer=null;return;}officersOut.Clear();for(int i=0;i<cops.Count;i++)if(cops[i].Officer!=null)officersOut.Add(cops[i].Officer.N);r.Officer=RmOfficer.For(Math.Max(1,quarry.Law.Level),officersOut,rnd.NextDouble());if(r.Hunter!=null)r.Hunter.Nerve=r.Officer.Nerve;}
  float HuntFar(Ride c){float f=c.Officer!=null?c.Officer.Far:420f;return f*f;}
  int HuntTries(Ride c){return c.Officer!=null?c.Officer.Tries:3;}
  int OffNote(RmOfficer o,bool got){return Career.Num((got?"off.g":"off.l")+o.N);}
  Ride Nearest_(){Ride b=null;float bd=1e9f;for(int i=0;i<cops.Count;i++){Ride c=cops[i];if(c.Quarry!=me||c.Officer==null||c.Posted>0f)continue;float d=(c.C.P-me.C.P).sqrMagnitude;if(d<bd){bd=d;b=c;}}return b;}
  // One line about whoever has just got close, once a chase for each of them that matters.
  void OfficerWords(){Ride n=Nearest_();if(n==null||n==boss||!n.SeesIt||(n.C.P-me.C.P).sqrMagnitude>45f*45f)return;bool was=boss!=null;boss=n;RmOfficer o=n.Officer;if(was&&o.Rank<2&&o.Habit!=RmOffWay.Stubborn)return;int lost=OffNote(o,false);carSaid=true;HudSay(o.Called+" is on you"+(RmMore.On(Mo.CopCars)?" in "+CopWords(n):"")+": "+RmOfficer.Ways[(int)o.Habit]+(lost>0?", and you have got away "+lost+(lost==1?" time":" times"):""),0);}

  // v27: what they drive, once a chase also when no officer has anything to say.
  bool carSaid;static string CopWords(Ride r){return CarBook.DutyWords(CarBook.Duty(r.Info),RmPatrol.Letter(r.C.S));}
  void CarWords(){if(carSaid||!RmMore.On(Mo.CopCars)||hintT>0f)return;for(int i=0;i<cops.Count;i++){Ride c=cops[i];if(c.Quarry!=me||c.Posted>0f||!c.SeesIt||(c.C.P-me.C.P).sqrMagnitude>60f*60f)continue;carSaid=true;string mine=RmPatrol.Letter(me.C.S);int own=RmTune.Rating(me.C.S),its=RmTune.Rating(c.C.S);HudSay("Behind you: "+CopWords(c)+". Yours is class "+mine+(own>its+60?": you are faster, get out of their sight":own<its-60?": you can't outrun it, use the corners":": about the same"),0);return;}}

  // ---- 26 ---- (once every half second in free roam; the garage is where it changes)
  float knownAt;
  void KnownCar(float dt){if((knownAt-=dt)>0f)return;knownAt=1f;if(!RmMore.On(Mo.KnownCar)||Theirs)return;string n=OwnName,k="law.col."+n.Replace('=','~'),t="law.top."+n.Replace('=','~');float b=Shop.Wanted(n);string was=Career.Get(k);Color now=me.Paint;
   if(b>=RmBounty.From(1)){if(b>Career.Real(t)){Career.Set(t,Mathf.Round(b));}if(was.Length==0){Career.Set(k,RmKnownCar.Write(now));CareerDirty=true;return;}}
   if(was.Length==0||!RmKnownCar.Other(was,now))return;Career.Set(k,null);Career.Set(t,null);CareerDirty=true;if(me.Law.Chased){Career.Set(k,RmKnownCar.Write(now));return;}if(b<1f)return;b*=RmKnownCar.Leaves;if(b<1f)Shop.Bounty.Remove(n);else Shop.Bounty[n]=b;tagLevel=wantedWas=RmBounty.Level(b);cashDirty=true;Popup("NEW COLOR: THE POLICE LOOK FOR ANOTHER CAR",3f,PoliceBlue);}
  // A car that was wanted isn't forgotten altogether while it looks the same.
  float KnownStays(string n){return RmMore.On(Mo.KnownCar)&&n!=null?RmKnownCar.Stays(Career.Real("law.top."+n.Replace('=','~'))):0f;}
  void KnownPlates(string n){Career.Set("law.col."+n.Replace('=','~'),null);Career.Set("law.top."+n.Replace('=','~'),null);}

  // ---- 27 ----
  readonly List<Ride> boxers=new List<Ride>();
  void Boxing(float dt){boxWait-=dt;bool was=boxLeft>0f;if(!RmMore.On(Mo.Boxes)){if(was)BoxEnd(20f);return;}boxers.Clear();for(int i=0;i<cops.Count;i++){Ride c=cops[i];if(c.Quarry==me&&c.Posted<=0f&&c.Hunter!=null&&(c.C.P-me.C.P).sqrMagnitude<65f*65f&&me.Law.Unseen<1.5f)boxers.Add(c);}
   if(!was){if(boxWait>0f||!me.Law.Chased||!RmRolling.May(me.Law.Level,me.C.Speed,99f,boxers.Count))return;Vector3 at,dir;float kerb;boxWait=1.5f;if(!Going(me)||!Ahead(12f,out at,out dir,out kerb)||kerb<RmRolling.Wide)return;boxLeft=RmRolling.Long;Popup("ROLLING ROADBLOCK: THEY ARE BOXING YOU IN",2.4f,new Color(1f,.75f,.3f));}
   else{boxLeft-=dt;if(!me.Law.Chased||RmRolling.Over(me.C.Speed,boxers.Count,boxLeft)){BoxEnd(me.C.Speed<RmRolling.Slow?14f:26f+12f*(float)rnd.NextDouble());return;}}
   float[] a=new float[boxers.Count],x=new float[boxers.Count];for(int i=0;i<a.Length;i++){Vector3 d=boxers[i].C.P-me.C.P;a[i]=Vector3.Dot(d,me.C.Forward);x[i]=Vector3.Dot(d,me.C.Right);}CopRole[] r=RmRolling.Places(a,x);for(int i=0;i<r.Length;i++){boxers[i].Hunter.Role=r[i];boxers[i].Hunter.Box=true;}}
  void BoxEnd(float wait){boxLeft=0f;boxWait=wait;for(int i=0;i<cops.Count;i++)if(cops[i].Hunter!=null)cops[i].Hunter.Box=false;}

  // ---- 28 ----
  void Searching(float dt){RmWanted w=me.Law;if(!w.Chased||!w.Met||w.Unseen<RmSearch.After||!RmMore.On(Mo.Search)){if(searching){searching=false;for(int i=0;i<cops.Count;i++)cops[i].Task=-1;}return;}
   if(!searching){int n=graph.Nearest(me.SeenAt);if(n<0)return;searching=true;search.Begin();graph.Spread(n,420f);foreach(int k in graph.Reached)if(search.P.Count<160)search.Add(graph.P[k],graph.Dist(k));if(!searchSaid){searchSaid=true;HudSay("They have lost you and search the streets around the last place they saw you. Keep off them, or hide",0);}}
   search.T+=dt;tasks.Clear();for(int i=0;i<cops.Count;i++){Ride c=cops[i];if(c.Quarry!=me||c.Posted>0f)continue;search.See(c.C.P);if(!search.Done(c.Task))tasks.Add(c.Task);}
   for(int i=0;i<cops.Count;i++){Ride c=cops[i];if(c.Quarry!=me||c.Posted>0f||!search.Done(c.Task))continue;c.Task=search.Next(c.C.P,tasks);if(c.Task>=0)tasks.Add(c.Task);}}
  // Where a unit goes that doesn't see its racer. (as before: where that one was last seen, and on from there)
  Vector3 Look_(Ride c,Vector3 or){return searching&&c.Quarry==me&&c.Task>=0&&c.Task<search.P.Count?search.P[c.Task]:or;}

  // ---- 29 ----
  int hideKind;bool hiddenNow,hideSaid;float hideLook;Vector3 hideFor=new Vector3(0f,-9e3f,0f);
  internal bool EngineOff{get{return me!=null&&me.Off;}}
  bool HideKey(ushort press){return Input.GetKeyDown(KeyCode.N)||(press&0x40)!=0&&me.C.Speed<1.5f&&me.Law.Chased;}
  partial void OnKeys_Hunt(ushort press,ref RmInput i){try{if(!RmMore.On(Mo.Hiding)){me.Off=false;return;}if(HideKey(press)&&phase!=Phase.Count&&phase!=Phase.Race){if(me.Off){me.Off=false;Popup("ENGINE ON",1.2f,Color.white);}else if(me.C.Speed<3f){me.Off=true;Popup("ENGINE AND LIGHTS OFF",1.6f,new Color(.6f,.7f,1f));}else HudSay("Stop first, then switch the engine off",0);}
    if(!me.Off)return;if(i.Throttle>.25f||i.Nitro){me.Off=false;return;}float b=i.Brake;i=new RmInput{Hand=true,Brake=me.C.Speed>1f?b:0f,Steer=i.Steer};}catch(Exception ex){HuntBad("hiding",ex);}}
  void Hiding(float dt){hiddenNow=false;if(!RmMore.On(Mo.Hiding)||!me.Law.Chased&&!me.Off)return;if((hideLook-=dt)<=0f&&me.C.Speed<9f&&(me.C.P-hideFor).sqrMagnitude>1f){hideLook=.5f;hideFor=me.C.P;hideKind=HidePlace();}else if(me.C.Speed>=9f){hideKind=0;hideFor=new Vector3(0f,-9e3f,0f);}
   if(me.Law.Chased&&hideKind>0&&!me.Off&&me.Law.Unseen>1.2f&&!hideSaid){hideSaid=true;HudSay(byPad?"A good place to hide: stop and press the left stick, engine and lights off":"A good place to hide: stop and press N, engine and lights off",0);}
   if(!me.Law.Chased)return;hiddenNow=RmHidden.Hidden(hideKind,me.Off,me.C.Speed,me.Law.Unseen);if(hiddenNow){for(int i=0;i<cops.Count&&hiddenNow;i++)if(cops[i].Quarry==me&&(cops[i].C.P-me.C.P).sqrMagnitude<RmHidden.Eyes*RmHidden.Eyes)hiddenNow=false;}if(hiddenNow&&!wasHidden)Popup(RmHidden.Says[hideKind],2f,new Color(.6f,.9f,.7f));wasHidden=hiddenNow;}
  bool wasHidden;
  int HidePlace(){Vector3 p=me.C.P,f=me.C.Forward,r=me.C.Right,up=Vector3.up*1.6f;int parked=0;List<RmMover> l=city.Close;for(int i=0;i<l.Count;i++)if(l[i].Parked&&(l[i].P-p).sqrMagnitude<9f*9f)parked++;
   bool walls=!city.Sees(p+up,p+up+r*10f)&&!city.Sees(p+up,p+up-r*10f)||!city.Sees(p+up,p+up+f*10f)&&!city.Sees(p+up,p+up-f*10f);return RmHidden.Place(parked,walls,ParkingNear(p,24f));}
  static readonly Dictionary<BuildingInfo,bool> parks=new Dictionary<BuildingInfo,bool>();
  static bool ParkingNear(Vector3 at,float reach){try{BuildingManager bm=BuildingManager.instance;int x0=Mathf.Clamp((int)((at.x-reach-24f)/64f+135f),0,269),x1=Mathf.Clamp((int)((at.x+reach+24f)/64f+135f),0,269),z0=Mathf.Clamp((int)((at.z-reach-24f)/64f+135f),0,269),z1=Mathf.Clamp((int)((at.z+reach+24f)/64f+135f),0,269);
    for(int z=z0;z<=z1;z++)for(int x=x0;x<=x1;x++){ushort b=bm.m_buildingGrid[z*270+x];int guard=0;while(b!=0&&guard++<49152){ref Building d=ref bm.m_buildings.m_buffer[b];b=d.m_nextGridBuilding;BuildingInfo i=d.Info;if((d.m_flags&Building.Flags.Created)==0||i==null)continue;float w=Math.Max(i.m_cellWidth,i.m_cellLength)*4f+reach*.35f;Vector3 q=d.m_position-at;if(q.x*q.x+q.z*q.z>w*w||Math.Abs(q.y)>20f)continue;bool p;if(!parks.TryGetValue(i,out p)){string t="";try{t=i.GetUncheckedLocalizedTitle();}catch(Exception){}parks[i]=p=RmHidden.Parks(i.name)||RmHidden.Parks(t);}if(p)return true;}}}catch(Exception){}return false;}
  float HideReach{get{return hiddenNow?RmHidden.Reach:1f;}}

  // ---- 30 ----
  float trapIn=-1f;bool trapOn;
  partial void OnRace_Hunt(){try{trapIn=-1f;trapOn=false;me.Off=false;if(!Police||race==null||ProRace||!RmMore.On(Mo.Detective)||rules!=null&&rules.Tag!=null&&rules.Tag.StartsWith("own:",StringComparison.Ordinal))return;int since=Career.Add("det.since",1);if(rnd.NextDouble()<RmDetective.Trap(RmDetective.Stage(Career),since))trapIn=14f+18f*(float)rnd.NextDouble();}catch(Exception ex){HuntBad("a trap",ex);}}
  void Trap(float dt){if(trapIn<0f||phase!=Phase.Race||race==null)return;if((trapIn-=dt)>0f)return;if(me.Law.Chased){trapIn=-1f;return;}if(me.C.Speed<9f){trapIn=.5f;return;}trapIn=-1f;trapOn=true;Career.Set("det.since",0);Career.Add("det.traps",1);CareerDirty=true;me.Law.Down=0f;me.Law.Begin();me.Law.Level=Math.Max(me.Law.Level,RmDetective.Stage(Career));me.SendAt=6f;
   Popup("IT'S A TRAP! CALLOWAY KNEW THE ROUTE",3f,PoliceBlue,true);bool stood=Station()&&Block(me);if(!stood)Send(me);if(cops.Count<MostUnits)Send(me);if(RmDetective.Stage(Career)>=3)me.SpikeAt=6f;}
  partial void OnOver_Hunt(RmWhy why,int place){trapIn=-1f;}

  // ---- 31 ----
  float strength=1f,strengthAt=-99f;
  float Strength(){if(!RmMore.On(Mo.Budget))return 1f;float t=Time.realtimeSinceStartup;if(t-strengthAt<10f)return strength;strengthAt=t;try{int n=0;BuildingManager bm=BuildingManager.instance;FastList<ushort> l=bm.GetServiceBuildings(ItemClass.Service.PoliceDepartment);for(int i=0;i<l.m_size;i++)if((bm.m_buildings.m_buffer[l.m_buffer[i]].m_flags&(Building.Flags.Created|Building.Flags.Completed|Building.Flags.Deleted))==(Building.Flags.Created|Building.Flags.Completed))n++;
    int b=EconomyManager.instance.GetBudget(ItemClass.Service.PoliceDepartment,ItemClass.SubService.None,SimulationManager.instance.m_isNightTime),p=(int)DistrictManager.instance.m_districts.m_buffer[0].m_populationData.m_finalCount;strength=RmBudget.Strength(b,n,p);}catch(Exception){strength=1f;}return strength;}

  // ---- all of it ----
  partial void OnRules_Hunt(float dt){if(me==null||city==null||graph==null||!Police)return;try{Trap(dt);Hiding(dt);RmWanted w=me.Law;w.Stretch=!w.Chased?1f:(searching?1.35f:1f)*Patience();w.Quick=hiddenNow?RmHidden.Quick:1f;if((huntAt-=dt)>0f)return;huntAt=.5f;Boxing(.5f);Searching(.5f);if(w.Chased){OfficerWords();CarWords();}else{boss=null;carSaid=false;}}catch(Exception ex){HuntBad("the rules",ex);}}
  float Patience(){float k=1f;for(int i=0;i<cops.Count;i++){RmOfficer o=cops[i].Officer;if(cops[i].Quarry==me&&o!=null&&o.Habit==RmOffWay.Stubborn)k=Math.Max(k,1.25f+.05f*o.Rank);}return k;}
  partial void OnFrame_Hunt(float dt){try{KnownCar(dt);}catch(Exception ex){HuntBad("the car they know",ex);}}
  Ride HuntLast(){return boss!=null&&cops.Contains(boss)?boss:Nearest_();}
  partial void OnBusted_Hunt(int level){try{Ride n=HuntLast();if(n!=null&&n.Officer!=null){int lost=OffNote(n.Officer,false);Career.Add("off.g"+n.Officer.N,1);HudSay(n.Officer.Says(true,lost,0,rnd.Next()),0);}if(RmMore.On(Mo.Detective)){RmDetective.Busted(Career,trapOn);if(trapOn)notes.Add(RmDetective.Name+" had the route of this race. Her file on you gets thinner now that she has you");}trapOn=false;me.Off=false;BoxEnd(20f);CareerDirty=true;}catch(Exception ex){HuntBad("caught",ex);}}
  partial void OnEscaped_Hunt(int level,float time,bool met){try{BoxEnd(20f);if(!met){trapOn=false;return;}Ride n=HuntLast();if(n!=null&&n.Officer!=null){Career.Add("off.l"+n.Officer.N,1);HudSay(n.Officer.Says(false,OffNote(n.Officer,false),OffNote(n.Officer,true),rnd.Next()),0);}
    if(RmMore.On(Mo.Detective)){bool more=RmDetective.Escaped(Career,trapOn);if(trapOn)Popup("OUT OF CALLOWAY'S TRAP",2.4f,CareerGold);if(RmDetective.Closed(Career)){Shop.Pay(5000);cashDirty=true;RmRep.Gain(Career,500);CaTell("CALLOWAY'S CASE FALLS APART  +$5,000 AND 500 REP",CareerGold,4f);}else if(more)CaWhisper(RmDetective.Says(RmDetective.Stage(Career)));}trapOn=false;CareerDirty=true;}catch(Exception ex){HuntBad("away",ex);}}
  partial void OnMap_Hunt(){if(!searching)return;for(int i=0;i<cops.Count;i++){Ride c=cops[i];if(c.Quarry!=me||c.Task<0||c.Task>=search.P.Count)continue;map.Line(c.C.P,search.P[c.Task],2f,new Color32(110,150,255,110));}map.Named="They look here";map.Dot(me.SeenAt,5f,new Color32(110,150,255,200),false);}
  // On the menu's page "Police", under the rest.
  void HuntRows(RmPage p){if(RmMore.On(Mo.CopCars)){if(forceCars==null)Force_();p.Items.Add(RmItem.Heading("What the police drive"));p.Items.Add(RmItem.Text("Your car as it stands is class "+RmPatrol.Letter(me.C.S)+" ("+RmTune.Rating(me.C.S)+"). A police car is as good as its model. The more they want you, the better the cars they send, "+RmPatrol.Stages[1]+" from three stars on. Slower ones try to be where you are going: they come from ahead, block roads and lay spikes."));
    for(int i=0;i<forceCars.Count&&i<24;i++){VehicleInfo v=forceCars[i];CarFacts f=v==null?null:CarBook.Duty(v);if(f==null)continue;RmItem c=RmItem.Do(Ic.Siren,GarageWindow.Nice(v),null,"One of the police cars of this city.");c.Sub=CarBook.One[(int)f.Kind]+(f.Brand.Length>0?", "+f.Brand:"")+", "+RmPatrol.Stages[0]+": "+Mathf.RoundToInt(Stock(v,true).Top*(Mph?2.23694f:3.6f))+(Mph?" mph":" km/h");c.Side="Class "+RmPatrol.Letter(Stock(v,true))+" ("+forceRated[i]+")";p.Items.Add(c);}}
   if(RmMore.On(Mo.Budget)){p.Items.Add(RmItem.Heading("The city's police"));p.Items.Add(RmItem.Text("They are "+RmBudget.Word(Strength())+". Their budget and the number of stations decide how many come and how fast."));}
   if(RmMore.On(Mo.Detective)){int s=RmDetective.Stage(Career);p.Items.Add(RmItem.Heading(RmDetective.Name));p.Items.Add(RmItem.Text("She "+RmDetective.Stages[s]+"."+(s>0?" Traps you got out of: "+Career.Num("det.beaten")+" of "+RmDetective.Gives+". After the last one her case falls apart.":" Get away from the police a few times and she will.")));}
   if(RmMore.On(Mo.Officers)){bool head=false;foreach(RmOfficer o in RmOfficer.All){int g=OffNote(o,true),l=OffNote(o,false);if(g+l==0)continue;if(!head){head=true;p.Items.Add(RmItem.Heading("Officers you have met"));}p.Items.Add(RmItem.Text(o.Called+", "+RmOfficer.Ways[(int)o.Habit]+": you got away "+l+(l==1?" time":" times")+", caught "+g+"."));}}}
 }
}
