using System;
using System.Collections.Generic;
using UnityEngine;
namespace CitiesStreetRacing {
 // Body kits (v9 2026-10-31; user: "add a way for racers to randomly have customizations like spoilers, engines out of
 // the hood, big wheels, custom bumpers and side skirts"). Each racer's car gets its own mix, picked from the car and its
 // model: a rear wing on struts, a supercharger and scoop through the bonnet, bigger wheels, a front splitter and rear
 // diffuser, side skirts. The parts fit the model - its size and tyres (VehicleInfoGen), the height of its boot and
 // bonnet read off its mesh once - and are drawn with the car every frame (RaceFx), near the camera only.
 // v14 (2026-11-02; user: "more ways to improve the body kits randomly generated on to the racers, like making the parts
 // look better, more triangles for better and smoother modeling"): modelled, not boxes - smooth surfaces (shared vertices,
 // smoothed normals) made by sweeping profiles along paths and turning them round an axis, and styles per car:
 //  wings      a GT wing (a real aerofoil, a gurney flap, swan-neck struts, shaped end plates), a twin-element wing, a
 //             duck-tail lip
 //  bonnet     a rounded supercharger with velocity-stack trumpets and a belt pulley, or a smooth bonnet scoop
 //  wheels     48-sided tyres with rounded shoulders, deep-dish rims, five-spoke, ten-spoke, mesh or turbofan centres
 //  splitter   with canards at its corners; the diffuser with curved strakes; rounded side skirts with a winglet
 //  exhausts   (new) one, two or four tips out of the back, chrome with a dark bore
 // and a specular material where the game has one (chrome shines, carbon a little, rubber not).
 public static partial class RacerKits {
  public static volatile bool On=true;public static volatile int Chance=60; // panel: body kits, racers that have one (%)
  [Flags] public enum Part {None=0,Wing=1,Blower=2,Wheels=4,Splitter=8,Skirts=16,Exhaust=32}
  // The parts a car gets (the same every time for the same seed): wings on three in four kitted cars, a supercharger on
  // one in six, big wheels on one in three, splitters and skirts on half; v14 exhaust tips on half (from bits the others
  // don't use: every car keeps the parts it had).
  public static Part PartsFor(int seed,int chance){uint h=unchecked((uint)seed*2654435761u);h^=h>>15;h=unchecked(h*2246822519u);h^=h>>13;
   if(h%100u>=(uint)Mathf.Clamp(chance,0,100))return Part.None;uint r=h/100u;Part p=Part.None;
   if(r%4u!=0u)p|=Part.Wing;r/=4u;if(r%6u==0u)p|=Part.Blower;r/=6u;if(r%3u==0u)p|=Part.Wheels;r/=3u;if(r%2u==0u)p|=Part.Splitter;r/=2u;if(r%2u==0u)p|=Part.Skirts;r/=2u;
   if(p==Part.None)p=Part.Splitter;if(r%2u==0u)p|=Part.Exhaust;return p;}
  sealed class Fit {public float Front,Rear,HalfW,Deck,Hood;public Vector4[] Tyres;}
  static readonly Dictionary<VehicleInfo,Fit> fits=new Dictionary<VehicleInfo,Fit>();
  static readonly Dictionary<ushort,float> spin=new Dictionary<ushort,float>();static readonly Dictionary<ushort,Vector3> lastAt=new Dictionary<ushort,Vector3>();
  static Mesh[] wings,blowers,wheels;static Mesh splitter,diffuser,skirts,skirtBar,exhaust;static Material mat;static MaterialPropertyBlock props;static bool failed,specular;
  static readonly Color Carbon=new Color(.07f,.07f,.08f),Chrome=new Color(.8f,.81f,.84f),Rubber=new Color(.035f,.035f,.035f),Bore=new Color(.02f,.02f,.02f);
  public static void Clear(){fits.Clear();spin.Clear();lastAt.Clear();shed.Clear();Shed.Clear();rides.Clear();loose.Clear();ClearOwn();}
  // v16: the parts a crushed car has lost, by how far its nose, its tail and its worse side have folded (m) - v17: by
  // the one rule for it, CrumpleRules.Lost (the thresholds are there; its bits are Part's).
  public static Part Lost(Part parts,float nose,float tail,float side){return (Part)(CrumpleRules.Lost((int)parts,nose,tail,side)&63);}
  // (v17 the bonnet part of this car's kit is the scoop, not the blower: the one pick for the drawing and for the words)
  internal static bool Scoop(ushort car){uint h=unchecked((uint)car*2246822519u);h^=h>>13;return (h/12u)%2u==1u;}
  // v17 what the popup over the car says as a part goes (torn: CrumpleRules.Lost's bits, those new this moment; one
  // popup, the biggest part first; "": none).
  public static string Gone(int torn,bool scoop){return (torn&CrumpleRules.Wing)!=0?"WING GONE!":(torn&CrumpleRules.Blower)!=0?(scoop?"SCOOP GONE!":"BLOWER GONE!"):(torn&CrumpleRules.SplitFront)!=0?"SPLITTER GONE!":(torn&CrumpleRules.SplitRear)!=0?"DIFFUSER GONE!":(torn&CrumpleRules.Exhaust)!=0?"EXHAUST GONE!":(torn&CrumpleRules.Skirts)!=0?"SKIRTS GONE!":"";}
  // what each car drawn so far had lost when last drawn (Lost's bits; 64 the front splitter, 128 the diffuser), and the
  // parts that have just come off: where, and how fast the car was going (RaceFx throws a burst of bits there)
  static readonly Dictionary<ushort,int> shed=new Dictionary<ushort,int>();internal static readonly List<KeyValuePair<Vector3,Vector3>> Shed=new List<KeyValuePair<Vector3,Vector3>>();
  static void Off(Matrix4x4 m,float x,float y,float z,Vector3 vel){if(Shed.Count<32)Shed.Add(new KeyValuePair<Vector3,Vector3>(m.MultiplyPoint3x4(new Vector3(x,y,z)),vel));}
  // How far the dents have moved the panel a part is bolted to - it rides it until it comes off. A part as wide as the
  // car goes by where across its width the panel has gone furthest, and never sideways.
  static Vector3 Ride(ushort car,ushort model,float x,float y,float z,float halfW){Vector3 best=Crumple.Shift(car,model,new Vector3(x,y,z));if(halfW<=0f)return best;
   for(int s=-1;s<=1;s+=2){Vector3 o=Crumple.Shift(car,model,new Vector3(s*halfW*.6f,y,z));if(o.sqrMagnitude>best.sqrMagnitude)best=o;}best.x=0f;return best;}
  // v17: where each of a car's parts rides, worked out once each time its dents are pressed again (Crumple.Stamp: the
  // number of the fit it is drawn with; 0 - no dents drawn, nothing moves), not every frame
  sealed class Rides {public int Stamp;public Vector3 Wing,Blower;public float Split,Diff;public readonly Vector3[] Tips=new Vector3[4];}
  static readonly Dictionary<ushort,Rides> rides=new Dictionary<ushort,Rides>();static readonly Rides still=new Rides();static readonly float[] tipX=new float[4];
  // v17 parts that really come off: torn from a crushed end a part flies off, bounces along the road and lies there for
  // half a minute before it shrinks away. Only seen: nothing runs into it, the engine knows nothing of it. 24 at most
  // (the oldest makes room). Pos: the middle of the part; Road: the road's height under it; Half: how high its middle
  // lies over the road when it lies flat.
  sealed class Loose {public Mesh Mesh;public bool Two;public Color C0,C1;public VehicleInfo Of;public RmBuild B;public float S0,S1,Road,Half,Age,Asked;public Vector3 Scale,Centre,Pos,Vel,Spin;public Quaternion Rot;public bool Still;}
  static readonly List<Loose> loose=new List<Loose>();const int MaxLoose=24;const float LooseLife=30f;
  // at: the part's matrix as it was drawn on the car (its turn and scale given again); kick: how it leaves, in the car's axes (m/s)
  static void Fly(Mesh mesh,Matrix4x4 at,Quaternion rot,Vector3 scale,Color c0,float s0,Color c1,float s1,Vector3 carry,Vector3 kick,float road){if(mesh==null)return;if(loose.Count>=MaxLoose)loose.RemoveAt(0);Bounds b=mesh.bounds;
   loose.Add(new Loose{Of=inkOf,B=inkB,Mesh=mesh,Two=mesh.subMeshCount>1,C0=c0,S0=s0,C1=c1,S1=s1,Scale=scale,Centre=b.center,Pos=at.MultiplyPoint3x4(b.center),Rot=rot,Vel=carry+rot*kick+UnityEngine.Random.insideUnitSphere*.8f,Spin=UnityEngine.Random.onUnitSphere*(3f+5f*UnityEngine.Random.value),Road=road,Half=Math.Max(.02f,Math.Abs(b.extents.y*scale.y))});}
  // Unity thread, every frame (RaceFx.Update): the loose parts move on (dt s - 0 while the game is paused) and are drawn.
  internal static void Loosed(float dt){if(loose.Count==0)return;if(failed||mat==null){loose.Clear();return;}
   try{for(int i=loose.Count-1;i>=0;i--){Loose l=loose[i];
     if(dt>0f){l.Age+=dt;if(l.Age>=LooseLife){loose.RemoveAt(i);continue;}
      if(!l.Still){
       // the road under it, asked three times a second as it goes (a slope, a bridge's deck): lower is believed - off
       // the side of a bridge it falls - a step up of more than 1.5 m isn't: that is a road over this one
       if(l.Age>=l.Asked){l.Asked=l.Age+.3f;try{float g=CityDrama.PedestrianRoutes.Ground(new Vector3(l.Pos.x,l.Road,l.Pos.z),l.Road);if(g<l.Road+1.5f)l.Road=g;}catch(Exception){}}
       l.Still=CrumpleRules.Loose(ref l.Pos,ref l.Vel,ref l.Spin,l.Road+l.Half,dt);if(!(l.Pos.sqrMagnitude<1e12f)){loose.RemoveAt(i);continue;}
       float w=l.Spin.magnitude;if(w>.01f)l.Rot=Quaternion.AngleAxis(w*Mathf.Rad2Deg*Math.Min(dt,.05f),l.Spin/w)*l.Rot;}
      // down on the road it settles flat, whichever way up it came down
      if(l.Pos.y<=l.Road+l.Half+.02f){Vector3 up=l.Rot*Vector3.up;if(Math.Abs(up.y)<.9999f)l.Rot=Quaternion.Slerp(l.Rot,Quaternion.FromToRotation(up,up.y>=0f?Vector3.up:Vector3.down)*l.Rot,Mathf.Clamp01(8f*dt));}}
     Matrix4x4 m=Matrix4x4.TRS(l.Pos,l.Rot,l.Scale*Mathf.Clamp((LooseLife-l.Age)/1.5f,.01f,1f))*Matrix4x4.TRS(-l.Centre,Quaternion.identity,Vector3.one);inkOf=l.Of;inkB=l.B;Put(l.Mesh,0,m,l.C0,l.S0);if(l.Two)Put(l.Mesh,1,m,l.C1,l.S1);}}
   catch(Exception ex){loose.Clear();Debug.LogError("[StreetRacing] Body kits, loose parts: "+ex);}}

  static readonly float[] tipY=new float[4],tipZ=new float[4];static readonly Vector3[] tipAt=new Vector3[4];static ushort tipCar;static int tipN;
  // v22 where this car's kit tips end, right after it was drawn (RaceFx.Update: Draw, then Jets); 0: it has none.
  internal static int Tips(ushort car,VehicleInfo info,Vector3[] into){if(car!=tipCar||tipN==0)return 0;for(int i=0;i<tipN;i++)into[i]=tipAt[i];int n=tipN;tipN=0;return n;}
  // Unity thread (RaceFx.Update): this racer's parts, on the car as it's drawn.
  internal static void Draw(ushort car,ref Vehicle v,Vector3 pos,Quaternion rot){
   if(failed||!On)return;VehicleInfo info=v.Info;if(info==null)return;Part parts=PartsFor(car*31+info.m_prefabDataIndex,Chance);if(parts==Part.None)return;
   // v16: what was bolted to a crushed end has come off (by how far the end has folded - Crumple.Level, whatever depth
   // dents are drawn at), in a burst of bits the moment it goes (a car first seen without them, or dents switched on
   // again: no burst)
   bool dents=Crumple.On;float left=dents?Crumple.Level(car,2):0f,right=dents?Crumple.Level(car,3):0f,nose=dents?Crumple.Level(car,0):0f,tail=dents?Crumple.Level(car,1):0f,side=Math.Max(left,right);bool bent=nose>0f||tail>0f||side>0f;ushort model=v.m_infoIndex;
   int off=CrumpleRules.Lost((int)parts,nose,tail,side),before=0;Part gone=(Part)(off&63);bool noSplit=(off&CrumpleRules.SplitFront)!=0,noDiff=(off&CrumpleRules.SplitRear)!=0,known=dents&&shed.TryGetValue(car,out before);if(dents&&(!known||before!=off)){if(shed.Count>512)shed.Clear();shed[car]=off;}int torn=known?off&~before:0;parts&=~gone;
   try{BuildOwn();Seen_ eye=SeenOf(info,false);if(eye==null)return;/* (its model is still being read: the kit is on in a moment) */Fit f=FitOf(info);Matrix4x4 m=Matrix4x4.TRS(pos,rot,Vector3.one);float width=f.HalfW*2f,len=f.Front-f.Rear;
    Color paint=CrumpleRules.Soot(info.m_vehicleAI.GetColor(car,ref v,InfoManager.InfoMode.None,InfoManager.SubInfoMode.Default),Crumple.Burnt(car,model));paint.a=2f;inkOf=info;inkB=null;/* (v17: as sooty as the car, if it has burnt) */uint h=unchecked((uint)car*2246822519u);h^=h>>13;
    int wingStyle=(int)(h%3u),wheelStyle=(int)((h/3u)%4u),bonnetStyle=Scoop(car)?1:0,tips=new[]{1,2,2,4}[(int)((h/24u)%4u)];bool carbonWing=((h/96u)&1u)==0u,carbonSkirts=((h/192u)&1u)==0u;
    for(int i=0;i<tips;i++){float x=tips==1?f.HalfW*.55f:tips==2?(i==0?-1f:1f)*f.HalfW*.55f:(i<2?-1f:1f)*f.HalfW*.55f+(i%2==0?-.06f:.06f);if(tips==2&&((h>>5)&1u)==0u)x=(i==0?-.09f:.09f)+f.HalfW*.5f;tipX[i]=x;tipY[i]=Mathf.Clamp(eye.S.Low(true,x)+.02f,.14f,.62f);tipZ[i]=Math.Min(f.Rear+.35f,eye.S.End(true,x,tipY[i]+.05f)+.01f);}LampSpots ports=CarPorts.Of(info);if(ports.Seen&&(parts&Part.Exhaust)!=0){tips=Math.Min(4,ports.Pipe.Length);for(int i=0;i<tips;i++){tipX[i]=ports.Pipe[i].x;tipY[i]=ports.Pipe[i].y;tipZ[i]=ports.Pipe[i].z;}}
    // (v16: each part that is still on rides the panel under it as the dents move it - Ride; v17: worked out once a fit)
    int stamp=bent?Crumple.Stamp(car,model):0;Rides rd=still;
    if(stamp!=0&&(!rides.TryGetValue(car,out rd)||rd.Stamp!=stamp)){if(rides.Count>512)rides.Clear();rd=new Rides{Stamp=stamp,Wing=Ride(car,model,0f,f.Deck,f.Rear+.1f,f.HalfW),Blower=Ride(car,model,0f,f.Hood-.05f,f.Front-len*.24f,0f),Split=Ride(car,model,0f,.25f,f.Front-.05f,f.HalfW).z,Diff=Ride(car,model,0f,.25f,f.Rear+.05f,f.HalfW).z};
     for(int i=0;i<tips;i++)rd.Tips[i]=Ride(car,model,tipX[i],tipY[i],tipZ[i]+.05f,0f);rides[car]=rd;}
    Quaternion none=Quaternion.identity;Vector3 skirtScale=new Vector3(1f,1f,len*.48f),one=Vector3.one;Fitted_ wing=(parts&Part.Wing)!=0||(torn&(int)Part.Wing)!=0?FittedOf(RmKitBook.Wing,wingStyle+1,0,info,eye,null,false):null,blow=(parts&Part.Blower)!=0||(torn&(int)Part.Blower)!=0?FittedOf(RmKitBook.Hood,bonnetStyle==1?1:2,0,info,eye,null,false):null,split=null,fins=null,diff=null,sills=(parts&Part.Skirts)!=0?FittedOf(RmKitBook.Sides,2,0,info,eye,null,false):null;if((parts&Part.Splitter)!=0||(torn&192)!=0){split=FittedOf(RmKitBook.Lip,2,0,info,eye,null,false);fins=FittedOf(RmKitBook.Lip,2,1,info,eye,null,false);diff=FittedOf(RmKitBook.Lip,2,2,info,eye,null,false);}Vector3 blowerAt=(blow!=null?blow.At:Vector3.zero)+rd.Blower;
    Matrix4x4 wingAt=m*Matrix4x4.TRS((wing!=null?wing.At:Vector3.zero)+rd.Wing,none,one),splitAt=m*Matrix4x4.TRS((split!=null?split.At:Vector3.zero)+new Vector3(0f,0f,rd.Split),none,one),diffAt=m*Matrix4x4.TRS((diff!=null?diff.At:Vector3.zero)+new Vector3(0f,0f,rd.Diff),none,one);
    if(torn!=0){Vector3 vel=v.GetLastFrameVelocity()/CarPhysics.StepSeconds;if((torn&(int)Part.Wing)!=0)Off(m,0f,f.Deck+.15f,f.Rear+.2f,vel);if((torn&(int)Part.Exhaust)!=0)Off(m,0f,.32f,f.Rear,vel);if((torn&(int)Part.Blower)!=0)Off(m,0f,f.Hood+.1f,f.Front-len*.24f,vel);
     if((torn&(int)Part.Skirts)!=0)Off(m,left>right?-f.HalfW:f.HalfW,.2f,(f.Front+f.Rear)*.5f,vel);if((torn&64)!=0)Off(m,0f,.15f,f.Front,vel);if((torn&128)!=0)Off(m,0f,.15f,f.Rear,vel);
     // v17: and the part itself flies off from where it sat - up and away from the end it was on, on with the car a
     // little - to bounce along the road and lie there (Loosed); a popup over the car says what went
     try{Vector3 carry=Vector3.ClampMagnitude(vel,12f);float road=pos.y;string pop=Gone(torn,bonnetStyle==1);if(pop.Length>0)Popups.Add(car,pop,3);
     if((torn&(int)Part.Wing)!=0)if(wing!=null)Fly(wing.M,wingAt,rot,one,carbonWing?Carbon:paint,.35f,Carbon,0f,carry,new Vector3(0f,3.5f,-1.5f),road);
     if((torn&(int)Part.Blower)!=0&&blow!=null)Fly(blow.M,m*Matrix4x4.TRS(blowerAt,none,Vector3.one),rot,Vector3.one,bonnetStyle==0?Chrome:paint,bonnetStyle==0?1f:.35f,Carbon,.2f,carry,new Vector3(0f,4f,1f),road);
     if((torn&64)!=0&&split!=null)Fly(split.M,splitAt,rot,one,Carbon,.3f,Carbon,0f,carry,new Vector3(0f,1f,3f),road);if((torn&128)!=0&&diff!=null)Fly(diff.M,diffAt,rot,one,Carbon,.3f,Carbon,0f,carry,new Vector3(0f,.8f,-2f),road);
     if((torn&(int)Part.Exhaust)!=0)for(int i=0;i<tips;i++)Fly(exhaust,m*Matrix4x4.TRS(new Vector3(tipX[i],tipY[i],tipZ[i]+.02f)+rd.Tips[i],none,Vector3.one),rot,Vector3.one,Chrome,1f,Bore,0f,carry,new Vector3(0f,1.5f,-2.5f),road);
     if((torn&(int)Part.Skirts)!=0)for(int s=-1;s<=1;s+=2)Fly(skirtBar,m*Matrix4x4.TRS(new Vector3(s*(eye.S.Half+.015f),eye.S.SillLow+.05f,(f.Front+f.Rear)*.5f),none,skirtScale),rot,skirtScale,carbonSkirts?Carbon:paint,.35f,Carbon,0f,carry,new Vector3(s*1.8f,1.5f,0f),road);}
     catch(Exception ex){loose.Clear();Debug.LogError("[StreetRacing] Body kits, a part coming off: "+ex);}} // (the kits themselves go on)
    if((parts&Part.Wing)!=0&&wing!=null)Put(wing.M,0,wingAt,carbonWing?Carbon:paint,.35f);
    if((parts&Part.Blower)!=0&&blow!=null){Matrix4x4 b=m*Matrix4x4.TRS(blowerAt+new Vector3(0f,bonnetStyle==0?.004f*Mathf.Sin(Time.time*55f):0f,0f),none,Vector3.one); // a blower shakes at idle
     Mesh bm=blow.M;Put(bm,0,b,bonnetStyle==0?Chrome:paint,bonnetStyle==0?1f:.35f);Put(bm,1,b,Carbon,.2f);}
    if((parts&Part.Splitter)!=0){if(!noSplit&&split!=null){Put(split.M,0,splitAt,Carbon,.3f);if(fins!=null)Put(fins.M,0,m*Matrix4x4.TRS(fins.At+new Vector3(0f,0f,rd.Split),none,one),Carbon,.3f);}if(!noDiff&&diff!=null)Put(diff.M,0,diffAt,Carbon,.3f);}
    if((parts&Part.Skirts)!=0&&sills!=null)Put(sills.M,0,m*Matrix4x4.TRS(sills.At,none,one),carbonSkirts?Carbon:paint,.35f);
    if((parts&Part.Exhaust)!=0){tipCar=car;tipN=tips;}if((parts&Part.Exhaust)!=0)for(int i=0;i<tips;i++){tipAt[i]=new Vector3(tipX[i],tipY[i],tipZ[i]-.06f)+rd.Tips[i];Matrix4x4 e=m*Matrix4x4.TRS(new Vector3(tipX[i],tipY[i],tipZ[i]+.02f)+rd.Tips[i],none,Vector3.one);Put(exhaust,0,e,Chrome,1f);Put(exhaust,1,e,Bore,0f);}
    if((parts&Part.Wheels)!=0&&f.Tyres!=null&&f.Tyres.Length>0){
     // turned by how far the car really moved since the last frame (whatever the game speed)
     float turn,r0=Math.Max(.25f,f.Tyres[0].w)*1.18f;spin.TryGetValue(car,out turn);Vector3 was;if(lastAt.TryGetValue(car,out was)){float moved=Vector3.Dot(pos-was,rot*Vector3.forward);if(Math.Abs(moved)<5f)turn=Mathf.Repeat(turn+moved/r0,Mathf.PI*2f);}
     lastAt[car]=pos;spin[car]=turn;if(spin.Count>512){spin.Clear();lastAt.Clear();}Mesh wm=wheels[wheelStyle];
     foreach(Vector4 t in f.Tyres){float r=Math.Max(.25f,t.w)*1.18f,sit=Math.Abs(t.x)+.06f;int wi=WheelOf(eye.S,t);if(wi>=0)WheelAt(eye.S,wi,.177f,1.16f,out r,out sit);float outward=Mathf.Sign(t.x);Quaternion face=outward<0f?Quaternion.Euler(0f,180f,0f)*Quaternion.Euler(-turn*Mathf.Rad2Deg,0f,0f):Quaternion.Euler(turn*Mathf.Rad2Deg,0f,0f); /* the rim's face out on both sides */ Matrix4x4 w=m*Matrix4x4.TRS(new Vector3(outward*sit,t.y+r-t.w,t.z),face,new Vector3(.34f,r,r));Put(wm,0,w,Rubber,0f);Put(wm,1,w,Chrome,1f);}}}
   catch(Exception ex){failed=true;Debug.LogError("[StreetRacing] Body kits: "+ex);}}
  internal static void Dark(Mesh mesh,Matrix4x4 m){if(failed)return;try{if(mat==null)Build();}catch(Exception){failed=true;return;}Put(mesh,0,m,new Color(.03f,.03f,.035f),.05f);} // (behind a panel that has come off: RacerModePanels.cs)
  // v34: whose paint a color with an alpha over 1 is (CarPaint).
  static VehicleInfo inkOf;static RmBuild inkB;
  static void Put(Mesh mesh,int sub,Matrix4x4 m,Color c,float shine){if(c.a>1.5f&&CarPaint.Draw(inkOf,inkB,mesh,sub,m,ref c,0,null,true))return;props.Clear();props.SetColor("_Color",c);if(specular){props.SetColor("_SpecColor",new Color(shine,shine,shine,1f));props.SetFloat("_Shininess",Mathf.Lerp(.08f,.6f,shine));}Graphics.DrawMesh(mesh,m,mat,0,null,sub,props);}

  // Where the parts go on this model: its ends, half width, the boot lid's and the bonnet's height (the highest point of
  // the mesh over the back 15% and over the bonnet), its tyres. A mesh that can't be read: proportions of its size.
  static Fit FitOf(VehicleInfo info){Fit f;if(fits.TryGetValue(info,out f))return f;f=new Fit();
   Vector3 size=info.m_generatedInfo!=null?info.m_generatedInfo.m_size:new Vector3(1.8f,1.4f,4.4f);f.Front=size.z*.5f;f.Rear=-size.z*.5f;f.HalfW=size.x*.5f;f.Deck=size.y*.62f;f.Hood=size.y*.55f;
   try{Mesh mesh=info.m_mesh;if(mesh!=null&&mesh.isReadable){Vector3[] vs=mesh.vertices;float minZ=float.MaxValue,maxZ=float.MinValue,maxX=0f;
     foreach(Vector3 p in vs){if(p.z<minZ)minZ=p.z;if(p.z>maxZ)maxZ=p.z;if(Math.Abs(p.x)>maxX)maxX=Math.Abs(p.x);}float len=maxZ-minZ,deck=0f,hood=0f;
     if(len>1.5f){foreach(Vector3 p in vs){if(p.z<minZ+.15f*len)deck=Math.Max(deck,p.y);else if(p.z>maxZ-.32f*len&&p.z<maxZ-.08f*len)hood=Math.Max(hood,p.y);}
      f.Front=maxZ;f.Rear=minZ;f.HalfW=Mathf.Clamp(maxX,.6f,1.6f);if(deck>.3f)f.Deck=deck;if(hood>.3f)f.Hood=hood;}}}
   catch(Exception){} // as above: its size
   f.Tyres=info.m_generatedInfo!=null?info.m_generatedInfo.m_tyres:null;fits[info]=f;return f;}

  // ---- the parts, built once (unit sizes, scaled to each car) ----
  static Shader PickShader(){foreach(string n in new[]{"Legacy Shaders/Specular","Specular","Diffuse","Standard"}){Shader s=Shader.Find(n);if(s!=null){specular=n.Contains("Specular");return s;}}return null;}
  static void Build(){mat=new Material(PickShader());props=new MaterialPropertyBlock();Quaternion none=Quaternion.identity;
   wings=new[]{GtWing(),TwinWing(),Ducktail()};blowers=new[]{Supercharger(),Scoop()};wheels=new[]{WheelMesh(0),WheelMesh(1),WheelMesh(2),WheelMesh(3)};
   // the front splitter: a plate under the front bumper, a lip turned down at its edge, and two canards a side
   MeshMaker k=new MeshMaker(1);k.Loft(0,Rounded(new Vector2(.5f,.012f),.008f,3),Line(new Vector3(0f,.1f,-.1f),new Vector3(0f,.1f,.19f),4),Vector3.up,true);
   for(int s=-1;s<=1;s+=2)for(int i=0;i<2;i++)k.Loft(0,Rounded(new Vector2(.08f,.006f),.004f,2),Line(new Vector3(s*.5f,.24f+.07f*i,.0f),new Vector3(s*.5f,.27f+.07f*i,.12f),2),Vector3.up,true);
   splitter=k.Make();
   // the rear diffuser: a plate and five strakes curving up to the back
   k=new MeshMaker(1);k.Loft(0,Rounded(new Vector2(.44f,.01f),.006f,3),Line(new Vector3(0f,.14f,.1f),new Vector3(0f,.2f,-.2f),4),Vector3.up,true);
   for(int i=0;i<5;i++){float x=-.32f+.16f*i;k.Loft(0,Rounded(new Vector2(.008f,.04f),.006f,2),Curve(new Vector3(x,.1f,.12f),new Vector3(x,.1f,-.06f),new Vector3(x,.17f,-.2f),8),Vector3.up,true);}
   diffuser=k.Make();
   // side skirts: a rounded bar along each sill, a small winglet at the back
   k=new MeshMaker(1);for(int s=-1;s<=1;s+=2){k.Loft(0,Rounded(new Vector2(.025f,.075f),.02f,4),Line(new Vector3(s*.5f,0f,.5f),new Vector3(s*.5f,0f,-.5f),6),Vector3.up,true);
    k.Loft(0,Rounded(new Vector2(.03f,.006f),.004f,2),Line(new Vector3(s*.54f,.06f,-.4f),new Vector3(s*.54f,.1f,-.5f),2),Vector3.up,true);}
   skirts=k.Make();
   // (v17 one bar of them by itself, along its own middle: what flies off when the skirts go)
   k=new MeshMaker(1);k.Loft(0,Rounded(new Vector2(.025f,.075f),.02f,4),Line(new Vector3(0f,0f,.5f),new Vector3(0f,0f,-.5f),6),Vector3.up,true);skirtBar=k.Make();
   // an exhaust tip: a chrome tube with a rolled lip (0), its dark bore (1), along -z
   k=new MeshMaker(2);k.Lathe(0,new[]{new Vector2(.042f,.06f),new Vector2(.045f,0f),new Vector2(.05f,-.01f),new Vector2(.046f,-.02f),new Vector2(.038f,-.012f)},Vector3.back,24,false);
   k.Lathe(1,new[]{new Vector2(.038f,-.012f),new Vector2(.036f,.05f),new Vector2(0f,.05f)},Vector3.back,24,false);exhaust=k.Make();}

  // a GT wing on the boot lid (y 0), 1 m wide: an aerofoil set at 8 degrees with a gurney flap, swan-neck struts holding
  // it from above, shaped end plates
  static Mesh GtWing(){MeshMaker k=new MeshMaker(1);
   k.Loft(0,Aerofoil(.34f,.13f,-.04f,14),Line(new Vector3(-.5f,0f,0f),new Vector3(.5f,0f,0f),6),Vector3.up,true,new Vector3(0f,.32f,-.02f),Quaternion.Euler(8f,0f,0f)); // its tail up 8 degrees
   k.Loft(0,Rounded(new Vector2(.004f,.02f),.002f,2),Line(new Vector3(-.49f,.385f,-.355f),new Vector3(.49f,.385f,-.355f),2),Vector3.up,true); // the gurney on the tail's top edge
   for(int s=-1;s<=1;s+=2){k.Tube(0,Curve(new Vector3(s*.3f,0f,-.04f),new Vector3(s*.3f,.5f,-.05f),new Vector3(s*.3f,.37f,-.16f),12),.017f,12,true); // swan neck: up from the lid, over and down onto the wing's top
    k.Loft(0,Rounded(new Vector2(.006f,.12f),.03f,3),Line(new Vector3(s*.505f,.35f,.04f),new Vector3(s*.505f,.36f,-.42f),5),Vector3.up,true);}
   return k.Make();}
  // a twin-element wing on two straight struts: the main plane and a steeper flap over its trailing edge
  static Mesh TwinWing(){MeshMaker k=new MeshMaker(1);
   k.Loft(0,Aerofoil(.3f,.12f,-.035f,12),Line(new Vector3(-.5f,0f,0f),new Vector3(.5f,0f,0f),6),Vector3.up,true,new Vector3(0f,.27f,.02f),Quaternion.Euler(6f,0f,0f));
   k.Loft(0,Aerofoil(.17f,.1f,-.03f,10),Line(new Vector3(-.5f,0f,0f),new Vector3(.5f,0f,0f),6),Vector3.up,true,new Vector3(0f,.31f,-.25f),Quaternion.Euler(24f,0f,0f)); // the flap over the main plane's tail, steeper
   for(int s=-1;s<=1;s+=2){k.Loft(0,Rounded(new Vector2(.012f,.04f),.01f,3),Line(new Vector3(s*.28f,0f,-.1f),new Vector3(s*.28f,.27f,-.14f),4),Vector3.forward,true);
    k.Loft(0,Rounded(new Vector2(.006f,.13f),.03f,3),Line(new Vector3(s*.505f,.3f,.05f),new Vector3(s*.505f,.33f,-.44f),5),Vector3.up,true);}
   return k.Make();}
  // a duck-tail: a smooth lip rising off the boot lid's edge
  static Mesh Ducktail(){MeshMaker k=new MeshMaker(1);Vector2[] lip={new Vector2(.06f,-.005f),new Vector2(0f,.0f),new Vector2(-.05f,.02f),new Vector2(-.1f,.05f),new Vector2(-.13f,.065f),new Vector2(-.12f,.05f),new Vector2(-.07f,.022f),new Vector2(0f,-.012f),new Vector2(.06f,-.018f)};
   k.LoftZY(0,lip,-.5f,.5f,8);return k.Make();}
  // the supercharger: a rounded blower case (0, chrome), six velocity-stack trumpets on top and a belt pulley at the front
  // (1, dark)
  static Mesh Supercharger(){MeshMaker k=new MeshMaker(2);
   k.Loft(0,Rounded(new Vector2(.19f,.12f),.06f,5),Line(new Vector3(0f,.11f,.27f),new Vector3(0f,.11f,-.27f),6),Vector3.up,true);
   for(int row=0;row<2;row++)for(int i=0;i<3;i++){Vector3 at=new Vector3(row==0?-.07f:.07f,.23f,-.14f+.14f*i);
    k.Lathe(row==0&&i==1?1:0,new[]{new Vector2(.032f,0f),new Vector2(.032f,.05f),new Vector2(.038f,.08f),new Vector2(.052f,.1f),new Vector2(.056f,.105f),new Vector2(.048f,.103f),new Vector2(.03f,.09f)},Vector3.up,20,false,at);}
   k.Lathe(1,new[]{new Vector2(0f,-.02f),new Vector2(.07f,-.02f),new Vector2(.075f,0f),new Vector2(.07f,.02f),new Vector2(0f,.02f)},Vector3.forward,24,false,new Vector3(0f,.1f,.3f));
   return k.Make();}
  // a bonnet scoop: a smooth hump (0, the car's paint) with a dark mouth (1)
  static Mesh Scoop(){MeshMaker k=new MeshMaker(2);int n=8;List<Vector3> path=new List<Vector3>();List<float> sc=new List<float>();
   for(int i=0;i<=n;i++){float t=i/(float)n;path.Add(new Vector3(0f,0f,.3f-.6f*t));sc.Add(Mathf.Sin(Mathf.PI*Mathf.Pow(t,.6f))*.9f+.1f);}
   k.Loft(0,Hump(.22f,.11f,14),path.ToArray(),Vector3.up,true,Vector3.zero,Quaternion.identity,sc.ToArray());
   k.Loft(1,Rounded(new Vector2(.16f,.05f),.03f,3),Line(new Vector3(0f,.07f,.28f),new Vector3(0f,.07f,.24f),1),Vector3.up,true);return k.Make();}
  // a wheel on the x axis, radius 1, from x -0.5 to 0.5 (outer face at +x): a tyre (0) turned round its profile - beads,
  // rounded shoulders, the tread - and the rim (1): a deep dish, its lip and a centre of the style's own
  static Mesh WheelMesh(int style){MeshMaker k=new MeshMaker(2);
   k.Lathe(0,new[]{new Vector2(.64f,.5f),new Vector2(.8f,.52f),new Vector2(.93f,.5f),new Vector2(.985f,.43f),new Vector2(1f,.3f),new Vector2(1f,-.3f),new Vector2(.985f,-.43f),new Vector2(.93f,-.5f),new Vector2(.8f,-.52f),new Vector2(.64f,-.5f)},Vector3.right,48,false);
   k.Lathe(1,new[]{new Vector2(.6f,.2f),new Vector2(.62f,.47f),new Vector2(.66f,.52f)},Vector3.right,48,false); // the lip and the dish, seen from outside (v22: they faced into the tyre, so the wheel was a hole with spokes)
   k.Lathe(0,new[]{new Vector2(0f,.2f),new Vector2(.6f,.2f)},Vector3.right,48,false); // the dark behind the spokes
   k.Lathe(1,new[]{new Vector2(0f,.42f),new Vector2(.08f,.42f),new Vector2(.12f,.38f),new Vector2(.14f,.3f)},Vector3.right,24,false); // the hub cap
   Vector3 face=new Vector3(.32f,0f,0f);
   switch(style){
    case 0:for(int i=0;i<5;i++){Quaternion q=Quaternion.AngleAxis(i*72f,Vector3.right);k.Tube(1,new[]{face+q*new Vector3(0f,.13f,0f),face+q*new Vector3(.06f,.36f,0f),face+q*new Vector3(.12f,.6f,0f)},.045f,8,true,true);}break; // five-spoke
    case 1:for(int i=0;i<10;i++){Quaternion q=Quaternion.AngleAxis(i*36f,Vector3.right);k.Tube(1,new[]{face+q*new Vector3(0f,.13f,0f),face+q*new Vector3(.08f,.38f,.03f),face+q*new Vector3(.14f,.6f,0f)},.022f,6,true,true);}break; // ten-spoke
    case 2:for(int i=0;i<16;i++){Quaternion q=Quaternion.AngleAxis(i*22.5f,Vector3.right);for(int s=-1;s<=1;s+=2)k.Tube(1,new[]{face+q*new Vector3(0f,.14f,0f),face+q*Quaternion.AngleAxis(s*11f,Vector3.right)*new Vector3(.07f,.38f,0f),face+q*Quaternion.AngleAxis(s*22f,Vector3.right)*new Vector3(.14f,.6f,0f)},.011f,5,true,true);}break; // mesh: crossing spokes
    default:k.Lathe(1,new[]{new Vector2(.14f,.33f),new Vector2(.58f,.28f),new Vector2(.6f,.22f)},Vector3.right,48,false); // a turbofan: a disc and twelve fan blades
     for(int i=0;i<12;i++){Quaternion q=Quaternion.AngleAxis(i*30f,Vector3.right);k.Loft(1,Rounded(new Vector2(.05f,.006f),.004f,2),new[]{face+q*new Vector3(.02f,.18f,0f),face+q*new Vector3(.03f,.56f,.06f)},q*Vector3.forward,true,Vector3.zero,Quaternion.identity,null,q*Quaternion.Euler(0f,0f,0f));}break;}
   return k.Make();}

  // ---- shapes ----
  // an aerofoil's section (cambered, a round nose, a fine tail), chord along -z from the leading edge at z=0, y up
  // (NACA-style thickness with cosine spacing; a negative camber turns it upside down: downforce)
  static Vector2[] Aerofoil(float chord,float thick,float camber,int n){List<Vector2> pts=new List<Vector2>();
   for(int i=0;i<n;i++){float x=.5f*(1f-Mathf.Cos(i/(float)n*Mathf.PI));pts.Add(new Vector2(x*chord,(Camber(x,camber)+Thick(x,thick))*chord));} // upper, leading edge to tail
   for(int i=n;i>0;i--){float x=.5f*(1f-Mathf.Cos(i/(float)n*Mathf.PI));pts.Add(new Vector2(x*chord,(Camber(x,camber)-Thick(x,thick))*chord));} // lower, tail to leading edge
   return pts.ToArray();}
  static float Thick(float x,float t){return 5f*t*(.2969f*Mathf.Sqrt(x)-.126f*x-.3516f*x*x+.2843f*x*x*x-.1015f*x*x*x*x);}
  static float Camber(float x,float m){return m*4f*x*(1f-x);}
  // a rounded rectangle (half sizes, corner radius, points per corner), across x and up y
  static Vector2[] Rounded(Vector2 half,float radius,int per){radius=Math.Min(radius,Math.Min(half.x,half.y));List<Vector2> p=new List<Vector2>();
   Vector2[] centres={new Vector2(half.x-radius,half.y-radius),new Vector2(-half.x+radius,half.y-radius),new Vector2(-half.x+radius,-half.y+radius),new Vector2(half.x-radius,-half.y+radius)};
   for(int c=0;c<4;c++)for(int i=0;i<=per;i++){float a=(c*90f+i*90f/per)*Mathf.Deg2Rad;p.Add(centres[c]+new Vector2(Mathf.Cos(a),Mathf.Sin(a))*radius);}return p.ToArray();}
  // a hump's section: a flat base and a smooth top, across x and up y
  static Vector2[] Hump(float half,float height,int n){List<Vector2> p=new List<Vector2>();for(int i=0;i<=n;i++){float t=i/(float)n,x=Mathf.Lerp(half,-half,t);p.Add(new Vector2(x,height*Mathf.Pow(Mathf.Max(0f,Mathf.Sin(Mathf.PI*t)),.7f)));} /* (the sine of pi is a hair under 0, and a root of that no number: the scoop had a point nowhere) */return p.ToArray();}
  static Vector3[] Line(Vector3 a,Vector3 b,int segs){Vector3[] p=new Vector3[segs+1];for(int i=0;i<=segs;i++)p[i]=Vector3.Lerp(a,b,i/(float)segs);return p;}
  static Vector3[] Curve(Vector3 a,Vector3 c,Vector3 b,int segs){Vector3[] p=new Vector3[segs+1];for(int i=0;i<=segs;i++){float t=i/(float)segs;p[i]=(1-t)*(1-t)*a+2*(1-t)*t*c+t*t*b;}return p;}
 }

 // Meshes made of quads, triangles and boxes (flat, each face turned to face its `outward` side), and v14 smooth surfaces
 // whose rings share their vertices: lofts (a section swept along a path), lathes (a profile turned round an axis) and
 // tubes. Normals: flat faces keep theirs; the smooth ones are recomputed from their shared vertices.
 sealed class MeshMaker {
  readonly List<Vector3> v=new List<Vector3>(),n=new List<Vector3>();readonly List<Vector2> uv=new List<Vector2>();readonly List<int>[] tris;readonly List<int> smooth=new List<int>();
  public MeshMaker(int subs){tris=new List<int>[subs];for(int i=0;i<subs;i++)tris[i]=new List<int>();}
  public int Count{get{return v.Count;}}
  public void Quad(int sub,Vector3 a,Vector3 b,Vector3 c,Vector3 d,Vector3 outward){Quad(sub,a,b,c,d,outward,Vector2.zero,Vector2.right,Vector2.one,Vector2.up);}
  public void Quad(int sub,Vector3 a,Vector3 b,Vector3 c,Vector3 d,Vector3 outward,Vector2 ua,Vector2 ub,Vector2 uc,Vector2 ud){
   if(Vector3.Dot(Vector3.Cross(b-a,c-a),outward)<0f){Vector3 t=b;b=d;d=t;Vector2 tu=ub;ub=ud;ud=tu;}
   int i=v.Count;v.Add(a);v.Add(b);v.Add(c);v.Add(d);Vector3 nn=outward.normalized;for(int k=0;k<4;k++)n.Add(nn);uv.Add(ua);uv.Add(ub);uv.Add(uc);uv.Add(ud);
   List<int> t2=tris[sub];t2.Add(i);t2.Add(i+1);t2.Add(i+2);t2.Add(i);t2.Add(i+2);t2.Add(i+3);}
  public void Tri(int sub,Vector3 a,Vector3 b,Vector3 c,Vector3 outward){if(Vector3.Dot(Vector3.Cross(b-a,c-a),outward)<0f){Vector3 t=b;b=c;c=t;}
   int i=v.Count;v.Add(a);v.Add(b);v.Add(c);Vector3 nn=outward.normalized;for(int k=0;k<3;k++){n.Add(nn);uv.Add(Vector2.zero);}List<int> t2=tris[sub];t2.Add(i);t2.Add(i+1);t2.Add(i+2);}
  // a box: centre c, half sizes h, turned by q
  public void Box(int sub,Vector3 c,Vector3 h,Quaternion q){Vector3 X=q*new Vector3(h.x,0,0),Y=q*new Vector3(0,h.y,0),Z=q*new Vector3(0,0,h.z);
   for(int ax=0;ax<3;ax++)for(int s=-1;s<=1;s+=2){Vector3 N=(ax==0?X:ax==1?Y:Z)*s,U=ax==0?Y:ax==1?Z:X,V=ax==0?Z:ax==1?X:Y,f=c+N;Quad(sub,f-U-V,f+U-V,f+U+V,f-U+V,N);}}
  // ---- smooth surfaces ----
  // a grid of rows x cols shared vertices (rows along the path, cols round the section, closed round), quads between
  // them; their normals come from the faces round each vertex (RecalculateNormals at Make)
  void Grid(int sub,Vector3[,] p,bool closed){int rows=p.GetLength(0),cols=p.GetLength(1),i0=v.Count;
   for(int r=0;r<rows;r++)for(int c=0;c<cols;c++){v.Add(p[r,c]);n.Add(Vector3.up);uv.Add(new Vector2(c/(float)Math.Max(1,cols-1),r/(float)Math.Max(1,rows-1)));smooth.Add(v.Count-1);}
   List<int> t=tris[sub];int cc=closed?cols:cols-1;
   for(int r=0;r<rows-1;r++)for(int c=0;c<cc;c++){int a=i0+r*cols+c,b=i0+r*cols+(c+1)%cols,d=i0+(r+1)*cols+c,e=i0+(r+1)*cols+(c+1)%cols;t.Add(a);t.Add(d);t.Add(b);t.Add(b);t.Add(d);t.Add(e);}}
  // a flat cap over a ring of points (a fan from its centre), facing `outward`
  void Cap(int sub,Vector3[] ring,Vector3 outward){Vector3 c=Vector3.zero;foreach(Vector3 p in ring)c+=p;c/=ring.Length;for(int i=0;i<ring.Length;i++)Tri(sub,c,ring[i],ring[(i+1)%ring.Length],outward);}
  // (v22: a section that runs the other way round made a surface that faces inwards: only its far inside was drawn)
  static Vector2[] Clockwise(Vector2[] s){float a=0f;for(int i=0;i<s.Length;i++){Vector2 p=s[i],q=s[(i+1)%s.Length];a+=p.x*q.y-q.x*p.y;}if(a<=0f)return s;Vector2[] o=(Vector2[])s.Clone();Array.Reverse(o);return o;}
  // a section (x across, y up) swept along a path: `up` the section's up at the start, closed ends capped; the whole
  // thing placed at `at` turned by `turn`; `scale` per path point (a hump that rises and falls)
  public void Loft(int sub,Vector2[] section,Vector3[] path,Vector3 up,bool caps,Vector3 at=default(Vector3),Quaternion turn=default(Quaternion),float[] scale=null,Quaternion twist=default(Quaternion)){
   if(turn==default(Quaternion))turn=Quaternion.identity;section=Clockwise(section);int rows=path.Length,cols=section.Length;Vector3[,] g=new Vector3[rows,cols];
   for(int r=0;r<rows;r++){Vector3 fwd=(path[Math.Min(rows-1,r+1)]-path[Math.Max(0,r-1)]).normalized;if(fwd.sqrMagnitude<1e-6f)fwd=Vector3.forward;
    Vector3 u2=up-Vector3.Dot(up,fwd)*fwd;if(u2.sqrMagnitude<1e-6f)u2=Vector3.Cross(fwd,Vector3.right);u2.Normalize();Vector3 side=Vector3.Cross(u2,fwd).normalized;float s=scale!=null&&r<scale.Length?scale[r]:1f;
    for(int c=0;c<cols;c++){Vector2 q=section[c]*s;g[r,c]=at+turn*(path[r]+side*q.x+u2*q.y);}}
   Grid(sub,g,true);
   if(caps){Vector3[] a=new Vector3[cols],b=new Vector3[cols];for(int c=0;c<cols;c++){a[c]=g[0,c];b[c]=g[rows-1,c];}Cap(sub,a,turn*(path[0]-path[Math.Min(1,rows-1)]));Cap(sub,b,turn*(path[rows-1]-path[Math.Max(0,rows-2)]));}}
  // the duck-tail: a section in the y-z plane (x of the Vector2 = z, y = y) swept across x from x0 to x1
  public void LoftZY(int sub,Vector2[] section,float x0,float x1,int segs){int cols=section.Length;Vector3[,] g=new Vector3[segs+1,cols];
   for(int r=0;r<=segs;r++){float x=Mathf.Lerp(x0,x1,r/(float)segs);for(int c=0;c<cols;c++)g[r,c]=new Vector3(x,section[c].y,section[c].x);}
   Grid(sub,g,true);Vector3[] a=new Vector3[cols],b=new Vector3[cols];for(int c=0;c<cols;c++){a[c]=g[0,c];b[c]=g[segs,c];}Cap(sub,a,Vector3.left);Cap(sub,b,Vector3.right);}
  // a profile (x = radius, y = along the axis) turned round `axis` in `sides` steps, placed at `at`
  public void Lathe(int sub,Vector2[] profile,Vector3 axis,int sides,bool closedProfile,Vector3 at=default(Vector3)){axis.Normalize();Vector3 a=Vector3.Cross(axis,Mathf.Abs(axis.y)<.9f?Vector3.up:Vector3.right).normalized,b=Vector3.Cross(axis,a);
   Vector3[,] g=new Vector3[profile.Length,sides];for(int r=0;r<profile.Length;r++)for(int c=0;c<sides;c++){float ang=c*2f*Mathf.PI/sides;g[r,c]=at+axis*profile[r].y+(a*Mathf.Cos(ang)+b*Mathf.Sin(ang))*profile[r].x;}
   Grid(sub,g,true);}
  // a round tube of `radius` along a path, `sides` round, ends capped; tapered: thinner towards its end
  public void Tube(int sub,Vector3[] path,float radius,int sides,bool caps,bool tapered=false){Vector2[] ring=new Vector2[sides];for(int i=0;i<sides;i++){float ang=i*2f*Mathf.PI/sides;ring[i]=new Vector2(Mathf.Cos(ang),Mathf.Sin(ang))*radius;}
   float[] sc=null;if(tapered){sc=new float[path.Length];for(int i=0;i<path.Length;i++)sc[i]=Mathf.Lerp(1.15f,.7f,i/(float)Math.Max(1,path.Length-1));}
   Vector3 fwd=path[path.Length-1]-path[0],up=Math.Abs(Vector3.Dot(fwd.normalized,Vector3.up))>.9f?Vector3.forward:Vector3.up;Loft(sub,ring,path,up,caps,Vector3.zero,Quaternion.identity,sc);}
  // v25: all of it turned about, front to back; every point from one on moved.
  public void About(){for(int i=0;i<v.Count;i++){v[i]=new Vector3(-v[i].x,v[i].y,-v[i].z);n[i]=new Vector3(-n[i].x,n[i].y,-n[i].z);}}
  public void Each(int from,Func<Vector3,Vector3> f){for(int i=from;i<v.Count;i++)v[i]=f(v[i]);}
  public void Put(Vector3[] p){for(int i=0;i<v.Count&&i<p.Length;i++)v[i]=p[i];}
  // Nothing further from the x axis than this (what stands over a rim is cut round along it).
  public void Within(float r){for(int i=0;i<v.Count;i++){Vector3 p=v[i];float d=Mathf.Sqrt(p.y*p.y+p.z*p.z);if(d>r){p.y*=r/d;p.z*=r/d;v[i]=p;}}}
  public Vector3[] Points{get{return v.ToArray();}}public int[] Of(int sub){return tris[sub].ToArray();}
  public Mesh Make(){Mesh m=new Mesh();m.SetVertices(v);m.SetNormals(n);m.SetUVs(0,uv);m.subMeshCount=tris.Length;for(int i=0;i<tris.Length;i++)m.SetTriangles(tris[i],i);
   if(smooth.Count>0){Vector3[] flat=n.ToArray();m.RecalculateNormals();Vector3[] all=m.normals;HashSet<int> sm=new HashSet<int>(smooth);for(int i=0;i<all.Length;i++)if(!sm.Contains(i))all[i]=flat[i];m.normals=all;} // the smooth surfaces get their own normals; the flat faces keep theirs
   Body_(m,v.Count);m.RecalculateBounds();return m;}
  // (the car shader takes the number of the wheel from a point's color: these are all body)
  internal static void Body_(Mesh m,int n){Color32[] c=new Color32[n];Vector4[] t=new Vector4[n];for(int i=0;i<n;i++){c[i]=new Color32(0,0,255,255);t[i]=new Vector4(1f,0f,0f,1f);}m.colors32=c;m.tangents=t;}
 }
}
