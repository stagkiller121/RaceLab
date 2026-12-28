using System;
using System.Collections;
using System.Reflection;
using CitiesStreetRacing;
using ColossalFramework;
using UnityEngine;
// v20, after the merge of the review's fixes: a wreck whose vehicle the city has taken away, and the game's own vehicle map
// after a save while the player drives.
public static partial class VerifyHarmony {
 // A wreck lying still grows older and is cleared away. If the city took its vehicle meanwhile, that number may be another
 // car's by then, and must be let go of at once.
 static void V20_CityWreck(){Assembly mod=typeof(RacerMode).Assembly;Type h=mod.GetType("CitiesStreetRacing.RmHooks"),t=mod.GetType("CitiesStreetRacing.RmThrown");BindingFlags all=BindingFlags.Static|BindingFlags.NonPublic|BindingFlags.Public,own=BindingFlags.Instance|BindingFlags.NonPublic|BindingFlags.Public;Func<string,object[],object> call=(n,a)=>h.GetMethod(n,all).Invoke(null,a);
  VehicleInfo info=(VehicleInfo)Bare(typeof(VehicleInfo));info.m_vehicleType=VehicleInfo.VehicleType.Car;typeof(UnityEngine.Object).GetField("m_CachedPtr",BindingFlags.Instance|BindingFlags.NonPublic).SetValue(info,new IntPtr(1)); /* (or Unity calls it null) */const ushort id=77;Quaternion one=new Quaternion(0,0,0,1);Vector3 p=new Vector3(12f,60f,9f);
  try{call("Hold",new object[]{id,info,p,one});object city=Activator.CreateInstance(typeof(RmCity),own,null,null,null),w=Activator.CreateInstance(t,true);Action<string,object> set=(n,v)=>t.GetField(n,own).SetValue(w,v);Func<string,object> get=n=>t.GetField(n,own).GetValue(w);RmBody b=new RmBody{P=p,Rest=true};set("B",b);set("Id",id);set("Held",true);set("Info",info);
   ((IList)typeof(RmCity).GetField("Thrown",own).GetValue(city)).Add(w);MethodInfo fly=typeof(RmCity).GetMethod("Flying",own);fly.Invoke(city,new object[]{.1f});Require((bool)get("Held")&&(ushort)get("Id")==id&&b.Age>.05f,"wrecks: one lying still gets older and keeps its vehicle");
   call("Released",new object[]{id});fly.Invoke(city,new object[]{.1f});call("Hold",new object[]{id,info,p,one}); /* (the same number, another car in our hands) */b.Age=30f;fly.Invoke(city,new object[]{.1f});
   Require(((IList)typeof(RmCity).GetField("Thrown",own).GetValue(city)).Count==0&&(bool)call("Move",new object[]{id,p,one}),"wrecks: cleared away, it leaves the car that has its old number since alone");}
  finally{call("Reset",new object[]{true});}}
 // Held vehicles are written into a save in their old place; every one of them is in exactly one list of the city's map after it.
 static void V20_CitySaveMap(){Assembly mod=typeof(RacerMode).Assembly;Type h=mod.GetType("CitiesStreetRacing.RmHooks");BindingFlags all=BindingFlags.Static|BindingFlags.NonPublic|BindingFlags.Public;Func<string,object[],object> call=(n,a)=>h.GetMethod(n,all).Invoke(null,a);
  VehicleManager vm=(VehicleManager)Bare(typeof(VehicleManager));typeof(UnityEngine.Object).GetField("m_CachedPtr",BindingFlags.Instance|BindingFlags.NonPublic).SetValue(vm,new IntPtr(1));vm.m_vehicleGrid=new ushort[540*540];vm.m_vehicleGrid2=new ushort[54*54];vm.m_vehicles=new Array16<Vehicle>(16384u);
  FieldInfo one=typeof(Singleton<VehicleManager>).GetField("sInstance",all);object was=one.GetValue(null);VehicleInfo info=(VehicleInfo)Bare(typeof(VehicleInfo));info.m_vehicleType=VehicleInfo.VehicleType.Car;
  FastList<PrefabCollection<VehicleInfo>.PrefabData> prefabs=(FastList<PrefabCollection<VehicleInfo>.PrefabData>)typeof(PrefabCollection<VehicleInfo>).GetField("m_simulationPrefabs",all).GetValue(null);prefabs.EnsureCapacity(1);PrefabCollection<VehicleInfo>.PrefabData old=prefabs.m_buffer[0],mine=old;mine.m_prefab=info;
  Quaternion q=new Quaternion(0,0,0,1);Func<Vector3,int> cell=p=>(int)(p.z/32f+270f)*540+(int)(p.x/32f+270f);Func<int,Vector3> home=k=>new Vector3(k<4?10f:-500f,60f,10f);
  try{one.SetValue(null,vm);prefabs.m_buffer[0]=mine;
   for(int k=1;k<8;k++){ref Vehicle v=ref vm.m_vehicles.m_buffer[k];v.m_flags=Vehicle.Flags.Created|Vehicle.Flags.Spawned;v.m_lastFrame=(byte)(k&3);v.m_frame0.m_position=v.m_frame1.m_position=v.m_frame2.m_position=v.m_frame3.m_position=home(k);vm.AddToGrid((ushort)k,ref v,false);}
   for(int k=2;k<7;k++)call("Hold",new object[]{(ushort)k,info,home(k),q});
   // 2: taken, not stepped yet. 3, 5: stepped across town (as VehicleAI does it: only the last frame). 4: let go, not yet back. 6: gone from the map.
   foreach(int k in new[]{3,4,5}){Vector3 to=new Vector3(1500f+k*40f,62f,-900f);call("Move",new object[]{(ushort)k,to,q});if(k==4){call("Let",new object[]{(ushort)k,true});continue;}ref Vehicle v=ref vm.m_vehicles.m_buffer[k];vm.RemoveFromGrid((ushort)k,ref v,false);v.m_lastFrame=(byte)((v.m_lastFrame+1)&3);if(v.m_lastFrame==0)v.m_frame0.m_position=to;else if(v.m_lastFrame==1)v.m_frame1.m_position=to;else if(v.m_lastFrame==2)v.m_frame2.m_position=to;else v.m_frame3.m_position=to;v.m_flags|=Vehicle.Flags.Stopped;vm.AddToGrid((ushort)k,ref v,false);}
   {ref Vehicle v=ref vm.m_vehicles.m_buffer[6];vm.RemoveFromGrid(6,ref v,false);v.m_flags&=~Vehicle.Flags.Spawned;}
   call("BeforeSave",null);int[] seen=new int[8];bool right=true,free=true;for(int c=0;c<vm.m_vehicleGrid.Length;c++){int guard=0;for(ushort k=vm.m_vehicleGrid[c];k!=0&&guard++<50;k=vm.m_vehicles.m_buffer[k].m_nextGridVehicle){seen[k]++;right&=cell(vm.m_vehicles.m_buffer[k].GetLastFramePosition())==c&&cell(home(k))==c;}}
   for(int k=1;k<8;k++){right&=seen[k]==(k==6?0:1);free&=(vm.m_vehicles.m_buffer[k].m_flags&Vehicle.Flags.Stopped)==0;}Require(right&&free,"saving while driving: every vehicle once in the city's map, in its own square, free to drive");}
  finally{call("Reset",new object[]{true});prefabs.m_buffer[0]=old;one.SetValue(null,was);}}
}
