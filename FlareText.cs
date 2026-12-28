using System;
using System.Collections.Generic;
using UnityEngine;
namespace CitiesStreetRacing {
 // Words as a shape: letters of straight strokes, no font of the engine. (The picture of an engine's font is made anew now and then, and every letter
 // in a mesh made from it would be the wrong one from then on: FontQuiet.cs.) Plain numbers, no engine calls: VerifyV22Marks.cs reads them.
 public static class FlareText {
  public const float High=6f,Step=5.7f,Thick=.92f; // a letter is 4 wide and 6 high; from one to the next; how thick a stroke is
  // From space to Z: strokes with spaces between them, each a row of corners (x 0-4, y 0-6 from the foot).
  static readonly string[] Of={"","2622 2120","1614 3634","1610 3630 0444 0242","453616050413334241301001 2620","0046 0605 4140","40142526151403020110203142","2624","36252130","16252110","2521 0541 0145","2521 0343","2110","0343","2120","0046","100105163645413010","152620 1030","051636454400 0040","05163645443313 3342413010 1001","30360242","460603334241301001","4536160501103041423303","064610","130405163645443313020110304142 4233","0110304145361605041343","2524 2221","2524 2110","450341","0444 0242","054301","05163645443322 2120","","0004264440 0343","00063645443303 3342413000","4536160501103041","00062644422000","46060040 0333","460600 0333","453616050110304143 4323","0006 4640 0343","1636 2620 1030","4641301001","0006 4602 1340","060040","0006234640","00064046","100105163645413010","00063645443303","100105163645413010 2240","00063645443303 2340","453616050413334241301001","0646 2620","060110304146","062046","0610233046","0046 0640","062346 2320","06460040"};
  // Letters with accents are written without; one we have no strokes for is left out (known: how many of them we have).
  const string From="\u00c0\u00c1\u00c2\u00c3\u00c4\u00c5\u00c7\u00c8\u00c9\u00ca\u00cb\u00cc\u00cd\u00ce\u00cf\u00d1\u00d2\u00d3\u00d4\u00d5\u00d6\u00d8\u00d9\u00da\u00db\u00dc\u00dd\u0104\u0106\u0118\u0141\u0143\u015a\u0179\u017b\u010c\u0158\u0160\u017d\u011a\u016e",To="AAAAAACEEEEIIIINOOOOOOUUUUYACELNSZZCRSZEU";
  static char Plain(char c){if(c>='a'&&c<='z')return (char)(c-32);if(c<128)return c;c=char.ToUpperInvariant(c);int i=From.IndexOf(c);return i<0?c:To[i];}
  static bool Known(char c){return c>=32&&c<=90&&(c==' '||Of[c-32].Length>0);}
  // Whether nearly all of it can be written (a street with a Greek or Chinese name can't: the card says something else then).
  public static bool Can(string s){if(string.IsNullOrEmpty(s))return false;int ok=0,n=0;for(int i=0;i<s.Length;i++){if(s[i]==' ')continue;n++;if(Known(Plain(s[i])))ok++;}return n>0&&ok*10>=n*9;}
  static int Count(string s){int n=0;for(int i=0;i<s.Length;i++)if(Known(Plain(s[i])))n++;return n;}
  public static float Width(string s,float h){int n=s==null?0:Count(s);return n==0?0f:(n*Step-1.7f)*h/High;}
  // Written into the lists, its middle at x, its foot at y, h high, no wider than `most` (then all of it is smaller). Returns how high it came out.
  public static float Write(List<Vector3> v,List<Color> c,List<int> t,string s,float x,float y,float h,float most,float z,Color ink){
   if(string.IsNullOrEmpty(s)||!(h>0f))return 0f;float w=Width(s,h);if(w<=0f)return 0f;if(w>most){h*=most/w;w=most;}float k=h/High,at=x-w*.5f;
   for(int i=0;i<s.Length;i++){char ch=Plain(s[i]);if(!Known(ch))continue;string g=Of[ch-32];for(int p=0;p+1<g.Length;){if(g[p]==' '){p++;continue;}
     while(p+3<g.Length&&g[p+2]!=' '){Stroke(v,c,t,at+(g[p]-48)*k,y+(g[p+1]-48)*k,at+(g[p+2]-48)*k,y+(g[p+3]-48)*k,Thick*.5f*k,z,ink);p+=2;}p+=2;}
    at+=Step*k;}
   return h;}
  static void Stroke(List<Vector3> v,List<Color> c,List<int> t,float x0,float y0,float x1,float y1,float w,float z,Color ink){float dx=x1-x0,dy=y1-y0,m=Mathf.Sqrt(dx*dx+dy*dy);if(m<1e-5f)return;dx*=w/m;dy*=w/m;x0-=dx*.8f;y0-=dy*.8f;x1+=dx*.8f;y1+=dy*.8f;
   Quad(v,c,t,x0-dy,y0+dx,x1-dy,y1+dx,x1+dy,y1-dx,x0+dy,y0-dx,z,ink);}
  internal static void Quad(List<Vector3> v,List<Color> c,List<int> t,float ax,float ay,float bx,float by,float cx,float cy,float dx,float dy,float z,Color ink){int n=v.Count;v.Add(new Vector3(ax,ay,z));v.Add(new Vector3(bx,by,z));v.Add(new Vector3(cx,cy,z));v.Add(new Vector3(dx,dy,z));for(int i=0;i<4;i++)c.Add(ink);t.Add(n);t.Add(n+1);t.Add(n+2);t.Add(n);t.Add(n+2);t.Add(n+3);}
 }
 // The details of a race on a card over its flare: a dark plate with a rim in the race's colour, the name, what it is, how long and against whom, what is at stake.
 public sealed class FlareCard {
  public const float Wide=5.4f,Pad=.3f,Between=.24f; // metres
  public static readonly float[] Size={.62f,.4f,.4f,.36f};
  static float Tall(string s,int row){float h=Size[Mathf.Min(row,3)],w=FlareText.Width(s,h);return w>Wide-Pad*2f?h*(Wide-Pad*2f)/w:h;}
  // Into the lists (emptied first): x right, y up from the card's lowest point, seen from -z. Returns how high it is. In the game it is made over several frames: Plate, then a row a frame.
  public static float Make(List<Vector3> v,List<Color> c,List<int> t,string[] rows,int n,Color rim){float top=Plate(v,c,t,rows,n,rim),y=top-Pad;if(top<=0f)return 0f;for(int i=0;i<n;i++)y=Row(v,c,t,rows,i,y,rim);return top;}
  // The dark plate, its rim and the point that shows the flare. Returns its upper edge (0: nothing to say).
  public static float Plate(List<Vector3> v,List<Color> c,List<int> t,string[] rows,int n,Color rim){v.Clear();c.Clear();t.Clear();float h=Pad*2f;int lines=0;for(int i=0;i<n;i++)if(!string.IsNullOrEmpty(rows[i]))h+=Tall(rows[i],i)+(lines++>0?Between:0f);if(lines==0)return 0f;
   float w=Wide*.5f,foot=.45f,top=foot+h;Color dark=new Color(.02f,.025f,.035f,.72f),edge=rim;edge.a=.95f;
   FlareText.Quad(v,c,t,-w,foot,-w,top,w,top,w,foot,0f,dark);{int b=v.Count;v.Add(new Vector3(-.3f,foot,0f));v.Add(new Vector3(.3f,foot,0f));v.Add(new Vector3(0f,0f,0f));for(int i=0;i<3;i++)c.Add(edge);t.Add(b);t.Add(b+1);t.Add(b+2);}
   const float r=.055f;FlareText.Quad(v,c,t,-w,top-r,-w,top+r,w,top+r,w,top-r,0f,edge);FlareText.Quad(v,c,t,-w,foot-r,-w,foot+r,w,foot+r,w,foot-r,0f,edge);FlareText.Quad(v,c,t,-w-r,foot-r,-w-r,top+r,-w+r,top+r,-w+r,foot-r,0f,edge);FlareText.Quad(v,c,t,w-r,foot-r,w-r,top+r,w+r,top+r,w+r,foot-r,0f,edge);return top;}
  // One row under y (first: top-Pad). Returns where the next one starts.
  public static float Row(List<Vector3> v,List<Color> c,List<int> t,string[] rows,int i,float y,Color rim){if(string.IsNullOrEmpty(rows[i]))return y;float s=Tall(rows[i],i);y-=s;FlareText.Write(v,c,t,rows[i],0f,y,s,Wide-Pad*2f,0f,i==0?Color.white:i==1?Color.Lerp(rim,Color.white,.35f):i==2?new Color(.9f,.93f,.97f,1f):new Color(1f,.84f,.35f,1f));return y-Between;}
  // How it is turned t seconds on (radians, its back away from whoever looks: `to` is the way from the eye to the card). It goes round slowly, lingers while it can be
  // read, and whoever is behind it is shown the front as well: at the moment it is seen edge on the two change over, which nobody sees.
  public static float Turn(float t,float to){float a=t*.5f-to;float s=Mathf.Sin(2f*a);a-=.3f*s;a=Mathf.Repeat(a+Mathf.PI*.5f,Mathf.PI)-Mathf.PI*.5f;return to+a;}
  // How much of it is there, and how big it is drawn, this far off.
  public static float Shown(float far){return !(far<70f)?0f:Mathf.Clamp01((70f-far)/18f)*Mathf.Clamp01((far-2.5f)/3f);}
  public static float Scale(float far){return Mathf.Clamp(far/26f,.8f,1.9f);}
 }
}
