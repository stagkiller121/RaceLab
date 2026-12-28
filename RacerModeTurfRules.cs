using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;
namespace CitiesStreetRacing {
 // v25, the rules (no Unity objects: VerifyV25Career.cs) of 32 rivals who come looking for the player and 40 crews that fight for districts.
 // Everything is kept in the career's notes: "terr.<city>.<part of town>" = "<crew>:<grip>", "terr.att.<city>" = "<part>|<crew>|<seconds left>".
 public enum TurfDid {None,Weaker,Taken,Stronger,Shaken,Lost}
 public static class RmTurf {
  public static readonly int[] Crews={1,2,3,5,6};                    // which of the city's crews (League.Crews) hold ground; 0 is the player's own
  public const int Full=100,Fresh=45;public const float PayEvery=600f,Notice=600f;public const int Pay=300,AllPay=10000,AllRep=500;
  static readonly Color[] colors={new Color(1f,.84f,.3f),new Color(.45f,.4f,1f),new Color(1f,.25f,.75f),new Color(.75f,.78f,.85f),new Color(1f,.2f,.15f),new Color(.35f,.75f,.95f),new Color(.4f,.95f,.45f)};
  public static Color Tone(int crew){return crew<0||crew>=colors.Length?Color.gray:colors[crew];}
  public static string Name(int crew){return crew==0?"your crew":crew<0||crew>=League.Crews.Length?"nobody":League.Crews[crew];}
  static string Key(string city,string q){return "terr."+city+"."+q;}
  public static bool Of(RmCareer c,string city,string q,out int crew,out int grip){crew=-1;grip=0;string v=c.Get(Key(city,q));int p=v.IndexOf(':');if(p<1||!int.TryParse(v.Substring(0,p),NumberStyles.Integer,CultureInfo.InvariantCulture,out crew)||!int.TryParse(v.Substring(p+1),NumberStyles.Integer,CultureInfo.InvariantCulture,out grip)||crew<0||crew>=League.Crews.Length){crew=-1;grip=0;return false;}grip=Mathf.Clamp(grip,1,Full);return true;}
  public static void Put(RmCareer c,string city,string q,int crew,int grip){c.Set(Key(city,q),crew.ToString(CultureInfo.InvariantCulture)+":"+Mathf.Clamp(grip,1,Full).ToString(CultureInfo.InvariantCulture));}
  // Every part of town somebody's: a new city, or a district drawn since. True: something was dealt out.
  public static bool Deal(RmCareer c,string city,IList<string> parts,int seed){int[] has=new int[Crews.Length];int o,g;bool any=false;foreach(string q in parts)if(Of(c,city,q,out o,out g)){int k=Array.IndexOf(Crews,o);if(k>=0)has[k]++;}
   System.Random r=new System.Random(seed);int from=r.Next(Crews.Length);foreach(string q in parts){int grip=55+5*r.Next(10);if(Of(c,city,q,out o,out g))continue;int best=0,least=int.MaxValue;for(int i=0;i<Crews.Length;i++){int k=(from+i)%Crews.Length;if(has[k]<least){least=has[k];best=k;}}has[best]++;Put(c,city,q,Crews[best],grip);any=true;}return any;}
  public static int Count(RmCareer c,string city,IList<string> parts,int crew){int n=0,o,g;foreach(string q in parts)if(Of(c,city,q,out o,out g)&&o==crew)n++;return n;}
  // A race there is over. fight: it was for the ground itself; against: who for, when it is the player's (-1: nobody).
  public static TurfDid Raced(RmCareer c,string city,string q,bool won,bool fight,int against){int o,g;if(!Of(c,city,q,out o,out g))return TurfDid.None;
   if(o!=0){if(won){g-=fight?40:12;if(g>0){Put(c,city,q,o,g);return TurfDid.Weaker;}Put(c,city,q,0,Fresh);return TurfDid.Taken;}if(!fight)return TurfDid.None;Put(c,city,q,o,g+10);return TurfDid.Stronger;}
   if(won){Put(c,city,q,0,g+(fight?30:10));return TurfDid.Stronger;}if(!fight)return TurfDid.None;g-=35;if(g>0){Put(c,city,q,0,g);return TurfDid.Shaken;}Put(c,city,q,against>0?against:Crews[0],60);return TurfDid.Lost;}
  // ---- somebody wants a part of the player's ----
  public sealed class Raid {public string Part="";public int Crew;public float Left;}
  static string RaidKey(string city){return "terr.att."+city;}
  public static Raid Now(RmCareer c,string city){string[] p=c.Get(RaidKey(city)).Split('|');Raid a=new Raid();if(p.Length!=3||p[0].Length==0||!int.TryParse(p[1],NumberStyles.Integer,CultureInfo.InvariantCulture,out a.Crew)||!float.TryParse(p[2],NumberStyles.Float,CultureInfo.InvariantCulture,out a.Left)||a.Crew<1||a.Crew>=League.Crews.Length)return null;a.Part=p[0];return a;}
  public static void Keep(RmCareer c,string city,Raid a){c.Set(RaidKey(city),a==null?null:a.Part+"|"+a.Crew.ToString(CultureInfo.InvariantCulture)+"|"+a.Left.ToString("0",CultureInfo.InvariantCulture));}
  // The strongest crew left goes for the weakest part the player has (null: they have nothing).
  public static Raid Plan(RmCareer c,string city,IList<string> parts,System.Random r){string weak="";int low=int.MaxValue,o,g;int[] has=new int[League.Crews.Length];foreach(string q in parts){if(!Of(c,city,q,out o,out g))continue;if(o>0){has[o]++;continue;}int s=g+r.Next(20);if(s<low){low=s;weak=q;}}if(weak.Length==0)return null;int best=Crews[r.Next(Crews.Length)];foreach(int k in Crews)if(has[k]>has[best])best=k;return new Raid{Part=weak,Crew=best,Left=Notice};}
  // How long until the next one: the more they have, the sooner. (seconds of driving)
  public static float Peace(int owned,double r){return Mathf.Max(420f,1100f-90f*owned)+300f*(float)r;}
  // Whose crew somebody drives for: always the same.
  public static int CrewOf(int name){return name<0?-1:Crews[name%Crews.Length];}
  public static List<string> Members(int crew,string[] names){List<string> l=new List<string>();for(int i=0;i<names.Length;i++)if(CrewOf(i)==crew)l.Add(names[i]);return l;}
  public static string Word(int grip){return grip>75?"a tight grip":grip>45?"a firm grip":grip>20?"a loose grip":"barely a grip";}
 }

 // 32: somebody the player wronged turns up behind them.
 public enum GrudgeDo {None,Comes,Asks,Rams,Gives}
 public static class RmGrudge {
  public const float Close=26f,Patience=38f,Ramming=9f,Lost=420f,TooLong=75f;
  // Who has reason enough, picked by how much ("": nobody).
  public static string Who(RmCareer c,string[] names,double r){float all=0f;string nem=RmMemory.Nemesis(c);foreach(string n in names)all+=Weight(c,n,nem);if(all<=0f)return "";float at=(float)r*all;foreach(string n in names){float w=Weight(c,n,nem);if(w>0f&&(at-=w)<=0f)return n;}return "";}
  static float Weight(RmCareer c,string n,string nem){RmPast p=RmMemory.Of(c,n);float w=p.Mood<=-20?-p.Mood:0f;if(n==nem)w+=40f;return w;}
  // Seconds of driving until they come: the angrier, the sooner.
  public static float Wait(int mood,double r){return Mathf.Lerp(420f,170f,Mathf.Clamp01(-mood/100f))+160f*(float)r;}
  // What they do next. far: metres from the player; t: how long they have been at it.
  public static GrudgeDo Next(GrudgeDo now,float far,float t,int mood){switch(now){case GrudgeDo.Comes:return far<Close?GrudgeDo.Asks:t>TooLong||far>Lost?GrudgeDo.Gives:now;case GrudgeDo.Asks:return far>Lost?GrudgeDo.Gives:t>Patience?mood<=-40?GrudgeDo.Rams:GrudgeDo.Gives:now;case GrudgeDo.Rams:return t>Ramming||far>90f?GrudgeDo.Gives:now;default:return now;}}
  static readonly string[] asks={"You owe me a race. Right here.","No grid, no crowd. You and me, now.","Thought you could just drive off?","I've been looking for you all night."},gone={"Scared? I'll be back.","Fine. Keep looking in your mirror.","Coward. Everybody will hear about it.","Next time you won't get to choose."};
  public static string Says(bool leaving,int pick){string[] l=leaving?gone:asks;return l[(pick&0x7fffffff)%l.Length];}
  // After it: beaten there and then they let it go, up to a point; turned away it gets worse.
  public static void Over(RmCareer c,string name,bool raced,bool won){RmPast p=RmMemory.Of(c,name);p.Mood=raced&&won?Math.Max(p.Mood,5):raced?Math.Min(p.Mood+10,-5):p.Mood-6;p.Mood=Math.Max(-100,Math.Min(100,p.Mood));c.Set("riv."+name,p.Write());}
  public const int Cash=1200,Rep=40;
 }
}
