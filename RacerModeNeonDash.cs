using System;
using UnityEngine;
namespace CitiesStreetRacing {
 // v30: racer mode's instruments in metal and neon (the pictures: RacerModeNeon.cs). The same values as the plain ones in
 // RacerModeDash.cs, which stay for whoever switches this off; only RmDraw and RmNeon are called (VerifyV30.cs looks at it offline).
 public sealed partial class RmHud {
  float neon=-152.9f,jolt,hurtWas=-1f,raceT=9f,placeT=9f,chaseT=9f;bool raced=true,chased=true; // (what is going on when they are first shown is in its place already)
  string placeWas="";int placeWay,numWas;static readonly Color Ruby=new Color(1f,.24f,.16f),Azure=new Color(.22f,.5f,1f);
  const float BottleHigh=64f;
  // What moves by itself: a knock shakes the gauge, a place won or lost jumps, panels come in from the side.
  void Lively(RmHudView v){float dt=Mathf.Clamp(v.Dt,0f,.2f);if(v.Car!=null){float d=v.Car.Damage;if(!RmMath.Ok(d))d=0f;if(hurtWas>=0f&&d>hurtWas+.002f)jolt=Mathf.Min(1f,Mathf.Max(jolt,.35f+(d-hurtWas)*9f));hurtWas=d;}jolt=Mathf.MoveTowards(jolt,0f,dt*2.6f);
   if(v.Race&&!raced)raceT=0f;if(v.Chased&&!chased)chaseT=0f;raced=v.Race;chased=v.Chased;raceT=Mathf.Min(raceT+dt,99f);chaseT=Mathf.Min(chaseT+dt,99f);placeT+=dt;if(v.Place!=placeWas){int n=0;for(int i=0;i<v.Place.Length&&v.Place[i]>='0'&&v.Place[i]<='9';i++)n=n*10+v.Place[i]-'0';if(placeWas.Length>0&&v.Place.Length>0&&n!=numWas){placeT=0f;placeWay=n<numWas?1:-1;}numWas=n;placeWas=v.Place;}}
  Vector2 Jolted(RmHudView v){if(v.Calm||jolt<=.01f)return Vector2.zero;float a=jolt*jolt*11f*S;return new Vector2(Mathf.Sin(v.T*61f)*a,Mathf.Cos(v.T*47f)*a);}
  // Coming in: 1 outside, 0 there.
  static float Far_(float t,bool calm){if(calm)return 0f;float k=1f-Mathf.Clamp01(t/.45f);return k*k*k;}
  // A light that isn't quite right any more once the car is badly hurt.
  static float Flick(RmHudView v){float d=v.Car!=null?v.Car.Damage:0f;if(v.Calm||!(d>.65f))return 1f;float n=Mathf.Sin(v.T*23f)+Mathf.Sin(v.T*37.7f+1.3f)+Mathf.Sin(v.T*9.1f);return n<-1.5f?.35f:1f;}
  static Color Mul(Color c,float k){return new Color(c.r*k,c.g*k,c.b*k,c.a);}
  static Color Law(RmHudView v){return v.Calm?Azure:Color.Lerp(Azure,Ruby,Mathf.Clamp01(Mathf.Sin(v.T*Mathf.PI*2f)*3f+.5f));}

  void NeonCluster(RmHudView v){RmCar c=v.Car;float d=300f*S,rim=d*.5f;Vector2 mid=new Vector2(safe.xMax-42f*S-rim,safe.yMax-34f*S-rim)+Jolted(v);float dt=Mathf.Clamp(v.Dt,0f,.2f);neon=Mathf.Lerp(neon,RmNeon.Needle(c.Rpm),1f-Mathf.Exp(-22f*dt));if(!RmMath.Ok(neon))neon=-152.9f;
   bool red=c.Rpm>RmNeon.Red||c.ShiftCut>0f,power=c.PowerLeft>0f;float at=neon;if(red&&!v.Calm)at+=Mathf.Sin(v.T*83f)*1.3f;
   // round it: the special move fills up; it glows once it can be used
   Color hue=v.Hue;hue.a=1f;RmNeon.Tube(mid,rim*1.115f,1f,A(hue,.13f));float ready=v.Ready&&!v.Calm?.82f+.18f*Mathf.Sin(v.T*5f):1f;RmNeon.Tube(mid,rim*1.115f,c.Meter,v.Ready||power?A(hue,ready):A(Mul(hue,.62f),1f));
   // the nitro: a bottle for each shot, the one in use runs out
   int n=Math.Min(c.S.Shots,8);if(n>0){float left=c.Full>0f?Mathf.Clamp01(c.Tank/c.Full)*n:0f,step=n>5?8.6f:10f;for(int i=0;i<n;i++){float f=Mathf.Clamp01(left-i);bool burns=c.Boost>0f&&f>0f&&left-i<=1f;float shake=burns&&!v.Calm?Mathf.Sin(v.T*70f)*.7f:0f;RmNeon.Bottle(mid,rim*1.115f+5f*S,BottleHigh*(burns?1.1f:1f)*S,-61f+step*i+shake,f,Color.white);}}
   RmNeon.Put(RmPiece.Dial,new Rect(mid.x-rim*1.005f,mid.y-rim*1.005f,d*1.005f,d*1.005f),Color.white);
   Color light=power?hue:red?Ruby:RmNeon.Tone;float flick=Flick(v);RmNeon.Tube(mid,rim,1f,A(light,.2f*flick));RmNeon.Tube(mid,rim,(at-RmNeon.TubeFrom)/RmNeon.TubeAll,A(light,flick));
   bool draft=c.DraftLeft>0f;float slip=c.Slip>0f?c.Slip/RmCar.SlipTime:draft?c.DraftLeft/4f:c.Draft;if(slip>.01f)RmDraw.Arc(mid,70f*S,slip,draft&&!v.Calm&&Mathf.Repeat(v.T*2f,1f)<.5f?Color.white:Pale);
   RmDraw.Plain(new Rect(mid.x-80f*S,mid.y-54f*S,160f*S,22f*S),v.Power,14f,v.Ready||power?hue:Dim,TextAnchor.MiddleCenter);
   float h=140f*S,w=h*78f/288f;RmNeon.Put(RmPiece.Needle,new Rect(mid.x-w*.5f,mid.y-h*.8698f,w,h),RmNeon.All,Color.white,at==0f?.001f:at,mid);
   RmDraw.Big(new Rect(mid.x-80f*S,mid.y+20f*S,160f*S,56f*S),RmHudMath.Num(Mathf.RoundToInt(RmMath.Ok(c.Speed)?c.Speed*(v.Mph?2.23694f:3.6f):0f)),54f,Color.white,TextAnchor.MiddleCenter);
   RmDraw.Big(new Rect(mid.x-40f*S,mid.y+74f*S,80f*S,18f*S),v.Mph?"MPH":"KM/H",14f,Color.Lerp(RmNeon.Tone,Color.white,.25f),TextAnchor.MiddleCenter);
   RmDraw.Big(new Rect(mid.x-40f*S,mid.y+92f*S,80f*S,38f*S),c.Reverse?"R":RmHudMath.Num(c.Gear),34f,c.ShiftCut>0f?new Color(1f,.7f,.2f):c.ShiftNow?Good:Color.white,TextAnchor.MiddleCenter);Signs(mid,c);
   if(c.Damage>.05f){float a=c.Damage>.85f&&!v.Calm?.75f+.25f*Mathf.Sin(v.T*4f):1f;RmDraw.Pic(new Rect(safe.xMax-42f*S-d-50f*S,safe.yMax-34f*S-76f*S,36f*S,72f*S),RmPic.Wreck,A(c.Damage<.5f?Color.Lerp(Good,Gold,c.Damage*2f):Color.Lerp(Gold,Bad,c.Damage*2f-1f),a));}}

  // ---- the streets, in their frame; its light is the police's while they are after the player ----
  void NeonMap(RmHudView v){float m=232f*S,o=m*1122f/868f;Vector2 mid=new Vector2(safe.x+22f*S+o*.5f,safe.yMax-22f*S-o*.5f);MapAt=new Rect(mid.x-m*.5f,mid.y-m*.5f,m,m);RmDraw.Image(MapAt,v.Map,Color.white);Rect r=new Rect(mid.x-o*.5f,mid.y-o*.5f,o,o);RmNeon.Put(RmPiece.Ring,r,Color.white);RmNeon.Put(RmPiece.RingLight,r,A(v.Chased?Law(v):RmNeon.Tone,Flick(v)));
   float a=v.North*Mathf.Deg2Rad;if(!RmMath.Ok(a))return;Vector2 at=mid+new Vector2(Mathf.Sin(a),-Mathf.Cos(a))*(o*.5f*.94f);float d=25f*S;Rect n=new Rect(at.x-d*.5f,at.y-d*.5f,d,d);RmDraw.Fill(n,d*.5f,new Color(.86f,.22f,.17f,1f));RmDraw.Plain(n,"N",15f,Color.white,TextAnchor.MiddleCenter);}

  // ---- the race ----
  void NeonRace(RmHudView v){float x=safe.x+38f*S,y=24f*S,away=Far_(raceT,v.Calm)*380f*S;Color tone=RmNeon.Tone;
   if(v.Place.Length>0){float pw=RmDraw.Wide(v.Place,74f,true),ow=RmDraw.Wide(v.Of,24f,true);Rect r=new Rect(safe.x+64f*S-away,y+15f*S,Mathf.Max(190f*S,pw+ow+38f*S),84f*S);Color light=placeT<1.2f?placeWay>0?Good:Bad:tone;RmNeon.Slab(r,light);RmDraw.Grow(new Vector2(r.x+16f*S+pw*.5f,r.center.y),v.Calm?1f:1f+.4f*Mathf.Clamp01(1f-placeT*3.5f));RmDraw.Big(new Rect(r.x+16f*S,r.y,pw+4f,r.height),v.Place,74f,v.PlaceC);RmDraw.Level();RmDraw.Big(new Rect(r.x+pw+26f*S,r.y+36f*S,ow+4f,34f*S),v.Of,24f,Dim);y=RmNeon.Round(r).yMax+6f*S;}else y+=6f*S;
   if(v.Mode==0){if(v.Lap.Length>0){RmDraw.Big(new Rect(x,y,300f*S,30f*S),v.Lap,25f,Color.white);y+=32f*S;}RmDraw.Big(new Rect(x,y,360f*S,28f*S),v.Checks,20f,Gold);Cells(new Rect(x,y+32f*S,196f*S,10f*S),v.Part,Gold,14);y+=50f*S;}
   if(v.Extra.Length>0)Extra(v,y);
   if(v.Mode!=0)return;const float wide=318f;float row=27f*S;Rect k=new Rect(safe.xMax-(wide+2f)*S+away,28f*S,(wide-50f)*S,40f*S);RmNeon.Slab(k,tone);RmDraw.Icon(new Rect(k.x+18f*S,k.y+8f*S,24f*S,24f*S),Ic.Clock,Dim);RmDraw.Big(new Rect(k.x+50f*S,k.y,k.width-62f*S,k.height),v.Clock,32f,Color.white,TextAnchor.MiddleRight);if(v.Rows<2)return;
   Rect p=new Rect(safe.xMax-(wide+30f)*S+away,RmNeon.Round(k).yMax+4f*S,wide*S,v.Rows*row+12f*S);RmDraw.Fill(p,6f*S,RmDraw.Dark);RmDraw.Fill(new Rect(p.x,p.y+6f*S,3f*S,p.height-12f*S),1.5f*S,tone);y=p.y+6f*S;
   for(int i=0;i<v.Rows&&i<8;i++,y+=row){if(i==v.Own)RmDraw.Fill(new Rect(p.x+8f*S,y+1f*S,p.width-14f*S,row-2f*S),4f*S,new Color(tone.r,tone.g,tone.b,.2f));RmDraw.Big(new Rect(p.x+14f*S,y,26f*S,row),v.Pos[i],17f,i==v.Own?tone:Dim,TextAnchor.MiddleCenter);int e=v.Known[i];if(e>=0)RmNeon.Icon(new Rect(p.x+44f*S,y+2f*S,23f*S,23f*S),e,A(v.RowC[i],.85f));RmDraw.Plain(new Rect(p.x+74f*S,y,150f*S,row),v.Name[i],18f,v.RowC[i]);RmDraw.Plain(new Rect(p.x+200f*S,y,p.width-214f*S,row),v.Gap[i],17f,v.RowC[i],TextAnchor.MiddleRight);}}
  // A bar in leaning pieces.
  static void Cells(Rect r,float f,Color c,int n){f=RmMath.Ok(f)?Mathf.Clamp01(f):0f;float each=r.width/n;int on=Mathf.RoundToInt(f*n);if(f>0f&&on==0)on=1;RmDraw.Fill(r,2f,new Color(.3f,.34f,.42f,.45f));if(on>0)RmDraw.Fill(new Rect(r.x,r.y,each*on,r.height),2f,c);for(int i=1;i<n;i++)RmDraw.Box(new Rect(r.x+each*i-1f,r.y,2f,r.height),new Color(.03f,.04f,.05f,.9f));}

  // ---- the police, questions, the wrong way ----
  float NeonChase(RmHudView v,float y){bool hold=v.Held>.05f,more=hold||v.Losing>.02f;float w=430f*S,h=(more?72f:42f)*S;Color tone=hold?Bad:v.Losing>.02f?Good:Law(v);Rect r=new Rect(safe.center.x-w*.5f,y+RmNeon.Over*h/RmNeon.Under-6f*S-Far_(chaseT,v.Calm)*160f*S,w,h);RmNeon.Slab(r,tone);float t=r.y+5f*S;
   RmNeon.Icon(new Rect(r.x+18f*S,t,32f*S,32f*S),7,Law(v));for(int i=0;i<5;i++)RmDraw.Icon(new Rect(r.x+(62f+28f*i)*S,t+3f*S,25f*S,25f*S),Ic.Star,i<v.Level?Gold:new Color(.45f,.5f,.58f,.45f));RmDraw.Plain(new Rect(r.x+212f*S,t-2f*S,w-222f*S,36f*S),v.Units,19f,Color.white,TextAnchor.MiddleRight);
   if(more){RmDraw.Big(new Rect(r.x+10f*S,r.y+41f*S,190f*S,24f*S),hold?"STOPPED - DRIVE!":"LOSING THEM",17f,tone);Cells(new Rect(r.x+190f*S,r.y+48f*S,w-216f*S,11f*S),hold?v.Held:v.Losing,tone,16);}return RmNeon.Round(new Rect(r.x,y,w,h)).yMax+(RmNeon.Over*h/RmNeon.Under)+2f*S;}
  void NeonWrong(RmHudView v){float w=330f*S,h=70f*S;Rect r=new Rect(safe.center.x-w*.5f,RmDraw.H*.38f,w,h);float k=v.Calm?1f:.8f+.2f*Mathf.Sin(v.T*8f);RmNeon.Slab(r,Ruby,new Color(1f,.46f*k,.42f*k,1f));RmDraw.Icon(new Rect(r.x+14f*S,r.y+14f*S,42f*S,42f*S),Ic.Warn,Color.white);RmDraw.Big(new Rect(r.x+72f*S,r.y+4f*S,w,38f*S),"WRONG WAY",34f,Color.white);RmDraw.Plain(new Rect(r.x+72f*S,r.y+41f*S,w,24f*S),"Turn around",18f,new Color(1f,.86f,.84f));}
  void NeonAsk(RmHudView v){float w=Mathf.Max(440f*S,Mathf.Max(RmDraw.Wide(v.AskTitle,31f,true),RmDraw.Wide(v.AskLine,18f))+110f*S),h=112f*S;Rect r=new Rect(safe.center.x-w*.5f,RmDraw.H*.6f,w,h);RmNeon.Slab(r,v.AskC);RmDraw.Icon(new Rect(r.x+24f*S,r.y+14f*S,46f*S,46f*S),v.AskIcon,v.AskC);RmDraw.Big(new Rect(r.x+88f*S,r.y+5f*S,w,42f*S),v.AskTitle,31f,Color.white);RmDraw.Plain(new Rect(r.x+88f*S,r.y+46f*S,w,26f*S),v.AskLine,18f,Dim);RmDraw.Plain(new Rect(r.x+88f*S,r.y+76f*S,w,28f*S),v.AskKey,20f,Good);}
  // Paint behind the big words: it lands with them, then thins out so that the road can be seen.
  void Splash(RmPop p,Vector2 mid,float z,float age,float a,bool calm){float w=RmDraw.Wide(p.T,z,true);if(w>980f*S||p.T.Length==0)return;Rect r=RmNeon.Paint(mid,w,S);float thin=Mathf.Lerp(1f,.42f,Mathf.Clamp01((age-.55f)*1.6f)),land=calm?1f:Mathf.Clamp01(.55f+age*5f);float gx=r.width*(1f-land)*.5f,gy=r.height*(1f-land)*.5f;r=new Rect(r.x+gx,r.y+gy,r.width-2f*gx,r.height-2f*gy);bool own=RmNeon.Own(p.C);Color c=own?Color.white:p.C;c.a=a*thin;RmNeon.Put(own?RmPiece.Splash:RmPiece.SplashWhite,r,RmNeon.All,c,7f,mid);}
 }
}
