using System;
using System.Collections.Generic;
using System.Reflection;
using ColossalFramework.UI;
using ICities;
using UnityEngine;
namespace CitiesStreetRacing {
 // Chirper posts for races and pursuits, with a clickable "Go to" line that flies the camera to the car.
 // ChirpPanel.AddMessage with a mod-side IChirperMessage: nothing is written into the save.
 sealed class StreetChirp:IChirperMessage {readonly string sender,body;internal StreetChirp(string s,string b){sender=s;body=b;}public string senderName{get{return sender;}}public string text{get{return body;}}public uint senderID{get{return 0;}}}
 sealed class StreetPost {internal string Sender,Text;internal ushort Vehicle;internal Vector3 At;}
 public static class StreetNews {
  public static volatile bool Enabled=true;
  static readonly object gate=new object();static readonly List<StreetPost> queue=new List<StreetPost>();
  internal const string Witness="Concerned Citizen",Police="City Police",Desk="Street Watch";
  // Simulation thread.
  internal static void Post(string sender,string text,ushort vehicle){if(!Enabled||!Street.Active)return;Vector3 at=vehicle!=0?VehicleManager.instance.m_vehicles.m_buffer[vehicle].GetLastFramePosition():Vector3.zero;lock(gate){if(queue.Count>=8)queue.RemoveAt(0);queue.Add(new StreetPost{Sender=sender,Text=text,Vehicle=vehicle,At=at});}}
  internal static void PostAt(string sender,string text,Vector3 at){if(!Enabled||!Street.Active)return;lock(gate){if(queue.Count>=8)queue.RemoveAt(0);queue.Add(new StreetPost{Sender=sender,Text=text,At=at});}}
  internal static string PlaceAt(Vector3 p){try{byte d=DistrictManager.instance.GetDistrict(p);if(d!=0)return "in "+DistrictManager.instance.GetDistrictName(d);}catch(Exception){}return "across town";}
  internal static bool Take(out StreetPost post){lock(gate){if(queue.Count==0){post=null;return false;}post=queue[0];queue.RemoveAt(0);return true;}}
  internal static void Clear(){lock(gate)queue.Clear();}
  // The road a car is on ("": none, or one with no name). Under a car the racing engine drives it is the road of its
  // course where the car is (v17: its own game path is not followed then, and names a road it left long ago); else the
  // road of its path.
  internal static string Road(ushort vehicle){if(vehicle==0)return "";
   try{ushort seg=RaceEngine.SegmentOf(vehicle);
    if(seg==0){ref Vehicle v=ref VehicleManager.instance.m_vehicles.m_buffer[vehicle];if(v.m_path!=0){int index=v.m_pathPositionIndex==255?0:v.m_pathPositionIndex>>1;PathUnit u=PathManager.instance.m_pathUnits.m_buffer[v.m_path];if(index<u.m_positionCount)seg=u.GetPosition(index).m_segment;}}
    if(seg!=0&&(NetManager.instance.m_segments.m_buffer[seg].m_flags&NetSegment.Flags.Created)!=0){string road=NetManager.instance.GetSegmentName(seg);if(!string.IsNullOrEmpty(road))return road;}}catch(Exception){}
   return "";}
  // "on Main Street in Downtown" from the road the car is on and its district.
  internal static string Place(ushort vehicle){
   if(vehicle==0)return "nearby";
   try{ref Vehicle v=ref VehicleManager.instance.m_vehicles.m_buffer[vehicle];string road=Road(vehicle);
    byte d=DistrictManager.instance.GetDistrict(v.GetLastFramePosition());string district=d!=0?DistrictManager.instance.GetDistrictName(d):"";
    if(!string.IsNullOrEmpty(road)&&district.Length>0)return "on "+road+" in "+district;if(!string.IsNullOrEmpty(road))return "on "+road;if(district.Length>0)return "in "+district;}catch(Exception){}
   return "downtown";
  }
 }
 public sealed class StreetNewsDesk:MonoBehaviour {
  float next;
  sealed class LinkData {internal ushort Vehicle;internal Vector3 At;}
  static readonly FieldInfo container=typeof(ChirpPanel).GetField("m_Container",BindingFlags.Instance|BindingFlags.NonPublic);
  static readonly HashSet<UILabel> hooked=new HashSet<UILabel>();
  void Update(){
   if(!Street.Active||Time.realtimeSinceStartup<next)return;StreetPost post;if(!StreetNews.Take(out post))return;
   try{ChirpPanel panel=ChirpPanel.instance;if(panel==null)return;StreetChirp chirp=new StreetChirp(post.Sender,post.Text);panel.AddMessage(chirp,true);next=Time.realtimeSinceStartup+5f;Link(panel,chirp,post);}
   catch(Exception ex){Debug.LogWarning("[StreetRacing] Chirp: "+ex.Message);}
  }
  static void Link(ChirpPanel panel,StreetChirp chirp,StreetPost post){
   if(post.Vehicle==0&&post.At==Vector3.zero)return;UIComponent list=container!=null?container.GetValue(panel) as UIComponent:null;if(list==null)return;UIPanel entry=null;
   foreach(UIComponent c in list.components)if(ReferenceEquals(c.objectUserData,chirp)){entry=c as UIPanel;break;}if(entry==null)return;
   UILabel content=entry.Find<UILabel>("Content");if(content==null)return;content.processMarkup=true;content.text=chirp.text+"\n<color #7fd3ff>» Go to the action</color>";content.tooltip="Click to go there";content.objectUserData=new LinkData{Vehicle=post.Vehicle,At=post.At};
   if(hooked.Add(content))content.eventClick+=OnClick;entry.FitChildrenVertically(10f);
  }
  static void OnClick(UIComponent component,UIMouseEventParameter p){
   if(component==null||component.parent==null||!(component.parent.objectUserData is StreetChirp))return;LinkData link=component.objectUserData as LinkData;if(link==null)return;
   CameraController cam=ToolsModifierControl.cameraController;if(cam==null)return;InstanceID id=InstanceID.Empty;id.Vehicle=link.Vehicle;
   if(link.Vehicle!=0&&(VehicleManager.instance.m_vehicles.m_buffer[link.Vehicle].m_flags&Vehicle.Flags.Spawned)!=0){cam.SetTarget(id,cam.transform.position,true);return;}
   cam.ClearTarget();cam.m_targetPosition=link.At;
  }
 }
}
