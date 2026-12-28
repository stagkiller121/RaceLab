using System;
using System.Collections.Generic;
using UnityEngine;
namespace CitiesStreetRacing {
 // v21, the car book: what every car of the city is - its maker, its category, its class D to A, its price and how it drives.
 // Worked out from its name and maker once a city is loaded (Scan), so a car added later is in it the next time a city opens.
 public enum CarKind {Tuner,Luxury,Suv,Exotic,Classic,SportBike,Chopper,Rally} // (new ones at the end only: they are saved by number. v28: Rally)
 public sealed class CarFacts {
  public string Model="",Title="",Maker="",Brand="";    // Model: VehicleInfo.name. Maker: as in CarLogos.Names (lower case), "" when it has no badge there. Brand: who made it, to be read ("Harley-Davidson"), also without a badge; "" when nobody knows
  public CarKind Kind;public int Class,Year,Price;public CarType Type;public RmDrive Drive=RmDrive.Rear; // Class: 0 D, 1 C, 2 B, 3 A
  public float Top=1f,Accel=1f,Grip=1f,Brake=1f,Mass=1f,Turn=1f; // times what its type has (RmSpec.For); Turn: its turning circle, more is wider
  public bool Bike{get{return Kind==CarKind.SportBike||Kind==CarKind.Chopper;}}
 }
 public static partial class CarBook {
  public static readonly string[] Kinds={"Import tuners","Luxury sedans","SUVs and trucks","Exotics and concepts","Classics and muscle","Sports bikes","Choppers","Rally cars"};
  public static bool OnTwo(CarKind k){return k==CarKind.SportBike||k==CarKind.Chopper;}
  public static readonly string[] Classes={"D","C","B","A"};
  static volatile Dictionary<string,CarFacts> book=new Dictionary<string,CarFacts>();
  // Any thread; null: not in the book.
  public static CarFacts Of(string model){CarFacts f;return model!=null&&book.TryGetValue(model,out f)?f:null;}
  // Main thread: read at once when it isn't in the book yet.
  public static CarFacts Of(VehicleInfo v){if(v==null)return null;string n=v.name;CarFacts f=Of(n);if(f!=null)return f;f=Look(v,n);Dictionary<string,CarFacts> d=new Dictionary<string,CarFacts>(book);d[n]=f;book=d;return f;}
  // One odd car never loses the rest: whatever goes wrong with it, it is in the book by its name alone.
  public static void Scan(VehicleInfo[] cars){Dictionary<string,CarFacts> d=new Dictionary<string,CarFacts>();int odd=0;if(cars!=null)foreach(VehicleInfo v in cars){try{if(v==null)continue;string n=v.name;if(!d.ContainsKey(n))d[n]=Look(v,n);}catch(Exception ex){if(odd++<5)Debug.LogWarning("[RaceLab] Car book: "+ex.Message);}}book=d;}
  static readonly Vector3 Usual=new Vector3(1.8f,1.4f,4.4f);
  static CarFacts Look(VehicleInfo v,string name){string title=name;Vector3 s=Usual;bool two=false;try{title=GarageWindow.Nice(v);if(v.m_generatedInfo!=null)s=v.m_generatedInfo.m_size;two=LooksBike(v);}catch(Exception){}return Read(title,name,s,two,!two&&RaceClasses.ByHand(name));}
  // Its entry is out of date (the player has put it in another class): read again the next time somebody asks.
  internal static void Again(string model){if(model==null||!book.ContainsKey(model))return;Dictionary<string,CarFacts> d=new Dictionary<string,CarFacts>(book);d.Remove(model);book=d;}
  // The cars of this city that are rally cars, for the rally class of Race Day (Unity's thread, once the cars are loaded).
  internal static void FindRally(VehicleInfo[] cars){List<string> l=new List<string>();if(cars!=null)foreach(VehicleInfo v in cars)try{if(v==null)continue;CarFacts f=Of(v);if(f.Kind==CarKind.Rally)l.Add(f.Model);}catch(Exception){}RaceClasses.Detected(l);if(l.Count>0)Debug.Log("[RaceLab] Car book: "+l.Count+" rally cars");}
  // Two wheels in one line, or a motorcycle's narrow body.
  public static bool LooksBike(VehicleInfo v){if(v==null||v.m_vehicleType!=VehicleInfo.VehicleType.Car||v.m_generatedInfo==null)return false;Vector3 s=v.m_generatedInfo.m_size;if(s.x>=1.3f||s.z>=3.2f)return false;Vector4[] t=v.m_generatedInfo.m_tyres;if(t==null||t.Length<2)return s.x<1.05f;foreach(Vector4 q in t)if(Math.Abs(q.x)>.12f)return false;return true;}
  // The stock numbers of a car: its type's, times its own. The one place they are made (the player's, the rivals', the police's).
  // (t: a type the player gave it themselves changes its nature - its own move, how it slides - and not how good it is)
  public static RmSpec Stock(CarFacts f,CarType t,Vector3 size,float speed){RmSpec s=RmSpec.For(t,size,speed);if(f==null)return s;RmSpec o=t==f.Type?s:RmSpec.For(f.Type,size,speed);
   s.Top=o.Top*f.Top;s.Accel=o.Accel*f.Accel;s.Grip=o.Grip*f.Grip;s.Brake=o.Brake*f.Brake;s.Mass=o.Mass*f.Mass;s.Radius=o.Radius*f.Turn;int c=Mathf.Clamp(f.Class,0,3);s.Steer*=Answers[c];s.Sway*=Rolls[c];s.Down*=Wings[c];if(!f.Bike)s.Drive=f.Drive;return s;}
  static readonly float[] Answers={.88f,.96f,1.03f,1.1f},Rolls={1.3f,1.1f,.9f,.72f},Wings={0f,.4f,.9f,1.3f}; // by class: how quickly it answers, how far it rolls, what its wings give


  // ---- words for the screens ----
  public static string Letter(int c){return Classes[Mathf.Clamp(c,0,3)];}
  public static readonly string[] One={"Import tuner","Luxury sedan","SUV or truck","Exotic","Classic or muscle car","Sports bike","Chopper","Rally car"};
  public static string Line(CarFacts f){return f==null?"":"Class "+Letter(f.Class)+"  -  "+One[(int)f.Kind];}

  // ================================================================== reading a name (pure: no engine calls, any thread)
  sealed class Row {internal string Maker,Key;internal CarKind Kind;internal int Class;internal CarType Type;internal bool Newer,Best,Tells,Weak,Special;}
  static Dictionary<string,List<Row>> models;static Dictionary<string,string> makers;static Dictionary<string,Row> usual;static Dictionary<string,string> kin;static HashSet<string> shy;static readonly object once=new object();
  static readonly CarType[] KindType={CarType.Tuner,CarType.Street,CarType.Truck,CarType.Exotic,CarType.Muscle,CarType.Bike,CarType.Bike,CarType.Rally};
  static CarType TypeOf(char c,CarType d){switch(c){case 'k':return CarType.Compact;case 'o':return CarType.Street;case 'm':return CarType.Muscle;case 'r':return CarType.Rally;case 'v':return CarType.Van;case 'e':return CarType.Exotic;case 'p':return CarType.Truck;case 'u':return CarType.Tuner;}return d;}
  static bool Code(string w){return w.Length>=2&&"tlsxcbh".IndexOf(w[0])>=0&&"DCBA".IndexOf(w[1])>=0;}
  static Row Make(string maker,string key,string w){Row r=new Row{Maker=maker,Key=key,Kind=(CarKind)"tlsxcbh".IndexOf(w[0]),Class="DCBA".IndexOf(w[1])};r.Type=KindType[(int)r.Kind];int letters=0;foreach(char c in key)if(c>='a'&&c<='z')letters++;r.Tells=letters>=6;
   for(int i=2;i<w.Length;i++)switch(w[i]){case '+':r.Newer=true;break;case '!':r.Best=true;break;case '*':r.Tells=true;break;case '-':r.Tells=false;break;case '^':r.Special=true;break;case '~':r.Weak=true;r.Tells=false;break;default:r.Type=TypeOf(w[i],r.Type);break;}
   if(key.Length<2||key.Length==2&&letters==2)r.Tells=false;if(key.Length==4&&maker=="mercedes"&&"wrxsc".IndexOf(key[0])>=0&&(key[0]=='w'||key[0]=='r'||key[0]=='x'||key=="s124"||key=="c217")||key.Length==3&&maker=="bmw"&&"efg".IndexOf(key[0])>=0&&char.IsDigit(key[1]))r.Weak=true; /* (a chassis number says less than the model beside it) */return r;}
  static string Flat(string s){char[] c=new char[s.Length];int n=0;foreach(char q in s)if(char.IsLetterOrDigit(q))c[n++]=char.ToLowerInvariant(q);return new string(c,0,n);}
  static void Learn(){lock(once){if(kin!=null)return;Dictionary<string,List<Row>> m=new Dictionary<string,List<Row>>();Dictionary<string,string> k=new Dictionary<string,string>(),q=new Dictionary<string,string>();Dictionary<string,Row> u=new Dictionary<string,Row>();
    foreach(string line in Book){string[] w=line.Split(new[]{' '},StringSplitOptions.RemoveEmptyEntries);int i=0;string maker="";while(i<w.Length&&!Code(w[i]))maker+=(i>0?" ":"")+w[i++];if(i>=w.Length)continue;u[maker]=Make(maker,"",w[i++]);k[Flat(maker)]=maker;
     for(;i+1<w.Length;i+=2){string key=Flat(w[i]);if(!Code(w[i+1])){i--;continue;}List<Row> l;if(!m.TryGetValue(key,out l))m[key]=l=new List<Row>(1);l.Add(Make(maker,key,w[i+1]));}}
    foreach(string a in Also){int e=a.IndexOf('=');string n=a.Substring(0,e),to=a.Substring(e+1);if(to.Length>0)k[n]=to;else if(!k.ContainsKey(n)){k[n]=n;}}
    k["mvagusta"]=k["agusta"]="mv agusta";k["harleydavidson"]=k["davidson"]="harley";foreach(string a in Kin){int e=a.IndexOf('=');q[a.Substring(0,e)]=a.Substring(e+1);}
    models=m;makers=k;usual=u;shy=new HashSet<string>(Shy);System.Threading.Thread.MemoryBarrier();kin=q;}}

  // The words of a name: small letters without accents, cut also where small letters turn to capitals and letters to numbers.
  static void Cut(string s,List<string> into){char[] w=new char[s.Length];int n=0;char was=' ';for(int i=0;i<=s.Length;i++){char c=i<s.Length?Plain(s[i]):' ';if(c=='\0')continue; /* (an accent standing by itself) */bool on=c<128&&char.IsLetterOrDigit(c);
     if(n>0&&(!on||char.IsDigit(c)!=char.IsDigit(was)||char.IsUpper(c)&&char.IsLower(was))){if(into.Count<40)into.Add(new string(w,0,n));n=0;}if(on)w[n++]=char.ToLowerInvariant(c);was=on?c:' ';}}
  static char Plain(char c){if(c<128)return c=='\''?'\0':c;if(c>=0x300&&c<0x370||c==0x2019)return '\0';if(c==0x190||c==0x25b)return 'e';const string from="\u00c0\u00c1\u00c2\u00c3\u00c4\u00c5\u00c7\u00c8\u00c9\u00ca\u00cb\u00cc\u00cd\u00ce\u00cf\u00d1\u00d2\u00d3\u00d4\u00d5\u00d6\u00d8\u00d9\u00da\u00db\u00dc\u00dd\u00e0\u00e1\u00e2\u00e3\u00e4\u00e5\u00e7\u00e8\u00e9\u00ea\u00eb\u00ec\u00ed\u00ee\u00ef\u00f1\u00f2\u00f3\u00f4\u00f5\u00f6\u00f8\u00f9\u00fa\u00fb\u00fc\u00fd\u00ff\u0161\u0160\u017e\u017d\u010d\u010c",to="AAAAAACEEEEIIIINOOOOOOUUUUYaaaaaaceeeeiiiinoooooouuuuyysSzZcC";int i=from.IndexOf(c);return i>=0?to[i]:' ';}
  // The asset's own name: without its Workshop number and "_Data".
  static string Asset(string n){int dot=n.IndexOf('.');ulong id;if(dot>4&&ulong.TryParse(n.Substring(0,dot),out id))n=n.Substring(dot+1);return n.EndsWith("_Data",StringComparison.OrdinalIgnoreCase)?n.Substring(0,n.Length-5):n;}
  static uint Hash(string s,uint seed){uint h=2166136261u^seed;foreach(char c in s){h=(h^(c&0xffu))*16777619u;h=(h^(uint)(c>>8))*16777619u;}h^=h>>15;h*=0x85ebca6bu;h^=h>>13;h*=0xc2b2ae35u;return h^h>>16;}
  // 0 to 1, always the same for a name.
  static float Draw(string s,uint seed){return (Hash(s,seed)>>8)/16777216f;}
  // Does it begin so? (String.StartsWith takes this engine a hundred times as long, and a city has hundreds of cars.)
  static bool Head(string s,string with){if(with.Length>s.Length)return false;for(int i=0;i<with.Length;i++)if(s[i]!=with[i])return false;return true;}
  static bool Any(List<string> t,params string[] w){for(int i=0;i<t.Count;i++)foreach(string q in w){if(t[i]==q)return true;if(q.Length>4&&Head(q,t[i])){string j=t[i];for(int k=i+1;k<t.Count&&j.Length<q.Length;k++){j+=t[k];if(j==q)return true;}}}return false;}
  static readonly string[] SuvWords={"suv","jeep","4wd","4x4","awd","offroad","offroader","pickup","truck","lorry","ute","crewcab","crossover","monstertruck"},VanWords={"van","minivan","mpv","camper","rv","motorhome","bus","minibus","trailer","caravan","campervan","van01","kombi","cargo"},HatchWords={"hatchback","hatch","compact","kei","keicar","citycar","microcar","supermini"},SedanWords={"sedan","saloon","wagon","estate","stationwagon","touring","sedanca","electriccar"},LimoWords={"limo","limousine","chauffeur"},
   SuperWords={"supercar","hypercar","exotic","superleggera"},SportWords={"sportscar","sportcar","sports","roadster","spider","spyder"},RaceWords={"racecar","racer","lmp","lmp1","lmp2","gt3","gt4","gte","formula","f1","f2","nascar","dtm","lemans","racing","race"},OldWords={"muscle","hotrod","ratrod","classic","vintage","oldtimer","oldie","antique","lowrider"},TunerWords={"tuner","drift","jdm","tuned","widebody"},NewWords={"concept","prototype","futuristic","cyber"},
   HotWords={"sti","nismo","amg","brabus","mansory","quadrifoglio","competition","trackhawk","srt","srt8","ztune","widebody","drift","wrc","typer","hellcat","racecar","hennessey","blackseries","tuned"},BikeWords={"bike","motorbike","motorcycle","motorrad","moto","scooter","moped","chopper","bobber","superbike","dirtbike"},ChopWords={"chopper","cruiser","bobber","bagger","bags","touring","trike","custom","roadster"},SmallWords={"scooter","moped","small","mini","minibike","pocketbike"};

  // What a car is, from its title, its asset's name and its size (x wide, y high, z long; m). bike: it has a motorcycle's wheels. Always an answer.
  public static CarFacts Read(string title,string model,Vector3 size,bool bike,bool rallied=false){Learn();title=title??"";model=model??"";CarFacts f=new CarFacts{Model=model,Title=title};if(!(size.x>.2f&&size.x<9f&&size.y>.2f&&size.y<9f&&size.z>.5f&&size.z<30f))size=Usual;
   List<string> t=new List<string>();Cut(title,t);int first=t.Count;string own=Asset(model);Cut(own,t);
   // ---- the maker: the first one named; one that is an ordinary word too only when there is no other
   string maker=null,maybe=null;int makerAt=-1,maybeAt=-1;for(int i=0;i<t.Count&&maker==null;i++){string j="",hit=null,sly=null;for(int k=i;k<t.Count&&k<i+3&&(i>=first||k<first);k++){j+=t[k];string m;if(!makers.TryGetValue(j,out m))continue;if(j=="mini"&&k+1<t.Count&&(t[k+1]=="van"||t[k+1]=="bus"||t[k+1]=="truck"||t[k+1]=="suv"||t[k+1]=="bike"||t[k+1]=="car"))continue;if(shy.Contains(j))sly=m;else hit=m;}
    if(hit!=null){maker=hit;makerAt=i;}else if(sly!=null&&maybe==null){maybe=sly;maybeAt=i;}}
   if(maker==null){maker=maybe;makerAt=maybeAt;}
   if(maker==null)for(int i=0;i<t.Count&&maker==null;i++)if(t[i].Length>4)foreach(string k in makers.Keys)if(k.Length>=3&&Head(t[i],k)&&!shy.Contains(k)&&(k.Length>=5&&t[i].Length>7||Has(makers[k],t[i].Substring(k.Length)))){maker=makers[k];makerAt=i;t.Insert(i+1,t[i].Substring(k.Length));t[i]=k;if(i<first)first++;break;} /* ("lamborghinihuracan") */
   // ---- a motorcycle?
   bool small=size.x<1.35f&&size.z<3.3f,two=bike||small&&Any(t,BikeWords);
   // ---- the model: the longest name known, this maker's before anybody's
   Row best=null;int bs=0,bestAt=-1;string kinOf=null;if(maker!=null)kin.TryGetValue(maker,out kinOf);
   for(int i=0;i<t.Count;i++){string j="";for(int k=i;k<t.Count&&k<i+6&&(i>=first||k<first);k++){j+=t[k];List<Row> l;if(!models.TryGetValue(j,out l))continue;bool year=k==i&&IsYear(j);foreach(Row r in l){bool mine=r.Maker==maker,kinds=!mine&&kinOf==r.Maker,b=OnTwo(r.Kind);if(b?!(two||small):two)continue;if(!mine&&!kinds&&!r.Tells)continue;if(!mine&&!kinds&&maker!=null&&(j.Length<6||usual.ContainsKey(maker)&&IsYear(j)))continue;if(year&&(!mine||!AfterMaker(t,i)))continue;
      int s=j.Length*8+r.Class+(mine?200:kinds?120:0)-(year?100:0)-(r.Weak?80:0)+(r.Special?110:0);if(s>bs){bs=s;best=r;bestAt=i;}}}}
   if(best!=null&&maker==null)maker=best.Maker;
   int at;f.Maker=maker!=null&&(at=CarLogos.Index(maker))>=0?CarLogos.Names[at]:"";f.Brand=DealerBook.Maker(maker);
   for(int i=0;i<t.Count&&f.Year==0;i++)if(IsYear(t[i])&&(best==null||!Head(best.Key,t[i])||!AfterMaker(t,i)))f.Year=int.Parse(t[i]);
   if(f.Year==0&&t.Count>1&&t[0].Length==2&&char.IsDigit(t[0][0])&&bestAt!=0){int y=int.Parse(t[0]);if(y>=40)f.Year=1900+y;} /* ("92 Ford Crown Vic") */
   // ---- its category, class and type
   if(best!=null&&OnTwo(best.Kind))two=true;Row house=null;if(maker!=null)usual.TryGetValue(maker,out house);bool top=false;
   if(best!=null)Take(f,best,ref top);
   else if(two)Two(f,t,house,own);
   else{bool known=house!=null&&!OnTwo(house.Kind);if(known)Take(f,house,ref top);
    if(!Words(f,t,own,known)&&!known)Shape(f,size,own);
    else if(known&&f.Kind!=CarKind.Exotic&&f.Kind!=CarKind.Suv&&size.y>1.62f&&size.y>size.x*.92f){f.Kind=CarKind.Suv;f.Type=size.y>size.x*1.08f&&size.y>1.8f?CarType.Van:CarType.Truck;}}
   if(!two){if((f.Kind==CarKind.Tuner||f.Kind==CarKind.Luxury)&&f.Year>1900&&f.Year<1980){f.Kind=CarKind.Classic;f.Type=size.z>4.6f?CarType.Muscle:f.Type;}
    if(f.Kind==CarKind.Exotic&&f.Maker=="chevrolet"&&f.Year>1900&&f.Year<1984){f.Kind=CarKind.Classic;f.Type=CarType.Muscle;} /* (an early Corvette) */
    if(f.Class<2&&Any(t,HotWords))f.Class++;int rally=rallied?1:Rallies(t,f.Maker);if(rally>0){f.Type=CarType.Rally;if(f.Class<rally)f.Class=rally;}if(f.Type==CarType.Rally)f.Kind=CarKind.Rally; /* (v28: a category of its own - whatever the book or its name says was built for it, whoever made it) */if(Any(t,"blackseries"))top=true;}
   f.Drive=DriveOf(f,t);Numbers(f,own.Length>0?own:title,size,top);return f;}
  // v28, a rally car by its name: 0 no, else the least class it has. "Rally" is a trim as well (a Camaro Rally Sport) and Baja a Subaru.
  static int Rallies(List<string> t,string maker){if(Any(t,"wrc","groupb","rallycross","rallycar","wrcar","rallyraid"))return 2;for(int i=0;i<t.Count;i++){string a=t[i],b=i+1<t.Count?t[i+1]:"";
     if((a=="rally"||a=="rallye")&&b!="sport"&&b!="sports"&&b!="wheels"&&b!="stripes"&&b!="red"&&b!="yellow")return b=="1"||b=="2"||a=="rallye"?2:1;if(a=="dakar"||a=="baja"&&maker!="subaru"||a=="safari"&&(maker=="porsche"||maker=="nissan"||maker=="datsun"||maker=="lancia"))return 1;}return 0;}
  // Which wheels pull: what the name says, what its maker is known for, else what its sort usually has.
  static readonly string[] AllWords={"awd","4wd","4x4","quattro","xdrive","4matic","4motion","xc","crosstrek","allroad","sti","wrx","evo","gtr","r32","r34","r35","syncro"},FrontMakers={"honda","acura","fiat","mini","peugeot","citroen","renault","seat","skoda","volkswagen","opel","lancia","saab","volvo","kia","hyundai","suzuki","geely","byd","mg","alfa romeo","ds","dacia"},AllMakers={"subaru","audi","lamborghini","bugatti","bentley","rimac","jeep","land rover"};
  static RmDrive DriveOf(CarFacts f,List<string> t){if(f.Bike)return RmDrive.Rear;if(f.Type==CarType.Rally||Any(t,AllWords))return RmDrive.All;if(Array.IndexOf(AllMakers,f.Maker)>=0&&f.Kind!=CarKind.Classic)return RmDrive.All;
   if(f.Kind==CarKind.Suv)return f.Type==CarType.Van?f.Class>1?RmDrive.Rear:RmDrive.Front:RmDrive.All;if(f.Kind==CarKind.Exotic||f.Kind==CarKind.Classic)return RmDrive.Rear;if(f.Type==CarType.Compact||Array.IndexOf(FrontMakers,f.Maker)>=0)return RmDrive.Front;if(f.Kind==CarKind.Luxury&&f.Class==0)return RmDrive.Front;return RmDrive.Rear;}
  static bool Has(string maker,string key){List<Row> l;if(models.TryGetValue(key,out l))foreach(Row r in l)if(r.Maker==maker)return true;return false;}
  // "BMW 2002": the number right after the maker is the model, anywhere else it is a year.
  static bool AfterMaker(List<string> t,int i){return i>0&&(makers.ContainsKey(t[i-1])||i>1&&makers.ContainsKey(t[i-2]+t[i-1]));}
  static bool IsYear(string w){return w.Length==4&&(w[0]=='1'&&w[1]=='9'||w[0]=='2'&&w[1]=='0'&&w[2]<='3')&&char.IsDigit(w[2])&&char.IsDigit(w[3]);}
  static void Take(CarFacts f,Row r,ref bool top){f.Kind=r.Kind;f.Class=r.Class;f.Type=r.Type;top=r.Best;if(r.Newer&&f.Year>=2010&&f.Class<3)f.Class++;}
  static int Odds(string own,int d,int c,int b){float x=Draw(own,7u)*100f;return x<d?0:x<d+c?1:x<d+c+b?2:3;}
  // A motorcycle nobody has heard of: by its maker's sort, its words, the size of its engine.
  static void Two(CarFacts f,List<string> t,Row house,string own){f.Type=CarType.Bike;bool chop=house!=null&&house.Kind==CarKind.Chopper||Any(t,ChopWords)||house==null&&!Any(t,"sport","sports","superbike","ninja","moto","scooter","moped","small","medium")&&Draw(own,5u)<.35f;f.Kind=chop?CarKind.Chopper:CarKind.SportBike;int cc=0;foreach(string w in t){int n;if(w.Length<5&&!IsYear(w)&&int.TryParse(w,out n)&&n>=49&&n<=2500)cc=Math.Max(cc,n);}
   f.Class=Any(t,SmallWords)?0:cc>0?chop?cc<=500?0:cc<=950?1:cc<=1600?2:3:cc<=150?0:cc<=500?1:cc<=850?2:3:house!=null&&OnTwo(house.Kind)&&!Any(t,"medium","big","large")?house.Class:Any(t,"medium")?1:Any(t,"big","large","superbike")?3:chop?Odds(own,20,40,30):Odds(own,20,30,30);}
  // What the words say it is; false: nothing. known: the maker has had its say, only what changes that counts.
  static bool Words(CarFacts f,List<string> t,string own,bool known){
   if(Any(t,VanWords)){f.Kind=CarKind.Suv;f.Type=CarType.Van;f.Class=known?Math.Min(f.Class,1):Odds(own,65,30,5);return true;}
   if(Any(t,SuvWords)){f.Kind=CarKind.Suv;f.Type=CarType.Truck;if(!known)f.Class=Odds(own,45,38,14);return true;}
   if(Any(t,SuperWords)){f.Kind=CarKind.Exotic;f.Type=CarType.Exotic;f.Class=3;return true;}
   if(Any(t,RaceWords)){f.Kind=CarKind.Exotic;f.Type=CarType.Exotic;f.Class=Math.Max(2,known?f.Class+1:Odds(own,0,0,35));f.Class=Math.Min(3,f.Class);return true;}
   if(Any(t,NewWords)){f.Kind=CarKind.Exotic;f.Type=CarType.Exotic;f.Class=Math.Max(f.Class,Odds(own,0,0,65));return true;}
   if(known)return false;
   if(Any(t,OldWords)){f.Kind=CarKind.Classic;f.Type=CarType.Muscle;f.Class=Odds(own,20,45,25);return true;}if(Any(t,TunerWords)){f.Kind=CarKind.Tuner;f.Type=CarType.Tuner;f.Class=Odds(own,0,45,40);return true;}
   if(Any(t,LimoWords)){f.Kind=CarKind.Luxury;f.Type=CarType.Street;f.Class=2;return true;}if(Any(t,SportWords)){f.Kind=CarKind.Exotic;f.Type=CarType.Exotic;f.Class=Odds(own,0,45,45);return true;}
   if(Any(t,HatchWords)){f.Kind=CarKind.Tuner;f.Type=CarType.Compact;f.Class=Odds(own,75,20,5);return true;}if(Any(t,SedanWords)){f.Kind=CarKind.Luxury;f.Type=CarType.Street;f.Class=Odds(own,55,32,10);return true;}
   if(Any(t,"coupe")){f.Kind=CarKind.Tuner;f.Type=CarType.Tuner;f.Class=Odds(own,20,50,25);return true;}return false;}
  // Nothing in the name: what it looks like from its size (Workshop cars are often a size too big, so it goes by how they are built), and chance that never changes.
  static void Shape(CarFacts f,Vector3 s,string own){float tall=s.y/s.x,dice=Draw(own,3u);if(s.z<2.7f&&s.x<1.4f){f.Kind=CarKind.Tuner;f.Type=CarType.Compact;f.Class=0;return;} /* (a buggy, a quad, whatever it is) */
   if(s.y>1.75f&&tall>.98f||s.y>2.15f){f.Kind=CarKind.Suv;f.Type=s.z>4.4f&&tall>1.02f?CarType.Van:CarType.Truck;f.Class=Odds(own,60,32,7);}
   else if(s.y>1.6f&&tall>.86f){f.Kind=CarKind.Suv;f.Type=CarType.Truck;f.Class=Odds(own,42,36,16);}
   else if(tall<.665f&&s.z>3.6f){f.Kind=CarKind.Exotic;f.Type=CarType.Exotic;f.Class=Odds(own,0,20,45);}
   else if(s.z<4.25f){f.Kind=CarKind.Tuner;f.Type=tall>.8f?CarType.Compact:CarType.Tuner;f.Class=Odds(own,tall>.8f?65:35,28,tall>.8f?6:28);}
   else if(s.z>5.1f&&dice<.5f||dice<.2f){f.Kind=CarKind.Classic;f.Type=CarType.Muscle;f.Class=Odds(own,32,40,20);}
   else if(s.z<4.7f&&dice<.6f){f.Kind=CarKind.Tuner;f.Type=CarType.Tuner;f.Class=Odds(own,35,35,23);}
   else{f.Kind=CarKind.Luxury;f.Type=CarType.Street;f.Class=Odds(own,36,36,20);}}

  // ---- what it drives like, and costs ----
  // Every class has its own stretch of RmTune.Rating, with room between them: a car's parts lift it about one class, not two.
  public static readonly int[] Low={190,325,455,585},High={290,425,555,705};
  // What sets a category apart, as shares of what the rating counts (pull, grip, top speed, brakes); the sum is put right afterwards. Then weight and turning circle.
  static readonly float[][] Way={
   //            pull   grip   top    brakes weight turn
   new float[]{ -.05f, .11f, -.07f,  .05f,  .92f,  .93f}, // tuners: grip, and they turn in
   new float[]{ -.06f,-.05f,  .09f, -.02f, 1.2f, 1.05f}, // luxury: heavy, smooth and fast
   new float[]{ -.05f,-.11f, -.04f,  .02f,  1.05f, 1f},    // SUVs: strong and heavy
   new float[]{ -.03f, .07f,  .10f,  .02f, 1.04f, 1f},    // exotics: fast, with grip
   new float[]{  .10f,-.13f,  .02f, -.12f, 1.02f, 1.05f}, // muscle: pull and little grip
   new float[]{  .20f,-.12f,  .06f, -.15f,  .82f,  .95f}, // sports bikes: light, extremely quick
   new float[]{  .22f,-.23f, -.05f, -.05f, 1.4f,  1.35f}, // choppers: pull, no grip, a wide bend
   new float[]{  .05f, .06f, -.13f,  .04f,  .93f,  .92f}};// rally cars: they pull out of a bend and turn in, and run out of top speed
  static readonly float[] Counts={.36f,.26f,.24f,.14f}; // (as RmTune.Rating counts them)
  static void Numbers(CarFacts f,string own,Vector3 size,bool top){f.Class=Mathf.Clamp(f.Class,0,3);float h=Draw(own,11u),place=top?.82f+.18f*h:.04f+.76f*h,want=(Mathf.Lerp(Low[f.Class],High[f.Class],place)-99.5f)/899f;float[] w=Way[(int)f.Kind],v=new float[4];
   // its own mix within the category
   for(int i=0;i<4;i++)v[i]=w[i]+(Draw(own,20u+(uint)i)-.5f)*.05f;float lo=-.6f,hi=1.2f;for(int k=0;k<26;k++){float m=(lo+hi)*.5f,sum=0f;for(int i=0;i<4;i++)sum+=Counts[i]*Mathf.Clamp01(m+v[i]);if(sum<want)lo=m;else hi=m;}
   RmSpec o=RmSpec.For(f.Type,size);f.Accel=(RmTune.A0+RmTune.A1*Mathf.Clamp01(hi+v[0]))/o.Accel;f.Grip=(RmTune.G0+RmTune.G1*Mathf.Clamp01(hi+v[1]))/o.Grip;f.Top=(RmTune.T0+RmTune.T1*Mathf.Clamp01(hi+v[2]))/o.Top;f.Brake=(RmTune.B0+RmTune.B1*Mathf.Clamp01(hi+v[3]))/o.Brake;
   float big=f.Bike?1f:Mathf.Clamp(size.x*size.y*size.z/(f.Kind==CarKind.Suv?15.5f:11.5f),.72f,1.3f);f.Mass=w[4]*Mathf.Lerp(1f,big,.7f)*(.95f+.1f*Draw(own,31u));if(f.Type==CarType.Compact)f.Mass*=.98f;f.Turn=w[5]*(.97f+.06f*Draw(own,33u));
   f.Price=PriceOf(f,RmTune.Rating(Stock(f,f.Type,size,1f)),Draw(own,41u));}
  // The career's ladder: a win pays 1,500 to 4,000 (RmTune.Prize), so a D car is two or three good races, a C car five to ten, a B car an
  // evening, and an A car something to save for. Within a class by how well it goes, then its category, then up to 18 percent either way that is this model's own.
  static readonly float[] From={3300f,11500f,32000f,82000f},Till={7600f,20500f,53000f,235000f},Dear={1f,1.06f,1f,1.18f,1.05f,.86f,.84f,1.08f};static readonly int[] Least={3000,10000,28000,75000},Most={9400,24500,62000,450000};
  static int PriceOf(CarFacts f,int rating,float dice){int c=f.Class;float p=Mathf.Clamp01((rating-Low[c])/(float)(High[c]-Low[c]));float x=From[c]*Mathf.Pow(Till[c]/From[c],p)*Dear[(int)f.Kind]*(.82f+.36f*dice);x=Mathf.Clamp(x,Least[c],Most[c]);int step=x<10000f?50:x<30000f?250:x<100000f?500:2500;return Mathf.Clamp(Mathf.RoundToInt(x/step)*step,Least[c],Most[c]);}
 }
}
