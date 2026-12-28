using System;
using System.Collections.Generic;
using UnityEngine;
namespace CitiesStreetRacing {
 // v21, the career: the hookmen. Eighteen drivers from all over the USA who are on tour and have each moved into one part
 // of the player's own city. Won races of a class bring them out one after the other; enough of them beaten opens the
 // next class of cars. Plain data and rules, no engine calls (VerifyV21Career.cs); in the city: RacerModeCareerCity.cs.
 public sealed class RmHookman {
  public int N,Class;public string Name="",Nick="",Home="",Before="",Lost="",Beat="";public CarKind Kind; // Before: what they say on the grid; Lost: after the player beat them; Beat: after they beat the player
  public float Hue,Sat=.85f,Val=.85f,Talent;public RmNature Nature;public RmKind Race;public float Length;public int Others; // Others: how many more are in the race
  public string Full{get{return Name+", \""+Nick+"\"";}}
 }
 public static class RmHookmen {
  static RmNature N(float bold,float drift,float aggro,float block,float cool){return new RmNature{Bold=bold,Drift=drift,Aggro=aggro,Block=block,Cool=cool};}
  static RmHookman H(int cl,string name,string nick,string home,CarKind kind,float hue,float talent,RmNature nature,RmKind race,float length,int others,string before,string lost,string beat){return new RmHookman{Class=cl,Name=name,Nick=nick,Home=home,Kind=kind,Hue=hue,Talent=talent,Nature=nature,Race=race,Length=length,Others=others,Before=before,Lost=lost,Beat=beat};}
  public static readonly RmHookman[] All=Number(new[]{
   // class D
   H(0,"Walt Brennecke","Biscuit","Buffalo, New York",CarKind.Suv,.09f,.46f,N(-.4f,0f,.35f,.6f,.7f),RmKind.Sprint,2200f,2,"I drove a snow plough for nine winters. Move over.","Fair enough. You found grip I never knew was there.","Slow and steady. Told you."),
   H(0,"Dolores Quintana","Penny","Albuquerque, New Mexico",CarKind.Tuner,.93f,.5f,N(.2f,.55f,.3f,.2f,.5f),RmKind.Dash,2400f,2,"One finish, any road you like. I like all of them.","You picked the better streets. I'll learn them too.","I got lost twice and still beat you."),
   H(0,"Hank Lindqvist","Skillet","Duluth, Minnesota",CarKind.Classic,.03f,.53f,N(.4f,.6f,.5f,.4f,.35f),RmKind.Circuit,2600f,1,"She's older than you, and she still pulls.","Well, she did warm up the tyres for you.","Old iron, new loser."),
   H(0,"Tamika Rowe","Crosstown","Memphis, Tennessee",CarKind.Luxury,.76f,.57f,N(.1f,0f,.25f,.8f,.85f),RmKind.Sprint,3000f,0,"Just you and me. I won't leave a gap, so don't ask.","You waited for the one gap I left. Good.","I said no gaps."),
   // class C
   H(1,"Eddie Marchand","Turnpike","Newark, New Jersey",CarKind.Tuner,.55f,.58f,N(.5f,0f,.75f,.7f,.4f),RmKind.Sprint,3200f,2,"I learned to merge in rush hour. You'll feel it.","All right, all right. You can have the lane.","Exit's back there, pal."),
   H(1,"Grace Nakano","Fog Line","San Francisco, California",CarKind.SportBike,.0f,.62f,N(.3f,0f,.1f,.1f,.9f),RmKind.Dash,3200f,1,"Two wheels, one line. Try to see where I went.","You saw every line I took. Nobody does that.","You were looking at my tail light the whole way."),
   H(1,"Leon Batiste","Levee","New Orleans, Louisiana",CarKind.Luxury,.36f,.64f,N(-.1f,.5f,.3f,.5f,.95f),RmKind.Circuit,3400f,2,"No hurry. We go round until one of us is tired.","Smooth. I would have clapped, but I was steering.","Same corner, every lap. You never fixed it."),
   H(1,"Boone Haskell","Tailgate","Tulsa, Oklahoma",CarKind.Suv,.07f,.67f,N(.2f,0f,.95f,.6f,.3f),RmKind.Sprint,3600f,0,"If you feel a bump, that was me saying hello.","Hit you twice and you still got by. Respect.","Paint's cheap. Losing isn't."),
   // class B
   H(2,"Ruben Salcedo","Ditch","Phoenix, Arizona",CarKind.Classic,.11f,.68f,N(.7f,.85f,.5f,.3f,.4f),RmKind.Circuit,3600f,2,"Sideways is the quick way. Watch.","Sideways looks good. You looked quick.","Told you to watch."),
   H(2,"Carla Voss","Icebox","Milwaukee, Wisconsin",CarKind.Chopper,.58f,.7f,N(0f,0f,.6f,.5f,1f),RmKind.Sprint,4000f,1,"I don't talk much before a race.","Hm. Good race.","I don't talk much after one either."),
   H(2,"Desmond Pryce","Overpass","Atlanta, Georgia",CarKind.Tuner,.83f,.73f,N(.6f,.5f,.4f,.6f,.6f),RmKind.Dash,4200f,2,"Up, over, under, through. I know what a road is for.","I had the short way. You had the fast way.","There were three ways to win that. You took the fourth."),
   H(2,"Nell Farraday","Drizzle","Seattle, Washington",CarKind.SportBike,.5f,.76f,N(.4f,0f,.15f,.2f,.9f),RmKind.Sprint,4400f,0,"Dry streets? This will feel like cheating.","Not a wheel wrong all night. That's rain driving.","You brake like it's wet."),
   H(2,"Tobias Crane","Foundry","Pittsburgh, Pennsylvania",CarKind.Luxury,.0f,.79f,N(.1f,0f,.8f,.95f,.8f),RmKind.Circuit,4200f,1,"Four hundred bridges back home. I block all of them.","You got past. Tell me how, one day.","Closed for repairs. All of it."),
   // class A
   H(3,"Sunny Okafor","Causeway","Miami, Florida",CarKind.Exotic,.47f,.8f,N(.7f,0f,.4f,.3f,.7f),RmKind.Sprint,5000f,2,"Long straights, warm air, full tank. Try to keep up.","You kept up. And then you kept going.","That's top speed for you. I had some left."),
   H(3,"Ike Whitlock","Long Haul","Houston, Texas",CarKind.Classic,.61f,.83f,N(.3f,.5f,.7f,.7f,.8f),RmKind.Sprint,6000f,1,"Six kilometres. Most people run out of nerve at four.","Still had nerve left at the end. I didn't.","See you at the next one. If you get there."),
   H(3,"Vera Stanic","Marquee","Las Vegas, Nevada",CarKind.Exotic,.14f,.86f,N(.9f,.6f,.5f,.4f,.5f),RmKind.Dash,5200f,2,"They put lights up for me. Mind your eyes.","They can move the lights over to you now.","Curtain."),
   H(3,"Russell Tate","Assembly","Detroit, Michigan",CarKind.Classic,.02f,.89f,N(.5f,0f,.75f,.8f,.9f),RmKind.Circuit,5000f,0,"I built this one bolt by bolt. Every one of them is tight.","Nothing broke. You were just quicker.","Bolt by bolt, metre by metre."),
   H(3,"Josephine Hale","Half Past","Los Angeles, California",CarKind.Exotic,.0f,.94f,N(.8f,.55f,.55f,.7f,1f),RmKind.Sprint,6000f,3,"Seventeen names on the list and you got through them all. I'm the last.","That's it, then. The list is yours.","So close. Everyone says that."),
  });
  static RmHookman[] Number(RmHookman[] a){for(int i=0;i<a.Length;i++)a[i].N=i;a[a.Length-1].Sat=0f;return a;} // (the last one drives in white)
  // ---- the rules ----
  public static readonly int[] Needs={3,3,4,5};               // how many of a class must be beaten to open the next one (A: all of them)
  static readonly int[] shows={2,3,5,6,8};                    // won races of the class that bring out its first, second ... hookman
  static readonly int[] first={0,4,8,13,18};
  public const int First=2;
  public static int Of(int cl){return cl<0||cl>3?0:first[cl+1]-first[cl];}
  public static RmHookman At(int n){return n>=0&&n<All.Length?All[n]:null;}
  public static int In(string tag){int n;return tag!=null&&tag.StartsWith("boss:",StringComparison.Ordinal)&&int.TryParse(tag.Substring(5),out n)&&n>=0&&n<All.Length?n:-1;} // whose race it is (-1: no hookman's)
  public static int Wins(RmCareer c,int cl){return Math.Max(0,c.Num("hook.w"+cl));}
  public static bool Beaten(RmCareer c,int n){return c.Num("hook.b"+n)>0;}
  public static int BeatenIn(RmCareer c,int cl){int k=0;foreach(RmHookman h in All)if(h.Class==cl&&Beaten(c,h.N))k++;return k;}
  public static int BeatenAll(RmCareer c){int k=0;foreach(RmHookman h in All)if(Beaten(c,h.N))k++;return k;}
  public static bool Done(RmCareer c){return BeatenAll(c)>=All.Length;}
  // How many more races of its class must be won before a hookman turns up (0: is there). The very last one only comes once nobody else is left.
  public static int Missing(RmCareer c,int n){RmHookman h=At(n);if(h==null)return 99;return Math.Max(0,shows[n-first[h.Class]]-Wins(c,h.Class));}
  public static bool Shows(RmCareer c,int n){RmHookman h=At(n);if(h==null||h.Class>c.Open||Beaten(c,n)||Missing(c,n)>0)return false;return n!=All.Length-1||BeatenAll(c)>=All.Length-1;}
  // A race won in a car of class cl (there: which classes the city has cars of; null: all). A class without a single car would be a dead end: a win in the next better
  // one counts for it too, and once it is open so does a win in the best one below it (not before: its hookmen would all be there at once).
  public static void Won(RmCareer c,int cl,bool[] there=null){if(cl<0||cl>3)return;c.Add("hook.w"+cl,1);if(there==null)return;for(int k=cl-1;k>=0&&!there[k];k--)c.Add("hook.w"+k,1);for(int k=cl+1;k<=Math.Min(3,c.Open)&&!there[k];k++)c.Add("hook.w"+k,1);}
  // The class of car whose wins count for class cl: its own, or in a city without one the nearest below it, or else above it.
  public static int Drive(int cl,bool[] there){if(there==null||there[cl])return cl;for(int k=cl-1;k>=0;k--)if(there[k])return k;for(int k=cl+1;k<4;k++)if(there[k])return k;return cl;}
  static string InCar(int cl,bool[] there){int k=Drive(cl,there);return " in a class "+CarBook.Classes[k]+" car"+(k==cl?"":" (this city has none of class "+CarBook.Classes[cl]+")");}
  // May this car race that hookman: of their class or a lower one - or there is no such car.
  public static bool Fits(int car,int cl,bool[] there){if(car<=cl)return true;if(there==null)return false;for(int k=0;k<=cl;k++)if(there[k])return false;return true;}
  // Beaten: true when that opened a class.
  public static bool Win(RmCareer c,int n){RmHookman h=At(n);if(h==null)return false;c.Set("hook.b"+n,1);if(h.Class<3&&h.Class>=c.Open&&BeatenIn(c,h.Class)>=Needs[h.Class]){c.Open=Math.Min(3,h.Class+1);return true;}return false;}
  public static int Cash(int cl){return 1500+1500*Math.Max(0,Math.Min(3,cl));}public static int Rep(int cl){return 150+100*Math.Max(0,Math.Min(3,cl));}
  // Everybody beaten: they all come back, a little quicker. The classes stay open.
  public static int Tour(RmCareer c){return Math.Max(1,c.Num("hook.tour",1));}
  public static bool Again(RmCareer c){if(!Done(c))return false;foreach(RmHookman h in All)c.Set("hook.b"+h.N,(string)null);for(int k=0;k<4;k++)c.Set("hook.w"+k,(string)null);c.Set("hook.tour",Tour(c)+1);return true;}
  // How good they are: their own talent, more on every tour, and by how good the player wants the others (skill 0 .. 1).
  public static float Talent(RmCareer c,int n,float skill){RmHookman h=At(n);return h==null?.5f:Mathf.Clamp(h.Talent+.04f*(Tour(c)-1)+(Mathf.Clamp01(skill)-.5f)*.3f,.1f,.99f);}
  // Their car: parts for the class, in their own colours; always the same.
  public static RmBuild Build(int n){RmHookman h=At(n);System.Random r=new System.Random(4099+n*7919);RmBuild b=RmTune.Rival(r,.5f+.6f*h.Class+.08f*(n-first[h.Class]),1f);b.Painted=true;b.Hue=h.Hue;b.Sat=h.Sat;b.Val=h.Val;b.Finish=RmFinish.Gloss;b.Glow=1;b.GlowHue=h.Hue;b.Flame=1;b.FlameHue=h.Hue;RmTune.Named(b,n);b.Clean();return b;}
  public static Color Colour(int n){RmHookman h=At(n);return h==null?Color.white:HSV(h.Hue,h.Sat*.8f,1f);}
  internal static Color HSV(float h,float s,float v){h=(h-Mathf.Floor(h))*6f;int i=(int)h;float f=h-i,p=v*(1f-s),q=v*(1f-s*f),t=v*(1f-s*(1f-f));return i==0?new Color(v,t,p):i==1?new Color(q,v,p):i==2?new Color(p,v,t):i==3?new Color(p,q,v):i==4?new Color(t,p,v):new Color(v,p,q);} // (Unity's own is an engine call)
  // What comes next, in a sentence; n: the hookman it is about (-1: none). there: as for Won.
  public static string Next(RmCareer c,Func<int,string> where,out int n,bool[] there=null){n=-1;int cl=Math.Max(0,Math.Min(3,c.Open));
   if(Done(c))return "Every hookman is beaten. Start the tour again on the career page and they come back quicker.";
   for(int k=first[cl];k<first[cl+1];k++)if(Shows(c,k)){n=k;int more=Needs[cl]-BeatenIn(c,cl);return "Beat "+All[k].Nick+(where!=null?" "+where(k):"")+". "+(cl<3?(more==1?"One more hookman opens class "+CarBook.Classes[cl+1]+".":more+" more hookmen open class "+CarBook.Classes[cl+1]+"."):more==1?"The last one on the list.":more+" of class A are left.");}
   int least=99;for(int k=first[cl];k<first[cl+1];k++)if(!Beaten(c,k)){int m=Missing(c,k);if(m>0&&m<least)least=m;}
   if(least<99)return "Win "+(least==1?"one more race":least+" more races")+InCar(cl,there)+" and a hookman turns up.";
   for(int k=0;k<All.Length;k++)if(Shows(c,k)){n=k;return "Beat "+All[k].Nick+(where!=null?" "+where(k):"")+": only then comes the last one on the list.";}
   for(int k=0;k<All.Length;k++){int m=Missing(c,k);if(!Beaten(c,k)&&m>0)return "Win "+(m==1?"one more race":m+" more races")+InCar(All[k].Class,there)+": "+All[k].Nick+" is still out there, and so is the last one on the list.";}
   return "Race on.";}
 }

 // ---- the parts of the player's city the hookmen live in: its districts, or where it has too few of them the points of
 // the compass. From the streets alone. ----
 public sealed class RmQuarter {public string Name="",Key="";public readonly List<int> Nodes=new List<int>();} // Key: "d12" a district, "c3" by the compass
 public static class RmQuarters {
  static readonly string[] sides={"the north side","the north-east side","the east side","the south-east side","the south side","the south-west side","the west side","the north-west side"};
  const int Least=4;
  // nodes: the crossings that can be driven to. district: which one a place is in (0: none); name: what it is called.
  public static List<RmQuarter> Of(IList<Vector3> p,IList<int> nodes,Func<Vector3,int> district,Func<int,string> name){List<RmQuarter> l=new List<RmQuarter>();if(nodes.Count==0)return l;SortedDictionary<int,RmQuarter> d=new SortedDictionary<int,RmQuarter>();List<int> rest=new List<int>();
   foreach(int n in nodes){int k=district!=null?district(p[n]):0;if(k<=0){rest.Add(n);continue;}RmQuarter q;if(!d.TryGetValue(k,out q)){string s=name!=null?name(k):null;d[k]=q=new RmQuarter{Key="d"+k,Name=string.IsNullOrEmpty(s)?"district "+k:s};}q.Nodes.Add(n);}
   foreach(RmQuarter q in d.Values)if(q.Nodes.Count>=Least)l.Add(q);else rest.AddRange(q.Nodes);
   if(l.Count>=3)return l;if(rest.Count<Least)rest=l.Count>0?rest:new List<int>(nodes);
   Vector3 mid=Vector3.zero;foreach(int n in nodes)mid+=p[n];mid/=nodes.Count;float far=0f;foreach(int n in nodes)far+=Flat(p[n]-mid);far/=nodes.Count; /* (the mean way out: robust against one far road) */
   RmQuarter[] c=new RmQuarter[9];foreach(int n in rest){Vector3 v=p[n]-mid;int k=Flat(v)<far*.55f?8:((int)Math.Floor(Math.Atan2(v.x,v.z)/(Math.PI/4.0)+.5)+8)%8;if(c[k]==null)c[k]=new RmQuarter{Key="c"+k,Name=k==8?"the middle of town":sides[k]};c[k].Nodes.Add(n);}
   foreach(RmQuarter q in c)if(q!=null&&(q.Nodes.Count>=Least||l.Count==0))l.Add(q);return l;}
  static float Flat(Vector3 v){return Mathf.Sqrt(v.x*v.x+v.z*v.z);}
  // Where hookman n lives in this city: where it did before, if that part is still there; else in one with the fewest of them. Remembered under the city's own key.
  public static RmQuarter Home(RmCareer c,string city,int n,List<RmQuarter> all){if(all.Count==0)return null;string key="hook.at."+city+"."+n,was=c.Get(key);foreach(RmQuarter q in all)if(q.Key==was)return q;
   int[] taken=new int[all.Count];for(int k=0;k<RmHookmen.All.Length;k++){string at=k==n?"":c.Get("hook.at."+city+"."+k);for(int i=0;i<all.Count;i++)if(all[i].Key==at)taken[i]++;}
   int best=-1,least=int.MaxValue,from=new System.Random(Seed(city)+n*31).Next(all.Count);for(int i=0;i<all.Count;i++){int k=(from+i)%all.Count;if(taken[k]<least){least=taken[k];best=k;}}c.Set(key,all[best].Key);return all[best];}
  // A city's identifier, short enough for a key.
  public static string City(string id){return Seed(string.IsNullOrEmpty(id)?"city":id).ToString("x8");}
  public static int Seed(string s){uint h=2166136261u;foreach(char ch in s??"")h=(h^ch)*16777619u;return (int)(h>>1);}
 }
}
