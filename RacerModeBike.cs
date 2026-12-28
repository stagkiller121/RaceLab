using System;
using System.Collections.Generic;
using System.Reflection;
using ColossalFramework.Math;
using HarmonyLib;
using UnityEngine;
namespace CitiesStreetRacing {
 // v21: motorcycles: the rider, the fall, getting up again.
 //  - Most motorcycles from the workshop have their rider in the model; that one stays while they ride. One without gets
 //    somebody from the city on the seat (FolkBody.Sit); on the player's that is their own citizen (the note "cim.look").
 //  - A hard knock throws the rider. How hard is RmCar's to say, for everybody (RmCar.Fell: Tip); here is what comes of it: the model is drawn without its figure from
 //    then on, a person of the city flies in their place (RmDoll), the bike slides on its side and is bent. Three seconds
 //    later both are back on the road, rolling, and can't fall for two seconds. Rivals and police the same; the race goes on.
 //  - The city's own motorcycles that are knocked over (RmCity.Throw) lose their rider too, and ride on after as long.
 // Unity's thread only. Nothing of it reaches the city: riders are figures of ours, under an object of their own.
 public sealed partial class RacerMode {
  sealed partial class Ride {internal Biker Bk;internal float AccN;} // (what makes it a motorcycle with somebody on it; coloured fire still owed)
  // Where a model has its rider: in the mesh (and can be taken out), as a part of its own, in the mesh for good, nowhere.
  enum RiderIs {Baked,Part,Fixed,None}
  sealed class BikeShape {internal VehicleInfo Info;internal RiderIs Is;internal VehicleInfoBase Of;internal Mesh Bare,Was;internal Vector3 Seat=new Vector3(0f,.85f,-.28f);internal float Far;internal bool Off,Wait;} // Of: whose mesh is swapped for Bare; Wait: not looked at yet (Fixed till then: BikeModels)
  // A model being taken apart: read here, looked through on another thread, made into a mesh here again.
  sealed class BikeWork {internal BikeShape S;internal Vector3[] V,N;internal Vector4[] T;internal Vector2[] UV;internal Color32[] C;internal int[][] Tri;internal Vector3 Seat;internal volatile bool Done;}
  sealed class Biker {internal Ride R;internal BikeShape Shape;internal CrumpleBody Bent,From; /* the dents of the bike without its figure; whose they were */internal FolkBody Rider; /* somebody on the seat (None) */internal CitizenInfo Who;internal BikeToss Off;
   internal bool Down;internal float T,Yaw,Spin,Way,Side=1f,Owed,Tank;internal Vector3 Before,Slide,At;} // Way: the heading it had before the fall; Side: +1 it lies on its right
  // Somebody in the air or on the road.
  sealed class BikeToss {internal CitizenInfo Who;internal FolkBody Body;internal RmDoll Doll;internal readonly RmNear Near=new RmNear();internal RmBody.Floor Floor;internal float T;internal bool Dust,Over;internal Vector3 P,V,Seat,Mid;internal Quaternion Q;internal int Seed;}
  // One of the city's motorcycles, knocked over.
  sealed class BikeSpill {internal RmThrown W;internal BikeToss Off;internal float T,Look;internal Vector3 Way;}
  struct BikeLean {internal ushort Id;internal float Yaw,A;}
  sealed class BikeSitter {internal ushort Id;internal BikeShape Shape;internal FolkBody Body;}
  readonly Dictionary<VehicleInfo,BikeShape> bikeShapes=new Dictionary<VehicleInfo,BikeShape>();readonly List<BikeShape> bare=new List<BikeShape>();readonly List<Biker> bikers=new List<Biker>();readonly List<BikeToss> tosses=new List<BikeToss>();readonly List<BikeSpill> spills=new List<BikeSpill>();readonly List<BikeLean> leaners=new List<BikeLean>();readonly List<BikeSitter> sitters=new List<BikeSitter>();
  readonly List<FolkBody> riderPool=new List<FolkBody>();readonly List<CitizenInfo> riderWho=new List<CitizenInfo>();readonly HashSet<CitizenInfo> riderBad=new HashSet<CitizenInfo>();CitizenInfo riderCop,riderMe;GameObject riderRoot;Mesh nobody;string riderLook;int riderMade,bikeErrors;float riderWarm,sitAt;bool bikeOff;
  const int TossMost=5,SitMost=3;
  // (Fell: whoever puts it back on the road, RmCar.Put, ends the fall with it)
  bool BikeFallen{get{return me!=null&&me.Bk!=null&&me.Bk.Down&&me.C.Fell;}}
  void BikeOops(string what,Exception ex){if(bikeErrors++<5)Debug.LogWarning("[RaceLab] Racer mode, motorcycles, "+what+": "+ex);if(bikeErrors>=8&&!bikeOff){bikeOff=true;Try(BikeClear);}}

  // ---- the models ----
  // Null: not a motorcycle.
  BikeShape BikeShapeOf(VehicleInfo info){BikeShape s;if(ReferenceEquals(info,null))return null;if(bikeShapes.TryGetValue(info,out s))return s;s=null;try{if(CarBook.LooksBike(info))s=BikeLook(info);}catch(Exception ex){Debug.LogWarning("[RaceLab] Racer mode, the rider of "+info.name+": "+ex.Message);}bikeShapes[info]=s;return s;}
  BikeShape BikeLook(VehicleInfo info){BikeShape s=new BikeShape{Info=info,Is=RiderIs.None};Mesh m=info.m_mesh;float top=m!=null?m.bounds.max.y:0f;
   if(top>RmBikes.Tall){s.Is=RiderIs.Fixed;if(m.isReadable&&m.vertexCount<=40000){s.Wait=true;bikeTodo.Add(s);}return s;}
   // a figure that is a part of its own, there only while it rides
   if(info.m_subMeshes!=null)foreach(VehicleInfo.MeshInfo part in info.m_subMeshes){if(part==null||part.m_subInfo==null||part.m_subInfo.m_mesh==null||part.m_parkedFlagsRequired!=VehicleParked.Flags.None||(part.m_vehicleFlagsRequired&~(Vehicle.Flags.Created|Vehicle.Flags.Spawned))!=(Vehicle.Flags)0)continue;
     float t=part.m_subInfo.m_mesh.bounds.max.y;if(t>1.5f&&t>top+.08f){if(nobody==null)nobody=new Mesh{name="RaceLab nobody",vertices=new Vector3[3],triangles=new[]{0,1,2}}; /* (three corners in one place: nothing to see) */s.Is=RiderIs.Part;s.Of=part.m_subInfo;s.Bare=nobody;return s;}}
   return s;}
  // Taking the rider out of a mesh takes up to a tenth of a second: never while somebody drives. The city's motorcycles are gone
  // through one after another once the mode is on (the player's own at once, a race's own first), the long part on another
  // thread; until its turn a model keeps its rider, also in a fall. They are kept for the next time the mode is switched on
  // and go with the city (RmBikeModels).
  readonly List<BikeShape> bikeTodo=new List<BikeShape>();BikeWork bikeWork;float bikeNext;RmBikeModels bikeKeep;int bikeKinds;
  const int CutAhead=24;
  void BikeScan(){if(bikeKeep==null){bikeKeep=gameObject.AddComponent<RmBikeModels>();bikeKeep.Gone=BikeForget;}bikeKinds=0;int n=PrefabCollection<VehicleInfo>.LoadedCount();for(uint i=0;i<n;i++){VehicleInfo v=PrefabCollection<VehicleInfo>.GetLoaded(i);if(v!=null&&bikeTodo.Count<CutAhead&&BikeShapeOf(v)!=null)bikeKinds++;} /* (more kinds than that are looked at as they turn up) */
   BikeShape own=me==null?null:BikeShapeOf(me.Info);if(own!=null&&own.Wait){bikeTodo.Remove(own);BikeWork w=BikeRead(own);if(w!=null){BikeSplit(w);BikeFit(w);}}}
  void BikeFirst(BikeShape s){if(s==null||!s.Wait)return;int k=bikeTodo.IndexOf(s);if(k>0){bikeTodo.RemoveAt(k);bikeTodo.Insert(0,s);}}
  // One small step of it a frame, with a rest in between.
  void BikeModels(float dt){if(bikeWork!=null){if(!bikeWork.Done||BikeBusy(bikeWork.S))return;BikeWork w=bikeWork;bikeWork=null;bikeNext=phase==Phase.Count||me.C.Speed<12f?.15f:1f;BikeFit(w);return;}
   if(bikeTodo.Count==0||(bikeNext-=dt)>0f)return;BikeShape s=bikeTodo[0];bikeTodo.RemoveAt(0);BikeWork r=BikeRead(s);if(r!=null&&System.Threading.ThreadPool.QueueUserWorkItem(BikeSplit,r))bikeWork=r;}
  // (one that lies there now stays as it is until it is up again)
  bool BikeBusy(BikeShape s){for(int k=0;k<bikers.Count;k++)if(bikers[k].Down&&bikers[k].Shape==s)return true;for(int k=0;k<city.Thrown.Count;k++)if(ReferenceEquals(city.Thrown[k].Info,s.Info))return true;return false;}
  static BikeWork BikeRead(BikeShape s){s.Wait=false;Mesh m=s.Info.m_mesh;if(m==null)return null;BikeWork w=new BikeWork{S=s,V=m.vertices,N=m.normals,T=m.tangents,UV=m.uv,C=m.colors32,Tri=new int[m.subMeshCount][]};for(int i=0;i<w.Tri.Length;i++)w.Tri[i]=m.GetTriangles(i);return w;}
  static void BikeSplit(object o){BikeWork w=(BikeWork)o;try{w.Tri=RmBikes.Bare(w.V,w.Tri,out w.Seat);}catch(Exception){w.Tri=null;}finally{w.Done=true;}} // (another thread: arrays only)
  static void BikeFit(BikeWork w){if(w==null||w.Tri==null)return;int n=w.V.Length;Mesh b=new Mesh{name="RaceLab bike"};b.vertices=w.V;if(w.N.Length==n)b.normals=w.N;if(w.T.Length==n)b.tangents=w.T;if(w.UV.Length==n)b.uv=w.UV;if(w.C.Length==n)b.colors32=w.C;b.subMeshCount=w.Tri.Length;for(int i=0;i<w.Tri.Length;i++)b.SetTriangles(w.Tri[i],i);b.RecalculateBounds();
   w.S.Seat=w.Seat;w.S.Of=w.S.Info;w.S.Bare=b;w.S.Is=RiderIs.Baked;}
  void BikeForget(){foreach(BikeShape s in bikeShapes.Values)if(s!=null){BikeDress(s);if(s.Bare!=null&&s.Bare!=nobody)Destroy(s.Bare);}bikeShapes.Clear();bikeTodo.Clear();bikeWork=null;if(nobody!=null)Destroy(nobody);nobody=null;}
  // From here to Dress the model is drawn without its rider - always in a try and finally, the city's own bikes of that kind have the same model.
  static bool BikeStrip(BikeShape s){if(s==null||s.Off||s.Bare==null||s.Of==null)return false;s.Was=s.Of.m_mesh;s.Of.m_mesh=s.Bare;s.Far=s.Info.m_lodRenderDistance;if(s.Far<150f)s.Info.m_lodRenderDistance=150f; /* (the model for far away has them in it too) */s.Off=true;return true;}
  static void BikeDress(BikeShape s){if(!s.Off)return;s.Of.m_mesh=s.Was;s.Was=null;s.Info.m_lodRenderDistance=s.Far;s.Off=false;}
  void BikesBare(){bare.Clear();if(bikeOff)return;for(int i=0;i<city.Thrown.Count;i++){RmThrown w=city.Thrown[i];if(w.Info==null)continue;BikeShape s=BikeShapeOf(w.Info);if(BikeStrip(s))bare.Add(s);}}
  void BikesDressed(){for(int i=0;i<bare.Count;i++)BikeDress(bare[i]);bare.Clear();}

  // ---- who rides ---- (a handful of the city's own models, an officer for the police; the player as the citizen they are, when the career knows how that one looks)
  void BikeRiders(){riderWho.Clear();riderCop=riderMe=null;riderLook=null;List<CitizenInfo> all=new List<CitizenInfo>();for(uint i=0;i<PrefabCollection<CitizenInfo>.LoadedCount();i++){CitizenInfo c=PrefabCollection<CitizenInfo>.GetLoaded(i);if(c==null||c.m_skinRenderer==null||c.m_citizenAI==null)continue;if(riderCop==null&&c.m_citizenAI is PoliceOfficerAI)riderCop=c;else if(c.m_citizenAI is ResidentAI&&c.m_agePhase>=Citizen.AgePhase.Young0&&c.m_agePhase<=Citizen.AgePhase.Adult3)all.Add(c);}
   while(all.Count>0&&riderWho.Count<6){int k=rnd.Next(all.Count);riderWho.Add(all[k]);all.RemoveAt(k);}BikeMe();}
  // The player's own citizen. Looked at now and then: they may move in, or get another look, while the mode is on.
  void BikeMe(){string look=Career.Get("cim.look");if(look==riderLook)return;riderLook=look;CitizenInfo c=look.Length>0?PrefabCollection<CitizenInfo>.FindLoaded(look):null;riderMe=c!=null&&c.m_skinRenderer!=null&&c.m_citizenAI!=null?c:null;Biker b=me==null?null:me.Bk;if(b==null)return;b.Who=BikeWho(me);if(b.Rider!=null&&b.Rider.Info!=b.Who){RiderBack(b.Rider);b.Rider=null;}}
  CitizenInfo BikeSomebody(int seed){for(int k=0;k<riderWho.Count;k++){CitizenInfo c=riderWho[(seed%riderWho.Count+k)%riderWho.Count];if(!riderBad.Contains(c))return c;}return null;}
  CitizenInfo BikeWho(Ride r){CitizenInfo c=r.Cop||r.Duty?riderCop:r==me?riderMe:null;return c!=null&&!riderBad.Contains(c)?c:BikeSomebody(r.Slot);}
  int BikeSeed(Ride r){return r==me?0:r.Slot;} // (the colours of their clothes: the player's always the same)
  // In a race anybody of the city who is made already does as well as this one: making somebody takes a moment.
  CitizenInfo BikeHandy(CitizenInfo who){if(phase!=Phase.Race||who==null||who==riderMe||who==riderCop)return who;CitizenInfo any=who;for(int k=0;k<riderPool.Count;k++){CitizenInfo c=riderPool[k].Info;if(c==who)return who;if(riderWho.Contains(c))any=c;}return any;}
  FolkBody RiderTake(CitizenInfo who,int seed,out bool wait){wait=false;if(who==null)return null;FolkBody b=null;for(int k=riderPool.Count-1;k>=0&&b==null;k--)if(riderPool[k].Info==who){b=riderPool[k];riderPool.RemoveAt(k);if(b.Go==null){b.Free();b=null;}}
   if(b==null){if(riderBad.Contains(who))return null;if(riderMade<=0){wait=true;return null;}riderMade--;if(riderRoot==null)riderRoot=new GameObject("RaceLab racer mode riders");b=FolkMake(who,riderRoot);if(b==null){riderBad.Add(who);return null;}}
   if(b.Paint!=null){Randomizer z=new Randomizer(seed+17);b.Paint.color=who.GetColor(ref z);if(who.m_hasFourColorChannels){CitizenManager cm=CitizenManager.instance;b.Paint.SetColor(cm.ID_ColorV1,who.m_color1);b.Paint.SetColor(cm.ID_ColorV2,who.m_color2);b.Paint.SetColor(cm.ID_ColorV3,who.m_color3);}}
   return b;}
  void RiderBack(FolkBody b){if(b==null)return;if(b.Go==null){b.Free();return;}b.Go.SetActive(false);riderPool.Add(b);while(riderPool.Count>6){riderPool[0].Free();riderPool.RemoveAt(0);}}

  // ---- in the air ----
  // body: whoever sat there, if it was one of ours (null: one is found, in the next picture if need be).
  BikeToss BikeThrow(CitizenInfo who,int seed,FolkBody body,Vector3 p,Quaternion q,Vector3 seat,Vector3 v){if(tosses.Count>=TossMost||who==null&&body==null||!RmMath.Ok(p)||!RmMath.Ok(v)||(p-me.C.P).sqrMagnitude>170f*170f){RiderBack(body);return null;}if(body==null)who=BikeHandy(who);BikeToss t=new BikeToss{Who=who,Seed=seed,Body=body,P=p,Q=q,Seat=seat,V=v,Mid=p+q*seat};tosses.Add(t);return t;}
  void BikeFly(BikeToss t,float dt,Ride not){t.T+=dt;if(t.Over)return;
   if(t.Doll==null){if(t.Body==null){bool wait;t.Body=RiderTake(t.Who,t.Seed,out wait);if(t.Body==null){t.P+=t.V*dt;t.Mid+=t.V*dt;t.Over=!wait||t.T>.5f;return;}}
    t.Body.Go.SetActive(true);t.Body.Sit(t.P,t.Q,t.Seat,false);Vector3 f=t.Q*Vector3.forward,v,spin;t.Body.Read(folkP,t.P,f.x*f.x+f.z*f.z>.01f?Mathf.Atan2(f.x,f.z):0f);t.Doll=new RmDoll(folkP);t.Body.Bind(t.Doll);RmBikes.Launch(t.V,out v,out spin);t.Doll.Knock(v,spin,rnd);t.Floor=city.FolkFloor(t.Near);}
   Vector3 mid=t.Doll.Mid;if(!RmMath.Ok(mid)||!t.Doll.Sane||mid.y<t.P.y-120f){t.Over=true;t.Body.Go.SetActive(false);return;}
   if(!t.Doll.Rest){float a=DollStep(t.Doll,t.Near,t.Floor,dt,not);t.Body.Pose(t.Doll,a);Vector3 now=t.Doll.Mid;Vector3 was=(t.Doll.Was[RmDoll.ShL]+t.Doll.Was[RmDoll.ShR]+t.Doll.Was[RmDoll.HiL]+t.Doll.Was[RmDoll.HiR])*.25f;mid=was+(now-was)*a;if(RmMath.Ok(mid))t.Mid=mid;
    if(!t.Dust&&t.Doll.Landed){t.Dust=true;Vector3 g=t.Doll.Hips;FolkDust(g,t.Doll.Drift*.15f,3);FolkThud(g,4f);}}}
  void BikeLand(BikeToss t){if(t==null)return;tosses.Remove(t);RiderBack(t.Body);t.Body=null;}

  // ---- the fall ----
  // (from After, for every knock of a motorcycle)
  void BikeHit(Ride r,RmHit h){Biker b=r.Bk;if(b!=null&&b.Down&&b.Bent!=null&&h.Kind<2){Vector3 d=h.At-r.C.P,x=r.C.Right,z=r.C.Forward;Crumple.OwnHit(b.Bent,new Vector3(Vector3.Dot(d,x),.55f,Vector3.Dot(d,z)),new Vector3(Vector3.Dot(h.N,x),0f,Vector3.Dot(h.N,z)),h.Speed*.6f);}
   if(b!=null&&!b.Down&&r.C.Fell&&h.Kind<2){Vector3 t=r.C.Right; /* (which side it comes to lie on) */float s=Vector3.Dot(h.N,t);if(Math.Abs(s)>.3f)b.Side=-Mathf.Sign(s);}}
  // (from After, once the knocks are looked through) True: it lies there, no smoke, skid marks or fire from it.
  bool BikeAfter(Ride r,float dt){Biker b=r.Bk;if(b==null)return false;try{RmCar c=r.C;if(b.Bent!=null&&!ReferenceEquals(b.From,r.Body)){Crumple.OwnEnd(b.Bent);b.Bent=null;} /* (repaired) */
     if(!b.Down){if(!c.Fell)return false;if(bikeOff||phase==Phase.Count){c.Fell=false;return false;}BikeFall(b);}
     if(b.Bent!=null&&(b.Bent.Job!=null||b.Bent.Redo||b.Bent.Pressed<b.Bent.Dents.Count)){bool off=BikeStrip(b.Shape);try{Crumple.OwnTick(b.Bent,r.Info);}finally{if(off)BikeDress(b.Shape);}} /* (its dents are pressed into the model without the rider) */
     return b.Down;}catch(Exception ex){BikeOops("a fall",ex);return false;}}
  void BikeFall(Biker b){Ride r=b.R;RmCar c=r.C;bool mine=r==me;Vector3 p,v=new Vector3(c.V.x,0f,c.V.z),was=new Vector3(b.Before.x,0f,b.Before.z);Quaternion q;p=Pose(r,out q);if(!RmMath.Ok(was)||was.sqrMagnitude<v.sqrMagnitude)was=v;Vector3 f=new Vector3(c.FellV.x,0f,c.FellV.z);if(RmMath.Ok(f)&&f.sqrMagnitude>was.sqrMagnitude)was=f;float speed=was.magnitude;
   b.Way=speed>2f?Mathf.Atan2(was.x,was.z):c.Yaw;if(Math.Abs(c.Bank)>.12f)b.Side=Mathf.Sign(c.Bank);b.Slide=Vector3.ClampMagnitude(v,30f);c.V.x=b.Slide.x;c.V.z=b.Slide.z;b.Yaw=c.Yaw;b.Spin=(rnd.Next(2)==0?-1f:1f)*Mathf.Min(4.5f,.8f+speed*.11f)*(.6f+.4f*(float)rnd.NextDouble());b.At=c.P;b.Tank=c.Tank;b.T=0f;b.Down=true; /* (what it does to the bike is counted already: RmCar.Tip) */
   if(r.Body!=null){Crumple.OwnHit(r.Body,new Vector3(b.Side*c.S.Size.x*.5f,.6f,.1f),new Vector3(-b.Side,0f,0f),8f+speed*.25f);
    if(b.Shape!=null&&b.Shape.Is==RiderIs.Baked){if(b.Bent!=null)Crumple.OwnEnd(b.Bent);b.Bent=Crumple.OwnNew(r.Info);b.From=r.Body;b.Bent.Dents.AddRange(r.Body.Dents);Array.Copy(r.Body.Zone,b.Bent.Zone,b.Bent.Zone.Length);}}
   BikeShape s=b.Shape;if(s!=null&&s.Is!=RiderIs.Fixed){FolkBody on=b.Rider;b.Rider=null;b.Off=BikeThrow(b.Who,BikeSeed(r),on,p,q,s.Seat,was);}
   if(mine){shake=1f;sound.Hit(18f,0);combo=0f;Popup("DOWN!",1.1f,new Color(1f,.62f,.35f));Did(RmDeed.KnockedDown,speed,Time.time-ramByAt<RmRams.Since?ramBy:"");}
   RaceFx fx=RaceFx.Me;if(fx!=null&&(c.P-me.C.P).sqrMagnitude<150f*150f){fx.RmSparks(c.P+Vector3.up*.3f,Vector3.up,10f,v*.4f,mine);fx.RmBits(c.P+Vector3.up*.5f,Vector3.up,6f,new Color(.2f,.2f,.22f,1f));}}
  // (before the cars move) It is moved by RmCar's own steps, so walls and cars stop it: as a car rolling the way it slides.
  void BikeRules(){for(int k=0;k<bikers.Count;k++){Biker b=bikers[k];RmCar c=b.R.C;if(b.Down&&(!c.Fell||(c.P-b.At).sqrMagnitude>.04f))BikeUp(b); /* (somebody has put it somewhere else since: the R key, a race that begins) */if(!b.Down){b.Before=c.V;continue;}c.V.x=b.Slide.x;c.V.z=b.Slide.z;c.YawRate=0f;c.Reverse=c.Drifting=false;c.Pitch=c.Roll=c.AirPitch=c.AirRoll=0f;c.Yaw=b.Slide.sqrMagnitude>.2f?Mathf.Atan2(b.Slide.x,b.Slide.z):b.Yaw;}}
  // (from After, before it is looked at) Its steps took it along the way it slides: turned as it lies again. Put back on its line meanwhile (Mind), it rides.
  void BikeLies(Biker b,float dt){RmCar c=b.R.C;Vector3 d=c.P-b.At;float ok=4f+b.Slide.magnitude*dt*2f;if(!c.Fell||d.x*d.x+d.z*d.z>ok*ok||phase==Phase.Count||!c.Sane)BikeUp(b);else c.Yaw=b.Yaw;}
  // Does it drive along a line of its own now? (In a game of tag only who has the flag does: the others hunt, and what line they may have is an old one.)
  bool BikeLined(Ride r){return !r.Cop&&r.Pilot!=null&&r.Pilot.L!=null&&(race==null||!race.Free||race.Tag!=null&&race.Tag.It==r.Runner);}
  void BikeDown(Biker b,float dt){Ride r=b.R;RmCar c=r.C;b.T+=dt;
   if(RmBikes.Met(b.Slide,c.V,dt)){b.Slide=new Vector3(c.V.x,0f,c.V.z)*.85f;b.Spin=Mathf.Clamp(-b.Spin*.7f+c.YawRate*.5f,-5f,5f);}
   if(c.Grounded)b.Slide=RmBikes.Slide(b.Slide,c.Surface,dt);float go=b.Slide.magnitude;b.Yaw=RmMath.Wrap(b.Yaw+b.Spin*dt);b.Spin*=Mathf.Exp(-(go>1f?1f:7f)*dt);c.Yaw=b.Yaw;c.V.x=b.Slide.x;c.V.z=b.Slide.z;c.Boost=c.Slip=0f;c.Tank=b.Tank;c.Fell=true;b.At=c.P;
   RaceFx fx=RaceFx.Me;if(fx!=null&&go>2.5f&&c.Grounded&&(c.P-me.C.P).sqrMagnitude<130f*130f){bool hard=c.Surface>=.95f;int n=FxQ.Due(ref b.Owed,hard?75f*Mathf.Clamp01(go/14f):24f,dt);Vector3 side=c.Right*(b.Side*.3f);for(int k=0;k<n;k++){Vector3 at=c.P+side+c.Forward*((UnityEngine.Random.value-.5f)*c.S.Size.z*.7f)+Vector3.up*.08f;if(hard)fx.RmSpark(at,b.Slide*.55f+(Vector3.up*.9f+UnityEngine.Random.insideUnitSphere)*1.8f,r==me);else fx.RmDust(at,b.Slide*.2f+Vector3.up,1.4f,.9f,new Color(.56f,.48f,.37f,.4f),1f,r==me);}}
   if(b.T<RmBikes.Down)return;
   // both back on the road, rolling
   BikeUp(b);if(r!=me&&r.Law.Caught){c.Stop();b.Before=Vector3.zero;return;} /* (the police have this one: it stands there until it is towed) */Vector3 way=new Vector3(Mathf.Sin(b.Way),0f,Mathf.Cos(b.Way)),q;float y;
   if(r!=me&&BikeLined(r))BackOn(r);
   else{bool found;if(r==me&&tunnel){q=c.P;y=b.Way;found=true;} /* (Snap knows no tunnels: it would come out on a street above) */else found=city.Snap(c.P,60f,way,out q,out y);if(!found&&r==me){q=safe;y=safeYaw;found=true;}if(found){if(r==me)ClearSpot(q,4f);c.Put(q+Vector3.up*.2f,y);}if(r==me){haveCam=false;shake=0f;}}
   c.V=c.Forward*8f;b.Before=c.V;}
  // On its wheels, somebody on it, safe for a moment.
  void BikeUp(Biker b){b.Down=false;b.R.C.Fell=false;b.R.C.Safe=Math.Max(b.R.C.Safe,RmBikes.Safe);BikeLand(b.Off);b.Off=null;}

  // ---- every frame ----
  void BikeMount(Ride r){Biker b=new Biker{R=r,Shape=BikeShapeOf(r.Info),Who=BikeWho(r),Before=r.C.V};r.Bk=b;bikers.Add(b);BikeFirst(b.Shape);}
  void BikeDismount(Biker b){BikeLand(b.Off);b.Off=null;RiderBack(b.Rider);b.Rider=null;if(b.Bent!=null)Crumple.OwnEnd(b.Bent);b.Bent=null;if(b.Down)b.R.C.Fell=false;b.Down=false;if(b.R.Bk==b)b.R.Bk=null;bikers.Remove(b);}
  void BikeFrame(float dt){riderMade=1;
   for(int k=bikers.Count-1;k>=0;k--)if(!rides.Contains(bikers[k].R))BikeDismount(bikers[k]);
   for(int k=0;k<rides.Count;k++){Ride r=rides[k];if(r.C.S.Bike){if(r.Bk==null)BikeMount(r);}else if(r.Bk!=null)BikeDismount(r.Bk);}
   for(int k=0;k<bikers.Count;k++){Biker b=bikers[k];if(!b.Down)continue;if(!b.R.C.Fell){BikeUp(b);continue;} /* (put back on the road since: out of the water) */if(b.Off!=null)BikeFly(b.Off,dt,b.R);BikeDown(b,dt);}
   BikeSpills(dt);BikeLeaners(dt);BikeModels(dt);
   if((riderWarm-=dt)<=0f){riderWarm=1.1f;BikeMe();if(phase!=Phase.Race)BikeWarm();}}
  // Somebody to throw is made ahead of time, one now and then, never while racing if it can be helped: it takes a moment.
  void BikeWarm(){bool full=riderPool.Count+tosses.Count>=3;for(int k=0;k<bikers.Count;k++){Biker b=bikers[k];if(full&&b.R!=me||b.Shape==null||b.Shape.Is==RiderIs.Fixed||b.Rider!=null||b.Off!=null||b.Who==null||riderBad.Contains(b.Who))continue;bool have=false;for(int i=0;i<riderPool.Count;i++)if(riderPool[i].Info==b.Who)have=true;if(have)continue;bool wait;RiderBack(RiderTake(b.Who,BikeSeed(b.R),out wait));return;}
   // ... and two for the city's own motorcycles
   if(full||bikeKinds==0||riderPool.Count>=2)return;CitizenInfo c=BikeSomebody(rnd.Next(100));if(c==null)return;for(int i=0;i<riderPool.Count;i++)if(riderPool[i].Info==c)return;bool w;RiderBack(RiderTake(c,rnd.Next(1000),out w));}

  // ---- the city's motorcycles ----
  void BikeSpills(float dt){List<RmThrown> all=city.Thrown;
   for(int i=0;i<all.Count;i++){RmThrown w=all[i];if(w.Info==null||w.Parked||w.B.Age>.5f)continue;BikeShape s=BikeShapeOf(w.Info);if(s==null)continue;bool known=false;for(int k=0;k<spills.Count;k++)if(spills[k].W==w)known=true;if(known||spills.Count>=12)continue;
    Vector3 f=w.B.Q*Vector3.forward;f.y=0f;BikeSpill p=new BikeSpill{W=w,Way=f.sqrMagnitude>.01f?f.normalized:Vector3.forward};spills.Add(p);if(s.Is!=RiderIs.Fixed)p.Off=BikeThrow(BikeSomebody(w.Id),w.Id,null,w.B.P-w.B.Q*w.Mid,w.B.Q,s.Seat,w.B.V);}
   for(int k=spills.Count-1;k>=0;k--){BikeSpill p=spills[k];p.T+=dt;if(p.Off!=null)BikeFly(p.Off,dt,null);if(!all.Contains(p.W)){BikeLand(p.Off);spills.RemoveAt(k);continue;}
    if(p.T<RmBikes.Down||p.W.Id==0||!p.W.Held||(p.Look-=dt)>0f)continue;p.Look=.4f;
    // on the road again where it was going, once nobody stands there; the city drives it on from there
    Vector3 at;float yaw;bool found=city.Snap(p.W.B.P,40f,p.Way,out at,out yaw),busy=false;if(found)for(int i=0;i<rides.Count;i++)if((rides[i].C.P-at).sqrMagnitude<7f*7f)busy=true;if((busy||!found)&&p.T<9f)continue;
    if(found&&!busy)RmHooks.Move(p.W.Id,at,RmMath.Axis(Vector3.up,yaw));p.W.B.Age=99f;BikeLand(p.Off);spills.RemoveAt(k);}}
  // They lean into their bends as well (RmBikeDraw); where a model has nobody on it somebody sits there, on the nearest few.
  void BikeLeaners(float dt){for(int k=leaners.Count-1;k>=0;k--){RmMover m;if(!city.Movers.TryGetValue(leaners[k].Id,out m)||BikeShapeOf(m.Info)==null||RmHooks.Hidden[leaners[k].Id]||(m.P-city.Focus).sqrMagnitude>140f*140f){RmBikeDraw.Tilt[leaners[k].Id]=0f;leaners.RemoveAt(k);}}
   List<RmMover> close=city.Close;bool look=(sitAt-=dt)<=0f;if(look){sitAt=.5f;for(int k=sitters.Count-1;k>=0;k--){RmMover m;BikeSitter s=sitters[k];if(city.Movers.TryGetValue(s.Id,out m)&&BikeShapeOf(m.Info)==s.Shape&&(m.P-city.Focus).sqrMagnitude<70f*70f&&!RmHooks.Hidden[s.Id])continue;RiderBack(s.Body);sitters.RemoveAt(k);}}
   for(int i=0;i<close.Count;i++){RmMover m=close[i];if(m.Parked||m.Fixed||(m.P-city.Focus).sqrMagnitude>120f*120f)continue;BikeShape s=BikeShapeOf(m.Info);if(s==null)continue;int at=-1;for(int k=0;k<leaners.Count;k++)if(leaners[k].Id==m.Id)at=k;
    if(at<0){if(leaners.Count<16)leaners.Add(new BikeLean{Id=m.Id,Yaw=m.Yaw});}else if(dt>1e-4f){BikeLean l=leaners[at];float a=RmBikes.Bend(new Vector2(m.V.x,m.V.z).magnitude,RmMath.Wrap(m.Yaw-l.Yaw)/dt);l.Yaw=m.Yaw;l.A=Mathf.Lerp(l.A,a,RmMath.Smooth(4f,dt));leaners[at]=l;RmBikeDraw.Tilt[m.Id]=Math.Abs(l.A)<.004f?0f:l.A;}
    if(look&&s.Is==RiderIs.None&&sitters.Count<SitMost&&(m.P-city.Focus).sqrMagnitude<60f*60f){bool known=false;for(int k=0;k<sitters.Count;k++)if(sitters[k].Id==m.Id)known=true;if(!known)sitters.Add(new BikeSitter{Id=m.Id,Shape=s});}}}

  // ---- drawing ----
  // Somebody on the seat of every motorcycle that has nobody in its model.
  void BikeSeated(RenderManager.CameraInfo info){for(int k=0;k<bikers.Count;k++){Biker b=bikers[k];if(b.Shape==null||b.Shape.Is!=RiderIs.None||b.Down)continue;Ride r=b.R;bool show=!garage&&r.C.Sane&&(r!=me||view<2||lookBack)&&(r.C.P-info.m_position).sqrMagnitude<130f*130f; /* (through their own eyes nobody sees their own head) */
     if(show&&b.Rider==null){bool wait;b.Rider=RiderTake(b.Who,BikeSeed(r),out wait);}if(b.Rider==null||b.Rider.Go==null)continue;if(b.Rider.Go.activeSelf!=show)b.Rider.Go.SetActive(show);if(!show)continue;Quaternion q;Vector3 p=Pose(r,out q);if(RmMath.Ok(p)&&RmMath.Ok(q.x+q.y+q.z+q.w))b.Rider.Sit(p,q,b.Shape.Seat,r.C.Speed<1.2f&&r.C.Grounded);}
   for(int k=0;k<sitters.Count;k++){BikeSitter s=sitters[k];if(s.Body==null){bool wait;s.Body=RiderTake(BikeHandy(BikeSomebody(s.Id)),s.Id,out wait);if(s.Body==null)continue;}if(s.Body.Go==null)continue;ref Vehicle v=ref VehicleManager.instance.m_vehicles.m_buffer[s.Id];bool show=(v.m_flags&(Vehicle.Flags.Created|Vehicle.Flags.Spawned|Vehicle.Flags.Deleted))==(Vehicle.Flags.Created|Vehicle.Flags.Spawned)&&!RmHooks.Hidden[s.Id]&&v.m_infoIndex==s.Shape.Info.m_prefabDataIndex;
    if(s.Body.Go.activeSelf!=show)s.Body.Go.SetActive(show);if(!show)continue;Vector3 p;Quaternion q;v.GetSmoothPosition(s.Id,out p,out q);if(RmMath.Ok(p)&&RmMath.Ok(q.x+q.y+q.z+q.w))s.Body.Sit(p,q*RmMath.Axis(Vector3.forward,-RmBikeDraw.Tilt[s.Id]),s.Shape.Seat,v.GetSmoothVelocity(s.Id).sqrMagnitude<.5f);}}
  // What the chase camera keeps in the middle: whoever flies through the air, then the bike.
  Vector3 BikeFollow(Vector3 p){Biker b=me.Bk;if(b==null||!b.Down||b.Off==null||b.Off.Over)return p;float w=b.T<2.1f?Mathf.SmoothStep(0f,1f,Mathf.Clamp01(b.T/.3f)):1f-Mathf.SmoothStep(0f,1f,Mathf.Clamp01((b.T-2.1f)/.55f));Vector3 to=b.Off.Mid-Vector3.up*.5f;return RmMath.Ok(to)?p+(to-p)*w:p;}
  // Through the rider's eyes: at the height of their head, a little in front of it.
  static Vector3 BikeEyes(Vector3 size){return new Vector3(0f,Mathf.Max(1.55f,size.y-.27f),.3f);}

  // ---- the mode comes and goes ----
  partial void OnEnter_Bike(){try{bikeOff=false;bikeErrors=0;riderWarm=1f;sitAt=0f;MarksOn=Career.Num("bike.markers",1)!=0;BikeRiders();BikeScan();}catch(Exception ex){BikeOops("starting",ex);}}
  partial void OnRules_Bike(float dt){if(bikeOff)return;try{BikeRules();}catch(Exception ex){BikeOops("sliding",ex);}}
  partial void OnFrame_Bike(float dt){if(bikeOff){for(int k=0;k<rides.Count;k++)rides[k].C.Fell=false;return;}try{BikeFrame(dt);}catch(Exception ex){BikeOops("riding",ex);}}
  partial void OnKeys_Bike(ushort press,ref RmInput i){if(BikeFallen){i=new RmInput();lookBack=false;}} // (nobody holds the bars)
  partial void OnAway_Bike(){for(int k=bikers.Count-1;k>=0;k--)if(bikers[k].R!=me)BikeDismount(bikers[k]);}
  partial void OnLeave_Bike(){BikeClear();riderWho.Clear();riderBad.Clear();riderCop=riderMe=null;riderLook=null;}
  void BikeClear(){BikesDressed();while(bikers.Count>0)BikeDismount(bikers[bikers.Count-1]);foreach(BikeSpill p in spills)BikeLand(p.Off);spills.Clear();foreach(BikeSitter s in sitters)RiderBack(s.Body);sitters.Clear();foreach(BikeToss t in tosses)if(t.Body!=null)t.Body.Free();tosses.Clear();foreach(FolkBody b in riderPool)b.Free();riderPool.Clear();if(riderRoot!=null)Destroy(riderRoot);riderRoot=null;
   foreach(BikeLean l in leaners)RmBikeDraw.Tilt[l.Id]=0f;leaners.Clear();foreach(BikeShape s in bikeShapes.Values)if(s!=null)BikeDress(s);} // (the models without their riders are kept: BikeForget)
 }
 // On the object the mode itself hangs on: tells when the city is closed and that goes.
 public sealed class RmBikeModels:MonoBehaviour {internal Action Gone;void OnDestroy(){if(Gone!=null)Gone();}}

 // The city's motorcycles, drawn by the game itself, lean into their bends while the mode is on.
 public static class RmBikeDraw {
  public static readonly float[] Tilt=new float[65536]; // radians, + to the right; 0 for everything that isn't a motorcycle near the player
  // (with RmHooks.Drawing: the form of Vehicle.RenderInstance that every vehicle on the road goes through)
  internal static void Drawing(Harmony h,MethodInfo draw){if(draw!=null)h.Patch(draw,prefix:new HarmonyMethod(typeof(RmBikeDraw).GetMethod("Car")));}
  public static void Car(ref Quaternion rotation,ref Vector3 swayPosition,InstanceID id){if(RmCity.Now==null||RmHooks.Own)return;float a=Tilt[id.Vehicle];if(a==0f)return;rotation=rotation*RmMath.Axis(Vector3.forward,-a);swayPosition.x=0f;}
 }
}
