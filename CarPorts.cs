using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Threading;
using UnityEngine;
namespace CitiesStreetRacing {
 // Where every car model has its headlights, tail lamps and tail pipes. Of() answers at once (a guess by size until the model has been looked at); the looking is done one model at a time,
 // read on Unity's thread while nobody is driving fast, worked out on another, and kept in a file, so that each model is looked at once on a PC.
 public static class CarPorts {
  static readonly Dictionary<VehicleInfo,LampSpots> known=new Dictionary<VehicleInfo,LampSpots>();static readonly Dictionary<string,string> file=new Dictionary<string,string>();static readonly List<VehicleInfo> todo=new List<VehicleInfo>();
  sealed class Work {public VehicleInfo Info;public PortsIn In;public PortsOut Out;public string Stamp;public int Step;public volatile bool Done;}
  static Work work;static float rest;static bool read,dirty;static int errors;static Texture2D page;const int N=512,Strips=4;public const int Ahead=64;
  static RenderTexture shot;static Color32[] main_,lamp_;static readonly System.Diagnostics.Stopwatch watch=new System.Diagnostics.Stopwatch();static float worst;static int looked; // (what reading costs: a line in the log)
  // Are pictures read upside down on this PC? (Vote of CarPortsFind.) Sure: once one side is three cars ahead. Early: the models looked at before that, looked at again should it be so.
  static bool turned,sure;static int lean;static readonly List<VehicleInfo> early=new List<VehicleInfo>();
  static string Path_{get{return Path.Combine(ColossalFramework.IO.DataLocation.localApplicationData,"RaceLab Lamps.txt");}}
  // Unity's thread. Never null.
  public static LampSpots Of(VehicleInfo v){LampSpots s;if(ReferenceEquals(v,null))return nobody;if(known.TryGetValue(v,out s))return s;s=Guess(v);known[v]=s;try{if(!read)Load();string line,name,stamp;LampSpots f;if(file.TryGetValue(v.name,out line)&&LampRules.Read(line,out name,out stamp,out f)&&stamp==Stamp(v)){known[v]=f;return f;}if(todo.Count<Ahead*4)todo.Add(v);}catch(Exception ex){Oops(v,ex);}return s;}
  static readonly LampSpots nobody=LampRules.Guess(new Vector3(1.8f,1.45f,4.5f),0,true);
  // This one next: the player's own, the one on the turntable.
  public static void First(VehicleInfo v){Of(v);int k=todo.IndexOf(v);if(k>0){todo.RemoveAt(k);todo.Insert(0,v);}}
  public static bool Busy{get{return work!=null||todo.Count>0;}}
  static LampSpots Guess(VehicleInfo v){Vector3 size=v.m_generatedInfo!=null?v.m_generatedInfo.m_size:Vector3.zero;bool bike=CarBook.LooksBike(v);CarFacts f=CarBook.Of(v);CarType t=f!=null?f.Type:CarType.Street;LampSpots s=LampRules.Guess(size,bike?2:t==CarType.Truck||t==CarType.Van?1:0,t==CarType.Muscle||t==CarType.Exotic||t==CarType.Street||t==CarType.Police);s.Electric=Electric(v);Vector3[] a=Authors(v,bike,size,size.z*.5f);if(a!=null)s.Head=a;return s;}
  // An electric car makes no fire: by the sound its maker gave it.
  static bool Electric(VehicleInfo v){if(v.m_effects!=null)foreach(VehicleInfo.Effect e in v.m_effects)if(e.m_effect!=null&&e.m_effect.name.IndexOf("Electric",StringComparison.OrdinalIgnoreCase)>=0)return true;return false;}
  // m_lightPositions are counted from the front of the far-away model where the lamp asks for that (LightEffect.m_alignment), as LightEffect.RenderEffect does.
  static Vector3[] Authors(VehicleInfo v,bool bike,Vector3 size,float nose){if(v.m_lightPositions==null||v.m_lightPositions.Length==0)return null;Bounds b=v.m_lodMeshData!=null?v.m_lodMeshData.m_bounds:new Bounds(new Vector3(0f,size.y*.5f,0f),size);List<Vector3> at=new List<Vector3>();if(v.m_effects!=null)foreach(VehicleInfo.Effect e in v.m_effects)if((e.m_vehicleFlagsRequired&(Vehicle.Flags.Emergency1|Vehicle.Flags.Emergency2))==0)Heads(e.m_effect,v,b,at,0);
   return LampRules.Authors(at.ToArray(),size.x*.5f,size.y,nose,bike);}
  static void Heads(EffectInfo e,VehicleInfo v,Bounds b,List<Vector3> at,int deep){if(e==null||deep>6)return;LightEffect l=e as LightEffect;if(l!=null){Light u=l.GetComponent<Light>();if(u==null||u.type!=LightType.Spot||l.transform.forward.y<-.6f)return;Vector3 p=l.m_position;if(l.m_positionIndex>=0){if(l.m_positionIndex>=v.m_lightPositions.Length)return;p=v.m_lightPositions[l.m_positionIndex];}LightEffect.Alignment a=l.m_alignment;
    if((a&LightEffect.Alignment.Left)!=0)p.x+=b.min.x;if((a&LightEffect.Alignment.Right)!=0)p.x+=b.max.x;if((a&LightEffect.Alignment.Down)!=0)p.y+=b.min.y;if((a&LightEffect.Alignment.Up)!=0)p.y+=b.max.y;if((a&LightEffect.Alignment.Backward)!=0)p.z+=b.min.z;if((a&LightEffect.Alignment.Forward)!=0)p.z+=b.max.z;at.Add(p);return;}
   MultiEffect m=e as MultiEffect;if(m!=null&&m.m_effects!=null){foreach(MultiEffect.SubEffect s in m.m_effects)Heads(s.m_effect,v,b,at,deep+1);return;}Vector3 w,d;EffectInfo in_=Wrapped(e,out w,out d);if(in_!=null)Heads(in_,v,b,at,deep+1);}
  // Is there a headlight in this effect of a car's? (As RmLights.Own looks for them.)
  internal static bool HasHead(EffectInfo e,int deep){if(e==null||deep>6)return false;LightEffect l=e as LightEffect;if(l!=null){Light u=l.GetComponent<Light>();return u!=null&&u.type==LightType.Spot&&l.transform.forward.y>-.6f;}MultiEffect m=e as MultiEffect;if(m!=null&&m.m_effects!=null){foreach(MultiEffect.SubEffect s in m.m_effects)if(HasHead(s.m_effect,deep+1))return true;return false;}Vector3 at,way;EffectInfo i=Wrapped(e,out at,out way);return i!=null&&at.z>=0f&&HasHead(i,deep+1);}
  // The mod "Vehicle Effects" puts each of its effects into one of its own kind, with a place. By reflection: it need not be there.
  static Type wrap;static FieldInfo wIn,wPar,wPos,wDir;
  public static EffectInfo Wrapped(EffectInfo e,out Vector3 at,out Vector3 way){at=way=Vector3.zero;if(e==null)return null;Type t=e.GetType();if(t.Name!="VehicleEffectWrapper")return null;if(wrap!=t){wrap=t;wIn=t.GetField("m_wrappedEffect");wPar=t.GetField("m_params");wPos=wPar!=null?wPar.FieldType.GetField("m_position"):null;wDir=wPar!=null?wPar.FieldType.GetField("m_direction"):null;}
   if(wIn==null||wPos==null||wDir==null)return null;object p=wPar.GetValue(e);at=(Vector3)wPos.GetValue(p);way=(Vector3)wDir.GetValue(p);return wIn.GetValue(e) as EffectInfo;}
  // Lamps or pipes put on by hand with that mod count for more than what is seen.
  static void ByHand(VehicleInfo v,LampSpots s){if(v.m_effects==null)return;List<Vector3> tail=null,pipe=null;foreach(VehicleInfo.Effect e in v.m_effects){Vector3 at,way;EffectInfo i=Wrapped(e.m_effect,out at,out way);if(i==null||!(at.z<0f)||!(at.y>0f)||at.y>3f)continue;string n=i.name+" "+e.m_effect.name;if(Has(n,"tail")||Has(n,"brake")){if(tail==null)tail=new List<Vector3>();if(tail.Count<2)tail.Add(at);}else if((Has(n,"smoke")||Has(n,"exhaust"))&&at.y<1f){if(pipe==null)pipe=new List<Vector3>();if(pipe.Count<4)pipe.Add(at);}}
   if(tail!=null)s.Tail=tail.ToArray();if(pipe!=null){s.Pipe=pipe.ToArray();s.Seen=true;}}
  static bool Has(string n,string w){return n.IndexOf(w,StringComparison.OrdinalIgnoreCase)>=0;}
  static string Stamp(VehicleInfo v){Mesh m=v.m_mesh;Texture t=v.m_material!=null?v.m_material.mainTexture:null;int k=v.m_effects!=null?v.m_effects.Length:0;return (m!=null?m.vertexCount:0)+":"+(t!=null?t.width:0)+":"+k+":"+(m!=null?Mathf.RoundToInt(m.bounds.size.z*1000f):0);}
  // One small step, once a frame. calm: nobody would feel a hitch (a menu, a garage, a countdown, standing still, paused).
  public static void Step(bool calm,float dt){if(work!=null){Work w=work;try{if(w.Step<Last){if(!calm)return;watch.Reset();watch.Start();Read(w);watch.Stop();worst=Math.Max(worst,(float)watch.Elapsed.TotalMilliseconds);return;}if(!w.Done)return;work=null;if(w.Out!=null)Found(w);}catch(Exception ex){Drop();Oops(w.Info,ex);}return;}
   if(todo.Count==0||!calm||(rest-=dt)>0f)return;rest=.1f;VehicleInfo v=todo[0];todo.RemoveAt(0);if(v!=null&&v.m_mesh!=null&&v.m_mesh.isReadable&&v.m_material!=null)work=new Work{Info=v};else if(v!=null)try{ByHand(v,Of(v));}catch(Exception ex){Oops(v,ex);}}
  static void Found(Work w){VehicleInfo v=w.Info;looked++;LampSpots s=LampRules.Join(Guess(v),w.Out,v.m_generatedInfo!=null?Authors(v,CarBook.LooksBike(v),v.m_generatedInfo.m_size,w.Out.Front):null,Electric(v));ByHand(v,s);Copy(s,known[v]);file[v.name]=LampRules.Write(v.name,w.Stamp,s);dirty=true;
   if(sure)return;early.Add(v);lean+=w.Out.Vote;if(Math.Abs(lean)<3)return;sure=true;turned=lean<0;if(turned)foreach(VehicleInfo e in early)if(e!=null){file.Remove(e.name);if(known.ContainsKey(e))todo.Insert(0,e);}early.Clear();}
  static void Drop(){work=null;if(shot!=null)RenderTexture.ReleaseTemporary(shot);shot=null;}
  // Some fifteen frames: the shape in two parts, then the picture and the lamps' picture, each drawn small on the graphics card and fetched in four strips two frames later (fetched at once it would hold the frame up).
  const int Wait=2,Shape=2,One=1+Wait+Strips,Last=Shape+2*One;
  static void Read(Work w){VehicleInfo v=w.Info;int k=w.Step++;if(k==0){Mesh m=v.m_mesh;w.In=new PortsIn{V=m.vertices,Uv=m.uv,Turned=turned};w.Stamp=Stamp(v);if(w.In.V.Length==0||w.In.Uv.Length!=w.In.V.Length||w.In.V.Length>60000)Drop();return;}
   PortsIn p=w.In;if(k==1){p.T=v.m_mesh.triangles;Color32[] c=v.m_mesh.colors32;p.Wheel=new bool[p.V.Length];if(c.Length==p.V.Length)for(int i=0;i<c.Length;i++)p.Wheel[i]=c[i].r>127;if(!sure&&v.m_generatedInfo!=null)p.Maker=Authors(v,CarBook.LooksBike(v),v.m_generatedInfo.m_size,v.m_mesh.bounds.max.z);return;}
   bool lamps=k>=Shape+One;int at=k-Shape-(lamps?One:0);if(at==0){Texture t=lamps?v.m_material.HasProperty("_ACIMap")?v.m_material.GetTexture("_ACIMap"):null:v.m_material.mainTexture;if(t!=null)Shoot(t,lamps);else w.Step+=One-1;}
   else if(at>Wait){Color32[] to=lamps?lamp_??(lamp_=new Color32[N*N]):main_??(main_=new Color32[N*N]);Strip(to,at-Wait-1);if(at==One-1){if(lamps){p.Lamp=to;p.LampN=N;}else{p.Main=to;p.MainN=N;}RenderTexture.ReleaseTemporary(shot);shot=null;}}
   if(w.Step>=Last&&!ThreadPool.QueueUserWorkItem(Look,w))Drop();}
  static void Shoot(Texture t,bool straight){RenderTexture was=RenderTexture.active;try{shot=RenderTexture.GetTemporary(N,N,0,RenderTextureFormat.ARGB32,straight?RenderTextureReadWrite.Linear:RenderTextureReadWrite.sRGB);Graphics.Blit(t,shot);}finally{RenderTexture.active=was;}}
  static void Strip(Color32[] to,int n){const int h=N/Strips;RenderTexture was=RenderTexture.active;try{RenderTexture.active=shot;if(page==null)page=new Texture2D(N,h,TextureFormat.RGB24,false,true){hideFlags=HideFlags.HideAndDontSave};page.ReadPixels(new Rect(0f,n*h,N,h),0,0,false);}finally{RenderTexture.active=was;}Color32[] c=page.GetPixels32();Array.Copy(c,0,to,n*h*N,c.Length);}
  static void Look(object o){Work w=(Work)o;try{w.Out=CarPortsFind.Find(w.In);}catch(Exception){w.Out=null;}finally{w.In=null;w.Done=true;}} // (another thread: arrays only)
  internal static void Same(LampSpots a,LampSpots b){Copy(a,b);} // (v22: the same lamps for a car with pipes of its owner's: RmKits.cs)
  static void Copy(LampSpots a,LampSpots b){b.Head=a.Head;b.Tail=a.Tail;b.Pipe=a.Pipe;b.HeadWide=a.HeadWide;b.TailWide=a.TailWide;b.Bore=a.Bore;b.Rear=a.Rear;b.Front=a.Front;b.Seen=a.Seen;b.Electric=a.Electric;b.By=a.By;} // (whoever holds it sees the new places)
  static void Load(){read=true;if(!File.Exists(Path_))return;foreach(string l in File.ReadAllLines(Path_)){string n,st;LampSpots s;if(file.Count<4000&&LampRules.Read(l,out n,out st,out s))file[n]=l;}}
  // When the mode ends and when the city closes: never while driving.
  public static void Save(){if(looked>0){Debug.Log("[RaceLab] Lamps and pipes: "+looked+" models looked at, the longest step "+worst.ToString("0.0")+" ms, pictures "+(sure?turned?"upside down (put right)":"the right way up":"not yet sure ("+lean+")"));looked=0;worst=0f;}if(!dirty||!sure&&lean<0)return;dirty=false;try{string[] all=new string[file.Count];file.Values.CopyTo(all,0);SafeFile.Lines(Path_,all);}catch(Exception ex){Oops(null,ex);}}
  // (a job still being worked out keeps its pictures: the next one gets new ones)
  public static void Forget(){Save();known.Clear();todo.Clear();early.Clear();if(!sure)lean=0;Drop();main_=lamp_=null;if(page!=null)UnityEngine.Object.Destroy(page);page=null;}
  static void Oops(VehicleInfo v,Exception ex){if(errors++<5)Debug.LogWarning("[RaceLab] Lamps and pipes of "+(v!=null?v.name:"the file")+": "+ex);}
 }
}
