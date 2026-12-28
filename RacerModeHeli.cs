using System;
using System.Collections.Generic;
using UnityEngine;
namespace CitiesStreetRacing {
 // v21: the police at high heat: a helicopter that keeps the player in sight and spike strips (from level 4), unmarked cars in
 // the traffic, and hiding on a garage's forecourt or at home. The rules for all of it: RacerModeLawRules.cs.
 public sealed partial class RacerMode {
  static int highErrors;static void HighBad(string what,Exception ex){if(highErrors++<5)Debug.LogWarning("[RaceLab] Racer mode, "+what+": "+ex);}
  // All of it away at once (a new race, the police switched off, the mode left).
  void HighOff(){AirOff();for(int i=strips.Count-1;i>=0;i--)StripUp(i);lawHide.For=0f;}

  // ================================================================== the helicopter
  // Only drawn: it is no vehicle of the city, hits nothing and arrests nobody. It keeps the player seen (Judge) in the open;
  // a bridge, a tunnel or a tall building in between hides them. Cities without a depot for police helicopters have none here either.
  RmHeliFlight lawAir;bool airOn,airOff,airSees,airBlocked;float airWait,airGone,airLook;VehicleInfo copter;bool copterAsked;readonly List<RmRoad> overhead=new List<RmRoad>();
  VehicleInfo Copter(){if(copterAsked)return copter;copterAsked=true;copter=null;for(uint i=0;i<PrefabCollection<VehicleInfo>.LoadedCount();i++){VehicleInfo v=PrefabCollection<VehicleInfo>.GetLoaded(i);if(v!=null&&v.m_vehicleAI is PoliceCopterAI&&v.m_generatedInfo!=null){copter=v;break;}}return copter;}
  void AirOff(){airOn=airOff=airSees=airBlocked=false;airWait=airGone=airLook=0f;}
  void AirTick(float dt){RmWanted w=me.Law;bool want=w.Chased&&w.Level>=4&&!me.Duty;
   if(!airOn){airSees=false;if(!want||!w.Met){airWait=0f;return;}if((airWait+=dt)<4f||Copter()==null||!Depot())return;Vector3 f=me.C.Speed>4f?me.C.V.normalized:me.C.Forward;f.y=0f;lawAir=RmHeliFlight.From(me.C.P,f.sqrMagnitude>.01f?f.normalized:Vector3.forward);airOn=true;airOff=false;airGone=0f;Popup("POLICE HELICOPTER",2f,PoliceBlue);}
   if(!want){airOff=true;airSees=false;if((airGone+=dt)>12f){AirOff();return;}}else if(airOff){airOff=false;airGone=0f;}
   if((airLook-=dt)<=0f){airLook=.3f;Vector3 v=lawAir.V;v.y=0f;airBlocked=!airOff&&v.sqrMagnitude>9f&&!city.Sees(lawAir.P,lawAir.P+v*1.8f);
    Vector3 d=me.C.P-lawAir.P;airSees=!airOff&&d.x*d.x+d.z*d.z<RmHeliFlight.Eyes*RmHeliFlight.Eyes&&!LawCovered(me.C.P)&&city.Sees(lawAir.P,me.C.P+Vector3.up);if(!airOff&&!airSees&&d.x*d.x+d.z*d.z<RmHeliFlight.Eyes*RmHeliFlight.Eyes)HudSay("The helicopter can't see you under a bridge, in a tunnel or behind tall buildings",1<<20);}
   lawAir.Step(me.C.P,me.C.V,TerrainManager.instance.SampleDetailHeightSmooth(lawAir.P),airBlocked,airOff,dt);if(!lawAir.Sane)AirOff();}
  // Is there a road over this place, or the ground itself?
  bool LawCovered(Vector3 p){if(tunnel||TerrainManager.instance.SampleDetailHeightSmooth(p)>p.y+3f)return true;overhead.Clear();city.Roads(p,30f,overhead);for(int i=0;i<overhead.Count;i++){RmRoad r=overhead[i];int k;float t,lat;if(r.WallTop>0f||r.C==null||!r.Find(p.x,p.z,out k,out t,out lat))continue;if(Mathf.Lerp(r.C[k].y,r.C[k+1].y,t)>p.y+4f)return true;}return false;}
  void AirDraw(RenderManager.CameraInfo info){if(!airOn||copter==null)return;float t=RaceFx.Clock;Quaternion q=RmMath.Axis(Vector3.up,lawAir.Yaw)*RmMath.Axis(Vector3.right,lawAir.Tilt);Vector3 p=lawAir.P;Vehicle.Flags f=Vehicle.Flags.Created|Vehicle.Flags.Spawned|Vehicle.Flags.Flying;if(!FxQ.Calm)f|=Vehicle.Flags.Emergency2;
   RmHooks.Own=true;try{Vehicle.RenderInstance(info,copter,p,q,Vector3.zero,new Vector4(5f,5f,5f,10f),new Vector4(0f,lawAir.Travel,0f,0f),lawAir.V,0f,RmHooks.Lit(copter.m_color0,!FxQ.Calm),f,(Vehicle.Flags2)0,~1,InstanceID.Empty,false,true);}finally{RmHooks.Own=false;}
   float a,b;RmLights.Siren(t,FxQ.Calm,out a,out b);FxDraw.Halo(p-Vector3.up*.6f,info.m_rotation,1.6f,new Color(1f,.06f,.04f),FxTune.HaloGlow,a*.7f);FxDraw.Halo(p-Vector3.up*.9f,info.m_rotation,1.6f,new Color(.08f,.3f,1f),FxTune.HaloGlow,b*.7f);
   // the searchlight: on the player while they are seen, else it sweeps about where they were. (A light reaches 90 m at the most: it starts that far up the beam.)
   if(airOff)return;Vector3 to=airSees?me.C.P+me.C.V*.12f:me.SeenAt+new Vector3(Mathf.Sin(t*.9f)*16f,0f,Mathf.Cos(t*.7f)*16f),d=to-p;float l=d.magnitude;if(!(l>5f)||l>400f)return;d/=l;float far=Math.Min(l,72f);RmLights.Spot(to-d*far,d,new Color(.92f,.96f,1f),Mathf.Lerp(2.5f,11f,dark),far+14f,13f,dark>.15f);
   FxDraw.Halo(p+d*2.2f-Vector3.up*.8f,info.m_rotation,Mathf.Lerp(1.5f,3f,dark),new Color(.92f,.96f,1f),FxTune.HaloGlow,.55f);}

  // ================================================================== spike strips
  // Across one side of the street ahead of whoever is chased, a unit beside it where one can come up unseen. They lie there for a
  // while, for anybody: the player, the other racers, the police themselves (all of them steer round if they can).
  sealed class Strip {internal Vector3 P,Right;internal float Half,Left;internal GameObject Go;internal Ride For;internal RmDriver.Block Block;}
  readonly List<Strip> strips=new List<Strip>();Material stripDark,stripSteel,stripTab;
  bool Lay(Ride q){if(strips.Count>1||!Station()||!Going(q))return false;float ahead=PursuitRules.SpikeAhead(q.C.Speed)+30f;
   for(int k=0;k<5;k++){Vector3 at,dir;float kerb,mid,half;if(!Ahead(ahead+k*13f,out at,out dir,out kerb))return false;if((at-me.C.P).sqrMagnitude<100f*100f)continue;int n=graph.Nearest(at);if(n<0||(graph.P[n]-at).sqrMagnitude<20f*20f||!RmStrip.Place(kerb,rnd.Next(2)==0?-1:1,out mid,out half)||city.Nearest(at,6f,Any)!=null)continue;
    Vector3 right=new Vector3(dir.z,0f,-dir.x);Strip s=new Strip{P=at+right*mid,Right=right,Half=half,Left=RmStrip.Kept,For=q};s.Block=new RmDriver.Block{P=s.P,F=dir,Half=half,Long=.4f};
    try{s.Go=StripBody(s,dir);}catch(Exception ex){HighBad("a spike strip",ex);return false;}strips.Add(s);
    if(cops.Count<MostUnits&&Room(q,false)&&Unseen(at)){Ride u=Conjure(at+right*(Mathf.Sign(mid)*(kerb+.6f))+dir*5f,Mathf.Atan2(dir.x,dir.z),q,false);u.Posted=20f;}
    if(q==me||(at-me.C.P).sqrMagnitude<240f*240f)Popup("SPIKES AHEAD",1.8f,new Color(1f,.6f,.25f));return true;}
   return false;}
  void StripUp(int i){if(strips[i].Go!=null)Destroy(strips[i].Go);strips.RemoveAt(i);}
  GameObject StripBody(Strip s,Vector3 dir){if(stripDark==null){Shader d=Shader.Find("Diffuse");if(d==null)d=Shader.Find("Standard");stripDark=new Material(d){color=new Color(.07f,.07f,.07f)};stripSteel=new Material(d){color=new Color(.78f,.8f,.82f)};stripTab=new Material(d){color=new Color(1f,.42f,.05f)};}
   GameObject root=new GameObject("RaceLab racer mode spike strip");root.transform.position=s.P+Vector3.up*.03f;root.transform.rotation=RmMath.Axis(Vector3.up,Mathf.Atan2(dir.x,dir.z));StripPiece(root,Vector3.zero,new Vector3(s.Half*2f,.05f,.42f),stripDark);int n=Mathf.Clamp((int)(s.Half*4f),6,34);
   for(int i=0;i<n;i++)StripPiece(root,new Vector3(-s.Half+(i+.5f)*2f*s.Half/n,.08f,(i&1)==0?.1f:-.1f),new Vector3(.05f,.12f,.05f),stripSteel);for(int e=-1;e<=1;e+=2)StripPiece(root,new Vector3(e*(s.Half+.15f),.05f,0f),new Vector3(.34f,.14f,.5f),stripTab);return root;}
  static void StripPiece(GameObject root,Vector3 at,Vector3 size,Material m){GameObject p=GameObject.CreatePrimitive(PrimitiveType.Cube);Collider c=p.GetComponent<Collider>();if(c!=null)Destroy(c);p.transform.SetParent(root.transform,false);p.transform.localPosition=at;p.transform.localScale=size;MeshRenderer r=p.GetComponent<MeshRenderer>();r.sharedMaterial=m;r.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;r.receiveShadows=false;}
  // After the cars moved: who went over one.
  void LawStrips(float dt){for(int i=strips.Count-1;i>=0;i--){Strip s=strips[i];s.Left-=dt;Ride q=s.For;bool past=!rides.Contains(q)||!q.Law.Chased||Vector3.Dot(q.C.P-s.P,s.Block.F)>70f;if(past)s.Left=Math.Min(s.Left,7f);if(s.Left<=0f){StripUp(i);continue;}
    for(int k=0;k<rides.Count;k++){Ride r=rides[k];if(r.C.Blown||r.Posted>0f||(r.C.P-s.P).sqrMagnitude>500f||!RmStrip.Crossed(r.Was,r.C.P,r.C.Grounded,r.C.S.Size.x*.5f,s.P,s.Right,s.Half))continue;Spiked(r);}}
   for(int k=0;k<rides.Count;k++){Ride r=rides[k];r.Was=r.C.P;if(r.C.Fell)r.C.Blown=false;}} /* (a rider who has come off gets up on good tyres) */
  sealed partial class Ride {internal Vector3 Was;}
  void Spiked(Ride r){r.C.Blown=true;r.C.V*=.85f;r.C.YawRate=Mathf.Clamp(r.C.YawRate+((r.Slot&1)==0?.6f:-.6f),-2.6f,2.6f);if(RaceFx.Me!=null)RaceFx.Me.RmSparks(r.C.P+Vector3.up*.2f,Vector3.up,12f);
   if(r==me){sound.Hit(12f,1);sound.Pop();shake=Mathf.Max(shake,.7f);Popup("SPIKES! A TYRE IS GONE",2.2f,new Color(1f,.45f,.3f));HudSay(byPad?"Back puts you on the road again on good tyres":"R puts you on the road again on good tyres",0);}
   else if(r.Cop){r.Quarry=null;r.IdleFor=0f;if(r.Hunter!=null)r.Hunter.Reset();if((r.C.P-me.C.P).sqrMagnitude<200f*200f)Popup("A POLICE CAR HIT THE SPIKES",1.5f,Color.white);}else if((r.C.P-me.C.P).sqrMagnitude<300f*300f)Popup(r.Name.ToUpperInvariant()+" HIT THE SPIKES",1.8f,Color.white);}
  // Red lamps at its ends, to be seen from afar.
  void StripDraw(RenderManager.CameraInfo info){for(int i=0;i<strips.Count;i++){Strip s=strips[i];float a=FxQ.Calm?.7f:Mathf.Repeat(RaceFx.Clock*1.6f,1f)<.55f?1f:.25f;for(int e=-1;e<=1;e+=2){Vector3 p=s.P+s.Right*(e*(s.Half+.15f))+Vector3.up*.35f;float d=(p-info.m_position).magnitude;FxDraw.Halo(p,info.m_rotation,Mathf.Lerp(.7f,2.6f,d/160f),new Color(1f,.16f,.05f),FxTune.HaloGlow,a);if(d<110f)RmLights.Point(p+Vector3.up*.4f,new Color(1f,.2f,.08f),3f*a,8f);}}}

  // ================================================================== unmarked cars
  // Now and then one of the cars in the traffic is one of theirs. Nobody can tell (the map doesn't say either) until the player,
  // or another racer, races past it.
  float plainAt=75f;static readonly Color[] PlainPaints={new Color(.05f,.05f,.06f),new Color(.2f,.21f,.23f),new Color(.45f,.46f,.48f),new Color(.86f,.87f,.88f),new Color(.08f,.12f,.24f),new Color(.2f,.05f,.06f)};
  void LawUnmarked(float dt){if((plainAt-=dt)>0f)return;plainAt=18f;if(phase==Phase.Count||me.Duty||me.Law.Chased||cops.Count>=3||rnd.NextDouble()>.35+.4*RmBounty.Known(Worth))return;for(int i=0;i<cops.Count;i++)if(cops[i].Plain)return;
   VehicleInfo[] all=Cars();VehicleInfo info=null;for(int k=0;k<12&&info==null&&all.Length>0;k++){VehicleInfo v=all[rnd.Next(all.Length)];if(v==null||v==me.Info||v.m_generatedInfo==null||v.m_vehicleType!=VehicleInfo.VehicleType.Car||CarBook.LooksBike(v)||v.m_generatedInfo.m_size.z>5.8f||v.m_generatedInfo.m_size.z<3.2f)continue;info=v;}
   int n=info==null?-1:graph.Nearest(me.C.P);if(n<0)return;graph.Spread(n,420f);List<int> near=graph.Reached;
   for(int k=0;k<10&&near.Count>0;k++){int g=near[rnd.Next(near.Count)];float d=graph.Dist(g);if(d<130f||graph.Open(g)<2)continue;Vector3 at=graph.P[g],p;float y;if(!city.Snap(at,60f,me.C.P-at,out p,out y)||!Unseen(p)||city.Nearest(p,8f,Any)!=null)continue;
    Ride r=Make(info,PlainPaints[rnd.Next(PlainPaints.Length)],p+Vector3.up*.3f,y,"Police",null,true);r.Plain=true;r.Tag="undercover";cops.Add(r);r.Well=p;r.WellYaw=y;Ready(r,me,3);r.Ai=new RmDriver(r.C,rnd.Next()){Skill=.85f,Cop=true};r.Hunter=new CopMind(r.C,r.Ai,rnd.Next(),()=>graph,Street_);r.C.V=r.C.Forward*8f;plainAt=160f+120f*(float)rnd.NextDouble();return;}}
  // Its lights, once it shows them: red and blue behind the windscreen and in the grille. (The model has none, and its paint mustn't flash.)
  void PlainDraw(RenderManager.CameraInfo info){for(int i=0;i<cops.Count;i++){Ride r=cops[i];if(!r.Plain||r.Quarry==null||!r.C.Sane||!RmMath.Ok(r.Drawn))continue;float d2=(r.Drawn-info.m_position).sqrMagnitude;if(d2>220f*220f)continue;float a,b;RmLights.Siren(RaceFx.Clock+r.Slot*.37f,FxQ.Calm,out a,out b);Quaternion q=r.Turned;Vector3 z=r.C.S.Size,fw=q*Vector3.forward,rt=q*Vector3.right,up=q*Vector3.up,dash=r.Drawn+up*(z.y*.72f)+fw*(z.z*.12f),grille=r.Drawn+up*(z.y*.36f)+fw*(z.z*.5f+.05f),rear=r.Drawn+up*(z.y*.7f)-fw*(z.z*.33f);Color red=new Color(1f,.06f,.04f),blue=new Color(.08f,.3f,1f);float s=Mathf.Lerp(.5f,1.9f,Mathf.Sqrt(d2)/140f),soft=FxQ.Calm?.4f:.85f;
    FxDraw.Halo(dash-rt*.3f,info.m_rotation,s,red,FxTune.HaloGlow,a*soft);FxDraw.Halo(dash+rt*.3f,info.m_rotation,s,blue,FxTune.HaloGlow*1.4f,b*soft);FxDraw.Halo(grille-rt*.35f,info.m_rotation,s*.7f,blue,FxTune.HaloGlow*1.4f,a*soft);FxDraw.Halo(grille+rt*.35f,info.m_rotation,s*.7f,red,FxTune.HaloGlow,b*soft);FxDraw.Halo(rear-rt*.3f,info.m_rotation,s*.8f,red,FxTune.HaloGlow,b*soft);FxDraw.Halo(rear+rt*.3f,info.m_rotation,s*.8f,blue,FxTune.HaloGlow*1.4f,a*soft);
    float power=FxTune.SirenPower*Mathf.Lerp(.5f,.9f,dark)*(FxQ.Calm?.5f:1f);RmLights.Point(dash+up*.9f,a>b?red:blue,power*Math.Max(a,b),FxTune.SirenRange,true);}}

  // ================================================================== hiding
  readonly RmHide lawHide=new RmHide();string homeOf;Vector3 homeAt;bool homeIs,lawHid; // hid: this escape is by hiding (it pays less)
  void LawHiding(float dt){RmWanted w=me.Law;if(!w.Chased||me.Duty){lawHide.For=0f;return;}bool at=false;if(me.C.Speed<=4f)at=AtHideout();float near=1e9f;if(at)for(int i=0;i<cops.Count;i++)near=Math.Min(near,(cops[i].C.P-me.C.P).magnitude);
   if(at&&w.Unseen<RmHide.Unseen)HudSay("This is a good place to hide, but not while they can see you",1<<21);
   if(!lawHide.Tick(dt,at,me.C.Speed,airSees?0f:w.Unseen,near))return;int level=w.Level;float ran=w.Since;bool met=w.Met;w.Clear(30f);Popup("HIDDEN - THEY GAVE UP",2.6f,new Color(.5f,1f,.5f),true);lawHid=true;try{HookEscaped(level,ran,met);}finally{lawHid=false;}if(met)Did(RmDeed.Escape,ran);}
  // On the forecourt of a race garage, or at the home of the player's own citizen ("cim.home" in the career's notes, once there is one).
  bool AtHideout(){Vector3 p=me.C.P;for(int i=0;i<forecourts.Count;i++){Vector3 d=forecourts[i].At.Mark-p;if(d.x*d.x+d.z*d.z<10f*10f&&Math.Abs(d.y)<5f)return true;}string s=Career.Get("cim.home");if(!string.Equals(s,homeOf)){homeOf=s;homeIs=RmHide.Place(s,out homeAt);}if(!homeIs)return false;{Vector3 d=homeAt-p;return d.x*d.x+d.z*d.z<22f*22f&&Math.Abs(d.y)<12f;}}

  // ================================================================== what is heard of it
  // The rotor and a siren for the cars the mode's own sounds don't know. The voice goes quiet by itself when the mode stops driving (menu, garage).
  sealed class LawVoice:MonoBehaviour {internal AudioSource Rotor,Siren;internal float RotorTo,SirenTo,Till;void Update(){bool on=Time.unscaledTime<Till;float d=Time.unscaledDeltaTime*1.8f;if(Rotor!=null)Rotor.volume=Mathf.MoveTowards(Rotor.volume,on?RotorTo:0f,d);if(Siren!=null)Siren.volume=Mathf.MoveTowards(Siren.volume,on?SirenTo:0f,d);}}
  LawVoice lawVoice;bool lawVoiceBad;
  void VoiceOn(){if(lawVoice!=null||lawVoiceBad)return;try{GameObject g=new GameObject("RaceLab police sounds");lawVoice=g.AddComponent<LawVoice>();const int rate=22050;
    float[] d=new float[rate];System.Random r=new System.Random(8);float low=0f;for(int i=0;i<d.Length;i++){float t=i/(float)rate,p=Mathf.Repeat(t*12f,1f),beat=Mathf.Exp(-7f*p);low+=((float)r.NextDouble()*2f-1f-low)*.09f;d[i]=Mathf.Clamp(beat*(.75f*Mathf.Sin(2f*Mathf.PI*58f*t)+2.2f*low)+.12f*Mathf.Sin(2f*Mathf.PI*232f*t),-1f,1f);} /* (twelve blades a second, whole beats: no click where it starts again) */lawVoice.Rotor=VoiceOf(g,"rotor",d,rate);
    d=new float[rate*2];float a=0f;for(int i=0;i<d.Length;i++){float t=i/(float)rate;a+=(900f+450f*Mathf.Sin(2f*Mathf.PI*t*.5f))/rate;d[i]=Mathf.Sin(2f*Mathf.PI*a)*.7f;}lawVoice.Siren=VoiceOf(g,"siren",d,rate);}
   catch(Exception ex){lawVoiceBad=true;HighBad("the police sounds",ex);VoiceOff();}}
  static AudioSource VoiceOf(GameObject g,string name,float[] d,int rate){AudioClip c=AudioClip.Create(name,d.Length,1,rate,false);c.SetData(d,0);AudioSource s=g.AddComponent<AudioSource>();s.clip=c;s.loop=true;s.volume=0f;s.spatialBlend=0f;s.playOnAwake=false;s.Play();return s;}
  void VoiceOff(){if(lawVoice!=null){if(lawVoice.Rotor!=null)Destroy(lawVoice.Rotor.clip);if(lawVoice.Siren!=null)Destroy(lawVoice.Siren.clip);Destroy(lawVoice.gameObject);}lawVoice=null;}
  void LawVoices(){float cop=me.Duty?20f:1e9f;Ride plain=null;for(int i=0;i<cops.Count;i++)if(cops[i].Plain&&cops[i].Quarry!=null){float away=(cops[i].C.P-me.C.P).magnitude;if(away<cop){cop=away;plain=cops[i];}}if(lawVoice!=null&&lawVoice.Siren!=null){lawVoice.Siren.pitch=plain!=null&&RmMore.On(Mo.Doppler)?RmNoises.Bend(camPos,me.C.V,plain.C.P,plain.C.V):1f;if(lawVoice.Rotor!=null&&airOn&&RmMore.On(Mo.Doppler))lawVoice.Rotor.pitch=RmNoises.Bend(camPos,me.C.V,lawAir.P,lawAir.V);}if(!airOn&&cop>200f){if(lawVoice!=null)lawVoice.RotorTo=lawVoice.SirenTo=0f;return;}VoiceOn();if(lawVoice==null)return;
   float v=RmSound.Volume;try{v*=AudioManager.instance.MasterVolume;}catch(Exception){}lawVoice.Till=Time.unscaledTime+.25f;lawVoice.RotorTo=airOn?v*.55f*Mathf.Clamp01(1.15f-(lawAir.P-me.C.P).magnitude/260f):0f;lawVoice.SirenTo=v*(me.Duty?.14f:.28f)*Mathf.Clamp01(1f-cop/130f);}
 }
}
