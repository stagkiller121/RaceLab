using System;
using System.Collections.Generic;
using UnityEngine;
namespace CitiesStreetRacing {
 // v23: the shop's fourth list, its upgrades (RmStock.cs): what it has these days, or all hundred and which shop of the city
 // has them; what each one does to the car driven here; bought, it is bolted on at once. The garage only changes what is owned.
 internal sealed partial class DealerDesk {
  const int PartsList=3;internal bool Bolted; // something of the car driven has changed (whoever opened this takes its numbers again)
  sealed class Up {internal RmUpgrade U;internal int Price;internal bool Here,Has,On,Special;internal string Cost="",Say="";}
  readonly List<Up> ups=new List<Up>();Up up;int upFocus=-1,upSlot,upId;bool upAll,upBring;Vector2 upScroll;float upViewH=400f;static string[] slotNames;
  int kTurn=-1,kCash,kSlot,kFor;bool kAll,kFree;long kHour;string kFind="";VehicleInfo kNow;string upNote="";
  static string[] SlotNames{get{if(slotNames!=null)return slotNames;string[] s=new string[RmBuild.Parts+1];s[0]="All";Array.Copy(RmTune.Names,0,s,1,RmBuild.Parts);return slotNames=s;}}
  float UpOff{get{return Mathf.Min(.35f,Shop.Off+RacerMode.HomeNow()+regular+(haggled>0?haggled*.01f:0f));}}
  bool Mine_{get{return now!=null&&Shop.Has(now.name)&&now.name!=Shop.Lent;}}
  // Once a frame, before it is drawn; made anew when something has changed.
  void Ups(){if(kTurn==RacerMode.ShopTurn&&kCash==Shop.Cash&&kSlot==upSlot&&kAll==upAll&&kFree==Shop.Free&&kHour==Hours&&kNow==now&&kFor==linesMade&&kFind==search)return;kTurn=RacerMode.ShopTurn;kCash=Shop.Cash;kSlot=upSlot;kAll=upAll;kFree=Shop.Free;kHour=Hours;kNow=now;kFor=linesMade;kFind=search;
   RmBuild b=now!=null?Shop.For(now.name):new RmBuild();List<int> here=at!=null?RmStock.At(at.Seed,Hours):new List<int>();int special=at!=null?RmStock.Special(at.Seed,Hours):0;Dictionary<int,DealerSpot> where=new Dictionary<int,DealerSpot>();if(upAll||at==null)foreach(DealerSpot s in DealerCity.Spots)if(s!=at&&s.Kind==DealerKind.Cars)foreach(int id in RmStock.At(s.Seed,Hours))if(!where.ContainsKey(id))where[id]=s;
   ups.Clear();string find=search.Trim();foreach(RmUpgrade u in RmStock.All){bool h=here.Contains(u.Id);if(!upAll&&at!=null&&!h||upSlot>0&&(int)u.Slot!=upSlot-1||find.Length>0&&u.Name.IndexOf(find,StringComparison.OrdinalIgnoreCase)<0&&u.Does.IndexOf(find,StringComparison.OrdinalIgnoreCase)<0)continue;DealerSpot o;where.TryGetValue(u.Id,out o);
    Up l=new Up{U=u,Here=h,Special=h&&u.Id==special,Has=b.HasUp(u.Id),On=b.Up(u.Slot,Shop.Free)==u.Id};l.Price=h?RmStock.Price(at.Seed,u.Id,UpOff,l.Special):o!=null?RmStock.Price(o.Seed,u.Id,Mathf.Min(.35f,Shop.Off+RacerMode.HomeNow()),RmStock.Special(o.Seed,Hours)==u.Id):0;
    l.Cost=l.On?"On your car":l.Has?"Yours":Shop.Free?"Free":l.Price>0?GarageBench.Money(l.Price):"";l.Say=l.Special&&!l.Has?"Special offer, "+Mathf.RoundToInt(RmStock.SpecialOff*100f)+"% off":h?"":o!=null?"At "+o.Name+" now":"In no shop of the city today";ups.Add(l);}
   ups.Sort((x,y)=>{int c=(x.Special?0:1)-(y.Special?0:1);if(c!=0)return c;c=((int)x.U.Slot).CompareTo((int)y.U.Slot);if(c!=0)return c;c=x.U.Tier.CompareTo(y.U.Tier);return c!=0?c:x.U.Id.CompareTo(y.U.Id);});
   upFocus=-1;for(int i=0;i<ups.Count;i++)if(ups[i].U.Id==upId)upFocus=i;if(upFocus<0&&ups.Count>0)upFocus=0;up=upFocus>=0?ups[upFocus]:null;upId=up!=null?up.U.Id:0;upNote=at==null?"All one hundred. Car shops sell them.":upAll?"All one hundred, and which shop has them now.":"Some change every day. Other shops have other ones.";countAt=-1;}
  void ChooseUp(int i){if(i<0||i>=ups.Count)return;upFocus=i;up=ups[i];if(up.U.Id!=upId){upId=up.U.Id;armed="";side=Vector2.zero;}}
  void BuyUp(){Up l=up;if(l==null)return;if(l.On){Ui.Toast("It is on your car");return;}if(l.Has&&!Shop.Free){Ui.Toast("It is yours already: put it on in the garage at home",Ui.Warn);return;}if(!AtShop){Way();return;}if(!l.Here&&!Shop.Free){Ui.Toast(l.Say.Length>0?l.Say:"This shop doesn't have it today",Ui.Warn);return;}
   if(!Mine_){Ui.Toast("Come in a car of your own: the part is made to fit it",Ui.Warn);return;}if(!Shop.Free&&l.Price>Shop.Cash){Ui.Toast("That costs "+GarageBench.Money(l.Price-Shop.Cash)+" more than you have",Ui.Warn);return;}if(!Shop.Free&&!Sure("part "+l.U.Id)||Closed())return;
   if(!Shop.BuyUp(now.name,l.U.Id,l.Price)){Ui.Toast("That didn't work: your money is untouched",Ui.Warn);return;}Bolted=true;RacerMode.SaveShop();if(!Shop.Free){RacerMode.Career.Add("deal.parts",1);RacerMode.SaveCareer();}if(just==now.name)just="";Ui.Toast(l.U.Name+": on your "+nowName_+(Shop.Free?"":". "+GarageBench.Money(l.Price)+" paid"));}
  string nowName_{get{return now!=null?GarageWindow.Nice(now):"car";}}

  // ---- drawn ----
  void PartShelf(){int s=Ui.Pills(upSlot,SlotNames,99,null,28f);if(s!=upSlot){upSlot=s;armed="";upBring=true;}
   GUILayout.BeginHorizontal();Rect g=GUILayoutUtility.GetRect(Ui.Px(24),Ui.Px(30),GUILayout.Width(Ui.Px(24)));Ui.Icon(g,Ic.Search,Soft);string f=Ui.Field(search,"Find a part, or what it does",40);if(f!=search)search=f;if(at!=null&&Ui.Button(upAll?Ic.Search:Ic.Cash,upAll?"All one hundred":"Here today",null,30f,true)){upAll=!upAll;upBring=true;}GUILayout.EndHorizontal();
   upScroll=Ui.BeginScroll(upScroll);float h=Ui.Px(64);Rect r=GUILayoutUtility.GetRect(1f,Mathf.Max(1.5f,ups.Count)*h,Full);int over=-1;Vector2 m=Event.current.mousePosition;if(r.Contains(m)&&Ui.Hot(r))over=(int)((m.y-r.y)/h);
   if(Painting){if(ups.Count==0)Ui.Write(new Rect(r.x+Ui.Px(8),r.y+Ui.Px(8),r.width,Ui.Px(24)),"No part like that "+(upAll||at==null?"among the hundred.":"here today."),Ui.One,Color.white);int a=Mathf.Max(0,(int)(upScroll.y/h)-1),z=Mathf.Min(ups.Count,a+(int)(upViewH/h)+4);for(int i=a;i<z;i++)PartRow(new Rect(r.x,r.y+i*h,r.width,h-Ui.Px(5)),ups[i],i==upFocus,i==over);}
   if(Click(r)&&over>=0&&over<ups.Count)ChooseUp(over);Ui.EndScroll();if(Painting){upViewH=GUILayoutUtility.GetLastRect().height;if(upBring&&upFocus>=0){upBring=false;float y0=upFocus*h,y1=y0+h,y=upScroll.y;if(y0<y)y=y0;else if(y1>y+upViewH)y=y1-upViewH;upScroll.y=Mathf.Max(0f,y);}}
   Rect n=GUILayoutUtility.GetRect(1f,Ui.Px(22),Full);if(Painting)Ui.Write(new Rect(n.x,n.y+Ui.Px(3),n.width,n.height),upNote,Ui.One,Soft);}
  static readonly Color[] TierC={new Color(.29f,.8f,.5f),new Color(.3f,.72f,1f),new Color(1f,.83f,.28f)};
  void PartRow(Rect q,Up l,bool on,bool hot){Ui.Fill(q,Ui.Px(8),on?new Color(.33f,.235f,.21f,1f):hot?RowHot:RowC);if(on)Ui.Fill(new Rect(q.x,q.y+Ui.Px(6),Ui.Px(3),q.height-Ui.Px(12)),Ui.Px(2),Ui.Accent);float s=Ui.Px(40);Rect b=new Rect(q.x+Ui.Px(9),q.y+(q.height-s)*.5f,s,s);Ui.Fill(b,Ui.Px(8),Ui.Quiet);Ui.Icon(new Rect(b.x+s*.2f,b.y+s*.2f,s*.6f,s*.6f),GarageBench.PartIcons[(int)l.U.Slot],TierC[l.U.Tier-1]);
   float x=b.xMax+Ui.Px(10),w=q.xMax-x-Ui.Px(12),cw=Ui.Wide(l.Cost,Ui.One);Right(new Rect(q.x,q.y+Ui.Px(5),q.width-Ui.Px(12),Ui.Px(22)),l.Cost,Ui.One,l.Has||l.On?Ui.Good:!l.Here?Soft:l.Price>Shop.Cash&&!Shop.Free?new Color(1f,.5f,.48f):Ui.Gold);Ui.Write(new Rect(x,q.y+Ui.Px(4),w-cw-Ui.Px(8),Ui.Px(22)),l.U.Name,Ui.One,Color.white);
   Left(new Rect(x,q.y+Ui.Px(25),w,Ui.Px(16)),RmTune.Names[(int)l.U.Slot]+", "+RmTune.Levels[l.U.Tier].ToLowerInvariant()+(l.Say.Length>0?".  "+l.Say:""),Ui.Num,l.Special?Ui.Gold:Soft);Left(new Rect(x,q.y+Ui.Px(40),w,Ui.Px(16)),l.U.Does,Ui.Num,Soft);}
  int pFor=-1,pTurn=-1,pWant=-1;float pAt;VehicleInfo pNow;string[] pNames,pOld,pNew;readonly float[] p0=new float[4],p1=new float[4];string pRated="",pWorn="";
  // The car driven as it is, and with this part on it.
  void PartMeasure(){if(up==null||now==null)return;int id=up.U.Id;if(pFor==id&&pTurn==RacerMode.ShopTurn&&pNow==now)return;if(pWant!=id){pWant=id;pAt=Time.unscaledTime+.12f;}if(Time.unscaledTime<pAt)return;pFor=id;pTurn=RacerMode.ShopTurn;pNow=now;RmBuild a=Shop.For(now.name),b=a.Copy();b.GetUp(id);b.Named[(int)up.U.Slot]=id;
   RmSpec x=RacerMode.SpecFor(now,a),y=RacerMode.SpecFor(now,b);RmFigures f=RmTune.Measure(x),g=RmTune.Measure(y);bool mph=RacerMode.Mph;pNames=GarageDesk.FigureNames(mph);pOld=GarageDesk.Told(f,mph);pNew=GarageDesk.Told(g,mph);GarageDesk.Marks(f,p0);GarageDesk.Marks(g,p1);pRated="Your "+nowName_+": rated "+Hud.Num(RmTune.Rating(x))+", with it "+Hud.Num(RmTune.Rating(y))+".";pWorn=RmTune.Worn(a,up.U.Slot,Shop.Free);}
  void PartChosen(){if(up==null){Ui.Hint("Choose a part on the left.");Switches();return;}RmUpgrade u=up.U;Rect r=GUILayoutUtility.GetRect(1f,Ui.Px(58),Full);if(Painting){float s=Ui.Px(50);Rect b=new Rect(r.x,r.y+Ui.Px(2),s,s);Ui.Fill(b,Ui.Px(9),Ui.Quiet);Ui.Icon(new Rect(b.x+s*.2f,b.y+s*.2f,s*.6f,s*.6f),GarageBench.PartIcons[(int)u.Slot],TierC[u.Tier-1]);float x=b.xMax+Ui.Px(12),w=r.xMax-x;Ui.Write(new Rect(x,r.y+Ui.Px(2),w,Ui.Px(28)),u.Name,Ui.H1,Color.white);Ui.Write(new Rect(x,r.y+Ui.Px(30),w,Ui.Px(20)),RmTune.Names[(int)u.Slot]+", "+RmTune.Levels[u.Tier].ToLowerInvariant()+(up.Say.Length>0?".  "+up.Say:""),Ui.One,up.Special?Ui.Gold:Soft);}
   GUILayout.Label(u.Does,Ui.Body);bool en=GUI.enabled,ready=pFor==u.Id&&pNow==now;
   if(!Mine_)Ui.Hint("Parts are bought for the car you came in. Come in one of your own.");
   else if(up.On){GUI.enabled=false;Ui.Button(Ic.Check,"On your car",Ui.Primary,40f);GUI.enabled=en;}
   else if(up.Has&&!Shop.Free)Ui.Hint("It is yours already. The garage at home, or a Race garage, puts it on.");
   else if(!AtShop){if(at!=null){if(Ui.Button(Ic.Route,(RacerMode.On?"Show me the way to ":"Show me ")+at.Name,Ui.Primary,40f))todo=Way;Ui.Hint("You can look from here. Parts are sold at the shop.");}else Ui.Hint(DealerCity.Spots.Length>0?"Parts are sold at the car shops.":CarShopCity.Why);}
   else if(!up.Here&&!Shop.Free)Ui.Hint(up.Say.Length>0?up.Say+(up.Price>0?", for about "+GarageBench.Money(up.Price)+".":"."):"This shop doesn't have it today.");
   else if(up.Price>Shop.Cash&&!Shop.Free){GUI.enabled=false;Ui.Button(Ic.Lock,up.Cost+": you are "+GarageBench.Money(up.Price-Shop.Cash)+" short",Ui.Primary,40f);GUI.enabled=en;}
   else{bool ask=Asked("part "+u.Id);if(Ui.Button(ask?Ic.Warn:Ic.Gear,ask?"Sure? Click again to pay "+up.Cost:Shop.Free?"Fit it, free":"Buy and fit it for "+up.Cost,ask?Ui.Danger:Ui.Primary,40f))todo=BuyUp;}
   if(now!=null){if(ready&&!up.On)Ui.Hint("In its place now: "+(pWorn=="Stock"?"the part it came with":pWorn+". You keep that one")+".");Rect q=GUILayoutUtility.GetRect(1f,Ui.Px(116),Full);if(Painting){if(ready&&pNew!=null)GarageDesk.Bars(q,pNames,pOld,pNew,p0,p1);else Ui.Fill(q,Ui.Px(8),RowC);}Rect n=GUILayoutUtility.GetRect(1f,Ui.Px(24),Full);if(Painting&&ready)Ui.Write(new Rect(n.x,n.y+Ui.Px(2),n.width,Ui.Px(20)),pRated,Ui.One,Soft);}
   if(AtShop&&Mine_){if(Ui.Button(Ic.Tyre,"Tyres and body parts",null,32f)){ToGarage=true;Leave();}Ui.Hint("Those are sold here too, in the shop's workshop.");}Switches();}
 }
}
