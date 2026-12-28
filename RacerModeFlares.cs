using System;
using System.Collections.Generic;
using UnityEngine;
namespace CitiesStreetRacing {
 // The numbers of a flare, without the engine (VerifyV22Marks.cs).
 public static class RmFlareMath {
  public const float Tall=.62f,Lean=.32f; // how high the stick is (m, times its size), how far it leans (radians)
  // How bright, about .6 to 1. calm: a slow breath.
  public static float Flicker(float t,int seed,bool calm){float s=seed%97*.7f;return calm?.88f+.05f*Mathf.Sin(t*3f+s):.8f+.1f*Mathf.Sin(t*13.1f+1.7f*s)+.06f*Mathf.Sin(t*29.3f+2.9f*s)+.04f*Mathf.Sin(t*47f+s);}
  // Lit `age` seconds ago: it sputters for .6 s, then burns. outFor: seconds since it was put out (less than 0: it burns).
  public static float Burn(float age,float outFor){float a=age<.6f?Mathf.Clamp01(age/.6f)*(.55f+.45f*Mathf.Abs(Mathf.Sin(age*31f))):1f;return outFor<0f?a:a*Mathf.Clamp01(1f-outFor/.7f);}
  // The glow round it: bigger with the distance, so that it stays a point of light from afar.
  public static float Halo(float far){return Mathf.Clamp(1.5f+far*.022f,1.5f,15f);}
  // 0 not drawn, 1 only its glow, 2 stick and fire too, 3 sparks and smoke as well.
  public static int Detail(float far,float reach){return !(far<reach)?0:far<90f?3:far<130f?2:1;}
  // Where the pair stands at s metres on a line: outside where a car's middle may go, never closer than 3 nor further than 14 m from the middle.
  public static void Kerbs(RmLine l,float s,out Vector3 left,out Vector3 right){int i=l.Piece(s);float f=Mathf.Clamp01((s-l.S[i])/Mathf.Max(.01f,l.S[i+1]-l.S[i]));Vector3 c=Vector3.Lerp(l.C[i],l.C[i+1],f);
   float lo=Mathf.Clamp(l.Lo[i]-RmLine.Car-.45f,-14f,-3f),hi=Mathf.Clamp(l.Hi[i]+RmLine.Car+.45f,3f,14f);left=c+l.R[i]*lo;right=c+l.R[i]*hi;}
 }

 // Every flare there is, in both modes (Unity's thread). Whoever lights one keeps its number and puts it out; what is left goes with the city (RaceFx).
 // A number is its slot and how often the slot was given out, so an old number never touches somebody else's flare. 0 and dead numbers are taken quietly.
 public static class RmFlares {
  public const int Most=128;const int Lamps=8,Full=40;const float Never=1e9f;
  struct F {internal bool On,Fallen,Keep;internal Vector3 At,Home,V,Side;internal Quaternion Q;internal Color C;internal float Size,To,Born,OutAt,Up,Fade,Plume,Sparks,Puffs,Tilt,Spin,Turn,Down;internal int Seed,Gen;}
  static readonly F[] all=new F[Most];static readonly int[] lampOf=new int[Lamps];static readonly float[] lampFar=new float[Lamps];static readonly System.Random rnd=new System.Random(7);static float last;static int errors;
  static int Slot(int h){int i=(h&255)-1;return i>=0&&i<Most&&all[i].On&&all[i].Gen==h>>8?i:-1;}
  // Its number (0: no room). plume: metres of smoke over it. keep: knocked over, it is stood up again after a while.
  internal static int Light(Vector3 at,Color c,float size,float plume=0f,int seed=0,bool keep=false){return LightAt(RaceFx.Clock,at,c,size,plume,seed,keep);}
  public static int LightAt(float t,Vector3 at,Color c,float size,float plume,int seed,bool keep){if(!RmMath.Ok(at)||!RmMath.Ok(size))return 0;for(int i=0;i<Most;i++){if(all[i].On)continue;int g=(all[i].Gen+1)&0x3fffff;c.a=1f;all[i]=new F{On=true,Keep=keep,At=at,Home=at,Q=new Quaternion(0f,0f,0f,1f),C=c,Size=size,To=size,Born=t,OutAt=Never,Fade=1f,Plume=plume,Seed=seed!=0?seed:i*7+g*3+1,Gen=g};return i+1|g<<8;}return 0;}
  // It dies down in .7 s, from `after` seconds from now on, and leaves a puff; h=0.
  internal static void Out(ref int h,float after=0f){OutAt_(RaceFx.Clock,ref h,after);}
  public static void OutAt_(float t,ref int h,float after){int i=Slot(h);h=0;if(i>=0)all[i].OutAt=Mathf.Min(all[i].OutAt,t+after);}
  internal static void Move(int h,Vector3 at,Quaternion q){int i=Slot(h);if(i<0||!RmMath.Ok(at))return;all[i].Home=at;if(all[i].Fallen)return;all[i].At=at;all[i].Q=q;}
  internal static void Fade(int h,float k){int i=Slot(h);if(i>=0)all[i].Fade=RmMath.Ok(k)?Mathf.Clamp01(k):0f;} // how much of fire and light is left
  internal static void Tone(int h,Color c){int i=Slot(h);if(i>=0){c.a=1f;all[i].C=c;}}
  internal static void Grow(int h,float size){int i=Slot(h);if(i>=0)all[i].To=size;} // it comes to that size within a second
  internal static void Up(int h,float k){int i=Slot(h);if(i>=0)all[i].Up=Mathf.Max(all[i].Up,Mathf.Clamp01(k));} // it flares up, 0-1; gone again after 1.2 s
  public static bool Alive(int h){return Slot(h)>=0;}
  public static int Count{get{int n=0;for(int i=0;i<Most;i++)if(all[i].On)n++;return n;}}
  public static void Clear(){for(int i=0;i<Most;i++){int g=all[i].Gen;all[i]=new F{Gen=g};}last=0f;errors=0;}
  internal static void Failed(Exception ex){if(errors++<5)Debug.LogWarning("[RaceLab] Flares: "+ex);}
  static float Rnd{get{return (float)rnd.NextDouble();}}
  // It is hit and thrown over.
  public static void Knock(int h,Vector3 v){int i=Slot(h);if(i>=0)Knock_(i,v);}
  static void Knock_(int i,Vector3 v){if(all[i].Fallen||!RmMath.Ok(v))return;Vector3 s=new Vector3(v.z,0f,-v.x);float m=s.magnitude;all[i].Fallen=true;all[i].V=v;all[i].Side=m>.01f?s/m:Vector3.right;all[i].Down=0f;all[i].Tilt=0f;all[i].Spin=(Rnd-.5f)*14f;all[i].Turn=0f;all[i].Up=1f;}
  // A car (its middle, the way it points, half its size, its speed) against all flares that stand near it: how many it knocked over. A lying one stays down while a car is by it.
  public static int Hit(Vector3 p,Vector3 f,float halfWide,float halfLong,Vector3 v){int n=0;float reach=halfLong+1.2f;for(int i=0;i<Most;i++){if(!all[i].On||all[i].Fallen&&!all[i].Keep)continue;Vector3 d=(all[i].Fallen?all[i].Home:all[i].At)-p;if(d.x*d.x+d.z*d.z>reach*reach||d.y>1.6f||d.y<-1.6f)continue;if(all[i].Fallen){all[i].Down=Math.Min(all[i].Down,6f);continue;}
     float a=d.x*f.x+d.z*f.z,s=d.x*f.z-d.z*f.x;if(Math.Abs(a)>halfLong+.18f||Math.Abs(s)>halfWide+.18f)continue;if(v.x*v.x+v.z*v.z<2.25f)continue;Knock_(i,v*.7f+Vector3.up*(1.6f+Rnd)+new Vector3(f.z,0f,-f.x)*((s>=0f?1f:-1f)*(.6f+1.6f*Rnd)));n++;}return n;}
  // The way a lying or falling one goes in dt.
  static void Fall(int i,float dt){if(!(dt>0f))return;F o=all[i];o.Down+=dt;o.V.y-=9.81f*dt;o.At+=o.V*dt;float low=o.Home.y+.04f;if(o.At.y<low){o.At.y=low;o.V.y=o.V.y<-1.2f?-o.V.y*.3f:0f;Vector3 h=new Vector3(o.V.x,0f,o.V.z);float m=h.magnitude,k=m>.01f?Mathf.Max(0f,m-6f*dt)/m:0f;o.V.x*=k;o.V.z*=k;o.Spin*=k;}
   o.Tilt=Mathf.MoveTowards(o.Tilt,Mathf.PI*.5f,dt*9f);o.Turn+=o.Spin*dt;o.Q=RmMath.Axis(Vector3.up,o.Turn)*RmMath.Axis(o.Side,o.Tilt);all[i]=o;}

  // From RmRender.BeginRendering, before the lights go to the game: all of them are drawn.
  internal static void Frame(RenderManager.CameraInfo info){if(info==null||info.m_camera==null)return;float t=RaceFx.Clock,dt=Mathf.Clamp(t-last,0f,.1f);last=t;if(!RacerMode.On&&InfoManager.instance.CurrentMode!=InfoManager.InfoMode.None)return;Vector3 eye=info.m_position;Quaternion view=info.m_rotation;float day=FxShaders.Day,night=1f-day;bool calm=FxQ.Calm;int level=FxQ.Level,full=0,lamps=0,mostLamps=level==0?3:Lamps;RaceFx fx=RaceFx.Me;
   float turn=calm?0f:Mathf.Floor(Mathf.Repeat(t*14f,997f))*2.4f;
   for(int i=0;i<Most;i++){if(!all[i].On)continue;if(all[i].Born>t+.5f){all[i].Born=t;if(all[i].OutAt<Never)all[i].OutAt=t;} /* (another city: the clock starts again) */float outFor=t-all[i].OutAt,burn=RmFlareMath.Burn(t-all[i].Born,outFor);
    if(all[i].Fallen){Fall(i,dt);if(!all[i].Keep){if(all[i].Down>5f&&all[i].OutAt>=Never)all[i].OutAt=t;}else if(all[i].Down>8f){all[i].Fallen=false;all[i].At=all[i].Home;all[i].Q=new Quaternion(0f,0f,0f,1f);all[i].Born=t;}}
    F o=all[i];Vector3 d=o.At-eye;float far=d.magnitude;if(outFor>=.7f){all[i].On=false;if(fx!=null&&far<90f&&level>0)fx.RmPuff(o.At+Vector3.up*(RmFlareMath.Tall*o.Size),new Vector3(.3f,1f,0f),.7f*o.Size,2f,new Color(.75f,.75f,.75f,.3f),false);continue;}
    if(o.Up>0f)all[i].Up=Mathf.Max(0f,o.Up-dt/1.2f);if(o.Size!=o.To)all[i].Size=Mathf.MoveTowards(o.Size,o.To,dt);
    float k=burn*o.Fade*Mathf.Min(1.6f,RmFlareMath.Flicker(t,o.Seed,calm)+.9f*o.Up);int show=RmFlareMath.Detail(far,o.Plume>0f||o.Keep?2500f:700f);if(show==0)continue;if(show>1&&++full>Full)show=1;
    float g=o.Seed*2.4f;Quaternion q=o.Fallen?o.Q:o.Q*RmMath.Axis(new Vector3(Mathf.Cos(g),0f,Mathf.Sin(g)),RmFlareMath.Lean);Vector3 head=o.At+q*new Vector3(0f,RmFlareMath.Tall*o.Size,0f);
    FxDraw.Halo(head,view,RmFlareMath.Halo(far)*Mathf.Sqrt(o.Size)*(.9f+.2f*k),o.C,FxTune.HaloGlow,k*(.45f+.35f*night));
    if(o.Plume>0f)FxDraw.Put(FxDraw.Plume,FxDraw.Cover,o.At+Vector3.up*(o.Plume*.5f),RmMath.Axis(Vector3.up,Mathf.Repeat(t*.12f+g,6.2831853f)),new Vector3(o.Plume*.09f,o.Plume*.5f,o.Plume*.09f),Color.Lerp(o.C,new Color(.7f,.7f,.7f),.35f),Mathf.Lerp(FxTune.GateNight,FxTune.GateDay,day),.6f*burn*o.Fade);
    if(show>1){FxDraw.Put(FxDraw.Stick,FxDraw.Cover,o.At,q,new Vector3(o.Size,RmFlareMath.Tall*o.Size,o.Size),Color.white,Mathf.Lerp(.35f,1f,day)+.25f*k,1f);
     Vector3 fire=head-Vector3.up*(.04f*o.Size);Quaternion spin=RmMath.Axis(Vector3.up,calm?g:turn+g);float w=.42f*o.Size,h=(.55f+.25f*k)*o.Size;FxDraw.Put(FxDraw.Fire,FxDraw.Shine,fire,spin,new Vector3(w,h,w),o.C,2.2f,k);FxDraw.Put(FxDraw.Fire,FxDraw.Shine,fire,spin,new Vector3(w*.5f,h*.6f,w*.5f),Color.Lerp(o.C,Color.white,.75f),2.6f,k);}
    if(show==3&&fx!=null&&dt>0f){int n=FxQ.Due(ref all[i].Sparks,14f*burn*o.Fade*(1f+2f*o.Up),dt);for(int j=0;j<n;j++)fx.RmSpark(head,new Vector3((Rnd-.5f)*2.4f,1.5f+2.5f*Rnd,(Rnd-.5f)*2.4f)+(o.Fallen?o.V*.4f:Vector3.zero),false);
     if(level>0){Color smoke=Color.Lerp(o.C,new Color(.72f,.72f,.72f),.65f);smoke.a=.22f;n=FxQ.Due(ref all[i].Puffs,4f*burn*o.Fade,dt);for(int j=0;j<n;j++)fx.RmPuff(head+Vector3.up*.2f,new Vector3(.4f,1.1f,0f),.5f*o.Size,2.2f,smoke,false);}}
    // the nearest ones light the road
    if(far<160f&&k>.05f){int at=lamps<mostLamps?lamps++:-1;if(at<0){float worst=far;for(int j=0;j<lamps;j++)if(lampFar[j]>worst){worst=lampFar[j];at=j;}}if(at>=0){lampOf[at]=i;lampFar[at]=far;lampK[at]=k;}}}
   for(int j=0;j<lamps;j++){F o=all[lampOf[j]];RmLights.Point(o.At+Vector3.up*(RmFlareMath.Tall*o.Size+.3f),o.C,1.6f*lampK[j]*Mathf.Lerp(.35f,1f,night),13f*Mathf.Sqrt(o.Size));}}
  static readonly float[] lampK=new float[Lamps];
 }

 // On the smoke a caller of RacerMode.Beam gets: a flare burns at its foot while it is switched on. It burns low when the player's car is right by it.
 sealed class FlareStand:MonoBehaviour {
  internal Color C;internal float Foot,Size=1.6f;internal bool Open;int h; // Open: never low (the flag in a game of tag)
  Vector3 At{get{return transform.position-Vector3.up*Foot;}}
  void OnEnable(){h=RmFlares.Light(At,C,Size,0f,0,true);}
  void LateUpdate(){if(!RmFlares.Alive(h))h=RmFlares.Light(At,C,Size,0f,0,true);RmFlares.Move(h,At,new Quaternion(0f,0f,0f,1f));RmFlares.Fade(h,Open?1f:RacerMode.By(At));}
  void OnDisable(){RmFlares.Out(ref h);}
 }

 // Racer mode's own: the start of a race, its checkpoints and its finish.
 public sealed partial class RacerMode {
  // How much a mark at this place burns, for the player's car this far from it.
  internal static float By(Vector3 at){RacerMode r=Me;if(!On||r==null||r.me==null)return 1f;Vector3 d=at-r.me.C.P;return Mathf.Max(.35f,Inside(Mathf.Sqrt(d.x*d.x+d.z*d.z)));}
  // A flare with its smoke standing over it, to be seen over the roofs. Stands about its middle, as Unity's own cylinder does: put it half its height up, less a metre.
  GameObject Beam(Color c,float radius,float height){Color s=Color.Lerp(c,new Color(.7f,.7f,.7f),.35f);s.a=c.a;GameObject g=Solid(FxDraw.Plume,s,new Vector3(height*.09f,height*.5f,height*.09f),"RaceLab flare");g.SetActive(false);FlareStand f=g.AddComponent<FlareStand>();f.C=c;f.Foot=height*.5f-1f;f.Size=radius<2f?1f:radius>4f?2f:1.6f;f.Open=radius<2f;g.SetActive(true);return g;}

  static readonly Color GateAmber=new Color(1f,.55f,.12f),GateRed=new Color(1f,.16f,.1f),GateGreen=new Color(.3f,1f,.4f),GateLost=new Color(1f,.3f,.16f);
  sealed class GateSet {internal int At,N,Laid;internal Vector3 Mid,Dir;internal readonly int[] H=new int[6];internal readonly Vector3[] P=new Vector3[6];internal bool Last,Ring;internal float Wide,S;}
  readonly List<GateSet> gateSets=new List<GateSet>();RmCar flareProbe;Color gateTone=GateAmber;
  // The height of the pavement or whatever there is under a flare (only what lies near the player is known; until then it stands as high as the road).
  bool FlareFoot(ref Vector3 p){if(flareProbe==null)flareProbe=new RmCar(me.C.S,p,0f);flareProbe.P=p;float y,g;if(!city.Ground(flareProbe,p+Vector3.up*.7f,.5f,out y,out g)||Math.Abs(y-p.y)>1.1f)return false;p.y=y;return true;}
  void GateFlare(GateSet s,int k,Vector3 p,Color c,float size,float plume){if(RmFlares.Alive(s.H[k])){RmFlares.Grow(s.H[k],size);return;}s.P[k]=p;s.H[k]=RmFlares.Light(p,c,size,plume);if(k>=s.N)s.N=k+1;s.Laid=0;}
  // One set of flares for a checkpoint. rows: 1 for the one after the next, 2 for the next one, 3 for the finish; what burns already goes on burning.
  void GateLit(int at,int rows,Vector3 cp,bool ring,bool last){GateSet s=null;for(int k=0;k<gateSets.Count;k++)if(gateSets[k].At==at)s=gateSets[k];
   if(s==null){s=new GateSet{At=at,Mid=cp,Dir=Vector3.forward,Ring=ring,Last=last};gateSets.Add(s);if(!ring){s.S=race.Gate[at];Vector3 l,r;RmFlareMath.Kerbs(raceLine,s.S,out l,out r);s.Mid=(l+r)*.5f;s.Dir=raceLine.Mid(s.S);s.Wide=(r-l).magnitude*.5f;}}
   Color c=last?GateRed:gateTone;if(ring){for(int k=0;k<5;k++){float a=k*Mathf.PI*.4f;GateFlare(s,k,cp+new Vector3(Mathf.Sin(a),0f,Mathf.Cos(a))*8f,GateAmber,1f,k==0?24f:0f);}return;}
   float size=rows>1?1f:.7f;if(last)rows=3;for(int k=0;k<rows;k++){Vector3 l,r;RmFlareMath.Kerbs(raceLine,s.S-7f*k,out l,out r);GateFlare(s,k*2,l,c,size,0f);GateFlare(s,k*2+1,r,c,size,0f);}}
  void GateOut(int k,bool taken){GateSet s=gateSets[k];gateSets.RemoveAt(k);for(int i=0;i<s.N;i++){if(taken){RmFlares.Up(s.H[i],1f);if(RaceFx.Me!=null)RaceFx.Me.RmSparks(s.P[i]+Vector3.up*.7f,Vector3.up,6f,Vector3.zero,true);}RmFlares.Out(ref s.H[i],taken?.5f:0f);}
   if(taken)RmLights.Flash(s.Mid+Vector3.up*2f,s.Last?GateRed:GateAmber,FxTune.GatePower*2f,FxTune.GateRange*1.5f,.35f);}
  void GatesOut(){for(int k=gateSets.Count-1;k>=0;k--)GateOut(k,false);}
  // Which checkpoints burn now: asked for as soon as one is taken (Racing).
  void GatesNow(){if(race==null||current==null||race.Free||me==null){GatesOut();return;}RmRunner w=race.Who[0];bool hunt=current.Kind==RmKind.Hunt,line=!hunt&&raceLine!=null&&race.Gate!=null&&race.Gate.Length>=current.Gates,over=phase==Phase.Done;int end=current.Gates-1;
   for(int k=gateSets.Count-1;k>=0;k--){int at=gateSets[k].At;bool want=hunt?!w.Had[at]&&!over:over?Watching&&at==end:at==w.Got||at==w.Got+1;if(want)continue;Vector3 d=gateSets[k].Mid-me.C.P;GateOut(k,d.x*d.x+d.z*d.z<(RmRace.Radius+8f)*(RmRace.Radius+8f)&&(phase==Phase.Race||over));}
   if(over&&!Watching)return;if(hunt){if(!over)for(int k=0;k<current.Cp.Length;k++)if(!w.Had[k])GateLit(k,1,current.Cp[k],true,false);return;}
   if(over){GateLit(end,3,current.Cp[end%current.Cp.Length],!line,true);return;}
   for(int k=0;k<2&&w.Got+k<=end;k++){int at=w.Got+k;GateLit(at,k==0?2:1,current.Cp[at%current.Cp.Length],!line,at==end);}}
  // Every frame of a race: one flare more is stood on the ground there is.
  void GatesTick(){Vector3 eye=city.Focus;for(int k=0;k<gateSets.Count;k++){GateSet s=gateSets[k];if(s.Laid>=s.N||(s.Mid-eye).sqrMagnitude>120f*120f)continue;Vector3 p=s.P[s.Laid];if(FlareFoot(ref p)){s.P[s.Laid]=p;RmFlares.Move(s.H[s.Laid],p,new Quaternion(0f,0f,0f,1f));}s.Laid++;return;}}
  void GatesTone(Color c){gateTone=c;for(int k=0;k<gateSets.Count;k++)if(!gateSets[k].Last&&!gateSets[k].Ring)for(int i=0;i<gateSets[k].N;i++)RmFlares.Tone(gateSets[k].H[i],c);}
  // The checkered banner over the finish.
  void DrawBanner(RenderManager.CameraInfo info){for(int k=0;k<gateSets.Count;k++){GateSet s=gateSets[k];if(!s.Last||s.Ring||(s.Mid-info.m_position).sqrMagnitude>400f*400f)continue;float day=FxShaders.Day,yaw=Mathf.Atan2(s.Dir.x,s.Dir.z);Quaternion q=RmMath.Axis(Vector3.up,yaw);FxDraw.Put(FxDraw.Banner,FxDraw.Cover,s.Mid+Vector3.up*5.2f,q,new Vector3(s.Wide*2f,1.1f,1f),Color.white,Mathf.Lerp(.55f,1f,day),.95f);
    for(int i=0;i<2;i++)FxDraw.Put(FxDraw.Stick,FxDraw.Cover,s.P[i],new Quaternion(0f,0f,0f,1f),new Vector3(1.6f,5.8f,1.6f),Color.white,Mathf.Lerp(.35f,1f,day),1f);}}

  // ---- the start of a race the player comes near: four more at the kerbs ----
  readonly int[] startH=new int[4];RmEvent startOf;float startLook;
  void StartOut(){for(int k=0;k<4;k++)RmFlares.Out(ref startH[k]);startOf=null;}
  void StartFlares(){if(clock<startLook&&clock>startLook-1f)return;startLook=clock+.5f;if(startOf!=null&&!events.Contains(startOf))StartOut();RmEvent best=null;float bd=200f*200f;for(int k=0;k<events.Count;k++){float d=(events[k].Start-me.C.P).sqrMagnitude;if(d<bd){bd=d;best=events[k];}}
   if(best==null){if(startOf!=null&&(startOf.Start-me.C.P).sqrMagnitude>260f*260f)StartOut();return;}if(best==startOf)return;StartOut();startOf=best;
   Vector3 p;float yaw;if(!city.Snap(best.Start,20f,best.Facing.sqrMagnitude>.01f?best.Facing:Vector3.forward,out p,out yaw))return;Vector3 dir=new Vector3(Mathf.Sin(yaw),0f,Mathf.Cos(yaw)),side=new Vector3(dir.z,0f,-dir.x),mid=p;float half=5f,bestD=1e9f;startRoads.Clear();city.Roads(best.Start,20f,startRoads);
   for(int k=0;k<startRoads.Count;k++){RmRoad r=startRoads[k];int i;float t,lat;if(!r.Drive||r.C==null||!r.Find(best.Start.x,best.Start.z,out i,out t,out lat)||Math.Abs(lat)>=bestD)continue;bestD=Math.Abs(lat);half=r.Kerb;mid=Vector3.Lerp(r.C[i],r.C[i+1],t);mid.y=p.y;}
   Color c=KindColours[(int)best.Kind];for(int k=0;k<4;k++){Vector3 q=mid+side*((k&1)==0?-half-.45f:half+.45f)+dir*(k<2?-4f:4f);if(FlareFoot(ref q))startH[k]=RmFlares.Light(q,c,1f,0f,0,true);}}
  readonly List<RmRoad> startRoads=new List<RmRoad>();
 }
}
