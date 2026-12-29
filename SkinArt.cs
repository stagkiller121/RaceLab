using System;
using UnityEngine;
namespace CitiesStreetRacing {
 // What is drawn on a skin: which of its four colours each pixel has (C: base, first, second, third as shares), and a plain
 // picture (Main) for what has colours of its own: the shade of the body, numbers, tinted glass. Any thread.
 public sealed class SkinArt {
  readonly SkinMap m;public readonly Color32[] Main,Mask,Marks; // Mask: ACI (r: see through, g: 255-base, b: 128); Marks: CCC (255 - each of three)
  public SkinArt(SkinMap map,SkinArt old=null){m=map;int n=map.Size*map.Size;bool again=old!=null&&old.Main.Length==n;Main=again?old.Main:new Color32[n];Mask=again?old.Mask:new Color32[n];Marks=again?old.Marks:new Color32[n];if(again)Shine=old.Shine;} // (old: one that is done with, its room is used again)
  // 0..1 with an edge a pixel wide. d: metres inside the shape.
  static float Edge(float d,float px){d=d*px+.5f;return d<0f?0f:d>1f?1f:d;}
  static float Noise(float x,float y,int s){int i=Mathf.FloorToInt(x),j=Mathf.FloorToInt(y);float f=x-i,g=y-j;f=f*f*(3f-2f*f);g=g*g*(3f-2f*g);return Mathf.Lerp(Mathf.Lerp(Dot(i,j,s),Dot(i+1,j,s),f),Mathf.Lerp(Dot(i,j+1,s),Dot(i+1,j+1,s),f),g);}
  // (looked up: half a million pixels ask for it a dozen times each)
  static readonly float[] dots=Dots();static float[] Dots(){float[] t=new float[65536];for(int i=0;i<t.Length;i++){uint h=unchecked((uint)(i*374761393+974711));h=unchecked((h^(h>>13))*1274126177u);h=unchecked((h^(h>>15))*2246822519u);t[i]=((h^(h>>16))&0xffffff)/16777216f;}return t;}
  static float Dot(int i,int j,int s){return dots[((i+s*57)&255)|((j+s*113)&255)<<8];}
  // How much of a design's two colours is at p: x across from the middle, y up from the floor, z along from the middle (m); k the side
  // it is seen from (0 left, 1 right, 2 top, 3 front, 4 rear); s half its width, its height, half its length; tall 0..1 its height there.
  static void Shape(int design,int k,Vector3 p,Vector3 s,float tall,float px,out float a,out float b){a=b=0f;float x=Math.Abs(p.x),f=p.z/s.z,h=tall,y=tall*s.y,e;bool side=k<2,end=k>2;switch(design){
    case 1:if(!side){a=Edge(.09f-Math.Abs(x-.15f),px);b=Edge(.012f-Math.Abs(x-.27f),px);}break; // twin stripes, a thin line outside each
    case 2:if(side){e=(.42f+.16f*f+.05f*Mathf.Sin(f*3.2f)-h)*s.y;a=Edge(e,px);b=Edge(.012f-Math.Abs(e+.03f),px);}break; // a sweep up the side
    case 3:if(side){a=Edge(.035f-Math.Abs(y-s.y*.24f),px);b=Edge(.01f-Math.Abs(y-s.y*.24f-.06f),px);}break; // a line along the sill
    case 4:if(!side){a=Edge(.34f-x,px);b=Edge(.02f-Math.Abs(x-.39f),px);}break; // one wide stripe
    case 5:if(!side){a=Edge(.11f-Math.Abs(p.x-s.x*.33f),px);b=Edge(.018f-Math.Abs(p.x-s.x*.33f+.16f),px);}break; // a stripe to one side
    case 6:if(k!=2||h<.5f){e=(.47f-h)*s.y;a=Edge(e,px);b=k==2?0f:Edge(.011f-Math.Abs(e+.026f),px);}break; // two-tone: the lower half
    case 7:a=Edge((h-.8f)*s.y,px);break; // the roof
    case 8:if(k==2){a=Edge(s.x*.72f-x,px)*Edge(f*s.z-s.z*.42f,px);a=Math.Max(a,Edge((h-.8f)*s.y,px));}else a=Edge((h-.8f)*s.y,px);break; // bonnet and roof
    case 9:if(side){e=p.z+.9f*y;a=Edge(.16f-Math.Abs(e-.1f),px);b=Edge(.05f-Math.Abs(e+.17f),px);b=Math.Max(b,Edge(.025f-Math.Abs(e+.3f),px));}else if(k==2&&h>.72f){e=p.z+.9f*y;a=Edge(.16f-Math.Abs(e-.1f),px);b=Edge(.05f-Math.Abs(e+.17f),px);}break; // bands leaning back, over the roof too
    case 10:if(side){float t=(f+.8f)/1.6f,saw=(t*3f)%1f,mid=.4f+.1f*(saw<.62f?saw/.62f*2f-1f:1f-(saw-.62f)/.38f*2f);if(t>0f&&t<1f){e=(.075f*Mathf.Sqrt(t)+.012f-Math.Abs(h-mid))*s.y;a=Edge(e,px);b=Edge(e+.022f,px)*(1f-a);}}break; // a bolt
    case 11:{float back=s.z-p.z,q=side?y:k==2?p.x+3f:0f,n=Noise(back*1.1f,q*7f,1)*.75f+Noise(back*2.6f,q*15f,2)*.25f,reach=end?(k==3?9f:-9f):s.z*(.25f+1.15f*n)-back;a=Edge(reach,px*.6f);b=Edge(reach+.05f,px*.6f)*(1f-a);}break; // flames off the nose
    case 12:{float back=p.z+s.z;if(k==4){int c=Mathf.FloorToInt((p.x+9f)/.12f)+Mathf.FloorToInt(y/.12f);a=(c&1)==0?1f:0f;}else if(k!=3){float q=side?y:p.x+9f;int i=Mathf.FloorToInt(back/.12f),j=Mathf.FloorToInt(q/.12f);if(((i+j)&1)==0&&Dot(i,j,5)>back/(s.z*1.1f)-.15f)a=1f;}}break; // chequers from the tail, thinning out
    case 13:if(side||k==2){float q=side?y:p.x+9f;int j=Mathf.FloorToInt(q/.055f);float len=Dot(j,0,7),from=s.z*(.95f-1.5f*Dot(j,1,7)),d=from-p.z;if(len>.45f&&(!side||h>.2f&&h<.6f)){a=Edge(Math.Min(.018f*(1f-Mathf.Clamp01(d/(s.z*len*1.4f)))+.004f-Math.Abs(q-(j+.5f)*.055f),Math.Min(d,s.z*len*1.4f-d)),px);if((j&3)==0){b=a;a=0f;}}}break; // lines drawn out by the wind
    case 14:if(!end){float q=side?y:p.x+9f,u=(p.z+9f)/.15f,v=q/.13f;int j=Mathf.FloorToInt(v);if((j&1)!=0)u+=.5f;int i=Mathf.FloorToInt(u);float du=Math.Abs(u-i-.5f),dv=Math.Abs(v-j-.5f),keep=Dot(i,j,9),t=(1f-f)*.5f;e=(.43f-Math.Max(du,du*.5f+dv*.86f))*.15f;if(keep>1.15f-t*1.1f){a=Edge(e,px);}else if(keep>1.05f-t*1.1f)b=Edge(e,px);}break; // six-sided plates, thicker to the back
    case 15:{float q=side||end?y:p.x+5f,w=end?p.x+7f:p.z+9f,n=Noise(w*1.7f,q*2.6f,3)*.7f+Noise(w*4.3f,q*6f,4)*.3f;if(n>.56f)a=Edge((n-.56f)*.35f,px);else if(n<.4f)b=Edge((.4f-n)*.35f,px);}break; // camouflage
    case 16:{float q=side||end?y:p.x+5f,w=end?p.x+7f:p.z+9f,rag=.12f*Noise(w*21f,q*21f,12);a=Edge((Noise(w*4.6f,q*4.6f,11)+rag-.78f)*.2f,px);b=Edge((Noise(w*11f,q*11f,13)+rag-.84f)*.09f,px)*(1f-a);}break; // splashes, large and small
    case 17:{float t=Mathf.Clamp01(.5f-f*.75f);if(k==3)t=0f;if(k==4)t=1f;a=t*t*(3f-2f*t);}break; // one colour runs into the other
    }}
  public static readonly string[] Designs={"None","Twin stripes","Side sweep","Sill line","Wide stripe","Offset stripe","Two-tone","Dark roof","Bonnet and roof","Slashes","Zigzag","Flames","Chequers","Wind lines","Hexagons","Camouflage","Splashes","Fade"};
  public static readonly string[] Coats={"Gloss","Satin","Matte","Pearl","Mirror"},Tints={"As it is","Light","Medium","Dark","Black","Mirror"},Rounds={"On a disc","On a square","Alone","With an edge"};
  // How dull each coat is (the blue of the game's _XYSMap: under 52 it would be a window).
  static readonly byte[] dull={90,178,250,90,54};public static byte DullOf(int coat){return dull[coat<0||coat>=dull.Length?0:coat];}
  static float Box(float u,float v,float w,float h,float round){float x=Math.Abs(u)-w+round,y=Math.Abs(v)-h+round;return round-(x>0f&&y>0f?Mathf.Sqrt(x*x+y*y):Math.Max(x,y));} // metres inside a box with round corners
  // The number n, hh high and in the middle of u, v: 0..1 of ink; fat: with this much more round it.
  static float Digits(int n,float u,float v,float hh,bool fat){int many=n>99?3:n>9?2:1;float ww=hh*.58f,step=hh*.72f,tot=step*(many-1)+ww,lu=u+tot*.5f;if(!fat){int which=(int)(lu/step);if(lu<0f||which>=many)return 0f;for(int t=many-1;t>which;t--)n/=10;float x=(lu-which*step)/ww;return x>1f||Math.Abs(v)>hh*.5f?0f:SkinType.Ink((char)('0'+n%10),x,v/hh+.5f);}float most=0f,e=hh*.055f;for(int i=0;i<8;i++){float a=i*.7853982f;most=Math.Max(most,Digits(n,u+e*Mathf.Cos(a),v+e*Mathf.Sin(a),hh,false));}return Math.Max(most,Digits(n,u,v,hh,false));}
  // Where a name fits over the windows of side k: how high (m from the floor); under them if the car has no room there (over: false).
  float NameAt(int k,float wide,float high,out bool over){float tall=m.Hi.y-m.Lo.y;foreach(float at in new[]{.93f,.9f,.87f,.84f,.66f,.63f,.6f,.57f,.54f,.51f}){over=at>.8f;int all=0,body=0;for(float v=-.5f;v<=.5f;v+=.25f)for(float u=-.5f;u<=.5f;u+=.05f){int x=(int)(((m.Hi.z-m.Lo.z)*.5f+u*wide)*m.Scale),y=(int)((tall*at+v*high)*m.Scale);all++;if(x>=0&&x<m.W[k]&&y>=0&&y<m.H[k]&&m.Kind[(m.Y[k]+y)*m.Size+m.X[k]+x]==(byte)SkinIs.Body)body++;}if(body>all*(over?.7f:.85f))return tall*at;}over=false;return tall*.55f;}
  public byte[] Shine; // a quarter as large each way: how dull it is there
  // Whether the design needs the whole body painted under it, wrap or no wrap: one colour runs into the other.
  public static bool Whole(RmLook l){return l.At(Lk.Wrap)==1||l.At(Lk.Design)==17||l.At(Lk.Second)==17;}
  public void Paint(RmLook l){int size=m.Size;Vector3 s=new Vector3((m.Hi.x-m.Lo.x)*.5f,m.Hi.y-m.Lo.y,(m.Hi.z-m.Lo.z)*.5f),mid=(m.Hi+m.Lo)*.5f;float px=m.Scale;bool whole=Whole(l);int design=l.At(Lk.Design),second=l.At(Lk.Second),number=l.At(Lk.Number),round=l.At(Lk.Round),tint=l.At(Lk.Tint);float hue=l[Lk.TintHue];
   Color32 pane=tint==5?(hue>0f?(Color32)Color.HSVToRGB(hue,.45f,.62f):new Color32(150,155,165,255)):(Color32)Color.HSVToRGB(hue,hue>0f?.75f:0f,(hue>0f?new[]{1f,.4f,.24f,.13f,.06f}:new[]{1f,.2f,.09f,.035f,.012f})[tint]);
   float nameW=Math.Min(1.3f,l.Door.Length*.12f),name0=0f,name1=0f,nr=Mathf.Min(.34f,s.y*.24f),ny=s.y*.43f; /* the name over the doors; the number's size and height, lower where the name stands over it */
   if(l.Door.Length>0){bool o0,o1;name0=NameAt(0,nameW,.09f,out o0);name1=NameAt(1,nameW,.09f,out o1);if(!o0||!o1){float top=Math.Min(o0?9f:name0,o1?9f:name1)-.075f;nr=Math.Min(nr,(top-s.y*.21f)*.5f);ny=Math.Min(ny,top-nr);}}
   Color32 none=new Color32(255,255,128,0),clear=new Color32(255,255,255,255);for(int i=0;i<Mask.Length;i++){Mask[i]=none;Marks[i]=clear;Main[i]=clear;}
   for(int k=0;k<5;k++)for(int y=0;y<m.H[k];y++){int row=(m.Y[k]+y)*size+m.X[k];for(int x=0;x<m.W[k];x++){int o=row+x;byte what=m.Kind[o];if(what==0)continue;Vector3 p=m.Point(k,x+.5f,y+.5f);p.x-=k<2?0f:mid.x;p.y-=m.Lo.y;p.z-=mid.z;
      if(k>2&&l.Plate.Length>0){Vector2 at=m.PlateAt[k-3];float u=k==3?-(p.x-at.x):p.x-at.x,v=p.y-at.y,on=Edge(Box(u,v,.26f,.0575f,.012f),px);if(on>.5f){float ink=SkinType.Line(l.Plate,u,v,.46f,.095f),rim=Edge(Box(u,v,.26f,.0575f,.012f)-.006f,px);byte w=(byte)(20f+215f*rim*(1f-ink*.95f));Main[o]=new Color32(w,w,w,255);Mask[o]=new Color32(0,255,128,0);continue;}}
      if(what==(byte)SkinIs.Glass){if(tint>0){Main[o]=pane;Mask[o]=new Color32(0,255,128,0);}continue;}if(what!=(byte)SkinIs.Body)continue;
      float a=0f,b=0f,c=0f,e=0f;if(design>0)Shape(design,k,p,s,m.Tall[o]/255f,px,out a,out b);if(second>0&&second!=design){float d;Shape(second,k,p,s,m.Tall[o]/255f,px,out c,out d);c*=1f-Math.Min(1f,a+b);}
      byte g=m.Shade[o];Color32 own=new Color32(g,g,g,255);float under=whole?1f-Math.Min(1f,a+b+c):0f;
      if(number>=0&&k<3){float r=k==2?s.x*.37f:nr,u,v;if(k==2){u=-p.x;v=-(p.z-s.z*.67f); /* (on the bonnet, read from the front) */}else{u=k==0?-(p.z+s.z*.06f):p.z+s.z*.06f;v=p.y-ny;}
       if(Math.Abs(u)<r*2f&&Math.Abs(v)<r*1.2f){float field=round==0?Edge(r-Mathf.Sqrt(u*u+v*v),px):round==1?Edge(Box(u,v,r*1.08f,r*.86f,r*.2f),px):round==3?Digits(number,u,v,r*1.55f,true):0f,ink=Digits(number,u,v,round<2?r*1.12f:r*1.55f,false);
        if(round<2){if(field>0f){byte w=(byte)(g*(1f-.93f*ink));own=new Color32(w,w,w,255);}}else if(round==2)field=ink;if(field>0f){a*=1f-field;b*=1f-field;c*=1f-field;under*=1f-field;e=field;if(round==2){c+=ink;e=0f;}else if(round==3){c+=ink*field;e=field*(1f-ink);}}}}
      if(l.Door.Length>0&&k<2){float ink=SkinType.Line(l.Door,k==0?-p.z:p.z,p.y-(k==0?name0:name1),nameW,.09f);if(ink>0f){a*=1f-ink;b*=1f-ink;under*=1f-ink;e*=1f-ink;c=c*(1f-ink)+ink;}}
      float sum=a+b+c+under+e;if(sum<.5f&&!whole)continue;if(sum>0f){a/=sum;b/=sum;c/=sum;under/=sum;} /* (the edge of a stripe on the bare car: all of the stripe's colour, or grey would show) */
      Main[o]=own;Mask[o]=new Color32(0,(byte)(255.5f-255f*under),128,0);Marks[o]=new Color32((byte)(255.5f-255f*a),(byte)(255.5f-255f*b),(byte)(255.5f-255f*c),255);}}
   Dull(l);Spread();}
  // For a shader that knows one colour only: the four (base, first, second, third) are mixed into the picture itself.
  public void Bake(Color[] c){for(int o=0;o<Mask.Length;o++){Color32 k=Mask[o],t=Marks[o],p=Main[o];float w=(255-k.g)/255f,a=(255-t.r)/255f,b=(255-t.g)/255f,d=(255-t.b)/255f,s=w+a+b+d;if(s<=0f)continue;float rest=Math.Max(0f,1f-s),n=1f/Math.Max(1f,s);Main[o]=new Color32((byte)(p.r*Math.Min(1f,(c[0].r*w+c[1].r*a+c[2].r*b+c[3].r*d)*n+rest)),(byte)(p.g*Math.Min(1f,(c[0].g*w+c[1].g*a+c[2].g*b+c[3].g*d)*n+rest)),(byte)(p.b*Math.Min(1f,(c[0].b*w+c[1].b*a+c[2].b*b+c[3].b*d)*n+rest)),255);Mask[o].g=255;}}
  void Dull(RmLook l){int n=m.Size/4;if(Shine==null||Shine.Length!=n*n)Shine=new byte[n*n];byte coat=dull[l.At(Lk.Wrap)==1?l.At(Lk.Coat):0];for(int y=0;y<n;y++)for(int x=0;x<n;x++){int glass=0,body=0;for(int j=0;j<4;j++)for(int i=0;i<4;i++){byte k=m.Kind[(y*4+j)*m.Size+x*4+i];if(k==(byte)SkinIs.Glass)glass++;else if(k!=0)body++;}Shine[y*n+x]=glass>body?(byte)54:coat;}}
  // What is drawn runs on a little under the edges of what is not, and over the edge of the car: or smaller pictures of it, further away, would fray and pale.
  void Spread(){int size=m.Size;for(int pass=0;pass<4;pass++){byte mark=(byte)(1+pass);for(int o=size;o<Mask.Length-size;o++){if(Mask[o].a!=0||Mask[o].r==0)continue;int q=Has(o-1,mark)?o-1:Has(o+1,mark)?o+1:Has(o-size,mark)?o-size:Has(o+size,mark)?o+size:-1;if(q<0)continue;Color32 c=Mask[q];c.r=m.Kind[o]==0?(byte)0:(byte)255;c.a=(byte)(mark+1);Main[o]=Main[q];Marks[o]=Marks[q];Mask[o]=c;}}}
  bool Has(int o,byte mark){Color32 c=Mask[o];return c.a==0?c.r==0:c.a<=mark;}
  // One picture and its smaller ones, each half as large as the one before, as the graphics card takes them (R G B A). into: at least Bytes(size) long.
  public static int Bytes(int size){int n=0;for(;size>0;size>>=1)n+=size*size*4;return n;}
  public static void Pack(Color32[] c,int size,byte[] into){int o=0;for(int i=0;i<size*size;i++){Color32 q=c[i];into[o++]=q.r;into[o++]=q.g;into[o++]=q.b;into[o++]=q.a;}int from=0;for(int n=size>>1;n>0;n>>=1){int w=n*2;for(int y=0;y<n;y++)for(int x=0;x<n;x++){int p=from+(y*2*w+x*2)*4,r=p+w*4;for(int k=0;k<4;k++)into[o++]=(byte)((into[p+k]+into[p+4+k]+into[r+k]+into[r+4+k]+2)>>2);}from+=w*w*4;}}
  // How dull it is, as the game's own picture of that has it.
  public static void Gloss(byte[] shine,byte[] into){for(int i=0,o=0;i<shine.Length;i++){into[o++]=128;into[o++]=128;into[o++]=shine[i];into[o++]=255;}}
 }
}
