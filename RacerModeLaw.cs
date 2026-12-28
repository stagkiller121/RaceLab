using System;
using System.Collections.Generic;
using UnityEngine;
namespace CitiesStreetRacing {
 // Racer mode: who is wanted by the police, and what a patrol notices (v20). One RmWanted for every racer, the player and
 // the rivals alike. Plain maths, no engine calls: VerifyPolice.cs drives it offline.
 //  Heat 0-120: what it has done lately; 45 and somebody calls the police, who come `respond` seconds later (CallIn runs
 //  down); seen by a patrol the chase is on at once. Level 1-5: how hard they try, by time and by what it does meanwhile.
 //  It gets away by keeping out of every unit's sight for Evade seconds; it is caught by standing still beside one for 3.
 public sealed class RmWanted {
  public float Heat,Since,Unseen,Held,CallIn=-1f,Down;public int Incidents,Level;public int Least=1;public bool Chased,Caught,Met; // Least: the level a chase begins at (a car they know: RmBounty). Met: a unit has had it in sight this time. Down: seconds of peace after a chase
  public const float Start=45f,Bust=3.2f,Search=25f;public float Stretch=1f,Quick=1f; /* v25: how much longer they look (a search, a stubborn officer), and how much faster they give up (hidden): RacerModeHunt.cs */ // Search: seconds the units sent have to find it before its time out of sight counts
  public float Evade{get{return PursuitRules.EvadeTime(11f,Level)*Stretch;}} // out of sight this long: away
  public void Offence(float by,bool seen,float respond){if(Caught||Down>0f||!(by>0f))return;Heat=Math.Min(120f,Heat+by);if(Chased){if(by>=8f)Incidents++;return;}
   if(seen)Begin();else if(Heat>=Start&&CallIn<0f)CallIn=respond;}
  public void Begin(){if(Caught||Chased)return;Chased=true;Since=0f;Unseen=0f;Held=0f;CallIn=-1f;Met=false;Heat=Math.Max(Heat,Start);Level=Math.Max(1,Math.Min(5,Least));}
  // Into a police car: no peace, no call, the chase is on.
  public void Strike(){if(Caught)return;Down=0f;bool was=Chased;Begin();Heat=Math.Min(120f,Heat+15f);if(was)Incidents++;}
  // near: nearest unit (m); seen: a unit within 125 m has a clear line. True on the tick it is caught.
  public bool Tick(float dt,float speed,float near,bool seen,int units,int sides,out bool escaped,out bool called){escaped=called=false;Down=Math.Max(0f,Down-dt);if(Caught)return false;
   if(!Chased){Heat=Math.Max(0f,Heat-.9f*dt);if(CallIn>=0f&&(CallIn-=dt)<0f){Begin();called=true;}return false;}
   Since+=dt;Heat=Math.Max(Start,Heat-.3f*dt);Level=Math.Max(Level,PursuitRules.Heat(Since,Incidents));
   if(seen)Met=true;Unseen=seen||!Met&&Since<Search?0f:Unseen+dt*Quick;if(Unseen>Evade){Clear(30f);escaped=true;return false;}
   bool hold=speed<2.5f&&near<9f||PursuitRules.Surrounded(units,sides,speed);Held=hold?Held+dt:Math.Max(0f,Held-dt*2f);
   if(Held>Bust){Chased=false;Caught=true;return true;}return false;}
  public void Clear(float grace){Chased=Caught=Met=false;Heat=Since=0f;Level=0;Incidents=0;Unseen=Held=0f;Stretch=Quick=1f;CallIn=-1f;Down=grace;}
  // Units after it, by level: for the player, and for a rival (never the whole force).
  public static int Units(int level,bool station,bool player){int n=level<=0?0:level==1?2:level==2?3:level==3?4:5;if(!station)n=Math.Min(n,2);return player?n:Math.Min(n,3);}
 }
 // What stands between two eyes: a building's own walls, looked at along the line (nothing here asks the game).
 public static class RmSight {
  public const float Eye=1.5f; // (over parapets, hedges and the bonnets of parked cars)
  // The stretch of the line a + d (l metres on the flat) that runs within r of p.
  public static bool Part(Vector3 a,Vector3 d,float l,Vector3 p,float r,out float from,out float to){float ux=d.x/l,uz=d.z/l,x=p.x-a.x,z=p.z-a.z,s=x*ux+z*uz,off2=x*x+z*z-s*s;from=to=0f;if(off2>=r*r)return false;float h=Mathf.Sqrt(r*r-off2);from=Math.Max(1.5f,s-h);to=Math.Min(l-1.5f,s+h);return from<to;}
  // Does the line meet a wall of the shape standing at p (sin, cos: its turn, as RmSolid keeps them)?
  public static bool Meets(RmShape s,Vector3 p,float sin,float cos,Vector3 a,Vector3 d,float l,float from,float to,List<RmContact> hits){float ux=d.x/l,uz=d.z/l;Vector2 f=new Vector2(ux*cos-uz*sin,ux*sin+uz*cos);
   for(float q=from;q<to+2f;q+=2f){float k=Math.Min(q,to),x=a.x+ux*k-p.x,z=a.z+uz*k-p.z,y=a.y+d.y*k/l-p.y;if(y>s.Max.y||y<s.Min.y)continue;hits.Clear();s.Touch(new RmBox{C=new Vector2(x*cos-z*sin,x*sin+z*cos),F=f,R=new Vector2(f.y,-f.x),W=.12f,L=1.05f},y-.05f,y+.05f,hits);if(hits.Count>0)return true;}
   return false;}
 }
 // Whose fault a knock is, what a push at the tail does, and where the cars of a roadblock stand.
 public static class RmBlame {
  // How fast the racer itself was going at what it hit, before the hit: v its speed after it, push what it gave the other.
  public static float Own(Vector3 v,Vector3 push,float mass){float p=push.magnitude;return p>1e-3f&&mass>1f?Vector3.Dot(v,push)/p+p/mass:0f;}
  // A unit beside its tail (along, across: where, seen from the racer) comes in at `ram` m/s: the turn it gives (0: none).
  public static float Kick(float along,float across,float ram,float speed,bool no){if(no||along>=-.8f||along<=-4.4f||Math.Abs(across)<=.9f||ram<=1.2f||speed<=12f)return 0f;return Mathf.Sign(across)*Mathf.Lerp(.9f,2f,(ram-1.2f)/4f);}
  // Cars standing across a carriageway `kerb` metres wide to either side: metres right of its middle. There is always one
  // gap of 4.4 m or more (at place `gap` of them); a street too narrow for that has none.
  public const float Car=4.9f,Gap=4.4f;
  public static List<float> Slots(float kerb,int most,int gap){List<float> l=new List<float>();float w=2f*kerb;int n=Math.Min(most,(int)((w-Gap)/Car));if(!(w>0f)||n<1)return l;gap%=n+1;float open=w-n*Car;for(int i=0;i<n;i++)l.Add(-kerb+Car*(i+.5f)+(i>=gap?open:0f));return l;}
 }
 public sealed class RmNotice {public float Suspicion,When;     // one per patrol and racer pair
  public static bool InView(Vector3 cop,float yaw,Vector3 at){Vector3 d=at-cop;float m=Mathf.Sqrt(d.x*d.x+d.z*d.z);if(Math.Abs(d.y)>6f||m>90f)return false;if(m<35f)return true;return (d.x*Mathf.Sin(yaw)+d.z*Mathf.Cos(yaw))/m>-.17f;}
  public static float Rate(float speed,bool drift,bool racing,bool nitro){return Mathf.Clamp((speed-22f)*.9f,0f,18f)+(drift&&speed>9f?8f:0f)+(racing&&speed>18f?10f:0f)+(nitro?6f:0f);}
  public bool See(float dt,bool visible,float rate){Suspicion=visible&&rate>0f?Suspicion+rate*dt:Math.Max(0f,Suspicion-4f*dt);return Suspicion>=12f;}
 }
}
