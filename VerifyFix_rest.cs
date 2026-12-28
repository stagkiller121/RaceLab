// Offline tests of the review of what lies between the parts (v20): threads, settings files, the mod's life. See VerifyStreet.cs.
using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;
using UnityEngine;
using CitiesStreetRacing;
public static partial class VerifyHarmony {
 // Everything of the mod's that runs on the game's simulation thread: every job handed to it (SimulationManager.AddAction),
 // the frame and save callbacks, every patch on the simulation. None may ask Unity for anything (the game crashed from
 // that in v18 and v19); an object's name is the one thing Unity gives any thread, and the game itself asks for it there.
 static void V20_RestThreads(){Assembly mod=typeof(GarageDrive).Assembly;BindingFlags any=BindingFlags.Static|BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic|BindingFlags.DeclaredOnly;
  List<KeyValuePair<string,MethodBase>> all=new List<KeyValuePair<string,MethodBase>>();int jobs=0,patches=0;
  foreach(Type t in mod.GetTypes())foreach(string n in new[]{"OnBeforeSimulationFrame","OnAfterSimulationFrame","OnBeforeSimulationTick","OnAfterSimulationTick","OnSaveData","OnLoadData"}){MethodInfo m=t.GetMethod(n,any);if(m!=null)all.Add(new KeyValuePair<string,MethodBase>(t.Name+"."+n,m));}
  Dictionary<int,MethodBase> tokens=new Dictionary<int,MethodBase>();Module mo=mod.ManifestModule;Func<byte[],int,MethodBase> call=(il,i)=>{int token=BitConverter.ToInt32(il,i),table=token>>24;if(table!=6&&table!=10)return null;MethodBase r;if(!tokens.TryGetValue(token,out r)){try{r=mo.ResolveMethod(token);}catch(Exception){r=null;}tokens[token]=r;}return r;};
  foreach(Type t in mod.GetTypes()){if(t.ContainsGenericParameters)continue;foreach(MethodInfo m in t.GetMethods(any)){MethodBody b=m.IsAbstract?null:m.GetMethodBody();if(b==null)continue;byte[] il=b.GetILAsByteArray();MethodBase job=null;
    for(int i=0;i+5<=il.Length;i++){if(il[i]==0xFE&&il[i+1]==0x06&&i+6<=il.Length){MethodBase f=call(il,i+2);if(f!=null&&f.DeclaringType.Assembly==mod)job=f;}else if(il[i]==0x6F&&job!=null){MethodBase f=call(il,i+1);if(f!=null&&f.Name=="AddAction"&&f.DeclaringType.Name=="SimulationManager"){jobs++;all.Add(new KeyValuePair<string,MethodBase>("a job from "+t.Name+"."+m.Name,job));job=null;}}}}}
  // (what is drawn or belongs to the interface is Unity's own thread)
  Harmony h=new Harmony("verify.rest");foreach(string t in new[]{"CitiesStreetRacing.Pursuits","RoadDrama.CrashEngine","CitiesStreetRacing.Street","CitiesRaceLab.RaceDirector","CitiesRaceLab.Incidents"})mod.GetType(t,true).GetMethod("Install",BindingFlags.Public|BindingFlags.NonPublic|BindingFlags.Static).Invoke(null,new object[]{h});RmHooks.Install(h);
  foreach(MethodBase o in Harmony.GetAllPatchedMethods()){if(o.Name.StartsWith("Render")||o.Name=="OnProcessKeyEvent"||o.DeclaringType.Name=="UIView")continue;HarmonyLib.Patches p=Harmony.GetPatchInfo(o);foreach(IEnumerable<Patch> set in new IEnumerable<Patch>[]{p.Prefixes,p.Postfixes,p.Finalizers})foreach(Patch q in set)if(q.PatchMethod.DeclaringType.Assembly==mod){patches++;all.Add(new KeyValuePair<string,MethodBase>(q.PatchMethod.DeclaringType.Name+"."+q.PatchMethod.Name+" on "+o.DeclaringType.Name+"."+o.Name,q.PatchMethod));}}
  Require(jobs>30&&patches>30,"background threads: "+jobs+" jobs and "+patches+" patches found");List<MethodBase> roots=new List<MethodBase>();foreach(KeyValuePair<string,MethodBase> r in all)if(!roots.Contains(r.Value))roots.Add(r.Value);
  // (all in one go: each method is looked at once, whoever calls it)
  List<string> bad=EngineCalls(mod,roots.ToArray());bad.RemoveAll(b=>b.EndsWith("> Object.get_name"));
  Require(bad.Count==0,"background threads: none of them asks Unity for anything"+(bad.Count>0?": "+string.Join("; ",bad.ToArray()):""));}
 // Two windows of one number share their place on the screen and, open together, one body: the garage and the race's results did.
 static void V20_RestWindows(){BindingFlags any=BindingFlags.Static|BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic|BindingFlags.DeclaredOnly;ConstructorInfo made=typeof(UiWindow).GetConstructors()[0];List<int> ids=new List<int>();string twice="";
  foreach(Type t in typeof(UiWindow).Assembly.GetTypes()){if(t.ContainsGenericParameters)continue;foreach(MethodInfo m in t.GetMethods(any)){MethodBody b=m.IsAbstract?null:m.GetMethodBody();if(b==null)continue;byte[] il=b.GetILAsByteArray();int id=0;
    for(int i=0;i+5<=il.Length;i++){int v=BitConverter.ToInt32(il,i+1);if(il[i]==0x20&&v>984000&&v<985000)id=v;else if(il[i]==0x73&&v==made.MetadataToken){if(ids.Contains(id))twice+=" "+id+" ("+t.Name+")";ids.Add(id);}}}}
  Require(ids.Count>=6&&!ids.Contains(0)&&twice.Length==0,"windows: "+ids.Count+" of them, each with a number of its own"+twice);}
 // The garage's file is swapped in whole, as the other settings are; a spoilt racer's file can't make a car of no weight.
 static void V20_RestSaves(){string dir=Path.Combine(Path.GetTempPath(),"sr-verify-fix-restsaves"),was=(string)typeof(Plat).GetField("folder",BindingFlags.Static|BindingFlags.NonPublic).GetValue(null);if(Directory.Exists(dir))Directory.Delete(dir,true);Directory.CreateDirectory(dir);FieldInfo at=typeof(Plat).GetField("folder",BindingFlags.Static|BindingFlags.NonPublic);BindingFlags any=BindingFlags.Static|BindingFlags.NonPublic|BindingFlags.Public;
  FieldInfo shop=typeof(RacerMode).GetField("Shop",any),read=typeof(RacerMode).GetField("read",any),readShop=typeof(RacerMode).GetField("readShop",any);object shopWas=shop.GetValue(null);int rivals=RacerMode.Rivals;try{at.SetValue(null,dir);string cfg=Path.Combine(dir,"RaceLabRacer.cfg"),gar=Path.Combine(dir,"RaceLabGarage.cfg");
   File.WriteAllText(cfg,"car=Some Car\nskill=NaN\nspeed=NaN\nsound=Infinity\nrivals=5\nnonsense\npaint=2\nhudsize=NaN\nwins=");read.SetValue(null,false);readShop.SetValue(null,false);typeof(RacerMode).GetMethod("Read",any).Invoke(null,null);
   Require(RmMath.Ok(RacerMode.Speed)&&RmMath.Ok(RacerMode.Skill)&&RmMath.Ok(RmSound.Volume)&&RmMath.Ok(RacerMode.HudSize)&&RacerMode.Rivals==5&&RacerMode.Model=="Some Car","settings: numbers that are none are left out, the rest is read");
   MethodInfo load=typeof(RacerMode).GetMethod("ReadShop",any),save=typeof(RacerMode).GetMethod("SaveShop",any);load.Invoke(null,null);RmGarage g=(RmGarage)shop.GetValue(null);Require(g.For("Some Car").Painted,"settings: the paint chosen in v19 is on the car in the garage");
   g.Cash=4321;save.Invoke(null,null);Require(File.Exists(gar)&&!File.Exists(gar+".tmp"),"settings: the garage is saved, nothing left beside it");
   File.SetAttributes(gar,FileAttributes.ReadOnly);g.Cash=5;save.Invoke(null,null);bool whole=File.Exists(gar);File.SetAttributes(gar,FileAttributes.Normal);readShop.SetValue(null,false);load.Invoke(null,null);g=(RmGarage)shop.GetValue(null);Require(whole&&(g.Cash==4321||g.Cash==5)&&g.For("Some Car").Painted,"settings: a file that can't be written to is not lost");}
  finally{RacerMode.Model="";RacerMode.Rivals=rivals;at.SetValue(null,was);shop.SetValue(null,shopWas);try{Directory.Delete(dir,true);}catch(Exception){}}}
}
