// Offline tests: people who are knocked over in racer mode (RacerModeDoll.cs, RacerModePeople.cs). See VerifyStreet.cs.
using System;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;
using CitiesStreetRacing;
public static partial class VerifyHarmony {
 static readonly int[][] dollRods={new[]{1,2},new[]{7,8},new[]{1,7},new[]{2,8},new[]{1,8},new[]{2,7},new[]{0,1},new[]{0,2},new[]{1,3},new[]{2,4},new[]{3,5},new[]{4,6},new[]{7,9},new[]{8,10},new[]{9,11},new[]{10,12}};
 // One fall: mode 0 flat, 1 the car drives on, 2 up a slope, 3 a wall 8 m ahead, 4 the car goes on pushing at the same speed, 5 a parked car in the way.
 static void DollFalls(int mode,float speed,int runs,int seed,out string said,out bool good){System.Random r=new System.Random(seed);float rod=0f,rest=0f,below=0f,wall=0f,knee=0f,far=0f,late=0f,high=0f;int nan=0,awake=0;Vector3[] m=new Vector3[RmDoll.N];
  for(int q=0;q<runs;q++){RmDoll.Man(Vector3.zero,(float)r.NextDouble()*6.28f,1.05f+(float)r.NextDouble()*.85f,m);if(!RmDoll.Good(m))nan+=1000;RmDoll d=new RmDoll(m);float side=(float)r.NextDouble()*2f-1f;Vector3 v,s;RmDoll.Launch(new Vector3(0f,0f,speed),side,out v,out s);d.Knock(v,s,r);
   Vector3 cp=new Vector3(-side*.8f,0f,-2.5f),cv=new Vector3(0f,0f,speed);if(mode==3){RmBox b=new RmBox(new Vector3(0f,0f,7.8f),0f,.45f,.45f);RmContact c;if(!b.Wall(new Vector2(-20f,8f),new Vector2(20f,8f),out c))nan+=1000;d.Walls.Add(RmFolk.Wall(c,b));}
   RmBody.Floor f=delegate(Vector3 a,out float y){y=mode==2?a.z*.12f:0f;return true;};
   if(mode==5)d.Cars.Add(new RmDoll.Car{P=new Vector3(0f,0f,6f),Half=.9f,Long=2.2f,High=1.4f});
   while(!d.Rest&&d.Age<20f){if(mode==1||mode==4){cp+=cv/60f;if(mode==1)cv*=1f-.1f/60f;d.Cars.Clear();d.Cars.Add(new RmDoll.Car{P=cp,V=cv,Half=.9f,Long=2.2f,High=1.35f});}
    float k=d.Go(1f/60f,f);if(!(k>=0f&&k<=1f)||!d.Sane){nan++;break;}
    foreach(int[] e in dollRods)rod=Math.Max(rod,Math.Abs((d.P[e[0]]-d.P[e[1]]).magnitude/(m[e[0]]-m[e[1]]).magnitude-1f));
    for(int i=0;i<RmDoll.N;i++){float y;f(d.P[i],out y);below=Math.Max(below,y-d.P[i].y);high=Math.Max(high,d.P[i].y-y);if(mode==3)wall=Math.Max(wall,d.P[i].z-8f);}
    if(d.Age>1f)for(int j=0;j<2;j++)knee=Math.Max(knee,-d.Knee(j,d.Front));}
   if(!d.Rest)awake++;foreach(int[] e in dollRods)rest=Math.Max(rest,Math.Abs((d.P[e[0]]-d.P[e[1]]).magnitude/(m[e[0]]-m[e[1]]).magnitude-1f));late=Math.Max(late,d.Age);far=Math.Max(far,d.Mid.magnitude);if(!d.Landed&&mode!=5||!RmMath.Ok(d.Facing))nan++;}
  said=" at "+speed+" m/s: still after "+late.ToString("0.0")+" s, "+far.ToString("0")+" m on, "+high.ToString("0.0")+" m up; lengths "+(rod*100f).ToString("0")+"% off (lying "+(rest*100f).ToString("0.0")+"%), knees "+knee.ToString("0.00")+", under the ground "+below.ToString("0.000")+", in the wall "+wall.ToString("0.000")+(nan>0?", BAD "+nan:"")+(awake>0?", never still "+awake:"");
  good=nan==0&&awake==0&&rod<.16f&&rest<.03f&&below<.002f&&wall<.02f&&knee<.1f&&late<10f&&far<(mode==1||mode==4?60f:32f)&&high<4.5f;}
 static readonly string[] dollModes={"on flat ground","with the car driving on","up a slope","with a wall ahead","pushed along by the car","against a parked car"};
 static void DollCheck(int mode,params float[] speeds){foreach(float s in speeds){string said;bool good;DollFalls(mode,s,8,mode*100+(int)s,out said,out good);Require(good,"people: knocked over "+dollModes[mode]+said);}}
 static void V20_FallFlat(){DollCheck(0,3.5f,10f,20f,60f);DollCheck(2,10f,35f);}
 static void V20_FallCar(){DollCheck(1,4f,20f,60f);DollCheck(4,4f,8f);}
 static void V20_FallWall(){DollCheck(3,10f,35f);DollCheck(5,10f,20f);
  // no ground at all, no time, a bad number
  Vector3[] m=new Vector3[RmDoll.N];RmDoll.Man(Vector3.zero,1f,1.8f,m);RmDoll d=new RmDoll(m);RmBody.Floor none=delegate(Vector3 a,out float y){y=float.NaN;return true;};d.Go(0f,none);d.Go(float.NaN,none);Require(d.Sane&&d.Age==0f,"people: a frame of no length moves nobody");for(int k=0;k<120;k++)d.Go(1f/60f,none);Require(d.Sane&&d.Mid.y<-10f&&!d.Rest,"people: with no ground they fall, and stay whole");
  m[3].x=float.NaN;Require(!RmDoll.Good(m),"people: a joint that is no number is not used");d.P[4].y=float.NaN;Require(!d.Sane,"people: a body gone bad is noticed");
  // woken by a car while lying there
  RmDoll.Man(Vector3.zero,0f,1.75f,m);d=new RmDoll(m);RmBody.Floor flat=delegate(Vector3 a,out float y){y=0f;return true;};Vector3 v,s;RmDoll.Launch(new Vector3(0f,0f,9f),0f,out v,out s);d.Knock(v,s,new System.Random(3));while(!d.Rest&&d.Age<12f)d.Go(1f/60f,flat);Vector3 at=d.Mid;d.Wake();Vector3 cp=at-Vector3.forward*4f;for(int k=0;k<240;k++){cp.z+=5f/60f;d.Cars.Clear();if(k<90)d.Cars.Add(new RmDoll.Car{P=cp,V=Vector3.forward*5f,Half=.9f,Long=2.2f,High=1.35f});d.Go(1f/60f,flat);}Require(d.Sane&&(d.Mid-at).magnitude>.8f,"people: a car that comes up against somebody lying there pushes them on ("+(d.Mid-at).magnitude.ToString("0.0")+" m)");}
 static void V20_FolkRules(){System.Random r=new System.Random(7);Func<Vector3> u=()=>RmTurn.Unit(new Vector3((float)r.NextDouble()-.5f,(float)r.NextDouble()-.5f,(float)r.NextDouble()-.5f),Vector3.up);float w1=0f,w2=0f;
  for(int i=0;i<3000;i++){Vector3 a=u(),b=u();w1=Math.Max(w1,(RmTurn.Swing(a,b)*a-b).magnitude);Quaternion q=RmTurn.Frame(a,b);Vector3 up=RmTurn.Unit(b-a*Vector3.Dot(a,b),b);w2=Math.Max(w2,Math.Max((q*Vector3.forward-a).magnitude,(q*Vector3.up-up).magnitude));}
  Require(w1<2e-4f&&w2<2e-3f&&(RmTurn.Swing(Vector3.up,Vector3.down)*Vector3.up+Vector3.up).magnitude<1e-4f,"people: turning a bone to where it should point ("+w1+", "+w2+")");
  // the front of a body, and which way it gets up
  Vector3[] m=new Vector3[RmDoll.N];RmDoll.Man(new Vector3(5f,2f,3f),.7f,1.75f,m);RmDoll d=new RmDoll(m);Require((d.Front-new Vector3(Mathf.Sin(.7f),0f,Mathf.Cos(.7f))).magnitude<.02f&&d.Up.y>.99f,"people: which way somebody faces");
  Vector3[] lie=new Vector3[RmDoll.N];for(int i=0;i<RmDoll.N;i++){Vector3 p=m[i]-new Vector3(5f,2f,3f);p=RmMath.Axis(Vector3.up,-.7f)*p;lie[i]=RmMath.Axis(Vector3.right,-Mathf.PI*.5f)*p;}Vector3 head=RmTurn.Unit(lie[0]-lie[11],Vector3.up);float yaw=new RmDoll(lie).Facing;Vector3 f=new Vector3(Mathf.Sin(yaw),0f,Mathf.Cos(yaw));Require(Vector3.Dot(f,head)<-.95f,"people: someone on their back sits up towards their feet");
  // who steps aside
  int see=0;float lo=9f,hi=0f;for(int i=1;i<20000;i++){if(RmFolk.Reacts((ushort)i))see++;float n=RmFolk.Notice((ushort)i);lo=Math.Min(lo,n);hi=Math.Max(hi,n);}Require(see>14500&&see<15500&&lo>=.349f&&hi<=.901f&&hi-lo>.5f,"people: "+(see/200)+"% see a car coming, "+lo.ToString("0.00")+"-"+hi.ToString("0.00")+" s before it is there");
  foreach(float speed in new[]{8f,14f,28f,55f}){int hit=0;const int N=3000;for(int i=0;i<N;i++){ushort id=(ushort)(1+r.Next(65000));float z=60f,x=(float)r.NextDouble()*2.5f-1.25f,t=.16f*(float)r.NextDouble();bool h=false;while(z>-3f&&!h){z-=speed/60f;t+=1f/60f;if(t>=.16f){t-=.16f;x+=RmFolk.Aside(z,x,speed,Mathf.Clamp(speed*.9f,8f,45f),id,false);}h=RmFolk.Hit(Vector3.zero,0f,.95f,2.25f,new Vector3(0f,0f,speed),1f/60f,new Vector3(x,0f,z));}if(h)hit++;}
   float share=hit/(float)N;Require(share>.25f&&share<.75f,"people: at "+(speed*3.6f).ToString("0")+" km/h "+(share*100f).ToString("0")+"% of those right in the way are hit");}
  bool clear=true;for(int i=1;i<500;i++){float x=.2f*(i%9-4),z=40f;while(z>3f){z-=20f*.16f;x+=RmFolk.Aside(z,x,20f,18f,(ushort)i,true);}if(RmFolk.Hit(Vector3.zero,0f,.95f,2.25f,new Vector3(0f,0f,20f),0f,new Vector3(x,0f,0f)))clear=false;}Require(clear,"people: with the switch off everybody jumps clear");
  Require(RmFolk.Aside(2f,.5f,1f,8f,1,false)>0f&&RmFolk.Aside(2f,-.5f,1f,8f,1,false)<0f&&RmFolk.Aside(2f,1.6f,1f,8f,1,false)==0f&&RmFolk.Aside(2f,.5f,.1f,8f,1,false)==0f,"people: a car at walking pace nudges those in front of it aside, a parked one nobody");
  // who is hit
  Vector3 v=new Vector3(0f,0f,60f);Require(RmFolk.Hit(Vector3.zero,0f,.9f,2.2f,v,.05f,new Vector3(1.2f,.1f,-3.5f))&&!RmFolk.Hit(Vector3.zero,0f,.9f,2.2f,Vector3.zero,.05f,new Vector3(1.2f,0f,-3.5f))&&!RmFolk.Hit(Vector3.zero,0f,.9f,2.2f,v,.05f,new Vector3(1.3f,0f,0f))&&!RmFolk.Hit(Vector3.zero,0f,.9f,2.2f,v,.05f,new Vector3(0f,-5f,0f))&&!RmFolk.Hit(new Vector3(0f,2.5f,0f),0f,.9f,2.2f,v,.05f,Vector3.zero),"people: hit on the way between two pictures, not beside the car, under the bridge it is on or under it as it flies over");
  Require(RmFolk.Hit(Vector3.zero,Mathf.PI*.5f,.9f,2.2f,Vector3.zero,0f,new Vector3(2.4f,0f,0f))&&!RmFolk.Hit(Vector3.zero,Mathf.PI*.5f,.9f,2.2f,Vector3.zero,0f,new Vector3(0f,0f,2.4f)),"people: the car's outline turns with it");
  Require(RmFolk.Side(Vector3.zero,new Vector3(0f,0f,9f),.9f,new Vector3(.6f,0f,2f))>.4f&&RmFolk.Side(Vector3.zero,new Vector3(9f,0f,0f),.9f,new Vector3(2f,0f,.6f))<-.4f,"people: which side of the car they stood");}
 // The game's own lists of who is where, with nobody lost from them.
 static void V20_FolkGrid(){CitizenManager cm=(CitizenManager)System.Runtime.Serialization.FormatterServices.GetUninitializedObject(typeof(CitizenManager));cm.m_citizenGrid=new ushort[2160*2160];cm.m_instances=new Array16<CitizenInstance>(65536u);CitizenInstance[] all=cm.m_instances.m_buffer;System.Random r=new System.Random(5);const int N=60;
  Func<ushort,Vector3> at=id=>all[id].GetLastFramePosition();Action<ushort,Vector3> put=(id,p)=>{all[id].m_flags=CitizenInstance.Flags.Created|CitizenInstance.Flags.Character;all[id].m_citizen=id*3u;all[id].m_infoIndex=4;all[id].m_lastFrame=(byte)(id%4);all[id].m_frame0.m_position=all[id].m_frame1.m_position=all[id].m_frame2.m_position=all[id].m_frame3.m_position=p;cm.AddToGrid(id,ref all[id]);};
  Func<string> wrong=()=>{int[] seen=new int[N+1];for(int z=1070;z<1090;z++)for(int x=1070;x<1090;x++){int guard=0;for(ushort id=cm.m_citizenGrid[z*2160+x];id!=0;id=all[id].m_nextGridInstance){if(++guard>N)return "a list without an end";seen[id]++;Vector3 p=at(id);if(RmFolk.Cell(p.x)!=x||RmFolk.Cell(p.z)!=z)return id+" in the wrong list";}}for(int i=1;i<=N;i++)if(seen[i]!=1)return i+" listed "+seen[i]+" times";return null;};
  for(int i=1;i<=N;i++)put((ushort)i,new Vector3((float)r.NextDouble()*24f-12f,0f,(float)r.NextDouble()*24f-12f));string bad=wrong();for(int k=0;k<4000&&bad==null;k++){ushort id=(ushort)(1+r.Next(N));Vector3 s=new Vector3((float)r.NextDouble()*2.2f-1.1f,0f,(float)r.NextDouble()*2.2f-1.1f);if(Math.Abs(at(id).x+s.x)>60f||Math.Abs(at(id).z+s.z)>60f)continue;RmPeople.Shift(cm,id,ref all[id],s);bad=wrong();}
  Require(bad==null,"people: stepping aside keeps the city's lists of who is where whole"+(bad!=null?": "+bad:""));
  // held where they are, put down somewhere else, once
  try{RmPeople.Down d=RmPeople.Hold(7,21u,4);Require(d!=null&&RmPeople.Hold(7,21u,4)==null&&RmPeople.Hidden[7]&&!RmPeople.PersonHeld(7,ref all[7])&&RmPeople.PersonHeld(8,ref all[8])&&!d.Gone,"people: somebody knocked over is held, others walk on");
   RmPeople.Stand(cm,d,new Vector3(33f,2f,-21f),1f);Vector3 f=all[7].m_frame2.m_rotation*Vector3.forward;Require(d.Gone&&!RmPeople.Hidden[7]&&RmPeople.Count==0&&(at(7)-new Vector3(33f,2f,-21f)).magnitude<.001f&&all[7].m_frame0.m_position==all[7].m_frame3.m_position&&Math.Abs(f.x-Mathf.Sin(1f))<.001f&&wrong()==null&&RmPeople.PersonHeld(7,ref all[7]),"people: and put down where they got up, in the right list");
   RmPeople.Down e=RmPeople.Hold(7,21u,4);RmPeople.Stand(cm,d,Vector3.zero,0f);Require(RmPeople.Hidden[7]&&!e.Gone&&at(7).x>30f,"people: giving somebody back twice does nothing the second time");RmPeople.Stand(cm,e,new Vector3(float.NaN,0f,0f),0f);Require(e.Gone&&at(7).x>30f&&wrong()==null,"people: with no good place they stay where they stood");
   // the city gives the number to somebody else, or takes them into a bus
   e=RmPeople.Hold(9,27u,4);all[9].m_citizen=99u;Require(RmPeople.PersonHeld(9,ref all[9])&&e.Gone&&!RmPeople.Hidden[9],"people: a number given to somebody else is let go");e=RmPeople.Hold(10,30u,4);RmPeople.PersonGone(10);Require(e.Gone&&!RmPeople.Hidden[10],"people: somebody the city takes away is let go");Vector3 was=at(11);e=RmPeople.Hold(11,33u,4);all[11].m_flags=CitizenInstance.Flags.Created;RmPeople.Stand(cm,e,Vector3.one,0f);Require(e.Gone&&at(11)==was&&RmPeople.Count==0,"people: somebody who has got on a bus isn't put back in the street");}
  finally{for(ushort k=7;k<12;k++)RmPeople.PersonGone(k);}}
}
