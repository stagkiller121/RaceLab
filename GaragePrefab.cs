using System;
using System.Collections;
using System.Reflection;
using ColossalFramework;
using ColossalFramework.Globalization;
using ColossalFramework.UI;
using UnityEngine;
namespace CitiesStreetRacing {
 public sealed class RaceGarageAI:PlayerBuildingAI {
  public override bool RequireRoadAccess(){return true;}
  public override bool EnableNotUsedGuide(){return false;} // (a guide would write our name into the save)
  public override Color GetColor(ushort id,ref Building data,InfoManager.InfoMode mode,InfoManager.SubInfoMode sub){return mode==InfoManager.InfoMode.None?GaragePrefab.Accent:base.GetColor(id,ref data,mode,sub);}
 }
 // The race garage as a building of the game. Made at the one moment that works with the game's loader and with the
 // Loading Screen Mod alike: when the managers check their references - every prefab is loaded, nothing is bound yet.
 public sealed class GaragePrefab:IRenderableManager {
  public const string Name="RaceLab Garage"; // in the saves: never change it (no dot: that is a workshop asset's name)
  public static Color Accent=new Color(1f,.43f,.13f);
  static GaragePrefab me;static bool on;static Mesh mesh,far;static Texture2D[] maps;static Material skin,farSkin;static UITextureAtlas thumbs,tips;static BuildingInfoGen gen;static bool heard;
  public static BuildingInfo Info{get{return PrefabCollection<BuildingInfo>.LoadedExists(Name)?PrefabCollection<BuildingInfo>.FindLoaded(Name):null;}}
  // Loading.OnCreated / OnReleased
  public static void Hook(){on=true;if(me==null){me=new GaragePrefab();RenderManager.RegisterRenderableManager(me);}if(!heard){heard=true;LocaleManager.eventLocaleChanged+=Words;LocaleManager.eventLocaleChanged+=CarShopPrefab.Words;}}
  public static void Unhook(){on=false;if(heard){heard=false;LocaleManager.eventLocaleChanged-=Words;LocaleManager.eventLocaleChanged-=CarShopPrefab.Words;}}
  public void CheckReferences(){if(!on)return;Singleton<LoadingManager>.instance.QueueLoadingAction(Register());Singleton<LoadingManager>.instance.QueueLoadingAction(CarShopPrefab.Register());}
  static IEnumerator Register(){try{Make();}catch(Exception ex){Debug.LogError("[RaceLab] Garage building: "+ex);}yield return 0;}
  static void Make(){if(PrefabCollection<BuildingInfo>.LoadedExists(Name))return;SimulationManager.UpdateMode mode=Singleton<SimulationManager>.instance.m_metaData.m_updateMode;
   if(mode!=SimulationManager.UpdateMode.LoadGame&&mode!=SimulationManager.UpdateMode.NewGameFromMap&&mode!=SimulationManager.UpdateMode.NewGameFromScenario)return;
   BuildingInfo like=null;for(uint i=0;i<PrefabCollection<BuildingInfo>.LoadedCount();i++){BuildingInfo b=PrefabCollection<BuildingInfo>.GetLoaded(i);if(b!=null&&b.m_material!=null&&b.m_material.shader!=null&&b.m_material.shader.name=="Custom/Buildings/Building/Default"){like=b;break;}}
   if(like==null)throw new Exception("no building to take the shader from");Look(like.m_material.shader);
   GameObject lod=new GameObject(Name+" LOD");lod.SetActive(false);lod.layer=like.gameObject.layer;lod.AddComponent<MeshFilter>().sharedMesh=far;lod.AddComponent<MeshRenderer>().sharedMaterial=farSkin;
   GameObject go=new GameObject(Name);go.SetActive(false);go.layer=like.gameObject.layer;go.AddComponent<MeshFilter>().sharedMesh=mesh;go.AddComponent<MeshRenderer>().sharedMaterial=skin;
   RaceGarageAI ai=go.AddComponent<RaceGarageAI>();ai.m_constructionCost=15000;ai.m_maintenanceCost=240;ai.m_electricityConsumption=0;ai.m_waterConsumption=0;ai.m_sewageAccumulation=0;ai.m_garbageAccumulation=0;ai.m_fireHazard=0;ai.m_fireTolerance=20;ai.m_ignoreNoPropsWarning=true;
   ItemClass c=ScriptableObject.CreateInstance<ItemClass>();c.name="RaceLab Garage";c.m_service=ItemClass.Service.Road;c.m_subService=ItemClass.SubService.None;c.m_level=ItemClass.Level.Level1;c.m_layer=ItemClass.Layer.Default;
   BuildingInfo g=go.AddComponent<BuildingInfo>();g.m_class=c;g.m_placementStyle=ItemClass.Placement.Manual;g.m_availableIn=ItemClass.Availability.Game;g.m_placementMode=BuildingInfo.PlacementMode.Roadside;
   g.m_cellWidth=GarageModel.CellsX;g.m_cellLength=GarageModel.CellsZ;g.m_fullPavement=true;g.m_flattenTerrain=true;g.m_flattenFullArea=true;g.m_useColorVariations=false;
   g.m_props=new BuildingInfo.Prop[0];g.m_paths=new BuildingInfo.PathInfo[0];g.m_subMeshes=new BuildingInfo.MeshInfo[0];g.m_subBuildings=new BuildingInfo.SubInfo[0];g.m_cellSurfaces=new TerrainModify.Surface[0];g.m_pavementAreas=new Vector2[0];g.m_lodObject=lod;
   if(gen==null){gen=ScriptableObject.CreateInstance<BuildingInfoGen>();gen.name=Name+" (GeneratedInfo)";gen.hideFlags=HideFlags.DontUnloadUnusedAsset;g.m_generatedInfo=gen;g.CalculateGeneratedInfo();}else g.m_generatedInfo=gen; // once per mesh: it changes the mesh
   g.m_Atlas=thumbs;g.m_Thumbnail="RaceLabGarage";g.m_InfoTooltipAtlas=tips;g.m_InfoTooltipThumbnail="RaceLabGarageTip";g.m_UIPriority=900;
   typeof(PrefabInfo).GetField("m_UICategory",BindingFlags.Instance|BindingFlags.NonPublic|BindingFlags.Public).SetValue(g,Category());
   Words();PrefabCollection<BuildingInfo>.InitializePrefabs("RaceLab",g,null);if(!PrefabCollection<BuildingInfo>.LoadedExists(Name)){Debug.LogError("[RaceLab] The garage building was refused.");return;}g.CheckReferences();}
  // The road menu's tab for it: one the player has, the most fitting first.
  static string Category(){FieldInfo f=typeof(PrefabInfo).GetField("m_UICategory",BindingFlags.Instance|BindingFlags.NonPublic|BindingFlags.Public);string[] want={"RoadsRacesAndParades","RoadsMaintenance","RoadsRoadTolls","RoadsIntersection"};int best=want.Length-1;
   for(uint i=0;i<PrefabCollection<BuildingInfo>.LoadedCount();i++){BuildingInfo b=PrefabCollection<BuildingInfo>.GetLoaded(i);if(b==null||b.m_class==null||b.m_class.m_service!=ItemClass.Service.Road||b.m_placementStyle!=ItemClass.Placement.Manual)continue;int k=Array.IndexOf(want,f.GetValue(b) as string);if(k>=0&&k<best)best=k;}return want[best];}
  static void Words(){try{FieldInfo f=typeof(LocaleManager).GetField("m_Locale",BindingFlags.Instance|BindingFlags.NonPublic);Locale l=f==null||!SingletonLite<LocaleManager>.exists?null:f.GetValue(SingletonLite<LocaleManager>.instance) as Locale;if(l==null)return;
   Word(l,"BUILDING_TITLE","Race garage");Word(l,"BUILDING_SHORT_DESC","Paint and tune your racer's car.");Word(l,"BUILDING_DESC","Where your racer's car is painted and tuned. Click it, or drive up to its doors as a racer.");}catch(Exception ex){Debug.LogWarning("[RaceLab] Garage names: "+ex.Message);}}
  static void Word(Locale l,string id,string text){if(!Locale.Exists(id,Name))l.AddLocalizedString(new Locale.Key{m_Identifier=id,m_Key=Name},text);}
  static void Look(Shader s){if(mesh!=null&&gen!=null&&far!=null&&skin!=null&&farSkin!=null&&maps!=null&&maps[0]!=null&&maps[3]!=null&&thumbs!=null&&tips!=null)return;
   GarageModel.Texel[] t=GarageModel.Paint();GarageModel.MeshData near=GarageModel.Build(false);mesh=ToMesh(near,Name);far=ToMesh(GarageModel.Build(true),Name+" LOD");gen=null;
   Color32[] a=GarageModel.Diffuse(t),x=GarageModel.Xys(t),c=GarageModel.Aci(t);int n=GarageModel.T;
   maps=new[]{Tex(a,n,n,false,true),Tex(x,n,n,true,true),Tex(c,n,n,true,true),Tex(GarageModel.Shrink(a,n,8),n/8,n/8,false,false),Tex(GarageModel.Shrink(x,n,8),n/8,n/8,true,false),Tex(GarageModel.Shrink(c,n,8),n/8,n/8,true,false)};
   skin=Skin(s,0);farSkin=Skin(s,3);
   Texture2D pic=new Texture2D(AssetImporterThumbnails.thumbWidth,AssetImporterThumbnails.thumbHeight,TextureFormat.ARGB32,false,false){name="RaceLabGarage"};pic.SetPixels32(GarageModel.Picture(t,near,pic.width,pic.height,Accent));pic.Apply(false);Texture2D[] five={pic,null,null,null,null};AssetImporterThumbnails.GenerateMissingThumbnailVariants(ref five);thumbs=AssetImporterThumbnails.CreateThumbnailAtlas(five,Name);
   Texture2D tip=new Texture2D(492,147,TextureFormat.ARGB32,false,false){name="RaceLabGarageTip"};tip.SetPixels32(GarageModel.Picture(t,near,492,147,Accent));tip.Apply(false);tips=AssetImporterThumbnails.CreateThumbnailAtlas(new[]{tip},Name+" tip");
   foreach(UnityEngine.Object o in new UnityEngine.Object[]{mesh,far,skin,farSkin,maps[0],maps[1],maps[2],maps[3],maps[4],maps[5]})o.hideFlags=HideFlags.DontUnloadUnusedAsset;}
  static Mesh ToMesh(GarageModel.MeshData d,string name){Mesh m=new Mesh{name=name};m.SetVertices(d.V);m.SetNormals(d.N);m.SetTangents(d.G);m.SetUVs(0,d.U);m.SetTriangles(d.I,0);m.RecalculateBounds();return m;}
  // The small ones (mips false) go into the one picture the game packs of ALL far models: compressed and with their smaller
  // sizes like the game's own (DXT1), or that whole picture would be made uncompressed, 8 times its memory, in every city.
  static Texture2D Tex(Color32[] p,int w,int h,bool linear,bool mips){Texture2D t=new Texture2D(w,h,TextureFormat.RGB24,true,linear){name="RaceLab garage",wrapMode=TextureWrapMode.Clamp,filterMode=mips?FilterMode.Trilinear:FilterMode.Bilinear,anisoLevel=mips?4:1};t.SetPixels32(p);t.Apply(true);if(!mips)t.Compress(false);return t;} // stays readable: the far models' shared picture is packed from it
  static Material Skin(Shader s,int k){Material m=new Material(s){name="RaceLab garage"};m.SetTexture("_MainTex",maps[k]);m.SetTexture("_XYSMap",maps[k+1]);m.SetTexture("_ACIMap",maps[k+2]);m.SetColor("_Color",Color.white);return m;}
  // the rest of what the game asks of a manager
  static readonly DrawCallData none=new DrawCallData();
  public string GetName(){return "RaceLab garage";}
  public DrawCallData GetDrawCallData(){return none;}
  public void BeginRendering(RenderManager.CameraInfo c){} public void EndRendering(RenderManager.CameraInfo c){} public void BeginOverlay(RenderManager.CameraInfo c){} public void EndOverlay(RenderManager.CameraInfo c){} public void UndergroundOverlay(RenderManager.CameraInfo c){}
  public void InitRenderData(){}
  public bool CalculateGroupData(int x,int z,int layer,ref int v,ref int t,ref int o,ref RenderGroup.VertexArrays a){return false;}
  public void PopulateGroupData(int x,int z,int layer,ref int v,ref int t,Vector3 at,RenderGroup.MeshData d,ref Vector3 min,ref Vector3 max,ref float far,ref float near,ref bool shade){}
 }
 // "Open the garage" on the game's own panel of the building.
 public sealed class GarageButton:MonoBehaviour {
  UIButton b;CityServiceWorldInfoPanel panel;float next;
  void Update(){if(b==null){if(Time.unscaledTime<next)return;next=Time.unscaledTime+1f;panel=UIView.library.Get<CityServiceWorldInfoPanel>(typeof(CityServiceWorldInfoPanel).Name);if(panel==null||panel.component==null)return;b=panel.component.AddUIComponent<UIButton>();b.name="RaceLabOpenGarage";b.text="Open the garage";b.size=new Vector2(170f,32f);b.textScale=.9f;
    b.normalBgSprite="ButtonMenu";b.hoveredBgSprite="ButtonMenuHovered";b.pressedBgSprite="ButtonMenuPressed";b.disabledBgSprite="ButtonMenuDisabled";b.eventClick+=(k,e)=>{e.Use();WorldInfoPanel.Hide<CityServiceWorldInfoPanel>();GarageShop.OpenShop(null);};b.isVisible=false;}
   if(!panel.component.isVisible){if(b.isVisible)b.isVisible=false;return;}ushort id=WorldInfoPanel.GetCurrentInstanceID().Building;bool ours=id!=0&&GarageCity.Is(id);if(b.isVisible!=ours)b.isVisible=ours;if(ours){UIView v=UIView.GetAView();bool low=v!=null&&panel.component.absolutePosition.y+panel.component.height+b.height+8f>v.fixedHeight; /* (under the panel; over it when there is no room) */b.relativePosition=new Vector3(panel.component.width-b.width-14f,panel.component.clipChildren?panel.component.height-b.height-6f:low?-b.height-4f:panel.component.height+4f);}}
  void OnDestroy(){if(b!=null)Destroy(b.gameObject);}
 }
 public static class GarageCity {
  public static bool Is(ushort id){Building[] all=BuildingManager.instance.m_buildings.m_buffer;if(id==0||id>=all.Length||(all[id].m_flags&(Building.Flags.Created|Building.Flags.Deleted))!=Building.Flags.Created)return false;BuildingInfo i=all[id].Info;return i!=null&&i.m_buildingAI is RaceGarageAI;}
  // Every one of them asks for its colour again (GaragePrefab.Accent has changed).
  internal static void Repaint(){FastList<ushort> l=BuildingManager.instance.GetServiceBuildings(ItemClass.Service.Road);if(l==null)return;ushort[] a=l.m_buffer;for(int i=0,n=l.m_size;i<n&&i<a.Length;i++)if(Is(a[i]))BuildingManager.instance.UpdateBuildingColors(a[i]);}
  public struct Spot {public ushort Id;public Vector3 Door,Mark;public float Yaw;}
  // Main thread, once a second in racer mode. The service list is changed by the simulation thread: read by index, never foreach.
  public static void Find(System.Collections.Generic.List<Spot> into){into.Clear();FastList<ushort> l=BuildingManager.instance.GetServiceBuildings(ItemClass.Service.Road);if(l==null)return;Building[] all=BuildingManager.instance.m_buildings.m_buffer;int n=l.m_size;ushort[] a=l.m_buffer;
   for(int i=0;i<n&&i<a.Length;i++){ushort id=a[i];if(!Is(id)||(all[id].m_flags&(Building.Flags.Collapsed|Building.Flags.BurnedDown))!=0)continue;Vector3 p=all[id].m_position;float r=all[id].m_angle;Vector3 f=new Vector3(-Mathf.Sin(r),0f,Mathf.Cos(r));into.Add(new Spot{Id=id,Door=p+f*(GarageModel.Front+1f),Mark=p+f*8.5f,Yaw=Mathf.Atan2(f.x,f.z)});}}
 }
}
