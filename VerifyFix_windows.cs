// Offline tests: the city-side windows (StreetUI.cs). See VerifyStreet.cs.
using System;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;
using CitiesStreetRacing;
public static partial class VerifyHarmony {
 const BindingFlags AllOf=BindingFlags.Instance|BindingFlags.Static|BindingFlags.Public|BindingFlags.NonPublic|BindingFlags.DeclaredOnly;
 // Two windows with one number share a place on the screen, and Unity draws the contents of one in the other.
 static void V20_WindowIds(){Dictionary<int,string> seen=new Dictionary<int,string>();Module mod=typeof(UiWindow).Module;
  foreach(Type t in typeof(UiWindow).Assembly.GetTypes()){List<MethodBase> all=new List<MethodBase>(t.GetMethods(AllOf));all.AddRange(t.GetConstructors(AllOf));foreach(MethodBase m in all){MethodBody b=m.GetMethodBody();if(b==null)continue;byte[] il=b.GetILAsByteArray();
    // ldc.i4 <number>, ldstr <title>
    for(int i=0;il!=null&&i+9<il.Length;i++){if(il[i]!=0x20||il[i+5]!=0x72)continue;int id=BitConverter.ToInt32(il,i+1);if(id<984300||id>984499)continue;string title;try{title=mod.ResolveString(BitConverter.ToInt32(il,i+6));}catch(Exception){continue;}
     string had;if(seen.TryGetValue(id,out had))Fail("windows: \""+title+"\" and \""+had+"\" both have number "+id);else seen[id]=title;}}}
  Require(seen.Count>=7,"windows: each has a number of its own ("+seen.Count+" found)");}
 // Esc closes the RaceLab window in front instead of opening the game's menu: the game's method is there and is asked first.
 static void V20_WindowEsc(){MethodInfo game=typeof(GameKeyShortcuts).GetMethod("Escape",BindingFlags.Instance|BindingFlags.NonPublic|BindingFlags.Public,null,Type.EmptyTypes,null),mine=typeof(UiInput).GetMethod("Escape");
  Require(game!=null&&game.ReturnType==typeof(void)&&mine!=null&&mine.ReturnType==typeof(bool)&&mine.GetParameters().Length==0,"windows: Esc reaches them before the game's menu");bool was=Street.Active;Street.Active=false;try{Require(UiInput.Escape(),"windows: without a city Esc is the game's own");}finally{Street.Active=was;}}
 // The racer page asks for the car's figures once a second, a slider in the garage eight times: only a change is worked out anew.
 static void V20_PanelMeasure(){RmSpec s=RmSpec.For(CarType.Van,new Vector3(2f,2f,5f),1f);RmFigures a=RmTune.Measure(s);System.Diagnostics.Stopwatch w=System.Diagnostics.Stopwatch.StartNew();RmFigures b=new RmFigures();for(int i=0;i<100;i++)b=RmTune.Measure(RmSpec.For(CarType.Van,new Vector3(2f,2f,5f),1f));double ms=w.Elapsed.TotalMilliseconds/100.0;
  Require(ms<1.0&&a.T100==b.T100&&a.Kmh==b.Kmh&&a.Stop==b.Stop&&a.Corner==b.Corner,"windows: the same car isn't measured again ("+ms.ToString("0.000")+" ms)");
  s.Accel*=1.3f;RmFigures c=RmTune.Measure(s);Require(c.T100>0f&&c.T100<a.T100,"windows: a stronger engine is measured ("+a.T100.ToString("0.00")+" s, then "+c.T100.ToString("0.00")+" s)");
  foreach(FieldInfo f in typeof(RmSpec).GetFields(BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic)){RmSpec x=RmSpec.For(CarType.Van,new Vector3(2f,2f,5f),1f);float[] k=RmTune.Key(x);if(f.FieldType==typeof(float))f.SetValue(x,(float)f.GetValue(x)+.01f);else if(f.FieldType==typeof(int))f.SetValue(x,(int)f.GetValue(x)+1);else if(f.FieldType==typeof(Vector3))f.SetValue(x,(Vector3)f.GetValue(x)*1.01f);else if(f.FieldType.IsEnum)f.SetValue(x,Enum.ToObject(f.FieldType,((int)f.GetValue(x)+1)%3));else continue;
   float[] n=RmTune.Key(x);bool same=true;for(int i=0;i<k.Length;i++)same&=k[i]==n[i];if(same)Fail("windows: a change of "+f.Name+" doesn't count for the car's figures");}}
}
