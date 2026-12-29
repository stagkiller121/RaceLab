using System;
using System.Collections.Generic;
using UnityEngine;
namespace CitiesStreetRacing {
 // Racer mode: what the player sees and hears (v19): speed, gear and revs, nitro shots, the slipstream and special
 // meters, place, lap, checkpoints and time, an arrow to the next checkpoint, a street map that turns with the car.
 // One thing put on the street map, kept for the big one (RmMap.Sink). Line: from At to To, R metres wide; otherwise a dot, R as on the street map.
 public struct RmSpot {public Vector3 At,To;public float R;public Color32 C;public bool Edge,Line;public int Shape;public string Name,Kind;}
 public sealed class RmMap {
  // v21: while the big map (RacerModeCityMap.cs) asks everybody for their dots (HookMap), Dot and Line only note them down here; nothing is
  // too far away for it. Named: what the next dot is called there, Kind: what sort of place it is, for the list of colours (nothing: its name). Set
  // them before each Dot; the street map takes no notice.
  public List<RmSpot> Sink;public string Named="",Kind="";
  public const int N=224;readonly Color32[] px=new Color32[N*N];readonly Color32[] empty=new Color32[N*N];readonly byte[] inside=new byte[N*N];Texture2D tex;float next; // inside: how much of a dot lies in the round (255 all of it)
  public RmMap(){for(int y=0;y<N;y++)for(int x=0;x<N;x++){float dx=x+.5f-N*.5f,dy=y+.5f-N*.5f;byte o=inside[y*N+x]=(byte)(255f*Mathf.Clamp01(N*.5f-.5f-Mathf.Sqrt(dx*dx+dy*dy)));empty[y*N+x]=new Color32(13,17,24,(byte)(o*212/255));}}
  public Texture2D Tex{get{if(tex==null)tex=new Texture2D(N,N,TextureFormat.RGBA32,false){wrapMode=TextureWrapMode.Clamp,hideFlags=HideFlags.HideAndDontSave};return tex;}}
  float cx,cz,sn,cs,scale;public float North; // North: where north is on it (degrees, clockwise from up)
  public void Begin(Vector3 at,float yaw,float reach){cx=at.x;cz=at.z;sn=Mathf.Sin(yaw);cs=Mathf.Cos(yaw);North=-yaw*Mathf.Rad2Deg;scale=N*.5f/reach;Array.Copy(empty,px,px.Length);}
  // the car in the middle, the way it points is up
  public Vector2 To(Vector3 p){float x=p.x-cx,z=p.z-cz;return new Vector2((x*cs-z*sn)*scale+N*.5f,(x*sn+z*cs)*scale+N*.5f);}
  void Ink(int at,float cover,Color32 c){byte o=inside[at];if(o==0||cover<=0f)return;int k=cover>=1f?256:(int)(cover*256f);Color32 b=px[at];b.r=(byte)(b.r+((c.r-b.r)*k>>8));b.g=(byte)(b.g+((c.g-b.g)*k>>8));b.b=(byte)(b.b+((c.b-b.b)*k>>8));int a=c.a*o/255;if(a>b.a)b.a=(byte)(b.a+((a-b.a)*k>>8));px[at]=b;}
  void Dab(float x,float y,float r,Color32 c){int x0=Mathf.Max(0,(int)(x-r-1f)),x1=Mathf.Min(N-1,(int)(x+r+1f)),y0=Mathf.Max(0,(int)(y-r-1f)),y1=Mathf.Min(N-1,(int)(y+r+1f));for(int j=y0;j<=y1;j++)for(int i=x0;i<=x1;i++){float dx=i+.5f-x,dy=j+.5f-y;Ink(j*N+i,r+.5f-Mathf.Sqrt(dx*dx+dy*dy),c);}}
  // A street: a smooth line with round ends. Row by row, only where it runs. (v20.1: the map is made 20 times a second, all
  // of it on one frame in three, and cost 5-9 ms in town: a root only at the rim now, and nothing called for each dot.)
  public void Line(Vector3 a,Vector3 b,float width,Color32 c){if(Sink!=null){Sink.Add(new RmSpot{At=a,To=b,R=width,C=c,Line=true,Name="",Kind=""});return;}Vector2 p=To(a),q=To(b);float r=Mathf.Max(1f,width*scale*.5f),m=r+1f;if(!RmMath.Ok(p.x+p.y+q.x+q.y)||!RmMath.Ok(r)||!(Mathf.Min(p.x,q.x)-m<N)||!(Mathf.Max(p.x,q.x)+m>0f)||!(Mathf.Min(p.y,q.y)-m<N)||!(Mathf.Max(p.y,q.y)+m>0f))return;
   float dx=q.x-p.x,dy=q.y-p.y,l2=dx*dx+dy*dy,l=Mathf.Sqrt(l2),lo=Mathf.Min(p.x,q.x)-m,hi=Mathf.Max(p.x,q.x)+m,half=Math.Abs(dy)>1e-3f?m*l/Math.Abs(dy):1e9f,slope=Math.Abs(dy)>1e-3f?dx/dy:0f,inv=l2>1e-6f?1f/l2:0f,full=(r-.5f)*(r-.5f),none=(r+.5f)*(r+.5f);bool solid=c.a==255;Color32[] o=px;byte[] ins=inside;int y0=(int)Mathf.Clamp(Mathf.Min(p.y,q.y)-m,0f,N-1f),y1=(int)Mathf.Clamp(Mathf.Max(p.y,q.y)+m,0f,N-1f);
   for(int j=y0;j<=y1;j++){float fy=j+.5f-p.y,mid=p.x+fy*slope;int x0=(int)Mathf.Clamp(Mathf.Max(lo,mid-half),0f,N-1f),x1=(int)Mathf.Clamp(Mathf.Min(hi,mid+half),0f,N-1f),at=j*N+x0;
    for(int i=x0;i<=x1;i++,at++){byte rim=ins[at];if(rim==0)continue;float fx=i+.5f-p.x,t=(fx*dx+fy*dy)*inv;t=t<0f?0f:t>1f?1f:t;float ex=fx-dx*t,ey=fy-dy*t,d=ex*ex+ey*ey;if(d>=none)continue;if(d<=full&&rim==255&&solid){o[at]=c;continue;}Ink(at,d<=full?1f:r+.5f-Mathf.Sqrt(d),c);}}}
  // A mark: 0 round, 1 a triangle, 2 a square standing on its corner, 3 an arrow (the player). edge: past the rim it stays on it
  public void Dot(Vector3 at,float r,Color32 c,bool edge,int shape=0){string name=Named??"",kind=Kind??"";Named=Kind="";if(Sink!=null){Sink.Add(new RmSpot{At=at,R=r,C=c,Edge=edge,Shape=shape,Name=name,Kind=kind.Length>0?kind:name});return;}Vector2 p=To(at),m=p-Vector2.one*(N*.5f);float l=m.magnitude,most=N*.5f-r-5f;if(!(l<1e7f))return;if(l>most){if(!edge)return;p=Vector2.one*(N*.5f)+m*(most/l);}Color32 dark=new Color32(6,8,12,235);if(shape==0){Dab(p.x,p.y,r+1.6f,dark);Dab(p.x,p.y,r,c);}else{Shape(p,r+2.2f,shape,dark);Shape(p,r,shape,c);}}
  void Shape(Vector2 p,float r,int shape,Color32 c){int x0=Mathf.Max(0,(int)(p.x-r*1.5f)),x1=Mathf.Min(N-1,(int)(p.x+r*1.5f)+1),y0=Mathf.Max(0,(int)(p.y-r*1.5f)),y1=Mathf.Min(N-1,(int)(p.y+r*1.5f)+1);
   for(int j=y0;j<=y1;j++)for(int i=x0;i<=x1;i++){float x=Math.Abs(i+.5f-p.x),y=j+.5f-p.y,d;if(shape==2)d=(x+Math.Abs(y))*.707f-r*.85f;else if(shape==1)d=Math.Max(x*.866f+y*.5f-r*.55f,-y-r*.55f);else d=Math.Max(x*.93f+y*.37f-r*.5f,-y-r*.4f-x*.55f);Ink(j*N+i,.5f-d,c);}}
  public void End(){Tex.SetPixels32(px);Tex.Apply(false);}
  public bool Due(){if(Time.realtimeSinceStartup<next)return false;next=Time.realtimeSinceStartup+.05f;return true;}
  public Color32 At(int x,int y){return px[y*N+x];}public Color32[] All{get{return px;}}
  public void Free(){if(tex!=null)UnityEngine.Object.Destroy(tex);tex=null;}
 }

 // Sounds made in code (the mod ships no recordings): an engine that follows the revs, tyres, nitro, knocks, a siren.
 public sealed partial class RmSound {
  const int Rate=22050;public static float Volume=.7f;
  GameObject go;AudioSource engine,rival,tyres,rush,siren,shots;AudioClip thud,crunch,beep,go_,gate,pop,smash;
  public static float[] Engine(){int n=Rate;float[] d=new float[n];System.Random r=new System.Random(5);float[] rough=new float[60];for(int i=0;i<60;i++)rough[i]=.8f+.4f*(float)r.NextDouble(); /* 60 firings a second, each a little different */
   for(int i=0;i<n;i++){float t=i/(float)Rate*60f;int k=(int)t%60;float p=t-(int)t,a=Mathf.Exp(-5f*p)*Mathf.Sin(2f*Mathf.PI*p*2f)+.45f*Mathf.Exp(-3f*p)*Mathf.Sin(2f*Mathf.PI*p*5f)+.25f*Mathf.Sin(2f*Mathf.PI*p);d[i]=Mathf.Clamp(a*rough[k]*.62f,-1f,1f);}return d;}
  // v22: an engine of its own for each kind of car, made on another thread the first time one is needed (a second of work); the four cylinders' till then.
  readonly AudioClip[] voices=new AudioClip[7];readonly float[][] made=new float[7][];readonly bool[] asked=new bool[7];int mineIs,nearIs;float nearFor;
  AudioClip VoiceOf(int k){if(voices[k]!=null)return voices[k];float[] d=System.Threading.Thread.VolatileRead(ref ready[k])!=0?made[k]:null;if(d!=null){made[k]=null;return voices[k]=Clip("engine "+k,d);}if(!asked[k]){asked[k]=true;System.Threading.ThreadPool.QueueUserWorkItem(delegate{try{made[k]=EngineSound.Make((EngineVoice)k);System.Threading.Thread.VolatileWrite(ref ready[k],1);}catch(Exception){}});}return null;}
  readonly int[] ready=new int[7];
  // Whose engine is heard: the player's own, and of the car nearest to it.
  public void Voice(EngineVoice mine,EngineVoice near,float dt){if(engine==null)return;Put(engine,(int)mine,ref mineIs);if((int)near!=nearIs&&(nearFor+=dt)>.8f){Put(rival,(int)near,ref nearIs);if((int)near==nearIs)nearFor=0f;}}
  void Put(AudioSource s,int k,ref int now){if(k==now)return;AudioClip c=VoiceOf(k);if(c==null)return;now=k;s.clip=c;s.Play();}
  static float[] Noise(float seconds,float low,float high,int seed,Func<float,float> shape){int n=(int)(Rate*seconds);float[] d=new float[n];System.Random r=new System.Random(seed);float a=0f,b=0f;for(int i=0;i<n;i++){float w=(float)r.NextDouble()*2f-1f;a+=(w-a)*high;b+=(a-b)*low;d[i]=(a-b)*shape(i/(float)n);}float m=.001f;foreach(float x in d)m=Math.Max(m,Math.Abs(x));for(int i=0;i<n;i++)d[i]*=.9f/m;return d;}
  // a loop without a click: its end faded into its start
  static float[] Loop(float[] d){int f=Rate/10,n=d.Length-f;float[] o=new float[n];for(int i=0;i<n;i++)o[i]=i<f?Mathf.Lerp(d[n+i],d[i],i/(float)f):d[i];return o;}
  static float[] Tone(float seconds,Func<float,float> hz,Func<float,float> amp){int n=(int)(Rate*seconds);float[] d=new float[n];float p=0f;for(int i=0;i<n;i++){float t=i/(float)Rate;p+=hz(t)/Rate;d[i]=Mathf.Sin(2f*Mathf.PI*p)*amp(t)*.7f;}return d;}
  static AudioClip Clip(string name,float[] d){AudioClip c=AudioClip.Create(name,d.Length,1,Rate,false);c.SetData(d,0);return c;}
  public void Start(){try{go=new GameObject("RaceLab racer mode sounds");Camera cam=Camera.main;if(cam!=null)go.transform.SetParent(cam.transform,false);
    AudioClip e=Clip("engine",Engine());voices[0]=e;engine=Source(e,true);rival=Source(e,true);
    float[] sq=Loop(Noise(1.2f,.25f,.5f,2,x=>1f));for(int i=0;i<sq.Length;i++){float t=i/(float)sq.Length;sq[i]=sq[i]*.45f+.4f*Mathf.Sin(2f*Mathf.PI*t*990f)*(.7f+.3f*Mathf.Sin(2f*Mathf.PI*t*23f));}tyres=Source(Clip("tyres",sq),true);
    rush=Source(Clip("nitro",Loop(Noise(1.2f,.02f,.35f,3,x=>1f))),true);siren=Source(Clip("siren",Tone(2f,t=>900f+450f*Mathf.Sin(2f*Mathf.PI*t*.5f),t=>1f)),true);shots=Walled("shots");shots.spatialBlend=0f;
    thud=Clip("thud",Noise(.35f,.004f,.06f,4,x=>Mathf.Exp(-9f*x)));crunch=Clip("crunch",Noise(.8f,.02f,.3f,6,x=>Mathf.Exp(-6f*x)*(.7f+.3f*Mathf.Sin(x*90f))));smash=Clip("smash",Noise(.5f,.3f,.8f,7,x=>Mathf.Exp(-7f*x)));
    beep=Clip("beep",Tone(.18f,t=>620f,t=>Mathf.Clamp01((.18f-t)*20f)));go_=Clip("go",Tone(.6f,t=>930f,t=>Mathf.Clamp01((.6f-t)*4f)));gate=Clip("gate",Tone(.35f,t=>t<.12f?660f:990f,t=>Mathf.Clamp01((.35f-t)*6f)));pop=Clip("pop",Noise(.16f,.02f,.4f,9,x=>Mathf.Exp(-14f*x)));ExtraStart();}
   catch(Exception ex){Debug.LogWarning("[RaceLab] Racer mode sounds off: "+ex.Message);Stop();}}
  AudioSource Source(AudioClip c,bool loop){AudioSource s=Walled(c.name);s.clip=c;s.loop=loop;s.volume=0f;s.spatialBlend=0f;s.playOnAwake=false;s.Play();return s;}
  internal static float Master{get{float m=1f;try{m=AudioManager.instance.MasterVolume;}catch(Exception){}return Volume*m;}}
  public bool Off; /* v25: the engine is switched off */public float Loud=1f,Deep=1f; // v22: what the player's exhaust makes of its engine (RacerModeCustom.cs)
  public void Tick(RmCar car,float near,float nearRpm,float cop,bool quiet){if(go==null||engine==null||!RmMath.Ok(car.Rpm)||!RmMath.Ok(car.Speed))return;float v=quiet?0f:Master;
   engine.pitch=Mathf.Lerp(EngineSound.LowPitch[mineIs],EngineSound.HighPitch[mineIs],car.Rpm)*Deep*(car.Focused?.6f:1f);engine.volume=Off?0f:v*Loud*Mathf.Lerp(.22f,.5f,car.Rpm)*(car.ShiftCut>0f?.6f:1f);
   rival.pitch=Mathf.Lerp(EngineSound.LowPitch[nearIs],EngineSound.HighPitch[nearIs],nearRpm)*.94f;rival.volume=v*.35f*Mathf.Clamp01(1f-near/45f);
   float slide=car.Grounded&&(car.Drifting||car.Burn>0f)?Mathf.Clamp01(.35f+car.Speed/40f):0f;tyres.volume=Mathf.MoveTowards(tyres.volume,v*.4f*slide,Time.unscaledDeltaTime*3f);tyres.pitch=.85f+car.Speed*.006f;
   float r=car.Boost>0f||car.Slip>0f?1f:Mathf.Clamp01((car.Speed-25f)/60f)*.35f;rush.volume=Mathf.MoveTowards(rush.volume,v*.45f*r,Time.unscaledDeltaTime*2.5f);rush.pitch=.8f+car.Speed*.008f;
   siren.volume=v*.3f*Mathf.Clamp01(1f-cop/130f);Extra(v);Trial(quiet);}
  public void Hiss(){if(shots!=null&&rush!=null&&rush.clip!=null)shots.PlayOneShot(rush.clip,Master*.4f);} // the purge
  public void Hit(float speed,byte kind){if(shots==null)return;float v=Master*Mathf.Clamp01(.2f+speed/28f);shots.PlayOneShot(kind==2?smash:speed>9f?crunch:thud,v);}
  public void Beep(bool last){if(shots!=null)shots.PlayOneShot(last?go_:beep,Master*.6f);}
  public void Gate(){if(shots!=null)shots.PlayOneShot(gate,Master*.6f);}
  public void Pop(){if(shots!=null)shots.PlayOneShot(pop,Master*.4f);}
  public void Stop(){ExtraStop();if(go!=null)UnityEngine.Object.Destroy(go);for(int i=0;i<voices.Length;i++){if(voices[i]!=null)UnityEngine.Object.Destroy(voices[i]);voices[i]=null;asked[i]=false;ready[i]=0;}mineIs=nearIs=0;echoes=0;walls=tryFor=0f;go=null;engine=null;shots=null;}
 }

 // One thing drawn on the screen, as the offline tests see it (VerifyScreen.cs).
 public struct RmMark {public char Kind;public Rect R;public Color C;public string T;public float Size,Deg;public int What,Cell;public TextAnchor A;public bool Lean;public Vector2 Mid;public Rect Uv;} // Kind: F a plate, I an icon, T words, P a picture
 // Drawing for racer mode's screen (OnGUI, Repaint only): the plates, icons and font of the RaceLab windows (StreetUI.cs),
 // sized for a 1080-line screen. K: pixels to one of its units; Zoom: the player's own size, only while the instruments are drawn.
 public static class RmDraw {
  public static float Zoom=1f;public static float K{get{return Base*Zoom;}}
  static float Base{get{return Probe!=null?RmHudMath.Scale(ProbeW,ProbeH):RmHudMath.Scale(Screen.width,Screen.height);}}
  // (tests: with Probe set nothing is drawn, it is written down instead)
  public static List<RmMark> Probe;public static float ProbeW=1920f,ProbeH=1080f;public static float W{get{return Probe!=null?ProbeW:Screen.width;}}public static float H{get{return Probe!=null?ProbeH:Screen.height;}}
  static readonly Dictionary<int,GUIStyle> styles=new Dictionary<int,GUIStyle>();static Font face;static readonly GUIContent words=new GUIContent();
  internal static void Forget(){styles.Clear();warmK=0f;}
  public static GUIStyle Style(float size,TextAnchor a,bool lean=false,bool wrap=false){Font f=Ui.Face;if(!ReferenceEquals(f,face)||styles.Count>240){styles.Clear();face=f;}int px=Mathf.Max(9,Mathf.RoundToInt(size*K)),key=px<<6|(int)a<<2|(lean?2:0)|(wrap?1:0);GUIStyle s;if(!styles.TryGetValue(key,out s)){s=new GUIStyle(){fontSize=px,fontStyle=lean?FontStyle.BoldAndItalic:wrap?FontStyle.Normal:FontStyle.Bold,alignment=a,wordWrap=wrap,clipping=TextClipping.Overflow};s.font=f!=null?f:GUI.skin.font;s.normal.textColor=Color.white;styles[key]=s;}return s;}
  // v21: the letters the instruments need, in the sizes they need them, made one size a picture from the moment the mode
  // opens - not in the middle of a race (each new size makes the font's picture grow). Big: the leaning ones.
  static readonly float[] bigSizes={92f,78f,66f,54f,44f,42f,38f,32f},plainSizes={34f,31f,27f,26f,25f,24f,22f,20f,19f,18f,17f,16f,15f,13f};static int warmAt;static float warmK;
  const string Figures="0123456789",Letters="0123456789ABCDEFGHIJKLMNOPQRSTUVWXYZ .,:;!?+-/()'&",All="0123456789ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz .,:;!?+-/()'&%$";
  internal static void Warm(){Font f=Ui.Face;if(f==null||Probe!=null)return;if(warmK!=K){warmK=K;warmAt=0;}int n=bigSizes.Length+plainSizes.Length;if(warmAt>=n)return;int i=warmAt++;bool big=i<bigSizes.Length;float z=big?bigSizes[i]:plainSizes[i-bigSizes.Length];f.RequestCharactersInTexture(big?z==66f?Figures+"R":Letters:All,Mathf.Max(9,Mathf.RoundToInt(z*K)),big?FontStyle.BoldAndItalic:FontStyle.Bold);}
  static bool Paint{get{return Event.current.type==EventType.Repaint;}}
  // Words with a shadow (over the city), and without (on a plate).
  public static void Text(Rect r,string t,float size,Color c,TextAnchor a=TextAnchor.MiddleLeft){Put(r,t,size,c,a,false,true);}
  public static void Big(Rect r,string t,float size,Color c,TextAnchor a=TextAnchor.MiddleLeft){Put(r,t,size,c,a,true,true);}
  public static void Plain(Rect r,string t,float size,Color c,TextAnchor a=TextAnchor.MiddleLeft){Put(r,t,size,c,a,false,false);}
  static void Put(Rect r,string t,float size,Color c,TextAnchor a,bool lean,bool shadow){if(string.IsNullOrEmpty(t)||!(c.a>.004f))return;if(lean&&RmNeon.On&&RmNeon.Can(t)){RmNeon.Words(r,t,size*K,c,a);return;}if(Probe!=null){if(shadow)Probe.Add(new RmMark{Kind='T',R=new Rect(r.x+2f,r.y+2f,r.width,r.height),T=t,Size=size*K,C=new Color(0f,0f,0f,.7f*c.a),A=a,Lean=lean});Probe.Add(new RmMark{Kind='T',R=r,T=t,Size=size*K,C=c,A=a,Lean=lean});return;}
   if(!Paint)return;GUIStyle s=Style(size,a,lean);words.text=t;Color o=GUI.color;if(shadow){float d=Mathf.Max(1f,size*K*.05f);GUI.color=new Color(0f,0f,0f,.72f*c.a);GUI.Label(new Rect(r.x+d,r.y+d,r.width,r.height),words,s);}GUI.color=c;GUI.Label(r,words,s);GUI.color=o;}
  public static float Wide(string t,float size,bool lean=false){if(string.IsNullOrEmpty(t))return 0f;if(lean&&RmNeon.On&&RmNeon.Can(t))return RmNeon.Wide(t,size*K);if(Probe!=null)return t.Length*size*K*.55f;words.text=t;return Style(size,TextAnchor.MiddleLeft,lean).CalcSize(words).x;}
  // A paragraph (lines broken to fit), and how high it is.
  public static float Tall(string t,float size,float width){if(Probe!=null)return Mathf.Ceil(t.Length*size*K*.52f/Mathf.Max(1f,width)*1.04f)*size*K*1.36f;words.text=t;return Style(size,TextAnchor.UpperLeft,false,true).CalcHeight(words,width);}
  public static void Para(Rect r,string t,float size,Color c){if(Probe!=null){Probe.Add(new RmMark{Kind='W',R=r,T=t,Size=size*K,C=c});return;}if(!Paint)return;GUIStyle s=Style(size,TextAnchor.UpperLeft,false,true);words.text=t;Color o=GUI.color;GUI.color=c;GUI.Label(r,words,s);GUI.color=o;}
  public static void Fill(Rect r,float round,Color c){if(!(c.a>.004f)||!(r.width>=1f)||!(r.height>=1f))return;if(Probe!=null){Probe.Add(new RmMark{Kind='F',R=r,Size=round,C=c});return;}Ui.Fill(r,round,c);}
  public static void Icon(Rect r,Ic i,Color c){if(i==Ic.None||!(c.a>.004f))return;if(Probe!=null){Probe.Add(new RmMark{Kind='I',R=r,What=(int)i,C=c});return;}Ui.Icon(r,i,c);}
  public static void Box(Rect r,Color c){Fill(r,0f,c);}
  // A car maker's badge (false: nobody knows it, nothing was drawn).
  public static bool Badge(Rect r,string maker,float a=1f){if(CarLogos.Index(maker)<0)return false;if(Probe!=null){Probe.Add(new RmMark{Kind='M',R=r,C=new Color(1f,1f,1f,a)});return true;}return CarLogos.Draw(r,maker,a);}
  // The same, and for a maker without one a plain round tile with the first letters of its name (the mod's own look: nobody's badge). False: nobody knows who made it.
  static readonly Dictionary<string,string> letters=new Dictionary<string,string>();static readonly Color TileRim=new Color(.42f,.48f,.57f,1f),TileFill=new Color(.13f,.16f,.205f,1f);
  public static bool Badge(Rect r,string maker,string brand,float a=1f){if(Badge(r,maker,a))return true;if(string.IsNullOrEmpty(brand))return false;string t;if(!letters.TryGetValue(brand,out t))letters[brand]=t=DealerBook.Initials(brand);if(t.Length==0)return false;
   float d=Mathf.Min(r.width,r.height),e=Mathf.Max(1f,d*.045f);Rect q=new Rect(r.center.x-d*.5f,r.center.y-d*.5f,d,d);Color o=TileRim,f=TileFill;o.a=f.a=a;Fill(q,d*.5f,o);Fill(new Rect(q.x+e,q.y+e,d-2f*e,d-2f*e),d*.5f-e,f);Plain(q,t,(t.Length>2?.3f:.4f)*d/K,new Color(.93f,.95f,.98f,a),TextAnchor.MiddleCenter);return true;}
  // A straight line on the screen (the big map: the way there).
  public static void Line(Vector2 a,Vector2 b,float wide,Color c){Vector2 d=b-a;float l=d.magnitude;if(!(l>.5f)||!(l<1e5f)||!RmMath.Ok(a.x+a.y))return;Rect r=new Rect(a.x-wide*.4f,a.y-wide*.5f,l+wide*.8f,wide);if(Probe!=null){Probe.Add(new RmMark{Kind='L',R=new Rect(Mathf.Min(a.x,b.x),Mathf.Min(a.y,b.y),Math.Abs(d.x),Math.Abs(d.y)),C=c});return;}if(!Paint)return;Color o=GUI.color;Matrix4x4 m=GUI.matrix;GUIUtility.RotateAroundPivot(Mathf.Atan2(d.y,d.x)*Mathf.Rad2Deg,a);GUI.color=c;GUI.DrawTexture(r,Texture2D.whiteTexture);GUI.matrix=m;GUI.color=o;}
  // The dark plate everything stands on.
  public static readonly Color Dark=new Color(.05f,.062f,.082f,.84f);
  public static void Plate(Rect r,Color edge){Fill(r,10f*K,Dark);if(edge.a>0f)Fill(new Rect(r.x+5f*K,r.y+9f*K,Mathf.Max(2f,3f*K),r.height-18f*K),1.5f*K,edge);}
  public static void Bar(Rect r,float f,Color c){Fill(r,r.height*.5f,new Color(.35f,.4f,.48f,.55f));if(f>.005f)Fill(new Rect(r.x,r.y,Mathf.Max(r.height,r.width*Mathf.Clamp01(f)),r.height),r.height*.5f,c);}
  // One of RmArt's pictures, turned about `mid` (degrees clockwise). cell: which one of the quarter rings.
  public static void Pic(Rect r,RmPic p,Color c,float deg=0f,Vector2 mid=default(Vector2),int cell=-1){if(!(c.a>.004f)||!RmMath.Ok(deg)||!(r.width>0f)||!RmMath.Ok(r.x+r.y+r.width+r.height))return;if(Probe!=null){Probe.Add(new RmMark{Kind='P',R=r,What=(int)p,C=c,Deg=deg,Mid=mid,Cell=cell});return;}
   if(!Paint)return;Texture2D t=RmArt.Get(p);if(t==null)return;Color o=GUI.color;Matrix4x4 m=GUI.matrix;if(deg!=0f)GUIUtility.RotateAroundPivot(deg,mid);GUI.color=c;if(cell<0)GUI.DrawTexture(r,t);else GUI.DrawTextureWithTexCoords(r,t,new Rect((cell&7)/8f+.0005f,(cell>>3)/4f+.001f,.124f,.248f));if(deg!=0f)GUI.matrix=m;GUI.color=o;}
  // An arc round `mid` from -135 degrees on, f of its three quarters; reach: the outside of its band.
  public static void Arc(Vector2 mid,float reach,float f,Color c){int whole,part;RmHudMath.Arc(f,out whole,out part);float s=reach/.968f;Rect r=new Rect(mid.x,mid.y-s,s,s);for(int q=0;q<whole;q++)Pic(r,RmPic.Arc,c,-135f+90f*q,mid,RmHudMath.Fine-1);if(part>0)Pic(r,RmPic.Arc,c,-135f+90f*whole,mid,part-1);}
  public static void Image(Rect r,Texture t,Color c){if(Probe!=null){Probe.Add(new RmMark{Kind='M',R=r,C=c});return;}if(!Paint||t==null)return;Color o=GUI.color;GUI.color=c;GUI.DrawTexture(r,t);GUI.color=o;}
  // Everything until Level is drawn k times as big about `mid` (words are made at their own size once, not at every size on the way).
  static Matrix4x4 flat;public static void Grow(Vector2 mid,float k){if(Probe!=null||!Paint)return;flat=GUI.matrix;if(k>0f&&Math.Abs(k-1f)>.002f)GUIUtility.ScaleAroundPivot(new Vector2(k,k),mid);}public static void Level(){if(Probe!=null||!Paint)return;GUI.matrix=flat;}
  // Only what lies in r is drawn until Whole; places stay the same.
  public static void Clip(Rect r){if(Probe!=null){Probe.Add(new RmMark{Kind='[',R=r});return;}GUI.BeginClip(r,new Vector2(-r.x,-r.y),Vector2.zero,false);}public static void Whole(){if(Probe!=null){Probe.Add(new RmMark{Kind=']'});return;}GUI.EndClip();}
  // an arrow pointing the way (0 up)
  public static void Pointer(Vector2 at,float size,float degrees,Color c){Pic(new Rect(at.x-size*.58f,at.y-size*.58f,size*1.16f,size*1.16f),RmPic.Arrow,new Color(0f,0f,0f,c.a*.65f),degrees==0f?.001f:degrees,at);Pic(new Rect(at.x-size*.5f,at.y-size*.5f,size,size),RmPic.Arrow,c,degrees==0f?.001f:degrees,at);}
  // the edge of the screen in a colour, soft (the special moves, the police)
  public static void Tint(Color c){Pic(new Rect(0f,0f,W,H),RmPic.Edge,c);}
  public static string Clock(float t){if(!(t>=0f)||t>1e6f)return "--";int c=(int)(t*100f+.5f),m=c/6000;return m+":"+((c-m*6000)/100f).ToString("00.00",System.Globalization.CultureInfo.InvariantCulture);}
  public static string Place(int p){int t=p%100;return p+(t>10&&t<14?"th":p%10==1?"st":p%10==2?"nd":p%10==3?"rd":"th");}
 }
}
