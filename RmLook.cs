using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using UnityEngine;
namespace CitiesStreetRacing {
 // v22: what a car looks like beyond its paint. One number for each line of Rows, so that copying, comparing, cleaning and saving
 // go over the table and a new line can't be forgotten in any of them. Saved as "name:value;..." with only what isn't as it comes.
 public enum Lk {Wrap,Coat,Design,Second,Number,Round,Tint,TintHue,H0,S0,V0,H1,S1,V1,H2,S2,V2,H3,S3,V3,Head,HeadSat,Glow,GlowHue,GlowRate,Smoke,Horn,Wing,Bonnet,Front,Sides,Roof,Wheels,Pipes,Nose,Tail,Arches,Under,KitIs,KitH,KitS,KitV,RimIs,RimH,RimS,RimV,BodyIs,Spin,SpinIs,SpinH,SpinS,SpinV,Shift,Sit=Shift+RmKitBook.Kinds*RmKitBook.Ways,Count=Sit+RmKitBook.Kinds} // (v25: four more kinds of parts, and from Shift on where each kind sits: RmKitBook.cs)
 public sealed class RmLook {
  struct Row {public string Name;public float Lo,Hi,Def;public bool Whole;public Row(string n,float lo,float hi,float def,bool whole){Name=n;Lo=lo;Hi=hi;Def=def;Whole=whole;}}
  static Row I(string n,int hi,int def=0,int lo=0){return new Row(n,lo,hi,def,true);}static Row F(string n,float def){return new Row(n,0f,1f,def,false);}
  static readonly Row[] Rows=Shifted(new[]{I("wrap",1),I("coat",4),I("design",17),I("second",17),I("number",999,-1,-1),I("round",3),I("tint",5),F("tinthue",0f),
   F("h0",.6f),F("s0",.8f),F("v0",.7f),F("h1",0f),F("s1",0f),F("v1",.95f),F("h2",.08f),F("s2",.95f),F("v2",1f),F("h3",0f),F("s3",0f),F("v3",.05f),
   F("head",.6f),F("headsat",0f),I("glow",6),F("glowhue",.85f),F("glowrate",.5f),I("smoke",2),I("horn",7),
   I("wing",RmKitBook.Most(0)),I("bonnet",RmKitBook.Most(1)),I("front",RmKitBook.Most(2)),I("sides",RmKitBook.Most(3)),I("roof",RmKitBook.Most(4)),I("wheels",RmKitBook.Most(5)),I("pipes",RmKitBook.Most(6)),I("nose",RmKitBook.Most(7)),I("tail",RmKitBook.Most(8)),I("arches",RmKitBook.Most(9)),I("under",RmKitBook.Most(10)),I("kitis",2),F("kith",0f),F("kits",0f),F("kitv",.1f),I("rimis",3),F("rimh",.12f),F("rims",.6f),F("rimv",.8f),I("bodyis",2),I("spin",RmSpin.Most),I("spinis",3),F("spinh",.12f),F("spins",.6f),F("spinv",.85f)});
  static Row[] Shifted(Row[] r){List<Row> l=new List<Row>(r);for(int k=0;k<RmKitBook.Kinds;k++)for(int w=0;w<RmKitBook.Ways;w++)l.Add(new Row(RmKitBook.KindKeys[k]+"-"+RmKitBook.WayKeys[w],-1f,1f,0f,false));for(int k=0;k<RmKitBook.Kinds;k++)l.Add(new Row(RmKitBook.KindKeys[k]+"-sit",0f,2f,0f,true));return l.ToArray();} // (v26: and how it sits there)
  public const int KitFrom=(int)Lk.Wing,Kits=RmKitBook.Kinds;
  public readonly float[] V=new float[(int)Lk.Count];public string Plate="",Door=""; // Plate: on the number plates; Door: a name over the windows
  public RmLook(){for(int i=0;i<V.Length;i++)V[i]=Rows[i].Def;}
  public float this[Lk k]{get{return V[(int)k];}set{V[(int)k]=In(Rows[(int)k],value);}}
  public int At(Lk k){return (int)V[(int)k];}
  static float In(Row r,float v){if(float.IsNaN(v)||float.IsInfinity(v))return r.Def;v=v<r.Lo?r.Lo:v>r.Hi?r.Hi:v;return r.Whole?Mathf.Round(v):Mathf.Round(v*10000f)/10000f;}
  public RmLook Copy(){RmLook c=new RmLook{Plate=Plate,Door=Door};Array.Copy(V,c.V,V.Length);return c;}
  public bool Same(RmLook o){if(o==null||o.Plate!=Plate||o.Door!=Door)return false;for(int i=0;i<V.Length;i++)if(V[i]!=o.V[i])return false;return true;}
  public bool Plain{get{return Same(none);}}static readonly RmLook none=new RmLook();
  public bool Skin{get{return V[0]>0f||At(Lk.Design)>0||At(Lk.Second)>0||At(Lk.Number)>=0||At(Lk.Tint)>0||Plate.Length>0||Door.Length>0;}}
  public bool Kit{get{if(V[(int)Lk.Spin]>0f)return true;for(int i=0;i<Kits;i++)if(V[KitFrom+i]>0f)return true;return false;}}
  public Color Col(int k){int i=(int)Lk.H0+k*3;return Color.HSVToRGB(V[i],V[i+1],V[i+2]);}
  // A number of its own for what is drawn into the picture (everything but the four colours, lights, horn and parts): the same look, the same picture. No text is made: it is asked for every car in every frame.
  public int Drawn(){unchecked{int h=17;bool win=At(Lk.Tint)>0;for(int i=0;i<=(int)Lk.TintHue;i++)h=h*486187739+(i==(int)Lk.TintHue&&!win?0:(int)(V[i]*10000f+(V[i]<0f?-.5f:.5f)));h=Mix(h,Plate);return Mix(h*31+7,Door);}}
  static int Mix(int h,string s){unchecked{for(int i=0;i<s.Length;i++)h=h*486187739+s[i];return h;}}
  // The headlights' colour, from warm white (HeadSat 0) towards the hue.
  public Color HeadColour{get{float s=this[Lk.HeadSat]*.6f;Color w=new Color(1f,.97f,.9f);return s<=0f?w:Color.Lerp(w,Color.HSVToRGB(this[Lk.Head],1f,1f),s);}}
  public static readonly string[] Heads={"Warm white","White","Ice blue","Gold","Violet","Green"};static readonly float[] headHue={.6f,.58f,.56f,.12f,.76f,.36f},headSat={0f,.22f,.7f,.75f,.75f,.75f};
  public int HeadAt{get{if(this[Lk.HeadSat]<=0f)return 0;for(int i=1;i<Heads.Length;i++)if(Mathf.Abs(headHue[i]-this[Lk.Head])<.004f&&Mathf.Abs(headSat[i]-this[Lk.HeadSat])<.004f)return i;return -1;}set{int i=Mathf.Clamp(value,0,Heads.Length-1);this[Lk.Head]=headHue[i];this[Lk.HeadSat]=headSat[i];}}
  // Capitals, numbers, a dash and a space: what the letters of SkinArt can write.
  public static string Words(string s,int most){StringBuilder b=new StringBuilder();if(s!=null)foreach(char q in s){char c=q>='a'&&q<='z'?(char)(q-32):q;if((c>='A'&&c<='Z'||c>='0'&&c<='9'||c=='-'||c==' '&&b.Length>0)&&b.Length<most)b.Append(c);}return b.ToString().TrimEnd(' ');}
  // moves: with where the parts sit. (A look for another car goes without: they were moved to fit this one.)
  public string Write(bool moves=true){StringBuilder b=new StringBuilder();for(int i=0;i<(moves?V.Length:(int)Lk.Shift);i++)if(V[i]!=Rows[i].Def){if(b.Length>0)b.Append(';');b.Append(Rows[i].Name).Append(':').Append(V[i].ToString("0.####",CultureInfo.InvariantCulture));}if(Plate.Length>0)b.Append(b.Length>0?";":"").Append("plate:").Append(Plate);if(Door.Length>0)b.Append(b.Length>0?";":"").Append("door:").Append(Door);if(moves)for(int k=0;k<RmKitBook.Kinds;k++)if(RmKitBook.Moved(this,k)){b.Append(";fitted:26");break;}return b.ToString();}
  // Anything unknown is passed over, anything spoilt stays as it comes.
  // (v26: parts moved by hand before the parts followed the car stay exactly where they were put.)
  public static RmLook Read(string s){RmLook l=new RmLook();bool since=false;if(string.IsNullOrEmpty(s))return l;foreach(string part in s.Split(';')){int c=part.IndexOf(':');if(c<1)continue;string k=part.Substring(0,c).Trim(),v=part.Substring(c+1).Trim();if(k=="plate"){l.Plate=Words(v,8);continue;}if(k=="door"){l.Door=Words(v,14);continue;}if(k=="fitted"){since=true;continue;}
    int at;if(!names.TryGetValue(k,out at))continue;float x;if(float.TryParse(v,NumberStyles.Float,CultureInfo.InvariantCulture,out x))l.V[at]=In(Rows[at],x);}if(!since)for(int k=0;k<RmKitBook.Kinds;k++)if(RmKitBook.Moved(l,k))l.V[(int)Lk.Sit+k]=RmFitter.Before;return l;}
  static readonly Dictionary<string,int> names=Names();static Dictionary<string,int> Names(){Dictionary<string,int> d=new Dictionary<string,int>();for(int i=0;i<Rows.Length;i++)d[Rows[i].Name]=i;return d;}
 }
 // Light under the car that moves (Lk.Glow). Never quicker than 2.9 changes a second, and calm where the player asked for calm.
 public static class GlowRules {
  public static readonly string[] Names={"Steady","Breathing","Pulse","Two colours","Running","Rainbow","Drives with you"};
  // kind: Lk.Glow; t: seconds; rate 0-1; speed m/s; end: 0 the light under the nose, 1 the one under the tail. power: times its brightness.
  public static Color At(int kind,float t,float rate,float speed,bool brake,bool boost,Color a,Color b,int end,bool calm,out float power){power=1f;if(kind<=0||kind>6||float.IsNaN(t)||float.IsInfinity(t))return a;if(calm&&(kind==2||kind==4))kind=1;float T=Mathf.Lerp(3f,.35f,Mathf.Clamp01(rate));if(calm)T=Math.Max(T,2f);float u=Mathf.Repeat(t,T*1024f)/T;u-=(float)Math.Floor(u);float wave=.5f-.5f*Mathf.Cos(2f*Mathf.PI*u);switch(kind){
    case 1:power=.35f+.65f*wave;return a;
    case 2:power=.12f+.88f*Mathf.Exp(-5f*u);return a;
    case 3:{float k=Mathf.Clamp01((wave-.5f)*3f+.5f);return Color.Lerp(a,b,k);}
    case 4:power=(u<.5f)==(end==0)?1f:.15f;return a;
    case 5:return Color.HSVToRGB(u,.92f,1f);
    default:{if(boost){power=calm?1.1f:1.5f;return new Color(.95f,.97f,1f);}if(brake)return new Color(1f,.08f,.05f);return Color.Lerp(a,b,Mathf.Clamp01(speed/60f));}}}
 }
 // The letters on cars and plates: 5 columns of 7 dots, the lowest bit on top.
 public static class SkinType {
  const string All="0123456789ABCDEFGHIJKLMNOPQRSTUVWXYZ-";
  const string Dots="3E5149453E00427F400042615149462141454B311814127F1027454545393C4A49493001710905033649494936064949291E7E1111117E7F494949363E414141227F4141221C7F494949417F090909013E4149497A7F0808087F00417F41002040413F017F081422417F404040407F020C027F7F0408107F3E4141413E7F090909063E4151215E7F09192946464949493101017F01013F4040403F1F2040201F3F4038403F631408146307087008076151494543"+"0808080808";
  static readonly byte[] bits=Bits();static byte[] Bits(){byte[] b=new byte[Dots.Length/2];for(int i=0;i<b.Length;i++)b[i]=Convert.ToByte(Dots.Substring(i*2,2),16);return b;}
  static float Dot(int at,int x,int y){return x>=0&&x<5&&y>=0&&y<7&&(bits[at*5+x]>>y&1)!=0?1f:0f;}
  // How much ink letter c has at u, v (0..1 across and up): rounded corners by blending between the dots.
  public static float Ink(char c,float u,float v){int at=All.IndexOf(c);if(at<0)return 0f;float x=u*5f-.5f,y=(1f-v)*7f-.5f;int i=Mathf.FloorToInt(x),j=Mathf.FloorToInt(y);float f=x-i,g=y-j,k=(Dot(at,i,j)*(1f-f)+Dot(at,i+1,j)*f)*(1f-g)+(Dot(at,i,j+1)*(1f-f)+Dot(at,i+1,j+1)*f)*g;return Mathf.Clamp01((k-.38f)*6f+.5f);} /* (dots that meet only at a corner must hang together) */
  // A line of them in a box w by h (metres), u and v from its middle: letters as high as the box, or smaller so that they fit.
  public static float Line(string s,float u,float v,float w,float h){int n=s.Length;if(n==0)return 0f;float each=Math.Min(w/(n*1.2f-.2f),h*.72f),high=each/.72f,all=each*(n*1.2f-.2f),x=(u+all*.5f)/(each*1.2f);int i=Mathf.FloorToInt(x);if(i<0||i>=n||Math.Abs(v)>high*.5f)return 0f;float a=(x-i)*1.2f;return a>1f?0f:Ink(s[i],a,v/high+.5f);}
 }
 // The engine on a brake: what it gives at each speed of its own, made from what the car's pull comes to. (r: 0..1 of its red line)
 public static class RmDyno {
  public static float Red(CarType t){switch(t){case CarType.Truck:case CarType.Van:return 5200f;case CarType.Muscle:return 6200f;case CarType.Exotic:return 8400f;case CarType.Tuner:case CarType.Rally:return 7600f;case CarType.Bike:return 12500f;default:return 6600f;}}
  static float Best(CarType t){switch(t){case CarType.Truck:case CarType.Van:return .42f;case CarType.Muscle:return .5f;case CarType.Exotic:return .72f;case CarType.Tuner:case CarType.Rally:return .64f;case CarType.Bike:return .74f;default:return .58f;}}
  // The share of its best torque at r; turbo 0..3: thin low down, then all at once and flat.
  public static float Shape(CarType t,float r,int turbo){float p=Best(t),w=r<p?.95f:.62f,d=(r-p)/w,q=Mathf.Clamp01(1f-d*d);if(turbo>0){float on=.3f+.05f*turbo,x=Mathf.Clamp01((r-on+.09f)/.18f);x=x*x*(3f-2f*x);q=Mathf.Lerp(q*(1f-.1f*turbo),Math.Max(q,Mathf.Clamp01(1f-Math.Max(0f,r-.8f)*1.6f)*.97f),x);}return q;}
  // kW at the wheels it needs for this pull: the most of mass * pull(v) * v with pull = accel * (1 - (v/top)^2), at v = top/sqrt 3; 1.18 for what the drive train eats.
  public static float Power(RmSpec s){return .3849f*s.Mass*s.Accel*s.Top*1.18f/1000f*Weigh;}
  public const float Weigh=.85f; // (the game's cars are stronger than their figures should say: as this many of real kilowatts)
  // Fills nm and kw (same length) from tick over to the red line; the place of the best of each comes back.
  public static void Run(RmSpec s,int turbo,float[] nm,float[] kw,out int bestNm,out int bestKw){int n=nm.Length;float top=0f;bestNm=bestKw=0;float red=Red(s.Type);for(int i=0;i<n;i++){float r=.14f+.86f*i/(n-1);nm[i]=Shape(s.Type,r,turbo);kw[i]=nm[i]*r;if(kw[i]>top)top=kw[i];}float k=Power(s)/Math.Max(1e-4f,top);
   for(int i=0;i<n;i++){float r=.14f+.86f*i/(n-1);kw[i]*=k;nm[i]=kw[i]*9549f/(r*red);if(nm[i]>nm[bestNm])bestNm=i;if(kw[i]>kw[bestKw])bestKw=i;}}
 }
}
