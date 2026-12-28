using System;
using System.Collections.Generic;
using UnityEngine;
namespace CitiesStreetRacing {
 // v28: how a dirt track looks - one mesh laid along the course the cars drive on, so what is seen is what they roll over: graded earth with
 // darker wheel ruts, banks down to the ground at its sides, the earth jumps as part of it, a checkered start line. On a tarmac stadium only the
 // dirt stretches and the jumps are drawn. Plain lists first (Lay, tested offline), then the mesh.
 public static class DirtShow {
  public sealed class Sheet {public readonly List<Vector3> V=new List<Vector3>();public readonly List<Vector2> U=new List<Vector2>();public readonly List<int> I=new List<int>();}
  const float Over=.07f,Skirt=1.1f;
  // Each point four corners across: the foot of the bank, the edge, the other edge, its foot.
  public static Sheet Lay(RaceCourse k,bool whole,bool jumps=false){Sheet s=new Sheet();int n=Math.Min(k.LapPoints,7000);if(n<4)return s;bool[] on=new bool[n];for(int i=0;i<n;i++)on[i]=whole||!jumps&&k.Dirt!=null&&k.Dirt[i]&&!k.Tunnel[i];
   if(!whole)foreach(Vector3 p in k.Piled)for(int i=0;i<n;i++){Vector3 d=k.C[i]-p;if(d.x*d.x+d.z*d.z<9.5f*9.5f)on[i]=true;}
   int[] at=new int[n];for(int i=0;i<n;i++)at[i]=-1;for(int i=0;i<n;i++){bool next=on[i],prev=on[(i+n-1)%n];if(!next&&!prev)continue;at[i]=s.V.Count;float h=k.Pave[i];Vector3 c=k.C[i]+Vector3.up*(next&&prev||whole?Over:.02f),r=k.R[i];float v=k.S[i]/9f;
     s.V.Add(c-r*(h+1.2f)-Vector3.up*Skirt);s.V.Add(c-r*h);s.V.Add(c+r*h);s.V.Add(c+r*(h+1.2f)-Vector3.up*Skirt);s.U.Add(new Vector2(-.12f,v));s.U.Add(new Vector2(0f,v));s.U.Add(new Vector2(1f,v));s.U.Add(new Vector2(1.12f,v));}
   for(int i=0;i<n;i++){if(!on[i])continue;int a=at[i],b=at[(i+1)%n];if(a<0||b<0)continue;if(i==n-1){int from=s.V.Count;for(int q=0;q<4;q++){s.V.Add(s.V[b+q]);Vector2 u=s.U[b+q];u.y=k.S[i]/9f+.45f;s.U.Add(u);}b=from;}for(int q=0;q<3;q++){s.I.Add(a+q);s.I.Add(b+q);s.I.Add(a+q+1);s.I.Add(a+q+1);s.I.Add(b+q);s.I.Add(b+q+1);}}
   return s;}
  // The start line: two rows of eight squares; only the white ones.
  public static Sheet Line(RaceCourse k){Sheet s=new Sheet();Vector3 c=k.C[0]+Vector3.up*(Over+.03f),r=k.R[0],d=k.D[0];float w=k.Pave[0]*2f/8f,l=.7f;for(int row=0;row<2;row++)for(int q=0;q<8;q++){if((row+q&1)==0)continue;Vector3 p=c-r*(k.Pave[0]-q*w)+d*(row*l);int b=s.V.Count;s.V.Add(p);s.V.Add(p+d*l);s.V.Add(p+r*w+d*l);s.V.Add(p+r*w);for(int z=0;z<4;z++)s.U.Add(Vector2.zero);s.I.Add(b);s.I.Add(b+1);s.I.Add(b+2);s.I.Add(b);s.I.Add(b+2);s.I.Add(b+3);}return s;}
  static Texture2D earth;static Material soil,white;
  static float Noise(int x,int y){int n=x*374761393+y*668265263;n=(n^(n>>13))*1274126177;return ((n^(n>>16))&1023)/1023f;}
  static void Ready(){if(soil!=null)return;const int N=128;earth=new Texture2D(N,N,TextureFormat.RGB24,true){name="RaceLab earth",wrapMode=TextureWrapMode.Repeat,anisoLevel=6};Color[] px=new Color[N*N];
   for(int y=0;y<N;y++)for(int x=0;x<N;x++){float u=x/(float)N,g=.5f*Mathf.PerlinNoise(x*.09f,Mathf.PingPong(y,N/2)*.09f)+.3f*Mathf.PerlinNoise(x*.31f+7f,Mathf.PingPong(y,N/2)*.31f)+.2f*Noise(x,y);float rut=Mathf.Max(Rut(u,.3f),Rut(u,.7f));Color c=Color.Lerp(new Color(.36f,.26f,.17f),new Color(.56f,.43f,.29f),g);px[y*N+x]=Color.Lerp(c,new Color(.27f,.19f,.13f),rut*(.45f+.3f*g));}
   earth.SetPixels(px);earth.Apply(true,true);Shader h=Shader.Find("Diffuse")??Shader.Find("Standard");soil=new Material(h){mainTexture=earth,color=Color.white};white=new Material(h){color=new Color(.92f,.92f,.92f)};}
  static float Rut(float u,float at){float d=Math.Abs(u-at)/.11f;return d>=1f?0f:1f-d*d;}
  static void Add(Transform root,Sheet s,Material m,string name){if(s.I.Count==0)return;Vector3 mid=s.V[0];GameObject o=new GameObject(name);o.transform.SetParent(root,false);o.transform.position=mid;Vector3[] v=new Vector3[s.V.Count];for(int i=0;i<v.Length;i++)v[i]=s.V[i]-mid;Mesh e=new Mesh{name=name};e.vertices=v;e.uv=s.U.ToArray();e.triangles=s.I.ToArray();e.RecalculateNormals();e.RecalculateBounds();o.AddComponent<MeshFilter>().sharedMesh=e;MeshRenderer r=o.AddComponent<MeshRenderer>();r.sharedMaterial=m;r.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;o.AddComponent<Gone>();}
  // (a mesh made here is not freed with the object that shows it)
  sealed class Gone:MonoBehaviour {void OnDestroy(){MeshFilter f=GetComponent<MeshFilter>();if(f!=null&&f.sharedMesh!=null)Destroy(f.sharedMesh);}}
  // Main thread.
  internal static GameObject Build(RaceCourse k,bool whole,string name,bool jumps=false){Ready();GameObject g=new GameObject(name);if(k==null||!k.Ready)return g;Add(g.transform,Lay(k,whole,jumps),soil,"RaceLab dirt");if(whole)Add(g.transform,Line(k),white,"RaceLab start line");return g;}
  internal static void Free(){if(soil!=null)UnityEngine.Object.Destroy(soil);if(white!=null)UnityEngine.Object.Destroy(white);if(earth!=null)UnityEngine.Object.Destroy(earth);soil=white=null;earth=null;}
 }
}
