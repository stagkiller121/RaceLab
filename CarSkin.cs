using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using System.Threading;
using HarmonyLib;
using UnityEngine;
namespace CitiesStreetRacing {
 // v22: Unity's side of what is drawn on a car (SkinMap: where it lies, SkinArt: what it shows). A model is read once, bit by bit
 // and only while nobody is driving fast; the picture is worked out on another thread and handed to the graphics card one piece a
 // frame; the car keeps its old look until the new one is ready. It lies over the car's own body, drawn right after it with the same
 // matrix. Everything here on the main thread, but for GarageDrive's holder (Wearing).
 // Flicker: two surfaces 6 mm apart fight each other far away. The game's shader has no polygon offset to set, so the whole skin is
 // shrunk towards the camera by a hair (Near): it stays on the very same spot of the screen and is nearer to the eye by six
 // hundredths of a percent of the distance, so the gap grows with the distance just as the depth's own steps do.
 internal static class CarSkin {
  internal static int Mode=2; // 0 off, 1 mine only, 2 everybody's (RaceLabRacer.cfg "skins")
  const float Near=.0006f,See=130f,SeeSmall=90f;const int Models=16,Sets=16;static int errors;
  // ---- a model, read and laid out flat ----
  sealed class Pic {internal Texture Of;internal Color32[] P;internal int W,H;}
  sealed class Model {internal VehicleInfo Of;internal int Size;internal SkinMap.Part[] Parts;internal SkinMap Map;internal Mesh Mesh;internal float Used;internal bool Bad,Read;internal readonly List<Fit_> Fits=new List<Fit_>();} // Parts: only until its map is made
  // The skin laid over another shape of the same model: over the finer one that dents are pressed into (On: its BodyShape), or over a body whose bumpers and wheels were taken off (On: its CarShell.Shell).
  sealed class Fit_ {internal object On;internal SkinFit F;internal Mesh Mesh;internal volatile bool Done;internal float Used;}
  // ---- a look on a model ----
  sealed class Set {internal long Key;internal Model On;internal Texture2D Main,Mask,Marks,Shine;internal Material Mat;internal float Used;internal bool Ready,Baked;}
  // ---- a dented car's own mesh ----
  sealed class Dented {internal Model On;internal Fit_ Over;internal Mesh Mesh;internal Vector3[] V,N;internal int Stamp,Holes;internal float Used;}
  sealed class Want {internal VehicleInfo V;internal RmLook Look;internal int Size;internal bool Mine,Baked;internal long Key;internal float At,Since;internal Color[] Col;}
  static readonly Dictionary<long,Model> models=new Dictionary<long,Model>();static readonly Dictionary<long,Set> sets=new Dictionary<long,Set>();static readonly Dictionary<CrumpleBody,Dented> dented=new Dictionary<CrumpleBody,Dented>();
  static readonly List<Want> wants=new List<Want>();static readonly List<CrumpleBody> gone=new List<CrumpleBody>();static readonly List<long> old=new List<long>();
  static readonly HashSet<VehicleInfo> never=new HashSet<VehicleInfo>(),fine=new HashSet<VehicleInfo>();static Set mineLast;static MaterialPropertyBlock mb;static int id1,id2,id3;static Shader shader;static bool looked,plain;
  static readonly Color32 body32=new Color32(0,0,255,255);
  static float Now{get{return Time.realtimeSinceStartup;}}
  // Whether something can be drawn on this model at all.
  internal static bool Can(VehicleInfo v){if(v==null||v.m_mesh==null||v.m_material==null||!Shader_())return false;if(fine.Contains(v))return true;if(never.Contains(v))return false;if(!v.m_mesh.isReadable||v.m_mesh.vertexCount>60000||v.m_mesh.uv.Length==0||Bike(v)){never.Add(v);return false;}fine.Add(v);return true;}
  static readonly Dictionary<VehicleInfo,bool> two=new Dictionary<VehicleInfo,bool>();
  internal static bool Two(VehicleInfo v){bool b;if(!two.TryGetValue(v,out b)){if(two.Count>300)two.Clear();two[v]=b=Bike(v);}return b;} // motorcycles wear none of this
  static void Never(VehicleInfo v){never.Add(v);fine.Remove(v);}
  static bool Bike(VehicleInfo v){return v.m_vehicleType!=VehicleInfo.VehicleType.Car||RacerMode.TypeFor(v)==CarType.Bike;}
  // The game's shader for painted racing cars, which knows three more colours; without it the plain one, and the colours are put into the picture.
  static bool Shader_(){if(!looked){looked=true;shader=Shader.Find("Custom/Vehicles/Vehicle/RaceVehicle");if(shader==null){plain=true;shader=Shader.Find("Custom/Vehicles/Vehicle/Default");}id1=Shader.PropertyToID("_ColorV1");id2=Shader.PropertyToID("_ColorV2");id3=Shader.PropertyToID("_ColorV3");}return shader!=null;}
  internal static bool Working{get{return job!=null&&job.Mine||put!=null&&put.Mine||wants.Exists(mineWant);}}static readonly Predicate<Want> mineWant=w=>w.Mine;
  static long KeyOf(VehicleInfo v,int size,uint look){return ((long)(v.m_prefabDataIndex&0x7ffff)<<33)^((long)(size>600?1:0)<<32)^look;}

  // ================================================================== drawn with the car
  // After a car was drawn: what is on its body and bolted to it, with the same matrix. dents may be null; d2: distance to the camera squared.
  internal static void Dress(VehicleInfo v,RmBuild b,Color paint,CrumpleBody dents,Matrix4x4 body,int layer,Camera cam,float d2,bool mine){Dress(v,b,paint,dents,body,body,0f,0f,layer,cam,d2,mine);}
  // ground: where it stands without its lean; wheel: how far it has rolled (m), steer: its front wheels (radians)
  internal static void Dress(VehicleInfo v,RmBuild b,Color paint,CrumpleBody dents,Matrix4x4 body,Matrix4x4 ground,float wheel,float steer,int layer,Camera cam,float d2,bool mine){if(v==null||b==null||Two(v))return;
   try{if(b.Look.Kit&&d2<90f*90f)RacerKits.DrawOwn(v,b,paint,dents,body,ground,wheel,steer,layer,cam);}catch(Exception ex){if(errors++<5)Debug.LogWarning("[RaceLab] Body parts on "+v.name+": "+ex);}
   if(!b.Look.Skin||Mode==0||Mode==1&&!mine||!mine&&FxQ.Level<2||d2>See*See||v.m_lodRenderDistance>0f&&d2>v.m_lodRenderDistance*v.m_lodRenderDistance)return;
   try{Skin(v,b,paint,dents,body,layer,cam,d2,mine);}catch(Exception ex){Never(v);if(errors++<5)Debug.LogWarning("[RaceLab] What is drawn on "+v.name+": "+ex);}}
  static void Skin(VehicleInfo v,RmBuild b,Color paint,CrumpleBody dents,Matrix4x4 body,int layer,Camera cam,float d2,bool mine){if(!Can(v))return;Set s=Find(v,b,paint,mine);if(s==null||d2>SeeSmall*SeeSmall&&s.On.Size<600)return;float now=Now;s.Used=s.On.Used=now;
   Mesh mesh=dents!=null&&dents.Fitted>0&&dents.Pieces!=null?Bend(s.On,dents):null;if((object)mesh==null){CarShell.Shell bare=CarShell.For(v,b,dents,cam!=null);if(bare!=null)mesh=Over(s.On,bare);if((object)mesh==null)mesh=s.On.Mesh;}if(mesh==null)return;Transform eyes=cam!=null?cam.transform:Eye();if(eyes!=null){Vector3 e=eyes.position;float k=1f-Near;for(int i=0;i<3;i++){for(int j=0;j<4;j++)body[i,j]*=k;body[i,3]+=e[i]*Near;}}
   VehicleManager vm=VehicleManager.instance;if(mb==null)mb=new MaterialPropertyBlock();RmLook l=b.Look;mb.Clear();mb.SetColor(vm.ID_Color,RmHooks.Lit(s.Baked?Color.white:paint,false));if(!s.Baked){mb.SetColor(id1,l.Col(1));mb.SetColor(id2,l.Col(2));mb.SetColor(id3,l.Col(3));}
   mb.SetMatrix(vm.ID_TyreMatrix,Matrix4x4.identity);mb.SetVector(vm.ID_TyrePosition,Vector4.zero);mb.SetVector(vm.ID_LightState,Vector4.zero);mb.SetVectorArray(vm.ID_TyreLocation,VehicleInfo.s_EmptyTyreArray);
   Graphics.DrawMesh(mesh,body,s.Mat,layer,cam,0,mb,false,true);} /* (it casts no shadow of its own) */
  static Transform eye;static int eyeAt=-1;static Transform Eye(){if(eyeAt!=Time.frameCount){eyeAt=Time.frameCount;Camera c=Camera.main;eye=c!=null?c.transform:null;}return eye;}
  // The picture for this look, or the next best there is until it is made.
  static Set Find(VehicleInfo v,RmBuild b,Color paint,bool mine){RmLook l=b.Look;uint look=unchecked((uint)l.Drawn());if(plain)unchecked{for(int i=1;i<4;i++)look=look*31u+(uint)Hash(l.Col(i));look=look*31u+(uint)Hash(paint);}bool large=mine&&FxQ.Level>0;Set s,small;long k1=KeyOf(v,1024,look),k2=KeyOf(v,512,look);
   sets.TryGetValue(k2,out small);if(large){sets.TryGetValue(k1,out s);if(s!=null&&s.Ready)return mineLast=s;bool has=small!=null&&small.Ready;Ask(v,b,paint,has?1024:512,has?k1:k2,mine);if(has)return mineLast=small;}
   else{if(small!=null&&small.Ready){if(mine)mineLast=small;return small;}if(sets.TryGetValue(k1,out s)&&s!=null&&s.Ready)return s;Ask(v,b,paint,512,k2,mine);}
   return mine&&mineLast!=null&&mineLast.Ready&&mineLast.On.Of==v?mineLast:null;}
  static int Hash(Color c){return (int)(c.r*255f)<<16|(int)(c.g*255f)<<8|(int)(c.b*255f);}
  static void Ask(VehicleInfo v,RmBuild b,Color paint,int size,long key,bool mine){float now=Now;for(int i=0;i<wants.Count;i++)if(wants[i].Key==key){wants[i].At=now;wants[i].Mine|=mine;return;}if(wants.Count>=24||job!=null&&job.Key==key||put!=null&&put.Key==key)return;Host();Want w=new Want{V=v,Look=b.Look.Copy(),Size=size,Key=key,Mine=mine,At=now,Since=now,Baked=plain};if(plain)w.Col=new[]{paint,b.Look.Col(1),b.Look.Col(2),b.Look.Col(3)};wants.Add(w);}

  // ---- dents ----
  // The skin over a dented body: laid out once on the finer model the dents are pressed into (another thread), and its points moved with
  // the metal each time they are pressed again. Null: not ready (the smooth one floats over the dent for a moment).
  static int bentIn=-1;
  static Mesh Bend(Model m,CrumpleBody b){Dented d;BodyShape sh=b.Pieces.Length>0&&b.Pieces[0]!=null?b.Pieces[0].Shape:null;if(sh==null)return null;if(dented.TryGetValue(b,out d)&&d.On==m&&d.Over.On==sh&&d.Stamp==b.Stamp&&d.Holes==b.Holes&&d.Mesh!=null){d.Used=Now;return d.Mesh;}Fit_ over=FitOn(m,sh);if(over==null){Lay(m,sh,b.Pieces,null);return null;}over.Used=Now;if(!over.Done||over.F==null)return null;
   if(bentIn==Time.frameCount)return d!=null&&d.On==m?d.Mesh:null;bentIn=Time.frameCount; /* (one car a frame) */
   if(d!=null&&(d.On!=m||d.Over!=over)){Forget(d);dented.Remove(b);d=null;}SkinFit f=over.F;int n=f.From.Length;if(d==null){d=new Dented{On=m,Over=over,V=new Vector3[n],N=new Vector3[n]};dented[b]=d;}d.Used=Now;
   CrumpleBody.Piece[] ps=b.Pieces;for(int i=0;i<n;i++){int q=f.Piece[i],o=f.From[i];CrumpleBody.Piece p=q<ps.Length?ps[q]:null;if(p==null||p.At==null||o>=p.At.Length){d.V[i]=f.V[i];d.N[i]=f.N[i];continue;}Vector3 at=p.At[o],nn=p.Normals[o];d.V[i]=new Vector3(at.x+nn.x*SkinMap.Out,at.y+nn.y*SkinMap.Out,at.z+nn.z*SkinMap.Out);d.N[i]=nn;}
   if(d.Mesh==null){d.Mesh=Shape("RaceLab skin, dented",d.V,d.N,f.UV,f.Tri);d.Mesh.MarkDynamic();d.Holes=0;}else{d.Mesh.vertices=d.V;d.Mesh.normals=d.N;}if(d.Holes!=b.Holes){d.Holes=b.Holes;d.Mesh.triangles=b.Holes==0?f.Tri:RmPanels.Without(f.V,f.N,f.Tri,b.HoleHalf,b.Holes);}d.Stamp=b.Stamp;return d.Mesh;}
  static volatile bool laying;
  static Fit_ FitOn(Model m,object on){for(int i=0;i<m.Fits.Count;i++)if(ReferenceEquals(m.Fits[i].On,on))return m.Fits[i];return null;}
  static void Unfit(Fit_ f){if((object)f.Mesh!=null&&f.Mesh!=null)UnityEngine.Object.Destroy(f.Mesh);f.Mesh=null;}
  static void Lay(Model m,object on,CrumpleBody.Piece[] ps,CarShell.Shell bare){if(laying||m.Map==null)return;SkinMap.Part[] parts;if(bare!=null){int n=1+(m.Of.m_subMeshes!=null?Math.Min(m.Of.m_subMeshes.Length,8):0);parts=new SkinMap.Part[n];int[][] t=new int[bare.M.Tri.Length][];for(int i=0;i<t.Length;i++)t[i]=bare.Solid(i);if(bare.M.N.Length!=bare.M.V.Length)return;parts[0]=new SkinMap.Part{V=bare.M.V,N=bare.M.N,Tri=t,Wheel=bare.M.Wheel};for(int i=1;i<n;i++){VehicleInfoBase h=Holder(m.Of,i);CarShell.Base_ b=h==null||h.m_mesh==null?null:CarShell.BaseOf(h);if(b!=null&&!b.Bad&&b.N.Length==b.V.Length)parts[i]=new SkinMap.Part{V=b.V,N=b.N,Tri=b.Tri,Wheel=b.Wheel};}}
   else{parts=new SkinMap.Part[ps.Length];bool any=false;for(int i=0;i<parts.Length;i++){CrumpleBody.Piece p=ps[i];if(p==null||p.Shape==null)continue;parts[i]=new SkinMap.Part{V=p.Shape.V,N=p.Shape.N,Tri=p.Shape.Tri,Wheel=p.Shape.Wheel};any=true;}if(!any)return;}
   if(m.Fits.Count>=6){int old_=0;for(int i=1;i<m.Fits.Count;i++)if(m.Fits[i].Used<m.Fits[old_].Used)old_=i;Unfit(m.Fits[old_]);m.Fits.RemoveAt(old_);}Fit_ f=new Fit_{On=on,Used=Now};m.Fits.Add(f);laying=true;SkinMap map=m.Map;
   if(!ThreadPool.QueueUserWorkItem(delegate{try{f.F=map.Lay(parts);}catch(Exception){}finally{f.Done=true;laying=false;}})){m.Fits.Remove(f);laying=false;}}
  // What is drawn on a car whose own bumpers or wheels are off. Null: not laid out yet.
  static Mesh Over(Model m,CarShell.Shell bare){Fit_ f=FitOn(m,bare);if(f==null){Lay(m,bare,null,bare);return null;}f.Used=Now;if(!f.Done||f.F==null)return null;if((object)f.Mesh==null)f.Mesh=Shape("RaceLab skin round parts",f.F.V,f.F.N,f.F.UV,f.F.Tri);return f.Mesh;}
  static Mesh Shape(string name,Vector3[] v,Vector3[] n,Vector2[] uv,int[] tri){Mesh m=new Mesh{name=name};m.vertices=v;m.normals=n;m.uv=uv;Color32[] c=new Color32[v.Length];Vector4[] t=new Vector4[v.Length];for(int i=0;i<c.Length;i++){c[i]=body32;t[i]=new Vector4(1f,0f,0f,1f);}m.colors32=c;m.tangents=t;m.triangles=tri;Bounds b=m.bounds;b.Expand(1f);m.bounds=b;return m;} /* (the colours matter: the shader takes the wheel's number from them) */
  static void Forget(Dented d){if(d.Mesh!=null)UnityEngine.Object.Destroy(d.Mesh);d.Mesh=null;}

  // ================================================================== made, a little every frame
  sealed class Job {internal Want W;internal long Key;internal bool Mine;internal IEnumerator Steps;}
  sealed class Made {internal volatile bool Done;internal Exception Error;}
  static Job job,put;static bool waits; /* put: one that waits for a quiet moment, aside, so that others can go on */static int stepped=-1;static readonly SkinArt[] scratch=new SkinArt[2];static readonly byte[][][] bytes={new byte[4][],new byte[4][]}; /* (working room: for the small pictures, for the large ones) */static float idle;static GameObject host;
  static readonly WaitCallback run=o=>{KeyValuePair<Action,Made> k=(KeyValuePair<Action,Made>)o;try{k.Key();}catch(Exception ex){k.Value.Error=ex;}finally{k.Value.Done=true;}};
  static Made Away(Action a){Made m=new Made();ThreadPool.QueueUserWorkItem(run,new KeyValuePair<Action,Made>(a,m));return m;}
  // Whether a hitch of some milliseconds is nobody's trouble now: not while driving.
  static bool Calm{get{RacerMode me=RacerMode.On?RacerMode.Me:null;return me==null?!Racing():me.SkinTime;}}
  static bool Racing(){ushort car=PlayerDrive.Car;return car!=0&&VehicleManager.exists&&VehicleManager.instance.m_vehicles.m_buffer[car].GetLastFrameVelocity().sqrMagnitude>4f;}
  // Once a frame, whoever asks first.
  internal static void Step(){if(stepped==Time.frameCount)return;stepped=Time.frameCount;try{Worn();float now=Now;
    if(job==null&&put!=null&&Calm){job=put;put=null;}if(job==null)Next(now);if(job!=null){bool more;waits=false;try{more=job.Steps.MoveNext();}catch(Exception ex){more=false;Never(job.W.V);if(errors++<5)Debug.LogWarning("[RaceLab] Drawing on "+job.W.V.name+": "+ex);}if(!more){job=null;idle=now;}else if(waits&&put==null){put=job;job=null;}}
    else if(now-idle>20f&&Calm){Drop(1);if(!RacerMode.On)Drop(0);} /* (the small one stays while they drive: made anew for every car it would be 7 MB of rubbish each) */
    if(Time.frameCount%30==0)Tidy(now);}catch(Exception ex){job=null;if(errors++<5)Debug.LogWarning("[RaceLab] What is drawn on cars: "+ex);}}
  static void Drop(int g){if(scratch[g]==null)return;scratch[g]=null;for(int i=0;i<4;i++)bytes[g][i]=null;}
  static void Next(float now){Want best=null;for(int i=wants.Count-1;i>=0;i--){Want w=wants[i];if(now-w.At>1f||w.V==null){wants.RemoveAt(i);continue;}if(w.Mine&&now-w.Since<.12f)continue; /* (still being chosen) */Model has;if((w.Size>600||!models.TryGetValue(KeyOf(w.V,w.Size,0u),out has)||has.Map==null||has.Mesh==null)&&!Calm)continue; /* (the big steps wait for a quiet moment; the small ones of others needn't wait for them) */if(best==null||w.Mine&&!best.Mine||w.Mine==best.Mine&&(w.Mine?w.At>best.At:w.Since<best.Since))best=w;}
   if(best==null)return;wants.Remove(best);job=new Job{W=best,Key=best.Key,Mine=best.Mine};job.Steps=Make(best);}
  static IEnumerator Make(Want w){long mk=KeyOf(w.V,w.Size,0u);Model m;if(!models.TryGetValue(mk,out m)){m=new Model{Of=w.V,Size=w.Size,Used=Now};models[mk]=m;}if(m.Bad)yield break;
   if(m.Map==null){IEnumerator r=Read(m);while(r.MoveNext())yield return null;SkinMap.Part[] parts=m.Parts;SkinMap map=null;Made a=Away(delegate{map=SkinMap.Make(parts,w.Size);});while(!a.Done)yield return null;m.Parts=null;if(a.Error!=null)throw a.Error;if(map==null){m.Bad=true;Never(w.V);yield break;}m.Map=map;m.Used=Now;}
   if(m.Mesh==null){if(!Calm)yield break; /* (asked for again at a quiet moment) */m.Mesh=Shape("RaceLab skin of "+w.V.name,m.Map.Fit.V,m.Map.Fit.N,m.Map.Fit.UV,m.Map.Fit.Tri);yield return null;}
   int size=w.Size,g=size>600?1:0;SkinArt art=null,was=scratch[g];scratch[g]=null;byte[][] to={bytes[g][0],bytes[g][1],bytes[g][2],bytes[g][3]};int need=SkinArt.Bytes(size);SkinMap map2=m.Map;
   Made p=Away(delegate{art=new SkinArt(map2,was);art.Paint(w.Look);if(w.Baked)art.Bake(w.Col);for(int i=0;i<3;i++){if(to[i]==null||to[i].Length!=need)to[i]=new byte[need];SkinArt.Pack(i==0?art.Main:i==1?art.Mask:art.Marks,size,to[i]);}if(to[3]==null||to[3].Length!=art.Shine.Length*4)to[3]=new byte[art.Shine.Length*4];SkinArt.Gloss(art.Shine,to[3]);});
   while(!p.Done)yield return null;scratch[g]=art;for(int i=0;i<4;i++)bytes[g][i]=to[i];if(p.Error!=null)throw p.Error;
   if(w.V==null||w.V.m_material==null)yield break;Set s=new Set{Key=w.Key,On=m,Used=Now,Baked=w.Baked};sets[w.Key]=s; /* (from here on Clear lets its pictures go) */
   s.Main=Upload("main",size,true,false,to[0]);yield return null;while(size>600&&!Calm){waits=true;yield return null;}s.Mask=Upload("mask",size,true,true,to[1]);yield return null;while(size>600&&!Calm){waits=true;yield return null;}if(!w.Baked){s.Marks=Upload("marks",size,true,true,to[2]);yield return null;}s.Shine=Upload("shine",size/4,false,true,to[3]);yield return null;
   Material o=w.V.m_material,mat=new Material(o){name="RaceLab skin",shader=shader};mat.SetTexture("_MainTex",s.Main);mat.SetTexture("_ACIMap",s.Mask);if(!w.Baked)mat.SetTexture("_CCCMap",s.Marks);mat.SetTexture("_XYSMap",s.Shine);mat.mainTextureScale=Vector2.one;mat.mainTextureOffset=Vector2.zero;mat.renderQueue=Mathf.Clamp(o.renderQueue+1,2001,2450);s.Mat=mat;s.Ready=true;}
  static Texture2D Upload(string what,int size,bool mips,bool linear,byte[] b){Texture2D t=new Texture2D(size,size,TextureFormat.RGBA32,mips,linear){name="RaceLab skin "+what,wrapMode=TextureWrapMode.Clamp,filterMode=mips?FilterMode.Trilinear:FilterMode.Point,anisoLevel=mips?4:0};t.LoadRawTextureData(b);t.Apply(false,true);return t;}
  // The model's shape and pictures, one thing a frame.
  static IEnumerator Read(Model m){VehicleInfo v=m.Of;int n=1+(v.m_subMeshes!=null?Math.Min(v.m_subMeshes.Length,8):0);SkinMap.Part[] parts=new SkinMap.Part[n];List<Pic> pics=new List<Pic>();int most=m.Size;
   for(int i=0;i<n;i++){VehicleInfoBase h=Holder(v,i);if(h==null||h.m_mesh==null||h.m_material==null||!h.m_mesh.isReadable)continue;while(!Calm){waits=true;yield return null;}Mesh s=h.m_mesh;SkinMap.Part p=new SkinMap.Part{V=s.vertices,N=s.normals,UV=s.uv};if(p.V.Length==0||p.V.Length>60000)continue;if(p.N.Length!=p.V.Length){p.N=new Vector3[p.V.Length];for(int k=0;k<p.N.Length;k++)p.N[k]=Vector3.up;}if(p.UV.Length!=p.V.Length)p.UV=null;p.Tri=new int[s.subMeshCount][];for(int k=0;k<p.Tri.Length;k++)p.Tri[k]=s.GetTriangles(k);p.Wheel=SkinMap.Wheels(p.V,s.colors32,h.m_generatedInfo!=null?h.m_generatedInfo.m_tyres:null);parts[i]=p;yield return null;
    int size=i==0?most:Math.Min(most,512);for(int k=0;k<3;k++){while(!Calm){waits=true;yield return null;}Pic q=Picture(h.m_material,k==0?"_MainTex":k==1?"_XYSMap":"_ACIMap",size,k!=0,pics,i==0||k==0?0:p.PW,p.PH);if(q==null)continue;if(k==0){p.Main=q.P;p.PW=q.W;p.PH=q.H;}else if(p.Main==null||q.W==p.PW&&q.H==p.PH){if(p.Main==null){p.PW=q.W;p.PH=q.H;}if(k==1)p.XYS=q.P;else p.ACI=q.P;}yield return null;}}
   m.Parts=parts;}
  static VehicleInfoBase Holder(VehicleInfo v,int i){if(i==0)return v;const Vehicle.Flags on=Vehicle.Flags.Created|Vehicle.Flags.Spawned;VehicleInfo.MeshInfo m=v.m_subMeshes[i-1];return m==null||m.m_subInfo==null||((m.m_vehicleFlagsRequired|m.m_vehicleFlagsForbidden)&on)!=m.m_vehicleFlagsRequired||(m.m_variationMask&~1)!=0||m.m_parkedFlagsRequired!=VehicleParked.Flags.None?null:m.m_subInfo;}
  // Which parts of a model take paint, for the shine on it (RacerModeGleam.cs): the game's own mask.
  internal static Color32[] MaskOf(VehicleInfo v,int most,out int w,out int h){w=h=0;Pic p=v.m_material==null?null:Picture(v.m_material,"_ACIMap",most,true,new List<Pic>(),0,0);if(p==null)return null;w=p.W;h=p.H;return p.P;}
  // Its three pictures, all of one size, for the paint of its parts (CarPaint).
  internal static void Pictures(Material m,int most,out Color32[] main,out Color32[] xys,out Color32[] aci,out int w,out int h){main=xys=aci=null;w=h=0;List<Pic> had=new List<Pic>();Pic p=Picture(m,"_MainTex",most,false,had,0,0);if(p==null)return;main=p.P;w=p.W;h=p.H;p=Picture(m,"_XYSMap",most,true,had,w,h);if(p!=null)xys=p.P;p=Picture(m,"_ACIMap",most,true,had,w,h);if(p!=null)aci=p.P;}
  // One of a material's pictures, small enough and readable. All three of a part must be the same size: w, h of the first, 0: none yet.
  static Pic Picture(Material m,string name,int most,bool linear,List<Pic> had,int w,int h){Texture t=m.HasProperty(name)?m.GetTexture(name):null;if(t==null)return null;if(w==0){w=Math.Min(most,t.width);h=Math.Min(most,t.height);}foreach(Pic p in had)if(p.Of==t&&p.W==w&&p.H==h)return p;
   RenderTexture r=null,was=RenderTexture.active;Texture2D o=null;try{r=RenderTexture.GetTemporary(w,h,0,RenderTextureFormat.ARGB32,linear?RenderTextureReadWrite.Linear:RenderTextureReadWrite.sRGB);Graphics.Blit(t,r);RenderTexture.active=r;o=new Texture2D(w,h,TextureFormat.RGBA32,false,linear);o.ReadPixels(new Rect(0f,0f,w,h),0,0);Pic p=new Pic{Of=t,P=o.GetPixels32(),W=w,H=h};had.Add(p);return p;}
   finally{RenderTexture.active=was;if(r!=null)RenderTexture.ReleaseTemporary(r);if(o!=null)UnityEngine.Object.Destroy(o);}}

  // What nobody has worn for a while goes: the pictures of the oldest looks, the shapes of the oldest models, dented cars that are gone.
  static void Tidy(float now){old.Clear();while(sets.Count-old.Count>Sets){long k=0;float t=now-6f;foreach(KeyValuePair<long,Set> p in sets)if(p.Value.Used<t&&!old.Contains(p.Key)&&(job==null||job.Key!=p.Key)&&(put==null||put.Key!=p.Key)){t=p.Value.Used;k=p.Key;}if(k==0)break;old.Add(k);}foreach(long k in old){Free(sets[k]);sets.Remove(k);}
   old.Clear();while(models.Count-old.Count>Models){long k=0;float t=now-30f;foreach(KeyValuePair<long,Model> p in models){if(p.Value.Used>=t||old.Contains(p.Key)||job!=null&&job.W.V==p.Value.Of||put!=null&&put.W.V==p.Value.Of)continue;bool worn=false;foreach(Set s in sets.Values)if(s.On==p.Value)worn=true;if(!worn){t=p.Value.Used;k=p.Key;}}if(k==0)break;old.Add(k);}foreach(long k in old){if(models[k].Mesh!=null)UnityEngine.Object.Destroy(models[k].Mesh);foreach(Fit_ f in models[k].Fits)Unfit(f);models.Remove(k);}
   if(dented.Count>0){gone.Clear();foreach(KeyValuePair<CrumpleBody,Dented> p in dented)if(now-p.Value.Used>5f||p.Key.Pieces==null)gone.Add(p.Key);foreach(CrumpleBody b in gone){Forget(dented[b]);dented.Remove(b);}}}
  static void Free(Set s){s.Ready=false;if(mineLast==s)mineLast=null;foreach(UnityEngine.Object o in new UnityEngine.Object[]{s.Main,s.Mask,s.Marks,s.Shine,s.Mat})if(o!=null)UnityEngine.Object.Destroy(o);}
  // The city is left: everything goes. (Work under way holds arrays only and is forgotten.)
  internal static void Clear(){job=put=null;Drop(0);Drop(1);wants.Clear();foreach(Set s in sets.Values)Free(s);sets.Clear();foreach(Model m in models.Values){if(m.Mesh!=null)UnityEngine.Object.Destroy(m.Mesh);foreach(Fit_ f in m.Fits)Unfit(f);}models.Clear();CarShell.Clear();CarPaint.Clear();foreach(Dented d in dented.Values)Forget(d);dented.Clear();never.Clear();fine.Clear();two.Clear();mineLast=null;mb=null;eye=null;worn.Clear();Array.Clear(wears,0,wears.Length);wearing=null;looked=false;plain=false;shader=null;}

  // ================================================================== cars of the city
  // Which vehicles wear something: looked up for every one drawn, so it is one step into an array for all the others.
  static readonly bool[] wears=new bool[65536];sealed class Wearer {internal ushort Id;internal VehicleInfo V;internal RmBuild B;internal Color Paint;internal bool Race;}
  static readonly List<Wearer> worn=new List<Wearer>();
  sealed class Holder_ {internal ushort Id;internal RmBuild B;internal Color Paint;}static volatile Holder_ wearing;
  // A car of the city: drawn with it from now on (b null: no more). Main thread.
  internal static void Wear(ushort vehicle,RmBuild b,Color paint){if(vehicle==0||!VehicleManager.exists)return;for(int i=worn.Count-1;i>=0;i--)if(worn[i].Id==vehicle)worn.RemoveAt(i);wears[vehicle]=false;if(b==null||!b.Look.Skin&&!b.Look.Kit||worn.Count>=64)return;VehicleInfo v=VehicleManager.instance.m_vehicles.m_buffer[vehicle].Info;if(v==null)return;Host();worn.Add(new Wearer{Id=vehicle,V=v,B=b,Paint=paint});wears[vehicle]=true;}
  // The race maker's car, from the simulation's thread: only put down here (b null: none).
  internal static void Wearing(ushort car,RmBuild b,Color paint){wearing=b==null?null:new Holder_{Id=car,B=b,Paint=paint};}
  static void Worn(){Holder_ h=wearing;if(h!=null){wearing=null;Wear(h.Id,h.B,h.Paint);foreach(Wearer w in worn)if(w.Id==h.Id)w.Race=true;}
   if(worn.Count==0)return;Vehicle[] all=VehicleManager.instance.m_vehicles.m_buffer;for(int i=worn.Count-1;i>=0;i--){Wearer w=worn[i];if((all[w.Id].m_flags&Vehicle.Flags.Created)!=0&&all[w.Id].Info==w.V&&(!w.Race||PlayerDrive.Car==w.Id&&GarageDrive.On))continue;wears[w.Id]=false;worn.RemoveAt(i);}} /* (its number may be another car's by now) */
  internal static bool Wears(ushort car){return wears[car];}
  internal static void Install(Harmony h){MethodInfo draw=null;foreach(MethodInfo m in typeof(Vehicle).GetMethods(BindingFlags.Public|BindingFlags.Static))if(m.Name=="RenderInstance"&&m.GetParameters().Length>=12)draw=m;if(draw!=null)h.Patch(draw,prefix:new HarmonyMethod(typeof(CarSkin).GetMethod("DrawnFirst",BindingFlags.Static|BindingFlags.Public|BindingFlags.NonPublic)),postfix:new HarmonyMethod(typeof(CarSkin).GetMethod("DrawnToo",BindingFlags.Static|BindingFlags.Public|BindingFlags.NonPublic)));}
  // v34: a car of the city that wears parts is drawn without what they replace; its model gets its own mesh back right after (or before the next draw, if this one threw).
  static VehicleInfo lent;static Mesh lentWas,lentNow;static void Return_(){if((object)lent==null)return;if(lent!=null&&(object)lent.m_mesh==(object)lentNow)lent.m_mesh=lentWas;lent=null;lentWas=lentNow=null;}
  internal static void DrawnFirst(VehicleInfo info,InstanceID id){if((object)lent!=null)Return_();ushort car=id.Vehicle;if(car==0||!wears[car]||info==null)return;try{foreach(Wearer w in worn)if(w.Id==car){if(w.V!=info||w.B==null)return;CrumpleBody d=Crumple.BodyOf(car,info);if(d!=null&&d.Pieces!=null)return;CarShell.Shell s=CarShell.For(info,w.B,d,false);if(s==null)return;lent=info;lentWas=info.m_mesh;lentNow=s.Mesh;info.m_mesh=s.Mesh;return;}}catch(Exception){Return_();}}
  internal static void DrawnToo(RenderManager.CameraInfo cameraInfo,VehicleInfo info,Vector3 position,Quaternion rotation,Vector3 swayPosition,Vector4 tyrePosition,Vehicle.Flags flags,InstanceID id,bool underground,bool overground){if((object)lent!=null)Return_();ushort car=id.Vehicle;if(car==0||!wears[car]||!overground)return;
   try{if(info==null||(cameraInfo.m_layerMask&(1<<info.m_prefabDataLayer))==0||InfoManager.instance.CurrentMode!=InfoManager.InfoMode.None||(flags&Vehicle.Flags.Inverted)!=0)return;foreach(Wearer w in worn)if(w.Id==car){if(w.V!=info)return;Vector3 one=Vector3.one;Matrix4x4 body=info.m_vehicleAI.CalculateBodyMatrix(flags,ref position,ref rotation,ref one,ref swayPosition);
      CarSkin.Dress(info,w.B,w.Paint,Crumple.BodyOf(car,info),body,Matrix4x4.TRS(position,rotation,one),tyrePosition.y,tyrePosition.x,info.m_prefabDataLayer,null,(cameraInfo.m_position-position).sqrMagnitude,w.Race);return;}}
   catch(Exception ex){wears[car]=false;if(errors++<5)Debug.LogWarning("[RaceLab] A car's looks: "+ex);}}
  // Somebody has to turn the wheel when the mode is off.
  internal static void Host(){if(host!=null)return;host=new GameObject("RaceLab car looks");host.AddComponent<CarSkinHost>();}
 }
 internal sealed class CarSkinHost:MonoBehaviour {void Update(){CarSkin.Step();}void OnDestroy(){CarSkin.Clear();}}
}
