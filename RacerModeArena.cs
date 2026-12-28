using System;
using System.Collections.Generic;
using UnityEngine;
namespace CitiesStreetRacing {
 // v27: capture the flag, paint the town, frenzy, and what lies on the streets in them (the rules: RacerModeArenaRules.cs).
 // They have no line: whoever drives in them takes the streets to where they want to be, as the police do (CopMind.Go).
 public sealed partial class RacerMode {
  sealed partial class Ride {internal RmPerks Perks;internal int Aim_=-1;internal float AimFor;} // Aim_: the checkpoint it drives to (paint)
  int arenaErrors;void ArenaBad(string what,Exception ex){if(arenaErrors++<6)Debug.LogWarning("[RaceLab] Racer mode, the game in the streets ("+what+"): "+ex);}
  RmPickField picks;readonly List<GameObject> arenaMarks=new List<GameObject>();int arenaKey=int.MinValue,paintNear=-1,arenaBest;bool pickTold;readonly int[] paintBusy=new int[8];
  static readonly Color[] RunnerTone={new Color(1f,.82f,.2f),new Color(1f,.22f,.18f),new Color(.25f,.55f,1f),new Color(.35f,1f,.4f),new Color(.75f,.4f,1f),new Color(1f,.5f,.1f),new Color(.2f,.95f,.95f),new Color(1f,.5f,.8f)};
  static readonly Color Nobody=new Color(.75f,.77f,.82f),FlagTone=new Color(1f,.9f,.2f),HomeTone=new Color(.35f,1f,.5f);
  static Color Tone_(int runner){return runner<0?Nobody:RunnerTone[runner%RunnerTone.Length];}
  static string FrenzyKey{get{return "play.frenzy";}}

  void ArenaSet(float skill){int n=race.Who.Length;pickTold=false;paintNear=-1;arenaKey=int.MinValue;arenaBest=Career.Num(FrenzyKey);
   if(current.Kind==RmKind.Flag)race.Game=new RmCapture(n,current.Start,current.Cp,RmCapture.Seconds(n),RmCapture.ToWin,rnd);else if(current.Kind==RmKind.Paint)race.Game=new RmPaint(n,current.Cp,RmPaint.Seconds(current.Cp.Length));else race.Game=new RmFrenzy(current.Cp,current.Start,skill,me.C.S.Top,rnd);
   flagAt=current.Start;foreach(Ride r in field){r.Pilot.Told=false;r.Aim_=-1;}for(int i=0;i<paintBusy.Length;i++)paintBusy[i]=-1;if(RmMore.On(Mo.Picks))try{picks=new RmPickField(PickSpots(),current.Kind==RmKind.Frenzy?7:9,n==1,rnd);}catch(Exception ex){picks=null;ArenaBad("the pickups",ex);}ArenaMarks();}
  void ArenaClear(){foreach(GameObject g in arenaMarks)if(g!=null)Destroy(g);arenaMarks.Clear();picks=null;arenaKey=int.MinValue;foreach(Ride r in rides)if(r.Perks!=null){r.Perks.Clear();r.Perks=null;}}
  // Half way along streets of these blocks, in the middle of the carriageway.
  Vector3[] PickSpots(){List<Vector3> l=new List<Vector3>();int at=graph.Nearest(current.Start);if(at<0)return l.ToArray();graph.Spread(at,current.Kind==RmKind.Paint?800f:1000f);HashSet<ushort> seen_=new HashSet<ushort>();List<RmGraph.Edge> all=new List<RmGraph.Edge>();foreach(int k in graph.Reached)foreach(RmGraph.Edge e in graph.Out[k])if(!e.Shut&&e.Len>45f&&seen_.Add(e.Seg))all.Add(e);
   for(int t=0;t<all.Count&&l.Count<44;t++){int k=t+rnd.Next(all.Count-t);RmGraph.Edge e=all[k];all[k]=all[t];all[t]=e;RmRoad r=city.Road(e.Seg);if(r==null||!r.Drive||r.C==null||r.C.Length<2)continue;Vector3 p=r.C.Length==2?(r.C[0]+r.C[1])*.5f:r.C[r.C.Length/2];if(!RmMath.Ok(p)||(p-current.Start).sqrMagnitude<60f*60f)continue;bool near=false;foreach(Vector3 q in l)if((q-p).sqrMagnitude<55f*55f){near=true;break;}if(!near)l.Add(p);}return l.ToArray();}

  // ---- the rules, once a step, when the cars have moved (from Judged) ----
  void GameRules(float dt){RmGame g=race.Game;RmCapture f=g as RmCapture;RmPaint p=g as RmPaint;RmFrenzy z=g as RmFrenzy;int n=race.Who.Length,others=0;for(int k=1;k<n;k++)if(!race.Who[k].Out)others++;
   if(picks!=null)picks.Tick(dt);for(int k=0;k<n;k++){Ride r=Runs(k);if(r==null)continue;if(r.Perks!=null)r.Perks.Tick(r.C.S,dt);if(race.Who[k].Out||picks==null)continue;int got=picks.Take(r.C.P);if(got>=0)Picked(r,(RmPick)got);}
   if(f!=null)FlagRules(f,dt);
   else if(p!=null){for(int k=0;k<n;k++){if(race.Who[k].Out){p.Leave(k);continue;}Ride r=Runs(k);if(r==null)continue;int was=-1,q=PaintAt(p,k,r.C.P,out was);if(q<0)continue;r.Aim_=-1;paintBusy[k]=-1;if(k==0){sound.Gate();if(was>0)Popup("TAKEN FROM "+HudUpper(race.Who[was].Name),1.1f,Tone_(0));}else if(was==0)Popup(HudUpper(race.Who[k].Name)+" TOOK ONE OF YOURS",1.2f,Tone_(k));}}
   else if(z!=null&&z.Drive(me.C.P)){sound.Gate();beeped=99;Popup("+"+Mathf.RoundToInt(z.More)+" s",1.3f,new Color(.45f,1f,.55f),true);if(z.Got==arenaBest+1&&arenaBest>0)Popup("YOUR BEST SO FAR",1.6f,HudGold);}
   if(n>1&&others==0&&!g.Over)g.Over=true;bool end=g.Tick(dt)||g.Over;
   int s=Mathf.CeilToInt(g.Left);if(s<=10&&s>0&&s!=beeped&&(z==null||z.Hold<=0f)){beeped=s;sound.Beep(false);}
   if(!end)return;foreach(RmRunner w in race.Who)if(!w.Out)w.Done=race.Time;race.Rank();Over(RmWhy.Finished);}
  static int PaintAt(RmPaint p,int k,Vector3 at,out int was){was=-1;for(int i=0;i<p.Cp.Length;i++){Vector3 d=at-p.Cp[i];if(p.Owner[i]!=k&&d.x*d.x+d.z*d.z<RmPaint.Reach*RmPaint.Reach){was=p.Owner[i];break;}}return p.Drive(k,at);}
  void FlagRules(RmCapture f,float dt){Ride it=f.It>=0?Runs(f.It):null;if(f.It>=0&&(it==null||race.Who[f.It].Out)){f.Drop(flagAt);it=null;Popup("THE FLAG LIES IN THE STREET",1.8f,FlagTone);}
   if(it==null){flagAt=f.P;for(int k=0;k<race.Who.Length;k++){Ride r=Runs(k);if(r==null||race.Who[k].Out||!f.Grab(k,r.C.P))continue;FlagSaid(k,-1);break;}Closer(dt);return;}
   flagAt=it.C.P;it.Trail.Put(it.C.P,it.C.Speed);
   int who=f.It;if(f.Bring(who,it.C.P)){int k=who;if(k==0){Popup("FLAG "+f.Got[0]+" OF "+f.Goal+" IS HOME",2.2f,HudGold,true);sound.Beep(true);}else{Popup(HudUpper(it.Name)+" BROUGHT IT HOME: "+f.Got[k]+" OF "+f.Goal,2.2f,Tone_(k));sound.Beep(false);}Anew(it);flagAt=f.P;return;}
   if(f.Rest<=0f)for(int k=0;k<race.Who.Length;k++){if(k==f.It||race.Who[k].Out)continue;Ride r=Runs(k);if(r==null)continue;Vector3 d=r.C.P-it.C.P;if(d.sqrMagnitude>100f||Math.Abs(d.y)>2f)continue;if(!RmTag.Near(RmTag.Gap(it.C.P,it.C.Forward,it.C.S.Size.z*.5f,it.C.HalfWidth,r.C.P,r.C.Forward,r.C.S.Size.z*.5f,r.C.HalfWidth),it.C.Speed))continue;int was=f.It;if(f.Steal(k)){it.C.V*=it==me?.8f:RmCapture.Shaken;FlagSaid(k,was);break;}}
   Closer(dt);}
  static void Anew(Ride r){if(r.Hunter!=null)r.Hunter.Reset();}
  void FlagSaid(int now,int was){Ride r=Runs(now);Anew(r);if(now==0){Popup(was>0?"YOU TOOK IT FROM "+HudUpper(race.Who[was].Name)+": BRING IT HOME":"YOU HAVE THE FLAG: BRING IT HOME",2f,HudGold);sound.Beep(true);}else{Popup(HudUpper(r.Name)+(was==0?" TOOK YOUR FLAG":" HAS THE FLAG"),1.8f,was==0?new Color(1f,.5f,.35f):Color.white);if(was==0)sound.Beep(false);}}
  // Something was picked up.
  void Picked(Ride r,RmPick k){float s=RmPicks.Secs[(int)k];bool mine=r==me;if(k==RmPick.Clock){RmFrenzy z=race.Game as RmFrenzy;if(z!=null)z.Hold=Math.Max(z.Hold,s);}else if(k==RmPick.Nitro)r.C.Shots=r.C.S.Shots;
   else if(k==RmPick.Slow){for(int i=0;i<race.Who.Length;i++){Ride o=Runs(i);if(o==null||o==r||race.Who[i].Out)continue;Perk_(o,k,s);if(o.C.Speed>12f)o.C.V*=.8f;if(o==me)Popup(HudUpper(r.Name)+" SLOWS YOU DOWN",1.6f,RmPicks.Tone[(int)k]);}}else Perk_(r,k,s);
   if(mine){sound.Gate();Popup(RmPicks.Names[(int)k],1.6f,RmPicks.Tone[(int)k]);if(!pickTold){pickTold=true;HudSay(RmPicks.Does[(int)k],0);}}if(RaceFx.Me!=null&&(r.C.P-me.C.P).sqrMagnitude<120f*120f)RaceFx.Me.RmSparks(r.C.P+Vector3.up*.9f,Vector3.up,6f,r.C.V*.6f,true);}
  static void Perk_(Ride r,RmPick k,float s){if(r.Perks==null)r.Perks=new RmPerks();r.Perks.Give(r.C.S,k,s);}

  // ---- where to ----
  // A place that stays where it is, for the player (the streets there are lit up on the map).
  bool GameTo(out Vector3 to){to=Vector3.zero;RmCapture f=race.Game as RmCapture;if(f!=null){if(f.It>0)return false;to=f.It==0?f.Home:f.P;return true;}RmPaint p=race.Game as RmPaint;if(p!=null){paintNear=p.Near(0,me.C.P,paintNear);if(paintNear<0)return false;to=p.Cp[paintNear];return true;}RmFrenzy z=race.Game as RmFrenzy;if(z==null||z.At<0)return false;to=z.Cp[z.At];return true;}

  // One of the others at the wheel.
  RmInput GameDrive(Ride r,float dt,bool go){RmCar c=r.C;RmRunner w=race.Who[r.Runner];if(!go)return new RmInput{Hand=true,Throttle=clock>2.6f?1f:0f};if(r.Law.Caught)OutOf(w,"busted");if(w.Out||phase==Phase.Done)return new RmInput{Brake=c.Speed>1f?.6f:0f,Hand=c.Speed<=1f};
   c.Scale=race.Game is RmCapture&&((RmCapture)race.Game).It==r.Runner?1.12f:1f;c.TopScale=Mathf.Lerp(.86f,1f,r.Talent)*Mathf.Lerp(.88f,1f,Skill)*(race.Game is RmCapture&&((RmCapture)race.Game).It==0?.95f:1f); /* (a hair slower behind the player with the flag: there are several of them) */if(c.P.y<-200f){Vector3 q;float y;if(city.Snap(flagAt,160f,c.Forward,out q,out y))c.Put(q+Vector3.up*.3f,y);return new RmInput();}
   if(r.Hunter==null){r.Ai=new RmDriver(c,rnd.Next()){Skill=Mathf.Lerp(.6f,.95f,r.Talent)};r.Hunter=new CopMind(c,r.Ai,rnd.Next(),()=>graph,Street_);}
   seen.Clear();if((c.P-me.C.P).sqrMagnitude<170f*170f)seen.AddRange(blocks);
   RmCapture f=race.Game as RmCapture;RmPaint p=race.Game as RmPaint;Ride prey=null;Vector3 to=current.Start;
   if(f!=null){if(f.It==r.Runner)to=f.Home;else if(f.It<0)to=f.P;else{prey=Runs(f.It);if(prey==null)to=f.P;else if(r.Runner%3==0&&(prey.C.P-f.Home).sqrMagnitude>240f*240f){to=f.Home;prey=null;if((c.P-to).sqrMagnitude<60f*60f)return new RmInput{Brake=c.Speed>4f?.5f:0f,Hand=c.Speed<=4f};}}} /* (one in three waits for it near the home) */
   else if(p!=null){r.AimFor-=dt;if(r.Aim_<0||r.AimFor<=0f||p.Owner[r.Aim_]==r.Runner){int a=p.Aim(r.Runner,c.P,c.Forward,paintBusy,rnd);if(a!=r.Aim_)Anew(r);r.Aim_=a;r.AimFor=14f;if(r.Runner<paintBusy.Length)paintBusy[r.Runner]=a;}to=r.Aim_<0?current.Start:p.Cp[r.Aim_];}
   foreach(Ride o in rides)if(o!=r&&o!=prey&&(o.C.P-c.P).sqrMagnitude<4900f)seen.Add(new RmDriver.Block{Racer=true,P=o.C.P,V=o.C.V,Half=o.C.S.Size.x*.5f,Long=o.C.S.Size.z*.5f});
   RmInput h;if(prey!=null){float far=(prey.C.P-c.P).magnitude;h=f.Rest>.3f&&far<14f?new RmInput{Brake=.4f}:r.Hunter.Think(dt,prey.C,prey.Trail,2,true,prey.C.P+prey.C.V*Mathf.Clamp(far/60f,.6f,3f),seen);}else h=r.Hunter.Go(dt,to,seen);
   if(r.Hunter.Lost){r.Hunter.Reset();Vector3 q;float y;if(((c.P-me.C.P).sqrMagnitude>50f*50f&&!InPicture(c.P)||++r.Stuck>2)&&city.Snap(c.P,60f,c.Forward,out q,out y)){r.Stuck=0;c.Put(q+Vector3.up*.2f,y);c.V=c.Forward*6f;}}return h;}

  // ---- what is seen ----
  // The lights that mark places, made anew when something about them has changed.
  void ArenaMarks(){if(race==null||race.Game==null)return;RmCapture f=race.Game as RmCapture;RmPaint p=race.Game as RmPaint;RmFrenzy z=race.Game as RmFrenzy;
   if(p!=null){while(arenaMarks.Count<p.Cp.Length)arenaMarks.Add(null);for(int i=0;i<p.Cp.Length;i++){string n="RaceLab paint "+p.Owner[i];if(arenaMarks[i]!=null&&arenaMarks[i].name==n)continue;if(arenaMarks[i]!=null)Destroy(arenaMarks[i]);arenaMarks[i]=Mark_(p.Cp[i],Tone_(p.Owner[i]),p.Owner[i]<0?.2f:.34f,3f,30f);arenaMarks[i].name=n;}return;}
   int key=f!=null?f.It*100+f.At+(f.It<0?(int)f.P.x*1000:0):z!=null?z.Got*100+z.At:0;if(key!=arenaKey){arenaKey=key;foreach(GameObject g in arenaMarks)if(g!=null)Destroy(g);arenaMarks.Clear();
    if(f!=null){arenaMarks.Add(Mark_(f.Home,HomeTone,.3f,5f,44f));if(f.It!=0)arenaMarks.Add(Mark_(f.It<0?f.P:flagAt,FlagTone,.32f,f.It<0?3f:1.1f,f.It<0?34f:24f));}else if(z!=null&&z.At>=0)arenaMarks.Add(Mark_(z.Cp[z.At],new Color(.7f,1f,.15f),.34f,5f,44f));}
   if(f!=null&&f.It>0&&arenaMarks.Count>1&&arenaMarks[1]!=null)arenaMarks[1].transform.position=flagAt+Vector3.up*12f;}
  GameObject Mark_(Vector3 at,Color c,float a,float r,float high){c.a=a;GameObject g=Beam(c,r,high);g.transform.position=at+Vector3.up*(high*.5f-1f);return g;}

  static Mesh[] pickMesh;static Mesh flagMesh;
  static readonly Quaternion Still=new Quaternion(0f,0f,0f,1f);
  void ArenaDraw(RenderManager.CameraInfo info){if(race==null||race.Game==null)return;if(pickMesh==null){pickMesh=new Mesh[5];for(int i=0;i<5;i++)pickMesh[i]=FxDraw.Own(FxShape.Pick(i),"RaceLab pickup "+i);flagMesh=FxDraw.Own(FxShape.Flag(),"RaceLab flag");}
   Vector3 eye=info.m_position;float t=RaceFx.Clock,day=FxShaders.Day,lit=Mathf.Lerp(.75f,1.05f,day);if(picks!=null&&phase!=Phase.Done)for(int i=0;i<picks.On.Length;i++){if(!picks.There(i))continue;Vector3 at=picks.At(i);float d=(at-eye).sqrMagnitude;if(d>420f*420f)continue;int k=(int)picks.Kind[i];Vector3 q=at+Vector3.up*(RmPicks.Up+.12f*Mathf.Sin(t*2.2f+i));FxDraw.Put(pickMesh[k],FxDraw.Cover,q,RmMath.Axis(Vector3.up,Mathf.Repeat(t*1.6f+i,Mathf.PI*2f)),new Vector3(1.25f,1.25f,1.25f),RmPicks.Tone[k],lit,1f);FxDraw.Halo(q,info.m_rotation,3.2f,RmPicks.Tone[k],FxTune.HaloGlow*.6f,.45f);}
   RmCapture f=race.Game as RmCapture;if(f!=null){Ride it=f.It>=0?Runs(f.It):null;Vector3 at=it==null?f.P:(RmMath.Ok(it.Drawn)?it.Drawn:it.C.P)+Vector3.up*(it.C.S.Size.y*.92f)-it.C.Forward*(it.C.S.Size.z*.28f);float yaw=it==null?Mathf.Repeat(t*.8f,Mathf.PI*2f):it.C.Yaw;float s=it==null?1.7f:1f;if((at-eye).sqrMagnitude<500f*500f)FxDraw.Put(flagMesh,FxDraw.Cover,at,RmMath.Axis(Vector3.up,yaw),new Vector3(s,s,s),FlagTone,lit,1f);}
   if(race.Game is RmPaint)for(int k=1;k<race.Who.Length;k++){Ride r=Runs(k);if(r==null||race.Who[k].Out||!RmMath.Ok(r.Drawn)||(r.Drawn-eye).sqrMagnitude>300f*300f)continue;FxDraw.Halo(r.Drawn+Vector3.up*(r.C.S.Size.y+.7f),info.m_rotation,1.1f,Tone_(k),FxTune.HaloGlow,.8f);}
   for(int k=0;k<race.Who.Length;k++){Ride r=Runs(k);if(r==null||r.Perks==null||!RmMath.Ok(r.Drawn))continue;for(int i=0;i<r.Perks.Left.Length;i++)if(r.Perks.Left[i]>0f){FxDraw.Halo(r.Drawn+Vector3.up*.25f,info.m_rotation,4.2f,RmPicks.Tone[i],FxTune.HaloGlow*.5f,.4f*Mathf.Clamp01(r.Perks.Left[i]*2f));break;}}}

  // ---- the words ----
  string ScoreWords(int i,bool shortly){int s=race.Tag!=null?(int)race.Tag.Held[i]:race.Game.Score(i);if(race.Tag!=null)return shortly?s+" s":Mathf.RoundToInt(race.Tag.Held[i])+" s with the flag";return shortly?s.ToString():s+(race.Game is RmCapture?s==1?" flag":" flags":s==1?" checkpoint":" checkpoints");}
  void GameWords(){RmGame g=race.Game;RmCapture f=g as RmCapture;RmPaint p=g as RmPaint;RmFrenzy z=g as RmFrenzy;int key=f!=null?f.It*100+f.Got[0]:p!=null?p.Best()*100+p.Score(0)+p.Score(p.Best())*10000:z.Got*10+(z.Hold>0f?1:0);
   if(key!=wordKey){wordKey=key;if(f!=null){wordCheck=f.It==0?"BRING IT HOME":f.It>0?HudUpper(race.Who[f.It].Name)+" HAS THE FLAG":"GET THE FLAG";wordLap=f.Got[0]+" / "+f.Goal+(f.Goal==1?" FLAG":" FLAGS");}
    else if(p!=null){int b=p.Best();wordCheck=p.Score(b)==0?"PAINT THE CHECKPOINTS":b==0?"YOU LEAD":HudUpper(race.Who[b].Name)+" LEADS WITH "+p.Score(b);wordLap=p.Score(0)+" / "+p.Cp.Length+" YOURS";}
    else{wordCheck=z.Hold>0f?"THE CLOCK STANDS STILL":arenaBest>0?"YOUR BEST: "+arenaBest:"AS MANY AS YOU CAN";wordLap=z.Got+(z.Got==1?" CHECKPOINT":" CHECKPOINTS");}}
   hud.Lap=wordLap;hud.Checks=wordCheck;hud.Part=f!=null?f.Got[0]/(float)f.Goal:p!=null?p.Score(0)/(float)p.Cp.Length:Mathf.Clamp01(z.Got/(float)Math.Max(10,arenaBest+1));checkKey=lapKey=-1;
   if(p!=null)for(int i=0;i<hud.Rows&&i<8;i++)if(ranks[i]!=null&&!ranks[i].Out)hud.RowC[i]=Tone_(Array.IndexOf(race.Who,ranks[i]));}
  string GameLine(RmEvent e,int n){return e.Kind==RmKind.Flag?"first to bring "+RmCapture.ToWin+" flags home, "+n+" others":e.Kind==RmKind.Paint?e.Cp.Length+" checkpoints, most of them win, "+n+" others":"alone, until the clock runs out"+(Career.Num(FrenzyKey)>0?"  -  best "+Career.Num(FrenzyKey)+" checkpoints":"");}

  // ================================================================== all of it
  partial void OnLeave_Arena(){ArenaClear();if(pickMesh!=null)foreach(Mesh m in pickMesh)if(m!=null)Destroy(m);pickMesh=null;if(flagMesh!=null)Destroy(flagMesh);flagMesh=null;}
  partial void OnFrame_Arena(float dt){if(race==null||race.Game==null||phase==Phase.Done&&arenaMarks.Count==0)return;try{if(phase==Phase.Done){foreach(GameObject g in arenaMarks)if(g!=null)Destroy(g);arenaMarks.Clear();return;}ArenaMarks();}catch(Exception ex){ArenaBad("its lights",ex);}}
  partial void OnDraw_Arena(RenderManager.CameraInfo info){try{ArenaDraw(info);}catch(Exception ex){ArenaBad("drawing",ex);}}
  partial void OnOver_Arena(RmWhy why,int place){try{if(race==null||race.Game==null)return;foreach(Ride r in rides)if(r.Perks!=null)r.Perks.Clear();RmFrenzy z=race.Game as RmFrenzy;if(z==null||why!=RmWhy.Finished){if(why==RmWhy.Finished&&race.Game is RmPaint&&place==1&&race.Game.Score(0)==current.Cp.Length)notes.Add("Every checkpoint in your color: nobody got one back");return;}
    int best=Career.Num(FrenzyKey);notes.Add(z.Got+(z.Got==1?" checkpoint":" checkpoints")+(z.Got>best?best>0?", a new best (it was "+best+")":", your first try":", your best is "+best));if(z.Got>best){Career.Set(FrenzyKey,z.Got);RmRep.Gain(Career,5+2*z.Got);CareerDirty=true;}}catch(Exception ex){ArenaBad("the results",ex);}}
  partial void OnMap_Arena(){try{if(race==null||race.Game==null||phase==Phase.Done)return;RmCapture f=race.Game as RmCapture;RmPaint p=race.Game as RmPaint;RmFrenzy z=race.Game as RmFrenzy;
    if(picks!=null){for(int i=0;i<picks.On.Length;i++)if(picks.There(i)){Color c=RmPicks.Tone[(int)picks.Kind[i]];map.Named=RmPicks.Short[(int)picks.Kind[i]];map.Kind="Pickups";map.Dot(picks.At(i),2.8f,c,false);}}
    if(f!=null){map.Named="Home";map.Kind="Capture the flag";map.Dot(f.Home,6.5f,HomeTone,f.It==0);if(f.It!=0){map.Named="The flag";map.Dot(flagAt,6f,FlagTone,true);}}
    else if(p!=null)for(int k=0;k<p.Cp.Length;k++){map.Named=p.Owner[k]<0?"Nobody's":p.Owner[k]==0?"Yours":race.Who[p.Owner[k]].Name+"'s";map.Kind="Checkpoints";map.Dot(p.Cp[k],k==paintNear?6f:4.8f,Tone_(p.Owner[k]),k==paintNear);}
    else if(z!=null&&z.At>=0){map.Named="The next checkpoint";map.Kind="Frenzy";map.Dot(z.Cp[z.At],6f,new Color(.7f,1f,.15f),true);}}catch(Exception ex){ArenaBad("the map",ex);}}
  // What the player has of the pickups now, and for how long.
  partial void OnGui_Arena(){if(race==null||race.Game==null||phase!=Phase.Race||menu||HudMode==2)return;RmFrenzy z=race.Game as RmFrenzy;float S=RmDraw.K,w=236f*S,y=me.Law.Chased?132f*S:96f*S;for(int i=0;i<5;i++){float left=i==(int)RmPick.Clock?z!=null?z.Hold:0f:me.Perks!=null?me.Perks.Left[i]:0f;if(left<=0f)continue;Rect r=new Rect((RmDraw.W-w)*.5f,y,w,44f*S);Color c=RmPicks.Tone[i];RmDraw.Plate(r,c);RmDraw.Plain(new Rect(r.x+16f*S,r.y+3f*S,w,28f*S),i==(int)RmPick.Slow?"SLOWED DOWN":RmPicks.Names[i],16f,Color.white);RmDraw.Bar(new Rect(r.x+16f*S,r.y+33f*S,w-32f*S,5f*S),left/RmPicks.Secs[i],c);y+=50f*S;}}
 }

 // What the pickups and the flag look like: plain solid shapes, each to be told from the others from afar. (white: the color comes when they are drawn)
 public sealed partial class FxShape {
  // Turned round the upright axis: a ring of n corners at each height.
  void Turned(int n,float[] y,float[] r,float[] w,float twist=0f){int f=V.Count;for(int k=0;k<y.Length;k++)for(int i=0;i<=n;i++){float a=twist+i*Mathf.PI*2f/n;P(Mathf.Sin(a)*r[k],y[k],Mathf.Cos(a)*r[k],1f,w[k]*(.72f+.28f*Mathf.Sin(a+.6f)));}for(int k=0;k+1<y.Length;k++)for(int i=0;i<n;i++){int b=f+k*(n+1)+i;Quad(b,b+n+1,b+n+2,b+1);}}
  // A ring standing upright, R to the middle of its body, t thick.
  void Ring(float R,float t,float deep,float up,float white){const int n=22,m=6;int f=V.Count;for(int i=0;i<=n;i++){float a=i*Mathf.PI*2f/n;for(int k=0;k<=m;k++){float b=k*Mathf.PI*2f/m,q=R+t*Mathf.Cos(b);P(Mathf.Sin(a)*q,up+Mathf.Cos(a)*q,deep*Mathf.Sin(b),1f,white*(.62f+.38f*Mathf.Cos(b)));}}for(int i=0;i<n;i++)for(int k=0;k<m;k++){int b=f+i*(m+1)+k;Quad(b,b+m+1,b+m+2,b+1);}}
  void Slab(Vector3 c,Vector3 h,float white,float lean=0f){float s=Mathf.Sin(lean),o=Mathf.Cos(lean);int[] q=new int[8];for(int i=0;i<8;i++){float x=(i&1)==0?-h.x:h.x,y=(i&2)==0?-h.y:h.y,z=(i&4)==0?-h.z:h.z;q[i]=P(c.x+x*o+y*s,c.y-x*s+y*o,c.z+z,1f,white*((i&2)==0?.7f:1f));}Quad(q[0],q[2],q[3],q[1]);Quad(q[4],q[5],q[7],q[6]);Quad(q[0],q[4],q[6],q[2]);Quad(q[1],q[3],q[7],q[5]);Quad(q[2],q[6],q[7],q[3]);Quad(q[0],q[1],q[5],q[4]);}
  public static FxShape Pick(int k){FxShape s=new FxShape();switch(k){
    case 0:s.Ring(.42f,.15f,.17f,0f,1f);s.Ring(.18f,.05f,.1f,0f,.55f);break; // a tire
    case 1:s.Turned(4,new[]{-.42f,-.42f,.2f,.2f},new[]{0f,.52f,.34f,0f},new[]{.6f,.75f,1f,1f},Mathf.PI*.25f);s.Ring(.14f,.05f,.05f,.32f,.9f);break; // a weight with its ring
    case 2:s.Turned(10,new[]{-.48f,-.48f,-.4f,-.4f,0f,.4f,.4f,.48f,.48f},new[]{0f,.36f,.36f,.3f,.05f,.3f,.36f,.36f,0f},new[]{.6f,.6f,.6f,.9f,1f,.9f,.6f,.6f,.7f});break; // an hourglass
    case 3:s.Turned(12,new[]{-.5f,-.46f,.18f,.3f,.34f,.46f,.46f},new[]{.12f,.2f,.2f,.09f,.07f,.07f,0f},new[]{.7f,.85f,1f,1f,.6f,.6f,.7f});s.Slab(new Vector3(0f,.44f,0f),new Vector3(.15f,.035f,.05f),.6f);break; // a bottle
    default:s.Ring(.42f,.06f,.08f,0f,1f);s.Slab(new Vector3(0f,.15f,0f),new Vector3(.035f,.15f,.035f),1f);s.Slab(new Vector3(.1f,-.03f,0f),new Vector3(.11f,.035f,.035f),1f,.3f);break;} // a clock
   return s;}
  // A flag on its pole, 2.2 m high, the cloth blowing back.
  public static FxShape Flag(){FxShape s=new FxShape();s.Turned(6,new[]{0f,2.2f,2.26f},new[]{.03f,.025f,0f},new[]{.5f,.7f,1f});const int n=9;int f=s.V.Count;for(int i=0;i<=n;i++){float t=i/(float)n,b=.14f*t*Mathf.Sin(t*6.5f),h=.37f*(1f-.12f*t);for(int k=0;k<=2;k++)s.P(b,1.78f+(k-1)*h-.06f*t,-.02f-1.15f*t,1f,.78f+.22f*Mathf.Cos(t*6.5f));}for(int i=0;i<n;i++)for(int k=0;k<2;k++){int b=f+i*3+k;s.Quad(b,b+1,b+4,b+3);}return s;}
 }
}
