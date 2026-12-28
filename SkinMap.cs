using System;
using System.Collections.Generic;
using UnityEngine;
namespace CitiesStreetRacing {
 // The second skin of a car: its body seen flat from five sides (left, right, top, front, rear), packed into one square
 // picture, and the body's own triangles laid over it, a little further out. What is drawn on that picture lies on the car
 // whatever its own picture looks like. Plain arrays, any thread, no engine calls.
 public enum SkinIs:byte {None,Body,Glass,Lamp,Other}
 // Triangles of a car laid out on such a picture. From, Piece: the point of the car (and of which of its models) each of its own is from: when the body is pressed in, they go with it.
 public sealed class SkinFit {public Vector3[] V,N;public Vector2[] UV;public int[] Tri,From,Piece;}
 public sealed class SkinMap {
  public const float Out=.006f; // how far over the body it lies (m)
  public const int Pad=4;
  public readonly int Size;public Vector3 Lo,Hi;public float Scale; // Scale: pixels to a metre
  public readonly int[] X=new int[5],Y=new int[5],W=new int[5],H=new int[5]; // each side's place in the picture
  public readonly byte[] Kind,Shade,Tall; // of each pixel: what is there (SkinIs), how light its own picture is there (panel gaps stay visible), how high on the car it is (255: its roof)
  public SkinFit Fit;short[] deep; // the skin's mesh; how deep each pixel lies (2 mm each)
  public readonly bool[] Plate=new bool[2];public readonly Vector2[] PlateAt=new Vector2[2]; // the car's own number plates, front and rear: found or not, the middle (m: across from the car's, up from its floor)
  public float Painted,LampShare,GlassShare;public bool All,Own; // All: the whole model takes paint, windows too; Own: its colour is in its picture
  public SkinMap(int size){Size=size;Kind=new byte[size*size];Shade=new byte[size*size];Tall=new byte[size*size];}
  // Left and right are seen from outside, so that words read the right way; the top with the nose to the right.
  public float U(int view,Vector3 p){switch(view){case 0:return Hi.z-p.z;case 1:case 2:return p.z-Lo.z;case 3:return Hi.x-p.x;default:return p.x-Lo.x;}}
  public float T(int view,Vector3 p){return view==2?Hi.x-p.x:p.y-Lo.y;}
  static float Depth(int view,Vector3 p){switch(view){case 0:return -p.x;case 1:return p.x;case 2:return p.y;case 3:return p.z;default:return -p.z;}}
  public static int View(Vector3 n){float a=Math.Abs(n.x),b=n.y,c=Math.Abs(n.z);if(b<-.35f&&-b>a&&-b>c)return -1;return b>=a&&b>=c?2:a>=c?(n.x<0f?0:1):n.z>0f?3:4;}
  // The place on the car a pixel shows, without its depth: x across, y up, z along (the missing one is 0).
  public Vector3 Point(int view,float u,float t){u/=Scale;t/=Scale;switch(view){case 0:return new Vector3(0f,Lo.y+t,Hi.z-u);case 1:return new Vector3(0f,Lo.y+t,Lo.z+u);case 2:return new Vector3(Hi.x-t,0f,Lo.z+u);case 3:return new Vector3(Hi.x-u,Lo.y+t,0f);default:return new Vector3(Lo.x+u,Lo.y+t,0f);}}
  // Which points of a model are wheels. The game marks the body (0,0,255) and each wheel (255,number*8,255, or the maker's own colours); without the marks,
  // what lies inside the model's tyres is a wheel ((0,0,0,1) is the game's stand-in for a model with no tyres: not one).
  public static bool[] Wheels(Vector3[] v,Color32[] c,Vector4[] tyres){int count=v.Length,marked=0;bool[] wheel=new bool[count];if(c!=null&&c.Length==count)for(int i=0;i<count;i++)if(c[i].r!=0||c[i].b!=255){wheel[i]=true;marked++;}
   if(marked==0||marked>count*.7f)for(int i=0;i<count;i++){wheel[i]=false;if(tyres!=null)foreach(Vector4 w in tyres)if(w.w>.05f&&!(w.x==0f&&w.y==0f&&w.z==0f&&w.w==1f)){float dy=v[i].y-w.y,dz=v[i].z-w.z;if(dy*dy+dz*dz<w.w*w.w*1.05f&&Math.Abs(v[i].x-w.x)<.22f){wheel[i]=true;break;}}}return wheel;}
  void Lay(){Vector3 s=Hi-Lo;float wide=Math.Max(s.z,s.x*2f),high=s.y*3f+s.x;Scale=Math.Min((Size-Pad*3)/wide,(Size-Pad*6)/high);int l=(int)(s.z*Scale),h=(int)(s.y*Scale),w=(int)(s.x*Scale),y=Pad;
   for(int k=0;k<3;k++){X[k]=Pad;Y[k]=y;W[k]=l;H[k]=k==2?w:h;y+=H[k]+Pad;}for(int k=3;k<5;k++){X[k]=k==3?Pad:Pad*2+w;Y[k]=y;W[k]=w;H[k]=h;}}
  public sealed class Part {public Vector3[] V,N;public Vector2[] UV;public int[][] Tri;public bool[] Wheel;public Color32[] Main,XYS,ACI;public int PW,PH;}
  // Working room, kept for the next car (whoever makes one takes it; two at once: the second has its own).
  sealed class Room {public readonly float[] Z;public readonly int[] At;public readonly byte[] Paint,Shine,Lamp;public Room(int n){Z=new float[n];At=new int[n];Paint=new byte[n];Shine=new byte[n];Lamp=new byte[n];}}static Room spare;
  public static SkinMap Make(Part[] parts,int size){SkinMap m=new SkinMap(size);Vector3 lo=new Vector3(1e9f,1e9f,1e9f),hi=-lo;foreach(Part p in parts)if(p!=null)for(int i=0;i<p.V.Length;i++){if(p.Wheel!=null&&p.Wheel[i])continue;lo=Vector3.Min(lo,p.V[i]);hi=Vector3.Max(hi,p.V[i]);}
   if(!(hi.x-lo.x>.3f&&hi.y-lo.y>.3f&&hi.z-lo.z>.8f&&hi.z-lo.z<40f))return null;m.Lo=lo;m.Hi=hi;m.Lay();Room room=System.Threading.Interlocked.Exchange(ref spare,null);if(room==null||room.Z.Length!=size*size)room=new Room(size*size);float[] z=room.Z;for(int i=0;i<z.Length;i++)z[i]=-1e9f;byte[] paint=room.Paint,shine=room.Shine,lamp=room.Lamp; /* (what an earlier car left in them is never looked at: only pixels drawn now are) */
   int[] at=room.At;for(int q=0;q<parts.Length&&q<256;q++){Part p=parts[q];if(p!=null)foreach(int[] t in p.Tri)for(int i=0;i+2<t.Length;i+=3)m.Draw(p,(byte)q,t[i],t[i+1],t[i+2],z,at);}m.Look(parts,at,paint,shine,lamp);m.Heights(z);
   m.Sort(paint,shine,lamp);m.deep=new short[z.Length];for(int i=0;i<z.Length;i++)m.deep[i]=(short)Mathf.Clamp(z[i]*500f,-32000f,32000f);m.Fit=m.Lay(parts);m.Plates();if(size<=600)spare=room;return m.Fit==null?null:m;}
  void Draw(Part p,byte which,int a,int b,int c,float[] z,int[] at){int pw=Math.Max(1,p.PW),ph=Math.Max(1,p.PH);Vector2[] uv=p.UV;byte[] Kind=this.Kind,Shade=this.Shade;Vector3 A=p.V[a],B=p.V[b],C=p.V[c],f=Vector3.Cross(B-A,C-A);bool wheel=p.Wheel!=null&&(p.Wheel[a]||p.Wheel[b]||p.Wheel[c]);
   for(int k=0;k<5;k++){float face=k==0?-f.x:k==1?f.x:k==2?f.y:k==3?f.z:-f.z;if(face<=1e-9f)continue;float s=Scale,ax=U(k,A)*s,ay=T(k,A)*s,bx=U(k,B)*s,by=T(k,B)*s,cx=U(k,C)*s,cy=T(k,C)*s,ar=(bx-ax)*(cy-ay)-(by-ay)*(cx-ax);if(Math.Abs(ar)<1e-5f)continue;float inv=1f/ar;
    int x0=Math.Max(0,(int)Math.Min(ax,Math.Min(bx,cx))),x1=Math.Min(W[k]-1,(int)Math.Max(ax,Math.Max(bx,cx))+1),y0=Math.Max(0,(int)Math.Min(ay,Math.Min(by,cy))),y1=Math.Min(H[k]-1,(int)Math.Max(ay,Math.Max(by,cy))+1);float da=Depth(k,A),db=Depth(k,B),dc=Depth(k,C);
    // (floats only and nothing called inside: the game's Mono takes three times as long otherwise)
    float du0=-(cy-by)*inv,du1=-(ay-cy)*inv,dv0=(cx-bx)*inv,dv1=(ax-cx)*inv,px0=x0+.5f,py0=y0+.5f,r0=((bx-px0)*(cy-py0)-(by-py0)*(cx-px0))*inv,r1=((cx-px0)*(ay-py0)-(cy-py0)*(ax-px0))*inv,dd=(da-dc)*du0+(db-dc)*du1;
    float tax=0f,tay=0f,tbx=0f,tby=0f,tcx=0f,tcy=0f;if(uv!=null){Vector2 q=uv[a];tax=q.x;tay=q.y;q=uv[b];tbx=q.x;tby=q.y;q=uv[c];tcx=q.x;tcy=q.y;}
    for(int y=y0;y<=y1;y++,r0+=dv0,r1+=dv1){int o=(Y[k]+y)*Size+X[k]+x0;float w0=r0,w1=r1,d=da*w0+db*w1+dc*(1f-w0-w1);for(int x=x0;x<=x1;x++,o++,w0+=du0,w1+=du1,d+=dd){if(w0<-.001f||w1<-.001f||w0+w1>1.001f||d<=z[o])continue;z[o]=d;
      if(wheel){Kind[o]=4;Shade[o]=0;continue;}float w2=1f-w0-w1,tu=(tax*w0+tbx*w1+tcx*w2+64f)*pw,tv=(tay*w0+tby*w1+tcy*w2+64f)*ph;int px=(int)tu%pw,py=(int)tv%ph;if(px<0)px+=pw;if(py<0)py+=ph;at[o]=py*pw+px;Kind[o]=1;Shade[o]=which;}}}}
  // (looked up afterwards, once for each pixel that is really seen)
  void Look(Part[] parts,int[] at,byte[] paint,byte[] shine,byte[] lamp){for(int o=0;o<Kind.Length;o++){if(Kind[o]!=1)continue;Part p=parts[Shade[o]];int i=at[o];if(p.Main!=null&&i<p.Main.Length){Color32 c=p.Main[i];Shade[o]=(byte)((c.r*77+c.g*150+c.b*29)>>8);}else Shade[o]=255;if(p.ACI!=null&&i<p.ACI.Length){Color32 e=p.ACI[i];paint[o]=e.r>128?(byte)255:e.g;lamp[o]=e.b;}else{paint[o]=0;lamp[o]=128;}shine[o]=p.XYS!=null&&i<p.XYS.Length?p.XYS[i].b:(byte)128;}}
  void Heights(float[] z){float k=255f/(Hi.y-Lo.y);for(int v=0;v<5;v++)for(int y=0;y<H[v];y++)for(int x=0;x<W[v];x++){int o=(Y[v]+y)*Size+X[v]+x;if(Kind[o]!=0)Tall[o]=(byte)Mathf.Clamp(v==2?(z[o]-Lo.y)*k:y/Scale*k,0f,255f);}}
  // What each pixel is. The game's own marks first (_ACIMap green: takes no paint, blue: lights up; _XYSMap blue under .2: a window);
  // models without them by how dark and shiny they are over the belt line.
  void Sort(byte[] paint,byte[] shine,byte[] lamp){int n=0,pn=0,ln=0,gn=0;for(int i=0;i<Kind.Length;i++){if(Kind[i]!=(byte)SkinIs.Body)continue;n++;if(paint[i]<128)pn++;if(Math.Abs(lamp[i]-128)>15)ln++;if(shine[i]<51&&paint[i]>=128)gn++;}
   if(n==0)return;Painted=pn/(float)n;LampShare=ln/(float)n;GlassShare=gn/(float)n;All=Painted>.93f;Own=Painted<.15f;bool lamps=LampShare<.12f,marked=GlassShare>=.03f;float belt=(Hi.y-Lo.y)*.52f*Scale;int[] hist=new int[256];int body=0;
   for(int k=0;k<5;k++)for(int y=0;y<H[k];y++){bool high=k==2||y>belt;for(int x=0;x<W[k];x++){int i=(Y[k]+y)*Size+X[k]+x;if(Kind[i]!=(byte)SkinIs.Body)continue;int l=Shade[i];bool p=paint[i]<128,on=lamps&&Math.Abs(lamp[i]-128)>15,g=marked?shine[i]<51&&!p:All?high&&l<=23:high&&!p&&l<77&&shine[i]<153;
      SkinIs what=on?SkinIs.Lamp:g?SkinIs.Glass:(All?l>23:Own?l>41:p)?SkinIs.Body:SkinIs.Other;Kind[i]=(byte)what;if(what==SkinIs.Body){hist[l]++;body++;}}}
   int top=255;for(int left=body/10;top>40&&(left-=hist[top])>0;top--){} /* (nine tenths of the body are darker: that is its plain colour) */for(int i=0;i<Shade.Length;i++)if(Kind[i]==(byte)SkinIs.Body)Shade[i]=(byte)Math.Min(255,Math.Max(48,Shade[i]*250/top));}
  // The number plates: the biggest light patch near the middle of the front and of the rear that takes no paint and has the shape of one.
  void Plates(){bool[] seen=new bool[Kind.Length];int[] todo=new int[Kind.Length/8+16];for(int k=3;k<5;k++){int best=0;float half=(Hi.x-Lo.x)*.5f;int x0=Mathf.Max(0,(int)((half-.4f)*Scale)),x1=Mathf.Min(W[k]-1,(int)((half+.4f)*Scale)),y0=(int)(H[k]*.08f),y1=(int)(H[k]*.72f);for(int y=y0;y<=y1&&y<H[k];y++)for(int x=x0;x<=x1;x++){int o=(Y[k]+y)*Size+X[k]+x;if(seen[o]||!Light(o))continue;int n=0,done=0,l=x,r=x,b=y,t=y;todo[n++]=o;seen[o]=true;while(done<n){int q=todo[done++],qx=q%Size-X[k],qy=q/Size-Y[k];if(qx<l)l=qx;if(qx>r)r=qx;if(qy<b)b=qy;if(qy>t)t=qy;for(int d=0;d<4;d++){int ax=qx+(d==0?1:d==1?-1:0),ay=qy+(d==2?1:d==3?-1:0);if(ax<x0||ax>x1||ay<y0||ay>y1||ay>=H[k])continue;int a=(Y[k]+ay)*Size+X[k]+ax;if(seen[a]||!Light(a)||n>=todo.Length)continue;seen[a]=true;todo[n++]=a;}}
      float wide=(r-l+1)/Scale,high=(t-b+1)/Scale;if(n<=best||wide<.2f||wide>.65f||wide<high*1.8f||wide>high*6.5f||n<(r-l+1)*(t-b+1)*.55f)continue;float at=(l+r+1)*.5f/Scale-half;if(k==3)at=-at;if(Math.Abs(at)>.4f)continue;best=n;Plate[k-3]=true;PlateAt[k-3]=new Vector2(at,(b+t+1)*.5f/Scale);}
    if(best==0)PlateAt[k-3]=new Vector2(0f,(k==3?.3f:.45f)*(Hi.y-Lo.y));}}
  bool Light(int o){return Kind[o]==(byte)SkinIs.Other&&Shade[o]>120;}
  // Lays a car's models on the picture: as they come, or divided finer (Crumple.cs), so that dents show. The parts must be those it was made from.
  public SkinFit Lay(Part[] parts){List<Vector3> v=new List<Vector3>(),n=new List<Vector3>();List<Vector2> uv=new List<Vector2>();List<int> tri=new List<int>(),from=new List<int>(),piece=new List<int>();
   for(int q=0;q<parts.Length;q++){Part p=parts[q];if(p==null)continue;int[,] known=new int[5,p.V.Length];foreach(int[] t in p.Tri)for(int i=0;i+2<t.Length;i+=3){int a=t[i],b=t[i+1],c=t[i+2];if(p.Wheel!=null&&(p.Wheel[a]||p.Wheel[b]||p.Wheel[c]))continue;Vector3 f=Vector3.Cross(p.V[b]-p.V[a],p.V[c]-p.V[a]);if(f.sqrMagnitude<1e-12f)continue;int k=View(f);if(k<0)continue;
      Vector3 mid=(p.V[a]+p.V[b]+p.V[c])/3f;if(Hidden(k,mid)&&Hidden(k,Vector3.Lerp(mid,p.V[a],.9f))&&Hidden(k,Vector3.Lerp(mid,p.V[b],.9f))&&Hidden(k,Vector3.Lerp(mid,p.V[c],.9f)))continue; /* (seats, the engine: something else is in the picture there) */
      for(int j=0;j<3;j++){int s=t[i+j],o=known[k,s];if(o==0){v.Add(p.V[s]+p.N[s]*Out);n.Add(p.N[s]);uv.Add(new Vector2((X[k]+U(k,p.V[s])*Scale)/Size,(Y[k]+T(k,p.V[s])*Scale)/Size));from.Add(s);piece.Add(q);o=known[k,s]=v.Count;}tri.Add(o-1);}}}
   return v.Count==0||v.Count>64000?null:new SkinFit{V=v.ToArray(),N=n.ToArray(),UV=uv.ToArray(),Tri=tri.ToArray(),From=from.ToArray(),Piece=piece.ToArray()};}
  bool Hidden(int k,Vector3 p){int x=Mathf.Clamp((int)(U(k,p)*Scale),0,W[k]-1),y=Mathf.Clamp((int)(T(k,p)*Scale),0,H[k]-1);return deep[(Y[k]+y)*Size+X[k]+x]*.002f-Depth(k,p)>.06f;}
 }
}
