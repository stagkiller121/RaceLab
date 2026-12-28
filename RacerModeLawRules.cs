using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;
namespace CitiesStreetRacing {
 // Racer mode, the police (v21): what a chase costs and pays, how much a car is wanted, how the units are shared out, how a
 // spike strip is laid and crossed, how the helicopter flies. Plain maths, no engine calls: VerifyV21Law.cs drives it offline.
 // Money: what being caught costs and getting away pays.
 public static class RmStakes {
  static readonly int[] fines={150,350,700,1200,2000};
  static int Tens(float v){return !(v>0f)?0:(int)Math.Min(1e6,Math.Round(v/10.0)*10.0);}
  public static int Fine(int level,float bounty){return Tens(fines[Math.Max(1,Math.Min(5,level))-1]+.1f*Safe(bounty));}
  // The longer and the hotter it was. met: they had seen the player at all (nobody pays for hiding from nobody).
  public static int Escape(int level,float time,bool met,float bounty){if(!met||!(time>=0f))return 0;level=Math.Max(1,Math.Min(5,level));return Math.Min(6000,Tens((40f*level*level+Math.Min(time,600f)*(1.5f+level))*(1f+.5f*RmBounty.Known(bounty))));}
  // A car taken away: what it costs to get it back. carPrice: what it is worth (0: not known).
  public static int Impound(int carPrice){return Tens(500f+.1f*Math.Max(0,Math.Min(carPrice,400000)));}
  public static int Impound(int carPrice,int times){return times<2?Impound(carPrice):Tens(Impound(carPrice)*1.5f);} // (the second time costs more)
  public static int Plates(float bounty){return bounty>=1f?Tens(300f+.12f*Safe(bounty)):0;}
  // Does the car they were caught in go to the pound? own: it is the player's own; slip: it is being raced for (then it is the winner's, not the police's).
  public static bool Pound(RmGarage g,string model,float bounty,bool own,bool slip,bool every=false){return own&&!slip&&!g.Free&&!g.AllCars&&model!=null&&g.Owned.Contains(model)&&(every||RmBounty.Impounds(bounty));} // every: v25, any arrest
  // Catching the suspect of a chase the city was running.
  public static int Duty(int heat,float time){return Tens(500f+200f*Math.Max(1,Math.Min(5,heat))+3f*Mathf.Clamp(time,0f,200f));}
  static float Safe(float b){return b>0f&&b<=1e6f?b:b>1e6f?1e6f:0f;}
 }
 // How much the police want one car. It grows with what is done in it and cools while another one is driven.
 public static class RmBounty {
  public const float Most=50000f,PlatesLeave=.25f,BustLeaves=.35f;
  static readonly float[] from={0f,1500f,6000f,15000f};
  public static readonly string[] Names={"COOL","KNOWN","WANTED","MOST WANTED"};
  public static int Level(float b){int l=0;for(int i=1;i<from.Length;i++)if(b>=from[i])l=i;return l;}
  public static string Name(float b){return Names[Level(b)];}
  public static float From(int level){return from[Math.Max(0,Math.Min(3,level))];}
  // 0 (nobody knows it) to 1 (everybody does).
  public static float Known(float b){return b<=0f||float.IsNaN(b)?0f:Mathf.Clamp01(b/from[3]);}
  public static float Add(float b,float by){if(!(b>0f))b=0f;return by>0f&&by<1e6f?Math.Min(Most,b+by):b;}
  // What is done in it: a second of a chase, an offence (as bad as Crime has it), a police car hit, an escape, a race.
  public static float Chase(int level){return 7f*Math.Max(1,Math.Min(5,level));}
  public static float Offence(float by){return by>0f?8f*Math.Min(by,60f):0f;}
  public const float Strike=250f,Race=120f;
  public static float Escape(int level){return 250f*Math.Max(1,Math.Min(5,level));}
  // A second of driving another car: the longer it has stood (seconds), the faster it is forgotten.
  public static float Cool(float b,float rested,float dt){if(!(b>0f))return 0f;float k=1f+Mathf.Clamp(rested,0f,2400f)/600f;return Math.Max(0f,b-Math.Max(1f,.0006f*b)*k*Math.Max(0f,dt));}
  // The days nobody played: a little each, not more than two weeks of them.
  public static float Days(float b,int days){days=Math.Max(0,Math.Min(14,days));return b>0f?b*Mathf.Pow(.88f,days):0f;}
  // ---- what it means on the street ----
  public static int Least(float b){return Math.Max(1,Level(b));}              // the level a chase of it starts at (1-3)
  public static int More(float b){return Math.Max(0,Level(b)-1);}             // units on top (0-2)
  public static float Reach(float b){return 90f+50f*Known(b);}                // how far off a patrol knows it (m)
  public static float Call(float b){return Mathf.Lerp(1f,.5f,Known(b));}      // times the wait after somebody called
  // How fast a patrol grows suspicious: what it does counts for more, and a wanted car is stopped for being itself.
  public static float Rate(float rate,float b){int l=Level(b);return rate*(1f+.5f*Known(b))+(l==2?1.6f:l==3?4.5f:0f);}
  public static bool InView(Vector3 cop,float yaw,Vector3 at,float reach){Vector3 d=at-cop;float m=Mathf.Sqrt(d.x*d.x+d.z*d.z);if(Math.Abs(d.y)>6f||m>reach)return false;if(m<35f)return true;return (d.x*Mathf.Sin(yaw)+d.z*Mathf.Cos(yaw))/m>-.17f;}
  public static bool Impounds(float b){return Level(b)==3;}
 }
 // Who gets how many of the units there are.
 public static class RmForce {
  public const int All=8,KeepForMe=5; // while the player is chased the others together have the rest
  // How many of the other racers are chased at once.
  public static int Chases(int others){return others<=2?1:others<=4?2:3;}
  // May this one have another? mine: units after the player, rest: after all others, wanted: what its level asks for, has: what it has.
  public static bool Room(bool player,bool playerChased,int mine,int rest,int idle,int has,int wanted){if(mine+rest+idle>=All||has>=wanted)return false;return player||rest<(playerChased?All-KeepForMe:All-2);}
  // A racer that is caught: how long they stand round it with their lights on, when its car may go, seen by nobody or not.
  public const float Scene=9f,Tow=16f,TowSeen=75f;
  public static bool Towed(float caught,bool watched){return caught>Tow&&(!watched||caught>TowSeen);}
  // Still at the scene: a unit this near to it.
  public static bool Stays(float caught,float far){return caught<Scene&&far<45f;}
 }
 // A spike strip across one side of a street. Always a way past it.
 public static class RmStrip {
  public const float Gap=3.6f,Kept=28f;
  // Put back on the road (R, or by the mode itself): on good tyres. Its dents stay.
  public static void PutBack(RmCar c,Vector3 at,float yaw){c.Put(at,yaw);c.Blown=false;}
  // Across a carriageway from -kerb to +kerb: where its middle lies and how long half of it is. side: which edge it starts at. False: too narrow.
  public static bool Place(float kerb,int side,out float mid,out float half){mid=half=0f;float w=2f*kerb-Gap;if(!(w>=2.4f))return false;w=Math.Min(w,11f);half=w*.5f;mid=(side<0?-1f:1f)*(kerb-half);return true;}
  // Did a car that went from a to b this frame drive over it? right: along the strip (one long). A jump over it, or being put somewhere else, isn't driving.
  public static bool Crossed(Vector3 a,Vector3 b,bool grounded,float wide,Vector3 at,Vector3 right,float half){if(!grounded||Math.Abs(b.y-at.y)>2.5f)return false;float dx=b.x-a.x,dz=b.z-a.z,m=dx*dx+dz*dz;if(m<1e-6f||m>15f*15f)return false;
   float fx=-right.z,fz=right.x,s=(a.x-at.x)*fx+(a.z-at.z)*fz,e=(b.x-at.x)*fx+(b.z-at.z)*fz;if(s<0f==e<0f)return false;float k=s/(s-e),side=(a.x+dx*k-at.x)*right.x+(a.z+dz*k-at.z)*right.z;return Math.Abs(side)<=half+wide*.8f; /* (a frame that ends right on it counts once, not never) */}
 }
 // How much the police want the car that is driven, on the driving screen: a line of small words under the dial (RmHud.Cluster), where nothing else is. Only the ready words: nothing is made while driving.
 public static class RmWantedTag {
  public static readonly string[] Words={"","THE POLICE KNOW THIS CAR","THIS CAR IS WANTED","THIS CAR IS MOST WANTED"};static readonly Color[] tones={Color.white,new Color(.7f,.75f,.82f,.85f),new Color(1f,.76f,.5f,.9f),new Color(1f,.6f,.35f,.95f)};
  public static void Draw(int level){if(level<1||level>=Words.Length)return;float S=RmDraw.K;Rect safe=RmHudMath.Safe(RmDraw.W,RmDraw.H);RmDraw.Text(new Rect(safe.xMax-342f*S,safe.yMax-32f*S,300f*S,24f*S),Words[level],15f,tones[level],TextAnchor.MiddleCenter);}
 }
 // The helicopter: it comes in high, hangs a little behind whoever it follows and goes round slowly.
 public struct RmHeliFlight {
  public const float High=38f,Highest=130f,Away=300f,Eyes=170f;
  public Vector3 P,V;public float Yaw,Lift,Round,Tilt,Travel;
  public static RmHeliFlight From(Vector3 car,Vector3 f){Vector3 at=car-f*Away+new Vector3(f.z,0f,-f.x)*90f+Vector3.up*(High+45f);return new RmHeliFlight{P=at,Yaw=Mathf.Atan2(f.x,f.z)};}
  // ground: how high the ground is under it; blocked: a building stands in its way; leaving: up and off.
  public void Step(Vector3 car,Vector3 cv,float ground,bool blocked,bool leaving,float dt){if(!(dt>1e-5f))return;Lift=Mathf.Clamp(Lift+(blocked?22f:-5f)*dt,0f,Highest-High);Round=RmMath.Wrap(Round+.12f*dt);
   Vector3 want;if(leaving){want=P+new Vector3(Mathf.Sin(Yaw),0f,Mathf.Cos(Yaw))*120f;want.y=Math.Max(P.y,ground)+40f;}
   else{float s=Mathf.Sqrt(cv.x*cv.x+cv.z*cv.z);Vector3 back=s>3f?new Vector3(-cv.x/s,0f,-cv.z/s):new Vector3(-Mathf.Sin(Yaw),0f,-Mathf.Cos(Yaw));float c=Mathf.Cos(Round),n=Mathf.Sin(Round)*.6f;want=car+cv*.9f+(back*c+new Vector3(back.z,0f,-back.x)*n)*24f;want.y=Math.Max(car.y,ground)+High+Lift;}
   Vector3 d=want-P,v=new Vector3(d.x,0f,d.z)*.9f;float most=leaving?34f:78f,m=v.magnitude;if(m>most)v*=most/m;v.y=Mathf.Clamp(d.y*.9f,-9f,14f);Vector3 a=Vector3.ClampMagnitude((v-V)*1.6f,22f);V+=a*dt;P+=V*dt;if(P.y<ground+14f){P.y=ground+14f;if(V.y<0f)V.y=0f;}
   float fast=Mathf.Sqrt(V.x*V.x+V.z*V.z);if(fast>4f){float turn=RmMath.Wrap(Mathf.Atan2(V.x,V.z)-Yaw);Yaw=RmMath.Wrap(Yaw+Mathf.Clamp(turn*1.8f,-1.4f,1.4f)*dt);}Tilt=Mathf.MoveTowards(Tilt,Mathf.Clamp(fast*.006f,0f,.3f),.4f*dt);Travel+=37f*dt;if(Travel>1e4f)Travel-=1e4f; /* (its rotor goes by how far it has 'driven': as the game's own have it) */}
  public bool Sane{get{return RmMath.Ok(P)&&RmMath.Ok(V)&&RmMath.Ok(Yaw+Lift+Round+Tilt);}}
 }
 // Out of sight on a race garage's forecourt, or at home: a moment later nobody looks for the player any more.
 public sealed class RmHide {
  public const float Unseen=2.5f,Stay=1.6f,Clear=45f;public float For;
  // at: standing at such a place; near: the nearest unit (m). True: hidden.
  public bool Tick(float dt,bool at,float speed,float unseen,float near){if(!at||speed>4f||unseen<Unseen||near<Clear){For=0f;return false;}For+=dt;if(For<Stay)return false;For=0f;return true;}
  // "x,y,z" as the career file has it.
  public static bool Place(string s,out Vector3 p){p=Vector3.zero;if(string.IsNullOrEmpty(s))return false;string[] c=s.Split(',');float x,y,z;if(c.Length<3||!F(c[0],out x)||!F(c[1],out y)||!F(c[2],out z))return false;p=new Vector3(x,y,z);return true;}
  static bool F(string s,out float v){return float.TryParse(s.Trim(),NumberStyles.Float,CultureInfo.InvariantCulture,out v)&&RmMath.Ok(v)&&Math.Abs(v)<20000f;}
 }
 // The suspect the player runs after in a police car: what hitting it does, until it can't go on.
 public static class RmDuty {
  public const float Longest=240f,Lost=420f;
  public static float Hurt(float worn,float speed){return speed>2f&&speed<200f?Math.Min(1f,worn+(speed-2f)*.016f):worn;}
  // The streets it runs away by: on from its own one, no dead ends where there is another way; at the end of one it turns round, if that leads anywhere.
  public static List<RmGraph.Edge> Away(RmGraph g,RmGraph.Edge first,float metres,System.Random r){List<RmGraph.Edge> way=new List<RmGraph.Edge>{first};float sum=first.Len;RmGraph.Edge last=first;for(int k=0;k<90&&sum<metres;k++){int n=last.To,best=-1,back=-1;float bs=-1e9f;List<RmGraph.Edge> o=g.Out[n];for(int i=0;i<o.Count;i++){RmGraph.Edge e=o[i];if(e.Shut)continue;if(e.Seg==last.Seg){back=i;continue;}float s=(float)r.NextDouble()*1.5f-(e.Against?1f:0f)-(g.Open(e.To)<2?4f:0f)-(e.Half<5f?.4f:0f);for(int j=way.Count-1;j>=0&&j>way.Count-14;j--)if(way[j].Seg==e.Seg)s-=1.5f;if(s>bs){bs=s;best=i;}}if(best<0&&back>=0&&g.Open(o[back].To)>1)best=back;if(best<0)break;last=o[best];way.Add(last);sum+=last.Len;}return way;}
  public static float Pace(float worn){return worn>=1f?0f:Mathf.Lerp(62f,16f,worn);} // how fast it can still go (m/s)
 }
}
