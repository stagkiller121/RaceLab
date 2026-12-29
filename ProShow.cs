using System;
using System.Collections.Generic;
using UnityEngine;
namespace CitiesStreetRacing {
 // v32: what the track of a professional race looks like (ProTrack.cs has where it stands): red and white curbs at both sides
 // and a barrier behind them all the way round. Shapes and pictures are the player's own, taken from the Race Day expansion
 // while the game runs ("Race Barriers Metal", "Race Barriers Concrete", "Race Barriers Tire Wall", the curbs of "Race Road
 // Curb Both"); nothing of the game is in the mod. Without Race Day: striped barriers and curbs of our own.
 public static class ProShow {
  sealed class Skin {internal ProShape Shape;internal Material Look;}
  static readonly string[] Names={"Race Barriers Metal","Race Barriers Concrete","Race Barriers Tire Wall"};const string CurbRoad="Race Road Curb Both";
  static readonly Skin[] skins=new Skin[3];static Material curb,own;static Rect curbAt;static bool looked;static int errors;
  public static string Found=""; // for the log: what of Race Day was there
  static NetInfo Net(string name){NetInfo n=PrefabCollection<NetInfo>.FindLoaded(name);if(n!=null)return n;int c=PrefabCollection<NetInfo>.LoadedCount();for(uint i=0;i<c;i++){n=PrefabCollection<NetInfo>.GetLoaded(i);if(n!=null&&n.name!=null&&n.name.IndexOf('.')<0&&n.name.StartsWith(name,StringComparison.OrdinalIgnoreCase))return n;}return null;}
  static Shader PropShader(){Shader s=Shader.Find("Custom/Props/Prop/Default");if(s!=null)return s;int c=PrefabCollection<PropInfo>.LoadedCount();for(uint i=0;i<c;i++){PropInfo p=PrefabCollection<PropInfo>.GetLoaded(i);if(p!=null&&p.m_material!=null&&p.m_material.shader!=null&&p.m_material.shader.name=="Custom/Props/Prop/Default")return p.m_material.shader;}return null;}
  static void Look(){if(looked)return;looked=true;Shader plain=Shader.Find("Diffuse")??Shader.Find("Standard");own=new Material(plain){mainTexture=ClosureShow.Stripes()};curb=new Material(plain){mainTexture=ClosureShow.Stripes()};curbAt=new Rect(0f,.3f,0f,.6f);List<string> got=new List<string>();Shader prop=null;try{prop=PropShader();}catch(Exception ex){Bad(ex);}
   for(int k=0;k<3;k++)try{NetInfo n=Net(Names[k]);if(n==null||n.m_segments==null)continue;foreach(NetInfo.Segment g in n.m_segments){if(g==null)continue;Mesh m=g.m_segmentMesh!=null?g.m_segmentMesh:g.m_mesh;Material a=g.m_segmentMaterial!=null?g.m_segmentMaterial:g.m_material;if(m==null||a==null||a.mainTexture==null||!m.isReadable)continue;
      ProShape s=new ProShape{V=m.vertices,N=m.normals,U=m.uv,T=m.triangles};if(!s.Fits)continue;s.Turn();s.Settle();
      // the fences have holes: only the game's own shader for things that stand about knows how to draw those (its map of holes is laid out like the one of a road)
      Material l;Texture holes=a.HasProperty("_APRMap")?a.GetTexture("_APRMap"):null;if(k==ProEdge.Tires)l=new Material(plain){mainTexture=a.mainTexture};else{if(prop==null||holes==null)continue;l=new Material(prop){name="RaceLab barrier"};l.SetTexture("_MainTex",a.mainTexture);l.SetTexture("_ACIMap",holes);if(a.HasProperty("_XYSMap"))l.SetTexture("_XYSMap",a.GetTexture("_XYSMap"));if(l.HasProperty("_ObjectIndex"))l.SetVector("_ObjectIndex",RenderManager.DefaultColorLocation);l.color=Color.white;}
      skins[k]=new Skin{Shape=s,Look=l};got.Add(Names[k]);break;}}catch(Exception ex){Bad(ex);}
   try{NetInfo n=Net(CurbRoad);if(n!=null&&n.m_segments!=null)foreach(NetInfo.Segment g in n.m_segments){if(g==null)continue;Material a=g.m_segmentMaterial!=null?g.m_segmentMaterial:g.m_material;Texture t=a==null?null:a.mainTexture;if(t==null||t.name.IndexOf("Curb",StringComparison.OrdinalIgnoreCase)<0)continue;
      curb.mainTexture=t;curbAt=new Rect(.166f,0f,.047f,0f);got.Add("the curbs");break;}}catch(Exception ex){Bad(ex);} /* (the red and white strip in the picture of that road) */
   Found=got.Count==0?"nothing of Race Day here: striped barriers and curbs of our own":"from Race Day: "+string.Join(", ",got.ToArray());Debug.Log("[RaceLab] Professional track: "+Found);}
  static void Bad(Exception ex){if(errors++<5)Debug.LogWarning("[RaceLab] Professional track, the Race Day pieces: "+ex.Message);}
  internal static void Forget(){looked=false;for(int k=0;k<3;k++){if(skins[k]!=null&&skins[k].Look!=null)UnityEngine.Object.Destroy(skins[k].Look);skins[k]=null;}foreach(Material m in new[]{curb,own})if(m!=null)UnityEngine.Object.Destroy(m);curb=own=null;} // (another city: other things may be loaded)

  // What there is to build of a track, piece by piece (ClosureShow does a few each frame). put: a mesh with its look, and whether it throws a shadow.
  internal delegate void Put(List<Vector3> p,List<Vector3> n,List<Vector2> u,List<int> t,Material look,bool shadow);
  internal static void Plan(ProTrack k,Put put,Queue<Action> todo){Look();foreach(ProEdge e0 in k.Edges){ProEdge e=e0;foreach(float[] g in e.Stretches()){Skin s=skins[(int)g[2]]??skins[0]??skins[1]??skins[2];if(s!=null){float a=g[0],b=g[1];for(float f=a;f<b-.5f;f+=ProShape.Long){float from=f;todo.Enqueue(delegate{List<Vector3> p=new List<Vector3>(),n=new List<Vector3>();List<Vector2> u=new List<Vector2>();List<int> t=new List<int>();s.Shape.Lay(e,from,b,p,n,u,t);if(t.Count>0)put(p,n,u,t,s.Look,true);});}}
     else{float a=g[0],b=g[1];for(float f=a;f<b-.5f;f+=120f){float from=f,upto=Math.Min(b,f+120f);todo.Enqueue(delegate{ClosureMesh m=new ClosureMesh();Vector3 w,o;for(float x=from;x<upto-.05f;x+=4f){float y=Math.Min(upto,x+4f);Vector3 p=e.At(x,out w,out o)+o*.25f,q=e.At(y,out w,out o)+o*.25f;m.Barrier(p,q,x,.95f,.5f,.09f);}if(m.P.Count>0)put(m.P,m.N,m.U,m.T,own,true);});}}}
     for(float f=0f;f<e.Length-.5f;f+=120f){float from=f,upto=Math.Min(e.Length,f+120f);todo.Enqueue(delegate{List<Vector3> p=new List<Vector3>(),n=new List<Vector3>();List<Vector2> u=new List<Vector2>();List<int> t=new List<int>();ProCurb.Lay(e,from,upto,curbAt,p,n,u,t);if(t.Count>0)put(p,n,u,t,curb,false);});}}}
 }
 // The curb in front of a barrier: a low ramp up to the street's own curb, its stripes 2 m long. On its outside at a junction, where the
 // street has none, it ends in a small step.
 public static class ProCurb {
  public const float Wide=.85f,High=.075f,Low=.012f,Period=4f;
  // at: where the stripes are in the picture (width 0: they run across it, ours).
  public static void Lay(ProEdge e,float from,float to,Rect at,List<Vector3> p,List<Vector3> n,List<Vector2> u,List<int> t){int m=Math.Max(1,Mathf.CeilToInt((to-from)/3f));for(int i=0;i<=m;i++){float s=Mathf.Lerp(from,to,i/(float)m);Vector3 way,out_,q=e.At(s,out way,out out_),edge=q-out_*(ProTrack.Stand-.06f);
     Vector3 a=edge-out_*Wide+Vector3.up*Low,b=edge+Vector3.up*High,c=edge+out_*.03f-Vector3.up*.05f,up=(Vector3.up-out_*((High-Low)/Wide)).normalized;Vector2 ua,ub;if(at.width>0f){float v=s/(Period*4f);ua=new Vector2(at.x,v);ub=new Vector2(at.xMax,v);}else{float x=s/Period;ua=new Vector2(x,at.y);ub=new Vector2(x,at.yMax);}
     p.Add(a);n.Add(up);u.Add(ua);p.Add(b);n.Add(up);u.Add(ub);p.Add(b);n.Add(out_);u.Add(ub);p.Add(c);n.Add(out_);u.Add(ub);if(i==m)break;int k=p.Count-4;
     // (seen from above: the way along the edge is ahead, the outside is on the right)
     t.Add(k);t.Add(k+4);t.Add(k+1);t.Add(k+1);t.Add(k+4);t.Add(k+5);t.Add(k+2);t.Add(k+6);t.Add(k+3);t.Add(k+3);t.Add(k+6);t.Add(k+7);}}
 }
}
