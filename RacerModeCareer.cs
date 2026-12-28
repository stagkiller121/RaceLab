using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using UnityEngine;
namespace CitiesStreetRacing {
 // v21, the career: which classes are open, the player's standing, the hookmen beaten. Plain data (no engine calls), kept in RaceLabCareer.cfg.
 public sealed partial class RmCareer {
  public int Open,Rep;                                       // Open: the best class cars can be bought in and raced (0 D .. 3 A)
  public readonly Dictionary<string,string> Notes=new Dictionary<string,string>(); // everything else, by name: each part of the mode keeps its own under its own prefix ("cup.", "best.", "cim." ...)
  public string Get(string k,string d=""){string v;return Notes.TryGetValue(k,out v)?v:d;}
  public int Num(string k,int d=0){int n;return int.TryParse(Get(k),NumberStyles.Integer,CultureInfo.InvariantCulture,out n)?n:d;}
  public float Real(string k,float d=0f){float n;return float.TryParse(Get(k),NumberStyles.Float,CultureInfo.InvariantCulture,out n)&&!float.IsNaN(n)&&!float.IsInfinity(n)?n:d;}
  public void Set(string k,string v){if(string.IsNullOrEmpty(k)||k.IndexOf('=')>=0||k.IndexOf('\n')>=0)return;if(v==null)Notes.Remove(k);else Notes[k]=v.Replace("\r"," ").Replace("\n"," ");}
  public void Set(string k,int v){Set(k,v.ToString(CultureInfo.InvariantCulture));}public void Set(string k,float v){Set(k,v.ToString("0.####",CultureInfo.InvariantCulture));}
  public int Add(string k,int n){int v=(int)Math.Max(int.MinValue,Math.Min(int.MaxValue,(long)Num(k)+n));Set(k,v);return v;}
  public string[] Write(){List<string> o=new List<string>{"version=1","open="+Open.ToString(CultureInfo.InvariantCulture),"rep="+Rep.ToString(CultureInfo.InvariantCulture)},k=new List<string>(Notes.Keys);k.Sort(StringComparer.Ordinal);foreach(string n in k)o.Add("n."+n+"="+Notes[n]);return o.ToArray();}
  public static RmCareer Read(string[] lines){RmCareer c=new RmCareer();if(lines==null)return c;foreach(string l in lines){if(l==null)continue;int e=l.IndexOf('=');if(e<1)continue;string k=l.Substring(0,e),v=l.Substring(e+1);int n;
    if(k=="open"&&int.TryParse(v,NumberStyles.Integer,CultureInfo.InvariantCulture,out n))c.Open=Math.Max(0,Math.Min(3,n));else if(k=="rep"&&int.TryParse(v,NumberStyles.Integer,CultureInfo.InvariantCulture,out n))c.Rep=Math.Max(0,n);else if(k.StartsWith("n.",StringComparison.Ordinal)&&k.Length>2&&c.Notes.Count<20000)c.Notes[k.Substring(2)]=v;}return c;}
 }
 public sealed partial class RacerMode {
  internal static RmCareer Career=new RmCareer();static bool readCareer;internal static bool CareerDirty; // main thread only
  static string careerFile{get{return Plat.Data("RaceLabCareer.cfg");}}
  internal static void ReadCareer(){if(readCareer)return;readCareer=true;try{if(File.Exists(careerFile))Career=RmCareer.Read(File.ReadAllLines(careerFile));}catch(Exception ex){Debug.LogWarning("[RaceLab] Career: "+ex.Message);try{File.Copy(careerFile,careerFile+".old",true);}catch(Exception){}}RmStock.Unlock(RmSigns.Parts(Career.Num("signs.all")));} /* (the parts the hidden signs have brought) */
  // At events only (a race over, a car bought, the mode left), never every frame: it writes a file. While driving set CareerDirty; it is written at the next such moment.
  internal static void SaveCareer(){CareerDirty=false;try{SafeFile.Lines(careerFile,Career.Write());}catch(Exception ex){Debug.LogWarning("[RaceLab] Career: "+ex.Message);}}
 }
}
