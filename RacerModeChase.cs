using System;
using System.Collections.Generic;
using UnityEngine;
namespace CitiesStreetRacing {
 // Racer mode: how a police car chases (v20). It follows the chased car's own track and the units share out the work.
 // Plain maths, no engine calls: VerifyPolice.cs drives it offline.
 public enum CopRole {Tail,Left,Right,Head}
 // Where the chased car has been: a point every 4 m, with how fast it was going there. What it drove, a police car can drive.
 public sealed class RmTrail {
  public const int Size=96;public readonly Vector3[] P=new Vector3[Size];public readonly float[] U=new float[Size];public int Count; // Count: points ever put down
  // (a jump - put back on the road, or out of sight for a while - starts a new track: nobody follows the old one across the houses)
  public void Put(Vector3 p,float u){if(Count>0){float d=(p-P[(Count-1)%Size]).sqrMagnitude;if(d<16f)return;if(d>900f)Count=0;}P[Count%Size]=p;U[Count%Size]=u;Count++;}
  public int First{get{return Math.Max(0,Count-Size);}}public Vector3 At(int i){return P[i%Size];}public float Fast(int i){return U[i%Size];}
  // How the track bends at point i (1/m, + right), over 16 m of it (0 where there is not enough of it yet).
  public float Bend(int i){int k=i-2<First?1:2;if(i-k<First||i+k>=Count)return 0f;Vector3 a=P[(i-k)%Size],m=P[i%Size],b=P[(i+k)%Size];float x0=m.x-a.x,z0=m.z-a.z,x1=b.x-m.x,z1=b.z-m.z,l0=Mathf.Sqrt(x0*x0+z0*z0),l1=Mathf.Sqrt(x1*x1+z1*z1);return l0<1f||l1<1f?0f:Mathf.Clamp(Mathf.Atan2(x1*z0-z1*x0,x0*x1+z0*z1)*2f/(l0+l1),-.3f,.3f);}
  // Where p is beside the track, from point i on: metres to its right, and the way the track runs there (false: at its end).
  public bool Beside(Vector3 p,int i,out float lat,out float way){lat=way=0f;for(int k=Math.Max(First,i-1);k<=i&&k+1<Count;k++){Vector3 a=P[k%Size],b=P[(k+1)%Size];float x=b.x-a.x,z=b.z-a.z,l=Mathf.Sqrt(x*x+z*z);if(l<1f)continue;float t=((p.x-a.x)*x+(p.z-a.z)*z)/(l*l);if(t>1f&&k<i)continue;lat=((p.x-a.x)*z-(p.z-a.z)*x)/l;way=Mathf.Atan2(x,z)+Bend(k)*(t-.5f)*l;return true;}return false;}
  public int Near(Vector3 p,float most,int from){int b=-1;float bd=most*most;for(int i=Math.Max(First,from);i<Count;i++){float d=(P[i%Size]-p).sqrMagnitude;if(d<=bd){bd=d;b=i;}}return b;}
 }
 // One unit at the wheel. Near the chased car it does its share (tail, sides, head); on its track it follows that; sent
 // ahead it rolls on down its street until the other comes up from behind; otherwise it takes the streets to it (RmDriver).
 // It is never put somewhere else for being to the side of its way; Lost only when it really can't get on.
 public sealed class CopMind {
  public readonly RmCar Car;public readonly RmDriver Driver;public CopRole Role;public bool Lead,Lost,Pushing,Box;public int Nerve;public int At=-1;public string State="";
  readonly Func<RmGraph> graph;readonly Func<ushort,RmRoad> road;readonly System.Random r;float wayAt,askAt,stuck,back,backSteer,tryFor,rest,farther,lastD=1e9f;int backs;bool led;
  readonly BrDodge dodge=new BrDodge();
  public CopMind(RmCar c,RmDriver d,int seed,Func<RmGraph> g,Func<ushort,RmRoad> streets){Car=c;Driver=d;graph=g;road=streets;r=new System.Random(seed);}
  public void Reset(){Lost=false;Driver.Path=null;Driver.Chase=false;wayAt=askAt=0f;led=false;At=-1;backs=0;stuck=back=0f;Pushing=false;}

  // t: the chased car; level 1-5; known: a unit sees it (otherwise they look where it was last seen: goal).
  public RmInput Think(float dt,RmCar t,RmTrail trail,int level,bool known,Vector3 goal,List<RmDriver.Block> bl){RmCar c=Car;level=Math.Max(1,Math.Min(5,level+Nerve));Driver.Turns=false;float u=Math.Max(0f,c.U);Vector3 d=t.P-c.P;float dy=d.y;d.y=0f;float dist=d.magnitude;rest-=dt;askAt-=dt;Pushing=false;
   if(back>0f)return Backing(dt);
   int near=trail==null?-1:trail.Near(c.P,At>=0?14f:9f,At<0?0:At-3);At=near;
   Vector3 f=t.Speed>3f?t.V/Math.Max(.1f,t.Speed):t.Forward;f.y=0f;Vector3 rt=new Vector3(f.z,0f,-f.x);float along=Vector3.Dot(-d,f),across=Vector3.Dot(-d,rt); // where the unit is, seen from the chased car
   Vector3 aim;float v,held=float.NaN;
   if(known&&Math.Abs(dy)<4f&&dist<30f&&along>-26f&&Math.Abs(across)<9f&&!(along>14f&&Vector3.Dot(c.Forward,f)<0f)){State="close";led=false;Lead=false;
    float side=Role==CopRole.Left?-1f:Role==CopRole.Right?1f:across<0f?-1f:1f,time=Mathf.Clamp(dist/Math.Max(12f,u),.08f,.6f);Vector3 at=t.P+t.V*time;
    if(t.Speed<9f){ // box it in: one across the nose, one each side, one behind
     aim=at+(Role==CopRole.Head?f*5.6f:Role==CopRole.Tail?f*-5.6f:rt*(side*(across*side<2f?3.2f:2.7f))+f*(along<-3f&&across*side<2f?-4.6f:0f));float left=Flat(aim-c.P);v=left<1.6f?t.Speed:Math.Min(t.Speed+1f+left*.7f,14f);if(dist<6.5f)v=Math.Min(v,t.Speed+2.5f);} // (round its tail to come alongside, and gently: it is stopped, not rammed)
    else if(Box){float a_,x_;RmRolling.Want(Role,along,across,t.Speed,level,out a_,out x_,out v);aim=at+f*a_+rt*x_;} // v25: a rolling roadblock, everybody at their place
    else if(Role==CopRole.Head&&along>0f){aim=at+f*7f;v=Math.Max(4f,t.Speed-3f-level*.5f);} // ahead of it: get in its way and slow down
    else if(level<2||Role==CopRole.Tail&&level<4){aim=Role==CopRole.Left||Role==CopRole.Right?at-f*3.4f+rt*(side*2.7f):at-f*6f;float want=Role==CopRole.Left||Role==CopRole.Right?3.4f:6.5f;v=t.Speed+Mathf.Clamp((-along-want)*.7f,-5f,12f);} // no faster than what it follows
    else{ // up beside its tail, then into it
     bool there=along>-4.2f&&along<.6f&&Math.Abs(across)>1f&&Math.Abs(across)<3.4f;
     if(rest<=0f&&there){Pushing=true;aim=at-f*.6f-rt*(Mathf.Sign(across)*1.6f);tryFor+=dt;if(tryFor>1.1f){tryFor=0f;rest=level>=4?2.2f:4f;}}
     else{tryFor=0f;aim=at-f*1.6f+rt*(side*2.35f);}
     v=t.Speed+(Pushing?1.5f:Mathf.Clamp((-along-1.6f)*.8f,-5f,13f));}}
   else if(At>=0){State="trail";led=false;Lead=false;int ahead=At;float look=6f+u*.42f,run=0f;while(ahead<trail.Count-1&&run<look){run+=(trail.At(ahead+1)-trail.At(ahead)).magnitude;ahead++;}aim=trail.At(ahead);
    if(ahead>trail.First){Vector3 way=trail.At(ahead)-trail.At(ahead-1);way.y=0f;way.Normalize();aim+=new Vector3(way.z,0f,-way.x)*(Role==CopRole.Left?-1.2f:Role==CopRole.Right?1.2f:0f);}
    // it may take each stretch a little faster than the other car did, and has to brake for the bends it braked for
    v=99f;float s=0f,late=Mathf.Clamp01((dist-25f)/50f);for(int i=At;i<trail.Count;i++){if(i>At)s+=(trail.At(i)-trail.At(i-1)).magnitude;float m=trail.Fast(i)*(1.05f+.13f*late*c.Hold)+1.5f+3f*late*c.Hold;v=Math.Min(v,Mathf.Sqrt(m*m+2f*c.S.Brake*c.Hold*(.6f+.2f*late)*s));if(s>120f)break;}if(v>30f)v+=3f+9f*late;
    // (on the track itself, not across the inside of its bends; and no faster than its own tyres hold there)
    {float lat,way,off=Role==CopRole.Left?-1.2f:Role==CopRole.Right?1.2f:0f,grip=c.S.Grip*c.Hold;s=0f;for(int i=At;i<trail.Count-1&&s<90f;i++){if(i>At)s+=4f;float k=Math.Abs(trail.Bend(i));if(k>.008f)v=Math.Min(v,Mathf.Sqrt(grip*.93f/k+2f*c.S.Brake*c.Hold*.6f*s));}
     if(trail.Count-1-At>3&&trail.Beside(c.P,At,out lat,out way)&&Math.Abs(lat)<7f){float D=Mathf.Clamp(4.5f+.22f*u,5f,19f),ey=lat-off,chi=RmMath.Wrap((c.Speed>4f?Mathf.Atan2(c.V.x,c.V.z):c.Yaw)-way),steep=1.8f*D*Mathf.Sqrt(16f*Math.Abs(ey))/Math.Max(u,8f);ey=Mathf.Clamp(ey,-steep,steep);if(Math.Abs(chi)<1f)held=u*trail.Bend(At+1+(int)(u*.03f))-Math.Max(u,2f)*(ey/(D*D)+1.8f/D*Mathf.Sin(chi));}}
    if(!known&&trail.Count-1-At<4)v=Math.Min(v,12f);} // (the end of the track: it looks about)
   else if(Lead&&known&&Math.Abs(across)<16f&&(along>8f&&dist<330f||dist<60f)&&Vector3.Dot(c.Forward,f)>-.3f&&farther<2.5f){State="lead";
    if(!led||Driver.Path==null||askAt<=0f&&Driver.Along>Driver.Path.Length-70f){askAt=.6f;RmPath p=Ahead();if(p==null){Lead=false;return new RmInput{Brake=.5f};}led=true;Driver.Chase=false;Driver.Take(p);}
    farther=dist>lastD?farther+dt:Math.Max(0f,farther-dt);lastD=dist;return Watch(Drive(dt,bl,Mathf.Lerp(t.Speed*.95f,t.Speed*.35f,(dist-30f)/150f)),dt);}
   else return Watch(Way(dt,goal,bl,known&&along>25f&&dist>45f&&Flat(goal-c.P)<45f?9f:99f),dt); /* (there before it: slowly, until it comes) */
   // round what is in the way of the point (not beside the chased car: there it goes by feel, below)
   bool round=!Pushing&&bl.Count>0&&(aim-c.P).sqrMagnitude>81f;if(round){dodge.Begin();for(int k=0;k<bl.Count;k++){Vector3 e=bl[k].P-c.P;if(Math.Abs(e.y)>4f)continue;float a=Vector3.Dot(e,c.Forward);if(a>6f+1.8f*u)continue;Vector3 fo=bl[k].F;float turn=fo.sqrMagnitude>.1f?Math.Abs(Vector3.Dot(fo,c.Right)):0f,wide=bl[k].Half+(bl[k].Long-bl[k].Half)*turn;dodge.Add(a,Vector3.Dot(e,c.Right),Vector3.Dot(bl[k].V,c.Forward),Vector3.Dot(bl[k].V,c.Right),wide,bl[k].Long);}
    Vector3 go=aim-c.P;go.y=0f;float by,ax=Vector3.Dot(go,c.Right),az=Vector3.Dot(go,c.Forward);v=Math.Min(v,dodge.Pick(u,c.HalfWidth,ax,az,c.S.Brake*c.Hold,out by));aim+=c.Right*by;if(!float.IsNaN(held)){float D=Mathf.Clamp(4.5f+.22f*u,5f,19f);held+=Mathf.Clamp(u*by/(D*D),-.6f,.6f);}}
   // drive at the point
   RmInput n=new RmInput();Vector3 to=aim-c.P;to.y=0f;float far=Math.Max(3f,to.magnitude),ang=RmMath.Wrap(Mathf.Atan2(to.x,to.z)-c.Yaw);
   float need=Math.Abs(ang)>1.3f?Mathf.Sign(ang)*3f:2f*Math.Max(u,4f)*Mathf.Sin(ang)/far,most=Math.Max(.05f,Math.Min(Math.Max(u,2f)/c.S.Radius,c.S.Grip*c.Hold/Math.Max(u,2f)));if(!float.IsNaN(held))need=held;n.Steer=Mathf.Clamp((need+.2f*(need-c.YawRate))/most,-1f,1f);
   float can=Math.Abs(ang)>1f?10f:Mathf.Sqrt(c.S.Grip*c.Hold*far/Math.Max(.05f,2f*Math.Abs(Mathf.Sin(ang))));v=Math.Min(v,Math.Max(7f,can));
   // able to stop behind it, should it brake (no ramming from behind)
   if(!Pushing&&Math.Abs(dy)<4f){float before=Vector3.Dot(d,c.Forward),off=Math.Abs(Vector3.Dot(d,c.Right));if(before>3f&&off<2.3f){float ut=Math.Max(0f,Vector3.Dot(t.V,c.Forward));v=Math.Min(v,Mathf.Sqrt(ut*ut+2f*c.S.Brake*c.Hold*.65f*Math.Max(0f,before-5.2f)));}}
   // round what stands in the way (the chased car isn't among it)
   if(!Pushing&&!round)for(int k=0;k<bl.Count;k++){Vector3 e=bl[k].P-c.P;if(Math.Abs(e.y)>4f)continue;float a=Vector3.Dot(e,c.Forward),x=Vector3.Dot(e,c.Right),vo=Vector3.Dot(bl[k].V,c.Forward);if(a<1f||a>6f+u*1.1f)continue;float close=Math.Max(1f,u-vo),tt=a/close;if(tt>1.4f)continue;x+=Vector3.Dot(bl[k].V,c.Right)*tt;float room=bl[k].Half+c.HalfWidth+.35f;if(Math.Abs(x)<room){n.Steer=Mathf.Clamp(n.Steer-(x<0f?-1f:1f)*(1f-Math.Abs(x)/room)*(1.5f-tt),-1f,1f);if(tt<.7f)v=Math.Min(v,Math.Max(vo,u-6f));}}
   Pace(ref n,u,v);return Watch(n,dt);}

  // v27: to a place, by the streets, as fast as it can; the last stretch straight at it. (nobody to catch: the games without a line)
  Vector3 goalWas=new Vector3(0f,-9e3f,0f);float onAt,onFor;int onNot; // how far along its way it was, and since when
  public RmInput Go(float dt,Vector3 goal,List<RmDriver.Block> bl){Pushing=false;Lead=false;At=-1;Driver.Turns=true;if(back>0f)return Backing(dt);if((goal-goalWas).sqrMagnitude>25f||wayAt>99f&&Driver.Path!=null&&Driver.Along>Driver.Path.Length-2f){goalWas=goal;wayAt=0f;}float far=Flat(goal-Car.P);
   if(far<34f&&Math.Abs(goal.y-Car.P.y)<5f&&(Driver.Path==null||Driver.Along>Driver.Path.Length-40f)){State="there";led=false;Driver.Chase=true;Driver.Prey=goal;wayAt=0f;return Watch(Drive(dt,bl,99f),dt);}
   bool look=wayAt-dt<=0f;RmInput i=Way(dt,goal,bl,99f);if(look&&wayAt>0f&&Driver.Path!=null&&!Driver.Chase){wayAt=1e6f;onAt=Driver.Along;onFor=0f;} /* (the place stands still: it keeps to the way it has chosen until it has lost it, or it would dither between two that are as long) */if(wayAt>99f&&(onFor+=dt)>2.4f){if(Driver.Along>=onAt+9f)onNot=0;else{wayAt=0f;if(++onNot>=4){onNot=0;Lost=true;}} /* (four times running: it is where it can't get out of) */onAt=Driver.Along;onFor=0f;} /* (no farther along: another way, from how it stands now) */return Watch(i,dt);}

  // Nobody to chase: it drives on, no faster than `most`.
  public RmInput Idle(float dt,List<RmDriver.Block> bl,float most){State="idle";Pushing=false;Lead=false;At=-1;if(back>0f)return Backing(dt);askAt-=dt;bool none=!led||Driver.Path==null;if(askAt<=0f&&(none||Driver.Along>Driver.Path.Length-20f)){askAt=.6f;RmPath p=Ahead();none=p==null; /* (in a blind alley the next way is as short: not asked for in every frame) */if(p==null)return new RmInput{Brake=Car.Speed>.5f?.4f:0f,Hand=Car.Speed<=.5f};led=true;Driver.Chase=false;Driver.Take(p);}if(none)return new RmInput{Brake=Car.Speed>.5f?.4f:0f,Hand=Car.Speed<=.5f};return Watch(Drive(dt,bl,most),dt);}

  void Pace(ref RmInput n,float u,float v){if(u<v-1f)n.Throttle=1f;else if(u<v)n.Throttle=.45f;else if(u>v+1.2f)n.Brake=Mathf.Clamp01((u-v)/5f);if(Car.Reverse){n.Throttle=1f;n.Brake=0f;}}
  RmInput Drive(float dt,List<RmDriver.Block> bl,float most){RmInput i=Driver.Think(dt,bl,true);if(Driver.Lost){Driver.Lost=false;wayAt=0f;}float u=Math.Max(0f,Car.U);i.Nitro=false;if(u>most){i.Throttle=0f;i.Hand=false;if(u>most+1.5f)i.Brake=Mathf.Clamp01((u-most)/6f);}return i;}
  RmInput Way(float dt,Vector3 goal,List<RmDriver.Block> bl,float most){State="route";led=false;wayAt-=dt;if(wayAt<=0f){/* (nor when there was no way: that search goes through the whole city) */wayAt=1.6f+(float)r.NextDouble()*.6f;RmPath p=To(goal);Driver.Chase=p==null;if(p!=null)Driver.Take(p);}Driver.Prey=goal;return Drive(dt,bl,most);}
  // It pushes and doesn't move: back off, the nose swinging the way it wants to go. Four times running: it is stuck for good.
  RmInput Watch(RmInput i,float dt){float u=Car.U;stuck=Car.Grounded&&Math.Abs(u)<1.5f&&i.Throttle>.4f&&!Pushing?stuck+dt:Math.Max(0f,stuck-dt);if(stuck>.7f){stuck=0f;back=1.1f;backSteer=i.Steer>0f?-1f:i.Steer<0f?1f:0f;if(++backs>3){backs=0;Lost=true;}}if(u>8f)backs=0;return i;}
  RmInput Backing(float dt){back-=dt;return new RmInput{Brake=1f,Steer=backSteer};}
  static float Flat(Vector3 v){return Mathf.Sqrt(v.x*v.x+v.z*v.z);}

  // The street it is on, as the way out of its near end (false: it isn't on one).
  static bool On(RmGraph g,Func<ushort,RmRoad> road,RmCar c,out RmGraph.Edge on,out int from){on=default(RmGraph.Edge);from=-1;float bd=99f;Vector3 p=c.P,f=c.Speed>4f?c.V:c.Forward;for(int i=0;i<g.P.Count;i++){float x=g.P[i].x-p.x,z=g.P[i].z-p.z;float x2=x*x+z*z;if(x2>420f*420f)continue;List<RmGraph.Edge> o=g.Out[i];for(int q=0;q<o.Count;q++){if(x2>160f*160f&&x2>(o[q].Len+10f)*(o[q].Len+10f))continue;Vector3 w=g.P[o[q].To]-g.P[i];if(w.x*f.x+w.z*f.z<0f)continue;RmRoad s=road(o[q].Seg);int k;float t,lat;if(s==null||s.C==null||!s.Find(p.x,p.z,out k,out t,out lat))continue;float off=Math.Abs(lat)+4f*Math.Max(0f,Math.Abs(Mathf.Lerp(s.C[k].y,s.C[k+1].y,t)-p.y)-2f);if(off<bd){bd=off;on=o[q];from=i;}}}return from>=0;}
  // Straight on: this street and the straightest ones after it.
  RmPath Ahead(){return Straight(graph(),road,Car,RmHooks.Side);}
  public static RmPath Straight(RmGraph g,Func<ushort,RmRoad> road,RmCar c,float side){RmGraph.Edge e;int n;if(g==null||!On(g,road,c,out e,out n))return null;List<RmGraph.Edge> way=new List<RmGraph.Edge>{e};Vector3 d=(g.P[e.To]-g.P[n]).normalized;n=e.To;
   for(int k=0;k<5;k++){List<RmGraph.Edge> o=g.Out[n];int b=-1;float bs=-2f;for(int q=0;q<o.Count;q++){if(o[q].Shut||o[q].Seg==way[way.Count-1].Seg)continue;float x=Vector3.Dot((g.P[o[q].To]-g.P[n]).normalized,d)-(o[q].Against?.4f:0f);if(x>bs){bs=x;b=q;}}if(b<0)break;d=(g.P[o[b].To]-g.P[n]).normalized;way.Add(o[b]);n=o[b].To;}
   return RmPath.Along(way,road,side);}
  // The streets to a place: on along its own street or, where that is much shorter, round in the road and back.
  RmPath To(Vector3 goal){RmGraph g=graph();if(g==null)return null;int b=g.Nearest(goal),from;if(b<0)return null;RmGraph.Edge e;List<RmGraph.Edge> way=new List<RmGraph.Edge>();
   if(!On(g,road,Car,out e,out from)){int a=g.Nearest(Car.P+Car.Forward*18f);return a>=0&&a!=b&&g.Way(a,b,way,(goal-Car.P).magnitude*3f+7000f)?RmPath.Along(way,road,0f):null;}
   int to=e.To;Vector3 f=Car.Forward;float on=Vector3.Dot(g.P[to]-Car.P,f),back=e.Len-on;way.Add(e);float most=(g.P[b]-Car.P).magnitude*3f+7000f;if(!g.Way(to,b,way,most))return null;
   float l=on;for(int i=1;i<way.Count;i++)l+=way[i].Len;
   if(way.Count>1&&way[1].Seg==e.Seg||l>back+60f){RmGraph.Edge turn=default(RmGraph.Edge);foreach(RmGraph.Edge o in g.Out[to])if(o.Seg==e.Seg&&o.To==from)turn=o;List<RmGraph.Edge> w=new List<RmGraph.Edge>{turn};if(turn.Seg!=0&&g.Way(from,b,w,most)){float m=back+45f;for(int i=1;i<w.Count;i++)m+=w[i].Len;if(m<l)way=w;}}
   return RmPath.Along(way,road,0f);}

  // Two units never on the same job: the nearest behind keeps on its tail, the next two take the sides, one that is ahead stays ahead.
  public static void Share(List<CopMind> units,RmCar t){Vector3 f=t.Forward;units.Sort((a,b)=>(a.Car.P-t.P).sqrMagnitude.CompareTo((b.Car.P-t.P).sqrMagnitude));bool tail=false,left=false,right=false,head=false;
   foreach(CopMind m in units){Vector3 d=m.Car.P-t.P;float a=Vector3.Dot(d,f),x=Vector3.Dot(d,t.Right);if(!head&&a>3f){m.Role=CopRole.Head;head=true;}else if(units.Count>1&&!left&&(x<0f||right)&&(tail||units.Count>2||a>-7f)){m.Role=CopRole.Left;left=true;}else if(units.Count>1&&!right&&(tail||units.Count>2||a>-7f)){m.Role=CopRole.Right;right=true;}else{m.Role=CopRole.Tail;tail=true;}}}
 }
}
