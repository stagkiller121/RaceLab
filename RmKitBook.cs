using System;
using System.Collections.Generic;
using UnityEngine;
namespace CitiesStreetRacing {
 // v25 (user: "Add 100 of each kind of car body parts ... including the bumpers. Also make it possible to adjust the position of each
 // part, since each vehicle probably won't be positioned correctly"): the catalogue. Eleven kinds, a hundred of each: first those of
 // v22 under their old numbers, then families x sizes x details, each with a shape of its own (RmShapes.cs), a name, a price and what
 // it does. No engine calls.
 public static class RmKitBook {
  public const int Kinds=11,Many=100,Wing=0,Hood=1,Lip=2,Sides=3,Roof=4,Wheels=5,Pipes=6,Nose=7,Tail=8,Arches=9,Under=10;
  public static readonly string[] KindNames={"Wing","Hood","Front lip","Sides","Roof","Wheels","Exhaust pipes","Front bumper","Rear bumper","Fenders","Rear diffuser"};
  public static readonly string[] How={"Presses the tail down at speed: more grip in fast bends, a little less top speed.","The scoop and the blower add a little pull.","Presses the nose down at speed.","A little more grip at speed.","Mostly looks. A light bar helps you see at night.","Lighter rims pull away a little better. Steel ones are heavier.","Sound only: deeper and louder.","Mostly looks. Race bumpers press the nose down a little; heavy ones weigh a little more.","Mostly looks. Race bumpers press the tail down a little; heavy ones weigh a little more.","Wider over the wheels. Mostly looks.","Presses the tail down at speed, and costs no top speed."};
  // ---- v22's, as they were ----
  static readonly string[][] oldNames={new[]{"None","GT wing","Twin wing","Duck tail","Lip","Drag wing","Roof spoiler"},new[]{"None","Scoop","Blower","Louvers"},new[]{"None","Splitter","With canards"},new[]{"None","Skirts","With winglets"},new[]{"None","Roof scoop","Light bar","Rack and box","Surfboard"},new[]{"Its own","Five spokes","Ten spokes","Mesh","Turbofan","Steel","Star"},new[]{"Its own","One","Two","Four","Side pipes"},new[]{"Its own"},new[]{"Its own"},new[]{"Its own"},new[]{"None"}};
  static readonly int[][] oldCost={new[]{0,2400,2900,900,400,3600,700},new[]{0,700,3200,500},new[]{0,800,1400},new[]{0,600,1000},new[]{0,500,900,450,250},new[]{0,1200,1500,2000,2600,600,1800},new[]{0,300,500,900,1100},new[]{0},new[]{0},new[]{0},new[]{0}};
  static float[] D(float down,float top,float pull,float weight){return new[]{down,top,pull,weight};}static readonly float[] none={0f,1f,1f,1f};
  static readonly float[][][] oldDo={new[]{none,D(.05f,.99f,1f,1f),D(.06f,.985f,1f,1f),D(.02f,.998f,1f,1f),D(.01f,1f,1f,1f),D(.08f,.975f,1f,1f),D(.02f,.998f,1f,1f)},new[]{none,D(0f,1f,1.005f,1f),D(0f,1f,1.02f,1.01f),D(.005f,1f,1f,1f)},new[]{none,D(.015f,1f,1f,1f),D(.025f,.996f,1f,1f)},new[]{none,D(.005f,1f,1f,1f),D(.01f,1f,1f,1f)},
   new[]{none,D(0f,.999f,1f,1f),D(0f,.996f,1f,1f),D(0f,.985f,1f,1f),D(0f,.985f,1f,1f)},new[]{none,D(0f,1f,1f,.995f),D(0f,1f,1f,.995f),D(0f,1f,1f,.995f),D(0f,1f,1f,.995f),D(0f,1f,1f,1.005f),D(0f,1f,1f,.995f)},new[]{none,none,none,none,none},new[]{none},new[]{none},new[]{none},new[]{none}};
  // ---- the new ones: families, sizes, details ----
  static readonly string[] five={"Slim","Short","Standard","Long","Huge"},bump={"Slim","Low","Standard","Deep","Wide"},plain4={"","ribbed","with fins","with a bright edge"};
  public static readonly string[][] Families={
   new[]{"GT wing","swan-neck wing","twin wing","drag wing","roof spoiler","duck tail","lip spoiler","triple wing"},
   new[]{"scoop","twin scoops","cowl","power bulge","louvers","vents","blower"},
   new[]{"splitter","lip","chin spoiler","dive planes","rod splitter"},
   new[]{"skirts","blades","steps","winged skirts","finned skirts"},
   new[]{"roof scoop","light bar","roof rack","roof box","shark fin","vortex fins"},
   new[]{"straight spokes","twisted spokes","split spokes","mesh","dish","star"},
   new[]{"round","oval","square","slash-cut","double-wall","burnt blue"},
   new[]{"street bumper","race bumper","rally bumper","boxy bumper","bull bar"},
   new[]{"street bumper","race bumper","rally bumper","boxy bumper","tube bumper"},
   new[]{"round flares","boxy flares","rally flares","vented flares","wide-body flares"},
   new[]{"flat diffuser","curved diffuser","stepped diffuser","tunnel diffuser","race diffuser"}};
  static readonly string[][] sizes={new[]{"Low","Mid","Tall"},new[]{"Small","Medium","Large","Long","Wide"},five,five,new[]{"Small","Medium","Large","Long"},new[]{"4","5","7","9"},new[]{"Slim","Standard","Fat","Huge"},bump,bump,five,five};
  static readonly string[][] details={new[]{"small plates","tall plates","swept","with a Gurney flap"},new[]{"","ribbed","framed"},new[]{"","with fences","with a raised edge","with a keel"},new[]{"","with winglets","with vents","with a bright strip"},new[]{"","ribbed","low","framed"},new[]{"flat","deep","stepped lip","center lock"},new[]{"one","a pair","a center pair","four"},new[]{"","with a grille","with side vents","with fog lamps"},new[]{"","with a grille","with side vents","with a brake light"},new[]{"","with bolts","with a lip","stepped"},new[]{"","with end plates","with a rain light","with a bright edge"}};
  static readonly string[] tailDetail={"smooth","split","with a blade","notched"};
  // ---- v26: a hundred more, on top of the hundred of each kind ---- numbers 101 and up: designs, each in two sizes (RmShapesNew.cs)
  static readonly string[][] more={new[]{"arched GT wing","tail-mounted wing","split wing","box wing","hoop wing","whale tail","finned lip"},new[]{"ram scoop","NACA ducts","shaker scoop","heat extractor","twin bulges","center ridge","velocity stacks"},new string[0],new[]{"running boards","scalloped skirts","triple-vane skirts","gilled skirts","race floor","side pods"},
   new[]{"wide roof scoop","twin roof scoops","ram-air tower","periscope scoop","finned roof scoop","triple roof scoop"},new[]{"Y-spokes","wire lace","turbine","petals","hexagon","twin ring","aero disc","blades","rally steel"},new[]{"hexagonal","stacked","cannon","half-moon","triple"},new[]{"wide-mouth bumper","winged bumper","ribbed bumper","armored bumper","ducted bumper"},new[]{"vented bumper","winged bumper","ribbed bumper","armored bumper","ducted bumper"},new string[0],new string[0]};
  static readonly string[][] moreSize={new[]{"Low","Tall"},new[]{"Small","Large"},five,new[]{"Slim","Deep"},new[]{"Small","Large"},new[]{"Flat","Deep"},new[]{"Slim","Fat"},new[]{"Low","Deep"},new[]{"Low","Deep"},five,five};
  static readonly int[][] moreCost={new[]{2700,3100,2800,3300,1900,950,650},new[]{950,750,1400,850,800,500,3400},new int[0],new[]{520,680,900,760,1150,1050},new[]{620,700,820,900,780,860},new[]{1500,1900,2100,1650,1700,1800,1350,1950,900},new[]{420,520,640,480,700},new[]{1300,1800,1200,1700,1600},new[]{1250,1700,1150,1600,1500},new int[0],new int[0]};
  public static int Most(int kind){return kind<0||kind>=Kinds?0:Many+more[kind].Length*2;}
  // Is it one of those, which design, and which of its two sizes.
  public static bool New(int kind,int n,out int design,out int size){design=size=0;if(n<=Many||n>Most(kind))return false;int k=n-Many-1,f=more[kind].Length;design=k%f;size=k/f;return true;}
  public static int Old(int kind){return oldNames[kind].Length-1;}
  // Which family, size and detail number n of a kind is. False: one of v22's, or none.
  public static bool Is(int kind,int n,out int fam,out int size,out int detail){fam=size=detail=0;int k=n-Old(kind)-1;if(kind<0||kind>=Kinds||k<0||n>Many)return false;int f=Families[kind].Length;fam=k%f;k/=f;detail=k%details[kind].Length;size=k/details[kind].Length;return size<sizes[kind].Length;}
  public static int Family(int kind,int n){int f,s,d;return Is(kind,n,out f,out s,out d)?f:kind>=0&&kind<Kinds&&New(kind,n,out f,out s)?Families[kind].Length+f:-1;}
  // The first of a family, and the next of the same family after n (0: there is none).
  public static int First(int kind,int fam){return Old(kind)+1+fam;}
  public static string Name(int kind,int n){int f,s,d;if(New(kind,n,out f,out s))return moreSize[kind][s]+" "+more[kind][f]+(kind==Pipes?" tips":"");if(!Is(kind,n,out f,out s,out d))return n>=0&&n<oldNames[kind].Length?oldNames[kind][n]:oldNames[kind][0];string fam=Families[kind][f],size=sizes[kind][s],det=(kind==Wing&&(f==5||f==6)?tailDetail:details[kind])[d];
   if(kind==Wheels)return (f==4?new[]{"Plain","Holed","Finned","Slotted"}[s]+" dish":f==3?new[]{"Coarse","Open","Fine","Dense"}[s]+" mesh":(f==5?new[]{"5","6","7","8"}[s]+"-point star":size+" "+fam))+", "+det;if(kind==Pipes)return size+" "+fam+" tips, "+det;return size+" "+fam+(det.Length>0?", "+det:"");}
  public static int Price(int kind,int n){if(kind<0||kind>=Kinds||n<1||n>Most(kind))return 0;int f,s,d;if(New(kind,n,out f,out s))return (int)Math.Round(moreCost[kind][f]*(1f+.18f*s)/10f)*10;if(!Is(kind,n,out f,out s,out d))return oldCost[kind][n];int[][] b={new[]{2300,2600,2900,3400,700,850,400,3700},new[]{650,900,850,550,480,600,3000},new[]{780,420,560,900,1150},new[]{580,640,700,950,880},new[]{480,850,420,520,160,220},new[]{1200,1450,1550,1900,1100,1750},new[]{300,340,360,420,480,560},new[]{1100,1900,1500,950,1300},new[]{1000,1800,1350,900,1200},new[]{1200,1300,1450,1700,2600},new[]{600,850,950,1250,1700}};
   float k=(1f+.14f*(s-(sizes[kind].Length-1)*.4f))*(kind==Pipes?new[]{.8f,1f,1.05f,1.7f}[d]:1f+.08f*d);return Math.Max(50,(int)Math.Round(b[kind][f]*k/10f)*10);}
  // What it does: pressed down, top speed, pull, weight (as KitDo of v22).
  public static float[] Do(int kind,int n){if(kind<0||kind>=Kinds||n<1||n>Most(kind))return none;int f,s,d;if(New(kind,n,out f,out s)){float g=s;switch(kind){
     case Wing:{float w=new[]{.052f,.075f,.05f,.066f,.03f,.022f,.012f}[f]*(.9f+.25f*g);return D(w,1f-w*.24f,1f,f==3?1.002f:1f);}
     case Hood:return f==6?D(0f,1f,1.014f+.005f*g,1.006f):f==0||f==2?D(0f,1f,1.005f+.002f*g,1f):f==3||f==1?D(.004f+.002f*g,1f,1f,1f):D(0f,1f,1.001f,1f);
     case Sides:return D(new[]{.001f,.005f,.009f,.006f,.011f,.007f}[f]*(.9f+.2f*g),1f,1f,1f);
     case Roof:return D(0f,.999f,1.001f+.001f*g,1f);
     case Wheels:return D(0f,f==6?1.001f:1f,1f,f==8?1.003f:.997f-.001f*g);
     case Nose:case Tail:return D(f==1?.01f+.002f*g:f==4||f==0?.004f:0f,f==3?.997f:1f,1f,f==3?1.007f:f==1?.997f:1f);}return none;}if(!Is(kind,n,out f,out s,out d))return oldDo[kind][n];float z=s/(float)(sizes[kind].Length-1);switch(kind){
    case Wing:{float w=new[]{.05f,.05f,.06f,.07f,.02f,.018f,.008f,.068f}[f]*(.8f+.35f*z)+(d==3?.004f:0f);return D(w,1f-w*(d==2?.2f:.26f),1f,f==7||f==3?1.002f:1f);}
    case Hood:return f==6?D(0f,1f,1.012f+.008f*z,1.01f):f<3?D(0f,1f,1.003f+.004f*z,1f):f==3?D(0f,1f,1.001f,1f):D(.003f+.003f*z,1f,1f,1f);
    case Lip:{float w=new[]{.014f,.007f,.012f,.018f,.02f}[f]*(.7f+.6f*z);return D(w,1f-w*.12f,1f,1f);}
    case Sides:return D(new[]{.005f,.006f,.002f,.009f,.008f}[f]*(.8f+.4f*z),1f,1f,1f);
    case Roof:return D(f==5?.004f:0f,new[]{.999f,.996f,.99f,.987f,1f,1f}[f],1f,f==3?1.004f:1f);
    case Wheels:return D(0f,1f,1f,f==4?.998f:.997f-.003f*z);
    case Nose:case Tail:return D(f==1?.008f+.004f*z:0f,f==4?.997f:1f,1f,f==4?1.006f:f==2?1.003f:f==1?.997f:1f);
    case Arches:return D(0f,1f-.0015f*z,1f,1.001f);
    case Under:{float w=new[]{.008f,.011f,.012f,.017f,.022f}[f]*(.8f+.4f*z);return D(w,1f,1f,1f);}}return none;}
  // ---- what else has to know what a part is ----
  public static bool OnRoof(int wing){return wing==6||Family(Wing,wing)==4;} // (a new one: see RmFitter, any wing goes on the roof of a car without a trunk lid)
  public static bool Low(int wing){int f=Family(Wing,wing);return wing==3||wing==4||f==5||f==6||f>=13;}
  public static bool Lamps(int roof){return roof==2||Family(Roof,roof)==1;}
  public static bool Blows(int hood){int f=Family(Hood,hood);return hood==2||f==6||f==13;}
  // Pipes: v22's number for the ears and the flames (1 one, 2 two, 3 four, 4 along the sills), and whether they sit in the middle.
  public static int PipeSort(int pipes,out bool mid){mid=false;int f,s,d;if(New(Pipes,pipes,out f,out s))return 2;if(!Is(Pipes,pipes,out f,out s,out d))return pipes<0||pipes>4?0:pipes;mid=d==2;return d==0?1:d==3?3:2;}
  // ---- moving them (user: "adjust the position of each part") ---- six sliders for each kind, -1..1, 0 as it is fitted. In RmLook from Lk.Shift on.
  public const int Ways=6,Along=0,Up=1,Across=2,Wide=3,Big=4,Tilt=5;
  public static readonly string[] WayKeys={"z","y","x","w","s","t"};public static readonly string[] KindKeys={"wing","hood","lip","sides","roof","wheels","pipes","nose","tail","arches","under"};
  public static bool Paired(int kind){return kind==Sides||kind==Arches||kind==Pipes||kind==Wheels;}
  public static bool Has(int kind,int way){return kind!=Wheels||way>=Across;}
  // How far a slider goes, in metres, in shares of its size, in degrees.
  public static float Reach(int kind,int way){return way==Along?.6f:way==Up?.4f:way==Across?kind==Wheels?.12f:kind==Roof||kind==Hood||kind==Wing?.4f:.3f:way==Wide?.4f:way==Big?kind==Wheels?.2f:.5f:kind==Wheels?12f:25f;}
  public static string WayName(int kind,int way){return way==Along?"Forward and back":way==Up?"Up and down":way==Across?Paired(kind)?"Out from the body":"Left and right":way==Wide?kind==Wheels?"Tire width":kind==Sides?"Thickness":"Width":way==Big?"Size":kind==Wheels?"Lean":"Tilt";}
  public static string Shown(int kind,int way,float v){float r=v*Reach(kind,way);if(way<=Across){int cm=Mathf.RoundToInt(Mathf.Abs(r)*100f);if(cm==0)return "as fitted";string[] a={" cm forward"," cm back"," cm up"," cm down",Paired(kind)?" cm out":" cm right",Paired(kind)?" cm in":" cm left"};return cm+a[way*2+(r>0f?0:1)];}if(way<Tilt){int p=Mathf.RoundToInt((1f+r)*100f);return p==100?"as fitted":p+"%";}int g=Mathf.RoundToInt(Mathf.Abs(r));return g==0?"as fitted":g+" degrees "+(kind==Wheels?r>0f?"in at the top":"out at the top":r>0f?"nose up":"nose down");}
  // The sliders of one part as what is done to it: moved, turned (about its own middle), sized. spread: how much further out each of a pair sits.
  public static void Adjust(RmLook l,int kind,out Vector3 move,out Quaternion turn,out Vector3 size,out float spread){move=Vector3.zero;turn=new Quaternion(0f,0f,0f,1f);size=Vector3.one;spread=0f;int at=(int)Lk.Shift+kind*Ways;float[] v=l.V;float a=v[at]*Reach(kind,0),u=v[at+1]*Reach(kind,1),x=v[at+2]*Reach(kind,2),w=1f+v[at+3]*Reach(kind,3),s=1f+v[at+4]*Reach(kind,4),t=v[at+5];if(Paired(kind))spread=x;move=new Vector3(Paired(kind)?0f:x,u,a);size=new Vector3(s*w,s,s);if(t!=0f)turn=RmMath.Axis(Vector3.right,-t*Reach(kind,Tilt)*Mathf.Deg2Rad);}
  public static bool Moved(RmLook l,int kind){int at=(int)Lk.Shift+kind*Ways;for(int i=0;i<Ways;i++)if(l.V[at+i]!=0f)return true;return false;}
  public static void Home(RmLook l,int kind){int at=(int)Lk.Shift+kind*Ways;for(int i=0;i<Ways;i++)l.V[at+i]=0f;l.V[(int)Lk.Sit+kind]=0f;}
  // v26: how a kind sits (RmFitter.Follow, Stiff, Before).
  public static int Sits(RmLook l,int kind){return (int)l.V[(int)Lk.Sit+kind];}
  // Moved by hand on the car's picture: metres to the front, up and to the side (for a pair: out from the body) added to where it is. False: it is as far as it goes.
  public static bool Push(RmLook l,int kind,float along,float up,float across){int at=(int)Lk.Shift+kind*Ways;bool any=false;for(int w=Along;w<=Across;w++){float d=w==Along?along:w==Up?up:across;if(d==0f||!Has(kind,w))continue;float was=l.V[at+w];l[(Lk)(at+w)]=was+d/Reach(kind,w);any|=l.V[at+w]!=was;}return any;}
  public static bool Turn(RmLook l,int kind,int way,float by){int at=(int)Lk.Shift+kind*Ways+way;if(!Has(kind,way))return false;float was=l.V[at];l[(Lk)at]=was+by;return l.V[at]!=was;}
  static string[][] names;public static string[][] Names{get{if(names==null){string[][] a=new string[Kinds][];for(int k=0;k<Kinds;k++){a[k]=new string[Most(k)+1];for(int n=0;n<=Most(k);n++)a[k][n]=Name(k,n);}names=a;}return names;}}
 }
 // The outline of a car that a bumper, a lip or a fender has to follow, read off its model once. No engine calls.
 public sealed class RmHull {
  public const int N=12;public float Half=.9f,Front=2.2f,Rear=-2.2f,NoseLow=.17f,TailLow=.2f;public readonly float[] Nose=new float[N+1],Tail=new float[N+1]; // how far the body reaches forward / back (z) at x = i/N of Half
  public Vector4[] Tyres=new Vector4[0];
  public static RmHull Of(Vector3[] v,int[] tri,Vector3 size,Vector4[] tyres){RmHull h=new RmHull{Half=Mathf.Clamp(size.x*.5f,.5f,1.6f),Front=size.z*.5f,Rear=-size.z*.5f};if(tyres!=null)h.Tyres=tyres;
   if(v!=null&&tri!=null&&v.Length>7){float f=-99f,r=99f,top=0f;foreach(Vector3 p in v){f=Math.Max(f,p.z);r=Math.Min(r,p.z);top=Math.Max(top,p.y);}if(f-r>1.2f&&f<20f&&r>-20f){h.Front=f;h.Rear=r;}float lo=.15f,hi=Mathf.Clamp(top*.46f,.5f,.95f),half=0f;for(int i=0;i<=N;i++){h.Nose[i]=-99f;h.Tail[i]=99f;}List<float> wide=new List<float>();
     foreach(Vector3 p in v)if(p.y>lo&&p.y<hi){float a=Math.Abs(p.x);if(a<2f)wide.Add(a);}if(wide.Count>4){wide.Sort();half=wide[(int)((wide.Count-1)*.985f)];}if(half>.45f)h.Half=Mathf.Min(half,1.6f);float nl=99f,tl=99f;
     for(int q=0;q+2<tri.Length;q+=3){Vector3 a=v[tri[q]],b=v[tri[q+1]],c=v[tri[q+2]];if(Math.Max(a.y,Math.Max(b.y,c.y))<lo||Math.Min(a.y,Math.Min(b.y,c.y))>hi)continue;float zf=Math.Max(a.z,Math.Max(b.z,c.z)),zr=Math.Min(a.z,Math.Min(b.z,c.z));if(zf<h.Front-.9f&&zr>h.Rear+.9f)continue;
      for(int i=0;i<=8;i++)for(int j=0;j<=8-i;j++){Vector3 p=(a*i+b*j+c*(8-i-j))/8f;if(p.z>h.Front-.3f)nl=Math.Min(nl,p.y);if(p.z<h.Rear+.3f)tl=Math.Min(tl,p.y);if(p.y<lo||p.y>hi)continue;int k=Mathf.RoundToInt(Math.Abs(p.x)/h.Half*N);if(k>N)k=N;if(p.z>h.Nose[k])h.Nose[k]=p.z;if(p.z<h.Tail[k])h.Tail[k]=p.z;}}
     if(nl<2f)h.NoseLow=Mathf.Clamp(nl,.12f,.55f);if(tl<2f)h.TailLow=Mathf.Clamp(tl,.14f,.6f);Smooth(h.Nose,h.Front,1f);Smooth(h.Tail,h.Rear,-1f);return h;}
   for(int i=0;i<=N;i++){float x=i/(float)N;h.Nose[i]=h.Front-.22f*x*x*x;h.Tail[i]=h.Rear+.12f*x*x*x;}return h;}
  // No gaps, never further out towards the sides, never a cliff.
  static void Smooth(float[] z,float end,float s){for(int i=0;i<=N;i++){z[i]=s*(z[i]-end);if(!(z[i]>-.9f))z[i]=float.NaN;}for(int i=N-1;i>=0;i--)if(!float.IsNaN(z[i+1]))z[i]=float.IsNaN(z[i])?z[i+1]:Math.Max(z[i],z[i+1]);if(float.IsNaN(z[0]))z[0]=0f;for(int i=1;i<=N;i++)if(float.IsNaN(z[i]))z[i]=z[i-1]-.02f;
   for(int k=0;k<2;k++){float was=z[0];for(int i=1;i<N;i++){float m=(was+2f*z[i]+z[i+1])*.25f;was=z[i];z[i]=Math.Max(z[i],m);}}for(int i=0;i<=N;i++)z[i]=end+s*Mathf.Clamp(z[i],-.7f,0f);}
  public float At(bool tail,float x){float u=Mathf.Clamp01(Math.Abs(x)/Half)*N;int i=Math.Min(N-1,(int)u);float[] z=tail?Tail:Nose;return Mathf.Lerp(z[i],z[i+1],u-i);}
 }
}
