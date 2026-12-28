using System;
using System.Collections.Generic;
using ColossalFramework.UI;
using UnityEngine;
namespace CitiesStreetRacing {
 // v21: which buildings of the city sell cars, and the icon over each of them.
 public sealed class DealerSpot {public ushort Id;public DealerKind Kind;public Vector3 Top,Door,P;public float Turned;public string Name="",Say="";public int Mask=DealerBook.All;public uint Seed;public int Model=-1;} // Top: over its roof; Door: on the pavement before it; Say: what the mouse is told; P, Turned: where the building stood and which way it faced when this was made
 // (user: "Make some of the custom and vanilla buildings (like car stores) a place for the cim to buy a car") Every kind of
 // building is judged once by its names; then the city's buildings are looked through, some of them each frame (numbers
 // only), and what was found is swapped in whole. Main thread; Spots may be read by anybody.
 public static class DealerCity {
  const int Slice=2048,Driving=512,Most=12;const byte AnyShop=(byte)DealerKind.Shop;
  static readonly DealerSpot[] None=new DealerSpot[0];public static volatile DealerSpot[] Spots=None,Pumps=None; /* Pumps: petrol stations, for the racer's nitro (CarShopDrive.cs) */
  static byte[] kind,mine;static bool[] plain;static int at;static float wait;static int shops,others;static bool counted;static int[] ours=new int[CarShopRules.All.Length];static ushort turn;static uint turnH;static Vector3 eye; // mine: which of RaceLab's car shops it is, from 1; plain: a small shop that could become one
  struct Found {internal ushort Id;internal uint H;internal Vector3 P;}
  static readonly List<Found> cars=new List<Found>(),own=new List<Found>(),weak=new List<Found>(),fuel=new List<Found>();
  internal static void Clear(){kind=null;Spots=Pumps=None;wait=0f;counted=false;Start();CarShopCity.Clear();}
  static void Start(){at=0;shops=others=0;turn=0;turnH=uint.MaxValue;ours=new int[CarShopRules.All.Length];Camera c=Camera.main;eye=c!=null?c.transform.position:Vector3.zero;cars.Clear();own.Clear();weak.Clear();fuel.Clear();}
  static string Of(Mesh m){return m!=null?m.name:"";}
  static void Classify(){int n=PrefabCollection<BuildingInfo>.PrefabCount();byte[] k=new byte[n],own_=new byte[n];bool[] pl=new bool[n];string told="";int count=0;for(uint i=0;i<PrefabCollection<BuildingInfo>.LoadedCount();i++){try{BuildingInfo b=PrefabCollection<BuildingInfo>.GetLoaded(i);if(b==null||b.m_class==null||b.m_buildingAI==null||b.m_prefabDataIndex<0||b.m_prefabDataIndex>=n)continue;if(b.m_buildingAI is RaceGarageAI){k[b.m_prefabDataIndex]=(byte)DealerKind.Garage;continue;}int m=CarShopRules.Of(b.name);if(m>=0){k[b.m_prefabDataIndex]=(byte)DealerKind.Cars;own_[b.m_prefabDataIndex]=(byte)(m+1);continue;}pl[b.m_prefabDataIndex]=CarShopCity.Plain(b);
      ItemClass.Service s=b.m_class.m_service;bool shop=s==ItemClass.Service.Commercial;if(b.m_placementStyle==ItemClass.Placement.Procedural||!(shop||s==ItemClass.Service.Monument||s==ItemClass.Service.PlayerIndustry||s==ItemClass.Service.Road||s==ItemClass.Service.Race||s==ItemClass.Service.Office||s==ItemClass.Service.Industrial||s==ItemClass.Service.Beautification))continue;
      DealerKind d=DealerBook.Judge(shop||s==ItemClass.Service.Road||s==ItemClass.Service.Monument,b.name,b.GetUncheckedLocalizedTitle(),Of(b.m_mesh),Of(b.m_lodMesh));if(d==DealerKind.None&&shop)d=DealerKind.Shop;k[b.m_prefabDataIndex]=(byte)d;if(d!=DealerKind.None&&d!=DealerKind.Shop&&count++<60)told+=(told.Length>0?"; ":"")+b.name+" ("+d+")";}catch(Exception ex){if(errors++<3)Debug.LogWarning("[RaceLab] Dealers, a kind of building: "+ex.Message);}}
   kind=k;mine=own_;plain=pl;Debug.Log("[RaceLab] Buildings that can sell cars: "+(count==0?"none by their names":count+": "+told));}
  static int errors;
  const Building.Flags Gone=Building.Flags.Deleted|Building.Flags.Collapsed|Building.Flags.BurnedDown|Building.Flags.Abandoned|Building.Flags.Demolishing;
  // Whether what was found out about a dealer is still so: the same building, as it stood. (Move It takes a building somewhere else, and it keeps its number.)
  internal static bool Stays(DealerSpot s,ushort id,DealerKind k,Vector3 p,float turned){return s.Id==id&&s.Kind==k&&(s.P-p).sqrMagnitude<1f&&Math.Abs(RmMath.Wrap(s.Turned-turned))<.02f;}
  static bool Stays(DealerSpot s,Building[] all,ushort id){return Stays(s,id,(DealerKind)Kind(all,id),all[id].m_position,all[id].m_angle);}
  // Some of the buildings; after the last ones the list is made, and a while later it begins again.
  internal static void Step(){CarShopCity.Tick();if(kind==null){if(PrefabCollection<BuildingInfo>.LoadedCount()==0)return;Classify();Start();return;}if(CarShopCity.Soon&&at==0){CarShopCity.Soon=false;wait=0f;}if(Time.unscaledTime<wait)return;Building[] all=BuildingManager.instance.m_buildings.m_buffer;int end=Math.Min(all.Length,at+(RacerMode.On?Driving:Slice));
   for(int i=Math.Max(1,at);i<end;i++){Building.Flags f=all[i].m_flags;if((f&(Building.Flags.Created|Building.Flags.Deleted))==Building.Flags.Created&&all[i].m_infoIndex<mine.Length&&mine[all[i].m_infoIndex]!=0)ours[mine[all[i].m_infoIndex]-1]++;if((f&(Building.Flags.Created|Building.Flags.Completed))!=(Building.Flags.Created|Building.Flags.Completed)||(f&Gone)!=0)continue;int g=all[i].m_infoIndex;byte k=g<kind.Length?kind[g]:(byte)0;if(k==0)continue;Vector3 p=all[i].m_position;Found q=new Found{Id=(ushort)i,P=p,H=DealerBook.Lot(p.x,p.z)};
    if(k==AnyShop){shops++;if(plain[g]){uint h=q.H>>1|((p-eye).sqrMagnitude<CarShopRules.Clear*CarShopRules.Clear?1u<<31:0u);if(h<turnH&&CarShopCity.Fits(ref all[i])){turnH=h;turn=q.Id;}}}else if(k==(byte)DealerKind.Garage)own.Add(q);else if(k==(byte)DealerKind.Fuel)fuel.Add(q);else{if(mine[g]==0)others++;(k==(byte)DealerKind.Cars?cars:weak).Add(q);}}
   at=end;if(at<all.Length)return;Make(all);Start();wait=Time.unscaledTime+(RacerMode.On?CarShopCity.None?4f:30f:5f);}
  static void Make(Building[] all){List<Found> o=new List<Found>();Comparison<Found> low=(a,b)=>a.H!=b.H?a.H.CompareTo(b.H):a.Id.CompareTo(b.Id);cars.Sort(low);own.Sort(low);fuel.Sort(low);MakePumps(all);CarShopCity.CanCome=turn!=0;CarShopCity.Counted(ours,shops,others,turn);for(int i=0;i<cars.Count&&i<Most;i++)o.Add(cars[i]);
   // (workshops: there can be a great many of them, so not every one has a showroom)
   if(weak.Count>0&&cars.Count<Most)Add(o,weak,Math.Min(6,Most-cars.Count),1200f,null);
   // The player's own race garages sell only where no car shop stands and none can come.
   if(o.Count==0&&turn==0)for(int i=0;i<own.Count&&i<6;i++)o.Add(own[i]);
   DealerSpot[] old=Spots;bool same=old.Length==o.Count;for(int i=0;same&&i<old.Length;i++)same=Stays(old[i],all,o[i].Id);if(same){counted=true;return;}
   List<DealerSpot> now=new List<DealerSpot>();foreach(Found f in o){DealerSpot s=null;byte k=Kind(all,f.Id);foreach(DealerSpot q in old)if(Stays(q,all,f.Id))s=q;if(s==null)s=New(all,f.Id,(DealerKind)k);if(s!=null)now.Add(s);}Spots=now.ToArray();if(counted)foreach(DealerSpot s in now)if(s.Model>=0){bool was=false;foreach(DealerSpot q in old)if(q.Id==s.Id)was=true;if(!was)CarShopCity.Opened(s);}counted=true;}
  // The petrol stations, forty at most: the same array as long as nothing changed.
  static void MakePumps(Building[] all){DealerSpot[] old=Pumps;int n=Math.Min(fuel.Count,40);bool same=old.Length==n;for(int i=0;same&&i<n;i++)same=Stays(old[i],all,fuel[i].Id);if(same)return;DealerSpot[] now=new DealerSpot[n];for(int i=0;i<n;i++){ushort id=fuel[i].Id;foreach(DealerSpot q in old)if(Stays(q,all,id))now[i]=q;if(now[i]==null){Vector3 p=all[id].m_position;now[i]=new DealerSpot{Id=id,Kind=DealerKind.Fuel,P=p,Turned=all[id].m_angle,Name="Petrol station",Door=Building.CalculateSidewalkPosition(p,all[id].m_angle,all[id].Length)};}}Pumps=now;}
  static byte Kind(Building[] all,ushort id){int g=all[id].m_infoIndex;return g<kind.Length?kind[g]:(byte)0;}
  static void Add(List<Found> o,List<Found> from,int want,float apart,HashSet<ushort> keep){List<Vector3> p=new List<Vector3>(),taken=new List<Vector3>();List<uint> h=new List<uint>();List<bool> k=new List<bool>();foreach(Found f in from){p.Add(f.P);h.Add(f.H);k.Add(keep!=null&&keep.Contains(f.Id));}foreach(Found f in o)taken.Add(f.P);foreach(int i in DealerBook.Pick(p,h,k,taken,want,apart))o.Add(from[i]);}
  static DealerSpot New(Building[] all,ushort id,DealerKind k){BuildingInfo b=all[id].Info;if(b==null)return null;Vector3 p=all[id].m_position;DealerSpot s=new DealerSpot{Id=id,Kind=k,P=p,Turned=all[id].m_angle,Seed=DealerBook.Mix(DealerBook.Lot(p.x,p.z),21)};s.Top=p+Vector3.up*(Mathf.Clamp(b.m_size.y,4f,160f)+6f);s.Door=Building.CalculateSidewalkPosition(p,all[id].m_angle,all[id].Length);
   int own_=CarShopRules.Of(b.name);if(own_>=0){CarShopKind q=CarShopRules.All[own_];s.Model=own_;s.Mask=q.Mask;s.Name=BuildingManager.instance.GetBuildingName(id,InstanceID.Empty);if(string.IsNullOrEmpty(s.Name))s.Name=q.Title;s.Say=s.Name+"  -  "+DealerBook.TradeName(s.Mask)+" for sale. Click to look.";return s;}
   string title=b.GetUncheckedLocalizedTitle();bool plain=k==DealerKind.Shop||b.m_placementStyle==ItemClass.Placement.Automatic;s.Mask=k==DealerKind.Garage?DealerBook.All:DealerBook.Trade(s.Seed,plain&&k==DealerKind.Shop?"":b.name,plain?"":title);s.Name=k==DealerKind.Garage?"Race garage":plain||string.IsNullOrEmpty(title)?DealerBook.Name(s.Seed,s.Mask):title;
   s.Say=s.Name+"  -  "+DealerBook.TradeName(s.Mask)+" for sale. Click to look.";return s;}
  public static DealerSpot At(ushort id){DealerSpot[] l=Spots;foreach(DealerSpot s in l)if(s.Id==id)return s;return null;}public static bool Is(ushort id){return id!=0&&At(id)!=null;}
  // The one nearest to a place (null: the city has none).
  public static DealerSpot Near(Vector3 p){DealerSpot best=null;float d=float.MaxValue;foreach(DealerSpot s in Spots){Vector3 q=s.Door-p;float f=q.x*q.x+q.z*q.z;if(f<d){d=f;best=s;}}return best;}
 }

}
