using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
namespace CitiesStreetRacing {
 // v33 (user: "if a player wants to join a server then the mod will show the list of mods needed ... the total size ... the download
 // progress ... And when they leave the game, all of those temporarily downloaded assets and mods are deleted automatically").
 // The multiplayer itself is CSM's. It only lets somebody in whose switched-on assets have exactly the names of the host's, and
 // answers "Mods don't match" with the host's names. RaceLab at the host adds the Workshop numbers to that answer, for a joiner who
 // has RaceLab too. Here: that list, what has to be switched on and off, and the record of what to undo. No engine calls (VerifyV33.cs).
 // JoinDownloads.cs has the rest.
 public sealed class JpItem {
  public const byte Asset=0,Mod=1,Helper=2; // Helper: a mod others need, that CSM doesn't compare (Harmony)
  public ulong Id;public byte Kind;public List<string> Names=new List<string>();
  public string Title;public long Size=-1;public float Part;public int State; // Title, Size: what Steam says (-1: not known)
  public const int Waiting=0,Coming=1,Here=2,Failed=3;
  public string Name{get{return !string.IsNullOrEmpty(Title)?Title:Names.Count>0?Names[0]:Id.ToString(CultureInfo.InvariantCulture);}}
 }
 // Something of the player's own that CSM compares, or would if it were on.
 public sealed class JpThing {public string Name="";public ulong Id;public bool On;public object What;}

 public static class JoinList {
  public const string Mark="RaceLab downloads:1:";public const int Most=20000;
  // The joiner says in a number CSM doesn't use (how many mods they have) that they can read the list.
  const int Flag=0x524C0000;public static int Ask(int mods){return Flag|Math.Max(0,Math.Min(mods,0xFFFF));}public static bool Asked(int mods){return (mods&~0xFFFF)==Flag;}
  static void Num(List<byte> b,ulong v){while(v>127){b.Add((byte)(v&127|128));v>>=7;}b.Add((byte)v);}
  static ulong Num(byte[] b,ref int at){ulong v=0;for(int s=0;s<64;s+=7){if(at>=b.Length)throw new FormatException("too short");byte c=b[at++];v|=(ulong)(c&127)<<s;if((c&128)==0)return v;}throw new FormatException("no number");}
  // names: the host's list as CSM sends it; an item's names are places in it.
  public static string Write(List<string> names,List<JpItem> items){Dictionary<string,int> at=new Dictionary<string,int>();for(int i=0;i<names.Count;i++)if(names[i]!=null&&!at.ContainsKey(names[i]))at[names[i]]=i;List<byte> b=new List<byte>();List<JpItem> l=new List<JpItem>();foreach(JpItem i in items)if(i.Id!=0&&l.Count<Most)l.Add(i);Num(b,(ulong)l.Count);
   foreach(JpItem i in l){Num(b,i.Id);b.Add(i.Kind);if(i.Kind==JpItem.Helper){byte[] s=Encoding.UTF8.GetBytes(i.Names.Count>0?i.Names[0]:"");Num(b,(ulong)s.Length);b.AddRange(s);continue;}List<int> n=new List<int>();foreach(string s in i.Names){int k;if(s!=null&&at.TryGetValue(s,out k)&&!n.Contains(k))n.Add(k);}Num(b,(ulong)n.Count);foreach(int k in n)Num(b,(ulong)k);}
   return Mark+Convert.ToBase64String(b.ToArray());}
  // Takes the list out of what the host sent (all: afterwards only the names). null: there is none, or it can't be read. It comes from
  // somebody else's computer: nothing in it is trusted, and nothing is done with it before the player agrees.
  public static List<JpItem> Take(List<string> all){if(all==null)return null;string t=null;for(int i=all.Count-1;i>=0;i--)if(all[i]!=null&&all[i].StartsWith("RaceLab downloads:",StringComparison.Ordinal)){t=all[i];all.RemoveAt(i);}
   if(t==null||!t.StartsWith(Mark,StringComparison.Ordinal))return null;try{byte[] b=Convert.FromBase64String(t.Substring(Mark.Length));int at=0;ulong n=Num(b,ref at);if(n>Most)return null;List<JpItem> l=new List<JpItem>();HashSet<ulong> seen=new HashSet<ulong>();
    for(ulong i=0;i<n;i++){JpItem q=new JpItem{Id=Num(b,ref at)};if(at>=b.Length)return null;q.Kind=b[at++];ulong c=Num(b,ref at);if(q.Kind>JpItem.Helper||c>Most)return null;
     if(q.Kind==JpItem.Helper){if(at+(int)c>b.Length||c>400)return null;q.Names.Add(Encoding.UTF8.GetString(b,at,(int)c));at+=(int)c;}else for(ulong k=0;k<c;k++){ulong w=Num(b,ref at);if(w>=(ulong)all.Count)return null;q.Names.Add(all[(int)w]);}
     if(q.Id!=0&&seen.Add(q.Id))l.Add(q);}
    return l;}catch(Exception){return null;}}

  // CSM wants the same names, each as often. mine: what is here; ids: what the host has of the Workshop. on, off: what to switch;
  // the answer: the names that are missing even then. Their own things stay on where they can.
  public static List<string> Fit(List<string> host,List<JpThing> mine,HashSet<ulong> ids,List<JpThing> on,List<JpThing> off){Dictionary<string,int> want=new Dictionary<string,int>();foreach(string s in host){int k;want.TryGetValue(s??"",out k);want[s??""]=k+1;}HashSet<JpThing> used=new HashSet<JpThing>();
   for(int pass=0;pass<4;pass++)foreach(JpThing t in mine){if(used.Contains(t)||pass==0&&!(t.On&&t.Id!=0&&ids.Contains(t.Id))||pass==1&&!(t.Id!=0&&ids.Contains(t.Id))||pass==2&&!t.On)continue;int k;if(!want.TryGetValue(t.Name??"",out k)||k<=0)continue;want[t.Name??""]=k-1;used.Add(t);if(!t.On)on.Add(t);}
   foreach(JpThing t in mine)if(t.On&&!used.Contains(t))off.Add(t);List<string> miss=new List<string>();foreach(KeyValuePair<string,int> w in want)for(int k=0;k<w.Value;k++)miss.Add(w.Key);miss.Sort(string.CompareOrdinal);return miss;}
  // What of it to download for the missing names; left: the names no Workshop item has (the host made those, or got them elsewhere).
  // here: is this item on this computer already?
  public static List<JpItem> Need(List<string> miss,List<JpItem> items,Func<JpItem,bool> here,List<string> left){HashSet<string> open=new HashSet<string>(miss);List<JpItem> l=new List<JpItem>();HashSet<string> got=new HashSet<string>();
   foreach(JpItem i in items){bool any=false;if(i.Kind==JpItem.Helper)any=!here(i);else if(!here(i))foreach(string n in i.Names)if(open.Contains(n)){any=true;got.Add(n);}if(any)l.Add(i);}
   foreach(string n in open)if(!got.Contains(n))left.Add(n);left.Sort(string.CompareOrdinal);if(l.TrueForAll(i=>i.Kind==JpItem.Helper)&&miss.Count==0)l.Clear();return l;}

  // ---- words ----
  public static string Bytes(long b){if(b<0)return "?";double v=b;if(v<1024*1024)return Math.Max(b>0?1:0,Math.Round(v/1024)).ToString("0",CultureInfo.InvariantCulture)+" KB";v/=1024*1024;if(v<1000)return v.ToString(v<10?"0.0":"0",CultureInfo.InvariantCulture)+" MB";return (v/1024).ToString("0.0",CultureInfo.InvariantCulture)+" GB";}
  public static long Sum(List<JpItem> l,out int unknown){long s=0;unknown=0;foreach(JpItem i in l)if(i.Size>=0)s+=i.Size;else unknown++;return s;}
  public static string Total(List<JpItem> l){int u;long s=Sum(l,out u);if(l.Count==0)return "nothing";if(u==l.Count)return "size not known yet";return Bytes(s)+(u>0?" and "+u+" of unknown size":"");}
  // How far all of it is, 0 to 1: by size where that is known (what isn't counts like the average).
  public static float Done(List<JpItem> l){if(l.Count==0)return 1f;int u;long s=Sum(l,out u);double mean=l.Count>u&&s>0?s/(double)(l.Count-u):1,all=0,got=0;foreach(JpItem i in l){double w=i.Size>0?i.Size:mean;all+=w;got+=w*(i.State==JpItem.Here?1f:i.State==JpItem.Coming?Math.Max(0f,Math.Min(1f,i.Part)):0f);}return (float)(got/Math.Max(1e-9,all));}
  public static string Left(double seconds){if(double.IsNaN(seconds)||seconds<0||seconds>86400)return "";if(seconds<60)return "less than a minute left";int m=(int)Math.Round(seconds/60);return m<90?"about "+m+(m==1?" minute left":" minutes left"):"about "+(m/60)+" hours left";}
 }

 // What there is to undo, on disk before anything is done: the items RaceLab subscribed to (never one the player had), and what of
 // their own it switched. After a crash the next start puts it right.
 public sealed class JoinUndo {
  public readonly List<ulong> Subs=new List<ulong>();public readonly Dictionary<string,bool> Assets=new Dictionary<string,bool>(),Mods=new Dictionary<string,bool>();public long Size; // name -> how it was
  public bool Empty{get{return Subs.Count==0&&!States;}}public bool States{get{return Assets.Count>0||Mods.Count>0;}}
  public string[] Lines(){List<string> l=new List<string>{"RaceLab: what was downloaded or switched to join a server, undone when the game closes or starts again","size\t"+Size.ToString(CultureInfo.InvariantCulture)};foreach(ulong i in Subs)l.Add("item\t"+i.ToString(CultureInfo.InvariantCulture));foreach(KeyValuePair<string,bool> a in Assets)l.Add("asset\t"+(a.Value?"1":"0")+"\t"+a.Key);foreach(KeyValuePair<string,bool> a in Mods)l.Add("mod\t"+(a.Value?"1":"0")+"\t"+a.Key);return l.ToArray();}
  public static JoinUndo Read(string[] lines){JoinUndo u=new JoinUndo();foreach(string s in lines??new string[0]){string[] a=(s??"").Split(new[]{'\t'},3);ulong n;long z;if(a[0]=="item"&&a.Length>1&&ulong.TryParse(a[1],NumberStyles.Integer,CultureInfo.InvariantCulture,out n)&&n!=0&&!u.Subs.Contains(n))u.Subs.Add(n);else if(a[0]=="size"&&a.Length>1&&long.TryParse(a[1],NumberStyles.Integer,CultureInfo.InvariantCulture,out z))u.Size=Math.Max(0,z);else if(a.Length==3&&a[2].Length>0&&(a[1]=="0"||a[1]=="1")){if(a[0]=="asset")u.Assets[a[2]]=a[1]=="1";else if(a[0]=="mod")u.Mods[a[2]]=a[1]=="1";}}return u;}
  // The first note of how something was counts: a second switch must not forget it.
  public static void Was(Dictionary<string,bool> d,string name,bool on){if(!string.IsNullOrEmpty(name)&&name.IndexOf('\n')<0&&name.IndexOf('\r')<0&&!d.ContainsKey(name))d[name]=on;}
 }
}
