using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using ColossalFramework.Plugins;
using ColossalFramework.UI;
using Debug=UnityEngine.Debug;
using Th=System.Threading.Thread;
namespace CitiesStreetRacing {
 // Some mods let the city do its work on several processor cores at once. RaceLab hooks into the steps of the game's cars
 // and people, and kept its own lists there as one thread's own: called on two threads at once, a list like that can break,
 // or never come back from a look-up, and the city stands still. So (v22):
 //  - Every list those hooks look at is one of the two kinds below. Looking into them takes no lock and is as quick as an
 //    ordinary list, writing to them (now and then: a chase begins, a car is wrecked) is one thread at a time. Neither ever
 //    calls anything else while it is locked, so nothing can wait in a circle.
 //  - What the racing engine works with while it plans a car's next step is under one gate (RaceEngine.Gate).
 //  - The first time a hook is called on another thread than the city's own it is noted, with the mod that did it, and the
 //    player is told once.
 //  - Hooks are put into the game and taken out only while the city's thread stands still between two steps (Still).
 public static class SimGuard {
  static volatile int city,first; // the thread the city works on, and Unity's
  static volatile bool seen,untold;static volatile string[] trail=new string[0];
  /* (Th, not Thread: that name is taken in this namespace) */public static bool Seen{get{return seen;}} // hooks have been called on more than one thread
  public static volatile string By=""; // the mod that does it, once Unity's thread has looked it up
  // (on the city's thread, before each frame)
  internal static void Mine(){int me=Th.CurrentThread.ManagedThreadId;if(city!=me)city=me;}
  internal static void Main(){first=Th.CurrentThread.ManagedThreadId;}
  // Asked in the hooks that run for every car and person, for one number in sixteen.
  internal static void Look(uint id){if((id&15u)!=0u||seen)return;Look();}
  static void Look(){int me=Th.CurrentThread.ManagedThreadId,c=city;if(c==0||me==c||me==first)return;
   lock(typeof(SimGuard)){if(seen)return;try{trail=Trail(new StackTrace(false));}catch(Exception){}seen=untold=true;}}
  // Whose code is on the way here: neither the game's, nor Harmony's, nor ours.
  static string[] Trail(StackTrace t){List<string> l=new List<string>();for(int i=0;i<t.FrameCount;i++){MethodBase m=t.GetFrame(i).GetMethod();Type d=m==null?null:m.DeclaringType;if(d==null)continue;string n=d.Assembly.GetName().Name;if(!Known(n)&&!l.Contains(n))l.Add(n);}return l.ToArray();}
  public static bool Known(string n){return n==typeof(SimGuard).Assembly.GetName().Name||n=="Assembly-CSharp"||n=="Assembly-CSharp-firstpass"||n=="ColossalManaged"||n=="ICities"||n=="mscorlib"||n=="System"||n.StartsWith("System.")||n.StartsWith("UnityEngine")||n.StartsWith("Mono.")||n.StartsWith("0Harmony")||n.StartsWith("CitiesHarmony");}
  // The mod that is known to do it, for when its own code can't be seen on the way.
  const ulong Boost=3850568136;
  public static bool Sounds(string title){string t=(title??"").ToLowerInvariant();return t.Contains("multi-core")||t.Contains("multicore")||t.Contains("multi core")||t.Contains("multithread")||t.Contains("multi-thread")||t.Contains("parallel");}

  // ---- Unity's thread ----
  // Told once for each mod, when nothing else is open and nobody is driving.
  internal static void Tell(){if(!untold)return;
   try{if(By.Length==0){By=Find();Debug.Log("[RaceLab] The city is worked on by several threads at once ("+By+"). RaceLab's lists are made for that.");} /* (the crash recorder notes this line too) */
    if(RacerMode.On||UIView.library==null||UIView.HasModalInput())return;untold=false;string f=Plat.Data("RaceLab.told");List<string> told=new List<string>();if(File.Exists(f))told.AddRange(File.ReadAllLines(f));if(told.Contains(By))return;told.Add(By);SafeFile.Lines(f,told.ToArray());
    UIView.library.ShowModal<ExceptionPanel>("ExceptionPanel").SetMessage("RaceLab and "+By,Words(By),false);}
   catch(Exception ex){untold=false;Debug.LogWarning("[RaceLab] Several threads: "+ex.Message);}}
  public static string Words(string by){return "This city is worked on by several processor cores at once, which is what \""+by+"\" does. RaceLab is ready for that and goes on as usual.\n\nThe game itself was not made for it. If cars or people behave oddly, or the game freezes or closes, try the city without that mod first.\n\nRaceLab only says this once.";}
  static string Find(){string sounds=null;foreach(PluginManager.PluginInfo p in PluginManager.instance.GetPluginsInfo()){if(p==null||!p.isEnabled)continue;
    foreach(Assembly a in p.GetAssemblies())if(a!=null&&Array.IndexOf(trail,a.GetName().Name)>=0)return CrashRecorder.Title(p);
    string t=CrashRecorder.Title(p);if(p.publishedFileID.AsUInt64==Boost)sounds=t;else if(sounds==null&&Sounds(t))sounds=t;}
   return sounds??(trail.Length>0?trail[0]:"another mod");}

  // ---- the city's thread stands still ----
  // It waits for Unity's thread to let it do the next frame. So once it has done what it was given, it does nothing until
  // the code that asked here (on Unity's thread) is through and Unity's own next frame comes. False: it was not through in
  // time; then the caller goes on as it always did.
  static readonly FieldInfo ahead=typeof(SimulationManager).GetField("m_updateCounter",BindingFlags.Instance|BindingFlags.NonPublic),inside=typeof(SimulationManager).GetField("m_inSimulationStep",BindingFlags.Instance|BindingFlags.NonPublic),turn=typeof(SimulationManager).GetField("m_simulationFrameLock",BindingFlags.Instance|BindingFlags.NonPublic|BindingFlags.Public);
  internal static bool Still(string what){try{SimulationManager sm=SimulationManager.instance;if(ahead==null||inside==null||turn==null||sm.m_simulationThread==null||Th.CurrentThread==sm.m_simulationThread)return false;if(!sm.m_simulationThread.IsAlive)return true;
    if(Still(turn.GetValue(sm),()=>(int)ahead.GetValue(sm)<=0&&!(bool)inside.GetValue(sm),1000))return true;Debug.Log("[RaceLab] The city was busy for a second; going on without waiting ("+what+").");}catch(Exception ex){Debug.LogWarning("[RaceLab] Waiting for the city: "+ex.Message);}return false;}
  public static bool Still(object turn,Func<bool> idle,int ms){if(turn==null)return false;Stopwatch w=Stopwatch.StartNew();do{if(System.Threading.Monitor.TryEnter(turn,5)){try{if(idle())return true;}finally{System.Threading.Monitor.Exit(turn);}}Th.Sleep(1);}while(w.ElapsedMilliseconds<ms);return false;}
 }

 // A list by number that any thread may look into while another changes it. (Values that are objects are never null.)
 public class Shared<K,T>:IEnumerable<KeyValuePair<K,T>> {
  readonly Dictionary<K,T> all=new Dictionary<K,T>();readonly object gate=new object();volatile int count;volatile KeyValuePair<K,T>[] pairs;volatile K[] keys;volatile T[] values;
  public int Count{get{return count;}}
  public bool ContainsKey(K k){T v;return TryGetValue(k,out v);}
  public bool TryGetValue(K k,out T v){if(count==0){v=default(T);return false;}lock(gate)return all.TryGetValue(k,out v);}
  public T this[K k]{get{T v;if(!TryGetValue(k,out v))throw new KeyNotFoundException();return v;}set{lock(gate){all[k]=value;Changed();Slot(k,value,true);}}}
  // False: somebody was there first, and stays.
  public bool TryAdd(K k,T v){lock(gate){if(all.ContainsKey(k))return false;all[k]=v;Changed();Slot(k,v,true);return true;}}
  public bool Remove(K k){if(count==0)return false;lock(gate){if(!all.Remove(k))return false;Changed();Slot(k,default(T),false);return true;}}
  public void Clear(){lock(gate){foreach(K k in all.Keys)Slot(k,default(T),false);all.Clear();Changed();}}
  void Changed(){count=all.Count;pairs=null;keys=null;values=null;}
  // (under the lock: where a quicker look-up keeps its own)
  protected virtual void Slot(K k,T v,bool on){}
  // What is in it now; made anew only after a change. Never written to.
  public KeyValuePair<K,T>[] Pairs{get{KeyValuePair<K,T>[] p=pairs;if(p!=null)return p;lock(gate){if((p=pairs)==null){p=new KeyValuePair<K,T>[all.Count];int i=0;foreach(KeyValuePair<K,T> e in all)p[i++]=e;pairs=p;}return p;}}}
  public K[] Keys{get{K[] p=keys;if(p!=null)return p;lock(gate){if((p=keys)==null){p=new K[all.Count];all.Keys.CopyTo(p,0);keys=p;}return p;}}}
  public T[] Values{get{T[] p=values;if(p!=null)return p;lock(gate){if((p=values)==null){p=new T[all.Count];all.Values.CopyTo(p,0);values=p;}return p;}}}
  public Each<KeyValuePair<K,T>> GetEnumerator(){return new Each<KeyValuePair<K,T>>(Pairs);}
  IEnumerator<KeyValuePair<K,T>> IEnumerable<KeyValuePair<K,T>>.GetEnumerator(){return ((IEnumerable<KeyValuePair<K,T>>)Pairs).GetEnumerator();}
  IEnumerator IEnumerable.GetEnumerator(){return Pairs.GetEnumerator();}
 }
 // The same by a vehicle's or a person's number, for the hooks that ask for every one of them: no lock to look into it.
 // (Most ask in vain, so the first question is one look into a flat row.)
 public sealed class ById<T>:Shared<ushort,T> {
  readonly bool[] has=new bool[65536];readonly T[][] pages=new T[256][];readonly bool objects=!typeof(T).IsValueType;
  public new bool ContainsKey(ushort id){return has[id];}
  public new bool TryGetValue(ushort id,out T v){if(!has[id]){v=default(T);return false;}v=pages[id>>8][id&255];return !objects||(object)v!=null;} /* (null: taken out this very moment) */
  public new T this[ushort id]{get{T v;if(!TryGetValue(id,out v))throw new KeyNotFoundException();return v;}set{base[id]=value;}}
  // (a value is there before it is said to be, and said to be gone before it goes)
  protected override void Slot(ushort id,T v,bool on){if(on){T[] p=pages[id>>8];if(p==null)pages[id>>8]=p=new T[256];p[id&255]=v;Th.MemoryBarrier();has[id]=true;}else{has[id]=false;Th.MemoryBarrier();if(objects)pages[id>>8][id&255]=v;}}
 }
 // A short list that is gone through far more often than it changes: every change makes a new one, so whoever is going
 // through the old one gets to its end.
 public sealed class Few<T>:IEnumerable<T> {
  volatile T[] a=new T[0];readonly object gate=new object();
  public int Count{get{return a.Length;}}
  public T this[int i]{get{return a[i];}}
  public void Add(T t){lock(gate){T[] o=a,n=new T[o.Length+1];Array.Copy(o,n,o.Length);n[o.Length]=t;a=n;}}
  public bool Remove(T t){lock(gate){int i=Array.IndexOf(a,t);if(i<0)return false;Out(i);return true;}}
  public void RemoveAt(int i){lock(gate)if(i>=0&&i<a.Length)Out(i);}
  void Out(int i){T[] o=a,n=new T[o.Length-1];Array.Copy(o,n,i);Array.Copy(o,i+1,n,i,n.Length-i);a=n;}
  public int RemoveAll(Predicate<T> match){lock(gate){T[] o=a;int k=0;for(int i=0;i<o.Length;i++)if(match(o[i]))k++;if(k==0)return 0;List<T> n=new List<T>(o.Length);foreach(T t in o)if(!match(t))n.Add(t);a=n.ToArray();return o.Length-n.Count;}}
  public bool Contains(T t){return Array.IndexOf(a,t)>=0;}
  public void Clear(){lock(gate)if(a.Length>0)a=new T[0];}
  public T[] ToArray(){return (T[])a.Clone();}
  public Each<T> GetEnumerator(){return new Each<T>(a);}
  IEnumerator<T> IEnumerable<T>.GetEnumerator(){return ((IEnumerable<T>)a).GetEnumerator();}
  IEnumerator IEnumerable.GetEnumerator(){return a.GetEnumerator();}
 }
 // (going through one makes no garbage)
 public struct Each<T> {
  readonly T[] a;int i;internal Each(T[] a){this.a=a;i=-1;}
  public bool MoveNext(){return ++i<a.Length;}
  public T Current{get{return a[i];}}
 }
}
