using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;
namespace CitiesStreetRacing {
 // v26 (user: "For the "Order any car" part in a car shop, make it triple the price if they want to order a car and have it take 3-5 in game days for it to
 // show up"): a car ordered from another town is paid for at once and is theirs when its day has come, wherever they are then. No engine calls in here.
 public sealed class CarOrder {
  public const int Least=3,Most=5,AtOnce=4; /* days on the road; how many may be on their way */const long Day=TimeSpan.TicksPerDay;
  public string Model="";public long Due;public int Price,Shop;
  public static int Days(uint dice){return Least+(int)(DealerBook.Mix(dice,77u)%(uint)(Most-Least+1));}
  // How many days are left, counted as people do: 1 until it is there.
  public int Left(long now){return Due<=now?0:(int)((Due-now+Day-1)/Day);}
  // An older save of the city was loaded, and its calendar went back: it takes no longer than any other.
  public bool Mend(long now){if(Due-now<=Most*Day)return false;Due=now+Most*Day;return true;}
  public static CarOrder Find(List<CarOrder> l,string model){foreach(CarOrder o in l)if(o.Model==model)return o;return null;}
  public static string Write(List<CarOrder> l){if(l.Count==0)return null;string[] s=new string[l.Count];for(int i=0;i<s.Length;i++)s[i]=l[i].Due.ToString(CultureInfo.InvariantCulture)+"~"+l[i].Price.ToString(CultureInfo.InvariantCulture)+"~"+l[i].Shop.ToString(CultureInfo.InvariantCulture)+"~"+l[i].Model;return string.Join("\t",s);}
  public static List<CarOrder> Read(string t){List<CarOrder> l=new List<CarOrder>();if(string.IsNullOrEmpty(t))return l;foreach(string s in t.Split('\t')){string[] p=s.Split(new[]{'~'},4);long due;int price,shop;if(p.Length<4||p[3].Length==0||!long.TryParse(p[0],NumberStyles.Integer,CultureInfo.InvariantCulture,out due)||due<0||due>DateTime.MaxValue.Ticks||!int.TryParse(p[1],NumberStyles.Integer,CultureInfo.InvariantCulture,out price)||price<0||!int.TryParse(p[2],NumberStyles.Integer,CultureInfo.InvariantCulture,out shop)||Find(l,p[3])!=null)continue;l.Add(new CarOrder{Due=due,Price=price,Shop=shop,Model=p[3]});}return l;}
 }
 public sealed partial class RacerMode {
  static string orderKey="",orderText;static List<CarOrder> orders=new List<CarOrder>();static int orderFrame,orderErrors,orderSum;internal static int OrderTurn; // OrderTurn: goes up when an order or its days changed
  static long CityNow{get{return SimulationManager.instance.m_currentGameTime.Ticks;}}
  // The orders of this city. (Asked often: read anew only when what is written has changed.)
  internal static List<CarOrder> Orders(){ReadCareer();SimulationMetaData m=SimulationManager.instance.m_metaData;string k="order."+RmQuarters.City(m!=null?m.m_gameInstanceIdentifier:""),t=Career.Get(k);if(k!=orderKey||!ReferenceEquals(t,orderText)){orderKey=k;orderText=t;orders=CarOrder.Read(t);OrderTurn++;}return orders;}
  static void OrdersKeep(){Career.Set(orderKey,CarOrder.Write(orders));orderText=Career.Get(orderKey);OrderTurn++;SaveCareer();}
  internal static int DaysTo(string model){CarOrder o=CarOrder.Find(Orders(),model);return o==null?0:Math.Max(1,o.Left(CityNow));}
  internal static int PaidFor(string model){CarOrder o=CarOrder.Find(Orders(),model);return o==null?0:o.Price;}
  // Paid and on its way; how many days it takes (0: that can't be done).
  internal static int OrderCar(VehicleInfo v,int price,int building){List<CarOrder> l=Orders();if(v==null||l.Count>=CarOrder.AtOnce||CarOrder.Find(l,v.name)!=null||Shop.Owned.Contains(v.name)||!Shop.Spend(price))return 0;int d=CarOrder.Days(unchecked((uint)Environment.TickCount^(uint)CityNow));l.Add(new CarOrder{Model=v.name,Price=price,Shop=building,Due=CityNow+d*TimeSpan.TicksPerDay});SaveShop();OrdersKeep();return d;}
  // All of the money back.
  internal static bool CancelOrder(string model){List<CarOrder> l=Orders();CarOrder o=CarOrder.Find(l,model);if(o==null)return false;l.Remove(o);OrdersKeep();Refund(o.Price);return true;}
  static void Refund(int n){Shop.Cash=(int)Math.Min((long)RmGarage.MostCash,(long)Shop.Cash+n);SaveShop();}
  // Asked once a frame in both ways of playing (DealerIcons.cs): whose day has come?
  internal static void OrderStep(){if(orderErrors>=5||(orderFrame=(orderFrame+1)%30)!=0)return;try{ReadShop();List<CarOrder> l=Orders();if(l.Count==0)return;long now=CityNow;int sum=0;bool mended=false;foreach(CarOrder o in l){mended|=o.Mend(now);sum+=o.Left(now);}if(mended)OrdersKeep();if(sum!=orderSum){orderSum=sum;OrderTurn++;}
    for(int i=0;i<l.Count;i++){CarOrder o=l[i];if(o.Due>now)continue;l.RemoveAt(i);OrdersKeep();VehicleInfo v=PrefabCollection<VehicleInfo>.FindLoaded(o.Model);if(v==null||!Shop.Buy(o.Model,0)){Refund(o.Price);OrderTell(v==null?"A car you ordered can't be had any more: "+GarageBench.Money(o.Price)+" came back.":"You have the "+GarageWindow.Nice(v)+" already: "+GarageBench.Money(o.Price)+" came back.",new Color(1f,.75f,.3f));return;}
     SaveShop();if(o.Shop>0)Career.Set("deal.last",o.Shop);Career.Add("deal.bought",1);Done_(RmDeed.CarBought,o.Price,v.name);SaveCareer();OrderTell("The "+GarageWindow.Nice(v)+" you ordered is here. It is in your garage.",ShowTeal);return;}} /* (one at a time) */
   catch(Exception ex){if(orderErrors++<5)Debug.LogWarning("[RaceLab] Car orders: "+ex);}}
  static void OrderTell(string t,Color c){if(On&&Me!=null){Me.Popup(t.ToUpperInvariant(),4.5f,c);Me.HudSay(t,0);}else PlayerLife.Say(t,c,Ic.Car);}
 }
}
