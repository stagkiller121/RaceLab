using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using ColossalFramework;
using ColossalFramework.Globalization;
using UnityEngine;
namespace CitiesStreetRacing {
 // An ordinary small shop to the game: it is staffed, taxed, supplied, burns and is left as they are. Its three levels are the same building.
 public sealed class CarShopAI:CommercialBuildingAI {
  public override BuildingInfo GetUpgradeInfo(ushort id,ref Building b){return b.m_level<2?m_info:null;}
  public override void BuildingUpgraded(ushort id,ref Building b){if((b.m_flags&Building.Flags.Historical)==0)b.m_level=CarShopRules.Up(b.m_level);base.BuildingUpgraded(id,ref b);} // (a historical one has been counted up by the game already)
 }
 // The five car shops as buildings of the game, made at the moment GaragePrefab is, from CarShops.bin in this file's resources.
 public static class CarShopPrefab {
  sealed class Made {internal Mesh Near,Far;internal Material Skin,FarSkin;internal BuildingInfoGen Gen;}
  static readonly Made[] made=new Made[CarShopRules.All.Length]; // kept from city to city, as the garage's
  public static BuildingInfo Info(int k){string n=CarShopRules.All[k].Key;return PrefabCollection<BuildingInfo>.LoadedExists(n)?PrefabCollection<BuildingInfo>.FindLoaded(n):null;}
  // From GaragePrefab.CheckReferences. A shop a frame: about .1 s each the first time.
  internal static IEnumerator Register(){SimulationManager.UpdateMode mode=Singleton<SimulationManager>.instance.m_metaData.m_updateMode;if(mode!=SimulationManager.UpdateMode.LoadGame&&mode!=SimulationManager.UpdateMode.NewGameFromMap&&mode!=SimulationManager.UpdateMode.NewGameFromScenario)yield break;
   List<CarShopRules.Shop> file=null;bool need=false;foreach(Made m in made)if(m==null)need=true;if(need)try{file=CarShopRules.Read(Bytes());}catch(Exception ex){Debug.LogError("[RaceLab] Car shops: "+ex.Message);}
   for(int k=0;k<made.Length;k++){try{Make(k,file);}catch(Exception ex){Debug.LogError("[RaceLab] Car shop "+CarShopRules.All[k].Key+": "+ex);}yield return 0;}Words();}
  static byte[] Bytes(){using(Stream s=typeof(CarShopPrefab).Assembly.GetManifestResourceStream("RaceLab.CarShops.bin")){if(s==null)throw new Exception("not in this RaceLab.dll");byte[] b=new byte[(int)s.Length];int at=0;while(at<b.Length){int n=s.Read(b,at,b.Length-at);if(n<=0)throw new EndOfStreamException();at+=n;}return b;}}
  static void Make(int k,List<CarShopRules.Shop> file){CarShopKind q=CarShopRules.All[k];if(PrefabCollection<BuildingInfo>.LoadedExists(q.Key))return;
   BuildingInfo like=null;for(uint i=0;i<PrefabCollection<BuildingInfo>.LoadedCount();i++){BuildingInfo b=PrefabCollection<BuildingInfo>.GetLoaded(i);if(b!=null&&b.m_material!=null&&b.m_material.shader!=null&&b.m_material.shader.name=="Custom/Buildings/Building/Default"){like=b;break;}}
   if(like==null)throw new Exception("no building to take the shader from");
   Made m=made[k];if(m==null){CarShopRules.Shop s=null;if(file!=null)foreach(CarShopRules.Shop f in file)if(f.Key==q.Key)s=f;if(s==null)throw new Exception("not in the file");Shader sh=like.m_material.shader;
    m=new Made{Near=ToMesh(CarShopRules.Mesh(s.Piece[0]),q.Key),Far=ToMesh(CarShopRules.Mesh(s.Piece[4]),q.Key+" LOD"),Skin=Skin(sh,s.Piece,1,true,q.Key),FarSkin=Skin(sh,s.Piece,5,false,q.Key+" LOD")};foreach(UnityEngine.Object o in new UnityEngine.Object[]{m.Near,m.Far,m.Skin,m.FarSkin})o.hideFlags=HideFlags.DontUnloadUnusedAsset;}
   GameObject lod=new GameObject(q.Key+" LOD");lod.SetActive(false);lod.layer=like.gameObject.layer;lod.AddComponent<MeshFilter>().sharedMesh=m.Far;lod.AddComponent<MeshRenderer>().sharedMaterial=m.FarSkin;
   GameObject go=new GameObject(q.Key);go.SetActive(false);go.layer=like.gameObject.layer;go.AddComponent<MeshFilter>().sharedMesh=m.Near;go.AddComponent<MeshRenderer>().sharedMaterial=m.Skin;
   CarShopAI ai=go.AddComponent<CarShopAI>();ai.m_ignoreNoPropsWarning=true;
   ItemClass c=ScriptableObject.CreateInstance<ItemClass>();c.name="Low Commercial - Level1";c.m_service=ItemClass.Service.Commercial;c.m_subService=ItemClass.SubService.CommercialLow;c.m_level=ItemClass.Level.Level1;c.m_layer=ItemClass.Layer.Default;
   BuildingInfo g=go.AddComponent<BuildingInfo>();g.m_class=c;g.m_placementStyle=ItemClass.Placement.Automatic;g.m_availableIn=ItemClass.Availability.Game;g.m_placementMode=BuildingInfo.PlacementMode.Roadside;g.m_zoningMode=BuildingInfo.ZoningMode.Straight;
   g.m_cellWidth=q.X;g.m_cellLength=q.Z;g.m_fullPavement=true;g.m_flattenTerrain=true;g.m_flattenFullArea=true;g.m_useColorVariations=false;
   g.m_props=new BuildingInfo.Prop[0];g.m_paths=new BuildingInfo.PathInfo[0];g.m_subMeshes=new BuildingInfo.MeshInfo[0];g.m_subBuildings=new BuildingInfo.SubInfo[0];g.m_cellSurfaces=new TerrainModify.Surface[0];g.m_pavementAreas=new Vector2[0];g.m_lodObject=lod;
   if(m.Gen==null){m.Gen=ScriptableObject.CreateInstance<BuildingInfoGen>();m.Gen.name=q.Key+" (GeneratedInfo)";m.Gen.hideFlags=HideFlags.DontUnloadUnusedAsset;g.m_generatedInfo=m.Gen;g.CalculateGeneratedInfo();}else g.m_generatedInfo=m.Gen; // once per mesh: it changes the mesh
   made[k]=m;PrefabCollection<BuildingInfo>.InitializePrefabs("RaceLab",g,null);if(!PrefabCollection<BuildingInfo>.LoadedExists(q.Key)){Debug.LogError("[RaceLab] The game refused "+q.Key);return;}
   g.m_dontSpawnNormally=true; // not in the game's own lists: CarShopCity says where one comes (after InitializePrefabs, which sets this to false)
   g.CheckReferences();}
  static Mesh ToMesh(CarShopRules.Model d,string name){Mesh m=new Mesh{name=name};m.vertices=d.V;m.normals=d.N;m.tangents=d.T;m.uv=d.U;m.triangles=d.I;m.RecalculateBounds();return m;}
  static Material Skin(Shader s,byte[][] p,int at,bool near,string name){Material m=new Material(s){name=name};m.SetTexture("_MainTex",Tex(p[at],false,near,name));m.SetTexture("_XYSMap",Tex(p[at+1],true,near,name));m.SetTexture("_ACIMap",Tex(p[at+2],true,near,name));m.SetColor("_Color",Color.white);return m;}
  // (through the numbers of the picture: LoadImage makes a texture of its own kind.) The far ones stay readable: the game packs them into one picture.
  static Texture2D Tex(byte[] file,bool linear,bool near,string name){Texture2D a=new Texture2D(2,2,TextureFormat.RGB24,false,linear);if(!a.LoadImage(file))throw new Exception("a picture that can't be read");
   Texture2D t=new Texture2D(a.width,a.height,TextureFormat.RGB24,true,linear){name=name,wrapMode=TextureWrapMode.Clamp,filterMode=near?FilterMode.Trilinear:FilterMode.Bilinear,anisoLevel=near?4:1,hideFlags=HideFlags.DontUnloadUnusedAsset};t.SetPixels32(a.GetPixels32());UnityEngine.Object.Destroy(a);t.Apply(true);t.Compress(false);if(near)t.Apply(false,true);return t;}
  // Titles, and names to be given to them (the game draws one of BUILDING_NAME by the building's number).
  internal static void Words(){try{FieldInfo f=typeof(LocaleManager).GetField("m_Locale",BindingFlags.Instance|BindingFlags.NonPublic);Locale l=f==null||!SingletonLite<LocaleManager>.exists?null:f.GetValue(SingletonLite<LocaleManager>.instance) as Locale;if(l==null)return;
   foreach(CarShopKind q in CarShopRules.All){Word(l,"BUILDING_TITLE",q.Key,0,q.Title);Word(l,"BUILDING_SHORT_DESC",q.Key,0,q.About);Word(l,"BUILDING_DESC",q.Key,0,q.About);if(!Locale.Exists("BUILDING_NAME",q.Key))for(int i=0;i<q.Names.Length;i++)l.AddLocalizedString(new Locale.Key{m_Identifier="BUILDING_NAME",m_Key=q.Key,m_Index=i},q.Names[i]);}}catch(Exception ex){Debug.LogWarning("[RaceLab] Car shop names: "+ex.Message);}}
  static void Word(Locale l,string id,string key,int i,string text){if(!Locale.Exists(id,key))l.AddLocalizedString(new Locale.Key{m_Identifier=id,m_Key=key,m_Index=i},text);}
 }
}
