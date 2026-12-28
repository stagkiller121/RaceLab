using System;
using System.Collections.Generic;
using UnityEngine;
namespace CitiesStreetRacing {
 // v25: doors, bumpers, hoods and trunk lids that come loose, swing, and fall off (9). A Workshop car is one piece, so the panel is
 // cut out of its own (dented) body: those triangles are left out there, a dark hollow is drawn behind them, and the piece itself
 // hangs on its hinge until the wind or the next knock takes it. Then it is one more thing that lies on the road (RmCity.Thrown).
 public sealed partial class RacerMode {
  sealed class Panel_ {internal RmPanel Is;internal Mesh Own,Hollow;internal Vector3 At,Axis,Lo,Hi;internal RmPanels.Swing S;internal float Hung;internal bool Open,Gone,None;}
  sealed class PanelSet {internal CrumpleBody Body;internal Mesh Cut;internal readonly float[] Stress=new float[RmPanels.Many];internal readonly Panel_[] P=new Panel_[RmPanels.Many];internal Vector3 Was;}
  sealed partial class Ride {internal PanelSet Hung;}
  int panelErrors,panelMade=-1;MaterialPropertyBlock panelInk;
  void PanelHit(Ride r,RmHit h){if(h.Kind>=2||h.Speed<6f||r.C.S.Bike||r.Body==null||r.C.Ramming||!RmMore.On(Mo.Loose))return;if(r.Hung==null)r.Hung=new PanelSet();RmCar c=r.C;Vector3 d=h.At-c.P;RmPanels.Hit(r.Hung.Stress,new Vector3(Vector3.Dot(d,c.Right)/(c.S.Size.x*.5f),.5f,Vector3.Dot(d,c.Forward)/(c.S.Size.z*.5f)),h.Speed);}
  static void PanelFree(Panel_ p){if(p==null)return;if(p.Own!=null&&!p.Gone)Destroy(p.Own);if(p.Hollow!=null)Destroy(p.Hollow);p.Own=p.Hollow=null;}
  static void PanelsFree(Ride r){if(r.Hung==null)return;foreach(Panel_ p in r.Hung.P)PanelFree(p);r.Hung=null;}
  // Once a frame for every car near enough to be looked at.
  void PanelStep(Ride r,float dt){PanelSet s=r.Hung;if(s.Body!=r.Body){if(s.Body!=null){PanelsFree(r);return;}s.Body=r.Body;} /* (repaired: a new body, and all of it is back) */if(!RmMore.On(Mo.Loose)){if(r.Body!=null&&r.Body.Holes!=0){r.Body.Holes=0;Carve(r.Body,s);}PanelsFree(r);return;}
   if(Crumple.OwnStamp(r.Body)==0)return;Mesh mine=r.Body.Pieces[0].Mine;if((object)s.Cut!=(object)mine&&r.Body.Holes!=0)Carve(r.Body,s);RmCar c=r.C;Vector3 dv=dt>0f?(c.V-s.Was)/dt:Vector3.zero;s.Was=c.V;float side=Mathf.Clamp(Vector3.Dot(dv,c.Right),-14f,14f),brake=Mathf.Clamp(-Vector3.Dot(dv,c.Forward),-6f,12f);
   for(int k=0;k<RmPanels.Many;k++){Panel_ p=s.P[k];if(p==null){if(s.Stress[k]<RmPanels.Loose||panelMade==Time.frameCount)continue;panelMade=Time.frameCount;s.P[k]=p=new Panel_{Is=(RmPanel)k};Loosen(r,s,p);if(p.Open&&r==me)PanelSays(p.Is,false);continue;}
    if(!p.Open||p.Gone)continue;p.Hung+=dt;p.S.Step(p.Is,c.U,side,brake,RaceFx.Clock+r.Slot,dt);if(RmPanels.Tears(p.Is,s.Stress[k],p.Hung,c.Speed)){TearOff(r,p);continue;}
    if((p.Is==RmPanel.Front||p.Is==RmPanel.Rear)&&p.S.A>.12f&&c.Grounded&&c.Speed>6f&&RaceFx.Me!=null&&UnityEngine.Random.value<dt*26f){Vector3 low=c.P+c.Forward*((p.Lo.z+p.Hi.z)*.5f)+c.Right*(p.Axis.z>0f?p.Lo.x:p.Hi.x)+Vector3.up*.06f;RaceFx.Me.RmSpark(low,c.V*.35f+Vector3.up*(1f+2f*UnityEngine.Random.value)+UnityEngine.Random.insideUnitSphere*1.6f,r==me);}}}
  void PanelSays(RmPanel p,bool off){string[] n={"HOOD","FRONT BUMPER","REAR BUMPER","LEFT DOOR","RIGHT DOOR","TRUNK LID"};if(phase!=Phase.Count)Popup(n[(int)p]+(off?" LOST":" LOOSE"),1.3f,new Color(1f,.75f,.45f));}
  // The body without what has come off it. (Its points keep their places: only the triangles are fewer.)
  static void Carve(CrumpleBody b,PanelSet s){CrumpleBody.Piece p=b.Pieces==null?null:b.Pieces[0];if(p==null||p.Mine==null||p.Shape==null)return;for(int q=0;q<p.Shape.Tri.Length;q++)p.Mine.SetTriangles(b.Holes==0?p.Shape.Tri[q]:RmPanels.Without(p.Shape.V,p.Shape.N,p.Shape.Tri[q],b.HoleHalf,b.Holes),q);s.Cut=p.Mine;}
  void Loosen(Ride r,PanelSet s,Panel_ p){CrumpleBody.Piece q=r.Body.Pieces[0];BodyShape b=q.Shape;Vector3 half=new Vector3(Math.Max(.4f,Math.Min(Math.Max(-b.Min.x,b.Max.x),r.C.S.Size.x*.55f)),Math.Max(.6f,b.Max.y),Math.Max(.8f,Math.Max(-b.Min.z,b.Max.z)));List<int> tri=new List<int>();foreach(int[] t in b.Tri)tri.AddRange(RmPanels.Cut(b.V,b.N,t,b.Wheel,half,p.Is));if(tri.Count<12){p.None=true;return;}
   Dictionary<int,int> at=new Dictionary<int,int>();List<int> from=new List<int>();int[] to=new int[tri.Count];Vector3 lo=Vector3.one*1e6f,hi=-lo;for(int i=0;i<tri.Count;i++){int o=tri[i],n;if(!at.TryGetValue(o,out n)){at[o]=n=from.Count;from.Add(o);lo=Vector3.Min(lo,q.At[o]);hi=Vector3.Max(hi,q.At[o]);}to[i]=n;}
   int m=from.Count;if(m>30000||!RmMath.Ok(lo)||!RmMath.Ok(hi)||(hi-lo).sqrMagnitude<.04f){p.None=true;return;}Vector3[] v=new Vector3[m*2],nn=new Vector3[m*2],hv=new Vector3[m],hn=new Vector3[m];Vector2[] uv=new Vector2[m*2];Color32[] c=new Color32[m*2];Vector4[] tg=new Vector4[m*2];for(int i=0;i<m;i++){int o=from[i];v[i]=v[i+m]=q.At[o];nn[i]=q.Normals[o];nn[i+m]=-nn[i];hn[i]=nn[i];hv[i]=v[i]-nn[i]*.07f;uv[i]=uv[i+m]=b.UV!=null?b.UV[o]:Vector2.zero;c[i]=c[i+m]=b.C!=null?b.C[o]:new Color32(0,0,255,255);tg[i]=tg[i+m]=b.T!=null?b.T[o]:new Vector4(1f,0f,0f,1f);}
   int[] both=new int[to.Length*2];for(int i=0;i+2<to.Length;i+=3){both[i]=to[i];both[i+1]=to[i+1];both[i+2]=to[i+2];both[to.Length+i]=to[i]+m;both[to.Length+i+1]=to[i+2]+m;both[to.Length+i+2]=to[i+1]+m;} /* (seen from behind as well) */
   p.Own=new Mesh{name="RaceLab loose panel",hideFlags=HideFlags.HideAndDontSave};p.Own.vertices=v;p.Own.normals=nn;p.Own.uv=uv;p.Own.colors32=c;p.Own.tangents=tg;p.Own.triangles=both;p.Own.RecalculateBounds();p.Hollow=new Mesh{name="RaceLab hollow",hideFlags=HideFlags.HideAndDontSave};p.Hollow.vertices=hv;p.Hollow.normals=hn;p.Hollow.triangles=to;p.Hollow.RecalculateBounds();
   p.Lo=lo;p.Hi=hi;RmPanels.Hinge(p.Is,lo,hi,r.Slot%2==0,out p.At,out p.Axis);p.Open=true;r.Body.HoleHalf=half;r.Body.Holes|=1<<(int)p.Is;Carve(r.Body,s);}
  static Matrix4x4 PanelAt(Panel_ p){return Matrix4x4.TRS(p.At,RmMath.Axis(p.Axis,p.S.A),Vector3.one)*Matrix4x4.TRS(-p.At,new Quaternion(0f,0f,0f,1f),Vector3.one);}
  void TearOff(Ride r,Panel_ p){p.Gone=true;Matrix4x4 m=Matrix4x4.TRS(r.Drawn,r.Turned,Vector3.one)*PanelAt(p);Vector3 mid=(p.Lo+p.Hi)*.5f,half=Vector3.Max((p.Hi-p.Lo)*.5f,Vector3.one*.03f);Quaternion q=r.Turned*RmMath.Axis(p.Axis,p.S.A);RmCar c=r.C;Vector3 kick=p.Is==RmPanel.Hood||p.Is==RmPanel.Trunk?Vector3.up*(3.5f+c.Speed*.09f)-c.Forward*(c.Speed*.3f):p.Is==RmPanel.Left?-c.Right*2.5f+Vector3.up:p.Is==RmPanel.Right?c.Right*2.5f+Vector3.up:Vector3.up*1.4f-c.Forward*(c.Speed*.1f);
   RmBody b=new RmBody{P=m.MultiplyPoint3x4(mid),Q=q,V=c.V*.92f+kick,W=UnityEngine.Random.onUnitSphere*(2f+c.Speed*.12f),Half=half,Mass=14f};city.Shed(b,p.Own,r.Info,PaintOf(r),mid);if(RaceFx.Me!=null)RaceFx.Me.RmBits(b.P,Vector3.up,6f,new Color(.2f,.2f,.22f,1f));if(r==me){PanelSays(p.Is,true);sound.Hit(6f,1);}}
  // With the car, right after it. (at: its body's own matrix)
  void PanelDraw(Ride r,Matrix4x4 at){PanelSet s=r.Hung;if(s.Body!=r.Body||Crumple.OwnStamp(r.Body)==0)return;for(int k=0;k<RmPanels.Many;k++){Panel_ p=s.P[k];if(p==null||!p.Open)continue;if(p.Hollow!=null)RacerKits.Dark(p.Hollow,at);if(!p.Gone&&p.Own!=null)Sheet(r.Info,p.Own,at*PanelAt(p),PaintOf(r),ref panelInk);}}
  // A piece of a car's body, with the car's own material.
  internal static void Sheet(VehicleInfo v,Mesh m,Matrix4x4 at,Color paint,ref MaterialPropertyBlock ink){if(v==null||v.m_material==null||m==null)return;VehicleManager vm=VehicleManager.instance;if(ink==null)ink=new MaterialPropertyBlock();ink.Clear();ink.SetColor(vm.ID_Color,RmHooks.Lit(paint,false));ink.SetMatrix(vm.ID_TyreMatrix,Matrix4x4.identity);ink.SetVector(vm.ID_TyrePosition,Vector4.zero);ink.SetVector(vm.ID_LightState,Vector4.zero);ink.SetVectorArray(vm.ID_TyreLocation,VehicleInfo.s_EmptyTyreArray);Graphics.DrawMesh(m,at,v.m_material,v.m_prefabDataLayer,null,0,ink,true,true);}
 }
}
