using System;
using System.Collections.Generic;
using UnityEngine;
namespace CitiesStreetRacing {
 // v27 (user: "Okay, build those": capture the flag, paint, frenzy and pickups for them): races without a line to follow, played in a few blocks
 // of the city against the clock. The rules, plain maths, no engine calls: VerifyV27Arena.cs. What is seen and driven: RacerModeArena.cs.

 // What the three have in common: a clock, a score for each, and who got theirs first when two have the same.
 public abstract class RmGame {
  public readonly int Cars;public float Left,T;public bool Over;protected readonly float[] when;
  protected RmGame(int cars,float seconds){Cars=Math.Max(1,cars);Left=seconds;when=new float[Cars];}
  public abstract int Score(int i);
  // More is better.
  public float Points(int i){return i<0||i>=Cars?-1f:Score(i)-when[i]*.0001f;}
  public virtual bool Tick(float dt){if(Over||!(dt>0f))return Over;T+=dt;Left=Math.Max(0f,Left-dt);if(Left<=0f)Over=true;return Over;}
  protected static bool In(Vector3 p,Vector3 c,float r){float x=p.x-c.x,z=p.z-c.z;return x*x+z*z<r*r&&Math.Abs(p.y-c.y)<9f;}
  protected static float Flat(Vector3 a,Vector3 b){float x=a.x-b.x,z=a.z-b.z;return Mathf.Sqrt(x*x+z*z);}
 }

 // Capture the flag: it stands somewhere in these blocks. Get it, bring it home. Whoever touches the one that has it takes it over.
 public sealed class RmCapture:RmGame {
  public const float Peace=4f,Grab_=11f,Base=17f,Shaken=.55f; // Shaken: what is left of the speed of whoever has just lost it
  public const int ToWin=3;
  public readonly Vector3 Home;public readonly Vector3[] Spots;public Vector3 P;public int It=-1,At=-1,Taken;public float Rest;public readonly int[] Got;public readonly int Goal;readonly System.Random r;
  public RmCapture(int cars,Vector3 home,Vector3[] spots,float seconds,int goal,System.Random rnd):base(cars,seconds){Home=home;Spots=spots;Got=new int[Cars];Goal=Math.Max(1,goal);r=rnd;New();}
  public static float Seconds(int cars){return 210f+10f*Mathf.Clamp(cars,2,8);}
  public override int Score(int i){return Got[i];}
  // It stands somewhere else now, not where it was last and not on the doorstep.
  public void New(){int best=-1;float bs=-1f;for(int k=0;k<Spots.Length;k++){if(k==At&&Spots.Length>1)continue;float s=(float)r.NextDouble()*(.4f+Mathf.Clamp01(Flat(Spots[k],Home)/600f));if(s>bs){bs=s;best=k;}}At=best<0?0:best;P=Spots.Length>0?Spots[At]:Home;It=-1;Rest=0f;}
  public bool Grab(int i,Vector3 p){if(Over||It>=0||Rest>0f||!In(p,P,Grab_))return false;It=i;Rest=1.2f;return true;}
  public bool Steal(int by){if(Over||It<0||by<0||by==It||by>=Cars||Rest>0f)return false;It=by;Rest=Peace;Taken++;return true;}
  // Whoever had it is out: it lies where they were.
  public void Drop(Vector3 p){if(It<0)return;It=-1;P=p;Rest=.5f;}
  // Home with it? A new one stands somewhere then.
  public bool Bring(int i,Vector3 p){if(Over||It!=i||!In(p,Home,Base))return false;Got[i]++;when[i]=T;if(Got[i]>=Goal)Over=true;New();return true;}
  public override bool Tick(float dt){if(dt>0f)Rest=Math.Max(0f,Rest-dt);return base.Tick(dt);}
 }

 // Paint the town: every checkpoint belongs to whoever drove through it last. Most of them when the time is up, or all of them at once.
 public sealed class RmPaint:RmGame {
  public const float Reach=17f,Wet=2.5f;public readonly Vector3[] Cp;readonly float[] dry;public readonly int[] Owner; // (fresh paint stays for a moment: two cars on one spot would turn it to and fro)
  public int Turns;
  public RmPaint(int cars,Vector3[] cp,float seconds):base(cars,seconds){Cp=cp;dry=new float[cp.Length];Owner=new int[cp.Length];for(int i=0;i<Owner.Length;i++)Owner[i]=-1;}
  public static float Seconds(int places){return 90f+7f*Mathf.Clamp(places,6,16);}
  public override int Score(int i){int n=0;for(int k=0;k<Owner.Length;k++)if(Owner[k]==i)n++;return n;}
  // It drives through at p: which one turns its color (-1: none does).
  public int Drive(int i,Vector3 p){if(Over)return -1;for(int k=0;k<Cp.Length;k++){if(Owner[k]==i||T<dry[k]||!In(p,Cp[k],Reach))continue;Owner[k]=i;dry[k]=T+Wet;when[i]=T;Turns++;if(Cars>1&&Score(i)==Cp.Length)Over=true;return k;}return -1;}
  // Somebody is out of it: what they had is nobody's.
  public void Leave(int i){for(int k=0;k<Owner.Length;k++)if(Owner[k]==i)Owner[k]=-1;}
  public int Best(){int b=0;for(int i=1;i<Cars;i++)if(Points(i)>Points(b))b=i;return b;}
  // Where one of the others goes next: near, not theirs yet, rather from whoever leads, and not where somebody else is going (busy).
  public int Aim(int i,Vector3 p,Vector3 forward,int[] busy,System.Random r){int b=-1,lead=Best();float bs=1e18f;for(int k=0;k<Cp.Length;k++){if(Owner[k]==i)continue;Vector3 d=Cp[k]-p;d.y=0f;float m=d.magnitude,s=(m+60f)*(.8f+.4f*(float)r.NextDouble())*(Owner[k]<0?1f:Owner[k]==lead?.85f:1.05f);if(m>1f&&Vector3.Dot(d/m,forward)<-.2f)s+=120f;if(busy!=null)for(int q=0;q<busy.Length;q++)if(q!=i&&busy[q]==k)s+=260f;if(s<bs){bs=s;b=k;}}return b;}
  // Where the player is pointed to: the nearest that isn't theirs; the last one stays until it is taken or another is much nearer.
  public int Near(int i,Vector3 p,int last){int b=-1;float bd=1e18f;for(int k=0;k<Cp.Length;k++){if(Owner[k]==i)continue;float d=Flat(p,Cp[k])*(k==last?.65f:1f);if(d<bd){bd=d;b=k;}}return b;}
 }

 // Frenzy: alone, one checkpoint after the other pops up somewhere. Each gives time, a little less every time. How many will it be?
 public sealed class RmFrenzy:RmGame {
  public const float Reach=17f;public readonly Vector3[] Cp;public int At=-1,Got;public float More,Hold;int last=-1;readonly float skill,top;readonly System.Random r; // More: what the last one gave; Hold: the clock stands still
  public RmFrenzy(Vector3[] cp,Vector3 start,float hard,float speed,System.Random rnd):base(1,0f){Cp=cp;skill=hard;top=speed;r=rnd;Next(start);Left=14f+Gain(start,At);}
  public override int Score(int i){return Got;}
  public float Ease{get{return Math.Max(.35f,1.1f-.055f*Got);}}
  public float Gain(Vector3 from,int to){return to<0?0f:Math.Max(5f,Mathf.Round((9f+Flat(from,Cp[to])*1.35f/1000f*RmLimit.Pace(skill,top))*Ease) /* (9: turning round for it) */);}
  void Next(Vector3 p){int b=-1;float bs=1e9f;for(int k=0;k<Cp.Length;k++){if(k==At||k==last)continue;float d=Flat(p,Cp[k]),s=(float)r.NextDouble()+(d<220f?1.5f-d/220f:d>520f?(d-520f)/260f:0f);if(s<bs){bs=s;b=k;}}last=At;At=b;}
  public bool Drive(Vector3 p){if(Over||At<0||!In(p,Cp[At],Reach))return false;Vector3 was=Cp[At];Got++;when[0]=T;Next(was);More=Gain(was,At);Left+=More;return true;}
  public override bool Tick(float dt){if(Over||!(dt>0f))return Over;if(Hold>0f){Hold-=dt;T+=dt;return false;}return base.Tick(dt);}
  // What it pays: every one more than the last.
  public static int Pay(int got,float hard){return got<1?0:Mathf.RoundToInt((60f*got+6f*got*got)*Mathf.Lerp(.8f,1.4f,Mathf.Clamp01(hard))/10f)*10;}
 }

 // ---- things to pick up ----
 public enum RmPick {Grip,Heavy,Slow,Nitro,Clock}
 public static class RmPicks {
  public static readonly string[] Names={"STICKY TIRES","TWICE THE WEIGHT","EVERYBODY ELSE IS SLOW","NITRO FULL","THE CLOCK STANDS STILL"},Short={"Grip","Weight","Slowed","Nitro","Clock"};
  public static readonly string[] Does={"The tires hold a third better for 9 seconds.","The car weighs more than twice as much for 9 seconds: nobody pushes it around.","All the others lose speed for 5 seconds.","Every shot of nitro is back.","No second counts for 6 seconds."};
  public static readonly float[] Secs={9f,9f,5f,0f,6f};public const float Reach=5.2f,Back=13f,Up=1.15f;
  public static readonly Color[] Tone={new Color(.35f,1f,.45f),new Color(1f,.6f,.15f),new Color(.45f,.7f,1f),new Color(1f,.25f,.75f),new Color(1f,.95f,.5f)};
  // Which there are: alone nobody is there to be slowed, and only alone the clock may stand still.
  public static RmPick Draw(bool alone,double r){int k=(int)(r*4.0);if(k>3)k=3;return alone&&(k==1||k==2)?RmPick.Clock:(RmPick)k;}
 }
 // They lie on the streets; one that was taken comes back somewhere else after a while.
 public sealed class RmPickField {
  public readonly Vector3[] Spots;public readonly int[] On;public readonly RmPick[] Kind;public readonly float[] Wait;readonly bool alone;readonly System.Random r; // On: which spot each lies on
  public RmPickField(Vector3[] spots,int many,bool solo,System.Random rnd){Spots=spots;alone=solo;r=rnd;int n=Math.Max(0,Math.Min(many,spots.Length/2));On=new int[n];Kind=new RmPick[n];Wait=new float[n];for(int i=0;i<n;i++)On[i]=-1;for(int i=0;i<n;i++)Lay(i);}
  void Lay(int i){Kind[i]=RmPicks.Draw(alone,r.NextDouble());for(int t=0;t<40;t++){int s=r.Next(Spots.Length);bool used=false;for(int k=0;k<On.Length;k++)if(On[k]==s)used=true;if(used)continue;On[i]=s;return;}for(int s=0;s<Spots.Length;s++){bool used=false;for(int k=0;k<On.Length;k++)if(On[k]==s)used=true;if(!used){On[i]=s;return;}}}
  public bool There(int i){return Wait[i]<=0f&&On[i]>=0;}public Vector3 At(int i){return Spots[On[i]];}
  public void Tick(float dt){for(int i=0;i<Wait.Length;i++)if(Wait[i]>0f&&(Wait[i]-=dt)<=0f){Wait[i]=0f;Lay(i);}}
  // A car at p: what it has just got (-1: nothing).
  public int Take(Vector3 p){for(int i=0;i<On.Length;i++){if(!There(i))continue;Vector3 d=p-Spots[On[i]];if(d.x*d.x+d.z*d.z<RmPicks.Reach*RmPicks.Reach&&Math.Abs(d.y)<3.5f){Wait[i]=RmPicks.Back;return (int)Kind[i];}}return -1;}
 }
 // What one car has of them just now. Its numbers are changed for as long as it lasts and put back to exactly what they were.
 public sealed class RmPerks {
  public readonly float[] Left=new float[5];RmSpec on;float grip,mass,top,pull,brake;bool any;
  public void Give(RmSpec s,RmPick k,float secs){if(s==null||!(secs>0f))return;Left[(int)k]=Math.Max(Left[(int)k],secs);Set(s);}
  public void Tick(RmSpec s,float dt){bool less=false;for(int i=0;i<Left.Length;i++)if(Left[i]>0f&&(Left[i]-=dt)<=0f){Left[i]=0f;less=true;}if(less||any&&s!=on)Set(s);}
  public void Clear(){for(int i=0;i<Left.Length;i++)Left[i]=0f;Undo();}
  void Undo(){if(on==null||!any)return;on.Grip=grip;on.Mass=mass;on.Top=top;on.Accel=pull;on.Brake=brake;any=false;}
  void Set(RmSpec s){Undo();if(s==null)return;on=s;grip=s.Grip;mass=s.Mass;top=s.Top;pull=s.Accel;brake=s.Brake;for(int i=0;i<Left.Length;i++)any|=Left[i]>0f;if(!any)return;
   if(Left[0]>0f){s.Grip*=1.33f;s.Brake*=1.2f;}if(Left[1]>0f)s.Mass*=2.4f;if(Left[2]>0f){s.Top*=.6f;s.Accel*=.55f;}}
 }
}
