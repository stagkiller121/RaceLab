using System;
using System.Collections.Generic;
using UnityEngine;
namespace CitiesStreetRacing {
 // v25, the graphics and the effects (user: "Add 3,4,5,7, Add all the effects"): what of them is numbers only. No engine calls
 // but Vector3 and Color: VerifyV25Wild.cs runs all of it. What the mode does with them: RacerModeWild.cs, RacerModeLens.cs,
 // RacerModeGleam.cs, RacerModePanels.cs.

 // ---- 3: drops and dirt on the lens ---- X, Y: on the picture, 0-1 (Y up); R: of the picture's height.
 public sealed class RmDrops {
  public struct D {public float X,Y,R,U,V,Age,Life,Seed;public bool Dirt,Snow;public float Left;} // v30. Snow: a flake; Left: how far it has run since its last bead
  // v30: what a drop that runs leaves behind it, as in the player's video: small beads in a line, gone within two seconds.
  public struct Bead {public float X,Y,R,Age;}public const int MostBeads=260;public const float BeadLife=1.9f;public readonly Bead[] Beads=new Bead[MostBeads];public int BeadN;
  void Trail(ref D d){Bead b=new Bead{X=d.X+(F()-.5f)*d.R*.25f,Y=d.Y+d.R*.7f,R=d.R*(.16f+.16f*F())};int at=BeadN;if(BeadN<MostBeads)BeadN++;else{at=0;for(int i=1;i<BeadN;i++)if(Beads[i].Age>Beads[at].Age)at=i;}Beads[at]=b;}
  public const int Most=110;public readonly D[] All=new D[Most];public int N;float owe,oweDirt;readonly System.Random r;
  public RmDrops(int seed){r=new System.Random(seed);}
  float F(){return (float)r.NextDouble();}
  void Add(bool dirt,bool snow=false){D d=new D{X=F(),Y=F(),Dirt=dirt,Snow=snow,Seed=F(),R=dirt?.006f+.018f*F()*F()+(F()<.16f?.022f+.03f*F():0f):snow?.007f+.02f*F()*F():.006f+.022f*F()*F(),Life=dirt?9f+9f*F():snow?2.6f+2.6f*F():1.6f+3.4f*F()};if(dirt)d.Y*=d.Y;int at=N;if(N<Most)N++;else{at=0;for(int i=1;i<N;i++)if(All[i].Age/All[i].Life>All[at].Age/All[at].Life)at=i;}All[at]=d;}
  // rain: 0-1 on the lens now; speed: m/s; dirt: how much is thrown up (0-1).
  float oweSnow;
  public void Step(float dt,float rain,float speed,float dirt,float snow=0f){if(!RmMath.Ok(rain))rain=0f;if(!RmMath.Ok(speed))speed=0f;if(!RmMath.Ok(dirt))dirt=0f;if(!RmMath.Ok(snow))snow=0f;if(!(dt>0f)||dt>.5f)return;rain=Mathf.Clamp01(rain);dirt=Mathf.Clamp01(dirt);owe+=rain<.03f?0f:rain*(9f+Math.Min(speed,60f)*.55f)*dt;oweDirt+=dirt*7f*dt;for(int k=0;k<8&&owe>=1f;k++){owe-=1f;Add(false);}for(int k=0;k<4&&oweDirt>=1f;k++){oweDirt-=1f;Add(true);}snow=Mathf.Clamp01(snow);oweSnow=Math.Min(oweSnow+(snow<.03f?0f:snow*(6f+Math.Min(speed,60f)*.35f)*dt),6f);for(int k=0;k<6&&oweSnow>=1f;k++){oweSnow-=1f;Add(false,true);}
   for(int i=BeadN-1;i>=0;i--){Beads[i].Age+=dt;if(Beads[i].Age>=BeadLife)Beads[i]=Beads[--BeadN];}owe=Math.Min(owe,2f);oweDirt=Math.Min(oweDirt,2f);
   float wind=Mathf.Clamp01((speed-12f)/40f);for(int i=N-1;i>=0;i--){D d=All[i];d.Age+=d.Dirt?dt*(1f+7f*rain):dt; /* (rain washes the dirt off) */
    if(d.Snow){d.X+=(d.X-.5f)*wind*.1f*dt;d.Y-=(.004f+.03f*(d.Age/d.Life))*(1f-wind)*dt;if(d.Age>=d.Life&&d.Seed<.4f){d.Snow=false;d.Age=0f;d.R*=.62f;d.Life=1.4f+F();d.U=d.V=0f;}} /* (it melts, and some of it runs) */
    else if(d.Dirt){if(d.R>.026f)d.Y-=.006f*(1f+2.5f*rain)*dt;} /* (the big ones slide) */
    else{float heavy=Mathf.Clamp01((d.R-.012f)/.014f),x=d.X-.5f,y=d.Y-.5f;float halt=.3f+.7f*Mathf.Clamp01(Mathf.Sin(d.Age*3.1f+d.Seed*40f)*2f+.6f),want=(-.05f-.42f*heavy)*halt;d.V=Mathf.MoveTowards(d.V,Mathf.Lerp(want,y*1.2f+.12f,wind)*(heavy>0f||wind>.2f?1f:.15f),dt*.7f);d.U=Mathf.MoveTowards(d.U,x*1.5f*wind+Mathf.Sin(d.Age*5f+d.Seed*20f)*.02f*heavy,dt*.9f);d.X+=d.U*dt;d.Y+=d.V*dt;if(heavy>.15f&&d.V<-.05f&&(d.Left-=d.V*-1f*dt)<=-.013f){d.Left=0f;Trail(ref d);}}
    if(d.Age>=d.Life||d.X<-.05f||d.X>1.05f||d.Y<-.05f||d.Y>1.05f){All[i]=All[--N];continue;}All[i]=d;}}
  // How much of one is there: it comes at once, and goes slowly.
  public static float Shown(D d){float t=d.Age/d.Life;return Mathf.Clamp01(d.Age*9f)*Mathf.Clamp01((1f-t)*(d.Dirt?2f:3.5f));}
  public void Clear(){N=BeadN=0;owe=oweDirt=oweSnow=0f;}
 }

 // ---- v30: cracks at the edge of the picture ---- damage: 0-1
 public static class RmCracks {public static float Of(float damage){return damage>.3f&&damage<=1.01f?.35f+.65f*Mathf.Clamp01((damage-.3f)/.55f):0f;}}

 // ---- 7: hot air ----
 public static class RmHeat {
  // How hard the road shimmers: only on hot, dry, bright days. degrees: the city's temperature (C).
  public static float Road(float degrees,float day,float rain){return Mathf.Clamp01((degrees-24f)/12f)*Mathf.Clamp01((day-.55f)*3f)*(rain>.02f?0f:1f);}
  // How hard it does behind an exhaust: at idle a little, under load more, on nitro most.
  public static float Pipe(float throttle,float rpm,bool nitro,bool electric){return electric?0f:nitro?1f:Mathf.Clamp01(.16f+.45f*throttle*rpm);}
  // How far a point of a patch is looked at away from where it is; u, v: -1 to 1 in the patch. Nothing at its rim, so that it has none.
  public static Vector2 Wave(float u,float v,float t,float seed){float rim=Mathf.Clamp01(1f-u*u)*Mathf.Clamp01(1f-v*v);return new Vector2(Mathf.Sin(v*9f-t*13f+seed)+.6f*Mathf.Sin(v*17f-t*21f+u*4f),.5f*Mathf.Sin(u*8f+t*9f+seed*2f)+.5f*Mathf.Sin(v*13f-t*17f))*(rim*rim);}
 }

 // ---- 4: light you can see ----
 public static class RmAir {
  // How much of a headlight's beam is seen from the side: dark: 0 day, 1 night; fog, rain: the city's (0-1).
  public static float Seen(float dark,float fog,float rain,bool snow){float d=Mathf.Clamp01((dark-.12f)*1.4f),thick=Mathf.Clamp01(fog)*.95f+Mathf.Clamp01(rain)*(snow?.75f:.5f);return Mathf.Clamp01(d*(.09f+thick)+Mathf.Clamp01(fog-.35f)*.25f);}
  // The beam as a shape: along +z, 1 long, 1 wide at its end. Shells in each other, bright at the lamp, nothing at the end.
  public static FxShape Cone(){FxShape s=new FxShape();const int n=14,m=6;float[] rr={1f,.68f,.36f},aa={.16f,.22f,.34f};for(int k=0;k<3;k++){int f=s.V.Count;for(int j=0;j<=m;j++){float z=j/(float)m,w=(.02f+z*.98f)*rr[k],a=aa[k]*(1f-z)*(1f-z)*(j==0?.35f:1f);for(int i=0;i<n;i++){float g=i*Mathf.PI*2f/n;s.V.Add(new Vector3(Mathf.Cos(g)*w,Mathf.Sin(g)*w,z));s.C.Add(new Color(1f,1f,1f,a));}}
    for(int j=0;j<m;j++)for(int i=0;i<n;i++){int a=f+j*n+i,b=f+j*n+(i+1)%n;s.T.Add(a);s.T.Add(a+n);s.T.Add(b+n);s.T.Add(a);s.T.Add(b+n);s.T.Add(b);}}return s;}
 }

 // ---- 5: paint that answers to what is round the car ----
 public static class RmGleam {
  public struct Coat {public float Base,Rim,Tint,Flake;} // how much it throws back straight on and at the edge; how much of its own color that has; its metal flakes
  // finish: the paint's own; wrap, coat: a wrap's (SkinArt.Coats: gloss, satin, matte, pearl, mirror)
  public static Coat Of(RmFinish finish,bool wrap,int coat){int k=wrap?(coat==1?10:coat==2?1:coat==3?3:coat==4?5:2):(int)finish;switch(k){case 1:return new Coat{Base=0f,Rim=.03f};case 10:return new Coat{Base=.015f,Rim=.2f};case 3:return new Coat{Base=.07f,Rim=.6f,Tint=.35f,Flake=.35f};case 4:return new Coat{Base=.05f,Rim=.5f,Tint=.3f,Flake=1f};case 5:return new Coat{Base=.62f,Rim=.95f,Tint=.12f};case 2:return new Coat{Base=.055f,Rim=.6f};default:return new Coat{Base=.035f,Rim=.42f};}}
  // cos: how straight it is looked at (1: straight).
  public static float Back(Coat c,float cos){float k=1f-Mathf.Clamp01(cos);k*=k;return c.Base+(c.Rim-c.Base)*k*k*(1f-.0f*k);}
  // Where a direction lies on the picture of what is round the car: up in the middle, the horizon on a circle, straight down at the rim.
  public static Vector2 At(Vector3 d){float m=2f*Mathf.Sqrt(Mathf.Max(1e-4f,d.x*d.x+d.z*d.z+(d.y+1f)*(d.y+1f)));return new Vector2(.5f+.98f*d.x/m,.5f+.98f*d.z/m);}
  public static Vector3 From(float u,float v){float x=(u-.5f)/.49f,z=(v-.5f)/.49f,q=x*x+z*z;if(q>.9999f){float l=Mathf.Sqrt(q);x/=l;z/=l;q=.9999f;}float w=Mathf.Sqrt(1f-q);return new Vector3(2f*w*x,2f*w*w-1f,2f*w*z);}
  public const int Ways=32;
  // What is seen that way. sky: how high the houses stand all round (the slope of the line to their tops, by heading); day 1, night 0; moved: how far the car has gone (the lamps go by).
  public static Color Look(Vector3 d,float[] sky,Vector3 sun,float day,float cloud,float moved){float flat=Mathf.Sqrt(d.x*d.x+d.z*d.z),slope=d.y/Mathf.Max(.02f,flat),turn=Mathf.Repeat(Mathf.Atan2(d.x,d.z)/(Mathf.PI*2f),1f)*Ways;int i=(int)turn%Ways;float f=turn-(int)turn,top=sky==null?0f:Mathf.Lerp(sky[i],sky[(i+1)%Ways],f);
   if(d.y<=0f){Color road=Color.Lerp(new Color(.012f,.013f,.018f),new Color(.2f,.2f,.2f),day);float near=Mathf.Clamp01(1f+slope*2f);return Color.Lerp(road,Haze(day,cloud),near*.35f);}
   Color c;if(slope<top){int floor=(int)(slope/Mathf.Max(.02f,top)*7f),wide=(int)(turn*5f);float lit=Cell(wide,floor);c=Color.Lerp(new Color(.016f,.017f,.024f),new Color(.34f,.33f,.32f)*(.7f+.5f*lit),day);if(lit>.62f)c+=new Color(1f,.78f,.46f)*(.34f*(1f-day));c.a=1f;}
   else{float up=Mathf.Clamp01(d.y*1.4f);c=Color.Lerp(Haze(day,cloud),Color.Lerp(new Color(.004f,.006f,.016f),Color.Lerp(new Color(.18f,.36f,.68f),new Color(.55f,.57f,.6f),cloud),day),up);
    float s=Vector3.Dot(d,sun);if(s>.94f&&day>.1f){float k=(s-.94f)/.06f;c+=new Color(1f,.95f,.82f)*(k*k*k*2.2f*day*(1f-.85f*cloud));}}
   // the street lamps: two rows, sliding from front to back as it drives
   if(day<.6f&&slope>.28f&&slope<.62f){float g=Mathf.Repeat(d.z/Mathf.Max(.15f,Math.Abs(d.x))+moved*.055f,1f)-.5f;float on=Mathf.Clamp01(1f-Math.Abs(g)*7f)*Mathf.Clamp01(1f-Math.Abs(slope-.45f)*8f);c+=new Color(1f,.85f,.6f)*(on*1.1f*(1f-day/.6f));}
   c.a=1f;return c;}
  static Color Haze(float day,float cloud){return Color.Lerp(new Color(.05f,.045f,.06f),Color.Lerp(new Color(.72f,.8f,.88f),new Color(.66f,.67f,.68f),cloud),day);}
  static float Cell(int x,int y){uint h=unchecked((uint)(x*374761393+y*668265263));h=(h^(h>>13))*1274126177u;return ((h^(h>>16))&1023)/1023f;}
 }

 // ---- 9: panels that come loose ----
 public enum RmPanel {Hood,Front,Rear,Left,Right,Trunk}
 public static class RmPanels {
  public const int Many=6;public const float Loose=1f,Off=2.1f;
  // Which triangles of a body are this panel. half: half its size (x, y the whole height, z). Fewer than four: the model has none worth it.
  public static List<int> Cut(Vector3[] v,Vector3[] n,int[] tri,bool[] wheel,Vector3 half,RmPanel p){List<int> l=new List<int>();for(int i=0;i+2<tri.Length;i+=3){int a=tri[i],b=tri[i+1],c=tri[i+2];if(wheel!=null&&(wheel[a]||wheel[b]||wheel[c]))continue;Vector3 m=(v[a]+v[b]+v[c])/3f,q=(n[a]+n[b]+n[c])/3f;if(Is(new Vector3(m.x/half.x,m.y/half.y,m.z/half.z),q,p)){l.Add(a);l.Add(b);l.Add(c);}}return l;}
  // The rest: all triangles but those of the panels in `holes` (a bit each).
  public static int[] Without(Vector3[] v,Vector3[] n,int[] tri,Vector3 half,int holes){List<int> l=new List<int>(tri.Length);for(int i=0;i+2<tri.Length;i+=3){int a=tri[i],b=tri[i+1],c=tri[i+2];Vector3 m=(v[a]+v[b]+v[c])/3f,q=(n[a]+n[b]+n[c])/3f;m=new Vector3(m.x/half.x,m.y/half.y,m.z/half.z);bool off=false;for(int k=0;k<Many&&!off;k++)off=(holes>>k&1)!=0&&Is(m,q,(RmPanel)k);if(!off){l.Add(a);l.Add(b);l.Add(c);}}return l.ToArray();}
  // at: where on the car, sides and ends at 1, y 0 the road and 1 the roof; n: which way it faces.
  public static bool Is(Vector3 at,Vector3 n,RmPanel p){float x=Math.Abs(at.x);switch(p){
    case RmPanel.Hood:return at.z>.42f&&at.z<.86f&&x<.8f&&n.y>.6f&&at.y>.38f&&at.y<.8f;
    case RmPanel.Trunk:return at.z<-.62f&&at.z>-.93f&&x<.78f&&n.y>.6f&&at.y>.5f&&at.y<.92f;
    case RmPanel.Front:return at.z>.83f&&at.y<.5f&&at.y>.08f;
    case RmPanel.Rear:return at.z<-.84f&&at.y<.52f&&at.y>.08f;
    case RmPanel.Left:return at.x<-.6f&&n.x<-.55f&&at.z>-.24f&&at.z<.27f&&at.y>.2f&&at.y<.64f;
    default:return at.x>.6f&&n.x>.55f&&at.z>-.24f&&at.z<.27f&&at.y>.2f&&at.y<.64f;}}
  // What a knock does to them. at: on the car, as above; speed: m/s. The one nearest takes it, its neighbour a little.
  public static void Hit(float[] stress,Vector3 at,float speed){if(!(speed>5f))return;float k=Mathf.Min(1.1f,(speed-5f)/15f);if(at.z>.55f){stress[(int)RmPanel.Front]+=k*1.25f;stress[(int)RmPanel.Hood]+=k*.8f;}else if(at.z<-.55f){stress[(int)RmPanel.Rear]+=k*1.25f;stress[(int)RmPanel.Trunk]+=k*.75f;}else stress[(int)(at.x<0f?RmPanel.Left:RmPanel.Right)]+=k*.95f;}
  // The line it swings about, from the box round it (lo, hi, on the car in metres).
  public static void Hinge(RmPanel p,Vector3 lo,Vector3 hi,bool other,out Vector3 at,out Vector3 axis){Vector3 m=(lo+hi)*.5f;switch(p){
    case RmPanel.Hood:at=new Vector3(m.x,hi.y,lo.z);axis=new Vector3(-1f,0f,0f);return; /* (it lifts at the nose) */
    case RmPanel.Trunk:at=new Vector3(m.x,hi.y,hi.z);axis=new Vector3(1f,0f,0f);return;
    case RmPanel.Left:at=new Vector3(m.x,m.y,hi.z);axis=new Vector3(0f,1f,0f);return; /* (at its front edge) */
    case RmPanel.Right:at=new Vector3(m.x,m.y,hi.z);axis=new Vector3(0f,-1f,0f);return;
    default:at=new Vector3(other?lo.x:hi.x,hi.y,m.z);axis=new Vector3(0f,0f,other?-1f:1f);return;}} /* (a bumper still hangs on at one end) */
  public struct Swing {public float A,V;
   // push: what turns it open (1/s2); most: how far it can go. It falls back by its own weight and bangs at both ends.
   public void Step(RmPanel p,float speed,float side,float brake,float t,float dt){if(!(dt>0f))return;float open,most;bool door=p==RmPanel.Left||p==RmPanel.Right;if(door){open=side*(p==RmPanel.Left?1f:-1f)*2.2f+brake*1.2f-speed*.12f+3f*Mathf.Sin(t*5f);most=1.15f;}
    else if(p==RmPanel.Hood||p==RmPanel.Trunk){float air=p==RmPanel.Hood?speed*speed*.012f:speed*speed*.002f;open=air*(1f-.55f*A)-7f+(3f+speed*.25f)*Mathf.Sin(t*13f)*(.5f+.5f*Mathf.Sin(t*2.3f+(int)p*4.1f)*Mathf.Sin(t*3.7f));most=p==RmPanel.Hood?1.25f:.9f;}
    else{open=9f+speed*.05f*Mathf.Sin(t*23f)*6f;most=.24f;}
    int n=Mathf.Clamp(Mathf.CeilToInt(dt/.008f),1,12);float h=Math.Min(dt,.1f)/n;for(int i=0;i<n;i++){V+=(open-V*2.4f)*h;A+=V*h;if(A<0f){A=0f;V=Math.Abs(V)*.3f;}else if(A>most){A=most;V=-Math.Abs(V)*.35f;}}if(!RmMath.Ok(A)||!RmMath.Ok(V)){A=V=0f;}}}
  // Does it tear off? hung: seconds it has hung there; speed in m/s; stress as above.
  public static bool Tears(RmPanel p,float stress,float hung,float speed){if(stress>=Off)return true;float wear=hung*(.4f+speed*.045f);return wear>(p==RmPanel.Hood?26f:p==RmPanel.Front||p==RmPanel.Rear?34f:48f)||p==RmPanel.Hood&&speed>50f&&hung>1f;}
 }

 // ---- 10: smoke that stays ---- Clouds nobody sees through.
 public sealed class RmHaze {
  public struct Cell {public Vector3 P;public float R,T,Life,Dense;}
  public const int Most=70;public readonly Cell[] All=new Cell[Most];public int N;
  public void Add(Vector3 at,float dense){for(int i=0;i<N;i++)if(All[i].T<4f&&(All[i].P-at).sqrMagnitude<9f){All[i].Dense=Math.Min(1.4f,All[i].Dense+dense);return;}int k=N;if(N<Most)N++;else{k=0;for(int i=1;i<N;i++)if(All[i].T/All[i].Life>All[k].T/All[k].Life)k=i;}All[k]=new Cell{P=at,R=1.5f,Life=9f,Dense=dense};}
  public void Step(float dt,Vector3 wind){for(int i=N-1;i>=0;i--){Cell c=All[i];c.T+=dt;if(c.T>=c.Life){All[i]=All[--N];continue;}c.P+=wind*dt+Vector3.up*(.25f*dt);c.R=1.5f+3.2f*Mathf.Sqrt(c.T/c.Life);All[i]=c;}}
  // How much smoke lies on the line between two places (1: nothing is seen through it).
  public float Between(Vector3 a,Vector3 b){Vector3 d=b-a;float l=d.magnitude,sum=0f;if(!(l>.5f))return 0f;d/=l;for(int i=0;i<N;i++){Cell c=All[i];float s=Vector3.Dot(c.P-a,d);if(s<-c.R||s>l+c.R)continue;float off=(a+d*Mathf.Clamp(s,0f,l)-c.P).magnitude;if(off<c.R)sum+=c.Dense*(1f-c.T/c.Life)*Mathf.Sqrt(1f-off*off/(c.R*c.R));}return sum;}
  public bool Hides(Vector3 a,Vector3 b){return Between(a,b)>=1f;}
  public void Clear(){N=0;}
 }

 // ---- 11: hydrants ----
 public static class RmHydrant {
  public const float Runs=70f,Wet=.95f;
  public static bool Is(string name){return !string.IsNullOrEmpty(name)&&name.ToLowerInvariant().Contains("hydrant");}
  public static float Wide(float t){return t<0f?0f:Math.Min(11f,2f+t*.55f);} // the puddle, m; it dries for a while after
  public static float High(float t){return t<0f||t>Runs?0f:Mathf.Clamp01(t*3f)*(t>Runs-6f?(Runs-t)/6f:1f);} // the jet, 0-1
  public static float Slip(float away,float t){float dry=t<Runs?1f:Mathf.Clamp01(1f-(t-Runs)/50f);return away>=Wide(t)?0f:Wet*dry;}
  public const float Gone=Runs+50f;
 }

 // ---- 12: posts and signs that bend ----
 public static class RmBent {
  // tall, thick: metres; closing: how hard it was hit (m/s). False: it breaks off and flies, as before.
  public static bool Bends(float tall,float thick,float closing){return tall>1.5f&&thick<.5f&&closing<(tall>4f?17f:12f);}
  public static float Lean(float tall,float closing){return Mathf.Clamp(.18f+closing*.055f,.2f,tall>4f?1.05f:1.35f);}
  // Seconds until a crew has put it right: sooner with road maintenance in the city.
  public static float Mended(int depots,double pick){return (depots>0?170f:300f)*(.8f+.6f*(float)pick);}
  // Where it stands `t` seconds after (0: up): it gives way fast and springs back a little.
  public static float At(float lean,float t){return t<=0f?0f:lean*(1f-Mathf.Exp(-t*11f)*Mathf.Cos(t*17f));}
  public static bool Flickers(float t,float seed){return t<4.5f&&Mathf.Sin(t*31f+seed)+Mathf.Sin(t*17.3f+seed*3f)>.2f+t*.35f;}
 }

 // ---- 13: leaves and litter ----
 public sealed class RmLitter {
  public struct Bit {public Vector3 P,V;public float A,B,W,Road,Size;public int Kind;public bool Up;} // A, B: how it is turned; Kind: 0-2 leaves, 3 paper, 4 a wrapper
  public readonly Bit[] All;public int N;readonly System.Random r;
  public RmLitter(int most,int seed){All=new Bit[most];r=new System.Random(seed);}
  public float F(){return (float)r.NextDouble();}
  public void Put(Vector3 at){if(N>=All.Length)return;int k=r.Next(8);All[N++]=new Bit{P=at+Vector3.up*.03f,Road=at.y,A=F()*6.3f,B=0f,Size=k<6?.09f+.07f*F():.16f+.1f*F(),Kind=k<6?k%3:k-3};}
  // One car goes by: at, its velocity, half its width.
  public void Pass(Vector3 at,Vector3 v,float half,float dt){float sp=v.magnitude;if(sp<9f)return;Vector3 f=v/sp;for(int i=0;i<N;i++){Bit b=All[i];Vector3 d=b.P-at;if(d.x>9f||d.x<-9f||d.z>9f||d.z<-9f)continue;float z=Vector3.Dot(d,f),x=d.x*f.z-d.z*f.x;if(z>3f||z<-8f||Math.Abs(x)>half+2.6f)continue;float k=Mathf.Exp(-(x*x)/(half*half*2.2f))*(z>-3f?1f:1f+(z+3f)/6f);if(k<=.03f)continue;
    Vector3 air=v*(.55f*k)+Vector3.up*(sp*.11f*k)+new Vector3(f.z,0f,-f.x)*(Mathf.Sign(x)*sp*.05f*(z<-2f?-1f:1f));b.V+=(air-b.V)*Mathf.Clamp01(dt*7f*k);b.W=8f+sp*.3f;b.Up=true;All[i]=b;}}
  public void Step(float dt,Vector3 wind){for(int i=0;i<N;i++){Bit b=All[i];if(!b.Up)continue;b.V+=(wind*.5f-Vector3.up*1.5f-b.V)*Mathf.Clamp01(dt*1.5f);b.P+=b.V*dt;b.A+=b.W*dt*.6f;b.B+=b.W*dt;b.W*=1f-Mathf.Clamp01(dt*.6f);if(b.P.y<=b.Road+.03f&&b.V.y<=0f){b.P.y=b.Road+.03f;b.V.x*=.8f;b.V.z*=.8f;b.V.y=0f;b.B=0f;if(b.V.sqrMagnitude<.3f){b.Up=false;b.V=Vector3.zero;}}if(!RmMath.Ok(b.P)){All[i]=All[--N];i--;continue;}All[i]=b;}}
  public void Far(Vector3 at,float reach){for(int i=N-1;i>=0;i--){float x=All[i].P.x-at.x,z=All[i].P.z-at.z;if(x*x+z*z>reach*reach)All[i]=All[--N];}}
 }

 // ---- 14: the biggest wrecks, slowly ----
 public static class RmCrashCam {
  public const float Hard=17f,Long=1.9f,Rest=40f; // m/s; seconds (real ones) it lasts; seconds of driving until the next
  public static bool Big(float speed,int kind,float since){return kind<2&&speed>=Hard&&since>=Rest;}
  // How fast time goes, t seconds in.
  public static float Pace(float t){return t<Long-.45f?.17f:Mathf.Lerp(.17f,1f,(t-Long+.45f)/.45f);}
  // Where the camera is, from the car: beside it, on the side it was hit from, coming round slowly.
  public static Vector3 Eye(Vector3 way,float side,float t){way.y=0f;way=way.sqrMagnitude>.01f?way.normalized:new Vector3(0f,0f,1f);Vector3 r=new Vector3(way.z,0f,-way.x)*side;float g=.45f+t*.28f;return (r*Mathf.Cos(g)+way*Mathf.Sin(g))*6.4f+Vector3.up*(1.25f+.35f*t);}
 }
}
