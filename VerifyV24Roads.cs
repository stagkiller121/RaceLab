// Offline tests of v24: the closed roads of a legal race (RoadClosure.cs, ClosureShow.cs) and how street racers race (StreetRacers.cs).
using System;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;
using CitiesStreetRacing;
public static partial class VerifyHarmony {
 // A town of streets 1.. between junctions 10..: which streets, which junctions.
 static ClosedPlan Cp(ushort[] course,params ushort[][] town){Dictionary<ushort,KeyValuePair<ushort,ushort>> e=new Dictionary<ushort,KeyValuePair<ushort,ushort>>();foreach(ushort[] t in town)e[t[0]]=new KeyValuePair<ushort,ushort>(t[1],t[2]);
  return ClosedPlan.Make(course,s=>e[s],n=>{List<ushort> l=new List<ushort>();foreach(KeyValuePair<ushort,KeyValuePair<ushort,ushort>> k in e)if(k.Value.Key==n||k.Value.Value==n)l.Add(k.Key);return l;},s=>s<90);}
 static bool CpHas(ClosedPlan p,int seg,int node){foreach(ClosedMouth m in p.Mouths)if(m.Seg==seg&&m.Node==node)return true;return false;}
 static void V24_ClosedPlan(){
  // three streets in a row, a crossroads (4,5) at junction 11, a path (90: no cars) at 12, traffic goes on past the end (6)
  ClosedPlan p=Cp(new ushort[]{1,2,2,3,0,1},new ushort[]{1,10,11},new ushort[]{2,11,12},new ushort[]{3,12,13},new ushort[]{4,11,20},new ushort[]{5,21,11},new ushort[]{90,12,22},new ushort[]{6,13,23});
  Require(p.Segs.Length==3&&p.Through.Length==2&&p.Ends.Length==2,"closed roads: each street of the course once, its junctions, its two ends");
  Require(CpHas(p,4,11)&&CpHas(p,5,11),"closed roads: a barrier across both side streets of the crossroads");
  Require(!CpHas(p,90,12),"closed roads: none across a footpath");
  Require(CpHas(p,3,13)&&!CpHas(p,1,10)&&p.Mouths.Length==3,"closed roads: one across the course's own last street, where traffic goes on; none at a dead end");
  ClosedPlan c=Cp(new ushort[]{1,2,3},new ushort[]{1,10,11},new ushort[]{2,11,12},new ushort[]{3,12,10},new ushort[]{4,10,30},new ushort[]{5,11,31},new ushort[]{6,12,32},new ushort[]{7,30,31});
  Require(c.Through.Length==3&&c.Ends.Length==0&&c.Mouths.Length==3&&CpHas(c,4,10)&&CpHas(c,5,11)&&CpHas(c,6,12),"closed roads: a circuit is shut at every junction, and a street that doesn't touch it stays open");
  ClosedPlan x=Cp(new ushort[]{1,2,3,4},new ushort[]{1,10,11},new ushort[]{2,11,12},new ushort[]{3,12,11},new ushort[]{4,11,13});
  Require(x.Mouths.Length==0,"closed roads: a course that crosses itself has no barrier on its own way");
  float last=99f;bool down=true,can=true;for(float d=60f;d>=0f;d-=1f){float v=RoadClosure.Approach(d,4f);if(v>last)down=false;last=v;if(v*v>2f*4f*Mathf.Max(0f,d)+.01f)can=false;}Require(down&&can&&RoadClosure.Approach(.2f,4f)==0f,"closed roads: whoever comes to a barrier can stop at it");
 }
 static void V24_ClosureSign(){bool[,] a=ClosureSign.Draw("ROAD CLOSED",128,40);int n=0,edge=0;for(int y=0;y<40;y++)for(int x=0;x<128;x++)if(a[x,y]){n++;if(x<2||x>125||y<2||y>37)edge++;}Require(n>120&&n<2000&&edge==0,"closed roads: the sign's words fit on it ("+n+" dots)");
  // E: its spine at the left, its top and foot whole
  bool[,] e=ClosureSign.Draw("E",13,15);int l=99,r=0,b=99,t=0;for(int y=0;y<15;y++)for(int x=0;x<13;x++)if(e[x,y]){l=Math.Min(l,x);r=Math.Max(r,x);b=Math.Min(b,y);t=Math.Max(t,y);}bool spine=true,bars=true;for(int y=b;y<=t;y++)spine&=e[l,y];for(int x=l;x<=r;x++)bars&=e[x,b]&&e[x,t];Require(spine&&bars&&!e[r,(b+t)/2+1],"closed roads: letters the right way round");}
 // The rules of the street racers.
 static void V24_StreetThrottle(){bool e;const float T=60f;
  float even=StreetBook.Throttle(.5f,2,5,0f,30f,T,1f,1f,out e),far=StreetBook.Throttle(.5f,2,5,300f,30f,T,1f,1f,out e);bool eased=e;float back=StreetBook.Throttle(.5f,2,5,-300f,30f,T,1f,1f,out e);
  Require(Mathf.Abs(even-StreetBook.Limit(.5f))<.001f&&far<.7f&&eased&&back>.999f&&!e,"street racers: beside you their own limit, far ahead they ease off, far behind they get it all");
  Require(StreetBook.Limit(0f)<StreetBook.Limit(.5f)&&StreetBook.Limit(1f)<1f,"street racers: the better, the more of the throttle; never all of it");
  Require(StreetBook.Throttle(.5f,0,1,300f,8f,T,1f,1f,out e)>.8f,"street racers: nobody eases off from a standing start");
  bool order=true;for(int r=0;r<5;r++){if(StreetBook.AheadSlot(r,6)<=StreetBook.AheadSlot(r+1,6)||StreetBook.BehindSlot(r,6)>=StreetBook.BehindSlot(r+1,6))order=false;}Require(order,"street racers: the best may be the furthest ahead, the last is waited for the least");
  bool smooth=true;for(int r=0;r<8;r++){float was=-1f;for(float d=-700f;d<700f;d+=1f){float v=StreetBook.Throttle(.5f,r,8,d,30f,T,1f,1f,out e);if(was>=0f&&(v>was+.0001f||was-v>.03f))smooth=false;was=v;if(v<.45f||v>1f)smooth=false;}}Require(smooth,"street racers: from far behind to far ahead always less, and without a jolt");
  Require(StreetBook.Throttle(.5f,2,5,300f,30f,T,0f,1f,out e)==1f&&!e,"street racers: Catch-up at 0 turns it off");
  Require(StreetBook.Throttle(.5f,2,5,300f,30f,T,1f,1.35f,out e)>far&&StreetBook.Throttle(.5f,2,5,300f,30f,T,1f,.75f,out e)<far,"street racers: they wait less for a good player, more for a bad one");
 }
 // Six cars that only differ in how good they are, half an hour's straight: the pack strings out in its order and stays together.
 static void V24_StreetPack(){const int N=6;float[] s=new float[N],v=new float[N],t=new float[N];bool e;for(int i=0;i<N;i++){t[i]=1f;v[i]=10f;}int star=3;float least=1e9f,most=0f;
  for(int step=0;step<4000;step++){for(int i=0;i<N;i++){float want=i==star?.9f:StreetBook.Throttle(1f-i/5f,i,N,s[i]-s[star],v[i],60f,1f,1f,out e);t[i]=Mathf.MoveTowards(t[i],want,.12f);v[i]+=(60f*Mathf.Pow(t[i],.3333f)*(1.02f-i*.008f)-v[i])*.03f;s[i]+=v[i]*CarPhysics.StepSeconds;}if(step>1500){float lo=1e9f,hi=0f;for(int i=0;i<N;i++){lo=Mathf.Min(lo,s[i]);hi=Mathf.Max(hi,s[i]);}least=Mathf.Min(least,hi-lo);most=Mathf.Max(most,hi-lo);}}
  bool order=true;for(int i=0;i+1<N;i++)if(i!=star&&i+1!=star&&s[i]<=s[i+1])order=false;Require(order&&least>40f&&most<520f,"street racers: the pack strings out in order and stays a pack ("+least.ToString("0")+" to "+most.ToString("0")+" m)");}
 static void V24_StreetHabits(){int[] n=new int[8];float shots0=0f,shots1=0f;for(uint k=1;k<=2000;k++){uint h=k*2654435761u;StreetRacer a=StreetBook.Of(h,.8f,1f),b=StreetBook.Of(h,.8f,1f),clean=StreetBook.Of(h,1f,0f);if(a.Habits()!=b.Habits()||a.Shots!=b.Shots){Require(false,"street racers: the same driver races the same way every time");return;}if(clean.Rams||clean.Fishtails||clean.HitsPolice){Require(false,"street racers: a clean driver rams nobody");return;}
   if(a.Blocks)n[0]++;if(a.Rams)n[1]++;if(a.Fishtails)n[2]++;if(a.AvoidTow)n[3]++;if(a.UsesTow)n[4]++;if(a.HitsPolice)n[5]++;if(a.Burnout)n[6]++;if(a.Early)n[7]++;shots1+=StreetBook.Of(h,1f,1f).Shots;shots0+=StreetBook.Of(h,0f,1f).Shots;}
  bool some=true;foreach(int c in n)if(c<200||c>1600)some=false;Require(some,"street racers: every habit is somebody's and nobody has them all ("+string.Join(" ",Array.ConvertAll(n,c=>c.ToString()))+" of 2000)");Require(shots0/2000f<1.2f&&shots1/2000f>3.5f,"street racers: one nitro shot for the weakest, up to four for the best");
  // each habit, where it belongs and only there
  Func<float> half=()=>.5f;StreetSight none=default(StreetSight);Func<float,float,float,StreetSight> at=(gap,side,faster)=>new StreetSight{Any=true,Gap=gap,Side=side,Faster=faster,Reach=4.6f,Wide=1.9f};
  Func<StreetRacer,StreetSight,StreetSight,StreetState> one=(r,s,p)=>StreetBook.Choose(r,s,p,25f,true,10f,half);
  Require(one(new StreetRacer{Blocks=true},at(-12f,1f,2f),none)==StreetState.Block&&one(new StreetRacer{Blocks=true},at(12f,1f,2f),none)==StreetState.Race,"street racers: a blocker blocks whoever comes up behind");
  Require(one(new StreetRacer{Rams=true},at(1f,2.6f,0f),none)==StreetState.Attack&&one(new StreetRacer{Rams=true},at(20f,2.6f,0f),none)==StreetState.Race,"street racers: a rammer goes for the one beside him");
  Require(one(new StreetRacer{Fishtails=true},at(8f,1f,0f),none)==StreetState.Fishtail,"street racers: a tail tapper for the one just ahead");
  Require(one(new StreetRacer{AvoidTow=true},at(-14f,.3f,2f),none)==StreetState.LeaveTow&&one(new StreetRacer{UsesTow=true},at(25f,2f,0f),none)==StreetState.UseTow,"street racers: out of a slipstreamer's way, into somebody's slipstream");
  Require(one(new StreetRacer{HitsPolice=true},none,at(1f,-2.6f,0f))==StreetState.Attack&&one(new StreetRacer(),at(1f,2f,0f),at(1f,-2f,0f))==StreetState.Race,"street racers: only those who dare go for the police; without habits he just races");
  StreetRacer w=new StreetRacer{Rams=true};int swaps=0;StreetState was=StreetState.Race;float busy=0f;for(float t=0f;t<60f;t+=.25f){StreetState z=StreetBook.Choose(w,at(1f,2.6f,0f),none,25f,true,t,half);if(z!=was)swaps++;was=z;if(z!=StreetState.Race)busy+=.25f;}Require(swaps>6&&swaps<40&&busy>8f&&busy<30f,"street racers: at it for a moment, then racing again ("+busy+" s of 60)");
 }
 static void V24_StreetGrade(){float g=StreetBook.Grade;bool a=StreetBook.Adapt;try{StreetBook.Adapt=true;StreetBook.Grade=1f;StreetBook.Forget();for(int i=0;i<9;i++)StreetBook.Result(1,6);Require(Mathf.Abs(StreetBook.Grade-1.35f)<.001f&&StreetBook.Skill(.5f)>.6f,"street racers: harder after every win, up to a point");
   StreetBook.Grade=1f;StreetBook.Forget();StreetBook.Result(6,6);float one=1f-StreetBook.Grade;StreetBook.Result(6,6);float two=1f-one-StreetBook.Grade;Require(two>one+.03f,"street racers: a hand up after losing twice");for(int i=0;i<9;i++)StreetBook.Result(6,6);Require(StreetBook.Grade==.75f&&StreetBook.Skill(0f)==0f,"street racers: but never a walkover");
   StreetBook.Grade=1f;StreetBook.Result(0,6);StreetBook.Result(1,1);StreetBook.Adapt=false;StreetBook.Result(1,6);Require(StreetBook.Grade==1f,"street racers: a race alone, one not run, or the switch off changes nothing");}finally{StreetBook.Grade=g;StreetBook.Adapt=a;StreetBook.Forget();}}
 // The game's own methods the closing holds on to are there, with the names it asks for.
 static void V24_ClosureHooks(){HarmonyLib.Harmony h=new HarmonyLib.Harmony("verify.v24");RoadClosure.Install(h);int n=0;foreach(MethodBase m in h.GetPatchedMethods())n++;h.UnpatchAll("verify.v24");Require(n>=6,"closed roads: hooked into the game ("+n+" places)");
  Require(typeof(NetSegment.Flags2).IsEnum&&Enum.IsDefined(typeof(NetSegment.Flags2),"EventClosed")&&Enum.IsDefined(typeof(NetNode.Flags2),"EventClosed"),"closed roads: the game's own marks");}
}
