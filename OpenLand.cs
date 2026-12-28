using System;
using System.Collections.Generic;
using UnityEngine;
namespace CitiesStreetRacing {
 // The player off the road in a Race maker race (v22). A course is a strip: beside it a car met an unseen wall a few metres past the kerb,
 // so a racer in the player's seat could look at the open field inside a bend and not cross it, while the rivals do.
 // Now, where what lies past that wall is open land (or another road), the player drives on over it: the ground is the city's own, houses, trees,
 // heavy posts and water stop him, and where he comes back to the course - never past the next checkpoint - he has gained what he gained.
 // One of these a race, on the simulation thread. The land is asked for through ICutLand: made up in the tests.
 public sealed class OpenLand:IRoad {
  ICutLand land;public readonly RaceCourse K;public bool Off,Missed;public float LeftS,Time,Gone; // Off: he is out there; LeftS: where he left the course; Time, Gone: how long and how far so far; Missed: the next checkpoint is behind him, not taken
  public readonly List<Vector3> Trail=new List<Vector3>(); // a point every 4 m of the way he takes
  Vector3 free,last;bool haveFree;int tick;public float BackS; // BackS: where he came back, the last time
  public OpenLand(ICutLand land,RaceCourse k){this.land=land;K=k;}
  public void Reset(){Off=Missed=haveFree=false;Trail.Clear();Time=Gone=0f;}

  internal void Afresh(ICutLand now){land=now;} // (cars park and leave: read again each time he turns off)

  // ---- the ground out there, for the car's wheels ----
  float High(float x,float z,out byte what){float y;what=land.At(x,z,out y);return y;}
  public void Ground(Vector3 p,int hint,out float height,out float grip,out float water,out bool loose){RaceCourse.LastShape=0f;byte what,b;float a=High(p.x,p.z,out what),c=High(p.x+.7f,p.z+.4f,out b),d=High(p.x-.7f,p.z-.4f,out b);height=(a+c+d)/3f; /* (a kerb is a short ramp, not a step) */
   float wet=Mathf.Clamp01(RaceDriver.Wet);loose=what!=1;water=loose?0f:wet;grip=loose?RaceCourse.GrassGrip*(1f-.2f*wet):1f;}
  public void Surface(Vector3 p,int hint,out float height,out float grip){float w;bool l;Ground(p,hint,out height,out grip,out w,out l);}
  public float GradeAlong(int hint,Vector3 fw){byte b;float a=High(last.x-fw.x*2f,last.z-fw.z*2f,out b),c=High(last.x+fw.x*2f,last.z+fw.z*2f,out b);return Mathf.Clamp((c-a)*.25f,-RaceCourse.MaxGrade,RaceCourse.MaxGrade);}

  // Is the car at the edge of the course, on its way out, with open land beyond? (Not off a bridge, a raised road or out of a tunnel.)
  public bool Leaves(CarSetup c,CarState st){int h=st.Hint;float s,lat,frac;K.Project(st.Pos,ref h,out s,out lat,out frac);int h1=Math.Min(K.Count-1,h+1);if(K.Tunnel[h]||K.Tunnel[h1]||K.Raised[h]||K.Raised[h1]||K.Deck[h]||K.Deck[h1])return false;
   float side=lat<0f?-1f:1f;Vector3 r=Vector3.Lerp(K.R[h],K.R[h1],frac)*side;r.y=0f;r.Normalize();float outward=Vector3.Dot(st.Velocity,r);if(outward<.4f)return false;
   float reach=Math.Abs(Vector3.Dot(st.Fw,r))*c.HalfLength+Math.Abs(Vector3.Dot(st.Rt,r))*c.HalfWidth;if(Math.Abs(lat)+reach<K.WallSideAt(h,frac,lat)-.4f-outward*.05f)return false; /* (his corner is about to meet the wall) */
   for(float o=1f;o<reach+3f;o+=1f){float y;if(land.At(st.Pos.x+r.x*o,st.Pos.z+r.z*o,out y)==2||Math.Abs(y-st.Y)>1.6f)return false;}LeftS=s;return true;}
  // Out: from here on Move drives.
  public void Leave(CarState st){Off=true;Missed=false;haveFree=false;Trail.Clear();Trail.Add(st.Pos);last=st.Pos;Time=Gone=0f;tick=0;}
  // One piece of a step of the car out there; the hardest knock (m/s) comes back.
  public float Move(CarSetup c,CarState st,float dt){last=st.Pos;CarPhysics.Step(c,st,this,dt);Time+=dt;float hit=Stop(c,st);Vector3 d=st.Pos-Trail[Trail.Count-1];d.y=0f;Gone+=Flat(st.Pos-last);if(d.sqrMagnitude>16f&&Trail.Count<400)Trail.Add(new Vector3(st.Pos.x,st.Y,st.Pos.z));return hit;}
  static float Flat(Vector3 v){return Mathf.Sqrt(v.x*v.x+v.z*v.z);}
  bool Shut(Vector3 p,Vector3 v){float y,y2;if(land.At(p.x,p.z,out y)==2)return true;float u=Flat(v);if(u<.3f)return false;v/=u;byte b=land.At(p.x+v.x*1.5f,p.z+v.z*1.5f,out y2);return b!=2&&Math.Abs(y2-y)>1.15f;} // (a bank steeper than about 37 degrees is a wall)
  // What stands out there: back to the last free place, the speed into it gone, along it kept.
  float Stop(CarSetup c,CarState st){Vector3 v=st.Velocity;if(!Shut(st.Pos,v)){free=st.Pos;haveFree=true;return 0f;}if(!haveFree)return 0f; /* (it began beside a street tree, say: it only has to get away) */
   Vector3 n=Vector3.zero;for(int q=0;q<8;q++){float a=q*Mathf.PI*.25f;Vector3 w=new Vector3(Mathf.Sin(a),0f,Mathf.Cos(a));float y;if(land.At(free.x+w.x*1.6f,free.z+w.z*1.6f,out y)==2)n-=w;}
   if(n.sqrMagnitude<.01f)n=-v;n.y=0f;if(n.sqrMagnitude<1e-6f)n=-st.Fw;n.Normalize();st.Pos=new Vector3(free.x,st.Pos.y,free.z);float into=-Vector3.Dot(v,n);if(into<=0f)return 0f;
   Vector3 along=v+n*into;Vector3 imp=(n*(into*1.15f)-along*.06f)*c.Mass;RaceDriver.Apply(c,st,Vector3.zero,imp);RaceDriver.LastWallNormal=n;RaceDriver.LastWallCorner=st.Fw*(Vector3.Dot(st.Fw,n)<0f?1f:-1f)*c.HalfLength*.95f;st.Knock=Math.Max(st.Knock,into);return into;}

  // How far he may come back at most: up to the next checkpoint (and the finish).
  float Limit{get{float s=K.FinishAt<1e8f?K.FinishAt:K.S[K.Count-1];for(int i=0;i<K.Checkpoints.Length;i++)if(K.Checkpoints[i]>LeftS+.5f){s=Math.Min(s,K.Checkpoints[i]);break;}return s+5f;}}
  // Now and then: is he on the course again, and where? hint, s, lat: his place on it.
  public bool Back(CarState st,out int hint,out float s,out float lat){hint=0;s=lat=0f;if((tick++&7)!=0)return false;float limit=Limit,best=1e9f;int at=-1,past=-1;float bestPast=1e9f;int from=K.At(st.Hint,LeftS-90f),to=K.At(from,Math.Min(limit+300f,LeftS+1100f));
   for(int i=from;i<to;i++){float dx=K.C[i].x-st.Pos.x,dz=K.C[i].z-st.Pos.z,d=dx*dx+dz*dz;if(K.S[i]<=limit){if(d<best){best=d;at=i;}}else if(d<bestPast){bestPast=d;past=i;}}
   if(past>=0&&bestPast<K.Pave[past]*K.Pave[past])Missed=true;if(at<0)return false;float frac;hint=at;Project(st.Pos,ref hint,out s,out lat,out frac);if(s>limit||Math.Abs(lat)>K.Pave[hint]-.3f||Math.Abs(K.C[hint].y-st.Y)>1.6f)return false;
   if(Time<.4f)return false;BackS=s;Off=false;Missed=false;Trail.Add(new Vector3(st.Pos.x,st.Y,st.Pos.z));return true;}
  // (from the nearest point: the course's own Project walks along it from its hint, and may stop half way round a bend)
  void Project(Vector3 p,ref int k,out float s,out float lat,out float frac){K.Project(p,ref k,out s,out lat,out frac);}
  // Nothing of the course anywhere near: he is lost.
  public bool Lost(CarState st){return Flat(st.Pos-K.C[Mathf.Clamp(st.Hint,0,K.Count-1)])>900f;}
 }
 public static partial class RaceEngine {
  static OpenLand open;static ushort openCar;static int openBad;static bool openTold;
  // The player's car for one piece of a step, when it is off its course (false: it is on it, drive as ever).
  static bool Astray(EngineCar e,float dt,out float hit){hit=0f;DriverState d=e.Driver;if(d.Finished||e.Course.CutFrom!=null||e.Course.Fenced){if(d.Away)Home(e);return false;}if(!d.Away&&(!ShortcutWork.On&&!e.Course.JokerRace||openBad>=5||e.State.Air||e.State.Reverse||d.Launch>0f))return false;
   try{if(open==null||openCar!=e.Id||open.K!=e.Course){if(d.Away)Home(e);open=new OpenLand(new ShortcutLand(true),e.Course);openCar=e.Id;}CarState st=e.State;
    if(!d.Away){if(!open.Leaves(e.Setup,st))return false;open.Leave(st);d.Away=true;openTold=false;}
    hit=open.Move(e.Setup,st,dt);int h;float s,lat;if(open.Missed&&!openTold){openTold=true;Popups.Add(e.Id,"MISSED A CHECKPOINT: PRESS R",3);}
    if(open.Back(st,out h,out s,out lat)){float ds=s-d.S;d.Away=false;st.Hint=h;d.S=s;d.Lat=lat;d.ProgressS=s;d.MemBin=-1;e.LastLapS=-1f;CameBack(e,open,ds);open.Afresh(new ShortcutLand(true));}
    return true;}
   catch(Exception ex){if(openBad++<5)Debug.LogWarning("[RaceLab] Off the road: "+ex);if(d.Away)Home(e);return false;}}
  static void Home(EngineCar e){e.Driver.Away=false;if(open!=null)open.Reset();}
  // He is back on the course.
  static void CameBack(EngineCar e,OpenLand o,float ds){if(o.Gone>6f)RaceMud.Leave(e.Id,new Vector3(e.State.Pos.x,e.State.Y,e.State.Pos.z),e.State.Velocity,Now);float won=ds-o.Gone;if(won>15f&&o.Time>.8f)Popups.Add(e.Id,"SHORTCUT  "+Mathf.RoundToInt(won/5f)*5+" m",2);if(JokerRules.Went(e.Course,o.LeftS,o.BackS))Joked(e);else if(won>5f&&!e.Course.NoMemory)RaceLearn.Came(e.Course,e.Main,o.LeftS,o.BackS,o.Trail,o.Time);}
  internal static void OpenClear(){open=null;openCar=0;openBad=0;}
 }
}
