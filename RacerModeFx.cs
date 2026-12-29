using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;
namespace CitiesStreetRacing {
 // Effects for the whole mod, city races and racer mode alike (v20; user: "Improve the effects and visuals of the mod"):
 // the shaders the game really has, how much may be drawn (quality), lights through the game's own light system, the
 // shapes of light (flames, gates, beams, streaks), the hook in the game's drawing, and the camera's shake.
 // Nothing here is ever asked for by the simulation's thread.

 // How bright everything is: the numbers to turn when something looks too dim or too strong. Measured against the game's
 // own: a car's headlight there is a spot of power 5, range 15, 40 degrees; a police light 2.5, range 20; the neon under
 // some of its cars a spot of 8, range 3. (Its lights fade evenly to nothing at their range, and cast no shadow.)
 public static class FxTune {
  // lights
  public const float HeadPower=4.5f,HeadRange=26f,HeadAngle=44f;      // for cars whose model has no headlights of its own
  public const float FarPower=2.2f,FarRange=60f,FarAngle=30f;         // the player's own full beam at night, further than the game's
  public const float TailPower=.35f,BrakePower=1.4f,RearRange=5f;
  public const float SirenPower=2.2f,SirenRange=20f;
  public const float GlowNight=3.6f,GlowDay=2.2f,GlowRange=3.2f,GlowAngle=138f; // neon under the car
  public const float NitroPower=.9f,NitroRange=4.5f,FlashShine=14f,FlashPower=3.5f,FlashRange=8f,GatePower=1.2f,GateRange=16f;
  // shapes: times their colour
  public const float FlameGlow=1.35f,CoreGlow=2.1f,HaloGlow=1.8f,GateDay=1.45f,GateNight=.85f;public const float StreakAlpha=.1f;
  // particles: the game's glowing shader squares this (its own fire 1.64, its fireworks 2.37)
  public const float SparkGlow=2.1f,FireworkGlow=2.3f,PuffGlow=1.5f;
 }

 // How much is drawn. Level 0 low, 1 medium, 2 high, 3 ultra; Calm: no quick flashes, no shaking picture; Shake: how much
 // the camera is pushed about (0-1.5). Kept in RaceLabRacer.cfg ("fx=level,shake,calm").
 public static class FxQ {
  public static int Level=2;public static bool Calm;public static float Shake=1f;
  public static readonly string[] Names={"low","medium","high","ultra"};
  static readonly float[] rate={.35f,.7f,1f,1.5f},far={90f,150f,220f,300f};static readonly int[] cap={150,300,600,1000},light={8,24,48,64},puffs={800,1500,2500,4000};
  static int L{get{return Level<0?0:Level>3?3:Level;}}
  public static float Rate{get{return rate[L];}}public static float Far{get{return far[L];}}public static int Lights{get{return light[L];}}public static int Puffs{get{return puffs[L];}}
  // What of the shaking is left (0 when the player wants it calm).
  public static float Shaking{get{return Calm||!(Shake>0f)?0f:Math.Min(Shake,1.5f);}}
  static int used,frame=-1;
  // How many of `want` particles may be thrown this frame; the player's own car always gets a third more than the rest.
  public static int Take(int want,bool mine){return Take(want,mine,Time.frameCount);}
  public static int Take(int want,bool mine,int now){if(want<=0)return 0;if(now!=frame){frame=now;used=0;}int left=(mine?cap[L]*4/3:cap[L])-used,n=want<left?want:Math.Max(0,left);used+=n;return n;}
  // Particles a second made into whole ones, the same number whatever the frame rate.
  public static int Due(ref float acc,float perSecond,float dt){acc+=perSecond*rate[L]*dt;if(!(acc<64f)||!(acc>=0f)){acc=0f;return 0;}int n=(int)acc;acc-=n;return n;}
  public static string Text{get{CultureInfo c=CultureInfo.InvariantCulture;return L.ToString(c)+","+Shake.ToString("0.##",c)+","+(Calm?"1":"0");}}
  public static void Parse(string v){string[] p=(v??"").Split(',');float f;if(p.Length>0&&N(p[0],out f))Level=(int)Mathf.Clamp(f,0f,3f);if(p.Length>1&&N(p[1],out f))Shake=Mathf.Clamp(f,0f,1.5f);if(p.Length>2)Calm=p[2].Trim()=="1";}
  static bool N(string s,out float f){return float.TryParse(s,NumberStyles.Float,CultureInfo.InvariantCulture,out f)&&RmMath.Ok(f);}
  // The three choices, for any page of options (OnGUI); kept as soon as the mouse is let go.
  static bool dirty;
  public static void Options(){RacerMode.Read(); /* (once: or saving would wipe what was kept) */int l=Level;float s=Shake;bool c=Calm;
   Level=Ui.IntSlider("Effects",L,0,3,Names[L],"Smoke, sparks, lights and how far off they are drawn. Lower is quicker.");
   Calm=Ui.Switch(Calm,"Less flashing and shaking","Police lights change slowly, flashes are dim, the picture doesn't shake and there are no speed streaks.");
   if(!Calm)Shake=Mathf.Round(Ui.Slider("Camera shake",Shake,0f,1.5f,Shake<.03f?"off":Mathf.RoundToInt(Shake*100f)+"%","How hard knocks, landings and rough ground push the camera while you drive.")*20f)/20f;
   if(l!=Level||s!=Shake||c!=Calm)dirty=true;if(dirty&&!Input.GetMouseButton(0)){dirty=false;RacerMode.Save();}}
 }

 // The game's shaders. It ships few: none of Unity's particle shaders are in it, which left every spark and firework of the
 // mod a flat sticker (v20). What each does was read from the game's files: "Additive (Soft)" adds texture x colour x alpha x
 // _Intensity squared, "Alpha Blended" is lit by sun and sky and takes a tint of 1,1,1,.5 as neutral; both fade where they
 // come near something solid, over 1/_InvFade metres (the first one: 1/_InvFade squared).
 static class FxShaders {
  static Shader add,mix,line;static bool read;
  static Shader First(params string[] n){foreach(string s in n){Shader h=Shader.Find(s);if(h!=null&&h.isSupported)return h;}return null;}
  static void Read(){if(read)return;read=true;add=First("Custom/Particles/Additive (Soft)","UI/ParticlesAdditive","Sprites/Default");mix=First("Custom/Particles/Alpha Blended","Sprites/Default");line=First("Hidden/Internal-Colored","Sprites/Default");
   Debug.Log("[StreetRacing] Effect shaders: glow "+N(add)+", smoke "+N(mix)+", light "+N(line));}
  // Another city has loaded its own: the old ones may be gone.
  public static void Forget(){read=false;}
  static string N(Shader s){return s==null?"(none)":s.name;}
  static Material Of(Shader s,Texture2D t){if(s==null)return null;return new Material(s){mainTexture=t,hideFlags=HideFlags.HideAndDontSave};} /* (without a shader Unity throws) */
  static void Set(Material m,string name,float v){if(m.HasProperty(name))m.SetFloat(name,v);}
  // Light added to what is behind it. fade: over how many metres it fades into what it touches.
  public static Material Add(Texture2D t,float glow,float fade){Read();Material m=Of(add,t);if(m==null)return null;Set(m,"_Intensity",glow);Set(m,"_InvFade",Mathf.Sqrt(1f/Mathf.Max(.001f,fade)));if(m.HasProperty("_TintColor"))m.SetColor("_TintColor",new Color(.5f,.5f,.5f,.5f));return m;}
  // Smoke, dust, chips. lit: how much the sun and the sky light it (1 all, 0 it shines by itself).
  public static Material Mix(Texture2D t,float lit,float fade){Read();Material m=Of(mix,t);if(m==null)return null;Set(m,"_Lighting",lit);Set(m,"_InvFade",1f/Mathf.Max(.001f,fade));if(m.HasProperty("_TintColor"))m.SetColor("_TintColor",new Color(1f,1f,1f,.5f));return m;}
  // False: smoke is drawn unlit, so it has to be darkened by hand at night (Day).
  public static bool SmokeLit{get{Read();return mix!=null&&mix.name!="Sprites/Default";}}
  // Vertex colours only, both sides. shine: added to what is behind it; else laid over it.
  public static Material Line(bool shine){Read();Material m=Of(line,null);if(m==null)return null;m.color=Color.white;if(m.HasProperty("_SrcBlend")){m.SetInt("_SrcBlend",(int)UnityEngine.Rendering.BlendMode.SrcAlpha);m.SetInt("_DstBlend",(int)(shine?UnityEngine.Rendering.BlendMode.One:UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha));m.SetInt("_ZWrite",0);m.SetInt("_ZTest",(int)UnityEngine.Rendering.CompareFunction.LessEqual);m.SetInt("_Cull",0);}return m;}
  // 1 by day, 0 at night (the game's daylight counts the hours since six in the morning, or until six in the evening).
  public static float Daylight(float hours){return RmMath.Ok(hours)?Mathf.Clamp01(.5f+hours*1.1f):1f;}
  public static float Day{get{return Daylight(RenderManager.instance.lightSystem.DayLightIntensity);}}
 }

 // A shape in plain numbers, before Unity makes a mesh of it: corners, their colours, triangles. No engine calls.
 public sealed partial class FxShape {
  public readonly List<Vector3> V=new List<Vector3>();public readonly List<Color> C=new List<Color>();public readonly List<int> T=new List<int>();
  int P(float x,float y,float z,float a,float w=1f){V.Add(new Vector3(x,y,z));C.Add(new Color(w,w,w,a));return V.Count-1;}
  void Quad(int a,int b,int c,int d){T.Add(a);T.Add(b);T.Add(c);T.Add(a);T.Add(c);T.Add(d);}
  int K(float x,float y,float z,Color c){V.Add(new Vector3(x,y,z));C.Add(c);return V.Count-1;}
  // A road flare, 1 long from its foot (y 0) to where it burns (y 1), leaning on a wire foot: a red paper tube with a pale band, its end black and glowing.
  public static FxShape FlareStick(){FxShape s=new FxShape();const int n=8;const float r=.055f;float[] y={0f,.12f,.12f,.62f,.62f,.7f,.7f,.93f,.93f,1f};Color wood=new Color(.5f,.42f,.3f,1f),red=new Color(.78f,.09f,.06f,1f),pale=new Color(.92f,.88f,.78f,1f),hot=new Color(1f,.5f,.2f,1f);Color[] k={wood,wood,red,red,pale,pale,red,red,new Color(.12f,.1f,.1f,1f),hot};
   for(int b=0;b<5;b++){int f=s.V.Count;for(int i=0;i<n;i++){float g=i*Mathf.PI*2f/n,x=Mathf.Cos(g),z=Mathf.Sin(g),lit=.72f+.28f*x;for(int e=0;e<2;e++){Color c=k[b*2+e];c.r*=lit;c.g*=lit;c.b*=lit;s.K(x*r,y[b*2+e],z*r,c);}}for(int i=0;i<n;i++){int a=f+i*2,d=f+(i+1)%n*2;s.Quad(a,a+1,d+1,d);}}
   Color wire=new Color(.2f,.2f,.22f,1f);for(int i=0;i<3;i++){float g=i*Mathf.PI*2f/3f+.5f,x=Mathf.Cos(g),z=Mathf.Sin(g);s.Quad(s.K(x*.05f-z*.012f,.3f,z*.05f+x*.012f,wire),s.K(x*.05f+z*.012f,.3f,z*.05f-x*.012f,wire),s.K(x*.34f+z*.012f,0f,z*.34f-x*.012f,wire),s.K(x*.34f-z*.012f,0f,z*.34f+x*.012f,wire));}return s;}
  // Its fire, 1 high from y 0 up and 1 across: a white-hot ball at the foot and short tongues out of it. Drawn as light, so the middle is whiter where the sheets cross.
  public static FxShape FlareFire(){FxShape s=new FxShape();float[] y={0f,.1f,.26f,.5f,.76f,1f},w={.16f,.34f,.36f,.24f,.12f,.02f},a={.8f,1f,.75f,.4f,.15f,0f},g={1f,1f,.82f,.6f,.42f,.3f};
   for(int k=0;k<3;k++){float r=k*Mathf.PI/3f,x=Mathf.Cos(r),z=Mathf.Sin(r),lean=(k-1)*.07f;int f=s.V.Count;for(int i=0;i<6;i++){float o=lean*y[i];s.P(-x*w[i]+o,y[i],-z*w[i],0f,g[i]);s.P(o,y[i],0f,a[i],g[i]);s.P(x*w[i]+o,y[i],z*w[i],0f,g[i]);}for(int i=0;i<5;i++){int b=f+i*3;s.Quad(b,b+3,b+4,b+1);s.Quad(b+1,b+4,b+5,b+2);}}return s;}
  // The smoke over it, to be seen over the roofs: 1 across at most, 2 high about its middle (as Unity's cylinder), thin at the foot, wider and thinner the
  // higher, swaying. Three sheets, each soft at both sides: no wall anywhere, whatever side it is seen from.
  public static FxShape Plume(){FxShape s=new FxShape();const int n=12;for(int k=0;k<3;k++){float r=k*Mathf.PI/3f,x=Mathf.Cos(r),z=Mathf.Sin(r);int f=s.V.Count;for(int i=0;i<=n;i++){float t=i/(float)n,w=.05f+.3f*Mathf.Sqrt(t),sx=.11f*t*Mathf.Sin(t*7f),sz=.11f*t*Mathf.Cos(t*5.3f)-.11f*t,a=t<.06f?t/.06f:Mathf.Pow(Mathf.Clamp01(1f-(t-.06f)/.94f),1.4f);a*=.5f;
     s.P(sx-x*w,t*2f-1f,sz-z*w,0f);s.P(sx,t*2f-1f,sz,a);s.P(sx+x*w,t*2f-1f,sz+z*w,0f);}for(int i=0;i<n;i++){int b=f+i*3;s.Quad(b,b+3,b+4,b+1);s.Quad(b+1,b+4,b+5,b+2);}}return s;}
  // A checkered banner, 1 wide and 1 high about its middle, facing along z: twelve squares by two.
  public static FxShape Banner(){FxShape s=new FxShape();for(int j=0;j<2;j++)for(int i=0;i<12;i++){float x0=i/12f-.5f,x1=(i+1)/12f-.5f,y0=j*.5f-.5f,y1=y0+.5f,w=(i+j)%2==0?1f:.02f;s.Quad(s.P(x0,y0,0f,.92f,w),s.P(x0,y1,0f,.92f,w),s.P(x1,y1,0f,.92f,w),s.P(x1,y0,0f,.92f,w));}return s;}
  // An arrow head > pointing along +z, 2 m across, standing as high as it is thick so that it reads from any side.
  public static FxShape Chevron(){FxShape s=new FxShape();float[] x={-1f,0f,1f},z={-.7f,.55f,-.7f};const float d=.55f,h=.26f;
   for(int k=0;k<2;k++){float x0=x[k],x1=x[k+1],z0=z[k],z1=z[k+1];int[] lo=new int[4],hi=new int[4];float[] px={x0,x1,x1,x0},pz={z0,z1,z1-d,z0-d};for(int i=0;i<4;i++){lo[i]=s.P(px[i],-h,pz[i],.45f);hi[i]=s.P(px[i],h,pz[i],1f);}
    s.Quad(hi[0],hi[1],hi[2],hi[3]);s.Quad(lo[0],lo[1],lo[2],lo[3]);s.Quad(lo[0],lo[1],hi[1],hi[0]);s.Quad(lo[2],lo[3],hi[3],hi[2]);s.Quad(lo[3],lo[0],hi[0],hi[3]);}return s;}
  // A flame along +z, 1 long and 1 thick: three sheets through each other, soft at the edges and the tip.
  public static FxShape Flame(){FxShape s=new FxShape();float[] z={0f,.08f,.22f,.45f,.72f,1f},w={.3f,.48f,.5f,.4f,.24f,.05f},a={.5f,1f,.85f,.5f,.2f,0f};
   for(int k=0;k<3;k++){float g=k*Mathf.PI/3f,x=Mathf.Cos(g),y=Mathf.Sin(g);int first=s.V.Count;for(int i=0;i<6;i++){s.P(-x*w[i],-y*w[i],z[i],0f);s.P(0f,0f,z[i],a[i]);s.P(x*w[i],y*w[i],z[i],0f);}
    for(int i=0;i<5;i++){int b=first+i*3;s.Quad(b,b+3,b+4,b+1);s.Quad(b+1,b+4,b+5,b+2);}}return s;}
  // A soft round light, 1 across, facing along z.
  public static FxShape Disc(){FxShape s=new FxShape();const int n=20;float[] r={.09f,.2f,.34f,.5f},a={.72f,.3f,.08f,0f};int mid=s.P(0f,0f,0f,1f);for(int i=0;i<=n;i++){float g=i*Mathf.PI*2f/n;for(int k=0;k<4;k++)s.P(Mathf.Cos(g)*r[k],Mathf.Sin(g)*r[k],0f,a[k]);}
   for(int i=0;i<n;i++){int b=1+i*4;s.T.Add(mid);s.T.Add(b);s.T.Add(b+4);for(int k=0;k<3;k++)s.Quad(b+k,b+k+1,b+k+5,b+k+4);}return s;}
  // The air rushing by: thin streaks at the edge of the picture, pointing at its middle. x and y from -1 to 1 are the picture.
  public static FxShape Streaks(){FxShape s=new FxShape();System.Random q=new System.Random(11);const int n=54;for(int i=0;i<n;i++){float g=(i+(float)q.NextDouble()*.8f)*Mathf.PI*2f/n,r0=.82f+.4f*(float)q.NextDouble(),len=.25f+.4f*(float)q.NextDouble(),w=.0025f+.004f*(float)q.NextDouble(),a=.35f+.65f*(float)q.NextDouble(),c=Mathf.Cos(g),d=Mathf.Sin(g),m=r0+len*.55f,o=r0+len;
     int p0=s.P(c*r0,d*r0,0f,0f),p1=s.P(c*m-d*w,d*m+c*w,0f,a),p2=s.P(c*m+d*w,d*m-c*w,0f,a),p3=s.P(c*o,d*o,0f,0f);s.Quad(p0,p1,p3,p2);}return s;}
 }

 // Those shapes, drawn (Unity's thread). The meshes and materials are made once and go when the city closes (RaceFx).
 static class FxDraw {
  static Mesh stick,fire,plume,banner,chevron,flame,disc,streaks;static Material shine,cover;static MaterialPropertyBlock block;static int color;
  static Mesh Of(FxShape s,string name){Mesh m=new Mesh{name=name,hideFlags=HideFlags.HideAndDontSave};m.SetVertices(s.V);m.SetColors(s.C);m.SetTriangles(s.T,0);m.RecalculateBounds();return m;}
  internal static Mesh Own(FxShape s,string name){return Of(s,name);} // (whoever asks for it throws it away)
  public static Mesh Stick{get{return stick!=null?stick:stick=Of(FxShape.FlareStick(),"RaceLab flare");}}
  public static Mesh Fire{get{return fire!=null?fire:fire=Of(FxShape.FlareFire(),"RaceLab flare fire");}}
  public static Mesh Plume{get{return plume!=null?plume:plume=Of(FxShape.Plume(),"RaceLab flare smoke");}}
  public static Mesh Banner{get{return banner!=null?banner:banner=Of(FxShape.Banner(),"RaceLab banner");}}
  public static Mesh Chevron{get{return chevron!=null?chevron:chevron=Of(FxShape.Chevron(),"RaceLab chevron");}}
  static Mesh Flame{get{return flame!=null?flame:flame=Of(FxShape.Flame(),"RaceLab flame");}}
  public static Mesh Beamlet{get{return Flame;}}public static Mesh Spot{get{return Disc;}}
  static Mesh Disc{get{return disc!=null?disc:disc=Of(FxShape.Disc(),"RaceLab light");}}
  static Mesh Streaks{get{return streaks!=null?streaks:streaks=Of(FxShape.Streaks(),"RaceLab streaks");}}
  public static Material Shine{get{return shine!=null?shine:shine=FxShaders.Line(true);}}
  public static Material Cover{get{return cover!=null?cover:cover=FxShaders.Line(false);}}
  // The colour as the shader takes it: straight light, `power` times as bright (as the game's own lights do it).
  static MaterialPropertyBlock Tint(Color c,float power,float alpha){if(block==null){block=new MaterialPropertyBlock();color=Shader.PropertyToID("_Color");}c=c.linear;block.Clear();block.SetVector(color,new Vector4(c.r*power,c.g*power,c.b*power,Mathf.Clamp01(alpha)));return block;}
  public static void Tint(Renderer r,Color c,float power,float alpha){if(r!=null)r.SetPropertyBlock(Tint(c,power,alpha));}
  public static void Put(Mesh m,Material mat,Vector3 at,Quaternion q,Vector3 size,Color c,float power,float alpha){if(mat==null||!(alpha>.004f)||!RmMath.Ok(at)||!RmMath.Ok(size)||!RmMath.Ok(q.x+q.y+q.z+q.w)||!RmMath.Ok(power))return;Graphics.DrawMesh(m,Matrix4x4.TRS(at,q,size),mat,0,null,0,Tint(c,power,alpha),UnityEngine.Rendering.ShadowCastingMode.Off,false);}
  // A round glow turned to the camera (view: how the camera is turned).
  public static void Halo(Vector3 at,Quaternion view,float size,Color c,float power,float alpha){Put(Disc,Shine,at,view,new Vector3(size,size,size),c,power,alpha);}
  // A tall soft light, upright and turned to the eye.
  public static void Shaft(Vector3 mid,Vector3 eye,float wide,float tall,Color c,float power,float alpha){Put(Disc,Shine,mid,RmMath.Axis(Vector3.up,Mathf.Atan2(mid.x-eye.x,mid.z-eye.z)),new Vector3(wide,tall,wide),c,power,alpha);}
  // Fire out of an exhaust. car: how the car is turned; the flame goes out of its back. From straight behind the sheets are
  // seen edge on, so a light in the pipe and one in the flame go with it.
  // v22 calm: a short blue heart, a thin tail in the racer's colour, a small light in the pipe. grow: a little bigger from far off.
  static readonly Color Heart=new Color(.5f,.68f,1f);
  public static void Jet(Vector3 at,Quaternion car,Quaternion view,JetForm j,Color own,float grow,bool heart){Quaternion back=car*new Quaternion(0f,1f,0f,0f);float w=j.Wide*grow,l=j.Long*grow;Put(Flame,Shine,at,back,new Vector3(w,w,l),own,FxTune.FlameGlow,j.Alpha);if(heart)Put(Flame,Shine,at,back,new Vector3(w*.62f,w*.62f,j.CoreLong*grow),Color.Lerp(Heart,own,.25f),FxTune.CoreGlow,j.CoreAlpha);Halo(at+back*Vector3.forward*.02f,view,w*1.5f,Color.Lerp(own,Heart,.4f),FxTune.FlameGlow,j.Glow);}
  // how hard: 0-1. Three sets of streaks run outwards one after the other, each turned a little further than the last.
  public static void Rush(RenderManager.CameraInfo info,float hard,float t){if(!(hard>.02f)||info.m_camera==null)return;float up=Mathf.Tan(info.m_camera.fieldOfView*.5f*Mathf.Deg2Rad),wide=up*info.m_camera.aspect;Vector3 at=info.m_position+info.m_forward*1f;
   for(int k=0;k<3;k++){float f=t*1.7f+k/3f;int turn=(int)Mathf.Repeat(Mathf.Floor(f),997f);f-=Mathf.Floor(f);float s=.9f+.5f*f;Put(Streaks,Shine,at,info.m_rotation*RmMath.Axis(Vector3.forward,(turn*3+k)*2.4f),new Vector3(up*1.6f*s,up*1.6f*s,1f),Color.white,1f,FxTune.StreakAlpha*hard*Mathf.Sin(f*Mathf.PI)*Mathf.Clamp(wide/up/1.6f,.8f,1.3f));}}
  public static void Free(){foreach(Mesh m in new[]{stick,fire,plume,banner,chevron,flame,disc,streaks})if(m!=null)UnityEngine.Object.Destroy(m);stick=fire=plume=banner=chevron=flame=disc=streaks=null;if(shine!=null)UnityEngine.Object.Destroy(shine);if(cover!=null)UnityEngine.Object.Destroy(cover);shine=cover=null;FxShaders.Forget();}
 }

 // Lights through the game's own light system: 32 to a draw, no Unity light objects. Racer mode asks for its lights afresh
 // every frame while it draws; a flash is put down once and dies away by itself. Nothing that isn't a number gets through.
 public static class RmLights {
  struct L {internal bool Spot,Air;internal Vector3 P,D;internal Color C;internal float I,R,A;}
  struct Flash_ {internal Vector3 P;internal Color C;internal float I,R,Born,Life;}
  static readonly L[] q=new L[64];static readonly Flash_[] flashes=new Flash_[10];static int n,next,errors;static bool off;
  internal static int Count{get{return n;}}
  internal static void Begin(){n=0;}
  static bool Good(Color c){return RmMath.Ok(c.r)&&RmMath.Ok(c.g)&&RmMath.Ok(c.b);}
  // air: the light is seen in the air too (mist, rain)
  public static void Point(Vector3 p,Color c,float power,float range,bool air=false){Add(false,p,Vector3.down,c,power,range,0f,air);}
  public static void Spot(Vector3 p,Vector3 d,Color c,float power,float range,float angle,bool air){Add(true,p,d,c,power,range,angle,air);}
  static void Add(bool s,Vector3 p,Vector3 d,Color c,float i,float r,float a,bool air){if(n>=q.Length||n>=FxQ.Lights||!RmMath.Ok(p)||!RmMath.Ok(d)||!RmMath.Ok(i)||!RmMath.Ok(r)||!RmMath.Ok(a)||!Good(c)||i<=.01f||r<=.05f||p.sqrMagnitude>1e9f)return;float m=d.magnitude;if(!(m>1e-4f)||!RmMath.Ok(m))return;
   q[n++]=new L{Spot=s,Air=air,P=p,D=d/m,C=c,I=Math.Min(i,12f),R=Math.Min(r,90f),A=Mathf.Clamp(a,5f,160f)};}
  // A flash that is gone after `life` seconds; ten at a time at the most.
  public static void Flash(Vector3 p,Color c,float power,float range,float life){if(!RmMath.Ok(p)||!Good(c)||!RmMath.Ok(power)||!RmMath.Ok(range)||!(life>0f)||!RmMath.Ok(life))return;if(FxQ.Calm){power*=.3f;life=Math.Max(life,.25f);}flashes[next]=new Flash_{P=p,C=c,I=power,R=range,Born=RaceFx.Clock,Life=life};next=(next+1)%flashes.Length;}
  // From the game's drawing only (RmRender): nothing else may write into its batch.
  internal static void Flush(){if(off)return;for(int k=0;k<flashes.Length;k++){Flash_ f=flashes[k];if(f.Life<=0f)continue;float age=RaceFx.Clock-f.Born;if(age>=f.Life||age<0f){flashes[k].Life=0f;continue;}Point(f.P,f.C,f.I*(1f-age/f.Life),f.R,true);}
   if(n==0)return;if(InfoManager.instance.CurrentMode!=InfoManager.InfoMode.None){n=0;return;}LightSystem ls=RenderManager.instance.lightSystem;
   for(int k=0;k<n;k++){L l=q[k];ls.DrawLight(l.Spot?LightType.Spot:LightType.Point,l.P,l.D,Vector3.zero,l.C,l.I,l.R,l.A,.05f,l.Air);}n=0;}
  internal static void Failed(Exception ex){n=0;if(errors++<3)Debug.LogError("[RaceLab] Lights: "+ex);if(errors>5)off=true;}
  internal static void Clear(){n=0;errors=0;off=false;Array.Clear(flashes,0,flashes.Length);}
  // Police lights: two quick beats of one side, two of the other, 1.2 s round; calm: a slow swell from side to side.
  public static void Siren(float t,bool calm,out float left,out float right){t=RmMath.Ok(t)?t:0f;if(calm){float s=.5f+.5f*Mathf.Sin(t*2f);left=.25f+.5f*s;right=.75f-.5f*s;return;}float p=Mathf.Repeat(t/1.2f,1f)*4f;int k=(int)p;float b=Mathf.Clamp01(Mathf.Sin((p-k)*Mathf.PI)*1.6f);left=k<2?b:0f;right=k<2?0f:b;}
  // Which lamps a car's model brings itself: 1 headlights, 2 police lights. (Drawn with the car; ours would double them.)
  static readonly Dictionary<VehicleInfo,int> lamps=new Dictionary<VehicleInfo,int>();
  internal static int Own(VehicleInfo v){int k;if(v==null)return 3;if(lamps.TryGetValue(v,out k))return k;k=0;try{if(v.m_effects!=null)foreach(VehicleInfo.Effect e in v.m_effects)Look(e.m_effect,(e.m_vehicleFlagsRequired&(Vehicle.Flags.Emergency1|Vehicle.Flags.Emergency2))!=0?2:1,ref k,0);}catch(Exception){}lamps[v]=k;return k;}
  static void Look(EffectInfo e,int kind,ref int k,int deep){if(e==null||deep>6)return;LightEffect l=e as LightEffect;if(l!=null){Light u=l.GetComponent<Light>();if(u!=null&&(kind==2||u.type==LightType.Spot&&l.transform.forward.y>-.6f))k|=kind;return;} /* (a spot straight down is neon under the car) */MultiEffect m=e as MultiEffect;if(m!=null&&m.m_effects!=null)foreach(MultiEffect.SubEffect s in m.m_effects)Look(s.m_effect,kind,ref k,deep+1);
   /* (v22: the mod "Vehicle Effects" wraps its own; tail lamps it gave the model: 4) */Vector3 at,way;EffectInfo i=CarPorts.Wrapped(e,out at,out way);if(i!=null){if(at.z<0f&&(i.name.IndexOf("Tail",StringComparison.OrdinalIgnoreCase)>=0||i.name.IndexOf("Brake",StringComparison.OrdinalIgnoreCase)>=0))k|=4;else Look(i,kind,ref k,deep+1);}}
  internal static void Forget(){lamps.Clear();}
 }

 // Racer mode's cars are drawn while the game draws its own (v20): with this frame's camera, and in time for its lights and
 // its batches of distant cars. An exception let out of here would stop the game's whole frame, so none is.
 public sealed class RmRender:IRenderableManager {
  static RmRender me;static int seenAt=-9,drewAt=-9,errors;
  public static void Install(){if(me==null)me=new RmRender();errors=0;seenAt=drewAt=-9;IRenderableManager[] list;int n;RenderManager.GetManagers(out list,out n);for(int i=0;i<n;i++)if(list[i]==me)return;RenderManager.RegisterRenderableManager(me);}
  // Whether RacerMode has to draw by itself this frame (as it did before): the hook isn't called, or kept failing.
  internal static bool Missing(int frame){return errors>5||frame-seenAt>2;}
  internal static bool Once(int frame){if(drewAt==frame)return false;drewAt=frame;return true;}
  public string GetName(){return "RaceLabRacerMode";}
  public DrawCallData GetDrawCallData(){return default(DrawCallData);}
  public void BeginRendering(RenderManager.CameraInfo info){try{seenAt=Time.frameCount;RmLights.Begin();RacerMode r=RacerMode.Me;if(RacerMode.Out&&r!=null&&errors<=5&&Once(seenAt))r.DrawCars(info);if(errors<=5)RacerMode.DrawMates(info);}catch(Exception ex){if(errors++<5)Debug.LogError("[RaceLab] Racer mode, drawing: "+ex);}
   if(!RacerMode.On)try{RaceMarks.Draw(info);}catch(Exception ex){RmFlares.Failed(ex);}
   try{RmFlares.Frame(info);}catch(Exception ex){RmFlares.Failed(ex);}
   try{RmLights.Flush();}catch(Exception ex){RmLights.Failed(ex);}}
  public void EndRendering(RenderManager.CameraInfo info){}
  public void BeginOverlay(RenderManager.CameraInfo info){}
  public void EndOverlay(RenderManager.CameraInfo info){}
  public void UndergroundOverlay(RenderManager.CameraInfo info){}
  public void CheckReferences(){}
  public void InitRenderData(){}
  public bool CalculateGroupData(int groupX,int groupZ,int layer,ref int vertexCount,ref int triangleCount,ref int objectCount,ref RenderGroup.VertexArrays vertexArrays){return false;}
  public void PopulateGroupData(int groupX,int groupZ,int layer,ref int vertexIndex,ref int triangleIndex,Vector3 groupPosition,RenderGroup.MeshData data,ref Vector3 min,ref Vector3 max,ref float maxRenderDistance,ref float maxInstanceDistance,ref bool requireSurfaceMaps){}
 }

 // The camera, pushed by a knock and swinging back: the same at any frame rate. No engine calls.
 public struct RmKick {
  public Vector3 P,V;
  public void Hit(Vector3 way,float speed){Vector3 v=V+way*Mathf.Clamp(speed*.12f,0f,3f);if(RmMath.Ok(v))V=v;}
  public void Step(float dt){if(!(dt>0f))return;int n=Mathf.Clamp(Mathf.CeilToInt(Math.Min(dt,.1f)*240f),1,24);float h=Math.Min(dt,.1f)/n;for(int i=0;i<n;i++){V+=(P*-260f-V*20f)*h;P+=V*h;}
   if(!RmMath.Ok(P)||!RmMath.Ok(V)){P=V=Vector3.zero;return;}float m=P.magnitude;if(m>.35f)P*=.35f/m;}
 }
}
