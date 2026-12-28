using System;
using System.Collections.Generic;
using UnityEngine;
namespace CitiesStreetRacing {
 // Racer mode: a person who has been knocked over (v20; user: "make it to where you can also hit pedestrians and they
 // ragdoll"). Plain maths, no engine calls: VerifyPeople.cs drives it offline. The city's side of it - who is hit, their
 // body, getting up again - is in RacerModePeople.cs.
 // RmMath's little helpers for turning things (Unity's own LookRotation and FromToRotation are engine calls).
 public static class RmTurn {
  public static Vector3 Unit(Vector3 v,Vector3 or){float m=v.magnitude;return m<1e-5f||!RmMath.Ok(m)?or:v/m;}
  public static Quaternion Inv(Quaternion q){return new Quaternion(-q.x,-q.y,-q.z,q.w);}
  // The shortest turn from one direction to another (both of length 1).
  public static Quaternion Swing(Vector3 a,Vector3 b){float d=Vector3.Dot(a,b);if(d<-.9999f){Vector3 n=Unit(Vector3.Cross(a,Math.Abs(a.x)<.9f?Vector3.right:Vector3.up),Vector3.up);return new Quaternion(n.x,n.y,n.z,0f);}Vector3 c=Vector3.Cross(a,b);return RmMath.Norm(new Quaternion(c.x,c.y,c.z,1f+d));}
  // Facing f, its top as near to `up` as that allows.
  public static Quaternion Frame(Vector3 f,Vector3 up){f=Unit(f,Vector3.forward);Vector3 r=Unit(Vector3.Cross(up,f),Vector3.right),u=Vector3.Cross(f,r);float t=r.x+u.y+f.z,s;
   if(t>0f){s=Mathf.Sqrt(t+1f)*2f;return RmMath.Norm(new Quaternion((u.z-f.y)/s,(f.x-r.z)/s,(r.y-u.x)/s,.25f*s));}
   if(r.x>u.y&&r.x>f.z){s=Mathf.Sqrt(Math.Max(1e-6f,1f+r.x-u.y-f.z))*2f;return RmMath.Norm(new Quaternion(.25f*s,(u.x+r.y)/s,(f.x+r.z)/s,(u.z-f.y)/s));}
   if(u.y>f.z){s=Mathf.Sqrt(Math.Max(1e-6f,1f+u.y-r.x-f.z))*2f;return RmMath.Norm(new Quaternion((u.x+r.y)/s,.25f*s,(f.y+u.z)/s,(f.x-r.z)/s));}
   s=Mathf.Sqrt(Math.Max(1e-6f,1f+f.z-r.x-u.y))*2f;return RmMath.Norm(new Quaternion((f.x+r.z)/s,(f.y+u.z)/s,.25f*s,(r.y-u.x)/s));}
 }

 // Thirteen weights joined by rods: head, shoulders, elbows, hands, hips, knees, feet. Fixed steps of 1/120 s; the lengths
 // come from the pose it starts in, so it fits every size of person.
 public sealed class RmDoll {
  public const int N=13,Head=0,ShL=1,ShR=2,ElL=3,ElR=4,HaL=5,HaR=6,HiL=7,HiR=8,KnL=9,KnR=10,FoL=11,FoR=12;public const float H=1f/120f,TooLong=6f,Pushed=1f;const int Iter=8;
  public struct Wall {public Vector2 N;public float D;} // points with N.p < D are inside it
  public struct Car {public Vector3 P,V;public float Yaw,Half,Long,High;}
  static readonly float[] Mass={5f,10f,10f,2.5f,2.5f,1.5f,1.5f,11f,11f,5f,5f,3f,3f},Radius={.11f,.10f,.10f,.05f,.05f,.045f,.045f,.11f,.11f,.07f,.07f,.05f,.05f};
  struct Stick {public int A,B;public float Lo,Hi,K;} // Lo-Hi: how short and long it may be, K: how firmly
  public readonly Vector3[] P=new Vector3[N],Was=new Vector3[N];readonly Vector3[] o=new Vector3[N],fa=new Vector3[N];readonly float[] w=new float[N],fy=new float[N],deep=new float[N],x=new float[N],y=new float[N],z=new float[N];readonly bool[] has=new bool[N];
  readonly List<Stick> sticks=new List<Stick>();readonly Stick[] st;public readonly List<Wall> Walls=new List<Wall>();public readonly List<Car> Cars=new List<Car>();
  float left;public float Age,Still,Touched,Restless,Contact;public bool Rest,Landed; // Contact: how long moving cars have pushed it, Landed: its body has met the ground
  public RmDoll(Vector3[] at){for(int i=0;i<N;i++){P[i]=o[i]=Was[i]=at[i];w[i]=1f/Mass[i];}
   Rod(ShL,ShR);Rod(HiL,HiR);Rod(ShL,HiL);Rod(ShR,HiR);Rod(ShL,HiR);Rod(ShR,HiL);Rod(Head,ShL);Rod(Head,ShR);Rod(ShL,ElL);Rod(ShR,ElR);Rod(ElL,HaL);Rod(ElR,HaR);Rod(HiL,KnL);Rod(HiR,KnR);Rod(KnL,FoL);Rod(KnR,FoR);
   float neck=Len(Head,HiL);Keep(Head,HiL,neck*.88f,neck*1.03f,.8f);Keep(Head,HiR,neck*.88f,neck*1.03f,.8f);
   for(int s=0;s<2;s++){float arm=Len(ShL+s,ElL+s)+Len(ElL+s,HaL+s),leg=Len(HiL+s,KnL+s)+Len(KnL+s,FoL+s),torso=Len(ShL+s,HiL+s),thigh=Len(HiL+s,KnL+s);
    Keep(ShL+s,HaL+s,arm*.42f,arm*.985f,.8f);Keep(HiL+s,FoL+s,leg*.45f,leg*.985f,.8f);Keep(ElL+s,ShR-s,.18f,9f,.5f);Keep(KnL+s,ShL+s,(torso+thigh)*.45f,9f,.6f);Keep(HaL+s,HiL+s,.12f,9f,.3f);}
   Keep(KnL,KnR,.13f,Math.Max(.2f,Len(HiL,KnL)*1.5f),.5f);Keep(FoL,FoR,.12f,9f,.5f);st=sticks.ToArray();}
  float Len(int a,int b){return (P[a]-P[b]).magnitude;}
  void Rod(int a,int b){float l=Len(a,b);Keep(a,b,l,l,1f);}
  void Keep(int a,int b,float lo,float hi,float k){sticks.Add(new Stick{A=a,B=b,Lo=lo,Hi=hi,K=k});}
  public Vector3 Mid{get{return (P[ShL]+P[ShR]+P[HiL]+P[HiR])*.25f;}}
  public Vector3 Hips{get{return (P[HiL]+P[HiR])*.5f;}}
  public Vector3 Up{get{return RmTurn.Unit(P[ShL]+P[ShR]-P[HiL]-P[HiR],Vector3.up);}}
  public Vector3 Front{get{return RmTurn.Unit(Vector3.Cross(P[ShR]-P[ShL]+P[HiR]-P[HiL],Up),Vector3.forward);}}
  public Vector3 Drift{get{Vector3 v=Vector3.zero;float m=0f;for(int i=0;i<N;i++){v+=(P[i]-o[i])*Mass[i];m+=Mass[i];}return v/(m*H);}}
  public bool Sane{get{for(int i=0;i<N;i++)if(!RmMath.Ok(P[i])||!RmMath.Ok(o[i]))return false;return true;}}
  // Which way they face once they are up: someone on their back sits up towards their feet, someone on their face away from them.
  public float Facing{get{Vector3 f=Front,u=Up,d=f.y>=0f?new Vector3(-u.x,0f,-u.z):new Vector3(u.x,0f,u.z);if(d.x*d.x+d.z*d.z<.04f)d=new Vector3(f.x,0f,f.z);return d.x*d.x+d.z*d.z<1e-6f?0f:Mathf.Atan2(d.x,d.z);}}
  // Somebody standing (where a model has no bones to read).
  static readonly Vector3[] man={new Vector3(0f,1.62f,.02f),new Vector3(-.18f,1.42f,0f),new Vector3(.18f,1.42f,0f),new Vector3(-.24f,1.15f,-.03f),new Vector3(.24f,1.15f,-.03f),new Vector3(-.26f,.91f,.05f),new Vector3(.26f,.91f,.05f),new Vector3(-.09f,.93f,0f),new Vector3(.09f,.93f,0f),new Vector3(-.1f,.5f,.03f),new Vector3(.1f,.5f,.03f),new Vector3(-.1f,.08f,-.02f),new Vector3(.1f,.08f,-.02f)};
  public static void Man(Vector3 at,float yaw,float height,Vector3[] into){float k=Mathf.Clamp(height,.8f,2.3f)/1.75f,s=Mathf.Sin(yaw),c=Mathf.Cos(yaw);for(int i=0;i<N;i++){Vector3 p=man[i]*k;into[i]=at+new Vector3(p.x*c+p.z*s,p.y,-p.x*s+p.z*c);}}
  // Points read from a model that can stand for a body: all of them numbers, no limb without a length, a body of a sensible size.
  public static bool Good(Vector3[] p){for(int i=0;i<N;i++)if(!RmMath.Ok(p[i]))return false;float tall=((p[ShL]+p[ShR]-p[HiL]-p[HiR])*.5f).magnitude;if(tall<.12f||tall>1.5f)return false;
   for(int s=0;s<2;s++)if((p[ShL+s]-p[ElL+s]).magnitude<.03f||(p[ElL+s]-p[HaL+s]).magnitude<.03f||(p[HiL+s]-p[KnL+s]).magnitude<.05f||(p[KnL+s]-p[FoL+s]).magnitude<.05f)return false;
   return (p[ShL]-p[ShR]).magnitude>.06f&&(p[HiL]-p[HiR]).magnitude>.06f&&(p[Head]-(p[ShL]+p[ShR])*.5f).magnitude>.03f;}
  // Two joints too close together (narrow hips) are held a little apart, or the body would have no front.
  public static void Spread(Vector3[] p,int a,int b,Vector3 right,float least){Vector3 d=p[b]-p[a];if(d.magnitude>=least)return;Vector3 m=(p[a]+p[b])*.5f;p[a]=m-right*(least*.5f);p[b]=m+right*(least*.5f);}

  // What the car gives them. side: -1 to 1, how far off the car's middle they stood.
  public static void Launch(Vector3 car,float side,out Vector3 v,out Vector3 spin){Vector3 f=new Vector3(car.x,0f,car.z);float s=f.magnitude;f=s>.01f?f/s:Vector3.forward;Vector3 r=new Vector3(f.z,0f,-f.x);side=Mathf.Clamp(side,-1f,1f);
   v=f*Math.Min(s*.88f,17f)+r*(side*Math.Min(1f+s*.12f,4f))+Vector3.up*Mathf.Clamp(1.4f+.13f*s,1.4f,5f);spin=r*-Mathf.Clamp(.2f*s,.8f,5f)+Vector3.up*(side*Math.Min(s*.12f,3f));}
  public void Knock(Vector3 v,Vector3 spin,System.Random r){Vector3 c=Mid;for(int i=0;i<N;i++){Vector3 k=v+Vector3.Cross(spin,P[i]-c)+new Vector3((float)r.NextDouble()-.5f,(float)r.NextDouble()-.5f,(float)r.NextDouble()-.5f)*(i>=ElL&&i<=HaR||i>=KnL?1.6f:.4f);o[i]=P[i]-k*H;}Rest=false;Still=0f;}
  // A car has come up against them again while they lay there.
  public void Wake(){Rest=false;Still=0f;Contact=0f;Touched=Age;}
  // Moves it on; what is left of dt is kept. Returns how far between Was and P the picture is.
  public float Go(float dt,RmBody.Floor floor){if(Rest)return 1f;if(!(dt>0f))return Mathf.Clamp01(left/H);left+=dt;int n=0;while(left>=H&&n<8){left-=H;n++;Step(floor);if(Rest){left=0f;return 1f;}}if(n==8)left=0f;return Mathf.Clamp01(left/H);}
  public void Step(RmBody.Floor floor){Age+=H;Restless=0f;float keep=Mathf.Exp(-.35f*H);
   for(int i=0;i<N;i++){Was[i]=P[i];Vector3 v=(P[i]-o[i])*keep;float m=v.magnitude;if(m>32f*H)v*=32f*H/m;o[i]=P[i];P[i]+=v;P[i].y-=RmMath.G*H*H;deep[i]=0f;
    Vector3 d=P[i]-fa[i];if(!has[i]||d.x*d.x+d.z*d.z>.0036f||Math.Abs(d.y)>.3f){fa[i]=P[i];has[i]=floor(P[i]+Vector3.up*.1f,out fy[i])&&RmMath.Ok(fy[i]);if(!has[i])fy[i]=-1e9f;}}
   // cars come before the passes that put the lengths right; one that keeps pushing is let past after a second (or it would shove them down the street)
   bool hit=false;for(int j=0;j<Cars.Count;j++){Car c=Cars[j];bool moving=c.V.x*c.V.x+c.V.z*c.V.z>.25f;if(moving&&Contact>Pushed)continue;if(Struck(ref c)&&moving)hit=true;}if(hit){Contact+=H;Touched=Age;}
   for(int k=0;k<Iter;k++){for(int i=0;i<N;i++){x[i]=P[i].x;y[i]=P[i].y;z[i]=P[i].z;}for(int q=0;q<st.Length;q++)Hold(ref st[q]);for(int i=0;i<N;i++)P[i]=new Vector3(x[i],y[i],z[i]);
    if((k&1)==0)Bend();
    for(int i=0;i<N;i++){float up=fy[i]+Radius[i]-P[i].y;if(up>0f){P[i].y+=up;deep[i]+=up;}
     for(int j=0;j<Walls.Count;j++){Wall a=Walls[j];float e=a.D+Radius[i]-(P[i].x*a.N.x+P[i].z*a.N.y);if(e>0f&&e<.6f){P[i].x+=a.N.x*e;P[i].z+=a.N.y*e;}}}}
   for(int i=0;i<N;i++){if(deep[i]>0f){Vector3 v=P[i]-o[i];float t=Mathf.Sqrt(v.x*v.x+v.z*v.z),grip=.8f*Math.Max(deep[i],RmMath.G*H*H),go=t<=grip||t<.12f*H?0f:(t-grip)/t;o[i].x=P[i].x-v.x*go;o[i].z=P[i].z-v.z*go; /* (sliding friction, by what the ground pushed up) */
      float into=deep[i]/H;o[i].y=P[i].y-(into>1.2f?Math.Min(.18f*into,1.2f)*H:0f);if(Radius[i]>=.1f&&Age>.12f)Landed=true;}
    Restless=Math.Max(Restless,(P[i]-Was[i]).magnitude/H);}
   if(Restless<.15f&&Age>.8f)Still+=H;else Still=Math.Max(0f,Still-H*2f);if(Age>3f&&Restless<.6f)for(int i=0;i<N;i++)o[i]=P[i]-(P[i]-o[i])*.9f;
   if(Still>.5f||Age-Touched>TooLong){Rest=true;for(int i=0;i<N;i++)o[i]=Was[i]=P[i];}}
  // (which limit is passed is told by the squares: by the rounded root it was now and then the wrong one)
  void Hold(ref Stick s){int a=s.A,b=s.B;float dx=x[b]-x[a],dy=y[b]-y[a],dz=z[b]-z[a],l2=dx*dx+dy*dy+dz*dz;if(l2<1e-10f||l2>=s.Lo*s.Lo&&l2<=s.Hi*s.Hi)return;
   float l=(float)Math.Sqrt(l2),k=((l2<s.Lo*s.Lo?s.Lo:s.Hi)-l)/l*s.K/(w[a]+w[b]),p=k*w[a],q=k*w[b];x[a]-=dx*p;y[a]-=dy*p;z[a]-=dz*p;x[b]+=dx*q;y[b]+=dy*q;z[b]+=dz*q;}
  // Knees bend forward only, elbows back only.
  void Bend(){Vector3 f=Front;for(int s=0;s<2;s++){float k=Knee(s,f);if(k<.01f)Push(HiL+s,KnL+s,FoL+s,f*((.01f-k)*.3f));float e=Vector3.Dot(P[ElL+s]-(P[ShL+s]+P[HaL+s])*.5f,f);if(e>.02f)Push(ShL+s,ElL+s,HaL+s,f*((.02f-e)*.3f));}}
  public float Knee(int s,Vector3 front){return Vector3.Dot(P[KnL+s]-(P[HiL+s]+P[FoL+s])*.5f,front);}
  void Push(int a,int m,int b,Vector3 d){d/=w[m]+.25f*(w[a]+w[b]);P[m]+=d*w[m];P[a]-=d*(.5f*w[a]);P[b]-=d*(.5f*w[b]);}
  // Out of a car by the nearest side, taking its speed; over the bonnet and roof rather than under it.
  bool Struck(ref Car c){float sn=Mathf.Sin(c.Yaw),cs=Mathf.Cos(c.Yaw);bool hit=false;for(int i=0;i<N;i++){Vector3 d=P[i]-c.P;if(d.x*d.x+d.z*d.z>(c.Long+c.Half)*(c.Long+c.Half))continue;float lx=d.x*cs-d.z*sn,lz=d.x*sn+d.z*cs,r=Radius[i],hx=c.Half+r,hz=c.Long+r,top=(lz>c.Long*.35f?c.High*.62f:c.High)+r;if(Math.Abs(lx)>=hx||Math.Abs(lz)>=hz||d.y<-.3f||d.y>=top)continue;
    float ex=hx-Math.Abs(lx),ez=hz-Math.Abs(lz),ey=top-Math.Max(d.y,0f),e;Vector3 n;if(ey<ex&&ey<ez*1.5f){n=Vector3.up;e=ey;}else if(ex<ez){float g=lx>=0f?1f:-1f;n=new Vector3(cs*g,0f,-sn*g);e=ex;}else{float g=lz>=0f?1f:-1f;n=new Vector3(sn*g,0f,cs*g);e=ez;}
    Vector3 v=P[i]-o[i];float vn=Vector3.Dot(v,n),cn=Vector3.Dot(c.V,n)*H;hit=true;P[i]+=n*Math.Min(e,.06f);v+=n*(Math.Max(vn,cn)-vn);Vector3 rel=c.V*H-v;rel-=n*Vector3.Dot(rel,n);o[i]=P[i]-(v+rel*.05f);}return hit;}
 }

 // Who steps aside, who is hit, where in the game's lists of people a place is.
 public static class RmFolk {
  public const float Hard=3.5f; // m/s: slower than this a car only nudges people aside
  // About three in four see a car coming, always the same ones; how long before it is on them (s).
  static uint Dice(ushort id){return id*2654435761u>>12;}
  public static bool Reacts(ushort id){return Dice(id)%100u<75u;}
  public static float Notice(ushort id){return .35f+.55f*(Dice(id)/100u%100u)/99f;}
  // How far a person steps out of the way this time (+ to the right of where the car is going): along and side say where they
  // are from the car, look is how far ahead anybody looks. all: everyone jumps clear (an animal, or people can't be knocked over).
  public static float Aside(float along,float side,float speed,float look,ushort id,bool all){float off=Math.Abs(side),way=side>=0f?1f:-1f;
   if(all)return speed<3f||along<=-1f||along>=look||off>=2.6f?0f:way*Math.Min(1.1f,2.8f-off);
   if(speed<Hard)return speed<.4f||along<=-2.8f||along>=3.2f||off>=1.4f?0f:way*Math.Min(.35f,1.5f-off);
   if(along<=-1f||along>=look||off>=1.9f||!Reacts(id)||along-2.3f>speed*Notice(id) /* (along is from the car's middle) */)return 0f;return way*Math.Min(.35f,2.05f-off);}
  // Does the car's outline meet somebody standing at `at`, now or on its way here in the last dt? (The car moves up to 6 m between two pictures.)
  public static bool Hit(Vector3 car,float yaw,float half,float length,Vector3 v,float dt,Vector3 at){float y=at.y-car.y;if(y<-1.4f||y>1.3f)return false;float sn=Mathf.Sin(yaw),cs=Mathf.Cos(yaw),go=Mathf.Sqrt(v.x*v.x+v.z*v.z)*dt;int n=1+Mathf.Clamp((int)go,0,8);
   for(int k=0;k<n;k++){float t=n==1?0f:dt*k/(n-1),dx=at.x-(car.x-v.x*t),dz=at.z-(car.z-v.z*t);if(Math.Abs(dx*cs-dz*sn)<half+.35f&&Math.Abs(dx*sn+dz*cs)<length+.35f)return true;}return false;}
  // -1 to 1: how far to the right of the car's way they stood.
  public static float Side(Vector3 car,Vector3 v,float half,Vector3 at){float s=Mathf.Sqrt(v.x*v.x+v.z*v.z);return s<.01f?0f:Mathf.Clamp(((at.x-car.x)*v.z-(at.z-car.z)*v.x)/(s*(half+.35f)),-1f,1f);}
  // The face of something solid that a box has met, as a wall for a doll.
  public static RmDoll.Wall Wall(RmContact c,RmBox box){return new RmDoll.Wall{N=c.N,D=Vector2.Dot(c.N,box.C)-box.Span(c.N)+c.Depth};}
  public static int Cell(float v){return Mathf.Clamp((int)(v/8f+1080f),0,2159);} /* (as CitizenManager works it out) */
 }
}
