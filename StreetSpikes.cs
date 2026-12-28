using System;
using System.Collections.Generic;
using UnityEngine;
namespace CitiesStreetRacing {
 // Spike strips laid across the road on the suspect's route (simulation thread) and drawn on the Unity thread.
 sealed class SpikeStrip {internal Chase Owner;internal int Id;internal Vector3 Position,Right;internal float HalfWidth,Until;internal bool Used;}
 public struct SpikeView {public int Id;public Vector3 Position,Right;public float HalfWidth;public bool Used;}
 static class StreetSpikes {
  static readonly List<SpikeStrip> strips=new List<SpikeStrip>();static int nextId=1;
  public static volatile SpikeView[] Published=new SpikeView[0];public static volatile int Laid,Hits;
  internal static void Lay(Chase c,Vector3 position,Vector3 along,float halfWidth,float clock){
   Vector3 right=Vector3.Cross(Vector3.up,along);right.y=0;if(right.sqrMagnitude<.01f)return;right.Normalize();
   strips.Add(new SpikeStrip{Owner=c,Id=nextId++,Position=position,Right=right,HalfWidth=Mathf.Clamp(halfWidth,3f,14f),Until=clock+90});Laid++;
  }
  // The suspect's move a->b crossed one of its chase's unused strips.
  internal static bool Crossed(Chase c,Vector3 a,Vector3 b){
   if(a==Vector3.zero||RaceEngine.Drives(c.Suspect))return false; // the racing engine flattens its racers' tyres itself (CrossedAny)
   foreach(SpikeStrip s in strips){if(s.Owner!=c||s.Used||Math.Abs(s.Position.y-b.y)>3)continue;
    if(PursuitRules.Crosses(a,b,s.Position-s.Right*s.HalfWidth,s.Position+s.Right*s.HalfWidth)){s.Used=true;s.Until=Math.Min(s.Until,PursuitsClock()+20);Hits++;return true;}}
   return false;
  }
  // An engine racer's move a->b over any unused strip: the strip is spent.
  internal static bool CrossedAny(Vector3 a,Vector3 b){if(strips.Count==0||a==Vector3.zero)return false;
   foreach(SpikeStrip s in strips){if(s.Used||Math.Abs(s.Position.y-b.y)>3)continue;
    if(PursuitRules.Crosses(a,b,s.Position-s.Right*s.HalfWidth,s.Position+s.Right*s.HalfWidth)){s.Used=true;s.Until=Math.Min(s.Until,PursuitsClock()+20);Hits++;Pursuits.SpikeHits++;return true;}}
   return false;}
  internal static bool HasActive(Chase c){foreach(SpikeStrip s in strips)if(s.Owner==c&&!s.Used)return true;return false;}
  static float PursuitsClock(){return Pursuits.Clock;}
  internal static void Publish(Few<Chase> live,float clock){
   strips.RemoveAll(delegate(SpikeStrip s){return s.Until<clock||!live.Contains(s.Owner);});
   SpikeView[] views=new SpikeView[strips.Count];for(int i=0;i<strips.Count;i++){SpikeStrip s=strips[i];views[i]=new SpikeView{Id=s.Id,Position=s.Position,Right=s.Right,HalfWidth=s.HalfWidth,Used=s.Used};}Published=views;
  }
  internal static void Clear(){strips.Clear();Published=new SpikeView[0];}
 }
 // Unity thread: a black strip with rows of steel spikes and orange end tabs; a used strip lies twisted.
 public sealed class SpikeVisuals:MonoBehaviour {
  readonly Dictionary<int,GameObject> made=new Dictionary<int,GameObject>();readonly Dictionary<int,bool> usedState=new Dictionary<int,bool>();
  readonly HashSet<int> keep=new HashSet<int>();readonly List<int> gone=new List<int>();Material dark,steel,tab;
  void Start(){Shader s=Shader.Find("Diffuse");if(s==null)s=Shader.Find("Standard");dark=new Material(s){color=new Color(.07f,.07f,.07f)};steel=new Material(s){color=new Color(.78f,.8f,.82f)};tab=new Material(s){color=new Color(1f,.42f,.05f)};}
  void Update(){
   if(dark==null)return;keep.Clear();
   foreach(SpikeView v in StreetSpikes.Published){keep.Add(v.Id);GameObject g;bool used;if(made.TryGetValue(v.Id,out g)&&usedState.TryGetValue(v.Id,out used)&&used==v.Used)continue;if(g!=null)Destroy(g);made[v.Id]=Build(v);usedState[v.Id]=v.Used;}
   gone.Clear();foreach(int id in made.Keys)if(!keep.Contains(id))gone.Add(id);foreach(int id in gone){Destroy(made[id]);made.Remove(id);usedState.Remove(id);}
  }
  GameObject Build(SpikeView v){
   GameObject root=new GameObject("Street Racing spike strip "+v.Id);root.transform.position=v.Position+Vector3.up*.03f;root.transform.rotation=Quaternion.LookRotation(Vector3.Cross(v.Right,Vector3.up),Vector3.up);
   float length=v.HalfWidth*2;Piece(root,new Vector3(0,0,0),new Vector3(length,.05f,.32f),dark,v.Used?7f:0f);
   int spikes=Mathf.Clamp((int)(length/.45f),6,60);
   for(int i=0;i<spikes;i++){float x=-v.HalfWidth+(i+.5f)*length/spikes;for(int row=-1;row<=1;row+=2)Piece(root,new Vector3(x,.07f,row*.08f),new Vector3(.04f,v.Used?.03f:.1f,.04f),steel,v.Used?25f*row:0f);}
   Piece(root,new Vector3(-v.HalfWidth-.15f,.02f,0),new Vector3(.3f,.08f,.4f),tab,0);Piece(root,new Vector3(v.HalfWidth+.15f,.02f,0),new Vector3(.3f,.08f,.4f),tab,0);
   return root;
  }
  static void Piece(GameObject root,Vector3 local,Vector3 size,Material m,float tilt){GameObject p=GameObject.CreatePrimitive(PrimitiveType.Cube);Collider c=p.GetComponent<Collider>();if(c!=null)Destroy(c);p.transform.SetParent(root.transform,false);p.transform.localPosition=local;p.transform.localRotation=Quaternion.Euler(tilt,0,tilt*.3f);p.transform.localScale=size;MeshRenderer r=p.GetComponent<MeshRenderer>();r.sharedMaterial=m;r.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;r.receiveShadows=false;}
  void OnDestroy(){foreach(GameObject g in made.Values)if(g!=null)Destroy(g);made.Clear();usedState.Clear();}
 }
}
