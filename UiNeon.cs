using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
namespace CitiesStreetRacing {
 // v31: the garage look of the RaceLab windows, from pictures the player made (cut by MakeMenu.py; they lie in the DLL): a metal
 // frame with a line of neon, a garage at night behind the pages, slanted buttons, real switches, knobs and sliders. Every section
 // has a neon color of its own. The kit in StreetUI.cs asks here first; switched off, or until all pictures are read, it draws as before.
 public enum UiPiece {Frame,FrameLight,Bolt,Small,Card,CardLight,Buttons,ButtonLight,Side,SideLight,Knob,KnobLight,Switch,Track,Handle,Icons,Paint,Garage,Letters,Styles}
 public static class UiNeon {
  public const int Kinds=20;static readonly Texture2D[] made=new Texture2D[Kinds];static int next;static bool bad;static Color32[] card;static int cardW,cardH;
  public static string Name(UiPiece p){return p==UiPiece.Letters?"RaceLab.Hud.letters.png":p==UiPiece.Styles?"RaceLab.Hud.icons.png":"RaceLab.Hud.menu-"+p.ToString().ToLowerInvariant()+(p==UiPiece.Garage?".jpg":".png");}
  // The player's choice (kept with the windows' places), and whether it can be drawn.
  public static bool Want=true;public static bool On{get{return Want&&(RmDraw.Probe!=null||next>=Kinds&&!bad);}}
  // One picture a frame from when the city is there. (main thread)
  internal static void Tick(){if(!Want||next>=Kinds||bad)return;int k=next;UiPiece p=(UiPiece)k;try{using(Stream s=typeof(UiNeon).Assembly.GetManifestResourceStream(Name(p))){if(s==null)throw new Exception("not in the DLL");byte[] b=new byte[s.Length];int n=0,g;while(n<b.Length&&(g=s.Read(b,n,b.Length-n))>0)n+=g;bool mips=p!=UiPiece.KnobLight&&p!=UiPiece.Garage;
     Texture2D t=new Texture2D(2,2,TextureFormat.RGBA32,mips){name="RaceLab window "+p,hideFlags=HideFlags.HideAndDontSave};if(!t.LoadImage(b,p!=UiPiece.Card)){UnityEngine.Object.Destroy(t);throw new Exception("no picture");}t.wrapMode=TextureWrapMode.Clamp;t.filterMode=mips?FilterMode.Trilinear:FilterMode.Bilinear;if(mips)t.mipMapBias=-.4f;made[k]=t;if(p==UiPiece.Card){card=t.GetPixels32();cardW=t.width;cardH=t.height;}}next++;}
   catch(Exception ex){bad=true;Debug.LogWarning("[RaceLab] The windows' look, the picture "+p+": "+ex.Message);}}
  internal static void Free(){for(int i=0;i<Kinds;i++){if(made[i]!=null)UnityEngine.Object.Destroy(made[i]);made[i]=null;}next=0;bad=false;card=null;Tone=Pink;}

  // ---- the sections' colors ----
  public static readonly Color Pink=new Color(1f,.24f,.62f),Cyan=new Color(.1f,.88f,.96f),Amber=new Color(1f,.7f,.2f),Violet=new Color(.68f,.42f,1f),Ice=new Color(.6f,.8f,1f);
  public static Color Tone=Pink; // of the window being drawn
  static bool Same(Color a,Color b){return Math.Abs(a.r-b.r)+Math.Abs(a.g-b.g)+Math.Abs(a.b-b.b)<.01f;}
  // The neon for a window's own tint: street racing pink, legal racing cyan, the RaceWay amber, racer mode violet, the rest ice blue.
  public static Color For(Color tint){return Same(tint,Ui.Orange)?Pink:Same(tint,Ui.Good)?Cyan:Same(tint,Ui.Info)?Amber:Same(tint,Ui.Violet)?Violet:Same(tint,Ui.Dim)||Same(tint,Ui.Text)?Ice:tint;}
  public static Color Bright(Color c){return Color.Lerp(c,Color.white,.38f);}
  static Color A(Color c,float a){return new Color(c.r,c.g,c.b,c.a*a);}

  // ---- drawing ---- uv: the part of the picture, 0-1, from below
  public static readonly Rect All=new Rect(0f,0f,1f,1f);
  public static void Put(UiPiece p,Rect r,Rect uv,Color c){if(!(c.a>.004f)||!(r.width>.5f)||!(r.height>.5f)||!RmMath.Ok(r.x+r.y+r.width+r.height))return;if(RmDraw.Probe!=null){RmDraw.Probe.Add(new RmMark{Kind='U',R=r,What=(int)p,C=c,Uv=uv,T=""});return;}
   if(Event.current.type!=EventType.Repaint)return;Texture2D t=made[(int)p];if(t==null)return;Color o=GUI.color;GUI.color=new Color(c.r*o.r,c.g*o.g,c.b*o.b,c.a*o.a*(GUI.enabled?1f:.45f));GUI.DrawTextureWithTexCoords(r,t,uv);GUI.color=o;}
  static void Flat(Rect r,Color c){if(RmDraw.Probe!=null){RmDraw.Probe.Add(new RmMark{Kind='F',R=r,C=c});return;}Ui.Draw(r,Ui.Solid(Color.white),c);}
  // A picture whose ends keep their shape. x,y,w,h: where it lies on its sheet of W x H points (y from the top); end: how wide its ends are.
  static void Three(UiPiece p,Rect r,float x,float y,float w,float h,float W,float H,float end,Color c){float e=Mathf.Round(end*r.height/h);if(2f*e>r.width-1f)e=Mathf.Floor((r.width-1f)*.5f);float v=1f-(y+h)/H,vh=h/H;Put(p,new Rect(r.x,r.y,e,r.height),new Rect(x/W,v,end/W,vh),c);Put(p,new Rect(r.x+e,r.y,r.width-2f*e,r.height),new Rect((x+end+1f)/W,v,(w-2f*end-2f)/W,vh),c);Put(p,new Rect(r.xMax-e,r.y,e,r.height),new Rect((x+w-end)/W,v,end/W,vh),c);}
  // The same in both directions. x0..x3, y0..y3: the cuts on the sheet (from the top); k: how large its corners are drawn. Its middle is left out.
  static void Nine(UiPiece p,Rect r,float x0,float x1,float x2,float x3,float y0,float y1,float y2,float y3,float W,float H,float k,Color c){float l=Mathf.Round((x1-x0)*k),g=Mathf.Round((x3-x2)*k),t=Mathf.Round((y1-y0)*k),b=Mathf.Round((y3-y2)*k),fx=Mathf.Min(1f,r.width/(l+g+2f)),fy=Mathf.Min(1f,r.height/(t+b+2f));l=Mathf.Floor(l*fx);g=Mathf.Floor(g*fx);t=Mathf.Floor(t*fy);b=Mathf.Floor(b*fy);
   for(int j=0;j<3;j++)for(int i=0;i<3;i++){if(i==1&&j==1)continue;float u0=i==0?x0:i==1?x1:x2,u1=i==0?x1:i==1?x2:x3,v0=j==0?y0:j==1?y1:y2,v1=j==0?y1:j==1?y2:y3;Put(p,new Rect(i==0?r.x:i==1?r.x+l:r.xMax-g,j==0?r.y:j==1?r.y+t:r.yMax-b,i==0?l:i==1?r.width-l-g:g,j==0?t:j==1?r.height-t-b:b),new Rect(u0/W,1f-v1/H,(u1-u0)/W,(v1-v0)/H),c);}}

  // ---- a window ---- the room its frame needs (for a scale of 1): left, right, top, bottom
  public const float Left=34f,Right=24f,Top=66f,Bottom=32f,Big=640f;
  // since: seconds since it was opened. The neon comes on with a flicker.
  public static void Window(Rect r,Color tone,float since,float S,bool calm){float on=RmFly.Flicker(since,calm);bool big=r.width>=Big*S;float il=(big?15f:9f)*S,it=(big?14f:9f)*S,ib=(big?16f:9f)*S;Rect q=new Rect(r.x+il,r.y+it,r.width-2f*il,r.height-it-ib);
   // the garage, cut to the window's shape; the corners stay free
   float want=q.width/Mathf.Max(1f,q.height),pic=1280f/720f,uw=want<pic?want/pic:1f,uh=want<pic?1f:pic/want,cut=(big?0f:6f)*S;Rect uv=new Rect((1f-uw)*.5f,(1f-uh)*.35f,uw,uh);
   if(cut<=0f)Put(UiPiece.Garage,q,uv,new Color(.92f,.92f,.95f,1f));else{float cy=cut/q.height,cx=cut/q.width;Put(UiPiece.Garage,new Rect(q.x+cut,q.y,q.width-2f*cut,cut),new Rect(uv.x+uv.width*cx,uv.yMax-uv.height*cy,uv.width*(1f-2f*cx),uv.height*cy),Color.white);Put(UiPiece.Garage,new Rect(q.x,q.y+cut,q.width,q.height-2f*cut),new Rect(uv.x,uv.y+uv.height*cy,uv.width,uv.height*(1f-2f*cy)),Color.white);Put(UiPiece.Garage,new Rect(q.x+cut,q.yMax-cut,q.width-2f*cut,cut),new Rect(uv.x+uv.width*cx,uv.y,uv.width*(1f-2f*cx),uv.height*cy),Color.white);}
   Flat(new Rect(q.x+cut,q.y+cut,q.width-2f*cut,q.height-2f*cut),new Color(.02f,.024f,.032f,.42f));
   if(big){Nine(UiPiece.Frame,r,6f,126f,960f,1071f,4f,132f,474f,595f,1075f,605f,.5f*S,Color.white);Nine(UiPiece.FrameLight,r,6f,126f,960f,1071f,4f,132f,474f,595f,1075f,605f,.5f*S,A(tone,on));}
   else{Nine(UiPiece.Small,r,0f,80f,642f,722f,0f,80f,388f,468f,722f,468f,.44f*S,Color.white);float b=11f*S,m=8.5f*S;for(int i=0;i<2;i++)for(int j=0;j<3;j++){float bx=r.x+Mathf.Lerp(46f*S,r.width-46f*S,j*.5f);Put(UiPiece.Bolt,new Rect(bx-b*.5f,(i==0?r.y+m:r.yMax-m)-b*.5f,b,b),All,Color.white);}float x=r.x+19f*S,y=r.y+44f*S,h=r.height-88f*S;for(int k=3;k>=0;k--){float w=(2.4f+k*k*1.5f)*S;Flat(new Rect(x-w*.5f,y,w,h),A(k==0?Bright(tone):tone,on*(k==0?1f:.16f)));}}}
  // Its title: paint behind the words, in the section's color.
  public static void Title(float width,string title,string sub,Color tone,float S){string t=(title??"").ToUpperInvariant();bool can=RmNeon.Can(t);if(!can)return;float px=29f*S,x=74f*S,y=20f*S,h=40f*S,w=RmNeon.Wide(t,px),room=width-x-70f*S;if(w>room){px*=Mathf.Max(.5f,room/w);w=RmNeon.Wide(t,px);}
   float pw=Mathf.Max(210f*S,w*1.5f+60f*S),ph=pw*.34f;if(ph>112f*S){ph=112f*S;}Rect p=new Rect(x+w*.5f-pw*.5f,y+h*.5f-ph*.47f,pw,ph);float top=17f*S;float k=Mathf.Clamp01((top-p.y)/p.height);float lx=20f*S,kx=Mathf.Clamp01((lx-p.x)/p.width);Put(UiPiece.Paint,new Rect(p.x+p.width*kx,p.y+p.height*k,p.width*(1f-kx),p.height*(1f-k)),new Rect(kx,0f,1f-kx,1f-k),A(tone,.78f));
   Words(new Rect(x,y,room,h),t,px,Color.white,TextAnchor.MiddleLeft);if(string.IsNullOrEmpty(sub))return;string s=sub.ToUpperInvariant();float sx=Mathf.Max(x+w+22f*S,p.xMax-20f*S);if(RmNeon.Can(s)&&sx+RmNeon.Wide(s,19f*S)<width-70f*S)Words(new Rect(sx,y+2f*S,width-70f*S-sx,h),s,19f*S,Bright(tone),TextAnchor.MiddleLeft);}

  // ---- letters ----
  public static void Words(Rect r,string t,float px,Color c,TextAnchor a){float full=RmNeon.Wide(t,px);if(full>r.width&&r.width>1f)px*=Mathf.Max(.55f,r.width/full); /* (too long: smaller) */if(RmDraw.Probe!=null){RmNeon.Words(r,t,px,c,a);return;}if(Event.current.type!=EventType.Repaint)return;Texture2D s=made[(int)UiPiece.Letters];if(s==null)return;float k=px/HudFont.Em,w=RmNeon.Wide(t,px),x=Mathf.Round((int)a%3==0?r.x:(int)a%3==1?r.x+(r.width-w)*.5f:r.xMax-w),y=Mathf.Round(r.y+r.height*.5f+.345f*px);Color o=GUI.color,cc=GUI.contentColor;GUI.color=new Color(c.r*o.r,c.g*o.g,c.b*o.b,c.a*o.a*(GUI.enabled?1f:.45f));
   for(int i=0;i<t.Length;i++){int g=t[i]-HudFont.First;if(g<0||g>=HudFont.Count)continue;if(g>0){Rect q,uv;RmNeon.Letter(g,x,y,k,out q,out uv);GUI.DrawTextureWithTexCoords(q,s,uv);}x+=HudFont.Step[g]*k;}GUI.color=o;GUI.contentColor=cc;}

  // ---- controls ----
  // A slanted button. kind: 0 plain, 1 the main one, 2 dangerous, 3 quiet; hot, down: 0-1.
  public static void Button(Rect r,int kind,float hot,float down,float S){if(r.width<r.height*2f){Side(r,kind==1?1f:0f,Mathf.Max(hot,down),kind==2?new Color(1f,.3f,.26f):Tone);return;} /* (too short for slanted ends) */int cell=down>.5f?1:kind==3?2:0;Color plate=kind==1?Color.Lerp(Color.white,Tone,.62f)*1.0f:kind==2?new Color(1f,.42f,.42f):Color.white;plate.a=kind==3?.8f:1f;Three(UiPiece.Buttons,r,6f,cell*84f+4f,500f,76f,512f,252f,50f,plate);
   Color light=kind==2?new Color(1f,.3f,.26f):Tone;float on=kind==1?.72f+.28f*hot:.85f*hot;if(on<=.01f)return;float m=15.2f*r.height/76f;Three(UiPiece.ButtonLight,new Rect(r.x-m,r.y-m,r.width+2f*m,r.height+2f*m),0f,0f,530f,108f,530f,108f,66f,A(light,on));}
  // A button of the menu down the side, or a part that folds away. lit: 0-1
  public static void Side(Rect r,float lit,float hot,Color tone){Three(UiPiece.Side,r,3f,3f,250f,110f,256f,232f,26f,new Color(1f,1f,1f,.94f));if(hot>.01f)Three(UiPiece.Side,r,3f,119f,250f,110f,256f,232f,26f,new Color(1f,1f,1f,.55f*hot));if(lit<=.01f)return;Three(UiPiece.Side,r,3f,119f,250f,110f,256f,232f,26f,A(Color.Lerp(Color.white,tone,.35f),lit));float m=16f*r.height/110f;Three(UiPiece.SideLight,new Rect(r.x-m,r.y-m,r.width+2f*m,r.height+2f*m),0f,0f,282f,142f,282f,142f,44f,A(tone,lit));}
  public static void Switch(Rect r,float on,float hot){Rect Cell=new Rect(10f/144f,0f,124f/144f,72f/240f);Color c=Color.Lerp(Color.white,new Color(1.25f,1.25f,1.25f),hot);Cell.y=1f-76f/240f;Put(UiPiece.Switch,r,Cell,c);if(on<=.01f)return;Cell.y=1f-156f/240f;Put(UiPiece.Switch,r,Cell,A(c,on));Cell.y=1f-236f/240f;Put(UiPiece.Switch,r,Cell,A(Tone,on));}
  // The track, lit up to where the handle stands. f: 0-1; mark: where its usual value is (NaN: none).
  public static void Slider(Rect r,float f,float mark,float hot,float S){float h=15f*S,y=r.y+(r.height-h)*.5f,d=20f*S,run=r.width-d;f=RmMath.Ok(f)?Mathf.Clamp01(f):0f;if(RmMath.Ok(mark))Flat(new Rect(r.x+d*.5f+run*Mathf.Clamp01(mark)-S,y-4f*S,2f*S,h+8f*S),A(Ui.Dim,.8f));Three(UiPiece.Track,new Rect(r.x,y,r.width,h),0f,0f,194f,34f,194f,34f,17f,Color.white);float g=4f*S,x=r.x+7f*S,w=d*.5f+run*f-7f*S;if(w>1f){Flat(new Rect(x,y+(h-g)*.5f-S,w,g+2f*S),A(Tone,.3f));Flat(new Rect(x,y+(h-g)*.5f,w,g),A(Color.Lerp(Tone,Color.white,.12f*hot),1f));}
   Put(UiPiece.Handle,new Rect(r.x+run*f,r.y+(r.height-d)*.5f,d,d),All,Color.Lerp(new Color(.86f,.88f,.92f),Color.white,hot));}
  // A knob with the light round it, from -135 to 135 degrees.
  public static void Knob(Vector2 mid,float d,float f,float S){f=RmMath.Ok(f)?Mathf.Clamp01(f):0f;float r=d*.5f;Put(UiPiece.Knob,new Rect(mid.x-r,mid.y-r,d,d),All,Color.white);Ring(mid,r,1f,A(Tone,.14f));Ring(mid,r,f,Tone);float a=(-135f+270f*f)*Mathf.Deg2Rad,sn=Mathf.Sin(a),cs=Mathf.Cos(a);for(int i=0;i<5;i++){float q=r*(.3f+.065f*i),w=Mathf.Max(2f,3.4f*S);Put(UiPiece.Handle,new Rect(mid.x+sn*q-w*.5f,mid.y-cs*q-w*.5f,w,w),All,i>=3?Tone:new Color(.12f,.13f,.16f,1f));}}
  static void Ring(Vector2 m,float r,float f,Color c){int k=Mathf.RoundToInt(f*48f)-1;if(k<0)return;Put(UiPiece.KnobLight,new Rect(m.x-r,m.y-r,2f*r,2f*r),new Rect((k&7)/8f,1f-((k>>3)+1)/6f,.125f,1f/6f),c);}
  // Light under a card.
  public static void Under(Rect r,float on,float S){if(on>.01f)Put(UiPiece.CardLight,new Rect(r.x+r.width*.07f,r.yMax-1f,r.width*.8f,13f*S),All,A(Tone,on));}
  // One of the eight drawings for an icon of the kit (-1: it has none).
  public static int IconOf(Ic i){switch(i){case Ic.Flag:return 0;case Ic.Road:return 1;case Ic.Stadium:return 2;case Ic.Wheel:return 3;case Ic.Siren:return 4;case Ic.Trophy:return 5;case Ic.People:return 6;case Ic.Gear:return 7;}return -1;}
  public static bool Icon(Rect r,Ic i,Color c){int k=IconOf(i);if(k<0)return false;float d=Mathf.Min(r.width,r.height);if(d<15f)return false;d=Mathf.Round(d*1.12f);Put(UiPiece.Icons,new Rect(Mathf.Round(r.x+(r.width-d)*.5f),Mathf.Round(r.y+(r.height-d)*.5f),d,d),new Rect(k/8f,0f,.125f,1f),c);return true;}

  // How far to the left a window still is, since it was opened (s): it slides in.
  public static float Slide(float since,bool calm){float t=1f-Mathf.Clamp01(since/.24f);return calm||!RmMath.Ok(since)?0f:-44f*t*t*t;}
  // A live race's sign beats, 0-1.
  public static float Beat(float t,bool calm){return calm||!RmMath.Ok(t)?1f:.55f+.45f*Mathf.Sin(t*5.2f);}
  // How a rival is known to drive (RmStyle), as on the instruments.
  public static void Style(Rect r,int k,Color c){if(k<0||k>6)return;Put(UiPiece.Styles,r,new Rect(k/8f,0f,.125f,1f),c);}
  // The frame of a picture on a driver's card: its place in the section's color.
  public static void Portrait(Rect r,float S){Ui.Fill(r,8f*S,new Color(.015f,.018f,.026f,.85f));Flat(new Rect(r.x,r.y+8f*S,3f*S,r.height-16f*S),Tone);}

  // (tests: the card's picture from outside)
  public static void CardFrom(Color32[] px,int w,int h){card=px;cardW=w;cardH=h;}
  // ---- the card ---- for a GUIStyle: its metal rim from the picture at the size wanted, a dark see-through middle. l, r, v: the borders in points of the screen
  public static Color[] CardPlate(float S,out int w,out int h,out int l,out int r,out int v){float k=.235f*S*2f;l=Math.Max(4,Mathf.CeilToInt(10f*S));r=Math.Max(8,Mathf.CeilToInt(26f*S));v=Math.Max(8,Mathf.CeilToInt(27f*S));w=l+r+4;h=2*v+4;Color[] o=new Color[w*h];const int F=4;
   for(int y=0;y<h;y++)for(int x=0;x<w;x++){float R=0f,G=0f,B=0f,A=0f;for(int j=0;j<F;j++)for(int i=0;i<F;i++){float dx=x+(i+.5f)/F,dy=y+(j+.5f)/F,sx=x<l+2?Mathf.Min(dx,l)/k:cardW-Mathf.Min(w-dx,r)/k,sy=y<v+2?Mathf.Min(dy,v)/k:cardH-Mathf.Min(h-dy,v)/k;int px=Mathf.Clamp((int)sx,0,cardW-1),py=Mathf.Clamp((int)sy,0,cardH-1);Color32 c=card!=null?card[py*cardW+px]:new Color32(90,95,105,255);float a=c.a/255f,lum=(c.r+c.g+c.b)/765f;if(lum<.2f){a*=.86f;c=new Color32(17,19,23,255);}R+=c.r*a;G+=c.g*a;B+=c.b*a;A+=a;}
     o[y*w+x]=A>0f?new Color(R/A/255f,G/A/255f,B/A/255f,A/(F*F)):new Color(0f,0f,0f,0f);}return o;}
 }
}
