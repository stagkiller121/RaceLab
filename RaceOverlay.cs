using System;
using System.Collections.Generic;
using ColossalFramework.Math;
using UnityEngine;
namespace CitiesStreetRacing {
 // Route visuals painted onto the roads (2026-10-30; user: "change the editor checkpoints to a super cool look flare
 // arrow pointing in the direction of where the next checkpoint is", and for the start "a pointer ... which way the
 // racers are facing along with the starting line ... a silhouette of cars showing what they will look like").
 // Registered with the game's renderer, so they show whenever the editor is open (and for the route picked with Show),
 // not only while placing points:
 //  - every checkpoint: a burning flare arrow (white-hot core, orange body, flickering red glow) aimed at the next
 //    checkpoint, with chevrons streaming along the way there (v9: straight there, along the racers' path, or both);
 //  - the start: a checkered start line across the road, a green arrow the way the grid faces and the racers'
 //    silhouettes in the route's formation (as many as the test race has racers); a sprint's finish: a checkered line;
 //  - radius races: their circle and the last random route; while editing: where a click will snap to.
 public sealed class RaceOverlay:IRenderableManager {
  static RaceOverlay instance;static bool failed;
  // Once per level (the renderer keeps its list between levels in some versions, so look before adding).
  public static void Install(){if(instance==null)instance=new RaceOverlay();IRenderableManager[] list;int n;RenderManager.GetManagers(out list,out n);for(int i=0;i<n;i++)if(list[i]==instance)return;RenderManager.RegisterRenderableManager(instance);failed=false;}
  public string GetName(){return "StreetRacingRoutes";}
  public DrawCallData GetDrawCallData(){return default(DrawCallData);}
  public void BeginRendering(RenderManager.CameraInfo cameraInfo){}
  public void EndRendering(RenderManager.CameraInfo cameraInfo){}
  public void BeginOverlay(RenderManager.CameraInfo cameraInfo){}
  public void EndOverlay(RenderManager.CameraInfo cameraInfo){if(failed||!Street.Active)return;try{RaceArt.Draw(cameraInfo);MakerShow.Ground(cameraInfo);}catch(Exception ex){failed=true;Debug.LogError("[StreetRacing] Route overlay: "+ex);}}
  public void UndergroundOverlay(RenderManager.CameraInfo cameraInfo){}
  public void CheckReferences(){}
  public void InitRenderData(){}
  public bool CalculateGroupData(int groupX,int groupZ,int layer,ref int vertexCount,ref int triangleCount,ref int objectCount,ref RenderGroup.VertexArrays vertexArrays){return false;}
  public void PopulateGroupData(int groupX,int groupZ,int layer,ref int vertexIndex,ref int triangleIndex,Vector3 groupPosition,RenderGroup.MeshData data,ref Vector3 min,ref Vector3 max,ref float maxRenderDistance,ref float maxInstanceDistance,ref bool requireSurfaceMaps){}
 }

 // Where a route's grid stands: the road at its green flag, the way it faces, the road's half width.
 public struct GridSpot {public Vector3 Spot,Along;public float Half;public bool Ok;
  public Vector3 Right{get{return new Vector3(Along.z,0f,-Along.x);}}
  public Vector3 Line{get{return Spot+Along*15f;}} // the start line (as Meetups.LinePoint)
  // Where grid slot k of n stands and faces (as Meetups.GridPose).
  public Vector3 Slot(GridFormation f,int k,int n){float across,back;MeetRules.Slot(f,k,n,Half,out across,out back);return Line-Along*(3f+back)+Right*across;}}

 static class RaceArt {
  static readonly Dictionary<int,KeyValuePair<Vector3,GridSpot>> spots=new Dictionary<int,KeyValuePair<Vector3,GridSpot>>();
  static readonly Dictionary<long,Vector3> roadDirs=new Dictionary<long,Vector3>();
  // The grid of a route (cached until its flag or facing moves).
  internal static GridSpot Grid(Track t){if(t==null||t.Kind==TrackKind.Radius)return default(GridSpot);KeyValuePair<Vector3,GridSpot> c;Vector3 key=t.Meet+t.Facing*1000f;
   if(t.Id!=0&&spots.TryGetValue(t.Id,out c)&&(c.Key-key).sqrMagnitude<.01f&&(t.Points.Count==0||c.Value.Ok))return c.Value;
   GridSpot g=Spot(t.Meet,t.Facing,t.Points.Count>0?t.Points[0]:t.Meet);if(t.Id!=0)spots[t.Id]=new KeyValuePair<Vector3,GridSpot>(key,g);return g;}
  internal static GridSpot Spot(Vector3 meet,Vector3 facing,Vector3 first){GridSpot g=new GridSpot();Vector3 dir;ushort seg;
   if(!Tracks.Snap(meet,TrackRules.SnapRange,out g.Spot,out dir,out g.Half,out seg)){g.Spot=meet;dir=Vector3.forward;g.Half=4f;}else g.Ok=true;
   if(facing.sqrMagnitude>.5f){if(Vector3.Dot(facing,dir)<0f)dir=-dir;}else{Vector3 to=first-g.Spot;to.y=0;if(Vector3.Dot(to,dir)<0f)dir=-dir;}
   g.Along=dir;return g;}
  internal static void Forget(int id){spots.Remove(id);}
  // The road's direction at a point, signed to agree with `towards` (cached per point).
  static Vector3 RoadDir(Vector3 p,Vector3 towards){long key=((long)Mathf.RoundToInt(p.x*4f)<<32)^Mathf.RoundToInt(p.z*4f);Vector3 d;
   if(!roadDirs.TryGetValue(key,out d)){Vector3 at;float half;ushort seg;d=Tracks.Snap(p,20f,out at,out d,out half,out seg)?d:Vector3.zero;if(roadDirs.Count>4000)roadDirs.Clear();roadDirs[key]=d;}
   if(d.sqrMagnitude<.01f)return towards;return Vector3.Dot(d,towards)<0f?-d:d;}

  // ---- the frame ----
  internal static void Draw(RenderManager.CameraInfo info){
   if(RaceEditor.PoliceView&&(RaceEditor.Open||Pursuits.TestRunning))Police(info); // v10: the police test view
   bool editing=RaceEditor.Mode!=EditMode.None;if(!RaceEditor.Open&&RaceEditor.Selected==0&&!editing)return;
   float t=Time.realtimeSinceStartup;
   foreach(Track tr in RaceEditor.Visible()){bool strong=tr.Id==RaceEditor.Selected;Route(info,tr,strong,t,strong&&!editing);}
   Track draft=RaceEditor.Draft;if(draft!=null)Route(info,draft,true,t,true);
   // while placing points: where a click lands
   if(editing&&RaceTool.HoverHit&&RaceEditor.Mode!=EditMode.DragCircle&&RaceEditor.Mode!=EditMode.AimStart){Vector3 at,dir;float half;ushort seg;bool ok=Tracks.Snap(RaceTool.Hover,TrackRules.SnapRange,out at,out dir,out half,out seg);
    Ring(info,ok?at:RaceTool.Hover,ok?new Color(1f,1f,1f,.75f):new Color(1f,.2f,.1f,.7f),ok?9f+Mathf.Sin(t*6f):7f);}
   if(RaceEditor.Mode==EditMode.DragCircle&&RaceEditor.Dragging)Circle(info,RaceEditor.DragCenter,RaceEditor.DragRadius,new Color(.25f,.85f,1f,.9f));}

  static void Route(RenderManager.CameraInfo info,Track tr,bool strong,float t,bool grid){
   if(tr.Kind==TrackKind.Radius){Circle(info,tr.Center,tr.Radius,new Color(.25f,.85f,1f,strong?.9f:.45f));Vector3[] last=Meetups.LastRandom;
    if(strong&&last.Length>1)for(int i=0;i<last.Length;i++){Vector3 next=i+1<last.Length?last[i+1]:last[i];Vector3 d=Flat(next-last[i]);if(d.sqrMagnitude<1f)d=Flat(last[i]-last[Math.Max(0,i-1)]);if(i+1<last.Length)Stream(info,last[i],last[i+1],t,i);Flare(info,last[i],d.normalized,t,i,true);}
    return;}
   bool draft=tr==RaceEditor.Draft;GridSpot g;
   if(draft&&RaceEditor.Mode==EditMode.AimStart)g=RaceEditor.Aim;else g=Grid(tr);
   // the start: line, facing arrow, the racers' silhouettes
   if(tr.Meet!=Vector3.zero){Checkers(info,g.Line,g.Along,g.Half,strong?.95f:.55f);Arrow(info,g.Spot+g.Along*2f,g.Along,12f,2.4f,7f,new Color(.25f,1f,.45f,strong?.9f:.5f),strong?new Color(.1f,1f,.35f,.22f):new Color(0,0,0,0));
    if(grid||draft&&RaceEditor.Mode==EditMode.AimStart){int n=Mathf.Clamp(RaceEditor.TestRacers,2,RaceEditor.MaxRacers);for(int k=0;k<n;k++)Car(info,g.Slot(tr.Formation,k,n),g.Along,k==0);}}
   // checkpoints: flare arrows aimed at the next one, chevrons streaming there - straight there, along the path the racers
   // will drive, or both (RaceEditor.Arrows, v9); the path once it's laid (RoutePreview), straight arrows until then
   int count=tr.Points.Count;bool sprint=tr.Kind==TrackKind.Sprint&&!draft;Vector3 prev=g.Line;int mode=RaceEditor.Arrows;
   RoutePath path=mode!=0&&strong&&count>0&&g.Ok?RoutePreview.Get(tr):null;bool onPath=path!=null&&path.P.Length>1,straight=mode!=1||!onPath;
   if(onPath)PathLine(info,path,t);
   for(int i=0;i<count;i++){Vector3 p=tr.Points[i];bool last=i==count-1;
    if(strong&&straight)Stream(info,prev,p,t,i);prev=p;
    if(last&&sprint){Vector3 arrive=Flat(p-(i>0?tr.Points[i-1]:g.Spot));Checkers(info,p,RoadDir(p,arrive.sqrMagnitude>.01f?arrive.normalized:g.Along),HalfAt(p),strong?.95f:.55f);continue;}
    Vector3 next=last?(tr.Kind==TrackKind.Circuit&&!draft?g.Line:p+Flat(p-(i>0?tr.Points[i-1]:g.Spot))):tr.Points[i+1];Vector3 d=Flat(next-p);if(d.sqrMagnitude<.25f)d=g.Along;
    if(onPath&&mode==1){Vector3 pd=PathDir(path,i);if(pd.sqrMagnitude>.25f)d=pd;} // the flare points the way the path leaves the checkpoint
    Flare(info,p,d.normalized,t,i,strong);}
   if(tr.Kind==TrackKind.Circuit&&count>0&&strong&&!draft&&straight)Stream(info,tr.Points[count-1],g.Line,t,count);}
  // The racers' path (RoutePreview): a glowing line along the roads and chevrons running along it at 12 m/s, each piece
  // drawn at its own height (over a bridge, on the deck; under one, on the road below).
  static void PathLine(RenderManager.CameraInfo info,RoutePath path,float t){Vector3[] p=path.P;float[] s=path.S;
   for(int j=0;j+1<p.Length;j++){float lo=Math.Min(p[j].y,p[j+1].y)-6f,hi=Math.Max(p[j].y,p[j+1].y)+6f;RenderManager.instance.OverlayEffect.DrawSegment(info,new Color(1f,.62f,.18f,.3f),new Segment3(p[j],p[j+1]),3f,0f,lo,hi,false,true);}
   float total=s[s.Length-1];const float gap=24f;float shift=(t*12f)%gap;int shown=0,j2=0;
   for(float at=10f+shift;at<total-6f&&shown<48;at+=gap,shown++){while(j2+2<s.Length&&s[j2+1]<at)j2++;float f=Mathf.Clamp01((at-s[j2])/Math.Max(.01f,s[j2+1]-s[j2]));
    Vector3 c=Vector3.Lerp(p[j2],p[j2+1],f),d=Flat(p[j2+1]-p[j2]);if(d.sqrMagnitude<.01f)continue;d.Normalize();Vector3 r=new Vector3(d.z,0f,-d.x);
    Quad(info,new Quad3(c-d*1.3f-r*1.9f,c+d*1.3f,c+d*1.3f,c-d*1.3f+r*1.9f),new Color(1f,.85f,.35f,.75f),c.y);}}
  // Which way the path leaves checkpoint i (zero if it doesn't).
  static Vector3 PathDir(RoutePath path,int i){if(path.Cp==null||i>=path.Cp.Length)return Vector3.zero;float at=path.Cp[i]+6f;float[] s=path.S;
   for(int j=0;j+1<s.Length;j++)if(s[j+1]>=at){Vector3 d=Flat(path.P[j+1]-path.P[j]);return d.sqrMagnitude>.01f?d.normalized:Vector3.zero;}return Vector3.zero;}
  // The police test view (v10): a line from each unit to where it's going (red the lead, blue chasing, amber a roadblock,
  // grey searching), a ring at each roadblock, and round a lost racer's last-seen point the ground being searched.
  static void Police(RenderManager.CameraInfo info){UnitView[] units=Pursuits.UnitViews;if(units.Length==0)return;VehicleManager vm=VehicleManager.instance;
   foreach(UnitView u in units){if(u.Aim==Vector3.zero)continue;ref Vehicle v=ref vm.m_vehicles.m_buffer[u.Id];if((v.m_flags&Vehicle.Flags.Spawned)==0)continue;Vector3 from=v.GetLastFramePosition();Color c=RaceEditor.JobColor(u.Job);c.a=u.Job==Pursuits.JobSearch?.45f:.65f;
    float lo=Math.Min(from.y,u.Aim.y)-10f,hi=Math.Max(from.y,u.Aim.y)+10f;RenderManager.instance.OverlayEffect.DrawSegment(info,c,new Segment3(from,u.Aim),1.6f,0f,lo,hi,false,true);Ring(info,u.Aim,c,3f);}
   foreach(SuspectView x in Pursuits.SuspectViews){if(x.BlockAt!=Vector3.zero)Ring(info,x.BlockAt,new Color(1f,.72f,.15f,.4f),BlockRules.Reach*2f);if(!x.Seen&&x.LastSeen!=Vector3.zero)Ring(info,x.LastSeen,new Color(1f,.85f,.3f,.22f),2f*Math.Max(12f,Math.Min(x.Searching*6f,90f)));}}
  static float HalfAt(Vector3 p){Vector3 at,dir;float half;ushort seg;return Tracks.Snap(p,20f,out at,out dir,out half,out seg)?half:5f;}

  // ---- shapes ----
  // A burning flare arrow at p pointing along d: red glow, orange body, white-hot core, flickering like a road flare.
  static void Flare(RenderManager.CameraInfo info,Vector3 p,Vector3 d,float t,int i,bool strong){
   float flick=.82f+.12f*Mathf.Sin(t*9.3f+i*1.7f)+.06f*Mathf.Sin(t*23f+i*.9f);Vector3 c=p+d*1.5f;
   if(!strong){Arrow(info,c,d,13f,2.2f,6.5f,new Color(1f,.5f,.15f,.55f),new Color(0,0,0,0));return;}
   Ring(info,p,new Color(1f,.18f,.06f,.35f*flick),5.5f+1.2f*flick);
   Arrow(info,c,d,16f*1.12f,2.6f*1.9f,7.6f*1.3f,new Color(1f,.16f,.04f,.22f*flick),new Color(0,0,0,0)); // red glow
   Arrow(info,c,d,16f,2.6f,7.6f,new Color(1f,.46f,.08f,.7f*flick),new Color(0,0,0,0));                    // orange body
   Arrow(info,c+d*.4f,d,10f,.9f,3.2f,new Color(1f,.93f,.65f,.9f),new Color(0,0,0,0));}                     // white-hot core
  // An arrow centred at c along d: shaft (half its length) and head; `glow` drawn first, half again as big.
  static void Arrow(RenderManager.CameraInfo info,Vector3 c,Vector3 d,float length,float shaft,float head,Color fill,Color glow){
   if(glow.a>0f)Arrow(info,c,d,length*1.25f,shaft*2.2f,head*1.45f,glow,new Color(0,0,0,0));
   Vector3 r=new Vector3(d.z,0f,-d.x);float headLen=Math.Min(length*.45f,head*.8f);Vector3 tail=c-d*length*.5f,neck=c+d*(length*.5f-headLen),tip=c+d*length*.5f;
   Quad(info,new Quad3(tail-r*shaft*.5f,neck-r*shaft*.5f,neck+r*shaft*.5f,tail+r*shaft*.5f),fill,c.y);
   Quad(info,new Quad3(neck-r*head*.5f,tip,tip,neck+r*head*.5f),fill,c.y);}
  // Chevrons streaming from a to b (as the crow flies), every 22 m, moving at 12 m/s.
  static void Stream(RenderManager.CameraInfo info,Vector3 a,Vector3 b,float t,int i){Vector3 d=Flat(b-a);float len=d.magnitude;if(len<30f)return;d/=len;Vector3 r=new Vector3(d.z,0f,-d.x);
   const float gap=22f;float shift=(t*12f+i*7f)%gap;int shown=0;
   for(float s=12f+shift;s<len-12f&&shown<12;s+=gap,shown++){float fade=Mathf.Clamp01(Math.Min(s-12f,len-12f-s)/18f);Vector3 p=a+d*s;p.y=Mathf.Lerp(a.y,b.y,s/len);
    Quad(info,new Quad3(p-d*1.2f-r*1.8f,p+d*1.2f,p+d*1.2f,p-d*1.2f+r*1.8f),new Color(1f,.55f,.15f,.55f*fade),p.y);}}
  // A checkered line across the road at p (two rows), the race running along d.
  static void Checkers(RenderManager.CameraInfo info,Vector3 p,Vector3 d,float half,float alpha){Vector3 r=new Vector3(d.z,0f,-d.x);float w=Mathf.Clamp(half,2.5f,12f);int cols=Mathf.Clamp(Mathf.RoundToInt(2f*w/1.2f),4,20);float sq=2f*w/cols;
   Quad(info,Box(p,d,r,sq,w),new Color(.95f,.95f,.95f,alpha),p.y);
   for(int row=0;row<2;row++)for(int col=0;col<cols;col++){if((row+col)%2!=0)continue;Vector3 c=p+d*((row-.5f)*sq)+r*(-w+sq*(col+.5f));Quad(info,Box(c,d,r,sq*.5f,sq*.5f),new Color(.05f,.05f,.06f,alpha),c.y);}}
  // A racer's silhouette seen from above: outline, body, glasshouse, headlights (the pole sitter in gold).
  static void Car(RenderManager.CameraInfo info,Vector3 p,Vector3 d,bool pole){Vector3 r=new Vector3(d.z,0f,-d.x);
   Quad(info,Box(p,d,r,2.45f,1.12f),pole?new Color(1f,.82f,.25f,.8f):new Color(.4f,.86f,1f,.7f),p.y);
   Quad(info,Box(p,d,r,2.2f,.92f),new Color(.04f,.05f,.07f,.82f),p.y);
   Quad(info,Box(p-d*.15f,d,r,1f,.74f),new Color(.32f,.38f,.48f,.85f),p.y);
   Quad(info,Box(p+d*2.05f-r*.6f,d,r,.16f,.2f),new Color(1f,.95f,.7f,.95f),p.y);Quad(info,Box(p+d*2.05f+r*.6f,d,r,.16f,.2f),new Color(1f,.95f,.7f,.95f),p.y);}
  static Quad3 Box(Vector3 c,Vector3 d,Vector3 r,float hl,float hw){return new Quad3(c-d*hl-r*hw,c+d*hl-r*hw,c+d*hl+r*hw,c-d*hl+r*hw);}
  static void Quad(RenderManager.CameraInfo info,Quad3 q,Color c,float y){RenderManager.instance.OverlayEffect.DrawQuad(info,c,q,y-8f,y+8f,false,true);}
  static void Ring(RenderManager.CameraInfo info,Vector3 at,Color c,float size){RenderManager.instance.OverlayEffect.DrawCircle(info,c,at,size,at.y-8f,at.y+8f,false,true);}
  static void Circle(RenderManager.CameraInfo info,Vector3 c,float r,Color col){const int n=64;Vector3 prev=c+new Vector3(r,0,0);prev.y=TerrainManager.instance.SampleRawHeightSmoothWithWater(prev,false,0f);
   for(int i=1;i<=n;i++){float ang=i*Mathf.PI*2f/n;Vector3 p=c+new Vector3(Mathf.Cos(ang)*r,0,Mathf.Sin(ang)*r);p.y=TerrainManager.instance.SampleRawHeightSmoothWithWater(p,false,0f);RenderManager.instance.OverlayEffect.DrawSegment(info,col,new Segment3(prev,p),4f,0f,-1f,1280f,false,true);prev=p;}}
  static Vector3 Flat(Vector3 v){v.y=0;return v;}
 }
}
