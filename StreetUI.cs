using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
namespace CitiesStreetRacing {
 // RaceLab UI kit (v20). One theme for every RaceLab window and the overlays: a GUISkin and shapes made in code (UiArt.cs),
 // built once per 5% of scale. The scale follows the screen's height and the player's text size; a wider window gives
 // the content more room (columns) instead of bigger letters.
 public static class Ui {
  // ---- palette ----
  public static readonly Color Back=new Color(.055f,.067f,.086f,.975f),Panel=new Color(.082f,.102f,.129f,1f),Card=new Color(.106f,.129f,.165f,1f),CardHover=new Color(.137f,.169f,.212f,1f),
   Line=new Color(.18f,.216f,.267f,1f),Text=new Color(.933f,.949f,.969f,1f),Dim=new Color(.62f,.67f,.74f,1f),Orange=new Color(1f,.42f,.122f,1f),
   Info=new Color(.30f,.72f,1f,1f),Good=new Color(.29f,.87f,.50f,1f),Warn=new Color(1f,.757f,.27f,1f),Bad=new Color(.96f,.325f,.31f,1f),Gold=new Color(1f,.83f,.28f,1f),
   Silver=new Color(.75f,.79f,.85f,1f),Bronze=new Color(.86f,.55f,.29f,1f),Quiet=new Color(.27f,.31f,.37f,1f),Sunk=new Color(.04f,.05f,.066f,1f),Violet=new Color(.66f,.52f,1f,1f);
  // v31: the color of the section shown (UiNeon.cs); the plain look keeps its orange
  public static Color Accent{get{return Neon?UiNeon.Tone:Orange;}}public static Color AccentHot{get{return Neon?UiNeon.Bright(UiNeon.Tone):new Color(1f,.56f,.27f,1f);}}internal static bool Neon{get{return UiNeon.On;}}
  static readonly Color Clear=new Color(0f,0f,0f,0f);
  public static float S=1f,TextScale=1f; // the scale being drawn; the player's text size
  public static GUISkin Skin;public static GUIStyle H1,H2,Body,Muted,Small,Value,Caption,Primary,Danger,Ghost,Tab,TabOn,CardStyle,Chip,Badge,Header,Close,Bold,Center,Knob,TrackOn,TrackOff,RowText,TipStyle,One,Num;
  sealed class Kit {internal GUISkin Skin;internal GUIStyle H1,H2,Body,Muted,Small,Value,Caption,Primary,Danger,Ghost,Tab,TabOn,Card,Chip,Badge,Header,Close,Bold,Center,Knob,TrackOn,TrackOff,RowText,Tip,One,Num;}
  static readonly Dictionary<int,Kit> kits=new Dictionary<int,Kit>();static readonly List<Color> tones=new List<Color>(); // (a kit for each size, and with the garage look for each color)
  static int ToneAt(){for(int i=0;i<tones.Count;i++)if(tones[i]==UiNeon.Tone)return i;tones.Add(UiNeon.Tone);return tones.Count-1;}
  public static int Px(float v){return Mathf.Max(1,Mathf.RoundToInt(v*S));}
  // 1 on a 1080-line screen, 1.33 on 1440 lines, 2 on 4K
  public static float Auto{get{return PanelText.Auto(Screen.width,Screen.height);}}
  public static void Use(float s){int key=Mathf.RoundToInt(Mathf.Clamp(s,.7f,3.2f)*20f);S=key/20f;if(Neon)key+=128*(1+ToneAt());Kit k;if(!kits.TryGetValue(key,out k)||k.Skin==null){k=Build();kits[key]=k;}
   Skin=k.Skin;H1=k.H1;H2=k.H2;Body=k.Body;Muted=k.Muted;Small=k.Small;Value=k.Value;Caption=k.Caption;Primary=k.Primary;Danger=k.Danger;Ghost=k.Ghost;Tab=k.Tab;TabOn=k.TabOn;CardStyle=k.Card;Chip=k.Chip;Badge=k.Badge;Header=k.Header;Close=k.Close;Bold=k.Bold;Center=k.Center;Knob=k.Knob;TrackOn=k.TrackOn;TrackOff=k.TrackOff;RowText=k.RowText;TipStyle=k.Tip;One=k.One;Num=k.Num;}

  // ---- the font: the system's own interface font, else the game's (null) ----
  static Font face;static bool faced;
  public static Font Face{get{if(faced)return face;faced=true;
   try{string[] want=Plat.Os==Plat.Mac?new[]{"Helvetica Neue","Arial","Apple Symbols","PingFang SC","Hiragino Sans GB"}:Plat.Os==Plat.Linux?new[]{"Noto Sans","Ubuntu","Cantarell","Open Sans","DejaVu Sans","Liberation Sans","Noto Sans CJK SC","Noto Sans CJK JP"}:new[]{"Segoe UI","Tahoma","Arial","Segoe UI Symbol","Microsoft YaHei","Malgun Gothic"};
    List<string> have=new List<string>(Font.GetOSInstalledFontNames()),use=new List<string>();foreach(string n in want)if(have.Contains(n))use.Add(n);
    if(use.Count>0){Font f=Font.CreateDynamicFontFromOSFont(use.ToArray(),14);if(f!=null&&f.dynamic&&f.HasCharacter('A')&&f.HasCharacter('0')){f.hideFlags=HideFlags.HideAndDontSave;face=f;FontQuiet.Ours(f);}}}
   catch(Exception ex){Debug.LogWarning("[RaceLab] UI font: "+ex.Message);}return face;}}

  static RectOffset Off(int a){return new RectOffset(a,a,a,a);}static RectOffset Off(int x,int y){return new RectOffset(x,x,y,y);}
  static Kit Build(){Kit k=new Kit();GUISkin sk=UnityEngine.Object.Instantiate(GUI.skin);sk.name="RaceLabSkin";sk.hideFlags=HideFlags.HideAndDontSave;k.Skin=sk;if(Face!=null)sk.font=Face;
   int r=Px(8),fs=Px(14);Color sheen=new Color(1f,1f,1f,.09f);
   sk.window=new GUIStyle(){padding=new RectOffset(Px(14),Px(14),Px(54),Px(14)),border=Off(Px(12)+2)};if(Neon){sk.window.padding=new RectOffset(Px(UiNeon.Left),Px(UiNeon.Right),Px(UiNeon.Top),Px(UiNeon.Bottom));sk.window.border=Off(0);}else Bg(sk.window,Plate(Px(12),new Color(.066f,.082f,.105f,.975f),Back,Line));
   sk.label=Txt(new GUIStyle(sk.label),fs,Text);sk.label.wordWrap=true;sk.label.padding=Off(Px(2));sk.label.margin=Off(Px(2));
   sk.button=Btn(new GUIStyle(sk.button),fs,new Color(.2f,.24f,.3f),new Color(.16f,.19f,.24f),new Color(.26f,.31f,.38f),sheen,Text);
   sk.textField=Txt(new GUIStyle(sk.textField),fs,Text);Texture2D f0=Plate(r,Sunk,Sunk,Line),f1=Plate(r,Sunk,Sunk,Accent);Bg(sk.textField,f0);sk.textField.hover.background=Plate(r,Sunk,Sunk,Quiet);sk.textField.focused.background=sk.textField.onFocused.background=f1;sk.textField.border=Off(r+2);sk.textField.padding=Off(Px(9),Px(6));sk.textField.margin=Off(Px(2),Px(3));sk.textField.wordWrap=false;
   sk.textArea=new GUIStyle(sk.textField){wordWrap=true};
   sk.box=new GUIStyle(){padding=Off(Px(12),Px(10)),margin=Off(Px(2),Px(5)),border=Off(r+2)};if(Neon){int cw,ch,cl,cr,cv;Color[] cp=UiNeon.CardPlate(S,out cw,out ch,out cl,out cr,out cv);string ck="card"+S;Texture2D ct;if(!made.TryGetValue(ck,out ct)||ct==null)made[ck]=ct=New(cw,ch,cp);Bg(sk.box,ct);sk.box.border=new RectOffset(cl,cr,cv,cv);sk.box.padding=new RectOffset(Px(14),Px(14),Px(12),Px(13));}else Bg(sk.box,Plate(r,new Color(.125f,.15f,.19f),Card,sheen));
   int box=Px(18);sk.toggle=Txt(new GUIStyle(sk.toggle),fs,Text);sk.toggle.normal.background=sk.toggle.focused.background=Check(box,false,false);sk.toggle.hover.background=sk.toggle.active.background=Check(box,false,true);sk.toggle.onNormal.background=sk.toggle.onFocused.background=Check(box,true,false);sk.toggle.onHover.background=sk.toggle.onActive.background=Check(box,true,true);
   sk.toggle.border=new RectOffset(box+4,0,0,0);sk.toggle.padding=new RectOffset(box+Px(8),0,0,0);sk.toggle.fixedHeight=box;sk.toggle.overflow=Off(0);sk.toggle.margin=Off(Px(2),Px(5));sk.toggle.wordWrap=false;sk.toggle.clipping=TextClipping.Clip;sk.toggle.alignment=TextAnchor.MiddleLeft;
   int th=Px(20),thumb=Px(18);sk.horizontalSlider=new GUIStyle(){fixedHeight=th,border=Off(th/2,0),margin=new RectOffset(Px(4),Px(4),Px(2),Px(6))};Bg(sk.horizontalSlider,Track(th,Quiet));
   sk.horizontalSliderThumb=new GUIStyle(){fixedWidth=thumb,fixedHeight=thumb,margin=new RectOffset(0,0,Px(1),0)};Bg(sk.horizontalSliderThumb,Disc(thumb,Neon?new Color(.72f,.75f,.8f):Accent));sk.horizontalSliderThumb.hover.background=sk.horizontalSliderThumb.active.background=Disc(thumb,Neon?new Color(.92f,.94f,.98f):AccentHot);
   int sb=Px(8);sk.verticalScrollbar=new GUIStyle(){fixedWidth=sb,margin=new RectOffset(Px(6),0,0,0)};sk.verticalScrollbarThumb=new GUIStyle(){fixedWidth=sb,border=Off(sb/2)};Bg(sk.verticalScrollbarThumb,Plate(sb/2,Quiet,Quiet,Clear));sk.verticalScrollbarThumb.hover.background=Plate(sb/2,Dim,Dim,Clear);sk.verticalScrollbarThumb.active.background=Plate(sb/2,Accent,Accent,Clear);
   sk.horizontalScrollbar=new GUIStyle(){fixedHeight=sb,margin=new RectOffset(0,0,Px(4),0)};sk.horizontalScrollbarThumb=new GUIStyle(sk.verticalScrollbarThumb){fixedWidth=0,fixedHeight=sb};
   sk.verticalScrollbarUpButton=new GUIStyle();sk.verticalScrollbarDownButton=new GUIStyle();sk.horizontalScrollbarLeftButton=new GUIStyle();sk.horizontalScrollbarRightButton=new GUIStyle();sk.scrollView=new GUIStyle();
   sk.settings.selectionColor=new Color(Accent.r,Accent.g,Accent.b,.45f);sk.settings.cursorColor=Text;
   k.Body=sk.label;k.Bold=new GUIStyle(sk.label){fontStyle=FontStyle.Bold};k.One=new GUIStyle(k.Bold){wordWrap=false,clipping=TextClipping.Clip,alignment=TextAnchor.MiddleLeft};
   k.H1=Txt(new GUIStyle(k.One),Px(19),Text);k.H2=Txt(new GUIStyle(k.One),Px(15),Text);
   k.Muted=Txt(new GUIStyle(sk.label),Px(13),Dim);k.Small=Txt(new GUIStyle(sk.label),Px(12),Dim);k.Center=new GUIStyle(sk.label){alignment=TextAnchor.MiddleCenter};
   k.Value=Txt(new GUIStyle(k.One),Px(23),Text);k.Value.margin=k.Value.padding=Off(0);k.Caption=Txt(new GUIStyle(k.One),Px(11),Dim);k.Caption.fontStyle=FontStyle.Normal;k.Caption.margin=k.Caption.padding=Off(0);
   k.Primary=Btn(new GUIStyle(sk.button),fs,Neon?Color.Lerp(Sunk,Accent,.62f):new Color(1f,.5f,.2f),Neon?Color.Lerp(Sunk,Accent,.45f):new Color(.95f,.36f,.08f),Neon?Color.Lerp(Sunk,Accent,.8f):new Color(1f,.6f,.32f),new Color(1f,1f,1f,.22f),Color.white);k.Primary.fontStyle=FontStyle.Bold;
   k.Danger=Btn(new GUIStyle(sk.button),fs,new Color(.45f,.13f,.14f),new Color(.36f,.1f,.11f),new Color(.66f,.18f,.18f),new Color(1f,.5f,.5f,.22f),new Color(1f,.88f,.87f));
   k.Ghost=Btn(new GUIStyle(sk.button),Px(13),Clear,Clear,new Color(1f,1f,1f,.08f),new Color(1f,1f,1f,.10f),new Color(.78f,.82f,.88f));
   k.Tab=Btn(new GUIStyle(sk.button),fs,Panel,Panel,CardHover,sheen,Dim);k.Tab.margin=Off(Px(1));k.TabOn=new GUIStyle(k.Primary){margin=Off(Px(1))};
   k.Card=sk.box;k.Chip=new GUIStyle(sk.box){padding=Off(Px(10),Px(7)),margin=Off(Px(2),Px(2))};Bg(k.Chip,Plate(r,Panel,Panel,sheen));
   k.Badge=Txt(new GUIStyle(k.One),Px(11),Color.white);k.Badge.alignment=TextAnchor.MiddleCenter;k.Badge.padding=Off(Px(8),Px(2));k.Badge.margin=new RectOffset(Px(2),Px(4),Px(4),Px(2));int br=Px(8);k.Badge.border=Off(br+1);k.Badge.fixedHeight=2*br+3;k.Num=new GUIStyle(k.Badge){fixedHeight=0,padding=Off(0),margin=Off(0)};Bg(k.Badge,Plate(br,Color.white,Color.white,Clear));
   k.Header=new GUIStyle(){padding=new RectOffset(0,0,0,Px(4)),margin=new RectOffset(0,0,0,Px(4))};k.Close=Btn(new GUIStyle(sk.button),Px(16),Clear,Clear,new Color(.6f,.17f,.17f),Clear,Dim);k.Close.fixedWidth=k.Close.fixedHeight=Px(28);k.Close.padding=Off(0);
   int sw=Px(38),sh=Px(20);k.TrackOn=new GUIStyle(){border=Off(sh/2,0),fixedWidth=sw,fixedHeight=sh};Bg(k.TrackOn,Track(sh,Accent,sh));k.TrackOff=new GUIStyle(k.TrackOn);Bg(k.TrackOff,Track(sh,Quiet,sh));k.Knob=new GUIStyle(){fixedWidth=sh-4,fixedHeight=sh-4};Bg(k.Knob,Disc(sh-4,Color.white));
   k.RowText=new GUIStyle(sk.label){richText=true,padding=new RectOffset(Px(10),Px(62),Px(7),Px(7)),margin=Off(0,Px(1))};
   k.Tip=Txt(new GUIStyle(sk.label),Px(13),Text);k.Tip.padding=Off(Px(12),Px(9));k.Tip.border=Off(r+2);Bg(k.Tip,Plate(r,new Color(.17f,.2f,.25f),new Color(.14f,.17f,.215f),new Color(1f,1f,1f,.2f)));
   return k;}
  static GUIStyle Txt(GUIStyle g,int size,Color c){if(face!=null)g.font=face;g.fontSize=size;g.normal.textColor=g.hover.textColor=g.active.textColor=g.focused.textColor=c;g.onNormal.textColor=g.onHover.textColor=g.onActive.textColor=g.onFocused.textColor=c;return g;}
  static GUIStyle Btn(GUIStyle g,int size,Color top,Color bottom,Color hover,Color edge,Color text){int r=Px(8);Txt(g,size,text);g.alignment=TextAnchor.MiddleCenter;g.wordWrap=true;Bg(g,Plate(r,top,bottom,edge));g.hover.background=g.onHover.background=Plate(r,hover,Color.Lerp(hover,bottom,.35f),edge);g.active.background=g.onActive.background=Plate(r,bottom,top,edge);
   g.border=Off(r+2);g.padding=Off(Px(12),Px(6));g.margin=Off(Px(2),Px(3));g.overflow=Off(0);g.fixedHeight=0;g.contentOffset=Vector2.zero;return g;}
  static void Bg(GUIStyle g,Texture2D t){g.normal.background=g.hover.background=g.active.background=g.focused.background=t;g.onNormal.background=g.onHover.background=g.onActive.background=g.onFocused.background=t;}

  // ---- textures: made once, all destroyed by Free (the city is left) ----
  static readonly Dictionary<string,Texture2D> made=new Dictionary<string,Texture2D>();static readonly Dictionary<int,Texture2D> solids=new Dictionary<int,Texture2D>(),icons=new Dictionary<int,Texture2D>(),dots=new Dictionary<int,Texture2D>();static readonly Dictionary<int,GUIStyle> shapes=new Dictionary<int,GUIStyle>();
  static Texture2D New(int w,int h,Color[] px){Texture2D t=new Texture2D(w,h,TextureFormat.RGBA32,false){filterMode=FilterMode.Bilinear,wrapMode=TextureWrapMode.Clamp,hideFlags=HideFlags.HideAndDontSave};t.SetPixels(px);t.Apply(false,true);return t;}
  static Texture2D Make(string key,int w,int h,Func<float,float,Color> pixel){Texture2D t;if(made.TryGetValue(key,out t)&&t!=null)return t;Color[] px=new Color[w*h];for(int y=0;y<h;y++)for(int x=0;x<w;x++)px[y*w+x]=pixel(x+.5f,y+.5f);return made[key]=New(w,h,px);}
  static Texture2D Plate(int r,Color top,Color bottom,Color edge){string key=(Neon?"cut":"plate")+r+top+bottom+edge;Texture2D t;if(made.TryGetValue(key,out t)&&t!=null)return t;int n=2*r+8;return made[key]=New(n,n,Neon?UiArt.Cut(n,r*.8f,top,bottom,edge,Mathf.Max(1f,S)):UiArt.Plate(n,r,top,bottom,edge,Mathf.Max(1f,S)));}
  public static Texture2D Round(int size,int r,Color fill,Color edge){size=Math.Max(size,2*r+4);string key="round"+size+"/"+r+fill+edge;Texture2D t;if(made.TryGetValue(key,out t)&&t!=null)return t;return made[key]=New(size,size,UiArt.Plate(size,r,fill,fill,edge,1f));}
  public static Texture2D Disc(int size,Color c){return Make("disc"+size+c,size,size,(x,y)=>{float r=size*.5f,d=Mathf.Sqrt((x-r)*(x-r)+(y-r)*(y-r));Color o=c;o.a*=Mathf.Clamp01(r-d);return o;});}
  static Texture2D Track(int h,Color c,int bar=0){if(bar<=0)bar=Math.Max(4,h/3);return Make("track"+h+"/"+bar+c,h+2,h,(x,y)=>{Color o=c;o.a*=Mathf.Clamp01(.5f-UiArt.Box(x,y-(h-bar)*.5f,h+2,bar,bar*.5f));return o;});}
  static Texture2D Check(int box,bool on,bool hover){Color frame=on?Accent:hover?Dim:Quiet,fill=on?(hover?AccentHot:Accent):Sunk;return Make("check"+box+on+hover+(on?Accent:Clear),box+4,box,(x,y)=>{if(x>box)return Clear;float d=UiArt.Box(x,y,box,box,box*.25f);Color c=d>-1.6f?frame:fill;c.a*=Mathf.Clamp01(.5f-d);
    if(on){float u=x/box,v=y/box;if(Mathf.Min(Seg(u,v,.24f,.5f,.42f,.3f),Seg(u,v,.42f,.3f,.78f,.7f))<.075f)c=Color.white;}return c;});}
  static float Seg(float px,float py,float ax,float ay,float bx,float by){float vx=bx-ax,vy=by-ay,t=Mathf.Clamp01(((px-ax)*vx+(py-ay)*vy)/(vx*vx+vy*vy)),dx=px-ax-vx*t,dy=py-ay-vy*t;return Mathf.Sqrt(dx*dx+dy*dy);}
  // One colour (looked up by its 8-bit value: no strings, nothing new from frame to frame).
  public static Texture2D Solid(Color c){Color32 k=c;int key=k.r|k.g<<8|k.b<<16|k.a<<24;Texture2D t;if(solids.TryGetValue(key,out t)&&t!=null)return t;return solids[key]=New(2,2,new[]{c,c,c,c});}
  public static Texture2D Grip(){return Make("grip",16,16,(x,y)=>{float s=x+(16f-y);bool ridge=(s>17f&&s<19f)||(s>22f&&s<24f)||(s>27f&&s<29f);return ridge&&x>3f&&16f-y>3f?new Color(.55f,.6f,.68f,.9f):Clear;});}
  // white to clear, left to right (tinted when drawn); a white disc
  static Texture2D FadeRight{get{return Make("fade",64,2,(x,y)=>new Color(1f,1f,1f,(1f-x/64f)*(1f-x/64f)));}}
  static Texture2D Dot(int px){Texture2D t;if(dots.TryGetValue(px,out t)&&t!=null)return t;return dots[px]=New(px,px,UiArt.Plate(px,px*.5f,Color.white,Color.white,Clear,0f));}
  static Texture2D IconTex(Ic i,int px){int key=(int)i<<12|px;Texture2D t;if(icons.TryGetValue(key,out t)&&t!=null)return t;return icons[key]=New(px,px,UiArt.Icon((int)i,px));}
  // A white rounded shape of corner r, tinted when drawn.
  static GUIStyle Shape(int r){GUIStyle g;if(shapes.TryGetValue(r,out g)&&g.normal.background!=null)return g;g=new GUIStyle(){border=Off(r+1)};string key="shape"+r;Texture2D t=New(2*r+4,2*r+4,UiArt.Plate(2*r+4,r,Color.white,Color.white,Clear,0f));made[key]=t;g.normal.background=t;return shapes[r]=g;}
  static readonly Dictionary<int,GUIStyle> cutShapes=new Dictionary<int,GUIStyle>();static GUIStyle CutShape(int r){GUIStyle g;if(cutShapes.TryGetValue(r,out g)&&g.normal.background!=null)return g;g=new GUIStyle(){border=Off(r+1)};Texture2D t=New(2*r+4,2*r+4,UiArt.Cut(2*r+4,r*.85f,Color.white,Color.white,Clear,0f));made["cutshape"+r]=t;g.normal.background=t;return cutShapes[r]=g;}
  static GUIStyle shade;static int shadeSoft;
  // Everything made is destroyed (StreetControls.OnDestroy): textures, skins, the font.
  public static void Free(){UiWindow.ForgetAll();foreach(Dictionary<int,Texture2D> d in new[]{solids,icons,dots}){foreach(Texture2D t in d.Values)if(t!=null)UnityEngine.Object.Destroy(t);d.Clear();}foreach(Texture2D t in made.Values)if(t!=null)UnityEngine.Object.Destroy(t);foreach(Kit k in kits.Values)if(k.Skin!=null)UnityEngine.Object.Destroy(k.Skin);
   UiNeon.Free();labels.Clear();tones.Clear();cutShapes.Clear();made.Clear();shapes.Clear();kits.Clear();cuts.Clear();riches.Clear();Hud.Forget();shade=null;current=toastWindow=tipWindow=null;toast=tip=tipWas=null;Skin=null;if(face!=null)UnityEngine.Object.Destroy(face);face=null;faced=false;Typing=false;}

  // ---- drawing (Repaint only; nothing here is laid out) ----
  static readonly GUILayoutOption[] Full={GUILayout.ExpandWidth(true)};static readonly GUIContent temp=new GUIContent();static GUIContent T(string s){temp.text=s??"";return temp;}
  static bool Painting{get{return Event.current.type==EventType.Repaint;}}
  static Color Tinted(Color c){Color g=GUI.color;return new Color(c.r*g.r,c.g*g.g,c.b*g.b,c.a*g.a*(GUI.enabled?1f:.45f));}
  public static void Draw(Rect r,Texture t,Color c){if(!Painting)return;Color o=GUI.color;GUI.color=Tinted(c);GUI.DrawTexture(r,t);GUI.color=o;}
  public static void Fill(Rect r,float radius,Color c){if(!Painting||r.width<1f||r.height<1f)return;int q=Mathf.FloorToInt(Mathf.Min(radius,Mathf.Min(r.width,r.height)*.5f-1f));if(q<1){Draw(r,Solid(Color.white),c);return;}Color o=GUI.color;GUI.color=Tinted(c);bool off=!GUI.enabled;if(off)GUI.enabled=true;(Neon&&q>2&&radius<Mathf.Min(r.width,r.height)*.5f-1.5f?CutShape(q):Shape(q)).Draw(r,false,false,false,false);if(off)GUI.enabled=false;GUI.color=o;}
  public static void Icon(Rect r,Ic i,Color c){if(!Painting||i==Ic.None||Neon&&UiNeon.Icon(r,i,c))return;int px=Mathf.Clamp(Mathf.RoundToInt(Mathf.Min(r.width,r.height)),8,160);Draw(new Rect(Mathf.Round(r.x+(r.width-px)*.5f),Mathf.Round(r.y+(r.height-px)*.5f),px,px),IconTex(i,px),c);}
  public static void Write(Rect r,string t,GUIStyle s,Color c){if(!Painting)return;Color o=GUI.contentColor;GUI.contentColor=c;s.Draw(r,T(t),false,false,false,false);GUI.contentColor=o;}
  public static float Wide(string t,GUIStyle s){return s.CalcSize(T(t)).x;}
  // A heading: with the garage look in the racing letters, where they have all of it.
  public static void Head(Rect r,string t,GUIStyle s,Color c){if(Neon&&t!=null&&RmNeon.Can(t))UiNeon.Words(r,t,s.fontSize*1.16f,c,TextAnchor.MiddleLeft);else Write(r,t,s,c);}
  public static float HeadWide(string t,GUIStyle s){return Neon&&t!=null&&RmNeon.Can(t)?RmNeon.Wide(t,s.fontSize*1.16f)+Px(3):Wide(t,s);}

  // ---- what a control remembers from frame to frame (by its control id): hover, slides ----
  sealed class St {public float A,B,D,At=-1f,W;public int Rows=1;public Rect R;public string K1,K2;}
  static St State(int id){return (St)GUIUtility.GetStateObject(typeof(St),id);}
  // Seconds since it was last painted; a big number the first time, so everything starts where it belongs.
  static float Since(St s){float n=Time.unscaledTime,d=s.At<0f||n-s.At>.4f?1000f:n-s.At;s.At=n;return d;}
  static float Soft(float t){t=1f-Mathf.Clamp01(t);return 1f-t*t*t;}
  static readonly int HSwitch="rlSwitch".GetHashCode(),HButton="rlButton".GetHashCode(),HTabs="rlTabs".GetHashCode(),HNav="rlNav".GetHashCode(),HScroll="rlScroll".GetHashCode(),HSlide="rlSlide".GetHashCode();
  // The part of the window that can be seen (inside a scroll view: its own box), so rows scrolled away don't react.
  static Rect clip=new Rect(-1e5f,-1e5f,2e5f,2e5f);static readonly Stack<Rect> clips=new Stack<Rect>();static readonly Stack<St> scrolls=new Stack<St>();
  public static bool Hot(Rect r){Vector2 m=Event.current.mousePosition;return r.Contains(m)&&clip.Contains(GUIUtility.GUIToScreenPoint(m));}
  // A click on a rect (down and up on it).
  static bool Press(int id,Rect r){if(!GUI.enabled)return false;Event e=Event.current;switch(e.GetTypeForControl(id)){
    case EventType.MouseDown:if(e.button==0&&Hot(r)){GUIUtility.hotControl=id;GUIUtility.keyboardControl=0;e.Use();}break;case EventType.MouseDrag:if(GUIUtility.hotControl==id)e.Use();break;
    case EventType.MouseUp:if(GUIUtility.hotControl==id){GUIUtility.hotControl=0;bool hit=Hot(r);e.Use();if(hit)GUI.changed=true;return hit;}break;}return false;}

  // ---- scrolling: only up and down; remembers its box for Hot ----
  public static Vector2 BeginScroll(Vector2 at,params GUILayoutOption[] o){St s=State(GUIUtility.GetControlID(HScroll,FocusType.Passive));scrolls.Push(s);clips.Push(clip);if(s.R.width>0f)clip=Both(clip,s.R);return GUILayout.BeginScrollView(at,false,false,GUIStyle.none,GUI.skin.verticalScrollbar,GUI.skin.scrollView,o);}
  public static void EndScroll(){GUILayout.EndScrollView();if(scrolls.Count==0)return;St s=scrolls.Pop();clip=clips.Pop();if(Painting){Rect r=GUILayoutUtility.GetLastRect();Vector2 p=GUIUtility.GUIToScreenPoint(new Vector2(r.x,r.y));s.R=new Rect(p.x,p.y,r.width,r.height);}}
  // After a page failed inside its scroll view: out of the boxes it left open, or the rest of the window is drawn in them.
  internal static void Unwind(){while(scrolls.Count>0){scrolls.Pop();clip=clips.Pop();try{GUI.EndScrollView();}catch(Exception){}}}
  static Rect Both(Rect a,Rect b){float x=Mathf.Max(a.x,b.x),y=Mathf.Max(a.y,b.y);return new Rect(x,y,Mathf.Max(0f,Mathf.Min(a.xMax,b.xMax)-x),Mathf.Max(0f,Mathf.Min(a.yMax,b.yMax)-y));}

  // ---- tooltips and toasts (drawn last, by the window) ----
  static string tip,tipWas,toast;static float tipFrom,toastTill;static Color toastColour;static UiWindow tipWindow;
  public static void Tip(Rect r,string text){if(Painting&&!string.IsNullOrEmpty(text)&&Hot(r))tip=text;}
  public static void Tip(string text){if(Painting)Tip(GUILayoutUtility.GetLastRect(),text);} // for the control just drawn
  public static void Toast(string text){Toast(text,Good);}
  public static void Toast(string text,Color c){toastWindow=current;toast=text;toastColour=c;toastTill=Time.unscaledTime+2.2f;}
  internal static void Enter(UiWindow w){UiNeon.Tone=UiNeon.For(w.Tint);Use(w.Scale);clips.Clear();scrolls.Clear();colW.Clear();finding=false;current=w;if(letGo>=Time.frameCount-1)GUIUtility.keyboardControl=0;
   // Esc or Enter: the text field lets go. (Before the window's contents: the field itself uses up every key it is given. The game still waits this frame, or Esc would open its menu as well.)
   Event e=Event.current;if(e.type==EventType.MouseDown)HeldFrame=Time.frameCount; /* (pressed and let go within one slow frame: Input never shows it as down) */if(e.type==EventType.KeyDown&&GUIUtility.keyboardControl!=0&&(e.keyCode==KeyCode.Escape||e.keyCode==KeyCode.Return||e.keyCode==KeyCode.KeypadEnter)){GUIUtility.keyboardControl=0;typedFrame=Time.frameCount;e.Use();}Vector2 p=GUIUtility.GUIToScreenPoint(Vector2.zero);clip=w.Covered?new Rect():new Rect(p.x,p.y,w.Rect.width,w.Rect.height);tip=null;}
  internal static void Leave(UiWindow w){Event e=Event.current;
   if(e.type==EventType.MouseDown)GUIUtility.keyboardControl=0; /* (a click no control took: a text field lets go) */if(GUIUtility.keyboardControl!=0)typedFrame=Time.frameCount;if(!Painting)return;
   float now=Time.unscaledTime;if(toast!=null&&now<toastTill&&(toastWindow==null||toastWindow==w)){float a=Soft(Mathf.Min((toastTill-now)/.3f,(2.2f-(toastTill-now))/.15f)),tw=Wide(toast,One)+Px(46),h=Px(34);Rect r=new Rect((w.Rect.width-tw)*.5f,w.Rect.height-h-Px(16)*a,tw,h);Color o=GUI.color;GUI.color=new Color(1f,1f,1f,a);Fill(r,h*.5f,new Color(.16f,.19f,.24f,1f));Icon(new Rect(r.x+Px(12),r.y,Px(18),h),Ic.Check,toastColour);Write(new Rect(r.x+Px(36),r.y,tw,h),toast,One,Color.white);GUI.color=o;}
   if(!w.Over||w.Covered){if(w==tipWindow)tipWas=null;return;}if(tip!=tipWas||w!=tipWindow){tipWas=tip;tipWindow=w;tipFrom=now;}if(tip==null||now-tipFrom<.35f||GUIUtility.hotControl!=0)return;
   float f=Soft((now-tipFrom-.35f)/.15f),most=Mathf.Min(Px(340),w.Rect.width-Px(16)),q=Mathf.Min(most,TipStyle.CalcSize(T(tip)).x+2f),hi=TipStyle.CalcHeight(T(tip),q);Vector2 m=e.mousePosition;Rect b=new Rect(Mathf.Clamp(m.x+Px(12),Px(8),Mathf.Max(Px(8),w.Rect.width-q-Px(8))),m.y+Px(20),q,hi);if(b.yMax>w.Rect.height-Px(8))b.y=Mathf.Max(Px(8),m.y-hi-Px(10));Color old=GUI.color;GUI.color=new Color(1f,1f,1f,f);TipStyle.Draw(b,T(tip),false,false,false,false);GUI.color=old;}
  // A text field has the keyboard: the game's own shortcuts must wait (UiInput). StreetControls.Update calls Watch.
  static int typedFrame=-10;public static volatile bool Typing;internal static int HeldFrame=-10; // (the last frame a mouse button was down)
  internal static void Watch(){Load();GarageSet();UiNeon.Tick();if(Input.GetMouseButton(0)||Input.GetMouseButton(1)||Input.GetMouseButton(2)||Input.GetMouseButtonDown(0))HeldFrame=Time.frameCount;Typing=Time.frameCount-typedFrame<=2;if(Typing&&(Input.GetMouseButtonDown(0)||Input.GetMouseButtonDown(1))&&!UiWindow.MouseOverAny())LetGo();UiWindow.Shields();}
  // A click in the city (or a window opened again): the text field gives the keyboard back, else the game's shortcuts stay off.
  static int letGo=-10;static UiWindow current,toastWindow;internal static void LetGo(){letGo=Time.frameCount;}
  internal static void Shade(Rect r,float a){if(!Painting)return;int soft=Px(26);if(shade==null||shadeSoft!=soft){shadeSoft=soft;int n=2*soft+2*Px(12)+8;string key="shade"+soft;Texture2D t;if(!made.TryGetValue(key,out t)||t==null)made[key]=t=New(n,n,UiArt.Ring(UiArt.Shadow(n,Px(12),soft,.55f),n,soft,Px(6)));shade=new GUIStyle(){border=Off(soft+Px(12)+2)};shade.normal.background=t;}
   Color o=GUI.color;GUI.color=new Color(1f,1f,1f,a);shade.Draw(new Rect(r.x-soft,r.y-soft+Px(6),r.width+2*soft,r.height+2*soft),false,false,false,false);GUI.color=o;}
  // The title bar: an accent glow, the icon, the title.
  internal static void Title(float w,Ic icon,string title,Color tint,string sub=null){if(!Painting)return;if(Neon){float s=S;tint=UiNeon.Tone;if(RmNeon.Can(title.ToUpperInvariant()))UiNeon.Title(w,title,sub,tint,s);else Write(new Rect(Px(74),Px(20),w-Px(150),Px(40)),title,H1,Color.white);Icon(new Rect(Px(34),Px(23),Px(32),Px(32)),icon,Color.Lerp(tint,Color.white,.85f));return;}
   float h=Px(44),q=Px(12);Draw(new Rect(q,1f,w*.7f,h-1f),FadeRight,new Color(tint.r,tint.g,tint.b,.16f));Draw(new Rect(1f,h,w-2f,1f),Solid(Color.white),new Color(1f,1f,1f,.07f));Draw(new Rect(q,0f,w*.55f,Px(3)),FadeRight,tint);
   float x=Px(16);if(icon!=Ic.None){Icon(new Rect(x,0f,Px(22),h),icon,tint);x+=Px(32);}Write(new Rect(x,0f,w-x-Px(60),h),title,H1,Color.white);}

  // ================================================================== controls
  // Hints: a long one is cut to its first sentence and shown whole in the tooltip (unless the player wants them all).
  // Kept by the hint's own text, so a fixed hint costs nothing from frame to frame.
  public static bool FullHints;const int HintLength=110;sealed class CutText {internal string Text,More;}sealed class RichText {internal string Label,Text;internal int Size;}
  static readonly Dictionary<string,CutText> cuts=new Dictionary<string,CutText>();static readonly Dictionary<string,RichText> riches=new Dictionary<string,RichText>();
  static string Cut(string hint,int most,out string more){more=null;if(hint==null||FullHints||hint.Length<=most)return hint;CutText c;if(!cuts.TryGetValue(hint,out c)){if(cuts.Count>400)cuts.Clear();bool cut;c=new CutText{Text=UiArt.Short(hint,most,out cut),More=hint};cuts[hint]=c;}more=c.More;return c.Text;}
  static string Rich(string label,string hint,out string more){more=null;if(string.IsNullOrEmpty(hint))return label;string s=Cut(hint,HintLength,out more);int size=Px(12);RichText t;if(!riches.TryGetValue(s,out t)||t.Size!=size||t.Label!=label){if(riches.Count>400)riches.Clear();t=new RichText{Label=label,Size=size,Text=label+"\n<size="+size+"><color=#9eabbd>"+s+"</color></size>"};riches[s]=t;}return t.Text;}
  public static void Section(string title){Section(title,Ic.None);}
  public static void Section(string title,Ic icon){if(finding)return;Rect r=GUILayoutUtility.GetRect(1f,Px(36),Full);if(!Painting)return;float x=r.x+Px(2),y=r.y+Px(8),h=Px(24);if(icon!=Ic.None){Color ic=AccentHot;if(Neon&&icon==Ic.Live){float beat=UiNeon.Beat(Time.unscaledTime,FxQ.Calm);ic=Color.Lerp(Bad,Color.white,.35f*beat);ic.a=.45f+.55f*beat;}Icon(new Rect(x,y,Px(18),h),icon,ic);x+=Px(26);}else{Fill(new Rect(x,y+Px(4),Px(4),h-Px(8)),Px(2),Accent);x+=Px(12);}
   Head(new Rect(x,y,r.xMax-x,h),title,H2,Color.white);float tw=HeadWide(title,H2);Draw(new Rect(x+tw+Px(8),y+h*.5f,Mathf.Max(0f,r.xMax-x-tw-Px(8)),1f),Solid(Color.white),new Color(1f,1f,1f,.08f));}
  public static void Hint(string text){if(finding)return;string more,s=Cut(text,170,out more);GUILayout.Label(s,Muted);if(more!=null)Tip(more);}
  // A card: open, controls, close. (A title row with an icon and a note on the right.)
  public static void BeginCard(string title=null,Ic icon=Ic.None,string note=null){if(finding)return;GUILayout.BeginVertical(CardStyle);if(title==null)return;Rect r=GUILayoutUtility.GetRect(1f,Px(28),Full);if(!Painting)return;float x=r.x+Px(2);if(icon!=Ic.None){Icon(new Rect(x,r.y,Px(18),Px(22)),icon,AccentHot);x+=Px(26);}Head(new Rect(x,r.y,r.xMax-x,Px(22)),title,H2,Color.white);
   if(note!=null)Note(r,x+HeadWide(title,H2)+Px(12),Px(22),note);}
  // small words at the right end of a heading, cut off before they reach it
  static void Note(Rect r,float from,float h,string note){float nw=Mathf.Min(Wide(note,Caption),r.xMax-Px(10)-from);if(nw>Px(20))Write(new Rect(r.xMax-Px(8)-nw,r.y,nw,h),note,Caption,Color.white);}
  public static void EndCard(){if(!finding)GUILayout.EndVertical();}
  // Two columns where there is room (the same calls in every pass; one column: all under each other).
  static readonly Stack<float> colW=new Stack<float>();public static float ColWidth(float w,bool two){return two?(w-Px(14))*.5f:w;}
  public static bool BeginCols(float w,float need=600f){bool two=!finding&&w>=Px(need);if(two){colW.Push(ColWidth(w,true));GUILayout.BeginHorizontal();GUILayout.BeginVertical(GUILayout.Width(colW.Peek()));}return two;}
  public static void NextCol(bool two){if(!two)return;GUILayout.EndVertical();GUILayout.Space(Px(14));GUILayout.BeginVertical(GUILayout.Width(colW.Peek()));}
  public static void EndCols(bool two){if(two){colW.Pop();GUILayout.EndVertical();GUILayout.EndHorizontal();}}
  // A part that folds away (advanced settings, counters): if(Ui.Fold("Counters")){...}
  static readonly Dictionary<string,bool> folds=new Dictionary<string,bool>();
  public static bool Fold(string title,Ic icon=Ic.None,bool open=false,string note=null){if(finding)return true;bool o;if(!folds.TryGetValue(title,out o))o=open;Rect r=GUILayoutUtility.GetRect(1f,Px(38),Full);int id=GUIUtility.GetControlID(HButton,FocusType.Passive,r);if(Press(id,r)){o=!o;folds[title]=o;}
   if(Painting){St s=State(id);float dt=Since(s);s.A=Mathf.MoveTowards(s.A,Hot(r)?1f:0f,dt*8f);if(Neon)UiNeon.Side(new Rect(r.x,r.y+Px(2),r.width,r.height-Px(4)),0f,s.A,Accent);else Fill(new Rect(r.x,r.y+Px(2),r.width,r.height-Px(4)),Px(8),new Color(1f,1f,1f,.04f+.05f*s.A));float x=r.x+Px(10);Icon(new Rect(x,r.y,Px(16),r.height),o?Ic.Down:Ic.Right,Dim);x+=Px(26);if(icon!=Ic.None){Icon(new Rect(x,r.y,Px(18),r.height),icon,AccentHot);x+=Px(26);}Head(new Rect(x,r.y,r.xMax-x,r.height),title,One,Color.white);if(note!=null)Note(r,x+HeadWide(title,One)+Px(12),r.height,note);}return o;}
  // Live data for a window, taken once per frame at the layout pass and kept for the passes after it (a control that
  // appears between layout and paint throws "Getting control N's position in a group with only N controls").
  public static V Keep<V>(ref V cache,Func<V> fresh){Event e=Event.current;if(e==null||e.type==EventType.Layout||cache==null)cache=fresh();return cache;}

  // ---- find a setting: while finding, switches and sliders whose words don't match leave themselves out, and so do
  // headings, hints, cards, buttons and stats (draw only methods made of Ui controls between BeginFind and EndFind) ----
  static bool finding;static string find="";public static int Found;
  public static void BeginFind(string words){finding=true;find=words.Trim();Found=0;}public static void EndFind(){finding=false;}public static bool Finding{get{return finding;}}
  static bool Skip(string label,string hint){if(!finding)return false;bool hit=label.IndexOf(find,StringComparison.OrdinalIgnoreCase)>=0||hint!=null&&hint.IndexOf(find,StringComparison.OrdinalIgnoreCase)>=0;if(hit)Found++;return !hit;}

  // A switch: the label and its line on the left, the pill on the right; the whole row is the button.
  public static bool Switch(bool on,string label,string hint=null){if(Skip(label,hint))return on;string more,text=Rich(label,hint,out more);Rect r=GUILayoutUtility.GetRect(T(text),RowText,Full);int id=GUIUtility.GetControlID(HSwitch,FocusType.Passive,r);if(Press(id,r))on=!on;
   if(Painting){St s=State(id);float dt=Since(s);bool hot=GUI.enabled&&Hot(r);s.A=Mathf.MoveTowards(s.A,hot?1f:0f,dt*8f);s.B=Mathf.MoveTowards(s.B,on?1f:0f,dt*7f);if(s.A>0f)Fill(r,Px(8),new Color(1f,1f,1f,.05f*s.A));RowText.Draw(r,T(text),false,false,false,false);if(Neon)UiNeon.Switch(new Rect(r.xMax-Px(53),r.y+Px(6),Px(43),Px(25)),Soft(s.B),s.A);else Knobbed(new Rect(r.xMax-Px(50),r.y+Px(8),Px(38),Px(20)),Soft(s.B),s.A);if(hot&&more!=null)tip=more;}return on;}
  static void Knobbed(Rect p,float on,float hot){Fill(p,p.height*.5f,Color.Lerp(Color.Lerp(Quiet,Dim,.25f*hot),Color.Lerp(Accent,AccentHot,hot),on));int k=Mathf.RoundToInt(p.height)-4;Draw(new Rect(p.x+2f+(p.width-k-4f)*on,p.y+2f,k,k),Dot(k),Color.white);}
  // Label and value on one line, the slider and its line of text underneath. A default (def) shows as a tick; right-click goes back to it.
  public static float Slider(string label,float value,float min,float max,string shown,string hint=null,float def=float.NaN){if(Skip(label,hint))return value;string more,h=Cut(hint,HintLength,out more);
   Rect a=GUILayoutUtility.GetRect(1f,Px(26),Full),b=GUILayoutUtility.GetRect(1f,Px(24),Full),c=h!=null?GUILayoutUtility.GetRect(T(h),Small,Full):b;int id=GUIUtility.GetControlID(HSlide,FocusType.Passive,a);
   Rect all=new Rect(a.x,a.y,a.width,c.yMax-a.y+Px(3));bool knob=Neon&&a.width>Px(300);if(knob){float kw=Px(52);a.x+=kw;a.width-=kw;b.x+=kw;b.width-=kw;if(h!=null){c.x+=kw;c.width-=kw;}} /* (v31: a knob before it shows the same) */Rect t=new Rect(a.x+Px(10),b.y+Px(2),a.width-Px(20),Px(20));float thumb=Px(18);Event e=Event.current;if(!float.IsNaN(def)&&GUI.enabled&&e.type==EventType.MouseDown&&e.button==1&&Hot(all)){e.Use();GUI.changed=true;return def;}
   if(Painting){St s=State(id);float dt=Since(s);bool hot=GUI.enabled&&Hot(all);s.A=Mathf.MoveTowards(s.A,hot?1f:0f,dt*8f);if(s.A>0f)Fill(all,Px(8),new Color(1f,1f,1f,.05f*s.A));float vw=Wide(shown,One)+Px(14);Rect v=new Rect(a.xMax-vw-Px(8),a.y+Px(4),vw,Px(20));Write(new Rect(a.x+Px(8),a.y+Px(3),v.x-a.x-Px(10),Px(22)),label,One,Color.white);Fill(v,Px(6),CardHover);Write(new Rect(v.x+Px(5),v.y,vw,v.height),shown,One,AccentHot);
    float f=Mathf.InverseLerp(min,max,value);if(Neon){UiNeon.Slider(t,f,float.IsNaN(def)?float.NaN:Mathf.InverseLerp(min,max,def),s.A,S);if(knob)UiNeon.Knob(new Vector2(all.x+Px(28),a.y+Px(25)),Px(42),f,S);}
    float y=t.y+t.height*.5f-Px(3),run=t.width-thumb;if(!Neon){Fill(new Rect(t.x,y,t.width,Px(6)),Px(3),Quiet);Fill(new Rect(t.x,y,thumb*.5f+run*f,Px(6)),Px(3),Accent);}if(!Neon&&!float.IsNaN(def))Fill(new Rect(t.x+thumb*.5f+run*Mathf.InverseLerp(min,max,def)-1f,y-Px(3),2f,Px(12)),1f,Dim);if(h!=null)Write(new Rect(c.x+Px(8),c.y-Px(2),c.width-Px(8),c.height),h,Small,Color.white);if(hot&&more!=null&&e.mousePosition.y>c.y)tip=more;else if(hot&&e.mousePosition.y<b.y&&Wide(label,One)>v.x-a.x-Px(10))tip=label;} // (a name with no room for all of it)
   return GUI.HorizontalSlider(t,value,min,max,GUIStyle.none,Neon?Label(Skin.horizontalSliderThumb):Skin.horizontalSliderThumb);} // (the garage look has drawn its handle already)
  public static int IntSlider(string label,int value,int min,int max,string shown,string hint=null,float def=float.NaN){return Mathf.RoundToInt(Slider(label,value,min,max,shown,hint,def));}
  // A stat: a tile with a big number and its caption.
  public static void Stat(string value,string caption,Color colour,float width){if(finding)return;Rect r=GUILayoutUtility.GetRect(width,Px(60),GUILayout.Width(width),GUILayout.Height(Px(60)));if(!Painting)return;Rect q=new Rect(r.x+Px(2),r.y+Px(2),r.width-Px(4),r.height-Px(4));Chip.Draw(q,false,false,false,false);Fill(new Rect(q.x+Px(8),q.y+Px(11),Px(3),q.height-Px(22)),Px(2),colour);Head(new Rect(q.x+Px(18),q.y+Px(6),q.width-Px(20),Px(28)),value,Value,Color.white);Write(new Rect(q.x+Px(18),q.y+Px(34),q.width-Px(20),Px(16)),caption,Caption,Color.white);}

  // ---- pill tabs: one bar, the chosen one lit and sliding to its place; more rows when the names don't fit ----
  public static int Tabs(int selected,string[] names){return Pills(selected,names,99,null);}
  public static int Grid(int selected,string[] names,int perRow){return Pills(selected,names,Math.Max(1,perRow),null);}
  // (one control whatever the number of rows: the rows are worked out in the layout pass from the width it was last painted at)
  public static int Pills(int selected,string[] names,int perRow=99,Ic[] icon=null,float height=32f){int n=names.Length;if(n==0||finding)return selected;int id=GUIUtility.GetControlID(HTabs,FocusType.Passive);St s=State(id);float extra=Px(24)+(icon!=null?Px(22):0),h=Px(height),pad=Px(3);
   if(Event.current.type==EventType.Layout||s.Rows<1){int fit=Math.Min(perRow,n);if(s.W>0f){float need=1f;foreach(string t in names)need=Mathf.Max(need,Wide(t,One)+extra);fit=Mathf.Clamp((int)((s.W-2f*pad)/need),1,fit);}s.Rows=(n+fit-1)/fit;}
   int per=(n+s.Rows-1)/s.Rows;Rect r=GUILayoutUtility.GetRect(1f,s.Rows*h+2f*pad+Px(8),Full),bar=new Rect(r.x,r.y+Px(2),r.width,s.Rows*h+2f*pad);float cw=(bar.width-2f*pad)/per;
   Vector2 m=Event.current.mousePosition;int over=Hot(bar)?Mathf.Clamp((int)((m.x-bar.x-pad)/cw),0,per-1)+per*Mathf.Clamp((int)((m.y-bar.y-pad)/h),0,s.Rows-1):-1;if(over>=n)over=-1;if(Press(id,bar)&&over>=0)selected=over;
   if(Painting){s.W=r.width;float dt=Since(s),k=dt>100f?1f:1f-Mathf.Exp(-dt*18f);int at=Mathf.Clamp(selected,0,n-1);s.A=Mathf.Lerp(s.A,at%per,k);s.B=Mathf.Lerp(s.B,at/per,k);Fill(bar,Px(9),Sunk);if(selected>=0&&selected<n){Rect lit=new Rect(bar.x+pad+s.A*cw+1f,bar.y+pad+s.B*h+1f,cw-2f,h-2f);if(Neon)UiNeon.Button(lit,1,0f,0f,S);else TabOn.Draw(lit,false,false,false,false);}
    for(int i=0;i<n;i++){Rect q=new Rect(bar.x+pad+i%per*cw,bar.y+pad+i/per*h,cw,h);bool on=i==selected;if(i==over&&!on)Fill(new Rect(q.x+1f,q.y+1f,q.width-2f,q.height-2f),Px(7),new Color(1f,1f,1f,.07f));Color c=on?Color.white:i==over?Text:Dim;float tw=Wide(names[i],One),ic=icon!=null?Px(22):0f,x=q.x+Mathf.Max(Px(4),(q.width-tw-ic)*.5f);if(icon!=null){Icon(new Rect(x,q.y,Px(16),h),icon[i],c);x+=ic;}Write(new Rect(x,q.y,q.xMax-x,h),names[i],One,c);if(tw+ic>cw-Px(4))Tip(q,names[i]);}}return selected;}
  // One of many: < name >.
  public static int Stepper(string label,int selected,string[] names){if(names.Length==0)return 0;selected=Mathf.Clamp(selected,0,names.Length-1);if(finding)return selected;Rect r=GUILayoutUtility.GetRect(1f,Px(38),Full);float x=r.x;if(label!=null){Write(new Rect(x+Px(8),r.y,Px(120),Px(36)),label,One,Color.white);x+=Px(130);}
   Rect box=new Rect(x,r.y+Px(2),r.xMax-x,Px(32));Fill(box,Px(8),Sunk);float b=box.height;if(IconButton(new Rect(box.x,box.y,b,b),Ic.Left))selected=(selected+names.Length-1)%names.Length;if(IconButton(new Rect(box.xMax-b,box.y,b,b),Ic.Right))selected=(selected+1)%names.Length;Write(new Rect(box.x+b,box.y,box.width-2*b,b),names[selected],Center,Color.white);return selected;}
  // - 3 + for small numbers.
  public static int Count(string label,int value,int min,int max,string unit=null){if(Skip(label,null))return value;Rect r=GUILayoutUtility.GetRect(1f,Px(38),Full);float b=Px(30);Write(new Rect(r.x+Px(8),r.y,r.width-Px(150),r.height),label,One,Color.white);Rect box=new Rect(r.xMax-Px(140),r.y+Px(4),Px(132),b);Fill(box,Px(8),Sunk);bool en=GUI.enabled;GUI.enabled=en&&value>min;if(IconButton(new Rect(box.x,box.y,b,b),Ic.Minus))value--;GUI.enabled=en&&value<max;if(IconButton(new Rect(box.xMax-b,box.y,b,b),Ic.Plus))value++;GUI.enabled=en;Write(new Rect(box.x+b,box.y,box.width-2*b,b),unit!=null?value+" "+unit:value.ToString(),Center,AccentHot);return value;}

  // ---- buttons ----
  public static bool Button(string text,GUIStyle style=null,float height=30f){return Button(Ic.None,text,style,height);}
  // fit: only as wide as its words
  public static bool Button(Ic icon,string text,GUIStyle style=null,float height=34f,bool fit=false){if(finding)return false;GUIStyle g=style??Skin.button;Rect r=GUILayoutUtility.GetRect(T(text),g,GUILayout.Height(Px(height)),fit?GUILayout.Width(Wide(text,g)+(icon!=Ic.None?Px(25):0)+2f):GUILayout.ExpandWidth(true));return Button(r,icon,text,g);}
  public static bool Button(Rect r,Ic icon,string text,GUIStyle g){int id=GUIUtility.GetControlID(HButton,FocusType.Passive,r);bool hit=Press(id,r);if(Painting){St s=State(id);float dt=Since(s);bool hot=GUI.enabled&&Hot(r),down=GUIUtility.hotControl==id&&hot;s.A=Mathf.MoveTowards(s.A,hot?1f:0f,dt*9f);s.B=Mathf.MoveTowards(s.B,down?1f:0f,dt*14f);
     float push=s.B*S*1.5f;Rect q=new Rect(r.x+push,r.y+push*.6f,r.width-2f*push,r.height-1.2f*push);if(Neon)UiNeon.Button(q,g==Primary||g==TabOn?1:g==Danger?2:g==Ghost?3:0,s.A,s.B,S);if(icon==Ic.None){if(Neon)Write(q,text,Label(g),g.normal.textColor);else g.Draw(q,T(text),false,down,false,false);}else{if(!Neon)g.Draw(q,false,down,false,false);bool some=!string.IsNullOrEmpty(text);float ic=Px(18),gap=some?Px(7):0f,tw=some?Wide(text,g)-g.padding.horizontal:0f,x=q.x+Mathf.Max(Px(4),(q.width-tw-ic-gap)*.5f);Icon(new Rect(x,q.y,ic,q.height),icon,g.normal.textColor);if(some)Write(new Rect(x+ic+gap-Px(2),q.y,q.xMax-x-ic-gap,q.height),text,One,g.normal.textColor);}
     if(s.A>0f&&!Neon)Fill(q,Px(8),new Color(1f,1f,1f,.10f*s.A));}return hit;}
  // (the words of a button without its plate)
  static readonly Dictionary<GUIStyle,GUIStyle> labels=new Dictionary<GUIStyle,GUIStyle>();static GUIStyle Label(GUIStyle g){GUIStyle l;if(labels.TryGetValue(g,out l))return l;if(labels.Count>200)labels.Clear();l=new GUIStyle(g);Bg(l,null);return labels[g]=l;}
  public static bool IconButton(Rect r,Ic icon,string tooltip=null,bool danger=false){int id=GUIUtility.GetControlID(HButton,FocusType.Passive,r);bool hit=Press(id,r);if(Painting){St s=State(id);float dt=Since(s);bool hot=GUI.enabled&&Hot(r);s.A=Mathf.MoveTowards(s.A,hot?1f:0f,dt*9f);if(s.A>0f)Fill(r,Px(7),danger?new Color(.75f,.2f,.2f,s.A):new Color(1f,1f,1f,.12f*s.A));float k=Mathf.Round(r.height*.55f);Icon(new Rect(r.x+(r.width-k)*.5f,r.y+(r.height-k)*.5f+(GUIUtility.hotControl==id?1f:0f),k,k),icon,Color.Lerp(Dim,Color.white,s.A));Tip(r,tooltip);}return hit;}
  public static bool IconButton(Ic icon,string tooltip=null,float size=30f,bool danger=false){if(finding)return false;Rect r=GUILayoutUtility.GetRect(Px(size),Px(size),GUILayout.Width(Px(size)),GUILayout.Height(Px(size)));return IconButton(r,icon,tooltip,danger);}
  // Something that can't be undone: the first click asks, a second within 4 s does it. (No other buttons appear.
  // It is remembered with its words, so a row that moves up into its place isn't armed: put the name of the thing in "ask".)
  public static bool Sure(string text,string ask="Sure? Click again",GUIStyle style=null,float height=30f,Ic icon=Ic.None,bool fit=false){if(finding)return false;St s=State(GUIUtility.GetControlID(HSlide,FocusType.Passive));bool armed=s.D>Time.unscaledTime&&s.K1==text&&s.K2==ask;if(Button(armed?Ic.Warn:icon,armed?ask:text,armed?Danger:style??Ghost,height,fit)){if(armed){s.D=0f;return true;}s.D=Time.unscaledTime+4f;s.K1=text;s.K2=ask;}return false;}
  // A text field; "ghost" is shown in it while it is empty.
  public static string Field(string value,string ghost=null,int most=40,params GUILayoutOption[] o){string v=GUILayout.TextField(value??"",most,o);if(Painting&&v.Length==0&&ghost!=null){Rect r=GUILayoutUtility.GetLastRect();Write(new Rect(r.x+Px(9),r.y,r.width-Px(10),r.height),ghost,Muted1,new Color(.8f,.8f,.8f));}return v;}
  static GUIStyle Muted1{get{return Caption;}}

  // ---- the navigation down the side: names, icons, a small number (what's live); "-Caption" is a group's heading ----
  public static int Nav(int selected,string[] names,Ic[] icon,Color[] tint,int[] badge,bool slim){float h=Px(40),g=Px(26),total=0f;foreach(string t in names)total+=t[0]=='-'?g:h;Rect r=GUILayoutUtility.GetRect(1f,total,Full);int id=GUIUtility.GetControlID(HNav,FocusType.Passive,r);float y=r.y,at=r.y;int over=-1;
   for(int i=0;i<names.Length;i++){float q=names[i][0]=='-'?g:h;if(q==h&&Hot(new Rect(r.x,y,r.width,q)))over=i;if(i==selected)at=y;y+=q;}if(Press(id,r)&&over>=0)selected=over;if(!Painting)return selected;
   St s=State(id);float dt=Since(s);s.A=Mathf.Lerp(s.A,at-r.y,dt>100f?1f:1f-Mathf.Exp(-dt*16f));Color c=tint[Mathf.Clamp(selected,0,tint.Length-1)];if(Neon)c=UiNeon.For(c);Rect on=new Rect(r.x,r.y+s.A+Px(2),r.width,h-Px(4));if(Neon){y=r.y;for(int i=0;i<names.Length;i++){float q=names[i][0]=='-'?g:h;if(q==h)UiNeon.Side(new Rect(r.x,y+Px(2),r.width,h-Px(4)),0f,i==over&&i!=selected?1f:0f,c);y+=q;}UiNeon.Side(on,1f,0f,c);}else{Fill(on,Px(8),new Color(c.r,c.g,c.b,.17f));Fill(new Rect(on.x,on.y+Px(8),Px(3),on.height-Px(16)),Px(2),c);}y=r.y;
   for(int i=0;i<names.Length;i++){if(names[i][0]=='-'){if(slim)Draw(new Rect(r.x+Px(8),y+g*.5f,r.width-Px(16),1f),Solid(Color.white),new Color(1f,1f,1f,.1f));else Write(new Rect(r.x+Px(10),y+Px(8),r.width,Px(16)),names[i].Substring(1),Caption,Color.white);y+=g;continue;}
    if(i==over&&i!=selected&&!Neon)Fill(new Rect(r.x,y+Px(2),r.width,h-Px(4)),Px(8),new Color(1f,1f,1f,.06f));Icon(new Rect(slim?r.x:r.x+Px(11),y+(h-Px(20))*.5f,slim?r.width:Px(20),Px(20)),icon[i],i==selected?Neon?UiNeon.Bright(c):c:i==over?Text:Dim);if(!slim)Write(new Rect(r.x+Px(40),y,r.width-Px(44),h),names[i],One,i==selected?Color.white:i==over?Text:new Color(.8f,.84f,.9f));
    if(badge!=null&&badge[i]>0){string b=badge[i].ToString();float bw=Mathf.Max(Px(18),Wide(b,Num)+Px(10));Rect d=new Rect(r.xMax-bw-Px(slim?1:8),y+(slim?Px(2):(h-Px(18))*.5f),bw,Px(18));Fill(d,d.height*.5f,Neon?new Color(Bad.r,Bad.g,Bad.b,.72f+.28f*Mathf.Sin(Time.unscaledTime*4f)):Bad);Write(d,b,Num,Color.white);}if(slim)Tip(new Rect(r.x,y,r.width,h),names[i]);y+=h;}return selected;}

  // ---- small marks ----
  public static void Meter(string caption,float fraction,Color colour,float width){if(finding)return;float cw=Wide(caption,Small);Rect r=GUILayoutUtility.GetRect(cw+Px(width+8),Px(20),GUILayout.Width(cw+Px(width+8)),GUILayout.Height(Px(20)));if(!Painting)return;Write(new Rect(r.x,r.y,cw+Px(4),r.height),caption,Small,Color.white);Rect b=new Rect(r.x+cw+Px(6),r.y+Px(8),Px(width),Px(6));Fill(b,Px(3),Quiet);b.width=Mathf.Max(b.height,b.width*Mathf.Clamp01(fraction));if(fraction>.005f)Fill(b,Px(3),colour);}
  public static void Pill(string text,Color colour){Color b=GUI.backgroundColor,c=GUI.contentColor;GUI.backgroundColor=colour;GUI.contentColor=UiArt.DarkText(colour)?Sunk:Color.white;GUILayout.Label(text,Badge,GUILayout.ExpandWidth(false));GUI.backgroundColor=b;GUI.contentColor=c;}
  public static Color PlaceColour(int place){return place==1?Gold:place==2?Silver:place==3?Bronze:Quiet;}
  public static void Place(int place){Pill(TrackRules.Ordinal(place),PlaceColour(place));}
  // Nothing here yet: an icon, what is missing, what to do.
  public static void Empty(Ic icon,string title,string how){if(finding)return;GUILayout.BeginVertical(Chip);Rect r=GUILayoutUtility.GetRect(1f,Px(54),Full);Icon(new Rect(r.x,r.y+Px(10),r.width,Px(36)),icon,Quiet);GUILayout.Label(title,Center);Color c=GUI.contentColor;GUI.contentColor=Dim;GUILayout.Label(how,Center);GUI.contentColor=c;GUILayout.Space(Px(8));GUILayout.EndVertical();}
  public static int Columns(float width,float min,int most){return Mathf.Clamp((int)(width/(min*S)),1,most);}

  // ---- remembered windows ----
  static readonly string file=Plat.Data("StreetRacing.ui");
  static Dictionary<int,Rect> saved;
  static Vector2 savedFor; // the screen those places are for
  internal static bool Restore(UiWindow w,out Vector2 screen){Load();screen=savedFor;Rect r;if(!saved.TryGetValue(w.Id,out r))return false;w.Rect=r;return true;}
  internal static void Remember(UiWindow w){Here();saved[w.Id]=w.Rect;dirty=true;}
  static void Here(){Load();Vector2 now=new Vector2(Screen.width,Screen.height);if(now!=savedFor){if(savedFor.x>0f)foreach(int id in new List<int>(saved.Keys))saved[id]=PanelText.Refit(saved[id],savedFor,now);savedFor=now;}}
  static bool dirty;static float nextSave;
  // something else with a place on the screen (the buttons at the top): in screen pixels, fitted to another screen as the windows are
  internal static bool Recall(int id,out Rect r){Load();if(!saved.TryGetValue(id,out r))return false;r=PanelText.Refit(r,savedFor,new Vector2(Screen.width,Screen.height));return true;}
  internal static void Note(int id,Rect r){Here();saved[id]=r;dirty=true;SaveSoon();}
  internal static void SaveNow(){nextSave=0f;SaveSoon();}
  internal static void SaveSoon(){if(!dirty||Time.realtimeSinceStartup<nextSave)return;nextSave=Time.realtimeSinceStartup+2f;dirty=false;
   try{SafeFile.Text(file,w=>{w.WriteLine("v 20");if(savedFor.x>0f)w.WriteLine("screen "+F(savedFor.x)+" "+F(savedFor.y));w.WriteLine("text "+TextScale.ToString(System.Globalization.CultureInfo.InvariantCulture));w.WriteLine("hints "+(FullHints?1:0));w.WriteLine("garage "+(UiNeon.Want?1:0));foreach(KeyValuePair<int,Rect> p in saved)w.WriteLine(p.Key+" "+F(p.Value.x)+" "+F(p.Value.y)+" "+F(p.Value.width)+" "+F(p.Value.height));});}catch(Exception ex){Debug.LogWarning("[StreetRacing] UI settings: "+ex.Message);}}
  public static void TextSize(float v){if(Math.Abs(v-TextScale)<.001f)return;TextScale=v;dirty=true;}
  static int garage=-1;public static void Garage(bool on){if(on==UiNeon.Want)return;garage=on?1:0;} // (from the next frame: a window is being drawn)
  static void GarageSet(){if(garage<0)return;UiNeon.Want=garage==1;garage=-1;dirty=true;SaveSoon();}
  public static void Hints(bool full){if(full==FullHints)return;FullHints=full;riches.Clear();dirty=true;}
  static string F(float v){return v.ToString("0",System.Globalization.CultureInfo.InvariantCulture);}
  // (window places from before v20 are left out: the windows were made anew)
  static void Load(){if(saved!=null)return;saved=new Dictionary<int,Rect>();bool now=false;try{if(!File.Exists(file))return;foreach(string line in File.ReadAllLines(file)){string[] p=line.Split(' ');
    if(p.Length==2){float t;if(p[0]=="v")now=true;else if(p[0]=="hints")FullHints=p[1]=="1";else if(p[0]=="garage")UiNeon.Want=p[1]=="1";else if(p[0]=="text"&&float.TryParse(p[1],System.Globalization.NumberStyles.Float,System.Globalization.CultureInfo.InvariantCulture,out t))TextScale=Mathf.Clamp(t,.8f,1.5f);continue;}
    int id;float x,y,w,h;if(p.Length==3&&p[0]=="screen"&&float.TryParse(p[1],out x)&&float.TryParse(p[2],out y)&&x>200f&&y>200f)savedFor=new Vector2(x,y);if(now&&p.Length==5&&int.TryParse(p[0],out id)&&float.TryParse(p[1],out x)&&float.TryParse(p[2],out y)&&float.TryParse(p[3],out w)&&float.TryParse(p[4],out h)&&Mathf.Abs(x)+Mathf.Abs(y)+Mathf.Abs(w)+Mathf.Abs(h)<1e6f)saved[id]=new Rect(x,y,w,h);}}catch(Exception ex){Debug.LogWarning("[StreetRacing] UI settings: "+ex.Message);}}
  internal static void LoadTextScale(){Load();}
 }

 // A RaceLab window: a title bar with an icon and a close button, drag to move, the corner to resize.
 public sealed class UiWindow {
  public Rect Rect;public readonly int Id;public string Title;public Ic Icon=Ic.Flag;public Color Tint=Ui.Orange;public string Sub; // (v31) Sub: the section, beside the title
  readonly float minW,minH;readonly GUI.WindowFunction function;Action body;readonly bool restored;bool placed;Vector2 screen;Rect kept;
  Vector2 grabMouse,grabSize,resizeTo;bool closed,live;int drawnFrame=-10;static int errors;float opened;readonly UiShield shield=new UiShield();
  public bool Bare; // the whole screen, without a plate, a title or a corner: the page draws all of it (the car show)
  public bool Changed; // a setting in it was changed since this was last cleared (settings that save themselves)
  static readonly List<UiWindow> shown=new List<UiWindow>();
  public static bool MouseOverAny(){int f=Time.frameCount;for(int i=0;i<shown.Count;i++){UiWindow w=shown[i];if(f-w.drawnFrame<=2&&w.Over)return true;}return false;}
  internal static bool AnyOpen{get{int f=Time.frameCount;for(int i=0;i<shown.Count;i++)if(f-shown[i].drawnFrame<=2&&!shown[i].closed)return true;return false;}}
  internal static void ForgetAll(){foreach(UiWindow w in shown)w.shield.Free();shown.Clear();}
  internal static void Shields(){int f=Time.frameCount;for(int i=0;i<shown.Count;i++){UiWindow w=shown[i];if(f-w.drawnFrame<=2)continue;w.shield.Hide();if(w.live){w.live=false;GUIUtility.keyboardControl=0;Ui.LetGo();}}} // (a window put away by its key while a field in it had the keyboard)
  // Esc: the window in front closes, as with its X. False: none is open.
  internal static bool CloseTop(){int f=Time.frameCount;UiWindow top=null;foreach(UiWindow w in shown)if(f-w.drawnFrame<=2&&!w.closed&&(top==null||w.front>top.front))top=w;if(top==null)return false;top.closed=true;return true;}
  // initial and the least sizes are for a 1080-line screen at text size 1. (baseWidth: no longer used - a wider window has more room, not bigger text.)
  public UiWindow(int id,string title,Rect initial,float baseWidth,float minWidth,float minHeight){Id=id;Title=title;Rect=initial;minW=minWidth;minH=minHeight;function=Window;restored=Ui.Restore(this,out screen);}
  public float Scale{get{return Mathf.Clamp(Mathf.Min(Ui.Auto*Ui.TextScale,Rect.width/minW),.7f,3f);}}
  public float Inner{get{return Rect.width-(Ui.Neon&&!Bare?Ui.Px(UiNeon.Left)+Ui.Px(UiNeon.Right):Ui.Px(28))-Ui.Px(14);}} // width for content (beside a scrollbar)
  public bool Over{get{Vector3 m=Input.mousePosition;return Rect.Contains(new Vector2(m.x,Screen.height-m.y));}}
  // Another of our windows lies over this one where the mouse is (the last opened or clicked is in front): nothing in this one lights up.
  int front;static int fronts;internal bool Covered{get{int f=Time.frameCount;for(int i=0;i<shown.Count;i++){UiWindow w=shown[i];if(w!=this&&w.front>front&&f-w.drawnFrame<=2&&w.Over)return true;}return false;}}
  // Draw it (in OnGUI). False when the player closed it with the X (the game runs a window's contents after OnGUI, so
  // the click is reported by the next call).
  public bool Draw(Action content){if(closed){closed=false;GUIUtility.keyboardControl=0;return false;}
   if(ColossalFramework.UI.UIView.HasModalInput())return true; // (the game's menu or a question of its own is up: ours wait under it, or a click would press both)
   if(GUIUtility.hotControl!=0&&Time.frameCount-Ui.HeldFrame>2)GUIUtility.hotControl=0; // (what was held is gone from the page: the mouse would do nothing in any window)
   Vector2 now=new Vector2(Screen.width,Screen.height);if(Bare){Rect=kept=new Rect(0f,0f,now.x,now.y);placed=true;screen=now;}if(!placed){placed=true;if(!restored){float a=Ui.Auto,more=Ui.Neon?30f:0f;Rect=new Rect(Rect.x*a,Rect.y*a,Mathf.Min((Rect.width+more)*a,Screen.width-20f),Mathf.Min((Rect.height+more)*a,Screen.height-20f));Rect.x=Mathf.Clamp(Rect.x,0f,Screen.width-Rect.width-10f);Rect.y=Mathf.Clamp(Rect.y,0f,Screen.height-Rect.height-10f);screen=now;}else if(screen.x<1f)screen=now;}
   if(Ui.Neon&&!Bare){float a=Ui.Auto*.8f;Rect.width=Mathf.Max(Rect.width,Mathf.Min((minW+30f)*a,Screen.width-20f));Rect.height=Mathf.Max(Rect.height,Mathf.Min((minH+30f)*a,Screen.height-20f));} // (v31: the metal frame is wider than the plain edge)
   if(screen!=now){Rect=PanelText.Refit(Rect,screen,now);screen=now;} // (another resolution since: the same place and share of the screen)
   if(Time.frameCount-drawnFrame>2){opened=Time.unscaledTime;front=++fronts;Ui.LetGo();}live=true;drawnFrame=Time.frameCount;if(!shown.Contains(this))shown.Add(this);UiNeon.Tone=UiNeon.For(Tint);Ui.Use(Scale);GUISkin old=GUI.skin;GUI.skin=Ui.Skin;body=content;Color was=GUI.color;float f=Mathf.Clamp01((Time.unscaledTime-opened)/.14f);
   float slide=Bare||!Ui.Neon?0f:Mathf.Round(UiNeon.Slide(Time.unscaledTime-opened,FxQ.Calm)*Ui.S);Rect at=Rect;at.x+=slide;
   try{if(!Bare)Ui.Shade(at,f);GUI.color=new Color(1f,1f,1f,f);at=Bare?GUI.Window(Id,at,function,GUIContent.none,GUIStyle.none):GUI.Window(Id,at,function,GUIContent.none);at.x-=slide;Rect=at;}finally{GUI.skin=old;GUI.color=was;}
   if(resizeTo.x>0f){float a=Ui.Auto*.8f;Rect.width=Mathf.Clamp(resizeTo.x,minW*a,Screen.width-20f);Rect.height=Mathf.Clamp(resizeTo.y,minH*a,Screen.height-20f);resizeTo=Vector2.zero;}
   Rect r=new Rect(Mathf.Clamp(Rect.x,0f,Screen.width-60f),Mathf.Clamp(Rect.y,0f,Screen.height-40f),Math.Min(Rect.width,Screen.width),Math.Min(Rect.height,Screen.height));
   r=new Rect(Mathf.Round(r.x),Mathf.Round(r.y),Mathf.Round(r.width),Mathf.Round(r.height));if(r!=Rect)Rect=r; // (whole pixels: letters between two are blurred)
   if(Event.current.type==EventType.Repaint){if(GUIUtility.hotControl==0&&Rect!=kept){if(kept.width>0f)Ui.Remember(this);kept=Rect;}shield.Place(Rect);} // (dragging is over: its new place)
   Ui.SaveSoon();return true;}
  void Window(int id){if(Event.current.type==EventType.MouseDown&&front!=fronts)front=++fronts;Ui.Enter(this); // (the game runs window contents after every window is set up: this one's own size again)
   if(!Bare){bool art=Ui.Neon;if(art&&Event.current.type==EventType.Repaint)UiNeon.Window(new Rect(0f,0f,Rect.width,Rect.height),UiNeon.Tone,Time.unscaledTime-opened,Ui.S,FxQ.Calm);Ui.Title(Rect.width,Icon,Title,Tint,Sub);if(Ui.IconButton(new Rect(Rect.width-Ui.Px(art?58:38),Ui.Px(art?24:8),Ui.Px(28),Ui.Px(28)),Ic.Close,null,true))closed=true;}
   bool was=GUI.changed;GUI.changed=false;Color tint=GUI.color;
   // a layout call in here after a failure would throw again (and leave the GUI clip stack unbalanced): log only
   try{if(body!=null)body();}catch(ExitGUIException){throw;}catch(Exception ex){if(errors++<10)Debug.LogError("[StreetRacing] "+Title+": "+ex);Ui.Unwind();GUI.enabled=true;GUI.color=tint;}
   if(GUI.changed)Changed=true;GUI.changed|=was;if(Bare){Ui.Leave(this);return;}
   float g=Ui.Px(18);float gi=Ui.Neon?Ui.Px(20):2f;Rect grip=new Rect(Rect.width-g-gi,Rect.height-g-gi,g,g);GUI.DrawTexture(grip,Ui.Grip());
   int ctrl=GUIUtility.GetControlID(FocusType.Passive);Event e=Event.current;
   switch(e.GetTypeForControl(ctrl)){
    case EventType.MouseDown:if(e.button==0&&grip.Contains(e.mousePosition)){GUIUtility.hotControl=ctrl;grabMouse=e.mousePosition;grabSize=new Vector2(Rect.width,Rect.height);e.Use();}break;
    case EventType.MouseDrag:if(GUIUtility.hotControl==ctrl){resizeTo=grabSize+(e.mousePosition-grabMouse);e.Use();}break;
    case EventType.MouseUp:if(GUIUtility.hotControl==ctrl){GUIUtility.hotControl=0;e.Use();}break;}
   Ui.Leave(this);UiNeon.Tone=UiNeon.Pink;GUI.DragWindow(new Rect(0,0,Rect.width-Ui.Px(Ui.Neon?64:44),Ui.Px(Ui.Neon?UiNeon.Top:44)));}
 }
 // The game's own buttons under a RaceLab window: an empty panel of the game's UI lies under it, so a click on the
 // window doesn't press them as well (UIInput finds its component with a ray of its own and knows nothing of OnGUI).
 sealed class UiShield {
  ColossalFramework.UI.UIPanel p;Rect at;float look;static int errors;
  internal void Place(Rect r){try{ColossalFramework.UI.UIView v=ColossalFramework.UI.UIView.GetAView();if(v==null)return;if(p==null){p=(ColossalFramework.UI.UIPanel)v.AddUIComponent(typeof(ColossalFramework.UI.UIPanel));p.name="RaceLabShield";p.isInteractive=true;p.canFocus=false;p.isVisible=false;at=new Rect();}
    if(r!=at){at=r;float k=v.fixedHeight/(float)Screen.height;p.size=new Vector2(r.width*k,r.height*k);p.relativePosition=new Vector3(r.x*k,r.y*k);}if(!p.isVisible){p.isVisible=true;p.BringToFront();look=Time.unscaledTime+1f;}
    // a panel of the game's opened since lies on top of it (looked for once a second: bringing one to the front redraws the whole interface)
    else if(Time.unscaledTime>look){look=Time.unscaledTime+1f;Transform t=v.transform;for(int i=0;i<t.childCount;i++){ColossalFramework.UI.UIComponent c=t.GetChild(i).GetComponent<ColossalFramework.UI.UIComponent>();if(c!=null&&c!=p&&c.zOrder>p.zOrder&&c.isVisible&&c.isInteractive&&c.name!="RaceLabShield"){p.BringToFront();break;}}}}catch(Exception ex){if(errors++<1)Debug.LogWarning("[RaceLab] Window shield: "+ex.Message);}}
  internal void Hide(){if(p!=null&&p.isVisible)p.isVisible=false;}
  internal void Free(){if(p!=null)UnityEngine.Object.Destroy(p.gameObject);p=null;}
 }
 // The game asks UIView.IsInsideUI before zooming the camera or using a tool, and UIView.HasInputFocus before every
 // shortcut and the camera's keys: over one of our windows, or typing in one, the answer is yes.
 public static class UiInput {
  public static void Install(HarmonyLib.Harmony h){try{FontQuiet.Install(h);}catch(Exception ex){Debug.LogWarning("[RaceLab] Font rebuilds: "+ex.Message);}Post(h,"IsInsideUI","Inside");Post(h,"HasInputFocus","Focus");
   System.Reflection.MethodInfo esc=typeof(GameKeyShortcuts).GetMethod("Escape",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Public,null,Type.EmptyTypes,null);
   if(esc!=null)h.Patch(esc,prefix:new HarmonyLib.HarmonyMethod(typeof(UiInput).GetMethod("Escape")));else Debug.LogWarning("[StreetRacing] GameKeyShortcuts.Escape not found");}
  // Esc: what is being laid out in the city takes it (its tool sees the key itself), then the RaceLab window in front; else the game's own.
  public static bool Escape(){try{if(!Street.Active)return true;ToolController tc=ToolsModifierControl.toolController;return !(RaceEditor.Mode!=EditMode.None||tc!=null&&tc.CurrentTool is CitiesRaceLab.TrackTool||UiWindow.CloseTop());}catch(Exception ex){if(errors++<3)Debug.LogWarning("[RaceLab] Esc: "+ex.Message);return true;}}
  static int errors;
  static void Post(HarmonyLib.Harmony h,string game,string mine){System.Reflection.MethodInfo m=typeof(ColossalFramework.UI.UIView).GetMethod(game,System.Reflection.BindingFlags.Public|System.Reflection.BindingFlags.Static,null,Type.EmptyTypes,null);
   if(m!=null)h.Patch(m,postfix:new HarmonyLib.HarmonyMethod(typeof(UiInput).GetMethod(mine)));else Debug.LogWarning("[StreetRacing] UIView."+game+" not found");}
  public static void Inside(ref bool __result){if(!__result&&(RacerMode.On||UiWindow.MouseOverAny()||RacerMode.LooseHit()||DealerShop.Hit()))__result=true;}
  public static void Focus(ref bool __result){if(Ui.Typing||GarageShop.Open||DealerShop.Open)__result=true;}
 }
}
