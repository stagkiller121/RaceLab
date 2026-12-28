using System;
using System.Collections.Generic;
using UnityEngine;
namespace CitiesStreetRacing {
 // v22: the races on the map are for the car you drive (user: "when I change my car, draw new races for its class; lower
 // classes can be there too, but pay less"). Which class each one is for and what it pays; no Unity objects: VerifyV22Life.cs.
 public static class RmChoice {
  public const int Least=3,KindLeast=4;                       // so many cars must there be of a class (of a class and category) for a race of its own
  public static readonly float[] Pays={1f,.65f,.45f,.3f};     // by how many classes the race is below the car
  public const float KindPay=1.1f,NightPay=2f;                // only the player's own category: the others are as good at it; on that category's night
  // Alone or somebody else's errand: no class to it.
  public static bool Versus(RmKind k){return k!=RmKind.Cones&&k!=RmKind.Extend&&k!=RmKind.Job&&k!=RmKind.Frenzy;}
  // The class `gap` below, or the nearest one with cars in it: further down first, then up again, at last the car's own. Never above it.
  public static int Fall(int own,int gap,int[] cars){int at=Math.Max(0,own-gap);for(int k=at;k>=0;k--)if(cars[k]>=Least)return k;for(int k=at+1;k<own;k++)if(cars[k]>=Least)return k;return own;}
  // The classes of n races: six in ten the car's own, one of them two classes down when there are five or more, the rest one down.
  public static int[] Slots(int n,int own,int[] cars){int[] s=new int[Math.Max(0,n)];own=Math.Max(0,Math.Min(3,own));int mine=own==0||n<2?n:Math.Max(1,(int)(n*.6f+.5f)),two=own>=2&&n>=5?1:0;for(int i=0;i<s.Length;i++)s[i]=i<mine?own:Fall(own,i>=n-two?2:1,cars);return s;}
  public static void Shuffle(int[] a,System.Random r){for(int i=a.Length-1;i>0;i--){int k=r.Next(i+1),t=a[i];a[i]=a[k];a[k]=t;}}
  // Every second race of the car's own class is for its category too; on that category's night the first one as well.
  public static bool ForKind(int nth,int cars,bool night){return cars>=KindLeast&&((nth&1)==1||night&&nth==0);}
  public static float Pay(int own,int race,bool kind,bool night=false){int gap=Math.Max(0,Math.Min(3,own-race));return Pays[gap]*(kind&&gap==0?night?NightPay:KindPay:1f);}
  // What a race counts for in the career: a win over slower cars is a win in their class.
  public static int Counted(int car,int race){return race<0?car:Math.Min(car,race);}
  // Another list is due when this changes.
  public static int Key(int cl,int kind,bool bike){return (bike?1000:0)+cl*20+kind+1;}
  // The category whose night it is: each real day the next one of those that have enough cars here (-1: none has).
  public static int Night(int day,int[] cars){int n=0;for(int i=0;i<cars.Length;i++)if(cars[i]>=KindLeast)n++;if(n==0)return -1;int at=(day%n+n)%n;for(int i=0;i<cars.Length;i++)if(cars[i]>=KindLeast&&at--==0)return i;return -1;}
  // The words over the drive when another list has been drawn.
  public static string Told(int cl,bool bike){string c=CarBook.Classes[Math.Max(0,Math.Min(3,cl))];return bike?"NEW BIKE RACES, CLASS "+c:"NEW RACES FOR CLASS "+c;}
 }

 public sealed partial class RacerMode {
  readonly int[] classIn=new int[4],kindsIn=new int[8];int choiceKey=-1,kindCars,slotAt,ownSeen,ownClass,ownKind,nightKind=-1;int[] classOf;VehicleInfo choiceCar;CarFacts choiceOf;
  // What the list of races goes by: the player's own car (-1: nothing is known of it, then the races are for anybody as before).
  int ChoiceKey(){VehicleInfo v=MyOwn;if(v==null)return -1;if(v!=choiceCar){choiceCar=v;choiceOf=CarBook.Of(v);}return choiceOf==null?-1:RmChoice.Key(choiceOf.Class,(int)choiceOf.Kind,choiceOf.Bike);}
  // Works out what this list of races is for. many: how many of the usual mix there will be.
  void ChoiceBegin(int many){classOf=null;choiceCar=null;choiceKey=ChoiceKey();slotAt=ownSeen=0;if(choiceKey<0)return;Array.Clear(classIn,0,4);Array.Clear(kindsIn,0,kindsIn.Length);kindCars=0;ownClass=Mathf.Clamp(choiceOf.Class,0,3);ownKind=(int)choiceOf.Kind;
   List<VehicleInfo> fast=Fast();for(int i=0;i<fast.Count;i++){CarFacts f=fastFacts[i];if(f==null)continue;int k=(int)f.Kind;if(k>=0&&k<kindsIn.Length)kindsIn[k]++;if(f.Bike!=choiceOf.Bike||f.Class<0||f.Class>3)continue;classIn[f.Class]++;if(f.Class==ownClass&&k==ownKind)kindCars++;}
   nightKind=RmChoice.Night(LifeDay,kindsIn);int n=0;for(int k=0;k<many&&k<RmMix.Kinds.Length;k++)if(RmChoice.Versus(RmMix.Kinds[k]))n++;classOf=RmChoice.Slots(n,ownClass,classIn);RmChoice.Shuffle(classOf,rnd);}
  static int LifeDay{get{return (int)(DateTime.Now.Date.Ticks/TimeSpan.TicksPerDay);}}
  void Choose(RmEvent e){if(classOf==null||e.R!=null||!RmChoice.Versus(e.Kind))return;int cl=slotAt<classOf.Length?classOf[slotAt++]:ownClass;bool night=nightKind==ownKind,kind=cl==ownClass&&RmChoice.ForKind(ownSeen++,kindCars,night);e.R=new RmRules{Class=cl,Kind=kind?ownKind:-1,Pay=RmChoice.Pay(ownClass,cl,kind,night)};}

  // ---- another car: another list, a piece a frame (all at once takes 80 ms in a very large city) ----
  int lay,layAt,layTry,layMany,laySpare;List<RmEvent> layOwn; // lay: 0 none is due, 1 begin, 2 one race after the other, 3 the rest
  // The races on the map are to be drawn anew.
  internal static void Redraw(){if(On&&Me!=null)Me.lay=1;}
  bool LayMay{get{return phase==Phase.Roam&&jobBack==null&&graph!=null&&me!=null&&!me.Duty&&city!=null;}}
  void LayTick(){if(LayMay&&!garage&&!menu&&guiTodo==null)LayStep();}
  // Somebody wants to see the list (the menu, the city map): the rest of it at once.
  void LayNow(){if(!LayMay||layBad>4)return;try{if(lay==0&&ChoiceKey()!=choiceKey)lay=1;for(int i=0;i<400&&lay!=0;i++)LayStep();}catch(Exception ex){lay=0;LifeBad(ex);}}
  void LayStep(){switch(lay){
    case 0:if(ChoiceKey()!=choiceKey)lay=1;return;
    case 1:if(aim!=null&&events.Contains(aim))aim=null;if(pin!=null&&events.Contains(pin))pin=null;slipAsked=null;if(!FreshEvents(out layOwn)){lay=0;choiceKey=ChoiceKey();return;}layMany=RmMix.Count(layOwn.Count);ChoiceBegin(layMany);layAt=layTry=0;laySpare=3;Beams();lay=2;if(choiceKey>=0)Popup(RmChoice.Told(choiceOf.Class,choiceOf.Bike),3f,HudGold);return;
    case 2:{if(layAt>=layMany){lay=3;return;}bool sprint=layTry>=100;int at=sprint?layTry-100:layTry;RmEvent e=Place(sprint?RmKind.Sprint:RmMix.Kinds[layAt],sprint?2200f+500f*layAt:RmMix.Lengths[layAt],at,at+1);if(e!=null){Suit(e);Choose(e);events.Add(e);layAt++;layTry=0;return;}
      layTry++;if(at+1<12)return;if(!sprint&&laySpare-->0){layTry=100;return;}layAt++;layTry=0;return;}
    default:lay=0;events.AddRange(layOwn);layOwn=null;HookEvents();Beams();return;}}
 }
}
