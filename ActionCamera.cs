using UnityEngine;
namespace CitiesStreetRacing {
 // Simulation publishes immutable requests; only the Unity thread touches the camera.
 // A forced shot ("Start nearby race" in the panel) goes through even with the action camera turned off.
 public static class ActionCamera {
  public static volatile bool Enabled=true;
  public static volatile string Status="Action camera waiting for a race.";
  sealed class Shot {internal ushort Vehicle,Prefab;internal string Reason;internal int Priority;internal bool Force;}
  static readonly object gate=new object();static Shot pending;static InstanceID following;static bool followingForced;static volatile bool release;
  public static void Request(ushort vehicle,string reason,int priority){Request(vehicle,reason,priority,false);}
  public static void Request(ushort vehicle,string reason,int priority,bool force) {
   if((!Enabled&&!force)||!Street.Active||vehicle==0)return;
   Vehicle v=VehicleManager.instance.m_vehicles.m_buffer[vehicle];
   if(v.Info==null||(v.m_flags&Vehicle.Flags.Spawned)==0)return;
   lock(gate){if(pending==null||force||!pending.Force&&priority>=pending.Priority)pending=new Shot{Vehicle=vehicle,Prefab=v.m_infoIndex,Reason=reason,Priority=priority,Force=force};}
  }
  public static ushort Following{get{return following.Vehicle;}} // Unity thread
  public static void Clear(){release=true;lock(gate)pending=null;Status="Action camera waiting for a race.";}
  public static void Tick() {
   Shot shot;lock(gate){shot=pending;pending=null;}
   // Let go of the followed car when asked, or when the action camera was turned off (a forced follow stays).
   if(release||!Enabled&&!followingForced&&!following.IsEmpty){release=false;CameraController old=Object.FindObjectOfType<CameraController>();if(old!=null&&!following.IsEmpty&&old.HasTarget(following))old.SetTarget(InstanceID.Empty,old.m_targetPosition,false);following=InstanceID.Empty;followingForced=false;if(shot==null||!shot.Force)return;}
   if(!Street.Active||shot==null||!Enabled&&!shot.Force)return;
   CameraController camera=Object.FindObjectOfType<CameraController>();if(camera==null)return;
   Vehicle v=VehicleManager.instance.m_vehicles.m_buffer[shot.Vehicle];
   if(v.Info==null||v.m_infoIndex!=shot.Prefab||(v.m_flags&(Vehicle.Flags.Created|Vehicle.Flags.Spawned))!=(Vehicle.Flags.Created|Vehicle.Flags.Spawned))return;
   InstanceID target=InstanceID.Empty;target.Vehicle=shot.Vehicle;
   camera.SetTarget(target,v.GetLastFramePosition(),true);
   if(!camera.HasTarget(target))return;
   following=target;followingForced=shot.Force;camera.m_currentPosition=camera.m_targetPosition;
   camera.m_currentSize=camera.m_targetSize;
   camera.m_currentAngle=camera.m_targetAngle;
   camera.m_currentHeight=camera.m_targetHeight;
   Status=shot.Reason+" — following car "+shot.Vehicle;
  }
 }
}
