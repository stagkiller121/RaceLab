using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;
namespace CitiesStreetRacing {
 // Racer mode: the garage (v20; user: "a new building where you can customize the vehicle color and different features of
 // performance for the car"). What a player has made of each car model: its paint and lights, the parts bolted on to it
 // and how it is set up; what that does to the car's numbers (RmSpec) and to a car on the city's racing engine; the
 // prize money and the prices. Plain maths and text, no engine calls: VerifyStreet.cs drives it offline.
 public enum RmPart {Engine,Nitro,Gearbox,Tyres,Brakes,Suspension,Weight,Armour,Turbo,Exhaust,Diff} // (v22: the last three, always at the end)
 public enum RmFinish {Factory,Matte,Gloss,Pearl,Flake,Chrome} // Pearl: the colour runs towards a second one as the car turns. (Matte and gloss are not offered: a model's shine is in its picture)
 public sealed class RmBuild {
  public const int Parts=11,Old=8,Most=3; // Old: the parts there were before v22 (what the others' cars are rolled from, in the same order as then)
  public string Model="";
  // v23: the upgrade with a name that is bolted on in each place (RmStock; 0: none, then Fit counts), and a bit for each one bought (20 to a number).
  public const int Heaps=5;public int[] Named=new int[Parts],Got=new int[Heaps];
  public bool HasUp(int id){return RmStock.HasRare(id)||id>=1&&id<=RmStock.Count&&(Got[(id-1)/20]>>(id-1)%20&1)!=0;}public void GetUp(int id){if(id>=1&&id<=RmStock.Count)Got[(id-1)/20]|=1<<(id-1)%20;}
  public int Up(RmPart p,bool free){int id=Named[(int)p];return id>0&&(free||HasUp(id))?id:0;}
  public int[] Own=new int[Parts],Fit=new int[Parts]; // the best level bought of each part, and the one bolted on (0 the car's own)
  // set-up, -1..1, 0 as the car comes: Gear - top speed / + acceleration; Balance - planted / + loose; Bias - rear / + front brakes; Ride - soft / + stiff
  public float Gear,Balance,Bias,Ride;
  public bool Painted;public float Hue,Sat=.85f,Val=.8f,Hue2=.5f;public RmFinish Finish;
  public int Glow,Smoke,Flame;public float GlowHue=.5f,SmokeHue=.6f,FlameHue=.6f,FlameSat=.6f; // 0 as before, 1 the hue, 2 none (the glow only). FlameSat: how strong the flame's colour is (a white one: none)
  // v22. Tyre: the kind on it; Tyres: a bit for each kind bought (the ordinary ones always). Height low/high, Damp soft/stiff, Lock open/locked (with a differential), Wing flat/steep (with something that presses down), Press low/high: -1..1. Look: everything drawn on it and bolted to its body (RmLook.cs); KitOwn: for each place on the body a bit for every choice bought.
  public RmTyre Tyre;public int Tyres=1;public float Height,Damp,Lock,Wing,Press;public RmLook Look=new RmLook();public const int KitWords=6;public int[] KitOwn=new int[RmLook.Kits*KitWords]; // (v25: 20 parts to a number, all kinds' first numbers first: what v22 wrote reads as it did)
  public RmBuild Copy(){RmBuild b=(RmBuild)MemberwiseClone();b.Own=(int[])Own.Clone();b.Fit=(int[])Fit.Clone();b.Look=Look.Copy();b.KitOwn=(int[])KitOwn.Clone();b.Named=(int[])Named.Clone();b.Got=(int[])Got.Clone();return b;}
  // v34: spinning rims, a bit for each one bought; Shell_: the body last drawn under its parts (CarShell.cs; not kept).
  public int Spins;public object Shell_;public bool HasSpin(int n){return n<=0||n<=RmSpin.Most&&(Spins>>n&1)!=0;}public int Spin(bool free){int n=Look.At(Lk.Spin);return free||HasSpin(n)?n:0;}
  public bool HasTyre(RmTyre t){return (Tyres>>(int)t&1)!=0;}public bool HasKit(int place,int n){return n<=0||n<KitWords*20&&(KitOwn[place+n/20*RmLook.Kits]>>n%20&1)!=0;}public void GetKit(int place,int n){if(n>0&&n<KitWords*20)KitOwn[place+n/20*RmLook.Kits]|=1<<n%20;}
  public void Own_(){for(int i=0;i<Parts;i++){Own[i]=Math.Max(Own[i],Fit[i]);GetUp(Named[i]);}Tyres|=1<<(int)Tyre|1;for(int i=0;i<RmLook.Kits;i++){int n=Kit(i,true);GetKit(i,n);}Spins|=1<<Spin(true)&~1;} // all that is on it is its owner's
  public RmTyre On(bool free){return free||HasTyre(Tyre)?Tyre:RmTyre.Road;}public int Kit(int place,bool free){int n=Look.At((Lk)(RmLook.KitFrom+place));return free||HasKit(place,n)?n:0;}
  public int Level(RmPart p,bool free){int i=(int)p,up=Up(p,free);if(up>0)return RmStock.Of(up).Tier;return free?Fit[i]:Math.Min(Fit[i],Own[i]);}
  public float Mean(bool free){int n=0,m=0;for(int i=0;i<Parts;i++)if(i<Old)n+=Level((RmPart)i,free);else m+=Level((RmPart)i,free);return m==0?n/(float)Old:Math.Min(3f,(n+.5f*m)/Old);} /* (without the new ones: the number v21 gave) */
  public bool Stock{get{for(int i=0;i<Parts;i++)if(Own[i]!=0||Fit[i]!=0||Named[i]!=0)return false;foreach(int k in Got)if(k!=0)return false;foreach(int k in KitOwn)if(k!=0)return false;return Look.Plain&&Spins==0&&Tyre==RmTyre.Road&&Tyres==1&&Height==0f&&Damp==0f&&Lock==0f&&Wing==0f&&Press==0f&&Gear==0f&&Balance==0f&&Bias==0f&&Ride==0f&&!Painted&&Finish==RmFinish.Factory&&Glow==0&&Smoke==0&&Flame==0;}}
  // Nothing outside what the screens allow, whatever the file said.
  public void Clean(){for(int i=0;i<Heaps;i++)Got[i]&=(1<<20)-1;for(int i=0;i<Parts;i++){RmUpgrade u=RmStock.Of(Named[i]);if(u==null||(int)u.Slot!=i)Named[i]=0;Own[i]=Math.Max(0,Math.Min(Most,Own[i]));Fit[i]=Math.Max(0,Math.Min(Most,Fit[i]));}Gear=In(Gear,-1f,1f,0f);Balance=In(Balance,-1f,1f,0f);Bias=In(Bias,-1f,1f,0f);Ride=In(Ride,-1f,1f,0f);
   Hue=In(Hue,0f,1f,0f);Sat=In(Sat,0f,1f,.85f);Val=In(Val,.03f,1f,.8f);Hue2=In(Hue2,0f,1f,.5f);GlowHue=In(GlowHue,0f,1f,.5f);SmokeHue=In(SmokeHue,0f,1f,.6f);FlameHue=In(FlameHue,0f,1f,.6f);FlameSat=In(FlameSat,0f,1f,.6f);
   if(Finish<RmFinish.Factory||Finish>RmFinish.Chrome)Finish=RmFinish.Factory;Glow=Math.Max(0,Math.Min(2,Glow));Smoke=Math.Max(0,Math.Min(1,Smoke));Flame=Math.Max(0,Math.Min(1,Flame));
   Height=In(Height,-1f,1f,0f);Damp=In(Damp,-1f,1f,0f);Lock=In(Lock,-1f,1f,0f);Wing=In(Wing,-1f,1f,0f);Press=In(Press,-1f,1f,0f);Tyres=(Tyres&((1<<RmTune.Treads)-1))|1;if(Tyre<RmTyre.Road||(int)Tyre>=RmTune.Treads)Tyre=RmTyre.Road;for(int i=0;i<KitOwn.Length;i++){int left=RmKitBook.Most(i%RmLook.Kits)+1-i/RmLook.Kits*20;KitOwn[i]&=left<=0?0:(1<<Math.Min(20,left))-1;if(i<RmLook.Kits)KitOwn[i]&=~1;}Spins&=(2<<RmSpin.Most)-2;}
  static float In(float v,float lo,float hi,float d){return float.IsNaN(v)||float.IsInfinity(v)?d:v<lo?lo:v>hi?hi:v;}
  // ---- its colours (own: the model's) ---- flip 0..1: how far round the car is seen (Pearl only)
  public Color Paint(Color own,float flip){bool wrap=Look.At(Lk.Wrap)==1;Color c=wrap?Look.Col(0):Painted?Color.HSVToRGB(Hue,Sat,Val):own;if(wrap?Look.At(Lk.Coat)==3:Finish==RmFinish.Pearl)c=Color.Lerp(c,Color.HSVToRGB(Hue2,Mathf.Max(.55f,Sat),Mathf.Max(.35f,Val)),.75f*Mathf.Clamp01(flip));if(!wrap&&Finish==RmFinish.Chrome){float g=c.r*.3f+c.g*.55f+c.b*.15f;c=Color.Lerp(new Color(g,g,g),new Color(.3f,.31f,.33f),.5f)*.8f+c*.2f;} /* (v25: what it throws back is drawn over it: RacerModeGleam.cs) */c.a=1f;return c;}
  public Color GlowColour(Color paint){return Glow==1?Color.HSVToRGB(GlowHue,.92f,1f):Color.Lerp(paint,Color.cyan,.5f);}
  // Its smoke `way` metres along the road it went (v22: two colours in turn, or all of them).
  public Color SmokeAt(float way){int k=Look.At(Lk.Smoke);if(k==0||float.IsNaN(way)||float.IsInfinity(way))return SmokeColour(1f);if(k==2)return Color.HSVToRGB(Mathf.Repeat(way,90f)/90f,.6f,.95f);return Mathf.Repeat(way,16f)<8f?Color.HSVToRGB(SmokeHue,.55f,.95f):Color.HSVToRGB(GlowHue,.55f,.95f);}
  public Color SmokeColour(float alpha){Color c=Smoke==1?Color.HSVToRGB(SmokeHue,.55f,.95f):new Color(.92f,.92f,.94f);c.a=alpha;return c;}
  public Color FlameColour(){return Flame==1?Color.HSVToRGB(FlameHue,FlameSat,1f):new Color(.45f,.6f,1f,1f);}
 }

 // What the numbers come to, for the garage's screen: measured by driving the car on a flat road.
 public struct RmFigures {public float T100,Kmh,Stop,Corner;} // 0-100 km/h (s), top speed, metres from 100 km/h to a stop, km/h round a 40 m bend

 public static partial class RmTune {
  public static readonly string[] Names={"Engine","Nitro","Gearbox","Tyres","Brakes","Suspension","Weight","Body armour","Turbo","Exhaust","Differential"};
  public static readonly string[] How={
   "More pull and more top speed. The tail steps out further.","A bigger tank and a harder push. The bottles weigh a little on the pull.","Quicker shifts and a little more pull. A little less top speed.",
   "More grip in bends and under braking. Worse on grass and dirt, and slides are over sooner.","Shorter stops, and more turning left while braking.","Quicker to turn, more grip, a tighter circle. Worse on rough ground, slower out of a hard landing.",
   "More pull, shorter stops. A light car is pushed about, and dents easily.","Takes less damage and shoves harder. Slower to pull away.",
   "Much more pull once it is turning. Low down it waits a moment.","A little more pull and less weight. Louder.","Both driven wheels pull together out of a bend. The tail steps out a little sooner."};
  public static readonly string[] Levels={"Stock","Street","Sport","Race"};
  // What each level of each part multiplies (the last two are added).
  static readonly float[][] Do={
   //           pull   top    grip   slide  brake  weight circle steer  shift  push   shot   damage rough  landing | shots trail
   new float[]{ 1.05f, 1.02f, 1f,    .98f,  1f,    1.01f, 1f,    1f,    1f,    1f,    1f,    1f,    1f,    1f,      0f,   0f},   // engine
   new float[]{ 1.10f, 1.045f,1f,    .96f,  1f,    1.02f, 1f,    1f,    1f,    1f,    1f,    1f,    1f,    1f,      0f,   0f},
   new float[]{ 1.17f, 1.07f, 1f,    .94f,  1f,    1.035f,1f,    1f,    1f,    1f,    1f,    1f,    1f,    1f,      0f,   0f},
   new float[]{ .995f, 1f,    1f,    1f,    1f,    1.01f, 1f,    1f,    1f,    1.05f, 1f,    1f,    1f,    1f,      1f,   0f},   // nitro
   new float[]{ .99f,  1f,    1f,    1f,    1f,    1.015f,1f,    1f,    1f,    1.15f, 1.12f, 1f,    1f,    1f,      1f,   0f},
   new float[]{ .98f,  1f,    1f,    1f,    1f,    1.025f,1f,    1f,    1f,    1.3f,  1.25f, 1f,    1f,    1f,      2f,   0f},
   new float[]{ 1.01f, .996f, 1f,    1f,    1f,    1f,    1f,    1f,    .75f,  1f,    1f,    1f,    1f,    1f,      0f,   0f},   // gearbox
   new float[]{ 1.025f,.992f, 1f,    1f,    1f,    1f,    1f,    1f,    .5f,   1f,    1f,    1f,    1f,    1f,      0f,   0f},
   new float[]{ 1.04f, .988f, 1f,    1f,    1f,    1f,    1f,    1f,    .3f,   1f,    1f,    1f,    1f,    1f,      0f,   0f},
   new float[]{ 1f,    1f,    1.04f, 1.03f, 1.01f, 1f,    1f,    1f,    1f,    1f,    1f,    1f,    1.1f,  1f,      0f,   0f},   // tyres
   new float[]{ 1f,    1f,    1.08f, 1.06f, 1.02f, 1f,    1f,    1f,    1f,    1f,    1f,    1f,    1.25f, 1f,      0f,   0f},
   new float[]{ 1f,    1f,    1.12f, 1.1f,  1.04f, 1f,    1f,    1f,    1f,    1f,    1f,    1f,    1.45f, 1f,      0f,   0f},
   new float[]{ 1f,    1f,    1f,    1f,    1.07f, 1.005f,1f,    1f,    1f,    1f,    1f,    1f,    1f,    1f,      0f,   .01f}, // brakes
   new float[]{ 1f,    1f,    1f,    1f,    1.14f, 1.01f, 1f,    1f,    1f,    1f,    1f,    1f,    1f,    1f,      0f,   .02f},
   new float[]{ 1f,    1f,    1f,    1f,    1.22f, 1.01f, 1f,    1f,    1f,    1f,    1f,    1f,    1f,    1f,      0f,   .03f},
   new float[]{ 1f,    1f,    1.015f,1f,    1f,    1f,    .99f,  1.06f, 1f,    1f,    1f,    1f,    1.05f, 1.1f,    0f,   0f},   // suspension
   new float[]{ 1f,    1f,    1.03f, 1f,    1f,    1f,    .975f, 1.12f, 1f,    1f,    1f,    1f,    1.1f,  1.2f,    0f,   0f},
   new float[]{ 1f,    1f,    1.05f, 1f,    1f,    1f,    .96f,  1.18f, 1f,    1f,    1f,    1f,    1.18f, 1.35f,   0f,   0f},
   new float[]{ 1.02f, 1f,    1.005f,1f,    1.01f, .95f,  1f,    1f,    1f,    1f,    1f,    1.12f, 1f,    1f,      0f,   0f},   // weight reduction
   new float[]{ 1.045f,1f,    1.01f, 1f,    1.02f, .9f,   1f,    1f,    1f,    1f,    1f,    1.25f, 1f,    1f,      0f,   0f},
   new float[]{ 1.07f, 1f,    1.02f, 1f,    1.035f,.84f,  1f,    1f,    1f,    1f,    1f,    1.4f,  1f,    1f,      0f,   0f},
   new float[]{ .98f,  .996f, 1f,    1f,    1f,    1.05f, 1f,    1f,    1f,    1f,    1f,    .8f,   1f,    1f,      0f,   0f},   // body armour
   new float[]{ .96f,  .992f, 1f,    1f,    1f,    1.1f,  1f,    1f,    1f,    1f,    1f,    .62f,  1f,    1f,      0f,   0f},
   new float[]{ .935f, .986f, 1f,    1f,    1f,    1.16f, 1f,    1f,    1f,    1f,    1f,    .45f,  1f,    1f,      0f,   0f},
   new float[]{ 1.03f, 1.01f, 1f,    .99f,  1f,    1.005f,1f,    1f,    1f,    1f,    1f,    1f,    1f,    1f,      0f,   0f},   // turbo (v22)
   new float[]{ 1.055f,1.02f, 1f,    .98f,  1f,    1.01f, 1f,    1f,    1f,    1f,    1f,    1f,    1f,    1f,      0f,   0f},
   new float[]{ 1.08f, 1.03f, 1f,    .97f,  1f,    1.015f,1f,    1f,    1f,    1f,    1f,    1f,    1f,    1f,      0f,   0f},
   new float[]{ 1.01f, 1.003f,1f,    1f,    1f,    .995f, 1f,    1f,    1f,    1f,    1f,    1f,    1f,    1f,      0f,   0f},   // exhaust
   new float[]{ 1.02f, 1.006f,1f,    1f,    1f,    .99f,  1f,    1f,    1f,    1f,    1f,    1f,    1f,    1f,      0f,   0f},
   new float[]{ 1.03f, 1.01f, 1f,    1f,    1f,    .98f,  1f,    1f,    1f,    1f,    1f,    1f,    1f,    1f,      0f,   0f},
   new float[]{ 1f,    1f,    1.005f,1.02f, 1f,    1f,    1f,    1f,    1f,    1f,    1f,    1f,    1f,    1f,      0f,   0f},   // differential
   new float[]{ 1.005f,1f,    1.01f, 1.03f, 1f,    1f,    1f,    1f,    1f,    1f,    1f,    1f,    1f,    1f,      0f,   0f},
   new float[]{ 1.01f, 1f,    1.015f,1.05f, 1f,    1f,    1f,    1f,    1f,    1f,    1f,    1f,    1f,    1f,      0f,   0f}};
  // How far any build can move a number from the car's own (the tests hold every combination to it).
  public const float AccelLo=.8f,AccelHi=1.52f,TopLo=.88f,TopHi=1.18f,GripLo=.92f,GripHi=1.3f,SlideLo=.7f,SlideHi=1.36f,BrakeLo=.92f,BrakeHi=1.4f,MassLo=.8f,MassHi=1.28f;
  // The car's numbers with the build on it (s is changed and handed back; null: as it comes). `s` fresh from RmSpec.For.
  public static RmSpec Apply(RmSpec s,RmBuild b,bool free=false){if(b==null)return s;float[] m=Sum(b,free);float g=b.Gear,l=b.Balance,f=b.Bias,r=b.Ride;
   m[0]*=1f+.08f*g;m[1]*=1f-.07f*g;m[2]*=(1f-.05f*l)*(1f+.02f*r);m[3]*=1f-.2f*l;m[4]*=1f+.05f*f;m[7]*=(1f+.06f*l)*(1f+.1f*r);m[12]*=1f+.25f*r;m[13]*=1f+.3f*r;
   s.Accel*=Mathf.Clamp(m[0],AccelLo,AccelHi);s.Top*=Mathf.Clamp(m[1],TopLo,TopHi);s.Grip*=Mathf.Clamp(m[2],GripLo,GripHi);s.Slide*=Mathf.Clamp(m[3],SlideLo,SlideHi);s.Brake*=Mathf.Clamp(m[4],BrakeLo,BrakeHi);s.Mass*=Mathf.Clamp(m[5],MassLo,MassHi);
   s.Radius*=m[6];s.Steer*=Mathf.Clamp(m[7],.8f,1.4f);s.Shift=m[8];s.Push=m[9];s.Shot=m[10];s.Frail=m[11];s.Rough*=Mathf.Clamp(m[12],.7f,2.2f);s.Landing=Mathf.Clamp(m[13],.7f,1.8f);if(s.Shots>0)s.Shots=Math.Min(7,s.Shots+(int)m[14]);
   s.Trail=Mathf.Clamp(.88f+m[15]-.08f*f,.78f,1f);s.Break=.38f-.08f*l;s.Scrub=1f-.25f*l;s.Sway*=1f-.5f*r;s.Angle*=1f+.12f*l;s.Loose=Mathf.Clamp(s.Loose+.3f*l,0f,1.2f);s.Hop*=Mathf.Clamp(1f-.08f*r,.85f,1.1f);Fine(s,b,free);return s;}
  static float[] Sum(RmBuild b,bool free){float[] m=new float[16];for(int i=0;i<14;i++)m[i]=1f;for(int p=0;p<RmBuild.Parts;p++){int n=b.Level((RmPart)p,free),up=b.Up((RmPart)p,free);if(n<=0)continue;float[] d=up>0?RmStock.Of(up).M:Do[p*3+n-1];for(int i=0;i<14;i++)m[i]*=d[i];m[14]+=d[14];m[15]+=d[15];}return m;}

  // ---- the same build on the city's racing engine (Race maker, "You race too") ----
  // The racer's rolled numbers, before CarSetup.Roll. About what the league's stage 3 is worth (League.Upgrade), which it replaces.
  public static void Shape(RacerStats s,RmBuild b,bool free){if(s==null||b==null)return;int e=b.Level(RmPart.Engine,free),x=b.Level(RmPart.Gearbox,free),t=b.Level(RmPart.Tyres,free),k=b.Level(RmPart.Brakes,free),u=b.Level(RmPart.Suspension,free);
   s.Accel=Mathf.Clamp01(s.Accel+.05f*e+.012f*x+.06f*b.Gear+.02f*b.Level(RmPart.Turbo,free)+.008f*b.Level(RmPart.Exhaust,free));s.Top=Mathf.Clamp(s.Top*(1f+.02f*e-.004f*x)*(1f-.05f*b.Gear),RacerRules.MinTop,RacerRules.MaxTop);
   s.Grip=Mathf.Clamp01(s.Grip+.035f*t+.012f*u-.04f*b.Balance+Hold(b.On(free)));s.Handling=Mathf.Clamp(s.Handling+.015f*u+.008f*t,.3f,.98f);s.Brakes=Mathf.Clamp01(s.Brakes+.05f*k+.01f*t);
   float was=s.Drift;s.Drift=Mathf.Clamp01(s.Drift-.03f*t+.12f*b.Balance+(b.Level(RmPart.Diff,free)>0?.02f*b.Lock:0f));if(was<=.65f)s.Drift=Math.Min(.65f,s.Drift); /* (past .65 the engine would change the car to rear-wheel drive) */s.Suspension=Mathf.Clamp01(s.Suspension+.06f*u+.25f*b.Ride);}
  // The car itself, after CarSetup.Roll: weight (its engine and brakes stay, so a light car pulls and stops better), shifts, damage, brake bias.
  public static void Fit(CarSetup c,RmBuild b,bool free){if(c==null||b==null)return;float[] m=Sum(b,free);float k=Mathf.Clamp(m[5],MassLo,MassHi);c.Mass*=k;c.DryMass*=k;c.Iz*=k;c.Ix*=k;c.Iy*=k;c.SpringF*=k;c.SpringR*=k;c.DampF*=k*(1f+.15f*b.Damp);c.DampR*=k*(1f+.15f*b.Damp);c.BarF*=k;c.BarR*=k;c.ShiftTime*=m[8];c.Tough=Mathf.Clamp(c.Tough/m[11],.6f,2.6f);c.BrakeFront=Mathf.Clamp(c.BrakeFront+.05f*b.Bias,.5f,.82f);c.Derive();}
  public static float NitroTank(RmBuild b,bool free){return b==null?1f:1f+.15f*b.Level(RmPart.Nitro,free);} // times DriverState.NitroCapacity

  // ---- how good a car is, in one number (100-999) and its class ----
  // A police car against this car: never far better or worse in a race down a road than what it is after. stars 1-5.
  public static void Match(RmSpec cop,RmSpec q,int stars){if(cop==null||q==null)return;float k=Mathf.Clamp01((stars-1)/4f);cop.Top=Math.Max(cop.Top,q.Top*Mathf.Lerp(.97f,1.04f,k));cop.Accel=Mathf.Clamp(cop.Accel,q.Accel*Mathf.Lerp(.85f,1f,k),q.Accel*Mathf.Lerp(1.05f,1.3f,k));cop.Grip=Mathf.Clamp(cop.Grip,q.Grip*Mathf.Lerp(.9f,1f,k),q.Grip*Mathf.Lerp(1.02f,1.1f,k));cop.Brake=Mathf.Clamp(cop.Brake,q.Brake*.9f,q.Brake*1.1f);}
  public const float A0=2.5f,A1=13.3f,G0=9.5f,G1=10f,T0=37f,T1=72f,B0=9.7f,B1=12.2f; // what counts as nothing and as everything of its pull, grip, top speed and brakes
  public static int Rating(RmSpec s){return Mathf.Clamp(100+(int)(899f*(.36f*Mathf.Clamp01((s.Accel-A0)/A1)+.26f*Mathf.Clamp01((s.Grip-G0)/G1)+.24f*Mathf.Clamp01((s.Top-T0)/T1)+.14f*Mathf.Clamp01((s.Brake-B0)/B1))),100,999);}
  sealed class Flat:IRmWorld {public bool Ground(RmCar c,Vector3 at,float reach,out float y,out float grip){y=0f;grip=1f;return true;}public void Touch(RmCar c,RmBox box,float y0,float y1,List<RmContact> hits){}public void Struck(RmCar c,RmContact k,float closing,Vector2 push){}}
  // About 1500 steps of the car: work it out when the build changes, not every frame.
  // (up to 40 ms of work, asked for again and again by the racer page and while a slider is dragged: the last few answers are kept)
  static readonly float[][] keys=new float[4][];static readonly RmFigures[] kept=new RmFigures[4];static int slot;
  public static float[] Key(RmSpec s){return new[]{(float)s.Type,(float)s.Power,s.Top,s.Accel,s.Grip,s.Slide,s.Brake,s.Mass,s.Radius,s.Shots,s.Size.x,s.Size.y,s.Size.z,s.Steer,s.Shift,s.Push,s.Shot,s.Frail,s.Rough,s.Landing,s.Trail,s.Break,s.Scrub,s.Sway,(float)s.Drive,s.Down,s.Hop,s.HopMost,s.Angle,s.Loose,s.Rain,s.Bite,s.Lag,s.Low};}
  public static RmFigures Measure(RmSpec s){float[] k=Key(s);for(int i=0;i<keys.Length;i++){float[] o=keys[i];bool same=o!=null;for(int n=0;same&&n<k.Length;n++)same=o[n]==k[n];if(same)return kept[i];}
   slot=(slot+1)%keys.Length;keys[slot]=null;kept[slot]=TestDrive(s);keys[slot]=k;return kept[slot];}
  static RmFigures TestDrive(RmSpec s){RmFigures f=new RmFigures{T100=-1f,Kmh=s.Top*3.6f,Corner=Mathf.Sqrt(s.Grip*40f)*3.6f};IRmWorld w=new Flat();const float dt=1f/120f,V=27.7778f;RmCar c=new RmCar(s,Vector3.zero,0f);RmInput gas=new RmInput{Throttle=1f},stop=new RmInput{Brake=1f};
   for(int i=0;i<2400&&f.T100<0f;i++){float a=c.Speed;c.Step(gas,w,dt);if(c.Speed>=V)f.T100=(i+(V-a)/Math.Max(1e-4f,c.Speed-a))*dt;}
   c=new RmCar(s,Vector3.zero,0f);c.V=new Vector3(0f,0f,V);for(int i=0;i<1200&&c.Speed>.05f;i++)c.Step(stop,w,dt);f.Stop=c.P.z;return f;}

  // ---- money ----
  static readonly int[] Base={1200,3000,6500};static readonly float[] Dear={1.4f,1.2f,1f,1.1f,.8f,.9f,1f,.7f,1.3f,.6f,.9f};
  internal static float DearOf(RmPart p){return Dear[(int)p];}
  // What is bolted on in this place, in a word or two.
  public static string Worn(RmBuild b,RmPart p,bool free){int up=b.Up(p,free);return up>0?RmStock.Of(up).Name:Levels[b.Level(p,free)];}
  public static int Price(RmPart p,int level){return level<1||level>RmBuild.Most?0:Mathf.RoundToInt(Base[level-1]*Dear[(int)p]/50f)*50;}
  static readonly float[] Share={1f,.6f,.4f,.25f,.15f,.1f,.05f,.05f};
  // What a finished race pays: longer, against more and better drivers, more; alone against the clock a third. metres: the whole race.
  public static int Prize(float metres,int rivals,float skill,int place){float km=Mathf.Clamp(metres/1000f,0f,8f),all=(600f+450f*km)*(1f+.12f*Mathf.Clamp(rivals,0,7))*(.7f+.6f*Mathf.Clamp01(skill));if(place<1)return 0;return Mathf.RoundToInt(all*(rivals<1?.35f:Share[Math.Min(place,Share.Length)-1])/10f)*10;}

  // ---- the others ----
  // Another driver's car: parts at about the player's mean level (0-3), less on easy (skill 0: 0.45 of it, 1: all of it), its own mix, set-up and colours.
  public static RmBuild Rival(System.Random r,float mean,float skill){RmBuild b=new RmBuild();float want=Mathf.Clamp(mean,0f,3f)*Mathf.Lerp(.45f,1f,Mathf.Clamp01(skill));
   for(int i=0;i<RmBuild.Old;i++){int n=Mathf.Clamp(Mathf.FloorToInt(want+(float)r.NextDouble()),0,3);b.Own[i]=b.Fit[i]=n;}
   b.Gear=Pick(r);b.Balance=Pick(r);b.Bias=Pick(r);b.Ride=Pick(r);b.Painted=true;b.Hue=(float)r.NextDouble();b.Sat=.55f+.45f*(float)r.NextDouble();b.Val=.35f+.65f*(float)r.NextDouble();b.Finish=r.Next(4)==3?RmFinish.Pearl:RmFinish.Factory;b.Hue2=(float)r.NextDouble();
   b.Glow=1;b.GlowHue=(float)r.NextDouble();b.Smoke=r.Next(3)==0?1:0;b.SmokeHue=(float)r.NextDouble();r.Next(2);Vector3 f=GarageBench.Flames[Math.Min(GarageBench.Flames.Length-1,(int)(r.NextDouble()*GarageBench.Flames.Length))];b.Flame=1;b.FlameHue=f.x;b.FlameSat=f.y;Adorn(b,want);return b;} // (v21: each with a nitro of its own colour, one of the garage's)
  static float Pick(System.Random r){return Mathf.Round(((float)r.NextDouble()*.6f-.3f)*10f)/10f;}
 }

 // The player's garage: the money and a build for each car model touched. Kept in RaceLabGarage.cfg (RacerMode).
 public sealed class RmGarage {
  public const int Start=2500,MostCash=9999999;
  public int Cash=Start,Earned;public bool Free; // Free: every part and every car costs nothing (the money and what was bought are kept for when it is switched off again)
  public readonly Dictionary<string,RmBuild> Builds=new Dictionary<string,RmBuild>();
  // v21: the cars bought (AllCars: every car of the city is the player's, as it was before there were dealers), and how much the
  // police want each of them. Prices and classes: CarBook. All on the main thread; the simulation has a copy.
  public bool Old=true; // from before there were dealers: the file says nothing of whose the cars are (RacerMode.FirstCars, once)
  public bool AllCars;public readonly HashSet<string> Owned=new HashSet<string>();public readonly Dictionary<string,float> Bounty=new Dictionary<string,float>();
  public string Loan=""; /* v25: a friend's old car, for as long as the police have all of theirs: to drive, not to sell */
  public string Lent=""; /* a shop's car on a test drive: never written down, never copied */public bool Has(string model){return AllCars||Free||model!=null&&(Owned.Contains(model)||model.Length>0&&(model==Lent||model==Loan));}
  // One of theirs: not only lent to them (the dealer sells them one like it).
  public bool Mine(string model){return Has(model)&&(model!=Loan||Loan.Length==0||AllCars||Free||Owned.Contains(model));}
  // v25 (user: "after 3 impounds, their vehicle is taken away permanently"): how often each car has been impounded.
  public const int MostTaken=3;public readonly Dictionary<string,int> Taken=new Dictionary<string,int>();
  public int Times(string model){int n;return model!=null&&Taken.TryGetValue(model,out n)?n:0;}
  // The police take it: the how-manieth time that is (MostTaken: it is gone for good, with its parts). 0: it isn't theirs to lose.
  public int Seize(string model){if(Free||AllCars||string.IsNullOrEmpty(model)||!Owned.Contains(model))return 0;int n=Times(model)+1;Owned.Remove(model);if(n<MostTaken){Taken[model]=n;return n;}Strip(model);return MostTaken;}
  // Nothing of it is left to them: the next one like it is another car.
  void Strip(string model){Bounty.Remove(model);Taken.Remove(model);RmBuild b;if(Builds.TryGetValue(model,out b)){for(int i=0;i<RmBuild.Parts;i++)b.Own[i]=b.Fit[i]=b.Named[i]=0;Array.Clear(b.Got,0,b.Got.Length);b.Tyre=RmTyre.Road;b.Tyres=1;b.Spins=0;b.Look[Lk.Spin]=0f;Array.Clear(b.KitOwn,0,b.KitOwn.Length);for(int i=0;i<RmLook.Kits;i++){b.Look[(Lk)(RmLook.KitFrom+i)]=0f;RmKitBook.Home(b.Look,i);}}}
  public float Wanted(string model){float b;return model!=null&&Bounty.TryGetValue(model,out b)?b:0f;}
  public bool Spend(int n){if(n<=0||Free)return true;if(n>Cash)return false;Cash-=n;return true;}
  public int Fine(int n){if(Free||n<=0)return 0;n=Math.Min(n,Cash);Cash-=n;return n;} // what could be taken
  public bool Buy(string model,int price){if(string.IsNullOrEmpty(model)||Owned.Contains(model)||!Spend(price))return false;Owned.Add(model);return true;}
  // Sold with its parts (what they were worth is in `price`); never the last car.
  public bool Sell(string model,int price){if(model==null||!Owned.Contains(model)||Owned.Count<2)return false;Owned.Remove(model);Strip(model);if(!Free&&price>0)Cash=Math.Min(MostCash,Cash+price);return true;}
  // One of theirs goes to the dealer for one of his, and the difference is paid: all of it or nothing. (Their last car too: the new one is there first.)
  public bool Trade(string give,string take,int price,int worth){if(Free||AllCars||string.IsNullOrEmpty(give)||string.IsNullOrEmpty(take)||give==take||!Owned.Contains(give)||Owned.Contains(take)||price<0||worth<0||(long)Cash+worth<price)return false;Owned.Add(take);int had=Cash;if(!Sell(give,0)){Owned.Remove(take);return false;}Cash=(int)Math.Min(MostCash,(long)had+worth-price);return true;}
  // What a car brings: half its price, less for the metres it has done (300 km: a third off) and for the police wanting it, and a third of what its parts cost.
  public int Parts(string model){RmBuild b;int sum=0;if(model!=null&&Builds.TryGetValue(model,out b)){for(int i=0;i<RmBuild.Parts;i++)for(int n=1;n<=b.Own[i];n++)sum+=RmTune.Price((RmPart)i,n);foreach(RmUpgrade u in RmStock.All)if(b.HasUp(u.Id))sum+=u.Price;sum+=RmTune.Extras(b);}return sum/3;}
  public static float Worn(float metres){return metres>0f?1f-.33f*Mathf.Clamp01(metres/300000f):1f;}
  public static float Hot(float bounty){return bounty>0f?Mathf.Max(.5f,1f/(1f+bounty/20000f)):1f;}
  public int Worth(string model,int price,float metres){double w=Math.Max(0,price)*.5*Worn(metres)*Hot(Wanted(model))+Parts(model);return (int)Math.Min(MostCash,Math.Floor(w/10.0)*10.0);}
  // v21: what the player's REP takes off cars and parts (0-.15; RacerMode sets it, it isn't in the file).
  public float Off;public static float RepOff(int rep){return Math.Max(0,Math.Min(15,rep/1000))/100f;}
  public int Price(RmPart p,int level){return Less(RmTune.Price(p,level));}public int KitPrice(int place,int n){return Less(RmTune.KitPrice(place,n));}public int TyrePrice(RmTyre t){return Less(RmTune.TyrePrice(t));}public int SpinPrice(int n){return Less(RmSpin.Price(n));}
  int Less(int n){return Off>0f?Mathf.RoundToInt(n*(1f-Mathf.Min(Off,.5f))/10f)*10:n;}
  // The car a player without any starts with: the cheapest of the lowest class there is, on four wheels if there is one. Its place; -1: there are no cars.
  public static int First(IList<CarFacts> all){int best=-1;long worst=long.MaxValue;for(int i=0;i<all.Count;i++){CarFacts f=all[i];if(f==null)continue;long k=(f.Bike?1L<<40:0L)+((long)Math.Max(0,f.Class)<<33)+Math.Max(0,f.Price);if(k<worst){worst=k;best=i;}}return best;}
  // A copy to work on; Keep puts it back. (Parts bolted on while they were free come off once they are not: or the next change of paint would be charged for them.)
  public RmBuild For(string model){RmBuild b;if(!string.IsNullOrEmpty(model)&&model==Lent)return new RmBuild{Model=model}; /* (on a test drive: as the shop has it, whatever it looked like when it was theirs) */if(!Builds.TryGetValue(model??"",out b))return new RmBuild{Model=model??""};b=b.Copy();if(!Free){for(int i=0;i<RmBuild.Parts;i++){b.Fit[i]=Math.Min(b.Fit[i],b.Own[i]);b.Named[i]=b.Up((RmPart)i,false);}b.Tyre=b.On(false);for(int i=0;i<RmLook.Kits;i++)b.Look[(Lk)(RmLook.KitFrom+i)]=b.Kit(i,false);b.Look[Lk.Spin]=b.Spin(false);}return b;}
  // What the parts bolted on in the draft still cost.
  public int Cost(RmBuild b){if(Free)return 0;int sum=0;for(int i=0;i<RmBuild.Parts;i++){if(b.Named[i]>0){if(!b.HasUp(b.Named[i]))sum+=Less(RmStock.Of(b.Named[i]).Price);}else for(int n=b.Own[i]+1;n<=b.Fit[i];n++)sum+=Price((RmPart)i,n);}if(!b.HasTyre(b.Tyre))sum+=TyrePrice(b.Tyre);for(int i=0;i<RmLook.Kits;i++){int n=b.Kit(i,true);if(!b.HasKit(i,n))sum+=KitPrice(i,n);}if(!b.HasSpin(b.Spin(true)))sum+=SpinPrice(b.Spin(true));return sum;}
  public bool Keep(RmBuild draft){int cost=Cost(draft);if(cost>Cash)return false;draft.Clean();Cash-=cost;if(!Free){for(int i=0;i<RmBuild.Parts;i++)if(draft.Named[i]>0)draft.Fit[i]=Math.Min(draft.Fit[i],draft.Own[i]); /* (under a part with a name nothing else is paid for) */draft.Own_();}Builds[draft.Model]=draft.Copy();return true;}
  // Left without paying: the colours and the set-up stay, unpaid parts go back on the shelf.
  public void Leave(RmBuild draft){if(!Free)for(int i=0;i<RmBuild.Parts;i++)if(draft.Named[i]>0&&!draft.HasUp(draft.Named[i])){RmBuild was;draft.Named[i]=Builds.TryGetValue(draft.Model,out was)?was.Up((RmPart)i,false):0;}
   if(!Free)for(int i=0;i<RmBuild.Parts;i++)if(draft.Fit[i]>draft.Own[i]){RmBuild was;draft.Fit[i]=Builds.TryGetValue(draft.Model,out was)?Math.Min(was.Fit[i],was.Own[i]):0;}
   if(!Free){RmBuild was;Builds.TryGetValue(draft.Model,out was);if(!draft.HasTyre(draft.Tyre))draft.Tyre=was!=null?was.On(false):RmTyre.Road;for(int i=0;i<RmLook.Kits;i++)if(!draft.HasKit(i,draft.Kit(i,true)))draft.Look[(Lk)(RmLook.KitFrom+i)]=was!=null?was.Kit(i,false):0;if(!draft.HasSpin(draft.Spin(true)))draft.Look[Lk.Spin]=was!=null?was.Spin(false):0;}Keep(draft);}
  // v23: an upgrade bought at a car shop, at what that shop asks, and bolted on at once. False: it is theirs already, or too dear; nothing has changed then.
  public bool BuyUp(string model,int id,int price){RmUpgrade u=RmStock.Of(id);if(u==null||id>RmStock.Count||string.IsNullOrEmpty(model)||model==Lent)return false; /* (what the hidden signs bring isn't for sale) */RmBuild b=For(model);if(!Free){if(b.HasUp(id)||!Spend(price))return false;b.GetUp(id);}b.Named[(int)u.Slot]=id;b.Clean();Builds[model]=b;return true;}
  public void Pay(int prize){if(prize<=0)return;Cash=Math.Min(MostCash,Cash+prize);Earned=Math.Min(MostCash,Earned+prize);}
  public RmGarage Copy(){RmGarage g=new RmGarage{Cash=Cash,Earned=Earned,Free=Free};foreach(KeyValuePair<string,RmBuild> p in Builds)g.Builds[p.Key]=p.Value.Copy();g.AllCars=AllCars;g.Off=Off;g.Loan=Loan;foreach(KeyValuePair<string,int> p in Taken)g.Taken[p.Key]=p.Value;foreach(string n in Owned)g.Owned.Add(n);foreach(KeyValuePair<string,float> p in Bounty)g.Bounty[p.Key]=p.Value;g.Styles.AddRange(Styles);g.Preps.AddRange(Preps);return g;}
  // v22: looks and set-ups the player has put by, for any car: a name and a line of text (RmStyles). No name twice.
  public const int MostKept=24;public readonly List<KeyValuePair<string,string>> Styles=new List<KeyValuePair<string,string>>(),Preps=new List<KeyValuePair<string,string>>();
  public static string Named(string s){System.Text.StringBuilder b=new System.Text.StringBuilder();if(s!=null)foreach(char c in s)if(c>=' '&&c!='|'&&b.Length<24&&!(c==' '&&b.Length==0))b.Append(c);return b.ToString().TrimEnd(' ');}
  public static bool Put(List<KeyValuePair<string,string>> l,string name,string text){name=Named(name);if(name.Length==0||string.IsNullOrEmpty(text)||text.Length>600||text.IndexOf('\n')>=0||text.IndexOf('\r')>=0)return false;for(int i=0;i<l.Count;i++)if(string.Equals(l[i].Key,name,StringComparison.OrdinalIgnoreCase)){l[i]=new KeyValuePair<string,string>(name,text);return true;}if(l.Count>=MostKept)return false;l.Add(new KeyValuePair<string,string>(name,text));return true;}

  // ---- the file: key=value lines; "build=<model>" starts a car, the lines after it are its own ----
  static string N(float v){return v.ToString("0.####",CultureInfo.InvariantCulture);}
  static string L(int[] v){string[] s=new string[v.Length];for(int i=0;i<s.Length;i++)s[i]=v[i].ToString(CultureInfo.InvariantCulture);return string.Join(",",s);}
  static string L(params float[] v){string[] s=new string[v.Length];for(int i=0;i<s.Length;i++)s[i]=N(v[i]);return string.Join(",",s);}
  public string[] Write(){List<string> o=new List<string>{"version=1","cash="+Cash.ToString(CultureInfo.InvariantCulture),"earned="+Earned.ToString(CultureInfo.InvariantCulture),"free="+(Free?1:0),"allcars="+(AllCars?1:0)};
   {List<string> c=new List<string>(Owned);c.Sort(StringComparer.Ordinal);foreach(string n in c)o.Add("car="+n);c=new List<string>(Bounty.Keys);c.Sort(StringComparer.Ordinal);foreach(string n in c)if(Bounty[n]>=1f)o.Add("bounty="+N(Bounty[n])+","+n);c=new List<string>(Taken.Keys);c.Sort(StringComparer.Ordinal);foreach(string n in c)o.Add("taken="+Taken[n].ToString(CultureInfo.InvariantCulture)+","+n);if(Loan.Length>0)o.Add("loan="+Loan);} /* (before the first build=) */
   foreach(KeyValuePair<string,string> p in Styles)o.Add("style="+p.Key+"|"+p.Value);foreach(KeyValuePair<string,string> p in Preps)o.Add("prep="+p.Key+"|"+p.Value); /* (before the first build= too: v21 would take what stands after one for that car's) */
   List<string> names=new List<string>(Builds.Keys);names.Sort(StringComparer.Ordinal);foreach(string n in names){RmBuild b=Builds[n];if(b.Stock||n.Length==0)continue;
    o.Add("build="+n);o.Add("own="+L(b.Own));o.Add("fit="+L(b.Fit));o.Add("setup="+L(b.Gear,b.Balance,b.Bias,b.Ride));o.Add("paint="+L(b.Painted?1f:0f,b.Hue,b.Sat,b.Val));o.Add("finish="+L((int)b.Finish,b.Hue2));o.Add("glow="+L(b.Glow,b.GlowHue));o.Add("smoke="+L(b.Smoke,b.SmokeHue));o.Add("flame="+L(b.Flame,b.FlameHue,b.FlameSat));
    {int up=0;foreach(int k in b.Named)up|=k;foreach(int k in b.Got)up|=k;if(up!=0){o.Add("named="+L(b.Named));o.Add("got="+L(b.Got));}}string look=b.Look.Write();if(look.Length>0)o.Add("look="+look);int kit=0;foreach(int k in b.KitOwn)kit|=k;if(kit!=0){int last=b.KitOwn.Length;while(b.KitOwn[last-1]==0)last--;int[] had=new int[last];Array.Copy(b.KitOwn,had,last);o.Add("kit="+L(had));}if(b.Tyre!=RmTyre.Road||b.Tyres!=1)o.Add("tyre="+L((int)b.Tyre,b.Tyres));if(b.Spins!=0)o.Add("spins="+L(b.Spins));if(b.Height!=0f||b.Damp!=0f||b.Lock!=0f||b.Wing!=0f||b.Press!=0f)o.Add("setup2="+L(b.Height,b.Damp,b.Lock,b.Wing,b.Press));}
   return o.ToArray();}
  // Anything missing, unknown or spoilt is left at its default; nothing throws.
  public static RmGarage Read(string[] lines){RmGarage g=new RmGarage();if(lines==null)return g;RmBuild b=null;
   foreach(string l in lines){if(l==null)continue;int e=l.IndexOf('=');if(e<1)continue;string k=l.Substring(0,e).Trim(),v=l.Substring(e+1).Trim();
    if(k=="build"){b=null;if(v.Length>0&&g.Builds.Count<4096){b=new RmBuild{Model=v};g.Builds[v]=b;}continue;}
    if(k=="look"){if(b!=null)b.Look=RmLook.Read(v);continue;}if(k=="style"||k=="prep"){int c=v.IndexOf('|');if(c>0)Put(k=="style"?g.Styles:g.Preps,v.Substring(0,c),v.Substring(c+1).Trim());continue;}
    float[] f=F(v);if(k=="cash"){g.Cash=(int)Mathf.Clamp(At(f,0,Start),0f,MostCash);continue;}if(k=="earned"){g.Earned=(int)Mathf.Clamp(At(f,0,0f),0f,MostCash);continue;}if(k=="free"){g.Free=v=="1";continue;}if(k=="allcars"){g.Old=false;g.AllCars=v=="1";continue;}if(k=="car"){if(v.Length>0&&g.Owned.Count<4096)g.Owned.Add(v);continue;}if(k=="loan"){g.Loan=v;continue;}if(k=="taken"){int c=v.IndexOf(',');if(c>0&&c<v.Length-1&&g.Taken.Count<4096)g.Taken[v.Substring(c+1)]=(int)Mathf.Clamp(At(F(v.Substring(0,c)),0,0f),0f,MostTaken-1);continue;}if(k=="bounty"){int c=v.IndexOf(',');if(c>0&&c<v.Length-1&&g.Bounty.Count<4096)g.Bounty[v.Substring(c+1)]=Mathf.Clamp(At(F(v.Substring(0,c)),0,0f),0f,1e6f);continue;}
    if(b==null)continue;
    switch(k){case "own":I(f,b.Own);break;case "fit":I(f,b.Fit);break;case "named":for(int i=0;i<b.Named.Length;i++)b.Named[i]=(int)Mathf.Clamp(At(f,i,0f),0f,RmStock.Count+RmStock.Rare.Length);break;case "got":for(int i=0;i<b.Got.Length;i++)b.Got[i]=(int)Mathf.Clamp(At(f,i,0f),0f,1048575f);break;case "setup":b.Gear=At(f,0,0f);b.Balance=At(f,1,0f);b.Bias=At(f,2,0f);b.Ride=At(f,3,0f);break;
     case "kit":for(int i=0;i<b.KitOwn.Length;i++)b.KitOwn[i]=(int)Mathf.Clamp(At(f,i,0f),0f,1048575f);break;case "tyre":b.Tyre=(RmTyre)(int)Mathf.Clamp(At(f,0,0f),0f,31f);b.Tyres=(int)Mathf.Clamp(At(f,1,1f),0f,255f);break;case "setup2":b.Height=At(f,0,0f);b.Damp=At(f,1,0f);b.Lock=At(f,2,0f);b.Wing=At(f,3,0f);b.Press=At(f,4,0f);break;
     case "spins":b.Spins=(int)Mathf.Clamp(At(f,0,0f),0f,65535f);break;
     case "paint":b.Painted=At(f,0,0f)>.5f;b.Hue=At(f,1,b.Hue);b.Sat=At(f,2,b.Sat);b.Val=At(f,3,b.Val);break;case "finish":b.Finish=(RmFinish)(int)At(f,0,0f);b.Hue2=At(f,1,b.Hue2);break;
     case "glow":b.Glow=(int)At(f,0,0f);b.GlowHue=At(f,1,b.GlowHue);break;case "smoke":b.Smoke=(int)At(f,0,0f);b.SmokeHue=At(f,1,b.SmokeHue);break;case "flame":b.Flame=(int)At(f,0,0f);b.FlameHue=At(f,1,b.FlameHue);b.FlameSat=At(f,2,b.FlameSat);break;}}
   foreach(RmBuild q in g.Builds.Values)q.Clean();return g;}
  static float[] F(string v){string[] p=v.Split(',');float[] f=new float[p.Length];for(int i=0;i<p.Length;i++){float x;f[i]=float.TryParse(p[i],NumberStyles.Float,CultureInfo.InvariantCulture,out x)&&Math.Abs(x)<1e9f?x:float.NaN;}return f;}
  static float At(float[] f,int i,float d){return i<f.Length&&!float.IsNaN(f[i])?f[i]:d;}
  static void I(float[] f,int[] into){for(int i=0;i<into.Length;i++)into[i]=(int)Mathf.Clamp(At(f,i,0f),0f,RmBuild.Most);}
 }
}
