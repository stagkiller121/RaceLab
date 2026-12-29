using System;
using System.Collections.Generic;
using System.Threading;
using UnityEngine;
namespace CitiesStreetRacing {
 // v26: the parts as the detector lays them on each car (RmScan.cs, RmFitter): a car's model is read once, away from the frame, and every part gets a
 // shape of its own for that model and for how the player moved it. Main thread, but for the reading.
 public static partial class RacerKits {
  // A model as read. Ready: both are there.
  sealed class Seen_ {public RmScan S;public RmHull H;public volatile bool Ready,Asked;public Vector3[] V;public int[] T;public Vector3 Size;public Vector4[] Tyres;}
  static readonly Dictionary<VehicleInfo,Seen_> seen=new Dictionary<VehicleInfo,Seen_>();static int reading;
  static void Read_(Seen_ s){try{s.H=RmHull.Of(s.V,s.T,s.Size,s.Tyres);s.S=RmScan.Of(s.V,s.T,s.H,s.Size,s.Tyres);}catch(Exception){s.H=RmHull.Of(null,null,s.Size,s.Tyres);s.S=RmScan.Of(null,null,s.H,s.Size,s.Tyres);}s.V=null;s.T=null;s.Ready=true;}
  // now: wait for it (the garage: a single car stands there). Else null until another thread has read it.
  static Seen_ SeenOf(VehicleInfo v,bool now){Seen_ s;if(!seen.TryGetValue(v,out s)){if(!now&&System.Threading.Thread.VolatileRead(ref reading)>1)return null;if(seen.Count>300)seen.Clear();s=new Seen_{Size=v.m_generatedInfo!=null?v.m_generatedInfo.m_size:new Vector3(1.8f,1.4f,4.4f),Tyres=v.m_generatedInfo!=null?v.m_generatedInfo.m_tyres:null};
    try{if(v.m_mesh!=null&&v.m_mesh.isReadable){s.V=v.m_mesh.vertices;s.T=v.m_mesh.triangles;}else if(v.m_lodMeshData!=null&&v.m_lodMeshData.m_vertices!=null){s.V=(Vector3[])v.m_lodMeshData.m_vertices.Clone();s.T=(int[])v.m_lodMeshData.m_triangles.Clone();}}catch(Exception){s.V=null;s.T=null;}seen[v]=s;}
   if(s.Ready)return s;if(now){if(!s.Asked){s.Asked=true;Read_(s);return s;}for(int i=0;i<400&&!s.Ready;i++)System.Threading.Thread.Sleep(1);return s.Ready?s:null;}
   if(!s.Asked){s.Asked=true;Interlocked.Increment(ref reading);if(!ThreadPool.QueueUserWorkItem(delegate{try{Read_(s);}finally{Interlocked.Decrement(ref reading);}})){Interlocked.Decrement(ref reading);Read_(s);return s;}}return null;}
  // What the detector says about a model, for the garage's page.
  internal static string TellOf(VehicleInfo v){try{Seen_ s=v==null?null:SeenOf(v,true);return s==null?"":s.S.Tell();}catch(Exception){return "";}}

  struct FitKey:IEquatable<FitKey> {public int Car,What,A,B;public bool Equals(FitKey o){return Car==o.Car&&What==o.What&&A==o.A&&B==o.B;}public override bool Equals(object o){return o is FitKey&&Equals((FitKey)o);}public override int GetHashCode(){return unchecked(((Car*486187739+What)*486187739+A)*486187739+B);}}
  sealed class Fitted_ {public Mesh M;public bool Dark,Bright,Shop;public float Used;public Vector3 At;}
  static readonly Dictionary<FitKey,Fitted_> fitted=new Dictionary<FitKey,Fitted_>();static readonly List<FitKey> worn=new List<FitKey>();static int fitFrame;static float fitSwept;
  static int Notch(float v){return Mathf.Clamp(Mathf.RoundToInt(v*500f),-500,500)+500;}
  // A part (piece: RmFitter.Fit) as it lies on this model; null while it isn't made (outside the garage one is made a frame). l null: as fitted.
  static Fitted_ FittedOf(int kind,int n,int piece,VehicleInfo v,Seen_ s,RmLook l,bool shop){int at=(int)Lk.Shift+kind*RmKitBook.Ways,a=500,x=500,w=500,b=500;bool stiff=false;if(l!=null){a=Notch(l.V[at]);x=Notch(l.V[at+2]);w=Notch(l.V[at+3]);b=Notch(l.V[at+4]);stiff=RmKitBook.Sits(l,kind)==RmFitter.Stiff;}
   FitKey key=new FitKey{Car=v.m_prefabDataIndex,What=((kind*256+n)*4+piece)*2+(stiff?1:0),A=a*1001+x,B=w*1001+b};Fitted_ q;float now=Time.realtimeSinceStartup;if(fitted.TryGetValue(key,out q)){q.Used=now;if(!shop)q.Shop=false;return q;}
   if(!shop){if(fitFrame==Time.frameCount)return null;fitFrame=Time.frameCount;}if(fitted.Count>(shop?90:400)&&now-fitSwept>1f)Wear(now);
   float along=(a-500)*.002f*RmKitBook.Reach(kind,0),across=(x-500)*.002f*RmKitBook.Reach(kind,2),wide=1f+(w-500)*.002f*RmKitBook.Reach(kind,3),big=1f+(b-500)*.002f*RmKitBook.Reach(kind,4);q=new Fitted_{Used=now,Shop=shop};
   if(n>RmKitBook.Old(kind)&&piece==0){MeshMaker k=Shape(kind,n,s.H);if(k==null)return null;Vector3[] p=k.Points;if(p.Length>0){q.At=RmFitter.Fit(kind,n,0,s.S,s.H,stiff,along,across,wide,big,p);k.Put(p);}q.M=k.Make();q.Dark=k.Of(1).Length>0;q.Bright=k.Of(2).Length>0;}
   else{Mesh m=OldMesh(kind,n,piece);if(m==null)return null;bool two=kind==RmKitBook.Sides&&n==1;Vector3[] o=m.vertices,p=o;if(kind==RmKitBook.Sides){p=new Vector3[two?o.Length*2:o.Length];float out_=s.H.Half+.015f;for(int i=0;i<o.Length;i++){Vector3 g=o[i];if(two){p[i]=new Vector3(out_+g.x,g.y,g.z);p[i+o.Length]=new Vector3(-out_+g.x,g.y,g.z);}else p[i]=new Vector3((g.x<0f?-1f:1f)*(out_+Math.Abs(g.x)-.5f),g.y,g.z);}}
    q.At=RmFitter.Fit(kind,n,piece,s.S,s.H,stiff,along,across,wide,big,p);if(kind==RmKitBook.Hood&&n==2)q.At.y-=.03f; /* (a supercharger comes up through the hood) */q.M=Again(m,p,two);q.Dark=m.subMeshCount>1;}
   fitted[key]=q;return q;}
  // The street racers' own shapes (made 1 m wide) for the player's first few of each kind.
  static Mesh OldMesh(int kind,int n,int piece){if(piece==2)return diffuser;if(piece==1)return canards;switch(kind){case RmKitBook.Wing:return WingMesh(n);case RmKitBook.Hood:return n==3?louvres:blowers[n==2?0:1];case RmKitBook.Lip:return splitPlate;case RmKitBook.Sides:return n==2?skirts:skirtBar;case RmKitBook.Roof:return n==1?roofScoop:n==2?lightBar:n==3?rack:board;}return null;}
  static Mesh Again(Mesh m,Vector3[] p,bool two){Vector3[] n=m.normals;Vector2[] uv=m.uv;if(two){n=Twice(n);uv=Twice(uv);}Mesh o=new Mesh();o.vertices=p;if(n.Length==p.Length)o.normals=n;if(uv.Length==p.Length)o.uv=uv;o.subMeshCount=m.subMeshCount;for(int i=0;i<m.subMeshCount;i++){int[] t=m.GetTriangles(i);if(two){int c=t.Length,half=p.Length/2;Array.Resize(ref t,c*2);for(int j=0;j<c;j++)t[c+j]=t[j]+half;}o.SetTriangles(t,i);}if(n.Length!=p.Length)o.RecalculateNormals();MeshMaker.Body_(o,p.Length);o.RecalculateBounds();return o;}
  static T[] Twice<T>(T[] a){T[] o=new T[a.Length*2];a.CopyTo(o,0);a.CopyTo(o,a.Length);return o;}
  // Shapes nobody wants any more: those of a part being moved about in the garage at once, others after 45 s (what a crash threw off is gone after 30).
  static void Wear(float now){fitSwept=now;worn.Clear();foreach(KeyValuePair<FitKey,Fitted_> p in fitted)if(now-p.Value.Used>(p.Value.Shop?1.5f:45f))worn.Add(p.Key);foreach(FitKey k in worn){if(fitted[k].M!=null)UnityEngine.Object.Destroy(fitted[k].M);fitted.Remove(k);}}
  static void ClearFitted(){foreach(Fitted_ q in fitted.Values)if(q.M!=null)UnityEngine.Object.Destroy(q.M);fitted.Clear();seen.Clear();}

  // ---- pipes and wheels: placed by the detector, their shapes as they are ----
  // Where n pipes come out: under the bumper's lower edge, flush with it.
  static void PipesAt(RmScan s,int n,Vector3[] into){for(int i=0;i<n;i++){float x=n==1?s.Half*.55f:(i%2==0?-1f:1f)*s.Half*(n==2?.55f:i<2?.62f:.44f),y=Mathf.Clamp(s.Low(true,x)+.02f,.14f,.62f);into[i]=new Vector3(x,y,Mathf.Min(s.End(true,x,y+.05f)+.01f,s.Rear+.35f));}}
  // The pipe along the right sill: its middle, and how long it is.
  static Vector3 SillPipe(Seen_ s,out float length){float a,b;Sill(s.H,out a,out b);if(s.S.SillFront<90f){a=Math.Min(a,s.S.SillFront);b=Math.Max(b,s.S.SillRear);}length=(a-b)*.86f;float z=(a+b)*.5f,y=s.S.SillLow+.025f;return new Vector3(s.S.Side(z,s.S.SillLow+.05f)+.012f,y,z);}
  // A wheel: how big, and how far out its middle is so that its face is flush with the body. half: half the wheel's width.
  public static void WheelAt(RmScan s,int i,float half,float grow,out float radius,out float out_){Vector4 t=s.Tyres[i];radius=Mathf.Clamp(t.w*grow,t.w*1.015f,Math.Max(t.w*1.015f,s.Gap[i]*.97f));out_=Math.Max(Math.Abs(t.x)-.04f,s.Face[i]+.012f-half);}
  static int WheelOf(RmScan s,Vector4 t){for(int i=0;i<s.Tyres.Length;i++)if(s.Tyres[i]==t)return i;return -1;}

  // ---- for moving a part by hand (GarageDesk.cs) ----
  // The middle of a part on the car, without lean and dents, and half its size. False: the car has none of this kind (or it can't be taken hold of).
  internal static bool PartBox(VehicleInfo v,RmLook l,int kind,out Vector3 mid,out Vector3 half){mid=half=Vector3.zero;int n=l.At((Lk)(RmLook.KitFrom+kind));if(failed||v==null||n<=0)return false;BuildOwn();Seen_ s=SeenOf(v,true);if(s==null)return false;Vector3 move,size;Quaternion turn;float spread;RmKitBook.Adjust(l,kind,out move,out turn,out size,out spread);
   if(kind==RmKitBook.Wheels){if(s.S.Tyres.Length==0)return false;float r=0f,z=0f;foreach(Vector4 t in s.S.Tyres){r=Math.Max(r,t.w);z=Math.Max(z,Math.Abs(t.z));}mid=new Vector3(0f,r,0f);half=new Vector3(s.S.Half,r,z+r);return true;}
   if(kind==RmKitBook.Pipes){if(n==4){float len;Vector3 p=SillPipe(s,out len);mid=new Vector3(0f,p.y,p.z)+move;half=new Vector3(p.x+spread,.05f,len*.5f);return true;}bool m;int c=RmKitBook.PipeSort(n,out m);c=c==3?4:c;if(c<=0)return false;PipeSpots(v,FitOf(v),c==4?3:c,ownTips,RmKitBook.Sits(l,kind)==RmFitter.Before?null:s.S);mid=new Vector3(c==1?ownTips[0].x+spread:0f,ownTips[0].y,ownTips[0].z)+move;half=new Vector3(c==1?.06f:m?.15f:Math.Abs(ownTips[0].x)+spread+.05f,.06f,.08f);return true;}
   Fitted_ q=FittedOf(kind,n,0,v,s,l,true);if(q==null||q.M==null)return false;Bounds b=q.M.bounds;mid=q.At+new Vector3(0f,move.y,0f)+b.center;half=b.extents;return true;}
 }
}
