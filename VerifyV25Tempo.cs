// Offline tests of v25.1: the city's clock and the speed of its traffic while the player races (RacerModeTempo.cs).
using System;
using UnityEngine;
using CitiesStreetRacing;
public static partial class VerifyHarmony {
 static void V25_Tempo(){
  for(int s=0;s<=16;s++){Require(RmTempo.Clock(s,true,false)==Math.Min(s,1),"tempo: racer mode runs at normal speed, asked for "+s);Require(RmTempo.Clock(s,false,true)==Math.Min(s,4),"tempo: a chase in the city, no faster than its cars, asked for "+s);Require(RmTempo.Clock(s,false,false)==s,"tempo: the builder's speed is theirs, "+s);}
  const float kmh=3.6f/RmTempo.Step;float last=-1f;
  for(float m=0f;m<=40f;m+=.05f){float c=RmTempo.Cruise(m);if(c<=last||c>m+1e-4f){Require(false,"tempo: a car's speed "+m+" -> "+c);return;}if(m<=RmTempo.Slow&&c!=m)Require(false,"tempo: slow cars are left alone, "+m);last=c;}
  // the game: 8 metres a step for every 50 km/h that is allowed
  foreach(float limit in new[]{30f,40f,50f,60f,80f,100f}){float game=8f*limit/50f*kmh,now=RmTempo.Cruise(8f*limit/50f)*kmh;Console.WriteLine("  limit "+limit+": "+game.ToString("0")+" -> "+now.ToString("0")+" km/h");Require(now>limit*.9f&&now<limit*1.5f&&now<game,"tempo: traffic keeps to about "+limit+" ("+now.ToString("0")+")");}
  // the hook itself: with racer mode on and off, a siren, and the switch
  Vector3 push=Vector3.zero;bool blocked=false,was=RacerMode.On;Vehicle v=new Vehicle();Vehicle.Frame f=new Vehicle.Frame{m_rotation=new Quaternion(0f,0f,0f,1f)};
  Func<float> ask=()=>{float most=8f;RmHooks.Mind(7,ref v,ref f,ref most,ref blocked,ref push,1f);return most;};
  try{RacerMode.On=false;Require(ask()==8f,"tempo: the city's own traffic is as the game has it");RacerMode.On=true;Require(Mathf.Abs(ask()-4.4f)<.001f,"tempo: slower while the player drives");v.m_flags=Vehicle.Flags.Emergency2;Require(ask()==8f,"tempo: not with lights and siren");v.m_flags=0;RmMore.Put(Mo.Calm,false);Require(ask()==8f,"tempo: not with the switch off");
   int r=4;RmTempo.Final(ref r);Require(r==1,"tempo: the clock is held at 1");r=0;RmTempo.Final(ref r);Require(r==0,"tempo: a pause stays a pause");}
  finally{RmMore.Put(Mo.Calm,true);RacerMode.On=was;}
  Require(!blocked&&push==Vector3.zero,"tempo: nothing else is touched");
  // the hook step by step, as the game drives a car (real seconds): a racer stands in its lane, with the traffic calm and as the game has it
  VehicleInfo info=(VehicleInfo)System.Runtime.Serialization.FormatterServices.GetUninitializedObject(typeof(VehicleInfo));info.m_generatedInfo=(VehicleInfoGen)System.Runtime.Serialization.FormatterServices.GetUninitializedObject(typeof(VehicleInfoGen));info.m_generatedInfo.m_size=new Vector3(1.9f,1.5f,4.4f);
  FastList<PrefabCollection<VehicleInfo>.PrefabData> prefabs=(FastList<PrefabCollection<VehicleInfo>.PrefabData>)typeof(PrefabCollection<VehicleInfo>).GetField("m_simulationPrefabs",System.Reflection.BindingFlags.Static|System.Reflection.BindingFlags.NonPublic).GetValue(null);prefabs.EnsureCapacity(2);int size=prefabs.m_size;PrefabCollection<VehicleInfo>.PrefabData old=prefabs.m_buffer[1];prefabs.m_size=Math.Max(2,size);prefabs.m_buffer[1].m_prefab=info;
  RmHooks.Seen[] before=RmHooks.Racers,before2=RmHooks.Cities;try{foreach(int way in new[]{0,1,2}){bool calm=way==0,old_=way==2;RacerMode.On=calm; /* (2: with the measure of v23, which is still the one for the city's own races) */foreach(float limit in new[]{8f,12f,16f})foreach(float going in new[]{0f,8f,14f}){if(going>limit/RmTempo.Step*.5f)continue;float room=1e9f; /* going: the racer's own m/s */float z=0f,rz=190f,sp=calm?RmTempo.Cruise(limit):limit,top=sp;{RmHooks.Seen[] there={Hs(0f,rz,0f,going)},no={};RmHooks.Racers=old_?no:there;RmHooks.Cities=old_?there:no;}const float A=.2f,B=.4f;
     for(int k=0;k<200;k++){float most=limit;(old_?RmHooks.Cities:RmHooks.Racers)[0].P.z=rz;Vector3 at=new Vector3(0f,0f,z),pu=Vector3.zero;Vehicle c=new Vehicle();c.m_infoIndex=1;c.m_leadingVehicle=1; /* (only the first of a train moves over: that asks the running game for its clock) */c.m_targetPos0=at+new Vector3(0f,0f,4f+sp);c.m_targetPos1=at+new Vector3(0f,0f,24f+sp);c.m_targetPos2=at+new Vector3(0f,0f,54f+sp);c.m_targetPos3=at+new Vector3(0f,0f,84f+sp);bool bl=false;Vehicle.Frame g=new Vehicle.Frame{m_position=at,m_rotation=new Quaternion(0f,0f,0f,1f),m_velocity=new Vector3(0f,0f,sp)};
      RmHooks.Mind(9,ref c,ref g,ref most,ref bl,ref pu,B*.9f);sp=most<sp?Mathf.Max(most,sp-Mathf.Max(A,Mathf.Min(B,sp))):Mathf.Min(most,sp+A);sp=Mathf.Max(0f,sp+pu.z);z+=sp;rz+=going*RmTempo.Step;room=Mathf.Min(room,rz-4.4f-z);}
     Console.WriteLine("  "+(calm?"calm":old_?"as the game has it, v23's measure":"as the game has it")+", "+(top*kmh).ToString("0")+" km/h, racer "+(going*3.6f).ToString("0")+": "+room.ToString("0.0")+" m left");Require(old_||room>.3f&&(going>0f||room<12f&&sp<.1f),"tempo: from "+(top*kmh).ToString("0")+" km/h it stays behind a racer at "+(going*3.6f).ToString("0")+" ("+room.ToString("0.0")+" m)");}}}finally{RmHooks.Racers=before;RmHooks.Cities=before2;RacerMode.On=was;prefabs.m_buffer[1]=old;prefabs.m_size=size;}
 }
}
