// Offline tests of what the review of v22 found. See VerifyStreet.cs.
using System;
using System.IO;
using System.Reflection;
using UnityEngine;
using CitiesStreetRacing;
public static partial class VerifyHarmony {
 const BindingFlags AnyStatic=BindingFlags.Static|BindingFlags.NonPublic|BindingFlags.Public;
 // A limit night takes an ordinary race of the own class, never a way of the player's own, a boss, a lower class or one that has a limit already.
 static void V22_ReviewLimit(){MethodInfo m=typeof(RacerMode).GetMethod("MayLimit",AnyStatic);Require(m!=null,"review: the limit night's rule is there");Func<RmRules,bool,bool> may=(q,known)=>(bool)m.Invoke(null,new object[]{q,known,2});
  Require(may(new RmRules{Class=2,Kind=-1},true)&&may(new RmRules{Class=2,Kind=3,Pay=1.1f},true)&&may(null,false),"review: a race for the own class can become a limit night");
  Require(!may(null,true)&&!may(new RmRules{Class=1,Pay=.65f},true)&&!may(new RmRules{Class=2,Tag="boss:1"},true)&&!may(new RmRules{Class=2,Limited=true},true)&&!may(new RmRules{Class=2,Slip=true},true),"review: other races stay what they are");
  Require(new RmRules{Night=7}.Copy().Night==7&&new RmRules().Night==-1,"review: a race remembers which night it belongs to");}
 // The working room is used again: what an earlier car left there changes nothing.
 static void V22_ReviewSkin(){Func<float,SkinMap> one=k=>{SkinMap.Part p=CuCar();for(int i=0;i<p.V.Length;i++)p.V[i]=new Vector3(p.V[i].x*k,p.V[i].y,p.V[i].z*(2f-k));return SkinMap.Make(new[]{p},512);};SkinMap a=one(1f),other=one(1.3f),b=one(1f);Require(a!=null&&b!=null&&other!=null&&other.Scale!=a.Scale,"review: three cars are laid out");
  bool same=a.Fit.V.Length==b.Fit.V.Length&&a.Painted==b.Painted&&a.GlassShare==b.GlassShare;for(int i=0;same&&i<a.Kind.Length;i++)same=a.Kind[i]==b.Kind[i]&&a.Shade[i]==b.Shade[i]&&a.Tall[i]==b.Tall[i];Require(same,"review: a car's skin doesn't depend on the car before it");}
 // A part of loading that goes wrong is left out, the rest goes on.
 static void V22_ReviewParts(){Type l=typeof(RacerMode).Assembly.GetType("CitiesStreetRacing.Loading");MethodInfo m=l.GetMethod("Part",AnyStatic);bool after=false;m.Invoke(null,new object[]{"test, meant to fail",(Action)(()=>{throw new InvalidOperationException("meant to fail");})});m.Invoke(null,new object[]{"test",(Action)(()=>{after=true;})});Require(after,"review: one part that fails doesn't stop the next");
  foreach(string t in new[]{"LeagueSave","TrackSave","SprintSave"}){Assembly mod=typeof(RacerMode).Assembly;Type s=mod.GetType("CitiesStreetRacing."+t),of=mod.GetType("CitiesStreetRacing."+(t=="LeagueSave"?"League":t=="TrackSave"?"Tracks":"Street"));ICities.SerializableDataExtensionBase o=(ICities.SerializableDataExtensionBase)Activator.CreateInstance(s);NoteSave note=new NoteSave();o.OnCreated(note);FieldInfo p=of.GetField("Pending",AnyStatic);object was=p.GetValue(null);
   try{p.SetValue(null,new byte[]{1});o.OnSaveData();Require(note.Wrote==0,"review: "+t+" leaves the save alone while its data was never put back");p.SetValue(null,null);o.OnSaveData();Require(note.Wrote==1,"review: "+t+" saves as ever otherwise");}finally{p.SetValue(null,was);}}}
 // A save that only counts what is written into it.
 sealed class NoteSave:ICities.ISerializableData {public int Wrote;public ICities.IManagers managers{get{return null;}}public string[] EnumerateData(){return new string[0];}public byte[] LoadData(string id){return null;}public void SaveData(string id,byte[] data){Wrote++;}public void EraseData(string id){}public bool SaveGame(string name){return false;}public bool LoadGame(string name){return false;}}
 // Best times and ghosts of the lighter cars: put aside, never deleted; the course stays known.
 static void V22_ReviewOldTimes(){PropertyInfo prop=typeof(RacerMode).GetProperty("Career",AnyStatic);FieldInfo field=typeof(RacerMode).GetField("Career",AnyStatic);RmCareer c=(RmCareer)(field!=null?field.GetValue(null):prop.GetValue(null,null));Require(c!=null,"review: there is a career");System.Collections.Generic.Dictionary<string,string> was=new System.Collections.Generic.Dictionary<string,string>(c.Notes);
  try{c.Notes.Clear();c.Set("time.abc","61.50|3");c.Set("best.jump","312");MethodInfo old=typeof(RacerMode).GetMethod("OldJump",AnyStatic);old.Invoke(null,null);Require(c.Get("time.abc")==""&&c.Get("oldtime.abc")=="61.50|3"&&c.Get("best.jump")==""&&RmCourse.Best(c,"abc")<0f,"review: best times from before v22 are put aside");
   Require(RmCourse.Set(c,"abc",80f),"review: a slower time counts now");old.Invoke(null,null);Require(RmCourse.Best(c,"abc")==80f,"review: that happens once only");}finally{c.Notes.Clear();foreach(System.Collections.Generic.KeyValuePair<string,string> p in was)c.Notes[p.Key]=p.Value;}
  RmEvent e=new RmEvent{Name="Test",Kind=RmKind.Sprint,Laps=1,Length=900f,Start=new Vector3(10f,0f,10f),Facing=Vector3.forward,Cp=new[]{new Vector3(10f,0f,500f),new Vector3(10f,0f,900f)}};RmGhost g=new RmGhost{City="c",Model="m",Key=RmCourse.Key(e),Time=42f,E=e};for(int i=0;i<30;i++)g.Add(new Vector3(10f,0f,10f+i),0f);MemoryStream m=new MemoryStream();g.Write(new BinaryWriter(m));byte[] b=m.ToArray();
  RmGhost now=RmGhost.Read(new BinaryReader(new MemoryStream(b)),false);Require(now!=null&&now.Time==42f&&now.N==30,"review: a ghost of today is read as it was");b[3]=0x31;RmGhost then=RmGhost.Read(new BinaryReader(new MemoryStream(b)),false);Require(then!=null&&then.N==0&&then.Time>9e4f&&then.E.Cp.Length==2,"review: an old ghost only remembers its course");}
 // A car sold and then lent for a test drive comes as the shop has it; its old paint is remembered for the day it is theirs again.
 static void V22_ReviewSold(){RmGarage g=new RmGarage();g.Owned.Add("a");g.Owned.Add("b");RmBuild b=new RmBuild{Model="a",Painted=true,Glow=3};g.Builds["a"]=b;Require(g.Sell("a",100)&&g.For("a").Painted,"review: a car is sold, its paint remembered");g.Lent="a";RmBuild n=g.For("a");Require(!n.Painted&&n.Glow==0,"review: the lent one is the shop's");g.Lent="";Require(g.For("a").Painted,"review: only while it is lent");}
 // Switched off, no shop of the city's own is turned into a car shop unless the player asks for one.
 static void V22_ReviewShopsOff(){Require(!CarShopRules.Turn(true,false,0f)&&CarShopRules.Turn(true,true,0f)&&CarShopRules.Turn(true,false,1e6f)&&!CarShopRules.Turn(false,true,1e6f),"review: when a standing shop becomes a car shop");}
}
