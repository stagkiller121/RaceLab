using System;
using System.Collections.Generic;
using UnityEngine;
namespace CitiesStreetRacing {
 // v30: the menu lives in the city. Every page has a building of its own; choosing one flies the camera there through the player's
 // own streets, the building lights up with the page's name on it, and the page comes in beside it. Any key or click skips a
 // flight. In a race, with the police behind the player and in tunnels the menu opens at once, as it always did.
 // RmFly: the numbers (VerifyV30.cs); RacerMode: what the city has to say.
 public static class RmFly {
  // A way through the air: evenly laid points, corners rounded off.
  public sealed class Way {public Vector3[] P;public float Length;const float Step=4f;
   public static Way Lay(List<Vector3> through){Way w=new Way();List<Vector3> o=new List<Vector3>();foreach(Vector3 p in through)if(RmMath.Ok(p)&&(o.Count==0||(p-o[o.Count-1]).sqrMagnitude>.25f))o.Add(p);if(o.Count==0)o.Add(Vector3.zero);if(o.Count==1)o.Add(o[0]+Vector3.up*.6f);
    float all=0f;for(int i=1;i<o.Count;i++)all+=(o[i]-o[i-1]).magnitude;int n=Mathf.Clamp(Mathf.CeilToInt(all/Step),4,1500);Vector3[] a=new Vector3[n+1];float each=all/n,gone=0f;int at=1;for(int i=0;i<=n;i++){float s=i*each;while(at<o.Count-1&&gone+(o[at]-o[at-1]).magnitude<s){gone+=(o[at]-o[at-1]).magnitude;at++;}float l=(o[at]-o[at-1]).magnitude;a[i]=Vector3.Lerp(o[at-1],o[at],l>1e-4f?(s-gone)/l:1f);}
    for(int pass=0;pass<3;pass++){Vector3[] b=new Vector3[n+1];for(int i=0;i<=n;i++){int k=Math.Min(3,Math.Min(i,n-i));Vector3 m=Vector3.zero;for(int j=-k;j<=k;j++)m+=a[i+j];b[i]=m/(2*k+1);}a=b;}w.P=a;w.Length=each*n;return w;}
   // f: 0 at its start, 1 at its end.
   public Vector3 At(float f){float x=Mathf.Clamp01(f)*(P.Length-1);int i=Math.Min((int)x,P.Length-2);return Vector3.Lerp(P[i],P[i+1],x-i);}}
  public static float Seconds(float length){return Mathf.Clamp(1f+length/250f,1.2f,2.9f);}
  // Slowly off, fast through the streets, softly there.
  public static float Ease(float t){t=Mathf.Clamp01(t);return t*t*t*(t*(t*6f-15f)+10f);}
  // Which way it looks at f: at first as it did, then where it is going, in the end at the building.
  public static Vector3 Look(Way w,float f,Vector3 first,Vector3 last){float left=(1f-f)*w.Length,gone=f*w.Length;Vector3 d=w.At(f+34f/Mathf.Max(34f,w.Length))-w.At(f);d.y=Mathf.Min(d.y,0f)*.5f;if(d.sqrMagnitude<.04f)d=last;d.Normalize();float a=Mathf.SmoothStep(0f,1f,Mathf.Clamp01(gone/40f)),b=Mathf.SmoothStep(0f,1f,Mathf.Clamp01(left/60f));Vector3 v=first.normalized*(1f-a)+d*a;v=v.normalized*b+last.normalized*(1f-b);return v.sqrMagnitude>1e-4f?v.normalized:last.normalized;}

  // A building seen from its street. Front: which way it faces; Face: the foot of its front wall; Far: how far the camera stands from that.
  public struct Stage {public Vector3 Face,Front,Eye,Aim,Sign;public float Wide,High,Far,Letters;public bool Ok;}
  public static float Stand(float wide,float high){return Mathf.Clamp(high*.7f+wide*.45f,17f,44f);}
  // pos, angle: the building's; size: of its model; far: at the most.
  public static Stage Set(Vector3 pos,float angle,Vector3 size,float far){Stage s=new Stage();s.Front=new Vector3(-Mathf.Sin(angle),0f,Mathf.Cos(angle));Vector3 side=new Vector3(s.Front.z,0f,-s.Front.x);s.Wide=Mathf.Max(6f,size.x);s.High=Mathf.Max(5f,size.y);s.Face=pos+s.Front*(size.z*.5f);s.Far=Mathf.Min(far,Stand(s.Wide,s.High));s.Eye=s.Face+s.Front*s.Far+side*Mathf.Min(5f,s.Wide*.2f)+Vector3.up*(2.4f+Mathf.Min(3.4f,s.High*.09f));
   s.Aim=s.Face+Vector3.up*Mathf.Clamp(s.High*.42f,3.5f,s.Far*.55f);s.Sign=s.Face+s.Front*1.6f+Vector3.up*Mathf.Clamp(s.High*.55f,4.2f,s.Far*.5f);s.Ok=s.Far>=11f&&RmMath.Ok(s.Eye)&&RmMath.Ok(s.Aim);return s;}
  // How far the camera turns to the right so that the building stands left of the page: at `at` of the half picture. fov: upright, in degrees.
  public static float Aside(float fov,float aspect,float at){return Mathf.Atan(at*Mathf.Tan(fov*.5f*Mathf.Deg2Rad)*Mathf.Max(.5f,aspect));}
  // How well a building suits a page: less is better. d: how far it is from where the camera is.
  public static float Score(float d,float high,float wide,bool kind,bool first,uint roll){float want=first?70f:230f;return Math.Abs(d-want)/want*(first?1.4f:.8f)+(kind?0f:1.1f)-Mathf.Min(high,45f)/75f-Mathf.Min(wide,40f)/90f+(roll%100)*.004f;}
  // Neon that comes on: twice a flicker, then steady.
  public static float Flicker(float t,bool calm){if(calm)return Mathf.Clamp01(t*3f);if(t<.05f)return 0f;if(t<.12f)return .9f;if(t<.2f)return .15f;if(t<.27f)return 1f;if(t<.36f)return .35f;return 1f;}
  // Letters standing in the air, one high, around the middle: corners, places on the sheet, triangles.
  public static void Letters(string t,List<Vector3> v,List<Vector2> uv,List<int> tri){float w=RmNeon.Wide(t,1f),x=-w*.5f;for(int i=0;i<t.Length;i++){int g=t[i]-HudFont.First;if(g<0||g>=HudFont.Count)continue;if(g>0){Rect q,u;RmNeon.Letter(g,x,.345f,1f/HudFont.Em,out q,out u);int o=v.Count;v.Add(new Vector3(q.x,-q.yMax));v.Add(new Vector3(q.x,-q.y));v.Add(new Vector3(q.xMax,-q.y));v.Add(new Vector3(q.xMax,-q.yMax));uv.Add(new Vector2(u.x,u.y));uv.Add(new Vector2(u.x,u.yMax));uv.Add(new Vector2(u.xMax,u.yMax));uv.Add(new Vector2(u.xMax,u.y));tri.Add(o);tri.Add(o+1);tri.Add(o+2);tri.Add(o);tri.Add(o+2);tri.Add(o+3);}x+=HudFont.Step[g]/HudFont.Em;}}
 }

 public sealed partial class RacerMode {
  sealed class FlySpot {internal ushort Id;internal RmFly.Stage S;}
  readonly Dictionary<string,FlySpot> flySpots=new Dictionary<string,FlySpot>();Vector3 flyFrom;bool flyHas,flyNot;int flyPage=-1,flyErrors;FlySpot flyAt;RmFly.Way flyWay;float flyT=1f,flyLong=1f,flyThere,flyLook;Vector3 flyFirst,flyPos,flyDir;string flyName="";Mesh flySign;Material flyMat;RmCar flyCar;
  // On the way: the page isn't there yet.
  bool Flying{get{return flyHas&&flyT<1f;}}
  void FlyEnd(){flyHas=flyNot=false;flyPage=-1;flyAt=null;flyWay=null;flyT=1f;menuUi.In=1f;menuUi.Beside=false;}
  void FlyFree(){FlyEnd();flySpots.Clear();if(flySign!=null)Destroy(flySign);if(flyMat!=null)Destroy(flyMat);flySign=null;flyMat=null;flyCar=null;}
  void FlySkip(){if(!Flying)return;flyT=1f;flyThere=0f;}

  // From Camera_, while everything stands still. True: it has the picture.
  bool FlyCamera(Camera cam){if(!menu||garage){if(flyHas||flyNot){FlyEnd();haveCam=false;}return false;}if(!menuUp||flyNot||menuUi.Pages.Count==0)return flyHas&&FlyShow(cam,0f);
   try{if(!flyHas){if(!RmMore.On(Mo.Fly)||phase!=Phase.Roam||tunnel||me.Law.Chased||graph==null||graph.P.Count==0||MapUp){flyNot=true;return false;}if((flyFrom-me.C.P).sqrMagnitude>400f*400f){flySpots.Clear();flyFrom=me.C.P;}flyPos=cam.transform.position;flyDir=cam.transform.forward;if(!RmMath.Ok(flyPos)||!RmMath.Ok(flyDir)){flyNot=true;return false;}flyHas=true;flyPage=-1;flyAt=null;menuUi.Beside=true;if(lens!=null)lens.enabled=false;}
    if(menuUi.Page!=flyPage)FlyTo(menuUi.Page);if(!flyHas)return false;return FlyShow(cam,Mathf.Clamp(Time.unscaledDeltaTime,0f,.05f));}
   catch(Exception ex){if(flyErrors++<3)Debug.LogWarning("[RaceLab] Racer mode, the menu's flight: "+ex);FlyEnd();flyNot=true;haveCam=false;return false;}}

  void FlyTo(int page){bool first=flyPage<0;flyPage=page;string name=menuUi.Now.Name;FlySpot to;if(!flySpots.TryGetValue(name,out to)||!FlyStands(to)){to=FlyFind(name,first);if(to!=null)flySpots[name]=to;}
   if(to==null){if(first){FlyEnd();flyNot=true;haveCam=false;}else{flyT=1f;menuUi.In=1f;}return;} /* (nothing suits: the menu as it was, or the page where the camera is) */
   if(to==flyAt){flyT=1f;flyName=name;FlySign(name);return;}flyFirst=flyDir;flyAt=to;FlyLay();flyT=FxQ.Calm?1f:0f;flyLook=.12f;flyThere=0f;flyName=name;menuUi.In=0f;FlySign(name);if(flyT<1f&&sound!=null)sound.Whoosh(.75f);}
  bool FlyStands(FlySpot s){ref Building b=ref BuildingManager.instance.m_buildings.m_buffer[s.Id];return (b.m_flags&(Building.Flags.Created|Building.Flags.Deleted|Building.Flags.Completed|Building.Flags.Collapsed|Building.Flags.BurnedDown))==(Building.Flags.Created|Building.Flags.Completed);}

  // Through the streets from where the camera is.
  readonly List<RmGraph.Edge> flyStreets=new List<RmGraph.Edge>();
  void FlyLay(){List<Vector3> p=new List<Vector3>();Vector3 a=flyPos,b=flyAt.S.Eye;int from=graph.Nearest(a,260f),to=graph.Nearest(b,260f);flyStreets.Clear();if(from>=0&&to>=0&&from!=to){graph.Spread(from,2600f,to);if(graph.Last(from,to,flyStreets)){int n=from;foreach(RmGraph.Edge e in flyStreets){RmRoad r=city.Road(e.Seg);if(r!=null&&r.C!=null&&r.C.Length>1){bool turned=(r.C[0]-graph.P[n]).sqrMagnitude>(r.C[r.C.Length-1]-graph.P[n]).sqrMagnitude;for(int i=0;i<r.C.Length;i++)p.Add(r.C[turned?r.C.Length-1-i:i]+Vector3.up*5.4f);}n=e.To;}}}
   List<Vector3> way=new List<Vector3>{a};if(p.Count>1){int i0=0,i1=p.Count-1;float d0=1e18f,d1=1e18f;for(int i=0;i<p.Count;i++){float q=(p[i]-a).sqrMagnitude;if(q<d0){d0=q;i0=i;}}for(int i=i0;i<p.Count;i++){float q=(p[i]-b).sqrMagnitude;if(q<=d1){d1=q;i1=i;}}for(int i=i0;i<=i1;i++)way.Add(p[i]);}
   else if((a-b).sqrMagnitude>90f*90f){Vector3 m=(a+b)*.5f;m.y=Mathf.Max(a.y,b.y)+55f;way.Add(Vector3.Lerp(a,m,.6f)+Vector3.up*14f);way.Add(m);way.Add(Vector3.Lerp(b,m,.6f)+Vector3.up*14f);} /* (no street leads there: over the roofs) */
   way.Add(b);flyWay=RmFly.Way.Lay(way);flyLong=RmFly.Seconds(flyWay.Length);}

  bool FlyShow(Camera cam,float dt){if(flyAt==null||flyWay==null)return false;float t=RaceFx.Clock;Vector3 side=new Vector3(flyAt.S.Front.z,0f,-flyAt.S.Front.x),last=flyAt.S.Aim-flyAt.S.Eye;const float fov=52f;float aside=RmFly.Aside(fov,cam.aspect,.5f);last=RmMath.Axis(Vector3.up,aside)*last;float wide=fov;Vector3 at,way;
   if(flyT<1f){flyT=Mathf.Min(1f,flyT+dt/flyLong);if((flyLook-=dt)<=0f&&flyT<.45f){flyLook=.12f;FlyCheck();} /* (what stands there may only be known now that the camera comes nearer) */float f=RmFly.Ease(flyT);at=flyWay.At(f);way=RmFly.Look(flyWay,f,flyFirst,last);wide=fov+24f*Mathf.Sin(Mathf.PI*f);if(flyT>=1f)flyThere=0f;}
   else{flyThere+=dt;float s=FxQ.Calm?0f:1f-Mathf.Cos(flyThere*.35f);at=flyAt.S.Eye+side*(.55f*s)+Vector3.up*(.18f*s);way=last;menuUi.In=Mathf.Clamp01((flyThere-.12f)*3.4f);}
   if(!RmMath.Ok(at)||!RmMath.Ok(way)||way.sqrMagnitude<1e-6f){FlyEnd();flyNot=true;haveCam=false;return false;}
   flyPos=at;flyDir=way.normalized;haveCam=false;camPos=at;cam.nearClipPlane=.25f;cam.rect=CameraController.kFullScreenRect;cam.fieldOfView=wide;cam.transform.position=at;cam.transform.rotation=Quaternion.LookRotation(flyDir);return true;}
  // Whether something stands between the camera's place and the building: then it stands nearer.
  bool FlyClear(ref RmFly.Stage s){Vector3 head=s.Face+s.Front*2.2f+Vector3.up*3.2f,arm=s.Eye-head;if(flyCar==null)flyCar=new RmCar(me.C.S,s.Eye,0f);flyCar.P=s.Eye-Vector3.up;float free=city.Clear(flyCar,head,arm);if(free>=.99f)return false;float far=2.2f+(s.Far-2.2f)*Mathf.Max(.1f,free-.06f);Vector3 pull=s.Front*(s.Far-far);s.Far=far;s.Eye-=pull;s.Ok=far>=11f;return true;}
  void FlyCheck(){RmFly.Stage s=flyAt.S;if(!FlyClear(ref s)||!s.Ok)return;flyAt.S=s;int n=flyWay.P.Length;Vector3 d=s.Eye-flyWay.P[n-1];int from=(int)(n*.6f);for(int i=from;i<n;i++)flyWay.P[i]+=d*Mathf.SmoothStep(0f,1f,(i-from)/(float)Math.Max(1,n-1-from));}

  // ---- which building ----
  static ItemClass.Service FlyKind(string page){switch(page){case "Police":return ItemClass.Service.PoliceDepartment;case "Cups":case "My city":return ItemClass.Service.Monument;case "Career":case "Settings":return ItemClass.Service.Office;case "How to drive":return ItemClass.Service.Education;case "Crews":return ItemClass.Service.Residential;default:return ItemClass.Service.Commercial;}}
  static bool FlyFits(ItemClass.Service s){switch(s){case ItemClass.Service.Residential:case ItemClass.Service.Commercial:case ItemClass.Service.Industrial:case ItemClass.Service.Office:case ItemClass.Service.Education:case ItemClass.Service.PoliceDepartment:case ItemClass.Service.FireDepartment:case ItemClass.Service.HealthCare:case ItemClass.Service.Monument:return true;}return false;}
  struct FlyPick {internal ushort Id;internal float Score;}readonly List<FlyPick> flyPicks=new List<FlyPick>();
  FlySpot FlyFind(string page,bool first){flyPicks.Clear();Vector3 from=flyPos;ItemClass.Service want=FlyKind(page);float reach=first?320f:620f;BuildingManager bm=BuildingManager.instance;int x0=Mathf.Clamp((int)((from.x-reach)/64f+135f),0,269),x1=Mathf.Clamp((int)((from.x+reach)/64f+135f),0,269),z0=Mathf.Clamp((int)((from.z-reach)/64f+135f),0,269),z1=Mathf.Clamp((int)((from.z+reach)/64f+135f),0,269);uint salt=0;foreach(char c in page)salt=salt*31+c;
   for(int z=z0;z<=z1;z++)for(int x=x0;x<=x1;x++){ushort id=bm.m_buildingGrid[z*270+x];int guard=0;while(id!=0&&guard++<49152){ref Building b=ref bm.m_buildings.m_buffer[id];ushort me_=id;id=b.m_nextGridBuilding;BuildingInfo i=b.Info;if(i==null||i.m_class==null||(b.m_flags&(Building.Flags.Created|Building.Flags.Deleted|Building.Flags.Completed|Building.Flags.Collapsed|Building.Flags.BurnedDown|Building.Flags.Untouchable))!=(Building.Flags.Created|Building.Flags.Completed)||!FlyFits(i.m_class.m_service))continue;
     Vector3 size=i.m_size;if(!(size.y>=6f)||size.y>170f||!(size.x>=7f)||size.x>90f)continue;bool used=false;foreach(KeyValuePair<string,FlySpot> q in flySpots)used|=q.Value.Id==me_;if(used)continue;float dx=b.m_position.x-from.x,dz=b.m_position.z-from.z,d=Mathf.Sqrt(dx*dx+dz*dz);if(d>reach||!first&&d<70f)continue;flyPicks.Add(new FlyPick{Id=me_,Score=RmFly.Score(d,size.y,size.x,i.m_class.m_service==want,first,(me_*2654435761u^salt*40503u)>>8)});}}
   flyPicks.Sort((p,q)=>p.Score.CompareTo(q.Score));FlySpot near=null;for(int k=0;k<flyPicks.Count&&k<24;k++){ushort id=flyPicks[k].Id;ref Building b=ref bm.m_buildings.m_buffer[id];RmFly.Stage s=RmFly.Set(b.m_position,b.m_angle,b.Info.m_size,60f);if(!s.Ok||graph.Nearest(s.Eye,150f)<0)continue;float g=TerrainManager.instance.SampleDetailHeightSmooth(s.Eye);if(!RmMath.Ok(g)||TerrainManager.instance.HasWater(new Vector2(s.Eye.x,s.Eye.z)))continue;if(s.Eye.y<g+1.6f)s.Eye.y=g+1.6f;FlyClear(ref s);if(!s.Ok)continue;s.Letters=Mathf.Clamp(Mathf.Min(s.Wide*1.1f,s.Far*.62f)/Mathf.Max(1f,RmNeon.Wide(page.ToUpperInvariant(),1f)),.9f,3.4f);return new FlySpot{Id=id,S=s};}
   return near;}

  // ---- what lights up there ----
  void FlySign(string name){string t=name.ToUpperInvariant();if(flySign!=null)Destroy(flySign);flySign=null;if(!RmNeon.Can(t))return;List<Vector3> v=new List<Vector3>();List<Vector2> uv=new List<Vector2>();List<int> tri=new List<int>();RmFly.Letters(t,v,uv,tri);if(v.Count==0)return;flySign=new Mesh{name="RaceLab sign",hideFlags=HideFlags.HideAndDontSave};flySign.SetVertices(v);flySign.SetUVs(0,uv);Color[] c=new Color[v.Count];for(int i=0;i<c.Length;i++)c[i]=Color.white;flySign.colors=c;flySign.SetTriangles(tri,0);flySign.RecalculateBounds();}
  // (from After the cars are drawn: RacerModeDraw.cs)
  void FlyDraw(RenderManager.CameraInfo info){if(!flyHas||flyAt==null||!menu)return;try{RmFly.Stage s=flyAt.S;float on=flyT<1f?flyT>.82f?RmFly.Flicker((flyT-.82f)*flyLong*1.1f,FxQ.Calm):0f:1f;if(on<=0f)return;Color tone=RmNeon.Tone;Vector3 side=new Vector3(s.Front.z,0f,-s.Front.x);
    for(int k=-1;k<=1;k+=2){Vector3 at=s.Face+s.Front*6.5f+side*(k*s.Wide*.33f)+Vector3.up*.6f;RmLights.Spot(at,s.Face+side*(k*s.Wide*.2f)+Vector3.up*(s.High*.6f)-at,tone,5.5f*on,Mathf.Min(80f,s.High+22f),74f,true);}RmLights.Point(s.Sign+s.Front*2.2f,tone,3.2f*on,Mathf.Max(12f,s.Letters*7f));
    Quaternion q=Quaternion.LookRotation(-s.Front);float w=RmNeon.Wide(flyName.ToUpperInvariant(),s.Letters);FxDraw.Put(FxDraw.Spot,FxDraw.Shine,s.Sign-s.Front*.25f,q,new Vector3(w*.85f,s.Letters*1.9f,1f),tone,1.1f,.34f*on);
    if(flySign==null)return;Texture2D t=RmNeon.Get(RmPiece.Letters);if(t==null)return;if(flyMat==null){Shader h=Shader.Find("Sprites/Default");if(h==null||!h.isSupported)return;flyMat=new Material(h){hideFlags=HideFlags.HideAndDontSave};}if(!ReferenceEquals(flyMat.mainTexture,t))flyMat.mainTexture=t;Color c=Color.Lerp(tone,Color.white,.35f)*(1.35f*on);c.a=Mathf.Clamp01(on*1.2f);flyMat.color=c;Graphics.DrawMesh(flySign,Matrix4x4.TRS(s.Sign,q,Vector3.one*s.Letters),flyMat,0,null,0,null,UnityEngine.Rendering.ShadowCastingMode.Off,false);}
   catch(Exception ex){if(flyErrors++<3)Debug.LogWarning("[RaceLab] Racer mode, the menu's sign: "+ex.Message);}}
  // On the way: where to.
  void FlyWords(){if(!Flying)return;float K=RmDraw.K,W=RmDraw.W,H=RmDraw.H,f=RmFly.Ease(flyT),rush=Mathf.Sin(Mathf.PI*f);float d=Mathf.Sqrt(W*W+H*H)*1.02f;RmDraw.Pic(new Rect((W-d)*.5f,(H-d)*.5f,d,d),RmPic.Streaks,new Color(.92f,.96f,1f,.22f*rush),Mathf.Floor(RaceFx.Clock*18f)*137f%360f+.01f,new Vector2(W*.5f,H*.5f));RmDraw.Tint(new Color(0f,0f,0f,.55f));
   float a=Mathf.Clamp01(flyT*6f),x=70f*K-(1f-a)*90f*K;string t=flyName.ToUpperInvariant();RmDraw.Fill(new Rect(x-20f*K,H-196f*K,6f*K,92f*K),2f*K,new Color(RmNeon.Tone.r,RmNeon.Tone.g,RmNeon.Tone.b,a));RmDraw.Big(new Rect(x,H-200f*K,W,70f*K),t,62f,new Color(1f,1f,1f,a));RmDraw.Text(new Rect(x,H-132f*K,W,28f*K),byPad?"Any button: straight there":"Any key: straight there",17f,new Color(.8f,.85f,.9f,a));}
 }
}
