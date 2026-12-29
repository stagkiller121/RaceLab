using System;
using System.Collections.Generic;
using ColossalFramework.UI;
using UnityEngine;
namespace CitiesStreetRacing {
 // v35: the other players of a shared city (MpShow.cs), as racer mode sees them: their cars in the streets, their names over them, on the
 // street map and the city map, and the list of who is here. The host sees all that from above the city too.
 public sealed partial class RacerMode {
  // How one of their cars is shown: a car like the others, but nobody here drives it.
  sealed class Mate {internal Ride R;internal MpCard Of;internal bool Own;} // Own: it is the model they really drive (else the nearest this computer has)
  int mateErrors;void MateBad(string what,Exception ex){if(mateErrors++<8)Debug.LogWarning("[RaceLab] The other players ("+what+"): "+ex);}
  static bool Solid(MpMate m){return m.Seen&&m.Pose.Now.Do!=MpDoing.Garage;} // (somebody in their garage isn't in anybody's way)
  static Ride Of_(MpMate m){Mate b=m.Body as Mate;return b!=null?b.R:null;}

  // ---- what we say of ourselves ----
  // false: no car of ours is in the streets
  internal static bool MyState(out MpState s){s=new MpState{Q=new Quaternion(0f,0f,0f,1f),Do=MpDoing.City};RacerMode m=Me;if(m==null||!Out||m.me==null||m.city==null||!m.me.C.Sane)return false;
   RmCar c=m.me.C;RmInput i=m.me.In;Quaternion q;s.P=m.Stands(m.me,out q);s.Q=q;s.V=m.garage?Vector3.zero:c.V;s.Steer=c.SteerNow;s.Damage=c.Damage;s.Lean=c.LeanBody;int f=MpState.Car;if(Brakes(m.me))f|=MpState.Brake;if(c.Grounded)f|=MpState.Ground;if(c.Boost>0f)f|=MpState.Nitro;if(i.Hand)f|=MpState.Hand;if(c.Drifting)f|=MpState.Drift;if(c.Reverse)f|=MpState.Back;if(i.Throttle>.1f)f|=MpState.Gas;s.Flags=(byte)f;
   s.Do=!On?MpDoing.Chase:m.garage?MpDoing.Garage:m.me.Law.Chased?MpDoing.Chase:m.phase==Phase.Race||m.phase==Phase.Count?MpDoing.Race:m.menu?MpDoing.Menu:MpDoing.Drive;return true;}
  internal static MpCard MyCard(){RacerMode m=Me;if(m==null||m.me==null||m.me.Info==null||!Out)return null;Ride r=m.me;CarFacts f=CarBook.Of(r.Info);Color32 p=r.Paint;MpCard c=new MpCard{Car=r.Info.name,Size=SizeOf(r.Info),Paint=p,Rating=RmTune.Rating(r.C.S),Bike=r.C.S.Bike,Class=f!=null?f.Class:-1,Kind=f!=null?(int)f.Kind:-1};if(r.B!=null)c.Look=RmStyles.Pack(r.B);if(c.Look.Length>MpCard.LookMost)c.Look="";return c;}
  // A guest is put behind the wheel. null: they are; else why not (yet)
  internal static string ServerIn(){if(Me==null)return "The city isn't ready yet.";if(On)return null;string why=Why();if(why!=null)return why;refused=null;Me.Enter();return On?null:refused??"Racer mode couldn't start.";}
  // Everybody comes in where the host's camera was: each a little further along, not one inside the other.
  static Vector3 ServerSpot(Vector3 at){int n=Mp.On?MpShow.MyId:0;if(n<=0)return at;float a=n*2.4f,r=22f*Mathf.Sqrt(n);return at+new Vector3(Mathf.Cos(a)*r,0f,Mathf.Sin(a)*r);}
  // The menu is open and the world goes on: the car stops by itself.
  RmInput Hold(){RmInput i=new RmInput();if(me.C.Speed>3f&&!me.C.Reverse)i.Brake=.7f;else i.Hand=true;return i;}
  static float leaveAsked=-99f;
  // (true: a guest, for whom there is no city to go back to)
  static bool OnServer{get{return Mp.Guest&&Mp.Racing;}}
  void LeaveServer(){float now=Time.realtimeSinceStartup;if(now-leaveAsked>6f){leaveAsked=now;MpShow.Say("PRESS IT AGAIN TO LEAVE THE SERVER",5f);return;}leaveAsked=-99f;MpShow.Leave();}

  // ---- their cars ----
  internal static void MateGone(MpMate m){Mate b=m.Body as Mate;m.Body=null;if(b==null||b.R==null||Me==null)return;try{Me.Free(b.R);}catch(Exception ex){Me.MateBad("a car that left",ex);}}
  static VehicleInfo Nearest(MpCard c){VehicleInfo best=null;float least=1e9f;foreach(VehicleInfo v in Cars()){if(v==null||v.m_generatedInfo==null)continue;Vector3 d=v.m_generatedInfo.m_size-c.Size;float e=d.sqrMagnitude+(CarBook.LooksBike(v)!=c.Bike?100f:0f);if(e<least){least=e;best=v;}}return best;}
  Ride MateCar(MpMate m){Mate b=m.Body as Mate;if(b!=null&&ReferenceEquals(b.Of,m.Card))return b.R;MateGone(m);MpCard c=m.Card;VehicleInfo v=PrefabCollection<VehicleInfo>.FindLoaded(c.Car);bool own=v!=null&&v.m_generatedInfo!=null&&(v.m_vehicleType&VehicleInfo.VehicleType.Car)!=0;if(!own)v=Nearest(c);b=new Mate{Of=c,Own=own};m.Body=b;if(v==null)return null;
   RmBuild l=new RmBuild();if(own&&c.Look.Length>0)try{RmStyles.Put(c.Look,l);}catch(Exception ex){MateBad("how "+c.Name+"'s car looks",ex);l=new RmBuild();}
   Ride r=new Ride{Info=v,Paint=c.Paint,Name=c.Name,Tag="player",Slot=slots++%2000,B=l};r.C=new RmCar(SpecOf(v,false,l),m.Pose.P,0f);try{r.Body=Crumple.OwnNew(v);}catch(Exception){}b.R=r;return r;}
  bool matesOut;
  // Every picture, before everything else of the mode; in the city as in racer mode.
  void MatesFrame(float dt){List<MpMate> all=MpShow.Mates;for(int k=0;k<all.Count;k++){MpMate m=all[k];if(!m.Seen)continue;try{Ride r=MateCar(m);if(r==null)continue;Moves(r,m,dt);if(On&&city!=null&&!(menu||garage))After(r,dt);}catch(Exception ex){MateBad(m.Name,ex);}}
   // (the city's own traffic brakes for them and drives round them, also while the host looks on from above)
   if(!Out){int n=0;foreach(MpMate m in all)if(Solid(m)&&Of_(m)!=null)n++;if(n>0||matesOut){RmHooks.Seen[] s=new RmHooks.Seen[n];MatesSeen(s,0);RmHooks.Racers=s;matesOut=n>0;}}}
  static void Moves(Ride r,MpMate m,float dt){RmCar c=r.C;MpPose p=m.Pose;MpState s=p.Now;Vector3 f=p.Q*Vector3.forward,u=p.Q*Vector3.up;float yaw=f.x*f.x+f.z*f.z>1e-4f?Mathf.Atan2(f.x,f.z):c.Yaw;if(dt>1e-4f)c.YawRate=Mathf.Clamp(RmMath.Wrap(yaw-c.Yaw)/dt,-3f,3f);
   c.P=p.P;c.V=p.V;c.Yaw=yaw;c.Up=u.y>.35f?u:Vector3.up;c.Pitch=c.Roll=c.AirPitch=c.AirRoll=c.Bank=0f;c.Grounded=s.Is(MpState.Ground);c.Drifting=s.Is(MpState.Drift);c.Reverse=s.Is(MpState.Back);c.Boost=s.Is(MpState.Nitro)?1f:0f;c.Damage=s.Damage;c.SteerNow=s.Steer;c.LeanBody=s.Lean;
   float go=Vector3.Dot(c.V,f);c.Wheel=Mathf.Repeat(c.Wheel+go*dt,100000f);c.DriftAngle=c.Drifting&&c.Speed>3f?RmMath.Wrap(Mathf.Atan2(c.V.x,c.V.z)-yaw):0f;c.Rpm=Mathf.Clamp(.2f+Mathf.Repeat(c.Speed,14f)/14f*.7f,.2f,1f);
   r.In=new RmInput{Throttle=s.Is(MpState.Gas)?1f:0f,Brake=s.Is(MpState.Brake)&&!s.Is(MpState.Hand)?1f:0f,Hand=s.Is(MpState.Hand)};if(c.Reverse)r.In=new RmInput{Brake=0f,Throttle=s.Is(MpState.Brake)?1f:0f,Hand=r.In.Hand};r.Drawn=p.P;r.Turned=p.Q;}
  static int MatesSeen(RmHooks.Seen[] into,int at){foreach(MpMate m in MpShow.Mates){Ride r=Solid(m)?Of_(m):null;if(r==null||at>=into.Length)continue;RmCar c=r.C;into[at++]=new RmHooks.Seen{P=c.P,V=c.V,F=c.Forward,W=c.YawRate,Half=c.S.Size.x*.5f,Long=c.S.Size.z*.5f};}return at;}
  static int MatesOut{get{int n=0;if(Mp.On)foreach(MpMate m in MpShow.Mates)if(Solid(m)&&Of_(m)!=null)n++;return n;}}
  // The other drivers see them as they see any car.
  void MateBlocks(){if(!Mp.On)return;foreach(MpMate m in MpShow.Mates){Ride r=Solid(m)?Of_(m):null;if(r!=null)blocks.Add(new RmDriver.Block{Id=-(m.Id+1)-900000,P=r.C.P,V=r.C.V,F=r.C.Forward,Half=r.C.S.Size.x*.5f,Long=r.C.S.Size.z*.5f,Stop=r.In.Brake>0f});}}
  // Car against car, each computer for its own: ours is pushed by theirs as if both were here; what theirs gets out of it is worked out there.
  void MateBump(){if(!Mp.On)return;foreach(MpMate m in MpShow.Mates){Ride r=Solid(m)?Of_(m):null;if(r==null)continue;RmCar q=r.C;for(int k=0;k<rides.Count;k++){RmCar p=rides[k].C;Vector3 d=p.P-q.P;if(d.x*d.x+d.z*d.z>64f||Math.Abs(d.y)>1.6f)continue;RmContact c;if(!p.Box.Box(q.Box,out c))continue;
      Vector3 n=new Vector3(c.N.x,0f,c.N.y);float share=MpHit.Share(p.S.Mass,q.S.Mass);p.P+=n*Mathf.Min(c.Depth*share,.06f); /* (two who came in at the same place slide apart, they don't fly) */Vector3 kick=MpHit.Kick(p.V,q.V,n,p.S.Mass,q.S.Mass);if(kick.sqrMagnitude<1e-6f)continue;p.V+=kick;Vector2 a=c.At-RmMath.Flat(p.P);p.YawRate=Mathf.Clamp(p.YawRate+(a.y*n.x-a.x*n.z)*Vector3.Dot(kick,n)/9f,-2.6f,2.6f);
      float hard=Vector3.Dot(kick,n);if(hard>1.2f)p.Hits.Add(new RmHit{At=new Vector3(c.At.x,p.P.y+.5f,c.At.y),N=n,Speed=hard,Kind=0});}}}
  internal static void DrawMates(RenderManager.CameraInfo info){if(Mp.On&&Me!=null&&MpShow.Mates.Count>0)Me.MatesDraw(info);}
  void MatesDraw(RenderManager.CameraInfo info){if(info==null||info.m_camera==null)return;if(!Out)dark=1f-FxShaders.Day;foreach(MpMate m in MpShow.Mates){Ride r=m.Seen?Of_(m):null;if(r==null||(m.Pose.P-info.m_position).sqrMagnitude>3000f*3000f)continue;
    try{DrawCar(info,r,m.Pose.P,m.Pose.Q);}catch(Exception ex){MateBad("drawing "+m.Name,ex);}if(litErrors<4)try{Lamps(info,r,m.Pose.P,m.Pose.Q);}catch(Exception ex){if(litErrors++<4)MateBad("the lights of "+m.Name,ex);}}}

  // ---- on the maps ----
  public const string PlayerKind="Player";
  partial void OnMap_Mates(){if(!Mp.On||map==null)return;foreach(MpMate m in MpShow.Mates){if(!m.Seen)continue;Color c=MpWords.Tone(m.Id);map.Named=m.Name;map.Kind=PlayerKind;map.Dot(m.Pose.P,5.5f,c,true);}}
  // They drive on while the city map is open: their marks with them.
  void MapMates(){if(!Mp.On||cityMap==null)return;foreach(RmPlace p in cityMap.Places)if(p.Live)foreach(MpMate m in MpShow.Mates)if(m.Seen&&m.Name==p.Name){p.At=m.Pose.P;p.Line=MpWords.Does(m.Doing)+". "+CarOf(m);}foreach(RmPlace p in cityMap.Places)if(p.Shape==1&&me!=null){p.At=me.C.P;p.Deg=me.C.Yaw*Mathf.Rad2Deg;}}
  static string CarOf(MpMate m){if(!m.Has)return "No RaceLab";Mate b=m.Body as Mate;string n=b!=null&&b.R!=null&&b.Own?GarageWindow.Nice(b.R.Info):Tidy(m.Card.Car);return n;}
  static string Tidy(string s){int d=s.IndexOf('.');if(d>0&&d<12)s=s.Substring(d+1);if(s.EndsWith("_Data",StringComparison.Ordinal))s=s.Substring(0,s.Length-5);return s.Length>34?s.Substring(0,34):s;}
  static string RatedOf(MpMate m){if(!m.Has)return "";MpCard c=m.Card;return (c.Class>=0&&c.Class<CarBook.Classes.Length?"Class "+CarBook.Classes[c.Class]+"  ":"")+c.Rating;}

  // ---- on the screen ----
  bool listUp;static bool cityListShut;
  partial void OnKeys_Mates(ushort press,ref RmInput i){if(Mp.On&&Input.GetKeyDown(KeyCode.Tab))listUp=!listUp;}
  partial void OnGui_Mates(){if(!Mp.On)return;Tags(HudMode<2?700f:0f);if(HudMode==0&&map!=null&&dash.MapAt.width>10f)MapNames(dash.MapAt);if(listUp)ListPaint(new Vector2(RmDraw.W*.5f,RmDraw.H*.2f),.5f);}
  // A name over each car, smaller the further away it is, never two over one another.
  readonly List<Rect> tagAt=new List<Rect>();
  void Tags(float far){Camera cam=Camera.main;if(cam==null||far<=0f)return;tagAt.Clear();float K=RmDraw.K;Vector3 eye=cam.transform.position;foreach(MpMate m in MpShow.Mates){if(!m.Seen)continue;Ride r=Of_(m);Vector3 top=m.Pose.P+Vector3.up*((r!=null?r.C.S.Size.y:1.5f)+.9f);Vector3 s=cam.WorldToScreenPoint(top);if(!(s.z>1f)||s.z>far||!RmMath.Ok(s))continue;
    float near=1f-Mathf.Clamp01(s.z/far),size=Mathf.Lerp(12f,18f,near*near),a=Mathf.Clamp01(near*4f)*(m.Pose.Old>.8f?.45f:1f);Color tone=MpWords.Tone(m.Id);tone.a=a;string sub=On&&s.z>60f?RmHudMath.Far(s.z):m.Doing==MpDoing.Drive?"":MpWords.Does(m.Doing);
    float w=Mathf.Max(RmDraw.Wide(m.Name,size),RmDraw.Wide(sub,size*.72f))+22f*K,h=(sub.Length>0?size*2.15f:size*1.6f)*K;Rect q=new Rect(Mathf.Round(s.x-w*.5f),Mathf.Round(RmDraw.H-s.y-h-6f*K),w,h);for(int t=0;t<4;t++){bool hit=false;foreach(Rect o in tagAt)if(o.Overlaps(q)){q.y=o.y-h-3f*K;hit=true;}if(!hit)break;}if(q.xMax<0f||q.x>RmDraw.W||q.yMax<0f)continue;tagAt.Add(q);
    RmDraw.Fill(q,7f*K,new Color(.05f,.062f,.082f,.78f*a));RmDraw.Fill(new Rect(q.x+6f*K,q.yMax-3f*K,q.width-12f*K,2f*K),1f*K,tone);RmDraw.Plain(new Rect(q.x,q.y+1f*K,q.width,size*1.5f*K),m.Name,size,new Color(1f,1f,1f,a),TextAnchor.MiddleCenter);if(sub.Length>0)RmDraw.Plain(new Rect(q.x,q.y+size*1.28f*K,q.width,size*.85f*K),sub,size*.72f,tone,TextAnchor.MiddleCenter);}}
  // The names beside their marks on the street map in the corner.
  void MapNames(Rect r){float K=RmDraw.K;tagAt.Clear();foreach(MpMate m in MpShow.Mates){if(!m.Seen)continue;Vector2 at=MpHit.OnMap(map.To(m.Pose.P),RmMap.N,14f);Vector2 q=new Vector2(r.x+at.x/RmMap.N*r.width,r.yMax-at.y/RmMap.N*r.height);string n=m.Name.Length>12?m.Name.Substring(0,11)+".":m.Name;float w=RmDraw.Wide(n,13f)+8f*K,h=17f*K;Rect t=new Rect(Mathf.Round(Mathf.Clamp(q.x-w*.5f,2f,RmDraw.W-w)),Mathf.Round(q.y-h-7f*K),w,h);
    bool hit=false;foreach(Rect o in tagAt)hit|=o.Overlaps(t);if(hit){t.y=q.y+7f*K;foreach(Rect o in tagAt)if(o.Overlaps(t))t.y=o.yMax+1f;}tagAt.Add(t);RmDraw.Fill(t,5f*K,new Color(.03f,.04f,.06f,.72f));RmDraw.Plain(t,n,13f,MpWords.Tone(m.Id),TextAnchor.MiddleCenter);}}
  // Who is here. at: the middle of its upper edge (mid .5), or its right corner (mid 1)
  Rect ListPaint(Vector2 at,float mid){float K=RmDraw.K,w=700f*K,row=34f*K,head=46f*K;List<MpMate> all=MpShow.Mates;int n=Math.Min(all.Count,15);Rect r=new Rect(Mathf.Round(at.x-w*mid),Mathf.Round(at.y),w,head+row*(n+1)+12f*K);RmDraw.Plate(r,HudGold);RmDraw.Icon(new Rect(r.x+18f*K,r.y+11f*K,24f*K,24f*K),Ic.People,HudGold);RmDraw.Plain(new Rect(r.x+52f*K,r.y,w,head),all.Count==0?"Only you are here":"Players in this city: "+(all.Count+1),19f,Color.white);
   RmDraw.Plain(new Rect(r.x,r.y,w-18f*K,head),Mp.Racing?"Racing server":"Everybody builds",14f,HudFade,TextAnchor.MiddleRight);float y=r.y+head;string own="";MpDoing d=MpDoing.City;MpState s;if(MyState(out s))d=s.Do;if(me!=null&&Out){CarFacts f=CarBook.Of(me.Info);own=(f!=null&&f.Class>=0&&f.Class<CarBook.Classes.Length?"Class "+CarBook.Classes[f.Class]+"  ":"")+RmTune.Rating(me.C.S);}
   Row_(r,ref y,row,MpShow.MyName.Length>0?MpShow.MyName:"You",Color.white,own,MpWords.Does(d),"you","");for(int k=0;k<n;k++){MpMate m=all[k];string far=m.Seen&&me!=null&&Out?RmHudMath.Far((m.Pose.P-me.C.P).magnitude):"";Row_(r,ref y,row,m.Name+(m.Id==0?"  (host)":""),MpWords.Tone(m.Id),RatedOf(m),m.Has?m.Track.Silent(MpShow.Clock_)>4.0&&m.Track.Count>0?"No signal":MpWords.Does(m.Doing):m.Id==0?"Looking at the city":"No RaceLab yet",far,MpWords.Ping(m.Ping));}return r;}
  static void Row_(Rect r,ref float y,float h,string name,Color tone,string rated,string does,string far,string ping){float K=RmDraw.K,x=r.x+20f*K;RmDraw.Fill(new Rect(x,y+h*.5f-5f*K,10f*K,10f*K),5f*K,tone);RmDraw.Clip(new Rect(x+20f*K,y,200f*K,h));RmDraw.Plain(new Rect(x+20f*K,y,240f*K,h),name,16f,Color.white);RmDraw.Whole();RmDraw.Plain(new Rect(x+226f*K,y,112f*K,h),rated,14f,HudGold);RmDraw.Plain(new Rect(x+340f*K,y,180f*K,h),does,14f,HudPlain);RmDraw.Plain(new Rect(r.xMax-160f*K,y,80f*K,h),far,14f,HudPlain,TextAnchor.MiddleRight);RmDraw.Plain(new Rect(r.xMax-90f*K,y,72f*K,h),ping,13f,HudFade,TextAnchor.MiddleRight);y+=h;}
  // What everybody has to know, at the top: in both views. (from OnGUI, each repaint)
  static void Told_(){float now=Time.realtimeSinceStartup;string t=null;Color c=HudGold;if(Mp.On&&MpShow.Joining){t=(MpShow.Joiner.Length>0?MpShow.Joiner.ToUpperInvariant():"SOMEBODY")+" IS JOINING: THE CITY WAITS UNTIL THEY ARE IN";c=new Color(.5f,.85f,1f);}else if(now<MpShow.SayTill)t=MpShow.Say_;else if(Mp.On&&Mp.Racing&&MpShow.Standing){t="THE CITY GOES ON IN A MOMENT";c=new Color(.5f,.85f,1f);}if(string.IsNullOrEmpty(t))return;
   float K=RmDraw.K,w=RmDraw.Wide(t,19f)+84f*K;Rect r=new Rect(Mathf.Round((RmDraw.W-w)*.5f),Mathf.Round(RmDraw.H*(On?.07f:.15f)),w,46f*K);RmDraw.Plate(r,c);RmDraw.Icon(new Rect(r.x+18f*K,r.y+11f*K,24f*K,24f*K),Ic.People,c);RmDraw.Plain(new Rect(r.x+54f*K,r.y,w,r.height),t,19f,Color.white);}
  // The host above the city: names over the cars, and the list at the side (a click shuts it to one line).
  Rect cityPlate;
  void MatesCity(){if(Mp.On&&UIView.library!=null&&!UIView.HasModalInput()){Event e=Event.current;if(e.type==EventType.MouseDown&&e.button==0&&cityPlate.Contains(e.mousePosition)){cityListShut=!cityListShut;e.Use();return;}if(e.type!=EventType.Repaint)return;Tags(2600f);float K=RmDraw.K;if(!cityListShut)cityPlate=ListPaint(new Vector2(RmDraw.W-14f*K,RmDraw.H*.2f),1f);
     else{cityPlate=new Rect(RmDraw.W-190f*K,RmDraw.H*.2f,176f*K,40f*K);RmDraw.Plate(cityPlate,HudGold);RmDraw.Icon(new Rect(cityPlate.x+16f*K,cityPlate.y+9f*K,22f*K,22f*K),Ic.People,HudGold);RmDraw.Plain(new Rect(cityPlate.x+48f*K,cityPlate.y,140f*K,40f*K),"Players: "+MpShow.Players,16f,Color.white);}}
   if(Event.current.type==EventType.Repaint)Told_();}
 }

 // (no engine in here: VerifyV35.cs)
 public static class MpHit {
  // How much of an overlap our own car gives way: all of the lighter one's part, and at least a bit.
  public static float Share(float mine,float theirs){return Mathf.Clamp(theirs/Mathf.Max(1f,mine+theirs),.25f,.85f);}
  // What a knock does to our own car. n: from theirs to ours
  public static Vector3 Kick(Vector3 v,Vector3 other,Vector3 n,float mine,float theirs){float vn=Vector3.Dot(v-other,n);if(vn>=0f||!RmMath.Ok(vn))return Vector3.zero;return n*Mathf.Min(-1.25f*vn*theirs/Mathf.Max(1f,mine+theirs),25f);}
  // A place on the round map; what lies past its rim is on the rim.
  public static Vector2 OnMap(Vector2 p,int n,float rim){Vector2 mid=Vector2.one*(n*.5f),d=p-mid;float l=d.magnitude,most=n*.5f-rim;return l>most&&l<1e7f?mid+d*(most/l):l<1e7f?p:mid;}
 }
}
