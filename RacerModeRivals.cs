using System;
using System.Collections.Generic;
using System.IO;
using ColossalFramework.UI;
using UnityEngine;
namespace CitiesStreetRacing {
 // Racer mode: the races (where they start, the grid, the rules, the finish) and what the other drivers see and do.
 public sealed partial class RacerMode {
  // The other racers (v20: RacerModePilot.cs): the pilot at the wheel, which runner of the race it is (Runner), its next checkpoint along its own line and, in a hunt, their order.
  sealed partial class Ride {internal RmPilot Pilot;internal int Runner=-1,NextGate;internal int[] GateOrder;internal int Rank_;internal float Belongs,Effort,Talent=.5f,LostFor,ShotRest,OverFor;}

  // What the drivers steer round: traffic, thrown cars, each other.
  void Traffic(){blocks.Clear();MateBlocks();foreach(RmMover m in city.Close)blocks.Add(new RmDriver.Block{Id=-(m.Id+1)-(m.Parked?70000:0),P=m.P,V=m.V,F=new Vector3(Mathf.Sin(m.Yaw),0f,Mathf.Cos(m.Yaw)),Half=m.Size.x*.5f,Long=m.Size.z*.5f,Stop=m.Stop,Sig=m.Sig});
   for(int i=0;i<city.Thrown.Count;i++){RmThrown w=city.Thrown[i];if(w.Info==null||!RmMath.Ok(w.B.P)||!RmMath.Ok(w.B.V))continue;RmBody b=w.B;Vector3 f=b.Q*Vector3.forward;f.y=0f;float m=f.magnitude;bool flat=m>.5f;blocks.Add(new RmDriver.Block{Id=-(200000+w.Id),P=new Vector3(b.P.x,b.P.y-b.Half.y,b.P.z),V=new Vector3(b.V.x,0f,b.V.z),F=flat?f/m:Vector3.zero,Half=Math.Max(b.Half.x,b.Half.y*.8f),Long=flat?b.Half.z*m:Math.Max(b.Half.x,b.Half.y)});}}
  readonly List<RmDriver.Block> seen=new List<RmDriver.Block>();
  // `seen`: what this one steers round. (The far ones see no traffic: cheap, and nobody is watching.)
  void Around(Ride r){seen.Clear();if((r.C.P-city.Focus).sqrMagnitude<170f*170f)seen.AddRange(blocks);foreach(Ride o in rides)if(o!=r&&!(r.Cop&&o==me)&&(o.C.P-r.C.P).sqrMagnitude<90f*90f)seen.Add(new RmDriver.Block{Racer=true,Cop=o.Cop,Id=o.Slot+1,P=o.C.P,V=o.C.V,F=o.C.Forward,Half=o.C.S.Size.x*.5f,Long=o.C.S.Size.z*.5f});}
  // What everybody but the player does now.
  RmInput Mind(Ride r,float dt,bool go){if(r.Cop)return CopDrive(r,dt);if(r==grudge&&race==null)return Tail_(r,dt,grudgeNow==GrudgeDo.Rams?0f:13f,true,me.C.P);if(r==coach)return CoachDrive(r,dt);if(race!=null&&race.Free&&r.Runner>0)return race.Tag!=null?TagDrive(r,dt,go):GameDrive(r,dt,go);RmPilot p=r.Pilot;if(p==null)return new RmInput{Hand=true};RmCar c=r.C;
   RmRunner w=race!=null&&r.Runner>0&&r.Runner<race.Who.Length?race.Who[r.Runner]:null;
   if(!go){p.ToGo=3.8f-clock;return p.Think(dt,seen,false);} /* (Rules says GO at 3.8 s) */
   if(p.L==null)return new RmInput{Hand=true,Throttle=1f}; /* (its line is still being laid: a moment at most) */
   // how hard it tries: by its place in the pack, never in the last few hundred metres
   float want=w!=null&&race.Who[0].Done<0f&&!race.Who[0].Out?RmPilot.TacticsOn?RmRace.Space(race.Who[0].Left-w.Left,r.Rank_,field.Count,StreetBook.Skill(Skill),race.Who[0].Left):RmRace.Effort(race.Who[0].Left-w.Left,r.Belongs,race.Who[0].Left):0f;r.Effort=Mathf.MoveTowards(r.Effort,want,.4f*dt);
   c.Scale=RmRace.Drive(r.Effort,StreetBook.Skill(Skill)); /* (v24: as good as the player has turned out to be) */c.TopScale=Mathf.Lerp(.9f,1.03f,r.Talent)*Mathf.Lerp(1f,c.Scale,.7f);p.Gain=(1f+.04f*r.Effort)*p.Mood;FarPace(r,p,dt);
   // caught by the police: that was its race
   if(r.Law.Caught){p.Lost=false;if(w!=null&&w.Done<0f)OutOf(w,"busted");return Pulled(r);}
   p.Flee=r.Law.Chased;p.UseNitro=!p.Home;p.UsePower=Skill>.3f&&!p.Home;if(p.Flee)Fleeing(r,p);
   if(w!=null&&(w.Done>=0f||w.Out)||r.NextGate>=LastGate(p)){p.Home=true;r.OverFor+=dt;p.Limit=Mathf.Min(Mathf.Max(0f,26f-r.OverFor*4.5f),Mathf.Sqrt(Mathf.Max(0f,p.L.Length-8f-p.Along)*9f));} /* (over the line: it rolls out and stops at the side) */
   c.Refill(1f/Mathf.Lerp(38f,20f,r.Talent),dt);
   Around(r);RmInput i=p.Think(dt,seen,true);if(p.UsePower)RivalShock(r);
   bool fell=c.P.y<-200f;if(p.Lost&&!fell&&c.Speed>8f&&Math.Abs(p.Lat)<8f)p.Lost=false; /* (it got out by itself) */
   if(fell||p.Lost){if(p.Home&&!fell){p.Lost=false;return i;}r.LostFor+=dt;if(fell||!Cornered(r)&&(r.LostFor>3f||!Watched(c.P)&&!Watched(p.L.On(p.L.Piece(p.Spot())))))BackOn(r);}else r.LostFor=0f;
   return i;}
  static int LastGate(RmPilot p){return p.L!=null&&p.L.Gate!=null?p.L.Gate.Length:int.MaxValue;}
  // Would the player see something appear or vanish there?
  bool Watched(Vector3 p){if(Loose)return OnScreen(p);Camera k=Camera.main;if(k==null)return false;Vector3 d=p-k.transform.position;float m=d.magnitude;return m<8f||m<80f&&Vector3.Dot(d,k.transform.forward)>.45f*m;}
  // A driver that is stuck or gone is put back on its line, where there is room for it.
  void BackOn(Ride r){r.C.Blown=false;/* (on good tyres, as the player: RmStrip.PutBack) */if(r.Pilot!=null){r.LostFor=0f;if(r.Pilot.L==null){r.C.Put(safe-Vector3.up*250f,0f);return;}r.Pilot.BackOn();r.C.P+=Vector3.up*.2f;return;}
   RmPath p=r.Ai==null?null:r.Ai.Path;if(p==null||r.Ai.Chase){Vector3 q;float y;if(city.Snap(r.C.P,90f,r.C.Forward,out q,out y))r.C.Put(q,y);return;}Vector3 d;Vector3 at=p.At(r.Ai.Along+4f,out d);r.C.Put(at+Vector3.up*.2f,Mathf.Atan2(d.x,d.z));r.C.V=r.C.Forward*8f;}
  // The shock wave of another racer (Focus and Ram its pilot sees to): when there is somebody right in front of it. The player gets half of what the others get.
  void RivalShock(Ride r){RmCar c=r.C;if(c.S.Power!=RmPower.Shock||c.PowerLeft>0f||c.Meter<.5f||c.Speed<15f||!c.Grounded)return;Vector3 f=c.Forward;Ride hit=null;bool spare=Math.Abs(clock-shockedMe)<25f; /* (the player not again and again) */
   foreach(Ride o in rides){if(o==r||o==me&&spare)continue;Vector3 d=o.C.P-c.P;float a=d.x*f.x+d.z*f.z,s=d.x*f.z-d.z*f.x;if(a<5f||a>32f||Math.Abs(s)>2f+a*.2f||Math.Abs(d.y)>3f)continue;hit=o;break;}
   if(hit==null||!c.UsePower())return;
   foreach(Ride o in rides){if(o==r)continue;Vector3 d=o.C.P-c.P;float a=d.x*f.x+d.z*f.z,s=d.x*f.z-d.z*f.x;if(a<0f||a>40f||Math.Abs(s)>3f+a*.25f||Math.Abs(d.y)>3f)continue;float k=o==me?.5f:1f;o.C.V*=1f-.35f*k;o.C.V+=new Vector3(f.z,0f,-f.x)*((s>=0f?4.5f:-4.5f)*k);o.C.YawRate+=(s>=0f?1.4f:-1.4f)*k;if(o==me){shockedMe=clock;shake=Mathf.Max(shake,.6f);Popup(r.Name.ToUpperInvariant()+" USED A SHOCKWAVE",1.2f,Hue(RmPower.Shock));}}
   List<RmMover> near=new List<RmMover>();foreach(RmMover m in city.Close){Vector3 d=m.P-c.P;float a=d.x*f.x+d.z*f.z,s=d.x*f.z-d.z*f.x;if(a>-3f&&a<45f&&Math.Abs(s)<3f+a*.3f&&!m.Fixed&&m.Mass<12000f&&!RmHooks.Taken(m))near.Add(m);}
   Shocked(r,-3f,45f,3f,.3f);
   foreach(RmMover m in near){Vector3 d=m.P-c.P;float a=d.x*f.x+d.z*f.z,s=d.x*f.z-d.z*f.x,g=1f-Mathf.Max(0f,a)/70f;city.Throw(m,m.V,m.P+Vector3.up*.3f,(new Vector3(f.z,0f,-f.x)*(s>=0f?6f:-6f)+f*4f+Vector3.up*4.5f)*(g*m.Mass));}
   if(RaceFx.Me!=null&&(c.P-me.C.P).sqrMagnitude<150f*150f)for(int k=0;k<24;k++){Vector3 w=RmMath.Axis(Vector3.up,(k/23f-.5f)*1.5f)*f;RaceFx.Me.RmSmoke(c.P+w*3f+Vector3.up*.6f,c.V+w*30f,1.6f,.6f,new Color(.9f,.95f,1f,.45f),1f,.3f);}}

  // ---- the racing lines ----
  // A line is worked out a little at a time (RmLine.Work): at most 3 ms of a frame while the count runs, 1 ms in the race,
  // the stretch somebody reaches first before the others. Until a stretch has its turn they drive it along their lane.
  readonly List<RmLine> laying=new List<RmLine>();readonly List<Ride> unlaid=new List<Ride>();RmLine raceLine;int meHint;float shockedMe;readonly System.Diagnostics.Stopwatch layClock=new System.Diagnostics.Stopwatch();
  void LayLines(){if(race==null||laying.Count==0&&unlaid.Count==0)return;
   // a hunter's own way: one a frame
   if(unlaid.Count>0){Ride r=unlaid[0];unlaid.RemoveAt(0);if(r.Pilot!=null&&!r.Gone){RmLine l=null;try{l=RaceWay(current,r);}catch(Exception ex){Debug.LogWarning("[RaceLab] Racer mode, a driver's way: "+ex.Message);}if(l==null){l=raceLine;r.GateOrder=null;}if(!l.Done&&!laying.Contains(l))laying.Add(l);r.Pilot.Take(l);}return;}
   double most=phase==Phase.Count?3.0:1.0;layClock.Reset();layClock.Start();
   do{RmLine next=null;float least=1e9f;for(int i=laying.Count-1;i>=0;i--){RmLine l=laying[i];if(l.Done){l.Work();laying.RemoveAt(i);continue;}float at=l.S[Mathf.Max(0,l.Ready-1)],by=l==raceLine?at-me.C.Speed:1e8f;for(int k=0;k<field.Count;k++)if(field[k].Pilot!=null&&field[k].Pilot.L==l)by=Math.Min(by,at-field[k].Pilot.Along);if(by<least){least=by;next=l;}}
    if(next==null)break;next.Work();}while(layClock.Elapsed.TotalMilliseconds<most);
   // the speeds for it: one driver a frame, the one that needs it first
   Ride first=null;float d=1e9f;for(int k=0;k<field.Count;k++){RmPilot p=field[k].Pilot;if(p==null||!p.Stale)continue;float x=p.L.S[Mathf.Min(p.L.N-1,p.L.From)]-p.Along;if(x<d){d=x;first=field[k];}}
   if(first!=null&&(d<700f||raceLine==null||first.Pilot.L.Done))first.Pilot.Plan();}
  // What a street has standing in it that its kerb does not tell: trees and posts down the middle, cars parked along the side.
  readonly Dictionary<NetInfo,RmBed> beds=new Dictionary<NetInfo,RmBed>();
  RmBed RoadBed(ushort seg){NetInfo n=NetManager.instance.m_segments.m_buffer[seg].Info;RmBed b=new RmBed();if(n==null||n.m_lanes==null||beds.TryGetValue(n,out b))return b;try{b=RoadBed(n);}catch(Exception){b=new RmBed();} /* (a workshop road with something missing: just its kerbs) */beds[n]=b;return b;}
  static RmBed RoadBed(NetInfo n){float edge=0f,inner=1e9f,side=1e9f;bool f=false,back=false;foreach(NetInfo.Lane l in n.m_lanes){if(l==null)continue;float x=Math.Abs(l.m_position),h=l.m_width*.5f;
     if((l.m_vehicleType&VehicleInfo.VehicleType.Car)!=0&&(l.m_laneType&(NetInfo.LaneType.Vehicle|NetInfo.LaneType.TransportVehicle))!=0){edge=Math.Max(edge,x+h);inner=Math.Min(inner,x-h);if((l.m_finalDirection&NetInfo.Direction.Forward)!=0)f=true;if((l.m_finalDirection&NetInfo.Direction.Backward)!=0)back=true;}
     else if(l.m_laneType==NetInfo.LaneType.Parking)side=Math.Min(side,x-h);}
   float mid=0f;foreach(NetInfo.Lane l in n.m_lanes){if(l==null||l.m_laneProps==null||l.m_laneProps.m_props==null)continue;bool turned=(l.m_finalDirection&NetInfo.Direction.Both)==NetInfo.Direction.Backward||(l.m_finalDirection&NetInfo.Direction.AvoidBoth)==NetInfo.Direction.AvoidForward; /* (as NetLane.RenderInstance has it: things stand to the right of a lane's own way) */foreach(NetLaneProps.Prop q in l.m_laneProps.m_props){if(q==null||q.m_probability<=0)continue;float w=.3f;PropInfo pi=q.m_finalProp;if(q.m_finalTree==null){if(pi==null||pi.m_generatedInfo==null)continue;Vector3 z=pi.m_generatedInfo.m_size;if(z.y<.7f||q.m_position.y>1.2f||Math.Min(z.x,z.z)<.05f)continue;w=Mathf.Clamp(Math.Min(z.x,z.z)*.5f,.1f,1.5f);if(z.y>3f*Math.Min(z.x,z.z))w=.2f; /* (a lamp post: its foot, not its arm) */}
      float x=Math.Abs(l.m_position+(turned?-q.m_position.x:q.m_position.x));if(x+w<=inner+.4f&&x<3f)mid=Math.Max(mid,x+w);else if(x-w>edge-.6f)side=Math.Min(side,x-w);}}
   return new RmBed{Mid=mid,Kerb=side<1e8f?Math.Max(side,edge*.9f):0f,OneWay=f!=back};}

  // ================================================================== the races
  void NewEvents(){lay=0;List<RmEvent> own;if(!FreshEvents(out own))return;int many=RmMix.Count(own.Count),spare=3;ChoiceBegin(many);for(int k=0;k<many;k++){RmEvent e=Place(RmMix.Kinds[k],RmMix.Lengths[k]);if(e==null&&spare-->0)e=Place(RmKind.Sprint,2200f+500f*k);if(e==null)continue;Suit(e);Choose(e);events.Add(e);}
   events.AddRange(own);
   HookEvents();Beams();}
  // An empty list, where races can start, and the player's own routes. (v22: apart, another car draws the list a piece a frame: RacerModeRaceChoice.cs)
  bool FreshEvents(out List<RmEvent> own){own=null;events.Clear();if(graph==null)return false;int here=graph.Nearest(me.C.P);if(here<0)return false;graph.Spread(here,3200f);List<int> far=new List<int>();foreach(int n in graph.Reached)if(graph.Open(n)>2&&graph.Dist(n)>140f)far.Add(n);if(far.Count==0)foreach(int n in graph.Reached)if(n!=here)far.Add(n);
   starts.Clear();starts.AddRange(far);noLaps=false;
   // the player's own routes from the Race maker are all in it; the rest is one of each kind (RmMix), as far as there is room
   own=new List<RmEvent>();foreach(Track t in Tracks.All){RmEvent e=Mine(t);if(e!=null)own.Add(e);}return true;}
  readonly List<int> starts=new List<int>();bool noLaps; // where races can start; noLaps: the streets here go round nowhere (not tried again and again)
  // One race of this kind somewhere near, away from the others' beams (null: the streets don't allow it).
  RmEvent Place(RmKind k,float length,int from=0,int upto=99){if(k==RmKind.Cross){if(!DirtOn)return null;for(int t=from;t<12&&t<upto;t++){try{RmEvent o=PopTrack();if(o!=null)return o;}catch(Exception ex){DirtBad("a pop-up track",ex);return null;}}return null;}if(k==RmKind.Rally&&!DirtOn)return null;bool loop=k==RmKind.Circuit||k==RmKind.Tag||k==RmKind.Knock;if(loop&&noLaps||graph==null)return null;int most=loop?6:12;for(int tries=from;tries<most&&tries<upto&&starts.Count>0;tries++){int n=starts[rnd.Next(starts.Count)];if(n>=graph.P.Count)return null;if(k==RmKind.Rally&&graph.Gravel.Count>0)for(int q=0;q<40&&!graph.Out[n].Exists(o=>graph.Gravel.Contains(o.Seg));q++){int z=starts[rnd.Next(starts.Count)];if(z<graph.P.Count)n=z;}float room=tries<most*2/3?260f:20f;bool close=false;foreach(RmEvent o in events)if((o.Start-graph.P[n]).sqrMagnitude<room*room)close=true;if(close||NearGarage(graph.P[n],30f))continue;RmEvent e=RmEvent.Make(graph,n,k,length,rnd);if(e!=null){e.Name=Title(e);return e;}if(loop&&tries>2){noLaps=true;return null;}}return null;}
  static readonly string[] Words={"Run","Dash","Gauntlet","Rush","Shootout","Chase","Burn"};
  string Title(RmEvent e){string a="";try{ushort seg=0;float b=1e9f;List<RmRoad> l=new List<RmRoad>();city.Roads(e.Start,60f,l);foreach(RmRoad r in l){if(!r.Drive)continue;float d=(r.C[r.C.Length/2]-e.Start).sqrMagnitude;if(d<b){b=d;seg=r.Seg;}}if(seg!=0)a=NetManager.instance.GetSegmentName(seg);}catch(Exception){}return string.IsNullOrEmpty(a)?RmEvent.KindNames[(int)e.Kind]:a+" "+Words[rnd.Next(Words.Length)];}
  RmEvent Mine(Track t){RmEvent e=TrackPlay.Event(t,graph,rnd);if(e!=null&&e.Own==null&&t.Play.Closed&&!t.Play.Jumps&&TrackPlay.OneWay(e.Kind))e.Pro=true;return e;} // (v28: with all the options of the Race maker, TrackPlay.cs)
  // The race whose beam the player is parked in.
  RmEvent At(){if(phase!=Phase.Roam||me.C.Speed>9f)return null;foreach(RmEvent e in events){Vector3 d=e.Start-me.C.P;if(d.x*d.x+d.z*d.z<15f*15f&&Math.Abs(d.y)<8f)return e;}return null;}
  static float At2(RmRace r,int k){return r.Who[k].Done;}

  void StartRace(RmEvent e){string no;if(!PlayerLife.CanRace(out no)){No(no,HudGold);return;}if(SlipOn()||NoRaceNow())return;if(e.Offer!=null&&!ProEnter(e))return;RmRules q=e.R??RmRules.None;bool go=true;Dress_Career(e,ref q,ref go);if(go)Begin(e,q);} // (who is in it: the crew, rivals who remember, hookmen who only race their own class)
  internal void Begin(RmEvent e){StartRace(e);}
  internal RmRules rules=RmRules.None; // what the race that is on (or was the last) is run under
  // Out of the race (busted, knocked out, wrecked): for good, `why` in a word for the lists.
  void OutOf(RmRunner w,string why){if(w==null||w.Out||w.Done>=0f)return;w.Out=true;w.OutAt=race!=null?race.Time:0f;w.Why=why;}
  // A race set up and its grid filled. Everything that starts one comes through here (q: RacerModeRules.cs).
  internal void Begin(RmEvent e,RmRules q){if(!Allowed(e,q))return;TestDone(false);Ride with=Partner(e,q);bool roll=with!=null; /* (roll: off from where they both are, RacerModePlayRace.cs) */EndRace(false);Alone(with);float Skill=q.Skill>=0f?q.Skill:Tried(e,RacerMode.Skill);if(q.Skill>=0f)tryKey="";int Rivals=q.Foes!=null?q.Foes.Length:RmEvent.Others(e.Kind,q.Rivals>=0?q.Rivals:RacerMode.Rivals);foreach(Ride c in new List<Ride>(cops))Drop(c);heat=0f;
   laying.Clear();unlaid.Clear();raceLine=null;meHint=0;shockedMe=0f;passed.Clear(); /* (it goes by the clock, which starts again) */RmLine line=RaceWay(e,null);if(line==null){Popup("NO WAY THROUGH - THE STREETS HAVE CHANGED",2.5f,Color.red);graph=RmGraph.Read();NewEvents();return;}
   q=Staked(e,q,Rivals,Skill);JobCar(e,q);rules=q;notes.Clear();current=e;int n=Mathf.Clamp(Rivals,0,7);string[] names=new string[n+1];names[0]=PlayerName;List<string> pool=new List<string>(Names);
   List<VehicleInfo> fast=Field(q);
   RmSpec stock=Stock(me.Info,false);won=0;if(roll){names[1]=with.Name;Join(with,line);}
   for(int k=0;k<=n&&!roll;k++){int slot=k==0?n:k-1; /* (the player starts at the back) */Vector3 dir;float s;Vector3 at=line.Grid(e.Start,slot,n,out dir,out s);float yaw=Mathf.Atan2(dir.x,dir.z);ClearSpot(at,6f);
    if(k==0){me.C.S=SpecOf(me.Info,false,me.B);me.C.Put(at+Vector3.up*.2f,yaw);me.C.Shots=me.C.S.Shots;me.C.Meter=0f;me.C.Draft=0f;Repair(me);safe=at;safeYaw=yaw;continue;}
    RmFoe foe=q.Foes!=null?q.Foes[k-1]:null;VehicleInfo info=foe!=null&&foe.Model.Length>0?PrefabCollection<VehicleInfo>.FindLoaded(foe.Model):null;if(info==null||info.m_generatedInfo==null)info=fast[rnd.Next(fast.Count)];if(foe!=null&&foe.Name.Length>0)names[k]=foe.Name;else{int w=rnd.Next(pool.Count);names[k]=pool[w];pool.RemoveAt(w);}Ride r=Make(info,Color.HSVToRGB((float)rnd.NextDouble(),.55f+.45f*(float)rnd.NextDouble(),.35f+.65f*(float)rnd.NextDouble()),at+Vector3.up*.2f,yaw,names[k],null);
    // the same league as the player's car as it left the factory; their own parts are about as good as the player's (so what the player buys counts)
    r.B=RmTune.Rival(rnd,me.B==null?0f:me.B.Mean(Shop.Free),Skill);r.Paint=r.B.Paint(r.Paint,0f);if(foe!=null){if(foe.B!=null){r.B=foe.B.Copy();r.Paint=r.B.Paint(Own(info),0f);}if(foe.Mate)r.Tag="mate";else if(foe.Boss)r.Tag="boss";}Shod(r.B);RmSpec z=Stock(info,false);z.Top=Mathf.Lerp(z.Top,stock.Top,.7f);z.Accel=Mathf.Lerp(z.Accel,stock.Accel,.6f);r.C.S=RmTune.Apply(z,r.B,true);r.C.Shots=r.C.S.Shots;r.Talent=foe!=null&&q.Foes!=null&&foe.Name.Length>0?Mathf.Clamp01(foe.Talent):Mathf.Clamp01(Skill*.9f+.24f*(float)rnd.NextDouble()-.07f);r.Pilot=new RmPilot(r.C,rnd.Next(),r.Talent){Told=true};r.Pilot.Be(RmNature.Of(names[k]),r.Talent);r.Pilot.Brain.Book=BookOf(names[k]);r.Runner=k;Fits(r);if(e.Kind==RmKind.Hunt)unlaid.Add(r);else if(!e.Open){r.Pilot.Take(line);r.Pilot.Hint=line.Piece(s);}r.C.Meter=0f;field.Add(r);}
   // the best of them up front, the last one where the player can get at it
   List<Ride> order=new List<Ride>(field);order.Sort((a,b)=>(b.Talent*8f+b.C.S.Top*.12f).CompareTo(a.Talent*8f+a.C.S.Top*.12f));for(int k=0;k<order.Count;k++){order[k].Belongs=RmRace.Slot(k,order.Count,Skill);order[k].Rank_=k;}
   raceLine=line;if(e.Kind!=RmKind.Hunt&&!e.Open)laying.Add(line); /* (in a hunt everybody has a way of their own) */
   race=new RmRace(e,names){Gate=e.Kind==RmKind.Hunt||e.Open?null:line.Gate};phase=roll?Phase.Race:Phase.Count;clock=0f;counted=4;if(roll)race.Time=-RollFor;else{haveCam=false;camYaw=me.C.Yaw;}foreach(GameObject b in beams)if(b!=null)b.SetActive(false);Popup(e.Name.ToUpperInvariant(),2.2f,Color.white);SetUp(q,Skill);Racing();HookRace();}
  // The cars its rules let in: the class (the player's own when they don't say) and the category; never none.
  List<VehicleInfo> Field(RmRules q){List<VehicleInfo> fast=Fast();int cl=q.Class;CarFacts m=CarBook.Of(MyOwn);if(cl<0&&m!=null)cl=m.Class;List<VehicleInfo> l=new List<VehicleInfo>();bool under=q.Class>=0&&q.Tag.Length==0&&!q.Slip&&!q.Rolling; /* (v22: an ordinary race for a class has nobody from above it) */for(int far=0;far<4&&l.Count<4;far++)for(int i=0;i<fast.Count;i++){CarFacts f=fastFacts[i];if(f==null||Math.Abs(f.Class-cl)!=far||under&&f.Class>cl||q.Kind>=0&&(int)f.Kind!=q.Kind||q.Kind<0&&f.Bike!=(m!=null&&m.Bike))continue;l.Add(fast[i]);}if(q.Kind<0&&!(m!=null&&m.Bike))DirtField(l,fast,cl,under);if(l.Count==0)l.AddRange(fast);if(l.Count==0)l.Add(me.Info);return l;}
  // The cars that may race, with what they are (fastFacts, in the same order): looked up once, and again when the player changes who may. When nobody may, everybody does.
  // (a car's name is a new string every time it is asked for, and the settings are a list of hundreds: 5 ms and a lot of garbage each time)
  static VehicleInfo[] fastOf;static AssetChoice[] fastBy;static int fastElse;static List<VehicleInfo> fastCars=new List<VehicleInfo>();static readonly List<CarFacts> fastFacts=new List<CarFacts>();
  static List<VehicleInfo> Fast(){VehicleInfo[] all=Cars();AssetChoice[] by=Assets.Choices;int other=Assets.DefaultChance;if(all==fastOf&&by==fastBy&&other==fastElse)return fastCars;
   Dictionary<string,int> d=new Dictionary<string,int>(by.Length);for(int i=by.Length-1;i>=0;i--)d[by[i].Name]=by[i].Chance;List<VehicleInfo> l=new List<VehicleInfo>();fastFacts.Clear();for(int pass=0;pass<2&&l.Count==0;pass++)foreach(VehicleInfo v in all){if(v==null)continue;CarFacts f=CarBook.Of(v);string n=f!=null?f.Model:v.name;int c;if(pass==0&&(d.TryGetValue(n,out c)?c:other)<=0)continue;l.Add(v);fastFacts.Add(f);}
   fastCars=l;fastOf=all;fastBy=by;fastElse=other;return l;} /* (a new list: whoever keeps the old one sees that it is) */
  // The streets a driver takes: through the checkpoints; in a hunt each in an order of its own, which sets off along the same street as the grid stands on.
  RmGraph.Edge gridStreet;List<RmGraph.Edge> raceStreets;List<int> raceLegs; // (v29: for the other streets there are, RacerModeWays.cs)
  RmLine RaceWay(RmEvent e,Ride r){if(e.Own!=null)return e.Own.Line(e);List<RmGraph.Edge> way=new List<RmGraph.Edge>();List<int> legs=new List<int>(),order=new List<int>();for(int k=0;k<e.Cp.Length;k++)order.Add(k);if(e.Arena)order.RemoveRange(1,order.Count-1); /* (only for the grid) */
   if(r!=null){way.Add(gridStreet);order.Clear();List<int> left=new List<int>();for(int k=0;k<e.Cp.Length;k++)left.Add(k);Vector3 p=graph.P[gridStreet.To];while(left.Count>0){int best=0;float bd=1e18f;for(int k=0;k<left.Count;k++){float d=(e.Cp[left[k]]-p).magnitude*(.8f+.5f*(float)rnd.NextDouble());if(d<bd){bd=d;best=k;}}p=e.Cp[left[best]];order.Add(left[best]);left.RemoveAt(best);}}
   List<Vector3> gates=new List<Vector3>();if(!graph.Lay(e,order,city.Road,way,legs,gates))return null;if(r==null){gridStreet=way[0];raceStreets=way;raceLegs=legs;}else r.GateOrder=order.ToArray();
   RmLine done=RmLine.Start(way,city.Road,RmHooks.Side,gates,legs,RoadBed);if(done!=null&&r==null&&e.Pro)ProNarrow(done);return done;}
  // v29: in a hunt everybody thinks again at every checkpoint: which way round is the shortest from here, and where the others are going just now. False: he keeps to what he had in mind.
  bool Rehunt(Ride r,RmPilot p){try{if(!RmPilot.TacticsOn||laying.Count>2||p.Lost||!p.Car.Grounded||p.Car.Speed<6f||Math.Abs(p.Lat)>9f)return false;int n=r.GateOrder.Length-r.NextGate;if(n<3)return false;List<int> left=new List<int>();for(int k=r.NextGate;k<r.GateOrder.Length;k++)left.Add(r.GateOrder[k]);List<Vector3> busy=new List<Vector3>();foreach(Ride o in rides)if(o!=r&&!o.Cop&&o.C.Speed>8f)busy.Add(o.C.P+o.C.V*3f);
    int[] to=RmHunt.Order(r.C.P,r.C.V,left,current.Cp,busy,p.Skill,rnd);bool same=true;for(int k=0;k<n&&same;k++)same=to[k]==left[k];if(same)return false;int from;RmGraph.Edge on;if(!graph.Street(r.C.P,city.Road,out from,out on))return false;Vector3 d=graph.P[on.To]-graph.P[from];if(d.x*r.C.V.x+d.z*r.C.V.z<0f){bool ok=false;foreach(RmGraph.Edge e in graph.Out[on.To])if(e.Seg==on.Seg&&e.To==from){on=e;ok=true;break;}if(!ok)return false;}
    List<RmGraph.Edge> way=new List<RmGraph.Edge>{on};List<int> legs=new List<int>();List<Vector3> gates=new List<Vector3>();if(!graph.Lay(current,new List<int>(to),city.Road,way,legs,gates))return false;RmLine l=RmLine.Start(way,city.Road,RmHooks.Side,gates,legs,RoadBed);if(l==null||l.Gate==null||l.Gate.Length!=n)return false;int h=0;float lat,s=l.Find(r.C.P,ref h,80,out lat);if(Math.Abs(lat)>10f||s>l.Gate[0]-20f)return false;
    laying.Add(l);p.Take(l);p.Hint=h;p.Along=s;r.GateOrder=to;r.NextGate=0;return true;}catch(Exception ex){if(brainErrors++<5)Debug.LogWarning("[RaceLab] Racer mode, a hunter's new order: "+ex.Message);return false;}}
  void Repair(Ride r){r.C.Mend();if(r.Body!=null){Crumple.OwnEnd(r.Body);r.Body=Crumple.OwnNew(r.Info);}}
  // Traffic, parked cars and wrecks standing on the grid are taken off it for a while.
  struct Parted {internal ushort Id;internal float At;internal Vector3 P;internal bool Parked,Reroute;}readonly List<Parted> parted=new List<Parted>();
  void ClearSpot(Vector3 at,float r){city.Sweep(at,r,w=>parted.Add(new Parted{Id=w.Id,At=Time.time,P=w.B.P,Parked=w.Parked,Reroute=w.Reroute}));foreach(RmMover m in city.Around(at,r)){if(m.Fixed||RmHooks.Taken(m)&&!m.Parked)continue;city.Forget(m);if(m.Parked){RmHooks.HiddenParked[m.Id]=true;parted.Add(new Parted{Id=m.Id,At=Time.time,P=m.P,Parked=true});continue;}RmHooks.Hidden[m.Id]=true;RmHooks.Hold(m.Id,m.Info,m.P,RmMath.Axis(Vector3.up,m.Yaw));parted.Add(new Parted{Id=m.Id,At=Time.time,P=m.P});}}
  void ClearParted(bool all){for(int k=parted.Count-1;k>=0;k--){Parted p=parted[k];if(!all){if(phase==Phase.Count||Time.time-p.At<7f)continue;bool busy=false;foreach(Ride r in rides)if((r.C.P-p.P).sqrMagnitude<30f*30f)busy=true;if(busy)continue;}if(p.Parked)RmHooks.HiddenParked[p.Id]=false;else RmHooks.Let(p.Id,p.Reroute);parted.RemoveAt(k);}}

  void Rules(float dt){LayLines();
   if(phase==Phase.Count){int left=3-(int)(clock-.8f);if(clock>.8f&&left<counted&&left>=0){counted=left;if(left>0){Popup(left.ToString(),.9f,new Color(1f,.75f,.2f),true);sound.Beep(false);}else{Popup("GO!",1f,new Color(.4f,1f,.4f),true);sound.Beep(true);phase=Phase.Race;race.Time=0f;RouteGo();}}return;}
   if(race!=null&&(phase==Phase.Race||phase==Phase.Done)){race.Time+=dt;if(phase==Phase.Race)Clocked(dt);SenseRace();BrakeSeen();
    {bool took=race.At(0,me.C.P);if(took&&phase==Phase.Race){sound.Gate();RmRunner w=race.Who[0];if(w.Done>=0f)Over(RmWhy.Finished);else if(current.Loop&&w.Got%current.Cp.Length==0)Popup(race.Lap(0)==current.Laps?"FINAL LAP":"LAP "+race.Lap(0),1.6f,Color.white);if(phase==Phase.Race)Gated(w);Racing();}}
    for(int k=0;k<field.Count;k++){Ride r=field[k];if(r.Runner<=0||r.Runner>=race.Who.Length)continue;RmRunner w=race.Who[r.Runner];RmPilot p=r.Pilot;if(p==null||p.L==null||p.L.Gate==null||r.GateOrder==null&&current.Kind==RmKind.Hunt){race.At(r.Runner,r.C.P);continue;}
     w.At=r.C.P;if(r.NextGate<p.L.Gate.Length&&p.Along>=p.L.Gate[r.NextGate]-3f){race.Pass(r.Runner,r.GateOrder!=null?r.GateOrder[r.NextGate]:-1);r.NextGate++;if(r.GateOrder!=null&&current.Kind==RmKind.Hunt&&r.NextGate<p.L.Gate.Length){if(Rehunt(r,p))continue;}if(current.Loop&&r.NextGate%current.Cp.Length==0)p.Relearn();}w.Near=r.NextGate<p.L.Gate.Length&&r.GateOrder==null?Mathf.Max(0f,RmCuts.ToGate(p,r.NextGate)):-1f;}
    PlayerPlace();
    race.Rank();Judged(dt);if(phase==Phase.Race)Markers();}
   else Beacons();
   Cops(dt);}
  // Where the player is on the race's line (they may be on any other street).
  void PlayerPlace(){RmRunner w=race.Who[0];w.Near=-1f;if(race.Gate==null||raceLine==null||w.Got>=race.Gate.Length)return;float to=race.Gate[w.Got],from=w.Got>0?race.Gate[w.Got-1]:0f,lat,s=raceLine.Find(me.C.P,ref meHint,60,out lat);
   if(Math.Abs(lat)<30f&&s>from-80f&&s<to+40f)w.Near=Mathf.Max(0f,to-s);else{Vector3 d=current.Cp[w.Got%current.Cp.Length]-me.C.P;d.y=0f;meHint=raceLine.Piece(Mathf.Clamp(to-d.magnitude,from,to));}}
  // The one way out of a race that was run: finished, busted, out of time, knocked out, wrecked. (Leaving it early: Forfeit, in EndRace.)
  internal void Over(RmWhy why){if(race==null||phase!=Phase.Race&&phase!=Phase.Count)return;bool done=why==RmWhy.Finished;if(!done)OutOf(race.Who[0],why==RmWhy.Busted?"busted":why==RmWhy.TimeUp?"out of time":why==RmWhy.KnockedOut?RmRace.Knocked:why==RmWhy.Wrecked?"wrecked":"left");
   phase=Phase.Done;endAt=clock;race.Rank();int p=race.Who[0].Place;if(done)StreetBook.Result(p,race.Who.Length);TriedEnd(done&&p==1);Races++;won=0;if(done){if(p==1&&race.Who.Length>1)Wins++;won=Worth_(RmTune.Prize(current.Length,race.Who.Length-1,rules.Skill>=0f?rules.Skill:Skill,p)*rules.Pay*RealPay);Shop.Pay(won);
    Popup(race.Who.Length==1?Alone_()??"FINISHED  "+RmDraw.Clock(race.Who[0].Done):p==1?"YOU WIN!":RmDraw.Place(p).ToUpperInvariant()+" PLACE",4f,p==1?new Color(1f,.85f,.25f):Color.white,true);}
   else if(why!=RmWhy.Busted)Popup(why==RmWhy.TimeUp?"OUT OF TIME":why==RmWhy.KnockedOut?"KNOCKED OUT":"WRECKED",3.5f,new Color(1f,.45f,.3f),true);
   HookOver(why,p);if(done){Did(RmDeed.RaceDone,p,rules.Tag);if(p==1&&race.Who.Length>1)Did(RmDeed.RaceWon,race.Who.Length-1,rules.Tag);}SaveShop();SaveCareer();Save();foreach(GameObject b in gates)if(b!=null)b.SetActive(false);GatesNow();}
  void EndRace(bool say){if(race!=null){if((phase==Phase.Race||phase==Phase.Count)&&me!=null){Try(delegate{HookOver(RmWhy.Forfeit,race.Who.Length);SaveShop();SaveCareer();});}HookAway();}rules=RmRules.None;foreach(Ride r in new List<Ride>(field))Drop(r);field.Clear();race=null;current=null;GatesOut();laying.Clear();unlaid.Clear();raceLine=null;phase=Phase.Roam;foreach(GameObject b in gates)if(b!=null)Destroy(b);gates.Clear();if(say)Popup("RACE LEFT",1.5f,Color.white);Settle_();}
  void ToRoam(){EndRace(false);graph=RmGraph.Read();NewEvents();}
 }
}
