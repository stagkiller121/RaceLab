using System;
using System.Collections.Generic;
using UnityEngine;
namespace CitiesStreetRacing {
 // Racer mode's menu and results (v20). One list of rows that mouse, keyboard and controller all work the same way: the
 // places are worked out here (no layout passes), so what is chosen is always one row and nothing jumps. What the rows do
 // is filled in by RacerModeScreen.cs; only RmDraw is called, so VerifyScreen.cs works it offline.
 public enum RmKey {None,Up,Down,Left,Right,Yes,Back,Next,Prev,Alt}
 public sealed class RmItem {
  public string Label="",Sub="",Side="",Hint="",Para="",AltText="",Badge="",Brand="";public Ic Icon;public bool Head;public Color Tint=RmMenu.Hot; // Sub: a line under it; Side: on the right; Badge: a car maker, its badge before the words (CarLogos; one without a badge: the first letters of Brand; neither: the icon); Head, Para: a heading, a text (can't be chosen)
  public Func<float> Get;public Action<float> Set;public float Min,Max=1f,Step=1f;public Func<float,string> Shown;                    // a number
  public Func<bool> Is;public Action<bool> Put;                                                                                      // a switch
  public Func<string> Read;public Action<string> Write;public int Most=40;public bool Secret;                                       // a line to type in (v36: RacerModeScreen.cs lays the field over it)
  public Action Press,Alt;public Func<bool> On,Here;                                                                                 // On: can be used now; Here: marked as the one in use
  internal float Tall,TallFor;
  public static RmItem Do(Ic icon,string label,Action press,string hint="",Func<bool> on=null){return new RmItem{Icon=icon,Label=label,Press=press,Hint=hint,On=on};}
  public static RmItem Flag(string label,Func<bool> get,Action<bool> put,string hint=""){return new RmItem{Label=label,Is=get,Put=put,Hint=hint};}
  public static RmItem Number(string label,Func<float> get,Action<float> set,float min,float max,float step,Func<float,string> shown,string hint=""){return new RmItem{Label=label,Get=get,Set=set,Min=min,Max=max,Step=step,Shown=shown,Hint=hint};}
  public static RmItem Pick(string label,string[] names,Func<int> get,Action<int> set,string hint=""){return Number(label,()=>get(),v=>set(Mathf.RoundToInt(v)),0f,names.Length-1,1f,v=>names[Mathf.Clamp(Mathf.RoundToInt(v),0,names.Length-1)],hint);}
  public static RmItem Line(string label,Func<string> get,Action<string> set,int most,bool secret,string hint=""){return new RmItem{Label=label,Read=get,Write=set,Most=most,Secret=secret,Hint=hint};}
  public static RmItem Heading(string label){return new RmItem{Label=label,Head=true};}
  public static RmItem Text(string text){return new RmItem{Para=text};}
  public bool Choosable{get{return !Head&&Para.Length==0;}}public bool Can{get{return On==null||On();}}
  float Snap(float v){return Mathf.Clamp(Min+Mathf.Round((v-Min)/Step)*Step,Min,Max);}
  public bool Turn(int d){if(!Can)return false;if(Set!=null){float was=Get(),v=Snap(was+d*Step);if(v!=was)Set(v);return true;}if(Put!=null){if(Is()!=(d>0))Put(d>0);return true;}return false;}
  public void At(float f){if(!Can||Set==null||!(f>=-1e6f))return;float v=Snap(Mathf.Lerp(Min,Max,Mathf.Clamp01(f)));if(v!=Get())Set(v);}
  public void Use(){if(!Can)return;if(Press!=null)Press();else if(Put!=null)Put(!Is());else if(Set!=null){float v=Get();Set(v>=Max-Step*.01f?Min:Snap(v+Step));}}
 }
 public sealed class RmPage {public string Name="";public Ic Icon;public readonly List<RmItem> Items=new List<RmItem>();public int At;public float Scroll,Want;public Action<Rect> Card;public bool Field; // Card: drawn on the right of the rows; Field: room for a text field over them
  public void First(){At=0;Scroll=Want=0f;while(At<Items.Count&&!Items[At].Choosable)At++;if(At>=Items.Count)At=-1;}
  public bool Step(int d){int n=Items.Count;for(int k=1;k<=n;k++){int i=RmHudMath.Step(Math.Max(At,0),d*k,n);if(Items[i].Choosable){At=i;return true;}}return false;}}

 public sealed class RmMenu {
  public readonly List<RmPage> Pages=new List<RmPage>();public int Page;public bool Alt;public string Title="",Cash="";public float In=1f;public bool Beside; // v30. In: how far it has come in (0: not to be seen); Beside: it stands on the right, next to a building of the city (RacerModeFly.cs)
  public struct LineAt {public RmItem Is;public Rect R;}public readonly List<LineAt> Lines=new List<LineAt>();public RmItem Asked; // Lines: the lines to type in, where they are now (only what is wholly in sight); Asked: this one was chosen
  public Rect FieldAt;Rect panel,list;readonly List<Rect> rows=new List<Rect>(),alts=new List<Rect>(),bars=new List<Rect>(),tabs=new List<Rect>();bool follow;int down=-1,drag=-1;float total;
  static readonly Color Gold=new Color(1f,.83f,.28f),Dim=new Color(.62f,.67f,.74f),White=Color.white;
  // v30: in the color of the instruments (dark enough for white words on it)
  internal static Color Accent{get{if(!RmNeon.On)return new Color(1f,.42f,.122f);Color c=RmNeon.Tone;return new Color(c.r*.6f,c.g*.6f,c.b*.6f);}}internal static Color Hot{get{return RmNeon.On?RmNeon.Tone:new Color(1f,.56f,.27f);}}
  public RmPage Now{get{return Pages[Mathf.Clamp(Page,0,Pages.Count-1)];}}
  public RmItem Chosen{get{RmPage p=Now;return p.At>=0&&p.At<p.Items.Count?p.Items[p.At]:null;}}
  public void Go(int page){Page=RmHudMath.Step(page,0,Pages.Count);Alt=false;follow=true;down=drag=-1;RmPage p=Now;p.First();rows.Clear();alts.Clear();bars.Clear();}
  // A page's rows were made anew: the one at `at` is chosen (none: the first), and brought into sight.
  public void Follow(RmPage p,int at){p.First();if(at>=0&&at<p.Items.Count)p.At=at;follow=true;Alt=false;down=drag=-1;}
  // True: the menu is to be closed.
  public bool Key(RmKey k){if(Pages.Count==0)return k==RmKey.Back;RmPage p=Now;RmItem i=Chosen;switch(k){
    case RmKey.Next:Go(Page+1);return false;case RmKey.Prev:Go(Page-1);return false;
    case RmKey.Back:if(Page==0)return true;Go(0);return false;
    case RmKey.Up:case RmKey.Down:{int d=k==RmKey.Down?1:-1;if(i==null){p.Want+=d*90f*RmDraw.K;return false;}Alt=false;follow=true;p.Step(d);return false;}
    case RmKey.Left:case RmKey.Right:{int d=k==RmKey.Right?1:-1;if(i==null||i.Turn(d))return false;if(i.Alt!=null){Alt=d>0;return false;}if(p.Items.Count>24){follow=true;int at=Mathf.Clamp(p.At+d*10,0,p.Items.Count-1);while(at>=0&&at<p.Items.Count&&!p.Items[at].Choosable)at+=d;if(at>=0&&at<p.Items.Count)p.At=at;}return false;}
    case RmKey.Yes:if(i!=null){if(i.Write!=null)Asked=i;else if(Alt&&i.Alt!=null){if(i.Can)i.Alt();}else i.Use();}return false;
    case RmKey.Alt:if(i!=null&&i.Alt!=null&&i.Can)i.Alt();return false;}return false;}

  // ---- the mouse ----
  int Row(Vector2 m){if(!list.Contains(m))return -1;for(int i=0;i<rows.Count&&i<Now.Items.Count;i++)if(rows[i].height>0f&&rows[i].Contains(m))return Now.Items[i].Choosable?i:-1;return -1;}
  public bool Over(Vector2 m){return panel.Contains(m);}
  public void Hover(Vector2 m){if(drag>=0||Pages.Count==0)return;int i=Row(m);if(i<0)return;Now.At=i;follow=false;Alt=alts[i].width>0f&&alts[i].Contains(m);}
  public void Down(Vector2 m){down=drag=-1;for(int t=0;t<tabs.Count;t++)if(tabs[t].Contains(m)){Go(t);return;}int i=Row(m);if(i<0)return;Now.At=i;follow=false;down=i;Rect b=bars[i];if(b.width<=0f)return;float side=34f*RmDraw.K;if(m.x>=b.x-side*.2f&&m.x<=b.xMax+side*.2f){drag=i;down=-1;Drag(m);}else if(m.x>b.x-side*1.4f&&m.x<b.x){Now.Items[i].Turn(-1);down=-1;}else if(m.x>b.xMax&&m.x<b.xMax+side*1.4f){Now.Items[i].Turn(1);down=-1;}}
  public void Drag(Vector2 m){if(drag<0||drag>=bars.Count||drag>=Now.Items.Count)return;Rect b=bars[drag];Now.Items[drag].At((m.x-b.x)/Mathf.Max(1f,b.width));}
  public void Up(Vector2 m){int i=Row(m),was=down;down=drag=-1;if(i<0||i!=was)return;RmItem r=Now.Items[i];if(r.Alt!=null&&alts[i].Contains(m)){if(r.Can)r.Alt();}else if(r.Write!=null)Asked=r;else if(r.Set==null)r.Use();}
  public void Wheel(float d){if(Pages.Count==0||!RmMath.Ok(d))return;follow=false;Now.Want+=d*26f*RmDraw.K;}

  // ---- drawing (Repaint) ----
  float High(RmItem i,float wide,float K){if(i.Head)return 44f*K;if(i.Para.Length>0){if(i.TallFor!=wide){i.TallFor=wide;i.Tall=RmDraw.Tall(i.Para,16f,wide-28f*K)+16f*K;}return i.Tall;}return (i.Sub.Length>0?68f:52f)*K;}
  public void Draw(float dt,bool pad){Lines.Clear();if(Pages.Count==0)return;float K=RmDraw.K,W=RmDraw.W,H=RmDraw.H;RmPage p=Now;if(Beside&&In<=.01f){panel=list=FieldAt=new Rect();rows.Clear();alts.Clear();bars.Clear();tabs.Clear();return;}if(!Beside)RmDraw.Box(new Rect(0f,0f,W,H),new Color(0f,0f,0f,.5f));else RmDraw.Tint(new Color(0f,0f,0f,.6f));float late=Beside?1f-In:0f;late*=late;panel=new Rect(Beside?Mathf.Max((W-1120f*K)*.5f,W-1150f*K)+late*(W*.5f+300f*K):(W-1120f*K)*.5f,(H-780f*K)*.5f,1120f*K,780f*K);RmDraw.Fill(panel,16f*K,new Color(.18f,.216f,.267f,1f));RmDraw.Fill(new Rect(panel.x+1f,panel.y+1f,panel.width-2f,panel.height-2f),16f*K,new Color(.06f,.074f,.096f,1f));
   float x=panel.x+28f*K,y=panel.y+18f*K;RmDraw.Icon(new Rect(x,y+4f*K,32f*K,32f*K),Ic.Flag,Hot);if(RmNeon.On){RmDraw.Fill(new Rect(panel.x+7f*K,panel.y+22f*K,4f*K,panel.height-44f*K),2f*K,RmNeon.Tone);RmDraw.Big(new Rect(x+46f*K,y,600f*K,40f*K),Title,30f,White);}else RmDraw.Plain(new Rect(x+46f*K,y,600f*K,40f*K),Title,27f,White);float cw=RmDraw.Wide(Cash,20f);RmDraw.Plain(new Rect(panel.xMax-28f*K-cw,y,cw+2f,40f*K),Cash,20f,Gold,TextAnchor.MiddleRight);if(Cash.Length>0)RmDraw.Icon(new Rect(panel.xMax-64f*K-cw,y+7f*K,26f*K,26f*K),Ic.Cash,Gold);
   // the pages
   tabs.Clear();y=panel.y+68f*K;float th=40f*K;float room=panel.width-56f*K;RmDraw.Fill(new Rect(x,y,room,th),10f*K,new Color(.04f,.05f,.066f,1f));float size,pic,extra=Tabs(room,K,out size,out pic),tx=x;for(int t=0;t<Pages.Count;t++){bool on=t==Page;float tw=RmDraw.Wide(Pages[t].Name,size),each=tw+pic+extra;Rect r=new Rect(tx,y,each,th);tx+=each;tabs.Add(r);if(on)RmDraw.Fill(new Rect(r.x+3f*K,r.y+3f*K,r.width-6f*K,r.height-6f*K),8f*K,Accent);float ix=r.x+(each-tw-pic)*.5f;if(pic>0f)RmDraw.Icon(new Rect(ix,r.y+10f*K,20f*K,20f*K),Pages[t].Icon,on?White:Dim);RmDraw.Plain(new Rect(ix+pic,r.y,tw+4f,th),Pages[t].Name,size,on?White:Dim);}
   y+=th+14f*K;FieldAt=new Rect();if(p.Field){RmDraw.Icon(new Rect(x+4f*K,y+8f*K,22f*K,22f*K),Ic.Search,Dim);FieldAt=new Rect(x+36f*K,y,520f*K,38f*K);y+=48f*K;}
   list=new Rect(x,y,p.Card!=null?530f*K:panel.width-56f*K,panel.yMax-112f*K-y);if(p.Card!=null)p.Card(new Rect(list.xMax+24f*K,y,panel.xMax-28f*K-list.xMax-24f*K,list.height));
   // the rows
   total=0f;float wide=list.width-14f*K,top=0f,bottom=0f;int n=p.Items.Count;for(int i=0;i<n;i++){float h=High(p.Items[i],wide,K);if(i==p.At){top=total;bottom=total+h;}total+=h+6f*K;}float most=Mathf.Max(0f,total-list.height);
   if(follow&&p.At>=0){if(top<p.Want+30f*K)p.Want=top-30f*K;if(bottom>p.Want+list.height-30f*K)p.Want=bottom-list.height+30f*K;}p.Want=Mathf.Clamp(p.Want,0f,most);p.Scroll=Math.Abs(p.Want-p.Scroll)<.6f?p.Want:Mathf.Lerp(p.Scroll,p.Want,1f-Mathf.Exp(-18f*Mathf.Clamp(dt,0f,.2f)));if(!RmMath.Ok(p.Scroll))p.Scroll=p.Want;p.Scroll=Mathf.Round(Mathf.Clamp(p.Scroll,0f,most));
   rows.Clear();alts.Clear();bars.Clear();y=list.y-p.Scroll;RmDraw.Clip(list);try{for(int i=0;i<n;i++){float h=High(p.Items[i],wide,K);Rect r=new Rect(list.x,y,wide,h);bool seen=r.yMax>list.y&&r.y<list.yMax;rows.Add(seen?r:new Rect());alts.Add(new Rect());bars.Add(new Rect());if(seen)One(p.Items[i],r,i,i==p.At,K,pad);y+=h+6f*K;}}finally{RmDraw.Whole();}
   if(most>0f){Rect s=new Rect(list.xMax-6f*K,list.y,6f*K,list.height);RmDraw.Fill(s,3f*K,new Color(1f,1f,1f,.06f));float sh=Mathf.Max(30f*K,s.height*list.height/total);RmDraw.Fill(new Rect(s.x,s.y+(s.height-sh)*p.Scroll/most,s.width,sh),3f*K,new Color(.4f,.45f,.53f,1f));}
   // what the chosen one does, and the keys
   RmItem c=Chosen;y=panel.yMax-104f*K;RmDraw.Box(new Rect(panel.x+1f,y,panel.width-2f,1f),new Color(1f,1f,1f,.08f));if(c!=null)RmDraw.Para(new Rect(x,y+10f*K,panel.width-56f*K,48f*K),c.Hint,15f,new Color(.78f,.82f,.88f));
   RmDraw.Plain(new Rect(x,panel.yMax-40f*K,panel.width-56f*K,28f*K),pad?"Stick: choose     A: use it     B: back     LB / RB: pages     Start: drive on":"Mouse, or arrows: choose     Enter: use it     Tab: pages     Esc: drive on",14f,Dim);}
  // The row of pages, each as wide as its name needs and the rest shared out (v21: up to ten of them): smaller letters, then
  // no icons, until they fit. size, pic: the letters and the room for an icon; returned: the air round each name.
  float Tabs(float room,float K,out float size,out float pic){for(int k=0;;k++){size=k==0?17f:k==1?15f:k==2?13f:k==3?15f:13f;pic=k<3?27f*K:0f;float sum=0f;for(int t=0;t<Pages.Count;t++)sum+=RmDraw.Wide(Pages[t].Name,size)+pic;float air=(room-sum)/Pages.Count;if(air>=16f*K||k==4)return Mathf.Max(0f,air);}}
  void One(RmItem i,Rect r,int at,bool on,float K,bool pad){
   if(i.Head){RmDraw.Fill(new Rect(r.x+2f*K,r.y+18f*K,4f*K,18f*K),2f*K,Accent);RmDraw.Plain(new Rect(r.x+16f*K,r.y+10f*K,r.width,34f*K),i.Label,18f,White);return;}if(i.Para.Length>0){RmDraw.Para(new Rect(r.x+16f*K,r.y+2f*K,r.width-28f*K,r.height),i.Para,16f,new Color(.78f,.82f,.88f));return;}
   bool can=i.Can,here=i.Here!=null&&i.Here();float a=can?1f:.42f;RmDraw.Fill(r,9f*K,on?new Color(.165f,.2f,.255f,1f):new Color(.098f,.12f,.153f,1f));if(on)RmDraw.Fill(new Rect(r.x,r.y+9f*K,4f*K,r.height-18f*K),2f*K,Accent);
   float x=r.x+18f*K,end=r.xMax-16f*K;if((i.Badge.Length>0||i.Brand.Length>0)&&RmDraw.Badge(new Rect(x-6f*K,r.y+(r.height-42f*K)*.5f,42f*K,42f*K),i.Badge,i.Brand,a))x+=48f*K;else if(i.Icon!=Ic.None){RmDraw.Icon(new Rect(x,r.y+(r.height-26f*K)*.5f,26f*K,26f*K),i.Icon,A(i.Tint,a));x+=42f*K;}
   if(i.Alt!=null){float w=RmDraw.Wide(i.AltText,15f)+30f*K;Rect b=new Rect(end-w,r.y+(r.height-36f*K)*.5f,w,36f*K);alts[at]=b;RmDraw.Fill(b,8f*K,on&&Alt?Accent:new Color(.2f,.24f,.3f,1f));RmDraw.Plain(b,i.AltText,15f,A(White,a),TextAnchor.MiddleCenter);end=b.x-14f*K;}
   if(i.Write!=null){Rect b=new Rect(end-420f*K,r.y+7f*K,420f*K,r.height-14f*K);RmDraw.Fill(b,7f*K,new Color(.04f,.05f,.066f,1f));if(b.y>=list.y&&b.yMax<=list.yMax)Lines.Add(new LineAt{Is=i,R=b});end=b.x-14f*K;}
   else if(i.Set!=null){float v=i.Get();Rect b=new Rect(end-(120f+34f+230f)*K,r.y+r.height*.5f-4f*K,230f*K,8f*K);bars[at]=new Rect(b.x,r.y,b.width,r.height);RmDraw.Plain(new Rect(end-122f*K,r.y,122f*K,r.height),i.Shown!=null?i.Shown(v):v.ToString("0.0"),16f,A(Hot,a),TextAnchor.MiddleRight);float f=i.Max>i.Min?Mathf.Clamp01((v-i.Min)/(i.Max-i.Min)):0f;RmDraw.Bar(b,f,A(Accent,a));RmDraw.Fill(new Rect(b.x+f*b.width-9f*K,b.y-5f*K,18f*K,18f*K),9f*K,A(White,a));Color arrow=A(on?White:Dim,a);RmDraw.Icon(new Rect(b.x-36f*K,r.y+(r.height-20f*K)*.5f,20f*K,20f*K),Ic.Left,arrow);RmDraw.Icon(new Rect(b.xMax+16f*K,r.y+(r.height-20f*K)*.5f,20f*K,20f*K),Ic.Right,arrow);end=b.x-44f*K;}
   else if(i.Put!=null){bool yes=i.Is();Rect s=new Rect(end-46f*K,r.y+(r.height-24f*K)*.5f,46f*K,24f*K);RmDraw.Fill(s,12f*K,A(yes?Accent:new Color(.27f,.31f,.37f),a));RmDraw.Fill(new Rect(yes?s.xMax-21f*K:s.x+3f*K,s.y+3f*K,18f*K,18f*K),9f*K,A(White,a));RmDraw.Plain(new Rect(s.x-66f*K,r.y,56f*K,r.height),yes?"On":"Off",15f,A(Dim,a),TextAnchor.MiddleRight);end=s.x-70f*K;}
   else if(here){RmDraw.Icon(new Rect(end-22f*K,r.y+(r.height-22f*K)*.5f,22f*K,22f*K),Ic.Check,Gold);end-=32f*K;}
   if(i.Side.Length>0){float w=RmDraw.Wide(i.Side,15f);RmDraw.Plain(new Rect(end-w,r.y,w+2f,r.height),i.Side,15f,A(Dim,a),TextAnchor.MiddleRight);}
   if(i.Sub.Length>0){RmDraw.Plain(new Rect(x,r.y+8f*K,end-x,28f*K),i.Label,18f,A(here?Gold:White,a));RmDraw.Plain(new Rect(x,r.y+36f*K,end-x,22f*K),i.Sub,14f,A(Dim,a));}else RmDraw.Plain(new Rect(x,r.y,end-x,r.height),i.Label,18f,A(here?Gold:White,a));}
  static Color A(Color c,float a){c.a=a;return c;}
 }

 // After the race: who came where, how it went, the prize - and what next.
 public sealed class RmResults {
  public string Title="",Under="",Prize="",Cash="";public Color TitleC=Color.white;public int Rows,Own;public readonly string[] Pos=new string[8],Name=new string[8],Time=new string[8];public readonly string[] StatName=new string[6],Stat=new string[6];public int Stats;public readonly List<string> Notes=new List<string>(); // Notes: what else came of it (six lines at most)
  public readonly RmItem[] Do=new RmItem[4];public int At;public float In;float age;Rect panel;readonly Rect[] at=new Rect[4];int down=-1;int Can{get{return Do[3]!=null?4:3;}} // (the fourth only when there is something to show)
  static readonly Color Gold=new Color(1f,.83f,.28f),Dim=new Color(.66f,.71f,.78f);static Color Accent{get{return RmMenu.Accent;}}
  public void Open(int first){In=age=0f;At=first;down=-1;}
  public void Key(RmKey k){if(k==RmKey.Left||k==RmKey.Up||k==RmKey.Prev)At=RmHudMath.Step(At,-1,Can);else if(k==RmKey.Right||k==RmKey.Down||k==RmKey.Next)At=RmHudMath.Step(At,1,Can);else if(k==RmKey.Yes&&age>.8f&&Do[At]!=null)Do[At].Use();}
  int Hit(Vector2 m){for(int i=0;i<Can;i++)if(at[i].Contains(m))return i;return -1;}
  public void Hover(Vector2 m){int i=Hit(m);if(i>=0)At=i;}public void Down(Vector2 m){down=Hit(m);if(down>=0)At=down;}public void Up(Vector2 m){int i=Hit(m),was=down;down=-1;if(i>=0&&i==was&&age>.8f&&Do[i]!=null)Do[i].Use();}
  public void Draw(float dt,bool pad){float S=RmDraw.K,W=RmDraw.W,H=RmDraw.H;age+=Mathf.Clamp(dt,0f,.1f);In=Mathf.Clamp01(age/.5f);float late=1f-Mathf.Clamp01(In/.7f);late=late*late*late;int lines=Math.Max(Rows,Math.Max(Stats,4));const float line=36f,note=27f;int said=Math.Min(Notes.Count,6);float w=880f*S,h=(118f+lines*line+30f+64f+92f+(said>0?said*note+14f:0f))*S;
   panel=new Rect((W-w)*.5f,(H-h)*.5f+late*90f*S,w,h);RmDraw.Fill(panel,16f*S,new Color(.05f,.062f,.082f,.95f*(1f-late)));if(late>.6f)return;RmDraw.Fill(new Rect(panel.x+16f*S,panel.y,panel.width-32f*S,4f*S),2f*S,TitleC);
   float x=panel.x+34f*S,y=panel.y+22f*S;RmDraw.Icon(new Rect(x,y+6f*S,46f*S,46f*S),Own==0&&Rows>1?Ic.Trophy:Ic.Flag,TitleC);RmDraw.Big(new Rect(x+66f*S,y-2f*S,w,54f*S),Title,44f,TitleC);RmDraw.Plain(new Rect(x+66f*S,y+50f*S,w,26f*S),Under,17f,Dim);
   y=panel.y+112f*S;float lw=(Stats>0?500f:812f)*S;for(int i=0;i<Rows;i++){Rect r=new Rect(x,y+i*line*S,lw,line*S-3f*S);bool me=i==Own;RmDraw.Fill(r,7f*S,me?new Color(1f,.83f,.28f,.17f):new Color(1f,1f,1f,.045f));RmDraw.Plain(new Rect(r.x+8f*S,r.y,40f*S,r.height),Pos[i],18f,me?Gold:Dim,TextAnchor.MiddleCenter);RmDraw.Plain(new Rect(r.x+60f*S,r.y,240f*S,r.height),Name[i],18f,me?Gold:Color.white);RmDraw.Plain(new Rect(r.x+240f*S,r.y,r.width-256f*S,r.height),Time[i],17f,me?Gold:new Color(.85f,.88f,.93f),TextAnchor.MiddleRight);}
   float sx=x+lw+28f*S,sw=panel.xMax-34f*S-sx;for(int i=0;i<Stats;i++){Rect r=new Rect(sx,y+i*line*S,sw,line*S);RmDraw.Plain(r,StatName[i],16f,Dim);RmDraw.Plain(r,Stat[i],17f,Color.white,TextAnchor.MiddleRight);}
   if(said>0){y+=lines*line*S+10f*S;for(int i=0;i<said;i++){string t=Notes[i];float z=17f,most=w-104f*S,wide=RmDraw.Wide(t,z);if(wide>most){z=15f;wide=RmDraw.Wide(t,z);}if(wide>most)z=13f;RmDraw.Fill(new Rect(x+8f*S,y+i*note*S+10f*S,8f*S,8f*S),4f*S,Gold);RmDraw.Plain(new Rect(x+28f*S,y+i*note*S,most,note*S),t,z,new Color(.88f,.91f,.95f));}y+=(said*note+4f-lines*line)*S;}
   y+=lines*line*S+16f*S;RmDraw.Box(new Rect(x,y,w-68f*S,1f),new Color(1f,1f,1f,.1f));RmDraw.Icon(new Rect(x+4f*S,y+20f*S,30f*S,30f*S),Ic.Cash,Gold);RmDraw.Plain(new Rect(x+48f*S,y+8f*S,w,54f*S),Prize,25f,Gold);RmDraw.Plain(new Rect(x,y+8f*S,w-68f*S,54f*S),Cash,17f,Dim,TextAnchor.MiddleRight);
   y+=78f*S;int can=Can;float bw=(w-68f*S-14f*S*(can-1))/can;for(int i=0;i<can;i++){RmItem b=Do[i];if(b==null)continue;Rect r=new Rect(x+i*(bw+14f*S),y,bw,54f*S);at[i]=r;bool on=i==At;RmDraw.Fill(r,10f*S,on?Accent:new Color(.17f,.205f,.26f,1f));float tw=RmDraw.Wide(b.Label,19f),ix=r.x+(r.width-tw-32f*S)*.5f;RmDraw.Icon(new Rect(ix,r.y+16f*S,22f*S,22f*S),b.Icon,Color.white);RmDraw.Plain(new Rect(ix+32f*S,r.y,tw+4f,r.height),b.Label,19f,Color.white);}
   RmDraw.Plain(new Rect(x,panel.yMax-33f*S,w-68f*S,24f*S),pad?"LB / RB: choose     A: go":"Mouse, or arrows and Enter",14f,Dim,TextAnchor.MiddleCenter);}
 }
}
