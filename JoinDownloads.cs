using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using ColossalFramework.Packaging;
using ColossalFramework.PlatformServices;
using ColossalFramework.Plugins;
using HarmonyLib;
using ICities;
using UnityEngine;
namespace CitiesStreetRacing {
 // v33: CSM (the multiplayer mod), by reflection: RaceLab works without it. Every name used is looked up once, and if one is
 // missing (another version of CSM), joining works as it always did.
 public sealed class CsmLink {
  public MethodInfo Request,ToClient,ToServer,Result,Connect,Block,Process,Needs,Leave;public PropertyInfo Manager,Client,Status,Said;public Type RequestData,ResultData;public string Missing="";
  static object Get(object o,string p){return o.GetType().GetProperty(p).GetValue(o,null);}static void Set(object o,string p,object v){o.GetType().GetProperty(p).SetValue(o,v,null);}
  const BindingFlags All=BindingFlags.Public|BindingFlags.NonPublic|BindingFlags.Instance|BindingFlags.Static|BindingFlags.DeclaredOnly;
  static MethodInfo M(Type t,string name,params string[] p){if(t!=null)foreach(MethodInfo m in t.GetMethods(All)){if(m.Name!=name)continue;ParameterInfo[] a=m.GetParameters();bool ok=a.Length==p.Length;for(int i=0;ok&&i<p.Length;i++)ok=a[i].ParameterType.Name==p[i];if(ok)return m;}return null;}
  public static CsmLink Find(Assembly a){CsmLink c=new CsmLink();const string H="CSM.Commands.Handler.Internal.",D="CSM.Commands.Data.Internal.";Type man=a.GetType("CSM.Networking.MultiplayerManager"),cli=a.GetType("CSM.Networking.Client"),com=a.GetType("CSM.Commands.CommandInternal");c.RequestData=a.GetType(D+"ConnectionRequestCommand");c.ResultData=a.GetType(D+"ConnectionResultCommand");
   c.Request=M(a.GetType(H+"ConnectionRequestHandler"),"HandleOnServer","ConnectionRequestCommand","NetPeer");c.Result=M(a.GetType(H+"ConnectionResultHandler"),"Handle","ConnectionResultCommand");c.ToClient=M(com,"SendToClient","NetPeer","CommandBase");c.ToServer=M(com,"SendToServer","CommandBase");c.Connect=M(man,"ConnectToServer","ClientConfig","Action`1");c.Block=M(man,"BlockGameFirstJoin");c.Process=M(cli,"StartMainMenuEventProcessor");c.Leave=M(cli,"Disconnect","Boolean");c.Needs=M(a.GetType("CSM.Mods.ModCompat"),"NeedsToBePresent","PluginInfo");
   if(man!=null){c.Manager=man.GetProperty("Instance",All);c.Client=man.GetProperty("CurrentClient",All);}if(cli!=null){c.Status=cli.GetProperty("Status",All);c.Said=cli.GetProperty("ConnectionMessage",All);}
   foreach(FieldInfo f in typeof(CsmLink).GetFields(BindingFlags.Public|BindingFlags.Instance))if(f.Name!="Missing"&&f.GetValue(c)==null)c.Missing+=" "+f.Name;
   foreach(string p in new[]{"ModCount"})if(c.RequestData!=null&&c.RequestData.GetProperty(p)==null)c.Missing+=" "+p;foreach(string p in new[]{"Success","Reason","Mods"})if(c.ResultData!=null&&c.ResultData.GetProperty(p)==null)c.Missing+=" "+p;return c;}
  object Man{get{return Manager.GetValue(null,null);}}object Cli{get{return Client.GetValue(Man,null);}}
  internal string State{get{return Status.GetValue(Cli,null).ToString();}}internal string Words{get{return Said.GetValue(Cli,null) as string??"";}}
  internal void Join(object config,Action<bool> then){Process.Invoke(Cli,null);Connect.Invoke(Man,new[]{config,(object)then});}
  internal void Off(){if(State!="Disconnected")Leave.Invoke(Cli,new object[]{true});}
  internal void Joined(){Block.Invoke(Man,null);}
  internal bool Compares(PluginManager.PluginInfo p){return (bool)Needs.Invoke(null,new object[]{p});}

  // ---- the hooks ---- (CSM's own threads run them: they only note things down)
  internal static CsmLink Now;[ThreadStatic] static bool asked;internal static volatile object Config;internal static volatile Answer Got;
  internal sealed class Answer {internal List<string> Host;internal List<JpItem> Items;}
  internal void Install(Harmony h){h.Patch(ToServer,prefix:P("Asks"));h.Patch(Request,prefix:P("Hears"),postfix:P("Heard"));h.Patch(ToClient,prefix:P("Answers"));h.Patch(Result,prefix:P("Reads"));h.Patch(Connect,prefix:P("Goes"));}
  static HarmonyMethod P(string n){return new HarmonyMethod(typeof(CsmLink).GetMethod(n,BindingFlags.Public|BindingFlags.Static));}
  static int errors;static void Bad(string what,Exception ex){if(errors++<5)Debug.LogWarning("[RaceLab] Joining a server ("+what+"): "+ex.Message);}
  public static void Goes(object __0){Config=__0;}
  public static void Asks(object __0){try{if(Now!=null&&__0!=null&&__0.GetType()==Now.RequestData)Set(__0,"ModCount",JoinList.Ask(MpDoor.Code(CrashRecorder.Release))) /* (v35: which RaceLab this is, MpDoor) */;}catch(Exception ex){Bad("asking",ex);}}
  public static void Hears(object __0){asked=false;try{asked=__0!=null&&JoinList.Asked((int)Get(__0,"ModCount"));}catch(Exception ex){Bad("being asked",ex);}}
  public static void Heard(){asked=false;}
  public static void Answers(object __1){if(!asked||Now==null||__1==null||__1.GetType()!=Now.ResultData)return;try{List<string> m=Get(__1,"Mods") as List<string>;if((bool)Get(__1,"Success")||m==null)return;List<string> l=new List<string>(m);l.Add(JoinList.Write(m,JoinHost.Items()));Set(__1,"Mods",l);}catch(Exception ex){Bad("the list",ex);}}
  public static void Reads(object __0){try{List<string> m=__0==null?null:Get(__0,"Mods") as List<string>;if(m==null||(bool)Get(__0,"Success"))return;List<JpItem> l=JoinList.Take(m);if(l==null)return;Got=new Answer{Host=new List<string>(m),Items=l};
    Set(__0,"Reason","This server uses other assets: see the RaceLab window");}catch(Exception ex){Bad("reading the list",ex);}} /* (CSM opens its own message for the word "Mods" only) */
 }

 // What is on this computer, in CSM's terms.
 static class JoinHost {
  internal static string Name(Package.Asset a){return new EntryData(a).entryName.Split('(')[0].Trim();} // as CSM names it
  internal static ulong Of(Package p){if(p==null)return 0;PublishedFileId i=p.GetPublishedFileID();return i==PublishedFileId.invalid?0:i.AsUInt64;}
  internal static ulong Of(PluginManager.PluginInfo p){return p.isBuiltin||p.publishedFileID==PublishedFileId.invalid?0:p.publishedFileID.AsUInt64;}
  internal static string Name(PluginManager.PluginInfo p){try{IUserMod m=p.userModInstance as IUserMod;return m==null?null:m.Name;}catch(Exception){return null;}}
  internal static bool Harmonic(PluginManager.PluginInfo p){try{object m=p.userModInstance;return m!=null&&m.GetType().FullName=="CitiesHarmony.Mod";}catch(Exception){return false;}}
  internal static List<JpItem> Items(){Dictionary<ulong,JpItem> d=new Dictionary<ulong,JpItem>();List<JpItem> l=new List<JpItem>();bool mods=false;foreach(PluginManager.PluginInfo p in PluginManager.instance.GetPluginsInfo()){if(p==null||!p.isEnabled)continue;ulong id=Of(p);if(id==0)continue;if(CsmLink.Now.Compares(p)){string n=Name(p);if(n==null)continue;mods=true;JpItem i;if(!d.TryGetValue(id,out i)){d[id]=i=new JpItem{Id=id,Kind=JpItem.Mod};l.Add(i);}i.Names.Add(n);}}
   if(mods)foreach(PluginManager.PluginInfo p in PluginManager.instance.GetPluginsInfo())if(p!=null&&p.isEnabled&&Of(p)!=0&&Harmonic(p)&&!d.ContainsKey(Of(p))){JpItem i=new JpItem{Id=Of(p),Kind=JpItem.Helper};i.Names.Add("Harmony");d[i.Id]=i;l.Add(i);}
   foreach(Package.Asset a in PackageManager.FilterAssets(UserAssetType.CustomAssetMetaData)){if(!a.isEnabled)continue;ulong id=Of(a.package);if(id==0)continue;JpItem i;if(!d.TryGetValue(id,out i)){d[id]=i=new JpItem{Id=id,Kind=JpItem.Asset};l.Add(i);}i.Names.Add(Name(a));}return l;}
  internal static List<JpThing> Mine(){List<JpThing> l=new List<JpThing>();foreach(PluginManager.PluginInfo p in PluginManager.instance.GetPluginsInfo()){if(p==null)continue;bool on=p.isEnabled;try{if(on&&!CsmLink.Now.Compares(p))continue;}catch(Exception){continue;}string n=Name(p);if(n!=null)l.Add(new JpThing{Name=n,Id=Of(p),On=on,What=p});}
   foreach(Package.Asset a in PackageManager.FilterAssets(UserAssetType.CustomAssetMetaData))l.Add(new JpThing{Name=Name(a),Id=Of(a.package),On=a.isEnabled,What=a});return l;}
 }

 // The window in the main menu, the downloads, and putting everything back. Lives as long as the game does.
 public sealed class JoinShow:MonoBehaviour {
  enum Step {None,List,Coming,Fitting,Joining,Failed,Back}
  static JoinShow one;Step step;UiWindow window;Vector2 scroll;CsmLink link;float lookAt,tickAt,since,joinAt,idle,speedAt;string trouble="";float menuAt,lookBack;int errors,tries,again;bool keep,guest,left_,started,quitting;string agreed;double speed;float doneWas;
  List<string> host=new List<string>(),left=new List<string>();List<JpItem> items=new List<JpItem>(),need=new List<JpItem>();int offs;long free=-1;object config;volatile int joined; // joined: 1 in, 2 refused (another thread says so)
  JoinUndo undo=new JoinUndo();static string File_{get{return Plat.Data("RaceLab.join");}}
  readonly HashSet<ulong> installed=new HashSet<ulong>();readonly Dictionary<ulong,float> begun=new Dictionary<ulong,float>(),moved=new Dictionary<ulong,float>(),askedAt=new Dictionary<ulong,float>();readonly Dictionary<ulong,int> askedBy=new Dictionary<ulong,int>();
  public static void Begin(){if(one!=null||GameObject.Find("RaceLab join")!=null)return;GameObject g=new GameObject("RaceLab join");DontDestroyOnLoad(g);one=g.AddComponent<JoinShow>();}
  // RaceLab is switched off: nothing of it stays behind.
  public static void End(){if(one==null)return;one.Quit();if(one.link!=null)new Harmony("local.racelab.join").UnpatchAll("local.racelab.join");CsmLink.Now=null;Destroy(one.gameObject);one=null;}
  void Bad(string what,Exception ex){if(errors++<8)Debug.LogWarning("[RaceLab] Joining a server ("+what+"): "+ex);}
  static bool InMenu{get{LoadingManager l=LoadingManager.exists?LoadingManager.instance:null;return l!=null&&!l.m_loadingComplete&&!l.m_currentlyLoading;}}
  static Workshop Shop_{get{return PlatformService.workshop;}}

  void Awake(){try{if(File.Exists(File_))undo=JoinUndo.Read(File.ReadAllLines(File_));Shop_.eventUGCRequestUGCDetailsCompleted+=Details;Shop_.eventWorkshopItemInstalled+=Installed;}catch(Exception ex){Bad("starting",ex);}}
  void OnDestroy(){try{Shop_.eventUGCRequestUGCDetailsCompleted-=Details;Shop_.eventWorkshopItemInstalled-=Installed;}catch(Exception){}}
  void OnApplicationQuit(){Quit();}
  void Quit(){if(quitting)return;quitting=true;try{Dictionary<string,bool> a=new Dictionary<string,bool>(undo.Assets),m=new Dictionary<string,bool>(undo.Mods);PutBack(true);foreach(KeyValuePair<string,bool> k in a)undo.Assets[k.Key]=k.Value;foreach(KeyValuePair<string,bool> k in m)undo.Mods[k.Key]=k.Value;Save();Remove(true);}catch(Exception ex){Bad("closing",ex);}} /* (the switches stay on the record: the game may have written its settings already; the next start sets them once more) */
  void Save(){if(undo.Empty){if(File.Exists(File_))File.Delete(File_);}else SafeFile.Lines(File_,undo.Lines());}

  void Update(){float now=Time.realtimeSinceStartup;try{
    if(link==null&&now>=lookAt){lookAt=now+3f;foreach(Assembly a in AppDomain.CurrentDomain.GetAssemblies())if(a.GetName().Name=="CSM"&&a.GetType("CSM.Networking.MultiplayerManager")!=null){link=CsmLink.Find(a);if(link.Missing.Length>0){Debug.LogWarning("[RaceLab] This version of CSM is not known, so its asset list can't be downloaded here (missing:"+link.Missing+")");lookAt=float.MaxValue;link=null;break;}CsmLink.Now=link;link.Install(new Harmony("local.racelab.join"));Debug.Log("[RaceLab] CSM found: RaceLab can list and download what a server needs.");break;}}
    // what a crash left behind
    if(InMenu)UiWindow.Shields();
    if(!started&&(menuAt+=InMenu?Time.unscaledDeltaTime:0f)>1f&&now>=lookBack){lookBack=now+1f;if(undo.Empty)started=true;else{PutBack(menuAt>60f);if(!undo.States){started=true;Debug.Log("[RaceLab] Put back what was switched or downloaded to join a server the last time.");Remove(false);}}} /* (as soon as the game has read its assets: before a city can be loaded without them) */
    if(link!=null&&CsmLink.Got!=null&&InMenu){CsmLink.Answer a=CsmLink.Got;CsmLink.Got=null;Arrived(a);}
    if(InMenu&&step!=Step.None){Ui.Watch();if(now>=tickAt){tickAt=now+.25f;Tick(now);}}
    // back in the main menu, or never got in
    if(guest&&link.State=="Disconnected"){guest=false;left_=true;idle=0f;PutBack(true);} /* (at once: the next thing may be a city of their own, and that needs its assets) */
    if(left_&&step==Step.None){idle=InMenu?idle+Time.unscaledDeltaTime:0f;if(idle>2f){left_=false;if(undo.Subs.Count>0)Open(Step.Back);}}
   }catch(Exception ex){Bad("step "+step,ex);if(errors>7&&step!=Step.None)Close();}}

  void Open(Step s){step=s;since=Time.realtimeSinceStartup;}
  void Close(){step=Step.None;UiWindow.Shields();}

  // ---- the list ----
  void Arrived(CsmLink.Answer a){host=a.Host;items=a.Items;config=CsmLink.Config;joined=0;trouble="";List<JpThing> on=new List<JpThing>(),off=new List<JpThing>();left=new List<string>();List<string> miss=JoinList.Fit(host,JoinHost.Mine(),Ids(),on,off);need=JoinList.Need(miss,items,Here,left);offs=off.Count;need.Sort((x,y)=>x.Kind!=y.Kind?y.Kind.CompareTo(x.Kind):string.Compare(x.Name,y.Name,StringComparison.OrdinalIgnoreCase));
   askedAt.Clear();askedBy.Clear();scroll=Vector2.zero;try{free=new DriveInfo(Path.GetPathRoot(Application.dataPath)).AvailableFreeSpace;}catch(Exception){free=-1;}
   Debug.Log("[RaceLab] This server needs "+need.Count+" Workshop items that are not here, "+left.Count+" things that are not on the Workshop; to switch on "+on.Count+", off "+off.Count);
   if(agreed==For()&&need.Count==0&&left.Count==0&&again++<3){Open(Step.Fitting);return;} /* (they agreed to it a moment ago: only the switches again) */Open(Step.List);}
  HashSet<ulong> Ids(){HashSet<ulong> h=new HashSet<ulong>();foreach(JpItem i in items)h.Add(i.Id);return h;}
  static bool There(ulong id){string p=Shop_.GetSubscribedItemPath(new PublishedFileId(id));return !string.IsNullOrEmpty(p)&&Directory.Exists(p);}
  bool Here(JpItem i){if(i.Kind==JpItem.Helper)foreach(PluginManager.PluginInfo p in PluginManager.instance.GetPluginsInfo())if(p!=null&&p.isEnabled&&JoinHost.Harmonic(p))return true;return There(i.Id);}
  void Details(UGCDetails d,bool bad){try{if(bad)return;ulong id=d.publishedFileId.AsUInt64;foreach(JpItem i in need)if(i.Id==id){if(d.result==Result.OK){if(!string.IsNullOrEmpty(d.title))i.Title=d.title;long z=(uint)d.fileSize;if(z>0)i.Size=z;}askedBy[id]=99;}}catch(Exception ex){Bad("a size",ex);}}
  void Sizes(float now){int busy=0;foreach(JpItem i in need){int n;float t;askedBy.TryGetValue(i.Id,out n);if(n>=3)continue;if(askedAt.TryGetValue(i.Id,out t)&&now-t<6f){busy++;continue;}if(busy>=6)return;askedAt[i.Id]=now;askedBy[i.Id]=n+1;busy++;Shop_.RequestItemDetails(new PublishedFileId(i.Id));}}

  // ---- the downloads ----
  void Installed(PublishedFileId id){installed.Add(id.AsUInt64);}
  static bool Subscribed(ulong id){PublishedFileId[] a=Shop_.GetSubscribedItems();if(a!=null)foreach(PublishedFileId p in a)if(p.AsUInt64==id)return true;return false;}
  string For(){return string.Join("\n",host.ToArray());} // which server, as far as this goes
  void Start_(){agreed=For();again=0;trouble="";HashSet<ulong> had=new HashSet<ulong>();PublishedFileId[] a=Shop_.GetSubscribedItems();if(a!=null)foreach(PublishedFileId p in a)had.Add(p.AsUInt64);
   foreach(JpItem i in need){if(i.State!=JpItem.Here){i.State=JpItem.Waiting;i.Part=0f;}if(!had.Contains(i.Id)&&!undo.Subs.Contains(i.Id))undo.Subs.Add(i.Id);} /* (what they had before is theirs, and stays) */
   int u;undo.Size=Math.Max(undo.Size,JoinList.Sum(need,out u));Save();begun.Clear();moved.Clear();speed=0;doneWas=0f;speedAt=Time.realtimeSinceStartup;Open(need.Count==0?Step.Fitting:Step.Coming);}
  void Coming(float now){int busy=0,bad=0,here=0;foreach(JpItem i in need){if(i.State==JpItem.Here){here++;continue;}if(i.State==JpItem.Failed){bad++;continue;}if(i.State==JpItem.Waiting)continue;PublishedFileId id=new PublishedFileId(i.Id);float p=Shop_.GetSubscribedItemProgress(id);if(p>i.Part+.0005f){i.Part=p;moved[i.Id]=now;}
     if((installed.Contains(i.Id)||p<0f&&now-begun[i.Id]>2f)&&There(i.Id)){i.State=JpItem.Here;here++;continue;}if(now-moved[i.Id]>120f){i.State=JpItem.Failed;bad++;continue;}busy++;}
   foreach(JpItem i in need){if(busy>=4)break;if(i.State!=JpItem.Waiting)continue;installed.Remove(i.Id);begun[i.Id]=moved[i.Id]=now;i.State=JpItem.Coming;busy++;if(There(i.Id)&&Subscribed(i.Id))continue;if(!Shop_.Subscribe(new PublishedFileId(i.Id)))i.State=JpItem.Failed;}
   float d=JoinList.Done(need);if(now-speedAt>=2f){double v=(d-doneWas)/(now-speedAt);speed=speed<=0?v:speed*.7+v*.3;doneWas=d;speedAt=now;}
   if(here==need.Count)Open(Step.Fitting);else if(busy==0&&here+bad==need.Count){trouble=bad+(bad==1?" item":" items")+" could not be downloaded. It may have been taken off the Workshop, or Steam is offline.";Open(Step.Failed);}}
  bool Stuck{get{float now=Time.realtimeSinceStartup,last=0f;foreach(float f in moved.Values)last=Mathf.Max(last,f);return last>0f&&now-last>20f;}}

  // ---- the switches ---- (each noted down before it is thrown)
  static string Key(PluginManager.PluginInfo p){return p.modPath;}
  void Switch(JpThing t,bool on){Package.Asset a=t.What as Package.Asset;PluginManager.PluginInfo p=t.What as PluginManager.PluginInfo;try{if(a!=null)a.isEnabled=on;else if(p!=null)p.isEnabled=on;}catch(Exception ex){Bad("switching "+t.Name,ex);}}
  void Fitting(float now){if(now-since<1.5f)return;List<JpThing> on=new List<JpThing>(),off=new List<JpThing>();List<string> miss=JoinList.Fit(host,JoinHost.Mine(),Ids(),on,off);if(miss.Count>0&&now-since<20f)return; /* (the game is still taking them in) */
   if(miss.Count>0){trouble="These are still missing: "+string.Join(", ",miss.GetRange(0,Math.Min(6,miss.Count)).ToArray())+(miss.Count>6?" and "+(miss.Count-6)+" more":"")+". The host may have updated something: try again.";Open(Step.Failed);return;}
   List<JpThing> both=new List<JpThing>(on);both.AddRange(off);foreach(PluginManager.PluginInfo p in PluginManager.instance.GetPluginsInfo())if(p!=null&&!p.isEnabled&&undo.Subs.Contains(JoinHost.Of(p))&&JoinHost.Harmonic(p)){JpThing h=new JpThing{Name="Harmony",What=p};on.Insert(0,h);both.Insert(0,h);}
   foreach(JpThing t in both){Package.Asset a=t.What as Package.Asset;PluginManager.PluginInfo p=t.What as PluginManager.PluginInfo;if(undo.Subs.Contains(t.Id))continue;if(a!=null)JoinUndo.Was(undo.Assets,a.fullName,t.On);else if(p!=null)JoinUndo.Was(undo.Mods,Key(p),t.On);}Save();
   foreach(JpThing t in off)Switch(t,false);foreach(JpThing t in on)Switch(t,true);tries=0;Join();}
  // all: also forget what isn't there any more.
  void PutBack(bool all){if(!undo.States)return;foreach(KeyValuePair<string,bool> k in new List<KeyValuePair<string,bool>>(undo.Assets)){Package.Asset a=PackageManager.FindAssetByName(k.Key);if(a==null)continue;if(a.isEnabled!=k.Value)a.isEnabled=k.Value;undo.Assets.Remove(k.Key);}
   foreach(PluginManager.PluginInfo p in PluginManager.instance.GetPluginsInfo()){bool on;if(p==null||!undo.Mods.TryGetValue(Key(p),out on))continue;undo.Mods.Remove(Key(p));if(p.isEnabled!=on)try{p.isEnabled=on;}catch(Exception ex){Bad("switching back",ex);}}
   if(all){undo.Assets.Clear();undo.Mods.Clear();}Save();}
  // Steam deletes the files of what is no longer subscribed to as soon as the game is closed. wait: the game is closing, so give Steam a
  // moment to answer; what it didn't confirm stays on the record, and goes at the next start.
  void Remove(bool wait){if(undo.Subs.Count==0)return;foreach(ulong id in undo.Subs)Shop_.Unsubscribe(new PublishedFileId(id));if(!wait){StartCoroutine(Gone());return;}System.Diagnostics.Stopwatch w=System.Diagnostics.Stopwatch.StartNew();do{System.Threading.Thread.Sleep(50);try{PlatformService.RunCallbacks();}catch(Exception){break;}Confirm();}while(undo.Subs.Count>0&&w.ElapsedMilliseconds<2500);Save();}
  void Confirm(){HashSet<ulong> on=new HashSet<ulong>();PublishedFileId[] a=Shop_.GetSubscribedItems();if(a==null)return;foreach(PublishedFileId p in a)on.Add(p.AsUInt64);undo.Subs.RemoveAll(i=>!on.Contains(i));if(undo.Subs.Count==0)undo.Size=0;}
  IEnumerator Gone(){for(int k=0;k<20&&undo.Subs.Count>0;k++){yield return new WaitForSeconds(.5f);try{Confirm();}catch(Exception ex){Bad("deleting",ex);break;}}try{Save();}catch(Exception ex){Bad("deleting",ex);}}
  void Cancel(){agreed=null;if(step==Step.Joining)try{link.Off();}catch(Exception ex){Bad("letting go",ex);}PutBack(true);Remove(false);foreach(JpItem i in need){i.State=JpItem.Waiting;i.Part=0f;}Close();}

  // ---- joining ----
  void Join(){joined=0;joinAt=Time.realtimeSinceStartup;Open(Step.Joining);if(link.State!="Disconnected"){joined=2;return;}link.Join(config,ok=>{joined=ok?1:2;});}
  void Joining(float now){if(joined==0){if(now-joinAt>60f){trouble="The server did not answer.";Open(Step.Failed);}return;}if(joined==1){guest=true;left_=false;idle=0f;if(keep){foreach(JpItem i in need)undo.Subs.Remove(i.Id);if(undo.Subs.Count==0)undo.Size=0;Save();}link.Joined();foreach(ColossalFramework.UI.UIComponent c in ColossalFramework.UI.UIView.GetAView().GetComponentsInChildren<ColossalFramework.UI.UIComponent>())if(c.name=="JoinGamePanel")c.isVisible=false;Close();return;}
   if(CsmLink.Got!=null)return;string w=link.Words;if((w.IndexOf("already joining",StringComparison.OrdinalIgnoreCase)>=0||link.State!="Disconnected")&&tries<12){if(now-joinAt>6f){tries++;Join();}return;}trouble=w.Length>0?w:"The server could not be reached.";Open(Step.Failed);}

  void Tick(float now){if(step==Step.List)Sizes(now);else if(step==Step.Coming){Sizes(now);Coming(now);}else if(step==Step.Fitting)Fitting(now);else if(step==Step.Joining)Joining(now);}

  // ---- the window ----
  void OnGUI(){if(step==Step.None||!InMenu)return;try{if(window==null)window=new UiWindow(984391,"Join a server",new Rect(620,150,680,740),0f,520f,420f){Icon=Ic.People,Tint=Ui.Good};if(!window.Draw(Body)){if(step==Step.Back)Close();else Cancel();}}catch(ExitGUIException){throw;}catch(Exception ex){Bad("the window",ex);}}
  void Body(){
   if(step==Step.Back){Ui.Section("Back from the server",Ic.Check);GUILayout.Label(undo.Subs.Count+(undo.Subs.Count==1?" item was":" items were")+" downloaded to play there"+(undo.Size>0?" ("+JoinList.Bytes(undo.Size)+")":"")+". RaceLab removes them when you close the game, and Steam frees the space then. Until that, you can join again without a download.",Ui.Body);Ui.Hint("Your own assets and mods are switched as they were before.");
    if(Ui.Button(Ic.Check,"Fine",Ui.Primary))Close();if(Ui.Button(Ic.Trash,"Remove them now"))Cancel();if(Ui.Button(Ic.Heart,"Keep them for good")){undo.Subs.Clear();undo.Size=0;Save();Close();}return;}
   int mods=0;foreach(JpItem i in need)if(i.Kind!=JpItem.Asset)mods++;float w=window.Inner;
   if(step==Step.List||step==Step.Failed){Ui.Section("What this server needs",Ic.Down);if(need.Count>0){GUILayout.BeginHorizontal();Ui.Stat(need.Count.ToString(),need.Count==1?"item to download":"items to download",Ui.Text,w/3f);int u;long s=JoinList.Sum(need,out u);Ui.Stat(u==need.Count?"...":JoinList.Bytes(s)+(u>0?"+":""),u>0?"in all, "+u+" not known":"in all",Ui.Good,w/3f);Ui.Stat(free<0?"?":JoinList.Bytes(free),"free on this drive",free>=0&&free<s*3/2?Ui.Bad:Ui.Dim,w/3f);GUILayout.EndHorizontal();}
    else GUILayout.Label("You have everything it needs.",Ui.Body);}
   else{Ui.Section(step==Step.Coming?"Downloading":step==Step.Fitting?"Getting ready":"Joining",Ic.Down);float d=step==Step.Coming?JoinList.Done(need):1f;int here=0;foreach(JpItem i in need)if(i.State==JpItem.Here)here++;int u;long s=JoinList.Sum(need,out u);
    Ui.Meter(step==Step.Coming?here+" of "+need.Count+" items   "+JoinList.Bytes((long)(s*(double)d))+" of "+JoinList.Total(need):step==Step.Fitting?"The game takes the new assets in":tries>0?"Somebody else is joining: waiting for our turn":"Connecting to the server",d,Ui.Good,w);
    if(step==Step.Coming)Ui.Hint(Stuck?"Steam is not sending anything right now. Look in Steam under Settings, Downloads: \"Allow downloads during gameplay\" has to be on.":Mathf.RoundToInt(d*100f)+"%   "+(speed>0?JoinList.Left((1f-d)/speed):"")+"   You join by yourself when it is through.");}
   if(trouble.Length>0&&step==Step.Failed){GUILayout.Label(trouble,Ui.Body);}
   if(left.Count>0){Ui.Section("Can't be downloaded",Ic.Warn);GUILayout.Label("The host has "+left.Count+(left.Count==1?" thing":" things")+" that RaceLab can't get from the Workshop, so the server would not let you in: "+string.Join(", ",left.GetRange(0,Math.Min(8,left.Count)).ToArray())+(left.Count>8?" and "+(left.Count-8)+" more":"")+".",Ui.Body);Ui.Hint("Ask the host to switch those off, or to send you the files.");}
   if(offs>0)Ui.Hint(offs+(offs==1?" asset or mod of yours is":" assets and mods of yours are")+" not used there. CSM asks for the same ones on both sides, so RaceLab switches them off while you play and on again afterwards.");
   if(step==Step.List&&mods>0)Ui.Hint((mods==1?"One of them is a mod":mods+" of them are mods")+": programs that run in your game. Only join people you trust.");
   if(need.Count>0){scroll=Ui.BeginScroll(scroll);float h=Ui.Px(38);Rect r=GUILayoutUtility.GetRect(1f,h*need.Count,GUILayout.ExpandWidth(true));if(Event.current.type==EventType.Repaint){int a=Mathf.Max(0,(int)(scroll.y/h)-1),b=Mathf.Min(need.Count,a+(int)(Screen.height/h)+3);for(int k=a;k<b;k++)Row(new Rect(r.x,r.y+k*h,r.width,h-Ui.Px(3)),need[k]);}Ui.EndScroll();}else GUILayout.FlexibleSpace();
   if(step==Step.List||step==Step.Failed){if(left.Count==0){if(need.Count>0&&step==Step.List)keep=Ui.Switch(keep,"Keep the files after playing","Off: they are removed again when you close the game. What you had before is never touched.");if(Ui.Button(step==Step.Failed?Ic.Refresh:Ic.Play,step==Step.Failed?"Try again":need.Count>0?"Download and join ("+JoinList.Total(need)+")":"Join",Ui.Primary,38f)){if(step==Step.Failed)foreach(JpItem i in need)if(i.State==JpItem.Failed)i.State=JpItem.Waiting;Start_();}}
    if(Ui.Button(Ic.Close,left.Count>0?"Close":"Cancel"))Cancel();}
   else if(Ui.Button(Ic.Close,step==Step.Coming?"Cancel, and remove what is here already":"Cancel"))Cancel();}
  static void Row(Rect r,JpItem i){Ui.Fill(r,Ui.Px(5),new Color(1f,1f,1f,.05f));if(i.State==JpItem.Coming&&i.Part>0f)Ui.Fill(new Rect(r.x,r.y,r.width*Mathf.Clamp01(i.Part),r.height),Ui.Px(5),new Color(Ui.Good.r,Ui.Good.g,Ui.Good.b,.22f));float p=Ui.Px(8),s=Ui.Px(18);Ui.Icon(new Rect(r.x+p,r.y+(r.height-s)*.5f,s,s),i.State==JpItem.Here?Ic.Check:i.State==JpItem.Failed?Ic.Warn:i.Kind==JpItem.Asset?Ic.Home:Ic.Gear,i.State==JpItem.Here?Ui.Good:i.State==JpItem.Failed?Ui.Bad:Ui.Dim);
   float side=Ui.Px(130);Ui.Write(new Rect(r.x+p*2f+s,r.y,r.width-side-s-p*3f,r.height),i.Name+(i.Kind==JpItem.Asset?"":"   (mod)"),Ui.Small,Ui.Text);Ui.Write(new Rect(r.xMax-side,r.y,side-p,r.height),i.State==JpItem.Failed?"failed":i.State==JpItem.Coming?Mathf.RoundToInt(Mathf.Clamp01(i.Part)*100f)+"% of "+JoinList.Bytes(i.Size):i.Size>=0?JoinList.Bytes(i.Size):"...",Ui.Small,Ui.Dim);}
 }
}
