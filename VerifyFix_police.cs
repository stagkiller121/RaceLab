using System;
using System.Reflection;
using CitiesStreetRacing;
using ColossalFramework;
using UnityEngine;
// v20 review, the police: how a borrowed patrol goes back to the city's own map, what is saved meanwhile, and the peace after
// a chase.
public static partial class VerifyHarmony {
 // The game's step of a held vehicle, as it runs for one handed back in another square of the vehicle map.
 static void V20_FixPoliceHandback(){Type h=typeof(RacerMode).Assembly.GetType("CitiesStreetRacing.RmHooks");BindingFlags all=BindingFlags.Static|BindingFlags.NonPublic|BindingFlags.Public;Func<string,object[],object> call=(n,a)=>h.GetMethod(n,all).Invoke(null,a);bool[] hidden=(bool[])h.GetField("Hidden",all).GetValue(null);
  VehicleInfo info=(VehicleInfo)System.Runtime.Serialization.FormatterServices.GetUninitializedObject(typeof(VehicleInfo));info.m_vehicleType=VehicleInfo.VehicleType.Car;FieldInfo poses=h.GetField("held",all);Quaternion one=new Quaternion(0,0,0,1);const ushort id=81;Vector3 from=new Vector3(10f,60f,10f),to=new Vector3(75f,60f,10f);
  object prefabs=typeof(PrefabCollection<VehicleInfo>).GetField("m_simulationPrefabs",all).GetValue(null);prefabs.GetType().GetMethod("EnsureCapacity",new[]{typeof(int)}).Invoke(prefabs,new object[]{1}); /* (room for vehicle model 0: none) */
  try{hidden[id]=true;call("Hold",new object[]{id,info,from,one});System.Collections.IDictionary d=(System.Collections.IDictionary)poses.GetValue(null);object pose=d[id];pose.GetType().GetField("Info",BindingFlags.Instance|BindingFlags.NonPublic).SetValue(pose,null); /* (a vehicle has no model here) */
   Vehicle v=new Vehicle();v.m_flags=Vehicle.Flags.Created|Vehicle.Flags.Spawned;v.m_frame0.m_position=v.m_frame1.m_position=v.m_frame2.m_position=v.m_frame3.m_position=from;
   call("Move",new object[]{id,to,one});call("Let",new object[]{id,false});object[] step={id,v,v.m_frame0};bool game=(bool)call("Held",step);Vehicle.Frame f=(Vehicle.Frame)step[2];
   Require(!game&&hidden[id]&&d.Contains(id)&&f.m_position==to&&((Vehicle)step[1]).m_frame1.m_position==from,"police: a car let go in another square of the city's map is moved there first, by a step of its own");
   v=(Vehicle)step[1];v.m_frame0=v.m_frame1=v.m_frame2=v.m_frame3=f;try{call("Held",new object[]{id,v,f});}catch(TargetInvocationException){} /* (standing it on its wheels asks Unity) */Require(!hidden[id]&&!d.Contains(id),"police: and is the game's again with the next");}
  finally{call("Reset",new object[]{true});}}

 // Saved while the mode runs: no vehicle is written down as standing still for good.
 static void V20_FixPolicePeace(){bool esc=false,called;RmWanted w=new RmWanted();w.Begin();w.Tick(.1f,20f,40f,true,1,1,out esc,out called);for(float t=0f;t<60f&&!esc;t+=.1f)w.Tick(.1f,20f,300f,false,0,0,out esc,out called);float peace=0f;
  while(esc&&!w.Chased&&peace<60f){w.Offence(5f,true,8f);bool a,c;if(w.Chased)break;w.Tick(.1f,40f,1e9f,false,0,0,out a,out c);peace+=.1f;}Require(esc&&peace>28f&&peace<32f,"police: after an escape nobody comes for "+peace.ToString("0")+" s, whatever it does short of a crash into them");}
}
