using System;
using System.Collections.Generic;
using UnityEngine;
namespace CitiesStreetRacing {
 // Unity thread: the racers' effects, made from the game's own particle effects where it has them (2026-10-30, v6).
 // - Nitro: flames out of the twin exhausts (the game's fire flames, blue-white, small and fast) and a little smoke.
 // - Tyre smoke while drifting, spinning, locking up or doing a burnout (the game's smoke, white), skid marks that fade.
 // - A damaged engine: wisps of smoke from 30%, thick black smoke from 60%, and from 75% the game's own fire - the one
 //   wrecked cars burn with - growing as the car falls apart. Racers' wrecks keep burning and smoking for a while
 //   (Traffic Incidents does that for wrecks when it's installed).
 // - Sparks where metal meets metal or a barrier, debris from a real smash, backfire pops when a driver lifts off.
 // - The start line: burnouts, anti-lag pops and nitro purges while the flare is up; neon underglow under every racer.
 // Contacts and backfires come from the engine (FxEvents) at the engine's moment, which the game draws 32 frames
 // later (CrumpleRules.Behind - the dents wait as long): they wait until the picture catches up, so sparks fly where
 // the cars are seen to touch, as the bodywork folds.
 // v17: what a crushed car shows besides its shape (Dents): steam from a folded nose, sparks from an end that drags,
 // glass off a door or roof as it is hit - racers, police units and city cars alike; a car on fire turns sooty.
 // v20: our own smoke instead of a copy of the game's swimming pool steam, sparks and fireworks that really glow
 // (FxShaders), flames drawn on the car instead of thrown after it, marks on the road with soft edges, one budget for all
 // of it (FxQ), and everything stands still while the game is paused. RacerModeFx.cs has the parts racer mode shares.
 public sealed class RaceFx:MonoBehaviour {
  EffectInfo fire;ParticleSystem flames,smoke,sparks,debris,fireworks,glow;bool ready,incidents;int seen,newsSeen;
  sealed class Rocket {internal Vector3 Pos,Vel;internal float Fuse,Wait;internal Color Colour;}readonly List<Rocket> rockets=new List<Rocket>();
  readonly Dictionary<ushort,Light> glows=new Dictionary<ushort,Light>();readonly List<ushort> glowGone=new List<ushort>();readonly List<KeyValuePair<float,ushort>> nearest=new List<KeyValuePair<float,ushort>>();
  public static volatile bool Underglow=true,Skids=true,ColorSmoke=true,Trails=true,Celebrate; // panel switches (v7: tyre smoke in the racer's colours, light trails at night; v8: fireworks and confetti for the winner)
  // v7: confetti for the winner, headlight and speed camera flashes (pooled lights), the speed cameras' poles, light
  // trails behind the followed car at night
  ParticleSystem confetti;sealed class Flash {internal Light L;internal ushort Car;internal float Start;internal bool Double;internal Vector3 At;}readonly List<Flash> flashes=new List<Flash>();
  readonly List<GameObject> poles=new List<GameObject>();Material poleMat,camMat;GameObject trailL,trailR;ushort trailCar;Material trailMat;
  ParticleSystem glass;readonly List<ushort> crushed=new List<ushort>(); // v17: pale chips that fall (Dents); the cars with a crushed end
  // v19 racer mode's cars use the same smoke, sparks, flames and skid marks (RacerMode.cs)
  internal static RaceFx Me;
  // v20 the effects' own clock (seconds): it stands still while the game is paused, and runs slower when time does.
  internal static float Clock;
  internal float Wet;internal bool Snow; // how wet the road is (0-1), and whether this is a snow map
  readonly List<ParticleSystem> systems=new List<ParticleSystem>();readonly List<UnityEngine.Object> made=new List<UnityEngine.Object>(); // all ours: paused together, and thrown away when the city closes
  static ParticleSystem puffs;static Vector3 eyeNow;static float shade=1f;static bool lit=true;
  internal void RmSmoke(Vector3 at,Vector3 vel,float size,float life,Color c,float count,float spread){Throw(smoke,at,vel,size,life,c,Whole(count),spread,true);}
  internal void RmPuff(Vector3 at,Vector3 vel,float size,float life,Color c,bool mine){Throw(smoke,at,vel,size,life,c,1,.14f,mine);}
  internal void RmDust(Vector3 at,Vector3 vel,float size,float life,Color c,float count,bool mine=false){Throw(smoke,at,vel,size,life,c,Whole(count),.2f,mine);}
  // v25: smoke that stays where it was made, and water out of a burst hydrant (RacerModeWild.cs)
  ParticleSystem hazy,water;
  internal void RmHaze(Vector3 at,Vector3 vel,float size,float life,Color c){if(hazy==null){hazy=Smoke("Street Racing haze");if(hazy==null)return;ParticleSystem.LimitVelocityOverLifetimeModule s=hazy.limitVelocityOverLifetime;s.enabled=false;ParticleSystem.MainModule m=hazy.main;m.maxParticles=FxQ.Level<2?120:260;ParticleSystemRenderer r=hazy.GetComponent<ParticleSystemRenderer>();r.maxParticleSize=.6f;}if((at-eyeNow).sqrMagnitude<6f)return;if(!lit){c.r*=shade;c.g*=shade;c.b*=shade;}Throw(hazy,at,vel,size,life,c,1,.4f,false);}
  internal void RmWater(Vector3 at,Vector3 vel,float size,float life,Color c,float count){if(water==null){water=Own("Street Racing water",Keep(FxShaders.Mix(Keep(Dot(32)),1f,.1f)),true,1f,900,Fade(Color.white,Color.white,Color.white));if(water==null)return;}Throw(water,at,vel,size,life,c,Whole(count),.12f,false);}
  internal void RmFlame(Vector3 at,Vector3 vel,float size,float life,Color c,float count){Throw(flames!=null?flames:glow,at,vel,size,life,c,Whole(count),.05f,true);}
  internal void RmSpark(Vector3 at,Vector3 vel,bool mine){Throw(sparks,at,vel,.055f,.45f,Color.white,1,.05f,mine);}
  internal void RmSparks(Vector3 at,Vector3 dir,float power){RmSparks(at,dir,power,Vector3.zero,false);}
  internal void RmSparks(Vector3 at,Vector3 dir,float power,Vector3 along,bool mine){if(Time.frameCount!=burstAt){burstAt=Time.frameCount;bursts=0;}if(bursts++>=6)return; /* (thirty at once are one white flash) */int n=(int)Mathf.Clamp(power*2.4f*Mathf.Min(1f,FxQ.Rate),3f,44f);for(int i=0;i<n;i++){Vector3 d=(UnityEngine.Random.onUnitSphere+dir*.7f+Vector3.up*.5f).normalized;Throw(sparks,at,along+d*(2.5f+power*.55f*UnityEngine.Random.value),.055f,.3f+.4f*UnityEngine.Random.value,Color.white,1,.12f,mine);}
   Throw(glow,at,along,.5f+Mathf.Min(power,20f)*.045f,.09f,new Color(1f,.8f,.5f,FxQ.Calm?.25f:.8f),1,0f,mine);}
  int burstAt,bursts;
  internal void RmBits(Vector3 at,Vector3 dir,float power,Color c){int n=(int)Mathf.Clamp(power*1.3f,5f,26f);for(int i=0;i<n;i++){Vector3 d=(UnityEngine.Random.onUnitSphere+Vector3.up*.8f+dir*.8f).normalized;Throw(debris,at,d*(2f+power*.45f*UnityEngine.Random.value),.1f+.14f*UnityEngine.Random.value,1.3f,c,1,.35f,true);}}
  internal void RmGlass(Vector3 at,Vector3 dir,float power,Vector3 along){int n=(int)Mathf.Clamp(power*1.2f,10f,25f);for(int i=0;i<n;i++)Throw(glass,at,along+(UnityEngine.Random.onUnitSphere+Vector3.up*.5f+dir*.6f).normalized*(1.5f+3.5f*UnityEngine.Random.value),.05f+.05f*UnityEngine.Random.value,1.3f,new Color(.8f,.92f,1f,.8f),1,.35f,true);}
  internal void RmSkid(int key,Vector3 at,Vector3 side){RmSkid(key,at,Vector3.up,.13f,.75f);} // (as before v20; the way across is worked out now)
  // up: which way the road faces; width: half the tyre's; dark: how hard it slides (0-1)
  internal void RmSkid(int key,Vector3 at,Vector3 up,float width,float dark){if(Skids)Skid(key,at,up,width,dark);}
  // The player has won: confetti, and rockets for the next five seconds.
  internal void RmCelebrate(Vector3 at){Confetti(at,150);for(int i=0;i<8;i++){float a=i*2.4f;rockets.Add(new Rocket{Pos=at+new Vector3(Mathf.Cos(a)*16f,1.5f,Mathf.Sin(a)*16f),Vel=Vector3.up*(23f+6f*UnityEngine.Random.value)+UnityEngine.Random.insideUnitSphere*3f,Fuse=1.15f+.5f*UnityEngine.Random.value,Wait=i*.55f,Colour=Color.HSVToRGB(UnityEngine.Random.value,.75f,1f)});}}
  void Confetti(Vector3 pos,int n){for(int k=0;k<n;k++)Throw(confetti,pos+Vector3.up*(4f+2f*UnityEngine.Random.value)+UnityEngine.Random.insideUnitSphere*2.5f,new Vector3(UnityEngine.Random.value-.5f,1f+UnityEngine.Random.value,UnityEngine.Random.value-.5f)*5f,.22f,4.5f,Color.HSVToRGB(UnityEngine.Random.value,.75f,1f),1,.2f,true);}
  void Awake(){Me=this;Clock=0f;FxDraw.Free();RmFlares.Clear();RmCards.Clear();RaceMarks.Clear();RmLights.Clear();RmLights.Forget();CarPorts.Forget();try{RmRender.Install();}catch(Exception ex){Debug.LogWarning("[RaceLab] Racer mode draws by itself: "+ex.Message);}}
  void Start(){Me=this;
   try{fire=BuildingManager.instance.m_properties.m_fireEffect;if(fire!=null)fire.InitializeEffect();}catch(Exception){fire=null;}
   ParticleEffect flame=null,smk=null,steam=null;Find(fire,ref flame,ref smk,0);List<string> names=new List<string>();
   try{foreach(EffectInfo e in EffectCollection.Effects){ParticleEffect p=e as ParticleEffect;if(p==null)continue;string n=e.name.ToLowerInvariant();if(names.Count<120)names.Add(e.name);
     if(steam==null&&(n.Contains("steam")||n.Contains("white smoke")||n.Contains("vapor")||n.Contains("vapour")))steam=p;if(smk==null&&n.Contains("smoke"))smk=p;if(flame==null&&(n.Contains("flame")||n.Contains("fire")))flame=p;}}catch(Exception){}
   Debug.Log("[StreetRacing] Effects: flames from "+Name(flame)+", smoke from "+Name(steam??smk)+" (fire "+Name(fire)+"). The game's particle effects: "+string.Join(", ",names.ToArray()));
   flames=Copy(flame,"Street Racing flames",2000);smoke=Smoke("Street Racing smoke");if(smoke==null)smoke=Copy(steam??smk,"Street Racing smoke",FxQ.Puffs);puffs=smoke;lit=FxShaders.SmokeLit;
   Texture2D dot=Keep(Dot(32));Material spark=Keep(FxShaders.Add(dot,FxTune.SparkGlow,.05f)),chip=Keep(FxShaders.Mix(Keep(Chip(16)),1f,.03f)),paper=Keep(FxShaders.Mix(Keep(Chip(8)),.7f,.03f));
   sparks=Own("Street Racing sparks",spark,true,1.6f,2500,Fade(new Color(1f,.96f,.82f),new Color(1f,.55f,.16f),Color.black));debris=Own("Street Racing debris",chip,false,1.6f,1000,Fade(Color.white,Color.white,Color.white));
   fireworks=Own("Street Racing fireworks",Keep(FxShaders.Add(dot,FxTune.FireworkGlow,.5f)),false,.35f,3000,Fade(Color.white,Color.white,Color.black));
   glow=Own("Street Racing glow",Keep(FxShaders.Add(dot,FxTune.PuffGlow,.4f)),false,0f,600,Fade(Color.white,Color.white,Color.black));MakeSkids();newsSeen=RaceNews.Head;
   confetti=Own("Street Racing confetti",paper,false,.12f,1500,Fade(Color.white,Color.white,Color.white));
   glass=Own("Street Racing glass",paper,false,1.6f,600,Fade(Color.white,Color.white,Color.white));
   Shader diffuse=Shader.Find("Diffuse")??Shader.Find("Standard");poleMat=Keep(new Material(diffuse){color=new Color(.3f,.31f,.33f)});camMat=Keep(new Material(diffuse){color=new Color(.85f,.75f,.15f)});trailMat=Keep(FxShaders.Add(dot,FxTune.PuffGlow,.1f));
   foreach(System.Reflection.Assembly a in AppDomain.CurrentDomain.GetAssemblies())if(a.GetName().Name=="TrafficIncidents")incidents=true;
   seen=FxEvents.Head;ready=true;}
  static string Name(EffectInfo e){return e==null?"(none)":e.name;}
  static void Find(EffectInfo e,ref ParticleEffect flame,ref ParticleEffect smoke,int depth){if(e==null||depth>8)return;ParticleEffect p=e as ParticleEffect;
   if(p!=null){if(e.name.ToLowerInvariant().Contains("smoke")){if(smoke==null)smoke=p;}else if(flame==null)flame=p;return;}
   MultiEffect m=e as MultiEffect;if(m!=null&&m.m_effects!=null)foreach(MultiEffect.SubEffect s in m.m_effects)Find(s.m_effect,ref flame,ref smoke,depth+1);}
  // A private copy of a game particle effect: the same look (texture, animation, fading), but we say where, how big,
  // how fast and what colour each particle is.
  ParticleSystem Copy(ParticleEffect fx,string name,int max){if(fx==null)return null;
   try{GameObject go=Instantiate(fx.gameObject);go.name=name;foreach(EffectInfo info in go.GetComponents<EffectInfo>())Destroy(info);
    ParticleSystem ps=go.GetComponent<ParticleSystem>();if(ps==null){Destroy(go);return null;}
    foreach(ParticleSystem child in go.GetComponentsInChildren<ParticleSystem>(true)){ParticleSystem.EmissionModule em=child.emission;em.enabled=false;ParticleSystem.MainModule cm=child.main;cm.simulationSpace=ParticleSystemSimulationSpace.World;ParticleSystem.SubEmittersModule sub=child.subEmitters;sub.enabled=false;}
    ParticleSystem.MainModule main=ps.main;main.maxParticles=max;go.SetActive(true);ps.Play(true);systems.Add(ps);return ps;}
   catch(Exception ex){Debug.LogWarning("[StreetRacing] Effect copy "+name+": "+ex.Message);return null;}}
  T Keep<T>(T o) where T:UnityEngine.Object{if(o!=null)made.Add(o);return o;}
  static Gradient Fade(Color from,Color mid,Color to){Gradient g=new Gradient();g.SetKeys(new[]{new GradientColorKey(from,0f),new GradientColorKey(mid,.45f),new GradientColorKey(to,1f)},new[]{new GradientAlphaKey(1f,0f),new GradientAlphaKey(1f,.6f),new GradientAlphaKey(0f,1f)});return g;}
  // Our own little particle system (sparks, debris): coloured by `fade` over its life.
  ParticleSystem Own(string name,Material mat,bool stretch,float gravity,int max,Gradient fade){if(mat==null)return null;
   try{GameObject go=new GameObject(name);ParticleSystem ps=go.AddComponent<ParticleSystem>();ParticleSystem.MainModule main=ps.main;main.simulationSpace=ParticleSystemSimulationSpace.World;main.maxParticles=max;main.gravityModifier=gravity;main.startSpeed=0f;main.playOnAwake=false;
    ParticleSystem.EmissionModule em=ps.emission;em.enabled=false;ParticleSystem.ShapeModule sh=ps.shape;sh.enabled=false;
    ParticleSystem.ColorOverLifetimeModule col=ps.colorOverLifetime;col.enabled=true;col.color=new ParticleSystem.MinMaxGradient(fade);
    ParticleSystemRenderer r=go.GetComponent<ParticleSystemRenderer>();r.renderMode=stretch?ParticleSystemRenderMode.Stretch:ParticleSystemRenderMode.Billboard;if(stretch){r.velocityScale=.03f;r.lengthScale=1f;}
    r.sharedMaterial=mat;r.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;r.receiveShadows=false;ps.Play();systems.Add(ps);return ps;}
   catch(Exception ex){Debug.LogWarning("[StreetRacing] Effect "+name+": "+ex.Message);return null;}}
  // v20 smoke, dust and spray: sixteen different puffs, each growing, turning and thinning out as it is left behind, lit by
  // the sun and the sky. (A particle's size is the one it ends with: it starts at a third.)
  ParticleSystem Smoke(string name){GameObject go=null;
   try{Material mat=Keep(FxShaders.Mix(Keep(Puffs()),1f,.7f));if(mat==null)return null;go=new GameObject(name);ParticleSystem ps=go.AddComponent<ParticleSystem>();ParticleSystem.MainModule main=ps.main;main.simulationSpace=ParticleSystemSimulationSpace.World;main.maxParticles=FxQ.Puffs;main.startSpeed=0f;main.gravityModifier=0f;main.playOnAwake=false;
    ParticleSystem.EmissionModule em=ps.emission;em.enabled=false;ParticleSystem.ShapeModule sh=ps.shape;sh.enabled=false;
    ParticleSystem.TextureSheetAnimationModule ts=ps.textureSheetAnimation;ts.enabled=true;ts.numTilesX=4;ts.numTilesY=4;ts.frameOverTime=new ParticleSystem.MinMaxCurve(0f);ts.startFrame=new ParticleSystem.MinMaxCurve(0f,.999f);
    ParticleSystem.SizeOverLifetimeModule z=ps.sizeOverLifetime;z.enabled=true;z.size=new ParticleSystem.MinMaxCurve(1f,new AnimationCurve(new Keyframe(0f,.35f,0f,2.2f),new Keyframe(1f,1f,.2f,0f)));
    ParticleSystem.RotationOverLifetimeModule turn=ps.rotationOverLifetime;turn.enabled=true;turn.z=new ParticleSystem.MinMaxCurve(-.6f,.6f);
    ParticleSystem.LimitVelocityOverLifetimeModule slow=ps.limitVelocityOverLifetime;slow.enabled=true;slow.limit=new ParticleSystem.MinMaxCurve(1.6f);slow.dampen=.1f;
    ParticleSystem.ColorOverLifetimeModule col=ps.colorOverLifetime;col.enabled=true;Gradient g=new Gradient();g.SetKeys(new[]{new GradientColorKey(Color.white,0f),new GradientColorKey(Color.white,1f)},new[]{new GradientAlphaKey(0f,0f),new GradientAlphaKey(1f,.08f),new GradientAlphaKey(.55f,.4f),new GradientAlphaKey(0f,1f)});col.color=new ParticleSystem.MinMaxGradient(g);
    ParticleSystemRenderer r=go.GetComponent<ParticleSystemRenderer>();r.renderMode=ParticleSystemRenderMode.Billboard;r.sharedMaterial=mat;r.sortMode=ParticleSystemSortMode.Distance;r.maxParticleSize=.3f; /* (v20.1: a puff right before the camera no longer covers half the picture) */r.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;r.receiveShadows=false;ps.Play();systems.Add(ps);return ps;}
   catch(Exception ex){Debug.LogWarning("[StreetRacing] Effect "+name+": "+ex.Message);if(go!=null)Destroy(go);return null;}}
  static Texture2D Puffs(){const int N=64,W=256;Color32[] p=new Color32[W*W];for(int y=0;y<W;y++)for(int x=0;x<W;x++){int k=y/N*4+x/N;float u=(x%N+.5f)/N*2f-1f,v=(y%N+.5f)/N*2f-1f,edge=1f-Mathf.Sqrt(u*u+v*v),a=0f,g=.5f,s=2.2f;for(int o=0;o<4;o++){a+=g*Mathf.PerlinNoise(u*s+k*13.7f+50f,v*s+k*7.3f+50f);g*=.5f;s*=2f;}
    float al=Mathf.Clamp01(edge*1.7f+(a-.47f)*1.5f)*Mathf.Clamp01(edge*5f);byte c=(byte)(255f*Mathf.Clamp01(.78f+(a-.47f)*.8f+v*.1f));p[y*W+x]=new Color32(c,c,c,(byte)(al*255f));}
   Texture2D t=new Texture2D(W,W,TextureFormat.RGBA32,true){wrapMode=TextureWrapMode.Clamp};t.SetPixels32(p);t.Apply(true,true);return t;}
  static Texture2D Dot(int n){Texture2D t=new Texture2D(n,n,TextureFormat.RGBA32,false){wrapMode=TextureWrapMode.Clamp};for(int y=0;y<n;y++)for(int x=0;x<n;x++){float dx=(x+.5f)/n*2f-1f,dy=(y+.5f)/n*2f-1f,a=Mathf.Clamp01(1f-Mathf.Sqrt(dx*dx+dy*dy));t.SetPixel(x,y,new Color(1f,1f,1f,a*a));}t.Apply();return t;}
  static Texture2D Chip(int n){Texture2D t=new Texture2D(n,n,TextureFormat.RGBA32,false){filterMode=FilterMode.Point};for(int y=0;y<n;y++)for(int x=0;x<n;x++){bool edge=x==0||y==0||x==n-1||y==n-1||(x+y)%7==0;t.SetPixel(x,y,new Color(1f,1f,1f,edge?0f:1f));}t.Apply();return t;}
  static int Whole(float count){int n=(int)count;return UnityEngine.Random.value<count-n?n+1:n;}
  // (the numbers of the city's races were set for the pool steam: fewer puffs of ours do, and they start small)
  static void Emit(ParticleSystem ps,Vector3 at,Vector3 vel,float size,float life,Color c,float count,float spread=.12f){if((object)ps==(object)puffs){count*=.5f*FxQ.Rate*Mathf.Clamp01(1.4f-(at-eyeNow).magnitude/(FxQ.Far*1.4f));size*=1.35f;c.a*=.8f;}Throw(ps,at,vel,size,life,c,Whole(count),spread,false);}
  // Everything thrown goes through here: within the budget, no smoke in the camera's face, no number that isn't one.
  static void Throw(ParticleSystem ps,Vector3 at,Vector3 vel,float size,float life,Color c,int n,float spread,bool mine){if(ps==null||n<=0||!RmMath.Ok(at)||!RmMath.Ok(vel)||!RmMath.Ok(size))return;if((object)ps==(object)puffs){if((at-eyeNow).sqrMagnitude<2.6f)return;if(!lit){c.r*=shade;c.g*=shade;c.b*=shade;}}n=FxQ.Take(n,mine);
   for(int i=0;i<n;i++){ParticleSystem.EmitParams p=new ParticleSystem.EmitParams();p.position=at+UnityEngine.Random.insideUnitSphere*spread;p.velocity=vel;p.startSize=size*(.8f+.4f*UnityEngine.Random.value);p.startLifetime=life*(.8f+.4f*UnityEngine.Random.value);p.startColor=c;ps.Emit(p,1);}}
  // Street racers.
  static ushort[] Racers(){return Street.PublishedRacers;}
  static Vector3 Size(VehicleInfo info){return info!=null&&info.m_generatedInfo!=null?info.m_generatedInfo.m_size:new Vector3(1.8f,1.4f,4.4f);}
  static Color Neon(ushort car){return Color.HSVToRGB((car*.618034f)%1f,.9f,1f);}

  bool paused;
  void Update(){
   bool now=SimulationManager.instance.SimulationPaused;if(!now)Clock+=Time.deltaTime; /* (first of all: flashes die by it) */
   if(!ready||!Street.Active)return;Camera cam=Camera.main;if(cam==null)return;
   if(now!=paused){paused=now;foreach(ParticleSystem ps in systems)if(ps!=null){if(paused)ps.Pause(true);else ps.Play(true);}}
   eyeNow=cam.transform.position;if(Time.frameCount%30==0)Weather();if(!RacerMode.On)CarPorts.Step(PlayerDrive.Car==0,Time.deltaTime);if(Time.frameCount%15==0)Colours();
   // body kits every frame, paused or not (v11: they vanished while the game was paused - everything below stops then)
   {Vector3 eye0=cam.transform.position;VehicleManager vm0=VehicleManager.instance;foreach(ushort car in Racers()){ref Vehicle v=ref vm0.m_vehicles.m_buffer[car];if(v.Info==null||(v.m_flags&Vehicle.Flags.Spawned)==0)continue;
     Vector3 pos;Quaternion rot;v.GetSmoothPosition(car,out pos,out rot);if((eye0-pos).sqrMagnitude>350f*350f)continue;if(!GarageDrive.On||car!=PlayerDrive.Car)RacerKits.Draw(car,ref v,pos,rot); /* (v22: the player's own build wears its own parts: CarSkin) */if(jetErrors<4)try{if(marked[car]!=0&&!RacerMode.On)Tag(car,pos,rot,Size(v.Info).y,eye0);Jets(car,v.Info,pos,rot,cam.transform.rotation,(eye0-pos).sqrMagnitude);}catch(Exception ex){if(jetErrors++<4)Debug.LogWarning("[StreetRacing] Flames: "+ex);}}}
   RacerKits.Loosed(paused?0f:Time.deltaTime); // v17: the parts that have come off - flying, or lying on the road (drawn while paused too)
   if(paused)return;
   // v16: a kit part torn off a crushed end goes in a burst of bits where it was (RacerKits.Shed), carried on with the car a little
   if(RacerKits.Shed.Count>0){foreach(KeyValuePair<Vector3,Vector3> part in RacerKits.Shed)for(int i=0;i<12;i++)Emit(debris,part.Key,part.Value*.6f+(UnityEngine.Random.onUnitSphere+Vector3.up*.8f).normalized*(1.5f+3f*UnityEngine.Random.value),.12f+.12f*UnityEngine.Random.value,1.4f,new Color(.2f,.2f,.22f,1f),1f,.3f);RacerKits.Shed.Clear();}
   Vector3 eye=cam.transform.position;float rate=Mathf.Clamp(Time.deltaTime*60f,.2f,3f),t=Clock;VehicleManager vm=VehicleManager.instance;nearest.Clear();
   foreach(ushort car in Racers()){ref Vehicle v=ref vm.m_vehicles.m_buffer[car];if(v.Info==null||(v.m_flags&Vehicle.Flags.Spawned)==0)continue;
    Vector3 pos;Quaternion rot;v.GetSmoothPosition(car,out pos,out rot);float d2=(eye-pos).sqrMagnitude;if(d2>350f*350f)continue;nearest.Add(new KeyValuePair<float,ushort>(d2,car));
    Vector3 size=Size(v.Info),fw=rot*Vector3.forward,rt=rot*Vector3.right,up=rot*Vector3.up,vel=v.GetLastFrameVelocity()/CarPhysics.StepSeconds;float half=size.z*.5f,w=size.x*.5f,h=size.y;
    // nitro: a breath of smoke behind the flames (those are drawn on the car: Jets)
    if(Street.FxNitro[car]&&UnityEngine.Random.value<.5f){LampSpots s=Pipes(car,v.Info);if(!s.Electric)Emit(smoke,pos+rot*s.Pipe[Time.frameCount%s.Pipe.Length]-fw*.6f,vel*.5f+up*.3f,.3f,.5f,new Color(.75f,.8f,.9f,.16f),.3f*rate);}
    // road spray in the rain
    if(RaceDriver.Wet>.2f&&vel.sqrMagnitude>100f)for(int side=-1;side<=1;side+=2)Emit(smoke,pos-fw*(half-.6f)+rt*(side*(w-.2f))+up*.15f,vel*.3f+up*.8f-fw*2f,.7f,.6f,new Color(.82f,.84f,.88f,.35f),RaceDriver.Wet*Mathf.Clamp01(vel.magnitude/30f)*1.5f*rate,.3f);
    // dirt (v12 rally): dust off the wheels the whole time it's on a dirt road - thicker the faster and the more it
    // slides - and no tyre smoke or rubber there; back on tarmac the dust stops
    bool dirt=Street.FxDirt[car];float slip=Math.Abs(Street.FxSlip[car]);
    if(dirt){float speed=vel.magnitude;for(int side=-1;side<=1;side+=2){Vector3 wh=pos-fw*(half-.6f)+rt*(side*(w-.1f))+up*.2f;
      Emit(smoke,wh,vel*.15f+up*(.5f+.8f*UnityEngine.Random.value)+rt*(side*(.4f+UnityEngine.Random.value)),1.7f+slip*.04f,2.4f,new Color(.58f,.47f,.33f,.6f),(.5f+speed/14f+slip*.06f)*rate,.4f);
      if(slip>10f)Emit(debris,wh,vel*.3f+up*2.2f+rt*(side*1.5f),.09f,.7f,new Color(.42f,.34f,.24f,1f),slip*.03f*rate,.2f);}}
    // tyre smoke: drifting, spinning, locked or a burnout - more the harder it slides
    bool tyres=Street.FxSmoke[car]&&!dirt;Color puff=SmokeColour(car);
    if(tyres)for(int side=-1;side<=1;side+=2){Vector3 wh=pos-fw*(half-.75f)+rt*(side*(w-.15f))+up*.25f;
     Emit(smoke,wh,vel*.25f+up*(.6f+.6f*UnityEngine.Random.value)+rt*(side*UnityEngine.Random.value*1.2f),1.5f+slip*.03f,1.8f,puff,(1.2f+slip*.05f)*rate,.3f);}
    if(Skids&&!dirt&&(tyres||slip>8f||RaceMud.Drops(car))&&vel.sqrMagnitude>4f)for(int side=-1;side<=1;side+=2)Skid(car*2+(side>0?1:0),pos-fw*(half-.75f)+rt*(side*(w-.2f)),up,.13f,Mathf.Clamp01(.45f+slip*.03f));
    // a hurt engine: wisps, then thick black smoke (the fire itself is the game's, in LateUpdate)
    float dmg=Street.FxDamage[car];if(dmg>=.3f){Vector3 bonnet=pos+fw*(half*.55f)+up*(h*.8f);bool heavy=dmg>=.6f;
     Emit(smoke,bonnet,vel*.55f+up*(1f+UnityEngine.Random.value),heavy?1.5f:.8f,heavy?2.8f:1.8f,heavy?new Color(.16f,.16f,.17f,.9f):new Color(.6f,.6f,.62f,.5f),(heavy?2.4f:.8f)*rate,.4f);}}
   // racers' wrecks smoke for a while (with Traffic Incidents installed, it does)
   if(!incidents){uint frame=SimulationManager.instance.m_currentFrameIndex;for(int i=0;i<Street.BurnCar.Length;i++){ushort car=Street.BurnCar[i];if(car==0||Street.BurnUntil[i]<frame)continue;ref Vehicle v=ref vm.m_vehicles.m_buffer[car];
     if(v.Info==null||v.Info!=Street.BurnInfo[i]||(v.m_flags&Vehicle.Flags.Spawned)==0)continue;Vector3 pos;Quaternion rot;v.GetSmoothPosition(car,out pos,out rot);if((eye-pos).sqrMagnitude>350f*350f)continue;
     Emit(smoke,pos+Vector3.up*Size(v.Info).y,Vector3.up*(1.2f+UnityEngine.Random.value),1.8f,3.5f,new Color(.14f,.14f,.15f,.9f),2.5f*rate,.8f);}}
   try{Dents(eye,rate,vm);}catch(Exception ex){if(dentErrors++<3)Debug.LogWarning("[StreetRacing] Dent effects: "+ex.Message);}
   StartLine(eye,rate,t);Events(eye);FadeSkids(t);Glow(eye,t);Fireworks(eye);Flashes(t);Poles(eye);Trail();}
  // Twice a second: how wet the roads are, how dark it is, and whether the player has changed how much is drawn.
  int puffMost=-1;void Weather(){try{Snow=LoadingManager.instance.m_loadedEnvironment=="Winter";WeatherManager m=WeatherManager.instance;float w=Snow?0f:Mathf.Clamp01(Mathf.Max(m.m_currentRain,m.m_groundWetness*.7f));Wet=RmMath.Ok(w)?w:0f;shade=Mathf.Lerp(.22f,1f,FxShaders.Day);if(puffMost!=FxQ.Puffs&&smoke!=null){puffMost=FxQ.Puffs;ParticleSystem.MainModule k=smoke.main;k.maxParticles=puffMost;}}catch(Exception){}}
  // v20 fire out of a racer's exhausts - nitro, or a pop - and front brakes that glow, drawn on the car where it is seen,
  // paused or not. (Particles thrown from a car at 60 m/s are always a car's length out.)
  // v21 whose fire is whose: every racer's nitro has a colour of its own, always the same one (by who drives, not by the car).
  // And over each car in a race an arrow head in the racer's colour, the leader's gold. Looked up four times a second.
  public static readonly Color[] NitroColours={new Color(.4f,.62f,1f),new Color(.72f,.4f,1f),new Color(.35f,1f,.5f),new Color(1f,.42f,.75f),new Color(.3f,.95f,1f),new Color(1f,.5f,.25f),new Color(1f,.9f,.4f),new Color(1f,.3f,.3f)};
  public static Color NitroOn(ushort car){return NitroColours[Me!=null?Me.nitroOf[car]:0];} // (for whoever lights the road under it)
  public static int NitroOf(uint key){return (int)((key*2654435761u>>13)%(uint)NitroColours.Length);}
  readonly byte[] nitroOf=new byte[65536],marked=new byte[65536];readonly Color32[] tags=new Color32[65536];readonly List<ushort> marks=new List<ushort>(); // marked: 1 the leader, 2 anybody else in a race
  static readonly Color Leader=new Color(1f,.83f,.28f);
  void Colours(){foreach(ushort car in Racers()){Profile p=League.ProfileOf(car);nitroOf[car]=(byte)NitroOf(p!=null?p.Key:car);}
   for(int i=0;i<marks.Count;i++)marked[marks[i]]=0;marks.Clear();if(!RacerMode.CityMarks||RacerMode.On)return;Standing[] all=Street.Standings;for(int i=0;i<all.Length;i++){Standing s=all[i];if(s.Finished||s.Car==0)continue;marks.Add(s.Car);marked[s.Car]=(byte)(s.Place==1?1:2);Profile p=League.ProfileOf(s.Car);tags[s.Car]=Street.PaintOn[s.Car]?Bright(Street.Paint[s.Car]):p!=null?League.Colour(p):Color.white;}}
  // (a dark car's colour would not show against the road)
  internal static Color Bright(Color c){float h,s,v;Color.RGBToHSV(c,out h,out s,out v);return Color.HSVToRGB(h,s,Mathf.Max(v,.75f));}
  // The arrow head over a car: it points down at it, turns slowly, and grows a little with the distance so that it can be found.
  void Tag(ushort car,Vector3 pos,Quaternion rot,float high,Vector3 eye){float far=(eye-pos).magnitude;if(far>340f)return;bool first=marked[car]==1;float size=Mathf.Clamp(far*.012f,.55f,2.6f)*(first?1.25f:1f),bob=FxQ.Calm?0f:.12f*Mathf.Sin(Clock*3f+car);
   Quaternion q=RmMath.Axis(Vector3.up,Mathf.Repeat(Clock*(FxQ.Calm?.3f:1.1f)+car,Mathf.PI*2f))*RmMath.Axis(Vector3.right,Mathf.PI*.5f);FxDraw.Put(FxDraw.Chevron,FxDraw.Cover,pos+Vector3.up*(high+.9f+size+bob),q,new Vector3(size*.8f,size*1.6f,size),first?Leader:(Color)tags[car],Mathf.Lerp(FxTune.GateNight,FxTune.GateDay,FxShaders.Day),Mathf.Clamp01((345f-far)/40f)*.95f);}
  static readonly float[] jet=new float[65536],burned=new float[65536];readonly Vector3[] tips=new Vector3[4];
  int jetErrors;readonly Dictionary<ushort,float> pops=new Dictionary<ushort,float>();const float PopTime=.1f;
  void Pop(ushort car){pops[car]=Clock+PopTime;}
  // The pipes the model has, or those the player had put on in the garage.
  static LampSpots Pipes(ushort car,VehicleInfo v){LampSpots s=CarPorts.Of(v);RmBuild b=car==PlayerDrive.Car?GarageDrive.For(car,v):null;return b!=null?RacerKits.Piped(v,s,b.Look):s;}
  void Jets(ushort car,VehicleInfo info,Vector3 pos,Quaternion rot,Quaternion view,float far){bool nitro=Street.FxNitro[car];float until=0f,pop=0f;if(pops.Count>0&&pops.TryGetValue(car,out until)){pop=(until-Clock)/PopTime;if(!(pop>0f)||pop>1.01f){pops.Remove(car);pop=0f;}}
   Vector3 size=Size(info),fw=rot*Vector3.forward,rt=rot*Vector3.right,up=rot*Vector3.up;float half=size.z*.5f,w=size.x*.5f;
   // v22: how hard it burns swells and dies in a moment; out of the pipes the model has, or the kit's
   float level=jet[car];if(!paused&&(nitro||level>0f))jet[car]=level=Mathf.MoveTowards(level,nitro?1f:0f,Time.deltaTime*(nitro?6f:5f));if(level>0f)burned[car]+=paused?0f:Time.deltaTime;else burned[car]=0f;
   if((level>0f||pop>0f)&&RacerMode.FlameSize>0){LampSpots s=Pipes(car,info);if(!s.Electric){float d=Mathf.Sqrt(far),grow=JetForm.Far(d);int n=RacerKits.Tips(car,info,tips),most=d>70f?2:4;bool kit=n>0;if(!kit)n=s.Pipe.Length;Color own=level>0f?NitroColours[nitroOf[car]]:new Color(1f,.55f,.2f);for(int i=0;i<n&&i<most;i++){Vector3 at=kit?tips[i]:s.Pipe[i];if(!kit&&Crumple.On)at+=Crumple.Shift(car,(ushort)info.m_prefabDataIndex,at);JetForm j=level>0f?JetForm.Nitro(level,kit?.09f:s.Bore,n,burned[car],Clock,car*.7f+i*2.9f,FxQ.Calm):JetForm.Pop(pop,s.Bore,(car+(int)(until*7f))%3==0,FxQ.Calm);if(j.Long>0f)FxDraw.Jet(pos+rot*at,rot,view,j,own,grow,level>0f&&d<120f);}}}
   float brake=Street.FxBrake[car];if(brake>.6f&&far<120f*120f&&FxQ.Level>1)for(int side=-1;side<=1;side+=2)FxDraw.Halo(pos+fw*(half-.85f)+rt*(side*(w+.02f))+up*.3f,view,.42f,new Color(1f,.42f,.1f),FxTune.HaloGlow,Mathf.Clamp01((brake-.5f)*1.2f)*.6f);}
  // ---- v17 what a crushed car shows besides its shape - any car with dents, near the camera: racers, police units, the
  // city's cars, wrecks. Glass: a burst of pale chips off a door or the roof the moment it is seen pushed in
  // (Crumple.Glass, 16 bursts waiting at most). Steam: white, out of a nose folded 20 cm or more, the more the further
  // it has folded. Sparks: a trickle from under a nose or tail folded 28 cm, dragging on the road at speed. The 14
  // such cars first on the list, within 250 m: some 150 smoke particles and a dozen sparks each at the most.
  // v17 a wreck sliding along on its roof or its side: a burst of sparks where it rubs, each time one is seen
  // (Crumple.Scraped: 3 to 10 sparks a burst, 32 bursts waiting at most), left behind as it slides on.
  int dentErrors;
  // (a burst's point and direction are on the car's model, and GetSmoothPosition has already turned a trailer coupled
  // back to front round: no flip here)
  void Dents(Vector3 eye,float rate,VehicleManager vm){
   List<Crumple.Burst> bursts=Crumple.Glass;if(bursts.Count>0){foreach(Crumple.Burst g in bursts){ref Vehicle v=ref vm.m_vehicles.m_buffer[g.Car];if(v.Info==null||(v.m_flags&Vehicle.Flags.Spawned)==0)continue;
     Vector3 pos;Quaternion rot;v.GetSmoothPosition(g.Car,out pos,out rot);if((eye-pos).sqrMagnitude>300f*300f)continue;Vector3 size=Size(v.Info),at=g.At,vel=v.GetLastFrameVelocity()/CarPhysics.StepSeconds,away=rot*-g.In;
     at.y=Mathf.Clamp(at.y,size.y*.65f,size.y); /* (the windows are over the door the knock landed on) */Vector3 from=pos+rot*at;
     for(int i=0;i<g.Count;i++)Emit(glass,from,vel*.5f+(away*1.2f+Vector3.up*.6f+UnityEngine.Random.onUnitSphere).normalized*(1.5f+3f*UnityEngine.Random.value),.05f+.05f*UnityEngine.Random.value,1.2f,new Color(.8f,.9f,1f,.9f),1f,.3f);}
    bursts.Clear();}
   bursts=Crumple.Scraped;if(bursts.Count>0){foreach(Crumple.Burst g in bursts){ref Vehicle v=ref vm.m_vehicles.m_buffer[g.Car];if(v.Info==null||(v.m_flags&Vehicle.Flags.Spawned)==0)continue;
     Vector3 pos;Quaternion rot;v.GetSmoothPosition(g.Car,out pos,out rot);if((eye-pos).sqrMagnitude>300f*300f)continue;Vector3 from=pos+rot*g.At,vel=v.GetLastFrameVelocity()/CarPhysics.StepSeconds;
     for(int i=0;i<g.Count;i++)Emit(sparks,from,vel*.4f+(Vector3.up*.7f+UnityEngine.Random.onUnitSphere).normalized*(1f+2.5f*UnityEngine.Random.value),.06f,.3f,new Color(1f,.9f,.6f,1f),1f,.15f);}
    bursts.Clear();}
   Crumple.Crushed(crushed);int shown=0;
   foreach(ushort car in crushed){ref Vehicle v=ref vm.m_vehicles.m_buffer[car];if(v.Info==null||(v.m_flags&Vehicle.Flags.Spawned)==0)continue;Vector3 pos;Quaternion rot;v.GetSmoothPosition(car,out pos,out rot);if((eye-pos).sqrMagnitude>250f*250f)continue;if(++shown>14)break;
    Vector3 size=Size(v.Info),fw=rot*Vector3.forward,rt=rot*Vector3.right,up=rot*Vector3.up,vel=v.GetLastFrameVelocity()/CarPhysics.StepSeconds;float half=size.z*.5f,nose=Crumple.Level(car,0),tail=Crumple.Level(car,1),speed=vel.magnitude,steam=CrumpleRules.Steam(nose);
    if(steam>0f&&v.m_leadingVehicle==0)/* (a trailer has no radiator) */Emit(smoke,pos+fw*(half*.85f-nose)+up*(size.y*.5f),vel*.5f+Vector3.up*(1.4f+UnityEngine.Random.value)+fw*.3f,.6f+.6f*steam,1.5f,new Color(.93f,.94f,.96f,.4f),(.4f+1.2f*steam)*rate,.25f);
    for(int end=0;end<2;end++){float fold=end==0?nose:tail,drag=CrumpleRules.Drag(fold,speed);if(drag<=0f)continue; /* (under the end, where it is now; on its roof, the roof's side of it) */
     Emit(sparks,pos+fw*((end==0?1f:-1f)*(half*.9f-fold))+rt*((UnityEngine.Random.value-.5f)*size.x*.7f)+up*(up.y>=0f?.08f:size.y-.08f),vel*.6f+Vector3.up*(.5f+UnityEngine.Random.value)+UnityEngine.Random.insideUnitSphere*1.5f,.06f,.3f,new Color(1f,.9f,.6f,1f),1.2f*drag*rate,.1f);}}}
  // Tyre smoke: white, or tinted with the racer's colours.
  static Color SmokeColour(ushort car){if(!ColorSmoke||!Street.PaintOn[car])return new Color(.93f,.93f,.95f,.75f);Color p=Street.Paint[car];return new Color(Mathf.Lerp(.93f,p.r,.5f),Mathf.Lerp(.93f,p.g,.5f),Mathf.Lerp(.95f,p.b,.5f),.75f);}
  // ---- headlight flashes to pass, speed camera flashes: a pooled light each, on and off ----
  void Blink(Vector3 at,ushort car,bool twice){Flash f=null;foreach(Flash x in flashes)if(x.Start<0f){f=x;break;}
   if(f==null){if(flashes.Count>=12)return;GameObject g=new GameObject("Street Racing flash");Light l=g.AddComponent<Light>();l.type=LightType.Point;l.shadows=LightShadows.None;l.color=Color.white;l.enabled=false;f=new Flash{L=l};flashes.Add(f);}
   f.Car=car;f.Start=Clock;f.Double=twice;f.At=at;f.L.range=twice?24f:32f;f.L.intensity=(twice?7f:9f)*(FxQ.Calm?.35f:1f);}
  void Flashes(float t){VehicleManager vm=VehicleManager.instance;foreach(Flash f in flashes){if(f.Start<0f)continue;float age=t-f.Start;bool on=f.Double?age<.12f||age>.24f&&age<.36f:age<.15f;if(age>.4f){f.Start=-1f;f.L.enabled=false;continue;}
    Vector3 at=f.At;if(f.Car!=0&&f.Double){ref Vehicle v=ref vm.m_vehicles.m_buffer[f.Car];if(v.Info!=null&&(v.m_flags&Vehicle.Flags.Spawned)!=0){Vector3 pos;Quaternion rot;v.GetSmoothPosition(f.Car,out pos,out rot);LampSpots s=CarPorts.Of(v.Info);at=pos+rot*s.HeadMid+rot*Vector3.forward*1.2f;Camera cam=Camera.main;if(on&&cam!=null)for(int i=0;i<s.Head.Length;i++)FxDraw.Halo(pos+rot*(s.Head[i]+new Vector3(0f,0f,.05f)),cam.transform.rotation,s.HeadWide*2.4f,Color.white,FxTune.HaloGlow,(FxQ.Calm?.35f:.8f)*Mathf.Clamp01(Vector3.Dot(rot*Vector3.forward,(cam.transform.position-pos).normalized)*1.5f));}}
    f.L.transform.position=at;f.L.enabled=on;}}
  // ---- the speed cameras: a grey pole with a yellow box, beside each race's fastest straight ----
  void Poles(Vector3 eye){Vector3[] at=Street.Cameras,face=Street.CameraFaces;int want=Math.Min(at.Length,face.Length);
   while(poles.Count<want){GameObject root=new GameObject("Street Racing speed camera");GameObject pole=GameObject.CreatePrimitive(PrimitiveType.Cylinder);Strip(pole);pole.transform.SetParent(root.transform,false);pole.transform.localPosition=new Vector3(0f,2f,0f);pole.transform.localScale=new Vector3(.18f,2f,.18f);pole.GetComponent<Renderer>().sharedMaterial=poleMat;
    GameObject box=GameObject.CreatePrimitive(PrimitiveType.Cube);Strip(box);box.transform.SetParent(root.transform,false);box.transform.localPosition=new Vector3(0f,4.2f,.15f);box.transform.localScale=new Vector3(.55f,.5f,.8f);box.GetComponent<Renderer>().sharedMaterial=camMat;poles.Add(root);}
   while(poles.Count>want){Destroy(poles[poles.Count-1]);poles.RemoveAt(poles.Count-1);}
   for(int i=0;i<want;i++){GameObject g=poles[i];bool near=(eye-at[i]).sqrMagnitude<700f*700f;if(g.activeSelf!=near)g.SetActive(near);if(!near)continue;Vector3 p=at[i];p.y=Ground(p);g.transform.position=p;Vector3 f=face[i];f.y=0f;if(f.sqrMagnitude>.01f)g.transform.rotation=Quaternion.LookRotation(f);}}
  static float Ground(Vector3 p){try{return CityDrama.PedestrianRoutes.Ground(p,p.y);}catch(Exception){return p.y;}}
  static void Strip(GameObject g){Collider c=g.GetComponent<Collider>();if(c!=null)Destroy(c);Renderer r=g.GetComponent<Renderer>();if(r!=null){r.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;r.receiveShadows=false;}}
  // ---- light trails: red streaks off the tail lights of the car the camera follows, at night ----
  void Trail(){ushort car=ActionCamera.Following;bool want=Trails&&car!=0&&SimulationManager.instance.m_isNightTime&&(RaceEngine.Drives(car)||Street.IsRacer(car));
   if(!want||car!=trailCar){if(trailL!=null){Destroy(trailL);Destroy(trailR);trailL=trailR=null;}trailCar=0;if(!want)return;}
   ref Vehicle v=ref VehicleManager.instance.m_vehicles.m_buffer[car];if(v.Info==null||(v.m_flags&Vehicle.Flags.Spawned)==0)return;
   if(trailL==null){trailL=MakeTrail();trailR=MakeTrail();trailCar=car;}
   Vector3 pos;Quaternion rot;v.GetSmoothPosition(car,out pos,out rot);LampSpots s=CarPorts.Of(v.Info);
   trailL.transform.position=pos+rot*s.Tail[0];trailR.transform.position=pos+rot*s.Tail[s.Tail.Length-1];}
  GameObject MakeTrail(){GameObject g=new GameObject("Street Racing light trail");TrailRenderer tr=g.AddComponent<TrailRenderer>();tr.time=.7f;tr.startWidth=.22f;tr.endWidth=.02f;tr.minVertexDistance=.25f;tr.autodestruct=false;
   tr.startColor=new Color(1f,.08f,.04f,.8f);tr.endColor=new Color(.6f,.02f,.01f,0f);tr.sharedMaterial=trailMat;tr.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;tr.receiveShadows=false;return g;}
  // ---- fireworks over the winner ----
  void Fireworks(Vector3 eye){int head=RaceNews.Head;if(head-newsSeen>60)newsSeen=head-60;VehicleManager vm=VehicleManager.instance;
   for(;newsSeen<head;newsSeen++){NewsItem n=RaceNews.Get(newsSeen);if(!Celebrate||n.Kind!=NewsKind.Win||n.Car==0)continue;ref Vehicle v=ref vm.m_vehicles.m_buffer[n.Car];if(v.Info==null||(v.m_flags&Vehicle.Flags.Spawned)==0)continue;
    Vector3 pos;Quaternion rot;v.GetSmoothPosition(n.Car,out pos,out rot);if((eye-pos).sqrMagnitude>700f*700f)continue;
    // confetti over the podium
    Confetti(pos,140);
    for(int i=0;i<3;i++)rockets.Add(new Rocket{Pos=pos+Vector3.up*2f+UnityEngine.Random.insideUnitSphere*3f,Vel=Vector3.up*(22f+6f*UnityEngine.Random.value)+UnityEngine.Random.insideUnitSphere*3f,Fuse=1.1f+.5f*UnityEngine.Random.value+i*.35f,Colour=Color.HSVToRGB(UnityEngine.Random.value,.8f,1f)});}
   float dt=Math.Min(Time.deltaTime,.05f);for(int i=rockets.Count-1;i>=0;i--){Rocket r=rockets[i];if(r.Wait>0f){r.Wait-=dt;continue;}r.Vel+=Vector3.down*4f*dt;r.Pos+=r.Vel*dt;r.Fuse-=dt;Throw(fireworks,r.Pos,r.Vel*.15f+UnityEngine.Random.insideUnitSphere,.32f,.5f,new Color(1f,.8f,.5f,.8f),1,.05f,true);
    if(r.Fuse<=0f){int n=(int)(96f*Mathf.Min(1.2f,Mathf.Max(.5f,FxQ.Rate)));for(int k=0;k<n;k++){bool heart=k%4==0;Throw(fireworks,r.Pos,UnityEngine.Random.onUnitSphere*(heart?5f:10f+3f*UnityEngine.Random.value),heart?.4f:.6f,1.3f+.7f*UnityEngine.Random.value,heart?Color.Lerp(r.Colour,Color.white,.7f):r.Colour,1,.1f,true);}Throw(glow,r.Pos,Vector3.zero,9f,.22f,new Color(r.Colour.r,r.Colour.g,r.Colour.b,FxQ.Calm?.1f:.35f),1,0f,true);RmLights.Flash(r.Pos,Color.Lerp(r.Colour,Color.white,.3f),FxTune.FlashPower,70f,.5f);rockets.RemoveAt(i);}}}

  // ---- the start line: burnouts, anti-lag pops and nitro purges while the flare is up ----
  void StartLine(Vector3 eye,float rate,float t){VehicleManager vm=VehicleManager.instance;
   // a burnout contest between heats: two parked cars, rear tyres lit up, the smoke in their colours
   foreach(MeetView m in Meetups.Published){if(m.Burnout==null||(eye-m.Spot).sqrMagnitude>400f*400f)continue;
    foreach(ushort car in m.Burnout){ref Vehicle v=ref vm.m_vehicles.m_buffer[car];if(v.Info==null||(v.m_flags&Vehicle.Flags.Spawned)==0)continue;Vector3 pos;Quaternion rot;v.GetSmoothPosition(car,out pos,out rot);Vector3 size=Size(v.Info),fw=rot*Vector3.forward,rt=rot*Vector3.right,up=rot*Vector3.up;
     for(int side=-1;side<=1;side+=2)Emit(smoke,pos-fw*(size.z*.5f-.75f)+rt*(side*(size.x*.5f-.15f))+up*.25f,up*(1f+UnityEngine.Random.value)-fw*3f+rt*(side*UnityEngine.Random.value*1.5f),2f,2.4f,new Color(.95f,.95f,.97f,.8f),2.2f*rate,.35f);
     if(UnityEngine.Random.value<.05f*rate)Pop(car);}}
   foreach(MeetView m in Meetups.Published){if(m.Grid==null||(m.Phase!=MeetPhase.Lineup&&m.Phase!=MeetPhase.Countdown)||(eye-m.Spot).sqrMagnitude>400f*400f)continue;
    for(int i=0;i<m.Grid.Length;i++){ushort car=m.Grid[i];ref Vehicle v=ref vm.m_vehicles.m_buffer[car];if(v.Info==null||(v.m_flags&Vehicle.Flags.Spawned)==0)continue;
     Vector3 pos;Quaternion rot;v.GetSmoothPosition(car,out pos,out rot);Vector3 size=Size(v.Info),fw=rot*Vector3.forward,rt=rot*Vector3.right,up=rot*Vector3.up;float half=size.z*.5f,w=size.x*.5f,phase=Mathf.Repeat(t*.7f+car*.37f,1f);
     bool countdown=m.Phase==MeetPhase.Countdown;
     // burnout: the rear tyres light up (a car at a time while lining up, all of them in the countdown)
     if(countdown||phase<.35f)for(int side=-1;side<=1;side+=2)Emit(smoke,pos-fw*(half-.75f)+rt*(side*(w-.15f))+up*.25f,up*(.8f+UnityEngine.Random.value)-fw*2f+rt*(side*UnityEngine.Random.value),1.6f,2f,new Color(.94f,.94f,.96f,.7f),1.4f*rate,.3f);
     // anti-lag: pops of flame from the exhausts, now and then
     if(countdown&&UnityEngine.Random.value<.06f*rate)Pop(car);
     // nitro purge: a white jet up from the front, a blip each
     if(phase>.6f&&phase<.66f)Emit(smoke,pos+fw*(half-.4f)+up*(size.y*.6f),up*6f+fw*1.5f,.5f,.8f,new Color(1f,1f,1f,.8f),3f*rate,.1f);}}}

  // ---- contact effects from the engine, once the picture catches up with them ----
  void Events(Vector3 eye){uint frame=SimulationManager.instance.m_referenceFrameIndex; /* (the clock the game draws vehicles by) */int head=FxEvents.Head;if(head-seen>250)seen=head-250;VehicleManager vm=VehicleManager.instance;
   for(;seen<head;seen++){FxEvents.Item e=FxEvents.Get(seen);int age=(int)(frame-e.Frame);if(age<(int)CrumpleRules.Behind&&age>-64)break; // the game shows cars 32 frames behind the engine (v17: the one delay the dents wait too); a clock that has jumped - another city - lets the old ones through
    if((e.Pos-eye).sqrMagnitude>300f*300f)continue;
    switch(e.Kind){
     case FxEvents.Sparks:{int n=(int)Mathf.Clamp(e.Power*3f,4f,40f);for(int i=0;i<n;i++){Vector3 dir=(UnityEngine.Random.onUnitSphere+e.Dir*.6f+Vector3.up*.5f).normalized;Emit(sparks,e.Pos,dir*(2f+e.Power*(.4f+.6f*UnityEngine.Random.value)),.055f,.3f+.35f*UnityEngine.Random.value,Color.white,1f,.2f);}Throw(glow,e.Pos,Vector3.zero,.5f+Mathf.Min(e.Power,20f)*.045f,.09f,new Color(1f,.8f,.5f,FxQ.Calm?.25f:.8f),1,0f,false);if(e.Power>5f)RmLights.Flash(e.Pos+Vector3.up*.4f,new Color(1f,.75f,.4f),FxTune.FlashPower*Mathf.Clamp01(e.Power/20f),FxTune.FlashRange,.09f);break;}
     case FxEvents.Debris:{int n=(int)Mathf.Clamp(e.Power*1.5f,6f,30f);for(int i=0;i<n;i++){Vector3 dir=(UnityEngine.Random.onUnitSphere+Vector3.up*.8f+e.Dir*.4f).normalized;Emit(debris,e.Pos,dir*(2f+e.Power*.5f*UnityEngine.Random.value),.12f+.12f*UnityEngine.Random.value,1.4f,new Color(.25f,.25f,.27f,1f),1f,.3f);}
      Emit(smoke,e.Pos,Vector3.up,1.5f,1.6f,new Color(.55f,.52f,.48f,.6f),6f,.8f);break;}
     case FxEvents.FlashPass:Blink(e.Pos,e.Car,true);break;
     case FxEvents.CameraFlash:{Blink(e.Pos,0,false);for(int i=0;i<12;i++)Emit(sparks,e.Pos,UnityEngine.Random.onUnitSphere*2f,.12f,.2f,new Color(1f,1f,1f,1f),1f,.1f);Throw(glow,e.Pos,Vector3.zero,2.4f,.16f,new Color(1f,1f,1f,FxQ.Calm?.15f:.7f),1,0f,false);break;}
     case FxEvents.Shockwave:{Vector3 fw=-e.Dir;fw.y=0f;if(fw.sqrMagnitude<.01f)fw=Vector3.forward;fw.Normalize();Vector3 a=Vector3.Cross(fw,Vector3.up).normalized,b=Vector3.up;
      for(int i=0;i<28;i++){float ang=i/28f*Mathf.PI*2f;Vector3 dir=a*Mathf.Cos(ang)+b*Mathf.Sin(ang)*.6f;Emit(glow,e.Pos,dir*7f-fw*3f,.5f,.22f,new Color(.45f,.65f,1f,.8f),1f,.05f);Emit(smoke,e.Pos,dir*4f-fw*2f,.7f,.7f,new Color(.85f,.9f,1f,.45f),1f,.1f);}break;}
     case FxEvents.Backfire:{ushort car=e.Car;ref Vehicle v=ref vm.m_vehicles.m_buffer[car];if(v.Info==null||(v.m_flags&Vehicle.Flags.Spawned)==0)break;Vector3 pos;Quaternion rot;v.GetSmoothPosition(car,out pos,out rot);Pop(car);RmLights.Flash(pos-rot*Vector3.forward*(Size(v.Info).z*.5f+.3f)+Vector3.up*.4f,new Color(1f,.55f,.2f),FxTune.FlashPower*.7f,6f,.1f);break;}}}}

  // ---- skid marks: dark strips behind sliding tyres, fading over 45 s ---- (v20: in pieces of 128, of which only those
  // that changed go to the graphics card and only those in view are drawn; soft edges; each strip starts where the last
  // one ended, across the way the tyre slid: a car going sideways leaves broad ones)
  const int Quads=128,Pieces=32;const float SkidLife=45f;
  sealed class Strip_ {internal Mesh M;internal readonly Vector3[] V=new Vector3[Quads*4];internal readonly Color32[] C=new Color32[Quads*4];internal readonly float[] Born=new float[Quads];internal readonly byte[] Dark=new byte[Quads];internal int N;internal bool Dirty;internal Bounds B;}
  struct Tyre {internal Vector3 At,L,R;internal int Seen;internal bool Edge;}
  readonly Strip_[] strips=new Strip_[Pieces];int strip,fading;float nextFade;Material skidMat;GameObject skidRoot;readonly Dictionary<int,Tyre> tyres=new Dictionary<int,Tyre>();readonly List<int> tyreGone=new List<int>();
  void MakeSkids(){Shader sh=Shader.Find("Sprites/Default");if(sh==null)return;const int n=32;Texture2D t=Keep(new Texture2D(n,n,TextureFormat.RGBA32,true){wrapMode=TextureWrapMode.Clamp});Color32[] p=new Color32[n*n];for(int y=0;y<n;y++)for(int x=0;x<n;x++){float u=Math.Abs((x+.5f)/n*2f-1f),a=Mathf.Clamp01((1f-u)*3.2f)*(.8f+.2f*Mathf.Cos(u*Mathf.PI*5f))*(.9f+.1f*Mathf.Sin(y*Mathf.PI*2f/8f));p[y*n+x]=new Color32(255,255,255,(byte)(255f*Mathf.Clamp01(a)));}t.SetPixels32(p);t.Apply(true,true);
   skidMat=Keep(new Material(sh){color=Color.white,mainTexture=t});skidMat.renderQueue=2900; /* (under the smoke, whichever is nearer) */skidRoot=new GameObject("Street Racing skid marks");}
  Strip_ NewStrip(){Strip_ s=new Strip_();Mesh m=Keep(new Mesh{name="Street Racing skid marks"});Vector2[] uv=new Vector2[Quads*4];int[] tri=new int[Quads*6];for(int q=0;q<Quads;q++){int v=q*4,i=q*6;uv[v]=new Vector2(0f,0f);uv[v+1]=new Vector2(1f,0f);uv[v+2]=new Vector2(0f,1f);uv[v+3]=new Vector2(1f,1f);tri[i]=v;tri[i+1]=v+2;tri[i+2]=v+1;tri[i+3]=v+1;tri[i+4]=v+2;tri[i+5]=v+3;}
   m.MarkDynamic();m.vertices=s.V;m.uv=uv;m.colors32=s.C;m.triangles=tri;s.M=m;GameObject go=new GameObject("Marks");go.transform.SetParent(skidRoot.transform,false);go.AddComponent<MeshFilter>().sharedMesh=m;MeshRenderer r=go.AddComponent<MeshRenderer>();r.sharedMaterial=skidMat;r.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;r.receiveShadows=false;return s;}
  void Skid(int key,Vector3 at,Vector3 up,float width,float dark){if(skidRoot==null||!RmMath.Ok(at)||!RmMath.Ok(up))return;Tyre y;int frame=Time.frameCount;if(!tyres.TryGetValue(key,out y)){tyres[key]=new Tyre{At=at,Seen=frame};return;}
   Vector3 d=at-y.At;float d2=d.sqrMagnitude;y.Seen=frame;if(d2<(y.Edge?.3f:.09f)){tyres[key]=y;return;}Vector3 side=Vector3.Cross(up,d);float m=side.magnitude;if(d2>=16f||m<1e-4f){tyres[key]=new Tyre{At=at,Seen=frame};return;}
   side*=width/m;Vector3 lift=Vector3.up*.03f+up*.02f,l=at-side+lift,r=at+side+lift;Strip_ s=strips[strip];if(s==null)s=strips[strip]=NewStrip();if(s.N>=Quads){strip=(strip+1)%Pieces;s=strips[strip];if(s==null)s=strips[strip]=NewStrip();s.N=0;}
   if(!y.Edge){y.L=y.At-side+lift;y.R=y.At+side+lift;}
   if(s.N==0){for(int k=0;k<s.V.Length;k++){s.V[k]=y.L;s.C[k]=new Color32(18,18,18,0);}s.B=new Bounds(at,Vector3.one);} /* (what was in it is long faded; the rest waits as a point) */
   int q=s.N++,v=q*4;s.V[v]=y.L;s.V[v+1]=y.R;s.V[v+2]=l;s.V[v+3]=r;s.Born[q]=Clock;s.Dark[q]=(byte)Mathf.Lerp(70f,175f,dark);Color32 c=new Color32(18,18,18,s.Dark[q]);s.C[v]=s.C[v+1]=s.C[v+2]=s.C[v+3]=c;s.B.Encapsulate(y.L);s.B.Encapsulate(y.R);s.B.Encapsulate(l);s.B.Encapsulate(r);s.Dirty=true;
   y.At=at;y.L=l;y.R=r;y.Edge=true;tyres[key]=y;}
  void FadeSkids(float t){int frame=Time.frameCount;tyreGone.Clear();foreach(KeyValuePair<int,Tyre> p in tyres)if(frame-p.Value.Seen>2)tyreGone.Add(p.Key);foreach(int k in tyreGone)tyres.Remove(k); // a wheel that stopped sliding starts a new mark
   if(t>=nextFade||nextFade>t+1f){nextFade=t+.07f;fading=(fading+1)%Pieces;Strip_ s=strips[fading];if(s!=null)for(int q=0;q<s.N;q++){byte a=(byte)(s.Dark[q]*Mathf.Clamp01(1f-(t-s.Born[q])/SkidLife));int v=q*4;if(s.C[v].a==a)continue;Color32 c=new Color32(18,18,18,a);s.C[v]=s.C[v+1]=s.C[v+2]=s.C[v+3]=c;s.Dirty=true;}}
   foreach(Strip_ s in strips)if(s!=null&&s.Dirty){s.Dirty=false;s.M.vertices=s.V;s.M.colors32=s.C;Bounds b=s.B;b.Expand(1f);s.M.bounds=b;}}

  // ---- neon underglow: the ten racers nearest the camera, each its own colour ----
  readonly HashSet<ushort> glowing=new HashSet<ushort>();
  void Glow(Vector3 eye,float t){nearest.Sort((a,b)=>a.Key.CompareTo(b.Key));VehicleManager vm=VehicleManager.instance;HashSet<ushort> on=glowing;on.Clear();
   if(Underglow)for(int i=0;i<nearest.Count&&i<(FxQ.Level<1?4:10);i++){ushort car=nearest[i].Value;ref Vehicle v=ref vm.m_vehicles.m_buffer[car];Vector3 pos;Quaternion rot;v.GetSmoothPosition(car,out pos,out rot);
    Light l;if(!glows.TryGetValue(car,out l)){GameObject g=new GameObject("Street Racing underglow");l=g.AddComponent<Light>();l.type=LightType.Point;l.range=6f;l.shadows=LightShadows.None;glows[car]=l;}
    l.color=Street.PaintOn[car]?Street.Paint[car]:Neon(car);l.enabled=true;l.transform.position=pos+Vector3.up*.25f;l.intensity=2.2f+.4f*Mathf.Sin(t*3f+car);on.Add(car);}
   glowGone.Clear();foreach(KeyValuePair<ushort,Light> p in glows)if(!on.Contains(p.Key))glowGone.Add(p.Key);foreach(ushort id in glowGone){Destroy(glows[id].gameObject);glows.Remove(id);}}

  // ---- the game's fire on a burning engine (75% damage and worse) and on racers' wrecks ----
  void LateUpdate(){if(!ready||fire==null||!Street.Active||SimulationManager.instance.SimulationPaused)return;RenderManager.CameraInfo info=RenderManager.instance.CurrentCameraInfo;if(info==null)return;
   float delta=Math.Min(Time.deltaTime,.05f);VehicleManager vm=VehicleManager.instance;
   try{foreach(ushort car in Racers()){float dmg=Street.FxDamage[car];if(dmg<.75f)continue;ref Vehicle v=ref vm.m_vehicles.m_buffer[car];if(v.Info==null||(v.m_flags&Vehicle.Flags.Spawned)==0)continue;Burn(car,ref v,Mathf.Lerp(2f,5f,(dmg-.75f)/.25f),delta,info);}
    if(!incidents){uint frame=SimulationManager.instance.m_currentFrameIndex;for(int i=0;i<Street.BurnCar.Length;i++){ushort car=Street.BurnCar[i];if(car==0||!Street.BurnFire[i]||Street.BurnUntil[i]<frame)continue;ref Vehicle v=ref vm.m_vehicles.m_buffer[car];
      if(v.Info==null||v.Info!=Street.BurnInfo[i]||(v.m_flags&Vehicle.Flags.Spawned)==0)continue;Burn(car,ref v,8f,delta,info);}}}
   catch(Exception ex){Debug.LogWarning("[StreetRacing] Fire effect off: "+ex.Message);fire=null;}}
  // As Traffic Incidents burns a wrecked car: the game's fire over the car's own mesh.
  void Burn(ushort car,ref Vehicle v,float magnitude,float delta,RenderManager.CameraInfo info){Vector3 pos;Quaternion rot;v.GetSmoothPosition(car,out pos,out rot);InstanceID id=InstanceID.Empty;id.Vehicle=car;
   Crumple.Scorch(car,v.m_infoIndex,delta*magnitude*.012f); // v17: the fire blackens it - burnt out after some 10 s of a wreck's fire, 20-40 s of an engine fire - and it stays so
   EffectInfo.SpawnArea area=new EffectInfo.SpawnArea(Matrix4x4.TRS(pos,rot,Vector3.one),v.Info.m_vehicleAI.GetEffectMeshData());fire.RenderEffect(id,area,Vector3.zero,0f,magnitude,-1f,delta,info);}

  void OnDestroy(){if(Me==this)Me=null;foreach(ParticleSystem ps in systems)if(ps!=null)Destroy(ps.gameObject);systems.Clear();if((object)puffs==(object)smoke)puffs=null; /* (unless the next city has set its own) */foreach(Light l in glows.Values)if(l!=null)Destroy(l.gameObject);glows.Clear();
   if(skidRoot!=null)Destroy(skidRoot);foreach(UnityEngine.Object o in made)if(o!=null)Destroy(o);made.Clear();FxDraw.Free();RmFlares.Clear();RmCards.Clear();RaceMarks.Clear();RmLights.Clear();RmLights.Forget();CarPorts.Forget();
   foreach(Flash f in flashes)if(f.L!=null)Destroy(f.L.gameObject);flashes.Clear();foreach(GameObject g in poles)Destroy(g);poles.Clear();if(trailL!=null){Destroy(trailL);Destroy(trailR);}
   if(fire!=null)try{fire.ReleaseEffect();}catch(Exception){}}
 }
}
