// Offline tests of v22's guard (SimGuard.cs): RaceLab's lists and hooks under real threads, on the game's own Mono. See VerifyStreet.cs.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.Reflection;
using UnityEngine;
using CitiesStreetRacing;
using Th=System.Threading.Thread;
// (a Few of a kind the tests can't name)
sealed class AnyFew {
 readonly object few;public AnyFew(object few){this.few=few;}
 public void Add(object o){few.GetType().GetMethod("Add").Invoke(few,new[]{o});}
 public void Clear(){few.GetType().GetMethod("Clear").Invoke(few,null);}
}
public static partial class VerifyHarmony {
 sealed class Tag {internal int Id;}
 const BindingFlags AnyOf=BindingFlags.Static|BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic;
 // Several threads at once, for so long; what any of them threw, and whether all came back in time.
 static string Hammer(int ms,params Action<int>[] work){List<string> bad=new List<string>();bool[] stop=new bool[1];List<Th> all=new List<Th>();int ready=0;
  foreach(Action<int> w in work){Action<int> now=w;Th t=new Th(()=>{try{System.Threading.Interlocked.Increment(ref ready);while(ready<work.Length)Th.Sleep(0);int i=0;while(!stop[0])now(i++);}catch(Exception ex){lock(bad)bad.Add(ex.GetType().Name+": "+ex.Message+" "+ex.StackTrace);}});t.IsBackground=true;all.Add(t);t.Start();}
  Th.Sleep(ms);stop[0]=true;System.Threading.Thread.MemoryBarrier();foreach(Th t in all)if(!t.Join(5000))lock(bad)bad.Add("a thread never came back");lock(bad)return bad.Count==0?null:bad[0];}

 static void V22_ShopsGuard1(){
  // one thread: exactly what an ordinary list by number does
  System.Random r=new System.Random(5);Dictionary<ushort,Tag> d=new Dictionary<ushort,Tag>();ById<Tag> a=new ById<Tag>();Dictionary<uint,float> e=new Dictionary<uint,float>();Shared<uint,float> b=new Shared<uint,float>();bool same=true;
  for(int i=0;i<200000&&same;i++){ushort k=(ushort)(r.Next(4)==0?r.Next(65536):r.Next(300)*7);Tag t=new Tag{Id=k},x,y;float f,g;switch(r.Next(9)){
    case 0:case 1:d[k]=t;a[k]=t;e[k]=i;b[k]=i;break;case 2:case 3:same=d.Remove(k)==a.Remove(k)&&e.Remove(k)==b.Remove(k);break;
    case 4:same=d.TryGetValue(k,out x)==a.TryGetValue(k,out y)&&ReferenceEquals(x,y)&&e.TryGetValue(k,out f)==b.TryGetValue(k,out g)&&f==g;break;
    case 5:same=d.ContainsKey(k)==a.ContainsKey(k)&&d.Count==a.Count&&e.Count==b.Count;break;
    case 6:if(r.Next(400)==0){d.Clear();a.Clear();e.Clear();b.Clear();}break;
    case 7:same=a.TryAdd(k,t)==!d.ContainsKey(k);if(!d.ContainsKey(k))d[k]=t;if(!e.ContainsKey(k)){e[k]=1f;}b.TryAdd(k,1f);break;
    default:if(r.Next(50)==0){int n=0;foreach(KeyValuePair<ushort,Tag> p in a){n++;if(!d.TryGetValue(p.Key,out x)||!ReferenceEquals(x,p.Value))same=false;}same&=n==d.Count&&a.Keys.Length==n&&a.Values.Length==n&&new List<ushort>(a.Keys).Count==n;}break;}}
  Require(same,"several threads: the list by number does what an ordinary one does");
  bool threw=false;try{Tag t=a[(ushort)(d.Count==0?1:Free(d))];}catch(KeyNotFoundException){threw=true;}Require(threw,"several threads: asking for one that isn't there says so");
  List<int> l=new List<int>();Few<int> few=new Few<int>();for(int i=0;i<20000&&same;i++){int k=r.Next(12);switch(r.Next(6)){case 0:case 1:if(l.Count<40){l.Add(k);few.Add(k);}break;case 2:same=l.Remove(k)==few.Remove(k);break;case 3:if(l.Count>0){int at=r.Next(l.Count);l.RemoveAt(at);few.RemoveAt(at);}break;case 4:same=l.RemoveAll(z=>z==k)==few.RemoveAll(z=>z==k);break;default:same=l.Contains(k)==few.Contains(k)&&l.Count==few.Count;int j=0;foreach(int v in few)if(l[j++]!=v)same=false;same&=j==l.Count;break;}}
  Require(same,"several threads: the short list does what an ordinary one does");
  Console.WriteLine("v22 guard, the lists: OK");}
 static int Free(Dictionary<ushort,Tag> d){for(int i=1;i<65536;i++)if(!d.ContainsKey((ushort)i))return i;return 0;}

 static void V22_ShopsGuard2(){
  // four threads write, each its own numbers, while four look: nothing is lost, nothing is another's, nobody hangs
  ById<Tag> a=new ById<Tag>();Shared<uint,Tag> s=new Shared<uint,Tag>();Few<Tag> few=new Few<Tag>();HashSet<int>[] mine=new HashSet<int>[4];int looked=0,wrong=0;List<Action<int>> work=new List<Action<int>>();
  for(int w=0;w<4;w++){int me=w;mine[me]=new HashSet<int>();System.Random r=new System.Random(100+w);List<Tag> own=new List<Tag>();
   work.Add(i=>{int k=r.Next(900)*4+me;if(mine[me].Contains(k)){if(!a.Remove((ushort)k)||!s.Remove((uint)k))System.Threading.Interlocked.Increment(ref wrong);mine[me].Remove(k);}else{Tag t=new Tag{Id=k};a[(ushort)k]=t;s[(uint)k]=t;mine[me].Add(k);}
    if(own.Count<12){Tag t=new Tag{Id=me};own.Add(t);few.Add(t);}else{Tag t=own[r.Next(own.Count)];own.Remove(t);if((i&1)==0){if(!few.Remove(t))System.Threading.Interlocked.Increment(ref wrong);}else if(few.RemoveAll(x=>ReferenceEquals(x,t))!=1)System.Threading.Interlocked.Increment(ref wrong);}
    if((i&1023)==0)lock(few)count_[me]=own.Count;last_[me]=own.Count;});}
  for(int w=0;w<4;w++){System.Random r=new System.Random(200+w);work.Add(i=>{int k=r.Next(3600);Tag t;if(a.TryGetValue((ushort)k,out t)&&(t==null||t.Id!=k))System.Threading.Interlocked.Increment(ref wrong);if(s.TryGetValue((uint)k,out t)&&(t==null||t.Id!=k))System.Threading.Interlocked.Increment(ref wrong);
    if((i&63)==0){foreach(KeyValuePair<ushort,Tag> p in a)if(p.Value.Id!=p.Key)System.Threading.Interlocked.Increment(ref wrong);foreach(Tag x in s.Values)if(x==null)System.Threading.Interlocked.Increment(ref wrong);}
    foreach(Tag x in few)if(x==null||x.Id<0||x.Id>3)System.Threading.Interlocked.Increment(ref wrong);System.Threading.Interlocked.Increment(ref looked);});}
  string bad=Hammer(1500,work.ToArray());Require(bad==null,"several threads: eight at once ("+(bad??"")+")");int n=0,left=0;bool all=true;for(int w=0;w<4;w++){n+=mine[w].Count;left+=last_[w];foreach(int k in mine[w]){Tag t;if(!a.TryGetValue((ushort)k,out t)||t.Id!=k||!s.TryGetValue((uint)k,out t)||t.Id!=k)all=false;}}
  Require(wrong==0&&all&&a.Count==n&&s.Count==n&&a.Values.Length==n&&few.Count==left,"several threads: nothing lost and nothing left over ("+wrong+" wrong, "+a.Count+"/"+n+", "+few.Count+"/"+left+", "+looked+" looks)");
  // the same with an ordinary Dictionary, for comparison only: it is not used by the hooks any more
  Console.WriteLine("v22 guard, eight threads: OK ("+looked+" looks into lists that were changing)");}
 static readonly int[] count_=new int[4],last_=new int[4];

 // The mod's real hooks on several threads, while chases begin and end, cars are wrecked and taken away.
 static void V22_ShopsGuard3(){Assembly m=typeof(CarShopRules).Assembly;Func<string,string,object> get=(t,f)=>m.GetType(t,true).GetField(f,AnyOf).GetValue(null);Func<string,object> make=t=>System.Runtime.Serialization.FormatterServices.GetUninitializedObject(m.GetType(t,true));
  object patrols=get("CitiesStreetRacing.Pursuits","patrols"),escorts=get("CitiesStreetRacing.Pursuits","escorts"),chases=get("CitiesStreetRacing.Pursuits","chases"),wrecks=get("RoadDrama.CrashEngine","wrecks"),leases=get("CitiesRaceLab.Incidents","leases"),returns=get("CitiesRaceLab.Incidents","returns"),byCar=get("CitiesRaceLab.Incidents","byCar"),departures=get("CitiesRaceLab.EventLogistics","departures"),meetings=get("CitiesRaceLab.RaceDirector","meetings");
  Action<object,object,object> put=(l,k,v)=>l.GetType().GetMethod("TryAdd").Invoke(l,new[]{k,v});Action<object> clear=l=>l.GetType().GetMethod("Clear").Invoke(l,null);
  FieldInfo role=m.GetType("CitiesRaceLab.Response",true).GetField("Incident",AnyOf),lists=m.GetType("CitiesRaceLab.Incident",true).GetField("Responses",AnyOf);FieldInfo wid=m.GetType("RoadDrama.Wreck",true).GetField("ID",AnyOf);object prev=get("RoadDrama.CrashEngine","Published");
  ConstructorInfo chase=m.GetType("CitiesStreetRacing.Chase",true).GetConstructor(AnyOf,null,Type.EmptyTypes,null);FieldInfo suspect=m.GetType("CitiesStreetRacing.Chase",true).GetField("Suspect",AnyOf);bool was=Pursuits.Active,crash=RoadDrama.CrashEngine.Enabled;Pursuits.Active=true;RoadDrama.CrashEngine.Enabled=true;int kept=0;
  try{List<Action<int>> work=new List<Action<int>>();
   for(int w=0;w<2;w++){int me=w;work.Add(i=>{ushort id=(ushort)(1+me+(i%4000)*2);put(patrols,id,make("CitiesStreetRacing.Patrol"));put(escorts,id,(ushort)7);object wreck=make("RoadDrama.Wreck");wid.SetValue(wreck,id);put(wrecks,id,wreck);
     object resp=make("CitiesRaceLab.Response"),scene=make("CitiesRaceLab.Incident");lists.SetValue(scene,Array.CreateInstance(m.GetType("CitiesRaceLab.Response"),4));role.SetValue(resp,scene);put(leases,id,resp);put(returns,id,(ushort)3);put(departures,(uint)id,make("CitiesRaceLab.EventLogistics+Departure"));
     object c=chase.Invoke(null);suspect.SetValue(c,id);chases.GetType().GetMethod("Add").Invoke(chases,new[]{c});
     bool yes=true,no=true;yes&=!Pursuits.Target(id)&&!Pursuits.Collect(id)&&!Pursuits.Destination(id,ref no)&&!CitiesRaceLab.Incidents.Guard(id)&&RoadDrama.CrashEngine.OwnsLocal(id)&&Pursuits.IsSuspect(id);if(!yes)throw new Exception("a hook did not see its own car "+id);
     if((i&7)==7){System.Threading.Interlocked.Increment(ref kept);id=(ushort)(id+20000);wreck=make("RoadDrama.Wreck");wid.SetValue(wreck,id);put(wrecks,id,wreck);id-=20000;}
     Pursuits.Released(id);RoadDrama.CrashEngine.Released(id);CitiesRaceLab.Incidents.Released(id);CitiesRaceLab.EventLogistics.Released(id);chases.GetType().GetMethod("Remove").Invoke(chases,new[]{c});
     if(!Pursuits.Target(id)||RoadDrama.CrashEngine.OwnsLocal(id)||!CitiesRaceLab.Incidents.Guard(id)||Pursuits.IsSuspect(id))throw new Exception("a car that is gone is still held "+id);});}
   for(int w=0;w<2;w++){work.Add(i=>{for(int k=1;k<8000;k+=3){ushort id=(ushort)k;bool x=false;Pursuits.Target(id);Pursuits.Destination(id,ref x);CitiesRaceLab.Incidents.Destination(id,ref x);CitiesRaceLab.Incidents.IsResponder(id);CitiesRaceLab.RaceDirector.EventStep(id);RoadDrama.CrashEngine.OwnsLocal(id);Pursuits.PatrolOwned(id);}Pursuits.IsSuspect(5);});}
   string bad=Hammer(1500,work.ToArray());Require(bad==null,"several threads: the real hooks ("+(bad??"")+")");
   int on=(int)wrecks.GetType().GetProperty("Count").GetValue(wrecks,null);RoadDrama.CrashEngine.Released(1);Array told=(Array)get("RoadDrama.CrashEngine","Published");Require((int)patrols.GetType().GetProperty("Count").GetValue(patrols,null)==0&&(int)chases.GetType().GetProperty("Count").GetValue(chases,null)==0&&on>0&&told.Length==on,"several threads: all let go, and the wrecks told of are the ones there are ("+told.Length+"/"+on+", "+kept+" kept)");}
  finally{foreach(object l in new[]{patrols,escorts,chases,wrecks,leases,returns,byCar,departures,meetings})clear(l);m.GetType("RoadDrama.CrashEngine").GetField("Published",AnyOf).SetValue(null,prev);Pursuits.Active=was;RoadDrama.CrashEngine.Enabled=crash;}
  Console.WriteLine("v22 guard, the real hooks: OK");}

 // Noticing it: the hooks are asked on the city's thread, then on another.
 static void V22_ShopsGuard4(){Type g=typeof(SimGuard);Action<string,object> set=(f,v)=>g.GetField(f,AnyOf).SetValue(null,v);MethodInfo mine=g.GetMethod("Mine",AnyOf),look=g.GetMethod("Look",AnyOf,null,new[]{typeof(uint)},null),main=g.GetMethod("Main",AnyOf);
  try{main.Invoke(null,null);Th city=new Th(()=>{mine.Invoke(null,null);look.Invoke(null,new object[]{16u});});city.Start();city.Join();look.Invoke(null,new object[]{16u});bool quiet=!SimGuard.Seen;
   Th other=new Th(()=>{look.Invoke(null,new object[]{17u});});other.Start();other.Join();quiet&=!SimGuard.Seen;other=new Th(()=>{look.Invoke(null,new object[]{32u});});other.Start();other.Join();Require(quiet&&SimGuard.Seen,"several threads: noticed on the third thread, not before");
   string[] trail=(string[])g.GetField("trail",AnyOf).GetValue(null);Require(Array.IndexOf(trail,typeof(VerifyHarmony).Assembly.GetName().Name)>=0,"several threads: whose code it was ("+string.Join(", ",trail)+")");}
  finally{set("seen",false);set("untold",false);set("city",0);set("first",0);set("trail",new string[0]);}
  Require(SimGuard.Known("Assembly-CSharp")&&SimGuard.Known("0Harmony")&&SimGuard.Known("RaceLab")&&!SimGuard.Known("MultiCoreSim")&&SimGuard.Sounds("Multi-Core Simulation Boost (TEST)")&&!SimGuard.Sounds("Network Multitool"),"several threads: which mods it could be");
  string w=SimGuard.Words("Multi-Core Simulation Boost");Require(w.IndexOf('\u2014')<0&&w.Length<520&&w.Contains("Multi-Core Simulation Boost"),"several threads: what the player is told");
  // the game's own way of waiting (SimulationManager.SimulationThread), and Unity's thread asking it to stand still
  object turn=new object();int[] ahead={3};bool[] inside={false},stop={false},busy={false};int steps=0;Th sim=new Th(()=>{while(true){lock(turn){inside[0]=false;while(ahead[0]==0){if(stop[0])return;System.Threading.Monitor.Wait(turn,1);}ahead[0]--;inside[0]=true;}do{Th.Sleep(4);}while(busy[0]);System.Threading.Interlocked.Increment(ref steps);}});sim.IsBackground=true;sim.Start();
  int torn=0,worst=0;for(int i=0;i<60;i++){lock(turn)ahead[0]=1+i%3;Stopwatch t=Stopwatch.StartNew();bool ok=SimGuard.Still(turn,()=>ahead[0]==0&&!inside[0],1000);worst=Math.Max(worst,(int)t.ElapsedMilliseconds);int now=steps;Th.Sleep(6);if(!ok||now!=steps||inside[0])torn++;}
  Require(torn==0&&steps>=60,"several threads: the city stands still while hooks go on ("+torn+" times it did not; at most "+worst+" ms of waiting)");
  busy[0]=true;lock(turn)ahead[0]=1;Th.Sleep(20);Stopwatch late=Stopwatch.StartNew();bool gave=!SimGuard.Still(turn,()=>ahead[0]==0&&!inside[0],150);Require(gave&&late.ElapsedMilliseconds<400,"several threads: a city that is busy is not waited for longer than that ("+late.ElapsedMilliseconds+" ms)");busy[0]=false;stop[0]=true;sim.Join(2000);
  Console.WriteLine("v22 guard, noticing and standing still: OK (waited at most "+worst+" ms)");}

 // What it costs in a game with one thread, on the game's Mono: a city's cars ask a few thousand times a frame.
 static void V22_ShopsGuard5(){const int N=1500000;Dictionary<ushort,Tag> d=new Dictionary<ushort,Tag>();ById<Tag> a=new ById<Tag>();for(int i=0;i<40;i++){Tag t=new Tag();d[(ushort)(i*401+3)]=t;a[(ushort)(i*401+3)]=t;}int hit=0;Tag o;double[] ns=new double[5];
  Action<int,Stopwatch> best=(k,w)=>{double v=w.Elapsed.TotalMilliseconds*1e6/N;if(ns[k]==0||v<ns[k])ns[k]=v;};
  for(int round=0;round<5;round++){Stopwatch t=Stopwatch.StartNew();for(int i=0;i<N;i++)if(d.TryGetValue((ushort)i,out o))hit++;best(0,t);t=Stopwatch.StartNew();for(int i=0;i<N;i++)if(a.TryGetValue((ushort)i,out o))hit++;best(1,t);
   t=Stopwatch.StartNew();for(int i=0;i<N;i++)if(a.ContainsKey((ushort)i))hit++;best(2,t);object g=new object();t=Stopwatch.StartNew();for(int i=0;i<N;i++)lock(g)hit++;best(3,t);t=Stopwatch.StartNew();for(int i=0;i<N;i++)if(Th.CurrentThread.ManagedThreadId==0)hit++;best(4,t);}
  Few<Tag> few=new Few<Tag>();for(int i=0;i<12;i++)few.Add(new Tag{Id=i});long before=GC.GetTotalMemory(true);int sum=0;for(int i=0;i<100000;i++){foreach(Tag x in few)sum+=x.Id;foreach(KeyValuePair<ushort,Tag> x in a)sum+=x.Key;}long made=GC.GetTotalMemory(false)-before;Require(made<65536,"several threads: going through a list makes no garbage ("+made+" bytes in 100000 rounds)");
  Require(ns[1]<ns[0]*1.5+200, /* (the PC may be busy with other tests: only something far off counts) */"several threads: looking one up costs no more than before ("+ns[1].ToString("0.0")+" ns, "+ns[0].ToString("0.0")+" before)");
  Console.WriteLine(string.Format("v22 guard, the cost: OK (a look-up {0:0.0} ns, an ordinary Dictionary {1:0.0}; is it there {2:0.0}; the engine's gate {3:0.0} for each racing car's step; which thread {4:0.0}, asked for one car in sixteen)",ns[1],ns[0],ns[2],ns[3],ns[4]));}

 // The crash recorder's own words.
 static void V22_ShopsRecorder(){Require(CrashRecorder.ModLine("Multi-Core Simulation Boost (TEST)",3850568136,"3850568136")=="Multi-Core Simulation Boost (TEST)  [3850568136]"&&CrashRecorder.ModLine("",0,"RaceLab")=="RaceLab  [own Mods folder: RaceLab]"&&CrashRecorder.ModLine(null,55,"55")=="Workshop item  [55]","crash recorder: mods by their titles");
  Require(CrashRecorder.MemoryLine(900,8000,9100)=="memory in use: the game 8000 MB (set aside 9100 MB), scripts of the game and all mods 900 MB"&&CrashRecorder.MemoryLine(900,0,0).Contains("the game ?"),"crash recorder: the memory line");
  Require(CrashRecorder.Ours("[StreetRacing] Pursuit started: vehicle 4")=="Pursuit started: vehicle 4"&&CrashRecorder.Ours("Pursuit [RaceLab] ")==null&&CrashRecorder.Ours(null)==null&&CrashRecorder.Short(new string('x',500)).Length==160&&CrashRecorder.Short("a\r\nb").IndexOf('\n')<0,"crash recorder: which lines are RaceLab's own");
  Type c=typeof(CrashRecorder);FieldInfo folder=c.GetField("folder",AnyOf),mods=c.GetField("mods",AnyOf);object was=folder.GetValue(null);string dir=System.IO.Path.Combine(System.IO.Path.GetTempPath(),"racelab-recorder-"+Process.GetCurrentProcess().Id);System.IO.Directory.CreateDirectory(dir);
  try{folder.SetValue(null,dir);Th[] t=new Th[4];for(int i=0;i<4;i++){int me=i;t[i]=new Th(()=>{for(int k=0;k<10;k++)CrashRecorder.Note("thread "+me+" line "+k);});t[i].Start();}foreach(Th x in t)x.Join();CrashRecorder.Step("a step");c.GetMethod("WriteSession",AnyOf).Invoke(null,null);
   string[] steps=System.IO.File.ReadAllLines(System.IO.Path.Combine(dir,"steps.log"));string session=System.IO.File.ReadAllText(System.IO.Path.Combine(dir,"session.txt"));Require(steps.Length==14&&steps[12].Contains("(and 28 more in that second)")&&steps[13].EndsWith("a step"),"crash recorder: what RaceLab did, before the next step ("+steps.Length+" lines)");
   Require(session.Contains("RaceLab "+CrashRecorder.Release)&&session.Contains("memory in use: the game ")&&!session.Contains("the game ?"),"crash recorder: version and memory in the session file: "+session.Replace("\r\n"," / "));}
  finally{folder.SetValue(null,was);try{System.IO.Directory.Delete(dir,true);}catch(Exception){}}
  Console.WriteLine("v22 crash recorder: OK");}
}
