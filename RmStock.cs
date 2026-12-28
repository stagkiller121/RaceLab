using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;
namespace CitiesStreetRacing {
 // v23 (user: "make it possible to buy new performance upgrades at the shops and they can be randomized to different shops",
 // "Add 100 different options"): a hundred upgrades with names, sold at the car shops only. Every shop has other ones, and
 // other ones again some days later. Each does something of its own: what it brings, what it costs elsewhere. A car keeps
 // what was bought for it; the garage takes them off and puts them back on. Plain data and maths (VerifyV23Parts.cs).
 public sealed class RmUpgrade {
  public int Id;public RmPart Slot;public int Tier;public string Name="",Does="";public int Price; // Id 1-100: written down in the garage's file, never to be given to another one. Tier 1-3: which of the plain parts it is about as good as
  internal readonly float[] M=new float[RmStock.Numbers]; // times (the last ones: added), as RmTune.Do has them
 }
 public static class RmStock {
  public const int Numbers=21,Count=100,Shelf=16;
  // What the letters below stand for, the place in the numbers, whether it is added, and whether less of it is better.
  //                              0 pull 1 top 2 grip 3 slide 4 brake 5 weight 6 circle 7 steer 8 shift 9 push 10 shot 11 damage 12 rough 13 landing 14 shots 15 trail | 16 lag 17 rain 18 down 19 bite 20 sway
  static readonly string[] keys={"pu","to","gr","sl","br","we","ci","st","sh","ps","so","da","ro","la","n","tr","lag","ra","dn","bi","sw"};
  static readonly string[] words={"pull","top speed","grip","","braking","weight","turning circle","steering","shift time","nitro push","nitro time","damage taken","drag off road","hold on landings","","","turbo wait","slip in the rain","downforce","traction","body roll"};
  static readonly bool[] less={false,false,false,false,false,true,true,false,true,false,false,true,true,false,false,false,true,true,false,false,true};
  static readonly int[] cost={1400,3900,8600};static readonly List<RmUpgrade> made=new List<RmUpgrade>(); // (above All: they are used to make it)
  public static readonly RmUpgrade[] All=Make();
  public static RmUpgrade Of(int id){return id>=1&&id<=All.Length?All[id-1]:id>All.Length&&id<=All.Length+Rare.Length?Rare[id-All.Length-1]:null;}
  // v27: six more that no shop has: the signs hidden in the cities bring them, for every car at once (Found: a bit for each).
  public static readonly RmUpgrade[] Rare=MakeRare();public static int Found;public static bool HasRare(int id){int k=id-All.Length-1;return k>=0&&k<Rare.Length&&(Found>>k&1)!=0;}public static void Unlock(int many){Found=(1<<Math.Max(0,Math.Min(Rare.Length,many)))-1;}
  static RmUpgrade[] MakeRare(){P(RmPart.Tyres,3,"Rooftop compound",1.6f,"gr16 sl12 br6 ro25 ra-20");P(RmPart.Suspension,3,"Hard landing kit",1.6f,"gr6 st18 ci-4 la85 ro-20 sw-35");P(RmPart.Gearbox,3,"Ghost shifter",1.6f,"sh-88 pu6 to0.5");P(RmPart.Nitro,3,"Midnight bottles",1.6f,"n3 ps38 so28 we2");P(RmPart.Turbo,3,"Backstreet twin turbos",1.7f,"pu11 to5 sl-3 lag-65 we1");P(RmPart.Engine,3,"The hidden engine",1.7f,"pu24 to9.5 sl-5 we1.5");RmUpgrade[] r=new RmUpgrade[made.Count-Count];for(int i=0;i<r.Length;i++)r[i]=made[Count+i];return r;}
  static void P(RmPart slot,int tier,string name,float dear,string does){RmUpgrade u=new RmUpgrade{Id=made.Count+1,Slot=slot,Tier=tier,Name=name};for(int i=0;i<Numbers;i++)u.M[i]=i==14||i==15||i==18?0f:1f;
   foreach(string w in does.Split(' ')){int n=0;while(n<w.Length&&char.IsLetter(w[n]))n++;int k=Array.IndexOf(keys,w.Substring(0,n));float v=float.Parse(w.Substring(n),NumberStyles.Float,CultureInfo.InvariantCulture);u.M[k]=k==14?v:k==15||k==18?v*.01f:1f+v*.01f;}
   u.Price=Mathf.RoundToInt(cost[tier-1]*RmTune.DearOf(slot)*dear/50f)*50;u.Does=Said(u);made.Add(u);}
  // "+9% pull, +4% top speed, +1% weight": first what is good about it.
  static string Said(RmUpgrade u){string good="",bad="";for(int i=0;i<Numbers;i++){string s=null;bool g=true;if(i==14){if(u.M[i]>0f){int n=(int)u.M[i];s="+"+n+(n==1?" shot of nitro":" shots of nitro");}}else if(i==3){if(u.M[i]!=1f){g=true;s=u.M[i]<1f?"slides further":"slides are shorter";}}else if(i==15){if(u.M[i]!=0f)s="turns in better on the brakes";}
     else{float v=i==18?u.M[i]*100f:(u.M[i]-1f)*100f;if(Math.Abs(v)>.04f){g=v>0f!=less[i];s=(v>0f?"+":"-")+Math.Abs(v).ToString("0.#",CultureInfo.InvariantCulture)+"% "+words[i];}}
    if(s==null)continue;if(g)good+=(good.Length>0?", ":"")+s;else bad+=(bad.Length>0?", ":"")+s;}return good+(bad.Length>0?(good.Length>0?", ":"")+bad:"")+".";}
  static RmUpgrade[] Make(){RmPart p=RmPart.Engine;
   P(p,1,"Cold air intake",.8f,"pu4 to1");P(p,1,"Street camshaft",1f,"pu6 to2 sl-2 we0.5");P(p,1,"Long-stroke kit",1.1f,"pu8 to-1 sl-3 we1.5");P(p,2,"Ported cylinder head",1f,"pu10 to5 sl-3 we1");P(p,2,"High-rev camshaft",1.05f,"pu7 to7.5 sl-3 we1");P(p,2,"Big-bore kit",1.1f,"pu14 to2 sl-5 we3");P(p,3,"Forged bottom end",1f,"pu16 to7 sl-5 we3 da-6");P(p,3,"Race block",1.25f,"pu20 to6.5 sl-7 we4.5");P(p,3,"High-rev race build",1.2f,"pu14 to10 sl-5 we2");P(p,3,"Light alloy block",1.15f,"pu16 to6 sl-5 we-1");
   p=RmPart.Nitro;P(p,1,"Single bottle",.8f,"n1 ps3 we0.5");P(p,1,"Small wet kit",1f,"n1 ps9 we1 pu-0.5");P(p,1,"Twin pocket bottles",1.2f,"n2 ps-4 so-10 we1");P(p,2,"Port injection",1f,"n1 ps16 so12 we1.5 pu-1");P(p,2,"Short sharp kit",.95f,"n1 ps26 so-12 we1.5 pu-1");P(p,2,"Long burn kit",1f,"n1 ps6 so32 we1.5 pu-1");P(p,3,"Twin race bottles",1.05f,"n2 ps28 so22 we2.5 pu-2");P(p,3,"Direct port kit",1.15f,"n1 ps38 so12 we2 pu-2");P(p,3,"Triple bottles",1.2f,"n3 ps12 so15 we4 pu-3");
   p=RmPart.Gearbox;P(p,1,"Short shifter",.75f,"sh-28");P(p,1,"Close second and third",1f,"sh-18 pu2 to-0.8");P(p,1,"Touring gear set",1f,"sh-15 to1.5 pu-0.5");P(p,2,"Sport gear set",1f,"sh-50 pu2.5 to-0.8");P(p,2,"Hillclimb gears",1.05f,"sh-42 pu4.5 to-3");P(p,2,"Overdrive gears",1.05f,"sh-42 to3 pu-0.5");P(p,3,"Dog-ring gearbox",1f,"sh-72 pu4 to-1.2");P(p,3,"Paddle-shift gearbox",1.2f,"sh-82 pu3 we1");P(p,3,"Sprint gearbox",1.1f,"sh-68 pu6 to-3.5");
   p=RmPart.Tyres;P(p,1,"Wider street set",.9f,"gr4 sl3 br1 ro10");P(p,1,"All-weather set",1f,"gr2 br1 ra-25 ro-8");P(p,1,"Hard-wearing set",.7f,"gr2.5 to0.5 sl1");P(p,2,"Sport compound",1f,"gr8 sl6 br2 ro25");P(p,2,"Rain-cut sport set",1.05f,"gr6 sl4 br2 ra-30 ro15");P(p,2,"Stiff-wall set",1f,"gr6 st5 sl3 br1.5 ro28");P(p,3,"Race compound",1f,"gr12 sl10 br4 ro45");P(p,3,"Soft qualifying set",1.25f,"gr14 sl12 br5 ro60 ra20 to-0.5");P(p,3,"Endurance set",1.05f,"gr10 sl7 br3 ro25 to0.5 ra-10");
   p=RmPart.Brakes;P(p,1,"Drilled discs",.9f,"br7 tr1 we0.3");P(p,1,"Sport pads",.75f,"br5 tr1");P(p,1,"Light brake drums",.8f,"br4 we-1");P(p,2,"Four-piston set",1f,"br14 tr2 we1");P(p,2,"Slotted big discs",1.05f,"br16 tr2 we2");P(p,2,"Trail-brake kit",1f,"br11 tr4 st2");P(p,3,"Six-piston set",1f,"br22 tr3 we1");P(p,3,"Carbon discs",1.3f,"br24 tr3 we-2");P(p,3,"Endurance brakes",1.05f,"br19 tr3 da-5 we1");
   p=RmPart.Suspension;P(p,1,"Lowering springs",.85f,"gr2 st5 ci-1 ro12 la-5 sw-15");P(p,1,"Sport dampers",1f,"gr1.5 st6 ci-1 la12 ro5");P(p,1,"Rough-road springs",1f,"gr0.5 la25 ro-18 sw8");P(p,2,"Coilover set",1f,"gr3.5 st12 ci-2.5 la15 ro12 sw-20");P(p,2,"Rally suspension",1.1f,"gr1.5 st7 ci-2 la45 ro-22 sw5");P(p,2,"Stiff roll bars",.9f,"gr2.5 st14 ci-2 ro20 sw-40");P(p,3,"Race coilovers",1f,"gr5 st18 ci-4 la30 ro18 sw-30");P(p,3,"Pushrod suspension",1.3f,"gr6 st22 ci-4 ro28 sw-45 la5");P(p,3,"Long-travel race set",1.15f,"gr3.5 st13 ci-3 la60 ro-15");
   p=RmPart.Weight;P(p,1,"Bare rear cabin",.7f,"we-4.5 pu2 da10");P(p,1,"Light seats",.9f,"we-3.5 pu1.5 da2");P(p,1,"Thin glass",1f,"we-5 pu2 gr0.5 da14");P(p,2,"Alloy panels",1f,"we-10 pu4.5 gr1 br2 da22");P(p,2,"Light doors and lid",.95f,"we-8.5 pu4 br2 da16");P(p,2,"Tube-frame rear",1.1f,"we-9 pu4 gr1 br2 da8");P(p,3,"Carbon body",1.25f,"we-17 pu7.5 gr2 br4 da38");P(p,3,"Stripped race shell",1f,"we-16 pu7 gr2 br3.5 da45");P(p,3,"Caged light shell",1.15f,"we-13 pu5.5 gr1.5 br3 da15");
   p=RmPart.Armour;P(p,1,"Bumper bars",.8f,"da-20 we4 pu-1.5");P(p,1,"Side beams",.9f,"da-22 we5 pu-2 to-0.4");P(p,1,"Light nose guard",1f,"da-16 we2 pu-0.8");P(p,2,"Welded frame",1f,"da-38 we10 pu-4 to-0.8");P(p,2,"Composite plates",1.3f,"da-34 we6 pu-2.5 to-0.5");P(p,2,"Skid plates",1f,"da-30 we7 pu-3 ro-15 la10");P(p,3,"Full armour",1f,"da-56 we16 pu-6.5 to-1.4");P(p,3,"Ram armour",1.1f,"da-60 we22 pu-8.5 to-2");P(p,3,"Carbon armour",1.4f,"da-48 we9 pu-3.5 to-0.8");
   p=RmPart.Turbo;P(p,1,"Small quick turbo",.9f,"pu3 to0.8 lag-40");P(p,1,"Low-pressure turbo",.85f,"pu4 to1.2 sl-1 we0.5");P(p,1,"Belt supercharger",1.1f,"pu5 to-0.5 lag-80 we1.5");P(p,2,"Twin small turbos",1.1f,"pu6 to2 sl-2 lag-30 we1.2");P(p,2,"Mid-size turbo",1f,"pu7 to2.5 sl-3 we1");P(p,2,"Twin-screw charger",1.2f,"pu8 lag-85 sl-3 we2.5");P(p,3,"Big single turbo",1f,"pu10 to4.5 sl-4 we1.5 lag30");P(p,3,"Twin race turbos",1.25f,"pu8.5 to3.5 sl-3 we1.8 lag-25");P(p,3,"Anti-lag turbo kit",1.35f,"pu8 to2.5 sl-3 we1.5 lag-65");
   p=RmPart.Exhaust;P(p,1,"Free-flow silencer",.8f,"pu1 to0.4 we-0.5");P(p,1,"Straight pipe",.7f,"pu1.6 we-0.8");P(p,1,"Rear-exit pipes",1f,"pu0.8 to0.8");P(p,2,"Sport manifold",1f,"pu2.2 to0.6 we-1");P(p,2,"Light steel system",1.05f,"pu1.8 to0.6 we-2");P(p,2,"Tuned-length pipes",1.1f,"pu1.2 to1.6 we-0.5");P(p,3,"Race manifold",1f,"pu3.2 to1 we-2");P(p,3,"Titanium system",1.4f,"pu2.8 to1 we-3.5");P(p,3,"Open side exits",.9f,"pu3.8 to0.4 we-2.2");
   p=RmPart.Diff;P(p,1,"Clutch-pack diff",1f,"gr0.5 sl2 bi1");P(p,1,"Welded diff",.6f,"sl-10 bi4 st-4");P(p,1,"Helical diff",1.1f,"gr0.8 bi1 st1");P(p,2,"Two-way diff",1f,"pu0.5 gr1 sl3 bi1");P(p,2,"Drift diff",1f,"sl-12 bi3 st3");P(p,2,"Torque-split diff",1.2f,"pu0.5 gr1.5 bi2 ra-10");P(p,3,"Race locking diff",1f,"pu1 gr1.5 sl5 bi1");P(p,3,"Active diff",1.4f,"pu1 gr2 bi2 st4 ra-12");P(p,3,"Drag spool",.9f,"pu2.5 bi6 st-6 sl-4");
   return made.ToArray();}

  // ---- what a shop has ---- hours: of the real clock. One for every place on the car first, then five more. Each place is filled anew every second day, at an hour of its own.
  public static List<int> At(uint seed,long hours){List<int> o=new List<int>();for(int i=0;i<Shelf;i++){long day=(hours+DealerBook.Mix(seed,(uint)i*7u+3u)%48u)/48;uint h=DealerBook.Mix(DealerBook.Mix(seed,(uint)i*131u+17u),(uint)day);int from=0,n=All.Length;
     if(i<RmBuild.Parts){from=-1;n=0;for(int k=0;k<All.Length;k++)if((int)All[k].Slot==i){if(from<0)from=k;n++;}}for(int k=0;k<n;k++){int id=from+(int)((h+(uint)k)%(uint)n)+1;if(!o.Contains(id)){o.Add(id);break;}}}return o;}
  // The one that is cheaper there these days, and by how much.
  public static int Special(uint seed,long hours){List<int> o=At(seed,hours);return o[(int)(DealerBook.Mix(seed,(uint)(hours/48)+99u)%(uint)o.Count)];}
  public const float SpecialOff=.25f;
  // What this shop asks: each has its own idea of what a thing is worth (nine tenths to eleven tenths). off: what is taken off besides.
  public static int Price(uint seed,int id,float off,bool special){RmUpgrade u=Of(id);if(u==null)return 0;double k=.9+DealerBook.Mix(seed,(uint)id*977u)%21u*.01;if(special)k*=1.0-SpecialOff;k*=1.0-Mathf.Clamp(off,0f,.5f);return Math.Max(50,(int)Math.Round(u.Price*k/10.0)*10);}
  // Which of these shops have it now (places in seeds).
  public static List<int> Where(int id,IList<uint> seeds,long hours){List<int> l=new List<int>();for(int i=0;i<seeds.Count;i++)if(At(seeds[i],hours).Contains(id))l.Add(i);return l;}
 }
}
