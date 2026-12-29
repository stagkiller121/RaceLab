using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;
namespace CitiesStreetRacing {
 public enum Ic {None,Home,Road,Flag,Siren,Trophy,People,Stadium,Wheel,Gear,Help,Play,Stop,Eye,Camera,Pin,Route,Plus,Minus,Trash,Pencil,Flip,Refresh,Search,Close,Left,Right,Up,Down,Check,Warn,Info,Bolt,Heart,Tyre,Gauge,Paint,Car,Star,Clock,Cash,Lock,Chart,Mind,Garage,PopOut,Live}
 // The mod's shapes as numbers (no engine calls: VerifyStreet can draw them): rounded plates for 9-sliced backgrounds,
 // soft shadows, and the icons - small stroke drawings on a 24 x 24 grid, y down, drawn at the exact pixel size wanted.
 //  l x y ..: open line   p x y ..: closed line   f x y ..: filled   o x y r: ring   d x y r: disc   a x y r from to: arc
 //  (degrees, clockwise from the right)   b x y w h r: box line   c x y w h r: box filled   s x y R r n: star;  - before one: cut out
 public static class UiArt {
  public static readonly string[] Paths={"",
   /*Home*/"p 4 11 12 4 20 11 20 20 4 20;l 10 20 10 14 14 14 14 20",/*Road*/"l 8 3 4 21;l 16 3 20 21;l 12 3.5 12 6.5;l 12 10.5 12 13.5;l 12 17.5 12 20.5",
   /*Flag*/"l 5 3 5 21;b 5 4 14 10 0;c 5 4 4.7 5 0;c 14.3 4 4.7 5 0;c 9.7 9 4.6 5 0",/*Siren*/"a 12 13 5 180 360;l 7 13 7 17;l 17 13 17 17;c 4 16.6 16 3.6 1;l 12 2.6 12 5;l 4.4 6 6.2 7.6;l 19.6 6 17.8 7.6",
   /*Trophy*/"f 7 3.5 17 3.5 16.4 10 14.5 13 12 14.2 9.5 13 7.6 10;a 6.6 7 2.9 90 270;a 17.4 7 2.9 -90 90;l 12 13 12 18;c 7.5 17.8 9 2.8 1",/*People*/"o 9 8 3.3;a 9 20 6.3 180 360;a 15.6 8 3.3 -105 80;a 15.2 20 6.3 285 360",
   /*Stadium*/"b 2.5 5.5 19 13 6.4;b 7.4 10 9.2 4 2;l 12 14.5 12 18.5",/*Wheel*/"o 12 12 9;d 12 12 2.6;l 12 14 12 21;l 9.8 11.4 3.3 9.6;l 14.2 11.4 20.7 9.6",
   /*Gear*/"o 12 12 6;o 12 12 2;l 12 5.5 12 2.8;l 12 18.5 12 21.2;l 5.5 12 2.8 12;l 18.5 12 21.2 12;l 7.4 7.4 5.5 5.5;l 16.6 7.4 18.5 5.5;l 7.4 16.6 5.5 18.5;l 16.6 16.6 18.5 18.5",
   /*Help*/"o 12 12 9;a 12 9.7 2.7 180 400;l 14 11.5 12 13.2 12 14;d 12 17 1.3",/*Play*/"f 7.5 4.5 19.5 12 7.5 19.5",/*Stop*/"c 6 6 12 12 2",
   /*Eye*/"a 12 18 10.8 214 326;a 12 6 10.8 34 146;d 12 12 3",/*Camera*/"b 3 7.5 18 12 2;o 12 13.4 3.3;l 8 7.5 9.5 4.8 14.5 4.8 16 7.5",/*Pin*/"a 12 9.5 6 155 385;l 6.5 12 12 21 17.5 12;d 12 9.5 2.2",
   /*Route*/"d 5.5 18.5 2.6;o 18.5 5.5 2.4;l 8 18.5 15.5 18.5 15.5 12 8.5 12 8.5 5.5 16 5.5",/*Plus*/"l 12 5 12 19;l 5 12 19 12",/*Minus*/"l 5 12 19 12",
   /*Trash*/"l 4 7 20 7;l 6 7 7 20.5 17 20.5 18 7;l 9.3 7 9.3 3.8 14.7 3.8 14.7 7;l 10.2 11 10.2 16.5;l 13.8 11 13.8 16.5",/*Pencil*/"p 4 20 5 15.5 16 4.5 19.5 8 8.5 19;l 13.5 7 17 10.5",
   /*Flip*/"l 4 7.5 19.5 7.5;l 15.5 3.8 19.5 7.5 15.5 11.2;l 20 16.5 4.5 16.5;l 8.5 12.8 4.5 16.5 8.5 20.2",/*Refresh*/"a 12 12 7.6 -35 250;f 21.6 11 14.6 9.4 20 4.6",/*Search*/"o 10.5 10.5 6.4;l 15.3 15.3 20.5 20.5",
   /*Close*/"l 6 6 18 18;l 18 6 6 18",/*Left*/"l 15 5 8 12 15 19",/*Right*/"l 9 5 16 12 9 19",/*Up*/"l 5 15 12 8 19 15",/*Down*/"l 5 9 12 16 19 9",/*Check*/"l 4.8 12.5 10 17.6 19.5 6.8",
   /*Warn*/"p 12 4 21 20 3 20;l 12 10 12 14.2;d 12 17 1.2",/*Info*/"o 12 12 9;l 12 11.2 12 16.8;d 12 7.6 1.3",/*Bolt*/"f 14 2 4.8 13.6 11 13.6 9.4 22 19.2 9.6 13 9.6",
   /*Heart*/"d 8 9 4.5;d 16 9 4.5;f 4 11.2 8 9 12 7.6 16 9 20 11.2 12 20.5",/*Tyre*/"o 12 12 8.8;o 12 12 7.6;o 12 12 3.4;l 12 4 12 9;l 12 15 12 20;l 4 12 9 12;l 15 12 20 12",
   /*Gauge*/"a 12 14 9 165 375;l 12 14 16.4 8.4;d 12 14 2;l 6 10.4 7 11;l 12 7.4 12 8.2",/*Paint*/"f 12 2.4 6.9 11 17.1 11;d 12 14.4 6.1;-a 12 14.4 3.4 100 180",
   /*Car*/"c 2.2 10.6 19.6 6 2;p 6 11 8.2 6.6 15.6 6.6 18 11;-d 7 16.6 3.2;-d 17 16.6 3.2;d 7 16.6 2.2;d 17 16.6 2.2",/*Star*/"s 12 12.6 9.8 4.2 5",
   /*Clock*/"o 12 12 9;l 12 6.5 12 12 16 14.4",/*Cash*/"b 2.5 6 19 12 2;o 12 12 2.6;d 6.2 12 1.1;d 17.8 12 1.1",/*Lock*/"c 5 10.5 14 10 2;a 12 8 4 180 360;l 8 8 8 11;l 16 8 16 11;-d 12 15.4 1.6",
   /*Chart*/"c 4 13 4 7.5 1;c 10 8 4 12.5 1;c 16 3.5 4 17 1",/*Mind*/"b 6 6 12 12 2;c 9.5 9.5 5 5 1;l 9 6 9 3;l 15 6 15 3;l 9 21 9 18;l 15 21 15 18;l 3 9 6 9;l 3 15 6 15;l 18 9 21 9;l 18 15 21 15",
   /*Garage*/"p 3 9.5 12 4 21 9.5 21 20.5 3 20.5;l 7 20.5 7 12.5 17 12.5 17 20.5;l 7 16.5 17 16.5",/*PopOut*/"l 11 5.5 5 5.5 5 19 18.5 19 18.5 13;l 14 4 20 4 20 10;l 20 4 11.5 12.5",/*Live*/"d 12 12 3;a 12 12 7 -50 50;a 12 12 7 130 230;a 12 12 10.6 -45 45;a 12 12 10.6 135 225"};
  // Distance outside a rounded box of w x h with corners r (minus inside).
  public static float Box(float x,float y,float w,float h,float r){float qx=Math.Abs(x-w*.5f)-(w*.5f-r),qy=Math.Abs(y-h*.5f)-(h*.5f-r),ox=Math.Max(qx,0f),oy=Math.Max(qy,0f);return (float)Math.Sqrt(ox*ox+oy*oy)+Math.Min(Math.Max(qx,qy),0f)-r;}
  static float Clamp(float v){return v<0f?0f:v>1f?1f:v;}
  // A plate n x n for 9-slicing: corners r, shaded from top to bottom, an edge line of `line` px (rows bottom up, as textures are).
  public static Color[] Plate(int n,float r,Color top,Color bottom,Color edge,float line){Color[] px=new Color[n*n];for(int y=0;y<n;y++)for(int x=0;x<n;x++){float d=Box(x+.5f,y+.5f,n,n,r),a=Clamp(.5f-d);Color c=Color.Lerp(bottom,top,n<2?1f:y/(n-1f));
    if(edge.a>0f&&line>0f){float e=Clamp(d+line+.5f)*edge.a;float ca=c.a;c=Color.Lerp(c,new Color(edge.r,edge.g,edge.b,1f),e);c.a=Math.Max(ca,e);}c.a*=a;px[y*n+x]=c;}return px;}
  // The same with its corners cut off instead of rounded (v31): c, how much of each.
  public static Color[] Cut(int n,float c,Color top,Color bottom,Color edge,float line){Color[] px=new Color[n*n];float half=n*.5f;for(int y=0;y<n;y++)for(int x=0;x<n;x++){float ax=Math.Abs(x+.5f-half),ay=Math.Abs(y+.5f-half),d=Math.Max(Math.Max(ax,ay)-half,(ax+ay-(2f*half-c))*.7071f),a=Clamp(.5f-d);Color q=Color.Lerp(bottom,top,n<2?1f:y/(n-1f));
    if(edge.a>0f&&line>0f){float e=Clamp(d+line+.5f)*edge.a;float ca=q.a;q=Color.Lerp(q,new Color(edge.r,edge.g,edge.b,1f),e);q.a=Math.Max(ca,e);}q.a*=a;px[y*n+x]=q;}return px;}
  // The soft shadow round a box: n px, the box inset by `soft`.
  // v34: the same with nothing where the window itself lies (moved: how far the shadow lies below it): the game may draw it over the window, and everything in it was half as bright.
  public static Color[] Ring(Color[] px,int n,int soft,int moved){for(int y=soft+moved;y<n-soft+moved&&y<n;y++)for(int x=soft;x<n-soft;x++)px[y*n+x].a=0f;return px;} // (rows from below)
  public static Color[] Shadow(int n,float r,float soft,float most){Color[] px=new Color[n*n];for(int y=0;y<n;y++)for(int x=0;x<n;x++){float d=Box(x+.5f-soft,y+.5f-soft,n-2f*soft,n-2f*soft,r),k=Clamp(1f-d/soft);px[y*n+x]=new Color(0f,0f,0f,most*k*k);}return px;}
  // An icon, white with its cover in alpha, px x px (rows bottom up).
  public static Color[] Icon(int which,int px,float stroke=1.15f){float[] a=new float[px*px];float k=px/24f;stroke=Math.Max(stroke,.62f/k); /* never thinner than a pixel and a quarter */
   foreach(string part in Paths[which].Split(new[]{';'},StringSplitOptions.RemoveEmptyEntries)){bool cut=part[0]=='-';string[] w=(cut?part.Substring(1):part).Split(' ');float[] v=new float[w.Length-1];for(int i=0;i<v.Length;i++)v[i]=float.Parse(w[i+1],NumberStyles.Float,CultureInfo.InvariantCulture);char op=w[0][0];
    if(op=='s'){int n=(int)v[4];float[] q=new float[n*4];for(int i=0;i<n*2;i++){double t=-Math.PI/2+Math.PI*i/n;float rr=i%2==0?v[2]:v[3];q[i*2]=v[0]+rr*(float)Math.Cos(t);q[i*2+1]=v[1]+rr*(float)Math.Sin(t);}v=q;op='f';}
    for(int j=0;j<px;j++)for(int i=0;i<px;i++){float x=(i+.5f)/k,y=(j+.5f)/k,d=Dist(op,v,x,y,stroke),c=Clamp(.5f-d*k);int at=(px-1-j)*px+i;a[at]=cut?Math.Min(a[at],1f-c):Math.Max(a[at],c);}}
   Color[] o=new Color[a.Length];for(int i=0;i<o.Length;i++)o[i]=new Color(1f,1f,1f,a[i]);return o;}
  static float Dist(char op,float[] v,float x,float y,float s){switch(op){
    case 'o':return Math.Abs(Len(x-v[0],y-v[1])-v[2])-s;case 'd':return Len(x-v[0],y-v[1])-v[2];
    case 'b':return Math.Abs(Box(x-v[0],y-v[1],v[2],v[3],v[4]))-s;case 'c':return Box(x-v[0],y-v[1],v[2],v[3],v[4]);
    case 'a':{float t=(float)(Math.Atan2(y-v[1],x-v[0])*180/Math.PI);while(t<v[3])t+=360f;while(t-360f>=v[3])t-=360f;if(t<=v[4])return Math.Abs(Len(x-v[0],y-v[1])-v[2])-s;return Math.Min(End(v,v[3],x,y),End(v,v[4],x,y))-s;}
    default:{int n=v.Length/2;float best=1e9f;bool inside=false;for(int i=0;i<n;i++){int m=(i+1)%n;if(m==0&&op=='l')break;float ax=v[i*2],ay=v[i*2+1],bx=v[m*2],by=v[m*2+1];best=Math.Min(best,Seg(x,y,ax,ay,bx,by));if(ay>y!=by>y&&x<(bx-ax)*(y-ay)/(by-ay)+ax)inside=!inside;}
     return op=='f'?(inside?-best:best):best-s;}}}
  static float End(float[] v,float deg,float x,float y){double t=deg*Math.PI/180;return Len(x-v[0]-v[2]*(float)Math.Cos(t),y-v[1]-v[2]*(float)Math.Sin(t));}
  static float Len(float x,float y){return (float)Math.Sqrt(x*x+y*y);}
  static float Seg(float px,float py,float ax,float ay,float bx,float by){float vx=bx-ax,vy=by-ay,q=vx*vx+vy*vy,t=q<=0f?0f:Clamp(((px-ax)*vx+(py-ay)*vy)/q);return Len(px-ax-vx*t,py-ay-vy*t);}
  // The first sentence of a long description, for the line under a setting; `more` says the rest is in the tooltip.
  public static string Short(string t,int most,out bool more){more=false;if(t==null||t.Length<=most)return t;more=true;int at=-1;for(int i=20;i<Math.Min(t.Length-1,most);i++){char c=t[i];if((c=='.'||c==';'||c==':')&&t[i+1]==' '&&!char.IsDigit(t[i-1]))at=i;if(at>0&&c=='.')break;}
   if(at>0)return t.Substring(0,at)+(t[at]=='.'?".":"");int sp=t.LastIndexOf(' ',most-1);return t.Substring(0,sp>20?sp:most-1).TrimEnd(',',' ','-','(')+"...";}
  // Dark or white text on a colour.
  public static bool DarkText(Color c){return .299f*c.r+.587f*c.g+.114f*c.b>.58f;}
 }
}
