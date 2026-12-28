using System;
using System.IO;
using UnityEngine;
namespace CitiesStreetRacing {
 // Saving a settings file so that it can't be lost: the new one is written beside the old one (name.tmp) and only takes
 // its place once it is whole. A crash or a full disk while saving leaves the old settings as they were.
 // (Every method throws on failure: the callers log it.)
 public static class SafeFile {
  static readonly object gate=new object();static readonly System.Text.Encoding plain=new System.Text.UTF8Encoding(false);
  public static void Binary(string path,Action<BinaryWriter> write){MemoryStream m=new MemoryStream();BinaryWriter w=new BinaryWriter(m);write(w);w.Flush();Put(path,m.ToArray());}
  public static void Text(string path,Action<TextWriter> write){MemoryStream m=new MemoryStream();StreamWriter w=new StreamWriter(m,plain);write(w);w.Flush();Put(path,m.ToArray());}
  // (what is written is put together first, outside the lock: the callers take locks of their own while they write)
  static void Put(string path,byte[] all){lock(gate){string t=path+".tmp";File.WriteAllBytes(t,all);Into(t,path);}}
  public static void Lines(string path,params string[] lines){Text(path,w=>{foreach(string l in lines)w.WriteLine(l);});}
  static void Into(string t,string path){if(!File.Exists(path)){File.Move(t,path);return;}
   try{File.Replace(t,path,null);}catch(Exception){if(!File.Exists(t))throw;File.Delete(path);File.Move(t,path);}} /* (a disk that can't swap two files in one go) */
  // When the mod is switched on: a file that was being swapped in when the game went down is put in its place, and what
  // is left of a save that never finished is cleared away. Only our own names.
  public static void Recover(string folder){try{if(string.IsNullOrEmpty(folder)||!Directory.Exists(folder))return;foreach(string t in Directory.GetFiles(folder,"*.tmp")){string n=Path.GetFileName(t);if(!Ours(n))continue;
     string path=t.Substring(0,t.Length-4);try{if(File.Exists(path))File.Delete(t);else File.Move(t,path);}catch(Exception ex){Debug.LogWarning("[RaceLab] "+n+": "+ex.Message);}}}catch(Exception ex){Debug.LogWarning("[RaceLab] Settings folder: "+ex.Message);}}
  public static bool Ours(string name){return name.EndsWith(".tmp",StringComparison.Ordinal)&&(name.StartsWith("RaceLab",StringComparison.Ordinal)||name.StartsWith("StreetRacing.",StringComparison.Ordinal)||name=="CityDrama.settings.tmp");}
 }
}
