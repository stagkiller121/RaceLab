using System;
using System.Collections.Generic;
using UnityEngine;
namespace CitiesStreetRacing {
 // v25: the graphics and effects of racer mode (their numbers: RacerModeWildRules.cs): beams in the air, what is on the lens, hot
 // air, smoke that stays, hydrants, bent posts, litter, slow motion for the biggest wrecks. Each has its switch (RmMore). Whatever
 // fails here is said once in the log and leaves the driving alone.
 public sealed partial class RacerMode {
  sealed partial class Ride {internal float AccH;}
  int wildErrors;void WildBad(string what,Exception ex){if(wildErrors++<8)Debug.LogWarning("[RaceLab] Racer mode, "+what+": "+ex);}
  readonly RmHaze haze=new RmHaze();RmLens lens;static Mesh cone,flat;
  partial void OnEnter_Wild(){haze.Clear();springs.Clear();lens=null;crashT=-1f;crashSince=99f;litter=null;litterAt=0f;coneSkip=0;try{int n=0;FastList<ushort> l=BuildingManager.instance.GetServiceBuildings(ItemClass.Service.Road);for(int i=0;i<l.m_size;i++){BuildingInfo b=BuildingManager.instance.m_buildings.m_buffer[l.m_buffer[i]].Info;if(b!=null&&b.m_buildingAI is MaintenanceDepotAI)n++;}depots=n;}catch(Exception){depots=0;}city.OnBend=Bend_;city.Stay=RmMore.On(Mo.Broken)?stay:null;}
  // v34: the drops, the mud and the cracks belong to the driver's camera: gone with the driver, also when the chase goes on without them.
  void LensAway(){crackNow=0f;RmLens l=lens;lens=null;if(l!=null){l.Drops.Clear();l.Wet=l.Crack=0f;l.enabled=false;Destroy(l);}}
  partial void OnLeave_Wild(){Try(LensAway);Try(RmGleamDraw.Clear);Try(delegate{foreach(Ride r in rides)PanelsFree(r);});Try(delegate{if(litterMesh!=null)Destroy(litterMesh);litterMesh=null;if(cone!=null)Destroy(cone);if(flat!=null)Destroy(flat);cone=flat=null;});haze.Clear();springs.Clear();if(crashT>=0f)crashT=-1f;}
  static Mesh Cone{get{if(cone==null){FxShape s=RmAir.Cone();cone=new Mesh{name="RaceLab beam",hideFlags=HideFlags.HideAndDontSave};cone.SetVertices(s.V);cone.SetColors(s.C);cone.SetTriangles(s.T,0);cone.RecalculateBounds();}return cone;}}
  static Vector3 Wind(){try{float a=(WeatherManager.instance.m_windDirection+180f)*Mathf.Deg2Rad;return new Vector3(Mathf.Sin(a),0f,Mathf.Cos(a))*1.7f;}catch(Exception){return new Vector3(1.2f,0f,1.2f);}}

  partial void OnFrame_Wild(float dt){Vector3 wind=Wind();
   try{Lingering(dt,wind);}catch(Exception ex){WildBad("smoke",ex);}
   try{for(int k=0;k<rides.Count;k++){Ride r=rides[k];if(r.Hung!=null&&(r.C.P-me.C.P).sqrMagnitude<120f*120f)PanelStep(r,dt);}}catch(Exception ex){if(panelErrors++<5)WildBad("loose panels",ex);}
   try{Springs(dt);}catch(Exception ex){WildBad("a hydrant",ex);}
   try{Bents(dt);}catch(Exception ex){WildBad("bent posts",ex);}
   try{Litter(dt,wind);}catch(Exception ex){WildBad("litter",ex);}
   try{Crash_(dt);}catch(Exception ex){crashT=-1f;WildBad("the crash camera",ex);}
   try{OnLens(dt);}catch(Exception ex){WildBad("the lens",ex);}
   try{if(RmMore.On(Mo.Paint)){RmGleamDraw.Around(me.C.P,me.C.Speed,dt);RmGleamDraw.Tidy();}}catch(Exception ex){WildBad("the paint",ex);}}
  // From After, for each knock of a car.
  void WildHit(Ride r,RmHit h){PanelHit(r,h);if(r==me&&phase!=Phase.Count&&crashT<0f&&!r.C.Ramming&&bustFor<=0f&&!Mp.On&&RmMore.On(Mo.CrashCam)&&RmCrashCam.Big(h.Speed,h.Kind,crashSince)){crashT=0f;Vector3 d=h.At-r.C.P;crashWay=r.C.V.sqrMagnitude>4f?r.C.V:r.C.Forward;crashSide=Vector3.Dot(d,r.C.Right)>=0f?1f:-1f;crashAt=Vector3.zero;}}

  // ---- 4: beams ----
  int coneSkip;
  void Beam_(Vector3 at,Vector3 way,float len,float wide,float strong,Color c,Vector3 eye){if(strong<.012f)return;Vector3 d=eye-at;float along=Vector3.Dot(d,way),off=(d-way*along).magnitude;if(along>-1f&&along<len&&off<wide*Mathf.Clamp01(along/len)+.6f)strong*=.45f; /* (looked at from inside it: twice as much light in the way) */FxDraw.Put(Cone,FxDraw.Shine,at,Quaternion.LookRotation(way),new Vector3(wide,wide*.55f,len),c,.8f,strong);}
  partial void OnDraw_Wild(RenderManager.CameraInfo info){Vector3 eye=info.m_position;
   try{if(RmMore.On(Mo.Beams)&&FxQ.Level>0&&!garage){float fog=0f;bool snow=false;try{WeatherManager m=WeatherManager.instance;fog=m.m_currentFog;snow=m.m_properties!=null&&m.m_properties.m_rainIsSnow;}catch(Exception){}float seen=tunnel?dark*.12f:RmAir.Seen(dark,fog,rain,snow);
     if(seen>.02f){float len=Mathf.Lerp(24f,15f,fog);for(int k=0;k<rides.Count;k++){Ride r=rides[k];if(r.Dark||r.Bk!=null&&r.Bk.Down||!RmMath.Ok(r.Drawn)||(r.Drawn-eye).sqrMagnitude>130f*130f)continue;LampSpots s=SpotsOf(r);int n=s.Head.Length;bool one=r.Eyes!=0&&n==2;Vector3 way=r.Turned*Vector3.forward-Vector3.up*.055f;Color c=HeadOf(r,new Color(1f,.96f,.88f));for(int i=0;i<n;i++)if(!one||i!=r.Eyes-1)Beam_(r.Drawn+r.Turned*s.Head[i]+way*.06f,way.normalized,len,len*.34f,seen*(n>1?.62f:.95f)*(r==me&&view>=2?.6f:1f),c,eye);}
      int many=FxQ.Level*5,had=0;if(seen>.05f)foreach(KeyValuePair<int,RmMover> p in city.Movers){RmMover m=p.Value;if(m.Parked||m.Info==null||(m.P-eye).sqrMagnitude>75f*75f||m.V.sqrMagnitude<.5f)continue;if(had++>=many)break;Vector3 f=new Vector3(Mathf.Sin(m.Yaw),-.055f,Mathf.Cos(m.Yaw)).normalized,rt=new Vector3(f.z,0f,-f.x);Vector3 a=m.P+f*(m.Size.z*.48f)+Vector3.up*Mathf.Clamp(m.Size.y*.45f,.55f,1f);if(m.Bike)Beam_(a,f,len*.7f,len*.22f,seen*.55f,Color.white,eye);else{Beam_(a+rt*(m.Size.x*.34f),f,len*.8f,len*.26f,seen*.42f,Color.white,eye);Beam_(a-rt*(m.Size.x*.34f),f,len*.8f,len*.26f,seen*.42f,Color.white,eye);}}}}}catch(Exception ex){WildBad("beams",ex);}
   try{SpringsDraw(info);BentsDraw(info);LitterDraw();}catch(Exception ex){WildBad("drawing",ex);}}

  // ---- 5: paint ---- (after a car was drawn: RacerModeDraw.cs)
  void Gleam_(RenderManager.CameraInfo info,Ride r,Matrix4x4 at,CrumpleBody body){if(!RmMore.On(Mo.Paint)||tunnel||r.C.S.Bike||r==me&&OwnHidden)return;float d2=(info.m_position-r.Drawn).sqrMagnitude;if(r!=me&&(FxQ.Level<2||d2>32f*32f)||d2>60f*60f)return;if(garage)RmGleamDraw.Around(me.C.P,0f,Mathf.Min(Time.deltaTime,.1f));RmGleamDraw.Draw(r.Info,r.Cop?null:r.B,PaintOf(r),body,at,info.m_position,null,r.Info.m_prefabDataLayer);}

  // ---- 3, 7: the lens ----
  void OnLens(float dt){Camera cam=Camera.main;if(cam==null)return;bool wet=RmMore.On(Mo.Lens),hot=RmMore.On(Mo.Heat)&&FxQ.Level>0;float broke=RmMore.On(Mo.Cracks)?RmCracks.Of(me.C.Damage):0f;crackNow=broke>crackNow?broke:Mathf.MoveTowards(crackNow,broke,dt*1.5f); /* (they are there at once, and go when the car is mended) */if(!wet&&!hot&&crackNow<=0f){if(lens!=null)lens.enabled=false;return;}if(lens==null||lens.gameObject!=cam.gameObject)lens=RmLens.On(cam);RmCar c=me.C;
   lens.Crack=crackNow;lens.Light=Mathf.Clamp01(1f-dark*.68f);if(wet){WeatherManager w=WeatherManager.instance;float falls=me.Roofed?0f:Mathf.Clamp01(w.m_currentRain),dirt=c.Grounded&&c.Surface<.95f&&!lookBack?Mathf.Clamp01((c.Speed-5f)/22f)*(view>=2?1f:.55f):0f;float snows=0f;if(w.m_properties!=null&&w.m_properties.m_rainIsSnow){snows=falls;falls=0f;}if(RaceFx.Me!=null&&RaceFx.Me.Snow){snows=Mathf.Max(snows,dirt*.8f);dirt=0f;} /* (v30: flakes, and what the wheels throw up on a white map) */foreach(Spring_ s in springs)if((camPos-s.At).sqrMagnitude<16f&&RmHydrant.High(s.T)>.2f)falls=1f;lens.Drops.Step(Mathf.Min(Time.unscaledDeltaTime,.1f),falls,c.Speed*(lookBack?.2f:1f),dirt,snows);lens.Wet=Mathf.MoveTowards(lens.Wet,falls,dt*(falls>lens.Wet?.5f:.16f));}else{lens.Drops.Clear();lens.Wet=0f;}
   lens.Hot.Clear();if(hot&&!garage){for(int k=0;k<rides.Count&&lens.Hot.Count<7;k++){Ride r=rides[k];if(r.C.S.Bike||(r.Drawn-camPos).sqrMagnitude>30f*30f||!RmMath.Ok(r.Drawn))continue;LampSpots s=SpotsOf(r);float air=RmHeat.Pipe(r.In.Throttle,r.C.Rpm,r.C.Boost>0f,s.Electric);if(r==me&&r.Off)air=0f;if(air>.02f&&s.Pipe.Length>0){Vector3 m=s.Pipe[0];if(s.Pipe.Length>1)m=(m+s.Pipe[1])*.5f;m.x*=.6f;Warm(cam,r.Drawn+r.Turned*(m+new Vector3(0f,.1f,-.45f)),.55f+.35f*air,.0045f*air,r.Slot);}if(r.C.Damage>.8f)Warm(cam,r.Drawn+r.Turned*new Vector3(0f,r.C.S.Size.y+.5f,r.C.S.Size.z*.32f),.9f,.006f,r.Slot+.5f);}
    float road=tunnel?0f:RmHeat.Road(WeatherManager.instance.m_currentTemperature,1f-dark,rain);if(road>.05f){Vector3 f=cam.transform.forward;f.y=0f;if(f.sqrMagnitude>.01f){f.Normalize();Vector3 a=cam.WorldToViewportPoint(new Vector3(camPos.x,c.P.y,camPos.z)+f*70f),b=cam.WorldToViewportPoint(new Vector3(camPos.x,c.P.y+1.5f,camPos.z)+f*420f);if(a.z>0f&&b.z>0f&&b.y>a.y+.004f)lens.Hot.Add(new RmLens.Patch{X=.5f,Y=(a.y+b.y)*.5f,W=.52f,H=Mathf.Clamp((b.y-a.y)*.62f,.01f,.12f),Strong=.0022f*road,Seed=9f});}}}
   lens.Look();}
  float crackNow;
  void Warm(Camera cam,Vector3 at,float size,float strong,float seed){Vector3 v=cam.WorldToViewportPoint(at);if(v.z<.8f||v.x<-.1f||v.x>1.1f||v.y<-.1f||v.y>1.1f)return;float h=size/(v.z*2f*Mathf.Tan(cam.fieldOfView*.5f*Mathf.Deg2Rad));if(h<.006f)return;h=Mathf.Min(h,.22f);lens.Hot.Add(new RmLens.Patch{X=v.x,Y=v.y,W=h/Mathf.Max(.5f,cam.aspect),H=h*1.15f,Strong=strong*Mathf.Clamp01(h*9f),Seed=seed});}

  // ---- 10: smoke that stays ----
  void Lingering(float dt,Vector3 wind){haze.Step(dt,wind);if(!RmMore.On(Mo.Haze)){if(haze.N>0)haze.Clear();return;}RaceFx fx=RaceFx.Me;if(fx==null)return;for(int k=0;k<rides.Count;k++){Ride r=rides[k];RmCar c=r.C;if(!c.Grounded||c.Surface<.95f||c.S.Bike||(c.P-me.C.P).sqrMagnitude>150f*150f)continue;float slip=c.Burn>.05f?1f:c.Drifting?Mathf.Clamp01(Math.Abs(c.DriftAngle)*1.7f):0f;if(slip<.3f||c.Wet>.35f){r.AccH=0f;continue;}
    int n=FxQ.Due(ref r.AccH,5.5f*slip,dt);for(int i=0;i<n;i++){Vector3 at=c.P-c.Forward*(c.S.Size.z*.42f)+Vector3.up*.7f+UnityEngine.Random.insideUnitSphere*.8f;Color s=r.B!=null?r.B.SmokeAt(c.Wheel):new Color(.92f,.92f,.94f);s.a=.3f;fx.RmHaze(at,wind*(.8f+.4f*UnityEngine.Random.value)+Vector3.up*.35f+c.V*.03f,6.5f+2.5f*UnityEngine.Random.value,8.5f,s);haze.Add(at+Vector3.up*.4f,.34f/Mathf.Max(.35f,FxQ.Rate));}}}
  // Whether smoke hides the player from a patrol. (RacerModePolice.cs)
  bool Hazed(Vector3 a,Vector3 b){return haze.N>0&&haze.Hides(a,b);}

  // ---- 11: hydrants ----
  sealed class Spring_ {internal Vector3 At;internal float T,Acc;}
  readonly List<Spring_> springs=new List<Spring_>();
  void Springs(float dt){RaceFx fx=RaceFx.Me;for(int k=springs.Count-1;k>=0;k--){Spring_ s=springs[k];s.T+=dt;if(s.T>RmHydrant.Gone){springs.RemoveAt(k);continue;}float up=RmHydrant.High(s.T);if(fx==null||up<=0f||(s.At-camPos).sqrMagnitude>170f*170f)continue;int n=FxQ.Due(ref s.Acc,85f*up,dt);for(int i=0;i<n;i++)fx.RmWater(s.At+Vector3.up*.3f,Vector3.up*(11.5f*up+UnityEngine.Random.value*2f)+UnityEngine.Random.insideUnitSphere*1.5f,.32f,1.9f,new Color(.82f,.9f,1f,.6f),1f);if(UnityEngine.Random.value<dt*7f)fx.RmDust(s.At+Vector3.up*(5f*up)+UnityEngine.Random.insideUnitSphere,Vector3.up*-1f,3.4f,1.5f,new Color(.86f,.92f,1f,.25f),1f);}}
  // How wet the road is under a car because of one. (RacerModeRoad.cs)
  float Puddle(Vector3 at){float w=0f;for(int k=0;k<springs.Count;k++){Spring_ s=springs[k];if(Math.Abs(s.At.y-at.y)>3f)continue;float x=s.At.x-at.x,z=s.At.z-at.z;w=Math.Max(w,RmHydrant.Slip(Mathf.Sqrt(x*x+z*z),s.T));}return w;}
  void SpringsDraw(RenderManager.CameraInfo info){for(int k=0;k<springs.Count;k++){Spring_ s=springs[k];if((s.At-info.m_position).sqrMagnitude>200f*200f)continue;float w=RmHydrant.Wide(s.T)*2.2f;FxDraw.Put(FxDraw.Spot,FxDraw.Cover,s.At+Vector3.up*.05f,RmMath.Axis(new Vector3(1f,0f,0f),Mathf.PI*.5f),new Vector3(w,w,1f),new Color(.1f,.13f,.17f),1f,.75f*RmHydrant.Slip(0f,s.T));}}

  // ---- 12: posts and signs that bend, and stay so ----
  sealed class Bent_ {internal PropInfo Prop;internal Vector3 P,Axis;internal float Angle,Scale,Lean,T,Until,Seed,Tall;internal Color Paint;internal bool Cut;internal long Key;}
  static readonly List<Bent_> bents=new List<Bent_>();static readonly Dictionary<long,float> stay=new Dictionary<long,float>();internal static void BentsForget(){bents.Clear();stay.Clear();}
  int depots;bool crewSaid;
  // From the city, when something breaks: true: it stays where it is, bent.
  bool Bend_(RmSolid s,float closing,Vector3 push,Vector3 at){if(s.Prop==null)return false;if(RmMore.On(Mo.Hydrants)&&RmHydrant.Is(s.Prop.name)){if(springs.Count>=6)springs.RemoveAt(0);springs.Add(new Spring_{At=s.P});return false;}if(!RmMore.On(Mo.Broken))return false;
   float until=Time.realtimeSinceStartup+RmBent.Mended(depots,rnd.NextDouble());if(stay.Count>600)stay.Clear();stay[s.Key]=until;if(!crewSaid){crewSaid=true;HudSay("What you break stays broken until a city crew has been there"+(depots>0?"":". Road maintenance depots make that quicker"),0);}
   float tall=s.Y1,thick=Math.Max(s.Half.x,s.Half.y)*2f;if(!RmBent.Bends(tall,thick,closing))return false;push.y=0f;if(push.sqrMagnitude<1e-6f)return false;push.Normalize();if(bents.Count>=48)bents.RemoveAt(0);bents.Add(new Bent_{Prop=s.Prop,P=s.P,Angle=s.Angle,Scale=s.Scale,Paint=s.Paint,Axis=Vector3.Cross(Vector3.up,push),Lean=RmBent.Lean(tall,closing),Until=until,Seed=(float)rnd.NextDouble()*9f,Tall=tall,Key=s.Key});return true;}
  void Bents(float dt){float now=Time.realtimeSinceStartup;for(int k=bents.Count-1;k>=0;k--){Bent_ b=bents[k];b.T+=dt;float d2=(b.P-me.C.P).sqrMagnitude;if(now>b.Until&&d2>70f*70f){bents.RemoveAt(k);stay.Remove(b.Key);continue;}if(b.T<4.5f&&b.Tall>3f&&d2<120f*120f&&RaceFx.Me!=null&&UnityEngine.Random.value<dt*9f*(1f-b.T/4.5f)){Vector3 top=b.P+RmMath.Axis(b.Axis,RmBent.At(b.Lean,b.T))*(Vector3.up*(b.Tall*(UnityEngine.Random.value<.5f?.95f:.05f)));for(int i=0;i<5;i++)RaceFx.Me.RmSpark(top,UnityEngine.Random.onUnitSphere*2.2f+Vector3.up,false);RmLights.Flash(top,new Color(.7f,.85f,1f),1.6f,9f,.08f);}}}
  void BentsDraw(RenderManager.CameraInfo info){if(bents.Count==0)return;bool was=RmHooks.Own;RmHooks.Own=true;try{for(int k=0;k<bents.Count;k++){Bent_ b=bents[k];if(b.Prop==null||(b.P-info.m_position).sqrMagnitude>450f*450f)continue;Quaternion q=RmMath.Axis(b.Axis,RmBent.At(b.Lean,b.T))*RmMath.Axis(Vector3.up,-b.Angle);PropInstance.RenderInstance(info,b.Prop,InstanceID.Empty,Matrix4x4.TRS(b.P,q,Vector3.one*b.Scale),b.P,b.Scale,b.Angle,b.Paint,RenderManager.DefaultColorLocation,RmBent.Flickers(b.T,b.Seed));}}finally{RmHooks.Own=was;}}

  // ---- 13: leaves and litter ----
  RmLitter litter;float litterAt;Mesh litterMesh;Vector3[] lv;Color32[] lc;static readonly Color[] leaf={new Color(.55f,.33f,.1f),new Color(.42f,.4f,.12f),new Color(.6f,.24f,.08f),new Color(.85f,.84f,.8f),new Color(.75f,.3f,.25f)};
  void Litter(float dt,Vector3 wind){if(!RmMore.On(Mo.Litter)||FxQ.Level==0){litter=null;return;}if(litter==null)litter=new RmLitter(FxQ.Level==1?60:FxQ.Level==2?110:170,rnd.Next());litter.Far(me.C.P,95f);
   if((litterAt-=dt)<=0f&&litter.N<litter.All.Length&&!tunnel){litterAt=.05f;float a=me.C.Yaw+(litter.F()*2f-1f)*(me.C.Speed>8f?.9f:3.1f),far=litter.N<30?15f+45f*litter.F():45f+45f*litter.F();Vector3 at=me.C.P+new Vector3(Mathf.Sin(a),0f,Mathf.Cos(a))*far,pos;float yaw;if(city.Snap(at,18f,me.C.Forward,out pos,out yaw)){Vector3 rt=new Vector3(Mathf.Cos(yaw),0f,-Mathf.Sin(yaw));for(int i=0;i<3;i++){Vector3 p=pos+rt*(RmHooks.Side*(.5f+2.6f*litter.F()))+new Vector3(litter.F()-.5f,0f,litter.F()-.5f)*3f;float y,g;if(city.Ground(me.C,p+Vector3.up*.5f,1f,out y,out g))litter.Put(new Vector3(p.x,y,p.z));}}}
   for(int k=0;k<rides.Count;k++){RmCar c=rides[k].C;if(c.Grounded&&(c.P-me.C.P).sqrMagnitude<90f*90f)litter.Pass(c.P,c.V,c.HalfWidth,dt);}for(int i=0;i<city.Close.Count;i++){RmMover m=city.Close[i];if(!m.Parked&&m.V.sqrMagnitude>100f)litter.Pass(m.P,m.V,m.Size.x*.5f,dt);}litter.Step(dt,rain>.1f?Vector3.zero:wind);
   if(me.C.Grounded&&me.C.Speed>32f&&me.C.Wet<.2f&&me.C.Surface>=.95f&&RaceFx.Me!=null&&UnityEngine.Random.value<dt*9f)RaceFx.Me.RmDust(me.C.P-me.C.Forward*(me.C.S.Size.z*.5f)+me.C.Right*((UnityEngine.Random.value<.5f?-1f:1f)*(me.C.HalfWidth+.3f))+Vector3.up*.15f,me.C.V*.3f+Vector3.up*.7f,1.7f,1.1f,new Color(.6f,.56f,.5f,.16f),1f,true);}
  void LitterDraw(){if(litter==null||litter.N==0||FxDraw.Cover==null)return;int n=litter.All.Length;if(litterMesh==null||lv==null||lv.Length!=n*4){if(litterMesh!=null)Destroy(litterMesh);lv=new Vector3[n*4];lc=new Color32[n*4];int[] t=new int[n*6];for(int i=0;i<n;i++){int o=i*4,q=i*6;t[q]=o;t[q+1]=o+1;t[q+2]=o+2;t[q+3]=o;t[q+4]=o+2;t[q+5]=o+3;}litterMesh=new Mesh{name="RaceLab litter",hideFlags=HideFlags.HideAndDontSave};litterMesh.MarkDynamic();litterMesh.vertices=lv;litterMesh.colors32=lc;litterMesh.triangles=t;}
   Vector3 mid=me.C.P;float day=Mathf.Lerp(.16f,.9f,1f-dark);for(int i=0;i<n;i++){int o=i*4;if(i>=litter.N){lv[o]=lv[o+1]=lv[o+2]=lv[o+3]=Vector3.zero;continue;}RmLitter.Bit b=litter.All[i];float ca=Mathf.Cos(b.A),sa=Mathf.Sin(b.A),cb=Mathf.Cos(b.B),sb=Mathf.Sin(b.B);Vector3 x=new Vector3(ca,0f,sa)*b.Size,z=new Vector3(-sa*cb,sb,ca*cb)*(b.Size*(b.Kind<3?.65f:.8f)),p=b.P-mid;lv[o]=p-x;lv[o+1]=p-z;lv[o+2]=p+x;lv[o+3]=p+z;float l=day*(.75f+.25f*Math.Abs(cb));Color c=leaf[b.Kind];lc[o]=lc[o+1]=lc[o+2]=lc[o+3]=new Color(c.r*l,c.g*l,c.b*l,1f);}
   litterMesh.vertices=lv;litterMesh.colors32=lc;litterMesh.bounds=new Bounds(Vector3.zero,Vector3.one*220f);FxDraw.Put(litterMesh,FxDraw.Cover,mid,new Quaternion(0f,0f,0f,1f),Vector3.one,Color.white,1f,1f);}

  // ---- 14: the biggest wrecks, slowly, from outside ----
  float crashT=-1f,crashSince=99f,crashSide=1f;Vector3 crashWay,crashAt;
  void Crash_(float dt){if(crashT<0f){crashSince+=dt;return;}crashT+=Mathf.Min(Time.unscaledDeltaTime,.1f);crashSince=0f;bool skip=crashT>.35f&&(Input.anyKeyDown||hasPad&&(pad.Buttons&(XPad.A|XPad.Y))!=0);if(crashT>=RmCrashCam.Long||skip||bustFor>0f||phase==Phase.Count||Watching){crashT=-1f;haveCam=false;return;}Time.timeScale=RmCrashCam.Pace(crashT);}
  // (from Camera_: true while it has the picture)
  bool CrashCamera(Camera cam){if(crashT<0f||menu||garage)return false;RmCar c=me.C;Vector3 mid=c.P+Vector3.up*.7f,arm=RmCrashCam.Eye(crashWay,crashSide,crashT);float free=city.Clear(c,mid,arm);if(free<.45f&&crashAt==Vector3.zero){crashSide=-crashSide;arm=RmCrashCam.Eye(crashWay,crashSide,crashT);free=city.Clear(c,mid,arm);}Vector3 at=mid+arm*Mathf.Max(.3f,free*.95f);float y,g;if(city.Ground(c,at+Vector3.up*.6f,1.4f,out y,out g)&&at.y<y+.35f)at.y=y+.35f;crashAt=crashAt==Vector3.zero?at:Vector3.Lerp(crashAt,at,RmMath.Smooth(7f,Mathf.Min(Time.unscaledDeltaTime,.1f)));if(!RmMath.Ok(crashAt)||(mid-crashAt).sqrMagnitude<.05f)return false;
   cam.nearClipPlane=.2f;cam.rect=CameraController.kFullScreenRect;cam.fieldOfView=46f;cam.transform.position=camPos=crashAt;cam.transform.rotation=Quaternion.LookRotation(mid-crashAt);return true;}
 }
}
