using System;
using System.Collections.Generic;
using UnityEngine;
namespace CitiesStreetRacing {
 // v29: the ways off the race's streets, in the city: the other streets there are, whether an alley is still free, and the ways the player shows them.
 public sealed partial class RacerMode {
  internal static bool AlleysOn=true; // RaceLabRacer.cfg: alleys
  void WaysBegin(RmLine l){if(!AlleysOn||cuts==null)return;cuts.Behind=true;
   try{if(raceStreets!=null&&raceLegs!=null&&graph!=null&&l==raceLine&&current!=null&&current.Own==null)foreach(RmStreets.Way w in RmStreets.Find(graph,raceStreets,raceLegs,Mathf.Clamp((int)(l.Length/450f),2,9),rnd))cuts.Street(RmStreets.Line(l,w,city.Road,RmHooks.Side,RoadBed));}catch(Exception ex){Debug.LogWarning("[RaceLab] Racer mode, other streets: "+ex.Message);}
   foreach(Vector3[] w in RmKnown.Read(Career.Get("ways."+CityKey())))cuts.Learn(w);JumpsBegin(l);}
  // An alley: nothing parked in it, nobody walking in it that he could see.
  bool AlleyOpen(Cut c){ShortcutLand now=new ShortcutLand(true,true);float y;int n=c.P.Length;for(int i=2;i<n-2;i++){if(now.At(c.P[i].x,c.P[i].z,out y)==2)return false;Vector3 d=c.P[i+1]-c.P[i-1];d.y=0f;d.Normalize();if(now.At(c.P[i].x+d.z,c.P[i].z-d.x,out y)==2||now.At(c.P[i].x-d.z,c.P[i].z+d.x,out y)==2)return false;}
   for(int k=0;k<blocks.Count;k++){RmDriver.Block b=blocks[k];if(b.V.x*b.V.x+b.V.z*b.V.z>4f)continue;for(int i=2;i<n-2;i++){float x=b.P.x-c.P[i].x,z=b.P.z-c.P[i].z;if(x*x+z*z<(b.Half+1.3f)*(b.Half+1.3f)&&Math.Abs(b.P.y-c.P[i].y)<3f)return false;}}
   return !Walkers(c);}
  bool Walkers(Cut c){try{CitizenManager m=CitizenManager.instance;int near=0;for(int i=3;i<c.P.Length-3;i+=2){int x=Mathf.Clamp((int)(c.P[i].x/8f+1080f),0,2159),z=Mathf.Clamp((int)(c.P[i].z/8f+1080f),0,2159);ushort id=m.m_citizenGrid[z*2160+x];int guard=0;while(id!=0&&guard++<200){ref CitizenInstance w=ref m.m_instances.m_buffer[id];id=w.m_nextGridInstance;if((w.m_flags&(CitizenInstance.Flags.Created|CitizenInstance.Flags.Character))!=(CitizenInstance.Flags.Created|CitizenInstance.Flags.Character))continue;Vector3 d=w.GetLastFramePosition()-c.P[i];if(d.x*d.x+d.z*d.z<9f&&++near>2)return true;}}}catch(Exception){}return false;} /* (one or two get out of the way) */

  // ---- where the player leaves the race's streets and comes back sooner ----
  readonly List<Vector3> trail=new List<Vector3>();float trailFrom,trailAt;bool trailOn;
  void TrailDrop(){trail.Clear();trailOn=false;}
  void TrailStep(float dt){if(!AlleysOn||phase!=Phase.Race||me==null||raceLine==null||cuts==null)return;RmCar c=me.C;int h=meHint;float lat,s=raceLine.Find(c.P,ref h,40,out lat);bool on=lat>raceLine.Get(raceLine.Lo,s)-1.6f&&lat<raceLine.Get(raceLine.Hi,s)+1.6f&&Math.Abs(raceLine.C[raceLine.Piece(s)].y-c.P.y)<3f;
   if(on){if(trailOn&&trail.Count>=4&&s>trailFrom+14f){trail.Add(c.P);TrailEnd(s);}trail.Clear();trail.Add(c.P);trailOn=false;trailFrom=s;trailAt=clock;return;}
   if(!c.Grounded&&trail.Count==0||trail.Count==0)return;trailOn=true;if((c.P-trail[trail.Count-1]).sqrMagnitude>9f){trail.Add(c.P);if(trail.Count>260||clock-trailAt>40f)TrailDrop();}}
  void TrailEnd(float s){float road=0f;int a=raceLine.Piece(trailFrom),b=raceLine.Piece(s);if(b-a<3)return;float top=Mathf.Max(20f,me.C.S.Top*.8f),grip=me.C.S.Grip*.9f;for(int i=a;i<b;i++)road+=(raceLine.S[i+1]-raceLine.S[i])/Math.Min(top,Mathf.Sqrt(grip/Math.Max(1e-4f,Math.Abs(raceLine.K[i]))));if(clock-trailAt>road+.5f)return; /* (slower than the road at its best) */
   Vector3[] w=RmKnown.Thin(trail);string key="ways."+CityKey();List<Vector3[]> l=RmKnown.Read(Career.Get(key));if(RmKnown.Has(l,w))return;if(l.Count>=RmKnown.Most)l.RemoveAt(0);l.Add(w);Career.Set(key,RmKnown.Write(l));cuts.Learn(w);Popup("THEY SAW YOUR WAY THROUGH",1.8f,CutHue);}
 }
}
