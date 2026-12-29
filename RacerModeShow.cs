using System;
using System.Collections.Generic;
using System.IO;
using CitiesZombieLab;
using UnityEngine;
namespace CitiesStreetRacing {
 // v21: the show round the races: replays, the camera round the grid, slow motion at a close finish, crowds, the player's own music.
 // The last seconds of the cars, over and over in the same arrays (nothing is made while driving). No engine calls.
 public sealed class RmTape {
  public const int Cars=8,Frames=270;public const float Step=1f/30f;
  public struct Car {public object Who;public Vector3 P;public Quaternion Q;public float Wheel;}
  readonly Car[] car=new Car[Frames*Cars];readonly float[] at=new float[Frames];int head=-1,count,filled; // head: the newest
  public int Count{get{return count;}}
  public float First{get{return count>0?at[Slot(0)]:0f;}}public float Last{get{return count>0?at[head]:0f;}}
  int Slot(int i){return (head-count+1+i+2*Frames)%Frames;} // i: from the oldest on
  public void Clear(){Array.Clear(car,0,car.Length);head=-1;count=0;filled=0;}
  public bool Due(float t){return count==0||t<at[head]||t-at[head]>=Step*.98f;}
  public void Next(float t){if(count>0&&t<at[head])Clear();head=(head+1)%Frames;at[head]=t;if(count<Frames)count++;for(int i=0;i<Cars;i++)car[head*Cars+i]=new Car();filled=0;}
  public bool Put(object who,Vector3 p,Quaternion q,float wheel){if(head<0||filled>=Cars||who==null)return false;car[head*Cars+filled++]=new Car{Who=who,P=p,Q=q,Wheel=wheel};return true;}
  public bool Full{get{return filled>=Cars;}}
  public void Keep(RmTape into,float from,float to){into.Clear();for(int i=0;i<count;i++){int s=Slot(i);if(at[s]<from||at[s]>to)continue;into.Next(at[s]);for(int k=0;k<Cars;k++){Car c=car[s*Cars+k];if(c.Who!=null)into.Put(c.Who,c.P,c.Q,c.Wheel);}}}
  bool In(int slot,object who,out Car c){for(int k=0;k<Cars;k++){c=car[slot*Cars+k];if(ReferenceEquals(c.Who,who))return true;}c=new Car();return false;}
  // Where it was at a moment (between two pictures: in between). False: it wasn't there.
  public bool Find(object who,float t,out Car c){c=new Car();if(count==0||who==null||!RmMath.Ok(t))return false;t=Mathf.Clamp(t,First,Last);int lo=0,hi=count-1;while(hi-lo>1){int m=(lo+hi)/2;if(at[Slot(m)]<=t)lo=m;else hi=m;}int a=Slot(lo),b=Slot(hi);Car p,q;bool ga=In(a,who,out p),gb=In(b,who,out q);if(!ga&&!gb)return false;if(!ga){c=q;return true;}if(!gb){c=p;return true;}
   float f=at[b]>at[a]?Mathf.Clamp01((t-at[a])/(at[b]-at[a])):0f;c=p;if((q.P-p.P).sqrMagnitude>12f*12f){if(f>.5f)c=q;return true;} /* (put back on the road: not flown there) */c.P=p.P+(q.P-p.P)*f;float d=p.Q.x*q.Q.x+p.Q.y*q.Q.y+p.Q.z*q.Q.z+p.Q.w*q.Q.w,s=d<0f?-f:f,o=1f-f;c.Q=RmMath.Norm(new Quaternion(p.Q.x*o+q.Q.x*s,p.Q.y*o+q.Q.y*s,p.Q.z*o+q.Q.z*s,p.Q.w*o+q.Q.w*s));c.Wheel=p.Wheel+(q.Wheel-p.Wheel)*f;return true;}
 }
 // Which moment is worth showing again: the best since the race began, or of the last half minute in free roam.
 public sealed class RmMoment {
  public float Score,Key,Keep=-1f;public string What="";public bool Have;public const float Before=2.8f,After=1.6f;float air;
  public void Clear(){Score=Key=air=0f;Keep=-1f;What="";Have=false;}
  // True: this is the one now (it is put by once what came after it is on the tape as well).
  public bool Note(float score,string what,float t,bool race){if(!race&&(Have||Keep>=0f)&&t-Key>30f)Score=0f;if(!(score>Score))return false;Score=score;What=what;Key=t;Keep=t+After;return true;}
  // One picture of the player's driving. blow: how much its speed changed at one blow (m/s).
  public void See(float t,bool ground,float airTime,float blow,bool knocked,bool race){if(!ground)air=Mathf.Max(air,airTime);else if(air>0f){if(air>.5f)Note(air,"BEST JUMP",t-air*.5f,race);air=0f;}if(knocked&&blow>8f)Note(blow/10f,"WORST CRASH",t,race);}
  public bool Ready(float t){return Keep>=0f&&t>=Keep;}
 }
 // Where a camera beside the road stands to see a car go by.
 public static class RmShots {
  // side: 1 right of the way it goes, -1 left. The spot it is seen from, against the car.
  public static Vector3 Arm(Vector3 way,float side){way.y=0f;float m=way.magnitude;way=m<.01f?Vector3.forward:way/m;return new Vector3(way.z,0f,-way.x)*(side*7.5f)+way*2.5f+Vector3.up*1.5f;}
  public static float Fov(float far){return Mathf.Clamp(78f-far*1.5f,20f,64f);}
  // How fast the tape runs, dt from the moment itself.
  public static float Pace(float dt){float a=Math.Abs(dt);return a<.7f?.28f:Mathf.Lerp(.28f,.8f,(a-.7f)*1.6f);}
  // The start: how much of the round is left, 1 to 0, t seconds into the countdown.
  public static float Round(float t){float k=1f-Mathf.Clamp01((t-.25f)/2.6f);return k*k*(3f-2f*k);}
 }

 public sealed partial class RacerMode {
  // ================================================================== the player's choices (kept in the career file, "show.")
  static RmCareer optOf;static bool cityMarks=true,startRound=true,closeSlow=true,crowds=true;static int replayWhen=1;static float musicLoud=.5f;static bool watchOn=true,introOn=true,cardsOn=true,splitsOn=true;static int speedFeel=2;
  static void Opts(){if(ReferenceEquals(optOf,Career))return;optOf=Career;cityMarks=Career.Num("show.marks",1)!=0;startRound=Career.Num("show.round",1)!=0;closeSlow=Career.Num("show.slow",1)!=0;crowds=Career.Num("show.crowds",1)!=0;replayWhen=Mathf.Clamp(Career.Num("show.replay",1),0,2);musicLoud=Mathf.Clamp01(Career.Real("show.music",.5f));watchOn=Career.Num("show.finish",1)!=0;introOn=Career.Num("show.intro",1)!=0;speedFeel=Mathf.Clamp(Career.Num("show.feel",2),0,2);cardsOn=Career.Num("show.cards",1)!=0;splitsOn=Career.Num("show.splits",1)!=0;}
  static void Opt(string k,float v){Career.Set("show."+k,v);if(On||!readCareer)CareerDirty=true;else SaveCareer();}
  public static bool CityMarks{get{Opts();return cityMarks;}set{Opts();if(value==cityMarks)return;cityMarks=value;Opt("marks",value?1f:0f);}}
  // (v22, for both kinds of races) behind the finish; how much the camera makes of speed (0, .5, 1); what a race is, over its flare
  internal static bool WatchOn{get{Opts();return watchOn;}set{Opts();watchOn=value;Opt("finish",value?1f:0f);}}
  static int FeelOf{get{Opts();return speedFeel;}set{Opts();speedFeel=Mathf.Clamp(value,0,2);Opt("feel",speedFeel);}}
  internal static float FeelK{get{return FeelOf*.5f;}}
  internal static bool CardsOn{get{Opts();return cardsOn;}set{Opts();cardsOn=value;Opt("cards",value?1f:0f);}}
  static bool IntroOn{get{Opts();return introOn;}set{Opts();introOn=value;Opt("intro",value?1f:0f);}}
  static bool SplitsOn{get{Opts();return splitsOn;}set{Opts();splitsOn=value;Opt("splits",value?1f:0f);}}
  static bool StartRound{get{Opts();return startRound;}set{Opts();startRound=value;Opt("round",value?1f:0f);}}
  static bool CloseSlow{get{Opts();return closeSlow;}set{Opts();closeSlow=value;Opt("slow",value?1f:0f);}}
  static bool Crowds{get{Opts();return crowds;}set{Opts();crowds=value;Opt("crowds",value?1f:0f);}}
  static int ReplayWhen{get{Opts();return replayWhen;}set{Opts();replayWhen=Mathf.Clamp(value,0,2);Opt("replay",replayWhen);}}
  static float MusicLoud{get{Opts();return musicLoud;}set{Opts();musicLoud=Mathf.Clamp01(value);Opt("music",musicLoud);}}
  static void ShowSettings(List<RmItem> l){l.Add(RmItem.Number("Your own music",()=>MusicLoud,v=>MusicLoud=v,0f,1f,.05f,v=>v<.01f?"off":AsPercent(v),"Plays your .ogg and .wav files while you drive; the game's radio is quiet meanwhile. Put them in this folder: "+Plat.Data("RaceLab Music")));
   l.Add(RmItem.Heading("The show"));l.Add(RmItem.Pick("Replay after a race",new[]{"off","offered","by itself"},()=>ReplayWhen,v=>ReplayWhen=v,"The best jump or the worst crash once more, in slow motion. P shows the last seconds again at any time."));
   l.Add(RmItem.Flag("Camera round the grid",()=>StartRound,v=>StartRound=v,"At the start of a race the camera goes round your car. Enter, or A, ends it early."));
   l.Add(RmItem.Flag("Race introduction",()=>IntroOn,v=>IntroOn=v,"A look at the start and at your rivals while the race counts down. Enter, or A, ends it. It is part of the camera round the grid."));
   l.Add(RmItem.Pick("After the finish",new[]{"results at once","watch the others"},()=>WatchOn?1:0,v=>WatchOn=v!=0,"Watch the others until they are in, or see the results at once."));
   l.Add(RmItem.Pick("Sense of speed",new[]{"off","soft","full"},()=>FeelOf,v=>FeelOf=v,"How much the camera and the edges of the picture answer to speed."));
   l.Add(RmItem.Flag("Race details over the flares",()=>CardsOn,v=>CardsOn=v,"What a race is, floating over its flare when you come near."));
   l.Add(RmItem.Flag("Times at the flares",()=>SplitsOn,v=>SplitsOn=v,"How far you are ahead or behind at each checkpoint."));
   l.Add(RmItem.Flag("Slow motion at a close finish",()=>CloseSlow,v=>CloseSlow=v,"Half a second of it when you win by a few metres. When two cars cross the line together the picture nearly stands still and tells the gap."));
   l.Add(RmItem.Flag("Crowds",()=>Crowds,v=>Crowds=v,"People on the pavements at the start and the finish. They run when a car comes at them."));
   l.Add(RmItem.Flag("Arrows in the city's own races",()=>CityMarks,v=>CityMarks=v,"Over every car in a race in the city, in the racer's colour; the leader's is gold."));}

  // ================================================================== when what happens
  Action whooshes,flaresHit;int showErrors;void ShowTry(Action a){try{a();}catch(Exception ex){if(showErrors++<5)Debug.LogWarning("[RaceLab] Racer mode, the show: "+ex);}}
  partial void OnEnter_Show(){showErrors=0;tape.Clear();moment.Clear();replay=bigMap=false;sweepNow=0f;slowLeft=0f;wasV=me.C.V;pin=null;ShowTry(MusicStart);}
  partial void OnLeave_Show(){Try(WatchLeave);Try(MomentsEnd);Try(RmCards.Clear);cardFor=null;Try(ReplayEnd);Try(FansClear);fanInfos=null;fanEye=null;Try(MusicStop);Try(MapFree);tape.Clear();best.Clear();moment.Clear();show=null;}
  partial void OnAway_Show(){Try(WatchLeave);Try(MomentsEnd);introAt=-1;hud.Extra="";tape.Clear();best.Clear();moment.Clear();autoShown=false;sweepNow=0f;FansRest();}
  partial void OnRace_Show(){tape.Clear();best.Clear();moment.Clear();autoShown=false;sweepNow=StartRound&&!rules.Rolling?1f:0f;sweepOff=false;wasV=me.C.V;WatchReset();ShowTry(MomentsBegin);ShowTry(FansPlan);}
  partial void OnOver_Show(RmWhy why,int place){bool photo=false;ShowTry(delegate{MomentsEnd();photo=why==RmWhy.Finished&&PhotoFinish();float left_=photoLeft;string said=photoText;WatchStart(why);if(photo){photoLeft=left_;photoText=said;}});if(why!=RmWhy.Finished||place!=1||race==null||race.Who.Length<2)return;float left=1e9f;for(int i=1;i<race.Who.Length;i++)if(!race.Who[i].Out)left=Mathf.Min(left,race.Who[i].Done>=0f?0f:race.Who[i].Left);if(left>16f)return;if(CloseSlow&&!photo)slowLeft=.5f;notes.Add("Won by "+Mathf.Max(1,Mathf.RoundToInt(left))+(left<1.5f?" metre":" metres"));}
  partial void OnDid_Show(RmDid d){if(d.What==RmDeed.Takedown)moment.Note(1.5f,"TAKEDOWN",clock,race!=null);}
  partial void OnKeys_Show(ushort press,ref RmInput i){if(phase==Phase.Count){if(clock>.15f&&(Input.GetKeyDown(KeyCode.Return)||Input.GetKeyDown(KeyCode.KeypadEnter)||Input.GetKeyDown(KeyCode.C)||(press&(XPad.A|XPad.Y))!=0))sweepOff=true;return;} /* (not by the key that started the race) */
   if(Input.GetKeyDown(KeyCode.M)||(press&2)!=0){OpenMap(false);return;}if(Input.GetKeyDown(KeyCode.P)||(press&4)!=0)PlayReplay();}
  partial void OnFrame_Show(float dt){if(!menu){if(replay)ReplayEnd();bigMap=false;} /* (v35: with others in the city the world goes on behind the map too) */RmCar c=me.C;
   if(photoLeft>0f){photoLeft-=Time.unscaledDeltaTime;Mp.Pace(.05f);}else if(slowLeft>0f){slowLeft-=Time.unscaledDeltaTime;Mp.Pace(.3f);}
   Vector3 dv=c.V-wasV;dv.y=0f;wasV=c.V;if(phase!=Phase.Count)moment.See(clock,c.Grounded,c.AirTime,dv.magnitude,c.Clean<.2f,race!=null);
   if(tape.Due(clock)){tape.Next(clock);tape.Put(me,me.Drawn,me.Turned,c.Wheel);for(int pass=0;pass<2&&!tape.Full;pass++)for(int k=0;k<rides.Count;k++){Ride r=rides[k];if(r==me||r.Gone)continue;float d=(r.C.P-c.P).sqrMagnitude;if(pass==0?d<50f*50f:d>=50f*50f&&d<180f*180f)tape.Put(r,r.Drawn,r.Turned,r.C.Wheel);}}
   if(moment.Ready(clock))MomentKept();
   ShowTry(flaresHit??(flaresHit=FlaresHit));if(phase==Phase.Roam||phase==Phase.Race)ShowTry(whooshes??(whooshes=delegate{Whooshes(Mathf.Min(Time.deltaTime,.1f));}));
   if(phase==Phase.Done&&!Watching&&!autoShown&&clock-endAt>1.3f&&!me.Law.Chased){autoShown=true;if(ReplayWhen==2){if(moment.Keep>=0f)MomentKept();if(moment.Have)guiTodo=PlayReplay;}} /* (at the next Update, before anything is moved or drawn) */
   Fans(dt);if(music!=null)try{music.Tick(MusicLoud,dt);}catch(Exception ex){music.Stop();music=null;Debug.LogWarning("[RaceLab] Your own music: "+ex.Message);}}

  // ================================================================== replays: the game stands still (as with the menu), the cars are drawn where they were
  readonly RmTape tape=new RmTape(),best=new RmTape();readonly RmMoment moment=new RmMoment();RmTape show;bool replay,autoShown;float showT,showFrom,showTo,showKey,showFov=50f,showAge;int showCut=-1,showView;Vector3 showAt,showLook,wasV;string showWhat="";RmCar eyeCar;
  bool Replaying{get{return replay&&menu;}}
  void MomentKept(){tape.Keep(best,moment.Key-RmMoment.Before,moment.Key+RmMoment.After);moment.Keep=-1f;moment.Have=best.Count>20;}
  RmItem ReplayItem(){if(ReplayWhen==0)return null;if(moment.Keep>=0f)MomentKept();return moment.Have?RmItem.Do(Ic.Camera,"Replay",()=>guiTodo=PlayReplay):null;}
  void PlayReplay(){if(me==null||phase==Phase.Count)return;if(Mp.On){Popup("NO REPLAYS WHILE OTHERS ARE IN THE CITY",2f,HudPlain);return;}if(moment.Keep>=0f&&(race==null||phase==Phase.Done))MomentKept();bool kept=moment.Have&&(phase==Phase.Done||race==null&&clock-moment.Key<30f);show=kept?best:tape;RmTape.Car c;if(show.Count<30||!show.Find(me,show.Last,out c)){/* (another car since: it isn't on the tape) */show=null;Popup("NOTHING TO SHOW YET",1.4f,HudPlain);return;}
   showWhat=kept?moment.What:"THE LAST SECONDS";showKey=kept?moment.Key:show.Last-1.2f;showFrom=Mathf.Max(show.First,showKey-(kept?RmMoment.Before:5f));showTo=show.Last;if(showTo-showFrom<.8f)return;showT=showFrom;showCut=-1;showAge=0f;showView=view;view=0;replay=menu=true;bigMap=false;}
  void ReplayEnd(){if(!replay)return;replay=false;view=showView;haveCam=false;show=null;}
  // (from MenuKeys, each frame; true: back to the wheel, or to the results)
  bool ReplayKeys(ushort press){showAge+=Mathf.Clamp(Time.unscaledDeltaTime,0f,.1f);if(showT<showTo-.01f&&!(showAge>.35f&&(Input.anyKeyDown||press!=0)))return false;ReplayEnd();return true;}
  Vector3 Taped(Ride r,out Quaternion q){RmTape.Car c;if(show!=null&&show.Find(r,showT,out c)){q=c.Q;r.C.Wheel=c.Wheel;r.Drawn=c.P;r.Turned=q;return c.P;}q=new Quaternion(0f,0f,0f,1f);return r.C.P-Vector3.up*600f;} // (one that wasn't there is drawn under the ground)
  // Beside the road, a new place every two and a half seconds of the tape; it stands still and turns after the car.
  void ReplayCamera(Camera cam){float ut=Mathf.Clamp(Time.unscaledDeltaTime,0f,.1f);showT=Mathf.Min(showTo,showT+ut*RmShots.Pace(showT-showKey));RmTape.Car c;if(show==null||!show.Find(me,showT,out c))return;int cut=(int)((showT-showFrom)/2.5f);Vector3 look=c.P+Vector3.up*.7f;
   if(cut!=showCut||(showAt-c.P).sqrMagnitude>70f*70f){bool same=cut==showCut&&showAge>0f;showCut=cut;RmTape.Car a,b;float t=Mathf.Min(showTo,showT+(same?.4f:1f));if(!show.Find(me,t,out a)||!show.Find(me,Mathf.Max(showFrom,t-.15f),out b))return;Vector3 way=a.P-b.P;if(way.sqrMagnitude<.04f)way=a.Q*Vector3.forward;
    if(eyeCar==null)eyeCar=new RmCar(me.C.S,a.P,0f);eyeCar.P=a.P;Vector3 head=a.P+Vector3.up*1.1f,right=RmShots.Arm(way,1f),left=RmShots.Arm(way,-1f);float fr=city.Clear(eyeCar,head,right),fl=city.Clear(eyeCar,head,left);showAt=head+(fr>=fl?right*fr:left*fl);float y,g;if(city.Ground(eyeCar,showAt+Vector3.up*.5f,1.5f,out y,out g)&&showAt.y<y+.7f)showAt.y=y+.7f;showLook=look;showFov=RmShots.Fov((showAt-look).magnitude);}
   showLook=Vector3.Lerp(showLook,look,RmMath.Smooth(14f,ut));showFov=Mathf.Lerp(showFov,RmShots.Fov((showAt-look).magnitude),RmMath.Smooth(4f,ut));if(!RmMath.Ok(showAt)||!RmMath.Ok(showLook)||!RmMath.Ok(showFov)||(showLook-showAt).sqrMagnitude<.01f)return;cam.nearClipPlane=.25f;cam.rect=CameraController.kFullScreenRect;cam.fieldOfView=showFov;cam.transform.position=showAt;cam.transform.rotation=Quaternion.LookRotation(showLook-showAt);}
  void ReplayPaint(float dt){float K=RmDraw.K,W=RmDraw.W,H=RmDraw.H,b=H*.085f;Color dark=new Color(0f,0f,0f,1f);RmDraw.Box(new Rect(0f,0f,W,b),dark);RmDraw.Box(new Rect(0f,H-b,W,b),dark);RmDraw.Big(new Rect(40f*K,0f,W,b),"REPLAY",32f,HudGold);RmDraw.Plain(new Rect(0f,0f,W-40f*K,b),showWhat,24f,Color.white,TextAnchor.MiddleRight);RmDraw.Plain(new Rect(0f,H-b,W,b),byPad?"Any button: go on":"Any key: go on",17f,HudFade,TextAnchor.MiddleCenter);
   if(showTo>showFrom)RmDraw.Bar(new Rect(W*.3f,H-b-14f*K,W*.4f,5f*K),(showT-showFrom)/(showTo-showFrom),HudGold);}

  // ================================================================== the camera round the grid; slow motion at a close finish
  float sweepNow,slowLeft;bool sweepOff;
  // How much of the round is left (1: it looks at the car from ahead), from Camera_.
  float Round(float ut){if(phase!=Phase.Count||sweepOff||!StartRound)sweepNow=Mathf.MoveTowards(sweepNow,0f,ut*2.5f);else{float f;if(Intro&&!introPlain&&RmIntro.Shot(clock,field.Count,out f)>=2)sweepNow=RmIntro.Round(f);else sweepNow=Mathf.Min(sweepNow,RmShots.Round(clock));}return sweepNow;}

  // ================================================================== crowds
  sealed class Fan {internal FolkBody B;internal Vector3 At,Flee;internal float Yaw,Phase,Run,Cheer;internal bool Finish,Shown;internal int Spot;}
  struct FanSpot {internal Vector3 From,At;internal bool Finish;internal int Spot;} // Spot (v32): the place along a professional track it is at, from 1 on (0: elsewhere)
  readonly List<Fan> fans=new List<Fan>();readonly List<FanSpot> fanTodo=new List<FanSpot>();GameObject fanRoot;CitizenInfo[] fanInfos;RmCar fanEye;int fanFrame,fanBad;Vector3 fanStart,fanEnd;bool fanEnds;readonly List<FolkBody> fanSpare=new List<FolkBody>();const int FanBodies=30; // fanSpare: bodies nobody wears just now, kept from race to race
  static readonly int[] FanMany={12,18,24,30}; // (by how much the player has drawn: FxQ.Level)
  // Where they could stand: along both kerbs at the start, and at the finish. Looked at one by one when somebody is put there.
  void FansPlan(){FansRest();if(!Crowds){FansClear();return;}if(raceLine==null||race==null||current==null)return;if(current.Pro&&ProTrack.On){fanStart=me.C.P;fanEnds=false;return;} /* (v32: all along the track, RacerModePro.cs) */int hint=0;float lat;float s=raceLine.Find(me.C.P,ref hint,60,out lat);fanStart=me.C.P;int each=FanMany[Mathf.Clamp(FxQ.Level,0,3)]/2;FanRow(raceLine.Piece(s)-2,each,false);
   fanEnds=false;if(current.Kind!=RmKind.Hunt&&raceLine.Gate!=null&&raceLine.Gate.Length>0){int z=raceLine.Piece(raceLine.Gate[raceLine.Gate.Length-1]);fanEnd=raceLine.C[z];if((fanEnd-fanStart).sqrMagnitude>90f*90f){fanEnds=true;FanRow(z-5,each,true);}}}
  void FanRow(int first,int most,bool finish){int n=0;for(int k=0;k<most*2&&n<most;k++){int i=first+k/2;if(i<1||i>=raceLine.N-1)continue;bool right=(k&1)==0;if(rnd.NextDouble()<.18)continue;float edge=right?raceLine.Hi[i]+RmLine.Car:raceLine.Lo[i]-RmLine.Car,off=edge+(right?1f:-1f)*(1f+1.5f*(float)rnd.NextDouble());Vector3 along=raceLine.C[i+1]-raceLine.C[i];fanTodo.Add(new FanSpot{From=raceLine.C[i],At=raceLine.C[i]+raceLine.R[i]*off+along*(float)rnd.NextDouble()*.8f,Finish=finish});n++;}}
  CitizenInfo FanInfo(){if(fanInfos==null){List<CitizenInfo> l=new List<CitizenInfo>();for(uint i=0;i<PrefabCollection<CitizenInfo>.LoadedCount();i++){CitizenInfo c=PrefabCollection<CitizenInfo>.GetLoaded(i);if(c!=null&&c.m_skinRenderer!=null&&c.m_citizenAI is ResidentAI&&c.m_agePhase>=Citizen.AgePhase.Young0)l.Add(c);}fanInfos=l.ToArray();}return fanInfos.Length==0?null:fanInfos[rnd.Next(fanInfos.Length)];}
  // A body made for somebody of the crowd: some milliseconds each, so only in the countdown or while the player is (nearly) standing.
  bool FanBody(){CitizenInfo info=FanInfo();if(info==null||folkBad.Contains(info)||fanBad>6)return false;FolkBody b=FolkMake(info);if(b==null){folkBad.Add(info);fanBad++;return false;}if(fanRoot==null)fanRoot=new GameObject("RaceLab crowd");b.Go.transform.SetParent(fanRoot.transform,false);try{b.Paint.color=info.m_color0;}catch(Exception){}fanSpare.Add(b);return true;}
  bool FanReady(){while(fanSpare.Count>0&&fanSpare[fanSpare.Count-1].Go==null){fanSpare[fanSpare.Count-1].Free();fanSpare.RemoveAt(fanSpare.Count-1);}return fanSpare.Count>0;}
  void FanBack(FolkBody b){if(b.Go==null||fanSpare.Count>=FanBodies){b.Free();return;}b.Go.SetActive(false);fanSpare.Add(b);}
  // One more of them, if the place is any good: on the pavement, nothing between it and the road. (There is a spare body: FanReady.)
  void FanMake(FanSpot s){if(fanEye==null)fanEye=new RmCar(me.C.S,s.From,0f);fanEye.P=s.From;Vector3 head=s.From+Vector3.up*1.1f,arm=s.At-s.From;arm.y=0f;if(city.Clear(fanEye,head,arm)<.99f)return;float y,g;if(!city.Ground(fanEye,s.At+Vector3.up*.4f,.8f,out y,out g)||Math.Abs(y-s.From.y)>.7f)return;
   FolkBody b=fanSpare[fanSpare.Count-1];fanSpare.RemoveAt(fanSpare.Count-1);b.Rig.PanicVariant=fans.Count%3==0?5:fans.Count%3==1?0:4;
   fans.Add(new Fan{B=b,At=new Vector3(s.At.x,y,s.At.z),Yaw=Mathf.Atan2(-arm.x,-arm.z),Phase=(float)rnd.NextDouble()*7f,Finish=s.Finish,Spot=s.Spot,Cheer=(float)rnd.NextDouble()});}
  void Fans(float dt){if(fanTodo.Count==0&&fans.Count==0)return;RmWork was=pace.Turn(RmWork.Crowd);fanFrame++;try{
    bool count=phase==Phase.Count,calm=RmHudShow.CrowdTime(count,me.C.Speed);
    if(fanTodo.Count>0&&fanFrame%(count?2:5)==0){bool put=false;int late=0;for(int k=fanTodo.Count-1;k>=0&&!put;k--){FanSpot s=fanTodo[k];float d=(s.At-me.C.P).sqrMagnitude;if(d>330f*330f){if(!s.Finish&&!count)fanTodo.RemoveAt(k);else if(s.Finish)late++;continue;}
      if(!count&&d<60f*60f){fanTodo.RemoveAt(k);continue;} /* (nobody appears out of nothing right beside the player) */if(!FanReady()&&!(calm&&FanBody()))break;fanTodo.RemoveAt(k);FanMake(s);put=true;}
     // in the countdown there is time for those at the finish as well: they wait unseen until the player comes near
     if(count&&!put&&late>0){int standing=0;for(int k=0;k<fans.Count;k++)if(!fans[k].Finish)standing++;if(RmHudShow.CrowdSpares(late,standing,(fanEnd-fanStart).magnitude,FanBodies-fans.Count)>fanSpare.Count)FanBody();}}
    for(int k=fans.Count-1;k>=0;k--){Fan f=fans[k];float d=(f.At-me.C.P).sqrMagnitude;if(f.B.Go==null||f.Spot>0&&d>320f*320f||fanEnds&&!f.Finish&&d>240f*240f&&phase!=Phase.Count||phase==Phase.Done&&d>240f*240f){FanBack(f.B);fans.RemoveAt(k);continue;}
     bool seen=d<200f*200f;if(seen!=f.Shown){f.Shown=seen;f.B.Go.SetActive(seen);}if(!seen||d>80f*80f&&(fanFrame+k)%3!=0)continue;FanStep(f,d>80f*80f?dt*3f:dt);}}
   catch(Exception ex){FansClear();if(showErrors++<5)Debug.LogWarning("[RaceLab] Racer mode, the crowd: "+ex);}finally{pace.Mark(was);}}
  void FanStep(Fan f,float dt){f.Phase+=dt;float yaw=f.Yaw;bool wild=false;if(f.Run>0f){f.Run-=dt;f.At+=f.Flee*(5.2f*dt);f.B.Place(f.At,Mathf.Atan2(f.Flee.x,f.Flee.z),RigMotion.Panic,f.Phase,5.2f);return;}
   for(int k=0;k<rides.Count;k++){RmCar c=rides[k].C;Vector3 d=f.At-c.P;d.y=0f;float l=d.sqrMagnitude;if(l>45f*45f)continue;float v=c.Speed;if(v>9f||phase==Phase.Count)wild=true;if(rides[k]==me&&l>9f)yaw=Mathf.Atan2(-d.x,-d.z);if(v<5f||f.Spot>0)continue;Vector2 w=RmHudShow.Away(RmMath.Flat(c.P),RmMath.Flat(c.V),RmMath.Flat(f.At),c.HalfWidth+1.1f,1.1f);if(w==Vector2.zero)continue;
    f.Flee=new Vector3(w.x,0f,w.y);fanEye.P=f.At;if(city.Clear(fanEye,f.At+Vector3.up*1.1f,f.Flee*5f)<.6f){Vector3 on=c.V;on.y=0f;f.Flee=on.normalized;}f.Run=1.3f;return;}
   if(!wild&&f.Cheer>Cheers||f.Cheer>.9f){f.B.Place(f.At,yaw,RigMotion.Idle,f.Phase,0f);return;}Vector3 at=f.At;at.y+=.13f*Math.Abs(Mathf.Sin(f.Phase*(5f+2f*f.Cheer)))*(wild?1f:.3f);f.B.Place(at,yaw,RigMotion.Panic,f.Phase*.6f,0f);}
  void FansRest(){fanTodo.Clear();foreach(Fan f in fans)FanBack(f.B);fans.Clear();fanBad=0;}
  void FansClear(){fanTodo.Clear();foreach(FolkBody b in fanSpare)b.Free();fanSpare.Clear();foreach(Fan f in fans)f.B.Free();fans.Clear();if(fanRoot!=null)Destroy(fanRoot);fanRoot=null;fanBad=0;}

  // ================================================================== the player's own music
  RmMusic music;
  void MusicStart(){MusicStop();List<string> files=RmMusic.Files(Plat.Data("RaceLab Music"));if(files.Count>0)music=new RmMusic(files,rnd);}
  void MusicStop(){if(music!=null)music.Stop();music=null;}
 }
 public static class RmHudShow {
  // Whether there is time to make a body for the crowd: in the countdown, or while the player hardly moves - never in a race at speed.
  public static bool CrowdTime(bool countdown,float speed){return countdown||speed<6f;}
  // How many bodies should wait for the finish (waiting: places there). Those who stand at the start are sent on when the two are far enough
  // apart: they are out of sight (240 m) before the finish comes near (330 m). most: how many more there may be at all.
  public static int CrowdSpares(int waiting,int standing,float apart,int most){return Math.Max(0,Math.Min(most,apart>570f?waiting-standing:waiting));}
  // Which way to run from a car: sideways out of its path, if it comes within `room` of `at` in the next `soon` seconds (zero: it doesn't).
  public static Vector2 Away(Vector2 car,Vector2 v,Vector2 at,float room,float soon){float s=v.magnitude;if(!(s>.5f))return Vector2.zero;Vector2 f=v/s,d=at-car;float ahead=d.x*f.x+d.y*f.y,side=d.x*f.y-d.y*f.x;if(ahead<-1f||ahead>s*soon+3f||Math.Abs(side)>room)return Vector2.zero;return new Vector2(f.y,-f.x)*(side>=0f?1f:-1f);}
 }
 // Music from a folder, one file after the other in any order, read while it plays.
 sealed class RmMusic {
  readonly List<string> files;readonly System.Random r;int at=-1;WWW load;AudioClip clip;GameObject go;AudioSource s;float still,wait,slow;bool muted,wasMuted,plays;
  internal RmMusic(List<string> l,System.Random q){files=l;r=q;for(int i=files.Count-1;i>0;i--){int k=r.Next(i+1);string t=files[i];files[i]=files[k];files[k]=t;}}
  internal static List<string> Files(string folder){List<string> l=new List<string>();try{if(Directory.Exists(folder))foreach(string f in Directory.GetFiles(folder)){string e=Path.GetExtension(f).ToLowerInvariant();if((e==".ogg"||e==".wav")&&l.Count<500)l.Add(f);}}catch(Exception){}return l;}
  void Radio(bool quiet){try{if(quiet&&!muted){wasMuted=AudioManager.instance.MuteRadio;AudioManager.instance.MuteRadio=true;muted=true;}else if(!quiet&&muted){muted=false;AudioManager.instance.MuteRadio=wasMuted;}}catch(Exception){}}
  void Let(){if(s!=null){s.Stop();s.clip=null;}if(clip!=null)UnityEngine.Object.Destroy(clip);clip=null;plays=false;if(load!=null)load.Dispose();load=null;}
  internal void Tick(float loud,float dt){if(files.Count==0)return;if(loud<.01f){if(clip!=null||load!=null)Let();Radio(false);return;}
   if(go==null){go=new GameObject("RaceLab music");s=go.AddComponent<AudioSource>();s.spatialBlend=0f;s.playOnAwake=false;s.loop=false;s.priority=10;}
   if(plays){float m=1f;try{m=AudioManager.instance.MasterVolume;}catch(Exception){}s.volume=loud*m;if(s.isPlaying){still=0f;return;}if((still+=dt)<1f)return;Let();}
   if((wait-=dt)>0f)return;if(load==null){at=(at+1)%files.Count;load=new WWW(new Uri(files[at]).AbsoluteUri);still=slow=0f;return;}if((slow+=dt)<20f){if(!load.isDone)return;if(clip==null&&string.IsNullOrEmpty(load.error))clip=load.GetAudioClip(false,true);if(clip!=null&&(clip.loadState==AudioDataLoadState.Loading||clip.loadState==AudioDataLoadState.Unloaded))return;}
   if(clip==null||clip.loadState!=AudioDataLoadState.Loaded){Debug.LogWarning("[RaceLab] Your own music: can't play "+Path.GetFileName(files[at]));Let();files.RemoveAt(at--);wait=1f;return;}Radio(true);s.clip=clip;s.volume=0f;s.Play();plays=true;still=0f;}
  internal void Stop(){Let();Radio(false);if(go!=null)UnityEngine.Object.Destroy(go);go=null;s=null;}
 }
}
