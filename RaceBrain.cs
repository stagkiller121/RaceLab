using System;using UnityEngine;
namespace CitiesStreetRacing {
 // The drivers' shared brain (v22): what a driver sees of the cars around it, how it weighs up the ways past them, how it
 // fights for a place, when it burns nitro and what it learns. Pure numbers in the road's own measure (metres along, metres
 // right of the middle) for racer mode (RmPilot, on Unity's thread). The race maker's drivers (RaceDriver) keep their own way of
 // weighing cars: Crash and Flip were tried there, and in 18 races every variant hit more traffic or retired more often. Everything belongs to one driver: nothing static that changes, nothing made anew while driving.
 public enum BrKind:byte {Traffic,Racer,Police,Fixed,Person}
 public struct BrThing {public float S,Lat,VS,VL,Half,Long,Mass,When,Turn;public BrKind Kind;public int Id;} // Id: 0 not known (seen as it is); When: seconds until it matters; Turn: how fast it is turning (rad/s, + to the right), as far as it has been watched
 // The road as the driver plans it: its own arrays, not copies. O the line, K its bend (+ right), KC the middle's bend, V how fast this driver takes it; O2, K2, V2 the line on the own side (null: none); Verge, G (what the ground leaves of the grip) may be null.
 public struct BrWay {public float[] S,Lo,Hi,O,K,KC,V,O2,K2,V2,Verge,G;public int N;}
 public struct BrCar {public float Trail,S,Lat,U,VL,YawRate,HalfW,HalfL,Mass,Grip,Brake,Accel,Top;public int Hint;public bool Tow;} // Grip, Brake: what the tyres hold today (wet, blown), m/s2; Tow: its slipstream is already saved up
 public struct BrAsk {public float Here,ShiftV,Gain,Aggro,Room,Shift,Place,Guard,GuardW,Nerve,Brakes,Look;public int Mode,Grudge,Backs,Steps;} // Guard: a place it would like to be (NaN: none), GuardW: what not being there costs
 public struct BrPlan {public int Mode,Policy;public float Place,Cap,Urgent,Hit;public bool Wall;} // Policy 0 as planned, 2 brake, 3 behind what is in the way, 4 brake, but not yet

 // How good a driver is, from one number 0..1 (the "How good they are" setting, the race maker's Skill).
 public struct BrLevel {public float React,Noise,Craft,Fuel,Learn,Cuts;
  public static BrLevel Of(float k){k=k<0f?0f:k>1f?1f:k;BrLevel l=new BrLevel();l.React=k<.5f?Mathf.Lerp(.30f,.18f,k*2f):Mathf.Lerp(.18f,.10f,k*2f-1f);l.Noise=Mathf.Lerp(1.2f,.15f,k);l.Craft=Mathf.Clamp01((k-.15f)/.7f);l.Fuel=Mathf.Clamp01((k-.1f)/.75f);l.Learn=Mathf.Lerp(.3f,1f,k);l.Cuts=Mathf.Clamp01((k-.25f)/.6f);return l;}}

 // What the eyes give the head: where each car was a moment ago, carried on at the speed it had then. A car that keeps going is
 // where it should be; one that brakes or swerves is noticed late. Far ones are judged a little wrong, each its own way.
 public sealed class BrEyes {
  const float Close=14f;public const int Slots=24,Keep=6;readonly int[] id=new int[Slots],n=new int[Slots],head=new int[Slots];readonly float[] first=new float[Slots],last=new float[Slots],ea=new float[Slots],eb=new float[Slots],T=new float[Slots*Keep],S=new float[Slots*Keep],L=new float[Slots*Keep],A=new float[Slots*Keep],B=new float[Slots*Keep];uint x;
  public BrEyes(int seed){x=(uint)seed*2654435761u|1u;}
  float Rnd(){x^=x<<13;x^=x>>17;x^=x<<5;return (x&0xffffff)/8388608f-1f;}
  public void Clear(){Array.Clear(n,0,Slots);Array.Clear(last,0,Slots);}
  public bool See(ref BrThing t,float now,float gap,float react,float noise){if(t.Id==0)return true;{float near=gap<0f?-gap:gap;if(near<Close)react*=near<Close*.4f?0f:(near/Close-.4f)/.6f;} /* (right beside him: no need to look) */
   int k=-1,old=0;for(int i=0;i<Slots;i++){if(id[i]==t.Id&&n[i]>0){k=i;break;}if(last[i]<last[old])old=i;}
   if(k>=0&&now-last[k]>1.3f){n[k]=0;first[k]=now;}
   if(k<0){k=old;id[k]=t.Id;n[k]=0;head[k]=0;first[k]=now;ea[k]=Rnd();eb[k]=Rnd();}
   last[k]=now;int at=k*Keep;if(n[k]==0||now-T[at+head[k]]>.04f){head[k]=(head[k]+1)%Keep;int h=at+head[k];T[h]=now;S[h]=t.S;L[h]=t.Lat;A[h]=t.VS;B[h]=t.VL;if(n[k]<Keep)n[k]++;}
   if(gap>9f&&now-first[k]<react&&now>react)return false; /* (just come into sight; what is right beside it, it sees at once) */
   int use=head[k];for(int q=0;q<n[k];q++){int i=(head[k]-q+Keep)%Keep;use=i;if(now-T[at+i]>=react-.02f)break;}
   use+=at;float age=now-T[use];t.S=S[use]+A[use]*age;t.Lat=L[use]+B[use]*age;t.VS=A[use];t.VL=B[use];
   // turning? its heading now against a quarter of a second before
   if(n[k]>2&&(t.VS*t.VS+t.VL*t.VL)>4f){int q=0;while(q<n[k]-1&&(at+(head[k]-q+Keep)%Keep)!=use)q++;int o=Math.Min(n[k]-1,q+2),i=at+(head[k]-o+Keep)%Keep;float dt=T[use]-T[i];if(dt>.08f&&dt<.8f){float a=Mathf.Atan2(B[use],A[use])-Mathf.Atan2(B[i],A[i]);if(a>Mathf.PI)a-=2f*Mathf.PI;else if(a<-Mathf.PI)a+=2f*Mathf.PI;t.Turn=Mathf.Clamp(a/dt,-2.5f,2.5f);}}
   float far=gap>8f?gap-8f:0f,f=gap>60f?1f:gap<0f?0f:gap/60f;t.S+=ea[k]*noise*far*.04f;t.Lat+=eb[k]*noise*.3f*f;t.VS+=eb[k]*noise*1.2f*f;return true;}
 }

 // What was learned: how a stretch went the last time (by its key: street, way round and 32 m of it), for one driver.
 public sealed class BrBook {
  public const int Size=512;readonly int[] key=new int[Size];readonly sbyte[] val=new sbyte[Size];public int Used;
  int Find(int k,bool make){if(k==0)k=1;int i=(int)((uint)k*2654435761u>>23)&(Size-1);for(int q=0;q<24;q++,i=(i+1)&(Size-1)){if(key[i]==k)return i;if(key[i]==0){if(!make||Used>Size*3/4)return -1;key[i]=k;Used++;return i;}}return -1;}
  public float Of(int k){int i=Find(k,false);return i<0?1f:1f+val[i]*.002f;} // .9 to 1.05
  public void Tell(int k,float d){int i=Find(k,true);if(i<0)return;val[i]=(sbyte)Mathf.Clamp(val[i]+Mathf.RoundToInt(d*500f),-50,25);}
  // After a bend: off (metres off the line at worst), hit, spare (share of the grip not used).
  public static float Lesson(float off,bool hit,float spare){return hit?-.04f:off>1.9f?-.03f:off>1.3f?-.012f:off<1f&&spare>0f?.01f:0f;}
 }

 // The next bend that asks for braking.
 public struct BrBend {public float Brake,Apex,V,Turn;public bool Any;}

 public enum BrMove:byte {None,Tow,Pass,Inside,Cross}

 public sealed class RaceBrain {
  public const int Most=10,Beside=6,Steps=15,Places=24;const float Tick=.22f,Lag=.65f,InsideW=1.7f,Trail=.6f,HoldT=1f,PullF=.7f;
  // what each thing costs in the weighing up (tried out in thousands of races through made-up towns)
  const float FollowC=6f,BrakeC=26f,FineC=12f,PlaceC=1.2f,OwnC=3f,StayC=1.6f,ModeC=1.5f,Sweep=.4f,SlowCost=.8f,HitCost=120f,NearC=2f,RiskC=.35f,Shy=4f;
  public readonly BrEyes Eyes;public BrBook Book=new BrBook();public BrLevel Level;public BrWay W;public BrCar Me;public BrAsk Ask;
  public readonly BrThing[] Near=new BrThing[Most],Side=new BrThing[Beside];public int Count,Sides;
  float follow;readonly float[] paid=new float[Most],nHalf=new float[Most],nLong=new float[Most],nVS=new float[Most],nHit=new float[Most],nWant=new float[Most],pS=new float[Most*Steps],pL=new float[Most*Steps],spot=new float[Places],held=new float[72];int worstAt,heldFrom,heldTo;float worst,now,reach,hz,lastHit;int keyId,keySide;readonly System.Random r;
  public RaceBrain(int seed,float skill){r=new System.Random(seed);Eyes=new BrEyes(seed);Level=BrLevel.Of(skill);}
  // ---- one decision: Begin, Add for every car about, Choose ----
  public float Begin(ref BrWay w,ref BrCar c,float time,float look){W=w;Me=c;now=time;Count=Sides=0;worst=0f;worstAt=0;hz=Mathf.Clamp(look+c.U*.03f,1.4f,3.2f);reach=(c.U+14f)*hz+12f;return reach;}
  public void Add(ref BrThing t){float ds=t.S-Me.S;if(ds<-18f||ds>reach)return;if(!Eyes.See(ref t,now,ds,Level.React,Level.Noise))return;ds=t.S-Me.S;bool racer=t.Kind==BrKind.Racer||t.Kind==BrKind.Police;
   if(racer){if(ds<9f&&Sides<Beside)Side[Sides++]=t;if(ds<-Me.HalfL*1.6f)return;}else if(ds<-10f)return;
   t.When=ds<0f?20f-ds:ds/Math.Max(4f,Me.U-t.VS);if(Count<Most){Near[Count++]=t;if(t.When>worst){worst=t.When;worstAt=Count-1;}}
   else if(t.When<worst){Near[worstAt]=t;worst=0f;for(int k=0;k<Most;k++)if(Near[k].When>worst){worst=Near[k].When;worstAt=k;}}}
  public float Get(float[] v,float s){int i=Piece(s);float t=(s-W.S[i])/Math.Max(.01f,W.S[i+1]-W.S[i]);t=t<0f?0f:t>1f?1f:t;return v[i]+(v[i+1]-v[i])*t;}
  int Piece(float s){int i=Me.Hint<0?0:Me.Hint>W.N-2?W.N-2:Me.Hint;while(i<W.N-2&&W.S[i+1]<=s)i++;while(i>0&&W.S[i]>s)i--;return i;}
  // Holding a place as far as it has to, then on along the line: how fast on the way there. late: how much harder it means to brake.
  float Held(int j){j-=heldFrom;return held[j<0?0:j>=held.Length?held.Length-1:j];}
  public float HeldAt(float s,float place){int j=Piece(s);if(j>=heldTo)return Get(W.V,s);return Held(j)*Mathf.Sqrt(Mathf.Clamp(1f-Get(W.KC,s)*place,.4f,1.15f));}
  public float HeldUntil{get{return W.S[Math.Min(W.N-1,heldTo)];}}
  public void Hold(float until,float late=1f){heldFrom=Me.Hint;int to=Mathf.Clamp(Piece(until),Me.Hint+1,Math.Min(W.N-1,Me.Hint+held.Length-1));heldTo=to;float g=Me.Grip*Ask.Nerve,b=2f*Me.Brake*Math.Min(.97f,Ask.Brakes*late),v=W.V[to];held[to-heldFrom]=v;
   for(int i=to-1;i>=heldFrom;i--){float so=W.G!=null?W.G[i]:1f,kk=Math.Abs(W.KC[i]),c=kk>1e-4f?g*so/kk:1e6f,ay=v*v*kk/(g*so),x=1f-ay*ay,m=v*v+b*so*Mathf.Sqrt(x<Trail?Trail:x)*(W.S[i+1]-W.S[i]);v=Mathf.Sqrt(Math.Min(m,c));held[i-heldFrom]=v;}}

  // ---- weighing up (shared with RaceDriver.Rollout) ----
  // What a hit costs by how fast and how heavy: a tap at 4 m/s a tenth of one at 14, a head-on three times that. overlap: how much of the side is in it (a glancing blow is worth less).
  public static float Crash(float dv,float overlap,float mine,float theirs){if(mine<500f)return dv<2f?.5f:Math.Min(3f,1f+dv/12f); /* (on two wheels every touch is a fall) */if(dv<2f)return .1f;float x=(dv-2f)/12f,c=.1f+.9f*x*Mathf.Sqrt(x);if(c>3f)c=3f;float m=2f*theirs/Math.Max(1f,mine+theirs);if(m<.5f)m=.5f;else if(m>1.6f)m=1.6f;return c*m*(overlap<.45f?.6f:1f);}
  // What going over to the other side of the car ahead costs once a side has been picked: more the closer it is.
  public static float Flip(int side,int was,float when){if(was==0||side==was)return 0f;float x=1.5f-when;return 3f+(x<=0f?0f:x>=1f?10f:10f*x);}

  // ---- the next bend ----
  public BrBend Bend(float from,float most){BrBend b=new BrBend();int i=Piece(from);float u=Me.U,end=from+most;while(i<W.N-1&&W.S[i]<end&&W.V[i]>=u*.97f)i++;if(i>=W.N-1||W.S[i]>=end)return b;b.Brake=W.S[i];while(i<W.N-1&&W.V[i+1]<=W.V[i])i++;b.Apex=W.S[i];b.V=W.V[i];float k=0f;for(int q=Math.Max(0,i-1);q<Math.Min(W.N,i+4);q++)k+=W.K[q];b.Turn=k<0f?-1f:1f;b.Any=u-b.V>5f;return b;}

  // ---- the fight for a place: in his slipstream, out of it, up the inside, or wide and back under him ----
  public BrMove Move;public int Rival,Passes,Prefer,FoeId;public float FoeEarly=1f; /* v29: Prefer: the side it comes past on when there is a choice (-1 left, 1 right); FoeEarly: how much too early the one called FoeId brakes */public float Late=1f;float moveTill,moveRest,movePlace,moveW,moveS;
  public float Want{get{return Move==BrMove.None?float.NaN:movePlace;}}public float WantW{get{return moveW;}}
  void Start(BrMove m,int id,float place,float w,float secs,float late){Move=m;Rival=id;movePlace=place;moveW=w;moveTill=now+secs;Late=late;}
  public void Drop(float rest){Move=BrMove.None;Late=1f;moveW=0f;moveRest=now+rest;}
  // On another line, or put back on the road: what it saw was measured along the old one.
  public void Moved(){Eyes.Clear();Drop(1f);Count=Sides=0;heldFrom=heldTo=0;keyId=0;}
  // friend: a mate it doesn't fight; run: metres it can go flat out from here. Before Choose; true when nitro would help it now.
  public bool Craft(float run,int friend){float u=Me.U,c=Level.Craft;if(c<=0f||u<12f){if(Move!=BrMove.None)Drop(1f);return false;}
   int a=-1;float gap=99f;for(int k=0;k<Count;k++){if(Near[k].Kind!=BrKind.Racer||Near[k].Id==friend&&friend!=0||Near[k].VS<4f)continue;float g=Near[k].S-Me.S-Near[k].Long-Me.HalfL;if(g>-2f*(Near[k].Long+Me.HalfL)&&g<gap){gap=g;a=k;}}
   if(a<0||gap>34f){if(Move!=BrMove.None)Drop(.5f);return false;}
   BrThing o=Near[a];float close=u-o.VS,at=Me.S+8f+u*.8f,lo=Get(W.Lo,at),hi=Get(W.Hi,at),w=Me.HalfW+o.Half+Ask.Room+.25f;
   if(Move!=BrMove.None){if(o.Id!=Rival||now>moveTill||gap<-(o.Long+Me.HalfL)-1f){if(gap<0f&&o.Id==Rival)Passes++;bool on=false;if(gap<0f&&o.Id==Rival)for(int k=0;k<Count&&!on;k++)on=Near[k].Kind==BrKind.Racer&&Near[k].Id!=o.Id&&Near[k].S>Me.S+8f&&Near[k].S<Me.S+34f; /* (v29: with somebody else right ahead it goes on into his slipstream) */Drop(on?.15f:o.Id==Rival?2.5f:.3f);return false;}
    if(Move==BrMove.Tow){movePlace=o.Lat;if(gap<7f+.1f*u||close>5f&&gap/close<1.1f){BrBend b=Bend(Me.S,u*4f+60f);float right=hi-(o.Lat+w),left=o.Lat-w-lo;int s=right<0f&&left<0f?0:right<0f?-1:left<0f?1:Prefer!=0?Prefer:b.Any&&Math.Abs(right-left)<3f?(int)b.Turn:right>left?1:-1;if(s==0)return false;Start(BrMove.Pass,o.Id,o.Lat+s*w,7f,4f,1f);}return false;}
    if(Move==BrMove.Pass){float s=movePlace>o.Lat?1f:-1f;movePlace=Mathf.Clamp(o.Lat+s*w,lo,hi);return run>u*1.2f&&gap<16f;}
    if(Move==BrMove.Cross&&Me.S>moveS){Start(BrMove.Pass,o.Id,o.Lat+(movePlace>o.Lat?-w:w),6f,2.6f,1f);return true;}
    return false;}
   if(now<moveRest)return false;
   BrBend e=Bend(Me.S,u*2.6f+40f);if(e.Any&&gap<4f+.3f*u&&gap>-2f){float t=(e.Brake-Me.S)/Math.Max(8f,u),ei=e.Turn>0f?Get(W.Hi,e.Apex):Get(W.Lo,e.Apex),inside=(ei-o.Lat)*e.Turn-o.Half-Me.HalfW; /* (room between him and the inside kerb) */
    if(t>.1f&&t<1.6f){if(inside>.55f&&r.NextDouble()<c*(.35f+.65f*Ask.Aggro)*(o.Id==FoeId&&FoeId!=0?Mathf.Clamp(.3f+.6f*(FoeEarly-1.1f),.25f,.75f):.3f)){Start(BrMove.Inside,o.Id,ei-e.Turn*.25f,7f,t+1.6f,1.05f+.12f*c);return false;}
     if(inside<=.55f&&r.NextDouble()<c*.2f){moveS=e.Apex;Start(BrMove.Cross,o.Id,(e.Turn>0f?Get(W.Lo,e.Brake):Get(W.Hi,e.Brake))+e.Turn*.4f,5f,t+3f,.97f);return false;}moveRest=now+.4f;return false;}}
   if(gap>9f&&gap<28f&&run>u*2.2f&&close>-3f&&!Me.Tow&&r.NextDouble()<.2f+.8f*c)Start(BrMove.Tow,o.Id,o.Lat,4f,6f,1f);
   else if(gap<=9f&&gap>-1f&&(close>1f||Me.Tow)&&run>u*1.4f){float right=hi-(o.Lat+w),left=o.Lat-w-lo;if(right>0f||left>0f)Start(BrMove.Pass,o.Id,o.Lat+((Prefer>0&&right>0f||!(Prefer<0&&left>0f)&&right>left)?w:-w),6f,3.5f,1f);}
   return false;}

  // Where a car will be: a racer goes along with the line, and faster where the road allows it; one that is turning goes on round until it is in line with the road; others straight on.
  void Foresee(int k,int steps){BrThing o=Near[k];bool racer=o.Kind==BrKind.Racer,cop=o.Kind==BrKind.Police;int q=k*Steps;
   if(!racer&&!cop&&Math.Abs(o.Turn)>.12f&&o.VS*o.VS+o.VL*o.VL>4f){float s=o.S,l=o.Lat,h=Mathf.Atan2(o.VL,o.VS),v=Mathf.Sqrt(o.VS*o.VS+o.VL*o.VL),left=1.6f;bool on=true;for(int j=0;j<steps;j++){if(on){float was=h,d=o.Turn*Tick;h+=d;left-=Math.Abs(d);if(was*h<0f&&Math.Abs(h)<1f){h=0f;on=false;}else if(Math.Abs(h)>Mathf.PI){h=Mathf.PI*Mathf.Sign(h);on=false;}else if(left<0f)on=false;}s+=Mathf.Cos(h)*v*Tick;l+=Mathf.Sin(h)*v*Tick;pS[q+j]=s;pL[q+j]=l;}return;}
   float o0=racer||cop?Get(W.O,o.S):0f;for(int j=0;j<steps;j++){float t=(j+1)*Tick,s=o.S+o.VS*t;if(racer&&o.VS>-1f){float up=Get(W.V,o.S+o.VS*t*.5f)*.95f-o.VS;if(up>0f)s+=up<3f*t?up*t*.5f:1.5f*t*t;}pS[q+j]=s;pL[q+j]=racer||cop?o.Lat+(Get(W.O,s)-o0)*.75f+o.VL*Math.Min(t,.35f)*.4f:o.Lat+o.VL*t;}}

  // ---- tries the ways across the road, a few seconds on; takes the cheapest ----
  public BrPlan Choose(ref BrAsk ask){Ask=ask;BrPlan z=new BrPlan{Cap=99f,Hit=99f};float u=Me.U,Along=Me.S;float[] O0=ask.Mode==1&&W.O2!=null?W.O2:W.O;
   float at=Along+Mathf.Clamp(8f+u*.8f,8f,45f),lo=Get(W.Lo,at),hi=Get(W.Hi,at),vg=W.Verge!=null?Get(W.Verge,at):0f,ahead0=Get(W.O,at);bool wants=!float.IsNaN(ask.Guard);
   if(Count==0&&!wants)return z;
   int steps=Math.Min(Steps,(int)(hz/Tick));for(int k=0;k<Count;k++){Foresee(k,steps);bool racer=Near[k].Kind==BrKind.Racer;nHalf[k]=Near[k].Half;nLong[k]=Near[k].Long+Me.HalfL;nVS[k]=Near[k].VS;nHit[k]=racer?Near[k].Id!=0&&Near[k].Id==ask.Grudge?6f:Mathf.Lerp(55f,16f,ask.Aggro):HitCost;nWant[k]=racer?Mathf.Lerp(.7f,.35f,ask.Aggro):ask.Room*(1f+.3f*ask.Backs);}
   float shy=0f;for(int k=0;k<Count;k++)if(Near[k].VS<-3f&&Near[k].S>Along&&Near[k].S-Along<(u-Near[k].VS)*4f)shy=Shy;
   lastHit=-1f;Hold(Along+4f);float hit,g0w=wants?Math.Min(1f,Math.Abs(ahead0-ask.Guard)/1.5f)*ask.GuardW:0f,best=Roll(0,0f,0,u,steps,1e9f,out hit)+shy+(ask.Mode!=0?ModeC:0f)+g0w,bg=0f,bh=hit,bc=99f;int bm=0,bp=0;
   if(hit<99f||best>1f||wants){Hold(lastHit>0f?lastHit:wants?at+20f:Along+10f+u*HoldT,Late);
    lo-=vg;hi+=vg;int n=0,lanes=Mathf.Clamp(Mathf.CeilToInt((hi-lo)/1.5f),2,10);if(ask.Mode==2)spot[n++]=Mathf.Clamp(ask.Place,lo,hi);if(wants)spot[n++]=Mathf.Clamp(ask.Guard,lo,hi);int n0=n;for(int q=0;q<=lanes;q++)spot[n++]=Mathf.Lerp(lo,hi,q/(float)lanes);
    for(int k=0;k<Count&&n<spot.Length-1;k++){BrThing o=Near[k];if(o.S<Along-2f||o.When>4f)continue;float w=Me.HalfW+o.Half+ask.Room+.12f,t=Mathf.Clamp(o.When,0f,3f),l=o.Kind==BrKind.Racer?o.Lat:o.Lat+o.VL*t;for(int e=-1;e<=1;e+=2){float g=l+e*w;if(g<lo||g>hi||n>=spot.Length)continue;bool have=false;for(int q=0;q<n&&!have;q++)have=Math.Abs(spot[q]-g)<.25f;if(!have)spot[n++]=g;}}
    int key=-1;if(keyId!=0)for(int k=0;k<Count&&key<0;k++)if(Near[k].Id==keyId&&Near[k].S>Along)key=k;
    for(int w0=0;w0<4&&(w0==0||bh<99f||best>FineC);w0++)for(int q=-2;q<n;q++){int p=w0==1?3:w0==2?4:w0==3?2:0;if(q==-2&&p==0||q==-1&&W.O2==null)continue;if(p>0&&q>=n0&&((q-n0)&1)==1)continue; /* (braking and following: every other place will do) */int mode=q==-2?0:q==-1?1:2;float g=mode<2?0f:spot[q],more=(p==2||p==4?BrakeC:p==3?FollowC:0f)+((p&3)!=3&&p>0&&u<4f?40f:0f)+(mode==0?shy:0f)+(mode==2?OwnC+PlaceC*Math.Abs(g-ahead0)+(ask.Mode==2?StayC*Math.Abs(g-ask.Place):0f):0f)+(mode!=ask.Mode?ModeC:0f)+(!wants?0f:mode==2?Math.Min(1f,Math.Abs(g-ask.Guard)/1.5f)*ask.GuardW:g0w);
      if(mode==2&&key>=0&&Math.Abs(g-Near[key].Lat)>.5f)more+=Flip(g>Near[key].Lat?1:-1,keySide,Near[key].When);
      if(more>=best)continue;float cost=more+Roll(mode,g,p,u,steps,best-more,out hit);if(cost<best){best=cost;bg=g;bp=p;bh=hit;bm=mode;bc=follow;}}}
   // the side it has picked of the car in its way: it stays with that
   {int key=-1;for(int k=0;k<Count;k++)if(Near[k].Id!=0&&Near[k].S>Along&&Near[k].When<3.5f&&Math.Abs(Near[k].Lat-Get(W.O,Near[k].S))<Near[k].Half+Me.HalfW+.4f&&(key<0||Near[k].When<Near[key].When))key=k;if(key<0||bm!=2)keyId=0;else{keyId=Near[key].Id;keySide=bg>Near[key].Lat?1:-1;}}
   z.Mode=bm;z.Policy=bp;z.Place=bg;z.Hit=bh;if(bp==2)z.Cap=0f;else if(bp==3)z.Cap=Math.Max(2.5f,bc);z.Urgent=bh<99f?Mathf.Clamp01(1.6f-bh):0f;
   // something slower right ahead in the lane it has chosen: no faster than it could still stop behind
   float[] Ob=bm==1?W.O2:W.O;for(int k=0;k<Count;k++){BrThing o=Near[k];if(bh>=99f&&(Math.Abs(o.VS)>1f||u<5f))continue;float gap=o.S-Along-o.Long-Me.HalfL;if(o.S<Along||gap<-1.5f)continue;float vo=Math.Max(0f,o.VS),t=gap/Math.Max(3f,u-o.VS),there=Mathf.Lerp(Me.Lat,bm==2?bg:Get(Ob,o.S),Mathf.Clamp01(gap/Math.Max(6f,u*.9f)));if(t>4f||Math.Abs(o.Lat+o.VL*Math.Min(1.5f,t)-there)>o.Half+Me.HalfW+.25f)continue;
    z.Cap=Math.Min(z.Cap,Math.Max(2.5f,Mathf.Sqrt(vo*vo+2f*Me.Brake*.7f*Math.Max(0f,gap-1f-.08f*u))));if(gap<6f&&Math.Abs(o.VS)<1f)z.Wall=true;}
   return z;}
  // Is this place, reached at full speed, clear of everybody for as long as it can see? (The long look's way, RaceWeave: this keeps the last word.)
  public bool Clear(float place,float pace,ref BrAsk ask,out float hit){rollCap=pace>=1f?999f:pace>.93f?Me.U:pace>.8f?Me.U-2.5f:Me.U-5f;try{return Clear_(place,ref ask,out hit);}finally{rollCap=999f;}}float rollCap=999f;
  bool Clear_(float place,ref BrAsk ask,out float hit){Ask=ask;hit=99f;if(Count==0)return true;int steps=Math.Min(Steps,(int)(hz/Tick));for(int k=0;k<Count;k++){Foresee(k,steps);nHalf[k]=Near[k].Half;nLong[k]=Near[k].Long+Me.HalfL;nVS[k]=Near[k].VS;nHit[k]=HitCost;nWant[k]=ask.Room*.5f;}lastHit=-1f;Hold(Me.S+10f+Me.U*HoldT,1f);Roll(2,place,0,Me.U,steps,1e9f,out hit);return hit>=99f;}
  float Roll(int mode,float g,int policy,float u,int steps,float enough,out float hit){for(int k=0;k<Count;k++)paid[k]=0f;follow=99f;float lead=99f,s=Me.S,v=u,lat=Me.Lat,cost=0f,brake=Me.Brake*.8f,grip=Me.Grip*.85f,pull=Me.Accel*PullF,hw=Me.HalfW,hl=Me.HalfL,top=Me.Top,Gain=Ask.Gain,firm=W.G==null?Me.Grip:0f;int cars=Count;hit=99f;const float dt=Tick;float tightS=Mathf.Lerp(.15f,.6f,u*.1f),tightL=Mathf.Lerp(.05f,.2f,u*.1f);int j=Me.Hint,last=W.N-2;float vl=Me.VL,sh=0f,shv=Ask.ShiftV,Trail=Me.Trail>0f?Me.Trail:.75f;float[] V0=W.V,V=mode==1?W.V2:V0,K=mode==1?W.K2:W.K,KC=W.KC,O=mode==1?W.O2:W.O,S=W.S,Lo=W.Lo,Hi=W.Hi;float aw=Mathf.Clamp(u*Me.YawRate,-Me.Grip,Me.Grip);
   for(int n=0;n<steps;n++){float t=(n+1)*dt;while(j<last&&S[j+1]<s)j++;bool own=mode==2&&j<heldTo;float plan=(own?Held(j):V[j])*Gain;float kj=own?KC[j]:K[j],e=(lat-O[j])*kj;if(!own&&e>0f){e=1f-InsideW*(e<.4f?e:.4f);kj/=e;plan=plan*(.5f+.5f*e);}if(policy>1&&lead<plan)plan=lead;if(rollCap<plan)plan=rollCap;float a=policy==2&&t<1f||policy==4&&n>0&&t<1.2f?-brake:(plan-v)/.4f;if(a<-brake)a=-brake;else if(a>pull)a=pull;lead=99f;
    // the way it would really steer (RmPilot.Think): the bend of the way it wants, and a pull back towards it; no more than the tyres hold; seen from the road, which bends as well
    float at=(s-S[j])/(S[j+1]-S[j]+.01f);at=at<0f?0f:at>1f?1f:at;float kc=KC[j]+(KC[j+1]-KC[j])*at,kp=own?kc:K[j]+(K[j+1]-K[j])*at,to=own?g:O[j]+(O[j+1]-O[j])*at,lo=Lo[j],hi=Hi[j],shift=0f,hold=(firm>0f?firm:W.G[j]*Me.Grip)*(a<0f?1f+(Trail-1f)*(a>-Me.Brake?-a/Me.Brake:1f):1f),tv=0f;
    if(own){float vg=W.Verge!=null?W.Verge[j]:0f;lo-=vg;hi+=vg;if(to<lo)to=lo;else if(to>hi)to=hi;if(vg>0f){float in_=to-hi+vg>lo+vg-to?to-hi+vg:lo+vg-to;if(in_>0f)cost+=in_;}float d=1f-kp*to;kp/=d>.35f?d:.35f;}else tv=(O[j+1]-O[j])/(S[j+1]-S[j]+.01f)*v;
    // (it swings over no faster than this, from the place it holds now)
    if(n==0)sh=Ask.Here-to;if(sh!=0f){float m=sh<0f?-sh:sh,cap=(float)Math.Sqrt(20f*m)+.4f;shv+=15f*dt;if(shv>cap)shv=cap;if(shv>4f+.15f*u)shv=4f+.15f*u;sh=m<=shv*dt?0f:sh<0f?sh+shv*dt:sh-shv*dt;shift=sh;}
    to+=shift;float D=4.5f+.22f*v,ex=to-lat,av=v>8f?v:8f,far=(ex<0f?-ex:ex)*av*av,DD=51.84f*D*D;if(far>DD)ex=(ex<0f?-7.2f:7.2f)*D*(float)Math.Sqrt(ex<0f?-ex:ex)/av; /* (no steeper than it can straighten out of) */
    float w=v/D,al=v*v*kp+w*w*ex-1.8f*w*(vl-tv);if(al>hold)al=hold;else if(al<-hold)al=-hold;aw+=(al-aw)*Lag;float round=1f-kc*lat,sd=v/(round>.4f?round:.4f),can=.6f*v+.2f;vl+=(aw-v*sd*kc)*dt;if(vl>can)vl=can;else if(vl<-can)vl=-can;lat+=vl*dt;float off=(lat-hi>lo-lat?lat-hi:lo-lat)-.4f;if(off>0f)cost+=off*(t<1.6f?30f:8f);v+=a*dt;if(v<0f)v=0f;s+=sd*dt;
    float ang=(vl<0f?-vl:vl)/(v>3f?v:3f),mine=hw+hl*(ang<.5f?ang:.5f);
    for(int k=0,q=n;k<cars;k++,q+=Steps){float ds=s-pS[q];bool ahead=ds<0f;if(ahead)ds=-ds;ds-=nLong[k];if(ds>(policy>1?40f:9f))continue;float dl=lat-pL[q];if(dl<0f)dl=-dl;dl-=mine+nHalf[k];if(dl>1.7f)continue;float vo=nVS[k],dv=v-vo;if(dv<0f)dv=-dv;
     if(policy>1&&ahead&&dl<.3f&&vo>-1f&&vo<v+4f){float x=ds-1.5f-.1f*v;x=vo*vo+(x>0f?2f*brake*.8f*x:0f);if(x<lead*lead){lead=(float)Math.Sqrt(x);if(n<2&&lead<follow)follow=lead;}}
     if(ds>9f)continue;ds-=dv*dt*Sweep;if(ds<-3f)ds=-3f;float want=nWant[k]*(1f+(dv<30f?dv/30f:1f));
     // what it risks: how likely they touch, times what that would cost; once for each car, the worst of it
     if(ds<tightS&&dl<want){bool sure=dl<tightL;if(sure){if(t<hit)hit=t;if(policy==0&&mode==0){float r1=s+Math.Max(6f,nLong[k]*2f*v/Math.Max(4f,dv));if(r1>lastHit)lastHit=r1;}}
      float x=sure?1f:(want-dl)/(want-tightL),c=nHit[k]*Crash(dv,sure?-dl:0f,Me.Mass,Near[k].Mass)*(sure?1f+Math.Min(tightS-ds,Math.Min(2f,tightL-dl)):x*x*RiskC)/(t+.3f);if(c>paid[k]){cost+=c-paid[k];paid[k]=c;}}
     if(dl<want&&ds<4f)cost+=(want-dl)*(4f-(ds>0f?ds:0f))*NearC;}
    float lag=V0[j]*Gain;if(lag>top)lag=top;lag-=v;if(lag>0f)cost+=lag*SlowCost;if(cost>=enough)return cost;}
   return cost;}

  // ---- nitro, held: on and off ----
  // Worth most the moment a bend is behind it with a long way ahead (measured: 1.5 s of it save .8 to 1.2 s there and nothing in the second half of the same straight); so it goes to the longest ways left.
  // tank, full: seconds of it; run: metres it can go flat out from here; left: metres to the finish; better: seconds of nitro the longer straights still to come could take (Better); pass: Craft's word for it;
  // chased: the police are after it, or somebody burning nitro is right behind; cap: how fast the traffic lets it go; calm: straight, all wheels down, not sliding.
  public bool Burning;float burnAt=-9f;
  public bool Burn(float tank,float full,float run,float left,float better,bool pass,bool chased,float cap,bool calm){float u=Me.U,k=Level.Fuel,since=now-burnAt;
   if(Burning){if(tank<=.02f||!calm||u<6f||since>.3f&&(cap<u+3f||run<u*(.32f-.3f*(1f-k))+6f)){Burning=false;burnAt=now;} /* (a poor one lets go late) */return Burning;}
   if(tank<.35f||!calm||since<.5f||u<9f||cap<u+10f||run<u*1.1f+18f)return false;
   if(left<u*tank*1.2f+30f||pass&&k>.15f||chased&&run>u*1.4f+20f||u<Me.Top*.8f&&run>u*1.6f+25f&&tank>better*k||tank>full*.9f&&run>u*1.8f+30f){Burning=true;burnAt=now;}return Burning;}
  // free: metres flat out from each point (RmPilot.Free). What the straights longer than this one could still take; looked up when a bend is left, not in every frame.
  public static float Better(float[] free,int from,int n,float run){float z=0f;for(int q=from;q<n;q++)if(free[q]>run*1.12f+10f&&(q==0||free[q-1]<=0f))z+=Math.Min(2.5f,free[q]/110f);return z;}
 }

 // For who drives at a point and not along a line (police units, tag hunters): how far to the side of its aim to go to get by what is in the way. All in the car's own frame: metres ahead, metres to the right.
 public sealed class BrDodge {
  public const int Most=12;readonly float[] a=new float[Most],x=new float[Most],va=new float[Most],vx=new float[Most],w=new float[Most],l=new float[Most];int n;float last;
  public void Begin(){n=0;}
  public void Add(float ahead,float right,float vAhead,float vRight,float half,float lng){if(ahead<-lng||n>=Most)return;a[n]=ahead;x[n]=right;va[n]=vAhead;vx[n]=vRight;w[n]=half;l[n++]=lng;}
  // u: its speed; half: half its width; at, far: where it aims (right, ahead); brake m/s2. off: add this to the aim, to the right; the return: no faster than this.
  public float Pick(float u,float half,float at,float far,float brake,out float off){off=0f;float best=1e9f,cap=99f;for(int q=0;q<9;q++){float o=(q+1)/2*1.2f*(q%2==0?1f:-1f),c=Math.Abs(o)*1.1f+Math.Abs(o-last)*.9f,no=99f;
     for(int k=0;k<n;k++){float close=u-va[k];if(close<.5f&&a[k]>l[k]+3f)continue;float t=Math.Max(0f,a[k]-l[k]-2.2f)/Math.Max(1f,close);if(t>1.8f)continue;float there=(at+o)*Math.Min(1f,Math.Max(a[k],3f)/Math.Max(3f,far)),gap=Math.Abs(x[k]+vx[k]*t-there)-w[k]-half;if(gap>1f)continue;if(gap<.25f){c+=70f*RaceBrain.Crash(Math.Abs(close),-gap,1f,1f)/(t+.3f);no=Math.Min(no,Mathf.Sqrt(Math.Max(0f,va[k])*Math.Max(0f,va[k])+2f*brake*.7f*Math.Max(0f,a[k]-l[k]-3.2f)));}else c+=(1f-gap)*6f;}
     if(c<best){best=c;off=o;cap=no;}}last=off;return cap;}
 }
}
