using System;
using UnityEngine;
namespace CitiesStreetRacing {
 // Racer mode: the small arrows over everybody who is in the race (user: "a little marker on top of their vehicle in a race to
 // know who is in the race"), and the colour of each racer's nitro (user: "different nitro colors available for racers").
 public sealed partial class RacerMode {
  internal static bool MarksOn=true; // the player's switch "Markers over racers"
  static readonly Color MarkMate=new Color(.3f,1f,.45f),MarkPolice=new Color(.25f,.5f,1f);
  sealed partial class Ride {internal string MarkText="";internal int MarkFor=-1;internal Vector3 MarkAt;internal Color MarkC;internal bool Marked;} // (the words are made when the place changes)
  // Who is marked, and in which colour.
  RmBikes.Mark MarkOf(Ride r,out Color c){bool racing=race!=null&&(phase==Phase.Race||phase==Phase.Count);RmRunner w=racing&&!r.Cop&&r.Runner>0&&r.Runner<race.Who.Length?race.Who[r.Runner]:null;RmBikes.Mark m=RmBikes.Marks(r.Cop,r.Siren,racing&&(r.Cop||w!=null),w!=null&&w.Out||r.Law.Caught||r.Gone,w!=null&&w.Done>=0f,r.Tag=="mate",phase==Phase.Race&&w!=null?w.Place:0);
   c=m==RmBikes.Mark.Mate?MarkMate:m==RmBikes.Mark.Leader?HudGold:m==RmBikes.Mark.Police?MarkPolice:RmBikes.Bright(PaintOf(r));c.a=1f;return m;}
  void MarkDraw(RenderManager.CameraInfo info){float glow=GateGlow*1.15f,t=RaceFx.Clock;for(int k=0;k<rides.Count;k++){Ride r=rides[k];r.Marked=false;if(r==me||!MarksOn||garage||!r.C.Sane||!RmMath.Ok(r.Drawn))continue;Color c;if(MarkOf(r,out c)==RmBikes.Mark.None)continue;
    Vector3 top=r.Drawn+Vector3.up*(r.C.S.Size.y+(r.Bk!=null?.25f:.1f)),d=top-info.m_position;float far=d.magnitude,a=RmBikes.Shown(far);if(a<=.01f||Vector3.Dot(d,info.m_forward)<0f)continue;float s=RmBikes.Size(far);
    Vector3 at=top+Vector3.up*(.35f+s*1.5f+(far<60f?.35f:0f)+RmBikes.Bob(t,r.Slot,s));FxDraw.Put(FxDraw.Chevron,FxDraw.Cover,at,RmTurn.Frame(Vector3.down,-d),new Vector3(s,s,s),c,glow,a*.95f);
    r.Marked=true;r.MarkC=c;r.MarkAt=top+Vector3.up*.3f;}}
  // The name and place under the arrows of those who are near.
  void MarkWords(){if(!MarksOn||HudMode==2||race==null||phase!=Phase.Race&&phase!=Phase.Count||menu||garage||boardUp)return;Camera cam=Camera.main;if(cam==null)return;float K=RmDraw.K;
   for(int k=0;k<field.Count;k++){Ride r=field[k];if(!r.Marked||r.Runner<=0||r.Runner>=race.Who.Length)continue;Vector3 p=cam.WorldToScreenPoint(r.MarkAt);if(!(p.z>4f)||p.z>60f||!RmMath.Ok(p)||p.x<0f||p.x>Screen.width||p.y<0f||p.y>Screen.height)continue;
    int place=phase==Phase.Race?race.Who[r.Runner].Place:0;if(r.MarkFor!=place){r.MarkFor=place;r.MarkText=place>0?RmDraw.Place(place)+"  "+r.Name:r.Name;}
    Color c=Color.Lerp(r.MarkC,Color.white,.35f);c.a=Mathf.Clamp01((60f-p.z)/18f)*.95f;RmDraw.Text(new Rect(p.x-120f*K,Screen.height-p.y-11f*K,240f*K,22f*K),r.MarkText,16f,c,TextAnchor.MiddleCenter);}}

  // ---- the settings ----
  partial void OnMenu_Bike(){if(menuUi.Pages.Count<4)return;RmPage s=menuUi.Pages[3];s.Items.Add(RmItem.Flag("Markers over racers",()=>MarksOn,v=>{MarksOn=v;Career.Set("bike.markers",v?1:0);CareerDirty=true;},"A small arrow over everybody in the race: gold leads, green is your crew, blue is police on a chase. Names show when they are near."));
   s.Items.Add(RmItem.Pick("Nitro colour",RmBikes.FireNames,()=>me==null?0:RmBikes.FireOf(me.B),SetFire,"The fire out of the exhaust while the nitro of this car burns. The garage has a slider for every shade in between."));}
  void SetFire(int i){if(me==null)return;RmBuild b=Shop.For(me.Info.name);RmBikes.SetFire(b,i);Shop.Keep(b);SaveShop();if(me.B==null)me.B=b;else{me.B.Flame=b.Flame;me.B.FlameHue=b.FlameHue;}}
  partial void OnDraw_Bike(RenderManager.CameraInfo info){if(!bikeOff)try{BikeSeated(info);}catch(Exception ex){BikeOops("seats",ex);}try{MarkDraw(info);}catch(Exception ex){BikeOops("markers",ex);}}
  partial void OnGui_Bike(){try{MarkWords();}catch(Exception ex){BikeOops("names",ex);}}
 }
}
