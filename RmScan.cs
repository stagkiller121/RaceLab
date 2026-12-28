using System;
using System.Collections.Generic;
using UnityEngine;
namespace CitiesStreetRacing {
 // v26 (user: "create an incredibly advanced detector that can help where the car body parts go, because a lot of the body parts seem to be
 // really unattached from the car body"): a car's model read as a surface. Every triangle is laid into four maps - how high the body is seen
 // from above, how far it reaches forward, back and sideways - and from those: where the hood, the windshield, the roof, the edge of the tail, the
 // sills and the wheel openings are. Both halves of a car count as one. No engine calls: it may run on another thread, and offline (VerifyV26Fit.cs).
 public sealed class RmScan {
  public const float Cell=.04f,Fine=.02f;const int NX=40;const float No=-1e9f;
  public float Front=2.2f,Rear=-2.2f,Half=.9f,High=1.35f; /* its ends, half its width without mirrors, the roof */public bool Seen; /* false: the model can't be read, all of it is guessed from its size */
  public float RoofFront,RoofRear,HoodFront,HoodRear,EdgeZ,EdgeY,SillLow=.2f,NoseLow=.18f,TailLow=.2f;public bool HasHood,HasDeck; /* HoodRear: the foot of the windshield. Edge: where the tail (or, on a hatchback or a van, the roof) ends. HasDeck: there is a trunk lid lower than the roof */
  public Vector4[] Tyres=new Vector4[0];public float[] Gap=new float[0],Face=new float[0]; /* for each wheel: how big the opening round it is, and how far out its own face is */
  int nz,ny,fz,fy;float[] top,nose,tail,side,raw;readonly float[] noseLow=new float[NX],tailLow=new float[NX];float[] mid;

  public static RmScan Of(Vector3[] v,int[] tri,RmHull h,Vector3 size,Vector4[] tyres){RmScan s=new RmScan{Front=h.Front,Rear=h.Rear,Half=h.Half,High=Mathf.Clamp(size.y,.7f,4f)};if(tyres!=null){List<Vector4> l=new List<Vector4>();foreach(Vector4 t in tyres)if(t.w>=.12f&&t.w<1.2f&&!(t.x==0f&&t.z==0f))l.Add(t);s.Tyres=l.ToArray();}
   if(v!=null&&tri!=null&&v.Length>7&&tri.Length>11)try{s.Seen=s.Look(v,tri);}catch(IndexOutOfRangeException){s.Seen=false;}if(!s.Seen)s.Guess(h);s.Wheels_();return s;}
  // ---- the maps ----
  bool Look(Vector3[] v,int[] tri){float hi=0f;foreach(Vector3 p in v)if(Math.Abs(p.x)<Half)hi=Math.Max(hi,p.y);if(!(hi>.5f&&hi<6f)||Front-Rear<1.2f||Front-Rear>20f)return false;nz=(int)((Front-Rear)/Cell)+3;ny=(int)(hi/Cell)+3;fz=(int)((Front-Rear)/Fine)+3;fy=(int)(Math.Min(hi,1.6f)/Fine)+3;
   top=New(NX*nz);nose=New(NX*ny);tail=New(NX*ny);side=New(fz*fy);float z0=Rear-Cell,s0=Rear-Fine;
   for(int q=0;q+2<tri.Length;q+=3){Vector3 a=v[tri[q]],b=v[tri[q+1]],c=v[tri[q+2]];float x0=Math.Min(Math.Abs(a.x),Math.Min(Math.Abs(b.x),Math.Abs(c.x))),x1=Math.Max(Math.Abs(a.x),Math.Max(Math.Abs(b.x),Math.Abs(c.x)));if(!(x1<4f))continue;
    if(x1<Half+.12f)Lay(side,fz,fy,s0,0f,Fine,new Vector3(a.z,a.y,Math.Abs(a.x)),new Vector3(b.z,b.y,Math.Abs(b.x)),new Vector3(c.z,c.y,Math.Abs(c.x)));if(x0>Half*.985f)continue; /* (a mirror) */
    float zf=Math.Max(a.z,Math.Max(b.z,c.z)),zr=Math.Min(a.z,Math.Min(b.z,c.z));for(int m=-1;m<=1;m+=2){float ax=a.x*m,bx=b.x*m,cx=c.x*m;if(ax<0f&&bx<0f&&cx<0f)continue;Lay(top,NX,nz,0f,z0,Cell,new Vector3(ax,a.z,a.y),new Vector3(bx,b.z,b.y),new Vector3(cx,c.z,c.y));
      if(zf>Front-1.3f)Lay(nose,NX,ny,0f,0f,Cell,new Vector3(ax,a.y,a.z),new Vector3(bx,b.y,b.z),new Vector3(cx,c.y,c.z));if(zr<Rear+1.3f)Lay(tail,NX,ny,0f,0f,Cell,new Vector3(ax,a.y,-a.z),new Vector3(bx,b.y,-b.z),new Vector3(cx,c.y,-c.z));}}
   raw=(float[])side.Clone();Clean();Ends(nose,Front,noseLow);Ends(tail,-Rear,tailLow);Flanks();NoseLow=Mid(noseLow);TailLow=Mid(tailLow);return Parts();}
  static float[] New(int n){float[] a=new float[n];for(int i=0;i<n;i++)a[i]=No;return a;}
  // One triangle (across, up, how far out) into a map: the furthest out is kept.
  static void Lay(float[] m,int nu,int nv,float u0,float v0,float cell,Vector3 a,Vector3 b,Vector3 c){Dot(m,nu,nv,u0,v0,cell,a);Dot(m,nu,nv,u0,v0,cell,b);Dot(m,nu,nv,u0,v0,cell,c);float d=(b.x-a.x)*(c.y-a.y)-(c.x-a.x)*(b.y-a.y);if(Math.Abs(d)<1e-9f){Dot(m,nu,nv,u0,v0,cell,(a+b)*.5f);Dot(m,nu,nv,u0,v0,cell,(a+c)*.5f);return;}
   int i0=Math.Max(0,Low_((Math.Min(a.x,Math.Min(b.x,c.x))-u0)/cell)),i1=Math.Min(nu-1,Low_((Math.Max(a.x,Math.Max(b.x,c.x))-u0)/cell)),j0=Math.Max(0,Low_((Math.Min(a.y,Math.Min(b.y,c.y))-v0)/cell)),j1=Math.Min(nv-1,Low_((Math.Max(a.y,Math.Max(b.y,c.y))-v0)/cell));
   for(int j=j0;j<=j1;j++){float y=v0+(j+.5f)*cell;for(int i=i0;i<=i1;i++){float x=u0+(i+.5f)*cell,p=((x-a.x)*(c.y-a.y)-(c.x-a.x)*(y-a.y))/d,q=((b.x-a.x)*(y-a.y)-(x-a.x)*(b.y-a.y))/d;if(p<-.001f||q<-.001f||p+q>1.001f)continue;float w=a.z+(b.z-a.z)*p+(c.z-a.z)*q;int k=j*nu+i;if(w>m[k])m[k]=w;}}}
  static int Low_(float f){return f<-1000f?-1000:f>1e6f?1000000:(int)Math.Floor(f);}
  static void Dot(float[] m,int nu,int nv,float u0,float v0,float cell,Vector3 p){int i=Low_((p.x-u0)/cell),j=Low_((p.y-v0)/cell);if(i<0||j<0||i>=nu||j>=nv)return;int k=j*nu+i;if(p.z>m[k])m[k]=p.z;}
  // From above: what stands up alone (an antenna, a fin) goes, small holes are closed.
  void Clean(){float[] o=(float[])top.Clone();float[] w=new float[25];for(int j=0;j<nz;j++)for(int i=0;i<NX;i++){int n=0;for(int b=-2;b<=2;b++)for(int a=-2;a<=2;a++){int x=i+a,z=j+b;if(x<0)x=-1-x;if(x>=NX||z<0||z>=nz)continue;float q=o[z*NX+x];if(q>No)w[n++]=q;}if(n<4)continue;Array.Sort(w,0,n);float m=w[n/2],c=o[j*NX+i];if(c<=No){if(n>=8)top[j*NX+i]=m;}else if(c>m+.07f&&w[Math.Min(n-1,n*4/5)]<c-.05f)top[j*NX+i]=m;}}
  // An end of the car: openings bridged, nothing from under the car, the lowest and the highest that is known carried on.
  void Ends(float[] m,float end,float[] low){float[] o=(float[])m.Clone();for(int i=0;i<NX;i++){float best=No;for(int j=3;j<Math.Min(ny,28);j++)best=Math.Max(best,o[j*NX+i]);for(int j=0;j<ny;j++)if(o[j*NX+i]<best-.5f||o[j*NX+i]<end-1.2f)o[j*NX+i]=No;}Close(o,NX,ny,2);float was=No;for(int i=0;i<NX;i++){int a=-1,b=-1;for(int j=0;j<ny;j++)if(o[j*NX+i]>No){if(a<0)a=j;b=j;}if(a<0){low[i]=was;continue;}low[i]=was=a*Cell+(m[a*NX+i]>No?.4f:1f)*Cell;for(int j=0;j<a;j++)o[j*NX+i]=o[a*NX+i];float z=o[a*NX+i];for(int j=a;j<ny;j++){if(o[j*NX+i]>No)z=o[j*NX+i];else o[j*NX+i]=z;}}
   for(int i=1;i<NX;i++)if(o[i]<=No)for(int j=0;j<ny;j++)o[j*NX+i]=o[j*NX+i-1];for(int i=NX-2;i>=0;i--)if(low[i]<=No)low[i]=low[i+1];for(int i=0;i<NX;i++)if(low[i]<=No)low[i]=.2f;Array.Copy(o,m,o.Length);}
  // Closed: out by r cells, then in again; a map's own points stay where they are.
  static void Close(float[] m,int nu,int nv,int r){float[] a=Far(Far(m,nu,nv,r,1,1f),nu,nv,r,nu,1f),b=Far(Far(a,nu,nv,r,1,-1f),nu,nv,r,nu,-1f);for(int k=0;k<m.Length;k++)m[k]=Math.Max(m[k],b[k]);}
  static float[] Far(float[] m,int nu,int nv,int r,int step,float s){float[] o=new float[m.Length];for(int j=0;j<nv;j++)for(int i=0;i<nu;i++){float b=s>0f?No:1e9f;for(int k=-r;k<=r;k++){int x=step==1?i+k:i,y=step==1?j:j+k;if(x<0&&step==1)x=-1-x;if(x<0||y<0||x>=nu||y>=nv)continue;float q=m[y*nu+x];if(s>0f?q>b:q<b)b=q;}o[j*nu+i]=b;}return o;}
  float Mid(float[] low){float[] a=new float[Math.Max(3,(int)(Half*.6f/Cell))];Array.Copy(low,a,a.Length);Array.Sort(a);return Mathf.Clamp(a[a.Length/2],.07f,.6f);}
  void Flanks(){for(int k=0;k<side.Length;k++)if(side[k]<Half-.3f)side[k]=No;Close(side,fz,fy,4);
   for(int i=0;i<fz;i++){int a=-1;for(int j=0;j<fy;j++)if(side[j*fz+i]>No){a=j;break;}if(a<0)continue;for(int j=0;j<a;j++)side[j*fz+i]=side[a*fz+i];float w=side[a*fz+i];for(int j=a;j<fy;j++){if(side[j*fz+i]>No)w=side[j*fz+i];else side[j*fz+i]=w;}}}

  // ---- what is where ----
  float Row(int j){return Rear-Cell+(j+.5f)*Cell;}
  float P(float z){float f=(z-Rear+Cell)/Cell-.5f;int i=Mathf.Clamp(Low_(f),0,nz-2);return Mathf.Lerp(mid[i],mid[i+1],Mathf.Clamp01(f-i));}
  bool Parts(){mid=new float[nz];float[] w=new float[6];int first=-1,last=-1;for(int j=0;j<nz;j++){int n=0;for(int i=0;i<6;i++)if(top[j*NX+i]>No)w[n++]=top[j*NX+i];if(n==0){mid[j]=No;continue;}Array.Sort(w,0,n);mid[j]=w[n/2];if(first<0)first=j;last=j;}if(first<0||last-first<20)return false;for(int j=first;j<=last;j++)if(mid[j]<=No)mid[j]=mid[j-1];for(int j=0;j<first;j++)mid[j]=mid[first];for(int j=last+1;j<nz;j++)mid[j]=mid[last];
   float z0=Row(first),z1=Row(last),best=0f;int at=first;for(int j=first+2;j<=last-2;j++){float q=(mid[j-1]+mid[j]+mid[j+1])/3f;if(q>best){best=q;at=j;}}High=best;int f=at,r=at;while(f<last&&mid[f+1]>High-.085f)f++;while(r>first&&mid[r-1]>High-.085f)r--;RoofFront=Row(f);RoofRear=Row(r);
   // the front edge of the hood, the tail's edge: where a board held at a slant would first touch the car
   float m=No;for(float z=z1;z>z1-1.1f;z-=.02f){float q=P(z)-.8f*(z1-z);if(q>m+.0005f){m=q;HoodFront=z;}}m=No;for(float z=z0;z<z0+.95f;z+=.02f){float q=P(z)-.8f*(z-z0);if(q>m+.0005f){m=q;EdgeZ=z;}}EdgeY=P(EdgeZ);Bends(z0);HasDeck=EdgeY<High-.17f&&EdgeZ<RoofRear-.12f;if(!HasDeck&&EdgeZ>RoofRear)EdgeZ=RoofRear;
   // down the windshield till it is flat
   HoodRear=float.NaN;for(float z=RoofFront+.06f;z<HoodFront-.1f;z+=.02f){if(P(z)>High-.16f)continue;if((P(z)-P(z+.14f))/.14f<.36f&&(P(z)-P(Math.Min(z+.3f,HoodFront)))/.3f<.4f){HoodRear=z;break;}}HasHood=!float.IsNaN(HoodRear)&&HoodFront-HoodRear>.38f&&P(HoodFront)<High-.2f;if(!HasHood){HoodFront=Math.Min(HoodFront,z1-.04f);if(float.IsNaN(HoodRear)||HoodFront-HoodRear<.3f)HoodRear=Math.Max(HoodFront-.45f,RoofFront-.3f);if(HoodFront-HoodRear<.2f)HoodFront=HoodRear+.2f;}
   SillLow=Sill();SillEnds();return true;}
  // The same edge further out: a trunk lid is rounded seen from above, so it ends sooner towards the sides.
  readonly float[] bend=new float[NX];
  void Bends(float z0){float was=0f;for(int i=0;i<NX;i++){float m=No,at=No;if((i+.5f)*Cell<Half*.97f)for(int j=0;j<nz;j++){float z=Row(j),q=top[j*NX+i];if(z>z0+1.2f)break;if(q<=No)continue;q-=.8f*(z-z0);if(q>m+.0005f){m=q;at=z;}}float d=at<=No?was:Mathf.Clamp(at-EdgeZ,-.04f,.45f);bend[i]=was=i<4?Mathf.Clamp(d,-.03f,.03f):Mathf.Clamp(d,was-.02f,was+.05f);}for(int k=0;k<2;k++){float a=bend[0];for(int i=1;i<NX-1;i++){float b=bend[i];bend[i]=(a+2f*b+bend[i+1])*.25f;a=b;}}}
  public float Bend(float x){if(!Seen)return .12f*x*x;float u=Math.Abs(x)/Cell-.5f;int i=Mathf.Clamp(Low_(u),0,NX-2);return Mathf.Lerp(bend[i],bend[i+1],Mathf.Clamp01(u-i));}
  // Where the opening round the wheels at one end begins, seen from that end.
  public float Mouth(bool rear){float best=rear?-1e3f:1e3f;bool any=false;for(int i=0;i<Tyres.Length;i++){if(Tyres[i].z<0f!=rear)continue;any=true;best=rear?Math.Max(best,-Tyres[i].z+Gap[i]):Math.Max(best>900f?-1e3f:best,Tyres[i].z+Gap[i]);}return any?best:-1e3f;}
  // Where the sill itself begins and ends: from the middle of the car outwards for as long as there is body just above its lower edge, on either side of it.
  public float SillFront=99f,SillRear=-99f;
  bool Sound(float z){int n=0;for(float y=SillLow+.03f;y<SillLow+.16f;y+=.02f)if(Raw(z,y)>Half-.2f)n++;return n>=6;}
  void SillEnds(){float mid=0f;int n=0;foreach(Vector4 t in Tyres){mid+=t.z;n++;}mid=n>0?mid/n:0f;if(!Sound(mid)&&!Sound(mid+.06f))return;float f=mid,r=mid;int gap=0;for(float z=mid;z<Front;z+=.02f){if(Sound(z)){f=z;gap=0;}else if(++gap>2)break;}gap=0;for(float z=mid;z>Rear;z-=.02f){if(Sound(z)){r=z;gap=0;}else if(++gap>2)break;}if(f-r>.5f){SillFront=f;SillRear=r;}}
  // How low the body hangs between the wheels.
  float Sill(){float a=99f,b=-99f;foreach(Vector4 t in Tyres){if(t.z>0f)a=Math.Min(a,t.z-t.w);else b=Math.Max(b,t.z+t.w);}if(a>90f)a=(Front-Rear)*.2f;if(b<-90f)b=-(Front-Rear)*.2f;List<float> l=new List<float>();for(float z=b+.1f;z<a-.1f;z+=.05f){int i=Mathf.Clamp(Low_((z-Rear+Fine)/Fine),0,fz-1);for(int j=2;j<fy;j++)if(raw[j*fz+i]>Half-.15f){l.Add(j*Fine);break;}}if(l.Count<3)return .2f;l.Sort();return Mathf.Clamp(l[l.Count/2],.08f,.5f);}
  void Wheels_(){Gap=new float[Tyres.Length];Face=new float[Tyres.Length];for(int i=0;i<Tyres.Length;i++){Vector4 t=Tyres[i];Gap[i]=t.w*1.07f+.015f;Face[i]=Math.Min(Math.Abs(t.x)+.11f,Half+.01f);if(!Seen)continue;
    float face=0f;for(float r=0f;r<t.w*.9f;r+=.03f)for(int k=0;k<12;k++){float g=k*Mathf.PI/6f;face=Math.Max(face,Raw(t.z+Mathf.Cos(g)*r,t.y+Mathf.Sin(g)*r));}if(face>Math.Abs(t.x)-.02f)Face[i]=Math.Min(face,Half+.06f);
    List<float> l=new List<float>();for(int k=0;k<=12;k++){float g=(30f+k*10f)*Mathf.Deg2Rad,c=Mathf.Cos(g),s=Mathf.Sin(g);float body=0f;for(float r=t.w*1.3f;r<t.w*1.5f;r+=.02f)body=Math.Max(body,Raw(t.z+c*r,t.y+s*r));if(body<Half-.25f)continue;bool deep=false;for(float r=t.w*.97f;r<t.w*1.4f;r+=.01f){float q=Raw(t.z+c*r,t.y+s*r);if(q<body-.045f)deep=true;else if(deep&&q>body-.03f){l.Add(r);break;}}}
    if(l.Count>=4){l.Sort();Gap[i]=Mathf.Clamp(l[l.Count/2]+.005f,t.w*1.02f,t.w*1.32f);}}}
  float Raw(float z,float y){int i=Low_((z-Rear+Fine)/Fine),j=Low_(y/Fine);return i<0||j<0||i>=fz||j>=fy?0f:Math.Max(0f,raw[j*fz+i]);}
  void Guess(RmHull h){float len=Front-Rear;RoofFront=len*.04f;RoofRear=-len*.24f;HoodFront=Front-.12f;HoodRear=len*.2f;HasHood=HasDeck=true;EdgeZ=Rear+.08f;EdgeY=High*.66f;SillLow=.2f;NoseLow=h.NoseLow;TailLow=h.TailLow;for(int i=0;i<NX;i++){noseLow[i]=NoseLow;tailLow[i]=TailLow;}hull=h;}
  RmHull hull;

  // ---- asked by the parts ----
  // How high the body is at x, z.
  public float Top(float x,float z){x=Math.Abs(x);if(!Seen){float y=z>=HoodRear?High*.62f-.06f*(z-HoodRear):z>RoofFront?Mathf.Lerp(High,High*.62f,(z-RoofFront)/Math.Max(.1f,HoodRear-RoofFront)):z>RoofRear?High:Mathf.Lerp(High,EdgeY,(RoofRear-z)/Math.Max(.1f,(RoofRear-EdgeZ)*.6f));return y-.05f*x*x;}
   float u=x/Cell-.5f,v=(z-Rear+Cell)/Cell-.5f;int i=Low_(u),j=Low_(v);float a=u-i,b=v-j,s=0f,w=0f;for(int q=0;q<2;q++)for(int p=0;p<2;p++){int k=Math.Max(0,i+p),m=j+q;if(k>=NX||m<0||m>=nz)continue;float t=top[m*NX+k];if(t<=No)continue;float g=(p==0?1f-a:a)*(q==0?1f-b:b)+1e-5f;s+=t*g;w+=g;}
   if(w>.02f)return s/w;for(int k=Math.Min(NX-1,Math.Max(0,i));k>=0;k--){int m=Mathf.Clamp(j,0,nz-1);if(top[m*NX+k]>No)return top[m*NX+k];}return P(z);}
  // How wide the panel in the middle is there, to one side, before it falls away.
  public float Panel(float z,float fall=.07f){if(!Seen)return Half*.82f;float y=Top(0f,z),was=y;float x=Cell;for(;x<Half;x+=Cell*.5f){float q=Top(x,z);if(q<y-fall||q<was-.045f)break;was=q;}return Mathf.Clamp(x-Cell*.5f,.3f,Half);}
  static float At(float[] m,int nu,int nv,float u,float v){u-=.5f;v-=.5f;int i=Low_(u),j=Low_(v);float a=u-i,b=v-j,s=0f,w=0f;for(int q=0;q<2;q++)for(int p=0;p<2;p++){int k=Mathf.Clamp(i+p,0,nu-1),n=Mathf.Clamp(j+q,0,nv-1);float t=m[n*nu+k];if(t<=No)continue;float g=(p==0?1f-a:a)*(q==0?1f-b:b)+1e-5f;s+=t*g;w+=g;}return w>.001f?s/w:No;}
  // How far the body reaches at an end (z), at x and that height.
  public float End(bool rear,float x,float y){x=Math.Min(Math.Abs(x),Half);if(!Seen)return hull.At(rear,x);float q=At(rear?tail:nose,NX,ny,x/Cell,Math.Max(0f,y)/Cell);return q<=No?hull!=null?hull.At(rear,x):rear?Rear:Front:rear?-q:q;}
  // How low it hangs there.
  public float Low(bool rear,float x){float[] l=rear?tailLow:noseLow;float u=Math.Min(Math.Abs(x),Half)/Cell-.5f;int i=Mathf.Clamp(Low_(u),0,NX-2);return Mathf.Lerp(l[i],l[i+1],Mathf.Clamp01(u-i));}
  // Half its width at z and that height.
  public float Side(float z,float y){if(!Seen)return Half;float q=At(side,fz,fy,(z-Rear+Fine)/Fine,Mathf.Max(0f,y)/Fine);return q<=No?Half-.1f:Mathf.Clamp(q,Half-.3f,Half+.12f);}
  // In words, for the garage.
  public string Tell(){if(!Seen)return "This model can't be read: the parts go where they do on most cars.";return (HasDeck?"A trunk lid":"No trunk lid: wings go on the roof")+", "+(HasHood?"a hood "+Mathf.RoundToInt((HoodFront-HoodRear)*100f)+" cm long":"no hood to speak of")+", "+PanelText.Many(Tyres.Length,"wheel")+", sills "+Mathf.RoundToInt(SillLow*100f)+" cm above the road.";}
 }

 // A part laid onto a car: first where its kind belongs, then every point of it moved with the surface it lies on.
 public static class RmFitter {
  public const int Follow=0,Stiff=1,Before=2; // how a kind sits: with the body's shape; as it was made, in the same place; where v25 put it (parts moved by hand back then)
  static float Clamp(float v,float a,float b){return v<a?a:v>b?b:v;}
  static float Ease(float t){t=Mathf.Clamp01(t);return t*t*(3f-2f*t);}
  // p: the part's points about its own middle, as they are made; they come back about the place that is returned, in metres, on the car. along, across: where the player
  // moved it (m), wide, big: how they sized it. (Up and tilt are done to the finished part.) piece: 0 the part, 1 a lip's canards, 2 the diffuser that comes with them.
  public static Vector3 Fit(int kind,int n,int piece,RmScan s,RmHull h,bool stiff,float along,float across,float wide,float big,Vector3[] p){if(piece==2)kind=RmKitBook.Under;bool old=n<=RmKitBook.Old(kind)||piece>0;switch(kind){
    case RmKitBook.Wing:case RmKitBook.Hood:case RmKitBook.Roof:return Above(kind,n,s,stiff,along,across,wide,big,p);
    case RmKitBook.Sides:{float a,b;RacerKits.Sill(h,out a,out b);Vector3 at=new Vector3(0f,s.SillLow+(old?.05f:.06f),(a+b)*.5f+along);float half=(a-b)*.5f,a2=99f,b2=-99f;for(int i=0;i<s.Tyres.Length;i++){Vector4 t=s.Tyres[i];if(t.z>0f)a2=Math.Min(a2,t.z-s.Gap[i]-.005f);else b2=Math.Max(b2,t.z+s.Gap[i]+.005f);}if(s.SillFront<90f){a2=Math.Min(a2,s.SillFront-.025f);b2=Math.Max(b2,s.SillRear+.025f);}if(a2>90f||b2<-90f||a2-b2<.4f){a2=a-.03f;b2=b+.03f;}at.z=(a2+b2)*.5f+along;float fit=(a2-b2)/(a-b);for(int i=0;i<p.Length;i++){Vector3 q=p[i];float x=Math.Abs(q.x)-h.Half,y=q.y*big,z=q.z*(old?half*2f:1f)*fit*big,w=stiff?h.Half:s.Side(Clamp(at.z+z,b2+.02f,a2-.02f),Math.Max(at.y+y,s.SillLow+.02f));p[i]=new Vector3((q.x<0f?-1f:1f)*(w+x*wide*big+across),y,z);}return at;}
    case RmKitBook.Arches:{Vector3 at=new Vector3(0f,.35f,along);for(int i=0;i<p.Length;i++){Vector3 q=p[i];int k=Wheel(s,q.x,q.z);if(k<0)continue;Vector4 t=s.Tyres[k];float x=Math.Abs(q.x)-h.Half,dy=q.y+.35f-t.y,dz=q.z-t.z,r=Mathf.Sqrt(dy*dy+dz*dz);if(r<.01f)continue;float gap=s.Gap[k],r2=(r+gap-(t.w*1.07f+.015f))*(1f+(big-1f)*.35f),look=Math.Max(r2,gap+.035f),w=stiff?h.Half:s.Side(t.z+dz/r*look+along,Math.Max(s.SillLow+.03f,t.y+dy/r*look));p[i]=new Vector3((q.x<0f?-1f:1f)*(w+x*wide*big+across),t.y+dy/r*r2-.35f,t.z+dz/r*r2);}return at;}
    case RmKitBook.Nose:case RmKitBook.Tail:case RmKitBook.Lip:case RmKitBook.Under:return End(kind,n,piece,old,s,h,stiff,along,across,wide,big,p);}return Vector3.zero;}
  static int Wheel(RmScan s,float x,float z){int best=-1;float d=9f;for(int i=0;i<s.Tyres.Length;i++){Vector4 t=s.Tyres[i];if(t.x<0f!=x<0f)continue;float q=Math.Abs(t.z-z);if(q<d){d=q;best=i;}}return best;}

  // On the hood, the roof or the tail.
  static Vector3 Above(int kind,int n,RmScan s,bool stiff,float along,float across,float wide,float big,Vector3[] p){Vector3 lo=p[0],hi=p[0];foreach(Vector3 q in p){lo=Vector3.Min(lo,q);hi=Vector3.Max(hi,q);}int fam=RmKitBook.Family(kind,n);float sx=big*wide,sz=big,z,z0,z1,feet=0f,pan;
   if(kind==RmKitBook.Wing){bool low=RmKitBook.Low(n),roof=RmKitBook.OnRoof(n);float edge=roof&&s.HasDeck?s.RoofRear+.03f:s.EdgeZ;pan=s.Panel(edge+.06f);sx*=low?pan*1.94f:roof?pan*1.9f:s.HasDeck?s.Half*1.86f:Math.Min(s.Half*1.86f,pan*2.1f);z=edge+(low?.012f:roof?.1f:n==5||fam==3?.4f:.24f);z0=edge+.012f;z1=roof||!s.HasDeck?s.RoofFront:edge+1.2f;feet=low?0f:roof?.045f:.12f;}
   else if(kind==RmKitBook.Hood){z0=s.HoodRear+.05f;z1=s.HoodFront-.05f;float room=z1-z0,len=(hi.z-lo.z)*sz,k=len>room?Math.Max(.4f,room/len):1f;sz*=k;sx*=Mathf.Lerp(1f,k,.6f);pan=s.Panel((z0+z1)*.5f,.1f);float w=Math.Max(-lo.x,hi.x)*sx;if(w>pan*.94f)sx*=pan*.94f/w;len=(hi.z-lo.z)*sz;z=fam==2?z0-lo.z*sz:(z0+z1)*.5f+(room-len)*.08f-(lo.z+hi.z)*.5f*sz;feet=RmKitBook.Blows(n)?.03f:0f;z0-=.03f;z1+=.03f;}
   else{z0=s.RoofRear+.02f;z1=s.RoofFront-.02f;if(z1<z0+.1f){z1=(z0+z1)*.5f+.05f;z0=z1-.1f;}float room=z1-z0,len=(hi.z-lo.z)*sz;bool unit=!(n==1||fam==0||fam==3||fam==4||fam>5);pan=s.Panel((z0+z1)*.5f,.1f);if(unit)sx*=Clamp(pan*1.84f,.7f,1.5f);else{float w=Math.Max(-lo.x,hi.x)*sx;if(w>pan*.95f)sx*=pan*.95f/w;}if(len>room*1.1f&&n!=4){float k=Math.Max(.5f,room*1.1f/len);sz*=k;if(!unit)sx*=Mathf.Lerp(1f,k,.5f);}
    z=RmKitBook.Lamps(n)?z1-.03f:n==1||fam==0||fam>5?Mathf.Lerp(z1,z0,.34f):fam==4?z0-lo.z*sz+.02f:fam==5?z0+.06f:(z0+z1)*.5f;if(n==1||fam==0||fam>5)z=Clamp(z,z0-lo.z*sz,Math.Max(z0-lo.z*sz,z1-hi.z*sz));feet=n==1||fam==0||fam>=4?0f:.03f;}
   z+=along;Vector3 at=new Vector3(across,0f,z);float seat=Clamp(z,z0,z1),y0=s.Top(across,seat);if(feet>0f&&kind==RmKitBook.Roof)for(int i=0;i<=4;i++)y0=Math.Max(y0,s.Top(across,Clamp(Mathf.Lerp(z+lo.z*sz*.8f,z+hi.z*sz*.8f,i*.25f),z0,z1)));if(kind==RmKitBook.Wing&&s.HasDeck&&!RmKitBook.OnRoof(n)||kind==RmKitBook.Wing&&!s.HasDeck)y0=Math.Max(y0,s.EdgeY-.01f); /* (a pickup: over its bed, not down in it) */at.y=y0-.004f;bool bends=kind==RmKitBook.Wing&&RmKitBook.Low(n);
   for(int i=0;i<p.Length;i++){Vector3 q=new Vector3(p[i].x*sx,p[i].y*big,p[i].z*sz);if(!stiff){float x=Math.Min(Math.Abs(q.x+across),pan+Math.Abs(across)),b=bends?s.Bend(x):0f;q.z+=b;float d=Clamp(s.Top(Math.Min(x,s.Half*.96f),Clamp(z+q.z,z0+b,Math.Max(z0+b,z1)))-y0,-.6f,.3f),w=feet<=0f?1f:1f-Ease((q.y+.002f)/(feet*big));q.y+=d*w;}p[i]=q;}return at;}

  // Round the nose or the tail.
  static Vector3 End(int kind,int n,int piece,bool old,RmScan s,RmHull h,bool stiff,float along,float across,float wide,float big,Vector3[] p){bool rear=kind==RmKitBook.Tail||kind==RmKitBook.Under;float e=rear?-1f:1f,low=rear?s.TailLow:s.NoseLow,end=rear?h.Rear:h.Front,mouth=s.Mouth(rear)+.02f-e*end;bool bumper=kind==RmKitBook.Nose||kind==RmKitBook.Tail;Vector3 at=new Vector3(across,kind==RmKitBook.Lip?low-(old?.088f:.004f):kind==RmKitBook.Under?low+(old?-.06f:.03f):low-.012f,end+along);
   if(kind==RmKitBook.Under){float d=0f;if(!stiff){d=99f;for(int i=0;i<=5;i++)d=Math.Min(d,e*(s.End(true,s.Half*.13f*i,low+.05f)-h.Rear));d=Clamp(d,-.4f,0f);}for(int i=0;i<p.Length;i++){Vector3 q=p[i];p[i]=new Vector3(q.x*(old?h.Half*1.8f:1f)*wide*big,q.y*big,(q.z*e*big+d)*e);}return at;}
   for(int i=0;i<p.Length;i++){Vector3 q=p[i];if(old)q.x*=h.Half*2f*(piece==1?.985f:.97f);float x=Math.Abs(q.x),u=Math.Min(x,h.Half),flat=old?0f:e*(h.At(rear,u)-end),o=e*q.z-flat,y=q.y*big,wy=at.y+y;if(stiff){p[i]=new Vector3(q.x*wide*big,y,(flat+o*big)*e);continue;}
    if(kind==RmKitBook.Lip){float up=Clamp(s.Low(false,Math.Min(x,h.Half*.93f))-low,-.05f,.14f);if(piece!=1)y+=up;wy=Math.Max(at.y+y,s.Low(false,x)+.03f);}
    float d=Clamp(e*(s.End(rear,u,Math.Max(wy,low+.03f))-end)-flat,-.42f,.06f),z=flat+d+o*big,nx=x;if(bumper)z+=.008f+.014f*Ease((x/h.Half-.7f)/.2f);if(x>h.Half*.9f){float w=Ease((x/h.Half-.9f)/.08f),side=s.Side(end+e*Math.Min(z,-.03f),Math.Max(wy,s.SillLow+.03f));nx=x+(side-h.Half+(bumper?.016f:.004f))*w;z=Math.Max(z,mouth);}
    p[i]=new Vector3((q.x<0f?-1f:1f)*nx*wide*big,y,z*e);}return at;}
 }
}
