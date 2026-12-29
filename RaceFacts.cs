using System;
using System.Collections.Generic;
using UnityEngine;
namespace CitiesStreetRacing {
 // v34 (user: "for the map icons that show the races in the city, make it to where when you select one, it shows the full details of the
 // reward amount, difficulty (depending on the player's car performance compared to the racers that will be in the selected race),
 // requirements (if any), and the type of car classes and categories will be in it"). The words and the sums; no engine calls.
 public sealed class RaceFact {public string What="",Text="";public int Hard=-1;} // Hard: 0-4, with its row of bars (-1: just words)
 public static class RaceFacts {
  public static readonly string[] Hardness={"Easy","Comfortable","Even","Hard","Very hard"};
  // mine, theirs: ratings (100-999) of the player's car and of the others' on average; best: the best of theirs; skill: 0-1, how well they drive.
  public static float Lead(int mine,int theirs,int best,float skill){return (theirs-mine)*.011f+(best-mine)*.004f+(Mathf.Clamp01(skill)-.5f)*2.4f;}
  public static int Hard(int mine,int theirs,int best,float skill,int others){if(others<=0)return skill<.34f?1:skill<.67f?2:3;float d=Lead(mine,theirs,best,skill)+(others-3)*.12f;return d<-1.5f?0:d<-.5f?1:d<.5f?2:d<1.5f?3:4;}
  public static string Compared(int mine,int theirs){int d=mine-theirs;string s="Your car is rated "+mine+", theirs about "+theirs;return s+(Math.Abs(d)<=12?": as good as yours":d>0?": yours is better"+(d>70?" by far":""):": theirs are better"+(d<-70?" by far":""));}
  // The classes of the cars that may turn up, counted: "Class B", "Classes C to A".
  public static string ClassesOf(int[] n){int lo=-1,hi=-1;for(int i=0;i<n.Length&&i<CarBook.Classes.Length;i++)if(n[i]>0){if(lo<0)lo=i;hi=i;}return lo<0?"":lo==hi?"Class "+CarBook.Classes[lo]:"Classes "+CarBook.Classes[lo]+" to "+CarBook.Classes[hi];}
  // Their categories, the most frequent first; four of them at the most.
  public static string KindsOf(int[] n){List<int> l=new List<int>();for(int i=0;i<n.Length&&i<CarBook.Kinds.Length;i++)if(n[i]>0)l.Add(i);l.Sort((a,b)=>n[a]!=n[b]?n[b].CompareTo(n[a]):a.CompareTo(b));string s="";for(int i=0;i<l.Count&&i<4;i++)s+=(i>0?", ":"")+(i>0?CarBook.Kinds[l[i]].ToLowerInvariant().Replace("suv","SUV"):CarBook.Kinds[l[i]]);return s+(l.Count>4?" and others":"");}
  public static string Prizes(int[] pay){string s="";string[] n={"1st ","2nd ","3rd "};for(int i=0;i<3&&i<pay.Length;i++)if(pay[i]>0)s+=(s.Length>0?"   ":"")+n[i]+GarageBench.Money(pay[i]);return s;}
 }
 public sealed partial class RacerMode {
  // All there is to know about a race before it is started. (Looked up when it is chosen on the map; the others are drawn by lot at the start, so theirs are averages.)
  List<RaceFact> FactsOf(RmEvent e){List<RaceFact> l=new List<RaceFact>();if(e==null||me==null)return l;RmRules q=e.R??RmRules.None;RmCup c=e.Offer;RmMate mate;int others=c!=null?7:RivalsOf(e,out mate);float skill=q.Skill>=0f?q.Skill:Skill;
   // what it pays
   string s;if(c!=null)s="First prize "+GarageBench.Money(c.Prize)+", and points in every round";else if(q.Slip)s="The winner takes the loser's car";else{int[] pay=new int[3];for(int i=0;i<3;i++)pay[i]=i>others?0:Mathf.RoundToInt(RmTune.Prize(e.Length,others,skill,i+1)*q.Pay*RealPay*LifePay);s=Shop.Free?"Just for fun: everything is free with these settings":RaceFacts.Prizes(pay);if(q.Bet>0)s+=(s.Length>0?"\n":"")+"The pot: "+GarageBench.Money(q.Bet*(others+1));if(s.Length==0)s="No money, only your name";}
   l.Add(new RaceFact{What="Reward",Text=s});
   // how hard it will be, and against what
   VehicleInfo own=me.Info;CarFacts mine=CarBook.Of(own);int[] cls=new int[CarBook.Classes.Length],kinds=new int[CarBook.Kinds.Length];int now=RmTune.Rating(SpecOf(own,false,me.B));List<int> rated=new List<int>();
   if(others>0){List<VehicleInfo> cars=c!=null?Field(new RmRules{Class=c.Class,Kind=c.Kind}):Field(q);System.Random dice=new System.Random((e.Name??"").Length*7919+(int)e.Start.x*31+(int)e.Start.z);RmSpec stock=Stock(own,false);float mean=me.B==null?0f:me.B.Mean(Shop.Free);
    List<KeyValuePair<VehicleInfo,RmBuild>> them=new List<KeyValuePair<VehicleInfo,RmBuild>>();if(q.Foes!=null)foreach(RmFoe f in q.Foes){VehicleInfo v=f.Model.Length>0?PrefabCollection<VehicleInfo>.FindLoaded(f.Model):null;if(v!=null&&v.m_generatedInfo!=null)them.Add(new KeyValuePair<VehicleInfo,RmBuild>(v,f.B));}
    if(them.Count==0){foreach(VehicleInfo v in cars){CarFacts f=CarBook.Of(v);if(f==null)continue;if(f.Class>=0&&f.Class<cls.Length)cls[f.Class]++;int k=(int)f.Kind;if(k>=0&&k<kinds.Length)kinds[k]++;}for(int i=0;i<14&&cars.Count>0;i++)them.Add(new KeyValuePair<VehicleInfo,RmBuild>(cars[dice.Next(cars.Count)],null));}
    else foreach(KeyValuePair<VehicleInfo,RmBuild> p in them){CarFacts f=CarBook.Of(p.Key);if(f==null)continue;if(f.Class>=0&&f.Class<cls.Length)cls[f.Class]++;int k=(int)f.Kind;if(k>=0&&k<kinds.Length)kinds[k]++;}
    foreach(KeyValuePair<VehicleInfo,RmBuild> p in them){RmSpec z=Stock(p.Key,false);z.Top=Mathf.Lerp(z.Top,stock.Top,.7f);z.Accel=Mathf.Lerp(z.Accel,stock.Accel,.6f);rated.Add(RmTune.Rating(RmTune.Apply(z,p.Value??RmTune.Rival(dice,mean,skill),true)));}} /* (as Begin fits them out) */
   int sum=0,best=0;foreach(int r in rated){sum+=r;best=Math.Max(best,r);}int theirs=rated.Count>0?sum/rated.Count:now,hard=RaceFacts.Hard(now,theirs,rated.Count>0?best:now,skill,others);
   l.Add(new RaceFact{What="Difficulty",Hard=hard,Text=RaceFacts.Hardness[hard]+"\n"+(others>0?RaceFacts.Compared(now,theirs):"You against the clock; your car is rated "+now)});
   // who may come
   s="";if(c!=null){string why=ProWhy(c);s="For "+c.Cars()+". Entry "+GarageBench.Money(c.Fee)+(why.Length>0?"\nNot with this car: "+why:"\nYour car may enter");}
   else{if(q.Class>=0&&q.Class<CarBook.Classes.Length)s="Class "+CarBook.Classes[q.Class]+(mine!=null&&mine.Class!=q.Class?" (yours is class "+(mine.Class>=0&&mine.Class<CarBook.Classes.Length?CarBook.Classes[mine.Class]:"?")+")":"");if(q.Kind>=0&&q.Kind<CarBook.Kinds.Length)s+=(s.Length>0?", ":"")+CarBook.Kinds[q.Kind].ToLowerInvariant().Replace("suv","SUV")+(mine!=null&&(int)mine.Kind!=q.Kind?" (yours isn't one)":"");if(q.Limited)s+=(s.Length>0?", ":"")+"cars up to tonight's rating";if(q.Bet>0)s+=(s.Length>0?", ":"")+GarageBench.Money(q.Bet)+" from everybody";if(q.Slip)s+=(s.Length>0?", ":"")+"you put up your own car";string no;if(!PlayerLife.CanRace(out no)&&!string.IsNullOrEmpty(no))s+=(s.Length>0?"\n":"")+"You can't race now: "+no.ToLowerInvariant();if(s.Length==0)s="None: come as you are";}
   l.Add(new RaceFact{What="Requirements",Text=s});
   if(others>0){string a=RaceFacts.ClassesOf(cls),b=RaceFacts.KindsOf(kinds);l.Add(new RaceFact{What="Cars in it",Text=a+(a.Length>0&&b.Length>0?"\n":"")+b+(b.Length+a.Length==0?"Any":"")});}
   return l;}
 }
}
