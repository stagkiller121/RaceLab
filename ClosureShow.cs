using System;
using System.Collections.Generic;
using UnityEngine;
namespace CitiesStreetRacing {
 // v24: what closed roads look like (RoadClosure.cs): red and white barriers behind both kerbs of the course, and across the
 // mouth of every side street a row of them with a no-entry sign, a ROAD CLOSED board and amber lamps that blink. Built
 // once for each race, in stretches; far ones are not drawn.
 public sealed class ClosureShow:MonoBehaviour {
  const float Far=1600f,High=.85f,Top=.09f;const int Piece=45; // Piece: barrier pieces to a stretch
  sealed class Built {internal GameObject Root;internal readonly List<GameObject> Parts=new List<GameObject>();internal readonly List<Vector3> At=new List<Vector3>();internal readonly List<Mesh> Meshes=new List<Mesh>();}
  readonly Queue<Action> todo=new Queue<Action>(); // v32: the pieces of professional tracks still to be made
  readonly Dictionary<ClosedPlan,Built> built=new Dictionary<ClosedPlan,Built>();readonly List<ClosedPlan> gone=new List<ClosedPlan>();Material wall,sign,board,lamp,post;float look;ClosedPlan[] was;int errors;
  static Shader Find(params string[] names){foreach(string n in names){Shader s=Shader.Find(n);if(s!=null)return s;}return null;}
  void Update(){ClosedPlan[] now=RoadClosure.Published;if(now!=was){was=now;try{Change(now);}catch(Exception ex){if(errors++<5)Debug.LogError("[RaceLab] Closed roads, drawing them: "+ex);}}if(built.Count==0){todo.Clear();return;}
   {float t0=Time.realtimeSinceStartup;while(todo.Count>0&&Time.realtimeSinceStartup-t0<.004f){Action a=todo.Dequeue();try{a();}catch(Exception ex){if(errors++<5)Debug.LogError("[RaceLab] Professional track, a piece: "+ex);}}}
   if(lamp!=null)lamp.color=Mathf.Repeat(Time.time,1f)<.5f?new Color(1f,.62f,.08f,1f):new Color(.3f,.17f,.03f,1f);
   if(Time.time<look)return;look=Time.time+.4f;Camera c=Camera.main;if(c==null)return;Vector3 eye=c.transform.position;foreach(Built b in built.Values)for(int i=0;i<b.Parts.Count;i++){bool near=(b.At[i]-eye).sqrMagnitude<Far*Far;if(b.Parts[i].activeSelf!=near)b.Parts[i].SetActive(near);}}
  void Change(ClosedPlan[] now){gone.Clear();foreach(ClosedPlan p in built.Keys)if(Array.IndexOf(now,p)<0)gone.Add(p);foreach(ClosedPlan p in gone){Drop(built[p]);built.Remove(p);}foreach(ClosedPlan p in now)if(!built.ContainsKey(p)){Built b=new Built();built[p]=b;Build(p,b);}look=0f;}
  static void Drop(Built b){if(b.Root!=null)Destroy(b.Root);foreach(Mesh m in b.Meshes)if(m!=null)Destroy(m);}
  void OnDestroy(){foreach(Built b in built.Values)Drop(b);built.Clear();todo.Clear();ProShow.Forget();foreach(Material m in new[]{wall,sign,board,lamp,post})if(m!=null){if(m.mainTexture!=null)Destroy(m.mainTexture);Destroy(m);}}
  void Make(){if(wall!=null)return;Shader d=Find("Diffuse","Standard"),u=Find("Sprites/Default","Unlit/Color","Diffuse");wall=new Material(d){mainTexture=Stripes()};post=new Material(d){color=new Color(.42f,.44f,.46f)};board=new Material(d){mainTexture=Words()};sign=new Material(u){mainTexture=Disc()};lamp=new Material(u){color=new Color(1f,.62f,.08f,1f)};}
  void Build(ClosedPlan p,Built b){Make();b.Root=new GameObject("RaceLab closed roads");
   // along the course
   for(int i=0;i<p.Fence.Length;i+=Piece){ClosureMesh m=new ClosureMesh();for(int j=i;j<Math.Min(p.Fence.Length,i+Piece);j++)m.Barrier(p.Fence[j].A,p.Fence[j].B,p.Fence[j].Along,High,RoadClosure.Thick,Top);Put(b,m,wall);}
   if(p.Pro!=null)ProShow.Plan(p.Pro,(q,n,u,t,k,shadow)=>{if(b.Root==null)return;ClosureMesh m=new ClosureMesh(q,n,u,t);Put(b,m,k,shadow);},todo);
   // across the side streets
   for(int i=0;i<p.Mouths.Length;i+=12){ClosureMesh w=new ClosureMesh(),s=new ClosureMesh(),d=new ClosureMesh(),l=new ClosureMesh(),q=new ClosureMesh();
    for(int j=i;j<Math.Min(p.Mouths.Length,i+12);j++){ClosedMouth m=p.Mouths[j];Vector3 side=m.B-m.A;float wide=side.magnitude;if(wide<1f)continue;side/=wide;w.Row(m.A,m.B,High,RoadClosure.Thick,Top);Vector3 mid=(m.A+m.B)*.5f,o=m.Out;
     // the board and the sign over it, facing the traffic that comes along the side street
     w.Box(mid+Vector3.up*1.25f-o*.05f,side,Vector3.up,o,new Vector3(1.3f,.42f,.02f),true);d.Face(mid+Vector3.up*1.25f+o*.02f,Facing(o),Vector3.up,1.25f,.38f);foreach(float x in new[]{-1f,1f})q.Box(mid+side*(x*1.1f)+Vector3.up*.95f-o*.08f,side,Vector3.up,o,new Vector3(.04f,1f,.04f),false);
     s.Face(mid+Vector3.up*2.2f+o*.06f,Facing(o),Vector3.up,.5f,.5f);q.Box(mid+Vector3.up*1.6f-o*.04f,side,Vector3.up,o,new Vector3(.04f,1f,.04f),false);
     foreach(Vector3 e in new[]{m.A+side*.6f,mid-side*1.3f,mid+side*1.3f,m.B-side*.6f})l.Box(e+Vector3.up*(High+.12f),side,Vector3.up,o,new Vector3(.11f,.13f,.09f),false);}
    Put(b,w,wall);Put(b,s,sign);Put(b,d,board);Put(b,l,lamp);Put(b,q,post);}}
  static Vector3 Facing(Vector3 o){return new Vector3(-o.z,0f,o.x);} // the right hand of whoever reads what faces `o`
  void Put(Built b,ClosureMesh m,Material k){Put(b,m,k,k==wall);}
  void Put(Built b,ClosureMesh m,Material k,bool shadow){if(m.P.Count==0)return;Mesh h=m.Done();b.Meshes.Add(h);GameObject g=new GameObject("barriers");g.transform.SetParent(b.Root.transform,false);g.transform.position=m.Mid;g.AddComponent<MeshFilter>().sharedMesh=h;MeshRenderer r=g.AddComponent<MeshRenderer>();r.sharedMaterial=k;r.shadowCastingMode=shadow?UnityEngine.Rendering.ShadowCastingMode.On:UnityEngine.Rendering.ShadowCastingMode.Off;b.Parts.Add(g);b.At.Add(m.Mid);}
  static Texture2D Tex(int w,int h,Func<int,int,Color32> at,TextureWrapMode wrap){Texture2D t=new Texture2D(w,h,TextureFormat.RGBA32,true){wrapMode=wrap,filterMode=FilterMode.Bilinear,anisoLevel=4};Color32[] p=new Color32[w*h];for(int y=0;y<h;y++)for(int x=0;x<w;x++)p[y*w+x]=at(x,y);t.SetPixels32(p);t.Apply(true);return t;}
  internal static Texture2D Stripes(){return Tex(64,16,(x,y)=>x==0||x==32?new Color32(60,60,60,255):y<2?new Color32(90,90,88,255):x<32?new Color32(205,32,28,255):new Color32(236,236,230,255),TextureWrapMode.Repeat);}
  static Texture2D Disc(){return Tex(64,64,(x,y)=>{float dx=x-31.5f,dy=y-31.5f,r=Mathf.Sqrt(dx*dx+dy*dy);if(r>31f)return new Color32(255,255,255,0);if(r>28.5f)return new Color32(245,245,245,255);return Math.Abs(dy)<6f&&Math.Abs(dx)<21f?new Color32(245,245,245,255):new Color32(200,20,24,255);},TextureWrapMode.Clamp);}
  static Texture2D Words(){bool[,] on=ClosureSign.Draw("ROAD CLOSED",128,40);return Tex(128,40,(x,y)=>x<2||y<2||x>125||y>37?new Color32(20,20,20,255):on[x,y]?new Color32(15,15,15,255):new Color32(250,196,30,255),TextureWrapMode.Clamp);}
 }

 // A few letters, five by seven (what a sign needs), drawn as large as they fit in the middle of w by h points; y up.
 public static class ClosureSign {
  static readonly string[] font={"A0E11111F111111","C0F10101010100F","D1E11111111111E","E1F10101E10101F","L1010101010101F","O0E11111111110E","R1E11111E141211","S0F10100E01011E"}; // the letter, then seven rows of two hex digits, from the top
  public static bool[,] Draw(string s,int w,int h){bool[,] o=new bool[w,h];int k=Math.Max(1,Math.Min((w-8)/(s.Length*6-1),(h-8)/7)),x0=(w-(s.Length*6-1)*k)/2,y0=(h-7*k)/2;for(int c=0;c<s.Length;c++){string f=null;foreach(string g in font)if(g[0]==s[c])f=g;if(f==null)continue;for(int r=0;r<7;r++){int bits=Convert.ToInt32(f.Substring(1+r*2,2),16);for(int b=0;b<5;b++)if((bits&(16>>b))!=0)for(int j=0;j<k;j++)for(int i=0;i<k;i++)o[x0+(c*6+b)*k+i,y0+(6-r)*k+j]=true;}}return o;}
 }
 // A mesh in the making: barriers, boxes and faces in the city's own places (turned into places round its middle at the end).
 public sealed class ClosureMesh {
  public readonly List<Vector3> P=new List<Vector3>(),N=new List<Vector3>();public readonly List<Vector2> U=new List<Vector2>();public readonly List<int> T=new List<int>();public Vector3 Mid;
  public ClosureMesh(){}
  public ClosureMesh(List<Vector3> p,List<Vector3> n,List<Vector2> u,List<int> t){P=p;N=n;U=u;T=t;}
  void Quad(Vector3 a,Vector3 b,Vector3 c,Vector3 d,Vector3 n,Vector2 ua,Vector2 ub,Vector2 uc,Vector2 ud){int i=P.Count;P.Add(a);P.Add(b);P.Add(c);P.Add(d);for(int k=0;k<4;k++)N.Add(n);U.Add(ua);U.Add(ub);U.Add(uc);U.Add(ud);bool turn=Vector3.Dot(Vector3.Cross(b-a,c-a),n)<0f; /* (wound so that it is seen from where n points) */if(turn)T.AddRange(new[]{i,i+2,i+1,i,i+3,i+2});else T.AddRange(new[]{i,i+1,i+2,i,i+2,i+3});}
  // One piece of barrier from a to b: a wide foot, a narrow top, both long sides and the top; its stripes 2 m wide.
  public void Barrier(Vector3 a,Vector3 b,float along,float high,float thick,float top,bool ends=false){Vector3 d=b-a;float len=Mathf.Sqrt(d.x*d.x+d.z*d.z);if(len<.05f)return;Vector3 s=new Vector3(d.z/len,0f,-d.x/len),down=Vector3.up*.25f,up=Vector3.up*high;float u=along/4f,v=(along+len)/4f;
   for(int k=-1;k<=1;k+=2){Vector3 f=s*(k*thick*.5f),t=s*(k*top);Quad(a+f-down,b+f-down,b+t+up,a+t+up,(s*k*high+Vector3.up*(thick*.5f-top)).normalized,new Vector2(u,0f),new Vector2(v,0f),new Vector2(v,1f),new Vector2(u,1f));}
   Quad(a-s*top+up,b-s*top+up,b+s*top+up,a+s*top+up,Vector3.up,new Vector2(u,.9f),new Vector2(v,.9f),new Vector2(v,1f),new Vector2(u,1f));
   if(ends)foreach(int k in new[]{-1,1}){Vector3 e=k<0?a:b;Quad(e-s*(thick*.5f)-down,e+s*(thick*.5f)-down,e+s*top+up,e-s*top+up,d.normalized*k,new Vector2(.1f,0f),new Vector2(.2f,0f),new Vector2(.2f,1f),new Vector2(.1f,1f));}}
  // A row across a street, in pieces of 2 m or so, with a hand's breadth between them.
  public void Row(Vector3 a,Vector3 b,float high,float thick,float top){float len=(b-a).magnitude;int n=Math.Max(1,Mathf.RoundToInt(len/2f));for(int i=0;i<n;i++)Barrier(Vector3.Lerp(a,b,(i+.04f)/n),Vector3.Lerp(a,b,(i+.96f)/n),(i%2)*2f+.05f,high,thick,top,true);}
  public void Box(Vector3 c,Vector3 x,Vector3 y,Vector3 z,Vector3 half,bool stripes){Vector3[] ax={x,y,z};float[] h={half.x,half.y,half.z};for(int k=0;k<3;k++)for(int g=-1;g<=1;g+=2){Vector3 n=ax[k]*g,p=ax[(k+1)%3]*h[(k+1)%3],q=ax[(k+2)%3]*h[(k+2)%3],m=c+n*h[k];float w=stripes?1f:.2f;Quad(m-p-q,m+p-q,m+p+q,m-p+q,n,new Vector2(0f,.3f),new Vector2(0f,.9f),new Vector2(w,.9f),new Vector2(w,.3f));}}
  // One flat picture: `right` and `up` as whoever looks at it has them; seen from the other side it isn't there (or mirrored, by its material).
  public void Face(Vector3 c,Vector3 right,Vector3 up,float hx,float hy){Vector3 n=Vector3.Cross(up,right);Quad(c-right*hx-up*hy,c+right*hx-up*hy,c+right*hx+up*hy,c-right*hx+up*hy,n,new Vector2(0f,0f),new Vector2(1f,0f),new Vector2(1f,1f),new Vector2(0f,1f));}
  public Mesh Done(){Vector3 lo=P[0],hi=P[0];foreach(Vector3 p in P){lo=Vector3.Min(lo,p);hi=Vector3.Max(hi,p);}Mid=(lo+hi)*.5f;for(int i=0;i<P.Count;i++)P[i]-=Mid;Mesh m=new Mesh();m.SetVertices(P);m.SetNormals(N);m.SetUVs(0,U);m.SetTriangles(T,0);m.RecalculateBounds();return m;}
 }
}
