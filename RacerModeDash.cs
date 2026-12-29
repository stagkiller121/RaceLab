using System;
using System.Collections.Generic;
using UnityEngine;
namespace CitiesStreetRacing {
 // Racer mode's instruments (v20): what they show (RmHudView, filled in by RacerModeScreen.cs a few times a second) and
 // how it is drawn (RmHud). Only plain values come in and only RmDraw is called, so VerifyScreen.cs can look at it offline.
 public sealed class RmPop {public string T;public float From,Until;public Color C;public bool Big,Always;} // Always: even with the instruments off
 public sealed class RmHudView {
  public float T,Dt,Feel=1f;public int Mode;public bool Calm,Pad;                             // Mode: 0 everything, 1 only the most needed, 2 nothing; Calm: nothing jumps or blinks
  public RmCar Car;public bool Mph,Ready;public Color Hue=Color.white;public string Power="";       // Ready: the special move can be used
  public bool Race;public string Place="",Of="",Lap="",Checks="",Clock="",Extra="";public Color PlaceC=Color.white;public float Part; // Part: how much of the race is done; Extra: a line of whoever runs this race (time left, who is out next), set when it changes: under the lap and the checkpoints
  public int Rows,Own=-1;public readonly string[] Pos=new string[8],Name=new string[8],Gap=new string[8];public readonly Color[] RowC=new Color[8];public readonly int[] Known={-1,-1,-1,-1,-1,-1,-1,-1}; // Known: what each is known for (RmNeon.Icon)
 
  public bool Point;public float Deg;public string Far="";public Color PointC=Color.white;public bool Mark;public Vector2 MarkAt;public float MarkA;
  public bool Chased;public int Level;public string Units="";public float Losing,Held;public string Call="",Other="";
  public bool Wrong;public int Lamps=-1;public string Combo="";
  public Ic AskIcon;public string AskTitle="",AskLine="",AskKey="";public Color AskC=Color.white;
  public float Keys;public string[] KeyCaps,KeyDo;public string Hint="";public float HintA;
  public Texture Map;public bool MapOn;public float North;public bool Panel;                             // Panel: the results are on the screen
  public readonly List<RmPop> Pops=new List<RmPop>();
 }
 public sealed partial class RmHud {
  float needle=-135f,turn,turnAt;Rect safe;float S;
  static readonly Color Gold=new Color(1f,.83f,.28f),Dim=new Color(.7f,.75f,.82f),Good=new Color(.29f,.87f,.5f),Bad=new Color(.96f,.325f,.31f),Blue=new Color(.36f,.66f,1f),Pale=new Color(.55f,.92f,1f),None=new Color(0f,0f,0f,0f);
  static Color A(Color c,float a){c.a=a;return c;}
  public void Draw(RmHudView v){float W=RmDraw.W,H=RmDraw.H;S=RmDraw.K;safe=RmHudMath.Safe(W,H);bool art=RmNeon.On;if(art)Lively(v);
   if(v.Mode<2){Edges(v);if(v.Mark&&!v.Panel)Mark(v);
    if(v.Car!=null){if(art)NeonCluster(v);else Cluster(v);}if(v.Mode==0&&v.MapOn){if(art)NeonMap(v);else Map(v);}
    if(v.Race&&!v.Panel){if(art)NeonRace(v);else Race(v);}else if(v.Extra.Length>0&&!v.Panel)Extra(v,24f*S);float y=18f*S;if(v.Chased)y=art?NeonChase(v,y):Chase(v,y);else y=Calls(v,y);if(v.Point&&!v.Panel&&v.Lamps<0)Point(v,y);
    if(v.Lamps>=0)Lamps(v);if(v.Wrong){if(art)NeonWrong(v);else Wrong();}if(!v.Panel)Middle(v);}
   Pops(v);}

  // ---- the edge of the screen: speed, the special move, the police (a steady glow that breathes; it was a strobe) ----
  void Edges(RmHudView v){RmCar c=v.Car;if(c==null)return;
   if(!v.Calm){RacerMode.DarkEdge(c.Speed,v.Feel);float a=RmFeel.Streaks(c.Speed,c.Boost>0f||c.Slip>0f,v.Feel)*.16f;if(a>.01f){if((turnAt-=v.Dt)<=0f){turnAt=.05f;turn=Mathf.Repeat(turn+137f,360f);}float w=RmDraw.W,h=RmDraw.H,d=Mathf.Sqrt(w*w+h*h)*1.02f;RmDraw.Pic(new Rect((w-d)*.5f,(h-d)*.5f,d,d),RmPic.Streaks,new Color(.92f,.96f,1f,a),turn+.01f,new Vector2(w*.5f,h*.5f));}}
   if(c.PowerLeft>0f)RmDraw.Tint(A(v.Hue,.42f*Mathf.Clamp01(c.PowerLeft*3f)));else if(v.Chased)RmDraw.Tint(new Color(.13f,.3f,1f,v.Calm?.4f:.38f+.1f*Mathf.Sin(v.T*Mathf.PI)));}

  // ---- bottom right: revs, gear, speed; round it the special move, inside it the nitro and the slipstream ----
  void Cluster(RmHudView v){RmCar c=v.Car;float d=300f*S;Rect r=new Rect(safe.xMax-d-42f*S,safe.yMax-d-34f*S,d,d);Vector2 mid=r.center;
   needle=Mathf.Lerp(needle,RmHudMath.Needle(c.Rpm),1f-Mathf.Exp(-22f*Mathf.Clamp(v.Dt,0f,.2f)));if(!RmMath.Ok(needle))needle=-135f;
   RmDraw.Pic(r,RmPic.Dial,Color.white);
   float o=166f*S;RmDraw.Arc(mid,o,1f,new Color(.02f,.03f,.05f,.6f));Color hue=v.Ready||c.PowerLeft>0f?v.Hue:new Color(v.Hue.r*.6f,v.Hue.g*.6f,v.Hue.b*.6f);hue.a=1f;RmDraw.Arc(mid,o,c.Meter,hue);
   // nitro: a piece for each shot, the one in use running out
   int n=c.S.Shots;float ring=114f*S;if(n>0){float f=c.Full>0f?Mathf.Clamp01(c.Tank/c.Full):0f;RmDraw.Arc(mid,ring,1f,new Color(.25f,.31f,.4f,.55f));RmDraw.Arc(mid,ring,f,c.Boost>0f?new Color(.6f,.86f,1f):Blue);for(int k=1;k<n;k++)Cut(mid,ring,-135f+270f*k/n);}
   bool ready=c.DraftLeft>0f;float slip=c.Slip>0f?c.Slip/RmCar.SlipTime:ready?c.DraftLeft/4f:c.Draft;if(slip>.01f)RmDraw.Arc(mid,96f*S,slip,ready&&!v.Calm&&Mathf.Repeat(v.T*2f,1f)<.5f?Color.white:Pale);
   Foot(mid,157f,Ic.Star,hue);if(n>0)Foot(mid,107f,Ic.Bolt,c.Shots>0||c.Boost>0f?Blue:Dim);
   RmDraw.Pic(new Rect(mid.x-7f*S,mid.y-143f*S,14f*S,76f*S),RmPic.Needle,c.Rpm>.88f||c.ShiftCut>0f?new Color(1f,.33f,.24f):new Color(1f,.62f,.25f),needle==0f?.001f:needle,mid);
   RmDraw.Big(new Rect(mid.x-60f*S,mid.y-78f*S,120f*S,44f*S),c.Reverse?"R":RmHudMath.Num(c.Gear),38f,c.ShiftCut>0f?new Color(1f,.7f,.2f):c.ShiftNow?Good:Color.white,TextAnchor.MiddleCenter);Signs(mid,c);
   RmDraw.Big(new Rect(mid.x-80f*S,mid.y-36f*S,160f*S,74f*S),RmHudMath.Num(Mathf.RoundToInt(RmMath.Ok(c.Speed)?c.Speed*(v.Mph?2.23694f:3.6f):0f)),66f,Color.white,TextAnchor.MiddleCenter);
   RmDraw.Plain(new Rect(mid.x-60f*S,mid.y+38f*S,120f*S,22f*S),v.Mph?"MPH":"KM/H",16f,Dim,TextAnchor.MiddleCenter);
   RmDraw.Plain(new Rect(mid.x-95f*S,mid.y+100f*S,190f*S,26f*S),v.Power,18f,v.Ready||c.PowerLeft>0f?v.Hue:Dim,TextAnchor.MiddleCenter);
   if(c.Damage>.05f){float a=c.Damage>.85f&&!v.Calm?.75f+.25f*Mathf.Sin(v.T*4f):1f;RmDraw.Pic(new Rect(r.x-52f*S,r.yMax-84f*S,38f*S,76f*S),RmPic.Wreck,A(c.Damage<.5f?Color.Lerp(Good,Gold,c.Damage*2f):Color.Lerp(Gold,Bad,c.Damage*2f-1f),a));}}
  // a thin dark cut across a ring; a small mark at a ring's foot
  void Cut(Vector2 mid,float reach,float deg){RmDraw.Pic(new Rect(mid.x-2f*S,mid.y-reach,4f*S,13f*S),RmPic.Needle,new Color(.03f,.04f,.06f,1f),deg==0f?.001f:deg,mid);}
  void Foot(Vector2 mid,float r,Ic i,Color c){const float a=-146f*Mathf.Deg2Rad;float s=17f*S;RmDraw.Icon(new Rect(mid.x+r*S*Mathf.Sin(a)-s*.5f,mid.y-r*S*Mathf.Cos(a)-s*.5f,s,s),i,c);}

  // ---- bottom left: the streets ----
  internal Rect MapAt; /* where the street map is (v35: the names on it) */
  void Map(RmHudView v){float m=250f*S;Rect r=MapAt=new Rect(safe.x+34f*S,safe.yMax-m-34f*S,m,m);RmDraw.Image(r,v.Map,Color.white);float e=5f*S;RmDraw.Pic(new Rect(r.x-e,r.y-e,m+2f*e,m+2f*e),RmPic.Ring,Color.white);
   float a=v.North*Mathf.Deg2Rad;if(!RmMath.Ok(a))return;Vector2 at=r.center+new Vector2(Mathf.Sin(a),-Mathf.Cos(a))*(m*.5f-1f*S);float d=25f*S;Rect n=new Rect(at.x-d*.5f,at.y-d*.5f,d,d);RmDraw.Fill(n,d*.5f,new Color(.86f,.22f,.17f,1f));RmDraw.Plain(n,"N",15f,Color.white,TextAnchor.MiddleCenter);}

  // ---- the race: place, lap and checkpoints on the left, the clock and the standings on the right ----
  void Race(RmHudView v){float x=safe.x+36f*S,y=20f*S;
   if(v.Place.Length>0){RmDraw.Big(new Rect(x,y,220f*S,84f*S),v.Place,78f,v.PlaceC);float w=RmDraw.Wide(v.Place,78f,true);RmDraw.Text(new Rect(x+w+12f*S,y+38f*S,120f*S,36f*S),v.Of,27f,Dim);y+=92f*S;}else y+=6f*S;
   if(v.Mode==0){if(v.Lap.Length>0){RmDraw.Text(new Rect(x,y,300f*S,32f*S),v.Lap,26f,Color.white);y+=33f*S;}RmDraw.Text(new Rect(x,y,300f*S,30f*S),v.Checks,22f,Gold);RmDraw.Bar(new Rect(x,y+33f*S,190f*S,6f*S),v.Part,Gold);y+=46f*S;}
   if(v.Extra.Length>0)Extra(v,y);
   if(v.Mode!=0)return;const float wide=318f;float row=27f*S;Rect p=new Rect(safe.xMax-(wide+30f)*S,20f*S,wide*S,58f*S+(v.Rows>1?v.Rows*row+10f*S:0f));RmDraw.Plate(p,None);RmDraw.Icon(new Rect(p.x+16f*S,p.y+17f*S,24f*S,24f*S),Ic.Clock,Dim);RmDraw.Plain(new Rect(p.x+50f*S,p.y+4f*S,p.width-66f*S,50f*S),v.Clock,34f,Color.white,TextAnchor.MiddleRight);if(v.Rows<2)return;
   y=p.y+56f*S;for(int i=0;i<v.Rows&&i<8;i++,y+=row){if(i==v.Own)RmDraw.Fill(new Rect(p.x+6f*S,y+1f*S,p.width-12f*S,row-2f*S),6f*S,new Color(1f,.83f,.28f,.17f));RmDraw.Plain(new Rect(p.x+14f*S,y,26f*S,row),v.Pos[i],17f,i==v.Own?Gold:Dim,TextAnchor.MiddleCenter);RmDraw.Plain(new Rect(p.x+48f*S,y,160f*S,row),v.Name[i],18f,v.RowC[i]);RmDraw.Plain(new Rect(p.x+190f*S,y,p.width-206f*S,row),v.Gap[i],17f,v.RowC[i],TextAnchor.MiddleRight);}}

  void Extra(RmHudView v,float y){RmDraw.Text(new Rect(safe.x+36f*S,y,420f*S,30f*S),v.Extra,20f,Color.white);}

  // ---- top middle: the police, then the way to go ----
  float Chase(RmHudView v,float y){float w=430f*S,h=(v.Held>.05f||v.Losing>.02f?84f:52f)*S,x=safe.center.x-w*.5f;bool hold=v.Held>.05f;Color tone=hold?Bad:v.Losing>.02f?Good:Blue;RmDraw.Plate(new Rect(x,y,w,h),tone);
   RmDraw.Icon(new Rect(x+18f*S,y+13f*S,26f*S,26f*S),Ic.Siren,v.Calm||Mathf.Repeat(v.T,1f)<.5f?Blue:new Color(1f,.4f,.36f));for(int i=0;i<5;i++)RmDraw.Icon(new Rect(x+(56f+29f*i)*S,y+13f*S,26f*S,26f*S),Ic.Star,i<v.Level?Gold:new Color(.45f,.5f,.58f,.45f));
   RmDraw.Plain(new Rect(x+212f*S,y+8f*S,w-230f*S,36f*S),v.Units,19f,Color.white,TextAnchor.MiddleRight);
   if(h>60f*S){RmDraw.Plain(new Rect(x+18f*S,y+44f*S,190f*S,26f*S),hold?"STOPPED - DRIVE!":"LOSING THEM",17f,tone);RmDraw.Bar(new Rect(x+190f*S,y+52f*S,w-210f*S,11f*S),hold?v.Held:v.Losing,tone);}return y+h+8f*S;}
  // somebody has called them, or they are after another racer
  float Calls(RmHudView v,float y){string t=v.Call.Length>0?v.Call:v.Other;if(t.Length==0)return y;float w=RmDraw.Wide(t,19f)+74f*S,h=42f*S;Rect r=new Rect(safe.center.x-w*.5f,y,w,h);RmDraw.Plate(r,v.Call.Length>0?Gold:Blue);RmDraw.Icon(new Rect(r.x+17f*S,r.y+9f*S,24f*S,24f*S),Ic.Siren,v.Call.Length>0?Gold:Blue);RmDraw.Plain(new Rect(r.x+52f*S,r.y,w,h),t,19f,Color.white);return y+h+8f*S;}
  void Point(RmHudView v,float y){float d=70f*S;Vector2 at=new Vector2(safe.center.x,y+d*.5f+4f*S);RmDraw.Pointer(at,d,v.Deg,A(v.PointC,v.Mark?.45f:1f));RmDraw.Text(new Rect(at.x-100f*S,at.y+d*.5f+2f*S,200f*S,28f*S),v.Far,22f,Color.white,TextAnchor.MiddleCenter);}
  // over the checkpoint itself, while it is in the picture
  void Mark(RmHudView v){if(v.MarkA<=.02f||!RmMath.Ok(v.MarkAt.x+v.MarkAt.y))return;RmDraw.Pointer(v.MarkAt,40f*S,180f,A(v.PointC,v.MarkA));}

  // ---- the middle ----
  void Lamps(RmHudView v){float w=258f*S,h=82f*S;Vector2 at=new Vector2(safe.center.x,RmDraw.H*.17f);RmDraw.Fill(new Rect(at.x-w*.5f,at.y-h*.5f,w,h),h*.5f,RmDraw.Dark);for(int i=0;i<3;i++){bool on=v.Lamps>=4||i<v.Lamps;float d=92f*S;RmDraw.Pic(new Rect(at.x+(i-1)*76f*S-d*.5f,at.y-d*.5f,d,d),RmPic.Lamp,on?v.Lamps>=4?new Color(.3f,1f,.45f):new Color(1f,.22f,.16f):new Color(.3f,.33f,.38f,.4f));}}
  void Wrong(){float w=390f*S,h=76f*S;Rect r=new Rect(safe.center.x-w*.5f,RmDraw.H*.38f,w,h);RmDraw.Fill(r,12f*S,new Color(.72f,.1f,.09f,.93f));RmDraw.Icon(new Rect(r.x+22f*S,r.y+18f*S,40f*S,40f*S),Ic.Warn,Color.white);RmDraw.Plain(new Rect(r.x+80f*S,r.y+6f*S,w,38f*S),"WRONG WAY",31f,Color.white);RmDraw.Plain(new Rect(r.x+80f*S,r.y+43f*S,w,24f*S),"Turn round",18f,new Color(1f,.86f,.84f));}
  void Middle(RmHudView v){float mid=safe.center.x,H=RmDraw.H;RmCar c=v.Car;
   if(v.Combo.Length>0&&v.Mode==0)RmDraw.Big(new Rect(safe.x,H*.72f,safe.width,42f*S),v.Combo,32f,new Color(1f,.8f,.3f),TextAnchor.MiddleCenter);
   // the start: let go of the handbrake while the bar is in the green
   if(c!=null&&c.Burn>.05f){float w=270f*S;Rect r=new Rect(mid-w*.5f,H*.79f,w,14f*S);float x0=r.x+w*.25f/1.5f,x1=r.x+w*1.35f/1.5f;RmDraw.Fill(new Rect(r.x-6f*S,r.y-6f*S,w+12f*S,r.height+12f*S),12f*S,RmDraw.Dark);RmDraw.Fill(new Rect(x0,r.y-3f*S,x1-x0,r.height+6f*S),3f*S,new Color(.29f,.87f,.5f,.35f));RmDraw.Bar(r,c.Burn/1.5f,c.Burn>1.35f?Bad:c.Burn>.25f?Good:Color.white);RmDraw.Text(new Rect(mid-200f*S,r.yMax+8f*S,400f*S,24f*S),c.Burn>1.35f?"TOO MUCH":c.Burn>.25f?"LET GO OF THE HANDBRAKE":"HOLD...",17f,Color.white,TextAnchor.MiddleCenter);}
   if(v.AskTitle.Length>0&&RmNeon.On)NeonAsk(v);
   else if(v.AskTitle.Length>0){float w=Mathf.Max(470f*S,Mathf.Max(RmDraw.Wide(v.AskTitle,31f),RmDraw.Wide(v.AskLine,18f))+130f*S),h=122f*S;Rect r=new Rect(mid-w*.5f,H*.6f,w,h);RmDraw.Plate(r,v.AskC);RmDraw.Icon(new Rect(r.x+24f*S,r.y+20f*S,46f*S,46f*S),v.AskIcon,v.AskC);RmDraw.Plain(new Rect(r.x+90f*S,r.y+10f*S,w,42f*S),v.AskTitle,31f,Color.white);RmDraw.Plain(new Rect(r.x+90f*S,r.y+51f*S,w,26f*S),v.AskLine,18f,Dim);RmDraw.Plain(new Rect(r.x+90f*S,r.y+82f*S,w,28f*S),v.AskKey,20f,Good);}
   else if(v.HintA>.01f&&v.Hint.Length>0){float w=RmDraw.Wide(v.Hint,19f)+44f*S;Rect r=new Rect(mid-w*.5f,H*.665f,w,40f*S);RmDraw.Fill(r,20f*S,A(RmDraw.Dark,RmDraw.Dark.a*v.HintA));RmDraw.Plain(r,v.Hint,19f,new Color(1f,1f,1f,v.HintA),TextAnchor.MiddleCenter);}
   if(v.Keys>.01f&&v.Mode==0&&v.KeyCaps!=null&&v.KeyDo!=null)Keys(v);}
  // the controls, for the first seconds: each key on a cap with what it does, in as many rows as they need
  readonly float[] capW=new float[16],doW=new float[16];readonly int[] rowOf=new int[16];readonly float[] rowW=new float[6];
  void Keys(RmHudView v){int n=Math.Min(v.KeyCaps.Length,v.KeyDo.Length),rows=0;if(n>16)n=16;float most=Mathf.Max(300f*S,safe.width-2f*405f*S),x=0f,gap=22f*S,a=v.Keys;for(int i=0;i<n;i++){capW[i]=RmDraw.Wide(v.KeyCaps[i],15f)+16f*S;doW[i]=RmDraw.Wide(v.KeyDo[i],16f)+7f*S;float w=capW[i]+doW[i];if(x>0f&&x+gap+w>most&&rows<5){rowW[rows++]=x;x=0f;}x+=(x>0f?gap:0f)+w;rowOf[i]=rows;}rowW[rows++]=x;
   int row=-1;x=0f;float y=safe.yMax-22f*S-rows*33f*S;for(int i=0;i<n;i++){if(rowOf[i]!=row){row=rowOf[i];x=safe.center.x-rowW[row]*.5f;}float t=y+row*33f*S;Rect k=new Rect(x,t+2f*S,capW[i],26f*S);RmDraw.Fill(k,6f*S,new Color(.88f,.91f,.95f,.92f*a));RmDraw.Plain(k,v.KeyCaps[i],15f,new Color(.07f,.09f,.12f,a),TextAnchor.MiddleCenter);RmDraw.Text(new Rect(k.xMax+7f*S,t,doW[i],30f*S),v.KeyDo[i],16f,new Color(.95f,.97f,1f,a));x=k.xMax+doW[i]+gap;}}

  void Pops(RmHudView v){float y=RmDraw.H*.24f,W=RmDraw.W;for(int i=0;i<v.Pops.Count;i++){RmPop p=v.Pops[i];if(v.Mode==2&&!p.Always||v.Panel&&p.Big)continue;float left=p.Until-v.T,age=v.T-p.From;if(left<=0f)continue;float z=p.Big?92f:38f,a=Mathf.Clamp01(left*3f)*Mathf.Clamp01(age*12f),h=z*S*1.3f;Vector2 mid=new Vector2(W*.5f,y+h*.5f);RmDraw.Grow(mid,RmHudMath.Pop(age,left,v.Calm));if(p.Big&&RmNeon.On)Splash(p,mid,z,age,a,v.Calm);RmDraw.Big(new Rect(0f,y,W,h),p.T,z,A(p.C,a),TextAnchor.MiddleCenter);RmDraw.Level();y+=z*S*1.25f;}}
 }
}
