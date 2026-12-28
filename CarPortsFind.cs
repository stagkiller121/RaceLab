using System;
using System.Collections.Generic;
using UnityEngine;
namespace CitiesStreetRacing {
 // One thing found on a model: a tail pipe, a lamp. In the model's own metres, +z the nose.
 public struct Port {public Vector3 At;public float Wide,High,Score;public Port(Vector3 at,float w,float h,float s){At=at;Wide=w;High=h;Score=s;}}
 // What is read of a model on the main thread, so that the looking can be done on another one.
 public sealed class PortsIn {public Vector3[] V;public Vector2[] Uv;public bool[] Wheel;public int[] T;public Color32[] Main,Lamp;public int MainN,LampN;public bool Turned;public Vector3[] Maker;} // Turned: the pictures were read upside down. Maker: his own two headlights, to tell that by (null: no need, or none)
 public sealed class PortsOut {public Port[] Pipes=new Port[0],Head=new Port[0],Tail=new Port[0];public float Edge=.3f,Rear,Front;public string How="";public int Vote;} // Vote: 1 the pictures are the right way up, -1 upside down, 0 can't tell
 // Looks at a model from behind and from the front, as a small picture, and finds the lamps and the tail pipes. No Unity calls: runs on any thread.
 public static class CarPortsFind {
  public const float Px=.0115f,X0=-1.38f,Y0=.03f;public const int W=240,H=136;
  public sealed class Pic {public float[] D=new float[W*H];public int[] T=new int[W*H];public Color32[] C=new Color32[W*H];public float[] L=new float[W*H],M=new float[W*H];public float End;public int Sg;
   public Vector3 At(float x,float y,float d){return new Vector3(X0+(x+.5f)*Px,Y0+(y+.5f)*Px,(End+d)*Sg);}}
  static Color32 Look(PortsIn m,Color32[] p,int n,float u,float v){u-=Mathf.Floor(u);v-=Mathf.Floor(v);int x=(int)(u*n),y=(int)(v*n);if(x>=n)x=n-1;if(y>=n)y=n-1;if(m.Turned)y=n-1-y;return p[y*n+x];}
  // The model from behind (sg 1) or from the front (sg -1): how deep, what colour, how much lamp.
  public static Pic Draw(PortsIn m,int sg,float deep){Pic g=new Pic{Sg=sg,End=1e9f};Vector3[] v=m.V;for(int i=0;i<v.Length;i++)if(!m.Wheel[i])g.End=Math.Min(g.End,v[i].z*sg);for(int i=0;i<W*H;i++){g.D[i]=9f;g.T[i]=-1;}
   for(int t=0;t+2<m.T.Length;t+=3){int ia=m.T[t],ib=m.T[t+1],ic=m.T[t+2];Vector3 a=v[ia],b=v[ib],c=v[ic];float ax=(a.x-X0)/Px-.5f,ay=(a.y-Y0)/Px-.5f,bx=(b.x-X0)/Px-.5f,by=(b.y-Y0)/Px-.5f,cx=(c.x-X0)/Px-.5f,cy=(c.y-Y0)/Px-.5f,ar=(bx-ax)*(cy-ay)-(by-ay)*(cx-ax);
    if(ar*sg>=-1e-6f)continue;float az=a.z*sg-g.End,bz=b.z*sg-g.End,cz=c.z*sg-g.End;if(Math.Min(az,Math.Min(bz,cz))>deep)continue;
    int y0=Math.Max(0,(int)Math.Ceiling(Math.Min(ay,Math.Min(by,cy)))),y1=Math.Min(H-1,(int)Math.Floor(Math.Max(ay,Math.Max(by,cy)))),x0=Math.Max(0,(int)Math.Ceiling(Math.Min(ax,Math.Min(bx,cx)))),x1=Math.Min(W-1,(int)Math.Floor(Math.Max(ax,Math.Max(bx,cx))));
    for(int y=y0;y<=y1;y++)for(int x=x0;x<=x1;x++){float wb=((x-ax)*(cy-ay)-(y-ay)*(cx-ax))/ar,wc=((bx-ax)*(y-ay)-(by-ay)*(x-ax))/ar,wa=1f-wb-wc;if(wa<-1e-4f||wb<-1e-4f||wc<-1e-4f)continue;float d=wa*az+wb*bz+wc*cz;int k=y*W+x;if(d>=g.D[k])continue;g.D[k]=d;g.T[k]=t;}}
   for(int y=0;y<H;y++)for(int x=0;x<W;x++){int k=y*W+x,t=g.T[k];if(t<0)continue;int ia=m.T[t],ib=m.T[t+1],ic=m.T[t+2];Vector3 a=v[ia],b=v[ib],c=v[ic];float px=X0+(x+.5f)*Px,py=Y0+(y+.5f)*Px,ar=(b.x-a.x)*(c.y-a.y)-(b.y-a.y)*(c.x-a.x),wb=((px-a.x)*(c.y-a.y)-(py-a.y)*(c.x-a.x))/ar,wc=((b.x-a.x)*(py-a.y)-(b.y-a.y)*(px-a.x))/ar,wa=1f-wb-wc,u=wa*m.Uv[ia].x+wb*m.Uv[ib].x+wc*m.Uv[ic].x,w=wa*m.Uv[ia].y+wb*m.Uv[ib].y+wc*m.Uv[ic].y;
    if(m.Main!=null){float ux=Px*.25f*((c.y-a.y)*(m.Uv[ib].x-m.Uv[ia].x)-(b.y-a.y)*(m.Uv[ic].x-m.Uv[ia].x))/ar,uy=Px*.25f*((b.x-a.x)*(m.Uv[ic].x-m.Uv[ia].x)-(c.x-a.x)*(m.Uv[ib].x-m.Uv[ia].x))/ar,wx=Px*.25f*((c.y-a.y)*(m.Uv[ib].y-m.Uv[ia].y)-(b.y-a.y)*(m.Uv[ic].y-m.Uv[ia].y))/ar,wy=Px*.25f*((b.x-a.x)*(m.Uv[ic].y-m.Uv[ia].y)-(c.x-a.x)*(m.Uv[ib].y-m.Uv[ia].y))/ar;Color32 p=Look(m,m.Main,m.MainN,u+ux+uy,w+wx+wy),q=Look(m,m.Main,m.MainN,u-ux+uy,w-wx+wy),r=Look(m,m.Main,m.MainN,u+ux-uy,w+wx-wy),z=Look(m,m.Main,m.MainN,u-ux-uy,w-wx-wy);g.C[k]=new Color32((byte)((p.r+q.r+r.r+z.r)/4),(byte)((p.g+q.g+r.g+z.g)/4),(byte)((p.b+q.b+r.b+z.b)/4),255);}if(m.Lamp!=null){Color32 l=Look(m,m.Lamp,m.LampN,u,w);g.L[k]=Mathf.Clamp01(l.b/255f*2.2f-1.2f);g.M[k]=l.g/255f;}}
   return g;}
  static float Lum(Color32 c){return (c.r*.3f+c.g*.59f+c.b*.11f);}
  static bool Red(Color32 c){return c.r>70&&c.r>1.55f*c.g&&c.r>1.45f*c.b;}
  // Patches of pixels that belong together.
  public struct Patch {public int N,X0,X1,Y0,Y1;public float X,Y,D,Sum;public List<int> At;}
  static List<Patch> Patches(bool[] on,Pic g,float[] weight,int least){List<Patch> o=new List<Patch>();int[] st=new int[W*H];bool[] seen=new bool[W*H];for(int s=0;s<W*H;s++){if(!on[s]||seen[s])continue;int n=0;st[n++]=s;seen[s]=true;Patch p=new Patch{X0=W,Y0=H,X1=-1,Y1=-1,D=9f,At=new List<int>()};
     while(n>0){int k=st[--n],x=k%W,y=k/W;float w=weight==null?1f:weight[k];p.N++;p.X+=x*w;p.Y+=y*w;p.Sum+=w;p.D=Math.Min(p.D,g.D[k]);p.At.Add(k);if(x<p.X0)p.X0=x;if(x>p.X1)p.X1=x;if(y<p.Y0)p.Y0=y;if(y>p.Y1)p.Y1=y;
      for(int j=0;j<4;j++){int xx=x+(j==0?1:j==1?-1:0),yy=y+(j==2?1:j==3?-1:0),q=yy*W+xx;if(xx<0||yy<0||xx>=W||yy>=H||seen[q]||!on[q])continue;seen[q]=true;st[n++]=q;}}
     if(p.N>=least&&p.Sum>0f){p.X/=p.Sum;p.Y/=p.Sum;o.Add(p);}}return o;}
  // Lamps: what the illumination map lights up, by the shader's own rule. Left and right are weighed apart and then made even.
  static Port[] Lamps(Pic g,bool rear,out string how){bool[] on=new bool[W*H];float[] w=new float[W*H];how="map";
   for(int pass=0;pass<4;pass++){int n=0;for(int k=0;k<W*H;k++){on[k]=false;if(g.T[k]<0)continue;float y=Y0+(k/W)*Px;if(y<.25f)continue;Color32 c=g.C[k];float s;
      if(rear)s=pass==0?(Red(c)?g.L[k]:0f):pass==1?g.L[k]:pass==2?(Red(c)&&g.M[k]<.4f?1f:0f):0f;else s=pass==0?(Red(c)?0f:g.L[k]):pass==1?g.L[k]:0f;
      if(s>.2f){on[k]=true;w[k]=s;n++;}}
     if(n<14)continue;Port l=Side(g,on,w,-1),r=Side(g,on,w,1);if(l.Score<=0f&&r.Score<=0f)continue;
     if(l.Score>0f&&r.Score>0f){float miss=Mathf.Abs(l.At.x+r.At.x)+Mathf.Abs(l.At.y-r.At.y);if(miss>.3f){if(l.Score>r.Score)r=Mirror(l);else l=Mirror(r);}else{float x=(r.At.x-l.At.x)*.5f,y=(r.At.y+l.At.y)*.5f,z=(r.At.z+l.At.z)*.5f;l.At=new Vector3(-x,y,z);r.At=new Vector3(x,y,z);}}else if(l.Score>0f)r=Mirror(l);else l=Mirror(r);
     if(r.At.x<.2f)continue;how=pass==0?"map":pass==1?"map, any colour":"red paint";return new[]{l,r};}
   how="none";return new Port[0];}
  static Port Mirror(Port p){p.At.x=-p.At.x;return p;}
  // The strongest patch of one side with the ones near it.
  static Port Side(Pic g,bool[] on,float[] w,int side){bool[] a=new bool[W*H];for(int k=0;k<W*H;k++)a[k]=on[k]&&((X0+(k%W+.5f)*Px)*side>.12f);List<Patch> p=Patches(a,g,w,3);if(p.Count==0)return new Port();int best=0;for(int i=1;i<p.Count;i++)if(p[i].Sum>p[best].Sum)best=i;Patch b=p[best];float s=0f,x=0f,y=0f,d=0f;int x0=W,x1=0,y0=H,y1=0;
   foreach(Patch q in p){if(Mathf.Abs(q.X-b.X)*Px>.3f||Mathf.Abs(q.Y-b.Y)*Px>.16f)continue;x+=q.X*q.Sum;y+=q.Y*q.Sum;d+=q.D*q.Sum;s+=q.Sum;x0=Math.Min(x0,q.X0);x1=Math.Max(x1,q.X1);y0=Math.Min(y0,q.Y0);y1=Math.Max(y1,q.Y1);}
   return s<5f?new Port():new Port(g.At(x/s,y/s,d/s),(x1-x0+1)*Px,(y1-y0+1)*Px,s);}

  // Tail pipes. Three ways of being one: a small separate tube at the tail; a dark hole with a brighter rim in the picture; a hole in the shape itself. A pair that mirrors counts for more.
  static List<Port> Tubes(PortsIn m,Pic g){List<Port> o=new List<Port>();int n=m.V.Length;int[] up=new int[n];Dictionary<long,int> weld=new Dictionary<long,int>(n);for(int i=0;i<n;i++){Vector3 a=m.V[i];long k=((long)Mathf.RoundToInt(a.x*1000f)+100000)*1000003L*1000003L+((long)Mathf.RoundToInt(a.y*1000f)+100000)*1000003L+Mathf.RoundToInt(a.z*1000f)+100000;int at;if(weld.TryGetValue(k,out at))up[i]=at;else{weld[k]=i;up[i]=i;}}
   for(int t=0;t+2<m.T.Length;t+=3){int a=Root(up,m.T[t]),b=Root(up,m.T[t+1]);if(a!=b)up[b]=a;int c=Root(up,m.T[t+2]);if(c!=a)up[c]=a;}
   Dictionary<int,int> id=new Dictionary<int,int>();List<Vector3> lo=new List<Vector3>(),hi=new List<Vector3>();List<float> area=new List<float>(),wall=new List<float>(),lum=new List<float>(),sat=new List<float>();List<int> cnt=new List<int>();List<bool> wh=new List<bool>();int[] of=new int[m.T.Length/3];float tall=0f;
   for(int t=0;t+2<m.T.Length;t+=3){int r=Root(up,m.T[t]),j;if(!id.TryGetValue(r,out j)){j=id.Count;id[r]=j;lo.Add(Vector3.one*9f);hi.Add(Vector3.one*-9f);area.Add(0f);wall.Add(0f);lum.Add(0f);sat.Add(0f);cnt.Add(0);wh.Add(false);}of[t/3]=j;Vector3 a=m.V[m.T[t]],b=m.V[m.T[t+1]],c=m.V[m.T[t+2]],q=Vector3.Cross(b-a,c-a);float s=q.magnitude;lo[j]=Vector3.Min(lo[j],Vector3.Min(a,Vector3.Min(b,c)));hi[j]=Vector3.Max(hi[j],Vector3.Max(a,Vector3.Max(b,c)));area[j]+=s;if(Mathf.Abs(q.z)<.45f*s)wall[j]+=s;cnt[j]++;if(m.Wheel[m.T[t]])wh[j]=true;tall=Math.Max(tall,hi[j].y);
    if(m.Main!=null){Vector2 u=(m.Uv[m.T[t]]+m.Uv[m.T[t+1]]+m.Uv[m.T[t+2]])/3f;Color32 k=Look(m,m.Main,m.MainN,u.x,u.y);lum[j]+=s*Lum(k);sat[j]+=s*(Math.Max(k.r,Math.Max(k.g,k.b))-Math.Min(k.r,Math.Min(k.g,k.b)));}}
   Vector3[] rl=new Vector3[lo.Count],rh=new Vector3[lo.Count];for(int j=0;j<lo.Count;j++){rl[j]=Vector3.one*9f;rh[j]=Vector3.one*-9f;}
   for(int t=0;t+2<m.T.Length;t+=3){int j=of[t/3];for(int i=0;i<3;i++){Vector3 a=m.V[m.T[t+i]];if(a.z<lo[j].z+.025f){rl[j]=Vector3.Min(rl[j],a);rh[j]=Vector3.Max(rh[j],a);}}}
   for(int j=0;j<lo.Count;j++){if(wh[j]||cnt[j]<6||area[j]<=0f||lo[j].z-g.End>.45f)continue;Vector3 d=rh[j]-rl[j],D=hi[j]-lo[j],mid=(rh[j]+rl[j])*.5f;if(d.x<.025f||d.x>.3f||d.y<.025f||d.y>.17f||D.z<.02f||mid.y<.09f||mid.y>Math.Min(.62f,.42f*tall)||Mathf.Abs(mid.x)>1.05f)continue;float w=wall[j]/area[j],S=sat[j]/area[j];if(w<.35f||S>60f)continue;
    float asp=d.x/d.y;if(asp>3.2f||asp<.45f)continue;
    // seen from behind?
    int seen=0,all=0;for(int y=(int)((rl[j].y-Y0)/Px);y<=(int)((rh[j].y-Y0)/Px);y++)for(int x=(int)((rl[j].x-X0)/Px);x<=(int)((rh[j].x-X0)/Px);x++){if(x<0||y<0||x>=W||y>=H)continue;all++;int t=g.T[y*W+x];if(t<0||of[t/3]==j||g.D[y*W+x]>lo[j].z-g.End-.01f)seen++;}
    if(all==0||seen<all*.4f)continue;
    float sc=.45f+.35f*w+.2f*seen/all+(D.z>.06f?.15f:0f)+(asp<2.4f&&asp>.7f?.1f:0f)-(lo[j].z-g.End>.3f?.2f:0f)-(mid.y>.5f?.25f:0f);o.Add(new Port(new Vector3(mid.x,mid.y,lo[j].z),d.x,d.y,sc));}
   return o;}
  static int Root(int[] up,int i){while(up[i]!=i){up[i]=up[up[i]];i=up[i];}return i;}
  // Brightness as an eye sees it (even steps of light), against the mean around it: a pipe in a black bumper is as plain as one in a white one.
  static float[] Eye(Pic g){float[] v=new float[W*H];for(int k=0;k<W*H;k++)v[k]=g.T[k]<0?0f:Mathf.Log((Lum(g.C[k])+14f)/14f);return v;}
  static float[] Around(float[] v,Pic g,int rx,int ry){double[] s=new double[(W+1)*(H+1)];int[] n=new int[(W+1)*(H+1)];for(int y=0;y<H;y++)for(int x=0;x<W;x++){int k=y*W+x,q=(y+1)*(W+1)+x+1;bool on=g.T[k]>=0&&g.D[k]<.5f;s[q]=s[q-1]+s[q-W-1]-s[q-W-2]+(on?v[k]:0f);n[q]=n[q-1]+n[q-W-1]-n[q-W-2]+(on?1:0);}
   float[] o=new float[W*H];for(int y=0;y<H;y++)for(int x=0;x<W;x++){int x0=Math.Max(0,x-rx),x1=Math.Min(W,x+rx+1),y0=Math.Max(0,y-ry),y1=Math.Min(H,y+ry+1),a=y1*(W+1)+x1,b=y0*(W+1)+x1,c=y1*(W+1)+x0,d=y0*(W+1)+x0;int m=n[a]-n[b]-n[c]+n[d];o[y*W+x]=m>0?(float)((s[a]-s[b]-s[c]+s[d])/m):0f;}return o;}
  static List<Port> Holes(Pic g){List<Port> o=new List<Port>();int top=(int)((.62f-Y0)/Px);float[] l=Eye(g),mean=Around(l,g,12,8);
   // four looks: darker than around it; inside a rim brighter than around it; plainly black; deeper than around it
   for(int pass=0;pass<4;pass++){bool[] on=new bool[W*H];for(int y=1;y<top;y++)for(int x=1;x<W-1;x++){int k=y*W+x;if(g.T[k]<0||g.D[k]>.5f&&pass<3||Mathf.Abs(X0+x*Px)>1.02f||Red(g.C[k]))continue;
      if(pass==0)on[k]=l[k]<mean[k]-.12f;else if(pass==1)on[k]=l[k]<mean[k]+.12f;else if(pass==2)on[k]=l[k]<1.1f;else{float near=-1f;for(int j=0;j<8;j++){int xx=x+(j==0||j==4||j==5?7:j==1||j==6||j==7?-7:0),yy=y+(j==2||j==4||j==6?6:j==3||j==5||j==7?-6:0);if(xx<0||yy<0||xx>=W||yy>=H)continue;near=Math.Max(near,g.D[yy*W+xx]);}on[k]=near>=0f&&near<.4f&&g.D[k]>near+.035f;}}
    foreach(Patch p in Patches(on,g,null,6)){int w=p.X1-p.X0+1,h=p.Y1-p.Y0+1;if(w<3||h<3||w>24||h>13||p.N<.5f*w*h)continue;float asp=w/(float)h;if(asp>3.4f||asp<.55f)continue;
      float mid0=Mathf.Abs(X0+((p.X0+p.X1)*.5f+.5f)*Px);float inside=0f;foreach(int k in p.At)inside+=l[k];inside/=p.N;int rim=0,rings=0;float gain=0f,cx=(p.X0+p.X1)*.5f,cy=(p.Y0+p.Y1)*.5f,z=0f;int zn=0;
      for(int j=0;j<16;j++){float a=j*Mathf.PI/8f,ca=Mathf.Cos(a),sa=Mathf.Sin(a),best=-9f,far=-9f;for(int r=1;r<=6;r++){int x=Mathf.RoundToInt(cx+ca*(w*.5f+r)),y=Mathf.RoundToInt(cy+sa*(h*.5f+r));if(x<0||y<0||x>=W||y>=H)continue;int k=y*W+x;if(g.T[k]<0)continue;if(r<=3){if(g.D[k]<.6f&&r<3){z+=g.D[k];zn++;}best=Math.Max(best,pass<3?l[k]-inside:g.D[k]<p.D-.02f?.6f:-1f);}else if(r>=5)far=Math.Max(far,l[k]-inside);}
       if(best>.22f){rim++;gain+=best;if(far>-9f&&far<best*.6f)rings++;}}
      if(rim<9||mid0>.82f)continue;gain/=rim;float ring=rings/(float)rim,high=Y0+(cy+.5f)*Px,mid=Mathf.Abs(X0+(cx+.5f)*Px);if(high<.1f)continue;
      // a letter of the number plate is dark with a rim as well
      if(mid<.36f&&high>.33f&&pass<3&&(w<9||g.At(cx,cy,0f).y>.5f))continue;
      float sc=.1f+.022f*rim+.4f*ring+Mathf.Clamp01(gain/.9f)*.22f+(h>=4&&h<=10?.1f:0f)+(asp<2.6f?.05f:0f)-(high>.52f?.35f:high>.45f?.15f:0f)-(p.N<12?.15f:0f)+(pass==3?.1f:0f)-(mid>.9f?.2f:0f);
      o.Add(new Port(g.At(cx,cy,zn>0?z/zn:p.D),(w+2)*Px,(h+2)*Px,sc));}}
   return o;}
  // The lower edge of the bodywork at the tail: pipes sit within a hand of it.
  public static float Edge(Pic g,int side){float s=0f;int n=0;for(int x=0;x<W;x++){float X=X0+(x+.5f)*Px;if(side!=0&&X*side<0f||Mathf.Abs(X)<.25f||Mathf.Abs(X)>.6f)continue;for(int y=0;y<H*2/3;y++)if(g.T[y*W+x]>=0&&g.D[y*W+x]<.4f){s+=Y0+y*Px;n++;break;}}return n<5?.3f:s/n;}
  // Rims: an oval line brighter than what lies inside and outside of it, as a chrome tip is painted. Broken lines count by how much of them there is.
  static List<Port> Rims(Pic g){List<Port> o=new List<Port>();float[] l=Eye(g),mean=Around(l,g,12,8);bool[] ok=new bool[W*H];for(int k=0;k<W*H;k++)ok[k]=g.T[k]>=0&&g.D[k]<.5f;int bot=(int)((.09f-Y0)/Px),top=(int)((.56f-Y0)/Px);float[] ca=new float[16],sa=new float[16];for(int j=0;j<16;j++){ca[j]=Mathf.Cos(j*Mathf.PI/8f);sa[j]=Mathf.Sin(j*Mathf.PI/8f);}
   List<Rim> all=new List<Rim>();foreach(float w in new[]{5f,6.5f,8f,10f,12f,14.5f,17f,20f})foreach(float asp in new[]{1f,1.45f,2.1f,2.9f}){float h=w/asp;if(h<4f||h>11f)continue;for(int y=bot;y<top;y+=2)for(int x=(y>>1)&1;x<W;x+=2){float s=OneRim(g,l,mean,ok,ca,sa,x,y,w,h,9);if(s>.44f)all.Add(new Rim{X=x,Y=y,W=w,H=h,S=s});}}
   all.Sort((p,q)=>q.S.CompareTo(p.S));List<Rim> kept=new List<Rim>();foreach(Rim p in all){bool had=false;foreach(Rim q in kept)if(Mathf.Abs(p.X-q.X)<(p.W+q.W)*.42f&&Mathf.Abs(p.Y-q.Y)<(p.H+q.H)*.45f){had=true;break;}if(!had)kept.Add(p);if(kept.Count>=24)break;}
   foreach(Rim q in kept){Rim p=q;for(int y=q.Y-1;y<=q.Y+1;y++)for(int x=q.X-1;x<=q.X+1;x++){float s=OneRim(g,l,mean,ok,ca,sa,x,y,q.W,q.H,7);if(s>p.S||p.S==q.S&&s>=p.S-.001f){p.X=x;p.Y=y;p.S=s;}}if(p.S>.55f)o.Add(new Port(g.At(p.X,p.Y,g.D[p.Y*W+p.X]),(p.W+1f)*Px,(p.H+1f)*Px,p.S));}return o;}
  struct Rim {public int X,Y;public float W,H,S;}
  static float OneRim(Pic g,float[] l,float[] mean,bool[] ok,float[] ca,float[] sa,int x,int y,float w,float h,int gaps){if(x<0||y<0||x>=W||y>=H)return 0f;int k=y*W+x;float X=Mathf.Abs(X0+(x+.5f)*Px),rx=w*.5f,ry=h*.5f;if(X>.84f||!ok[k]||l[k]>mean[k]+.1f||X<.36f&&Y0+(y+.5f)*Px>.33f)return 0f;
   float inside=(l[k]*2f+At(l,ok,x+rx*.4f,y)+At(l,ok,x-rx*.4f,y))*.25f,gain=0f;int n=0,miss=0;
   for(int j=0;j<16;j++){float c=Math.Max(At(l,ok,x+ca[j]*rx,y+sa[j]*ry),Math.Max(At(l,ok,x+ca[j]*(rx-.8f),y+sa[j]*(ry-.8f)),At(l,ok,x+ca[j]*(rx+.8f),y+sa[j]*(ry+.8f)))),e=c-inside;if(e>.1f){float far=At(l,ok,x+ca[j]*(rx+3.2f),y+sa[j]*(ry+3.2f));e=Math.Min(e,far<-1f?.3f:c-far);}if(e>.1f){n++;gain+=Math.Min(e,.8f);}else if(++miss>gaps)return 0f;}
   gain/=n;return .12f+.036f*n+Mathf.Clamp01(gain/.55f)*.3f-(w<6f?.08f:0f);}
  // How much of a place is lamp or red glass: a round tail lamp has a rim too.
  static float Lit(Pic g,Port p){int n=0,on=0;for(int y=(int)((p.At.y-p.High*.5f-.01f-Y0)/Px);y<=(int)((p.At.y+p.High*.5f+.01f-Y0)/Px);y++)for(int x=(int)((p.At.x-p.Wide*.5f-.012f-X0)/Px);x<=(int)((p.At.x+p.Wide*.5f+.012f-X0)/Px);x++){if(x<0||y<0||x>=W||y>=H)continue;n++;int k=y*W+x;if(g.L[k]>.3f||Red(g.C[k]))on++;}return n==0?0f:on/(float)n;}
  static float At(float[] l,bool[] ok,float x,float y){int a=(int)(x+.5f),b=(int)(y+.5f);if(a<0||b<0||a>=W||b>=H)return -9f;int k=b*W+a;return ok[k]?l[k]:-9f;}
  public const float Enough=1.13f;
  public static Port[] Pipes(PortsIn m,Pic g,out string how){List<Port> a=Tubes(m,g),b=Holes(g);foreach(Port r in Rims(g)){int n=-1;for(int i=0;i<b.Count;i++)if(Near(b[i],r,.05f))n=i;if(n<0)b.Add(r);else{Port q=b[n].Score>r.Score?b[n]:r;q.Score=Math.Max(b[n].Score,r.Score)+.12f;b[n]=q;}}float edge=Edge(g,0);for(int i=b.Count-1;i>=0;i--)if(Lit(g,b[i])>.12f||Mathf.Abs(b[i].At.x)<.1f&&b[i].Wide<.115f)b.RemoveAt(i);List<Port> c=new List<Port>();foreach(Port p in a){Port q=p;foreach(Port h in b)if(Near(p,h,.05f)){q.Score+=.35f;break;}c.Add(q);}foreach(Port h in b){bool had=false;foreach(Port p in a)if(Near(p,h,.05f))had=true;if(!had){int same=-1;for(int i=0;i<c.Count;i++)if(Near(c[i],h,.05f))same=i;if(same>=0){if(h.Score>c[same].Score)c[same]=h;}else c.Add(h);}}
   // a small round thing in the very middle is a tow hitch or a camera
   for(int i=c.Count-1;i>=0;i--)if(Mathf.Abs(c[i].At.x)<.06f&&c[i].Wide<.09f)c.RemoveAt(i);
   int[] mate=new int[c.Count];for(int i=0;i<c.Count;i++){mate[i]=-1;float far=1e9f;for(int j=0;j<c.Count;j++){Port p=c[i],q=c[j];if(i==j||Mathf.Abs(p.At.x)<.12f)continue;float dx=Mathf.Abs(q.At.x+p.At.x),dy=Mathf.Abs(q.At.y-p.At.y);if(dx<.04f&&dy<.03f&&Mathf.Abs(p.Wide-q.Wide)<.05f&&dx+dy<far){far=dx+dy;mate[i]=j;}}}
   float[] sc=new float[c.Count];int best=-1;for(int i=0;i<c.Count;i++){float own=c[i].Score;if(mate[i]>=0)own=(own+c[mate[i]].Score)*.5f+.36f;sc[i]=own-Mathf.Clamp((c[i].At.y-edge-.2f)*3f,0f,.6f);if(best<0||sc[i]>sc[best])best=i;}
   if(best<0||sc[best]<Enough){how="none "+(best<0?"":sc[best].ToString("0.00"));return new Port[0];}
   // a pair is a pair: both sides the same. A single one may have a twin beside it.
   bool two=mate[best]>=0;List<Port> o=new List<Port>();List<int> by=new List<int>();for(int i=0;i<c.Count;i++)by.Add(i);by.Sort((x,y)=>sc[y].CompareTo(sc[x]));
   foreach(int i in by){if(o.Count>=(two?4:2)||sc[i]<sc[best]-.18f||(mate[i]>=0)!=two||Mathf.Abs(c[i].At.y-c[best].At.y)>.07f)continue;Port p=c[i];if(two){Port q=c[mate[i]];p.At=new Vector3((Mathf.Abs(p.At.x)+Mathf.Abs(q.At.x))*.5f,(p.At.y+q.At.y)*.5f,(p.At.z+q.At.z)*.5f);p.Wide=(p.Wide+q.Wide)*.5f;p.High=(p.High+q.High)*.5f;}else if(Mathf.Abs(p.At.x-c[best].At.x)>.3f)continue;
    bool dup=false;foreach(Port q in o)if(Mathf.Abs(p.At.x-q.At.x)<Math.Max(.06f,(p.Wide+q.Wide)*.4f))dup=true;if(dup)continue;p.Score=sc[i];o.Add(p);if(two){Port q=p;q.At.x=-p.At.x;o.Add(q);}}
   how=(two?"pair ":"one ")+sc[best].ToString("0.00");return o.ToArray();}
  static bool Near(Port a,Port b,float d){return Mathf.Abs(a.At.x-b.At.x)<d&&Mathf.Abs(a.At.y-b.At.y)<d;}
  // Some graphics cards could hand a picture back upside down. The maker's own headlights tell: they are where the lamps are seen one way up, and not the other.
  public static int Upright(PortsIn m,Vector3[] maker){if(maker==null||maker.Length!=2||m.Main==null||m.Lamp==null)return 0;bool was=m.Turned;string how;try{m.Turned=false;float a=Off(Lamps(Draw(m,-1,1.6f),false,out how),maker);m.Turned=true;return Vote(a,Off(Lamps(Draw(m,-1,1.6f),false,out how),maker));}finally{m.Turned=was;}}
  static float Off(Port[] p,Vector3[] maker){if(p.Length!=2)return 9f;float x=Mathf.Abs(p[1].At.x)-Mathf.Abs(maker[1].x),y=p[1].At.y-maker[1].y;return Mathf.Sqrt(x*x+y*y);}
  // up, turned: how far off the lamps are, either way (9: none found).
  public static int Vote(float up,float turned){return up<.2f&&turned>up+.25f?1:turned<.2f&&up>turned+.25f?-1:0;}
  public static PortsOut Find(PortsIn m){PortsOut o=new PortsOut();Pic back=Draw(m,1,1.3f),front=Draw(m,-1,1.6f);string a,b,c;o.Tail=Lamps(back,true,out a);o.Head=Lamps(front,false,out b);o.Pipes=Pipes(m,back,out c);o.Edge=Edge(back,0);o.Rear=back.End;o.Front=-front.End;o.How="tail "+a+"; head "+b+"; pipe "+c;if(m.Maker!=null)o.Vote=Upright(m,m.Maker);return o;}
 }
}
