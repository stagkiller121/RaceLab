using System;
using System.Collections.Generic;
using ColossalFramework.UI;
using UnityEngine;
namespace CitiesStreetRacing {
 // v22: what the car shop does outside its hall - a test drive in one of its cars, one car traded for another - and the news of the wish list.
 public sealed partial class RacerMode {
  // ================================================================== one car for another
  // The dealer takes `give` and hands over `take`; the difference is paid. All of it or nothing. (The one given may be the one they drive: whoever asks puts them into the new one straight after.)
  internal static bool TradeCar(VehicleInfo give,VehicleInfo take,int price,int building){if(give==null||take==null)return false;int worth=WorthOf(give);if(!Shop.Trade(give.name,take.name,price,worth))return false;foreach(string n in CarNotes)Career.Set(CarNoteKey(n,give.name),null);SaveShop();if(building>0)Career.Set("deal.last",building);Career.Add("deal.bought",1);Career.Add("deal.sold",1);
   Done_(RmDeed.CarSold,worth,give.name);Done_(RmDeed.CarBought,price,take.name);SaveCareer();return true;}

  // ================================================================== a test drive
  const float TestLong=75f,TestHold=.6f;static readonly Color ShowTeal=new Color(.16f,.9f,.74f,1f);
  VehicleInfo testOf,testMine,testLast;DealerSpot testAt;float testLeft,testHeld;bool testOver;int testSaid=-1;string testClock="";static int roomErrors;
  // One of the shop's cars is under them, lent: it is written down nowhere, and nothing they do in it sticks to a car of theirs.
  internal bool Testing{get{return testOf!=null;}}
  // "": they are off. Else why not.
  internal string TestDrive(VehicleInfo v,DealerSpot at){if(v==null||me==null||city==null)return "Not now";if(testOf!=null)return "One test drive at a time";if(phase!=Phase.Roam)return "Finish or leave the race first";if(me.Law.Chased)return "Lose the police first";if(me.Duty||Theirs)return "Not while you drive a car that isn't yours";if(Shop.Has(v.name))return "This one is yours: just drive it";
   VehicleInfo mine=me.Info;Shop.Lent=v.name;try{Swap(v);}catch(Exception){Shop.Lent="";throw;}if(me.Info!=v){Shop.Lent="";return "That didn't work";}Model=mine.name; /* (at once: whatever is saved on the way, the lent car isn't in it) */
   testMine=mine;testAt=at;testOf=v;testLeft=TestLong;testHeld=0f;testOver=false;testSaid=-1;haveCam=false;Popup("TEST DRIVE: "+GarageWindow.Nice(v).ToUpperInvariant(),3f,ShowTeal);HudSay("Bring it back in one piece. Hold Backspace to go back to the shop now",0);return "";}
  // Back into their own. shop: at its door, and its show is open again on the car they tried.
  void TestDone(bool shop){if(testOf==null)return;VehicleInfo mine=testMine;testLast=testOf;testOf=testMine=null;testOver=false;Shop.Lent="";if(me==null||mine==null)return;if(me.Info!=mine)Swap(mine);if(!shop||testAt==null||phase!=Phase.Roam||me.Law.Chased||garage)return;
   Vector3 p=testAt.Door,q;float y;foreach(Lot l in lots)if(l.At==testAt&&l.Ok)p=l.Mark;if(city.Snap(p,45f,Vector3.forward,out q,out y)&&RmMath.Ok(q)&&RmMath.Ok(y))RmStrip.PutBack(me.C,q+Vector3.up*.3f,y);haveCam=false;Popup("BACK AT THE SHOP",2f,ShowTeal);if(DealerCity.Is(testAt.Id))OpenDealerAt(testAt);}
  void RoomOops(string what,Exception ex){if(roomErrors++<5)Debug.LogWarning("[RaceLab] Car shop, "+what+": "+ex);}
  // From the city view: racer mode starts at the shop's door, and the drive with it.
  static VehicleInfo cityTest;static DealerSpot cityTestAt;static float cityTestTill;
  internal static string CityTest(VehicleInfo v,DealerSpot at){if(v==null||at==null)return "Not now";if(!PlayerLife.MayEnter())return "First make or choose your citizen: press Be a racer at the top of the screen";cityTest=v;cityTestAt=at;cityTestTill=Time.unscaledTime+60f;bool ok=false;try{VehicleInfo mine=Driven();ok=mine!=null&&EnterAt(at.Door,mine.name);}catch(Exception ex){if(roomErrors++<5)Debug.LogWarning("[RaceLab] Car shop, to racer mode: "+ex);}if(ok)return "";cityTest=null;cityTestAt=null;return "For a test drive come to the shop in racer mode";}

  partial void OnFrame_Room(float dt){try{if(cityTest!=null){VehicleInfo v=cityTest;DealerSpot at=cityTestAt;cityTest=null;cityTestAt=null;if(Time.unscaledTime<cityTestTill){string no=TestDrive(v,at);if(no.Length>0)Popup(no.ToUpperInvariant(),3f,new Color(1f,.75f,.3f));}}
    if(testOf==null)return;if(me.Info!=testOf){if(me.Duty)return;Shop.Lent="";testOf=testMine=null;testOver=false;return;} /* (they changed cars themselves: the lent one is back at the shop) */
    if(bustFor>0f)return;if(testOver){TestDone(false);Popup("THE SHOP HAS ITS CAR BACK",3f,ShowTeal);return;}
    testLeft-=dt;if(testLeft<=0f){testLeft=0f;if(!me.Law.Chased)TestDone(true);}}catch(Exception ex){RoomOops("a test drive",ex);TestLetGo();}}
  void TestLetGo(){testOf=testMine=null;testOver=false;Shop.Lent="";}
  partial void OnKeys_Room(ushort press,ref RmInput i){if(testOf==null)return;joinAsked=false;if(Input.GetKey(KeyCode.Backspace))testHeld+=Mathf.Min(Time.unscaledDeltaTime,.1f);else testHeld=0f;if(testHeld>TestHold){testHeld=0f;TestEnd();}}
  void TestEnd(){if(testOf==null)return;if(me!=null&&me.Law.Chased){Popup("LOSE THE POLICE FIRST",2f,new Color(.6f,.72f,1f));return;}testLeft=0f;}
  partial void OnBusted_Room(int level){if(testOf!=null)testOver=true;} // (a moment later: the police are still busy with the car here)
  partial void OnLeave_Room(){try{TestDone(false);}catch(Exception ex){RoomOops("the mode ends",ex);}TestLetGo();cityTest=null;testLast=null;}
  partial void OnMenu_Room(){if(testOf==null||menuUi.Pages.Count==0)return;RmItem d=RmItem.Do(Ic.Car,"End the test drive",()=>guiTodo=()=>{ShutMenu();TestEnd();},"Back to the car shop and into your own car. Holding Backspace while you drive does the same.");d.Tint=ShowTeal;menuUi.Pages[0].Items.Add(d);}
  // The clock of the test drive, at the top.
  partial void OnGui_Room(){if(testOf==null||menu||garage||phase!=Phase.Roam)return;int n=Mathf.CeilToInt(testLeft);if(n!=testSaid){testSaid=n;testClock=n/60+":"+(n%60).ToString("00");}float S=RmDraw.K,w=330f*S;Color c=testLeft<10f?new Color(1f,.6f,.3f):ShowTeal;float y=(me.Law.Chased?120f:!string.IsNullOrEmpty(hud.Call)||!string.IsNullOrEmpty(hud.Other)?70f:22f)+(hud.Point?108f:0f); /* (under the police's plate and the arrow) */Rect r=new Rect((RmDraw.W-w)*.5f,y*S,w,62f*S);RmDraw.Plate(r,c);RmDraw.Plain(new Rect(r.x+22f*S,r.y+8f*S,w,30f*S),me.Law.Chased&&n<=0?"LOSE THE POLICE":"TEST DRIVE",22f,Color.white);
   RmDraw.Plain(new Rect(r.x,r.y+8f*S,w-20f*S,30f*S),testClock,24f,c,TextAnchor.MiddleRight);RmDraw.Bar(new Rect(r.x+22f*S,r.y+44f*S,w-42f*S,6f*S),testHeld>0f?testHeld/TestHold:testLeft/TestLong,testHeld>0f?Color.white:c);}

  // ================================================================== the wish list: a line when a shop has one of them
  // Asked once a frame in both ways of playing; looks through the shops once an hour (their stock changes then) and when either list has changed, one shop at a time.
  static DealerSpot[] wishShops;static string wishNote="";static long wishHour=-1;static int wishAt=-1,wishFrame;static List<VehicleInfo> wishCars;static List<CarFacts> wishFacts;static int wishErrors;
  internal static void WishStep(){if(wishErrors>=5||(wishFrame=(wishFrame+1)%45)!=0)return;try{ReadCareer();string note=Career.Get("deal.wish");if(note.Length==0){wishAt=-1;wishHour=-1;return;}DealerSpot[] now=DealerCity.Spots;long hour=DateTime.UtcNow.Ticks/TimeSpan.TicksPerHour;
    if(now!=wishShops||hour!=wishHour||!string.Equals(note,wishNote)){wishShops=now;wishHour=hour;wishNote=note;wishAt=0;wishCars=null;}if(wishAt<0||wishAt>=now.Length)return;if(On&&(Me==null||Me.phase!=Phase.Roam||Me.garage||Me.menu||Me.me==null||Me.me.C.Speed>40f))return; /* (told when there is time to read it) */
    if(wishCars==null){wishCars=new List<VehicleInfo>();wishFacts=new List<CarFacts>();foreach(VehicleInfo v in AllCars())if(CarBook.Of(v)!=null)wishCars.Add(v);wishCars.Sort((a,b)=>string.CompareOrdinal(a.name,b.name));foreach(VehicleInfo v in wishCars)wishFacts.Add(CarBook.Of(v));} /* (in the same order as the shop's own list: DealerDesk.Lines) */
    DealerSpot s=now[wishAt++];List<int> stock=DealerBook.Stock(wishFacts,s.Mask,Career.Open,s.Seed,hour);string told=Career.Get("deal.told");for(int i=0;i<stock.Count;i++){VehicleInfo v=wishCars[stock[i]];if(!ShowDeal.Wished(note,v.name)||Shop.Owned.Contains(v.name)||!ShowDeal.Tell(ref told,DealerBook.Week(hour),s.Seed,v.name,i==0))continue;
      string text="The "+GarageWindow.Nice(v)+" on your wish list is "+(i==0?"car of the week, "+Mathf.RoundToInt(DealerBook.WeekOff(s.Seed,hour)*100f)+"% off, ":"")+"at "+s.Name+".";Career.Set("deal.told",told);if(On){CareerDirty=true;Me.Popup("ON YOUR WISH LIST: "+GarageWindow.Nice(v).ToUpperInvariant(),4.5f,ShowTeal);Me.HudSay(text,0);wishAt=Math.Max(0,wishAt-1);return;} /* (one line at a time: the same shop again next time) */
      StreetNews.PostAt("City Business",text,s.P);SaveCareer();}}
   catch(Exception ex){if(wishErrors++<5)Debug.LogWarning("[RaceLab] Wish list: "+ex);}}
 }
}
