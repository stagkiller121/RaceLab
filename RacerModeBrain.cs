using System;
using System.Collections.Generic;
using UnityEngine;
namespace CitiesStreetRacing {
 // On which side the player went by somebody, the last five times: a 1 in front, then a bit each, the last one lowest (1: on his right).
 public static class RmHabit {
  public static int Add(int bits,bool right){bits=Ok(bits)<<1|(right?1:0);return bits>=64?bits&31|32:bits;}
  static int Ok(int bits){return bits>=1&&bits<64?bits:1;}
  // -1 left, 1 right: where he will most likely come again; 0 nobody can tell.
  public static int Lean(int bits){bits=Ok(bits);int n=0,r=0;for(;bits>1;bits>>=1){n++;r+=bits&1;}return n<2||r*2==n?0:r*2>n?1:-1;}
 }
 // "Match me": how much better or worse the others get after a race. place 1 .. of; lead: seconds the winner had on the second.
 public static class RmMatch {
  public static float Step(int place,int of,float lead){return of<3?0f:place<=1?(lead>3f?.04f:.02f):place>=of?-.04f:place*2<=of+1?0f:-.02f;}
  public static float Next(float skill,int place,int of,float lead){float d=Step(place,of,lead);return d==0f?skill:Mathf.Clamp(skill+d,Mathf.Min(.1f,skill),1f);}
 }

 // Racer mode, the drivers' heads (v22): what they remember between races, how they are set to the player, what the player is told about them.
 public sealed partial class RacerMode {
  // What each has learned about the bends here, by name, until the game is closed.
  static readonly Dictionary<string,BrBook> Books=new Dictionary<string,BrBook>();
  static BrBook BookOf(string name){BrBook b;if(Books.TryGetValue(name,out b))return b;if(Books.Count>=64)Books.Clear();Books[name]=b=new BrBook();return b;}

  // ---- the settings (RaceLabRacer.cfg) ----
  internal static bool MatchOn,LineOn; // match, brakeline
  static bool BrainSetting(string k,float f){if(k=="cuts")CutsOn=f>0f;else if(k=="match")MatchOn=f>0f;else if(k=="brakeline")LineOn=f>0f;else if(k=="weave")RmPilot.WeaveOn=f>0f;else if(k=="alleys")AlleysOn=f>0f;else if(k=="tactics")RmPilot.TacticsOn=f>0f;else return false;return true;}
  static void BrainSettings(List<RmItem> l){
   l.Add(RmItem.Flag("Match me",()=>MatchOn,v=>MatchOn=v,"After every race they get a little better or worse, by how you did."));
   l.Add(RmItem.Flag("Rivals take short cuts",()=>CutsOn,v=>CutsOn=v,"Across grass and empty plots, when it is quicker. You can too."));
   l.Add(RmItem.Flag("Rivals know the alleys",()=>AlleysOn,v=>AlleysOn=v,"Between houses, through parking lots and by other streets. They learn the ways you show them."));
   l.Add(RmItem.Flag("Rivals weave through traffic",()=>RmPilot.WeaveOn,v=>RmPilot.WeaveOn=v,"They look six seconds ahead and find the gaps instead of braking."));
   l.Add(RmItem.Flag("Rivals race with tricks",()=>RmPilot.TacticsOn,v=>RmPilot.TacticsOn=v,"Blocking, ramming, feints, slipstreams and working together. Every one of them has habits."));
   l.Add(RmItem.Flag("Braking line",()=>LineOn,v=>LineOn=v,"The quickest way on the road ahead in a race: green go, yellow lift, red brake."));}

  // ---- the race begins, runs, is over ----
  readonly float[] passWas=new float[16];readonly int[] passBits=new int[16];bool passNew;int brainErrors;
  void BrainRace(){linePilot=null;lineBroke=false;passNew=false;for(int k=0;k<field.Count;k++){Ride r=field[k];int who=r.Runner&15;passWas[who]=0f;int b=passBits[who]=Career.Num("side."+r.Name);if(r.Pilot!=null){r.Pilot.Foe=me.Slot+1;r.Pilot.Habit=RmHabit.Lean(b);}}}
  void BrainRules(){if(phase!=Phase.Race||race==null)return;RmCar c=me.C;
   for(int k=0;k<field.Count;k++){Ride r=field[k];if(r.Runner<=0||r.Runner>15||r.Gone||r.Pilot==null||r.Pilot.Home)continue;Vector3 d=r.C.P-c.P;float was=passWas[r.Runner],at=d.x*d.x+d.z*d.z>900f||Math.Abs(d.y)>4f?0f:Vector3.Dot(d,r.C.Forward);passWas[r.Runner]=at;
    if(!(was>0f)||!(at<0f)||c.Speed<8f||r.C.Speed<6f)continue;float side=-Vector3.Dot(d,r.C.Right);if(Math.Abs(side)>12f||Math.Abs(side)<.8f)continue;passBits[r.Runner]=RmHabit.Add(passBits[r.Runner],side>0f);passNew=true;}}
  partial void OnOver_Cuts(RmWhy why,int place){try{
    if(passNew){passNew=false;for(int k=0;k<field.Count;k++){Ride r=field[k];if(r.Runner>0&&r.Runner<16&&passBits[r.Runner]>1)Career.Set("side."+r.Name,passBits[r.Runner]);}CareerDirty=true;}
    if(!MatchOn||why==RmWhy.Forfeit||race==null||race.Free||rules.Skill>=0f||rules.Slip)return;int of=race.Who.Length;if(why!=RmWhy.Finished)place=of;float lead=99f;for(int k=0;k<field.Count;k++){Ride r=field[k];if(r.Runner<=0||r.Runner>=of||race.Who[r.Runner].Out)continue;lead=Mathf.Min(lead,race.Who[r.Runner].Left/Mathf.Clamp(r.C.Speed,14f,50f));}
    float now=RmMatch.Next(Skill,place,of,lead);if(now==Skill)return;notes.Add(now>Skill?"Match me: the others get a little better.":"Match me: the others get a little easier.");Skill=now;
   }catch(Exception ex){BrainFail("after the race",ex);}}
  void BrainFail(string what,Exception ex){if(brainErrors++<5)Debug.LogWarning("[RaceLab] Racer mode, the drivers, "+what+": "+ex);}

  // ---- how to beat him: one plain remark about a driver, always the same for the same name ----
  static readonly string[] Hints={"brakes late","blocks","hits back","slides","takes short cuts","saves his nitro"};
  internal static string HintOf(string name,float skill,bool cuts){RmNature n=RmNature.Of(name);if(RmPilot.TacticsOn&&n.Style!=RmStyle.None&&(n.Style!=RmStyle.Alleys||cuts&&AlleysOn)&&(n.Style!=RmStyle.Weaver||RmPilot.WeaveOn))return RmKnownFor.Names[(int)n.Style].ToLowerInvariant();BrLevel l=BrLevel.Of(skill);float[] s={n.Bold,n.Block,n.Aggro>.6f?n.Aggro:0f,n.Drift*.95f,cuts?l.Cuts*(.55f+.45f*n.Bold):0f,l.Fuel*n.Cool};int b=0;for(int i=1;i<s.Length;i++)if(s[i]>s[b])b=i;return Hints[b];}

  // ---- the braking line: the quickest way for the player's own car, on the road ahead ----
  const int Strips=24;RmPilot linePilot;float linePlanAt;bool lineBroke;static Mesh lineMesh;
  static Mesh LineMesh{get{if(lineMesh==null){lineMesh=new Mesh{name="RaceLab braking line",hideFlags=HideFlags.HideAndDontSave};lineMesh.vertices=new[]{new Vector3(-.5f,0f,-.5f),new Vector3(-.5f,0f,.5f),new Vector3(.5f,0f,.5f),new Vector3(.5f,0f,-.5f)};lineMesh.colors=new[]{Color.white,Color.white,Color.white,Color.white};lineMesh.triangles=new[]{0,1,2,0,2,3};lineMesh.RecalculateBounds();}return lineMesh;}}
  static readonly Color LineGo=new Color(.25f,1f,.4f),LineLift=new Color(1f,.82f,.15f),LineBrake=new Color(1f,.2f,.12f);
  // v: how fast the car can be there; u: how fast it is now.
  internal static Color LineColour(float v,float u){float d=u-v;return d<-1f?LineGo:d<1f?Color.Lerp(LineGo,LineLift,(d+1f)*.5f):Color.Lerp(LineLift,LineBrake,(d-1f)*.33f);}
  void BrakeLine(RenderManager.CameraInfo info){if(!LineOn||lineBroke||menu||garage||race==null||phase!=Phase.Race&&phase!=Phase.Count||raceLine==null||!raceLine.Done||race.Gate==null||race.Who[0].Done>=0f)return;RmPilot p=linePilot;float t=Time.realtimeSinceStartup;
   if(p==null||p.L!=raceLine||p.Car!=me.C){linePilot=p=new RmPilot(me.C,1,.7f){Told=true};p.Take(raceLine);p.Hint=meHint;linePlanAt=t+.4f;}
   else if(p.Stale&&t>linePlanAt){linePlanAt=t+.4f;p.Plan();}
   int h=Math.Abs(p.Hint-meHint)>60?meHint:p.Hint;float lat,s=raceLine.Find(me.C.P,ref h,60,out lat);p.Hint=h;if(Math.Abs(lat)>16f)return;Vector3 way=raceLine.Mid(s);if(me.C.Speed>4f&&Vector3.Dot(way,me.C.V)<0f)return;
   float u=me.C.Speed,step=4f+.1f*u,at=(Mathf.Floor(s/step)+2f)*step,glow=GateGlow;
   for(int k=0;k<Strips;k++,at+=step){if(at>raceLine.Length-2f)break;Vector3 dir;Vector3 q=raceLine.At(at,out dir);q.y+=.09f;if(!(dir.sqrMagnitude>.01f))continue;float a=Mathf.Clamp01((at-s-4f)/8f)*Mathf.Clamp01((Strips-k)/6f)*.8f;FxDraw.Put(LineMesh,FxDraw.Cover,q,Quaternion.LookRotation(dir),new Vector3(.34f,1f,step*.55f),LineColour(raceLine.Get(p.V,at),u),glow,a);}}
  void LineFree(){linePilot=null;if(lineMesh!=null)Destroy(lineMesh);lineMesh=null;}
  partial void OnDraw_Cuts(RenderManager.CameraInfo info){try{BrakeLine(info);}catch(Exception ex){lineBroke=true;BrainFail("the braking line",ex);}}

  // ---- pressure: a ring over the one the player sits behind; full, and he makes mistakes for a while ----
  static readonly Color PressHue=new Color(1f,.72f,.2f),PressFull=new Color(1f,.25f,.15f);
  partial void OnGui_Cuts(){if(phase!=Phase.Race||menu||garage||boardUp||HudMode==2||race==null)return;try{Camera cam=null;float K=RmDraw.K;for(int k=0;k<field.Count;k++){Ride r=field[k];RmPilot p=r.Pilot;if(p==null||!p.ByFoe||p.Press<=.04f&&!p.Rattled||!RmMath.Ok(r.Drawn))continue;if(cam==null&&(cam=Camera.main)==null)return;
     Vector3 q=cam.WorldToScreenPoint(r.Drawn+Vector3.up*(r.C.S.Size.y+.5f));if(!(q.z>2f)||q.z>45f||!RmMath.Ok(q))continue;Vector2 m=new Vector2(q.x+(MarksOn?62f*K:0f),Screen.height-q.y);float a=Mathf.Clamp01((45f-q.z)/10f)*.95f;RmDraw.Arc(m,15f*K,1f,new Color(0f,0f,0f,.45f*a));Color c=p.Rattled?PressFull:PressHue;c.a=p.Rattled&&!FxQ.Calm?a*(.65f+.35f*Mathf.Sin(clock*12f)):a;RmDraw.Arc(m,15f*K,p.Rattled?1f:p.Press,c);}}catch(Exception ex){BrainFail("the ring",ex);}}
 }
 public sealed partial class RmPilot {
  // For the marks over the line-up: how to beat him, in a few words.
  internal static string Hint_(string name){return RacerMode.HintOf(name,RacerMode.Skill,RacerMode.CutsOn);}
  // Somebody right behind him for a while: he starts to make mistakes. Press 0-1: how far that has got; Rattled: it has worked.
  public float Press;public bool ByFoe;public int Foe,Habit;float rattled;public bool Rattled{get{return rattled>0f;}} // Foe: the player's block Id; Habit: the side he likes to go by on (-1 left, 1 right)
  void Pressed(float dt){if(rattled>0f){if((rattled-=dt)<=0f)Press=0f;return;}bool on=false;for(int k=0;k<sides;k++){BrThing o=side[k];if(o.Kind!=BrKind.Racer)continue;float gap=Along-o.S-o.VS*since-o.Long-Car.S.Size.z*.5f;if(gap<-1f||gap>10f||Math.Abs(o.Lat-Lat)>6f||Car.U<10f)continue;on=true;if(o.Id==Foe){ByFoe=true;break;}ByFoe=false;}
   Press=Mathf.Clamp01(Press+(on?dt*.25f:-dt*.125f));if(Press>=1f)rattled=6f;}
 }
}
