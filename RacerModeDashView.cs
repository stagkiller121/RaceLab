using System;
using System.Collections.Generic;
using UnityEngine;
namespace CitiesStreetRacing {
 // v25, 44: a view from the driver's seat with working gauges, and the same gauges on the hood. The rules and pictures (no Unity objects: VerifyV25Hall.cs).
 public static class RmDial {
  public const float Sweep=130f; // degrees to either side of straight up
  public static float Turn(float part){return Mathf.Lerp(-Sweep,Sweep,Mathf.Clamp01(RmMath.Ok(part)?part:0f))*Mathf.Deg2Rad;} // clockwise from up
  // A dial's face, n by n: marks at every label, four small ones between, the red part from `red` (0..1; 1: none), what it counts under the middle. See-through outside.
  public static Color32[] Face(int n,string[] labels,float red,string word,Color tone){Color32[] px=new Color32[n*n];int gaps=labels.Length-1;Color back=new Color(.035f,.042f,.055f),hot=new Color(1f,.2f,.13f),ink=new Color(.93f,.95f,.98f);
   for(int y=0;y<n;y++)for(int x=0;x<n;x++){float u=(x+.5f)/n*2f-1f,v=(y+.5f)/n*2f-1f,r=Mathf.Sqrt(u*u+v*v);if(r>1f){px[y*n+x]=new Color32(0,0,0,0);continue;}Color c=back*(1.35f-.5f*r);c.a=1f;float a=Mathf.Atan2(u,v)*Mathf.Rad2Deg,p=(a+Sweep)/(2f*Sweep),px1=2.4f/n;bool on=p>-.006f&&p<1.006f;
    if(r>.955f)c=Color.Lerp(c,new Color(.5f,.54f,.6f),Mathf.Clamp01((r-.955f)/px1));if(on){float mark=p*gaps*5f,near=Mathf.Round(mark),off=Math.Abs(mark-near)/(gaps*5f)*2f*Sweep*Mathf.Deg2Rad*r;bool big=((int)near)%5==0;float half=big?.016f:.008f,from=big?.78f:.84f;Color m=p>=red-.002f?hot:ink;if(r>from&&r<.925f)c=Color.Lerp(c,m,Mathf.Clamp01((half-off)/px1+.5f)*(big?1f:.7f));if(r>.925f&&r<.95f)c=Color.Lerp(c,p>=red?hot:tone,.85f);}
    for(int k=0;k<=gaps;k++){string s=labels[k];if(s.Length==0)continue;float t=Turn(k/(float)gaps),cx=Mathf.Sin(t)*.6f,cy=Mathf.Cos(t)*.6f,w=.12f*s.Length+.02f;if(Math.Abs(u-cx)<w&&Math.Abs(v-cy)<.12f){float i=SkinType.Line(s,u-cx,v-cy,w*2f,.17f);if(i>0f)c=Color.Lerp(c,k/(float)gaps>=red?hot:ink,i);}}
    if(word.Length>0&&Math.Abs(v+.36f)<.09f){float i=SkinType.Line(word,u,v+.36f,.8f,.12f);if(i>0f)c=Color.Lerp(c,tone,i*.9f);}c.a=Mathf.Clamp01((1f-r)/px1);px[y*n+x]=c;}return px;}
  public const string Signs="0123456789RN";
  // The characters of the gear and the speed in one row.
  public static Color32[] Digits(int w,int h){int n=Signs.Length;Color32[] px=new Color32[w*n*h];for(int k=0;k<n;k++)for(int y=0;y<h;y++)for(int x=0;x<w;x++){float i=SkinType.Ink(Signs[k],((x+.5f)/w-.1f)/.8f,((y+.5f)/h-.06f)/.88f);px[y*w*n+k*w+x]=new Color32(255,255,255,(byte)(255f*Mathf.Clamp01(i)));}return px;}
  // Full scale: the first round number above what the car can do.
  public static int Full(float top,bool mph){float t=top*(mph?2.23694f:3.6f)*1.16f;int step=mph?40:60,n=Mathf.Clamp(Mathf.CeilToInt(t/step),mph?3:3,mph?7:8);return n*step;}
  public static string[] Labels(int full,bool mph){int step=mph?20:full>300?60:30,n=full/step;string[] s=new string[n+1];for(int i=0;i<=n;i++)s[i]=n>8&&i%2==1?"":(i*step).ToString();return s; /* (every other one where they would touch) */}
  // Where the driver's eyes are, from the car's middle at the road. left: the seat is on the left.
  public static Vector3 Seat(Vector3 size,bool left){float y=Mathf.Clamp(size.y-.26f,.72f,2.7f),x=Mathf.Clamp(size.x*.19f,.2f,.5f),z=size.y>2f&&size.z>5.6f?size.z*.31f:-.02f*size.z;return new Vector3(left?-x:x,y,z);}
 }

 public sealed partial class RacerMode {
  bool inside; // the picture is taken from the car itself (RacerModeCamera.cs): bonnet, bumper or seat
  int Steps_{get{return RmMore.On(Mo.Dash)?5:4;}}
  static bool SeatLeft{get{SimulationManager s=SimulationManager.instance;return s==null||s.m_metaData==null||s.m_metaData.m_invertTraffic!=SimulationMetaData.MetaBool.True;}}
  Vector3 EyeAt(Vector3 size,bool bike){return view==2||view==4&&bike?bike?BikeEyes(size):new Vector3(0f,size.y+.12f,size.z*.08f):view==4?RmDial.Seat(size,SeatLeft):new Vector3(0f,size.y*.5f,size.z*.5f+.1f);}
  bool OwnHidden{get{return inside&&!lookBack&&!garage&&!BikeFallen&&(view==3||view==4&&!me.C.S.Bike);}}

  // ---- made once, and again for another car ----
  readonly List<UnityEngine.Object> dashMade=new List<UnityEngine.Object>();Mesh dashRoom,dashWheel,dashPod,dashSquare,dashNeedle,dashHood;Mesh[] dashSigns;Material dashDark,dashTrim,dashRim,dashPaint,dashInk,dashHand;Material[] dashFace;VehicleInfo dashFor;int dashFull,dashErrors;bool dashMph,dashLeft;float dashSpeed,dashRevs;MaterialPropertyBlock dashTint;
  T Kept<T>(T o) where T:UnityEngine.Object{dashMade.Add(o);return o;}
  Material DashMat(Shader s,Color c,int queue=-1){Material m=Kept(new Material(s){color=c});if(queue>0)m.renderQueue=queue;return m;}
  Texture2D DashPic(int w,int h,Color32[] px){Texture2D t=Kept(new Texture2D(w,h,TextureFormat.RGBA32,true){wrapMode=TextureWrapMode.Clamp,filterMode=FilterMode.Trilinear,anisoLevel=4});t.SetPixels32(px);t.Apply(true,true);return t;}
  static Mesh Flat_(Vector3[] v,Vector2[] u,int[] t){Mesh m=new Mesh{name="RaceLab dash",vertices=v,uv=u,triangles=t};m.RecalculateBounds();return m;}
  static Mesh Card(float x0,float x1,float y0,float y1,float u0,float u1){return Flat_(new[]{new Vector3(x0,y0,0f),new Vector3(x0,y1,0f),new Vector3(x1,y1,0f),new Vector3(x1,y0,0f)},new[]{new Vector2(u0,0f),new Vector2(u0,1f),new Vector2(u1,1f),new Vector2(u1,0f)},new[]{0,1,2,0,2,3});}
  void DashFree(){foreach(UnityEngine.Object o in dashMade)if(o!=null)Destroy(o);dashMade.Clear();dashFor=null;dashRoom=null;}
  void DashMake(){bool mph=Mph,left=SeatLeft;int full=RmDial.Full(me.C.S.Top,mph);if(dashFor==me.Info&&dashRoom!=null&&full==dashFull&&mph==dashMph&&left==dashLeft)return;DashFree();dashFor=me.Info;dashFull=full;dashMph=mph;dashLeft=left;Vector3 z=me.C.S.Size,eye=RmDial.Seat(z,left);Shader lit=Shader.Find("Diffuse")??Shader.Find("Standard"),flat=Shader.Find("Sprites/Default");if(flat==null)throw new Exception("no Sprites/Default");dashTint=new MaterialPropertyBlock();MapTint=Shader.PropertyToID("_Color");
   dashDark=DashMat(lit,new Color(.075f,.08f,.09f));dashTrim=DashMat(lit,new Color(.2f,.21f,.23f));dashRim=DashMat(lit,new Color(.05f,.05f,.055f));dashPaint=DashMat(lit,Color.gray);dashInk=DashMat(flat,Color.white,3004);dashHand=DashMat(flat,Color.white,3003);
   Color tone=new Color(.35f,.75f,1f);dashFace=new[]{DashMat(flat,Color.white,3001),DashMat(flat,Color.white,3001),DashMat(flat,Color.white,3001),DashMat(flat,Color.white,3001)};dashFace[0].mainTexture=DashPic(256,256,RmDial.Face(256,RmDial.Labels(full,mph),2f,mph?"MPH":"KMH",tone));dashFace[1].mainTexture=DashPic(256,256,RmDial.Face(256,new[]{"0","1","2","3","4","5","6","7","8"},.86f,"X1000",tone));dashFace[2].mainTexture=DashPic(128,128,RmDial.Face(128,new[]{"E","","F"},2f,"NITRO",new Color(.3f,.95f,.9f)));dashFace[3].mainTexture=DashPic(128,128,RmDial.Face(128,new[]{"C","","H"},.75f,"TEMP",new Color(1f,.7f,.3f)));
   dashSquare=Kept(Card(-1f,1f,-1f,1f,0f,1f));dashInk.mainTexture=DashPic(32*RmDial.Signs.Length,64,RmDial.Digits(32,64));dashSigns=new Mesh[RmDial.Signs.Length];for(int k=0;k<dashSigns.Length;k++)dashSigns[k]=Kept(Card(-.5f,.5f,-1f,1f,k/(float)dashSigns.Length,(k+1f)/dashSigns.Length));
   dashNeedle=Kept(Flat_(new[]{new Vector3(-.045f,-.16f,0f),new Vector3(-.016f,.84f,0f),new Vector3(.016f,.84f,0f),new Vector3(.045f,-.16f,0f)},new Vector2[4],new[]{0,1,2,0,2,3}));
   dashRoom=Kept(DashShape(z,eye).Make());dashWheel=Kept(WheelShape().Make());dashPod=Kept(PodShape().Make());dashHood=Kept(HoodMesh(z,eye));}
  static readonly Quaternion none=new Quaternion(0f,0f,0f,1f);
  // From the driver's eyes: the board, the hood over the gauges, the windscreen's posts and its upper edge.
  static MeshMaker DashShape(Vector3 z,Vector3 eye){float mid=-eye.x,half=z.x*.43f;MeshMaker m=new MeshMaker(2);
   m.Box(0,new Vector3(mid,-.375f,1.0f),new Vector3(half,.05f,.25f),RmMath.Axis(Vector3.right,.06f));m.Box(0,new Vector3(mid,-.575f,.86f),new Vector3(half,.17f,.09f),RmMath.Axis(Vector3.right,-.16f));m.Box(1,new Vector3(mid,-.43f,.745f),new Vector3(half*.98f,.006f,.012f),none);
   m.Box(0,new Vector3(0f,-.215f,.73f),new Vector3(.34f,.008f,.085f),RmMath.Axis(Vector3.right,.1f));for(int s=-1;s<=1;s+=2){m.Box(0,new Vector3(s*.345f,-.3f,.73f),new Vector3(.008f,.088f,.085f),RmMath.Axis(Vector3.forward,-s*.16f));/* the windscreen's posts, and the doors */m.Box(0,new Vector3(mid+s*(half+.03f),-.42f,.35f),new Vector3(.035f,.17f,.95f),none);m.Box(1,new Vector3(mid+s*(half+.03f),-.247f,.35f),new Vector3(.03f,.004f,.95f),none);m.Box(0,new Vector3(mid+s*half*.93f,.46f,.1f),new Vector3(.03f,.025f,.6f),none);m.Box(0,new Vector3(mid+s*half*.97f,.07f,.9f),new Vector3(.022f,.47f,.03f),RmMath.Axis(Vector3.right,-.42f)*RmMath.Axis(Vector3.forward,s*.14f));for(int k=0;k<2;k++)m.Box(1,new Vector3(mid+s*(half*.55f+k*.0f)*(k==0?1f:.28f),-.47f,.742f),new Vector3(.055f,.024f,.008f),none);}
   m.Box(0,new Vector3(mid,.46f,.66f),new Vector3(half,.025f,.08f),none);return m;}
  static MeshMaker WheelShape(){MeshMaker w=new MeshMaker(2);const int N=28;for(int i=0;i<N;i++){float a=(i+.5f)/N*Mathf.PI*2f;w.Box(0,new Vector3(Mathf.Sin(a)*.205f,Mathf.Cos(a)*.205f,0f),new Vector3(.205f*Mathf.PI/N*1.06f,.0135f,.0135f),RmMath.Axis(Vector3.forward,-a));}for(int k=0;k<3;k++){float a=Mathf.PI*(.5f+k*.5f);w.Box(1,new Vector3(Mathf.Sin(a)*.115f,Mathf.Cos(a)*.115f,.008f),new Vector3(.016f,.095f,.005f),RmMath.Axis(Vector3.forward,-a));}w.Box(0,new Vector3(0f,0f,.004f),new Vector3(.045f,.045f,.012f),none);w.Box(1,new Vector3(0f,.219f,0f),new Vector3(.008f,.004f,.0145f),none);return w;}
  static MeshMaker PodShape(){MeshMaker d=new MeshMaker(2);d.Box(0,new Vector3(0f,-.31f,.705f),new Vector3(.34f,.09f,.02f),none);d.Box(1,new Vector3(0f,-.219f,.70f),new Vector3(.34f,.003f,.024f),none);d.Box(0,new Vector3(0f,-.46f,.73f),new Vector3(.025f,.08f,.015f),none);return d;}
  // What is seen of the car's own hood from the seat: a gentle curve from the windscreen to the nose, in its paint.
  static Mesh HoodMesh(Vector3 z,Vector3 eye){Vector3[] v;int[] t;HoodShape(z,eye,out v,out t);Mesh m=Flat_(v,new Vector2[v.Length],t);m.RecalculateNormals();return m;}
  static void HoodShape(Vector3 z,Vector3 eye,out Vector3[] v,out int[] tris){const int A=8,B=8;float from=eye.z+1.05f,to=Mathf.Max(from+.35f,z.z*.5f-.06f),high=eye.y-.4f,low=Mathf.Min(high-.05f,z.y*.5f+.02f),w=z.x*.45f;v=new Vector3[(A+1)*(B+1)];List<int> t=new List<int>();for(int j=0;j<=B;j++)for(int i=0;i<=A;i++){float a=i/(float)A*2f-1f,b=j/(float)B,wide=w*(1f-.1f*b*b);v[j*(A+1)+i]=new Vector3(a*wide,Mathf.Lerp(high,low,b*b*.7f+b*.3f)-.09f*a*a*a*a-.02f*a*a+(Math.Abs(a)<.6f&&Math.Abs(a)>.4f?.012f:0f),Mathf.Lerp(from,to,b));}
   for(int j=0;j<B;j++)for(int i=0;i<A;i++){int p=j*(A+1)+i;t.Add(p);t.Add(p+A+1);t.Add(p+1);t.Add(p+1);t.Add(p+A+1);t.Add(p+A+2);}tris=t.ToArray();}
  static void Lay(Mesh m,Matrix4x4 at,Material a,Material b){Graphics.DrawMesh(m,at,a,0,null,0,null,false,true);if(b!=null&&m.subMeshCount>1)Graphics.DrawMesh(m,at,b,0,null,1,null,false,true);}
  void Dial(Matrix4x4 at,int face,float x,float y,float r,float part){Matrix4x4 d=at*Matrix4x4.TRS(new Vector3(x,y,.682f),Quaternion.identity,new Vector3(r,r,1f));Graphics.DrawMesh(dashSquare,d,dashFace[face],0,null,0,null,false,false);dashTint.SetColor(MapTint,new Color(1f,.36f,.16f,1f));Graphics.DrawMesh(dashNeedle,at*Matrix4x4.TRS(new Vector3(x,y,.680f),RmMath.Axis(Vector3.forward,-RmDial.Turn(part)),new Vector3(r,r,1f)),dashHand,0,null,0,dashTint,false,false);}
  int MapTint;
  void Sign(Matrix4x4 at,int k,float x,float y,float h,Color c){dashTint.SetColor(MapTint,c);Graphics.DrawMesh(dashSigns[k],at*Matrix4x4.TRS(new Vector3(x,y,.679f),Quaternion.identity,new Vector3(h,h,1f)),dashInk,0,null,0,dashTint,false,false);}
  partial void OnDraw_Dash(RenderManager.CameraInfo info){if(!inside||lookBack||garage||menu||BikeFallen||view!=2&&view!=4||dashErrors>=4||!RmMore.On(Mo.Dash))return;try{DashMake();RmCar c=me.C;bool seat=view==4&&!c.S.Bike;Quaternion q;Vector3 p=Pose(me,out q);Vector3 eye=p+q*EyeAt(c.S.Size,c.S.Bike);if(!RmMath.Ok(eye)||!RmMath.Ok(q.x+q.y+q.z+q.w))return;Matrix4x4 at=Matrix4x4.TRS(eye,q,Vector3.one);
    if(seat){Lay(dashRoom,at,dashDark,dashTrim);Lay(dashWheel,at*Matrix4x4.TRS(new Vector3(0f,-.368f,.53f),RmMath.Axis(Vector3.right,.32f)*RmMath.Axis(Vector3.forward,-Mathf.Clamp(c.SteerNow,-1f,1f)*2f),Vector3.one),dashRim,dashTrim);if(c.S.Size.y<2f||c.S.Size.z<5.6f){dashPaint.color=PaintOf(me);Lay(dashHood,Matrix4x4.TRS(p,q,Vector3.one),dashPaint,null);}}else Lay(dashPod,at,dashDark,dashTrim);
    float dt=Mathf.Clamp(Time.deltaTime,0f,.1f),v=c.Speed*(dashMph?2.23694f:3.6f);dashSpeed=Mathf.Lerp(dashSpeed,v/dashFull,RmMath.Smooth(14f,dt));dashRevs=Mathf.Lerp(dashRevs,me.Off?0f:.9f*Mathf.Clamp01(c.Rpm),RmMath.Smooth(18f,dt));Dial(at,1,-.082f,-.305f,.077f,dashRevs);Dial(at,0,.082f,-.305f,.077f,dashSpeed);Dial(at,2,-.285f,-.325f,.04f,c.Meter);Dial(at,3,.285f,-.325f,.04f,me.Off?.12f:.3f+.55f*Mathf.Clamp01(c.Damage)+.1f*Mathf.Clamp01(c.Boost));
    int n=Mathf.Clamp(Mathf.RoundToInt(v),0,999);Color ink=new Color(1f,1f,1f,.95f);for(int k=0,rest=n;k<3;k++,rest/=10){if(k>0&&rest==0)break;Sign(at,rest%10,.082f+.0145f*(1-k),-.349f,.0125f,ink);}Sign(at,c.Reverse?10:me.Off?11:Mathf.Clamp(c.Gear,1,9),0f,-.345f,.02f,c.Reverse?new Color(1f,.4f,.3f):HudGold);}catch(Exception ex){if(++dashErrors<=4)Debug.LogWarning("[RaceLab] Racer mode, the dashboard: "+ex);}}
  partial void OnFrame_Dash(float dt){if(view==4&&!RmMore.On(Mo.Dash))view=0;}
  partial void OnLeave_Dash(){DashFree();inside=false;HallLeave();}
  partial void HallLeave(); // (RacerModeHall.cs)
 }
}
