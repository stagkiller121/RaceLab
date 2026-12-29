using System;
using System.Collections.Generic;
using UnityEngine;
namespace CitiesStreetRacing {
 // The garage's workbench (v20): the car being worked on and every line of the garage's screen - what it shows, what
 // left, right and the button do to it - so that the mouse, the keyboard and a controller all do the same thing. Plain
 // data and maths, no engine calls: VerifyGarage.cs drives it offline. GarageDesk.cs draws it.
 public enum BenchKind {Head,Note,Wheel,Slide,Pick,Colours,Part,Flip,Do,Kit,Text,Saved} // (v22) Kit: a choice with a price; Text: something written; Saved: a kept look or set-up
 public sealed class BenchRow {
  public BenchKind Kind;public string Label="",Hint;public Ic Icon;public float Min,Max=1f,Step=.05f,Def=float.NaN;public int Strip; // Strip: 1 a rainbow, 2 the colour's strength, 3 its brightness
  public int Page=-1,PageOf=-1; /* (v25: which eight of many choices are shown) */public Vector3[] Mix; /* Colours: the ones to choose from (null: the paints) */public string[] MixNames;
  public string[] Names;public RmPart Part;public Func<float> Get;public Action<float> Set;public Func<string> Shown;public Func<Color> Swatch;public Func<bool> When;public Action Act;
  public Func<string> Text,Tell;public Action<string> Write;public int Most=24;public Func<int,bool> Turn;public Func<int,int> Due;public Color[] Dots;public Func<int[]> Codes;public Func<int,bool> Can;public string Cant;public bool Arm,Gap; /* v23. Codes: what the choices of a part are (0-3 a plain one, below 0 one with a name, minus its number); Can: whether choice n may be taken here; Cant: why not */ // Gap: a space was just typed at its end; v22. Tell: a line that changes; Turn: what left and right do instead; Due: what choice n would still cost; Arm: the next press deletes it
  public bool Seen=true; // (worked out once a frame, before the screen is laid out)
  public bool Live{get{return Kind>BenchKind.Wheel; /* (the wheel is for the mouse: the lines under it do the same) */}}
  public int At{get{return Get==null?0:Mathf.RoundToInt(Get());}}
  public int Count{get{return Kind==BenchKind.Part?Codes().Length:Kind==BenchKind.Flip?2:Names!=null?Names.Length:(Mix??GarageBench.Swatches).Length;}}
  // Left and right. (A strip of all colours goes round; everything else stops at its ends.)
  public bool Nudge(int way){if(way!=0&&Turn!=null)return Turn(way);if(way!=0&&Kind==BenchKind.Text)return Letter(way);if(way==0||Set==null)return false;float was=Get();
   if(Kind==BenchKind.Slide){float v=Mathf.Round(was/Step)*Step;v=Math.Abs(v-was)>Step*.05f&&Math.Sign(v-was)==Math.Sign(way)?v:v+way*Step;v=Strip==1?(v>1f+Step*.5f?0f:v<-Step*.5f?1f:Mathf.Clamp01(v)):Mathf.Clamp(v,Min,Max);if(Math.Abs(v)<1e-4f)v=0f;Set(v);return v!=was;}
   int n=Count,k=Mathf.RoundToInt(was),to=Kind==BenchKind.Colours?k<0?way>0?0:n-1:(k+way+n)%n:Mathf.Clamp(k+way,0,n-1);if(Can!=null){to=k+way;while(to>=0&&to<n&&!Can(to))to+=way;if(to<0||to>=n)return false;}if(to==k)return false;Set(to);return true;}
  // Written without a keyboard: left and right change the last letter (before A: it goes), the button adds one.
  const string Signs="ABCDEFGHIJKLMNOPQRSTUVWXYZ0123456789-";
  bool Letter(int way){string s=Text()??"";if(s.Length==0){if(way<0)return false;Write("A");return true;}int k=Signs.IndexOf(char.ToUpperInvariant(s[s.Length-1])),to=k<0?0:k+way;s=s.Substring(0,s.Length-1);if(to>=Signs.Length)return false;Write(to<0?s:s+Signs[to]);return true;}
  // Enter, or A on a controller: the next choice, round to the first again; a slider back to where it was made.
  public bool Push(){if(Kind==BenchKind.Text&&Act==null){string s=Text()??"";Write(s.Length<Most?s+"A":"");return true;}if(Kind==BenchKind.Do||Act!=null){if(Act!=null)Act();return true;}if(Set==null)return false;if(Kind==BenchKind.Slide){if(float.IsNaN(Def)||Get()==Def)return false;Set(Def);return true;}int k=At,c=Count,q=(Math.Max(-1,k)+1)%c;if(Can!=null){for(int i=0;i<c&&!Can(q);i++)q=(q+1)%c;if(q==k||!Can(q))return false;}Set(q);return true;}
 }
 public sealed partial class GarageBench { // (v22: the rest of its lines: GaragePages.cs)
  public RmGarage Shop;public RmBuild Draft=new RmBuild();public bool NoPaint,NoGlow; // NoPaint: the model's picture has nowhere for a colour to go; NoGlow: underglow is off for everybody
  public int Edits; // goes up with every change, so what is worked out from the draft is worked out again
  public readonly BenchRow[][] Tabs; // paint, parts, set-up; wrap, body, saved
  // hue, strength, brightness
  public static readonly Vector3[] Swatches={new Vector3(0f,0f,.95f),new Vector3(.6f,.05f,.68f),new Vector3(.6f,.12f,.26f),new Vector3(0f,0f,.05f),new Vector3(0f,.93f,.8f),new Vector3(.98f,.9f,.4f),new Vector3(.045f,.95f,1f),new Vector3(.125f,.95f,1f),
   new Vector3(.22f,.85f,.85f),new Vector3(.36f,.85f,.55f),new Vector3(.49f,.9f,.65f),new Vector3(.56f,.8f,.95f),new Vector3(.63f,.92f,.75f),new Vector3(.65f,.9f,.3f),new Vector3(.76f,.8f,.65f),new Vector3(.92f,.7f,.95f)};
  // The nitro's (user: "Different nitro colours for racers"): hue, strength.
  public static readonly Vector3[] Flames={new Vector3(.6f,.6f,1f),new Vector3(0f,.85f,1f),new Vector3(.36f,.75f,1f),new Vector3(.77f,.7f,1f),new Vector3(.13f,.8f,1f),new Vector3(.9f,.55f,1f),new Vector3(.6f,.03f,1f),new Vector3(.065f,.85f,1f),new Vector3(.5f,.7f,1f)};
  public static readonly string[] FlameNames={"Blue","Red","Green","Purple","Gold","Pink","White","Orange","Cyan"};
  public int FlameAt{get{if(Draft.Flame!=1)return -1;for(int i=0;i<Flames.Length;i++)if(Math.Abs(Flames[i].x-Draft.FlameHue)<.006f&&Math.Abs(Flames[i].y-Draft.FlameSat)<.006f)return i;return -1;}}
  public static Color Of(Vector3 s){return Color.HSVToRGB(s.x,s.y,s.z);}
  public GarageBench(RmGarage shop){Shop=shop;Tabs=new BenchRow[6][];Tabs[0]=Paint();Tabs[1]=Parts();Tabs[2]=SetUp();More();}
  public void Take(string model){Draft=Shop.For(model);NoPaint=false;Answer="";Edits++;}
  public int Swatch{get{if(!Draft.Painted)return -1;for(int i=0;i<Swatches.Length;i++){Vector3 s=Swatches[i];if(Math.Abs(s.x-Draft.Hue)<.006f&&Math.Abs(s.y-Draft.Sat)<.006f&&Math.Abs(s.z-Draft.Val)<.006f)return i;}return -1;}}
  // What is still to pay to have part p at level n, with nothing else changed.
  public int Price(RmPart p,int n){int sum=0;if(!Shop.Free)for(int k=Draft.Own[(int)p]+1;k<=n;k++)sum+=Shop.Price(p,k);return sum;}
  public int Cost{get{return Shop.Cost(Draft);}}
  public bool Changed{get{return !Same(Draft,Shop.For(Draft.Model));}}
  static bool Same(RmBuild a,RmBuild b){if(!SameMore(a,b))return false;for(int i=0;i<RmBuild.Parts;i++)if(a.Fit[i]!=b.Fit[i]||a.Named[i]!=b.Named[i])return false;return a.Gear==b.Gear&&a.Balance==b.Balance&&a.Bias==b.Bias&&a.Ride==b.Ride&&a.Painted==b.Painted&&a.Hue==b.Hue&&a.Sat==b.Sat&&a.Val==b.Val&&a.Finish==b.Finish&&a.Hue2==b.Hue2&&a.Glow==b.Glow&&a.GlowHue==b.GlowHue&&a.Smoke==b.Smoke&&a.SmokeHue==b.SmokeHue&&a.Flame==b.Flame&&a.FlameHue==b.FlameHue&&a.FlameSat==b.FlameSat;}
  public void Undo(){bool no=NoPaint;string say=Answer;Take(Draft.Model);NoPaint=no;Answer=say;}
  // Paid for and bolted on. False: not enough money, and nothing changes.
  public bool Buy(){if(!Shop.Keep(Draft))return false;Undo();return true;}
  // Out of the door: colours and set-up stay on the car, parts not paid for go back on the shelf (true: there were some).
  public bool Leave(){bool back=Cost>0;Shop.Leave(Draft);Undo();return back;}

  // ---- the lines ----
  public Func<float> Light;public Action<float> Lit; // the lamps over the car (v26)
  BenchRow Head(string t,Ic i,Func<bool> when=null){return new BenchRow{Kind=BenchKind.Head,Label=t,Icon=i,When=when};}
  static BenchRow Note(string t,Func<bool> when=null){return new BenchRow{Kind=BenchKind.Note,Label=t,When=when};}
  BenchRow Slide(string t,Func<float> get,Action<float> set,float lo,float hi,float step,float def,Func<string> shown,string hint=null,Func<bool> when=null){return new BenchRow{Kind=BenchKind.Slide,Label=t,Hint=hint,Get=get,Set=v=>{set(v);Edits++;},Min=lo,Max=hi,Step=step,Def=def,Shown=shown,When=when};}
  BenchRow Hue(string t,Func<float> get,Action<float> set,Func<Color> swatch,Func<bool> when){return new BenchRow{Kind=BenchKind.Slide,Label=t,Get=get,Set=v=>{set(v);Edits++;},Step=.02f,Strip=1,Swatch=swatch,When=when};}
  BenchRow Pick(string t,string[] names,Func<int> get,Action<int> set,string hint=null,Func<bool> when=null){return new BenchRow{Kind=BenchKind.Pick,Label=t,Names=names,Hint=hint,Get=()=>get(),Set=v=>{set(Mathf.RoundToInt(v));Edits++;},When=when};}
  static string Per(float v){return Mathf.RoundToInt(v*100f)+"%";}
  BenchRow[] Paint(){Func<bool> can=()=>!NoPaint,pearl=()=>!NoPaint&&Draft.Finish==RmFinish.Pearl;BenchRow strong=new BenchRow{Kind=BenchKind.Slide,Label="Strength",Strip=2,When=can,Get=()=>Draft.Sat,Set=v=>{Draft.Sat=v;Draft.Painted=true;Edits++;},Shown=()=>Per(Draft.Sat)},bright=new BenchRow{Kind=BenchKind.Slide,Label="Brightness",Strip=3,Min=.03f,When=can,Get=()=>Draft.Val,Set=v=>{Draft.Val=v;Draft.Painted=true;Edits++;},Shown=()=>Per(Draft.Val)};
   return new[]{Head("Paint",Ic.Paint,can),
    Pick("Colour",new[]{"As it comes","My own"},()=>Draft.Painted?1:0,v=>Draft.Painted=v==1,null,can),
    new BenchRow{Kind=BenchKind.Colours,Label="Ready-mixed",When=can,Get=()=>Swatch,Set=v=>{int k=Mathf.Clamp(Mathf.RoundToInt(v),0,Swatches.Length-1);Vector3 s=Swatches[k];Draft.Painted=true;Draft.Hue=s.x;Draft.Sat=s.y;Draft.Val=s.z;Edits++;}},
    new BenchRow{Kind=BenchKind.Wheel,Label="Any colour",When=can,Get=()=>0f},
    Hue("Mix your own",()=>Draft.Hue,v=>{Draft.Hue=v;Draft.Painted=true;if(Draft.Sat<.05f)Draft.Sat=.85f;if(Draft.Val<.15f)Draft.Val=.8f;},()=>Color.HSVToRGB(Draft.Hue,Draft.Sat,Draft.Val),can),strong,bright,
    new BenchRow{Kind=BenchKind.Slide,Label="Light in here",Min=.6f,Max=1.6f,Step=.05f,Def=1f,When=()=>Light!=null,Hint="How bright the garage, the car shops and your own hall are. The paint stays the same.",Get=()=>Light!=null?Light():1f,Set=v=>{if(Lit!=null)Lit(v);},Shown=()=>Mathf.RoundToInt((Light!=null?Light():1f)*100f)+"%"},
    Pick("Finish",new[]{"Factory","Pearl","Metal flake","Chrome","Matte"},()=>Draft.Finish==RmFinish.Pearl?1:Draft.Finish==RmFinish.Flake?2:Draft.Finish==RmFinish.Chrome?3:Draft.Finish==RmFinish.Matte?4:0,v=>Draft.Finish=v==1?RmFinish.Pearl:v==2?RmFinish.Flake:v==3?RmFinish.Chrome:v==4?RmFinish.Matte:RmFinish.Factory,"Pearl runs into a second color as the car turns. Metal flake sparkles in the sun. Chrome mirrors the city. Matte mirrors nothing; for a dull surface as well, use a matte wrap.",can),
    Hue("Second colour",()=>Draft.Hue2,v=>Draft.Hue2=v,()=>Color.HSVToRGB(Draft.Hue2,Mathf.Max(.55f,Draft.Sat),Mathf.Max(.35f,Draft.Val)),pearl),
    Head("Underglow",Ic.Bolt),Note("Neon underglow is switched off in the RaceLab panel, so it won't show.",()=>NoGlow),
    Pick("Light under the car",new[]{"Like the paint","My own","None"},()=>Draft.Glow,v=>Draft.Glow=v),
    Hue("Its colour",()=>Draft.GlowHue,v=>Draft.GlowHue=v,()=>Color.HSVToRGB(Draft.GlowHue,.92f,1f),()=>Draft.Glow==1),
    Head("Tyre smoke",Ic.Tyre),
    Pick("Smoke from the tyres",new[]{"White","Coloured"},()=>Draft.Smoke,v=>Draft.Smoke=v),
    Hue("Its colour",()=>Draft.SmokeHue,v=>Draft.SmokeHue=v,()=>Color.HSVToRGB(Draft.SmokeHue,.55f,.95f),()=>Draft.Smoke==1),
    Head("Nitro colour",Ic.Bolt),
    Pick("Flame when you use nitro",new[]{"As it comes","My own"},()=>Draft.Flame,v=>Draft.Flame=v),
    new BenchRow{Kind=BenchKind.Colours,Label="Ready nitro colours",Mix=Flames,MixNames=FlameNames,Get=()=>FlameAt,Set=v=>{Vector3 s=Flames[Mathf.Clamp(Mathf.RoundToInt(v),0,Flames.Length-1)];Draft.Flame=1;Draft.FlameHue=s.x;Draft.FlameSat=s.y;Edits++;}},
    Hue("Or any other",()=>Draft.FlameHue,v=>{Draft.FlameHue=v;Draft.FlameSat=Mathf.Max(.6f,Draft.FlameSat);},()=>Draft.FlameColour(),()=>Draft.Flame==1),
    Head("All of it",Ic.Star),
    new BenchRow{Kind=BenchKind.Do,Label="Lights, smoke and nitro in the paint's colour",Icon=Ic.Paint,Hint="Takes the colour you mixed above.",When=can,Act=()=>{Draft.Glow=Draft.Smoke=Draft.Flame=1;Draft.GlowHue=Draft.SmokeHue=Draft.FlameHue=Draft.Hue;Draft.FlameSat=Mathf.Clamp(Draft.Sat,.03f,.85f);Edits++;}},
    new BenchRow{Kind=BenchKind.Do,Label="Lights, smoke and nitro against the paint",Icon=Ic.Flip,When=can,Act=()=>{float h=(Draft.Hue+.5f)%1f;Draft.Glow=Draft.Smoke=Draft.Flame=1;Draft.GlowHue=Draft.SmokeHue=Draft.FlameHue=h;Draft.FlameSat=.7f;Edits++;}},
    new BenchRow{Kind=BenchKind.Do,Label="Back to how the car comes",Icon=Ic.Refresh,Act=()=>{RmBuild n=new RmBuild();Draft.Painted=false;Draft.Hue=n.Hue;Draft.Sat=n.Sat;Draft.Val=n.Val;Draft.Hue2=n.Hue2;Draft.Finish=n.Finish;Draft.Glow=Draft.Smoke=Draft.Flame=0;PlainLights();Edits++;}}};}
  internal static readonly Ic[] PartIcons={Ic.Gauge,Ic.Bolt,Ic.Gear,Ic.Tyre,Ic.Stop,Ic.Wheel,Ic.Star,Ic.Lock,Ic.Live,Ic.Chart,Ic.Tyre};
  // v23 (user: "you can only install and replace your existing upgrades at home, but for newer parts, you have to go to an autoshop"):
  // what this garage may do. Sells parts: none does any more, the shops' own list does (DealerParts.cs; the tests still try it). Sells kits: tyres and body parts, in a shop's workshop. MayFit: what they have may be taken off and put on.
  public bool SellsParts=true,SellsKits=true,MayFit=true;
  readonly int[][] codes=new int[RmBuild.Parts][];int codesFor=-1;bool codesFree;
  public int[] Codes(RmPart p){if(codesFor!=Edits||codesFree!=Shop.Free||codes[0]==null){codesFor=Edits;codesFree=Shop.Free;for(int i=0;i<RmBuild.Parts;i++){List<int> l=new List<int>{0};for(int n=1;n<=RmBuild.Most;n++)if(SellsParts||Shop.Free||n<=Draft.Own[i])l.Add(n);foreach(RmUpgrade u in RmStock.All)if((int)u.Slot==i&&(Shop.Free||Draft.HasUp(u.Id)))l.Add(-u.Id);foreach(RmUpgrade u in RmStock.Rare)if((int)u.Slot==i&&(Shop.Free||Draft.HasUp(u.Id)))l.Add(-u.Id);codes[i]=l.ToArray();}}return codes[(int)p];}
  int CodeAt(int k){int up=Draft.Up((RmPart)k,Shop.Free);return Math.Max(0,Array.IndexOf(Codes((RmPart)k),up>0?-up:Draft.Fit[k]));}
  void Put(int k,int at){int[] c=Codes((RmPart)k);int v=c[Mathf.Clamp(at,0,c.Length-1)];if(v<0)Draft.Named[k]=-v;else{Draft.Named[k]=0;Draft.Fit[k]=v;}Edits++;}
  // What isn't theirs comes off again where it can't be bought. True: there was something.
  bool Unsold(){if(Shop.Free)return false;bool any=false;if(!SellsParts)for(int i=0;i<RmBuild.Parts;i++){int up=Draft.Up((RmPart)i,false),fit=Math.Min(Draft.Fit[i],Draft.Own[i]);any|=up!=Draft.Named[i]||fit!=Draft.Fit[i];Draft.Named[i]=up;Draft.Fit[i]=fit;}
   if(!SellsKits){RmTyre t=Draft.On(false);any|=t!=Draft.Tyre;Draft.Tyre=t;for(int i=0;i<RmLook.Kits;i++){int k=Draft.Kit(i,false);any|=k!=Draft.Kit(i,true);Draft.Look[(Lk)(RmLook.KitFrom+i)]=k;}int sp=Draft.Spin(false);any|=sp!=Draft.Spin(true);Draft.Look[Lk.Spin]=sp;}if(any)Edits++;return any;}
  string Rule(){return Shop.Free?"":!MayFit&&!SellsKits?"Parts are changed at home, at a Race garage, or in the garage window of the city. New ones are sold at the car shops.":!MayFit?"New performance parts are on the shop's list Upgrades. The ones you have are changed at home or at a Race garage. Tyres are sold here.":SellsParts?"":"What you have for this car is changed here. New parts are sold at the car shops, and every shop has other ones.";}
  BenchRow[] Parts(){List<BenchRow> l=new List<BenchRow>{Note("",null,Rule)};for(int i=0;i<RmBuild.Parts;i++){int k=i;l.Add(new BenchRow{Kind=BenchKind.Part,Part=(RmPart)k,Label=RmTune.Names[k],Hint=RmTune.How[k],Icon=PartIcons[k],Names=RmTune.Levels,Codes=()=>Codes((RmPart)k),Can=n=>MayFit||Shop.Free,Cant="Parts are changed at home or at a Race garage",Get=()=>CodeAt(k),Set=v=>Put(k,Mathf.RoundToInt(v))});}
   l.Add(new BenchRow{Kind=BenchKind.Do,Label="Take every part off",Icon=Ic.Minus,When=()=>MayFit||Shop.Free,Act=()=>{for(int i=0;i<RmBuild.Parts;i++)Draft.Fit[i]=Draft.Named[i]=0;Draft.Tyre=RmTyre.Road;Edits++;}});
   l.Add(new BenchRow{Kind=BenchKind.Flip,Label="Everything free",Hint="Parts and cars cost nothing, and every car is yours to try. Your money and what you bought are kept for when it is switched off again.",Get=()=>Shop.Free?1f:0f,Set=v=>{Shop.Free=v>.5f;Edits++;Unsold();}});return l.ToArray();}
  static string Ends(float v,string lo,string mid,string hi){int p=Mathf.RoundToInt(Math.Abs(v)*100f);return p==0?mid:p+"% "+(v<0f?lo:hi);}
  BenchRow[] SetUp(){return new[]{Note("The set-up costs nothing. Each end gives something and takes something: the figures above show what."),
    Slide("Gearing",()=>Draft.Gear,v=>Draft.Gear=v,-1f,1f,.1f,0f,()=>Ends(Draft.Gear,"longer","as it comes","shorter"),"Longer gears for more top speed, shorter ones for a quicker getaway."),
    Slide("Balance",()=>Draft.Balance,v=>Draft.Balance=v,-1f,1f,.1f,0f,()=>Ends(Draft.Balance,"planted","as it comes","loose"),"Planted: the tail stays in line. Loose: it steps out sooner and slides further, for drifting."),
    Slide("Brake balance",()=>Draft.Bias,v=>Draft.Bias=v,-1f,1f,.1f,0f,()=>Ends(Draft.Bias,"to the rear","as it comes","to the front"),"To the rear turns the car in under braking; to the front stops it shorter and straighter."),
    Slide("Suspension",()=>Draft.Ride,v=>Draft.Ride=v,-1f,1f,.1f,0f,()=>Ends(Draft.Ride,"softer","as it comes","stiffer"),"Soft takes bumps, kerbs and landings; stiff answers the wheel quicker and grips better on smooth roads."),
    new BenchRow{Kind=BenchKind.Do,Label="Set-up back to the middle",Icon=Ic.Refresh,Act=()=>{Draft.Gear=Draft.Balance=Draft.Bias=Draft.Ride=Draft.Height=Draft.Damp=Draft.Lock=Draft.Wing=Draft.Press=0f;Answer="";Edits++;}}};}
  // The next line that can be used, from `from` on, `way` along (it stops at the ends).
  public static int Next(BenchRow[] rows,int from,int way){for(int i=from+way;i>=0&&i<rows.Length;i+=way)if(rows[i].Live&&rows[i].Seen)return i;return from>=0&&from<rows.Length&&rows[from].Live&&rows[from].Seen?from:way>0?-1:Next(rows,-1,1);}

  // ---- small sums the garage needs ----
  // How round a pearl car is seen: 0 from the front or the back, 1 from the side. (at, eye: places; f: the way it points)
  public static float Flip(Vector3 at,Vector3 f,Vector3 eye){Vector3 d=eye-at;float m=d.magnitude*f.magnitude;return m>1e-4f&&RmMath.Ok(m)?1f-Math.Abs((d.x*f.x+d.y*f.y+d.z*f.z)/m):0f;}
  // How much of a model takes a colour (0-1): its _ACIMap, green is 1 - the colour's share.
  public static float Share(Color32[] aci){if(aci==null||aci.Length==0)return 1f;double s=0;foreach(Color32 c in aci)s+=255-c.g;return (float)(s/255.0/aci.Length);}
  public static readonly string[] Classes={"D","C","B","A","S"};static readonly int[] From={340,480,600,740};
  public static string Class(int rating){int k=0;while(k<From.Length&&rating>=From[k])k++;return Classes[k];}
  // A distance as it is said: 840 m, 12.4 km.
  public static string Way(float m){return m<1000f?Mathf.RoundToInt(Mathf.Max(0f,m))+" m":(m/1000f).ToString(m<100000f?"0.0":"0",System.Globalization.CultureInfo.InvariantCulture)+" km";}
  public static string Money(int n){return "$"+n.ToString("#,0",System.Globalization.CultureInfo.InvariantCulture);}
  // The neon of the garage buildings: the car's paint, never too dark to be a light (a black or grey car: the garage's own orange).
  public static Color Neon(Color paint){float h,s,v;Color.RGBToHSV(paint,out h,out s,out v);if(v<.12f||s<.12f&&v<.7f)return new Color(1f,.43f,.13f,1f);Color c=Color.HSVToRGB(h,s,Mathf.Max(v,.85f));c.a=1f;return c;}
  // Where the car goes in the picture, -1 (left) to 1, so that it stands in the room a window leaves free.
  public static float Aside(float x0,float x1,float w){if(w<1f)return 0f;x0=Mathf.Clamp(x0,0f,w);x1=Mathf.Clamp(x1,0f,w);if(x1-x0>w*.8f)return 0f;return x0+x1<w?x1/w:x0/w-1f;}
 }
 // A key or a stick held down: once at once, then after a moment again and again, faster.
 public sealed class KeyRepeat {int way;float wait;int times;
  public int Tick(int now,float dt){if(now!=way){way=now;wait=.38f;times=0;return now;}if(now==0)return 0;wait-=dt;if(wait>0f)return 0;times++;wait=times>8?.035f:.09f;return now;}
  public void Hold(int now){way=now;wait=1e9f;times=0;} // (already down when the screen opened: it has to be let go first)
 }
 // "My garage build" in a Race maker race ("You race too"): the player's car carries the parts, set-up and paint it has in
 // the garage instead of rolled numbers and the league's tuning. The city's racing engine asks on the simulation's thread:
 // it gets a copy of the garage that is never changed again, only replaced.
 public static class GarageDrive {
  public static volatile bool On,Painted;static volatile RmGarage kept;
  internal static void Publish(RmGarage g){kept=g.Copy();}
  // Null: not the player's car, or raced some other way. (Parts not paid for are already off it: use it as `free`.)
  internal static RmBuild For(ushort car,string model){RmBuild own=CimAuto.Build(car,model);if(own!=null)return own; /* (v25: the citizen's own car, which they race themselves) */if(!On||car==0||PlayerDrive.Car!=car)return null;RmGarage g=kept;return g==null?new RmBuild{Model=model}:g.For(model);}
  // (its name from the game's own list: a prefab's `name` is the engine's, and must not be asked for on this thread)
  internal static RmBuild For(ushort car,VehicleInfo v){return car==0||(!On||PlayerDrive.Car!=car)&&CimAuto.Car!=car||(object)v==null||v.m_prefabDataIndex<0?null:For(car,PrefabCollection<VehicleInfo>.PrefabName((uint)v.m_prefabDataIndex));}
  internal static void Tank(DriverState d,RmBuild b){if(d==null||b==null)return;float k=RmTune.NitroTank(b,true);d.NitroCapacity*=k;d.NitroTank*=k;}
  internal static void Dress(ushort car,VehicleInfo v){RmBuild b=For(car,v);Painted=b!=null&&(b.Painted||b.Look.At(Lk.Wrap)==1);if(b!=null)CarSkin.Wearing(car,b,b.Paint(Street.Paint[car],0f));if(!Painted)return; /* (else the paint it has is its crew's: Street.PaintColor) */Street.Paint[car]=b.Paint(Color.white,0f);Street.PaintOn[car]=true;}
 }
}
