// Offline tests of v23's traffic: what a driver of the city does about a racer (RacerModeHeed.cs), driven as the game drives a car.
using System;
using UnityEngine;
using CitiesStreetRacing;
public static partial class VerifyHarmony {
 static RmHooks.Seen Hs(float x,float z,float vx,float vz,float yaw=float.NaN){if(float.IsNaN(yaw))yaw=vx*vx+vz*vz>.01f?Mathf.Atan2(vx,vz):0f;return new RmHooks.Seen{P=new Vector3(x,0f,z),V=new Vector3(vx,0f,vz),F=new Vector3(Mathf.Sin(yaw),0f,Mathf.Cos(yaw)),Half=.95f,Long=2.2f};}
 // A city car going north down its lane at v, the way the game steps it (every .2667 s; 4.2 m/s2 at most, more when it is asked to brake hard). Smallest room between the two (less than 0: they touched), its speed at the end, how far it moved over.
 static float HeedRun(float v,RmHooks.Seen s,float secs,out float end,out float over,out float slowest,bool aware=true,Func<float,Vector3> turn=null,bool stamp=false){const float h=CarPhysics.StepSeconds,B=4.2f;float z=0f,x=0f,want=v,shift=0f,eased=-9f,room=1e9f;slowest=v;Vector3 f=Vector3.forward;s=new RmHooks.Seen{P=s.P,V=s.V,F=s.F,Half=s.Half,Long=s.Long,W=s.W}; /* (one of its own: it is moved) */
  for(float t=0f;t<secs;t+=h){Vector3 p=new Vector3(x,0f,z);RmAhead way=new RmAhead(p,p+new Vector3(shift-x,0f,8f+v*.6f),p+new Vector3(shift-x,0f,30f+v),p+new Vector3(shift-x,0f,60f+v),p+new Vector3(shift-x,0f,90f+v));RmHeedWord w=aware?RmHeed.Look(way,f,v,.95f,2.2f,B*.9f,s,1f):stamp?new RmHeedWord{Most=0f,Hard=true}:new RmHeedWord{Most=RmHeed.Free};
   float go=Mathf.Min(want,w.Most),down=B*h;if(w.Hard)down+=Mathf.Clamp(v-B*.9f*h-go,0f,B*.99f*h);v=go<v?Mathf.Max(go,v-down):Mathf.Min(go,v+.8f*h*3f);if(v<0f)v=0f;if(w.Ease!=0f&&t-eased>3.3f){eased=t;shift+=w.Ease;}
   for(int k=0;k<8;k++){float d=h/8f;z+=v*d;x=Mathf.MoveTowards(x,shift,v*.12f*d);if(turn!=null)s.V=turn(t+k*d);s.P+=s.V*d;Vector3 r=s.P-new Vector3(x,0f,z);float a=Mathf.Abs(r.z)-2.2f-(Mathf.Abs(s.F.z)*s.Long+Mathf.Abs(s.F.x)*s.Half),b=Mathf.Abs(r.x)-.95f-(Mathf.Abs(s.F.x)*s.Long+Mathf.Abs(s.F.z)*s.Half);room=Mathf.Min(room,Mathf.Max(a,b));}
   slowest=Mathf.Min(slowest,v);}end=v;over=x;return room;}
 static void V23_HeedRoad(){float end,over,low;
  foreach(float v in new[]{8f,14f,22f,30f}){float r=HeedRun(v,Hs(0f,140f,0f,0f),20f,out end,out over,out low);Require(r>.5f&&r<9f&&end<.6f,"traffic: at "+v*3.6f+" km/h it stops behind a racer that stands in its lane ("+r.ToString("0.0")+" m)");}
  {float r=HeedRun(30f,Hs(0f,140f,0f,0f,1.57f),20f,out end,out over,out low);Require(r>.5f&&end<.6f,"traffic: and for one that lies across the road ("+r.ToString("0.0")+" m)");}
  {float r=HeedRun(30f,Hs(0f,70f,0f,12f),20f,out end,out over,out low);Require(r>1f&&Mathf.Abs(end-12f)<2f,"traffic: on a highway it closes up on a slow racer and follows ("+r.ToString("0.0")+" m, "+end.ToString("0.0")+" m/s)");}
  {float r=HeedRun(30f,Hs(0f,30f,0f,30f),20f,out end,out over,out low,true,t=>new Vector3(0f,0f,Mathf.Max(0f,30f-9f*Mathf.Max(0f,t-3f))));Require(r>0f&&end<1f,"traffic: a racer brakes hard right in front of it and isn't rammed ("+r.ToString("0.0")+" m)");}
  float blind=HeedRun(30f,Hs(0f,30f,0f,30f),20f,out end,out over,out low,false,t=>new Vector3(0f,0f,Mathf.Max(0f,30f-9f*Mathf.Max(0f,t-3f))));Require(blind<0f,"traffic: (one that doesn't look would have)");
 }
 static void V23_HeedCross(){float end,over,low;int hit=0,blind=0,n=0,none=0;
  // racers that cut across from the side, at every speed and moment
  for(float rv=10f;rv<=40f;rv+=10f)for(float at=30f;at<=110f;at+=8f)foreach(float side in new[]{-1f,1f})foreach(float v in new[]{12f,20f,28f}){float t=at/v;RmHooks.Seen s=Hs(side*rv*t,at,-side*rv,0f);n++;bool no=HeedRun(v,s,t+4f,out end,out over,out low,false,null,true)<0f;if(no)none++;if(HeedRun(v,s,t+4f,out end,out over,out low)<0f){hit++;if(!no)Console.WriteLine("   hit: racer "+rv+" m/s, "+at+" m off, car "+v+" m/s");}if(HeedRun(v,s,t+4f,out end,out over,out low,false)<0f)blind++;}
  Console.WriteLine("  crossing: "+n+" ways, hit "+hit+", without looking "+blind+", with the brakes stamped on from the first moment "+none);Require(blind>n/2&&hit<=none+4,"traffic: one that crosses its way is let past ("+hit+" of "+n+" hit, "+blind+" without looking, "+none+" can't be helped)");
  // racers that come back into its lane from an overtaking lane, just in front of it
  hit=blind=n=0;foreach(float v in new[]{20f,28f})for(float dv=-4f;dv<=16f;dv+=4f)for(float gap=2f;gap<=14f;gap+=4f){float rv=v+dv;Func<float,Vector3> cut=t=>new Vector3(t>1f&&t<2.75f?-2f:0f,0f,rv);RmHooks.Seen s=Hs(3.5f,4.4f+gap-dv,0f,rv);n++;if(HeedRun(v,s,8f,out end,out over,out low,true,cut)<0f)hit++;if(HeedRun(v,s,8f,out end,out over,out low,false,cut)<0f)blind++;}
  Console.WriteLine("  cutting in: "+n+" ways, hit "+hit+", without looking "+blind);Require(hit<=blind/3&&hit<=2,"traffic: one that cuts in is given room ("+hit+" of "+n+", "+blind+" without looking)");}
 static void V23_HeedLeave(){float end,over,low;
  // from behind: it doesn't brake, it makes room
  HeedRun(25f,Hs(.8f,-50f,0f,45f),2.2f,out end,out over,out low);Require(low>24.5f&&over<-.2f,"traffic: it doesn't brake for one that comes from behind, it moves over ("+over.ToString("0.00")+" m, "+low.ToString("0.0")+" m/s)");
  // in the next lane, past it, away from it, over or under it: nothing changes
  foreach(RmHooks.Seen s in new[]{Hs(3.6f,-40f,0f,50f),Hs(3.6f,20f,0f,50f),Hs(-3.6f,60f,0f,-40f),Hs(9f,80f,0f,0f),Hs(60f,60f,0f,30f),Hs(0f,40f,0f,60f)}){HeedRun(25f,s,6f,out end,out over,out low);Require(low>24.9f&&Mathf.Abs(over)<.01f,"traffic: a racer that is no danger changes nothing ("+s.P.x+", "+s.P.z+")");}
  {RmHooks.Seen s=Hs(0f,60f,0f,0f);s.P.y=7f;HeedRun(25f,s,6f,out end,out over,out low);Require(low>24.9f,"traffic: nor one on the bridge above");}
  // head on: it stops and gets out of the way
  HeedRun(16f,Hs(.3f,120f,0f,-25f),2.6f,out end,out over,out low);Require(end<8f&&Mathf.Abs(over)>.2f,"traffic: one that comes at it: it brakes and moves over ("+end.ToString("0.0")+" m/s, "+over.ToString("0.0")+" m)");
  // it drives on again
  HeedRun(14f,Hs(0f,60f,0f,0f),30f,out end,out over,out low,true,t=>new Vector3(0f,0f,t>12f?30f:0f));Require(end>12f&&low<1f,"traffic: and it drives on when the way is free ("+end.ToString("0.0")+")");
  // nothing odd comes of odd numbers
  System.Random r=new System.Random(5);for(int k=0;k<200000;k++){Func<float,float> q=m=>(float)(r.NextDouble()*2-1)*m;RmHooks.Seen s=new RmHooks.Seen{P=new Vector3(q(150f),q(5f),q(150f)),V=new Vector3(q(70f),q(5f),q(70f)),F=k%5==0?Vector3.zero:RmMath.Axis(Vector3.up,q(3.2f))*Vector3.forward,Half=1f,Long=2.3f,W=q(3f)};Vector3 p=new Vector3(q(5f),0f,q(5f));RmHeedWord w=RmHeed.Look(k%7==0?new RmAhead(p,p,p,p,p):new RmAhead(p,p+new Vector3(q(20f),0f,q(20f)),p+new Vector3(q(40f),0f,q(40f)),p+new Vector3(q(60f),0f,q(60f)),p),RmMath.Axis(Vector3.up,q(3.2f))*Vector3.forward,k%11==0?0f:Mathf.Abs(q(40f)),1f,k%3==0?6f:2.2f,Mathf.Abs(q(6f)),s,k%2==0?1f:-1f);if(float.IsNaN(w.Most)||w.Most<0f||Mathf.Abs(w.Ease)>1f){Fail("traffic: odd numbers give "+w.Most+", "+w.Ease);return;}}
 }
}
