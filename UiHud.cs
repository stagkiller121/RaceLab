using System;
using System.Collections.Generic;
using UnityEngine;
namespace CitiesStreetRacing {
 // What is drawn over the city (no layout; call it in Repaint only): the same shapes and font as the windows, sized for
 // the screen (K: 1 on 1080 lines) and the player's text size.
 public static class Hud {
  static readonly Dictionary<int,GUIStyle> styles=new Dictionary<int,GUIStyle>();static readonly GUIContent text=new GUIContent();
  static float k=1f;static int kAt=-1; // (worked out once a frame)
  public static float K{get{int f=Time.frameCount;if(f!=kAt){kAt=f;Ui.LoadTextScale();k=Ui.Auto*Mathf.Clamp(Ui.TextScale,.8f,1.3f);}return k;}}
  // (Ui.Free: the city is left)
  internal static void Forget(){styles.Clear();kAt=-1;UiMap.FreeAll();}
  static bool Painting{get{Event e=Event.current;return e!=null&&e.type==EventType.Repaint;}}
  public static GUIStyle Style(float size,TextAnchor a,bool lean=false){return Made(size,a,lean,false);}
  static GUIStyle Made(float size,TextAnchor a,bool lean,bool wrap){int px=Mathf.Max(9,Mathf.RoundToInt(size*K)),key=px<<6|(int)a<<2|(wrap?2:0)|(lean?1:0);GUIStyle s;if(!styles.TryGetValue(key,out s)){s=new GUIStyle(){fontSize=px,fontStyle=lean?FontStyle.BoldAndItalic:FontStyle.Bold,alignment=a,wordWrap=wrap,clipping=TextClipping.Overflow};Font f=Ui.Face;s.font=f!=null?f:GUI.skin.font;s.normal.textColor=Color.white;styles[key]=s;}return s;}
  public static float Wide(string t,float size){text.text=t??"";return Style(size,TextAnchor.MiddleLeft).CalcSize(text).x;}
  public static void Text(Rect r,string t,float size,Color c,TextAnchor a=TextAnchor.MiddleLeft,bool lean=false){Put(r,t,size,c,Style(size,a,lean));}
  static void Put(Rect r,string t,float size,Color c,GUIStyle s){if(string.IsNullOrEmpty(t)||!Painting)return;text.text=t;Color o=GUI.color;float d=Mathf.Max(1f,size*K*.05f);GUI.color=new Color(0f,0f,0f,.7f*c.a*o.a);GUI.Label(new Rect(r.x+d,r.y+d,r.width,r.height),text,s);GUI.color=new Color(c.r,c.g,c.b,c.a*o.a);GUI.Label(r,text,s);GUI.color=o;}
  // Words over as many lines as they need at this width; how high that is.
  public static void Block(Rect r,string t,float size,Color c){Put(r,t,size,c,Made(size,TextAnchor.MiddleLeft,false,true));}
  public static float High(string t,float size,float w){text.text=t??"";return Made(size,TextAnchor.MiddleLeft,false,true).CalcHeight(text,Mathf.Max(1f,w));}
  // A name cut to the room there is (for words worked out now and then, not every frame).
  public static string Fit(string t,float size,float w){if(string.IsNullOrEmpty(t))return "";if(Wide(t,size)<=w)return t;int lo=0,hi=t.Length;while(hi-lo>1){int m=(lo+hi)/2;if(Wide(t.Substring(0,m)+"...",size)<=w)lo=m;else hi=m;}return t.Substring(0,lo).TrimEnd()+"...";}
  public static void Panel(Rect r,Color edge,float alpha=.86f){Ui.Fill(r,10f*K,new Color(.05f,.062f,.082f,alpha));if(edge.a>0f)Ui.Fill(new Rect(r.x+5f*K,r.y+9f*K,Mathf.Max(2f,3f*K),r.height-18f*K),1.5f*K,edge);}
  public static void Bar(Rect r,float f,Color c){Ui.Fill(r,r.height*.5f,new Color(1f,1f,1f,.14f));if(f>.005f)Ui.Fill(new Rect(r.x,r.y,Mathf.Max(r.height,r.width*Mathf.Clamp01(f)),r.height),r.height*.5f,c);}
  // A small pill with words in it; returns its width (0 for nothing to say).
  public static float Chip(float x,float y,string t,Color c){if(string.IsNullOrEmpty(t))return 0f;float h=18f*K,w=Wide(t,11.5f)+14f*K;Ui.Fill(new Rect(x,y,w,h),h*.5f,c);if(Painting){GUIStyle s=Style(11.5f,TextAnchor.MiddleCenter);text.text=t;Color o=GUI.color;Color ink=UiArt.DarkText(c)?Ui.Sunk:Color.white;GUI.color=new Color(ink.r,ink.g,ink.b,o.a);GUI.Label(new Rect(x,y,w,h),text,s);GUI.color=o;}return w+6f*K;}
  // A tag over something in the city: a dark pill with an icon and a short pointer; `at` is the pointer's tip (screen, y
  // down). One that would lie on another goes on top of it (without its pointer); no room there either: left out.
  public static void Tag(Vector2 at,Ic icon,string t,Color c,float alpha=1f){if(alpha<.02f||string.IsNullOrEmpty(t)||!Painting)return;float h=24f*K,iw=icon==Ic.None?0f:20f*K,w=Wide(t,13f)+iw+20f*K;Rect r=new Rect(Mathf.Round(at.x-w*.5f),Mathf.Round(at.y-h-9f*K),w,h);float y=r.y;if(!Room(ref r))return;
   Color o=GUI.color;GUI.color=new Color(1f,1f,1f,alpha*o.a);if(r.y==y)Ui.Fill(new Rect(at.x-1f,r.yMax-1f,2f,9f*K),1f,c);Ui.Fill(r,h*.5f,new Color(.05f,.062f,.082f,.88f));if(iw>0f)Ui.Icon(new Rect(r.x+9f*K,r.y+(h-15f*K)*.5f,15f*K,15f*K),icon,c);Text(new Rect(r.x+10f*K+iw,r.y,w,h),t,13f,c);GUI.color=o;}
  // The places taken this frame by what floats over the city, and the panels it keeps off (Keep: slot 0 the race's own, 1 the ticker, 2 the map, 3 the chase strip).
  static readonly HudRoom room=new HudRoom();static int roomAt=-1;static readonly Rect[] kept=new Rect[4];static readonly int[] keptAt={-9,-9,-9,-9};
  public static void Keep(int slot,Rect r){kept[slot&3]=r;keptAt[slot&3]=Time.frameCount;}
  // A free place for r at or a little above where it is; false: none, or it is off the screen.
  public static bool Room(ref Rect r){if(!(r.xMax>0f&&r.x<Screen.width&&r.yMax>0f&&r.y<Screen.height))return false;int f=Time.frameCount;if(f!=roomAt){roomAt=f;room.Clear();for(int i=0;i<kept.Length;i++){int d=f-keptAt[i];if(d>=0&&d<=1)room.Block(kept[i]);}}return room.Take(ref r,2f*K);}
  // Where a point of the city is on the screen (y down); false behind the camera, off the screen or further than `far`. It fades over the last third.
  public static bool Spot(Camera cam,Vector3 p,float far,out Vector2 at,out float alpha){Vector3 s=cam.WorldToScreenPoint(p);at=new Vector2(s.x,Screen.height-s.y);alpha=Mathf.Clamp01((far-s.z)/(far*.33f));return s.z>0f&&s.z<far&&s.x>-200f&&s.x<Screen.width+200f&&s.y>-60f&&s.y<Screen.height+60f;}
  // Everything drawn after it is `s` times as big about a point; it returns what GUI.matrix must be given back afterwards.
  // (For things that pop: a new letter size every frame would fill the font's texture.)
  public static Matrix4x4 Grow(Vector2 at,float s){Matrix4x4 m=GUI.matrix;if(s>.05f&&s<8f)GUIUtility.ScaleAroundPivot(new Vector2(s,s),at);return m;}
  // Numbers as words, kept: nothing new from frame to frame.
  static readonly string[] nums=new string[1000],metres=new string[200];
  public static string Num(int n){return n<0||n>=nums.Length?n.ToString():nums[n]??(nums[n]=n.ToString());}
  public static string Num(float v){return Num(v>-1e6f&&v<1e6f?(int)Math.Round(v):0);}
  public static string Metres(float m){int n=m>0f?m<1e6f?(int)(m*.1f+.5f):metres.Length:0;return n>=metres.Length?"far":metres[n]??(metres[n]=n*10+" m");} // (to the nearest ten)
 }
 // Which places on the screen are taken: a label finds the first free one, going up. Plain numbers (VerifyOverlay).
 public sealed class HudRoom {
  readonly Rect[] at=new Rect[64];int n;
  public void Clear(){n=0;}
  public void Block(Rect r){if(n<at.Length&&r.width>0f&&r.height>0f)at[n++]=r;}
  // (never more than three and a half of its own heights from where it belongs)
  public bool Take(ref Rect r,float gap){float from=r.y;for(int t=0;t<8;t++){int hit=-1;for(int i=0;i<n;i++)if(at[i].Overlaps(r)){hit=i;break;}if(hit<0){Block(r);return true;}float y=at[hit].y-r.height-Mathf.Max(0f,gap);if(!(y<r.y)||from-y>r.height*3.5f)return false;r.y=y;}return false;}
 }

 // A course from above, drawn once into a texture (it was one GUI call per point of the course, every frame); the cars
 // go on top as discs.
 public sealed class UiMap {
  public bool Glow; // v31: a line of light, white, to be tinted when drawn
  Texture2D tex;object key;int tw,th,aw,ah;Vector2 mid;float scale;static readonly List<UiMap> live=new List<UiMap>();
  // source: the published array itself - a new one means a new course. False: nothing to draw. Repaint only.
  public bool Set(object source,Vector2[][] ways,int w,int h,float pad){if(w<16||h<16||ways==null)return false;if(source==key&&tex!=null&&w==aw&&h==ah)return true;aw=w;ah=h;w=w+8&~15;h=h+8&~15; /* (in steps: not a new one for every pixel a window is pulled) */if(source==key&&tex!=null&&w==tw&&h==th)return true;int n=0;Vector2 lo=Vector2.zero,hi=Vector2.zero;foreach(Vector2[] l in ways)foreach(Vector2 p in l){if(n++==0)lo=hi=p;lo=Vector2.Min(lo,p);hi=Vector2.Max(hi,p);}if(n<2)return false;
   tw=w;th=h;mid=(lo+hi)*.5f;scale=Mathf.Min((w-2f*pad)/Mathf.Max(1f,hi.x-lo.x),(h-2f*pad)/Mathf.Max(1f,hi.y-lo.y));if(!(scale>0f))return false;Color[] px=Draw(ways,w,h);
   Free();key=source;tex=new Texture2D(w,h,TextureFormat.RGBA32,false){wrapMode=TextureWrapMode.Clamp,hideFlags=HideFlags.HideAndDontSave};tex.SetPixels(px);tex.Apply(false,true);live.Add(this);return true;}
  Color[] Draw(Vector2[][] ways,int w,int h){float[] near=new float[w*h];for(int i=0;i<near.Length;i++)near[i]=99f;float reach=Glow?13f:5f;
   foreach(Vector2[] l in ways)for(int i=0;i+1<l.Length;i++){Vector2 a=To(l[i]),b=To(l[i+1]),d=b-a;float q=Mathf.Max(1e-4f,d.sqrMagnitude);int x0=Mathf.Max(0,(int)(Mathf.Min(a.x,b.x)-reach)),x1=Mathf.Min(w-1,(int)(Mathf.Max(a.x,b.x)+reach)),y0=Mathf.Max(0,(int)(Mathf.Min(a.y,b.y)-reach)),y1=Mathf.Min(h-1,(int)(Mathf.Max(a.y,b.y)+reach));
    for(int y=y0;y<=y1;y++)for(int x=x0;x<=x1;x++){Vector2 p=new Vector2(x+.5f,y+.5f);float t=Mathf.Clamp01(Vector2.Dot(p-a,d)/q),e=(p-a-d*t).magnitude;if(e<near[y*w+x])near[y*w+x]=e;}}
   Color[] px=new Color[w*h];if(Glow){for(int i=0;i<px.Length;i++){float g=Mathf.Clamp01(1f-near[i]/13f),a=Mathf.Max(Mathf.Clamp01(2.3f-near[i]),.55f*g*g);px[i]=new Color(1f,1f,1f,a);}return px;}for(int i=0;i<px.Length;i++){float road=Mathf.Clamp01(2.2f-near[i]),edge=Mathf.Clamp01(4.2f-near[i])*.6f;px[i]=new Color(.62f*road,.68f*road,.78f*road,Mathf.Max(road,edge));}return px;}
  Vector2 To(Vector2 p){return new Vector2(tw*.5f+(p.x-mid.x)*scale,th*.5f+(p.y-mid.y)*scale);} // rows bottom up, as the city's z
  public void Draw(Rect r){if(tex!=null&&Event.current.type==EventType.Repaint)GUI.DrawTexture(r,tex);}
  public void Draw(Rect r,Color c){if(tex==null)return;Ui.Draw(r,tex,c);}
  public Vector2 At(Rect r,Vector2 p,float inset){Vector2 q=To(p);q=new Vector2(q.x*r.width/Mathf.Max(1,tw),q.y*r.height/Mathf.Max(1,th));return new Vector2(Mathf.Clamp(r.x+q.x,r.x+inset,r.xMax-inset),Mathf.Clamp(r.yMax-q.y,r.y+inset,r.yMax-inset));}
  // Is a point of the city on it at all (At holds it to the edge)?
  public bool Shows(Rect r,Vector2 p){Vector2 q=To(p);return tex!=null&&q.x>=0f&&q.x<=tw&&q.y>=0f&&q.y<=th;}
  // A car on it: a disc with a dark rim.
  public void Dot(Rect r,Vector2 p,float size,Color c){Vector2 q=At(r,p,size);Ui.Fill(new Rect(q.x-size*.5f-1.5f,q.y-size*.5f-1.5f,size+3f,size+3f),size*.5f+1.5f,new Color(0f,0f,0f,.65f));Ui.Fill(new Rect(q.x-size*.5f,q.y-size*.5f,size,size),size*.5f,c);}
  public void Free(){if(tex!=null)UnityEngine.Object.Destroy(tex);tex=null;key=null;live.Remove(this);}
  internal static void FreeAll(){for(int i=live.Count-1;i>=0;i--)if(i<live.Count)live[i].Free();}
 }
}
