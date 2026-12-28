using System;
using System.Collections.Generic;
using ColossalFramework.Globalization;
using UnityEngine;
namespace CitiesStreetRacing {
 // Car picker (v6, 2026-10-30, user: "a way to choose which cars can be used in a street race. Use a similar UI to
 // the Advanced Vehicle Options mod ... so it's easier for the player to see which vehicles they are actually
 // choosing"). Laid out like AVO: filters and search on top; a list of every loaded passenger-car model with its
 // picture, readable name and a "Can race" box; on the right a big 3D view (drag to turn, wheel to zoom, Paint
 // cycles the model's colour variants) with the chance and the category (no category numbers: each car is tuned on its own). Opened from the panel.
 public sealed class GarageWindow:MonoBehaviour {
  public static volatile bool Open;
  // v14 (user: "when the player has the Raceway DLC, they can use custom cars from the assets list (Custom made UI with easy
  // navigation), and put custom chosen vehicles in their own leagues or classes"): the same window as a Race Day car browser -
  // which cars are in the player's classes (RaceClasses); opened from the RaceWay Lab's Classes tab.
  public static volatile int ClassMode=-1;
  public static void OpenForClass(int c){ClassMode=c;Open=true;}
  static readonly string[] ClassFilters={"All","Workshop assets","In this class","In other classes","In no class","Street","Tuner","Muscle","Exotic"};
  UiWindow classWindow;int classFilter;
  Vector3 Stage=new Vector3(0,-9000,0);int spot; // (every picture is taken at a place of its own: a mesh drawn for one is still there for the next in the same frame)
  static readonly string[] Filters={"All","Street","Tuner","Muscle","Exotic","Can race","Blocked"};
  UiWindow window;Vector2 listScroll,rightScroll;string search="";string selected;int filter,paint;
  RenderTexture texture;Camera previewCamera;static GarageWindow instance;MaterialPropertyBlock block;float yaw=200f,pitch=18f,zoom=1f;bool spinning=true;
  readonly Dictionary<string,RenderTexture> thumbs=new Dictionary<string,RenderTexture>();int thumbsThisFrame,thumbFrame=-1;float saveAt;
  readonly List<VehicleInfo> list=new List<VehicleInfo>();int allowed;string listFor;float listAt;readonly Dictionary<string,string> titles=new Dictionary<string,string>();
  void Awake(){instance=this;}

  // Themed and resizable (StreetUI.cs): the list and the 3D view share the window's width and fill its height.
  void OnGUI(){if(saveAt>0f&&(Time.unscaledTime>saveAt||!Open))Keep();if(!Open||!Street.Active||RacerMode.On)return;if(ClassMode>=0){if(ClassMode>=RaceClasses.Count){ClassMode=-1;Open=false;return;}if(classWindow==null)classWindow=new UiWindow(984332,"Cars in your Race Day classes",new Rect(320,80,980,720),940f,660f,440f){Icon=Ic.Stadium,Tint=Ui.Info};UiWindow keep=window;window=classWindow;try{if(!window.Draw(Body)){Open=false;ClassMode=-1;}}finally{window=keep;}return;}
   if(window==null)window=new UiWindow(984331,"Cars that can race",new Rect(300,70,980,720),940f,660f,440f){Icon=Ic.Car};if(!window.Draw(Body))Open=false;if(window.Changed){window.Changed=false;saveAt=Time.unscaledTime+1.5f;}if(!Open&&saveAt>0f)Keep();}
  // every change is saved a moment after it is made, and when the window closes
  void Keep(){saveAt=0f;Garage.Save();Assets.Save();}

  // A readable name: the game's title for stock models, the Workshop asset name without its id and "_Data" otherwise.
  internal static string Nice(VehicleInfo v){string n=v.name;try{if(Locale.Exists("VEHICLE_TITLE",n))return Locale.Get("VEHICLE_TITLE",n);}catch(Exception){}
   int dot=n.IndexOf('.');if(dot>0&&dot<12){ulong id;if(ulong.TryParse(n.Substring(0,dot),out id))n=n.Substring(dot+1);}if(n.EndsWith("_Data"))n=n.Substring(0,n.Length-5);return n.Replace('_',' ');}
  static string WorkshopId(VehicleInfo v){int dot=v.name.IndexOf('.');ulong id;return dot>0&&ulong.TryParse(v.name.Substring(0,dot),out id)?id.ToString():null;}

  bool Passes(VehicleInfo v){int chance=Assets.Chance(v.name);
   if(ClassMode>=0){int now=RaceClasses.ClassOf(v.name);
    switch(classFilter){case 1:if(WorkshopId(v)==null)return false;break;case 2:if(now!=ClassMode)return false;break;case 3:if(now<0||now==ClassMode)return false;break;case 4:if(now>=0)return false;break;case 5:case 6:case 7:case 8:if(Garage.ClassOf(v.name)!=classFilter-5)return false;break;}
    return search.Length==0||v.name.IndexOf(search,StringComparison.OrdinalIgnoreCase)>=0||Nice(v).IndexOf(search,StringComparison.OrdinalIgnoreCase)>=0;}
   switch(filter){case 1:case 2:case 3:case 4:if(Garage.ClassOf(v.name)!=filter-1)return false;break;case 5:if(chance==0)return false;break;case 6:if(chance>0)return false;break;}
   return search.Length==0||v.name.IndexOf(search,StringComparison.OrdinalIgnoreCase)>=0||Nice(v).IndexOf(search,StringComparison.OrdinalIgnoreCase)>=0;}

  // The cars that match, worked out in the layout pass: at once when something was typed or chosen, else twice a second.
  string Title(VehicleInfo v){string t;if(!titles.TryGetValue(v.name,out t))titles[v.name]=t=Nice(v);return t;}
  void Match(){string key=ClassMode+"/"+classFilter+"/"+filter+"/"+search;if(Event.current.type!=EventType.Layout||key==listFor&&Time.unscaledTime<listAt)return;if(key!=listFor)listScroll.y=0f;listFor=key;listAt=Time.unscaledTime+.5f;list.Clear();allowed=0;foreach(VehicleInfo v in Assets.Loaded){if(v==null)continue;if(Assets.Chance(v.name)>0)allowed++;if(Passes(v))list.Add(v);}}
  void Allow(VehicleInfo v,bool on){Assets.Set(v.name,on?Math.Max(20,Assets.DefaultChance):0);}
  void Body(){float w=window.Inner,h=window.Rect.height;Match();
   // ---- top: filters, search, how many ----
   if(ClassMode>=0){CarClass[] all=RaceClasses.All;string[] classNames=new string[all.Length];for(int i=0;i<all.Length;i++)classNames[i]=all[i].Name+" ("+PanelText.Many(RaceClasses.CarsIn(i).Length,"car")+")";
    ClassMode=Ui.Stepper("Class to fill",ClassMode,classNames);classFilter=Ui.Grid(classFilter,ClassFilters,Math.Max(3,(int)(w/Ui.Px(120))));}
   else filter=Ui.Tabs(filter,Filters);
   GUILayout.BeginHorizontal();search=Ui.Field(search,"Find a car...",40,GUILayout.Width(Ui.Px(260)));GUILayout.Space(Ui.Px(8));
   GUILayout.Label(ClassMode>=0?PanelText.Many(RaceClasses.CarsIn(ClassMode).Length,"car")+" in "+RaceClasses.Name(ClassMode)+". Tick a car to put it in.":allowed+" of "+Assets.Loaded.Length+" car models can race. Tick the ones you want.",Ui.Muted);GUILayout.EndHorizontal();
   float listW=Mathf.Clamp(w*.56f,Ui.Px(300),Ui.Px(860)),bodyH=Math.Max(Ui.Px(180),h-Ui.Px(ClassMode<0?246:w<Ui.Px(700)?314:282));
   GUILayout.BeginHorizontal();
   // ---- left: the cars, as pictures ----
   GUILayout.BeginVertical(GUILayout.Width(listW));
   if(list.Count==0){Ui.Empty(Ic.Car,"No car matches","Try another name, or the All filter.");GUILayout.FlexibleSpace();}
   else{float gap=Ui.Px(8),area=listW-Ui.Px(16);int cols=Mathf.Clamp((int)((area+gap)/Ui.Px(138)),2,8);float tw=(area-gap*(cols-1))/cols,ph=Mathf.Round(tw*.58f),th=ph+Ui.Px(48),step=th+gap;int rows=(list.Count+cols-1)/cols;
    listScroll=Ui.BeginScroll(listScroll,GUILayout.Height(bodyH));Rect all=GUILayoutUtility.GetRect(area,rows*step,GUILayout.Width(area),GUILayout.Height(rows*step));
    if(Event.current.type!=EventType.Layout){int first=Mathf.Max(0,(int)(listScroll.y/step)),last=Mathf.Min(rows,first+(int)(bodyH/step)+2);for(int i=first*cols;i<list.Count&&i<last*cols;i++)Tile(new Rect(Mathf.Round(all.x+i%cols*(tw+gap)),all.y+i/cols*step,Mathf.Round(tw),th),ph,list[i]);}
    Ui.EndScroll();}
   GUILayout.BeginHorizontal();
   if(ClassMode>=0){string cn=RaceClasses.Name(ClassMode);GUI.enabled=list.Count>0;if(Ui.Button(Ic.Plus,"Add these "+list.Count))PutAll(ClassMode);if(Ui.Sure("Take these out","Take "+list.Count+" out?",null,34f,Ic.Minus))PutAll(-1);GUI.enabled=true;}
   else{GUI.enabled=list.Count>0;if(Ui.Button(Ic.Check,"Allow these "+list.Count))foreach(VehicleInfo v in list)Allow(v,true);if(Ui.Sure("Block these "+list.Count,"Block all "+list.Count+"?",null,34f,Ic.Close))foreach(VehicleInfo v in list)Allow(v,false);GUI.enabled=true;}
   GUILayout.EndHorizontal();GUILayout.EndVertical();GUILayout.Space(Ui.Px(14));
   // ---- right: the chosen car ----
   float rightW=w-listW-Ui.Px(20);GUILayout.BeginVertical(GUILayout.Width(rightW));rightScroll=Ui.BeginScroll(rightScroll,GUILayout.Height(bodyH+Ui.Px(40)));
   VehicleInfo pick=null;foreach(VehicleInfo v in Assets.Loaded)if(v!=null&&v.name==selected){pick=v;break;}if(pick==null&&list.Count>0&&Event.current.type==EventType.Layout){pick=list[0];selected=pick.name;}
   if(pick==null)Ui.Hint("Click a car to see it here.");
   else{float pw=rightW-Ui.Px(20),ph=Mathf.Round(Mathf.Min(pw*.62f,bodyH*.55f));Rect r=GUILayoutUtility.GetRect(pw,ph,GUILayout.Width(pw),GUILayout.Height(ph));Ui.Fill(r,Ui.Px(8),new Color(.13f,.14f,.16f));Preview(pick);if(texture!=null&&Event.current.type==EventType.Repaint)GUI.DrawTexture(new Rect(r.x+3f,r.y+3f,r.width-6f,r.height-6f),texture,ScaleMode.ScaleAndCrop,false);Orbit(r);Paints(r,pick);
    float b=Ui.Px(28);if(Ui.IconButton(new Rect(r.xMax-b-4f,r.y+4f,b,b),Ic.Refresh,"Back to the first view")){yaw=200f;pitch=18f;zoom=1f;spinning=true;}
    GUILayout.Label(Title(pick),Ui.H1);Ui.Hint("Drag the car to turn it; the wheel zooms; the dots are its paints.");
    if(ClassMode>=0){CarClass[] all=RaceClasses.All;string[] opts=new string[all.Length+1];opts[0]="No class";for(int i=0;i<all.Length;i++)opts[i+1]=all[i].Name;
     GUILayout.Label("Its Race Day class",Ui.Bold);int now=RaceClasses.ClassOf(pick.name),nc=Ui.Grid(now+1,opts,Math.Max(2,(int)(rightW/Ui.Px(130))))-1;if(nc!=now){RaceClasses.Put(pick.name,nc);listAt=0f;RaceWayPanel.ClassCarsChanged();}
     Ui.Hint(nc>=0?"Races and leagues of "+RaceClasses.Name(nc)+" can use this car. A car added now races after the city is loaded again: its race-car copy, in its team's colours, is made then.":"In no class: only open races can use it.");}
    else{int chance=Assets.Chance(pick.name);bool can=Ui.Switch(chance>0,"Can race","Off: this model never joins a race.");if(can!=(chance>0)){Allow(pick,can);listAt=0f;}
     chance=Assets.Chance(pick.name);if(chance>0){int c=Ui.IntSlider("How often it turns up",chance,1,100,chance+"%","The chance that a car of this model is asked to a race meet.");if(c!=chance)Assets.Set(pick.name,c);}
     int cls=Garage.ClassOf(pick.name);GUILayout.Label("Kind of car",Ui.Bold);int nc=Ui.Tabs(cls,ClassNames());if(nc!=cls){Garage.Assign(pick.name,nc);listAt=0f;}
     // no category numbers: every car is tuned on its own each race (weight from its size, power, suspension, tyres,
     // brakes, drivetrain), so the last tune it raced with says more
     string tune=RaceEngine.LastTune(pick.name);Ui.Hint(tune.Length>0?"Last raced as: "+tune:"Tuned on its own every race: weight from its size, power, suspension, tyres, brakes and drivetrain.");}
    string ws=WorkshopId(pick);GUILayout.Label(ws!=null?"Workshop item "+ws+"  ·  "+pick.name:pick.name,Ui.Small);}
   if(ClassMode<0){Ui.Section("Models you haven't set");Assets.DefaultChance=Ui.IntSlider("How often they turn up",Assets.DefaultChance,0,100,Assets.DefaultChance==0?"never":Assets.DefaultChance+"%","Every car model you haven't ticked or blocked yourself. At 0% only the cars you tick can race.");}
   Ui.Hint("Changes save themselves.");Ui.EndScroll();GUILayout.EndVertical();GUILayout.EndHorizontal();}
  void PutAll(int c){List<string> names=new List<string>();foreach(VehicleInfo v in list)if(c>=0||RaceClasses.ClassOf(v.name)==ClassMode)names.Add(v.name);RaceClasses.PutAll(names,c);listAt=0f;RaceWayPanel.ClassCarsChanged();}
  // One car: its picture, a tick to let it race, its name. A click anywhere else on it chooses it.
  void Tile(Rect r,float ph,VehicleInfo v){Event e=Event.current;bool sel=v.name==selected,hot=Ui.Hot(r);int cls=RaceClasses.ClassOf(v.name),chance=Assets.Chance(v.name);bool on=ClassMode>=0?cls==ClassMode:chance>0;float b=Ui.Px(26);Rect tick=new Rect(r.xMax-b-Ui.Px(4),r.y+Ui.Px(4),b,b);
   if(e.type==EventType.MouseDown&&e.button==0&&hot){GUIUtility.keyboardControl=0;if(!tick.Contains(e.mousePosition))selected=v.name;else{if(ClassMode>=0){RaceClasses.Put(v.name,on?-1:ClassMode);RaceWayPanel.ClassCarsChanged();}else Allow(v,!on);GUI.changed=true;}e.Use();return;}
   if(e.type!=EventType.Repaint)return;Ui.Fill(r,Ui.Px(8),sel?Ui.Accent:hot?Ui.Quiet:Ui.CardHover);float q=sel?2f:1f;Rect face=new Rect(r.x+q,r.y+q,r.width-2f*q,r.height-2f*q);Ui.Fill(face,Ui.Px(8),Ui.Card);
   Thumb(new Rect(face.x+Ui.Px(3),face.y+Ui.Px(3),face.width-Ui.Px(6),ph-Ui.Px(3)),v);if(!on)Ui.Fill(new Rect(face.x,face.y,face.width,ph),Ui.Px(8),new Color(Ui.Card.r,Ui.Card.g,Ui.Card.b,.45f));
   Ui.Write(new Rect(r.x+Ui.Px(8),r.y+ph+Ui.Px(5),r.width-Ui.Px(14),Ui.Px(20)),Title(v),Ui.One,Color.white);Ui.Write(new Rect(r.x+Ui.Px(8),r.y+ph+Ui.Px(25),r.width-Ui.Px(14),Ui.Px(16)),ClassMode>=0?cls>=0?RaceClasses.Name(cls):WorkshopId(v)!=null?"Workshop, no class":"No class":Garage.Classes[Garage.ClassOf(v.name)].Name+(chance>0?"  ·  "+chance+"%":"  ·  never"),Ui.Caption,Color.white);
   Ui.Fill(tick,Ui.Px(6),on?Ui.Accent:new Color(.04f,.05f,.066f,.85f));if(on)Ui.Icon(new Rect(tick.x+Ui.Px(4),tick.y+Ui.Px(4),b-Ui.Px(8),b-Ui.Px(8)),Ic.Check,Color.white);Ui.Tip(tick,ClassMode>=0?on?"Take it out of the class":"Put it in the class":on?"It can race. Click to stop it.":"Click to let it race.");}
  // The model's own paints, as dots under it; the button goes to the next.
  static Color Variant(VehicleInfo v,int n){return !v.m_useColorVariations||n==0?v.m_color0:n==1?v.m_color1:n==2?v.m_color2:v.m_color3;}
  void Paints(Rect r,VehicleInfo v){if(!v.m_useColorVariations)return;float b=Ui.Px(22),x=r.x+Ui.Px(8),y=r.yMax-b-Ui.Px(8);if(Ui.IconButton(new Rect(x,y-Ui.Px(3),Ui.Px(28),Ui.Px(28)),Ic.Paint,"Next paint"))paint=(paint+1)%4;x+=Ui.Px(34);
   for(int i=0;i<4;i++){Rect d=new Rect(x+i*(b+Ui.Px(5)),y,b,b);if(Event.current.type==EventType.MouseDown&&Event.current.button==0&&Ui.Hot(d)){paint=i;Event.current.Use();}Color c=Variant(v,i);c.a=1f;Ui.Fill(d,b*.5f,i==paint?Color.white:new Color(0f,0f,0f,.5f));Ui.Fill(new Rect(d.x+2f,d.y+2f,b-4f,b-4f),b*.5f,c);}}

  static string[] ClassNames(){RacerClass[] c=Garage.Classes;string[] n=new string[c.Length];for(int i=0;i<c.Length;i++)n[i]=c[i].Name;return n;}

  // Drag inside the view turns the car, the wheel zooms.
  void Orbit(Rect r){Event e=Event.current;int id=GUIUtility.GetControlID(FocusType.Passive);if(e.type==EventType.MouseUp&&GUIUtility.hotControl==id){GUIUtility.hotControl=0;e.Use();return;}bool mine=GUIUtility.hotControl==id;if(!mine&&!Ui.Hot(r))return;
   if(e.type==EventType.MouseDown&&e.button==0&&e.mousePosition.y<r.yMax-Ui.Px(36)&&e.mousePosition.y>r.y+Ui.Px(34)){GUIUtility.hotControl=id;GUIUtility.keyboardControl=0;e.Use();}
   else if(e.type==EventType.MouseDrag&&mine){yaw-=e.delta.x*.6f;pitch=Mathf.Clamp(pitch+e.delta.y*.4f,-5f,70f);spinning=false;e.Use();}
   else if(e.type==EventType.ScrollWheel){zoom=Mathf.Clamp(zoom*(e.delta.y>0?1.1f:.9f),.45f,2.2f);e.Use();}}

  // The picture of a model for another window (the Race maker's own-car list): Repaint only.
  internal static void Picture(Rect r,VehicleInfo v){if(instance!=null&&v!=null&&Event.current.type==EventType.Repaint)instance.Thumb(r,v);}
  // A model in a paint of its own (the racer's car, from the garage): one picture, made again when either changes.
  RenderTexture own;string ownOf;
  internal static void Picture(Rect r,VehicleInfo v,Color paint){GarageWindow g=instance;if(g==null||v==null||Event.current.type!=EventType.Repaint)return;string key=v.name+(Color32)paint;if(g.own==null)g.own=new RenderTexture(640,360,16){name="Street Racing own car"};
   if(g.ownOf!=key||!g.own.IsCreated()){g.ownOf=key;g.own.Create();g.RenderModel(v,g.own,215f,14f,.92f,paint);}GUI.DrawTexture(r,g.own,ScaleMode.ScaleAndCrop,false);}
  // A model's picture: its own Workshop thumbnail, else a small 3D render made once (two per frame at most).
  void Thumb(Rect r,VehicleInfo v){if(thumbFrame!=Time.frameCount){thumbFrame=Time.frameCount;thumbsThisFrame=0;}
   if(v.m_Atlas!=null&&!string.IsNullOrEmpty(v.m_Thumbnail)){ColossalFramework.UI.UITextureAtlas.SpriteInfo sp=v.m_Atlas[v.m_Thumbnail];if(sp!=null&&v.m_Atlas.texture!=null){if(Event.current.type==EventType.Repaint)GUI.DrawTextureWithTexCoords(FitAspect(r,sp.width/(float)Math.Max(1,sp.height)),v.m_Atlas.texture,sp.region);return;}}
   RenderTexture t;if(!thumbs.TryGetValue(v.name,out t)||t==null||!t.IsCreated()){if(Event.current.type!=EventType.Repaint||thumbsThisFrame>=2){Ui.Icon(new Rect(r.center.x-Ui.Px(12),r.center.y-Ui.Px(12),Ui.Px(24),Ui.Px(24)),Ic.Car,Ui.Quiet);return;}thumbsThisFrame++;if(thumbs.Count>240)Drop();if(t==null)t=new RenderTexture(192,112,16){name="Street Racing thumb"};t.Create();thumbs[v.name]=t;RenderModel(v,t,200f,15f,1f,0);} /* (IsCreated: a picture is lost with the graphics device - full screen switched, say) */
   GUI.DrawTexture(r,t,ScaleMode.ScaleAndCrop,false);}
  static Rect FitAspect(Rect r,float aspect){float w=r.width,h=r.height;if(w/h>aspect)w=h*aspect;else h=w/aspect;return new Rect(r.x+(r.width-w)*.5f,r.y+(r.height-h)*.5f,w,h);}

  // The private stage: a camera far below the map renders one model into a texture.
  void Stage3D(){if(previewCamera!=null)return;GameObject cam=new GameObject("Street Racing garage camera");previewCamera=cam.AddComponent<Camera>();previewCamera.enabled=false;previewCamera.clearFlags=CameraClearFlags.SolidColor;previewCamera.backgroundColor=new Color(.13f,.14f,.16f);previewCamera.nearClipPlane=.1f;previewCamera.farClipPlane=200f;previewCamera.fieldOfView=35f;}
  // Drawn the way the game draws its own vehicle previews (VehicleInfo.RenderMesh and VehicleAI.RenderInstanceEditor: the
  // tyre and light data the vehicle shader needs), on the vehicle's layer, for this camera only - and with the paint, which
  // the game's leaves out (v20: every car was shown in its texture's own white).
  void Model(VehicleInfo v,Quaternion turn,Color c){Vector4 light,tyres;Color no;Matrix4x4 body,wheel;v.GetRenderParameters(Stage,turn,v.m_vehicleAI,out light,out no,out tyres,out body,out wheel);VehicleManager vm=VehicleManager.instance;if(block==null)block=new MaterialPropertyBlock();
   block.Clear();block.SetMatrix(vm.ID_TyreMatrix,wheel);block.SetVector(vm.ID_TyrePosition,tyres);block.SetVector(vm.ID_LightState,light);block.SetColor(vm.ID_Color,RmHooks.Lit(c,false));block.SetVectorArray(vm.ID_TyreLocation,Tyres(v.m_generatedInfo));
   Mesh mesh=v.m_mesh!=null?v.m_mesh:v.m_lodMesh;Material mat=v.m_mesh!=null&&v.m_material!=null?v.m_material:v.m_lodMaterial;if(mesh!=null&&mat!=null)Graphics.DrawMesh(mesh,body,mat,v.gameObject.layer,previewCamera,0,block);if(v.m_subMeshes==null)return;
   Vehicle data=new Vehicle{m_raceTeam=ushort.MaxValue};foreach(VehicleInfo.MeshInfo m in v.m_subMeshes){if(m==null||m.m_subInfo==null||((m.m_vehicleFlagsRequired|m.m_vehicleFlagsForbidden)&(Vehicle.Flags.Created|Vehicle.Flags.Spawned))!=m.m_vehicleFlagsRequired||m.m_parkedFlagsRequired!=VehicleParked.Flags.None)continue;VehicleInfoBase s=m.m_subInfo;if(s.m_mesh==null||s.m_material==null)continue;
    v.m_vehicleAI.SetSubMeshParameters(block,s,ref data);block.SetVectorArray(vm.ID_TyreLocation,Tyres(s.m_generatedInfo));Graphics.DrawMesh(s.m_mesh,body,s.m_material,v.gameObject.layer,previewCamera,0,block);}}
  static Vector4[] Tyres(VehicleInfoGen g){return g!=null&&g.m_tyres!=null&&g.m_tyres.Length>0?g.m_tyres:VehicleInfo.s_EmptyTyreArray;}
  void RenderModel(VehicleInfo v,RenderTexture target,float y,float p,float z,int variant){RenderModel(v,target,y,p,z,Variant(v,variant));}
  void RenderModel(VehicleInfo v,RenderTexture target,float y,float p,float z,Color paintNow){Stage3D();
   Mesh mesh=v.m_mesh!=null?v.m_mesh:v.m_lodMesh;if(mesh==null)return;spot=(spot+1)%16;Stage.x=spot*400f;previewCamera.cullingMask=1<<v.gameObject.layer;
   Bounds b=mesh.bounds;float size=Mathf.Max(2f,b.size.magnitude)*z;Quaternion turn=Quaternion.Euler(0,y,0);Vector3 center=Stage+turn*b.center;
   previewCamera.transform.position=center+Quaternion.Euler(p,0,0)*new Vector3(0,0,-size*1.25f);previewCamera.transform.LookAt(center);
   try{Model(v,turn,paintNow);}catch(Exception){} // (an odd Workshop model: an empty picture)
   RenderTexture active=RenderTexture.active;try{previewCamera.targetTexture=target;RenderTexture.active=target;Studio(delegate{previewCamera.Render();});}finally{previewCamera.targetTexture=null;RenderTexture.active=active;}}
  // Studio lighting for the preview only: for the instant the preview renders, the game's sun becomes a bright key light
  // over the camera's shoulder, a fill light comes on from the other side and the ambient is a neutral grey; all of it is
  // put back straight after, so the city keeps its own time of day.
  void Studio(Action render){Light sun=RenderManager.instance.MainLight;if(fill==null){GameObject g=new GameObject("Street Racing preview fill light");fill=g.AddComponent<Light>();fill.type=LightType.Directional;fill.shadows=LightShadows.None;fill.enabled=false;}
   fill.cullingMask=previewCamera.cullingMask;Quaternion view=previewCamera.transform.rotation;
   bool sunOn=sun!=null&&sun.enabled;float sunI=sun!=null?sun.intensity:0f;Color sunC=sun!=null?sun.color:Color.white;Quaternion sunR=sun!=null?sun.transform.rotation:Quaternion.identity;LightShadows sunS=sun!=null?sun.shadows:LightShadows.None;
   UnityEngine.Rendering.AmbientMode am=RenderSettings.ambientMode;Color sky=RenderSettings.ambientSkyColor,eq=RenderSettings.ambientEquatorColor,gr=RenderSettings.ambientGroundColor,amb=RenderSettings.ambientLight;float ai=RenderSettings.ambientIntensity;bool fog=RenderSettings.fog;
   try{if(sun!=null){sun.enabled=true;sun.intensity=1.25f;sun.color=new Color(1f,.97f,.92f);sun.transform.rotation=view*Quaternion.Euler(35f,-35f,0f);sun.shadows=LightShadows.None;}
    fill.transform.rotation=view*Quaternion.Euler(20f,140f,0f);fill.intensity=.55f;fill.color=new Color(.85f,.9f,1f);fill.enabled=true;
    RenderSettings.ambientMode=UnityEngine.Rendering.AmbientMode.Trilight;RenderSettings.ambientSkyColor=new Color(.62f,.64f,.68f);RenderSettings.ambientEquatorColor=new Color(.5f,.5f,.52f);RenderSettings.ambientGroundColor=new Color(.32f,.32f,.33f);RenderSettings.ambientIntensity=1f;RenderSettings.fog=false;
    render();}
   finally{fill.enabled=false;if(sun!=null){sun.enabled=sunOn;sun.intensity=sunI;sun.color=sunC;sun.transform.rotation=sunR;sun.shadows=sunS;}RenderSettings.ambientMode=am;RenderSettings.ambientSkyColor=sky;RenderSettings.ambientEquatorColor=eq;RenderSettings.ambientGroundColor=gr;RenderSettings.ambientLight=amb;RenderSettings.ambientIntensity=ai;RenderSettings.fog=fog;}}
  Light fill;
  void Preview(VehicleInfo v){if(texture==null)texture=new RenderTexture(720,440,16){name="Street Racing garage preview"};if(Event.current!=null&&Event.current.type!=EventType.Repaint)return;if(spinning)yaw+=Mathf.Min(.1f,Time.unscaledDeltaTime)*30f; /* (once a frame: every event turned it) */
   RenderModel(v,texture,yaw,pitch,zoom,paint);}
  void OnDestroy(){if(saveAt>0f)Keep();Open=false;ClassMode=-1;if(instance==this)instance=null;if(fill!=null)Destroy(fill.gameObject);if(previewCamera!=null)Destroy(previewCamera.gameObject);if(texture!=null){texture.Release();Destroy(texture);}if(own!=null){own.Release();Destroy(own);}Drop();}
  void Drop(){foreach(RenderTexture t in thumbs.Values)if(t!=null){t.Release();Destroy(t);}thumbs.Clear();}
 }
}
