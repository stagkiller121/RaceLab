using System;
using System.Collections.Generic;
using UnityEngine;
namespace CitiesStreetRacing {
 // v21: the newer kinds of races while they run (the rules of each: RacerModePlayRules.cs).
 public sealed partial class RacerMode {
  const float RollFor=3.2f; // the count of a race that starts on the move
  float left,runSkill;bool timed;int beeped,rollSaid;RmCones cones;GameObject[] coneThings;Material coneRed,coneWhite;Mesh coneMesh;GameObject flagMark;Vector3 flagAt;float farAt;int wordKey=int.MinValue;string wordLap="",wordCheck="";
  // A race has been set up (before anybody is told): what its kind needs.
  void SetUp(RmRules q,float skill){Cleared();runSkill=skill;rollSaid=race.Time<0f?4:0;beeped=99;wordKey=int.MinValue;
   if(current.Kind==RmKind.Extend||q.Limit>0f){timed=true;left=q.Limit>0f?q.Limit:RmLimit.First(current,skill,me.C.S.Top);}
   if(current.Kind==RmKind.Tag&&race.Who.Length>1){int n=race.Who.Length;race.Tag=new RmTag(n,RmTag.Seconds(n),RmTag.ToWin(n));race.Tag.Give(1,4f);flagAt=field[0].C.P;flagMark=Beam(new Color(1f,.9f,.2f,.3f),1.1f,24f);foreach(Ride r in field)r.Pilot.Told=false;} /* (nobody lays their lines for them) */
   if(current.Kind==RmKind.Cones&&raceLine!=null&&raceLine.Gate!=null&&raceLine.Gate.Length>0){cones=RmCones.Lay(raceLine,45f,raceLine.Gate[raceLine.Gate.Length-1]-36f,me.C.S,rnd);if(cones!=null)PutCones();}
   if(current.Arena)ArenaSet(skill);
   if(q.Bet>0)Popup("YOUR STAKE: "+GarageBench.Money(q.Bet)+" TO WIN "+GarageBench.Money(betPays),3f,HudGold);GhostSet();}
  // Everything that stood in the city for a race goes.
  void Cleared(){ArenaClear();timed=false;left=0f;cones=null;rollSaid=0;if(coneThings!=null)foreach(GameObject g in coneThings)if(g!=null)Destroy(g);coneThings=null;if(coneRed!=null)Destroy(coneRed);if(coneWhite!=null)Destroy(coneWhite);if(coneMesh!=null)Destroy(coneMesh);coneRed=coneWhite=null;coneMesh=null;if(flagMark!=null)Destroy(flagMark);flagMark=null;ghost=null;recording=false;}

  // ---- the clock ---- (from Rules, while the race runs; it may end it)
  float ClockNow(){return race.Game!=null?race.Game.Left:timed?left:race.Time;}
  void Clocked(float dt){
   if(race.Time<0f){int n=Mathf.CeilToInt(-race.Time);if(n<rollSaid&&n<4){rollSaid=n;Popup(n.ToString(),.9f,new Color(1f,.75f,.2f),true);sound.Beep(false);}for(int k=0;k<field.Count;k++)if(field[k].Pilot!=null)field[k].Pilot.Limit=Mathf.Clamp(me.C.Speed+2f,9f,34f);return;}
   if(rollSaid>0){rollSaid=0;Popup("GO!",1f,new Color(.4f,1f,.4f),true);sound.Beep(true);for(int k=0;k<field.Count;k++)if(field[k].Pilot!=null)field[k].Pilot.Limit=99f;}
   if(cones!=null)DriveCones();
   if(current.Kind==RmKind.Job&&me.C.Damage>=RmJob.Wreck){Over(RmWhy.Wrecked);return;}
   if(!timed)return;left-=dt;if(left<=0f){left=0f;Over(RmWhy.TimeUp);return;}int s=Mathf.CeilToInt(left);if(s<=10&&s!=beeped){beeped=s;sound.Beep(false);}}
  // The player has just passed a checkpoint, not the last.
  void Gated(RmRunner w){if(current.Kind!=RmKind.Extend)return;float more=RmLimit.Gain(current,w.Got,runSkill,me.C.S.Top);left+=more;beeped=99;Popup("+"+Mathf.RoundToInt(more)+" s",1.5f,new Color(.45f,1f,.55f),true);}
  // Everybody has their place now: who is out, who has the flag.
  void Judged(float dt){if(race.Game!=null){if(phase==Phase.Race)GameRules(dt);return;}if(race.Tag!=null){if(phase==Phase.Race)TagRules(dt);return;}if(current.Kind!=RmKind.Knock)return;int o=race.Cut();if(o==0){if(phase==Phase.Race)Over(RmWhy.KnockedOut);}else if(o>0){RmRunner w=race.Who[o];OutOf(w,RmRace.Knocked);race.Rank();if(phase==Phase.Race)Popup(HudUpper(w.Name)+(race.Running==2?" IS OUT: TWO LEFT":" IS OUT"),2f,new Color(1f,.7f,.35f));}
   for(int k=0;k<field.Count;k++){Ride r=field[k];if(r.Runner>0&&race.Who[r.Runner].Out&&r.OverFor>6f&&!Watched(r.C.P))r.Gone=true;} /* (it stands at the side of a course that is driven again) */
   if(phase==Phase.Race&&race.Running==1&&!race.Who[0].Out){race.Who[0].Done=race.Time;race.Rank();Over(RmWhy.Finished);}}

  // ---- the cones ----
  void DriveCones(){int h=meHint,t,m;float lat,s=raceLine.Find(me.C.P,ref h,16,out lat);cones.Drive(me.C.Box,me.C.V,s,lat,Math.Abs(lat)>12f,out t,out m);RmRunner w=race.Who[0];Vector3 d=current.Cp[current.Cp.Length-1]-me.C.P;d.y=0f;if(w.Got==current.Gates-1&&d.sqrMagnitude<24f*24f)m+=cones.Finish(); /* (round the houses to the finish: they were missed) */
   w.Extra=cones.Lost;if(t>0){Popup("+"+t+" s",.9f,new Color(1f,.6f,.25f));sound.Hit(4f,1);}if(m>0)Popup("GATE MISSED  +"+Mathf.RoundToInt(m*RmCones.Miss)+" s",1.2f,new Color(1f,.45f,.3f));}
  void PutCones(){Shader s=Shader.Find("Diffuse")??Shader.Find("Standard");coneRed=new Material(s){color=new Color(1f,.3f,.04f)};coneWhite=new Material(s){color=new Color(.95f,.95f,.95f)};coneMesh=ConeMesh();Material[] m={coneRed,coneWhite};coneThings=new GameObject[cones.C.Length];
   for(int i=0;i<coneThings.Length;i++){GameObject g=new GameObject("RaceLab cone");g.AddComponent<MeshFilter>().sharedMesh=coneMesh;g.AddComponent<MeshRenderer>().sharedMaterials=m;g.transform.position=cones.C[i].P;g.transform.rotation=RmMath.Axis(Vector3.up,cones.C[i].Turn);coneThings[i]=g;}}
  // A traffic cone .75 m high: rings of ten corners from the foot to the tip; its band is the second material.
  static Mesh ConeMesh(){const int N=10;float[] y={0f,.05f,.05f,.3f,.3f,.5f,.5f,.75f},r={.27f,.27f,.2f,.135f,.135f,.085f,.085f,.025f};List<Vector3> v=new List<Vector3>(),nm=new List<Vector3>();List<int> a=new List<int>(),b=new List<int>();for(int k=0;k<y.Length;k++)for(int i=0;i<N;i++){float t=i*Mathf.PI*2f/N;Vector3 o=new Vector3(Mathf.Sin(t),0f,Mathf.Cos(t));v.Add(o*r[k]+Vector3.up*y[k]);nm.Add((o+Vector3.up*(k<1?0f:.3f)).normalized);}
   for(int k=0;k+1<y.Length;k++){List<int> l=k==4?b:a;for(int i=0;i<N;i++){int p=k*N+i,q=k*N+(i+1)%N;l.Add(p);l.Add(p+N);l.Add(q);l.Add(q);l.Add(p+N);l.Add(q+N);}}Mesh m=new Mesh{name="RaceLab cone"};m.SetVertices(v);m.SetNormals(nm);m.subMeshCount=2;m.SetTriangles(a,0);m.SetTriangles(b,1);m.RecalculateBounds();return m;}

  // ---- once a frame, after the cars moved ----
  void FrameRace(float dt){if(cones!=null&&coneThings!=null){cones.Roll(dt);for(int i=0;i<cones.C.Length;i++){if(!cones.C[i].Down||coneThings[i]==null)continue;Transform t=coneThings[i].transform;bool lies=cones.C[i].V==Vector3.zero;float turn=cones.C[i].Turn;Vector3 side=new Vector3(Mathf.Sin(turn),0f,Mathf.Cos(turn));if(lies&&t.up.y<.1f)continue;t.position=cones.C[i].P+Vector3.up*.2f;t.rotation=Quaternion.RotateTowards(t.rotation,RmMath.Axis(side,Mathf.PI*.5f)*RmMath.Axis(Vector3.up,turn),420f*dt);}}
   if(flagMark!=null&&race!=null&&race.Tag!=null){Ride it=Runs(race.Tag.It);bool show=it!=null&&it!=me&&phase!=Phase.Done;if(flagMark.activeSelf!=show)flagMark.SetActive(show);if(show)flagMark.transform.position=it.C.P+Vector3.up*12f;}}
  // The next two gates between the cones are marked by a light on each.
  void DrawRace(RenderManager.CameraInfo info){if(cones==null||phase!=Phase.Count&&phase!=Phase.Race)return;for(int g=cones.Next;g<Math.Min(cones.Gates,cones.Next+3);g++)for(int k=0;k<2;k++){if(cones.C[g*2+k].Down)continue;FxDraw.Halo(cones.C[g*2+k].P+Vector3.up*.85f,info.m_rotation,g==cones.Next?.8f:.5f,g==cones.Next?new Color(.4f,1f,.5f):new Color(1f,.8f,.3f),FxTune.HaloGlow,g==cones.Next?.8f:.45f);}}

  // ---- tag ----
  Ride Runs(int k){if(k==0)return me;for(int i=0;i<field.Count;i++)if(field[i].Runner==k)return field[i];return null;}
  // Where the flag is, when somebody else has it.
  bool Flag(out Vector3 to){to=Vector3.zero;RmCapture f=race==null?null:race.Game as RmCapture;if(f!=null){to=flagAt;return f.It>0&&phase==Phase.Race;}if(race==null||race.Tag==null||phase!=Phase.Race&&phase!=Phase.Count||race.Tag.It<=0)return false;Ride r=Runs(race.Tag.It);if(r==null)return false;to=r.C.P;return true;}
  void TagRules(float dt){RmTag t=race.Tag;Ride it=Runs(t.It);int others=0;for(int k=1;k<race.Who.Length;k++)if(!race.Who[k].Out)others++;
   if(it==null||race.Who[t.It].Out){int best=-1;float bd=1e18f;for(int k=0;k<race.Who.Length;k++){Ride r=Runs(k);if(r==null||race.Who[k].Out)continue;float d=(r.C.P-flagAt).sqrMagnitude;if(d<bd){bd=d;best=k;}}if(best<0)return;t.Give(best,RmTag.Peace);Flagged(best,-1);it=Runs(best);}
   flagAt=it.C.P;it.Trail.Put(it.C.P,it.C.Speed);Vector3 f=it.C.Forward;
   if(t.Rest<=0f)for(int k=0;k<race.Who.Length;k++){if(k==t.It||race.Who[k].Out)continue;Ride r=Runs(k);if(r==null)continue;Vector3 d=r.C.P-it.C.P;if(d.sqrMagnitude>100f||Math.Abs(d.y)>2f)continue;if(!RmTag.Near(RmTag.Gap(it.C.P,f,it.C.S.Size.z*.5f,it.C.HalfWidth,r.C.P,r.C.Forward,r.C.S.Size.z*.5f,r.C.HalfWidth),it.C.Speed))continue;int was=t.It;if(t.Touch(k)){Flagged(k,was);break;}}
   if(!t.Tick(dt)&&others>0){Closer(dt);return;}foreach(RmRunner w in race.Who)if(!w.Out)w.Done=race.Time;if(others==0)t.Held[0]+=1f;race.Rank();Over(RmWhy.Finished);}
  void Flagged(int now,int was){Ride r=Runs(now);if(r.Pilot!=null)r.Pilot.L=null;if(r.Hunter!=null)r.Hunter.Reset();if(now==0){Popup("YOU HAVE THE FLAG: KEEP AWAY FROM THEM",2f,HudGold);sound.Beep(true);}else{Popup(HudUpper(r.Name)+(was==0?" TOOK YOUR FLAG":" HAS THE FLAG"),1.8f,was==0?new Color(1f,.5f,.35f):Color.white);if(was==0)sound.Beep(false);}}
  // Whoever has fallen far behind and is out of sight turns up nearer: a game of tag is no fun alone.
  void Closer(float dt){if((farAt-=dt)>0f)return;farAt=1.5f;for(int i=0;i<field.Count;i++){Ride r=field[i];if(r.Runner==(race.Tag!=null?race.Tag.It:((RmCapture)race.Game).It)||race.Who[r.Runner].Out||r.Law.Chased||(r.C.P-flagAt).sqrMagnitude<280f*280f||(r.C.P-me.C.P).sqrMagnitude<150f*150f||InPicture(r.C.P))continue;
    int n=graph.Nearest(flagAt,300f);if(n<0)return;graph.Spread(n,260f);List<int> l=graph.Reached;for(int k=0;k<8&&l.Count>0;k++){int q=l[rnd.Next(l.Count)];if(graph.Dist(q)<120f)continue;Vector3 p;float y;if(!city.Snap(graph.P[q],30f,flagAt-graph.P[q],out p,out y)||!Unseen(p))continue;r.C.Put(p+Vector3.up*.2f,y);r.C.V=r.C.Forward*10f;if(r.Hunter!=null)r.Hunter.Reset();return;}return;}}
  // The one with the flag keeps going, any way; the others hunt it as a police car would.
  RmInput TagDrive(Ride r,float dt,bool go){RmCar c=r.C;RmRunner w=race.Who[r.Runner];if(!go)return new RmInput{Hand=true,Throttle=clock>2.6f?1f:0f};if(r.Law.Caught)OutOf(w,"busted");if(w.Out||phase==Phase.Done)return new RmInput{Brake=c.Speed>1f?.6f:0f,Hand=c.Speed<=1f};
   c.Scale=1f;c.TopScale=Mathf.Lerp(.88f,1f,r.Talent)*Mathf.Lerp(.9f,1f,Skill);if(c.P.y<-200f){Vector3 p;float y;if(city.Snap(flagAt,120f,c.Forward,out p,out y))c.Put(p+Vector3.up*.3f,y);return new RmInput();}
   if(race.Tag.It==r.Runner){RmPilot q=r.Pilot;if(q.L==null||q.L.Length-q.Along<260f&&Straight_(r)||q.L.Length-q.Along<40f){if(!OnWay(r,900f)&&q.L==null)return new RmInput{Throttle=.6f};}
    Around(r);q.UseNitro=true;q.Limit=99f;RmInput i=q.Think(dt,seen,true);if(q.Lost){r.LostFor+=dt;if(r.LostFor>1.5f){r.LostFor=0f;q.BackOn();}}else r.LostFor=0f;return i;}
   Ride it=Runs(race.Tag.It);if(it==null)return new RmInput{Brake=.5f};if(r.Hunter==null){r.Ai=new RmDriver(c,rnd.Next()){Skill=Mathf.Lerp(.55f,.95f,r.Talent)};r.Hunter=new CopMind(c,r.Ai,rnd.Next(),()=>graph,Street_);}
   seen.Clear();if((c.P-me.C.P).sqrMagnitude<170f*170f)seen.AddRange(blocks);foreach(Ride o in rides)if(o!=r&&o!=it&&(o.C.P-c.P).sqrMagnitude<4900f)seen.Add(new RmDriver.Block{Racer=true,P=o.C.P,V=o.C.V,Half=o.C.S.Size.x*.5f,Long=o.C.S.Size.z*.5f});
   float far=(it.C.P-c.P).magnitude;RmInput h=race.Tag.Rest>.3f&&far<14f?new RmInput{Brake=.4f}:r.Hunter.Think(dt,it.C,it.Trail,2,true,it.C.P+it.C.V*Mathf.Clamp(far/60f,.6f,3f),seen); /* (a moment's peace for whoever has just got it) */
   if(r.Hunter.Lost){r.Hunter.Reset();Vector3 p;float y;if((c.P-me.C.P).sqrMagnitude>50f*50f&&!InPicture(c.P)&&city.Snap(c.P,60f,c.Forward,out p,out y)){c.Put(p+Vector3.up*.2f,y);c.V=c.Forward*6f;}}return h;}

  // ---- a race from where they are ----
  Ride rollWith;RmEvent rollFor;
  Ride Partner(RmEvent e,RmRules q){Ride r=rollWith;rollWith=null;return q.Rolling&&r!=null&&rollFor==e&&rides.Contains(r)&&q.Foes!=null&&q.Foes.Length==1?r:null;}
  // Whoever drives about or is parked for show makes room for a race.
  void Alone(Ride but){roamStep=0;roamNew=null;for(int i=roamers.Count-1;i>=0;i--)if(roamers[i]!=but)Gone_(roamers[i]);roamers.Clear();Gone_(slipCar);slipCar=null;strolls.Clear();}
  void Join(Ride r,RmLine line){r.Tag="";r.Runner=1;r.NextGate=0;r.GateOrder=null;r.LostFor=r.OverFor=r.Effort=0f;r.C.Meter=0f;r.C.Shots=r.C.S.Shots;r.Pilot.Told=true;Fits(r);r.Pilot.Take(line);int h=0;float lat;r.Pilot.Along=line.Find(r.C.P,ref h,80,out lat);r.Pilot.Hint=h;field.Add(r);}

  // ---- the words of the instruments for these kinds (five times a second; made anew only when they change) ----
  void PlayWords(){RmRunner w=race.Who[0];RmTag t=race.Tag;if(w.Done>=0f||w.Out)return;if(race.Game!=null){GameWords();return;}
   if(t!=null){int key=t.It*1000+(int)t.Held[0];if(key!=wordKey){wordKey=key;wordCheck=t.It==0?"YOU HAVE THE FLAG":t.It>0?HudUpper(race.Who[t.It].Name)+" HAS THE FLAG":"";wordLap=(int)t.Held[0]+" / "+(int)t.Goal+" s";}hud.Lap=wordLap;hud.Checks=wordCheck;hud.Part=Mathf.Clamp01(t.Held[0]/t.Goal);checkKey=lapKey=-1;}
   else if(cones!=null){float now=race.Time+cones.Lost;int m=cones.Medal(Math.Max(0f,now)),key=m*10000+Mathf.RoundToInt(cones.Lost);if(key!=wordKey){wordKey=key;wordCheck=m==0?"NO MEDAL ANY MORE":RmCones.Medals[m]+": "+RmDraw.Clock(m==3?cones.Gold:m==2?cones.Silver:cones.Bronze);wordLap=cones.Lost>0f?"+"+Mathf.RoundToInt(cones.Lost)+" s":"";}hud.Lap=wordLap;hud.Checks=wordCheck;hud.Part=cones.Next/(float)cones.Gates;checkKey=-1;}
   else if(current.Kind==RmKind.Knock){int n=race.CutAt(race.Round+1),key=race.Round*1000+(n==int.MaxValue?0:Math.Max(0,n-w.Got));if(key!=wordKey){wordKey=key;int g=key%1000;wordCheck=n==int.MaxValue?"THE LAST TWO":g<=1?"LAST ONE OUT: NOW":"LAST ONE OUT IN "+g;}hud.Checks=wordCheck;checkKey=-1;}
   else if(current.Kind==RmKind.Job){int key=Mathf.RoundToInt(me.C.Damage*100f);if(key!=wordKey){wordKey=key;wordCheck="DAMAGE "+key+"%";}hud.Checks=wordCheck;checkKey=-1;}}
 }
}
