// Offline tests from the review of v20's people (RacerModePeople.cs): the hooks run for real in the game's own Mono, and a
// rider's bicycle comes along. See VerifyStreet.cs.
using System;
using System.Reflection;
using HarmonyLib;
using UnityEngine;
using CitiesStreetRacing;
public static partial class VerifyHarmony {
 static object Bare(Type t){return System.Runtime.Serialization.FormatterServices.GetUninitializedObject(t);}
 // The game's own methods with our prefixes on them, called (a method of a struct among them): a held person is neither drawn
 // nor moved, everybody else gets the game's own code, nothing of them is changed, and it costs next to nothing.
 static void V20_FolkHooks(){Harmony h=new Harmony("verify.people");FieldInfo now=typeof(RmCity).GetField("Now",BindingFlags.Static|BindingFlags.NonPublic);object was=now.GetValue(null);CitizenAI ai=(CitizenAI)Bare(typeof(CitizenAI));CitizenInstance[] all=new CitizenInstance[40];
  Func<int,bool> drawn=k=>{try{all[k].RenderInstance(null,(ushort)k);return false;}catch(Exception){return true;}},moved=k=>{try{ai.SimulationStep((ushort)k,ref all[k],Vector3.zero);return false;}catch(Exception){return true;}}; // (the game's own code asks Unity for the time here: offline that throws, so it is seen to run)
  try{RmPeople.Install(h);RmPeople.Drawing(h);Require(RmPeople.Works,"people: the hooks go on");
   for(int k=1;k<40;k++){all[k].m_flags=CitizenInstance.Flags.Created|CitizenInstance.Flags.Character;all[k].m_citizen=(uint)(k*3);all[k].m_infoIndex=65535;all[k].m_frame0.m_position=new Vector3(k,2f,3f);all[k].m_waitCounter=77;all[k].m_performerIndex=5;all[k].m_racerIndex=9;}
   RmPeople.Down d=RmPeople.Hold(7,21u,65535);bool m7=moved(7),m8=moved(8);Require(d!=null&&!m7&&m8,"people: the game doesn't move somebody who is held ("+m7+"), and does move the next ("+m8+")");
   RmPeople.PersonGone(7);Require(d.Gone&&moved(7),"people: let go, the game moves them again");
   bool same=true;for(int k=1;k<40;k++)same&=all[k].m_citizen==k*3&&all[k].m_infoIndex==65535&&all[k].m_frame0.m_position==new Vector3(k,2f,3f)&&all[k].m_waitCounter==77&&all[k].m_performerIndex==5&&all[k].m_racerIndex==9;Require(same,"people: nothing about them is changed by the hooks");
   for(int k=1;k<40;k++)all[k].m_flags=CitizenInstance.Flags.Created;bool said=false;for(int i=0;i<2000;i++)said|=all[1+i%39].RenderInstance(null,(ushort)(1+i%39));Require(!said,"people: the game's own answer about whom it draws comes through");
   System.Diagnostics.Stopwatch w=System.Diagnostics.Stopwatch.StartNew();const int N=400000;for(int i=0;i<N;i++)ai.SimulationStep((ushort)(1+i%39),ref all[1+i%39],Vector3.zero);double off=w.Elapsed.TotalMilliseconds*1e6/N;d=RmPeople.Hold(3,9u,65535);w.Reset();w.Start();for(int i=0;i<N;i++){int k=4+i%36;ai.SimulationStep((ushort)k,ref all[k],Vector3.zero);}double on=w.Elapsed.TotalMilliseconds*1e6/N;RmPeople.PersonGone(3);
   Require(off<1500&&on<1500,"people: the hook takes "+off.ToString("0")+" ns a person, "+on.ToString("0")+" with somebody held: "+(on*4096/1e6).ToString("0.00")+" ms a simulation frame in the fullest city");
   // drawing: hidden only while the mode is on
   now.SetValue(null,Bare(typeof(RmCity)));RmPeople.Hidden[5]=true;bool r=true;Require(!RmPeople.Person(5,ref r)&&!r&&RmPeople.Person(6,ref r),"people: who is hidden");all[5].m_flags=all[6].m_flags=CitizenInstance.Flags.Created|CitizenInstance.Flags.Character;all[5].m_infoIndex=all[6].m_infoIndex=0;bool d5=drawn(5);Require(!d5,"people: the game doesn't draw somebody who is hidden");
   now.SetValue(null,null);r=true;Require(RmPeople.Person(5,ref r)&&r,"people: the mode left, the game draws everybody");
   // a feature that gave up after errors: nobody is hit, so nobody may stay in the way
   FieldInfo gave=typeof(RacerMode).GetField("folkOff",BindingFlags.Static|BindingFlags.NonPublic);bool live=RmPeople.Live;gave.SetValue(null,true);bool dead=!RmPeople.Live;gave.SetValue(null,false);Require(live&&dead&&RmPeople.Live,"people: once it has given up, everybody jumps clear");}
  finally{RmPeople.Hidden[5]=false;now.SetValue(null,was);RmPeople.PersonGone(7);RmPeople.PersonGone(3);h.UnpatchAll("verify.people");}}
 // Whoever is put down where they came to lie no longer sits on their bench, and a rider's bicycle is where they are.
 static void V20_FolkBike(){CitizenManager cm=(CitizenManager)Bare(typeof(CitizenManager));cm.m_citizenGrid=new ushort[2160*2160];cm.m_instances=new Array16<CitizenInstance>(65536u);VehicleManager vm=(VehicleManager)Bare(typeof(VehicleManager));vm.m_vehicleGrid=new ushort[540*540];vm.m_vehicles=new Array16<Vehicle>(16384u);
  ref CitizenInstance c=ref cm.m_instances.m_buffer[12];c.m_flags=CitizenInstance.Flags.Created|CitizenInstance.Flags.Character|CitizenInstance.Flags.AtTarget|CitizenInstance.Flags.SittingDown|CitizenInstance.Flags.RequireSlowStart;c.m_citizen=36u;c.m_infoIndex=4;cm.AddToGrid(12,ref c);RmPeople.Down d=RmPeople.Hold(12,36u,4);RmPeople.Stand(cm,d,new Vector3(9f,1f,20f),0f);
  Require(d.Gone&&(c.m_flags&(CitizenInstance.Flags.AtTarget|CitizenInstance.Flags.RequireSlowStart))==0&&(c.m_flags&CitizenInstance.Flags.SittingDown)!=0,"people: up again they walk back to their bench, they don't sit in the street");
  bool[] bikes=(bool[])typeof(RmPeople).GetField("bikes",BindingFlags.Static|BindingFlags.NonPublic).GetValue(null);ref Vehicle v=ref vm.m_vehicles.m_buffer[31];v.m_flags=Vehicle.Flags.Created|Vehicle.Flags.Spawned;v.m_lastFrame=2;ref Vehicle o=ref vm.m_vehicles.m_buffer[32];o.m_flags=v.m_flags;vm.AddToGrid(31,ref v,false);vm.AddToGrid(32,ref o,false);Vector3 at=new Vector3(70f,3f,-45f);
  try{RmPeople.Bring(vm,31,at,Quaternion.identity);Require(v.m_frame2.m_position==Vector3.zero,"people: a vehicle that is not one of the hidden bicycles is left alone");bikes[31]=true;RmPeople.Bring(vm,31,at,new Quaternion(0f,1f,0f,0f));
   int cell=(int)(at.z/32f+270f)*540+(int)(at.x/32f+270f);Require(v.m_frame0.m_position==at&&v.m_frame3.m_position==at&&v.m_frame2.m_rotation.y==1f&&vm.m_vehicleGrid[cell]==31&&v.m_nextGridVehicle==0&&vm.m_vehicleGrid[270*540+270]==32&&o.m_nextGridVehicle==0,"people: a rider's bicycle is put down with them, in the right list of the city's");}
  finally{bikes[31]=false;RmPeople.PersonGone(12);}}
}
