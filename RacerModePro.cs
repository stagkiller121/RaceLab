using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;
namespace CitiesStreetRacing {
 // v32 (user: "Make professional races too, like tournaments found randomly around the map, but may require certain performance,
 // class, or category"). A tournament is a cup (RmCup: points, the same drivers, kept in the career) that stands somewhere in the
 // city with a flare of its own and lets only some cars in. Its races are professional ones: closed streets, curbs and barriers
 // all the way round (ProTrack.cs), spectators, no police and no shortcuts.
 public sealed partial class RmCup {
  public bool Pro,Any;public int Least,Most; // Any: every class may enter (Class is then only who the others are); Least, Most: the car's rating (0: no limit)
  static readonly string[] ProNames={"Harbor Grand Prix","City Masters","Three Bridges Grand Prix","Metro Championship","Golden Hour Invitational","Downtown Grand Prix","Checkered Night Masters","Riverside Grand Prix","Summit Championship","Grand Avenue Masters","Old Town Grand Prix","Skyline Championship"};
  static readonly RmKind[] ProWays={RmKind.Circuit,RmKind.Sprint,RmKind.Circuit,RmKind.Knock};static readonly string[] Rounds={"qualifying","semi-final","final"};
  public const int Best=999,Worst=100;
  // One somewhere in the city. cls, kind, rating: the player's own car; cars: how many of each category there are here; fits: their car may enter as it is.
  public static RmCup ProOffer(int seed,int cls,int kind,int rating,int[] cars,bool fits){System.Random r=new System.Random(seed);cls=Mathf.Clamp(cls,0,3);RmCup c=new RmCup{Pro=true,Seed=seed,Class=cls,Kind=-1,Any=true,Legs=3,Name=ProNames[r.Next(ProNames.Length)]};bool own=cars!=null&&kind>=0&&kind<cars.Length&&cars[kind]>=RmChoice.KindLeast;
   int how=r.Next(5);if(fits){if(how==0)c.Any=false;else if(how==1&&own)c.Kind=kind;else if(how==2&&own){c.Kind=kind;c.Any=false;}else if(how==3)c.Least=Down(rating-20-r.Next(60));else if(how==4){c.Any=false;c.Most=Up(rating+20+r.Next(60));}else c.Any=false;}
   else{int other=-1;if(cars!=null)for(int k=0,from=r.Next(cars.Length);k<cars.Length&&other<0;k++){int q=(from+k)%cars.Length;if(q!=kind&&cars[q]>=RmChoice.KindLeast)other=q;}
    if(how<2&&other>=0){c.Kind=other;if(how==1)c.Any=false;}else if(how==2&&cls<3){c.Any=false;c.Class=cls+1;}else c.Least=Up(rating+50+r.Next(110));}
   if(c.Least<=Worst)c.Least=0;if(c.Least>Best-25)c.Least=Best-25;if(c.Most>=Best)c.Most=0;if(c.Kind<0&&c.Any&&c.Least==0&&c.Most==0)c.Any=false; /* (never open to everybody) */
   c.Fee=Fees[c.Class]*3/2/50*50;c.Prize=Mathf.RoundToInt(c.Fee*(7f+2f*(float)r.NextDouble()+(fits?0f:1.5f))/100f)*100;return c;}
  static int Down(int n){return n/25*25;}static int Up(int n){return (n+24)/25*25;}
  // May this car enter? "": yes. (rating 0: not known, then only class and category count)
  public string Lets(int cls,int kind,int rating){if(!Any&&cls!=Class)return "class "+CarBook.Classes[Class]+" cars only";if(Kind>=0&&kind!=Kind)return CarBook.Kinds[Kind].ToLowerInvariant()+" only";if(rating>0&&Least>0&&rating<Least)return "needs a rating of "+Least+", yours is "+rating;if(rating>0&&Most>0&&rating>Most)return "rating "+Most+" at most, yours is "+rating;return "";}
  // Who may enter, in words.
  public string Cars(){string s=!Any?"class "+CarBook.Classes[Class]:"";if(Kind>=0)s+=(s.Length>0?", ":"")+CarBook.Kinds[Kind].ToLowerInvariant();if(Least>0)s+=(s.Length>0?", ":"any class, ")+"rating "+Least+" or more";if(Most>0)s+=(s.Length>0?", ":"any class, ")+"rating "+Most+" at most";return s.Length==0?"any car":s;}
  public string Round(int leg){return Pro?Rounds[leg>=Legs-1?2:leg==0?0:1]:"race "+(leg+1);}
  string Extra(){return "\t"+I(Pro?1:0)+"\t"+I(Any?1:0)+"\t"+I(Least)+"\t"+I(Most);}
  static void Extra(RmCup c,string[] a){if(a.Length<14)return;int[] n=new int[4];for(int i=0;i<4;i++)if(!int.TryParse(a[10+i],NumberStyles.Integer,CultureInfo.InvariantCulture,out n[i]))return;c.Pro=n[0]==1;c.Any=n[1]==1;c.Least=Mathf.Clamp(n[2],0,Best);c.Most=Mathf.Clamp(n[3],0,Best);}
 }
 public static class RmPro {
  // How often the way of a race comes by a junction it has been at before (a loop's start and end are the same one): a track with barriers should not. 99: it doesn't work at all.
  public static int Crossings(RmGraph g,RmEvent e,Func<ushort,RmRoad> road){int laps=e.Laps;List<RmGraph.Edge> way=new List<RmGraph.Edge>();List<int> legs=new List<int>(),order=new List<int>();for(int k=0;k<e.Cp.Length;k++)order.Add(k);e.Laps=1;try{if(!g.Lay(e,order,road,way,legs,new List<Vector3>())||legs.Count==0)return 99;}finally{e.Laps=laps;}
   int n=Math.Min(way.Count,legs[legs.Count-1]),x=0;if(n<2)return 99;if(e.Loop&&way[0].Seg==way[n-1].Seg)return 99;HashSet<int> seen=new HashSet<int>();for(int i=0;i<n;i++)if(!seen.Add(way[i].To))x++;return x;}
 }
 public sealed partial class RacerMode {
  static readonly Color ProGold=new Color(1f,.84f,.25f,.26f);
  static bool Tours{get{return Career.Num("pro.on",1)!=0;}}
  int proTodo,proTry,proErrors,proRate;float proRateAt,proCarsAt,proFanAt;string proRateOf="";bool proSaid;RmEvent proBest;int proBestX;ProTrack proTrack;
  void ProBad(string what,Exception ex){if(proErrors++<6)Debug.LogError("[RaceLab] Racer mode, professional races ("+what+"): "+ex);}
  // A professional race is on, and the police have nothing to do with it (unless its route says so).
  bool ProRace{get{return race!=null&&current!=null&&current.Pro;}}
  bool ProPeace{get{return ProRace&&(current.Play==null||current.Play.Police==0);}}
  static Color EventColour(RmEvent e){return e.Offer!=null||e.Pro&&e.R!=null&&e.R.Tag.StartsWith("cup:",StringComparison.Ordinal)?ProGold:KindColours[(int)e.Kind];}

  // ---- tournaments about the city ---- (looked for one at a time after the list of races was made: laying one out takes a few milliseconds)
  partial void OnEvents_Pro(){proTodo=Tours&&cup==null?3:0;proTry=0;proBest=null;proBestX=99;}
  int MyRating(){VehicleInfo v=MyOwn;if(v==null)return 0;float t=Time.realtimeSinceStartup;if(v.name==proRateOf&&t-proRateAt<2f&&t>=proRateAt)return proRate;proRateOf=v.name;proRateAt=t;return proRate=RmTune.Rating(SpecOf(v,false,Shop.For(v.name)));}
  string ProWhy(RmCup c){CarFacts f=CarBook.Of(MyOwn);return f==null?"":c.Lets(f.Class,(int)f.Kind,c.Least>0||c.Most>0?MyRating():0);}
  // One try to lay a professional race out: its streets should not cross themselves. null: not this time.
  RmEvent ProTry(RmKind k,float length,int at,out int x){x=99;RmEvent e=Place(k,length,at,at+1);if(e==null||e.Own!=null)return null;e.Pro=true;e.Play=new TrackPlay{Closed=true};x=RmPro.Crossings(graph,e,city.Road);return x<99?e:null;}
  RmEvent ProPlace(RmKind k,float length){RmEvent best=null;int bx=99;for(int pass=0;pass<2&&best==null;pass++){for(int t=0;t<6&&bx>0;t++){int x;RmEvent e=ProTry(k,length,t%6,out x);if(e!=null&&x<bx){bx=x;best=e;}}k=RmKind.Sprint;}return best;}
  void ProFind(){bool loop=proTodo!=2;int x;RmEvent e=ProTry(loop&&!noLaps?RmKind.Circuit:RmKind.Sprint,loop?3800f:3200f,proTry%6,out x);if(e!=null&&x<proBestX){proBest=e;proBestX=x;}if(proBestX>0&&++proTry<8)return;
   e=proBest;int nth=proTodo--;proTry=0;proBest=null;proBestX=99;if(e==null)return;CarFacts f=CarBook.Of(MyOwn);if(f==null)return;RmCup c=RmCup.ProOffer(rnd.Next(1<<30),f.Class,(int)f.Kind,MyRating(),kindsIn,nth!=1);e.Offer=c;e.Name=c.Name;e.R=new RmRules{Tag="pro:offer",Rivals=7};events.Add(e);Beams();
   if(!proSaid){proSaid=true;Popup("A PRO TOURNAMENT IS ON NEAR HERE",3f,HudGold);}}
  string ProLine(RmEvent e){RmCup c=e.Offer;return "Pro tournament for "+c.Cars()+"  -  "+c.Legs+" rounds, 7 rivals, first prize "+GarageBench.Money(c.Prize);}
  string ProAsk(RmEvent e){string why=ProWhy(e.Offer);return why.Length>0?"     Not with this car: "+why:"     Entry "+GarageBench.Money(e.Offer.Fee);}
  // Enter in its flare: the car is looked at, the fee is paid, and the first round begins right there.
  bool ProEnter(RmEvent e){RmCup c=e.Offer;if(cup!=null)return No("FIRST FINISH THE "+cup.Name.ToUpperInvariant()+", OR GIVE IT UP IN THE MENU",HudGold);string why=ProWhy(c);if(why.Length>0)return No("NOT WITH THIS CAR: "+why.ToUpperInvariant(),HudGold);EnterCup(c);if(cup!=c)return false;e.Offer=null;e.Name=c.Name+", "+c.Round(0);e.R=LegRules();events.RemoveAll(q=>q.Offer!=null);return true;}
  RmRules LegRules(){float mean=me!=null&&me.B!=null?me.B.Mean(Shop.Free):0f;RmFoe[] f=new RmFoe[cup.Foes.Count];for(int i=0;i<f.Length;i++){RmCupFoe q=cup.Foes[i];f[i]=new RmFoe{Name=q.Name,Model=q.Model,Talent=q.Talent,B=RmTune.Rival(new System.Random(q.Seed),mean,Skill)};}return new RmRules{Foes=f,Class=cup.Class,Kind=cup.Kind,Tag="cup:"+cup.Leg,Round=cup.Leg+1};}

  // ---- its track ----
  // From the middle of the line to the curb at each of its points, whether that is a tunnel, and whether people can stand beside it.
  void ProHalf(RmLine l,out float[] half,out bool[] tunnel,out bool[] ground){int n=l.N;half=new float[n];tunnel=new bool[n];ground=new bool[n];float was=5f;for(int i=0;i<n;i++){RmRoad r=city.Road((ushort)(l.Key[i]>>8));if(r!=null&&r.C!=null){float h=r.Kerb>2f?Mathf.Min(r.Kerb,r.Half):r.Half;if(r.Raised)h=Mathf.Min(h,r.Half-ProTrack.Stand-ProTrack.Deep-.1f);was=Mathf.Clamp(h,2.4f,24f);tunnel[i]=r.Tunnel;ground[i]=r.Ground&&!r.Raised&&!r.Tunnel;}half[i]=was;}}
  // The others know where the barriers are.
  void ProNarrow(RmLine l){if(!ProTrack.On)return;float[] h;bool[] t,g;ProHalf(l,out h,out t,out g);h=ProTrack.Ease(h,false);for(int i=0;i<h.Length;i++)h[i]=t[i]?99f:Mathf.Max(.4f,h[i]+ProTrack.Stand-RmLine.Car-.1f);l.Within(h);}
  ProTrack ProUp(){proTrack=null;if(!ProRace||!ProTrack.On||raceLine==null||raceLine.Gate==null||raceLine.Gate.Length==0)return null;try{RmLine l=raceLine;float[] h;bool[] t,g;ProHalf(l,out h,out t,out g);int c=current.Cp.Length,first=0,finish=l.Piece(l.Gate[l.Gate.Length-1]),count=Mathf.Min(l.N,finish+28);bool round=false;
     if(current.Loop&&l.Gate.Length>=2*c){int[] z=ProTrack.Lap(l,l.Gate[2*c-1]-l.Gate[c-1]);if(z!=null){first=z[0];count=z[1];round=true;}}
     ProTrack k=ProTrack.Of(l,h,t,g,first,count,round,finish);if(k==null||k.Edges.Length==0)return null;city.Humps.AddRange(k.Roads());return proTrack=k;}catch(Exception ex){ProBad("its track",ex);proTrack=null;return null;}}
  partial void OnAway_Pro(){proTrack=null;}

  // ---- its crowd: figures at the places near the player, besides the real people who walk over (MeetCrowd) ----
  void ProFans(){if(proTrack==null||!Crowds||phase!=Phase.Race&&phase!=Phase.Count)return;int most=FanMany[Mathf.Clamp(FxQ.Level,0,3)];if(phase==Phase.Count&&fans.Count+fanSpare.Count<most&&(Time.frameCount&1)==0)FanBody();float now=Time.realtimeSinceStartup;if(now<proFanAt&&now>proFanAt-5f)return;proFanAt=now+.2f;
   int have=fans.Count+fanTodo.Count;ProSpot[] s=proTrack.Spots;for(int turn=0;turn<2&&have<most;turn++){int best=-1;float bd=300f*300f;for(int k=0;k<s.Length;k++){float d=(s[k].At-me.C.P).sqrMagnitude;if(d>=bd||phase!=Phase.Count&&d<70f*70f)continue;bool full=false;for(int i=0;i<fans.Count&&!full;i++)full=fans[i].Spot==k+1;for(int i=0;i<fanTodo.Count&&!full;i++)full=fanTodo[i].Spot==k+1;if(!full){bd=d;best=k;}}
    if(best<0)return;int n=s[best].Grand?6:5;for(int i=0;i<n&&have<most;i++,have++){Vector3 at=ProTrack.Place(s[best],((i+.5f)/n*2f-1f)*.9f+.06f*(float)rnd.NextDouble(),(float)rnd.NextDouble());fanTodo.Add(new FanSpot{From=at+s[best].In*.4f,At=at,Spot=best+1});}}}
  partial void OnFrame_Pro(float dt){try{if(proTodo>0&&phase==Phase.Roam&&lay==0&&graph!=null&&(Time.frameCount&3)==0)ProFind();}catch(Exception ex){proTodo=0;ProBad("looking for a place",ex);}
   try{if(!ProRace)return;float now=Time.realtimeSinceStartup;if(now>=proCarsAt||now<proCarsAt-5f){proCarsAt=now+.2f;Vector3[] at=new Vector3[rides.Count];for(int i=0;i<at.Length;i++)at[i]=rides[i].C.P;ProTrack.Cars=at;}ProFans();}catch(Exception ex){ProBad("the crowd",ex);}}

  // ---- the menu, under the cups ----
  void ProRows(RmPage p){p.Items.Add(RmItem.Heading("Professional races"));
   p.Items.Add(RmItem.Flag("Pro tournaments about town",()=>Tours,v=>{Career.Set("pro.on",v?1:0);CareerDirty=true;if(On&&Me!=null){Me.events.RemoveAll(e=>e.Offer!=null);Me.OnEvents_Pro();Me.Beams();}},"Three rounds with points, found at golden flares and on the city map. Some let only a class, a category or a rating in, and one is always a little out of reach. The final counts double."));
   p.Items.Add(RmItem.Flag("Curbs and barriers",()=>ProTrack.On,v=>ProTrack.On=v,"Red and white curbs and a barrier all the way round a professional race, from the Race Day expansion when you have it. Also for your own routes with closed roads, from the next race on."));
   p.Items.Add(RmItem.Flag("Spectators along the track",()=>ProTrack.Crowd,v=>ProTrack.Crowd=v,"People who live near the track walk over, stand behind the barriers and cheer when the cars pass."));}
 }
}
