using System;
using System.Collections.Generic;
using CitiesRaceLab;
using UnityEngine;
namespace CitiesStreetRacing {
 // v28 racer mode: races on closed tracks - every dirt track of the city, the Race Day stadiums between their events, and a pop-up track on
 // open ground somewhere near - and rally stages with a co-driver's notes. Built on RacerModeDirtRules.cs.
 public sealed partial class RmCity {
  internal readonly List<RmRoad> Laid=new List<RmRoad>(); // tracks that lie on the ground: felt like a road
  void LaidNear(Vector3 at,List<RmRoad> into){for(int i=0;i<Laid.Count;i++){RmRoad r=Laid[i];if(at.x>r.Lo.x-24f&&at.x<r.Hi.x+24f&&at.z>r.Lo.y-24f&&at.z<r.Hi.y+24f)into.Add(r);}for(int i=0;i<Humps.Count;i++){RmRoad r=Humps[i];if(at.x>r.Lo.x-24f&&at.x<r.Hi.x+24f&&at.z>r.Lo.y-24f&&at.z<r.Hi.y+24f)into.Add(r);}}
 }
 public sealed partial class RacerMode {
  readonly List<RmLoop> loops=new List<RmLoop>();readonly Dictionary<RmLoop,GameObject> loopShow=new Dictionary<RmLoop,GameObject>();List<RmNote> paceNotes=new List<RmNote>();RmLine paceOf;int dirtErrors;float ownAt,wrongFor;
  void DirtBad(string where,Exception ex){if(++dirtErrors<6)Debug.LogError("[RaceLab] Racer mode, closed tracks, "+where+": "+ex);}
  bool DirtOn{get{return RmMore.On(Mo.Dirt)&&dirtErrors<6;}}
  static float DirtLand(float x,float z){return TerrainManager.instance.SampleDetailHeightSmooth(new Vector3(x,0f,z));}

  // ---- which there are ----
  // A pop-up track somewhere near (one look a call: null most of the time).
  RmEvent PopTrack(){for(int i=0;i<4;i++){float a=(float)rnd.NextDouble()*Mathf.PI*2f,d=350f+2200f*(float)rnd.NextDouble();Vector3 at=me.C.P+new Vector3(Mathf.Sin(a)*d,0f,Mathf.Cos(a)*d);if(GameAreaManager.instance.PointOutOfArea(at,90f)||TerrainManager.instance.WaterLevel(new Vector2(at.x,at.z))>DirtLand(at.x,at.z)-.2f)continue;
    TrackDays.Site s=new TrackDays.Site(at,130f);if(!s.Free(at.x,at.z))continue;for(int t=0;t<4;t++){DirtLoop l=DirtPlan.Lay(at,DirtLand,s.Free,rnd);if(l==null)continue;int surface=1+rnd.Next(2);string where=StreetNews.PlaceAt(at);RmLoop o=RmLoop.From(l.Course((surface==1?"Dirt track ":"Rallycross ")+where,surface,1,DirtLand),surface,true,null);if(o!=null)return o.Event(RmLoop.Laps(o.Length));}return null;}return null;}
  // The player's dirt tracks and the stadiums, nearest first: each is a race in the list.
  void DirtEvents(){List<RmEvent> l=new List<RmEvent>();foreach(DirtTrack t in LabRaces.Tracks.ToArray()){RmLoop o=RmLoop.From(TrackDays.CourseOf(t,1),t.Surface,true,t);if(o!=null)l.Add(o.Event(RmLoop.Laps(o.Length)));}
   foreach(VenueView v in CitiesStreetRacing.RaceWay.Venues()){if(!v.Valid||v.Busy)continue;string why;int surface=rnd.Next(3);RaceCourse k=TrackDays.Stadium(v.Building,surface,1,out why);RmLoop o=RmLoop.From(k,surface,false,v.Building);if(o==null)continue;RmEvent e=o.Event(Mathf.Clamp(RmLoop.Laps(o.Length),2,5));e.Name=(surface==0?"Track day at ":surface==1?"Dirt race at ":"Rallycross at ")+v.Name;l.Add(e);}
   Vector3 p=me.C.P;l.Sort((a,b)=>(a.Start-p).sqrMagnitude.CompareTo((b.Start-p).sqrMagnitude));for(int i=0;i<l.Count&&i<4;i++)events.Add(l[i]);}
  // What the races in the list are on lies there, to be seen and to be driven on.
  void DirtLaid(){List<RmLoop> want=new List<RmLoop>();if(current!=null&&race!=null&&current.Own!=null)want.Add(current.Own);foreach(RmEvent e in events)if(e.Own!=null&&!want.Contains(e.Own))want.Add(e.Own);bool same=want.Count==loops.Count;for(int i=0;i<want.Count&&same;i++)same=loops.Contains(want[i]);if(same)return;
   loops.Clear();loops.AddRange(want);city.Laid.Clear();foreach(RmLoop o in loops){city.Laid.AddRange(o.Laid);if(!loopShow.ContainsKey(o))loopShow[o]=o.Of is DirtTrack?null:DirtShow.Build(o.Course,o.Whole,"RaceLab track");} /* (the player's own are drawn already) */
   foreach(RmLoop o in new List<RmLoop>(loopShow.Keys))if(!loops.Contains(o)){if(loopShow[o]!=null)Destroy(loopShow[o]);loopShow.Remove(o);}}
  void DirtClear(){loops.Clear();if(city!=null)city.Laid.Clear();foreach(GameObject g in loopShow.Values)if(g!=null)Destroy(g);loopShow.Clear();paceNotes.Clear();paceOf=null;}

  // ---- in the race ----
  // Rally cars first, where the class has them.
  void DirtField(List<VehicleInfo> l,List<VehicleInfo> fast,int cl,bool under){if(current==null||current.Kind!=RmKind.Rally&&(current.Kind!=RmKind.Cross||current.Own!=null&&current.Own.Surface==0))return;List<VehicleInfo> r=new List<VehicleInfo>();for(int far=0;far<3&&r.Count<4;far++)for(int i=0;i<fast.Count;i++){CarFacts f=fastFacts[i];if(f!=null&&f.Kind==CarKind.Rally&&Math.Abs(f.Class-cl)==far&&!(under&&f.Class>cl))r.Add(fast[i]);}if(r.Count==0)return;if(r.Count>=3)l.Clear();for(int k=0;k<3;k++)l.AddRange(r);}
  bool OwnSpot(Vector3 at,out Vector3 p,out float yaw){p=at;yaw=0f;return race!=null&&current!=null&&current.Own!=null&&current.Own.Near(at,out p,out yaw);}
  // Off the city's streets the way is the line itself: the wrong way is against it.
  void OwnWay(float dt){wayMap.Clear();wayMapOf=null;routeFrom=-1;bool wrong=false;if(phase==Phase.Race&&raceLine!=null&&me.C.Grounded&&me.C.Speed>5f){int h=Mathf.Clamp(meHint,0,raceLine.N-2);float lat;float s=raceLine.Find(me.C.P,ref h,60,out lat);Vector3 d;raceLine.At(s,out d);wrong=Vector3.Dot(me.C.V.normalized,d)<-.35f&&Math.Abs(lat)<20f;}wrongFor=wrong?wrongFor+dt:0f;hud.Wrong=wrongFor>1.2f;}
  void DirtFrame(){DirtLaid();if(race==null||current==null){paceOf=null;return;}
   if(current.Own!=null&&(ownAt-=Time.deltaTime)<=0f){ownAt=.5f;Vector3 p;float y;if(me.C.Grounded&&me.C.Up.y>.9f&&OwnSpot(me.C.P,out p,out y)&&(p-me.C.P).sqrMagnitude<64f){safe=p;safeYaw=y;}}
   if(raceLine!=paceOf&&(current.Kind==RmKind.Rally||current.Kind==RmKind.Cross)&&raceLine!=null){paceOf=raceLine;paceNotes=RmPace.Read(raceLine);}}
  static readonly Color[] NoteTone={new Color(1f,.2f,.25f),new Color(1f,.3f,.2f),new Color(1f,.5f,.15f),new Color(1f,.72f,.2f),new Color(.95f,.9f,.3f),new Color(.6f,.95f,.4f),new Color(.45f,.9f,.75f)};
  void DirtGui(){if(race==null||current==null||phase!=Phase.Race||menu||HudMode==2||paceNotes.Count==0||raceLine==null||paceOf!=raceLine)return;if(current.Kind!=RmKind.Rally&&current.Own==null)return;int h=Mathf.Clamp(meHint,0,raceLine.N-2);float lat,s=raceLine.Find(me.C.P,ref h,60,out lat);int i=RmPace.Next(paceNotes,s);if(i<0)return;
   float S=RmDraw.K,w=250f*S,y=me.Law.Chased?132f*S:96f*S;for(int k=0;k<3&&i+k<paceNotes.Count;k++){RmNote n=paceNotes[i+k];float d=n.S-s;if(k==0&&d>320f||k>0&&n.S-paceNotes[i+k-1].To>(k==1?120f:80f))break;float high=(k==0?50f:32f)*S,a=k==0?1f:.75f;Color c=n.Side==0?new Color(.45f,.75f,1f,a):NoteTone[Mathf.Clamp(n.Grade,0,6)];c.a=a;Rect r=new Rect((RmDraw.W-w)*.5f,y,w,high);RmDraw.Plate(r,c);
    if(k==0)RmDraw.Big(new Rect(r.x+18f*S,r.y,w,high),RmPace.Say(n),24f,c);else RmDraw.Plain(new Rect(r.x+18f*S,r.y,w,high),RmPace.Say(n),15f,c);if(k==0&&d>12f)RmDraw.Plain(new Rect(r.x,r.y,w-14f*S,high),Mathf.RoundToInt(d/10f)*10+" m",15f,new Color(1f,1f,1f,.8f),TextAnchor.MiddleRight);y+=high+5f*S;}}
  partial void OnEnter_Dirt(){dirtErrors=0;}
  partial void OnLeave_Dirt(){DirtClear();}
  partial void OnEvents_Dirt(){if(!DirtOn)return;try{DirtEvents();}catch(Exception ex){DirtBad("the list",ex);}}
  partial void OnFrame_Dirt(float dt){if(me==null||city==null||!DirtOn)return;try{DirtFrame();}catch(Exception ex){DirtBad("each frame",ex);}}
  partial void OnGui_Dirt(){if(!DirtOn)return;try{DirtGui();}catch(Exception ex){DirtBad("the notes",ex);}}
  // Lap by lap on a closed track: the time of the lap, and the best one ever driven there.
  float lapFrom;int lapDone=-1;
  partial void OnRace_Dirt(){lapFrom=0f;lapDone=0;}
  partial void OnRules_Dirt(float dt){if(race==null||current==null||current.Kind!=RmKind.Cross||phase!=Phase.Race&&phase!=Phase.Done||lapDone<0)return;try{int done=race.Who[0].Got/Math.Max(1,current.Cp.Length);if(done<=lapDone)return;lapDone=done;float t=race.Time-lapFrom;lapFrom=race.Time;if(t<5f)return;string key="lap."+Mathf.RoundToInt(current.Start.x)+"."+Mathf.RoundToInt(current.Start.z)+"."+Mathf.RoundToInt(current.Length/Math.Max(1,current.Laps))+"."+current.Own.Surface;float best=Career.Num(key)/1000f;bool record=best<=0f||t<best;if(record){Career.Set(key,Mathf.RoundToInt(t*1000f).ToString(System.Globalization.CultureInfo.InvariantCulture));SaveCareer();}
    HudSay("Lap "+TrackDays.RmText(t)+(best<=0f?"":record?", the best one yet":", the best is "+TrackDays.RmText(best)),0);if(record&&best>0f)Popup("LAP RECORD",1.6f,HudGold);}catch(Exception ex){DirtBad("a lap",ex);}}
 }
}
