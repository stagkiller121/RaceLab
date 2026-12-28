using System;using UnityEngine;
namespace CitiesStreetRacing {
 // v29 (user: "dodging and weaving through traffic without having to brake"). RaceBrain.Choose looks two or three seconds on and
 // weighs the next car; this looks up to six and finds a way through all of them at once: a map of where the road is free, every
 // .3 s, and the cheapest way across it, tried at four speeds (with nitro, flat out, off the throttle, a touch of brake). What comes
 // out is a place to be and how hard to push; how to get there safely stays with Choose, which keeps the last word.
 // Pure numbers in the road's own measure (metres along, metres right of the middle), nothing made anew while driving.
 public struct WvCar {public float S,Lat,VS,VL,Half,Long;public int Id,Sig;public bool Stop,Racer;} // Sig: its blinker (-1 left, 1 right, seen its own way), Stop: its brake lights are on
 public struct WvAsk {public float S,Lat,U,VL,HalfW,HalfL,Accel,Top,Brake,Grip,Room,Nerve,Skill,Bias,Tank;public int Hint;public bool Bike;} // Nerve 0-1: how tight a gap it goes for; Bias: what it thinks of the other side of the road (1 as a rule, less: gladly); Tank: seconds of nitro
 public struct WvPlan {public bool Any,Boost,Thread,Oncoming;public float Place,Pace,Weight,Clear,Cost,Block;public int Cars;} // Place: where to be about a second from now; Pace: 1 flat out, .95 no faster than now, .9 off the throttle, .7 a touch of brake; Clear: seconds until the first car it would touch (99 none)
 public sealed class RaceWeave {
  public const int Most=28,Rows=19,MaxCols=44;public const float Tick=.3f;
  public static float Turn=.35f,Dim=0f;public static float Hit=90f,Near=2.5f,Move=.55f,Off=.05f,Against=.5f,Stay=.32f,Lost=9f,Heed=5f,Far=5f,Clause=1f,Aim=2f,Fade=.3f,Lead=1f,HoldC=.6f,LiftC=1.2f,BrakeC=6f;const float Coast=1.8f; // (tried out in made-up towns: V29_Wv..)
  readonly WvCar[] car=new WvCar[Most];public int Count;WvAsk me;BrWay w;
  readonly float[] cost=new float[Rows*MaxCols],s_=new float[Rows],v_=new float[Rows],free=new float[Rows*MaxCols],was=new float[Rows],path=new float[Rows];readonly sbyte[] from=new sbyte[Rows*MaxCols];float wasAt=-9f;bool had;
  readonly float[] seenV=new float[64],seenT=new float[64],slow=new float[64];readonly int[] seenId=new int[64];
  float now,reach;public int Looks,Threads,Lifts,Boosts;
  // How far it looks: the best nearly six seconds, a poor one three.
  public float Begin(ref BrWay way,ref WvAsk a,float time){w=way;me=a;now=time;Count=0;Looks++;rows=Mathf.Clamp(Mathf.RoundToInt(Mathf.Lerp(10f,Rows,a.Skill)),6,Rows);reach=Mathf.Min((a.U+6f)*rows*Tick+20f,260f);return reach;}
  int rows;
  public void Add(ref WvCar c){float ds=c.S-me.S;if(ds<-c.Long-me.HalfL-2f||ds>reach||float.IsNaN(ds)||float.IsNaN(c.Lat))return;int k=Count;if(k>=Most){int far=0;for(int i=1;i<Most;i++)if(car[i].S>car[far].S)far=i;if(c.S>car[far].S)return;k=far;}else Count++;
   // how it has been slowing down: from the speed it had when last looked at
   if(c.Id!=0){int q=(c.Id&0x7fffffff)%64;if(seenId[q]!=c.Id||now-seenT[q]>1f){seenId[q]=c.Id;slow[q]=0f;}else{float dt=now-seenT[q];if(dt>.02f){float a=Mathf.Clamp((c.VS-seenV[q])/dt,-9f,4f);slow[q]+=(a-slow[q])*.4f;}}seenV[q]=c.VS;seenT[q]=now;}
   car[k]=c;}
  float Slow(ref WvCar c){float a=0f;if(c.Id!=0){int q=(c.Id&0x7fffffff)%64;if(seenId[q]==c.Id)a=slow[q];}if(c.Stop&&a>-1.5f)a=-1.5f; /* (brake lights: it will be slower than it is) */if(c.Long>4.4f&&!c.Racer&&a<-.4f)a-=.8f; /* (a bus or a truck that slows down is stopping) */return a>-.4f?0f:a;}
  // Where each car will be at each moment: brakes to a stand, changes lane and no further, or comes across.
  void Where(ref WvCar c,float t,float a,out float s,out float l){float dir=c.VS<0f?-1f:1f,v=c.VS*dir;if(a<0f&&v>.3f){float ts=v/-a;if(t<ts)s=c.S+dir*(v*t+.5f*a*t*t);else s=c.S+dir*(v*ts*.5f);}else s=c.S+c.VS*t;
   float m=c.VL*t;if(c.VL<1.6f&&c.VL>-1.6f){if(m>3.2f)m=3.2f;else if(m<-3.2f)m=-3.2f;}l=c.Lat+m;}
  int Piece(float s,int i){while(i<w.N-2&&w.S[i+1]<=s)i++;return i;}
  static float At(float[] v,int i,float t){return v[i]+(v[i+1]-v[i])*t;}
  // keep: the own side of the road (+1 right, -1 left, 0 all of it goes this way); gain: how hard it goes anyway.
  public WvPlan Find(float keep,float gain){WvPlan z=new WvPlan{Pace=1f,Clear=99f};if(Count==0||me.U<6f||w.N<4){had=false;return z;}
   for(int k=0;k<Count;k++){float a=Slow(ref car[k]);for(int r=0;r<rows;r++)Where(ref car[k],(r+1)*Tick,a,out ps_[k*Rows+r],out pl_[k*Rows+r]);} /* (where they will be is the same for every speed of ours) */
   float best=1e9f,first=0f;int bk=-1;bool shifted=had&&now-wasAt<.6f;float gone=now-wasAt;
   for(int f=0;f<5;f++){ // flat out first: the others only when that is not good enough
    if(f==3&&(me.Tank<.6f||me.U>me.Top*.98f))continue;if(f>0&&best<3f+(f==3?6f:0f))break;
    float c=Way(f,keep,gain,shifted,gone,best);if(f==0)first=c;if(c<best){best=c;bk=f;for(int r=0;r<rows;r++)path[r]=tmp[r];z.Thread=thread;z.Oncoming=against;z.Clear=clear;}}
   if(bk<0){had=false;return z;}z.Cost=best;z.Cars=Count;
   int at=Mathf.Clamp((int)Aim,0,rows-1);float line=At(w.O,Piece(s_[at],me.Hint),.5f);z.Place=path[at];
   // nothing in the way and the line is as good as anywhere: leave it to the line
   if(Clause>0f&&block>Far){had=false;z.Pace=1f;return z;}
   bool swerve=false;for(int r=0;r<rows&&!swerve;r++)swerve=Math.Abs(path[r]-LineAt(r))>1.1f;
   z.Any=swerve||bk!=0;if(!z.Any){had=false;return z;}
   z.Pace=bk==1?.9f:bk==2?.7f:bk==4?.95f:1f;z.Boost=bk==3;z.Block=block;z.Weight=Heed*Mathf.Clamp(1.5f-block*.22f,.35f,1.2f);if(bk==1||bk==2)Lifts++;if(z.Boost)Boosts++;if(z.Thread)Threads++;
   for(int r=0;r<rows;r++)was[r]=path[r];wasAt=now;had=true;return z;}
  float block;readonly float[] lineAt=new float[Rows],tmp=new float[Rows];bool thread,against;float clear;float LineAt(int r){return lineAt[r];}

  // One speed: how far along it is at each moment, what is free then, the cheapest way across. Comes back with what it costs (tmp: the way).
  float Way(int f,float keep,float gain,bool stick,float gone,float enough){float u=me.U,s=me.S,v=u,lo=1e9f,hi=-1e9f,most=f==3?me.Top*1.12f:me.Top,pull=me.Accel*(f==3?1.25f:.7f)*Mathf.Clamp(1.15f-u/Math.Max(1f,me.Top),.12f,1f),lostT=0f;int i=me.Hint;
   // (the way it goes with nothing in its way: what the others are measured by)
   for(int r=0;r<rows;r++){for(int q=0;q<3;q++){i=Piece(s,i);float lim=Math.Min(most,w.V[i]*gain*(f==3?1.02f:1f)),dt=Tick/3f;
      if(f==1)v=Math.Max(Math.Min(v-(Coast+.035f*v)*dt,lim),u*.72f);else if(f==2)v=Math.Max(Math.Min(v-me.Brake*.42f*dt,lim),Math.Min(lim,Math.Max(6f,u*.5f)));else v=v<lim?Math.Min(lim,v+pull*dt):Math.Max(lim,v-me.Brake*.8f*dt);
      if(f==4)v=Math.Min(v,u);if(v<3f)v=3f;s+=v*dt;}
     s_[r]=s;v_[r]=v;i=Piece(s,i);if(w.Lo[i]<lo)lo=w.Lo[i];if(w.Hi[i]>hi)hi=w.Hi[i];float t=(s-w.S[i])/Math.Max(.01f,w.S[i+1]-w.S[i]);lineAt[r]=At(w.O,i,t<0f?0f:t>1f?1f:t);}
   if(f==0)baseS=s_[rows-1];lostT=(baseS-s_[rows-1])/Math.Max(8f,u);float cost0=(lostT>0f?lostT*Lost:0f)+(f==1?LiftC:f==2?BrakeC:f==3?2.5f:f==4?HoldC:0f);if(cost0>=enough)return 1e9f;
   int cols=Mathf.Clamp(Mathf.CeilToInt((hi-lo)/.8f)+1,3,MaxCols);float step=(hi-lo)/(cols-1);if(step<.05f)return 1e9f;
   float tight=Mathf.Lerp(.55f,.16f,me.Nerve)+(me.Bike?.1f:0f),room=Math.Max(tight+.35f,me.Room+.75f);
   // what is free: free[r,c] what being there at that moment costs
   int pi=me.Hint;for(int r=0;r<rows;r++){pi=Piece(s_[r],pi);float l=w.Lo[pi]-.05f,h=w.Hi[pi]+.05f,k=Math.Abs(w.K[pi]),load=Mathf.Clamp01(k*v_[r]*v_[r]/Math.Max(1f,me.Grip));int b=r*MaxCols;for(int c=0;c<cols;c++){float x=lo+c*step,e=x<l?l-x:x>h?x-h:0f,m=e>0f?Hit*Math.Min(1f,.2f+e):0f;float off=x-lineAt[r];if(off<0f)off=-off;m+=off*Off*(1f+2f*load);
       if(keep!=0f&&x*keep<-.3f)m+=Against*me.Bias*(r<3?.5f:1f)*(1f+3f*load); /* (the other side: where the road bends nobody sees far) */free[b+c]=m;}}
   // how far round the next corner each moment is: what drives there goes where it likes, not along this one's way
   {float round=0f;int j=me.Hint;for(int r=0;r<rows;r++){int e=Piece(s_[r],j);for(;j<e;j++)round+=Math.Abs(w.KC[j])*(w.S[j+1]-w.S[j]);sure[r]=round>Turn?Dim:1f;}}
   for(int k=0;k<Count;k++){WvCar o=car[k];float big=o.Long>4.4f&&!o.Racer?.25f:0f,near=tight+big,far=room+big;for(int r=0;r<rows;r++){float t=(r+1)*Tick,ps=ps_[k*Rows+r],pl=pl_[k*Rows+r];float ds=ps-s_[r];if(ds>40f||ds<-40f)continue;float dv=v_[r]-o.VS;if(dv<0f)dv=-dv;if(sure[r]<=0f&&!o.Racer)break;float reachS=o.Long+me.HalfL+.6f+dv*Tick*.5f;
      if(o.Racer){float up=Math.Min(w.V[Piece(Math.Max(ps,w.S[0]),me.Hint)]*.95f-o.VS,6f);if(up>0f)ds+=up*t*.4f;} /* (a racer is off again) */
      if(ds>reachS+5f||ds<-reachS-1f)continue;bool on=ds<reachS&&ds>-reachS;float w0=o.Half+me.HalfW;
      // its blinker: it is coming over that way, a lane, within the next seconds (Sig as it sees it itself: turned round when it comes the other way)
      float l0=pl,l1=pl;if(o.Sig!=0&&t>.4f){float to=(o.VS<0f?-o.Sig:o.Sig)*Math.Min(3f,(t-.4f)*2f);if(to>0f)l1+=to;else l0+=to;}
      int c0=Math.Max(0,(int)((l0-w0-far-lo)/step)),c1=Math.Min(cols-1,(int)((l1+w0+far-lo)/step)+1);int b=r*MaxCols;float hurt=(o.Racer?1f:sure[r])*Hit*Mathf.Clamp(dv/12f,.12f,2.2f)/(1f+t*Fade); /* (a brush at the same speed costs little: rather that than the brakes) */
      for(int c=c0;c<=c1;c++){float x=lo+c*step,d=(x<l0?l0-x:x>l1?x-l1:0f)-w0;if(d>=far)continue;if(on&&d<near)free[b+c]+=d<near*.5f?hurt:hurt*.45f;else if(on)free[b+c]+=Near*(far-d)/(far-near)*Mathf.Clamp(dv*.08f,.25f,1.5f);else if(d<near)free[b+c]+=Near*.4f*(1f-(Math.Abs(ds)-reachS)/5f);}}}
   if(f==0){block=99f;for(int r=0;r<rows;r++){int c=Mathf.Clamp(Mathf.RoundToInt((lineAt[r]-lo)/step),0,cols-1);if(free[r*MaxCols+c]>Hit*.11f){block=(r+1)*Tick;break;}}} /* (when the line itself is no longer free) */
   // across it: no more sideways than it can swing over at that speed
   float carry=me.VL;for(int r=0;r<rows;r++){float side=Mathf.Clamp(2.2f+.075f*v_[r],2.6f,5.6f)*Tick;if(r==0)side=Math.Max(side*.6f,.5f);else if(r==1)side*=.85f;int span=Math.Max(1,(int)(side/step+.35f)),b=r*MaxCols,p=b-MaxCols;
    for(int c=0;c<cols;c++){float x=lo+c*step,m=1e9f;int bestQ=0;if(r==0){float d=x-(me.Lat+carry*Tick*.6f);if(d<0f)d=-d;m=d<=side+step*.5f?d*Move:d*Move+(d-side)*30f;}
      else for(int q=-span;q<=span;q++){int j=c+q;if(j<0||j>=cols)continue;float d=(q<0?-q:q)*step,y=cost[p+j]+d*Move+(d>1.2f?(d-1.2f)*.5f:0f);if(y<m){m=y;bestQ=q;}}
      if(stick){int o=(int)(r+gone/Tick+.5f);if(o<rows){float d=x-was[o];m+=(d<0f?-d:d)*Stay/(1f+r*.5f);}} /* (what it has made up its mind about) */
      cost[b+c]=m+free[b+c];from[b+c]=(sbyte)bestQ;}}
   int last=(rows-1)*MaxCols,e0=0;for(int c=1;c<cols;c++)if(cost[last+c]<cost[last+e0])e0=c;float z=cost[last+e0]+cost0;if(z>=enough)return z;
   clear=99f;thread=against=false;int at=e0;for(int r=rows-1;r>=0;r--){int b=r*MaxCols;tmp[r]=lo+at*step;if(free[b+at]>Hit*.1f)clear=(r+1)*Tick;if(keep!=0f&&tmp[r]*keep<-.6f)against=true;at=Mathf.Clamp(at+from[b+at],0,cols-1);}
   // between two of them at once
   for(int r=0;r<rows&&!thread;r++){bool a=false,b=false;for(int k=0;k<Count;k++){float ps=ps_[k*Rows+r],pl=pl_[k*Rows+r];if(Math.Abs(ps-s_[r])>car[k].Long+me.HalfL+2f)continue;float d=pl-tmp[r];if(d>0f&&d<car[k].Half+me.HalfW+1.6f)a=true;else if(d<0f&&d>-car[k].Half-me.HalfW-1.6f)b=true;}thread=a&&b;}
   return z;}
  readonly float[] sure=new float[Rows];float baseS;readonly float[] ps_=new float[Most*Rows],pl_=new float[Most*Rows];
  public void Forget(){had=false;}
 }
}
