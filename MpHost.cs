using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Threading;
using ColossalFramework.PlatformServices;
using ColossalFramework.Plugins;
using ColossalFramework.UI;
using HarmonyLib;
using UnityEngine;
namespace CitiesStreetRacing {
 // v36 (user: the multiplayer option belongs into racer mode, or players take it for the whole game's). Opening a server, asking friends in
 // and closing it again from racer mode's own menu; and getting CSM in the first place.

 // What the player chose for their server. (no engine in here: VerifyV36.cs) The password is never written down.
 public sealed class MpPlan {
  public string Name="",Password="",Port="4230";public int Most;public bool Forward=true,Want; // Most: friends at the same time (0: any number); Want: CSM is to be fetched and switched on in the main menu
  public int PortNo{get{int p;return int.TryParse(Port.Trim(),out p)?p:0;}}
  public string Wrong(){if(MpCard.Clean(Name).Length==0)return "Type a name for yourself first.";if(PortNo<1||PortNo>49151)return "The port has to be a number from 1 to 49151. 4230 is the usual one.";return null;}
  public string[] Lines(){return new[]{"name="+MpCard.Clean(Name),"port="+PortNo,"most="+Most,"forward="+(Forward?1:0),"want="+(Want?1:0)};}
  public static MpPlan Read(string[] l){MpPlan p=new MpPlan();if(l!=null)foreach(string s in l){int k=s==null?-1:s.IndexOf('=');if(k<1)continue;string v=s.Substring(k+1);int n;bool num=int.TryParse(v,out n);switch(s.Substring(0,k)){case "name":p.Name=MpCard.Clean(v);break;case "port":if(num&&n>=1&&n<=49151)p.Port=n.ToString();break;case "most":if(num)p.Most=Math.Max(0,Math.Min(MostOf,n));break;case "forward":p.Forward=v!="0";break;case "want":p.Want=v=="1";break;}}return p;}
  public const int MostOf=16;
 }
 // Where things stand, and with it what the page offers.
 public enum MpStage {Get,Reload,Unknown,Ready,Opening,Hosting,Guest}
 public static class MpStages {
  // here: CSM is on this computer and switched on; known: this version of it can be worked with; loaded: it was there when this city was loaded
  public static MpStage Of(bool on,bool host,bool opening,bool here,bool known,bool loaded){return on?host?MpStage.Hosting:MpStage.Guest:opening?MpStage.Opening:!here?MpStage.Get:!known?MpStage.Unknown:!loaded?MpStage.Reload:MpStage.Ready;}
 }

 // The part of CSM that opens a server, by name like the rest (MpLink.cs). Something missing in it only takes the page's buttons away.
 public sealed class MpHost {
  internal static MpHost Now;public string Missing="";const BindingFlags All=BindingFlags.Public|BindingFlags.NonPublic|BindingFlags.Instance|BindingFlags.Static|BindingFlags.DeclaredOnly;
  PropertyInfo man,steam,steamOn,chat;MethodInfo start,friends,outside,vpn,show,reach;Type config,join;ConstructorInfo make;PropertyInfo state;
  T Need<T>(T o,string what)where T:class{if(o==null)Missing+=" "+what;return o;}
  public static MpHost Find(Assembly a){MpHost h=new MpHost();Type m=a.GetType("CSM.Networking.MultiplayerManager"),s=a.GetType("CSM.Helpers.SteamHelpers"),i=a.GetType("CSM.Networking.IpAddress"),p=a.GetType("CSM.Panels.PanelManager"),r=a.GetType("CSM.GS.Commands.Handler.ApiServer.PortCheckResultHandler"),c=a.GetType("CSM.CSM");
   h.man=h.Need(m==null?null:m.GetProperty("Instance",All),"Instance");h.start=h.Need(m==null?null:m.GetMethod("StartGameServer",All),"StartGameServer");h.config=h.Need(a.GetType("CSM.Networking.Config.ServerConfig"),"ServerConfig");if(h.config!=null)h.make=h.Need(h.config.GetConstructor(Type.EmptyTypes),"ServerConfig()");
   if(h.config!=null)foreach(string f in new[]{"Port","Username","Password","MaxPlayers","EnablePortForwarding","Name","ListPublicly"})h.Need(h.config.GetField(f,All),"ServerConfig."+f);
   if(h.start!=null){ParameterInfo[] q=h.start.GetParameters();if(q.Length!=2||q[0].ParameterType!=h.config||q[1].ParameterType!=typeof(Action<bool>))h.Missing+=" StartGameServer(ServerConfig,Action)";}
   h.steamOn=h.Need(c==null?null:c.GetProperty("IsSteamPresent",All),"IsSteamPresent");h.steam=h.Need(s==null?null:s.GetProperty("Instance",All),"SteamHelpers");h.friends=h.Need(s==null?null:s.GetMethod("OpenFriendOverlay",All),"OpenFriendOverlay");
   h.outside=h.Need(i==null?null:i.GetMethod("GetExternalIpAddress",All),"GetExternalIpAddress");h.vpn=h.Need(i==null?null:i.GetMethod("GetVPNIpAddress",All),"GetVPNIpAddress");
   h.join=h.Need(a.GetType("CSM.Panels.JoinGamePanel"),"JoinGamePanel");if(p!=null)foreach(MethodInfo k in p.GetMethods(All))if(k.Name=="ShowPanel"&&k.IsGenericMethodDefinition&&k.GetParameters().Length==0)h.show=k;h.Need(h.show,"ShowPanel");
   h.reach=h.Need(r==null?null:r.GetMethod("Handle",All),"PortCheckResultHandler");if(h.reach!=null)h.state=h.Need(h.reach.GetParameters()[0].ParameterType.GetProperty("State"),"PortCheckResult");
   Type ch=null;foreach(AssemblyName n in a.GetReferencedAssemblies())if(n.Name=="CSM.API")foreach(Assembly x in AppDomain.CurrentDomain.GetAssemblies())if(x.GetName().Name=="CSM.API"&&ch==null)ch=x.GetType("CSM.API.Chat");h.chat=h.Need(ch==null?null:ch.GetProperty("Instance",All),"Chat");return h;}
  internal void Install(Harmony h){h.Patch(reach,prefix:new HarmonyMethod(typeof(MpHost).GetMethod("Reached")));}
  // CSM's own service has tried the port from outside. (any thread)
  public static void Reached(object __0){try{MpHost h=Now;if(h==null||__0==null)return;string s=h.state.GetValue(__0,null).ToString();Reach=s=="Reachable"?1:s=="Unreachable"?2:3;}catch(Exception ex){MpLink.Bad("the port",ex);}}

  public static volatile int Reach;     // 0: being tried, 1: open, 2: shut, 3: nobody knows
  public static volatile bool Opening;public static volatile string Trouble="",Outside="",Vpn="";static volatile bool asking;static float openedAt;
  // CSM was there when this city was loaded: only then its chat is there, and without it opening a server fails half way.
  internal bool Loaded{get{try{object c=chat.GetValue(null,null);UnityEngine.Object u=c as UnityEngine.Object;return u!=null;}catch(Exception){return false;}}}
  internal bool Steam{get{try{return (bool)steamOn.GetValue(null,null)&&steam.GetValue(null,null)!=null;}catch(Exception){return false;}}}
  internal object Config(MpPlan p){object c=make.Invoke(null);Action<string,object> set=(n,v)=>config.GetField(n,All).SetValue(c,v);string name=MpCard.Clean(p.Name);set("Port",p.PortNo);set("Username",name);set("Password",p.Password??"");set("MaxPlayers",p.Most);set("EnablePortForwarding",p.Forward);set("Name",name);set("ListPublicly",false);return c;}
  // (CSM opens it on a thread of its own: with port forwarding that takes a few seconds)
  internal void Open(MpPlan p){if(Opening)return;Trouble="";Outside=Vpn="";Reach=0;Opening=true;openedAt=Time.realtimeSinceStartup;try{start.Invoke(man.GetValue(null,null),new object[]{Config(p),new Action<bool>(ok=>{if(!ok)Trouble="The server could not be opened. Another program may be using that port: try another number.";Opening=false;})});}catch(Exception ex){Opening=false;Trouble="The server could not be opened (see the log).";MpLink.Bad("opening the server",ex);}}
  internal static void Tick(float now){if(Opening&&now-openedAt>60f){Opening=false;Trouble="The server did not open within a minute. Try it without automatic port forwarding.";}}
  internal void Invite(){friends.Invoke(steam.GetValue(null,null),null);}
  internal void Ask(){if(asking)return;asking=true;ThreadPool.QueueUserWorkItem(o=>{try{string v=vpn.Invoke(null,null) as string;Outside=outside.Invoke(null,null) as string??"Not found";Vpn=v??"";}catch(Exception ex){Outside="Not found";MpLink.Bad("the address",ex);}finally{asking=false;}});}
  internal static bool Asking{get{return asking;}}
  internal void Join(){show.MakeGenericMethod(join).Invoke(null,null);}
 }

 // Getting CSM: once, in the main menu. (Not in a running city: a new mod there makes the game start a part of every other mod anew.)
 public sealed class MpSetup:MonoBehaviour {
  internal const ulong Csm=1558438291;enum Step {None,Coming,Taking,Done,Failed}
  static MpSetup one;static MpPlan plan;static bool join;Step step;UiWindow window;float menuFor,since,moved,tickAt;string trouble="";float part;int errors;volatile bool installed;
  static string File_{get{return Plat.Data("RaceLab.multiplayer");}}
  internal static MpPlan Plan{get{if(plan==null){try{plan=MpPlan.Read(File.Exists(File_)?File.ReadAllLines(File_):null);}catch(Exception ex){plan=new MpPlan();MpLink.Bad("the server's settings",ex);}if(plan.Name.Length==0)try{plan.Name=MpCard.Clean(PlatformService.personaName);}catch(Exception){}}return plan;}}
  internal static void Keep(){try{SafeFile.Lines(File_,Plan.Lines());}catch(Exception ex){MpLink.Bad("keeping the server's settings",ex);}}
  public static void Begin(){if(one!=null)return;GameObject g=new GameObject("RaceLab multiplayer setup");DontDestroyOnLoad(g);one=g.AddComponent<MpSetup>();}
  public static void End(){if(one==null)return;UiWindow.Shields();Destroy(one.gameObject);one=null;}
  static Workshop Shop_{get{return PlatformService.workshop;}}
  void Awake(){try{Shop_.eventWorkshopItemInstalled+=Installed;}catch(Exception ex){Bad("starting",ex);}}
  void OnDestroy(){try{Shop_.eventWorkshopItemInstalled-=Installed;}catch(Exception){}}
  void Installed(PublishedFileId id){if(id.AsUInt64==Csm)installed=true;}
  void Bad(string what,Exception ex){if(errors++<8)Debug.LogWarning("[RaceLab] Setting up multiplayer ("+what+"): "+ex);}
  static bool InMenu{get{LoadingManager l=LoadingManager.exists?LoadingManager.instance:null;return l!=null&&!l.m_loadingComplete&&!l.m_currentlyLoading;}}
  // CSM as the game lists it, from the Workshop or from the Mods folder.
  internal static PluginManager.PluginInfo Find(){PluginManager.PluginInfo best=null;foreach(PluginManager.PluginInfo p in PluginManager.instance.GetPluginsInfo()){if(p==null)continue;bool it=JoinHost.Of(p)==Csm;if(!it)foreach(Assembly a in p.GetAssemblies())if(a!=null&&a.GetName().Name=="CSM"&&a.GetType("CSM.Networking.MultiplayerManager")!=null)it=true;if(it&&(best==null||p.isEnabled))best=p;}return best;}
  static float hereAt=-99f;static bool here;
  internal static bool Here{get{float now=Time.realtimeSinceStartup;if(now-hereAt>2f){hereAt=now;try{PluginManager.PluginInfo p=Find();here=p!=null&&p.isEnabled;}catch(Exception ex){here=false;MpLink.Bad("looking for CSM",ex);}}return here;}}
  // From racer mode: to the main menu, by the game's own question, and what is to happen there.
  internal static void ToMenu(bool fetch,bool toJoin){ExitConfirmPanel.ShowModal("CONFIRMEXIT",(c,ret)=>{if(ret!=0&&ret!=1)return;if(fetch){Plan.Want=true;Keep();}join=toJoin&&ret==0;if(ret==0)LoadingManager.instance.UnloadLevel();else LoadingManager.instance.QuitApplication();});}

  void Update(){float now=Time.realtimeSinceStartup;try{MpHost.Tick(now);if(!InMenu){menuFor=0f;return;}menuFor+=Time.unscaledDeltaTime;if(menuFor<1.5f)return;
    if(step==Step.None&&Plan.Want){Plan.Want=false;Keep();since=moved=now;part=0f;installed=false;PluginManager.PluginInfo p=Find();if(p!=null)To(Step.Taking);else{To(Step.Coming);if(!Shop_.Subscribe(new PublishedFileId(Csm)))Fail("Steam did not take the order. Is it offline?");}}
    if(join&&step==Step.None&&MpHost.Now!=null&&menuFor>2.5f){join=false;MpHost.Now.Join();}
    if(step!=Step.None)Ui.Watch();if(step!=Step.None&&now>=tickAt){tickAt=now+.25f;Tick(now);}}catch(Exception ex){Bad("step "+step,ex);if(errors>6&&step!=Step.None&&step!=Step.Failed)Fail("Something went wrong (see the log).");}}
  void To(Step s){step=s;since=Time.realtimeSinceStartup;}
  void Fail(string t){trouble=t;To(Step.Failed);}
  void Tick(float now){if(step==Step.Coming){float p=Shop_.GetSubscribedItemProgress(new PublishedFileId(Csm));if(p>part+.0005f){part=p;moved=now;}if(Find()!=null){To(Step.Taking);return;}if(installed)part=1f;if(now-moved>120f)Fail("Nothing has come from Steam for two minutes.");return;}
   if(step==Step.Taking){PluginManager.PluginInfo p=Find();if(p==null){if(now-since>20f)Fail("The game did not take the mod in. Restart the game and try again.");return;}if(now-since<1f)return;if(!p.isEnabled)p.isEnabled=true;hereAt=-99f;if(MpLink.Now!=null)To(Step.Done);else if(now-since>15f)Fail("The mod is here and switched on, but RaceLab does not know this version of it.");}}
  void OnGUI(){if(step==Step.None||!InMenu)return;try{if(window==null)window=new UiWindow(984392,"Racer Mode multiplayer",new Rect(650,300,620,330),0f,480f,300f){Icon=Ic.People,Tint=Ui.Good};if(!window.Draw(Body))Shut();}catch(ExitGUIException){throw;}catch(Exception ex){Bad("the window",ex);}}
  void Shut(){step=Step.None;UiWindow.Shields();}
  void Body(){switch(step){
    case Step.Coming:Ui.Section("Downloading",Ic.Down);Ui.Meter("Cities: Skylines Multiplayer, from the Steam Workshop",Mathf.Clamp01(part),Ui.Good,window.Inner);Ui.Hint("RaceLab uses this free mod to connect the players.");if(Time.realtimeSinceStartup-moved>20f)Ui.Hint("Steam is not sending anything right now. Look in Steam under Settings, Downloads: \"Allow downloads during gameplay\" has to be on.");GUILayout.FlexibleSpace();if(Ui.Button(Ic.Close,"Hide this window"))Shut();return;
    case Step.Taking:Ui.Section("Switching it on",Ic.Gear);Ui.Meter("The game takes the mod in",1f,Ui.Good,window.Inner);return;
    case Step.Done:Ui.Section("Multiplayer is ready",Ic.Check);GUILayout.Label("Load your city, start Racer Mode, press Esc and choose Multiplayer. Your friends set it up the same way, or press Join game here in the main menu.",Ui.Body);GUILayout.FlexibleSpace();if(Ui.Button(Ic.Check,"Fine",Ui.Primary,38f))Shut();return;
    default:Ui.Section("It did not work",Ic.Warn);GUILayout.Label(trouble+" You can also subscribe to \"Cities: Skylines Multiplayer\" on the Steam Workshop yourself, and switch it on in the Content Manager.",Ui.Body);GUILayout.FlexibleSpace();if(Ui.Button(Ic.Refresh,"Try again",Ui.Primary,38f)){Plan.Want=true;To(Step.None);}if(Ui.Button(Ic.Close,"Close"))Shut();return;}}
 }
}
