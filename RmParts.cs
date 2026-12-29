using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using UnityEngine;
namespace CitiesStreetRacing {
 // v22: what is new about how a car is built - kinds of tyre, parts on the body, five more things to set up - and the sums round it:
 // the index of six figures, the set-up found for a purpose, how good a car looks, saved looks. Plain maths and text, no engine calls (VerifyV22Custom.cs).
 public enum RmTyre {Road,Sport,Slick,Rain,Drift,Dirt}
 public enum RmKit {Wing,Bonnet,Front,Sides,Roof,Wheels,Pipes}
 public enum RmPrep {Drag,Circuit,Rain,Dirt,Drift}
 public struct RmIndex {public float Pull,Top,Grip,Brakes,Slide,Rough;public int All;} // each 0-1; All: RmTune.Rating
 public static partial class RmTune {
  // ---- tyres ----
  public const int Treads=6;
  public static readonly string[] Tyres={"Road","Sport","Slick","Rain","Drift","Dirt"};
  public static readonly string[] TyreHow={"As the car comes. A bit of everything.","A little more grip on tarmac, and still fine in the wet.","The most grip there is, on dry tarmac. Hopeless in the rain and on grass.","Hardly notice the rain. A little less grip in the dry.","Slide early and slide long. Longer stops.","Grass and dirt hardly slow them. Less grip on tarmac."};
  //                                      grip   slide  brake  top    rough  rain
  static readonly float[][] Tread={new[]{ 1f,    1f,    1f,    1f,    1f,    1f},new[]{1.025f,1.02f,1.01f,1f,1.1f,1.15f},new[]{1.06f,1.04f,1.03f,1.002f,1.6f,1.9f},new[]{.975f,1f,.985f,.995f,.95f,.35f},new[]{.97f,.84f,.96f,1f,1.05f,1.1f},new[]{.96f,.98f,.97f,.985f,.4f,.8f}};
  static readonly int[] TyreCost={0,1500,4000,1800,1600,1800};
  public static int TyrePrice(RmTyre t){int i=(int)t;return i<0||i>=TyreCost.Length?0:TyreCost[i];}
  static float Hold(RmTyre t){return t==RmTyre.Sport?.015f:t==RmTyre.Slick?.03f:t==RmTyre.Road?0f:-.02f;} // (on the city's own engine)
  // What to wear: wet, dirt: how much of the road is (0-1).
  public static RmTyre TyreFor(float wet,float dirt){return dirt>.5f?RmTyre.Dirt:wet>.35f?RmTyre.Rain:RmTyre.Slick;}

  // ---- parts on the body ----
  // (v25: their names, prices and what they do: RmKitBook.cs)
  public static string[] Kits{get{return RmKitBook.KindNames;}}public static string[][] KitNames{get{return RmKitBook.Names;}}public static string[] KitHow{get{return RmKitBook.How;}}
  public static int KitMost(int place){return RmKitBook.Most(place);}
  public static int KitPrice(int place,int n){return RmKitBook.Price(place,n);}
  // What the tyres and body parts bought for a car came to.
  public static int Extras(RmBuild b){int sum=0;for(int i=1;i<Treads;i++)if(b.HasTyre((RmTyre)i))sum+=TyreCost[i];for(int p=0;p<RmLook.Kits;p++)for(int n=1;n<=RmKitBook.Most(p);n++)if(b.HasKit(p,n))sum+=RmKitBook.Price(p,n);for(int n=1;n<=RmSpin.Most;n++)if(b.HasSpin(n))sum+=RmSpin.Price(n);return sum;}
  // How much what is bolted on presses it down; without any there is no wing to set.
  public static float Presses(RmBuild b,bool free){float d=0f;for(int p=0;p<RmLook.Kits;p++){int n=b.Kit(p,free);if(n>0)d+=RmKitBook.Do(p,n)[0];}return d;}
  // The new part of Apply: body, tyres, differential, turbo, the five new sliders. An untouched build changes nothing.
  static void Fine(RmSpec s,RmBuild b,bool free){float down=0f;if(!s.Bike)for(int p=0;p<RmLook.Kits;p++){int n=b.Kit(p,free);if(n<=0)continue;float[] k=RmKitBook.Do(p,n);down+=k[0];s.Top*=k[1];s.Accel*=k[2];s.Mass*=k[3];}if(down>0f)s.Down=Mathf.Min(.3f,s.Down+down);
   int diff=b.Level(RmPart.Diff,free),turbo=b.Level(RmPart.Turbo,free);if(diff>0){s.Bite*=diff==1?1.02f:diff==2?1.04f:1.07f;s.Loose=Mathf.Min(1.2f,s.Loose+.04f*diff);float l=b.Lock;s.Bite*=1f+.03f*l;s.Loose=Mathf.Clamp(s.Loose+.2f*l,0f,1.2f);s.Angle*=1f+.06f*l;s.Steer*=1f-.03f*l;}if(turbo>0)s.Lag=turbo==1?.25f:turbo==2?.4f:.6f;
   RmTyre t=b.On(free);if(t!=RmTyre.Road){float[] q=Tread[(int)t];s.Grip*=q[0];s.Slide*=q[1];s.Brake*=q[2];s.Top*=q[3];s.Rough*=q[4];s.Rain*=q[5];}
   float h=b.Height,d=b.Damp,w=b.Wing,a=b.Press;if(h!=0f){if(!s.Bike)s.Low=h<0f?-.06f*h:-.05f*h;s.Grip*=1f-.015f*h;s.Sway*=1f+.2f*h;s.Rough*=1f-.2f*h;s.Landing*=1f-.15f*h;s.Hop*=1f+.05f*h;}
   if(d!=0f){s.Sway*=1f-.2f*d;s.Steer*=1f+.04f*d;s.Rough*=1f+.1f*d;s.Landing*=1f-.15f*d;}if(w!=0f&&down>0f){s.Down*=1f+.5f*w;s.Top*=1f-.012f*w;}if(a!=0f){s.Grip*=1f-.015f*a;s.Top*=1f+.006f*a;s.Steer*=1f+.03f*a;s.Slide*=1f-.03f*a;}
   for(int p=0;p<RmBuild.Parts;p++){int up=b.Up((RmPart)p,free);if(up==0)continue;float[] m=RmStock.Of(up).M;s.Lag*=m[16];s.Rain*=m[17];if(m[18]>0f)s.Down=Mathf.Min(.3f,s.Down+m[18]);s.Bite*=m[19];s.Sway*=m[20];}}

  // ---- the index: six figures and the one they come to ----
  public static readonly string[] IndexNames={"Pull","Top speed","Grip","Brakes","Drift","Off road"};
  public static RmIndex Index(RmSpec s){return new RmIndex{Pull=Mathf.Clamp01((s.Accel-A0)/A1),Grip=Mathf.Clamp01((s.Grip-G0)/G1),Top=Mathf.Clamp01((s.Top-T0)/T1),Brakes=Mathf.Clamp01((s.Brake-B0)/B1),Slide=Mathf.Clamp01((s.Angle-.3f)/.45f),Rough=Mathf.Clamp01((1.6f-s.Rough)/1.2f),All=Rating(s)};}

  // ---- the others' cars: what is drawn on them ---- (from a draw of its own, made of what was rolled: whatever is rolled after it stays as in v21)
  static void Adorn(RmBuild b,float want){System.Random r=new System.Random(unchecked((int)(b.Hue*9999991f)*31+(int)(b.GlowHue*999983f)));
   float more=(want-2f)*3f;if(more>0f)for(int i=RmBuild.Old;i<RmBuild.Parts;i++)b.Own[i]=b.Fit[i]=Mathf.Clamp(Mathf.FloorToInt(more+(float)r.NextDouble()),0,3);
   b.Tyre=want>2.6f?RmTyre.Slick:want>1.5f?RmTyre.Sport:RmTyre.Road;b.Tyres=1|1<<(int)b.Tyre;RmLook l=b.Look;Func<double> n=r.NextDouble;
   if(n()<.75){l[Lk.Design]=1+r.Next(17);float h=(float)n();bool plain=r.Next(3)==0;l[Lk.H1]=h;l[Lk.S1]=plain?0f:.85f;l[Lk.V1]=plain?.95f:.9f;l[Lk.H2]=Mathf.Repeat(h+.5f,1f);l[Lk.S2]=.9f;l[Lk.V2]=1f;}else r.Next();
   if(n()<.3){l[Lk.Wrap]=1f;l[Lk.Coat]=r.Next(5);Based(b);}if(n()<.6){l[Lk.Number]=1+r.Next(99);l[Lk.Round]=r.Next(4);}l[Lk.Tint]=r.Next(4);if(l.At(Lk.Design)==11||l.At(Lk.Design)==16)l[Lk.Second]=0f;
   if(n()*4f<want)l[Lk.Wing]=1+r.Next(6);if(n()*5f<want)l[Lk.Front]=1+r.Next(2);if(n()*5f<want)l[Lk.Sides]=1+r.Next(2);if(n()<.4)l[Lk.Wheels]=1+r.Next(6);if(n()*6f<want)l[Lk.Bonnet]=1+r.Next(3);if(n()<.4)l[Lk.Pipes]=1+r.Next(3);l[Lk.KitIs]=r.Next(2);l[Lk.RimIs]=r.Next(3);
   if(n()<.4){l[Lk.Glow]=1+r.Next(6);l[Lk.GlowHue]=(float)n();l[Lk.GlowRate]=.2f+.6f*(float)n();}if(n()<.3)l.HeadAt=1+r.Next(5);l[Lk.Horn]=r.Next(8);More_(l,want,unchecked((int)(b.Hue*7654321f)*17+(int)(b.Hue2*1234567f)));b.Own_();}
  // v25: and any of the hundred of each kind, by a draw of its own again.
  static void More_(RmLook l,float want,int seed){System.Random r=new System.Random(seed);for(int k=0;k<RmKitBook.Kinds;k++){Lk at=(Lk)(RmLook.KitFrom+k);int n=RmKitBook.Old(k)+1+r.Next(RmKitBook.Most(k)-RmKitBook.Old(k));bool swap=r.NextDouble()<.7,add=r.NextDouble()*6f<want;if(k<RmKitBook.Nose&&k!=RmKitBook.Roof?l.At(at)>0&&swap:add)l[at]=n;}l[Lk.BodyIs]=r.Next(4)==0?1f:0f;if(r.NextDouble()<.12){l[Lk.Spin]=1+r.Next(RmSpin.Most);l[Lk.SpinIs]=r.Next(3);}}
  // A wrap in the car's own mixed colour (a boss, a mate: theirs is given after the car was rolled).
  public static void Based(RmBuild b){b.Look[Lk.H0]=b.Hue;b.Look[Lk.S0]=b.Sat;b.Look[Lk.V0]=b.Val;}
  // A driver with a name wears the same on every day: n, their number.
  public static void Named(RmBuild b,int n){RmLook l=b.Look;int[] looks={11,1,9,12,2,13,10,14,5,16,6,17,15,4,8,3,7};l[Lk.Wrap]=1f;Based(b);l[Lk.Coat]=n%5;l[Lk.Design]=looks[((n%17)+17)%17];l[Lk.H1]=Mathf.Repeat(b.Hue+(n%3==0?.5f:n%3==1?.08f:.33f),1f);l[Lk.S1]=n%4==0?0f:.9f;l[Lk.V1]=n%4==0?.96f:.95f;l[Lk.H2]=Mathf.Repeat(b.Hue+.12f,1f);l[Lk.S2]=.85f;l[Lk.V2]=1f;l[Lk.Number]=(n*37+7)%99+1;l[Lk.Round]=n%4;l[Lk.Tint]=1+n%3;l[Lk.Horn]=n%8;b.Own_();}

  // ---- set up for a purpose ----
  public static readonly string[] Goals={"Drag","Circuit","Rain","Dirt","Drift"};
  static readonly float[] ways={300f,120f,520f,80f,220f,150f},bends={60f,25f,110f,18f,45f,30f},turns={1.57f,1.57f,1.05f,2.1f,1.57f,1.57f};
  // How long it takes over a made-up mile that is like that (s); drifting: the less the better it slides. A sketch of the car, not the car: quick enough to try hundreds.
  public static float Time(RmSpec s,RmPrep g){if(g==RmPrep.Drift)return 10f-2.4f*s.Angle-.9f*s.Loose+1.1f*s.Slide-.05f*Mathf.Min(s.Accel,12f)-.25f*s.Steer;
   float wet=g==RmPrep.Rain?1f-.22f*Mathf.Clamp(s.Rain,0f,2f):1f,road=g==RmPrep.Dirt?Mathf.Clamp(1f-.2f*s.Rough,.2f,1.2f):1f,grip=Mathf.Max(1f,s.Grip*wet*road),stop=Mathf.Max(1f,s.Brake*wet*road),drag=road<.95f?(1f-road)*.5f:0f,most=grip*(s.Drive==RmDrive.All?.95f:s.Drive==RmDrive.Rear?.72f-.1f*s.Loose:.5f)*s.Bite,top=Mathf.Max(5f,s.Top),t=0f,v=0f;const float dt=.05f;
   if(g==RmPrep.Drag){float x=0f,spool=.2f;while(x<800f&&t<120f){float a=Push(s,v,top,most,ref spool,dt)-(v>16f?drag*v:0f);v+=a*dt;x+=v*dt;t+=dt;}return t-(x-800f)/Mathf.Max(1f,v);}
   for(int k=0;k<ways.Length;k++){float r=bends[k],q=grip*r,into=Mathf.Min(top,Mathf.Sqrt(q/Mathf.Max(.2f,1f-q*s.Down/3600f))),x=0f,spool=.6f;while(x<ways[k]&&t<600f){float left=ways[k]-x;if(v*v-into*into>2f*stop*left)v=Mathf.Max(into,v-stop*dt);else v+=(Push(s,v,top,most,ref spool,dt)-(v>16f?drag*v:0f))*dt;x+=Mathf.Max(.5f,v)*dt;t+=dt;}v=Mathf.Min(v,into);t+=turns[k]*r/Mathf.Max(3f,v)+.16f/Mathf.Max(.3f,s.Steer);}return t;}
  static float Push(RmSpec s,float v,float top,float most,ref float spool,float dt){float x=v/top,a=s.Accel*(1f-x*x);if(s.Lag>0f){spool=Mathf.MoveTowards(spool,1f,dt/s.Lag);a*=1f-.22f*(1f-spool);}return a>most?most+(a-most)*.35f:a;}
  static readonly float[] tries={0f,-1f,-.5f,.5f,1f};
  static float Slider(RmBuild b,int k,float v,bool set){switch(k){case 0:if(set)b.Gear=v;return b.Gear;case 1:if(set)b.Balance=v;return b.Balance;case 2:if(set)b.Bias=v;return b.Bias;case 3:if(set)b.Ride=v;return b.Ride;case 4:if(set)b.Height=v;return b.Height;case 5:if(set)b.Damp=v;return b.Damp;case 6:if(set)b.Lock=v;return b.Lock;case 7:if(set)b.Wing=v;return b.Wing;default:if(set)b.Press=v;return b.Press;}}
  static readonly string[] lowWords={"longer gears","planted","brakes to the rear","soft springs","low","soft dampers","an open differential","a flat wing","soft tyres"},highWords={"shorter gears","a loose tail","brakes to the front","stiff springs","high","stiff dampers","a locked differential","a steep wing","hard tyres"};
  // Sets b up for g: the sliders, and the best kind of tyre that is the player's (free: any). fresh: the car's own numbers, made anew each time. A line that says what was done and what it brings comes back.
  public static string SetUp(RmBuild b,RmPrep g,bool free,Func<RmSpec> fresh){Func<float> now=()=>Time(Apply(fresh(),b,free),g);float was=now(),best=was;RmTyre worn=b.On(free);b.Tyre=worn;for(int i=0;i<Treads;i++)if(free||b.HasTyre((RmTyre)i)){b.Tyre=(RmTyre)i;float t=now();if(t<best-1e-4f){best=t;worn=b.Tyre;}}b.Tyre=worn;
   // (from the middle, so that nothing stays askew that brings nothing)
   for(int k=0;k<9;k++)Slider(b,k,0f,true);best=now();bool diff=b.Level(RmPart.Diff,free)>0,wings=Presses(b,free)>0f;for(int round=0;round<2;round++)for(int k=0;k<9;k++){if(k==6&&!diff||k==7&&!wings)continue;float keep=Slider(b,k,0f,false);foreach(float v in tries){if(v==keep)continue;Slider(b,k,v,true);float t=now();if(t<best-2e-4f){best=t;keep=v;}}Slider(b,k,keep,true);}
   StringBuilder o=new StringBuilder(Goals[(int)g]);o.Append(": ");int said=0;for(int k=0;k<9&&said<4;k++){float v=Slider(b,k,0f,false);if(v==0f)continue;if(said++>0)o.Append(", ");o.Append(v<0f?lowWords[k]:highWords[k]);}if(said>0)o.Append(", ");o.Append(Tyres[(int)b.Tyre].ToLowerInvariant()).Append(" tyres.");
   float won=(was-best)/Mathf.Max(1f,was)*100f;if(g==RmPrep.Drift)o.Append(won>.05f?" It slides sooner and further.":" That is how it was.");else o.Append(won>.05f?" About "+won.ToString("0.0",CultureInfo.InvariantCulture)+"% quicker than it was.":" It can't be quicker with what you have.");return o.ToString();}

  // ---- a night with a limit ---- (v22: a race for cars up to a number)
  // The number: a little over what the car is as it comes, by the day, so that one with a lot bolted on has to leave something at home.
  public static int Limit(int stock,uint day){uint h=unchecked(day*2654435761u);h^=h>>15;return Mathf.Clamp((stock+20+(int)(h%7u)*10+5)/10*10,120,999);}
  // The evenings it is on: about one in three.
  public static bool LimitDay(uint day){uint h=unchecked((day+17u)*2246822519u);h^=h>>13;return h%3u==0u;}
  // Which one part, down by how much, brings the car nearest under the limit (null: it is under it, or no single part does).
  public static string TakeOff(RmBuild b,int limit,bool free,Func<RmSpec> fresh){if(Rating(Apply(fresh(),b,free))<=limit)return null;string say=null;int near=-1;RmBuild t=b.Copy();for(int i=0;i<RmBuild.Parts;i++){int fit=t.Fit[i],up=t.Named[i];t.Named[i]=0;for(int n=Math.Min(b.Level((RmPart)i,free)-1,free?3:b.Own[i]);n>=0;n--){t.Fit[i]=n;int r=Rating(Apply(fresh(),t,free));if(r<=limit){if(r>near){near=r;say=n==0?"take the "+Names[i].ToLowerInvariant()+" part off":Names[i].ToLowerInvariant()+" down to "+Levels[n].ToLowerInvariant();}break;}}t.Fit[i]=fit;t.Named[i]=up;}return say;}

  // ---- a sleeper ---- looks as it came, full of race parts
  public static bool Sleeper(RmBuild b,bool free){return b!=null&&b.Look.Plain&&!b.Painted&&b.Finish==RmFinish.Factory&&b.Glow!=1&&b.Mean(free)>=1.5f;}

  // ---- style points ---- what the player has made of a car's looks, 0-100.
  public static int Style(RmBuild b){if(b==null)return 0;RmLook l=b.Look;float p=0f;bool wrap=l.At(Lk.Wrap)==1,own=wrap||b.Painted;if(own)p+=8f;if(wrap)p+=5f;if(wrap&&l.At(Lk.Coat)>0||b.Finish>=RmFinish.Pearl)p+=3f;int d=l.At(Lk.Design),e=l.At(Lk.Second);if(d>0)p+=12f;if(e>0&&e!=d)p+=5f;if(l.At(Lk.Number)>=0)p+=4f;if(l.Plate.Length>0)p+=3f;if(l.Door.Length>0)p+=3f;if(l.At(Lk.Tint)>0)p+=4f;
   for(int i=0;i<RmLook.Kits;i++)if(b.Kit(i,true)>0)p+=i==0?7f:5f;if(b.Spin(true)>0)p+=5f;if(b.Glow==1)p+=4f;if(l.At(Lk.Glow)>0&&b.Glow!=2)p+=3f;if(l[Lk.HeadSat]>0f)p+=2f;if(b.Smoke==1||l.At(Lk.Smoke)>0)p+=2f;if(b.Flame==1)p+=2f;
   // colours that go together: the body's with those drawn on it and the light under it
   if(own){float hue=wrap?l[Lk.H0]:b.Hue,sat=wrap?l[Lk.S0]:b.Sat,fit=0f,of=0f;if(d>0){fit+=Go(hue,sat,l[Lk.H1],l[Lk.S1]);of+=1f;}if(b.Glow==1){fit+=Go(hue,sat,b.GlowHue,1f);of+=1f;}if(b.Kit(0,true)>0||b.Kit(2,true)>0){fit+=l.At(Lk.KitIs)==2?Go(hue,sat,l[Lk.KitH],l[Lk.KitS]):1f;of+=1f;}if(of>0f)p+=12f*fit/of;}
   return Mathf.Clamp(Mathf.RoundToInt(p),0,100);}
  // Two hues that suit each other (1), or fight (0): near, opposite, a third apart; black, white and grey go with everything.
  static float Go(float a,float sa,float b,float sb){if(sa<.2f||sb<.2f)return 1f;float d=Mathf.Abs(a-b)%1f;if(d>.5f)d=1f-d;return d<.07f||d>.42f?1f:Mathf.Abs(d-.333f)<.04f?.8f:d<.14f?.5f:.1f;}
  public static string StyleWord(int p){return p<15?"As it came":p<35?"A start":p<55?"Turns heads":p<70?"Stands out":p<85?"Crowds love it":"A show car";}
 }
 // Looks and set-ups as text: kept in the garage's file, handed to a friend.
 public static class RmStyles {
  static string N(float v){return v.ToString("0.####",CultureInfo.InvariantCulture);}
  // Everything that is looks: the table's, then paint, light, smoke and nitro.
  public static string Pack(RmBuild b){string l=b.Look.Write(false);StringBuilder o=new StringBuilder(l);if(l.Length>0)o.Append(';');o.Append("p:").Append(b.Painted?1:0);foreach(float f in new[]{b.Hue,b.Sat,b.Val,(float)(int)b.Finish,b.Hue2,b.Glow,b.GlowHue,b.Smoke,b.SmokeHue,b.Flame,b.FlameHue,b.FlameSat})o.Append(',').Append(N(f));return o.ToString();}
  // Put on another car: its body parts are tried on, and paid for like any other. What makes no sense stays as it was.
  public static void Put(string text,RmBuild b){if(string.IsNullOrEmpty(text))return;RmLook had=b.Look;b.Look=RmLook.Read(text);Array.Copy(had.V,(int)Lk.Shift,b.Look.V,(int)Lk.Shift,(int)Lk.Count-(int)Lk.Shift);foreach(string part in text.Split(';')){if(!part.StartsWith("p:",StringComparison.Ordinal))continue;string[] q=part.Substring(2).Split(',');float[] f=new float[13];bool[] ok=new bool[13];for(int i=0;i<13&&i<q.Length;i++)ok[i]=float.TryParse(q[i],NumberStyles.Float,CultureInfo.InvariantCulture,out f[i])&&Math.Abs(f[i])<1e6f;
     if(ok[0])b.Painted=f[0]>.5f;if(ok[1])b.Hue=f[1];if(ok[2])b.Sat=f[2];if(ok[3])b.Val=f[3];if(ok[4])b.Finish=(RmFinish)(int)f[4];if(ok[5])b.Hue2=f[5];if(ok[6])b.Glow=(int)f[6];if(ok[7])b.GlowHue=f[7];if(ok[8])b.Smoke=(int)f[8];if(ok[9])b.SmokeHue=f[9];if(ok[10])b.Flame=(int)f[10];if(ok[11])b.FlameHue=f[11];if(ok[12])b.FlameSat=f[12];break;}b.Clean();if(b.Finish==RmFinish.Gloss)b.Finish=RmFinish.Factory; /* (all the garage offers) */}
  // The colours a kept look is shown by: body, first and second of what is drawn on it, light.
  public static Color[] Dots(string text){RmBuild b=new RmBuild();Put(text,b);Color grey=new Color(.55f,.56f,.6f);return new[]{b.Paint(grey,0f),b.Look.At(Lk.Design)>0?b.Look.Col(1):b.Paint(grey,0f),b.Look.At(Lk.Design)>0?b.Look.Col(2):b.Paint(grey,0f),b.Glow==1?Color.HSVToRGB(b.GlowHue,.92f,1f):grey};}
  // A look to hand on: found again wherever it stands in what was copied.
  const string Sign="RaceLab look ";
  public static string Code(RmBuild b){return Sign+Pack(b);}
  public static bool FromCode(string s,out string text){text=null;if(string.IsNullOrEmpty(s)||s.Length>20000)return false;int i=s.IndexOf(Sign,StringComparison.OrdinalIgnoreCase);if(i<0)return false;i+=Sign.Length;int e=i;while(e<s.Length&&s[e]!='\n'&&s[e]!='\r'&&e-i<600)e++;string t=s.Substring(i,e-i).Trim();if(t.IndexOf(':')<1)return false;text=t;return true;}
  // A set-up: the nine sliders and the tyres.
  static readonly string[] prep={"gear","balance","bias","ride","height","damp","lock","wing","press"};
  public static string Prep(RmBuild b){float[] v={b.Gear,b.Balance,b.Bias,b.Ride,b.Height,b.Damp,b.Lock,b.Wing,b.Press};StringBuilder o=new StringBuilder("tyre:").Append((int)b.Tyre);for(int i=0;i<v.Length;i++)if(v[i]!=0f)o.Append(';').Append(prep[i]).Append(':').Append(N(v[i]));return o.ToString();}
  public static void PutPrep(string text,RmBuild b){if(string.IsNullOrEmpty(text))return;float[] v=new float[9];int tyre=(int)b.Tyre;foreach(string part in text.Split(';')){int c=part.IndexOf(':');float x;if(c<1||!float.TryParse(part.Substring(c+1),NumberStyles.Float,CultureInfo.InvariantCulture,out x)||float.IsNaN(x)||Math.Abs(x)>1000f)continue;string k=part.Substring(0,c).Trim();if(k=="tyre")tyre=(int)x;for(int i=0;i<9;i++)if(prep[i]==k)v[i]=x;}
   b.Gear=v[0];b.Balance=v[1];b.Bias=v[2];b.Ride=v[3];b.Height=v[4];b.Damp=v[5];b.Lock=v[6];b.Wing=v[7];b.Press=v[8];b.Tyre=(RmTyre)Mathf.Clamp(tyre,0,RmTune.Treads-1);b.Clean();}
 }
}
