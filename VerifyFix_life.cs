using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using CitiesStreetRacing;
using UnityEngine;
// Racer mode as a whole: what is written into a city that is saved while the player drives.
public static partial class VerifyHarmony {
 static void V20_LifeSave(){Assembly mod=typeof(RacerMode).Assembly;Type h=mod.GetType("CitiesStreetRacing.RmHooks");BindingFlags all=BindingFlags.Static|BindingFlags.NonPublic|BindingFlags.Public,own=BindingFlags.Instance|BindingFlags.NonPublic;
  VehicleInfo info=(VehicleInfo)System.Runtime.Serialization.FormatterServices.GetUninitializedObject(typeof(VehicleInfo));info.m_vehicleType=VehicleInfo.VehicleType.Car;
  Func<Vector3,Vector3,bool> near=(a,b)=>(a-b).magnitude<.01f;Vector3 home=new Vector3(500f,60f,-300f);Quaternion lying=RmMath.Axis(Vector3.up,1.2f)*RmMath.Axis(Vector3.right,2.6f);
  try{ // it is thrown, and moved across town: what the city had is still known
   Vector3 way=RmMath.Axis(Vector3.up,1.2f)*Vector3.forward;h.GetMethod("Hold",all).Invoke(null,new object[]{(ushort)91,info,home,RmMath.Axis(Vector3.up,1.2f)});h.GetMethod("Move",all).Invoke(null,new object[]{(ushort)91,new Vector3(-900f,75f,40f),lying});h.GetMethod("Hold",all).Invoke(null,new object[]{(ushort)91,info,new Vector3(-900f,75f,40f),lying});
   object pose=((IDictionary)h.GetField("held",all).GetValue(null))[(ushort)91];Vector3 at=(Vector3)pose.GetType().GetField("At",own).GetValue(pose);Quaternion turn=(Quaternion)pose.GetType().GetField("Turn",own).GetValue(pose);
   Require(near(at,home)&&near(turn*Vector3.forward,way)&&near(turn*Vector3.up,Vector3.up),"saving while driving: where the city last had a held vehicle is kept");
   // the vehicle as the save writes it (its flags and its last frame)
   for(byte last=0;last<4;last++){Vehicle v=new Vehicle();v.m_lastFrame=last;v.m_flags=Vehicle.Flags.Created|Vehicle.Flags.Spawned|Vehicle.Flags.TransferToTarget|Vehicle.Flags.Stopped;Vehicle.Frame f=new Vehicle.Frame();f.m_position=new Vector3(-900f,75f,40f);f.m_rotation=lying;f.m_velocity=f.m_swayPosition=f.m_swayVelocity=Vector3.one*3f;v.m_frame0=v.m_frame1=v.m_frame2=v.m_frame3=f;
    object[] a={v,at,turn};h.GetMethod("Whole",all,null,new[]{typeof(Vehicle).MakeByRefType(),typeof(Vector3),typeof(Quaternion)},null).Invoke(null,a);v=(Vehicle)a[0];Vehicle.Frame g=v.GetLastFrameData();
    Require((v.m_flags&Vehicle.Flags.Stopped)==0&&(v.m_flags&Vehicle.Flags.TransferToTarget)!=0&&near(g.m_position,home)&&near(g.m_rotation*Vector3.forward,way)&&near(g.m_rotation*Vector3.up,Vector3.up)&&g.m_velocity==Vector3.zero&&g.m_swayPosition==Vector3.zero&&g.m_swayVelocity==Vector3.zero&&near(v.m_frame0.m_position,home)&&near(v.m_frame3.m_position,home),"saving while driving: it goes into the save on its wheels, in its place and free to drive");}
   // one taken while it lies on its roof still gets a direction
   Quaternion up=(Quaternion)h.GetMethod("Flat",all).Invoke(null,new object[]{RmMath.Axis(Vector3.right,Mathf.PI*.5f)});Require(near(up*Vector3.up,Vector3.up)&&RmMath.Ok((up*Vector3.forward).x),"saving while driving: never a turn that is no number");}
  finally{h.GetMethod("Reset",all).Invoke(null,new object[]{true});}
  // (the city is saved by the simulation's thread)
  List<string> bad=EngineCalls(mod,h.GetMethod("BeforeSave",all));Require(bad.Count==0,"saving while driving: asks Unity for nothing"+(bad.Count>0?": "+string.Join("; ",bad.ToArray()):""));
  Require(Calls(mod.GetType("CitiesStreetRacing.SprintSave").GetMethod("OnSaveData"),"BeforeSave"),"saving while driving: the save asks for it");}
 // The blur the game switches on again after a tunnel is taken off every frame, and a window of the game's own is let show itself.
 static void V20_LifeFrame(){MethodInfo f=typeof(RacerMode).GetMethod("Frame",BindingFlags.Instance|BindingFlags.NonPublic);Require(Calls(f,"DisableFocusEffects")&&Calls(f,"Show"),"racer mode: no blur after a tunnel, and the game's own windows can be answered");
  // (what that rests on: the game turns its picture effects on again whenever an info view ends, and a tunnel is one here)
  Require(Calls(typeof(InfoManager).GetMethod("SetActualMode",BindingFlags.Instance|BindingFlags.NonPublic),"SetViewMode")&&Calls(typeof(CameraController).GetMethod("SetViewMode"),"set_enabled"),"racer mode: the game still does it that way");}
 static bool Calls(MethodBase m,string name){foreach(HarmonyLib.CodeInstruction i in HarmonyLib.PatchProcessor.GetOriginalInstructions(m)){MethodBase to=i.operand as MethodBase;if(to!=null&&to.Name==name)return true;}return false;}
}
