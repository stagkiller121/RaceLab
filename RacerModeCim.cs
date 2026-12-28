using System;
using System.Collections.Generic;
using UnityEngine;
namespace CitiesStreetRacing {
 // v21: the player's own citizen, seen from racer mode: a race at every meet in the city, against the cars that stand
 // there (idea 11: drive to a meet and line up), and their home as a base with a garage.
 public sealed partial class RacerMode {
  readonly Dictionary<int,RmEvent> cimMeets=new Dictionary<int,RmEvent>(); // the race each meet has for the player: the same one as long as the meet lasts
  readonly Forecourt cimHome=new Forecourt();Vector3 cimMark,cimFrom;bool cimHas;float cimAt;int cimSeen=-1;RmGraph cimGraph;string cimPlace;Vector3 cimWhere;static int cimErrors;
  static readonly Color CimGreen=new Color(.35f,1f,.62f,1f);const string MeetTag="meet:";
  void CimTry(Action a){try{a();}catch(Exception ex){if(cimErrors++<5)Debug.LogWarning("[RaceLab] Racer mode, the citizen: "+ex);}}

  partial void OnEnter_Cim(){cimAt=0f;cimHas=false;CimTry(CimHome);}
  partial void OnLeave_Cim(){CimTry(LeaveCar);CimAway();}
  void CimAway(){Dim(cimHome);cimHas=false;cimMeets.Clear();cimGraph=null;cimSeen=-1;cimPlace=null;PlayerLife.want=0;}
  // The home of their own: a light on the street before it.
  void CimHome(){CimView v=PlayerLife.View;bool own=v!=null&&v.Owned&&v.Home!=0;if(!own){if(cimHas){cimHas=false;Dim(cimHome);}return;}if(cimHas&&(v.Mark-cimFrom).sqrMagnitude<.25f)return;Dim(cimHome);cimFrom=v.Mark;Vector3 p;float yaw;cimMark=city.Snap(v.Mark,48f,Vector3.forward,out p,out yaw)?p:v.Mark;cimHas=true;}
  bool AtHome{get{if(!cimHas||phase!=Phase.Roam||me==null||me.C.Speed>4f)return false;Vector3 d=cimMark-me.C.P;return d.x*d.x+d.z*d.z<6f*6f&&Math.Abs(d.y)<5f;}}

  // ---- the meets ----
  static int CimSum(){MeetView[] all=Meetups.Published;int s=17;for(int i=0;all!=null&&i<all.Length;i++)if(CimOpen(all[i]))s=s*31+all[i].Id*8+(all[i].Racers!=null?all[i].Racers.Length:0);return s;}
  static bool CimOpen(MeetView m){return !m.Test&&!m.Legal&&m.Phase!=MeetPhase.Dispersing;}
  partial void OnEvents_Cim(){if(cimGraph!=graph){cimGraph=graph;cimMeets.Clear();} /* (the roads were read again: a race goes by their numbers) */cimSeen=CimSum();CimTry(delegate{CimMeets();});}
  // True: the list of races is another one now.
  bool CimMeets(){bool other=false;MeetView[] all=Meetups.Published;List<int> gone=null;foreach(int id in cimMeets.Keys){bool there=false;foreach(MeetView m in all)if(m.Id==id&&CimOpen(m))there=true;if(!there)(gone??(gone=new List<int>())).Add(id);}
   if(gone!=null)foreach(int id in gone){RmEvent e=cimMeets[id];if(e!=null&&events.Remove(e))other=true;cimMeets.Remove(id);}
   foreach(MeetView m in all){if(!CimOpen(m))continue;RmEvent e;if(!cimMeets.TryGetValue(m.Id,out e)){e=CimRace(m);cimMeets[m.Id]=e;}if(e==null)continue; /* (no race fits there: remembered too, until the roads are read again. Looking for one takes long) */e.R.Foes=CimFoes(m);if(!events.Contains(e)){events.Insert(0,e);other=true;}} /* (first: where two beams meet it is this race) */
   return other;}
  RmEvent CimRace(MeetView m){int n=graph.Nearest(m.Line,220f,2);if(n<0)n=graph.Nearest(m.Line,220f);if(n<0)return null;System.Random r=new System.Random((int)(m.Seed&0x7fffffff));for(int t=0;t<6;t++){RmKind k=t<4?(r.Next(3)==0?RmKind.Circuit:RmKind.Sprint):RmKind.Dash;RmEvent e=RmEvent.Make(graph,n,k,1800f+r.Next(2400),r);if(e==null)continue;e.Name="Race meet "+(m.Place??"");e.R=new RmRules{Tag=MeetTag+m.Id,Pay=1.2f};return e;}return null;}
  // Who stands there: seven at most. None yet (the people come first): somebody, as in any race.
  static RmFoe[] CimFoes(MeetView m){MeetRacer[] c=m.Racers;if(c==null||c.Length==0)return null;int n=Math.Min(7,Math.Max(3,c.Length));RmFoe[] f=new RmFoe[n];for(int i=0;i<n;i++)f[i]=i<c.Length?new RmFoe{Name=c[i].Name,Model=c[i].Model,Talent=Mathf.Clamp01(.35f+.12f*c[i].Class+.2f*((c[i].Car*2654435761u>>24&255)/255f))}:new RmFoe();return f;}

  partial void OnFrame_Cim(float dt){if(clock>=cimAt||clock<cimAt-5f){cimAt=clock+2f;try{CimHome();if(phase==Phase.Roam&&graph!=null){int s=CimSum();if(s!=cimSeen){cimSeen=s;if(CimMeets())Beams();}}}catch(Exception ex){if(cimErrors++<5)Debug.LogWarning("[RaceLab] Racer mode, the citizen: "+ex);}}
   if(PlayerLife.want!=0&&phase==Phase.Roam&&guiTodo==null){RmEvent e;if(cimMeets.TryGetValue(PlayerLife.want,out e)&&e!=null){PlayerLife.want=0;guiTodo=()=>Begin(e);}else if(Time.unscaledTime>PlayerLife.wantTill){PlayerLife.want=0;Popup("DRIVE TO THE MEET: NO RACE THERE YET",3f,Color.white);}}
   bool near=cimHas&&phase==Phase.Roam&&(cimMark-me.C.P).sqrMagnitude<900f*900f;if(near&&cimHome.Light==null){cimHome.Light=Beam(new Color(CimGreen.r,CimGreen.g,CimGreen.b,.26f),3.4f,46f);if(cimHome.Light!=null)cimHome.Light.transform.position=cimMark+Vector3.up*22f;}
   if(cimHome.Light!=null){if(cimHome.Light.activeSelf!=near)cimHome.Light.SetActive(near);if(near){Vector3 d=cimMark-me.C.P;FxDraw.Tint(cimHome.Light.GetComponent<Renderer>(),CimGreen,GateGlow,.68f*Inside(Mathf.Sqrt(d.x*d.x+d.z*d.z)));}}}
  partial void OnMap_Cim(){if(!cimHas||phase!=Phase.Roam)return;if(map.Sink!=null)map.Named="Your home"; /* (the big map; the street map would leave the name for the next one) */map.Dot(cimMark,5f,CimGreen,true);}
  // The way home, as the city map shows the way to a marked place.
  partial void OnMenu_Cim(){CimTry(delegate{if(menuUi.Pages.Count==0||me==null)return;CimHome();bool roam=phase==Phase.Roam;Vector3 at=cimMark;
   RmItem i=RmItem.Do(Ic.Home,"Your home",()=>{if(!cimHas||phase!=Phase.Roam)return;aim=pin=new RmEvent{Name="Your home",Start=at,Kind=RmKind.Dash};ShutMenu();},!cimHas?"You have no home of your own yet. Back in the city, open your citizen's window from the racer mode page and buy one.":roam?"Shows you the way there. Stop at the green flare to change cars, parts and paint.":"The way home is shown in free roam: finish or leave the race first.",()=>cimHas&&phase==Phase.Roam);
   i.Tint=CimGreen;i.Side=cimHas?RmHudMath.Far((at-me.C.P).magnitude)+" away":"none yet";menuUi.Pages[0].Items.Add(i);});}
  // (set here, after the instruments were worked out and before they are drawn; HudAsk clears it when nothing is there)
  partial void OnDraw_Cim(RenderManager.CameraInfo info){if(!AtHome||garage||menu||AtGarage||At()!=null)return;hud.AskIcon=Ic.Home;hud.AskC=CimGreen;hud.AskTitle="YOUR HOME";hud.AskLine=HomeLine();hud.AskKey=byPad?"Enter or A: go in":"Enter: go in";}
  partial void OnKeys_Cim(ushort press,ref RmInput i){bool a=(press&XPad.A)!=0;if(!a&&!Input.GetKeyDown(KeyCode.Return)&&!Input.GetKeyDown(KeyCode.KeypadEnter)||!AtHome||AtGarage||At()!=null||guiTodo!=null)return;i.Nitro=false;guiTodo=HomeGarage;}

  // ---- a race at a meet ----
  partial void OnRace_Cim(){cimPlace=null;string t=rules!=null?rules.Tag:null;int id;if(t==null||!t.StartsWith(MeetTag,StringComparison.Ordinal)||!int.TryParse(t.Substring(MeetTag.Length),out id))return;MeetView m;if(!PlayerLife.Meeting(id,out m)){cimPlace="across town";cimWhere=current.Start;return;}
   cimPlace=m.Place??"across town";cimWhere=m.Line;MeetRacer[] r=m.Racers;if(r!=null&&r.Length>0){ushort[] cars=new ushort[Math.Min(field.Count,r.Length)];for(int i=0;i<cars.Length;i++)cars[i]=r[i].Car;SimulationManager.instance.AddAction(delegate{Meetups.Took(id,cars);});} /* (they are in this race now: not also at the kerb) */
   if(CimFirst(cimCame,id))Did(RmDeed.Meet,1f,t);}
  static readonly HashSet<int> cimCame=new HashSet<int>(); // the meets the player has lined up at: going to one counts once, however often its race is started (no two meets have the same number until the game is closed)
  public static bool CimFirst(HashSet<int> came,int id){return came.Add(id);}
  partial void OnOver_Cim(RmWhy why,int place){if(cimPlace==null||why==RmWhy.Busted||why==RmWhy.Forfeit||race==null)return;bool first=why==RmWhy.Finished&&place==1&&race.Who.Length>1;if(first)notes.Add("They will talk about you at the meet "+cimPlace+".");PlayerLife.Raced(first,cimPlace,cimWhere);cimPlace=null;}
  partial void OnAway_Cim(){cimPlace=null;}
  partial void OnBusted_Cim(int level){string at=race!=null&&phase==Phase.Race?cimPlace:null;cimPlace=null;PlayerLife.Caught(level,at,me!=null?me.C.P:safe);}
  // A car was bought: they go and look at it, when they are free to.
  partial void OnDid_Cim(RmDid d){if(d.What!=RmDeed.CarBought||PlayerLife.View==null)return;int b;if(!int.TryParse(Career.Get("deal.last"),out b)||b<=0||b>65535)return;ushort at=(ushort)b;SimulationManager.instance.AddAction(delegate{PlayerLife.Visit(at);});}
 }
}
