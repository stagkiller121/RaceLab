using System;
using System.Collections.Generic;
using System.Threading;
using UnityEngine;
namespace CitiesStreetRacing {
 // For the instant a picture of a stage far below the map is taken the city's sun is its key light; all of it is put back straight after.
 // The one place that borrows it (the garage's stage, the car show).
 internal static class StageLight {
  // v26 (user: "make the lighting in it brighter to see the colors better"): how bright the shop, the garage and the hall are, the player's own choice (1: as made).
  static float level=-1f;static bool changed;internal const float Dim=.6f,Bright=1.6f;
  internal static float Level{get{if(level<0f){RacerMode.ReadCareer();float v;level=float.TryParse(RacerMode.Career.Get("show.light"),System.Globalization.NumberStyles.Float,System.Globalization.CultureInfo.InvariantCulture,out v)&&v>=Dim&&v<=Bright?v:1f;}return level;}set{value=Mathf.Clamp(value,Dim,Bright);if(value==Level)return;level=value;changed=true;RacerMode.Career.Set("show.light",value);}}
  internal static void Keep(){if(!changed)return;changed=false;RacerMode.SaveCareer();}
  internal static string Shown(){return Mathf.RoundToInt(Level*100f)+"%";}
  // A car that is white already needs less of it, or its shape is lost.
  public static float For(Color paint){return Mathf.Lerp(1f,.8f,Mathf.InverseLerp(.6f,.95f,Mathf.Min(paint.r,Mathf.Min(paint.g,paint.b))));}
  internal static void Render(Camera cam,Light fill,Quaternion key,float keyPower,Quaternion side,float fillPower,Color sky,Color mid,Color low,float ease=1f){float up=Level*ease;keyPower*=up;fillPower*=up;sky*=up;mid*=up;low*=up;Light sun=RenderManager.instance.MainLight;fill.cullingMask=cam.cullingMask;bool sunOn=sun!=null&&sun.enabled;float sunI=sun!=null?sun.intensity:0f;Color sunC=sun!=null?sun.color:Color.white;Quaternion sunR=sun!=null?sun.transform.rotation:Quaternion.identity;LightShadows sunS=sun!=null?sun.shadows:LightShadows.None;
   UnityEngine.Rendering.AmbientMode mode=RenderSettings.ambientMode;Color sky_=RenderSettings.ambientSkyColor,eq=RenderSettings.ambientEquatorColor,gr=RenderSettings.ambientGroundColor,amb=RenderSettings.ambientLight;float ai=RenderSettings.ambientIntensity;bool fog=RenderSettings.fog;
   try{if(sun!=null){sun.enabled=true;sun.intensity=keyPower;sun.color=new Color(1f,.97f,.92f);sun.transform.rotation=key;sun.shadows=LightShadows.None;}fill.transform.rotation=side;fill.intensity=fillPower;fill.color=new Color(.85f,.9f,1f);fill.enabled=true;
    RenderSettings.ambientMode=UnityEngine.Rendering.AmbientMode.Trilight;RenderSettings.ambientSkyColor=sky;RenderSettings.ambientEquatorColor=mid;RenderSettings.ambientGroundColor=low;RenderSettings.ambientIntensity=1f;RenderSettings.fog=false;cam.Render();}
   finally{fill.enabled=false;if(sun!=null){sun.enabled=sunOn;sun.intensity=sunI;sun.color=sunC;sun.transform.rotation=sunR;sun.shadows=sunS;}RenderSettings.ambientMode=mode;RenderSettings.ambientSkyColor=sky_;RenderSettings.ambientEquatorColor=eq;RenderSettings.ambientGroundColor=gr;RenderSettings.ambientLight=amb;RenderSettings.ambientIntensity=ai;RenderSettings.fog=fog;}}
 }

 // v22: the car show drawn - a lit hall with a turntable far below the map, two doors, the cars that drive in and out (ShowFloor.cs has the rules), seen by
 // a camera of its own that is never switched on: its picture is taken when the shop's screen is painted. Everything made here goes with Free.
 internal sealed class DealerShow {
  static readonly Vector3 At=new Vector3(0f,-9000f,400f);const float TableY=.012f,Lift=1.15f;const bool Mirror=true; // Lift: how long the cloth over a bought car takes. Mirror: the car in the shiny floor (off if a game's shader shows it inside out)
  sealed class Look {internal VehicleInfo V;internal Color Own;internal RmBuild B;internal Vector3 Size;internal float Small=1f;internal LampSpots Lamp;internal EngineVoice Voice;} // a car as it is to be seen; B: its build when it is the player's
  internal RenderTexture Picture;internal readonly ShowFloor Floor=new ShowFloor();internal readonly ShowCam Eye=new ShowCam();
  Camera cam;Light fill;readonly List<UnityEngine.Object> made=new List<UnityEngine.Object>();Mesh ways,walls,lamps,floor,lies,stands,cloth;Material mWays,mWalls,mFloor,mTable,mShade,mNeon,mLamps,mBeam,mHead,mTail,mCloth;MaterialPropertyBlock mb,tint;static readonly int Tint=Shader.PropertyToID("_Color");
  readonly List<VehicleInfo> known=new List<VehicleInfo>();readonly Look[] looks=new Look[3];readonly float[] brake=new float[3];Look wish;int drawnAt=-1,layer,mask;static int errors;ShowSound sound;float cover=-1f,wake=-1f;bool opened;
  internal bool Broken{get{return errors>=5;}} // no hall on this PC: the screen shows a flat picture instead
  internal bool Covered{get{return cover>=0f&&cover<.45f;}}

  // Which car is to be seen. Cheap when it is the same one: only its paint is taken over. b: its build when it is the player's; own: the colour it has without one.
  internal void Choose(VehicleInfo v,Color own,RmBuild b,bool drive){if(v==null)return;if(wish!=null&&wish.V==v&&Floor.Want>=0){wish.Own=own;wish.B=b;if(!Floor.Leaving)return;}
   int k=known.IndexOf(v);if(k<0){k=known.Count;known.Add(v);}if(wish==null||wish.V!=v){Vector3 s=v.m_generatedInfo!=null?v.m_generatedInfo.m_size:v.m_mesh!=null?v.m_mesh.bounds.size:new Vector3(2f,1.5f,4.5f);CarFacts f=CarBook.Of(v);wish=new Look{V=v,Own=own,B=b,Size=s,Small=ShowRules.Shrink(s)};CarPorts.First(v);wish.Lamp=CarPorts.Of(v);wish.Voice=EngineSound.Of(f!=null?f.Type:CarType.Street,f!=null?f.Kind:CarKind.Tuner,f!=null,wish.Lamp.Electric);cover=wake=-1f;}
   float len=Mathf.Clamp(wish.Size.z*wish.Small,1f,ShowRules.Long);if(drive)Floor.Choose(k,len);else Floor.Put(k,len);Eye.Zoom=1f;Eye.Touch();}
  // It is theirs now: a cloth of light lies on it and lifts, its lamps and its engine come on.
  internal void Handover(){cover=0f;wake=-1f;Eye.Touch();}

  // Once a frame. The car stands between x0 and x1 of a screen of w x h.
  internal void Step(float dt,float x0,float x1,float w,float h){Floor.Slow=FxQ.Calm?.5f:1f;Floor.Step(dt);if(cover>=0f){float was=cover;cover+=dt;if(was<.45f&&cover>=.45f)wake=0f;if(cover>Lift)cover=-1f;}if(wake>=0f&&(wake+=dt)>5f)wake=-1f;
   for(int i=0;i<3;i++){ShowFloor.Car c=Floor.Cars[i];if(c.Do==ShowDo.None){looks[i]=null;brake[i]=0f;continue;}if(wish!=null&&c.Key==Floor.Want)looks[i]=wish;brake[i]=c.Do==ShowDo.Coming&&c.X>-9f?.6f:Mathf.Max(0f,brake[i]-dt);}
   Vector3 s=wish!=null?wish.Size*wish.Small:new Vector3(1.9f,1.4f,4.5f);if(!(s.x>.1f&&s.y>.1f&&s.z>.1f&&s.x+s.y+s.z<60f))s=new Vector3(1.9f,1.4f,4.5f);Eye.Step(dt,s.z,s.x,s.y,x0,x1,w,h,Floor.Want>=0&&!Floor.Settled,FxQ.Calm||cover>=0f);
   ShowFloor.Car n=Floor.Newest;float rev=n==null?0f:ShowRules.Rev(n.Do,n.V,n.T);if(wake>=0f)rev=Mathf.Max(rev,wake<1.2f?ShowRules.Rev(ShowDo.Starting,0f,wake*.8f):.1f*Mathf.Clamp01((5f-wake)*.5f));if(rev>0f||sound!=null){if(sound==null)sound=new ShowSound();int k=n!=null?Array.IndexOf(Floor.Cars,n):-1;sound.Tick(rev,k>=0&&looks[k]!=null?looks[k].Voice:EngineVoice.Four,dt);}}
  internal void Hush(){if(sound!=null)sound.Quiet();} // (a question of the game's own is up, and nobody steps)

  Material Mat(string name,Texture t,int queue){Shader s=Shader.Find("Sprites/Default");if(s==null)throw new Exception("no Sprites/Default");Material m=new Material(s){name="RaceLab car show "+name,mainTexture=t,renderQueue=queue};made.Add(m);return m;}
  Mesh Make(string name,ShowShape s){Color[] c=s.C.ToArray();if(QualitySettings.activeColorSpace==ColorSpace.Linear)for(int i=0;i<c.Length;i++)c[i]=c[i].linear; /* (the game counts light in straight numbers, and nobody converts the colours of a mesh) */Mesh m=new Mesh{name="RaceLab car show "+name,vertices=s.V.ToArray(),uv=s.U.ToArray(),colors=c,triangles=s.T.ToArray()};m.RecalculateBounds();made.Add(m);return m;}
  Texture2D Pic(string name,int w,int h,Color32[] px,bool mips){Texture2D t=new Texture2D(w,h,TextureFormat.RGBA32,mips){name="RaceLab car show "+name,wrapMode=TextureWrapMode.Clamp,filterMode=mips?FilterMode.Trilinear:FilterMode.Bilinear,anisoLevel=mips?8:1};made.Add(t);t.SetPixels32(px);t.Apply(mips,true);return t;}
  void Build(){if(opened)return;opened=true;GameObject g=new GameObject("RaceLab car show camera");made.Add(g);cam=g.AddComponent<Camera>();cam.enabled=false;cam.clearFlags=CameraClearFlags.SolidColor;cam.backgroundColor=new Color(.36f,.385f,.42f);cam.nearClipPlane=.1f;cam.farClipPlane=90f;cam.fieldOfView=ShowCam.Fov;
   GameObject l=new GameObject("RaceLab car show light");made.Add(l);fill=l.AddComponent<Light>();fill.type=LightType.Directional;fill.shadows=LightShadows.None;fill.enabled=false;mb=new MaterialPropertyBlock();tint=new MaterialPropertyBlock();
   ways=Make("ways out",ShowArt.Ways());walls=Make("walls",ShowArt.Walls());lamps=Make("lamps",ShowArt.Lamps());floor=Make("floor",ShowArt.Floor());lies=Make("spot",ShowArt.Square(true));stands=Make("glow",ShowArt.Square(false));cloth=Make("cloth",ShowArt.Cloth());
   float solid=Shiny?.84f:1f;Texture2D white=Pic("white",2,2,new[]{(Color32)Color.white,(Color32)Color.white,(Color32)Color.white,(Color32)Color.white},false),soft=Pic("spot",64,64,ShowArt.SoftPicture(64),false);
   mWays=Mat("ways out",white,3000);mWalls=Mat("walls",Pic("walls",256,128,ShowArt.WallsPicture(256,128),false),3001);mFloor=Mat("floor",Pic("floor",512,512,ShowArt.FloorPicture(512,solid),true),3002);mTable=Mat("table",Pic("table",256,256,ShowArt.TablePicture(256,solid),true),3003);
   mShade=Mat("shadow",soft,3004);mNeon=Mat("neon",soft,3005);mBeam=Mat("beam",soft,3006);mLamps=Mat("lamps",white,3010);mHead=Mat("headlights",soft,3012);mTail=Mat("tail lamps",soft,3012);mCloth=Mat("cloth",white,3020);}
  static bool Shiny{get{return Mirror&&FxQ.Level>=2;}}

  // Into Picture now, once a frame, for a screen of w x h. False: there is nothing to show.
  internal bool Draw(int w,int h){if(Broken)return false;if(drawnAt==Time.frameCount)return Picture!=null;drawnAt=Time.frameCount;if(w<8||h<8)return Picture!=null;
   try{Build();int most=ShowRules.Quality(FxQ.Level,Math.Max(w,h)),pw=w>=h?most:Mathf.Max(8,most*w/h),ph=w>=h?Mathf.Max(8,most*h/w):most;
    if(Picture==null||Picture.width!=pw||Picture.height!=ph){if(Picture!=null){Picture.Release();UnityEngine.Object.Destroy(Picture);}Picture=new RenderTexture(pw,ph,24){name="RaceLab car show"};}
    if(wish!=null&&wish.V!=null&&wish.V.gameObject!=null){layer=wish.V.gameObject.layer;mask|=1<<layer;}if(mask==0)mask=1<<layer;cam.cullingMask=mask;
    Vector3 eye=At+new Vector3(Eye.X,Eye.Y,Eye.Z);Quaternion q=RmMath.Axis(Vector3.up,Eye.Yaw)*RmMath.Axis(Vector3.right,Eye.Hand);if(!RmMath.Ok(eye)||!RmMath.Ok(q.x+q.y+q.z+q.w))return true;cam.transform.position=eye;cam.transform.rotation=q;
    Matrix4x4 set=Matrix4x4.TRS(At,Quaternion.identity,Vector3.one);Put(ways,set,mWays);Put(walls,set,mWalls);Put(floor,set,mFloor);Put(lamps,set,mLamps);Put(lies,Matrix4x4.TRS(At+Vector3.up*TableY,RmMath.Axis(Vector3.up,Floor.Turn),new Vector3(ShowArt.Table,1f,ShowArt.Table)),mTable);
    for(int i=0;i<3;i++)if(looks[i]!=null&&Floor.Cars[i].Do!=ShowDo.None)Put(Floor.Cars[i],looks[i],brake[i],eye,q);
    RenderTexture active=RenderTexture.active;try{cam.targetTexture=Picture;cam.aspect=w/(float)h;StageLight.Render(cam,fill,Key,1.85f,Side,1.1f,new Color(1.02f,1.03f,1.06f),new Color(.9f,.91f,.93f),new Color(.7f,.7f,.71f),wish!=null?StageLight.For(wish.B!=null?wish.B.Paint(wish.Own,0f):wish.Own):1f);}finally{cam.targetTexture=null;RenderTexture.active=active;}return true;}
   catch(Exception ex){if(++errors<=5)Debug.LogWarning("[RaceLab] Car show: "+ex);return Picture!=null&&!Broken;}}
  static readonly Quaternion Key=Quaternion.Euler(48f,-28f,0f),Side=Quaternion.Euler(25f,150f,0f);
  void Put(Mesh m,Matrix4x4 at,Material mat){Graphics.DrawMesh(m,at,mat,layer,cam);}
  // One car in its place, with its shadow, neon and lamps.
  void Put(ShowFloor.Car c,Look l,float brake,Vector3 eye,Quaternion view){VehicleInfo v=l.V;if(v==null||v.m_mesh==null||v.m_material==null)return;bool still=c.Do==ShowDo.Stands||c.Do==ShowDo.Starting;float yaw=still?Floor.Turn:c.Way*Mathf.PI*.5f,s=l.Small;Quaternion q=RmMath.Axis(Vector3.up,yaw);Vector3 p=At+new Vector3(c.X*c.Way,TableY*Mathf.Clamp01((ShowArt.Table-Mathf.Abs(c.X))*2f),0f);if(!RmMath.Ok(p)||!RmMath.Ok(yaw))return;
   bool on=ShowRules.Lights(c.Do)||c==Floor.Newest&&wake>=0f,red=brake>0f;Color paint=l.Own;paint.a=1f;Color glow=new Color(0f,0f,0f,0f);if(l.B!=null){Vector3 f=q*Vector3.forward,d=eye-p;float m=Mathf.Sqrt(d.x*d.x+d.z*d.z);paint=l.B.Paint(l.Own,m>.01f?1f-Mathf.Abs((f.x*d.x+f.z*d.z)/m):0f);if(l.B.Glow==1)glow=l.B.GlowColour(paint);}
   Matrix4x4 set=Matrix4x4.TRS(p,q,new Vector3(s,s,s));Vector4 light=new Vector4(on?5f:0f,red?5f:on?.5f:0f,0f,0f),tyre=new Vector4(0f,c.Roll/Mathf.Max(.05f,s),0f,0f);Vector3 sway=RmBikes.Sway(0f,-ShowRules.Dip(c.Do,c.V,c.T),0f,l.Size);Body(l,paint,set,sway,tyre,light,true);
   if(Shiny)Body(l,paint,Matrix4x4.TRS(new Vector3(p.x,2f*At.y-p.y,p.z),q,new Vector3(s,-s,s)),sway,tyre,light,false);
   float wide=l.Size.x*s,len=l.Size.z*s;Spot(p+Vector3.up*.006f,q,wide*.74f,len*.6f,mShade,new Color(0f,0f,0f,.62f));if(glow.a>0f){glow.a=.75f;Spot(p+Vector3.up*.009f,q,wide*.62f,len*.42f,mNeon,glow);}
   if(c==Floor.Newest&&cover>=0f){float t=Mathf.Clamp01((cover-.45f)/(Lift-.45f)),seen=Mathf.Clamp01(cover/.12f)*(1f-t*t);tint.SetColor(Tint,new Color(1f,1f,1f,seen));Graphics.DrawMesh(cloth,Matrix4x4.TRS(p+Vector3.up*(t*t*2.6f),q,new Vector3(wide+.35f,l.Size.y*s+.15f,len+.4f)),mCloth,layer,cam,0,tint);}
   if(!on&&!red)return;Vector3 fw=q*Vector3.forward;LampSpots a=l.Lamp;if(a==null)return;if(on){Spot(p+fw*(len*.5f+2.1f)+Vector3.up*.011f,q,wide*.62f,2.1f,mBeam,new Color(1f,.97f,.88f,.3f));for(int i=0;i<a.Head.Length&&i<4;i++)Glow(p+q*(a.Head[i]*s)+fw*.05f,fw,eye,view,a.HeadWide*s*2.2f,mHead,new Color(1f,.98f,.92f,.85f));}
   for(int i=0;i<a.Tail.Length&&i<4;i++)Glow(p+q*(a.Tail[i]*s)-fw*.05f,-fw,eye,view,a.TailWide*s*(red?2.4f:1.5f),mTail,new Color(1f,.12f,.07f,red?1f:.5f));}
  void Spot(Vector3 at,Quaternion q,float x,float z,Material m,Color c){tint.SetColor(Tint,c);Graphics.DrawMesh(lies,Matrix4x4.TRS(at,q,new Vector3(x,1f,z)),m,layer,cam,0,tint);}
  // A lamp seen from in front.
  void Glow(Vector3 at,Vector3 way,Vector3 eye,Quaternion view,float r,Material m,Color c){Vector3 d=eye-at;float far=d.magnitude;if(far<.1f)return;float face=Vector3.Dot(way,d/far);if(face<.15f)return;tint.SetColor(Tint,c);r*=.6f+.4f*face;Graphics.DrawMesh(stands,Matrix4x4.TRS(at,view,new Vector3(r,r,r)),m,layer,cam,0,tint);}
  // As VehicleInfo.RenderMesh draws a model, with its paint, wheels, lamps and springs. The wheels' matrix is one inside the body's: only the body is put in its place.
  void Body(Look l,Color paint,Matrix4x4 set,Vector3 sway,Vector4 tyre,Vector4 light,bool dress){CarBody(l.V,l.B,paint,set,sway,tyre,light,dress,mb,layer,cam,Eye.Dist*Eye.Dist);}
  internal static void CarBody(VehicleInfo v,RmBuild build,Color paint,Matrix4x4 set,Vector3 sway,Vector4 tyre,Vector4 light,bool dress,MaterialPropertyBlock mb,int layer,Camera cam,float far2){Vector3 p=Vector3.zero,one=Vector3.one;Quaternion q=Quaternion.identity;const Vehicle.Flags on=Vehicle.Flags.Created|Vehicle.Flags.Spawned;Matrix4x4 b=v.m_vehicleAI.CalculateBodyMatrix(on,ref p,ref q,ref one,ref sway),t=v.m_vehicleAI.CalculateTyreMatrix(on,ref p,ref q,ref one,ref b),body=set*b;VehicleManager vm=VehicleManager.instance;
   mb.Clear();mb.SetMatrix(vm.ID_TyreMatrix,t);mb.SetVector(vm.ID_TyrePosition,tyre);mb.SetVector(vm.ID_LightState,light);mb.SetColor(vm.ID_Color,RmHooks.Lit(paint,false));mb.SetVectorArray(vm.ID_TyreLocation,GarageStage.Tyres(v));Graphics.DrawMesh(dress?CarShell.MeshFor(v,build):v.m_mesh,body,v.m_material,layer,cam,0,mb);
   if(v.m_subMeshes!=null){Vehicle data=new Vehicle{m_raceTeam=ushort.MaxValue};for(int i=0;i<v.m_subMeshes.Length;i++){VehicleInfo.MeshInfo m=v.m_subMeshes[i];if(m==null)continue;VehicleInfoBase s=m.m_subInfo;if(s==null||s.m_mesh==null||s.m_material==null||((m.m_vehicleFlagsRequired|m.m_vehicleFlagsForbidden)&on)!=m.m_vehicleFlagsRequired||(m.m_variationMask&~1)!=0||m.m_parkedFlagsRequired!=VehicleParked.Flags.None)continue;v.m_vehicleAI.SetSubMeshParameters(mb,s,ref data);mb.SetVectorArray(vm.ID_TyreLocation,GarageStage.Tyres(s));Graphics.DrawMesh(s.m_mesh,body,s.m_material,layer,cam,0,mb);}}
   if(dress&&build!=null)CarSkin.Dress(v,build,paint,null,body,layer,cam,far2,true);}
  internal void Free(){for(int i=0;i<made.Count;i++)if(made[i]!=null)UnityEngine.Object.Destroy(made[i]);made.Clear();if(Picture!=null){Picture.Release();UnityEngine.Object.Destroy(Picture);}Picture=null;cam=null;fill=null;mb=tint=null;opened=false;drawnAt=-1;if(sound!=null)sound.Free();sound=null;Clear();}
  internal void Clear(){Floor.Clear();Eye.Reset();known.Clear();wish=null;cover=wake=-1f;for(int i=0;i<3;i++){looks[i]=null;brake[i]=0f;}}
 }

 // The engine of the car that moves in the hall: made in code like the others (RmSound), a voice for each kind of car, worked out on another thread the first time.
 internal sealed class ShowSound {
  static readonly float[][] made=new float[7][];static readonly int[] state=new int[7]; /* 0 not asked for, 1 being made, 2 there */
  GameObject go;AudioSource s;readonly AudioClip[] clips=new AudioClip[7];int now=-1;float loud;static int errors;
  internal void Tick(float rev,EngineVoice voice,float dt){try{if(go==null){go=new GameObject("RaceLab car show sound");s=go.AddComponent<AudioSource>();s.loop=true;s.volume=0f;s.spatialBlend=0f;s.playOnAwake=false;}
    int k=(int)voice;if(k<0||k>=7)k=0;Ask(k);int use=Volatile(k)==2?k:-1;if(use>=0&&use!=now&&(loud<.02f||now<0)){if(clips[use]==null){clips[use]=AudioClip.Create("RaceLab show engine "+use,made[use].Length,1,EngineSound.Rate,false);clips[use].SetData(made[use],0);}now=use;s.clip=clips[use];s.Play();}
    float want=rev>0f?.12f+.26f*rev:0f;if(use!=now)want=0f;loud=Mathf.MoveTowards(loud,want,dt*(want>loud?2.2f:1.1f));if(now<0)return;s.pitch=Mathf.Lerp(EngineSound.LowPitch[now],EngineSound.HighPitch[now],Mathf.Clamp01(rev*.85f));s.volume=loud*RmSound.Master;}
   catch(Exception ex){if(errors++<3)Debug.LogWarning("[RaceLab] Car show, sound: "+ex.Message);}}
  static int Volatile(int k){return System.Threading.Thread.VolatileRead(ref state[k]);}
  static void Ask(int k){if(Interlocked.CompareExchange(ref state[k],1,0)!=0)return;ThreadPool.QueueUserWorkItem(delegate{try{made[k]=EngineSound.Make((EngineVoice)k);System.Threading.Thread.VolatileWrite(ref state[k],2);}catch(Exception){}});}
  internal void Quiet(){loud=0f;if(s!=null)s.volume=0f;}
  internal void Free(){if(go!=null)UnityEngine.Object.Destroy(go);foreach(AudioClip c in clips)if(c!=null)UnityEngine.Object.Destroy(c);go=null;s=null;now=-1;Array.Clear(clips,0,clips.Length);}
 }
}
