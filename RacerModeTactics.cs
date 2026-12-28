using System;
using System.Collections.Generic;
using UnityEngine;
namespace CitiesStreetRacing {
 // v29: how a rival fights. The habits of the city's street races (StreetBook, v24: blocks, rams, turns others round by the tail, shakes
 // off a slipstream or looks for one) in racer mode as well, and on top of them a feint, a shove towards what is in the way, two against the
 // one in front, waiting where a driver can't see them, and a sense for when a risk is worth it.
 public sealed partial class RmPilot {
  public static bool TacticsOn=true; // RaceLabRacer.cfg: tactics
  public StreetRacer Habits;public int Star,Ally; // Star: the block's Id of the one everything turns round (the player); Ally: a rival it works with just now
  public float Careful,Daring; // 0-1: a safe lead, or a hurt car; far behind and not much road left
  public float FoeBrakes=1f; // how early the player brakes: 1 as late as can be, 1.6 much too early (learned over the races)
  public int Feints,Shoves,Waits,Tactics,CopHits;float tactW,feintT,feintSide,shoveRest,feintRest,waitT,waitSide;int feintOf;
  // Told by the race, a few times a second. lead: seconds to whoever is next behind (or, below 0, to the first); left: metres to go.
  public void Sense(float lead,float left,int place){float hurt=Mathf.Clamp01((Car.Damage-.45f)*2.2f);Careful=Mathf.Clamp01((lead-2.5f)/4f)*(left<500f?.6f:1f);Careful=Math.Max(Careful,hurt);if(Style==RmStyle.Smooth)Careful=Math.Max(Careful,.25f);
   Daring=place<=1?0f:Mathf.Clamp01((-lead-.6f)/4f)*Mathf.Clamp01(1.25f-left/2600f)*(1f-hurt);
   float tight=Mathf.Clamp01(Skill*(.85f+.15f*Aggro))+(Style==RmStyle.Weaver?.22f:0f)+.25f*Daring-.3f*Careful;Tightness=Mathf.Clamp(tight,.05f,1f);Contra=Mathf.Clamp(1f+.8f*Careful-.45f*Daring-(Style==RmStyle.Weaver?.25f:0f),.4f,2f);if(Flee){Tightness=Math.Min(1f,Tightness+.2f);Contra=.45f;}} /* (chased: through the thick of it, and down the wrong side; that is where the police get stuck) */
  // (a little slower when nothing is to be gained, a little quicker when everything is)
  public float Mood{get{return TacticsOn?1f-.018f*Careful+.012f*Daring:1f;}}
  float Rnd_(){return (float)r.NextDouble();}
  bool Find(int id,out BrThing o){o=default(BrThing);if(id==0)return false;for(int k=0;k<sides;k++)if(side[k].Id==id){o=side[k];return true;}for(int k=0;k<count;k++)if(near[k].Id==id){o=near[k];return true;}return false;}
  // A place it would like to be because of somebody else (NaN: none); tactW: how much that is worth to it.
  float Tactic(float u,float at){tactW=0f;if(!TacticsOn||!Slips_||Habits==null||Mate||L.Walls||u<12f)return float.NaN;float lo=L.Get(L.Lo,at),hi=L.Get(L.Hi,at);bool straight=V[L.Piece(Math.Min(L.Length-6f,at+u*.8f))]>u*.93f;
   BrThing o,p=default(BrThing);bool star=Find(Star,out o)&&!Flee,cop=false; /* (with the police behind him he has other worries than the star) */for(int k=0;k<sides&&!cop;k++)if(side[k].Kind==BrKind.Police){p=side[k];cop=true;}
   StreetState was=Habits.State,s=StreetBook.Choose(Habits,star?See(o,u):default(StreetSight),cop?See(p,u):default(StreetSight),u,straight,now,Rnd_);if(s!=StreetState.Race&&s!=was)Tactics++;
   if(s!=StreetState.Race&&(star||cop)){BrThing z=star?o:p;float w=Car.HalfWidth+z.Half;switch(s){
     case StreetState.Block:tactW=5f*Mathf.Lerp(.7f,1.3f,Guard);return Mathf.Clamp(z.Lat+z.VL*.3f,lo,hi);
     case StreetState.Attack:if(Careful>.5f)break;if(cop&&(!star||Math.Abs(p.S-Along)<Math.Abs(o.S-Along)))z=p;grudge=z.Id;grudgeT=.5f;tactW=7f;if(z.Kind==BrKind.Police)CopHits++;return Mathf.Clamp(z.Lat+(Lat>z.Lat?w*.75f:-w*.75f),lo,hi);
     case StreetState.Fishtail:if(Careful>.5f)break;grudge=z.Id;grudgeT=.5f;tactW=6f;return Mathf.Clamp(z.Lat+(Lat>z.Lat?.6f:-.6f)*w,lo,hi);
     case StreetState.LeaveTow:{tactW=3f;float to=Lat+Habits.Side*2.6f;if(to<lo||to>hi)to=Lat-Habits.Side*2.6f;return Mathf.Clamp(to,lo,hi);}
     case StreetState.UseTow:tactW=3.5f;return Mathf.Clamp(z.Lat,lo,hi);}}
   if(Flee)return float.NaN;
   if(feintT>0f&&Find(feintOf,out o)&&o.S>Along-1f){feintT-=.1f;float w=Car.HalfWidth+o.Half+.55f;bool show=feintT>2.1f;tactW=show?5f:7f;return Mathf.Clamp(o.Lat+(show?feintSide*w*.62f:-feintSide*w),lo,hi);}feintT=0f;
   if(waitT>0f&&Find(Star,out o)&&o.S-Along>1.5f){waitT-=.1f;tactW=3f;return Mathf.Clamp(o.Lat+waitSide*(Car.HalfWidth+o.Half)*.8f,lo,hi);}waitT=0f;
   float craft=Brain.Level.Craft;
   for(int k=0;k<count;k++){o=near[k];if(o.Kind!=BrKind.Racer||o.Id==Ally&&Ally!=0||o.Id==Friend&&Friend!=0)continue;float reach=o.Long+Car.S.Size.z*.5f,gap=o.S-Along-reach,w=Car.HalfWidth+o.Half;
    // beside him, and something stands or comes at him on his other side: he gets no room to go round it
    if(gap<-reach*.5f&&gap>-reach*1.9f&&now>shoveRest&&Aggro>.42f&&Careful<.4f&&Math.Abs(o.Lat-Lat)<w+1.5f){float sg=o.Lat>Lat?1f:-1f;bool wall_=false;for(int q=0;q<count&&!wall_;q++){BrThing t=near[q];wall_=t.Kind==BrKind.Traffic&&t.S>o.S+4f&&t.S-o.S<Math.Max(8f,u-t.VS)*2.2f&&(t.Lat-o.Lat)*sg>-.6f&&Math.Abs(t.Lat-o.Lat)<t.Half+o.Half+1.2f;}float edge=sg>0f?L.Get(L.Hi,at)-o.Lat:o.Lat-L.Get(L.Lo,at),bend=L.Get(L.K,at+u*.6f);bool outside=Math.Abs(bend)>.012f&&bend*sg<0f&&edge<2.2f;
      if(wall_||outside){Shoves++;shoveRest=now+3.5f;tactW=5.5f;return Mathf.Clamp(o.Lat-sg*(w+.12f),lo,hi);}}
    // close behind him with room on both sides: show him one, take the other
    if(gap>2f&&gap<9f&&u-o.VS>.8f&&u-o.VS<9f&&straight&&now>feintRest&&Math.Abs(o.Lat-Lat)<1.6f){feintRest=now+5f;float left=o.Lat-w-.5f-lo,right=hi-o.Lat-w-.5f;if(left>0f&&right>0f&&Rnd_()<craft*(.25f+.35f*Aggro)){Feints++;feintOf=o.Id;feintSide=left>right?1f:-1f;feintT=2.6f;return Tactic(u,at);} /* (the side with less room is the one he is shown) */
      if(o.Id==Star&&gap<7f&&Rnd_()<craft*.3f){Waits++;waitT=1.4f;waitSide=right>left?1f:-1f;}}}
   return float.NaN;}
  StreetSight See(BrThing o,float u){return new StreetSight{Any=true,Gap=o.S-Along,Side=o.Lat-Lat,Faster=o.VS-u,Reach=o.Long+Car.S.Size.z*.5f,Wide=o.Half+Car.HalfWidth};}
 }

 // How hard the others are, by how often the player had to try: a race should take one go at the start of a career and two or three near its end.
 public static class RmTries {
  public const int Most=3;
  public static float Target(float career){return Mathf.Lerp(1f,2.5f,Mathf.Clamp01(career));}
  // tries: how often this race was lost since it was last won.
  public static float Factor(int tries,float career){float t=Math.Min(Most,Math.Max(0,tries))/Target(career);return t<1f?Mathf.Lerp(1.1f,1f,t):Mathf.Lerp(1f,.84f,t-1f);}
  // Kept as one line, the last two dozen races that were lost: "key:tries;key:tries".
  public const int Kept=24;
  public static int Of(string all,string key){int n;if(!string.IsNullOrEmpty(all))foreach(string p in all.Split(';')){int c=p.LastIndexOf(':');if(c>0&&p.Substring(0,c)==key&&int.TryParse(p.Substring(c+1),out n))return Math.Min(Most,Math.Max(0,n));}return 0;}
  public static string With(string all,string key,int tries){List<string> l=new List<string>();if(!string.IsNullOrEmpty(all))foreach(string p in all.Split(';')){int c=p.LastIndexOf(':');if(c>0&&p.Substring(0,c)!=key)l.Add(p);}if(tries>0)l.Add(key+":"+tries);while(l.Count>Kept)l.RemoveAt(0);return l.Count==0?null:string.Join(";",l.ToArray());}
  // How many shots of nitro rivals may have this far into a career (wins).
  public static int Shots(int wins){return wins<8?1:wins<22?2:wins<45?3:4;}
 }

 public sealed partial class RacerMode {
  // ---- what the race tells its drivers ----
  float senseAt;string tryKey="";float farThick;
  void SenseRace(){if(race==null||clock<senseAt&&senseAt-clock<1f)return;senseAt=clock+.25f;int n=race.Who.Length;RmRunner first=null,second=null;for(int k=0;k<n;k++){RmRunner w=race.Who[k];if(w.Out)continue;if(first==null||w.Place<first.Place){second=first;first=w;}else if(second==null||w.Place<second.Place)second=w;}if(first==null)return;
   int moving=0;for(int k=0;k<blocks.Count;k++)if(!blocks[k].Racer&&blocks[k].V.x*blocks[k].V.x+blocks[k].V.z*blocks[k].V.z>4f)moving++;farThick=Mathf.Lerp(farThick,Mathf.Clamp01(moving/40f),.1f);
   for(int k=0;k<field.Count;k++){Ride r=field[k];RmPilot p=r.Pilot;if(p==null||r.Runner<=0||r.Runner>=n)continue;RmRunner w=race.Who[r.Runner];float v=Mathf.Clamp(r.C.Speed,14f,60f);bool lead=w==first;p.Sense(lead?(second==null?0f:(second.Left-w.Left)/v):(first.Left-w.Left)/v,w.Left,w.Place);p.Star=me.Slot+1;}
   Allies(first);}
  // The two rivals closest behind a player who leads go together: they don't fight each other, one draws the other along, and they come past on both sides.
  void Allies(RmRunner first){bool on=RmPilot.TacticsOn&&first==race.Who[0]&&!race.Free&&Skill>.3f;Ride a=null,b=null;float da=70f,db=70f;for(int k=0;k<field.Count;k++){Ride r=field[k];if(r.Pilot==null)continue;r.Pilot.Ally=0;r.Pilot.Brain.Prefer=0;if(!on||r.Runner<=0||r.Runner>=race.Who.Length||r.Pilot.Style==RmStyle.Bruiser)continue;float d=race.Who[r.Runner].Left-first.Left;if(d<0f)continue;if(d<da){b=a;db=da;a=r;da=d;}else if(d<db){b=r;db=d;}}
   if(a==null||b==null||db-da>28f)return;a.Pilot.Ally=b.Slot+1;b.Pilot.Ally=a.Slot+1;a.Pilot.Brain.Prefer=-1;b.Pilot.Brain.Prefer=1;}
  // Out of sight there is no traffic to steer round: there they go as fast as somebody gets on who has some (what they would lose in it).
  void FarPace(Ride r,RmPilot p,float dt){bool away=(r.C.P-city.Focus).sqrMagnitude>185f*185f;float top=r.C.S.Top*Mathf.Lerp(.86f,.62f,farThick),want=away&&!p.Home&&!p.Flee?top:99f;p.FarCap=want>98f?(p.FarCap>r.C.Speed+25f?99f:p.FarCap+12f*dt):Mathf.MoveTowards(Mathf.Min(p.FarCap,r.C.Speed+6f),want,7f*dt);}
  // A driver joins a race: his habits, the style he is known for.
  void Fits(Ride r){RmPilot p=r.Pilot;if(p==null)return;uint h=2166136261;foreach(char c in r.Name??"")h=(h^c)*16777619;float rough=2f*p.Aggro*Mathf.Lerp(.5f,1f,Mathf.Clamp01(Skill*1.3f));StreetRacer s=StreetBook.Of(h,p.Skill,rough);if(p.Style==RmStyle.Bruiser){s.Rams=true;s.Fishtails|=p.Skill>.6f;}else if(p.Style==RmStyle.Blocker)s.Blocks=true;else if(p.Style==RmStyle.Smooth)s.Rams=s.Fishtails=false;else if(p.Style==RmStyle.Sprinter){s.UsesTow=true;p.Brain.Level.Fuel=Mathf.Clamp01(p.Brain.Level.Fuel+.3f);}p.Habits=s;p.FoeBrakes=Mathf.Clamp(Career.Num("brakes",100)/100f,1f,2f);p.FarCap=99f;
   int most=RmTries.Shots(Wins)+(p.Style==RmStyle.Sprinter?1:0);if(rules.Skill<0f&&r.Tag!="boss"&&r.C.S.Shots>most){r.C.S.Shots=most;r.C.Shots=most;}}

  // ---- how often this race was tried ----
  static string TryKey(RmEvent e){return e==null?"":((int)e.Kind)+"."+Mathf.RoundToInt(e.Start.x/20f)+"."+Mathf.RoundToInt(e.Start.z/20f);}
  float Tried(RmEvent e,float skill){tryKey="";if(!StreetBook.Adapt||e==null||e.Kind==RmKind.Cones)return skill;tryKey=TryKey(e);return Mathf.Clamp01(skill*RmTries.Factor(RmTries.Of(Career.Get("tries"),tryKey),Mathf.Clamp01(Wins/60f)));}
  void TriedEnd(bool won_){if(tryKey.Length==0)return;string was=Career.Get("tries");Career.Set("tries",RmTries.With(was,tryKey,won_?0:Math.Min(RmTries.Most,RmTries.Of(was,tryKey)+1)));tryKey="";CareerDirty=true;}

  // ---- where the player brakes, seen race after race ----
  bool brakeOn;
  void BrakeSeen(){if(race==null||phase!=Phase.Race||raceLine==null||!raceLine.Done||me==null)return;RmCar c=me.C;float u=c.U;bool on=me.In.Brake>.35f&&u>17f&&c.Grounded;if(!on){if(me.In.Brake<.05f)brakeOn=false;return;}if(brakeOn)return;brakeOn=true;int h=meHint;float lat,s=raceLine.Find(c.P,ref h,40,out lat);if(Math.Abs(lat)>12f)return;float need=0f,to=0f;for(int i=h;i<raceLine.N&&raceLine.S[i]-s<u*4f;i++){float k=Math.Abs(raceLine.K[i]);if(k<.014f)continue;float v=Mathf.Sqrt(c.S.Grip*.92f/k),d=raceLine.S[i]-s;if(v>u-4f)continue;float x=(u*u-v*v)/(2f*c.S.Brake*.85f);if(x-d>need-to||to==0f){need=x;to=d;}}
   if(to<6f||need<5f)return;float now_=Mathf.Clamp(to/need,.7f,2.2f);int was=Career.Num("brakes",100);Career.Set("brakes",Mathf.RoundToInt(Mathf.Lerp(was,now_*100f,.12f)));}
 }
}
namespace CitiesStreetRacing {
 // The order of the checkpoints in a hunt, thought over again at every one of them.
 public static class RmHunt {
  // From here, going this way: the shortest way round as far as this driver can see that; busy: where others will be in a moment (somebody there already makes a checkpoint a little less attractive).
  public static int[] Order(Vector3 at,Vector3 v,List<int> left,Vector3[] cp,List<Vector3> busy,float skill,System.Random r){int n=left.Count;float[] w=new float[n];for(int i=0;i<n;i++){w[i]=1f+(1f-Mathf.Clamp01(skill))*.35f*(float)r.NextDouble();for(int k=0;k<busy.Count;k++)if(Far(busy[k],cp[left[i]])<60f)w[i]+=.06f;}
   Vector3 from=at+Vector3.ClampMagnitude(new Vector3(v.x,0f,v.z)*2.5f,90f);List<int> rest=new List<int>(),o=new List<int>();for(int i=0;i<n;i++)rest.Add(i);Vector3 p=from;while(rest.Count>0){int b=0;float bd=1e18f;for(int i=0;i<rest.Count;i++){float d=Far(cp[left[rest[i]]],p)*w[rest[i]];if(d<bd){bd=d;b=i;}}o.Add(rest[b]);p=cp[left[rest[b]]];rest.RemoveAt(b);}
   int passes=skill>.75f?6:skill>.4f?2:0;for(int q=0;q<passes;q++){bool better=false;for(int i=0;i<n-1;i++)for(int k=i+1;k<n;k++){float was=Leg(from,o,i-1,i,left,cp)*(i==0?w[o[0]]:1f)+(k+1<n?Leg(from,o,k,k+1,left,cp):0f),now=Far(i>0?cp[left[o[i-1]]]:from,cp[left[o[k]]])*(i==0?w[o[k]]:1f)+(k+1<n?Far(cp[left[o[i]]],cp[left[o[k+1]]]):0f);if(now<was-1f){o.Reverse(i,k-i+1);better=true;}}if(!better)break;}
   int[] z=new int[n];for(int i=0;i<n;i++)z[i]=left[o[i]];return z;}
  static float Leg(Vector3 from,List<int> o,int a,int b,List<int> left,Vector3[] cp){return Far(a<0?from:cp[left[o[a]]],cp[left[o[b]]]);}
  static float Far(Vector3 a,Vector3 b){float x=a.x-b.x,z=a.z-b.z;return Mathf.Sqrt(x*x+z*z);}
 }
}
