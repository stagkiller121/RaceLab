using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using ColossalFramework;
using HarmonyLib;
using UnityEngine;
namespace CitiesStreetRacing {
 // v35. What the rest of the mod asks: is this a city with several players, and whose computer is this?
 public static class Mp {
  public static volatile bool On;      // a city shared through CSM is running here
  public static volatile bool Host;    // ... and it is this computer's
  public static volatile bool Racing;  // ... with the racing server's rules: the clock always runs at normal speed, nobody builds, guests stay in racer mode
  public static bool Guest{get{return On&&!Host;}}
  public static volatile bool Coming;  // this computer is loading somebody else's city: what their save says about THEIR citizen, chases and races isn't ours
  public static volatile int Tried;    // somebody tried to build or to stop the clock (counted: MpShow says why it does nothing)
  // Slow motion and the like: only where nobody else is (another player's car would race through it).
  public static void Pace(float scale){Time.timeScale=On?1f:scale;}
 }

 // CSM, by name: nothing of it is there when RaceLab is built, and it needn't be there at all. All of what is used is looked up at once
 // (Missing: what this version of it hasn't got), and then the hooks go on, in the main menu, with no city running.
 public sealed class MpLink {
  internal static MpLink Now;public string Missing="",Lost="";const BindingFlags All=BindingFlags.Public|BindingFlags.NonPublic|BindingFlags.Instance|BindingFlags.Static|BindingFlags.DeclaredOnly;
  PropertyInfo man,role,blocked,server,client,players,serverState,host,cStatus,cPlayer,cConfig,pName,pPeer,pLate,pStatus,ignore;MethodInfo stop,stable,anew,freeWait,goOn,isIgnored,startIgnore,endIgnore,send,peerId,raw,rawAt,rawSize,toClient;FieldInfo pauseTo,speedTo,loadingPlayer;Type result;object reliable,quick;
  MethodInfo inClient,inServer,asks,toAll;
  void Need(object o,string what){if(o==null)Missing+=" "+what;}
  static MethodInfo M(Type t,string name,params string[] p){for(;t!=null&&t!=typeof(object);t=t.BaseType)foreach(MethodInfo m in t.GetMethods(All)){if(m.Name!=name)continue;ParameterInfo[] a=m.GetParameters();bool ok=a.Length==p.Length;for(int i=0;ok&&i<p.Length;i++)ok=a[i].ParameterType.Name==p[i];if(ok)return m;}return null;}
  static PropertyInfo P(Type t,string name){for(;t!=null&&t!=typeof(object);t=t.BaseType){PropertyInfo p=t.GetProperty(name,All);if(p!=null)return p;}return null;}
  static MethodInfo G(Type t,string name){PropertyInfo p=P(t,name);return p==null?null:p.GetGetMethod(true);}

  public static MpLink Find(Assembly a){MpLink l=new MpLink();Type m=a.GetType("CSM.Networking.MultiplayerManager"),s=a.GetType("CSM.Networking.Server"),c=a.GetType("CSM.Networking.Client"),h=a.GetType("CSM.Helpers.SpeedPauseHelper"),w=a.GetType("CSM.Commands.Handler.Game.SpeedPauseResponseHandler"),j=a.GetType("CSM.Commands.Handler.Internal.ConnectionRequestHandler"),com=a.GetType("CSM.Commands.CommandInternal");
   l.Need(l.man=P(m,"Instance"),"Instance");l.Need(l.role=P(m,"CurrentRole"),"CurrentRole");l.Need(l.blocked=P(m,"GameBlocked"),"GameBlocked");l.Need(l.server=P(m,"CurrentServer"),"CurrentServer");l.Need(l.client=P(m,"CurrentClient"),"CurrentClient");l.Need(l.stop=M(m,"StopEverything"),"StopEverything");
   l.Need(l.players=P(s,"ConnectedPlayers"),"ConnectedPlayers");l.Need(l.serverState=P(s,"Status"),"Server.Status");l.Need(l.host=P(s,"HostPlayer"),"HostPlayer");l.Need(l.cStatus=P(c,"Status"),"Client.Status");l.Need(l.cPlayer=P(c,"ClientPlayer"),"ClientPlayer");l.Need(l.cConfig=P(c,"Config"),"Client.Config");
   Type p=a.GetType("CSM.Networking.CSMPlayer"); /* (what the server keeps of a guest: with its connection; the names in it are those of every player) */l.Need(l.pName=P(p,"Username"),"Username");l.Need(l.pPeer=P(p,"NetPeer"),"NetPeer");l.Need(l.pLate=P(p,"Latency"),"Latency");l.Need(l.pStatus=P(p,"Status"),"Player.Status");
   l.Need(l.stable=M(h,"IsStable"),"IsStable");l.Need(l.anew=M(h,"ResetSpeedAndPauseState"),"ResetSpeedAndPauseState");l.Need(l.pauseTo=h==null?null:h.GetField("PauseTarget",All),"PauseTarget");l.Need(l.speedTo=h==null?null:h.GetField("SpeedTarget",All),"SpeedTarget");l.Need(l.freeWait=M(w,"ResetWaitingId"),"ResetWaitingId");
   l.Need(l.loadingPlayer=j==null?null:Field(j,"WorldLoadingPlayer"),"WorldLoadingPlayer");l.Need(l.goOn=M(j,"AllGamesBlocked"),"AllGamesBlocked");l.Need(l.asks=M(j,"HandleOnServer","ConnectionRequestCommand","NetPeer"),"HandleOnServer");l.Need(l.toAll=M(com,"SendToAll","CommandBase"),"SendToAll");l.Need(l.toClient=M(com,"SendToClient","NetPeer","CommandBase"),"SendToClient");l.Need(l.result=a.GetType("CSM.Commands.Data.Internal.ConnectionResultCommand"),"ConnectionResultCommand");
   Type peer=l.pPeer==null?null:l.pPeer.PropertyType,way=peer==null?null:peer.Assembly.GetType("LiteNetLib.DeliveryMethod"),read=peer==null?null:peer.Assembly.GetType("LiteNetLib.NetPacketReader");l.Need(l.send=M(peer,"Send","Byte[]","DeliveryMethod"),"NetPeer.Send");l.peerId=G(peer,"Id");if(l.peerId==null&&peer!=null&&peer.GetField("Id",All)==null)l.Missing+=" NetPeer.Id";l.peerIdField=peer==null?null:peer.GetField("Id",All);
   l.Need(l.raw=G(read,"RawData"),"RawData");l.Need(l.rawAt=G(read,"UserDataOffset"),"UserDataOffset");l.Need(l.rawSize=G(read,"UserDataSize"),"UserDataSize");if(way!=null)try{l.reliable=Enum.Parse(way,"ReliableOrdered");l.quick=Enum.Parse(way,"Unreliable");}catch(Exception){}l.Need(l.reliable,"ReliableOrdered");l.Need(l.quick,"Unreliable");
   l.Need(l.inClient=M(c,"ListenerOnNetworkReceiveEvent","NetPeer","NetPacketReader","DeliveryMethod"),"Client listener");l.Need(l.inServer=M(s,"ListenerOnNetworkReceiveEvent","NetPeer","NetPacketReader","DeliveryMethod"),"Server listener");
   Type ig=null;if(l.toAll!=null)ig=l.toAll.GetParameters()[0].ParameterType.Assembly.GetType("CSM.API.Helpers.IgnoreHelper");l.Need(l.ignore=P(ig,"Instance"),"IgnoreHelper");l.Need(l.isIgnored=M(ig,"IsIgnored"),"IsIgnored");l.Need(l.startIgnore=M(ig,"StartIgnore"),"StartIgnore");l.Need(l.endIgnore=M(ig,"EndIgnore"),"EndIgnore");return l;}
  FieldInfo peerIdField;
  static FieldInfo Field(Type t,string n){FieldInfo f=t.GetField(n,All);return f??t.GetField("<"+n+">k__BackingField",All);}

  // ---- what is asked of it ----
  object Man{get{return man.GetValue(null,null);}}
  object Server_{get{return server.GetValue(Man,null);}}object Client_{get{return client.GetValue(Man,null);}}
  internal string Role{get{return role.GetValue(Man,null).ToString();}} // None, Client, Server
  internal bool Joining{get{return (bool)blocked.GetValue(Man,null);}}
  internal bool ServerRuns{get{return serverState.GetValue(Server_,null).ToString()=="Running";}}
  internal string ClientIs{get{return cStatus.GetValue(Client_,null).ToString();}}
  internal string MyName{get{object p=Role=="Server"?host.GetValue(Server_,null):cPlayer.GetValue(Client_,null);string n=p==null?null:pName.GetValue(p,null) as string;if(string.IsNullOrEmpty(n)&&Role=="Client"){object c=cConfig.GetValue(Client_,null);PropertyInfo u=c==null?null:c.GetType().GetProperty("Username");n=u==null?null:u.GetValue(c,null) as string;}return n??"";}}
  internal int MyPing{get{object p=cPlayer.GetValue(Client_,null);return p==null?-1:(int)Math.Min(99999L,Convert.ToInt64(pLate.GetValue(p,null)));}}
  internal void Leave(){stop.Invoke(Man,null);}
  internal sealed class Row {internal object Peer;internal int Id;internal string Name;internal int Ping;internal bool In;} // Id: 1 and up (0 is the host)
  // (the simulation's thread: CSM changes the list there)
  internal List<Row> Rows(){List<Row> l=new List<Row>();foreach(object p in ((IDictionary)players.GetValue(Server_,null)).Values){object q=pPeer.GetValue(p,null);if(q!=null)l.Add(new Row{Peer=q,Id=IdOf(q),Name=pName.GetValue(p,null) as string??"",Ping=(int)Math.Min(99999L,Convert.ToInt64(pLate.GetValue(p,null))),In=pStatus.GetValue(p,null).ToString()=="Connected"});}return l;}
  internal int IdOf(object peer){return (int)(peerId!=null?peerId.Invoke(peer,null):peerIdField.GetValue(peer))+1;}
  internal static Action<object,byte[],bool> Probe; /* (the tests) */
  internal void Send(object peer,byte[] d,bool sure){if(Probe!=null){Probe(peer,d,sure);return;}try{send.Invoke(peer,new[]{d,sure?reliable:quick});}catch(Exception ex){Bad("sending",ex);}} // (the network library takes it from any thread)

  // ---- the clock ---- (the simulation's thread)
  internal bool Stable{get{return (bool)stable.Invoke(null,null);}}
  internal void Play(){pauseTo.SetValue(null,(bool?)false);speedTo.SetValue(null,(int?)1);} // as if somebody had pressed the button: CSM agrees on it with everybody
  // Out of an agreement that will never come about: paused, and nothing awaited. (On every computer; then the host starts the clock.)
  internal void Free(){pauseTo.SetValue(null,null);speedTo.SetValue(null,null);freeWait.Invoke(null,null);anew.Invoke(null,null);}
  // ... and somebody was at the door meanwhile: they are let in now, as CSM does once everything stands.
  internal void Welcome(){if(loadingPlayer.GetValue(null)!=null)goOn.Invoke(null,null);}
  internal static bool Told{get{MpLink l=Now;return l!=null&&(bool)l.isIgnored.Invoke(l.ignore.GetValue(null,null),null);}} // CSM is just doing here what was done elsewhere
  internal void Quietly(Action a){object i=ignore.GetValue(null,null);startIgnore.Invoke(i,null);try{a();}finally{endIgnore.Invoke(i,null);}}

  // ================================================================== the hooks
  internal sealed class Post {internal object From;internal byte[] D;}
  static readonly Queue<Post> post=new Queue<Post>();static int errors;
  internal static void Bad(string what,Exception ex){if(errors++<12)Debug.LogWarning("[RaceLab] Multiplayer ("+what+"): "+(ex.InnerException??ex));}
  internal static Post Next(){lock(post)return post.Count>0?post.Dequeue():null;}internal static void Empty(){lock(post)post.Clear();}
  static HarmonyMethod H(string n,int priority=Priority.First){return new HarmonyMethod(typeof(MpLink).GetMethod(n,BindingFlags.Public|BindingFlags.Static)){priority=priority};}
  internal void Install(Harmony h){
   h.Patch(inClient,prefix:H("Hears"));h.Patch(inServer,prefix:H("Hears"));h.Patch(asks,prefix:H("Knocks"));h.Patch(toAll,prefix:H("Tells"));
   foreach(string p in new[]{"SimulationPaused","SelectedSimulationSpeed"})h.Patch(typeof(SimulationManager).GetProperty(p).GetSetMethod(),prefix:H("Clock"));
   h.Patch(typeof(SimulationManager).GetProperty("ForcedSimulationPaused").GetSetMethod(),prefix:H("Forced"));
   h.Patch(typeof(ToolController).GetProperty("CurrentTool").GetSetMethod(),prefix:H("Tool"));
   foreach(MethodInfo m in Builders(this))h.Patch(m,prefix:H(m.ReturnType==typeof(void)||m.ReturnType==typeof(bool)?"Build":"Builds"));
   foreach(MethodInfo m in Empties(this))h.Patch(m,prefix:H("Empties_"));foreach(MethodInfo m in Grows(this))h.Patch(m,prefix:H("Grow"));}
  // What a player changes the city with, apart from the tools (none of it is ever called by the city itself).
  static readonly object[] builders={typeof(EconomyManager),"SetBudget SetTaxRate TakeNewLoan PayLoanNow",typeof(DistrictManager),"SetCityPolicy UnsetCityPolicy SetDistrictPolicy UnsetDistrictPolicy SetParkPolicy UnsetParkPolicy",typeof(RoadBaseAI),"ClickNodeButton",typeof(NetAdjust),"ApplyModification",typeof(TransportLine),"ReplaceVehicles",typeof(PlayerBuildingAI),"SetProductionRate",typeof(ShelterAI),"SetProductionRate",typeof(PrivateBuildingAI),"SetHistorical",typeof(WarehouseAI),"SetTransferReason",typeof(TollBoothAI),"SetTollPrice",typeof(GameAreaManager),"UnlockArea"};
  static readonly object[] empties={typeof(CemeteryAI),"SetEmptying",typeof(LandfillSiteAI),"SetEmptying",typeof(ShelterAI),"SetEmptying",typeof(SnowDumpAI),"SetEmptying",typeof(WarehouseAI),"SetEmptying SetFilling"};
  // ... and what the city does by itself: on a guest's computer it leaves that to the host's, and gets it from there.
  static readonly object[] grows={typeof(BuildingManager),"CreateBuilding ReleaseBuilding UpgradeBuilding",typeof(PrivateBuildingAI),"StartUpgrading"};
  static List<MethodInfo> Of(object[] what,MpLink l){List<MethodInfo> r=new List<MethodInfo>();for(int i=0;i<what.Length;i+=2)foreach(string n in ((string)what[i+1]).Split(' ')){bool any=false;foreach(MethodInfo m in ((Type)what[i]).GetMethods(All))if(m.Name==n&&!m.IsAbstract&&!m.IsGenericMethodDefinition){r.Add(m);any=true;}if(!any)l.Lost+=" "+((Type)what[i]).Name+"."+n;}return r;}
  public static List<MethodInfo> Builders(MpLink l){return Of(builders,l);}public static List<MethodInfo> Empties(MpLink l){return Of(empties,l);}public static List<MethodInfo> Grows(MpLink l){return Of(grows,l);}

  // A packet has come (the simulation's thread). Ours: CSM never sees it.
  public static bool Hears(object __0,object __1){MpLink l=Now;if(l==null||__1==null)return true;try{byte[] d=(byte[])l.raw.Invoke(__1,null);int at=(int)l.rawAt.Invoke(__1,null),n=(int)l.rawSize.Invoke(__1,null);if(!MpIn.Ours(d,at,n))return true;if(!MpIn.Known(d,at))return false;
     MpKind k=(MpKind)d[at+4];if(k==MpKind.Town||k==MpKind.Roads){if(Mp.Guest)MpTown.Compare(new MpIn(d,at,n));return false;} /* (at once: between two things CSM does here, as it was sent between them there) */
     byte[] c=new byte[n];Buffer.BlockCopy(d,at,c,0,n);lock(post){if(post.Count>3000)post.Dequeue();post.Enqueue(new Post{From=__0,D=c});}return false;}catch(Exception ex){Bad("receiving",ex);return true;}}
  // Somebody wants to come in.
  public static bool Knocks(object __0,object __1){MpLink l=Now;if(l==null||__0==null)return true;try{PropertyInfo c=__0.GetType().GetProperty("ModCount");if(c==null)return true;string no=MpDoor.Refuse((int)c.GetValue(__0,null),CrashRecorder.Release);if(no==null)return true;
     object r=Activator.CreateInstance(l.result);l.result.GetProperty("Success").SetValue(r,false,null);l.result.GetProperty("Reason").SetValue(r,no,null);l.toClient.Invoke(Sender(l.toClient),new[]{__1,r});Debug.Log("[RaceLab] Multiplayer: somebody was not let in. They were told: "+no);return false;}catch(Exception ex){Bad("the door",ex);return true;}}
  static object Sender(MethodInfo m){if(m.IsStatic)return null;PropertyInfo p=P(m.DeclaringType,"Instance");if(p!=null)return p.GetValue(null,null);FieldInfo f=m.DeclaringType.GetField("Instance",All);return f==null?null:f.GetValue(null);}
  // A guest's computer tells nobody that the city has changed: on a racing server only the host's does.
  public static bool Tells(object __0){return !(Mp.Racing&&!Mp.Host&&__0!=null&&World(__0.GetType()));}
  public static bool World(Type t){return (t.Namespace??"").StartsWith("CSM.BaseGame.",StringComparison.Ordinal);}
  public static bool Clock(){return !Mp.Racing;}
  public static bool Forced(bool __0){return !(Mp.Racing&&__0);} // (the pause menu and the game's windows)
  public static void Tool(ref ToolBase value){if(!Mp.Racing||value==null||value.GetType()==typeof(DefaultTool))return;Mp.Tried++;value=ToolsModifierControl.GetTool<DefaultTool>();}
  static bool Free_{get{return !Mp.Racing||Told;}}
  public static bool Build(){if(Free_)return true;Mp.Tried++;return false;}
  public static bool Builds(ref IEnumerator<bool> __result){if(Free_)return true;Mp.Tried++;__result=new List<bool>().GetEnumerator();return false;}
  public static bool Empties_(bool __2){if(!__2||Free_)return true;Mp.Tried++;return false;} // (the city itself only ever ends it)
  public static bool Grow(){return !Mp.Racing||Mp.Host||Told;}
 }

 // Whether a guest's city is still the host's (MpCheck): buildings are put right, streets are only counted - nobody builds any.
 static class MpTown {
  static int at,road;static int[] wrong=new int[0],wrongRoads=new int[0];static volatile int bad,badRoads,mended;static volatile bool round;
  internal static int Bad{get{return round?bad+badRoads:0;}}internal static int Mended{get{return mended;}}
  internal static void Clear(){at=road=0;wrong=new int[0];wrongRoads=new int[0];bad=badRoads=mended=0;round=false;}
  static int Building_(int i){Building[] b=BuildingManager.instance.m_buildings.m_buffer;return (b[i].m_flags&Building.Flags.Created)==0?MpCheck.Nothing:b[i].m_infoIndex;}
  static int Road_(int i){NetSegment[] b=NetManager.instance.m_segments.m_buffer;return (b[i].m_flags&NetSegment.Flags.Created)==0?MpCheck.Nothing:MpCheck.Road(b[i].m_infoIndex,b[i].m_startNode,b[i].m_endNode);}
  // The host's next few (the simulation's thread).
  internal static byte[] Say(bool roads){int all=roads?NetManager.instance.m_segments.m_buffer.Length:BuildingManager.instance.m_buildings.m_buffer.Length,from=roads?road:at,n=Math.Min(MpCheck.Part,all-from);int[] w=new int[n];for(int i=0;i<n;i++)w[i]=roads?Road_(from+i):Building_(from+i);int next=from+n>=all?0:from+n;if(roads)road=next;else at=next;return MpCheck.Write(roads?MpKind.Roads:MpKind.Town,from,w);}
  internal static void Compare(MpIn i){int first;int[] w=MpCheck.Read(i,out first);MpLink l=MpLink.Now;if(w==null||l==null||!Mp.Racing)return;bool roads=i.Kind==MpKind.Roads;int all=roads?NetManager.instance.m_segments.m_buffer.Length:BuildingManager.instance.m_buildings.m_buffer.Length;if(first+w.Length>all||first%MpCheck.Part!=0)return;
   int not=0,off=0;for(int k=0;k<w.Length;k++)if(first+k>0&&(roads?Road_(first+k):Building_(first+k))!=w[k])off++;bool whole=!roads&&off<=MpCheck.Few; /* (a street or two that went its own way is put right; when nothing fits, the two lists aren't the same list, and touching it would only do harm) */
   for(int k=0;k<w.Length&&off>0;k++){int id=first+k;if(id==0)continue;int mine=roads?Road_(id):Building_(id);if(mine==w[k])continue;if(!whole||!Mend((ushort)id,mine,w[k],l))not++;}
   int part=first/MpCheck.Part,parts=(all+MpCheck.Part-1)/MpCheck.Part;if(roads){if(wrongRoads.Length!=parts)wrongRoads=new int[parts];badRoads+=not-wrongRoads[part];wrongRoads[part]=not;}else{if(wrong.Length!=parts)wrong=new int[parts];bad+=not-wrong[part];wrong[part]=not;if(part==parts-1)round=true;}}
  static bool Mend(ushort id,int mine,int theirs,MpLink l){try{BuildingManager bm=BuildingManager.instance;if(theirs==MpCheck.Nothing){l.Quietly(()=>bm.ReleaseBuilding(id));mended++;return Building_(id)==MpCheck.Nothing;}
    if(mine==MpCheck.Nothing||theirs>=PrefabCollection<BuildingInfo>.PrefabCount())return false;BuildingInfo to=PrefabCollection<BuildingInfo>.GetPrefab((uint)theirs),was=bm.m_buildings.m_buffer[id].Info;if(to==null||was==null||to.m_cellWidth!=was.m_cellWidth||to.m_buildingAI==null||to.m_buildingAI.GetType()!=was.m_buildingAI.GetType())return false;
    l.Quietly(()=>{bm.m_buildings.m_buffer[id].m_level=(byte)to.m_class.m_level;bm.UpdateBuildingInfo(id,to);});mended++;return true;}catch(Exception ex){MpLink.Bad("putting a building right",ex);return false;}}
 }
}
