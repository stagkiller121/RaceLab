using System;
using System.Collections.Generic;
using System.Reflection;
using ColossalFramework;
using HarmonyLib;
using UnityEngine;
namespace CitiesStreetRacing {
 // One of the others in this city.
 public sealed class MpMate {
  public int Id;public MpCard Card;public readonly MpTrack Track=new MpTrack();public int Ping=-1;public double Since;public MpPose Pose;public bool Seen; // Seen: Pose is where they are now (their car is in the streets, and we hear from them)
  public string Name{get{return Card!=null?Card.Name:"Racer "+Id;}}public bool Has{get{return Card!=null&&Card.Car.Length>0;}} // Has: they have RaceLab, and a car
  internal object Body; // their car as racer mode draws it (RacerModeMates.cs)
  public MpDoing Doing{get{return Track.Count>0?Track.Newest.Do:MpDoing.Away;}}
 }

 // v35: the session. From the main menu on, as long as the game runs: finds CSM, watches whether a city is shared, hands on where everybody
 // is, and keeps the rules of a racing server.
 public sealed class MpShow:MonoBehaviour {
  static MpShow one;MpLink link;float lookAt,rowsAt,sendAt,cardAt,goAt,pingAt,sinceOn,saidAt=-99f;int errors,triedWas,fails;bool warned,told,drift;
  public static readonly List<MpMate> Mates=new List<MpMate>();public static int MyId;public static string MyName="",Say_="";public static float SayTill;
  readonly HashSet<object> greeted=new HashSet<object>();readonly Dictionary<object,MpMate> by=new Dictionary<object,MpMate>();object hostPeer;MpCard mine;
  static volatile List<MpLink.Row> rows;static volatile object[] ready=new object[0];static volatile bool step,joining,standing;static volatile string joiner="";readonly MpClock clock=new MpClock();float stepAt;int turn; // (the simulation's thread writes these)
  public static bool Joining{get{return joining;}}public static bool Standing{get{return standing;}}public static string Joiner{get{return joiner;}}
  public static double Still=-1.0;public static double Clock_{get{return Still>=0.0?Still:Time.realtimeSinceStartup;}} // (Still: the tests, which have no engine)
  public static void Begin(){if(one!=null)return;GameObject g=new GameObject("RaceLab multiplayer");DontDestroyOnLoad(g);one=g.AddComponent<MpShow>();}
  public static void End(){if(one==null)return;Mp.On=Mp.Racing=Mp.Host=Mp.Coming=false;if(one.link!=null)try{new Harmony("local.racelab.mp").UnpatchAll("local.racelab.mp");}catch(Exception){}MpLink.Now=null;MpHost.Now=null;Destroy(one.gameObject);one=null;}
  static void Bad(string what,Exception ex){MpLink.Bad(what,ex);}
  // The same for everybody: a word on the screen, in the city as in racer mode.
  public static void Say(string t,float seconds=5f){Say_=t;SayTill=(float)Clock_+seconds;}
  public static int Players{get{return Mates.Count+1;}}

  void Update(){float now=Time.realtimeSinceStartup;if(link==null){if(now>=lookAt){lookAt=now+3f;Look();}if(link==null)return;}
   try{bool there=LoadingManager.exists&&LoadingManager.instance.m_loadingComplete&&Street.Active;string role=link.Role;bool host=role=="Server"&&link.ServerRuns,guest=role=="Client";string how=guest?link.ClientIs:"";
    Mp.Coming=guest&&how!="Disconnected"&&how!="Rejected";bool on=there&&(host||guest&&how=="Connected");
    if(on!=Mp.On||on&&host!=Mp.Host)if(on)Start_(host);else Stop();
    if(!on)return;Post_();if(host)HostWork(now);else GuestWork(now);if(now>=stepAt){stepAt=now+.25f;Step_();}
    if(now>=sendAt){sendAt=now+1f/18f;Out();}Where(now);Guard(now);}
   catch(Exception ex){if(errors++<10)Debug.LogError("[RaceLab] Multiplayer: "+ex);}}
  void Look(){foreach(Assembly a in AppDomain.CurrentDomain.GetAssemblies()){if(a.GetName().Name!="CSM"||a.GetType("CSM.Networking.MultiplayerManager")==null)continue;MpLink l=null;try{l=MpLink.Find(a);if(l.Missing.Length==0){MpLink.Now=l;l.Install(new Harmony("local.racelab.mp"));link=l;Hosting(a);CrashRecorder.Step("multiplayer: CSM found"+(l.Lost.Length>0?" (the game hasn't got:"+l.Lost+")":""));return;}
     Debug.LogWarning("[RaceLab] This version of CSM is not known, so players can't see each other's cars here (missing:"+l.Missing+")");}catch(Exception ex){Debug.LogError("[RaceLab] Multiplayer, hooks: "+ex);try{new Harmony("local.racelab.mp").UnpatchAll("local.racelab.mp");}catch(Exception){}}
    MpLink.Now=null;lookAt=float.MaxValue;return;}}

  static void Hosting(Assembly a){try{MpHost h=MpHost.Find(a);if(h.Missing.Length>0){Debug.LogWarning("[RaceLab] A server can't be opened from racer mode with this version of CSM (missing:"+h.Missing+")");return;}h.Install(new Harmony("local.racelab.mp"));MpHost.Now=h;}catch(Exception ex){Bad("opening servers",ex);}}

  // ---- a session begins and ends ----
  static bool Rules{get{return RmMore.On(Mo.Server);}}
  void Start_(bool host){Forget();Mp.Host=host;Mp.Racing=host&&Rules;Mp.On=true;MyId=host?0:-1;MyName=MpCard.Clean(link.MyName);sinceOn=Time.realtimeSinceStartup;warned=told=drift=false;fails=0;goAt=sinceOn+1f;triedWas=Mp.Tried;Time.timeScale=1f;
   try{RacerMode.PlayerName=MyName.Length>0?MyName:RacerMode.PlayerName;RmHooks.Drawing();}catch(Exception ex){Bad("starting",ex);}CrashRecorder.Step("multiplayer: "+(host?"this computer is the host":"in somebody's city"));Lock();
   if(host)Say(Mp.Racing?"RACING SERVER: THE CITY RUNS AT NORMAL SPEED AND NOBODY BUILDS":"MULTIPLAYER: YOUR FRIENDS CAN JOIN NOW",7f);}
  void Stop(){bool was=Mp.Host;if(Mp.On)CrashRecorder.Step("multiplayer: over");bool racing=Mp.Racing;Mp.On=Mp.Racing=Mp.Host=false;Forget();MpLink.Empty(); /* (not at the start: the host may have spoken before our own city was ready) */if(racing&&was)Say("THE SERVER IS CLOSED: BUILD ON",4f);}
  void Forget(){foreach(MpMate m in Mates)RacerMode.MateGone(m);Mates.Clear();greeted.Clear();by.Clear();hostPeer=null;mine=null;rows=null;ready=new object[0];joining=standing=false;joiner="";MpTown.Clear();}
  // The player's hands off the city: no tool but the pointer.
  static void Lock(){if(!Mp.Racing||Still>=0.0)return;try{StreetControls.Open=false;if(RaceEditor.Mode!=EditMode.None)RaceEditor.Mode=EditMode.None;ToolsModifierControl.SetTool<DefaultTool>();}catch(Exception ex){Bad("the tools",ex);}}
  void Guard(float now){if(!Mp.Racing)return;ToolController c=ToolsModifierControl.toolController;if(c!=null&&c.CurrentTool!=null&&c.CurrentTool.GetType()!=typeof(DefaultTool)){Mp.Tried++;ToolsModifierControl.SetTool<DefaultTool>();}
   if(Mp.Tried!=triedWas){triedWas=Mp.Tried;if(now-saidAt>4f){saidAt=now;Say("NOBODY CHANGES THE CITY ON A RACING SERVER",3f);}}}

  // ---- the host ----
  void HostWork(float now){bool rules=Rules;if(rules!=Mp.Racing){Mp.Racing=rules;Lock();greeted.Clear();Say(rules?"RACING SERVER: THE CITY RUNS AND NOBODY BUILDS":"EVERYBODY CAN BUILD AGAIN",5f);}
   List<MpLink.Row> l=rows;if(l==null)return;rows=null;bool moved=false;
   foreach(object p in new List<object>(greeted)){bool here=false;foreach(MpLink.Row r in l)here|=r.In&&ReferenceEquals(r.Peer,p);if(!here){greeted.Remove(p);by.Remove(p);moved=true;}}
   for(int k=Mates.Count-1;k>=0;k--){MpMate m=Mates[k];bool here=false;foreach(MpLink.Row r in l)here|=r.In&&r.Id==m.Id;if(here)continue;Gone(m);All(new MpOut(MpKind.Gone).Short(m.Id).All,true);moved=true;}
   foreach(MpLink.Row r in l){if(!r.In)continue;MpMate m=Mate(r.Id);if(m==null){m=new MpMate{Id=r.Id,Since=now,Card=new MpCard{Id=r.Id,Name=Named(r)}};Mates.Add(m);Came(m);Others(m,Card_(m.Card));}m.Ping=r.Ping;
    if(greeted.Add(r.Peer)){by[r.Peer]=m;moved=true;link.Send(r.Peer,new MpOut(MpKind.Hello).Text(CrashRecorder.Release,16).Byte(Mp.Racing?1:0).Short(r.Id).All,true);if(mine!=null)link.Send(r.Peer,Card_(mine),true);foreach(MpMate o in Mates)if(o!=m&&o.Card!=null)link.Send(r.Peer,Card_(o.Card),true);}}
   if(moved){List<object> t=new List<object>();foreach(KeyValuePair<object,MpMate> k in by)if(k.Value.Has)t.Add(k.Key);ready=t.ToArray();}
   if(now>=pingAt){pingAt=now+2f;MpOut o=new MpOut(MpKind.Players);o.Byte(Math.Min(100,Mates.Count));for(int k=0;k<Mates.Count&&k<100;k++)o.Short(Mates[k].Id).Short(Mathf.Clamp(Mates[k].Ping,0,9999));All(o.All,false);}}
  static string Named(MpLink.Row r){string n=MpCard.Clean(r.Name);return n.Length>0?n:"Racer "+r.Id;}
  static byte[] Card_(MpCard c){MpOut o=new MpOut(MpKind.Card);c.Write(o);return o.All;}
  void All(byte[] d,bool sure){foreach(object p in greeted)link.Send(p,d,sure);}
  void Others(MpMate but,byte[] d){foreach(KeyValuePair<object,MpMate> k in by)if(k.Value!=but)link.Send(k.Key,d,true);}

  // ---- a guest ----
  void GuestWork(float now){if(now>=pingAt){pingAt=now+2f;MpMate h=Mate(0);if(h!=null)h.Ping=link.MyPing;}
   if(hostPeer==null){if(!warned&&now-sinceOn>12f){warned=true;Say("THE HOST HAS NO RACELAB OF THIS VERSION: YOU SEE THE CITY, BUT NO OTHER RACERS",9f);}return;}
   if(!Mp.Racing)return;if(!drift&&MpTown.Bad>25){drift=true;Say("YOUR COPY OF THE CITY DIFFERS FROM THE HOST'S IN "+MpTown.Bad+" PLACES. TYPE /sync IN THE CHAT TO LOAD IT AFRESH",12f);}
   // guests are racers, all the time
   if(!RacerMode.On&&now>=goAt){goAt=now+(fails<4?1.5f:8f);string no=RacerMode.ServerIn();if(no!=null&&++fails>3)Say(no,4f);if(no==null)fails=0;}}

  static MpMate Mate(int id){foreach(MpMate m in Mates)if(m.Id==id)return m;return null;}
  static void Came(MpMate m){Say(m.Name.ToUpperInvariant()+" IS HERE",4f);}
  void Gone(MpMate m){Say(m.Name.ToUpperInvariant()+" HAS LEFT",4f);RacerMode.MateGone(m);Mates.Remove(m);}

  // ---- what has come in ----
  void Post_(){for(int k=0;k<400;k++){MpLink.Post p=MpLink.Next();if(p==null)return;try{Take(p);}catch(Exception ex){Bad("reading",ex);}}}
  void Take(MpLink.Post p){MpIn i=new MpIn(p.D,0,p.D.Length);if(i.Bad)return;double now=Clock_;if(Mp.Host){MpMate m;if(!by.TryGetValue(p.From,out m))return;
     if(i.Kind==MpKind.Me){MpCard c=MpCard.Read(i);if(c==null)return;c.Id=m.Id;c.Name=m.Card.Name; /* (whose they are is what CSM says, not they) */bool first=!m.Has;m.Card=c;Others(m,Card_(c));if(first){List<object> t=new List<object>(ready);if(c.Car.Length>0&&!t.Contains(p.From)){t.Add(p.From);ready=t.ToArray();}}}
     else if(i.Kind==MpKind.State){MpState s;if(MpState.Read(i,out s))m.Track.Add(s,now);}return;}
   switch(i.Kind){
    case MpKind.Hello:{i.Text(16);bool racing=(i.Byte()&1)!=0;int id=i.UShort();if(i.Bad)return;bool first=hostPeer==null,other=racing!=Mp.Racing;hostPeer=p.From;MyId=id;Mp.Racing=racing;mine=null;cardAt=0f;if(first||other){Lock();goAt=0f;Say(racing?"RACING SERVER: DRIVE. THE CITY NEVER STOPS":"EVERYBODY CAN BUILD HERE",6f);}return;}
    case MpKind.Card:{MpCard c=MpCard.Read(i);if(c==null||c.Id==MyId)return;MpMate m=Mate(c.Id);if(m==null){if(Mates.Count>100)return;m=new MpMate{Id=c.Id,Since=now};m.Card=c;Mates.Add(m);if(told)Came(m);}else m.Card=c;return;}
    case MpKind.Gone:{int id=i.UShort();MpMate m=i.Bad?null:Mate(id);if(m!=null)Gone(m);return;}
    case MpKind.States:{int n=i.Byte();for(int k=0;k<n;k++){int id=i.UShort();MpState s;if(!MpState.Read(i,out s))return;MpMate m=id==MyId?null:Mate(id);if(m!=null)m.Track.Add(s,now);}told=true;return;}
    case MpKind.Players:{int n=i.Byte();for(int k=0;k<n;k++){int id=i.UShort(),ping=i.UShort();MpMate m=i.Bad?null:Mate(id);if(m!=null)m.Ping=ping;}return;}
    case MpKind.Free:Todo(()=>link.Free());return;}}
  static void Todo(Action a){SimulationManager.instance.AddAction(()=>{try{a();}catch(Exception ex){Bad("the simulation's side",ex);}});}

  // ---- what goes out ----
  void Out(){float now=(float)Clock_;MpState s;MpCard c=null;bool any=RacerMode.MyState(out s);s.T=(uint)(long)(Clock_*1000.0);
   if(now>=cardAt){cardAt=now+1f;c=RacerMode.MyCard()??new MpCard();c.Id=Mathf.Max(0,MyId);c.Name=MyName;if(!c.Same(mine)&&(c.Car.Length>0||mine==null)){mine=c;if(Mp.Host)All(Card_(c),true);else if(hostPeer!=null){MpOut o=new MpOut(MpKind.Me);c.Write(o);link.Send(hostPeer,o.All,true);}else mine=null;}}
   if(!any&&!Mp.Host)return;
   if(!Mp.Host){if(hostPeer!=null){MpOut o=new MpOut(MpKind.State);s.Write(o);link.Send(hostPeer,o.All,false);}return;}
   if(greeted.Count==0)return;const int most=12;List<KeyValuePair<int,MpState>> l=new List<KeyValuePair<int,MpState>>{new KeyValuePair<int,MpState>(0,s)};foreach(MpMate m in Mates)if(m.Track.Count>0&&m.Track.Silent(Clock_)<1.0)l.Add(new KeyValuePair<int,MpState>(m.Id,m.Track.Newest));
   for(int k=0;k<l.Count;k+=most){MpOut o=new MpOut(MpKind.States);int n=Math.Min(most,l.Count-k);o.Byte(n);for(int q=0;q<n;q++){o.Short(l[k+q].Key);l[k+q].Value.Write(o);}All(o.All,false);}}
  void Where(float now){foreach(MpMate m in Mates){MpPose p;m.Seen=m.Has&&m.Track.Silent(Clock_)<4.0&&m.Track.At(Clock_,out p)&&Set(m,p);}}
  static bool Set(MpMate m,MpPose p){m.Pose=p;return p.Now.Is(MpState.Car)&&RmMath.Ok(p.P);}

  // ---- the simulation's thread, four times a second ----
  void Step_(){if(step)return;step=true;MpLink l=link;bool host=Mp.Host,racing=Mp.Racing;object[] to=ready;SimulationManager.instance.AddAction(()=>{try{SimStep(l,host,racing,to);}catch(Exception ex){Bad("the simulation's side",ex);}finally{step=false;}});}
  void SimStep(MpLink l,bool host,bool racing,object[] to){if(!Mp.On)return;SimulationManager sm=SimulationManager.instance;joining=l.Joining;standing=sm.SimulationPaused;if(!host)return;List<MpLink.Row> r=l.Rows();string who="";foreach(MpLink.Row q in r)if(!q.In)who=q.Name;joiner=who;rows=r;
   MpClock.Do d=clock.Step(joining,l.Stable,sm.SimulationPaused,sm.SelectedSimulationSpeed,.25f);
   if(d==MpClock.Do.Free){Debug.LogWarning("[RaceLab] Multiplayer: the players never agreed on stopping or starting the clock (somebody left meanwhile): done anew.");byte[] f=new MpOut(MpKind.Free).All;foreach(object p in to)l.Send(p,f,true);l.Free();if(joining)l.Welcome();}
   else if(d==MpClock.Do.Play&&racing)l.Play();
   if(racing&&!joining&&to.Length>0)for(int k=0;k<4;k++){turn=(turn+1)&3;byte[] t=MpTown.Say(turn==0);foreach(object p in to)l.Send(p,t,true);}}

  // Out of somebody's city, back to the main menu.
  public static void Leave(){try{if(one!=null&&one.link!=null)one.link.Leave();}catch(Exception ex){Bad("leaving",ex);}}
 }
}
