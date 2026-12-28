using System;
using UnityEngine;
namespace CitiesStreetRacing {
 // v22: the player's seat behind the finish: the car stops by itself (RaceDriver.Finishing), the camera is the player's, and hops to those who still race.
 public sealed partial class PlayerSeat {
  internal static ushort Seen;bool watch,asked;float watchAt,seenIn=-1f;int stillOut=-1;string still="",whose="";ushort whoseCar;float fovNow=60f,pull,wasU;ushort wasCar;
  void WatchOff(){watch=asked=false;Seen=0;seenIn=-1f;stillOut=-1;whoseCar=0;}
  // Whether the player is in. Every frame: who can still be watched, and how many there are.
  bool Watch(ushort car){Standing[] all=Street.Standings;int meet=0,left=0;bool into=false,there=false,done=false;for(int i=0;i<all.Length;i++)if(all[i].Car==car){into=all[i].Finished;meet=all[i].MeetId;}if(!into){if(watch)WatchOff();return false;}
   for(int i=0;i<all.Length;i++){if(all[i].MeetId!=meet||all[i].Car==car)continue;if(!all[i].Finished)left++;if(all[i].Car==Seen){there=true;done=all[i].Finished;}}
   if(!watch){watch=true;asked=false;watchAt=Time.unscaledTime;Seen=0;orbitYaw=orbitPitch=0f;if(!RacerMode.WatchOn){asked=true;PlayerDrive.AskSkip();}}
   if(Seen!=0){if(!there||(VehicleManager.instance.m_vehicles.m_buffer[Seen].m_flags&Vehicle.Flags.Spawned)==0)See(0);else if(!done)seenIn=-1f;else if(seenIn<0f)seenIn=Time.unscaledTime+2f;else if(Time.unscaledTime>seenIn)Hop(car,1);} /* (whoever comes in stays in the picture for a moment) */
   if(left!=stillOut||Seen!=whoseCar){stillOut=left;whoseCar=Seen;whose=Seen==0?"":"Watching "+League.NameOf(Seen)+".  ";still=left<=0?"":left==1?"ONE STILL DRIVING":left+" STILL DRIVING";whose+=still;}return true;}
  void See(ushort car){if(car==Seen)return;Seen=car;seenIn=-1f;havePos=false;}
  // To the next one who still races, in the order of the places; behind the last one comes the own car.
  void Hop(ushort car,int by){Standing[] all=Street.Standings;int meet=0,at=-1,n=all.Length;for(int i=0;i<n;i++){if(all[i].Car==car)meet=all[i].MeetId;if(Seen!=0&&all[i].Car==Seen)at=i;}if(at<0)at=by>0?-1:n;
   for(at+=by;at>=0&&at<n;at+=by)if(all[at].MeetId==meet&&all[at].Car!=car&&!all[at].Finished){See(all[at].Car);return;}See(0);}
  void WatchHands(ushort car,int hop,bool go){if(hop!=0)Hop(car,hop);if(go&&!asked&&Time.unscaledTime-watchAt>.6f){asked=true;PlayerDrive.AskSkip();}}
  static bool Typing{get{return GUIUtility.keyboardControl!=0||Ui.Typing;}}
  // How wide the picture is and how far off the car, with its speed (RaceFeel.cs; off: as it always was).
  float Feel(ushort car,float dt){float u=RaceEngine.Speed(car),k=RacerMode.FeelK;if(car!=wasCar){wasCar=car;wasU=u;pull=0f;}float a=dt>.0001f?(u-wasU)/dt:0f;wasU=u;if(Math.Abs(a)>40f)a=0f;pull=Mathf.Lerp(pull,a,1f-Mathf.Exp(-dt*4f));bool nitro;RaceEngine.Nitro(car,out nitro);
   fovNow=Mathf.Lerp(fovNow,k<=0f?60f:RmFeel.Fov(Math.Abs(u),nitro,k)-4f,1f-Mathf.Exp(-dt*3.5f));return RmFeel.Pull(pull,k);}
  // Under the dash, in place of the driving keys.
  void Prompt(Rect dash,float k){if(still.Length==0&&!asked)return;
   string head=asked?"Deciding...":whose,a=PlayerDrive.Pad?"LB / RB":"Left / Right",b=PlayerDrive.Pad?"A":"Enter";float h=24f*k,y=dash.yMax+5f*k,w=Hud.Wide(head,12f)+24f*k;if(!asked)w+=Hud.Wide(a,11.5f)+Hud.Wide("watch them",12f)+Hud.Wide(b,11.5f)+Hud.Wide("results now",12f)+68f*k;
   Rect r=new Rect((Screen.width-w)*.5f,y,w,h);Hud.Panel(r,Color.clear);float x=r.x+10f*k;Hud.Text(new Rect(x,y,500f*k,h),head,12f,Ui.Text);x+=Hud.Wide(head,12f)+14f*k;if(asked)return;
   x+=Hud.Chip(x,y+3f*k,a,Ui.Quiet);Hud.Text(new Rect(x,y,300f*k,h),"watch them",12f,Ui.Text);x+=Hud.Wide("watch them",12f)+14f*k;x+=Hud.Chip(x,y+3f*k,b,Ui.Quiet);Hud.Text(new Rect(x,y,300f*k,h),"results now",12f,Ui.Text);}
 }
}
