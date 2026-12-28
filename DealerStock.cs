using System;
using System.Collections.Generic;
using UnityEngine;
namespace CitiesStreetRacing {
 // v21, the car dealers as numbers and words (no engine calls: VerifyV21Deal.cs drives it offline): which buildings sell cars
 // by the words in their names, what kind of cars each of them has, what stands in its showroom this week, and the prices.
 public enum DealerKind:byte {None,Cars,Workshop,Fuel,Garage,Shop} // Garage: RaceLab's own; Shop: an ordinary shop picked where a city has no dealer
 public static class DealerBook {
  // ---- which buildings ----
  // A name in words: split at anything that is no letter, and where a small letter meets a capital ("CarDealer", "BMWDealer").
  public static List<string> Cut(string s){List<string> o=new List<string>();if(s==null)return o;System.Text.StringBuilder w=new System.Text.StringBuilder();
   for(int i=0;i<s.Length;i++){char c=s[i];if(!char.IsLetter(c)){if(w.Length>0){o.Add(w.ToString());w.Length=0;}continue;}bool up=char.IsUpper(c);if(w.Length>0&&up&&(char.IsLower(s[i-1])||i+1<s.Length&&char.IsLower(s[i+1]))){o.Add(w.ToString());w.Length=0;}w.Append(char.ToLowerInvariant(c));}if(w.Length>0)o.Add(w.ToString());return o;}
  static HashSet<string> Set(string words){return new HashSet<string>(words.Split(' '));}
  // One of these anywhere: something else altogether, whatever the rest says.
  static readonly HashSet<string> Not=Set("bus buses parking carpark carport cable airport aviation aircraft plane helicopter nuclear doel reactor biofuel refinery plant train tram metro monorail rail railway railroad fire police ambulance hospital clinic school university bumper toll tollbooth motorway highway bicycle bicycles bike cemetery crematorium landfill recycling warehouse taxi ferry ship boat yacht cargo residential house houses apartment apartments toy toys carousel recharging charging");
  static readonly HashSet<string> Sells=Set("dealer dealers dealership dealerships showroom showrooms autohaus autosalon carshop motors concessionaire concessionnaire concesionario autohandel autohandler autosales supercars");
  // (makers whose names are hardly anything else; a building of theirs sells their cars)
  static readonly HashSet<string> Makers=Set("audi bmw ferrari honda hyundai kawasaki kia lamborghini lexus maserati mazda mercedes mitsubishi nissan peugeot porsche renault skoda subaru suzuki tesla toyota volkswagen volvo vw yamaha ducati koenigsegg pagani bugatti mclaren bentley citroen opel chevrolet cadillac");
  static readonly HashSet<string> Mends=Set("carwash tuning tuner mechanic mechanics bodyshop tyre tyres tire tires autowerkstatt autoservice autorepair carrosserie garagiste");
  static readonly HashSet<string> Pumps=Set("gasstation petrolstation fuelstation tankstelle tankstation gasolinera");
  static readonly HashSet<string> Car=Set("car cars auto autos automobile automotive motor motorcycle motorcycles motorbike motorbikes truck trucks vehicle vehicles"),
   Store=Set("shop shops store stores sales sale mart market centre center mall factory trader traders gallery salon"),Care=Set("wash repair repairs parts service services garage garages workshop workshops body care spa works accessories"),Gas=Set("gas petrol fuel service filling gasoline");
  // street: the building stands where a garage would be one for cars (shops, roads, landmarks).
  public static DealerKind Judge(bool street,params string[] names){DealerKind best=DealerKind.None;foreach(string n in names){List<string> w=Cut(n);for(int i=0;i<w.Count;i++){string a=w[i],b=i+1<w.Count?w[i+1]:"";if(Not.Contains(a)||a=="car"&&(b=="port"||b=="park"))return DealerKind.None;
     DealerKind k=Sells.Contains(a)||Makers.Contains(a)||Car.Contains(a)&&Store.Contains(b)?DealerKind.Cars:Mends.Contains(a)||Car.Contains(a)&&Care.Contains(b)||a=="body"&&b=="shop"||street&&(a=="garage"||a=="garages")?DealerKind.Workshop:Pumps.Contains(a)||Gas.Contains(a)&&b=="station"?DealerKind.Fuel:DealerKind.None;
     if(k!=DealerKind.None&&(best==DealerKind.None||k<best))best=k;}}return best;}

  // ---- what each sells ---- (bits: 1<<CarKind)
  public const int All=255,Bikes=1<<(int)CarKind.SportBike|1<<(int)CarKind.Chopper,Trucks=1<<(int)CarKind.Suv,Dear=1<<(int)CarKind.Exotic|1<<(int)CarKind.Luxury,Old=1<<(int)CarKind.Classic,Tuned=1<<(int)CarKind.Tuner|1<<(int)CarKind.Rally;
  static readonly HashSet<string> SayBikes=Set("motorcycle motorcycles motorbike motorbikes chopper choppers harley ducati kawasaki yamaha"),SayTrucks=Set("truck trucks suv suvs jeep pickup pickups offroad"),SayDear=Set("exotic exotics supercar supercars ferrari lamborghini bugatti mclaren pagani koenigsegg maserati porsche luxury prestige bentley"),SayOld=Set("classic classics vintage oldtimer oldtimers muscle antique"),SayTuned=Set("tuning tuner jdm import imports rally");
  public static int Trade(uint seed,params string[] names){foreach(string n in names)foreach(string w in Cut(n)){if(SayBikes.Contains(w))return Bikes;if(SayTrucks.Contains(w))return Trucks;if(SayDear.Contains(w))return Dear;if(SayOld.Contains(w))return Old;if(SayTuned.Contains(w))return Tuned;}
   switch(Mix(seed,77)%9u){case 0:return Bikes;case 1:return Trucks;case 2:return Dear;case 3:return Old;case 4:return Tuned;default:return All;}}
  public static string TradeName(int mask){return mask==Bikes?"Motorcycles":mask==Trucks?"SUVs and trucks":mask==Dear?"Exotics and luxury cars":mask==Old?"Classics and muscle cars":mask==Tuned?"Import tuners and rally cars":"Cars of every kind";}
  static readonly string[] First={"Ridgeline","Harbour","Northgate","Copperfield","Bluewater","Eastside","Summit","Redwood","Lakeview","Crosstown","Silver Oak","Old Mill","Westbrook","Fairway","Sunset","Granite"};
  // A shop has no name a player would know it by (the game makes one up for each): one that says what it sells.
  public static string Name(uint seed,int mask){uint h=Mix(seed,5);string a=First[(int)(h%(uint)First.Length)];h=Mix(h,9)%3u;return a+" "+(mask==Bikes?h==0?"Motorcycles":h==1?"Bikes":"Cycles":mask==Trucks?h==0?"Trucks":h==1?"4x4":"Trucks and SUVs":mask==Dear?h==0?"Exotics":h==1?"Prestige":"Sports Cars":mask==Old?h==0?"Classics":h==1?"Muscle":"Classic Cars":mask==Tuned?h==0?"Imports":h==1?"Tuners":"Performance":h==0?"Motors":h==1?"Auto Sales":"Used Cars");}
  public static uint Mix(uint a,uint b){uint h=a*2654435761u^(b+0x9E3779B9u)*2246822519u;h^=h>>15;h*=3266489917u;h^=h>>13;h*=668265263u;return h^h>>16;}
  // The same number for the same lot, whatever is built or upgraded on it.
  public static uint Lot(float x,float z){return Mix((uint)(int)Math.Floor(x/4f),(uint)(int)Math.Floor(z/4f));}

  // `want` of these places: the kept ones first, then the lowest numbers, `apart` metres from each other - closer together when there is no other way.
  public static List<int> Pick(IList<Vector3> at,IList<uint> h,IList<bool> kept,IList<Vector3> others,int want,float apart){List<int> o=new List<int>(),order=new List<int>();for(int i=0;i<at.Count;i++)order.Add(i);order.Sort((a,b)=>kept!=null&&kept[a]!=kept[b]?kept[a]?-1:1:h[a]!=h[b]?h[a].CompareTo(h[b]):a.CompareTo(b));
   for(int pass=0;pass<3&&o.Count<want;pass++){float d=pass==0?apart:pass==1?apart*.4f:0f;foreach(int i in order){if(o.Count>=want)break;if(o.Contains(i))continue;bool near=false;foreach(int k in o)if(Flat(at[i],at[k])<d*d)near=true;if(others!=null)foreach(Vector3 p in others)if(Flat(at[i],p)<d*d)near=true;if(!near)o.Add(i);}}return o;}
  static float Flat(Vector3 a,Vector3 b){float x=a.x-b.x,z=a.z-b.z;return x*x+z*z;}

  // ---- what stands in the showroom ---- hours: of the real clock (since year 1). 8 to 14 cars; each place is filled anew
  // once a day, at an hour of its own, so a visit later finds some of them changed. A third of them can be bought in a
  // class that is open (0-3). The first one is the car of the week. Places in `all`, which has to be in a fixed order.
  public static List<int> Stock(IList<CarFacts> all,int mask,int open,uint seed,long hours){List<int> o=new List<int>(),mine=new List<int>(),may=new List<int>(),every=new List<int>();for(int i=0;i<all.Count;i++){if(all[i]==null)continue;every.Add(i);if((mask>>(int)all[i].Kind&1)==0)continue;mine.Add(i);if(all[i].Class<=open)may.Add(i);}
   if(mine.Count<4)mine=every; /* (a trade this city has hardly any cars of: some of everything) */if(may.Count==0){foreach(int i in every)if(all[i].Class<=open)may.Add(i);}if(may.Count==0)may=mine;if(mine.Count==0)return o;
   int n=Math.Min(8+(int)(Mix(seed,3)%7u),every.Count);Take(may,o,Mix(Mix(seed,1),(uint)Week(hours)));
   for(int i=1;i<n;i++){long day=(hours+Mix(seed,(uint)i)%24u)/24;List<int> from=i%3==0?may:mine;uint h=Mix(Mix(seed,(uint)i*31u),(uint)day);if(!Take(from,o,h)&&!Take(mine,o,h))Take(every,o,h);}return o;}
  static bool Take(List<int> from,List<int> into,uint h){for(int k=0,at=(int)(h%(uint)from.Count);k<from.Count;k++,at=(at+1)%from.Count)if(!into.Contains(from[at])){into.Add(from[at]);return true;}return false;}
  public static long Week(long hours){return hours/168;}public static int DaysLeft(long hours){return (int)((168-hours%168+23)/24);}
  public static float WeekOff(uint seed,long hours){return (12+(int)(Mix(Mix(seed,2),(uint)Week(hours))%4u)*4)/100f;} // 12, 16, 20 or 24 percent

  // ---- prices ----
  public const int Ordered=3; // v26 a car ordered from another town: this many times its price (CarOrders.cs: and some days on the road)
  public static int Price(int list,float off,bool order,float rep){double p=Math.Max(0,list)*(order?(double)Ordered:1.0)*(1.0-Clamp(off,.5f))*(1.0-Clamp(rep,.5f));return (int)Math.Max(100L,Math.Min((long)RmGarage.MostCash,(long)Math.Round(p/50.0)*50L));}
  static float Clamp(float v,float hi){return v>0f?v<hi?v:hi:0f;}
  // Which hookmen stand between the player and a class ("" when it is open).
  public static string Lock(int cls,int open){return cls<=open?"":"Beat the hookmen of class "+CarBook.Classes[Mathf.Clamp(cls-1,0,3)];}
  public static string LockLong(int cls,int open){if(cls<=open)return "";string s="";for(int c=Mathf.Clamp(open,0,3);c<cls&&c<3;c++)s+=(s.Length==0?"":", then of class ")+CarBook.Classes[c];return "Class "+CarBook.Classes[Mathf.Clamp(cls,0,3)]+" is locked. Beat the hookmen of class "+s+" to open it.";}
  // A maker's name as it is written: "bmw" - BMW, "alfa romeo" - Alfa Romeo.
  static readonly HashSet<string> Caps=Set("amc amg bac bmw bsa byd cz ds fso gaz gmc ktm mg nio saic scg tvr uaz vuhl zaz");
  // (the ones that are not written as their name in the book with a capital)
  static readonly Dictionary<string,string> Written=new Dictionary<string,string>{{"harley","Harley-Davidson"},{"mv agusta","MV Agusta"},{"mclaren","McLaren"},{"delorean","DeLorean"},{"ssangyong","SsangYong"},{"desoto","DeSoto"},{"veilside","VeilSide"},{"xpeng","XPeng"},{"lynk","Lynk & Co"},{"ruf","RUF"},{"ssc","SSC"}};
  // One to three letters for a maker without a badge: the first of each word, or a short name that is letters anyway.
  public static string Initials(string brand){if(string.IsNullOrEmpty(brand))return "";if(brand.Length<=3&&brand==brand.ToUpperInvariant())return brand;string s="";bool start=true;foreach(char c in brand){if(!char.IsLetterOrDigit(c)){start=true;continue;}if(start&&s.Length<2)s+=char.ToUpperInvariant(c);start=false;}return s;}
  public static string Maker(string m){string w;if(string.IsNullOrEmpty(m))return "";if(Written.TryGetValue(m,out w))return w;if(Caps.Contains(m))return m.ToUpperInvariant();char[] c=m.ToCharArray();for(int i=0;i<c.Length;i++)if(i==0||c[i-1]==' '||c[i-1]=='-')c[i]=char.ToUpperInvariant(c[i]);return new string(c);}
 }
}
