using System;
using System.Collections.Generic;
using System.Threading;
using UnityEngine;
namespace CitiesStreetRacing {
 // v34: a car's body without what the parts bolted to it replace (ShellCut.cs works it out): its own wheels under other ones, its own bumpers
 // and sills where they would come through the new ones. Made on another thread, kept for each model and choice of parts; until a new one is
 // ready the last one is shown. The game's model itself is never changed: the mesh is only put in for the one draw. Main thread, but for the cutting.
 internal static class CarShell {
  // A model as plain arrays, read once.
  internal sealed class Base_ {internal Vector3[] V,N;internal Vector4[] T,Tyres;internal Vector2[] UV;internal Color32[] C;internal int[][] Tri;internal bool[] Wheel;internal bool Bad;}
  internal sealed class Shell {internal VehicleInfo Of;internal long Key;internal ShellMesh M;internal Mesh Mesh;internal BodyShape Dent;internal float Used;internal volatile bool Done;internal bool Dead,Bad,Bare;internal Vector4[] Tyres;
   // Its triangles without the edges that were closed (what is drawn over the body lies on these).
   internal int[] Solid(int k){int n=M.Solid[k];if(n==M.Tri[k].Length)return M.Tri[k];int[] o=new int[n];Array.Copy(M.Tri[k],o,n);return o;}}
  static readonly Dictionary<long,Shell> all=new Dictionary<long,Shell>();static readonly Dictionary<VehicleInfoBase,Base_> bases=new Dictionary<VehicleInfoBase,Base_>();static readonly List<long> old=new List<long>();static readonly List<ShellCover> covers=new List<ShellCover>();
  static int working,errors,swept;static bool off;
  static readonly int[] kinds={RmKitBook.Wheels,RmKitBook.Nose,RmKitBook.Tail,RmKitBook.Lip,RmKitBook.Under,RmKitBook.Sides,RmKitBook.Arches};
  internal static Base_ BaseOf(VehicleInfoBase v){Base_ b;if(bases.TryGetValue(v,out b))return b;if(bases.Count>60)bases.Clear();bases[v]=b=new Base_();try{Mesh m=v.m_mesh;if(m==null||!m.isReadable||m.vertexCount<24||m.vertexCount>50000){b.Bad=true;return b;}b.V=m.vertices;b.N=m.normals;b.T=m.tangents;b.UV=m.uv;b.C=m.colors32;b.Tri=new int[m.subMeshCount][];for(int i=0;i<b.Tri.Length;i++)b.Tri[i]=m.GetTriangles(i);b.Tyres=v.m_generatedInfo!=null?v.m_generatedInfo.m_tyres:null;b.Wheel=SkinMap.Wheels(b.V,b.C,b.Tyres);}catch(Exception){b.Bad=true;}return b;}
  // The body for this car as it is built, less what a crash has taken off it. Null: the model's own.
  internal static Shell For(VehicleInfo v,RmBuild b,CrumpleBody dents,bool shop){if(off||v==null||b==null||!b.Look.Kit)return null;try{RmLook l=b.Look;int lost=RacerKits.LostKinds(dents,l);long key=v.m_prefabDataIndex+1;bool any=false;
     unchecked{for(int i=0;i<kinds.Length;i++){int k=kinds[i],n=(lost>>k&1)!=0?0:l.At((Lk)(RmLook.KitFrom+k));key=key*1000003L+n;if(n<=0)continue;any=true;if(k==RmKitBook.Wheels)continue;key=key*31L+RmKitBook.Sits(l,k);int at=(int)Lk.Shift+k*RmKitBook.Ways;for(int w=0;w<RmKitBook.Ways;w++)key=key*1009L+(int)(l.V[at+w]*500f+500.5f);}}
     if(!any)return null;if(CarSkin.Two(v))return null;Tidy();float now=Time.realtimeSinceStartup;Shell s;if(all.TryGetValue(key,out s)){s.Used=now;if(s.Bad)return null;if((object)s.Mesh==null&&s.Done)Finish(s);if((object)s.Mesh!=null){b.Shell_=s;return s;}}
     else if(Thread_(ref working)<2)Begin(v,l,lost,key,shop,now);
     s=b.Shell_ as Shell;if(s==null||s.Dead||s.Of!=v||(object)s.Mesh==null)return null;s.Used=now;return s;}
   catch(Exception ex){if(errors++<5)Debug.LogWarning("[RaceLab] A car's body under its parts: "+ex);if(errors>20)off=true;return null;}}
  static int Thread_(ref int i){return System.Threading.Thread.VolatileRead(ref i);}
  internal static Mesh MeshFor(VehicleInfo v,RmBuild b){Shell s=For(v,b,null,true);return s!=null?s.Mesh:v.m_mesh;}
  static void Begin(VehicleInfo v,RmLook l,int lost,long key,bool shop,float now){Base_ b=BaseOf(v);if(b.Bad){all[key]=new Shell{Of=v,Key=key,Bad=true,Used=now};return;}covers.Clear();if(!RacerKits.Covers(v,l,lost,shop,covers))return; /* (a part isn't made yet: asked again next frame) */
   bool wheels=(lost>>RmKitBook.Wheels&1)==0&&l.At((Lk)(RmLook.KitFrom+RmKitBook.Wheels))>0;ShellCover[] parts=covers.ToArray();covers.Clear();Shell s=new Shell{Of=v,Key=key,Used=now,Bare=wheels,Tyres=wheels?null:b.Tyres};all[key]=s;Interlocked.Increment(ref working);
   WaitCallback cut=delegate{try{ShellMesh m=new ShellMesh{V=b.V,N=b.N,T=b.T,UV=b.UV,C=b.C,Tri=b.Tri,Wheel=b.Wheel};s.M=new ShellCut(parts).Cut(m,wheels,true,Math.Min(54000,b.V.Length+22000));if(s.M.Gone==0||s.M.V.Length<24)s.M=null;}catch(Exception){s.M=null;}finally{Interlocked.Decrement(ref working);s.Done=true;}};
   if(!ThreadPool.QueueUserWorkItem(cut))cut(null);}
  static void Finish(Shell s){ShellMesh m=s.M;if(m==null){s.Bad=true;return;} /* (nothing of the car is in the way: it stays as it is) */
   Mesh o=new Mesh{name="RaceLab body under its parts",hideFlags=HideFlags.HideAndDontSave};o.vertices=m.V;if(m.N.Length==m.V.Length)o.normals=m.N;if(m.T.Length==m.V.Length)o.tangents=m.T;if(m.UV.Length==m.V.Length)o.uv=m.UV;if(m.C.Length==m.V.Length)o.colors32=m.C;o.subMeshCount=m.Tri.Length;for(int i=0;i<m.Tri.Length;i++)o.SetTriangles(m.Tri[i],i);if(m.N.Length!=m.V.Length)o.RecalculateNormals();o.RecalculateBounds();s.Mesh=o;}
  // Nobody has worn it for a while: it goes (sooner while a part is being moved about and makes many).
  static void Tidy(){if(Time.frameCount-swept<60)return;swept=Time.frameCount;float now=Time.realtimeSinceStartup,keep=all.Count>14?3f:60f;old.Clear();foreach(KeyValuePair<long,Shell> p in all)if(now-p.Value.Used>keep&&(p.Value.Done||p.Value.Bad))old.Add(p.Key);foreach(long k in old){Kill(all[k]);all.Remove(k);}}
  static void Kill(Shell s){s.Dead=true;if((object)s.Mesh!=null&&s.Mesh!=null)UnityEngine.Object.Destroy(s.Mesh);s.Mesh=null;}
  internal static void Clear(){foreach(Shell s in all.Values)Kill(s);all.Clear();bases.Clear();covers.Clear();off=false;errors=0;swept=0;}
 }
 // v34 (user: "the color of the parts will slightly brighter than the car itself"): parts in the car's color are painted with the game's own
 // car shader and with what the body's pictures show where it takes paint (BodyTone), so both answer to the light alike.
 internal static class CarPaint {
  sealed class Pot {internal Material M;internal Texture2D A,B,C;internal BodyTone.Tone T;internal bool Bad;internal float Used;}
  static readonly Dictionary<int,Pot> pots=new Dictionary<int,Pot>();static readonly Dictionary<VehicleInfo,BodyTone.Tone> tones=new Dictionary<VehicleInfo,BodyTone.Tone>();static MaterialPropertyBlock mb;static Shader shader;static bool looked;static int errors;
  static BodyTone.Tone ToneOf(VehicleInfo v){BodyTone.Tone t;if(tones.TryGetValue(v,out t))return t;t=new BodyTone.Tone{Main=new Color32(210,210,210,255),XYS=new Color32(128,128,150,255),ACI=new Color32(0,0,128,255)};try{CarShell.Base_ b=CarShell.BaseOf(v);if(!b.Bad&&v.m_material!=null){int w,h;Color32[] main,xys,aci;CarSkin.Pictures(v.m_material,256,out main,out xys,out aci,out w,out h);int n=0;foreach(int[] q in b.Tri)n+=q.Length;int[] tri=new int[n];n=0;foreach(int[] q in b.Tri){q.CopyTo(tri,n);n+=q.Length;}t=BodyTone.Of(b.V,b.UV,tri,b.Wheel,main,xys,aci,w,h);}}catch(Exception ex){if(errors++<3)Debug.LogWarning("[RaceLab] The paint of "+v.name+": "+ex);}if(tones.Count>200)tones.Clear();tones[v]=t;return t;}
  static Pot PotOf(VehicleInfo v,RmBuild b){bool wrap=b!=null&&SkinArt.Whole(b.Look)&&CarSkin.Mode>0&&CarSkin.Can(v);int coat=wrap?1+(b.Look.At(Lk.Wrap)==1?b.Look.At(Lk.Coat):0):0,key=v.m_prefabDataIndex*8+coat;Pot p;if(pots.TryGetValue(key,out p))return p;if(pots.Count>60)Empty();p=new Pot{T=ToneOf(v)};pots[key]=p;if(wrap)p.T=BodyTone.Wrapped(p.T,SkinArt.DullOf(coat-1));
   if(!looked){looked=true;shader=Shader.Find("Custom/Vehicles/Vehicle/Default");}if(shader==null||v.m_material==null){p.Bad=true;return p;}
   p.A=Flat(p.T.Main,false);p.B=Flat(p.T.XYS,true);p.C=Flat(p.T.ACI,true);p.M=new Material(v.m_material){name="RaceLab part paint",shader=shader,hideFlags=HideFlags.HideAndDontSave};p.M.SetTexture("_MainTex",p.A);p.M.SetTexture("_XYSMap",p.B);p.M.SetTexture("_ACIMap",p.C);p.M.mainTextureScale=Vector2.one;p.M.mainTextureOffset=Vector2.zero;return p;}
  static Texture2D Flat(Color32 c,bool linear){Texture2D t=new Texture2D(4,4,TextureFormat.RGBA32,false,linear){name="RaceLab part paint",hideFlags=HideFlags.HideAndDontSave};Color32[] p=new Color32[16];for(int i=0;i<16;i++)p[i]=c;t.SetPixels32(p);t.Apply(false,true);return t;}
  // False: it can't be done this way; c is then the color for a plain material.
  internal static bool Draw(VehicleInfo v,RmBuild b,Mesh mesh,int sub,Matrix4x4 at,ref Color c,int layer,Camera cam,bool shadow){c.a=1f;if(v==null)return false;Pot p=PotOf(v,b);if(p.Bad||p.M==null){c=BodyTone.Flat(p.T,c);return false;}VehicleManager vm=VehicleManager.instance;if(mb==null)mb=new MaterialPropertyBlock();mb.Clear();mb.SetColor(vm.ID_Color,RmHooks.Lit(c,false));mb.SetMatrix(vm.ID_TyreMatrix,Matrix4x4.identity);mb.SetVector(vm.ID_TyrePosition,Vector4.zero);mb.SetVector(vm.ID_LightState,Vector4.zero);mb.SetVectorArray(vm.ID_TyreLocation,VehicleInfo.s_EmptyTyreArray);
   Graphics.DrawMesh(mesh,at,p.M,layer,cam,sub,mb,shadow,true);return true;}
  static void Empty(){foreach(Pot p in pots.Values)foreach(UnityEngine.Object o in new UnityEngine.Object[]{p.M,p.A,p.B,p.C})if(o!=null)UnityEngine.Object.Destroy(o);pots.Clear();}
  internal static void Clear(){Empty();tones.Clear();mb=null;looked=false;shader=null;errors=0;}
 }
}
