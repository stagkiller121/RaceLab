using System;
using System.Collections.Generic;
using UnityEngine;
namespace CitiesStreetRacing {
 // v25, the sounds (user: "Add all of the sounds"): 15 a blower that whines (the turbo's whistle and its blow-off are v22's: RacerModeHorn.cs), an engine that
 // sounds shut when the throttle is; 16 walls that answer (tunnels, bridges, tall houses on both sides); 17 pitch and side of what
 // goes by; 18 a crowd. All of it made in code, as every sound of the mod. The numbers and the making (no engine calls):
 public static class RmNoises {
  public const int Rate=22050;const float Sound=343f;
  // What the pitch is times, for somebody at `ear` moving at ev, of something at `at` moving at v.
  public static float Bend(Vector3 ear,Vector3 ev,Vector3 at,Vector3 v){Vector3 d=at-ear;float l=d.magnitude;if(!(l>.5f))return 1f;d/=l;float k=(Sound+Mathf.Clamp(Vector3.Dot(ev,d),-120f,120f))/(Sound+Mathf.Clamp(Vector3.Dot(v,d),-120f,120f));return Mathf.Clamp(k,.6f,1.6f);}
  // Which ear hears it: -1 left, 1 right; in between when it is close by.
  public static float Side(Vector3 ear,Vector3 right,Vector3 at){Vector3 d=at-ear;d.y=0f;float l=d.magnitude;return l<.5f?0f:Mathf.Clamp(Vector3.Dot(d,right)/l,-1f,1f)*Mathf.Clamp01(l/9f)*.75f;}
  // How much the walls answer (0-1). left, right: is there a high wall within some metres; over: a bridge or a deck.
  public static float Walls(bool tunnel,bool over,bool left,bool right){return tunnel?1f:over?.75f:left&&right?.5f:left||right?.14f:0f;}
  static void Level(float[] d,float to){float m=.001f;foreach(float x in d)m=Math.Max(m,Math.Abs(x));for(int i=0;i<d.Length;i++)d[i]*=to/m;}
  // A loop without a click: its end faded into its start.
  static float[] Loop(float[] d){int f=Rate/8,n=d.Length-f;float[] o=new float[n];for(int i=0;i<n;i++)o[i]=i<f?d[n+i]*(1f-i/(float)f)+d[i]*(i/(float)f):d[i];return o;}
  public static float[] Whine(){float[] d=new float[Rate];for(int i=0;i<d.Length;i++){float t=i/(float)Rate;d[i]=.5f*Mathf.Sin(2f*Mathf.PI*880f*t)+.4f*Mathf.Sin(2f*Mathf.PI*1320f*t)+.2f*Mathf.Sin(2f*Mathf.PI*2640f*t)*(1f+.4f*Mathf.Sin(2f*Mathf.PI*22f*t));}Level(d,.6f);return d;}
  public static float[] Water(){int n=(int)(Rate*1.3f);float[] d=new float[n];System.Random r=new System.Random(21);float a=0f,b=0f;for(int i=0;i<n;i++){float w=(float)r.NextDouble()*2f-1f;a+=(w-a)*.45f;b+=(a-b)*.03f;d[i]=(a-b)*(.8f+.2f*(float)r.NextDouble());}d=Loop(d);Level(d,.7f);return d;}
  // Many throats: each its own pitch and time, a rough tone through two bands of a mouth. rise: it goes up (a cheer) or down (a groan).
  // (made at half the rate and doubled: a voice has nothing up there, and it is half the work)
  static float[] Throats(int seed,float seconds,int many,float rise,Func<float,float> shape,float open){const float half=Rate*.5f;int n=(int)(half*seconds);float[] d=new float[n];System.Random r=new System.Random(seed);uint z=(uint)seed*2654435761u|1u;for(int k=0;k<many;k++){float hz=(k%3==0?250f:140f)*(.8f+.5f*(float)r.NextDouble()),late=(float)r.NextDouble()*.18f,sway=3f+4f*(float)r.NextDouble(),loud=.4f+.6f*(float)r.NextDouble(),p=(float)r.NextDouble(),y1=0f,y2=0f,z1=0f,z2=0f,f1=(480f+260f*(float)r.NextDouble())*open,f2=(1050f+500f*(float)r.NextDouble())*open;
    float c1=2f*.94f*Mathf.Cos(2f*Mathf.PI*f1/half),c2=2f*.92f*Mathf.Cos(2f*Mathf.PI*f2/half),step=0f,a0=0f;for(int i=(int)(late*n);i<n;i++){if((i&31)==0||step==0f){float x=Mathf.Max(0f,i/(float)n-late);step=hz*(1f+rise*x+.03f*Mathf.Sin(sway*2f*Mathf.PI*i/half))/half;a0=loud*shape(x);}p+=step;if(p>=1f)p-=1f;z^=z<<13;z^=z>>17;z^=z<<5;float s=(p<.12f?1f:-.136f)+((z&65535u)/65535f-.5f)*.35f;float a=s+c1*y1-.8836f*y2;y2=y1;y1=a;float b=s+c2*z1-.8464f*z2;z2=z1;z1=b;d[i]+=(a*.05f+b*.035f)*a0;}}
   float[] o=new float[n*2];for(int i=0;i<n;i++){o[2*i]=d[i];o[2*i+1]=i+1<n?(d[i]+d[i+1])*.5f:d[i];}Level(o,.85f);return o;}
  public static float[] Cheer(int seed){return Throats(seed,2.4f,22,.35f,x=>Mathf.Clamp01(x*9f)*Mathf.Pow(Mathf.Clamp01(1f-x),1.3f),1.05f);}
  public static float[] Groan(){return Throats(77,1.5f,16,-.3f,x=>Mathf.Clamp01(x*12f)*Mathf.Pow(Mathf.Clamp01(1f-x),1.6f),.82f);}
  public static float[] Murmur(){return Loop(Throats(31,2.6f,18,0f,x=>.6f+.4f*Mathf.Sin(x*19f),.9f));}
  public enum Mood {None,Cheer,Groan}
  // What a crowd makes of something, and how loud (0-1). away: metres to the nearest of them.
  public static Mood Of(RmDeed what,float much,float away,out float loud){loud=0f;if(!(away<90f))return Mood.None;float near=Mathf.Clamp01(1.15f-away/90f);switch(what){case RmDeed.Drift:loud=near*Mathf.Clamp01(.35f+much/3000f);return much>=250f?Mood.Cheer:Mood.None;case RmDeed.Jump:loud=near*Mathf.Clamp01(.4f+much*.3f);return much>=.8f?Mood.Cheer:Mood.None;case RmDeed.NearMiss:loud=near*.45f;return away<30f?Mood.Cheer:Mood.None;case RmDeed.Crash:loud=near*.9f;return Mood.Groan;case RmDeed.Takedown:loud=near;return Mood.Cheer;case RmDeed.RaceWon:loud=near;return Mood.Cheer;case RmDeed.RaceDone:loud=near*.6f;return Mood.Cheer;default:return Mood.None;}}
 }

 public sealed partial class RmSound {
  internal float RivalBend=1f,RivalSide,CopBend=1f,CopSide,Slow=1f; // from Sounds(), before Tick
  internal float BlowerTo,BlowerPitch=1f,PassTo,PassBend=1f,PassSide,WaterTo,CrowdTo,Shut; // how loud each may be (0-1)
  AudioSource whine,pass,spray,crowd;AudioClip groan;readonly AudioClip[] cheers=new AudioClip[3];float[][] extra;int extraReady;AudioLowPassFilter shut;bool extraOff;
  void ExtraStart(){extraReady=0;extra=null;System.Threading.ThreadPool.QueueUserWorkItem(delegate{try{float[][] d={RmNoises.Whine(),RmNoises.Water(),RmNoises.Murmur(),RmNoises.Groan(),RmNoises.Cheer(41),RmNoises.Cheer(42),RmNoises.Cheer(43)};extra=d;System.Threading.Thread.VolatileWrite(ref extraReady,1);}catch(Exception){}});
   try{shut=engine.gameObject.AddComponent<AudioLowPassFilter>();shut.cutoffFrequency=9000f;}catch(Exception){shut=null;}}
  void ExtraMake(){if(System.Threading.Thread.VolatileRead(ref extraReady)==0||extra==null)return;float[][] d=extra;extra=null;try{whine=Source(Clip("blower",d[0]),true);spray=Source(Clip("water",d[1]),true);crowd=Source(Clip("crowd",d[2]),true);pass=Source(voices[0],true);groan=Clip("groan",d[3]);for(int i=0;i<3;i++)cheers[i]=Clip("cheer "+i,d[4+i]);}catch(Exception ex){extraOff=true;Debug.LogWarning("[RaceLab] Racer mode, more sounds: "+ex.Message);}}
  static void Near_(AudioSource s,float to,float rate){if(s!=null)s.volume=Mathf.MoveTowards(s.volume,to,Time.unscaledDeltaTime*rate);}
  // From Tick, each frame. v: how loud everything is (0: the game stands still).
  void Extra(float v){if(engine==null)return;if(!extraOff&&whine==null)ExtraMake();engine.pitch*=Slow;rival.pitch*=RivalBend*Slow;rival.panStereo=RivalSide;siren.pitch=CopBend*Slow;siren.panStereo=CopSide;if(shut!=null){shut.cutoffFrequency=Mathf.Lerp(shut.cutoffFrequency,Mathf.Lerp(9000f,1500f,Shut),Mathf.Clamp01(Time.unscaledDeltaTime*9f));}
   if(whine==null||pass==null)return;Near_(whine,v*.17f*BlowerTo,2.5f);whine.pitch=BlowerPitch*Slow;Near_(pass,v*.3f*PassTo,3f);pass.pitch=.55f*PassBend*Slow;pass.panStereo=PassSide;Near_(spray,v*.4f*WaterTo,1.5f);Near_(crowd,v*.22f*CrowdTo,.8f);}
  int cheered;public void Cheer(float how,bool groaned){AudioClip c=groaned?groan:cheers[cheered++%3];if(shots!=null&&c!=null)shots.PlayOneShot(c,Master*.75f*Mathf.Clamp01(how));}
  void ExtraStop(){foreach(AudioSource s in new[]{whine,spray,crowd})if(s!=null&&s.clip!=null)UnityEngine.Object.Destroy(s.clip);foreach(AudioClip c in new[]{groan,cheers[0],cheers[1],cheers[2]})if(c!=null)UnityEngine.Object.Destroy(c);whine=pass=spray=crowd=null;groan=cheers[0]=cheers[1]=cheers[2]=null;shut=null;extra=null;extraOff=false;extraReady=0;}
 }

 public sealed partial class RacerMode {
  float wallsAt,wallsTo,cheerRest;int noiseErrors;
  partial void OnEnter_Noise(){wallsTo=cheerRest=0f;}
  // Before the sounds of this frame (Sounds): what they need to know. near: the nearest other car, cop: the nearest siren.
  void NoiseBefore(Ride near,Ride cop){if(sound==null)return;try{Camera cam=Camera.main;if(cam==null)return;Vector3 ear=cam.transform.position,right=cam.transform.right,ev=me.C.V;bool bend=RmMore.On(Mo.Doppler);sound.RivalBend=bend&&near!=null?RmNoises.Bend(ear,ev,near.C.P,near.C.V):1f;sound.RivalSide=near!=null?RmNoises.Side(ear,right,near.C.P):0f;sound.CopBend=bend&&cop!=null?RmNoises.Bend(ear,ev,cop.C.P,cop.C.V):1f;sound.CopSide=cop!=null?RmNoises.Side(ear,right,cop.C.P):0f;sound.Slow=crashT>=0f?Mathf.Lerp(.5f,1f,Time.timeScale):1f;
    // the city's own cars, as they go by
    RmMover by=null;float bd=38f*38f;for(int i=0;i<city.Close.Count;i++){RmMover m=city.Close[i];if(m.Parked)continue;float d=(m.P-ear).sqrMagnitude;if(d<bd){bd=d;by=m;}}float l=Mathf.Sqrt(bd);sound.PassTo=by==null?0f:Mathf.Clamp01(1f-l/38f)*Mathf.Clamp01((by.V-me.C.V).magnitude/14f);if(by!=null){sound.PassBend=(bend?RmNoises.Bend(ear,ev,by.P,by.V):1f)*(by.Mass>5000f?.7f:1f);sound.PassSide=RmNoises.Side(ear,right,by.P);}
    // what is bolted to the player's engine
    RmCar c=me.C;bool own=RmMore.On(Mo.Voices),electric=SpotsOf(me).Electric,blower=own&&!electric&&!me.Off&&me.B!=null&&RmKitBook.Blows(me.B.Kit(1,Shop.Free));sound.BlowerTo=blower?Mathf.Clamp01(.15f+me.In.Throttle*.8f)*Mathf.Clamp01(c.Rpm*1.3f):0f;sound.BlowerPitch=.6f+.9f*c.Rpm;sound.Shut=own&&!electric?Mathf.Clamp01(1f-me.In.Throttle*1.6f)*.8f:0f;
    float w=0f;for(int k=0;k<springs.Count;k++)w=Math.Max(w,RmHydrant.High(springs[k].T)*Mathf.Clamp01(1f-(springs[k].At-ear).magnitude/35f));sound.WaterTo=w;
    float people=1e9f;for(int k=0;k<fans.Count;k++)if(fans[k].Shown)people=Math.Min(people,(fans[k].At-ear).sqrMagnitude);sound.CrowdTo=RmMore.On(Mo.Crowd)&&people<1e8f?Mathf.Clamp01(1.05f-Mathf.Sqrt(people)/75f):0f;fansAway=Mathf.Sqrt(people);cheerRest-=Time.unscaledDeltaTime;}
   catch(Exception ex){if(noiseErrors++<5)Debug.LogWarning("[RaceLab] Racer mode, sounds: "+ex);}}
  float fansAway=1e9f;
  partial void OnDid_Noise(RmDid d){if(sound==null||cheerRest>0f||fans.Count==0||!RmMore.On(Mo.Crowd))return;float loud;RmNoises.Mood m=RmNoises.Of(d.What,d.Much,fansAway,out loud);if(m==RmNoises.Mood.None||loud<.08f)return;cheerRest=m==RmNoises.Mood.Groan?1.2f:2f;sound.Cheer(loud,m==RmNoises.Mood.Groan);}
  partial void OnOver_Noise(RmWhy why,int place){if(sound==null||fans.Count==0||why!=RmWhy.Finished||!RmMore.On(Mo.Crowd))return;float left=1e9f;if(race!=null)for(int i=1;i<race.Who.Length;i++)if(!race.Who[i].Out)left=Mathf.Min(left,Math.Abs(race.Who[i].Done>=0f?2f:race.Who[i].Left));sound.Cheer(place==1?1f:left<20f?.9f:.55f,false);cheerRest=1.5f;}
  // How much the walls round the car answer; looked up four times a second. (From LightsStep.)
  float Echoes(float dt){if(!RmMore.On(Mo.Echo))return tunnel?1f:0f;if((wallsAt-=dt)>0f)return wallsTo;wallsAt=.25f;try{Vector3 p=me.C.P,r=me.C.Right*17f,up=Vector3.up*6f;float y,g;bool over=!tunnel&&city.Ground(me.C,p+Vector3.up*13f,.5f,out y,out g)&&y>p.y+3.5f;wallsTo=RmNoises.Walls(tunnel,over,!city.Sees(p+up,p+up-r),!city.Sees(p+up,p+up+r));}catch(Exception){wallsTo=tunnel?1f:0f;}return wallsTo;}
 }
}
