using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;
namespace CitiesStreetRacing {
 // v22, what goes on at a car shop and a petrol station, as numbers and words (no engine calls: VerifyV22Shops.cs drives it
 // offline). In the career's notes: "shop.open.<lot>" the hour a car shop opened, "shop.beat" whose driver was beaten today.
 public static class CarShopDays {
  // ---- nitro at a petrol station ----
  public const int Nitro=25;public const float NitroRest=60f,NitroSlow=11f,PumpReach=6.5f; // dollars; seconds until the next fill; m/s it can be rolled through at (40 km/h); metres round the light
  public enum Pump {No,Full,Fast,Poor,Yes}
  // What the light does for a car rolling through it. rest: seconds to go since the last fill
  public static Pump Roll(float tank,float full,float speed,float rest,int cash,bool free){if(!(full>0f)||rest>0f)return Pump.No;if(tank>=full*.98f)return Pump.Full;return speed>NitroSlow?Pump.Fast:cash<Nitro&&!free?Pump.Poor:Pump.Yes;}

  // ---- quick service ----
  public const int Mend=80;public const float MendStand=3f; // dollars; seconds standing
  // Shops that mend: every one with a workshop. (model: which of RaceLab's own, -1 none; the dealership only sells)
  public static bool Mends(DealerKind kind,int model){return kind==DealerKind.Workshop||model>=1;}

  // ---- the opening day, and the shop's own driver ----
  public const float OpenOff=.1f,BeatOff=.15f,MostOff=.39f;const int OpenHours=24; // MostOff: with the player's REP on top nobody gets rich buying here and selling again (half the list price)
  const string OpenKey="shop.open.",BeatKey="shop.beat";
  static string Key(uint lot){return OpenKey+lot.ToString("x8",CultureInfo.InvariantCulture);}
  public static bool Opening(RmCareer c,uint lot,long hours){long h;return long.TryParse(c.Get(Key(lot)),NumberStyles.Integer,CultureInfo.InvariantCulture,out h)&&hours>=h&&hours<h+OpenHours;}
  // A car shop opened: written down, and those of other days forgotten.
  public static void Opened(RmCareer c,uint lot,long hours){List<string> old=null;foreach(KeyValuePair<string,string> n in c.Notes){long h;if(n.Key.StartsWith(OpenKey,StringComparison.Ordinal)&&(!long.TryParse(n.Value,NumberStyles.Integer,CultureInfo.InvariantCulture,out h)||hours<h||hours>=h+OpenHours)){if(old==null)old=new List<string>();old.Add(n.Key);}}
   if(old!=null)foreach(string k in old)c.Set(k,(string)null);if(!Opening(c,lot,hours))c.Set(Key(lot),hours.ToString(CultureInfo.InvariantCulture));}
  // "<day>|<lot>|<model>" (day: as RmDays.Date has it, the player's own calendar)
  public static void Beat(RmCareer c,uint lot,string model,int day){c.Set(BeatKey,day.ToString(CultureInfo.InvariantCulture)+"|"+lot.ToString("x8",CultureInfo.InvariantCulture)+"|"+model);}
  static string[] Beaten(RmCareer c,int day){string[] w=c.Get(BeatKey).Split(new[]{'|'},3);int d;return w.Length==3&&int.TryParse(w[0],NumberStyles.Integer,CultureInfo.InvariantCulture,out d)&&d==day?w:null;}
  // Is there a driver left to beat today?
  public static bool Waits(RmCareer c,int day){return Beaten(c,day)==null;}
  // The car that is cheaper at this shop today ("": none).
  public static string Won(RmCareer c,uint lot,int day){string[] w=Beaten(c,day);return w!=null&&w[1]==lot.ToString("x8",CultureInfo.InvariantCulture)?w[2]:"";}
  public static float Off(float week,bool opening,bool won){return Math.Min(MostOff,Math.Max(0f,week)+(opening?OpenOff:0f)+(won?BeatOff:0f));}
  // Which of the showroom's cars their driver comes in: the first after the car of the week that the player could buy and hasn't got. (stock: places in `all`; -1: none)
  public static int Driver(IList<CarFacts> all,IList<int> stock,int open,bool bike,Func<string,bool> has){for(int i=1;i<stock.Count;i++){CarFacts f=all[stock[i]];if(f!=null&&f.Class<=open&&f.Bike==bike&&!has(f.Model))return stock[i];}return -1;}
  // The race against them: "shop:<lot>:<model>".
  public static string Tag(uint lot,string model){return "shop:"+lot.ToString("x8",CultureInfo.InvariantCulture)+":"+model;}
  public static bool Read(string tag,out uint lot,out string model){lot=0;model="";if(tag==null||tag.Length<15||!tag.StartsWith("shop:",StringComparison.Ordinal)||tag[13]!=':'||!uint.TryParse(tag.Substring(5,8),NumberStyles.HexNumber,CultureInfo.InvariantCulture,out lot))return false;model=tag.Substring(14);return true;}
  // What is at stake, for the lists of races and the beam ("": not a race against a shop).
  public static string Stake(string tag){uint lot;string m;return Read(tag,out lot,out m)?"win and the "+CarPicker.Nice(m)+" costs "+Percent(BeatOff)+" less at the shop today":"";}
  static string Percent(float f){return Mathf.RoundToInt(f*100f)+"%";}

  // ---- for the shop's window ---- (what is on at one shop, looked up once each time its list is made)
  public sealed class Day {
   public bool Open;public string Car=""; // Open: its opening day; Car: the one won from its driver
   public float Off(string model,float week){return CarShopDays.Off(week,Open,Car.Length>0&&Car==model);}
   // A few words beside a car: what makes it cheaper ("": nothing more than what `said` says)
   public string Say(string model,string said){string s=Car.Length>0&&Car==model?"You beat their driver, "+Percent(BeatOff)+" off until midnight":Open?"Opening day, "+Percent(OpenOff)+" off":"";return s.Length==0?said:said.Length==0?s:said+". "+s;}
  }
  static readonly Day Usual=new Day();
  public static uint Lot(DealerSpot s){return DealerBook.Lot(s.P.x,s.P.z);}
  public static Day At(DealerSpot s,RmCareer c,DateTime now,long hours){if(s==null)return Usual;uint lot=Lot(s);Day d=new Day{Open=s.Model>=0&&Opening(c,lot,hours),Car=Won(c,lot,RmDays.Date(now))};return d.Open||d.Car.Length>0?d:Usual;}
  // The car won stays in the showroom until midnight, whatever else is changed there.
  public static void Keep(IList<CarFacts> all,List<int> stock,Day d){if(d.Car.Length==0)return;for(int i=0;i<all.Count;i++)if(all[i]!=null&&all[i].Model==d.Car){if(!stock.Contains(i))stock.Add(i);return;}}
 }
}
