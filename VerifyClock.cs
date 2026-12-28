using System;
using System.Collections.Generic;
using System.Reflection;
using CitiesStreetRacing;
using UnityEngine;
// v20.1: what was made lighter after "the game stutters any time I drive", and the record of how smoothly racer mode runs.
public static partial class VerifyHarmony {
 static void V20_ClockRecord(){double t=5;long mem=100L<<20;int gc=7;RmClock c=new RmClock(()=>t,()=>mem,()=>gc);List<string> lines=new List<string>();
  // 16 ms frames: 4 ms minds, 12 ms outside; one MB made by the minds in each; a clean-up of 0.4 s every 50th; the last quarter in the air
  c.Mark(RmWork.Minds);Require(c.Frame(false)==null,"clock: the first frame writes nothing");c.About="here";
  for(int i=1;i<=1200;i++){c.Mark(RmWork.Minds);t+=.004;mem+=1<<20;c.Mark(RmWork.Others);if(i%50==0){t+=.4;mem-=50L<<20;gc++;}t+=.012;string l=c.Frame(i%4==0);if(l!=null)lines.Add(l);}
  Require(lines.Count==1,"clock: one line in 20 s of driving ("+lines.Count+")");string s=lines[0];
  Require(s.Contains("on the ground")&&s.Contains("in the air")&&s.Contains("clean-ups")&&s.Contains("longest frame 416 ms")&&s.Contains("; here; "),"clock: "+s);
  Require(s.Contains("Minds 4.00 (4) ")&&!s.Contains("Minds 4.00 (4) 0.0")&&s.Contains("City 0.00 (0) 0.0"),"clock: each part has its own time and memory");
  // stops: what lies between isn't counted, what came before is kept
  t=0;RmClock d=new RmClock(()=>t,()=>mem,()=>gc);string x=null;int rounds=0;while(x==null&&rounds<200){rounds++;d.Frame(false);t+=.25;x=d.Frame(false);d.Stop();t+=500;}
  Require(rounds==80&&x!=null&&x.Contains("on the ground 20.0 s")&&x.Contains("longest frame 250 ms"),"clock: a pause is nobody's frame, and 80 short drives make one line ("+rounds+")");
  for(int k=0;k<20;k++){d.Frame(true);t+=.25;}x=d.Finish();Require(x!=null&&x.Contains("in the air 4.")&&!x.Contains("on the ground")&&d.Finish()==null,"clock: leaving writes the rest, once");}
 // The street map, drawn as it was before v20.1.
 static void OldLine(Color32[] px,byte[] inside,RmMap map,float scale,Vector3 a,Vector3 b,float width,Color32 c){int N=RmMap.N;Vector2 p=map.To(a),q=map.To(b);float r=Mathf.Max(1f,width*scale*.5f),dx=q.x-p.x,dy=q.y-p.y,l2=dx*dx+dy*dy;
  for(int j=0;j<N;j++)for(int i=0;i<N;i++){float fx=i+.5f-p.x,fy=j+.5f-p.y,t=l2>1e-6f?Mathf.Clamp01((fx*dx+fy*dy)/l2):0f,ex=fx-dx*t,ey=fy-dy*t,cover=r+.5f-Mathf.Sqrt(ex*ex+ey*ey);int at=j*N+i;byte o=inside[at];if(o==0||cover<=0f)continue;int k=cover>=1f?256:(int)(cover*256f);Color32 d=px[at];d.r=(byte)(d.r+((c.r-d.r)*k>>8));d.g=(byte)(d.g+((c.g-d.g)*k>>8));d.b=(byte)(d.b+((c.b-d.b)*k>>8));int al=c.a*o/255;if(al>d.a)d.a=(byte)(d.a+((al-d.a)*k>>8));px[at]=d;}}
 static void V20_ClockMap(){int N=RmMap.N;RmMap m=new RmMap();byte[] inside=(byte[])typeof(RmMap).GetField("inside",BindingFlags.Instance|BindingFlags.NonPublic).GetValue(m);System.Random r=new System.Random(4);Func<float> f=()=>(float)r.NextDouble();int most=0,off=0;
  for(int turn=0;turn<6;turn++){float reach=190f+f()*110f;m.Begin(new Vector3(20f,0f,-30f),f()*6.28f,reach);Color32[] old=(Color32[])m.All.Clone();for(int k=0;k<25;k++){Vector3 a=new Vector3(f()*700f-350f,0f,f()*700f-350f),b=k==0?a:a+new Vector3(f()*300f-150f,0f,f()*300f-150f);if(k==1)b.z=a.z;Color32 c=new Color32((byte)r.Next(256),(byte)r.Next(256),(byte)r.Next(256),(byte)(k%5==0?140:255));float w=4f+f()*20f;m.Line(a,b,w,c);OldLine(old,inside,m,N*.5f/reach,a,b,w,c);}
   for(int i=0;i<old.Length;i++){Color32 x=old[i],y=m.All[i];int e=Math.Max(Math.Max(Math.Abs(x.r-y.r),Math.Abs(x.g-y.g)),Math.Max(Math.Abs(x.b-y.b),Math.Abs(x.a-y.a)));most=Math.Max(most,e);if(e>2)off++;}}
  Require(off<40,"map: the same picture as before, made faster (at most "+most+" of 255 apart, "+off+" of "+6*N*N+" dots by more than 2)");
  RmRoad s=new RmRoad{Half=8,Kerb=6,C=new[]{Vector3.zero,new Vector3(50,3,50),new Vector3(100,0,100)}};s.Bound();RmRoad u=new RmRoad{Half=8,Kerb=6,C=new[]{Vector3.zero,new Vector3(50,0,54),new Vector3(100,0,100)}};u.Bound();Require(s.Straight&&!u.Straight,"map: a straight street is one line, a bent one isn't");}
 // No way to where the player is: the search (all through the city) isn't made again in every frame.
 static void V20_ClockPolice(){const int N=9;const float D=120f;RmGraph g=new RmGraph();Dictionary<ushort,RmRoad> roads=new Dictionary<ushort,RmRoad>();for(int z=0;z<N;z++)for(int x=0;x<N;x++)g.Add(new Vector3(x*D,0,z*D));ushort id=1;Action<int,int> street=(a,b)=>{RmRoad q=new RmRoad{Seg=id,Half=8,Kerb=6,Drive=true,C=new[]{g.P[a],g.P[b]}};q.Bound();roads[id]=q;g.Join(a,b,id++,(g.P[a]-g.P[b]).magnitude,8f);};
  for(int z=0;z<N;z++)for(int x=0;x<N;x++){if(x+1<N)street(z*N+x,z*N+x+1);if(z+1<N)street(z*N+x,(z+1)*N+x);}int i0=g.Add(new Vector3(1500f,0f,480f)),i1=g.Add(new Vector3(1620f,0f,480f));street(i0,i1); // an island
  FieldInfo turn=typeof(RmGraph).GetField("turn",BindingFlags.Instance|BindingFlags.NonPublic);RmWorld w=new RmWorld();RmCar me=RmNew(CarType.Tuner);me.Put(new Vector3(1560f,0f,480f),0f);RmCar c=RmNew(CarType.Police);c.Put(new Vector3(500f,0f,480f),Mathf.PI*.5f);
  CopMind m=new CopMind(c,new RmDriver(c,3){Skill=.85f,Cop=true},5,()=>g,q=>roads[q]);RmTrail trail=new RmTrail();trail.Put(me.P,0f);List<RmDriver.Block> none=new List<RmDriver.Block>();int was=(int)turn.GetValue(g);
  for(int k=0;k<240;k++){RmInput i=m.Think(1f/60f,me,trail,2,true,me.P,none);c.Step(i,w,1f/60f);if(!Finite(c))Fail("police: no way there, and a number that isn't one");}int made=(int)turn.GetValue(g)-was;
  Require(made<=16,"police: no way to the player - searched "+made+" times in 4 s, not in every frame");
  // a blind alley, on patrol
  RmGraph h=new RmGraph();h.Add(Vector3.zero);h.Add(new Vector3(0,0,60));roads.Clear();id=1;{RmRoad q=new RmRoad{Seg=1,Half=8,Kerb=6,Drive=true,C=new[]{h.P[0],h.P[1]}};q.Bound();roads[1]=q;h.Join(0,1,1,60f,8f);}c=RmNew(CarType.Police);c.Put(new Vector3(2,0,20),0f);m=new CopMind(c,new RmDriver(c,3){Skill=.85f,Cop=true},5,()=>h,q=>roads[q]);
  for(int k=0;k<1200;k++){RmInput i=m.Idle(1f/60f,none,12f);c.Step(i,w,1f/60f);if(!Finite(c))Fail("police: blind alley");}Require(c.Speed<14f&&Math.Abs(c.P.x)<60f&&c.P.z>-80f&&c.P.z<140f,"police: on patrol in a blind alley it stays about ("+c.P+")");}
 static void V20_ClockTrail(){ // a slope, by even and by uneven frames
  float even=0f,odd=0f,t=0f;for(int k=0;k<120;k++)even=RmMath.Trail(even,k*.1f,(k+1)*.1f,14f,1f/60f);System.Random r=new System.Random(2);float at=0f;while(t<2f-1e-4f){float dt=Math.Min(2f-t,.002f+(float)r.NextDouble()*.09f),to=at+dt*6f;odd=RmMath.Trail(odd,at,to,14f,dt);at=to;t+=dt;}
  Require(Math.Abs(even-odd)<.01f&&even<12f&&even>11f,"camera: as high on a slope whatever the frames ("+even.ToString("0.000")+", "+odd.ToString("0.000")+")");Require(RmMath.Trail(3f,1f,2f,14f,0f)==3f,"camera: no time, no move");}
}
