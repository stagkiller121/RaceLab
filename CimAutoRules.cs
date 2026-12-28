using System;
using System.Collections.Generic;
using UnityEngine;
namespace CitiesStreetRacing {
 // v25 (user: "make it possible for the Cim to buy their own vehicle and be able to progress full on their own ... a switch for it
 // like 'Auto Cim Progress' which will let the Cim race on its own and it can choose yes or no when it wants to race and buy and
 // upgrade their cars as they progress through and can get arrested and vehicles impounded and make enemies if they are being
 // aggressive with their driving and all of this while the player is still city building"): what the citizen decides, in numbers
 // and words only. Nothing of the game in here: VerifyV25Auto.cs plays whole careers with it. The part in the city: CimAuto.cs.
 public enum AutoStyle {Own,Careful,Normal,Aggressive}
 public enum AutoDo {None,Buy,Pound,Better,Part}
 // How things stand when they make up their mind. OwnCar: one that is theirs (not a friend's); Worth, Class: the car they drive.
 public sealed class AutoNow {public int Cash,Open,Worth,Class,Row,Pound,PoundWorth;public bool OwnCar,Work,Hot;public int Foes;} // Row: races won (+) or lost (-) one after the other; Pound: the cheapest car in the pound costs this (0: none); Hot: the police are looking for their car
 public sealed class AutoOffer {public int Shop,Price,Worth;public string Model="";public CarKind Kind;public int Class;public bool Bike;public int Id;public RmPart Slot;public int Tier,Has;} // a car (Model) or a part (Id; Has: how good the one on the car is, 0-3)
 public static class CimAutoRules {
  public static readonly string[] Styles={"Their own way","Careful","Normal","Aggressive"};
  static uint Hash(string s){uint h=2166136261;foreach(char c in s??"")h=(h^c)*16777619;h^=h>>15;h*=2246822519u;return h^h>>13;}
  // Left to themselves everybody is somebody: by their name, always the same.
  public static AutoStyle Real(AutoStyle s,string name){return s!=AutoStyle.Own?s:(AutoStyle)(1+(int)(Hash(name)%3u));}
  public static CarKind Taste(string name){return (Hash(name)>>19)%7u==0u?CarKind.Rally:(CarKind)((Hash(name)>>5)%5u);} // (the kinds with four wheels)
  public static Persona Drives(AutoStyle s,int races){return s==AutoStyle.Careful?Persona.Clean:s==AutoStyle.Aggressive?races<8?Persona.Hothead:Persona.Dirty:races<3?Persona.Rookie:races>=25?Persona.Veteran:Persona.Racer;}

  // ---- to a race, or not ---- roll, pick: 0-1
  public static bool Go(AutoNow n,AutoStyle s,double roll,double pick,out string why){double p=.74;string yes="feels like racing",no="is not in the mood";
   if(s==AutoStyle.Aggressive){p+=.12;yes="wants to show them all";}else if(s==AutoStyle.Careful)p-=.08;
   if(n.Row>=2){p+=.12;yes="is on a winning streak";}else if(n.Row<=-2){p-=.2;no="has lost enough for now";}
   if(n.Cash<1500){p+=.12;yes="needs the money";}if(n.Foes>0&&s!=AutoStyle.Careful&&pick<.5){p+=.1;yes="has a score to settle";}
   if(n.Work){p-=.25;no="has to work";}if(n.Hot){p-=s==AutoStyle.Careful?.5:s==AutoStyle.Aggressive?.05:.25;no="keeps the car off the streets: the police are looking for it";}
   bool go=roll<Math.Max(.15,Math.Min(.95,p));why=go?yes:no;return go;}
  public static float NextMeet(double roll){return 110f+(float)roll*170f;}   // seconds of play until they think of a race again
  public static float NextErrand(double roll){return 55f+(float)roll*75f;}   // ... and of their car
  public const float ShopTrip=240f;                                          // longer than this on the way to a shop: they call it instead

  // ---- the money ---- what to do with it now; most: what it may cost
  public static AutoDo Plan(AutoNow n,double roll,out int most){most=0;
   if(!n.OwnCar){if(n.Pound>0&&n.Pound<=n.Cash){most=n.Pound;return AutoDo.Pound;}most=(int)(n.Cash*.9);return n.Cash>=1000?AutoDo.Buy:AutoDo.None;} /* (paying the pound is nearly always less than another car, and it is the car they know) */
   if(n.Pound>0&&n.PoundWorth>n.Worth&&n.Pound<=n.Cash*.7){most=n.Pound;return AutoDo.Pound;}
   bool up=n.Class<n.Open; /* (a better class is open to them: that comes first, and parts only from what is spare) */if(roll<(up?.6:.3)){most=(int)(n.Cash*.8);if(most>=n.Worth*1.2)return AutoDo.Better;}
   most=(int)Math.Min(n.Cash*(up?.12:.3),n.Worth*.3); /* (not more than the car deserves: the rest is for the next one) */return most>=300?AutoDo.Part:AutoDo.None;}
  // The one they take (-1: none of them). A car worth having: better than the one they have, of a class they may race, more so of their own taste.
  public static int Car(IList<AutoOffer> l,AutoNow n,int most,bool any,CarKind taste,Func<double> roll){int best=-1;double top=0;for(int i=0;i<l.Count;i++){AutoOffer o=l[i];if(o.Bike||o.Class>n.Open||o.Price>most||o.Price<=0||!any&&(o.Class<n.Class||o.Worth<n.Worth*1.25))continue;double v=Math.Sqrt(o.Worth)*(1+.35*o.Class)*(o.Kind==taste?1.3:1)*(.8+.4*roll());if(v>top){top=v;best=i;}}return best;}
  static readonly float[][] Wants={null,new[]{.8f,.4f,.9f,1.5f,1.6f,1.1f,.9f,.7f,.6f,.6f,1.1f},new[]{1.2f,1f,1f,1.2f,1f,.9f,.9f,.5f,1f,.8f,1f},new[]{1.4f,1.5f,.9f,.9f,.7f,.8f,.8f,1.4f,1.4f,1f,.8f}};
  public static int Part(IList<AutoOffer> l,int most,AutoStyle s,Func<double> roll){float[] w=Wants[Math.Max(1,Math.Min(3,(int)s))];int best=-1;double top=0;for(int i=0;i<l.Count;i++){AutoOffer o=l[i];if(o.Price<=0||o.Price>most||o.Tier<=o.Has)continue;double v=(o.Tier-o.Has)*w[(int)o.Slot]*(.7+.6*roll())/Math.Pow(o.Price,.25);if(v>top){top=v;best=i;}}return best;}

  // ---- a race over ----
  public static int Purse(int won,int cls){return (int)Math.Round(won*(2.0+1.0*Math.Max(0,Math.Min(3,cls)))/10.0)*10;}
  public static int Rep(CimNews k,int cls){int c=Math.Max(0,Math.Min(3,cls));return k==CimNews.Won?40+20*c:k==CimNews.LostRace?12:k==CimNews.Wrecked?6:0;}
  // Who drives like that makes enemies.
  public static double Foe(AutoStyle s,bool crash){double p=s==AutoStyle.Aggressive?.42:s==AutoStyle.Normal?.12:.03;return crash?Math.Min(.7,p*1.5):p;}
  public static double Trouble(int foes){return foes<=0?0:Math.Min(.16,.05+.03*foes);} // (each time they think of their car: somebody has been at it)
  public static int Damage(int cash,double roll){return Math.Max(0,Math.Min((int)Math.Round((120+roll*380)/10.0)*10,cash/8));}

  // ---- words ----
  static string Pick(double roll,params string[] s){return s[Math.Max(0,Math.Min(s.Length-1,(int)(roll*s.Length)))];}
  public static string FoeSays(string foe,string name,double roll){return Pick(roll,name+" pushed "+foe+" off the road. "+foe+" won't forget it.",foe+" says "+name+" drives dirty, and wants payback.",foe+" has "+name+"'s paint on the door now. That is one more enemy.");}
  public static string TroubleSays(string foe,string name,int cost,double roll){string m=CimRules.Money(cost);return Pick(roll,"Somebody let the air out of "+name+"'s tires. It smells like "+foe+". "+m+" gone.","A long scratch down "+name+"'s car, signed "+foe+". The paint job costs "+m+".",foe+" broke a window of "+name+"'s car: "+m+".");}
  public static string Impounded(string name,string car,int times,int price,bool loan){string s=times>=RmGarage.MostTaken?"The police took "+name+"'s "+car+" for the third time. It is gone for good.":"The police impounded "+name+"'s "+car+" ("+times+" of "+RmGarage.MostTaken+"). It costs "+CimRules.Money(price)+" to get it back.";return loan?s+" A friend lends them a car until they have one again.":s;}
  // What has happened lately, in one line of the career file: the newest first.
  public const int Lines=8;const char Cut='\u0001';
  public static string Add(string log,string line){string s=(line??"").Replace(Cut,' ').Trim();if(s.Length==0)return log??"";if(s.Length>170)s=s.Substring(0,170);List<string> l=new List<string>{s};foreach(string o in Read(log))if(l.Count<Lines)l.Add(o);return string.Join(Cut.ToString(),l.ToArray());}
  public static string[] Read(string log){return string.IsNullOrEmpty(log)?new string[0]:log.Split(new[]{Cut},StringSplitOptions.RemoveEmptyEntries);}
 }
}
