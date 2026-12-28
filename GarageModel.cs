using System;
using System.Collections.Generic;
using UnityEngine;
namespace CitiesStreetRacing {
 // The race garage's own look, made of numbers: its mesh, its textures and its picture. No engine calls (VerifyStreet tests it).
 public static class GarageModel {
  public const int T=512;public const int CellsX=4,CellsZ=3; // the lot: 32 x 24 m, the road at +Z
  public const float HalfX=13f,Back=-10f,Front=4f,Top=6f;
  public struct Texel {public Color32 C;public byte Tint,Light,Shine;}
  // where each surface lies in the picture (pixels: x, y from the bottom, width, height)
  static readonly RectI Wall=new RectI(0,0,256,128),Roof=new RectI(256,0,128,128),Metal=new RectI(384,0,128,128),Door=new RectI(0,128,128,128),Accent=new RectI(128,128,128,32),Neon=new RectI(128,168,128,16),Glass=new RectI(128,192,128,64),Sign=new RectI(0,256,512,96),Check=new RectI(0,360,512,32);
  internal struct RectI {public int X,Y,W,H;public RectI(int x,int y,int w,int h){X=x;Y=y;W=w;H=h;}}
  public sealed class MeshData {public readonly List<Vector3> V=new List<Vector3>(),N=new List<Vector3>();public readonly List<Vector4> G=new List<Vector4>();public readonly List<Vector2> U=new List<Vector2>();public readonly List<int> I=new List<int>();
   // o: the lower left corner as seen from outside, r: to the right, u: up. Clockwise from outside, as Unity wants it.
   internal void Quad(Vector3 o,Vector3 r,Vector3 u,RectI t){int k=V.Count;Vector3 n=Vector3.Cross(u,r);n/=n.magnitude;Vector3 g=r/r.magnitude;float x0=(t.X+1.5f)/T,x1=(t.X+t.W-1.5f)/T,y0=(t.Y+1.5f)/T,y1=(t.Y+t.H-1.5f)/T;
    V.Add(o);V.Add(o+u);V.Add(o+u+r);V.Add(o+r);U.Add(new Vector2(x0,y0));U.Add(new Vector2(x0,y1));U.Add(new Vector2(x1,y1));U.Add(new Vector2(x1,y0));for(int i=0;i<4;i++){N.Add(n);G.Add(new Vector4(g.x,g.y,g.z,-1f));}
    I.Add(k);I.Add(k+1);I.Add(k+2);I.Add(k);I.Add(k+2);I.Add(k+3);}
   internal void Box(float x0,float x1,float y0,float y1,float z0,float z1,RectI front,RectI side,RectI top){float w=x1-x0,h=y1-y0,d=z1-z0;Vector3 up=new Vector3(0,h,0);
    Quad(new Vector3(x1,y0,z1),new Vector3(-w,0,0),up,front);Quad(new Vector3(x0,y0,z0),new Vector3(w,0,0),up,side);Quad(new Vector3(x0,y0,z1),new Vector3(0,0,-d),up,side);Quad(new Vector3(x1,y0,z0),new Vector3(0,0,d),up,side);
    Quad(new Vector3(x0,y1,z0),new Vector3(w,0,0),new Vector3(0,0,d),top);if(y0>.05f)Quad(new Vector3(x0,y0,z1),new Vector3(w,0,0),new Vector3(0,0,-d),top);}}
  public static MeshData Build(bool far){MeshData m=new MeshData();
   m.Box(-HalfX,HalfX,0f,Top,Back,Front,Wall,Wall,Roof);                                     // the hall
   m.Box(-HalfX-.3f,HalfX+.3f,Top-.2f,Top+.7f,Back-.3f,Front+.5f,Accent,Accent,Roof);        // its band in the player's colour
   m.Box(-9f,9f,Top+.9f,Top+3.3f,Front-.1f,Front+.35f,Sign,Metal,Metal);                     // the sign over the doors
   for(int i=-1;i<=1;i++)m.Quad(new Vector3(i*7.8f+3f,.06f,Front+.08f),new Vector3(-6f,0,0),new Vector3(0,4.4f,0),Door); // three roller doors
   if(far)return m;
   for(int i=-1;i<=1;i++){float x=i*7.8f;m.Box(x-3.25f,x-3f,.06f,4.7f,Front,Front+.22f,Neon,Neon,Neon);m.Box(x+3f,x+3.25f,.06f,4.7f,Front,Front+.22f,Neon,Neon,Neon);m.Box(x-3.25f,x+3.25f,4.46f,4.7f,Front,Front+.24f,Neon,Neon,Neon);}
   m.Box(-HalfX,HalfX,4.95f,5.35f,Front,Front+.14f,Check,Check,Check);                       // the chequered line
   for(int s=-1;s<=1;s+=2){m.Box(s*7f-.15f,s*7f+.15f,Top+.6f,Top+1f,Front-.4f,Front,Metal,Metal,Metal);}
   float gx=HalfX+.06f;m.Quad(new Vector3(gx,2.2f,Back+2f),new Vector3(0,0,10f),new Vector3(0,2.2f,0),Glass);m.Quad(new Vector3(-gx,2.2f,Front-2f),new Vector3(0,0,-10f),new Vector3(0,2.2f,0),Glass);
   m.Box(-9f,-6.5f,Top+.7f,Top+1.8f,-7f,-5f,Metal,Metal,Metal);m.Box(5f,8f,Top+.7f,Top+1.5f,-6f,-3.5f,Metal,Metal,Metal);m.Box(-1.2f,1.2f,Top+.7f,Top+1.2f,-4f,-1.6f,Glass,Metal,Glass);
   m.Box(14.2f,15.2f,0f,7.5f,9.6f,10.6f,Metal,Metal,Metal);m.Box(13.9f,15.5f,4.2f,7.2f,9.5f,10.7f,Accent,Accent,Accent);m.Box(13.8f,15.6f,7.2f,7.45f,9.4f,10.8f,Neon,Neon,Neon); // the pillar by the road
   return m;}

  // ---- the picture on it ----
  static readonly string[] Glyphs={"R","11110100011000111110101001001010001","A","01110100011000111111100011000110001","C","01111100001000010000100001000001111","E","11111100001000011110100001000011111","L","10000100001000010000100001000011111","B","11110100011000111110100011000111110","G","01111100001000010011100011000101111"};
  static string Glyph(char c){for(int i=0;i<Glyphs.Length;i+=2)if(Glyphs[i][0]==c)return Glyphs[i+1];return null;}
  static float Noise(int x,int y){unchecked{uint h=(uint)(x*374761393+y*668265263);h=(h^(h>>13))*1274126177u;return ((h^(h>>16))&1023)/1023f;}}
  static Color32 G(float v){byte b=(byte)Mathf.Clamp(v*255f,0f,255f);return new Color32(b,b,b,255);}
  static Texel Px(Color32 c,byte tint=0,byte light=0,byte shine=0){return new Texel{C=c,Tint=tint,Light=light,Shine=shine};}
  static void Fill(Texel[] t,RectI r,Func<int,int,Texel> f){for(int y=0;y<r.H;y++)for(int x=0;x<r.W;x++)t[(r.Y+y)*T+r.X+x]=f(x,y);}
  public static Texel[] Paint(){Texel[] t=new Texel[T*T];for(int i=0;i<t.Length;i++)t[i]=Px(G(.2f));
   Fill(t,Wall,(x,y)=>Px(G((x%8<1?.13f:x%8<3?.27f:.23f)*(.94f+.06f*Noise(x/3,y/9))*(y<8?.6f:1f)),0,0,40));
   Fill(t,Roof,(x,y)=>Px(G((x%32==0||y%32==0?.2f:.29f)*(.9f+.1f*Noise(x,y)))));
   Fill(t,Metal,(x,y)=>Px(G((x%64<2||y%64<2?.3f:.45f)*(.95f+.05f*Noise(x,y/6))),0,0,90));
   Fill(t,Door,(x,y)=>{if(y>=78&&y<98&&x>10&&x<118){bool bar=(x-10)%27<2;return bar?Px(G(.5f)):Px(new Color32(255,226,170,255),0,150,120);}return Px(G(y<5?.12f:(y%9<2?.42f:.66f)),0,0,70);}); // slats, and a row of lit panes
   Fill(t,Accent,(x,y)=>Px(G(y<3||y>28?.7f:.93f),255,0,110));
   Fill(t,Neon,(x,y)=>Px(G(1f),255,255,0));
   Fill(t,Glass,(x,y)=>x%32<2||y<2||y>61?Px(G(.15f)):Px(new Color32((byte)(60+y),(byte)(74+y),(byte)(92+y),255),0,(byte)(Noise(x/32,7)>.35f?110:0),200));
   Fill(t,Check,(x,y)=>Px(G(((x/16+y/16)&1)==0?.92f:.06f),0,0,60));
   Fill(t,Sign,(x,y)=>x<3||x>508||y<3||y>92?Px(G(.95f),255,255,0):y>=10&&y<15&&x>24&&x<488?Px(G(1f),255,255,0):Px(G(.05f),0,0,120));
   const string text="RACELAB GARAGE";const int s=6;int wide=text.Length*6*s-s,left=(Sign.W-wide)/2,low=Sign.Y+28;
   for(int i=0;i<text.Length;i++){string g=Glyph(text[i]);if(g==null)continue;for(int gy=0;gy<7;gy++)for(int gx=0;gx<5;gx++)if(g[gy*5+gx]=='1')for(int y=0;y<s;y++)for(int x=0;x<s;x++)t[(low+(6-gy)*s+y)*T+Sign.X+left+i*6*s+gx*s+x]=Px(G(1f),0,255,0);}
   return t;}
  // The game's three maps (AssetImporterTextureLoader: X, Y are the normal, Z = 1 - shine; A = 1 - alpha, C = 1 - tint, I = light).
  public static Color32[] Diffuse(Texel[] t){return Map(t,p=>p.C);}
  public static Color32[] Xys(Texel[] t){return Map(t,p=>new Color32(128,128,(byte)(255-p.Shine),255));}
  public static Color32[] Aci(Texel[] t){return Map(t,p=>new Color32(0,(byte)(255-p.Tint),p.Light,255));}
  static Color32[] Map(Texel[] t,Func<Texel,Color32> f){Color32[] o=new Color32[t.Length];for(int i=0;i<o.Length;i++)o[i]=f(t[i]);return o;}
  public static Color32[] Shrink(Color32[] p,int size,int by){int n=size/by;Color32[] o=new Color32[n*n];for(int y=0;y<n;y++)for(int x=0;x<n;x++){int r=0,g=0,b=0;for(int j=0;j<by;j++)for(int i=0;i<by;i++){Color32 c=p[(y*by+j)*size+x*by+i];r+=c.r;g+=c.g;b+=c.b;}int k=by*by;o[y*n+x]=new Color32((byte)(r/k),(byte)(g/k),(byte)(b/k),255);}return o;}
  // Its picture for the build menu: the front as drawn by the mesh itself, at dusk.
  public static Color32[] Picture(Texel[] t,MeshData m,int w,int h,Color accent){Color32[] o=new Color32[w*h];float[] depth=new float[w*h];float scale=Mathf.Min(w/33f,h/12.5f),cx=w*.5f,cy=h*.16f;
   for(int y=0;y<h;y++)for(int x=0;x<w;x++){float k=y/(float)h;o[y*w+x]=y<cy?G(.2f+.05f*k):(Color32)Color.Lerp(new Color(.98f,.5f,.25f),new Color(.12f,.14f,.32f),Mathf.Clamp01(k*1.25f-.1f));depth[y*w+x]=-1e6f;}
   for(int i=0;i<m.I.Count;i+=3){int a=m.I[i],b=m.I[i+1],c=m.I[i+2];if(m.N[a].z<.5f)continue;Vector2 A=P(m.V[a],scale,cx,cy),B=P(m.V[b],scale,cx,cy),C=P(m.V[c],scale,cx,cy);float area=(B.x-A.x)*(C.y-A.y)-(B.y-A.y)*(C.x-A.x);if(Math.Abs(area)<1e-4f)continue;
    int x0=Math.Max(0,(int)Math.Min(A.x,Math.Min(B.x,C.x))),x1=Math.Min(w-1,(int)Math.Max(A.x,Math.Max(B.x,C.x))+1),y0=Math.Max(0,(int)Math.Min(A.y,Math.Min(B.y,C.y))),y1=Math.Min(h-1,(int)Math.Max(A.y,Math.Max(B.y,C.y))+1);float z=m.V[a].z;
    for(int y=y0;y<=y1;y++)for(int x=x0;x<=x1;x++){float px=x+.5f,py=y+.5f,u=((B.x-px)*(C.y-py)-(B.y-py)*(C.x-px))/area,v=((C.x-px)*(A.y-py)-(C.y-py)*(A.x-px))/area,q=1f-u-v;if(u<-.001f||v<-.001f||q<-.001f||z<=depth[y*w+x])continue;
     Vector2 uv=m.U[a]*u+m.U[b]*v+m.U[c]*q;int span=Math.Max(1,(int)(T/30f/scale)),tx=(int)(uv.x*T),ty=(int)(uv.y*T);float r=0,g=0,l=0;int n=0;for(int j=0;j<span;j+=2)for(int e=0;e<span;e+=2){Texel p=t[Mathf.Clamp(ty+j-span/2,0,T-1)*T+Mathf.Clamp(tx+e-span/2,0,T-1)];Color c2=p.C;if(p.Tint>0)c2=c2*accent;float lit=.62f+.38f*Mathf.Clamp01(p.Light/140f);r+=c2.r*lit;g+=c2.g*lit;l+=c2.b*lit;n++;}
     o[y*w+x]=new Color(Mathf.Clamp01(r/n*1.25f),Mathf.Clamp01(g/n*1.25f),Mathf.Clamp01(l/n*1.3f),1f);depth[y*w+x]=z;}}
   return o;}
  static Vector2 P(Vector3 v,float s,float cx,float cy){return new Vector2(cx-v.x*s,cy+v.y*s);}
 }
}
