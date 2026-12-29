using System;
using System.Collections.Generic;
using ColossalFramework;
using UnityEngine;
namespace CitiesStreetRacing {
 // v21: the big map of the city (M, or down on the D-pad). It is painted once, a slice a frame while the game stands still: the
 // land and the water, then every street. Zoomed in, the part on the screen is painted again, sharper, and laid over it. What
 // moves or can be chosen (races, garages, the others, the way there) is drawn over it as signs, sharp at any size.
 public sealed class RmWay {public Vector2[] P;public float Half;public byte Kind;public ushort Seg;} // Kind: 0 a tunnel, 1 a street, 2 on a bridge, 3 a motorway
 public sealed class RmPlace {public Vector3 At;public Color C=Color.white;public Ic Icon;public float R=8f,Deg;public int Shape;public string Name="",Line="";public object What;public List<RaceFact> Facts;public bool Live;} // Live: v35, another player: it moves, and its name is always there
  // Facts: v34, all about a race // Shape: 0 a disc, 1 the player's arrow, 2 a small dot that can't be chosen

 // The land under it, on a coarse grid: how it is lit from the north-west, and where water stands. No engine calls.
 public sealed class RmLand {
  public readonly int N;public float X0,Z0,Span;readonly float[] h,wet,lit;
  public RmLand(int n){N=n;h=new float[n*n];wet=new float[n*n];lit=new float[n*n];}
  public Vector2 Place(int i,int j){return new Vector2(X0+Span*i/(N-1),Z0+Span*j/(N-1));}
  public void Set(int i,int j,float high,float depth){h[j*N+i]=RmMath.Ok(high)?high:0f;wet[j*N+i]=RmMath.Ok(depth)?Mathf.Clamp01(depth*.5f):0f;}
  public void Light(){float step=Span/(N-1);for(int j=0;j<N;j++)for(int i=0;i<N;i++){float x=h[j*N+Math.Min(N-1,i+1)]-h[j*N+Math.Max(0,i-1)],z=h[Math.Min(N-1,j+1)*N+i]-h[Math.Max(0,j-1)*N+i];lit[j*N+i]=Mathf.Clamp((x-z)/(2f*step)*1.6f,-.5f,.6f);}} /* (up towards the south-east: lit) */
  // One line of a picture of it: n points from x on, `step` apart.
  public void Row(Color32[] into,int at,int n,float x,float z,float step){float v=Mathf.Clamp((z-Z0)/Span*(N-1),0f,N-1.001f),u=(x-X0)/Span*(N-1),du=step/Span*(N-1);int j=(int)v;float g=v-j;int a=j*N,b=a+N;
   for(int k=0;k<n;k++,u+=du){float q=u<0f?0f:u>N-1.001f?N-1.001f:u;int i=(int)q;float f=q-i,e=1f-f,w=(wet[a+i]*e+wet[a+i+1]*f)*(1f-g)+(wet[b+i]*e+wet[b+i+1]*f)*g,l=(lit[a+i]*e+lit[a+i+1]*f)*(1f-g)+(lit[b+i]*e+lit[b+i+1]*f)*g,s=1f+l;w=(w-.3f)*5f;w=w<0f?0f:w>1f?1f:w;
    into[at+k]=new Color32((byte)((44f*(1f-w)+17f*w)*s),(byte)((54f*(1f-w)+44f*w)*(w>.5f?1f:s)),(byte)((52f*(1f-w)+72f*w)*(w>.5f?1f:s)),255);}}
 }

 // A picture of a part of the city (Span metres wide), painted a little at a time. No engine calls but the texture's (Show).
 public sealed class RmPlot {
  public readonly int W,H;public readonly Color32[] Px;public float X0,Z0,Span,AtX,AtZ,AtSpan;public bool Done,Shown;Texture2D tex;RmLand land;List<RmWay> ways;int row,way,kind;
  public RmPlot(int w,int h){W=w;H=h;Px=new Color32[w*h];}
  public void Begin(float x0,float z0,float span,RmLand l,List<RmWay> w){X0=x0;Z0=z0;Span=span;land=l;ways=w;row=way=kind=0;Done=Shown=false;}
  static readonly Color32[] Inks={new Color32(70,78,92,255),new Color32(150,160,178,255),new Color32(186,194,208,255),new Color32(226,188,112,255)};
  // A slice of the work; false: it is finished.
  public bool Step(){if(Done||land==null)return false;float s=Span/W;if(row<H){for(int k=0;k<8&&row<H;k++,row++)land.Row(Px,row*W,W,X0+.5f*s,Z0+(row+.5f)*s,s);return true;}
   for(int k=0;k<60;k++){if(way>=ways.Count){way=0;if(++kind>3){Done=true;return false;}}if(ways.Count==0)continue;RmWay w=ways[way++];if(w.Kind!=kind)continue;for(int i=0;i+1<w.P.Length;i++)Line(w.P[i],w.P[i+1],w.Half*2f*(kind==3?1.15f:1f),Inks[kind],kind==0?.7f:kind==3?1.7f:1.15f);}return true;}
  // A smooth line with round ends, never thinner than `least` dots.
  public void Line(Vector2 a,Vector2 b,float wide,Color32 c,float least){float k=W/Span,px=(a.x-X0)*k,py=(a.y-Z0)*k,qx=(b.x-X0)*k,qy=(b.y-Z0)*k,r=Mathf.Max(least,wide*k)*.5f,m=r+1f;if(!RmMath.Ok(px+py+qx+qy)||Math.Min(px,qx)-m>=W||Math.Max(px,qx)+m<=0f||Math.Min(py,qy)-m>=H||Math.Max(py,qy)+m<=0f)return;
   float dx=qx-px,dy=qy-py,l2=dx*dx+dy*dy,l=Mathf.Sqrt(l2),lo=Math.Min(px,qx)-m,hi=Math.Max(px,qx)+m,half=Math.Abs(dy)>1e-3f?m*l/Math.Abs(dy):1e9f,slope=Math.Abs(dy)>1e-3f?dx/dy:0f,inv=l2>1e-6f?1f/l2:0f;int y0=(int)Mathf.Clamp(Math.Min(py,qy)-m,0f,H-1f),y1=(int)Mathf.Clamp(Math.Max(py,qy)+m,0f,H-1f);
   for(int j=y0;j<=y1;j++){float fy=j+.5f-py,mid=px+fy*slope;int x0=(int)Mathf.Clamp(Math.Max(lo,mid-half),0f,W-1f),x1=(int)Mathf.Clamp(Math.Min(hi,mid+half),0f,W-1f),at=j*W+x0;for(int i=x0;i<=x1;i++,at++){float fx=i+.5f-px,t=(fx*dx+fy*dy)*inv;t=t<0f?0f:t>1f?1f:t;float ex=fx-dx*t,ey=fy-dy*t,over=r+.5f-Mathf.Sqrt(ex*ex+ey*ey);if(over<=0f)continue;
     if(over>=1f){Px[at]=c;continue;}int f=(int)(over*256f);Color32 o=Px[at];o.r=(byte)(o.r+((c.r-o.r)*f>>8));o.g=(byte)(o.g+((c.g-o.g)*f>>8));o.b=(byte)(o.b+((c.b-o.b)*f>>8));Px[at]=o;}}}
  public Color32 Ink(Vector2 p){int x=Mathf.Clamp((int)((p.x-X0)/Span*W),0,W-1),y=Mathf.Clamp((int)((p.y-Z0)/Span*W),0,H-1);return Px[y*W+x];}
  public Texture2D Tex{get{return tex;}}
  public void Show(){if(tex==null)tex=new Texture2D(W,H,TextureFormat.RGBA32,false){wrapMode=TextureWrapMode.Clamp,hideFlags=HideFlags.HideAndDontSave};tex.SetPixels32(Px);tex.Apply(false);Shown=true;AtX=X0;AtZ=Z0;AtSpan=Span;} // (AtX ..: the part that is on the texture, while the next is being painted)
  public void Free(){if(tex!=null)UnityEngine.Object.Destroy(tex);tex=null;Shown=false;}
 }

 // How the city lies on the screen: north is up.
 public sealed class RmCityView {
  public Rect R;public Vector2 C;public float S=.1f,Least=.02f,Most=2.2f,X0=-1000f,Z0=-1000f,Span=2000f; // C: the place in the middle of R; S: pixels to a metre
  public Vector2 To(float x,float z){return new Vector2(R.center.x+(x-C.x)*S,R.center.y-(z-C.y)*S);}public Vector2 To(Vector3 p){return To(p.x,p.z);}
  public Vector2 From(Vector2 m){return new Vector2(C.x+(m.x-R.center.x)/S,C.y-(m.y-R.center.y)/S);}
  public void Fit(Rect r,float k){R=r;Least=Mathf.Min(r.width,r.height)/Mathf.Max(100f,Span)*.9f;Most=Mathf.Max(Least*1.5f,2.2f*k);S=Mathf.Clamp(S,Least,Most);Keep();}
  public void Zoom(float by,Vector2 about){if(!RmMath.Ok(by)||!(by>0f))return;Vector2 w=From(about);S=Mathf.Clamp(S*by,Least,Most);C=new Vector2(w.x-(about.x-R.center.x)/S,w.y+(about.y-R.center.y)/S);Keep();}
  public void Pan(Vector2 px){if(!RmMath.Ok(px.x+px.y))return;C.x-=px.x/S;C.y+=px.y/S;Keep();}
  void Keep(){C.x=Mathf.Clamp(C.x,X0,X0+Span);C.y=Mathf.Clamp(C.y,Z0,Z0+Span);}
  public Rect Where(float x0,float z0,float span,float high){Vector2 a=To(x0,z0+high);return new Rect(a.x,a.y,span*S,high*S);}
  // The part of the city that the screen shows and a little more, for a picture w to h (span: how wide).
  public void Seen(int w,int h,out float x0,out float z0,out float span){span=Mathf.Max(R.width,R.height*w/h)/S*1.06f;x0=C.x-span*.5f;z0=C.y-span*h/w*.5f;}
 }

 // The map as it is drawn and worked: only RmDraw is called, so the tests can look at it offline (VerifyV21Show.cs).
 public sealed class RmCityScreen {
  public readonly RmCityView View=new RmCityView();public readonly List<RmPlace> Places=new List<RmPlace>();public readonly List<Vector2> Route=new List<Vector2>();public readonly List<RmSpot> Lines=new List<RmSpot>();public readonly List<RmPlace> Trail=new List<RmPlace>(); // Trail: the checkpoints of the race chosen
  public RmPlace Chosen,Under;public readonly RmItem[] Do=new RmItem[3];public string Foot="";public bool Cross;public string[] KeyNames=new string[0];public Color[] KeyC=new Color[0];public Ic[] KeyIcon=new Ic[0]; // Cross: chosen with the cross in the middle (keys, controller)
  readonly Rect[] at=new Rect[3];Rect card;bool held;float moved;int down=-1;Vector2 was;
  static readonly Color Gold=new Color(1f,.83f,.28f),Dim=new Color(.66f,.71f,.78f),Accent=new Color(1f,.42f,.122f),Way=new Color(1f,.7f,.18f);
  public RmPlace Near(Vector2 m){RmPlace best=null;float bd=1e9f;foreach(RmPlace p in Places){if(p.Shape!=0)continue;float d=(View.To(p.At)-m).magnitude-(p.R+7f)*RmDraw.K;if(d<0f&&d<bd){bd=d;best=p;}}return best;}
  // The next place from the one chosen, by how far it is from here.
  public RmPlace Next(Vector3 here,int d){List<RmPlace> l=new List<RmPlace>();foreach(RmPlace p in Places)if(p.Shape==0)l.Add(p);if(l.Count==0)return null;l.Sort((a,b)=>(a.At-here).sqrMagnitude.CompareTo((b.At-here).sqrMagnitude));int i=Chosen!=null?l.IndexOf(Chosen):-1;return i<0?l[d>0?0:l.Count-1]:l[RmHudMath.Step(i,d,l.Count)];}
  // ---- the mouse: the place under a click (null: none), whether it was a click on the map at all ----
  int Button(Vector2 m){if(Chosen==null)return -1;for(int i=0;i<3;i++)if(Do[i]!=null&&at[i].Contains(m))return i;return -1;}
  public void Down(Vector2 m){down=Button(m);held=down<0&&!(Chosen!=null&&card.Contains(m));moved=0f;was=m;}
  public void Drag(Vector2 m){if(!held)return;Vector2 d=m-was;was=m;moved+=d.magnitude;if(moved>5f*RmDraw.K)View.Pan(d);}
  public bool Up(Vector2 m){int b=Button(m),w=down;down=-1;if(w>=0){if(b==w)Do[b].Use();return false;}bool click=held&&moved<=5f*RmDraw.K;held=false;return click;}
  public void Hover(Vector2 m){Under=Near(m);}

  public void Draw(Texture whole,Rect wholeAt,Texture near,Rect nearAt,float part){float K=RmDraw.K,W=RmDraw.W,H=RmDraw.H;RmDraw.Box(new Rect(0f,0f,W,H),new Color(.05f,.065f,.08f,1f));if(whole!=null||RmDraw.Probe!=null)RmDraw.Image(wholeAt,whole,Color.white);if(near!=null)RmDraw.Image(nearAt,near,Color.white);
   Rect all=new Rect(0f,0f,W,H);if(Route.Count>1){Vector2 a=View.To(Route[0].x,Route[0].y);for(int i=1;i<Route.Count;i++){Vector2 b=View.To(Route[i].x,Route[i].y);if((b-a).sqrMagnitude<30f&&i+1<Route.Count)continue;Stroke(a,b,7f*K,Way,all);a=b;}} /* (from far off the small bends of a long way are left out) */foreach(RmSpot s in Lines)Stroke(View.To(s.At),View.To(s.To),Mathf.Max(3f*K,Mathf.Min(s.R*View.S,12f*K)),s.C,all);
   for(int i=0;i<Trail.Count;i++){Vector2 q=View.To(Trail[i].At);if(!all.Contains(q))continue;if(i>0)Stroke(View.To(Trail[i-1].At),q,2f*K,new Color(1f,1f,1f,.35f),all);Disc(q,Trail[i].R*K,Trail[i].C);}
   for(int pass=0;pass<2;pass++)foreach(RmPlace p in Places){if(p.Shape==2!=(pass==0))continue;Vector2 q=View.To(p.At);if(!RmMath.Ok(q.x+q.y)||q.x<-20f||q.y<-20f||q.x>W+20f||q.y>H+20f)continue;if(p.Shape==1){RmDraw.Pointer(q,34f*K,p.Deg,p.C);continue;}bool on=p==Chosen,hot=p==Under;float r=p.R*K*(on?1.35f:hot?1.18f:1f);if(on||hot)RmDraw.Fill(new Rect(q.x-r-4f*K,q.y-r-4f*K,2f*r+8f*K,2f*r+8f*K),r+4f*K,new Color(1f,1f,1f,on?.95f:.55f));Disc(q,r,p.C);
     if(p.Icon!=Ic.None)RmDraw.Icon(new Rect(q.x-r*.62f,q.y-r*.62f,r*1.24f,r*1.24f),p.Icon,new Color(.06f,.07f,.09f,1f));if(p.Shape==0&&p.Name.Length>0&&(on||hot||p.Live||View.S>.42f*K))RmDraw.Text(new Rect(q.x+r+7f*K,q.y-12f*K,300f*K,24f*K),p.Name,15f,Color.white);}
   if(Cross){Vector2 c=View.R.center;RmDraw.Box(new Rect(c.x-15f*K,c.y-1f*K,30f*K,2f*K),Color.white);RmDraw.Box(new Rect(c.x-1f*K,c.y-15f*K,2f*K,30f*K),Color.white);}
   // the title, what the colours mean, the keys
   RmDraw.Fill(new Rect(24f*K,20f*K,240f*K,50f*K),12f*K,RmDraw.Dark);RmDraw.Icon(new Rect(40f*K,32f*K,26f*K,26f*K),Ic.Pin,Accent);RmDraw.Plain(new Rect(78f*K,20f*K,180f*K,50f*K),part<1f?"City map  "+Mathf.RoundToInt(part*100f)+"%":"City map",22f,Color.white);
   if(KeyNames.Length>0){float y=84f*K;RmDraw.Fill(new Rect(24f*K,y,240f*K,(KeyNames.Length*27f+16f)*K),12f*K,RmDraw.Dark);y+=8f*K;for(int i=0;i<KeyNames.Length;i++,y+=27f*K){{Ic sign=i<KeyIcon.Length?KeyIcon[i]:Ic.None;float o=sign==Ic.None?6f:10f;Disc(new Vector2(47f*K,y+13.5f*K),o*K,KeyC[Math.Min(i,KeyC.Length-1)]);if(sign!=Ic.None)RmDraw.Icon(new Rect(40.5f*K,y+7f*K,13f*K,13f*K),sign,new Color(.06f,.07f,.09f,1f));}RmDraw.Plain(new Rect(66f*K,y,190f*K,27f*K),KeyNames[i],15f,new Color(.88f,.91f,.95f));}}
   float fw=Mathf.Min(W-40f*K,RmDraw.Wide(Foot,15f)+40f*K);RmDraw.Fill(new Rect((W-fw)*.5f,H-52f*K,fw,34f*K),17f*K,RmDraw.Dark);RmDraw.Plain(new Rect((W-fw)*.5f,H-52f*K,fw,34f*K),Foot,15f,new Color(.88f,.91f,.95f),TextAnchor.MiddleCenter);
   // the card of the place chosen
   if(Chosen==null)return;int n=0;for(int i=0;i<3;i++)if(Do[i]!=null)n++;float cw=430f*K;card=new Rect(W-cw-24f*K,20f*K,cw,(108f+n*54f)*K);{float more=FactsHigh(K,cw);card.height+=more;}RmDraw.Fill(card,14f*K,new Color(.05f,.062f,.082f,.95f));Disc(new Vector2(card.x+34f*K,card.y+34f*K),16f*K,Chosen.C);RmDraw.Icon(new Rect(card.x+24f*K,card.y+24f*K,20f*K,20f*K),Chosen.Icon==Ic.None?Ic.Pin:Chosen.Icon,new Color(.06f,.07f,.09f,1f));RmDraw.Plain(new Rect(card.x+62f*K,card.y+12f*K,cw-76f*K,44f*K),Chosen.Name,Chosen.Name.Length>26?17f:22f,Color.white);RmDraw.Para(new Rect(card.x+20f*K,card.y+58f*K,cw-40f*K,44f*K),Chosen.Line,15f,Dim);
   float by=Facts_(card.y+104f*K,K,cw);for(int i=0;i<3;i++){at[i]=new Rect();if(Do[i]==null)continue;Rect r=at[i]=new Rect(card.x+16f*K,by,cw-32f*K,46f*K);by+=54f*K;bool can=Do[i].Can;RmDraw.Fill(r,9f*K,i==0&&can?Accent:new Color(.17f,.205f,.26f,1f));RmDraw.Icon(new Rect(r.x+16f*K,r.y+12f*K,22f*K,22f*K),Do[i].Icon,Color.white);RmDraw.Plain(new Rect(r.x+52f*K,r.y,r.width,r.height),Do[i].Label,18f,can?Color.white:Dim);RmDraw.Plain(new Rect(r.x,r.y,r.width-14f*K,r.height),Do[i].Side,15f,can?new Color(1f,1f,1f,.75f):Dim,TextAnchor.MiddleRight);}}
  // The rows about a race: what it is on the left, the words beside it, a line each (broken where they are too long).
  readonly List<string> rowOf=new List<string>();static readonly Color[] Hards={new Color(.36f,.84f,.45f),new Color(.62f,.86f,.36f),new Color(1f,.83f,.28f),new Color(1f,.58f,.2f),new Color(1f,.32f,.28f)};
  List<string> Broken(string t,float w){rowOf.Clear();foreach(string p in t.Split('\n')){string left=p;while(left.Length>0&&rowOf.Count<6){int n=left.Length;if(RmDraw.Wide(left,15f)>w){n=left.LastIndexOf(' ');while(n>0&&RmDraw.Wide(left.Substring(0,n),15f)>w)n=left.LastIndexOf(' ',n-1);if(n<=0)n=left.Length;}rowOf.Add(left.Substring(0,n));left=left.Substring(n).TrimStart(' ');}}return rowOf;}
  float FactsHigh(float K,float cw){if(Chosen==null||Chosen.Facts==null)return 0f;float h=6f*K;foreach(RaceFact f in Chosen.Facts)h+=(Broken(f.Text,cw-168f*K).Count*20f+10f)*K;return h;}
  float Facts_(float y,float K,float cw){if(Chosen.Facts==null)return y;foreach(RaceFact f in Chosen.Facts){List<string> l=Broken(f.Text,cw-168f*K);RmDraw.Box(new Rect(card.x+20f*K,y-1f*K,cw-40f*K,1f*K),new Color(1f,1f,1f,.09f));RmDraw.Plain(new Rect(card.x+20f*K,y+4f*K,120f*K,20f*K),f.What,15f,Dim);
     for(int i=0;i<l.Count;i++)RmDraw.Plain(new Rect(card.x+146f*K,y+(4f+20f*i)*K,cw-160f*K,20f*K),l[i],15f,i==0&&f.Hard>=0?Hards[Mathf.Clamp(f.Hard,0,4)]:Color.white);
     if(f.Hard>=0)for(int i=0;i<5;i++)RmDraw.Fill(new Rect(card.xMax-(20f+(5-i)*17f)*K,y+9f*K,13f*K,10f*K),3f*K,i<=f.Hard?Hards[Mathf.Clamp(f.Hard,0,4)]:new Color(1f,1f,1f,.14f));y+=(l.Count*20f+10f)*K;}return y+6f*K;}
  static void Disc(Vector2 q,float r,Color c){c.a=1f;RmDraw.Fill(new Rect(q.x-r-2f,q.y-r-2f,2f*r+4f,2f*r+4f),r+2f,new Color(.02f,.03f,.04f,.9f));RmDraw.Fill(new Rect(q.x-r,q.y-r,2f*r,2f*r),r,c);}
  // Only the part of a line that is on the screen (a way across the city is thousands of pixels long when zoomed in).
  public static bool Cut(ref Vector2 a,ref Vector2 b,Rect r){float t0=0f,t1=1f;Vector2 d=b-a;for(int k=0;k<4;k++){float p=k==0?-d.x:k==1?d.x:k==2?-d.y:d.y,q=k==0?a.x-r.xMin:k==1?r.xMax-a.x:k==2?a.y-r.yMin:r.yMax-a.y;if(p==0f){if(q<0f)return false;continue;}float t=q/p;if(p<0f){if(t>t1)return false;if(t>t0)t0=t;}else{if(t<t0)return false;if(t<t1)t1=t;}}b=a+d*t1;a+=d*t0;return RmMath.Ok(a.x+a.y+b.x+b.y);}
  static void Stroke(Vector2 a,Vector2 b,float wide,Color c,Rect all){if(Cut(ref a,ref b,all))RmDraw.Line(a,b,wide,c);}
 }

 public sealed partial class RacerMode {
  bool bigMap,mapFromMenu;RmCityScreen cityMap;RmPlot mapAll,mapNear;RmLand mapLand;readonly List<RmWay> mapWays=new List<RmWay>();readonly Dictionary<ushort,int> mapWay=new Dictionary<ushort,int>();readonly List<RmSpot> mapSpots=new List<RmSpot>();int mapRow;float mapMoved;RmEvent pin; // pin: a place the player marked: the way there is shown as to a race
  readonly System.Diagnostics.Stopwatch mapClock=new System.Diagnostics.Stopwatch();Vector2 nearC;float nearS;
  bool MapUp{get{return bigMap&&menu;}}
  void OpenMap(bool fromMenu){if(me==null||graph==null)return;LayNow();menu=true;bigMap=true;mapFromMenu=fromMenu;mapMoved=Time.realtimeSinceStartup;if(cityMap==null)cityMap=new RmCityScreen();cityMap.Chosen=cityMap.Under=null;cityMap.Trail.Clear();if(mapAll==null)MapRead();
   RmCityView v=cityMap.View;if(mapAll!=null){v.X0=mapAll.X0;v.Z0=mapAll.Z0;v.Span=mapAll.Span;}v.C=RmMath.Flat(me.C.P);v.Fit(new Rect(0f,0f,Screen.width,Screen.height),RmHudMath.Scale(Screen.width,Screen.height));v.S=Mathf.Clamp(v.Least*2.6f,v.Least,v.Most);MapPlaces();}
  void MapFree(){if(mapAll!=null)mapAll.Free();if(mapNear!=null)mapNear.Free();mapAll=mapNear=null;mapLand=null;mapWays.Clear();mapWay.Clear();cityMap=null;bigMap=false;pin=null;}
  // Every street of the city, as it lies now (once a stay in racer mode: nobody builds while it is on).
  void MapRead(){mapWays.Clear();mapWay.Clear();NetManager nm=NetManager.instance;NetSegment[] segs=nm.m_segments.m_buffer;NetNode[] nodes=nm.m_nodes.m_buffer;float lox=1e9f,loz=1e9f,hix=-1e9f,hiz=-1e9f;
   for(int i=1;i<segs.Length;i++){NetSegment.Flags f=segs[i].m_flags;if((f&(NetSegment.Flags.Created|NetSegment.Flags.Deleted))!=NetSegment.Flags.Created)continue;NetInfo info=segs[i].Info;if(info==null)continue;RoadBaseAI ai=info.m_netAI as RoadBaseAI;if(ai==null)continue;Vector3 a=nodes[segs[i].m_startNode].m_position,b=nodes[segs[i].m_endNode].m_position,m1,m2;NetSegment.CalculateMiddlePoints(a,segs[i].m_startDirection,b,segs[i].m_endDirection,true,true,out m1,out m2);
    Vector2 p=RmMath.Flat(a),q=RmMath.Flat(b),c1=RmMath.Flat(m1),c2=RmMath.Flat(m2),d=q-p;float l=d.magnitude,off=l<1f?0f:Math.Max(Math.Abs(d.x*(c1.y-p.y)-d.y*(c1.x-p.x)),Math.Abs(d.x*(c2.y-p.y)-d.y*(c2.x-p.x)))/l;int n=off<1.5f?1:off<8f?3:6;RmWay w=new RmWay{P=new Vector2[n+1],Half=Mathf.Clamp(info.m_halfWidth,2f,40f),Seg=(ushort)i,Kind=(byte)(ai.IsUnderground()?0:ai.m_highwayRules?3:ai.IsOverground()?2:1)};for(int k=0;k<=n;k++)w.P[k]=Curve(p,c1,c2,q,k/(float)n);
    mapWay[(ushort)i]=mapWays.Count;mapWays.Add(w);foreach(Vector2 e in new[]{p,q}){lox=Math.Min(lox,e.x);loz=Math.Min(loz,e.y);hix=Math.Max(hix,e.x);hiz=Math.Max(hiz,e.y);}}
   if(hix<lox)lox=loz=-1000f;if(hix<lox)hix=hiz=1000f;float span=Mathf.Clamp(Math.Max(hix-lox,hiz-loz)+900f,3000f,17280f),x0=Mathf.Clamp((lox+hix-span)*.5f,-8640f,8640f-span),z0=Mathf.Clamp((loz+hiz-span)*.5f,-8640f,8640f-span);
   mapLand=new RmLand(300){X0=x0,Z0=z0,Span=span};mapRow=0;mapAll=new RmPlot(1024,1024);mapAll.Begin(x0,z0,span,mapLand,mapWays);mapNear=new RmPlot(1536,Mathf.Clamp(Mathf.RoundToInt(1536f*Screen.height/Mathf.Max(1,Screen.width)),256,1536));nearS=0f;}
  internal static Vector2 Curve(Vector2 a,Vector2 b,Vector2 c,Vector2 d,float t){float s=1f-t;return a*(s*s*s)+b*(3f*s*s*t)+c*(3f*s*t*t)+d*(t*t*t);}
  // What is still to be painted, 7 ms of it a frame (the game stands still meanwhile).
  float MapWork(){if(mapAll==null||mapLand==null)return 1f;mapClock.Reset();mapClock.Start();TerrainManager tm=TerrainManager.instance;
   while(mapClock.ElapsedMilliseconds<7){if(mapRow<mapLand.N){for(int i=0;i<mapLand.N;i++){Vector2 p=mapLand.Place(i,mapRow);float h=tm.SampleRawHeightSmooth(new Vector3(p.x,0f,p.y)),w=tm.WaterLevel(p);mapLand.Set(i,mapRow,h,w>0f?w-h:0f);}if(++mapRow==mapLand.N)mapLand.Light();continue;}
    if(mapAll.Step())continue;if(!mapAll.Shown){mapAll.Show();continue;}
    // the part on the screen again, sharper, once the picture stands still
    RmCityView v=cityMap.View;if(v.Span*v.S<mapAll.W*1.5f)break;if(nearC!=v.C||nearS!=v.S){if(Time.realtimeSinceStartup-mapMoved<.15f)break;nearC=v.C;nearS=v.S;float x,z,s;v.Seen(mapNear.W,mapNear.H,out x,out z,out s);mapNear.Begin(x,z,s,mapLand,mapWays);}
    if(mapNear.Step())continue;if(!mapNear.Shown){mapNear.Show();continue;}break;}
   return mapAll.Shown?1f:Mathf.Clamp01(mapRow/(float)mapLand.N*.5f+(mapAll.Done?.5f:.2f));}
  // What the marks of the other parts of the mode are: the sign on them, and what they are good for. (No engine calls: the tests look at it.)
  public static Ic KindSign(string kind,out string line){switch(kind){
    case "Car shop":line="Stop on the lit spot in front of it to buy cars and new parts.";return Ic.Car;case "Petrol station":line="Roll slowly past the blue flare and your nitro fills up for $25.";return Ic.Bolt;case "Your home":line="Stop there to change cars and work on them.";return Ic.Home;
    case "Speed trap":line="It measures your speed as you go by. Up to three stars.";return Ic.Gauge;case "Hidden tag":line="Drive through it to take it.";return Ic.Star;
    case "Spike strip":line="It bursts the tyres of whoever drives over it.";return Ic.Warn;case "A police chase":line="The police of your city are after this car.";return Ic.Siren;case "The suspect":line="Stop him.";return Ic.Siren;
    case "Player":line="Drives in this city with you.";return Ic.Wheel;case "The flag":line="Whoever has it is ahead.";return Ic.Flag;default:line="";return Ic.None;}}
  // What stands on it now.
  void MapPlaces(){RmCityScreen m=cityMap;object was=m.Chosen!=null?m.Chosen.What:null;m.Places.Clear();m.Lines.Clear();m.Chosen=null;m.Trail.Clear();if(me==null)return;bool roam=phase==Phase.Roam;Vector3 here=me.C.P;List<string> names=new List<string>();List<Color> cols=new List<Color>();List<Ic> signs=new List<Ic>();
   if(race!=null&&current!=null&&!race.Free){RmRunner w=race.Who[0];for(int i=0;i<current.Cp.Length;i++){bool next=current.Kind==RmKind.Hunt?!w.Had[i]:w.Done<0f&&w.Got%current.Cp.Length==i;m.Places.Add(new RmPlace{At=current.Cp[i],C=next?HudGold:new Color(.55f,.48f,.3f),R=next?9f:7f,Shape=2});}names.Add("Checkpoints of this race");cols.Add(HudGold);signs.Add(Ic.None);}
   if(roam){foreach(RmEvent e in events){string st=Stakes(e.R);m.Places.Add(new RmPlace{At=e.Start,C=EventColour(e),Icon=Ic.Flag,R=12f,Name=e.Name,Line=Describe(e)+(st.Length>0?"  -  "+st:""),What=e});string k=KindName(e.Kind);if(!names.Contains(k)){names.Add(k);cols.Add(EventColour(e));signs.Add(Ic.Flag);}}
    foreach(Forecourt f in forecourts){m.Places.Add(new RmPlace{At=f.At.Mark,C=GarageGold,Icon=Ic.Garage,R=12f,Name="Race garage",Line="Paint, parts and set-up for your car.",What=f});}if(forecourts.Count>0){names.Add("Race garage");cols.Add(GarageGold);signs.Add(Ic.Garage);}
    if(pin!=null&&aim==pin)m.Places.Add(new RmPlace{At=pin.Start,C=new Color(.5f,.85f,1f),Icon=Ic.Pin,R=12f,Name=pin.Name,Line="The way there is lit up.",What=pin});}
   // whatever the other parts of the mode put on the street map lands here instead
   if(map!=null){mapSpots.Clear();map.Sink=mapSpots;map.Named=map.Kind="";try{HookMap();}finally{map.Sink=null;map.Named=map.Kind="";}foreach(RmSpot s in mapSpots){if(s.Line){m.Lines.Add(s);continue;}bool known=false;foreach(RmPlace p in m.Places)if(p.Shape==0&&(p.At-s.At).sqrMagnitude<16f)known=true;if(known)continue;Color c=s.C;c.a=1f;string line;Ic sign=KindSign(s.Kind,out line);bool told=sign!=Ic.None;m.Places.Add(new RmPlace{At=s.At,C=c,R=told?11f:Mathf.Clamp(s.R*1.7f,6f,13f),Icon=told?sign:s.R>=4f?Ic.Star:Ic.None,Name=s.Name.Length>0?s.Name:"A marked place",Line=line,What=s.Kind==PlayerKind?(object)("player "+s.Name):s.At,Live=s.Kind==PlayerKind});
    if(s.Kind.Length>0&&names.Count<14&&!names.Contains(s.Kind)){names.Add(s.Kind);cols.Add(c);signs.Add(sign);}}}
   // (the plain car that is really the police gives itself away by nothing: not on this map either)
   bool others=false,police=false;Color rival=new Color(1f,.44f,.26f),cop=new Color(.27f,.51f,1f);foreach(Ride r in rides)if(r!=me&&r.Tag!="undercover"){m.Places.Add(new RmPlace{At=r.C.P,C=r.Cop?cop:rival,R=7f,Shape=2,Name=r.Name});if(r.Cop)police=true;else others=true;}
   if(others){names.Add("Other racers");cols.Add(rival);signs.Add(Ic.None);}if(police){names.Add("Police");cols.Add(cop);signs.Add(Ic.None);}
   m.Places.Add(new RmPlace{At=here,Shape=1,Deg=me.C.Yaw*Mathf.Rad2Deg,Name="You"});names.Add("You");cols.Add(Color.white);signs.Add(Ic.None);m.KeyNames=names.ToArray();m.KeyC=cols.ToArray();m.KeyIcon=signs.ToArray();MapRouteNow();
   if(was!=null)foreach(RmPlace p in m.Places)if(p.Shape==0&&Equals(p.What,was)){MapChoose(p);break;}}
  // The streets of the way there, all of them.
  void MapRouteNow(){List<Vector2> l=cityMap.Route;l.Clear();WayStreets(.25f);int n=routeFrom;if(n<0||graph==null||wayMapOf!=graph||n>=graph.P.Count)return;l.Add(RmMath.Flat(me.C.P));l.Add(RmMath.Flat(graph.P[n]));for(int step=0;step<4000;step++){ushort s;int to=wayMap.Next(n,out s),k;if(to<0||s==0||to>=graph.P.Count)break;if(mapWay.TryGetValue(s,out k)){Vector2[] p=mapWays[k].P;bool back=(p[0]-RmMath.Flat(graph.P[n])).sqrMagnitude>(p[p.Length-1]-RmMath.Flat(graph.P[n])).sqrMagnitude;for(int i=1;i<p.Length;i++)l.Add(back?p[p.Length-1-i]:p[i]);}else l.Add(RmMath.Flat(graph.P[to]));n=to;}}
  void MapChoose(RmPlace p){RmCityScreen m=cityMap;m.Chosen=p;m.Trail.Clear();for(int i=0;i<3;i++)m.Do[i]=null;if(p==null)return;RmEvent e=p.What as RmEvent;bool roam=phase==Phase.Roam,going=aim!=null&&(aim.Start-p.At).sqrMagnitude<4f;float far=(RmMath.Flat(p.At)-RmMath.Flat(me.C.P)).magnitude;
   if(e!=null&&e!=pin){m.Trail.Add(new RmPlace{At=e.Start,C=p.C,R=4f});foreach(Vector3 c in e.Cp)m.Trail.Add(new RmPlace{At=c,C=p.C,R=5f});}
   if(e!=null&&e!=pin&&p.Facts==null)Try(delegate{p.Facts=FactsOf(e);});
   if(!p.Line.Contains(" away"))p.Line+=(p.Line.Length>0?"  -  ":"")+RmHudMath.Far(far)+" away";
   m.Do[0]=going?RmItem.Do(Ic.Close,"Don't show the way",()=>{aim=null;pin=null;MapPlaces();}):RmItem.Do(Ic.Route,"Show the way",()=>MapAim(p),"",()=>phase==Phase.Roam);m.Do[0].Side=byPad?"A":"Enter";
   if(e!=null&&e!=pin){m.Do[1]=RmItem.Do(Ic.Play,"Start this race now",()=>guiTodo=()=>{ShutMenu();StartRace(e);});m.Do[1].Side=byPad?"X":"Space";}if(!roam)m.Do[0].Label="The way: in free roam only";}
  void MapAim(RmPlace p){RmEvent e=p.What as RmEvent;if(e!=null)aim=e;else aim=pin=new RmEvent{Name=p.Name,Start=p.At,Kind=RmKind.Dash};MapPlaces();foreach(RmPlace q in cityMap.Places)if(q.Shape==0&&ReferenceEquals(q.What,aim)){MapChoose(q);break;}}
  // A point on a street (the nearest one within 60 pixels or 60 m of it).
  void MapPoint(Vector2 w){float reach=Mathf.Max(60f,60f/cityMap.View.S),bd=reach*reach;Vector2 best=w;bool got=false;foreach(RmWay s in mapWays){if(s.Kind==0)continue;for(int i=0;i+1<s.P.Length;i++){Vector2 a=s.P[i],d=s.P[i+1]-a;float l=d.sqrMagnitude,t=l<.01f?0f:Mathf.Clamp01(Vector2.Dot(w-a,d)/l);Vector2 q=a+d*t;float o=(q-w).sqrMagnitude;if(o<bd){bd=o;best=q;got=true;}}}
   if(!got||phase!=Phase.Roam){MapChoose(null);return;}float y=TerrainManager.instance.SampleRawHeightSmooth(new Vector3(best.x,0f,best.y));RmPlace p=new RmPlace{At=new Vector3(best.x,y,best.y),C=new Color(.5f,.85f,1f),Icon=Ic.Pin,R=11f,Name="This spot",What="spot"};cityMap.Places.RemoveAll(q=>"spot".Equals(q.What));cityMap.Places.Add(p);MapChoose(p);}
  // ---- keys and controller on it (from MenuKeys, each frame; true: back to the wheel) ----
  bool MapKeys(ushort press){RmCityView v=cityMap.View;float dt=Mathf.Clamp(Time.unscaledDeltaTime,0f,.1f),K=RmDraw.K;Vector2 go=Vector2.zero;if(Input.GetKey(KeyCode.A)||Input.GetKey(KeyCode.LeftArrow))go.x-=1f;if(Input.GetKey(KeyCode.D)||Input.GetKey(KeyCode.RightArrow))go.x+=1f;if(Input.GetKey(KeyCode.W)||Input.GetKey(KeyCode.UpArrow))go.y+=1f;if(Input.GetKey(KeyCode.S)||Input.GetKey(KeyCode.DownArrow))go.y-=1f;
   if(hasPad){go.x+=Stick(pad.LX);go.y+=Stick(pad.LY);}float zoom=0f;if(Input.GetKey(KeyCode.E)||Input.GetKey(KeyCode.KeypadPlus)||Input.GetKey(KeyCode.PageUp)||hasPad&&((pad.Buttons&XPad.RB)!=0||pad.RT>60))zoom+=1f;if(Input.GetKey(KeyCode.Q)||Input.GetKey(KeyCode.KeypadMinus)||Input.GetKey(KeyCode.PageDown)||hasPad&&((pad.Buttons&XPad.LB)!=0||pad.LT>60))zoom-=1f;
   if(go!=Vector2.zero||zoom!=0f){cityMap.Cross=true;mapMoved=Time.realtimeSinceStartup;v.Pan(new Vector2(-go.x,go.y)*(900f*K*dt));if(zoom!=0f)v.Zoom(Mathf.Exp(zoom*1.9f*dt),v.R.center);cityMap.Under=cityMap.Near(v.R.center);}
   int step=Input.GetKeyDown(KeyCode.Tab)||(press&8)!=0?1:(press&4)!=0?-1:0;if(step!=0){RmPlace n=cityMap.Next(me.C.P,step);if(n!=null){v.C=RmMath.Flat(n.At);mapMoved=Time.realtimeSinceStartup;cityMap.Under=null;MapChoose(n);}}
   if(Input.GetKeyDown(KeyCode.C)||(press&XPad.Y)!=0){v.C=RmMath.Flat(me.C.P);mapMoved=Time.realtimeSinceStartup;}
   bool yes=Input.GetKeyDown(KeyCode.Return)||Input.GetKeyDown(KeyCode.KeypadEnter)||(press&XPad.A)!=0,start=Input.GetKeyDown(KeyCode.Space)||(press&XPad.X)!=0;
   if(yes){RmPlace under=cityMap.Cross?cityMap.Near(v.R.center):null;if(under!=null&&under!=cityMap.Chosen)MapChoose(under);else if(cityMap.Cross&&under==null&&(cityMap.Chosen==null||(v.To(cityMap.Chosen.At)-v.R.center).magnitude>30f*K))MapPoint(v.C);else if(cityMap.Chosen!=null&&cityMap.Do[0]!=null)cityMap.Do[0].Use();}
   if(start&&cityMap.Chosen!=null&&cityMap.Do[1]!=null)cityMap.Do[1].Use();
   if(Input.GetKeyDown(KeyCode.M)||(press&(XPad.B|2|XPad.Back))!=0||Input.GetKeyDown(KeyCode.Backspace)){bigMap=false;if(mapFromMenu){menuUp=false;navNew=true;return false;}return true;}return false;}
  static readonly string MapFootKeys="Drag or W A S D: move     Wheel, Q / E: zoom     Click: choose a place or a street     Tab: next place     C: where you are     M: back",MapFootPad="Stick: move     LB / RB: zoom     A: choose     D-pad left / right: next place     Y: where you are     B: back",MapFootBare="Stick: move     LB / RB: zoom     A: choose     Tab: next place     Y: where you are     B: back";
  void MapPaint(Event e,bool paint,bool moved,Vector2 m){if(cityMap==null){bigMap=false;return;}if(paint)MapMates();cityMap.View.Fit(new Rect(0f,0f,Screen.width,Screen.height),RmDraw.K);
   if(paint){if(moved&&!byPad){cityMap.Cross=false;cityMap.Hover(m);}float part=MapWork();cityMap.Foot=!byPad?MapFootKeys:Pads.Cross?MapFootPad:MapFootBare;RmCityView v=cityMap.View;bool near=mapNear!=null&&mapNear.Tex!=null&&v.Span*v.S>=mapAll.W*1.5f;cityMap.Draw(mapAll!=null?mapAll.Tex:null,mapAll!=null?v.Where(mapAll.X0,mapAll.Z0,mapAll.Span,mapAll.Span):new Rect(),near?mapNear.Tex:null,near?v.Where(mapNear.AtX,mapNear.AtZ,mapNear.AtSpan,mapNear.AtSpan*mapNear.H/mapNear.W):new Rect(),part);return;}
   if(e.type==EventType.ScrollWheel){mapMoved=Time.realtimeSinceStartup;cityMap.View.Zoom(Mathf.Exp(-e.delta.y*.09f),m);e.Use();return;}if(e.button!=0)return;
   if(e.type==EventType.MouseDown)cityMap.Down(m);else if(e.type==EventType.MouseDrag){cityMap.Drag(m);mapMoved=Time.realtimeSinceStartup;}else if(e.type==EventType.MouseUp&&cityMap.Up(m)){cityMap.Cross=false;RmPlace p=cityMap.Near(m);if(p!=null)MapChoose(p);else MapPoint(cityMap.View.From(m));}}
 }
}
