using System;
using System.Collections.Generic;
using UnityEngine;
namespace CitiesStreetRacing {
 // v22: the flares of the city's own races (Unity's thread): one with smoke at every meet, three pairs behind its line that count down, a pair at every checkpoint near the
 // camera, more of them and the running arrows at the next one of the car that is watched, four under the finish. And what a meet is, floating over its flare.
 sealed class MeetFire {
  internal const int Near=12;
  internal int Main,Lit,Next=-1,Of=-1,Mids,Looked,Pairs;internal readonly int[] Count=new int[6],Arch=new int[4],Gate=new int[Near*2],More=new int[2],In=new int[Near];
  internal Vector3[] Seen,At=new Vector3[0],Dir=new Vector3[0];internal float[] Half=new float[0];internal bool[] Want=new bool[0];internal float Check,Lift;internal Vector3 To;
  internal MeetFire(){for(int i=0;i<Near;i++)In[i]=-1;}
  internal void Gates(){for(int i=0;i<Gate.Length;i++)RmFlares.Out(ref Gate[i]);for(int i=0;i<Near;i++)In[i]=-1;for(int i=0;i<2;i++)RmFlares.Out(ref More[i]);Next=Of=-1;}
  internal void Free(){RmFlares.Out(ref Main);for(int i=0;i<6;i++)RmFlares.Out(ref Count[i]);for(int i=0;i<4;i++)RmFlares.Out(ref Arch[i]);Gates();Lit=Pairs=0;Seen=null;Mids=0;}
 }
 // Which places get flares: no Unity objects (VerifyV22Marks.cs).
 public static class RaceMarkRules {
  // The checkpoints of a race with its laps unrolled, each place once: how many there are.
  public static int Places(Vector3[] g,Vector3[] at,float apart){int n=0;for(int i=0;i<g.Length&&n<at.Length;i++){bool dup=false;for(int k=0;k<n&&!dup;k++)dup=(at[k]-g[i]).sqrMagnitude<apart*apart;if(!dup)at[n++]=g[i];}return n;}
  public static int Nearest(Vector3[] at,int n,Vector3 p,float range){int best=-1;float bd=range*range;for(int i=0;i<n;i++){float d=(at[i]-p).sqrMagnitude;if(d<bd){bd=d;best=i;}}return best;}
  // The `most` of them nearest to the eye.
  public static void Close(Vector3[] at,int n,Vector3 eye,float range,int most,bool[] want){for(int i=0;i<n;i++)want[i]=false;for(int k=0;k<most;k++){int best=-1;float bd=range*range;for(int i=0;i<n;i++){if(want[i])continue;float d=(at[i]-eye).sqrMagnitude;if(d<bd){bd=d;best=i;}}if(best<0)return;want[best]=true;}}
  // How many of the three pairs burn, that many seconds into a countdown of so many.
  public static int Pairs(float t,float all){return Mathf.Clamp((int)(t/Mathf.Max(.5f,all-1f)*3f)+1,1,3);}
  // A card is read from the side; whoever looks down on it steeply gets the sign over the meet instead.
  public static bool Reads(Vector3 eye,Vector3 at){float x=eye.x-at.x,z=eye.z-at.z,y=eye.y-at.y;return y<.8f*Mathf.Sqrt(x*x+z*z);}
 }
 public static class RaceMarks {
  static readonly Color White=new Color(1f,.9f,.7f),Amber=new Color(1f,.55f,.12f),Red=new Color(1f,.16f,.1f),Green=new Color(.3f,1f,.4f);static int errors;
  // Where a meet's own flare stands: at the kerb beside the grid.
  internal static Vector3 Spot(MeetView v){return v.Spot+v.Right*(v.HalfWidth+.45f);}
  static ushort Car{get{ushort p=PlayerDrive.Car;return p!=0&&RaceEngine.IsPlayer(p)?PlayerSeat.Seen!=0?PlayerSeat.Seen:p:ActionCamera.Following;}}
  static void Keep(ref int h,Vector3 at,Color c,float size,float plume=0f){if(!RmFlares.Alive(h))h=RmFlares.Light(at,c,size,plume);}

  // Every frame for every meet, from MeetupVisuals.Update.
  internal static void Meet(MeetView v,MeetFire f,Vector3 eye){try{Meet_(v,f,eye);}catch(Exception ex){if(errors++<5)Debug.LogWarning("[RaceLab] Flares of a meet: "+ex);}}
  static void Meet_(MeetView v,MeetFire f,Vector3 eye){if(v.Phase==MeetPhase.Dispersing){f.Free();return;}Keep(ref f.Main,Spot(v),White,1.6f,26f);
   // the countdown: one pair after the other, all of them green at the go
   if(v.Phase==MeetPhase.Countdown){int want=RaceMarkRules.Pairs(v.PhaseTime,MeetRules.CountdownSeconds);while(f.Pairs<want){Vector3 mid=v.Line-v.Along*(5f*f.Pairs),side=v.Right*(v.HalfWidth+.45f);f.Count[f.Pairs*2]=RmFlares.Light(mid-side,Amber,1.2f);f.Count[f.Pairs*2+1]=RmFlares.Light(mid+side,Amber,1.2f);f.Pairs++;}f.Lit=1;}
   else if(f.Lit==1&&v.Phase==MeetPhase.Racing){f.Lit=2;for(int i=0;i<6;i++){RmFlares.Tone(f.Count[i],Green);RmFlares.Up(f.Count[i],1f);}}
   else if(f.Lit!=0&&(v.Phase!=MeetPhase.Racing||v.PhaseTime>4f)){f.Lit=f.Pairs=0;for(int i=0;i<6;i++)RmFlares.Out(ref f.Count[i]);}
   bool on=v.Gates!=null&&v.Gates.Length>0&&(v.Phase==MeetPhase.Lineup||v.Phase==MeetPhase.Countdown||v.Phase==MeetPhase.Racing||v.Running);if(!on){if(f.Seen!=null){f.Gates();f.Seen=null;f.Mids=0;}return;}
   Vector3[] g=v.Gates;if(f.Seen!=g){if(f.Seen==null||f.Seen.Length!=g.Length||f.Seen[0]!=g[0]||f.Seen[g.Length-1]!=g[g.Length-1]){f.Gates();if(f.At.Length<g.Length){f.At=new Vector3[g.Length];f.Dir=new Vector3[g.Length];f.Half=new float[g.Length];f.Want=new bool[g.Length];}f.Mids=RaceMarkRules.Places(g,f.At,30f);f.Looked=0;f.Check=0f;}f.Seen=g;} /* (a new array twice a second, the same race) */
   if(f.Looked<f.Mids){int i=f.Looked++;Vector3 at,dir;float half;ushort seg;bool road=Tracks.Snap(f.At[i],40f,out at,out dir,out half,out seg);f.Half[i]=road&&(v.Finish==Vector3.zero||(f.At[i]-v.Finish).sqrMagnitude>30f*30f)?half:-1f;if(road){f.At[i]=at;f.Dir[i]=dir;}f.Check=0f;return;}
   float now=RaceFx.Clock;if(now<f.Check&&f.Check-now<1f)return;f.Check=now+.25f;int most=RacerMode.On?3:MeetFire.Near;RaceMarkRules.Close(f.At,f.Mids,eye,RacerMode.On?350f:700f,most,f.Want);
   Next(v,f,g);
   for(int k=0;k<MeetFire.Near;k++){int i=f.In[k];if(i>=0&&!f.Want[i]){RmFlares.Out(ref f.Gate[k*2]);RmFlares.Out(ref f.Gate[k*2+1]);f.In[k]=-1;}else if(i>=0)f.Want[i]=false;}
   for(int i=0;i<f.Mids;i++){if(!f.Want[i]||f.Half[i]<0f)continue;for(int k=0;k<MeetFire.Near;k++){if(f.In[k]>=0)continue;f.In[k]=i;Pair(f,i,0f,k*2,f.Gate);break;}}}
  static void Pair(MeetFire f,int i,float back,int k,int[] into){Vector3 d=f.Dir[i],side=new Vector3(d.z,0f,-d.x)*(f.Half[i]+.45f),at=f.At[i]-d*back;into[k]=RmFlares.Light(at-side,Amber,1f);into[k+1]=RmFlares.Light(at+side,Amber,1f);}
  // The next checkpoint of the car that is watched: two flares more, and its arrows (Draw). The one it has passed flares up.
  static void Next(MeetView v,MeetFire f,Vector3[] g){int next=-1;ushort car=Car;if(car!=0&&(v.Phase==MeetPhase.Racing||v.Running)){Standing[] all=Street.Standings;for(int k=0;k<all.Length;k++)if(all[k].Car==car&&all[k].MeetId==v.Id&&!all[k].Finished)next=all[k].Next;}if(next>=g.Length)next=-1;if(next==f.Next)return;
   int was=f.Of;f.Next=next;for(int k=0;k<2;k++)RmFlares.Out(ref f.More[k]);f.Of=next<0?-1:RaceMarkRules.Nearest(f.At,f.Mids,g[next],45f);
   if(was>=0)for(int k=0;k<MeetFire.Near;k++)if(f.In[k]==was){RmFlares.Up(f.Gate[k*2],1f);RmFlares.Up(f.Gate[k*2+1],1f);}
   if(f.Of<0)return;if(f.Half[f.Of]>=0f)Pair(f,f.Of,7f,0,f.More);f.To=Vector3.zero;for(int k=next+1;k<g.Length;k++){Vector3 d=g[k]-f.At[f.Of];d.y=0f;if(d.sqrMagnitude<30f*30f)continue;f.To=d.normalized;break;}}
  // The finish of a race from one place to another: a red one before and behind each foot of the arch (they burn without the arch as well).
  internal static void Arch(MeetFire f,bool on,MeetView v){try{if(!on){if(f.Arch[0]!=0)for(int i=0;i<4;i++)RmFlares.Out(ref f.Arch[i]);return;}Vector3 a=v.FinishAlong.sqrMagnitude>.01f?v.FinishAlong.normalized:Vector3.forward,side=new Vector3(a.z,0f,-a.x)*(Math.Max(v.HalfWidth,5f)+.6f);
    for(int i=0;i<4;i++){if(RmFlares.Alive(f.Arch[i]))continue;Vector3 p=v.Finish+side*(i<2?-1f:1f)+a*((i&1)==0?-2.5f:2.5f);Vector3 at,dir;float half;ushort seg;if(i==0)f.Lift=Tracks.Snap(v.Finish,20f,out at,out dir,out half,out seg)?at.y:v.Finish.y;p.y=f.Lift;f.Arch[i]=RmFlares.Light(p,Red,1f);}}
   catch(Exception ex){if(errors++<5)Debug.LogWarning("[RaceLab] Flares of a finish: "+ex);}}

  // From RmRender.BeginRendering while nobody drives in racer mode: the arrows and the cards.
  static readonly string[] rows=new string[4];static int rowsOf;static float rowsAt;
  internal static void Draw(RenderManager.CameraInfo info){if(!Street.Active||info==null||info.m_camera==null||MeetupVisuals.Me==null||InfoManager.instance.CurrentMode!=InfoManager.InfoMode.None)return;Vector3 eye=info.m_position;MeetView[] all=Meetups.Published;float t=RaceFx.Clock;int best=-1;float bd=215f*215f;
   for(int k=0;k<all.Length;k++){MeetFire f=MeetupVisuals.Me.FireOf(all[k].Id);if(f==null)continue;
    if(f.Of>=0&&f.To.sqrMagnitude>.1f&&(f.At[f.Of]-eye).sqrMagnitude<600f*600f){Quaternion q=RmMath.Axis(Vector3.up,Mathf.Atan2(f.To.x,f.To.z));float glow=Mathf.Lerp(FxTune.GateNight,FxTune.GateDay,FxShaders.Day);for(int a=0;a<3;a++){float r=Mathf.Repeat(t*.55f+a/3f,1f);FxDraw.Put(FxDraw.Chevron,FxDraw.Cover,f.At[f.Of]+Vector3.up*7.2f+f.To*((r-.5f)*11f),q,Vector3.one*1.7f,new Color(1f,.92f,.55f,1f),glow,.98f*Mathf.Sin(r*Mathf.PI));}}
    if(all[k].Phase==MeetPhase.Dispersing||all[k].Phase==MeetPhase.Racing)continue;Vector3 at=Spot(all[k]);float d=(at-eye).sqrMagnitude;if(d<bd&&RaceMarkRules.Reads(eye,at)){bd=d;best=k;}}
   if(best<0||!RacerMode.CardsOn)return;MeetView v=all[best];if(rowsOf!=v.Id||t>=rowsAt||t<rowsAt-1f){rowsOf=v.Id;rowsAt=t+.5f;Rows(v,rows);}RmCards.Put(v.Id,rows,4,v.Legal?new Color(.35f,.75f,1f):Amber,Spot(v),eye,1f/3f);}
  // What is said about a meet over its flare. (The one place for it.)
  public static void Rows(MeetView v,string[] r){Track k=v.Track!=0?Tracks.Find(v.Track):null;r[0]=k!=null&&FlareText.Can(k.Name)&&k.Name.Length>0?k.Name:"Street race meet";
   if(k!=null){r[1]=PanelText.Route(k);int cut=r[1].IndexOf(", dirt",StringComparison.Ordinal);if(cut>0)r[1]=r[1].Substring(0,cut);}else{int cp=v.Gates!=null?RaceMarkRules.Places(v.Gates,new Vector3[v.Gates.Length],30f):0;r[1]=cp>1?cp+" checkpoints":"";}
   int cars=v.Racers!=null&&v.Racers.Length>0?v.Racers.Length:v.Grid!=null?v.Grid.Length:0;string who=v.Phase==MeetPhase.Crowd?v.People+" of "+v.Needed+" people here":cars==1?"1 racer here":cars+" racers here";r[2]=v.Theme>=0?who+"  "+Meetups.ThemeName(v.Theme):who;r[3]=v.Legal?"Legal race":"Street race";}
  internal static void Clear(){rowsOf=0;rowsAt=0f;errors=0;}
 }
}
