using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using UnityEngine;
namespace CitiesStreetRacing {
 // v21: the numbers, words and the saved block of the player's own citizen. No engine calls: VerifyV21Cim.cs runs all of it.

 // What is kept with the city about them. Changed on the simulation thread only.
 public sealed class CimRecord {
  public const int Version=2; // 2 (v22): Given
  public uint Citizen;public string Name="";public bool Woman;
  public ushort Home;public Vector3 HomeAt;public string HomeInfo="";
  public bool Owned,Kept;                      // Owned: bought, not a rented room. Kept: the mod asked the game to keep the building's look
  public bool Given;                           // v22: owned, but the city gave it: it cost nothing and can't be sold
  public int Paid,Net;                         // what this home cost; everything paid for homes in this city less everything got back
  public bool Invites=true,Alone=true;         // asked to race meets; may go to one alone
  public int Races,Wins,Arrests,Won,Lost;      // their record, in racer mode at meets and alone
  public long LowTill;public float LowLeft;    // lying low: until this day of the game, or for so many seconds of play, whichever ends first
  public string Story="";                      // what happened last
  public CimRecord Copy(){return (CimRecord)MemberwiseClone();}

  public byte[] Write(){using(MemoryStream s=new MemoryStream())using(BinaryWriter w=new BinaryWriter(s)){w.Write(Version);w.Write(Citizen);w.Write(Name??"");w.Write(Woman);w.Write(Home);w.Write(HomeAt.x);w.Write(HomeAt.y);w.Write(HomeAt.z);w.Write(HomeInfo??"");w.Write(Owned);w.Write(Kept);w.Write(Paid);w.Write(Net);
    w.Write(Invites);w.Write(Alone);w.Write(Races);w.Write(Wins);w.Write(Arrests);w.Write(Won);w.Write(Lost);w.Write(LowTill);w.Write(LowLeft);w.Write(Story??"");w.Write(Given);w.Flush();return s.ToArray();}}
  // Null when it can't be read. A later version may add to the end: what is known is read, the rest left alone.
  public static CimRecord Read(byte[] b){if(b==null||b.Length<8||b.Length>65536)return null;try{using(BinaryReader r=new BinaryReader(new MemoryStream(b))){int ver=r.ReadInt32();if(ver<1)return null;CimRecord c=new CimRecord();c.Citizen=r.ReadUInt32();c.Name=CimRules.Clean(r.ReadString());c.Woman=r.ReadBoolean();c.Home=r.ReadUInt16();c.HomeAt=new Vector3(Ok(r.ReadSingle()),Ok(r.ReadSingle()),Ok(r.ReadSingle()));c.HomeInfo=r.ReadString();c.Owned=r.ReadBoolean();c.Kept=r.ReadBoolean();c.Paid=Clip(r.ReadInt32(),0);c.Net=Clip(r.ReadInt32(),-9999999);
     c.Invites=r.ReadBoolean();c.Alone=r.ReadBoolean();c.Races=Clip(r.ReadInt32(),0);c.Wins=Clip(r.ReadInt32(),0);c.Arrests=Clip(r.ReadInt32(),0);c.Won=Clip(r.ReadInt32(),0);c.Lost=Clip(r.ReadInt32(),0);c.LowTill=Math.Max(0L,Math.Min(DateTime.MaxValue.Ticks,r.ReadInt64()));c.LowLeft=Mathf.Clamp(Ok(r.ReadSingle()),0f,CimRules.LowMost);c.Story=r.ReadString();if(c.Story.Length>400)c.Story=c.Story.Substring(0,400);if(ver>=2)c.Given=r.ReadBoolean();
     if(c.Name.Length==0)return null;if(c.Citizen>=1048576u)c.Citizen=0;if(c.Home>=49152){c.Home=0;}return c;}}catch(Exception){return null;}}
  static float Ok(float v){return float.IsNaN(v)||float.IsInfinity(v)||Math.Abs(v)>1e6f?0f:v;}
  static int Clip(int v,int least){return Math.Max(least,Math.Min(9999999,v));}
 }

 public static class CimRules {
  public const int NameMost=28;public const float LowMost=1500f;
  // A name as the game can show it: one line, no colour marks, not endless.
  public static string Clean(string n){if(n==null)return "";StringBuilder b=new StringBuilder();foreach(char c in n){if(b.Length>=NameMost)break;if(char.IsControl(c)||c=='<'||c=='>'||c=='='||char.IsSurrogate(c))continue;if(c==' '&&(b.Length==0||b[b.Length-1]==' '))continue;b.Append(c);}return b.ToString().Trim();}
  public static readonly string[] Men={"Alex Moreno","Daniel Reyes","Jonas Weber","Theo Hart","Marcus Bell"},Women={"Alex Moreno","Carla Reyes","Nina Weber","Ella Hart","Simone Bell"};

  // ---- money ----
  // A home's price: a house of its own or a flat, how far the building has grown (0-4), what the land is worth there.
  // A race won pays about 3,000 at first: a small house is some four to nine of them.
  public static int Price(bool house,int level,int land){float p=(house?11000f:5000f)*(1f+.7f*Mathf.Clamp(level,0,4))*(.7f+Mathf.Clamp(land,0,150)/60f);return Mathf.RoundToInt(p/500f)*500;}
  // What the home brings when it is sold: most of what it is worth now, never more than half again what was paid.
  public static int Sale(int paid,int worth){return Math.Max(0,Mathf.RoundToInt(Math.Min(worth*.85f,paid*1.5f)/100f)*100);}
  // The insurance, when the house is knocked down or burns.
  public static int Insurance(int paid){return Math.Max(0,Mathf.RoundToInt(paid*.6f/100f)*100);}
  // Arrested on their own: by how bad it was, never more than a third of what there is.
  public static int Fine(int level,int cash){int f=300+350*Mathf.Clamp(level,1,5);return Math.Max(0,Math.Min(f,cash/3));}
  // Is it still the house that was written down? The number may have gone to another one since; but where the citizen lives in it, it was only moved.
  public static bool Stands(Vector3 at,Vector3 noted,bool lives){float x=at.x-noted.x,z=at.z-noted.z;return lives||x*x+z*z<=4f;}
  public static int LowDays(int level){return 20+10*Mathf.Clamp(level,1,5);}
  public static float LowSeconds(int level){return 420f+120f*Mathf.Clamp(level,1,5);}
  // A race alone pays less than one the player drives (they are not there to win it).
  public static int Purse(int others,double roll){return Mathf.RoundToInt((350f+140f*Mathf.Clamp(others,1,6)+(float)(roll*250.0))/10f)*10;}
  public static int Stake(double roll,int cash){return Math.Max(0,Math.Min(Mathf.RoundToInt((120f+(float)(roll*180.0))/10f)*10,cash/4));}
  // The money is the player's in every city, a home belongs to one save of one. The career file notes what homes in this
  // city have cost; a save that knows of less (left without saving, an older save) gets the difference back, one that
  // knows of more (the home was sold since, and is there again) gives the sale's money back.
  public static string Key(string city){StringBuilder b=new StringBuilder("cim.paid.");foreach(char c in city??"")if(b.Length<9+20&&(c>='0'&&c<='9'||c>='a'&&c<='z'||c>='A'&&c<='Z'))b.Append(char.ToLowerInvariant(c));return b.Length==9?null:b.ToString();}
  public static int Settle(string noted,int saved){int n;return int.TryParse(noted,NumberStyles.Integer,CultureInfo.InvariantCulture,out n)?Math.Max(-9999999,Math.Min(9999999,n-saved)):0;}
  // What of that changes hands now: d, from Settle, above 0 comes back whole; below 0 it is owed, and only what there is can be
  // taken. The rest must stay in the note as owed (note: saved+d-this), or loading to and fro would make homes for nothing.
  public static int Square(int d,int cash){return d>=0?d:-Math.Min(Math.Max(0,cash),-d);}
  public static string Place(Vector3 p){CultureInfo c=CultureInfo.InvariantCulture;return p.x.ToString("0.##",c)+","+p.y.ToString("0.##",c)+","+p.z.ToString("0.##",c);}
  // So many homes out of them all, from the cheapest to the dearest.
  public static List<T> Spread<T>(List<T> sorted,int most){if(sorted.Count<=most||most<2)return sorted;List<T> l=new List<T>();for(int i=0;i<most;i++)l.Add(sorted[(int)((long)i*(sorted.Count-1)/(most-1))]);return l;}

  // ---- words ----
  public static string Where(string road,string district){bool r=!string.IsNullOrEmpty(road),d=!string.IsNullOrEmpty(district);return r&&d?"on "+road+" in "+district:r?"on "+road:d?"in "+district:"across town";}
  public static string Ask(string name,string place){return name+" wants to go to a race meet "+place+". Go to the race meet?";}
  public static string Doing(CimDoes d,string at,string to){bool a=!string.IsNullOrEmpty(at),t=!string.IsNullOrEmpty(to);switch(d){
    case CimDoes.Home:return "At home";case CimDoes.Work:return a?"At work: "+at:"At work";case CimDoes.Visit:return a?"Out: at "+at:"Out in the city";
    case CimDoes.Drive:return t?"Driving to "+to:"Driving through the city";case CimDoes.Ride:return t?"On the way to "+to+" by bus or train":"On a bus or train";case CimDoes.Walk:return t?"Walking to "+to:"Out for a walk";
    case CimDoes.ToMeet:return "On the way to a race meet";case CimDoes.AtMeet:return "At a race meet";case CimDoes.Racing:return "In a street race";case CimDoes.Held:return "With the police";case CimDoes.You:return RacerMode.Loose?"Running from the police":"Driving with you";case CimDoes.NoHome:return "Looking for a home";}return "In the city";}
  public static string Money(int n){return "$"+Math.Abs(n).ToString("N0",CultureInfo.InvariantCulture);}
  static string Pick(int roll,params string[] s){return s[(roll&0x7fffffff)%s.Length];}
  // How it went: `much` is the money won or lost.
  public static string Story(CimNews k,string name,string place,int much,int roll){string m=Money(much);switch(k){
    case CimNews.Won:return Pick(roll,name+" raced at the meet "+place+" and won "+m+".",name+" took the car to the meet "+place+", beat them all and came home with "+m+".");
    case CimNews.LostRace:return much>0?Pick(roll,name+" raced at the meet "+place+", lost, and is "+m+" poorer.",name+" was beaten at the meet "+place+". The stake is gone: "+m+"."):name+" raced at the meet "+place+" and lost.";
    case CimNews.Wrecked:return name+" crashed in the race "+place+(much>0?". The repairs cost "+m+".":". Nobody is hurt.");
    case CimNews.BetWon:return name+" watched the races "+place+" and won "+m+" on a bet.";
    case CimNews.BetLost:return much>0?name+" watched the races "+place+" and lost "+m+" on a bet.":name+" watched the races "+place+" and had a good night.";
    case CimNews.Arrested:return name+" was arrested "+place+(much>0?" and paid a fine of "+m:"")+". No race meets for a while.";
    case CimNews.Quiet:return name+" went to the meet "+place+", but there was no race to win.";
    case CimNews.Homeless:return name+"'s home is gone"+(much>0?". The insurance paid "+m:"")+". They have another house now.";
    case CimNews.NoRoom:return name+"'s home is gone and there is no other in the city. Build more homes.";
    case CimNews.MeetWon:return name+" won the race at the meet "+place+".";case CimNews.MeetLost:return name+" raced at the meet "+place+" and did not win.";
    case CimNews.MeetBusted:return name+" was arrested at the race "+place+". No race meets for a while.";}return "";}
 }
 public enum CimDoes {Home,Work,Visit,Drive,Ride,Walk,ToMeet,AtMeet,Racing,Held,You,NoHome,Other}
 public enum CimNews {None,Won,LostRace,Wrecked,BetWon,BetLost,Arrested,Quiet,Homeless,NoRoom,MeetWon,MeetLost,MeetBusted}

 // When the question comes up: some minutes after the last one, only while nothing else wants the player, once for a meet.
 public sealed class CimAsk {
  public const float Least=300f,Most=600f,Answer=30f,Calm=12f;
  float wait,quiet;readonly List<int> asked=new List<int>();
  public int Meet;public float Left; // Meet: the one that is being asked about (0: none), and the seconds left to say yes
  public CimAsk(float first){wait=Math.Max(0f,first);}
  public bool Due{get{return Meet==0&&wait<=0f;}}
  public bool Ready{get{return Due&&quiet>=Calm;}} // (nothing else going on for a while: a meet may be arranged for it)
  // may: nothing else is going on. meet: one that can be gone to (0: none). True: ask now.
  public bool Step(float dt,bool may,int meet){dt=dt>0f?Math.Min(dt,1f):0f;if(Meet!=0)return false;if(wait>0f)wait-=dt;quiet=may?quiet+dt:0f;if(!Ready||meet==0||asked.Contains(meet))return false;Meet=meet;Left=Answer;asked.Add(meet);if(asked.Count>40)asked.RemoveAt(0);return true;}
  // While it is up. True: no answer came, or there is nothing to go to any more.
  public bool Late(float dt,bool there){if(Meet==0)return false;Left-=dt>0f?Math.Min(dt,1f):0f;return Left<=0f||!there;}
  public void Done(double roll){Meet=0;Left=0f;quiet=0f;wait=Least+(Most-Least)*Mathf.Clamp01((float)roll);}
  public void Next(float s){wait=Math.Max(0f,s);} // (v25: on their own they think of a race more often)
  public void Later(float s){wait=Math.Max(wait,s);}
  public bool Asked(int meet){return asked.Contains(meet);}
 }
}
