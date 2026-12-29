using System;
using UnityEngine;
namespace CitiesStreetRacing {
 // The garage outside racer mode (v20): a window over the city with the same screen (GarageDesk.cs) and the car on a stage
 // of its own beside it. Opened from the garage building's panel, from the racer page and from "You race too".
 public sealed class GarageShop:MonoBehaviour {
  public static volatile bool Open;static GarageShop me; // Open: the game's own keys wait meanwhile (UiInput)
  GarageDesk desk;GarageStage stage;UiWindow window;Rect stageAt;Action body;bool shone;
  void Awake(){me=this;Open=false;}
  void OnDestroy(){try{if(Open)Shut();}catch(Exception ex){Debug.LogWarning("[RaceLab] Garage: "+ex.Message);}finally{Open=false;if(desk!=null)desk.Free();if(stage!=null)stage.Free();desk=null;stage=null;if(me==this)me=null;}}
  // The one way in from anywhere: the model to work on, null for the racer's car. In racer mode it is the garage of the car being driven.
  internal static void OpenShop(string model,bool shop=false){try{if(RacerMode.On){if(RacerMode.Me!=null)RacerMode.Me.OpenGarage();return;}if(me==null||!Street.Active)return;if(Racing){refusedTill=Time.unscaledTime+3.5f;return;}me.Enter(model,shop);}catch(Exception ex){Debug.LogError("[RaceLab] Garage: "+ex);}}
  internal static bool Racing{get{return RacerMode.Loose||PlayerDrive.Car!=0&&RaceEngine.IsPlayer(PlayerDrive.Car);}} // (the keys are the driver's then)
  static float refusedTill;
  bool forRace; /* it was opened for the car of "You race too", not for the racer's */
  // Another window of ours that takes the keys opens: this one closes as by its own button.
  internal static void Close(){if(me!=null&&Open)me.Shut();}
  void Enter(string model,bool shop){DealerShop.Close();forRace=!string.IsNullOrEmpty(model);RacerMode.Read();RacerMode.ReadShop();VehicleInfo v=string.IsNullOrEmpty(model)?null:PrefabCollection<VehicleInfo>.FindLoaded(model);if(v==null||v.m_generatedInfo==null)v=RacerMode.TheCar();if(v==null)return;
   if(Open)desk.Bench.Leave(); /* (already open on another car) */else if(desk==null){desk=new GarageDesk{Choose=Pick,Fitted=RacerMode.SaveShop};stage=new GarageStage();}desk.Every=forRace;desk.Open(v,shop?2:0,shop,!shop);Open=true;}
  void Pick(VehicleInfo v){if(!forRace&&!RacerMode.Shop.Has(v.name))return;bool back=desk.Bench.Leave();RacerMode.SaveShop();if(forRace)PlayerDrive.Model=v.name;else{RacerMode.Model=v.name;RacerMode.Save();}desk.Load(v);if(back)Ui.Toast("The parts not paid for went back",Ui.Warn);}
  void Shut(){Open=false;GUIUtility.keyboardControl=0;if(!RacerMode.On)RmHorns.Stop();if(desk==null||desk.Car==null)return;desk.Bench.Leave();RacerMode.SaveShop();RacerMode.Shine(RacerMode.TheCar());}
  void Update(){try{if(!Street.Active)return;if(!shone){shone=true;RacerMode.ReadShop();RacerMode.Shine(RacerMode.TheCar());} /* the neon of the garages in the paint of the racer's car, from the start */if(!Open)return;
    if(RacerMode.On){Shut();if(RacerMode.Me!=null)RacerMode.Me.Refit();return;}if(Racing){Shut();return;}Pads.Look();if(!ColossalFramework.UI.UIView.HasModalInput())desk.Tick(OnStage);if(desk.Done)Shut();else if(desk.ToDealer){Shut();CarShopCity.Way();}}
   catch(Exception ex){if(errors++<5)Debug.LogError("[RaceLab] Garage: "+ex);}}
  static int errors;
  bool OnStage(Vector2 p){return window!=null&&stageAt.Contains(p)&&!window.Covered;}
  void OnGUI(){if(Time.unscaledTime<refusedTill&&!RacerMode.On&&Event.current.type==EventType.Repaint)RmDraw.Text(new Rect(0f,Screen.height*.2f,Screen.width,40f),RacerMode.Loose?"The police are after your car: the garage opens again when that is over.":"Your car is out racing: the garage opens again after the race.",24f,new Color(1f,.85f,.4f),TextAnchor.MiddleCenter);if(!Open||!Street.Active||RacerMode.On||desk==null||desk.Car==null)return;if(window==null)window=new UiWindow(984353,"Garage",new Rect(260,90,1180,820),1180f,860f,520f){Icon=Ic.Garage};if(body==null)body=Body;if(!window.Draw(body))desk.Leave();}
  void Body(){float w=window.Inner+Ui.Px(14),left=Mathf.Clamp(w*.46f,Ui.Px(400),Ui.Px(600));GUILayout.BeginHorizontal();GUILayout.BeginVertical(GUILayout.Width(left));desk.Body(left-Ui.Px(14));GUILayout.EndVertical();GUILayout.Space(Ui.Px(14));
   Rect r=GUILayoutUtility.GetRect(10f,10f,GUILayout.ExpandWidth(true),GUILayout.ExpandHeight(true));GUILayout.EndHorizontal();if(Event.current.type!=EventType.Repaint)return;
   Vector2 o=GUIUtility.GUIToScreenPoint(new Vector2(r.x,r.y));stageAt=new Rect(o.x,o.y,r.width,r.height);if(r.width<40f||r.height<40f)return;RmBuild b=desk.Bench.Draft;Color own=RacerMode.Factory(desk.Car);
   Vector3 f=RmMath.Axis(Vector3.up,desk.Yaw)*Vector3.forward;stage.Draw(desk.Car,b.Paint(own,1f-Math.Abs(f.z)),b.Glow==2?new Color(0f,0f,0f,0f):GlowOf(b,b.GlowColour(b.Paint(own,0f))),desk.Yaw,desk.Tilt,desk.Dist,Mathf.RoundToInt(r.width),Mathf.RoundToInt(r.height),b);desk.View=new RmView{Ok=stage.Picture!=null,Eye=stage.EyeAt,Rot=stage.EyeTurn,K=r.height*.5f/Mathf.Tan(17f*Mathf.Deg2Rad),Mid=stageAt.center};
   Ui.Fill(new Rect(r.x-1f,r.y-1f,r.width+2f,r.height+2f),Ui.Px(4),Ui.Line);if(stage.Picture!=null)GUI.DrawTexture(r,stage.Picture,ScaleMode.ScaleAndCrop,false);Ui.Write(new Rect(r.x+Ui.Px(12),r.yMax-Ui.Px(26),r.width,Ui.Px(20)),desk.StageHint,Ui.Caption,new Color(1f,1f,1f,.8f));}

  static Color GlowOf(RmBuild b,Color k){float power;Color c=GlowRules.At(b.Look.At(Lk.Glow),Time.unscaledTime,b.Look[Lk.GlowRate],0f,false,false,k,Color.HSVToRGB(b.Look[Lk.GlowHue],.92f,1f),0,FxQ.Calm,out power);power=Mathf.Min(1f,power);return new Color(c.r*power,c.g*power,c.b*power,1f);}
  // The third choice of "You race too" (RaceEditor.cs): what the car will race with, and the way to change it.
  internal static void Choice(){string model=PlayerDrive.Model;Ui.Hint(model.Length==0?"The car you get at random races with what you made of that model in the garage: pick a car above to be sure of it.":"The parts, set-up and paint this car has in your garage, in place of rolled numbers.");if(Ui.Button(Ic.Garage,"Open the garage",null,30f))OpenShop(model);}
 }

 // A car on a stage far below the map, seen by a camera of its own (as the car picker shows its models, but in the colour
 // asked for). Everything it makes is destroyed by Free (the city is left).
 internal sealed class GarageStage {
  static readonly Vector3 At=new Vector3(0f,-9000f,400f);
  internal RenderTexture Picture;internal Vector3 EyeAt;internal Quaternion EyeTurn;Camera cam;Light fill;Mesh floor;Material dark,neon;Texture2D soft;MaterialPropertyBlock mb;static int errors;
  void Make(){if(cam!=null)return;GameObject g=new GameObject("RaceLab garage camera");cam=g.AddComponent<Camera>();cam.enabled=false;cam.clearFlags=CameraClearFlags.SolidColor;cam.backgroundColor=new Color(.2f,.215f,.24f);cam.nearClipPlane=.1f;cam.farClipPlane=120f;cam.fieldOfView=34f;
   GameObject l=new GameObject("RaceLab garage fill light");fill=l.AddComponent<Light>();fill.type=LightType.Directional;fill.shadows=LightShadows.None;fill.enabled=false;mb=new MaterialPropertyBlock();
   floor=new Mesh{name="RaceLab garage floor"};floor.vertices=new[]{new Vector3(-1f,0f,-1f),new Vector3(-1f,0f,1f),new Vector3(1f,0f,1f),new Vector3(1f,0f,-1f)};floor.uv=new[]{new Vector2(0f,0f),new Vector2(0f,1f),new Vector2(1f,1f),new Vector2(1f,0f)};floor.colors=new[]{Color.white,Color.white,Color.white,Color.white};floor.triangles=new[]{0,1,2,0,2,3};floor.RecalculateBounds();
   const int n=64;soft=new Texture2D(n,n,TextureFormat.RGBA32,false){name="RaceLab garage floor",wrapMode=TextureWrapMode.Clamp};Color32[] px=new Color32[n*n];for(int y=0;y<n;y++)for(int x=0;x<n;x++){float dx=(x+.5f)/n*2f-1f,dy=(y+.5f)/n*2f-1f,a=Mathf.Clamp01(1f-Mathf.Sqrt(dx*dx+dy*dy));px[y*n+x]=new Color32(255,255,255,(byte)(255f*a*a*(3f-2f*a)));}soft.SetPixels32(px);soft.Apply(false);
   Shader s=Shader.Find("Sprites/Default");if(s!=null){dark=new Material(s){name="RaceLab garage floor",mainTexture=soft};neon=new Material(s){name="RaceLab garage glow",mainTexture=soft,renderQueue=3010};}}
  // Drawn into Picture now (in OnGUI's repaint).
  internal void Draw(VehicleInfo v,Color paint,Color glow,float yaw,float tilt,float dist,int w,int h,RmBuild b=null){try{Make();float over=w>1100?1f:1.5f;int pw=Mathf.Clamp(Mathf.RoundToInt(w*over),64,2048),ph=Mathf.Clamp(Mathf.RoundToInt(h*over),64,2048);
    if(Picture==null||Picture.width!=pw||Picture.height!=ph){if(Picture!=null){Picture.Release();UnityEngine.Object.Destroy(Picture);}Picture=new RenderTexture(pw,ph,24){name="RaceLab garage"};}
    if(v.m_mesh==null||v.m_material==null)return;Vector3 size=v.m_generatedInfo!=null?v.m_generatedInfo.m_size:v.m_mesh.bounds.size;int layer=v.gameObject.layer;cam.cullingMask=1<<layer;float len=Mathf.Max(size.z,3f);
    Quaternion q=RmMath.Axis(Vector3.up,yaw)*RmMath.Axis(Vector3.right,tilt);Vector3 mid=At+Vector3.up*(size.y*.42f),eye=mid-q*Vector3.forward*(dist*len*1.22f);eye.y=Mathf.Max(eye.y,At.y+.3f);if(!RmMath.Ok(eye))return;cam.transform.position=eye;cam.transform.rotation=q;EyeAt=eye-At;EyeTurn=q;
    if(dark!=null){float s=len*1.5f;dark.color=new Color(.42f,.46f,.54f,.6f);Graphics.DrawMesh(floor,Matrix4x4.TRS(At+Vector3.up*.005f,Quaternion.identity,new Vector3(s,1f,s)),dark,layer,cam);
     if(glow.a>0f){glow.a=.75f;neon.color=glow;Graphics.DrawMesh(floor,Matrix4x4.TRS(At+Vector3.up*.012f,Quaternion.identity,new Vector3(size.x*1.15f,1f,size.z*.78f)),neon,layer,cam);}}
    Car(v,paint,layer,b);RenderTexture active=RenderTexture.active;try{cam.targetTexture=Picture;StageLight.Render(cam,fill,q*Quaternion.Euler(35f,-35f,0f),1.85f,q*Quaternion.Euler(20f,140f,0f),1.05f,new Color(1f,1.01f,1.04f),new Color(.88f,.88f,.9f),new Color(.66f,.66f,.67f),StageLight.For(paint));}finally{cam.targetTexture=null;RenderTexture.active=active;}}
   catch(Exception ex){if(errors++<5)Debug.LogWarning("[RaceLab] Garage stage: "+ex);}}
  // As VehicleInfo.RenderMesh and VehicleAI.RenderInstanceEditor draw a model, with the colour given (they leave it out).
  void Car(VehicleInfo v,Color paint,int layer,RmBuild b=null){Vector4 light,tp;Color none;Matrix4x4 body,tyre;v.GetRenderParameters(At,Quaternion.identity,v.m_vehicleAI,out light,out none,out tp,out body,out tyre);VehicleManager vm=VehicleManager.instance;
   mb.Clear();mb.SetMatrix(vm.ID_TyreMatrix,tyre);mb.SetVector(vm.ID_TyrePosition,tp);mb.SetVector(vm.ID_LightState,light);mb.SetColor(vm.ID_Color,RmHooks.Lit(paint,false));mb.SetVectorArray(vm.ID_TyreLocation,Tyres(v));Graphics.DrawMesh(CarShell.MeshFor(v,b),body,v.m_material,layer,cam,0,mb);if(b!=null)CarSkin.Dress(v,b,paint,null,body,layer,cam,1f,true);
   if(v.m_subMeshes==null)return;const Vehicle.Flags on=Vehicle.Flags.Created|Vehicle.Flags.Spawned;foreach(VehicleInfo.MeshInfo m in v.m_subMeshes){if(m==null)continue;VehicleInfoBase s=m.m_subInfo;if(s==null||s.m_mesh==null||s.m_material==null||((m.m_vehicleFlagsRequired|m.m_vehicleFlagsForbidden)&on)!=m.m_vehicleFlagsRequired||(m.m_variationMask&~1)!=0||m.m_parkedFlagsRequired!=VehicleParked.Flags.None)continue;mb.SetVectorArray(vm.ID_TyreLocation,Tyres(s));Graphics.DrawMesh(s.m_mesh,body,s.m_material,layer,cam,0,mb);}}
  internal static Vector4[] Tyres(VehicleInfoBase v){return v.m_generatedInfo!=null&&v.m_generatedInfo.m_tyres!=null&&v.m_generatedInfo.m_tyres.Length>0?v.m_generatedInfo.m_tyres:VehicleInfo.s_EmptyTyreArray;}
  internal void Free(){if(cam!=null)UnityEngine.Object.Destroy(cam.gameObject);if(fill!=null)UnityEngine.Object.Destroy(fill.gameObject);if(Picture!=null){Picture.Release();UnityEngine.Object.Destroy(Picture);}foreach(UnityEngine.Object o in new UnityEngine.Object[]{floor,dark,neon,soft})if(o!=null)UnityEngine.Object.Destroy(o);cam=null;fill=null;Picture=null;floor=null;dark=neon=null;soft=null;}
 }
}
